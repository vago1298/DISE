namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  GEOMETRÍA EN PLANTA DE LAS CIMENTACIONES
//
//  Lo que necesitan las presiones de contacto, el punzonamiento y las secciones de flexión y
//  cortante de una zapata: polígonos convexos en planta, su área y sus momentos de área, recortes
//  contra un semiplano o contra otro polígono convexo, y el desfase de un polígono hacia afuera.
//
//  POR QUÉ EXACTO Y NO CON CELDAS. El programa original integraba la presión del suelo sobre una
//  malla de celdas (40 × 40) y sumaba las que caían dentro de cada región. Aquí todas las regiones
//  que se integran son polígonos convexos —la zapata, la zona en contacto (la zapata recortada por
//  la línea donde la presión se anula), el área efectiva, el volado más allá de una sección
//  crítica, el interior del perímetro de punzonamiento— y la presión es lineal en cada una. La
//  integral de una función lineal sobre un polígono es exacta con las fórmulas del contorno, así
//  que los momentos y cortantes salen sin error de discretización y se pueden comprobar a mano.
//
//  Es geometría pura: no hay aquí ninguna constante de norma. El desfase con aristas vivas y el
//  recorte de Sutherland–Hodgman son los de _desfasar y _recortar del programa original.
//
//  Adaptado de motor/cimentacion/verificacion.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Un punto en planta, en cm. X e Y son los ejes de la zapata.</summary>
public readonly record struct PuntoEnPlanta(double X, double Y);

/// <summary>
/// El área de un polígono y sus momentos respecto al origen: A, ∫x dA, ∫y dA, ∫x² dA, ∫y² dA y
/// ∫xy dA (cm², cm³, cm⁴).
/// </summary>
internal readonly record struct MomentosDeArea(double A, double Sx, double Sy, double Ixx, double Iyy, double Ixy)
{
    public static MomentosDeArea Cero { get; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>Operaciones con polígonos convexos en planta (vértices en sentido antihorario).</summary>
internal static class PoligonosConvexos
{
    internal const double Tolerancia = 1e-9;

    /// <summary>Un rectángulo alineado con los ejes, en sentido antihorario.</summary>
    internal static List<PuntoEnPlanta> Rectangulo(double x0, double y0, double x1, double y1) => new()
    {
        new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)
    };

    /// <summary>Un rectángulo de lados <paramref name="ancho"/> (eje local 1) y <paramref name="alto"/> girado <paramref name="angulo"/> radianes.</summary>
    internal static List<PuntoEnPlanta> RectanguloGirado(double cx, double cy, double ancho, double alto, double angulo)
    {
        var c = Math.Cos(angulo);
        var s = Math.Sin(angulo);
        var esquinas = new[] { (-ancho / 2, -alto / 2), (ancho / 2, -alto / 2), (ancho / 2, alto / 2), (-ancho / 2, alto / 2) };
        return esquinas.Select(p => new PuntoEnPlanta(cx + (c * p.Item1) - (s * p.Item2), cy + (s * p.Item1) + (c * p.Item2))).ToList();
    }

    /// <summary>
    /// El área y los momentos de área del polígono respecto al origen, con las fórmulas del
    /// contorno (teorema de Green). Para un polígono en sentido horario se devuelven con el signo
    /// cambiado: aquí todos se construyen antihorarios.
    /// </summary>
    internal static MomentosDeArea Momentos(IReadOnlyList<PuntoEnPlanta> p)
    {
        if (p.Count < 3)
        {
            return MomentosDeArea.Cero;
        }

        double a = 0, sx = 0, sy = 0, ixx = 0, iyy = 0, ixy = 0;

        for (var i = 0; i < p.Count; i++)
        {
            var (x1, y1) = (p[i].X, p[i].Y);
            var (x2, y2) = (p[(i + 1) % p.Count].X, p[(i + 1) % p.Count].Y);
            var cruz = (x1 * y2) - (x2 * y1);
            a += cruz;
            sx += (x1 + x2) * cruz;
            sy += (y1 + y2) * cruz;
            ixx += ((x1 * x1) + (x1 * x2) + (x2 * x2)) * cruz;
            iyy += ((y1 * y1) + (y1 * y2) + (y2 * y2)) * cruz;
            ixy += ((x1 * y2) + (2 * x1 * y1) + (2 * x2 * y2) + (x2 * y1)) * cruz;
        }

        return new MomentosDeArea(a / 2, sx / 6, sy / 6, ixx / 12, iyy / 12, ixy / 24);
    }

    /// <summary>El área del polígono, cm².</summary>
    internal static double Area(IReadOnlyList<PuntoEnPlanta> p) => Momentos(p).A;

    /// <summary>
    /// El polígono recortado al semiplano donde a + b·x + c·y ≥ 0 (Sutherland–Hodgman con un solo
    /// borde). Vacío si el polígono queda todo del otro lado.
    /// </summary>
    internal static List<PuntoEnPlanta> RecortarConSemiplano(IReadOnlyList<PuntoEnPlanta> p, double a, double b, double c)
    {
        var salida = new List<PuntoEnPlanta>(p.Count + 2);

        if (p.Count == 0)
        {
            return salida;
        }

        double F(PuntoEnPlanta q) => a + (b * q.X) + (c * q.Y);

        for (var i = 0; i < p.Count; i++)
        {
            var actual = p[i];
            var previo = p[(i + p.Count - 1) % p.Count];
            var fa = F(actual);
            var fp = F(previo);
            var dentroA = fa >= -Tolerancia;
            var dentroP = fp >= -Tolerancia;

            if (dentroA != dentroP)
            {
                var t = fp / (fp - fa);
                salida.Add(new PuntoEnPlanta(previo.X + ((actual.X - previo.X) * t), previo.Y + ((actual.Y - previo.Y) * t)));
            }

            if (dentroA)
            {
                salida.Add(actual);
            }
        }

        return Limpiar(salida);
    }

    /// <summary>
    /// La intersección de un polígono con otro convexo (en sentido antihorario): el sujeto se
    /// recorta con el semiplano interior de cada lado del convexo.
    /// </summary>
    internal static List<PuntoEnPlanta> Recortar(IReadOnlyList<PuntoEnPlanta> sujeto, IReadOnlyList<PuntoEnPlanta> convexo)
    {
        var salida = sujeto.ToList();

        for (var i = 0; i < convexo.Count && salida.Count > 0; i++)
        {
            var p = convexo[i];
            var q = convexo[(i + 1) % convexo.Count];

            // Interior a la izquierda del lado p→q: (q − p) × (x − p) ≥ 0, que es lineal en x, y.
            var dx = q.X - p.X;
            var dy = q.Y - p.Y;
            salida = RecortarConSemiplano(salida, (dy * p.X) - (dx * p.Y), -dy, dx);
        }

        return salida;
    }

    /// <summary>
    /// El polígono convexo (antihorario) desplazado <paramref name="distancia"/> hacia afuera, con
    /// las esquinas en arista viva: cada lado se mueve paralelo a sí mismo y los nuevos vértices
    /// son las intersecciones de los lados vecinos.
    /// </summary>
    internal static List<PuntoEnPlanta> Desfasar(IReadOnlyList<PuntoEnPlanta> p, double distancia)
    {
        var n = p.Count;
        var lineas = new List<(double Px, double Py, double Dx, double Dy)>(n);

        for (var i = 0; i < n; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % n];
            var largo = Math.Max(Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y))), 1e-12);
            var nx = (b.Y - a.Y) / largo;   // normal exterior de un polígono antihorario
            var ny = -(b.X - a.X) / largo;
            lineas.Add((a.X + (nx * distancia), a.Y + (ny * distancia), b.X - a.X, b.Y - a.Y));
        }

        var salida = new List<PuntoEnPlanta>(n);

        for (var i = 0; i < n; i++)
        {
            var l1 = lineas[(i + n - 1) % n];
            var l2 = lineas[i];
            var den = (l1.Dx * l2.Dy) - (l1.Dy * l2.Dx);

            if (Math.Abs(den) < 1e-12)
            {
                salida.Add(new PuntoEnPlanta(l2.Px, l2.Py));
                continue;
            }

            var t = (((l2.Px - l1.Px) * l2.Dy) - ((l2.Py - l1.Py) * l2.Dx)) / den;
            salida.Add(new PuntoEnPlanta(l1.Px + (t * l1.Dx), l1.Py + (t * l1.Dy)));
        }

        return salida;
    }

    /// <summary>¿El punto está dentro (o en el borde) del polígono convexo antihorario?</summary>
    internal static bool Contiene(IReadOnlyList<PuntoEnPlanta> convexo, PuntoEnPlanta x, double tol = 1e-6)
    {
        for (var i = 0; i < convexo.Count; i++)
        {
            var p = convexo[i];
            var q = convexo[(i + 1) % convexo.Count];

            if (((q.X - p.X) * (x.Y - p.Y)) - ((q.Y - p.Y) * (x.X - p.X)) < -tol)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>¿El segmento a–b está sobre el contorno del polígono convexo (sobre alguno de sus lados)?</summary>
    internal static bool SobreElContorno(IReadOnlyList<PuntoEnPlanta> convexo, PuntoEnPlanta a, PuntoEnPlanta b, double tol = 1e-6)
    {
        for (var i = 0; i < convexo.Count; i++)
        {
            var p = convexo[i];
            var q = convexo[(i + 1) % convexo.Count];
            var lx = q.X - p.X;
            var ly = q.Y - p.Y;
            var largo = Math.Sqrt((lx * lx) + (ly * ly));

            if (largo < 1e-12)
            {
                continue;
            }

            double Distancia(PuntoEnPlanta x) => Math.Abs((lx * (x.Y - p.Y)) - (ly * (x.X - p.X))) / largo;

            if (Distancia(a) <= tol && Distancia(b) <= tol)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Quita los vértices repetidos que deja un recorte (dos cortes en el mismo punto).</summary>
    private static List<PuntoEnPlanta> Limpiar(List<PuntoEnPlanta> p)
    {
        if (p.Count == 0)
        {
            return p;
        }

        var salida = new List<PuntoEnPlanta>(p.Count);

        foreach (var x in p)
        {
            if (salida.Count == 0 || Math.Abs(salida[^1].X - x.X) > 1e-9 || Math.Abs(salida[^1].Y - x.Y) > 1e-9)
            {
                salida.Add(x);
            }
        }

        if (salida.Count > 1 && Math.Abs(salida[0].X - salida[^1].X) <= 1e-9 && Math.Abs(salida[0].Y - salida[^1].Y) <= 1e-9)
        {
            salida.RemoveAt(salida.Count - 1);
        }

        return salida.Count < 3 ? new List<PuntoEnPlanta>() : salida;
    }
}
