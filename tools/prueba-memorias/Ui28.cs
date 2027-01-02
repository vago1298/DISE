using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.App;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [44] RONDA 28: «HOJA 12 DE 63», LOS PANELES QUE SE AJUSTAN Y UNA SOLA SECCIÓN DE ANÁLISIS DE CARGAS
//
//  1. «haz que CadLink me muestre hasta abajo cuántas hojas se llevan en total y en qué hoja estoy»: la vista previa trae, despues
//     de su paginacion, el script del letrero (GeneradorHtml.IndicadorDeHoja); con node (js/hoja28.js) sobre una memoria de mentira
//     ya paginada: el letrero al abrir, al desplazarse (un solo cuadro por varios eventos), sin repetir el aviso, el indice, hasta
//     abajo, al cambiar el alto y sin CadLink; y lo que la barra de abajo dice con cada aviso (GeneradorHtml.TextoDeLaHoja).
//  2. «que las tablas del lado derecho y del lado izquierdo se puedan ajustar su ancho»: el XAML (las barras GridSplitter de las dos
//     pestañas, sus columnas con minimo y maximo, la vista previa en la columna de en medio) y AnchosDePaneles (guardar, leer,
//     olvidar y los limites) sobre un archivo de prueba.
//  3. «en el análisis de cargas solo debe ser una sección»: el panel y la lista de «Agregar» con un solo análisis de cargas; una
//     memoria con el libro de antes en 1.3 a la que se agrega el nuevo se queda con una sola seccion (la misma, con el libro nuevo);
//     si una memoria trae las dos, la del libro de antes no sale; una que solo trae el de antes sale como siempre.
// ============================================================================

internal static class PruebaUi28
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var raiz = Raiz();
        ElLetrero(carpetaHojas, salida, Path.Combine(raiz, "tools", "prueba-memorias", "js", "hoja28.js"));
        LosPaneles(raiz, salida);
        UnaSolaSeccion(carpetaHojas, salida);
        ElEspectroEnUnaHoja(carpetaHojas, salida);
    }

    // ------------------------------------------------------------------------------------ 4

    /// <summary>
    /// «y haz que todo eso entre en una sola hoja, haz más pequeño las dos cosas para que entre el texto debajo del mapa de México»: la
    /// gráfica del espectro y el mapa de las zonas sísmicas al 80 %, con la nota de PRODISIS, juntos en una hoja.
    /// </summary>
    private static void ElEspectroEnUnaHoja(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "espectro");
        var (p, _) = MemoriaDelEspectro(carpetaHojas, carpeta);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.2" });
        var j = doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        var b232 = doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
        var cq = b232.OfType<BloqueCroquis>().ToList();
        var ancho = GeneradorWord.AnchoUtilPt();
        var nota = b232.LastOrDefault() as BloqueParrafo;
        Check("[44.9] 2.3.2: la gráfica del espectro y el mapa, al 80 % los dos, y «conservar con el siguiente» hasta la nota de PRODISIS",
            cq.Count == 2 && cq.All(c => Math.Abs(c.Escala - ArmadorMemoria.EscalaDeLaGraficaConSuMapa) < 1e-9 && c.ConLaSiguiente)
            && nota is not null && nota.Texto.StartsWith(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal) && b232.IndexOf(cq[1]) == b232.Count - 2,
            string.Join(" | ", b232.Select(x => x is BloqueCroquis c ? $"{c.Nombre} {c.Escala} {c.ConLaSiguiente}" : x.GetType().Name)));
        var altos = cq.Sum(c => CroquisEnLaMemoria.Tamano(c, ancho).Alto) + (cq.Count * 12) + (nota is null ? 0 : ArmadorMemoria.AltoDeParrafoPt(nota.Texto, ancho));
        Check($"[44.9] los tres juntos miden {altos:0} pt: caben en una hoja ({ArmadorMemoria.AltoParaJuntarPt:0} pt, el alto útil es {ArmadorMemoria.AltoUtilPt:0})",
            altos <= ArmadorMemoria.AltoParaJuntarPt && cq.All(c => CroquisEnLaMemoria.Tamano(c, ancho).Ancho <= ancho * 0.81));

        var html = GeneradorHtml.Escribir(doc, ancho, encabezados: GeneradorWord.Encabezados());
        var k = html.IndexOf("<div class=\"juntos\">", StringComparison.Ordinal);
        var resto = k < 0 ? string.Empty : html[k..];
        var fin = resto.IndexOf(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal);
        Check("[44.9] en la vista previa van en un solo bloque («juntos»: la paginación lo pasa entero a la hoja siguiente si no cabe), con la nota dentro y a 403 pt de ancho",
            Regex.Matches(html, "<div class=\"juntos\">").Count == 1 && fin > 0 && Regex.Matches(resto[..fin], "class=\"croquis\"").Count == 2
            && resto[..fin].Contains("width:403.2pt", StringComparison.Ordinal) && resto.IndexOf("</p></div>", fin, StringComparison.Ordinal) > fin);

        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        string w;

        using (var z = System.IO.Compression.ZipFile.OpenRead(docx))
        {
            w = new StreamReader(z.GetEntry("word/document.xml")!.Open()).ReadToEnd();
        }

        var n = w.IndexOf(RespuestaEnRocaDeHoja.Nota, StringComparison.Ordinal);
        var antes = n < 0 ? string.Empty : w[..n];
        var ultimos = Regex.Matches(antes, "<w:p><w:pPr>(<w:keepNext/>)?<w:spacing w:before=\"60\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>").Cast<Match>().TakeLast(2).ToList();
        Check("[44.9] en el Word: los dos con «conservar con el siguiente» (keepNext) y al 80 % (403.2 pt de ancho)",
            ultimos.Count == 2 && ultimos.All(x => x.Groups[1].Success) && antes.Contains("cx=\"" + Math.Round(403.2 * 12700).ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"", StringComparison.Ordinal));
        Check("[44.9] los demás croquis no cambian (ninguno más con keepNext)", Regex.Matches(w, "<w:keepNext/><w:spacing w:before=\"60\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>").Count == 2);

        // Sin la nota ni el mapa (la casilla de los dibujos apagada): la gráfica sola, como antes.
        var sec = p.Secciones.First(x => x.Plantilla == "espectro");
        sec.Fuente!.Diagramas = false;
        var sin = new ArmadorMemoria(carpeta).Armar(p).Cuerpo.OfType<BloqueCroquis>().ToList();
        Check("[44.9] sin el mapa, la gráfica del espectro se queda a su tamaño", sin.Count > 0 && sin.All(c => c.Escala == 1 && !c.ConLaSiguiente));
        sec.Fuente.Diagramas = true;
    }

    /// <summary>
    /// La memoria de 2.3.2 con el espectro de Oaxaca (a0r, c y el sitio): la tabla, la gráfica, el mapa con su marcador y la nota
    /// de PRODISIS. Con la hoja de ER de la plantilla.
    /// </summary>
    internal static (ProyectoMemoria P, string Carpeta) MemoriaDelEspectro(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "SISMO EN UNA HOJA" });
        var entrada = CatalogoMemoria.Buscar("regularidad")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var ruta = ArchivoMemoria.Absoluta(carpeta, rel);
        var libro = LibroConFormato.Abrir(ruta);
        EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), entrada.Titulo, entrada.Capitulo);
        const string er = "ESPECTRO (ER) MOC 2015";
        var calc = LibroCalculo.Abrir(ruta);
        LibroConFormato.Referencia("V8", out var f, out var c);
        calc.Escribir(er, f, c, "220.59", out _);
        calc.Escribir(er, LibroCalculo.FilaDeDatos, 1, "614.91", out _);
        calc.Escribir(er, LibroCalculo.FilaDeDatos, 5, "-96.7242", out _);
        calc.Escribir(er, LibroCalculo.FilaDeDatos, 6, "17.0646", out _);
        calc.Guardar(ruta);
        return (p, carpeta);
    }

    /// <summary>«dotnet run -- ui28-mapa [CARPETA]»: la vista previa de 2.3.2 (la gráfica, el mapa y la nota) y lo que mide cada croquis.</summary>
    public static int DemoDelMapa(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        var (p, _) = MemoriaDelEspectro(carpetaHojas, carpeta);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.2" });
        var j = doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);

        foreach (var b in doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1))
        {
            Console.WriteLine(b switch
            {
                BloqueCroquis cq => $"croquis «{cq.Nombre}» {cq.Escena.Ancho:0}×{cq.Escena.Alto:0} px → {CroquisEnLaMemoria.Tamano(cq, GeneradorWord.AnchoUtilPt()).Ancho:0.#}×{CroquisEnLaMemoria.Tamano(cq, GeneradorWord.AnchoUtilPt()).Alto:0.#} pt (escala {cq.Escala:0.##}{(cq.ConLaSiguiente ? ", con la siguiente" : string.Empty)})",
                BloqueParrafo bp => "¶ " + bp.Tipo + ": " + bp.Texto,
                _ => b.GetType().Name,
            });
        }

        var html = Path.Combine(carpeta, "vista-previa.html");
        File.WriteAllText(html, GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        GeneradorWord.Escribir(doc, Path.Combine(carpeta, "memoria.docx"));
        Console.WriteLine(html);
        return 0;
    }

    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);

        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "client", "src", "CadLink.Memorias")))
        {
            d = d.Parent;
        }

        return d?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }

    // ------------------------------------------------------------------------------------ 1

    private static void ElLetrero(string carpetaHojas, string salida, string arnes)
    {
        var (p, _) = PruebaCargas27.Memoria(carpetaHojas, Path.Combine(salida, "letrero"));
        var doc = new ArmadorMemoria(Path.Combine(salida, "letrero")).Armar(p);
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        var pagina = Path.Combine(salida, "letrero", "vista-previa.html");
        File.WriteAllText(pagina, html);

        var iPag = html.IndexOf("querySelectorAll('.pg[data-para]')", StringComparison.Ordinal);
        var iInd = html.IndexOf("'indicador-hoja'", StringComparison.Ordinal);
        Check("[44.1] la vista previa trae el script del letrero, después del de la paginación (que ya dejó las hojas como en Word) y antes de </body>",
            iPag > 0 && iInd > iPag && html.IndexOf("</body>", StringComparison.Ordinal) > iInd && Regex.Matches(html, "<script>").Count == 2);
        Check("[44.1] el letrero es fijo abajo a la derecha, no estorba al ratón y no sale al imprimir (ni en el PDF de la vista previa)",
            html.Contains(".indicador-hoja{position:fixed;right:14px;bottom:12px;", StringComparison.Ordinal) && html.Contains("pointer-events:none", StringComparison.Ordinal)
            && Regex.IsMatch(html, @"@media print\{[^\n]*\.indicador-hoja\{display:none;\}"));
        Check("[44.1] el letrero lo crea el script: el HTML de las hojas no cambia (ningún div fijo entre las hojas)",
            !html.Contains("<div id=\"indicador-hoja\"", StringComparison.Ordinal) && !html.Contains("class=\"indicador-hoja\"", StringComparison.Ordinal));

        if (Node() is not { } node)
        {
            Console.WriteLine("        (sin node en el PATH: el script del letrero no se prueba aquí)");
            return;
        }

        if (Correr(node, arnes, pagina) is not { } r)
        {
            return;
        }

        JsonElement Paso(string que) => r.GetProperty("pasos").EnumerateArray().First(x => x.GetProperty("que").GetString() == que);
        string Letrero(string que) => Paso(que).GetProperty("letrero").GetString() ?? string.Empty;
        int Enviados(string que) => Paso(que).GetProperty("enviados").GetInt32();
        JsonElement Ultimo(string que) => Paso(que).GetProperty("ultimo");

        Check("[44.2] node: el script corre sin errores, pone el letrero en la página y escucha el desplazamiento y el tamaño",
            r.GetProperty("tieneScript").GetBoolean() && r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("clase").GetString() == "indicador-hoja"
            && r.GetProperty("escuchas").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "resize", "scroll" }), r.ToString());
        Check($"[44.2] node: al abrir, «{Letrero("al abrir")}» y se lo dice a CadLink ({{pagina: 1, total: 12, tipo: portada}})",
            Letrero("al abrir") == "Hoja 1 de 12 · portada" && Enviados("al abrir") == 1 && Ultimo("al abrir").GetProperty("pagina").GetInt32() == 1
            && Ultimo("al abrir").GetProperty("total").GetInt32() == 12 && Ultimo("al abrir").GetProperty("tipo").GetString() == "portada", r.ToString());
        Check($"[44.2] node: a media hoja 3 (la que más se ve), «{Letrero("hoja 3")}»: la primera del cuerpo, con el 1 de su pie; cinco eventos de desplazamiento son un solo cuadro",
            Letrero("hoja 3") == "Hoja 3 de 12 · pág. 1" && r.GetProperty("cuadrosPorCincoEventos").GetInt32() == 1 && Enviados("hoja 3") == 2
            && Ultimo("hoja 3").GetProperty("numero").GetString() == "1" && Ultimo("hoja 3").GetProperty("tipo").GetString() == "cuerpo", r.ToString());
        Check("[44.2] node: un poco más abajo en la misma hoja no se le vuelve a avisar a CadLink",
            Letrero("misma hoja") == "Hoja 3 de 12 · pág. 1" && Enviados("misma hoja") == 2, r.ToString());
        Check($"[44.2] node: cuando ya se ve más la siguiente, «{Letrero("hoja 4")}»; en el índice, «{Letrero("indice")}»; hasta abajo, «{Letrero("hasta abajo")}»",
            Letrero("hoja 4") == "Hoja 4 de 12 · pág. 2" && Letrero("indice") == "Hoja 2 de 12 · índice" && Letrero("hasta abajo") == "Hoja 12 de 12 · pág. 10"
            && Enviados("hasta abajo") == 5, r.ToString());
        Check($"[44.2] node: con la ventana más alta (resize) se vuelve a medir: «{Letrero("resize")}» (la primera de las que se ven enteras)",
            Letrero("resize") == "Hoja 6 de 12 · pág. 4", r.ToString());
        Check("[44.2] node: abierta fuera de CadLink (sin chrome.webview), el letrero sigue y no hay errores",
            Letrero("sin CadLink") == "Hoja 1 de 12 · portada" && Enviados("sin CadLink") == Enviados("resize") && r.GetProperty("errores").GetArrayLength() == 0, r.ToString());

        Check("[44.3] la barra de abajo de la vista previa dice lo mismo que el letrero con cada aviso de la página",
            GeneradorHtml.TextoDeLaHoja("{\"pagina\":12,\"total\":63,\"numero\":\"9\",\"tipo\":\"cuerpo\"}") == "Hoja 12 de 63 · pág. 9"
            && GeneradorHtml.TextoDeLaHoja("{\"pagina\":1,\"total\":63,\"numero\":\"\",\"tipo\":\"portada\"}") == "Hoja 1 de 63 · portada"
            && GeneradorHtml.TextoDeLaHoja("{\"pagina\":2,\"total\":63,\"numero\":\"\",\"tipo\":\"indice\"}") == "Hoja 2 de 63 · índice"
            && GeneradorHtml.TextoDeLaHoja("{\"pagina\":5,\"total\":63}") == "Hoja 5 de 63");
        Check("[44.3] y no se traga lo que no es ese aviso (otro mensaje, números fuera de lugar, JSON roto)",
            GeneradorHtml.TextoDeLaHoja("{\"f\":1,\"c\":2,\"v\":\"3\"}") is null && GeneradorHtml.TextoDeLaHoja("{\"pagina\":9,\"total\":3}") is null
            && GeneradorHtml.TextoDeLaHoja("{\"pagina\":0,\"total\":3}") is null && GeneradorHtml.TextoDeLaHoja("\"hola\"") is null
            && GeneradorHtml.TextoDeLaHoja("{roto") is null && GeneradorHtml.TextoDeLaHoja(null) is null);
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

    private static JsonElement? Correr(string node, string arnes, string pagina)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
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
            Check("[44.2] node: el arnés corre", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    // ------------------------------------------------------------------------------------ 2

    private static void LosPaneles(string raiz, string salida)
    {
        var app = Path.Combine(raiz, "client", "src", "CadLink.App");
        var x = XDocument.Load(Path.Combine(app, "MainWindow.xaml"));
        XNamespace w = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xx = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement? Nombrado(string n) => x.Descendants().FirstOrDefault(e => (string?)e.Attribute(xx + "Name") == n);
        double Num(XElement? e, string a) => double.TryParse((string?)e?.Attribute(a), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

        var izq = Nombrado("MemoriaColumnaIzquierda");
        var der = Nombrado("MemoriaColumnaDerecha");
        var hojas = Nombrado("HojasColumnaIzquierda");
        Check("[44.4] las columnas que se ajustan tienen nombre, su ancho de siempre (290, 360 y 300) y su mínimo y máximo",
            izq is not null && der is not null && hojas is not null
            && Num(izq, "Width") == 290 && Num(izq, "MinWidth") == 200 && Num(izq, "MaxWidth") == 720
            && Num(der, "Width") == 360 && Num(der, "MinWidth") == 260 && Num(der, "MaxWidth") == 820
            && Num(hojas, "Width") == 300 && Num(hojas, "MinWidth") == 220 && Num(hojas, "MaxWidth") == 760);

        var grid = izq?.Parent?.Parent;
        var barras = grid?.Elements(w + "GridSplitter").ToList() ?? new List<XElement>();
        var cols = izq?.Parent?.Elements(w + "ColumnDefinition").ToList() ?? new List<XElement>();
        Check("[44.4] memorias: dos barras (GridSplitter) en las columnas 1 y 3, por columnas, entre la de al lado y la otra, sin la línea de vista previa (quedaría detrás del WebView2)",
            barras.Count == 2 && barras.Select(b => (string?)b.Attribute("Grid.Column")).SequenceEqual(new[] { "1", "3" })
            && barras.All(b => (string?)b.Attribute("ResizeDirection") == "Columns" && (string?)b.Attribute("ResizeBehavior") == "PreviousAndNext"
                              && (string?)b.Attribute("ShowsPreview") == "False" && (string?)b.Attribute("DragCompleted") == "OnPanelAjustado")
            && cols.Count == 5 && (string?)cols[2].Attribute("Width") == "*" && Num(cols[2], "MinWidth") >= 300,
            string.Join(" | ", barras.Select(b => b.ToString(SaveOptions.DisableFormatting))));
        var host = Nombrado("MemoriaVistaHost");
        var hojaText = Nombrado("MemoriaHojaText");
        Check("[44.4] la vista previa va en la columna de en medio (la que toma lo que queda), con «Hoja N de M» abajo",
            host?.Parent?.Name == w + "DockPanel" && (string?)host.Parent.Attribute("Grid.Column") == "2" && host.Attribute("Grid.Column") is null
            && hojaText?.Parent == host.Parent && (string?)hojaText.Attribute("DockPanel.Dock") == "Bottom");
        var gridHojas = hojas?.Parent?.Parent;
        var barraHojas = gridHojas?.Elements(w + "GridSplitter").ToList() ?? new List<XElement>();
        Check("[44.4] hojas de cálculo: una barra en la columna 1, entre los apartados y la hoja (que toma lo que queda)",
            barraHojas.Count == 1 && (string?)barraHojas[0].Attribute("Grid.Column") == "1" && (string?)barraHojas[0].Attribute("ResizeBehavior") == "PreviousAndNext"
            && (string?)barraHojas[0].Attribute("DragCompleted") == "OnPanelAjustado"
            && (string?)hojas!.Parent!.Elements(w + "ColumnDefinition").Last().Attribute("Width") == "*");

        var cs = File.ReadAllText(Path.Combine(app, "MainWindow.Paneles.cs"));
        var todos = barras.Concat(barraHojas).SelectMany(b => new[] { (string?)b.Attribute("DragCompleted"), (string?)b.Attribute("MouseDoubleClick") }).OfType<string>().Distinct().ToList();
        Check("[44.4] cada manejador de las barras está en MainWindow.Paneles.cs con la firma de su evento; el constructor pone los anchos guardados y la vista previa escucha a su página",
            todos.Count == 4 && todos.All(h => Regex.IsMatch(cs, @"private void " + h + @"\(object sender, (DragCompletedEventArgs|MouseButtonEventArgs) e\)"))
            && File.ReadAllText(Path.Combine(app, "MainWindow.xaml.cs")).Contains("IniciarPaneles();", StringComparison.Ordinal)
            && File.ReadAllText(Path.Combine(app, "MainWindow.Memorias.cs")).Contains("WebMessageReceived += OnMemoriaVistaMensaje;", StringComparison.Ordinal),
            string.Join(", ", todos));

        // AnchosDePaneles sobre un archivo de prueba.
        var archivo = Path.Combine(salida, "paneles", "paneles.json");
        var vacio = AnchosDePaneles.Leer(archivo);
        AnchosDePaneles.Guardar(AnchosDePaneles.MemoriaIzquierda, 411.26, archivo);
        AnchosDePaneles.Guardar(AnchosDePaneles.HojasIzquierda, 350, archivo);
        AnchosDePaneles.Guardar(AnchosDePaneles.MemoriaDerecha, double.NaN, archivo);
        var leidos = AnchosDePaneles.Leer(archivo);
        Check("[44.5] los anchos se guardan y se leen (redondeados a una décima); un ancho que no es número no se guarda; sin archivo, ninguno",
            vacio.Count == 0 && leidos.Count == 2 && leidos[AnchosDePaneles.MemoriaIzquierda] == 411.3 && leidos[AnchosDePaneles.HojasIzquierda] == 350,
            string.Join(", ", leidos.Select(kv => kv.Key + "=" + kv.Value)));
        AnchosDePaneles.Olvidar(AnchosDePaneles.HojasIzquierda, archivo);
        Check("[44.5] doble clic en la barra: se olvida ese y los demás se quedan",
            AnchosDePaneles.Leer(archivo).Keys.SequenceEqual(new[] { AnchosDePaneles.MemoriaIzquierda }));
        Check("[44.5] un ancho guardado en otra pantalla se pone dentro de los límites de su columna",
            AnchosDePaneles.Dentro(new Dictionary<string, double> { ["a"] = 5000 }, "a", 200, 720) == 720
            && AnchosDePaneles.Dentro(new Dictionary<string, double> { ["a"] = 50 }, "a", 200, 720) == 200
            && AnchosDePaneles.Dentro(new Dictionary<string, double> { ["a"] = 300 }, "a", 200, 720) == 300
            && AnchosDePaneles.Dentro(new Dictionary<string, double>(), "a", 200, 720) is null);
        File.WriteAllText(archivo, "{ esto no es json");
        Check("[44.5] un archivo roto no tumba nada: los anchos de siempre", AnchosDePaneles.Leer(archivo).Count == 0);
    }

    // ------------------------------------------------------------------------------------ 3

    private static void UnaSolaSeccion(string carpetaHojas, string salida)
    {
        var panel = ApartadosDeHojas.Armar(Directory.GetFiles(carpetaHojas));
        var analisis = panel.Apartados.First(a => a.Clave == "analisis");
        var deCargas = analisis.Elementos.Where(e => e.Entrada?.Clave == "cargas").ToList();
        Check("[44.6] «Hojas de cálculo», ANÁLISIS DE LA ESTRUCTURA: un solo análisis de cargas, el de las NTC 2023 (5 cálculos)",
            deCargas.Count == 1 && deCargas[0].Titulo == "Análisis de cargas (NTC 2023)" && deCargas[0].Entrada!.Archivo == CargasNtc2023.Archivo
            && analisis.Elementos.Count == 5 && analisis.Elementos.All(e => e.Entrada != CatalogoMemoria.CargasAnterior),
            string.Join(" | ", analisis.Elementos.Select(e => e.Titulo)));
        Check("[44.6] «Agregar una hoja de cálculo» de la memoria: un solo ANÁLISIS DE CARGAS (el nuevo) y el de antes tampoco entra como libro nuevo",
            CatalogoMemoria.Hojas.Count(h => h.Clave == "cargas") == 1 && CatalogoMemoria.Hojas.All(h => h.Archivo != CatalogoMemoria.CargasAnterior.Archivo)
            && panel.LibrosNuevos.All(l => l.Archivo != CatalogoMemoria.CargasAnterior.Archivo));
        Check("[44.6] el libro de antes y sus copias se reconocen por el nombre («… (2).xlsm» también); el nuevo no es el de antes",
            CatalogoMemoria.AnteriorDe("cargas", "hojas/2. ANALISIS DE CARGAS (2).xlsm") == CatalogoMemoria.CargasAnterior
            && CatalogoMemoria.AnteriorDe("cargas", CargasNtc2023.Archivo) is null && CatalogoMemoria.AnteriorDe("viento", "2. ANALISIS DE CARGAS.xlsm") is null);

        // Una memoria hecha antes, con el libro de antes en 1.3.
        var carpeta = Path.Combine(salida, "una-seccion");
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "UNA SOLA SECCIÓN" });
        var viejo = CatalogoMemoria.CargasAnterior;
        var relViejo = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, viejo.Archivo), carpeta);
        var lv = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, relViejo));
        var s = EditorMemoria.AgregarHoja(p, viejo, relViejo, CatalogoMemoria.HojasPropuestas(CatalogoMemoria.Buscar("cargas"), lv.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            viejo.Titulo, viejo.Capitulo);
        s.Fuente!.UsarDatosDeEjemplo = true;
        s.Fuente.ComoImagen = false;
        var numero = EditorMemoria.NumerarVisibles(p)[s];
        Check($"[44.7] una memoria que solo trae el libro de antes lo tiene en {numero}, y sale (no la tapa nada)",
            numero == "1.3" && EditorMemoria.Visibles(p).Contains(s) && !EditorMemoria.TapadaPorElLibroDeAhora(p, s));

        // Se agrega el nuevo: se queda la misma sección (1.3) con el libro nuevo.
        var nuevo = CatalogoMemoria.Buscar("cargas")!;
        var relNuevo = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, nuevo.Archivo), carpeta);
        var ln = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, relNuevo));
        var antes = p.Secciones.Count;
        var s2 = EditorMemoria.AgregarHoja(p, nuevo, relNuevo, CatalogoMemoria.HojasPropuestas(nuevo, ln.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), nuevo.Titulo, nuevo.Capitulo);
        s2.Fuente!.UsarDatosDeEjemplo = true;
        Check("[44.7] al agregarle el de las NTC 2023: la misma sección 1.3 cambia de libro (ninguna sección nueva) con LOSAS, MUROS, EQUIPOS y RESUMEN",
            ReferenceEquals(s, s2) && p.Secciones.Count == antes && p.Secciones.Count(x => x.Plantilla == "cargas") == 1
            && CatalogoMemoria.EsElLibro(s2.Fuente.Archivo, nuevo) && s2.Fuente.Hojas.Select(h => h.Nombre).SequenceEqual(new[] { "LOSAS", "MUROS", "EQUIPOS", "RESUMEN" })
            && EditorMemoria.NumerarVisibles(p)[s2] == "1.3",
            string.Join(" | ", p.Secciones.Where(x => x.Plantilla == "cargas").Select(x => x.Fuente?.Archivo)));
        Check("[44.7] el libro de antes se queda en la carpeta de la memoria (no se borra nada)", File.Exists(ArchivoMemoria.Absoluta(carpeta, relViejo)));

        // Una memoria que de todos modos trae las dos (hecha con el panel de la ronda 27): sale una sola, la del libro nuevo.
        var dos = new SeccionMemoria
        {
            Nivel = s2.Nivel, Titulo = "ANÁLISIS DE CARGAS", Plantilla = "cargas",
            Fuente = new FuenteExcel { Archivo = relViejo, UsarDatosDeEjemplo = true, ComoImagen = false, Hojas = lv.Hojas.Where(h => h.Nombre is "CARGAS" or "ANALISIS").Select(h => new HojaIncluida { Nombre = h.Nombre }).ToList() },
        };
        p.Secciones.Insert(p.Secciones.IndexOf(s2) + 1, dos);
        var numeros = EditorMemoria.NumerarVisibles(p);
        var docDos = new ArmadorMemoria(carpeta).Armar(p);
        var titulos = docDos.Cuerpo.OfType<BloqueTitulo>().Where(t => t.Texto.Contains("ANÁLISIS DE CARGAS", StringComparison.OrdinalIgnoreCase)).Select(t => t.Numero + " " + t.Texto).ToList();
        Check($"[44.8] con los dos libros en el lugar de 1.3 sale una sola sección: {string.Join(" | ", titulos)}",
            EditorMemoria.TapadaPorElLibroDeAhora(p, dos) && !EditorMemoria.Visibles(p).Contains(dos) && !numeros.ContainsKey(dos) && numeros[s2] == "1.3"
            && titulos.Count == 1 && titulos[0].StartsWith("1.3 ", StringComparison.Ordinal)
            && !docDos.Cuerpo.OfType<BloqueTabla>().Any(t => t.Tabla.Hoja == "ANALISIS"),
            string.Join(" | ", docDos.Cuerpo.OfType<BloqueTitulo>().Select(t => t.Numero + " " + t.Texto)));
        Check("[44.8] y el índice tampoco la lista", docDos.Indice.Count(t => t.Texto.Contains("ANÁLISIS DE CARGAS", StringComparison.OrdinalIgnoreCase)) == 1,
            string.Join(" | ", docDos.Indice.Select(t => t.Numero + " " + t.Texto)));
        s2.Incluir = false;
        Check("[44.8] si la del libro nuevo se quita («Nunca»), la del libro de antes vuelve a salir, en 1.3",
            !EditorMemoria.TapadaPorElLibroDeAhora(p, dos) && EditorMemoria.Visibles(p).Contains(dos) && EditorMemoria.NumerarVisibles(p)[dos] == "1.3");
        s2.Incluir = true;
    }
}
