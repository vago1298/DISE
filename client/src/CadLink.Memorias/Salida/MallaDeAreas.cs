using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA MALLA DE LOS MUROS Y LAS LOSAS, COMO LA DE ETABS (RONDA 26)
//
//  «Para las otras figuras de desplazamiento y modos de vibrar aplica el mismo mesh que en ETABS para que se vea profesional».
//  Cada muro y cada losa de la deformada se parte en su malla, como la «auto-malla» que ETABS dibuja en la forma deformada con
//  contornos (RasterDeLaMalla la pinta):
//    - un cuadrilatero en n × m cuadritos (bilineal: sirve aunque la deformada lo tuerza);
//    - un triangulo en k² triangulitos;
//    - un poligono de mas lados (una losa en L, un muro con sus puntos en las orillas) en una rejilla de cuadros alineada con su lado
//      mas largo, cada cuadro recortado con el poligono (Sutherland–Hodgman), como la malla rectangular de ETABS;
//    - cuantos, por lo que mide cada lado en el dibujo: un cuadrito de unos PasoPx px del lienzo (unos 8 pt en el papel), hasta
//      MaxPorLado por lado;
//    - cada vertice de la malla con el valor de la escala (el |u| / |u|max) interpolado de los nudos del area, para que el color
//      cambie suave dentro de cada cuadrito y de un area a otra (el contorno de ETABS).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>La malla de los muros y las losas de las figuras de la memoria (ver el encabezado del archivo).</summary>
public static class MallaDeAreas
{
    /// <summary>Lo que mide un cuadrito de la malla en el dibujo, px del lienzo.</summary>
    public const double PasoPx = 11;

    /// <summary>Cuantos cuadritos van a lo mas por lado de un area (y por lado de la rejilla de un poligono).</summary>
    public const int MaxPorLado = 16;

    /// <summary>Un cuadrito (o triangulito, o cuadro recortado): sus vertices en 3D y el valor de la escala en cada uno.</summary>
    public readonly record struct CeldaDeMalla((double X, double Y, double Z)[] V, double[] T);

    /// <summary>Cuantos pedazos lleva un lado que mide «px» en el dibujo.</summary>
    public static int Pedazos(double px, double paso) => Math.Clamp((int)Math.Ceiling((px / Math.Max(1, paso)) - 0.15), 1, MaxPorLado);

    /// <summary>
    /// Las celdas de un area (vertices en 3D y el valor de la escala en cada uno); «largo» da lo que mide en el dibujo el segmento
    /// entre dos puntos, px.
    /// </summary>
    public static List<CeldaDeMalla> Celdas(IReadOnlyList<(double X, double Y, double Z)> v, IReadOnlyList<double> t,
        Func<(double X, double Y, double Z), (double X, double Y, double Z), double> largo, double paso = PasoPx)
    {
        var res = new List<CeldaDeMalla>();

        if (v.Count == 4)
        {
            Cuadrilatero(res, v, t, largo, paso);
        }
        else if (v.Count == 3)
        {
            Triangulo(res, v[0], v[1], v[2], t[0], t[1], t[2], largo, paso);
        }
        else if (v.Count > 4)
        {
            PorRejilla(res, v, t, largo, paso);
        }

        return res;
    }

    private static (double X, double Y, double Z) Mezcla((double X, double Y, double Z) a, (double X, double Y, double Z) b, double f) =>
        (a.X + ((b.X - a.X) * f), a.Y + ((b.Y - a.Y) * f), a.Z + ((b.Z - a.Z) * f));

    private static void Cuadrilatero(List<CeldaDeMalla> res, IReadOnlyList<(double X, double Y, double Z)> v, IReadOnlyList<double> t,
        Func<(double X, double Y, double Z), (double X, double Y, double Z), double> largo, double paso)
    {
        // s va del lado 0-3 al 1-2; r del lado 0-1 al 3-2.
        var n = Pedazos(Math.Max(largo(v[0], v[1]), largo(v[3], v[2])), paso);
        var m = Pedazos(Math.Max(largo(v[1], v[2]), largo(v[0], v[3])), paso);

        (double X, double Y, double Z) P(int i, int j) => Mezcla(Mezcla(v[0], v[1], (double)i / n), Mezcla(v[3], v[2], (double)i / n), (double)j / m);

        double T(int i, int j)
        {
            var (s, r) = ((double)i / n, (double)j / m);
            return ((1 - r) * (((1 - s) * t[0]) + (s * t[1]))) + (r * (((1 - s) * t[3]) + (s * t[2])));
        }

        for (var j = 0; j < m; j++)
        {
            for (var i = 0; i < n; i++)
            {
                res.Add(new CeldaDeMalla(new[] { P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1) }, new[] { T(i, j), T(i + 1, j), T(i + 1, j + 1), T(i, j + 1) }));
            }
        }
    }

    private static void Triangulo(List<CeldaDeMalla> res, (double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c,
        double ta, double tb, double tc, Func<(double X, double Y, double Z), (double X, double Y, double Z), double> largo, double paso)
    {
        var k = Pedazos(Math.Max(largo(a, b), Math.Max(largo(b, c), largo(c, a))), paso);

        // El punto (i, j) = a + i/k (b − a) + j/k (c − a), con i + j ≤ k.
        (double X, double Y, double Z) P(int i, int j) =>
            (a.X + ((((b.X - a.X) * i) + ((c.X - a.X) * j)) / k), a.Y + ((((b.Y - a.Y) * i) + ((c.Y - a.Y) * j)) / k), a.Z + ((((b.Z - a.Z) * i) + ((c.Z - a.Z) * j)) / k));

        double T(int i, int j) => ta + ((((tb - ta) * i) + ((tc - ta) * j)) / k);

        for (var j = 0; j < k; j++)
        {
            for (var i = 0; i + j < k; i++)
            {
                res.Add(new CeldaDeMalla(new[] { P(i, j), P(i + 1, j), P(i, j + 1) }, new[] { T(i, j), T(i + 1, j), T(i, j + 1) }));

                if (i + j + 1 < k)
                {
                    res.Add(new CeldaDeMalla(new[] { P(i + 1, j), P(i + 1, j + 1), P(i, j + 1) }, new[] { T(i + 1, j), T(i + 1, j + 1), T(i, j + 1) }));
                }
            }
        }
    }

    /// <summary>Un poligono de mas de cuatro lados: la rejilla en su plano, alineada con su lado mas largo, recortada con el.</summary>
    private static void PorRejilla(List<CeldaDeMalla> res, IReadOnlyList<(double X, double Y, double Z)> v, IReadOnlyList<double> t,
        Func<(double X, double Y, double Z), (double X, double Y, double Z), double> largo, double paso)
    {
        var n = v.Count;
        var normal = Normal(v);
        var (mayor, lado) = (0.0, 0);
        var pxPorUnidad = 0.0;

        for (var i = 0; i < n; i++)
        {
            var d = MallaDelModelo.Norma(MallaDelModelo.Restar(v[(i + 1) % n], v[i]));

            if (d > mayor)
            {
                (mayor, lado) = (d, i);
            }

            if (d > 1e-12)
            {
                pxPorUnidad = Math.Max(pxPorUnidad, largo(v[i], v[(i + 1) % n]) / d);
            }
        }

        if (mayor < 1e-12 || pxPorUnidad <= 0)
        {
            return;
        }

        var u = MallaDelModelo.Unitario(MallaDelModelo.Restar(v[(lado + 1) % n], v[lado]));
        var w = MallaDelModelo.Unitario(MallaDelModelo.Cruz(normal, u));
        var o = v[lado];
        var q = v.Select(p => (X: MallaDelModelo.Punto(MallaDelModelo.Restar(p, o), u), Y: MallaDelModelo.Punto(MallaDelModelo.Restar(p, o), w))).ToList();
        var tris = MallaDelModelo.Triangular(q.Select(p => (p.X, p.Y)).ToList());

        if (tris.Count == 0)
        {
            return;
        }

        var (x0, x1, y0, y1) = (q.Min(p => p.X), q.Max(p => p.X), q.Min(p => p.Y), q.Max(p => p.Y));
        var paso3D = paso / pxPorUnidad;
        var nx = Math.Clamp((int)Math.Ceiling(((x1 - x0) / paso3D) - 0.15), 1, MaxPorLado);
        var ny = Math.Clamp((int)Math.Ceiling(((y1 - y0) / paso3D) - 0.15), 1, MaxPorLado);
        var (dx, dy) = ((x1 - x0) / nx, (y1 - y0) / ny);
        var minimo = 1e-6 * dx * dy;

        // El valor y el punto 3D de un punto del plano: por el triangulo que lo tiene (o el mas cercano).
        ((double X, double Y, double Z) P, double T) En((double X, double Y) p)
        {
            var (mejor, bi) = (double.NegativeInfinity, (0, 0, 0, 0.0, 0.0, 0.0));

            foreach (var (a, b, c) in tris)
            {
                var (ax, ay, bx, by, cx, cy) = (q[a].X, q[a].Y, q[b].X, q[b].Y, q[c].X, q[c].Y);
                var det = ((by - cy) * (ax - cx)) + ((cx - bx) * (ay - cy));

                if (Math.Abs(det) < 1e-18)
                {
                    continue;
                }

                var l1 = (((by - cy) * (p.X - cx)) + ((cx - bx) * (p.Y - cy))) / det;
                var l2 = (((cy - ay) * (p.X - cx)) + ((ax - cx) * (p.Y - cy))) / det;
                var l3 = 1 - l1 - l2;
                var peor = Math.Min(l1, Math.Min(l2, l3));

                if (peor > mejor)
                {
                    (mejor, bi) = (peor, (a, b, c, l1, l2, l3));
                }
            }

            var (ia, ib, ic, m1, m2, m3) = bi;

            // Fuera de todos (por redondeo en la orilla): lo del mas cercano, con sus pesos recortados.
            (m1, m2, m3) = (Math.Max(0, m1), Math.Max(0, m2), Math.Max(0, m3));
            var s = m1 + m2 + m3;
            (m1, m2, m3) = s > 0 ? (m1 / s, m2 / s, m3 / s) : (1.0 / 3, 1.0 / 3, 1.0 / 3);
            var punto = (X: (v[ia].X * m1) + (v[ib].X * m2) + (v[ic].X * m3), Y: (v[ia].Y * m1) + (v[ib].Y * m2) + (v[ic].Y * m3), Z: (v[ia].Z * m1) + (v[ib].Z * m2) + (v[ic].Z * m3));
            return (punto, (t[ia] * m1) + (t[ib] * m2) + (t[ic] * m3));
        }

        var poligono = q.Select(p => (p.X, p.Y)).ToList();

        for (var j = 0; j < ny; j++)
        {
            for (var i = 0; i < nx; i++)
            {
                var recorte = Recortar(poligono, x0 + (i * dx), y0 + (j * dy), x0 + ((i + 1) * dx), y0 + ((j + 1) * dy));

                if (recorte.Count < 3 || Math.Abs(Area(recorte)) < minimo)
                {
                    continue;
                }

                var puntos = recorte.Select(En).ToArray();
                res.Add(new CeldaDeMalla(puntos.Select(x => x.P).ToArray(), puntos.Select(x => x.T).ToArray()));
            }
        }
    }

    /// <summary>El poligono recortado con el rectangulo (Sutherland–Hodgman: el rectangulo es convexo).</summary>
    internal static List<(double X, double Y)> Recortar(List<(double X, double Y)> p, double x0, double y0, double x1, double y1)
    {
        var res = p;

        foreach (var (dentro, corte) in new (Func<(double X, double Y), bool>, Func<(double X, double Y), (double X, double Y), (double X, double Y)>)[]
                 {
                     (a => a.X >= x0, (a, b) => (x0, a.Y + ((b.Y - a.Y) * (x0 - a.X) / (b.X - a.X)))),
                     (a => a.X <= x1, (a, b) => (x1, a.Y + ((b.Y - a.Y) * (x1 - a.X) / (b.X - a.X)))),
                     (a => a.Y >= y0, (a, b) => (a.X + ((b.X - a.X) * (y0 - a.Y) / (b.Y - a.Y)), y0)),
                     (a => a.Y <= y1, (a, b) => (a.X + ((b.X - a.X) * (y1 - a.Y) / (b.Y - a.Y)), y1)),
                 })
        {
            if (res.Count == 0)
            {
                break;
            }

            var sale = new List<(double X, double Y)>(res.Count + 4);

            for (var k = 0; k < res.Count; k++)
            {
                var (a, b) = (res[k], res[(k + 1) % res.Count]);
                var (ea, eb) = (dentro(a), dentro(b));

                if (ea)
                {
                    sale.Add(a);
                }

                if (ea != eb)
                {
                    sale.Add(corte(a, b));
                }
            }

            res = sale;
        }

        return res;
    }

    private static double Area(List<(double X, double Y)> p)
    {
        var a = 0.0;

        for (var k = 0; k < p.Count; k++)
        {
            var (x0, y0) = p[k];
            var (x1, y1) = p[(k + 1) % p.Count];
            a += (x0 * y1) - (x1 * y0);
        }

        return a / 2;
    }

    /// <summary>La normal de Newell del poligono (unitaria; hacia +Z si no tiene area).</summary>
    public static (double X, double Y, double Z) Normal(IReadOnlyList<(double X, double Y, double Z)> v)
    {
        var (nx, ny, nz) = (0.0, 0.0, 0.0);

        for (var i = 0; i < v.Count; i++)
        {
            var (a, b) = (v[i], v[(i + 1) % v.Count]);
            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }

        var l = Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
        return l < 1e-12 ? (0, 0, 1) : (nx / l, ny / l, nz / l);
    }
}
