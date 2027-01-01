using System.Globalization;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  2.2.1 IDENTIFICACIÓN DE ELEMENTOS: EL MODELO CON EL NOMBRE DE CADA SECCION (RONDA 25)
//
//  «el apartado 2.2.1 es lo mismo pero con el nombre de la sección así como la imagen 5 de ejemplo que se ven secciones de muros, o
//  sea puros shells, y en otra de puro frame». Como «Display > Object Assignments > Section Property» de ETABS, en la memoria modelo:
//  dos figuras de los muros y las losas («Secciones de muros de carga y losas») y dos de las barras («Secciones de castillos, cadenas,
//  columnas y vigas»), cada par desde el frente y desde atras.
//
//  EL DIBUJO es una escena 2D del motor (Escena2D): en el Word un EMF (vectorial, con sus letras) y en la vista previa un SVG, los dos
//  junto a la imagen de la memoria (EditorMemoria.AgregarVistasDelModelo). La vista es ortogonal (como la 3D de ETABS: planta a 30°
//  del eje, elevacion de 28°):
//    - LOS MUROS Y LAS LOSAS con su espesor (Vista3D/MallaDelModelo), cada propiedad de un color (las de mamposteria en rojos, los
//      muros de concreto en azules, las losas en grises y cafes claros, como ETABS), con la luz fija de las figuras de los modos;
//      ordenados del mas lejano al mas cercano (el pintor), con su orilla;
//    - LAS BARRAS como lineas gruesas del color de su seccion, tambien del mas lejano al mas cercano;
//    - EL NOMBRE de la seccion UNA vez por elemento y no encimado (en la memoria modelo se amontonaban): donde mas se ve el elemento
//      (el centro de lo que queda visible de el, contado en una rejilla de pixeles con su profundidad), con la letra a lo que mide
//      (de 6 a 11 px), y solo si no choca con otro nombre ya puesto (los mas grandes primero); en una barra, sobre un recuadro blanco
//      con la orilla de su color;
//    - LA LEYENDA a la derecha: cada propiedad o seccion con su color y cuantos elementos la usan.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Las figuras de 2.2.1 (ver el encabezado del archivo).</summary>
public static class IdentificacionDeElementos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El tamaño de cada escena, px, y lo que abarca el modelo (lo demas es la leyenda).</summary>
    public const double Ancho = 1000;

    public const double Alto = 700;

    public const double AnchoDelModelo = 735;

    /// <summary>Lo que mide cada figura de 2.2.1 a lo ancho en la memoria, pt.</summary>
    public const double AnchoEnLaMemoriaPt = 440;

    /// <summary>La letra de los nombres: la mas chica y la mas grande, px.</summary>
    public const double LetraMinima = 6.5;

    public const double LetraMaxima = 11;

    /// <summary>Los dos lados desde donde se ve (el rumbo desde el centro hacia el ojo, grados desde +X, y la elevacion).</summary>
    public static readonly IReadOnlyList<(string Nombre, double Rumbo, double Elevacion)> Lados = new[]
    {
        ("vista frontal", -120.0, 28.0),
        ("vista posterior", 60.0, 28.0),
    };

    /// <summary>Lo que dibuja cada figura.</summary>
    public enum Que
    {
        MurosYLosas,
        Barras,
    }

    /// <summary>El pie de cada figura (el de la memoria modelo, con el lado).</summary>
    public static string Pie(Que que, int lado) =>
        (que == Que.MurosYLosas ? "Secciones de muros de carga y losas" : "Secciones de castillos, cadenas, columnas y vigas") + " (" + Lados[lado].Nombre + ")";

    /// <summary>El nombre del archivo («secciones-muros-1»).</summary>
    public static string Nombre(Que que, int lado) => (que == Que.MurosYLosas ? "secciones-muros-" : "secciones-barras-") + (lado + 1).ToString(Inv);

    /// <summary>Un nombre puesto en el dibujo (para la prueba): su pieza, su texto y su caja en px.</summary>
    public sealed record Rotulo(int Pieza, string Texto, double X0, double Y0, double X1, double Y1);

    /// <summary>La escena y lo que lleva: los nombres puestos, la leyenda (seccion, color, cuantos) y los elementos que no llevan nombre.</summary>
    public sealed record Figura(Escena2D Escena, IReadOnlyList<Rotulo> Rotulos, IReadOnlyList<(string Seccion, Color32 Color, int Cuantos)> Leyenda, int Elementos);

    private static bool EsArea(Pieza3D p) => p.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa;

    private static string NombreDe(Pieza3D p) => p.Seccion.Trim().Length > 0 ? p.Seccion.Trim() : "(sin sección)";

    /// <summary>Los colores de cada propiedad o seccion, en el orden de la leyenda (por tipo y por nombre).</summary>
    public static List<(string Seccion, Color32 Color, int Cuantos)> Colores(IReadOnlyList<Pieza3D> piezas, Que que)
    {
        var grupos = piezas.Where(p => EsArea(p) == (que == Que.MurosYLosas))
            .GroupBy(NombreDe, StringComparer.Ordinal)
            .Select(g => (Seccion: g.Key, Primera: g.First(), Cuantos: g.Count()))
            .OrderBy(g => Orden(g.Primera)).ThenBy(g => g.Seccion, StringComparer.Ordinal)
            .ToList();
        var usados = new Dictionary<int, int>();
        var res = new List<(string, Color32, int)>();

        foreach (var g in grupos)
        {
            var familia = Familia(g.Primera);
            var k = usados.GetValueOrDefault(familia);
            usados[familia] = k + 1;
            res.Add((g.Seccion, Paleta(familia, k), g.Cuantos));
        }

        return res;
    }

    private static int Orden(Pieza3D p) => p.Tipo switch
    {
        TipoPieza3D.Muro => 0,
        TipoPieza3D.Losa => 1,
        TipoPieza3D.Columna => 2,
        TipoPieza3D.Trabe => 3,
        _ => 4,
    };

    // La familia de colores: 0 muros de mamposteria (rojos), 1 muros de concreto (azules), 2 losas (grises), 3 barras de concreto,
    // 4 barras de acero, 5 de madera.
    private static int Familia(Pieza3D p)
    {
        var m = ModeloParaVistas.De(p);

        if (EsArea(p))
        {
            return p.Tipo == TipoPieza3D.Losa ? 2 : m == MaterialDeVista.Mamposteria ? 0 : 1;
        }

        return m switch
        {
            MaterialDeVista.Acero => 4,
            MaterialDeVista.Madera => 5,
            _ => 3,
        };
    }

    private static readonly string[][] Paletas =
    {
        new[] { "C81E1E", "E8772E", "9E2A5E", "D94F4F", "B5541C", "F0A23C" },
        new[] { "4F74B8", "2E9AA6", "6C5FB5", "7FA6D9", "3B8F6A", "8E7CC3" },
        new[] { "A9A9A9", "C9B28B", "8FA3A8", "D0CCC0", "9C8F7A", "B8C4B0" },
        new[] { "1F4FB5", "00897B", "7B3FA0", "2E7D32", "C0392B", "D68910", "5D6D7E", "AD1457" },
        new[] { "34495E", "1ABC9C", "8E44AD", "2980B9" },
        new[] { "8B5A2B", "A0522D", "6D4C41" },
    };

    private static Color32 Paleta(int familia, int k)
    {
        var p = Paletas[familia];
        var c = Color32.DeHex(p[k % p.Length]);

        // Si se acaban, la vuelta siguiente un poco mas clara.
        return k < p.Length ? c : Color32.Rgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40));
    }

    // ------------------------------------------------------------------ la vista

    private sealed class Ortogonal
    {
        public (double X, double Y, double Z) Derecha;
        public (double X, double Y, double Z) Arriba;
        public (double X, double Y, double Z) HaciaElOjo;
        public double Escala;
        public double Cx;
        public double Cy;

        public Punto2D P((double X, double Y, double Z) p) =>
            new(Cx + (Escala * MallaDelModelo.Punto(p, Derecha)), Cy - (Escala * MallaDelModelo.Punto(p, Arriba)));

        /// <summary>Mas grande = mas cerca.</summary>
        public double Cerca((double X, double Y, double Z) p) => MallaDelModelo.Punto(p, HaciaElOjo);
    }

    private static Ortogonal Vista(IEnumerable<(double X, double Y, double Z)> puntos, double rumbo, double elevacion)
    {
        var (a, e) = (rumbo * Math.PI / 180, elevacion * Math.PI / 180);
        var v = new Ortogonal { HaciaElOjo = (Math.Cos(e) * Math.Cos(a), Math.Cos(e) * Math.Sin(a), Math.Sin(e)) };
        v.Derecha = MallaDelModelo.Unitario(MallaDelModelo.Cruz((0, 0, 1), v.HaciaElOjo));
        v.Arriba = MallaDelModelo.Cruz(v.HaciaElOjo, v.Derecha);
        double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;

        foreach (var p in puntos)
        {
            var (u, w) = (MallaDelModelo.Punto(p, v.Derecha), MallaDelModelo.Punto(p, v.Arriba));
            (u0, v0, u1, v1) = (Math.Min(u0, u), Math.Min(v0, w), Math.Max(u1, u), Math.Max(v1, w));
        }

        const double margen = 22;
        v.Escala = Math.Min((AnchoDelModelo - (2 * margen)) / Math.Max(1e-6, u1 - u0), (Alto - (2 * margen)) / Math.Max(1e-6, v1 - v0));
        v.Cx = (AnchoDelModelo / 2) - (v.Escala * (u0 + u1) / 2);
        v.Cy = (Alto / 2) + (v.Escala * (v0 + v1) / 2);
        return v;
    }

    /// <summary>La figura de los muros y las losas, o de las barras, desde uno de los Lados. Null si el modelo no tiene de esos elementos.</summary>
    public static Figura? Dibujar(ModeloParaVistas modelo, Que que, int lado)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        var piezas = modelo.Piezas;
        var incluir = new Func<Pieza3D, bool>(p => EsArea(p) == (que == Que.MurosYLosas));

        if (!piezas.Any(incluir))
        {
            return null;
        }

        var colores = Colores(piezas, que);
        var colorDe = colores.ToDictionary(c => c.Seccion, c => c.Color, StringComparer.Ordinal);
        var (_, rumbo, elev) = Lados[Math.Clamp(lado, 0, Lados.Count - 1)];
        var e = new Escena2D(Ancho, Alto);
        var rotulos = new List<Rotulo>();

        // Toda la estructura encuadra la vista (asi las dos figuras de un lado tienen la misma escala y el mismo lugar).
        var todas = MallaDelModelo.Caras(piezas);
        var bordes = todas.SelectMany(c => c.Puntos).ToList();
        var barrasExtremos = piezas.Where(p => !EsArea(p)).SelectMany(p => new[] { (p.X1, p.Y1, p.Z1), (p.X2, p.Y2, p.Z2) });
        var v = Vista(bordes.Concat(barrasExtremos), rumbo, elev);

        // La rejilla de visibilidad: que pieza se ve en cada pixel (a la mitad de px), con su profundidad.
        const double k = 2;
        var (gw, gh) = ((int)(AnchoDelModelo * k), (int)(Alto * k));
        var prof = new float[gw * gh];
        var quien = new int[gw * gh];
        Array.Fill(prof, float.MinValue);
        Array.Fill(quien, -1);

        if (que == Que.MurosYLosas)
        {
            var caras = MallaDelModelo.Caras(piezas, incluir)
                .Where(c => MallaDelModelo.Punto(c.Normal, v.HaciaElOjo) > 1e-9)
                .Select(c => (C: c, P: c.Puntos.Average(q => v.Cerca(q))))
                .OrderBy(x => x.P)
                .ToList();
            var luz = SolidosDelModelo.Luz(v.Derecha, v.Arriba, v.HaciaElOjo);

            foreach (var (c, p) in caras)
            {
                var color = colorDe[NombreDe(piezas[c.Pieza])];
                var sombra = SolidosDelModelo.Sombra(c.Normal.X, c.Normal.Y, c.Normal.Z, luz);
                var relleno = color.Escalado(0.55 + (0.5 * sombra));
                var puntos = c.Puntos.Select(v.P).ToList();
                e.Primitivas.Add(new Poligono(puntos, relleno, relleno.Escalado(0.55), 0.6) { Capa = "area", Profundidad = p });

                foreach (var (a, b, cc) in MallaDelModelo.Triangular(c))
                {
                    Rejilla(c.Puntos[a], c.Puntos[b], c.Puntos[cc], v, k, gw, gh, prof, quien, c.Pieza, 0);
                }
            }
        }
        else
        {
            var barras = piezas.Select((p, i) => (p, i)).Where(x => incluir(x.p))
                .Select(x => (x.p, x.i, A: (x.p.X1, x.p.Y1, x.p.Z1 + x.p.MovidoZI), B: (x.p.X2, x.p.Y2, x.p.Z2 + x.p.MovidoZJ)))
                .OrderBy(x => (v.Cerca(x.A) + v.Cerca(x.B)) / 2)
                .ToList();

            foreach (var (p, i, a, b) in barras)
            {
                var color = colorDe[NombreDe(p)];
                e.Primitivas.Add(new Linea(v.P(a), v.P(b), color, 2.2) { Capa = "barra" });

                // En la rejilla, la barra como una franja de 3 px (para que un nombre no tape otra barra de enfrente).
                var (pa, pb) = (v.P(a), v.P(b));
                var (dx, dy) = (pb.X - pa.X, pb.Y - pa.Y);
                var l = Math.Sqrt((dx * dx) + (dy * dy));
                var pasos = Math.Max(1, (int)(l * k));

                for (var s = 0; s <= pasos; s++)
                {
                    var t = s / (double)pasos;
                    var (x, y) = (pa.X + (dx * t), pa.Y + (dy * t));
                    var z = (float)((v.Cerca(a) * (1 - t)) + (v.Cerca(b) * t));

                    for (var oy = -1; oy <= 1; oy++)
                    {
                        for (var ox = -1; ox <= 1; ox++)
                        {
                            var (gx, gy) = ((int)(x * k) + ox, (int)(y * k) + oy);

                            if (gx >= 0 && gy >= 0 && gx < gw && gy < gh && z >= prof[(gy * gw) + gx])
                            {
                                prof[(gy * gw) + gx] = z;
                                quien[(gy * gw) + gx] = i;
                            }
                        }
                    }
                }
            }
        }

        // Lo que se ve de cada pieza: cuantos pixeles, su centro y su caja.
        var visto = new Dictionary<int, (long N, double Sx, double Sy, int X0, int Y0, int X1, int Y1)>();

        for (var gy = 0; gy < gh; gy++)
        {
            for (var gx = 0; gx < gw; gx++)
            {
                var i = quien[(gy * gw) + gx];

                if (i < 0)
                {
                    continue;
                }

                var a = visto.TryGetValue(i, out var x) ? x : (0, 0, 0, int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
                visto[i] = (a.N + 1, a.Sx + gx, a.Sy + gy, Math.Min(a.X0, gx), Math.Min(a.Y0, gy), Math.Max(a.X1, gx), Math.Max(a.Y1, gy));
            }
        }

        // Los nombres: de los mas vistos a los menos, cada uno donde se ve y si no choca con los puestos.
        var puestos = new List<(double X0, double Y0, double X1, double Y1)>();
        var textos = new List<Primitiva>();

        foreach (var (i, s) in visto.OrderByDescending(x => x.Value.N).ThenBy(x => x.Key))
        {
            var p = piezas[i];
            var nombre = NombreDe(p);
            var (cx, cy) = (s.Sx / s.N, s.Sy / s.N);

            // El centro de lo visible puede caer fuera (una L): el pixel visible mas cercano a el.
            if (quien[((int)cy * gw) + (int)cx] != i)
            {
                var mejor = double.MaxValue;

                for (var gy = s.Y0; gy <= s.Y1; gy++)
                {
                    for (var gx = s.X0; gx <= s.X1; gx++)
                    {
                        if (quien[(gy * gw) + gx] == i && ((gx - cx) * (gx - cx)) + ((gy - cy) * (gy - cy)) is var d && d < mejor)
                        {
                            (mejor, cx, cy) = (d, gx, gy);
                        }
                    }
                }
            }

            var (x, y) = (cx / k, cy / k);
            var (anchoVisto, altoVisto) = ((s.X1 - s.X0 + 1) / k, (s.Y1 - s.Y0 + 1) / k);
            double letra;

            if (EsArea(p))
            {
                // A lo que cabe: el nombre a lo ancho de lo visible (un poco mas, si es angosto) y la letra a lo alto.
                letra = Math.Min(LetraMaxima, Math.Min(altoVisto * 0.4, anchoVisto * 0.9 / Math.Max(1, EmfDeEscena.AnchoEnArial(nombre, 1, false))));
            }
            else
            {
                var largo = Math.Sqrt((anchoVisto * anchoVisto) + (altoVisto * altoVisto));
                letra = Math.Min(LetraMaxima - 1.5, largo * 0.8 / Math.Max(1, EmfDeEscena.AnchoEnArial(nombre, 1, false)));
            }

            if (letra < LetraMinima)
            {
                continue;
            }

            // Donde va: en un muro o una losa, el centro de lo visible; en una barra, su mitad o, si ahi choca, un poco antes o despues.
            var lugares = new List<(double X, double Y)> { (x, y) };

            if (!EsArea(p))
            {
                var (pa, pb) = (v.P((p.X1, p.Y1, p.Z1 + p.MovidoZI)), v.P((p.X2, p.Y2, p.Z2 + p.MovidoZJ)));
                lugares = new[] { 0.5, 0.35, 0.65, 0.25, 0.75 }.Select(t => (pa.X + ((pb.X - pa.X) * t), pa.Y + ((pb.Y - pa.Y) * t)))
                    .Where(q => (int)(q.Item2 * k) is var gy && (int)(q.Item1 * k) is var gx && gx >= 0 && gy >= 0 && gx < gw && gy < gh && quien[(gy * gw) + gx] == i)
                    .ToList();
            }

            foreach (var (lx, ly) in lugares)
            {
                if (Poner(lx, ly))
                {
                    break;
                }
            }

            bool Poner(double x, double y)
            {
                var w = EmfDeEscena.AnchoEnArial(nombre, letra, false);
                var h = letra * MedidasDeTexto.AltoDeRenglon;
                var caja = (x - (w / 2) - 2, y - (h / 2) - 1, x + (w / 2) + 2, y + (h / 2) + 1);

                if (caja.Item1 < 2 || caja.Item3 > AnchoDelModelo - 2 || caja.Item2 < 2 || caja.Item4 > Alto - 2
                    || puestos.Any(q => caja.Item1 < q.X1 && caja.Item3 > q.X0 && caja.Item2 < q.Y1 && caja.Item4 > q.Y0))
                {
                    return false;
                }

                // Lo que tapa el nombre: en un muro o una losa, casi todo debe ser de ella (no un pedazo que se asoma detras de otra); en una
                // barra, casi nada de otras barras (el recuadro no tapa a las vecinas).
                var (propios, ajenos, total) = (0, 0, 0);

                for (var gy = (int)(caja.Item2 * k); gy < (int)(caja.Item4 * k); gy++)
                {
                    for (var gx = (int)(caja.Item1 * k); gx < (int)(caja.Item3 * k); gx++)
                    {
                        if (gx < 0 || gy < 0 || gx >= gw || gy >= gh)
                        {
                            return false;
                        }

                        total++;
                        var q = quien[(gy * gw) + gx];
                        propios += q == i ? 1 : 0;
                        ajenos += q >= 0 && q != i ? 1 : 0;
                    }
                }

                if (total == 0 || (EsArea(p) ? propios < 0.8 * total : ajenos > 0.08 * total))
                {
                    return false;
                }

                puestos.Add(caja);
                var color = colorDe[nombre];

                if (EsArea(p))
                {
                    var claro = (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B) > 150;
                    textos.Add(new Texto(new Punto2D(x, y), nombre, claro ? Color32.Rgb(25, 25, 25) : Color32.Rgb(255, 255, 255), letra,
                        AlineacionHorizontal.Centro, AlineacionVertical.Centro) { Capa = "nombre" });
                }
                else
                {
                    textos.Add(new Poligono(new[]
                    {
                        new Punto2D(caja.Item1, caja.Item2), new Punto2D(caja.Item3, caja.Item2), new Punto2D(caja.Item3, caja.Item4), new Punto2D(caja.Item1, caja.Item4),
                    }, Color32.Rgb(255, 255, 255), color, 0.6) { Capa = "nombre" });
                    textos.Add(new Texto(new Punto2D(x, y), nombre, Color32.Rgb(25, 25, 25), letra, AlineacionHorizontal.Centro, AlineacionVertical.Centro) { Capa = "nombre" });
                }

                rotulos.Add(new Rotulo(i, nombre, caja.Item1, caja.Item2, caja.Item3, caja.Item4));
                return true;
            }
        }

        e.Primitivas.AddRange(textos);
        Leyenda(e, colores, que);
        Ejes(e, v);
        return new Figura(e, rotulos, colores, piezas.Count(incluir));
    }

    /// <summary>Un triangulo en la rejilla de visibilidad.</summary>
    private static void Rejilla((double X, double Y, double Z) a3, (double X, double Y, double Z) b3, (double X, double Y, double Z) c3, Ortogonal v, double k,
        int gw, int gh, float[] prof, int[] quien, int pieza, double sesgo)
    {
        var (a, b, c) = (v.P(a3), v.P(b3), v.P(c3));
        var (za, zb, zc) = (v.Cerca(a3) + sesgo, v.Cerca(b3) + sesgo, v.Cerca(c3) + sesgo);
        var (ax, ay, bx, by, cx, cy) = (a.X * k, a.Y * k, b.X * k, b.Y * k, c.X * k, c.Y * k);
        var area = ((bx - ax) * (cy - ay)) - ((by - ay) * (cx - ax));

        if (Math.Abs(area) < 1e-9)
        {
            return;
        }

        var x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx))));
        var x1 = Math.Min(gw - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
        var y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy))));
        var y1 = Math.Min(gh - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
        var inv = 1 / area;

        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var (px, py) = (x + 0.5, y + 0.5);
                var w0 = (((bx - px) * (cy - py)) - ((by - py) * (cx - px))) * inv;
                var w1 = (((cx - px) * (ay - py)) - ((cy - py) * (ax - px))) * inv;
                var w2 = 1 - w0 - w1;

                if (w0 < 0 || w1 < 0 || w2 < 0)
                {
                    continue;
                }

                var z = (float)((w0 * za) + (w1 * zb) + (w2 * zc));
                var i = (y * gw) + x;

                if (z >= prof[i])
                {
                    prof[i] = z;
                    quien[i] = pieza;
                }
            }
        }
    }

    /// <summary>La leyenda a la derecha: el titulo, y cada seccion con su color y cuantos elementos la usan (las que quepan).</summary>
    private static void Leyenda(Escena2D e, List<(string Seccion, Color32 Color, int Cuantos)> colores, Que que)
    {
        var x = AnchoDelModelo + 12;
        var y = 26.0;
        e.Primitivas.Add(new Texto(new Punto2D(x, y), que == Que.MurosYLosas ? "Propiedades de muros y losas" : "Secciones de barras",
            Color32.Rgb(0, 32, 96), 12.5, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, true) { Capa = "leyenda" });
        y += 22;
        var renglon = Math.Min(20, (Alto - y - 24) / Math.Max(1, colores.Count));
        var letra = Math.Clamp(renglon * 0.55, 7, 10.5);
        var ancho = Ancho - x - 30;

        for (var i = 0; i < colores.Count; i++)
        {
            var (s, c, n) = colores[i];
            var yy = y + (i * renglon);
            var t = $"{s} ({n.ToString(Inv)})";

            while (t.Length > 4 && MedidasDeTexto.Ancho(t, letra) > ancho)
            {
                t = t[..^2] + "…";
            }

            if (que == Que.MurosYLosas)
            {
                e.Primitivas.Add(new Poligono(new[]
                {
                    new Punto2D(x, yy - 5), new Punto2D(x + 18, yy - 5), new Punto2D(x + 18, yy + 5), new Punto2D(x, yy + 5),
                }, c, c.Escalado(0.6), 0.6) { Capa = "leyenda" });
            }
            else
            {
                e.Primitivas.Add(new Linea(new Punto2D(x, yy), new Punto2D(x + 18, yy), c, 3) { Capa = "leyenda" });
            }

            e.Primitivas.Add(new Texto(new Punto2D(x + 24, yy), t, Color32.Rgb(30, 30, 30), letra, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro)
            {
                Capa = "leyenda",
            });
        }
    }

    /// <summary>La triada X, Y, Z abajo a la izquierda (rojo, verde y azul, como ETABS).</summary>
    private static void Ejes(Escena2D e, Ortogonal v)
    {
        var (x0, y0) = (30.0, Alto - 30);

        foreach (var (eje, d, color) in new[]
                 {
                     ("X", (1.0, 0.0, 0.0), Color32.Rgb(200, 40, 40)), ("Y", (0.0, 1.0, 0.0), Color32.Rgb(30, 150, 60)), ("Z", (0.0, 0.0, 1.0), Color32.Rgb(40, 80, 200)),
                 })
        {
            var (px, py) = (MallaDelModelo.Punto(d, v.Derecha), -MallaDelModelo.Punto(d, v.Arriba));
            var fin = new Punto2D(x0 + (px * 22), y0 + (py * 22));
            e.Primitivas.Add(new Linea(new Punto2D(x0, y0), fin, color, 1.6) { Capa = "ejes" });
            e.Primitivas.Add(new Texto(new Punto2D(x0 + (px * 30), y0 + (py * 30)), eje, color, 9.5, AlineacionHorizontal.Centro, AlineacionVertical.Centro, true)
            {
                Capa = "ejes",
            });
        }
    }

    /// <summary>El EMF de la figura (para el Word) a su ancho en la memoria.</summary>
    public static byte[] Emf(Figura f, string descripcion) =>
        EmfDeEscena.Escribir(new[] { new EscenaEnLienzo(f.Escena, 0, 0) }, f.Escena.Ancho, f.Escena.Alto, AnchoEnLaMemoriaPt, descripcion);

    /// <summary>El SVG de la figura (para la vista previa).</summary>
    public static string Svg(Figura f) => SvgDeEscena.Escribir(f.Escena);
}
