using System.Globalization;
using System.IO.Compression;
using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas;

// ============================================================================
//  [8] LOS LIBROS DE LA EMPRESA CON LAS NTC 2023
//
//  El usuario pidió «toma todo de las NTC 2023, lo del As min igual»: los libros de concreto,
//  mampostería y cimentación de Plantillas/Hojas se corrigieron (tools/ntc2023_*.py) donde
//  calculaban con otra edición o sin base en la norma. Aquí se fija cada corrección con el
//  ejemplo que trae el libro, calculado a mano con la fórmula de la NTC 2023 (la cuenta va en el
//  rótulo de cada comprobación), para que una edición posterior del libro no la deshaga sin que se
//  note.
//
//  Los valores son los que calcula CadLink (LibroCalculo.Valor), salvo en Rev. Muros.Mampo, que es
//  enorme (casi un millón de fórmulas): ahí se leen los resultados guardados, que son los de CadLink
//  (la sección 5 comprueba que CadLink da lo mismo que lo guardado).
// ============================================================================

internal static class PruebaNtc2023
{
    public static void Todo(string carpetaHojas, Action<string, bool, string> check)
    {
        Trabes(carpetaHojas, check);
        Losas(carpetaHojas, check);
        EscaleraYZapata(carpetaHojas, check);
        Castillos(carpetaHojas, check);
        MurosDeMamposteria(carpetaHojas, check);
        ElNumero2(carpetaHojas, check);
        LaJuntaYLaFluencia(carpetaHojas, check);
        LasMacros(carpetaHojas, check);
    }

    private static double N(LibroCalculo l, string hoja, int fila, int columna) => l.Valor(hoja, fila, columna) is double v ? v : double.NaN;

    private static string S(LibroCalculo l, string hoja, int fila, int columna) =>
        Convert.ToString(l.Valor(hoja, fila, columna), CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool Cerca(double a, double b, double tolerancia) => Math.Abs(a - b) <= tolerancia;

    private static bool Relativo(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(1, Math.Abs(b));

    private static byte[] LeerParte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var e = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        e.CopyTo(ms);
        return ms.ToArray();
    }

    // ------------------------------------------------------------------------------------

    /// <summary>TRABES (b 25, h 50, f'c 250, fy 4 200, L 8 m, columnas de 25 cm).</summary>
    private static void Trabes(string carpeta, Action<string, bool, string> check)
    {
        var tr = LibroCalculo.Abrir(Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"));
        const string h = "TRABE";
        double T(int f, int c) => N(tr, h, f, c);

        check("TRABES: As,mín = máx(0.8√f'c, 14)/fy·b·d = 14/4 200·25·45.595 = 3.80 cm² (NTC-Concreto 2023, 6.3.5.1.2; era el 0.7√f'c de 2017)",
            Cerca(T(55, 6), 3.79958, 1e-4), $"{T(55, 6)}");
        check("TRABES: As,máx con εt ≥ εty + 0.003 y εty = 0.002 en Grado 42 (3.8.2.4: c/d = 0.375)",
            Cerca(T(57, 6), 18.38303, 1e-4), $"{T(57, 6)}");
        check("TRABES: Es = 2×10⁶ kg/cm² (2.4.2.2.2)", T(14, 6) == 2_000_000, $"{T(14, 6)}");
        check("TRABES: Ldh del #5 con ψr = 1.0 (la tabla 14.4.3.2 no tiene el 1.6) = 31.68 cm",
            Cerca(T(63, 24), 31.6765, 1e-3), $"{T(63, 24)}");
        check("TRABES: VcR, el mayor de las ecs. 5.5.3.1.1 a y b (aquí la a) = 6 758.6 kg",
            Cerca(T(90, 24), 6758.627, 0.01), $"{T(90, 24)}");
        check("TRABES: momento de agrietamiento con ff = 1.4√f'c (13.2.1 y 2.2.7.3) = 2.306 t·m",
            Cerca(T(115, 6), 2.305827, 1e-5), $"{T(115, 6)}");
        check("TRABES: deflexiones con el claro libre (6.3.2.1): Δ total 5.208 cm, Δ admisible 3.729 cm",
            Cerca(T(154, 6), 5.207877, 1e-4) && Cerca(T(156, 6), 3.729167, 1e-5), $"{T(154, 6)} / {T(156, 6)}");
        check("TRABES: las corridas inferiores no bajan de 1/4 del acero positivo colocado (6.3.7.3.10.2)",
            S(tr, h, 70, 13) == "<=OK (≥ As.centro/4)", S(tr, h, 70, 13));

        // Con otro acero cambia todo lo que depende de fy: c/d máx = 0.003/(0.006 + fy/Es) y ψg = 1.15.
        tr.Escribir(h, 12, 6, "5600", out _);
        check("TRABES: con fy = 5 600, As,máx con c/d = 0.341 y Ld con ψg = 1.15 (tabla 14.4.2.6)",
            Cerca(T(57, 6), 12.53388, 1e-4) && Cerca(T(58, 24), 127.5594, 1e-3), $"{T(57, 6)} / {T(58, 24)}");
    }

    /// <summary>LOSA MACIZA (tableros de PB) y LOSA DE CIMENTACION, con los datos de sus ejemplos.</summary>
    private static void Losas(string carpeta, Action<string, bool, string> check)
    {
        var lm = LibroCalculo.Abrir(Path.Combine(carpeta, "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm"));
        const string t1 = "L. ENTREPISO (TABLERO 1 PB)";
        const string t2 = "L. ENTREPISO (TABLERO 2 PB)";

        check("LOSA MACIZA: el lecho largo va encima del corto: d − db = 9.05 cm (MR del negativo largo del tablero 1 = 979.32 kg·m/m)",
            Cerca(N(lm, t1, 135, 3), 979.3239, 0.01), $"{N(lm, t1, 135, 3)}");
        check("LOSA MACIZA: con ese d el negativo largo del tablero 2 va a 16 cm", N(lm, t2, 133, 3) == 16, $"{N(lm, t2, 133, 3)}");
        check("LOSA MACIZA: c/d ≤ 0.375 con Grado 42 (3.8.2.4): tablero 1, c/d = 0.2027", Cerca(N(lm, t1, 137, 3), 0.20269, 1e-4), $"{N(lm, t1, 137, 3)}");
        check("LOSA MACIZA: cortante a d del paño por área tributaria, sin la expresión de 2004 (tablero 1, Vu = 1 653.3 kg/m)",
            Cerca(N(lm, t1, 179, 3), 1653.3004, 0.01), $"{N(lm, t1, 179, 3)}");
        check("LOSA MACIZA: refuerzo de las esquinas exteriores (6.7.7.3): tablero 2 #3 @ 20 cm CUMPLE; el 1, sin esquinas exteriores, N/A",
            N(lm, t2, 171, 3) == 20 && S(lm, t2, 172, 4) == "CUMPLE" && S(lm, t1, 172, 4) == "N/A",
            $"{N(lm, t2, 171, 3)} · {S(lm, t2, 172, 4)} · {S(lm, t1, 172, 4)}");

        var lc = LibroCalculo.Abrir(Path.Combine(carpeta, "LOSA DE CIMENTACION NTC2023.xlsm"));
        check("LOSA DE CIMENTACION: cortante a d del paño, sin la expresión de 2004 = 7.940 t/m", Cerca(N(lc, "CALCULO", 165, 3), 7.93959, 1e-4),
            $"{N(lc, "CALCULO", 165, 3)}");
        check("LOSA DE CIMENTACION: el tercio medio se revisa también con la carga vertical por 0.9 (NTC-Cimentaciones 3.3.2 b) = 0.732",
            Cerca(N(lc, "CALCULO", 70, 3), 0.73205, 1e-4), $"{N(lc, "CALCULO", 70, 3)}");
        check("LOSA DE CIMENTACION: revisa la sección controlada por tensión, y el armado del ejemplo no la cumple en el lecho inferior corto",
            Cerca(N(lc, "CALCULO", 123, 3), 1.65927, 1e-4) && S(lc, "CALCULO", 123, 4) == "NO CUMPLE",
            $"{N(lc, "CALCULO", 123, 3)} · {S(lc, "CALCULO", 123, 4)}");
    }

    /// <summary>LOSA DE ESCALERA (rampa) y ZAPATA_CORRIDA, con los datos de sus ejemplos.</summary>
    private static void EscaleraYZapata(string carpeta, Action<string, bool, string> check)
    {
        var esc = LibroCalculo.Abrir(Path.Combine(carpeta, "LOSA DE ESCALERA NTC2023.xlsx"));
        const string r = "ESCALERA RAMPA";

        check("ESCALERA: escalones de concreto γ·P/2 = 2.4·0.18/2 = 0.216 t/m² (eran 150 kg/m² fijos)", Relativo(N(esc, r, 56, 3), 0.216),
            $"{N(esc, r, 56, 3)}");
        check("ESCALERA: Mu− = 1.489451·3.8²/8 = 2.688 t·m, sin el ×0.99 (criterio del proyectista, rotulado así)",
            Relativo(N(esc, r, 73, 3), 2.6884597738), $"{N(esc, r, 73, 3)}");
        check("ESCALERA: sin el ×0.99, los bastones #4 @ 12 ya no cumplen", S(esc, r, 95, 4) == "NO CUMPLE", S(esc, r, 95, 4));
        check("ESCALERA: la flecha con la losa a lo largo de su eje (13.4.3.1): K·F = 0.0769·1.135078 = 0.08729",
            Relativo(N(esc, r, 128, 3), 0.0872872333), $"{N(esc, r, 128, 3)}");
        check("ESCALERA: flecha a largo plazo 5.459 cm contra 2.083 cm", Relativo(N(esc, r, 133, 3), 5.4589242541) && Relativo(N(esc, r, 134, 3), 2.0833333333),
            $"{N(esc, r, 133, 3)} / {N(esc, r, 134, 3)}");
        check("ESCALERA: Ld del #4 = 4 200·1.27/(6.6·√250) = 51.11 cm (tabla 14.4.2.4)", Relativo(N(esc, r, 143, 3), 51.1139061798), $"{N(esc, r, 143, 3)}");

        var zap = LibroCalculo.Abrir(Path.Combine(carpeta, "ZAPATA_CORRIDA_NTC2023.xlsm"));
        check("ZAPATA CORRIDA central: ΣQFc = 12.65 + 1.3·0.9 + 1.144 = 14.964 t/m: el relleno con factor 1 (NTC-Cimentaciones 3.3.1)",
            Relativo(N(zap, "ZAPATA CENTRAL", 51, 3), 14.964), $"{N(zap, "ZAPATA CENTRAL", 51, 3)}");
        check("ZAPATA CORRIDA central: ΣQFc/B' = 10.441 t/m², lo mismo que el motor (tools/prueba-diseno, §62)",
            Relativo(N(zap, "ZAPATA CENTRAL", 61, 3), 10.4411683298), $"{N(zap, "ZAPATA CENTRAL", 61, 3)}");
        check("ZAPATA CORRIDA de lindero: ΣQFc = 9.3 + 1.3·0.864 + 0.8 = 11.223 t/m", Relativo(N(zap, "ZAPATA LINDERO", 54, 3), 11.2232),
            $"{N(zap, "ZAPATA LINDERO", 54, 3)}");
        check("ZAPATA CORRIDA: revisa el anclaje con gancho (9.4.3 d): Ldh/disponible = 17.71/62.5 = 0.283",
            Relativo(N(zap, "ZAPATA CENTRAL", 101, 3), 0.2833754959), $"{N(zap, "ZAPATA CENTRAL", 101, 3)}");
        check("ZAPATA CORRIDA, presiones: P = 1.4·(513 + 37.784) + 55.416 = 826.51 t, el relleno con factor 1",
            Relativo(N(zap, "PRESIONES", 33, 3), 826.513732), $"{N(zap, "PRESIONES", 33, 3)}");
    }

    /// <summary>6. Cadenas y Castillos.</summary>
    private static void Castillos(string carpeta, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpeta, "6. Cadenas y Castillos.xlsm");
        const string h = "Cadenas y Castillos";
        var cc = LibroCalculo.Abrir(ruta);

        check("CASTILLOS: H0 = máx(H/6, 40 cm) con H en L7 (NTC-Mampostería 2023, 6.2.3.2; ya no 2hc): H = 280 → H0 = 47 cm",
            N(cc, h, 7, 12) == 280 && N(cc, h, 38, 9) == 47 && N(cc, h, 43, 9) == 47 && S(cc, h, 37, 9).Contains("H/6"),
            $"L7 {N(cc, h, 7, 12)} · I38 {N(cc, h, 38, 9)} · I43 {N(cc, h, 43, 9)} · I37 «{S(cc, h, 37, 9)}»");
        check("CASTILLOS: las dalas no llevan zona extrema (6.2.3.2 es de castillos)",
            S(cc, h, 49, 8) == "N/A" && S(cc, h, 49, 9) == "N/A" && S(cc, h, 52, 8) == "N/A",
            $"{S(cc, h, 49, 8)} · {S(cc, h, 49, 9)} · {S(cc, h, 52, 8)}");
        check("CASTILLOS: revisa db ≤ mín(t, h)/6 (4.2.2.1.2), y en el ejemplo cumplen todos",
            S(cc, h, 37, 13).Contains("4.2.2.1.2")
            && Enumerable.Range(15, 20).Where(f => S(cc, h, f, 2).Length > 0 && S(cc, h, f, 3).Length > 0).All(f => S(cc, h, f + 23, 13) == "CUMPLE"),
            S(cc, h, 37, 13));

        // El #2 con el área del catálogo de CadLink: n/8 de pulgada y π·d²/4 (Varillas.cs).
        var d2 = N(cc, h, 15, 17);
        var a2 = N(cc, h, 15, 19);
        check("CASTILLOS: la tabla de varillas es la del catálogo de CadLink (#2: d = 0.635 cm, A = 0.3167 cm²) y el estribo #2 de dos ramas da 0.6334 cm²",
            Cerca(d2, 2 / 8.0 * 2.54, 1e-12) && Cerca(a2, Math.PI * d2 * d2 / 4, 1e-12) && Cerca(N(cc, h, 38, 6), 2 * a2, 1e-12),
            $"{d2} · {a2} · {N(cc, h, 38, 6)}");

        var formato = LibroConFormato.Abrir(ruta);
        var hoja = formato.Hoja(h)!;
        check("CASTILLOS: ya no queda ningún «2hc» en la hoja",
            !hoja.Celdas.Values.Any(c => Convert.ToString(c.Valor, CultureInfo.InvariantCulture)?.Contains("2hc", StringComparison.Ordinal) == true), string.Empty);
        var secciones = SeccionesDelLibro.Leer(formato);
        check("CASTILLOS: pasan a Secciones Concreto los castillos con sus extremos y las dalas con una sola separación",
            secciones.Count > 0 && SeccionesDelLibro.Separacion(secciones[0]) == "7.5-20-7.5"
            && secciones.FirstOrDefault(x => x.Id == "CC-1") is { } dala && SeccionesDelLibro.Separacion(dala) == "20",
            string.Join(", ", secciones.Take(8).Select(x => $"{x.Id} {SeccionesDelLibro.Separacion(x)}")));

        // Lo que cambia con los datos (en memoria; el archivo no se toca).
        cc.Escribir(h, 6, 12, "2100", out _);
        var noAlcanza = S(cc, h, 38, 10) == "NO CUMPLE";
        cc.Escribir(h, 6, 12, "2530", out _);
        cc.Escribir(h, 7, 12, "300", out _);
        var h0 = N(cc, h, 38, 9);
        cc.Escribir(h, 15, 9, "8", out _);
        var db = S(cc, h, 38, 13);
        check("CASTILLOS en CadLink: con fy = 2 100 el E#2 @ 20 en hc = 15 ya no alcanza (0.6349 > 0.6334); H = 300 da H0 = 50; un #8 en 15 × 15 no cumple db ≤ 2.5",
            noAlcanza && h0 == 50 && db == "NO CUMPLE", $"{noAlcanza} · {h0} · {db}");

        // El #2 es solo para estribos (ronda 6): no se ofrece en las varillas longitudinales y la revisión de M38:M57 lo marca.
        var cc2 = LibroCalculo.Abrir(ruta);
        var largas = cc2.Opciones(h, 15, 9);
        var cortas = cc2.Opciones(h, 38, 3);
        check("CASTILLOS: las varillas longitudinales (I15:I34 y K15:K34) se escogen del #2.5 en adelante; el estribo (C38:C57) sigue con el #2",
            largas is { Count: > 0 } && largas[0] == "2.5" && !largas.Contains("2") && cc2.Opciones(h, 34, 11) is { } k && k.SequenceEqual(largas)
            && cortas is { Count: > 0 } && cortas[0] == "2" && cortas.Skip(1).SequenceEqual(largas),
            $"{string.Join(",", largas ?? Array.Empty<string>())} / {string.Join(",", cortas ?? Array.Empty<string>())}");
        var vacio = S(cc2, h, 38, 13);
        cc2.Escribir(h, 15, 9, "2", out _);
        var conDos = S(cc2, h, 38, 13);
        cc2.Escribir(h, 15, 9, "3", out _);
        cc2.Escribir(h, 15, 10, "2", out _);
        var segundoGrupo = S(cc2, h, 38, 13);
        check("CASTILLOS: con un #2 longitudinal (I15 = 2, o 2 × #2 en J15/K15) M38 dice «NO CUMPLE: el #2 es solo para estribos»; el «0 × #2» que trae el segundo grupo no cuenta",
            vacio == "CUMPLE" && conDos == "NO CUMPLE: el #2 es solo para estribos" && segundoGrupo == conDos && S(cc2, h, 37, 13).Contains("solo estribos", StringComparison.Ordinal),
            $"{vacio} · {conDos} · {segundoGrupo}");
    }

    /// <summary>
    /// Rev. Muros.Mampo: el #2 es solo para estribos (ronda 6, tools/ntc2023_varilla_estribos.py). Las listas y las fórmulas se leen
    /// del XML de cada hoja (las diez de cada tipo); lo que calculan, con lo guardado y con CadLink.
    /// </summary>
    private static void ElNumero2(string carpeta, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpeta, "Rev. Muros.Mampo.xlsm");
        var partes = PartesDeHojas(ruta);
        var niveles = new[] { "PB" }.Concat(Enumerable.Range(1, 9).Select(k => $"{k}N")).ToList();
        string Xml(string hoja) => Encoding.UTF8.GetString(LeerParte(ruta, partes[hoja]));
        static bool Lista(string xml, string formula, string sqref) =>
            xml.Contains($"<xm:f>{formula}</xm:f></x14:formula1><xm:sqref>{sqref}</xm:sqref>", StringComparison.Ordinal);

        var malas = new List<string>();

        foreach (var nv in niveles)
        {
            var cs = Xml("CS-" + nv);
            var fc = Xml("FC-" + nv);
            var ap = Xml("AP-" + nv);
            var en = Xml(nv == "PB" ? "MPB" : "M" + nv);

            if (!Lista(cs, "DATOS!$I$14:$I$19", "BB7") || !cs.Contains("<c r=\"BB7\" s=\"133\"><v>2.5</v></c>", StringComparison.Ordinal))
            {
                malas.Add($"CS-{nv} BB7");
            }

            // Las maestras de los bloques de 32 renglones (y la de CS-PB AA227): todas con la revisión de la varilla.
            var aa = System.Text.RegularExpressions.Regex.Matches(cs, "<c r=\"AA\\d+\"[^>]*><f t=\"shared\" ref=[^>]*>([^<]*)</f>").Select(m => m.Groups[1].Value).ToList();
            var bh = System.Text.RegularExpressions.Regex.Matches(cs, "<c r=\"BH\\d+\"[^>]*><f t=\"shared\" ref=[^>]*>([^<]*)</f>").Select(m => m.Groups[1].Value).ToList();
            if (aa.Count < 14 || !aa.All(f => f.Contains("OR(S", StringComparison.Ordinal) && f.Contains("=\"MALLA\",AND($BB$8&lt;=6,$BH$7=\"CUMPLE\"))", StringComparison.Ordinal))
                || bh.Count < 14 || !bh.All(f => f.Contains("BD", StringComparison.Ordinal) && f.Contains("&lt;=6000,$BH$7=\"CUMPLE\")", StringComparison.Ordinal)))
            {
                malas.Add($"CS-{nv} AA/BH ({aa.Count}/{bh.Count})");
            }

            var z = System.Text.RegularExpressions.Regex.Matches(fc, "<c r=\"Z\\d+\"[^>]*><f t=\"shared\" ref=[^>]*>([^<]*)</f>").Select(m => m.Groups[1].Value).ToList();
            if (!Lista(fc, "DATOS!$I$14:$I$19", "K10:K209 K212:K411") || z.Count != 14 || !z.All(f => f.Contains(")&lt;&gt;2),\"BIEN\",\"MAL\")", StringComparison.Ordinal)))
            {
                malas.Add($"FC-{nv} K/Z");
            }

            var af = System.Text.RegularExpressions.Regex.Matches(ap, "<c r=\"AF\\d+\"[^>]*><f t=\"shared\" ref=[^>]*>([^<]*)</f>").Select(m => m.Groups[1].Value).ToList();
            if (af.Count != 8 || !af.All(f => f.Contains(")&lt;&gt;2),\"BIEN\",\"MAL\")", StringComparison.Ordinal)))
            {
                malas.Add($"AP-{nv} AF");
            }

            if (!Lista(en, "DATOS!$I$13:$I$19", "V10:V209 V212:V411") || !Lista(en, "DATOS!$I$14:$I$19", "S10:S209 S212:S411 AF10:AF209 AF212:AF411 AH10:AH209 AH212:AH411 AL10:AL209 AL212:AL411"))
            {
                malas.Add($"M{nv} listas");
            }
        }

        check("MUROS: en las 10 hojas CS la varilla en las juntas se escoge del #2.5 en adelante (BB7, ahora 2.5) y la REV. de los muros con varillas (BH, y AA con ALAMBRE) cuenta la de BH7; " +
              "en FC la barra del castillo (K) no ofrece el #2 y su REV. (Z) dice MAL con él; en AP, la dala (AF); en las hojas de entrada, solo ESTRIBO No. ofrece el #2",
            malas.Count == 0, string.Join(" · ", malas));

        var muros = LibroConFormato.Abrir(ruta);
        string T(string hoja, int f, int c) =>
            muros.Hoja(hoja) is { } x && x.Celdas.TryGetValue((f, c), out var celda) ? Convert.ToString(celda.Valor, CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;
        check("MUROS: con hj = 1.2 cm (DATOS E22, ronda 7) la #2.5 cabe en la junta (Ø 7.9 mm ≤ 0.75 hj = 9 mm, 4.2.2.2.1): CS-PB y CS-9N BH7 «CUMPLE»; DATOS H40 vacía con la #3",
            T("CS-PB", 7, 60) == "CUMPLE" && T("CS-9N", 7, 60) == T("CS-PB", 7, 60) && T("DATOS", 40, 8).Length == 0 && T("DATOS", 40, 5) == "3",
            $"{T("CS-PB", 7, 60)} · «{T("DATOS", 40, 8)}»");

        // La barra del castillo de cada muro se escribe en FC K (y las barras en J) encima de su fórmula por omisión, en Excel: CadLink no
        // escribe sobre una fórmula del libro, así que se prueba con una copia que ya los trae escritos. M2X de PB con 8 #2 (8 × 0.317 =
        // 2.53 cm², más que el mínimo de 2.14: solo falla por ser #2) y M3X con 8 #3.
        var copia = Path.Combine(Path.GetTempPath(), "prueba-memorias-numero2.xlsm");
        ConCeldas(ruta, copia, partes["FC-PB"], new Dictionary<string, string>
        {
            ["J11"] = "8", ["K11"] = "2", ["J12"] = "8", ["K12"] = "3",
        });
        var calc = LibroCalculo.Abrir(copia);
        string V(string hoja, int f, int c) => Convert.ToString(calc.Valor(hoja, f, c), CultureInfo.InvariantCulture) ?? string.Empty;
        var asDos = calc.Valor("FC-PB", 11, 24) is double x24 && calc.Valor("FC-PB", 11, 25) is double y25 && x24 >= y25;
        var z11 = V("FC-PB", 11, 26);
        var z12 = V("FC-PB", 12, 26);
        var resumen = V("RESUMEN", 16, 3);
        calc.Escribir("CS-PB", 7, 54, "2", out _);
        var bh7 = V("CS-PB", 7, 60);
        calc.Escribir("DATOS", 40, 5, "2", out _);
        var h40 = V("DATOS", 40, 8);
        check($"MUROS: 8 #2 en el castillo de M2X (FC-PB J11 y K11) pasan el acero mínimo y la REV. ACERO LONG. dice {z11} (8 #3 en M3X, {z12}), y RESUMEN lo cuenta en castillos ({resumen}); " +
              "en las juntas (CS-PB BB7) o en DATOS E40, «NO CUMPLE: el #2 es solo para estribos»",
            asDos && z11 == "MAL" && z12 == "BIEN" && resumen == "1" && bh7 == "NO CUMPLE: el #2 es solo para estribos" && h40 == bh7,
            $"{asDos} · {z11} · {z12} · {resumen} · {bh7} · {h40}");
        File.Delete(copia);
    }

    /// <summary>
    /// Rev. Muros.Mampo, lo que contestó el usuario en la ronda 7 (tools/ntc2023_muros_juntas.py y tools/muros_grupo_a.py): la fluencia
    /// de las varillas en las juntas se escoge de una lista de las dos, 4 200 (varilla de grado 42, por omisión) y 6 000 (alambre
    /// laminado en frío, el máximo de 6.5.3.1.3); la junta por omisión es de 1.2 cm (10.2.4.1.2); y las macros del grupo A toman «1.5
    /// CARGA MAX».
    /// </summary>
    private static void LaJuntaYLaFluencia(string carpeta, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpeta, "Rev. Muros.Mampo.xlsm");
        var niveles = new[] { "PB" }.Concat(Enumerable.Range(1, 9).Select(k => $"{k}N")).ToList();
        var muros = LibroConFormato.Abrir(ruta);
        string T(string hoja, int f, int c) =>
            muros.Hoja(hoja) is { } x && x.Celdas.TryGetValue((f, c), out var celda) ? Convert.ToString(celda.Valor, CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;
        var calc = LibroCalculo.Abrir(ruta);
        var malas = new List<string>();

        foreach (var nv in niveles)
        {
            var h = "CS-" + nv;

            if (T(h, 7, 56) != "4200" || calc.Opciones(h, 7, 56) is not { } o || !o.SequenceEqual(new[] { "4200", "6000" })
                || T(h, 5, 56) != "FLUENCIA fyh ▼ (fila 7): 4200 o 6000" || !T(h, 8, 56).Contains("4200 varilla de grado 42 · 6000 alambre laminado en frío", StringComparison.Ordinal)
                || T(h, 7, 60) != "CUMPLE")
            {
                malas.Add($"{h}: BD7 {T(h, 7, 56)} · {string.Join(",", calc.Opciones(h, 7, 56) ?? Array.Empty<string>())} · BH7 {T(h, 7, 60)}");
            }
        }

        check("MUROS: en las 10 hojas CS la fluencia de las varillas en las juntas (BD7) se escoge de la lista 4200 / 6000 y viene en 4200 (varilla de grado 42); BD5 y BD8 dicen cuál es cuál",
            malas.Count == 0, string.Join(" · ", malas));
        check("MUROS: la junta por omisión es de 1.2 cm (DATOS E22) y su referencia (G22) cita 10.2.4.1.2: 12 mm con refuerzo horizontal",
            T("DATOS", 22, 5) == "1.2" && T("DATOS", 22, 7).StartsWith("Mamp. 10.2.4.1.2: 12 mm con refuerzo horizontal en las juntas", StringComparison.Ordinal),
            $"{T("DATOS", 22, 5)} · {T("DATOS", 22, 7)}");

        // M1X de PB (t = 15 cm, f'm·fan = 20 kg/cm²): una #2.5 (0.49 cm²) por junta cada 3 hiladas de 7 cm, sh = 21 cm.
        //   ph·fyh = 0.49 / (21 · 15) · fyh: 6.53 con 4 200 (era 9.33 con 6 000);
        //   máximo (6.5.3.3.2) = mín(máx(3, 0.15 f'm fan) = 3, 0.05 hj fyh / sh): 0.05 · 1.2 · 4 200 / 21 = 12 (era 0.05 · 1 · 6 000 / 21 = 14.29), así que rige 3.
        double V(string hoja, int f, int c) => calc.Valor(hoja, f, c) is double d ? d : double.NaN;
        var be4200 = V("CS-PB", 10, 57);
        var bg4200 = V("CS-PB", 10, 59);
        var rev4200 = Convert.ToString(calc.Valor("CS-PB", 10, 60), CultureInfo.InvariantCulture);
        var resumen = Enumerable.Range(8, 14).Select(f => $"{calc.Valor("RESUMEN", f, 3)}/{calc.Valor("RESUMEN", f, 4)}").ToList();
        calc.Escribir("CS-PB", 7, 56, "6000", out _);
        var be6000 = V("CS-PB", 10, 57);
        var bd6000 = V("CS-PB", 10, 56);
        calc.Escribir("CS-PB", 7, 56, "4200", out _);
        calc.Escribir("DATOS", 22, 5, "1", out _);
        var bh1 = Convert.ToString(calc.Valor("CS-PB", 7, 60), CultureInfo.InvariantCulture);
        check($"MUROS en CadLink, M1X de PB con la #2.5 cada 3 hiladas: ph·fyh = {be4200:0.00} kg/cm² con fyh = 4 200 ({be6000:0.00} con 6 000); el máximo sigue en {bg4200:0.##} (0.15 f'm fan = 3 rige sobre 0.05 hj fyh/sh = 12), la REV. dice {rev4200}; con hj = 1 cm, BH7 vuelve a «NO CUMPLE»",
            Cerca(be4200, 0.49 / (21 * 15) * 4200, 1e-6) && Cerca(be6000, 0.49 / (21 * 15) * 6000, 1e-6) && bd6000 == 6000 && bg4200 == 3 && rev4200 == "MAL"
            && bh1 == "NO CUMPLE: Ø 7.9 mm > 0.75 hj = 7.5 mm (4.2.2.2.1)",
            $"{be4200} · {be6000} · {bd6000} · {bg4200} · {rev4200} · {bh1}");
        check("MUROS: y el RESUMEN del ejemplo queda como antes (12 y 14 muros que no pasan por cortante; 0 de refuerzo horizontal: los muros que lo necesitan van con malla, DATOS E69)",
            resumen[13 - 8] == "12/14" && resumen[14 - 8] == "0/0" && T("DATOS", 69, 5) == "MALLA ELECTROSOLDADA", string.Join(" ", resumen));

        // Las macros del grupo A (M2, M4 y M8) ya toman «1.5 CARGA MAX» (el usuario: «sí haz el cambio»).
        var codigo = CadLink.Memorias.Macros.ProyectoVba.Leer(ruta).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo.Split("\r\n"));
        check("MUROS: las macros del grupo A toman «1.5 CARGA MAX»: M2 y M4, renglón 15, y M8, renglón 95 (en el grupo A); M3 y M5 (grupo B) siguen con «1.4 CARGA MAX»",
            codigo["M2_ElemMeca_DIN_A"][14].Trim() == "combos(1) = \"1.5 CARGA MAX\"" && codigo["M4_ElemMeca_EST_A"][14].Trim() == "combos(1) = \"1.5 CARGA MAX\""
            && codigo["M8_ElemMeca_Antepechos"][94].Trim() == "If grupo = \"GRUPO A\" Then combos(1) = \"1.5 CARGA MAX\" Else combos(1) = \"1.4 CARGA MAX\""
            && codigo["M3_ElemMeca_DIN_B"][14].Trim() == "combos(1) = \"1.4 CARGA MAX\"" && codigo["M5_ElemMeca_EST_B"][14].Trim() == "combos(1) = \"1.4 CARGA MAX\"",
            $"{codigo["M2_ElemMeca_DIN_A"][14].Trim()} · {codigo["M8_ElemMeca_Antepechos"][94].Trim()}");
    }

    /// <summary>Una copia del libro con unas celdas de una hoja escritas como valores (como quedan al escribirlas en Excel encima de su fórmula).</summary>
    private static void ConCeldas(string ruta, string copia, string parte, IReadOnlyDictionary<string, string> valores)
    {
        File.Copy(ruta, copia, overwrite: true);
        using var z = ZipFile.Open(copia, ZipArchiveMode.Update);
        var e = z.GetEntry(parte)!;
        string xml;

        using (var r = new StreamReader(e.Open(), Encoding.UTF8))
        {
            xml = r.ReadToEnd();
        }

        foreach (var (celda, valor) in valores)
        {
            var antes = xml;
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "<c r=\"" + celda + "\"( s=\"\\d+\")?[^>]*?(?:/>|>.*?</c>)", m => "<c r=\"" + celda + "\"" + m.Groups[1].Value + "><v>" + valor + "</v></c>",
                System.Text.RegularExpressions.RegexOptions.Singleline);

            if (xml == antes)
            {
                throw new InvalidOperationException("no está la celda " + celda);
            }
        }

        e.Delete();
        using var w = new StreamWriter(z.CreateEntry(parte).Open(), new UTF8Encoding(false));
        w.Write(xml);
    }

    /// <summary>Las hojas del libro y su parte del archivo («DATOS» → «xl/worksheets/sheet3.xml»).</summary>
    private static Dictionary<string, string> PartesDeHojas(string ruta)
    {
        var wb = Encoding.UTF8.GetString(LeerParte(ruta, "xl/workbook.xml"));
        var rels = Encoding.UTF8.GetString(LeerParte(ruta, "xl/_rels/workbook.xml.rels"));
        var destinos = System.Text.RegularExpressions.Regex.Matches(rels, "<Relationship Id=\"([^\"]+)\" Type=\"[^\"]+/worksheet\" Target=\"([^\"]+)\"")
            .ToDictionary(m => m.Groups[1].Value, m => "xl/" + m.Groups[2].Value.TrimStart('/').Replace("xl/", string.Empty, StringComparison.Ordinal));
        return System.Text.RegularExpressions.Regex.Matches(wb, "<sheet name=\"([^\"]+)\" sheetId=\"\\d+\"(?: state=\"\\w+\")? r:id=\"([^\"]+)\"/>")
            .ToDictionary(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value), m => destinos[m.Groups[2].Value]);
    }

    /// <summary>
    /// «DEJA LAS MACROS INTACTAS TODAS»: el proyecto de VBA de los diez libros de la empresa, byte por byte (su huella SHA-256), y los
    /// nueve .xlsx sin macros. Si una huella cambia, alguien tocó las macros: solo con el permiso del usuario. Así cambiaron, en la ronda
    /// 7, la de Rev. Muros.Mampo (la «CARGA MAX» del grupo A en M2, M4 y M8: tools/muros_grupo_a.py) y la de 6. Cadenas y Castillos
    /// (QuitarRenglonesEnBlanco del módulo Castillos: tools/castillos_quitar_blancos.py), y en la ronda 10 la de Rev. Muros.Mampo (el
    /// ordenamiento por mezcla: tools/muros_ordenamiento.py) y la de 1. ANALISIS SISMICO DINAMICO (los niveles del modelo en las tablas,
    /// DERIVAS y Módulo41: tools/sismo_pisos.py).
    /// </summary>
    private static void LasMacros(string carpeta, Action<string, bool, string> check)
    {
        var huellas = new Dictionary<string, string>
        {
            ["1. ANALISIS SISMICO DINAMICO.xlsm"] = "E7E32D484F87684ACBE9B4829F42BBB7DCB11965C32E17B9B83834E6A6405AC6",
            ["2. ANALISIS DE CARGAS.xlsm"] = "F0CBEC569F43A22E1ADE180AB289B8CD2A5C053A5DCEE0EDE7CC4007C427380B",
            ["6. Cadenas y Castillos.xlsm"] = "55FCCAAFDC53BC625CBFC4361B391A43C08B3053221D06FCBB8ACF3189866E47",
            ["Conexiones de Acero.xlsm"] = "40A3DFCFA5FEFD28C905482BA58D52BB0AE2C3C23AB39DED65B94559CEB0AA0D",
            ["LOSA DE CIMENTACION NTC2023.xlsm"] = "981261D367B86BFA757BD2E50DEB99EB530D5A7626D8977F4F048DA67B92694E",
            ["LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm"] = "E4960537AC0425E93976110A79336868892E956388398DFE17E1AC4FF3A7F78E",
            ["MODOS DE VIBRACION.xlsm"] = "28096DB6DA5E427D8154383236502BC2AB004E6B413F777CDB3E980FB174E85F",
            ["Rev. Muros.Mampo.xlsm"] = "8BACE287BA3EECC4D5F1BF54284562882A747DB497999B1DE013E5447B51233E",
            ["TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"] = "66477B50E16A93F7ADFBF5E79E0130A8641F627BF9103B1A265AE66AAE9ED2C9",
            // El libro de vigas HSS que subió el usuario en la ronda 7 (su módulo ETABS_VigasOR), tal cual.
            ["VIGA HSS - NTC 2023.xlsm"] = "EC19FA15B78173EBC65F097B95FD78ED8E802E5C8495A01D2B75209745AAF996",
            ["ZAPATA_CORRIDA_NTC2023.xlsm"] = "4B37D00F448A32C2719D6D2ECCEA243B70C4F433DC67E6067C5B22CF7F726E11",
        };
        var distintos = new List<string>();

        foreach (var archivo in Directory.GetFiles(carpeta, "*.xls*").OrderBy(f => f, StringComparer.Ordinal))
        {
            var nombre = Path.GetFileName(archivo);
            using var z = ZipFile.OpenRead(archivo);
            var vba = z.GetEntry("xl/vbaProject.bin");
            string? huella = null;

            if (vba is not null)
            {
                using var e = vba.Open();
                huella = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(e));
            }

            if (huellas.GetValueOrDefault(nombre) != huella)
            {
                distintos.Add($"{nombre}: {huella ?? "sin macros"}");
            }
        }

        check($"las macros de los {huellas.Count} libros de la empresa son las de siempre, byte por byte (su huella), y los demás libros no tienen macros",
            distintos.Count == 0 && huellas.Keys.All(n => File.Exists(Path.Combine(carpeta, n))), string.Join(" · ", distintos));
    }

    /// <summary>Rev. Muros.Mampo (los resultados guardados, que son los de CadLink).</summary>
    private static void MurosDeMamposteria(string carpeta, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpeta, "Rev. Muros.Mampo.xlsm");
        var muros = LibroConFormato.Abrir(ruta);

        double V(string hoja, int f, int c) =>
            muros.Hoja(hoja) is { } x && x.Celdas.TryGetValue((f, c), out var celda) && celda.Valor is double v ? v : double.NaN;

        string T(string hoja, int f, int c) =>
            muros.Hoja(hoja) is { } x && x.Celdas.TryGetValue((f, c), out var celda)
                ? Convert.ToString(celda.Valor, CultureInfo.InvariantCulture) ?? string.Empty
                : string.Empty;

        check("MUROS: la P de VmR es la menor con sismo y sin factor (NTC-Mampostería 2023, 6.5.2.3): M1X de PB, 2·423.50 − 1 206.50/1.1 = −249.80 kg → VmR = 0, NO PASA",
            Cerca(V("CS-PB", 10, 7), -249.805, 0.01) && V("CS-PB", 10, 15) == 0 && T("CS-PB", 10, 36) == "NO PASA",
            $"{V("CS-PB", 10, 7)} · {V("CS-PB", 10, 15)} · {T("CS-PB", 10, 36)}");
        check("MUROS: M1Y de PB, P = 2 237.80 kg y VmR = 0.7(0.5·3.5·6 030 + 0.3P)·1.171 = 9 200.34 kg",
            Cerca(V("CS-PB", 212, 7), 2237.80, 0.01) && Cerca(V("CS-PB", 212, 15), 9200.34, 0.01), $"{V("CS-PB", 212, 7)} · {V("CS-PB", 212, 15)}");
        check("MUROS: la Pu de flexocompresión es la de menor MR (6.4.2.2): M1X = FCa·P = −274.79 kg (FR 0.8); M12X = |Pu máx| = 11 216.96 kg",
            Cerca(V("FC-PB", 10, 16), -274.785, 0.01) && T("FC-PB", 10, 17) == "0.8" && Cerca(V("FC-PB", 21, 16), 11216.96, 0.01)
            && Cerca(V("FC-PB", 21, 19), 1021485.44, 0.5),
            $"{V("FC-PB", 10, 16)} · {T("FC-PB", 10, 17)} · {V("FC-PB", 21, 16)} · {V("FC-PB", 21, 19)}");
        check("MUROS: la distorsión lleva el factor de carga (NTC-Sismo 2023, 1.7: γ = FCa·γℓr·Q·R)",
            Encoding.UTF8.GetString(LeerParte(ruta, "xl/worksheets/sheet67.xml")).Contains("DATOS!$E$17*C32*D32*E32", StringComparison.Ordinal), string.Empty);
        check("MUROS: el peso W de σi es la suma de las P de servicio (4.1.12.1): PB 172 224 kg, σi = 1.767 kg/cm²",
            Cerca(V("ENTREPISO", 7, 5), 172223.98, 0.1) && Cerca(V("ENTREPISO", 7, 8), 1.76694, 1e-4), $"{V("ENTREPISO", 7, 5)} · {V("ENTREPISO", 7, 8)}");
        check("MUROS: el RESUMEN cuenta los muros a tensión que no pasan por cortante (12 en PB, 14 en 1N) y dice NO CUMPLE",
            V("RESUMEN", 13, 3) == 12 && V("RESUMEN", 13, 4) == 14 && T("RESUMEN", 21, 3) == "NO CUMPLE",
            $"{V("RESUMEN", 13, 3)} · {V("RESUMEN", 13, 4)} · {T("RESUMEN", 21, 3)}");
        check("MUROS: sin errores en la hoja de cortante de 2N (ya no multiplica Vu por 0.905 a mano)",
            muros.Hoja("CS-2N") is { } cs2 && !cs2.Celdas.Values.Any(c => c.Valor is ErrorExcel), string.Empty);
    }
}
