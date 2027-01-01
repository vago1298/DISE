using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  LOS ESTADOS DE CARGA Y LAS COMBINACIONES DEL MODELO, GUARDADOS EN LA CARPETA DE LA MEMORIA (RONDA 26)
//
//  «En 2.1.2 pon mis estados de carga y combinaciones de ETABS o SAP en Word así como viene mi memoria de cálculo de ejemplo». El boton
//  «Agregar vistas del modelo» lee, ademas del modelo, lo que ETABS o SAP2000 tiene definido (CadLink.Etabs/CargasCsi.cs):
//    - los patrones de carga (Load Patterns): nombre, tipo (Dead, Live, Seismic…) y multiplicador de peso propio;
//    - los casos de analisis (Load Cases): nombre y tipo (Linear Static, Response Spectrum, Modal - Eigen…);
//    - las combinaciones (Load Combinations): nombre, tipo (Linear Add, Envelope…) y sus terminos, cada uno con su factor;
//  y lo deja junto al modelo, en la carpeta de la memoria:
//
//      <carpeta>\modelo\cargas.json
//
//  Los tipos van ya con el nombre con que ETABS los escribe en sus tablas (los de la memoria modelo: su 2.1.2 es la tabla «TABLE:
//  Load Combination Definitions» de ETABS pegada desde Excel). 2.1.2 los pone como tablas de Word con ese mismo formato
//  (Salida/EstadosDeCargaEnLaMemoria.cs). Es de CadLink: no lo toca Excel ni ETABS.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un patron de carga: su nombre, su tipo como lo escribe ETABS y su multiplicador de peso propio (null si no se leyo).</summary>
public sealed record PatronDeCarga(string Nombre, string Tipo, double? PesoPropio);

/// <summary>Un caso de analisis: su nombre y su tipo como lo escribe ETABS.</summary>
public sealed record CasoDeAnalisis(string Nombre, string Tipo);

/// <summary>Un termino de una combinacion: el caso o la combinacion que suma y su factor.</summary>
public sealed record TerminoDeCombinacion(string Nombre, double Factor);

/// <summary>Una combinacion: su nombre, su tipo como lo escribe ETABS y sus terminos.</summary>
public sealed record CombinacionDelModelo(string Nombre, string Tipo, IReadOnlyList<TerminoDeCombinacion> Terminos);

/// <summary>Los estados de carga y las combinaciones del modelo (ver el encabezado del archivo).</summary>
public sealed class CargasDelModelo
{
    /// <summary>El archivo, en la carpeta del modelo (ModeloParaVistas.Carpeta).</summary>
    public const string Archivo = "cargas.json";

    public const int VersionActual = 1;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string Programa { get; init; } = "ETABS";

    public string Modelo { get; init; } = string.Empty;

    public string Leido { get; init; } = string.Empty;

    public List<PatronDeCarga> Patrones { get; } = new();

    public List<CasoDeAnalisis> Casos { get; } = new();

    public List<CombinacionDelModelo> Combinaciones { get; } = new();

    /// <summary>¿Trae algo que poner en 2.1.2?</summary>
    public bool TieneAlgo => Patrones.Count + Casos.Count + Combinaciones.Count > 0;

    /// <summary>Donde va, dentro de la carpeta de la memoria.</summary>
    public static string Ruta(string carpetaMemoria) => Path.Combine(carpetaMemoria, ModeloParaVistas.Carpeta, Archivo);

    /// <summary>Su huella (cambia si cambia algo): la de la vista previa.</summary>
    public string Huella => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Json()))).Substring(0, 10).ToLowerInvariant();

    /// <summary>«5 patrones, 7 casos y 24 combinaciones», para decirlo.</summary>
    public string Resumen() =>
        $"{Patrones.Count.ToString(Inv)} patr{(Patrones.Count == 1 ? "ón" : "ones")} de carga, {Casos.Count.ToString(Inv)} caso{(Casos.Count == 1 ? "" : "s")} "
        + $"y {Combinaciones.Count.ToString(Inv)} combinaci{(Combinaciones.Count == 1 ? "ón" : "ones")}";

    /// <summary>
    /// Lo leido de ETABS o SAP2000 (CadLink.Etabs.CargasCsi, con los numeros de sus enumeraciones) con los nombres de ETABS: el tipo de cada
    /// patron (eLoadPatternType), de cada caso (eLoadCaseType y su subtipo) y de cada combinacion (eCType).
    /// </summary>
    public static CargasDelModelo De(string programa, string modelo, string leido, IEnumerable<(string Nombre, int Tipo, double? PesoPropio)> patrones,
        IEnumerable<(string Nombre, int Tipo, int SubTipo)> casos, IEnumerable<(string Nombre, int Tipo, IEnumerable<(string Nombre, double Factor)> Terminos)> combinaciones)
    {
        var c = new CargasDelModelo { Programa = programa, Modelo = modelo, Leido = leido };
        c.Patrones.AddRange(patrones.Select(p => new PatronDeCarga(p.Nombre, p.Tipo > 0 ? NombreDelPatron(p.Tipo) : string.Empty, p.PesoPropio)));
        c.Casos.AddRange(casos.Select(x => new CasoDeAnalisis(x.Nombre, x.Tipo > 0 ? NombreDelCaso(x.Tipo, x.SubTipo) : string.Empty)));
        c.Combinaciones.AddRange(combinaciones.Select(x => new CombinacionDelModelo(x.Nombre, NombreDeLaCombinacion(x.Tipo),
            x.Terminos.Select(t => new TerminoDeCombinacion(t.Nombre, t.Factor)).ToList())));
        return c;
    }

    // ------------------------------------------------------------------ el archivo

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed class PatronJson
    {
        [JsonPropertyName("nombre")] public string? Nombre { get; set; }
        [JsonPropertyName("tipo")] public string? Tipo { get; set; }
        [JsonPropertyName("pesoPropio")] public double? PesoPropio { get; set; }
    }

    private sealed class CasoJson
    {
        [JsonPropertyName("nombre")] public string? Nombre { get; set; }
        [JsonPropertyName("tipo")] public string? Tipo { get; set; }
    }

    private sealed class TerminoJson
    {
        [JsonPropertyName("nombre")] public string? Nombre { get; set; }
        [JsonPropertyName("factor")] public double Factor { get; set; }
    }

    private sealed class CombinacionJson
    {
        [JsonPropertyName("nombre")] public string? Nombre { get; set; }
        [JsonPropertyName("tipo")] public string? Tipo { get; set; }
        [JsonPropertyName("terminos")] public List<TerminoJson> Terminos { get; set; } = new();
    }

    private sealed class ArchivoJson
    {
        [JsonPropertyName("version")] public int Version { get; set; } = VersionActual;
        [JsonPropertyName("programa")] public string? Programa { get; set; }
        [JsonPropertyName("modelo")] public string? Modelo { get; set; }
        [JsonPropertyName("leido")] public string? Leido { get; set; }
        [JsonPropertyName("patrones")] public List<PatronJson> Patrones { get; set; } = new();
        [JsonPropertyName("casos")] public List<CasoJson> Casos { get; set; } = new();
        [JsonPropertyName("combinaciones")] public List<CombinacionJson> Combinaciones { get; set; } = new();
    }

    public string Json() => JsonSerializer.Serialize(new ArchivoJson
    {
        Programa = Programa,
        Modelo = Modelo,
        Leido = Leido,
        Patrones = Patrones.Select(p => new PatronJson { Nombre = p.Nombre, Tipo = p.Tipo, PesoPropio = p.PesoPropio }).ToList(),
        Casos = Casos.Select(c => new CasoJson { Nombre = c.Nombre, Tipo = c.Tipo }).ToList(),
        Combinaciones = Combinaciones.Select(c => new CombinacionJson
        {
            Nombre = c.Nombre, Tipo = c.Tipo, Terminos = c.Terminos.Select(t => new TerminoJson { Nombre = t.Nombre, Factor = t.Factor }).ToList(),
        }).ToList(),
    }, Opciones);

    /// <summary>Lo lee de un JSON; InvalidDataException si no es el de CadLink o es de una version mas nueva.</summary>
    public static CargasDelModelo DeJson(string json)
    {
        ArchivoJson? a;

        try
        {
            a = JsonSerializer.Deserialize<ArchivoJson>(json, Opciones);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Los estados de carga guardados de la memoria están dañados: " + ex.Message, ex);
        }

        if (a is null)
        {
            throw new InvalidDataException("Los estados de carga guardados de la memoria están vacíos.");
        }

        if (a.Version > VersionActual)
        {
            throw new InvalidDataException($"Los estados de carga guardados son de una versión más nueva de CadLink (formato {a.Version.ToString(Inv)}).");
        }

        var c = new CargasDelModelo { Programa = a.Programa ?? "ETABS", Modelo = a.Modelo ?? string.Empty, Leido = a.Leido ?? string.Empty };
        c.Patrones.AddRange((a.Patrones ?? new()).Select(p => new PatronDeCarga(p.Nombre ?? string.Empty, p.Tipo ?? string.Empty, p.PesoPropio)));
        c.Casos.AddRange((a.Casos ?? new()).Select(x => new CasoDeAnalisis(x.Nombre ?? string.Empty, x.Tipo ?? string.Empty)));
        c.Combinaciones.AddRange((a.Combinaciones ?? new()).Select(x => new CombinacionDelModelo(x.Nombre ?? string.Empty, x.Tipo ?? string.Empty,
            (x.Terminos ?? new()).Select(t => new TerminoDeCombinacion(t.Nombre ?? string.Empty, t.Factor)).ToList())));
        return c;
    }

    /// <summary>Lo guarda en la carpeta de la memoria (a un temporal y luego se reemplaza). Devuelve la ruta.</summary>
    public string Guardar(string carpetaMemoria)
    {
        var ruta = Ruta(carpetaMemoria);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        var tmp = ruta + ".tmp";
        File.WriteAllText(tmp, Json(), new UTF8Encoding(false));
        File.Move(tmp, ruta, overwrite: true);
        return ruta;
    }

    /// <summary>Lo guardado en la carpeta de la memoria, o null si no hay (InvalidDataException si esta dañado).</summary>
    public static CargasDelModelo? Leer(string carpetaMemoria)
    {
        var ruta = Ruta(carpetaMemoria);
        return File.Exists(ruta) ? DeJson(File.ReadAllText(ruta)) : null;
    }

    // ------------------------------------------------------------------ los nombres de ETABS

    /// <summary>El tipo de un patron (eLoadPatternType) como lo escribe ETABS en «Load Pattern Definitions».</summary>
    public static string NombreDelPatron(int tipo) => tipo switch
    {
        1 => "Dead",
        2 => "Superimposed Dead",
        3 => "Live",
        4 => "Reducible Live",
        5 => "Seismic",
        6 => "Wind",
        7 => "Snow",
        8 => "Other",
        9 => "Move",
        10 => "Temperature",
        11 => "Roof Live",
        12 => "Notional",
        13 => "Pattern Live",
        _ => "Other (" + tipo.ToString(Inv) + ")",
    };

    /// <summary>El tipo de un caso (eLoadCaseType, y el subtipo del modal) como lo escribe ETABS en «Load Case Definitions».</summary>
    public static string NombreDelCaso(int tipo, int subtipo = 0) => tipo switch
    {
        1 => "Linear Static",
        2 => "Nonlinear Static",
        3 => subtipo == 2 ? "Modal - Ritz" : "Modal - Eigen",
        4 => "Response Spectrum",
        5 => "Linear Time History",
        6 => "Nonlinear Time History",
        7 => "Linear Dynamic",
        8 => "Nonlinear Dynamic",
        9 => "Moving Load",
        10 => "Buckling",
        11 => "Steady State",
        12 => "Power Spectral Density",
        13 => "Linear Static Multistep",
        14 => "Hyperstatic",
        _ => "Other (" + tipo.ToString(Inv) + ")",
    };

    /// <summary>El tipo de una combinacion (eCType) como lo escribe ETABS en «Load Combination Definitions».</summary>
    public static string NombreDeLaCombinacion(int tipo) => tipo switch
    {
        0 => "Linear Add",
        1 => "Envelope",
        2 => "Absolute Add",
        3 => "SRSS",
        4 => "Range Add",
        _ => string.Empty,
    };
}
