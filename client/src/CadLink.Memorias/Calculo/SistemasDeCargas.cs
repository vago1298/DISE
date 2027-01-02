using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS SISTEMAS DE PISO DEL ANALISIS DE CARGAS DE LA MEMORIA, PARA LAS LOSAS LEIDAS DE ETABS (RONDA 27)
//
//  «en ETABS están como set load pattern [Shell Uniform Load Sets] y esos a su vez están relacionados con el análisis de
//  cargas». El libro nuevo de análisis de cargas (se hace aparte) da, por cada sistema de piso, sus cargas en nombres
//  definidos del libro. EL CONTRATO (lo que CadLink busca, en kg/m², sin factorizar):
//
//      CM_<SISTEMA>       carga muerta sin el peso propio de la losa (acabados, firme, plafón, muros divisorios...)
//      CVMAX_<SISTEMA>    carga viva máxima Wm
//      CVMED_<SISTEMA>    carga viva media W           (también CVM_<SISTEMA>)
//      CVINST_<SISTEMA>   carga viva instantánea Wa    (también CVA_<SISTEMA>)
//      PP_<SISTEMA>       el peso propio, si el libro lo da (solo se informa: CadLink lo calcula con h·γ)
//
//  <SISTEMA> es el nombre del sistema (ENTREPISO, AZOTEA, AZOTEA_TINACO...), el mismo que conviene darle al Shell Uniform
//  Load Set de ETABS: si un conjunto se llama como un sistema, la vista lo propone; el usuario escoge para cada conjunto
//  «por sus patrones» (lo que dice ETABS) o «sistema X» (lo del análisis de cargas). Cada nombre apunta a una celda; se
//  toma el valor que tiene guardado el libro (la memoria guarda sus libros calculados). Si no hay libro con esos nombres,
//  la vista no ofrece sistemas y todo va por los patrones.
//
//  Se leen los libros .xlsx y .xlsm de la carpeta de la copia (la de la memoria), sin abrirlos con Excel: el workbook.xml
//  (los nombres definidos) y la hoja de cada celda. La carpeta de las plantillas no cuenta (sus valores son de ejemplo).
// ============================================================================

/// <summary>Un sistema de piso del análisis de cargas, kg/m² (null si el libro no da ese valor).</summary>
public sealed record SistemaDeCargas(string Nombre, string Libro, double? CM, double? CVMax, double? CVMed, double? CVInst, double? PP = null);

public static class SistemasDeCargas
{
    private static readonly Regex NombreDelContrato = new(@"^(CM|CVMAX|CVMED|CVM|CVINST|CVA|PP)_(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly object Candado = new();
    private static readonly Dictionary<string, (DateTime Fecha, long Largo, IReadOnlyList<SistemaDeCargas> Sistemas)> Leidos = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Los sistemas de los libros de la carpeta de «ruta» (sin el mismo libro), o ninguno.</summary>
    public static IReadOnlyList<SistemaDeCargas> DeLaCarpeta(string? ruta)
    {
        if (string.IsNullOrEmpty(ruta) || Path.GetDirectoryName(Path.GetFullPath(ruta)) is not { } carpeta || !Directory.Exists(carpeta) || EsDePlantillas(carpeta))
        {
            return Array.Empty<SistemaDeCargas>();
        }

        var res = new List<SistemaDeCargas>();

        try
        {
            foreach (var f in Directory.EnumerateFiles(carpeta).Where(f => (f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
                                                                             && !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal)
                                                                             && !string.Equals(Path.GetFullPath(f), Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase))
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                res.AddRange(DelLibro(f));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return res.GroupBy(s => s.Nombre, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }

    /// <summary>La carpeta Plantillas/Hojas de CadLink: sus libros traen datos de ejemplo.</summary>
    private static bool EsDePlantillas(string carpeta) =>
        string.Equals(Path.GetFileName(carpeta), "Hojas", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Path.GetFileName(Path.GetDirectoryName(carpeta) ?? string.Empty), "Plantillas", StringComparison.OrdinalIgnoreCase);

    /// <summary>Los sistemas de un libro (con caché por fecha y tamaño del archivo).</summary>
    public static IReadOnlyList<SistemaDeCargas> DelLibro(string ruta)
    {
        try
        {
            var info = new FileInfo(ruta);

            lock (Candado)
            {
                if (Leidos.TryGetValue(ruta, out var ya) && ya.Fecha == info.LastWriteTimeUtc && ya.Largo == info.Length)
                {
                    return ya.Sistemas;
                }
            }

            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var s = Leer(fs, Path.GetFileName(ruta));

            lock (Candado)
            {
                Leidos[ruta] = (info.LastWriteTimeUtc, info.Length, s);
            }

            return s;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return Array.Empty<SistemaDeCargas>();
        }
    }

    /// <summary>Los sistemas de un libro leído de un flujo (ver el contrato en el encabezado).</summary>
    public static IReadOnlyList<SistemaDeCargas> Leer(Stream libro, string nombreDelLibro)
    {
        using var zip = new ZipArchive(libro, ZipArchiveMode.Read, leaveOpen: true);
        XNamespace m = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";

        XDocument? Parte(string n)
        {
            var e = zip.GetEntry(n);

            if (e is null)
            {
                return null;
            }

            using var s = e.Open();
            return XDocument.Load(s);
        }

        var wb = Parte("xl/workbook.xml");

        if (wb?.Root is null)
        {
            return Array.Empty<SistemaDeCargas>();
        }

        var nombres = wb.Root.Element(m + "definedNames")?.Elements(m + "definedName")
            .Select(d => (Nombre: (string?)d.Attribute("name") ?? string.Empty, Ref: d.Value.Trim()))
            .Where(d => NombreDelContrato.IsMatch(d.Nombre)).ToList() ?? new();

        if (nombres.Count == 0)
        {
            return Array.Empty<SistemaDeCargas>();
        }

        var rels = Parte("xl/_rels/workbook.xml.rels")?.Root?.Elements(pr + "Relationship")
            .ToDictionary(x => (string?)x.Attribute("Id") ?? string.Empty, x => (string?)x.Attribute("Target") ?? string.Empty) ?? new Dictionary<string, string>();
        var hojas = wb.Root.Element(m + "sheets")?.Elements(m + "sheet")
            .ToDictionary(x => (string?)x.Attribute("name") ?? string.Empty, x => rels.TryGetValue((string?)x.Attribute(r + "id") ?? string.Empty, out var t) ? t : string.Empty,
                StringComparer.OrdinalIgnoreCase) ?? new Dictionary<string, string>();
        var cache = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);

        double? Valor(string referencia)
        {
            // 'HOJA'!$C$10 o HOJA!C10
            var k = referencia.LastIndexOf('!');

            if (k <= 0)
            {
                return null;
            }

            var hoja = referencia[..k].Trim('\'').Replace("''", "'");
            var celda = referencia[(k + 1)..].Replace("$", string.Empty).Split(':')[0].ToUpperInvariant();

            if (!hojas.TryGetValue(hoja, out var destino) || destino.Length == 0)
            {
                return null;
            }

            if (!cache.TryGetValue(hoja, out var valores))
            {
                valores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                var ruta = destino.StartsWith('/') ? destino.TrimStart('/') : "xl/" + destino;

                if (Parte(ruta)?.Root is { } sh)
                {
                    foreach (var c in sh.Descendants(m + "c"))
                    {
                        var t = (string?)c.Attribute("t");
                        var v = c.Element(m + "v")?.Value;

                        if ((t is null or "n") && v is not null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                        {
                            valores[(string?)c.Attribute("r") ?? string.Empty] = d;
                        }
                    }
                }

                cache[hoja] = valores;
            }

            return valores.TryGetValue(celda, out var x) ? x : null;
        }

        var porSistema = new Dictionary<string, Dictionary<string, double?>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (nombre, referencia) in nombres)
        {
            var g = NombreDelContrato.Match(nombre);
            var clave = g.Groups[1].Value.ToUpperInvariant() switch { "CVM" => "CVMED", "CVA" => "CVINST", var x => x };
            var sistema = g.Groups[2].Value.ToUpperInvariant();

            if (!porSistema.TryGetValue(sistema, out var d))
            {
                porSistema[sistema] = d = new Dictionary<string, double?>();
            }

            d[clave] = Valor(referencia);
        }

        return porSistema.Where(kv => kv.Value.ContainsKey("CM") || kv.Value.ContainsKey("CVMAX"))
            .Select(kv => new SistemaDeCargas(kv.Key, nombreDelLibro, Get(kv.Value, "CM"), Get(kv.Value, "CVMAX"), Get(kv.Value, "CVMED"), Get(kv.Value, "CVINST"), Get(kv.Value, "PP")))
            .OrderBy(s => s.Nombre, StringComparer.OrdinalIgnoreCase).ToList();

        static double? Get(Dictionary<string, double?> d, string k) => d.TryGetValue(k, out var v) ? v : null;
    }
}
