using System.IO.Compression;

namespace CadLink.Memorias.Sismo;

// ============================================================================
//  LA RESPUESTA EN ROCA DE PRODISIS 4 (MDOC CFE 2015, Diseño por sismo)
//
//  Lo que pidió el usuario: «implementa en mi programa CADLINK el cálculo de la respuesta en roca de PRODISIS 4
//  (a0r, c, Tr óptimo, v máx, d máx y zona sísmica, y también el espectro para un periodo de retorno fijo) a partir
//  de la longitud y la latitud», y luego «ya lo debe traer mi programa de una vez incluido»: sin complemento, sin
//  contraseña, sin red y sin nada instalado. Sigue paso por paso el método de PRODISIS (cada paso dice su sección) y
//  se comprobó contra su réplica en Python (tools/prueba-memorias/Prodisis.cs guarda los números).
//
//  LOS DATOS (método, 1): las curvas de peligro de PRODISIS 4 (INEEL/CFE), sacadas de su instalador sin cambiar un
//  valor: para cada uno de los 8 periodos (0.01 a 5 s), la probabilidad de excedencia en 50 años de 50 niveles de
//  intensidad sao[p][k] (cm/s²) en cada nodo de una malla de 130 × 90 (lon0 = −118°, lat0 = 14°, cada 0.25°). Van en
//  el recurso Sismo/prodisis-peligro.bin (6 MB, gzip) y se leen la primera vez que se piden (18.7 MB en memoria). El
//  usuario decidió incluirlos para probar, sabiendo que son de INEEL/CFE y que DISE es público: el paquete que los
//  lleva no es para clientes (tools/verificar_instalador.py lo avisa al empaquetar).
//
//  Fuera de la malla no hay resultado (null). PRODISIS además da a0r = 0 fuera de su polígono de México; ese
//  polígono no está en el método y aquí no se revisa: en el mar o en Estados Unidos, dentro de la malla, sale un
//  número (lo que dan sus curvas).
// ============================================================================

/// <summary>La respuesta en roca de un sitio (cm/s², años, cm/s, cm), como la da PRODISIS 4.</summary>
/// <param name="Longitud">La del sitio (grados, negativa al oeste).</param>
/// <param name="Latitud">La del sitio (grados).</param>
/// <param name="A0r">Aceleración máxima en roca (el espectro en T = 0.01 s), cm/s².</param>
/// <param name="C">Ordenada máxima del espectro en roca, cm/s².</param>
/// <param name="Tr">Periodo de retorno: el óptimo (respuesta de referencia) o el que se pidió (periodo fijo), años.</param>
/// <param name="VelocidadMaxima">Velocidad máxima del terreno en roca (crisvel), cm/s.</param>
/// <param name="DesplazamientoMaximo">Desplazamiento máximo del terreno en roca (crisvel), cm.</param>
/// <param name="Zona">Zona sísmica A, B, C o D (con a0r; vacía con a0r = 0). En el espectro de periodo fijo, la de su a0.</param>
/// <param name="Espectro">El espectro en roca: los 8 periodos de PRODISIS (s) y su aceleración (cm/s²).</param>
/// <param name="EsOptimo">Si Tr es el óptimo (respuesta de referencia) y no uno que se pidió.</param>
public sealed record RespuestaEnRoca(double Longitud, double Latitud, double A0r, double C, double Tr, double VelocidadMaxima, double DesplazamientoMaximo,
    string Zona, IReadOnlyList<(double T, double Sa)> Espectro, bool EsOptimo)
{
    /// <summary>a0r para el espectro de diseño: entre 32 y 490 cm/s² (método, 5).</summary>
    public double A0rDeDiseno => Math.Min(Math.Max(A0r, 32), 490);

    /// <summary>c para el espectro de diseño: entre 80 y 1 225 cm/s² (método, 5).</summary>
    public double CDeDiseno => Math.Min(Math.Max(C, 80), 1225);
}

public static class Prodisis
{
    private const string Recurso = "CadLink.Memorias.Sismo.prodisis-peligro.bin";

    // ------------------------------------------------------------------ los datos (método, 1)

    private sealed class Datos
    {
        public int NX, NY, NT, NP;
        public double X0, Y0, Paso;
        public double[] Pers = Array.Empty<double>();
        public double[][] Sao = Array.Empty<double[]>();

        /// <summary>Probabilidad de excedencia en 50 años: [p][(ix·NY + iy)·NT + k].</summary>
        public float[][] P = Array.Empty<float[]>();
    }

    private static readonly Lazy<Datos> _datos = new(Leer, LazyThreadSafetyMode.ExecutionAndPublication);

    private static Datos Leer()
    {
        using var s = typeof(Prodisis).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("Falta el recurso " + Recurso + " en CadLink.Memorias (Sismo/prodisis-peligro.bin en el .csproj).");
        using var z = new GZipStream(s, CompressionMode.Decompress);
        using var r = new BinaryReader(z);

        if (new string(r.ReadChars(9)) != "PRODISIS4" || r.ReadInt32() != 1)
        {
            throw new InvalidDataException("El recurso " + Recurso + " no es el de las curvas de PRODISIS 4.");
        }

        var d = new Datos { NX = r.ReadInt32(), NY = r.ReadInt32(), NT = r.ReadInt32(), NP = r.ReadInt32(), X0 = r.ReadDouble(), Y0 = r.ReadDouble(), Paso = r.ReadDouble() };
        d.Pers = Enumerable.Range(0, d.NP).Select(_ => r.ReadDouble()).ToArray();
        d.Sao = Enumerable.Range(0, d.NP).Select(_ => Enumerable.Range(0, d.NT).Select(_ => r.ReadDouble()).ToArray()).ToArray();
        var n = d.NX * d.NY * d.NT;
        d.P = new float[d.NP][];

        for (var p = 0; p < d.NP; p++)
        {
            // Los bytes de cada float van separados (todos los primeros, luego los segundos...): se vuelven a juntar.
            var separados = r.ReadBytes(4 * n);

            if (separados.Length != 4 * n)
            {
                throw new InvalidDataException("El recurso " + Recurso + " está incompleto.");
            }

            var juntos = new byte[4 * n];

            for (var b = 0; b < 4; b++)
            {
                for (var i = 0; i < n; i++)
                {
                    juntos[(4 * i) + b] = separados[(b * n) + i];
                }
            }

            d.P[p] = new float[n];
            Buffer.BlockCopy(juntos, 0, d.P[p], 0, juntos.Length);

            if (!BitConverter.IsLittleEndian)
            {
                throw new PlatformNotSupportedException("Los datos de PRODISIS son little-endian.");
            }
        }

        return d;
    }

    /// <summary>Los 8 periodos del espectro de PRODISIS (s).</summary>
    public static IReadOnlyList<double> Periodos => _datos.Value.Pers;

    /// <summary>Si el sitio cae en la malla de PRODISIS (lon −118 a −85.75, lat 14 a 36.25).</summary>
    public static bool EnLaMalla(double lon, double lat) => Nodo(_datos.Value, lon, lat) is not null;

    private static readonly Lazy<(double LonMin, double LonMax, double LatMin, double LatMax)> _malla = new(() =>
    {
        // Solo el encabezado del recurso (sin descomprimir las curvas: la vista lo pide para avisar antes de calcular).
        using var s = typeof(Prodisis).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("Falta el recurso " + Recurso + " en CadLink.Memorias (Sismo/prodisis-peligro.bin en el .csproj).");
        using var z = new GZipStream(s, CompressionMode.Decompress);
        using var r = new BinaryReader(z);
        r.ReadChars(9);
        r.ReadInt32();
        int nx = r.ReadInt32(), ny = r.ReadInt32();
        r.ReadInt32();
        r.ReadInt32();
        double x0 = r.ReadDouble(), y0 = r.ReadDouble(), paso = r.ReadDouble();
        return (x0, x0 + ((nx - 1) * paso), y0, y0 + ((ny - 1) * paso));
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Hasta donde llega la malla de PRODISIS: un sitio con LonMin ≤ lon &lt; LonMax y LatMin ≤ lat &lt; LatMax tiene respuesta
    /// (lon −118 a −85.75, lat 14 a 36.25; EnLaMalla).
    /// </summary>
    public static (double LonMin, double LonMax, double LatMin, double LatMax) Malla => _malla.Value;

    // ------------------------------------------------------------------ 2. la curva de peligro en el punto

    private static (int Ix, int Iy, double Dx, double Dy)? Nodo(Datos d, double lon, double lat)
    {
        if (double.IsNaN(lon) || double.IsNaN(lat))
        {
            return null;
        }

        // Como la réplica de PRODISIS (prodisis_a0r.py): el nodo de abajo a la izquierda (redondeo y un paso atrás si se pasó).
        var ix = (int)Math.Round((lon - d.X0) / d.Paso);

        if (d.X0 + (ix * d.Paso) > lon)
        {
            ix--;
        }

        var iy = (int)Math.Round((lat - d.Y0) / d.Paso);

        if (d.Y0 + (iy * d.Paso) > lat)
        {
            iy--;
        }

        if (ix < 0 || iy < 0 || ix + 1 >= d.NX || iy + 1 >= d.NY)
        {
            return null;
        }

        var dx = (lon - d.X0 - (ix * d.Paso)) / d.Paso;
        var dy = (lat - d.Y0 - (iy * d.Paso)) / d.Paso;

        if (dx < 0)
        {
            dx = 0;

            if (dy < 0)
            {
                dy = 0;
            }
        }

        return (ix, iy, dx, dy);
    }

    /// <summary>Las tasas anuales de excedencia ν de los 50 niveles del periodo p en el punto (bilineal; ν = −ln(1 − P)/50).</summary>
    private static double[] Tasas(Datos d, (int Ix, int Iy, double Dx, double Dy) n, int p)
    {
        var (ix, iy, dx, dy) = n;
        double a1 = (1 - dx) * (1 - dy), a2 = dx * (1 - dy), a3 = dy * (1 - dx), a4 = dx * dy;
        var t = d.P[p];
        int G(int y, int x, int k) => (((x * d.NY) + y) * d.NT) + k;
        var res = new double[d.NT];

        for (var k = 0; k < d.NT; k++)
        {
            var v = (a1 * t[G(iy, ix, k)]) + (a2 * t[G(iy, ix + 1, k)]) + (a3 * t[G(iy + 1, ix, k)]) + (a4 * t[G(iy + 1, ix + 1, k)]);
            v = Math.Min(v, 0.999999);
            res[k] = -Math.Log(1 - v) / 50;
        }

        return res;
    }

    // ------------------------------------------------------------------ 3. interpolaciones log-log

    /// <summary>El tramo i de la curva (limitado a 0..48): el primero con «cond» cierto hasta donde deja de serlo, menos uno.</summary>
    private static int Tramo(double[] arr, Func<double, bool> cond)
    {
        var i = 0;

        while (i < arr.Length && cond(arr[i]) && !(i > 49))
        {
            i++;
        }

        i--;
        return Math.Min(Math.Max(i, 0), arr.Length - 2);
    }

    /// <summary>pelsa: la intensidad del periodo p para la tasa 1/Tr.</summary>
    private static double Pelsa(Datos d, double[] nu, double tr, int p)
    {
        var t = 1 / tr;
        var i = Tramo(nu, v => v > t);
        var s = d.Sao[p];
        var m = (Math.Log10(s[i + 1]) - Math.Log10(s[i])) / (Math.Log10(nu[i + 1]) - Math.Log10(nu[i]));
        return Math.Pow(10, Math.Log10(s[i]) + (m * (Math.Log10(t) - Math.Log10(nu[i]))));
    }

    /// <summary>pelTr: el periodo de retorno de la intensidad a del periodo p.</summary>
    private static double PelTr(Datos d, double[] nu, double a, int p)
    {
        var s = d.Sao[p];
        var i = Tramo(s, v => v < a);
        var m = (Math.Log10(nu[i + 1]) - Math.Log10(nu[i])) / (Math.Log10(s[i + 1]) - Math.Log10(s[i]));
        return 1 / Math.Pow(10, Math.Log10(nu[i]) + (m * (Math.Log10(a) - Math.Log10(s[i]))));
    }

    // ------------------------------------------------------------------ 4. el periodo de retorno óptimo

    /// <summary>coeficienteOptimo: la intensidad de T = 0.15 s que minimiza el costo inicial más el valor presente de las pérdidas.</summary>
    private static double CoeficienteOptimo(Datos d, double[] nu)
    {
        var a = d.Sao[1];
        var tot = new double[a.Length];

        for (var k = 0; k < a.Length; k++)
        {
            var c = !(a[k] > 19.62) ? 1.0 : 1 + (0.019 * Math.Pow((a[k] - 19.62) / 19.62, 1.407));
            tot[k] = c + (c * (1 + 12) * nu[k] / 0.05);
        }

        var i0 = Math.Min(Math.Max(Array.IndexOf(tot, tot.Min()) - 2, 0), a.Length - 5);
        var x = Enumerable.Range(0, 5).Select(i => Math.Log10(a[i0 + i])).ToArray();
        var y = Enumerable.Range(0, 5).Select(i => Math.Log10(tot[i0 + i])).ToArray();

        // Polinomio de Newton por los 5 puntos (diferencias divididas), evaluado en 500 puntos del primero al último.
        var cf = (double[])y.Clone();

        for (var j = 1; j < 5; j++)
        {
            for (var i = 4; i >= j; i--)
            {
                cf[i] = (cf[i] - cf[i - 1]) / (x[i] - x[i - j]);
            }
        }

        double mejorX = x[0], mejorY = double.PositiveInfinity;
        const int n = 501;

        for (var k = 0; k < n - 1; k++)
        {
            var xv = x[0] + ((x[4] - x[0]) * k / (n - 2));
            var v = cf[4];

            for (var i = 3; i >= 0; i--)
            {
                v = (v * (xv - x[i])) + cf[i];
            }

            if (v < mejorY)
            {
                mejorY = v;
                mejorX = xv;
            }
        }

        return Math.Pow(10, mejorX);
    }

    // ------------------------------------------------------------------ 5. el espectro

    /// <summary>
    /// La respuesta de referencia de PRODISIS (obtenerEspectroReferencia): el periodo de retorno óptimo, a0r, c, la velocidad y el
    /// desplazamiento máximos, la zona sísmica y el espectro en roca. Null fuera de la malla de PRODISIS.
    /// </summary>
    public static RespuestaEnRoca? Referencia(double lon, double lat)
    {
        var d = _datos.Value;

        if (Nodo(d, lon, lat) is not { } n)
        {
            return null;
        }

        var nu1 = Tasas(d, n, 1);
        var aOpt = CoeficienteOptimo(d, nu1);
        var tr = PelTr(d, nu1, aOpt, 1);
        var sa = new double[d.NP];
        sa[0] = Pelsa(d, Tasas(d, n, 0), tr, 0);
        sa[1] = aOpt;

        for (var p = 2; p < d.NP; p++)
        {
            sa[p] = Pelsa(d, Tasas(d, n, p), tr, p);
        }

        var (v, dm) = Crisvel(d.Pers, sa);
        return new RespuestaEnRoca(lon, lat, sa[0], sa.Max(), tr, v, dm, ZonaSismica(sa[0]), d.Pers.Zip(sa).ToList(), true);
    }

    /// <summary>
    /// El espectro en roca para un periodo de retorno fijo (obtenerEspectroPeriodoRetornoFijo, sin óptimo): a0 (T = 0.01 s), c, la
    /// velocidad y el desplazamiento máximos y el espectro. Null fuera de la malla o con Tr ≤ 0.
    /// </summary>
    public static RespuestaEnRoca? PeriodoDeRetornoFijo(double lon, double lat, double tr)
    {
        var d = _datos.Value;

        if (!(tr > 0) || Nodo(d, lon, lat) is not { } n)
        {
            return null;
        }

        var sa = Enumerable.Range(0, d.NP).Select(p => Pelsa(d, Tasas(d, n, p), tr, p)).ToArray();
        var (v, dm) = Crisvel(d.Pers, sa);
        return new RespuestaEnRoca(lon, lat, sa[0], sa.Max(), tr, v, dm, ZonaSismica(sa[0]), d.Pers.Zip(sa).ToList(), false);
    }

    // ------------------------------------------------------------------ 6. velocidad y desplazamiento máximos (crisvel)

    private static (double Vmax, double Dmax) Crisvel(IReadOnlyList<double> periodos, IReadOnlyList<double> espectro)
    {
        var t = periodos.ToList();
        var sa = espectro.ToList();
        var n = t.Count;
        const double dt = 0.01;
        const int N = 2500;
        var a0 = sa[0];
        var tmax = a0 > 50 ? 5 + (15 * Math.Pow((a0 - 50) / 500, 0.2)) : 5;
        var d3 = sa[6] * t[6] * t[6] / 4 / Math.PI / Math.PI;
        var d5 = sa[7] * t[7] * t[7] / 4 / Math.PI / Math.PI;
        var dmax = d5 + ((tmax - 5) * (d5 - d3) / 2);
        t.Add(tmax);
        sa.Add(dmax * 4 * Math.PI * Math.PI / tmax / tmax);
        t.Reverse();
        sa.Reverse();
        var f = t.Select(x => 1 / x).ToList();
        var (xs, a) = Fintex(f, sa, n, dt, dt, N);

        // Como PRODISIS: todos a periodo menos el último, que se queda como frecuencia.
        for (var i = 0; i < N - 1; i++)
        {
            xs[i] = 1 / xs[i];
        }

        for (var i = 0; i < N; i++)
        {
            var w = 2 * Math.PI / xs[i];
            var h = 1 / (1 + Math.Pow(0.15 * xs[i], 4));
            h /= 1 + Math.Pow(1 / xs[i] / 16, 4);
            a[i] = h * (a[i] / w) * Math.Pow(1 + (0.05 * w * 30 * 0.3), 0.3);
        }

        var td = Tvcg(a, dt, N, 0, a0);
        var vel = new double[N];

        for (var i = 0; i < N; i++)
        {
            vel[i] = a[i] / (2 * Math.PI / xs[i]);
        }

        return (Tvcg(vel, dt, N, td, td), dmax);
    }

    /// <summary>fintex: remuestreo en f = x0, x0 + dx… (N puntos): lineal dentro, ·(f/f0)² abajo y ·(flast/f)² arriba.</summary>
    private static (double[] X, double[] Y) Fintex(List<double> x, List<double> y, int nlast, double x0, double dx, int n)
    {
        var xs = new double[n];
        var ys = new double[n];
        var j = 0;

        for (var i = 0; i < n; i++)
        {
            var xv = (i * dx) + x0;
            double yv;

            if (xv < x[0])
            {
                yv = y[0] * Math.Pow(xv / x[0], 2);
            }
            else if (xv < x[nlast])
            {
                while (!(xv < x[j]))
                {
                    j++;
                }

                yv = y[j - 1] + ((y[j] - y[j - 1]) * (xv - x[j - 1]) / (x[j] - x[j - 1]));
            }
            else
            {
                yv = y[nlast] * Math.Pow(x[nlast] / xv, 2);
            }

            xs[i] = xv;
            ys[i] = yv;
        }

        return (xs, ys);
    }

    /// <summary>El pico esperado (teoría de vibraciones aleatorias) con duración Td.</summary>
    private static double TvaMax(double td, double f, double m0)
    {
        var n = Math.Max(2 * f * td, 2);
        var r = Math.Sqrt(2 * Math.Log(n));
        return Math.Sqrt(m0 / td) * (r + (0.57721566490153 / r));
    }

    /// <summary>TVCG: con Td ≠ 0, el pico; con Td = 0, la duración cuyo pico es «objetivo» (secante, tolerancia 0.0005).</summary>
    private static double Tvcg(double[] a, double df, int n, double td, double objetivo)
    {
        var dw = df * 2 * Math.PI;
        double m0 = 0, m2 = 0;

        for (var j = 0; j < n; j++)
        {
            m0 += a[j] * a[j];
            var w = 2 * Math.PI * (j + 1) * df;
            m2 += w * w * a[j] * a[j];
        }

        m0 = m0 * dw / Math.PI;
        m2 = m2 * dw / Math.PI;
        var f = Math.Sqrt(m2 / m0) / 2 / Math.PI;

        if (td != 0)
        {
            return TvaMax(td, f, m0);
        }

        double lo = 1000.0, hi = 1.0;
        var y1 = TvaMax(lo, f, m0);
        var y2 = TvaMax(hi, f, m0);

        for (var k = 0; y1 < objetivo && k < 200; k++)
        {
            lo /= 2;
            y1 = TvaMax(lo, f, m0);
        }

        for (var k = 0; y2 > objetivo && k < 200; k++)
        {
            hi *= 2;
            y2 = TvaMax(hi, f, m0);
        }

        td = lo + ((objetivo - y1) * (hi - lo) / (y2 - y1));
        var y = TvaMax(td, f, m0);

        for (var k = 0; Math.Abs(objetivo - y) / objetivo > 0.0005 && k < 1000; k++)
        {
            if (y < objetivo)
            {
                (y2, hi) = (y, td);
            }
            else
            {
                (y1, lo) = (y, td);
            }

            td = lo + ((objetivo - y1) * (hi - lo) / (y2 - y1));
            y = TvaMax(td, f, m0);
        }

        return td;
    }

    // ------------------------------------------------------------------ 7. la zona sísmica

    /// <summary>evaluarZonaSismica: A (0 &lt; a0r &lt; 50), B (50 a 100), C (100 a 200), D (200 o más) cm/s²; vacía con a0r ≤ 0.</summary>
    public static string ZonaSismica(double a0r) =>
        a0r > 0 && a0r < 50 ? "A" : a0r >= 50 && a0r < 100 ? "B" : a0r >= 100 && a0r < 200 ? "C" : a0r >= 200 ? "D" : string.Empty;
}
