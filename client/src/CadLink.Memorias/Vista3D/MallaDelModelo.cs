namespace CadLink.Memorias.Vista3D;

// ============================================================================
//  EL MODELO COMO CARAS PLANAS EN 3D, PARA LAS VISTAS DE LA MEMORIA (RONDA 25)
//
//  Cada pieza del modelo guardado (ModeloParaVistas) como un solido de caras planas, con las MISMAS reglas del visor 3D
//  (EscenaVista3D): la barra es su seccion (SeccionDeBarra: el contorno del plano, el circulo o el rectangulo de sus medidas) extruida
//  de un nudo al otro con su triedro (TriedroDeBarra: el giro de los ejes locales y el punto de insercion); el muro y la losa, su
//  poligono con su espesor, medio a cada lado de su plano (EspesorDePanel, NormalDe). Un circulo va como poligono de 16 lados; el hueco
//  de un cajon no se dibuja (por fuera se ve igual).
//
//  Cada cara lleva su pieza, su normal hacia afuera, su material (ModeloParaVistas.De) y la direccion de la veta (el eje de la barra;
//  en un muro o una losa, la horizontal de su plano): la usan las vistas «realistas» de 2.1.1 (Salida/VistasDelModelo.cs, que la
//  parten en triangulos con Triangular) y las de 2.2.1 (Salida/IdentificacionDeElementos.cs).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una cara plana de una pieza: sus vertices (en orden, hacia afuera por la regla de la mano derecha) y lo que la pinta.</summary>
public sealed record CaraDelModelo(
    int Pieza,
    IReadOnlyList<(double X, double Y, double Z)> Puntos,
    (double X, double Y, double Z) Normal,
    MaterialDeVista Material,
    (double X, double Y, double Z) Veta,
    bool DeArea);

/// <summary>Las caras de todas las piezas del modelo (ver el encabezado del archivo).</summary>
public static class MallaDelModelo
{
    /// <summary>Los lados del poligono de una seccion redonda.</summary>
    public const int LadosDelCirculo = 16;

    /// <summary>Las caras de las piezas que «incluir» deja (todas, si es null).</summary>
    public static List<CaraDelModelo> Caras(IReadOnlyList<Pieza3D> piezas, Func<Pieza3D, bool>? incluir = null)
    {
        ArgumentNullException.ThrowIfNull(piezas);
        var res = new List<CaraDelModelo>(piezas.Count * 6);

        for (var i = 0; i < piezas.Count; i++)
        {
            var p = piezas[i];

            if (incluir is not null && !incluir(p))
            {
                continue;
            }

            if (p.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa)
            {
                Panel(res, i, p);
            }
            else
            {
                Barra(res, i, p);
            }
        }

        return res;
    }

    private static void Barra(List<CaraDelModelo> res, int i, Pieza3D p)
    {
        if (EscenaVista3D.TriedroDeBarra(p) is not { } t)
        {
            return;
        }

        var sec = EscenaVista3D.SeccionDeBarra(p);
        var contorno = new List<(double X, double Y)>();

        if (sec.Radio > 0)
        {
            for (var k = 0; k < LadosDelCirculo; k++)
            {
                var a = 2 * Math.PI * (k + 0.5) / LadosDelCirculo;
                contorno.Add((sec.Radio * Math.Cos(a), sec.Radio * Math.Sin(a)));
            }
        }
        else
        {
            for (var k = 0; k + 1 < sec.Contorno.Length; k += 2)
            {
                contorno.Add((sec.Contorno[k], sec.Contorno[k + 1]));
            }
        }

        contorno = SinRepetidos(contorno);

        if (contorno.Count < 3)
        {
            return;
        }

        // En sentido antihorario en el plano U-V (U × V = eje): asi las normales de los lados quedan hacia afuera.
        if (Area(contorno) < 0)
        {
            contorno.Reverse();
        }

        var eje = Unitario(Restar(t.P2, t.P1));
        var mat = ModeloParaVistas.De(p);
        (double X, double Y, double Z) En((double X, double Y, double Z) o, (double X, double Y) c) =>
            (o.X + (c.X * t.U.X) + (c.Y * t.V.X), o.Y + (c.X * t.U.Y) + (c.Y * t.V.Y), o.Z + (c.X * t.U.Z) + (c.Y * t.V.Z));

        var abajo = contorno.Select(c => En(t.P1, c)).ToList();
        var arriba = contorno.Select(c => En(t.P2, c)).ToList();

        for (var k = 0; k < contorno.Count; k++)
        {
            var q = (k + 1) % contorno.Count;
            var (du, dv) = (contorno[q].X - contorno[k].X, contorno[q].Y - contorno[k].Y);
            var ln = Math.Sqrt((du * du) + (dv * dv));

            if (ln < 1e-9)
            {
                continue;
            }

            var (nu, nv) = (dv / ln, -du / ln);
            var n = ((nu * t.U.X) + (nv * t.V.X), (nu * t.U.Y) + (nv * t.V.Y), (nu * t.U.Z) + (nv * t.V.Z));
            res.Add(new CaraDelModelo(i, new[] { abajo[k], abajo[q], arriba[q], arriba[k] }, n, mat, eje, false));
        }

        var inicio = Enumerable.Reverse(abajo).ToList();
        res.Add(new CaraDelModelo(i, inicio, Escalar(eje, -1), mat, eje, false));
        res.Add(new CaraDelModelo(i, arriba, eje, mat, eje, false));
    }

    private static void Panel(List<CaraDelModelo> res, int i, Pieza3D p)
    {
        var vs = SinRepetidos3(p.Vertices3D.ToList());

        if (vs.Count < 3)
        {
            return;
        }

        var n = EscenaVista3D.NormalDe(vs);

        if (n == (0, 0, 0))
        {
            return;
        }

        // Una losa con su normal hacia arriba (el orden de sus vertices se voltea si hace falta).
        if (p.Tipo == TipoPieza3D.Losa && n.Z < 0)
        {
            vs.Reverse();
            n = Escalar(n, -1);
        }

        var e = EscenaVista3D.EspesorDePanel(p) / 2;
        var mat = ModeloParaVistas.De(p);
        var veta = Math.Abs(n.Z) > 0.9 ? (1.0, 0.0, 0.0) : Unitario(Cruz((0, 0, 1), n));
        var sup = vs.Select(v => Sumar(v, Escalar(n, e))).ToList();
        var inf = vs.Select(v => Sumar(v, Escalar(n, -e))).ToList();
        res.Add(new CaraDelModelo(i, sup, n, mat, veta, true));
        res.Add(new CaraDelModelo(i, Enumerable.Reverse(inf).ToList(), Escalar(n, -1), mat, veta, true));

        for (var k = 0; k < vs.Count; k++)
        {
            var q = (k + 1) % vs.Count;
            var lado = Cruz(Restar(vs[q], vs[k]), n);

            if (Norma(lado) < 1e-12)
            {
                continue;
            }

            res.Add(new CaraDelModelo(i, new[] { sup[k], inf[k], inf[q], sup[q] }, Unitario(lado), mat, veta, true));
        }
    }

    // ---------------------------------------------------------------- en triangulos

    /// <summary>
    /// Los triangulos de una cara plana (indices de sus puntos), por orejas: sirve para las caras concavas (el perfil I, una losa en L).
    /// Si un poligono raro no deja orejas, lo que queda va en abanico.
    /// </summary>
    public static List<(int A, int B, int C)> Triangular(CaraDelModelo c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var n = c.Normal;

        // El plano de la cara: dos ejes perpendiculares a su normal.
        var u = Math.Abs(n.Z) < 0.9 ? Unitario(Cruz((0, 0, 1), n)) : Unitario(Cruz((1, 0, 0), n));
        var v = Cruz(n, u);
        var p2 = c.Puntos.Select(q => ((q.X * u.X) + (q.Y * u.Y) + (q.Z * u.Z), (q.X * v.X) + (q.Y * v.Y) + (q.Z * v.Z))).ToList();
        return Triangular(p2);
    }

    /// <summary>Los triangulos de un poligono plano (en cualquier sentido), por orejas.</summary>
    public static List<(int A, int B, int C)> Triangular(IReadOnlyList<(double X, double Y)> p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var res = new List<(int, int, int)>();

        if (p.Count < 3)
        {
            return res;
        }

        if (p.Count == 3)
        {
            res.Add((0, 1, 2));
            return res;
        }

        var sentido = Area(p) >= 0 ? 1.0 : -1.0;
        var quedan = Enumerable.Range(0, p.Count).ToList();
        var vueltas = 0;

        while (quedan.Count > 3 && vueltas < p.Count * p.Count)
        {
            var hallada = false;

            for (var k = 0; k < quedan.Count; k++)
            {
                var (ia, ib, ic) = (quedan[(k + quedan.Count - 1) % quedan.Count], quedan[k], quedan[(k + 1) % quedan.Count]);
                var (a, b, cc) = (p[ia], p[ib], p[ic]);
                var cruz = ((b.X - a.X) * (cc.Y - a.Y)) - ((b.Y - a.Y) * (cc.X - a.X));

                if (cruz * sentido <= 1e-14)
                {
                    continue;
                }

                var adentro = false;

                foreach (var j in quedan)
                {
                    if (j == ia || j == ib || j == ic)
                    {
                        continue;
                    }

                    if (EnTriangulo(p[j], a, b, cc, sentido))
                    {
                        adentro = true;
                        break;
                    }
                }

                if (adentro)
                {
                    continue;
                }

                res.Add((ia, ib, ic));
                quedan.RemoveAt(k);
                hallada = true;
                break;
            }

            vueltas++;

            if (!hallada)
            {
                break;
            }
        }

        for (var k = 1; k + 1 < quedan.Count; k++)
        {
            res.Add((quedan[0], quedan[k], quedan[k + 1]));
        }

        return res;
    }

    private static bool EnTriangulo((double X, double Y) q, (double X, double Y) a, (double X, double Y) b, (double X, double Y) c, double sentido)
    {
        double Lado((double X, double Y) p1, (double X, double Y) p2) => (((p2.X - p1.X) * (q.Y - p1.Y)) - ((p2.Y - p1.Y) * (q.X - p1.X))) * sentido;
        return Lado(a, b) >= -1e-12 && Lado(b, c) >= -1e-12 && Lado(c, a) >= -1e-12;
    }

    // ---------------------------------------------------------------- vectores

    internal static double Area(IReadOnlyList<(double X, double Y)> p)
    {
        var a = 0.0;

        for (var k = 0; k < p.Count; k++)
        {
            var q = (k + 1) % p.Count;
            a += (p[k].X * p[q].Y) - (p[q].X * p[k].Y);
        }

        return a / 2;
    }

    private static List<(double X, double Y)> SinRepetidos(List<(double X, double Y)> p)
    {
        var res = new List<(double X, double Y)>();

        foreach (var q in p)
        {
            if (res.Count == 0 || Math.Abs(res[^1].X - q.X) + Math.Abs(res[^1].Y - q.Y) > 1e-7)
            {
                res.Add(q);
            }
        }

        while (res.Count > 1 && Math.Abs(res[0].X - res[^1].X) + Math.Abs(res[0].Y - res[^1].Y) <= 1e-7)
        {
            res.RemoveAt(res.Count - 1);
        }

        return res;
    }

    private static List<(double X, double Y, double Z)> SinRepetidos3(List<(double X, double Y, double Z)> p)
    {
        var res = new List<(double X, double Y, double Z)>();

        foreach (var q in p)
        {
            if (res.Count == 0 || Norma(Restar(res[^1], q)) > 1e-6)
            {
                res.Add(q);
            }
        }

        while (res.Count > 1 && Norma(Restar(res[0], res[^1])) <= 1e-6)
        {
            res.RemoveAt(res.Count - 1);
        }

        return res;
    }

    internal static double Norma((double X, double Y, double Z) v) => Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));

    internal static (double X, double Y, double Z) Unitario((double X, double Y, double Z) v)
    {
        var n = Norma(v);
        return n < 1e-15 ? (0, 0, 0) : (v.X / n, v.Y / n, v.Z / n);
    }

    internal static (double X, double Y, double Z) Escalar((double X, double Y, double Z) v, double k) => (v.X * k, v.Y * k, v.Z * k);

    internal static (double X, double Y, double Z) Sumar((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    internal static (double X, double Y, double Z) Restar((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    internal static (double X, double Y, double Z) Cruz((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        ((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    internal static double Punto((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
