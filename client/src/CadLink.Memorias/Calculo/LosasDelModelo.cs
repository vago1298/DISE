using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS LOSAS LEIDAS DE ETABS O DE SAP2000, EN LA PARTE DE CADLINK DEL LIBRO (RONDA 27)
//
//  Lo que lee «Leer de ETABS» / «Leer de SAP2000» de la vista de la losa en dos direcciones y de la losa nervada
//  (Macros/CadLinkLosas.bas con CreateObject("CadLink.Losas"), Macros/LosasVba.cs), tal cual lo contesta la API, en m y
//  kgf/m² (la macro pone el programa en kgf-m mientras lee):
//    - los pisos (Story.GetStories_2; en SAP2000 no hay: el piso es la elevación);
//    - las áreas de losa (AreaObj.GetNameList, GetPoints, GetProperty y GetLabelFromName), con sus vértices;
//    - las propiedades de área (PropArea.GetSlab con su tipo: losa, nervada, reticular...; GetSlabRibbed y GetSlabWaffle
//      con las medidas de las nervaduras; GetWall para saber que es muro; en SAP2000 GetShell_1) y el f'c de su material;
//    - las líneas de apoyo: las trabes (barras horizontales, FrameObj.GetPoints) y la cara de arriba de los muros;
//    - los patrones de carga con su tipo y su multiplicador de peso propio (LoadPatterns.GetNameList, GetLoadType y
//      GetSelfWTMultiplier);
//    - las cargas uniformes de cada losa por patrón (AreaObj.GetLoadUniform), hacia abajo, kgf/m²;
//    - en ETABS, los «Shell Uniform Load Sets» (la tabla de ETABS: conjunto → patrón → valor) y a qué conjunto quedó
//      cada losa (AreaObj.GetLoadUniformLoadSet o la tabla «Area Load Assignments - Uniform Load Sets»).
//  Qué es CM y qué es CV, los bordes y el diseño los decide CadLink después (LosasEnLaVista), con lo que el usuario
//  ajusta en la vista: lo leído no se cambia.
//
//  DONDE: en la copia de trabajo, en una parte propia de CadLink (customXml, urn:cadlink:losas-modelo:1), como los
//  desplazamientos leídos; Excel la conserva y no la muestra. Nunca en una hoja ni en la plantilla.
//
//      <losasDeCadLink xmlns="urn:cadlink:losas-modelo:1" programa="ETABS" version="22.1.0" leido="…" hoja="…" areas="25">
//        base64 del JSON de LosasDelModelo
//      </losasDeCadLink>
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un piso del modelo: nombre y elevación, m.</summary>
public sealed record PisoLeido(string Nombre, double Elevacion);

/// <summary>Un área de losa del modelo con sus vértices (m), su propiedad, su etiqueta y su piso.</summary>
public sealed record AreaLeida(string Nombre, string Etiqueta, string Piso, string Propiedad, double[] Xs, double[] Ys, double[] Zs);

/// <summary>
/// Una propiedad de área. Tipo: «losa», «nervada», «reticular», «losacero», «muro» u «otra» (eSlabType de ETABS: 0 losa,
/// 1 ábaco, 2 rigidizador, 3 nervada, 4 reticular, 5 losa de cimentación, 6 zapata). Medidas en m; f'c en kg/cm² (0 si no).
/// </summary>
public sealed record PropiedadLeida(string Nombre, string Tipo, double Espesor, string Material = "", double Fc = 0,
    double Peralte = 0, double Firme = 0, double NervaduraArriba = 0, double NervaduraAbajo = 0, double Separacion1 = 0, double Separacion2 = 0, string Notas = "");

/// <summary>
/// Ronda 28: un resultado de AreaForceShell de una losa con la combinación de CadLink: el punto (m, en planta) y los momentos por unidad
/// de ancho en los ejes globales (kgf·m/m; Mxx arma en X, Myy en Y; positivo = tensión abajo), ya girados desde los ejes locales del área.
/// </summary>
public sealed record MomentoLeido(string Area, double X, double Y, double Mxx, double Myy, double Mxy);

/// <summary>Un patrón de carga: su nombre, el tipo de la API (eLoadPatternType: 1 muerta, 2 sobremuerta, 3 viva, 4 viva reducible...) y su multiplicador de peso propio.</summary>
public sealed record PatronLeido(string Nombre, int Tipo, double PesoPropio);

/// <summary>Una carga uniforme de un área en un patrón, kgf/m² hacia abajo.</summary>
public sealed record CargaLeida(string Area, string Patron, double Valor);

/// <summary>Un renglón de «Shell Uniform Load Sets»: conjunto, patrón y valor (kgf/m²).</summary>
public sealed record ConjuntoLeido(string Conjunto, string Patron, double Valor);

/// <summary>Una línea de apoyo en planta (m) en un piso: una trabe o la cara superior de un muro.</summary>
public sealed record ApoyoLeido(string Piso, double X1, double Y1, double X2, double Y2, double Z);

/// <summary>Lo leído de las losas de un modelo (ver el encabezado del archivo).</summary>
public sealed class LosasDelModelo
{
    public const string Urn = "urn:cadlink:losas-modelo:1";

    private static readonly JsonSerializerOptions Opciones = new() { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public string Programa { get; init; } = "ETABS";

    public string Version { get; init; } = string.Empty;

    public string Archivo { get; init; } = string.Empty;

    public string Leido { get; init; } = string.Empty;

    /// <summary>La hoja de la vista donde se leyó («LOSA EN DOS DIRECCIONES» o «RESUMEN»).</summary>
    public string Hoja { get; init; } = string.Empty;

    /// <summary>Lo que no se pudo leer (para la vista).</summary>
    public List<string> Avisos { get; init; } = new();

    public List<PisoLeido> Pisos { get; init; } = new();

    public List<AreaLeida> Areas { get; init; } = new();

    public List<PropiedadLeida> Propiedades { get; init; } = new();

    public List<PatronLeido> Patrones { get; init; } = new();

    public List<CargaLeida> Cargas { get; init; } = new();

    public List<ConjuntoLeido> Conjuntos { get; init; } = new();

    /// <summary>A qué conjunto de cargas quedó cada área (ETABS).</summary>
    public Dictionary<string, string> Asignados { get; init; } = new(StringComparer.Ordinal);

    public List<ApoyoLeido> Apoyos { get; init; } = new();

    /// <summary>Ronda 28: los momentos de las losas con la combinación de CadLink (AreaForceShell), o vacío si no se leyeron.</summary>
    public List<MomentoLeido> Momentos { get; init; } = new();

    /// <summary>Ronda 28: la combinación con que se leyeron («CADLINK_LOSAS = 1.3 (Dead + SCM) + 1.5 (CV)»), o vacío.</summary>
    public string Combinacion { get; init; } = string.Empty;

    /// <summary>
    /// Ronda 28: qué pasó con los momentos del modelo: «leidos», «sin-analisis» (el modelo no está analizado y no se pidió correr el
    /// análisis), «sin-patrones», «apagado» o el texto de la falla; vacío = lectura de antes de la ronda 28.
    /// </summary>
    public string EstadoDeMomentos { get; init; } = string.Empty;

    /// <summary>«ETABS 22.1.0».</summary>
    [JsonIgnore]
    public string ProgramaYVersion => Version.Length > 0 ? Programa + " " + Version : Programa;

    /// <summary>El archivo sin la carpeta.</summary>
    [JsonIgnore]
    public string ArchivoCorto => Archivo.Length == 0 ? string.Empty : Path.GetFileName(Archivo.Replace('\\', '/'));

    /// <summary>Lo que cambia la vista (para la firma de la pagina).</summary>
    [JsonIgnore]
    public string Huella => Programa + "|" + Leido + "|" + Areas.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Cargas.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                           + "|" + Momentos.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + EstadoDeMomentos;

    public PropiedadLeida? Propiedad(string nombre) => Propiedades.FirstOrDefault(p => string.Equals(p.Nombre, nombre, StringComparison.Ordinal));

    public string Json() => JsonSerializer.Serialize(this, Opciones);

    public static LosasDelModelo? DeJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<LosasDelModelo>(json, Opciones);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string Xml()
    {
        var sb = new StringBuilder(256);
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<losasDeCadLink xmlns=\"").Append(Urn).Append('"');
        Atributo(sb, "programa", Programa);
        Atributo(sb, "version", Version);
        Atributo(sb, "leido", Leido);
        Atributo(sb, "hoja", Hoja);
        Atributo(sb, "areas", Areas.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        sb.Append('>').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(Json()))).Append("</losasDeCadLink>");
        return sb.ToString();
    }

    public static LosasDelModelo? DeXml(XmlDocument doc)
    {
        if (doc.DocumentElement is not { NamespaceURI: Urn } r)
        {
            return null;
        }

        try
        {
            return DeJson(Encoding.UTF8.GetString(Convert.FromBase64String(r.InnerText.Trim())));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static void Atributo(StringBuilder sb, string nombre, string valor) =>
        sb.Append(' ').Append(nombre).Append("=\"").Append(System.Security.SecurityElement.Escape(new string(valor.Where(ch => ch >= 0x20).ToArray()))).Append('"');
}

public sealed partial class LibroCalculo
{
    // Su itemID: uno fijo, distinto de los de las otras partes de CadLink.
    private const string IdDeLaParteDeLosas = "{3C8F2B74-6A1D-4E59-9B07-CAD1105A5A27}";

    private LosasDelModelo? _losas;

    /// <summary>Las losas leidas de ETABS o de SAP2000 (ronda 27), o null si no se han leido.</summary>
    public LosasDelModelo? LosasLeidas() => _losas;

    /// <summary>Pone (o con null, quita) las losas leidas. Cambia la version del calculo y queda por guardar.</summary>
    public void PonerLosas(LosasDelModelo? l)
    {
        _losas = l;
        _version++;
        _cambiosSinGuardar = true;
    }

    private void LeerLosas(ZipArchive zip)
    {
        foreach (var e in zip.Entries)
        {
            if (EsParteDeDatos(e.FullName) && LeerParte(e) is { DocumentElement.NamespaceURI: LosasDelModelo.Urn } doc && LosasDelModelo.DeXml(doc) is { } l)
            {
                _losas = l;
                return;
            }
        }
    }

    /// <summary>Al guardar: la parte con las losas (se agrega, se cambia o, sin nada leido, se quita).</summary>
    internal static void PonerLosas(EscritorLibro.PartesNuevas partes, LibroCalculo libro) =>
        PonerParte(partes, LosasDelModelo.Urn, IdDeLaParteDeLosas, libro._losas?.Xml());
}
