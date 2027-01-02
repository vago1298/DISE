namespace SAP2000v1;

// ============================================================================
//  LAS LOSAS EN EL SAP2000 DE PRUEBA (RONDA 27)
//
//  Lo que usa CadLinkLosas.bas («Leer de SAP2000»), con las firmas de la API de SAP2000: AreaObj.GetProperty,
//  AreaObj.GetLoadUniform (por patrón, en las unidades actuales, dirección 10 = gravedad) y PropArea.GetShell_1 (el espesor).
//  SAP2000 no tiene pisos ni Shell Uniform Load Sets: CadLink agrupa las losas por su elevación y toma las cargas por patrón.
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

    public static void Reiniciar()
    {
        Propiedades.Clear();
        Espesores.Clear();
        Cargas.Clear();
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
        return 0;
    }
}

public partial class wSapModel
{
    private readonly wPropArea _propArea = new();

    cPropArea cSapModel.PropArea => _propArea;
}
