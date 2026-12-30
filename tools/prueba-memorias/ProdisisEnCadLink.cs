using System.Globalization;
using CadLink.Memorias.Calculo;

namespace CadLink.Pruebas;

// ============================================================================
//  LA RESPUESTA EN ROCA DE PRODISIS 4 EN CADLINK (Calculo/Prodisis.cs), parte de la seccion [25]
//
//  Con las mallas de PRODISIS (file001..008.bix; Prodisis.BuscarCarpeta: la variable CADLINK_PRODISIS o la
//  carpeta de datos). Sin ellas no se prueba (lo dice): no van en el repositorio.
//    - lon −96.7242, lat 17.0646 da lo que da PRODISIS: a0r = 220.59 cm/s², c = 614.9 cm/s², Tr = 345.2 años,
//      v = 23 cm/s, d = 44 cm, zona D; con Tr = 100 años: a0 = 128.58, c = 353.17 cm/s², v = 14 cm/s, d = 23 cm;
//    - y lo mismo que la replica prodisis_a0r.py, con todas sus cifras, en seis sitios (de la zona A a la D) y
//      tres periodos de retorno;
//    - la captura de PRODISIS del libro de sismo (lon −96.7277, lat 17.0828: a0r 217.43, Tr 345.78, zona D);
//    - fuera de la malla no hay respuesta; el .bix cifrado y el .raw dan lo mismo.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaProdisis
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string F(double x, int d) => x.ToString("F" + d.ToString(Inv), Inv);

    private static bool Cerca(double a, double b) => Math.Abs(a - b) <= 1e-9 * Math.Max(1, Math.Abs(b));

    public static void Todo(Action<string, bool, string> check)
    {
        var carpeta = Prodisis.BuscarCarpeta();

        if (carpeta is null)
        {
            Console.WriteLine("        (sin las mallas de PRODISIS: CADLINK_PRODISIS no apunta a file001..008.bix; PRODISIS no se prueba aquí)");
            return;
        }

        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var p = Prodisis.Abrir(carpeta);
        var abrir = reloj.Elapsed.TotalMilliseconds;
        reloj.Restart();
        var r = p.Referencia(-96.7242, 17.0646)!;
        var calcular = reloj.Elapsed.TotalMilliseconds;
        check("PRODISIS en lon −96.7242, lat 17.0646 (como lo muestra PRODISIS): a0r = 220.59 cm/s², c = 614.9 cm/s², Tr = 345.2 años, v = 23 cm/s, d = 44 cm, zona D",
            F(r.A0r, 2) == "220.59" && F(r.C, 1) == "614.9" && F(r.Tr, 1) == "345.2" && F(r.Vmax, 0) == "23" && F(r.Dmax, 0) == "44" && r.Zona == "D",
            $"a0r {r.A0r:F4} · c {r.C:F4} · Tr {r.Tr:F4} · v {r.Vmax:F4} · d {r.Dmax:F4} · {r.Zona}");
        var e = p.PeriodoFijo(-96.7242, 17.0646, 100)!;
        check("PRODISIS, el mismo sitio con Tr = 100 años: a0 = 128.58 cm/s², c = 353.17 cm/s², v = 14 cm/s, d = 23 cm",
            F(e.A0, 2) == "128.58" && F(e.C, 2) == "353.17" && F(e.Vmax, 0) == "14" && F(e.Dmax, 0) == "23",
            $"a0 {e.A0:F4} · c {e.C:F4} · v {e.Vmax:F4} · d {e.Dmax:F4}");
        Console.WriteLine($"        (abrir las 8 mallas: {abrir:0} ms; la respuesta de un sitio: {calcular:0.0} ms; datos de {carpeta})");

        // Lo que da la replica (prodisis_a0r.py) con todas sus cifras: a0, c, Tr, v, d, zona.
        var replica = new (double Lon, double Lat, double A0, double C, double Tr, double V, double D, string Zona)[]
        {
            (-96.7242, 17.0646, 220.5875127530962, 614.9085885820382, 345.2090884352447, 22.938285509525915, 43.86562932556652, "D"),
            (-99.9, 16.85, 530.347447326612, 1118.653088528172, 162.71759683540807, 52.20626916004218, 82.22130597383767, "D"),
            (-99.133, 19.433, 102.88409228348995, 322.49728315064385, 467.1666988479667, 11.270051962775248, 18.774897768806635, "C"),
            (-100.3, 25.667, 44.98138233039604, 110.93624343568992, 2263.322425704257, 3.8932896282592426, 1.3840026367324898, "A"),
            (-89.617, 20.967, 17.682149885085344, 56.22001289529406, 18495.23820697417, 3.5243829231483232, 5.265312124674548, "A"),
            (-117.033, 32.533, 179.38619730475608, 433.29758457981495, 463.79448074153146, 23.560321803475553, 33.09501864284591, "C"),
        };
        var mal = new List<string>();

        foreach (var x in replica)
        {
            var y = p.Referencia(x.Lon, x.Lat);

            if (y is null || !Cerca(y.A0r, x.A0) || !Cerca(y.C, x.C) || !Cerca(y.Tr, x.Tr) || !Cerca(y.Vmax, x.V) || !Cerca(y.Dmax, x.D) || y.Zona != x.Zona)
            {
                mal.Add($"({x.Lon}, {x.Lat}): {y?.A0r:R} {y?.C:R} {y?.Tr:R} {y?.Vmax:R} {y?.Dmax:R} {y?.Zona}");
            }
        }

        foreach (var (tr, a0, c, v, d) in new[] { (100.0, 128.57940950788816, 353.1677884854045, 13.558463877854694, 22.717673443788616),
                     (250.0, 193.2433609306852, 535.3249055004075, 20.179647175189295, 37.51196671479158), (500.0, 255.18036893479572, 717.4503835887631, 26.40997129202565, 51.996358003176) })
        {
            var y = p.PeriodoFijo(-96.7242, 17.0646, tr);

            if (y is null || !Cerca(y.A0, a0) || !Cerca(y.C, c) || !Cerca(y.Vmax, v) || !Cerca(y.Dmax, d))
            {
                mal.Add($"Tr {tr}: {y?.A0:R} {y?.C:R} {y?.Vmax:R} {y?.Dmax:R}");
            }
        }

        check("y lo mismo que la réplica (prodisis_a0r.py) con todas sus cifras (1e-9) en seis sitios de las zonas A a D (Oaxaca, Acapulco, CDMX, Monterrey, Mérida, Tijuana) y con Tr = 100, 250 y 500 años",
            mal.Count == 0, string.Join("; ", mal));

        var cap = p.Referencia(-96.7277, 17.0828)!;
        check("la captura de PRODISIS del libro de sismo (lon −96.7277, lat 17.0828): a0r = 217.43 cm/s², Tr = 345.8 años, v = 23 cm/s, d = 43 cm, zona D (la captura dice c = 610.02; aquí 610.01)",
            F(cap.A0r, 2) == "217.43" && F(cap.Tr, 1) == "345.8" && F(cap.Vmax, 0) == "23" && F(cap.Dmax, 0) == "43" && cap.Zona == "D" && Math.Abs(cap.C - 610.02) < 0.02,
            $"a0r {cap.A0r:F3} · c {cap.C:F3} · Tr {cap.Tr:F3} · v {cap.Vmax:F2} · d {cap.Dmax:F2}");
        check("los límites del espectro de diseño: a0r entre 32 y 490 cm/s², c entre 80 y 1 225 (Mérida: 17.68 → 32; Acapulco: 530.35 → 490)",
            p.Referencia(-89.617, 20.967)!.A0rDeDiseno == 32 && p.Referencia(-99.9, 16.85)!.A0rDeDiseno == 490 && Math.Abs(p.Referencia(-99.9, 16.85)!.CDeDiseno - 1118.653) < 0.001, "");
        check("fuera de la malla (lon −120 o lat 40) no hay respuesta, sin error", p.Referencia(-120, 20) is null && p.Referencia(-100, 40) is null && p.PeriodoFijo(-120, 20, 100) is null, "");
        check("la zona por la a0r: 49.9 A, 50 B, 199.9 C, 200 D", Prodisis.Zona(49.9) == "A" && Prodisis.Zona(50) == "B" && Prodisis.Zona(199.9) == "C" && Prodisis.Zona(200) == "D", "");

        // El .bix como lo instala PRODISIS (cifrado) y el ya descifrado dan la misma malla.
        var bix = Path.Combine(carpeta, "file001.bix");
        var raw = Path.Combine(carpeta, "file001.bix.raw");

        if (File.Exists(bix) && File.Exists(raw))
        {
            check("descifrar file001.bix (DES, clave «Password») da lo mismo que el .raw: 2 340 000 bytes, 130 × 90 × 50 float32",
                Prodisis.Descifrar(File.ReadAllBytes(bix)).AsSpan().SequenceEqual(File.ReadAllBytes(raw)) && new FileInfo(raw).Length == 2_340_000, "");
        }

        // Una carpeta con solo los .bix cifrados (como los instala PRODISIS): CadLink los descifra al abrir.
        if (Enumerable.Range(1, 8).All(k => File.Exists(Path.Combine(carpeta, $"file00{k}.bix"))))
        {
            var solo = Path.Combine(Path.GetTempPath(), "prueba-memorias", "prodisis-cifrados");
            Directory.CreateDirectory(solo);

            for (var k = 1; k <= 8; k++)
            {
                File.Copy(Path.Combine(carpeta, $"file00{k}.bix"), Path.Combine(solo, $"file00{k}.bix"), overwrite: true);
                File.Delete(Path.Combine(solo, $"file00{k}.bix.raw"));
            }

            var c = Prodisis.Abrir(solo).Referencia(-96.7242, 17.0646);
            check("con solo los .bix cifrados (como los instala PRODISIS) da lo mismo: CadLink los descifra al abrirlos",
                c is not null && c.A0r == r.A0r && c.Tr == r.Tr && c.Vmax == r.Vmax, c is null ? "sin respuesta" : $"{c.A0r:R}");
        }
    }
}
