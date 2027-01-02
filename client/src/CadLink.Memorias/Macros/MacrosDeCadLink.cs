using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS MACROS QUE CADLINK LE AGREGA A UN LIBRO (SOLO EN MEMORIA)
//
//  Hay botones que no son del libro sino de CadLink: hacen, con las macros y las hojas del libro,
//  lo que el libro no trae:
//    - en la hoja ETABS de TRABES DE CONCRETO, «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» (los
//      frames del modelo con «TRABE DE CONCRETO» en las notas de su seccion) y «CALCULAR TODAS LAS
//      TRABES» (cada renglon por la hoja TRABE, con su resumen al lado): CadLinkTrabes.bas; y en las hojas ETABS y
//      TRABE, «DISEÑAR TODAS LAS TRABES» (un diseño por cada seccion de trabe que usa el modelo de ETABS o de SAP2000,
//      con el detallador de vigas de CadLink.Diseno, cada uno en su libro: CreateObject("CadLink.Copias")), «DISEÑAR
//      TRABE» (la que se escoja de la lista) y «AGREGAR TRABE» (un libro nuevo para llenarlo a mano);
//    - en la hoja MODOS de MODOS DE VIBRACION, «Conectar SAP2000» y «Extraer modos de SAP2000»: lo
//      mismo que «Conectar ETABS» y «Extraer modos» del libro, con el modelo abierto en SAP2000, y la
//      hoja MODOS y _DATOS quedan con la misma forma que deja la extraccion de ETABS: CadLinkModos.bas; y, en la vista de los modos
//      con «Extruido» (ronda 23), «Leer secciones de ETABS / SAP2000» (las secciones de las barras y los espesores de las areas a la
//      parte de CadLink de la copia, CreateObject("CadLink.Secciones"); al extraer de SAP2000 tambien se leen);
//    - en la hoja ETABS de MUROS DE CONCRETO ARMADO - NTC 2023, «LEER DE ETABS TODOS LOS MUROS DE
//      CONCRETO» (los piers cuyas areas tienen una seccion de muro con «MURO DE CONCRETO» en sus
//      notas, uno por piso, con sus fuerzas) y «CALCULAR TODOS LOS MUROS» (cada renglon por MURO y
//      COMBINACIONES): CadLinkMuros.bas, con lo que comparten los libros que leen de ETABS y calculan
//      varios elementos en CadLinkEtabs.bas. Ese libro es un .xlsx: no tiene proyecto de VBA y sus
//      unicas macros son estas;
//    - en la hoja ETABS de COLUMNAS DE CONCRETO - NTC 2023, «LEER DE ETABS TODAS LAS COLUMNAS DE
//      CONCRETO» (las barras verticales cuya seccion dice «COLUMNA DE CONCRETO» en sus notas, una por
//      piso, con sus fuerzas en los dos extremos) y «CALCULAR TODAS LAS COLUMNAS» (cada renglon por
//      COLUMNA y COMBINACIONES): CadLinkColumnas.bas, con CadLinkEtabs.bas. Tambien un .xlsx;
//    - en la hoja ETABS de ZAPATA AISLADA - NTC 2023, «LEER DE ETABS TODAS LAS ZAPATAS» (los apoyos
//      donde arranca una columna con «COLUMNA DE CONCRETO» en las notas de su seccion, uno por apoyo,
//      con sus reacciones), «CALCULAR TODAS LAS ZAPATAS» (cada renglon por ZAPATA AISLADA y
//      COMBINACIONES) y «PROPONER LAS ZAPATAS» (B, L, h y la parrilla de cada renglon con el
//      dimensionamiento automatico de CadLink.Diseno, que el modulo pide con CreateObject("CadLink.Diseno"),
//      y su calculo con las dos hojas): CadLinkZapatas.bas, tambien con CadLinkEtabs.bas y tambien en un .xlsx;
//    - en la hoja ETABS de Conexiones de Acero, «LEER DE ETABS TODAS LAS VIGAS DE ACERO» (las barras de
//      acero que ETABS diseña como vigas, con el renglon de «1. LEER VIGAS SELECCIONADAS EN ETABS» del
//      libro y su claro como Lb), «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO» (lo mismo con el modelo de
//      SAP2000) y «CALCULAR TODAS LAS VIGAS» (cada renglon por REVISION DE VIGAS, con las reglas de «2.
//      ENVIAR FILA ACTIVA A REVISION DE VIGAS» y la Lb del renglon): CadLinkAcero.bas, con CadLinkEtabs.bas;
//    - en la hoja PANEL de Rev. Muros.Mampo, «LEER TODO DE ETABS»: las macros de ETABS del libro que
//      hay que correr una por una (longitud de muros, elementos mecanicos del grupo y el analisis que
//      tenga el modelo, antepechos, distorsiones y actualizar filas), con una sola conexion y un solo
//      cuadro al final: CadLinkMampo.bas (con CadLinkEtabs.bas);
//    - en la hoja DESPLAZAMIENTOS HORIZONTALES de 1. ANALISIS SISMICO DINAMICO, «Leer desplazamientos de ETABS» y «Leer
//      desplazamientos de SAP2000» (ronda 22): la geometria del modelo y los desplazamientos de los nudos de SERVICIO X, SERVICIO Y,
//      SX_DIN y SY_DIN, a la parte de CadLink de la copia (CreateObject("CadLink.Desplazamientos")): CadLinkDesplazamientos.bas. Sus
//      botones no son de la hoja: van en la vista, junto a cada tabla (Salida/DesplazamientosHtml), asi que Botones no da ninguno.
//    - en la vista de LOSA EN DOS DIRECCIONES - NTC 2023 y de LOSA NERVADA 2D SIN CAPITEL - NTC 2023, «Leer de ETABS» y «Leer de
//      SAP2000» (ronda 27): las losas del modelo con su piso, su propiedad, sus cargas (patrones y, en ETABS, Shell Uniform Load Sets)
//      y las trabes y muros que las apoyan, a la parte de CadLink de la copia (CreateObject("CadLink.Losas")): CadLinkLosas.bas. Sus
//      botones van en la vista (Salida/LosasHtml), como los de desplazamientos.
//    - en la hoja RESUMEN de 2. ANALISIS DE CARGAS - NTC 2023 (ronda 28), «SINCRONIZAR CON ETABS»: lo que hacia el boton del mismo
//      nombre del libro de antes (2. ANALISIS DE CARGAS.xlsm), con los nombres CM_, CVMAX_ y CVINST_ de cada sistema de piso: un
//      Shell Uniform Load Set por sistema en ETABS, con los patrones PERMANENTE, VIVAMAX y VIVAINST: CadLinkCargas.bas.
//
//  Su codigo es VBA, como el de los demas botones: un modulo escrito para CadLink (recurso del
//  ensamblado) que se suma a los modulos del libro cuando se leen sus macros (MacrosDelLibro), y sus
//  botones a los del libro cuando se leen sus botones (BotonesMacro). Asi se reusa todo lo que
//  CadLink ya hace con una macro: ETABS y SAP2000 por su API, los cuadros, «Detener macro», guardar
//  el libro y poner al dia la vista. Lo que no se hace nunca es escribirlo en el archivo: el libro
//  guardado lleva su xl/vbaProject.bin byte por byte (las macros de la empresa intactas), un .xlsx
//  sigue sin macros, y en Excel salen solo sus botones de siempre. Por eso FuentesDelLibro (lo que hay
//  en el archivo) no lo trae, y «volcar» tampoco.
//
//  El libro se reconoce por lo que el modulo usa de el y no por el nombre del archivo, porque el
//  usuario lo copia como «TRABES (2).xlsm»: los procedimientos del libro y sus hojas; en un .xlsx, sus
//  hojas y sus nombres definidos. Un libro al que le falte algo de eso no recibe los botones: mejor no
//  ofrecerlos que ofrecerlos y que fallen.
//
//  PARA AGREGAR OTRO LIBRO (COLUMNAS DE CONCRETO - NTC 2023, ZAPATA AISLADA - NTC 2023...): su modulo
//  (Macros/CadLinkXxx.bas, recurso en CadLink.Memorias.csproj; con CadLinkEtabs.bas si lee de ETABS),
//  un renglon en Libros (su modulo, la hoja de los botones y otra hoja del libro, como se reconoce,
//  los modulos que lleva y sus botones) y sus constantes publicas para las pruebas. Lo demas (sumarlo
//  a las macros, los botones en la app y en la vista como hoja, EsDeCadLink en la App) ya sale de aqui.
// ============================================================================

public static class MacrosDeCadLink
{
    /// <summary>El modulo de CadLink para el libro de trabes.</summary>
    public const string ModuloTrabes = "CadLinkTrabes";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO».</summary>
    public const string LeerTodas = ModuloTrabes + ".LeerTodasLasTrabesDeConcreto";

    /// <summary>La macro de «CALCULAR TODAS LAS TRABES».</summary>
    public const string CalcularTodas = ModuloTrabes + ".CalcularTodasLasTrabes";

    /// <summary>La hoja donde van los dos botones del libro de trabes (y los de los libros de muros, de columnas, de zapatas aisladas y de Conexiones de Acero).</summary>
    public const string HojaDeLosBotones = "ETABS";

    /// <summary>La macro de «DISEÑAR TODAS LAS TRABES» (un diseño por cada sección de trabe que usa el modelo, cada uno en su libro).</summary>
    public const string DisenarTodas = ModuloTrabes + ".DisenarTodasLasTrabes";

    /// <summary>La macro de «DISEÑAR TRABE» (la lista de las trabes que usa el modelo y el diseño de la que se escoja).</summary>
    public const string DisenarUna = ModuloTrabes + ".DisenarTrabe";

    /// <summary>La macro de «AGREGAR TRABE» (un libro nuevo con la hoja de la empresa, para llenarlo a mano).</summary>
    public const string AgregarUna = ModuloTrabes + ".AgregarTrabe";

    /// <summary>La hoja de trabes donde también van esos tres botones.</summary>
    public const string HojaDeTrabe = "TRABE";

    /// <summary>El modulo de CadLink para el libro de modos de vibrar.</summary>
    public const string ModuloModos = "CadLinkModos";

    /// <summary>La macro de «Conectar SAP2000».</summary>
    public const string ConectarSap2000 = ModuloModos + ".ConectarSap2000";

    /// <summary>La macro de «Extraer modos de SAP2000».</summary>
    public const string ExtraerModosSap2000 = ModuloModos + ".ExtraerModosDeSap2000";

    /// <summary>Ronda 23: «Leer secciones de ETABS» y «… de SAP2000», en la vista de los modos (con «Extruido»; no son botones de la hoja).</summary>
    public const string LeerSeccionesEtabs = ModuloModos + ".LeerSeccionesDeEtabs";

    public const string LeerSeccionesSap2000 = ModuloModos + ".LeerSeccionesDeSap2000";

    /// <summary>La hoja donde van los dos botones del libro de modos.</summary>
    public const string HojaDeModos = "MODOS";

    /// <summary>
    /// Lo que comparten los modulos de CadLink que leen de ETABS y calculan varios elementos con las
    /// hojas del libro (CadLinkEtabs.bas): la conexion, las unidades, las notas de las secciones, las
    /// combinaciones y guardar y devolver las celdas de entrada. No tiene botones.
    /// </summary>
    public const string ModuloEtabs = "CadLinkEtabs";

    /// <summary>El modulo de CadLink para el libro MUROS DE CONCRETO ARMADO - NTC 2023.</summary>
    public const string ModuloMuros = "CadLinkMuros";

    /// <summary>La macro de «LEER DE ETABS TODOS LOS MUROS DE CONCRETO».</summary>
    public const string LeerMuros = ModuloMuros + ".LeerTodosLosMurosDeConcreto";

    /// <summary>La macro de «CALCULAR TODOS LOS MUROS».</summary>
    public const string CalcularMuros = ModuloMuros + ".CalcularTodosLosMuros";

    /// <summary>El modulo de CadLink para el libro COLUMNAS DE CONCRETO - NTC 2023.</summary>
    public const string ModuloColumnas = "CadLinkColumnas";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO».</summary>
    public const string LeerColumnas = ModuloColumnas + ".LeerTodasLasColumnasDeConcreto";

    /// <summary>La macro de «CALCULAR TODAS LAS COLUMNAS».</summary>
    public const string CalcularColumnas = ModuloColumnas + ".CalcularTodasLasColumnas";

    /// <summary>El modulo de CadLink para el libro ZAPATA AISLADA - NTC 2023.</summary>
    public const string ModuloZapatas = "CadLinkZapatas";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS ZAPATAS».</summary>
    public const string LeerZapatas = ModuloZapatas + ".LeerTodasLasZapatas";

    /// <summary>La macro de «CALCULAR TODAS LAS ZAPATAS».</summary>
    public const string CalcularZapatas = ModuloZapatas + ".CalcularTodasLasZapatas";

    /// <summary>La macro de «PROPONER LAS ZAPATAS» (el dimensionamiento automático de CadLink.Diseno para cada renglón, y su cálculo).</summary>
    public const string ProponerZapatas = ModuloZapatas + ".ProponerTodasLasZapatas";

    /// <summary>El modulo de CadLink para el libro Conexiones de Acero.</summary>
    public const string ModuloAcero = "CadLinkAcero";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS VIGAS DE ACERO».</summary>
    public const string LeerVigasDeAcero = ModuloAcero + ".LeerTodasLasVigasDeAcero";

    /// <summary>La macro de «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO».</summary>
    public const string LeerVigasDeAceroSap2000 = ModuloAcero + ".LeerTodasLasVigasDeAceroDeSap2000";

    /// <summary>La macro de «CALCULAR TODAS LAS VIGAS».</summary>
    public const string CalcularVigasDeAcero = ModuloAcero + ".CalcularTodasLasVigas";

    /// <summary>El modulo de CadLink para el libro de muros de carga Rev. Muros.Mampo.</summary>
    public const string ModuloMampo = "CadLinkMampo";

    /// <summary>La macro de «LEER TODO DE ETABS».</summary>
    public const string LeerTodoMampo = ModuloMampo + ".LeerTodoDeEtabs";

    /// <summary>La hoja donde va el boton de Rev. Muros.Mampo: la de los botones del libro.</summary>
    public const string HojaDelPanel = "PANEL";

    /// <summary>El modulo de CadLink de la hoja DESPLAZAMIENTOS HORIZONTALES del libro de sismo.</summary>
    public const string ModuloDesplazamientos = "CadLinkDesplazamientos";

    /// <summary>La macro de «Leer desplazamientos de ETABS».</summary>
    public const string LeerDesplazamientosEtabs = ModuloDesplazamientos + ".LeerDesplazamientosDeEtabs";

    /// <summary>La macro de «Leer desplazamientos de SAP2000».</summary>
    public const string LeerDesplazamientosSap2000 = ModuloDesplazamientos + ".LeerDesplazamientosDeSap2000";

    /// <summary>Ronda 27: el modulo de CadLink de las losas leidas de ETABS o SAP2000 (la losa en dos direcciones y la nervada).</summary>
    public const string ModuloLosas = "CadLinkLosas";

    /// <summary>La macro de «Leer de ETABS» de la vista de las losas.</summary>
    public const string LeerLosasEtabs = ModuloLosas + ".LeerLosasDeEtabs";

    /// <summary>La macro de «Leer de SAP2000» de la vista de las losas.</summary>
    public const string LeerLosasSap2000 = ModuloLosas + ".LeerLosasDeSap2000";

    /// <summary>Ronda 28: el modulo de CadLink del analisis de cargas de las NTC 2023 («SINCRONIZAR CON ETABS»).</summary>
    public const string ModuloCargas = "CadLinkCargas";

    /// <summary>La macro de «SINCRONIZAR CON ETABS» del analisis de cargas de las NTC 2023.</summary>
    public const string SincronizarCargas = ModuloCargas + ".SincronizarConEtabs";

    /// <summary>La hoja del boton: RESUMEN, la de las cargas de cada sistema con sus nombres.</summary>
    public const string HojaDeCargas = Calculo.CargasNtc2023.HojaResumen;

    /// <summary>
    /// Ronda 23: lo que comparten el libro de modos y el de sismo para la vista «Extruido»: leer las secciones de las barras y los
    /// espesores de las areas (CadLinkSecciones.LeerSeccionesDelModelo, con CreateObject("CadLink.Secciones")).
    /// </summary>
    public const string ModuloSecciones = "CadLinkSecciones";

    /// <summary>La hoja de las tablas de desplazamientos del libro de sismo.</summary>
    public const string HojaDeDesplazamientos = "DESPLAZAMIENTOS HORIZONTALES";

    /// <summary>
    /// Las hojas que llevan botones de CadLink y la otra hoja que tiene que tener el libro para que
    /// valga la pena leer su proyecto de VBA (BotonesMacro: en los demas libros no se lee). No va la de DESPLAZAMIENTOS HORIZONTALES:
    /// sus botones estan en la vista, no en la hoja.
    /// </summary>
    public static IReadOnlyList<(string Hoja, string Otra)> HojasConBotones =>
        Libros.Where(l => l.Modulo != ModuloDesplazamientos && l.Modulo != ModuloLosas).Select(l => (l.Hoja, l.Otra)).Distinct().ToList();

    private const string Recurso = "CadLink.Memorias.Macros.";

    private static readonly Dictionary<string, Lazy<string>> Codigos = new[] { ModuloTrabes, ModuloModos, ModuloEtabs, ModuloMuros, ModuloColumnas, ModuloZapatas, ModuloAcero, ModuloMampo, ModuloDesplazamientos, ModuloSecciones, ModuloLosas, ModuloCargas }
        .ToDictionary(m => m, m => new Lazy<string>(() => Leer(Recurso + m + ".bas")), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Un libro al que CadLink le agrega botones: el modulo de sus macros, la hoja donde van y otra hoja
    /// que tiene el libro, como se reconoce, los modulos que se le agregan (en orden) y sus botones,
    /// junto a los que ya tiene la hoja.
    /// </summary>
    private sealed record LibroDeCadLink(
        string Modulo,
        string Hoja,
        string Otra,
        Func<FuentesDelLibro, bool> EsElLibro,
        IReadOnlyList<string> Modulos,
        Func<IReadOnlyList<BotonMacro>?, IReadOnlyList<BotonMacro>> Botones);

    private static IReadOnlyList<LibroDeCadLink> Libros => _libros ??= new[]
    {
        new LibroDeCadLink(ModuloTrabes, HojaDeLosBotones, "TRABE", EsLibroDeTrabes, new[] { ModuloTrabes }, BotonesDeTrabes),
        new LibroDeCadLink(ModuloTrabes, HojaDeTrabe, HojaDeLosBotones, EsLibroDeTrabes, new[] { ModuloTrabes }, BotonesDeDisenoEnTrabe),
        new LibroDeCadLink(ModuloModos, HojaDeModos, "_DATOS", EsLibroDeModos, new[] { ModuloModos, ModuloSecciones }, BotonesDeModos),
        new LibroDeCadLink(ModuloMuros, HojaDeLosBotones, "MURO", EsLibroDeMuros, new[] { ModuloEtabs, ModuloMuros }, BotonesDeMuros),
        new LibroDeCadLink(ModuloColumnas, HojaDeLosBotones, "COLUMNA", EsLibroDeColumnas, new[] { ModuloEtabs, ModuloColumnas }, BotonesDeColumnas),
        new LibroDeCadLink(ModuloZapatas, HojaDeLosBotones, "ZAPATA AISLADA", EsLibroDeZapatas, new[] { ModuloEtabs, ModuloZapatas }, BotonesDeZapatas),
        new LibroDeCadLink(ModuloAcero, HojaDeLosBotones, HojaDeVigasDeAcero, EsLibroDeAcero, new[] { ModuloEtabs, ModuloAcero }, BotonesDeAcero),
        new LibroDeCadLink(ModuloMampo, HojaDelPanel, HojaElemMeca, EsLibroDeMampo, new[] { ModuloEtabs, ModuloMampo }, BotonesDeMampo),
        new LibroDeCadLink(ModuloDesplazamientos, HojaDeDesplazamientos, "CORTANTE BASAL X", EsLibroDeSismo, new[] { ModuloDesplazamientos, ModuloSecciones },
            _ => Array.Empty<BotonMacro>()),
        // Ronda 27: las losas de ETABS o SAP2000; sus botones van en la vista (LosasHtml), no en la hoja.
        new LibroDeCadLink(ModuloLosas, Calculo.LosasEnLaVista.HojaDosDirecciones, "FLECHAS", EsLibroDeLosaDosDirecciones, new[] { ModuloLosas },
            _ => Array.Empty<BotonMacro>()),
        new LibroDeCadLink(ModuloLosas, Calculo.LosasEnLaVista.HojaNervada, "GEOMETRIA", EsLibroDeLosaNervada, new[] { ModuloLosas },
            _ => Array.Empty<BotonMacro>()),
        // Ronda 28: «SINCRONIZAR CON ETABS» del analisis de cargas, en RESUMEN (y en su vista).
        new LibroDeCadLink(ModuloCargas, HojaDeCargas, Calculo.CargasNtc2023.HojaLosas, EsLibroDeCargas, new[] { ModuloCargas }, BotonesDeCargas),
    };

    private static IReadOnlyList<LibroDeCadLink>? _libros;

    /// <summary>
    /// Lo que CadLinkModos usa del libro de modos, todo lo de «Conectar ETABS» y «Extraer modos»
    /// salvo la conexion: si falta alguno, el libro no es ese (o es otra version) y no hay botones.
    /// </summary>
    private static readonly string[] DelLibroDeModos =
    {
        "ExtraerModos", "GuardarModelo", "VolcarModos", "DetectarFundamentales", "AjustarFilasModos", "EscribirDiagnostico",
        "InvalidarDibujo", "AjustarValidacionModo", "CargarCasosDeCarga", "EscribirEstado", "LeerCasoModal",
    };

    /// <summary>Las hojas del libro de muros que usa CadLinkMuros.</summary>
    private static readonly string[] HojasDeMuros = { "MURO", "COMBINACIONES", "ETABS", "_FUERZAS" };

    /// <summary>La hoja de los elementos mecanicos de Rev. Muros.Mampo (la otra hoja con que se reconoce).</summary>
    private const string HojaElemMeca = "ELEM. MECA.";

    /// <summary>Las hojas de Rev. Muros.Mampo que lee o escribe CadLinkMampo (las demas, las macros del libro).</summary>
    private static readonly string[] HojasDeMampo = { HojaDelPanel, HojaElemMeca, "LONGITUD DE MUROS", "RESUMEN", "ENTREPISO" };

    /// <summary>
    /// Las macros de Rev. Muros.Mampo que llama CadLinkMampo, las de los botones 2, 3, 3b, 7 y 4 del PANEL
    /// sin sus cuadros de resumen: si falta alguna (u otro libro tiene esas hojas), no hay boton.
    /// </summary>
    private static readonly string[] DelLibroDeMampo =
    {
        "Extract_WallLengths_SumByPier", "ExportarElemMecanicosA", "ExportarElemMecanicosB", "ExportarElemMecanicosESTA", "ExportarElemMecanicosESTB",
        "AgregarAntepechos", "Distorsiones_ETABS", "ActualizarFilasMuros_Silencioso",
    };

    /// <summary>
    /// Los nombres definidos del libro de muros que usa CadLinkMuros: los datos de MURO que escribe cada
    /// renglon, las columnas de COMBINACIONES, los resultados que lee y lo de la hoja ETABS.
    /// </summary>
    private static readonly string[] NombresDeMuros =
    {
        "mc_Lw", "mc_t", "mc_H", "mc_Hm", "mc_fc", "mc_Nu", "mc_kn", "mc_ks", "mc_kp", "mc_kv", "mc_kvs", "mc_km3", "mc_km2",
        "mc_estado", "mc_dcmax", "mc_dccomb", "mc_dvmax", "mc_dvcomb", "mc_reqp", "mc_reqn", "mc_metodo", "mc_etcomb", "mc_etsis",
    };

    /// <summary>Las hojas del libro de columnas que usa CadLinkColumnas.</summary>
    private static readonly string[] HojasDeColumnas = { "COLUMNA", "COMBINACIONES", "ETABS", "_FUERZAS" };

    /// <summary>
    /// Los nombres definidos del libro de columnas que usa CadLinkColumnas: los datos de COLUMNA que escribe
    /// cada renglon (la seccion, la altura, el f'c, la ubicacion, el armado, los estribos y la esbeltez), las
    /// columnas de COMBINACIONES, los resultados que lee (tambien lo, so y s que pide la norma, con los que la
    /// lectura llena cada renglon) y lo de la hoja ETABS.
    /// </summary>
    private static readonly string[] NombresDeColumnas =
    {
        "co_b", "co_h", "co_alt", "co_fc", "co_pb", "co_ter", "co_vesq", "co_vx", "co_vy", "co_nx", "co_ny", "co_ve", "co_vg", "co_gx", "co_gy",
        "co_rec", "co_so", "co_s", "co_lo", "co_fyt", "co_resx", "co_kx", "co_fasx", "co_resy", "co_ky", "co_fasy",
        "co_kn", "co_ks", "co_kp", "co_kmxi", "co_kmxs", "co_kmyi", "co_kmys", "co_kvx", "co_kvy", "co_kbd", "co_klxi", "co_klxs",
        "co_klyi", "co_klys", "co_estado", "co_dcmax", "co_dcnom", "co_dcub", "co_vrx", "co_vry", "co_gvx", "co_gvy", "co_estab", "co_rv_estab",
        "co_rv_esbx", "co_rv_esby", "co_loreq", "co_somax", "co_scmax", "co_etcomb", "co_etsis",
    };

    /// <summary>Las hojas del libro de zapatas aisladas que usa CadLinkZapatas.</summary>
    private static readonly string[] HojasDeZapatas = { "ZAPATA AISLADA", "COMBINACIONES", "ETABS", "_FUERZAS" };

    /// <summary>
    /// Los nombres definidos del libro de zapatas aisladas que usa CadLinkZapatas: los datos de ZAPATA AISLADA
    /// que escribe cada renglon, las tablas de COMBINACIONES, los resultados que lee y lo de la hoja ETABS.
    /// </summary>
    private static readonly string[] NombresDeZapatas =
    {
        "za_nombre", "za_forma", "za_cx", "za_cy", "za_fcc", "za_pos", "za_B", "za_L", "za_h", "za_nbx", "za_sx", "za_nby", "za_sy", "za_x0", "za_y0",
        "za_cd_nombre", "za_cs_nombre", "za_estado", "za_permite", "za_rv_cap", "za_cap_q", "za_cap_r", "za_rv_adm", "za_srv_qmax", "za_qa",
        "za_rv_pz", "za_rv_vx", "za_rv_vy", "za_rv_fx", "za_rv_fy", "za_gob_dc", "za_gob_rev",
        "za_etgrupo", "za_etcomb", "za_etserv", "za_etsis", "za_etfc",
    };

    /// <summary>La hoja de Conexiones de Acero por la que CALCULAR TODAS LAS VIGAS pasa cada renglon.</summary>
    public const string HojaDeVigasDeAcero = "REVISION DE VIGAS";

    /// <summary>
    /// Lo que CadLinkAcero usa del modulo ETABS_Vigas de Conexiones de Acero: PerfilIMCA5 (lo llama), y la
    /// lectura y el envio cuyas reglas sigue (LeerVigasSeleccionadasETABS y EnviarFila). Si falta alguno, el
    /// libro no es ese (o es otra version) y no hay botones.
    /// </summary>
    private static readonly string[] DelLibroDeAcero = { "PerfilIMCA5", "LeerVigasSeleccionadasETABS", "EnviarFila" };

    private static string Leer(string nombre)
    {
        using var s = typeof(MacrosDeCadLink).Assembly.GetManifestResourceStream(nombre)
                      ?? throw new InvalidOperationException("Falta el recurso " + nombre + " en CadLink.Memorias.");
        using var r = new StreamReader(s, System.Text.Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>
    /// Si el libro es el de TRABES DE CONCRETO, por su proyecto de VBA: el modulo ModTrabesETABS con
    /// Conectar y LeerFrame, y las hojas TRABE y ETABS.
    /// </summary>
    public static bool EsLibroDeTrabes(FuentesDelLibro fuentes)
    {
        if (!TieneHoja(fuentes, "TRABE") || !TieneHoja(fuentes, "ETABS"))
        {
            return false;
        }

        var mod = fuentes.Modulos.FirstOrDefault(m => !m.EsDocumento && string.Equals(m.Nombre, "ModTrabesETABS", StringComparison.OrdinalIgnoreCase));
        return mod is not null && Declara(mod.Codigo, "Conectar") && Declara(mod.Codigo, "LeerFrame");
    }

    /// <summary>
    /// Si el libro es el de MODOS DE VIBRACION, por su proyecto de VBA: las hojas MODOS y _DATOS, el
    /// tipo Modo y los procedimientos de «Conectar ETABS» y «Extraer modos» que usa CadLinkModos, en
    /// cualquiera de sus modulos.
    /// </summary>
    public static bool EsLibroDeModos(FuentesDelLibro fuentes)
    {
        if (!TieneHoja(fuentes, HojaDeModos) || !TieneHoja(fuentes, "_DATOS"))
        {
            return false;
        }

        var codigo = fuentes.Modulos.Where(m => !m.EsDocumento).Select(m => m.Codigo).ToList();
        return DelLibroDeModos.All(p => codigo.Any(c => DeclaraPublico(c, p)))
               && codigo.Any(c => Regex.IsMatch(c, @"^[ \t]*(?:Public[ \t]+)?Type[ \t]+Modo\b", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant));
    }

    /// <summary>
    /// Si el libro es el de MUROS DE CONCRETO ARMADO - NTC 2023: no tiene macros, asi que se reconoce
    /// por sus hojas (MURO, COMBINACIONES, ETABS y _FUERZAS) y por los nombres definidos que usa
    /// CadLinkMuros (los datos de MURO, las columnas de COMBINACIONES, los resultados y la hoja ETABS).
    /// </summary>
    public static bool EsLibroDeMuros(FuentesDelLibro fuentes) =>
        HojasDeMuros.All(h => TieneHoja(fuentes, h)) && NombresDeMuros.All(fuentes.Nombres.Contains);

    /// <summary>
    /// Si el libro es Conexiones de Acero, por su proyecto de VBA: el modulo ETABS_Vigas con PerfilIMCA5,
    /// LeerVigasSeleccionadasETABS y EnviarFila, y las hojas ETABS, REVISION DE VIGAS e IMCA5.
    /// </summary>
    public static bool EsLibroDeAcero(FuentesDelLibro fuentes)
    {
        if (!TieneHoja(fuentes, HojaDeLosBotones) || !TieneHoja(fuentes, HojaDeVigasDeAcero) || !TieneHoja(fuentes, "IMCA5"))
        {
            return false;
        }

        var mod = fuentes.Modulos.FirstOrDefault(m => !m.EsDocumento && string.Equals(m.Nombre, "ETABS_Vigas", StringComparison.OrdinalIgnoreCase));
        return mod is not null && DelLibroDeAcero.All(p => Declara(mod.Codigo, p));
    }

    /// <summary>
    /// Si el libro es Rev. Muros.Mampo (el de muros de carga de la empresa, de mamposteria y de concreto),
    /// por su proyecto de VBA: las hojas que usa CadLinkMampo y las macros publicas que llama, en
    /// cualquiera de sus modulos (no por el nombre del archivo: el usuario lo copia por obra).
    /// </summary>
    public static bool EsLibroDeMampo(FuentesDelLibro fuentes)
    {
        if (!HojasDeMampo.All(h => TieneHoja(fuentes, h)))
        {
            return false;
        }

        var codigo = fuentes.Modulos.Where(m => !m.EsDocumento).Select(m => m.Codigo).ToList();
        return DelLibroDeMampo.All(p => codigo.Any(c => DeclaraPublico(c, p)));
    }

    /// <summary>
    /// Si el libro es el de sismo (1. ANALISIS SISMICO DINAMICO), por su proyecto de VBA: las hojas DESPLAZAMIENTOS HORIZONTALES y
    /// CORTANTE BASAL X y la macro ETABS_Actualizar_Todo (la que llena las tablas de desplazamientos), en cualquiera de sus modulos.
    /// </summary>
    public static bool EsLibroDeSismo(FuentesDelLibro fuentes) =>
        TieneHoja(fuentes, HojaDeDesplazamientos) && TieneHoja(fuentes, "CORTANTE BASAL X")
        && fuentes.Modulos.Where(m => !m.EsDocumento).Any(m => DeclaraPublico(m.Codigo, "ETABS_Actualizar_Todo"));

    /// <summary>
    /// Si el libro es el de COLUMNAS DE CONCRETO - NTC 2023: no tiene macros, asi que se reconoce por sus
    /// hojas (COLUMNA, COMBINACIONES, ETABS y _FUERZAS) y por los nombres definidos que usa CadLinkColumnas.
    /// </summary>
    public static bool EsLibroDeColumnas(FuentesDelLibro fuentes) =>
        HojasDeColumnas.All(h => TieneHoja(fuentes, h)) && NombresDeColumnas.All(fuentes.Nombres.Contains);

    /// <summary>
    /// Si el libro es el de ZAPATA AISLADA - NTC 2023: no tiene macros, asi que se reconoce por sus hojas (ZAPATA
    /// AISLADA, COMBINACIONES, ETABS y _FUERZAS) y por los nombres definidos que usa CadLinkZapatas.
    /// </summary>
    public static bool EsLibroDeZapatas(FuentesDelLibro fuentes) =>
        HojasDeZapatas.All(h => TieneHoja(fuentes, h)) && NombresDeZapatas.All(fuentes.Nombres.Contains);

    /// <summary>
    /// Ronda 27: si el libro es el de LOSA EN DOS DIRECCIONES - NTC 2023 (un .xlsx sin macros): sus hojas LOSA EN DOS DIRECCIONES y
    /// FLECHAS y sus nombres ld_a1, ld_a2 y ld_h.
    /// </summary>
    public static bool EsLibroDeLosaDosDirecciones(FuentesDelLibro fuentes) =>
        TieneHoja(fuentes, Calculo.LosasEnLaVista.HojaDosDirecciones) && TieneHoja(fuentes, "FLECHAS")
        && new[] { "ld_a1", "ld_a2", "ld_h" }.All(fuentes.Nombres.Contains);

    /// <summary>Ronda 27: si el libro es el de LOSA NERVADA 2D SIN CAPITEL (un .xlsx sin macros): sus hojas RESUMEN, DATOS, GEOMETRIA, FLEXION y CORTANTE.</summary>
    public static bool EsLibroDeLosaNervada(FuentesDelLibro fuentes) =>
        new[] { Calculo.LosasEnLaVista.HojaNervada, "DATOS", "GEOMETRIA", "FLEXION", "CORTANTE" }.All(h => TieneHoja(fuentes, h));

    /// <summary>
    /// Ronda 28: si el libro es el analisis de cargas de las NTC 2023 (un .xlsx sin macros): sus hojas LOSAS y RESUMEN y sus nombres
    /// CARGAS_NTC2023 (la marca del libro), CM_ENTREPISO, CVMAX_ENTREPISO y CVINST_ENTREPISO.
    /// </summary>
    public static bool EsLibroDeCargas(FuentesDelLibro fuentes) =>
        TieneHoja(fuentes, Calculo.CargasNtc2023.HojaLosas) && TieneHoja(fuentes, HojaDeCargas)
        && new[] { Calculo.CargasNtc2023.Marca, "CM_ENTREPISO", "CVMAX_ENTREPISO", "CVINST_ENTREPISO" }.All(fuentes.Nombres.Contains);

    /// <summary>
    /// Los modulos que CadLink le agrega a este libro (vacio si no es uno que conozca). No van si el
    /// libro ya trae un modulo con ese nombre: dos con el mismo nombre se taparian.
    /// </summary>
    public static IReadOnlyList<ModuloFuente> Modulos(FuentesDelLibro fuentes)
    {
        var lista = new List<ModuloFuente>();

        foreach (var l in Libros)
        {
            if (TieneModulo(fuentes, l.Modulo) || !l.EsElLibro(fuentes))
            {
                continue;
            }

            foreach (var m in l.Modulos)
            {
                if (!TieneModulo(fuentes, m) && lista.All(x => !string.Equals(x.Nombre, m, StringComparison.OrdinalIgnoreCase)))
                {
                    lista.Add(new ModuloFuente(m, Codigos[m].Value, false));
                }
            }
        }

        return lista;
    }

    /// <summary>
    /// Si CadLink le agrega modulos a este libro: un .xlsx sin proyecto de VBA solo tiene macros si es
    /// uno de esos (la App lee sus macros solo entonces).
    /// </summary>
    public static bool AgregaModulos(Stream libro) => Modulos(ProyectoVba.Leer(libro)).Count > 0;

    /// <summary>Los botones de CadLink de una hoja del libro, junto a los que ya tiene (vacio si no le toca ninguno).</summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, string hoja, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        var lista = new List<BotonMacro>();

        foreach (var l in Libros)
        {
            if (string.Equals(hoja.Trim(), l.Hoja, StringComparison.OrdinalIgnoreCase) && !TieneModulo(fuentes, l.Modulo) && l.EsElLibro(fuentes))
            {
                lista.AddRange(l.Botones(yaEnLaHoja));
            }
        }

        return lista;
    }

    /// <summary>
    /// Los botones de CadLink de la hoja ETABS, junto a los que ya tiene: los del libro de trabes, de muros,
    /// de columnas, de zapatas aisladas o de Conexiones de Acero. Vacio si el libro no es ninguno de ellos.
    /// </summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, IReadOnlyList<BotonMacro>? yaEnLaHoja) =>
        Botones(fuentes, HojaDeLosBotones, yaEnLaHoja);

    /// <summary>
    /// Los botones de la hoja ETABS de trabes: a la derecha del ultimo del libro y a su altura (sin
    /// botones, en J3, donde empiezan los del libro).
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeTrabes(IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        var ultimo = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).OrderBy(b => b.Columna2).ThenBy(b => b.DesplX2).LastOrDefault();
        var (c, f1, y1, f2, y2) = ultimo is null ? (10, 3, 1.5, 5, 7.5) : (ultimo.Columna2 + 1, ultimo.Fila1, ultimo.DesplY1, ultimo.Fila2, ultimo.DesplY2);

        // Cuatro columnas cada uno, con el mismo aire de 7.5 pt (10 px) que dejan entre si los del libro. Los de diseñar,
        // abajo (renglones 6 a 8), desde donde empiezan los del libro (J).
        var primero = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).OrderBy(b => b.Columna1).ThenBy(b => b.DesplX1).FirstOrDefault();
        var d = primero?.Columna1 ?? 10;

        return new[]
        {
            new BotonMacro("LEER DE ETABS TODAS LAS TRABES DE CONCRETO", LeerTodas, c, 7.5, f1, y1, c + 4, 0, f2, y2, null, null),
            new BotonMacro("CALCULAR TODAS LAS TRABES", CalcularTodas, c + 4, 7.5, f1, y1, c + 8, 0, f2, y2, null, null),
            new BotonMacro("DISEÑAR TODAS LAS TRABES", DisenarTodas, d, 0, 6, 1.5, d + 4, 0, 8, 7.5, null, null),
            new BotonMacro("DISEÑAR TRABE", DisenarUna, d + 4, 7.5, 6, 1.5, d + 7, 0, 8, 7.5, null, null),
            new BotonMacro("AGREGAR TRABE", AgregarUna, d + 7, 7.5, 6, 1.5, d + 10, 0, 8, 7.5, null, null),
        };
    }

    /// <summary>
    /// Los botones de diseñar en la hoja TRABE (los mismos de la hoja ETABS), arriba, entre el título y «GRUPO =» (renglones 3 y
    /// 4, columnas B a Y: la hoja es una cuadrícula de columnas angostas).
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeDisenoEnTrabe(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("DISEÑAR TODAS LAS TRABES", DisenarTodas, 2, 0, 3, 1.5, 11, 0, 4, 9, null, null),
        new BotonMacro("DISEÑAR TRABE", DisenarUna, 11, 7.5, 3, 1.5, 18, 0, 4, 9, null, null),
        new BotonMacro("AGREGAR TRABE", AgregarUna, 18, 7.5, 3, 1.5, 25, 0, 4, 9, null, null),
    };

    /// <summary>
    /// Los botones de SAP2000 de la hoja MODOS: a la altura de «Conectar ETABS» y «Extraer modos» del
    /// libro (renglones 22 y 23) y a su derecha, desde P, la primera columna fuera del marco de la hoja
    /// (C a N, con O de borde): dentro del marco no caben y taparían el borde.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeModos(IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        var deEtabs = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).FirstOrDefault(b => string.Equals(b.Nombre, "Boton_ExtraerModos", StringComparison.OrdinalIgnoreCase));
        var (c, f1, y1, f2, y2) = deEtabs is null
            ? (16, 22, 0.75, 23, 12.75)
            : (Math.Max(16, deEtabs.Columna2 + 1), deEtabs.Fila1, deEtabs.DesplY1, deEtabs.Fila2, deEtabs.DesplY2);

        return new[]
        {
            new BotonMacro("Conectar SAP2000", ConectarSap2000, c, 7.5, f1, y1, c + 4, 0, f2, y2, null, null),
            new BotonMacro("Extraer modos de SAP2000", ExtraerModosSap2000, c + 4, 7.5, f1, y1, c + 8, 0, f2, y2, null, null),
        };
    }

    /// <summary>
    /// Los botones de la hoja ETABS de muros: junto a lo que se lee de ETABS (las combinaciones, B5:J10),
    /// a la derecha, de K5 a M7 y de N5 a Q7 (la hoja no tiene botones del libro). El aire de 7.5 pt es
    /// el de los botones de trabes.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeMuros(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("LEER DE ETABS TODOS LOS MUROS DE CONCRETO", LeerMuros, 11, 7.5, 5, 1.5, 14, 0, 8, 0, null, null),
        new BotonMacro("CALCULAR TODOS LOS MUROS", CalcularMuros, 14, 7.5, 5, 1.5, 18, 0, 8, 0, null, null),
    };

    /// <summary>
    /// Los botones de la hoja ETABS de columnas: junto a lo que se lee de ETABS (las combinaciones, B5:J10),
    /// a la derecha, de K5 a N7 y de O5 a R7 (la hoja no tiene botones del libro), como los de muros.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeColumnas(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO", LeerColumnas, 11, 7.5, 5, 1.5, 15, 0, 8, 0, null, null),
        new BotonMacro("CALCULAR TODAS LAS COLUMNAS", CalcularColumnas, 15, 7.5, 5, 1.5, 19, 0, 8, 0, null, null),
    };

    /// <summary>
    /// Los botones de la hoja ETABS de zapatas aisladas: junto a lo que se lee de ETABS (las combinaciones, B5:J12),
    /// a la derecha, de K5 a N8 y de N5 a R8, como en la de muros (la hoja no tiene botones del libro), y «PROPONER LAS
    /// ZAPATAS» después, de R5 a V8.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeZapatas(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("LEER DE ETABS TODAS LAS ZAPATAS", LeerZapatas, 11, 7.5, 5, 1.5, 14, 0, 8, 0, null, null),
        new BotonMacro("CALCULAR TODAS LAS ZAPATAS", CalcularZapatas, 14, 7.5, 5, 1.5, 18, 0, 8, 0, null, null),
        new BotonMacro("PROPONER LAS ZAPATAS", ProponerZapatas, 18, 7.5, 5, 1.5, 22, 0, 8, 0, null, null),
    };

    /// <summary>
    /// Los botones de la hoja ETABS de Conexiones de Acero: a la derecha de «2. ENVIAR FILA ACTIVA A REVISION
    /// DE VIGAS» y a su altura (renglon 8), como los de trabes: los dos de leer (de ETABS y de SAP2000) en cuatro
    /// columnas cada uno (H a K y L a O) y el de calcular en tres (P a R), con el aire de 7.5 pt. Sin botones del
    /// libro, desde H8.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeAcero(IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        var ultimo = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).OrderBy(b => b.Columna2).ThenBy(b => b.DesplX2).LastOrDefault();
        var (c, f1, y1, f2, y2) = ultimo is null ? (8, 8, 2.25, 8, 33.75) : (ultimo.Columna2 + 1, ultimo.Fila1, ultimo.DesplY1, ultimo.Fila2, ultimo.DesplY2);

        return new[]
        {
            new BotonMacro("LEER DE ETABS TODAS LAS VIGAS DE ACERO", LeerVigasDeAcero, c, 7.5, f1, y1, c + 4, 0, f2, y2, null, null),
            new BotonMacro("LEER DE SAP2000 TODAS LAS VIGAS DE ACERO", LeerVigasDeAceroSap2000, c + 4, 7.5, f1, y1, c + 8, 0, f2, y2, null, null),
            new BotonMacro("CALCULAR TODAS LAS VIGAS", CalcularVigasDeAcero, c + 8, 7.5, f1, y1, c + 11, 0, f2, y2, null, null),
        };
    }

    /// <summary>
    /// El boton del PANEL de Rev. Muros.Mampo: a la derecha de la tabla de botones del libro (C) y de lo
    /// que hace cada uno (E), desde F, a la altura de los dos primeros («ASIGNAR PIER LABELS» y «LONGITUD
    /// DE MUROS», renglones 5 y 6): el paso 1 cambia el modelo y va antes, a mano; este hace los demas.
    /// Con el mismo aire que los del libro (3 pt arriba) y que los de trabes (7.5 pt a la izquierda).
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeMampo(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("LEER TODO DE ETABS", LeerTodoMampo, 6, 7.5, 5, 3, 10, 0, 7, 0, null, null),
    };

    /// <summary>
    /// Ronda 28: el boton de RESUMEN del analisis de cargas: a la derecha de la tabla de las losas (que llega a J; K es el margen y el
    /// area de impresion acaba ahi, asi que el boton no sale en la memoria), de L4 a O5, a la altura del titulo «1. LOSAS».
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeCargas(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("SINCRONIZAR CON ETABS", SincronizarCargas, 12, 7.5, 4, 1.5, 15, 0, 5, 18, null, null),
    };

    /// <summary>
    /// La macro de un boton es de CadLink (no esta en el libro, y Excel no la tiene): «CadLinkTrabes.X»,
    /// «CadLinkModos.X», «CadLinkMuros.X»..., tambien con el «[0]!» o el nombre del libro delante.
    /// </summary>
    public static bool EsDeCadLink(string macro)
    {
        var r = macro.Trim();
        var bang = r.LastIndexOf('!');

        if (bang >= 0)
        {
            r = r[(bang + 1)..];
        }

        r = r.Trim('\'', ' ');
        return Codigos.Keys.Any(m => r.StartsWith(m + ".", StringComparison.OrdinalIgnoreCase));
    }

    private static bool TieneHoja(FuentesDelLibro f, string hoja) => f.Hojas.Any(h => string.Equals(h.Trim(), hoja, StringComparison.OrdinalIgnoreCase));

    private static bool TieneModulo(FuentesDelLibro f, string modulo) => f.Modulos.Any(m => string.Equals(m.Nombre, modulo, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Si el codigo declara una funcion o un procedimiento publico con ese nombre (sin Private: en
    /// un modulo normal, sin nada es publico). Un modulo de CadLink solo puede llamar a esos.
    /// </summary>
    private static bool DeclaraPublico(string codigo, string nombre) =>
        Regex.IsMatch(codigo, @"^[ \t]*(?:Public[ \t]+)?(?:Static[ \t]+)?(?:Function|Sub)[ \t]+" + Regex.Escape(nombre) + @"[ \t]*\(",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>Si el codigo declara una funcion o un procedimiento con ese nombre.</summary>
    private static bool Declara(string codigo, string nombre) =>
        Regex.IsMatch(codigo, @"^[ \t]*(?:(?:Public|Private|Friend)[ \t]+)?(?:Static[ \t]+)?(?:Function|Sub)[ \t]+" + Regex.Escape(nombre) + @"[ \t]*\(",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
}
