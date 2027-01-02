using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [31] RONDA 19 DEL SISMO: FSIT Y FRES DE EPR, EL TIPO DE TERRENO Y EL ESPECTRO PARA ETABS Y EL CORTANTE BASAL
//
//  Lo que pidio el usuario, sobre una copia del libro de sismo (la plantilla no cambia: SHA-256):
//
//  1. «fsit y fres deben ser diferentes en EPR, así como viene en mi excel está bien»: en EPR R16 y S16 siguen con sus formulas (su
//     tabla, con su a0r), no los pone CadLink, y no son los de ER (en terreno I ni en terreno II).
//  2. «que me deje elegir el tipo de suelo porque viene por default tipo 1 y le pongo 2 y no se mueve»: con «Calcular con PRODISIS»
//     (Oaxaca) y C6 = «II» como lo mandan los botones de la ficha y la lista de «Sitio y suelo», C6, R16 y S16 (los de PRODISIS para
//     el terreno II), C8, C9, la tabla del espectro y lo que se le manda a la pagina cambian; «2», «Tipo II» o « ii » se escriben «II»
//     (antes «2» dejaba la hoja en #N/A y «Tipo II» el espectro en #N/A); «IV» no se escribe. Con el libro en Excel, lo que hay que
//     escribir ademas en R16 y S16. Con node (js/sismo19.js): pulsar II manda {f: 6, c: 3, v: "II"} y queda pulsado al momento; con la
//     respuesta de CadLink, II pulsado, la lista en II y FSit nuevo; la lista de «Sitio y suelo» manda lo mismo; si CadLink sigue con lo
//     anterior, se dice.
//  3. El boton de arriba de ER «Espectro para ETABS y para la revisión del cortante basal: ER / EPR»: escribe 'CORTANTE BASAL X'!M8 de
//     la copia (con el dato de CadLink del renglon 0, columna 10, que no se guarda); lo siguen CORTANTE BASAL X y Y, DATOS (SISMOX,
//     SISMOY, ESPECTROSERVICIO: lo que se manda a ETABS, con los mismos nombres de funcion) y la memoria. Tambien en EPR. Con node:
//     pulsar EPR manda {f: 0, c: 10, v: "EPR"} y queda pulsado.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaSismoRonda19
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";
    private const string CbX = "CORTANTE BASAL X";
    private const string CbY = "CORTANTE BASAL Y";
    private const string Titulo = "1. ANALISIS SISMICO DINAMICO";
    private const string Oaxaca = "-96.7242;17.0646";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static AppDeHoja App(LibroCalculo calc, LibroConFormato formato, string hoja) => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, null);

    private static object? V(LibroCalculo calc, string hoja, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Valor(hoja, f, c);
    }

    private static double N(LibroCalculo calc, string hoja, string celda) => V(calc, hoja, celda) is double d ? d : double.NaN;

    private static bool Igual(double a, double b, double tol = 1e-9) => Math.Abs(a - b) <= tol * Math.Max(1, Math.Abs(b));

    private static int ColumnaDe(string dato) => DatosDeHoja.DeNombre(dato)!.Columna;

    public static void Todo(string hojas, string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var plantilla = Path.Combine(hojas, LibroSismo);
        var hashAntes = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);

        string Copia(string nombre)
        {
            var ruta = Path.Combine(salida, nombre, LibroSismo);
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.Copy(plantilla, ruta);
            return ruta;
        }

        var paraNode = new Dictionary<string, string>();
        DeEpr(Copia("epr"));
        Terreno(Copia("terreno"), salida, paraNode);
        Espectro(Copia("espectro"), plantilla, salida, paraNode);
        ElScript(arnes, salida, paraNode);
        PruebaSismoSincronia.Todo(plantilla, salida, arnes, check);

        Check("[31] la plantilla del libro de sismo es la misma byte por byte (SHA-256 antes y después: 9CD662AA…)",
            Hash(plantilla) == hashAntes && hashAntes.StartsWith("9CD662AAD26B108C", StringComparison.Ordinal), hashAntes[..16] + " → " + Hash(plantilla)[..16]);
    }

    // ------------------------------------------------------------------ 1. FSit y FRes de EPR

    private static void DeEpr(string copia)
    {
        var calc = LibroCalculo.Abrir(copia);
        calc.Escribir(Er, 0, ColumnaDe(RespuestaEnRocaDeHoja.DatoCalcular), Oaxaca, out _);
        var a0rEpr = N(calc, Epr, "C7");

        bool SinForzar() => calc.Forzada(Epr, 16, 18) is null && calc.Forzada(Epr, 16, 19) is null
                            && calc.EsFormula(Epr, 16, 18) && calc.EsFormula(Epr, 16, 19) && !RespuestaEnRocaDeHoja.ComoProdisis(calc, Epr);

        // Terreno I: ER con PRODISIS (FRes = c/a0r = 614.91/220.59); EPR con su tabla (los numeros fijos de la tabla de ER: zona D, 2.79).
        Check("[31.1] terreno I: ER lleva FSit = 1 y FRes = 614.91/220.59 de PRODISIS (forzados); EPR sigue con las fórmulas de su tabla (R16 y S16 sin forzar): FSit = 1, FRes = 2.79, distinto del de ER",
            N(calc, Er, "R16") == 1 && N(calc, Er, "S16") == 614.91 / 220.59 && calc.Forzada(Er, 16, 19) is not null
            && SinForzar() && N(calc, Epr, "R16") == 1 && N(calc, Epr, "S16") == 2.79 && N(calc, Epr, "S16") != N(calc, Er, "S16"),
            $"ER {N(calc, Er, "R16")} {N(calc, Er, "S16")} · EPR {N(calc, Epr, "R16")} {N(calc, Epr, "S16")}");

        // Terreno II: los dos con la formula de zona D, pero ER con su a0r de PRODISIS (220.59) y EPR con la suya (V8 de EPR, la de su Tr).
        calc.Escribir(Er, 6, 3, "II", out _);
        var u = (a0rEpr - 200) / 290;
        Check($"[31.1] terreno II: EPR toma el terreno de ER (C6 = II) y calcula FSit y FRes con su tabla y su a0r ({a0rEpr:0.##}): 2.1 − 0.5·u y 3.4 − 0.5·u; ER los de PRODISIS con 220.59 (2.0645 y 3.3645): distintos",
            V(calc, Epr, "C6") is "II" && SinForzar() && Igual(N(calc, Epr, "R16"), 2.1 - 0.5 * u) && Igual(N(calc, Epr, "S16"), 3.4 - 0.5 * u)
            && Igual(N(calc, Er, "R16"), 2.0645) && Igual(N(calc, Er, "S16"), 3.3645)
            && Math.Abs(N(calc, Epr, "R16") - N(calc, Er, "R16")) > 1e-3 && Math.Abs(N(calc, Epr, "S16") - N(calc, Er, "S16")) > 1e-3,
            $"ER {N(calc, Er, "R16")} {N(calc, Er, "S16")} · EPR {N(calc, Epr, "R16")} {N(calc, Epr, "S16")}");

        // Lo que se escriba en R16 de EPR no lo reemplaza CadLink (no es la hoja del sitio).
        calc.Guardar(copia);
        var otra = LibroCalculo.Abrir(copia);
        Check("[31.1] guardada y vuelta a abrir, EPR sigue sin nada forzado (sus R16 y S16 son fórmulas) y con los mismos valores",
            otra.Forzada(Epr, 16, 18) is null && otra.EsFormula(Epr, 16, 19) && Igual(N(otra, Epr, "R16"), 2.1 - 0.5 * u) && otra.CeldasForzadas().All(x => x.Hoja == Er));
    }

    // ------------------------------------------------------------------ 2. el tipo de terreno

    private static void Terreno(string copia, string salida, Dictionary<string, string> paraNode)
    {
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        calc.Escribir(Er, 0, ColumnaDe(RespuestaEnRocaDeHoja.DatoCalcular), Oaxaca, out _);

        var app0 = App(calc, formato, Er);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app0, anteriores);
        var html0 = GeneradorApp.Html(app0, Titulo, new[] { Er, Epr }, false);
        var sa0 = N(calc, Er, "P69");
        var s0 = app0.Sismo!;

        // Lo que manda la pagina: el texto de la opcion (los botones de la ficha y la lista de «Sitio y suelo» tienen las mismas).
        var lista = html0.Contains("<select class=\"dato\" id=\"v6_3\" data-f=\"6\" data-c=\"3\"><option selected>I</option><option>II</option><option>III</option></select>", StringComparison.Ordinal);
        Check("[31.2] la página trae el terreno en la ficha (botones I, II, III, C6 escribible) y en «Sitio y suelo» (la lista de C6 con I, II y III, las de la validación de la hoja)",
            s0 is { Terreno: "I", TerrenoEditable: true, FilaTerreno: 6, ColumnaTerreno: 3 } && string.Join("/", s0.OpcionesDeTerreno) == "I/II/III" && lista
            && string.Join("/", calc.Opciones(Er, 6, 3) ?? new List<string>()) == "I/II/III");

        var ok = calc.Escribir(Er, 6, 3, "II", out var e2);
        var f2 = FactoresDeSitioMdoc.Calcular(220.59, 614.91, 2)!;
        var app1 = App(calc, formato, Er);
        var s1 = app1.Sismo!;
        Check($"[31.2] C6 = «II» (lo que manda la página) con PRODISIS de Oaxaca: C6 = II; R16 y S16 los de PRODISIS para el terreno II (FSit {f2.FSit:0.0000}, FRes {f2.FRes:0.0000}); a0 (C8) = {f2.FSit * 220.59:0.00} y c (C9) = {f2.FSit * f2.FRes * 220.59:0.00}",
            ok && V(calc, Er, "C6") is "II" && Igual(N(calc, Er, "R16"), f2.FSit) && Igual(N(calc, Er, "S16"), f2.FRes) && calc.Forzada(Er, 16, 18) is not null
            && Igual(N(calc, Er, "C8"), f2.FSit * 220.59) && Igual(N(calc, Er, "C9"), f2.FSit * f2.FRes * 220.59, 1e-6),
            $"{e2} C6={V(calc, Er, "C6")} R16={N(calc, Er, "R16")} S16={N(calc, Er, "S16")} C8={N(calc, Er, "C8")} C9={N(calc, Er, "C9")}");
        Check("[31.2] y se mueve todo: la tabla del espectro (Sa en T = 0.5 s más del doble), la vista (terreno II, FSit y FRes puestos, la meseta) y EPR (su C6)",
            N(calc, Er, "P69") > 2 * sa0 && s1.Terreno == "II" && s1.RespuestaEnRoca is { Puestos: true, Terreno: "II" } && V(calc, Epr, "C6") is "II"
            && s1.Curva.Series["sa (g)"][50] is { } sa && sa > 2 * (s0.Curva.Series["sa (g)"][50] ?? 1),
            $"P69 {sa0} → {N(calc, Er, "P69")}");

        // Lo que CadLink le manda a la pagina que ya esta abierta (la misma app: solo los valores).
        var valores = GeneradorApp.Valores(app1, anteriores);
        using (var j = JsonDocument.Parse(valores))
        {
            var r = j.RootElement;
            Check("[31.2] a la página abierta le llega el estado del recuadro con el terreno II (y sus opciones) y C6, R16 y S16 nuevos: la misma app (misma firma), sin escribir la página otra vez",
                app0.Firma == app1.Firma && r.TryGetProperty("sismo", out var sz) && sz.GetProperty("t").GetString() == "II" && sz.GetProperty("te").GetBoolean()
                && r.TryGetProperty("v6_3", out _) && r.TryGetProperty("v16_18", out _) && r.TryGetProperty("v16_19", out _));
        }

        paraNode["terreno-antes"] = Escribe(salida, "terreno-antes.html", html0);
        paraNode["terreno-valores"] = Escribe(salida, "terreno-valores.json", valores);

        // Como lo escribe la gente: «2», «Tipo II», « ii », y lo que no es terreno.
        var bien = new List<string>();

        foreach (var (texto, esperado) in new[] { ("2", "II"), ("Tipo III", "III"), (" ii ", "II"), ("terreno tipo I", "I"), ("3", "III") })
        {
            var escrito = calc.Escribir(Er, 6, 3, texto, out var err);
            var f = FactoresDeSitioMdoc.Calcular(220.59, 614.91, FactoresDeSitioMdoc.Terreno(esperado)!.Value)!;

            if (!escrito || V(calc, Er, "C6") is not string c6 || c6 != esperado || !Igual(N(calc, Er, "R16"), f.FSit) || !Igual(N(calc, Er, "S16"), f.FRes)
                || double.IsNaN(N(calc, Er, "P69")) || V(calc, Er, "AK46") is not string ak || ak != "D" + esperado)
            {
                bien.Add($"«{texto}»: {err} C6={V(calc, Er, "C6")} R16={V(calc, Er, "R16")} P69={V(calc, Er, "P69")} AK46={V(calc, Er, "AK46")}");
            }
        }

        Check("[31.2] «2», «Tipo III», « ii », «terreno tipo I» y «3» se escriben como los pide la hoja (II, III, II, I, III: el texto de su lista), con FSit y FRes de PRODISIS y la tabla sin #N/A (antes «2» quedaba como número y dejaba la hoja en #N/A)",
            bien.Count == 0, string.Join(" | ", bien));

        calc.Escribir(Er, 6, 3, "II", out _);
        var v = calc.Version;
        var malo = !calc.Escribir(Er, 6, 3, "IV", out var eIv);
        var vacio = !calc.Escribir(Er, 6, 3, "Tipo", out var eTipo);
        Check("[31.2] «IV» o «Tipo» no se escriben (como la validación de datos de Excel): C6 sigue en II, el libro no cambia y el error dice que es I, II o III",
            malo && vacio && calc.Version == v && V(calc, Er, "C6") is "II" && eIv!.Contains("I, II o III", StringComparison.Ordinal) && eTipo is not null, eIv ?? "");
        Check("[31.2] en las otras celdas no cambia nada: «2» en Ts (C10) es el número 2 (y vuelve a 0.1)",
            calc.Escribir(Er, 10, 3, "2", out _) && V(calc, Er, "C10") is 2.0 && calc.Escribir(Er, 10, 3, "0.1", out _) && V(calc, Er, "C10") is 0.1);

        // Con el libro en Excel (MainWindow.EscribirConExcel): lo que hay que escribir ademas en R16 y S16.
        var f3 = FactoresDeSitioMdoc.Calcular(220.59, 614.91, 3)!;
        var excel = RespuestaEnRocaDeHoja.TambienEnExcel(calc, Er, 6, 3, "III");
        var excelA0r = RespuestaEnRocaDeHoja.TambienEnExcel(calc, Er, 8, 22, "300");
        var f300 = FactoresDeSitioMdoc.Calcular(300, 614.91, 2)!;
        Check("[31.2] con el libro abierto en Excel, cambiar el terreno a III pide escribir también R16 y S16 con los de PRODISIS (en la copia son números, Excel no los movería); la a0r (V8) igual; las demás celdas y EPR no piden nada",
            excel.Count == 2 && excel[0] == (16, 18, f3.FSit.ToString("R", Inv)) && excel[1] == (16, 19, f3.FRes.ToString("R", Inv))
            && excelA0r.Count == 2 && excelA0r[0].Valor == f300.FSit.ToString("R", Inv)
            && RespuestaEnRocaDeHoja.TambienEnExcel(calc, Er, 10, 3, "0.2").Count == 0 && RespuestaEnRocaDeHoja.TambienEnExcel(calc, Epr, 6, 3, "III").Count == 0
            && RespuestaEnRocaDeHoja.TerrenoComoLaHoja(calc, Er, 6, 3, "2", out _) == "II" && RespuestaEnRocaDeHoja.TerrenoComoLaHoja(calc, Epr, 6, 3, "2", out _) == "2",
            string.Join(" ", excel));

        calc.Guardar(copia);
        var reabierto = LibroCalculo.Abrir(copia);
        Check("[31.2] guardada y vuelta a abrir: C6 = II y R16, S16 los de PRODISIS para el terreno II",
            V(reabierto, Er, "C6") is "II" && Igual(N(reabierto, Er, "R16"), f2.FSit) && Igual(N(reabierto, Er, "S16"), f2.FRes));
    }

    // ------------------------------------------------------------------ 3. el espectro para ETABS y el cortante basal

    private static void Espectro(string copia, string plantilla, string salida, Dictionary<string, string> paraNode)
    {
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var col = ColumnaDe(EspectroDelCortante.Dato);
        var dato = DatosDeHoja.DeNombre(EspectroDelCortante.Dato)!;

        Check("[31.3] la celda que escoge el espectro es 'CORTANTE BASAL X'!M8 (rótulo «¿ESPECTRO?», lista ER/EPR; CORTANTE BASAL Y y DATOS usan esa misma), con ER en la plantilla; el dato del botón es el renglón 0, columna 10, que no se guarda",
            EspectroDelCortante.Celda(calc) == (CbX, 8, 13) && EspectroDelCortante.Leer(calc) is { Actual: "ER", Nombre: "'CORTANTE BASAL X'!M8" }
            && dato is { Columna: 10, Calcula: true, SoloCadLink: false } && string.Join("/", dato.Opciones!) == "ER/EPR"
            && string.Join("/", calc.Opciones(CbX, 8, 13) ?? new List<string>()) == "ER/EPR"
            && calc.EsFormula(CbY, 7, 20) && calc.EsFormula("DATOS", 5, 2) && EspectroDelCortante.Celda(calc) is { Hoja: CbX },
            $"{EspectroDelCortante.Celda(calc)} {EspectroDelCortante.Leer(calc)} {dato}");

        var app0 = App(calc, formato, Er);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app0, anteriores);
        var html0 = GeneradorApp.Html(app0, Titulo, new[] { Er, Epr }, false);
        var htmlEpr = GeneradorApp.Html(App(calc, formato, Epr), Titulo, new[] { Er, Epr }, false);
        int Pos(string html, string que) => html.IndexOf(que, StringComparison.Ordinal);
        Check("[31.3] la página de ER lleva el botón hasta arriba (lo primero del recuadro, antes del mapa) con el estado {v: ER, cel: 'CORTANTE BASAL X'!M8, f: 0, c: 10}; la de EPR también",
            Pos(html0, "<div class=\"sismo\" id=\"sismo\"><div class=\"sz-espectro\" id=\"sz-espectro\"></div>") > 0
            && Pos(html0, "id=\"sz-espectro\"") < Pos(html0, "<div class=\"sz-mapa-caja\">") && Pos(html0, "id=\"sz-espectro\"") < Pos(html0, "class=\"tarjeta\" id=\"a1\"")
            && html0.Contains("\"ec\":{\"v\":\"ER\",\"cel\":\"'CORTANTE BASAL X'!M8\",\"f\":0,\"c\":10,\"o\":[\"ER\",\"EPR\"]}", StringComparison.Ordinal)
            && htmlEpr.Contains("id=\"sz-espectro\"", StringComparison.Ordinal) && htmlEpr.Contains("\"ec\":{\"v\":\"ER\"", StringComparison.Ordinal));
        paraNode["espectro-antes"] = Escribe(salida, "espectro-antes.html", html0);
        paraNode["espectro-epr"] = Escribe(salida, "espectro-epr.html", htmlEpr);

        // Pulsar EPR: el dato del renglon 0 desde la hoja ER.
        var ok = calc.Escribir(Er, 0, col, "EPR", out var e);
        bool SigueA(string esp)
        {
            var h = esp == "ER" ? Er : Epr;
            return Igual(N(calc, CbX, "T7"), N(calc, h, "R19")) && Igual(N(calc, CbX, "T20"), N(calc, h, "R32"))
                   && Igual(N(calc, CbY, "T7"), N(calc, h, "S19")) && Igual(N(calc, CbY, "T20"), N(calc, h, "S32"))
                   && Igual(N(calc, "DATOS", "B5"), N(calc, h, "Q19")) && Igual(N(calc, "DATOS", "E60"), N(calc, h, "R74"))
                   && Igual(N(calc, "DATOS", "H60"), N(calc, h, "S74"));
        }

        Check("[31.3] pulsar EPR (desde la página de ER) escribe M8 = EPR en la copia y lo siguen CORTANTE BASAL X (ax, columna T) y Y (ay) y DATOS (servicio, SX y SY): los de EPR; el dato no se guarda",
            ok && V(calc, CbX, "M8") is "EPR" && SigueA("EPR") && calc.Dato(Er, EspectroDelCortante.Dato) is null && calc.Datos().All(d => d.Nombre != EspectroDelCortante.Dato)
            && Math.Abs(N(calc, Er, "R40") - N(calc, Epr, "R40")) > 1e-6,
            $"{e} ok={ok} M8={V(calc, CbX, "M8")} T7={N(calc, CbX, "T7")}/{N(calc, Epr, "R19")} Y={N(calc, CbY, "T7")}/{N(calc, Epr, "S19")} B5={N(calc, "DATOS", "B5")}/{N(calc, Epr, "Q19")} E60={N(calc, "DATOS", "E60")}/{N(calc, Epr, "R74")} R40 {N(calc, Er, "R40")} {N(calc, Epr, "R40")}");

        var app1 = App(calc, formato, Er);
        var valores = GeneradorApp.Valores(app1, anteriores);
        Check("[31.3] a la página abierta le llega el estado con ec.v = EPR (la misma app, solo los valores); desde EPR se escribe igual",
            app1.Sismo?.Espectro is { Actual: "EPR" } && valores.Contains("\"ec\":{\"v\":\"EPR\"", StringComparison.Ordinal) && app0.Firma == app1.Firma
            && calc.Escribir(Epr, 0, col, "ER", out _) && V(calc, CbX, "M8") is "ER" && SigueA("ER") && calc.Escribir(Epr, 0, col, "epr", out _) && V(calc, CbX, "M8") is "EPR");
        paraNode["espectro-valores"] = Escribe(salida, "espectro-valores.json", valores);

        var v = calc.Version;
        var igual = calc.Escribir(Er, 0, col, "EPR", out _) && calc.Version == v;
        var ntc = !calc.Escribir(Er, 0, col, "NTC", out var eNtc) && calc.Version == v;
        Check("[31.3] pulsar el que ya está (EPR) no cambia nada y lo que no es ER ni EPR («NTC») no se escribe",
            igual && ntc && eNtc!.Contains("ER o EPR", StringComparison.Ordinal) && V(calc, CbX, "M8") is "EPR", eNtc ?? "");

        // Lo que se manda a ETABS: CadLink lee SISMOX, SISMOY y ESPECTROSERVICIO del archivo guardado (como OnEnviarEspectros).
        calc.Guardar(copia);
        var guardado = LibroConFormato.Abrir(copia);
        var espectros = EspectrosDelLibro.Leer(guardado);
        var sx = espectros.FirstOrDefault(x => x.Nombre == "MDOC2015 SX");
        var sy = espectros.FirstOrDefault(x => x.Nombre == "MDOC2015 SY");
        var sv = espectros.FirstOrDefault(x => x.Nombre == "MDOC2015 SERVICIO");
        bool EsDeEpr(EspectroDelLibro? x, string columna) => x is { Periodos.Length: > 100 }
                                                          && Enumerable.Range(0, 100).All(i => Igual(x.Ordenadas[i], N(calc, Epr, columna + (19 + i).ToString(Inv)), 1e-6));
        Check("[31.3] guardada la copia, los espectros que CadLink manda a ETABS y SAP2000 son los de EPR (SX = ax, SY = ay, SERVICIO = Sa servicio de EPR) con los mismos nombres de función (MDOC2015 SX, SY, SERVICIO), y el aviso dice «EPR»",
            espectros.Select(x => x.Nombre).SequenceEqual(new[] { "MDOC2015 SX", "MDOC2015 SY", "MDOC2015 SERVICIO" })
            && EsDeEpr(sx, "R") && EsDeEpr(sy, "S") && EsDeEpr(sv, "Q") && EspectroDelCortante.EnElLibro(guardado) == "EPR"
            && EspectroDelCortante.EnElLibro(LibroConFormato.Abrir(plantilla)) == "ER",
            $"{sx?.Ordenadas.FirstOrDefault()} vs EPR R19 {N(calc, Epr, "R19")}");
        Check("[31.3] y la memoria toma el que dice M8 (Catalogo: «'CORTANTE BASAL X'!M8=EPR», probado en [26]): en el archivo guardado M8 = EPR",
            guardado.Hoja(CbX)?.Celdas.TryGetValue((8, 13), out var m8) == true && m8.Valor as string == "EPR");
    }

    private static string Escribe(string salida, string nombre, string texto)
    {
        var ruta = Path.Combine(salida, nombre);
        File.WriteAllText(ruta, texto, new UTF8Encoding(false));
        return ruta;
    }

    // ------------------------------------------------------------------ con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(d, "node")).FirstOrDefault(File.Exists);
    }

    private static void ElScript(string arnes, string salida, Dictionary<string, string> p)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var a in new[] { arnes, p["terreno-antes"], p["terreno-valores"], p["espectro-antes"], p["espectro-valores"], p["espectro-epr"] })
        {
            inicio.ArgumentList.Add(a);
        }

        using var proceso = Process.Start(inicio)!;
        var sale = proceso.StandardOutput.ReadToEndAsync();
        var err = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        JsonElement r;

        try
        {
            r = JsonDocument.Parse(sale.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check("[31] node: el script de la página corre (js/sismo19.js)", false, (sale.Result + " " + err.Result).Trim());
            return;
        }

        File.WriteAllText(Path.Combine(salida, "node.json"), r.GetRawText());
        string S(string k) => r.TryGetProperty(k, out var x) ? x.ToString() : "";
        Check("[31] node: las páginas corren sin errores", r.GetProperty("errores").GetArrayLength() == 0, S("errores"));
        Check("node: en la ficha, I pulsado; pulsar II manda {f: 6, c: 3, v: \"II\"} y II queda pulsado al momento (antes esperaba la respuesta)",
            S("chipsAntes") == "I:true,II:false,III:false" && S("chip") == "[{\"f\":6,\"c\":3,\"v\":\"II\"}]" && S("chipsAlPulsar") == "I:false,II:true,III:false", S("chip") + " " + S("chipsAlPulsar"));
        Check("node: mientras CadLink calcula, pulsar III no manda nada y lo dice («CadLink todavía está calculando…»)",
            S("ocupado") == "[]" && S("avisoOcupado").Contains("todavía está calculando", StringComparison.Ordinal), S("avisoOcupado"));
        Check("node: con la respuesta de CadLink: II pulsado, la lista de «Sitio y suelo» en II y FSit (R16) 2.06",
            S("chipsDespues") == "I:false,II:true,III:false" && S("listaDespues") == "II" && S("r16Despues") == "2.06", S("chipsDespues") + " " + S("listaDespues") + " " + S("r16Despues"));
        Check("node: la lista de «Sitio y suelo» manda lo mismo que el botón: escoger III manda {f: 6, c: 3, v: \"III\"}",
            S("lista") == "[{\"f\":6,\"c\":3,\"v\":\"III\"}]", S("lista"));
        Check("node: CadLink contesta que no pudo (terreno que no es I, II ni III): se dice en la ficha y el botón vuelve al de la hoja",
            S("errorTerreno").Contains("I, II o III", StringComparison.Ordinal) && S("chipsError") == "I:true,II:false,III:false", S("errorTerreno") + " " + S("chipsError"));
        Check("node: hasta arriba de ER, «Espectro para ETABS y para la revisión del cortante basal:» con ER pulsado, antes del mapa",
            S("ecTexto").StartsWith("Espectro para ETABS y para la revisión del cortante basal:", StringComparison.Ordinal) && S("ecAntes") == "ER:true,EPR:false"
            && r.GetProperty("ecPrimero").GetBoolean(), S("ecTexto"));
        Check("node: pulsar EPR manda {f: 0, c: 10, v: \"EPR\"} y queda pulsado al momento; pulsar el que ya está no manda nada",
            S("ec") == "[{\"f\":0,\"c\":10,\"v\":\"EPR\"}]" && S("ecAlPulsar") == "ER:false,EPR:true" && S("ecIgual") == "[]", S("ec"));
        Check("node: con la respuesta de CadLink, EPR pulsado y la nota «Espectro para periodo de retorno…»; si CadLink no puede, se dice arriba y vuelve",
            S("ecDespues") == "ER:false,EPR:true" && S("ecNota").Contains("periodo de retorno", StringComparison.Ordinal)
            && S("ecError").Contains("no tiene", StringComparison.Ordinal) && S("ecTrasError") == "ER:false,EPR:true", S("ecDespues") + " " + S("ecError"));
        Check("node: en EPR el mismo botón (ER pulsado) y manda lo mismo",
            S("eprAntes") == "ER:true,EPR:false" && S("eprEc") == "[{\"f\":0,\"c\":10,\"v\":\"EPR\"}]", S("eprEc"));
    }
}
