using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  UN LIBRO DE EXCEL QUE CALCULA CADLINK
//
//  Se lee el libro tal cual (los datos, las formulas y los resultados que guardo Excel) y
//  CadLink lo recalcula solo: se escribe un dato en la vista de la hoja y los resultados
//  cambian al momento, sin abrir Excel, como en MDOC Viento. Sirve para cualquier libro (los
//  de la empresa y los que se agreguen despues): no hay nada escrito para un libro en
//  particular, todo sale de sus formulas.
//
//  Al guardar (EscritorLibro) se cambian en el archivo solo los datos escritos y los
//  resultados que cambiaron; el formato, las macros, los botones, las graficas y todo lo demas
//  quedan como venian. Asi, al exportarlo a Excel, sale el libro con el formato con que lo
//  subio la empresa. Ademas se le pide a Excel que recalcule todo al abrirlo.
//
//  Lo que CadLink no puede hacer son las macros (las de ETABS, las de los botones): esas
//  siguen corriendo en Excel.
//
//  Como se calcula: cada formula se lee una vez por «forma» (las copiadas hacia abajo
//  comparten el mismo arbol) y se evalua cuando hace falta su valor; un numero de
//  «generacion» dice si un resultado ya esta al dia. Al calcular una formula se anota que celdas
//  leyo (y que rangos recorrio contando solo las celdas que hay): al escribir un dato solo dejan de
//  estar al dia las formulas que lo leyeron, las que leyeron a esas, y asi (y las de HOY y AHORA);
//  las demas conservan su resultado, que es el mismo. Lo que ya no esta al dia se vuelve a calcular
//  cuando se pide (lo que se ve en pantalla primero) y, al guardar, todo lo que falte. Lo que cambia
//  la forma del libro (una formula escrita, una macro, una celda fuera de lo que ya ocupaba la hoja)
//  cambia la generacion: todo se vuelve a calcular, como antes.
// ============================================================================

/// <summary>Una hoja del libro (o de un libro externo, con lo que Excel guardo de el).</summary>
public sealed class HojaCalculo
{
    internal HojaCalculo(string nombre, int indice, string? parte, bool externa)
    {
        Nombre = nombre;
        Indice = indice;
        Parte = parte;
        Externa = externa;
    }

    /// <summary>Su nombre (lo cambia una macro: ws.Name = …, LibroCalculoHojas.cs).</summary>
    public string Nombre { get; internal set; }

    /// <summary>
    /// Su lugar en el libro cuando se leyo (el localSheetId de los nombres). No cambia si una macro agrega o
    /// borra hojas: una hoja nueva lleva uno que no tiene ninguna otra; al guardar, EscritorLibro pone el
    /// lugar que queda en el archivo.
    /// </summary>
    public int Indice { get; }

    /// <summary>La parte del archivo («xl/worksheets/sheet3.xml»); null en una hoja que agrego una macro y todavia no se guarda.</summary>
    internal string? Parte { get; set; }

    /// <summary>
    /// Una hoja que agrego una macro (Worksheets.Add, ws.Copy) y todavia no esta en el archivo: la parte del
    /// archivo de la que se copio (su formato, sus dibujos), o "" si es una hoja en blanco. Null en las demas.
    /// </summary>
    internal string? Plantilla { get; set; }

    public bool Externa { get; }

    internal Dictionary<long, Celda> Celdas { get; } = new();

    /// <summary>Las celdas con lista (validacion de datos) y la formula de sus opciones.</summary>
    internal List<(RangoCeldas Rango, string Formula)> Listas { get; } = new();

    /// <summary>Las celdas que copian cada formula compartida (lo arma LibroCalculo la primera vez que una macro escribe encima de una).</summary>
    internal Dictionary<Celda, List<long>>? Hijas { get; set; }

    internal int MaxFila { get; set; }

    internal int MaxColumna { get; set; }

    /// <summary>
    /// Que formulas leyeron cada celda (por su clave) la ultima vez que se calcularon: una Celda, o un
    /// HashSet de Celda si son varias. Tambien las celdas vacias que se leyeron: si se escriben, esas
    /// formulas se vuelven a calcular. Lo arma LibroCalculo.ValorCelda.
    /// </summary>
    internal Dictionary<long, object>? Lectores { get; set; }

    /// <summary>
    /// Las formulas que recorrieron un rango de esta hoja contando solo las celdas que hay (SUM de una
    /// columna entera): una celda nueva adentro del rango las cambia.
    /// </summary>
    internal HashSet<(int F1, int C1, int F2, int C2, Celda Lector)>? LectoresDeRango { get; set; }

    /// <summary>Las formulas del libro sobre las que se puede escribir a mano (CeldasForzables; LibroCalculo.Forzar.cs).</summary>
    internal HashSet<long>? Forzables { get; set; }

    internal static long Clave(int fila, int columna) => ((long)fila << 15) | (uint)columna;

    internal static (int Fila, int Columna) DeClave(long k) => ((int)(k >> 15), (int)(k & 0x7FFF));
}

internal sealed class Celda
{
    /// <summary>El valor de ahora (el dato, o el resultado de la formula).</summary>
    public object? Valor;

    /// <summary>El que trae el archivo.</summary>
    public object? Guardado;

    /// <summary>La formula como la guardo Excel (sin «=»); null en las que siguen a una compartida.</summary>
    public string? Texto;

    public bool Formula;

    /// <summary>La formula compartida de la que es copia (t="shared" si="n").</summary>
    public Celda? Maestra;

    /// <summary>Donde esta la maestra respecto de esta celda (para mover sus referencias).</summary>
    public int MF;

    public int MC;

    public Nodo? Arbol;

    /// <summary>Lo que se movio desde donde se leyo el arbol.</summary>
    public int DF;

    public int DC;

    public bool Preparada;

    public bool Matricial;

    /// <summary>No se recalcula: conserva el resultado de Excel (formula que no se entiende, tabla de datos).</summary>
    public bool Fija;

    public bool Calculando;

    public int Generacion = -1;

    /// <summary>La hoja y la clave de la celda (las pone el calculo al calcularla): para avisar a las que la leen.</summary>
    public HojaCalculo? En;

    public long Clave;

    /// <summary>Se escribio en CadLink y falta guardarlo.</summary>
    public bool Editada;

    /// <summary>
    /// Se escribio a mano encima de una formula del libro que se puede forzar: la formula de antes (sin «=»),
    /// para volver a «automatico» (LibroCalculo.Forzar.cs). Se guarda con el libro, en su parte de CadLink.
    /// </summary>
    public string? DelLibro;

    /// <summary>La formula del libro que se volvio a poner (↺ automatico): falta guardarla, pero no la escribio el usuario.</summary>
    public bool Automatica;
}

/// <summary>Lo que es una celda para la app de la hoja (LibroCalculo.Clase).</summary>
public enum ClaseDeCelda
{
    /// <summary>Sin formula: un dato o un texto.</summary>
    Valor,

    /// <summary>Una formula del libro que depende de otras celdas: un resultado.</summary>
    Resultado,

    /// <summary>Una formula del libro sin referencias: un texto («="t·m"») o un valor fijo («=0.9»), que no se escribe.</summary>
    Constante,

    /// <summary>Una formula que el usuario escribio en CadLink: sigue siendo un dato.</summary>
    Escrita,
}

/// <summary>Una celda en la que el resultado de CadLink no es el de Excel.</summary>
public sealed record DiferenciaConExcel(string Hoja, string Celda, string Formula, object? Excel, object? CadLink);

/// <summary>Cuantas formulas de un libro dan lo mismo que en Excel.</summary>
public sealed record ComparacionConExcel(int Formulas, int Iguales, int SinResultadoDeExcel, IReadOnlyList<DiferenciaConExcel> Diferentes)
{
    public double Porcentaje => Formulas - SinResultadoDeExcel <= 0 ? 100 : 100.0 * Iguales / (Formulas - SinResultadoDeExcel);
}

public sealed partial class LibroCalculo
{
    private readonly List<HojaCalculo> _hojas = new();
    private readonly Dictionary<string, HojaCalculo> _porNombre = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Nombre, Dictionary<string, HojaCalculo> Hojas)> _externos = new();
    // Los nombres se buscan primero con sus mayusculas y luego sin ellas: hay libros (los que arma
    // un programa) con «zc_S» y «zc_s» apuntando a celdas distintas.
    private readonly Dictionary<string, string> _nombres = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _nombresSinMayusculas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(int Hoja, string Nombre), string> _nombresLocales = new();
    private readonly Dictionary<(int Hoja, string Nombre), string> _nombresLocalesSinMayusculas = new();
    private readonly Dictionary<string, Nodo?> _arbolesNombre = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (Nodo Arbol, int Fila, int Columna)> _formas = new(StringComparer.Ordinal);
    private readonly HashSet<string> _noSoportadas = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _invalidas = new();
    private int _generacion;

    private LibroCalculo()
    {
    }

    public IReadOnlyList<HojaCalculo> Hojas => _hojas;

    /// <summary>FuncionesExcel (u hojas) que CadLink no conoce: esas formulas conservan el resultado de Excel.</summary>
    public IReadOnlyCollection<string> NoSoportadas => _noSoportadas;

    /// <summary>Formulas que no se pudieron leer (hoja!celda: motivo).</summary>
    public IReadOnlyList<string> Invalidas => _invalidas;

    public int Formulas { get; private set; }

    /// <summary>Cambia cada vez que se escribe un dato (o una macro cambia algo): si es la misma, lo que se ve sigue al dia.</summary>
    public int Version => _version;

    private int _version;

    /// <summary>La formula que se esta calculando: a ella se le anota cada celda que lee (ValorCelda).</summary>
    private Celda? _evaluando;

    /// <summary>Las formulas con HOY() o AHORA(): cambian con cualquier dato, como en Excel.</summary>
    private readonly HashSet<Celda> _volatiles = new();

    /// <summary>
    /// Se anota lo que lee cada formula y al escribir un dato solo se vuelve a calcular lo que depende de
    /// el. False: cada dato vuelve a calcular todo lo que se pida (como antes); para las pruebas, que
    /// comparan las dos maneras.
    /// </summary>
    public bool SoloLoQueDepende
    {
        get => _soloLoQueDepende;
        set
        {
            // Lo que se calculo sin anotar lo que leia no se sabe de que depende: todo otra vez.
            if (value && !_soloLoQueDepende)
            {
                TodoCambia();
            }

            _soloLoQueDepende = value;
        }
    }

    private bool _soloLoQueDepende = true;

    /// <summary>Todo deja de estar al dia (cambia la forma del libro, o una macro escribe): se calcula otra vez cuando se pida.</summary>
    internal void TodoCambia()
    {
        Macros.ContadoresDeMacro.Contar("todo el libro deja de estar al día");
        _generacion++;
        _version++;
    }

    /// <summary>Cuantas formulas ha calculado (una vez por formula y por dato escrito): para medir.</summary>
    public long FormulasCalculadas => _calculadas;

    private long _calculadas;

    /// <summary>Hay datos escritos en CadLink que todavia no se guardan en el archivo.</summary>
    public bool HayCambios => _cambiosSinGuardar;

    private volatile bool _cambiosSinGuardar;

    /// <summary>
    /// CadLink calcula todo el libro: no hay funciones que no conozca. Si las hay, el libro se
    /// sigue calculando con Excel.
    /// </summary>
    public bool CalculaTodo => _noSoportadas.Count == 0 && _invalidas.Count == 0;

    // ------------------------------------------------------------------ lectura

    public static LibroCalculo Abrir(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var libro = Leer(fs);
        libro.Ruta = ruta;
        return libro;
    }

    /// <summary>El archivo de donde se leyo (Abrir), o null si se leyo de un flujo: para leer su formato si hace falta (LibroCalculo.Forzar.cs).</summary>
    internal string? Ruta { get; private set; }

    public static LibroCalculo Leer(Stream flujo)
    {
        var libro = new LibroCalculo();
        using var zip = new ZipArchive(flujo, ZipArchiveMode.Read, leaveOpen: true);

        string? Texto(string parte)
        {
            var e = zip.GetEntry(parte);

            if (e is null)
            {
                return null;
            }

            using var s = new StreamReader(e.Open());
            return s.ReadToEnd();
        }

        var wb = Texto("xl/workbook.xml") ?? throw new InvalidDataException("El archivo no es un libro de Excel.");
        var rels = Texto("xl/_rels/workbook.xml.rels") ?? string.Empty;
        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(rels, "<Relationship\\b[^>]*>"))
        {
            var id = Atributo(m.Value, "Id");
            var t = Atributo(m.Value, "Target");

            if (id is not null && t is not null)
            {
                t = t.Replace('\\', '/');
                destinos[id] = t.StartsWith('/') ? t.TrimStart('/') : "xl/" + t;
            }
        }

        var indice = 0;

        foreach (Match m in Regex.Matches(wb, "<sheet\\b[^>]*>"))
        {
            var nombre = System.Net.WebUtility.HtmlDecode(Atributo(m.Value, "name") ?? string.Empty);
            var rid = Atributo(m.Value, "r:id");
            var parte = rid is not null && destinos.TryGetValue(rid, out var p) ? p : null;
            var h = new HojaCalculo(nombre, indice++, parte, externa: false);
            libro._hojas.Add(h);
            libro._porNombre[nombre] = h;
        }

        // Los libros externos ([1]HOJA!A1): lo que Excel guardo de ellos.
        foreach (Match m in Regex.Matches(wb, "<externalReference\\b[^>]*>"))
        {
            var rid = Atributo(m.Value, "r:id");
            var hojas = new Dictionary<string, HojaCalculo>(StringComparer.OrdinalIgnoreCase);

            if (rid is not null && destinos.TryGetValue(rid, out var parte) && Texto(parte) is { } ext)
            {
                LeerExterno(ext, hojas);
            }

            libro._externos.Add((rid ?? string.Empty, hojas));
        }

        foreach (Match m in Regex.Matches(wb, "<definedName\\b([^>]*)>(.*?)</definedName>", RegexOptions.Singleline))
        {
            var nombre = Atributo(m.Value, "name");

            if (nombre is null || nombre.StartsWith("_xlnm.", StringComparison.Ordinal))
            {
                continue;
            }

            var formula = System.Net.WebUtility.HtmlDecode(m.Groups[2].Value);

            if (Atributo(m.Groups[1].Value, "localSheetId") is { } ls && int.TryParse(ls, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ix))
            {
                libro._nombresLocales[(ix, nombre)] = formula;
                libro._nombresLocalesSinMayusculas.TryAdd((ix, nombre.ToUpperInvariant()), formula);
            }
            else
            {
                libro._nombres[nombre] = formula;
                libro._nombresSinMayusculas.TryAdd(nombre, formula);
            }
        }

        var comunes = new List<string>();

        if (Texto("xl/sharedStrings.xml") is { } ss)
        {
            comunes = LeerComunes(ss);
        }

        foreach (var h in libro._hojas)
        {
            if (h.Parte is null || zip.GetEntry(h.Parte) is not { } e)
            {
                continue;
            }

            using var s = e.Open();
            libro.LeerHoja(h, s, comunes);
        }

        // Las formulas del libro que se forzaron a mano (la parte de CadLink, LibroCalculo.Forzar.cs).
        libro.LeerForzadas(zip);
        // Los datos que CadLink guarda sin celda (la c de PRODISIS...; LibroCalculo.Datos.cs).
        libro.LeerDatos(zip);
        // Los desplazamientos leidos de ETABS o de SAP2000 (LibroCalculo.Desplazamientos.cs).
        libro.LeerDesplazamientosLeidos(zip);
        // Las secciones de las barras y los espesores de las areas para la vista «Extruido» (Calculo/SeccionesDelModelo.cs).
        libro.LeerSecciones(zip);
        // Las losas leidas de ETABS o de SAP2000 para el diseño por lotes (ronda 27, Calculo/LosasDelModelo.cs).
        libro.LeerLosas(zip);
        libro.Formulas = libro._hojas.Sum(h => h.Celdas.Values.Count(c => c.Formula));
        // FSit y FRes de ESPECTRO (ER) siempre como PRODISIS, tambien en una copia de antes (RespuestaEnRocaDeHoja).
        RespuestaEnRocaDeHoja.AlLeer(libro);
        return libro;
    }

    internal static string? Atributo(string etiqueta, string nombre)
    {
        // Una expresion ya leida por atributo: se pide por cada renglon y cada celda al guardar, y con
        // Regex.Match(texto, patron) .NET solo guarda las ultimas 15 (las demas se vuelven a leer).
        var rx = AtributosLeidos.GetOrAdd(nombre, n => new Regex("(?<![\\w:])" + Regex.Escape(n) + "=\"([^\"]*)\""));
        var m = rx.Match(etiqueta);
        return m.Success ? m.Groups[1].Value : null;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> AtributosLeidos = new(StringComparer.Ordinal);

    private static List<string> LeerComunes(string xml)
    {
        // Como LibroConFormato: el texto de cada <si>, sin la guia fonetica (rPh).
        var d = System.Xml.Linq.XDocument.Parse(xml);
        System.Xml.Linq.XNamespace m = d.Root!.Name.Namespace;
        return d.Root.Elements(m + "si")
            .Select(si => string.Concat(si.Descendants(m + "t").Where(t => t.Ancestors(m + "rPh").FirstOrDefault() is null).Select(t => t.Value)))
            .ToList();
    }

    private static void LeerExterno(string xml, Dictionary<string, HojaCalculo> hojas)
    {
        var nombres = Regex.Matches(xml, "<sheetName val=\"([^\"]*)\"").Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();

        for (var i = 0; i < nombres.Count; i++)
        {
            hojas[nombres[i]] = new HojaCalculo(nombres[i], i, null, externa: true);
        }

        foreach (Match sd in Regex.Matches(xml, "<sheetData sheetId=\"(\\d+)\"[^>]*>(.*?)</sheetData>", RegexOptions.Singleline))
        {
            var id = int.Parse(sd.Groups[1].Value, CultureInfo.InvariantCulture);

            if (id >= nombres.Count)
            {
                continue;
            }

            var h = hojas[nombres[id]];

            foreach (Match c in Regex.Matches(sd.Groups[2].Value, "<cell r=\"([A-Z]+\\d+)\"([^>]*?)(?:/>|>(.*?)</cell>)", RegexOptions.Singleline))
            {
                if (!LibroConFormato.Referencia(c.Groups[1].Value, out var f, out var col))
                {
                    continue;
                }

                var t = Atributo(c.Groups[2].Value, "t");
                var v = Regex.Match(c.Groups[3].Value, "<v>(.*?)</v>", RegexOptions.Singleline);
                var texto = v.Success ? System.Net.WebUtility.HtmlDecode(v.Groups[1].Value) : null;
                object? valor = texto is null ? null : t switch
                {
                    "str" or "s" => texto,
                    "b" => texto == "1",
                    "e" => ErroresExcel.De(texto) ?? new ErrorExcel(texto),
                    _ => double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : texto,
                };

                h.Celdas[HojaCalculo.Clave(f, col)] = new Celda { Valor = valor, Guardado = valor };
                h.MaxFila = Math.Max(h.MaxFila, f);
                h.MaxColumna = Math.Max(h.MaxColumna, col);
            }
        }
    }

    private void LeerHoja(HojaCalculo h, Stream s, List<string> comunes)
    {
        var maestras = new Dictionary<string, (Celda Celda, int Fila, int Columna)>(StringComparer.Ordinal);
        using var xr = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreComments = true });
        var fila = 0;
        var col = 0;

        while (xr.Read())
        {
            if (xr.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (xr.LocalName == "row")
            {
                if (int.TryParse(xr.GetAttribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r))
                {
                    fila = r;
                }
                else
                {
                    fila++;
                }

                col = 0;
                continue;
            }

            // Las listas de las celdas (validacion de datos): las opciones de los datos que se
            // eligen («SI/NO», el tipo de suelo...). Tambien las de Excel 2010 (x14), que van al
            // final de la hoja cuando la lista esta en otra hoja.
            if (xr.LocalName == "dataValidation")
            {
                LeerLista(h, xr);
                continue;
            }

            if (xr.LocalName != "c")
            {
                continue;
            }

            if (xr.GetAttribute("r") is { } refe && LibroConFormato.Referencia(refe, out var f0, out var c0))
            {
                fila = f0;
                col = c0;
            }
            else
            {
                col++;
            }

            var tipo = xr.GetAttribute("t");

            if (xr.IsEmptyElement)
            {
                continue;
            }

            string? v = null;
            string? formula = null;
            string? tf = null;
            string? si = null;
            string? refF = null;
            string? enLinea = null;
            var profundidad = xr.Depth;
            xr.Read();

            // Ojo: ReadElementContentAsString ya deja el lector en lo que sigue; no se vuelve a leer.
            while (!xr.EOF && !(xr.NodeType == XmlNodeType.EndElement && xr.Depth == profundidad))
            {
                if (xr.NodeType != XmlNodeType.Element)
                {
                    xr.Read();
                    continue;
                }

                switch (xr.LocalName)
                {
                    case "v":
                        v = xr.ReadElementContentAsString();
                        break;
                    case "f":
                        tf = xr.GetAttribute("t");
                        si = xr.GetAttribute("si");
                        refF = xr.GetAttribute("ref");
                        formula = xr.ReadElementContentAsString();
                        break;
                    case "is":
                        var sbi = new System.Text.StringBuilder();

                        using (var sub = xr.ReadSubtree())
                        {
                            var fonetica = 0;
                            var dentroT = false;

                            while (sub.Read())
                            {
                                if (sub.NodeType == XmlNodeType.Element)
                                {
                                    if (sub.LocalName == "rPh" && !sub.IsEmptyElement)
                                    {
                                        fonetica++;
                                    }
                                    else if (sub.LocalName == "t" && !sub.IsEmptyElement)
                                    {
                                        dentroT = true;
                                    }
                                }
                                else if (sub.NodeType == XmlNodeType.EndElement)
                                {
                                    if (sub.LocalName == "rPh")
                                    {
                                        fonetica--;
                                    }
                                    else if (sub.LocalName == "t")
                                    {
                                        dentroT = false;
                                    }
                                }
                                else if (dentroT && fonetica == 0
                                         && sub.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA)
                                {
                                    sbi.Append(sub.Value);
                                }
                            }
                        }

                        enLinea = sbi.ToString();
                        xr.Read();
                        break;
                    default:
                        xr.Skip();
                        break;
                }
            }

            object? valor = tipo switch
            {
                "s" => v is not null && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 0 && i < comunes.Count ? comunes[i] : null,
                "inlineStr" => enLinea ?? v,
                "str" => v ?? string.Empty,
                "b" => v is not null ? v.Trim() == "1" : null,
                "e" => v is null ? null : ErroresExcel.De(v) ?? new ErrorExcel(v),
                _ => v is not null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : (object?)v,
            };

            if (formula is null && valor is null)
            {
                continue;
            }

            var cel = new Celda { Valor = valor, Guardado = valor };

            if (formula is not null)
            {
                cel.Formula = true;

                if (tf == "shared" && si is not null)
                {
                    if (formula.Length > 0)
                    {
                        cel.Texto = formula;
                        maestras[si] = (cel, fila, col);
                    }
                    else if (maestras.TryGetValue(si, out var m))
                    {
                        cel.Maestra = m.Celda;
                        cel.MF = fila - m.Fila;
                        cel.MC = col - m.Columna;
                    }
                    else
                    {
                        cel.Fija = true;
                    }
                }
                else if (tf == "dataTable")
                {
                    // Las tablas de datos de Excel no se recalculan aqui.
                    cel.Fija = true;
                }
                else
                {
                    cel.Texto = formula;
                    cel.Matricial = tf == "array";

                    // Una formula de matriz de varias celdas: las demas solo traen su valor.
                    if (cel.Matricial && refF is not null && refF.Contains(':'))
                    {
                        cel.Fija = true;
                    }
                }
            }

            h.Celdas[HojaCalculo.Clave(fila, col)] = cel;
            h.MaxFila = Math.Max(h.MaxFila, fila);
            h.MaxColumna = Math.Max(h.MaxColumna, col);
        }
    }

    private static void LeerLista(HojaCalculo h, XmlReader xr)
    {
        var tipo = xr.GetAttribute("type");
        var sqref = xr.GetAttribute("sqref");
        string? formula = null;

        using (var sub = xr.ReadSubtree())
        {
            var en = string.Empty;

            while (sub.Read())
            {
                if (sub.NodeType == XmlNodeType.Element)
                {
                    en = sub.LocalName;
                }
                else if (sub.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
                {
                    if (en is "formula1" or "f" && formula is null)
                    {
                        formula = sub.Value;
                    }
                    else if (en == "sqref")
                    {
                        sqref = sub.Value;
                    }
                }
            }
        }

        if (tipo != "list" || sqref is null || formula is null)
        {
            return;
        }

        foreach (var parte in sqref.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (RangoCeldas.TryParse(parte, out var r))
            {
                h.Listas.Add((r, formula));
            }
        }
    }

    /// <summary>Las opciones de la lista de una celda (validacion de datos), o null si no tiene.</summary>
    public IReadOnlyList<string>? Opciones(string hoja, int fila, int columna)
    {
        var h = Hoja(hoja);

        if (h is null || h.Listas.FirstOrDefault(x => x.Rango.Contiene(fila, columna)) is not { Formula: { } formula })
        {
            return null;
        }

        var f = formula.Trim();

        // «"SI,NO"»: las opciones escritas en la lista.
        if (f.StartsWith('"') && f.EndsWith('"') && f.Length >= 2)
        {
            return f[1..^1].Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        // Un rango o un nombre: sus valores, sin vacios ni repetidos. Se guardan por formula y por
        // version del calculo: una lista suele cubrir muchas celdas (C20:C60) y la app pregunta
        // por cada una; asi se calcula una vez (y otra solo si cambio algun dato, por si la
        // lista sale de un calculo).
        var llave = (h.Indice, f);

        if (_opciones.TryGetValue(llave, out var ya) && ya.Version == _version)
        {
            return ya.Lista;
        }

        var lista = EnPila(() =>
        {
            try
            {
                var v = LectorFormula.Leer(f, this).Evaluar(this, new Contexto(h, fila, columna, 0, 0, false));
                var valores = v switch
                {
                    Rango r => AMatriz(r).V.Cast<object?>(),
                    Matriz m => m.V.Cast<object?>(),
                    _ => new[] { v },
                };
                return (IReadOnlyList<string>?)valores.Where(x => x is not null and not ErrorExcel).Select(ConvExcel.Texto)
                    .Where(x => x.Length > 0).Distinct(StringComparer.Ordinal).ToList();
            }
            catch (FormulaInvalida)
            {
                return null;
            }
        });
        _opciones[llave] = (_version, lista);
        return lista;
    }

    private readonly Dictionary<(int Hoja, string Formula), (int Version, IReadOnlyList<string>? Lista)> _opciones = new();

    private Dictionary<HojaCalculo, HashSet<(int Fila, int Columna)>>? _usadas;

    /// <summary>
    /// Las celdas que usan las formulas una por una (o en rangos chicos, hasta 8 celdas): son
    /// los datos del calculo. Las de rangos grandes (las tablas de VLOOKUP) no cuentan.
    /// </summary>
    public bool EsDato(string hoja, int fila, int columna)
    {
        var h = Hoja(hoja);

        if (h is null)
        {
            return false;
        }

        _usadas ??= EnPila(CeldasUsadas);
        return _usadas.TryGetValue(h, out var s) && s.Contains((fila, columna));
    }

    private Dictionary<HojaCalculo, HashSet<(int Fila, int Columna)>> CeldasUsadas()
    {
        var res = new Dictionary<HojaCalculo, HashSet<(int Fila, int Columna)>>();
        var nombresVistos = new HashSet<string>(StringComparer.Ordinal);

        void Anotar(HojaCalculo h, int f1, int c1, int f2, int c2, bool sinLimite = false)
        {
            if (h.Externa || (!sinLimite && ((long)(f2 - f1 + 1) * (c2 - c1 + 1)) > 8))
            {
                return;
            }

            if (!res.TryGetValue(h, out var s))
            {
                res[h] = s = new HashSet<(int Fila, int Columna)>();
            }

            for (var f = f1; f <= f2; f++)
            {
                for (var c = c1; c <= c2; c++)
                {
                    s.Add((f, c));
                }
            }
        }

        void Recorrer(Nodo? n, in Contexto c)
        {
            switch (n)
            {
                case NReferencia r:
                    if (r.Evaluar(this, c) is Rango rg)
                    {
                        Anotar(rg.Hoja, rg.F1, rg.C1, rg.F2, rg.C2);
                    }

                    break;
                case NNombre nn:
                    if (nombresVistos.Add(LlaveDeNombre(nn, c.Hoja)) && ArbolDe(nn, c.Hoja) is { } an)
                    {
                        Recorrer(an, new Contexto(c.Hoja, c.Fila, c.Columna, 0, 0, false));
                    }

                    break;
                case NFuncion fn:
                    foreach (var a in fn.Args)
                    {
                        Recorrer(a, c);
                    }

                    break;
                case NBinario b:
                    Recorrer(b.A, c);
                    Recorrer(b.B, c);
                    break;
                case NUnario u:
                    Recorrer(u.A, c);
                    break;
                case NEntre e:
                    Recorrer(e.A, c);
                    Recorrer(e.B, c);
                    break;
            }
        }

        // Lo que nombra cada arbol (sus referencias y sus nombres, en el orden del arbol) se junta una vez por
        // arbol: las formulas copiadas comparten el arbol y solo se mueven sus referencias. Da lo mismo que
        // recorrer el arbol en cada celda (Rev. Muros: un millon de formulas, casi 6 s al abrir el libro).
        var plantillas = new Dictionary<Nodo, Nodo[]>(ReferenceEqualityComparer.Instance);

        Nodo[] Plantilla(Nodo arbol)
        {
            if (plantillas.TryGetValue(arbol, out var ya))
            {
                return ya;
            }

            var lista = new List<Nodo>();
            NodosQueNombran(arbol, lista);
            var p = lista.ToArray();
            plantillas[arbol] = p;
            return p;
        }

        foreach (var h in _hojas)
        {
            foreach (var (k, cel) in h.Celdas.ToList())
            {
                if (!cel.Formula)
                {
                    continue;
                }

                var (f, c) = HojaCalculo.DeClave(k);
                Preparar(h, cel, f, c);

                if (cel.Arbol is { } arbol)
                {
                    var ctx = new Contexto(h, f, c, cel.DF, cel.DC, false);

                    foreach (var n in Plantilla(arbol))
                    {
                        Recorrer(n, ctx);
                    }
                }
            }
        }

        // Lo que usan las formulas del libro que se forzaron a mano tambien es dato: la formula puede volver
        // (↺ automatico), y asi la app de la hoja es la misma forzada o no.
        foreach (var h in _hojas)
        {
            foreach (var (k, cel) in h.Celdas.ToList())
            {
                if (cel.DelLibro is { } t && ArbolDeForzada(t) is { } arbol)
                {
                    var (f, c) = HojaCalculo.DeClave(k);
                    var ctx = new Contexto(h, f, c, 0, 0, false);

                    foreach (var n in Plantilla(arbol))
                    {
                        Recorrer(n, ctx);
                    }
                }
            }
        }

        // Lo que se elige de una lista tambien es dato (aunque lo use una formula por un rango).
        foreach (var h in _hojas)
        {
            foreach (var (r, _) in h.Listas)
            {
                Anotar(h, r.Fila1, r.Columna1, Math.Min(r.Fila2, r.Fila1 + 200), Math.Min(r.Columna2, r.Columna1 + 20), sinLimite: true);
            }
        }

        return res;
    }

    /// <summary>Las referencias y los nombres de un arbol, en el orden en que los recorre CeldasUsadas.</summary>
    private static void NodosQueNombran(Nodo? nodo, List<Nodo> lista)
    {
        if (nodo is NReferencia or NNombre)
        {
            lista.Add(nodo);
            return;
        }

        var hijos = nodo switch
        {
            NFuncion f => f.Args,
            NBinario b => new[] { b.A, b.B },
            NUnario u => new[] { u.A },
            NEntre e => new[] { e.A, e.B },
            _ => Array.Empty<Nodo>(),
        };

        foreach (var hijo in hijos)
        {
            NodosQueNombran(hijo, lista);
        }
    }

    // ------------------------------------------------------------------ hojas y nombres

    public HojaCalculo? Hoja(string nombre) => _porNombre.TryGetValue(nombre, out var h) ? h
        : _porNombre.TryGetValue(nombre.Trim(), out var h2) ? h2 : _hojas.FirstOrDefault(x => string.Equals(x.Nombre.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// La hoja y el rango de un nombre del libro (no de una hoja) que es un rango fijo («'LOSAS'!$B$9:$F$16»), sin distinguir
    /// mayusculas; null si no esta o si es una formula (OFFSET, varias areas). Ronda 27: el libro de cargas de las NTC 2023 se lee
    /// por sus nombres (CargasNtc2023).
    /// </summary>
    public (string Hoja, RangoCeldas Rango)? RangoDelNombre(string nombre) =>
        _nombresSinMayusculas.TryGetValue(nombre, out var texto) ? LibroConFormato.RangoDeNombre(texto) : null;

    /// <summary>La hoja que nombra una formula: «DATOS», o «[1]ACEROS» de un libro externo.</summary>
    internal HojaCalculo? HojaDeFormula(string nombre)
    {
        if (nombre.StartsWith('['))
        {
            var j = nombre.IndexOf(']');

            var n = -1;

            if (j > 1 && int.TryParse(nombre.AsSpan(1, j - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n == 0)
            {
                // «[0]Hoja!A1»: el libro 0 es este mismo.
                return Hoja(nombre[(j + 1)..]);
            }

            if (n >= 1 && n <= _externos.Count)
            {
                var hoja = nombre[(j + 1)..];

                if (_externos[n - 1].Hojas.TryGetValue(hoja, out var h))
                {
                    return h;
                }

                // Un libro externo sin datos de esa hoja: si este libro tiene una hoja igual, esa.
                var nueva = new HojaCalculo(hoja, -1, null, externa: true);
                _externos[n - 1].Hojas[hoja] = nueva;
                return nueva;
            }

            return null;
        }

        return Hoja(nombre);
    }

    internal void AnotarNoSoportada(string que)
    {
        lock (_noSoportadas)
        {
            _noSoportadas.Add(que);
        }
    }

    internal object? EvaluarNombre(NNombre nn, in Contexto c)
    {
        var arbol = ArbolDe(nn, c.Hoja);
        return arbol is null ? ErroresExcel.Nombre : arbol.Evaluar(this, new Contexto(c.Hoja, c.Fila, c.Columna, 0, 0, c.Matricial));
    }

    /// <summary>
    /// El arbol del nombre de una formula que esta en la hoja «contexto»: «Hoja!Nombre», el local de esa hoja
    /// (si no, el del libro); «Nombre», el local de la hoja de la formula (si no, el del libro); «[0]!Nombre»,
    /// el del libro (si no hay, el local de una hoja si solo una lo tiene).
    /// </summary>
    internal Nodo? ArbolDe(NNombre nn, HojaCalculo contexto) =>
        nn.DelLibro ? ArbolDelLibro(nn.Nombre) : ArbolDeNombre(nn.Nombre, nn.Hoja ?? contexto);

    /// <summary>La llave de un nombre para no recorrerlo dos veces (la hoja donde se busca, o «[0]» si es del libro).</summary>
    internal static string LlaveDeNombre(NNombre nn, HojaCalculo contexto) =>
        (nn.DelLibro ? "[0]" : (nn.Hoja ?? contexto).Indice.ToString(CultureInfo.InvariantCulture)) + "|" + nn.Nombre;

    /// <summary>«[0]!Nombre»: el nombre del libro; si no lo hay, el local de una hoja cuando solo una hoja lo tiene.</summary>
    private Nodo? ArbolDelLibro(string nombre)
    {
        if (_nombres.TryGetValue(nombre, out var global))
        {
            return ArbolLeido(global, "|" + nombre);
        }

        if (_nombresSinMayusculas.TryGetValue(nombre, out var global2))
        {
            return ArbolLeido(global2, "|~" + nombre.ToUpperInvariant());
        }

        var clave = nombre.ToUpperInvariant();
        var locales = _nombresLocalesSinMayusculas.Where(p => p.Key.Nombre == clave).Take(2).ToList();
        return locales.Count == 1
            ? ArbolLeido(locales[0].Value, locales[0].Key.Hoja.ToString(CultureInfo.InvariantCulture) + "|~" + clave)
            : null;
    }

    /// <summary>El arbol de un nombre definido (el local de la hoja, si no el del libro), o null.</summary>
    internal Nodo? ArbolDeNombre(string nombre, HojaCalculo hoja)
    {
        var clave = nombre.ToUpperInvariant();
        string? texto;
        string llave;

        if (hoja.Indice >= 0 && _nombresLocales.TryGetValue((hoja.Indice, nombre), out var local))
        {
            texto = local;
            llave = hoja.Indice.ToString(CultureInfo.InvariantCulture) + "|" + nombre;
        }
        else if (hoja.Indice >= 0 && _nombresLocalesSinMayusculas.TryGetValue((hoja.Indice, clave), out var local2))
        {
            texto = local2;
            llave = hoja.Indice.ToString(CultureInfo.InvariantCulture) + "|~" + clave;
        }
        else if (_nombres.TryGetValue(nombre, out var global))
        {
            texto = global;
            llave = "|" + nombre;
        }
        else if (_nombresSinMayusculas.TryGetValue(nombre, out var global2))
        {
            texto = global2;
            llave = "|~" + clave;
        }
        else
        {
            return null;
        }

        return ArbolLeido(texto, llave);
    }

    /// <summary>El arbol del texto de un nombre, leido una sola vez (null si no se entiende).</summary>
    private Nodo? ArbolLeido(string texto, string llave)
    {
        if (!_arbolesNombre.TryGetValue(llave, out var arbol))
        {
            try
            {
                arbol = LectorFormula.Leer(texto, this);
            }
            catch (FormulaInvalida)
            {
                arbol = null;
            }

            _arbolesNombre[llave] = arbol;
        }

        return arbol;
    }

    // ------------------------------------------------------------------ valores

    /// <summary>El valor de una celda, recalculado si hace falta. Null = vacia.</summary>
    internal object? ValorCelda(HojaCalculo h, int f, int c)
    {
        if (h.Externa)
        {
            if (h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var ce))
            {
                return ce.Valor;
            }

            return Hoja(h.Nombre) is { } propia ? ValorCelda(propia, f, c) : null;
        }

        var clave = HojaCalculo.Clave(f, c);

        // Lo que lee la formula que se esta calculando, tambien si la celda esta vacia: si despues se
        // escribe, esa formula deja de estar al dia (Invalidar).
        if (_evaluando is { } lector && _seguir)
        {
            AnotarLector(h, clave, lector);
        }

        if (!h.Celdas.TryGetValue(clave, out var cel))
        {
            return null;
        }

        // Con el calculo en manual (una macro puso Application.Calculation = xlCalculationManual)
        // se queda el ultimo resultado, como en Excel, hasta Calculate.
        if (!cel.Formula || cel.Fija || cel.Generacion == _generacion || (Manual && cel.Generacion >= 0 && cel.Generacion >= _calculoManual))
        {
            return cel.Valor;
        }

        if (cel.Calculando)
        {
            // Referencia circular: como Excel, se queda el ultimo valor.
            return cel.Valor;
        }

        cel.Calculando = true;
        var antes = _evaluando;

        try
        {
            Preparar(h, cel, f, c);

            if (cel.Arbol is not null)
            {
                _calculadas++;
                cel.En = h;
                cel.Clave = clave;
                _evaluando = cel;
                var ctx = new Contexto(h, f, c, cel.DF, cel.DC, cel.Matricial);
                object? v;

                try
                {
                    v = Final(cel.Arbol.Evaluar(this, ctx), ctx);
                }
                catch (Exception ex) when (ex is InvalidCastException or IndexOutOfRangeException or ArgumentException or OverflowException or FormatException)
                {
                    v = ErroresExcel.Valor;
                }

                cel.Valor = v;
            }

            cel.Generacion = _generacion;
        }
        finally
        {
            _evaluando = antes;
            cel.Calculando = false;
        }

        return cel.Valor;
    }

    /// <summary>Se anota lo que lee cada formula (SoloLoQueDepende, y no durante una macro en manual).</summary>
    private bool _seguir => _soloLoQueDepende;

    /// <summary>Que «lector» leyo la celda «clave» de «h».</summary>
    private static void AnotarLector(HojaCalculo h, long clave, Celda lector)
    {
        var d = h.Lectores ??= new Dictionary<long, object>();
        ref var ranura = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(d, clave, out var existia);

        if (!existia || ranura is null)
        {
            ranura = lector;
        }
        else if (!ReferenceEquals(ranura, lector))
        {
            if (ranura is HashSet<Celda> varias)
            {
                varias.Add(lector);
            }
            else
            {
                ranura = new HashSet<Celda> { (Celda)ranura, lector };
            }
        }
    }

    /// <summary>
    /// La formula que se calcula recorrio un rango contando solo las celdas que hay: una celda nueva
    /// adentro tambien la cambia (las que ya estaban las anota ValorCelda al leerlas).
    /// </summary>
    private void AnotarRango(Rango r)
    {
        if (_evaluando is { } lector && _seguir && !r.Hoja.Externa)
        {
            (r.Hoja.LectoresDeRango ??= new HashSet<(int F1, int C1, int F2, int C2, Celda Lector)>()).Add((r.F1, r.C1, r.F2, r.C2, lector));
        }
    }

    /// <summary>HOY() y AHORA(): la formula que se calcula deja de estar al dia con cualquier dato, como en Excel.</summary>
    internal void Volatil()
    {
        if (_evaluando is { } x)
        {
            _volatiles.Add(x);
        }
    }

    /// <summary>
    /// Se escribio la celda «clave» de «h» («nueva»: no existia): dejan de estar al dia las formulas que
    /// la leyeron, las que leyeron a esas, y asi, y las de HOY y AHORA. Una formula que ya no estaba al
    /// dia no se sigue: las que la leyeron tampoco lo estan (se calculan despues que ella). Cuantas
    /// dejaron de estar al dia: para medir.
    /// </summary>
    private int Invalidar(HojaCalculo h, long clave, bool nueva)
    {
        var pila = new Stack<(HojaCalculo Hoja, long Clave)>();
        var cuantas = 0;

        void Sucia(Celda x)
        {
            if (x.Generacion != _generacion || x.En is null)
            {
                return;
            }

            x.Generacion = -1;
            cuantas++;
            pila.Push((x.En, x.Clave));
        }

        pila.Push((h, clave));

        if (nueva && h.LectoresDeRango is { } rangos)
        {
            var (f, c) = HojaCalculo.DeClave(clave);

            foreach (var (f1, c1, f2, c2, x) in rangos)
            {
                if (f >= f1 && f <= f2 && c >= c1 && c <= c2)
                {
                    Sucia(x);
                }
            }
        }

        foreach (var v in _volatiles)
        {
            Sucia(v);
        }

        while (pila.Count > 0)
        {
            var (hh, kk) = pila.Pop();

            if (hh.Lectores is null || !hh.Lectores.TryGetValue(kk, out var quienes))
            {
                continue;
            }

            if (quienes is HashSet<Celda> varias)
            {
                foreach (var x in varias)
                {
                    Sucia(x);
                }
            }
            else
            {
                Sucia((Celda)quienes);
            }
        }

        _invalidadas = cuantas;
        return cuantas;
    }

    /// <summary>Cuantas formulas dejaron de estar al dia con el ultimo dato escrito (-1: todas): para medir.</summary>
    public int InvalidadasConElUltimoDato => _invalidadas;

    private int _invalidadas = -1;

    private void Preparar(HojaCalculo h, Celda cel, int f, int c)
    {
        if (cel.Preparada)
        {
            return;
        }

        cel.Preparada = true;

        if (cel.Maestra is { } m)
        {
            if (!m.Preparada)
            {
                Preparar(h, m, f - cel.MF, c - cel.MC);
            }

            if (m.Arbol is null)
            {
                cel.Fija = true;
                return;
            }

            cel.Arbol = m.Arbol;
            cel.DF = m.DF + cel.MF;
            cel.DC = m.DC + cel.MC;
            cel.Matricial = m.Matricial;
            return;
        }

        if (cel.Texto is null)
        {
            cel.Fija = true;
            return;
        }

        var forma = LectorFormula.Forma(cel.Texto, f, c);

        if (forma is not null && _formas.TryGetValue(forma, out var ya))
        {
            cel.Arbol = ya.Arbol;
            cel.DF = f - ya.Fila;
            cel.DC = c - ya.Columna;
            return;
        }

        try
        {
            cel.Arbol = LectorFormula.Leer(cel.Texto, this);
            cel.DF = 0;
            cel.DC = 0;

            if (forma is not null)
            {
                _formas[forma] = (cel.Arbol, f, c);
            }
        }
        catch (FormulaInvalida ex)
        {
            cel.Fija = true;

            if (_invalidas.Count < 200)
            {
                _invalidas.Add($"{h.Nombre}!{LibroConFormato.NombreColumna(c)}{f}: {ex.Message} ({cel.Texto})");
            }
        }
    }

    /// <summary>Lo que queda en la celda: un rango se vuelve su valor; un vacio, 0.</summary>
    private object? Final(object? v, in Contexto c)
    {
        if (v is Rango r)
        {
            v = c.Matricial ? ValorCelda(r.Hoja, r.F1, r.C1) : CeldaImplicita(r, c);
        }

        if (v is Matriz m)
        {
            v = m.Filas > 0 && m.Columnas > 0 ? m.V[0, 0] : ErroresExcel.Valor;

            if (v is Rango r2)
            {
                v = ValorCelda(r2.Hoja, r2.F1, r2.C1);
            }
        }

        return v switch
        {
            null => 0.0,
            double d when double.IsNaN(d) || double.IsInfinity(d) => ErroresExcel.Num,
            _ => v,
        };
    }

    /// <summary>
    /// Un rango donde se espera un valor: en una formula normal, la celda del rango en el
    /// mismo renglon (o columna) que la formula, como Excel; en una de matriz, todos sus valores.
    /// </summary>
    internal object? Escalar(object? v, in Contexto c) => v switch
    {
        Rango r => c.Matricial ? AMatriz(r) : CeldaImplicita(r, c),
        _ => v,
    };

    internal object? CeldaImplicita(Rango r, in Contexto c)
    {
        if (r.EsCelda)
        {
            return ValorCelda(r.Hoja, r.F1, r.C1);
        }

        if (r.C1 == r.C2 && c.Fila >= r.F1 && c.Fila <= r.F2)
        {
            return ValorCelda(r.Hoja, c.Fila, r.C1);
        }

        if (r.F1 == r.F2 && c.Columna >= r.C1 && c.Columna <= r.C2)
        {
            return ValorCelda(r.Hoja, r.F1, c.Columna);
        }

        return ErroresExcel.Valor;
    }

    /// <summary>El rango recortado a lo que tiene datos (una columna completa A:A no son un millon de renglones).</summary>
    internal (int F2, int C2) Limite(Rango r)
    {
        var h = r.Hoja.Externa ? (Hoja(r.Hoja.Nombre) ?? r.Hoja) : r.Hoja;
        var maxF = Math.Max(h.MaxFila, r.Hoja.MaxFila);
        var maxC = Math.Max(h.MaxColumna, r.Hoja.MaxColumna);
        return (Math.Min(r.F2, Math.Max(r.F1, maxF)), Math.Min(r.C2, Math.Max(r.C1, maxC)));
    }

    internal Matriz AMatriz(Rango r)
    {
        var (f2, c2) = Limite(r);
        var m = new object?[f2 - r.F1 + 1, c2 - r.C1 + 1];

        for (var i = r.F1; i <= f2; i++)
        {
            for (var j = r.C1; j <= c2; j++)
            {
                m[i - r.F1, j - r.C1] = ValorCelda(r.Hoja, i, j);
            }
        }

        return new Matriz(m);
    }

    /// <summary>Todo el rango como matriz, con sus vacios (SUMPRODUCT necesita el tamaño exacto).</summary>
    internal Matriz AMatrizCompleta(Rango r)
    {
        var filas = Math.Min(r.Filas, 200000);
        var cols = Math.Min(r.Columnas, 1000);
        var m = new object?[filas, cols];

        for (var i = 0; i < filas; i++)
        {
            for (var j = 0; j < cols; j++)
            {
                m[i, j] = r.F1 + i > r.Hoja.MaxFila && !r.Hoja.Externa ? null : ValorCelda(r.Hoja, r.F1 + i, r.C1 + j);
            }
        }

        return new Matriz(m);
    }

    /// <summary>Los valores que no estan vacios de un rango (para SUM, MAX, COUNTIF...), de arriba abajo.</summary>
    internal IEnumerable<object?> ValoresDe(Rango r)
    {
        var (f2, c2) = Limite(r);
        var area = (long)(f2 - r.F1 + 1) * (c2 - r.C1 + 1);
        var h = r.Hoja;

        if (area > 4 * Math.Max(1, h.Celdas.Count) && !h.Externa)
        {
            // Mucho rango y pocas celdas: se recorren las celdas que hay (una celda nueva adentro cambia la cuenta).
            AnotarRango(r);
            var claves = h.Celdas.Keys.Select(HojaCalculo.DeClave)
                .Where(p => p.Fila >= r.F1 && p.Fila <= f2 && p.Columna >= r.C1 && p.Columna <= c2)
                .OrderBy(p => p.Fila).ThenBy(p => p.Columna).ToList();

            foreach (var (f, c) in claves)
            {
                var v = ValorCelda(h, f, c);

                if (v is not null)
                {
                    yield return v;
                }
            }

            yield break;
        }

        for (var f = r.F1; f <= f2; f++)
        {
            for (var c = r.C1; c <= c2; c++)
            {
                var v = ValorCelda(h, f, c);

                if (v is not null)
                {
                    yield return v;
                }
            }
        }
    }

    // ------------------------------------------------------------------ lo que usa CadLink

    /// <summary>
    /// Corre el calculo en un hilo con mucha pila: una cadena de celdas que dependen una de
    /// otra (miles de renglones) se calcula sin desbordarla.
    /// </summary>
    private static T EnPila<T>(Func<T> f)
    {
        T res = default!;
        Exception? error = null;
        var hilo = new Thread(() =>
        {
            try
            {
                res = f();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        }, 512 * 1024 * 1024);
        hilo.Start();
        hilo.Join();

        if (error is OperationCanceledException cancelado)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(cancelado).Throw();
        }

        if (error is not null)
        {
            throw new InvalidOperationException("No se pudo calcular el libro: " + error.Message, error);
        }

        return res;
    }

    /// <summary>El valor de una celda («DATOS», 5, 3), calculado por CadLink.</summary>
    public object? Valor(string hoja, int fila, int columna)
    {
        var h = Hoja(hoja);
        return h is null ? null : EnPila(() => ValorCelda(h, fila, columna));
    }

    /// <summary>Los valores de un rango (los que no estan vacios), calculados por CadLink.</summary>
    public Dictionary<(int Fila, int Columna), object?> Valores(string hoja, RangoCeldas rango)
    {
        var res = new Dictionary<(int Fila, int Columna), object?>();
        var h = Hoja(hoja);

        if (h is null)
        {
            return res;
        }

        return EnPila(() =>
        {
            foreach (var (k, _) in h.Celdas.ToList())
            {
                var (f, c) = HojaCalculo.DeClave(k);

                if (rango.Contiene(f, c))
                {
                    res[(f, c)] = ValorCelda(h, f, c);
                }
            }

            return res;
        });
    }

    /// <summary>La celda tiene formula (del libro, o escrita en CadLink).</summary>
    public bool EsFormula(string hoja, int fila, int columna) =>
        Hoja(hoja) is { } h && h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var c) && c.Formula;

    /// <summary>
    /// Lo que es una celda para la app (AppDeHoja). Hace falta distinguir mas que «tiene
    /// formula»: los libros escriben unidades y rotulos con formulas sin referencias
    /// («="t·m"» en TRABES), que en la app son texto y no resultados; y una formula que el
    /// usuario escribio en CadLink («=3.7+0.15») sigue siendo un dato que puede volver a cambiar.
    /// </summary>
    public ClaseDeCelda Clase(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var cel) || !cel.Formula)
        {
            return ClaseDeCelda.Valor;
        }

        // La formula del libro que se volvio a poner (↺ automatico) es otra vez del libro, no escrita.
        if (cel.Editada && !cel.Automatica)
        {
            return ClaseDeCelda.Escrita;
        }

        Preparar(h, cel, fila, columna);
        return cel.Arbol is { } a && SoloConstantes(a) ? ClaseDeCelda.Constante : ClaseDeCelda.Resultado;
    }

    /// <summary>La formula que el usuario escribio en CadLink en esa celda («=3.7+0.15»), o null.</summary>
    public string? FormulaEscrita(string hoja, int fila, int columna) =>
        Hoja(hoja) is { } h && h.Celdas.TryGetValue(HojaCalculo.Clave(fila, columna), out var c) && c is { Formula: true, Editada: true, Automatica: false, Texto: { } t }
            ? "=" + t
            : null;

    /// <summary>Una formula que no depende de nada: numeros, textos y operaciones entre ellos.</summary>
    private static bool SoloConstantes(Nodo n) => n switch
    {
        NConstante or NMatriz => true,
        NUnario u => SoloConstantes(u.A),
        NBinario b => SoloConstantes(b.A) && SoloConstantes(b.B),
        _ => false,
    };

    /// <summary>Los resultados de las formulas de una hoja, como quedaron en el ultimo calculo (Recalcular).</summary>
    public Dictionary<(int Fila, int Columna), object?> ValoresDeFormulas(string hoja)
    {
        var res = new Dictionary<(int Fila, int Columna), object?>();

        if (Hoja(hoja) is { } h)
        {
            foreach (var (k, c) in h.Celdas)
            {
                if (c.Formula)
                {
                    res[HojaCalculo.DeClave(k)] = c.Valor;
                }
            }
        }

        return res;
    }

    /// <summary>Vuelve a calcular todas las formulas.</summary>
    public void Recalcular()
    {
        TodoCambia();
        EnPila(() =>
        {
            foreach (var h in _hojas)
            {
                foreach (var (k, c) in h.Celdas.ToList())
                {
                    if (c.Formula && !c.Fija)
                    {
                        var (f, col) = HojaCalculo.DeClave(k);
                        ValorCelda(h, f, col);
                    }
                }
            }

            return 0;
        });
    }

    /// <summary>
    /// Recalcula todo desde cero y compara cada resultado con el que guardo Excel: asi se sabe
    /// que CadLink calcula el libro igual que Excel.
    /// </summary>
    public ComparacionConExcel CompararConExcel(int maximoDiferencias = 50)
    {
        Recalcular();
        var total = 0;
        var iguales = 0;
        var sinExcel = 0;
        var dif = new List<DiferenciaConExcel>();

        foreach (var h in _hojas)
        {
            foreach (var (k, c) in h.Celdas)
            {
                if (!c.Formula)
                {
                    continue;
                }

                total++;

                if (c.Guardado is null)
                {
                    sinExcel++;
                    continue;
                }

                if (Iguales(c.Guardado, c.Valor))
                {
                    iguales++;
                    continue;
                }

                if (dif.Count < maximoDiferencias)
                {
                    var (f, col) = HojaCalculo.DeClave(k);
                    var texto = c.Texto ?? (c.Maestra?.Texto is { } mt ? "(compartida) " + mt : string.Empty);
                    dif.Add(new DiferenciaConExcel(h.Nombre, LibroConFormato.NombreColumna(col) + f.ToString(CultureInfo.InvariantCulture), texto, c.Guardado, c.Valor));
                }
            }
        }

        return new ComparacionConExcel(total, iguales, sinExcel, dif);
    }

    /// <summary>Dos resultados son el mismo (los numeros, con la precision que muestra Excel).</summary>
    public static bool Iguales(object? a, object? b) => (a, b) switch
    {
        (double x, double y) => x == y || Math.Abs(x - y) <= 1e-9 * Math.Max(Math.Abs(x), Math.Abs(y)) || (Math.Abs(x) < 1e-11 && Math.Abs(y) < 1e-11),
        (string x, string y) => string.Equals(x, y, StringComparison.Ordinal),
        (bool x, bool y) => x == y,
        (ErrorExcel x, ErrorExcel y) => x.Texto == y.Texto,
        (null, null) => true,
        (null, string { Length: 0 }) or (string { Length: 0 }, null) => true,
        _ => false,
    };

    /// <summary>
    /// Escribe un dato como en Excel: numero si lo es («2.5», «2,5», «1,250», «5%»), formula si
    /// empieza con «=», VERDADERO/FALSO, o texto (con «'» delante queda como texto). Vacio
    /// borra la celda. No se escribe encima de una formula del libro, salvo en las que el libro presenta
    /// como dato (CeldasForzables): ahi el valor reemplaza la formula, como en Excel, y la formula se guarda
    /// para volver a «automatico» escribiendola otra vez («=» y la formula de antes; LibroCalculo.Forzar.cs).
    /// El renglon 0 (FilaDeDatos) no es de la hoja: son los datos que guarda CadLink sin celda (LibroCalculo.Datos.cs),
    /// la columna dice cual. Despues, lo que depende de lo escrito y lo pone CadLink (FSit y FRes como PRODISIS en
    /// ESPECTRO (ER), RespuestaEnRocaDeHoja) se vuelve a poner.
    /// </summary>
    public bool Escribir(string hoja, int fila, int columna, string texto, out string? error)
    {
        // El tipo de terreno de ESPECTRO (ER) va como lo pide la hoja («2» o «Tipo II» se escriben «II»; RespuestaEnRocaDeHoja).
        if (fila != FilaDeDatos)
        {
            if (RespuestaEnRocaDeHoja.TerrenoComoLaHoja(this, hoja, fila, columna, texto, out error) is not { } escrito)
            {
                return false;
            }

            texto = escrito;
        }

        var ok = fila == FilaDeDatos ? EscribirDato(hoja, columna, texto, out error) : EscribirCelda(hoja, fila, columna, texto, out error);

        if (ok)
        {
            RespuestaEnRocaDeHoja.DespuesDeEscribir(this, hoja, fila, columna);
        }

        return ok;
    }

    /// <summary>Escribir en una celda de la hoja (sin lo que CadLink pone despues).</summary>
    private bool EscribirCelda(string hoja, int fila, int columna, string texto, out string? error)
    {
        error = null;
        var h = Hoja(hoja);

        if (h is null)
        {
            error = $"El libro no tiene la hoja «{hoja}».";
            return false;
        }

        var k = HojaCalculo.Clave(fila, columna);
        h.Celdas.TryGetValue(k, out var cel);

        // ↺ automatico: la formula del libro, escrita otra vez.
        if (cel?.DelLibro is { } delLibro && EsLaFormula(texto, delLibro))
        {
            Automatico(h, k, cel);
            return true;
        }

        if (cel is { Formula: true } && (!cel.Editada || cel.Automatica))
        {
            if (!SePuedeForzar(h, k, cel) && !ReglaDeForzar(h, k, cel))
            {
                error = "Esa celda tiene una fórmula del libro: se calcula sola.";
                return false;
            }

            // Escribir la misma formula que ya tiene no cambia nada.
            if (TextoDeFormula(h, fila, columna) is { } actual && EsLaFormula(texto, actual[1..]))
            {
                return true;
            }

            Forzar(h, k, cel, fila, columna);
        }

        var existia = cel is not null;
        var eraFormula = cel?.Formula == true;
        var crece = fila > h.MaxFila || columna > h.MaxColumna;
        cel ??= new Celda();
        var t = (texto ?? string.Empty).Trim();
        cel.Formula = false;
        cel.Texto = null;
        cel.Arbol = null;
        cel.Preparada = false;
        cel.Fija = false;
        cel.Maestra = null;

        if (t.Length == 0)
        {
            cel.Valor = null;
        }
        else if (t.StartsWith('=') && t.Length > 1)
        {
            try
            {
                LectorFormula.Leer(t, this);
            }
            catch (FormulaInvalida ex)
            {
                error = "La fórmula no se entiende: " + ex.Message;
                return false;
            }

            cel.Formula = true;
            cel.Texto = t[1..];
            cel.Generacion = -1;
        }
        else if (t.StartsWith('\''))
        {
            cel.Valor = t[1..];
        }
        else if (NumeroEscrito(t) is { } n)
        {
            cel.Valor = n;
        }
        else if (t.Equals("VERDADERO", StringComparison.OrdinalIgnoreCase) || t.Equals("TRUE", StringComparison.OrdinalIgnoreCase))
        {
            cel.Valor = true;
        }
        else if (t.Equals("FALSO", StringComparison.OrdinalIgnoreCase) || t.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
        {
            cel.Valor = false;
        }
        else
        {
            cel.Valor = texto!.Trim();
        }

        cel.Editada = true;
        _cambiosSinGuardar = true;
        h.Celdas[k] = cel;
        h.MaxFila = Math.Max(h.MaxFila, fila);
        h.MaxColumna = Math.Max(h.MaxColumna, columna);

        // Un numero, un texto o un vacio en una celda que ya ocupaba la hoja: solo deja de estar al dia
        // lo que depende de ella. Una formula escrita (o que se quita) cambia lo que leen las formulas, y
        // una celda fuera de lo que ocupaba la hoja cambia los rangos recortados (A:A llega hasta la ultima
        // celda): ahi todo se vuelve a calcular, como antes.
        if (_soloLoQueDepende && !Manual && !cel.Formula && !eraFormula && !crece)
        {
            _version++;
            Invalidar(h, k, nueva: !existia);
        }
        else
        {
            TodoCambia();
            _invalidadas = -1;
        }

        return true;
    }

    /// <summary>«250», «2.5», «1,250.5», «2,5» (coma decimal) y «5%» como numero; si no, null.</summary>
    internal static double? NumeroEscrito(string t)
    {
        var factor = 1.0;

        if (t.EndsWith('%'))
        {
            factor = 0.01;
            t = t[..^1].Trim();
        }

        if (!t.Contains('.') && t.Count(c => c == ',') == 1 && !Regex.IsMatch(t, @",\d{3}$"))
        {
            t = t.Replace(',', '.');
        }

        return t.Length > 0 && (char.IsDigit(t[0]) || t[0] is '-' or '+' or '.')
               && double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var n)
            ? n * factor
            : null;
    }

    /// <summary>
    /// Lo que hay que escribir en el archivo: los datos escritos en CadLink y los resultados que
    /// cambiaron respecto de los que traia. Recalcula todo antes.
    /// </summary>
    internal Dictionary<HojaCalculo, Dictionary<(int Fila, int Columna), Celda>> Cambios(CancellationToken cancelar = default)
    {
        CalcularLoQueFalta(cancelar);
        var res = new Dictionary<HojaCalculo, Dictionary<(int Fila, int Columna), Celda>>();

        foreach (var h in _hojas)
        {
            foreach (var (k, c) in h.Celdas)
            {
                if (c.Editada || (c.Formula && !c.Fija && !Iguales(c.Guardado, c.Valor)))
                {
                    if (!res.TryGetValue(h, out var d))
                    {
                        res[h] = d = new Dictionary<(int Fila, int Columna), Celda>();
                    }

                    d[HojaCalculo.DeClave(k)] = c;
                }
            }
        }

        return res;
    }

    /// <summary>
    /// Calcula las formulas que no estan al dia (las que dependen de lo que se escribio, y las que nunca
    /// se han pedido); las demas ya tienen su resultado. Da lo mismo que Recalcular, sin volver a hacer lo
    /// que ya esta. «cancelar»: entre formula y formula (un dato nuevo no espera a que se guarde el libro).
    /// </summary>
    internal void CalcularLoQueFalta(CancellationToken cancelar = default)
    {
        EnPila(() =>
        {
            foreach (var h in _hojas)
            {
                foreach (var (k, c) in h.Celdas.ToList())
                {
                    if (c.Formula && !c.Fija && c.Generacion != _generacion)
                    {
                        cancelar.ThrowIfCancellationRequested();
                        var (f, col) = HojaCalculo.DeClave(k);
                        ValorCelda(h, f, col);
                    }
                }
            }

            return 0;
        });
    }

    /// <summary>Despues de guardar: lo guardado es lo de ahora.</summary>
    internal void Guardado()
    {
        foreach (var c in _hojas.SelectMany(h => h.Celdas.Values))
        {
            c.Guardado = c.Valor;
            c.Editada = false;
            c.Automatica = false;
        }

        _cambiosSinGuardar = false;
        FormatoPendiente = null;
        _nombresDeMacro.Clear();
        EstructuraGuardada();
        CorrimientosGuardados();

        foreach (var h in _hojas)
        {
            h.Hijas = null;
        }
    }

    /// <summary>
    /// Guarda en el archivo los datos escritos y los resultados nuevos, sin tocar nada mas
    /// (EscritorLibro). «destino» null = el mismo archivo.
    /// </summary>
    public void Guardar(string origen, string? destino = null) => EscritorLibro.Guardar(this, origen, destino ?? origen);

    /// <summary>
    /// Como Guardar, pero se puede dejar a medias («cancelar»: llega un dato nuevo): entonces no se escribe
    /// nada, lo calculado se queda y HayCambios sigue diciendo que falta guardar (OperationCanceledException).
    /// </summary>
    public void Guardar(string origen, string? destino, CancellationToken cancelar) => EscritorLibro.Guardar(this, origen, destino ?? origen, cancelar);
}
