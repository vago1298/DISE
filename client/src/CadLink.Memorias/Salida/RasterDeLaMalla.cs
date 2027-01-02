using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA DEFORMADA CON SU MALLA Y SUS CONTORNOS, PINTADA PIXEL POR PIXEL (RONDA 26)
//
//  «Para las otras figuras de desplazamiento y modos de vibrar aplica el mismo mesh que en ETABS para que se vea profesional».
//  En las figuras de los modos (2.3.3) y de los desplazamientos (2.3.6 y 2.3.7), con «Líneas» y con «Extruido», la estructura (la
//  deformada y la sin deformar) ya no va como poligonos sueltos ordenados por el pintor: se pinta aqui, como una captura de ETABS
//  de la forma deformada con contornos:
//    - cada muro y cada losa partido en su malla (MallaDeAreas), opaco, y el color de cada pixel interpolado de los vertices de su
//      cuadrito (el contorno suave: sin escalones ni de un cuadrito a otro ni de un area a otra);
//    - las lineas de la malla delgadas y un poco mas oscuras (donde cambia el cuadrito dentro de una misma area) y la orilla de cada
//      area y de cada cara de un solido oscura (donde cambia el elemento), como las de ETABS;
//    - con «Líneas», las barras de su grosor y con el color de su |u| a lo largo, un poco adelante de los muros y losas en que estan
//      (un castillo en su muro se ve); con «Extruido», los prismas y las placas de SolidosDelModelo, con su luz;
//    - lo que tapa a que, con un z-buffer (no por el pintor: un muro y una losa que se cruzan, una trabe bajo su losa, quedan bien en
//      cualquier modelo) al doble de pixeles, y luego cada cuadro de 2 × 2 promediado (orillas sin escalones);
//    - la estructura sin deformar en gris claro debajo de todo, y el fondo blanco.
//  El resultado es una ImagenRgb en el mismo lugar del orden de pintado (el titulo, la escala de colores, la triada, el perfil de
//  distorsiones y los textos siguen como vector encima): en el Word va dentro del EMF (EMR_STRETCHDIBITS) y en la vista previa en el
//  SVG (PNG). A Resolucion pixeles por px del lienzo (unos 190 ppp en el papel). La imagen guarda, en Origen, los poligonos y lineas
//  que reemplazo (para revisar el dibujo).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Pinta la deformada con su malla (ver el encabezado del archivo).</summary>
public sealed class RasterDeLaMalla
{
    /// <summary>Pixeles de la imagen por px del lienzo.</summary>
    public const double Resolucion = 2;

    /// <summary>A cuantos pixeles por lado se pinta antes de promediar.</summary>
    public const int Submuestreo = 2;

    /// <summary>Que tan oscura va la linea de la malla respecto a su cuadrito.</summary>
    public const double OscuroMalla = 0.58;

    /// <summary>El color de la orilla de cada elemento.</summary>
    public static readonly Color32 Orilla = Color32.Rgb(34, 36, 42);

    /// <summary>Las capas que se pintan aqui (las de la estructura).</summary>
    public static readonly IReadOnlyList<string> Capas = new[] { "sin-deformar", "muro", "losa", "barra", "barra-extruida", "area-extruida" };

    private static readonly Color32 SinDeformar = Color32.Rgb(184, 190, 199);

    private readonly double _x0, _y0, _f;
    private readonly int _w, _h;
    private readonly float[] _z, _t, _luz;
    private readonly int[] _celda, _elemento;
    private readonly bool[] _gris;
    private readonly bool[] _sinOrilla;
    private int _celdas, _elementos;

    private RasterDeLaMalla(double x0, double y0, double ancho, double alto, double f)
    {
        (_x0, _y0, _f) = (x0, y0, f);
        _w = Math.Max(1, (int)Math.Ceiling(ancho * f));
        _h = Math.Max(1, (int)Math.Ceiling(alto * f));
        _z = new float[_w * _h];
        _t = new float[_w * _h];
        _luz = new float[_w * _h];
        _celda = new int[_w * _h];
        _elemento = new int[_w * _h];
        _gris = new bool[_w * _h];
        _sinOrilla = new bool[_w * _h];
        Array.Fill(_z, float.PositiveInfinity);
        Array.Fill(_celda, -1);
        Array.Fill(_elemento, -1);
    }

    /// <summary>Un punto del lienzo (px) con su profundidad y su valor de la escala.</summary>
    internal readonly record struct Vertice(double X, double Y, double Z, double T);

    /// <summary>Un numero nuevo de elemento (un area, una barra, una cara de un solido).</summary>
    internal int NuevoElemento() => _elementos++;

    internal int NuevaCelda() => _celdas++;

    /// <summary>Un triangulo de una celda de un elemento, con su luz; «sinOrilla»: no se le pinta orilla (las barras de «Líneas»).</summary>
    internal void Triangulo(Vertice a, Vertice b, Vertice c, double luz, int celda, int elemento, bool sinOrilla = false)
    {
        var (ax, ay, bx, by, cx, cy) = ((a.X - _x0) * _f, (a.Y - _y0) * _f, (b.X - _x0) * _f, (b.Y - _y0) * _f, (c.X - _x0) * _f, (c.Y - _y0) * _f);
        var area = ((bx - ax) * (cy - ay)) - ((by - ay) * (cx - ax));

        if (Math.Abs(area) < 1e-9)
        {
            return;
        }

        var minX = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx))));
        var maxX = Math.Min(_w - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
        var minY = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy))));
        var maxY = Math.Min(_h - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
        var inv = 1 / area;

        for (var y = minY; y <= maxY; y++)
        {
            var py = y + 0.5;

            for (var x = minX; x <= maxX; x++)
            {
                var px = x + 0.5;
                var w0 = (((bx - px) * (cy - py)) - ((by - py) * (cx - px))) * inv;
                var w1 = (((cx - px) * (ay - py)) - ((cy - py) * (ax - px))) * inv;
                var w2 = 1 - w0 - w1;

                if (w0 < -1e-7 || w1 < -1e-7 || w2 < -1e-7)
                {
                    continue;
                }

                var z = (float)((w0 * a.Z) + (w1 * b.Z) + (w2 * c.Z));
                var k = (y * _w) + x;

                if (z < _z[k])
                {
                    _z[k] = z;
                    _t[k] = (float)((w0 * a.T) + (w1 * b.T) + (w2 * c.T));
                    _luz[k] = (float)luz;
                    _celda[k] = celda;
                    _elemento[k] = elemento;
                    _sinOrilla[k] = sinOrilla;
                }
            }
        }
    }

    /// <summary>Un poligono convexo (o casi) de una celda, en abanico.</summary>
    internal void Poligono(IReadOnlyList<Vertice> v, double luz, int celda, int elemento)
    {
        for (var k = 1; k + 1 < v.Count; k++)
        {
            Triangulo(v[0], v[k], v[k + 1], luz, celda, elemento);
        }
    }

    /// <summary>Una barra de «Líneas»: un rectangulo de «grosor» px del lienzo entre sus puntas.</summary>
    internal void Barra(Vertice a, Vertice b, double grosor, int elemento)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var l = Math.Sqrt((dx * dx) + (dy * dy));

        if (l < 1e-9)
        {
            return;
        }

        var (nx, ny) = (-dy / l * grosor / 2, dx / l * grosor / 2);
        var (ex, ey) = (dx / l * grosor / 4, dy / l * grosor / 4);
        var a1 = a with { X = a.X + nx - ex, Y = a.Y + ny - ey };
        var a2 = a with { X = a.X - nx - ex, Y = a.Y - ny - ey };
        var b1 = b with { X = b.X + nx + ex, Y = b.Y + ny + ey };
        var b2 = b with { X = b.X - nx + ex, Y = b.Y - ny + ey };
        var celda = NuevaCelda();
        Triangulo(a1, b1, b2, 1, celda, elemento, sinOrilla: true);
        Triangulo(a1, b2, a2, 1, celda, elemento, sinOrilla: true);
    }

    /// <summary>Una linea gris de la estructura sin deformar (debajo de todo, sin profundidad).</summary>
    internal void Gris(Punto2D a, Punto2D b, double grosor)
    {
        var (ax, ay, bx, by) = ((a.X - _x0) * _f, (a.Y - _y0) * _f, (b.X - _x0) * _f, (b.Y - _y0) * _f);
        var r = Math.Max(0.5, grosor * _f / 2);
        var (minX, maxX) = (Math.Max(0, (int)Math.Floor(Math.Min(ax, bx) - r)), Math.Min(_w - 1, (int)Math.Ceiling(Math.Max(ax, bx) + r)));
        var (minY, maxY) = (Math.Max(0, (int)Math.Floor(Math.Min(ay, by) - r)), Math.Min(_h - 1, (int)Math.Ceiling(Math.Max(ay, by) + r)));
        var (dx, dy) = (bx - ax, by - ay);
        var l2 = (dx * dx) + (dy * dy);

        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var (px, py) = (x + 0.5, y + 0.5);
                var s = l2 < 1e-12 ? 0 : Math.Clamp((((px - ax) * dx) + ((py - ay) * dy)) / l2, 0, 1);
                var (qx, qy) = (ax + (s * dx) - px, ay + (s * dy) - py);

                if ((qx * qx) + (qy * qy) <= r * r)
                {
                    _gris[(y * _w) + x] = true;
                }
            }
        }
    }

    /// <summary>Los pixeles: el color de cada uno con su malla y sus orillas, y cada cuadro de Submuestreo × Submuestreo promediado.</summary>
    private (int W, int H, byte[] Rgb) Pixeles()
    {
        var color = new float[_w * _h * 3];

        Parallel.For(0, _h, y =>
        {
            for (var x = 0; x < _w; x++)
            {
                var k = (y * _w) + x;
                var e = _elemento[k];
                Color32 c;

                if (e < 0)
                {
                    c = _gris[k] ? SinDeformar : Color32.Rgb(255, 255, 255);
                }
                else
                {
                    c = ModosEnTresD.ColorDe(_t[k]).Escalado(_luz[k]);

                    // La orilla: donde el vecino es de otro elemento (o el fondo). La malla: donde el de la derecha o el de abajo es de otra celda del mismo.
                    var orilla = false;

                    if (!_sinOrilla[k])
                    {
                        foreach (var (vx, vy) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                        {
                            if (vx < 0 || vy < 0 || vx >= _w || vy >= _h)
                            {
                                continue;
                            }

                            var j = (vy * _w) + vx;

                            // Contra una barra de «Líneas» no hay orilla (la barra va encima).
                            if (_elemento[j] != e && !(_elemento[j] >= 0 && _sinOrilla[j]))
                            {
                                orilla = true;
                                break;
                            }
                        }
                    }

                    if (orilla)
                    {
                        c = Mezclar(c, Orilla, 0.85);
                    }
                    else if ((x + 1 < _w && _elemento[k + 1] == e && _celda[k + 1] != _celda[k]) || (y + 1 < _h && _elemento[k + _w] == e && _celda[k + _w] != _celda[k]))
                    {
                        c = c.Escalado(OscuroMalla);
                    }
                }

                color[k * 3] = c.R;
                color[(k * 3) + 1] = c.G;
                color[(k * 3) + 2] = c.B;
            }
        });

        var s = Submuestreo;
        var (w, h) = (_w / s, _h / s);
        var rgb = new byte[w * h * 3];

        Parallel.For(0, h, y =>
        {
            for (var x = 0; x < w; x++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var suma = 0.0;

                    for (var j = 0; j < s; j++)
                    {
                        for (var i = 0; i < s; i++)
                        {
                            suma += color[(((((y * s) + j) * _w) + (x * s) + i) * 3) + c];
                        }
                    }

                    rgb[(((y * w) + x) * 3) + c] = (byte)Math.Clamp((int)Math.Round(suma / (s * s)), 0, 255);
                }
            }
        });

        return (w, h, rgb);
    }

    private static Color32 Mezclar(Color32 a, Color32 b, double f) =>
        Color32.Rgb((byte)Math.Round(a.R + ((b.R - a.R) * f)), (byte)Math.Round(a.G + ((b.G - a.G) * f)), (byte)Math.Round(a.B + ((b.B - a.B) * f)));

    /// <summary>La luz suave de un area de la malla con «Líneas» (de 0.80 a 1), por su normal.</summary>
    internal static double LuzDeArea(double coseno) => 0.80 + (0.20 * Math.Max(0, coseno));

    // ------------------------------------------------------------------ en la figura

    /// <summary>
    /// Cambia la estructura de la figura (las capas de Capas) por su imagen con la malla, en el mismo lugar del orden de pintado. Cada
    /// nudo va en xyz + amp·u (solo X y Y si «soloXY», como los desplazamientos); el color es el de |u| (u en fracciones del mayor). Con
    /// «extruido», los solidos de SolidosDelModelo con las secciones (las del modelo si no se dan).
    /// </summary>
    internal static void Poner(Escena2D e, ModosEnTresD.Modelo m, double[] u, double amp, ModosEnTresD.VistaDelModelo v, bool soloXY, bool extruido,
        SeccionesDelModelo? secciones, double grosorBarra)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(m);
        var quitadas = e.Primitivas.Where(p => Capas.Contains(p.Capa)).ToList();

        if (quitadas.Count == 0)
        {
            return;
        }

        var donde = e.Primitivas.FindIndex(p => Capas.Contains(p.Capa));

        // Lo que abarca: lo de las primitivas que reemplaza, con un margen, dentro del lienzo.
        double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;

        foreach (var q in quitadas.SelectMany(Puntos))
        {
            (x0, y0, x1, y1) = (Math.Min(x0, q.X), Math.Min(y0, q.Y), Math.Max(x1, q.X), Math.Max(y1, q.Y));
        }

        const double margen = 4;
        (x0, y0) = (Math.Max(0, Math.Floor(x0 - margen)), Math.Max(0, Math.Floor(y0 - margen)));
        (x1, y1) = (Math.Min(e.Ancho, Math.Ceiling(x1 + margen)), Math.Min(e.Alto, Math.Ceiling(y1 + margen)));

        if (!(x1 > x0 && y1 > y0))
        {
            return;
        }

        var r = new RasterDeLaMalla(x0, y0, x1 - x0, y1 - y0, Resolucion * Submuestreo);

        foreach (var p in quitadas.Where(p => p.Capa == "sin-deformar"))
        {
            switch (p)
            {
                case Linea l:
                    r.Gris(l.A, l.B, Math.Max(0.8, l.Grosor));
                    break;
                case Polilinea pl:
                    for (var k = 0; k + 1 < pl.Puntos.Count + (pl.Cerrada ? 1 : 0); k++)
                    {
                        r.Gris(pl.Puntos[k], pl.Puntos[(k + 1) % pl.Puntos.Count], Math.Max(0.8, pl.Grosor));
                    }

                    break;
            }
        }

        var n = m.Nudos;
        var pos = new (double X, double Y, double Z)[n];
        var mag = new double[n];

        for (var i = 0; i < n; i++)
        {
            var dz = soloXY ? 0 : u[(3 * i) + 2];
            pos[i] = (m.Xyz[3 * i] + (amp * u[3 * i]), m.Xyz[(3 * i) + 1] + (amp * u[(3 * i) + 1]), m.Xyz[(3 * i) + 2] + (amp * dz));
            mag[i] = Math.Sqrt((u[3 * i] * u[3 * i]) + (u[(3 * i) + 1] * u[(3 * i) + 1]) + (dz * dz));
        }

        double Largo((double X, double Y, double Z) a, (double X, double Y, double Z) b)
        {
            var (pa, pb) = (v.P(a.X, a.Y, a.Z), v.P(b.X, b.Y, b.Z));
            return Math.Sqrt(((pa.X - pb.X) * (pa.X - pb.X)) + ((pa.Y - pb.Y) * (pa.Y - pb.Y)));
        }

        Vertice V((double X, double Y, double Z) p, double t, double sesgo = 0)
        {
            var q = v.P(p.X, p.Y, p.Z);
            return new Vertice(q.X, q.Y, v.Profundidad(p.X, p.Y, p.Z) - sesgo, t);
        }

        // Lo que se adelantan las barras (y, en los solidos, las placas): un poco del tamaño del modelo.
        var (lo, hi) = (double.PositiveInfinity, double.NegativeInfinity);

        foreach (var q in pos)
        {
            var d = v.Profundidad(q.X, q.Y, q.Z);
            (lo, hi) = (Math.Min(lo, d), Math.Max(hi, d));
        }

        var eps = Math.Max(1e-9, (hi - lo) * 0.003);
        var ojo = v.HaciaElOjo;
        var luz = SolidosDelModelo.Luz(v.Derecha, v.Arriba, ojo);

        if (extruido)
        {
            var solidos = SolidosDelModelo.Armar(m.Xyz, m.Barras, m.Areas, SeccionesDelModelo.Alinear(secciones ?? m.Secciones, m.Xyz, m.Barras, m.Areas));

            (double X, double Y, double Z) Punto(int w)
            {
                var q = pos[solidos.Nudo[w]];
                return (q.X + solidos.Desplazado[3 * w], q.Y + solidos.Desplazado[(3 * w) + 1], q.Z + solidos.Desplazado[(3 * w) + 2]);
            }

            foreach (var c in solidos.Caras)
            {
                if ((c.Nx * ojo.X) + (c.Ny * ojo.Y) + (c.Nz * ojo.Z) <= 1e-9)
                {
                    continue;
                }

                var sombra = SolidosDelModelo.Sombra(c.Nx, c.Ny, c.Nz, luz);
                var elemento = r.NuevoElemento();

                if (c.DePlaca)
                {
                    // La cara de la placa con su malla, un poco adelante (gana a la cara de arriba de la trabe que cuelga de ella).
                    var suave = 0.72 + (0.28 * (sombra - 0.4) / 0.6);

                    foreach (var celda in MallaDeAreas.Celdas(c.V.Select(Punto).ToArray(), c.V.Select(w => mag[solidos.Nudo[w]]).ToArray(), Largo))
                    {
                        r.Poligono(celda.V.Select((p, k) => V(p, celda.T[k], eps)).ToArray(), suave, r.NuevaCelda(), elemento);
                    }

                    continue;
                }

                var vs = c.V.Select(w => V(Punto(w), mag[solidos.Nudo[w]])).ToArray();
                var una = r.NuevaCelda();

                // Las puntas de las barras (un perfil I es concavo) y los cantos, por orejas en el dibujo.
                foreach (var (a, b, cc) in vs.Length == 4 ? new List<(int, int, int)> { (0, 1, 2), (0, 2, 3) } : MallaDelModelo.Triangular(vs.Select(p => (p.X, p.Y)).ToList()))
                {
                    r.Triangulo(vs[a], vs[b], vs[cc], sombra, una, elemento);
                }
            }
        }
        else
        {
            foreach (var (_, vs) in m.Areas.Where(a => a.V.Length >= 3))
            {
                var puntos = vs.Select(i => pos[i]).ToArray();
                var normal = MallaDeAreas.Normal(puntos);
                var coseno = Math.Abs(MallaDelModelo.Punto(normal, luz));
                var elemento = r.NuevoElemento();

                foreach (var celda in MallaDeAreas.Celdas(puntos, vs.Select(i => mag[i]).ToArray(), Largo))
                {
                    r.Poligono(celda.V.Select((p, k) => V(p, celda.T[k])).ToArray(), LuzDeArea(coseno), r.NuevaCelda(), elemento);
                }
            }

            for (var b = 0; b + 1 < m.Barras.Length; b += 2)
            {
                var (i, j) = (m.Barras[b], m.Barras[b + 1]);
                r.Barra(V(pos[i], mag[i], 3 * eps), V(pos[j], mag[j], 3 * eps), grosorBarra, r.NuevoElemento());
            }
        }

        var (pw, ph, rgb) = r.Pixeles();
        var imagen = new ImagenRgb(new Punto2D(x0, y0), pw / Resolucion, ph / Resolucion, pw, ph, rgb, Png.Rgb(pw, ph, rgb, Resolucion * 96))
        {
            Capa = "malla",
            Origen = quitadas,
        };
        e.Primitivas.RemoveAll(p => Capas.Contains(p.Capa));
        e.Primitivas.Insert(Math.Clamp(donde, 0, e.Primitivas.Count), imagen);
    }

    /// <summary>Los puntos de una primitiva (para lo que abarca).</summary>
    internal static IEnumerable<Punto2D> Puntos(Primitiva p) => p switch
    {
        Poligono g => g.Puntos,
        Polilinea q => q.Puntos,
        Linea l => new[] { l.A, l.B },
        _ => Array.Empty<Punto2D>(),
    };
}
