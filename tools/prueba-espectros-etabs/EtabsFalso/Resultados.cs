// Tambien es parte de la libreria comun de prueba (CSiAPIv1): ver el encabezado de Api.cs.
#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  LO QUE USA LA LECTURA DE FUERZAS (CadLink.Etabs/FuerzasEtabs.cs), EN EL ETABS DE PRUEBA
//
//  Las firmas son las de la API de ETABS (cAnalysisResults, cAnalysisResultsSetup, cAnalyze, cCombo,
//  cLoadCases, cLoadPatterns, cFrameObj, cPropFrame, cPierLabel, cPointObj, cGroup, cGridSys y
//  cSelect, con los nombres y el orden de sus parámetros, y las enumeraciones con sus números),
//  tomadas de los metadatos de la librería de interop de ETABS. Como en ETABS, las clases «w…» las
//  implementan de forma EXPLÍCITA: solo se pueden llamar por la interfaz.
//
//  Las secciones traen sus notas («property notes»: lo que escribe el ingeniero en Define → Section
//  Properties → Frame Sections → Notes) en GetRectangle, GetCircle y GetI, como en ETABS. Las de los
//  demás tipos no tienen aquí con qué leerse: son las «notas que no se pueden leer» de la prueba del
//  libro de trabes.
//
//  Para el libro MODOS DE VIBRACION: los nombres de los nudos y de las barras (GetNameList), las areas
//  (cAreaObj) y los resultados modales en las tablas de ETABS «Modal Participating Mass Ratios» y
//  «Joint Displacements», con sus campos de ETABS (Case, Mode...; UniqueName, StepNumber, Ux...) y
//  solo de los casos pedidos para las tablas (SetLoadCasesSelectedForDisplay).
//
//  ModeloFalsoDeFuerzas guarda el modelo en kgf y cm y lo ENTREGA EN LAS UNIDADES ACTUALES
//  (Simulador.Unidades): así la prueba comprueba que CadLink pide kgf-cm y no recibe kN-m por
//  descuido. Los resultados solo salen de lo que esté seleccionado para la salida (Results.Setup),
//  como en ETABS, y GetCaseStatus da un estado distinto a cada caso, para que se note si alguien los
//  lee todos con el del primero (el error del programa original).
// ============================================================================

public enum eItemTypeElm
{
    ObjectElm = 0,
    Element = 1,
    GroupElm = 2,
    SelectionElm = 3
}

public enum eLoadCaseType
{
    LinearStatic = 1,
    NonlinearStatic = 2,
    Modal = 3,
    ResponseSpectrum = 4,
    LinearHistory = 5,
    NonlinearHistory = 6
}

public enum eLoadPatternType
{
    Dead = 1,
    SuperDead = 2,
    Live = 3,
    ReduceLive = 4,
    Quake = 5,
    Wind = 6,
    Snow = 7,
    Other = 8,
    Rooflive = 11
}

public enum eCNameType
{
    LoadCase = 0,
    LoadCombo = 1
}

public enum eFramePropType
{
    I = 1,
    T = 3,
    Rectangular = 8,
    Circle = 9,
    General = 10,
    SD = 13,
    Concrete_L = 28,
    ConcreteTee = 35
}

public partial interface cAnalysisResults
{
    cAnalysisResultsSetup Setup { get; }

    int FrameForce(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref double[] ObjSta, ref string[] Elm, ref double[] ElmSta,
        ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] P, ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2,
        ref double[] M3);

    int PierForce(ref int NumberResults, ref string[] StoryName, ref string[] PierName, ref string[] LoadCase, ref string[] Location, ref double[] P,
        ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2, ref double[] M3);

    int SpandrelForce(ref int NumberResults, ref string[] StoryName, ref string[] SpandrelName, ref string[] LoadCase, ref string[] Location, ref double[] P,
        ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2, ref double[] M3);

    int JointReact(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase,
        ref string[] StepType, ref double[] StepNum, ref double[] F1, ref double[] F2, ref double[] F3, ref double[] M1, ref double[] M2, ref double[] M3);
}

public interface cAnalysisResultsSetup
{
    int DeselectAllCasesAndCombosForOutput();

    int SetCaseSelectedForOutput(string Name, bool Selected = true);

    int SetComboSelectedForOutput(string Name, bool Selected = true);

    int GetCaseSelectedForOutput(string Name, ref bool Selected);

    int GetComboSelectedForOutput(string Name, ref bool Selected);
}

public partial interface cAnalyze
{
    int GetCaseStatus(ref int NumberItems, ref string[] CaseName, ref int[] Status);
}

public partial interface cCombo
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetTypeOAPI(string name, ref int ComboType);

    int GetCaseList(string Name, ref int NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF);
}

public partial interface cLoadCases
{
    int GetNameList(ref int NumberNames, ref string[] MyName, eLoadCaseType CaseType = 0);

    int GetTypeOAPI(string Name, ref eLoadCaseType CaseType, ref int SubType);
}

public partial interface cLoadPatterns
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetLoadType(string Name, ref eLoadPatternType MyType);

    int GetSelfWTMultiplier(string Name, ref double SelfWTMultiplier);
}

public partial interface cFrameObj
{
    int GetAllFrames(ref int NumberNames, ref string[] MyName, ref string[] PropName, ref string[] StoryName, ref string[] PointName1, ref string[] PointName2,
        ref double[] Point1X, ref double[] Point1Y, ref double[] Point1Z, ref double[] Point2X, ref double[] Point2Y, ref double[] Point2Z, ref double[] Angle,
        ref double[] Offset1X, ref double[] Offset2X, ref double[] Offset1Y, ref double[] Offset2Y, ref double[] Offset1Z, ref double[] Offset2Z,
        ref int[] CardinalPoint, string csys = "Global");

    int GetLabelNameList(ref int NumberNames, ref string[] MyName, ref string[] MyLabel, ref string[] MyStory);

    // Lo que usa LeerFrame del libro de trabes, frame por frame.
    int GetLabelFromName(string Name, ref string Label, ref string Story);

    // Lo que usa el libro MODOS DE VIBRACION (ModModelo.GuardarConectividad).
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetSection(string Name, ref string PropName, ref string SAuto);

    int GetPoints(string Name, ref string Point1, ref string Point2);
}

public partial interface cPropFrame
{
    int GetTypeOAPI(string Name, ref eFramePropType PropType);

    int GetRectangle(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref int Color, ref string Notes, ref string GUID);

    int GetCircle(string Name, ref string FileName, ref string MatProp, ref double T3, ref int Color, ref string Notes, ref string GUID);

    int GetI(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b, ref double Tfb,
        ref int Color, ref string Notes, ref string GUID);
}

/// <summary>Lo seleccionado en ETABS: ObjectType 1 punto, 2 frame, 3 cable, 4 tendon, 5 area, 6 solido, 7 liga.</summary>
public interface cSelect
{
    int GetSelected(ref int NumberItems, ref int[] ObjectType, ref string[] ObjectName);
}

public interface cPierLabel
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetSectionProperties(string Name, ref int NumberStories, ref string[] StoryName, ref double[] AxisAngle, ref int[] NumAreaObjs, ref int[] NumLineObjs,
        ref double[] WidthBot, ref double[] ThicknessBot, ref double[] WidthTop, ref double[] ThicknessTop, ref string[] MatProp, ref double[] CGBotX,
        ref double[] CGBotY, ref double[] CGBotZ, ref double[] CGTopX, ref double[] CGTopY, ref double[] CGTopZ);
}

public partial interface cPointObj
{
    int GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys = "Global");

    int GetNameList(ref int NumberNames, ref string[] MyName);
}

/// <summary>Las areas (muros y losas), para el libro MODOS DE VIBRACION.</summary>
public partial interface cAreaObj
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetPoints(string Name, ref int NumberPoints, ref string[] Point);
}

public interface cGroup
{
    int GetNameList(ref int NumberNames, ref string[] MyName);
}

public interface cGridSys
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetGridSys_2(string Name, ref double Xo, ref double Yo, ref double RZ, ref string GridSysType, ref int NumXLines, ref int NumYLines,
        ref string[] GridLineIDX, ref string[] GridLineIDY, ref double[] OrdinateX, ref double[] OrdinateY, ref bool[] VisibleX, ref bool[] VisibleY,
        ref string[] BubbleLocX, ref string[] BubbleLocY);
}

/// <summary>El modelo de prueba de la lectura de fuerzas: todo en kgf y cm; se entrega en las unidades actuales.</summary>
public static class ModeloFalsoDeFuerzas
{
    public sealed record Barra(
        string Nombre, string Etiqueta, string Piso, string Seccion, string NudoI, string NudoJ, double X1, double Y1, double Z1, double X2, double Y2, double Z2,
        double Angulo = 0, int Cardinal = 10, double OffsetX = 0, double OffsetY = 0);

    /// <summary>Una sección de frame. «Notas»: sus property notes (lo que dice que es: TRABE DE CONCRETO, COLUMNA…).</summary>
    public sealed record SeccionFalsa(string Nombre, eFramePropType Tipo, double T3, double T2, string Material, string Notas = "");

    /// <summary>
    /// Un pier en un piso. «Material», «Areas» y «Lineas»: lo que da GetSectionProperties (los paños y las barras del pier);
    /// «LargoArriba» y «EspesorArriba»: la sección de arriba si no es la de abajo (tools/prueba-macros-etabs/Muros.cs).
    /// </summary>
    public sealed record Pier(string Nombre, string Piso, double Angulo, double Largo, double Espesor, double X, double Y, double ZBase, double ZTope,
        string Material = "CONC", int Areas = 1, int Lineas = 0, double? LargoArriba = null, double? EspesorArriba = null);

    public sealed record Renglon(string Objeto, double Estacion, string Combinacion, string Paso, double P, double V2, double V3, double T, double M2, double M3);

    public sealed record RenglonDePier(string Piso, string Pier, string Combinacion, string Ubicacion, double P, double V2, double V3, double T, double M2, double M3);

    public sealed record Reaccion(string Nudo, string Combinacion, string Paso, double F1, double F2, double F3, double M1, double M2, double M3);

    public sealed record Sistema(string Nombre, double Xo, double Yo, double Rz, string[] IdsX, double[] OrdenadasX, string[] IdsY, double[] OrdenadasY, string Tipo = "Cartesian");

    public static List<(string Nombre, double Elevacion, double Altura)> Pisos { get; } = new();

    public static List<Sistema> Sistemas { get; } = new();

    public static List<Barra> Barras { get; } = new();

    public static List<SeccionFalsa> Secciones { get; } = new();

    public static List<Pier> Piers { get; } = new();

    public static List<(string Nombre, eLoadCaseType Tipo, int Estado)> Casos { get; } = new();

    public static List<(string Nombre, eLoadPatternType Tipo)> Patrones { get; } = new();

    /// <summary>El multiplicador de peso propio de los patrones que lo tienen (ronda 26).</summary>
    public static Dictionary<string, double> PesoPropio { get; } = new(StringComparer.Ordinal);

    /// <summary>Los patrones cuyo GetSelfWTMultiplier no responde (para el aviso, ronda 26).</summary>
    public static HashSet<string> SinPesoPropio { get; } = new(StringComparer.Ordinal);

    public static List<(string Nombre, int Tipo, List<(eCNameType Tipo, string Nombre, double Factor)> Terminos)> Combinaciones { get; } = new();

    public static List<Renglon> Fuerzas { get; } = new();

    public static List<RenglonDePier> FuerzasDePiers { get; } = new();

    /// <summary>Las fuerzas de los spandrels (antepechos de Rev. Muros.Mampo), con la forma de las de los piers.</summary>
    public static List<RenglonDePier> FuerzasDeSpandrels { get; } = new();

    public static List<Reaccion> Reacciones { get; } = new();

    public static Dictionary<string, (double X, double Y, double Z)> Puntos { get; } = new(StringComparer.Ordinal);

    public static List<string> Grupos { get; } = new() { "All" };

    /// <summary>Los frames seleccionados en la ventana de ETABS (SelectObj.GetSelected), por su nombre.</summary>
    public static List<string> Seleccion { get; } = new();

    /// <summary>
    /// Las barras con una lista de selección automática (Auto Select): su sección de análisis y la lista. Como en ETABS,
    /// GetAllFrames da la sección asignada (la lista, la de Barra.Seccion) y GetSection la de análisis, con la lista en SAuto.
    /// </summary>
    public static Dictionary<string, (string Seccion, string Lista)> Automaticas { get; } = new(StringComparer.Ordinal);

    /// <summary>Para probar que quien lee deja las unidades como estaban aunque ETABS falle: GetAllFrames regresa 1.</summary>
    public static bool FallarGetAllFrames { get; set; }

    /// <summary>PointObj.GetCoordCartesian lanza una excepcion, como un COM que deja de contestar.</summary>
    public static bool FallarCoordenadas { get; set; }

    /// <summary>Lo mismo con las fuerzas de los piers: PierForce regresa 1.</summary>
    public static bool FallarPierForce { get; set; }

    /// <summary>Lo seleccionado para la salida (Results.Setup), casos y combinaciones.</summary>
    public static HashSet<string> Seleccionados { get; } = new(StringComparer.Ordinal);

    /// <summary>Cuántas veces se pidió FrameForce con un grupo y con un objeto.</summary>
    public static int FrameForcePorGrupo { get; internal set; }

    public static int FrameForcePorObjeto { get; internal set; }

    /// <summary>Las unidades en que se pidió cada llamada de resultados (para la prueba).</summary>
    public static List<eUnits> UnidadesDeLasLlamadas { get; } = new();

    /// <summary>Un modo de un caso modal, con sus razones de masa participativa.</summary>
    public sealed record ModoFalso(string Caso, int Numero, double Periodo, double UX, double UY, double UZ, double RX, double RY, double RZ);

    /// <summary>El desplazamiento de un nudo en un modo (tal cual: los modos no cambian con las unidades).</summary>
    public sealed record DesplazamientoModal(string Caso, int Modo, string Nudo, double U1, double U2, double U3);

    public const string TablaDeMasas = "Modal Participating Mass Ratios";

    public const string TablaDeDesplazamientos = "Joint Displacements";

    /// <summary>Las areas: nombre y sus nudos, en orden.</summary>
    public static List<(string Nombre, string[] Nudos)> Areas { get; } = new();

    /// <summary>El piso de cada nudo (el campo Story de la tabla de desplazamientos).</summary>
    public static Dictionary<string, string> PisoDeNudo { get; } = new(StringComparer.Ordinal);

    public static List<ModoFalso> Modos { get; } = new();

    public static List<DesplazamientoModal> DesplazamientosModales { get; } = new();

    /// <summary>
    /// Las tablas de resultados modales como las da ETABS: un renglon por modo (o por nudo y modo),
    /// los numeros como texto, solo de los casos pedidos para las tablas. Null si no es una de ellas.
    /// </summary>
    internal static (string[] Campos, string[] Datos)? TablaModal(string clave)
    {
        static string N(double x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        bool Pedido(string caso) => Simulador.CasosParaMostrar is null || Simulador.CasosParaMostrar.Contains(caso, StringComparer.OrdinalIgnoreCase);
        var datos = new List<string>();

        if (clave == TablaDeMasas)
        {
            foreach (var g in Modos.Where(m => Pedido(m.Caso)).GroupBy(m => m.Caso))
            {
                double sx = 0, sy = 0, sz = 0, srx = 0, sry = 0, srz = 0;

                foreach (var m in g.OrderBy(m => m.Numero))
                {
                    (sx, sy, sz, srx, sry, srz) = (sx + m.UX, sy + m.UY, sz + m.UZ, srx + m.RX, sry + m.RY, srz + m.RZ);
                    datos.AddRange(new[] { m.Caso, m.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture), N(m.Periodo), N(m.UX), N(m.UY), N(m.UZ),
                        N(sx), N(sy), N(sz), N(m.RX), N(m.RY), N(m.RZ), N(srx), N(sry), N(srz) });
                }
            }

            return (new[] { "Case", "Mode", "Period", "UX", "UY", "UZ", "SumUX", "SumUY", "SumUZ", "RX", "RY", "RZ", "SumRX", "SumRY", "SumRZ" }, datos.ToArray());
        }

        if (clave == TablaDeDesplazamientos)
        {
            foreach (var d in DesplazamientosModales.Where(d => Pedido(d.Caso)).OrderBy(d => d.Caso).ThenBy(d => d.Modo))
            {
                datos.AddRange(new[] { PisoDeNudo.GetValueOrDefault(d.Nudo, string.Empty), d.Nudo, d.Nudo, d.Caso, "LinModal", "Mode",
                    d.Modo.ToString(System.Globalization.CultureInfo.InvariantCulture), N(d.U1), N(d.U2), N(d.U3), "0", "0", "0" });
            }

            return (new[] { "Story", "Label", "UniqueName", "OutputCase", "CaseType", "StepType", "StepNumber", "Ux", "Uy", "Uz", "Rx", "Ry", "Rz" }, datos.ToArray());
        }

        return null;
    }

    public static void Reiniciar()
    {
        Pisos.Clear();
        Sistemas.Clear();
        Barras.Clear();
        Secciones.Clear();
        Piers.Clear();
        Casos.Clear();
        Patrones.Clear();
        PesoPropio.Clear();
        SinPesoPropio.Clear();
        Combinaciones.Clear();
        Fuerzas.Clear();
        FuerzasDePiers.Clear();
        FuerzasDeSpandrels.Clear();
        Reacciones.Clear();
        Puntos.Clear();
        Grupos.Clear();
        Grupos.Add("All");
        Seleccion.Clear();
        Automaticas.Clear();
        FallarGetAllFrames = false;
        FallarPierForce = false;
        FallarCoordenadas = false;
        Seleccionados.Clear();
        FrameForcePorGrupo = 0;
        FrameForcePorObjeto = 0;
        UnidadesDeLasLlamadas.Clear();
        Areas.Clear();
        PisoDeNudo.Clear();
        Modos.Clear();
        DesplazamientosModales.Clear();
    }

    /// <summary>Lo que vale un kgf en la fuerza de las unidades actuales.</summary>
    internal static double F => Simulador.Unidades switch
    {
        eUnits.lb_in_F or eUnits.lb_ft_F => 2.204622621848776,
        eUnits.kip_in_F or eUnits.kip_ft_F => 0.002204622621848776,
        eUnits.kN_mm_C or eUnits.kN_m_C or eUnits.kN_cm_C => 0.00980665,
        eUnits.N_mm_C or eUnits.N_m_C or eUnits.N_cm_C => 9.80665,
        eUnits.Ton_mm_C or eUnits.Ton_m_C or eUnits.Ton_cm_C => 0.001,
        _ => 1.0
    };

    /// <summary>Lo que vale un cm en la longitud de las unidades actuales.</summary>
    internal static double L => Simulador.Unidades switch
    {
        eUnits.lb_in_F or eUnits.kip_in_F => 1 / 2.54,
        eUnits.lb_ft_F or eUnits.kip_ft_F => 1 / 30.48,
        eUnits.kN_mm_C or eUnits.kgf_mm_C or eUnits.N_mm_C or eUnits.Ton_mm_C => 10.0,
        eUnits.kN_m_C or eUnits.kgf_m_C or eUnits.N_m_C or eUnits.Ton_m_C => 0.01,
        _ => 1.0
    };

    internal static readonly wAnalysisResults Results = new();
    internal static readonly wAnalyze Analyze = new();
    internal static readonly wCombo RespCombo = new();
    internal static readonly wLoadCases LoadCases = new();
    internal static readonly wLoadPatterns LoadPatterns = new();
    internal static readonly wFrameObj FrameObj = new();
    internal static readonly wPropFrame PropFrame = new();
    internal static readonly wPierLabel PierLabel = new();
    internal static readonly wPointObj PointObj = new();
    internal static readonly wGroup GroupDef = new();
    internal static readonly wGridSys GridSys = new();
    internal static readonly wSelect SelectObj = new();
    internal static readonly wAreaObj AreaObj = new();
}

/// <summary>Los objetos del modelo de prueba, para cSapModel (Api.cs).</summary>
internal static class ObjetosDeResultados
{
    internal static cAnalysisResults Results => ModeloFalsoDeFuerzas.Results;
    internal static cAnalyze Analyze => ModeloFalsoDeFuerzas.Analyze;
    internal static cCombo RespCombo => ModeloFalsoDeFuerzas.RespCombo;
    internal static cLoadCases LoadCases => ModeloFalsoDeFuerzas.LoadCases;
    internal static cLoadPatterns LoadPatterns => ModeloFalsoDeFuerzas.LoadPatterns;
    internal static cFrameObj FrameObj => ModeloFalsoDeFuerzas.FrameObj;
    internal static cPropFrame PropFrame => ModeloFalsoDeFuerzas.PropFrame;
    internal static cPierLabel PierLabel => ModeloFalsoDeFuerzas.PierLabel;
    internal static cPointObj PointObj => ModeloFalsoDeFuerzas.PointObj;
    internal static cGroup GroupDef => ModeloFalsoDeFuerzas.GroupDef;
    internal static cGridSys GridSys => ModeloFalsoDeFuerzas.GridSys;
    internal static cSelect SelectObj => ModeloFalsoDeFuerzas.SelectObj;
    internal static cAreaObj AreaObj => ModeloFalsoDeFuerzas.AreaObj;

    /// <summary>GetStories_2 del modelo de prueba: la base aparte y los pisos, en las unidades actuales.</summary>
    internal static int Pisos(ref double BaseElevation, ref int NumberStories, ref string[] StoryNames, ref double[] StoryElevations, ref double[] StoryHeights,
        ref bool[] IsMasterStory, ref string[] SimilarToStory, ref bool[] SpliceAbove, ref double[] SpliceHeight, ref int[] color)
    {
        var p = ModeloFalsoDeFuerzas.Pisos;

        if (p.Count == 0)
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        BaseElevation = 0;
        NumberStories = p.Count;
        StoryNames = p.Select(x => x.Nombre).ToArray();
        StoryElevations = p.Select(x => x.Elevacion * l).ToArray();
        StoryHeights = p.Select(x => x.Altura * l).ToArray();
        IsMasterStory = p.Select(_ => true).ToArray();
        SimilarToStory = p.Select(_ => "None").ToArray();
        SpliceAbove = p.Select(_ => false).ToArray();
        SpliceHeight = p.Select(_ => 0.0).ToArray();
        color = p.Select(_ => 0).ToArray();
        return 0;
    }
}

public partial class wAnalysisResults : cAnalysisResults
{
    private readonly wAnalysisResultsSetup _setup = new();

    cAnalysisResultsSetup cAnalysisResults.Setup => _setup;

    int cAnalysisResults.FrameForce(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref double[] ObjSta, ref string[] Elm,
        ref double[] ElmSta, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] P, ref double[] V2, ref double[] V3,
        ref double[] T, ref double[] M2, ref double[] M3)
    {
        var m = ModeloFalsoDeFuerzas.Fuerzas.Where(r => ModeloFalsoDeFuerzas.Seleccionados.Contains(r.Combinacion));

        if (ItemTypeElm == eItemTypeElm.GroupElm)
        {
            if (!ModeloFalsoDeFuerzas.Grupos.Contains(Name))
            {
                return 1;
            }

            ModeloFalsoDeFuerzas.FrameForcePorGrupo++;
        }
        else if (ItemTypeElm == eItemTypeElm.ObjectElm)
        {
            m = m.Where(r => r.Objeto == Name);
            ModeloFalsoDeFuerzas.FrameForcePorObjeto++;
        }
        else
        {
            return 1;
        }

        ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Add(Simulador.Unidades);
        var lista = m.ToList();
        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        NumberResults = lista.Count;
        Obj = lista.Select(r => r.Objeto).ToArray();
        ObjSta = lista.Select(r => r.Estacion * l).ToArray();
        Elm = Obj.ToArray();
        ElmSta = ObjSta.ToArray();
        LoadCase = lista.Select(r => r.Combinacion).ToArray();
        StepType = lista.Select(r => r.Paso).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        P = lista.Select(r => r.P * f).ToArray();
        V2 = lista.Select(r => r.V2 * f).ToArray();
        V3 = lista.Select(r => r.V3 * f).ToArray();
        T = lista.Select(r => r.T * f * l).ToArray();
        M2 = lista.Select(r => r.M2 * f * l).ToArray();
        M3 = lista.Select(r => r.M3 * f * l).ToArray();
        return 0;
    }

    int cAnalysisResults.PierForce(ref int NumberResults, ref string[] StoryName, ref string[] PierName, ref string[] LoadCase, ref string[] Location,
        ref double[] P, ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2, ref double[] M3)
    {
        if (ModeloFalsoDeFuerzas.FallarPierForce)
        {
            return 1;
        }

        var lista = ModeloFalsoDeFuerzas.FuerzasDePiers.Where(r => ModeloFalsoDeFuerzas.Seleccionados.Contains(r.Combinacion)).ToList();
        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Add(Simulador.Unidades);
        NumberResults = lista.Count;
        StoryName = lista.Select(r => r.Piso).ToArray();
        PierName = lista.Select(r => r.Pier).ToArray();
        LoadCase = lista.Select(r => r.Combinacion).ToArray();
        Location = lista.Select(r => r.Ubicacion).ToArray();
        P = lista.Select(r => r.P * f).ToArray();
        V2 = lista.Select(r => r.V2 * f).ToArray();
        V3 = lista.Select(r => r.V3 * f).ToArray();
        T = lista.Select(r => r.T * f * l).ToArray();
        M2 = lista.Select(r => r.M2 * f * l).ToArray();
        M3 = lista.Select(r => r.M3 * f * l).ToArray();
        return 0;
    }

    int cAnalysisResults.SpandrelForce(ref int NumberResults, ref string[] StoryName, ref string[] SpandrelName, ref string[] LoadCase, ref string[] Location,
        ref double[] P, ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2, ref double[] M3)
    {
        var lista = ModeloFalsoDeFuerzas.FuerzasDeSpandrels.Where(r => ModeloFalsoDeFuerzas.Seleccionados.Contains(r.Combinacion)).ToList();
        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        NumberResults = lista.Count;
        StoryName = lista.Select(r => r.Piso).ToArray();
        SpandrelName = lista.Select(r => r.Pier).ToArray();
        LoadCase = lista.Select(r => r.Combinacion).ToArray();
        Location = lista.Select(r => r.Ubicacion).ToArray();
        P = lista.Select(r => r.P * f).ToArray();
        V2 = lista.Select(r => r.V2 * f).ToArray();
        V3 = lista.Select(r => r.V3 * f).ToArray();
        T = lista.Select(r => r.T * f * l).ToArray();
        M2 = lista.Select(r => r.M2 * f * l).ToArray();
        M3 = lista.Select(r => r.M3 * f * l).ToArray();
        return 0;
    }

    int cAnalysisResults.JointReact(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase,
        ref string[] StepType, ref double[] StepNum, ref double[] F1, ref double[] F2, ref double[] F3, ref double[] M1, ref double[] M2, ref double[] M3)
    {
        var m = ModeloFalsoDeFuerzas.Reacciones.Where(r => ModeloFalsoDeFuerzas.Seleccionados.Contains(r.Combinacion));

        if (ItemTypeElm == eItemTypeElm.GroupElm)
        {
            if (!ModeloFalsoDeFuerzas.Grupos.Contains(Name))
            {
                return 1;
            }
        }
        else
        {
            m = m.Where(r => r.Nudo == Name);
        }

        var lista = m.ToList();
        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        NumberResults = lista.Count;
        Obj = lista.Select(r => r.Nudo).ToArray();
        Elm = Obj.ToArray();
        LoadCase = lista.Select(r => r.Combinacion).ToArray();
        StepType = lista.Select(r => r.Paso).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        F1 = lista.Select(r => r.F1 * f).ToArray();
        F2 = lista.Select(r => r.F2 * f).ToArray();
        F3 = lista.Select(r => r.F3 * f).ToArray();
        M1 = lista.Select(r => r.M1 * f * l).ToArray();
        M2 = lista.Select(r => r.M2 * f * l).ToArray();
        M3 = lista.Select(r => r.M3 * f * l).ToArray();
        return 0;
    }
}

public class wAnalysisResultsSetup : cAnalysisResultsSetup
{
    int cAnalysisResultsSetup.DeselectAllCasesAndCombosForOutput()
    {
        ModeloFalsoDeFuerzas.Seleccionados.Clear();
        return 0;
    }

    int cAnalysisResultsSetup.SetCaseSelectedForOutput(string Name, bool Selected) => Marcar(Name, Selected, ModeloFalsoDeFuerzas.Casos.Any(c => c.Nombre == Name));

    int cAnalysisResultsSetup.SetComboSelectedForOutput(string Name, bool Selected) =>
        Marcar(Name, Selected, ModeloFalsoDeFuerzas.Combinaciones.Any(c => c.Nombre == Name));

    int cAnalysisResultsSetup.GetCaseSelectedForOutput(string Name, ref bool Selected)
    {
        Selected = ModeloFalsoDeFuerzas.Seleccionados.Contains(Name);
        return ModeloFalsoDeFuerzas.Casos.Any(c => c.Nombre == Name) ? 0 : 1;
    }

    int cAnalysisResultsSetup.GetComboSelectedForOutput(string Name, ref bool Selected)
    {
        Selected = ModeloFalsoDeFuerzas.Seleccionados.Contains(Name);
        return ModeloFalsoDeFuerzas.Combinaciones.Any(c => c.Nombre == Name) ? 0 : 1;
    }

    private static int Marcar(string nombre, bool si, bool existe)
    {
        if (!existe)
        {
            return 1;
        }

        if (si)
        {
            ModeloFalsoDeFuerzas.Seleccionados.Add(nombre);
        }
        else
        {
            ModeloFalsoDeFuerzas.Seleccionados.Remove(nombre);
        }

        return 0;
    }
}

public partial class wAnalyze : cAnalyze
{
    int cAnalyze.GetCaseStatus(ref int NumberItems, ref string[] CaseName, ref int[] Status)
    {
        // Como ETABS: todos los casos, cada uno con su estado (1 sin correr … 4 terminado).
        NumberItems = ModeloFalsoDeFuerzas.Casos.Count;
        CaseName = ModeloFalsoDeFuerzas.Casos.Select(c => c.Nombre).ToArray();
        Status = ModeloFalsoDeFuerzas.Casos.Select(c => c.Estado).ToArray();
        return 0;
    }
}

public partial class wCombo : cCombo
{
    int cCombo.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Combinaciones.Select(c => c.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cCombo.GetTypeOAPI(string name, ref int ComboType)
    {
        var c = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(x => x.Nombre == name);

        if (c.Nombre is null)
        {
            return 1;
        }

        ComboType = c.Tipo;
        return 0;
    }

    int cCombo.GetCaseList(string Name, ref int NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF)
    {
        var c = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(x => x.Nombre == Name);

        if (c.Nombre is null)
        {
            return 1;
        }

        NumberItems = c.Terminos.Count;
        CNameType = c.Terminos.Select(t => t.Tipo).ToArray();
        CName = c.Terminos.Select(t => t.Nombre).ToArray();
        SF = c.Terminos.Select(t => t.Factor).ToArray();
        return 0;
    }
}

public partial class wLoadCases : cLoadCases
{
    int cLoadCases.GetNameList(ref int NumberNames, ref string[] MyName, eLoadCaseType CaseType)
    {
        MyName = ModeloFalsoDeFuerzas.Casos.Where(c => CaseType == 0 || c.Tipo == CaseType).Select(c => c.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cLoadCases.GetTypeOAPI(string Name, ref eLoadCaseType CaseType, ref int SubType)
    {
        var c = ModeloFalsoDeFuerzas.Casos.FirstOrDefault(x => x.Nombre == Name);

        if (c.Nombre is null)
        {
            return 1;
        }

        CaseType = c.Tipo;
        SubType = 0;
        return 0;
    }
}

public partial class wLoadPatterns : cLoadPatterns
{
    int cLoadPatterns.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Patrones.Select(p => p.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cLoadPatterns.GetLoadType(string Name, ref eLoadPatternType MyType)
    {
        var p = ModeloFalsoDeFuerzas.Patrones.FirstOrDefault(x => x.Nombre == Name);

        if (p.Nombre is null)
        {
            return 1;
        }

        MyType = p.Tipo;
        return 0;
    }

    int cLoadPatterns.GetSelfWTMultiplier(string Name, ref double SelfWTMultiplier)
    {
        // Ronda 26: el multiplicador de peso propio de cada patron (el de «Define Load Patterns»); sin dato, 0.
        if (!ModeloFalsoDeFuerzas.Patrones.Any(x => x.Nombre == Name) || ModeloFalsoDeFuerzas.SinPesoPropio.Contains(Name))
        {
            return 1;
        }

        SelfWTMultiplier = ModeloFalsoDeFuerzas.PesoPropio.TryGetValue(Name, out var m) ? m : 0;
        return 0;
    }
}

public partial class wFrameObj : cFrameObj
{
    int cFrameObj.GetAllFrames(ref int NumberNames, ref string[] MyName, ref string[] PropName, ref string[] StoryName, ref string[] PointName1,
        ref string[] PointName2, ref double[] Point1X, ref double[] Point1Y, ref double[] Point1Z, ref double[] Point2X, ref double[] Point2Y,
        ref double[] Point2Z, ref double[] Angle, ref double[] Offset1X, ref double[] Offset2X, ref double[] Offset1Y, ref double[] Offset2Y,
        ref double[] Offset1Z, ref double[] Offset2Z, ref int[] CardinalPoint, string csys)
    {
        if (ModeloFalsoDeFuerzas.FallarGetAllFrames)
        {
            return 1;
        }

        var b = ModeloFalsoDeFuerzas.Barras;
        var l = ModeloFalsoDeFuerzas.L;
        NumberNames = b.Count;
        MyName = b.Select(x => x.Nombre).ToArray();
        PropName = b.Select(x => x.Seccion).ToArray();
        StoryName = b.Select(x => x.Piso).ToArray();
        PointName1 = b.Select(x => x.NudoI).ToArray();
        PointName2 = b.Select(x => x.NudoJ).ToArray();
        Point1X = b.Select(x => x.X1 * l).ToArray();
        Point1Y = b.Select(x => x.Y1 * l).ToArray();
        Point1Z = b.Select(x => x.Z1 * l).ToArray();
        Point2X = b.Select(x => x.X2 * l).ToArray();
        Point2Y = b.Select(x => x.Y2 * l).ToArray();
        Point2Z = b.Select(x => x.Z2 * l).ToArray();
        Angle = b.Select(x => x.Angulo).ToArray();
        Offset1X = b.Select(x => x.OffsetX * l).ToArray();
        Offset2X = Offset1X.ToArray();
        Offset1Y = b.Select(x => x.OffsetY * l).ToArray();
        Offset2Y = Offset1Y.ToArray();
        Offset1Z = b.Select(_ => 0.0).ToArray();
        Offset2Z = Offset1Z.ToArray();
        CardinalPoint = b.Select(x => x.Cardinal).ToArray();
        return 0;
    }

    int cFrameObj.GetLabelNameList(ref int NumberNames, ref string[] MyName, ref string[] MyLabel, ref string[] MyStory)
    {
        var b = ModeloFalsoDeFuerzas.Barras;
        NumberNames = b.Count;
        MyName = b.Select(x => x.Nombre).ToArray();
        MyLabel = b.Select(x => x.Etiqueta).ToArray();
        MyStory = b.Select(x => x.Piso).ToArray();
        return 0;
    }

    int cFrameObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Barras.Select(x => x.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cFrameObj.GetLabelFromName(string Name, ref string Label, ref string Story)
    {
        var b = ModeloFalsoDeFuerzas.Barras.FirstOrDefault(x => x.Nombre == Name);

        if (b is null)
        {
            return 1;
        }

        (Label, Story) = (b.Etiqueta, b.Piso);
        return 0;
    }

    int cFrameObj.GetSection(string Name, ref string PropName, ref string SAuto)
    {
        var b = ModeloFalsoDeFuerzas.Barras.FirstOrDefault(x => x.Nombre == Name);

        if (b is null)
        {
            return 1;
        }

        (PropName, SAuto) = ModeloFalsoDeFuerzas.Automaticas.TryGetValue(Name, out var auto) ? (auto.Seccion, auto.Lista) : (b.Seccion, string.Empty);
        return 0;
    }

    int cFrameObj.GetPoints(string Name, ref string Point1, ref string Point2)
    {
        var b = ModeloFalsoDeFuerzas.Barras.FirstOrDefault(x => x.Nombre == Name);

        if (b is null)
        {
            return 1;
        }

        (Point1, Point2) = (b.NudoI, b.NudoJ);
        return 0;
    }
}

public class wSelect : cSelect
{
    int cSelect.GetSelected(ref int NumberItems, ref int[] ObjectType, ref string[] ObjectName)
    {
        ObjectName = ModeloFalsoDeFuerzas.Seleccion.ToArray();

        // Como en ETABS: 2 = frame, 5 = área (las losas de AsignarLoadSet del libro de cargas).
        ObjectType = ObjectName.Select(n => ModeloFalsoDeFuerzas.Areas.Any(a => a.Nombre == n) ? 5 : 2).ToArray();
        NumberItems = ObjectName.Length;
        return 0;
    }
}

public partial class wPropFrame : cPropFrame
{
    int cPropFrame.GetTypeOAPI(string Name, ref eFramePropType PropType)
    {
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name);

        if (s is null)
        {
            return 1;
        }

        PropType = s.Tipo;
        return 0;
    }

    int cPropFrame.GetRectangle(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref int Color, ref string Notes, ref string GUID)
    {
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name && x.Tipo == eFramePropType.Rectangular);

        if (s is null)
        {
            return 1;
        }

        MatProp = s.Material;
        T3 = s.T3 * ModeloFalsoDeFuerzas.L;
        T2 = s.T2 * ModeloFalsoDeFuerzas.L;
        Notes = s.Notas;
        return 0;
    }

    int cPropFrame.GetCircle(string Name, ref string FileName, ref string MatProp, ref double T3, ref int Color, ref string Notes, ref string GUID)
    {
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name && x.Tipo == eFramePropType.Circle);

        if (s is null)
        {
            return 1;
        }

        MatProp = s.Material;
        T3 = s.T3 * ModeloFalsoDeFuerzas.L;
        Notes = s.Notas;
        return 0;
    }

    int cPropFrame.GetI(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b,
        ref double Tfb, ref int Color, ref string Notes, ref string GUID)
    {
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name && x.Tipo == eFramePropType.I);

        if (s is null)
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        MatProp = s.Material;
        (T3, T2, T2b) = (s.T3 * l, s.T2 * l, s.T2 * l);
        (Tf, Tw, Tfb) = (1.1 * l, 0.6 * l, 1.1 * l);
        Notes = s.Notas;
        return 0;
    }
}

public class wPierLabel : cPierLabel
{
    int cPierLabel.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Piers.Select(p => p.Nombre).Distinct().ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cPierLabel.GetSectionProperties(string Name, ref int NumberStories, ref string[] StoryName, ref double[] AxisAngle, ref int[] NumAreaObjs,
        ref int[] NumLineObjs, ref double[] WidthBot, ref double[] ThicknessBot, ref double[] WidthTop, ref double[] ThicknessTop, ref string[] MatProp,
        ref double[] CGBotX, ref double[] CGBotY, ref double[] CGBotZ, ref double[] CGTopX, ref double[] CGTopY, ref double[] CGTopZ)
    {
        var p = ModeloFalsoDeFuerzas.Piers.Where(x => x.Nombre == Name).ToList();

        if (p.Count == 0)
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        NumberStories = p.Count;
        StoryName = p.Select(x => x.Piso).ToArray();
        AxisAngle = p.Select(x => x.Angulo).ToArray();
        NumAreaObjs = p.Select(x => x.Areas).ToArray();
        NumLineObjs = p.Select(x => x.Lineas).ToArray();
        WidthBot = p.Select(x => x.Largo * l).ToArray();
        ThicknessBot = p.Select(x => x.Espesor * l).ToArray();
        WidthTop = p.Select(x => (x.LargoArriba ?? x.Largo) * l).ToArray();
        ThicknessTop = p.Select(x => (x.EspesorArriba ?? x.Espesor) * l).ToArray();
        MatProp = p.Select(x => x.Material).ToArray();
        CGBotX = p.Select(x => x.X * l).ToArray();
        CGBotY = p.Select(x => x.Y * l).ToArray();
        CGBotZ = p.Select(x => x.ZBase * l).ToArray();
        CGTopX = CGBotX.ToArray();
        CGTopY = CGBotY.ToArray();
        CGTopZ = p.Select(x => x.ZTope * l).ToArray();
        return 0;
    }
}

public partial class wPointObj : cPointObj
{
    int cPointObj.GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys)
    {
        // Un ETABS cuya API truena a la mitad de la lectura (tools/prueba-macros-etabs, desplazamientos).
        if (ModeloFalsoDeFuerzas.FallarCoordenadas)
        {
            throw new InvalidOperationException("COM target does not implement IDispatch");
        }

        // Como en ETABS, los extremos de cada barra son nudos del modelo: si no se dio el punto
        // aparte, tiene las coordenadas del extremo de la barra que llega a el.
        if (!ModeloFalsoDeFuerzas.Puntos.TryGetValue(Name, out var p))
        {
            var b = ModeloFalsoDeFuerzas.Barras.FirstOrDefault(x => x.NudoI == Name || x.NudoJ == Name);

            if (b is null)
            {
                return 1;
            }

            p = b.NudoI == Name ? (b.X1, b.Y1, b.Z1) : (b.X2, b.Y2, b.Z2);
        }

        var l = ModeloFalsoDeFuerzas.L;
        (X, Y, Z) = (p.X * l, p.Y * l, p.Z * l);
        return 0;
    }

    int cPointObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        // Como ETABS: todos los nudos del modelo, en el orden en que se crearon.
        MyName = ModeloFalsoDeFuerzas.Puntos.Keys.ToArray();
        NumberNames = MyName.Length;
        return 0;
    }
}

public partial class wAreaObj : cAreaObj
{
    int cAreaObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Areas.Select(a => a.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cAreaObj.GetPoints(string Name, ref int NumberPoints, ref string[] Point)
    {
        var a = ModeloFalsoDeFuerzas.Areas.FirstOrDefault(x => x.Nombre == Name);

        if (a.Nombre is null)
        {
            return 1;
        }

        Point = a.Nudos.ToArray();
        NumberPoints = Point.Length;
        return 0;
    }
}

public class wGroup : cGroup
{
    int cGroup.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Grupos.ToArray();
        NumberNames = MyName.Length;
        return 0;
    }
}

public class wGridSys : cGridSys
{
    int cGridSys.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.Sistemas.Select(s => s.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cGridSys.GetGridSys_2(string Name, ref double Xo, ref double Yo, ref double RZ, ref string GridSysType, ref int NumXLines, ref int NumYLines,
        ref string[] GridLineIDX, ref string[] GridLineIDY, ref double[] OrdinateX, ref double[] OrdinateY, ref bool[] VisibleX, ref bool[] VisibleY,
        ref string[] BubbleLocX, ref string[] BubbleLocY)
    {
        var s = ModeloFalsoDeFuerzas.Sistemas.FirstOrDefault(x => x.Nombre == Name);

        if (s is null)
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (Xo, Yo, RZ, GridSysType) = (s.Xo * l, s.Yo * l, s.Rz, s.Tipo);
        NumXLines = s.IdsX.Length;
        NumYLines = s.IdsY.Length;
        GridLineIDX = s.IdsX.ToArray();
        GridLineIDY = s.IdsY.ToArray();
        OrdinateX = s.OrdenadasX.Select(x => x * l).ToArray();
        OrdinateY = s.OrdenadasY.Select(y => y * l).ToArray();
        VisibleX = s.IdsX.Select(_ => true).ToArray();
        VisibleY = s.IdsY.Select(_ => true).ToArray();
        BubbleLocX = s.IdsX.Select(_ => "End").ToArray();
        BubbleLocY = s.IdsY.Select(_ => "Start").ToArray();
        return 0;
    }
}
