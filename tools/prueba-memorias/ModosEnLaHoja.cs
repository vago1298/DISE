using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [12] LOS MODOS DE VIBRAR ANIMADOS EN LA VISTA DE LA HOJA (EL LIBRO «MODOS DE VIBRACION»)
//
//  Con el libro de Plantillas/Hojas tal cual (457 nudos, 695 barras y areas, 30 modos guardados, de
//  ellos 12 con desplazamientos), en memoria: los archivos no se tocan. Lo que se espera se lee aqui
//  mismo del XML del libro, sin CadLink (Esperado), y se compara con lo que lleva la pagina. Lo que
//  haria una macro al extraer (escribir _DATOS) se repite con LibroCalculo.Escribir, como lo deja la
//  macro; la macro de ejemplo del libro (Prueba_DatosDeEjemplo) corre en el interprete de CadLink.
//  El modelo grande es una copia del libro con otra hoja _DATOS escrita aqui (un edificio de 30
//  pisos, 5 239 nudos y 30 modos), para ver que hace la pagina con lo que no cabe. El script de la
//  pagina se prueba con node (js/pagina.js --modos).
//
//  «dotnet run -- modos» corre solo esta seccion; «dotnet run -- modos-demo [CARPETA]» escribe las
//  paginas de ejemplo para verlas en el navegador (la plantilla, un edificio con muros, uno de unos
//  2 000 elementos y el grande, en claro y en oscuro).
// ============================================================================

internal static class PruebaModos
{
    private const string Libro = "MODOS DE VIBRACION.xlsm";
    internal const string Hoja = "MODOS";
    internal const string HojaDatos = "_DATOS";

    // Las columnas de _DATOS (las de los nombres del libro): DAT_NUDOS en C, DAT_CONEX en H, DAT_DESPL
    // en T y los contadores en ES, desde el renglon 3.
    private const int ColNudos = 3;
    private const int ColConex = 8;
    private const int ColDespl = 20;
    private const int ColContadores = 149;
    private const int Renglon1 = 3;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    internal sealed record LibroDePrueba(LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones);

    internal static LibroDePrueba Abrir(string ruta) => new(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), BotonesMacro.Leer(ruta));

    private static AppDeHoja App(LibroDePrueba l, string hoja = Hoja) =>
        AppDeHoja.Armar(l.Calc, l.Formato, hoja, Libro, l.Botones.GetValueOrDefault(hoja));

    private static string Pagina(AppDeHoja app, bool oscuro = false) => GeneradorApp.Html(app, "MODOS DE VIBRACION", new[] { app.Hoja }, oscuro);

    internal static void Escribir(LibroDePrueba l, string hoja, int f, int c, string v)
    {
        if (!l.Calc.Escribir(hoja, f, c, v, out var error))
        {
            throw new InvalidOperationException($"no se pudo escribir {hoja}!{LibroConFormato.NombreColumna(c)}{f}: {error}");
        }
    }

    /// <summary>Los datos de la animacion que lleva la pagina (window.__modos), o null.</summary>
    private static JsonElement? DatosDeLaPagina(string html)
    {
        var i = html.IndexOf("window.__modos=", StringComparison.Ordinal);

        if (i < 0)
        {
            return null;
        }

        i += "window.__modos=".Length;
        var fin = html.IndexOf(";</script>", i, StringComparison.Ordinal);
        return JsonDocument.Parse(html[i..fin]).RootElement.Clone();
    }

    private static int[] Enteros(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    /// <summary>Las areas de la pagina («a»: 1 muro o 0 losa, cuantos vertices y sus indices).</summary>
    private static List<(bool Muro, int[] V)> Areas(int[] a)
    {
        var areas = new List<(bool Muro, int[] V)>();

        for (var i = 0; i + 1 < a.Length;)
        {
            areas.Add((a[i] == 1, a.Skip(i + 2).Take(a[i + 1]).ToArray()));
            i += 2 + a[i + 1];
        }

        return areas;
    }

    private static double[] Numeros(JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToArray();

    public static void Todo(string carpetaHojas, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var ruta = Path.Combine(carpetaHojas, Libro);
        Check("está el libro de los modos de vibrar en Plantillas/Hojas", File.Exists(ruta), ruta);

        if (!File.Exists(ruta))
        {
            return;
        }

        var esperado = Esperado.Leer(ruta);
        Console.WriteLine($"        del XML del libro: N_NUDOS {esperado.NumeroDeNudos} · N_CONEX {esperado.NumeroDeConexiones} · N_MODOS_GUARDADOS {esperado.NumeroDeModos} · " +
                          $"{esperado.Usados.Count} nudos usados · {esperado.Barras} barras · {esperado.Muros} muros · {esperado.Losas} losas · " +
                          $"modos con desplazamientos: {string.Join(",", esperado.Mayores.Keys)}");
        LaParte(ruta, esperado);
        LosDesplazamientos(ruta, esperado);
        LaFirma(ruta, esperado);
        UnaMacroDelLibro(ruta);
        LosValores(ruta);
        LosBotones(ruta);
        SinModelo(ruta);
        LoQueNoSeEntiende(ruta, esperado);
        ConExcel(ruta);
        ElReconocimiento(ruta);
        ModeloGrande(ruta);
        LasDemasHojas(carpetaHojas);
        ElScript(ruta, arnes);
    }

    // ------------------------------------------------------------------ la parte

    /// <summary>La animacion va en el apartado de GRAF_ANCLA, en lugar de la grafica, con lo que dice el libro.</summary>
    private static void LaParte(string ruta, Esperado e)
    {
        var l = Abrir(ruta);
        var reloj = Stopwatch.StartNew();
        var app = App(l);
        var ms = reloj.Elapsed.TotalMilliseconds;
        reloj.Restart();
        var otra = App(l);
        var ms2 = reloj.Elapsed.TotalMilliseconds;
        var m = app.Modos;
        Check("la hoja MODOS trae la animación de los modos (ModosApp) en el apartado de GRAF_ANCLA (C162), al principio, debajo de sus botones",
            m is { Fila: 162, Columna: 3 } && app.Bloques.FirstOrDefault(b => b.Partes.Contains(m))?.Titulo == "Periodos y masa participativa por modo"
            && app.Bloques.First(b => b.Partes.Contains(m)).Partes[0] == m,
            m is null ? "no está" : $"{m.Fila},{m.Columna} en «{app.Bloques.FirstOrDefault(b => b.Partes.Contains(m))?.Titulo}»");
        Check("en lugar de la gráfica quieta del libro: GRAF_MODO ya no va en la app (en la memoria y en Excel sigue)",
            app.Graficas.All(g => g.Definicion.Nombre != "GRAF_MODO") && l.Formato.Hoja(Hoja)!.Graficas.Any(g => g.Nombre == "GRAF_MODO"));
        Check($"con los nudos, barras, muros y losas del libro (del XML: {e.Usados.Count} nudos usados de {e.NumeroDeNudos}, {e.Barras} barras, {e.Muros} muros, {e.Losas} losas)",
            m is not null && m.Nudos == e.Usados.Count && m.Barras == e.Barras && m.Muros == e.Muros && m.Losas == e.Losas,
            m is null ? "" : $"{m.Nudos} · {m.Barras} · {m.Muros} · {m.Losas}");
        Check($"con los {e.NumeroDeModos} modos guardados, {e.Mayores.Count} con desplazamientos (los 13 a 30 traen sus columnas vacías) y los demás dicen por qué",
            m is not null && m.Modos.Count == e.NumeroDeModos && m.ModosAnimados == e.Mayores.Count
            && m.Modos.Where(x => x.Desplazamientos is null).All(x => x.Falta == "sin desplazamientos" && !e.Mayores.ContainsKey(x.Indice)),
            m is null ? "" : $"{m.Modos.Count} · {m.ModosAnimados}");
        Check("el modo, el factor y la velocidad son los de la hoja (CFG_MODO_ANIMAR J153 = 2, CFG_FACTOR J154 = 0.1, CFG_VELOCIDAD J155 = 30) y la altura es la del modelo (15.2 m)",
            m is { Modo: 2, Factor: 0.1, Velocidad: 30, CeldaModo: "J153", CeldaFactor: "J154", CeldaVelocidad: "J155" } && Math.Abs(m.Altura - 15.2) < 1e-9,
            m is null ? "" : $"{m.Modo} · {m.Factor} · {m.Velocidad} · {m.Altura}");
        Check("la lista dice cada modo como TBL_MODOS: «Modo 2 · T = 0.309 s · X 77 %», «Modo 1 · T = 0.310 s · Y 75 %», «Modo 3 · T = 0.260 s · RZ 76 %»",
            m is not null && m.Modos[1].Etiqueta == "Modo 2 · T = 0.309 s · X 77 %" && m.Modos[0].Etiqueta == "Modo 1 · T = 0.310 s · Y 75 %"
            && m.Modos[2].Etiqueta == "Modo 3 · T = 0.260 s · RZ 76 %" && m.Modos[12].Etiqueta.EndsWith("(sin desplazamientos)", StringComparison.Ordinal)
            && m.Modos[2].Descripcion == "Modo 3 · Torsional · T = 0.260 s · UX 0.0 % · UY 7.0 % · RZ 75.8 %",
            m is null ? "" : $"{m.Modos[1].Etiqueta} | {m.Modos[0].Etiqueta} | {m.Modos[2].Etiqueta} | {m.Modos[12].Etiqueta} | {m.Modos[2].Descripcion}");
        Check("y una nota dice que los modos 13 a 30 no traen desplazamientos",
            m is not null && m.Notas.Any(n => n.StartsWith("Los modos 13 a 30 no traen desplazamientos en DAT_DESPL", StringComparison.Ordinal)), string.Join(" | ", m?.Notas ?? Array.Empty<string>()));

        var html = Pagina(app);
        var oscuro = Pagina(app, oscuro: true);
        var datos = m?.Datos ?? string.Empty;
        Console.WriteLine($"        armar la hoja con la animación: {ms:0} ms la primera vez y {ms2:0} ms la segunda · datos {datos.Length / 1024.0:0.0} KB · página {html.Length / 1024.0:0.0} KB");
        Check("la página trae el recuadro (id mv) con el lienzo, sus datos en window.__modos y el script de la animación una sola vez",
            html.Contains("<div class=\"modos\" id=\"mv\">", StringComparison.Ordinal) && html.Contains("<canvas id=\"mv-lienzo\"", StringComparison.Ordinal)
            && DatosDeLaPagina(html) is not null && Regex.Matches(html, "window\\.__mv=").Count == 1 && !html.Contains("<div class=\"grafica\"", StringComparison.Ordinal));
        Check("sin ids repetidos en la página",
            Regex.Matches(html, " id=\"([^\"]+)\"").Select(x => x.Groups[1].Value).GroupBy(x => x).All(g => g.Count() == 1),
            string.Join(", ", Regex.Matches(html, " id=\"([^\"]+)\"").Select(x => x.Groups[1].Value).GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key)));
        Check("los datos van como JSON que se lee (n, b, a, h, d, i) y la página en oscuro lleva los colores del tema oscuro de STRUCTURAL DESIGN",
            DatosDeLaPagina(html) is { } dj && dj.GetProperty("d").TryGetProperty("n", out _) && dj.GetProperty("p").GetProperty("fondo").GetString() == "#ffffff"
            && dj.GetProperty("p").GetProperty("barra").GetString() == "#1c3557" && DatosDeLaPagina(oscuro) is { } dk
            && dk.GetProperty("p").GetProperty("fondo").GetString() == "#15191e" && dk.GetProperty("p").GetProperty("barra").GetString() == "#5b86c4"
            && dk.GetProperty("p").GetProperty("muro").GetString()!.StartsWith("rgba(100,112,128", StringComparison.Ordinal)
            && oscuro.Contains(".mv-lienzo{position:relative;border:1px solid #343b45", StringComparison.Ordinal));
        Check("la lista de la página tiene los 30 modos, el 2 elegido y los 18 sin desplazamientos apagados",
            Regex.Matches(html, "<option value=\"\\d+\"").Count == 30
            && WebUtility.HtmlDecode(html).Contains("<option value=\"2\" selected>Modo 2 · T = 0.309 s · X 77 %</option>", StringComparison.Ordinal)
            && Regex.Matches(html, "<option value=\"\\d+\" disabled>").Count == 18);
        Check("armar otra vez sin cambios da la misma firma y la misma página, y la animación sale de lo ya armado (el mismo objeto: no se vuelve a leer _DATOS)",
            app.Firma == otra.Firma && html == Pagina(otra) && ReferenceEquals(app.Modos, otra.Modos));
    }

    // ------------------------------------------------------------------ los desplazamientos

    /// <summary>Los desplazamientos de cada modo en la pagina son los de DAT_DESPL, normalizados por el mayor del modo.</summary>
    private static void LosDesplazamientos(string ruta, Esperado e)
    {
        var l = Abrir(ruta);
        var app = App(l);
        var html = Pagina(app);

        if (DatosDeLaPagina(html) is not { } dj)
        {
            Check("la página trae los datos de los modos", false);
            return;
        }

        var d = dj.GetProperty("d");
        var n = Numeros(d.GetProperty("n"));
        var coordenadasIguales = n.Length == 3 * e.Usados.Count && e.Usados.Select((fila, j) => (fila, j))
            .All(x => Enumerable.Range(0, 3).All(k => Math.Abs(n[(3 * x.j) + k] - e.Xyz[(3 * x.fila) + k]) <= 1e-5 * Math.Max(1, Math.Abs(e.Xyz[(3 * x.fila) + k]))));
        Check($"las coordenadas de los {e.Usados.Count} nudos de la página son las de DAT_DESPL (seis cifras), en el orden de DAT_NUDOS", coordenadasIguales, $"{n.Length / 3} nudos");

        var nuevo = e.Usados.Select((fila, j) => (fila, j)).ToDictionary(x => x.fila, x => x.j);
        var b = Enteros(d.GetProperty("b"));
        Check("las barras son las de DAT_CONEX (sus dos nudos), en su orden",
            b.Length == 2 * e.BarrasNudos.Count && e.BarrasNudos.Select((x, i) => (x, i)).All(y => b[2 * y.i] == nuevo[y.x.A] && b[(2 * y.i) + 1] == nuevo[y.x.B]));
        var areas = Areas(Enteros(d.GetProperty("a")));
        Check("y las áreas también (muro o losa, sus vértices en orden)",
            areas.Count == e.AreasNudos.Count && areas.Zip(e.AreasNudos).All(z => z.First.Muro == z.Second.Muro && z.First.V.SequenceEqual(z.Second.V.Select(v => nuevo[v]))));
        Check("la altura de la página es la del modelo (Z mayor − Z menor = 15.2)", Math.Abs(d.GetProperty("h").GetDouble() - e.Altura) < 1e-9, d.GetProperty("h").ToString());

        var modos = d.GetProperty("d");
        var claves = modos.EnumerateObject().Select(p => int.Parse(p.Name, Inv)).ToList();
        Check($"van los desplazamientos de los {e.Mayores.Count} modos que los traen, y de ninguno más", claves.SequenceEqual(e.Mayores.Keys.OrderBy(k => k)), string.Join(",", claves));
        var malos = new List<string>();

        foreach (var (k, (mayor, q)) in e.Mayores)
        {
            var enPagina = modos.TryGetProperty(k.ToString(Inv), out var x) ? Enteros(x) : Array.Empty<int>();
            var modo = app.Modos!.Modos.First(y => y.Indice == k);

            if (!enPagina.SequenceEqual(q) || Math.Abs(modo.Mayor - mayor) > 1e-12 * mayor)
            {
                malos.Add($"modo {k}");
            }
        }

        Check("en cada modo, (ux, uy, uz) de cada nudo son los de DAT_DESPL entre el mayor |u| del modo, en milésimas enteras (los 12, nudo por nudo)",
            malos.Count == 0, string.Join(", ", malos));

        // Lo que la pagina reconstruye: q/1000 por el mayor da DAT_DESPL a media milesima del mayor.
        var (mayor1, q1) = e.Mayores[1];
        var errorMayor = Enumerable.Range(0, e.Usados.Count * 3).Max(i => Math.Abs((q1[i] / 1000.0 * mayor1) - e.Despl(1, e.Usados[i / 3], i % 3)));
        Check($"del modo 1, q/1000 × {mayor1:0.000000} da los desplazamientos de DAT_DESPL con error menor que media milésima del mayor ({errorMayor:0.0000000})",
            errorMayor <= 0.0005 * mayor1 + 1e-12);
        var q3 = e.Mayores[3].Q;
        Check("el nudo que más se mueve llega a 1000 (|q| del mayor) en cada modo",
            e.Mayores.All(kv => Enumerable.Range(0, e.Usados.Count).Max(j => Math.Sqrt(Math.Pow(kv.Value.Q[3 * j], 2) + Math.Pow(kv.Value.Q[(3 * j) + 1], 2) + Math.Pow(kv.Value.Q[(3 * j) + 2], 2))) is > 999 and < 1001)
            && q3.Length == e.Usados.Count * 3);
        var info = d.GetProperty("i");
        Check("y la página dice cada modo como TBL_MODOS («Modo 1 · Traslacional Y · T = 0.310 s · UX 3.6 % · UY 74.7 % · RZ 6.1 %»)",
            info.GetProperty("1").GetString() == "Modo 1 · Traslacional Y · T = 0.310 s · UX 3.6 % · UY 74.7 % · RZ 6.1 %" && info.EnumerateObject().Count() == 30,
            info.GetProperty("1").GetString() ?? "");
    }

    // ------------------------------------------------------------------ la firma

    /// <summary>Cambiar _DATOS (como al extraer otra vez) cambia la firma y la pagina: la ventana la rehace sola.</summary>
    private static void LaFirma(string ruta, Esperado e)
    {
        var l = Abrir(ruta);
        var app0 = App(l);
        var f0 = app0.Firma;
        var h0 = Pagina(app0);
        Check("la firma lleva la huella de los datos de la animación («|modos:…») y nada más de ella",
            Regex.IsMatch(f0, "\\|modos:[0-9A-F]{16}$") && Regex.Replace(f0, "\\|modos:[0-9A-F]{16}$", string.Empty) == FirmaDeAntes(app0), f0[^40..]);

        // Un desplazamiento del modo 1 (UX del nudo del renglon 5, uno de la base, que no se movia): otro
        // mayor (0.5, el de ese nudo) y otras milesimas.
        Escribir(l, HojaDatos, 5, ColDespl, "0.5");
        var app1 = App(l);
        var h1 = Pagina(app1);
        var d1 = Enteros(DatosDeLaPagina(h1)!.Value.GetProperty("d").GetProperty("d").GetProperty("1"));
        var j = e.Usados.IndexOf(2);
        Check("un desplazamiento de DAT_DESPL que cambia (modo 1, renglón 5, UX = 0.5): cambian la firma y la página, y el modo 1 se normaliza con el nuevo mayor",
            app1.Firma != f0 && h1 != h0 && app1.Modos!.Modos[0].Mayor == 0.5 && j >= 0 && d1[3 * j] == 1000 && d1[(3 * j) + 1] == 0,
            $"mayor {app1.Modos?.Modos[0].Mayor} · q {(j >= 0 ? d1[3 * j] : -1)}");

        // Una coordenada.
        Escribir(l, HojaDatos, 7, ColNudos + 3, "3.25");
        var app2 = App(l);
        Check("una coordenada de DAT_NUDOS que cambia también cambia la firma", app2.Firma != app1.Firma && Pagina(app2) != h1);

        // Lo que hace «Extraer Modos» (ModModelo.GuardarModelo): otro modelo entero, con sus contadores.
        var chico = Edificio.Generar(2, 1, 2, 4, 5, 3, 3, muros: true);
        EscribirModelo(l, chico);
        var app3 = App(l);
        var m3 = app3.Modos;
        var d3 = DatosDeLaPagina(Pagina(app3))!.Value.GetProperty("d");
        var areas3 = Areas(Enteros(d3.GetProperty("a")));
        Check($"al extraer otro modelo (como GuardarModelo: {chico.Nudos.Count} nudos, {chico.Barras.Count} barras, {chico.Areas.Count(x => x.Muro)} muros, {chico.Areas.Count(x => !x.Muro)} losas, 3 modos): firma nueva y la página con el modelo nuevo",
            app3.Firma != app2.Firma && m3 is not null && m3.Nudos == chico.Nudos.Count && m3.Barras == chico.Barras.Count && m3.Muros == chico.Areas.Count(x => x.Muro)
            && m3.Losas == chico.Areas.Count(x => !x.Muro) && m3.Modos.Count == 3 && m3.ModosAnimados == 3 && Numeros(d3.GetProperty("n")).Length == 3 * chico.Nudos.Count
            && areas3.Count(x => x.Muro) == chico.Areas.Count(x => x.Muro) && areas3.Zip(chico.Areas).All(z => z.First.Muro == z.Second.Muro && z.First.V.SequenceEqual(z.Second.V)),
            m3 is null ? "" : $"{m3.Nudos} · {m3.Barras} · {m3.Muros} · {m3.Losas} · {m3.Modos.Count}");

        // El modo 1 del edificio chico es la traslacion en X: todos sus nudos se mueven en X, crecen con la altura y el de arriba llega a 1000.
        var q = Enteros(d3.GetProperty("d").GetProperty("1"));
        var arriba = chico.Nudos.Select((p, i) => (p, i)).Where(x => x.p.Z == chico.Nudos.Max(y => y.Z)).Select(x => x.i).ToList();
        Check("y sus desplazamientos son los escritos: el modo 1 (traslación en X) mueve en X los nudos de arriba 1000 milésimas y los de la base nada",
            arriba.All(i => q[3 * i] == 1000 && q[(3 * i) + 1] == 0) && chico.Nudos.Select((p, i) => (p, i)).Where(x => x.p.Z == 0).All(x => q[3 * x.i] == 0));
        Check("y vuelve a ser la misma firma si nada cambia", App(l).Firma == app3.Firma);
    }

    /// <summary>Una macro del libro que corre en CadLink y cambia la tabla de modos: cambian la lista y la firma.</summary>
    private static void UnaMacroDelLibro(string ruta)
    {
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos");
        Directory.CreateDirectory(dir);
        var copia = Path.Combine(dir, "macro-" + Libro);
        File.Copy(ruta, copia, overwrite: true);
        var l = Abrir(copia);
        var antes = App(l);
        var host = new PruebaMacros.AnfitrionDePrueba();
        var res = MacrosDelLibro.Leer(copia).Correr("Prueba_DatosDeEjemplo", l.Calc, l.Formato, copia, host, Hoja);
        var despues = App(l);
        Check("una macro del libro que CadLink corre (Prueba_DatosDeEjemplo escribe TBL_MODOS): la lista cambia («Modo 1 · T = 0.852 s · X 68 %») y la firma también",
            res.Estado == EstadoMacro.Terminada && despues.Firma != antes.Firma && despues.Modos?.Modos[0].Etiqueta == "Modo 1 · T = 0.852 s · X 68 %",
            $"{res.Estado} · {despues.Modos?.Modos[0].Etiqueta}");
    }

    /// <summary>La firma que tendria la app sin la animacion: la de siempre.</summary>
    private static string FirmaDeAntes(AppDeHoja app) =>
        app.Libro + "|" + app.Hoja + "|" + string.Join(",", app.Celdas.Select(c => $"{c.Fila}.{c.Columna}{(c.EsDato ? "d" : "r")}"))
        + "|" + string.Join(",", app.Botones.Select(b => b.Macro))
        + "|" + string.Join(",", app.Graficas.Select(g => g.Indice + ":" + g.Series.Count));

    // ------------------------------------------------------------------ los valores

    /// <summary>El modo, el factor y la velocidad de la hoja van con los valores cuando cambian; la firma no cambia.</summary>
    private static void LosValores(string ruta)
    {
        var l = Abrir(ruta);
        var app = App(l);
        var anteriores = new Dictionary<string, string>();
        var v0 = JsonDocument.Parse(GeneradorApp.Valores(app, anteriores)).RootElement;
        Check("Valores manda la primera vez el modo, el factor y la velocidad de la hoja ({modos: {m: 2, f: 0.1, v: 30}})",
            v0.TryGetProperty("modos", out var c0) && c0.GetProperty("m").GetInt32() == 2 && c0.GetProperty("f").GetDouble() == 0.1 && c0.GetProperty("v").GetDouble() == 30);
        Check("y sin cambios no manda nada («{}»)", GeneradorApp.Valores(App(l), anteriores) == "{}");
        Escribir(l, Hoja, 154, 10, "0.25");
        var app1 = App(l);
        var v1 = GeneradorApp.Valores(app1, anteriores);
        Check("escribir CFG_FACTOR (J154 = 0.25) no cambia la firma y Valores manda solo {modos: {m: 2, f: 0.25, v: 30}}",
            app1.Firma == app.Firma && v1 == "{\"modos\":{\"m\":2,\"f\":0.25,\"v\":30}}", v1);
        Escribir(l, Hoja, 153, 10, "3");
        Escribir(l, Hoja, 155, 10, "12");
        var app2 = App(l);
        var v2 = GeneradorApp.Valores(app2, anteriores);
        Check("y CFG_MODO_ANIMAR = 3 con CFG_VELOCIDAD = 12: {modos: {m: 3, f: 0.25, v: 12}}, con la misma firma",
            app2.Firma == app.Firma && v2 == "{\"modos\":{\"m\":3,\"f\":0.25,\"v\":12}}", v2);
    }

    // ------------------------------------------------------------------ los botones del libro

    /// <summary>Los botones de ModDibujo van dentro de la animacion y no a la ventana; los demas, como siempre.</summary>
    private static void LosBotones(string ruta)
    {
        var l = Abrir(ruta);
        var app = App(l);
        var html = Pagina(app);
        var deModDibujo = new[] { "Boton_Dibujar", "Boton_Animar", "Boton_Reiniciar", "Boton_GirarIzquierda", "Boton_GirarDerecha", "Boton_GirarArriba", "Boton_GirarAbajo" };
        var caja = Recuadro(html);
        var enLaCaja = Regex.Matches(caja, "<button type=\"button\" class=\"mv-b mv-accion[^\"]*\"[^>]* data-mv=\"(\\w+)\"[^>]* data-m=\"(\\w+)\"")
            .Select(x => x.Groups[2].Value + ":" + x.Groups[1].Value).ToList();
        Check("los 7 botones de ModDibujo (Dibujar, Animar / Pausar, Reiniciar y las cuatro flechas) van dentro de la animación, cada uno con su acción",
            enLaCaja.SequenceEqual(new[]
            {
                "Boton_Dibujar:dibujar", "Boton_Animar:animar", "Boton_Reiniciar:reiniciar", "Boton_GirarIzquierda:izq", "Boton_GirarDerecha:der",
                "Boton_GirarArriba:sube", "Boton_GirarAbajo:baja",
            }), string.Join(", ", enLaCaja));
        Check("y ninguno va como botón de macro («macro»: los que la página manda a la ventana)",
            deModDibujo.All(mc => !html.Contains("class=\"macro\" data-m=\"" + mc + "\"", StringComparison.Ordinal)));
        Check("«Conectar Etabs» y «Extraer Modos» siguen como botones de macro (los corre CadLink o Excel, como antes)",
            html.Contains("<button class=\"macro\" data-m=\"Boton_ConectarETABS\"", StringComparison.Ordinal)
            && html.Contains("<button class=\"macro\" data-m=\"Boton_ExtraerModos\"", StringComparison.Ordinal));
        Check("sin botones repetidos: animar y reiniciar son los del libro (la página no pone los suyos) y las cuatro flechas llevan su dibujo (no ⊕ ⊖: el libro los dice en el globo)",
            Regex.Matches(caja, "data-mv=\"animar\"").Count == 1 && Regex.Matches(caja, "data-mv=\"reiniciar\"").Count == 1
            && !caja.Contains("data-propio", StringComparison.Ordinal) && !caja.Contains(">⊕<", StringComparison.Ordinal) && !caja.Contains(">⊖<", StringComparison.Ordinal)
            && Regex.Matches(caja, "class=\"mv-b mv-accion mv-flecha\"[^>]*><svg class=\"mv-svg\"").Count == 4);
        Check("las vistas fijas: 3D, planta, elevación X y elevación Y",
            new[] { "mv-3d", "mv-planta", "mv-elevx", "mv-elevy" }.All(id => caja.Contains("id=\"" + id + "\"", StringComparison.Ordinal)));

        // Un libro sin esos botones: la pagina pone los suyos (animar y reiniciar, y las flechas).
        var sinBotones = AppDeHoja.Armar(l.Calc, l.Formato, Hoja, Libro, l.Botones[Hoja].Where(b => ModosHtml_Accion(b.Macro) is null).ToList());
        var cajaPropia = Recuadro(Pagina(sinBotones));
        Check("sin los botones del libro, la animación trae los suyos: Pausar (que dice lo que hará), Reiniciar y las cuatro flechas",
            cajaPropia.Contains("data-mv=\"animar\" aria-pressed=\"true\" data-propio=\"1\"", StringComparison.Ordinal) && cajaPropia.Contains(">Pausar</button>", StringComparison.Ordinal)
            && Regex.Matches(cajaPropia, "data-mv=\"(reiniciar|izq|der|sube|baja)\"").Count == 5 && !cajaPropia.Contains("data-mv=\"dibujar\"", StringComparison.Ordinal));
    }

    /// <summary>Lo de ModosHtml.Accion (interno de CadLink.Memorias): el procedimiento de la macro.</summary>
    private static string? ModosHtml_Accion(string macro)
    {
        var nombre = macro[(macro.LastIndexOf('!') + 1)..];
        nombre = nombre[(nombre.LastIndexOf('.') + 1)..];
        return nombre.ToUpperInvariant() switch
        {
            "BOTON_DIBUJAR" or "BOTON_ANIMAR" or "BOTON_DETENER" or "BOTON_REINICIAR" or "BOTON_GIRARIZQUIERDA" or "BOTON_GIRARDERECHA" or "BOTON_GIRARARRIBA"
                or "BOTON_GIRARABAJO" => nombre,
            _ => null,
        };
    }

    /// <summary>Lo que hay dentro del recuadro de la animacion.</summary>
    private static string Recuadro(string html)
    {
        var i = html.IndexOf("<div class=\"modos\" id=\"mv\">", StringComparison.Ordinal);

        if (i < 0)
        {
            return string.Empty;
        }

        var nivel = 0;

        foreach (Match m in Regex.Matches(html[i..], "<div\\b|</div>"))
        {
            nivel += m.Value == "</div>" ? -1 : 1;

            if (nivel == 0)
            {
                return html.Substring(i, m.Index + m.Length);
            }
        }

        return html[i..];
    }

    // ------------------------------------------------------------------ sin modelo, y lo que no se entiende

    private static void SinModelo(string ruta)
    {
        var l = Abrir(ruta);
        Escribir(l, HojaDatos, 9, ColContadores, "0");
        var app = App(l);
        var html = Pagina(app);
        var caja = Recuadro(html);
        Check("sin modelo guardado (N_NUDOS = 0): en lugar de la animación, el aviso de pulsar «Extraer Modos», sin lienzo ni excepción",
            app.Modos is { Datos: null } m && m.Aviso!.Contains("pulsa «Extraer Modos» con ETABS o SAP2000 abierto", StringComparison.Ordinal)
            && caja.Contains("id=\"mv-aviso\"", StringComparison.Ordinal) && !caja.Contains("<canvas", StringComparison.Ordinal)
            && html.Contains("window.__modos={\"d\":null", StringComparison.Ordinal) && app.Graficas.All(g => g.Definicion.Nombre != "GRAF_MODO"),
            app.Modos?.Aviso ?? "sin parte");
        Check("y los botones del libro siguen ahí, sin ir a la ventana (solo señalan el aviso)",
            Regex.Matches(caja, "class=\"mv-b mv-accion").Count == 7 && caja.Contains("data-m=\"Boton_Animar\"", StringComparison.Ordinal)
            && !html.Contains("class=\"macro\" data-m=\"Boton_Animar\"", StringComparison.Ordinal));
    }

    private static void LoQueNoSeEntiende(string ruta, Esperado e)
    {
        var l = Abrir(ruta);
        Escribir(l, HojaDatos, 3, ColConex + 3, "99999");     // la primera barra apunta a un nudo que no existe
        Escribir(l, HojaDatos, 6, ColNudos + 1, "abc");       // un nudo sin su X
        Escribir(l, Hoja, 153, 10, "45");                     // un modo que no esta guardado
        Escribir(l, Hoja, 154, 10, "abc");                    // un factor que no es numero
        Escribir(l, HojaDatos, 9, ColContadores, "50000");    // mas nudos que renglones
        AppDeHoja? app = null;
        Exception? error = null;

        try
        {
            app = App(l);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        var m = app?.Modos;
        var notas = string.Join(" | ", m?.Notas ?? Array.Empty<string>());
        Check("lo que no se entiende no tumba la vista: cada cosa va como nota y se anima lo demás",
            error is null && m?.Datos is not null && m.Modo == 1 && m.Factor == 0.1
            && notas.Contains("N_NUDOS dice 50\u00A0000, pero DAT_NUDOS tiene 20\u00A0000 renglones", StringComparison.Ordinal)
            && notas.Contains("elemento de DAT_CONEX no se entiende", StringComparison.Ordinal) && notas.Contains("renglón 1)", StringComparison.Ordinal)
            && notas.Contains("1 nudo de DAT_NUDOS sin sus tres coordenadas", StringComparison.Ordinal)
            && notas.Contains("«Modo a visualizar» (CFG_MODO_ANIMAR, J153) dice 45 y hay 30 modos guardados: la animación empieza con el modo 1", StringComparison.Ordinal)
            && notas.Contains("El factor de la deformada (CFG_FACTOR, J154) dice «abc»: va 0.1", StringComparison.Ordinal),
            error?.Message ?? notas);
        Check("la barra de índice malo y las del nudo sin X no se dibujan",
            m is not null && m.Barras < e.Barras && m.Barras >= e.Barras - 6, m is null ? "" : $"{m.Barras} de {e.Barras}");
    }

    // ------------------------------------------------------------------ con el libro abierto en Excel

    /// <summary>Con los valores de Excel (vivos, el area de impresion): la tabla de los modos sale de Excel, y se dice.</summary>
    private static void ConExcel(string ruta)
    {
        var l = Abrir(ruta);
        var sinExcel = App(l);
        var area = TablaDeHoja.RangoDeVista(l.Formato, l.Formato.Hoja(Hoja)!)!.Value;
        var vivos = new Dictionary<(int Fila, int Columna), object?>(l.Calc.Valores(Hoja, area)) { [(30, 5)] = 0.5 };
        var app = AppDeHoja.Armar(l.Calc, l.Formato, Hoja, Libro, l.Botones.GetValueOrDefault(Hoja), vivos);
        var otra = AppDeHoja.Armar(l.Calc, l.Formato, Hoja, Libro, l.Botones.GetValueOrDefault(Hoja), vivos);
        var m = app.Modos;
        Check("con el libro abierto en Excel, la tabla de los modos es la de Excel (el periodo del modo 1 que dice Excel: 0.500 s), el modelo el del archivo, y una nota lo dice",
            m is not null && m.Modos[0].Etiqueta == "Modo 1 · T = 0.500 s · Y 75 %" && m.ModosAnimados == 12
            && m.Notas.Any(n => n.StartsWith("El libro está abierto en Excel", StringComparison.Ordinal)),
            m is null ? "" : m.Modos[0].Etiqueta);
        Check("con Excel se lee cada vez (no se guarda) y sin Excel vuelve lo de antes",
            !ReferenceEquals(m, otra.Modos) && ReferenceEquals(App(l).Modos, sinExcel.Modos));
    }

    // ------------------------------------------------------------------ como se reconoce la hoja

    private static void ElReconocimiento(string ruta)
    {
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos");
        Directory.CreateDirectory(dir);

        // Otro nombre de archivo: se reconoce por los nombres del libro.
        var copia = Path.Combine(dir, "Copia de modos (SAP2000) 2.xlsm");
        File.Copy(ruta, copia, overwrite: true);
        var l = Abrir(copia);
        var app = AppDeHoja.Armar(l.Calc, l.Formato, Hoja, Path.GetFileName(copia), l.Botones.GetValueOrDefault(Hoja));
        Check("una copia con otro nombre de archivo («Copia de modos (SAP2000) 2.xlsm») también se anima: se reconoce por sus nombres definidos",
            app.Modos is { ModosAnimados: 12 });

        // Sin uno de los nombres (DAT_DESPL), no es la hoja de los modos: queda como antes, con su grafica.
        var sinNombre = Path.Combine(dir, "sin-DAT_DESPL.xlsm");
        File.Copy(ruta, sinNombre, overwrite: true);

        using (var z = ZipFile.Open(sinNombre, ZipArchiveMode.Update))
        {
            var e = z.GetEntry("xl/workbook.xml")!;
            string xml;

            using (var s = new StreamReader(e.Open(), Encoding.UTF8))
            {
                xml = s.ReadToEnd();
            }

            e.Delete();
            var nueva = z.CreateEntry("xl/workbook.xml");
            using var w = new StreamWriter(nueva.Open(), new UTF8Encoding(false));
            w.Write(Regex.Replace(xml, "<definedName name=\"DAT_DESPL\">[^<]*</definedName>", string.Empty));
        }

        var l2 = Abrir(sinNombre);
        var app2 = AppDeHoja.Armar(l2.Calc, l2.Formato, Hoja, Libro, l2.Botones.GetValueOrDefault(Hoja));
        var html2 = Pagina(app2);
        Check("sin DAT_DESPL no hay animación: la hoja queda como antes, con su gráfica y sus botones de macro",
            app2.Modos is null && app2.Graficas.Any(g => g.Definicion.Nombre == "GRAF_MODO") && !app2.Firma.Contains("|modos:", StringComparison.Ordinal)
            && !html2.Contains("window.__modos", StringComparison.Ordinal) && html2.Contains("<button class=\"macro\" data-m=\"Boton_Animar\"", StringComparison.Ordinal));
        Check("la hoja oculta _DATOS no trae animación (va en la hoja de GRAF_ANCLA)", App(l, HojaDatos).Modos is null);
    }

    // ------------------------------------------------------------------ el modelo grande

    /// <summary>Un edificio de 30 pisos con 5 239 nudos y 30 modos: lo que no cabe en la pagina se dice, y sigue.</summary>
    private static void ModeloGrande(string ruta)
    {
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos");
        Directory.CreateDirectory(dir);
        var grande = Edificio.Generar(12, 12, 30, 6, 6, 3, 30, muros: true);
        var copia = Path.Combine(dir, "grande-" + Libro);
        var reloj = Stopwatch.StartNew();
        EscribirLibro(ruta, copia, grande);
        var tEscribir = reloj.Elapsed.TotalSeconds;
        reloj.Restart();
        var l = Abrir(copia);
        var tAbrir = reloj.Elapsed.TotalSeconds;
        reloj.Restart();
        var app = App(l);
        var tArmar = reloj.Elapsed.TotalMilliseconds;
        reloj.Restart();
        var html = Pagina(app);
        var tPagina = reloj.Elapsed.TotalMilliseconds;
        reloj.Restart();
        var otraVez = App(l);
        var tOtraVez = reloj.Elapsed.TotalMilliseconds;
        var m = app.Modos;
        var porModo = grande.Nudos.Count * 3;
        var caben = 400_000 / porModo;
        Console.WriteLine($"        modelo grande: {grande.Nudos.Count} nudos · {grande.Barras.Count} barras · {grande.Areas.Count} áreas · 30 modos · " +
                          $"libro {new FileInfo(copia).Length / 1048576.0:0.0} MB (escrito en {tEscribir:0.0} s, abierto en {tAbrir:0.0} s) · armar {tArmar:0} ms " +
                          $"(otra vez, de lo ya armado: {tOtraVez:0} ms) · página {tPagina:0} ms, {html.Length / 1048576.0:0.00} MB (datos {(m?.Datos?.Length ?? 0) / 1048576.0:0.00} MB)");
        Check("armar otra vez el modelo grande sin cambios no lo vuelve a leer (el mismo objeto)", ReferenceEquals(otraVez.Modos, m));
        Check($"con 5 239 nudos y 30 modos, los desplazamientos de todos no caben (son 471 510, de 400 000 que caben): se animan {caben}, los demás van apagados en la lista y una nota lo dice",
            m is not null && m.Nudos == grande.Nudos.Count && m.ModosAnimados == caben && m.Modos.Count(x => x.Falta == "no cabe en la página") == 30 - caben
            && m.Notas.Any(n => n.StartsWith("Los desplazamientos de todos los modos no caben bien en la página (5\u00A0239 nudos)", StringComparison.Ordinal)
                                && n.Contains($"los modos {caben + 1} a 30 no van", StringComparison.Ordinal)),
            m is null ? "sin parte" : $"{m.ModosAnimados} · {string.Join(" | ", m.Notas)}");
        Check("la página no pasa de 3 MB y el modo de la hoja (el 2) va",
            html.Length < 3 * 1048576 && m?.Modo == 2 && m.Modos[1].Desplazamientos is not null, $"{html.Length / 1048576.0:0.00} MB");

        // Para el script de la pagina con node (ElScript): la pagina del modelo grande.
        File.WriteAllText(Path.Combine(dir, "pagina-grande.html"), html, new UTF8Encoding(false));
        Escribir(l, Hoja, 153, 10, "30");
        var app30 = App(l);
        Check("si la hoja pide uno que no cabía (CFG_MODO_ANIMAR = 30), ese va y deja fuera otro; la firma cambia (la página se rehace)",
            app30.Modos is { Modo: 30 } m30 && m30.Modos[29].Desplazamientos is not null && m30.ModosAnimados == caben && app30.Firma != app.Firma
            && m30.Notas.Any(n => n.Contains($"los modos {caben} a 29 no van", StringComparison.Ordinal)),
            string.Join(" | ", app30.Modos?.Notas ?? Array.Empty<string>()));
    }

    // ------------------------------------------------------------------ las demas hojas

    /// <summary>Las hojas de los demas libros quedan como antes: sin parte, con la firma de siempre y sin nada de la animacion en la pagina.</summary>
    private static void LasDemasHojas(string carpetaHojas)
    {
        var malas = new List<string>();
        var revisadas = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(r => Path.GetFileName(r) != Libro).OrderBy(r => r, StringComparer.Ordinal))
        {
            var l = Abrir(ruta);

            foreach (var h in l.Formato.Hojas.Where(h => !h.Oculta).Take(3))
            {
                var app = AppDeHoja.Armar(l.Calc, l.Formato, h.Nombre, Path.GetFileName(ruta), l.Botones.GetValueOrDefault(h.Nombre));
                var html = GeneradorApp.Html(app, "x", new[] { h.Nombre }, oscuro: false);
                revisadas++;

                if (app.Modos is not null || app.Firma.Contains("|modos:", StringComparison.Ordinal) || html.Contains("window.__modos", StringComparison.Ordinal)
                    || html.Contains("mv-", StringComparison.Ordinal) || GeneradorApp.Valores(app).Contains("\"modos\"", StringComparison.Ordinal))
                {
                    malas.Add($"{Path.GetFileName(ruta)} / {h.Nombre}");
                }
            }
        }

        Check($"las hojas de los demás libros quedan como antes: sin animación, sin «|modos:» en la firma ni nada de ella en la página o en los valores ({revisadas} hojas)",
            malas.Count == 0 && revisadas > 30, string.Join(" | ", malas.Take(5)));
    }

    // ------------------------------------------------------------------ el script, con node

    /// <summary>node, si esta (la variable NODE o el PATH).</summary>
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

    private static void ElScript(string ruta, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos");
        Directory.CreateDirectory(dir);
        var pagina = Path.Combine(dir, "pagina-modos.html");
        File.WriteAllText(pagina, Pagina(App(Abrir(ruta))), new UTF8Encoding(false));

        if (Correr(node, arnes, "--modos", pagina) is not { } r)
        {
            return;
        }

        double D(JsonElement e, string k) => e.GetProperty(k).GetDouble();
        bool B(JsonElement e, string k) => e.GetProperty(k).GetBoolean();
        var abre = r.GetProperty("alAbrir");
        Check("node: los cuatro scripts de la página (datos, página, sólidos de «Extruido» de la ronda 23 y animación) cargan sin errores",
            r.GetProperty("scripts").GetInt32() == 4 && r.GetProperty("errores").GetArrayLength() == 0 && B(r, "hay"), r.GetProperty("errores").ToString());
        Check("node: al abrir anima sola el modo de la hoja (2), con λ 0.1, 30 cuadros/s y la vista 3D de ETABS (225°, 35°), en un lienzo de 1000 de ancho y el alto que pide el modelo (300 a 620; ronda 22, antes 600 fijo)",
            abre.GetProperty("modo").GetInt32() == 2 && D(abre, "factor") == 0.1 && D(abre, "vel") == 30 && D(abre, "az") == 225 && D(abre, "el") == 35 && B(abre, "jugando")
            && abre.GetProperty("lienzo")[0].GetInt32() == 1000 && abre.GetProperty("lienzo")[1].GetInt32() is >= 300 and <= 620
            && abre.GetProperty("info").GetString()!.StartsWith("Modo 2 · Traslacional X", StringComparison.Ordinal), abre.ToString());
        var c0 = r.GetProperty("primerCuadro");
        Check("node: el primer cuadro traza la estructura sin deformar y la deformada: las 148 losas rellenas con el color de --sb-slab",
            c0.GetProperty("lineas").GetInt32() > 2000 && c0.GetProperty("rellenos").GetInt32() >= 148
            && c0.GetProperty("colores").TryGetProperty("rgba(233,234,237,0.62)", out var nl) && nl.GetInt32() == 148, c0.ToString());
        var an = r.GetProperty("animando");
        var avance = D(an, "avance");
        var esperado = D(an, "esperado");
        var dif = Math.Abs(((avance - esperado + (3 * Math.PI)) % (2 * Math.PI)) - Math.PI);
        Check($"node: en un segundo pinta unos 60 cuadros y la fase avanza 0.25 rad por cuadro de la macro a 30 cuadros/s (7.5 rad, módulo 2π: {avance:0.00} contra {esperado:0.00})",
            an.GetProperty("cuadros").GetInt32() >= 55 && dif < 0.2, an.ToString());
        var pa = r.GetProperty("pausa");
        var si = r.GetProperty("sigue");
        Check("node: «Animar / Pausar» (el del libro) detiene: la fase se queda, no se pinta más ni queda nada pendiente, y el botón deja de verse oprimido",
            !B(pa, "jugando") && pa.GetProperty("cuadrosDespues").GetInt32() <= 1 && B(pa, "faseQuieta") && pa.GetProperty("relojes").GetInt32() == 0 && !B(pa, "oprimido"), pa.ToString());
        Check("node: y otra vez arranca, desde donde estaba", B(si, "jugando") && B(si, "faseCambia") && B(si, "oprimido"), si.ToString());
        var iz = r.GetProperty("izq");
        Check("node: ◄ gira la vista (azimut 225° → 240°): cambian la estructura en pantalla y el texto de la vista",
            D(iz, "az") == 240 && B(iz, "cambia") && iz.GetProperty("texto").GetString() == "azimut 240° · elevación 35°", iz.ToString());
        Check("node: ► dos veces da 210°, ▲ sube a 45° y ▼ ocho veces baja a −35°",
            D(r, "der") == 210 && D(r, "sube") == 45 && D(r, "baja") == -35, $"{D(r, "der")} · {D(r, "sube")} · {D(r, "baja")}");
        var ar = r.GetProperty("arrastre");
        Check("node: arrastrar 50 px a la derecha y 20 hacia abajo gira −20° (205°) y sube 8° (43°), como el diagrama de interacción",
            Math.Abs(D(ar, "az") - 205) < 1e-9 && Math.Abs(D(ar, "el") - 43) < 1e-9, ar.ToString());
        Check("node: la rueda acerca (zoom e^0.36 = 1.433) y el doble clic vuelve a encuadrar (1)",
            Math.Abs(D(r, "rueda") - Math.Exp(0.36)) < 1e-9 && D(r, "dobleClic") == 1, $"{D(r, "rueda")} · {D(r, "dobleClic")}");
        var om = r.GetProperty("otroModo");
        // Ronda 22: con otro modo se vuelve a encuadrar (su deformada a ±λ·H llena el lienzo), asi que la estructura sin deformar en pantalla
        // tambien puede moverse un poco (antes «sinDeformarIgual»).
        Check("node: elegir otro modo en la lista (el 3) cambia la deformada (y vuelve a encuadrar), y dice el modo",
            om.GetProperty("modo").GetInt32() == 3 && B(om, "deformadaCambia")
            && om.GetProperty("info").GetString()!.StartsWith("Modo 3 · Torsional", StringComparison.Ordinal), om.ToString());
        var pl = r.GetProperty("planta");
        var (m1, m2, m3) = (pl.GetProperty("m1"), pl.GetProperty("m2"), pl.GetProperty("m3"));
        Console.WriteLine($"        en planta: modo 1 X {D(m1, "tx"):0} px · Y {D(m1, "ty"):0} px · giro {D(m1, "giro"):0.00}; modo 2 X {D(m2, "tx"):0} · Y {D(m2, "ty"):0} · giro {D(m2, "giro"):0.00}; " +
                          $"modo 3 X {D(m3, "tx"):0} · Y {D(m3, "ty"):0} · giro {D(m3, "giro"):0.00} (mayor {D(m3, "mayorPx"):0.0} px)");
        Check("node: en planta, el modo 1 (traslacional Y) se traslada en Y, el 2 (traslacional X) en X, y el 3 (torsional) gira",
            D(pl, "az") == 270 && D(pl, "el") == 90 && D(m1, "ty") > 3 * D(m1, "tx") && Math.Abs(D(m1, "giro")) < 0.5 && D(m2, "tx") > 3 * D(m2, "ty")
            && Math.Abs(D(m2, "giro")) < 0.5 && Math.Abs(D(m3, "giro")) > 0.8, pl.ToString());
        var fa = r.GetProperty("factor");
        Check("node: el factor λ = 0.2 se toma de su caja y el texto de la escala lo dice (3.04 = 0.2 × 15.2)",
            D(fa, "factor") == 0.2 && fa.GetProperty("escala").GetString() == "λ = 0.2: el nudo que más se mueve se dibuja a 3.04 de su lugar (0.2 × 15.2, la altura del modelo).",
            fa.ToString());
        var ve = r.GetProperty("velocidad");
        Check("node: la velocidad se toma de su barra (10 cuadros/s)", D(ve, "vel") == 10 && ve.GetProperty("texto").GetString() == "10 cuadros/s", ve.ToString());
        var re = r.GetProperty("reiniciar");
        Check("node: «Reiniciar» (el del libro) deja todo como al abrir: el modo, el factor y la velocidad de la hoja, la vista 3D sin acercar, y anima",
            re.GetProperty("modo").GetInt32() == 2 && D(re, "factor") == 0.1 && D(re, "vel") == 30 && D(re, "az") == 225 && D(re, "el") == 35 && D(re, "zoom") == 1 && B(re, "jugando"),
            re.ToString());
        var h1 = r.GetProperty("hoja1");
        var h2 = r.GetProperty("hoja2");
        Check("node: los parámetros de la hoja que llegan de CadLink cambian la animación (modo 1, λ 0.2) y luego solo lo que cambió (la velocidad), sin tocar el modo elegido en la página",
            h1.GetProperty("modo").GetInt32() == 1 && D(h1, "factor") == 0.2 && D(h1, "vel") == 30
            && h2.GetProperty("modo").GetInt32() == 3 && D(h2, "factor") == 0.2 && D(h2, "vel") == 12, h1 + " · " + h2);
        var fi = r.GetProperty("final");
        Check("node: en todos los cuadros ningún punto en NaN, y el cuadro tarda poco (no hace falta quitar rellenos)",
            fi.GetProperty("nan").GetInt32() == 0 && !B(fi, "ligero"), fi.ToString());
        Check("node: los botones del libro (los 7 de ModDibujo) y los de la página no mandan nada a la ventana",
            r.GetProperty("enviados").GetInt32() == 0 && r.GetProperty("botonesDelLibro").GetArrayLength() == 7, r.GetProperty("botonesDelLibro").ToString());

        // Con cuadros lentos (cada 100 ms): el modelo chico sigue rellenando; el grande deja de rellenar mientras anima y lo dice.
        var grande = Path.Combine(dir, "pagina-grande.html");

        if (Correr(node, arnes, "--modos-lento", pagina) is { } lento)
        {
            Check("node: con cuadros lentos (cada 100 ms) el modelo de la plantilla sigue rellenando sus 148 losas (no es un modelo grande)",
                !B(lento, "ligero") && lento.GetProperty("rellenosAnimando").GetInt32() >= 148 && lento.GetProperty("estado").GetString() == "", lento.ToString());
        }

        if (File.Exists(grande) && Correr(node, arnes, "--modos-lento", grande) is { } lentoGrande)
        {
            Check("node: el modelo grande (18 870 elementos) con cuadros lentos anima sin rellenar muros y losas y lo dice; en pausa los rellena",
                B(lentoGrande, "ligero") && lentoGrande.GetProperty("rellenosAnimando").GetInt32() <= 3 && !B(lentoGrande, "jugando")
                && lentoGrande.GetProperty("rellenosEnPausa").GetInt32() >= 4440 && lentoGrande.GetProperty("nan").GetInt32() == 0
                && lentoGrande.GetProperty("estado").GetString()!.StartsWith("Modelo grande: mientras anima, muros y losas van sin relleno", StringComparison.Ordinal),
                lentoGrande.ToString());
        }
    }

    /// <summary>Corre el arnes de la pagina con node y devuelve lo que escribio (JSON), o null (y la falla) si no corrio.</summary>
    private static JsonElement? Correr(string node, string arnes, string modo, string pagina)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(modo);
        inicio.ArgumentList.Add(pagina);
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
            Check($"node: el script de la página de los modos corre ({modo} {Path.GetFileName(pagina)})", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    // ------------------------------------------------------------------ las paginas de ejemplo

    /// <summary>
    /// «dotnet run -- modos-demo [CARPETA]»: las paginas para ver en el navegador: la de la plantilla,
    /// un edificio de 6 pisos con muros, uno de unos 2 000 elementos y el grande, en claro y en oscuro.
    /// </summary>
    public static int Demo(string carpetaHojas, string salida)
    {
        Directory.CreateDirectory(salida);
        var ruta = Path.Combine(carpetaHojas, Libro);
        var paginas = new List<(string Nombre, string Ruta)> { ("plantilla", ruta) };

        foreach (var (nombre, ed) in new[]
                 {
                     ("muros", Edificio.Generar(4, 3, 6, 6, 5, 3.2, 9, muros: true)),
                     ("2000", Edificio.Generar(8, 5, 11, 6, 5, 3, 12, muros: true)),
                     ("grande", Edificio.Generar(12, 12, 30, 6, 6, 3, 30, muros: true)),
                 })
        {
            var copia = Path.Combine(salida, nombre + "-" + Libro);
            EscribirLibro(ruta, copia, ed);
            paginas.Add((nombre, copia));
        }

        foreach (var (nombre, libro) in paginas)
        {
            var l = Abrir(libro);

            if (nombre != "plantilla")
            {
                EscribirTabla(l, Entero(l.Calc.Valor(HojaDatos, 11, ColContadores)));
            }

            var reloj = Stopwatch.StartNew();
            var app = App(l);
            var ms = reloj.Elapsed.TotalMilliseconds;

            foreach (var oscuro in new[] { false, true })
            {
                var html = Pagina(app, oscuro);
                var destino = Path.Combine(salida, $"modos-{nombre}-{(oscuro ? "oscuro" : "claro")}.html");
                File.WriteAllText(destino, html, new UTF8Encoding(false));
                Console.WriteLine($"{destino}: {html.Length / 1024.0:0} KB · armar {ms:0} ms · {app.Modos?.Nudos} nudos, {app.Modos?.Barras} barras, {app.Modos?.Muros} muros, " +
                                  $"{app.Modos?.Losas} losas, {app.Modos?.ModosAnimados} de {app.Modos?.Modos.Count} modos");
            }
        }

        return 0;
    }

    private static int Entero(object? v) => v is double d ? (int)Math.Round(d) : 0;

    /// <summary>TBL_MODOS para los modos del edificio de prueba: periodo, masas y tipo (lo que escribe ModExtraccion.VolcarModos).</summary>
    internal static void EscribirTabla(LibroDePrueba l, int modos)
    {
        var (sx, sy) = (0.0, 0.0);

        for (var k = 1; k <= modos; k++)
        {
            var familia = (k - 1) % 3;
            var h = ((k - 1) / 3) + 1;
            var masa = 0.75 / (h * h);
            var (ux, uy, rz) = familia switch { 0 => (masa, 0.01, 0.01), 1 => (0.01, masa * 0.98, 0.01), _ => (0.005, 0.005, masa * 0.96) };
            sx += ux;
            sy += uy;
            var t = 0.9 / ((2 * h) - 1) * (familia switch { 0 => 1.0, 1 => 0.95, _ => 0.8 });
            var fila = 29 + k;
            Escribir(l, Hoja, fila, 4, k.ToString(Inv));
            Escribir(l, Hoja, fila, 5, t.ToString("R", Inv));
            Escribir(l, Hoja, fila, 6, ux.ToString("R", Inv));
            Escribir(l, Hoja, fila, 7, uy.ToString("R", Inv));
            Escribir(l, Hoja, fila, 8, rz.ToString("R", Inv));
            Escribir(l, Hoja, fila, 9, sx.ToString("R", Inv));
            Escribir(l, Hoja, fila, 10, sy.ToString("R", Inv));
            Escribir(l, Hoja, fila, 11, familia switch { 0 => "Traslacional X", 1 => "Traslacional Y", _ => "Torsional" });
        }
    }

    // ------------------------------------------------------------------ el edificio de prueba

    /// <summary>
    /// Un edificio de marcos regular: nx × ny claros y «pisos» pisos, columnas y trabes como barras,
    /// una losa por tablero y piso, y (con muros) cuatro muros por piso en las fachadas. Sus modos son
    /// formas conocidas: los 1, 4, 7… trasladan en X, los 2, 5, 8… en Y y los 3, 6, 9… giran, cada
    /// terna con un armónico mas (sen((2h − 1)·π·z/2H)).
    /// </summary>
    internal sealed record Edificio(List<(double X, double Y, double Z)> Nudos, List<(int A, int B)> Barras, List<(bool Muro, int[] V)> Areas, List<double[]> Modos)
    {
        public static Edificio Generar(int nx, int ny, int pisos, double claroX, double claroY, double entrepiso, int modos, bool muros)
        {
            var nudos = new List<(double X, double Y, double Z)>();
            int N(int i, int j, int k) => (k * (nx + 1) * (ny + 1)) + (j * (nx + 1)) + i;

            for (var k = 0; k <= pisos; k++)
            {
                for (var j = 0; j <= ny; j++)
                {
                    for (var i = 0; i <= nx; i++)
                    {
                        nudos.Add((i * claroX, j * claroY, k * entrepiso));
                    }
                }
            }

            var barras = new List<(int A, int B)>();
            var areas = new List<(bool Muro, int[] V)>();

            for (var k = 1; k <= pisos; k++)
            {
                for (var j = 0; j <= ny; j++)
                {
                    for (var i = 0; i <= nx; i++)
                    {
                        barras.Add((N(i, j, k - 1), N(i, j, k)));

                        if (i < nx)
                        {
                            barras.Add((N(i, j, k), N(i + 1, j, k)));
                        }

                        if (j < ny)
                        {
                            barras.Add((N(i, j, k), N(i, j + 1, k)));
                        }

                        if (i < nx && j < ny)
                        {
                            areas.Add((false, new[] { N(i, j, k), N(i + 1, j, k), N(i + 1, j + 1, k), N(i, j + 1, k) }));
                        }
                    }
                }

                if (muros)
                {
                    var (mi, mj) = (nx / 2, ny / 2);
                    areas.Add((true, new[] { N(mi, 0, k - 1), N(mi + 1, 0, k - 1), N(mi + 1, 0, k), N(mi, 0, k) }));
                    areas.Add((true, new[] { N(mi, ny, k - 1), N(mi + 1, ny, k - 1), N(mi + 1, ny, k), N(mi, ny, k) }));
                    areas.Add((true, new[] { N(0, mj, k - 1), N(0, mj + 1, k - 1), N(0, mj + 1, k), N(0, mj, k) }));
                    areas.Add((true, new[] { N(nx, mj, k - 1), N(nx, mj + 1, k - 1), N(nx, mj + 1, k), N(nx, mj, k) }));
                }
            }

            var altura = pisos * entrepiso;
            var (xc, yc) = (nx * claroX / 2, ny * claroY / 2);
            var radio = Math.Sqrt((xc * xc) + (yc * yc));
            var lista = new List<double[]>();

            for (var m = 1; m <= modos; m++)
            {
                var familia = (m - 1) % 3;
                var h = ((m - 1) / 3) + 1;
                var u = new double[nudos.Count * 3];

                for (var p = 0; p < nudos.Count; p++)
                {
                    var (x, y, z) = nudos[p];
                    var f = Math.Round(Math.Sin(((2 * h) - 1) * Math.PI * z / (2 * altura)), 12);

                    // Un modelo de ETABS da unas cuantas cifras: se redondean a 6, como la tabla.
                    (u[3 * p], u[(3 * p) + 1]) = familia switch
                    {
                        0 => (0.05 * f, 0.0),
                        1 => (0.0, 0.05 * f),
                        _ => (-0.05 * f * (y - yc) / radio, 0.05 * f * (x - xc) / radio),
                    };
                    u[3 * p] = Math.Round(u[3 * p], 6);
                    u[(3 * p) + 1] = Math.Round(u[(3 * p) + 1], 6);
                }

                lista.Add(u);
            }

            return new Edificio(nudos, barras, areas, lista);
        }
    }

    /// <summary>Escribe un modelo en _DATOS con LibroCalculo, como ModModelo.GuardarModelo (los contadores, los nudos, las conexiones y los desplazamientos).</summary>
    internal static void EscribirModelo(LibroDePrueba l, Edificio e)
    {
        for (var i = 0; i < e.Nudos.Count; i++)
        {
            var (x, y, z) = e.Nudos[i];
            var f = Renglon1 + i;
            Escribir(l, HojaDatos, f, ColNudos, (i + 1).ToString(Inv));
            Escribir(l, HojaDatos, f, ColNudos + 1, x.ToString("R", Inv));
            Escribir(l, HojaDatos, f, ColNudos + 2, y.ToString("R", Inv));
            Escribir(l, HojaDatos, f, ColNudos + 3, z.ToString("R", Inv));

            for (var k = 0; k < e.Modos.Count; k++)
            {
                for (var d = 0; d < 3; d++)
                {
                    Escribir(l, HojaDatos, f, ColDespl + (3 * k) + d, e.Modos[k][(3 * i) + d].ToString("R", Inv));
                }
            }
        }

        var r = Renglon1;

        foreach (var (a, b) in e.Barras)
        {
            foreach (var (c, v) in new[] { (0, "1"), (1, "0"), (2, "2"), (3, (a + 1).ToString(Inv)), (4, (b + 1).ToString(Inv)) })
            {
                Escribir(l, HojaDatos, r, ColConex + c, v);
            }

            r++;
        }

        foreach (var (muro, v) in e.Areas)
        {
            Escribir(l, HojaDatos, r, ColConex, "2");
            Escribir(l, HojaDatos, r, ColConex + 1, muro ? "1" : "0");
            Escribir(l, HojaDatos, r, ColConex + 2, v.Length.ToString(Inv));

            for (var k = 0; k < v.Length; k++)
            {
                Escribir(l, HojaDatos, r, ColConex + 3 + k, (v[k] + 1).ToString(Inv));
            }

            r++;
        }

        Escribir(l, HojaDatos, 9, ColContadores, e.Nudos.Count.ToString(Inv));
        Escribir(l, HojaDatos, 10, ColContadores, (e.Barras.Count + e.Areas.Count).ToString(Inv));
        Escribir(l, HojaDatos, 11, ColContadores, e.Modos.Count.ToString(Inv));
    }

    /// <summary>
    /// Una copia del libro con otra hoja _DATOS, escrita aqui como la dejaria GuardarModelo (para un
    /// modelo grande, que con LibroCalculo.Escribir tardaria minutos): la misma hoja, solo valores.
    /// </summary>
    private static void EscribirLibro(string plantilla, string destino, Edificio e)
    {
        File.Copy(plantilla, destino, overwrite: true);
        using var z = ZipFile.Open(destino, ZipArchiveMode.Update);
        var parte = "xl/" + RutaDeHoja(z, HojaDatos);
        z.GetEntry(parte)!.Delete();
        using var w = new StreamWriter(z.CreateEntry(parte, CompressionLevel.Fastest).Open(), new UTF8Encoding(false), 1 << 16);
        w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        var conex = e.Barras.Select(b => new[] { 1, 0, 2, b.A + 1, b.B + 1 }).Concat(e.Areas.Select(a => new[] { 2, a.Muro ? 1 : 0, a.V.Length }.Concat(a.V.Select(v => v + 1)).ToArray())).ToList();
        var renglones = Math.Max(e.Nudos.Count, conex.Count);
        var contadores = new Dictionary<int, double> { [9] = e.Nudos.Count, [10] = conex.Count, [11] = e.Modos.Count };

        void Celda(int f, int c, double v) =>
            w.Write($"<c r=\"{LibroConFormato.NombreColumna(c)}{f.ToString(Inv)}\"><v>{v.ToString("R", Inv)}</v></c>");

        for (var i = 0; i < renglones; i++)
        {
            var f = Renglon1 + i;
            w.Write($"<row r=\"{f.ToString(Inv)}\">");

            if (i < e.Nudos.Count)
            {
                Celda(f, ColNudos, i + 1);
                Celda(f, ColNudos + 1, e.Nudos[i].X);
                Celda(f, ColNudos + 2, e.Nudos[i].Y);
                Celda(f, ColNudos + 3, e.Nudos[i].Z);
            }

            if (i < conex.Count)
            {
                for (var k = 0; k < conex[i].Length; k++)
                {
                    Celda(f, ColConex + k, conex[i][k]);
                }
            }

            if (i < e.Nudos.Count)
            {
                for (var k = 0; k < e.Modos.Count * 3; k++)
                {
                    Celda(f, ColDespl + k, e.Modos[k / 3][(3 * i) + (k % 3)]);
                }
            }

            if (contadores.TryGetValue(f, out var n))
            {
                Celda(f, ColContadores, n);
            }

            w.Write("</row>");
        }

        w.Write("</sheetData></worksheet>");
    }

    /// <summary>«worksheets/sheet2.xml»: la parte de una hoja, por su nombre (workbook.xml y sus relaciones).</summary>
    private static string RutaDeHoja(ZipArchive z, string hoja)
    {
        string Texto(string parte)
        {
            using var s = new StreamReader(z.GetEntry(parte)!.Open(), Encoding.UTF8);
            return s.ReadToEnd();
        }

        var rid = Regex.Match(Texto("xl/workbook.xml"), "<sheet name=\"" + Regex.Escape(hoja) + "\"[^>]*r:id=\"([^\"]+)\"").Groups[1].Value;
        return Regex.Match(Texto("xl/_rels/workbook.xml.rels"), "Id=\"" + rid + "\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
    }

    // ------------------------------------------------------------------ lo que se espera, del XML

    /// <summary>
    /// Lo que dice _DATOS, leido aqui del XML del libro sin CadLink: los contadores, los nudos, las
    /// barras y areas que se pueden dibujar (tipo 1 con 2 vertices, tipo 2 con 3 a 8, indices de nudos
    /// que existen), los nudos que usan, y por cada modo con desplazamientos el mayor |u| y las
    /// milesimas de cada nudo usado.
    /// </summary>
    private sealed class Esperado
    {
        public int NumeroDeNudos { get; private init; }

        public int NumeroDeConexiones { get; private init; }

        public int NumeroDeModos { get; private init; }

        public double[] Xyz { get; private init; } = Array.Empty<double>();

        public List<int> Usados { get; } = new();

        public List<(int A, int B)> BarrasNudos { get; } = new();

        public List<(bool Muro, int[] V)> AreasNudos { get; } = new();

        public int Barras => BarrasNudos.Count;

        public int Muros => AreasNudos.Count(a => a.Muro);

        public int Losas => AreasNudos.Count(a => !a.Muro);

        public double Altura { get; private set; }

        public SortedDictionary<int, (double Mayor, int[] Q)> Mayores { get; } = new();

        private Dictionary<(int Fila, int Columna), double> _celdas = new();

        public double Despl(int modo, int renglon, int d) => _celdas.GetValueOrDefault((Renglon1 + renglon, ColDespl + (3 * (modo - 1)) + d));

        public static Esperado Leer(string ruta)
        {
            using var z = ZipFile.OpenRead(ruta);
            var celdas = new Dictionary<(int Fila, int Columna), double>();
            using (var s = z.GetEntry("xl/" + RutaDeHoja(z, HojaDatos))!.Open())
            using (var x = XmlReader.Create(s))
            {
                string? r = null;
                string? t = null;

                while (x.Read())
                {
                    if (x.NodeType == XmlNodeType.Element && x.LocalName == "c")
                    {
                        r = x.GetAttribute("r");
                        t = x.GetAttribute("t");
                    }
                    else if (x.NodeType == XmlNodeType.Element && x.LocalName == "v" && r is not null && t is null or "n")
                    {
                        var v = x.ReadElementContentAsString();
                        var m = Regex.Match(r, "^([A-Z]+)(\\d+)$");
                        var col = m.Groups[1].Value.Aggregate(0, (acc, ch) => (acc * 26) + (ch - 'A' + 1));

                        if (double.TryParse(v, NumberStyles.Float, Inv, out var d))
                        {
                            celdas[(int.Parse(m.Groups[2].Value, Inv), col)] = d;
                        }
                    }
                }
            }

            double? C(int f, int c) => celdas.TryGetValue((f, c), out var v) ? v : null;
            var nn = (int)(C(9, ColContadores) ?? 0);
            var nc = (int)(C(10, ColContadores) ?? 0);
            var nm = (int)(C(11, ColContadores) ?? 0);
            var e = new Esperado { NumeroDeNudos = nn, NumeroDeConexiones = nc, NumeroDeModos = nm, Xyz = new double[nn * 3], _celdas = celdas };

            for (var i = 0; i < nn; i++)
            {
                for (var d = 0; d < 3; d++)
                {
                    e.Xyz[(3 * i) + d] = C(Renglon1 + i, ColNudos + 1 + d) ?? 0;
                }
            }

            var usados = new bool[nn];

            for (var i = 0; i < nc; i++)
            {
                var f = Renglon1 + i;
                var tipo = (int)(C(f, ColConex) ?? 0);
                var nv = (int)(C(f, ColConex + 2) ?? 0);
                var v = Enumerable.Range(0, Math.Max(0, Math.Min(nv, 8))).Select(k => (int)(C(f, ColConex + 3 + k) ?? 0) - 1).ToArray();

                if (!((tipo == 1 && nv == 2) || (tipo == 2 && nv is >= 3 and <= 8)) || v.Any(k => k < 0 || k >= nn))
                {
                    continue;
                }

                foreach (var k in v)
                {
                    usados[k] = true;
                }

                if (tipo == 1)
                {
                    e.BarrasNudos.Add((v[0], v[1]));
                }
                else
                {
                    e.AreasNudos.Add(((C(f, ColConex + 1) ?? 0) != 0, v));
                }
            }

            e.Usados.AddRange(Enumerable.Range(0, nn).Where(i => usados[i]));
            e.Altura = e.Usados.Max(i => e.Xyz[(3 * i) + 2]) - e.Usados.Min(i => e.Xyz[(3 * i) + 2]);

            for (var k = 1; k <= nm; k++)
            {
                var hay = e.Usados.Any(i => Enumerable.Range(0, 3).Any(d => celdas.ContainsKey((Renglon1 + i, ColDespl + (3 * (k - 1)) + d))));
                var mayor = e.Usados.Max(i => Math.Sqrt(Enumerable.Range(0, 3).Sum(d => Math.Pow(e.Despl(k, i, d), 2))));

                if (!hay || mayor <= 0)
                {
                    continue;
                }

                var q = e.Usados.SelectMany(i => Enumerable.Range(0, 3).Select(d => (int)Math.Round(1000 * e.Despl(k, i, d) / mayor, MidpointRounding.AwayFromZero))).ToArray();
                e.Mayores[k] = (mayor, q);
            }

            return e;
        }
    }
}
