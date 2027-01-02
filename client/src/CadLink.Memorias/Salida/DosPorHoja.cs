namespace CadLink.Memorias.Salida;

// ============================================================================
//  DOS FIGURAS DEL MODELO POR HOJA (RONDA 26)
//
//  «Procura que en una hoja entren 2 imágenes para que no quede blanco debajo». Las figuras del modelo (las cuatro vistas de 2.1.1,
//  las de 2.2.1, los modos de 2.3.3 y los desplazamientos de 2.3.6 y 2.3.7) van a un tamaño en que dos, cada una con su pie, caben
//  en una hoja del cuerpo, como en la memoria modelo. En el Word cada figura es:
//    el parrafo de la imagen (12 pt antes, 3 pt despues, pegado a su pie: keepNext) + la imagen y el descenso de su renglon (4 pt)
//    + el pie (Titulos imagen: Calibri de 12 pt, 14.6 pt por renglon) + 12 pt despues;
//  y dos seguidas, sin saltos de hoja entre ellas. Asi, el alto de cada imagen es a lo mas
//    (alto del cuerpo − holgura − 2 × (lo fijo + renglones del pie × 14.6)) / 2,
//  con el alto del cuerpo de la plantilla (ArmadorMemoria.AltoUtilPt, el que queda bajo el encabezado) y los renglones del pie
//  contados por su largo. El ancho sale de ese alto y de la proporcion de la figura, sin pasar del ancho util.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>El tamaño de las figuras del modelo para que vayan dos por hoja (ver el encabezado del archivo).</summary>
public static class DosPorHoja
{
    /// <summary>El ancho util de la hoja carta con los margenes de la plantilla, pt.</summary>
    public const double AnchoUtilPt = 504;

    /// <summary>Lo fijo de cada figura: 12 pt antes, 4 pt del renglon de la imagen, 3 pt hasta el pie y 12 pt despues del pie.</summary>
    public const double FijoPorFiguraPt = 12 + 4 + 3 + 12;

    /// <summary>Lo que mide un renglon del pie (Calibri de 12 pt a renglon sencillo), pt.</summary>
    public const double RenglonDelPiePt = 14.6;

    /// <summary>Lo que se deja de holgura en la hoja, pt.</summary>
    public const double HolguraPt = 10;

    /// <summary>Lo que mide en promedio una letra del pie (Calibri cursiva de 12 pt, un poco apretada), pt.</summary>
    public const double LetraDelPiePt = 5.4;

    /// <summary>Cuantos renglones ocupa el pie «Fig. 2.10 …» en ese ancho.</summary>
    public static int Renglones(string pie, double anchoPt = AnchoUtilPt) =>
        Math.Max(1, (int)Math.Ceiling(("Fig. 2.10 ".Length + (pie ?? string.Empty).Length) * LetraDelPiePt / Math.Max(72, anchoPt)));

    /// <summary>Ronda 28: lo que mide un renglon de las notas de debajo del pie (letra de 8 pt con 2 pt despues de cada parrafo), pt.</summary>
    public const double RenglonDeNotaPt = 10.5;

    /// <summary>Lo que mide en promedio una letra de las notas (8 pt), pt.</summary>
    public const double LetraDeNotaPt = 4.1;

    /// <summary>Ronda 28: lo que miden a lo alto las notas de debajo del pie (cada una en su parrafo), pt.</summary>
    public static double AltoDeNotas(IReadOnlyList<string>? notas, double anchoPt = AnchoUtilPt) =>
        (notas ?? Array.Empty<string>()).Sum(n => (Math.Max(1, Math.Ceiling((n ?? string.Empty).Length * LetraDeNotaPt / Math.Max(72, anchoPt))) * RenglonDeNotaPt) + 2);

    /// <summary>
    /// Lo mas alto que va la imagen de una figura con ese pie para que quepan dos en la hoja, pt. Ronda 28: con las notas que lleva debajo
    /// (el texto corto de cada tablero), para que dos figuras con su pie y sus notas quepan en la hoja.
    /// </summary>
    public static double AltoMaximoPt(string pie, double altoUtilPt = ArmadorMemoria.AltoUtilPt, double anchoUtilPt = AnchoUtilPt, IReadOnlyList<string>? notas = null) =>
        Math.Max(72, ((altoUtilPt - HolguraPt) / 2) - FijoPorFiguraPt - (Renglones(pie, anchoUtilPt) * RenglonDelPiePt) - AltoDeNotas(notas, anchoUtilPt));

    /// <summary>El ancho de una figura de ancho × alto (px o lo que sea) con ese pie: dos por hoja y sin pasar del ancho util, pt.</summary>
    public static double AnchoPt(double ancho, double alto, string pie = "", double altoUtilPt = ArmadorMemoria.AltoUtilPt, double anchoUtilPt = AnchoUtilPt)
    {
        if (!(ancho > 0 && alto > 0))
        {
            return anchoUtilPt;
        }

        return Math.Round(Math.Min(anchoUtilPt, AltoMaximoPt(pie, altoUtilPt, anchoUtilPt) * ancho / alto), 1);
    }

    /// <summary>¿Es una figura del modelo que puso CadLink (imagenes\modelo\)?</summary>
    public static bool EsDelModelo(string ruta) =>
        (ruta ?? string.Empty).Replace('/', '\\').Contains("\\" + VistasEnLaMemoria.CarpetaDeFiguras.Replace('/', '\\') + "\\", StringComparison.OrdinalIgnoreCase);
}
