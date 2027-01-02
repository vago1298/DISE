using System.Text.Json;
using System.Text.Json.Serialization;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LO QUE EL USUARIO CAMBIA EN LA VISTA DE LAS LOSAS LEIDAS DE ETABS O SAP2000 (RONDA 27)
//
//  «obviamente deja la posibilidad de modificar parámetros por si algo necesita cambiar». Un dato de CadLink de la hoja
//  (renglón 0, columna 16: «losas.ajustes», LibroCalculo.Datos.cs) con un JSON; la página lo manda entero cada vez que
//  algo cambia y CadLink vuelve a diseñar todo (LosasEnLaVista). Lo leído del modelo no se toca.
//
//      {
//        "g":   { los parámetros de todos los tableros: fc, fy, rec, var (varillas), b (ancho de apoyos), mono, afm, gamma,
//                 grupo ("A" o "B"), h (espesor para todos, o null), y los de la nervada: c1, c2, vigas, bwEje, bwAdy, e, wcas,
//                 relleno, malla, vix, viy, vsx, vsy (varillas) y n (varillas por nervadura) },
//        "sel": { "modo": "todos" | "piso" | "lista", "piso": "...", "ids": ["T-1", ...] },
//        "agrupar": true,
//        "partir": true,                     partir las áreas grandes por las trabes y los muros que las cruzan
//        "modelo": true,                     ronda 28: comparar con los momentos de ETABS / SAP2000 (combinación CADLINK_LOSAS) y diseñar con el mayor
//        "correr": false,                    ronda 28: si el modelo no está analizado, correr el análisis al leer (cambia el modelo: lo bloquea)
//        "map": { "patron:NOMBRE": "CM" | "CVMAX" | "CVMED" | "CVINST" | "PP" | "NO",
//                 "set:NOMBRE": "" (por sus patrones) | "sistema:ENTREPISO" (el análisis de cargas de la memoria) },
//        "t":   { "T-3": { los mismos de "g" que se cambien en ese tablero, y cm, cv, cvm (cargas, kg/m²),
//                          "bordes": { "Sur": "c" | "d", ... } } }
//      }
//
//  Lo que no viene (o no se entiende) vale lo de siempre: un JSON vacío o dañado es «sin ajustes».
// ============================================================================

/// <summary>Los parámetros de los tableros (los del lote o los de uno); null = el del lote (o el de siempre).</summary>
public sealed class ParametrosDeLaVista
{
    [JsonPropertyName("fc")] public double? Fc { get; set; }

    [JsonPropertyName("fy")] public double? Fy { get; set; }

    [JsonPropertyName("rec")] public double? Recubrimiento { get; set; }

    [JsonPropertyName("var")] public List<double>? Varillas { get; set; }

    [JsonPropertyName("b")] public double? AnchoDeApoyos { get; set; }

    [JsonPropertyName("mono")] public bool? Monolitico { get; set; }

    [JsonPropertyName("afm")] public double? AlfaFm { get; set; }

    [JsonPropertyName("gamma")] public double? PesoDelConcreto { get; set; }

    [JsonPropertyName("grupo")] public string? Grupo { get; set; }

    [JsonPropertyName("h")] public double? Espesor { get; set; }

    // Los de la losa nervada.
    [JsonPropertyName("c1")] public double? C1 { get; set; }

    [JsonPropertyName("c2")] public double? C2 { get; set; }

    [JsonPropertyName("vigas")] public bool? VigasDeBorde { get; set; }

    [JsonPropertyName("bwEje")] public double? AnchoNervaduraEje { get; set; }

    [JsonPropertyName("bwAdy")] public double? AnchoNervaduraAdyacente { get; set; }

    [JsonPropertyName("e")] public double? ZonaMaciza { get; set; }

    [JsonPropertyName("wcas")] public double? PesoCaseton { get; set; }

    [JsonPropertyName("relleno")] public bool? RellenoEstructural { get; set; }

    [JsonPropertyName("malla")] public double? MallaDelFirme { get; set; }

    [JsonPropertyName("vix")] public double? VarillaInferiorX { get; set; }

    [JsonPropertyName("viy")] public double? VarillaInferiorY { get; set; }

    [JsonPropertyName("vsx")] public double? VarillaSuperiorX { get; set; }

    [JsonPropertyName("vsy")] public double? VarillaSuperiorY { get; set; }

    /// <summary>Varillas por nervadura en las secciones de franja de columna y central (todas iguales); null: las necesarias.</summary>
    [JsonPropertyName("n")] public int? VarillasPorNervadura { get; set; }

    // Los de un tablero.
    [JsonPropertyName("cm")] public double? CargaMuerta { get; set; }

    [JsonPropertyName("cv")] public double? CargaViva { get; set; }

    [JsonPropertyName("cvm")] public double? CargaVivaMedia { get; set; }

    [JsonPropertyName("bordes")] public Dictionary<string, string>? Bordes { get; set; }

    /// <summary>Lo de este sobre lo del lote.</summary>
    public ParametrosDeLaVista Sobre(ParametrosDeLaVista? lote)
    {
        if (lote is null)
        {
            return this;
        }

        return new ParametrosDeLaVista
        {
            Fc = Fc ?? lote.Fc, Fy = Fy ?? lote.Fy, Recubrimiento = Recubrimiento ?? lote.Recubrimiento, Varillas = Varillas ?? lote.Varillas,
            AnchoDeApoyos = AnchoDeApoyos ?? lote.AnchoDeApoyos, Monolitico = Monolitico ?? lote.Monolitico, AlfaFm = AlfaFm ?? lote.AlfaFm,
            PesoDelConcreto = PesoDelConcreto ?? lote.PesoDelConcreto, Grupo = Grupo ?? lote.Grupo, Espesor = Espesor ?? lote.Espesor,
            C1 = C1 ?? lote.C1, C2 = C2 ?? lote.C2, VigasDeBorde = VigasDeBorde ?? lote.VigasDeBorde, AnchoNervaduraEje = AnchoNervaduraEje ?? lote.AnchoNervaduraEje,
            AnchoNervaduraAdyacente = AnchoNervaduraAdyacente ?? lote.AnchoNervaduraAdyacente, ZonaMaciza = ZonaMaciza ?? lote.ZonaMaciza,
            PesoCaseton = PesoCaseton ?? lote.PesoCaseton, RellenoEstructural = RellenoEstructural ?? lote.RellenoEstructural, MallaDelFirme = MallaDelFirme ?? lote.MallaDelFirme,
            VarillaInferiorX = VarillaInferiorX ?? lote.VarillaInferiorX, VarillaInferiorY = VarillaInferiorY ?? lote.VarillaInferiorY,
            VarillaSuperiorX = VarillaSuperiorX ?? lote.VarillaSuperiorX, VarillaSuperiorY = VarillaSuperiorY ?? lote.VarillaSuperiorY,
            VarillasPorNervadura = VarillasPorNervadura ?? lote.VarillasPorNervadura,
            CargaMuerta = CargaMuerta, CargaViva = CargaViva, CargaVivaMedia = CargaVivaMedia, Bordes = Bordes,
        };
    }
}

/// <summary>Qué tableros se diseñan.</summary>
public sealed class SeleccionDeLosas
{
    /// <summary>«todos», «piso» o «lista».</summary>
    [JsonPropertyName("modo")] public string Modo { get; set; } = "todos";

    [JsonPropertyName("piso")] public string? Piso { get; set; }

    [JsonPropertyName("ids")] public List<string>? Ids { get; set; }
}

/// <summary>Lo que el usuario cambió en la vista (ver el encabezado del archivo).</summary>
public sealed class AjustesDeLosas
{
    /// <summary>El dato de CadLink de la hoja con el JSON (renglón 0, columna 16).</summary>
    public const string Dato = "losas.ajustes";

    public const int Columna = 16;

    /// <summary>Lo más largo que se guarda (un modelo de cientos de tableros con sus cambios cabe de sobra).</summary>
    public const int Maximo = 400_000;

    private static readonly JsonSerializerOptions Opciones = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        AllowTrailingCommas = true,
    };

    [JsonPropertyName("g")] public ParametrosDeLaVista Lote { get; set; } = new();

    [JsonPropertyName("sel")] public SeleccionDeLosas Seleccion { get; set; } = new();

    [JsonPropertyName("agrupar")] public bool Agrupar { get; set; } = true;

    [JsonPropertyName("partir")] public bool Partir { get; set; } = true;

    /// <summary>Ronda 28: comparar con los momentos del modelo (y diseñar con el mayor). Apagado, solo los coeficientes.</summary>
    [JsonPropertyName("modelo")] public bool MomentosDelModelo { get; set; } = true;

    /// <summary>Ronda 28: «Correr el análisis en ETABS» si el modelo no tiene resultados (por omisión no: el análisis bloquea el modelo).</summary>
    [JsonPropertyName("correr")] public bool CorrerAnalisis { get; set; }

    [JsonPropertyName("map")] public Dictionary<string, string> Mapeo { get; set; } = new(StringComparer.Ordinal);

    [JsonPropertyName("t")] public Dictionary<string, ParametrosDeLaVista> Tableros { get; set; } = new(StringComparer.Ordinal);

    public static AjustesDeLosas Leer(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new AjustesDeLosas();
        }

        try
        {
            var a = JsonSerializer.Deserialize<AjustesDeLosas>(json, Opciones) ?? new AjustesDeLosas();
            a.Lote ??= new ParametrosDeLaVista();
            a.Seleccion ??= new SeleccionDeLosas();
            a.Mapeo = new Dictionary<string, string>(a.Mapeo ?? new Dictionary<string, string>(), StringComparer.Ordinal);
            a.Tableros = new Dictionary<string, ParametrosDeLaVista>(a.Tableros ?? new Dictionary<string, ParametrosDeLaVista>(), StringComparer.Ordinal);
            return a;
        }
        catch (JsonException)
        {
            return new AjustesDeLosas();
        }
    }

    public string Json() => JsonSerializer.Serialize(this, Opciones);

    /// <summary>¿Es un JSON de ajustes? (para guardar solo eso en el dato).</summary>
    public static bool EsValido(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        try
        {
            using var d = JsonDocument.Parse(json);
            return d.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
