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
