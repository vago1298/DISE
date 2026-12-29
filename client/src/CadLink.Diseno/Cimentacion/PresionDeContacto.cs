namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  PRESIÓN DE CONTACTO BAJO UNA ZAPATA RÍGIDA
//
//  Dos maneras de repartir la carga vertical P, con su excentricidad (ex, ey), sobre una zapata
//  rectangular de Lx × Ly:
//
//    1. ÁREA EFECTIVA (NTC-Cimentaciones 3.4.2.3.7 y 3.4.2.3.8; NTC-Concreto 9.3.2.4). Los anchos
//       se reducen dos veces la excentricidad, B' = B − 2e y L' = L − 2e, y la carga se reparte
//       uniforme en el rectángulo B'·L', concéntrico con la resultante: q = P/(B'·L'). Es la que
//       la NTC-Cimentaciones usa para la capacidad de carga y la que la NTC-Concreto pide
//       («se adoptará», 9.3.2.4) para la reacción con que se diseña la zapata.
//
//    2. LINEAL (método rígido). La zapata es rígida y el suelo, resortes que solo trabajan a
//       compresión: q = a + b·x + c·y donde es positiva y cero donde se levanta. Dentro del núcleo
//       central es la fórmula de siempre, P/A ± My·x/Iy ± Mx·y/Ix; fuera de él, el diagrama
//       triangular (o el de una esquina, en flexión biaxial). El comentario de 9.3.2.5 de la
//       NTC-Concreto la acepta en terreno firme o roca de la zona I, y es la que dice qué parte de
//       la zapata pierde contacto.
//
//  CÓMO SE RESUELVE EL MÉTODO RÍGIDO. Con la zona en contacto Ω fija, las tres ecuaciones de
//  equilibrio (fuerza y dos momentos) son lineales en (a, b, c):
//
//      [A   Sx  Sy ] [a]   [P   ]
//      [Sx  Ixx Ixy] [b] = [P·ex]      (A, Sx… = ∫ dA, ∫ x dA… sobre Ω)
//      [Sy  Ixy Iyy] [c]   [P·ey]
//
//  y Ω es la zapata recortada por la línea a + b·x + c·y = 0. El programa original iteraba sobre
//  celdas (rigido.py) hasta que el conjunto en contacto no cambiara. Aquí se itera sobre el
//  polígono exacto, y la iteración es el método de Newton: la matriz de arriba es el jacobiano
//  de ∫max(0, a + b·x + c·y)·(1, x, y) dA, porque el integrando se anula en el borde de Ω. Se
//  amortigua con búsqueda en línea sobre la función convexa ½∫max(0, q)² − (P, P·ex, P·ey)·(a, b, c),
//  cuyo gradiente es el residuo, para que converja desde el contacto total.
//
//  LA ITERACIÓN SE HACE CON EL ORIGEN EN LA RESULTANTE (x' = x − ex, y' = y − ey), donde los
//  momentos de la presión valen cero: ∫q·x' dA = 0 y ∫q·y' dA = 0. Con la resultante cerca de
//  un borde la zona en contacto es una franja angosta junto a ese borde, lejos del centro de la
//  zapata: con el origen en el centro las columnas del jacobiano casi coinciden y el redondeo no
//  deja bajar el error; con el origen en la resultante, que siempre queda dentro de la zona en
//  contacto, el sistema está bien condicionado. Se termina cuando el paso ya no cambia la presión
//  en las esquinas de la zapata (relativo a la presión que hay en ellas, no a la media P/A, que
//  con la resultante cerca del borde es 10 a 100 veces menor) y se acepta si el plano equilibra
//  la carga: fuerza y momentos con un error de una parte en mil millones. Antes el criterio era
//  relativo a P/A y no se alcanzaba con la resultante a menos de ~15 % del borde: la zapata salía
//  «sin equilibrio» sin estarlo (el triángulo de presiones de toda la vida, ex/B = 0.45, entre
//  ellos).
//
//  CONVENCIÓN. Origen en el centro de la zapata, x e y paralelos a sus lados. ex = My/P y
//  ey = Mx/P: un momento positivo lleva la resultante hacia el lado positivo y lo comprime más
//  (ver CargaEnCimentacion).
//
//  Adaptado de motor/cimentacion/rigido.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Cimentaciones 2023.
// ============================================================================

/// <summary>Cómo se reparte la reacción del suelo para diseñar el concreto de la zapata.</summary>
public enum DistribucionDeReaccion
{
    /// <summary>
    /// Uniforme sobre el área efectiva B'·L', concéntrica con la resultante (NTC-Concreto 9.3.2.4). Es
    /// la que pide la norma y la que se usa si no se dice otra cosa.
    /// </summary>
    AreaEfectiva,

    /// <summary>
    /// Lineal, con la zapata rígida sobre un suelo que no toma tensiones (comentario de
    /// NTC-Concreto 9.3.2.5): aceptable en terreno firme o roca de la zona I.
    /// </summary>
    Lineal
}

/// <summary>Lo que da la integral de la presión sobre una región: fuerza y momentos de primer orden, kg y kg-cm.</summary>
/// <param name="Fuerza">∫ q dA, kg (hacia arriba).</param>
/// <param name="MomentoEnX">∫ q·(x − x0) dA, kg-cm: el brazo es la distancia en x al punto de referencia.</param>
/// <param name="MomentoEnY">∫ q·(y − y0) dA, kg-cm.</param>
public readonly record struct IntegralDePresion(double Fuerza, double MomentoEnX, double MomentoEnY);

/// <summary>
/// La presión de contacto bajo una zapata rectangular rígida: q = a + b·x + c·y sobre la zona en
/// contacto, en kg/cm², con el origen en el centro de la zapata.
/// </summary>
public sealed class PresionDeContacto
{
    private readonly List<PuntoEnPlanta> _contacto;

    private PresionDeContacto(
        double lx, double ly, double p, double ex, double ey, DistribucionDeReaccion forma,
        List<PuntoEnPlanta> contacto, double a, double b, double c, bool equilibrio)
    {
        Lx = lx;
        Ly = ly;
        P = p;
        Ex = ex;
        Ey = ey;
        Forma = forma;
        _contacto = contacto;
        A = a;
        B = b;
        C = c;
        HayEquilibrio = equilibrio;
    }

    /// <summary>Lado de la zapata en x, cm.</summary>
    public double Lx { get; }

    /// <summary>Lado de la zapata en y, cm.</summary>
    public double Ly { get; }

    /// <summary>La carga vertical total que se reparte, kg (positiva hacia abajo).</summary>
    public double P { get; }

    /// <summary>Excentricidad de la resultante en x, cm.</summary>
    public double Ex { get; }

    /// <summary>Excentricidad de la resultante en y, cm.</summary>
    public double Ey { get; }

    /// <summary>Cómo se repartió.</summary>
    public DistribucionDeReaccion Forma { get; }

    /// <summary>Término independiente del plano de presiones, kg/cm².</summary>
    public double A { get; }

    /// <summary>Pendiente en x, kg/cm³.</summary>
    public double B { get; }

    /// <summary>Pendiente en y, kg/cm³.</summary>
    public double C { get; }

    /// <summary>
    /// Falso si la resultante cae fuera de la zapata (o la carga no comprime): no hay presión que
    /// equilibre la carga y la zapata se voltea.
    /// </summary>
    public bool HayEquilibrio { get; }

    /// <summary>La zona en contacto (o el área efectiva), polígono antihorario en cm.</summary>
    public IReadOnlyList<PuntoEnPlanta> ZonaEnContacto => _contacto;

    /// <summary>Área de la zapata, cm².</summary>
    public double AreaDeLaZapata => Lx * Ly;

    /// <summary>Área en contacto (o área efectiva B'·L'), cm².</summary>
    public double AreaEnContacto => PoligonosConvexos.Area(_contacto);

    /// <summary>La fracción de la zapata en contacto (en área efectiva, B'L'/A).</summary>
    public double FraccionEnContacto => AreaDeLaZapata > 0 ? AreaEnContacto / AreaDeLaZapata : 0;

    /// <summary>La presión en un punto, kg/cm² (cero fuera de la zona en contacto).</summary>
    public double En(double x, double y)
    {
        if (!HayEquilibrio || !PoligonosConvexos.Contiene(_contacto, new PuntoEnPlanta(x, y)))
        {
            return 0;
        }

        return Math.Max(0, A + (B * x) + (C * y));
    }

    /// <summary>La presión máxima, kg/cm²: en una esquina con el método lineal; q = P/A' con el área efectiva.</summary>
    public double Maxima => !HayEquilibrio ? double.PositiveInfinity
        : _contacto.Max(v => A + (B * v.X) + (C * v.Y));

    /// <summary>La presión mínima sobre la zapata, kg/cm²: cero si parte de ella no está en contacto.</summary>
    public double Minima
    {
        get
        {
            if (!HayEquilibrio)
            {
                return 0;
            }

            if (FraccionEnContacto < 1 - 1e-9)
            {
                return 0;
            }

            return _contacto.Min(v => A + (B * v.X) + (C * v.Y));
        }
    }

    /// <summary>
    /// La integral de la presión sobre una región convexa (antihoraria) de la zapata: la fuerza y
    /// sus momentos respecto al punto (x0, y0). Exacta: la presión es lineal en la zona en contacto.
    /// </summary>
    public IntegralDePresion Integrar(IReadOnlyList<PuntoEnPlanta> region, double x0 = 0, double y0 = 0)
    {
        if (!HayEquilibrio || region.Count < 3)
        {
            return default;
        }

        var parte = PoligonosConvexos.Recortar(region, _contacto);
        var m = PoligonosConvexos.Momentos(parte);

        // ∫(a + bx + cy) dA, ∫(a + bx + cy)(x − x0) dA y ∫(a + bx + cy)(y − y0) dA.
        var f = (A * m.A) + (B * m.Sx) + (C * m.Sy);
        var fx = (A * m.Sx) + (B * m.Ixx) + (C * m.Ixy) - (x0 * f);
        var fy = (A * m.Sy) + (B * m.Ixy) + (C * m.Iyy) - (y0 * f);
        return new IntegralDePresion(f, fx, fy);
    }

    /// <summary>La zapata completa como polígono, centrada en el origen.</summary>
    internal List<PuntoEnPlanta> Zapata() => PoligonosConvexos.Rectangulo(-Lx / 2, -Ly / 2, Lx / 2, Ly / 2);

    /// <summary>
    /// Reparte la carga con la distribución pedida: el área efectiva de 9.3.2.4 o el método rígido
    /// lineal.
    /// </summary>
    public static PresionDeContacto Calcular(DistribucionDeReaccion forma, double lx, double ly, double p, double ex, double ey) =>
        forma == DistribucionDeReaccion.Lineal ? Lineal(lx, ly, p, ex, ey) : ConAreaEfectiva(lx, ly, p, ex, ey);

    /// <summary>
    /// La reacción uniforme sobre el área efectiva B'·L' (NTC-Cimentaciones 3.4.2.3.7 y 3.4.2.3.8,
    /// NTC-Concreto ec. 9.3.2.4): q = P/(B'·L'), con B' = Lx − 2|ex| y L' = Ly − 2|ey|, del lado de la
    /// resultante.
    /// </summary>
    public static PresionDeContacto ConAreaEfectiva(double lx, double ly, double p, double ex, double ey)
    {
        var bp = lx - (2 * Math.Abs(ex));
        var lp = ly - (2 * Math.Abs(ey));

        if (p <= 0 || bp <= 0 || lp <= 0)
        {
            return SinEquilibrio(lx, ly, p, ex, ey, DistribucionDeReaccion.AreaEfectiva);
        }

        var x0 = ex >= 0 ? (2 * ex) - (lx / 2) : -lx / 2;
        var y0 = ey >= 0 ? (2 * ey) - (ly / 2) : -ly / 2;
        var rect = PoligonosConvexos.Rectangulo(x0, y0, x0 + bp, y0 + lp);
        return new PresionDeContacto(lx, ly, p, ex, ey, DistribucionDeReaccion.AreaEfectiva, rect, p / (bp * lp), 0, 0, true);
    }

    /// <summary>
    /// El método rígido: q = a + b·x + c·y donde es positiva, con el suelo sin tomar tensiones. Si
    /// la resultante cae dentro del núcleo central toda la zapata está en contacto; si no, se busca
    /// la zona en contacto con Newton amortiguado (ver el encabezado del archivo).
    /// </summary>
    public static PresionDeContacto Lineal(double lx, double ly, double p, double ex, double ey)
    {
        if (p <= 0 || Math.Abs(ex) >= lx / 2 - 1e-9 || Math.Abs(ey) >= ly / 2 - 1e-9)
        {
            return SinEquilibrio(lx, ly, p, ex, ey, DistribucionDeReaccion.Lineal);
        }

        var zapata = PoligonosConvexos.Rectangulo(-lx / 2, -ly / 2, lx / 2, ly / 2);

        // Contacto total: q = P/A + (P·ex)·x/Iy + (P·ey)·y/Ix, con Iy = Ly·Lx³/12 y Ix = Lx·Ly³/12.
        var area = lx * ly;
        var a = p / area;
        var b = p * ex / (ly * lx * lx * lx / 12);
        var c = p * ey / (lx * ly * ly * ly / 12);
        var minimo = zapata.Min(v => a + (b * v.X) + (c * v.Y));

        if (minimo >= -1e-12 * a)
        {
            return new PresionDeContacto(lx, ly, p, ex, ey, DistribucionDeReaccion.Lineal, zapata, a, b, c, true);
        }

        // Newton con el origen en la resultante: la zapata corrida (−ex, −ey) y q = a' + b·x' + c·y',
        // con a' = a + b·ex + c·ey. Las ecuaciones son ∫q dA = P, ∫q·x' dA = 0 y ∫q·y' dA = 0.
        var zapataEnR = PoligonosConvexos.Rectangulo((-lx / 2) - ex, (-ly / 2) - ey, (lx / 2) - ex, (ly / 2) - ey);
        var rhs = new[] { p, 0.0, 0.0 };
        var x = new[] { a + (b * ex) + (c * ey), b, c };

        double Objetivo(double[] v)
        {
            var zona = PoligonosConvexos.RecortarConSemiplano(zapataEnR, v[0], v[1], v[2]);
            var m = PoligonosConvexos.Momentos(zona);
            var cuadrado = (v[0] * v[0] * m.A) + (v[1] * v[1] * m.Ixx) + (v[2] * v[2] * m.Iyy)
                           + (2 * v[0] * v[1] * m.Sx) + (2 * v[0] * v[2] * m.Sy) + (2 * v[1] * v[2] * m.Ixy);
            return (0.5 * cuadrado) - ((rhs[0] * v[0]) + (rhs[1] * v[1]) + (rhs[2] * v[2]));
        }

        // La presión (o su cambio) más grande en las esquinas de la zapata, kg/cm².
        double EnLasEsquinas(double a0, double b0, double c0) => zapataEnR.Max(v => Math.Abs(a0 + (b0 * v.X) + (c0 * v.Y)));

        for (var iter = 0; iter < 200; iter++)
        {
            var zona = PoligonosConvexos.RecortarConSemiplano(zapataEnR, x[0], x[1], x[2]);
            var m = PoligonosConvexos.Momentos(zona);

            if (m.A <= 1e-9 * area)
            {
                break;
            }

            var nuevo = Resolver3(
                new[,] { { m.A, m.Sx, m.Sy }, { m.Sx, m.Ixx, m.Ixy }, { m.Sy, m.Ixy, m.Iyy } }, rhs);

            if (nuevo is null)
            {
                break;
            }

            var paso = new[] { nuevo[0] - x[0], nuevo[1] - x[1], nuevo[2] - x[2] };
            var antes = Objetivo(x);
            var t = 1.0;

            while (t > 1e-6)
            {
                var prueba = new[] { x[0] + (t * paso[0]), x[1] + (t * paso[1]), x[2] + (t * paso[2]) };

                if (Objetivo(prueba) <= antes + (1e-12 * Math.Abs(antes)))
                {
                    break;
                }

                t /= 2;
            }

            x = new[] { x[0] + (t * paso[0]), x[1] + (t * paso[1]), x[2] + (t * paso[2]) };

            // El paso ya no cambia la presión en las esquinas (relativo a la presión que hay en ellas).
            if (EnLasEsquinas(t * paso[0], t * paso[1], t * paso[2]) <= 1e-11 * EnLasEsquinas(x[0], x[1], x[2]))
            {
                break;
            }
        }

        // Se acepta si el plano equilibra la carga: ∫q dA = P y los momentos respecto a la resultante,
        // nulos, con un error de una parte en mil millones (de P y de P por la mitad del lado mayor).
        var final = PoligonosConvexos.RecortarConSemiplano(zapataEnR, x[0], x[1], x[2]);
        var mf = PoligonosConvexos.Momentos(final);
        var brazo = Math.Max(lx, ly) / 2;
        var error = Math.Abs((mf.A * x[0]) + (mf.Sx * x[1]) + (mf.Sy * x[2]) - p)
                    + ((Math.Abs((mf.Sx * x[0]) + (mf.Ixx * x[1]) + (mf.Ixy * x[2])) + Math.Abs((mf.Sy * x[0]) + (mf.Ixy * x[1]) + (mf.Iyy * x[2]))) / brazo);

        if (final.Count < 3 || !(error <= 1e-9 * p))
        {
            return SinEquilibrio(lx, ly, p, ex, ey, DistribucionDeReaccion.Lineal);
        }

        // De regreso al origen en el centro de la zapata: q = a + b·x + c·y con a = a' − b·ex − c·ey.
        var contacto = final.Select(v => new PuntoEnPlanta(v.X + ex, v.Y + ey)).ToList();
        return new PresionDeContacto(lx, ly, p, ex, ey, DistribucionDeReaccion.Lineal, contacto, x[0] - (x[1] * ex) - (x[2] * ey), x[1], x[2], true);
    }

    private static PresionDeContacto SinEquilibrio(double lx, double ly, double p, double ex, double ey, DistribucionDeReaccion forma) =>
        new(lx, ly, p, ex, ey, forma, new List<PuntoEnPlanta>(), 0, 0, 0, false);

    /// <summary>Un sistema de 3 × 3 por eliminación de Gauss con pivoteo; null si es singular.</summary>
    internal static double[]? Resolver3(double[,] m, double[] b)
    {
        var a = (double[,])m.Clone();
        var x = (double[])b.Clone();
        const int n = 3;

        for (var k = 0; k < n; k++)
        {
            var piv = k;

            for (var i = k + 1; i < n; i++)
            {
                if (Math.Abs(a[i, k]) > Math.Abs(a[piv, k]))
                {
                    piv = i;
                }
            }

            if (Math.Abs(a[piv, k]) < 1e-300)
            {
                return null;
            }

            if (piv != k)
            {
                for (var j = 0; j < n; j++)
                {
                    (a[k, j], a[piv, j]) = (a[piv, j], a[k, j]);
                }

                (x[k], x[piv]) = (x[piv], x[k]);
            }

            for (var i = k + 1; i < n; i++)
            {
                var f = a[i, k] / a[k, k];

                for (var j = k; j < n; j++)
                {
                    a[i, j] -= f * a[k, j];
                }

                x[i] -= f * x[k];
            }
        }

        for (var i = n - 1; i >= 0; i--)
        {
            var s = x[i];

            for (var j = i + 1; j < n; j++)
            {
                s -= a[i, j] * x[j];
            }

            x[i] = s / a[i, i];
        }

        return x;
    }
}
