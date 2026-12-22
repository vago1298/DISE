using System.Text.RegularExpressions;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  EL CATALOGO: LOS CAPITULOS DE LA MEMORIA Y LAS HOJAS DE CALCULO DE LA EMPRESA
//
//  El orden y los nombres de los capitulos salen de la memoria modelo de la empresa
//  (Casa Thania Ramos): 1. Consideraciones de proyecto, 2. Analisis de la estructura,
//  3. Sistema de piso, 4. Diseño de elementos estructurales, 5. Cimentacion,
//  6. Especificaciones.
//
//  Cada hoja de calculo sabe en que capitulo va. Al agregarla, la seccion se mete al final de
//  su capitulo (y si el capitulo no esta, se crea en su lugar), y el numero 4.2, 4.3... se
//  recalcula solo.
// ============================================================================

public sealed record CapituloCatalogo(string Clave, int Orden, string Titulo);

/// <summary>
/// Una hoja de calculo de la empresa. «Clave» es tambien la de su lugar en la memoria modelo
/// (la seccion 3.1 de la losa maciza tiene Plantilla = "losa-maciza"): al agregar la hoja se
/// llena ese lugar. «Adicionales» llena otros lugares con otras hojas del mismo libro (el libro
/// de acero llena 4.4 Viga de acero y 4.5 Placa base).
/// </summary>
public sealed record HojaCatalogo(
    string Clave,
    string Archivo,
    string Capitulo,
    string Titulo,
    string Descripcion,
    IReadOnlyList<string>? HojasPorOmision,
    string Texto,
    IReadOnlyList<(string Lugar, string Hoja)>? Adicionales = null);

public static class CatalogoMemoria
{
    public const string PrefijoCapitulo = "cap:";

    /// <summary>La seccion del analisis por viento: su fuente es el reporte .xlsx de MDOC Viento.</summary>
    public const string ClaveViento = "viento";

    /// <summary>El lugar 4.5 Diseño de placa base, que llena el libro de acero con su hoja PLACA BASE.</summary>
    public const string PlacaBase = "placa-base";

    public static readonly IReadOnlyList<CapituloCatalogo> Capitulos = new[]
    {
        new CapituloCatalogo("consideraciones", 1, "CONSIDERACIONES DE PROYECTO"),
        new CapituloCatalogo("analisis", 2, "ANÁLISIS DE LA ESTRUCTURA"),
        new CapituloCatalogo("piso", 3, "SISTEMA DE PISO"),
        new CapituloCatalogo("elementos", 4, "DISEÑO DE ELEMENTOS ESTRUCTURALES"),
        new CapituloCatalogo("cimentacion", 5, "CIMENTACIÓN"),
        new CapituloCatalogo("especificaciones", 6, "ESPECIFICACIONES"),
    };

    public static readonly IReadOnlyList<HojaCatalogo> Hojas = new[]
    {
        new HojaCatalogo("cargas", "2. ANALISIS DE CARGAS.xlsm", "consideraciones", "ANÁLISIS DE CARGAS",
            "Cargas muertas, vivas y materiales por nivel", null,
            "Las cargas se obtuvieron a partir del proyecto arquitectónico y de los materiales especificados, de acuerdo con el reglamento vigente."),
        new HojaCatalogo(ClaveViento, string.Empty, "analisis", "ANÁLISIS POR VIENTO",
            "Reporte de MDOC Viento (CFE C.1.4, 2020)", null,
            "Las presiones de diseño por viento se obtuvieron con el Manual de Diseño de Obras Civiles de CFE, C.1.4 Diseño por Viento (2020)."),
        // Como en la memoria modelo: el libro llena 2.3.1, 2.3.2 y 2.3.4 a 2.3.7, cada hoja en
        // su subseccion (la de desplazamientos, partida en servicio y colapso). 2.3.3 es del
        // libro MODOS DE VIBRACION.
        new HojaCatalogo("regularidad", "1. ANALISIS SISMICO DINAMICO.xlsm", "analisis", "ANÁLISIS SÍSMICO DINÁMICO (MDOC CFE 2015)",
            "Espectro, irregularidades, cortante basal, torsión y desplazamientos (MDOC 2015, 3.3); llena 2.3.1 a 2.3.7; espectros a ETABS o SAP2000",
            new[] { "IRREGULARIDADES" },
            "El análisis sísmico se realizó con el Manual de Diseño de Obras Civiles de CFE, Diseño por Sismo (2015).",
            new[]
            {
                // Sale el espectro que se eligio en CORTANTE BASAL X (celda M8: ER o EPR).
                ("espectro", "ESPECTRO (ER) MOC 2015||'CORTANTE BASAL X'!M8=ER"),
                ("espectro", "ESPECTRO (EPR) MOC 2015 ||'CORTANTE BASAL X'!M8=EPR"),
                // 2.3.3 MODOS DE VIBRAR: solo la tabla del libro MODOS DE VIBRACION.
                ("cortante-basal", "CORTANTE BASAL X"),
                ("cortante-basal", "CORTANTE BASAL Y"),
                ("torsion", "MOMENTOS TORSIONANTES DINAMICO"),
                ("desplazamientos-els", "DESPLAZAMIENTOS HORIZONTALES|A1:O35"),
                ("desplazamientos-colapso", "DESPLAZAMIENTOS HORIZONTALES|A36:O97"),
            }),
        new HojaCatalogo("modos", "MODOS DE VIBRACION.xlsm", "analisis", "MODOS DE VIBRAR DE LA ESTRUCTURA",
            "Periodos, participación de masa y modos de ETABS", null,
            "Se revisaron los modos de vibrar de la estructura y la participación de masa modal acumulada en cada dirección."),
        new HojaCatalogo("losa-maciza", "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", "piso", "DISEÑO DE LOSA MACIZA DE CONCRETO",
            "Tableros de entrepiso y azotea (NTC-Concreto 2023)", null,
            "Las losas macizas se diseñaron por el método de coeficientes de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto."),
        new HojaCatalogo("escalera", "LOSA DE ESCALERA NTC2023.xlsx", "piso", "DISEÑO DE LOSA DE ESCALERA",
            "Escalera de rampa y escalera dentada", null,
            "La losa de escalera se diseñó como losa en una dirección apoyada en sus extremos."),
        new HojaCatalogo("muros", "Rev. Muros.Mampo.xlsm", "elementos", "DISEÑO DE MUROS DE CARGA",
            "Revisión de muros de mampostería (NTC-Mampostería)", new[] { "RESUMEN" },
            "Los muros de carga se revisaron ante cargas verticales y laterales conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Mampostería."),
        new HojaCatalogo("trabes", "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm", "elementos", "DISEÑO DE TRABES DE CONCRETO",
            "Flexión y cortante de trabes (NTC-Concreto 2023)", null,
            "Las trabes se diseñaron por flexión y cortante con los elementos mecánicos obtenidos del análisis."),
        new HojaCatalogo("cadenas", "6. Cadenas y Castillos.xlsm", "elementos", "DISEÑO DE CADENAS Y CASTILLOS",
            "Castillos, dalas y cadenas (NTC-Mampostería 2023); sus secciones pasan solas a «Secciones Concreto»", null, string.Empty),
        new HojaCatalogo("acero", "Conexiones de Acero.xlsm", "elementos", "DISEÑO DE VIGA DE ACERO",
            "Vigas, conexiones, contravientos y placa base (NTC-Acero 2023)", new[] { "REVISION DE VIGAS", "RESUMEN" },
            "Los elementos y las conexiones de acero se diseñaron conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Acero.",
            new[] { (PlacaBase, "PLACA BASE") }),
        new HojaCatalogo("losa-cimentacion", "LOSA DE CIMENTACION NTC2023.xlsm", "cimentacion", "DISEÑO DE LOSA DE CIMENTACIÓN",
            "Presiones, volteo y armado de la losa de cimentación", null,
            "La losa de cimentación se revisó por presiones de contacto, volteo y resistencia de la losa."),
        new HojaCatalogo("zapata-corrida", "ZAPATA_CORRIDA_NTC2023.xlsm", "cimentacion", "DISEÑO DE ZAPATA CORRIDA",
            "Zapata central y de lindero", null,
            "Las zapatas corridas se diseñaron con las descargas de los muros y la capacidad de carga del terreno."),
    };

    public static HojaCatalogo? Buscar(string? clave) => Hojas.FirstOrDefault(h => h.Clave == clave);

    public static CapituloCatalogo? CapituloDe(string? clave) => Capitulos.FirstOrDefault(c => c.Clave == clave);

    /// <summary>
    /// Las hojas auxiliares de los libros (las que lee ETABS, las tablas de la norma, los datos
    /// escondidos de las macros) no van en la memoria salvo que se pidan.
    /// </summary>
    private static readonly Regex Auxiliar = new(@"^(ETABS|TABLAS.*|_.*|AUX|ACEROS|IMCA\d*|PORTADA|DATOS)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool EsAuxiliar(string hoja) => Auxiliar.IsMatch(hoja.Trim());

    /// <summary>
    /// Las hojas que se proponen al agregar un libro: las del catalogo; si no dice, las
    /// visibles que no son auxiliares; y si todas estan ocultas (las macros las muestran al
    /// abrir), las no auxiliares aunque esten ocultas.
    /// </summary>
    public static List<string> HojasPropuestas(HojaCatalogo? entrada, IReadOnlyList<(string Nombre, bool Oculta)> hojas)
    {
        if (entrada?.HojasPorOmision is { Count: > 0 } pedidas)
        {
            var existentes = pedidas.Where(p => hojas.Any(h => string.Equals(h.Nombre.Trim(), p, StringComparison.OrdinalIgnoreCase)))
                .Select(p => hojas.First(h => string.Equals(h.Nombre.Trim(), p, StringComparison.OrdinalIgnoreCase)).Nombre)
                .ToList();

            if (existentes.Count > 0)
            {
                return existentes;
            }
        }

        var visibles = hojas.Where(h => !h.Oculta && !EsAuxiliar(h.Nombre)).Select(h => h.Nombre).ToList();

        return visibles.Count > 0
            ? visibles
            : hojas.Where(h => !EsAuxiliar(h.Nombre)).Select(h => h.Nombre).ToList();
    }
}
