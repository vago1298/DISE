namespace SAP2000v1;

// ============================================================================
//  LOS PATRONES DE CARGA, LOS TIPOS DE LOS CASOS Y LOS TERMINOS DE LAS COMBINACIONES EN EL SAP2000 DE PRUEBA (RONDA 26)
//
//  Lo que lee CadLink.Etabs/CargasCsi.cs para 2.1.2 de la memoria, con las firmas de la API de SAP2000:
//    cLoadPatterns.GetNameList(ref NumberNames, ref MyName), GetLoadType(Name, ref eLoadPatternType MyType),
//    GetSelfWTMultiplier(Name, ref SelfWTMultiplier); cLoadCases.GetTypeOAPI(Name, ref eLoadCaseType CaseType, ref int SubType);
//    cCombo.GetTypeOAPI(name, ref int ComboType) y GetCaseList(Name, ref NumberItems, ref eCNameType[] CNameType, ref string[] CName,
//    ref double[] SF).
//  Los datos los pone la prueba en SimuladorSapDeCargas.
// ============================================================================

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
}

public enum eCNameType
{
    LoadCase = 0,
    LoadCombo = 1,
}

public interface cLoadPatterns
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetLoadType(string Name, ref eLoadPatternType MyType);

    int GetSelfWTMultiplier(string Name, ref double SelfWTMultiplier);
}

public partial interface cSapModel
{
    cLoadPatterns LoadPatterns { get; }
}

public partial interface cLoadCases
{
    int GetTypeOAPI(string Name, ref eLoadCaseType CaseType, ref int SubType);
}

public partial interface cCombo
{
    int GetTypeOAPI(string name, ref int ComboType);

    int GetCaseList(string Name, ref int NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF);
}

/// <summary>Lo que la prueba pone para 2.1.2.</summary>
public static class SimuladorSapDeCargas
{
    public static List<(string Nombre, eLoadPatternType Tipo, double PesoPropio)> Patrones { get; } = new();

    public static Dictionary<string, (int Tipo, List<(eCNameType Tipo, string Nombre, double Factor)> Terminos)> Combinaciones { get; } = new(StringComparer.Ordinal);

    public static void Reiniciar()
    {
        Patrones.Clear();
        Combinaciones.Clear();
    }
}

public class wLoadPatterns : cLoadPatterns
{
    int cLoadPatterns.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = SimuladorSapDeCargas.Patrones.Select(p => p.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cLoadPatterns.GetLoadType(string Name, ref eLoadPatternType MyType)
    {
        var p = SimuladorSapDeCargas.Patrones.FirstOrDefault(x => x.Nombre == Name);

        if (p.Nombre is null)
        {
            return 1;
        }

        MyType = p.Tipo;
        return 0;
    }

    int cLoadPatterns.GetSelfWTMultiplier(string Name, ref double SelfWTMultiplier)
    {
        var p = SimuladorSapDeCargas.Patrones.FirstOrDefault(x => x.Nombre == Name);

        if (p.Nombre is null)
        {
            return 1;
        }

        SelfWTMultiplier = p.PesoPropio;
        return 0;
    }
}

public partial class wSapModel
{
    private readonly wLoadPatterns _patrones = new();

    cLoadPatterns cSapModel.LoadPatterns => _patrones;
}

public partial class wLoadCases
{
    int cLoadCases.GetTypeOAPI(string Name, ref eLoadCaseType CaseType, ref int SubType)
    {
        var c = SimuladorSap.Casos.FirstOrDefault(x => x.Nombre == Name);

        if (c.Nombre is null)
        {
            return 1;
        }

        CaseType = c.Tipo;
        SubType = c.Tipo == eLoadCaseType.Modal ? 1 : 0;
        return 0;
    }
}

public partial class wCombo
{
    int cCombo.GetTypeOAPI(string name, ref int ComboType)
    {
        if (!SimuladorSapDeCargas.Combinaciones.TryGetValue(name, out var c))
        {
            return 1;
        }

        ComboType = c.Tipo;
        return 0;
    }

    int cCombo.GetCaseList(string Name, ref int NumberItems, ref eCNameType[] CNameType, ref string[] CName, ref double[] SF)
    {
        if (!SimuladorSapDeCargas.Combinaciones.TryGetValue(Name, out var c))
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
