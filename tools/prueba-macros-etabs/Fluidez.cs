using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  QUE LAS MACROS NO TRABEN LA APP (ronda 9, «fluidez9»)
//
//  El usuario: «que las macros sirvan sin que se trabe la app, la extraccion de elementos mecanicos, etc.».
//  Aqui se corren las macros con modelos de tamaño real contra el ETABS de prueba y se mide:
//    - cuanto tarda cada una (y cuantas instrucciones de VBA, llamadas a ETABS y escrituras hace);
//    - que le pide la macro al hilo de la ventana: el anfitrion de la prueba (AnfitrionMedido) hace lo
//      mismo que el de la App (MainWindow.Macros.cs, AnfitrionDeMacros) con un «hilo de la ventana» de
//      prueba (VentanaDePrueba): cada cuadro es un Invoke (espera), cada barra de estado un InvokeAsync, y
//      a cada cosa se le pone el costo que tendria en WPF (CostoDe). Se cuenta cuantas veces se le pidio
//      algo y cuanto tiempo seguido quedaria ocupado;
//    - donde se va el tiempo de la macro (un muestreo cada 2 ms del renglon de VBA que esta corriendo) y
//      los contadores del interprete (ContadoresDeMacro);
//    - lo que hace la App al terminar (guardar una vez, leer lo guardado, armar la app de la hoja).
//  Y que da lo mismo: cada libro se guarda y se vuelca celda por celda (con los renglones ocultos) a un
//  archivo; las huellas se comparan con las de antes del cambio (50981ac) con «comparar».
//
//      dotnet run --no-build -- fluidez [mampo|todo|trabes|sismo|cargas ...] [--piers 350] [--niveles 10] [--barras 1500]
//      dotnet run --no-build -- fluidez comparar DIR_ANTES DIR_AHORA
// ============================================================================

internal static class PruebaFluidez
{
    private const string LibroMampo = "Rev. Muros.Mampo.xlsm";
    private const string LibroTrabes = "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm";

    public static int Correr(string hojas, string salida, string[] args)
    {
        EtabsAssembly.RutaConfigurada = Path.Combine(AppContext.BaseDirectory, "ETABSv1.dll");

        if (args.Length >= 4 && args[1] == "comparar")
        {
            return Comparar(args[2], args[3]);
        }

        int Num(string nombre, int omision)
        {
            var i = Array.IndexOf(args, nombre);
            return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var n) ? n : omision;
        }

        if (args.Length >= 2 && args[1] == "banco")
        {
            return Banco();
        }

        // Lo que la ventana hacia con cada copia de «DISEÑAR TODAS LAS TRABES» (AgregarLibro): leer el libro para la memoria (y, por
        // ser chico, recalcularlo) y otra vez para sus secciones. Ahora se hace en el hilo de la macro.
        if (args.Length >= 2 && args[1] == "copia")
        {
            var copia = Path.Combine(Path.GetTempPath(), "fluidez-copia.xlsm");
            File.Copy(args.Length > 2 ? args[2] : Path.Combine(hojas, LibroTrabes), copia, overwrite: true);

            for (var k = 0; k < 4; k++)
            {
                var reloj = Stopwatch.StartNew();
                new CadLink.Memorias.Salida.ArmadorMemoria(Path.GetTempPath()).Libro(copia, out _);
                var memoria = reloj.Elapsed.TotalSeconds;
                reloj.Restart();
                var secciones = SeccionesDelLibro.Leer(LibroConFormato.Abrir(copia));
                Console.WriteLine($"  copia {k + 1}: el libro para la memoria {memoria:0.000} s · sus secciones {reloj.Elapsed.TotalSeconds:0.000} s ({secciones.Count})");
            }

            return 0;
        }

        var piers = Num("--piers", 350);
        var niveles = Num("--niveles", 10);
        var barras = Num("--barras", 1500);
        var escenarios = args.Skip(1).TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal)).ToList();

        if (escenarios.Count == 0)
        {
            escenarios = new List<string> { "mampo", "todo", "trabes" };
        }

        var dir = Path.Combine(salida, "fluidez");
        Directory.CreateDirectory(dir);
        var tabla = new List<string>();

        foreach (var e in escenarios)
        {
            switch (e)
            {
                case "mampo":
                    ModeloMampo(piers, niveles);
                    tabla.Add(Medir(hojas, dir, LibroMampo, "mampo-B", "PANEL", new[] { "Actualizar_DIN_B" }, $"{piers} piers × {niveles} niveles", ("DATOS", 14, 5, niveles.ToString(CultureInfo.InvariantCulture))));
                    break;
                case "todo":
                    ModeloMampo(piers, niveles);
                    tabla.Add(Medir(hojas, dir, LibroMampo, "mampo-todo", "PANEL", new[] { MacrosDeCadLink.LeerTodoMampo }, $"{piers} piers × {niveles} niveles", ("DATOS", 14, 5, niveles.ToString(CultureInfo.InvariantCulture))));
                    break;
                case "trabes":
                    PruebaTrabes.ModeloDeMuchas(barras);
                    tabla.Add(Medir(hojas, dir, LibroTrabes, "trabes", "ETABS", new[] { MacrosDeCadLink.LeerTodas, MacrosDeCadLink.CalcularTodas }, $"{barras} trabes", ("TRABE", 10, 6, "280")));
                    break;
                default:
                    Console.WriteLine("  (no conozco el escenario «" + e + "»)");
                    break;
            }
        }

        Console.WriteLine();
        Console.WriteLine(string.Join("\n", tabla));
        File.WriteAllLines(Path.Combine(dir, "tabla.txt"), tabla);
        return 0;
    }

    // ------------------------------------------------------------------ medir una corrida

    private static string Medir(string hojas, string dir, string libro, string nombre, string hoja, string[] macrosACorrer, string tamano,
        (string Hoja, int Fila, int Columna, string Valor) dato)
    {
        Console.WriteLine($"[fluidez] {nombre}: {string.Join(" + ", macrosACorrer)} con {tamano}");
        var copia = Path.Combine(dir, nombre + Path.GetExtension(libro));
        File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
        var reloj = Stopwatch.StartNew();
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var abrir = reloj.Elapsed.TotalSeconds;

        // Como la App: la hoja ya se estaba viendo como app cuando se pulso el boton (eso prepara las formulas del libro).
        reloj.Restart();
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault(hoja);
        AppDeHoja.Armar(calc, fmt, hoja, Path.GetFileName(copia), botones);
        var verAntes = reloj.Elapsed.TotalSeconds;

        // El usuario escribio un dato y enseguida pulso el boton: lo escrito se guarda antes de correr la macro (si la macro no se
        // pudiera terminar, el libro vuelve a lo del archivo). Antes, eso iba en el hilo de la ventana (GuardarCalculoAhora).
        calc.Escribir(dato.Hoja, dato.Fila, dato.Columna, dato.Valor, out _);
        reloj.Restart();
        calc.Guardar(copia);
        CadLink.Memorias.Salida.ArmadorMemoria.LeerGuardadoPorCadLink(copia);
        var guardarAntes = reloj.Elapsed.TotalSeconds;
        fmt = LibroConFormato.Abrir(copia);
        // Lo que le pedia a la ventana el anfitrion de antes (un InvokeAsync por cada barra de estado) y lo que le pide el de
        // ahora (nada: la ventana lee ProgresoDeMacro y la ultima barra con su reloj, dos veces por segundo).
        using var ventanaAntes = new VentanaDePrueba();
        using var ventana = new VentanaDePrueba();
        var host = new AnfitrionMedido(ventana, ventanaAntes);
        using var relojDeLaBarra = new Timer(_ => ventana.InvokeAsync("Estado", () => host.Barra = (host.UltimoEstado ?? "▶") + " · " + TextoDeProgreso(macros)),
            null, 500, 500);
        var muestras = new ConcurrentDictionary<string, int>();
        var donde = Donde(macros);
        Contadores(reiniciar: true);
        using var basta = new CancellationTokenSource();
        var muestreo = new Thread(() =>
        {
            while (!basta.IsCancellationRequested)
            {
                if (donde() is { Length: > 0 } d)
                {
                    muestras.AddOrUpdate(d, 1, (_, n) => n + 1);
                }

                Thread.Sleep(2);
            }
        }) { IsBackground = true };
        muestreo.Start();
        var totales = new List<string>();
        double segundos = 0;
        long pasos = 0;

        var formulas0 = calc.FormulasCalculadas;

        foreach (var m in macrosACorrer)
        {
            reloj.Restart();
            var r = macros.Correr(m, calc, fmt, copia, host, hoja);
            segundos += reloj.Elapsed.TotalSeconds;
            pasos += r.Pasos;
            totales.Add($"{m}: {r.Estado} en {reloj.Elapsed.TotalSeconds:0.00} s ({r.Pasos:N0} instrucciones)" + (r.Estado == EstadoMacro.Terminada ? string.Empty : $" — {r.Mensaje} en {r.Donde}"));
        }

        relojDeLaBarra.Change(Timeout.Infinite, Timeout.Infinite);
        basta.Cancel();
        muestreo.Join();
        var formulas = calc.FormulasCalculadas - formulas0;
        ventana.Terminar();
        ventanaAntes.Terminar();

        // Lo que hace la App al terminar: guardar una vez y leer lo guardado (en segundo plano).
        reloj.Restart();
        calc.Guardar(copia);
        var guardar = reloj.Elapsed.TotalSeconds;
        reloj.Restart();
        var leido = CadLink.Memorias.Salida.ArmadorMemoria.LeerGuardadoPorCadLink(copia);
        var leer = reloj.Elapsed.TotalSeconds;

        // Y la vuelve a pintar con lo que quedo (en segundo plano en la App: lo que tarda en verse el resultado).
        reloj.Restart();
        var appDespues = AppDeHoja.Armar(calc, leido ?? LibroConFormato.Abrir(copia), hoja, Path.GetFileName(copia), botones);
        var html = CadLink.Memorias.Salida.GeneradorApp.Html(appDespues, nombre, fmt.Hojas.Select(h => h.Nombre).ToList(), false);
        var pintar = reloj.Elapsed.TotalSeconds;

        // Celda por celda: todas las hojas, con los renglones ocultos (para comparar con antes del cambio).
        var volcado = Path.Combine(dir, nombre + ".celdas.txt");
        var huella = Volcar(copia, volcado);

        foreach (var t in totales)
        {
            Console.WriteLine("        " + t);
        }

        Console.WriteLine($"        abrir {abrir:0.00} s · ver la hoja {verAntes:0.00} s · guardar {guardar:0.00} s · leer lo guardado {leer:0.00} s ({leido?.Hojas.Count} hojas) · " +
                          $"volver a pintarla {pintar:0.00} s ({html.Length / 1024} KB) · huella {huella[..16]}");
        Console.WriteLine($"        fórmulas calculadas mientras corría: {formulas:N0}");
        Console.WriteLine($"        cuadros: {string.Join(" | ", host.Cuadros.Select(c => c.Split('\n')[0]).Take(6))}");
        Console.WriteLine($"        al pulsar el botón, guardar lo escrito y leerlo: {guardarAntes:0.00} s (antes, en el hilo de la ventana; ahora, en segundo plano)");
        Console.WriteLine($"        al hilo de la ventana, como antes: {ventanaAntes.Resumen()}");
        Console.WriteLine($"        al hilo de la ventana, ahora: {ventana.Resumen()}");
        Console.WriteLine($"        la barra de estado al final: {host.Barra}");
        Console.WriteLine("        donde se fue el tiempo (muestras de 2 ms):");

        foreach (var (d, n) in muestras.OrderByDescending(kv => kv.Value).Take(15))
        {
            Console.WriteLine($"          {n * 2,7} ms  {d}");
        }

        Console.WriteLine("        contadores: " + Contadores(reiniciar: true));
        File.WriteAllLines(Path.Combine(dir, nombre + ".muestras.txt"), muestras.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value * 2}\t{kv.Key}"));
        return $"{nombre}\t{tamano}\t{segundos:0.00} s\t{pasos:N0} instr.\tventana antes {ventanaAntes.Pedidos} pedidos, {ventanaAntes.MaxSeguido.TotalMilliseconds:0} ms\t" +
               $"ahora {ventana.Pedidos} pedidos, {ventana.MaxSeguido.TotalMilliseconds:0} ms\tguardar antes {guardarAntes:0.00} s\tguardar {guardar:0.00} s\t" +
               $"leer {leer:0.00} s\tpintar {pintar:0.00} s\t{huella[..16]}";
    }

    // ------------------------------------------------------------------ las comprobaciones (en la corrida de siempre)

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    /// <summary>Lo que cambio para que las macros no traben la app: que da lo mismo y que se puede saber como va una macro.</summary>
    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        EtabsAssembly.RutaConfigurada = Path.Combine(AppContext.BaseDirectory, "ETABSv1.dll");
        LosRenglonesSinExpresiones(hojas);
        LosOcultosQueYaEstaban(hojas, salida);
        LosEstilosNuevos(hojas, salida);
        ComoVaLaMacro(hojas, salida);
    }

    /// <summary>
    /// EscritorLibro busca los renglones y las celdas de una hoja con IndexOf (Elementos) en lugar de las expresiones de antes:
    /// en todas las hojas de todos los libros de Plantillas/Hojas tienen que salir los mismos, en el mismo lugar.
    /// </summary>
    private static void LosRenglonesSinExpresiones(string hojas)
    {
        Console.WriteLine("[fluidez] los renglones y las celdas de cada hoja, sin expresiones regulares, son los mismos");
        var elementos = typeof(LibroCalculo).Assembly.GetType("CadLink.Memorias.Calculo.EscritorLibro")!
            .GetMethod("Elementos", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var fila = new System.Text.RegularExpressions.Regex("<row\\b[^>]*?(?:/>|>.*?</row>)", System.Text.RegularExpressions.RegexOptions.Singleline);
        var celda = new System.Text.RegularExpressions.Regex("<c\\b[^>]*?(?:/>|>.*?</c>)", System.Text.RegularExpressions.RegexOptions.Singleline);
        var formula = new System.Text.RegularExpressions.Regex("<f\\b[^>]*?(?:/>|>.*?</f>)", System.Text.RegularExpressions.RegexOptions.Singleline);
        var etiqueta = new System.Text.RegularExpressions.Regex("^<c\\b([^>]*?)/?>");
        var atributo = new System.Text.RegularExpressions.Regex("\\s+([\\w:]+)=\"([^\"]*)\"");
        var atributos = typeof(LibroCalculo).Assembly.GetType("CadLink.Memorias.Calculo.EscritorLibro")!
            .GetMethod("AtributosDeLaCelda", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        bool MismaCelda(string c)
        {
            var esperados = atributo.Matches(etiqueta.Match(c).Groups[1].Value).Select(m => (m.Groups[1].Value, m.Groups[2].Value));
            var nuevos = (List<(string, string)>)atributos.Invoke(null, new object[] { c })!;
            var f = formula.Match(c);
            var fn = Con(c, "<f", "</f>").Select(x => c.Substring(x.Item1, x.Item2)).FirstOrDefault();
            return esperados.SequenceEqual(nuevos) && (f.Success ? f.Value : null) == fn;
        }

        List<(int, int)> Con(string s, string abre, string cierra) =>
            ((IEnumerable<(int, int)>)elementos.Invoke(null, new object[] { s, 0, s.Length, abre, cierra })!).ToList();
        var (hojasVistas, renglones, celdas) = (0, 0L, 0L);
        var distintas = new List<string>();

        foreach (var libro in Directory.GetFiles(hojas, "*.xls*").OrderBy(x => x))
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(libro);

            foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)))
            {
                using var r = new StreamReader(e.Open());
                var xml = r.ReadToEnd();
                hojasVistas++;
                var esperados = fila.Matches(xml).Select(m => (m.Index, m.Length)).ToList();
                var nuevos = Con(xml, "<row", "</row>");
                renglones += esperados.Count;

                if (!esperados.SequenceEqual(nuevos))
                {
                    distintas.Add($"{Path.GetFileName(libro)} {e.FullName} (renglones)");
                    continue;
                }

                foreach (var (i, n) in esperados)
                {
                    var renglon = xml.Substring(i, n);
                    var ec = celda.Matches(renglon).Select(m => (m.Index, m.Length)).ToList();
                    celdas += ec.Count;

                    if (!ec.SequenceEqual(Con(renglon, "<c", "</c>")))
                    {
                        distintas.Add($"{Path.GetFileName(libro)} {e.FullName} (celdas del renglón en {i})");
                        break;
                    }

                    // Y de cada celda, sus atributos y su formula.
                    if (ec.Select(x => renglon.Substring(x.Item1, x.Item2)).FirstOrDefault(c => !MismaCelda(c)) is { } mala)
                    {
                        distintas.Add($"{Path.GetFileName(libro)} {e.FullName}: {mala[..Math.Min(80, mala.Length)]}");
                        break;
                    }
                }
            }
        }

        // Y los casos raros: «<rowBreaks>» no es un renglon, uno sin cierre se salta, uno que se cierra solo.
        const string raro = "<sheetData><row r=\"1\"/><row r=\"2\" spans=\"1:2\"><c r=\"A2\"/><c r=\"B2\" t=\"s\"><v>0</v></c><cols/></row><row r=\"3\">" +
                            "<c r=\"A3\"><f>A2</f><v>1</v></c></sheetData><rowBreaks count=\"1\"/><row r=\"9\"></row>";
        var bien = fila.Matches(raro).Select(m => (m.Index, m.Length)).SequenceEqual(Con(raro, "<row", "</row>"))
                   && celda.Matches(raro).Select(m => (m.Index, m.Length)).SequenceEqual(Con(raro, "<c", "</c>"))
                   && new[] { "<c r=\"A1\"/>", "<c>", "<c r=\"A1\" s=\"3\" t=\"s\"><v>1</v></c>", "<c  r=\"A1\"x=\"1\" t = \"s\" ab:c=\"q>\"/>", "<cx r=\"1\"/>",
                       "<c r=\"B2\"><f t=\"shared\" si=\"0\"/><v>2</v></c>", "<c r=\"B3\"><f>A1&gt;0</f></c>", "<c r=\"B4\" s=\"1\"/" }.All(MismaCelda);
        Check($"en {hojasVistas} hojas de los libros: {renglones:N0} renglones y {celdas:N0} celdas (con sus atributos y su fórmula) iguales que con las expresiones, y los casos raros",
            distintas.Count == 0 && hojasVistas > 50 && bien, string.Join(" | ", distintas.Take(5)) + (bien ? string.Empty : " · los casos raros no"));
    }

    /// <summary>
    /// Una macro que oculta y vuelve a mostrar los mismos renglones (como «actualizar filas» de Rev. Muros en sus 60 hojas por nivel)
    /// deja la hoja como estaba: al guardar no se reescribe (la parte queda byte por byte igual). Si cambia uno, solo ese.
    /// </summary>
    private static void LosOcultosQueYaEstaban(string hojas, string salida)
    {
        Console.WriteLine("[fluidez] los renglones que la macro deja ocultos (o visibles) como ya estaban no reescriben la hoja");
        var copia = Path.Combine(salida, "fluidez-ocultos.xlsm");
        File.Copy(Path.Combine(hojas, "6. Cadenas y Castillos.xlsm"), copia, overwrite: true);
        const string hoja = "Cadenas y Castillos";

        string? CorrerCodigo(string codigo)
        {
            var calc = LibroCalculo.Abrir(copia);
            var fmt = LibroConFormato.Abrir(copia);
            string? falla = null;
            var hilo = new Thread(() =>
            {
                try
                {
                    using var v = new VentanaDePrueba();
                    var host = new AnfitrionMedido(v);
                    var excel = new ExcelVba(calc, fmt, ProyectoVba.Leer(copia), copia, host, hoja);
                    var it = new Interprete(new[] { Analizador.Leer("Prueba", codigo, false) }, host) { Excel = excel };
                    excel.Interprete = it;
                    it.Correr("Probar");
                }
                catch (Exception e)
                {
                    falla = e.GetType().Name + ": " + e.Message;
                }
            }, 64 * 1024 * 1024);
            hilo.Start();
            hilo.Join();

            if (calc.HayCambios)
            {
                calc.Guardar(copia);
            }

            return falla;
        }

        string Parte()
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(copia);
            using var r = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            return r.ReadToEnd();
        }

        var original = Parte();
        var f1 = CorrerCodigo("Sub Probar()\n Rows(\"30:40\").Hidden = True\n Rows(\"30:40\").Hidden = False\nEnd Sub");
        Check("ocultar y volver a mostrar los mismos renglones: la hoja queda byte por byte igual", f1 is null && Parte() == original, f1 ?? string.Empty);
        var f2 = CorrerCodigo("Sub Probar()\n Rows(\"50:52\").Hidden = True\nEnd Sub");
        var conTres = Parte();
        var ocultos = LibroConFormato.Abrir(copia).Hoja(hoja)!.FilasOcultas.OrderBy(x => x).ToList();
        var dichos = string.Join(" ", ocultos);
        Check($"ocultar tres renglones sí cambia la hoja ({dichos})", f2 is null && conTres != original && ocultos.SequenceEqual(new[] { 50, 51, 52 }), f2 ?? string.Empty);
        var f3 = CorrerCodigo("Sub Probar()\n Rows(\"1:80\").Hidden = False\n Rows(\"50:52\").Hidden = True\nEnd Sub");
        Check("mostrar todos y volver a ocultar los mismos tres (lo que hace «actualizar filas»): la hoja queda igual", f3 is null && Parte() == conTres, f3 ?? string.Empty);
        var f4 = CorrerCodigo("Sub Probar()\n Rows(\"1:80\").Hidden = False\n Rows(\"51:52\").Hidden = True\n Range(\"Z60\").Value = 1\nEnd Sub");
        ocultos = LibroConFormato.Abrir(copia).Hoja(hoja)!.FilasOcultas.OrderBy(x => x).ToList();
        dichos = string.Join(" ", ocultos);
        var escrita = Convert.ToString(LibroCalculo.Abrir(copia).Valor(hoja, 60, 26), CultureInfo.InvariantCulture);
        Check($"y si uno cambia (el 50 se muestra) y se escribe una celda, eso sí se guarda ({dichos})", f4 is null && ocultos.SequenceEqual(new[] { 51, 52 }) && escrita == "1",
            f4 ?? string.Empty);
    }

    /// <summary>Un estilo nuevo (negrita en una celda) no cambia el de las demas, y se lee bien: ya no se leen todos otra vez.</summary>
    private static void LosEstilosNuevos(string hojas, string salida)
    {
        Console.WriteLine("[fluidez] los estilos nuevos de una macro, sin volver a leer todos");
        var copia = Path.Combine(salida, "fluidez-estilos.xlsm");
        File.Copy(Path.Combine(hojas, "6. Cadenas y Castillos.xlsm"), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        string? falla = null;
        object? dijo = null;
        const string codigo = """
            Function Probar() As String
                Dim antes As String, r As String, i As Long
                antes = Range("B2").Font.Bold & "|" & Range("B3").Font.Bold & "|" & Range("B3").Font.Size
                For i = 1 To 30
                    Cells(100 + i, 2).Font.Bold = True
                    Cells(100 + i, 2).Interior.Color = RGB(i, 100, 200)
                    Cells(100 + i, 3).Font.Size = 8 + i
                    r = r & Cells(100 + i, 3).Font.Size & ","
                Next i
                Probar = antes & "/" & Range("B2").Font.Bold & "|" & Range("B3").Font.Bold & "|" & Range("B3").Font.Size & "/" & _
                         Cells(101, 2).Font.Bold & "|" & Cells(115, 2).Interior.Color & "|" & r
            End Function
            """;
        var hilo = new Thread(() =>
        {
            try
            {
                using var v = new VentanaDePrueba();
                var host = new AnfitrionMedido(v);
                var excel = new ExcelVba(calc, fmt, ProyectoVba.Leer(copia), copia, host, "Cadenas y Castillos");
                var it = new Interprete(new[] { Analizador.Leer("Prueba", codigo, false) }, host) { Excel = excel };
                excel.Interprete = it;
                dijo = it.Correr("Probar");
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 64 * 1024 * 1024);
        hilo.Start();
        hilo.Join();
        var t = Convert.ToString(dijo, CultureInfo.InvariantCulture) ?? string.Empty;
        var partes = t.Split('/');
        var tamanos = string.Join(",", Enumerable.Range(1, 30).Select(i => (8 + i).ToString(CultureInfo.InvariantCulture))) + ",";
        Check($"las celdas de antes siguen con su estilo y las nuevas tienen el suyo ({(t.Length > 90 ? t[..90] + "…" : t)})",
            falla is null && partes.Length == 3 && partes[0] == partes[1] && partes[2] == "Verdadero|" + (15 + (100 * 256) + (200 * 65536)).ToString(CultureInfo.InvariantCulture) + "|" + tamanos,
            falla ?? t);
    }

    /// <summary>
    /// ProgresoDeMacro: lo que la App pone en la barra de estado mientras corre un boton, leido desde otro hilo (como el reloj de la
    /// ventana) sin que la macro le pida nada.
    /// </summary>
    private static void ComoVaLaMacro(string hojas, string salida)
    {
        Console.WriteLine("[fluidez] cómo va la macro (la barra de estado de la App, sin pedirle nada a la ventana)");
        PruebaTrabes.ModeloDeMuchas(60);
        var copia = Path.Combine(salida, "fluidez-progreso.xlsm");
        File.Copy(Path.Combine(hojas, LibroTrabes), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        using var ventana = new VentanaDePrueba();
        var host = new AnfitrionMedido(ventana, new VentanaDePrueba());
        var vistos = new ConcurrentQueue<(bool Corriendo, long Llamadas, long Celdas, string Texto)>();
        using var basta = new CancellationTokenSource();
        var lector = new Thread(() =>
        {
            while (!basta.IsCancellationRequested)
            {
                var p = macros.Progreso;
                vistos.Enqueue((p.Corriendo, p.LlamadasAOtroPrograma, p.CeldasEscritas, p.Texto()));
                Thread.Sleep(1);
            }
        }) { IsBackground = true };
        lector.Start();
        var r = macros.Correr(MacrosDeCadLink.LeerTodas, calc, fmt, copia, host, "ETABS");
        basta.Cancel();
        lector.Join();
        var fin = macros.Progreso;
        var corriendo = vistos.Where(v => v.Corriendo).ToList();
        Check($"LEER DE ETABS TODAS LAS TRABES: al terminar, {fin.LlamadasAOtroPrograma} llamadas a ETABS y {fin.CeldasEscritas} celdas escritas, y ya no corre",
            r.Estado == EstadoMacro.Terminada && !fin.Corriendo && fin.LlamadasAOtroPrograma > 60 * 5 && fin.CeldasEscritas >= 60 && fin.Macro == MacrosDeCadLink.LeerTodas,
            $"{r.Estado} {r.Mensaje}");
        Check($"mientras corría, otro hilo lo vio avanzar ({corriendo.Count} lecturas; «{corriendo.LastOrDefault().Texto}»)",
            corriendo.Count > 3 && corriendo.Any(v => v.Llamadas > 0) && corriendo.Any(v => v.Texto.Contains("llamadas a ETABS", StringComparison.Ordinal)),
            string.Join(" | ", corriendo.Take(3).Select(v => v.Texto)));
        Check($"a la ventana solo le llegaron los cuadros ({ventana.Pedidos}); la barra de estado de la macro se queda en el anfitrión («{host.UltimoEstado}»)",
            ventana.Pedidos == host.Cuadros.Count, ventana.Resumen());
    }

    // ------------------------------------------------------------------ el interprete solo

    /// <summary>Lo que cuesta cada cosa del interprete (un ciclo con lo que hacen PierSortKey y ExtractPierComponents).</summary>
    private static int Banco()
    {
        var codigo = string.Join("\n",
            "Option Explicit",
            "Function Clave(nm As String) As String",
            "    Dim ch As Long, c As String, numStr As String, eje As String",
            "    eje = \"Z\"",
            "    For ch = 1 To Len(nm)",
            "        c = Mid(nm, ch, 1)",
            "        If c = \"X\" Then eje = \"X\": Exit For",
            "        If c >= \"0\" And c <= \"9\" Then numStr = numStr & c",
            "    Next ch",
            "    If numStr = \"\" Then numStr = \"0\"",
            "    Clave = eje & Format(CLng(numStr), \"000\")",
            "End Function",
            "Function Vacio(ByVal n As Long) As Double",
            "    Dim i As Long, s As Double",
            "    For i = 1 To n",
            "        s = s + i",
            "    Next i",
            "    Vacio = s",
            "End Function",
            "Function Llamadas(ByVal n As Long) As Long",
            "    Dim i As Long, s As String",
            "    For i = 1 To n",
            "        s = Clave(\"M\" & (i Mod 300) & \"X\")",
            "    Next i",
            "    Llamadas = Len(s)",
            "End Function",
            "Function Arreglos(ByVal n As Long) As Double",
            "    Dim a() As Double, i As Long, s As Double",
            "    ReDim a(0 To 999)",
            "    For i = 0 To n - 1",
            "        a(i Mod 1000) = a(i Mod 1000) + i",
            "        s = s + a((i + 1) Mod 1000)",
            "    Next i",
            "    Arreglos = s",
            "End Function");
        var modulo = Analizador.Leer("Banco", codigo, false);
        var it = new Interprete(new[] { modulo }, new AnfitrionMedido(new VentanaDePrueba()));

        foreach (var (f, n) in new[] { ("Vacio", 2_000_000), ("Arreglos", 1_000_000), ("Llamadas", 200_000) })
        {
            it.Correr(f, n / 10);
            var reloj = Stopwatch.StartNew();
            var p0 = it.Pasos;
            var r = it.Correr(f, n);
            var t = reloj.Elapsed.TotalSeconds;
            Console.WriteLine($"  {f}({n:N0}): {t:0.000} s · {it.Pasos - p0:N0} instrucciones · {t * 1e9 / (it.Pasos - p0):0} ns por instrucción · {t * 1e9 / n:0} ns por vuelta ({r})");
        }

        return 0;
    }

    // ------------------------------------------------------------------ el modelo de Rev. Muros

    private static readonly string[] Combos = { "1.3 CM + 1.5 CVMAX", "1.4 CARGA MAX", "ENVOL X DIN", "ENVOL Y DIN", "CM + CVINST" };

    /// <summary>
    /// Un edificio de «niveles» pisos con «piers» muros (la mitad en X y la mitad en Y, hasta 200 por direccion como el libro),
    /// cada uno en todos los pisos: mamposteria («TABIQUE») y uno de cada diez de concreto. Las cuatro combinaciones del grupo B,
    /// la de servicio y los casos SX_DIN y SY_DIN con sus distorsiones.
    /// </summary>
    internal static void ModeloMampo(int piers, int niveles)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
        Simulador.Bloqueado = true;
        Simulador.Unidades = eUnits.Ton_m_C;
        var pisos = Enumerable.Range(0, niveles).Select(i => (Piso: i == 0 ? "PB" : "N" + i, Elevacion: 3.0 + (2.8 * i), Altura: i == 0 ? 3.0 : 2.8)).ToList();
        Simulador.Pisos.AddRange(pisos);
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MAMPO15", true, 15, "MAMPOSTERIA", "TABIQUE"));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MURO20", true, 20, "CONC250", "CONCRETO"));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));

        foreach (var c in Combos)
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, 0, new List<(eCNameType, string, double)>()));
        }

        ModeloFalsoDeFuerzas.Casos.Add(("SX_DIN", eLoadCaseType.ResponseSpectrum, 4));
        ModeloFalsoDeFuerzas.Casos.Add(("SY_DIN", eLoadCaseType.ResponseSpectrum, 4));

        foreach (var (p, i) in pisos.Select((p, i) => (p, i)))
        {
            ModeloFalsoDeDerivas.Derivas.Add(new ModeloFalsoDeDerivas.Deriva(p.Piso, "SX_DIN", "X", 0.0010 + (0.0001 * i)));
            ModeloFalsoDeDerivas.Derivas.Add(new ModeloFalsoDeDerivas.Deriva(p.Piso, "SY_DIN", "Y", 0.0012 + (0.0001 * (i % 3))));
        }

        var nx = Math.Min(200, (piers + 1) / 2);
        var ny = Math.Min(200, piers - nx);
        var n = 0;

        for (var k = 0; k < nx + ny; k++)
        {
            var enX = k < nx;
            var j = enX ? k : k - nx;
            var nombre = enX ? $"M{j + 1}X" : $"M{j + 1}Y";
            var largo = 200 + (40 * (j % 9));
            var (x0, y0) = enX ? (600.0 * (j % 10), 500.0 * (j / 10)) : (500.0 * (j / 10), 600.0 * (j % 10));
            var (x1, y1) = enX ? (x0 + largo, y0) : (x0, y0 + largo);
            var seccion = j % 10 == 9 ? "MURO20" : "MAMPO15";
            var espesor = seccion == "MURO20" ? 20.0 : 15.0;

            for (var s = 0; s < pisos.Count; s++)
            {
                n++;
                var (zb, zt) = (100 * (pisos[s].Elevacion - pisos[s].Altura), 100 * pisos[s].Elevacion);
                ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(nombre, pisos[s].Piso, enX ? 0 : 90, largo, espesor, (x0 + x1) / 2, (y0 + y1) / 2, zb, zt,
                    seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA"));
                var pt = new[] { $"P{n}a", $"P{n}b", $"P{n}c", $"P{n}d" };
                ModeloFalsoDeFuerzas.Puntos[pt[0]] = (x0, y0, zb);
                ModeloFalsoDeFuerzas.Puntos[pt[1]] = (x1, y1, zb);
                ModeloFalsoDeFuerzas.Puntos[pt[2]] = (x1, y1, zt);
                ModeloFalsoDeFuerzas.Puntos[pt[3]] = (x0, y0, zt);
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", pisos[s].Piso, seccion, nombre, "None", pt);
                var g = (6_000.0 + (2_000.0 * (pisos.Count - s))) * (1 + (0.05 * (j % 7)));

                foreach (var (lugar, f) in new[] { ("Top", 0.9), ("Bottom", 1.0) })
                {
                    void R(string c, double pp, double v2, double m3) =>
                        ModeloFalsoDeFuerzas.FuerzasDePiers.Add(new(pisos[s].Piso, nombre, c, lugar, f * pp, f * v2, 0.01 * g, 0, 0.5 * g, f * m3));

                    R(Combos[0], -1.3 * g, 0.04 * g, 9 * g);
                    R(Combos[1], -1.5 * g, 0.05 * g, 10 * g);
                    var (fx, fy) = enX ? (1.0, 0.3) : (0.3, 1.0);

                    foreach (var (c, fe) in new[] { (Combos[2], fx), (Combos[3], fy) })
                    {
                        R(c, -0.9 * g, fe * 0.5 * g, fe * 70 * g);
                        R(c, -1.1 * g, -fe * 0.52 * g, -fe * 72 * g);
                    }

                    R(Combos[4], -1.0 * g, 0.03 * g, 6 * g);
                }
            }
        }
    }

    // ------------------------------------------------------------------ celda por celda

    /// <summary>Todas las celdas con valor de todas las hojas (y los renglones ocultos) a un archivo; devuelve su huella.</summary>
    internal static string Volcar(string libro, string destino)
    {
        var calc = LibroCalculo.Abrir(libro);
        var fmt = LibroConFormato.Abrir(libro);
        var sb = new StringBuilder();

        static string T(object? v)
        {
            var t = v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

            // La fecha y la hora que escriben las macros cambian de una corrida a otra.
            return System.Text.RegularExpressions.Regex.Replace(t, @"\d{2}/\d{2}/\d{4} \d{2}:\d{2}(:\d{2})?", "(fecha)");
        }

        foreach (var info in fmt.Hojas)
        {
            var h = fmt.Hoja(info.Nombre)!;

            // Lo guardado en el archivo (lo que ve Excel al abrirlo) y lo que calcula CadLink al leerlo.
            foreach (var ((f, c), cel) in h.Celdas.OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
            {
                if (cel.Valor is not null)
                {
                    sb.Append(info.Nombre).Append('\t').Append(f).Append('\t').Append(c).Append('\t').Append(T(cel.Valor)).Append('\n');
                }
            }

            foreach (var ((f, c), v) in calc.Valores(info.Nombre, new RangoCeldas(1, 1, 1_048_576, 16_384)).OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
            {
                sb.Append(info.Nombre).Append("\tcalc\t").Append(f).Append('\t').Append(c).Append('\t').Append(T(v)).Append('\n');
            }

            sb.Append(info.Nombre).Append(info.Oculta ? "\toculta" : string.Empty).Append("\tocultos\t").Append(string.Join(",", h.FilasOcultas.OrderBy(x => x))).Append('\n');
        }

        File.WriteAllText(destino, sb.ToString());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>El renglon de VBA que corre ahora (por reflexion: la misma prueba corre contra el CadLink de antes).</summary>
    private static Func<string?> Donde(MacrosDelLibro m)
    {
        var campo = typeof(MacrosDelLibro).GetField("_interprete", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var prop = typeof(Interprete).GetProperty("Donde");
        return () =>
        {
            try
            {
                return campo?.GetValue(m) is { } it ? prop?.GetValue(it) as string : null;
            }
            catch (Exception)
            {
                return null;
            }
        };
    }

    /// <summary>MacrosDelLibro.Progreso.Texto() (por reflexion: el CadLink de antes no lo tiene).</summary>
    private static string TextoDeProgreso(MacrosDelLibro m)
    {
        var p = typeof(MacrosDelLibro).GetProperty("Progreso")?.GetValue(m);
        return p?.GetType().GetMethod("Texto")?.Invoke(p, null) as string ?? "(sin progreso)";
    }

    /// <summary>Los contadores del interprete (ContadoresDeMacro), si este CadLink los tiene.</summary>
    private static string Contadores(bool reiniciar)
    {
        var t = typeof(MacrosDelLibro).Assembly.GetType("CadLink.Memorias.Macros.ContadoresDeMacro");

        if (t is null)
        {
            return "(este CadLink no los tiene)";
        }

        t.GetProperty("Activos")?.SetValue(null, true);
        var texto = t.GetMethod("Texto")?.Invoke(null, null) as string ?? string.Empty;

        if (reiniciar)
        {
            t.GetMethod("EmpezarDeCero")?.Invoke(null, null);
        }

        return texto;
    }

    private static int Comparar(string antes, string ahora)
    {
        var distintos = 0;

        // Los archivos guardados, parte por parte: las que reescribieron los dos tienen que ser iguales byte por byte.
        foreach (var a in Directory.GetFiles(antes, "*.xls*").OrderBy(x => x))
        {
            var b = Path.Combine(ahora, Path.GetFileName(a));

            if (!File.Exists(b))
            {
                continue;
            }

            using var za = System.IO.Compression.ZipFile.OpenRead(a);
            using var zb = System.IO.Compression.ZipFile.OpenRead(b);
            var distintas = new List<string>();

            foreach (var ea in za.Entries)
            {
                var eb = zb.GetEntry(ea.FullName);

                if (eb is null)
                {
                    distintas.Add(ea.FullName + " (falta)");
                    continue;
                }

                using var sa = ea.Open();
                using var sb = eb.Open();
                using var ma = new MemoryStream();
                using var mb = new MemoryStream();
                sa.CopyTo(ma);
                sb.CopyTo(mb);

                // La fecha y la hora que escriben las macros (el encabezado de ELEM. MECA.) cambian de una corrida a otra.
                static string SinFecha(byte[] x) => System.Text.RegularExpressions.Regex.Replace(Encoding.UTF8.GetString(x), @"\d{2}/\d{2}/\d{4} \d{2}:\d{2}", "(fecha)");

                if (!ma.ToArray().AsSpan().SequenceEqual(mb.ToArray()) && (!ea.FullName.EndsWith(".xml", StringComparison.Ordinal) || SinFecha(ma.ToArray()) != SinFecha(mb.ToArray())))
                {
                    distintas.Add(ea.FullName);
                }
            }

            Console.WriteLine($"  {Path.GetFileName(a)}: {za.Entries.Count} partes, {distintas.Count} distintas" + (distintas.Count == 0 ? string.Empty : ": " + string.Join(", ", distintas.Take(12))));
        }

        foreach (var a in Directory.GetFiles(antes, "*.celdas.txt").OrderBy(x => x))
        {
            var b = Path.Combine(ahora, Path.GetFileName(a));

            if (!File.Exists(b))
            {
                Console.WriteLine($"  FALTA {Path.GetFileName(a)}");
                distintos++;
                continue;
            }

            var la = File.ReadAllLines(a);
            var lb = File.ReadAllLines(b);
            var dif = la.Except(lb).Take(5).ToList();
            var igual = la.SequenceEqual(lb);
            Console.WriteLine($"  {(igual ? "IGUAL" : "DISTINTO")} {Path.GetFileName(a)} ({la.Length} renglones)" + (igual ? string.Empty : ": " + string.Join(" / ", dif)));
            distintos += igual ? 0 : 1;
        }

        return distintos == 0 ? 0 : 1;
    }
}

/// <summary>
/// El «hilo de la ventana» de la prueba: hace lo que le piden en orden, uno a la vez, como el Dispatcher de WPF. Cuenta cuantas
/// veces se le pidio algo y cuanto tiempo seguido estuvo ocupado (mientras esta ocupado, la ventana no se pinta ni atiende el
/// raton: en WPF lo que llega con Invoke e InvokeAsync va con prioridad Normal, antes que pintar y que la entrada del usuario).
/// </summary>
internal sealed class VentanaDePrueba : IDisposable
{
    private readonly BlockingCollection<(string Tipo, Action Hacer, long Llego)> _cola = new();
    private readonly Thread _hilo;
    private readonly Stopwatch _reloj = Stopwatch.StartNew();
    private readonly ConcurrentDictionary<string, int> _porTipo = new();
    private long _libreDesde;
    private long _inicioOcupado = -1;
    private long _maxSeguido;
    private long _ocupado;

    public VentanaDePrueba()
    {
        _hilo = new Thread(() =>
        {
            foreach (var (tipo, hacer, llego) in _cola.GetConsumingEnumerable())
            {
                var t0 = _reloj.ElapsedTicks;

                // Si llego mientras se hacia lo anterior, sigue el mismo tramo ocupado.
                if (_inicioOcupado < 0 || llego > _libreDesde)
                {
                    _inicioOcupado = Math.Max(t0, llego);
                }

                hacer();
                var costo = CostoDe(tipo);
                var fin = _reloj.ElapsedTicks;

                if (costo > TimeSpan.Zero)
                {
                    // El costo en WPF de lo que se pidio (no se puede medir aqui): se cuenta, no se espera.
                    fin += (long)(costo.TotalSeconds * Stopwatch.Frequency);
                }

                _ocupado += fin - t0;
                _libreDesde = fin;
                _maxSeguido = Math.Max(_maxSeguido, fin - _inicioOcupado);
            }
        }) { IsBackground = true, Name = "ventana de prueba" };
        _hilo.Start();
    }

    /// <summary>
    /// Lo que cuesta en WPF lo que pide la macro, estimado: poner un texto en la barra de estado (TextBlock.Text, con su medida y
    /// el repintado de la barra) unos 0.3 ms; un cuadro no cuenta (es tiempo del usuario, y el cuadro atiende la ventana).
    /// </summary>
    public static TimeSpan CostoDe(string tipo) => tipo switch
    {
        "Estado" => TimeSpan.FromMilliseconds(0.3),
        "Copia" => TimeSpan.FromMilliseconds(2),
        _ => TimeSpan.Zero,
    };

    public int Pedidos => _porTipo.Values.Sum();

    public TimeSpan MaxSeguido => TimeSpan.FromSeconds((double)_maxSeguido / Stopwatch.Frequency);

    public T Invoke<T>(string tipo, Func<T> hacer)
    {
        _porTipo.AddOrUpdate(tipo, 1, (_, n) => n + 1);
        T r = default!;
        using var listo = new ManualResetEventSlim();
        _cola.Add((tipo, () =>
        {
            r = hacer();
            listo.Set();
        }, _reloj.ElapsedTicks));
        listo.Wait();
        return r;
    }

    public void InvokeAsync(string tipo, Action hacer)
    {
        _porTipo.AddOrUpdate(tipo, 1, (_, n) => n + 1);
        _cola.Add((tipo, hacer, _reloj.ElapsedTicks));
    }

    public void Terminar()
    {
        _cola.CompleteAdding();
        _hilo.Join();
    }

    public string Resumen() =>
        $"{Pedidos} pedidos ({string.Join(", ", _porTipo.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}"))}); ocupado {(double)_ocupado / Stopwatch.Frequency * 1000:0} ms en total, " +
        $"{MaxSeguido.TotalMilliseconds:0} ms seguidos como máximo";

    public void Dispose()
    {
        if (!_cola.IsAddingCompleted)
        {
            Terminar();
        }

        _cola.Dispose();
    }
}

/// <summary>
/// El anfitrion de la App (MainWindow.Macros.cs, AnfitrionDeMacros) con la ventana de prueba: lo mismo que pide la App al hilo de
/// la ventana (Dispatcher.Invoke para los cuadros, Dispatcher.InvokeAsync para la barra de estado), y ETABS por ObjetosCsi.
/// Los cuadros se contestan como el usuario que sigue adelante (Sí, Aceptar).
/// </summary>
internal sealed class AnfitrionMedido : IAnfitrionVba
{
    private readonly VentanaDePrueba _ventana;
    private readonly VentanaDePrueba? _comoAntes;

    /// <summary>«comoAntes»: otra ventana de prueba que recibe lo que le mandaba el anfitrion de antes (un InvokeAsync por barra).</summary>
    public AnfitrionMedido(VentanaDePrueba ventana, VentanaDePrueba? comoAntes = null)
    {
        _ventana = ventana;
        _comoAntes = comoAntes;
    }

    /// <summary>La ultima barra de estado de la macro (Application.StatusBar), o null: la lee el reloj de la ventana.</summary>
    public volatile string? UltimoEstado;

    public string Barra { get; set; } = string.Empty;

    public List<string> Cuadros { get; } = new();

    public List<string> Bitacora { get; } = new();

    public string BarraDeEstado { get; private set; } = string.Empty;

    public int Mensaje(string texto, int botones, string titulo)
    {
        _comoAntes?.InvokeAsync("Mensaje", () => { });
        return _ventana.Invoke("Mensaje", () =>
        {
            Cuadros.Add(texto);
            return (botones & 7) is 3 or 4 ? 6 : 1;
        });
    }

    public string? Pedir(string texto, string titulo, string porOmision)
    {
        _comoAntes?.InvokeAsync("Pedir", () => { });
        return _ventana.Invoke("Pedir", () => porOmision);
    }

    public void Estado(string? texto)
    {
        _comoAntes?.InvokeAsync("Estado", () => BarraDeEstado = "▶ " + (texto ?? "Corriendo la macro en CadLink…"));
        UltimoEstado = texto;
    }

    public void Anotar(string linea)
    {
        lock (Bitacora)
        {
            Bitacora.Add(linea);
        }
    }

    public void Esperar()
    {
    }

    public ObjetoExterno? Crear(string clase) => ObjetosCsi.Crear(clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

    public ObjetoExterno? Obtener(string? ruta, string? clase) => ObjetosCsi.Obtener(ruta, clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

    public Type? Tipo(string nombre) => ObjetosCsi.Tipo(nombre);

    public IEnumerable<Type> QuienDeclara(string miembro) => ObjetosCsi.QuienDeclara(miembro);

    public void AlTerminar() => ObjetosCsi.AlTerminarLaMacro(Anotar);

    public void NoContesto(string programa) => ObjetosCsi.NoContesto(programa);
}
