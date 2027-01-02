namespace SAP2000v1;

// ============================================================================
//  LAS LOSAS EN EL SAP2000 DE PRUEBA (RONDA 27)
//
//  Lo que usa CadLinkLosas.bas («Leer de SAP2000»), con las firmas de la API de SAP2000: AreaObj.GetProperty,
//  AreaObj.GetLoadUniform (por patrón, en las unidades actuales, dirección 10 = gravedad) y PropArea.GetShell_1 (el espesor).
//  SAP2000 no tiene pisos ni Shell Uniform Load Sets: CadLink agrupa las losas por su elevación y toma las cargas por patrón.
//
//  Ronda 28: las notas de la propiedad (GetShell_1, «notes»: Notas), la combinación de CadLink (RespCombo.Add, Delete, SetCaseList),
//  Analyze.RunAnalysis (bloquea el modelo), Results.AreaForceShell (Σ SF × el campo de cada caso en una malla de Malla × Malla sobre el
//  rectángulo del área, en los ejes locales de Angulos), AreaObj.GetLocalAxes y PointElm.GetCoordCartesian.
// ============================================================================

public enum eItemType
{
    Objects = 0,
    Group = 1,
    SelectedObjects = 2,
}

public enum eShellType
{
    ShellThin = 1,
    ShellThick = 2,
    Plate = 3,
    Membrane = 4,
}

public partial interface cAreaObj
{
    int GetProperty(string Name, ref string PropName);

    int GetLoadUniform(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadPat, ref string[] CSys, ref int[] Dir, ref double[] Value,
        eItemType ItemType = eItemType.Objects);
}

public interface cPropArea
{
    int GetShell_1(string Name, ref int ShellType, ref bool IncludeDrillingDOF, ref string MatProp, ref double MatAng, ref double Thickness, ref double Bending,
        ref int color, ref string notes, ref string GUID);
}

public partial interface cSapModel
{
    cPropArea PropArea { get; }
}

/// <summary>Las propiedades y las cargas de las áreas del SAP2000 de prueba (espesores en m, cargas en kgf/m²).</summary>
public static class SimuladorSapDeLosas
{
    /// <summary>La propiedad de cada área.</summary>
    public static Dictionary<string, string> Propiedades { get; } = new(StringComparer.Ordinal);

    /// <summary>El espesor de cada propiedad, m.</summary>
    public static Dictionary<string, double> Espesores { get; } = new(StringComparer.Ordinal);

    /// <summary>Las cargas uniformes: área, patrón, dirección (10 gravedad, 6 Z global) y valor en kgf/m² con el signo de la API.</summary>
    public static List<(string Area, string Patron, int Dir, double Valor)> Cargas { get; } = new();

    /// <summary>Ronda 28: las notas de cada propiedad (GetShell_1).</summary>
    public static Dictionary<string, string> Notas { get; } = new(StringComparer.Ordinal);

    /// <summary>Ronda 28: el campo de momentos de un área en un caso, (x, y) en m → (Mxx, Myy, Mxy) en kgf·m/m, ejes globales.</summary>
    public static Dictionary<(string Area, string Caso), Func<double, double, (double Mxx, double Myy, double Mxy)>> CamposDeMomento { get; } = new();

    /// <summary>Ronda 28: el ángulo del eje local 1 de cada área sobre X, grados.</summary>
    public static Dictionary<string, double> Angulos { get; } = new(StringComparer.Ordinal);

    public static int Malla { get; set; } = 6;

    /// <summary>Cuántas veces se corrió el análisis.</summary>
    public static int Analisis { get; set; }

    public static List<string> Llamadas { get; } = new();

    internal static Dictionary<string, (double X, double Y, double Z)> NudosDeMalla { get; } = new(StringComparer.Ordinal);

    public static void Reiniciar()
    {
        Propiedades.Clear();
        Espesores.Clear();
        Cargas.Clear();
        Notas.Clear();
        CamposDeMomento.Clear();
        Angulos.Clear();
        Malla = 6;
        Analisis = 0;
        Llamadas.Clear();
        NudosDeMalla.Clear();
    }

    /// <summary>Lo que vale un kgf en la fuerza de las unidades actuales.</summary>
    internal static double F => SimuladorSap.Unidades switch
    {
        eUnits.lb_in_F or eUnits.lb_ft_F => 2.204622621848776,
        eUnits.kip_in_F or eUnits.kip_ft_F => 0.002204622621848776,
        eUnits.kN_mm_C or eUnits.kN_m_C or eUnits.kN_cm_C => 0.00980665,
        eUnits.N_mm_C or eUnits.N_m_C or eUnits.N_cm_C => 9.80665,
        eUnits.Ton_mm_C or eUnits.Ton_m_C or eUnits.Ton_cm_C => 0.001,
        _ => 1.0,
    };
}

public partial class wAreaObj
{
    int cAreaObj.GetProperty(string Name, ref string PropName)
    {
        if (!SimuladorSapDeLosas.Propiedades.TryGetValue(Name, out var p))
        {
            return 1;
        }

        PropName = p;
        return 0;
    }

    int cAreaObj.GetLoadUniform(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadPat, ref string[] CSys, ref int[] Dir, ref double[] Value,
        eItemType ItemType)
    {
        if (!SimuladorSap.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        var c = SimuladorSapDeLosas.Cargas.Where(x => x.Area == Name).ToList();
        var m = SimuladorSap.M;
        NumberItems = c.Count;
        AreaName = c.Select(x => x.Area).ToArray();
        LoadPat = c.Select(x => x.Patron).ToArray();
        CSys = c.Select(_ => "GLOBAL").ToArray();
        Dir = c.Select(x => x.Dir).ToArray();
        Value = c.Select(x => x.Valor * SimuladorSapDeLosas.F / (m * m)).ToArray();
        return 0;
    }
}

public class wPropArea : cPropArea
{
    int cPropArea.GetShell_1(string Name, ref int ShellType, ref bool IncludeDrillingDOF, ref string MatProp, ref double MatAng, ref double Thickness, ref double Bending,
        ref int color, ref string notes, ref string GUID)
    {
        if (!SimuladorSapDeLosas.Espesores.TryGetValue(Name, out var e))
        {
            return 1;
        }

        (ShellType, MatProp, Thickness, Bending) = (1, "4000Psi", e * SimuladorSap.M, e * SimuladorSap.M);
        notes = SimuladorSapDeLosas.Notas.TryGetValue(Name, out var n) ? n : string.Empty;
        return 0;
    }
}

public partial class wSapModel
{
    private readonly wPropArea _propArea = new();

    cPropArea cSapModel.PropArea => _propArea;
}

// ---------------------------------------------------------------------------------------------- ronda 28

public partial interface cCombo
{
    int Add(string Name, int ComboType);

    int Delete(string Name);

    int SetCaseList(string Name, ref eCNameType CNameType, string CName, double SF);
}

public partial interface cAnalysisResults
{
    int AreaForceShell(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] PointElm, ref string[] LoadCase,
        ref string[] StepType, ref double[] StepNum, ref double[] F11, ref double[] F22, ref double[] F12, ref double[] FMax, ref double[] FMin, ref double[] FAngle,
        ref double[] FVM, ref double[] M11, ref double[] M22, ref double[] M12, ref double[] MMax, ref double[] MMin, ref double[] MAngle, ref double[] V13,
        ref double[] V23, ref double[] VMax, ref double[] VAngle);
}

public partial interface cAreaObj
{
    int GetLocalAxes(string Name, ref double Ang, ref bool Advanced);
}

public interface cAnalyze
{
    int RunAnalysis();
}

public interface cPointElm
{
    int GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys = "Global");
}

public partial interface cSapModel
{
    cAnalyze Analyze { get; }

    cPointElm PointElm { get; }
}

public class wAnalyze : cAnalyze
{
    int cAnalyze.RunAnalysis()
    {
        SimuladorSapDeLosas.Analisis++;
        SimuladorSapDeLosas.Llamadas.Add("Analyze.RunAnalysis");
        SimuladorSap.Bloqueado = true;
        return 0;
    }
}

public class wPointElm : cPointElm
{
    int cPointElm.GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys)
    {
        if (!SimuladorSapDeLosas.NudosDeMalla.TryGetValue(Name, out var p))
        {
            return 1;
        }

        var m = SimuladorSap.M;
        (X, Y, Z) = (p.X * m, p.Y * m, p.Z * m);
        return 0;
    }
}

public partial class wSapModel
{
    private readonly wAnalyze _analyze = new();
    private readonly wPointElm _pointElm = new();

    cAnalyze cSapModel.Analyze => _analyze;

    cPointElm cSapModel.PointElm => _pointElm;
}

public partial class wCombo
{
    int cCombo.Add(string Name, int ComboType)
    {
        SimuladorSapDeLosas.Llamadas.Add($"RespCombo.Add({Name}, {ComboType})");

        if (SimuladorSapDeCargas.Combinaciones.ContainsKey(Name) || ModeloSapDeAcero.Combinaciones.Contains(Name))
        {
            return 1;
        }

        SimuladorSapDeCargas.Combinaciones[Name] = (ComboType, new List<(eCNameType Tipo, string Nombre, double Factor)>());
        ModeloSapDeAcero.Combinaciones.Add(Name);
        return 0;
    }

    int cCombo.Delete(string Name)
    {
        SimuladorSapDeLosas.Llamadas.Add($"RespCombo.Delete({Name})");
        var habia = SimuladorSapDeCargas.Combinaciones.Remove(Name);
        return ModeloSapDeAcero.Combinaciones.Remove(Name) || habia ? 0 : 1;
    }

    int cCombo.SetCaseList(string Name, ref eCNameType CNameType, string CName, double SF)
    {
        SimuladorSapDeLosas.Llamadas.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"RespCombo.SetCaseList({Name}, {CName}, {SF})"));

        if (!SimuladorSapDeCargas.Combinaciones.TryGetValue(Name, out var c) || SimuladorSapDeCargas.Patrones.All(p => p.Nombre != CName))
        {
            return 1;
        }

        var nombre = CName;
        c.Terminos.RemoveAll(t => t.Nombre == nombre);
        c.Terminos.Add((CNameType, nombre, SF));
        return 0;
    }
}

public partial class wAreaObj
{
    int cAreaObj.GetLocalAxes(string Name, ref double Ang, ref bool Advanced)
    {
        if (!SimuladorSap.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        Ang = SimuladorSapDeLosas.Angulos.TryGetValue(Name, out var g) ? g : 0;
        Advanced = false;
        return 0;
    }
}

public partial class wAnalysisResults
{
    int cAnalysisResults.AreaForceShell(string Name, eItemTypeElm ItemTypeElm, ref int NumberResults, ref string[] Obj, ref string[] Elm, ref string[] PointElm,
        ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] F11, ref double[] F22, ref double[] F12, ref double[] FMax, ref double[] FMin,
        ref double[] FAngle, ref double[] FVM, ref double[] M11, ref double[] M22, ref double[] M12, ref double[] MMax, ref double[] MMin, ref double[] MAngle,
        ref double[] V13, ref double[] V23, ref double[] VMax, ref double[] VAngle)
    {
        SimuladorSapDeLosas.Llamadas.Add("Results.AreaForceShell(" + Name + ")");
        var area = SimuladorSap.Areas.FirstOrDefault(a => a.Nombre == Name);

        if (area.Nombre is null || !SimuladorSap.Bloqueado)
        {
            return 1;
        }

        var vs = area.Nudos.Select(n => SimuladorSap.Nudos.FirstOrDefault(x => x.Nombre == n)).Where(x => x.Nombre is not null).ToList();

        if (vs.Count < 3)
        {
            return 1;
        }

        var combos = SimuladorSapDeCargas.Combinaciones.Where(kv => ModeloSapDeAcero.Seleccionados.Contains(kv.Key)).ToList();
        var (x0, x1, y0, y1, z) = (vs.Min(p => p.X), vs.Max(p => p.X), vs.Min(p => p.Y), vs.Max(p => p.Y), vs.Average(p => p.Z));
        var ang = (SimuladorSapDeLosas.Angulos.TryGetValue(Name, out var g) ? g : 0) * Math.PI / 180;
        var (c, s) = (Math.Cos(ang), Math.Sin(ang));
        var n = SimuladorSapDeLosas.Malla;
        var f = SimuladorSapDeLosas.F;
        var res = new List<(string Combo, string Punto, double M11, double M22, double M12)>();

        foreach (var (nombre, combo) in combos)
        {
            for (var i = 0; i <= n; i++)
            {
                for (var j = 0; j <= n; j++)
                {
                    var (x, y) = (x0 + ((x1 - x0) * i / n), y0 + ((y1 - y0) * j / n));
                    var punto = $"~{Name}-{i}-{j}";
                    SimuladorSapDeLosas.NudosDeMalla[punto] = (x, y, z);
                    double mxx = 0, myy = 0, mxy = 0;

                    foreach (var t in combo.Terminos)
                    {
                        if (SimuladorSapDeLosas.CamposDeMomento.TryGetValue((Name, t.Nombre), out var campo))
                        {
                            var m = campo(x, y);
                            (mxx, myy, mxy) = (mxx + (t.Factor * m.Mxx), myy + (t.Factor * m.Myy), mxy + (t.Factor * m.Mxy));
                        }
                    }

                    var m11 = (c * c * mxx) + (2 * c * s * mxy) + (s * s * myy);
                    var m22 = (s * s * mxx) - (2 * c * s * mxy) + (c * c * myy);
                    var m12 = (-c * s * mxx) + (c * s * myy) + (((c * c) - (s * s)) * mxy);
                    res.Add((nombre, punto, m11 * f, m22 * f, m12 * f));
                }
            }
        }

        NumberResults = res.Count;
        Obj = res.Select(_ => Name).ToArray();
        Elm = res.Select(_ => Name).ToArray();
        PointElm = res.Select(r => r.Punto).ToArray();
        LoadCase = res.Select(r => r.Combo).ToArray();
        StepType = res.Select(_ => string.Empty).ToArray();
        StepNum = res.Select(_ => 0.0).ToArray();
        var ceros = res.Select(_ => 0.0).ToArray();
        (F11, F22, F12, FMax, FMin, FAngle, FVM) = (ceros, ceros, ceros, ceros, ceros, ceros, ceros);
        M11 = res.Select(r => r.M11).ToArray();
        M22 = res.Select(r => r.M22).ToArray();
        M12 = res.Select(r => r.M12).ToArray();
        (MMax, MMin, MAngle, V13, V23, VMax, VAngle) = (ceros, ceros, ceros, ceros, ceros, ceros, ceros);
        return 0;
    }
}
