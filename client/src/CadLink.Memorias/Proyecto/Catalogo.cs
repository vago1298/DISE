using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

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

/// <summary>Un area de impresion vieja de una hoja de la empresa y la de ahora («A1:I42,A43:I80»), con sus renglones de titulo.</summary>
public sealed record AreaAnterior(string Archivo, string Hoja, string Vieja, string Nueva, (int Desde, int Hasta)? FilasDeTitulo = null);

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
    IReadOnlyList<(string Lugar, string Hoja)>? Adicionales = null,
    IReadOnlyList<TramoDeHojas>? Tramos = null);

/// <summary>
/// Un tramo de las hojas de un libro, en su orden: desde la hoja «Desde» (null: desde la primera) hasta antes del tramo que
/// sigue. El libro de sismo trae dos analisis en el mismo archivo: el del MDOC CFE 2015 y, desde ESPECTRO NTC 2023, el de las
/// NTC 2023 (ronda 18: «separa el analisis sismico del MOC 2015 con el de la NTC 2023 ... las de la NTC empiezan desde
/// ESPECTRO 2023»). En la pestaña «Hojas de cálculo» cada tramo es su propio elemento, y en la lista de hojas de la pagina
/// cada uno lleva su titulo. Es la misma plantilla: el libro no cambia, ni la memoria.
/// </summary>
public sealed record TramoDeHojas(string Titulo, string? Desde);

public static class CatalogoMemoria
{
    public const string PrefijoCapitulo = "cap:";

    /// <summary>La seccion del analisis por viento: su fuente es el reporte .xlsx de MDOC Viento.</summary>
    public const string ClaveViento = "viento";

    /// <summary>El lugar 4.5 Diseño de placa base, que llena el libro de acero con su hoja PLACA BASE.</summary>
    public const string PlacaBase = "placa-base";

    /// <summary>
    /// Las hojas que CadLink no muestra en su lista de hojas de cada libro (el panel «Hojas de cálculo», el selector «Hoja» y la lista de
    /// la pagina), por la clave de su libro; en Excel siguen como siempre y sus calculos corren igual (ronda 26: «oculta la pestaña de DATOS
    /// y MASA PARTICIPATIVA solo en CadLink, en Excel déjala normal»). Lo que hacian los botones de DATOS («GENERAR TXT ESPECTROS» y
    /// «MANDAR ESPECTROS A ETABS Y SAP2000») lo hacen los botones «TXT de espectros» y «Espectros a» de la barra de arriba del libro,
    /// que se ven en todas sus hojas (tambien en ESPECTRO (ER), junto al boton ER / EPR). La memoria no cambia: esas hojas no van en ella.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> SoloEnExcel = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["regularidad"] = new[] { "DATOS", "MASA PARTICIPATIVA" },
    };

    private const string TextoDeCargas =
        "Las cargas se obtuvieron a partir del proyecto arquitectónico y de los materiales especificados, de acuerdo con el reglamento vigente.";

    /// <summary>
    /// Ronda 27: el libro de cargas de antes, «2. ANALISIS DE CARGAS.xlsm» (con sus macros de los Load Sets de ETABS). Ya no se ofrece al
    /// agregar a la memoria (el de su lugar es el de las NTC 2023), pero sigue en Plantillas/Hojas, se abre desde el apartado «Análisis»
    /// de la pestaña «Hojas de cálculo» y las memorias que lo traen salen igual que antes, con sus hojas de siempre (HojasPropuestas).
    /// Las hojas de siempre (ETABS es auxiliar): BASE DE MATERIALES, las tablas de la NTC-CyA y los tuyos, es de consulta y no va en la memoria.
    /// </summary>
    public static readonly HojaCatalogo CargasAnterior = new("cargas", "2. ANALISIS DE CARGAS.xlsm", "consideraciones", "ANÁLISIS DE CARGAS",
        "Cargas muertas, vivas y materiales por nivel (libro anterior, con los Load Sets de ETABS)", new[] { "CARGAS", "ANALISIS", "MATERIALES", "CARGAS VIVAS" },
        TextoDeCargas);

    /// <summary>Los libros que ya no son los de su lugar pero siguen en Plantillas/Hojas (no entran como libros nuevos).</summary>
    public static readonly IReadOnlyList<HojaCatalogo> Anteriores = new[] { CargasAnterior };

    /// <summary>
    /// Ronda 27: los libros del catálogo que ya no salen en el panel de hojas (Apartados), pero siguen aquí para que las memorias que ya
    /// los traen los abran, los calculen y los impriman como siempre. «compara esas 2 formas de calcular una losa en dos direcciones y
    /// quédate con la más completa»: queda LOSA EN DOS DIRECCIONES - NTC 2023 (docs/losas-desde-etabs.md).
    /// </summary>
    public static readonly IReadOnlySet<string> FueraDelPanel = new HashSet<string>(StringComparer.Ordinal) { "losa-maciza" };

    /// <summary>¿CadLink no muestra esa hoja del libro de la entrada en sus listas de hojas (SoloEnExcel)?</summary>
    public static bool OcultaEnCadLink(HojaCatalogo? entrada, string hoja) =>
        entrada is not null && SoloEnExcel.TryGetValue(entrada.Clave, out var l)
        && l.Any(x => string.Equals(x.Trim(), (hoja ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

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
        // Ronda 27: el libro de cargas hecho desde cero (tools/hojas_ntc/analisis_cargas.py). En la memoria CadLink pinta cada sistema
        // con el corte de sus capas y su tabla, y el resumen (ArmadorMemoria.Cargas.cs); DATOS y MATERIALES son de consulta. El de antes
        // sigue en CargasAnterior.
        new HojaCatalogo("cargas", CargasNtc2023.Archivo, "consideraciones", "ANÁLISIS DE CARGAS",
            "Sistemas de piso, muros, tinacos y equipos: capas, carga muerta, carga viva y resumen (NTC-CyA 2023)",
            new[] { CargasNtc2023.HojaLosas, CargasNtc2023.HojaMuros, CargasNtc2023.HojaEquipos, CargasNtc2023.HojaResumen },
            TextoDeCargas),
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
                // La tabla hasta 5 s y, aparte, solo la primera grafica (sin la captura de PRODISIS).
                ("espectro", "ESPECTRO (ER) MOC 2015||'CORTANTE BASAL X'!M8=ER"),
                ("espectro", "ESPECTRO (ER) MOC 2015|#Gráfico 2|'CORTANTE BASAL X'!M8=ER"),
                ("espectro", "ESPECTRO (EPR) MOC 2015 ||'CORTANTE BASAL X'!M8=EPR"),
                ("espectro", "ESPECTRO (EPR) MOC 2015 |#Gráfico 1|'CORTANTE BASAL X'!M8=EPR"),
                // 2.3.3 MODOS DE VIBRAR: solo la tabla del libro MODOS DE VIBRACION.
                // Cortante: una pagina hasta donde acaba la grafica y lo demas en otra (las dos
                // areas de impresion de la hoja). Momentos torsionantes: toda la hoja.
                ("cortante-basal", "CORTANTE BASAL X"),
                ("cortante-basal", "CORTANTE BASAL Y"),
                ("torsion", "MOMENTOS TORSIONANTES DINAMICO"),
                // Solo las tablas de derivas (hasta «¿CUMPLE?»), como en la memoria modelo: sin la
                // tabla de distorsiones de la columna M a la O, que hacia la imagen el doble de
                // ancha y la letra de la mitad.
                ("desplazamientos-els", "DESPLAZAMIENTOS HORIZONTALES|B1:J35"),
                ("desplazamientos-colapso", "DESPLAZAMIENTOS HORIZONTALES|B36:K69"),
            },
            // Las hojas del MDOC CFE 2015 (de IRREGULARIDADES a DESPLAZAMIENTOS HORIZONTALES) y las de las NTC 2023 (de ESPECTRO
            // NTC 2023 a TIPOS DE ESTRUCTURA).
            new[] { new TramoDeHojas(TramoMoc2015, null), new TramoDeHojas(TramoNtc2023, HojaNtc2023) }),
        new HojaCatalogo("modos", "MODOS DE VIBRACION.xlsm", "analisis", "MODOS DE VIBRAR DE LA ESTRUCTURA",
            "Periodos, participación de masa y modos de ETABS", null,
            "Se revisaron los modos de vibrar de la estructura y la participación de masa modal acumulada en cada dirección."),
        new HojaCatalogo("losa-maciza", "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", "piso", "DISEÑO DE LOSA MACIZA DE CONCRETO",
            "Tableros de entrepiso y azotea (NTC-Concreto 2023)", null,
            "Las losas macizas se diseñaron por el método de coeficientes de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto."),
        new HojaCatalogo("escalera", "LOSA DE ESCALERA NTC2023.xlsx", "piso", "DISEÑO DE LOSA DE ESCALERA",
            "Escalera de rampa y escalera dentada", null,
            "La losa de escalera se diseñó como losa en una dirección apoyada en sus extremos."),
        // Los libros «... - NTC 2023.xlsx» (este y los que siguen a los de la empresa con que se
        // parecen) son los adaptados de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT;
        // ver AGRADECIMIENTOS.md) con las NTC 2023: los escribe tools/hojas_ntc y los revisa contra
        // el motor de CadLink.Diseno tools/prueba-hojas-ntc. Sus claves no tienen lugar en la memoria
        // modelo: cada uno va al final de su capitulo.
        new HojaCatalogo("losa-una-direccion", "LOSA EN UNA DIRECCION - NTC 2023.xlsx", "piso", "DISEÑO DE LOSA MACIZA EN UNA DIRECCIÓN",
            "Franjas continuas con alternancia de la carga viva (NTC-Concreto 2023)",
            new[] { "LOSA EN UNA DIRECCION", "SECCIONES", "FLECHAS" },
            "Las losas macizas que trabajan en una dirección se diseñaron como franjas de un metro de ancho, continuas sobre sus apoyos, con el análisis elástico y la alternancia de la carga viva de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto (o con sus coeficientes, donde se cumplen sus condiciones), revisando flexión, cortante, acero mínimo y por temperatura, separaciones y flechas."),
        new HojaCatalogo("losa-dos-direcciones", "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx", "piso", "DISEÑO DE LOSA MACIZA EN DOS DIRECCIONES",
            "Tableros perimetralmente apoyados por el método de coeficientes (NTC-Concreto 2023, tabla 3.4.2.1)",
            new[] { "LOSA EN DOS DIRECCIONES", "FLECHAS" },
            "Las losas macizas perimetralmente apoyadas se diseñaron tablero por tablero con los coeficientes de momento de la tabla 3.4.2.1 de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto 2023, con la carga equivalente de los muros que se apoyan en ellas y la distribución de los momentos entre tableros vecinos, revisando la flexión de cada lecho con su peralte, el acero mínimo y las separaciones, el refuerzo de las esquinas exteriores, el cortante, el recubrimiento y el espesor mínimo o la flecha."),
        // Un libro del usuario (lo subió a su repositorio de libros): no lo escribe tools/hojas_ntc
        // aunque su nombre termine en « - NTC 2023». Es la losa aligerada de las NTC (6.7.2.6, losa
        // plana con casetones) con sus nervaduras de 6.7.8, apoyada en columnas sin capitel. Sus
        // hojas, de los datos al resumen; TABLAS es de consulta.
        new HojaCatalogo("losa-nervada", "LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx", "piso", "DISEÑO DE LOSA NERVADA EN DOS DIRECCIONES",
            "Losa encasetonada (reticular) sin capitel, apoyada directamente en columnas (NTC-Concreto 2023, 6.7.2.6 y 6.7.8)",
            new[] { "DATOS", "GEOMETRIA", "FLEXION", "CORTANTE", "RESUMEN" },
            "La losa nervada (encasetonada) en dos direcciones, sin capitel y apoyada directamente en las columnas, se diseñó por el método directo con la distribución de los momentos entre franjas de columna y franjas centrales de la tabla 6.7.2.6.4.2 de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto 2023, revisando los requisitos geométricos de las nervaduras, del firme y de la zona maciza alrededor de las columnas, el espesor mínimo, la flexión de las nervaduras y de la zona maciza al paño de la columna, el refuerzo mínimo y por integridad, el cortante en dos direcciones al paño de la columna y en el borde de la zona maciza con el momento transmitido a la columna, el cortante en las nervaduras y la carga concentrada sobre el firme."),
        new HojaCatalogo("muros", "Rev. Muros.Mampo.xlsm", "elementos", "DISEÑO DE MUROS DE CARGA",
            "Revisión de muros de mampostería (NTC-Mampostería)", new[] { "RESUMEN" },
            "Los muros de carga se revisaron ante cargas verticales y laterales conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Mampostería."),
        new HojaCatalogo("muros-concreto", "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx", "elementos", "DISEÑO DE MUROS DE CONCRETO ARMADO",
            "Flexocompresión, cortante y elementos de borde (NTC-Concreto 2023)", new[] { "MURO", "COMBINACIONES", "DIAGRAMA" },
            "Los muros de concreto armado se revisaron en su sección crítica con las combinaciones de diseño: la flexocompresión por compatibilidad de deformaciones contra la superficie de interacción de diseño, el cortante en el plano con la amplificación que corresponde a su grado de ductilidad, la fricción en la junta de colado de la base, los límites del refuerzo distribuido y los elementos de borde, conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto 2023."),
        new HojaCatalogo("trabes", "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm", "elementos", "DISEÑO DE TRABES DE CONCRETO",
            "Flexión y cortante de trabes (NTC-Concreto 2023)", null,
            "Las trabes se diseñaron por flexión y cortante con los elementos mecánicos obtenidos del análisis."),
        new HojaCatalogo("trabes-ductiles", "TRABES DUCTILES - NTC 2023.xlsx", "elementos", "DISEÑO DE TRABES DE DUCTILIDAD MEDIA Y ALTA",
            "Trabes de marcos con Q = 3 y 4: geometría, refuerzo, Mpr y cortante por capacidad (NTC-Concreto 2023, capítulos 7 y 8)",
            new[] { "TRABE DÚCTIL" },
            "Las trabes de los marcos de ductilidad media (Q = 3) y alta (Q = 4) se revisaron con los capítulos 7 y 8 de las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto: requisitos geométricos, refuerzo longitudinal mínimo y máximo, momentos resistentes en los paños y a lo largo del claro, fuerza cortante de diseño por capacidad con los momentos probables de los extremos y refuerzo transversal de confinamiento."),
        new HojaCatalogo("columnas-concreto", "COLUMNAS DE CONCRETO - NTC 2023.xlsx", "elementos", "DISEÑO DE COLUMNAS DE CONCRETO",
            "Flexocompresión biaxial, esbeltez, cortante y confinamiento (NTC-Concreto 2023)", new[] { "COLUMNA", "COMBINACIONES", "DIAGRAMA" },
            "Las columnas de concreto reforzado se revisaron con las combinaciones de diseño: la flexocompresión biaxial con la fórmula de Bresler sobre los diagramas de interacción obtenidos por compatibilidad de deformaciones, los efectos de esbeltez con el método de amplificación de momentos, la fuerza cortante en las dos direcciones (por capacidad en ductilidad media y alta) y el refuerzo transversal de confinamiento que corresponde a su grado de ductilidad, conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto 2023."),
        new HojaCatalogo("cadenas", "6. Cadenas y Castillos.xlsm", "elementos", "DISEÑO DE CADENAS Y CASTILLOS",
            "Castillos, dalas y cadenas (NTC-Mampostería 2023); sus secciones pasan solas a «Secciones Concreto»", null, string.Empty),
        new HojaCatalogo("acero", "Conexiones de Acero.xlsm", "elementos", "DISEÑO DE VIGA DE ACERO",
            "Vigas, conexiones, contravientos y placa base (NTC-Acero 2023)", new[] { "REVISION DE VIGAS", "RESUMEN" },
            "Los elementos y las conexiones de acero se diseñaron conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Acero.",
            new[] { (PlacaBase, "PLACA BASE") }),
        // Otro libro del usuario: las vigas de sección tubular cuadrada o rectangular (OR, HSS). Su
        // macro «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)» (módulo ETABS_VigasOR) pone en VIGA OR lo más
        // crítico de las vigas seleccionadas en ETABS y deja el detalle en ETABS.
        new HojaCatalogo("viga-hss", "VIGA HSS - NTC 2023.xlsm", "elementos", "DISEÑO DE VIGAS DE ACERO HSS",
            "Vigas OR (HSS) cuadradas o rectangulares: flexión en dos ejes, cortante, deflexión e interacción (NTC-Acero 2023)",
            new[] { "VIGA OR" },
            "Las vigas de acero de sección tubular cuadrada o rectangular (OR, HSS) se revisaron conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Acero 2023: la clasificación de sus paredes, la flexión alrededor de los dos ejes con el pandeo local del patín y del alma y el pandeo lateral de las rectangulares, el cortante en las dos direcciones, el flujo plástico y el aplastamiento de las paredes bajo cargas concentradas, la deflexión de servicio y la interacción de la flexión con la fuerza axial."),
        new HojaCatalogo("losa-cimentacion", "LOSA DE CIMENTACION NTC2023.xlsm", "cimentacion", "DISEÑO DE LOSA DE CIMENTACIÓN",
            "Presiones, volteo y armado de la losa de cimentación", null,
            "La losa de cimentación se revisó por presiones de contacto, volteo y resistencia de la losa."),
        new HojaCatalogo("zapata-corrida", "ZAPATA_CORRIDA_NTC2023.xlsm", "cimentacion", "DISEÑO DE ZAPATA CORRIDA",
            "Zapata central y de lindero", null,
            "Las zapatas corridas se diseñaron con las descargas de los muros y la capacidad de carga del terreno."),
        new HojaCatalogo("zapata-aislada", "ZAPATA AISLADA - NTC 2023.xlsx", "cimentacion", "DISEÑO DE ZAPATAS AISLADAS",
            "Zapata central, de lindero o de esquina con todas sus combinaciones (NTC-Concreto y NTC-Cimentaciones 2023)",
            new[] { "ZAPATA AISLADA", "COMBINACIONES" },
            "Las zapatas aisladas se revisaron por capacidad de carga con el área efectiva y por presión de contacto conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Cimentaciones, y su concreto por cortante en dos direcciones, cortante en una dirección, flexión y transferencia de carga en la base de la columna conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto."),
        new HojaCatalogo("zapata-combinada", "ZAPATA COMBINADA - NTC 2023.xlsx", "cimentacion", "DISEÑO DE ZAPATAS COMBINADAS",
            "Dos columnas en una zapata rígida: presiones, diagramas de cortante y momento, punzonamiento y armado (NTC-Concreto y NTC-Cimentaciones 2023)",
            new[] { "ZAPATA COMBINADA", "DIAGRAMAS" },
            "Las zapatas combinadas se diseñaron como vigas rígidas sobre el terreno con las descargas de las columnas: la capacidad de carga con el área efectiva (NTC-Cimentaciones, 3.4.2), los diagramas de cortante y momento a lo largo de la zapata, el cortante en dos direcciones de cada columna, el cortante en una dirección y la flexión longitudinal y transversal (NTC-Concreto 2023, capítulo 9)."),
        new HojaCatalogo("cimiento-piedra", "CIMIENTO DE PIEDRA - NTC 2023.xlsx", "cimentacion", "DISEÑO DE CIMIENTO CORRIDO DE PIEDRA",
            "Cimiento de piedra braza, central o de lindero (NTC-Mampostería 2023)", null,
            "Los cimientos corridos de mampostería de piedra braza se revisaron por metro de longitud conforme a las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Mampostería: pendiente del escarpio, compresión en la corona y presión en el terreno contra la resistencia de diseño de las Normas Técnicas Complementarias para Diseño y Construcción de Cimentaciones; en los de lindero, la separación de los cimientos perpendiculares."),
    };

    /// <summary>
    /// Las areas de impresion que traian las hojas de la empresa en versiones anteriores de
    /// CadLink, y las de ahora. Un libro que se copio a una memoria antes (con el area vieja)
    /// sale en la memoria con la nueva sin tener que copiarlo otra vez ni perder sus datos. Si
    /// el area del libro no es la vieja (el usuario la cambio en Excel), se respeta la suya.
    /// </summary>
    public static readonly IReadOnlyList<AreaAnterior> AreasAnteriores = new[]
    {
        // Irregularidades sin los datos auxiliares de H:I (como la memoria modelo: mas grande).
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "IRREGULARIDADES", "B1:I120", "B1:G120"),
        // El area de las graficas del espectro traia tambien la captura azul de PRODISIS.
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "ESPECTRO (ER) MOC 2015", "A1:T519,U14:AH70", "A1:T519"),
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "ESPECTRO (EPR) MOC 2015 ", "A1:T519,U13:AH40", "A1:T519"),
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "CORTANTE BASAL X", "A1:I80", "A1:I42,A43:I80"),
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "CORTANTE BASAL Y", "A1:I80", "A1:I42,A43:I80"),
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "MOMENTOS TORSIONANTES DINAMICO", "A61:L88", "A1:L89"),
        new AreaAnterior("1. ANALISIS SISMICO DINAMICO.xlsm", "DESPLAZAMIENTOS HORIZONTALES", "A1:O35,A36:O97", "B1:J35,B36:K69"),
        // Modos: solo la tabla de resultados, con su encabezado en cada pagina.
        new AreaAnterior("MODOS DE VIBRACION.xlsm", "MODOS", "A1:O192", "C25:N129", (28, 29)),
    };

    /// <summary>
    /// Donde termina, en la memoria, una hoja de la empresa: desde el renglon con ese texto ya no
    /// sale (en el libro sigue). IRREGULARIDADES trae al final la «TRAZABILIDAD DE LOS DATOS»
    /// (de que archivo de ETABS, cuando y con que tablas se importo): sirve para revisar el
    /// libro, la memoria modelo no la trae, y sin ella la tabla sale grande en dos paginas
    /// (condiciones 1 a 7, y 8 a 11 con la clasificacion), como en la memoria modelo.
    /// </summary>
    public static readonly IReadOnlyList<(string Archivo, string Hoja, string Texto)> FinesDeHoja = new[]
    {
        ("1. ANALISIS SISMICO DINAMICO.xlsm", "IRREGULARIDADES", "TRAZABILIDAD DE LOS DATOS"),
    };

    /// <summary>El texto donde termina la hoja en la memoria (FinesDeHoja), o null.</summary>
    public static string? FinDeHoja(string archivo, string hoja)
    {
        var base0 = Regex.Replace(Path.GetFileNameWithoutExtension(archivo), @"\s*\(\d+\)$", string.Empty);
        return FinesDeHoja.Where(f => string.Equals(Path.GetFileNameWithoutExtension(f.Archivo), base0, StringComparison.OrdinalIgnoreCase)
                                      && string.Equals(f.Hoja.Trim(), hoja.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Texto).FirstOrDefault();
    }

    /// <summary>
    /// Hasta donde va, en la memoria, la tabla de una hoja de la empresa: el ultimo renglon cuyo valor bajo ese encabezado es a lo
    /// mas ese numero (en el libro sigue toda). «las tablas de los datos del análisis dinámico ponla solo hasta 3 segundos, 5 segundos
    /// es mucho espacio» (ronda 23): las tablas de los espectros van hasta Te = 3.00 s. Se busca por el valor y no por el renglon
    /// (el 319 en los libros de ahora) para que sirva aunque cambie el paso de la tabla. La grafica del espectro sigue completa.
    /// </summary>
    public static readonly IReadOnlyList<(string Archivo, string Hoja, string Encabezado, double Hasta)> CortesDeTabla = new[]
    {
        ("1. ANALISIS SISMICO DINAMICO.xlsm", "ESPECTRO (ER) MOC 2015", "Te (s)", 3.0),
        ("1. ANALISIS SISMICO DINAMICO.xlsm", "ESPECTRO (EPR) MOC 2015", "Te (s)", 3.0),
    };

    /// <summary>El corte de la tabla de una hoja en la memoria (CortesDeTabla), o null. Una copia «... (2).xlsm» cuenta como el mismo libro.</summary>
    public static (string Encabezado, double Hasta)? CorteDeTabla(string archivo, string hoja)
    {
        var base0 = Regex.Replace(Path.GetFileNameWithoutExtension(archivo), @"\s*\(\d+\)$", string.Empty);
        return CortesDeTabla.Where(f => string.Equals(Path.GetFileNameWithoutExtension(f.Archivo), base0, StringComparison.OrdinalIgnoreCase)
                                        && string.Equals(f.Hoja.Trim(), hoja.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(f => ((string Encabezado, double Hasta)?)(f.Encabezado, f.Hasta)).FirstOrDefault();
    }

    /// <summary>Los rangos que el catalogo ponia antes en un lugar (se cambian por el de ahora al abrir la memoria).</summary>
    public static readonly IReadOnlyList<(string Lugar, string Hoja, string Viejo, string Nuevo)> RangosAnteriores = new[]
    {
        ("desplazamientos-els", "DESPLAZAMIENTOS HORIZONTALES", "A1:O35", "B1:J35"),
        ("desplazamientos-colapso", "DESPLAZAMIENTOS HORIZONTALES", "A36:O97", "B36:K69"),
    };

    /// <summary>
    /// Pone en el libro (ya leido) las areas de impresion nuevas de las hojas que aun traen la
    /// vieja (AreasAnteriores). «archivo»: el nombre del libro; una copia «... (2).xlsm» cuenta
    /// como el mismo libro.
    /// </summary>
    public static void PonerAreasNuevas(LibroConFormato libro, string archivo)
    {
        var base0 = Regex.Replace(Path.GetFileNameWithoutExtension(archivo), @"\s*\(\d+\)$", string.Empty);

        foreach (var a in AreasAnteriores.Where(x => string.Equals(Path.GetFileNameWithoutExtension(x.Archivo), base0, StringComparison.OrdinalIgnoreCase)))
        {
            if (libro.Info(a.Hoja) is not { } info || string.Join(",", info.AreaDeImpresion) != a.Vieja)
            {
                continue;
            }

            var nuevas = a.Nueva.Split(',').Select(t => RangoCeldas.TryParse(t, out var r) ? r : (RangoCeldas?)null)
                .Where(r => r is not null).Select(r => r!.Value).ToList();
            libro.CambiarAreaDeImpresion(info.Nombre, nuevas, a.FilasDeTitulo ?? info.FilasDeTitulo);
        }
    }

    public static HojaCatalogo? Buscar(string? clave) => Hojas.FirstOrDefault(h => h.Clave == clave);

    /// <summary>¿«archivo» es ese libro o una copia suya («... (2).xlsm»)? Por el nombre, sin la carpeta.</summary>
    public static bool EsElLibro(string? archivo, HojaCatalogo entrada) =>
        !string.IsNullOrWhiteSpace(archivo) && entrada.Archivo.Length > 0
        && string.Equals(Regex.Replace(Path.GetFileNameWithoutExtension(archivo.Replace('\\', '/').Split('/')[^1]), @"\s*\(\d+\)$", string.Empty),
            Path.GetFileNameWithoutExtension(entrada.Archivo), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Ronda 28: el libro de antes que tiene ese archivo en el lugar de «clave» (el de cargas con sus Load Sets en 1.3), o null. Es el
    /// que ya no se ofrece: si la memoria ya trae el de su lugar, el de antes no ocupa otra sección.
    /// </summary>
    public static HojaCatalogo? AnteriorDe(string? clave, string? archivo) =>
        clave is null ? null : Anteriores.FirstOrDefault(a => a.Clave == clave && EsElLibro(archivo, a));

    /// <summary>Los tramos del libro de sismo: el analisis del MDOC CFE 2015 y, desde su hoja ESPECTRO NTC 2023, el de las NTC 2023.</summary>
    public const string TramoMoc2015 = "MOC 2015";

    public const string TramoNtc2023 = "NTC 2023";

    public const string HojaNtc2023 = "ESPECTRO NTC 2023";

    /// <summary>
    /// Las hojas de un libro (sus nombres, en el orden del libro) partidas en los tramos de su entrada (TramoDeHojas): cada tramo empieza
    /// en su hoja «Desde» y las de antes del primer corte van en el primero. Un tramo cuya hoja no esta en el libro sale vacio. Sin tramos,
    /// un solo grupo sin titulo con todas.
    /// </summary>
    public static IReadOnlyList<(TramoDeHojas? Tramo, IReadOnlyList<string> Hojas)> HojasPorTramo(HojaCatalogo? entrada, IReadOnlyList<string> hojas)
    {
        if (entrada?.Tramos is not { Count: > 0 } tramos)
        {
            return new[] { ((TramoDeHojas?)null, hojas) };
        }

        var lista = hojas.ToList();
        var inicios = tramos.Select(t => t.Desde is null ? 0 : lista.FindIndex(h => string.Equals(h.Trim(), t.Desde.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
        var res = new List<(TramoDeHojas?, IReadOnlyList<string>)>();

        for (var i = 0; i < tramos.Count; i++)
        {
            if (inicios[i] < 0)
            {
                res.Add((tramos[i], Array.Empty<string>()));
                continue;
            }

            // Hasta el siguiente tramo que si esta en el libro.
            var fin = inicios.Skip(i + 1).Where(x => x > inicios[i]).DefaultIfEmpty(lista.Count).First();
            res.Add((tramos[i], lista.Skip(inicios[i]).Take(fin - inicios[i]).ToList()));
        }

        return res;
    }

    /// <summary>El tramo donde esta una hoja del libro (por su nombre), o null si la entrada no tiene tramos o la hoja no esta.</summary>
    public static TramoDeHojas? TramoDe(HojaCatalogo? entrada, IReadOnlyList<string> hojasDelLibro, string hoja) =>
        HojasPorTramo(entrada, hojasDelLibro).FirstOrDefault(g => g.Hojas.Any(h => string.Equals(h.Trim(), hoja.Trim(), StringComparison.OrdinalIgnoreCase))).Tramo;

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

            // Ronda 27: el libro de antes de ese lugar (el de cargas con sus Load Sets, en una memoria hecha antes): sus hojas de siempre.
            foreach (var anterior in Anteriores.Where(a => a.Clave == entrada.Clave && !ReferenceEquals(a, entrada)))
            {
                var suyas = anterior.HojasPorOmision!.Where(p => hojas.Any(h => string.Equals(h.Nombre.Trim(), p, StringComparison.OrdinalIgnoreCase)))
                    .Select(p => hojas.First(h => string.Equals(h.Nombre.Trim(), p, StringComparison.OrdinalIgnoreCase)).Nombre)
                    .ToList();

                if (suyas.Count > 0)
                {
                    return suyas;
                }
            }
        }

        var visibles = hojas.Where(h => !h.Oculta && !EsAuxiliar(h.Nombre)).Select(h => h.Nombre).ToList();

        return visibles.Count > 0
            ? visibles
            : hojas.Where(h => !EsAuxiliar(h.Nombre)).Select(h => h.Nombre).ToList();
    }
}
