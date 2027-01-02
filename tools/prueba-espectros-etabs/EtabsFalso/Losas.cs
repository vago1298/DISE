namespace ETABSv1;

// ============================================================================
//  LAS LOSAS EN EL ETABS DE PRUEBA (RONDA 27): SUS CARGAS UNIFORMES, SU SHELL UNIFORM LOAD SET Y LAS NERVADAS
//
//  Lo que usa CadLinkLosas.bas («Leer de ETABS» de la losa en dos direcciones y de la nervada), con las firmas de la API de ETABS:
//    - AreaObj.GetLoadUniform(Name, ref NumberItems, ref AreaName, ref LoadPat, ref CSys, ref Dir, ref Value, ItemType): las cargas
//      uniformes de un área por patrón, en las unidades actuales (fuerza / longitud²), con su dirección (10 = gravedad);
//    - AreaObj.GetLoadUniformLoadSet(Name, ref NumberItems, ref AreaName, ref LoadSet, ItemType): su Shell Uniform Load Set (el de
//      ModeloFalsoDeCargas.Asignaciones); con FallarLoadSet, no existe (como un ETABS viejo): la macro toma la tabla de asignaciones;
//    - PropArea.GetSlabRibbed y GetSlabWaffle: las medidas de las nervaduras (el tipo de losa de GetSlab sale de Tipos).
//  Los valores se guardan en kgf/m² y cm, como el resto del modelo de prueba.
// ============================================================================

public partial interface cAreaObj
{
    int GetLoadUniform(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadPat, ref string[] CSys, ref int[] Dir, ref double[] Value,
        eItemType ItemType = eItemType.Objects);

    int GetLoadUniformLoadSet(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadSet, eItemType ItemType = eItemType.Objects);
}

public partial interface cPropArea
{
    int GetSlabRibbed(string Name, ref double OverallDepth, ref double SlabThickness, ref double StemWidthTop, ref double StemWidthBot, ref double RibSpacing,
        ref int RibsParallelTo);

    int GetSlabWaffle(string Name, ref double OverallDepth, ref double SlabThickness, ref double StemWidthTop, ref double StemWidthBot, ref double RibSpacingDir1,
        ref double RibSpacingDir2);
}

/// <summary>Las cargas de las losas y las nervaduras del modelo de prueba.</summary>
public static class ModeloFalsoDeLosas
{
    /// <summary>El tipo de losa de una sección (la de ModeloFalsoDeMuros.Secciones); sin dato, Slab.</summary>
    public static Dictionary<string, eSlabType> Tipos { get; } = new(StringComparer.Ordinal);

    /// <summary>Las nervaduras de una sección nervada o reticular, cm: peralte, firme, ancho arriba y abajo, separación en 1 y en 2.</summary>
    public static Dictionary<string, (double Peralte, double Firme, double Arriba, double Abajo, double Sep1, double Sep2)> Nervaduras { get; } = new(StringComparer.Ordinal);

    /// <summary>Las cargas uniformes: área, patrón, dirección y valor en kgf/m² (con su signo de la API: hacia abajo positivo en la dirección 10).</summary>
    public static List<(string Area, string Patron, int Dir, double Valor)> Cargas { get; } = new();

    /// <summary>GetLoadUniformLoadSet no existe (un ETABS que no la tiene): la macro lee la tabla de asignaciones.</summary>
    public static bool FallarLoadSet { get; set; }

    /// <summary>GetLoadUniform truena (un COM que no contesta) en el área con ese nombre.</summary>
    public static string? TruenaEn { get; set; }

    /// <summary>Lo que se le pidió a cada método, en orden.</summary>
    public static List<string> Llamadas { get; } = new();

    public static eSlabType TipoDe(string seccion) => Tipos.TryGetValue(seccion, out var t) ? t : eSlabType.Slab;

    public static void Reiniciar()
    {
        Tipos.Clear();
        Nervaduras.Clear();
        Cargas.Clear();
        FallarLoadSet = false;
        TruenaEn = null;
        Llamadas.Clear();
    }

    /// <summary>Lo que vale un kgf/m² en las unidades actuales.</summary>
    internal static double Presion => ModeloFalsoDeFuerzas.F / Math.Pow(ModeloFalsoDeFuerzas.L * 100, 2);
}

public partial class wAreaObj
{
    int cAreaObj.GetLoadUniform(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadPat, ref string[] CSys, ref int[] Dir, ref double[] Value,
        eItemType ItemType)
    {
        ModeloFalsoDeLosas.Llamadas.Add("AreaObj.GetLoadUniform(" + Name + ")");

        if (ModeloFalsoDeLosas.TruenaEn == Name)
        {
            throw new InvalidOperationException("COM target does not implement IDispatch");
        }

        if (!ModeloFalsoDeFuerzas.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        var c = ModeloFalsoDeLosas.Cargas.Where(x => x.Area == Name).ToList();
        NumberItems = c.Count;
        AreaName = c.Select(x => x.Area).ToArray();
        LoadPat = c.Select(x => x.Patron).ToArray();
        CSys = c.Select(_ => "Global").ToArray();
        Dir = c.Select(x => x.Dir).ToArray();
        Value = c.Select(x => x.Valor * ModeloFalsoDeLosas.Presion).ToArray();
        return 0;
    }

    int cAreaObj.GetLoadUniformLoadSet(string Name, ref int NumberItems, ref string[] AreaName, ref string[] LoadSet, eItemType ItemType)
    {
        ModeloFalsoDeLosas.Llamadas.Add("AreaObj.GetLoadUniformLoadSet(" + Name + ")");

        if (ModeloFalsoDeLosas.FallarLoadSet)
        {
            throw new MissingMethodException("cAreaObj", "GetLoadUniformLoadSet");
        }

        if (!ModeloFalsoDeFuerzas.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        var tiene = ModeloFalsoDeCargas.Asignaciones.TryGetValue(Name, out var set);
        NumberItems = tiene ? 1 : 0;
        AreaName = tiene ? new[] { Name } : Array.Empty<string>();
        LoadSet = tiene ? new[] { set! } : Array.Empty<string>();
        return 0;
    }
}

public partial class wPropArea
{
    int cPropArea.GetSlabRibbed(string Name, ref double OverallDepth, ref double SlabThickness, ref double StemWidthTop, ref double StemWidthBot, ref double RibSpacing,
        ref int RibsParallelTo)
    {
        if (ModeloFalsoDeLosas.TipoDe(Name) != eSlabType.Ribbed || !ModeloFalsoDeLosas.Nervaduras.TryGetValue(Name, out var n))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (OverallDepth, SlabThickness, StemWidthTop, StemWidthBot, RibSpacing, RibsParallelTo) = (n.Peralte * l, n.Firme * l, n.Arriba * l, n.Abajo * l, n.Sep1 * l, 1);
        return 0;
    }

    int cPropArea.GetSlabWaffle(string Name, ref double OverallDepth, ref double SlabThickness, ref double StemWidthTop, ref double StemWidthBot, ref double RibSpacingDir1,
        ref double RibSpacingDir2)
    {
        if (ModeloFalsoDeLosas.TipoDe(Name) != eSlabType.Waffle || !ModeloFalsoDeLosas.Nervaduras.TryGetValue(Name, out var n))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (OverallDepth, SlabThickness, StemWidthTop, StemWidthBot, RibSpacingDir1, RibSpacingDir2) = (n.Peralte * l, n.Firme * l, n.Arriba * l, n.Abajo * l, n.Sep1 * l, n.Sep2 * l);
        return 0;
    }
}
