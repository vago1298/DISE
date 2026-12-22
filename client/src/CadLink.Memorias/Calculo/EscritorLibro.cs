using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  GUARDAR LO QUE SE CALCULO EN CADLINK, SIN TOCAR EL FORMATO DEL LIBRO
//
//  Se cambian solo las celdas que cambiaron: los datos que se escribieron y los resultados
//  nuevos de las formulas. Cada celda conserva su estilo (s="..."), y las formulas se dejan
//  tal cual estaban escritas (compartidas, de matriz). Todo lo demas del archivo (formato,
//  macros, botones, graficas, imagenes, areas de impresion) se copia igual.
//
//  Los textos nuevos van «en linea» (t="inlineStr") para no tocar la tabla de textos del
//  libro; Excel los acomoda solo al guardar. Al abrirlo, Excel recalcula todo
//  (fullCalcOnLoad): asi, aunque alguna cuenta saliera distinta, en Excel queda la suya.
// ============================================================================

internal static class EscritorLibro
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Regex Fila = new("<row\\b[^>]*?(?:/>|>.*?</row>)", RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex CeldaRx = new("<c\\b[^>]*?(?:/>|>.*?</c>)", RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex FormulaRx = new("<f\\b[^>]*?(?:/>|>.*?</f>)", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public static void Guardar(LibroCalculo libro, string origen, string destino)
    {
        var cambios = libro.Cambios();
        var partes = new List<(string Nombre, byte[] Datos)>();

        using (var fs = new FileStream(origen, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
        {
            foreach (var e in zip.Entries)
            {
                using var s = e.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                partes.Add((e.FullName, ms.ToArray()));
            }
        }

        int Indice(string nombre) => partes.FindIndex(p => string.Equals(p.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        var formulasCambiaron = false;

        foreach (var (hoja, celdas) in cambios)
        {
            var ix = hoja.Parte is null ? -1 : Indice(hoja.Parte);

            if (ix < 0)
            {
                continue;
            }

            var xml = Encoding.UTF8.GetString(partes[ix].Datos);
            partes[ix] = (partes[ix].Nombre, Encoding.UTF8.GetBytes(ReescribirHoja(xml, celdas, ref formulasCambiaron)));
        }

        if (cambios.Count > 0)
        {
            // Que Excel recalcule todo al abrirlo.
            var iw = Indice("xl/workbook.xml");

            if (iw >= 0)
            {
                var wb = Encoding.UTF8.GetString(partes[iw].Datos);
                partes[iw] = (partes[iw].Nombre, Encoding.UTF8.GetBytes(RecalcularAlAbrir(wb)));
            }

            // Si una celda dejo de tener formula (o se escribio una nueva), la cadena de calculo
            // de Excel ya no es la del libro: se quita y Excel la rehace.
            if (formulasCambiaron)
            {
                QuitarCadenaDeCalculo(partes);
            }
        }

        var tmp = destino + ".cadlink.tmp";

        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (nombre, datos) in partes)
            {
                var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
                using var s = e.Open();
                s.Write(datos, 0, datos.Length);
            }
        }

        File.Move(tmp, destino, overwrite: true);
        libro.Guardado();
    }

    internal static string RecalcularAlAbrir(string wb)
    {
        var m = Regex.Match(wb, "<calcPr\\b([^>]*?)(/?)>");

        if (m.Success)
        {
            var attrs = Regex.Replace(m.Groups[1].Value, "\\s+fullCalcOnLoad=\"[^\"]*\"", string.Empty);
            return wb[..m.Index] + "<calcPr" + attrs + " fullCalcOnLoad=\"1\"" + m.Groups[2].Value + ">" + wb[(m.Index + m.Length)..];
        }

        // Sin calcPr: va antes de lo que el esquema pone despues de el.
        foreach (var despues in new[] { "<oleSize", "<customWorkbookViews", "<pivotCaches", "<smartTagPr", "<smartTagTypes", "<webPublishing",
                     "<fileRecoveryPr", "<webPublishObjects", "<extLst", "</workbook>" })
        {
            var i = wb.IndexOf(despues, StringComparison.Ordinal);

            if (i >= 0)
            {
                return wb[..i] + "<calcPr fullCalcOnLoad=\"1\"/>" + wb[i..];
            }
        }

        return wb;
    }

    private static void QuitarCadenaDeCalculo(List<(string Nombre, byte[] Datos)> partes)
    {
        partes.RemoveAll(p => string.Equals(p.Nombre, "xl/calcChain.xml", StringComparison.OrdinalIgnoreCase));

        for (var i = 0; i < partes.Count; i++)
        {
            if (string.Equals(partes[i].Nombre, "xl/_rels/workbook.xml.rels", StringComparison.OrdinalIgnoreCase))
            {
                var t = Encoding.UTF8.GetString(partes[i].Datos);
                t = Regex.Replace(t, "<Relationship\\b[^>]*calcChain[^>]*/>", string.Empty);
                partes[i] = (partes[i].Nombre, Encoding.UTF8.GetBytes(t));
            }
            else if (partes[i].Nombre == "[Content_Types].xml")
            {
                var t = Encoding.UTF8.GetString(partes[i].Datos);
                t = Regex.Replace(t, "<Override\\b[^>]*calcChain[^>]*/>", string.Empty);
                partes[i] = (partes[i].Nombre, Encoding.UTF8.GetBytes(t));
            }
        }
    }

    /// <summary>La hoja con esas celdas cambiadas (las que no existian se agregan en su lugar).</summary>
    internal static string ReescribirHoja(string xml, IReadOnlyDictionary<(int Fila, int Columna), Celda> celdas, ref bool formulasCambiaron)
    {
        var porFila = new SortedDictionary<int, SortedDictionary<int, Celda>>();

        foreach (var ((f, c), cel) in celdas)
        {
            if (!porFila.TryGetValue(f, out var d))
            {
                porFila[f] = d = new SortedDictionary<int, Celda>();
            }

            d[c] = cel;
        }

        var estilosColumna = EstilosDeColumna(xml);
        var i0 = xml.IndexOf("<sheetData", StringComparison.Ordinal);

        if (i0 < 0)
        {
            return xml;
        }

        var cierreTag = xml.IndexOf('>', i0);
        var vacia = xml[cierreTag - 1] == '/';
        var ini = cierreTag + 1;
        var fin = vacia ? ini : xml.IndexOf("</sheetData>", ini, StringComparison.Ordinal);

        if (fin < 0)
        {
            return xml;
        }

        var contenido = xml[ini..fin];
        var sb = new StringBuilder(contenido.Length + (celdas.Count * 64));
        var pos = 0;
        var pendientes = new Queue<int>(porFila.Keys);
        var cambio = false;

        foreach (Match m in Fila.Matches(contenido))
        {
            sb.Append(contenido, pos, m.Index - pos);
            pos = m.Index + m.Length;
            var etiqueta = Regex.Match(m.Value, "^<row\\b[^>]*?/?>").Value;
            var r = int.TryParse(LibroCalculo.Atributo(etiqueta, "r"), NumberStyles.Integer, Inv, out var rr) ? rr : -1;

            // Los renglones nuevos que van antes de este.
            while (pendientes.Count > 0 && r > 0 && pendientes.Peek() < r)
            {
                var nf = pendientes.Dequeue();
                sb.Append(RenglonNuevo(nf, porFila[nf], estilosColumna, ref cambio));
            }

            if (r > 0 && pendientes.Count > 0 && pendientes.Peek() == r)
            {
                pendientes.Dequeue();
                sb.Append(Renglon(m.Value, etiqueta, r, porFila[r], estilosColumna, ref cambio));
            }
            else
            {
                sb.Append(m.Value);
            }
        }

        sb.Append(contenido, pos, contenido.Length - pos);

        while (pendientes.Count > 0)
        {
            var nf = pendientes.Dequeue();
            sb.Append(RenglonNuevo(nf, porFila[nf], estilosColumna, ref cambio));
        }

        formulasCambiaron |= cambio;
        var antes = vacia ? xml[..i0] + "<sheetData>" : xml[..ini];
        var despues = vacia ? "</sheetData>" + xml[ini..] : xml[fin..];
        return antes + sb + despues;
    }

    /// <summary>El estilo de cada columna (&lt;cols&gt;): el que toma una celda nueva, como en Excel.</summary>
    private static List<(int Min, int Max, string Estilo)> EstilosDeColumna(string xml)
    {
        var res = new List<(int, int, string)>();
        var m = Regex.Match(xml, "<cols>(.*?)</cols>", RegexOptions.Singleline);

        if (!m.Success)
        {
            return res;
        }

        foreach (Match c in Regex.Matches(m.Groups[1].Value, "<col\\b[^>]*/>"))
        {
            if (int.TryParse(LibroCalculo.Atributo(c.Value, "min"), NumberStyles.Integer, Inv, out var mn)
                && int.TryParse(LibroCalculo.Atributo(c.Value, "max"), NumberStyles.Integer, Inv, out var mx)
                && LibroCalculo.Atributo(c.Value, "style") is { } st)
            {
                res.Add((mn, mx, st));
            }
        }

        return res;
    }

    private static string? EstiloNuevo(int columna, string? estiloFila, List<(int Min, int Max, string Estilo)> columnas) =>
        estiloFila ?? columnas.FirstOrDefault(x => columna >= x.Min && columna <= x.Max).Estilo;

    private static string RenglonNuevo(int fila, SortedDictionary<int, Celda> celdas, List<(int Min, int Max, string Estilo)> columnas, ref bool cambio)
    {
        var sb = new StringBuilder();
        sb.Append("<row r=\"").Append(fila.ToString(Inv)).Append("\">");

        foreach (var (c, cel) in celdas)
        {
            sb.Append(CeldaXml(null, fila, c, cel, EstiloNuevo(c, null, columnas), ref cambio));
        }

        return sb.Append("</row>").ToString();
    }

    private static string Renglon(string xml, string etiqueta, int fila, SortedDictionary<int, Celda> celdas, List<(int Min, int Max, string Estilo)> columnas, ref bool cambio)
    {
        // El renglon con estilo propio (customFormat) se lo da a sus celdas nuevas.
        var estiloFila = LibroCalculo.Atributo(etiqueta, "customFormat") is "1" or "true" ? LibroCalculo.Atributo(etiqueta, "s") : null;

        // «spans» es solo una pista para Excel; con celdas nuevas podria quedar corta.
        var abre = Regex.Replace(etiqueta, "\\s+spans=\"[^\"]*\"", string.Empty);

        if (abre.EndsWith("/>", StringComparison.Ordinal))
        {
            abre = abre[..^2].TrimEnd() + ">";
        }

        var interior = etiqueta.EndsWith("/>", StringComparison.Ordinal) ? string.Empty : xml[etiqueta.Length..^"</row>".Length];
        var sb = new StringBuilder(interior.Length + 128);
        sb.Append(abre);
        var pendientes = new Queue<int>(celdas.Keys);
        var pos = 0;

        foreach (Match m in CeldaRx.Matches(interior))
        {
            sb.Append(interior, pos, m.Index - pos);
            pos = m.Index + m.Length;
            var tag = Regex.Match(m.Value, "^<c\\b[^>]*?/?>").Value;
            var col = LibroCalculo.Atributo(tag, "r") is { } refe && LibroConFormato.Referencia(refe, out _, out var cc) ? cc : -1;

            while (pendientes.Count > 0 && col > 0 && pendientes.Peek() < col)
            {
                var nc = pendientes.Dequeue();
                sb.Append(CeldaXml(null, fila, nc, celdas[nc], EstiloNuevo(nc, estiloFila, columnas), ref cambio));
            }

            if (col > 0 && pendientes.Count > 0 && pendientes.Peek() == col)
            {
                pendientes.Dequeue();
                sb.Append(CeldaXml(m.Value, fila, col, celdas[col], null, ref cambio));
            }
            else
            {
                sb.Append(m.Value);
            }
        }

        // Lo que no es celda (extLst) va al final, despues de las celdas nuevas.
        var resto = interior[pos..];

        while (pendientes.Count > 0)
        {
            var nc = pendientes.Dequeue();
            sb.Append(CeldaXml(null, fila, nc, celdas[nc], EstiloNuevo(nc, estiloFila, columnas), ref cambio));
        }

        sb.Append(resto);
        return sb.Append("</row>").ToString();
    }

    /// <summary>La celda con su valor de ahora; conserva su estilo y, si es formula, la formula tal cual.</summary>
    private static string CeldaXml(string? original, int fila, int columna, Celda cel, string? estiloNuevo, ref bool cambio)
    {
        var sb = new StringBuilder(96);
        sb.Append("<c r=\"").Append(LibroConFormato.NombreColumna(columna)).Append(fila.ToString(Inv)).Append('"');
        string? formulaOriginal = null;

        if (original is not null)
        {
            var tag = Regex.Match(original, "^<c\\b([^>]*?)/?>").Groups[1].Value;

            // Sus atributos menos r y t (el tipo depende del valor nuevo).
            foreach (Match a in Regex.Matches(tag, "\\s+([\\w:]+)=\"([^\"]*)\""))
            {
                if (a.Groups[1].Value is not ("r" or "t"))
                {
                    sb.Append(' ').Append(a.Groups[1].Value).Append("=\"").Append(a.Groups[2].Value).Append('"');
                }
            }

            var f = FormulaRx.Match(original);
            formulaOriginal = f.Success ? f.Value : null;
        }
        else if (estiloNuevo is not null)
        {
            sb.Append(" s=\"").Append(estiloNuevo).Append('"');
        }

        string? formula = null;

        if (cel.Formula)
        {
            if (cel.Editada || formulaOriginal is null)
            {
                formula = "<f>" + Esc(cel.Texto ?? string.Empty) + "</f>";
                cambio = true;
            }
            else
            {
                formula = formulaOriginal;
            }
        }
        else if (formulaOriginal is not null)
        {
            cambio = true;
        }

        switch (cel.Valor)
        {
            case double d:
                sb.Append('>');
                sb.Append(formula).Append("<v>").Append(d.ToString("R", Inv)).Append("</v>");
                break;
            case string s when formula is not null:
                sb.Append(" t=\"str\">").Append(formula).Append("<v>").Append(Esc(s)).Append("</v>");
                break;
            case string s:
                sb.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(Esc(s)).Append("</t></is>");
                break;
            case bool b:
                sb.Append(" t=\"b\">").Append(formula).Append("<v>").Append(b ? '1' : '0').Append("</v>");
                break;
            case ErrorExcel e:
                sb.Append(" t=\"e\">").Append(formula).Append("<v>").Append(Esc(e.Texto)).Append("</v>");
                break;
            default:
                if (formula is null)
                {
                    return sb.Append("/>").ToString();
                }

                sb.Append('>').Append(formula);
                break;
        }

        return sb.Append("</c>").ToString();
    }

    private static string Esc(string s)
    {
        var sb = new StringBuilder(s.Length + 8);

        foreach (var ch in s)
        {
            switch (ch)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                default:
                    // Lo que el XML no admite (caracteres de control) no se escribe.
                    if (ch >= 0x20 || ch is '\t' or '\n' or '\r')
                    {
                        sb.Append(ch);
                    }

                    break;
            }
        }

        return sb.ToString();
    }
}
