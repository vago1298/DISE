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
        var formato = libro.FormatoPendiente;
        var vacias = new Dictionary<(int Fila, int Columna), Celda>();

        // Las hojas con valores nuevos y las que solo cambiaron de formato (una macro).
        var hojas = cambios.Keys.ToList();

        if (formato is not null)
        {
            foreach (var (nombre, f) in formato.Hojas)
            {
                if (!f.Vacia && libro.Hoja(nombre) is { } h && !hojas.Contains(h))
                {
                    hojas.Add(h);
                }
            }
        }

        foreach (var hoja in hojas)
        {
            var ix = hoja.Parte is null ? -1 : Indice(hoja.Parte);

            if (ix < 0)
            {
                continue;
            }

            var xml = Encoding.UTF8.GetString(partes[ix].Datos);
            var celdas = cambios.TryGetValue(hoja, out var c) ? c : vacias;
            CambiosDeHoja? fh = null;
            formato?.Hojas.TryGetValue(hoja.Nombre, out fh);
            partes[ix] = (partes[ix].Nombre, Encoding.UTF8.GetBytes(ReescribirHoja(xml, celdas, fh, ref formulasCambiaron)));
        }

        if (formato is not null && formato.Estilos.Cambiaron && Indice("xl/styles.xml") is var ie && ie >= 0)
        {
            partes[ie] = (partes[ie].Nombre, Encoding.UTF8.GetBytes(formato.Estilos.Xml()));
        }

        if ((formato is not null && formato.EstadoDeHojas.Count > 0) || libro.NombresDeMacro.Count > 0)
        {
            var iw = Indice("xl/workbook.xml");

            if (iw >= 0)
            {
                var wb = Encoding.UTF8.GetString(partes[iw].Datos);
                wb = LibroConCambios(wb, libro, formato);
                partes[iw] = (partes[iw].Nombre, Encoding.UTF8.GetBytes(wb));
            }
        }

        if (cambios.Count > 0 || formato is not null)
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
    internal static string ReescribirHoja(string xml, IReadOnlyDictionary<(int Fila, int Columna), Celda> celdas, ref bool formulasCambiaron) =>
        ReescribirHoja(xml, celdas, null, ref formulasCambiaron);

    /// <summary>
    /// La hoja con esas celdas cambiadas y, si una macro cambio el formato, con sus estilos, altos y
    /// renglones ocultos, anchos y columnas ocultas, celdas combinadas y validaciones.
    /// Una celda que solo cambio de estilo (Celda null) conserva su valor y su formula.
    /// </summary>
    internal static string ReescribirHoja(string xml, IReadOnlyDictionary<(int Fila, int Columna), Celda> celdas, CambiosDeHoja? formato, ref bool formulasCambiaron)
    {
        var porFila = new SortedDictionary<int, SortedDictionary<int, Celda?>>();

        foreach (var ((f, c), cel) in celdas)
        {
            if (!porFila.TryGetValue(f, out var d))
            {
                porFila[f] = d = new SortedDictionary<int, Celda?>();
            }

            d[c] = cel;
        }

        var estilosForzados = formato?.Estilos ?? new Dictionary<(int Fila, int Columna), int>();

        foreach (var ((f, c), _) in estilosForzados)
        {
            if (!porFila.TryGetValue(f, out var d))
            {
                porFila[f] = d = new SortedDictionary<int, Celda?>();
            }

            d.TryAdd(c, null);
        }

        // Los renglones que solo cambian de alto o se ocultan tambien se visitan.
        if (formato is not null)
        {
            foreach (var f in formato.Altos.Keys.Concat(formato.FilasOcultas.Keys))
            {
                porFila.TryAdd(f, new SortedDictionary<int, Celda?>());
            }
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
                sb.Append(RenglonNuevo(nf, porFila[nf], estilosColumna, formato, estilosForzados, ref cambio));
            }

            if (r > 0 && pendientes.Count > 0 && pendientes.Peek() == r)
            {
                pendientes.Dequeue();
                sb.Append(Renglon(m.Value, etiqueta, r, porFila[r], estilosColumna, formato, estilosForzados, ref cambio));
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
            sb.Append(RenglonNuevo(nf, porFila[nf], estilosColumna, formato, estilosForzados, ref cambio));
        }

        formulasCambiaron |= cambio;
        var antes = vacia ? xml[..i0] + "<sheetData>" : xml[..ini];
        var despues = vacia ? "</sheetData>" + xml[ini..] : xml[fin..];
        var res = antes + sb + despues;
        return formato is null ? res : FormatoDeHoja(res, formato);
    }

    // ------------------------------------------------------------------ formato de una macro

    private static readonly string[] OrdenHoja =
    {
        "sheetPr", "dimension", "sheetViews", "sheetFormatPr", "cols", "sheetData", "sheetCalcPr", "sheetProtection", "protectedRanges",
        "scenarios", "autoFilter", "sortState", "dataConsolidate", "customSheetViews", "mergeCells", "phoneticPr", "conditionalFormatting",
        "dataValidations", "hyperlinks", "printOptions", "pageMargins", "pageSetup", "headerFooter", "rowBreaks", "colBreaks",
        "customProperties", "cellWatches", "ignoredErrors", "smartTags", "drawing", "legacyDrawing", "legacyDrawingHF", "drawingHF",
        "picture", "oleObjects", "controls", "webPublishItems", "tableParts", "extLst",
    };

    /// <summary>Pone (o quita, si «nuevo» es null) un elemento de la hoja en su lugar del esquema.</summary>
    private static string PonerElemento(string xml, string nombre, string? nuevo)
    {
        var m = Regex.Match(xml, "<" + nombre + "\\b[^>]*?(?:/>|>.*?</" + nombre + ">)", RegexOptions.Singleline);

        if (m.Success)
        {
            return xml[..m.Index] + (nuevo ?? string.Empty) + xml[(m.Index + m.Length)..];
        }

        if (nuevo is null)
        {
            return xml;
        }

        var mio = Array.IndexOf(OrdenHoja, nombre);

        for (var k = mio + 1; k < OrdenHoja.Length; k++)
        {
            var i = Regex.Match(xml, "<" + OrdenHoja[k] + "[\\s/>]");

            if (i.Success)
            {
                return xml[..i.Index] + nuevo + xml[i.Index..];
            }
        }

        var fin = xml.LastIndexOf("</worksheet>", StringComparison.Ordinal);
        return fin < 0 ? xml : xml[..fin] + nuevo + xml[fin..];
    }

    private static string FormatoDeHoja(string xml, CambiosDeHoja f)
    {
        if (f.Anchos.Count > 0 || f.ColumnasOcultas.Count > 0)
        {
            xml = PonerElemento(xml, "cols", Columnas(xml, f));
        }

        if (f.Combinadas is { } comb)
        {
            xml = PonerElemento(xml, "mergeCells", comb.Count == 0 ? null
                : "<mergeCells count=\"" + comb.Count.ToString(Inv) + "\">" + string.Concat(comb.Select(r => "<mergeCell ref=\"" + r + "\"/>")) + "</mergeCells>");
        }

        if (f.Validaciones is { } val)
        {
            xml = PonerElemento(xml, "dataValidations", val.Count == 0 ? null
                : "<dataValidations count=\"" + val.Count.ToString(Inv) + "\">" + string.Concat(val.Select(v => v.Xml())) + "</dataValidations>");
        }

        return xml;
    }

    /// <summary>El &lt;cols&gt; con los anchos y columnas ocultas nuevos (los tramos de antes se parten donde cambian).</summary>
    private static string Columnas(string xml, CambiosDeHoja f)
    {
        var tramos = new List<(int Min, int Max, Dictionary<string, string> A)>();
        var m = Regex.Match(xml, "<cols>(.*?)</cols>", RegexOptions.Singleline);

        if (m.Success)
        {
            foreach (Match c in Regex.Matches(m.Groups[1].Value, "<col\\b([^>]*)/>"))
            {
                var a = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (Match at in Regex.Matches(c.Groups[1].Value, "([\\w:]+)=\"([^\"]*)\""))
                {
                    a[at.Groups[1].Value] = at.Groups[2].Value;
                }

                if (int.TryParse(a.GetValueOrDefault("min"), NumberStyles.Integer, Inv, out var mn) && int.TryParse(a.GetValueOrDefault("max"), NumberStyles.Integer, Inv, out var mx))
                {
                    a.Remove("min");
                    a.Remove("max");
                    tramos.Add((mn, mx, a));
                }
            }
        }

        var defecto = Regex.Match(xml, "<sheetFormatPr\\b[^>]*\\bdefaultColWidth=\"([^\"]+)\"") is { Success: true } dm ? dm.Groups[1].Value : "9.140625";
        var columnas = f.Anchos.Keys.Concat(f.ColumnasOcultas.Keys).Distinct().OrderBy(x => x).ToList();

        foreach (var col in columnas)
        {
            var k = tramos.FindIndex(t => col >= t.Min && col <= t.Max);
            Dictionary<string, string> a;

            if (k < 0)
            {
                a = new Dictionary<string, string>(StringComparer.Ordinal) { ["width"] = defecto };
                tramos.Add((col, col, a));
            }
            else
            {
                var t = tramos[k];
                tramos.RemoveAt(k);

                if (t.Min < col)
                {
                    tramos.Add((t.Min, col - 1, new Dictionary<string, string>(t.A)));
                }

                if (t.Max > col)
                {
                    tramos.Add((col + 1, t.Max, new Dictionary<string, string>(t.A)));
                }

                a = new Dictionary<string, string>(t.A);
                tramos.Add((col, col, a));
            }

            if (f.Anchos.TryGetValue(col, out var ancho))
            {
                a["width"] = ancho.ToString("R", Inv);
                a["customWidth"] = "1";
            }

            if (f.ColumnasOcultas.TryGetValue(col, out var oculta))
            {
                if (oculta)
                {
                    a["hidden"] = "1";
                }
                else
                {
                    a.Remove("hidden");
                }
            }
        }

        var sb = new StringBuilder("<cols>");

        foreach (var (mn, mx, a) in tramos.OrderBy(t => t.Min))
        {
            sb.Append("<col min=\"").Append(mn.ToString(Inv)).Append("\" max=\"").Append(mx.ToString(Inv)).Append('"');

            foreach (var (k, v) in a)
            {
                sb.Append(' ').Append(k).Append("=\"").Append(v).Append('"');
            }

            sb.Append("/>");
        }

        return sb.Append("</cols>").ToString();
    }

    /// <summary>La etiqueta &lt;row&gt; con el alto y lo oculto que dejo la macro.</summary>
    private static string AtributosDeRenglon(string abre, int fila, CambiosDeHoja? f)
    {
        if (f is null)
        {
            return abre;
        }

        string Quitar(string t, string atributo) => Regex.Replace(t, "\\s+" + atributo + "=\"[^\"]*\"", string.Empty);

        string Poner(string t, string atributo, string valor)
        {
            t = Quitar(t, atributo);
            var cierre = t.EndsWith("/>", StringComparison.Ordinal) ? t.Length - 2 : t.Length - 1;
            return t[..cierre].TrimEnd() + " " + atributo + "=\"" + valor + "\"" + t[cierre..];
        }

        if (f.Altos.TryGetValue(fila, out var alto))
        {
            abre = alto is { } h ? Poner(Poner(abre, "ht", h.ToString("R", Inv)), "customHeight", "1") : Quitar(Quitar(abre, "ht"), "customHeight");
        }

        if (f.FilasOcultas.TryGetValue(fila, out var oculta))
        {
            abre = oculta ? Poner(abre, "hidden", "1") : Quitar(abre, "hidden");
        }

        return abre;
    }

    /// <summary>Los nombres que definieron las macros y las hojas que ocultaron o mostraron, en workbook.xml.</summary>
    private static string LibroConCambios(string wb, LibroCalculo libro, CambiosDeFormato? formato)
    {
        if (formato is not null)
        {
            foreach (var (hoja, estado) in formato.EstadoDeHojas)
            {
                var nombre = System.Security.SecurityElement.Escape(hoja);
                var m = Regex.Match(wb, "<sheet\\b[^>]*\\bname=\"" + Regex.Escape(nombre) + "\"[^>]*/>");

                if (!m.Success)
                {
                    continue;
                }

                var t = Regex.Replace(m.Value, "\\s+state=\"[^\"]*\"", string.Empty);

                if (estado != "visible")
                {
                    t = t[..^2].TrimEnd() + " state=\"" + estado + "\"/>";
                }

                wb = wb[..m.Index] + t + wb[(m.Index + m.Length)..];
            }
        }

        foreach (var (nombre, hoja, formula) in libro.NombresDeMacro)
        {
            var local = hoja is { } ix ? " localSheetId=\"" + ix.ToString(Inv) + "\"" : string.Empty;
            var nuevo = "<definedName name=\"" + System.Security.SecurityElement.Escape(nombre) + "\"" + local + ">" + Esc(formula) + "</definedName>";
            var patron = "<definedName\\b(?=[^>]*\\bname=\"" + Regex.Escape(System.Security.SecurityElement.Escape(nombre)) + "\")" + (hoja is { } j ? "(?=[^>]*\\blocalSheetId=\"" + j.ToString(Inv) + "\")" : "(?![^>]*\\blocalSheetId=)") + "[^>]*>.*?</definedName>";
            var m = Regex.Match(wb, patron, RegexOptions.Singleline | RegexOptions.IgnoreCase);

            if (m.Success)
            {
                wb = wb[..m.Index] + nuevo + wb[(m.Index + m.Length)..];
            }
            else if (wb.Contains("</definedNames>", StringComparison.Ordinal))
            {
                var i = wb.IndexOf("</definedNames>", StringComparison.Ordinal);
                wb = wb[..i] + nuevo + wb[i..];
            }
            else
            {
                var i = wb.IndexOf("</sheets>", StringComparison.Ordinal);

                if (i >= 0)
                {
                    i += "</sheets>".Length;

                    // Despues de externalReferences si las hay.
                    var ext = wb.IndexOf("</externalReferences>", i, StringComparison.Ordinal);

                    if (ext >= 0)
                    {
                        i = ext + "</externalReferences>".Length;
                    }

                    wb = wb[..i] + "<definedNames>" + nuevo + "</definedNames>" + wb[i..];
                }
            }
        }

        return wb;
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

    private static string RenglonNuevo(int fila, SortedDictionary<int, Celda?> celdas, List<(int Min, int Max, string Estilo)> columnas,
        CambiosDeHoja? formato, Dictionary<(int Fila, int Columna), int> forzados, ref bool cambio)
    {
        var sb = new StringBuilder();
        sb.Append(AtributosDeRenglon("<row r=\"" + fila.ToString(Inv) + "\">", fila, formato));

        foreach (var (c, cel) in celdas)
        {
            sb.Append(CeldaXml(null, fila, c, cel, EstiloNuevo(c, null, columnas), Forzado(forzados, fila, c), ref cambio));
        }

        return sb.Append("</row>").ToString();
    }

    private static string? Forzado(Dictionary<(int Fila, int Columna), int> forzados, int fila, int columna) =>
        forzados.TryGetValue((fila, columna), out var e) ? e.ToString(Inv) : null;

    private static string Renglon(string xml, string etiqueta, int fila, SortedDictionary<int, Celda?> celdas, List<(int Min, int Max, string Estilo)> columnas,
        CambiosDeHoja? formato, Dictionary<(int Fila, int Columna), int> forzados, ref bool cambio)
    {
        // El renglon con estilo propio (customFormat) se lo da a sus celdas nuevas.
        var estiloFila = LibroCalculo.Atributo(etiqueta, "customFormat") is "1" or "true" ? LibroCalculo.Atributo(etiqueta, "s") : null;

        // «spans» es solo una pista para Excel; con celdas nuevas podria quedar corta.
        var abre = Regex.Replace(etiqueta, "\\s+spans=\"[^\"]*\"", string.Empty);

        if (abre.EndsWith("/>", StringComparison.Ordinal))
        {
            abre = abre[..^2].TrimEnd() + ">";
        }

        abre = AtributosDeRenglon(abre, fila, formato);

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
                sb.Append(CeldaXml(null, fila, nc, celdas[nc], EstiloNuevo(nc, estiloFila, columnas), Forzado(forzados, fila, nc), ref cambio));
            }

            if (col > 0 && pendientes.Count > 0 && pendientes.Peek() == col)
            {
                pendientes.Dequeue();
                sb.Append(CeldaXml(m.Value, fila, col, celdas[col], null, Forzado(forzados, fila, col), ref cambio));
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
            sb.Append(CeldaXml(null, fila, nc, celdas[nc], EstiloNuevo(nc, estiloFila, columnas), Forzado(forzados, fila, nc), ref cambio));
        }

        sb.Append(resto);
        return sb.Append("</row>").ToString();
    }

    /// <summary>La celda con su valor de ahora; conserva su estilo y, si es formula, la formula tal cual.</summary>
    private static string CeldaXml(string? original, int fila, int columna, Celda? cel, string? estiloNuevo, string? estiloForzado, ref bool cambio)
    {
        // Solo cambio el estilo: la celda queda igual, con su s nuevo.
        if (cel is null)
        {
            if (original is null)
            {
                return "<c r=\"" + LibroConFormato.NombreColumna(columna) + fila.ToString(Inv) + "\" s=\"" + (estiloForzado ?? estiloNuevo ?? "0") + "\"/>";
            }

            if (estiloForzado is null)
            {
                return original;
            }

            var tag = Regex.Match(original, "^<c\\b[^>]*?(/?)>");
            var sinS = Regex.Replace(tag.Value, "\\s+s=\"[^\"]*\"", string.Empty);
            var cierre = tag.Groups[1].Value.Length > 0 ? sinS.Length - 2 : sinS.Length - 1;
            return sinS[..cierre].TrimEnd() + " s=\"" + estiloForzado + "\"" + sinS[cierre..] + original[tag.Length..];
        }

        if (estiloForzado is not null)
        {
            estiloNuevo = estiloForzado;
        }

        var sb = new StringBuilder(96);
        sb.Append("<c r=\"").Append(LibroConFormato.NombreColumna(columna)).Append(fila.ToString(Inv)).Append('"');
        string? formulaOriginal = null;

        if (original is not null)
        {
            var tag = Regex.Match(original, "^<c\\b([^>]*?)/?>").Groups[1].Value;

            // Sus atributos menos r y t (el tipo depende del valor nuevo); s, el nuevo si lo hay.
            foreach (Match a in Regex.Matches(tag, "\\s+([\\w:]+)=\"([^\"]*)\""))
            {
                if (a.Groups[1].Value is not ("r" or "t") && !(a.Groups[1].Value == "s" && estiloForzado is not null))
                {
                    sb.Append(' ').Append(a.Groups[1].Value).Append("=\"").Append(a.Groups[2].Value).Append('"');
                }
            }

            if (estiloForzado is not null)
            {
                sb.Append(" s=\"").Append(estiloForzado).Append('"');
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
