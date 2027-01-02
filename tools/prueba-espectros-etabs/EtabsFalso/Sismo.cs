// ============================================================================
//  EL ETABS DE PRUEBA PARA EL LIBRO 1. ANALISIS SISMICO DINAMICO
//
//  Lo que leen los botones del libro (irregularidades, centro de masas y rigideces, cortantes de
//  entrepiso, distorsiones, reacciones en la base, masas modales) de un modelo analizado de tres pisos
//  (Simulador.Pisos y Simulador.Masas): las tablas de ETABS con sus campos (Story Definitions, Story
//  Stiffness, Story Forces, Centers Of Mass And Rigidity, Story Drifts, Base Reactions, Mass Source),
//  Results.BaseReact, Results.ModalLoadParticipationRatios, Analyze.RunAnalysis,
//  PointObj.GetNameListOnStory y AreaObj.GetDiaphragm. Los numeros son de un edificio chico, coherentes
//  entre si (el cortante crece hacia abajo, la rigidez es cortante entre distorsion), sin pretender ser
//  los de un analisis: la prueba (tools/prueba-macros-etabs/Inventario.cs) ve que los botones corren
//  completos en CadLink, no el sismo.
//
//  Sin el prefijo del espacio de nombres: CsiApiFalso compila este mismo archivo como CSiAPIv1.
// ============================================================================

using System.Globalization;

#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

public static class ModeloFalsoSismico
{
    /// <summary>Si las tablas de este archivo contestan (lo pone el inventario).</summary>
    public static bool Activo { get; set; }

    public static int Analisis { get; internal set; }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string N(double x) => x.ToString("R", Inv);

    public static readonly string[] CasosSismicos = { "SX_EST", "SY_EST", "SX_DIN", "SY_DIN", "SERVICIO X", "SERVICIO Y" };

    public static readonly string[] Combos = { "WO SISMO" };

    private static bool Pedido(string caso) =>
        (Simulador.CasosParaMostrar is null && Simulador.CombinacionesParaMostrar is null)
        || (Simulador.CasosParaMostrar?.Contains(caso, StringComparer.OrdinalIgnoreCase) ?? false)
        || (Simulador.CombinacionesParaMostrar?.Contains(caso, StringComparer.OrdinalIgnoreCase) ?? false);

    /// <summary>Los pisos de arriba hacia abajo (como los da ETABS), con su peso acumulado (t).</summary>
    private static List<(string Piso, double Elev, double Alto, double Masa, double PesoArriba, int Nivel)> Pisos()
    {
        var res = new List<(string, double, double, double, double, int)>();
        var acumulado = 0.0;
        var lista = Simulador.Pisos.OrderByDescending(p => p.Elevacion).ToList();

        for (var i = 0; i < lista.Count; i++)
        {
            var (n, e, h) = lista[i];
            var m = Simulador.Masas.TryGetValue(n, out var x) ? x : 10;
            acumulado += m * 9.80665;
            res.Add((n, e, h, m, acumulado, lista.Count - i));
        }

        return res;
    }

    public static readonly string[] Tablas =
    {
        "Story Definitions", "Story Stiffness", "Story Forces", "Centers Of Mass And Rigidity", "Story Drifts", "Base Reactions", "Mass Source Definition",
    };

    /// <summary>La tabla, como la da GetTableForDisplayArray (campos y datos en un arreglo), o null si no es de este archivo.</summary>
    public static (string[] Campos, string[] Datos)? Tabla(string clave)
    {
        if (!Activo)
        {
            return null;
        }

        var datos = new List<string>();
        var pisos = Pisos();

        switch (clave)
        {
            case "Story Definitions":
                foreach (var p in pisos)
                {
                    datos.AddRange(new[] { "T1", p.Piso, N(p.Alto), "Yes", "None", "No", "0", "Yellow" });
                }

                return (new[] { "Tower", "Story", "Height", "MasterStory", "SimilarTo", "SpliceAbove", "SpliceHeight", "Color" }, datos.ToArray());

            case "Story Stiffness":
                foreach (var caso in new[] { "SX_EST", "SY_EST" }.Where(Pedido))
                {
                    foreach (var p in pisos)
                    {
                        var v = 0.12 * p.PesoArriba;
                        var dx = 0.0021 * p.Alto / (1 + (0.1 * p.Nivel));
                        datos.AddRange(new[] { p.Piso, caso, "LinStatic", string.Empty, N(caso == "SX_EST" ? v : 0), N(caso == "SX_EST" ? dx : 0), N(caso == "SX_EST" ? v / dx : 0),
                            N(caso == "SY_EST" ? v : 0), N(caso == "SY_EST" ? dx * 1.1 : 0), N(caso == "SY_EST" ? v / (dx * 1.1) : 0) });
                    }
                }

                return (new[] { "Story", "OutputCase", "CaseType", "StepType", "ShearX", "DriftX", "StiffX", "ShearY", "DriftY", "StiffY" }, datos.ToArray());

            case "Story Forces":
                foreach (var caso in CasosSismicos.Concat(Combos).Where(Pedido))
                {
                    var esCombo = Combos.Contains(caso);

                    foreach (var p in pisos)
                    {
                        foreach (var lugar in new[] { "Top", "Bottom" })
                        {
                            var v = 0.12 * p.PesoArriba * (lugar == "Top" ? 0.97 : 1);
                            var vx = esCombo ? 0 : (caso.Contains('X') ? v : 0.3 * v);
                            var vy = esCombo ? 0 : (caso.Contains('Y') ? v : 0.3 * v);
                            datos.AddRange(new[] { p.Piso, caso, esCombo ? "Combination" : "LinRespSpec", esCombo ? string.Empty : "Max", lugar,
                                N(esCombo ? -p.PesoArriba : 0), N(vx), N(vy), N(0.05 * (vx + vy) * 12), N(vy * p.Elev * 0.5), N(vx * p.Elev * 0.5) });
                        }
                    }
                }

                return (new[] { "Story", "OutputCase", "CaseType", "StepType", "Location", "P", "VX", "VY", "T", "MX", "MY" }, datos.ToArray());

            case "Centers Of Mass And Rigidity":
            {
                double cmx = 0, cmy = 0;

                foreach (var p in pisos)
                {
                    cmx += p.Masa;
                    cmy += p.Masa;
                    datos.AddRange(new[] { p.Piso, "D1", N(p.Masa), N(p.Masa), "6.1", "4.05", N(cmx), N(cmy), "6.05", "4.02", N(5.6 + (0.1 * p.Nivel)), "4.3" });
                }

                return (new[] { "Story", "Diaphragm", "MassX", "MassY", "XCM", "YCM", "CumMassX", "CumMassY", "XCCM", "YCCM", "XCR", "YCR" }, datos.ToArray());
            }

            case "Story Drifts":
                foreach (var caso in CasosSismicos.Where(Pedido))
                {
                    foreach (var p in pisos)
                    {
                        var d = (caso.StartsWith("SERVICIO", StringComparison.Ordinal) ? 0.0011 : 0.0042) * (1 + (0.05 * p.Nivel));
                        datos.AddRange(new[] { p.Piso, caso, "LinRespSpec", "Max", caso.Contains('X') ? "X" : "Y", N(d), "7", "12", "8.1", N(p.Elev) });
                    }
                }

                return (new[] { "Story", "OutputCase", "CaseType", "StepType", "Direction", "Drift", "Label", "X", "Y", "Z" }, datos.ToArray());

            case "Base Reactions":
            {
                var w = pisos.Count > 0 ? pisos[^1].PesoArriba : 0;

                foreach (var caso in CasosSismicos.Concat(Combos).Where(Pedido))
                {
                    var esCombo = Combos.Contains(caso);
                    var fx = esCombo ? 0 : (caso.Contains('X') ? 0.12 * w : 0.036 * w);
                    var fy = esCombo ? 0 : (caso.Contains('Y') ? 0.12 * w : 0.036 * w);
                    datos.AddRange(new[] { caso, esCombo ? "Combination" : "LinRespSpec", esCombo ? string.Empty : "Max", "0", N(fx), N(fy), N(esCombo ? w : 0), "0", "0", "0", "0", "0", "0" });
                }

                return (new[] { "OutputCase", "CaseType", "StepType", "StepNumber", "FX", "FY", "FZ", "MX", "MY", "MZ", "X", "Y", "Z" }, datos.ToArray());
            }

            case "Mass Source Definition":
                return (new[] { "Name", "IsDefault", "IncludeElements", "IncludeAddedMass", "IncludeLoads", "LoadPattern", "Multiplier" },
                    new[] { "MsSrc1", "Yes", "Yes", "Yes", "Yes", "Dead", "1", "MsSrc1", "Yes", "Yes", "Yes", "Yes", "VIVAINST", "1" });
        }

        return null;
    }

    /// <summary>Las reacciones en la base de los casos y combinaciones elegidos para la salida (Results.BaseReact).</summary>
    public static List<(string Caso, string Paso, double Fx, double Fy, double Fz)> Reacciones(IEnumerable<string> elegidos)
    {
        var pisos = Pisos();
        var w = pisos.Count > 0 ? pisos[^1].PesoArriba : 0;
        var res = new List<(string, string, double, double, double)>();

        foreach (var caso in elegidos)
        {
            var esCombo = Combos.Contains(caso, StringComparer.OrdinalIgnoreCase);
            res.Add((caso, esCombo ? string.Empty : "Max", esCombo ? 0 : (caso.Contains('X') ? 0.12 * w : 0.036 * w),
                esCombo ? 0 : (caso.Contains('Y') ? 0.12 * w : 0.036 * w), esCombo ? w : 0));
        }

        return res;
    }

    public static void Reiniciar()
    {
        Activo = false;
        Analisis = 0;
    }
}

public partial interface cAnalysisResults
{
    int BaseReact(ref int NumberResults, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] Fx, ref double[] Fy, ref double[] Fz,
        ref double[] Mx, ref double[] ParamMy, ref double[] Mz, ref double gx, ref double gy, ref double gz);

    int ModalLoadParticipationRatios(ref int NumberResults, ref string[] LoadCase, ref string[] ItemType, ref string[] Item, ref double[] Stat, ref double[] Dyn);
}

public partial interface cAnalyze
{
    int RunAnalysis();
}

public partial interface cPointObj
{
    int GetNameListOnStory(string StoryName, ref int NumberNames, ref string[] MyName);
}

public partial interface cAreaObj
{
    int GetDiaphragm(string Name, ref string DiaphragmName);
}

public partial class wAnalysisResults
{
    int cAnalysisResults.BaseReact(ref int NumberResults, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref double[] Fx, ref double[] Fy,
        ref double[] Fz, ref double[] Mx, ref double[] ParamMy, ref double[] Mz, ref double gx, ref double gy, ref double gz)
    {
        var r = ModeloFalsoSismico.Reacciones(ModeloFalsoDeFuerzas.Seleccionados);
        NumberResults = r.Count;
        LoadCase = r.Select(x => x.Caso).ToArray();
        StepType = r.Select(x => x.Paso).ToArray();
        StepNum = r.Select(_ => 0.0).ToArray();
        Fx = r.Select(x => x.Fx).ToArray();
        Fy = r.Select(x => x.Fy).ToArray();
        Fz = r.Select(x => x.Fz).ToArray();
        Mx = r.Select(_ => 0.0).ToArray();
        ParamMy = r.Select(_ => 0.0).ToArray();
        Mz = r.Select(_ => 0.0).ToArray();
        (gx, gy, gz) = (0, 0, 0);
        return 0;
    }

    int cAnalysisResults.ModalLoadParticipationRatios(ref int NumberResults, ref string[] LoadCase, ref string[] ItemType, ref string[] Item, ref double[] Stat,
        ref double[] Dyn)
    {
        LoadCase = new[] { "Modal", "Modal", "Modal" };
        ItemType = new[] { "Acceleration", "Acceleration", "Acceleration" };
        Item = new[] { "UX", "UY", "UZ" };
        Stat = new[] { 100.0, 100.0, 0.0 };
        Dyn = new[] { 99.2, 98.7, 0.0 };
        NumberResults = 3;
        return 0;
    }
}

public partial class wAnalyze
{
    int cAnalyze.RunAnalysis()
    {
        ModeloFalsoSismico.Analisis++;
        Simulador.Bloqueado = true;
        return 0;
    }
}

public partial class wPointObj
{
    int cPointObj.GetNameListOnStory(string StoryName, ref int NumberNames, ref string[] MyName)
    {
        MyName = ModeloFalsoDeFuerzas.PisoDeNudo.Where(kv => string.Equals(kv.Value, StoryName, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }
}

public partial class wAreaObj
{
    int cAreaObj.GetDiaphragm(string Name, ref string DiaphragmName)
    {
        DiaphragmName = "D1";
        return 0;
    }
}
