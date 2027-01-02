using System.Globalization;
using CadLink.Diseno.Graficos;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL LIENZO DE LOS DIBUJOS DEL REFUERZO: CENTIMETROS DE LA PIEZA A PIXELES, CON EL ESTILO DE
//  STRUCTURAL DESIGN
//
//  Los dibujos del refuerzo de los muros (DibujoDeRefuerzo) se arman como una escena 2D del motor
//  (Escena2D: poligonos, lineas, polilineas, circulos y textos en pixeles), la misma que ya pinta la
//  vista de la hoja en SVG (SvgDeEscena) y la memoria en EMF (EmfDeEscena). Aqui va lo comun:
//
//    - la escala: un dibujo esta a escala, k pixeles por centimetro, con el origen donde se diga;
//      x a la derecha y la altura (o la y de la seccion) hacia arriba;
//    - la paleta: la del papel de STRUCTURAL DESIGN (los colores de su tema claro; el dibujo es papel
//      blanco tambien con la app en oscuro): concreto plomo con su borde, la mamposteria en naranja
//      suave con sus juntas, las varillas longitudinales en rojo en los alzados y en negro en las
//      secciones, los estribos en azul, el refuerzo horizontal (varillas en las juntas, malla
//      electrosoldada y las horizontales de los muros de concreto) en verde, las grapas en naranja, el
//      aplanado de mortero en gris y las cotas en el gris oscuro de sus cotas;
//    - las cotas como las de sus secciones y alzados: la linea separada de la pieza, una auxiliar
//      corta hacia la pieza y otra mas corta hacia afuera, marcas a 45° y el texto sobre la linea (en
//      los tramos cortos, del otro lado); las cadenas verticales con el texto a la izquierda;
//    - los cortes del concreto que sigue (el zigzag de sus alzados) y el rayado de lo cortado.
//
//  Todo es opaco: el EMF del Word no tiene transparencia (los colores que en STRUCTURAL DESIGN van
//  translucidos, como la zona de los elementos de borde, van ya mezclados con el blanco).
//
//  Adaptado de desktop_app/src/components/views/cotasSeccion.tsx (Cota), AlzadoEstribos.tsx
//  (CadenaVertical, CorteVertical, CorteHorizontal) y desktop_app/src/index.css (la paleta) de
//  STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>La paleta del papel de los dibujos del refuerzo (la del tema claro de STRUCTURAL DESIGN, index.css).</summary>
internal static class PaletaDeRefuerzo
{
    public static readonly Color32 Papel = Color32.DeHex("#ffffff");
    public static readonly Color32 Concreto = Color32.DeHex("#dcdee1");          // --sb-col-concreto
    public static readonly Color32 BordeConcreto = Color32.DeHex("#5b6470");     // --sb-col-borde
    public static readonly Color32 LineaConcreto = Color32.DeHex("#4b5563");     // --sb-concrete-line (cortes)
    public static readonly Color32 Ladrillo = Color32.DeHex("#f6d3b0");          // --sb-plano-ladrillo
    public static readonly Color32 Junta = Color32.DeHex("#9e5b1c");             // --sb-wall-alb-stroke
    public static readonly Color32 Mortero = Color32.DeHex("#ebebe8");           // --sb-plano-sobrecimiento (aplanado)
    public static readonly Color32 BordeMortero = Color32.DeHex("#8a8886");      // --sb-piedra
    public static readonly Color32 BarraAlzado = Color32.DeHex("#a3181f");       // --sb-corrida
    public static readonly Color32 BarraSeccion = Color32.DeHex("#111111");      // --sb-col-barra
    public static readonly Color32 Estribo = Color32.DeHex("#3d5ba9");           // --sb-col-estribo
    public static readonly Color32 Horizontal = Color32.DeHex("#4c8630");        // --sb-col-estribo-comp
    public static readonly Color32 Grapa = Color32.DeHex("#ce5812");             // --sb-col-grapa
    public static readonly Color32 Cota = Color32.DeHex("#374151");              // --sb-cota
    public static readonly Color32 Texto = Color32.DeHex("#1f2328");             // --sb-text
    public static readonly Color32 Tenue = Color32.DeHex("#6b7280");             // --sb-text-dim
    public static readonly Color32 Falla = Color32.DeHex("#dc2626");             // --sb-fail
    public static readonly Color32 Fijador = Color32.DeHex("#1f2328");

    // La zona de los elementos de borde de sus alzados, rgba(14,165,233,0.10), ya sobre el blanco.
    public static readonly Color32 ZonaDeBorde = Color32.DeHex("#e7f6fd");
}

/// <summary>Un dibujo a escala en una escena 2D: cm de la pieza (y hacia arriba) a px del lienzo (y hacia abajo).</summary>
internal sealed class LienzoDeDetalle
{
    /// <summary>La letra de las cotas y los rotulos, px (la de STRUCTURAL DESIGN con el zoom de su ventana).</summary>
    public const double Letra = 10.5;

    /// <summary>La de los titulos de cada dibujo, px.</summary>
    public const double LetraTitulo = 11.5;

    // Las medidas de las cotas de STRUCTURAL DESIGN, px: auxiliar hacia la pieza y hacia afuera, la marca.
    private const double AuxAdentro = 7;
    private const double AuxAfuera = 3;
    private const double Marca = 3;

    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly double _x0;
    private readonly double _y0;

    /// <param name="ancho">Ancho del lienzo, px.</param>
    /// <param name="alto">Alto del lienzo, px.</param>
    /// <param name="k">Pixeles por centimetro.</param>
    /// <param name="x0">Donde queda x = 0 en el lienzo, px.</param>
    /// <param name="y0">Donde queda y = 0 en el lienzo, px (y crece hacia arriba).</param>
    public LienzoDeDetalle(double ancho, double alto, double k, double x0, double y0)
    {
        Escena = new Escena2D(Math.Ceiling(ancho), Math.Ceiling(alto)) { Fondo = PaletaDeRefuerzo.Papel };
        K = k;
        _x0 = x0;
        _y0 = y0;
    }

    public Escena2D Escena { get; }

    /// <summary>Pixeles por centimetro.</summary>
    public double K { get; }

    public double X(double x) => _x0 + (x * K);

    public double Y(double y) => _y0 - (y * K);

    public Punto2D P(double x, double y) => new(X(x), Y(y));

    public Punto2D P(P2 p) => new(X(p.X), Y(p.Y));

    // ---------------------------------------------------------------- primitivas en cm

    public void Rect(double x0, double y0, double x1, double y1, Color32 relleno, Color32 borde, double grosor, string capa)
    {
        var (a, b) = (Math.Min(x0, x1), Math.Max(x0, x1));
        var (c, d) = (Math.Min(y0, y1), Math.Max(y0, y1));
        Escena.Primitivas.Add(new Poligono(new[] { P(a, c), P(b, c), P(b, d), P(a, d) }, relleno, borde, grosor) { Capa = capa });
    }

    public void Poligono(IEnumerable<P2> puntos, Color32 relleno, Color32 borde, double grosor, string capa) =>
        Escena.Primitivas.Add(new Poligono(puntos.Select(P).ToList(), relleno, borde, grosor) { Capa = capa });

    public void Linea(double x1, double y1, double x2, double y2, Color32 color, double grosor, string capa, bool punteada = false) =>
        Escena.Primitivas.Add(new Linea(P(x1, y1), P(x2, y2), color, grosor, punteada) { Capa = capa });

    public void Polilinea(IEnumerable<P2> puntos, Color32 color, double grosor, string capa, bool cerrada = false)
    {
        var p = puntos.Select(P).ToList();

        if (p.Count >= 2)
        {
            Escena.Primitivas.Add(new Polilinea(p, color, grosor, cerrada) { Capa = capa });
        }
    }

    /// <summary>Un circulo de radio <paramref name="radio"/> cm (al menos <paramref name="minimoPx"/> px).</summary>
    public void Circulo(double x, double y, double radio, Color32 relleno, string capa, double minimoPx = 0.8, Color32 borde = default, double grosor = 0) =>
        Escena.Primitivas.Add(new Circulo(P(x, y), Math.Max(minimoPx, radio * K), relleno, borde, grosor) { Capa = capa });

    // ---------------------------------------------------------------- en px

    public void LineaPx(double x1, double y1, double x2, double y2, Color32 color, double grosor, string capa, bool punteada = false) =>
        Escena.Primitivas.Add(new Linea(new Punto2D(x1, y1), new Punto2D(x2, y2), color, grosor, punteada) { Capa = capa });

    public void PolilineaPx(IEnumerable<Punto2D> puntos, Color32 color, double grosor, string capa) =>
        Escena.Primitivas.Add(new Polilinea(puntos.ToList(), color, grosor, false) { Capa = capa });

    /// <summary>Un punto relleno de <paramref name="radio"/> px, sin borde (el pie de una llamada).</summary>
    public void CirculoPx(double x, double y, double radio, Color32 relleno, string capa) =>
        Escena.Primitivas.Add(new Circulo(new Punto2D(x, y), radio, relleno, Color32.Transparente, 0) { Capa = capa });

    /// <summary>
    /// Un texto; con <paramref name="halo"/> lleva debajo un rectangulo del color del papel (el halo de
    /// STRUCTURAL DESIGN, para leerlo sobre el dibujo).
    /// </summary>
    public Texto Texto(double x, double y, string cadena, Color32 color, double tam = Letra, AlineacionHorizontal h = AlineacionHorizontal.Izquierda,
        AlineacionVertical v = AlineacionVertical.Centro, bool negrita = false, bool halo = false, string capa = "rotulos")
    {
        var t = new Texto(new Punto2D(x, y), cadena, color, tam, h, v, negrita) { Capa = capa };

        if (halo)
        {
            var (x0, y0, x1, y1) = MedidasDeTexto.Caja(t);
            Escena.Primitivas.Add(new Poligono(new[]
            {
                new Punto2D(x0 - 1.5, y0 + 1), new Punto2D(x1 + 1.5, y0 + 1), new Punto2D(x1 + 1.5, y1 - 1), new Punto2D(x0 - 1.5, y1 - 1),
            }, PaletaDeRefuerzo.Papel, Color32.Transparente, 0) { Capa = capa });
        }

        Escena.Primitivas.Add(t);
        return t;
    }

    /// <summary>El ancho que ocupa un texto, px.</summary>
    public static double Ancho(string cadena, double tam = Letra, bool negrita = false) => MedidasDeTexto.Ancho(cadena, tam, negrita);

    // ---------------------------------------------------------------- cotas (las de STRUCTURAL DESIGN)

    /// <summary>
    /// Cota horizontal de <paramref name="a"/> a <paramref name="b"/> (cm) en el renglon <paramref name="fila"/> (px):
    /// auxiliares cortas hacia la pieza (<paramref name="haciaArriba"/>: la pieza esta arriba de la linea) y hacia
    /// afuera, marcas a 45° y el texto sobre la linea; si no cabe en el tramo y es un tramo «non», del otro lado.
    /// </summary>
    public void CotaHorizontal(double a, double b, double fila, string texto, bool haciaArriba = true, int indice = 0, Color32? color = null)
    {
        var c = color ?? PaletaDeRefuerzo.Cota;
        var (xa, xb) = (X(Math.Min(a, b)), X(Math.Max(a, b)));
        var s = haciaArriba ? -1 : 1;
        LineaPx(xa, fila + (s * AuxAdentro), xa, fila - (s * AuxAfuera), c, 0.7, "cotas");
        LineaPx(xb, fila + (s * AuxAdentro), xb, fila - (s * AuxAfuera), c, 0.7, "cotas");
        LineaPx(xa, fila, xb, fila, c, 0.7, "cotas");

        foreach (var x in new[] { xa, xb })
        {
            LineaPx(x - Marca, fila + Marca, x + Marca, fila - Marca, c, 1, "cotas");
        }

        var corto = xb - xa < Ancho(texto) + 4;

        if (corto && indice % 2 == 1)
        {
            Texto((xa + xb) / 2, fila + (s * -1 * 1.25 * Letra), texto, c, Letra, AlineacionHorizontal.Centro, AlineacionVertical.Centro, capa: "cotas");
            return;
        }

        // El texto del lado de afuera de la linea, como el de las secciones (arriba si la pieza esta abajo).
        var y = haciaArriba ? fila + Marca + 1 : fila - Marca - 1;
        Texto((xa + xb) / 2, y, texto, c, Letra, AlineacionHorizontal.Centro, haciaArriba ? AlineacionVertical.Arriba : AlineacionVertical.Abajo, capa: "cotas");
    }

    /// <summary>
    /// Cadena vertical en la columna <paramref name="columna"/> (px): un tramo por cota (de y0 a y1, cm, con su
    /// texto horizontal a la izquierda), con las auxiliares y las marcas a 45° de STRUCTURAL DESIGN.
    /// </summary>
    public void CadenaVertical(IReadOnlyList<(double Desde, double Hasta, string Texto)> tramos, double columna, Color32? color = null)
    {
        var c = color ?? PaletaDeRefuerzo.Cota;
        var marcas = new SortedSet<double>();

        foreach (var (y0, y1, t) in tramos)
        {
            var (ya, yb) = (Y(y0), Y(y1));
            LineaPx(columna, ya, columna, yb, c, 0.7, "cotas");
            Texto(columna - 4, (ya + yb) / 2, t, c, Letra, AlineacionHorizontal.Derecha, AlineacionVertical.Centro, capa: "cotas");
            marcas.Add(Math.Round(y0, 6));
            marcas.Add(Math.Round(y1, 6));
        }

        foreach (var y in marcas)
        {
            var py = Y(y);
            LineaPx(columna - AuxAfuera, py, columna + AuxAdentro, py, c, 0.7, "cotas");
            LineaPx(columna - Marca, py + Marca, columna + Marca, py - Marca, c, 1, "cotas");
        }
    }

    /// <summary>Lo que ocupa a lo ancho una cadena vertical con sus textos, px.</summary>
    public static double AnchoDeCadena(IEnumerable<string> textos) => textos.Select(t => Ancho(t)).DefaultIfEmpty(0).Max() + 4 + AuxAfuera;

    /// <summary>
    /// Cota vertical de <paramref name="a"/> a <paramref name="b"/> (cm) en la columna <paramref name="columna"/> (px),
    /// con el texto a la derecha (<paramref name="textoALaDerecha"/>) o a la izquierda.
    /// </summary>
    public void CotaVertical(double a, double b, double columna, string texto, bool textoALaDerecha, Color32? color = null)
    {
        var c = color ?? PaletaDeRefuerzo.Cota;
        var (ya, yb) = (Y(a), Y(b));
        var s = textoALaDerecha ? -1 : 1;
        LineaPx(columna, ya, columna, yb, c, 0.7, "cotas");

        foreach (var y in new[] { ya, yb })
        {
            LineaPx(columna + (s * AuxAdentro), y, columna - (s * AuxAfuera), y, c, 0.7, "cotas");
            LineaPx(columna - Marca, y + Marca, columna + Marca, y - Marca, c, 1, "cotas");
        }

        // En un tramo corto (la junta de 1 cm) el texto quedaria sobre las marcas: va mas afuera.
        var aparte = Math.Abs(yb - ya) < Letra + 4 ? Marca + AuxAfuera + 4 : 5;
        Texto(columna + (textoALaDerecha ? aparte : -aparte), (ya + yb) / 2, texto, c, Letra,
            textoALaDerecha ? AlineacionHorizontal.Izquierda : AlineacionHorizontal.Derecha, AlineacionVertical.Centro, capa: "cotas");
    }

    // ---------------------------------------------------------------- cortes y rayados

    /// <summary>El corte horizontal del concreto (o del muro) que sigue, en la altura <paramref name="y"/> (cm), de xa a xb.</summary>
    public void CorteHorizontal(double y, double xa, double xb)
    {
        var (a, b, py) = (X(Math.Min(xa, xb)), X(Math.Max(xa, xb)), Y(y));
        var m = (a + b) / 2;
        PolilineaPx(new[]
        {
            new Punto2D(a, py), new Punto2D(m - 5, py), new Punto2D(m - 2, py - 4), new Punto2D(m + 2, py + 4), new Punto2D(m + 5, py), new Punto2D(b, py),
        }, PaletaDeRefuerzo.LineaConcreto, 0.7, "cortes");
    }

    /// <summary>El corte vertical del concreto que sigue, en <paramref name="x"/> (cm), de ya a yb.</summary>
    public void CorteVertical(double x, double ya, double yb)
    {
        var (py0, py1, px) = (Y(Math.Max(ya, yb)), Y(Math.Min(ya, yb)), X(x));
        var m = (py0 + py1) / 2;
        var d = Math.Min(5, Math.Abs(py1 - py0) / 4);
        PolilineaPx(new[]
        {
            new Punto2D(px, py0), new Punto2D(px, m - d), new Punto2D(px - 4, m - (d * 0.4)), new Punto2D(px + 4, m + (d * 0.4)),
            new Punto2D(px, m + d), new Punto2D(px, py1),
        }, PaletaDeRefuerzo.LineaConcreto, 0.7, "cortes");
    }

    /// <summary>
    /// El rayado a 45° de lo cortado (el «ladrillo cortado» de STRUCTURAL DESIGN, ANSI31) dentro de un
    /// rectangulo (cm), con lineas cada <paramref name="pasoPx"/> pixeles.
    /// </summary>
    public void Rayado(double x0, double y0, double x1, double y1, Color32 color, double pasoPx = 4.5, double grosor = 0.45)
    {
        var (a, b) = (X(Math.Min(x0, x1)), X(Math.Max(x0, x1)));
        var (c, d) = (Y(Math.Max(y0, y1)), Y(Math.Min(y0, y1)));

        if (b - a < 0.5 || d - c < 0.5)
        {
            return;
        }

        // Rectas x + y = q (en px, con y hacia abajo: suben a la derecha, «/»), recortadas al rectangulo.
        var paso = pasoPx * Math.Sqrt(2);

        for (var q = Math.Ceiling((a + c) / paso) * paso; q <= b + d; q += paso)
        {
            // x = q − y, con y de c (arriba) a d (abajo).
            var ya = Math.Max(c, q - b);
            var yb = Math.Min(d, q - a);

            if (yb - ya > 0.3)
            {
                LineaPx(q - ya, ya, q - yb, yb, color, grosor, "rayado");
            }
        }
    }

    /// <summary>Un numero para una cota en cm: «15», «7.5», «15.2».</summary>
    public static string Cm(double v)
    {
        var r = Math.Round(v, 1);
        return (r == 0 ? 0 : r).ToString("0.#", Inv);
    }

    /// <summary>Un numero con hasta dos decimales.</summary>
    public static string N2(double v)
    {
        var r = Math.Round(v, 2);
        return (r == 0 ? 0 : r).ToString("0.##", Inv);
    }
}
