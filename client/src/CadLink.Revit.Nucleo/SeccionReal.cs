namespace CadLink.Revit.Nucleo;

/// <summary>
/// La SECCION REAL de una trabe en Revit, medida de su solido, y el armado acomodado a ella. Es para
/// las trabes que no son rectangulares en el modelo -la CUMBRERA, con la cara de arriba y la de abajo
/// a dos aguas por las losas inclinadas que se le unen-: el estribo sigue la forma y las varillas se
/// asientan en sus caras, con los diametros y las cuentas de la fila de CadLink.
/// </summary>
public static class SeccionReal
{
    /// <summary>
    /// El contorno de la seccion a media pieza, en cm en el marco de la trabe (X de lado desde su
    /// origen, Y hacia arriba), antihorario. Sale de cortar las aristas del solido con el plano
    /// perpendicular al eje. Null si no se puede.
    /// </summary>
    /// <param name="aristas">Las aristas del solido, en m, en coordenadas del modelo.</param>
    public static List<(double X, double Y)>? Contorno(IEnumerable<(V3 A, V3 B)> aristas, MarcoPieza m)
    {
        var eje = m.Eje.Unitario();
        var ex = m.Ex.Unitario();
        var ey = m.Ey.Unitario();
        var sMedio = m.LargoM / 2;
        var pts = new List<(double X, double Y)>();

        foreach (var (a, b) in aristas)
        {
            var sa = (a - m.Origen).Punto(eje) - sMedio;
            var sb = (b - m.Origen).Punto(eje) - sMedio;

            if (sa * sb >= 0 || Math.Abs(sa - sb) < 1e-9)
            {
                continue;
            }

            var p = a + ((b - a) * (sa / (sa - sb)));
            var x = (p - m.Origen).Punto(ex) * 100;
            var y = (p - m.Origen).Punto(ey) * 100;

            if (!pts.Any(q => Math.Abs(q.X - x) < 0.3 && Math.Abs(q.Y - y) < 0.3))
            {
                pts.Add((x, y));
            }
        }

        if (pts.Count < 3)
        {
            return null;
        }

        // En orden alrededor del centro: la seccion de una trabe se ve entera desde su centro.
        var cx = pts.Average(p => p.X);
        var cy = pts.Average(p => p.Y);
        var orden = pts.OrderBy(p => Math.Atan2(p.Y - cy, p.X - cx)).ToList();

        return SinAlineados(orden);
    }

    /// <summary>Si el contorno es un rectangulo: entonces se arma como siempre.</summary>
    public static bool EsRectangulo(IReadOnlyList<(double X, double Y)> c)
    {
        if (c.Count != 4)
        {
            return false;
        }

        for (var i = 0; i < 4; i++)
        {
            var a = c[(i + 3) % 4];
            var b = c[i];
            var d = c[(i + 1) % 4];
            var u = (X: a.X - b.X, Y: a.Y - b.Y);
            var w = (X: d.X - b.X, Y: d.Y - b.Y);
            var cos = ((u.X * w.X) + (u.Y * w.Y)) / (Math.Sqrt((u.X * u.X) + (u.Y * u.Y)) * Math.Sqrt((w.X * w.X) + (w.Y * w.Y)));

            if (Math.Abs(cos) > 0.02)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// El armado acomodado al contorno: el estribo lo sigue, las varillas de arriba van en cada vertice
    /// de la cara de arriba (las esquinas y el PICO, con el diametro de esquina) y las de mas repartidas
    /// en ella; igual abajo; las laterales en los costados; los bastones pegados a su lecho. Null -y se
    /// arma como siempre- si el contorno es un rectangulo o no se le distingue arriba y abajo.
    /// </summary>
    public static (ArmadoJson Armado, ArmadoBarraJson Barra)? Acomodar(
        ArmadoJson a, ArmadoBarraJson ab, IReadOnlyList<(double X, double Y)> contorno)
    {
        if (!a.EsHorizontal || contorno.Count < 3 || EsRectangulo(contorno) || a.Varillas.Count == 0)
        {
            return null;
        }

        var sup = a.Varillas.Where(v => v.Lecho == "Superior").OrderBy(v => v.XCm).ToList();
        var inf = a.Varillas.Where(v => v.Lecho == "Inferior").OrderBy(v => v.XCm).ToList();
        var lat = a.Varillas.Where(v => v.Lecho == "Lateral").ToList();

        if (sup.Count == 0 || inf.Count == 0)
        {
            return null;
        }

        var de = a.DiamEstriboCm;
        var rec = a.RecubrimientoCm;
        var dSup = sup[0].DiamCm;
        var dInf = inf[0].DiamCm;

        var estribo = Correr(contorno, rec + (de / 2));
        var ejeSup = Correr(contorno, rec + de + (dSup / 2));
        var ejeInf = Correr(contorno, rec + de + (dInf / 2));

        if (estribo is null || ejeSup is null || ejeInf is null)
        {
            return null;
        }

        var arriba = Cadena(ejeSup, true);
        var abajo = Cadena(ejeInf, false);

        if (arriba is null || abajo is null)
        {
            return null;
        }

        var c = Copia(a);
        c.Varillas = new List<VarillaJson>();
        c.Extras = new List<EstriboExtraJson>();

        Repartir(c, arriba, sup, "Superior");
        Repartir(c, abajo, inf, "Inferior");

        // Las laterales: las de cada lado, repartidas en su costado entre la esquina de arriba y la de abajo.
        var medio = contorno.Average(p => p.X);
        var dLat = lat.Count > 0 ? lat[0].DiamCm : 0;

        if (lat.Count > 0 && Correr(contorno, rec + de + (dLat / 2)) is { } ejeLat
            && Cadena(ejeLat, true) is { } aL && Cadena(ejeLat, false) is { } bL)
        {
            var izq = lat.Where(v => v.XCm < a.BaseCm / 2).ToList();
            var der = lat.Where(v => v.XCm >= a.BaseCm / 2).ToList();

            void Costado(List<VarillaJson> vs, (double X, double Y) de0, (double X, double Y) a0)
            {
                for (var j = 0; j < vs.Count; j++)
                {
                    var t = (j + 1.0) / (vs.Count + 1);
                    c.Varillas.Add(new VarillaJson
                    {
                        Clave = vs[j].Clave, DiamCm = vs[j].DiamCm, Lecho = "Lateral",
                        XCm = de0.X + ((a0.X - de0.X) * t), YCm = de0.Y + ((a0.Y - de0.Y) * t)
                    });
                }
            }

            Costado(izq, aL[0], bL[0]);
            Costado(der, aL[^1], bL[^1]);
        }

        // El estribo, cerrado, arrancando en la esquina de arriba a la derecha como el rectangular.
        var arribaE = Cadena(estribo, true);
        var k0 = arribaE is null ? 0 : estribo.FindIndex(p => Math.Abs(p.X - arribaE[^1].X) < 1e-6 && Math.Abs(p.Y - arribaE[^1].Y) < 1e-6);
        var rot = estribo.Skip(Math.Max(0, k0)).Concat(estribo.Take(Math.Max(0, k0))).ToList();
        c.EstriboXsCm = rot.Select(p => p.X).ToList();
        c.EstriboYsCm = rot.Select(p => p.Y).ToList();

        // Los bastones, pegados a su lecho donde caen: uno por cada varilla del baston.
        var b2 = new ArmadoBarraJson { Id = ab.Id, Por = ab.Por, LargoM = ab.LargoM, EstribosM = ab.EstribosM };

        foreach (var t in ab.Bastones)
        {
            var superior = t.Lecho == "Superior";
            var cad = superior ? arriba : abajo;
            var dc = superior ? dSup : dInf;

            foreach (var x in t.XsCm)
            {
                var (y, ny) = EnCadena(cad, x);
                var baja = ((dc + t.DiamCm) / 2) / Math.Max(0.3, Math.Abs(ny));

                b2.Bastones.Add(new TramoBastonJson
                {
                    Clave = t.Clave, DiamCm = t.DiamCm, Lecho = t.Lecho, XsCm = new List<double> { x },
                    YCm = superior ? y - baja : y + baja, IniM = t.IniM, FinM = t.FinM,
                    GanchoIni = t.GanchoIni, GanchoFin = t.GanchoFin
                });
            }
        }

        return (c, b2);
    }

    /// <summary>
    /// Pone las varillas de un lecho en su cadena: una en cada vertice (esquinas y pico, con la clave
    /// de esquina) y, si la fila trae mas, las demas repartidas a lo largo con la clave intermedia.
    /// </summary>
    private static void Repartir(ArmadoJson c, List<(double X, double Y)> cadena, List<VarillaJson> fila, string lecho)
    {
        var esquina = fila[0];
        var intermedia = fila.Count > 2 ? fila[1] : esquina;

        foreach (var p in cadena)
        {
            c.Varillas.Add(new VarillaJson { Clave = esquina.Clave, DiamCm = esquina.DiamCm, XCm = p.X, YCm = p.Y, Lecho = lecho });
        }

        var faltan = fila.Count - cadena.Count;

        if (faltan <= 0)
        {
            return;
        }

        // Por largo: cada tramo de la cadena se lleva las que le tocan por su longitud.
        var tramos = new List<double>();

        for (var i = 1; i < cadena.Count; i++)
        {
            tramos.Add(Dist(cadena[i - 1], cadena[i]));
        }

        var total = tramos.Sum();
        var cuantas = tramos.Select(l => (int)Math.Floor(faltan * l / total)).ToList();

        for (var r = faltan - cuantas.Sum(); r > 0; r--)
        {
            var i = Enumerable.Range(0, tramos.Count)
                .OrderByDescending(k => (faltan * tramos[k] / total) - cuantas[k]).First();
            cuantas[i]++;
        }

        for (var i = 0; i < tramos.Count; i++)
        {
            var (p, q) = (cadena[i], cadena[i + 1]);

            for (var j = 1; j <= cuantas[i]; j++)
            {
                var t = j / (cuantas[i] + 1.0);
                c.Varillas.Add(new VarillaJson
                {
                    Clave = intermedia.Clave, DiamCm = intermedia.DiamCm, Lecho = lecho,
                    XCm = p.X + ((q.X - p.X) * t), YCm = p.Y + ((q.Y - p.Y) * t)
                });
            }
        }
    }

    /// <summary>
    /// Los vertices de la cara de ARRIBA (o de abajo), de izquierda a derecha: los tramos del contorno
    /// cuya normal hacia fuera apunta arriba (o abajo). Null si no hay.
    /// </summary>
    private static List<(double X, double Y)>? Cadena(List<(double X, double Y)> p, bool arriba)
    {
        var n = p.Count;
        var es = new bool[n];

        for (var i = 0; i < n; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % n]);
            var l = Dist(a, b);
            var ny = l < 1e-9 ? 0 : -(b.X - a.X) / l;   // normal hacia fuera de un antihorario: (dy, -dx)
            es[i] = arriba ? ny > 0.5 : ny < -0.5;
        }

        if (!es.Any(x => x))
        {
            return null;
        }

        // El primer tramo de la racha: el que tiene antes uno que no es.
        var ini = Enumerable.Range(0, n).FirstOrDefault(i => es[i] && !es[(i - 1 + n) % n], -1);

        if (ini < 0)
        {
            return null;
        }

        var res = new List<(double X, double Y)> { p[ini] };

        for (var k = 0; k < n && es[(ini + k) % n]; k++)
        {
            res.Add(p[(ini + k + 1) % n]);
        }

        return res.OrderBy(q => q.X).ToList();
    }

    /// <summary>La Y de la cadena en esa X, y la Y de la normal de su tramo.</summary>
    private static (double Y, double Ny) EnCadena(List<(double X, double Y)> c, double x)
    {
        for (var i = 1; i < c.Count; i++)
        {
            var (a, b) = (c[i - 1], c[i]);

            if (x <= b.X || i == c.Count - 1)
            {
                var t = Math.Abs(b.X - a.X) < 1e-9 ? 0 : Math.Clamp((x - a.X) / (b.X - a.X), 0, 1);
                var l = Dist(a, b);
                return (a.Y + ((b.Y - a.Y) * t), l < 1e-9 ? 1 : (b.X - a.X) / l);
            }
        }

        return (c[0].Y, 1);
    }

    /// <summary>El contorno corrido <paramref name="d"/> cm hacia dentro (antihorario). Null si no cabe.</summary>
    public static List<(double X, double Y)>? Correr(IReadOnlyList<(double X, double Y)> p, double d)
    {
        var n = p.Count;
        var lineas = new List<(double Px, double Py, double Dx, double Dy)>();

        for (var i = 0; i < n; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % n]);
            var l = Dist(a, b);

            if (l < 1e-9)
            {
                return null;
            }

            var (dx, dy) = ((b.X - a.X) / l, (b.Y - a.Y) / l);
            lineas.Add((a.X - (dy * d), a.Y + (dx * d), dx, dy));
        }

        var res = new List<(double X, double Y)>();

        for (var i = 0; i < n; i++)
        {
            var a = lineas[(i - 1 + n) % n];
            var b = lineas[i];
            var den = (a.Dx * b.Dy) - (a.Dy * b.Dx);

            if (Math.Abs(den) < 1e-12)
            {
                return null;
            }

            var t = (((b.Px - a.Px) * b.Dy) - ((b.Py - a.Py) * b.Dx)) / den;
            res.Add((a.Px + (a.Dx * t), a.Py + (a.Dy * t)));
        }

        for (var i = 0; i < n; i++)
        {
            var (a, b) = (res[i], res[(i + 1) % n]);

            if (((b.X - a.X) * lineas[i].Dx) + ((b.Y - a.Y) * lineas[i].Dy) <= 1e-9)
            {
                return null;
            }
        }

        return res;
    }

    /// <summary>Quita los vertices que estan en linea con sus vecinos.</summary>
    private static List<(double X, double Y)> SinAlineados(List<(double X, double Y)> p)
    {
        var res = new List<(double X, double Y)>(p);
        var quitado = true;

        while (quitado && res.Count > 3)
        {
            quitado = false;

            for (var i = 0; i < res.Count; i++)
            {
                var a = res[(i - 1 + res.Count) % res.Count];
                var b = res[i];
                var c = res[(i + 1) % res.Count];
                var cruz = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

                if (Math.Abs(cruz) / Math.Max(1e-9, Dist(a, c)) < 0.2)
                {
                    res.RemoveAt(i);
                    quitado = true;
                    break;
                }
            }
        }

        return res;
    }

    private static double Dist((double X, double Y) a, (double X, double Y) b) =>
        Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));

    private static ArmadoJson Copia(ArmadoJson a) =>
        System.Text.Json.JsonSerializer.Deserialize<ArmadoJson>(System.Text.Json.JsonSerializer.Serialize(a)) ?? a;
}
