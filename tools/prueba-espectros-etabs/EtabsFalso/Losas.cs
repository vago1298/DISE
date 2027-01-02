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
//
//  Ronda 28: los momentos de las losas para compararlos con los coeficientes:
//    - RespCombo.Add, Delete y SetCaseList (se anotan en Combinaciones, con el modelo bloqueado o no: en ETABS una combinación se
//      define sin desbloquear el modelo);
//    - Results.AreaForceShell(Name, ObjectElm, ...): con el modelo analizado (Simulador.Bloqueado) y una combinación escogida para la
//      salida, los momentos en los nudos de una malla de Malla × Malla sobre el rectángulo del área: Σ SF × el campo de cada caso
//      (CamposDeMomento, kgf·m/m en ejes globales, con x y y en m), pasados a los ejes locales del área (Angulos) y a las unidades actuales;
//    - AreaObj.GetLocalAxes (el ángulo de Angulos) y PointElm.GetCoordCartesian (los nudos de la malla);
//    - PropArea.GetDeck (Decks: la losacero, con su espesor en cm y sus notas).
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
public static partial class ModeloFalsoDeLosas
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
        ModeloFalsoDeMomentos.Reiniciar();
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

public interface cPointElm
{
    int GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys = "Global");
}

public partial interface cPropArea
{
    int GetDeck(string Name, ref eDeckType DeckType, ref eShellType ShellType, ref string DeckMatProp, ref double Thickness, ref int color, ref string notes,
        ref string GUID);
}

public enum eDeckType
{
    Filled = 1,
    Unfilled = 2,
    SolidSlab = 3,
}

public partial interface cSapModel
{
    cPointElm PointElm { get; }
}

public partial class wSapModel
{
    cPointElm cSapModel.PointElm => ModeloFalsoDeLosas.PuntosElm;
}

/// <summary>Los momentos, las losacero y los nudos de la malla (ronda 28).</summary>
public static partial class ModeloFalsoDeMomentos
{
    /// <summary>El campo de momentos de un área en un caso: (x, y) en m → (Mxx, Myy, Mxy) en kgf·m/m, ejes globales.</summary>
    public static Dictionary<(string Area, string Caso), Func<double, double, (double Mxx, double Myy, double Mxy)>> CamposDeMomento { get; } = new();

    /// <summary>El ángulo del eje local 1 de un área sobre X, grados.</summary>
    public static Dictionary<string, double> Angulos { get; } = new(StringComparer.Ordinal);

    /// <summary>La losacero: espesor en cm y notas, por sección.</summary>
    public static Dictionary<string, (double Espesor, string Notas)> Decks { get; } = new(StringComparer.Ordinal);

    /// <summary>Divisiones de la malla por lado.</summary>
    public static int Malla { get; set; } = 8;

    /// <summary>Los nudos de la malla que dio AreaForceShell, cm.</summary>
    internal static Dictionary<string, (double X, double Y, double Z)> Nudos { get; } = new(StringComparer.Ordinal);

    public static void Reiniciar()
    {
        CamposDeMomento.Clear();
        Angulos.Clear();
        Decks.Clear();
        Nudos.Clear();
        Malla = 8;
    }
}

public static partial class ModeloFalsoDeLosas
{
    internal static readonly wPointElm PuntosElm = new();
}

public class wPointElm : cPointElm
{
    int cPointElm.GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys)
    {
        if (!ModeloFalsoDeMomentos.Nudos.TryGetValue(Name, out var p))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (X, Y, Z) = (p.X * l, p.Y * l, p.Z * l);
        return 0;
    }
}

public partial class wCombo
{
    int cCombo.Add(string Name, int ComboType)
    {
        ModeloFalsoDeLosas.Llamadas.Add($"RespCombo.Add({Name}, {ComboType})");

        if (ModeloFalsoDeFuerzas.Combinaciones.Any(c => c.Nombre == Name) || ModeloFalsoDeFuerzas.Casos.Any(c => c.Nombre == Name))
        {
            return 1;
        }

        ModeloFalsoDeFuerzas.Combinaciones.Add((Name, ComboType, new List<(eCNameType Tipo, string Nombre, double Factor)>()));
        return 0;
    }

    int cCombo.Delete(string Name)
    {
        ModeloFalsoDeLosas.Llamadas.Add($"RespCombo.Delete({Name})");
        return ModeloFalsoDeFuerzas.Combinaciones.RemoveAll(c => c.Nombre == Name) > 0 ? 0 : 1;
    }

    int cCombo.SetCaseList(string Name, ref eCNameType CNameType, string CName, double SF)
    {
        ModeloFalsoDeLosas.Llamadas.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"RespCombo.SetCaseList({Name}, {CName}, {SF})"));
        var c = ModeloFalsoDeFuerzas.Combinaciones.FirstOrDefault(x => x.Nombre == Name);
        var nombre = CName;

        // Como en ETABS: el caso debe existir (aquí, los patrones tienen su caso del mismo nombre).
        if (c.Nombre is null || !(ModeloFalsoDeFuerzas.Casos.Any(x => x.Nombre == nombre) || ModeloFalsoDeFuerzas.Patrones.Any(x => x.Nombre == nombre)))
        {
            return 1;
        }

        c.Terminos.RemoveAll(t => t.Nombre == nombre);
        c.Terminos.Add((CNameType, nombre, SF));
        return 0;
    }
}

public partial class wAreaObj
{
    int cAreaObj.GetLocalAxes(string Name, ref double Ang, ref bool Advanced)
    {
        if (!ModeloFalsoDeFuerzas.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        Ang = ModeloFalsoDeMomentos.Angulos.TryGetValue(Name, out var g) ? g : 0;
        Advanced = false;
        return 0;
    }
}

public partial class wPropArea
{
    int cPropArea.GetDeck(string Name, ref eDeckType DeckType, ref eShellType ShellType, ref string DeckMatProp, ref double Thickness, ref int color, ref string notes,
        ref string GUID)
    {
        if (!ModeloFalsoDeMomentos.Decks.TryGetValue(Name, out var d))
        {
            return 1;
        }

        (DeckType, ShellType, DeckMatProp, Thickness, notes, GUID) = (eDeckType.Filled, eShellType.ShellThin, "C250", d.Espesor * ModeloFalsoDeFuerzas.L, d.Notas, "{" + Name + "}");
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
        ModeloFalsoDeLosas.Llamadas.Add("Results.AreaForceShell(" + Name + ")");
        var area = ModeloFalsoDeFuerzas.Areas.FirstOrDefault(a => a.Nombre == Name);

        if (area.Nombre is null || !Simulador.Bloqueado)
        {
            return 1;
        }

        var combos = ModeloFalsoDeFuerzas.Combinaciones.Where(c => ModeloFalsoDeFuerzas.Seleccionados.Contains(c.Nombre)).ToList();
        var vs = area.Nudos.Where(ModeloFalsoDeFuerzas.Puntos.ContainsKey).Select(n => ModeloFalsoDeFuerzas.Puntos[n]).ToList();

        if (vs.Count < 3)
        {
            return 1;
        }

        var (x0, x1, y0, y1, z) = (vs.Min(p => p.X), vs.Max(p => p.X), vs.Min(p => p.Y), vs.Max(p => p.Y), vs.Average(p => p.Z));
        var ang = (ModeloFalsoDeMomentos.Angulos.TryGetValue(Name, out var g) ? g : 0) * Math.PI / 180;
        var (c, s) = (Math.Cos(ang), Math.Sin(ang));
        var n = ModeloFalsoDeMomentos.Malla;
        var f = ModeloFalsoDeFuerzas.F;
        var res = new List<(string Combo, string Punto, double M11, double M22, double M12)>();

        foreach (var combo in combos)
        {
            for (var i = 0; i <= n; i++)
            {
                for (var j = 0; j <= n; j++)
                {
                    var (x, y) = (x0 + ((x1 - x0) * i / n), y0 + ((y1 - y0) * j / n));
                    var punto = $"~{Name}-{i}-{j}";
                    ModeloFalsoDeMomentos.Nudos[punto] = (x, y, z);
                    double mxx = 0, myy = 0, mxy = 0;

                    foreach (var t in combo.Terminos)
                    {
                        if (ModeloFalsoDeMomentos.CamposDeMomento.TryGetValue((Name, t.Nombre), out var campo))
                        {
                            var m = campo(x / 100, y / 100);
                            (mxx, myy, mxy) = (mxx + (t.Factor * m.Mxx), myy + (t.Factor * m.Myy), mxy + (t.Factor * m.Mxy));
                        }
                    }

                    // De los ejes globales a los locales del área (eje 1 a «ang» de X).
                    var m11 = (c * c * mxx) + (2 * c * s * mxy) + (s * s * myy);
                    var m22 = (s * s * mxx) - (2 * c * s * mxy) + (c * c * myy);
                    var m12 = (-c * s * mxx) + (c * s * myy) + (((c * c) - (s * s)) * mxy);
                    res.Add((combo.Nombre, punto, m11 * f, m22 * f, m12 * f));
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
