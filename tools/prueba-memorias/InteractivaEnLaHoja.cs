using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [15] LA HOJA COMO APP, MAS INTERACTIVA («¿DE DONDE SALE?», LO QUE MUEVE CADA DATO, LA D/C)
//
//  Con los libros de Plantillas/Hojas tal cual, en memoria (los archivos no se tocan):
//    - los nombres cortos de los renglones y las funciones en español;
//    - la formula en palabras de casos conocidos (CIMIENTO DE PIEDRA, TRABES, el diagrama de COLUMNAS
//      con sus celdas de otra hoja), partida cuando es larga;
//    - la red: de que celdas de la app depende cada resultado y lo que mueve un dato;
//    - las revisiones y su D/C (CIMIENTO, LOSA MACIZA con una que no cumple, TRABES con sus «<=OK»), y
//      los resumenes que no se cuentan dos veces;
//    - lo que va a la pagina (window.__explica, la barra, el indice, los croquis a un lado) y con cada
//      calculo (la D/C y las celdas auxiliares, solo lo que cambio);
//    - lo que tarda en los libros grandes, la primera vez y al escribir un dato;
//    - el script con node (js/pagina.js --interactiva y el DOM con arbol de js/dom.js): pulsar un
//      resultado, ir al dato y su foco, el destello y el «antes», la barra de estado, la lista de
//      revisiones y el indice.
//
//  «dotnet run -- interactiva» corre solo esta seccion.
// ============================================================================

internal static class PruebaInteractiva
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private sealed record LibroDePrueba(LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones, string Nombre);

    private static LibroDePrueba Abrir(string carpeta, string archivo)
    {
        var ruta = Path.Combine(carpeta, archivo);
        return new LibroDePrueba(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), BotonesMacro.Leer(ruta), archivo);
    }

    private static AppDeHoja App(LibroDePrueba l, string hoja) => AppDeHoja.Armar(l.Calc, l.Formato, hoja, l.Nombre, l.Botones.GetValueOrDefault(hoja));

    /// <summary>La formula con los nombres cortos («[B]» de una celda de la app, «[COLUMNA!C77]» de otra hoja).</summary>
    private static string EnPalabras(ExplicacionDeHoja ex, string id)
    {
        if (!ex.Formulas.TryGetValue(id, out var f))
        {
            return "(sin fórmula)";
        }

        return f.Texto(r =>
        {
            var a = r.IndexOf('@');
            var b = a < 0 ? r : r[..a];
            var n = ex.Nombres.TryGetValue(b, out var x) ? x.Corto : ex.Auxiliares.TryGetValue(b, out var y) ? y.Direccion : "?" + b;
            return "[" + n + (a < 0 ? string.Empty : "@" + r[(a + 1)..]) + "]";
        });
    }

    public static void Todo(string carpetaHojas, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        LosNombres();
        var cimiento = Abrir(carpetaHojas, "CIMIENTO DE PIEDRA - NTC 2023.xlsx");
        ElCimiento(cimiento);
        LasTrabes(Abrir(carpetaHojas, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"));
        LaLosa(Abrir(carpetaHojas, "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm"), arnes);
        OtraHoja(Abrir(carpetaHojas, "COLUMNAS DE CONCRETO - NTC 2023.xlsx"));
        LaPagina(cimiento);
        LosValores(Abrir(carpetaHojas, "CIMIENTO DE PIEDRA - NTC 2023.xlsx"));
        LoQueTarda(carpetaHojas);
        TodasLasHojas(carpetaHojas);
        ElScript(Abrir(carpetaHojas, "CIMIENTO DE PIEDRA - NTC 2023.xlsx"), arnes);
        LasTablas(Abrir(carpetaHojas, "Rev. Muros.Mampo.xlsm"), arnes);
        LaZapata(Abrir(carpetaHojas, "ZAPATA AISLADA - NTC 2023.xlsx"), arnes);
    }

    /// <summary>
    /// ZAPATA AISLADA: los minimos que se cumplen justo (f'c = 250, recubrimiento = 7.5 cm, toda la zapata
    /// en contacto) dan D/C = 1 exacta y no gobiernan; gobierna el cortante en una direccion (0.94), la
    /// misma que la hoja dice en su RESULTADO (que ya trae su renglon «Revision que gobierna»: no se repite).
    /// </summary>
    private static void LaZapata(LibroDePrueba l, string arnes)
    {
        const string hoja = "ZAPATA AISLADA";
        var app = App(l, hoja);
        var ex = app.Explicacion;
        Check("zapata: los mínimos que se cumplen justo dan D/C exactamente 1 (f'c, recubrimiento, toda la zapata en contacto) y el cortante en una dirección 0.945",
            ex.Relaciones.GetValueOrDefault("v310_4") == 1 && ex.Relaciones.GetValueOrDefault("v311_4") == 1 && ex.Relaciones.GetValueOrDefault("v143_4") == 1
            && Cerca(ex.Relaciones.GetValueOrDefault("v274_4"), 0.945, 0.001),
            string.Join(" · ", new[] { "v310_4", "v311_4", "v143_4", "v274_4" }.Select(id => id + "=" + ex.Relaciones.GetValueOrDefault(id))));

        if (Node() is not { } node || !File.Exists(arnes))
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "interactiva", "zapata");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "pagina.html"), GeneradorApp.Html(app, "ZAPATA", new[] { hoja }, oscuro: false), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "pagina.json"), "{\"resultado\":\"v134_3\",\"dato\":\"v24_3\",\"valor\":\"2.7\",\"noDepende\":\"\"}", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "valores0.json"), "{}", new UTF8Encoding(false));

        if (Correr(node, arnes, Path.Combine(dir, "pagina.html"), Path.Combine(dir, "valores0.json")) is not { } r)
        {
            return;
        }

        var c = r.GetProperty("alCargar");
        var texto = c.GetProperty("estadoTexto").GetString() ?? string.Empty;
        Check("node, zapata: gobierna el cortante en una dirección (0.94, ámbar), no un mínimo que se cumple justo (que va en verde), y no se repite el renglón de la hoja",
            texto == "Las 30 revisiones cumplen · gobierna Cortante en una dirección, sección perpendicular a y, Vu ≤ VcR 0.94"
            && Barra(c, "dc-v274_4") == "dc-ambar" && Barra(c, "dc-v310_4") == "dc-verde" && c.GetProperty("gobierna").ValueKind == JsonValueKind.Null,
            texto + " · " + Barra(c, "dc-v274_4") + " · " + Barra(c, "dc-v310_4") + " · " + c.GetProperty("gobierna"));
        var p = r.GetProperty("panel").GetProperty("formula").EnumerateArray().Select(x => x.GetString()).ToList();
        Check("node, zapata: una celda de la hoja oculta _AUX sale como «_AUX!B79» con su valor en la fórmula con valores",
            p.Count == 3 && p[0] == "SI(_AUX!B79 > 0, INDICE(za_c_q, _AUX!B79) · 10, 0)" && p[1] == "SI(1 > 0, INDICE(za_c_q, 1) · 10, 0)",
            string.Join(" | ", p));
    }

    // ------------------------------------------------------------------ nombres y funciones

    private static void LosNombres()
    {
        var casos = new (string Etiqueta, string Simbolo)[]
        {
            ("Ancho de la corona, t =", "t"),
            ("Carga última, Pu = FCM·(CM + dala) + FCV·CV =", "Pu"),
            ("Peso volumétrico de la mampostería de piedra, γm =", "γm"),
            ("n = Es/Ec", "n"),
            ("Ec", "Ec"),
            ("MR (-) izq =", "MR (-) izq"),
            ("Peso de la dala, 2.4·bd·hd =", "Peso de la dala"),
            ("Vuelo de la cara inclinada = (B − t)/2, o B − t en lindero =", "Vuelo de la cara inclinada"),
            ("Revisión: Capacidad de carga, q ≤ r", "Capacidad de carga"),
            ("Dato del estudio de mecánica de suelos =", "Dato del estudio de mecánica de suelos"),
        };
        var malos = casos.Where(c => ExplicacionDeHoja.SimboloDe(c.Etiqueta).Simbolo != c.Simbolo)
            .Select(c => $"«{c.Etiqueta}» → «{ExplicacionDeHoja.SimboloDe(c.Etiqueta).Simbolo}» (se esperaba «{c.Simbolo}»)").ToList();
        Check($"el nombre corto de cada renglón sale de su etiqueta ({casos.Length} casos: «Ancho de la corona, t» → t; «Carga última, Pu = …» → Pu; sin símbolo, el principio del nombre)",
            malos.Count == 0, string.Join(" | ", malos));

        var funciones = new (string En, string Es)[]
        {
            ("IF", "SI"), ("AND", "Y"), ("OR", "O"), ("VLOOKUP", "BUSCARV"), ("SQRT", "RAIZ"), ("MAX", "MAX"), ("ROUNDUP", "REDONDEAR.MAS"),
            ("COUNTIF", "CONTAR.SI"), ("IFERROR", "SI.ERROR"), ("INDEX", "INDICE"), ("MATCH", "COINCIDIR"), ("FIXED", "DECIMAL"), ("NOFUNCION", "NOFUNCION"),
        };
        Check("las funciones van con su nombre del Excel en español (SI, Y, O, BUSCARV, RAIZ, REDONDEAR.MAS, CONTAR.SI…; la que no está en la tabla, como la escribió Excel)",
            funciones.All(f => ExplicacionDeHoja.FuncionEnEspanol(f.En) == f.Es),
            string.Join(", ", funciones.Where(f => ExplicacionDeHoja.FuncionEnEspanol(f.En) != f.Es).Select(f => f.En + "→" + ExplicacionDeHoja.FuncionEnEspanol(f.En))));
    }

    // ------------------------------------------------------------------ CIMIENTO DE PIEDRA

    private static void ElCimiento(LibroDePrueba l)
    {
        var app = App(l, "CIMIENTO DE PIEDRA");
        var ex = app.Explicacion;
        Console.WriteLine($"        cimiento: {ex.Formulas.Count} fórmulas en palabras · {ex.Nombres.Count} nombres · {ex.Revisiones.Count} revisiones · {ex.Relaciones.Count} D/C · {ex.Milisegundos:0} ms");

        // Los nombres de la hoja como los usa la formula.
        Check("cimiento: los nombres cortos de sus renglones (B, Pu, γm, D/C del texto «D/C = 0.63»)",
            ex.Nombres.GetValueOrDefault("v18_3") is { Corto: "B", Unidad: "cm" } && ex.Nombres.GetValueOrDefault("v34_3")?.Corto == "Pu"
            && ex.Nombres.GetValueOrDefault("v20_3")?.Corto == "γm" && ex.Nombres.GetValueOrDefault("v55_3")?.Corto == "D/C",
            string.Join(" · ", new[] { "v18_3", "v34_3", "v20_3", "v55_3" }.Select(id => id + "=" + ex.Nombres.GetValueOrDefault(id)?.Corto)));

        // La formula en palabras: los nombres definidos (cp_Qd, cp_B) se cambian por el nombre de su renglon.
        var q = EnPalabras(ex, "v67_3");
        Check("cimiento: q = (Pu + FC·W)/B en palabras, con los nombres definidos cambiados por sus renglones: «[Carga vertical de diseño al desplante] / ([B] / 100)»",
            q == "[Carga vertical de diseño al desplante] / ([B] / 100)", q);
        var pu = EnPalabras(ex, "v34_3");
        Check("cimiento: Pu en palabras con · y paréntesis donde van: «[FCM] · ([CM] + [Peso de la dala]) + [FCV] · [CV]»",
            pu == "[FCM] · ([CM] + [Peso de la dala]) + [FCV] · [CV]", pu);
        var fr = EnPalabras(ex, "v43_3");
        Check("cimiento: FR, un SI que no cabe en un renglón, partido: un argumento por renglón, alineados bajo el primero",
            fr == "SI(O([Zona geotécnica] = \"I\", Y([Tipo de cimiento] = \"LINDERO\", [Df] < 5)),\n   0.35,\n   0.65)", fr);
        var fe = EnPalabras(ex, "v60_3");
        Check("cimiento: el factor por excentricidad con MAX y el menos de la cuenta («MAX(0, 1 − 2 · [e] / [t])»)", fe == "MAX(0, 1 − 2 · [e] / [t])", fe);
        var global = EnPalabras(ex, "v7_3");
        Check("cimiento: el estado global con CONTAR.SI y su rango: «SI(CONTAR.SI(D55:D74, \"NO CUMPLE\") = 0, \"CUMPLE\", \"NO CUMPLE\")»",
            global == "SI(CONTAR.SI(D55:D74, \"NO CUMPLE\") = 0, \"CUMPLE\", \"NO CUMPLE\")", global);

        // La red: de que celdas de la app depende cada resultado.
        Check("cimiento: q depende directo de la carga de diseño (C66) y de B (C18)",
            ex.Precedentes.GetValueOrDefault("v67_3") is { } pq && pq.OrderBy(x => x).SequenceEqual(new[] { "v18_3", "v66_3" }),
            string.Join(",", ex.Precedentes.GetValueOrDefault("v67_3") ?? Array.Empty<string>()));
        Check("cimiento: el estado global depende de las cuatro revisiones (D55:D74, por su rango)",
            ex.Precedentes.GetValueOrDefault("v7_3") is { } pg && new[] { "v55_4", "v62_4", "v68_4", "v74_4" }.All(pg.Contains),
            string.Join(",", ex.Precedentes.GetValueOrDefault("v7_3") ?? Array.Empty<string>()));

        // Lo que mueve B, hacia adelante por la red (lo que hace la pagina al ponerle el foco).
        var mueve = Alcance(ex, "v18_3", adelante: true);
        Check("cimiento: B mueve q, su D/C y su revisión, el estado global y el escarpio (también de forma indirecta), y no FR ni la capacidad del terreno",
            new[] { "v67_3", "v68_3", "v68_4", "v7_3", "v49_3", "v55_4" }.All(mueve.Contains) && !mueve.Contains("v43_3") && !mueve.Contains("v45_3"),
            $"{mueve.Count}: " + string.Join(",", mueve.Take(40)));
        var deQue = Alcance(ex, "v67_3", adelante: false).Where(id => app.Celdas.Any(c => c.EsDato && ExplicacionDeHoja.Id(c.Fila, c.Columna) == id)).OrderBy(x => x).ToList();
        Check("cimiento: q depende de 10 datos (t, B, H, γm, bd, hd, CM, CV, FCM, FCV) y de ninguno del terreno",
            deQue.Count == 10 && !deQue.Contains("v39_3") && !deQue.Contains("v41_3"), string.Join(",", deQue));

        // Las revisiones: las cuatro de la hoja con su D/C (la del lindero es N/A en un cimiento central) y
        // el estado global como resumen; el conteo «Revisiones que no cumplen» no es revision.
        var revs = ex.Revisiones.ToDictionary(r => r.Id);
        Check("cimiento: las revisiones son las 4 de la hoja y el estado global (resumen: no se cuenta dos veces); «Revisiones que no cumplen» no es revisión",
            revs.Count == 5 && revs.GetValueOrDefault("v7_3")?.Resumen == true && !revs.ContainsKey("v8_3")
            && new[] { "v55_4", "v62_4", "v68_4", "v74_4" }.All(id => revs.GetValueOrDefault(id)?.Resumen == false),
            string.Join(" | ", ex.Revisiones.Select(r => r.Id + (r.Resumen ? "(resumen)" : "") + " " + r.Etiqueta)));
        Check("cimiento: la D/C de cada revisión, de la comparación que la decide: escarpio 0.625, corona 0.087, terreno 0.771; la del lindero, ninguna (N/A)",
            Cerca(ex.Relaciones.GetValueOrDefault("v55_4"), 0.625) && Cerca(ex.Relaciones.GetValueOrDefault("v62_4"), 0.0866, 0.001)
            && Cerca(ex.Relaciones.GetValueOrDefault("v68_4"), 0.771, 0.001) && !ex.Relaciones.ContainsKey("v74_4"),
            string.Join(" · ", ex.Relaciones.Select(kv => kv.Key + "=" + kv.Value)));
        Check("cimiento: la etiqueta de cada revisión sin «Revisión:» y su apartado (la del terreno, en «6. PRESIÓN SOBRE EL TERRENO…»)",
            revs.GetValueOrDefault("v68_4") is { Etiqueta: "Capacidad de carga, q ≤ r" } r68 && app.Bloques[r68.Bloque].Titulo?.StartsWith("6. PRESIÓN SOBRE EL TERRENO", StringComparison.Ordinal) == true,
            revs.GetValueOrDefault("v68_4")?.Etiqueta ?? "-");
    }

    private static bool Cerca(double a, double b, double tol = 0.0005) => Math.Abs(a - b) <= tol;

    /// <summary>Lo que se alcanza por la red desde una celda (hacia adelante: lo que mueve; hacia atras: de que depende).</summary>
    private static List<string> Alcance(ExplicacionDeHoja ex, string id, bool adelante)
    {
        var siguientes = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (k, p) in ex.Precedentes)
        {
            foreach (var x in p)
            {
                var (de, a) = adelante ? (x, k) : (k, x);

                if (!siguientes.TryGetValue(de, out var l))
                {
                    siguientes[de] = l = new List<string>();
                }

                l.Add(a);
            }
        }

        var vistos = new HashSet<string>(StringComparer.Ordinal) { id };
        var pila = new Stack<string>();
        pila.Push(id);
        var res = new List<string>();

        while (pila.Count > 0)
        {
            foreach (var x in siguientes.GetValueOrDefault(pila.Pop()) ?? new List<string>())
            {
                if (vistos.Add(x))
                {
                    res.Add(x);
                    pila.Push(x);
                }
            }
        }

        return res;
    }

    // ------------------------------------------------------------------ TRABES (las revisiones «<=OK» de la empresa)

    private static void LasTrabes(LibroDePrueba l)
    {
        var app = App(l, "TRABE");
        var ex = app.Explicacion;
        var d = EnPalabras(ex, "v52_6");
        Check("trabes: el peralte d con BUSCARV y su tabla (AN7:AP14), partido donde ya no cabe",
            d.StartsWith("[h] − [r libre] − BUSCARV([Estribo], AN7:AP14, 3, FALSO)\n− MAX(BUSCARV([Con varilla del], AN7:AP14, 3, FALSO),\n      BUSCARV(", StringComparison.Ordinal), d);
        var ldh = EnPalabras(ex, "v43_30");
        Check("trabes: la revisión de MR (-) izq en palabras: «SI([Mu(-) izq] ≤ [MR (-) izq], \"<=OK\", \"=>Replantear aceros\")»",
            ldh == "SI([Mu(-) izq] ≤ [MR (-) izq], \"<=OK\", \"=>Replantear aceros\")", ldh);
        var celdas = app.Celdas.ToDictionary(c => ExplicacionDeHoja.Id(c.Fila, c.Columna));
        Check("trabes: la D/C de los textos de la empresa: «<=OK» de MR (-) izq da Mu/MR (< 1) y «=>2 lechos o paquetes» de s libre da el mínimo entre s (> 1, rojo)",
            ex.Relaciones.GetValueOrDefault("v43_30") is > 0 and < 1 && celdas.GetValueOrDefault("v43_30")?.Estado == "cumple"
            && ex.Relaciones.GetValueOrDefault("v90_12") > 1 && celdas.GetValueOrDefault("v90_12")?.Estado == "no-cumple",
            $"MR {ex.Relaciones.GetValueOrDefault("v43_30"):0.###} ({celdas.GetValueOrDefault("v43_30")?.Texto}) · s libre {ex.Relaciones.GetValueOrDefault("v90_12"):0.###} ({celdas.GetValueOrDefault("v90_12")?.Texto})");
        Check("trabes: en las dos columnas de cálculo (el panel derecho) las revisiones también llevan D/C (20 de 33)",
            ex.Revisiones.Count >= 30 && ex.Relaciones.Count >= 18, $"{ex.Revisiones.Count} revisiones · {ex.Relaciones.Count} D/C");
    }

    // ------------------------------------------------------------------ LOSA MACIZA (una que no cumple)

    private static void LaLosa(LibroDePrueba l, string arnes)
    {
        const string hoja = "L. ENTREPISO (TABLERO 1 PB)";
        var app = App(l, hoja);
        var ex = app.Explicacion;
        Check("losa: el recubrimiento que no cumple lleva D/C 1.23 y f'c = 250 justo en 1.00",
            Cerca(ex.Relaciones.GetValueOrDefault("v41_4"), 1.23, 0.005) && Cerca(ex.Relaciones.GetValueOrDefault("v21_4"), 1.0, 0.0001),
            $"v41_4 {ex.Relaciones.GetValueOrDefault("v41_4")} · v21_4 {ex.Relaciones.GetValueOrDefault("v21_4")}");
        Check("losa: «Estado de la revisión» (HAY REVISIONES QUE NO CUMPLEN, que la página no pinta de color) no cuenta como revisión: son las 29 de la hoja",
            ex.Revisiones.All(r => r.Id != "v293_3") && ex.Revisiones.Count == 29, $"{ex.Revisiones.Count}: " + string.Join(",", ex.Revisiones.Select(r => r.Id)));

        // Los croquis de la losa van a un lado de sus datos.
        var html = GeneradorApp.Html(app, "LOSA", new[] { hoja }, oscuro: false);
        var lados = Regex.Matches(html, "<div class=\"lado-dibujo\"><div class=\"dibujo\" id=\"d\\d+\"><svg xmlns=").Count;
        Check("losa: los croquis de buen tamaño van a un lado de sus datos (la planta del tablero junto a «1. DATOS GENERALES»), con su CSS solo en las páginas con dibujos",
            lados >= 2 && html.Contains(".lado-dibujo{order:0;", StringComparison.Ordinal)
            && Regex.IsMatch(html, "<section class=\"tarjeta\" id=\"a1\"><h2>1\\. DATOS GENERALES Y MATERIALES</h2><div class=\"lado-a-lado\">"),
            $"{lados} croquis a un lado");
        ElScriptDeLaLosa(l, app, html, arnes);
    }

    private static void ElScriptDeLaLosa(LibroDePrueba l, AppDeHoja app, string html, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            return;
        }

        // Ninguna accion especial: al cargar dice NO CUMPLE y la barra lleva a la que no cumple.
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "interactiva", "losa");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "pagina.html"), html, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "pagina.json"), "{\"resultado\":\"v128_3\",\"dato\":\"v12_3\",\"valor\":\"3.9\",\"noDepende\":\"v26_3\"}", new UTF8Encoding(false));
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        l.Calc.Escribir(app.Hoja, 12, 3, "3.9", out _);
        File.WriteAllText(Path.Combine(dir, "valores0.json"), GeneradorApp.Valores(App(l, app.Hoja), anteriores), new UTF8Encoding(false));
        l.Calc.Escribir(app.Hoja, 12, 3, "3.7", out _);

        if (Correr(node, arnes, Path.Combine(dir, "pagina.html"), Path.Combine(dir, "valores0.json")) is not { } r)
        {
            return;
        }

        var c = r.GetProperty("alCargar");
        Check("node, losa: la barra de estado dice NO CUMPLE, «1 de 27 revisiones no cumplen» y gobierna el recubrimiento (D/C 1.23)",
            c.GetProperty("veredicto").GetString() == "NO CUMPLE" && c.GetProperty("estadoClase").GetString()!.Contains("eh-no-cumple", StringComparison.Ordinal)
            && c.GetProperty("estadoTexto").GetString()!.StartsWith("1 de 27 revisiones no cumplen · gobierna Recubrimiento libre", StringComparison.Ordinal)
            && c.GetProperty("estadoTexto").GetString()!.EndsWith("1.23", StringComparison.Ordinal),
            c.GetProperty("estadoTexto").GetString() ?? "-");
        Check("node, losa: la barra del recubrimiento es roja; la de f'c = 250 contra 250 (justo 1.00: un mínimo que se cumple justo) verde, y la de Mu ≤ MR (0.85) verde",
            Barra(c, "dc-v41_4") == "dc-rojo" && Barra(c, "dc-v21_4") == "dc-verde" && Barra(c, "dc-v136_4") == "dc-verde",
            Barra(c, "dc-v41_4") + " · " + Barra(c, "dc-v21_4") + " · " + Barra(c, "dc-v136_4"));
        var b = r.GetProperty("barra");
        Check("node, losa: pulsar la barra de estado lleva a la primera revisión que no cumple (su renglón)",
            b.GetProperty("malas").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "v41_4" })
            && b.GetProperty("desplazado").GetProperty("clase").GetString() == "renglon", b.ToString());
        Check("node, losa: el índice dice en cada apartado cuántas cumplen y cuántas no («2. ESPESOR…» 1 y 1)",
            c.GetProperty("indice").EnumerateArray().Any(e => e[0].GetString() == "a2" && e[1].GetString()!.EndsWith("11", StringComparison.Ordinal)),
            string.Join(" | ", c.GetProperty("indice").EnumerateArray().Take(4).Select(e => e[1].GetString())));
        Check("node, losa: nada truena y lo único que se manda a la ventana es el dato ({f, c, v})",
            r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("errInteractiva").GetArrayLength() == 0
            && r.GetProperty("enviados").EnumerateArray().All(e => e.TryGetProperty("f", out _) && e.TryGetProperty("v", out _)),
            r.GetProperty("errores").ToString() + r.GetProperty("errInteractiva").ToString());
    }

    private static string? Barra(JsonElement alCargar, string id) =>
        alCargar.GetProperty("barras").EnumerateArray().Where(x => x[0].GetString() == id).Select(x => x[1].GetString()).FirstOrDefault();

    // ------------------------------------------------------------------ celdas de otra hoja

    private static void OtraHoja(LibroDePrueba l)
    {
        var app = App(l, "DIAGRAMA");
        var ex = app.Explicacion;
        var a = EnPalabras(ex, "v31_4");
        var aux = ex.Auxiliares.Values.FirstOrDefault(x => x.Direccion == "COLUMNA!C77");
        Check("columnas, DIAGRAMA: una celda de otra hoja sale como «Hoja!Celda» con lo que muestra ahora («2 · [COLUMNA!C77]», C77 = 5.067 cm²)",
            a == "2 · [COLUMNA!C77]" && aux is not null && ex.ValoresAuxiliares.GetValueOrDefault(aux.Id) == "5.067 cm²",
            a + " · " + (aux is null ? "sin auxiliar" : ex.ValoresAuxiliares.GetValueOrDefault(aux.Id)));
    }

    // ------------------------------------------------------------------ la pagina

    private static void LaPagina(LibroDePrueba l)
    {
        var app = App(l, "CIMIENTO DE PIEDRA");
        var html = GeneradorApp.Html(app, "CIMIENTO", new[] { "CIMIENTO DE PIEDRA" }, oscuro: false);
        var oscuro = GeneradorApp.Html(app, "CIMIENTO", new[] { "CIMIENTO DE PIEDRA" }, oscuro: true);
        Check("página: trae window.__explica, la barra de estado y el panel de «¿de dónde sale?» (los llena el script)",
            html.Contains("window.__explica={", StringComparison.Ordinal) && html.Contains("<div class=\"estado-hoja\" id=\"estado\" hidden>", StringComparison.Ordinal)
            && html.Contains("<aside class=\"explica\" id=\"explica\" hidden>", StringComparison.Ordinal));
        Check("página: el índice de los apartados bajo la hoja elegida, con el id de cada apartado («1. DATOS DEL CIMIENTO» → a2)",
            Regex.IsMatch(html, "<button class=\"hoja activa\" data-hoja=\"CIMIENTO DE PIEDRA\">CIMIENTO DE PIEDRA</button><div class=\"indice\" id=\"indice\">")
            && html.Contains("<button type=\"button\" class=\"ap\" data-a=\"a2\" title=\"1. DATOS DEL CIMIENTO\">", StringComparison.Ordinal)
            && html.Contains("<section class=\"tarjeta\" id=\"a2\"><h2>1. DATOS DEL CIMIENTO</h2>", StringComparison.Ordinal));
        Check("página: el script nuevo va en el mismo <script> que el de siempre (la página sigue con dos), después de él",
            Regex.Matches(html, "<script>").Count == 2 && html.IndexOf("window.cadlink=function(v){", StringComparison.Ordinal) < html.IndexOf("var EX=window.__explica;", StringComparison.Ordinal));
        Check("página: los colores nuevos son los de STRUCTURAL DESIGN en los dos temas (ámbar #d97706 y --sb-label-orange #f0a04b; el verde y el rojo de CUMPLE)",
            html.Contains(".dc-ambar{background:#d97706;}", StringComparison.Ordinal) && oscuro.Contains(".dc-ambar{background:#f0a04b;}", StringComparison.Ordinal)
            && html.Contains(".dc-verde{background:#2e9d4a;}", StringComparison.Ordinal) && html.Contains(".dc-rojo{background:#dc2626;}", StringComparison.Ordinal)
            && oscuro.Contains(".explica{position:fixed;", StringComparison.Ordinal) && oscuro.Contains("background:#15191e;color:#e3e7ec;border:1px solid #4a5360;", StringComparison.Ordinal));

        // Los datos de la pagina: los numeros de celda de las referencias y de la red apuntan a celdas que hay.
        var datos = Datos(html);
        var n = datos.GetProperty("c").GetArrayLength();
        var malos = 0;

        foreach (var f in datos.GetProperty("f").EnumerateArray().Where(f => f.ValueKind == JsonValueKind.Array))
        {
            foreach (var r in f[1].EnumerateArray())
            {
                var k = r.ValueKind == JsonValueKind.Array ? r[0].GetInt32() : r.ValueKind == JsonValueKind.Number ? r.GetInt32() : -1;

                if (r.ValueKind != JsonValueKind.String && (k < 0 || k >= n))
                {
                    malos++;
                }
            }
        }

        Check("página: en window.__explica cada referencia y cada precedente apunta a una celda que hay, y las plantillas van una vez cada una",
            malos == 0 && datos.GetProperty("t").GetArrayLength() <= datos.GetProperty("f").EnumerateArray().Count(f => f.ValueKind == JsonValueKind.Array)
            && datos.GetProperty("gl").EnumerateArray().SelectMany(x => x.EnumerateArray()).All(x => x.GetInt32() < n),
            $"{malos} malas de {n} celdas");
    }

    private static JsonElement Datos(string html)
    {
        var i = html.IndexOf("window.__explica=", StringComparison.Ordinal) + "window.__explica=".Length;
        using var d = JsonDocument.Parse(html[i..html.IndexOf(";</script>", i, StringComparison.Ordinal)]);
        return d.RootElement.Clone();
    }

    // ------------------------------------------------------------------ los valores

    private static void LosValores(LibroDePrueba l)
    {
        const string hoja = "CIMIENTO DE PIEDRA";
        var app = App(l, hoja);
        var anteriores = new Dictionary<string, string>();
        var todo = JsonDocument.Parse(GeneradorApp.Valores(app, anteriores)).RootElement;
        Check("valores: cada revisión lleva su D/C («r»: la del terreno, 0.771) y las demás celdas van como siempre ({t, v, e, d})",
            todo.GetProperty("v68_4").TryGetProperty("r", out var r) && Cerca(r.GetDouble(), 0.771, 0.001)
            && !todo.GetProperty("v67_3").TryGetProperty("r", out _) && todo.GetProperty("v74_4").GetProperty("r").ValueKind == JsonValueKind.Null);
        l.Calc.Escribir(hoja, 18, 3, "70", out _);
        var otra = App(l, hoja);
        var cambios = JsonDocument.Parse(GeneradorApp.Valores(otra, anteriores)).RootElement;
        var ninguno = GeneradorApp.Valores(otra, anteriores);
        Check("valores: al escribir B = 70 va la D/C nueva del terreno (0.868) con su celda, y luego nada («{}»)",
            cambios.TryGetProperty("v68_4", out var c68) && Cerca(c68.GetProperty("r").GetDouble(), 0.868, 0.001) && ninguno == "{}",
            cambios.TryGetProperty("v68_4", out var x) ? x.ToString() : "sin v68_4");
        Check("valores: lo que no cambia con los datos no se vuelve a sacar al escribir uno (las mismas fórmulas en palabras)",
            ReferenceEquals(app.Explicacion.Formulas, otra.Explicacion.Formulas) && otra.Explicacion.Milisegundos < 50,
            $"{otra.Explicacion.Milisegundos:0} ms");

        // Una formula escrita en un dato («=C17*2», B = 2t) entra a la red: B ya depende de t.
        l.Calc.Escribir(hoja, 18, 3, "=C17*2", out _);
        var conFormula = App(l, hoja);
        Check("valores: una fórmula escrita en un dato se explica y entra a la red (B = 2·t: B depende de t)",
            EnPalabras(conFormula.Explicacion, "v18_3") == "[t] · 2" && conFormula.Explicacion.Precedentes.GetValueOrDefault("v18_3")?.Contains("v17_3") == true
            && !ReferenceEquals(conFormula.Explicacion.Formulas, otra.Explicacion.Formulas),
            EnPalabras(conFormula.Explicacion, "v18_3"));
        l.Calc.Escribir(hoja, 18, 3, "80", out _);
    }

    // ------------------------------------------------------------------ lo que tarda

    private static void LoQueTarda(string carpeta)
    {
        var medidas = new List<string>();
        var lento = new List<string>();

        foreach (var (archivo, hojas) in new[]
                 {
                     ("Rev. Muros.Mampo.xlsm", new[] { "ELEM. MECA.", "CS-PB", "FC-1N", "DIAGRAMA P-M", "ENTREPISO", "RESUMEN" }),
                     ("1. ANALISIS SISMICO DINAMICO.xlsm", new[] { "ESPECTRO (ER) MOC 2015", "ESPECTRO NTC 2023", "CORTANTE BASAL X" }),
                     ("COLUMNAS DE CONCRETO - NTC 2023.xlsx", new[] { "DIAGRAMA" }),
                 })
        {
            var l = Abrir(carpeta, archivo);

            foreach (var h in hojas)
            {
                var primera = App(l, h).Explicacion.Milisegundos;

                // Un dato de la hoja (un numero que usan las formulas), un 10 % mas grande.
                var dato = l.Formato.Hoja(h)!.Celdas.Where(kv => !kv.Value.EsFormula && kv.Value.Valor is double && l.Calc.EsDato(h, kv.Key.Fila, kv.Key.Columna))
                    .Select(kv => ((int Fila, int Columna, double Valor)?)(kv.Key.Fila, kv.Key.Columna, (double)kv.Value.Valor!)).FirstOrDefault();
                var reloj = Stopwatch.StartNew();

                if (dato is { } d)
                {
                    l.Calc.Escribir(h, d.Fila, d.Columna, (d.Valor * 1.1).ToString("R", System.Globalization.CultureInfo.InvariantCulture), out _);
                }

                var segunda = App(l, h);
                var total = reloj.Elapsed.TotalMilliseconds;
                medidas.Add($"{h}: la primera vez {primera:0} ms · al escribir un dato {segunda.Explicacion.Milisegundos:0} ms (con la hoja, {total:0} ms)");

                if (primera > 2000 || segunda.Explicacion.Milisegundos > 60)
                {
                    lento.Add(h);
                }
            }
        }

        foreach (var m in medidas)
        {
            Console.WriteLine("        " + m);
        }

        Check("lo que tarda en los libros grandes: la primera vez menos de 2 s por hoja y al escribir un dato menos de 60 ms (Rev. Muros, el sísmico, el diagrama de columnas)",
            lento.Count == 0, string.Join(", ", lento));
    }

    // ------------------------------------------------------------------ todas las hojas

    private static void TodasLasHojas(string carpeta)
    {
        var hojas = 0;
        var fallas = new List<string>();
        var conRevisiones = 0;

        foreach (var ruta in Directory.GetFiles(carpeta).Where(f => f.EndsWith(".xlsx", StringComparison.Ordinal) || f.EndsWith(".xlsm", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
        {
            var l = Abrir(carpeta, Path.GetFileName(ruta));

            foreach (var h in l.Formato.Hojas.Where(h => !h.Oculta))
            {
                try
                {
                    var app = App(l, h.Nombre);
                    var html = GeneradorApp.Html(app, "x", new[] { h.Nombre }, oscuro: true);

                    if (app.Celdas.Any())
                    {
                        _ = Datos(html);
                    }

                    JsonDocument.Parse(GeneradorApp.Valores(app)).Dispose();
                    var ids = Regex.Matches(html, " id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();

                    if (ids.Count > 0)
                    {
                        fallas.Add($"{Path.GetFileName(ruta)}!{h.Nombre}: ids repetidos {string.Join(",", ids.Take(3))}");
                    }

                    conRevisiones += app.Explicacion.Revisiones.Count > 0 ? 1 : 0;
                    hojas++;
                }
                catch (Exception ex) when (ex is InvalidOperationException or JsonException or ArgumentException or KeyNotFoundException)
                {
                    fallas.Add($"{Path.GetFileName(ruta)}!{h.Nombre}: {ex.Message}");
                }
            }
        }

        Check($"todas las hojas visibles se explican sin error, con sus datos en la página y sin ids repetidos ({hojas} hojas, {conRevisiones} con revisiones)",
            fallas.Count == 0 && hojas > 80, string.Join(" | ", fallas.Take(4)));
    }

    // ------------------------------------------------------------------ el script, con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var nombre in new[] { "node", "node.exe" })
            {
                var p = Path.Combine(d, nombre);

                if (File.Exists(p))
                {
                    return p;
                }
            }
        }

        return null;
    }

    private static JsonElement? Correr(string node, string arnes, string pagina, params string[] valores)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add("--interactiva");
        inicio.ArgumentList.Add(pagina);

        foreach (var v in valores)
        {
            inicio.ArgumentList.Add(v);
        }

        using var proceso = Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        try
        {
            return JsonDocument.Parse(salida.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check($"node: el script interactivo de la página corre ({Path.GetFileName(Path.GetDirectoryName(pagina))})", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    private static void ElScript(LibroDePrueba l, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        // La pagina del cimiento, B = 70 (lo que mandaria CadLink al calcular) y B otra vez en 80.
        const string hoja = "CIMIENTO DE PIEDRA";
        var app = App(l, hoja);
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "interactiva", "cimiento");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "pagina.html"), GeneradorApp.Html(app, "CIMIENTO DE PIEDRA", new[] { hoja }, oscuro: false), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "pagina.json"), "{\"resultado\":\"v67_3\",\"dato\":\"v18_3\",\"valor\":\"70\",\"noDepende\":\"v43_3\"}", new UTF8Encoding(false));
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        l.Calc.Escribir(hoja, 18, 3, "70", out _);
        File.WriteAllText(Path.Combine(dir, "valores0.json"), GeneradorApp.Valores(App(l, hoja), anteriores), new UTF8Encoding(false));
        l.Calc.Escribir(hoja, 18, 3, "80", out _);
        File.WriteAllText(Path.Combine(dir, "valores1.json"), GeneradorApp.Valores(App(l, hoja), anteriores), new UTF8Encoding(false));

        if (Correr(node, arnes, Path.Combine(dir, "pagina.html"), Path.Combine(dir, "valores0.json"), Path.Combine(dir, "valores1.json")) is not { } r)
        {
            return;
        }

        string S(JsonElement e, string k) => e.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString()! : string.Empty;

        Check("node: los dos scripts de la página cargan, lo nuevo está y nada truena",
            r.GetProperty("scripts").GetInt32() == 2 && r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("hay").GetBoolean()
            && r.GetProperty("errInteractiva").GetArrayLength() == 0, r.GetProperty("errores").ToString() + r.GetProperty("errInteractiva").ToString());
        var c = r.GetProperty("alCargar");
        Check("node: la barra de estado dice CUMPLE, «Las 3 revisiones cumplen» y la que gobierna con su D/C (Capacidad de carga, q ≤ r · 0.77)",
            c.GetProperty("estadoVisible").GetBoolean() && S(c, "veredicto") == "CUMPLE" && S(c, "estadoTexto") == "Las 3 revisiones cumplen · gobierna Capacidad de carga, q ≤ r 0.77",
            S(c, "estadoTexto"));
        Check("node: cada revisión con su barra (verde: 0.63, 0.09 y 0.77; la del lindero, N/A, sin barra) y el ancho por su D/C (0.77 de 1.5 → 51.4 %)",
            Barra(c, "dc-v55_4") == "dc-verde" && Barra(c, "dc-v62_4") == "dc-verde" && Barra(c, "dc-v68_4") == "dc-verde" && Barra(c, "dc-v74_4") is null
            && c.GetProperty("barras").EnumerateArray().Any(x => x[0].GetString() == "dc-v68_4" && x[2].GetString() == "width:51.4%"),
            c.GetProperty("barras").ToString());
        Check("node: el bloque RESULTADO dice la revisión que gobierna, su apartado y su D/C",
            S(c, "gobierna").StartsWith("Revisión que gobiernaCapacidad de carga, q ≤ r 0.776. PRESIÓN SOBRE EL TERRENO", StringComparison.Ordinal), S(c, "gobierna"));
        Check("node: el índice trae los 12 apartados, con sus revisiones que cumplen («4. GEOMETRÍA…» 1) y el primero resaltado al cargar",
            c.GetProperty("indice").GetArrayLength() == 12 && c.GetProperty("indice")[5][1].GetString()!.EndsWith(")1", StringComparison.Ordinal) && c.GetProperty("indice")[0][2].GetBoolean(),
            c.GetProperty("indice").ToString());

        var p = r.GetProperty("panel");
        var formula = p.GetProperty("formula").EnumerateArray().Select(x => x.GetString()).ToList();
        Check("node: pulsar q abre «¿De dónde sale?»: su fórmula en palabras, la misma con los valores de ahora y el resultado con su unidad",
            p.GetProperty("visible").GetBoolean() && S(p, "abierto") == "v67_3" && S(p, "titulo") == "Presión de diseño, q = (Pu + FC·W)/B"
            && formula.SequenceEqual(new[] { "Carga vertical de diseño al desplante / (B / 100)", "6.167 / (80 / 100)", "7.71 t/m²" }),
            string.Join(" | ", formula));
        Check("node: el panel trae la nota de la hoja, lo que usa (B con «ir al dato», la carga con su «¿de dónde sale?») y los 10 datos de los que depende",
            S(p, "texto").Contains("Nota de la hoja:Repartida en el ancho de la base, como el motor", StringComparison.Ordinal)
            && S(p, "texto").Contains("B Ancho de la base (desplante), B = 80 cm ir al dato", StringComparison.Ordinal)
            && S(p, "texto").Contains("¿de dónde sale?", StringComparison.Ordinal) && S(p, "texto").Contains("Depende de 10 datos de esta hoja", StringComparison.Ordinal),
            S(p, "texto"));
        Check("node: mientras está abierto, q va resaltado y lo que usa (C66 y B) con su marco",
            p.GetProperty("seleccionado").GetBoolean() && p.GetProperty("usados").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x).SequenceEqual(new[] { "v18_3", "v66_3" }));

        var ir = r.GetProperty("irAlDato");
        var afectados = ir.GetProperty("afectados").EnumerateArray().Select(x => x.GetString()).ToList();
        Check("node: «ir al dato» lleva a B (su renglón, arriba), lo resalta un momento y le pone el foco",
            ir.GetProperty("hayBoton").GetBoolean() && ir.GetProperty("desplazado").GetProperty("clase").GetString() == "renglon" && S(ir, "foco") == "v18_3"
            && ir.GetProperty("senalado").GetBoolean() && !ir.GetProperty("senaladoDespues").GetBoolean(), ir.ToString());
        Check("node: con el foco en B se marcan los 31 resultados que mueve (q, su revisión, el estado global…; no FR) y la barra dice cuántos",
            S(ir, "mueve") == "«B» mueve 31 resultados y 4 revisiones de esta hoja: van marcados en azul, y sus apartados en el índice"
            && new[] { "v67_3", "v68_4", "v7_3", "v55_4" }.All(afectados.Contains) && !ir.GetProperty("noDependeMarcado").GetBoolean(),
            S(ir, "mueve"));
        Check("node: en el índice se marcan los apartados donde están (RESULTADO, 4, 5, 6, 7 y 10)",
            ir.GetProperty("apartadosMarcados").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "a1", "a5", "a6", "a7", "a8", "a11" }),
            ir.GetProperty("apartadosMarcados").ToString());

        var cambio = r.GetProperty("cambio");
        Check("node: escribir B = 70 manda a la ventana solo el dato de siempre ({f: 18, c: 3, v: 70})",
            r.GetProperty("mandado").GetArrayLength() == 1 && r.GetProperty("mandado")[0].ToString() == "{\"f\":18,\"c\":3,\"v\":\"70\"}"
            && r.GetProperty("enviados").GetArrayLength() == 1, r.GetProperty("enviados").ToString());
        Check("node: al llegar el cálculo, q (7.71 → 8.68) destella, queda marcado y con el ratón encima dice «antes: 7.71 t/m² · cambió con «B»»",
            S(cambio, "antes") == "7.71 t/m²" && S(cambio, "despues") == "8.68 t/m²" && cambio.GetProperty("destella").GetBoolean() && cambio.GetProperty("cambiado").GetBoolean()
            && S(cambio, "titulo") == "antes: 7.71 t/m² · cambió con «B»" && cambio.GetProperty("destellan").GetInt32() >= 15,
            cambio.ToString());
        Check("node: el destello dura un momento (a los 1.6 s ya no) y la marca de «cambió» se queda hasta el siguiente dato",
            cambio.GetProperty("yaNoDestella").GetBoolean() && cambio.GetProperty("sigueCambiado").GetBoolean());
        Check("node: el panel abierto se pone al día solo (6.079 / (70 / 100) = 8.68 t/m², «Antes del último dato: 7.71 t/m²») y la barra de estado también (0.87)",
            cambio.GetProperty("panelFormula").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "Carga vertical de diseño al desplante / (B / 100)", "6.079 / (70 / 100)", "8.68 t/m²" })
            && S(cambio, "panelTexto").Contains("Antes del último dato: 7.71 t/m²", StringComparison.Ordinal) && S(cambio, "estadoTexto").EndsWith("0.87", StringComparison.Ordinal),
            cambio.GetProperty("panelFormula").ToString() + " · " + S(cambio, "estadoTexto"));
        Check("node: al quitar el foco de B ya no se marca nada",
            r.GetProperty("sinFoco").GetProperty("afectados").GetInt32() == 0 && r.GetProperty("sinFoco").GetProperty("mueveOculto").GetBoolean());

        var b = r.GetProperty("barra");
        Check("node: con todas cumpliendo, pulsar la barra de estado lleva a la que gobierna (el terreno)",
            b.GetProperty("malas").GetArrayLength() == 0 && S(b, "gobierna") == "v68_4" && b.GetProperty("desplazado").GetProperty("clase").GetString() == "renglon", b.ToString());
        var lista = r.GetProperty("lista");
        Check("node: «Revisiones» abre la lista, de mayor a menor D/C (terreno 0.87, escarpio 0.50, corona 0.09); pulsar una lleva a su renglón y cierra la lista",
            lista.GetProperty("visible").GetBoolean() && lista.GetProperty("items").EnumerateArray().Select(x => x[0].GetString()).SequenceEqual(new[] { "v68_4", "v55_4", "v62_4" })
            && lista.GetProperty("desplazado").GetProperty("clase").GetString() == "renglon" && lista.GetProperty("cerrada").GetBoolean(),
            lista.GetProperty("items").ToString());
        var indice = r.GetProperty("indice");
        Check("node: pulsar un apartado del índice lleva a él y al desplazarse se resalta el que se está viendo (arriba de todo, el primero)",
            S(indice, "pulsado") == "a2" && indice.GetProperty("desplazado").GetProperty("id").GetString() == "a2" && S(indice, "activo") == "a2" && S(indice, "activoArriba") == "a0",
            indice.ToString());
        var vuelta = r.GetProperty("vuelta");
        Check("node: Escape cierra el panel; con el cálculo siguiente lo marcado antes se quita y se marca lo nuevo (q vuelve a 7.71, «antes: 8.68 t/m²»)",
            r.GetProperty("cerrado").GetBoolean() && S(vuelta, "texto") == "7.71 t/m²" && S(vuelta, "titulo") == "antes: 8.68 t/m²", vuelta.ToString());
    }

    /// <summary>Las revisiones en tablas (Rev. Muros, CS-PB): su D/C va como una raya chica en la celda.</summary>
    private static void LasTablas(LibroDePrueba l, string arnes)
    {
        const string hoja = "CS-PB";
        var app = App(l, hoja);
        var ex = app.Explicacion;
        var enTablas = ex.Revisiones.Count(r => !r.Resumen && ex.Relaciones.ContainsKey(r.Id));
        Check("muros, CS-PB: las revisiones de las tablas (PASA / NO PASA por muro) con su D/C y con el muro en su etiqueta",
            enTablas >= 20 && ex.Revisiones.Any(r => Regex.IsMatch(r.Etiqueta, @" · M\d+[XY]$")), $"{enTablas} con D/C · {string.Join(" | ", ex.Revisiones.Take(3).Select(r => r.Etiqueta))}");

        if (Node() is not { } node || !File.Exists(arnes))
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "interactiva", "muros");
        Directory.CreateDirectory(dir);
        var r0 = ex.Revisiones.First(r => ex.Relaciones.ContainsKey(r.Id));
        File.WriteAllText(Path.Combine(dir, "pagina.html"), GeneradorApp.Html(app, "MUROS", new[] { hoja }, oscuro: true), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "pagina.json"), "{\"resultado\":\"" + r0.Id + "\",\"dato\":\"v7_12\",\"valor\":\"1\",\"noDepende\":\"\"}", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "valores0.json"), "{}", new UTF8Encoding(false));

        if (Correr(node, arnes, Path.Combine(dir, "pagina.html"), Path.Combine(dir, "valores0.json")) is not { } res)
        {
            return;
        }

        var barras = res.GetProperty("alCargar").GetProperty("barras").EnumerateArray().ToList();
        Check("node, muros: en las tablas la D/C va como raya chica bajo el PASA / NO PASA (en-tabla), roja en los que no pasan",
            barras.Count >= 20 && barras.All(x => x[3].GetString()!.Contains("en-tabla", StringComparison.Ordinal)) && barras.Any(x => x[1].GetString() == "dc-rojo")
            && res.GetProperty("errInteractiva").GetArrayLength() == 0 && res.GetProperty("errores").GetArrayLength() == 0,
            $"{barras.Count} barras · {res.GetProperty("errores")} {res.GetProperty("errInteractiva")}");
    }
}
