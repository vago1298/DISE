using System.Globalization;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  LA ESCENA 2D: LO QUE PINTA LA VENTANA
//
//  Los dibujos del diagrama de interacción (la vista 3D de la superficie y el contorno Mx–My a la
//  Pu de una demanda) se arman aquí como una lista de primitivas en píxeles —polígonos, líneas,
//  polilíneas, círculos y textos— en el orden de pintado: la primera queda debajo. La ventana de
//  WPF solo las recorre y las pinta; SvgDeEscena las escribe para las pruebas y para exportar.
//
//  POR QUÉ ASÍ. El motor es net8.0 sin Windows: no puede usar WPF ni Three.js. Si la proyección,
//  el orden de pintado, los colores y la colocación de los textos se resuelven aquí, se prueban
//  aquí, y a la ventana no le queda nada que calcular.
//
//  LAS COORDENADAS: píxeles (DIP en WPF), x a la derecha y y hacia abajo, con el origen en la
//  esquina superior izquierda del lienzo.
//
//  LOS TEXTOS. Tamano es el tamaño de la letra en píxeles (el FontSize de WPF). Posicion es un
//  punto de la caja del renglón del texto: la que mide FormattedText (Width × Height) o la que
//  ocupa un TextBlock. Horizontal dice si ese punto es su orilla izquierda, su centro o su orilla
//  derecha, y Vertical si es la orilla de arriba, la mitad o la orilla de abajo de la caja (no la
//  línea base). Las medidas de MedidasDeTexto son las de Segoe UI, la letra de la App: con ellas el
//  SVG pone la línea base donde la pondría WPF.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un punto del lienzo, en píxeles, con y hacia abajo.</summary>
/// <param name="X">Abscisa, px (a la derecha).</param>
/// <param name="Y">Ordenada, px (hacia abajo).</param>
public readonly record struct Punto2D(double X, double Y);

/// <summary>Un color con su opacidad, de 0 a 255 cada canal (el orden de Color.FromArgb de WPF).</summary>
public readonly record struct Color32(byte A, byte R, byte G, byte B)
{
    /// <summary>Nada: sin relleno o sin borde.</summary>
    public static Color32 Transparente => default;

    /// <summary>Un color opaco (o con la opacidad <paramref name="a"/>).</summary>
    public static Color32 Rgb(byte r, byte g, byte b, byte a = 255) => new(a, r, g, b);

    /// <summary>El color de un «#RRGGBB» con una opacidad de 0 a 1.</summary>
    /// <exception cref="FormatException">Si no es «#RRGGBB».</exception>
    public static Color32 DeHex(string hex, double opacidad = 1.0)
    {
        var h = (hex ?? string.Empty).Trim().TrimStart('#');

        if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
        {
            throw new FormatException($"«{hex}» no es un color «#RRGGBB».");
        }

        return new Color32(Canal(opacidad * 255), (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
    }

    /// <summary>
    /// El color de un matiz (grados), una saturación y una luminosidad (0 a 1), con una opacidad
    /// de 0 a 1: la misma cuenta que Color.setHSL de Three.js.
    /// </summary>
    public static Color32 Hsl(double matiz, double saturacion, double luminosidad, double opacidad = 1.0)
    {
        var h = ((matiz % 360) + 360) % 360 / 360.0;
        var s = Math.Clamp(saturacion, 0, 1);
        var l = Math.Clamp(luminosidad, 0, 1);

        if (s <= 0)
        {
            return new Color32(Canal(opacidad * 255), Canal(l * 255), Canal(l * 255), Canal(l * 255));
        }

        var q = l <= 0.5 ? l * (1 + s) : l + s - (l * s);
        var p = (2 * l) - q;

        static double Tono(double p, double q, double t)
        {
            t = t < 0 ? t + 1 : t > 1 ? t - 1 : t;
            return t < 1.0 / 6 ? p + ((q - p) * 6 * t)
                : t < 0.5 ? q
                : t < 2.0 / 3 ? p + ((q - p) * 6 * ((2.0 / 3) - t))
                : p;
        }

        return new Color32(Canal(opacidad * 255), Canal(Tono(p, q, h + (1.0 / 3)) * 255), Canal(Tono(p, q, h) * 255),
            Canal(Tono(p, q, h - (1.0 / 3)) * 255));
    }

    /// <summary>«#RRGGBB», para SVG; la opacidad va aparte (<see cref="Opacidad"/>).</summary>
    public string Hex => string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}");

    /// <summary>La opacidad, de 0 a 1.</summary>
    public double Opacidad => A / 255.0;

    /// <summary>¿Se ve? (opacidad mayor que cero).</summary>
    public bool Visible => A > 0;

    /// <summary>El mismo color con otra opacidad, de 0 a 1.</summary>
    public Color32 ConOpacidad(double opacidad) => this with { A = Canal(opacidad * 255) };

    /// <summary>El mismo color con los tres canales multiplicados por un factor (el sombreado), sin tocar la opacidad.</summary>
    public Color32 Escalado(double factor) => new(A, Canal(R * factor), Canal(G * factor), Canal(B * factor));

    private static byte Canal(double v) => (byte)Math.Clamp((int)Math.Round(v, MidpointRounding.AwayFromZero), 0, 255);
}

/// <summary>Dónde queda el punto de anclaje de un texto, a lo ancho de su caja.</summary>
public enum AlineacionHorizontal
{
    /// <summary>El punto es la orilla izquierda.</summary>
    Izquierda,

    /// <summary>El punto es el centro.</summary>
    Centro,

    /// <summary>El punto es la orilla derecha.</summary>
    Derecha
}

/// <summary>Dónde queda el punto de anclaje de un texto, a lo alto de la caja de su renglón.</summary>
public enum AlineacionVertical
{
    /// <summary>El punto es la orilla de arriba de la caja.</summary>
    Arriba,

    /// <summary>El punto es la mitad de la caja.</summary>
    Centro,

    /// <summary>El punto es la orilla de abajo de la caja (bajo los descendentes, no la línea base).</summary>
    Abajo
}

/// <summary>Una cosa que se pinta. Las de la escena van en el orden de pintado.</summary>
public abstract record Primitiva
{
    /// <summary>
    /// A qué parte del dibujo pertenece («superficie», «demandas», «ejes», «contorno», «rotulos»,
    /// «marco»…): para depurar, para el SVG (va como class) y por si la ventana quiere tratar una
    /// parte aparte. No cambia cómo se pinta.
    /// </summary>
    public string Capa { get; init; } = string.Empty;

    /// <summary>
    /// En la vista 3D, qué tan lejos del ojo queda (unidades de la escena; mayor = más lejos): la
    /// profundidad con que el pintor ordenó las caras y los puntos de demanda. Null en lo que va
    /// encima de todo y en los dibujos 2D.
    /// </summary>
    public double? Profundidad { get; init; }
}

/// <summary>Un polígono cerrado con relleno y borde.</summary>
/// <param name="Puntos">Los vértices, px (no se repite el primero).</param>
/// <param name="Relleno">El relleno; transparente si no lleva.</param>
/// <param name="Borde">El color del borde; transparente si no lleva.</param>
/// <param name="Grosor">El grosor del borde, px.</param>
public sealed record Poligono(IReadOnlyList<Punto2D> Puntos, Color32 Relleno, Color32 Borde, double Grosor) : Primitiva;

/// <summary>Un segmento de recta.</summary>
/// <param name="A">Un extremo, px.</param>
/// <param name="B">El otro extremo, px.</param>
/// <param name="Color">Su color.</param>
/// <param name="Grosor">Su grosor, px.</param>
/// <param name="Punteada">A trazos (4 px de trazo y 3 de hueco).</param>
public sealed record Linea(Punto2D A, Punto2D B, Color32 Color, double Grosor, bool Punteada = false) : Primitiva;

/// <summary>Una línea quebrada, sin relleno.</summary>
/// <param name="Puntos">Los vértices, px.</param>
/// <param name="Color">Su color.</param>
/// <param name="Grosor">Su grosor, px.</param>
/// <param name="Cerrada">El último vértice se une con el primero.</param>
public sealed record Polilinea(IReadOnlyList<Punto2D> Puntos, Color32 Color, double Grosor, bool Cerrada) : Primitiva;

/// <summary>Un círculo con relleno y borde.</summary>
/// <param name="Centro">El centro, px.</param>
/// <param name="Radio">El radio, px.</param>
/// <param name="Relleno">El relleno.</param>
/// <param name="Borde">El color del borde.</param>
/// <param name="Grosor">El grosor del borde, px.</param>
public sealed record Circulo(Punto2D Centro, double Radio, Color32 Relleno, Color32 Borde, double Grosor) : Primitiva;

/// <summary>Un texto de un renglón (ver el encabezado del archivo para el anclaje).</summary>
/// <param name="Posicion">El punto de anclaje, px.</param>
/// <param name="Cadena">El texto.</param>
/// <param name="Color">Su color.</param>
/// <param name="Tamano">El tamaño de la letra, px (FontSize).</param>
/// <param name="Horizontal">Qué orilla de la caja (o su centro) está en el punto, a lo ancho.</param>
/// <param name="Vertical">Qué orilla de la caja (o su mitad) está en el punto, a lo alto.</param>
/// <param name="Negrita">En negritas.</param>
public sealed record Texto(
    Punto2D Posicion, string Cadena, Color32 Color, double Tamano,
    AlineacionHorizontal Horizontal = AlineacionHorizontal.Izquierda, AlineacionVertical Vertical = AlineacionVertical.Arriba,
    bool Negrita = false) : Primitiva;

/// <summary>
/// Una imagen de pixeles puesta en el lienzo (la vista 3D de la malla de los modos y los desplazamientos, ronda 26): sus pixeles en
/// RGB (renglón por renglón, de arriba a abajo) para el EMF y el mismo dibujo en PNG para el SVG.
/// </summary>
/// <param name="Esquina">Su esquina de arriba a la izquierda en el lienzo, px.</param>
/// <param name="Ancho">Lo que mide a lo ancho en el lienzo, px.</param>
/// <param name="Alto">Lo que mide a lo alto en el lienzo, px.</param>
/// <param name="AnchoPx">Sus pixeles a lo ancho.</param>
/// <param name="AltoPx">Sus pixeles a lo alto.</param>
/// <param name="Rgb">Los pixeles, tres bytes cada uno.</param>
/// <param name="Png">El PNG de los mismos pixeles.</param>
public sealed record ImagenRgb(Punto2D Esquina, double Ancho, double Alto, int AnchoPx, int AltoPx, byte[] Rgb, byte[] Png) : Primitiva
{
    /// <summary>Lo que dibuja la imagen, como primitivas (no se pintan: para quien revise el dibujo, como las pruebas).</summary>
    public IReadOnlyList<Primitiva> Origen { get; init; } = Array.Empty<Primitiva>();
}

/// <summary>Un dibujo: el lienzo, su fondo y sus primitivas en el orden de pintado (la primera queda debajo).</summary>
public sealed class Escena2D
{
    /// <summary>Un lienzo vacío de ese tamaño, px.</summary>
    public Escena2D(double ancho, double alto)
    {
        Ancho = double.IsFinite(ancho) ? Math.Max(0, ancho) : 0;
        Alto = double.IsFinite(alto) ? Math.Max(0, alto) : 0;
    }

    /// <summary>Ancho del lienzo, px.</summary>
    public double Ancho { get; }

    /// <summary>Alto del lienzo, px.</summary>
    public double Alto { get; }

    /// <summary>El color del fondo (blanco si no se dice otro).</summary>
    public Color32 Fondo { get; init; } = Color32.Rgb(255, 255, 255);

    /// <summary>Las primitivas, en el orden de pintado.</summary>
    public List<Primitiva> Primitivas { get; } = new();
}

/// <summary>
/// Las medidas aproximadas de un texto con Segoe UI, la letra de la App: con ellas se acomodan los
/// rótulos sin medirlos en pantalla y el SVG pone la línea base donde la pondría WPF.
/// </summary>
/// <remarks>
/// Segoe UI tiene 2 210/2 048 = 1.079 em de ascenso y 514/2 048 = 0.251 em de descenso, sin
/// interlineado extra: la caja de un renglón mide 1.33 em (el Height de FormattedText) y la línea
/// base queda a 1.079 em de su orilla de arriba. El ancho promedio de una letra es de unos 0.56 em
/// (la misma cuenta que anchoTexto del programa original), y un poco más en negritas.
/// </remarks>
public static class MedidasDeTexto
{
    /// <summary>De la orilla de arriba de la caja a la línea base, em.</summary>
    public const double Ascenso = 1.079;

    /// <summary>De la línea base a la orilla de abajo de la caja, em.</summary>
    public const double Descenso = 0.251;

    /// <summary>El alto de la caja de un renglón, em.</summary>
    public const double AltoDeRenglon = Ascenso + Descenso;

    /// <summary>El ancho promedio de una letra, em.</summary>
    public const double AnchoPorLetra = 0.56;

    /// <summary>El ancho aproximado del texto, px.</summary>
    public static double Ancho(string cadena, double tamano, bool negrita = false) =>
        (cadena?.Length ?? 0) * tamano * (negrita ? AnchoPorLetra * 1.08 : AnchoPorLetra);

    /// <summary>Dónde queda su línea base, px (y).</summary>
    public static double LineaBase(Texto t) => t.Vertical switch
    {
        AlineacionVertical.Centro => t.Posicion.Y + ((Ascenso - (AltoDeRenglon / 2)) * t.Tamano),
        AlineacionVertical.Abajo => t.Posicion.Y - (Descenso * t.Tamano),
        _ => t.Posicion.Y + (Ascenso * t.Tamano)
    };

    /// <summary>
    /// El punto de anclaje que deja la línea base de un texto en <paramref name="lineaBase"/> con esa
    /// alineación vertical: para pasar a esta escena los textos que se acomodan por su línea base.
    /// </summary>
    public static double AnclaParaLineaBase(double lineaBase, double tamano, AlineacionVertical vertical) => vertical switch
    {
        AlineacionVertical.Centro => lineaBase - ((Ascenso - (AltoDeRenglon / 2)) * tamano),
        AlineacionVertical.Abajo => lineaBase + (Descenso * tamano),
        _ => lineaBase - (Ascenso * tamano)
    };

    /// <summary>La caja aproximada que ocupa el texto en el lienzo, px.</summary>
    public static (double X0, double Y0, double X1, double Y1) Caja(Texto t)
    {
        var ancho = Ancho(t.Cadena, t.Tamano, t.Negrita);
        var alto = AltoDeRenglon * t.Tamano;
        var x0 = t.Horizontal switch
        {
            AlineacionHorizontal.Centro => t.Posicion.X - (ancho / 2),
            AlineacionHorizontal.Derecha => t.Posicion.X - ancho,
            _ => t.Posicion.X
        };
        var y0 = t.Vertical switch
        {
            AlineacionVertical.Centro => t.Posicion.Y - (alto / 2),
            AlineacionVertical.Abajo => t.Posicion.Y - alto,
            _ => t.Posicion.Y
        };
        return (x0, y0, x0 + ancho, y0 + alto);
    }
}
