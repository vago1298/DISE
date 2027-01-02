using System.Globalization;
using CadLink.Memorias.Sismo;

// ============================================================================
//  [27] LA RESPUESTA EN ROCA DE PRODISIS 4 (Sismo/Prodisis.cs)
//
//  El punto que dio el usuario, con lo que enseña PRODISIS (redondeado como él) y con lo que da prodisis_a0r.py (la
//  réplica en Python de PRODISIS, que no está en el repositorio: sus números quedaron aquí), y siete ciudades más
//  contra prodisis_a0r.py (respuesta de referencia y Tr = 475 años), con los mismos datos (Sismo/prodisis-peligro.bin).
// ============================================================================

internal static class PruebaProdisis
{
    // Ciudad, lon, lat; de referencia: a0r, c, Tr, v, d, zona; con Tr = 475 años: a0, c, v, d (prodisis_a0r.py).
    private static readonly (string N, double Lon, double Lat, double A0, double C, double Tr, double V, double D, string Z, double A0f, double Cf, double Vf, double Df)[] Ciudades =
    {
        ("Acapulco", -99.9, 16.85, 530.347447326612, 1118.653088528172, 162.71759683540807, 52.20626916004218, 82.22130597383767, "D", 854.489789293109, 1818.3039344074468, 83.24164278943698, 150.1240643418822),
        ("CDMX", -99.133, 19.433, 102.88409228348995, 322.49728315064385, 467.1666988479667, 11.270051962775248, 18.774897768806635, "C", 103.76645501092347, 325.2400786014802, 11.358323210328242, 18.919807806567995),
        ("Guadalajara", -103.35, 20.667, 101.54778501671208, 255.88476682871595, 598.3335450972869, 13.304622439023923, 25.831113326388618, "C", 90.5998930849591, 227.22807722510854, 12.032715885258025, 23.077280628509733),
        ("Monterrey", -100.3, 25.667, 44.98138233039604, 110.93624343568992, 2263.322425704257, 3.8932896282592426, 1.3840026367324898, "A", 21.536638355485223, 52.35436063382564, 2.001708144770391, 0.9310559310646455),
        ("Oaxaca", -96.717, 17.05, 222.93780722980384, 618.6070031523069, 345.03580608528137, 23.187477630690253, 44.325938897633804, "D", 252.86415512833733, 706.7888222594455, 26.193993925050652, 51.363887541003834),
        ("Mérida", -89.617, 20.967, 17.682149885085344, 56.22001289529406, 18495.23820697417, 3.5243829231483232, 5.265312124674548, "A", 6.88308485345095, 17.419942323058855, 1.2610812301986356, 1.6251964024227703),
        ("Tijuana", -117.033, 32.533, 179.38619730475608, 433.29758457981495, 463.79448074153146, 23.560321803475553, 33.09501864284591, "C", 181.15190961869305, 437.6157528009588, 23.7760249804658, 33.49113770820145),
    };

    private static string N(double x, string f = "0.00") => x.ToString(f, CultureInfo.InvariantCulture);

    private static bool Cerca(double a, double b, double rel = 1e-6) => Math.Abs(a - b) <= rel * Math.Max(1, Math.Abs(b));

    public static void Todo(Action<string, bool, string> check)
    {
        // El punto del usuario: lo que enseña PRODISIS 4.
        var r = Prodisis.Referencia(-96.7242, 17.0646);
        check($"lon −96.7242, lat 17.0646: a0r = {N(r?.A0r ?? 0)} cm/s², c = {N(r?.C ?? 0, "0.0")} cm/s², Tr = {N(r?.Tr ?? 0, "0.0")} años, v = {N(r?.VelocidadMaxima ?? 0, "0")} cm/s, " +
              $"d = {N(r?.DesplazamientoMaximo ?? 0, "0")} cm, zona {r?.Zona} (PRODISIS: 220.59, 614.9, 345.2, 23, 44, D)",
            r is not null && N(r.A0r) == "220.59" && N(r.C, "0.0") == "614.9" && N(r.Tr, "0.0") == "345.2" && N(r.VelocidadMaxima, "0") == "23"
            && N(r.DesplazamientoMaximo, "0") == "44" && r.Zona == "D" && r.EsOptimo, string.Empty);
        check("y con todas sus cifras es lo de prodisis_a0r.py (220.5875127530962, 614.9085885820382, 345.2090884352447, 22.938285509525915, 43.86562932556652)",
            r is not null && Cerca(r.A0r, 220.5875127530962) && Cerca(r.C, 614.9085885820382) && Cerca(r.Tr, 345.2090884352447)
            && Cerca(r.VelocidadMaxima, 22.938285509525915) && Cerca(r.DesplazamientoMaximo, 43.86562932556652), r?.ToString() ?? "null");
        check($"el espectro de referencia: los 8 periodos de PRODISIS (0.01 a 5 s), a0r en 0.01 s, c el mayor ({string.Join(" · ", r?.Espectro.Select(e => $"{N(e.T)} s {N(e.Sa, "0.0")}") ?? Array.Empty<string>())})",
            r is not null && r.Espectro.Select(e => e.T).SequenceEqual(new[] { 0.01, 0.15, 0.3, 0.5, 1, 2, 3, 5 }) && r.Espectro[0].Sa == r.A0r && r.Espectro.Max(e => e.Sa) == r.C
            && r.A0rDeDiseno == r.A0r && r.CDeDiseno == r.C, string.Empty);

        var f = Prodisis.PeriodoDeRetornoFijo(-96.7242, 17.0646, 100);
        check($"Tr = 100 años: a0 = {N(f?.A0r ?? 0)} cm/s², c = {N(f?.C ?? 0)} cm/s², v = {N(f?.VelocidadMaxima ?? 0, "0")} cm/s, d = {N(f?.DesplazamientoMaximo ?? 0, "0")} cm (PRODISIS: 128.58, 353.17, 14, 23)",
            f is not null && N(f.A0r) == "128.58" && N(f.C) == "353.17" && N(f.VelocidadMaxima, "0") == "14" && N(f.DesplazamientoMaximo, "0") == "23" && f.Tr == 100 && !f.EsOptimo
            && Cerca(f.A0r, 128.57940950788816) && Cerca(f.C, 353.1677884854045) && Cerca(f.VelocidadMaxima, 13.558463877854694) && Cerca(f.DesplazamientoMaximo, 22.717673443788616),
            f?.ToString() ?? "null");

        foreach (var c in Ciudades)
        {
            var a = Prodisis.Referencia(c.Lon, c.Lat);
            var b = Prodisis.PeriodoDeRetornoFijo(c.Lon, c.Lat, 475);
            check($"{c.N} ({c.Lon}, {c.Lat}): a0r = {N(a?.A0r ?? 0, "0.0")} cm/s², Tr = {N(a?.Tr ?? 0, "0")} años, zona {a?.Zona}; con Tr = 475 años a0 = {N(b?.A0r ?? 0, "0.0")}: igual que prodisis_a0r.py",
                a is not null && b is not null && Cerca(a.A0r, c.A0) && Cerca(a.C, c.C) && Cerca(a.Tr, c.Tr) && Cerca(a.VelocidadMaxima, c.V) && Cerca(a.DesplazamientoMaximo, c.D)
                && a.Zona == c.Z && Cerca(b.A0r, c.A0f) && Cerca(b.C, c.Cf) && Cerca(b.VelocidadMaxima, c.Vf) && Cerca(b.DesplazamientoMaximo, c.Df),
                $"{a} / {b}");
        }

        // Los límites del espectro de diseño y fuera de la malla.
        var aca = Prodisis.Referencia(-99.9, 16.85)!;
        var mer = Prodisis.Referencia(-89.617, 20.967)!;
        check($"para el espectro de diseño a0r va de 32 a 490 y c de 80 a 1 225 cm/s² (Acapulco {N(aca.A0rDeDiseno, "0")} / {N(aca.CDeDiseno, "0")}, Mérida {N(mer.A0rDeDiseno, "0")} / {N(mer.CDeDiseno, "0")})",
            aca.A0rDeDiseno == 490 && aca.CDeDiseno == 1118.653088528172 && mer.A0rDeDiseno == 32 && mer.CDeDiseno == 80, string.Empty);
        check("fuera de la malla de PRODISIS (Madrid, el Pacífico al sur de los 14°) no hay resultado, y con Tr ≤ 0 tampoco",
            Prodisis.Referencia(-3.7, 40.4) is null && Prodisis.Referencia(-99.9, 13.5) is null && Prodisis.PeriodoDeRetornoFijo(-96.7, 17.06, 0) is null
            && !Prodisis.EnLaMalla(-130, 20) && Prodisis.EnLaMalla(-96.7242, 17.0646), string.Empty);
        check("la zona sísmica por a0r (tabla 1.3 del MDOC: A < 50, B 50–100, C 100–200, D ≥ 200 cm/s²)",
            Prodisis.ZonaSismica(49.9) == "A" && Prodisis.ZonaSismica(50) == "B" && Prodisis.ZonaSismica(100) == "C" && Prodisis.ZonaSismica(200) == "D" && Prodisis.ZonaSismica(0) == "",
            string.Empty);
    }
}
