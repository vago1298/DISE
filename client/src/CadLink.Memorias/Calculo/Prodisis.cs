using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA RESPUESTA EN ROCA DE PRODISIS 4 (MDOC CFE 2015, SISMO) POR LONGITUD Y LATITUD
//
//  Lo que da PRODISIS 4 en «RESPUESTA EN ROCA» para un sitio: a0r, c, el periodo de retorno optimo Tr, la
//  velocidad y el desplazamiento maximos del terreno (v max, d max) y la zona sismica; y el espectro para un
//  periodo de retorno fijo (EPR). Sigue al pie de la letra METODO_PRODISIS.md del repositorio
//  Lance-885/MEMORIAS-DE-CALCULO (replica_prodisis.zip), con prodisis_a0r.py como referencia, paso por paso
//  (los numeros de cada paso son los de ese documento):
//
//    1. Datos: las mallas file001.bix … file008.bix de la instalacion de PRODISIS 4 (del instalador
//       ProdisisSETUP.msi), cifradas con DES (CBC, PKCS7; clave e IV = ASCII «Password»). Descifradas son
//       130 × 90 × 50 float32 en orden x (lon), y (lat), nivel: la probabilidad de excedencia en 50 años de
//       cada nivel de intensidad, en la malla lon0 = −118, lat0 = 14, cada 0.25°. El archivo p es el periodo
//       0.01, 0.15, 0.3, 0.5, 1, 2, 3 o 5 s. Los 50 niveles de cada periodo (cm/s²) van en el recurso
//       Sismo/prodisis-niveles.json (sao.json de la replica).
//    2. La curva de peligro del sitio: interpolacion bilineal en la celda; tasa anual ν = −ln(1 − P)/50.
//    3. pelsa (intensidad para 1/Tr) y pelTr (su inverso), interpolando log-log.
//    4. El periodo de retorno optimo: el minimo del costo total con la curva de T = 0.15 s (polinomio de
//       Newton por 5 puntos, 500 puntos).
//    5. El espectro de referencia (a0r = Sa a 0.01 s; c = el mayor Sa) y el de periodo de retorno fijo.
//    6. v max y d max (crisvel: vibraciones aleatorias).
//    7. La zona: A < 50 ≤ B < 100 ≤ C < 200 ≤ D (cm/s², con a0r).
//
//  Fuera de la malla no hay respuesta (null). El documento dice que fuera del poligono de Mexico PRODISIS da 0,
//  pero no dice como es ese poligono; file000.bix (130 × 90 × 4, con −9999 fuera del pais) tampoco se describe,
//  asi que no se usa: un punto en el mar dentro de la malla da lo que diga la malla.
//
//  LOS DATOS SON DE PRODISIS (CFE): CadLink no los trae. Los lee de la carpeta de datos (Carpeta(): la variable
//  CADLINK_PRODISIS, la carpeta Prodisis junto a CadLink, %LOCALAPPDATA%\CadLink\Prodisis, o la instalacion de
//  PRODISIS en Archivos de programa), con los .bix como los instala PRODISIS o ya descifrados (.bix.raw).
//  tools/prodisis/extraer_bix.py los saca del instalador.
//
//  Escrito para CadLink a partir de METODO_PRODISIS.md y prodisis_a0r.py (la replica del usuario).
// ============================================================================

/// <summary>
/// La respuesta en roca de un sitio, como la da PRODISIS 4. «A0r» y «C» en cm/s² (sin limitar); «A0rDeDiseno» y
/// «CDeDiseno», con los limites del espectro de diseño (32 a 490 y 80 a 1 225 cm/s²); «Tr», el periodo de retorno
/// optimo en años; «Vmax» en cm/s y «Dmax» en cm; «Periodos» y «Sa», el espectro en los 8 periodos de la malla.
/// </summary>
public sealed record RespuestaEnRoca(double Longitud, double Latitud, double A0r, double C, double Tr, double Vmax, double Dmax, string Zona,
    IReadOnlyList<double> Periodos, IReadOnlyList<double> Sa)
{
    public double A0rDeDiseno => Math.Clamp(A0r, 32, 490);

    public double CDeDiseno => Math.Clamp(C, 80, 1225);
}

/// <summary>El espectro para un periodo de retorno fijo (EPR): a0 y c en cm/s², v max en cm/s, d max en cm.</summary>
public sealed record EspectroDeRetorno(double Longitud, double Latitud, double Tr, double A0, double C, double Vmax, double Dmax,
    IReadOnlyList<double> Periodos, IReadOnlyList<double> Sa);

public sealed class Prodisis
{
    // 1. La malla.
    private const int Nx = 130;
    private const int Ny = 90;
    private const int Nt = 50;
    private const double Lon0 = -118.0;
    private const double Lat0 = 14.0;
    private const double Paso = 0.25;

    /// <summary>Los periodos de los 8 archivos, en s.</summary>
    public static readonly IReadOnlyList<double> PeriodosDeLaMalla = new[] { 0.01, 0.15, 0.3, 0.5, 1, 2, 3, 5 };

    private static readonly Lazy<double[][]> Niveles = new(LeerNiveles);

    // Por periodo: la probabilidad de excedencia en 50 años de cada nodo y nivel (x, y, nivel).
    private readonly float[][] _p;

    private Prodisis(float[][] p) => _p = p;

    /// <summary>De donde salieron los datos.</summary>
    public string Carpeta { get; private init; } = string.Empty;

    // ------------------------------------------------------------------ los datos

    private static double[][] LeerNiveles()
    {
        using var s = typeof(Prodisis).Assembly.GetManifestResourceStream("CadLink.Memorias.Sismo.prodisis-niveles.json")
                      ?? throw new InvalidOperationException("Falta el recurso de los niveles de PRODISIS.");
        using var doc = JsonDocument.Parse(s);
        return doc.RootElement.GetProperty("sao").EnumerateArray().Select(a => a.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToArray();
    }

    /// <summary>
    /// La carpeta con file001.bix … file008.bix (o .bix.raw), o null: la variable de entorno CADLINK_PRODISIS, la
    /// carpeta «Prodisis» junto a CadLink, %LOCALAPPDATA%\CadLink\Prodisis, o una carpeta de PRODISIS en Archivos de
    /// programa (hasta dos niveles adentro).
    /// </summary>
    public static string? BuscarCarpeta()
    {
        static bool Tiene(string? d) => d is not null && Directory.Exists(d)
            && Enumerable.Range(1, 8).All(p => File.Exists(Path.Combine(d, $"file00{p}.bix")) || File.Exists(Path.Combine(d, $"file00{p}.bix.raw")));

        var candidatas = new List<string?>
        {
            Environment.GetEnvironmentVariable("CADLINK_PRODISIS"),
            Path.Combine(AppContext.BaseDirectory, "Prodisis"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "Prodisis"),
        };

        foreach (var raiz in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) }
                     .Where(r => r.Length > 0 && Directory.Exists(r)).Distinct())
        {
            try
            {
                foreach (var d in Directory.EnumerateDirectories(raiz))
                {
                    if (Path.GetFileName(d).Contains("PRODISIS", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(d).Contains("CFE", StringComparison.OrdinalIgnoreCase))
                    {
                        candidatas.Add(d);
                        candidatas.AddRange(Directory.EnumerateDirectories(d));
                    }
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // Una carpeta que no se deja leer no es la de PRODISIS.
            }
        }

        return candidatas.FirstOrDefault(Tiene);
    }

    /// <summary>Lee las 8 mallas de la carpeta (los .bix cifrados como los instala PRODISIS, o ya descifrados: .bix.raw).</summary>
    public static Prodisis Abrir(string carpeta)
    {
        var p = new float[8][];

        for (var k = 0; k < 8; k++)
        {
            var raw = Path.Combine(carpeta, $"file00{k + 1}.bix.raw");
            var bytes = File.Exists(raw) ? File.ReadAllBytes(raw) : Descifrar(File.ReadAllBytes(Path.Combine(carpeta, $"file00{k + 1}.bix")));

            if (bytes.Length != Nx * Ny * Nt * 4)
            {
                throw new InvalidDataException($"file00{k + 1}.bix de {carpeta} no es una malla de PRODISIS 4 ({bytes.Length} bytes; se esperaban {Nx * Ny * Nt * 4}).");
            }

            p[k] = new float[Nx * Ny * Nt];
            Buffer.BlockCopy(bytes, 0, p[k], 0, bytes.Length);

            if (!BitConverter.IsLittleEndian)
            {
                throw new PlatformNotSupportedException("Las mallas de PRODISIS son float32 little-endian.");
            }
        }

        return new Prodisis(p) { Carpeta = carpeta };
    }

    /// <summary>1. Un .bix de PRODISIS descifrado: DES en CBC con PKCS7, clave = IV = ASCII «Password».</summary>
    public static byte[] Descifrar(byte[] cifrado)
    {
        using var des = DES.Create();
        des.Key = Encoding.ASCII.GetBytes("Password");
        des.IV = des.Key;
        des.Mode = CipherMode.CBC;
        des.Padding = PaddingMode.PKCS7;
        return des.DecryptCbc(cifrado, des.IV, PaddingMode.PKCS7);
    }

    // ------------------------------------------------------------------ 2. la curva de peligro del sitio

    private float G(int p, int iy, int ix, int k) => _p[p][((ix * Ny) + iy) * Nt + k];

    /// <summary>La tasa anual de excedencia de cada nivel del periodo p en el sitio, o null fuera de la malla.</summary>
    private double[]? Tasas(double lon, double lat, int p)
    {
        // Como prodisis_a0r.py: el redondeo de Python (al par) y un paso atras si cae a la derecha del punto (el piso).
        var ix = (int)Math.Round((lon - Lon0) / Paso, MidpointRounding.ToEven);
        ix -= Lon0 + ix * Paso > lon ? 1 : 0;
        var iy = (int)Math.Round((lat - Lat0) / Paso, MidpointRounding.ToEven);
        iy -= Lat0 + iy * Paso > lat ? 1 : 0;

        if (ix < 0 || iy < 0 || ix + 1 >= Nx || iy + 1 >= Ny)
        {
            return null;
        }

        var dx = (lon - Lon0 - ix * Paso) / Paso;
        var dy = (lat - Lat0 - iy * Paso) / Paso;

        if (dx < 0)
        {
            dx = 0;

            if (dy < 0)
            {
                dy = 0;
            }
        }

        var (a1, a2, a3, a4) = ((1 - dx) * (1 - dy), dx * (1 - dy), dy * (1 - dx), dx * dy);
        var res = new double[Nt];

        for (var k = 0; k < Nt; k++)
        {
            // Los float32 de la malla como los suma Python (en doble precision).
            var v = a1 * G(p, iy, ix, k) + a2 * G(p, iy, ix + 1, k) + a3 * G(p, iy + 1, ix, k) + a4 * G(p, iy + 1, ix + 1, k);
            v = Math.Min(v, 0.999999);
            res[k] = -Math.Log(1 - v) / 50;
        }

        return res;
    }

    // ------------------------------------------------------------------ 3. las interpolaciones log-log

    /// <summary>El tramo: el primer i donde ya no se cumple la condicion, menos uno, entre 0 y 48.</summary>
    private static int Tramo(IReadOnlyList<double> a, Func<double, bool> cumple)
    {
        var i = 0;

        while (i < a.Count && cumple(a[i]) && !(i > 49))
        {
            i++;
        }

        i--;
        return Math.Clamp(i, 0, 48);
    }

    /// <summary>La intensidad del periodo p para la tasa 1/Tr.</summary>
    private static double Pelsa(double[] nu, double tr, int p)
    {
        var sao = Niveles.Value[p];
        var t = 1 / tr;
        var i = Tramo(nu, v => v > t);
        var m = (Math.Log10(sao[i + 1]) - Math.Log10(sao[i])) / (Math.Log10(nu[i + 1]) - Math.Log10(nu[i]));
        return Math.Pow(10, Math.Log10(sao[i]) + m * (Math.Log10(t) - Math.Log10(nu[i])));
    }

    /// <summary>El periodo de retorno de la intensidad a en el periodo p.</summary>
    private static double PelTr(double[] nu, double a, int p)
    {
        var sao = Niveles.Value[p];
        var i = Tramo(sao, v => v < a);
        var m = (Math.Log10(nu[i + 1]) - Math.Log10(nu[i])) / (Math.Log10(sao[i + 1]) - Math.Log10(sao[i]));
        return 1 / Math.Pow(10, Math.Log10(nu[i]) + m * (Math.Log10(a) - Math.Log10(sao[i])));
    }

    // ------------------------------------------------------------------ 4. el periodo de retorno optimo

    /// <summary>El polinomio de Newton (diferencias divididas) por los puntos (x, y), evaluado en n − 1 puntos parejos del primero al ultimo.</summary>
    private static (double[] X, double[] Y) Newton(double[] x, double[] y, int n)
    {
        var c = (double[])y.Clone();
        var m = x.Length;

        for (var j = 1; j < m; j++)
        {
            for (var i = m - 1; i >= j; i--)
            {
                c[i] = (c[i] - c[i - 1]) / (x[i] - x[i - j]);
            }
        }

        var xs = new double[n - 1];
        var ys = new double[n - 1];

        for (var k = 0; k < n - 1; k++)
        {
            var xv = x[0] + (x[^1] - x[0]) * k / (n - 2);
            var v = c[^1];

            for (var i = m - 2; i >= 0; i--)
            {
                v = v * (xv - x[i]) + c[i];
            }

            xs[k] = xv;
            ys[k] = v;
        }

        return (xs, ys);
    }

    /// <summary>La intensidad optima (T = 0.15 s): el minimo del costo inicial mas el valor presente de las perdidas.</summary>
    private static double CoeficienteOptimo(double[] nu)
    {
        var a = Niveles.Value[1];
        var total = new double[Nt];

        for (var k = 0; k < Nt; k++)
        {
            var c = !(a[k] > 19.62) ? 1.0 : 1 + 0.019 * Math.Pow((a[k] - 19.62) / 19.62, 1.407);
            total[k] = c + c * (1 + 12) * nu[k] / 0.05;
        }

        // El minimo (el primero, como index(min) de Python) y dos puntos a cada lado (dentro de los 50).
        var i0 = Math.Clamp(Array.IndexOf(total, total.Min()) - 2, 0, Nt - 5);
        var (xs, ys) = Newton(Enumerable.Range(0, 5).Select(i => Math.Log10(a[i0 + i])).ToArray(),
            Enumerable.Range(0, 5).Select(i => Math.Log10(total[i0 + i])).ToArray(), 501);
        return Math.Pow(10, xs[Array.IndexOf(ys, ys.Min())]);
    }

    // ------------------------------------------------------------------ 5. los espectros

    /// <summary>La respuesta en roca del sitio (el espectro de referencia, ER), o null fuera de la malla.</summary>
    public RespuestaEnRoca? Referencia(double lon, double lat)
    {
        if (Tasas(lon, lat, 1) is not { } nu1)
        {
            return null;
        }

        var c = CoeficienteOptimo(nu1);
        var tr = PelTr(nu1, c, 1);
        var sa = new double[8];
        sa[0] = Pelsa(Tasas(lon, lat, 0)!, tr, 0);
        sa[1] = c;

        for (var p = 2; p < 8; p++)
        {
            sa[p] = Pelsa(Tasas(lon, lat, p)!, tr, p);
        }

        var (v, d) = Crisvel(PeriodosDeLaMalla, sa);
        return new RespuestaEnRoca(lon, lat, sa[0], sa.Max(), tr, v, d, Zona(sa[0]), PeriodosDeLaMalla, sa);
    }

    /// <summary>El espectro para un periodo de retorno fijo (EPR): Sa en los 8 periodos para 1/Tr, o null fuera de la malla.</summary>
    public EspectroDeRetorno? PeriodoFijo(double lon, double lat, double tr)
    {
        if (!(tr > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(tr), "El periodo de retorno es de más de 0 años.");
        }

        var sa = new double[8];

        for (var p = 0; p < 8; p++)
        {
            if (Tasas(lon, lat, p) is not { } nu)
            {
                return null;
            }

            sa[p] = Pelsa(nu, tr, p);
        }

        var (v, d) = Crisvel(PeriodosDeLaMalla, sa);
        return new EspectroDeRetorno(lon, lat, tr, sa[0], sa.Max(), v, d, PeriodosDeLaMalla, sa);
    }

    // ------------------------------------------------------------------ 6. velocidad y desplazamiento maximos (crisvel)

    /// <summary>fintex: el espectro en frecuencia remuestreado cada dx desde x0 (N puntos).</summary>
    private static (double[] X, double[] Y) Fintex(IReadOnlyList<double> x, IReadOnlyList<double> y, int nlast, double x0, double dx, int n)
    {
        var xs = new double[n];
        var ys = new double[n];
        var j = 0;

        for (var i = 0; i < n; i++)
        {
            var xv = i * dx + x0;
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

                yv = y[j - 1] + (y[j] - y[j - 1]) * (xv - x[j - 1]) / (x[j] - x[j - 1]);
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

    private static double Pico(double td, double f, double m0)
    {
        var n = Math.Max(2 * f * td, 2);
        var r = Math.Sqrt(2 * Math.Log(n));
        return Math.Sqrt(m0 / td) * (r + 0.57721566490153 / r);
    }

    /// <summary>TVCG: con td ≠ 0, el pico para esa duracion; con td = 0, la duracion cuyo pico es «objetivo» (secante).</summary>
    private static double Tvcg(double[] a, double df, int n, double td, double objetivo)
    {
        var dw = df * 2 * Math.PI;
        double m0 = 0, m2 = 0;

        for (var j = 0; j < n; j++)
        {
            m0 += a[j] * a[j];
            m2 += Math.Pow(2 * Math.PI * (j + 1) * df, 2) * a[j] * a[j];
        }

        m0 = m0 * dw / Math.PI;
        m2 = m2 * dw / Math.PI;
        var f = Math.Sqrt(m2 / m0) / 2 / Math.PI;

        if (td != 0)
        {
            return Pico(td, f, m0);
        }

        double lo = 1000.0, hi = 1.0;
        var y1 = Pico(lo, f, m0);
        var y2 = Pico(hi, f, m0);

        while (y1 < objetivo)
        {
            lo /= 2;
            y1 = Pico(lo, f, m0);
        }

        while (y2 > objetivo)
        {
            hi *= 2;
            y2 = Pico(hi, f, m0);
        }

        td = lo + (objetivo - y1) * (hi - lo) / (y2 - y1);
        var y = Pico(td, f, m0);

        for (var vueltas = 0; Math.Abs(objetivo - y) / objetivo > 0.0005 && vueltas < 10_000; vueltas++)
        {
            if (y < objetivo)
            {
                (y2, hi) = (y, td);
            }
            else
            {
                (y1, lo) = (y, td);
            }

            td = lo + (objetivo - y1) * (hi - lo) / (y2 - y1);
            y = Pico(td, f, m0);
        }

        return td;
    }

    /// <summary>crisvel: la velocidad maxima (cm/s) y el desplazamiento maximo (cm) del terreno con el espectro Sa(T).</summary>
    private static (double Vmax, double Dmax) Crisvel(IReadOnlyList<double> periodos, IReadOnlyList<double> espectro)
    {
        var t = periodos.ToList();
        var sa = espectro.ToList();
        var n = t.Count;
        const double dt = 0.01;
        const int N = 2500;
        var a0 = sa[0];
        var tmax = a0 > 50 ? 5 + 15 * Math.Pow((a0 - 50) / 500, 0.2) : 5;
        var d3 = sa[6] * t[6] * t[6] / 4 / Math.PI / Math.PI;
        var d5 = sa[7] * t[7] * t[7] / 4 / Math.PI / Math.PI;
        var dmax = d5 + (tmax - 5) * (d5 - d3) / 2;
        t.Add(tmax);
        sa.Add(dmax * 4 * Math.PI * Math.PI / tmax / tmax);
        t.Reverse();
        sa.Reverse();
        var f = t.Select(x => 1 / x).ToList();
        var (x, a) = Fintex(f, sa, n, dt, dt, N);

        // Como PRODISIS: todos a periodo menos el ultimo, que se queda como frecuencia.
        for (var i = 0; i < N - 1; i++)
        {
            x[i] = 1 / x[i];
        }

        for (var i = 0; i < N; i++)
        {
            var w = 2 * Math.PI / x[i];
            var h = 1 / (1 + Math.Pow(0.15 * x[i], 4));
            h /= 1 + Math.Pow(1 / x[i] / 16, 4);
            a[i] = h * (a[i] / w) * Math.Pow(1 + 0.05 * w * 30 * 0.3, 0.3);
        }

        var td = Tvcg(a, dt, N, 0, a0);
        var v = new double[N];

        for (var i = 0; i < N; i++)
        {
            v[i] = a[i] / (2 * Math.PI / x[i]);
        }

        return (Tvcg(v, dt, N, td, td), dmax);
    }

    // ------------------------------------------------------------------ 7. la zona

    /// <summary>La zona sismica por la a0r (evaluarZonaSismica): A, B, C, D, o vacio con a0r ≤ 0.</summary>
    public static string Zona(double a0r) => a0r > 0 && a0r < 50 ? "A" : a0r >= 50 && a0r < 100 ? "B" : a0r >= 100 && a0r < 200 ? "C" : a0r >= 200 ? "D" : string.Empty;
}
