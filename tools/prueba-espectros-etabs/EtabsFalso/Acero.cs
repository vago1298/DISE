namespace ETABSv1;

// ============================================================================
//  EL ACERO EN EL ETABS DE PRUEBA: ORIENTACIÓN DE DISEÑO DE LAS BARRAS, PROPIEDADES Y MATERIAL DE LAS
//  SECCIONES, MODIFICADORES Y DESPLAZAMIENTOS DE LOS NUDOS
//
//  Lo que leen «1. LEER VIGAS SELECCIONADAS EN ETABS» del libro Conexiones de Acero (su módulo
//  ETABS_Vigas) y los botones de CadLink de ese libro (CadLinkAcero.bas): la orientación de diseño de
//  cada barra (FrameObj.GetDesignOrientation: columna, viga o contraviento, como la decide ETABS por la
//  geometría), los modificadores de la barra y de su sección (GetModifiers: 8 factores, el sexto es el
//  de I33 y el octavo el del peso), el material de la sección (PropFrame.GetMaterial), sus propiedades
//  (PropFrame.GetSectProps), el módulo de elasticidad y el peso volumétrico del material
//  (PropMaterial.GetMPIsotropic y GetWeightAndMass) y el desplazamiento de los nudos (Results.JointDispl).
//  Las firmas son las de la API de ETABS (nombres, orden y ByRef de los parámetros, y los números de
//  las enumeraciones), como en Api.cs, Resultados.cs y Muros.cs; las clases las implementan de forma
//  EXPLÍCITA.
//
//  Como en ETABS, todo sale en las unidades actuales (Simulador.Unidades): las propiedades guardadas
//  en cm y kgf se convierten (A en L², I en L⁴, S y Z en L³, E en F/L², el peso volumétrico en F/L³ y
//  los desplazamientos en L), y los desplazamientos solo salen de los casos y combinaciones
//  seleccionados para la salida (Results.Setup). El tipo del material (acero, concreto) es el de
//  ModeloFalsoDeMuros.Materiales (cPropMaterial.GetMaterial, en Muros.cs).
//
//  Como Muros.cs, es parte del ETABS de prueba (ETABSv1) y no de la librería común de prueba
//  (CsiApiFalso, que compila solo Api.cs y Resultados.cs). No escribe el prefijo del espacio de nombres
//  en ningún lado.
// ============================================================================

/// <summary>La orientación de diseño de una barra (FrameObj.GetDesignOrientation), con los números de ETABS.</summary>
public enum eFrameDesignOrientation
{
    Column = 1,
    Beam = 2,
    Brace = 3,
    Null = 4,
    Other = 6
}

public partial interface cFrameObj
{
    int GetDesignOrientation(string Name, ref eFrameDesignOrientation DesignOrientation);

    int GetModifiers(string Name, ref double[] Value);
}

public partial interface cPropFrame
{
    int GetMaterial(string Name, ref string MatProp);

    int GetModifiers(string Name, ref double[] Value);

    int GetSectProps(string Name, ref double Area, ref double As2, ref double As3, ref double Torsion, ref double I22, ref double I33, ref double S22, ref double S33,
        ref double Z22, ref double Z33, ref double R22, ref double R33);
}

public partial interface cPropMaterial
{
    int GetMPIsotropic(string Name, ref double E, ref double U, ref double A, ref double G, double Temp = 0);

    int GetWeightAndMass(string Name, ref double W, ref double M, double Temp = 0);
}

public partial interface cAnalysisResults
{
    int JointDispl(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase, ref string[] StepType,
        ref double[] StepNum, ref double[] U1, ref double[] U2, ref double[] U3, ref double[] R1, ref double[] R2, ref double[] R3);
}

/// <summary>Las propiedades de las secciones de acero, los materiales, los modificadores y los desplazamientos de los nudos del modelo de prueba.</summary>
public static class ModeloFalsoDeAcero
{
    /// <summary>Lo que da GetSectProps de una sección, en cm (A y As en cm², I y J en cm⁴, S y Z en cm³; los radios de giro salen de A e I).</summary>
    public sealed record PropiedadesDeSeccion(double Area, double I33, double I22, double S33, double S22, double Z33, double Z22, double J, double As2, double As3);

    /// <summary>Un material isótropo: E y G en kgf/cm², Poisson, coeficiente térmico y peso volumétrico en kgf/cm³.</summary>
    public sealed record Isotropo(double E, double U, double G, double PesoVolumetrico, double Termico = 1.17e-5);

    /// <summary>El desplazamiento de un nudo en un caso o combinación (cm y rad).</summary>
    public sealed record Desplazamiento(string Nudo, string Combinacion, string Paso, double U1, double U2, double U3, double R1 = 0, double R2 = 0, double R3 = 0);

    public static Dictionary<string, PropiedadesDeSeccion> Secciones { get; } = new(StringComparer.Ordinal);

    public static Dictionary<string, Isotropo> Materiales { get; } = new(StringComparer.Ordinal);

    /// <summary>Los modificadores de cada barra y de cada sección (los que no están, todos 1).</summary>
    public static Dictionary<string, double[]> ModificadoresDeBarras { get; } = new(StringComparer.Ordinal);

    public static Dictionary<string, double[]> ModificadoresDeSecciones { get; } = new(StringComparer.Ordinal);

    /// <summary>La orientación de una barra si no es la de su geometría (la que decide ETABS: vertical columna, horizontal viga, inclinada contraviento).</summary>
    public static Dictionary<string, eFrameDesignOrientation> Orientaciones { get; } = new(StringComparer.Ordinal);

    public static List<Desplazamiento> Desplazamientos { get; } = new();

    /// <summary>Para probar la otra vía: GetDesignOrientation regresa 1 (quien lee decide por la geometría).</summary>
    public static bool FallarGetDesignOrientation { get; set; }

    /// <summary>Cuántas veces se pidió cada cosa (para la prueba: lo que se pregunta una vez por sección o por nudo).</summary>
    public static int LlamadasDeOrientacion { get; internal set; }

    public static int LlamadasDePropiedades { get; internal set; }

    public static int LlamadasDeDesplazamientos { get; internal set; }

    /// <summary>JointDispl da todos los nudos con el grupo «All» (GroupElm), como ETABS; por omision no (ver JointDispl).</summary>
    public static bool DesplazamientosPorGrupo { get; set; }

    /// <summary>JointDispl lanza una excepcion, como un COM que no contesta.</summary>
    public static bool FallarJointDispl { get; set; }

    internal static readonly double[] Unos = { 1, 1, 1, 1, 1, 1, 1, 1 };

    public static void Reiniciar()
    {
        Secciones.Clear();
        Materiales.Clear();
        ModificadoresDeBarras.Clear();
        ModificadoresDeSecciones.Clear();
        Orientaciones.Clear();
        Desplazamientos.Clear();
        FallarGetDesignOrientation = false;
        LlamadasDeOrientacion = 0;
        LlamadasDePropiedades = 0;
        LlamadasDeDesplazamientos = 0;
        DesplazamientosPorGrupo = false;
        FallarJointDispl = false;
    }

    /// <summary>La orientación que le da ETABS a una barra por su geometría.</summary>
    internal static eFrameDesignOrientation PorGeometria(ModeloFalsoDeFuerzas.Barra b)
    {
        var (dx, dy, dz) = (b.X2 - b.X1, b.Y2 - b.Y1, b.Z2 - b.Z1);
        var horizontal = Math.Sqrt((dx * dx) + (dy * dy));

        if (horizontal < 1e-6 && Math.Abs(dz) < 1e-6)
        {
            return eFrameDesignOrientation.Null;
        }

        return Math.Abs(dz) < 1e-6 ? eFrameDesignOrientation.Beam : horizontal < 1e-6 ? eFrameDesignOrientation.Column : eFrameDesignOrientation.Brace;
    }
}

public partial class wFrameObj
{
    int cFrameObj.GetDesignOrientation(string Name, ref eFrameDesignOrientation DesignOrientation)
    {
        ModeloFalsoDeAcero.LlamadasDeOrientacion++;
        var b = ModeloFalsoDeFuerzas.Barras.FirstOrDefault(x => x.Nombre == Name);

        if (b is null || ModeloFalsoDeAcero.FallarGetDesignOrientation)
        {
            return 1;
        }

        DesignOrientation = ModeloFalsoDeAcero.Orientaciones.TryGetValue(Name, out var o) ? o : ModeloFalsoDeAcero.PorGeometria(b);
        return 0;
    }

    int cFrameObj.GetModifiers(string Name, ref double[] Value)
    {
        if (ModeloFalsoDeFuerzas.Barras.All(x => x.Nombre != Name))
        {
            return 1;
        }

        Value = (ModeloFalsoDeAcero.ModificadoresDeBarras.TryGetValue(Name, out var m) ? m : ModeloFalsoDeAcero.Unos).ToArray();
        return 0;
    }
}

public partial class wPropFrame
{
    int cPropFrame.GetMaterial(string Name, ref string MatProp)
    {
        var s = ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(x => x.Nombre == Name);

        if (s is null)
        {
            return 1;
        }

        MatProp = s.Material;
        return 0;
    }

    int cPropFrame.GetModifiers(string Name, ref double[] Value)
    {
        if (ModeloFalsoDeFuerzas.Secciones.All(x => x.Nombre != Name))
        {
            return 1;
        }

        Value = (ModeloFalsoDeAcero.ModificadoresDeSecciones.TryGetValue(Name, out var m) ? m : ModeloFalsoDeAcero.Unos).ToArray();
        return 0;
    }

    int cPropFrame.GetSectProps(string Name, ref double Area, ref double As2, ref double As3, ref double Torsion, ref double I22, ref double I33, ref double S22,
        ref double S33, ref double Z22, ref double Z33, ref double R22, ref double R33)
    {
        ModeloFalsoDeAcero.LlamadasDePropiedades++;

        if (!ModeloFalsoDeAcero.Secciones.TryGetValue(Name, out var p))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (Area, As2, As3) = (p.Area * l * l, p.As2 * l * l, p.As3 * l * l);
        (Torsion, I22, I33) = (p.J * l * l * l * l, p.I22 * l * l * l * l, p.I33 * l * l * l * l);
        (S22, S33, Z22, Z33) = (p.S22 * l * l * l, p.S33 * l * l * l, p.Z22 * l * l * l, p.Z33 * l * l * l);
        (R22, R33) = (Math.Sqrt(p.I22 / p.Area) * l, Math.Sqrt(p.I33 / p.Area) * l);
        return 0;
    }
}

public partial class wPropMaterial
{
    int cPropMaterial.GetMPIsotropic(string Name, ref double E, ref double U, ref double A, ref double G, double Temp)
    {
        if (!ModeloFalsoDeAcero.Materiales.TryGetValue(Name, out var m))
        {
            return 1;
        }

        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        (E, U, A, G) = (m.E * f / (l * l), m.U, m.Termico, m.G * f / (l * l));
        return 0;
    }

    int cPropMaterial.GetWeightAndMass(string Name, ref double W, ref double M, double Temp)
    {
        if (!ModeloFalsoDeAcero.Materiales.TryGetValue(Name, out var m))
        {
            return 1;
        }

        // Peso por volumen en F/L³ y masa por volumen (peso entre g, con g en L/s²).
        var (f, l) = (ModeloFalsoDeFuerzas.F, ModeloFalsoDeFuerzas.L);
        W = m.PesoVolumetrico * f / (l * l * l);
        M = W / (980.665 * l);
        return 0;
    }
}

public partial class wAnalysisResults
{
    int cAnalysisResults.JointDispl(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] LoadCase,
        ref string[] StepType, ref double[] StepNum, ref double[] U1, ref double[] U2, ref double[] U3, ref double[] R1, ref double[] R2, ref double[] R3)
    {
        // Un ETABS que truena al pedirle los resultados (el «COM target does not implement IDispatch» de la ronda 21).
        if (ModeloFalsoDeAcero.FallarJointDispl)
        {
            throw new InvalidOperationException("COM target does not implement IDispatch");
        }

        // Por el grupo «All» (GroupElm) solo si la prueba lo pide (DesplazamientosPorGrupo): las macros del libro de sismo lo piden
        // primero y, sin el, van nudo por nudo, que es lo que siempre han probado.
        var porGrupo = ItemTypeElm == eItemTypeElm.GroupElm && ModeloFalsoDeAcero.DesplazamientosPorGrupo && Name == "All";

        if (ItemTypeElm != eItemTypeElm.ObjectElm && !porGrupo)
        {
            return 1;
        }

        ModeloFalsoDeAcero.LlamadasDeDesplazamientos++;
        ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Add(Simulador.Unidades);
        var lista = ModeloFalsoDeAcero.Desplazamientos.Where(d => (porGrupo || d.Nudo == Name) && ModeloFalsoDeFuerzas.Seleccionados.Contains(d.Combinacion)).ToList();
        var l = ModeloFalsoDeFuerzas.L;
        NumberResults = lista.Count;
        Obj = lista.Select(d => d.Nudo).ToArray();
        Elm = Obj.ToArray();
        LoadCase = lista.Select(d => d.Combinacion).ToArray();
        StepType = lista.Select(d => d.Paso).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        U1 = lista.Select(d => d.U1 * l).ToArray();
        U2 = lista.Select(d => d.U2 * l).ToArray();
        U3 = lista.Select(d => d.U3 * l).ToArray();
        R1 = lista.Select(d => d.R1).ToArray();
        R2 = lista.Select(d => d.R2).ToArray();
        R3 = lista.Select(d => d.R3).ToArray();
        return 0;
    }
}
