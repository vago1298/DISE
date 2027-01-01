using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [37] RONDA 23: «LÍNEAS / EXTRUIDO» EN LA VISTA 3D DE LOS MODOS Y EN LA DE DESPLAZAMIENTOS HORIZONTALES, Y EN SUS FIGURAS DE LA MEMORIA
//
//  1. Las secciones (SeccionesDelModelo): por coordenadas, en cualquier orden de los extremos; sin leer, por tipo (columnas 40 × 40,
//     trabes 25 × 50, diagonales 15 × 15, losas 12 y muros 20); la parte de CadLink de la copia se guarda, se vuelve a leer, se quita,
//     y una dañada no cuenta; las hojas y el vbaProject.bin no cambian.
//  2. Lo escogido: el dato de CadLink de la hoja (renglon 0, columna 15), solo «lineas» o «extruido»; no cambia la firma de la pagina
//     (no la rehace), las secciones si.
//  3. Las paginas: el par de botones en cada 3D, el script de los solidos antes del de la vista, las medidas de cada barra y area.
//  4. Con node (js/vista23.js): al abrir «Líneas» (o lo de esta computadora, o lo del libro, que gana); «Extruido» pinta las caras que
//     se ven, sombreadas y de varios colores, en los cuatro lienzos a la vez; anima; en pausa el mismo dibujo dos veces; lo recuerda en
//     localStorage y lo manda a la copia ({f: 0, c: 15}); de vuelta a «Líneas», el dibujo de siempre.
//  5. La memoria: con «Extruido» en la hoja, los modos (2.3.3) y los desplazamientos (2.3.6 y 2.3.7) van como solidos (otra huella);
//     con «Líneas» (o sin escoger) como antes.
//
//  «dotnet run -- vista23» corre solo esta seccion; «vista23-demo [CARPETA]» escribe las paginas y los SVG para verlos.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaVistaExtruida
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string LibroModos = "MODOS DE VIBRACION.xlsm";
    private const string Hoja = "DESPLAZAMIENTOS HORIZONTALES";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, string js, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        LasSecciones();
        LaParte(carpetaHojas, salida);
        var (despl, modos) = LasPaginas(carpetaHojas, salida);
        ConNode(js, despl, modos, salida);
        LaMemoria(carpetaHojas, Path.Combine(salida, "memoria"));
    }

    // ------------------------------------------------------------------------------------ las secciones de prueba

    /// <summary>
    /// Las secciones del edificio de prueba de la vista de desplazamientos: columnas de 50 × 50 (la de la esquina circular de 50), trabes de
    /// 30 × 60 girada 0°, muros de 25 y losas de 15; la ultima barra sin leer (va por tipo).
    /// </summary>
    internal static SeccionesDelModelo Secciones(DesplazamientosDeEtabs d)
    {
        var b = new List<float>();

        for (var k = 0; k + 1 < d.Barras.Length - 2; k += 2)
        {
            var (i, j) = (d.Barras[k], d.Barras[k + 1]);
            var p = new[] { d.Xyz[3 * j], d.Xyz[(3 * j) + 1], d.Xyz[(3 * j) + 2], d.Xyz[3 * i], d.Xyz[(3 * i) + 1], d.Xyz[(3 * i) + 2] };
            var vertical = Math.Abs(p[2] - p[5]) > 0.5;
            var esquina = vertical && p[0] == 0 && p[1] == 0;
            b.AddRange(p);
            b.AddRange(vertical ? new[] { 0.5f, 0.5f, 0f, esquina ? 2f : 1f } : new[] { 0.6f, 0.3f, 0f, 1f });
        }

        var a = new List<float>();

        for (var i = 0; i + 1 < d.Areas.Length; i += 2 + d.Areas[i + 1])
        {
            var vs = d.Areas.Skip(i + 2).Take(d.Areas[i + 1]).ToArray();
            a.AddRange(new[] { (float)vs.Average(v => d.Xyz[3 * v]), (float)vs.Average(v => d.Xyz[(3 * v) + 1]), (float)vs.Average(v => d.Xyz[(3 * v) + 2]), vs.Length,
                d.Areas[i] == 1 ? 0.25f : 0.15f });
        }

        return new SeccionesDelModelo { Programa = "ETABS", Version = "22.1.0", Leido = "2026-01-05T10:31:00", Barras = b.ToArray(), Areas = a.ToArray() };
    }

    // ------------------------------------------------------------------------------------ 1. las secciones

    private static void LasSecciones()
    {
        // Una columna (0,0,0)-(0,0,3), una trabe (0,0,3)-(6,0,3), una diagonal (6,0,0)-(0,0,3); un muro y una losa.
        var xyz = new double[] { 0, 0, 0, 0, 0, 3, 6, 0, 3, 6, 0, 0, 0, 5, 3, 6, 5, 3 };
        var barras = new[] { 0, 1, 1, 2, 3, 1 };
        var areas = new List<(bool Muro, int[] V)> { (true, new[] { 0, 3, 2, 1 }), (false, new[] { 1, 2, 5, 4 }) };
        var sin = SeccionesDelModelo.Alinear(null, xyz, barras, areas);
        Check("Secciones: sin leer, por tipo (columna 40 × 40, trabe 50 de peralte × 25, diagonal 15 × 15, muro 20, losa 12)",
            sin.Barras.SequenceEqual(new[] { 0.40f, 0.40f, 0, 0, 0.50f, 0.25f, 0, 0, 0.15f, 0.15f, 0, 0 }) && sin.Areas.SequenceEqual(new[] { 0.20f, 0.12f })
            && sin.BarrasLeidas == 0 && sin.AreasLeidas == 0, string.Join(",", sin.Barras) + " | " + string.Join(",", sin.Areas));
        Check("Secciones: el texto de la vista lo dice y pide leerlas", sin.Texto(null).StartsWith("Secciones por tipo de elemento (columnas de 40 × 40 cm", StringComparison.Ordinal));

        // Leidas: la trabe con sus extremos al reves y a menos de 1 cm; el muro con su centro; la diagonal no.
        var leidas = new SeccionesDelModelo
        {
            Programa = "SAP2000",
            Leido = "2026-02-01T08:00:00",
            Barras = new float[] { 0, 0, 0, 0, 0, 3, 0.6f, 0.6f, 0, 2, 6.002f, 0, 3, 0, 0.001f, 3, 0.7f, 0.35f, 15, 3 },
            Areas = new float[] { 3, 0, 1.5f, 4, 0.3f },
        };
        var con = SeccionesDelModelo.Alinear(leidas, xyz, barras, areas);
        Check("Secciones: se encuentran por sus coordenadas (los extremos en cualquier orden, a 1 cm), con su ángulo y su forma",
            con.Barras.SequenceEqual(new[] { 0.6f, 0.6f, 0, 2, 0.7f, 0.35f, 15, 3, 0.15f, 0.15f, 0, 0 }) && con.Areas.SequenceEqual(new[] { 0.3f, 0.12f })
            && con.BarrasLeidas == 2 && con.AreasLeidas == 1, string.Join(",", con.Barras) + " | " + string.Join(",", con.Areas));
        Check("Secciones: el texto dice de dónde salen y cuántas van por tipo",
            con.Texto(leidas) == "Secciones leídas de SAP2000 el 2026-02-01 (3 de 5 elementos; los demás por tipo: columnas de 40 × 40 cm, trabes de 25 × 50, diagonales de 15 × 15, losas de 12 cm y muros de 20).",
            con.Texto(leidas));

        var doc = new XmlDocument();
        doc.LoadXml(leidas.Xml());
        var otra = SeccionesDelModelo.DeXml(doc);
        Check("Secciones: la parte se vuelve a leer igual (la misma huella)", otra is not null && otra.Huella == leidas.Huella && otra.Barras.SequenceEqual(leidas.Barras)
            && otra.Programa == "SAP2000");
        doc.LoadXml(leidas.Xml().Replace("<areas>", "<areas>@@", StringComparison.Ordinal));
        Check("Secciones: una parte dañada no cuenta", SeccionesDelModelo.DeXml(doc) is null);
    }

    // ------------------------------------------------------------------------------------ 2. la parte y lo escogido

    private static void LaParte(string carpetaHojas, string salida)
    {
        var plantilla = Path.Combine(carpetaHojas, LibroSismo);
        var sinLeer = Path.Combine(salida, "sin-leer.xlsm");
        File.Copy(plantilla, sinLeer, true);
        LibroCalculo.Abrir(sinLeer).Guardar(sinLeer);
        var copia = Path.Combine(salida, "con-secciones.xlsm");
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var d = PruebaDesplazamientosEnLaVista.Leido(calc);
        var s = Secciones(d);
        calc.PonerSecciones(s);
        calc.Guardar(copia);
        var otra = LibroCalculo.Abrir(copia);
        Check("Parte: las secciones quedan en la copia (customXml) y se vuelven a leer igual", otra.SeccionesLeidas()?.Huella == s.Huella);
        var hojas = Partes(sinLeer).Where(p => p.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)).ToList();
        Check("Parte: las hojas son las de la copia guardada sin secciones y el vbaProject.bin el de la plantilla",
            hojas.Count > 20 && hojas.All(p => Parte(sinLeer, p).SequenceEqual(Parte(copia, p))) && Parte(plantilla, "xl/vbaProject.bin").SequenceEqual(Parte(copia, "xl/vbaProject.bin")));
        otra.PonerSecciones(null);
        otra.Guardar(copia);
        Check("Parte: sin secciones, la parte se quita con todo lo suyo",
            LibroCalculo.Abrir(copia).SeccionesLeidas() is null && Partes(copia).Where(p => p.StartsWith("customXml/item", StringComparison.Ordinal))
                .All(p => !Encoding.UTF8.GetString(Parte(copia, p)).Contains(SeccionesDelModelo.Urn, StringComparison.Ordinal)));

        // Lo escogido: el dato de CadLink de la hoja (renglon 0, columna 15).
        var c = LibroCalculo.Abrir(copia);
        var ok = c.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "extruido", out var e1);
        var mal = c.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "solido", out var e2);
        Check("Dato: «extruido» se guarda en el dato de la hoja (renglón 0, columna 15); otra cosa no",
            ok && e1 is null && !mal && e2 is not null && EstiloDeVista3D.EsExtruido(c, Hoja) && c.Dato(Hoja, EstiloDeVista3D.Dato) == "extruido", e2 ?? string.Empty);
        c.Guardar(copia);
        Check("Dato: y queda en la copia", EstiloDeVista3D.Escogido(LibroCalculo.Abrir(copia), Hoja) == "extruido" && !EstiloDeVista3D.EsExtruido(LibroCalculo.Abrir(sinLeer), Hoja)
            && EstiloDeVista3D.Escogido(LibroCalculo.Abrir(sinLeer), Hoja) is null);
    }

    // ------------------------------------------------------------------------------------ 3. las paginas

    private static (string Despl, string Modos) LasPaginas(string carpetaHojas, string salida)
    {
        var copia = Path.Combine(salida, "despl.xlsm");
        File.Copy(Path.Combine(carpetaHojas, LibroSismo), copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var d = PruebaDesplazamientosEnLaVista.Leido(calc);
        calc.PonerDesplazamientosLeidos(d);
        calc.Guardar(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var f0 = AppDeHoja.Armar(LibroCalculo.Abrir(copia), fmt, Hoja, "x").Firma;
        var c2 = LibroCalculo.Abrir(copia);
        c2.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        var f1 = AppDeHoja.Armar(c2, fmt, Hoja, "x").Firma;
        c2.PonerSecciones(Secciones(d));
        var a2 = AppDeHoja.Armar(c2, fmt, Hoja, "x");
        Check("Página: escoger «Extruido» no cambia la firma (la página no se rehace); leer las secciones sí", f0 == f1 && a2.Firma != f1);
        var html = GeneradorApp.Html(a2, "x", new[] { Hoja }, false);
        var dec = WebUtility.HtmlDecode(html);
        var despl = Path.Combine(salida, "vista-despl.html");
        File.WriteAllText(despl, html, new UTF8Encoding(false));
        Check("Página de desplazamientos: cada uno de los cuatro 3D trae «Líneas» y «Extruido»",
            Cuenta(html, "data-estilo=\"lineas\"") == 4 && Cuenta(html, "data-estilo=\"extruido\"") == 4);
        var iSol = html.IndexOf("window.CadLinkSolidos={", StringComparison.Ordinal);
        var iDz = html.IndexOf("window.__dz=vistas", StringComparison.Ordinal);
        Check("Página de desplazamientos: el script de los sólidos va una vez, antes del de la vista; los datos traen las medidas y lo escogido en el libro",
            iSol > 0 && iDz > iSol && Cuenta(html, "window.CadLinkSolidos={") == 1 && html.Contains("\"s\":{\"b\":[", StringComparison.Ordinal) && html.Contains("\"l\":true}", StringComparison.Ordinal)
            && html.Contains("\"es\":\"extruido\"", StringComparison.Ordinal));
        Check("Página de desplazamientos: arriba dice de dónde salen las secciones",
            dec.Contains("Secciones leídas de ETABS 22.1.0 el 2026-01-05 (", StringComparison.Ordinal), Entre(dec, "id=\"dz-secciones\"", 260));

        // La de los modos: la plantilla, con su modelo de _DATOS.
        var rm = Path.Combine(salida, "modos.xlsm");
        File.Copy(Path.Combine(carpetaHojas, LibroModos), rm, true);
        var cm = LibroCalculo.Abrir(rm);
        var am = AppDeHoja.Armar(cm, LibroConFormato.Abrir(rm), "MODOS", LibroModos, BotonesMacro.Leer(rm).GetValueOrDefault("MODOS"));
        var hm = GeneradorApp.Html(am, "MODOS", new[] { "MODOS" }, true);
        var modos = Path.Combine(salida, "vista-modos-oscuro.html");
        File.WriteAllText(modos, hm, new UTF8Encoding(false));
        Check("Página de los modos: «Líneas» y «Extruido» con las vistas, y «Leer secciones de ETABS / SAP2000» (las corre CadLink: clase macro)",
            Cuenta(hm, "data-estilo=") == 2 && hm.Contains("data-m=\"CadLinkModos.LeerSeccionesDeEtabs\"", StringComparison.Ordinal)
            && hm.Contains("data-m=\"CadLinkModos.LeerSeccionesDeSap2000\"", StringComparison.Ordinal)
            && hm.IndexOf("window.CadLinkSolidos={", StringComparison.Ordinal) < hm.IndexOf("window.__mv={", StringComparison.Ordinal)
            && hm.Contains("\"es\":null", StringComparison.Ordinal) && hm.Contains(",\"s\":{\"b\":[", StringComparison.Ordinal));
        return (despl, modos);
    }

    // ------------------------------------------------------------------------------------ 4. con node

    private static void ConNode(string js, string despl, string modos, string salida)
    {
        if (Node() is not { } node)
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var arnes = Path.Combine(js, "vista23.js");

        foreach (var (nombre, modo, pagina) in new[] { ("modos", "--modos", modos), ("desplazamientos", "--despl", despl) })
        {
            // Los modos no escogieron nada en el libro: empiezan en «Líneas»; los desplazamientos tienen «extruido» en el libro.
            if (Correr(node, arnes, modo, pagina, null) is not { } r)
            {
                Check($"node, {nombre}: el arnés corre", false);
                continue;
            }

            var abrir = r.GetProperty("alAbrir");
            var ext = r.GetProperty("extruido");
            var lin = r.GetProperty("lineas");
            int Rellenos(JsonElement e) => e.GetProperty("dibujo").GetProperty("rellenos").GetInt32();
            int Colores(JsonElement e) => e.GetProperty("dibujo").GetProperty("colores").GetInt32();
            var esperado = nombre == "modos" ? "lineas" : "extruido";
            Check($"node, {nombre}: sin errores; al abrir, «{esperado}» ({(nombre == "modos" ? "nada escogido" : "lo del libro")})",
                r.GetProperty("errores").GetArrayLength() == 0 && abrir.GetProperty("estilo").GetString() == esperado, r.ToString()[..Math.Min(600, r.ToString().Length)]);
            Check($"node, {nombre}: con «Extruido», las caras que se ven (cerca de la mitad de todas), cada una rellena, sombreadas en muchos tonos; el botón oprimido y la nota de las secciones a la vista",
                ext.GetProperty("estilo").GetString() == "extruido" && ext.GetProperty("visibles").GetInt32() >= 0.45 * ext.GetProperty("caras").GetInt32()
                && ext.GetProperty("visibles").GetInt32() > 100 && Rellenos(ext) >= ext.GetProperty("visibles").GetInt32() && Colores(ext) > 10
                && r.GetProperty("oprimidos").EnumerateArray().Any(x => x.GetString() == "extruido:true") && !ext.GetProperty("notaOculta").GetBoolean(),
                ext.ToString());
            Check($"node, {nombre}: todos los lienzos de la hoja cambian juntos", r.GetProperty("todas").EnumerateArray().All(x => x.GetString() == "extruido"));
            var anim = r.GetProperty("animando");
            Check($"node, {nombre}: anima con sólidos (unos 60 cuadros por segundo del reloj de prueba)", anim.GetProperty("cuadros").GetInt32() >= 50
                && anim.GetProperty("estilo").GetString() == "extruido" && Rellenos(anim) >= 100, anim.ToString());
            Check($"node, {nombre}: en pausa, el mismo instante da el mismo dibujo", r.GetProperty("pausa").GetProperty("a").ToString() == r.GetProperty("pausa").GetProperty("b").ToString());
            Check($"node, {nombre}: de vuelta a «Líneas», el dibujo de siempre (menos rellenos, sin sólidos)",
                lin.GetProperty("estilo").GetString() == "lineas" && lin.GetProperty("visibles").GetInt32() == 0 && Rellenos(lin) < Rellenos(ext));
            var enviados = r.GetProperty("enviados").EnumerateArray().Where(x => x.TryGetProperty("c", out var c) && c.GetInt32() == 15)
                .Select(x => x.GetProperty("f").GetInt32() + "|" + x.GetProperty("v").GetString()).ToList();
            Check($"node, {nombre}: lo escogido se recuerda aquí (localStorage) y va a la copia del libro ({{f: 0, c: 15}})",
                r.GetProperty("guardado").GetString() == "lineas" && enviados.SequenceEqual(new[] { "0|extruido", "0|lineas" }), string.Join(",", enviados));
        }

        // Lo de esta computadora cuando el libro no dice nada, y lo del libro cuando si.
        var ra = Correr(node, arnes, "--modos", modos, "extruido");
        Check("node: sin nada en el libro, se abre con lo último que se escogió en esta computadora", ra?.GetProperty("alAbrir").GetProperty("estilo").GetString() == "extruido");
        var rb = Correr(node, arnes, "--despl", despl, "lineas");
        Check("node: lo del libro gana a lo de esta computadora", rb?.GetProperty("alAbrir").GetProperty("estilo").GetString() == "extruido");
    }

    // ------------------------------------------------------------------------------------ 5. la memoria

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        var (p, sismo, modos) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        var cs = LibroCalculo.Abrir(sismo);
        var d = PruebaDesplazamientosEnLaVista.Leido(cs);
        cs.PonerDesplazamientosLeidos(d);
        cs.Guardar(sismo);
        var antes = Dibujos(new ArmadorMemoria(carpeta).Armar(p));
        Check("Memoria: sin escoger, los modos y los desplazamientos van con líneas, como antes",
            antes.Count >= 7 && antes.All(f => f.Figura.Escenas[0].Primitivas.All(x => x.Capa is not ("barra-extruida" or "area-extruida")))
            && antes.Any(f => f.Figura.Escenas[0].Primitivas.Any(x => x.Capa == "barra")), string.Join(" | ", antes.Select(f => f.Pie)));

        cs = LibroCalculo.Abrir(sismo);
        cs.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        cs.PonerSecciones(Secciones(d));
        cs.Guardar(sismo);
        var cm = LibroCalculo.Abrir(modos!);
        cm.Escribir("MODOS", LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        cm.Guardar(modos!);
        var despues = Dibujos(new ArmadorMemoria(carpeta).Armar(p));
        var modosExt = despues.Where(f => f.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal)).ToList();
        var despExt = despues.Where(f => f.Figura.Huella.StartsWith("desplazamientos", StringComparison.Ordinal)).ToList();
        bool Solida(BloqueDibujo f) => f.Figura.Escenas[0].Primitivas.OfType<Poligono>().Count(x => x.Capa == "barra-extruida") > 50
                                       && f.Figura.Escenas[0].Primitivas.All(x => x.Capa is not ("barra" or "losa" or "muro"))
                                       && f.Figura.Escenas[0].Primitivas.Any(x => x.Capa == "sin-deformar");
        Check("Memoria: con «Extruido» en MODOS, los modos 1, 2 y 3 de 2.3.3 van como sólidos sobre la estructura sin deformar (otra huella)",
            modosExt.Count == 3 && modosExt.All(Solida) && modosExt.All(f => f.Figura.Huella.Contains("|extruido|", StringComparison.Ordinal)));
        Check("Memoria: con «Extruido» en DESPLAZAMIENTOS HORIZONTALES, las cuatro de 2.3.6 y 2.3.7 van como sólidos con las secciones leídas",
            despExt.Count == 4 && despExt.All(Solida) && despExt.All(f => f.Figura.Huella.Contains("|extruido|" + cs.SeccionesLeidas()!.Huella, StringComparison.Ordinal)));
        var caras = despExt[0].Figura.Escenas[0].Primitivas.OfType<Poligono>().Where(x => x.Capa.EndsWith("-extruida", StringComparison.Ordinal)).ToList();
        Check("Memoria: las caras van de la más lejana a la más cercana (el pintor) y con varios tonos de luz",
            caras.Zip(caras.Skip(1)).All(z => z.First.Profundidad >= z.Second.Profundidad) && caras.Select(x => x.Relleno).Distinct().Count() > 20);
        Check("Memoria: los pies no cambian", despues.Select(f => f.Pie).SequenceEqual(antes.Select(f => f.Pie)));
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(new ArmadorMemoria(carpeta).Armar(p), GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        Check("Memoria: en la vista previa van como SVG", despues.All(f => html.Contains("<figcaption>Fig. " + f.Numero + " " + f.Pie + "</figcaption>", StringComparison.Ordinal)));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(new ArmadorMemoria(carpeta).Armar(p), docx);
        Check("Memoria: y el Word se escribe (EMF)", File.Exists(docx) && new FileInfo(docx).Length > 10_000);
    }

    private static List<BloqueDibujo> Dibujos(MemoriaArmada doc) =>
        doc.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal) || b.Figura.Huella.StartsWith("desplazamientos", StringComparison.Ordinal)).ToList();

    // ------------------------------------------------------------------------------------ para verlo

    /// <summary>«dotnet run -- vista23-demo [CARPETA]»: las paginas (los dos temas) y los SVG de la memoria con «Extruido».</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        Directory.CreateDirectory(carpeta);
        var copia = Path.Combine(carpeta, "despl.xlsm");
        File.Copy(Path.Combine(carpetaHojas, LibroSismo), copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var d = PruebaDesplazamientosEnLaVista.Leido(calc);
        calc.PonerDesplazamientosLeidos(d);
        calc.PonerSecciones(Secciones(d));
        calc.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        calc.Guardar(copia);
        var fmt = LibroConFormato.Abrir(copia);

        foreach (var oscuro in new[] { false, true })
        {
            File.WriteAllText(Path.Combine(carpeta, "despl" + (oscuro ? "-oscuro" : "-claro") + ".html"),
                GeneradorApp.Html(AppDeHoja.Armar(LibroCalculo.Abrir(copia), fmt, Hoja, "x"), "x", new[] { Hoja }, oscuro), new UTF8Encoding(false));
        }

        var dir = Path.Combine(carpeta, "memoria");
        var (p, sismo, modos) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, dir, conModos: true);
        var cs = LibroCalculo.Abrir(sismo);
        var ds = PruebaDesplazamientosEnLaVista.Leido(cs);
        cs.PonerDesplazamientosLeidos(ds);
        cs.PonerSecciones(Secciones(ds));
        cs.Escribir(Hoja, LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        cs.Guardar(sismo);
        var cm = LibroCalculo.Abrir(modos!);
        cm.Escribir("MODOS", LibroCalculo.FilaDeDatos, 15, "extruido", out _);
        cm.Guardar(modos!);
        var n = 0;

        foreach (var f in Dibujos(new ArmadorMemoria(dir).Armar(p)))
        {
            File.WriteAllText(Path.Combine(carpeta, $"memoria-{++n}.svg"), SvgDeEscena.Escribir(f.Figura.Escenas[0]));
            Console.WriteLine($"  Fig. {f.Numero}: {f.Pie}");
        }

        Console.WriteLine($"Escrito en {carpeta}");
        return 0;
    }

    // ------------------------------------------------------------------------------------ apoyo

    private static int Cuenta(string s, string que)
    {
        var n = 0;

        for (var i = s.IndexOf(que, StringComparison.Ordinal); i >= 0; i = s.IndexOf(que, i + que.Length, StringComparison.Ordinal))
        {
            n++;
        }

        return n;
    }

    private static string Entre(string s, string desde, int largo)
    {
        var i = s.IndexOf(desde, StringComparison.Ordinal);
        return i < 0 ? "(no está)" : s.Substring(i, Math.Min(largo, s.Length - i));
    }

    private static List<string> Partes(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        return z.Entries.Select(x => x.FullName).ToList();
    }

    private static byte[] Parte(string ruta, string nombre)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(nombre)!.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static string? Node()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var nombre in new[] { "node", "node.exe" })
            {
                if (File.Exists(Path.Combine(dir, nombre)))
                {
                    return Path.Combine(dir, nombre);
                }
            }
        }

        return null;
    }

    private static JsonElement? Correr(string node, string arnes, string modo, string pagina, string? guardado)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(modo);
        inicio.ArgumentList.Add(pagina);

        if (guardado is not null)
        {
            inicio.ArgumentList.Add(guardado);
        }

        using var pr = Process.Start(inicio)!;
        var salida = pr.StandardOutput.ReadToEnd();
        pr.WaitForExit(60_000);

        try
        {
            return JsonDocument.Parse(salida).RootElement.Clone();
        }
        catch (JsonException)
        {
            Console.WriteLine("        node: " + salida + pr.StandardError.ReadToEnd());
            return null;
        }
    }
}
