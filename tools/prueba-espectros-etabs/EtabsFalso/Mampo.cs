// Solo usa lo de Api.cs y Resultados.cs: se puede compilar también en la librería común de prueba
// (CSiAPIv1, ver el encabezado de Api.cs), aunque hoy solo va en el ETABS de prueba.
#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  LAS DISTORSIONES DE ENTREPISO EN EL ETABS DE PRUEBA (Results.StoryDrifts)
//
//  Lo que le faltaba al ETABS de prueba para «LEER TODO DE ETABS» de Rev. Muros.Mampo (CadLinkMampo.bas):
//  la macro del libro Distorsiones_ETABS (M10_Distorsiones) selecciona un caso para la salida y pide
//  Results.StoryDrifts, y de cada piso toma la mayor distorsión en la dirección del caso. La firma es la
//  de la API de ETABS (cAnalysisResults.StoryDrifts: nombres, orden y ByRef de los parámetros), y como
//  en ETABS solo regresa los renglones de los casos y combinaciones seleccionados para la salida; la
//  distorsión no tiene unidades y X, Y y Z (el punto donde ocurre) salen en las unidades actuales.
//  Se cuenta cuántas veces se pidió (Llamadas), para que la prueba vea si se leyeron.
// ============================================================================

public partial interface cAnalysisResults
{
    int StoryDrifts(ref int NumberResults, ref string[] Story, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum, ref string[] Direction,
        ref double[] Drift, ref string[] Label, ref double[] X, ref double[] Y, ref double[] Z);
}

public partial class wAnalysisResults
{
    int cAnalysisResults.StoryDrifts(ref int NumberResults, ref string[] Story, ref string[] LoadCase, ref string[] StepType, ref double[] StepNum,
        ref string[] Direction, ref double[] Drift, ref string[] Label, ref double[] X, ref double[] Y, ref double[] Z)
    {
        ModeloFalsoDeDerivas.Llamadas++;
        var lista = ModeloFalsoDeDerivas.Derivas.Where(d => ModeloFalsoDeFuerzas.Seleccionados.Contains(d.Caso)).ToList();
        var l = ModeloFalsoDeFuerzas.L;
        NumberResults = lista.Count;
        Story = lista.Select(d => d.Piso).ToArray();
        LoadCase = lista.Select(d => d.Caso).ToArray();
        StepType = lista.Select(d => d.Paso).ToArray();
        StepNum = lista.Select(_ => 0.0).ToArray();
        Direction = lista.Select(d => d.Direccion).ToArray();
        Drift = lista.Select(d => d.Valor).ToArray();
        Label = lista.Select(d => d.Etiqueta).ToArray();
        X = lista.Select(d => d.X * l).ToArray();
        Y = lista.Select(d => d.Y * l).ToArray();
        Z = lista.Select(d => d.Z * l).ToArray();
        return 0;
    }
}

/// <summary>Las distorsiones de entrepiso del modelo de prueba.</summary>
public static class ModeloFalsoDeDerivas
{
    /// <summary>
    /// Un renglón de StoryDrifts: piso, caso (o combinación), dirección («X» o «Y»), distorsión, el punto
    /// donde ocurre (su etiqueta y X, Y, Z en cm) y el paso («Max», «Min» o vacío).
    /// </summary>
    public sealed record Deriva(string Piso, string Caso, string Direccion, double Valor, string Etiqueta = "1", double X = 0, double Y = 0, double Z = 0,
        string Paso = "Max");

    public static List<Deriva> Derivas { get; } = new();

    /// <summary>Cuántas veces se pidió StoryDrifts.</summary>
    public static int Llamadas { get; internal set; }

    public static void Reiniciar()
    {
        Derivas.Clear();
        Llamadas = 0;
    }
}
