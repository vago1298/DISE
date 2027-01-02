using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// Las comprobaciones de la seccion [19] (ver TrabeEnLaHoja.cs).
internal static partial class PruebaTrabe
{
    // Las celdas de la hoja TRABE que mueven el dibujo (la prueba las lee por su direccion; CadLink, por sus rotulos).
    private const int F = 6, G = 7, X = 24, B = 2;

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        var ruta = Path.Combine(carpetaHojas, LibroTrabes);
        var antes = File.ReadAllBytes(ruta);

        LeeLaHoja(ruta);
        LaGeometria(ruta);
        CambiaAlEscribir(ruta);
        LosTemas(ruta, salida);
        DatosRaros(ruta);
        LasDemasHojas(carpetaHojas);
        LaMemoria(carpetaHojas, salida);

        Check("el libro de trabes no se tocó (byte por byte)", File.ReadAllBytes(ruta).AsSpan().SequenceEqual(antes));
    }

    private static TrabeDeConcreto? TrabeDe(AppDeHoja app) => app.Refuerzo?.Trabe;

    private static LaminaDeRefuerzo Lamina(TrabeDeConcreto t) => DibujoDeRefuerzo.LaminaDeTrabe(t);

    private static IEnumerable<string> Textos(DibujoDelRefuerzo d) => d.Escena.Primitivas.OfType<Texto>().Select(x => x.Cadena);

    private static int Cuenta<T>(DibujoDelRefuerzo d, string capa) where T : Primitiva => d.Escena.Primitivas.OfType<T>().Count(p => p.Capa == capa);

    /// <summary>Lo que dice la hoja (por direccion) contra lo que leyo CadLink (por rotulos).</summary>
    private static void LeeLaHoja(string ruta)
    {
        var l = Abrir(ruta);
        var app = App(l);
        var t = TrabeDe(app);
        Check("la hoja TRABE lleva el recuadro «Armado de la trabe» con su trabe", t is not null && app.Refuerzo!.Titulo == "Armado de la trabe",
            app.Refuerzo?.Titulo ?? "sin recuadro");

        if (t is null)
        {
            return;
        }

        Check("la geometría es la de la hoja: b = F25, h = F26, r = F27, L = F28 × 100, c1 = F29, c2 = F30, Ln = F34, apoyos F31 y F32",
            t.B == N(l, 25, F) && t.H == N(l, 26, F) && t.Recubrimiento == N(l, 27, F) && Math.Abs(t.L - (N(l, 28, F) * 100)) < 1e-9 && t.C1 == N(l, 29, F)
            && t.C2 == N(l, 30, F) && Math.Abs(t.Ln - N(l, 34, F)) < 1e-9 && !t.ExtremoIzq && !t.ExtremoDer,
            $"{t.B} {t.H} {t.Recubrimiento} {t.L} {t.C1} {t.C2} {t.Ln}");
        Check("las corridas son las de B66:G67 y B70:G71 (las de cantidad 0 no van): arriba y abajo 4#6",
            t.CorridasSup.Count == 1 && t.CorridasSup[0].Cantidad == (int)N(l, 66, G) && t.CorridasSup[0].Numero == "6"
            && t.CorridasInf.Count == 1 && t.CorridasInf[0].Cantidad == (int)N(l, 70, G) && Math.Abs(t.CorridasSup[0].Area - N(l, 66, 10)) < 0.01,
            string.Join(",", t.CorridasSup.Select(c => c.Rotulo)) + " / " + string.Join(",", t.CorridasInf.Select(c => c.Rotulo)));
        Check("los bastones: superior izquierdo G77#B77 con L = X62, superior derecho G85#B85 con L = X71, inferior G81#B81 de X83 con L = X84",
            t.BastonSupIzq?.Cantidad == (int)N(l, 77, G) && t.BastonSupIzq.Numero == "5" && Math.Abs(t.LBastonSupIzq - N(l, 62, X)) < 1e-9
            && t.BastonSupDer?.Cantidad == (int)N(l, 85, G) && Math.Abs(t.LBastonSupDer - N(l, 71, X)) < 1e-9
            && t.BastonInf?.Cantidad == (int)N(l, 81, G) && Math.Abs(t.InicioBastonInf - N(l, 83, X)) < 1e-9 && Math.Abs(t.LBastonInf - N(l, 84, X)) < 1e-9
            && Math.Abs(t.HabilitadoSupIzq - N(l, 65, X)) < 1e-9,
            $"{t.BastonSupIzq?.Rotulo} {t.LBastonSupIzq:0.#} · {t.BastonSupDer?.Rotulo} {t.LBastonSupDer:0.#} · {t.BastonInf?.Rotulo} {t.InicioBastonInf}+{t.LBastonInf}");
        Check("los estribos: #F50 de X91 ramas a la separación final X123, X124 estribos; la piel: F105 por cara del #F99",
            t.Estribo == "3" && Math.Abs(t.DbEstribo - 0.95) < 1e-9 && t.Ramas == (int)N(l, 91, X) && t.Separacion == N(l, 123, X) && t.Estribos == (int)N(l, 124, X)
            && t.PielPorCara == (int)N(l, 105, F) && t.Piel == "4",
            $"E#{t.Estribo} {t.Ramas} ramas @ {t.Separacion} · {t.Estribos} · piel {t.PielPorCara}#{t.Piel}");
        Check("las separaciones libres de la hoja (F90, F92, F94) con su texto («=>2 lechos o paquetes»)",
            t.SeparacionesLibres.Count == 3 && Math.Abs(t.SeparacionesLibres[0].Valor - N(l, 90, F)) < 1e-9 && t.SeparacionesLibres[0].Texto.Contains("2 lechos"),
            string.Join(" | ", t.SeparacionesLibres.Select(s => $"{s.Donde} {s.Valor:0.##} {s.Texto}")));
        Check("sin notas de lectura (encontró todos los rótulos)", app.Refuerzo!.Notas.Count == 0, string.Join(" | ", app.Refuerzo.Notas));

        // El recuadro va al final de «BASTONES: CORTES Y LONGITUDES», antes de «REVISION POR CORTANTE».
        var bloque = app.Bloques.FirstOrDefault(b => b.Partes.Contains(app.Refuerzo));
        Check("el recuadro va al final del apartado «BASTONES: CORTES Y LONGITUDES» (su ancla: X84, el último «L bastón»)",
            bloque?.Titulo?.StartsWith("BASTONES: CORTES", StringComparison.Ordinal) == true && bloque.Partes[^1] == app.Refuerzo && app.Refuerzo.Fila == 84 && app.Refuerzo.Columna == 20,
            bloque?.Titulo + " · " + app.Refuerzo.Fila + "," + app.Refuerzo.Columna);
        var html = Pagina(app);
        Check("la página lleva el recuadro una vez, con sus cuatro dibujos (alzado y cortes A-A, B-B, C-C) y su leyenda",
            Regex.Matches(html, "id=\"rmu\"").Count == 1 && Regex.Matches(html, "class=\"rm-dibujo\"").Count == 4 && html.Contains("Corridas (en los cortes, anillos)")
            && html.Contains("Corte A-A: apoyo izquierdo") && html.Contains("Corte C-C: apoyo derecho"));
    }

    /// <summary>La geometria del dibujo contra cuentas de esta prueba.</summary>
    private static void LaGeometria(string ruta)
    {
        var l = Abrir(ruta);
        var t = TrabeDe(App(l))!;
        var lam = Lamina(t);
        var alzado = lam.Dibujos[0];
        var n = (int)N(l, 124, X);
        var s = N(l, 123, X);
        var ln = N(l, 34, F);

        // Los estribos: n lineas; el primero a 5 cm del paño, a s entre si, el ultimo a 5 cm del otro paño.
        var xs = GeometriaDeTrabe.PosicionesDeEstribos(t);
        Check($"el alzado lleva los {n} estribos de la hoja (X124 = ROUNDUP((Ln − 10)/s) + 1), el primero a 5 cm del paño, a s = {s} y el último a 5 cm del otro paño",
            Cuenta<Linea>(alzado, "estribos") == n && xs.Count == n && Math.Abs(xs[0] - 5) < 1e-9 && Math.Abs(xs[1] - xs[0] - s) < 1e-9 && Math.Abs(xs[^1] - (ln - 5)) < 1e-9
            && n == (int)Math.Ceiling((ln - 10) / s) + 1,
            $"{Cuenta<Linea>(alzado, "estribos")} líneas · {xs.Count}");

        // Las columnas: el paño izquierdo y el derecho en px; los bastones, a su largo desde el paño (proporcion del claro).
        var columnas = alzado.Escena.Primitivas.OfType<Poligono>().Where(p => p.Capa == "concreto").ToList();
        var pañoIzq = columnas[1].Puntos.Max(p => p.X);
        var pañoDer = columnas[2].Puntos.Min(p => p.X);
        var kx = (pañoDer - pañoIzq) / ln;
        var bastones = alzado.Escena.Primitivas.OfType<Polilinea>().Where(p => p.Capa == "bastones").ToList();
        Check("tres bastones en el alzado: el superior izquierdo termina a X62 del paño, el superior derecho empieza a X71 del otro paño, el inferior de X83 a X83 + X84",
            bastones.Count == 3 && Math.Abs(bastones[0].Puntos.Max(p => p.X) - (pañoIzq + (N(l, 62, X) * kx))) < 0.01
            && Math.Abs(bastones[1].Puntos.Min(p => p.X) - (pañoDer - (N(l, 71, X) * kx))) < 0.01
            && bastones[2].Puntos.Min(p => p.X) < pañoIzq && bastones[2].Puntos.Max(p => p.X) > pañoDer,
            string.Join(" | ", bastones.Select(b => $"{b.Puntos.Min(p => p.X):0.#}–{b.Puntos.Max(p => p.X):0.#}")) + $" · paños {pañoIzq:0.#} {pañoDer:0.#}");
        Check("dos corridas (arriba y abajo) que siguen al claro vecino en los dos apoyos continuos (sin doblez)",
            alzado.Escena.Primitivas.OfType<Polilinea>().Count(p => p.Capa == "corridas") == 2
            && alzado.Escena.Primitivas.OfType<Polilinea>().Where(p => p.Capa == "corridas").All(p => p.Puntos.Count == 2 && p.Puntos[0].X < columnas[1].Puntos.Min(q => q.X)));
        var textos = Textos(alzado).ToList();
        Check("los rótulos del alzado como en un plano: «4#6 corridas», «3#5 bastón L = 1.59 m», «1#5 bastón L = 1.30 m», «3#5 bastón L = 7.75 m» y «63 E#3 @ 12.5 cm en 7.65 m …»",
            textos.Count(x => x == "4#6 corridas") == 2 && textos.Contains("3#5 bastón L = 1.59 m") && textos.Contains("1#5 bastón L = 1.30 m") && textos.Contains("3#5 bastón L = 7.75 m")
            && textos.Any(x => x.StartsWith("63 E#3 @ 12.5 cm en 7.65 m (2 ramas", StringComparison.Ordinal)),
            string.Join(" | ", textos.Where(x => x.Contains('#'))));
        Check("las cotas: «L = 8.00 m entre ejes», los apoyos «25», «Ln = 775», los bastones «158.9» y «130.4», la zona «765» y «h = 50»",
            textos.Contains("L = 8.00 m entre ejes") && textos.Count(x => x == "25") == 2 && textos.Contains("Ln = 775") && textos.Contains("158.9") && textos.Contains("130.4")
            && textos.Contains("765") && textos.Contains("h = 50") && textos.Contains("775"));
        Check("tres marcas de corte (A, B, C) en el alzado, arriba y abajo", Cuenta<Linea>(alzado, "cortes") == 3 && textos.Count(x => x is "A" or "B" or "C") == 6);

        // Los cortes: cuantas barras en cada uno, contadas aqui.
        var cortes = GeometriaDeTrabe.CortesDeLaTrabe(t);
        int Esperadas(double x)
        {
            var sup = (int)N(l, 66, G) + (x <= N(l, 62, X) ? (int)N(l, 77, G) : 0) + (ln - x <= N(l, 71, X) ? (int)N(l, 85, G) : 0);
            var inf = (int)N(l, 70, G) + (x >= N(l, 83, X) && x <= N(l, 83, X) + N(l, 84, X) ? (int)N(l, 81, G) : 0);
            return sup + inf + (2 * (int)N(l, 105, F));
        }

        var barras = lam.Dibujos.Skip(1).Select(d => Cuenta<Circulo>(d, "barras")).ToList();
        Check("cada corte con sus barras: A-A 4#6 + 3#5 arriba, 4#6 + 3#5 abajo y la piel (16); B-B sin bastones arriba (13); C-C con el 1#5 (14)",
            barras.Count == 3 && barras[0] == Esperadas(cortes[0].X) && barras[1] == Esperadas(cortes[1].X) && barras[2] == Esperadas(cortes[2].X)
            && barras.SequenceEqual(new[] { 16, 13, 14 }),
            string.Join(", ", barras) + " · esperadas " + string.Join(", ", cortes.Select(c => Esperadas(c.X))));
        var a = GeometriaDeTrabe.BarrasDelCorte(t, cortes[0].X);
        var libreMin = GeometriaDeTrabe.SeparacionLibreMinima;
        bool LechoCabe(IEnumerable<BarraEnSeccion> lecho)
        {
            var o = lecho.OrderBy(b => b.X).ToList();
            return o.Zip(o.Skip(1), (p, q) => q.X - p.X - ((p.Db + q.Db) / 2)).All(d => d >= libreMin - 1e-6);
        }

        Check("en A-A la separación libre de 14.2 no alcanza en un lecho (la hoja: «2 lechos»): las 4 corridas en el primero, los bastones en el segundo, todo dentro del estribo",
            a.Count(b => b.Superior && b.Lecho == 1) == 4 && a.Count(b => b.Superior && b.Lecho == 2) == 3 && a.Where(b => b.Lecho == 1).All(b => b.Corrida)
            && LechoCabe(a.Where(b => b.Superior && b.Lecho == 1)) && LechoCabe(a.Where(b => b.Superior && b.Lecho == 2))
            && a.All(b => b.X - (b.Db / 2) >= t.Recubrimiento + t.DbEstribo - 1e-6 && b.X + (b.Db / 2) <= t.B - t.Recubrimiento - t.DbEstribo + 1e-6),
            string.Join(" ", a.Select(b => $"{(b.Superior ? "s" : "i")}{b.Lecho}:{b.X:0.#}")));
        var corteA = lam.Dibujos[1];
        Check("cada corte con su estribo de ganchos a 135° (una polilínea por la cara de las barras), sus cotas b y h y sus rótulos «Sup.: 4#6 corr. + 3#5 bastón»",
            lam.Dibujos.Skip(1).All(d => Cuenta<Polilinea>(d, "estribos") == 1 && Textos(d).Contains("25") && Textos(d).Contains("50"))
            && Textos(corteA).Contains("Sup.: 4#6 corr. + 3#5 bastón") && Textos(corteA).Contains("Inf.: 4#6 corr. + 3#5 bastón") && Textos(corteA).Contains("A – A")
            && Textos(lam.Dibujos[2]).Contains("Sup.: 4#6 corr."));
    }

    /// <summary>Al escribir un dato cambia el dibujo (y Valores manda el recuadro nuevo).</summary>
    private static void CambiaAlEscribir(string ruta)
    {
        var l = Abrir(ruta);
        var app0 = App(l);
        var anteriores = new Dictionary<string, string>();
        _ = GeneradorApp.Valores(app0, anteriores);
        var igual = GeneradorApp.Valores(App(l), anteriores);
        Check("con los mismos datos, Valores no vuelve a mandar el recuadro", !igual.Contains("\"refuerzo\""));

        // Otra varilla en los bastones superiores izquierdos: el #6 (B77); la hoja recalcula cuantos (G77).
        Escribir(l, 77, B, "6");
        var app = App(l);
        var t = TrabeDe(app)!;
        var v = GeneradorApp.Valores(app, anteriores);
        var k = (int)N(l, 77, G);
        var esperadas = 4 + k + 4 + 3 + 2;
        Check($"bastones superiores izquierdos del #6 (B77): la hoja pide {k} (G77); el rótulo «{k}#6 bastón L = …», el corte A-A con {esperadas} barras, y Valores manda el recuadro nuevo sin rehacer la página",
            t.BastonSupIzq?.Cantidad == k && t.BastonSupIzq.Numero == "6" && Textos(Lamina(t).Dibujos[0]).Any(x => x.StartsWith($"{k}#6 bastón L = ", StringComparison.Ordinal))
            && Cuenta<Circulo>(Lamina(t).Dibujos[1], "barras") == esperadas && v.Contains("\"refuerzo\"") && app.Firma == app0.Firma,
            $"{t.BastonSupIzq?.Rotulo} · {Cuenta<Circulo>(Lamina(t).Dibujos[1], "barras")}");

        // Sin momento, sin bastones: la hoja da 0 en G77, G81 y G85, y el dibujo los quita.
        Escribir(l, 37, F, "1");
        Escribir(l, 39, F, "1");
        Escribir(l, 41, F, "1");
        t = TrabeDe(App(l))!;
        Check("con Mu = 1 t·m (F37, F39, F41) la hoja no pide bastones: el alzado sin bastones y los cortes con 4#6 arriba y abajo",
            t.BastonSupIzq is null && t.BastonInf is null && t.BastonSupDer is null
            && Lamina(t).Dibujos[0].Escena.Primitivas.OfType<Polilinea>().All(p => p.Capa != "bastones")
            && Lamina(t).Dibujos.Skip(1).All(d => Cuenta<Circulo>(d, "barras") == 8 + (2 * t.PielPorCara)),
            string.Join(",", Lamina(t).Dibujos.Skip(1).Select(d => Cuenta<Circulo>(d, "barras"))));

        // Otro peralte: la cota, el corte y la escala.
        Escribir(l, 26, F, "70");
        t = TrabeDe(App(l))!;
        Check("h = 70 (F26): la cota «h = 70» en el alzado y «70» en los cortes", Textos(Lamina(t).Dibujos[0]).Contains("h = 70") && Textos(Lamina(t).Dibujos[2]).Contains("70"));

        // Apoyos extremos: las corridas con su doblez (4 puntos), sin trabe vecina.
        Escribir(l, 31, F, "EXTREMO");
        Escribir(l, 32, F, "EXTREMO");
        t = TrabeDe(App(l))!;
        var corr = Lamina(t).Dibujos[0].Escena.Primitivas.OfType<Polilinea>().Where(p => p.Capa == "corridas").ToList();
        Check("apoyos EXTREMO (F31, F32): las corridas llevan su doblez a 90° en los dos lados y no hay trabe vecina cortada",
            t.ExtremoIzq && t.ExtremoDer && corr.Count == 2 && corr.All(p => p.Puntos.Count == 4)
            && Lamina(t).Dibujos[0].Escena.Primitivas.OfType<Polilinea>().Count(p => p.Capa == "cortes") == 4,
            string.Join(",", corr.Select(p => p.Puntos.Count)));

        // Tres ramas: una grapa en cada corte.
        Escribir(l, 91, X, "3");
        t = TrabeDe(App(l))!;
        Check("3 ramas (X91): una grapa con sus ganchos en cada corte", Lamina(t).Dibujos.Skip(1).All(d => Cuenta<Polilinea>(d, "grapas") == 1));

        // Otro estribo: el #4 (F50) cambia d, la separacion y el rotulo.
        Escribir(l, 50, F, "4");
        t = TrabeDe(App(l))!;
        var n = (int)N(l, 124, X);
        Check("estribo #4 (F50): el rótulo «… E#4 @ …» con los estribos que da la hoja ahora (X124)",
            t.Estribo == "4" && Cuenta<Linea>(Lamina(t).Dibujos[0], "estribos") == n && Textos(Lamina(t).Dibujos[0]).Any(x => x.StartsWith($"{n} E#4 @ ", StringComparison.Ordinal)),
            $"{n} · {Cuenta<Linea>(Lamina(t).Dibujos[0], "estribos")}");
    }

    /// <summary>Papel blanco en los dos temas: el mismo dibujo; lo de afuera, con la paleta del tema.</summary>
    private static void LosTemas(string ruta, string salida)
    {
        var l = Abrir(ruta);
        var app = App(l);
        string Svgs(string html) => string.Concat(Regex.Matches(html, "<svg.*?</svg>", RegexOptions.Singleline).Select(m => m.Value));
        var claro = Pagina(app);
        var oscuro = Pagina(app, oscuro: true);
        File.WriteAllText(Path.Combine(salida, "trabe-claro.html"), claro, Encoding.UTF8);
        File.WriteAllText(Path.Combine(salida, "trabe-oscuro.html"), oscuro, Encoding.UTF8);
        var svg = Svgs(Regex.Match(claro, "<div class=\"refuerzo\" id=\"rmu\">.*?<div class=\"rm-leyenda\"", RegexOptions.Singleline).Value);
        Check("en claro y en oscuro, los mismos dibujos sobre papel blanco (el dibujo es papel, como en STRUCTURAL DESIGN)",
            svg.Length > 10000 && svg == Svgs(Regex.Match(oscuro, "<div class=\"refuerzo\" id=\"rmu\">.*?<div class=\"rm-leyenda\"", RegexOptions.Singleline).Value)
            && svg.Contains("fill=\"#FFFFFF\"") && oscuro.Contains(".rm-lamina{background:#1c2128") && claro.Contains(".rm-lamina{background:#fbfbfb"));
        var xml = true;

        foreach (Match m in Regex.Matches(svg, "<svg.*?</svg>", RegexOptions.Singleline))
        {
            try
            {
                new XmlDocument().LoadXml(m.Value);
            }
            catch (XmlException)
            {
                xml = false;
            }
        }

        Check("cada SVG del recuadro es XML válido, sin NaN ni infinitos", xml && !svg.Contains("NaN") && !svg.Contains("Infinity"));
    }

    /// <summary>Datos raros o vacios: sin excepcion, con su nota, y el dibujo con lo que se pueda.</summary>
    private static void DatosRaros(string ruta)
    {
        foreach (var (que, celdas) in new (string, (int F, int C, string V)[])[]
                 {
                     ("b con texto («abc»)", new[] { (25, F, "abc") }),
                     ("b = 0 y h vacía", new[] { (25, F, "0"), (26, F, "") }),
                     ("L = 0.05 m (más corto que los apoyos)", new[] { (28, F, "0.05") }),
                     ("sin corridas arriba (G66 = G67 = 0)", new[] { (66, G, "0"), (67, G, "0") }),
                     ("Mu negativos y Vu = 0", new[] { (37, F, "-5"), (39, F, "-5"), (43, F, "0"), (44, F, "0") }),
                     ("una varilla que no existe (B66 = 7)", new[] { (66, B, "7") }),
                     ("un apoyo que no es CONTINUO ni EXTREMO", new[] { (31, F, "RARO") }),
                     ("100 varillas corridas", new[] { (66, G, "100") }),
                 })
        {
            var l = Abrir(ruta);
            string? error = null;
            AppDeHoja? app = null;
            string html = string.Empty;

            try
            {
                foreach (var (f, c, v) in celdas)
                {
                    l.Calc.Escribir(HojaTrabe, f, c, v, out _);
                }

                app = App(l);
                html = Regex.Match(Pagina(app), "<div class=\"refuerzo\" id=\"rmu\">.*?<div class=\"rm-leyenda\"", RegexOptions.Singleline).Value;
                _ = Pagina(app, oscuro: true);

                if (TrabeDe(app) is { } t)
                {
                    _ = TrabeEnLaMemoria.Emf(new BloqueDibujoDeTrabe(t, "4.1", TrabeEnLaMemoria.Pie(t), LibroTrabes, HojaTrabe), 504);
                }
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
            }

            Check($"dato raro, {que}: la vista y la figura de la memoria salen sin error, sin NaN, con el recuadro",
                error is null && app?.Refuerzo is not null && !html.Contains("NaN") && !html.Contains("Infinity") && html.Contains("<svg"),
                error ?? string.Join(" | ", app?.Refuerzo?.Notas ?? Array.Empty<string>()));
        }

        var l2 = Abrir(ruta);
        l2.Calc.Escribir(HojaTrabe, 66, G, "0", out _);
        l2.Calc.Escribir(HojaTrabe, 67, G, "0", out _);
        var a2 = App(l2);
        Check("sin corridas arriba: la nota lo dice", a2.Refuerzo?.Notas.Any(n => n.Contains("corridas arriba")) == true, string.Join(" | ", a2.Refuerzo?.Notas ?? Array.Empty<string>()));
    }

    /// <summary>Ninguna otra hoja de los libros de la empresa se toma por trabe, ni la hoja ETABS del libro de trabes.</summary>
    private static void LasDemasHojas(string carpetaHojas)
    {
        var otras = new List<string>();
        var trabes = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx") || f.EndsWith(".xlsm")).OrderBy(f => f))
        {
            var lf = LibroConFormato.Abrir(ruta);

            foreach (var h in lf.Hojas.Select(x => lf.Hoja(x.Nombre)).OfType<HojaConFormato>())
            {
                if (TrabeDeHoja.EsTrabe(h))
                {
                    if (Path.GetFileName(ruta) == LibroTrabes && h.Nombre == HojaTrabe)
                    {
                        trabes++;
                    }
                    else
                    {
                        otras.Add(Path.GetFileName(ruta) + "!" + h.Nombre);
                    }
                }
            }
        }

        Check("solo la hoja TRABE de TRABES DE CONCRETO se reconoce como trabe (ni TRABES DUCTILES ni las demás hojas de los 21 libros)", trabes == 1 && otras.Count == 0,
            string.Join(", ", otras));
        var l = Abrir(Path.Combine(carpetaHojas, LibroTrabes));
        Check("la hoja ETABS del libro de trabes sale sin recuadro", App(l, "ETABS").Refuerzo is null);
    }

    /// <summary>La figura en la memoria: su lugar, su numero y su pie, la vista previa, el Word y el EMF.</summary>
    private static void LaMemoria(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "Edificio con trabes");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE PRUEBA" });
        var entrada = CatalogoMemoria.Buscar("trabes")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        var hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()).ToList();
        EditorMemoria.AgregarHoja(p, entrada, rel, hojas);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var figuras = doc.Cuerpo.OfType<BloqueDibujoDeTrabe>().ToList();
        Check("la memoria con TRABES lleva una figura del armado de la trabe, en el índice de figuras",
            figuras.Count == 1 && doc.Figuras.Contains(figuras[0]), $"{figuras.Count} · hojas {string.Join(",", hojas)}");

        if (figuras.Count != 1)
        {
            return;
        }

        var b = figuras[0];
        var i = doc.Cuerpo.IndexOf(b);
        Check("va después de la última tabla de la hoja TRABE, numerada en su capítulo, con su pie «Armado de la trabe de 25 × 50 cm, L = 8.00 m entre ejes (Piso Story1 · BEAM 1): alzado y cortes»",
            i > 0 && doc.Cuerpo[i - 1] is BloqueTabla { Tabla.Hoja: "TRABE" } && !doc.Cuerpo.Skip(i + 1).OfType<BloqueTabla>().Any(x => x.Tabla.Hoja == "TRABE")
            && Regex.IsMatch(b.Numero, @"^\d+\.\d+$") && b.Pie == "Armado de la trabe de 25 × 50 cm, L = 8.00 m entre ejes (Piso Story1 · BEAM 1): alzado y cortes"
            && b.Hoja == "TRABE",
            $"{b.Numero} «{b.Pie}» · antes: {doc.Cuerpo[i - 1].GetType().Name}");
        Check("sin avisos del armado de la trabe", !doc.Avisos.Any(a => a.Contains("armado de la trabe", StringComparison.Ordinal)), string.Join(" | ", doc.Avisos));

        // La vista previa: la figura con sus cuatro SVG en su lugar y su pie.
        var ancho = GeneradorWord.AnchoUtilPt();
        var html = GeneradorHtml.Escribir(doc, ancho, encabezados: GeneradorWord.Encabezados());
        var fig = Regex.Match(html, "<figure id=\"f-" + Regex.Escape(b.Numero) + "\" class=\"trabe\">.*?</figure>", RegexOptions.Singleline).Value;
        var d = TrabeEnLaMemoria.Disposicion(b.Trabe, ancho);
        Check($"la vista previa: la figura {b.Numero} con sus cuatro dibujos (alzado y tres cortes) en {d.AnchoPt:0.#} × {d.AltoPt:0.#} pt, su pie y su entrada en el índice",
            Regex.Matches(fig, "<svg ").Count == 4 && fig.Contains("<figcaption>Fig. " + b.Numero + " Armado de la trabe") && Math.Abs(d.AnchoPt - ancho) < 0.01
            && d.AltoPt + DiagramaEnLaMemoria.AltoDelPiePt <= ArmadorMemoria.AltoUtilPt && html.Contains("#f-" + b.Numero),
            $"{Regex.Matches(fig, "<svg ").Count} svg");
        File.WriteAllText(Path.Combine(salida, "trabe-vista-previa.html"), html, Encoding.UTF8);

        // El Word: el EMF en linea, del tamaño de la figura, con su pie SEQ Fig.
        var docx = Path.Combine(salida, "memoria-trabe.docx");
        GeneradorWord.Escribir(doc, docx);
        byte[]? emf = null;
        string documento;

        using (var z = ZipFile.OpenRead(docx))
        {
            using (var s = new StreamReader(z.GetEntry("word/document.xml")!.Open()))
            {
                documento = s.ReadToEnd();
            }

            var entradaEmf = z.Entries.FirstOrDefault(e => e.FullName.StartsWith("word/media/", StringComparison.Ordinal) && e.FullName.EndsWith(".emf", StringComparison.Ordinal));

            if (entradaEmf is not null)
            {
                using var ms = new MemoryStream();
                entradaEmf.Open().CopyTo(ms);
                emf = ms.ToArray();
            }
        }

        var ex = (long)Math.Round(d.AnchoPt * 12700);
        Check("el Word lleva la figura como EMF en línea del tamaño de la vista previa, con su pie (campo SEQ Fig)",
            emf is not null && documento.Contains($"name=\"trabe {b.Numero}.emf\"") && documento.Contains($"cx=\"{ex}\"") && documento.Contains("Armado de la trabe de 25 × 50 cm")
            && documento.Contains("SEQ Fig"));

        if (emf is not null)
        {
            var le = LectorEmf.Leer(emf);
            var escenas = le.Dibujos.Count(x => x.Tipo == "rectangulo");
            var textos = le.Dibujos.Where(x => x.Tipo == "texto").Select(x => x.Cadena!).ToList();
            var esperados = d.Escenas.SelectMany(e => e.Escena.Primitivas.OfType<Texto>()).Select(x => x.Cadena).ToList();
            Check($"el EMF se lee completo ({le.Registros} registros): sus cuatro escenas con fondo blanco y los mismos {esperados.Count} textos que la vista previa",
                le.Bien && escenas == 4 && le.Dibujos.Where(x => x.Tipo == "rectangulo").All(x => x.Relleno == 0xFFFFFF) && textos.SequenceEqual(esperados)
                && textos.Contains("63 E#3 @ 12.5 cm en 7.65 m (2 ramas; el primero a 5 cm del paño)") && le.Creados == le.Borrados,
                string.Join(" | ", le.Problemas.Take(4)) + $" · {escenas} escenas · {textos.Count}/{esperados.Count} textos");
            File.WriteAllBytes(Path.Combine(salida, $"trabe {b.Numero}.emf"), emf);
            File.WriteAllText(Path.Combine(salida, $"trabe {b.Numero} desde el emf.svg"), le.Svg(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(salida, "trabe-vista-y-emf.html"),
                "<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>Trabe: vista previa y EMF</title><style>body{font-family:Arial,sans-serif;background:#e9ebee;margin:12px;}"
                + "section{background:#fff;padding:10px;margin-bottom:14px;}h2{font-size:13px;}</style></head><body><section><h2>Fig. " + b.Numero
                + " en la vista previa (SVG)</h2>" + fig + "</section><section><h2>La misma figura leída del EMF del Word (LectorEmf.Svg)</h2><div style=\"width:"
                + Math.Round(d.AnchoPt, 2).ToString(Inv) + "pt;margin:0 auto\">" + le.Svg() + "</div></section></body></html>", Encoding.UTF8);
        }

        // Con los datos de Excel en vivo (sin guardar), la figura dice lo de Excel; el archivo no se toca.
        var rutaLibro = ArchivoMemoria.Absoluta(carpeta, rel);
        var antes = File.ReadAllBytes(rutaLibro);
        var pedido = armador.Pedidos(p).First(x => x.Ruta == rutaLibro && x.Hoja == "TRABE" && x.Rango.Contiene(66, G));
        var enPantalla = LibroCalculo.Abrir(rutaLibro).Valores("TRABE", pedido.Rango);
        enPantalla[(66, G)] = 5.0;
        var vivos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(pedido.Ruta, pedido.Hoja, pedido.Rango)] = enPantalla,
        };
        var conVivos = armador.Armar(p, vivos).Cuerpo.OfType<BloqueDibujoDeTrabe>().FirstOrDefault();
        var sinVivos = armador.Armar(p).Cuerpo.OfType<BloqueDibujoDeTrabe>().FirstOrDefault();
        Check("con Excel abierto (G66 = 5 corridas sin guardar), la figura lleva las 5 corridas de Excel; sin eso vuelve a 4, y el archivo no se toca",
            conVivos?.Trabe.CorridasSup.FirstOrDefault()?.Cantidad == 5 && sinVivos?.Trabe.CorridasSup.FirstOrDefault()?.Cantidad == 4
            && File.ReadAllBytes(rutaLibro).AsSpan().SequenceEqual(antes), conVivos?.Trabe.CorridasSup.FirstOrDefault()?.Rotulo ?? "sin figura");

        // Con «Diagramas» apagado, la seccion sale como antes: sin la figura y con las mismas tablas.
        var q = ArchivoMemoria.Copiar(p);

        foreach (var s in q.Secciones.Where(x => x.Fuente is not null))
        {
            s.Fuente!.Diagramas = false;
        }

        var sin = armador.Armar(q);
        Check("con la opción apagada (FuenteExcel.Diagramas), sin la figura y con lo demás igual",
            !sin.Cuerpo.OfType<BloqueDibujoDeTrabe>().Any() && sin.Cuerpo.Count == doc.Cuerpo.Count - 1
            && sin.Cuerpo.Where(x => x is not BloqueDibujoDeTrabe).Select(x => x.GetType().Name).SequenceEqual(doc.Cuerpo.Where(x => x is not BloqueDibujoDeTrabe).Select(x => x.GetType().Name)));
    }
}
