using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [14] EL REFUERZO DEL MURO EN LA VISTA DE LA HOJA (VARILLAS EN LAS JUNTAS, MALLA ELECTROSOLDADA Y EL
//  MURO DE CONCRETO ARMADO)
//
//  Con los libros de Plantillas/Hojas tal cual, en memoria (los archivos no se tocan): «Rev. Muros.Mampo»
//  (DATOS y sus hojas CS) y «MUROS DE CONCRETO ARMADO - NTC 2023» (MURO). Lo que se espera se lee aqui
//  mismo de las celdas del libro por su direccion (DATOS E36…E42, E56, E69; CS-PB AM7…BD8; los nombres
//  mc_ del libro de concreto y su _ARMADO) y se cuenta con formulas de esta prueba (juntas, alambres,
//  fijadores, estribos, horizontales y verticales), no con las del dibujo. Los datos se cambian con
//  LibroCalculo.Escribir, como cuando el usuario escribe en la vista. El script del recuadro se prueba
//  con node (js/refuerzo.js).
//
//  «dotnet run -- refuerzo» corre solo esta seccion; «dotnet run -- refuerzo-demo [CARPETA]» escribe las
//  paginas de ejemplo para verlas en el navegador (DATOS con cada opcion de E69, una hoja CS y MURO, en
//  claro y en oscuro).
// ============================================================================

internal static class PruebaRefuerzo
{
    private const string LibroMamposteria = "Rev. Muros.Mampo.xlsm";
    private const string LibroConcreto = "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx";

    // Las celdas de Rev. Muros que mueven el dibujo (la prueba las lee por su direccion; CadLink, por sus rotulos).
    private const int ColE = 5;
    private const int FilaOpcion = 69;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private sealed record Libro(string Ruta, LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones);

    private static Libro Abrir(string ruta) => new(ruta, LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), BotonesMacro.Leer(ruta));

    private static AppDeHoja App(Libro l, string hoja) =>
        AppDeHoja.Armar(l.Calc, l.Formato, hoja, Path.GetFileName(l.Ruta), l.Botones.GetValueOrDefault(hoja));

    private static string Pagina(AppDeHoja app, bool oscuro = false) =>
        GeneradorApp.Html(app, Path.GetFileNameWithoutExtension(app.Libro), new[] { app.Hoja }, oscuro);

    private static void Escribir(Libro l, string hoja, int f, int c, string v)
    {
        if (!l.Calc.Escribir(hoja, f, c, v, out var error))
        {
            throw new InvalidOperationException($"no se pudo escribir {hoja}!{LibroConFormato.NombreColumna(c)}{f}: {error}");
        }
    }

    private static void EscribirNombre(Libro l, string nombre, string v)
    {
        var (hoja, rango) = l.Formato.Nombres[nombre];
        Escribir(l, hoja, rango.Fila1, rango.Columna1, v);
    }

    /// <summary>Lo que trae la celda en el libro (para dejarla como estaba despues de un caso).</summary>
    private static string Original(Libro l, string hoja, int f, int c) => l.Formato.Hoja(hoja)?.Celdas.GetValueOrDefault((f, c)).Valor switch
    {
        double d => d.ToString("R", Inv),
        string t => t,
        bool b => b ? "VERDADERO" : "FALSO",
        _ => string.Empty,
    };

    private static string OriginalDelNombre(Libro l, string nombre)
    {
        var (hoja, rango) = l.Formato.Nombres[nombre];
        return Original(l, hoja, rango.Fila1, rango.Columna1);
    }

    private static double? Num(object? v) => v switch
    {
        double d => d,
        string s when double.TryParse(s, NumberStyles.Float, Inv, out var d) => d,
        _ => null,
    };

    private static double N(Libro l, string hoja, int f, int c) => Num(l.Calc.Valor(hoja, f, c)) ?? double.NaN;

    private static string T(Libro l, string hoja, int f, int c) => Convert.ToString(l.Calc.Valor(hoja, f, c), Inv)?.Trim() ?? string.Empty;

    private static double NombreNum(Libro l, string nombre)
    {
        var (hoja, rango) = l.Formato.Nombres[nombre];
        return N(l, hoja, rango.Fila1, rango.Columna1);
    }

    private static bool Cerca(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol;

    /// <summary>Las primitivas de un dibujo de una capa (la clase del SVG), del tipo pedido.</summary>
    private static int Cuenta<TPrimitiva>(DibujoDelRefuerzo d, string capa) where TPrimitiva : Primitiva =>
        d.Escena.Primitivas.OfType<TPrimitiva>().Count(p => p.Capa == capa);

    private static int Cuenta(DibujoDelRefuerzo d, string capa) => d.Escena.Primitivas.Count(p => p.Capa == capa);

    /// <summary>Lo de adentro del recuadro en la pagina (entre su div y el que lo cierra), o null.</summary>
    private static string? Recuadro(string html)
    {
        const string inicio = "<div class=\"refuerzo\" id=\"rmu\">";
        var i = html.IndexOf(inicio, StringComparison.Ordinal);

        if (i < 0)
        {
            return null;
        }

        var desde = i + inicio.Length;
        var nivel = 1;

        foreach (Match m in Regex.Matches(html[desde..], @"<div\b|</div>"))
        {
            nivel += m.Value == "</div>" ? -1 : 1;

            if (nivel == 0)
            {
                return html.Substring(desde, m.Index);
            }
        }

        return null;
    }

    /// <summary>El recuadro que manda Valores (refuerzo.h), o null si no lo manda.</summary>
    private static string? RecuadroDeLosValores(string json)
    {
        using var d = JsonDocument.Parse(json);
        return d.RootElement.TryGetProperty("refuerzo", out var r) ? r.GetProperty("h").GetString() : null;
    }

    // ---- lo que se espera, con formulas de esta prueba

    /// <summary>Las juntas con varillas: la hilada n, 2n… mientras quede media hilada abajo de la dala.</summary>
    private static int Juntas(double h, double sh, double hilada)
    {
        var n = 0;

        for (var k = 1; k * sh < h - (hilada / 2) - 1e-9; k++)
        {
            n++;
        }

        return n;
    }

    /// <summary>Los alambres de la malla en un largo, con 5 cm libres en cada orilla.</summary>
    private static int Alambres(double largo, double s) => (int)Math.Floor(((largo - 10) / s) + 1e-9) + 1;

    /// <summary>Los estribos del castillo en H: a min(s, hc/2) en H0 = max(H/6, 40) de cada extremo (el primero a 5 cm) y a s en medio.</summary>
    private static int EstribosDeCastillo(double h, double s, double hc)
    {
        var h0 = Math.Min(Math.Max(h / 6, 40), h / 2);
        var s0 = Math.Min(s, hc / 2);
        var extremo = (int)Math.Floor(((h0 - 5) / s0) + 1e-9) + 1;
        var ultimo = 5 + ((extremo - 1) * s0);
        var tramos = Math.Max(1, (int)Math.Ceiling(((h - (2 * ultimo)) / s) - 1e-9));
        return (2 * extremo) + tramos - 1;
    }

    /// <summary>Cada s desde 5 cm, sin llegar a 1 cm del final.</summary>
    private static int CadaDesde5(double s, double alto) => (int)Math.Floor(((alto - 1 - 5) / s) - 1e-9) + 1;

    // ------------------------------------------------------------------ la seccion

    public static void Todo(string carpetaHojas, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var rutaM = Path.Combine(carpetaHojas, LibroMamposteria);
        var rutaC = Path.Combine(carpetaHojas, LibroConcreto);
        Check("están los dos libros de muros en Plantillas/Hojas", File.Exists(rutaM) && File.Exists(rutaC), rutaM + " · " + rutaC);

        if (!File.Exists(rutaM) || !File.Exists(rutaC))
        {
            return;
        }

        Mamposteria(rutaM);
        LasOpciones(rutaM);
        LasHojasCs(rutaM);
        LosDatos(rutaM);
        ElNumero2(rutaM);
        LoQueNoSeEntiende(rutaM);
        Concreto(rutaC);
        ConcretoConOtrosDatos(rutaC);
        LosTemas(rutaM, rutaC);
        LasDemasHojas(carpetaHojas);
        ElScript(rutaM, arnes);
        ConLoInteractivo(rutaM, rutaC, arnes);
    }

    // ------------------------------------------------------------------ Rev. Muros: DATOS

    /// <summary>En DATOS, debajo de E69: el muro tipico de planta baja con las medidas de DATOS y el refuerzo de CS-PB.</summary>
    private static void Mamposteria(string ruta)
    {
        var l = Abrir(ruta);
        var reloj = Stopwatch.StartNew();
        var app = App(l, "DATOS");
        var ms = reloj.Elapsed.TotalMilliseconds;
        var p = app.Refuerzo;
        Check("Rev. Muros, DATOS: lleva el recuadro «Refuerzo del muro» con el muro de mampostería", p?.Mamposteria is not null && p.Concreto is null, p?.Aviso ?? string.Empty);

        if (p?.Mamposteria is not { } m)
        {
            return;
        }

        Console.WriteLine($"        DATOS: ancla {LibroConFormato.NombreColumna(p.Columna)}{p.Fila} · {p.Subtitulo} · la hoja como app en {ms:0} ms");
        var bloque = app.Bloques.First(b => b.Partes.Contains(p));
        var i = bloque.Partes.IndexOf(p);
        Check("va en el apartado de E69, justo después de su renglón (y antes de lo que sigue abajo)",
            p.Fila == FilaOpcion && p.Columna == ColE
            && bloque.Partes.Take(i).OfType<RenglonApp>().All(r => r.Fila <= FilaOpcion)
            && bloque.Partes.Skip(i + 1).OfType<RenglonApp>().All(r => r.Fila > FilaOpcion),
            $"fila {p.Fila}, columna {p.Columna}");
        Check("la firma de la app lleva el ancla y la opción («|ref:69:Malla»)", app.Firma.EndsWith("|ref:69:Malla", StringComparison.Ordinal), app.Firma[^Math.Min(40, app.Firma.Length)..]);
        Check($"la opción es la de E69 («{T(l, "DATOS", FilaOpcion, ColE)}»): malla, con su celda y sus 3 opciones de la lista",
            p.Opcion == RefuerzoHorizontalDeMuro.Malla && p.CeldaDeLaOpcion == "DATOS E69" && p.CeldaOpcionEnLaHoja == (FilaOpcion, ColE)
            && p.OpcionesDeLaCelda.SequenceEqual(new[] { "MALLA ELECTROSOLDADA", "VARILLAS EN JUNTAS", "AMBOS" }),
            string.Join(",", p.OpcionesDeLaCelda));

        // Las medidas: las de DATOS por su direccion.
        var diametros = Enumerable.Range(13, 7).ToDictionary(f => T(l, "DATOS", f, 9), f => N(l, "DATOS", f, 10) / 10);
        var h = N(l, "DATOS", 56, ColE);
        Check("las medidas del muro son las de DATOS: t, bc, hc, barras y estribo del castillo, hj, f'c, fy y la H de planta baja",
            Cerca(m.Espesor, N(l, "DATOS", 36, ColE)) && Cerca(m.Bc, N(l, "DATOS", 37, ColE)) && Cerca(m.Hc, N(l, "DATOS", 38, ColE))
            && m.BarrasCastillo == (int)N(l, "DATOS", 39, ColE) && m.BarraCastillo == "#" + T(l, "DATOS", 40, ColE)
            && Cerca(m.DbCastillo, diametros[T(l, "DATOS", 40, ColE)]) && m.EstriboCastillo == "#" + T(l, "DATOS", 41, ColE)
            && Cerca(m.DbEstribo, diametros[T(l, "DATOS", 41, ColE)]) && Cerca(m.SEstribo, N(l, "DATOS", 42, ColE))
            && Cerca(m.Junta, N(l, "DATOS", 22, ColE)) && Cerca(m.Fc, N(l, "DATOS", 23, ColE)) && Cerca(m.Fy, N(l, "DATOS", 18, ColE))
            && Cerca(m.FyEstribo, N(l, "DATOS", 19, ColE)) && Cerca(m.H, h) && m.Nivel == "PLANTA BAJA" && m.PlantaBaja
            && m.HayNivelArriba == (N(l, "DATOS", 14, ColE) > 1),
            $"t {m.Espesor} · {m.Bc}×{m.Hc} · {m.BarrasCastillo}{m.BarraCastillo} Ø{m.DbCastillo} · E{m.EstriboCastillo}@{m.SEstribo} · hj {m.Junta} · f'c {m.Fc} · H {m.H}");
        Check("el largo del tablero es el mayor que permite 6.2.1.1.a entre castillos: min(1.5 H, 4 m) − hc", Cerca(m.Longitud, Math.Min(1.5 * h, 400) - m.Hc), $"{m.Longitud}");

        // El refuerzo: el de CS-PB por su direccion.
        Check("el refuerzo es el de la primera hoja CS (CS-PB, renglones 7 y 8): malla, caras, fy; varilla, por junta, hiladas, altura de hilada, fy",
            m.HojaDelRefuerzo == "CS-PB" && m.Malla == T(l, "CS-PB", 7, 39).ToUpperInvariant() && m.Caras == (int)N(l, "CS-PB", 7, 40)
            && Cerca(m.FyMalla, N(l, "CS-PB", 7, 42)) && Cerca(m.AreaMalla, N(l, "CS-PB", 8, 39)) && m.Varilla == T(l, "CS-PB", 7, 54)
            && Cerca(m.DbVarilla, diametros[T(l, "CS-PB", 7, 54)]) && m.VarillasPorJunta == (int)N(l, "CS-PB", 7, 55) && Cerca(m.FyVarillas, N(l, "CS-PB", 7, 56))
            && m.Hiladas == (int)N(l, "CS-PB", 8, 54) && Cerca(m.Hilada, N(l, "CS-PB", 8, 55)),
            $"{m.Malla} ×{m.Caras} fy {m.FyMalla} As {m.AreaMalla} · #{m.Varilla} ×{m.VarillasPorJunta} cada {m.Hiladas} de {m.Hilada} fy {m.FyVarillas}");
        Check("la malla 6X6-8/8 sale de la tabla de DATOS: alambre de 4.11 mm a 6 pulgadas (15.24 cm), pareja",
            Cerca(m.DbAlambre, N(l, "DATOS", 24, 11) / 10) && Cerca(m.SeparacionMalla, 15.24) && m.MallaPareja, $"{m.DbAlambre} · {m.SeparacionMalla}");
        Check("sin notas de lo que no se pudo leer (el libro trae todo)", p.Notas.Count == 0 && p.Aviso is null, string.Join(" | ", p.Notas));

        // La lamina de la malla: el alzado con los alambres, los fijadores y los estribos que salen de los datos.
        var laminas = DibujoDeRefuerzo.Laminas(p);
        Check("con MALLA ELECTROSOLDADA va una lámina: la de la malla (6.5.4), con su alzado y su planta", laminas.Count == 1 && laminas[0].Clave == "malla" && laminas[0].Dibujos.Count == 2,
            string.Join(",", laminas.Select(x => x.Clave + ":" + x.Dibujos.Count)));
        var alzado = laminas[0].Dibujos[0];
        var (lt, ht) = (m.Longitud + (2 * m.Hc), m.H + (2 * Math.Max(10, m.Hc)));
        var (nv, nh) = (Alambres(lt, m.SeparacionMalla), Alambres(ht, m.SeparacionMalla));
        var cada = (int)Math.Floor((45 / m.SeparacionMalla) + 1e-9);
        var fijadores = (int)Math.Ceiling(nv / (double)cada) * (int)Math.Ceiling(nh / (double)cada);
        Check($"el alzado de la malla: {nv} alambres verticales y {nh} horizontales en el muro de {lt} × {ht} cm (sobre castillos y dalas, 5 cm libres en las orillas)",
            Cuenta<Linea>(alzado, "malla-vertical") == nv && Cuenta<Linea>(alzado, "malla-horizontal") == nh,
            $"{Cuenta(alzado, "malla-vertical")} y {Cuenta(alzado, "malla-horizontal")}");
        Check($"los fijadores van en los cruces, uno cada {cada} alambres (no más de 45 cm, 4.2.6.3.2): {fijadores}", Cuenta<Circulo>(alzado, "fijador") == fijadores, $"{Cuenta(alzado, "fijador")}");
        var ec = EstribosDeCastillo(m.H, m.SEstribo, m.Hc);
        var ed = (int)Math.Floor(((m.Longitud - 10) / m.SEstribo) + 1e-9) + 1;
        Check($"los estribos: {ec} en cada castillo (a min(s, hc/2) en H0 de cada extremo, 6.2.3.2) y {ed} en cada dala",
            Cuenta<Linea>(alzado, "estribo-castillo") == 2 * ec && Cuenta<Linea>(alzado, "estribo-dala") == 2 * ed,
            $"{Cuenta(alzado, "estribo-castillo")} y {Cuenta(alzado, "estribo-dala")}");
        Check("el aplanado de mortero que cubre la malla, el muro, los castillos y las dalas, con las barras de los castillos",
            Cuenta<Poligono>(alzado, "aplanado") == 1 && Cuenta(alzado, "castillo") >= 2 && Cuenta(alzado, "dala") >= 2
            && Cuenta<Polilinea>(alzado, "barra-castillo") == 2 * Math.Max(2, (int)Math.Ceiling(m.BarrasCastillo / 2.0)),
            $"aplanado {Cuenta(alzado, "aplanado")} · castillo {Cuenta(alzado, "castillo")} · dala {Cuenta(alzado, "dala")} · barras {Cuenta(alzado, "barra-castillo")}");
        var notas = laminas[0].Notas;
        Check("las notas de la malla con la norma: calibres iguales, fyh ≤ 5 000, fijadores (CUMPLE)",
            notas.Count(n => n.Estado == "cumple") >= 3 && notas.All(n => n.Estado != "no-cumple")
            && notas.Any(n => n.Texto.Contains("6.5.4.1.3", StringComparison.Ordinal)) && notas.Any(n => n.Texto.Contains("4.2.6.3.2", StringComparison.Ordinal)),
            string.Join(" | ", notas.Select(n => n.Estado + ":" + n.Texto[..Math.Min(40, n.Texto.Length)])));

        // La pagina: el recuadro con sus botones, SVG que se leen como XML, y sin palabras que no van.
        var html = Pagina(app);
        var r = Recuadro(html) ?? string.Empty;
        var botones = Regex.Matches(r, "<button type=\"button\" class=\"rm-opcion( activa)?\" aria-pressed=\"(true|false)\" data-f=\"(\\d+)\" data-c=\"(\\d+)\" data-v=\"([^\"]*)\">")
            .Select(x => (Activa: x.Groups[1].Success, F: x.Groups[3].Value, C: x.Groups[4].Value, V: x.Groups[5].Value)).ToList();
        Check("en la página, el recuadro lleva un botón por opción de E69 (escriben la fila 69, columna 5), el de la malla oprimido",
            botones.Count == 3 && botones.All(b => b.F == "69" && b.C == "5") && botones.Select(b => b.V).SequenceEqual(p.OpcionesDeLaCelda)
            && botones.Count(b => b.Activa) == 1 && botones.Single(b => b.Activa).V == "MALLA ELECTROSOLDADA",
            string.Join(" | ", botones));
        SvgBien("DATOS", r, 2);
        Check("el recuadro y sus dibujos dicen «muro», nunca el nombre peruano del muro de concreto (regla del usuario)", !Regex.IsMatch(r, @"\bplacas?\b", RegexOptions.IgnoreCase));
    }

    /// <summary>Los SVG del recuadro: cuantos, que se leen como XML, con su nombre y sin los id repetidos de SvgDeEscena, sobre papel blanco.</summary>
    private static void SvgBien(string donde, string recuadro, int cuantos)
    {
        var svgs = Regex.Matches(recuadro, @"<svg[\s\S]*?</svg>").Select(x => x.Value).ToList();
        var malos = new List<string>();

        foreach (var s in svgs)
        {
            try
            {
                var x = new XmlDocument();
                x.LoadXml(s);

                if (x.DocumentElement?.GetAttribute("role") != "img" || x.DocumentElement.GetAttribute("aria-label").Length == 0)
                {
                    malos.Add("sin role/aria-label");
                }
            }
            catch (XmlException ex)
            {
                malos.Add(ex.Message);
            }
        }

        Check($"{donde}: {cuantos} dibujos en SVG que se leen como XML, con su nombre (role=img), sin id repetidos y sobre papel blanco",
            svgs.Count == cuantos && malos.Count == 0 && !recuadro.Contains(" id=\"fondo\"", StringComparison.Ordinal) && !recuadro.Contains(" id=\"primitivas\"", StringComparison.Ordinal)
            && svgs.All(s => Regex.IsMatch(s, "^<svg[^>]*>\\s*<rect x=\"0\" y=\"0\"[^>]*fill=\"#FFFFFF\"")),
            $"{svgs.Count} SVG · " + string.Join(" | ", malos.Take(3)));
    }

    // ------------------------------------------------------------------ las tres opciones de E69

    private static void LasOpciones(string ruta)
    {
        var l = Abrir(ruta);
        var app0 = App(l, "DATOS");
        var firma0 = app0.Firma;
        var hojaCs0 = App(l, "CS-PB").Firma;
        Escribir(l, "DATOS", FilaOpcion, ColE, "VARILLAS EN JUNTAS");
        var app = App(l, "DATOS");
        var p = app.Refuerzo!;
        var m = p.Mamposteria!;
        var laminas = DibujoDeRefuerzo.Laminas(p);
        Check("con VARILLAS EN JUNTAS: una lámina, la de las varillas (6.5.3), con el alzado, el corte de la junta y la planta del anclaje",
            p.Opcion == RefuerzoHorizontalDeMuro.VarillasEnJuntas && laminas.Count == 1 && laminas[0].Clave == "varillas" && laminas[0].Dibujos.Count == 3,
            string.Join(",", laminas.Select(x => x.Clave + ":" + x.Dibujos.Count)));
        var alzado = laminas[0].Dibujos[0];
        var juntas = Juntas(m.H, m.Hiladas * m.Hilada, m.Hilada);
        Check($"el alzado: {juntas} juntas con varillas (cada {m.Hiladas} hiladas de {m.Hilada} cm, sh = {m.Hiladas * m.Hilada} cm, en H = {m.H} cm), cada una con su doblez en los dos castillos, y sin malla",
            Cuenta<Polilinea>(alzado, "varilla-junta") == juntas && alzado.Escena.Primitivas.OfType<Polilinea>().Where(x => x.Capa == "varilla-junta").All(x => x.Puntos.Count == 4)
            && Cuenta(alzado, "malla-vertical") == 0 && Cuenta(alzado, "aplanado") == 0,
            $"{Cuenta(alzado, "varilla-junta")}");
        var a = GeometriaDeRefuerzo.Anclaje(m);
        var dentro = m.Hc - 1 - m.DbEstribo;
        Check($"el doblez en el castillo: tramo recto de 12 db = {12 * m.DbVarilla:0.00} cm, junto al estribo de afuera: la varilla entra {dentro:0.00} cm en el castillo de {m.Hc} cm",
            Cerca(a.Gancho, 12 * m.DbVarilla) && Cerca(a.DentroDelCastillo, dentro) && Cerca(a.EjeDelGancho, 1 + m.DbEstribo + (m.DbVarilla / 2)),
            $"{a.Gancho} · {a.DentroDelCastillo} · {a.EjeDelGancho}");
        var notas = laminas[0].Notas;
        var cabe = m.DbVarilla <= (0.75 * m.Junta) + 1e-9;
        Check($"las notas de las varillas: sh ≤ 6 hiladas y 45 cm, fyh = 4 200 de la varilla de grado 42 (≤ 6 000, CUMPLE), Ø entre 3.5 mm y 0.75 hj ({(cabe ? "CUMPLE: la #2.5 de 7.9 mm cabe en la junta de 1.2 cm" : "NO CUMPLE")}); sin el desarrollo en el castillo («omite la revisión»)",
            cabe && Cerca(m.Junta, 1.2) && Cerca(m.FyVarillas, 4200) && notas.Count(n => n.Estado == "cumple") >= 3 && notas.All(n => n.Estado != "no-cumple")
            && notas.Any(n => n.Texto.Contains("4.2.2.2.1", StringComparison.Ordinal) && n.Estado == "cumple")
            && notas.Any(n => n.Texto.StartsWith("fyh = 4 200 kg/cm² (varilla de grado 42): no más de 6 000 (6.5.3.1.3).", StringComparison.Ordinal) && n.Estado == "cumple")
            && notas.Any(n => n.Texto.Contains("6.5.3.2.1", StringComparison.Ordinal))
            && !notas.Any(n => n.Texto.Contains("Ldh", StringComparison.Ordinal) || n.Texto.Contains("4.2.6.2.5", StringComparison.Ordinal) || n.Texto.Contains("desarrolla", StringComparison.Ordinal)),
            string.Join(" | ", notas.Select(n => n.Estado + ":" + n.Texto[..Math.Min(40, n.Texto.Length)])));
        var planta = laminas[0].Dibujos[2];
        var textosPlanta = planta.Escena.Primitivas.OfType<CadLink.Diseno.Graficos.Texto>().Select(t => t.Cadena).ToList();
        Check($"la planta del anclaje dibuja el doblez a 90° y dice lo que entra la varilla ({Math.Round(dentro, 1).ToString(Inv)}), sin Ldh, sin la sección crítica y nada en rojo",
            Cuenta(planta, "doblez") == m.VarillasPorJunta && Cuenta(planta, "seccion-critica") == 0
            && textosPlanta.Any(t => t.StartsWith("Doblez a 90° hacia abajo", StringComparison.Ordinal)) && textosPlanta.Contains(Math.Round(dentro, 1).ToString(Inv))
            && !textosPlanta.Any(t => t.Contains("Ldh", StringComparison.Ordinal) || t.Contains("Sección crítica", StringComparison.Ordinal))
            && planta.Escena.Primitivas.OfType<CadLink.Diseno.Graficos.Texto>().All(t => t.Color != CadLink.Diseno.Graficos.Color32.DeHex("#dc2626"))
            && !planta.Descripcion.Contains("Ldh", StringComparison.Ordinal),
            string.Join(" | ", textosPlanta));
        Check("la firma de DATOS cambia con la opción (la página se rehace y la nota de E69 dice la nueva); la de CS-PB, no",
            app.Firma != firma0 && app.Firma.EndsWith("|ref:69:VarillasEnJuntas", StringComparison.Ordinal) && App(l, "CS-PB").Firma == hojaCs0);
        var r = Recuadro(Pagina(app)) ?? string.Empty;
        Check("en la página, el botón oprimido es el de las varillas", Regex.IsMatch(r, "class=\"rm-opcion activa\" aria-pressed=\"true\" data-f=\"69\" data-c=\"5\" data-v=\"VARILLAS EN JUNTAS\""));
        SvgBien("DATOS con varillas", r, 3);

        Escribir(l, "DATOS", FilaOpcion, ColE, "AMBOS");
        var ambos = App(l, "DATOS").Refuerzo!;
        var la = DibujoDeRefuerzo.Laminas(ambos);
        Check("con AMBOS: las dos láminas, primero la de las varillas y luego la de la malla", ambos.Opcion == RefuerzoHorizontalDeMuro.Ambos && la.Select(x => x.Clave).SequenceEqual(new[] { "varillas", "malla" }),
            string.Join(",", la.Select(x => x.Clave)));
        SvgBien("DATOS con ambos", Recuadro(Pagina(App(l, "DATOS"))) ?? string.Empty, 5);
        Check("la hoja CS-PB sigue a DATOS E69 (también dibuja las dos)", DibujoDeRefuerzo.Laminas(App(l, "CS-PB").Refuerzo!).Count == 2);

        // fyh se escoge en CS BD7 de una lista de las dos (ronda 7): el dibujo toma la de la hoja y dice cuál es.
        Escribir(l, "CS-PB", 7, 56, "6000");
        var p6 = App(l, "DATOS").Refuerzo!;
        var notas6 = DibujoDeRefuerzo.Laminas(p6)[0].Notas;
        Check("con fyh = 6 000 en CS-PB BD7 (la otra de su lista) el dibujo la toma y su nota dice que es la del alambre laminado en frío; no más de 6 000, CUMPLE",
            Cerca(p6.Mamposteria!.FyVarillas, 6000) && l.Calc.Opciones("CS-PB", 7, 56) is { } fyh && fyh.SequenceEqual(new[] { "4200", "6000" })
            && notas6.Any(n => n.Texto.StartsWith("fyh = 6 000 kg/cm² (alambre laminado en frío): no más de 6 000 (6.5.3.1.3).", StringComparison.Ordinal) && n.Estado == "cumple"),
            string.Join(" | ", notas6.Select(n => n.Texto[..Math.Min(60, n.Texto.Length)])));
    }

    // ------------------------------------------------------------------ las hojas CS

    private static void LasHojasCs(string ruta)
    {
        var l = Abrir(ruta);

        foreach (var hoja in new[] { "CS-PB", "CS-1N", "CS-2N" })
        {
            var app = App(l, hoja);
            var p = app.Refuerzo;

            if (p?.Mamposteria is not { } m)
            {
                Check($"{hoja}: lleva el recuadro del refuerzo", false);
                continue;
            }

            // Los muros de la tabla (desde el renglon 10: A el muro, B su largo) y su «DECISIÓN SIN REFUERZO» (P).
            var muros = new List<string>();
            var necesitan = new List<string>();
            var valores = l.Calc.Valores(hoja, new RangoCeldas(10, 1, 450, 16));

            for (var f = 10; f <= 450; f++)
            {
                var id = Convert.ToString(valores.GetValueOrDefault((f, 1)), Inv)?.Trim() ?? string.Empty;

                if (id.Length == 0 || Num(valores.GetValueOrDefault((f, 2))) is not double lm || lm <= 0)
                {
                    continue;
                }

                muros.Add(id);

                if ((Convert.ToString(valores.GetValueOrDefault((f, 16)), Inv) ?? string.Empty).Trim().ToUpperInvariant() == "NO PASA")
                {
                    necesitan.Add(id);
                }
            }

            var nivel = T(l, hoja, 1, 1);
            Console.WriteLine($"        {hoja}: {p.Subtitulo} · lo necesitan {p.MurosQueLoNecesitan?.Count} de {p.MurosDelNivel} muros");
            Check($"{hoja}: va después de sus renglones 7 y 8 (fila 8), con el refuerzo de la hoja (malla {T(l, hoja, 7, 39)}, varilla #{T(l, hoja, 7, 54)} cada {T(l, hoja, 8, 54)} hiladas)",
                p.Fila == 8 && m.HojaDelRefuerzo == hoja && m.Malla == T(l, hoja, 7, 39).ToUpperInvariant() && m.Varilla == T(l, hoja, 7, 54)
                && m.Hiladas == (int)N(l, hoja, 8, 54) && Cerca(m.Hilada, N(l, hoja, 8, 55)) && p.CeldaOpcionEnLaHoja is null && p.OpcionesDeLaCelda.Count == 0,
                $"fila {p.Fila} · {m.HojaDelRefuerzo} · {m.Malla} · #{m.Varilla}");
            Check($"{hoja}: los muros que necesitan refuerzo horizontal son los de «DECISIÓN SIN REFUERZO» = NO PASA ({necesitan.Count} de {muros.Count})",
                p.MurosDelNivel == muros.Count && p.MurosQueLoNecesitan is { } lista && lista.SequenceEqual(necesitan) && muros.Count > 0,
                $"{p.MurosQueLoNecesitan?.Count} de {p.MurosDelNivel}");
            var r = Recuadro(Pagina(app)) ?? string.Empty;
            Check($"{hoja}: sin botones de la opción (se elige en DATOS E69, y lo dice), con la lista de los muros",
                !r.Contains("rm-opcion", StringComparison.Ordinal) && r.Contains("se elige en DATOS E69", StringComparison.Ordinal)
                && (necesitan.Count == 0 || r.Contains(WebUtility(necesitan[0]), StringComparison.Ordinal)),
                nivel);
        }

        var n1 = App(l, "CS-1N").Refuerzo!.Mamposteria!;
        Check("CS-1N es el muro típico del nivel 1: su H, sin dala de desplante, y arriba no hay otro nivel (el libro tiene 2)",
            n1.Nivel == "NIVEL 1" && !n1.PlantaBaja && !n1.HayNivelArriba && Cerca(n1.H, N(l, "DATOS", 57, ColE)), $"{n1.Nivel} · {n1.H}");
    }

    private static string WebUtility(string s) => System.Net.WebUtility.HtmlEncode(s);

    // ------------------------------------------------------------------ cambia al escribir

    private static void LosDatos(string ruta)
    {
        var l = Abrir(ruta);
        Escribir(l, "DATOS", FilaOpcion, ColE, "AMBOS");
        var app0 = App(l, "DATOS");
        var anteriores = new Dictionary<string, string>();
        var v0 = GeneradorApp.Valores(app0, anteriores);
        Check("los valores de la página llevan el recuadro la primera vez (sin «anteriores», siempre)",
            RecuadroDeLosValores(v0) == Recuadro(Pagina(app0)) && RecuadroDeLosValores(GeneradorApp.Valores(app0)) is not null);
        Check("con los mismos datos, los valores no lo mandan otra vez", RecuadroDeLosValores(GeneradorApp.Valores(App(l, "DATOS"), anteriores)) is null);

        // Cada 2 hiladas en CS-PB: el dibujo de DATOS (que usa el refuerzo de CS-PB) cambia, la firma no.
        Escribir(l, "CS-PB", 8, 54, "2");
        var app1 = App(l, "DATOS");
        var m1 = app1.Refuerzo!.Mamposteria!;
        var v1 = RecuadroDeLosValores(GeneradorApp.Valores(app1, anteriores));
        var juntas = Juntas(m1.H, 2 * m1.Hilada, m1.Hilada);
        var alzado = DibujoDeRefuerzo.Laminas(app1.Refuerzo!)[0].Dibujos[0];
        Check($"al escribir 2 hiladas en CS-PB BB8: {juntas} juntas con varillas en el dibujo de DATOS, y la nota de sh dice {2 * m1.Hilada} cm",
            m1.Hiladas == 2 && Cuenta<Polilinea>(alzado, "varilla-junta") == juntas
            && DibujoDeRefuerzo.Laminas(app1.Refuerzo!)[0].Notas[0].Texto.Contains($"sh = {2 * m1.Hilada} cm", StringComparison.Ordinal),
            $"{Cuenta(alzado, "varilla-junta")}");
        Check("la firma de la app no cambia (no se recarga la página) y los valores mandan el recuadro nuevo, el mismo de la página",
            app1.Firma == app0.Firma && v1 is not null && v1 == Recuadro(Pagina(app1)) && v1 != RecuadroDeLosValores(v0));

        // Otro castillo en DATOS: el largo del tablero y los estribos.
        Escribir(l, "DATOS", 38, ColE, "20");
        var m2 = App(l, "DATOS").Refuerzo!.Mamposteria!;
        var a2 = DibujoDeRefuerzo.Laminas(App(l, "DATOS").Refuerzo!)[1].Dibujos[0];
        var ec = EstribosDeCastillo(m2.H, m2.SEstribo, 20);
        Check($"con hc = 20 cm en DATOS E38: el tablero mide {Math.Min(1.5 * m2.H, 400) - 20} cm y cada castillo lleva {ec} estribos (a hc/2 = 10 cm en H0)",
            Cerca(m2.Hc, 20) && Cerca(m2.Longitud, Math.Min(1.5 * m2.H, 400) - 20) && Cuenta<Linea>(a2, "estribo-castillo") == 2 * ec
            && RecuadroDeLosValores(GeneradorApp.Valores(App(l, "DATOS"), anteriores)) is { } h2 && h2.Contains($">{(Math.Min(1.5 * m2.H, 400) - 20).ToString(Inv)} (máx. 1.5H y 4 m entre castillos", StringComparison.Ordinal),
            $"{m2.Longitud} · {Cuenta(a2, "estribo-castillo")}");

        // Otra malla en CS-PB y dos caras: el alambre y el area de la tabla de DATOS, y la planta con las dos.
        Escribir(l, "CS-PB", 7, 39, "6X6-6/6");
        Escribir(l, "CS-PB", 7, 40, "2");
        var p3 = App(l, "DATOS").Refuerzo!;
        var m3 = p3.Mamposteria!;
        var malla = DibujoDeRefuerzo.Laminas(p3)[1];
        Check("con la malla 6X6-6/6 en dos caras (CS-PB AM7 y AN7): alambre de 4.88 mm, 1.23 cm²/m (la fórmula de AM8) y la planta con las dos mallas",
            m3.Malla == "6X6-6/6" && Cerca(m3.DbAlambre, 0.488) && Cerca(m3.AreaMalla, N(l, "CS-PB", 8, 39)) && Cerca(m3.AreaMalla, 1.23) && m3.Caras == 2
            && Cuenta(malla.Dibujos[1], "malla-planta") == 2 * Cuenta(DibujoDeRefuerzo.Laminas(App(Abrir(ruta), "DATOS").Refuerzo!)[0].Dibujos[1], "malla-planta")
            && malla.Notas[0].Texto.Contains("en las dos caras", StringComparison.Ordinal),
            $"{m3.DbAlambre} · {m3.AreaMalla} · {Cuenta(malla.Dibujos[1], "malla-planta")}");

        // El dato de otra hoja (CS-1N) no mueve el de DATOS.
        var antes = App(l, "DATOS").Refuerzo!.Huella;
        Escribir(l, "CS-1N", 8, 54, "5");
        Check("un dato de CS-1N no cambia el dibujo de DATOS (usa el de CS-PB), y sí el de CS-1N",
            App(l, "DATOS").Refuerzo!.Huella == antes && App(l, "CS-1N").Refuerzo!.Mamposteria!.Hiladas == 5);
    }

    // ------------------------------------------------------------------ el #2 es solo para estribos

    /// <summary>
    /// «la var #2 solo debe ser estribos» (ronda 6): el libro trae la #2.5 en las juntas y el dibujo la sigue (su doblez y si cabe
    /// en la junta, que ahora es de 1.2 cm: ronda 7); con un #2 en las juntas o en el castillo, la hoja lo marca y el dibujo lo dice,
    /// NO CUMPLE. El anclaje no se revisa («omite la revisión», ronda 7).
    /// </summary>
    private static void ElNumero2(string ruta)
    {
        var l = Abrir(ruta);
        Escribir(l, "DATOS", FilaOpcion, ColE, "VARILLAS EN JUNTAS");
        var p = App(l, "DATOS").Refuerzo!;
        var m = p.Mamposteria!;
        var notas = DibujoDeRefuerzo.Laminas(p)[0].Notas;
        var a = GeometriaDeRefuerzo.Anclaje(m);
        Check($"el libro trae la #2.5 en las juntas (CS-PB BB7) y el dibujo la sigue: Ø 7.9 mm, con su doblez de 12 db = {a.Gancho:0.0} cm que entra {a.DentroDelCastillo:0.0} cm en el castillo; sin nota del anclaje",
            T(l, "CS-PB", 7, 54) == "2.5" && m.Varilla == "2.5" && Cerca(m.DbVarilla, 0.79) && Cerca(a.Gancho, 12 * 0.79) && Math.Round(a.DentroDelCastillo, 1) == 13.4
            && !notas.Any(n => n.Texto.Contains("es del #2", StringComparison.Ordinal)) && !notas.Any(n => n.Texto.Contains("Ldh", StringComparison.Ordinal)),
            $"{T(l, "CS-PB", 7, 54)} · {m.DbVarilla} · {a.Gancho} · {a.DentroDelCastillo}");
        Check("la lista de la varilla en las juntas va del #2.5 al #8, sin el #2 (CS-PB BB7: DATOS I14:I19), y la de la barra del castillo de DATOS también",
            l.Calc.Opciones("CS-PB", 7, 54) is { } o1 && o1.SequenceEqual(new[] { "2.5", "3", "4", "5", "6", "8" })
            && l.Calc.Opciones("CS-1N", 7, 54) is { } o2 && o2.SequenceEqual(o1) && l.Calc.Opciones("DATOS", 40, ColE) is { } o3 && o3.SequenceEqual(o1),
            string.Join(",", l.Calc.Opciones("CS-PB", 7, 54) ?? Array.Empty<string>()));
        Check("con la junta del libro, hj = 1.2 cm (DATOS E22), la #2.5 cabe (0.75 hj = 9 mm, 4.2.2.2.1): CS-PB BH7 dice CUMPLE y la nota del diámetro, cumple",
            T(l, "CS-PB", 7, 60) == "CUMPLE" && T(l, "DATOS", 22, ColE) == "1.2" && Cerca(m.Junta, 1.2)
            && notas.Any(n => n.Texto.Contains("4.2.2.2.1", StringComparison.Ordinal) && n.Estado == "cumple"), T(l, "CS-PB", 7, 60));

        Escribir(l, "DATOS", 22, ColE, "1");
        var notas1 = DibujoDeRefuerzo.Laminas(App(l, "DATOS").Refuerzo!)[0].Notas;
        var noCabe1 = T(l, "CS-PB", 7, 60);
        Escribir(l, "DATOS", 22, ColE, "1.2");
        Escribir(l, "CS-PB", 7, 54, "3");
        Check("con hj = 1 cm no cabe: BH7 «NO CUMPLE: Ø 7.9 mm > 0.75 hj = 7.5 mm (4.2.2.2.1)» y la nota del dibujo, NO CUMPLE; con 1.2 cm, la #3 (9.5 mm) tampoco",
            noCabe1 == "NO CUMPLE: Ø 7.9 mm > 0.75 hj = 7.5 mm (4.2.2.2.1)" && notas1.Any(n => n.Texto.Contains("4.2.2.2.1", StringComparison.Ordinal) && n.Estado == "no-cumple")
            && T(l, "CS-PB", 7, 60) == "NO CUMPLE: Ø 9.5 mm > 0.75 hj = 9.0 mm (4.2.2.2.1)", $"{noCabe1} · {T(l, "CS-PB", 7, 60)}");

        Escribir(l, "CS-PB", 7, 54, "2");
        var p2 = App(l, "DATOS").Refuerzo!;
        var m2 = p2.Mamposteria!;
        var lamina = DibujoDeRefuerzo.Laminas(p2)[0];
        var a2 = GeometriaDeRefuerzo.Anclaje(m2);
        Check("con un #2 en las juntas (CS-PB BB7 = 2): la hoja dice «NO CUMPLE: el #2 es solo para estribos» (BH7) y el dibujo lo dice primero, NO CUMPLE",
            T(l, "CS-PB", 7, 60) == "NO CUMPLE: el #2 es solo para estribos" && m2.Varilla == "2"
            && lamina.Notas[0].Estado == "no-cumple" && lamina.Notas[0].Texto.StartsWith("La varilla de las juntas es del #2, y el #2 es solo para estribos", StringComparison.Ordinal)
            && Recuadro(Pagina(App(l, "DATOS"))) is { } r && r.Contains(WebUtility("es del #2, y el #2 es solo para estribos"), StringComparison.Ordinal),
            $"{T(l, "CS-PB", 7, 60)} · {lamina.Notas[0].Texto}");
        Check($"y el dibujo sigue a la #2: Ø 6.4 mm y su doblez de 12 db = {a2.Gancho:0.0} cm, sin nota del anclaje",
            Cerca(m2.DbVarilla, 0.64) && Cerca(a2.Gancho, 12 * 0.64) && !lamina.Notas.Any(n => n.Texto.Contains("Ldh", StringComparison.Ordinal)), $"{a2.Gancho} · {a2.DentroDelCastillo}");

        Escribir(l, "CS-PB", 7, 54, "2.5");
        Escribir(l, "DATOS", FilaOpcion, ColE, "AMBOS");
        Escribir(l, "DATOS", 40, ColE, "2");
        var p3 = App(l, "DATOS").Refuerzo!;
        var laminas3 = DibujoDeRefuerzo.Laminas(p3);
        const string Castillo = "La barra longitudinal del castillo es del #2, y el #2 es solo para estribos";
        Check("con un #2 en la barra del castillo (DATOS E40 = 2): DATOS H40 «NO CUMPLE: el #2 es solo para estribos» y las dos láminas lo dicen, NO CUMPLE",
            T(l, "DATOS", 40, 8) == "NO CUMPLE: el #2 es solo para estribos" && p3.Mamposteria!.BarraCastillo == "#2" && laminas3.Count == 2
            && laminas3.All(x => x.Notas.Any(n => n.Texto.StartsWith(Castillo, StringComparison.Ordinal) && n.Estado == "no-cumple"))
            && !laminas3[0].Notas.Any(n => n.Texto.StartsWith("La varilla de las juntas es del #2", StringComparison.Ordinal)),
            T(l, "DATOS", 40, 8));
        Escribir(l, "DATOS", 40, ColE, "3");
        Check("con la #3 de la plantilla, H40 queda vacía y no hay notas del #2", T(l, "DATOS", 40, 8).Length == 0
            && !DibujoDeRefuerzo.Laminas(App(l, "DATOS").Refuerzo!).Any(x => x.Notas.Any(n => n.Texto.Contains("es del #2", StringComparison.Ordinal))));
    }

    // ------------------------------------------------------------------ lo raro

    private static void LoQueNoSeEntiende(string ruta)
    {
        var casos = new (string Que, string Hoja, int F, int C, string V, string Nota, Func<MuroDeMamposteriaTipico, bool> Ok)[]
        {
            ("t con letras (DATOS E36 = «abc»)", "DATOS", 36, ColE, "abc", "Espesor de muro t", m => Cerca(m.Espesor, 15)),
            ("hc vacío (DATOS E38)", "DATOS", 38, ColE, "", "Castillo: hc", m => Cerca(m.Hc, 15)),
            ("sin la H de planta baja (DATOS E56 vacía)", "DATOS", 56, ColE, "", "No encontré la altura", m => Cerca(m.H, 280)),
            ("la malla vacía (CS-PB AM7)", "CS-PB", 7, 39, "", "está vacía", m => m.Malla == "6X6-8/8"),
            ("una malla que no es de catálogo (CS-PB AM7 = «MALLA RARA»)", "CS-PB", 7, 39, "MALLA RARA", "No entiendo el nombre de la malla", m => Cerca(m.SeparacionMalla, 15.24)),
            ("0 hiladas (CS-PB BB8)", "CS-PB", 8, 54, "0", "Separación en hiladas", m => m.Hiladas == 3),
            ("una varilla que no existe (CS-PB BB7 = «x»)", "CS-PB", 7, 54, "x", "no es un número de varilla", m => Cerca(m.DbVarilla, 0.79)),
            ("una hilada más chica que la junta (CS-PB BC8 = 0.5)", "CS-PB", 8, 55, "0.5", "no es mayor que la junta", m => m.Hilada > m.Junta),
            ("E69 con otra cosa (DATOS E69 = «OTRA»)", "DATOS", FilaOpcion, ColE, "OTRA", "se dibuja la malla electrosoldada", m => true),
        };
        var malos = new List<string>();

        // Un libro para todos los casos: cada uno deja su celda como estaba.
        var l = Abrir(ruta);

        foreach (var (que, hoja, f, c, v, nota, ok) in casos)
        {
            var original = Original(l, hoja, f, c);
            Escribir(l, "DATOS", FilaOpcion, ColE, "AMBOS");
            Escribir(l, hoja, f, c, v);

            try
            {
                var app = App(l, "DATOS");
                var p = app.Refuerzo;
                var html = Pagina(app);

                if (p?.Mamposteria is not { } m || !p.Notas.Any(n => n.Contains(nota, StringComparison.Ordinal)) || !ok(m) || Recuadro(html) is not { } r
                    || !r.Contains(System.Net.WebUtility.HtmlEncode(nota), StringComparison.Ordinal) || r.Contains("rm-aviso", StringComparison.Ordinal))
                {
                    malos.Add($"{que}: {string.Join(" | ", p?.Notas ?? Array.Empty<string>())}");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                malos.Add($"{que}: {ex.GetType().Name} {ex.Message}");
            }
            finally
            {
                Escribir(l, hoja, f, c, original);
            }
        }

        Check($"un dato que no se entiende no tumba la vista: se dibuja con el valor por omisión y se dice en una nota ({casos.Length} casos)", malos.Count == 0, string.Join(" || ", malos));

        // Y con todo como estaba, el dibujo es otra vez el del libro, sin notas.
        Escribir(l, "DATOS", FilaOpcion, ColE, Original(l, "DATOS", FilaOpcion, ColE));
        var limpio = App(l, "DATOS").Refuerzo;
        Check("después de los casos (cada celda como estaba), el dibujo vuelve a ser el del libro, sin notas", limpio is { Notas.Count: 0 } && limpio.Huella == App(Abrir(ruta), "DATOS").Refuerzo?.Huella,
            string.Join(" | ", limpio?.Notas ?? Array.Empty<string>()));

        // En las hojas que no son DATOS ni CS no va el dibujo.
        var otras = l.Formato.Hojas.Where(h => !h.Oculta && h.Nombre != "DATOS" && !h.Nombre.StartsWith("CS-", StringComparison.Ordinal)).Select(h => h.Nombre).ToList();
        var conRecuadro = otras.Where(h => App(l, h).Refuerzo is not null).ToList();
        Check($"en las demás hojas de Rev. Muros no va el recuadro ({otras.Count} hojas)", otras.Count > 0 && conRecuadro.Count == 0, string.Join(", ", conRecuadro));
    }

    // ------------------------------------------------------------------ MUROS DE CONCRETO ARMADO

    private static void Concreto(string ruta)
    {
        var l = Abrir(ruta);
        var app = App(l, "MURO");
        var p = app.Refuerzo;
        Check("MUROS DE CONCRETO ARMADO, MURO: lleva el recuadro con el muro de concreto armado", p?.Concreto is not null && p.Mamposteria is null);

        if (p?.Concreto is not { } m)
        {
            return;
        }

        var (_, ancla) = l.Formato.Nombres["mc_rAst"];
        Console.WriteLine($"        MURO: ancla {LibroConFormato.NombreColumna(p.Columna)}{p.Fila} · {p.Subtitulo}");
        Check("va al final de «4. ELEMENTOS DE BORDE» (el renglón de mc_rAst), sin botones de opción", p.Fila == ancla.Fila1 && p.CeldaOpcionEnLaHoja is null
            && app.Firma.EndsWith("|ref:" + ancla.Fila1.ToString(Inv), StringComparison.Ordinal), $"fila {p.Fila}");
        Check("los datos son los de la hoja (mc_Lw, mc_t, mc_H, mc_Lb, mc_nx, mc_ny, mc_se, mc_sh, mc_sv, mc_capas, mc_ke)",
            Cerca(m.Lw, NombreNum(l, "mc_Lw")) && Cerca(m.Espesor, NombreNum(l, "mc_t")) && Cerca(m.H, NombreNum(l, "mc_H") * 100) && Cerca(m.Lb, NombreNum(l, "mc_Lb"))
            && m.Nx == (int)NombreNum(l, "mc_nx") && m.Ny == (int)NombreNum(l, "mc_ny") && Cerca(m.Se, NombreNum(l, "mc_se")) && Cerca(m.Sh, NombreNum(l, "mc_sh"))
            && Cerca(m.Sv, NombreNum(l, "mc_sv")) && m.Capas == (int)NombreNum(l, "mc_capas") && m.Encadenados == (int)NombreNum(l, "mc_ke") && m.Bordes,
            $"{m.Lw}×{m.Espesor} H {m.H} Lb {m.Lb} {m.Nx}×{m.Ny} se {m.Se} sh {m.Sh} sv {m.Sv} capas {m.Capas} ke {m.Encadenados}");

        // Las varillas de _ARMADO (las que tienen diametro), leidas aqui.
        var (hx, rx) = l.Formato.Nombres["mc_bx"];
        var (hd, rd) = l.Formato.Nombres["mc_bd"];
        var vx = l.Calc.Valores(hx, rx);
        var vd = l.Calc.Valores(hd, rd);
        var barras = Enumerable.Range(0, rd.Filas).Where(k => Num(vd.GetValueOrDefault((rd.Fila1 + k, rd.Columna1))) is double d && d > 0).ToList();
        var xs = barras.Select(k => Math.Round(Num(vx.GetValueOrDefault((rx.Fila1 + k, rx.Columna1))) ?? 0, 1)).Distinct().Count();
        var deBorde = 2 * ((2 * m.Nx) + (2 * Math.Max(0, m.Ny - 2)));
        var laminas = DibujoDeRefuerzo.Laminas(p);
        Check("una lámina con la planta, el detalle del borde y el alzado", laminas.Count == 1 && laminas[0].Clave == "concreto" && laminas[0].Dibujos.Count == 3);
        var (planta, alzado) = (laminas[0].Dibujos[0], laminas[0].Dibujos[2]);
        Check($"la planta: las {barras.Count} varillas de _ARMADO ({deBorde} de los bordes, 2(2nx + 2(ny − 2))), los {2 * m.Encadenados} estribos encadenados (mc_ke en cada borde) y las {m.Capas} horizontales",
            m.Varillas.Count == barras.Count && Cuenta<Circulo>(planta, "barra-borde") == deBorde && Cuenta<Circulo>(planta, "barra-malla") == barras.Count - deBorde
            && Cuenta<Polilinea>(planta, "estribo-borde") == 2 * m.Encadenados && Cuenta<Polilinea>(planta, "horizontal") == m.Capas && Cuenta(planta, "grapa-borde") == 0,
            $"{Cuenta(planta, "barra-borde")} + {Cuenta(planta, "barra-malla")} · estribos {Cuenta(planta, "estribo-borde")} · horizontales {Cuenta(planta, "horizontal")}");
        var (eb, hz) = (CadaDesde5(m.Se, m.H), CadaDesde5(m.Sh, m.H));
        Check($"el alzado: {eb} estribos @ {m.Se} en cada borde y {hz} horizontales @ {m.Sh} en H = {m.H} cm (el primero a 5 cm), y {xs} verticales (una por posición, las del borde aparte)",
            Cuenta<Linea>(alzado, "estribo-borde") == 2 * eb && Cuenta<Linea>(alzado, "horizontal") == hz
            && Cuenta<Linea>(alzado, "vertical") + Cuenta<Linea>(alzado, "vertical-borde") == xs && Cuenta<Linea>(alzado, "vertical-borde") == 2 * m.Nx,
            $"{Cuenta(alzado, "estribo-borde")} · {Cuenta(alzado, "horizontal")} · {Cuenta(alzado, "vertical")} + {Cuenta(alzado, "vertical-borde")}");
        Check("el alzado lleva la cimentación cortada (que la hoja no revisa) y las zonas de borde sombreadas",
            Cuenta(alzado, "cimentacion") == 1 && Cuenta(alzado, "zona-borde") == 2 && alzado.Escena.Primitivas.Any(x => x is Texto t && t.Cadena.Contains("no la revisa", StringComparison.Ordinal)));
        var r = Recuadro(Pagina(app)) ?? string.Empty;
        SvgBien("MURO", r, 3);
        Check("MURO: el recuadro y sus dibujos dicen «muro», nunca el nombre peruano del muro de concreto (regla del usuario)", !Regex.IsMatch(r, @"\bplacas?\b", RegexOptions.IgnoreCase));

        // Cambia al escribir: otra separacion de estribos.
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        EscribirNombre(l, "mc_se", "10");
        var app2 = App(l, "MURO");
        var al2 = DibujoDeRefuerzo.Laminas(app2.Refuerzo!)[0].Dibujos[2];
        Check($"con mc_se = 10: {CadaDesde5(10, m.H)} estribos en cada borde; la firma no cambia y los valores mandan el recuadro nuevo",
            Cuenta<Linea>(al2, "estribo-borde") == 2 * CadaDesde5(10, m.H) && app2.Firma == app.Firma
            && RecuadroDeLosValores(GeneradorApp.Valores(app2, anteriores)) == Recuadro(Pagina(app2)),
            $"{Cuenta(al2, "estribo-borde")}");
    }

    /// <summary>El muro de concreto con otros datos: una capa, sin bordes, bordes que no caben, grapas, y datos que no se entienden.</summary>
    private static void ConcretoConOtrosDatos(string ruta)
    {
        var casos = new (string Que, (string Nombre, string Valor)[] Datos, Func<MuroDeConcretoArmado, DibujoDelRefuerzo, DibujoDelRefuerzo, IReadOnlyList<string>, bool> Ok)[]
        {
            ("una capa (mc_capas = 1)", new[] { ("mc_capas", "1") },
                (m, pl, al, n) => m.Capas == 1 && Cuenta<Polilinea>(pl, "horizontal") == 1 && m.Varillas.All(v => v.DeBorde || Cerca(v.Y, m.Espesor / 2, 0.01))),
            ("sin elementos de borde (mc_be = NO)", new[] { ("mc_be", "NO") },
                (m, pl, al, n) => !m.Bordes && Cuenta(pl, "barra-borde") == 0 && Cuenta(pl, "estribo-borde") == 0 && Cuenta(al, "zona-borde") == 0 && Cuenta(al, "estribo-borde") == 0),
            ("bordes que no caben (mc_Lb = 300 en un muro de 400)", new[] { ("mc_Lb", "300") },
                (m, pl, al, n) => !m.Bordes && n.Any(x => x.Contains("no caben", StringComparison.Ordinal))),
            ("un estribo y una grapa en el espesor (mc_ke = 1, mc_gc = 1)", new[] { ("mc_ke", "1"), ("mc_gc", "1") },
                (m, pl, al, n) => Cuenta<Polilinea>(pl, "estribo-borde") == 2 && Cuenta<Polilinea>(pl, "grapa-borde") == 2),
            ("grapas en el alma (mc_grapas = SI)", new[] { ("mc_grapas", "SI") },
                (m, pl, al, n) => m.GrapasAlma && Cuenta(pl, "grapa-alma") > 0),
            ("Lw con letras (mc_Lw = «abc»)", new[] { ("mc_Lw", "abc") },
                (m, pl, al, n) => Cerca(m.Lw, 400) && n.Any(x => x.Contains("Lw", StringComparison.Ordinal))),
            ("sin estribos (mc_se = 0)", new[] { ("mc_se", "0") },
                (m, pl, al, n) => Cuenta(al, "estribo-borde") == 0 && Cuenta(pl, "estribo-borde") == 0),
        };
        var malos = new List<string>();

        // Un libro para todos los casos: cada uno deja sus celdas como estaban.
        var l = Abrir(ruta);

        foreach (var (que, datos, ok) in casos)
        {
            var originales = datos.Select(d => (d.Nombre, Valor: OriginalDelNombre(l, d.Nombre))).ToList();

            try
            {
                foreach (var (nombre, valor) in datos)
                {
                    EscribirNombre(l, nombre, valor);
                }

                var app = App(l, "MURO");
                var p = app.Refuerzo;

                if (p?.Concreto is not { } m)
                {
                    malos.Add(que + ": sin recuadro");
                    continue;
                }

                var d = DibujoDeRefuerzo.Laminas(p)[0].Dibujos;
                var r = Recuadro(Pagina(app));

                if (!ok(m, d[0], d[2], p.Notas) || r is null || r.Contains("rm-aviso", StringComparison.Ordinal))
                {
                    malos.Add($"{que}: {string.Join(" | ", p.Notas)} · estribos {Cuenta(d[0], "estribo-borde")} grapas {Cuenta(d[0], "grapa-borde")} horizontales {Cuenta(d[0], "horizontal")}");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                malos.Add($"{que}: {ex.GetType().Name} {ex.Message}");
            }
            finally
            {
                foreach (var (nombre, valor) in originales)
                {
                    EscribirNombre(l, nombre, valor);
                }
            }
        }

        Check($"el muro de concreto con otros datos ({string.Join("; ", casos.Select(c => c.Que))})", malos.Count == 0, string.Join(" || ", malos));
        var limpio = App(l, "MURO").Refuerzo;
        Check("después de los casos (cada dato como estaba), el muro de concreto vuelve a ser el del libro, sin notas",
            limpio is { Notas.Count: 0 } && limpio.Huella == App(Abrir(ruta), "MURO").Refuerzo?.Huella, string.Join(" | ", limpio?.Notas ?? Array.Empty<string>()));
    }

    // ------------------------------------------------------------------ los temas

    private static void LosTemas(string rutaM, string rutaC)
    {
        foreach (var (ruta, hoja) in new[] { (rutaM, "DATOS"), (rutaC, "MURO") })
        {
            var l = Abrir(ruta);
            var app = App(l, hoja);
            var claro = Pagina(app);
            var oscuro = Pagina(app, oscuro: true);
            var (rc, ro) = (Recuadro(claro), Recuadro(oscuro));
            Check($"{hoja}: el recuadro es el mismo en claro y en oscuro (los dibujos son papel blanco, con los colores de STRUCTURAL DESIGN para imprimir)",
                rc is not null && rc == ro && rc.Contains("fill=\"#FFFFFF\"", StringComparison.Ordinal) && rc.Contains("#3D5BA9", StringComparison.Ordinal)
                && rc.Contains("#A3181F", StringComparison.Ordinal));
            Check($"{hoja}: el marco sigue al tema (el panel de STRUCTURAL DESIGN: #fbfbfb en claro, #1c2128 en oscuro) y la leyenda va sobre blanco en los dos",
                claro.Contains(".rm-lamina{background:#fbfbfb", StringComparison.Ordinal) && oscuro.Contains(".rm-lamina{background:#1c2128", StringComparison.Ordinal)
                && claro.Contains(".rm-leyenda{display:flex;flex-wrap:wrap;gap:4px 16px;background:#ffffff", StringComparison.Ordinal)
                && oscuro.Contains(".rm-leyenda{display:flex;flex-wrap:wrap;gap:4px 16px;background:#ffffff", StringComparison.Ordinal));
        }
    }

    // ------------------------------------------------------------------ los demas libros

    private static void LasDemasHojas(string carpetaHojas)
    {
        var malas = new List<string>();
        var revisadas = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(r => Path.GetFileName(r) is not (LibroMamposteria or LibroConcreto)).OrderBy(r => r, StringComparer.Ordinal))
        {
            var l = Abrir(ruta);

            foreach (var h in l.Formato.Hojas.Where(h => !h.Oculta).Take(3))
            {
                // La hoja TRABE lleva el mismo recuadro con el armado de su trabe: lo prueba la seccion [19].
                if (Path.GetFileName(ruta) == PruebaTrabe.LibroTrabes && h.Nombre == "TRABE")
                {
                    continue;
                }

                var app = App(l, h.Nombre);
                var html = Pagina(app);
                revisadas++;

                if (app.Refuerzo is not null || app.Firma.Contains("|ref:", StringComparison.Ordinal) || html.Contains("id=\"rmu\"", StringComparison.Ordinal)
                    || html.Contains("__refuerzo", StringComparison.Ordinal) || html.Contains(".rm-lamina", StringComparison.Ordinal)
                    || GeneradorApp.Valores(app).Contains("\"refuerzo\"", StringComparison.Ordinal))
                {
                    malas.Add($"{Path.GetFileName(ruta)} / {h.Nombre}");
                }
            }
        }

        // Y las demas hojas del libro de concreto.
        var lc = Abrir(Path.Combine(carpetaHojas, LibroConcreto));

        foreach (var h in lc.Formato.Hojas.Where(h => !h.Oculta && h.Nombre != "MURO"))
        {
            revisadas++;

            if (App(lc, h.Nombre).Refuerzo is not null)
            {
                malas.Add($"{LibroConcreto} / {h.Nombre}");
            }
        }

        Check($"las hojas de los demás libros quedan como antes: sin recuadro, sin «|ref:» en la firma, nada suyo en la página ni en los valores ({revisadas} hojas)",
            malas.Count == 0 && revisadas > 30, string.Join(" | ", malas.Take(5)));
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

    private static void ElScript(string ruta, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script del recuadro no se prueba aquí)");
            return;
        }

        var l = Abrir(ruta);
        var pagina = Path.Combine(Path.GetTempPath(), "prueba-memorias-refuerzo-datos.html");
        File.WriteAllText(pagina, Pagina(App(l, "DATOS")), new UTF8Encoding(false));
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(pagina);
        using var proceso = Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(60_000))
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
            Check("node: el script del recuadro corre", false, (salida.Result + " " + errores.Result).Trim());
            return;
        }

        var otra = r.GetProperty("otra");
        Check("node: los scripts de la página y el del recuadro cargan sin errores, con los tres botones de la opción",
            r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("scriptsDelRecuadro").GetInt32() == 1 && r.GetProperty("botones").GetArrayLength() == 3, r.ToString());
        Check("node: cadlink({refuerzo: {h}}) cambia el recuadro y lo demás sigue a la función de la página (la celda cambia)",
            r.GetProperty("recuadroNuevo").GetBoolean() && r.GetProperty("celda").GetProperty("hay").GetBoolean()
            && r.GetProperty("celda").GetProperty("despues").GetString() == "texto nuevo", r.GetProperty("celda").ToString());
        Check("node: el botón de la opción que ya está no manda nada; el de otra manda {f: 69, c: 5, v} una vez y el recuadro espera",
            r.GetProperty("laQueYaEsta").GetInt32() == 0 && otra.GetArrayLength() == 1 && otra[0].GetProperty("f").GetInt32() == 69 && otra[0].GetProperty("c").GetInt32() == 5
            && otra[0].GetProperty("v").GetString() == "VARILLAS EN JUNTAS" && r.GetProperty("calculando").GetBoolean() && r.GetProperty("mientrasCalcula").GetInt32() == 1,
            otra.ToString());
        Check("node: al contestar CadLink el recuadro se libera y se puede pulsar otra; si no contesta, se libera a los 4 s",
            r.GetProperty("liberadoAlContestar").GetBoolean() && r.GetProperty("segunda").GetArrayLength() == 1 && r.GetProperty("segunda")[0].GetProperty("v").GetString() == "AMBOS"
            && r.GetProperty("aLos39").GetBoolean() && !r.GetProperty("aLos41").GetBoolean(), r.ToString());
        Check("node: pulsar un dibujo lo ve a todo lo ancho y pulsarlo otra vez lo regresa", r.GetProperty("grande").GetBoolean() && r.GetProperty("regresa").GetBoolean());
        Check("node: sin el script del recuadro, la página ignora «refuerzo» (el recuadro no se borra)",
            r.GetProperty("sinScript").GetProperty("recuadro").GetString() == "(recuadro de la pagina)" && r.GetProperty("sinScript").GetProperty("errores").GetArrayLength() == 0,
            r.GetProperty("sinScript").ToString());
    }

    // ------------------------------------------------------------------ con lo interactivo de la hoja

    /// <summary>
    /// El recuadro junto con lo interactivo de la hoja (InteractivaHtml: la barra de estado, el indice, las barras
    /// D/C y «¿De donde sale?»), con node y el DOM con arbol de dom.js, en DATOS, CS-1N y MURO: lo interactivo es el
    /// mismo con el recuadro que sin el (la misma pagina con el recuadro quitado), «¿De donde sale?» abre en el
    /// apartado del recuadro y no lo cierran sus botones ni sus dibujos, y al llegar el calculo de un dato que mueve
    /// el dibujo cada script pone lo suyo.
    /// </summary>
    private static void ConLoInteractivo(string rutaM, string rutaC, string arnes)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            return;
        }

        var casos = new (string Ruta, string Hoja, Action<Libro> Dato, string QueDato)[]
        {
            (rutaM, "DATOS", l => Escribir(l, "DATOS", 38, ColE, "20"), "hc = 20 cm en DATOS E38"),
            (rutaM, "CS-1N", l => Escribir(l, "CS-1N", 7, 40, "2"), "malla en las dos caras, CS-1N AN7 = 2"),
            (rutaC, "MURO", l => EscribirNombre(l, "mc_se", "10"), "mc_se = 10 cm"),
        };

        foreach (var (ruta, hoja, dato, queDato) in casos)
        {
            var l = Abrir(ruta);
            var app = App(l, hoja);
            var p = app.Refuerzo;

            if (p is null)
            {
                Check($"node, {hoja}: lleva el recuadro para probarlo con lo interactivo", false);
                continue;
            }

            var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "refuerzo-interactiva", hoja);
            Directory.CreateDirectory(dir);
            var conRecuadro = Path.Combine(dir, "con-recuadro.html");
            File.WriteAllText(conRecuadro, Pagina(app), new UTF8Encoding(false));

            // La misma pagina sin el recuadro (la explicacion de la hoja no lo lee: es la misma).
            var k = app.Bloques.ToList().FindIndex(b => b.Partes.Contains(p));
            var bloque = app.Bloques[k];
            var i = bloque.Partes.IndexOf(p);
            bloque.Partes.RemoveAt(i);
            var sinRecuadro = Path.Combine(dir, "sin-recuadro.html");
            File.WriteAllText(sinRecuadro, Pagina(app), new UTF8Encoding(false));
            bloque.Partes.Insert(i, p);

            // Lo que mandaria CadLink al escribir el dato (el recuadro nuevo va con los valores).
            var anteriores = new Dictionary<string, string>();
            GeneradorApp.Valores(app, anteriores);
            dato(l);
            var valores = Path.Combine(dir, "valores.json");
            File.WriteAllText(valores, GeneradorApp.Valores(App(l, hoja), anteriores), new UTF8Encoding(false));
            var vacio = Path.Combine(dir, "vacio.json");
            File.WriteAllText(vacio, "{}", new UTF8Encoding(false));

            if (CorrerConLoInteractivo(node, arnes, conRecuadro, valores) is not { } r || CorrerConLoInteractivo(node, arnes, sinRecuadro, vacio) is not { } s)
            {
                continue;
            }

            string S(JsonElement e, string clave) => e.TryGetProperty(clave, out var x) ? x.ToString() : "-";
            bool B(JsonElement e, string clave) => e.TryGetProperty(clave, out var x) && x.ValueKind == JsonValueKind.True;

            Check($"node, {hoja}: con el recuadro, la página carga sus tres scripts sin errores, con lo interactivo y con window.cadlink envuelto por el del recuadro",
                r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("errInteractiva").GetArrayLength() == 0 && r.GetProperty("scripts").GetInt32() == 3
                && B(r, "hayInteractiva") && B(r, "envuelta") && s.GetProperty("scripts").GetInt32() == 2 && s.GetProperty("errInteractiva").GetArrayLength() == 0,
                r.GetProperty("errores").ToString() + r.GetProperty("errInteractiva").ToString());

            var (ra, sa) = (r.GetProperty("alCargar"), s.GetProperty("alCargar"));
            Check($"node, {hoja}: la barra de estado, el índice (los apartados con sus cuentas) y las barras D/C son los mismos con el recuadro y sin él",
                new[] { "estadoVisible", "veredicto", "estadoTexto", "indice", "barras", "explicables" }.All(c => S(ra, c) == S(sa, c))
                && ra.GetProperty("indice").GetArrayLength() == app.Bloques.Count && ra.GetProperty("explicables").GetInt32() > 0,
                $"{S(ra, "veredicto")} · {S(ra, "estadoTexto")} · {ra.GetProperty("indice").GetArrayLength()} apartados · {S(ra, "barras")} barras · {S(ra, "explicables")} explicables");

            var (rec, panel, dib, op) = (r.GetProperty("recuadro"), r.GetProperty("panel"), r.GetProperty("dibujo"), r.GetProperty("opcion"));
            var enDatos = p.CeldaOpcionEnLaHoja is not null;
            var opcionBien = enDatos
                ? op.GetProperty("enviados").GetArrayLength() == 1 && op.GetProperty("enviados")[0].ToString() == "{\"f\":69,\"c\":5,\"v\":\"VARILLAS EN JUNTAS\"}"
                  && B(op, "calculando") && B(op, "panelSigue")
                : op.GetProperty("enviados").GetArrayLength() == 0 && !B(op, "calculando");
            Check($"node, {hoja}: el recuadro va en su apartado (a{k}), no al lado de un croquis; «¿De dónde sale?» abre con un resultado de ese apartado y no lo cierran "
                  + (enDatos ? "los botones de la opción (mandan {f: 69, c: 5, v} una vez) ni los dibujos" : "sus dibujos"),
                S(rec, "apartado") == $"a{k}" && !B(rec, "enLadoALado") && rec.GetProperty("dibujos").GetInt32() > 0 && B(r, "resultadoEnElApartado")
                && B(panel, "visible") && S(panel, "abierto") == S(r, "resultado") && panel.GetProperty("formulas").GetInt32() > 0
                && B(dib, "grande") && B(dib, "regresa") && B(dib, "panelSigue") && opcionBien,
                $"{S(r, "resultado")} «{S(panel, "titulo")}» · {S(rec, "apartado")} · {op}");

            var calc = r.GetProperty("alCalcular");
            Check($"node, {hoja}: al llegar el cálculo ({queDato}) el recuadro cambia a lo que mandó CadLink, en el mismo apartado, y se libera; el panel sigue abierto, la barra de estado sigue y Escape lo cierra",
                B(calc, "mandoRecuadro") && B(calc, "cambio") && B(calc, "comoLoMando") && B(calc, "mismaTarjeta") && !B(calc, "calculando") && B(calc, "panelSigue")
                && S(calc, "estadoTexto") != "-" && B(r, "cerrado"),
                calc.ToString());
        }
    }

    private static JsonElement? CorrerConLoInteractivo(string node, string arnes, string pagina, string valores)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add("--interactiva");
        inicio.ArgumentList.Add(pagina);
        inicio.ArgumentList.Add(valores);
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
            Check($"node: la página con el recuadro y lo interactivo corre ({Path.GetFileName(pagina)})", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    // ------------------------------------------------------------------ las paginas de ejemplo

    /// <summary>
    /// «dotnet run -- refuerzo-demo [CARPETA]»: DATOS con cada opcion de E69, CS-1N y MURO, en claro y en oscuro (para
    /// verlas en el navegador y sacar las capturas).
    /// </summary>
    public static int Demo(string carpetaHojas, string salida)
    {
        Directory.CreateDirectory(salida);
        var rutaM = Path.Combine(carpetaHojas, LibroMamposteria);

        foreach (var (clave, opcion) in new[] { ("malla", "MALLA ELECTROSOLDADA"), ("varillas", "VARILLAS EN JUNTAS"), ("ambos", "AMBOS") })
        {
            var l = Abrir(rutaM);
            Escribir(l, "DATOS", FilaOpcion, ColE, opcion);
            var app = App(l, "DATOS");

            foreach (var oscuro in new[] { false, true })
            {
                var archivo = Path.Combine(salida, $"datos-{clave}-{(oscuro ? "oscuro" : "claro")}.html");
                File.WriteAllText(archivo, Pagina(app, oscuro), new UTF8Encoding(false));
                Console.WriteLine(archivo);
            }
        }

        var lcs = Abrir(rutaM);
        Escribir(lcs, "DATOS", FilaOpcion, ColE, "VARILLAS EN JUNTAS");

        foreach (var oscuro in new[] { false, true })
        {
            var archivo = Path.Combine(salida, $"cs-1n-{(oscuro ? "oscuro" : "claro")}.html");
            File.WriteAllText(archivo, Pagina(App(lcs, "CS-1N"), oscuro), new UTF8Encoding(false));
            Console.WriteLine(archivo);
        }

        var lc = Abrir(Path.Combine(carpetaHojas, LibroConcreto));

        foreach (var oscuro in new[] { false, true })
        {
            var archivo = Path.Combine(salida, $"muro-concreto-{(oscuro ? "oscuro" : "claro")}.html");
            File.WriteAllText(archivo, Pagina(App(lc, "MURO"), oscuro), new UTF8Encoding(false));
            Console.WriteLine(archivo);
        }

        return 0;
    }
}
