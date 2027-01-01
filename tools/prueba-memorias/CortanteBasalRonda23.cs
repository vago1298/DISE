using System.Globalization;
using System.Security.Cryptography;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas;

// ============================================================================
//  [36] RONDA 23: «SE DEBEN INCREMENTAR LAS FUERZAS Y DESPLAZAMIENTOS» EN CORTANTE BASAL X / Y
//
//  El usuario: «me dice que se debe incrementar las fuerzas y desplazamientos y según yo eso estaba bien en mi Excel
//  original». El texto es el de la hoja (A65 = SI(G59<G62, «Se deben incrementar…», «No se requiere…»), factor en D67),
//  calculado por CadLink. Lo que se comprueba:
//    1. el motor de CadLink da lo mismo que Excel en CORTANTE BASAL X y Y: las unicas celdas distintas de lo que guardo
//       Excel son las que tools/sismo_mdoc2015.py reescribio (C45, C57, C69, G62, F71, F74, T1007:T1008) y las que dependen
//       de ρy (Y: C10 y la columna T, ×1.25 exacto), que la plantilla trae con su resultado viejo;
//    2. el minimo del 70 % (G62) divide la ordenada ELASTICA a(Te0,β) una sola vez entre Q′(Te0)·R(Te0)·ρ (MDOC 2015,
//       3.3.6.3, p. 88); el libro original del usuario dividia la ordenada ya reducida (ax, ay) otra vez entre Q·Ro·ρ;
//    3. VLOOKUP con Te0 = 0.31 cae en el renglon de 0.30 (como Excel: el C57 que guardo el libro original es el R49);
//    4. con el espectro cambiado por PRODISIS (terreno III) y el V0 de antes, A65 dice «Se deben incrementar…» y el
//       recuadro lo explica con el inciso, los numeros y el factor, sin alarma; con el V0 del mismo espectro, cumple.
// ============================================================================

internal static class PruebaCortanteBasalRonda23
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Cx = "CORTANTE BASAL X";
    private const string Cy = "CORTANTE BASAL Y";
    private const string Base = "BASE REACTION ETABS";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static string F(object? v) => v switch
    {
        double d => d.ToString("G10", CultureInfo.InvariantCulture),
        null => "(vacía)",
        _ => v.ToString() ?? string.Empty,
    };

    private static object? V(LibroCalculo calc, string hoja, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Valor(hoja, f, c);
    }

    private static double N(LibroCalculo calc, string hoja, string celda) => V(calc, hoja, celda) is double d ? d : double.NaN;

    private static bool Cerca(double a, double b, double tol) => Math.Abs(a - b) <= tol;

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        var plantilla = Path.Combine(carpetaHojas, LibroSismo);
        var hash = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        ContraExcel(plantilla);
        ElMinimo(plantilla);
        ConProdisis(plantilla, salida);
        Check("[36] la plantilla del libro de sismo no cambió (SHA-256)", Hash(plantilla) == hash);
    }

    // ------------------------------------------------------------------------------------ 1. contra lo que guardo Excel

    private static void ContraExcel(string plantilla)
    {
        var calc = LibroCalculo.Abrir(plantilla);
        var cmp = calc.CompararConExcel(100000);
        var reescritas = new HashSet<string>(StringComparer.Ordinal) { "C45", "C57", "C69", "G62", "F71", "F74", "T1007", "T1008" };
        var difX = cmp.Diferentes.Where(d => d.Hoja == Cx).ToList();
        var difY = cmp.Diferentes.Where(d => d.Hoja == Cy).ToList();
        var malasX = difX.Where(d => !reescritas.Contains(d.Celda)).ToList();

        // En Y, ademas de las reescritas: ρy (C10, de ER Q9, que ahora limita AK12 con IRREGULARIDADES) y lo que es ρ por algo: la
        // columna T (ay), su maximo N5 y C56 (ay(0)·WT) salen 1.25 veces mayores, exacto.
        bool PorRho(DiferenciaConExcel d) =>
            d.Celda == "C10"
            || (d.Excel is double e && d.CadLink is double k && e != 0 && Math.Abs(k / e - 1.25) < 1e-9
                && (d.Celda is "N5" or "C56" || d.Celda.StartsWith('T')));
        var malasY = difY.Where(d => !reescritas.Contains(d.Celda) && !PorRho(d)).ToList();
        string Lista(IEnumerable<DiferenciaConExcel> l) => string.Join(" | ", l.Take(8).Select(d => $"{d.Hoja}!{d.Celda}: Excel {F(d.Excel)} · CadLink {F(d.CadLink)}"));

        Check("[36] CadLink calcula todo el libro de sismo y, en CORTANTE BASAL X, solo difiere de lo que guardó Excel en las celdas que reescribió "
              + "tools/sismo_mdoc2015.py (C45, C57, C69, G62, F71, F74, T1007:T1008; la plantilla trae su resultado viejo)",
            calc.CalculaTodo && difX.Count > 0 && malasX.Count == 0, Lista(malasX));
        Check("[36] en CORTANTE BASAL Y, lo mismo más lo que depende de ρy (C10 = 1 en lugar de 1.25; la columna T, N5 y C56 salen ×1.25 exacto)",
            malasY.Count == 0 && difY.Any(d => d.Celda == "C10"), Lista(malasY));
    }

    // ------------------------------------------------------------------------------------ 2 y 3. el minimo del 70 %

    private static void ElMinimo(string plantilla)
    {
        var calc = LibroCalculo.Abrir(plantilla);

        foreach (var h in new[] { Cx, Cy })
        {
            var g62 = N(calc, h, "G62");
            var a = N(calc, h, "C57");
            var q = N(calc, h, "C45");
            var r = N(calc, h, "C46");
            var rho = N(calc, h, "C10");
            var sa = N(calc, Er, "P49");
            var ax = N(calc, Er, "R49");
            Check($"[36] {h}: G62 = 0.7·a(Te0,β)/[Q′(Te0)·R(Te0)·ρ] con la ordenada ELÁSTICA (C57 = Sa(g) de ER = {sa:0.####}), dividida una sola vez: {g62:0.#####} (3.3.6.3)",
                Cerca(a, sa, 1e-12) && Cerca(g62, 0.7 * sa / (q * r * rho), 1e-12) && Cerca(g62, 0.15479, 1e-5), $"{a} {sa} {g62}");

            if (h == Cx)
            {
                Check($"[36] {h}: el libro original dividía la ordenada ya reducida (ax = {ax:0.####}) otra vez entre Q·Ro·ρ = 4: su mínimo salía {0.7 * ax / 4:0.####}, "
                      + $"{g62 / (0.7 * ax / 4):0.0} veces menor",
                    0.7 * ax / 4 < g62 / 3, $"{ax}");
            }

            Check($"[36] {h}: VLOOKUP con Te0 = 0.31 toma el renglón de 0.30 (como Excel en el libro original: su C57 es R49), Q′ = {q:0.######}",
                Cerca(q, N(calc, Er, "G49"), 1e-15) && !Cerca(q, N(calc, Er, "G50"), 1e-6), $"{q}");
            Check($"[36] {h}: con los datos de la plantilla, V0/WT ({N(calc, h, "G59"):0.####}) no es menor que G62 y A65 dice «No se requiere incrementar…»",
                N(calc, h, "G59") > g62 && V(calc, h, "A65") is string t && t.StartsWith("No se requiere", StringComparison.Ordinal), F(V(calc, h, "A65")));
        }
    }

    // ------------------------------------------------------------------------------------ 4. con PRODISIS y el V0 de antes

    private static void ConProdisis(string plantilla, string salida)
    {
        var copia = Path.Combine(salida, LibroSismo);
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var er = formato.Hoja(Er)!;
        LibroConFormato.Referencia("C6", out var f6, out var c6);
        var escrito = calc.Escribir(Er, f6, c6, "III", out var e6)
                      && calc.Escribir(Er, 0, DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoCalcular)!.Columna, "-99.1332;19.4326", out e6);
        var a65 = V(calc, Cx, "A65") as string;
        Check("[36] con terreno III y PRODISIS en lon −99.1332, lat 19.4326 (a0 = 276.6 cm/s², Sa(0.30 s) = 1.097 g) y el V0 de la plantilla (215.30 t): "
              + "G59 = 0.2232 < G62 = 0.3168 y A65 dice «Se deben incrementar…», D67 = 1.419; N79 (mínimo con a(0), 90.63 t) sigue en CUMPLE",
            escrito && a65 is not null && a65.StartsWith("Se deben incrementar", StringComparison.Ordinal)
            && Cerca(N(calc, Cx, "G62"), 0.3168, 5e-5) && Cerca(N(calc, Cx, "D67"), 1.419, 5e-4) && V(calc, Cx, "N79") as string == "CUMPLE"
            && Cerca(N(calc, Cx, "F71"), 90.63, 5e-3),
            $"{e6} A65={a65} G62={F(V(calc, Cx, "G62"))} D67={F(V(calc, Cx, "D67"))} N79={F(V(calc, Cx, "N79"))} F71={F(V(calc, Cx, "F71"))}");

        var s = SismoDeHoja.Leer(calc, formato, er, null)!;
        var x = s.Cortantes.First(c => c.Direccion == "X");
        var y = s.Cortantes.First(c => c.Direccion == "Y");
        var tx = x.Conclusiones.LastOrDefault() ?? string.Empty;
        Check("[36] el recuadro lo dice con el inciso, los números y el factor, sin alarma: «MDOC 2015, 3.3.6.3 (p. 88) en X: V0/WT = 215.30 t / 964.42 t = 0.2232, "
              + "menor que … = 0.3168 (CORTANTE BASAL X!G62)…», «por 1.419; no es una falla del modelo», el mínimo con a(0) que sí cumple y que V0 sea del mismo espectro",
            x.Estado == "NO CUMPLE"
            && tx.StartsWith("MDOC 2015, 3.3.6.3 (p. 88) en X: V0/WT = 215.30 t / 964.42 t = 0.2232, menor que 0.7·a(Te0,β)/[Q′(Te0)·R(Te0)·ρ] = 0.3168 (CORTANTE BASAL X!G62); el mínimo es 305.51 t.", StringComparison.Ordinal)
            && tx.Contains("por 1.419; no es una falla del modelo", StringComparison.Ordinal)
            && tx.Contains("(90.63 t), que sí se cumple", StringComparison.Ordinal)
            && tx.Contains("vuelve a mandarlo, correr y leer BASE REACTION", StringComparison.Ordinal)
            && !tx.Contains("no cumple 3.3.6.3", StringComparison.Ordinal),
            tx);
        Check("[36] en Y igual, con su factor (1.798 = 305.51 t / 169.93 t)",
            y.Estado == "NO CUMPLE" && (y.Conclusiones.LastOrDefault() ?? string.Empty).Contains(" en Y: V0/WT = 169.93 t", StringComparison.Ordinal)
            && (y.Conclusiones.LastOrDefault() ?? string.Empty).Contains("por 1.798", StringComparison.Ordinal),
            string.Join(" | ", y.Conclusiones));

        // Con el V0 que daria ETABS con este mismo espectro: el dinamico crece con las ordenadas reducidas (ax de 0.2764 a 0.5485 en Te0),
        // y V0/WT = 0.443 en X y 0.350 en Y, arriba de 0.3168. Ya no hay que incrementar nada.
        var razon = N(calc, Er, "R49") / 0.276412426234314;
        var vx = 215.3017953 * razon;
        var vy = 169.930552 * razon;
        var escritoV = calc.Escribir(Base, 2, 4, vx.ToString("R", CultureInfo.InvariantCulture), out _)
                       && calc.Escribir(Base, 3, 5, vy.ToString("R", CultureInfo.InvariantCulture), out _);
        var s2 = SismoDeHoja.Leer(calc, formato, er, null)!;
        Check($"[36] con el V0 del mismo espectro (ETABS corrido otra vez: VOX = {vx:0.0} t, VOY = {vy:0.0} t), A65 dice «No se requiere…» en X y Y y el recuadro dice CUMPLE",
            escritoV && Cerca(razon, 1.9845, 1e-3)
            && V(calc, Cx, "A65") is string ax && ax.StartsWith("No se requiere", StringComparison.Ordinal)
            && V(calc, Cy, "A65") is string ay && ay.StartsWith("No se requiere", StringComparison.Ordinal)
            && s2.Cortantes.All(c => c.Estado == "CUMPLE"),
            $"razón {razon} · " + string.Join(" | ", s2.Cortantes.Select(c => c.Direccion + " " + c.Estado)));
    }
}
