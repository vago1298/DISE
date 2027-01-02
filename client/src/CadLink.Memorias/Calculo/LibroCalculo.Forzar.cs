using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  ESCRIBIR A MANO ENCIMA DE UNA FORMULA DEL LIBRO (Y VOLVER A «AUTOMATICO»)
//
//  En las formulas que el libro presenta como dato (CeldasForzables: la cantidad de bastones de
//  TRABE, «Colocar» de la piel, las fuerzas por omision de Conexiones de Acero) se escribe como en
//  Excel: el valor reemplaza la formula y se recalcula lo que depende. A diferencia de Excel, la
//  formula de antes se guarda en la celda (Celda.DelLibro) para volver a ella: escribir otra vez
//  «=» y esa formula (lo que manda «↺ automatico» en la vista de la hoja) la pone de vuelta.
//
//  Donde se guarda: en el libro mismo, en una parte propia de CadLink (customXml/itemN.xml, con su
//  itemPropsN.xml, como guarda Excel las suyas, por ejemplo las de Power Query). Excel conserva esas
//  partes al abrir y guardar el libro y no las muestra; la celda lleva el valor escrito, como si se
//  hubiera escrito en Excel. Asi «Exportar a Excel» entrega el libro como Excel lo dejaria, y quien
//  lo abra otra vez en CadLink recupera la formula. Si en Excel se vuelve a escribir una formula en
//  la celda, lo guardado de esa celda ya no aplica (se lee solo si la celda no tiene formula) y se
//  quita al guardar otra vez en CadLink. Descartado: un archivo al lado del libro (se pierde al
//  copiar o exportar el libro) y un nombre definido oculto (lo ve el Administrador de nombres de
//  Excel y las macros que recorren los nombres).
//
//  Las macros (el interprete de VBA) escriben como Excel; ademas, un valor que escribe una macro
//  encima de una de estas formulas tambien guarda la formula, y una formula que escribe una macro y
//  es la del libro la deja en «automatico» (CadLinkTrabes.bas pone las formulas de los bastones para
//  diseñar y al terminar regresa lo que habia: lo forzado se queda forzado y con su formula guardada).
// ============================================================================

public sealed partial class LibroCalculo
{
    /// <summary>El espacio de nombres de la parte de CadLink con las formulas forzadas (customXml/itemN.xml).</summary>
    public const string UrnDeForzadas = "urn:cadlink:formulas-forzadas:1";

    /// <summary>
    /// El itemID de la parte (Excel pide uno por parte del libro): siempre el mismo, porque un libro lleva a lo mas una
    /// parte de CadLink, y asi guardar dos veces lo mismo da el mismo archivo.
    /// </summary>
    private const string IdDeLaParte = "{6D0C1A2F-5E47-4B8C-9F31-CAD11F0F0A23}";

    private readonly Dictionary<string, Nodo?> _arbolesForzados = new(StringComparer.Ordinal);

    /// <summary>
    /// Deja escribir a mano encima de la formula de esa celda (CeldasForzables la llama con las que el libro
    /// presenta como dato). No cambia nada si la celda no tiene una formula que se pueda forzar.
    /// </summary>
    public void PermitirForzar(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is { } h)
        {
            (h.Forzables ??= new HashSet<long>()).Add(HojaCalculo.Clave(fila, columna));
        }
    }

    /// <summary>La formula del libro que se reemplazo escribiendo a mano en la celda («=IF(…)»), o null si no esta forzada.</summary>
    public string? Forzada(string hoja, int fila, int columna) =>
        Hoja(hoja) is { } h && h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var c) && c.DelLibro is { } t ? "=" + t : null;

    /// <summary>
    /// La formula del libro de una celda que se puede forzar: la que tiene ahora (automatico) o la que se
    /// guardo al forzarla («=IF(…)»). Null si la celda no es de esas.
    /// </summary>
    public string? FormulaDelLibro(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var c))
        {
            return null;
        }

        if (c.DelLibro is { } t)
        {
            return "=" + t;
        }

        return c.Formula && (!c.Editada || c.Automatica) && SePuedeForzar(h, HojaCalculo.Clave(fila, columna), c) ? TextoDeFormula(h, fila, columna) : null;
    }

    /// <summary>Lo que daria ahora la formula del libro de una celda forzada (para decir «automático daría …»), o null.</summary>
    public object? ValorDeLaFormulaDelLibro(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var c)
            || c.DelLibro is not { } t || ArbolDeForzada(t) is not { } arbol)
        {
            return null;
        }

        return EnPila(() => EvaluarParte(arbol, new Contexto(h, fila, columna, 0, 0, false)));
    }

    /// <summary>Las celdas forzadas de todo el libro: hoja, celda y la formula del libro (sin «=»).</summary>
    public IReadOnlyList<(string Hoja, int Fila, int Columna, string Formula)> CeldasForzadas() =>
        _hojas.SelectMany(h => h.Celdas.Where(kv => kv.Value.DelLibro is not null)
                .Select(kv => (h, HojaCalculo.DeClave(kv.Key), kv.Value.DelLibro!)))
            .Select(x => (x.h.Nombre, x.Item2.Fila, x.Item2.Columna, x.Item3))
            .OrderBy(x => x.Nombre, StringComparer.Ordinal).ThenBy(x => x.Fila).ThenBy(x => x.Columna).ToList();

    /// <summary>Una formula del libro que se puede forzar: la dejo PermitirForzar o ya se forzo antes; no las de matriz ni las fijas.</summary>
    private static bool SePuedeForzar(HojaCalculo h, long k, Celda cel) =>
        cel.DelLibro is not null || (h.Forzables?.Contains(k) == true && !cel.Matricial && !cel.Fija);

    private readonly HashSet<HojaCalculo> _reglaVista = new();

    /// <summary>
    /// Se escribe encima de una formula que nadie ha marcado como forzable (la app de la hoja no se ha armado con este
    /// calculo: otro libro abierto, una copia): se lee el formato del archivo una vez por hoja y se aplica la misma regla
    /// que la app (CeldasForzables). Las macros no lo hacen (escriben como Excel).
    /// </summary>
    private bool ReglaDeForzar(HojaCalculo h, long k, Celda cel)
    {
        if (Ruta is null || !_reglaVista.Add(h))
        {
            return false;
        }

        try
        {
            CeldasForzables.De(this, LibroConFormato.Abrir(Ruta), h.Nombre);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or XmlException or UnauthorizedAccessException)
        {
            return false;
        }

        return SePuedeForzar(h, k, cel);
    }

    /// <summary>Antes de escribir a mano encima de la formula del libro: se guarda (para ↺ automatico) y sus copias se sueltan.</summary>
    private void Forzar(HojaCalculo h, long k, Celda cel, int fila, int columna)
    {
        cel.DelLibro ??= TextoDeFormula(h, fila, columna)?[1..];
        (h.Forzables ??= new HashSet<long>()).Add(k);
        SoltarCopias(h, cel);
        cel.Automatica = false;
        FormulasCambiaron();
    }

    /// <summary>↺ automatico: vuelve la formula del libro que se habia reemplazado.</summary>
    private void Automatico(HojaCalculo h, long k, Celda cel)
    {
        cel.Formula = true;
        cel.Texto = cel.DelLibro;
        cel.DelLibro = null;
        cel.Maestra = null;
        cel.Arbol = null;
        cel.Preparada = false;
        cel.Fija = false;
        cel.Matricial = false;
        cel.Generacion = -1;
        cel.Editada = true;
        cel.Automatica = true;
        (h.Forzables ??= new HashSet<long>()).Add(k);
        _cambiosSinGuardar = true;
        FormulasCambiaron();
        TodoCambia();
        _invalidadas = -1;
    }

    /// <summary>
    /// Una formula se quito o volvio: lo que se saco de las formulas («¿de dónde sale?», que hojas usa cada hoja)
    /// se vuelve a sacar. El juego de datos (EsDato) no cambia, porque cuenta tambien las formulas forzadas:
    /// basta otra referencia (su huella), sin volver a recorrer el libro.
    /// </summary>
    private void FormulasCambiaron()
    {
        if (_usadas is not null)
        {
            _usadas = new Dictionary<HojaCalculo, HashSet<(int Fila, int Columna)>>(_usadas);
        }
    }

    /// <summary>«=IF(A1>0, 1, 0)» y «IF(A1>0,1,0)» son la misma formula: sin el igual, sin espacios fuera de las comillas y sin mayusculas.</summary>
    internal static bool EsLaFormula(string? escrito, string formula)
    {
        var t = (escrito ?? string.Empty).Trim();

        if (!t.StartsWith('=') || t.Length < 2)
        {
            return false;
        }

        return string.Equals(Normal(t[1..]), Normal(formula.TrimStart('=')), StringComparison.Ordinal);

        static string Normal(string f)
        {
            var sb = new StringBuilder(f.Length);
            var enComillas = false;

            foreach (var ch in f)
            {
                if (ch == '"')
                {
                    enComillas = !enComillas;
                }

                if (!enComillas && char.IsWhiteSpace(ch))
                {
                    continue;
                }

                sb.Append(enComillas ? ch : char.ToUpperInvariant(ch));
            }

            return sb.ToString();
        }
    }

    /// <summary>El arbol de una formula forzada (para lo que usa y lo que daria), o null si no se entiende.</summary>
    private Nodo? ArbolDeForzada(string formula)
    {
        if (_arbolesForzados.TryGetValue(formula, out var a))
        {
            return a;
        }

        try
        {
            a = LectorFormula.Leer(formula, this);
        }
        catch (FormulaInvalida)
        {
            a = null;
        }

        _arbolesForzados[formula] = a;
        return a;
    }

    // ------------------------------------------------------------------ lo que pone CadLink mismo (no el usuario)

    /// <summary>
    /// CadLink pone un numero encima de una formula del libro que no es de las que el usuario fuerza (FSit y FRes de ESPECTRO
    /// (ER) «como PRODISIS», RespuestaEnRocaDeHoja), con el mismo mecanismo: la formula se guarda para volver a ella. Despues
    /// la celda no queda como forzable para el usuario (sigue siendo un resultado de la hoja). False si la celda no tiene
    /// formula del libro (ni guardada).
    /// </summary>
    internal bool ForzarDesdeCadLink(string hoja, int fila, int columna, double valor)
    {
        if (Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var cel)
            || (cel.DelLibro is null && (!cel.Formula || cel.Matricial || cel.Fija)))
        {
            return false;
        }

        // Ya tiene ese valor: no se escribe (ni se recalcula).
        // (Con tolerancia: el valor leido del archivo y el recalculado pueden diferir en el ultimo bit, y entonces cada vez que se abria
        // la copia quedaba «con cambios sin guardar», y la memoria esperaba un guardado sin fin.)
        if (cel.DelLibro is not null && !cel.Formula && cel.Valor is double ya && Math.Abs(ya - valor) <= 1e-12 * Math.Max(1, Math.Abs(valor)))
        {
            return true;
        }

        var k = HojaCalculo.Clave(fila, columna);
        var era = h.Forzables?.Contains(k) == true;
        (h.Forzables ??= new HashSet<long>()).Add(k);

        try
        {
            return EscribirCelda(hoja, fila, columna, valor.ToString("R", CultureInfo.InvariantCulture), out _);
        }
        finally
        {
            if (!era)
            {
                h.Forzables.Remove(k);
            }
        }
    }

    /// <summary>Lo que puso CadLink se quita: vuelve la formula del libro (como ↺ automatico). True si estaba puesto.</summary>
    internal bool AutomaticoDesdeCadLink(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var cel) || cel.DelLibro is null)
        {
            return false;
        }

        // Ya no es forzable (las que el libro presenta como dato las vuelve a marcar la app de la hoja, CeldasForzables).
        var k = HojaCalculo.Clave(fila, columna);
        Automatico(h, k, cel);
        h.Forzables?.Remove(k);
        return true;
    }

    // ------------------------------------------------------------------ la parte de CadLink en el archivo

    /// <summary>
    /// Lee la parte de CadLink (customXml) con las formulas forzadas. Una celda que ahora tiene formula (alguien
    /// escribio otra en Excel) no se toma: lo que dice la parte ya no es de ella.
    /// </summary>
    private void LeerForzadas(ZipArchive zip)
    {
        foreach (var e in zip.Entries)
        {
            if (!EsParteDeDatos(e.FullName) || LeerParte(e) is not { } doc
                || doc.DocumentElement is not { NamespaceURI: UrnDeForzadas } raiz)
            {
                continue;
            }

            foreach (XmlElement x in raiz.GetElementsByTagName("celda", UrnDeForzadas))
            {
                var hoja = x.GetAttribute("hoja");
                var formula = x.InnerText;

                if (Hoja(hoja) is not { } h || formula.Length == 0 || !LibroConFormato.Referencia(x.GetAttribute("ref"), out var f, out var c))
                {
                    continue;
                }

                var k = HojaCalculo.Clave(f, c);

                if (h.Celdas.TryGetValue(k, out var cel) && cel.Formula)
                {
                    continue;
                }

                if (cel is null)
                {
                    cel = new Celda();
                    h.Celdas[k] = cel;
                }

                cel.DelLibro = formula;
                (h.Forzables ??= new HashSet<long>()).Add(k);
            }
        }
    }

    /// <summary>«customXml/item3.xml» (no sus itemProps ni sus relaciones).</summary>
    private static bool EsParteDeDatos(string nombre) =>
        Regex.IsMatch(nombre, @"^customXml/item\d+\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static XmlDocument? LeerParte(ZipArchiveEntry e)
    {
        try
        {
            using var s = e.Open();
            var doc = new XmlDocument { XmlResolver = null };
            using var r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            doc.Load(r);
            return doc;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>
    /// Al guardar: la parte de CadLink con las formulas forzadas de ahora; se agrega, se cambia o se quita (con su
    /// itemProps, sus relaciones, la del libro y su tipo). Si no cambio, no se toca.
    /// </summary>
    internal static void PonerForzadas(EscritorLibro.PartesNuevas partes, LibroCalculo libro)
    {
        var forzadas = libro.CeldasForzadas();
        PonerParte(partes, UrnDeForzadas, IdDeLaParte, forzadas.Count == 0 ? null : XmlDeForzadas(forzadas));
    }

    /// <summary>
    /// Una parte de CadLink (customXml/itemN.xml) con su espacio de nombres «urn»: con «xml» se agrega o se cambia (si cambio);
    /// con null se quita con todo lo suyo (itemProps, relaciones, la del libro y su tipo). Las formulas forzadas y los datos de
    /// CadLink (LibroCalculo.Datos.cs) van cada uno en la suya.
    /// </summary>
    internal static void PonerParte(EscritorLibro.PartesNuevas partes, string urn, string itemId, string? xml)
    {
        string? actual = null;

        foreach (var n in partes.Nombres().Where(EsParteDeDatos).ToList())
        {
            if (partes.Texto(n) is { } t && t.Contains(urn, StringComparison.Ordinal))
            {
                actual = n;
                break;
            }
        }

        if (xml is null)
        {
            if (actual is not null)
            {
                QuitarParte(partes, actual);
            }

            return;
        }

        if (actual is not null)
        {
            if (partes.Texto(actual) != xml)
            {
                partes.Cambiar(actual, xml);
            }

            return;
        }

        // Una parte nueva, con el primer numero libre (Excel numera las suyas igual).
        var ya = new HashSet<string>(partes.Nombres(), StringComparer.OrdinalIgnoreCase);
        var i = 1;

        while (ya.Contains("customXml/item" + i.ToString(CultureInfo.InvariantCulture) + ".xml")
               || ya.Contains("customXml/itemProps" + i.ToString(CultureInfo.InvariantCulture) + ".xml"))
        {
            i++;
        }

        var num = i.ToString(CultureInfo.InvariantCulture);
        var item = "customXml/item" + num + ".xml";
        partes.Cambiar(item, xml);
        partes.Cambiar("customXml/itemProps" + num + ".xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"no\"?>\r\n<ds:datastoreItem ds:itemID=\"" + itemId +
            "\" xmlns:ds=\"http://schemas.openxmlformats.org/officeDocument/2006/customXml\"><ds:schemaRefs><ds:schemaRef ds:uri=\"" + urn +
            "\"/></ds:schemaRefs></ds:datastoreItem>");
        partes.Cambiar("customXml/_rels/item" + num + ".xml.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXmlProps\" Target=\"itemProps" + num + ".xml\"/></Relationships>");

        if (partes.Texto("xl/_rels/workbook.xml.rels") is { } rels)
        {
            var ids = new HashSet<string>(Regex.Matches(rels, "\\bId=\"([^\"]+)\"").Select(m => m.Groups[1].Value), StringComparer.Ordinal);
            var n = 1;

            while (ids.Contains("rId" + n.ToString(CultureInfo.InvariantCulture)))
            {
                n++;
            }

            partes.Cambiar("xl/_rels/workbook.xml.rels", rels.Replace("</Relationships>",
                "<Relationship Id=\"rId" + n.ToString(CultureInfo.InvariantCulture) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml\" Target=\"../" + item + "\"/></Relationships>"));
        }

        if (partes.Texto("[Content_Types].xml") is { } tipos)
        {
            var nuevo = tipos;

            if (!Regex.IsMatch(tipos, "<Override\\b[^>]*PartName=\"/customXml/itemProps" + num + "\\.xml\"", RegexOptions.IgnoreCase))
            {
                nuevo = nuevo.Replace("</Types>", "<Override PartName=\"/customXml/itemProps" + num + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.customXmlProperties+xml\"/></Types>");
            }

            // La parte va como «application/xml»: casi todos los libros lo dicen para toda la extension .xml.
            if (!Regex.IsMatch(tipos, "<Default\\b[^>]*Extension=\"xml\"", RegexOptions.IgnoreCase))
            {
                nuevo = nuevo.Replace("</Types>", "<Override PartName=\"/" + item + "\" ContentType=\"application/xml\"/></Types>");
            }

            if (nuevo != tipos)
            {
                partes.Cambiar("[Content_Types].xml", nuevo);
            }
        }
    }

    /// <summary>Ya no hay formulas forzadas: la parte de CadLink se va con todo lo suyo.</summary>
    private static void QuitarParte(EscritorLibro.PartesNuevas partes, string item)
    {
        var num = Regex.Match(item, @"(\d+)\.xml$").Groups[1].Value;
        var props = "customXml/itemProps" + num + ".xml";
        partes.Borrar(item);
        partes.Borrar(props);
        partes.Borrar("customXml/_rels/item" + num + ".xml.rels");

        if (partes.Texto("xl/_rels/workbook.xml.rels") is { } rels)
        {
            var sin = Regex.Replace(rels, "<Relationship\\b(?=[^>]*Target=\"(?:\\.\\./|/)" + Regex.Escape(item) + "\")[^>]*/>", string.Empty, RegexOptions.IgnoreCase);

            if (sin != rels)
            {
                partes.Cambiar("xl/_rels/workbook.xml.rels", sin);
            }
        }

        if (partes.Texto("[Content_Types].xml") is { } tipos)
        {
            var sin = Regex.Replace(tipos, "<Override\\b(?=[^>]*PartName=\"/(?:" + Regex.Escape(props) + "|" + Regex.Escape(item) + ")\")[^>]*/>", string.Empty, RegexOptions.IgnoreCase);

            if (sin != tipos)
            {
                partes.Cambiar("[Content_Types].xml", sin);
            }
        }
    }

    /// <summary>La parte: una celda por formula forzada, con su hoja, su celda y la formula del libro (sin «=»).</summary>
    internal static string XmlDeForzadas(IEnumerable<(string Hoja, int Fila, int Columna, string Formula)> forzadas)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n");
        sb.Append("<formulasForzadas xmlns=\"").Append(UrnDeForzadas).Append("\">");

        foreach (var (hoja, f, c, formula) in forzadas)
        {
            sb.Append("<celda hoja=\"").Append(Esc(hoja).Replace("\"", "&quot;")).Append("\" ref=\"")
              .Append(LibroConFormato.NombreColumna(c)).Append(f.ToString(CultureInfo.InvariantCulture)).Append("\">")
              .Append(Esc(formula)).Append("</celda>");
        }

        return sb.Append("</formulasForzadas>").ToString();

        // Lo que el XML no admite tal cual (y los caracteres de control, que no se escriben).
        static string Esc(string t) => new string(t.Where(ch => ch >= 0x20 || ch is '\t' or '\n' or '\r').ToArray())
            .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
