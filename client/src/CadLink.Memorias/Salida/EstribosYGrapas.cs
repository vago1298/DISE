namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA GEOMETRIA DE LOS ESTRIBOS Y LAS GRAPAS EN LA SECCION (PARA LOS DIBUJOS DEL REFUERZO)
//
//  Cada pieza es una polilinea por el eje de la barra transversal: ramas tangentes por fuera a las
//  barras que abraza, dobleces con el diametro interior minimo y ganchos de 135° con su tramo recto,
//  como se arman en obra. Asi se dibujan los estribos de los castillos (detalle del anclaje del
//  refuerzo horizontal) y los de los elementos de borde de los muros de concreto armado, con la
//  misma figura que la seccion de STRUCTURAL DESIGN.
//
//  LO DE LAS NTC (no lo del original, que usaba la E.060):
//    - el tramo recto despues del doblez de 135° es el mayor de 6 de y 80 mm (NTC-Concreto, tabla
//      14.3.2) en los muros de concreto armado, y el mayor de 6 de y 35 mm en castillos y dalas
//      (NTC-Mamposteria 4.2.5.4); quien llama lo da;
//    - el diametro interior del doblez es de 4 de (tabla 14.3.2, barras del no. 3 al 5; con las del
//      6 al 8, 6 de): el centro de la barra transversal queda a 2 de + de/2 del centro del doblez.
//
//  En cm, con y hacia arriba (las coordenadas de la seccion); quien dibuja las pasa a pixeles.
//
//  Adaptado de desktop_app/src/lib/piezasTransversales.ts de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>Un punto de la seccion, cm (y hacia arriba).</summary>
internal readonly record struct P2(double X, double Y);

/// <summary>Una pieza transversal ya doblada: su recorrido por el eje de la barra, cm.</summary>
/// <param name="Grapa">Una grapa (dos barras); si no, un estribo cerrado.</param>
/// <param name="Diametro">El diametro de la barra transversal, cm.</param>
/// <param name="Puntos">El recorrido, con los ganchos.</param>
internal sealed record PiezaTransversal(bool Grapa, double Diametro, IReadOnlyList<P2> Puntos);

internal static class EstribosYGrapas
{
    // Un vertice con el «bulge» del tramo que sale de el (como en AutoCAD: tan(angulo/4), > 0 antihorario).
    private readonly record struct Vertice(double X, double Y, double Bulge);

    // Una barra que abraza la pieza: su centro y el radio al eje de la barra transversal.
    private readonly record struct Pin(P2 C, double R);

    private static double Rad(double g) => g * Math.PI / 180;

    private static P2 U(double g) => new(Math.Cos(Rad(g)), Math.Sin(Rad(g)));

    // El sentido de avance horario sobre una circunferencia en ese angulo.
    private static P2 Tangente(double g) => new(Math.Sin(Rad(g)), -Math.Cos(Rad(g)));

    private static P2 Suma(P2 a, P2 b, double k = 1) => new(a.X + (k * b.X), a.Y + (k * b.Y));

    private static double Mod360(double v) => ((v % 360) + 360) % 360;

    private static double BulgeHorario(double desde, double hasta) => -Math.Tan(Rad(Mod360(desde - hasta)) / 4);

    /// <summary>
    /// El tramo recto despues del doblez de 135° de un estribo de un muro de concreto armado: el mayor
    /// de 6 de y 80 mm (NTC-Concreto, tabla 14.3.2), cm.
    /// </summary>
    public static double GanchoDeConcreto(double de) => Math.Max(6 * de, 8.0);

    /// <summary>El de un estribo de castillo o dala: el mayor de 6 de y 35 mm (NTC-Mamposteria 4.2.5.4), cm.</summary>
    public static double GanchoDeCastillo(double de) => Math.Max(6 * de, 3.5);

    /// <summary>
    /// Un estribo cerrado sobre cuatro esquinas: el centro de la barra de cada una y su diametro (null si
    /// no hay barra: el doblez va con su radio minimo). Los ganchos de 135° van en la esquina
    /// <paramref name="giro"/> (0 a 3) del recorrido horario.
    /// </summary>
    public static PiezaTransversal Estribo(IReadOnlyList<(P2 C, double? Db)> esquinas, double de, double gancho, int giro = 0)
    {
        var orden = Horario(esquinas.Select(e => e.C).ToList());
        var pines = orden.Select(c =>
        {
            var e = esquinas.First(q => q.C == c);
            return new Pin(c, e.Db is double db ? (db / 2) + (de / 2) : 2 * de);
        }).ToList();
        var g = ((giro % 4) + 4) % 4;
        pines = pines.Skip(g).Concat(pines.Take(g)).ToList();
        pines = Mandril(pines, de);
        return new PiezaTransversal(false, de, Discretizar(Cerrado(pines, gancho), cerrada: false));
    }

    /// <summary>Una grapa entre dos barras (centro y diametro de cada una), con ganchos de 135° en sus dos extremos.</summary>
    public static PiezaTransversal Grapa(P2 a, double dba, P2 b, double dbb, double de, double gancho) =>
        new(true, de, Discretizar(DeGrapa(a, (dba / 2) + (de / 2), b, (dbb / 2) + (de / 2), gancho), cerrada: false));

    // ---------------------------------------------------------------- la geometria (la del original)

    // Los puntos del tramo p1→p2 con bulge b, sin p2.
    private static List<P2> Arco(P2 p1, P2 p2, double b, double paso)
    {
        if (Math.Abs(b) < 1e-12)
        {
            return new List<P2> { p1 };
        }

        var th = 4 * Math.Atan(b);
        var c = Math.Sqrt(((p2.X - p1.X) * (p2.X - p1.X)) + ((p2.Y - p1.Y) * (p2.Y - p1.Y)));

        if (c < 1e-12)
        {
            return new List<P2> { p1 };
        }

        var r = c / (2 * Math.Sin(Math.Abs(th) / 2));
        var d = new P2((p2.X - p1.X) / c, (p2.Y - p1.Y) / c);
        var izq = new P2(-d.Y, d.X);
        var lado = b > 0 ? 1 : -1;
        var k0 = lado * r * Math.Cos(Math.Abs(th) / 2);
        var centro = new P2(((p1.X + p2.X) / 2) + (izq.X * k0), ((p1.Y + p2.Y) / 2) + (izq.Y * k0));
        var a1 = Math.Atan2(p1.Y - centro.Y, p1.X - centro.X);
        var k = Math.Max((int)Math.Floor(Math.Abs(th * 180 / Math.PI) / paso), 2);
        var res = new List<P2>(k);

        for (var i = 0; i < k; i++)
        {
            res.Add(new P2(centro.X + (r * Math.Cos(a1 + (th * i / k))), centro.Y + (r * Math.Sin(a1 + (th * i / k)))));
        }

        return res;
    }

    private static List<P2> Discretizar(List<Vertice> v, bool cerrada, double paso = 8)
    {
        var pts = new List<P2>();
        var n = v.Count;

        for (var i = 0; i < (cerrada ? n : n - 1); i++)
        {
            var a = v[i];
            var b = v[(i + 1) % n];
            pts.AddRange(Arco(new P2(a.X, a.Y), new P2(b.X, b.Y), a.Bulge, paso));
        }

        pts.Add(cerrada ? new P2(v[0].X, v[0].Y) : new P2(v[n - 1].X, v[n - 1].Y));
        return pts;
    }

    // El angulo de la normal exterior (a la izquierda del avance horario) de la tangente comun a dos circulos.
    private static double NormalExterior(P2 c1, double r1, P2 c2, double r2)
    {
        var l = Math.Max(1e-9, Math.Sqrt(((c2.X - c1.X) * (c2.X - c1.X)) + ((c2.Y - c1.Y) * (c2.Y - c1.Y))));
        var d = new P2((c2.X - c1.X) / l, (c2.Y - c1.Y) / l);
        var izq = new P2(-d.Y, d.X);
        var s = Math.Clamp((r1 - r2) / l, -1, 1);
        var q = Math.Sqrt(1 - (s * s));
        return Math.Atan2((izq.Y * q) + (d.Y * s), (izq.X * q) + (d.X * s)) * 180 / Math.PI;
    }

    // Estribo cerrado: recorrido horario desde el pin 0, con los ganchos de 135° en el pin 0.
    private static List<Vertice> Cerrado(List<Pin> pines, double ext)
    {
        var n = pines.Count;
        var th = new double[n];

        for (var k = 0; k < n; k++)
        {
            th[k] = NormalExterior(pines[k].C, pines[k].R, pines[(k + 1) % n].C, pines[(k + 1) % n].R);
        }

        var (c0, r0) = (pines[0].C, pines[0].R);
        var v = new List<Vertice>();
        var aIni = th[0] + 135;
        var s = Suma(c0, U(aIni), r0);
        var s0 = Suma(s, Tangente(aIni), -ext);
        v.Add(new Vertice(s0.X, s0.Y, 0));
        v.Add(new Vertice(s.X, s.Y, BulgeHorario(aIni, th[0])));
        var t0 = Suma(c0, U(th[0]), r0);
        v.Add(new Vertice(t0.X, t0.Y, 0));

        for (var k = 1; k < n; k++)
        {
            var (c, r) = (pines[k].C, pines[k].R);
            var a = Suma(c, U(th[k - 1]), r);
            v.Add(new Vertice(a.X, a.Y, BulgeHorario(th[k - 1], th[k])));
            var b = Suma(c, U(th[k]), r);
            v.Add(new Vertice(b.X, b.Y, 0));
        }

        var aFin = th[n - 1] - 135;
        var f0 = Suma(c0, U(th[n - 1]), r0);
        v.Add(new Vertice(f0.X, f0.Y, BulgeHorario(th[n - 1], aFin)));
        var e = Suma(c0, U(aFin), r0);
        v.Add(new Vertice(e.X, e.Y, 0));
        var e1 = Suma(e, Tangente(aFin), ext);
        v.Add(new Vertice(e1.X, e1.Y, 0));
        return v;
    }

    // Grapa con ganchos de 135° en los dos extremos.
    private static List<Vertice> DeGrapa(P2 a, double ra, P2 b, double rb, double ext)
    {
        var tn = NormalExterior(a, ra, b, rb);
        var aIni = tn + 135;
        var s = Suma(a, U(aIni), ra);
        var e = Suma(b, U(tn - 135), rb);
        var p0 = Suma(s, Tangente(aIni), -ext);
        var p2 = Suma(a, U(tn), ra);
        var p3 = Suma(b, U(tn), rb);
        var p5 = Suma(e, Tangente(tn - 135), ext);
        return new List<Vertice>
        {
            new(p0.X, p0.Y, 0), new(s.X, s.Y, BulgeHorario(aIni, tn)), new(p2.X, p2.Y, 0),
            new(p3.X, p3.Y, BulgeHorario(tn, tn - 135)), new(e.X, e.Y, 0), new(p5.X, p5.Y, 0),
        };
    }

    // El radio minimo del doblez sin mover las ramas: el centro se corre hacia adentro por la bisectriz.
    private static List<Pin> Mandril(List<Pin> pines, double de, double mandril = 4)
    {
        var rMin = (mandril * de / 2) + (de / 2);
        var n = pines.Count;
        var res = new List<Pin>(n);

        for (var k = 0; k < n; k++)
        {
            var (c, r) = (pines[k].C, pines[k].R);

            if (r >= rMin)
            {
                res.Add(pines[k]);
                continue;
            }

            var pa = pines[((k - 1) + n) % n].C;
            var pb = pines[(k + 1) % n].C;
            var la = Math.Max(1e-9, Math.Sqrt(((pa.X - c.X) * (pa.X - c.X)) + ((pa.Y - c.Y) * (pa.Y - c.Y))));
            var lb = Math.Max(1e-9, Math.Sqrt(((pb.X - c.X) * (pb.X - c.X)) + ((pb.Y - c.Y) * (pb.Y - c.Y))));
            var a = new P2((pa.X - c.X) / la, (pa.Y - c.Y) / la);
            var b = new P2((pb.X - c.X) / lb, (pb.Y - c.Y) / lb);
            var bis = new P2(a.X + b.X, a.Y + b.Y);
            var nb = Math.Sqrt((bis.X * bis.X) + (bis.Y * bis.Y));

            if (nb < 1e-9)
            {
                res.Add(new Pin(c, rMin));
                continue;
            }

            var medio = Math.Acos(Math.Clamp((a.X * b.X) + (a.Y * b.Y), -1, 1)) / 2;
            res.Add(new Pin(Suma(c, new P2(bis.X / nb, bis.Y / nb), (rMin - r) / Math.Max(1e-9, Math.Sin(medio))), rMin));
        }

        return res;
    }

    // En orden horario (area con signo negativa con y hacia arriba).
    private static List<P2> Horario(List<P2> p)
    {
        var area = 0.0;

        for (var i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            area += (a.X * b.Y) - (b.X * a.Y);
        }

        if (area < 0)
        {
            return p;
        }

        var r = new List<P2>(p);
        r.Reverse();
        return r;
    }
}
