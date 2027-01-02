using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LECTOR DE LIBROS DE EXCEL CON FORMATO (.xlsx / .xlsm)
//
//  Hermano de CadLink.Revit.Nucleo.LibroExcel, que solo lee valores. Este lee ademas lo que
//  hace falta para que la hoja se vea IGUAL en la memoria: el estilo de cada celda, las
//  celdas combinadas, el ancho de las columnas, el alto de los renglones, lo oculto y el
//  area de impresion.
//
//  Las hojas se leen con XmlReader, sin cargar el XML entero: la revision de muros trae 70
//  hojas y casi un millon de formulas, y solo se leen las que la memoria pide.
//
//  Igual que el otro lector: se lee lo que Excel GUARDO como resultado de las formulas. Lo
//  que se esta escribiendo en Excel y todavia no se guarda llega aparte, «en vivo», por COM
//  (ver CadLink.App/ExcelEnVivo.cs), y se sobrepone a estos valores.
// ============================================================================

/// <summary>Una celda: su valor guardado y su indice de estilo.</summary>
public readonly record struct CeldaFormato(object? Valor, int Estilo, bool EsFormula);

/// <summary>Una hoja del libro tal como la guardo Excel.</summary>
public sealed class HojaConFormato
{
    internal HojaConFormato(string nombre) => Nombre = nombre;

    public string Nombre { get; }

    public Dictionary<(int Fila, int Columna), CeldaFormato> Celdas { get; } = new();

    /// <summary>Ancho de columna en «caracteres» de Excel, por columna (1 = A).</summary>
    public Dictionary<int, double> Anchos { get; } = new();

    public HashSet<int> ColumnasOcultas { get; } = new();

    /// <summary>Estilo por columna, para las celdas que no estan escritas.</summary>
    public Dictionary<int, int> EstiloColumna { get; } = new();

    /// <summary>Alto de renglon en puntos, por renglon (1 = primero).</summary>
    public Dictionary<int, double> Altos { get; } = new();

    public HashSet<int> FilasOcultas { get; } = new();

    public Dictionary<int, int> EstiloFila { get; } = new();

    public List<RangoCeldas> Combinadas { get; } = new();

    /// <summary>
    /// Las graficas, imagenes y cuadros de texto que se imprimen con la hoja, con las celdas que
    /// tapan (sin los botones de macro ni los controles de formulario, que no se imprimen). Al
    /// partir una hoja en paginas no se corta a media grafica, y los renglones que solo tienen
    /// un dibujo (la formula de los momentos torsionantes) no se toman por vacios.
    /// </summary>
    public List<DibujoEnHoja> Dibujos { get; } = new();

    /// <summary>
    /// Las graficas de la hoja con su definicion (series, rangos, ejes y colores), para dibujarlas
    /// en vivo en la app de la hoja (GraficasDeHoja). Tambien las que no se imprimen.
    /// </summary>
    public List<GraficaExcel> Graficas { get; } = new();

    /// <summary>En las unidades del «width» de &lt;col&gt;; 9.140625 son los 64 px de una columna normal.</summary>
    public double AnchoPorOmision { get; internal set; } = 9.140625;

    public double AltoPorOmision { get; internal set; } = 15;

    /// <summary>El estilo que tiene una posicion: el de la celda, o el del renglon, o el de la columna.</summary>
    public int EstiloEn(int fila, int columna)
    {
        if (Celdas.TryGetValue((fila, columna), out var c))
        {
            return c.Estilo;
        }

        if (EstiloFila.TryGetValue(fila, out var sf))
        {
            return sf;
        }

        return EstiloColumna.TryGetValue(columna, out var sc) ? sc : 0;
    }

    public double AnchoColumna(int columna) => Anchos.TryGetValue(columna, out var a) ? a : AnchoPorOmision;

    public double AltoFila(int fila) => Altos.TryGetValue(fila, out var a) ? a : AltoPorOmision;
}

/// <summary>Un dibujo de la hoja que se imprime («Gráfico 2», «Imagen 3»...) y las celdas que tapa.</summary>
public sealed record DibujoEnHoja(string Nombre, RangoCeldas Celdas, bool EsGrafica);

/// <summary>Un rango rectangular de celdas, en numeros (1 = A, 1 = primer renglon).</summary>
public readonly record struct RangoCeldas(int Fila1, int Columna1, int Fila2, int Columna2)
{
    public bool Contiene(int fila, int columna) =>
        fila >= Fila1 && fila <= Fila2 && columna >= Columna1 && columna <= Columna2;

    public bool Toca(RangoCeldas o) =>
        o.Fila1 <= Fila2 && o.Fila2 >= Fila1 && o.Columna1 <= Columna2 && o.Columna2 >= Columna1;

    public int Filas => Fila2 - Fila1 + 1;

    public int Columnas => Columna2 - Columna1 + 1;

    public override string ToString() =>
        $"{LibroConFormato.NombreColumna(Columna1)}{Fila1}:{LibroConFormato.NombreColumna(Columna2)}{Fila2}";

    /// <summary>Lee «A1:K40», «$A$1:$K$40» o «B7» (una sola celda).</summary>
    public static bool TryParse(string? texto, out RangoCeldas rango)
    {
        rango = default;

        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var t = texto.Replace("$", string.Empty).Trim();
        var excl = t.LastIndexOf('!');

        if (excl >= 0)
        {
            t = t[(excl + 1)..];
        }

        var partes = t.Split(':');

        if (!LibroConFormato.Referencia(partes[0], out var f1, out var c1))
        {
            return false;
        }

        var f2 = f1;
        var c2 = c1;

        if (partes.Length > 1 && !LibroConFormato.Referencia(partes[1], out f2, out c2))
        {
            return false;
        }

        rango = new RangoCeldas(Math.Min(f1, f2), Math.Min(c1, c2), Math.Max(f1, f2), Math.Max(c1, c2));
        return true;
    }
}

/// <summary>Una hoja tal como esta en el libro: nombre, si esta oculta y su area de impresion.</summary>
/// <remarks>
/// «FilasDeTitulo» y «ColumnasDeTitulo»: lo que Excel repite en cada pagina impresa
/// («Imprimir titulos»: renglones $4:$8, columnas $A:$A), o null. La memoria los repite igual
/// en cada pedazo de la tabla (TablaDeHoja.Piezas).
/// </remarks>
public sealed record InfoHoja(string Nombre, bool Oculta, IReadOnlyList<RangoCeldas> AreaDeImpresion)
{
    public (int Desde, int Hasta)? FilasDeTitulo { get; init; }

    public (int Desde, int Hasta)? ColumnasDeTitulo { get; init; }
}

public sealed class LibroConFormato
{
    private readonly Dictionary<string, byte[]> _partes;
    private readonly Dictionary<string, string> _rutaDeHoja;
    private readonly List<string> _comunes;
    private readonly Dictionary<string, HojaConFormato> _leidas = new(StringComparer.Ordinal);

    private readonly List<InfoHoja> _hojas;

    private LibroConFormato(Dictionary<string, byte[]> partes, List<InfoHoja> hojas, Dictionary<string, string> rutas,
        List<string> comunes, EstilosExcel estilos, bool fecha1904)
    {
        _partes = partes;
        _hojas = hojas;
        _rutaDeHoja = rutas;
        _comunes = comunes;
        Estilos = estilos;
        Fecha1904 = fecha1904;
    }

    public IReadOnlyList<InfoHoja> Hojas => _hojas;

    /// <summary>
    /// Cambia el area de impresion de una hoja solo en lo leido (el archivo no se toca): la de
    /// un libro que se copio con una version anterior de CadLink (CatalogoMemoria.PonerAreasNuevas).
    /// Se llama recien leido el libro, antes de compartirlo.
    /// </summary>
    public void CambiarAreaDeImpresion(string hoja, IReadOnlyList<RangoCeldas> areas, (int Desde, int Hasta)? filasDeTitulo)
    {
        var i = _hojas.FindIndex(h => h.Nombre == hoja);

        if (i >= 0)
        {
            _hojas[i] = _hojas[i] with { AreaDeImpresion = areas, FilasDeTitulo = filasDeTitulo };
        }
    }

    /// <summary>Los nombres del libro (de todo el libro, no de una hoja) que son un rango: hoja y rango.</summary>
    public IReadOnlyDictionary<string, (string Hoja, RangoCeldas Rango)> Nombres { get; private init; } =
        new Dictionary<string, (string Hoja, RangoCeldas Rango)>();

    public EstilosExcel Estilos { get; }

    /// <summary>El libro cuenta las fechas desde 1904 (libros viejos de Mac).</summary>
    public bool Fecha1904 { get; }

    /// <summary>
    /// Los resultados de las formulas que calculo CadLink (hoja → celda → valor), para un libro
    /// que no trae los de Excel (lo guardo otro programa y pide recalcular al abrir): ganan
    /// sobre lo guardado. Se pone recien leido el libro, antes de pedir sus hojas.
    /// </summary>
    public Func<string, IReadOnlyDictionary<(int Fila, int Columna), object?>?>? Calculados { get; set; }

    public InfoHoja? Info(string hoja) => Hojas.FirstOrDefault(h => h.Nombre == hoja)
                                          ?? Hojas.FirstOrDefault(h => string.Equals(h.Nombre, hoja, StringComparison.OrdinalIgnoreCase));

    /// <summary>Abre el libro. Se deja leer aunque este abierto en Excel.</summary>
    public static LibroConFormato Abrir(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var libro = Leer(fs);
        libro.Ruta = ruta;
        return libro;
    }

    /// <summary>
    /// El archivo de donde se leyo (Abrir), o null si se leyo de un flujo. Las imagenes de los
    /// dibujos (xl/media) no se guardan en memoria con lo demas: pesan megas en el libro de sismo y
    /// casi nunca hacen falta; el dibujante de la hoja (DibujosDeHoja) las lee de aqui cuando dibuja.
    /// </summary>
    internal string? Ruta { get; set; }

    /// <summary>La parte del tema del libro (xl/theme/theme1.xml), la que leyo EstilosExcel.</summary>
    internal string RutaDelTema { get; private init; } = "xl/theme/theme1.xml";

    /// <summary>Una parte XML del libro que se guardo al leerlo (hojas, dibujos y sus relaciones, tema), o null.</summary>
    internal byte[]? Parte(string ruta) => _partes.TryGetValue(ruta, out var b) ? b : null;

    /// <summary>La parte de la hoja («xl/worksheets/sheet3.xml»), o null.</summary>
    internal string? ParteDeHoja(string hoja) => Info(hoja) is { } i && _rutaDeHoja.TryGetValue(i.Nombre, out var r) ? r : null;

    /// <summary>¿La hoja trae un dibujo (formas, imagenes, graficas o botones)? Sin leer la hoja: por sus relaciones.</summary>
    internal bool TieneDibujo(string hoja)
    {
        if (ParteDeHoja(hoja) is not { } parte)
        {
            return false;
        }

        var corte = parte.LastIndexOf('/');
        var rels = parte[..(corte + 1)] + "_rels/" + parte[(corte + 1)..] + ".rels";
        return _partes.TryGetValue(rels, out var b) && System.Text.Encoding.UTF8.GetString(b).Contains("/relationships/drawing", StringComparison.Ordinal);
    }

    /// <summary>
    /// Una parte que no se guarda en memoria (una imagen de xl/media), leida del archivo; null si el
    /// libro no se abrio de un archivo, si ya no esta o si no la trae.
    /// </summary>
    internal byte[]? LeerDelArchivo(string parte)
    {
        if (Ruta is null || !File.Exists(Ruta))
        {
            return null;
        }

        try
        {
            using var fs = new FileStream(Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var e = zip.GetEntry(parte) ?? zip.Entries.FirstOrDefault(x => string.Equals(x.FullName.Replace('\\', '/'), parte, StringComparison.OrdinalIgnoreCase));

            if (e is null)
            {
                return null;
            }

            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static LibroConFormato Leer(Stream flujo)
    {
        var partes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var zip = new ZipArchive(flujo, ZipArchiveMode.Read, leaveOpen: true);

            foreach (var e in zip.Entries)
            {
                var n = e.FullName.Replace('\\', '/');

                if (!n.StartsWith("xl/", StringComparison.OrdinalIgnoreCase)
                    || !(n.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // Lo que no hace falta para pintar celdas se salta: imagenes, VBA, etc. Del dibujo
                // de cada hoja (xl/drawings/drawingN.xml, unos cuantos KB) se lee donde esta cada
                // grafica o imagen, para no partir las paginas a media grafica; y de las graficas,
                // su definicion (xl/charts/chartN.xml y las relaciones del dibujo que llevan a
                // ella), para dibujarlas en vivo en la app de la hoja. Sus estilos y colores
                // (styleN, colorsN) y las imagenes no se leen.
                var esGrafica = System.Text.RegularExpressions.Regex.IsMatch(n, @"^xl/charts/chart\d+\.xml$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                var esRelDeDibujo = System.Text.RegularExpressions.Regex.IsMatch(n, @"^xl/drawings/_rels/drawing\d+\.xml\.rels$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

                if ((n.StartsWith("xl/charts/", StringComparison.OrdinalIgnoreCase) && !esGrafica)
                    || (n.StartsWith("xl/drawings/", StringComparison.OrdinalIgnoreCase) && !EsDibujoDeHoja(n) && !esRelDeDibujo)
                    || n.StartsWith("xl/pivot", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)
                    || n.Contains("calcChain", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using var s = e.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                partes[n] = ms.ToArray();
            }
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("El archivo no es un libro de Excel (.xlsx o .xlsm).");
        }

        if (!partes.TryGetValue("xl/workbook.xml", out var libro))
        {
            throw new InvalidDataException("El archivo no es un libro de Excel: le falta xl/workbook.xml.");
        }

        var wb = CargarXml(libro);
        XNamespace m = wb.Root!.Name.Namespace;
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        if (partes.TryGetValue("xl/_rels/workbook.xml.rels", out var rels))
        {
            foreach (var rel in CargarXml(rels).Root!.Elements())
            {
                var id = (string?)rel.Attribute("Id");
                var t = (string?)rel.Attribute("Target");

                if (id is null || t is null)
                {
                    continue;
                }

                t = t.Replace('\\', '/');
                t = t.StartsWith("/", StringComparison.Ordinal) ? t.TrimStart('/') : "xl/" + t;
                destinos[id] = t;
            }
        }

        var hojas = new List<(string Nombre, bool Oculta)>();
        var rutas = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var h in wb.Root.Element(m + "sheets")?.Elements(m + "sheet") ?? Enumerable.Empty<XElement>())
        {
            var nombre = (string?)h.Attribute("name") ?? string.Empty;
            var id = (string?)h.Attribute(r + "id");
            var estado = (string?)h.Attribute("state") ?? "visible";

            // El orden de la lista importa: localSheetId del area de impresion es este indice.
            hojas.Add((nombre, estado != "visible"));

            if (id is not null && destinos.TryGetValue(id, out var ruta))
            {
                rutas[nombre] = ruta;
            }
        }

        var areas = new Dictionary<int, List<RangoCeldas>>();
        var titulos = new Dictionary<int, ((int, int)? Filas, (int, int)? Columnas)>();
        var nombres = new Dictionary<string, (string Hoja, RangoCeldas Rango)>(StringComparer.OrdinalIgnoreCase);

        foreach (var dn in wb.Root.Element(m + "definedNames")?.Elements(m + "definedName") ?? Enumerable.Empty<XElement>())
        {
            // Los nombres del libro que apuntan a un rango de una hoja («SISMOX» = DATOS!$D$5:$E$1005).
            if ((string?)dn.Attribute("name") is { } nom && !nom.StartsWith("_xlnm.", StringComparison.Ordinal)
                && dn.Attribute("localSheetId") is null && RangoDeNombre(dn.Value) is { } rn)
            {
                nombres[nom] = rn;
            }

            if ((string?)dn.Attribute("name") == "_xlnm.Print_Titles"
                && int.TryParse((string?)dn.Attribute("localSheetId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var it))
            {
                titulos[it] = Titulos(dn.Value);
                continue;
            }

            if ((string?)dn.Attribute("name") != "_xlnm.Print_Area"
                || !int.TryParse((string?)dn.Attribute("localSheetId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ix))
            {
                continue;
            }

            var lista = new List<RangoCeldas>();

            // «'HOJA 1'!$A$1:$O$60,'HOJA 1'!$A$62:$O$120»: varias areas separadas por coma.
            foreach (var parte in PartirAreas(dn.Value))
            {
                if (RangoCeldas.TryParse(parte, out var rg))
                {
                    lista.Add(rg);
                }
            }

            areas[ix] = lista;
        }

        var info = hojas.Select((h, i) => new InfoHoja(h.Nombre, h.Oculta,
            areas.TryGetValue(i, out var a) ? a : (IReadOnlyList<RangoCeldas>)Array.Empty<RangoCeldas>())
        {
            FilasDeTitulo = titulos.TryGetValue(i, out var t) ? t.Filas : null,
            ColumnasDeTitulo = titulos.TryGetValue(i, out var t2) ? t2.Columnas : null,
        }).ToList();

        var recalcular = wb.Root.Element(m + "calcPr")?.Attribute("fullCalcOnLoad") is { } fc
                         && (fc.Value == "1" || fc.Value == "true");

        var fecha1904 = wb.Root.Element(m + "workbookPr")?.Attribute("date1904") is { } d1904
                        && (d1904.Value == "1" || d1904.Value == "true");

        var comunes = new List<string>();

        if (partes.TryGetValue("xl/sharedStrings.xml", out var ss))
        {
            var sd = CargarXml(ss);
            XNamespace sm = sd.Root!.Name.Namespace;

            foreach (var si in sd.Root.Elements(sm + "si"))
            {
                comunes.Add(string.Concat(si.Descendants(sm + "t")
                    .Where(t => t.Parent?.Name.LocalName != "rPh")
                    .Select(t => t.Value)));
            }
        }

        var rutaEstilos = destinos.Values.FirstOrDefault(v => v.EndsWith("styles.xml", StringComparison.OrdinalIgnoreCase)) ?? "xl/styles.xml";
        var rutaTema = destinos.Values.FirstOrDefault(v => v.Contains("theme/", StringComparison.OrdinalIgnoreCase)) ?? "xl/theme/theme1.xml";

        var estilos = EstilosExcel.Leer(
            partes.TryGetValue(rutaEstilos, out var est) ? CargarXml(est) : null,
            partes.TryGetValue(rutaTema, out var tem) ? CargarXml(tem) : null);

        return new LibroConFormato(partes, info, rutas, comunes, estilos, fecha1904)
        {
            RecalcularAlAbrir = recalcular,
            Nombres = nombres,
            RutaDelTema = rutaTema,
        };
    }

    /// <summary>
    /// El libro lo guardo un programa que no es Excel y pide recalcular al abrirse: sus
    /// formulas no traen resultado guardado hasta que se abre y se guarda en Excel.
    /// </summary>
    public bool RecalcularAlAbrir { get; private init; }

    /// <summary>«DATOS!$D$5:$E$1005» o «'MI HOJA'!$A$1:$B$9»: hoja y rango; null si no es eso.</summary>
    internal static (string Hoja, RangoCeldas Rango)? RangoDeNombre(string texto)
    {
        var t = texto.Trim();
        var excl = t.LastIndexOf('!');

        if (excl <= 0 || t.Contains(',') || t.StartsWith("[", StringComparison.Ordinal) || t.Contains("#REF", StringComparison.Ordinal))
        {
            return null;
        }

        var hoja = t[..excl].Trim();

        if (hoja.Length > 1 && hoja[0] == '\'' && hoja[^1] == '\'')
        {
            hoja = hoja[1..^1].Replace("''", "'");
        }

        return RangoCeldas.TryParse(t[(excl + 1)..], out var r) && !hoja.Contains('[') ? (hoja, r) : null;
    }

    /// <summary>«'HOJA'!$A:$A,'HOJA'!$4:$8»: los renglones y las columnas que se repiten al imprimir.</summary>
    private static ((int, int)? Filas, (int, int)? Columnas) Titulos(string texto)
    {
        (int, int)? filas = null, columnas = null;

        foreach (var parte in PartirAreas(texto))
        {
            var t = parte.Replace("$", string.Empty).Trim();
            var excl = t.LastIndexOf('!');
            t = excl >= 0 ? t[(excl + 1)..] : t;
            var ab = t.Split(':');

            if (ab.Length != 2)
            {
                continue;
            }

            if (int.TryParse(ab[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var f1)
                && int.TryParse(ab[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var f2))
            {
                filas = (Math.Min(f1, f2), Math.Max(f1, f2));
            }
            else if (ab[0].All(char.IsLetter) && ab[1].All(char.IsLetter) && ab[0].Length is > 0 and <= 3 && ab[1].Length is > 0 and <= 3)
            {
                Referencia(ab[0] + "1", out _, out var c1);
                Referencia(ab[1] + "1", out _, out var c2);
                columnas = (Math.Min(c1, c2), Math.Max(c1, c2));
            }
        }

        return (filas, columnas);
    }

    private static IEnumerable<string> PartirAreas(string texto)
    {
        var sb = new StringBuilder();
        var comillas = false;

        foreach (var c in texto)
        {
            if (c == '\'')
            {
                comillas = !comillas;
            }

            if (c == ',' && !comillas)
            {
                yield return sb.ToString();
                sb.Clear();
                continue;
            }

            sb.Append(c);
        }

        if (sb.Length > 0)
        {
            yield return sb.ToString();
        }
    }

    private static XDocument CargarXml(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        return XDocument.Load(ms);
    }

    /// <summary>La hoja con ese nombre (exacto o sin distinguir mayusculas), o null.</summary>
    public HojaConFormato? Hoja(string nombre)
    {
        var info = Info(nombre);

        if (info is null)
        {
            return null;
        }

        // La ventana y la vista previa (en segundo plano) piden hojas del mismo libro a la vez:
        // el diccionario de hojas leidas no aguanta dos hilos sin candado.
        lock (_leidas)
        {
            if (_leidas.TryGetValue(info.Nombre, out var ya))
            {
                return ya;
            }

            if (!_rutaDeHoja.TryGetValue(info.Nombre, out var ruta) || !_partes.TryGetValue(ruta, out var bytes))
            {
                return null;
            }

            var hoja = LeerHoja(info.Nombre, bytes);
            LeerDibujos(hoja, ruta);

            if (Calculados?.Invoke(info.Nombre) is { } calculados)
            {
                foreach (var (pos, v) in calculados)
                {
                    if (hoja.Celdas.TryGetValue(pos, out var cel) && cel.EsFormula)
                    {
                        hoja.Celdas[pos] = cel with { Valor = v };
                    }
                }
            }
            _leidas[info.Nombre] = hoja;
            return hoja;
        }
    }

    private static bool EsDibujoDeHoja(string parte) =>
        System.Text.RegularExpressions.Regex.IsMatch(parte, @"^xl/drawings/drawing\d+\.xml$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Donde esta cada grafica, imagen o cuadro de texto de la hoja (en su dibujo,
    /// xl/drawings/drawingN.xml). Solo lo que se imprime: los botones de macro (formas con
    /// macro), los controles de formulario (van dentro de mc:AlternateContent, ocultos) y lo
    /// marcado para no imprimirse (fPrintsWithSheet="0") no cuentan.
    /// </summary>
    private void LeerDibujos(HojaConFormato hoja, string rutaHoja)
    {
        var barra = rutaHoja.LastIndexOf('/');
        var rels = $"{rutaHoja[..(barra + 1)]}_rels/{rutaHoja[(barra + 1)..]}.rels";

        if (!_partes.TryGetValue(rels, out var br))
        {
            return;
        }

        try
        {
            XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";

            foreach (var rel in CargarXml(br).Root!.Elements(pr + "Relationship"))
            {
                var tipo = (string?)rel.Attribute("Type") ?? string.Empty;
                var destino = (string?)rel.Attribute("Target");

                if (!tipo.EndsWith("/drawing", StringComparison.Ordinal) || destino is null
                    || (string?)rel.Attribute("TargetMode") == "External")
                {
                    continue;
                }

                var parteDibujo = ResolverParte(rutaHoja, destino);

                if (_partes.TryGetValue(parteDibujo, out var bd))
                {
                    var dibujo = CargarXml(bd);
                    hoja.Dibujos.AddRange(Anclas(hoja, dibujo));
                    LeerGraficas(hoja, parteDibujo, dibujo);
                }
            }
        }
        catch (XmlException)
        {
            // Un dibujo que no se entiende no impide leer las celdas.
        }
    }

    private static List<DibujoEnHoja> Anclas(HojaConFormato hoja, XDocument d)
    {
        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        var res = new List<DibujoEnHoja>();

        static double Emu(XAttribute? a) =>
            double.TryParse((string?)a, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;

        (int Col, double X, int Fila, double Y) Punto(XElement? e)
        {
            int Ent(string n) => int.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
            double Pt(string n) => double.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;
            return (Ent("col") + 1, Pt("colOff"), Ent("row") + 1, Pt("rowOff"));
        }

        // Hasta que renglon (o columna) llega algo que empieza en «desde» y mide «distancia» pt.
        static int Alcanza(int desde, double distancia, Func<int, double> tamano)
        {
            var i = desde;

            for (var vuelta = 0; vuelta < 20000; vuelta++, i++)
            {
                var t = tamano(i);

                if (distancia <= t + 0.01)
                {
                    break;
                }

                distancia -= t;
            }

            return i;
        }

        double Alto(int f) => hoja.FilasOcultas.Contains(f) ? 0 : hoja.AltoFila(f);
        double Ancho(int c) => hoja.ColumnasOcultas.Contains(c) ? 0 : TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c));

        foreach (var anc in d.Root!.Elements())
        {
            var dos = anc.Name == xdr + "twoCellAnchor";
            var una = anc.Name == xdr + "oneCellAnchor";

            if ((!dos && !una && anc.Name != xdr + "absoluteAnchor")
                || (string?)anc.Element(xdr + "clientData")?.Attribute("fPrintsWithSheet") is "0" or "false")
            {
                continue;
            }

            // La forma del ancla; un cuadro de texto con una ecuacion (la formula de Mo de los
            // momentos torsionantes) la trae dentro de mc:AlternateContent.
            bool EsForma(XElement e) => e.Name == xdr + "sp" || e.Name == xdr + "pic" || e.Name == xdr + "grpSp"
                                        || e.Name == xdr + "cxnSp" || e.Name == xdr + "graphicFrame";
            var forma = anc.Elements().FirstOrDefault(EsForma) ?? anc.Descendants().FirstOrDefault(EsForma);

            if (forma is null || ((string?)forma.Attribute("macro"))?.Length > 0
                || (string?)forma.Descendants(xdr + "cNvPr").FirstOrDefault()?.Attribute("hidden") is "1" or "true")
            {
                continue;
            }

            var nombre = (string?)forma.Descendants(xdr + "cNvPr").FirstOrDefault()?.Attribute("name") ?? string.Empty;
            RangoCeldas celdas;

            if (dos)
            {
                var (c1, _, f1, _) = Punto(anc.Element(xdr + "from"));
                var (c2, x2, f2, y2) = Punto(anc.Element(xdr + "to"));

                // Lo que llega justo al borde de arriba de un renglon (desplazamiento 0) no lo tapa.
                celdas = new RangoCeldas(f1, c1, Math.Max(f1, y2 > 0.5 ? f2 : f2 - 1), Math.Max(c1, x2 > 0.5 ? c2 : c2 - 1));
            }
            else
            {
                // Con su tamaño (ext): los renglones y columnas que alcanza desde donde empieza.
                var ext = anc.Element(xdr + "ext");
                var pos = anc.Element(xdr + "pos");
                var (c1, x1, f1, y1) = una ? Punto(anc.Element(xdr + "from")) : (1, Emu(pos?.Attribute("x")), 1, Emu(pos?.Attribute("y")));
                celdas = new RangoCeldas(f1, c1, Alcanza(f1, y1 + Emu(ext?.Attribute("cy")), Alto), Alcanza(c1, x1 + Emu(ext?.Attribute("cx")), Ancho));
            }

            res.Add(new DibujoEnHoja(nombre, celdas, forma.Name == xdr + "graphicFrame"));
        }

        return res;
    }

    /// <summary>
    /// Las graficas del dibujo de la hoja: cada graphicFrame con un c:chart, su parte chartN.xml
    /// (por las relaciones del dibujo) y las celdas que tapa. Una grafica que no se entiende no
    /// impide leer las demas ni la hoja.
    /// </summary>
    private void LeerGraficas(HojaConFormato hoja, string parteDibujo, XDocument dibujo)
    {
        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        XNamespace c = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";
        var barra = parteDibujo.LastIndexOf('/');
        var rels = $"{parteDibujo[..(barra + 1)]}_rels/{parteDibujo[(barra + 1)..]}.rels";

        if (!_partes.TryGetValue(rels, out var br))
        {
            return;
        }

        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var rel in CargarXml(br).Root!.Elements(pr + "Relationship"))
        {
            if (((string?)rel.Attribute("Type") ?? string.Empty).EndsWith("/chart", StringComparison.Ordinal)
                && (string?)rel.Attribute("Id") is { } id && (string?)rel.Attribute("Target") is { } t)
            {
                destinos[id] = ResolverParte(parteDibujo, t);
            }
        }

        if (destinos.Count == 0)
        {
            return;
        }

        int Ent(XElement? e, string n) => int.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;

        foreach (var anc in dibujo.Root!.Elements().Where(e => e.Name == xdr + "twoCellAnchor" || e.Name == xdr + "oneCellAnchor"))
        {
            foreach (var marco in anc.Descendants(xdr + "graphicFrame"))
            {
                var id = (string?)marco.Descendants(c + "chart").FirstOrDefault()?.Attribute(r + "id");

                if (id is null || !destinos.TryGetValue(id, out var parte) || !_partes.TryGetValue(parte, out var bc))
                {
                    continue;
                }

                var nombre = (string?)marco.Descendants(xdr + "cNvPr").FirstOrDefault()?.Attribute("name") ?? parte;
                var de = anc.Element(xdr + "from");
                var a = anc.Element(xdr + "to") ?? de;
                var celdas = new RangoCeldas(Ent(de, "row") + 1, Ent(de, "col") + 1, Math.Max(Ent(de, "row"), Ent(a, "row")) + 1,
                    Math.Max(Ent(de, "col"), Ent(a, "col")) + 1);

                try
                {
                    if (GraficasDeHoja.Leer(CargarXml(bc), nombre, celdas, Estilos.ColoresDelTema) is { } g)
                    {
                        hoja.Graficas.Add(g);
                    }
                }
                catch (Exception ex) when (ex is XmlException or FormatException or ArgumentException)
                {
                    // Una grafica que no se entiende se deja fuera de la app (sigue en el libro).
                }
            }
        }
    }

    /// <summary>«../drawings/drawing9.xml» desde «xl/worksheets/sheet9.xml» = «xl/drawings/drawing9.xml».</summary>
    internal static string ResolverParte(string origen, string destino)
    {
        destino = destino.Replace('\\', '/');

        if (destino.StartsWith('/'))
        {
            return destino.TrimStart('/');
        }

        var pila = origen.Split('/').SkipLast(1).ToList();

        foreach (var p in destino.Split('/'))
        {
            if (p == "..")
            {
                if (pila.Count > 0)
                {
                    pila.RemoveAt(pila.Count - 1);
                }
            }
            else if (p.Length > 0 && p != ".")
            {
                pila.Add(p);
            }
        }

        return string.Join("/", pila);
    }

    private HojaConFormato LeerHoja(string nombre, byte[] bytes)
    {
        var hoja = new HojaConFormato(nombre);
        var ajustes = new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = false, DtdProcessing = DtdProcessing.Prohibit };

        using var ms = new MemoryStream(bytes);
        using var xr = XmlReader.Create(ms, ajustes);

        var filaActual = 0;
        var colSiguiente = 1;
        double? baseAncho = null;

        while (xr.Read())
        {
            if (xr.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (xr.LocalName)
            {
                case "sheetFormatPr":
                {
                    if (Doble(xr.GetAttribute("defaultColWidth")) is { } dcw)
                    {
                        hoja.AnchoPorOmision = dcw;
                    }
                    else if (Doble(xr.GetAttribute("baseColWidth")) is { } bcw)
                    {
                        baseAncho = bcw;
                    }

                    if (Doble(xr.GetAttribute("defaultRowHeight")) is { } drh)
                    {
                        hoja.AltoPorOmision = drh;
                    }

                    break;
                }
                case "col":
                {
                    var min = Entero(xr.GetAttribute("min")) ?? 0;
                    var max = Entero(xr.GetAttribute("max")) ?? min;
                    var ancho = Doble(xr.GetAttribute("width"));
                    var oculta = Verdad(xr.GetAttribute("hidden"));
                    var estilo = Entero(xr.GetAttribute("style"));

                    // Un <col> puede cubrir hasta la columna 16384: se recorta a algo razonable.
                    max = Math.Min(max, min + 1000);

                    for (var c = min; c <= max; c++)
                    {
                        if (ancho is { } a)
                        {
                            hoja.Anchos[c] = a;
                        }

                        if (oculta)
                        {
                            hoja.ColumnasOcultas.Add(c);
                        }

                        if (estilo is { } s && s != 0)
                        {
                            hoja.EstiloColumna[c] = s;
                        }
                    }

                    break;
                }
                case "row":
                {
                    filaActual = Entero(xr.GetAttribute("r")) ?? (filaActual + 1);
                    colSiguiente = 1;

                    if (Verdad(xr.GetAttribute("customHeight")) || xr.GetAttribute("ht") is not null)
                    {
                        if (Doble(xr.GetAttribute("ht")) is { } ht)
                        {
                            hoja.Altos[filaActual] = ht;
                        }
                    }

                    if (Verdad(xr.GetAttribute("hidden")))
                    {
                        hoja.FilasOcultas.Add(filaActual);
                    }

                    if (Verdad(xr.GetAttribute("customFormat")) && Entero(xr.GetAttribute("s")) is { } sf)
                    {
                        hoja.EstiloFila[filaActual] = sf;
                    }

                    break;
                }
                case "c":
                {
                    int fila, col;
                    var refe = xr.GetAttribute("r");

                    if (refe is null || !Referencia(refe, out fila, out col))
                    {
                        fila = filaActual;
                        col = colSiguiente;
                    }

                    colSiguiente = col + 1;
                    var tipo = xr.GetAttribute("t") ?? "n";
                    var estilo = Entero(xr.GetAttribute("s")) ?? 0;
                    LeerCelda(xr, tipo, out var valor, out var formula);

                    if (valor is null && !formula && estilo == 0)
                    {
                        break;
                    }

                    hoja.Celdas[(fila, col)] = new CeldaFormato(valor, estilo, formula);
                    break;
                }
                case "mergeCell":
                {
                    if (RangoCeldas.TryParse(xr.GetAttribute("ref"), out var rg))
                    {
                        hoja.Combinadas.Add(rg);
                    }

                    break;
                }
            }
        }

        if (baseAncho is { } b)
        {
            // Sin defaultColWidth, Excel toma baseColWidth caracteres de 7 px mas 5 px de margen,
            // redondeado hacia arriba a multiplo de 8 px (8 -> 64 px), y lo guarda en las mismas
            // unidades que el «width» de <col>: pixeles / 7.
            var px = Math.Ceiling(((b * 7) + 5) / 8) * 8;
            hoja.AnchoPorOmision = px / 7;
        }

        return hoja;
    }

    /// <summary>Lee el contenido de un &lt;c&gt; y deja el lector en su cierre.</summary>
    private void LeerCelda(XmlReader xr, string tipo, out object? valor, out bool formula)
    {
        valor = null;
        formula = false;

        if (xr.IsEmptyElement)
        {
            return;
        }

        string? v = null;
        StringBuilder? enLinea = null;
        var profundidad = xr.Depth;

        while (xr.Read())
        {
            if (xr.NodeType == XmlNodeType.EndElement && xr.Depth == profundidad)
            {
                break;
            }

            if (xr.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (xr.LocalName)
            {
                case "f":
                    formula = true;
                    break;
                case "v":
                    v = xr.ReadElementContentAsString();

                    // ReadElementContentAsString deja el lector en el siguiente nodo: si ese nodo
                    // es el cierre de la celda, hay que salir aqui o se saltaria.
                    if (xr.NodeType == XmlNodeType.EndElement && xr.Depth == profundidad)
                    {
                        goto fin;
                    }

                    break;
                case "t":
                    if (tipo == "inlineStr")
                    {
                        enLinea ??= new StringBuilder();
                        enLinea.Append(xr.ReadElementContentAsString());

                        if (xr.NodeType == XmlNodeType.EndElement && xr.Depth == profundidad)
                        {
                            goto fin;
                        }
                    }

                    break;
                case "rPh":
                    xr.Skip();
                    break;
            }
        }

        fin:
        switch (tipo)
        {
            case "s":
                if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 0 && i < _comunes.Count)
                {
                    valor = _comunes[i];
                }

                break;
            case "inlineStr":
                valor = enLinea?.ToString();
                break;
            case "str":
                // «<v></v>» es un resultado vacio («=SI(A1="";"";...)»), calculado; sin <v> la
                // formula no se ha calculado (null).
                valor = v;
                break;
            case "e":
                valor = new ErrorExcel(v ?? "#N/A");
                break;
            case "b":
                valor = v == "1";
                break;
            default:
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                {
                    valor = d;
                }

                break;
        }
    }

    private static int? Entero(string? s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static double? Doble(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;

    private static bool Verdad(string? s) => s is "1" or "true";

    /// <summary>«C12» a fila 12, columna 3.</summary>
    public static bool Referencia(string refe, out int fila, out int columna)
    {
        fila = 0;
        columna = 0;
        var i = 0;
        refe = refe.Trim();

        while (i < refe.Length && char.IsLetter(refe[i]))
        {
            columna = (columna * 26) + (char.ToUpperInvariant(refe[i]) - 'A' + 1);
            i++;
        }

        return columna > 0 && i < refe.Length
            && int.TryParse(refe.AsSpan(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out fila)
            && fila > 0;
    }

    /// <summary>3 a «C», 28 a «AB».</summary>
    public static string NombreColumna(int columna)
    {
        var sb = new StringBuilder();

        while (columna > 0)
        {
            var r = (columna - 1) % 26;
            sb.Insert(0, (char)('A' + r));
            columna = (columna - 1) / 26;
        }

        return sb.ToString();
    }
}

/// <summary>Un valor de error de Excel (#¡DIV/0!, #N/A...).</summary>
public sealed record ErrorExcel(string Texto)
{
    public override string ToString() => Texto;
}
