using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [28] FRES Y FSIT COMO PRODISIS, CON LA RESPUESTA EN ROCA QUE CAPTURA EL USUARIO
//
//  1. El calculo (FactoresDeSitioMdoc), a mano: a0r = 220.59 y c = 614.91 cm/s² en los tres terrenos; los
//     limites de a0r y c; cada zona y sus bordes (las formulas son continuas en los bordes); los limites del
//     terreno; FIE = 1.5; lo que no se puede calcular.
//  2. La vista de ESPECTRO (ER) MOC 2015 (en una copia de la plantilla): las celdas del sitio por sus rotulos,
//     el recuadro de la respuesta en roca (lo capturado, lo que calcula CadLink, lo que tiene la hoja), la c
//     que se escribe en el renglon 0 (un dato de CadLink sin celda) y se guarda en la parte de CadLink de la
//     copia (no en la plantilla, que no cambia byte por byte; las macros tampoco).
//  3. FRes y FSit siempre como PRODISIS (ronda 18; antes habia un control «como PRODISIS / como la tabla de la hoja»):
//     con la c, R16 y S16 llevan los de PRODISIS (forzados, con su formula guardada), C8 y C9 igual que PRODISIS en los
//     tres terrenos y con FIE 1.5; otra a0r, otra c u otro terreno los vuelven a poner; guardar y abrir; escribir en
//     R16 o S16 los vuelve a poner; una copia de antes «como la tabla» queda como PRODISIS al abrirla; sin la c, la
//     tabla. En la vista R16 y S16 son resultados con el formato de la hoja.
//  4. La memoria: la nota en 2.3.2 («a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario») y,
//     si se usaron, que FRes y FSit son los de PRODISIS.
//  5. El script de la pagina con node (js/prodisis.js).
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaFactoresDeSitio
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static string HashParte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return Convert.ToHexString(SHA256.HashData(m.ToArray()));
    }

    private static bool Cerca(double? a, double b, double tol) => a is { } x && Math.Abs(x - b) <= tol;

    public static void Todo(string hojas, string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var plantilla = Path.Combine(hojas, LibroSismo);
        var antes = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        ElCalculo();
        var copia = Path.Combine(salida, "copia", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(copia)!);
        File.Copy(plantilla, copia);
        LaVistaYElControl(plantilla, copia, arnes);
        LaMemoria(hojas, Path.Combine(salida, "memoria"));

        Check("[28] la plantilla del libro de sismo es la misma byte por byte (SHA-256 antes y después)", Hash(plantilla) == antes, antes[..12] + " → " + Hash(plantilla)[..12]);
    }

    // ------------------------------------------------------------------ 1. el calculo

    private static void ElCalculo()
    {
        // Oaxaca (lon −96.7242, lat 17.0646): PRODISIS da a0r = 220.59 y c = 614.91 cm/s² (sin redondear, 220.5875 y 614.9086), zona D.
        // Las cuentas a mano, con lo que se captura (220.59 y 614.91):
        //   terreno I:   FSit = 1, FRes = 614.91/220.59 = 2.78757, a0 = 220.59, c = 614.91;
        //   terreno II:  u = (220.59 − 200)/290 = 0.071000; FSit = 2.1 − 0.5u = 2.06450, FRes = 3.4 − 0.5u = 3.36450;
        //                a0 = 220.59·2.06450 = 455.408, c = 455.408·3.36450 = 1 532.220;
        //   terreno III: FSit = 2.3 − 0.6u = 2.25740, FRes = 3.6 − 0.6u = 3.55740; a0 = 497.960, c = 1 771.442.
        // Con la a0r sin redondear (220.5875) salen 455.40, 1 532.21, 497.96 y 1 771.43, los del ejemplo del metodo: la diferencia
        // de 0.01 es solo el redondeo de la a0r que se captura.
        var esperado = new (int T, double FSit, double FRes, double A0, double C)[]
        {
            (1, 1.000, 2.788, 220.59, 614.91),
            (2, 2.065, 3.365, 455.41, 1532.22),
            (3, 2.257, 3.557, 497.96, 1771.44),
        };

        foreach (var (t, fsit, fres, a0, c) in esperado)
        {
            var f = FactoresDeSitioMdoc.Calcular(220.59, 614.91, t);
            Check($"a0r = 220.59, c = 614.91, FIE = 1, terreno {FactoresDeSitioMdoc.Romano(t)}: zona D, FSit {fsit:F3}, FRes {fres:F3}, a0 {a0:F2}, c {c:F2} (las cuentas a mano)",
                f is not null && f.Zona == "D" && Cerca(f.FSit, fsit, 0.00051) && Cerca(f.FRes, fres, 0.00051) && Cerca(f.A0, a0, 0.005) && Cerca(f.CDiseno, c, 0.005)
                && Cerca(f.FResFinal, f.FRes, 1e-12),
                f is null ? "null" : $"{f.Zona} {f.FSit:F5} {f.FRes:F5} {f.A0:F4} {f.CDiseno:F4}");
        }

        var ejemplo = new (int T, double A0, double C)[] { (1, 220.59, 614.91), (2, 455.40, 1532.21), (3, 497.96, 1771.43) };
        Check("con la a0r y la c sin redondear (220.5875 y 614.9086) salen los del ejemplo del método al centésimo: 220.59/614.91, 455.40/1 532.21, 497.96/1 771.43",
            ejemplo.All(x => FactoresDeSitioMdoc.Calcular(220.5875, 614.9086, x.T) is { } g && Math.Round(g.A0, 2) == x.A0 && Math.Round(g.CDiseno, 2) == x.C),
            string.Join(" ", ejemplo.Select(x => FactoresDeSitioMdoc.Calcular(220.5875, 614.9086, x.T)!).Select(g => $"{g.A0:F3}/{g.CDiseno:F3}")));

        var f1 = FactoresDeSitioMdoc.Calcular(220.59, 614.91, 1)!;
        Check("terreno I: FRes = c/a0r sin redondear (614.91/220.59) y FSit exactamente 1", f1.FRes == 614.91 / 220.59 && f1.FSit == 1.0);

        // Los limites de a0r (32-490) y c (80-1 225) del nivel de referencia.
        var bajo = FactoresDeSitioMdoc.Calcular(20, 50, 1)!;
        var alto = FactoresDeSitioMdoc.Calcular(600, 1500, 1)!;
        Check("a0r < 32 se limita a 32 (zona A) y c < 80 a 80: terreno I, FRes = 80/32 = 2.5, a0 = 32, c = 80",
            bajo.A0rEd == 32 && bajo.CEd == 80 && bajo.Zona == "A" && bajo.FRes == 2.5 && bajo.A0 == 32 && bajo.CDiseno == 80 && bajo.A0rLimitada && bajo.CLimitada);
        Check("a0r > 490 se limita a 490 (zona D) y c > 1 225 a 1 225: terreno I, FRes = 2.5, a0 = 490, c = 1 225",
            alto.A0rEd == 490 && alto.CEd == 1225 && alto.Zona == "D" && alto.FRes == 2.5 && alto.A0 == 490 && alto.CDiseno == 1225);
        var cAlta = FactoresDeSitioMdoc.Calcular(220.59, 2000, 1)!;
        Check("c fuera de rango con a0r normal: c = 2 000 se limita a 1 225 (FRes = 1 225/220.59 = 5.553)", cAlta.CEd == 1225 && Cerca(cAlta.FRes, 5.5533, 0.0001));

        // Las zonas y sus bordes (tabla 1.3), con a0r ya limitada.
        var zonas = new (double A, string Z)[] { (32, "A"), (49.99, "A"), (50, "B"), (99.99, "B"), (100, "C"), (199.99, "C"), (200, "D"), (490, "D") };
        Check("la zona por a0r: A < 50 ≤ B < 100 ≤ C < 200 ≤ D (49.99 A, 50 B, 99.99 B, 100 C, 199.99 C, 200 D); sin a0r, nada",
            zonas.All(x => FactoresDeSitioMdoc.Zona(x.A) == x.Z && FactoresDeSitioMdoc.Calcular(x.A, 400, 2)!.Zona == x.Z)
            && FactoresDeSitioMdoc.Zona(0) == string.Empty && FactoresDeSitioMdoc.Zona(-5) == string.Empty);

        // Cada zona con su formula (terreno II y III), a mano.
        var porZona = new (double A, int T, double FSit, double FRes)[]
        {
            (40, 2, 2.6, 3.8), (40, 3, 3.0, 4.2),
            (75, 2, 2.6 - 0.2 * 0.5, 3.8 - 0.2 * 0.5), (75, 3, 3.0 - 0.3 * 0.5, 4.2 - 0.3 * 0.5),
            (150, 2, 2.4 - 0.3 * 0.5, 3.6 - 0.2 * 0.5), (150, 3, 2.7 - 0.4 * 0.5, 3.9 - 0.3 * 0.5),
            (345, 2, 2.1 - 0.5 * 0.5, 3.4 - 0.5 * 0.5), (345, 3, 2.3 - 0.6 * 0.5, 3.6 - 0.6 * 0.5),
        };
        Check("cada zona con su fórmula a mano (a0r = 40, 75, 150 y 345: A fijos; B, C y D a la mitad de su tramo), terrenos II y III",
            porZona.All(x => FactoresDeSitioMdoc.Factores(x.A, 500, x.T) is var (fr, fs) && Math.Abs(fs - x.FSit) < 1e-12 && Math.Abs(fr - x.FRes) < 1e-12),
            string.Join(" ", porZona.Select(x => FactoresDeSitioMdoc.Factores(x.A, 500, x.T)).Select(x => $"{x.FSit:F3}/{x.FRes:F3}")));

        // Continuas en los bordes: lo que da justo antes del borde es (casi) lo que da en el borde.
        var continuas = true;
        var detalle = new StringBuilder();

        foreach (var borde in new[] { 50.0, 100, 200 })
        {
            foreach (var t in new[] { 2, 3 })
            {
                var (fr0, fs0) = FactoresDeSitioMdoc.Factores(borde - 1e-9, 500, t);
                var (fr1, fs1) = FactoresDeSitioMdoc.Factores(borde, 500, t);
                continuas &= Math.Abs(fs0 - fs1) < 1e-6 && Math.Abs(fr0 - fr1) < 1e-6;
                detalle.Append($"{borde}/{t}: {fs0:F4}→{fs1:F4} {fr0:F4}→{fr1:F4}; ");
            }
        }

        Check("las fórmulas de FSit y FRes son continuas en los bordes de zona (50, 100 y 200 cm/s²), terrenos II y III", continuas, detalle.ToString());

        // Los limites del terreno: a0r = 490, terreno II: FSit = 1.6, FRes = 2.9; a0 = 784 → 690; c = 690·2.9 = 2 001 → 2 000.
        var t2 = FactoresDeSitioMdoc.Calcular(490, 1225, 2)!;
        Check("límites del terreno II: a0r = 490 da FSit 1.6 y FRes 2.9; a0 = 784 se limita a 690 y c = 2 001 a 2 000; el FRes que queda es 2 000/690",
            Cerca(t2.FSit, 1.6, 1e-12) && Cerca(t2.FRes, 2.9, 1e-12) && t2.A0 == 690 && t2.CDiseno == 2000 && t2.A0Limitada && t2.CDisenoLimitada
            && Cerca(t2.FResFinal, 2000.0 / 690, 1e-12), $"{t2.A0} {t2.CDiseno}");
        var t3 = FactoresDeSitioMdoc.Calcular(32, 80, 3)!;
        Check("límites del terreno III por abajo: a0r = 32 (zona A) da FSit 3.0: a0 = 96 (≥ 94), c = 96·4.2 = 403.2 (≥ 390)",
            t3.Zona == "A" && t3.A0 == 96 && Cerca(t3.CDiseno, 403.2, 1e-9) && !t3.A0Limitada && !t3.CDisenoLimitada);
        var t3b = FactoresDeSitioMdoc.Calcular(20, 80, 2)!;
        Check("terreno II con a0r = 20 (→ 32): a0 = 32·2.6 = 83.2 (≥ 80) y c = 83.2·3.8 = 316.16 se limita a 320",
            Cerca(t3b.A0, 83.2, 1e-9) && t3b.CDiseno == 320 && t3b.CDisenoLimitada);

        // FIE = 1.5: a0 y c por 1.5; FSit y FRes no cambian.
        foreach (var t in new[] { 1, 2, 3 })
        {
            var f = FactoresDeSitioMdoc.Calcular(220.59, 614.91, t, 1.5)!;
            var g = FactoresDeSitioMdoc.Calcular(220.59, 614.91, t)!;
            Check($"FIE = 1.5, terreno {FactoresDeSitioMdoc.Romano(t)}: a0 = {g.A0 * 1.5:F2} y c = {g.CDiseno * 1.5:F2} (por 1.5); FSit y FRes iguales",
                Cerca(f.A0, g.A0 * 1.5, 1e-9) && Cerca(f.CDiseno, g.CDiseno * 1.5, 1e-9) && f.FSit == g.FSit && f.FRes == g.FRes);
        }

        Check("el terreno como lo escribe la hoja: «I», «II», «III», «Tipo II», «2»; «IV» y vacío no",
            FactoresDeSitioMdoc.Terreno("I") == 1 && FactoresDeSitioMdoc.Terreno(" II ") == 2 && FactoresDeSitioMdoc.Terreno("III") == 3
            && FactoresDeSitioMdoc.Terreno("Tipo II") == 2 && FactoresDeSitioMdoc.Terreno("2") == 2 && FactoresDeSitioMdoc.Terreno("IV") is null
            && FactoresDeSitioMdoc.Terreno("") is null);
        Check("sin a0r, sin c, con c negativa, con terreno 4 o FIE 0 no se calcula (null)",
            FactoresDeSitioMdoc.Calcular(0, 614, 1) is null && FactoresDeSitioMdoc.Calcular(220, 0, 1) is null && FactoresDeSitioMdoc.Calcular(220, -3, 2) is null
            && FactoresDeSitioMdoc.Calcular(220, 614, 4) is null && FactoresDeSitioMdoc.Calcular(220, 614, 1, 0) is null
            && FactoresDeSitioMdoc.Calcular(double.NaN, 614, 1) is null);
        var dd = FactoresDeSitioMdoc.DeDondeFSit(FactoresDeSitioMdoc.Calcular(220.59, 614.91, 2)!);
        Check("«¿de dónde sale?» de FSit (terreno II): la tabla, el terreno, la zona y la fórmula con su número",
            dd.Contains("Tabla 1.9", StringComparison.Ordinal) && dd.Contains("2.1 − 0.5·(220.59 − 200)/290 = 2.065", StringComparison.Ordinal), dd);
        var ddr = FactoresDeSitioMdoc.DeDondeFRes(f1);
        Check("«¿de dónde sale?» de FRes (terreno I): FRes = c / a0r = 614.91 / 220.59 = 2.788, como PRODISIS",
            ddr.Contains("FRes = c / a0r = 614.91 / 220.59 = 2.788", StringComparison.Ordinal), ddr);
    }

    // ------------------------------------------------------------------ 2 y 3. la vista y el control

    private static string _ruta = string.Empty;

    private static AppDeHoja App(LibroCalculo calc, LibroConFormato formato, string hoja) =>
        AppDeHoja.Armar(calc, formato, hoja, LibroSismo, BotonesMacro.Leer(_ruta).GetValueOrDefault(hoja));

    private static double? Num(LibroCalculo calc, string hoja, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Valor(hoja, f, c) is double d ? d : null;
    }

    private static bool Escribir(LibroCalculo calc, string hoja, string celda, string valor)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Escribir(hoja, f, c, valor, out _);
    }

    private static bool Dato(LibroCalculo calc, int columna, string valor, out string? error) =>
        calc.Escribir(Er, LibroCalculo.FilaDeDatos, columna, valor, out error);

    private static void LaVistaYElControl(string plantilla, string copia, string arnes)
    {
        _ruta = copia;
        var vbaAntes = HashParte(plantilla, "xl/vbaProject.bin");
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var s = RespuestaEnRocaDeHoja.Celdas(calc, Er);
        string Cel((int Fila, int Columna)? x) => x is { } y ? LibroConFormato.NombreColumna(y.Columna) + y.Fila.ToString(Inv) : "—";
        Check("ER: las celdas del sitio por sus rótulos: zona C5, terreno C6, a0r V8 (la escrita, no la C7 que la limita), FSit R16, FRes S16, a0 C8, c C9, FIE C11, Tr Q11",
            s is { EsDelSitio: true } && Cel(s.Zona) == "C5" && Cel(s.Terreno) == "C6" && Cel(s.A0r) == "V8" && Cel(s.FSit) == "R16" && Cel(s.FRes) == "S16"
            && Cel(s.A0) == "C8" && Cel(s.C) == "C9" && Cel(s.Fie) == "C11" && Cel(s.Tr) == "Q11",
            s is null ? "null" : string.Join(" ", new[] { s.Zona, s.Terreno, s.A0r, s.FSit, s.FRes }.Select(x => Cel(x))) + " " + Cel(s.A0) + " " + Cel(s.C) + " " + Cel(s.Fie) + " " + Cel(s.Tr));
        var se = RespuestaEnRocaDeHoja.Celdas(calc, Epr);
        Check("EPR: se reconocen sus celdas pero no es la hoja del sitio (su terreno es referencia a ER): ahí no se pone FRes ni FSit",
            se is { EsDelSitio: false } && Cel(se.A0r) == "V8");
        Check("las demás hojas del libro no tienen celdas del sitio",
            calc.Hojas.Where(h => h.Nombre != Er && h.Nombre != Epr).All(h => RespuestaEnRocaDeHoja.Celdas(calc, h.Nombre) is null));

        // La vista sin la c: el recuadro con lo que falta; FSit y FRes van como PRODISIS (siempre, ronda 18) pero sin la c la hoja usa su tabla.
        var er = App(calc, formato, Er);
        var r0 = er.Sismo?.RespuestaEnRoca;
        Check("la vista de ER lleva la respuesta en roca: a0r 217.43 (V8), Tr 345.78 (Q11), sin c; «como PRODISIS» siempre, sin puestos (falta la c); dice que falta la c",
            r0 is { C: null, Calculo: null, ComoProdisis: true, Puestos: false } && Cerca(r0.A0r, 217.43, 1e-9) && Cerca(r0.Tr, 345.78, 1e-9)
            && r0.Falta?.Contains("Captura la c de PRODISIS", StringComparison.Ordinal) == true
            && calc.EsFormula(Er, 16, 18) && calc.EsFormula(Er, 16, 19), r0?.Falta ?? "null");
        Check("la vista de EPR: con PRODISIS lleva la del periodo de retorno (sin FRes ni FSit); a mano no (su a0r se captura en su V8, en la ficha)",
            RespuestaEnRocaDeHoja.ConProdisis ? App(calc, formato, Epr).Sismo is { RespuestaEnRoca: { DelPeriodo: true, Calculo: null } } : App(calc, formato, Epr).Sismo is { RespuestaEnRoca: null });
        var html0 = GeneradorApp.Html(er, "1. ANALISIS SISMICO DINAMICO", new[] { Er, Epr }, false);
        Check("la página de ER tiene el recuadro «Respuesta en roca» y su estado (pr) con la nota de PRODISIS",
            html0.Contains("id=\"sz-prodisis\"", StringComparison.Ordinal) && html0.Contains("\"pr\":{", StringComparison.Ordinal)
            && html0.Contains(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal));
        Check("sin el control de antes: la página no manda «como PRODISIS / como la tabla de la hoja» (el estado no trae «mo»)",
            !html0.Contains("\"mo\":", StringComparison.Ordinal) && !html0.Contains("sz-m\"", StringComparison.Ordinal));

        // La c, la v y la d: datos de CadLink (renglon 0), con su revision.
        var v0 = calc.Version;
        Check("la c de PRODISIS se escribe en el renglón 0, columna 1 (un dato de CadLink): queda en el cálculo, cambia la versión y hay cambios por guardar",
            Dato(calc, 1, "614.91", out _) && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91" && calc.Version != v0 && calc.HayCambios);
        Check("con la c (y la a0r y el terreno de la hoja), R16 y S16 ya son los de PRODISIS, sin escoger nada: FSit 1 y FRes = 614.91/217.43",
            !calc.EsFormula(Er, 16, 18) && !calc.EsFormula(Er, 16, 19) && Num(calc, Er, "R16") == 1.0 && Num(calc, Er, "S16") == 614.91 / 217.43,
            $"{Num(calc, Er, "R16")} {Num(calc, Er, "S16")}");
        Check("la v y la d (opcionales) también; con coma decimal; vacío las quita",
            Dato(calc, 2, "23", out _) && Dato(calc, 3, "43,87", out _) && calc.DatoNumero(Er, RespuestaEnRocaDeHoja.DatoD) == 43.87
            && Dato(calc, 3, "", out _) && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoD) is null && Dato(calc, 3, "44", out _));
        Check("lo que no es número positivo se rechaza con su mensaje (y no cambia nada); una columna que no es dato tampoco; el control de antes (columna 4) ya no se escribe",
            !Dato(calc, 1, "-3", out var e1) && e1?.Contains("mayor que cero", StringComparison.Ordinal) == true && !Dato(calc, 1, "abc", out _)
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91" && !Dato(calc, 9, "1", out _) && !Dato(calc, 4, "otro", out _)
            && !Dato(calc, 4, RespuestaEnRocaDeHoja.ModoTabla, out _) && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoModo) is null && !calc.EsFormula(Er, 16, 19), e1 ?? string.Empty);
        Check("la barra de estado nombra el dato: «c de PRODISIS» (renglón 0) y «R16» (una celda)",
            DatosDeHoja.NombreDeCelda(0, 1) == "c de PRODISIS" && DatosDeHoja.NombreDeCelda(16, 18) == "R16");

        // La a0r de Oaxaca.
        Escribir(calc, Er, "V8", "220.59");
        var r1 = App(calc, formato, Er).Sismo?.RespuestaEnRoca;
        Check("con la c, CadLink calcula como PRODISIS (terreno I, zona D: FSit 1, FRes 2.788, a0 220.59, c 614.91) y la hoja ya los tiene (R16, S16, C8 y C9 iguales)",
            r1?.Calculo is { Zona: "D", FSit: 1.0 } f && Cerca(f.FRes, 2.7876, 0.0001) && Cerca(f.A0, 220.59, 1e-9) && Cerca(f.CDiseno, 614.91, 1e-9)
            && r1.ZonaHoja == "C" && Cerca(r1.FResHoja, f.FRes, 1e-12) && Cerca(r1.FSitHoja, 1, 1e-9) && Cerca(r1.A0Hoja, 220.59, 1e-6)
            && Cerca(r1.CHoja, 614.91, 1e-6) && r1.Falta is null && r1 is { ComoProdisis: true, Puestos: true },
            r1?.Calculo is { } g ? $"{g.Zona} {g.FSit} {g.FRes} {r1.FResHoja} {r1.CHoja}" : "sin cálculo");
        Check("R16 y S16 se ponen encima de sus fórmulas, que se guardan en la parte de CadLink (la plantilla no cambia)",
            calc.Forzada(Er, 16, 18)?.StartsWith("=VLOOKUP(AK46", StringComparison.Ordinal) == true && calc.Forzada(Er, 16, 19) is not null
            && Num(calc, Er, "S16") == 614.91 / 220.59);

        // Guardar en la copia: la parte de CadLink con los datos; la plantilla no cambia.
        calc.Guardar(copia);
        using (var z = ZipFile.OpenRead(copia))
        {
            var partes = z.Entries.Select(x => x.FullName).ToList();
            var item = z.Entries.FirstOrDefault(x => x.FullName.StartsWith("customXml/item", StringComparison.Ordinal) && !x.FullName.Contains("Props", StringComparison.Ordinal)
                                                      && new StreamReader(x.Open()).ReadToEnd().Contains(LibroCalculo.UrnDeDatos, StringComparison.Ordinal));
            var texto = item is null ? string.Empty : new StreamReader(item.Open()).ReadToEnd();
            var num = item is null ? "?" : item.FullName["customXml/item".Length..^".xml".Length];
            var rels = new StreamReader(z.GetEntry("xl/_rels/workbook.xml.rels")!.Open()).ReadToEnd();
            var tipos = new StreamReader(z.GetEntry("[Content_Types].xml")!.Open()).ReadToEnd();
            Check("guardado en la copia: los datos van en una parte de CadLink (customXml) con su itemProps, su relación desde el libro y su tipo; la de Power Query sigue",
                item is not null && texto.Contains("nombre=\"prodisis.c\">614.91<", StringComparison.Ordinal) && texto.Contains("nombre=\"prodisis.v\">23<", StringComparison.Ordinal)
                && partes.Contains("customXml/itemProps" + num + ".xml") && partes.Contains("customXml/_rels/item" + num + ".xml.rels")
                && rels.Contains("Target=\"../customXml/item" + num + ".xml\"", StringComparison.Ordinal)
                && tipos.Contains("/customXml/itemProps" + num + ".xml", StringComparison.Ordinal) && partes.Contains("customXml/item1.xml"),
                texto.Length > 200 ? texto[..200] : texto);
            // C9 y la meseta del espectro (M) dan 614.91 por sus fórmulas (FSit y FRes de PRODISIS): eso sí; una celda escrita con la c, no.
            Check("ninguna celda escrita de la hoja tiene la c (la plantilla no tiene donde ponerla y no se le agrega; C9 y la meseta la dan con sus fórmulas)",
                !System.Text.RegularExpressions.Regex.IsMatch(new StreamReader(z.GetEntry(Parte(z, Er))!.Open()).ReadToEnd(), "<c r=\"[A-Z]+\\d+\"[^>]*>(<v>|<is><t>)614\\.91<"));
        }

        Check("las macros de la copia son las de la plantilla (vbaProject.bin igual)", HashParte(copia, "xl/vbaProject.bin") == vbaAntes);
        var reabierto = LibroCalculo.Abrir(copia);
        Check("al volver a abrir la copia, la c, la v y la d siguen; R16 y S16 siguen puestos y no queda nada por guardar",
            reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && reabierto.DatoNumero(Er, RespuestaEnRocaDeHoja.DatoV) == 23 && reabierto.DatoNumero(Er, RespuestaEnRocaDeHoja.DatoD) == 44
            && reabierto.Forzada(Er, 16, 19) is not null && Num(reabierto, Er, "S16") == 614.91 / 220.59 && !reabierto.HayCambios);
        Check("la plantilla no trae ningún dato de CadLink (se lee igual que antes)", LibroCalculo.DatosDelArchivo(plantilla).Count == 0
            && LibroCalculo.DatosDelArchivo(copia).Count == 3);

        // R16 y S16 como PRODISIS: C8, C9 iguales a PRODISIS en los tres terrenos, con FIE, con otra c y otra a0r.
        calc = reabierto;
        var tabla = LibroCalculo.Abrir(copia);
        Dato(tabla, 1, "", out _);
        var cexTabla = Num(tabla, Er, "Q12");
        var conTerreno = new List<string>();
        var bienTerrenos = true;

        foreach (var (t, rom) in new[] { (1, "I"), (2, "II"), (3, "III") })
        {
            Escribir(calc, Er, "C6", rom);
            var ft = FactoresDeSitioMdoc.Calcular(220.59, 614.91, t)!;
            var ok = Num(calc, Er, "R16") == ft.FSit && Num(calc, Er, "S16") == ft.FRes && Cerca(Num(calc, Er, "C8"), ft.A0, 1e-9) && Cerca(Num(calc, Er, "C9"), ft.CDiseno, 1e-9)
                     && Cerca(Num(calc, Er, "M19"), ft.A0, 1e-9);
            bienTerrenos &= ok;
            conTerreno.Add($"{rom}: C8 {Num(calc, Er, "C8"):F2} C9 {Num(calc, Er, "C9"):F2}");
        }

        Check("en los tres terrenos (C6 = I, II, III) R16 y S16 se vuelven a poner y la hoja da a0 (C8, y Sa en T = 0) y c (C9) iguales a PRODISIS: 220.59/614.91, 455.40/1 532.21, 497.96/1 771.43",
            bienTerrenos, string.Join("; ", conTerreno));
        Escribir(calc, Er, "C6", "II");
        Escribir(calc, Er, "C4", "A1");
        var fie = FactoresDeSitioMdoc.Calcular(220.59, 614.91, 2, 1.5)!;
        Check("con FIE 1.5 (C4 = A1): C8 = 683.10 y C9 = 2 298.31, los de PRODISIS por 1.5 (FSit y FRes no cambian)",
            Cerca(Num(calc, Er, "C11"), 1.5, 1e-12) && Cerca(Num(calc, Er, "C8"), fie.A0, 1e-9) && Cerca(Num(calc, Er, "C9"), fie.CDiseno, 1e-9),
            $"{Num(calc, Er, "C8")} {Num(calc, Er, "C9")}");
        Escribir(calc, Er, "C4", "B2");
        Dato(calc, 1, "700", out _);
        var otraC = FactoresDeSitioMdoc.Calcular(220.59, 700, 2)!;
        Check("otra c (700) en terreno II: R16 y S16 se vuelven a poner (siguen los de PRODISIS: en II y III no dependen de c) y C9 sigue a PRODISIS",
            Num(calc, Er, "R16") == otraC.FSit && Num(calc, Er, "S16") == otraC.FRes && Cerca(Num(calc, Er, "C9"), otraC.CDiseno, 1e-9));
        Escribir(calc, Er, "C6", "I");
        Check("y en terreno I con c = 700: S16 = 700/220.59 = 3.173 y C9 = 700", Cerca(Num(calc, Er, "S16"), 700 / 220.59, 1e-12) && Cerca(Num(calc, Er, "C9"), 700, 1e-9));
        Escribir(calc, Er, "V8", "150");
        Check("otra a0r (150): S16 = 700/150 = 4.667 y C8 = 150", Cerca(Num(calc, Er, "S16"), 700 / 150.0, 1e-12) && Cerca(Num(calc, Er, "C8"), 150, 1e-9));
        Escribir(calc, Er, "V8", "220.59");
        Dato(calc, 1, "614.91", out _);
        Check("los coeficientes para el análisis estático (Q12) son los de FRes de PRODISIS, no los de la tabla de la hoja (la tabla del espectro sigue a S16)",
            Num(calc, Er, "Q12") is { } q && cexTabla is { } q0 && Math.Abs(q - q0) > 1e-6, $"{cexTabla} (tabla) → {Num(calc, Er, "Q12")}");

        // La vista: R16 y S16 como resultados (sin caja, sin «automático daría», sin ↺), con el formato de la hoja.
        var er2 = App(calc, formato, Er);
        var r2 = er2.Sismo?.RespuestaEnRoca;
        var campoS16 = er2.Celdas.FirstOrDefault(c => c.Fila == 16 && c.Columna == 19);
        var campoR16 = er2.Celdas.FirstOrDefault(c => c.Fila == 16 && c.Columna == 18);
        Check("la vista dice que están puestos; S16 y R16 se ven como resultados con dos decimales (2.79 y 1.00), no como cajas forzadas con «automático»",
            r2 is { ComoProdisis: true, Puestos: true } && campoS16 is { EsDato: false, Forzada: false, FormulaDelLibro: null, Texto: "2.79", Origen: RespuestaEnRocaDeHoja.Origen }
            && campoR16 is { EsDato: false, Texto: "1.00" },
            campoS16 is null ? "sin S16" : $"{campoS16.Texto} {campoS16.EsDato} {campoS16.Forzada}");
        var html2 = System.Net.WebUtility.HtmlDecode(GeneradorApp.Html(er2, "1. ANALISIS SISMICO DINAMICO", new[] { Er, Epr }, false));
        Check("la página lleva S16 como resultado con su origen (para «¿de dónde sale?»), sin la marca «automático daría» ni ↺ automático",
            html2.Contains("id=\"v16_19\" data-origen=\"como PRODISIS\">2.79</span>", StringComparison.Ordinal)
            && !html2.Contains("automático daría", StringComparison.Ordinal) && !html2.Contains("id=\"zv16_19\"", StringComparison.Ordinal)
            && !html2.Contains("como la tabla de la hoja", StringComparison.Ordinal));
        var valores = GeneradorApp.Valores(er2);

        // Guardar y volver a abrir: siguen forzadas, con su formula.
        calc.Guardar(copia);
        var otra = LibroCalculo.Abrir(copia);
        Check("guardado y vuelto a abrir: R16 y S16 con sus valores sin fórmula en el XML y la fórmula guardada en la parte de las forzadas; sin el control de antes",
            RespuestaEnRocaDeHoja.ComoProdisis(otra, Er) && otra.Forzada(Er, 16, 19) is not null && otra.Valor(Er, 16, 19) is double v19 && v19 == 614.91 / 220.59
            && !LibroCalculo.DatosDelArchivo(copia).Any(x => x.Nombre == RespuestaEnRocaDeHoja.DatoModo));
        Check("y C9 da lo mismo (614.91) recalculado desde cero", Cerca(Num(otra, Er, "C9"), 614.91, 1e-9));
        Check("la nota de la memoria dice que FRes y FSit son los de PRODISIS (terreno I: FRes = c/a0r)",
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(otra, Er) is { } nm && nm.StartsWith(RespuestaEnRocaDeHoja.Nota + ": a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.78 años, v máx = 23.0 cm/s, d máx = 44.0 cm.", StringComparison.Ordinal)
            && nm.Contains("FRes y FSit del espectro son los de PRODISIS (terreno tipo I: FRes = c/a0r = 614.91/220.59 = 2.788; FSit = 1).", StringComparison.Ordinal),
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(otra, Er) ?? "null");

        // Escribir en S16 (una macro, o la pagina de antes): vuelven los de PRODISIS.
        var mano = LibroCalculo.Abrir(copia);
        Escribir(mano, Er, "S16", "3");
        Check("escribir S16 = 3: vuelve a quedar el de PRODISIS (2.788) y R16 sigue puesto",
            Num(mano, Er, "S16") == 614.91 / 220.59 && RespuestaEnRocaDeHoja.ComoProdisis(mano, Er) && mano.Forzada(Er, 16, 18) is not null && mano.Forzada(Er, 16, 19) is not null,
            $"{Num(mano, Er, "S16")}");

        // ↺ automático en R16 (su formula escrita otra vez): igual, vuelven los de PRODISIS.
        var vuelta = LibroCalculo.Abrir(copia);
        Escribir(vuelta, Er, "R16", vuelta.Forzada(Er, 16, 18)!);
        Check("escribir otra vez la fórmula de R16 (↺ automático): vuelven los de PRODISIS en R16 y S16",
            !vuelta.EsFormula(Er, 16, 18) && !vuelta.EsFormula(Er, 16, 19) && Num(vuelta, Er, "R16") == 1.0 && Num(vuelta, Er, "S16") == 614.91 / 220.59);

        // Una copia de antes (ronda 17) que iba «como la tabla de la hoja»: R16 y S16 con sus formulas, la c y el control «tabla».
        var vieja = Path.Combine(Path.GetDirectoryName(copia)!, "copia de antes como la tabla.xlsm");
        var sinLaC = LibroCalculo.Abrir(copia);
        Dato(sinLaC, 1, "", out _);
        File.Copy(copia, vieja, true);
        sinLaC.Guardar(vieja);

        // La parte de los datos de CadLink, con la c y el control «tabla» que escribia la ronda 17.
        string parteDatos, textoDatos;

        using (var z = ZipFile.OpenRead(vieja))
        {
            var item = z.Entries.First(x => x.FullName.StartsWith("customXml/item", StringComparison.Ordinal) && !x.FullName.Contains("Props", StringComparison.Ordinal)
                                            && new StreamReader(x.Open()).ReadToEnd().Contains(LibroCalculo.UrnDeDatos, StringComparison.Ordinal));
            parteDatos = item.FullName;
            using var r = new StreamReader(item.Open());
            textoDatos = r.ReadToEnd().Replace("</datosDeCadLink>", "<dato hoja=\"" + Er + "\" nombre=\"prodisis.c\">614.91</dato><dato hoja=\"" + Er + "\" nombre=\""
                                                       + RespuestaEnRocaDeHoja.DatoModo + "\">" + RespuestaEnRocaDeHoja.ModoTabla + "</dato></datosDeCadLink>", StringComparison.Ordinal);
        }

        using (var z = ZipFile.Open(vieja, ZipArchiveMode.Update))
        {
            z.GetEntry(parteDatos)!.Delete();
            using var w = new StreamWriter(z.CreateEntry(parteDatos).Open(), new UTF8Encoding(false));
            w.Write(textoDatos);
        }

        Check("la copia de antes trae la c y «como la tabla», con R16 y S16 como fórmulas de la tabla",
            LibroCalculo.DatosDelArchivo(vieja).Any(x => x.Nombre == RespuestaEnRocaDeHoja.DatoModo && x.Valor == RespuestaEnRocaDeHoja.ModoTabla)
            && LibroCalculo.DatosDelArchivo(vieja).Any(x => x.Nombre == RespuestaEnRocaDeHoja.DatoC));
        var deAntes = LibroCalculo.Abrir(vieja);
        Check("al abrirla, CadLink pone FSit y FRes de PRODISIS (S16 = 2.788, C9 = 614.91), quita el control de antes y queda por guardar",
            deAntes.Forzada(Er, 16, 19) is not null && Num(deAntes, Er, "S16") == 614.91 / 220.59 && Cerca(Num(deAntes, Er, "C9"), 614.91, 1e-9)
            && deAntes.Dato(Er, RespuestaEnRocaDeHoja.DatoModo) is null && deAntes.HayCambios, $"{Num(deAntes, Er, "S16")} {deAntes.HayCambios}");
        deAntes.Guardar(vieja);
        Check("guardada otra vez: ya sin el control de antes y con la parte de las fórmulas forzadas",
            !LibroCalculo.DatosDelArchivo(vieja).Any(x => x.Nombre == RespuestaEnRocaDeHoja.DatoModo)
            && LibroCalculo.Abrir(vieja) is { HayCambios: false } yaBien && yaBien.Forzada(Er, 16, 19) is not null);

        // Sin la c (se quita): no hay FRes de PRODISIS y la hoja usa su tabla.
        Check("si se quita la c, R16 y S16 vuelven a la tabla (no hay FRes de PRODISIS: 1 y 2.81) y la vista dice que falta la c",
            sinLaC.EsFormula(Er, 16, 18) && sinLaC.EsFormula(Er, 16, 19) && Cerca(Num(sinLaC, Er, "S16"), 2.81, 1e-12)
            && App(sinLaC, LibroConFormato.Abrir(copia), Er).Sismo?.RespuestaEnRoca is { Calculo: null, ComoProdisis: true, Puestos: false } rs && rs.Falta is not null);
        Check("la nota de la memoria sin la c ya no dice que FRes y FSit son de PRODISIS (solo de dónde sale la a0r)",
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(sinLaC, Er) is { } nt && !nt.Contains("FRes y FSit", StringComparison.Ordinal));

        Check("las macros de la copia siguen siendo las de la plantilla después de guardar con R16 y S16 puestos y quitados", HashParte(copia, "xl/vbaProject.bin") == vbaAntes);

        // El script de la pagina, con node: la pagina sin la c y luego el estado con la c y «como PRODISIS».
        ElScript(arnes, html0, valores);
    }

    private static string Parte(ZipArchive z, string hoja)
    {
        var wb = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open()).ReadToEnd();
        var rels = new StreamReader(z.GetEntry("xl/_rels/workbook.xml.rels")!.Open()).ReadToEnd();
        var id = System.Text.RegularExpressions.Regex.Match(wb, "<sheet name=\"" + System.Text.RegularExpressions.Regex.Escape(hoja) + "\"[^>]*r:id=\"([^\"]+)\"").Groups[1].Value;
        var target = System.Text.RegularExpressions.Regex.Match(rels, "Id=\"" + id + "\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
        return "xl/" + target.TrimStart('/').Replace("xl/", string.Empty, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ 4. la memoria

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "SISMO" });
        var entrada = CatalogoMemoria.Buscar("regularidad")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var ruta = ArchivoMemoria.Absoluta(carpeta, rel);
        var libro = LibroConFormato.Abrir(ruta);
        EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), entrada.Titulo, entrada.Capitulo);

        // Los datos del sitio: a0r de Oaxaca y la c (FRes y FSit van solos como PRODISIS), guardados en el libro de la memoria (una copia).
        var calc = LibroCalculo.Abrir(ruta);
        Escribir(calc, Er, "V8", "220.59");
        Dato(calc, 1, "614.91", out _);
        calc.Guardar(ruta);

        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var b = De232(doc);
        var nota = b.OfType<BloqueParrafo>().FirstOrDefault(x => x.Texto.StartsWith(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal));
        Check("2.3.2: después de la tabla, la gráfica y el mapa del espectro, la nota «a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario» con sus valores, y que FRes y FSit son los de PRODISIS",
            nota is not null && b.IndexOf(nota) == b.Count - 1 && b.OfType<BloqueCroquis>().Count() == 2
            && nota.Texto.Contains("a0r = 220.59 cm/s², c = 614.91 cm/s²", StringComparison.Ordinal)
            && nota.Texto.Contains("FRes y FSit del espectro son los de PRODISIS (terreno tipo I: FRes = c/a0r", StringComparison.Ordinal),
            string.Join(" | ", b.Select(x => x is BloqueParrafo bp ? "¶ " + bp.Texto : x.GetType().Name)));
        var html = System.Net.WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        string Documento()
        {
            using var z = ZipFile.OpenRead(docx);
            return new StreamReader(z.GetEntry("word/document.xml")!.Open()).ReadToEnd();
        }

        Check("la nota sale en la vista previa y en el Word", html.Contains(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal)
            && Documento().Contains(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal));

        // Sin la casilla de los dibujos el mapa no sale; la nota si (es de los datos).
        var sec = p.Secciones.First(x => x.Plantilla == "espectro");
        sec.Fuente!.Diagramas = false;
        Check("con «Con sus dibujos de CadLink» apagada, la nota sigue (el mapa no)",
            De232(armador.Armar(p)).OfType<BloqueParrafo>().Any(x => x.Texto.StartsWith(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal)));
        sec.Fuente.Diagramas = true;

        // El control de antes ya no existe: «tabla» no se puede escribir y la nota sigue diciendo que FRes y FSit son los de PRODISIS.
        calc = LibroCalculo.Abrir(ruta);
        Check("el control de antes («como la tabla de la hoja») ya no se escribe", !Dato(calc, 4, RespuestaEnRocaDeHoja.ModoTabla, out _));
        calc.Guardar(ruta);
        var siempre = De232(armador.Armar(p)).OfType<BloqueParrafo>().FirstOrDefault(x => x.Texto.StartsWith(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal));
        Check("la nota de 2.3.2 dice siempre que FRes y FSit son los de PRODISIS (con la c)", siempre is not null && siempre.Texto.Contains("FRes y FSit del espectro son los de PRODISIS", StringComparison.Ordinal), siempre?.Texto ?? "null");

        // Sin la c: la a0r sola.
        calc = LibroCalculo.Abrir(ruta);
        Dato(calc, 1, "", out _);
        calc.Guardar(ruta);
        var sola = De232(armador.Armar(p)).OfType<BloqueParrafo>().FirstOrDefault(x => x.Texto.StartsWith("a0r obtenida con PRODISIS", StringComparison.Ordinal));
        Check("sin la c: «a0r obtenida con PRODISIS (INEEL/CFE), capturada por el usuario: a0r = 220.59 cm/s², Tr = 345.78 años.»",
            sola?.Texto == "a0r obtenida con PRODISIS (INEEL/CFE), capturada por el usuario: a0r = 220.59 cm/s², Tr = 345.78 años.", sola?.Texto ?? "null");
    }

    private static List<Bloque> De232(MemoriaArmada doc)
    {
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.2" });
        var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
    }

    // ------------------------------------------------------------------ 5. el script, con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = Path.Combine(d, "node");

            if (File.Exists(p))
            {
                return p;
            }
        }

        return null;
    }

    private static void ElScript(string arnes, string pagina, string valores)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la respuesta en roca no se prueba aquí)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias-prodisis");
        Directory.CreateDirectory(dir);
        var er = Path.Combine(dir, "er.html");
        var va = Path.Combine(dir, "valores.json");
        File.WriteAllText(er, pagina, new UTF8Encoding(false));
        File.WriteAllText(va, valores, new UTF8Encoding(false));
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(er);
        inicio.ArgumentList.Add(va);
        using var proceso = Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        JsonElement r;

        try
        {
            r = JsonDocument.Parse(salida.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check("node: el script de la respuesta en roca corre", false, (salida.Result + " " + errores.Result).Trim());
            return;
        }

        string S(string k) => r.TryGetProperty(k, out var x) ? x.ToString() : string.Empty;
        Check("node: la página carga sin errores y trae el recuadro «Respuesta en roca de PRODISIS 4 (INEEL/CFE)» con las cajas a0r, c, Tr, v y d",
            r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("caja").GetBoolean() && S("titulo") == "Respuesta en roca de PRODISIS 4 (INEEL/CFE)"
            && S("cajas") == "[\"sz-a0r\",\"sz-pr-c\",\"sz-pr-tr\",\"sz-pr-v\",\"sz-pr-d\"]", S("errores") + " " + S("titulo") + " " + S("cajas"));
        Check("node: la tabla compara zona, FSit, FRes, a0 y c; sin el control «como PRODISIS / como la tabla»; sin la c dice que falta la c; la nota",
            S("filas") == "[\"zona\",\"fsit\",\"fres\",\"a0\",\"c\"]" && r.GetProperty("botonesDelControl").GetInt32() == 0
            && S("falta").Contains("Captura la c de PRODISIS", StringComparison.Ordinal) && S("nota") == RespuestaEnRocaDeHoja.Nota + "."
            && r.GetProperty("fichaA0r").GetInt32() == 0, S("filas") + " " + S("falta") + " " + S("fichaA0r"));
        Check("node: escribir la c manda {f: 0, c: 1, v: \"614.91\"} (un dato de CadLink) y la a0r manda V8 {f: 8, c: 22}",
            S("alEscribirC") == "[{\"f\":0,\"c\":1,\"v\":\"614.91\"}]" && S("alEscribirA0r") == "[{\"f\":8,\"c\":22,\"v\":\"220.59\"}]",
            S("alEscribirC") + " " + S("alEscribirA0r"));
        var tras = r.GetProperty("trasCadLink");
        Check("node: con el estado que manda CadLink (c capturada), dice que FSit y FRes de PRODISIS están puestos y la tabla trae FRes 2.7876 de CadLink y de la hoja (cuatro decimales)",
            tras.GetProperty("botones").GetInt32() == 0 && tras.GetProperty("bien").GetString()!.Contains("FSit y FRes de PRODISIS están en R16 y S16", StringComparison.Ordinal)
            && tras.GetProperty("c").GetString() == "614.91" && tras.GetProperty("celdas").EnumerateArray().Count(x => x.GetString()!.StartsWith("2.7876", StringComparison.Ordinal)) >= 2,
            tras.ToString());
        Check("node: el «?» de FRes abre su «¿de dónde sale?» (c / a0r) y lo cierra",
            S("abierto").Contains("FRes = c / a0r = 614.91 / 220.59 = 2.788", StringComparison.Ordinal) && r.GetProperty("cerrado").GetInt32() == 0, S("abierto"));
    }

    /// <summary>
    /// «dotnet run -- fres-demo [CARPETA]»: las paginas de ER para verlas (sin la c; con la c, FRes y FSit de PRODISIS; en terreno II), en
    /// los dos temas, sobre una copia de la plantilla en la carpeta.
    /// </summary>
    public static int Demo(string hojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var copia = Path.Combine(carpeta, LibroSismo);
        File.Copy(Path.Combine(hojas, LibroSismo), copia, true);
        _ruta = copia;
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var visibles = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();

        void Pagina(string nombre)
        {
            var app = App(calc, formato, Er);

            foreach (var oscuro in new[] { false, true })
            {
                var archivo = Path.Combine(carpeta, nombre + (oscuro ? "-oscuro" : "-claro") + ".html");
                File.WriteAllText(archivo, GeneradorApp.Html(app, "1. ANALISIS SISMICO DINAMICO", visibles, oscuro), new UTF8Encoding(false));
                Console.WriteLine(archivo);
            }
        }

        Pagina("sin-c");
        Escribir(calc, Er, "V8", "220.59");
        Dato(calc, 1, "614.91", out _);
        Dato(calc, 2, "23", out _);
        Dato(calc, 3, "44", out _);
        Pagina("con-c");
        Escribir(calc, Er, "C6", "II");
        Pagina("prodisis-terreno-ii");
        return 0;
    }
}
