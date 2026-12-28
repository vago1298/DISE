namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  ANÁLISIS DE UNA FRANJA CONTINUA CON ALTERNANCIA DE LA CARGA VIVA (NTC-Concreto 2023, 3.3.2.2)
//
//  Una franja de losa en una dirección (o una vigueta) de varios claros, con voladizos opcionales en
//  los extremos, se analiza como viga continua elástica de rigidez constante (método de las
//  rigideces: un giro por apoyo). La carga muerta va en todos los claros; la viva, según 3.3.2.2:
//
//    - 3.3.2.2.2: la distribución de la carga viva factorizada es la que produce los mayores
//      momentos en el punto de interés (positivo al centro de un claro, negativo en un apoyo).
//    - 3.3.2.2.3: si la carga viva no pasa del 75 % de la muerta (o todos los tableros se cargan a
//      la vez), basta con la carga viva en todos los claros.
//    - 3.3.2.2.5: si no se conoce la distribución, el máximo positivo cerca del centro de un claro
//      se obtiene con el 75 % de la viva factorizada en ese claro y en los alternados, y el máximo
//      negativo en un apoyo con el 75 % en los dos claros adyacentes.
//
//  La envolvente incluye siempre el caso con toda la viva en todos los claros (el comentario de
//  3.3.2.2.5: la resistencia no debe quedar por debajo de la que pide la carga total) y, cuando la
//  viva pasa del 75 % de la muerta, los patrones de 3.3.2.2.5. La fracción 0.75 es configurable
//  (1.0 da los patrones con la viva completa de 3.3.2.2.2).
//
//  EL PROGRAMA ORIGINAL NO ALTERNABA la carga viva (losas_engine.py, «sin alternancia»): en una
//  vigueta de tres claros iguales eso deja el positivo del claro central entre 1.65 y 2 veces
//  abajo del real (revisión, problema 5). Esta es la corrección.
//
//  Convención: momentos positivos con tensión abajo; cargas hacia abajo. Las longitudes son de eje
//  a eje de apoyos; los momentos en los paños se toman en el diseño (6.6.4.3.1).
//
//  Escrito desde cero con la NTC-Concreto 2023 (el original analizaba el entrepiso por elementos
//  finitos con una sola combinación).
// ============================================================================

/// <summary>Cómo está restringido un extremo de la franja.</summary>
public enum ExtremoDeLaFranja
{
    /// <summary>Apoyo simple sin restricción al giro.</summary>
    Articulado,

    /// <summary>
    /// Colado monolíticamente con una viga de borde: se analiza articulado, pero en el paño se pide
    /// al menos el negativo wu·Ln²/24 de la tabla 3.3.3.2.
    /// </summary>
    Monolitico,

    /// <summary>Empotrado (giro nulo).</summary>
    Empotrado
}

/// <summary>Un claro de la franja, con su carga por unidad de área.</summary>
/// <param name="Longitud">De eje a eje de apoyos (o del apoyo al borde en un voladizo), cm.</param>
/// <param name="CargaMuerta">Carga muerta adicional al peso propio, kg/m².</param>
/// <param name="CargaViva">Carga viva máxima Wm, kg/m² (resistencia y flecha inmediata).</param>
public sealed record ClaroDeFranja(double Longitud, double CargaMuerta, double CargaViva)
{
    /// <summary>Es un voladizo (solo como primer o último claro).</summary>
    public bool EsVoladizo { get; init; }

    /// <summary>La carga viva media W que actúa en forma sostenida, kg/m² (flecha diferida).</summary>
    public double CargaVivaMedia { get; init; }
}

/// <summary>La envolvente de una franja: momentos máximos y mínimos y cortantes en estaciones de cada claro.</summary>
public sealed class EnvolventeDeFranja
{
    internal EnvolventeDeFranja(int claros, int estaciones)
    {
        Posiciones = new double[claros][];
        Maximos = new double[claros][];
        Minimos = new double[claros][];
        Cortantes = new double[claros][];

        for (var i = 0; i < claros; i++)
        {
            Posiciones[i] = new double[estaciones + 1];
            Maximos[i] = Enumerable.Repeat(double.NegativeInfinity, estaciones + 1).ToArray();
            Minimos[i] = Enumerable.Repeat(double.PositiveInfinity, estaciones + 1).ToArray();
            Cortantes[i] = new double[estaciones + 1];
        }
    }

    /// <summary>Posición de cada estación desde el apoyo izquierdo del claro, cm.</summary>
    public double[][] Posiciones { get; }

    /// <summary>Momento máximo (tensión abajo positiva) en cada estación, kg-cm por metro de ancho.</summary>
    public double[][] Maximos { get; }

    /// <summary>Momento mínimo (el negativo, con signo) en cada estación, kg-cm/m.</summary>
    public double[][] Minimos { get; }

    /// <summary>El mayor cortante en valor absoluto en cada estación, kg/m.</summary>
    public double[][] Cortantes { get; }

    /// <summary>Se usaron los patrones de alternancia de 3.3.2.2.5.</summary>
    public bool ConAlternancia { get; init; }

    /// <summary>Cómo se cargó la viva, para la memoria.</summary>
    public string Criterio { get; init; } = "";

    /// <summary>Cuántos casos de carga entraron a la envolvente.</summary>
    public int Casos { get; init; }

    /// <summary>El momento de la envolvente interpolado en una posición del claro.</summary>
    public (double Maximo, double Minimo, double Cortante) En(int claro, double x)
    {
        var p = Posiciones[claro];
        var k = Math.Clamp(Array.FindIndex(p, v => v >= x - 1e-9), 1, p.Length - 1);
        var t = (x - p[k - 1]) / Math.Max(p[k] - p[k - 1], 1e-12);
        double Lerp(double[] v) => v[k - 1] + ((v[k] - v[k - 1]) * Math.Clamp(t, 0, 1));
        return (Lerp(Maximos[claro]), Lerp(Minimos[claro]), Lerp(Cortantes[claro]));
    }
}

/// <summary>El análisis elástico de franjas continuas y su envolvente con alternancia de la viva.</summary>
public static class AnalisisDeFranjas
{
    /// <summary>Estaciones por claro.</summary>
    public const int Estaciones = 40;

    /// <summary>
    /// Los momentos en los extremos de cada claro (momento interno, tensión abajo positiva) con una
    /// carga lineal q por claro, kg/cm, kg-cm: el método de las rigideces con EI constante.
    /// </summary>
    public static (double[] Izquierdo, double[] Derecho) MomentosEnExtremos(
        IReadOnlyList<ClaroDeFranja> claros, IReadOnlyList<double> q, ExtremoDeLaFranja izquierdo, ExtremoDeLaFranja derecho)
    {
        var n = claros.Count;
        var nodos = n + 1;
        var k = new double[nodos, nodos];
        var f = new double[nodos];
        var libre = new bool[nodos];

        for (var j = 0; j < nodos; j++)
        {
            libre[j] = true;
        }

        // Nodos sin giro como incógnita: el extremo libre de un voladizo y los extremos empotrados.
        if (claros[0].EsVoladizo)
        {
            libre[0] = false;
        }
        else if (izquierdo == ExtremoDeLaFranja.Empotrado)
        {
            libre[0] = false;
        }

        if (claros[n - 1].EsVoladizo)
        {
            libre[n] = false;
        }
        else if (derecho == ExtremoDeLaFranja.Empotrado)
        {
            libre[n] = false;
        }

        for (var i = 0; i < n; i++)
        {
            var c = claros[i];
            var l = c.Longitud;

            if (c.EsVoladizo)
            {
                // Momento del voladizo sobre su apoyo (horario positivo en el extremo del elemento).
                if (i == 0)
                {
                    f[1] -= q[i] * l * l / 2;
                }
                else
                {
                    f[n - 1] -= -q[i] * l * l / 2;
                }

                continue;
            }

            var rig = 2.0 / l;
            k[i, i] += 2 * rig;
            k[i, i + 1] += rig;
            k[i + 1, i] += rig;
            k[i + 1, i + 1] += 2 * rig;
            f[i] -= -q[i] * l * l / 12;
            f[i + 1] -= q[i] * l * l / 12;
        }

        var indices = Enumerable.Range(0, nodos).Where(j => libre[j]).ToList();
        var theta = new double[nodos];

        if (indices.Count > 0)
        {
            var m = indices.Count;
            var a = new double[m, m];
            var b = new double[m];

            for (var r = 0; r < m; r++)
            {
                b[r] = f[indices[r]];

                for (var s = 0; s < m; s++)
                {
                    a[r, s] = k[indices[r], indices[s]];
                }
            }

            var x = Resolver(a, b);

            for (var r = 0; r < m; r++)
            {
                theta[indices[r]] = x[r];
            }
        }

        var izq = new double[n];
        var der = new double[n];

        for (var i = 0; i < n; i++)
        {
            var c = claros[i];
            var l = c.Longitud;

            if (c.EsVoladizo)
            {
                (izq[i], der[i]) = i == 0 ? (0.0, -q[i] * l * l / 2) : (-q[i] * l * l / 2, 0.0);
                continue;
            }

            var rig = 2.0 / l;
            var ma = (rig * ((2 * theta[i]) + theta[i + 1])) - (q[i] * l * l / 12);
            var mb = (rig * (theta[i] + (2 * theta[i + 1]))) + (q[i] * l * l / 12);
            izq[i] = ma;     // M(0) = M_ab
            der[i] = -mb;    // M(L) = −M_ba
        }

        return (izq, der);
    }

    /// <summary>El momento interno y el cortante en x de un claro con sus momentos de extremo y su carga q.</summary>
    public static (double M, double V) EnElClaro(ClaroDeFranja c, int indice, int total, double mIzq, double mDer, double q, double x)
    {
        var l = c.Longitud;

        if (c.EsVoladizo)
        {
            return indice == 0 ? (-q * x * x / 2, -q * x) : (-q * (l - x) * (l - x) / 2, q * (l - x));
        }

        var m = (mIzq * (1 - (x / l))) + (mDer * x / l) + (q * x * (l - x) / 2);
        var v = ((mDer - mIzq) / l) + (q * ((l / 2) - x));
        return (m, v);
    }

    /// <summary>
    /// La envolvente de momentos y cortantes por metro de ancho con la muerta (más el peso propio) y
    /// la viva factorizadas y la alternancia de 3.3.2.2.
    /// </summary>
    /// <param name="pesoPropio">El peso propio de la losa, kg/m², que se suma a la muerta de cada claro.</param>
    /// <param name="fraccionEnPatrones">La fracción de la viva factorizada en los patrones (0.75 de 3.3.2.2.5).</param>
    public static EnvolventeDeFranja Envolvente(
        IReadOnlyList<ClaroDeFranja> claros, ExtremoDeLaFranja izquierdo, ExtremoDeLaFranja derecho, double pesoPropio,
        double factorMuerta, double factorViva, double fraccionEnPatrones = 0.75)
    {
        var n = claros.Count;

        // kg/m² por un metro de ancho = kg/m = kg/cm/100.
        double[] Lineal(Func<ClaroDeFranja, int, double> w) => claros.Select((c, i) => w(c, i) / 100.0).ToArray();

        var muerta = Lineal((c, _) => factorMuerta * (c.CargaMuerta + pesoPropio));
        var viva = Lineal((c, _) => factorViva * c.CargaViva);

        // 3.3.2.2.3: con la viva ≤ 75 % de la muerta en todos los claros basta la carga completa.
        var alternar = claros.Any(c => c.CargaViva > 0.75 * (c.CargaMuerta + pesoPropio));
        var casos = new List<double[]> { muerta.Zip(viva, (d, l) => d + l).ToArray() };

        if (alternar)
        {
            // Positivo máximo en el claro i: viva en i y en los alternados (i ± 2, i ± 4…).
            for (var i = 0; i < n; i++)
            {
                casos.Add(muerta.Select((d, j) => d + ((j - i) % 2 == 0 ? fraccionEnPatrones * viva[j] : 0)).ToArray());
            }

            // Negativo máximo en el apoyo entre j y j + 1: viva en los dos claros adyacentes.
            for (var j = 0; j < n - 1; j++)
            {
                casos.Add(muerta.Select((d, s) => d + (s == j || s == j + 1 ? fraccionEnPatrones * viva[s] : 0)).ToArray());
            }

            // Y el caso de solo muerta, que da el menor positivo y el mayor levantamiento de los voladizos.
            casos.Add(muerta.ToArray());
        }

        var env = new EnvolventeDeFranja(n, Estaciones)
        {
            ConAlternancia = alternar,
            Casos = casos.Count,
            Criterio = alternar
                ? $"viva en todos los claros y patrones con {fraccionEnPatrones:0.##} de la viva factorizada en claros alternados y adyacentes (3.3.2.2.5), porque la viva pasa del 75 % de la muerta"
                : "viva en todos los claros: no pasa del 75 % de la muerta (3.3.2.2.3)"
        };

        foreach (var q in casos)
        {
            var (izq, der) = MomentosEnExtremos(claros, q, izquierdo, derecho);

            for (var i = 0; i < n; i++)
            {
                for (var s = 0; s <= Estaciones; s++)
                {
                    var x = claros[i].Longitud * s / Estaciones;
                    var (m, v) = EnElClaro(claros[i], i, n, izq[i], der[i], q[i], x);
                    env.Posiciones[i][s] = x;
                    env.Maximos[i][s] = Math.Max(env.Maximos[i][s], m);
                    env.Minimos[i][s] = Math.Min(env.Minimos[i][s], m);
                    env.Cortantes[i][s] = Math.Max(env.Cortantes[i][s], Math.Abs(v));
                }
            }
        }

        return env;
    }

    /// <summary>Gauss con pivoteo para el sistema de giros.</summary>
    private static double[] Resolver(double[,] a0, double[] b0)
    {
        var n = b0.Length;
        var a = (double[,])a0.Clone();
        var b = (double[])b0.Clone();

        for (var k = 0; k < n; k++)
        {
            var p = k;

            for (var i = k + 1; i < n; i++)
            {
                if (Math.Abs(a[i, k]) > Math.Abs(a[p, k]))
                {
                    p = i;
                }
            }

            for (var j = 0; j < n; j++)
            {
                (a[k, j], a[p, j]) = (a[p, j], a[k, j]);
            }

            (b[k], b[p]) = (b[p], b[k]);

            for (var i = k + 1; i < n; i++)
            {
                var factor = a[i, k] / a[k, k];

                for (var j = k; j < n; j++)
                {
                    a[i, j] -= factor * a[k, j];
                }

                b[i] -= factor * b[k];
            }
        }

        var x = new double[n];

        for (var i = n - 1; i >= 0; i--)
        {
            var s = b[i];

            for (var j = i + 1; j < n; j++)
            {
                s -= a[i, j] * x[j];
            }

            x[i] = s / a[i, i];
        }

        return x;
    }
}
