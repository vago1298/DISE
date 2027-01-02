namespace SAP2000v1;

// ============================================================================
//  LAS VIGAS DE ACERO EN EL SAP2000 DE PRUEBA (ver SAP2000v1.csproj)
//
//  Lo que lee «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO» de CadLink (CadLinkAcero.bas) con un SapModel de
//  SAP2000: la sección de cada barra (FrameObj.GetSection) y sus modificadores (GetModifiers), los apoyos
//  de los nudos (PointObj.GetRestraint), la forma, el material, los datos de una I, las propiedades y los
//  modificadores de cada sección (PropFrame.GetTypeOAPI, GetMaterial, GetISection, GetSectProps,
//  GetModifiers), el tipo, E y el peso volumétrico de cada material (PropMaterial.GetMaterial,
//  GetMPIsotropic, GetWeightAndMass), las combinaciones (RespCombo.GetNameList), lo seleccionado para la
//  salida (Results.Setup) y los resultados (Results.FrameForce y JointDispl). Las firmas son las de la API
//  de SAP2000 (SAP2000v1, la de la ayuda de SAP2000 27.1 y la de la librería de interop): nombres, orden y
//  ByRef de los parámetros, opcionales y los números de las enumeraciones, que son los mismos de ETABS.
//
//  Lo que NO tiene, porque la API de SAP2000 no lo tiene: FrameObj.GetAllFrames, GetLabelNameList,
//  GetLabelFromName y GetDesignOrientation (son de ETABS). Si CadLink los pidiera con SAP2000, la prueba lo
//  vería: el intérprete daría el error 438.
//
//  El modelo lo pone la prueba en ModeloSapDeAcero, en kgf y cm (los nudos, en SimuladorSap, en metros), y
//  sale en las unidades actuales (SimuladorSap.Unidades), como en SAP2000. Los resultados salen solo de lo
//  seleccionado para la salida.
// ============================================================================

public enum eFramePropType
{
    I = 1,
    Channel = 2,
    T = 3,
    Angle = 4,
    DblAngle = 5,
    Box = 6,
    Pipe = 7,
    Rectangular = 8,
    Circle = 9,
    General = 10,
    DbChannel = 11,
    Auto = 12,
    SD = 13
}

public enum eMatType
{
    Steel = 1,
    Concrete = 2,
    NoDesign = 3,
    Aluminum = 4,
    ColdFormed = 5,
    Rebar = 6,
    Tendon = 7
}

public enum eItemTypeElm
{
    ObjectElm = 0,
    Element = 1,
    GroupElm = 2,
    SelectionElm = 3
}

public partial interface cSapModel
{
    cPropFrame PropFrame { get; }

    cPropMaterial PropMaterial { get; }

    cCombo RespCombo { get; }

    cAnalysisResults Results { get; }
}

public partial interface cFrameObj
{
    int GetSection(string Name, ref string PropName, ref string SAuto);

    int GetModifiers(string Name, ref double[] Value);
}

public partial interface cPointObj
{
    int GetRestraint(string Name, ref bool[] Value);
}

public partial interface cPropFrame
{
    int GetTypeOAPI(string Name, ref eFramePropType PropType);

    int GetMaterial(string Name, ref string MatProp);

    int GetISection(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b,
        ref double Tfb, ref int Color, ref string Notes, ref string GUID);

    int GetSectProps(string Name, ref double Area, ref double As2, ref double As3, ref double Torsion, ref double I22, ref double I33, ref double S22, ref double S33,
        ref double Z22, ref double Z33, ref double R22, ref double R33);

    int GetModifiers(string Name, ref double[] Value);
}

public interface cPropMaterial
{
    int GetMaterial(string Name, ref eMatType MatType, ref int Color, ref string Notes, ref string GUID);

    int GetMPIsotropic(string Name, ref double E, ref double U, ref double A, ref double G, double Temp = 0);

    int GetWeightAndMass(string Name, ref double W, ref double M, double Temp = 0);
}

public partial interface cCombo
{
    int GetNameList(ref int NumberNames, ref string[] MyName);
}

public partial interface cAnalysisResults
{
    cAnalysisResultsSetup Setup { get; }

    int FrameForce(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref double[] ObjSta, ref string[] Elm, ref double[] ElmSta,
        ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] P, ref double[] V2, ref double[] V3, ref double[] T, ref double[] M2,
        ref double[] M3);

    int JointDispl(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase, ref string[] StepType,
        ref double[] StepNum, ref double[] U1, ref double[] U2, ref double[] U3, ref double[] R1, ref double[] R2, ref double[] R3);
}

public interface cAnalysisResultsSetup
{
    int DeselectAllCasesAndCombosForOutput();

    int SetCaseSelectedForOutput(string Name, bool Selected = true);

    int SetComboSelectedForOutput(string Name, bool Selected = true);

    int GetCaseSelectedForOutput(string Name, ref bool Selected);

    int GetComboSelectedForOutput(string Name, ref bool Selected);
}

/// <summary>El modelo de acero del SAP2000 de prueba: todo en kgf y cm; sale en las unidades actuales.</summary>
public static class ModeloSapDeAcero
{
    /// <summary>Una sección: su tipo, material, notas, peralte y ancho (cm), área (cm²) e I33 (cm⁴).</summary>
    public sealed record Seccion(string Nombre, eFramePropType Tipo, string Material, string Notas, double T3, double T2, double Area, double I33);

    /// <summary>Un material: su tipo, E (kgf/cm²) y peso volumétrico (kgf/cm³).</summary>
    public sealed record Material(string Nombre, eMatType Tipo, double E, double PesoVolumetrico);

    /// <summary>Un renglón de FrameForce de una barra (kgf y kgf·cm; la estación en cm).</summary>
    public sealed record Renglon(string Barra, double Estacion, string Combinacion, string Paso, double P, double V2, double M3);

    /// <summary>El desplazamiento vertical de un nudo en una combinación (cm).</summary>
    public sealed record Desplazamiento(string Nudo, string Combinacion, double U3);

    /// <summary>El desplazamiento completo de un nudo en un caso o combinación (cm y rad) con su paso («Max», «Min» o vacío).</summary>
    public sealed record DesplazamientoCompleto(string Nudo, string Combinacion, string Paso, double U1, double U2, double U3, double R3);

    /// <summary>Los de los casos de DESPLAZAMIENTOS HORIZONTALES; con alguno, JointDispl da estos (y no Desplazamientos).</summary>
    public static List<DesplazamientoCompleto> DesplazamientosCompletos { get; } = new();

    /// <summary>JointDispl da todos los nudos con el grupo «All» (GroupElm); por omision no.</summary>
    public static bool DesplazamientosPorGrupo { get; set; }

    public static List<Seccion> Secciones { get; } = new();

    public static List<Material> Materiales { get; } = new();

    /// <summary>La sección de cada barra (la de análisis) y, si tiene, su lista de selección automática.</summary>
    public static Dictionary<string, (string Seccion, string Lista)> SeccionDeBarra { get; } = new(StringComparer.Ordinal);

    public static Dictionary<string, double[]> ModificadoresDeBarras { get; } = new(StringComparer.Ordinal);

    public static Dictionary<string, double[]> ModificadoresDeSecciones { get; } = new(StringComparer.Ordinal);

    /// <summary>Los nudos con alguna restricción (un apoyo), con sus seis restricciones.</summary>
    public static Dictionary<string, bool[]> Apoyos { get; } = new(StringComparer.Ordinal);

    public static List<string> Combinaciones { get; } = new();

    public static List<Renglon> Fuerzas { get; } = new();

    public static List<Desplazamiento> Desplazamientos { get; } = new();

    /// <summary>Lo seleccionado para la salida (Results.Setup), casos y combinaciones.</summary>
    public static HashSet<string> Seleccionados { get; } = new(StringComparer.Ordinal);

    /// <summary>Las unidades en que se pidió cada resultado y cada coordenada (para la prueba).</summary>
    public static List<eUnits> UnidadesDeLasLlamadas { get; } = new();

    /// <summary>Para probar la otra vía del material de una I: PropFrame.GetMaterial regresa 1.</summary>
    public static bool FallarGetMaterial { get; set; }

    public static int LlamadasDeGetISection { get; internal set; }

    public static int LlamadasDeGetRestraint { get; internal set; }

    internal static readonly double[] Unos = { 1, 1, 1, 1, 1, 1, 1, 1 };

    public static void Reiniciar()
    {
        Secciones.Clear();
        Materiales.Clear();
        SeccionDeBarra.Clear();
        ModificadoresDeBarras.Clear();
        ModificadoresDeSecciones.Clear();
        Apoyos.Clear();
        Combinaciones.Clear();
        Fuerzas.Clear();
        Desplazamientos.Clear();
        DesplazamientosCompletos.Clear();
        DesplazamientosPorGrupo = false;
        Seleccionados.Clear();
        UnidadesDeLasLlamadas.Clear();
        FallarGetMaterial = false;
        LlamadasDeGetISection = 0;
        LlamadasDeGetRestraint = 0;
    }

    /// <summary>Lo que vale un kgf en la fuerza de las unidades actuales.</summary>
    internal static double F => SimuladorSap.Unidades switch
    {
        eUnits.lb_in_F or eUnits.lb_ft_F => 2.204622621848776,
        eUnits.kip_in_F or eUnits.kip_ft_F => 0.002204622621848776,
        eUnits.kN_mm_C or eUnits.kN_m_C or eUnits.kN_cm_C => 0.00980665,
        eUnits.N_mm_C or eUnits.N_m_C or eUnits.N_cm_C => 9.80665,
        eUnits.Ton_mm_C or eUnits.Ton_m_C or eUnits.Ton_cm_C => 0.001,
        _ => 1.0
    };

    /// <summary>Lo que vale un cm en la longitud de las unidades actuales.</summary>
    internal static double L => SimuladorSap.M / 100;
}

public partial class wSapModel
{
    private readonly wPropFrame _propFrame = new();
    private readonly wPropMaterial _propMaterial = new();
    private readonly wCombo _combos = new();
    private readonly wAnalysisResults _resultados = new();

    cPropFrame cSapModel.PropFrame => _propFrame;

    cPropMaterial cSapModel.PropMaterial => _propMaterial;

    cCombo cSapModel.RespCombo => _combos;

    cAnalysisResults cSapModel.Results => _resultados;
}

public partial class wFrameObj
{
    int cFrameObj.GetSection(string Name, ref string PropName, ref string SAuto)
    {
        if (!ModeloSapDeAcero.SeccionDeBarra.TryGetValue(Name, out var s))
        {
            return 1;
        }

        (PropName, SAuto) = (s.Seccion, s.Lista);
        return 0;
    }

    int cFrameObj.GetModifiers(string Name, ref double[] Value)
    {
        if (SimuladorSap.Barras.All(b => b.Nombre != Name))
        {
            return 1;
        }

        Value = (ModeloSapDeAcero.ModificadoresDeBarras.TryGetValue(Name, out var m) ? m : ModeloSapDeAcero.Unos).ToArray();
        return 0;
    }
}

public partial class wPointObj
{
    int cPointObj.GetRestraint(string Name, ref bool[] Value)
    {
        ModeloSapDeAcero.LlamadasDeGetRestraint++;

        if (SimuladorSap.Nudos.All(n => n.Nombre != Name))
        {
            return 1;
        }

        Value = (ModeloSapDeAcero.Apoyos.TryGetValue(Name, out var r) ? r : new bool[6]).ToArray();
        return 0;
    }
}

public partial class wPropFrame : cPropFrame
{
    private static ModeloSapDeAcero.Seccion? Buscar(string nombre) => ModeloSapDeAcero.Secciones.FirstOrDefault(s => s.Nombre == nombre);

    int cPropFrame.GetTypeOAPI(string Name, ref eFramePropType PropType)
    {
        if (Buscar(Name) is not { } s)
        {
            return 1;
        }

        PropType = s.Tipo;
        return 0;
    }

    int cPropFrame.GetMaterial(string Name, ref string MatProp)
    {
        if (ModeloSapDeAcero.FallarGetMaterial || Buscar(Name) is not { } s || s.Tipo == eFramePropType.Auto)
        {
            return 1;
        }

        MatProp = s.Material;
        return 0;
    }

    int cPropFrame.GetISection(string Name, ref string FileName, ref string MatProp, ref double T3, ref double T2, ref double Tf, ref double Tw, ref double T2b,
        ref double Tfb, ref int Color, ref string Notes, ref string GUID)
    {
        ModeloSapDeAcero.LlamadasDeGetISection++;

        if (Buscar(Name) is not { Tipo: eFramePropType.I } s)
        {
            return 1;
        }

        var l = ModeloSapDeAcero.L;
        FileName = "AISC16.xml";
        MatProp = s.Material;
        (T3, T2, T2b) = (s.T3 * l, s.T2 * l, s.T2 * l);
        (Tf, Tw, Tfb) = (1.1 * l, 0.6 * l, 1.1 * l);
        Notes = s.Notas;
        GUID = string.Empty;
        return 0;
    }

    int cPropFrame.GetSectProps(string Name, ref double Area, ref double As2, ref double As3, ref double Torsion, ref double I22, ref double I33, ref double S22,
        ref double S33, ref double Z22, ref double Z33, ref double R22, ref double R33)
    {
        if (Buscar(Name) is not { } s || s.Area <= 0)
        {
            return 1;
        }

        var l = ModeloSapDeAcero.L;
        (Area, As2, As3) = (s.Area * l * l, 0.5 * s.Area * l * l, 0.4 * s.Area * l * l);
        (I33, I22, Torsion) = (s.I33 * l * l * l * l, s.I33 / 10 * l * l * l * l, s.Area / 20 * l * l * l * l);
        (S33, S22) = (2 * s.I33 / s.T3 * l * l * l, s.I33 / 5 / s.T2 * l * l * l);
        (Z33, Z22) = (1.12 * 2 * s.I33 / s.T3 * l * l * l, 1.5 * s.I33 / 5 / s.T2 * l * l * l);
        (R33, R22) = (Math.Sqrt(s.I33 / s.Area) * l, Math.Sqrt(s.I33 / 10 / s.Area) * l);
        return 0;
    }

    int cPropFrame.GetModifiers(string Name, ref double[] Value)
    {
        if (Buscar(Name) is null)
        {
            return 1;
        }

        Value = (ModeloSapDeAcero.ModificadoresDeSecciones.TryGetValue(Name, out var m) ? m : ModeloSapDeAcero.Unos).ToArray();
        return 0;
    }
}

public class wPropMaterial : cPropMaterial
{
    int cPropMaterial.GetMaterial(string Name, ref eMatType MatType, ref int Color, ref string Notes, ref string GUID)
    {
        if (ModeloSapDeAcero.Materiales.FirstOrDefault(m => m.Nombre == Name) is not { } m)
        {
            return 1;
        }

        MatType = m.Tipo;
        Notes = string.Empty;
        GUID = string.Empty;
        return 0;
    }

    int cPropMaterial.GetMPIsotropic(string Name, ref double E, ref double U, ref double A, ref double G, double Temp)
    {
        if (ModeloSapDeAcero.Materiales.FirstOrDefault(m => m.Nombre == Name) is not { } m)
        {
            return 1;
        }

        var (f, l) = (ModeloSapDeAcero.F, ModeloSapDeAcero.L);
        (E, U, A, G) = (m.E * f / (l * l), 0.3, 1.17e-5, m.E / 2.6 * f / (l * l));
        return 0;
    }

    int cPropMaterial.GetWeightAndMass(string Name, ref double W, ref double M, double Temp)
    {
        if (ModeloSapDeAcero.Materiales.FirstOrDefault(m => m.Nombre == Name) is not { } m)
        {
            return 1;
        }

        var (f, l) = (ModeloSapDeAcero.F, ModeloSapDeAcero.L);
        W = m.PesoVolumetrico * f / (l * l * l);
        M = W / (980.665 * l);
        return 0;
    }
}

public partial class wCombo : cCombo
{
    int cCombo.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloSapDeAcero.Combinaciones.ToArray();
        NumberNames = MyName.Length;
        return 0;
    }
}

public partial class wAnalysisResults : cAnalysisResults
{
    private readonly wAnalysisResultsSetup _setup = new();

    cAnalysisResultsSetup cAnalysisResults.Setup => _setup;

    int cAnalysisResults.FrameForce(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref double[] ObjSta, ref string[] Elm,
        ref double[] ElmSta, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] P, ref double[] V2, ref double[] V3, ref double[] T,
        ref double[] M2, ref double[] M3)
    {
        if (ItemTypeElm != eItemTypeElm.ObjectElm || SimuladorSap.Barras.All(b => b.Nombre != Name))
        {
            return 1;
        }

        ModeloSapDeAcero.UnidadesDeLasLlamadas.Add(SimuladorSap.Unidades);
        var lista = ModeloSapDeAcero.Fuerzas.Where(r => r.Barra == Name && ModeloSapDeAcero.Seleccionados.Contains(r.Combinacion)).ToList();
        var (f, l) = (ModeloSapDeAcero.F, ModeloSapDeAcero.L);
        NumberResults = lista.Count;
        Obj = lista.Select(r => r.Barra).ToArray();
        ObjSta = lista.Select(r => r.Estacion * l).ToArray();
        Elm = Obj.ToArray();
        ElmSta = ObjSta.ToArray();
        LoadCase = lista.Select(r => r.Combinacion).ToArray();
        StepType = lista.Select(r => r.Paso).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        P = lista.Select(r => r.P * f).ToArray();
        V2 = lista.Select(r => r.V2 * f).ToArray();
        V3 = lista.Select(_ => 0.0).ToArray();
        T = V3.ToArray();
        M2 = V3.ToArray();
        M3 = lista.Select(r => r.M3 * f * l).ToArray();
        return 0;
    }

    int cAnalysisResults.JointDispl(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase,
        ref string[] StepType, ref double[] StepNum, ref double[] U1, ref double[] U2, ref double[] U3, ref double[] R1, ref double[] R2, ref double[] R3)
    {
        var porGrupo = ItemTypeElm == eItemTypeElm.GroupElm && Name == "All" && ModeloSapDeAcero.DesplazamientosPorGrupo;

        if ((ItemTypeElm != eItemTypeElm.ObjectElm || SimuladorSap.Nudos.All(n => n.Nombre != Name)) && !porGrupo)
        {
            return 1;
        }

        ModeloSapDeAcero.UnidadesDeLasLlamadas.Add(SimuladorSap.Unidades);
        var l = ModeloSapDeAcero.L;

        // Los desplazamientos completos (U1 a R3, con su paso: los de los casos de DESPLAZAMIENTOS HORIZONTALES).
        if (ModeloSapDeAcero.DesplazamientosCompletos.Count > 0)
        {
            var c = ModeloSapDeAcero.DesplazamientosCompletos.Where(d => (porGrupo || d.Nudo == Name) && ModeloSapDeAcero.Seleccionados.Contains(d.Combinacion)).ToList();
            NumberResults = c.Count;
            Obj = c.Select(d => d.Nudo).ToArray();
            Elm = Obj.ToArray();
            LoadCase = c.Select(d => d.Combinacion).ToArray();
            StepType = c.Select(d => d.Paso).ToArray();
            StepNum = c.Select(_ => 0.0).ToArray();
            U1 = c.Select(d => d.U1 * l).ToArray();
            U2 = c.Select(d => d.U2 * l).ToArray();
            U3 = c.Select(d => d.U3 * l).ToArray();
            R1 = c.Select(_ => 0.0).ToArray();
            R2 = R1.ToArray();
            R3 = c.Select(d => d.R3).ToArray();
            return 0;
        }

        var lista = ModeloSapDeAcero.Desplazamientos.Where(d => d.Nudo == Name && ModeloSapDeAcero.Seleccionados.Contains(d.Combinacion)).ToList();
        NumberResults = lista.Count;
        Obj = lista.Select(d => d.Nudo).ToArray();
        Elm = Obj.ToArray();
        LoadCase = lista.Select(d => d.Combinacion).ToArray();
        StepType = lista.Select(_ => string.Empty).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        U3 = lista.Select(d => d.U3 * l).ToArray();
        U1 = U3.Select(_ => 0.0).ToArray();
        U2 = U1.ToArray();
        R1 = U1.ToArray();
        R2 = U1.ToArray();
        R3 = U1.ToArray();
        return 0;
    }
}

public class wAnalysisResultsSetup : cAnalysisResultsSetup
{
    int cAnalysisResultsSetup.DeselectAllCasesAndCombosForOutput()
    {
        ModeloSapDeAcero.Seleccionados.Clear();
        return 0;
    }

    int cAnalysisResultsSetup.SetCaseSelectedForOutput(string Name, bool Selected) =>
        Marcar(Name, Selected, SimuladorSap.Casos.Any(c => c.Nombre == Name));

    int cAnalysisResultsSetup.SetComboSelectedForOutput(string Name, bool Selected) =>
        Marcar(Name, Selected, ModeloSapDeAcero.Combinaciones.Contains(Name));

    int cAnalysisResultsSetup.GetCaseSelectedForOutput(string Name, ref bool Selected)
    {
        if (SimuladorSap.Casos.All(c => c.Nombre != Name))
        {
            return 1;
        }

        Selected = ModeloSapDeAcero.Seleccionados.Contains(Name);
        return 0;
    }

    int cAnalysisResultsSetup.GetComboSelectedForOutput(string Name, ref bool Selected)
    {
        if (!ModeloSapDeAcero.Combinaciones.Contains(Name))
        {
            return 1;
        }

        Selected = ModeloSapDeAcero.Seleccionados.Contains(Name);
        return 0;
    }

    private static int Marcar(string nombre, bool marcar, bool existe)
    {
        if (!existe)
        {
            return 1;
        }

        if (marcar)
        {
            ModeloSapDeAcero.Seleccionados.Add(nombre);
        }
        else
        {
            ModeloSapDeAcero.Seleccionados.Remove(nombre);
        }

        return 0;
    }
}
