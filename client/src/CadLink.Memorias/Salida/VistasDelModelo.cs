using System.Diagnostics;
using System.Globalization;
using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LAS VISTAS «REALISTAS» DEL MODELO PARA 2.1.1 RENDERIZADO Y MODELO EN 3D (RONDA 25)
//
//  «Esas capturas sí deben tener vista real, o sea ya sea concreto, mampostería o acero la textura o madera para darle una vista
//  profesional […] acuérdate que una vista frontal, otra lateral, otra posterior y por último una de la azotea». Como en la memoria
//  modelo (Casa Thania Ramos, 2.1.1): cuatro figuras, «Vista frontal», «Vista posterior», «Vista lateral» y «Vista superior», dos por
//  hoja.
//
//  COMO SE PINTA: CadLink, pixel por pixel, sin tarjeta de video, sin Excel y sin instalar nada (un PNG: Salida/Png.cs), para que se
//  vea igual en la vista previa y en el Word de cualquier PC:
//    1. Las caras del modelo (Vista3D/MallaDelModelo: cada barra con su seccion y cada muro y losa con su espesor) en triangulos.
//    2. Una camara en perspectiva (un angulo de unos 35°) que mira el centro del edificio desde el lado de cada vista, un poco
//       de arriba, y lo encuadra con su margen: la frontal desde −Y (el frente es la fachada de las Y menores, la de abajo en la
//       planta de ETABS), la posterior desde +Y, la lateral desde +X y la de la azotea desde arriba, casi vertical.
//    3. El z-buffer al doble de pixeles (y luego se promedia cada cuadro de 2 × 2: orillas sin escalones), con el numero de cara de
//       cada pixel; el color se calcula una vez por pixel, al final (el «deferred shading»).
//    4. La luz: un sol (de arriba, de frente y un poco de lado, el mismo en las cuatro vistas respecto a la camara) con sus sombras
//       (un mapa de profundidad desde el sol, con su filtro de 3 × 3: sombras suaves), la luz del cielo (mas arriba que abajo) y
//       un poco de luz desde la camara para que ninguna cara quede negra; el acero lleva su brillo.
//    5. Las texturas, en metros sobre la cara (no sobre la imagen: no se estiran): el concreto gris claro con su grano; la
//       mamposteria de tabique rojo recocido (24 × 6 cm con juntas de 1 cm de mortero, cuatrapeado, cada tabique con su tono); el
//       acero gris azulado metalico; la madera cafe con su veta a lo largo de la pieza.
//    6. Las orillas de cada cara en gris oscuro, como las de ETABS (donde cambia el numero de cara); hasta la ronda 25, el piso gris
//       claro con la sombra del edificio y el cielo degradado detras.
//  De que es cada pieza lo dice su material (ModeloParaVistas.De).
//
//  RONDA 26 («me gusta cómo lo pusiste, pero quítale el fondo»): sin cielo ni piso, el papel blanco; del piso solo queda la sombra
//  del edificio, suave, de un sol mas alto que el de la luz (cerca del edificio: la de contacto), que se desvanece lejos de su planta; y
//  la imagen recortada a lo que no es blanco con un margen de MargenDelRecorte, para que se vea mas grande en la hoja (del ancho en que
//  caben dos con su pie en una hoja: DosPorHoja).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Las cuatro vistas de 2.1.1.</summary>
public enum VistaDelRender
{
    Frontal,
    Lateral,
    Posterior,
    Azotea,
}

/// <summary>Pinta las vistas «realistas» del modelo guardado (ver el encabezado del archivo).</summary>
public static class VistasDelModelo
{
    /// <summary>El tamaño de cada vista, px (el PNG), y los ppp con que va (al ancho de la figura en la memoria).</summary>
    public const int Ancho = 2400;

    public const int Alto = 1860;

    /// <summary>A cuantos pixeles por lado se pinta antes de promediar.</summary>
    public const int Submuestreo = 2;

    /// <summary>Lo que mide cada figura de 2.1.1 a lo ancho en la memoria, pt (dos por hoja, como en la memoria modelo).</summary>
    public const double AnchoEnLaMemoriaPt = 340;

    /// <summary>Las cuatro, en el orden de la memoria.</summary>
    public static readonly IReadOnlyList<VistaDelRender> Todas = new[] { VistaDelRender.Frontal, VistaDelRender.Lateral, VistaDelRender.Posterior, VistaDelRender.Azotea };

    /// <summary>El pie de cada figura (el de la memoria modelo: «Vista frontal de la edificación en 3D»).</summary>
    public static string Pie(VistaDelRender v) => v switch
    {
        VistaDelRender.Frontal => "Vista frontal de la edificación en 3D",
        VistaDelRender.Lateral => "Vista lateral de la edificación en 3D",
        VistaDelRender.Posterior => "Vista posterior de la edificación en 3D",
        _ => "Vista superior (azotea) de la edificación en 3D",
    };

    /// <summary>El nombre del archivo de cada vista («vista-frontal»).</summary>
    public static string Nombre(VistaDelRender v) => "vista-" + v switch
    {
        VistaDelRender.Frontal => "frontal",
        VistaDelRender.Lateral => "lateral",
        VistaDelRender.Posterior => "posterior",
        _ => "azotea",
    };

    /// <summary>Los colores base de cada material (sRGB, 0–1), los de la leyenda y los de las pruebas.</summary>
    public static (double R, double G, double B) ColorBase(MaterialDeVista m) => m switch
    {
        MaterialDeVista.Mamposteria => (0.66, 0.30, 0.19),
        MaterialDeVista.Acero => (0.43, 0.50, 0.59),
        MaterialDeVista.Madera => (0.58, 0.39, 0.22),
        _ => (0.78, 0.77, 0.74),
    };

    // ------------------------------------------------------------------ la camara

    /// <summary>La camara de una vista: el ojo, sus ejes (derecha, arriba, adelante) y la escala de la imagen.</summary>
    internal sealed class Camara
    {
        public (double X, double Y, double Z) Ojo;
        public (double X, double Y, double Z) Derecha;
        public (double X, double Y, double Z) Arriba;
        public (double X, double Y, double Z) Adelante;
        public double Focal;
        public double Cx;
        public double Cy;

        /// <summary>A la imagen: x, y (px) y la distancia hacia adelante (m).</summary>
        public (double X, double Y, double Z) Proyectar((double X, double Y, double Z) p)
        {
            var d = MallaDelModelo.Restar(p, Ojo);
            var z = MallaDelModelo.Punto(d, Adelante);
            var x = MallaDelModelo.Punto(d, Derecha);
            var y = MallaDelModelo.Punto(d, Arriba);
            return (Cx + (Focal * x / z), Cy - (Focal * y / z), z);
        }

        /// <summary>Del pixel (px, py) a la distancia z, al punto del modelo.</summary>
        public (double X, double Y, double Z) Punto(double px, double py, double z)
        {
            var x = (px - Cx) / Focal * z;
            var y = -(py - Cy) / Focal * z;
            return (Ojo.X + (Derecha.X * x) + (Arriba.X * y) + (Adelante.X * z), Ojo.Y + (Derecha.Y * x) + (Arriba.Y * y) + (Adelante.Y * z),
                Ojo.Z + (Derecha.Z * x) + (Arriba.Z * y) + (Adelante.Z * z));
        }
    }

    /// <summary>El rumbo (desde el centro hacia el ojo, en planta, grados desde +X) y la elevacion de cada vista.</summary>
    internal static (double Rumbo, double Elevacion) Angulos(VistaDelRender v) => v switch
    {
        VistaDelRender.Frontal => (-90 - 28, 20),
        VistaDelRender.Lateral => (0 - 28, 20),
        VistaDelRender.Posterior => (90 - 28, 20),
        _ => (-90 - 6, 64),
    };

    /// <summary>La camara que encuadra los puntos desde el lado de la vista, con su margen, en una imagen de ancho × alto.</summary>
    internal static Camara Encuadrar(IReadOnlyList<(double X, double Y, double Z)> puntos, VistaDelRender v, int ancho, int alto, double margen = 0.06)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;

        foreach (var p in puntos)
        {
            (x0, y0, z0) = (Math.Min(x0, p.X), Math.Min(y0, p.Y), Math.Min(z0, p.Z));
            (x1, y1, z1) = (Math.Max(x1, p.X), Math.Max(y1, p.Y), Math.Max(z1, p.Z));
        }

        var centro = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
        var radio = Math.Max(0.5, Math.Sqrt(((x1 - x0) * (x1 - x0)) + ((y1 - y0) * (y1 - y0)) + ((z1 - z0) * (z1 - z0))) / 2);
        var (rumbo, elev) = Angulos(v);
        var (a, e) = (rumbo * Math.PI / 180, elev * Math.PI / 180);
        var haciaElOjo = (Math.Cos(e) * Math.Cos(a), Math.Cos(e) * Math.Sin(a), Math.Sin(e));

        // A unas tres veces el radio: una perspectiva suave, como la de ETABS.
        var c = new Camara { Ojo = MallaDelModelo.Sumar(centro, MallaDelModelo.Escalar(haciaElOjo, radio * 3.2)) };
        c.Adelante = MallaDelModelo.Unitario(MallaDelModelo.Restar(centro, c.Ojo));
        var arribaDelMundo = Math.Abs(c.Adelante.Z) > 0.98 ? (0.0, 1.0, 0.0) : (0.0, 0.0, 1.0);
        c.Derecha = MallaDelModelo.Unitario(MallaDelModelo.Cruz(c.Adelante, arribaDelMundo));
        c.Arriba = MallaDelModelo.Cruz(c.Derecha, c.Adelante);

        // Lo que abarca visto desde ahi (en tangentes), para la escala y el centro de la imagen.
        double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;

        foreach (var p in puntos)
        {
            var d = MallaDelModelo.Restar(p, c.Ojo);
            var z = Math.Max(1e-6, MallaDelModelo.Punto(d, c.Adelante));
            var (u, w) = (MallaDelModelo.Punto(d, c.Derecha) / z, MallaDelModelo.Punto(d, c.Arriba) / z);
            (u0, v0, u1, v1) = (Math.Min(u0, u), Math.Min(v0, w), Math.Max(u1, u), Math.Max(v1, w));
        }

        var (du, dv) = (Math.Max(1e-6, u1 - u0), Math.Max(1e-6, v1 - v0));
        c.Focal = Math.Min(ancho * (1 - (2 * margen)) / du, alto * (1 - (2 * margen)) / dv);
        c.Cx = (ancho / 2.0) - (c.Focal * (u0 + u1) / 2);
        c.Cy = (alto / 2.0) + (c.Focal * (v0 + v1) / 2);
        return c;
    }

    // ------------------------------------------------------------------ la vista

    /// <summary>Una vista pintada: sus pixeles (RGB, renglon por renglon) y cuanto tardo.</summary>
    public sealed record VistaPintada(int Ancho, int Alto, byte[] Rgb, double Milisegundos, int Caras, int Triangulos)
    {
        /// <summary>El PNG, con los ppp de lo que mide en la memoria (AnchoEnLaMemoria).</summary>
        public byte[] Png() => Salida.Png.Rgb(Ancho, Alto, Rgb, Ancho / (AnchoEnLaMemoria() / 72.0));

        /// <summary>
        /// Lo que mide a lo ancho en la memoria, pt (ronda 26): el ancho util de la hoja, sin pasar del alto que deja dos figuras con su pie
        /// en una hoja (DosPorHoja).
        /// </summary>
        public double AnchoEnLaMemoria(string pie = "Vista superior (azotea) de la edificación en 3D") => DosPorHoja.AnchoPt(Ancho, Alto, pie);

        /// <summary>El color de un pixel.</summary>
        public (byte R, byte G, byte B) Pixel(int x, int y) => (Rgb[((y * Ancho) + x) * 3], Rgb[(((y * Ancho) + x) * 3) + 1], Rgb[(((y * Ancho) + x) * 3) + 2]);
    }

    private sealed class Tri
    {
        public int Cara;
        public (double X, double Y, double Z) A, B, C;
    }

    /// <summary>Pinta una vista del modelo (ancho × alto px). Sin piezas que dibujar, ArgumentException.</summary>
    public static VistaPintada Pintar(ModeloParaVistas modelo, VistaDelRender vista, int ancho = Ancho, int alto = Alto)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        var reloj = Stopwatch.StartNew();
        var caras = MallaDelModelo.Caras(modelo.Piezas);

        if (caras.Count == 0)
        {
            throw new ArgumentException("El modelo no tiene piezas que dibujar.", nameof(modelo));
        }

        // El piso: un poco abajo de lo mas bajo, mas grande que el edificio (recibe su sombra).
        var todos = caras.SelectMany(c => c.Puntos).ToList();
        var (x0, x1) = (todos.Min(p => p.X), todos.Max(p => p.X));
        var (y0, y1) = (todos.Min(p => p.Y), todos.Max(p => p.Y));
        var (z0, z1) = (todos.Min(p => p.Z), todos.Max(p => p.Z));
        var lado = Math.Max(x1 - x0, Math.Max(y1 - y0, z1 - z0));
        var pisoZ = z0 - 0.02;
        var extra = 3 * lado;
        var piso = caras.Count;
        caras.Add(new CaraDelModelo(-1, new[] { (x0 - extra, y0 - extra, pisoZ), (x1 + extra, y0 - extra, pisoZ), (x1 + extra, y1 + extra, pisoZ), (x0 - extra, y1 + extra, pisoZ) },
            (0, 0, 1), MaterialDeVista.Concreto, (1, 0, 0), true));

        var s = Submuestreo;
        var (w, h) = (ancho * s, alto * s);

        // Se encuadra el edificio (el piso queda cortado por la orilla, como una foto).
        var camara = Encuadrar(todos, vista, w, h);
        var tris = new List<Tri>(caras.Count * 4);

        for (var i = 0; i < caras.Count; i++)
        {
            var c = caras[i];

            foreach (var (a, b, cc) in MallaDelModelo.Triangular(c))
            {
                tris.Add(new Tri { Cara = i, A = c.Puntos[a], B = c.Puntos[b], C = c.Puntos[cc] });
            }
        }

        // 1. El z-buffer: 1/z (mas grande = mas cerca) y la cara de cada pixel.
        var invZ = new float[w * h];
        var id = new int[w * h];
        Array.Fill(id, -1);

        foreach (var t in tris)
        {
            // Lo que queda detras de la camara (el piso grande pasa por debajo de ella) se recorta contra un plano cercano.
            foreach (var (a, b, c) in Recortar(camara, t))
            {
                Rasterizar(camara.Proyectar(a), camara.Proyectar(b), camara.Proyectar(c), w, h, invZ, id, t.Cara);
            }
        }

        // 2. El mapa de sombras desde el sol (sin el piso: el no hace sombra).
        var sol = Sol(camara);
        // Ronda 26: las sombras con un sol mas alto que el de la luz: sin el piso a la vista, una sombra larga sobre el papel se ve como
        // una mancha; asi queda cerca del edificio (la de contacto), y el recorte no se alarga por ella.
        var sombras = new MapaDeSombras(tris.Where(t => t.Cara != piso).ToList(), MallaDelModelo.Unitario(MallaDelModelo.Sumar(sol, (0, 0, 1.6))), todos);

        // 3. El color de cada pixel.
        var color = new float[w * h * 3];
        var normales = caras.Select(c => c.Normal).ToArray();
        var centroPlanta = ((x0 + x1) / 2, (y0 + y1) / 2);

        Parallel.For(0, h, py =>
        {
            for (var px = 0; px < w; px++)
            {
                var k = (py * w) + px;
                var cara = id[k];
                (double R, double G, double B) col;

                if (cara < 0)
                {
                    // Ronda 26: sin cielo, el papel blanco («me gusta cómo lo pusiste, pero quítale el fondo»).
                    col = (1, 1, 1);
                }
                else
                {
                    var z = 1.0 / invZ[k];
                    var p = camara.Punto(px + 0.5, py + 0.5, z);
                    col = Sombrear(caras[cara], normales[cara], p, camara, sol, sombras, cara == piso, lado, centroPlanta);
                }

                color[(k * 3)] = (float)col.R;
                color[(k * 3) + 1] = (float)col.G;
                color[(k * 3) + 2] = (float)col.B;
            }
        });

        // 4. Las orillas: donde cambia la cara (entre dos piezas, o entre dos caras de una), en gris oscuro; contra el piso, mas suaves.
        var grueso = Math.Max(1, (int)Math.Round(1.2 * s));

        Parallel.For(0, h, py =>
        {
            for (var px = 0; px < w; px++)
            {
                var k = (py * w) + px;
                var a = id[k];

                if (a < 0 || a == piso)
                {
                    continue;
                }

                var orilla = false;

                for (var d = 1; d <= grueso && !orilla; d++)
                {
                    orilla = (px + d < w && id[k + d] != a) || (py + d < h && id[k + (d * w)] != a) || (px - d >= 0 && id[k - d] != a && id[k - d] < 0)
                             || (py - d >= 0 && id[k - (d * w)] != a && id[k - (d * w)] < 0);
                }

                if (orilla)
                {
                    const float oscuro = 0.42f;
                    color[k * 3] *= oscuro;
                    color[(k * 3) + 1] *= oscuro;
                    color[(k * 3) + 2] *= oscuro;
                }
            }
        });

        // 5. Cada cuadro de s × s, promediado, a sRGB de 8 bits.
        var rgb = new byte[ancho * alto * 3];

        Parallel.For(0, alto, y =>
        {
            for (var x = 0; x < ancho; x++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var suma = 0.0;

                    for (var j = 0; j < s; j++)
                    {
                        for (var i = 0; i < s; i++)
                        {
                            suma += color[((((y * s) + j) * w) + (x * s) + i) * 3 + c];
                        }
                    }

                    rgb[(((y * ancho) + x) * 3) + c] = (byte)Math.Clamp((int)Math.Round(255 * Math.Clamp(suma / (s * s), 0, 1)), 0, 255);
                }
            }
        });

        // 6. Ronda 26: recortada al edificio y su sombra, con un margen chico (se ve mas grande en la hoja).
        var (rx, ry, rw, rh) = Recorte(rgb, ancho, alto);
        var recortada = new byte[rw * rh * 3];

        for (var y = 0; y < rh; y++)
        {
            Array.Copy(rgb, (((ry + y) * ancho) + rx) * 3, recortada, y * rw * 3, rw * 3);
        }

        return new VistaPintada(rw, rh, recortada, reloj.Elapsed.TotalMilliseconds, caras.Count - 1, tris.Count);
    }

    /// <summary>Lo que no es blanco, px, por debajo de este valor en algun canal.</summary>
    public const int CasiBlanco = 246;

    /// <summary>El margen del recorte, como parte del lado mayor de lo que se ve.</summary>
    public const double MargenDelRecorte = 0.025;

    /// <summary>El rectangulo de lo que no es blanco (el edificio y su sombra), con su margen, dentro de la imagen.</summary>
    internal static (int X, int Y, int W, int H) Recorte(byte[] rgb, int ancho, int alto)
    {
        int x0 = ancho, y0 = alto, x1 = -1, y1 = -1;

        for (var y = 0; y < alto; y++)
        {
            for (var x = 0; x < ancho; x++)
            {
                var k = ((y * ancho) + x) * 3;

                if (rgb[k] < CasiBlanco || rgb[k + 1] < CasiBlanco || rgb[k + 2] < CasiBlanco)
                {
                    (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
                }
            }
        }

        if (x1 < 0)
        {
            return (0, 0, ancho, alto);
        }

        var m = (int)Math.Ceiling(MargenDelRecorte * Math.Max(x1 - x0 + 1, y1 - y0 + 1));
        (x0, y0) = (Math.Max(0, x0 - m), Math.Max(0, y0 - m));
        (x1, y1) = (Math.Min(ancho - 1, x1 + m), Math.Min(alto - 1, y1 + m));
        return (x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    /// <summary>El triangulo recortado contra el plano a 0.1 m delante de la camara: uno, dos o ningun triangulo.</summary>
    private static IEnumerable<((double X, double Y, double Z) A, (double X, double Y, double Z) B, (double X, double Y, double Z) C)> Recortar(Camara c, Tri t)
    {
        const double cerca = 0.1;
        double Z((double X, double Y, double Z) p) => MallaDelModelo.Punto(MallaDelModelo.Restar(p, c.Ojo), c.Adelante);
        var (za, zb, zc) = (Z(t.A), Z(t.B), Z(t.C));

        if (za > cerca && zb > cerca && zc > cerca)
        {
            yield return (t.A, t.B, t.C);
            yield break;
        }

        var entrada = new[] { (t.A, za), (t.B, zb), (t.C, zc) };
        var quedan = new List<(double X, double Y, double Z)>();

        for (var k = 0; k < 3; k++)
        {
            var (p, zp) = entrada[k];
            var (q, zq) = entrada[(k + 1) % 3];

            if (zp > cerca)
            {
                quedan.Add(p);
            }

            if ((zp > cerca) != (zq > cerca))
            {
                var f = (cerca - zp) / (zq - zp);
                quedan.Add((p.X + ((q.X - p.X) * f), p.Y + ((q.Y - p.Y) * f), p.Z + ((q.Z - p.Z) * f)));
            }
        }

        for (var k = 1; k + 1 < quedan.Count; k++)
        {
            yield return (quedan[0], quedan[k], quedan[k + 1]);
        }
    }

    /// <summary>Rellena un triangulo en el z-buffer (los de atras de la camara no).</summary>
    private static void Rasterizar((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c, int w, int h,
        float[] invZ, int[] id, int cara)
    {
        if (a.Z <= 0.01 || b.Z <= 0.01 || c.Z <= 0.01)
        {
            return;
        }

        var area = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

        if (Math.Abs(area) < 1e-9)
        {
            return;
        }

        var minX = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
        var maxX = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
        var minY = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
        var maxY = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));

        if (minX > maxX || minY > maxY)
        {
            return;
        }

        var (ia, ib, ic) = (1 / a.Z, 1 / b.Z, 1 / c.Z);
        var inv = 1 / area;

        for (var y = minY; y <= maxY; y++)
        {
            var py = y + 0.5;

            for (var x = minX; x <= maxX; x++)
            {
                var px = x + 0.5;
                var w0 = (((b.X - px) * (c.Y - py)) - ((b.Y - py) * (c.X - px))) * inv;
                var w1 = (((c.X - px) * (a.Y - py)) - ((c.Y - py) * (a.X - px))) * inv;
                var w2 = 1 - w0 - w1;

                if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9)
                {
                    continue;
                }

                var z = (float)((w0 * ia) + (w1 * ib) + (w2 * ic));
                var k = (y * w) + x;

                if (z > invZ[k])
                {
                    invZ[k] = z;
                    id[k] = cara;
                }
            }
        }
    }

    // ------------------------------------------------------------------ la luz

    /// <summary>Hacia el sol: de arriba, de frente a la camara y un poco de su izquierda.</summary>
    internal static (double X, double Y, double Z) Sol(Camara c)
    {
        var atras = MallaDelModelo.Escalar(c.Adelante, -1);
        var plano = MallaDelModelo.Unitario((atras.X, atras.Y, 0));

        if (MallaDelModelo.Norma(plano) < 0.5)
        {
            plano = MallaDelModelo.Unitario(MallaDelModelo.Escalar(c.Arriba, -1) with { Z = 0 });
        }

        var izquierda = MallaDelModelo.Unitario(MallaDelModelo.Escalar(c.Derecha, -1) with { Z = 0 });
        return MallaDelModelo.Unitario(MallaDelModelo.Sumar(MallaDelModelo.Sumar(MallaDelModelo.Escalar(plano, 0.55), MallaDelModelo.Escalar(izquierda, 0.45)), (0, 0, 1.05)));
    }

    /// <summary>Que tan oscura es la sombra del edificio en el piso invisible (0 = sin sombra).</summary>
    public const double SombraEnElPiso = 0.22;

    private static (double R, double G, double B) Sombrear(CaraDelModelo cara, (double X, double Y, double Z) n, (double X, double Y, double Z) p, Camara cam,
        (double X, double Y, double Z) sol, MapaDeSombras sombras, bool esPiso, double lado, (double X, double Y) centro)
    {
        var haciaOjo = MallaDelModelo.Unitario(MallaDelModelo.Restar(cam.Ojo, p));

        // Las caras se ven por los dos lados (un muro delgado, una losa vista desde abajo).
        if (MallaDelModelo.Punto(n, haciaOjo) < 0)
        {
            n = MallaDelModelo.Escalar(n, -1);
        }

        var luz = sombras.Luz(p, n);
        var difusa = Math.Max(0, MallaDelModelo.Punto(n, sol)) * luz;
        var cielo = 0.34 + (0.14 * n.Z);
        var relleno = 0.10 * Math.Max(0, MallaDelModelo.Punto(n, haciaOjo));

        if (esPiso)
        {
            // Ronda 26: el piso ya no se ve (blanco, como el papel); solo queda la sombra suave del edificio sobre el, que se desvanece
            // lejos de su planta: el edificio no flota en la hoja.
            var lejos = Math.Clamp((Math.Sqrt(((p.X - centro.X) * (p.X - centro.X)) + ((p.Y - centro.Y) * (p.Y - centro.Y))) - (0.45 * lado)) / (0.9 * lado), 0, 1);
            lejos = lejos * lejos * (3 - (2 * lejos));
            var f = 1 - (SombraEnElPiso * (1 - luz) * (1 - lejos));
            return (f, f, f);
        }

        var (r, g, b) = Textura(cara, n, p);
        var k = cielo + (0.66 * difusa) + relleno;
        var (sr, sg, sb) = (r * k, g * k, b * k);

        if (cara.Material == MaterialDeVista.Acero)
        {
            // El brillo del metal (Blinn-Phong).
            var medio = MallaDelModelo.Unitario(MallaDelModelo.Sumar(sol, haciaOjo));
            var brillo = Math.Pow(Math.Max(0, MallaDelModelo.Punto(n, medio)), 36) * 0.55 * luz;
            (sr, sg, sb) = (sr + brillo, sg + brillo, sb + brillo);
        }

        return (sr, sg, sb);
    }

    /// <summary>El color de la cara en ese punto, por su material (ver el encabezado del archivo).</summary>
    internal static (double R, double G, double B) Textura(CaraDelModelo cara, (double X, double Y, double Z) n, (double X, double Y, double Z) p)
    {
        var (r, g, b) = ColorBase(cara.Material);

        switch (cara.Material)
        {
            case MaterialDeVista.Mamposteria:
            {
                if (Math.Abs(n.Z) > 0.8)
                {
                    // El remate del muro (arriba o abajo): el mortero y el tabique se ven de canto, se deja un tono parejo.
                    var f0 = 0.74 + (0.06 * Ruido(p.X * 8, p.Y * 8, p.Z * 8));
                    return ((r * f0 * 0.9) + 0.05, (g * f0) + 0.04, (b * f0) + 0.04);
                }

                var t = MallaDelModelo.Unitario(MallaDelModelo.Cruz((0, 0, 1), n));
                var u = MallaDelModelo.Punto(p, t);
                var v = p.Z;
                const double hilada = 0.07;
                const double pieza = 0.25;
                const double junta = 0.011;
                var fila = Math.Floor(v / hilada);
                var corrido = ((long)fila & 1) == 0 ? 0 : pieza / 2;
                var col = Math.Floor((u + corrido) / pieza);
                var fu = (u + corrido) - (col * pieza);
                var fv = v - (fila * hilada);

                if (fu < junta || fv < junta)
                {
                    var m = 0.93 + (0.05 * Ruido(p.X * 40, p.Y * 40, p.Z * 40));
                    return (0.80 * m, 0.76 * m, 0.70 * m);
                }

                // Cada tabique con su tono (recocido: unos mas oscuros, otros mas anaranjados) y su grano.
                var azar = Azar((long)fila, (long)col);
                var tono = 0.84 + (0.24 * azar);
                var naranja = 0.03 * (Azar((long)col, (long)fila + 7) - 0.5);
                var grano = 0.94 + (0.08 * Ruido(p.X * 30, p.Y * 30, p.Z * 30));
                return ((r + naranja) * tono * grano, (g + (naranja * 0.6)) * tono * grano, b * tono * grano);
            }

            case MaterialDeVista.Madera:
            {
                // La veta a lo largo de la pieza: franjas sobre la distancia perpendicular a ella, onduladas por el ruido.
                var veta = cara.Veta;
                var perp = MallaDelModelo.Unitario(MallaDelModelo.Cruz(veta, n));
                var sv = MallaDelModelo.Punto(p, perp);
                var sl = MallaDelModelo.Punto(p, veta);
                var anillo = Math.Sin((sv * 90) + (4 * Ruido(sl * 1.5, sv * 6, 0.3))) * 0.5 + 0.5;
                var f = 0.82 + (0.16 * anillo) + (0.05 * Ruido(p.X * 20, p.Y * 20, p.Z * 20));
                return (r * f, g * f, b * f);
            }

            case MaterialDeVista.Acero:
            {
                var f = 0.97 + (0.03 * Ruido(p.X * 12, p.Y * 12, p.Z * 12));
                return (r * f, g * f, b * f);
            }

            default:
            {
                // El concreto: gris claro con manchas suaves y grano fino.
                var f = 0.93 + (0.06 * Ruido(p.X * 1.7, p.Y * 1.7, p.Z * 1.7)) + (0.035 * Ruido(p.X * 22, p.Y * 22, p.Z * 22));
                return (r * f, g * f, b * f);
            }
        }
    }

    /// <summary>Un numero de 0 a 1 que depende solo de los dos enteros (el tono de cada tabique).</summary>
    private static double Azar(long a, long b)
    {
        unchecked
        {
            var x = (ulong)((a * 73856093) ^ (b * 19349663));
            x ^= x >> 33;
            x *= 0xff51afd7ed558ccdUL;
            x ^= x >> 33;
            x *= 0xc4ceb9fe1a85ec53UL;
            x ^= x >> 33;
            return (x & 0xFFFFFF) / (double)0xFFFFFF;
        }
    }

    /// <summary>Ruido de valor suave en 3D, de 0 a 1 (sin tablas ni azar: la misma imagen cada vez).</summary>
    internal static double Ruido(double x, double y, double z)
    {
        var (ix, iy, iz) = ((long)Math.Floor(x), (long)Math.Floor(y), (long)Math.Floor(z));
        var (fx, fy, fz) = (x - ix, y - iy, z - iz);
        (fx, fy, fz) = (fx * fx * (3 - (2 * fx)), fy * fy * (3 - (2 * fy)), fz * fz * (3 - (2 * fz)));
        double V(long a, long b, long c) => Azar((a * 31) + c, (b * 17) - (c * 13));
        var x00 = V(ix, iy, iz) + ((V(ix + 1, iy, iz) - V(ix, iy, iz)) * fx);
        var x10 = V(ix, iy + 1, iz) + ((V(ix + 1, iy + 1, iz) - V(ix, iy + 1, iz)) * fx);
        var x01 = V(ix, iy, iz + 1) + ((V(ix + 1, iy, iz + 1) - V(ix, iy, iz + 1)) * fx);
        var x11 = V(ix, iy + 1, iz + 1) + ((V(ix + 1, iy + 1, iz + 1) - V(ix, iy + 1, iz + 1)) * fx);
        var y0 = x00 + ((x10 - x00) * fy);
        var y1 = x01 + ((x11 - x01) * fy);
        return y0 + ((y1 - y0) * fz);
    }

    // ------------------------------------------------------------------ las sombras

    /// <summary>La profundidad de lo que ve el sol (una proyeccion ortogonal desde el), para saber que queda a la sombra.</summary>
    private sealed class MapaDeSombras
    {
        private const int Lado = 3072;
        private readonly float[] _prof = new float[Lado * Lado];
        private readonly (double X, double Y, double Z) _u;
        private readonly (double X, double Y, double Z) _v;
        private readonly (double X, double Y, double Z) _d;
        private readonly double _u0;
        private readonly double _v0;
        private readonly double _escala;

        public MapaDeSombras(List<Tri> tris, (double X, double Y, double Z) sol, List<(double X, double Y, double Z)> puntos)
        {
            _d = MallaDelModelo.Escalar(sol, -1);
            _u = MallaDelModelo.Unitario(MallaDelModelo.Cruz(_d, Math.Abs(_d.Z) > 0.98 ? (0, 1, 0) : (0, 0, 1)));
            _v = MallaDelModelo.Cruz(_u, _d);
            double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;

            foreach (var p in puntos)
            {
                var (u, v) = (MallaDelModelo.Punto(p, _u), MallaDelModelo.Punto(p, _v));
                (u0, v0, u1, v1) = (Math.Min(u0, u), Math.Min(v0, v), Math.Max(u1, u), Math.Max(v1, v));
            }

            var margen = 0.02 * Math.Max(u1 - u0, v1 - v0) + 0.1;
            (_u0, _v0) = (u0 - margen, v0 - margen);
            _escala = (Lado - 1) / Math.Max(u1 - u0 + (2 * margen), v1 - v0 + (2 * margen));
            Array.Fill(_prof, float.MaxValue);

            foreach (var t in tris)
            {
                Triangulo(A(t.A), A(t.B), A(t.C));
            }
        }

        private (double X, double Y, double Z) A((double X, double Y, double Z) p) =>
            ((MallaDelModelo.Punto(p, _u) - _u0) * _escala, (MallaDelModelo.Punto(p, _v) - _v0) * _escala, MallaDelModelo.Punto(p, _d));

        private void Triangulo((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c)
        {
            var area = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

            if (Math.Abs(area) < 1e-12)
            {
                return;
            }

            var minX = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
            var maxX = Math.Min(Lado - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
            var minY = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
            var maxY = Math.Min(Lado - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
            var inv = 1 / area;

            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var (px, py) = (x + 0.5, y + 0.5);
                    var w0 = (((b.X - px) * (c.Y - py)) - ((b.Y - py) * (c.X - px))) * inv;
                    var w1 = (((c.X - px) * (a.Y - py)) - ((c.Y - py) * (a.X - px))) * inv;
                    var w2 = 1 - w0 - w1;

                    // Un poco de holgura en las orillas: las juntas entre piezas no dejan pasar luz.
                    if (w0 < -0.02 || w1 < -0.02 || w2 < -0.02)
                    {
                        continue;
                    }

                    var z = (float)((w0 * a.Z) + (w1 * b.Z) + (w2 * c.Z));
                    var k = (y * Lado) + x;

                    if (z < _prof[k])
                    {
                        _prof[k] = z;
                    }
                }
            }
        }

        /// <summary>Cuanta luz del sol llega al punto (0 a la sombra, 1 al sol), con el filtro de 3 × 3.</summary>
        public double Luz((double X, double Y, double Z) p, (double X, double Y, double Z) n)
        {
            var q = A(MallaDelModelo.Sumar(p, MallaDelModelo.Escalar(n, 0.02)));
            var (cx, cy) = ((int)Math.Floor(q.X), (int)Math.Floor(q.Y));
            var sesgo = 2.5 / _escala;
            var luz = 0.0;
            var n9 = 0;

            for (var j = -1; j <= 1; j++)
            {
                for (var i = -1; i <= 1; i++)
                {
                    var (x, y) = (cx + i, cy + j);
                    n9++;

                    if (x < 0 || y < 0 || x >= Lado || y >= Lado || q.Z - sesgo <= _prof[(y * Lado) + x])
                    {
                        luz++;
                    }
                }
            }

            return luz / n9;
        }
    }

    /// <summary>«Vista frontal · 2400 × 1860 px · 1.2 s» para los avisos y la prueba.</summary>
    public static string Describir(VistaDelRender v, VistaPintada p) =>
        string.Create(CultureInfo.InvariantCulture, $"{Nombre(v)} · {p.Ancho} × {p.Alto} px · {p.Caras} caras, {p.Triangulos} triángulos · {p.Milisegundos / 1000:0.0} s");
}
