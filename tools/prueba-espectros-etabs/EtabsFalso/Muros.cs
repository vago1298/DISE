namespace ETABSv1;

// ============================================================================
//  LOS MUROS EN EL ETABS DE PRUEBA: SECCIONES DE AREA, MATERIALES Y ASIGNACIONES DE CADA PAÑO
//
//  Lo que leen los botones de CadLink del libro MUROS DE CONCRETO ARMADO (CadLinkMuros.bas) y las
//  macros de Rev. Muros.Mampo: las secciones de área (cPropArea: GetNameList, GetWall con sus notas
//  y GetSlab), los materiales (cPropMaterial: GetMaterial y el f'c de GetOConcrete_1 y GetOConcrete),
//  los patrones de los casos estáticos (cCaseStaticLinear.GetLoads) y, de cada paño, su sección, su
//  pier, su spandrel, su etiqueta y su piso (cAreaObj). Las firmas
//  son las de la API de ETABS (nombres, orden y ByRef de los parámetros, y los números de las
//  enumeraciones), como en Api.cs y Resultados.cs; las clases las implementan de forma EXPLÍCITA.
//
//  Como en ETABS: GetWall de una sección de losa (y GetSlab de una de muro) regresa 1; el espesor y
//  el f'c salen en las unidades actuales (Simulador.Unidades). Los paños son los de
//  ModeloFalsoDeFuerzas.Areas (los mismos de GetNameList y GetPoints); lo que se les asigna está en
//  ModeloFalsoDeMuros.Asignaciones.
// ============================================================================

public enum eWallPropType
{
    Specified = 1,
    AutoSelectList = 2
}

public enum eShellType
{
    ShellThin = 1,
    ShellThick = 2,
    Membrane = 3,
    Layered = 5
}

public enum eSlabType
{
    Slab = 0,
    Drop = 1,
    Stiff = 2,
    Ribbed = 3,
    Waffle = 4,
    Mat = 5,
    Footing = 6
}

public enum eMatType
{
    Steel = 1,
    Concrete = 2,
    NoDesign = 3,
    Aluminum = 4,
    ColdFormed = 5,
    Rebar = 6,
    Tendon = 7,
    Masonry = 8
}

public partial interface cSapModel
{
    cPropArea PropArea { get; }

    cPropMaterial PropMaterial { get; }
}

public partial class wSapModel
{
    cPropArea cSapModel.PropArea => ModeloFalsoDeMuros.PropArea;

    cPropMaterial cSapModel.PropMaterial => ModeloFalsoDeMuros.PropMaterial;
}

/// <summary>Las secciones de área (muros, losas).</summary>
public partial interface cPropArea
{
    int GetNameList(ref int NumberNames, ref string[] MyName, int PropType = 0);

    int GetWall(string Name, ref eWallPropType WallPropType, ref eShellType ShellType, ref string MatProp, ref double Thickness, ref int color, ref string notes,
        ref string GUID);

    int GetSlab(string Name, ref eSlabType SlabType, ref eShellType ShellType, ref string MatProp, ref double Thickness, ref int color, ref string notes,
        ref string GUID);
}

/// <summary>Los materiales.</summary>
public partial interface cPropMaterial
{
    int GetNameList(ref int NumberNames, ref string[] MyName, eMatType MatType = 0, bool IncludeAlternates = false);

    int GetMaterial(string Name, ref eMatType MatType, ref int Color, ref string Notes, ref string GUID);

    int GetOConcrete_1(string Name, ref double Fc, ref bool IsLightweight, ref double FcsFactor, ref int SSType, ref int SSHysType, ref double StrainAtFc,
        ref double StrainUltimate, ref double FinalSlope, ref double FrictionAngle, ref double DilatationalAngle, double Temp = 0);

    int GetOConcrete(string Name, ref double Fc, ref bool IsLightweight, ref double FcsFactor, ref int SSType, ref int SSHysType, ref double StrainAtFc,
        ref double StrainUltimate, ref double FrictionAngle, ref double DilatationalAngle, double Temp = 0);
}

/// <summary>Los casos estáticos lineales: los patrones que carga cada uno (para saber si un caso es de sismo).</summary>
public interface cCaseStaticLinear
{
    int GetLoads(string Name, ref int NumberLoads, ref string[] LoadType, ref string[] LoadName, ref double[] SF);
}

public partial interface cLoadCases
{
    cCaseStaticLinear StaticLinear { get; }
}

public partial class wLoadCases
{
    cCaseStaticLinear cLoadCases.StaticLinear => ModeloFalsoDeMuros.EstaticosLineales;
}

public class wCaseStaticLinear : cCaseStaticLinear
{
    int cCaseStaticLinear.GetLoads(string Name, ref int NumberLoads, ref string[] LoadType, ref string[] LoadName, ref double[] SF)
    {
        if (!ModeloFalsoDeMuros.CargasDeCasos.TryGetValue(Name, out var cargas))
        {
            return 1;
        }

        NumberLoads = cargas.Count;
        LoadType = cargas.Select(c => c.Tipo).ToArray();
        LoadName = cargas.Select(c => c.Nombre).ToArray();
        SF = cargas.Select(c => c.Factor).ToArray();
        return 0;
    }
}

public partial interface cAreaObj
{
    int GetProperty(string Name, ref string PropName);

    int GetPier(string Name, ref string PierName);

    int GetSpandrel(string Name, ref string SpandrelName);

    int GetLabelNameList(ref int NumberNames, ref string[] MyName, ref string[] MyLabel, ref string[] MyStory);

    int GetLabelFromName(string Name, ref string Label, ref string Story);
}

/// <summary>Las secciones de área, los materiales y lo que tiene asignado cada paño del modelo de prueba.</summary>
public static class ModeloFalsoDeMuros
{
    /// <summary>Una sección de área: de muro (GetWall) o de losa (GetSlab), con su espesor en cm y sus notas.</summary>
    public sealed record SeccionDeArea(string Nombre, bool EsMuro, double Espesor, string Material, string Notas = "");

    /// <summary>Un material: su tipo y, si es concreto, su f'c en kgf/cm².</summary>
    public sealed record Material(string Nombre, eMatType Tipo, double Fc = 0);

    /// <summary>Lo asignado a un paño: etiqueta, piso, sección, pier y spandrel («None» o vacío: sin asignar).</summary>
    public sealed record Asignacion(string Etiqueta, string Piso, string Seccion, string Pier = "None", string Spandrel = "None");

    public static List<SeccionDeArea> Secciones { get; } = new();

    public static List<Material> Materiales { get; } = new();

    /// <summary>Por nombre del paño (los de ModeloFalsoDeFuerzas.Areas).</summary>
    public static Dictionary<string, Asignacion> Asignaciones { get; } = new(StringComparer.Ordinal);

    /// <summary>Para probar la otra vía: GetLabelNameList regresa 1 (y se pide paño por paño con GetLabelFromName).</summary>
    public static bool FallarGetLabelNameList { get; set; }

    /// <summary>Un material que no da su f'c (GetOConcrete_1 y GetOConcrete regresan 1).</summary>
    public static HashSet<string> SinFc { get; } = new(StringComparer.Ordinal);

    /// <summary>Los patrones que carga cada caso estático lineal (StaticLinear.GetLoads): tipo («Load» o «Accel»), nombre y factor.</summary>
    public static Dictionary<string, List<(string Tipo, string Nombre, double Factor)>> CargasDeCasos { get; } = new(StringComparer.Ordinal);

    /// <summary>Cuántas veces se pidió algo de cada paño (GetProperty, GetPier...), para la prueba.</summary>
    public static int LlamadasPorPano { get; internal set; }

    internal static readonly wPropArea PropArea = new();
    internal static readonly wPropMaterial PropMaterial = new();
    internal static readonly wCaseStaticLinear EstaticosLineales = new();

    public static void Reiniciar()
    {
        Secciones.Clear();
        Materiales.Clear();
        Asignaciones.Clear();
        FallarGetLabelNameList = false;
        SinFc.Clear();
        CargasDeCasos.Clear();
        LlamadasPorPano = 0;
    }

    /// <summary>Un paño de muro (o de losa): va a ModeloFalsoDeFuerzas.Areas y a las asignaciones.</summary>
    public static void Pano(string nombre, string etiqueta, string piso, string seccion, string pier = "None", string spandrel = "None", params string[] nudos)
    {
        ModeloFalsoDeFuerzas.Areas.Add((nombre, nudos));
        Asignaciones[nombre] = new Asignacion(etiqueta, piso, seccion, pier, spandrel);
    }
}

public partial class wPropArea : cPropArea
{
    int cPropArea.GetNameList(ref int NumberNames, ref string[] MyName, int PropType)
    {
        MyName = ModeloFalsoDeMuros.Secciones.Select(s => s.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cPropArea.GetWall(string Name, ref eWallPropType WallPropType, ref eShellType ShellType, ref string MatProp, ref double Thickness, ref int color,
        ref string notes, ref string GUID)
    {
        var s = ModeloFalsoDeMuros.Secciones.FirstOrDefault(x => x.Nombre == Name && x.EsMuro);

        if (s is null)
        {
            return 1;
        }

        (WallPropType, ShellType, MatProp, Thickness, notes, GUID) = (eWallPropType.Specified, eShellType.ShellThin, s.Material, s.Espesor * ModeloFalsoDeFuerzas.L,
            s.Notas, "{" + s.Nombre + "}");
        return 0;
    }

    int cPropArea.GetSlab(string Name, ref eSlabType SlabType, ref eShellType ShellType, ref string MatProp, ref double Thickness, ref int color,
        ref string notes, ref string GUID)
    {
        var s = ModeloFalsoDeMuros.Secciones.FirstOrDefault(x => x.Nombre == Name && !x.EsMuro);

        if (s is null)
        {
            return 1;
        }

        // Ronda 27: el tipo de la losa (nervada o reticular) si la prueba lo dio (ModeloFalsoDeLosas.Tipos, Losas.cs).
        (SlabType, ShellType, MatProp, Thickness, notes, GUID) = (ModeloFalsoDeLosas.TipoDe(s.Nombre), eShellType.ShellThin, s.Material, s.Espesor * ModeloFalsoDeFuerzas.L, s.Notas,
            "{" + s.Nombre + "}");
        return 0;
    }
}

public partial class wPropMaterial : cPropMaterial
{
    int cPropMaterial.GetNameList(ref int NumberNames, ref string[] MyName, eMatType MatType, bool IncludeAlternates)
    {
        MyName = ModeloFalsoDeMuros.Materiales.Where(m => MatType == 0 || m.Tipo == MatType).Select(m => m.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cPropMaterial.GetMaterial(string Name, ref eMatType MatType, ref int Color, ref string Notes, ref string GUID)
    {
        var m = ModeloFalsoDeMuros.Materiales.FirstOrDefault(x => x.Nombre == Name);

        if (m is null)
        {
            return 1;
        }

        MatType = m.Tipo;
        return 0;
    }

    int cPropMaterial.GetOConcrete_1(string Name, ref double Fc, ref bool IsLightweight, ref double FcsFactor, ref int SSType, ref int SSHysType,
        ref double StrainAtFc, ref double StrainUltimate, ref double FinalSlope, ref double FrictionAngle, ref double DilatationalAngle, double Temp) =>
        Concreto(Name, ref Fc);

    int cPropMaterial.GetOConcrete(string Name, ref double Fc, ref bool IsLightweight, ref double FcsFactor, ref int SSType, ref int SSHysType,
        ref double StrainAtFc, ref double StrainUltimate, ref double FrictionAngle, ref double DilatationalAngle, double Temp) =>
        Concreto(Name, ref Fc);

    /// <summary>El f'c en las unidades actuales (fuerza / longitud²); solo los de concreto, como ETABS.</summary>
    private static int Concreto(string nombre, ref double fc)
    {
        var m = ModeloFalsoDeMuros.Materiales.FirstOrDefault(x => x.Nombre == nombre);

        if (m is null || m.Tipo != eMatType.Concrete || ModeloFalsoDeMuros.SinFc.Contains(nombre))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        fc = m.Fc * ModeloFalsoDeFuerzas.F / (l * l);
        return 0;
    }
}

public partial class wAreaObj
{
    private static ModeloFalsoDeMuros.Asignacion? De(string nombre)
    {
        ModeloFalsoDeMuros.LlamadasPorPano++;
        return ModeloFalsoDeMuros.Asignaciones.TryGetValue(nombre, out var a) ? a : null;
    }

    int cAreaObj.GetProperty(string Name, ref string PropName)
    {
        if (De(Name) is not { } a)
        {
            return 1;
        }

        PropName = a.Seccion;
        return 0;
    }

    int cAreaObj.GetPier(string Name, ref string PierName)
    {
        if (De(Name) is not { } a)
        {
            return 1;
        }

        PierName = a.Pier;
        return 0;
    }

    int cAreaObj.GetSpandrel(string Name, ref string SpandrelName)
    {
        if (De(Name) is not { } a)
        {
            return 1;
        }

        SpandrelName = a.Spandrel;
        return 0;
    }

    int cAreaObj.GetLabelNameList(ref int NumberNames, ref string[] MyName, ref string[] MyLabel, ref string[] MyStory)
    {
        if (ModeloFalsoDeMuros.FallarGetLabelNameList)
        {
            return 1;
        }

        var a = ModeloFalsoDeFuerzas.Areas;
        NumberNames = a.Count;
        MyName = a.Select(x => x.Nombre).ToArray();
        MyLabel = a.Select(x => ModeloFalsoDeMuros.Asignaciones.TryGetValue(x.Nombre, out var s) ? s.Etiqueta : x.Nombre).ToArray();
        MyStory = a.Select(x => ModeloFalsoDeMuros.Asignaciones.TryGetValue(x.Nombre, out var s) ? s.Piso : string.Empty).ToArray();
        return 0;
    }

    int cAreaObj.GetLabelFromName(string Name, ref string Label, ref string Story)
    {
        if (De(Name) is not { } a)
        {
            return 1;
        }

        (Label, Story) = (a.Etiqueta, a.Piso);
        return 0;
    }
}
