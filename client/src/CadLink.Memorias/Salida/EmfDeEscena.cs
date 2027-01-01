using System.Text;
using CadLink.Diseno.Graficos;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LAS ESCENAS DEL MOTOR COMO EMF, PARA EL WORD
//
//  Word abre un EMF (Enhanced Metafile, [MS-EMF]) sin complementos y lo dibuja como vector: se ve
//  nitido con cualquier zoom, al imprimir y en el PDF, como las imagenes de Excel que ya pega la
//  memoria (ImagenVectorial). Aqui se escribe desde cero, registro por registro, la escena 2D del
//  motor (Escena2D: poligonos, lineas, polilineas, circulos y textos en pixeles), con lo basico de
//  GDI, que entiende cualquier lector de EMF:
//
//    EMR_HEADER           el marco del dibujo en centesimas de milimetro y un aparato de
//                         referencia de 100 puntos por milimetro (21 600 × 27 900 en 216 × 279 mm):
//                         con MM_TEXT cada unidad es 0.01 mm, asi el marco y las coordenadas son los
//                         mismos numeros y el dibujo mide en el papel lo que dice su marco;
//    EMR_SETMAPMODE, EMR_SETBKMODE, EMR_SETPOLYFILLMODE   MM_TEXT, textos sin fondo y WINDING
//                         (el «nonzero» del SVG);
//    EMR_CREATEBRUSHINDIRECT, EMR_CREATEPEN, EMR_EXTCREATEFONTINDIRECTW   las brochas, plumas y
//                         letras, en dos casillas cada una (1 y 2, 3 y 4, 5 y 6): la nueva se crea
//                         en la casilla libre y se selecciona, y la anterior, ya sin seleccionar, se
//                         borra (GDI no borra un objeto seleccionado). Sin relleno o sin borde se
//                         selecciona NULL_BRUSH o NULL_PEN; al final, NULL_BRUSH, NULL_PEN y
//                         SYSTEM_FONT, y se borran los ultimos. Todo objeto se selecciona y se borra;
//    EMR_RECTANGLE        el fondo de cada escena;
//    EMR_POLYGON16        un poligono con su relleno y su borde; EMR_POLYLINE16 una linea o una
//                         polilinea (la cerrada repite su primer punto); EMR_POLYPOLYLINE16 una
//                         linea punteada, un tramo por trazo; EMR_ELLIPSE un circulo;
//    EMR_SETTEXTCOLOR, EMR_SETTEXTALIGN, EMR_EXTTEXTOUTW   cada texto por su linea base
//                         (TA_BASELINE) y a la izquierda, al centro o a la derecha de su punto, que
//                         es como lo pone el SVG (SvgDeEscena con MedidasDeTexto), con Arial y el
//                         avance de cada letra (el de Arial, que es el de Helvetica);
//    EMR_SETSTRETCHBLTMODE, EMR_STRETCHDIBITS   una imagen de pixeles (ImagenRgb: la deformada con su malla de los modos y de los
//                         desplazamientos, ronda 26) como DIB de 24 bits en su rectangulo, escalada con HALFTONE;
//    EMR_EOF.
//  Cada registro mide un multiplo de 4 bytes; el encabezado dice cuantos bytes y cuantos registros
//  lleva el archivo y cuantas casillas de objetos usa.
//
//  LA TRANSPARENCIA. GDI no tiene transparencia: lo que pinta un EMF es opaco. La escena si la usa:
//  la superficie es translucida (opacidad 0.82), las aristas de su malla tambien (0.16) y el
//  contorno Mx–My lleva un relleno muy tenue (0.06). Para que el papel se vea como la pantalla:
//    - lo que se pinta con el pintor (lo que trae Profundidad: las caras de la superficie y las
//      demandas) va con el color que da la pantalla: cada cara, con el de su centroide, que es el
//      fondo y encima, en orden, cada poligono anterior que cubre ese punto y la cara misma, cada
//      uno con su opacidad. Asi la cara de atras tiñe a la de adelante como en la pantalla; lo que
//      ya no se ve son las aristas de atras. La arista de cada cara, mezclada sobre su color;
//    - una demanda que queda detras de caras translucidas (dentro de la superficie) va con el color
//      con que se ve a traves de ellas, justo despues de la ultima que la tapa: se ve tenue, como en
//      la pantalla, en lugar de quedar escondida;
//    - un poligono sin profundidad con relleno translucido (el contorno Mx–My) pinta su relleno
//      debajo de todo, enseguida del fondo y mezclado con el, y su borde en su lugar: la rejilla se
//      sigue viendo a traves de el;
//    - lo demas que fuera translucido (en los dibujos de ahora no hay), mezclado sobre el fondo.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una escena del motor puesta en el lienzo del dibujo, con su esquina de arriba a la izquierda en px.</summary>
/// <param name="Escena">La escena.</param>
/// <param name="X">Donde va su orilla izquierda en el lienzo, px.</param>
/// <param name="Y">Donde va su orilla de arriba, px.</param>
public readonly record struct EscenaEnLienzo(Escena2D Escena, double X, double Y);

/// <summary>Escribe escenas 2D del motor como un EMF que Word abre sin complementos (ver el encabezado del archivo).</summary>
public static class EmfDeEscena
{
    /// <summary>Unidades del EMF por milimetro: cada unidad logica es una centesima de milimetro, la del marco.</summary>
    public const int UnidadesPorMm = 100;

    /// <summary>La letra de los textos: la de la memoria, y la que trae cualquier Windows y cualquier Mac.</summary>
    public const string Letra = "Arial";

    // Los registros que se escriben ([MS-EMF] 2.1.1).
    private const uint EmrHeader = 1, EmrEof = 14, EmrSetMapMode = 17, EmrSetBkMode = 18, EmrSetPolyFillMode = 19, EmrSetTextAlign = 22,
        EmrSetTextColor = 24, EmrSelectObject = 37, EmrCreatePen = 38, EmrCreateBrushIndirect = 39, EmrDeleteObject = 40, EmrEllipse = 42,
        EmrRectangle = 43, EmrSetStretchBltMode = 21, EmrStretchDiBits = 81, EmrExtCreateFontIndirectW = 82, EmrExtTextOutW = 84, EmrPolygon16 = 86, EmrPolyline16 = 87, EmrPolyPolyline16 = 90;

    // Los objetos de Windows que se seleccionan para soltar los propios ([MS-EMF] 2.1.31).
    private const uint NullBrush = 0x80000005, NullPen = 0x80000008, SystemFont = 0x8000000D;

    // Las casillas de los objetos: dos para brochas, dos para plumas y dos para letras (la 0 es del archivo).
    private const int Casillas = 7;

    // El aparato de referencia: una hoja carta a 100 puntos por milimetro.
    private const int AparatoMmX = 216, AparatoMmY = 279;

    // TA_BASELINE y TA_LEFT, TA_CENTER o TA_RIGHT ([MS-WMF] 2.1.2.3).
    private const uint TaBaseline = 24, TaCenter = 6, TaRight = 2;

    // Lo que sube y baja Arial desde su linea base, em (para la caja de cada texto).
    private const double AscensoArial = 0.905, DescensoArial = 0.212;

    /// <summary>
    /// El EMF de las escenas en un lienzo de <paramref name="anchoPx"/> × <paramref name="altoPx"/> px que mide
    /// <paramref name="anchoPt"/> puntos de ancho en el papel (el alto, en proporcion).
    /// </summary>
    /// <param name="escenas">Las escenas con su lugar en el lienzo, en el orden en que se pintan.</param>
    /// <param name="anchoPx">Ancho del lienzo, px.</param>
    /// <param name="altoPx">Alto del lienzo, px.</param>
    /// <param name="anchoPt">Lo que mide a lo ancho en el papel, pt.</param>
    /// <param name="descripcion">El nombre del dibujo, para la descripcion del encabezado.</param>
    /// <exception cref="ArgumentException">Si el lienzo no tiene medidas o no cabe en las coordenadas de 16 bits (327 mm).</exception>
    public static byte[] Escribir(IReadOnlyList<EscenaEnLienzo> escenas, double anchoPx, double altoPx, double anchoPt, string descripcion = "")
    {
        ArgumentNullException.ThrowIfNull(escenas);

        if (!(anchoPx >= 1 && altoPx >= 1 && anchoPt > 0) || !double.IsFinite(anchoPx * altoPx * anchoPt))
        {
            throw new ArgumentException("El lienzo del dibujo no tiene medidas.");
        }

        // Unidades (0.01 mm) por px.
        var k = anchoPt / 72.0 * 25.4 * UnidadesPorMm / anchoPx;
        var ancho = (int)Math.Round(anchoPx * k);
        var alto = (int)Math.Round(altoPx * k);

        if (ancho > short.MaxValue || alto > short.MaxValue)
        {
            throw new ArgumentException($"El dibujo mide {ancho / 100.0:0} × {alto / 100.0:0} mm: no cabe en las coordenadas del EMF (hasta 327 mm).");
        }

        var r = new Registros();
        Encabezado(r, ancho, alto, descripcion);
        r.Entero(EmrSetMapMode, 1);       // MM_TEXT
        r.Entero(EmrSetBkMode, 1);        // TRANSPARENT
        r.Entero(EmrSetPolyFillMode, 2);  // WINDING

        var dc = new Contexto(r);

        foreach (var e in escenas)
        {
            if (e.Escena is null)
            {
                continue;
            }

            var lienzo = new Lienzo(e.X, e.Y, k);

            // El fondo: un rectangulo sin borde (GDI no pinta su orilla derecha ni la de abajo: va una unidad de mas).
            dc.Brocha(Opaco(e.Escena.Fondo));
            dc.Pluma(null, 0);
            r.Empezar(EmrRectangle);
            r.Rect(lienzo.X(0), lienzo.Y(0), lienzo.X(e.Escena.Ancho) + 1, lienzo.Y(e.Escena.Alto) + 1);
            r.Terminar();

            foreach (var p in Opacas(e.Escena))
            {
                Pintar(r, dc, lienzo, p);
            }
        }

        dc.Soltar();
        r.Empezar(EmrEof);
        r.U(0);    // nPalEntries
        r.U(16);   // offPalEntries: donde irian, sin paleta
        r.U(20);   // SizeLast: el tamaño de este registro
        r.Terminar();
        return r.Cerrar();
    }

    // ---------------------------------------------------------------- la escena en opaco

    private readonly record struct Rgb(byte R, byte G, byte B)
    {
        public uint ColorRef => (uint)(R | (G << 8) | (B << 16));
    }

    private abstract record Pintura;

    private sealed record PinturaPoligono(IReadOnlyList<Punto2D> Puntos, Rgb? Relleno, Rgb? Borde, double Grosor) : Pintura;

    private sealed record PinturaTrazo(IReadOnlyList<Punto2D> Puntos, Rgb Color, double Grosor, bool Punteada) : Pintura;

    private sealed record PinturaCirculo(Punto2D Centro, double Radio, Rgb? Relleno, Rgb? Borde, double Grosor) : Pintura;

    private sealed record PinturaTexto(Texto Texto, Rgb Color) : Pintura;

    private sealed record PinturaImagen(ImagenRgb Imagen) : Pintura;

    private static Rgb Opaco(Color32 c) => new(c.R, c.G, c.B);

    private static Rgb Redondo((double R, double G, double B) c) => new(Canal(c.R), Canal(c.G), Canal(c.B));

    private static byte Canal(double v) => (byte)Math.Clamp((int)Math.Round(v, MidpointRounding.AwayFromZero), 0, 255);

    /// <summary>«c» con su opacidad sobre «abajo», como lo compone la pantalla.</summary>
    private static (double R, double G, double B) Sobre(Color32 c, (double R, double G, double B) abajo)
    {
        var a = c.A / 255.0;
        return ((c.R * a) + (abajo.R * (1 - a)), (c.G * a) + (abajo.G * (1 - a)), (c.B * a) + (abajo.B * (1 - a)));
    }

    private static (double R, double G, double B) Doble(Color32 c) => (c.R, c.G, c.B);

    /// <summary>
    /// Las primitivas de la escena ya opacas, en el orden en que van al EMF (ver «LA TRANSPARENCIA» en el
    /// encabezado del archivo).
    /// </summary>
    private static List<Pintura> Opacas(Escena2D e)
    {
        var fondo = Doble(e.Fondo);
        var prim = e.Primitivas;
        var res = new List<Pintura>(prim.Count + 8);

        static bool Translucido(Color32 c) => c.A is > 0 and < 255;

        // Los rellenos translucidos sin profundidad, debajo de todo.
        foreach (var p in prim)
        {
            if (p is Poligono { Profundidad: null } g && Translucido(g.Relleno) && g.Puntos.Count >= 3)
            {
                res.Add(new PinturaPoligono(g.Puntos, Redondo(Sobre(g.Relleno, fondo)), null, 0));
            }
        }

        // Los poligonos ya pintados, con su caja, para componer el color de los que siguen.
        var pintados = new List<(Poligono Poligono, Caja Caja)>(prim.Count);

        // Las demandas tapadas: se pintan despues de la ultima cara que las tapa (por su indice).
        var despues = new Dictionary<int, List<Pintura>>();

        for (var i = 0; i < prim.Count; i++)
        {
            switch (prim[i])
            {
                case Poligono g when g.Puntos.Count >= 3:
                {
                    (double R, double G, double B)? relleno = null;

                    if (g.Relleno.Visible)
                    {
                        if (!Translucido(g.Relleno))
                        {
                            relleno = Doble(g.Relleno);
                        }
                        else if (g.Profundidad is not null)
                        {
                            // El color de la pantalla en su centroide: el fondo y lo que ya se pinto ahi.
                            var punto = Centroide(g.Puntos);
                            var abajo = fondo;

                            foreach (var (q, caja) in pintados)
                            {
                                if (caja.Contiene(punto) && Dentro(q.Puntos, punto))
                                {
                                    abajo = Sobre(q.Relleno, abajo);
                                }
                            }

                            relleno = Sobre(g.Relleno, abajo);
                        }

                        pintados.Add((g, Caja.De(g.Puntos)));
                    }

                    // El relleno translucido sin profundidad ya va abajo de todo: aqui, solo su borde.
                    Rgb? propio = relleno is { } x ? Redondo(x) : null;
                    Rgb? borde = null;

                    if (g.Borde.Visible && g.Grosor > 0)
                    {
                        // La arista va sobre lo que se pinto de su poligono (el de abajo de todo, si es 2D translucido).
                        var debajo = propio ?? (Translucido(g.Relleno) ? Redondo(Sobre(g.Relleno, fondo)) : Redondo(fondo));
                        borde = Translucido(g.Borde) ? Redondo(Sobre(g.Borde, (debajo.R, debajo.G, debajo.B))) : Opaco(g.Borde);
                    }

                    if (propio is not null || borde is not null)
                    {
                        res.Add(new PinturaPoligono(g.Puntos, propio, borde, g.Grosor));
                    }

                    break;
                }

                case Linea l when l.Color.Visible && l.Grosor > 0:
                    res.Add(new PinturaTrazo(new[] { l.A, l.B }, Redondo(Sobre(l.Color, fondo)), l.Grosor, l.Punteada));
                    break;

                case Polilinea q when q.Color.Visible && q.Grosor > 0 && q.Puntos.Count >= 2:
                    res.Add(new PinturaTrazo(q.Cerrada ? q.Puntos.Append(q.Puntos[0]).ToArray() : q.Puntos, Redondo(Sobre(q.Color, fondo)), q.Grosor, false));
                    break;

                case Circulo c when c.Radio > 0 && (c.Relleno.Visible || (c.Borde.Visible && c.Grosor > 0)):
                {
                    var relleno = c.Relleno.Visible ? Sobre(c.Relleno, fondo) : ((double, double, double)?)null;
                    var borde = c.Borde.Visible && c.Grosor > 0 ? Sobre(c.Borde, relleno ?? fondo) : ((double, double, double)?)null;
                    var ultima = -1;

                    // Una demanda del pintor que tapan caras translucidas que van despues: el color con
                    // que se ve a traves de ellas, y se pinta despues de la ultima.
                    if (c.Profundidad is not null)
                    {
                        for (var j = i + 1; j < prim.Count; j++)
                        {
                            if (prim[j] is Poligono { Profundidad: not null } q && q.Relleno.Visible && q.Puntos.Count >= 3
                                && Caja.De(q.Puntos).Contiene(c.Centro) && Dentro(q.Puntos, c.Centro))
                            {
                                relleno = relleno is { } rr ? Sobre(q.Relleno, rr) : null;
                                borde = borde is { } bb ? Sobre(q.Relleno, bb) : null;
                                ultima = j;
                            }
                        }
                    }

                    var pc = new PinturaCirculo(c.Centro, c.Radio, relleno is { } r1 ? Redondo(r1) : null, borde is { } b1 ? Redondo(b1) : null, c.Grosor);

                    if (ultima < 0)
                    {
                        res.Add(pc);
                    }
                    else
                    {
                        if (!despues.TryGetValue(ultima, out var lista))
                        {
                            despues[ultima] = lista = new List<Pintura>();
                        }

                        lista.Add(pc);
                    }

                    break;
                }

                case Texto t when t.Color.Visible && !string.IsNullOrEmpty(t.Cadena) && t.Tamano > 0:
                    res.Add(new PinturaTexto(t, Redondo(Sobre(t.Color, fondo))));
                    break;

                case ImagenRgb im when im.AnchoPx > 0 && im.AltoPx > 0 && im.Rgb.Length >= im.AnchoPx * im.AltoPx * 3 && im.Ancho > 0 && im.Alto > 0:
                    res.Add(new PinturaImagen(im));
                    break;
            }

            if (despues.TryGetValue(i, out var luego))
            {
                res.AddRange(luego);
            }
        }

        return res;
    }

    private readonly record struct Caja(double X0, double Y0, double X1, double Y1)
    {
        public static Caja De(IReadOnlyList<Punto2D> p)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;

            foreach (var q in p)
            {
                x0 = Math.Min(x0, q.X);
                y0 = Math.Min(y0, q.Y);
                x1 = Math.Max(x1, q.X);
                y1 = Math.Max(y1, q.Y);
            }

            return new Caja(x0, y0, x1, y1);
        }

        public bool Contiene(Punto2D q) => q.X >= X0 && q.X <= X1 && q.Y >= Y0 && q.Y <= Y1;
    }

    private static Punto2D Centroide(IReadOnlyList<Punto2D> p)
    {
        double x = 0, y = 0;

        foreach (var q in p)
        {
            x += q.X;
            y += q.Y;
        }

        return new Punto2D(x / p.Count, y / p.Count);
    }

    /// <summary>¿El punto cae dentro del poligono? (cruces de un rayo horizontal).</summary>
    private static bool Dentro(IReadOnlyList<Punto2D> p, Punto2D q)
    {
        var dentro = false;

        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
        {
            if ((p[i].Y > q.Y) != (p[j].Y > q.Y)
                && q.X < ((p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y)) + p[i].X)
            {
                dentro = !dentro;
            }
        }

        return dentro;
    }

    // ---------------------------------------------------------------- los registros de cada pintura

    /// <summary>De px de una escena a unidades del EMF (0.01 mm).</summary>
    private readonly record struct Lienzo(double X0, double Y0, double K)
    {
        public int X(double px) => (int)Math.Round((X0 + px) * K, MidpointRounding.AwayFromZero);

        public int Y(double px) => (int)Math.Round((Y0 + px) * K, MidpointRounding.AwayFromZero);

        public int Largo(double px) => (int)Math.Round(px * K, MidpointRounding.AwayFromZero);
    }

    private static void Pintar(Registros r, Contexto dc, Lienzo l, Pintura p)
    {
        switch (p)
        {
            case PinturaPoligono g:
            {
                dc.Brocha(g.Relleno);
                dc.Pluma(g.Borde, g.Borde is null ? 0 : Math.Max(1, l.Largo(g.Grosor)));
                Puntos16(r, EmrPolygon16, g.Puntos, l, g.Borde is null ? 0 : l.Largo(g.Grosor));
                break;
            }

            case PinturaTrazo t:
            {
                var grosor = Math.Max(1, l.Largo(t.Grosor));
                dc.Brocha(null);
                dc.Pluma(t.Color, grosor);

                if (t.Punteada)
                {
                    Punteada(r, t.Puntos, l, grosor);
                }
                else
                {
                    Puntos16(r, EmrPolyline16, t.Puntos, l, grosor);
                }

                break;
            }

            case PinturaCirculo c:
            {
                var grosor = c.Borde is null ? 0 : Math.Max(1, l.Largo(c.Grosor));
                dc.Brocha(c.Relleno);
                dc.Pluma(c.Borde, grosor);
                var rad = c.Radio * l.K;
                r.Empezar(EmrEllipse);
                r.Rect((int)Math.Round((l.X0 + c.Centro.X) * l.K - rad), (int)Math.Round((l.Y0 + c.Centro.Y) * l.K - rad),
                    (int)Math.Round((l.X0 + c.Centro.X) * l.K + rad), (int)Math.Round((l.Y0 + c.Centro.Y) * l.K + rad));
                r.Terminar();
                break;
            }

            case PinturaTexto x:
                Texto(r, dc, l, x);
                break;

            case PinturaImagen im:
                Imagen(r, l, im.Imagen);
                break;
        }
    }

    /// <summary>
    /// EMR_STRETCHDIBITS: la imagen de pixeles (ronda 26) en su rectangulo, como DIB de 24 bits de abajo hacia arriba, con
    /// EMR_SETSTRETCHBLTMODE en HALFTONE para que Word la escale bien.
    /// </summary>
    private static void Imagen(Registros r, Lienzo l, ImagenRgb im)
    {
        r.Entero(EmrSetStretchBltMode, 4);
        var (x0, y0) = (l.X(im.Esquina.X), l.Y(im.Esquina.Y));
        var (x1, y1) = (l.X(im.Esquina.X + im.Ancho), l.Y(im.Esquina.Y + im.Alto));
        var (w, h) = (im.AnchoPx, im.AltoPx);
        var renglon = ((w * 3) + 3) / 4 * 4;
        r.Empezar(EmrStretchDiBits);
        r.Rect(x0, y0, x1 - 1, y1 - 1);
        r.W.Write(x0);
        r.W.Write(y0);
        r.W.Write(0);          // xSrc
        r.W.Write(0);          // ySrc
        r.W.Write(w);          // cxSrc
        r.W.Write(h);          // cySrc
        r.U(80);               // offBmiSrc
        r.U(40);               // cbBmiSrc
        r.U(120);              // offBitsSrc
        r.U((uint)(renglon * h));
        r.U(0);                // DIB_RGB_COLORS
        r.U(0x00CC0020);       // SRCCOPY
        r.W.Write(x1 - x0);    // cxDest
        r.W.Write(y1 - y0);    // cyDest

        // BITMAPINFOHEADER.
        r.U(40);
        r.W.Write(w);
        r.W.Write(h);
        r.W.Write((ushort)1);
        r.W.Write((ushort)24);
        r.U(0);
        r.U((uint)(renglon * h));
        r.W.Write(0);
        r.W.Write(0);
        r.U(0);
        r.U(0);

        var fila = new byte[renglon];

        for (var y = h - 1; y >= 0; y--)
        {
            for (var x = 0; x < w; x++)
            {
                var k = ((y * w) + x) * 3;
                fila[x * 3] = im.Rgb[k + 2];
                fila[(x * 3) + 1] = im.Rgb[k + 1];
                fila[(x * 3) + 2] = im.Rgb[k];
            }

            r.W.Write(fila);
        }

        r.Terminar();
    }

    /// <summary>EMR_POLYGON16 o EMR_POLYLINE16: la caja, cuantos puntos y los puntos (x, y de 16 bits).</summary>
    private static void Puntos16(Registros r, uint tipo, IReadOnlyList<Punto2D> puntos, Lienzo l, int grosor)
    {
        var xs = new short[puntos.Count];
        var ys = new short[puntos.Count];

        for (var i = 0; i < puntos.Count; i++)
        {
            xs[i] = Corto(l.X(puntos[i].X));
            ys[i] = Corto(l.Y(puntos[i].Y));
        }

        r.Empezar(tipo);
        Limites(r, xs, ys, grosor);
        r.U((uint)puntos.Count);

        for (var i = 0; i < puntos.Count; i++)
        {
            r.W.Write(xs[i]);
            r.W.Write(ys[i]);
        }

        r.Terminar();
    }

    /// <summary>Una linea punteada como la del SVG (4 px de trazo y 3 de hueco): EMR_POLYPOLYLINE16 con un tramo por trazo.</summary>
    private static void Punteada(Registros r, IReadOnlyList<Punto2D> puntos, Lienzo l, int grosor)
    {
        var tramos = new List<(Punto2D A, Punto2D B)>();

        for (var i = 0; i + 1 < puntos.Count; i++)
        {
            var (a, b) = (puntos[i], puntos[i + 1]);
            var largo = Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));

            for (var s = 0.0; s < largo; s += 7)
            {
                var t0 = s / largo;
                var t1 = Math.Min(largo, s + 4) / largo;
                tramos.Add((new Punto2D(a.X + ((b.X - a.X) * t0), a.Y + ((b.Y - a.Y) * t0)), new Punto2D(a.X + ((b.X - a.X) * t1), a.Y + ((b.Y - a.Y) * t1))));
            }
        }

        if (tramos.Count == 0)
        {
            return;
        }

        var xs = tramos.SelectMany(t => new[] { Corto(l.X(t.A.X)), Corto(l.X(t.B.X)) }).ToArray();
        var ys = tramos.SelectMany(t => new[] { Corto(l.Y(t.A.Y)), Corto(l.Y(t.B.Y)) }).ToArray();
        r.Empezar(EmrPolyPolyline16);
        Limites(r, xs, ys, grosor);
        r.U((uint)tramos.Count);
        r.U((uint)xs.Length);

        foreach (var _ in tramos)
        {
            r.U(2);
        }

        for (var i = 0; i < xs.Length; i++)
        {
            r.W.Write(xs[i]);
            r.W.Write(ys[i]);
        }

        r.Terminar();
    }

    /// <summary>La caja de unos puntos con la mitad del grosor de la pluma (los Bounds de cada registro, unidades del aparato).</summary>
    private static void Limites(Registros r, short[] xs, short[] ys, int grosor)
    {
        var m = (grosor + 1) / 2;
        r.Rect(xs.Min() - m, ys.Min() - m, xs.Max() + m, ys.Max() + m);
    }

    private static short Corto(int v) => (short)Math.Clamp(v, short.MinValue, short.MaxValue);

    /// <summary>
    /// Un texto: su letra, su color y su alineacion, y EMR_EXTTEXTOUTW con el punto en su linea base y
    /// el avance de cada letra (el de Arial): Word lo pone donde el SVG, con cualquier letra.
    /// </summary>
    private static void Texto(Registros r, Contexto dc, Lienzo l, PinturaTexto p)
    {
        var t = p.Texto;
        var em = Math.Max(1, l.Largo(t.Tamano));
        dc.Letra(em, t.Negrita);
        dc.ColorDeTexto(p.Color);
        dc.Alineacion(TaBaseline | t.Horizontal switch
        {
            AlineacionHorizontal.Centro => TaCenter,
            AlineacionHorizontal.Derecha => TaRight,
            _ => 0u,
        });

        var cadena = t.Cadena;
        var avances = Avances(cadena, em, t.Negrita);
        var total = avances.Sum();
        var x = l.X(t.Posicion.X);
        var y = l.Y(MedidasDeTexto.LineaBase(t));
        var x0 = t.Horizontal switch
        {
            AlineacionHorizontal.Centro => x - (total / 2),
            AlineacionHorizontal.Derecha => x - total,
            _ => x,
        };

        r.Empezar(EmrExtTextOutW);
        r.Rect(x0, y - (int)Math.Ceiling(AscensoArial * em), x0 + total, y + (int)Math.Ceiling(DescensoArial * em));
        r.U(1);                   // iGraphicsMode: GM_COMPATIBLE
        r.W.Write(1.0f);          // exScale: de unidades de la pagina a 0.01 mm (son las mismas)
        r.W.Write(1.0f);          // eyScale
        r.W.Write(x);             // EmrText.Reference
        r.W.Write(y);
        r.U((uint)cadena.Length); // Chars
        r.U(76);                  // offString: enseguida de este encabezado del registro
        r.U(0);                   // Options: ni ETO_OPAQUE ni ETO_CLIPPED (el rectangulo no se usa)
        r.Rect(0, 0, -1, -1);     // Rectangle: vacio, como lo escribe GDI
        var offDx = 76 + (((2 * cadena.Length) + 3) / 4 * 4);
        r.U((uint)offDx);

        foreach (var ch in cadena)
        {
            r.W.Write((ushort)ch);
        }

        r.Alinear();

        foreach (var a in avances)
        {
            r.W.Write(a);
        }

        r.Terminar();
    }

    /// <summary>
    /// El avance de cada caracter (UTF-16) en unidades, con las anchuras de Arial: se reparte el
    /// acumulado redondeado, para que el total no se desvie con el redondeo. La segunda mitad de un
    /// par sustituto avanza cero (el caracter completo va en la primera).
    /// </summary>
    private static int[] Avances(string s, int em, bool negrita)
    {
        var res = new int[s.Length];
        var acumulado = 0.0;
        var anterior = 0;

        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsLowSurrogate(s[i]) && i > 0 && char.IsHighSurrogate(s[i - 1]))
            {
                res[i] = 0;
                continue;
            }

            acumulado += AnchoArial(s[i], negrita) * em / 1000.0;
            var hasta = (int)Math.Round(acumulado, MidpointRounding.AwayFromZero);
            res[i] = hasta - anterior;
            anterior = hasta;
        }

        return res;
    }

    /// <summary>El ancho aproximado del texto con Arial, en las unidades de su em (para las pruebas y para acomodar).</summary>
    public static double AnchoEnArial(string s, double em, bool negrita = false) =>
        (s ?? string.Empty).Sum(ch => char.IsLowSurrogate(ch) ? 0 : AnchoArial(ch, negrita)) * em / 1000.0;

    // Las anchuras de Arial (las de Helvetica, con las que Arial se hizo compatible), en milesimas de em,
    // de la U+0020 a la U+007E: normal y negrita.
    private static readonly short[] Normal =
    {
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
    };

    private static readonly short[] Negrita =
    {
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584,
    };

    // Fuera del ASCII: los que salen en los dibujos y en los nombres de las combinaciones (normal, negrita).
    private static readonly Dictionary<char, (short Normal, short Negrita)> Otros = new()
    {
        ['\u00A0'] = (278, 278), ['°'] = (400, 400), ['·'] = (278, 278), ['×'] = (584, 584), ['²'] = (333, 333), ['³'] = (333, 333),
        ['±'] = (584, 584), ['µ'] = (556, 611), ['¿'] = (611, 611), ['¡'] = (333, 333), ['«'] = (556, 556), ['»'] = (556, 556),
        ['Á'] = (667, 722), ['É'] = (667, 667), ['Í'] = (278, 278), ['Ó'] = (778, 778), ['Ú'] = (722, 722), ['Ñ'] = (722, 722),
        ['Ü'] = (722, 722), ['á'] = (556, 556), ['é'] = (556, 556), ['í'] = (278, 278), ['ó'] = (556, 611), ['ú'] = (556, 611),
        ['ñ'] = (556, 611), ['ü'] = (556, 611), ['−'] = (584, 584), ['–'] = (556, 556), ['—'] = (1000, 1000), ['‘'] = (222, 278),
        ['’'] = (222, 278), ['“'] = (333, 500), ['”'] = (333, 500), ['•'] = (350, 350), ['…'] = (1000, 1000), ['≤'] = (549, 549),
        ['≥'] = (549, 549), ['∞'] = (713, 713), ['Δ'] = (668, 722), ['φ'] = (650, 650), ['ϕ'] = (650, 650),
    };

    private static double AnchoArial(char ch, bool negrita)
    {
        if (ch >= ' ' && ch <= '~')
        {
            return (negrita ? Negrita : Normal)[ch - ' '];
        }

        if (Otros.TryGetValue(ch, out var w))
        {
            return negrita ? w.Negrita : w.Normal;
        }

        // Lo demas, como una cifra: el ancho mas comun.
        return 556;
    }

    // ---------------------------------------------------------------- el encabezado

    /// <summary>
    /// EMR_HEADER con sus extensiones 1 y 2 (108 bytes) y la descripcion: los limites en unidades del
    /// aparato, el marco en 0.01 mm, la firma « EMF», la version 1.0, y el total de bytes y de
    /// registros, que se ponen al cerrar.
    /// </summary>
    private static void Encabezado(Registros r, int ancho, int alto, string descripcion)
    {
        var texto = "CadLink\0" + (descripcion ?? string.Empty).Replace('\0', ' ') + "\0\0";
        r.Empezar(EmrHeader);
        r.Rect(0, 0, ancho - 1, alto - 1);                  // Bounds, unidades del aparato (inclusive)
        r.Rect(0, 0, ancho, alto);                          // Frame, 0.01 mm
        r.U(0x464D4520);                                    // « EMF»
        r.U(0x00010000);                                    // Version
        r.MarcarTotales();                                  // Bytes y Records: al cerrar
        r.W.Write((ushort)Casillas);                        // Handles
        r.W.Write((ushort)0);                               // Reserved
        r.U((uint)texto.Length);                            // nDescription (caracteres)
        r.U(108);                                           // offDescription
        r.U(0);                                             // nPalEntries
        r.W.Write(AparatoMmX * UnidadesPorMm);              // Device: el aparato de referencia en sus puntos
        r.W.Write(AparatoMmY * UnidadesPorMm);
        r.W.Write(AparatoMmX);                              // Millimeters
        r.W.Write(AparatoMmY);
        r.U(0);                                             // cbPixelFormat
        r.U(0);                                             // offPixelFormat
        r.U(0);                                             // bOpenGL
        r.W.Write(AparatoMmX * 1000);                       // Micrometers
        r.W.Write(AparatoMmY * 1000);

        foreach (var ch in texto)
        {
            r.W.Write((ushort)ch);
        }

        r.Terminar();
    }

    // ---------------------------------------------------------------- los objetos de GDI

    /// <summary>
    /// Lo que esta seleccionado: brocha, pluma, letra, color y alineacion del texto. Solo se escribe lo
    /// que cambia; cada objeto nuevo se crea en la casilla libre de su clase y se selecciona, y el anterior
    /// se borra cuando ya no esta seleccionado.
    /// </summary>
    private sealed class Contexto
    {
        private readonly Registros _r;
        private readonly Clase _brochas = new(1, NullBrush);
        private readonly Clase _plumas = new(3, NullPen);
        private readonly Clase _letras = new(5, SystemFont);
        private Rgb? _colorDeTexto;
        private uint? _alineacion;

        public Contexto(Registros r) => _r = r;

        /// <summary>Las dos casillas de una clase de objeto y lo que tiene seleccionado (una clave; null = el de Windows).</summary>
        private sealed class Clase(int primera, uint deWindows)
        {
            public int Primera { get; } = primera;

            public uint DeWindows { get; } = deWindows;

            public int Casilla { get; set; }

            public string? Clave { get; set; }

            public bool Puesta { get; set; }
        }

        public void Brocha(Rgb? color) => Poner(_brochas, color is { } c ? "b" + c.ColorRef : null, casilla =>
        {
            _r.Empezar(EmrCreateBrushIndirect);
            _r.U((uint)casilla);
            _r.U(0);                 // BS_SOLID
            _r.U(color!.Value.ColorRef);
            _r.U(0);                 // sin trama
            _r.Terminar();
        });

        public void Pluma(Rgb? color, int grosor) => Poner(_plumas, color is { } c ? "p" + c.ColorRef + "|" + grosor : null, casilla =>
        {
            // PS_SOLID con ancho de mas de una unidad: pluma geometrica con puntas y esquinas redondas
            // (PS_ENDCAP_ROUND y PS_JOIN_ROUND, las de omision), como el SVG.
            _r.Empezar(EmrCreatePen);
            _r.U((uint)casilla);
            _r.U(0);                 // PS_SOLID
            _r.W.Write(grosor);      // ancho (x) y nada (y)
            _r.W.Write(0);
            _r.U(color!.Value.ColorRef);
            _r.Terminar();
        });

        public void Letra(int em, bool negrita) => Poner(_letras, "f" + em + (negrita ? "n" : string.Empty), casilla =>
        {
            _r.Empezar(EmrExtCreateFontIndirectW);
            _r.U((uint)casilla);
            LogFont(_r, em, negrita);
            _r.Terminar();
        });

        public void ColorDeTexto(Rgb c)
        {
            if (_colorDeTexto != c)
            {
                _r.Entero(EmrSetTextColor, c.ColorRef);
                _colorDeTexto = c;
            }
        }

        public void Alineacion(uint a)
        {
            if (_alineacion != a)
            {
                _r.Entero(EmrSetTextAlign, a);
                _alineacion = a;
            }
        }

        /// <summary>Al final: los de Windows seleccionados y los propios borrados.</summary>
        public void Soltar()
        {
            foreach (var c in new[] { _brochas, _plumas, _letras })
            {
                if (c.Casilla != 0)
                {
                    _r.Entero(EmrSelectObject, c.DeWindows);
                    _r.Entero(EmrDeleteObject, (uint)c.Casilla);
                    c.Casilla = 0;
                }
            }
        }

        private void Poner(Clase c, string? clave, Action<int> crear)
        {
            if (c.Puesta && c.Clave == clave)
            {
                return;
            }

            if (clave is null)
            {
                // Sin relleno o sin borde: el de Windows; el propio, ya sin seleccionar, se borra.
                _r.Entero(EmrSelectObject, c.DeWindows);

                if (c.Casilla != 0)
                {
                    _r.Entero(EmrDeleteObject, (uint)c.Casilla);
                    c.Casilla = 0;
                }
            }
            else
            {
                var nueva = c.Casilla == c.Primera ? c.Primera + 1 : c.Primera;
                crear(nueva);
                _r.Entero(EmrSelectObject, (uint)nueva);

                if (c.Casilla != 0)
                {
                    _r.Entero(EmrDeleteObject, (uint)c.Casilla);
                }

                c.Casilla = nueva;
            }

            c.Clave = clave;
            c.Puesta = true;
        }

        /// <summary>
        /// Un LogFontPanose de 320 bytes ([MS-EMF] 2.2.16): el LOGFONTW (alto negativo = el em, como el
        /// tamaño del SVG; peso 400 o 700; DEFAULT_CHARSET; VARIABLE_PITCH | FF_SWISS; Arial) y el
        /// nombre completo; lo demas en cero. Los lectores toman el LOGFONTW de los primeros 92 bytes.
        /// </summary>
        private static void LogFont(Registros r, int em, bool negrita)
        {
            r.W.Write(-em);                    // lfHeight
            r.W.Write(0);                      // lfWidth
            r.W.Write(0);                      // lfEscapement
            r.W.Write(0);                      // lfOrientation
            r.W.Write(negrita ? 700 : 400);    // lfWeight
            r.W.Write((byte)0);                // lfItalic
            r.W.Write((byte)0);                // lfUnderline
            r.W.Write((byte)0);                // lfStrikeOut
            r.W.Write((byte)1);                // lfCharSet: DEFAULT_CHARSET
            r.W.Write((byte)0);                // lfOutPrecision
            r.W.Write((byte)0);                // lfClipPrecision
            r.W.Write((byte)0);                // lfQuality
            r.W.Write((byte)0x22);             // lfPitchAndFamily
            Nombre(r, EmfDeEscena.Letra, 32);  // lfFaceName
            Nombre(r, EmfDeEscena.Letra + (negrita ? " Bold" : string.Empty), 64);  // FullName
            Nombre(r, string.Empty, 32);       // Style

            for (var i = 0; i < 6; i++)
            {
                r.U(0);                        // Version, StyleSize, Match, Reserved, VendorId, Culture
            }

            r.W.Write(new byte[12]);           // Panose (10) y el relleno (2)
        }

        private static void Nombre(Registros r, string s, int caracteres)
        {
            for (var i = 0; i < caracteres; i++)
            {
                r.W.Write(i < s.Length && i < caracteres - 1 ? (ushort)s[i] : (ushort)0);
            }
        }
    }

    // ---------------------------------------------------------------- escribir

    /// <summary>Los bytes del archivo, registro por registro: cada uno con su tipo y su tamaño, alineado a 4.</summary>
    private sealed class Registros
    {
        private readonly MemoryStream _ms = new(256 * 1024);
        private long _inicio;
        private long _totales = -1;

        public Registros() => W = new BinaryWriter(_ms, Encoding.Unicode, leaveOpen: true);

        /// <summary>El escritor (little endian, como pide el formato).</summary>
        public BinaryWriter W { get; }

        public int Cuantos { get; private set; }

        public void Empezar(uint tipo)
        {
            _inicio = _ms.Position;
            W.Write(tipo);
            W.Write(0u);
        }

        public void Terminar()
        {
            Alinear();
            var fin = _ms.Position;
            _ms.Position = _inicio + 4;
            W.Write((uint)(fin - _inicio));
            _ms.Position = fin;
            Cuantos++;
        }

        /// <summary>Rellena con ceros hasta el siguiente multiplo de 4 desde el principio del registro.</summary>
        public void Alinear()
        {
            while ((_ms.Position - _inicio) % 4 != 0)
            {
                W.Write((byte)0);
            }
        }

        public void U(uint v) => W.Write(v);

        public void Rect(int izquierda, int arriba, int derecha, int abajo)
        {
            W.Write(izquierda);
            W.Write(arriba);
            W.Write(derecha);
            W.Write(abajo);
        }

        /// <summary>Un registro de un solo entero (EMR_SETMAPMODE, EMR_SELECTOBJECT, EMR_SETTEXTCOLOR...): 12 bytes.</summary>
        public void Entero(uint tipo, uint valor)
        {
            Empezar(tipo);
            U(valor);
            Terminar();
        }

        /// <summary>Aqui van el total de bytes y el de registros del encabezado; se ponen al cerrar.</summary>
        public void MarcarTotales()
        {
            _totales = _ms.Position;
            U(0);
            U(0);
        }

        public byte[] Cerrar()
        {
            W.Flush();
            var total = _ms.Position;

            if (_totales >= 0)
            {
                _ms.Position = _totales;
                W.Write((uint)total);
                W.Write((uint)Cuantos);
                _ms.Position = total;
            }

            W.Flush();
            return _ms.ToArray();
        }
    }
}
