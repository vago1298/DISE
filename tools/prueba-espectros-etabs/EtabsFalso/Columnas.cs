// Como Api.cs y Resultados.cs, sirve para los dos ETABS de prueba (ETABSv1 y, si se compila con CSIAPIV1,
// la libreria comun CSiAPIv1): el codigo no escribe el espacio de nombres.
#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  LAS COLUMNAS EN EL ETABS DE PRUEBA: EL ARMADO DE LAS SECCIONES DE COLUMNA
//
//  Lo que leen los botones de CadLink del libro COLUMNAS DE CONCRETO - NTC 2023 (CadLinkColumnas.bas)
//  ademas de lo que ya tenia el ETABS de prueba (GetAllFrames y las etiquetas de los frames, las
//  secciones con sus notas, FrameForce y JointReact en Resultados.cs; los materiales con su f'c en
//  Muros.cs): el armado de una seccion de columna, PropFrame.GetRebarColumn, con la firma de la API de
//  ETABS (nombres, orden y ByRef de sus parametros, los mismos que usa STRUCTURAL DESIGN en
//  motor/etabs/oapi/extractor_completo.py). Como en ETABS, una seccion sin armado de columna (una de
//  trabe, una de acero) regresa 1, y el recubrimiento y la separacion salen en las unidades actuales
//  (Simulador.Unidades).
//
//  Lo que dice la documentacion de la API (SetRebarColumn) y se usa asi: Pattern 1 rectangular y 2
//  circular; ConfineType 1 estribos y 2 zuncho; Cover, el recubrimiento libre al refuerzo de
//  confinamiento; NumberR3Bars y NumberR2Bars, las barras (con las esquinas) en cada cara paralela al eje
//  local 3 y al 2; Number2DirTieBars y Number3DirTieBars, las ramas de confinamiento en la direccion 2 y
//  en la 3; ToBeDesigned, verdadero si el armado es para disenar y falso si es para revisar.
// ============================================================================

public partial interface cPropFrame
{
    int GetRebarColumn(string Name, ref string MatPropLong, ref string MatPropConfine, ref int Pattern, ref int ConfineType, ref double Cover,
        ref int NumberCBars, ref int NumberR3Bars, ref int NumberR2Bars, ref string RebarSize, ref string TieSize, ref double TieSpacingLongit,
        ref int Number2DirTieBars, ref int Number3DirTieBars, ref bool ToBeDesigned);
}

public partial class wPropFrame
{
    int cPropFrame.GetRebarColumn(string Name, ref string MatPropLong, ref string MatPropConfine, ref int Pattern, ref int ConfineType, ref double Cover,
        ref int NumberCBars, ref int NumberR3Bars, ref int NumberR2Bars, ref string RebarSize, ref string TieSize, ref double TieSpacingLongit,
        ref int Number2DirTieBars, ref int Number3DirTieBars, ref bool ToBeDesigned)
    {
        if (!ModeloFalsoDeColumnas.Armados.TryGetValue(Name, out var a))
        {
            return 1;
        }

        var l = ModeloFalsoDeFuerzas.L;
        (MatPropLong, MatPropConfine, Pattern, ConfineType) = (a.Material, a.Material, a.Patron, a.Confinamiento);
        (Cover, NumberCBars, NumberR3Bars, NumberR2Bars) = (a.Recubrimiento * l, a.BarrasCirculares, a.BarrasR3, a.BarrasR2);
        (RebarSize, TieSize, TieSpacingLongit) = (a.Varilla, a.Estribo, a.Separacion * l);
        (Number2DirTieBars, Number3DirTieBars, ToBeDesigned) = (a.RamasR2, a.RamasR3, a.ParaDisenar);
        return 0;
    }
}

/// <summary>El armado de las secciones de columna del modelo de prueba.</summary>
public static class ModeloFalsoDeColumnas
{
    /// <summary>
    /// El armado de una seccion de columna, como lo guarda ETABS: la varilla longitudinal, las barras en cada cara paralela al eje
    /// local 2 y al 3 (con las esquinas), el estribo, las ramas en la direccion 2 y en la 3, el recubrimiento libre y la separacion
    /// (cm), y si es para disenar.
    /// </summary>
    public sealed record ArmadoDeColumna(string Varilla, int BarrasR2, int BarrasR3, string Estribo, int RamasR2, int RamasR3, double Recubrimiento,
        double Separacion = 15, bool ParaDisenar = false, int Patron = 1, int Confinamiento = 1, int BarrasCirculares = 0, string Material = "A615Gr60");

    /// <summary>Por nombre de la seccion.</summary>
    public static Dictionary<string, ArmadoDeColumna> Armados { get; } = new(StringComparer.Ordinal);

    public static void Reiniciar() => Armados.Clear();
}
