using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [9] EL DIAGRAMA DE INTERACCION 3D EN LA VISTA DE LA HOJA (EL BLOQUE CadLink_3D)
//
//  Con dos libros de prueba de tools/prueba-memorias/datos:
//    - ejemplo.xlsx, el de tools/hojas_ntc/ejemplo.py tal cual («python3 tools/hojas_ntc/ejemplo.py
//      tools/prueba-memorias/datos/ejemplo.xlsx»): columna rectangular de 40 × 60 con 4 #6, dos
//      demandas sin D/C, la vista en EJEMPLO!H31:J31 y una grafica con una serie de solo puntos;
//    - ejemplo-colores.xlsx, de datos/ejemplo_colores.py (con libro.py): una columna circular con
//      zunchos, una grafica con #N/A en medio y al final, y los colores oscuros en CadLink_Colores.
//  Lo que hace la ventana se repite aqui: un boton manda {f, c, v} y la ventana lo escribe en la
//  hoja que se ve (LibroCalculo.Escribir), vuelve a armar la app y, con la misma firma, manda
//  GeneradorApp.Valores. Los libros se cambian en memoria: los archivos no se tocan.
// ============================================================================

internal static class PruebaFigura3D
{
    private const string Hoja = "EJEMPLO";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private sealed record LibroDePrueba(LibroCalculo Calc, LibroConFormato Formato);

    private static LibroDePrueba Abrir(string ruta) => new(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta));

    private static AppDeHoja App(LibroDePrueba l, string hoja = Hoja, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null) =>
        AppDeHoja.Armar(l.Calc, l.Formato, hoja, "ejemplo.xlsx", null, vivos);

    private static string Pagina(AppDeHoja app, bool oscuro = false) => GeneradorApp.Html(app, "EJEMPLO", new[] { app.Hoja }, oscuro);

    private static JsonElement Json(string s) => JsonDocument.Parse(s).RootElement;

    /// <summary>El texto de la pagina como se lee: WebUtility.HtmlEncode escribe «ó», «·» y «×» como «&amp;#243;»…</summary>
    private static string Leido(string html) => WebUtility.HtmlDecode(html);

    /// <summary>Los botones del diagrama en la pagina, por su accion (izq, der, sube, baja, inicio, ant, sig): sus atributos.</summary>
    private static Dictionary<string, string> Botones(string html) =>
        Regex.Matches(html, "<button type=\"button\" class=\"b3d\" data-a=\"(\\w+)\"([^>]*)>")
            .GroupBy(m => m.Groups[1].Value).ToDictionary(g => g.Key, g => g.First().Groups[2].Value);

    private static string Escrito(string html, string accion) =>
        Botones(html).TryGetValue(accion, out var a)
            ? (Regex.Match(a, "data-f=\"(\\d+)\" data-c=\"(\\d+)\" data-v=\"([^\"]*)\"") is { Success: true } m
                ? $"{m.Groups[1].Value},{m.Groups[2].Value}={m.Groups[3].Value}" + (a.Contains("data-sigue", StringComparison.Ordinal) ? "+" : string.Empty)
                : a.Contains(" disabled", StringComparison.Ordinal) ? "apagado" : "?")
            : "no está";

    public static void Todo(string datos, string carpetaHojas, Action<string, bool, string> check)
    {
        _check = check;
        var ejemplo = Path.Combine(datos, "ejemplo.xlsx");
        var colores = Path.Combine(datos, "ejemplo-colores.xlsx");
        Check("los libros de prueba están en tools/prueba-memorias/datos (ejemplo.xlsx de tools/hojas_ntc/ejemplo.py y ejemplo-colores.xlsx)",
            File.Exists(ejemplo) && File.Exists(colores), datos);

        if (!File.Exists(ejemplo) || !File.Exists(colores))
        {
            return;
        }

        LaParte(ejemplo);
        LosBotones(ejemplo);
        ValoresYCache(ejemplo);
        RelacionesDeLaHoja(ejemplo);
        BloqueRoto(ejemplo);
        ElTema(ejemplo);
        ConExcel(ejemplo);
        Circular(colores);
        SoloPuntos(ejemplo, colores);
        SinBloque(carpetaHojas);
        ElScript(ejemplo, Path.Combine(datos, "..", "js", "pagina.js"));
    }

    // ------------------------------------------------------------------------------------

    /// <summary>node, si esta (la variable NODE o el PATH); sin node no se prueba el script de la pagina.</summary>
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

    /// <summary>
    /// El script de la pagina con node (js/pagina.js, un DOM de mentira): la caja de un dato, los
    /// botones del diagrama uno a la vez, el dibujo nuevo que llega con cadlink() junto con una celda y
    /// una grafica, la vista inicial en dos pasos y el reenvio si el dibujo no llega.
    /// </summary>
    private static void ElScript(string ruta, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        // Lo que la ventana mandaria: la pagina y tres veces los valores que cambian.
        var l = Abrir(ruta);
        var app = App(l);
        var html = Pagina(app);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        l.Calc.Escribir(Hoja, 31, 8, "-60", out _);
        l.Calc.Escribir(Hoja, 13, 3, "45", out _);
        l.Calc.Escribir(Hoja, 44, 9, "=NA()", out _);
        var v0 = GeneradorApp.Valores(App(l), anteriores);
        l.Calc.Escribir(Hoja, 31, 8, "-30", out _);
        l.Calc.Escribir(Hoja, 31, 9, "46", out _);
        var v1 = GeneradorApp.Valores(App(l), anteriores);
        l.Calc.Escribir(Hoja, 31, 8, "-45", out _);
        var v2 = GeneradorApp.Valores(App(l), anteriores);

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "script");
        Directory.CreateDirectory(dir);
        var archivos = new[] { ("pagina.html", html), ("valores0.json", v0), ("valores1.json", v1), ("valores2.json", v2) }
            .Select(x =>
            {
                var p = Path.Combine(dir, x.Item1);
                File.WriteAllText(p, x.Item2, new UTF8Encoding(false));
                return p;
            }).ToList();

        var inicio = new System.Diagnostics.ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        archivos.ForEach(inicio.ArgumentList.Add);
        using var proceso = System.Diagnostics.Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(60_000))
        {
            proceso.Kill(true);
        }

        JsonElement r;

        try
        {
            r = Json(salida.Result);
        }
        catch (JsonException)
        {
            Check("el script de la página corre en node", false, (salida.Result + " " + errores.Result).Trim());
            return;
        }

        string M(string k) => r.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Object
            ? $"{x.GetProperty("f").GetInt32()},{x.GetProperty("c").GetInt32()}={x.GetProperty("v").GetString()}"
            : "nada";

        Check("node: los dos scripts de la página cargan y nada truena (las gráficas se dibujan al cargar)",
            r.GetProperty("scripts").GetInt32() == 2 && r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("graficaAlCargar").GetProperty("svg").GetBoolean(),
            r.GetProperty("errores").ToString());
        Check("node: la serie de solo puntos se dibuja sin línea y con sus marcadores (una línea, seis marcas rojas con borde 111111)",
            r.GetProperty("graficaAlCargar").GetProperty("lineas").GetInt32() == 1 && r.GetProperty("graficaAlCargar").GetProperty("marcasRojas").GetInt32() == 6,
            r.GetProperty("graficaAlCargar").ToString());
        Check("node: la caja de un dato sigue mandando {f, c, v} (b = 45 en C13)", M("dato") == "13,3=45", M("dato"));
        Check("node: ▶ manda su celda de la vista con el mismo enviar ({f: 31, c: 8, v: −60}) y la página espera el dibujo",
            M("der") == "31,8=-60" && r.GetProperty("ocupado").GetBoolean(), M("der"));
        Check("node: lo que se pulsa mientras llega el dibujo no se manda todavía", r.GetProperty("mientrasLlega").GetInt32() == 0);
        Check("node: cadlink() con el diagrama, una celda y la gráfica: el manejador del diagrama no rompe los de las celdas",
            r.GetProperty("dibujoNuevo").GetBoolean() && r.GetProperty("celdaAlDia").GetBoolean() && r.GetProperty("libre").GetBoolean());
        Check("node: el #N/A que llega corta la línea en la gráfica nueva (dos tramos) y su punto ya no va (cinco marcas)",
            r.GetProperty("graficaNueva").GetProperty("lineas").GetInt32() == 2 && r.GetProperty("graficaNueva").GetProperty("marcasRojas").GetInt32() == 5,
            r.GetProperty("graficaNueva").ToString());
        Check("node: lo que se pulsó mientras tanto (◀) se pulsa sobre el dibujo nuevo tras la pausa, con su valor nuevo (−60 + 15)",
            r.GetProperty("antesDeLaPausa").GetInt32() == 0 && M("elGuardado") == "31,8=-45", M("elGuardado"));
        Check("node: la vista inicial manda el azimut y, sobre el dibujo nuevo, la elevación",
            M("inicio1") == "31,8=-45" && r.GetProperty("inicioAntesDeLaPausa").GetInt32() == 0 && M("inicio2") == "31,9=26", M("inicio1") + " · " + M("inicio2"));
        Check("node: si el dibujo no llega (otra cosa sí), se manda otra vez a los 2.5 s y luego se deja",
            r.GetProperty("otraCosaNoLibera").GetBoolean() && r.GetProperty("reenviado").GetBoolean() && r.GetProperty("sinMas").GetBoolean());
    }

    // ------------------------------------------------------------------------------------

    /// <summary>La parte en el apartado del ancla, con la seccion, las demandas y la vista de la hoja; y la pagina.</summary>
    private static void LaParte(string ruta)
    {
        var l = Abrir(ruta);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var app = App(l);
        var tiempo = reloj.Elapsed.TotalMilliseconds;
        var f = app.Figura;
        Check("ejemplo: la hoja trae el diagrama 3D (el ancla CadLink_3D está en EJEMPLO!B30)", f is { Fila: 30, Columna: 2, Diagrama: not null, Aviso: null },
            f?.Aviso ?? "sin figura");

        if (f?.Diagrama is not { } d)
        {
            return;
        }

        var bloque = app.Bloques.FirstOrDefault(b => b.Partes.Contains(f));
        var i = bloque?.Partes.IndexOf(f) ?? -1;
        Check("va en el apartado del ancla («3. FUNCIONES DE RANGOS»), después del renglón 30 y antes del 31",
            bloque is { Titulo: "3. FUNCIONES DE RANGOS" } && i > 0 && i + 1 < bloque.Partes.Count
            && bloque.Partes[i - 1] is RenglonApp { Fila: 30 } && bloque.Partes[i + 1] is RenglonApp { Fila: 31 },
            $"{bloque?.Titulo} · {i}");
        Check("la sección sale de las fórmulas de la hoja: rectangular de 40 × 60 con 4 #6 desde la esquina, f'c = 250 y fy = 4 200, de diseño",
            d.Seccion.Ag == 2400 && d.Seccion.Barras.Count == 4 && Math.Abs(d.Seccion.Ast - (Math.PI * 1.905 * 1.905)) < 1e-9
            && d.Seccion.Barras.Min(b => b.X) == -14 && d.Seccion.Barras.Max(b => b.Y) == 24 && d.Seccion.Concreto.Fc == 250 && d.Seccion.Acero.Fy == 4200
            && d.Tipo == TipoDeResistencia.Diseno && d.Malla.Count == 36 && d.Malla[0].Count == 32,
            $"Ag {d.Seccion.Ag} · {d.Seccion.Barras.Count} barras · Ast {d.Seccion.Ast}");
        Check("las demandas: COMB1 (100 t, 5 y 2 t·m) y COMB2 (50 t, 15 y −3 t·m), en kg y kg-cm, con las D/C del motor",
            d.Demandas.Count == 2 && d.Demandas[0].Demanda == new CadLink.Diseno.Graficos.DemandaDeInteraccion("COMB1", 100_000, 500_000, 200_000)
            && d.Demandas[1].Demanda == new CadLink.Diseno.Graficos.DemandaDeInteraccion("COMB2", 50_000, 1_500_000, -300_000) && f.RelacionesDeLaHoja == 0,
            string.Join(" / ", d.Demandas.Select(x => x.Etiqueta)));
        Check("el título (su fórmula: «Columna 40 × 60») y la vista de la hoja (azimut −45°, elevación 26°, la demanda 1)",
            f.Titulo == "Columna 40 × 60" && f.Azimut == -45 && f.Elevacion == 26 && f.Resaltada == 0, $"{f.Titulo} · {f.Azimut} · {f.Elevacion} · {f.Resaltada}");
        Check("las celdas de la vista (EJEMPLO!H31:J31, fuera del área de impresión) son las de los botones",
            f.CeldaAzimut == (31, 8) && f.CeldaElevacion == (31, 9) && f.CeldaDemanda == (31, 10) && f.SinBotones is null, f.SinBotones ?? string.Empty);
        Check("y no son datos de la app (no salen como cajas: están fuera del área de impresión)", !app.Celdas.Any(c => c.Fila == 31 && c.Columna >= 8));
        Console.WriteLine($"        ejemplo: la hoja con su diagrama se arma en {tiempo:0} ms (la primera vez, con la superficie)");

        var html = Pagina(app);
        Check("la página trae el recuadro del diagrama donde va: entre el renglón 30 y el 31",
            html.IndexOf("id=\"v30_3\"", StringComparison.Ordinal) is var a && html.IndexOf("<div class=\"figura3d\" id=\"f3d\">", StringComparison.Ordinal) is var b
            && html.IndexOf("id=\"v31_3\"", StringComparison.Ordinal) is var c && a > 0 && a < b && b < c, string.Empty);
        Check("con los dos SVG del motor en línea: la 3D (36·31 caras de la superficie y un punto por demanda) y el contorno a la Pu",
            Regex.Matches(html, "<svg xmlns=").Count == 2 && Regex.Matches(html, "<polygon class=\"superficie\"").Count == 36 * 31
            && Regex.Matches(html, "<circle class=\"demandas\"").Count == 2 && html.Contains("<polygon class=\"contorno\"", StringComparison.Ordinal)
            && html.Contains("P-MX-MY · Pu = 100.0 t", StringComparison.Ordinal),
            $"{Regex.Matches(html, "<svg xmlns=").Count} svg · {Regex.Matches(html, "<polygon class=\"superficie\"").Count} caras");
        var texto = Leido(html);
        Check("sin los id del SVG repetidos («fondo», «primitivas») y con su nombre para los lectores de pantalla",
            !html.Contains("id=\"fondo\"", StringComparison.Ordinal) && !html.Contains("id=\"primitivas\"", StringComparison.Ordinal)
            && texto.Contains("role=\"img\" aria-label=\"Superficie de interacción 3D de Columna 40 × 60\"", StringComparison.Ordinal));
        Check("el resumen del motor y la demanda resaltada («1 de 2 · COMB1 · Pu = 100.0 t …»)",
            texto.Contains("Superficie de diseño: FR de la tabla 3.8.2.2", StringComparison.Ordinal) && texto.Contains("Gobierna: ", StringComparison.Ordinal)
            && Regex.IsMatch(texto, "<span class=\"f3d-dem (cumple|no-cumple)\">1 de 2 · COMB1 · Pu = 100.0 t"));
        Check("y el script que manda los botones con el mismo enviar que los datos y recibe el dibujo nuevo",
            html.Contains("f3Mandar({f:+b.dataset.f,c:+b.dataset.c,v:b.dataset.v})", StringComparison.Ordinal)
            && html.Contains("if(id==='f3d'){ f3Nuevo(v[id].h); return; }", StringComparison.Ordinal)
            && html.Contains("if(GR[id]){ GR[id].s=v[id].s; dibujar(id); return; }", StringComparison.Ordinal));
        Check("en el resto de las hojas del libro no hay diagrama (la oculta del bloque tampoco)", App(l, "_CADLINK3D").Figura is null);
    }

    /// <summary>Los botones: la celda de la vista que les toca y el valor que escriben, como lo haria la ventana.</summary>
    private static void LosBotones(string ruta)
    {
        var l = Abrir(ruta);

        string Pulsar(int columna, string valor)
        {
            // Lo que hace la ventana con {f, c, v}: lo escribe en la hoja que se ve.
            l.Calc.Escribir(Hoja, 31, columna, valor, out var error);
            return error ?? string.Empty;
        }

        var html = Pagina(App(l));
        var b = Botones(html);
        Check("siete botones: girar ◀ ▶, subir y bajar, la vista inicial y la demanda anterior y la siguiente",
            b.Keys.OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(new[] { "ant", "baja", "der", "inicio", "izq", "sig", "sube" }), string.Join(",", b.Keys));
        Check("cada uno con el renglón y la columna de su celda de la vista y el valor que escribe: ◀ azimut −45 + 15, ▶ −45 − 15",
            Escrito(html, "izq") == "31,8=-30" && Escrito(html, "der") == "31,8=-60", Escrito(html, "izq") + " / " + Escrito(html, "der"));
        Check("▲ y ▼: elevación 26 ± 10 en la celda de al lado", Escrito(html, "sube") == "31,9=36" && Escrito(html, "baja") == "31,9=16",
            Escrito(html, "sube") + " / " + Escrito(html, "baja"));
        Check("la demanda anterior y la siguiente (de dos, desde la 1): las dos a la 2", Escrito(html, "ant") == "31,10=2" && Escrito(html, "sig") == "31,10=2",
            Escrito(html, "ant") + " / " + Escrito(html, "sig"));
        Check("la vista inicial, apagada en la vista inicial", Escrito(html, "inicio") == "apagado" && Leido(b["inicio"]).Contains("Ya está en la vista inicial", StringComparison.Ordinal));

        var error = Pulsar(8, "-60");
        var f = App(l).Figura!;
        html = Pagina(App(l));
        Check("al pulsar ▶ la ventana escribe −60 en H31 y el dibujo gira: azimut −60°, y los botones siguen de ahí (◀ −45, ▶ −75)",
            error.Length == 0 && f.Azimut == -60 && Escrito(html, "izq") == "31,8=-45" && Escrito(html, "der") == "31,8=-75"
            && html.Contains("azimut \u221260° · elevación 26°", StringComparison.Ordinal), error + " " + Escrito(html, "der"));
        Check("y la vista inicial vuelve el azimut a −45 (la elevación ya está)", Escrito(html, "inicio") == "31,8=-45", Escrito(html, "inicio"));

        Pulsar(9, "46");
        html = Pagina(App(l));
        Check("con las dos cambiadas, la vista inicial lleva primero el azimut y data-sigue (la página la vuelve a pulsar)",
            Escrito(html, "inicio") == "31,8=-45+", Escrito(html, "inicio"));
        Pulsar(8, "-45");
        html = Pagina(App(l));
        Check("y sobre el dibujo nuevo, la elevación (26), ya sin data-sigue", Escrito(html, "inicio") == "31,9=26", Escrito(html, "inicio"));

        Pulsar(8, "175");
        Pulsar(9, "85");
        html = Pagina(App(l));
        Check("el azimut da la vuelta: 175 + 15 = 190 → −170; y la elevación no pasa de 89",
            Escrito(html, "izq") == "31,8=-170" && Escrito(html, "sube") == "31,9=89", Escrito(html, "izq") + " / " + Escrito(html, "sube"));
        Pulsar(9, "89");
        html = Pagina(App(l));
        Check("en 89° ▲ va apagado (no haría nada: la página se quedaría esperando un dibujo que no llega)",
            Escrito(html, "sube") == "apagado" && Escrito(html, "baja") == "31,9=79", Escrito(html, "sube"));

        Pulsar(10, "2");
        f = App(l).Figura!;
        html = Pagina(App(l));
        Check("la demanda 2 resaltada: su contorno, su etiqueta y la siguiente da la vuelta a la 1",
            f.Resaltada == 1 && Escrito(html, "sig") == "31,10=1" && html.Contains("P-MX-MY · Pu = 50.0 t", StringComparison.Ordinal)
            && Regex.IsMatch(Leido(html), "<span class=\"f3d-dem (cumple|no-cumple)\">2 de 2 · COMB2"), Escrito(html, "sig"));
        Pulsar(10, "7");
        Check("una demanda que no existe (7 de 2) resalta la que gobierna", App(l).Figura!.Resaltada == App(l).Figura!.Diagrama!.IndiceDelGobernante);
        Pulsar(8, "hola");
        f = App(l).Figura!;
        Check("un azimut que no es número no impide dibujar: va el inicial y se dice", f.Diagrama is not null && f.Azimut == -45
                                                                                      && f.Notas.Any(n => n.Contains("azimut", StringComparison.Ordinal)),
            string.Join(" / ", f.Notas));
    }

    /// <summary>Valores: el dibujo va cuando cambia la vista, una demanda o la seccion, y no si nada cambio; el cache.</summary>
    private static void ValoresYCache(string ruta)
    {
        var l = Abrir(ruta);
        var app0 = App(l);
        _ = Pagina(app0);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app0, anteriores);
        var nada = GeneradorApp.Valores(App(l), anteriores);
        Check("sin cambios Valores no manda nada (tampoco el diagrama)", nada == "{}", nada.Length > 80 ? nada[..80] : nada);

        l.Calc.Escribir(Hoja, 31, 8, "-60", out _);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var app1 = App(l);
        var cambios = GeneradorApp.Valores(app1, anteriores);
        var tiempo = reloj.Elapsed.TotalMilliseconds;
        var j1 = Json(cambios);
        Check("al girar (azimut −60) la firma no cambia y Valores manda el diagrama completo, con sus dibujos y sus botones",
            app1.Firma == app0.Firma && j1.EnumerateObject().Select(p => p.Name).SequenceEqual(new[] { "f3d" })
            && j1.GetProperty("f3d").GetProperty("h").GetString() is { } h1 && h1.Contains("<svg xmlns=", StringComparison.Ordinal)
            && h1.Contains("azimut \u221260°", StringComparison.Ordinal) && h1.Contains("data-a=\"der\" data-f=\"31\" data-c=\"8\" data-v=\"-75\"", StringComparison.Ordinal),
            string.Join(",", j1.EnumerateObject().Select(p => p.Name)));
        Console.WriteLine($"        ejemplo: girar (armar la hoja, la vista y el JSON del dibujo, {cambios.Length / 1024} KB) tarda {tiempo:0} ms");
        Check("girar no vuelve a calcular nada: la misma superficie y el mismo diagrama con sus demandas (del caché)",
            ReferenceEquals(app1.Figura!.Diagrama!.Superficie, app0.Figura!.Diagrama!.Superficie) && ReferenceEquals(app1.Figura.Diagrama, app0.Figura.Diagrama));
        Check("y la vez siguiente, sin cambios, nada", GeneradorApp.Valores(App(l), anteriores) == "{}");

        // Una demanda: la Pu de COMB1 (la hoja oculta del bloque, _CADLINK3D!B22) de 100 a 120 t.
        l.Calc.Escribir("_CADLINK3D", 22, 2, "120", out _);
        var app2 = App(l);
        var j2 = Json(GeneradorApp.Valores(app2, anteriores));
        Check("al cambiar una demanda (la Pu de COMB1, 120 t) va el diagrama nuevo",
            j2.TryGetProperty("f3d", out var f2) && f2.GetProperty("h").GetString()!.Contains("Pu = 120.0 t", StringComparison.Ordinal)
            && app2.Figura!.Diagrama!.Demandas[0].Demanda.Pu == 120_000);
        Check("con la misma superficie: solo se revisan las demandas",
            ReferenceEquals(app2.Figura!.Diagrama!.Superficie, app0.Figura.Diagrama.Superficie) && !ReferenceEquals(app2.Figura.Diagrama, app0.Figura.Diagrama));

        // La seccion: b = 45 cm cambia la superficie y los resultados de la hoja.
        l.Calc.Escribir(Hoja, 13, 3, "45", out _);
        var app3 = App(l);
        var j3 = Json(GeneradorApp.Valores(app3, anteriores));
        Check("al cambiar un dato de la sección (b = 45 cm) va otra superficie con los resultados que cambian (Ag)",
            j3.TryGetProperty("f3d", out _) && j3.TryGetProperty("v20_3", out _) && app3.Figura!.Diagrama!.Seccion.Ag == 45 * 60
            && !ReferenceEquals(app3.Figura.Diagrama.Superficie, app0.Figura.Diagrama.Superficie) && app3.Figura.Titulo == "Columna 45 × 60",
            string.Join(",", j3.EnumerateObject().Select(p => p.Name)));
        l.Calc.Escribir(Hoja, 13, 3, "40", out _);
        var app4 = App(l);
        GeneradorApp.Valores(app4, anteriores);
        Check("y al volver a 40 cm sale del caché la superficie de antes", ReferenceEquals(app4.Figura!.Diagrama!.Superficie, app0.Figura.Diagrama.Superficie));

        l.Calc.Escribir(Hoja, 17, 3, "MEDIA", out _);
        var j5 = Json(GeneradorApp.Valores(App(l), anteriores));
        Check("un dato que no toca el diagrama (la ductilidad) manda sus valores y no el diagrama",
            j5.EnumerateObject().Any() && !j5.TryGetProperty("f3d", out _), string.Join(",", j5.EnumerateObject().Select(p => p.Name)));
        Check("sin «anteriores» Valores manda todo, el diagrama también", Json(GeneradorApp.Valores(App(l))).TryGetProperty("f3d", out _));
    }

    /// <summary>Las D/C de la hoja: el color de cada punto y los numeros son los de su tabla.</summary>
    private static void RelacionesDeLaHoja(string ruta)
    {
        var l = Abrir(ruta);
        var motor = App(l).Figura!.Diagrama!;
        var (m0, m1) = (motor.Demandas[0].Relacion, motor.Demandas[1].Relacion);
        l.Calc.Escribir("_CADLINK3D", 22, 5, "0.5", out _);
        l.Calc.Escribir("_CADLINK3D", 23, 5, "1.25", out _);
        var f = App(l).Figura!;
        var d = f.Diagrama!;
        Check("las D/C son las de la hoja (0.50 y 1.25), no las del motor", d.Demandas[0].Relacion == 0.5 && d.Demandas[1].Relacion == 1.25
                                                                           && Math.Abs(m0 - 0.5) > 0.01 && Math.Abs(m1 - 1.25) > 0.01 && f.RelacionesDeLaHoja == 2,
            $"motor: {m0:0.000} y {m1:0.000}");
        Check("con ellas COMB2 no cumple y gobierna, con la misma superficie", !d.Demandas[1].Cumple && d.IndiceDelGobernante == 1
                                                                           && ReferenceEquals(d.Superficie, motor.Superficie));
        l.Calc.Escribir(Hoja, 31, 8, "-30", out _);
        Check("con las D/C de la hoja, girar también da el mismo diagrama (del caché, sin volver a revisar nada)", ReferenceEquals(App(l).Figura!.Diagrama, d));
        var html = Pagina(App(l));
        Check("en la página: el punto de COMB2 en rojo, su D/C en el resumen y «Las D/C son las de la hoja»",
            Regex.Matches(html, "<circle class=\"demandas\"[^>]*fill=\"#DC2626\"").Count == 1 && Regex.Matches(html, "<circle class=\"demandas\"[^>]*fill=\"#2E9D4A\"").Count == 1
            && html.Contains("D/C 1.25", StringComparison.Ordinal) && html.Contains("Las D/C son las de la hoja", StringComparison.Ordinal));
        l.Calc.Escribir("_CADLINK3D", 22, 5, string.Empty, out _);
        var g = App(l).Figura!;
        Check("si la hoja da solo una, la otra es la del motor (y se dice cuántas son de la hoja)",
            g.RelacionesDeLaHoja == 1 && g.Diagrama!.Demandas[0].Relacion == m0 && g.Diagrama.Demandas[1].Relacion == 1.25
            && Pagina(App(l)).Contains("1 de 2 D/C son las de la hoja", StringComparison.Ordinal));
        l.Calc.Escribir("_CADLINK3D", 22, 5, "N/A", out _);
        var t = App(l).Figura!;
        Check("una D/C de la hoja que no es número no impide dibujar: va la del motor y se dice",
            t.Diagrama is not null && t.Diagrama.Demandas[0].Relacion == m0 && t.Notas.Any(n => n.Contains("«COMB1»", StringComparison.Ordinal) && n.Contains("N/A", StringComparison.Ordinal)),
            string.Join(" / ", t.Notas));
    }

    /// <summary>Un bloque mal escrito: el aviso en español en lugar del dibujo, nunca una excepcion.</summary>
    private static void BloqueRoto(string ruta)
    {
        FiguraInteraccionApp? Roto(Action<LibroCalculo> romper, out string html, out string? error)
        {
            var l = Abrir(ruta);
            romper(l.Calc);
            html = string.Empty;
            error = null;

            try
            {
                var app = App(l);
                html = Pagina(app);
                _ = Json(GeneradorApp.Valores(app));
                return app.Figura;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return null;
            }
        }

        var f = Roto(c => c.Escribir("_CADLINK3D", 4, 2, "OCTAGONAL", out _), out var html, out var error);
        Check("una forma que no existe da el aviso, sin excepción: «la forma «OCTAGONAL» no existe»",
            error is null && f is { Diagrama: null } && f.Aviso!.Contains("la forma «OCTAGONAL» no existe (se esperaba RECTANGULAR, CIRCULAR o POLIGONAL)", StringComparison.Ordinal),
            error ?? f?.Aviso ?? "sin figura");
        Check("y en la página va el aviso en lugar de los dibujos", Leido(html).Contains("<div class=\"f3d-aviso\">No se puede dibujar el diagrama de interacción 3D:", StringComparison.Ordinal)
                                                                    && !html.Contains("<svg xmlns=", StringComparison.Ordinal) && !html.Contains("class=\"b3d\"", StringComparison.Ordinal));

        f = Roto(c =>
        {
            for (var r = 15; r <= 18; r++)
            {
                c.Escribir("_CADLINK3D", r, 3, "0", out _);
            }
        }, out _, out error);
        Check("sin varillas (los diámetros en cero): «no hay varillas»", error is null && f is { Diagrama: null } && f.Aviso!.Contains("no hay varillas", StringComparison.Ordinal),
            error ?? f?.Aviso ?? "sin figura");

        f = Roto(c => c.Escribir("_CADLINK3D", 22, 2, "abc", out _), out _, out error);
        Check("una Pu que no es número: «la Pu de «COMB1» (t) no es un número (dice «abc»)»",
            error is null && f?.Aviso?.Contains("la Pu de «COMB1» (t) no es un número (dice «abc»)", StringComparison.Ordinal) == true, error ?? f?.Aviso ?? "sin figura");

        f = Roto(c => c.Escribir(Hoja, 13, 3, "abc", out _), out _, out error);
        Check("un dato de la hoja que deja la sección sin número (b = «abc»): la base y las varillas que salen de ella",
            error is null && f?.Aviso is { } a && a.Contains("la base B (cm) no es un número (dice «abc»)", StringComparison.Ordinal)
            && a.Contains("la X de la varilla 2 no es un número", StringComparison.Ordinal), error ?? f?.Aviso ?? "sin figura");

        f = Roto(c => c.Escribir(Hoja, 15, 3, "-250", out _), out _, out error);
        Check("un f'c negativo: «f'c (Fc, kg/cm²) debe ser mayor que cero»", error is null && f?.Aviso?.Contains("f'c (Fc, kg/cm²) debe ser mayor que cero", StringComparison.Ordinal) == true,
            error ?? f?.Aviso ?? "sin figura");

        // Lo que manda Valores: el aviso cuando se rompe, y el dibujo otra vez cuando se arregla.
        var l = Abrir(ruta);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(App(l), anteriores);
        l.Calc.Escribir("_CADLINK3D", 4, 2, "OCTAGONAL", out _);
        var roto = Json(GeneradorApp.Valores(App(l), anteriores));
        l.Calc.Escribir("_CADLINK3D", 4, 2, "rectangular", out _);
        var arreglado = Json(GeneradorApp.Valores(App(l), anteriores));
        Check("Valores manda el aviso al romperse y el dibujo al arreglarse («rectangular» en minúsculas también vale)",
            roto.TryGetProperty("f3d", out var r1) && r1.GetProperty("h").GetString()!.Contains("f3d-aviso", StringComparison.Ordinal)
            && arreglado.TryGetProperty("f3d", out var r2) && r2.GetProperty("h").GetString()!.Contains("<svg xmlns=", StringComparison.Ordinal));
    }

    /// <summary>El tema: los dibujos con la paleta clara u oscura de STRUCTURAL DESIGN; Valores pinta con el de la ultima pagina.</summary>
    private static void ElTema(string ruta)
    {
        var l = Abrir(ruta);
        var fondoOscuro = new Regex("<rect x=\"0\" y=\"0\" width=\"\\d+\" height=\"\\d+\" fill=\"#15191E\"");
        var fondoClaro = new Regex("<rect x=\"0\" y=\"0\" width=\"\\d+\" height=\"\\d+\" fill=\"#FFFFFF\"");
        var oscura = Pagina(App(l), oscuro: true);
        Check("tema oscuro: los dos dibujos con el fondo oscuro de STRUCTURAL DESIGN (#15191E) y la página lo sabe (window.__oscuro)",
            fondoOscuro.Matches(oscura).Count == 2 && oscura.Contains("window.__oscuro=true", StringComparison.Ordinal));

        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(App(l), anteriores);
        l.Calc.Escribir(Hoja, 31, 8, "-30", out _);
        var h = Json(GeneradorApp.Valores(App(l), anteriores)).GetProperty("f3d").GetProperty("h").GetString()!;
        Check("Valores no sabe el tema: pinta con el de la última página escrita (la oscura)", fondoOscuro.Matches(h).Count == 2 && fondoClaro.Matches(h).Count == 0);

        // La ventana cambia al tema claro: rehace la pagina, y antes de Html llama a Valores para saber lo que tiene.
        anteriores.Clear();
        GeneradorApp.Valores(App(l), anteriores);
        var clara = Pagina(App(l), oscuro: false);
        var otraVez = GeneradorApp.Valores(App(l), anteriores);
        var luego = GeneradorApp.Valores(App(l), anteriores);
        Check("al cambiar de tema la página nueva va clara; Valores manda el dibujo una vez más (ya claro) y luego nada",
            fondoClaro.Matches(clara).Count == 2 && Json(otraVez).TryGetProperty("f3d", out var x) && fondoClaro.Matches(x.GetProperty("h").GetString()!).Count == 2
            && luego == "{}", luego);
    }

    /// <summary>Con el libro abierto en Excel (la ventana pasa «vivos»): el dibujo va, sin botones que lo muevan.</summary>
    private static void ConExcel(string ruta)
    {
        var l = Abrir(ruta);
        IReadOnlyDictionary<(int Fila, int Columna), object?> vivos = l.Calc.Valores(Hoja, new RangoCeldas(1, 1, 35, 6));
        var app = App(l, vivos: vivos);
        var f = app.Figura;
        var html = Pagina(app);
        Check("con el libro abierto en Excel el diagrama va, pero sus botones van apagados y se dice por qué",
            f is { Diagrama: not null, CeldaAzimut: null, CeldaElevacion: null, CeldaDemanda: null } && f.SinBotones!.Contains("abierto en Excel", StringComparison.Ordinal)
            && Regex.Matches(html, "class=\"b3d\" data-a=\"\\w+\" disabled").Count == 7 && !Regex.IsMatch(html, "class=\"b3d\"[^>]*data-f="),
            f?.SinBotones ?? string.Empty);
    }

    /// <summary>Una columna circular con zunchos y una D/C de la hoja (ejemplo-colores.xlsx).</summary>
    private static void Circular(string ruta)
    {
        var l = Abrir(ruta);
        var app = App(l, "PRUEBA");
        var f = app.Figura;
        Check("colores: la columna circular, Ø 50 cm con 8 #6 a 19 cm del centro, f'c = 300 y con zunchos (FR de 0.75)",
            f?.Diagrama is { } d && d.Seccion.Forma.EsCircular && Math.Abs(d.Seccion.Ag - (Math.PI * 625)) < 1e-6 && d.Seccion.Barras.Count == 8
            && d.Seccion.Barras.All(b => Math.Abs(Math.Sqrt((b.X * b.X) + (b.Y * b.Y)) - 19) < 1e-9) && d.Seccion.Zunchos && d.Seccion.FRCompresion == 0.75
            && d.Seccion.Concreto.Fc == 300, f?.Aviso ?? string.Empty);
        Check("colores: el renglón sin nombre no cuenta (dos demandas) y la D/C de C2 es la de la hoja (0.90)",
            f?.Diagrama is { } e && e.Demandas.Count == 2 && e.Demandas[1].Relacion == 0.9 && f.RelacionesDeLaHoja == 1);
        Check("colores: la vista de la hoja (azimut 30°, elevación 40°, la demanda 2) y el título de su fórmula",
            f is { Azimut: 30, Elevacion: 40, Resaltada: 1, Titulo: "Columna circular de 50 cm" }, $"{f?.Azimut} {f?.Elevacion} {f?.Resaltada} {f?.Titulo}");
        Check("colores: va en su apartado («2. DIAGRAMA DE INTERACCIÓN 3D»), antes del área",
            app.Bloques.FirstOrDefault(b => f is not null && b.Partes.Contains(f)) is { Titulo: "2. DIAGRAMA DE INTERACCIÓN 3D" } bl
            && bl.Partes.IndexOf(f!) < bl.Partes.FindIndex(p => p is RenglonApp { Fila: 14 }));
    }

    /// <summary>Las series de solo puntos, los #N/A que cortan la linea y los colores del tema oscuro.</summary>
    private static void SoloPuntos(string ejemplo, string colores)
    {
        var l = Abrir(ejemplo);
        var g = l.Formato.Hoja(Hoja)!.Graficas.Single();
        var puntos = g.Series.Single(s => s.Nombre == "puntos");
        var linea = g.Series.Single(s => s.Nombre == "y");
        Check("ejemplo: la serie de solo puntos se lee sin línea (<a:ln><a:noFill/>) y con el color de su marcador (DC2626, no uno automático), 6 pt y borde 111111",
            !puntos.Linea && puntos.Color == "DC2626" && puntos.ColorMarcador == "DC2626" && puntos.TamanoMarcador == 6 && puntos.BordeMarcador == "111111"
            && puntos.Simbolo == "circle" && puntos.Marcadores, $"{puntos.Linea} #{puntos.Color} {puntos.TamanoMarcador} {puntos.BordeMarcador}");
        Check("ejemplo: la de línea sigue igual (334155, con línea)", linea.Linea && linea.Color == "334155", $"#{linea.Color}");

        var app = App(l);
        var sp = app.Graficas.Single().Series.Single(s => s.Nombre == "puntos");
        Check("ejemplo: en la app, sin línea, con su marcador y sus 6 puntos seguidos",
            !sp.Linea && sp.ColorMarcador == "DC2626" && sp.TamanoMarcador == 6 && sp.X.Count == 6 && sp.Cortes.Count == 0 && sp.ColorOscuro is null);
        var html = Pagina(app);
        Check("ejemplo: la página la manda así («l»:false, el color, el borde y el tamaño de sus puntos) y la dibuja con marca()",
            html.Contains("\"l\":false", StringComparison.Ordinal) && html.Contains("\"mc\":\"#DC2626\"", StringComparison.Ordinal)
            && html.Contains("\"mb\":\"#111111\"", StringComparison.Ordinal) && html.Contains("\"ms\":6", StringComparison.Ordinal)
            && html.Contains("function marca(sy,x,y,ms,c,b)", StringComparison.Ordinal) && html.Contains("if(s.l!==false && fin-ini>1)", StringComparison.Ordinal));

        // Un punto que deja de ser numero (la x de la fila 44 con #N/A) corta la linea.
        l.Calc.Escribir(Hoja, 44, 9, "=NA()", out _);
        var cortada = App(l).Graficas.Single().Series.Single(s => s.Nombre == "y");
        Check("ejemplo: con un #N/A en medio, ese punto no va y la línea se corta ahí (5 puntos, un corte antes del tercero)",
            cortada.X.Count == 5 && cortada.Cortes.SequenceEqual(new[] { 2 }), $"{cortada.X.Count} · [{string.Join(",", cortada.Cortes)}]");

        var c = Abrir(colores);
        var appC = App(c, "PRUEBA");
        var gc = appC.Graficas.Single();
        var p = gc.Series.Single(s => s.Nombre == "puntos");
        var lin = gc.Series.Single(s => s.Nombre == "línea");
        Check("colores: los #N/A del libro no se dibujan: de x = 0…5 quedan 0, 1 y 3, con un corte en el de x = 2 y ninguno por los del final",
            p.X.SequenceEqual(new double[] { 0, 1, 3 }) && p.Cortes.SequenceEqual(new[] { 2 }) && lin.X.Count == 6 && lin.Cortes.Count == 0,
            $"[{string.Join(",", p.X)}] · cortes [{string.Join(",", p.Cortes)}]");
        Check("colores: su color es el de su marcador (6B7280, cuadros de 7 pt)", p.Color == "6B7280" && p.ColorMarcador == "6B7280" && p.Simbolo == "square" && p.TamanoMarcador == 7,
            $"#{p.Color} {p.Simbolo} {p.TamanoMarcador}");
        Check("colores: el color del tema oscuro de cada serie sale de CadLink_Colores (334155 → CBD5E1, 6B7280 → 98A2AE)",
            lin.ColorOscuro == "CBD5E1" && p.ColorOscuro == "98A2AE" && p.ColorMarcadorOscuro == "98A2AE", $"{lin.ColorOscuro} {p.ColorOscuro} {p.ColorMarcadorOscuro}");
        var oscura = Pagina(appC, oscuro: true);
        Check("colores: la página lleva los dos colores y los cortes, y en oscuro elige el oscuro (colS, colM)",
            oscura.Contains("\"c2\":\"#CBD5E1\"", StringComparison.Ordinal) && oscura.Contains("\"mc2\":\"#98A2AE\"", StringComparison.Ordinal)
            && oscura.Contains("\"k\":[2]", StringComparison.Ordinal) && oscura.Contains("function colS(s){ return OSC&&s.c2?s.c2:s.c; }", StringComparison.Ordinal));
    }

    /// <summary>Una hoja sin el bloque queda como antes: sin diagrama y con la misma firma.</summary>
    private static void SinBloque(string carpetaHojas)
    {
        static string FirmaDeAntes(AppDeHoja a) =>
            a.Libro + "|" + a.Hoja + "|" + string.Join(",", a.Celdas.Select(c => $"{c.Fila}.{c.Columna}{(c.EsDato ? "d" : "r")}"))
            + "|" + string.Join(",", a.Botones.Select(b => b.Macro)) + "|" + string.Join(",", a.Graficas.Select(g => g.Indice + ":" + g.Series.Count));

        var revisadas = new List<string>();
        var bien = true;

        foreach (var (archivo, hoja) in new[]
                 {
                     ("LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", "L. ENTREPISO (TABLERO 1 PB)"),
                     ("1. ANALISIS SISMICO DINAMICO.xlsm", "ESPECTRO (ER) MOC 2015"),
                     ("TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm", "TRABE"),
                 })
        {
            var ruta = Path.Combine(carpetaHojas, archivo);
            var app = AppDeHoja.Armar(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), hoja, archivo, BotonesMacro.Leer(ruta).GetValueOrDefault(hoja));
            var html = GeneradorApp.Html(app, archivo, new[] { hoja }, oscuro: false);

            // Los dibujos de la hoja (seccion [10]) ponen su huella al final de la firma («|dib:…»); aqui
            // cuenta que el diagrama no agregue nada.
            // El recuadro del armado de la trabe (seccion [19]) pone la suya («|ref:…»): tampoco es del diagrama.
            // Y el recuadro del analisis sismico de la hoja de espectro (seccion [24]) pone «|sismo».
            var firma = Regex.Replace(Regex.Replace(Regex.Replace(app.Firma, @"\|sismo$", string.Empty), @"\|ref:[^|]*$", string.Empty), @"\|dib:[^|]*$", string.Empty);
            var ok = app.Figura is null && firma == FirmaDeAntes(app) && !app.Firma.Contains("|3d", StringComparison.Ordinal)
                     && !html.Contains("id=\"f3d\"", StringComparison.Ordinal) && !Json(GeneradorApp.Valores(app)).TryGetProperty("f3d", out _);
            bien &= ok;
            revisadas.Add($"{hoja} {(ok ? "igual" : "CAMBIÓ")}");
        }

        Check("una hoja sin el bloque queda como antes: sin diagrama, con la firma de antes, sin recuadro ni «f3d» en Valores (losa, espectro, trabe)",
            bien, string.Join(" · ", revisadas));

        // Ninguno de los 11 libros de la empresa declara el bloque (los nuevos de tools/hojas_ntc pueden).
        var empresa = new[]
        {
            "1. ANALISIS SISMICO DINAMICO.xlsm", "2. ANALISIS DE CARGAS.xlsm", "6. Cadenas y Castillos.xlsm", "Conexiones de Acero.xlsm",
            "LOSA DE CIMENTACION NTC2023.xlsm", "LOSA DE ESCALERA NTC2023.xlsx", "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm",
            "MODOS DE VIBRACION.xlsm", "Rev. Muros.Mampo.xlsm", "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm", "ZAPATA_CORRIDA_NTC2023.xlsm",
        };
        var conBloque = empresa.Where(a =>
        {
            using var z = ZipFile.OpenRead(Path.Combine(carpetaHojas, a));
            using var s = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open(), Encoding.UTF8);
            return s.ReadToEnd().Contains("\"CadLink_3D\"", StringComparison.Ordinal);
        }).ToList();
        Check("ninguno de los 11 libros de la empresa declara CadLink_3D: su vista no cambia", conBloque.Count == 0, string.Join(", ", conBloque));
    }
}
