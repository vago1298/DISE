using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  CUANTO TARDA CADA COSA AL ESCRIBIR UN DATO EN LA HOJA COMO APP («dotnet run -- tiempos»)
//
//  Hace lo mismo que la ventana (MainWindow.Hojas.cs y MainWindow.CalculoCadLink.cs), con las
//  mismas llamadas de CadLink.Memorias y en el mismo orden, y mide cada paso:
//    - al abrir la hoja: leer el calculo (LibroCalculo.Abrir), el libro con su formato
//      (ArmadorMemoria.Libro), los botones, las macros, armar la app y escribir la pagina;
//    - con cada dato: escribir, la macro de la hoja (Worksheet_Change), armar la app (con el
//      recalculo; AppDeHoja.Tiempos dice cuanto tardo cada parte), la firma, y lo que se le manda a
//      la pagina (solo los valores que cambiaron, o la pagina entera si cambio lo que se ve);
//    - tras la pausa: guardar el libro y lo que la ventana hace despues (las secciones del libro,
//      volver a leer el libro, los botones y las macros, y armar otra vez), y cuanto espera un dato que
//      llega mientras se guarda.
//  Con «--como-antes», lo que hacia la ventana antes de la ronda 7 tras guardar (leer el libro otra vez en
//  su hilo, dos veces, con el recalculo de ResultadosDeCadLink); si no, lo de ahora (MainWindow.Rapidez.cs).
//  Con la variable TIEMPOS_TODO=1, el calculo como antes (LibroCalculo.SoloLoQueDepende = false: cada dato
//  vuelve a calcular todo lo que se pida).
//  Lo que la ventana hace en su propio hilo va marcado «(ventana)»: mientras eso corre, CadLink no
//  responde (no se puede escribir ni desplazar la hoja).
//
//  Lo que no se mide aqui (no hay Windows): el WebView2 (cargar la pagina o cambiar sus valores; eso
//  se mide aparte en Chromium), Excel abierto (ExcelEnVivo) y el disco del usuario.
// ============================================================================

internal static class PruebaTiempos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Ademas de la hoja que abre la ventana, las que mas se usan en los libros grandes.</summary>
    private static readonly Dictionary<string, string[]> HojasExtra = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Rev. Muros.Mampo.xlsm"] = new[] { "DATOS", "MPB", "CS-PB", "ENTREPISO" },
        ["1. ANALISIS SISMICO DINAMICO.xlsm"] = new[] { "DATOS", "ESPECTRO (ER) MOC 2015", "CORTANTE BASAL X" },
        ["2. ANALISIS DE CARGAS.xlsm"] = new[] { "ANALISIS" },
        ["COLUMNAS DE CONCRETO - NTC 2023.xlsx"] = new[] { "DIAGRAMA" },
        ["MUROS DE CONCRETO ARMADO - NTC 2023.xlsx"] = new[] { "DIAGRAMA" },
        ["Conexiones de Acero.xlsm"] = new[] { "UNION VIGA-COLUMNA", "PLACA BASE" },
    };

    /// <summary>Un dato que se escribe: la celda, el valor y que es («lista» o «número»).</summary>
    private sealed record Edicion(int Fila, int Columna, string Valor, string Que);

    /// <summary>Lo medido de una hoja: por paso, los milisegundos de cada vez (en el orden en que se anotaron).</summary>
    internal sealed class Medidas
    {
        public string Libro { get; init; } = string.Empty;

        public string Hoja { get; init; } = string.Empty;

        public List<string> Orden { get; } = new();

        public Dictionary<string, List<double>> Ms { get; } = new(StringComparer.Ordinal);

        public List<string> Notas { get; } = new();

        public int Ediciones { get; set; }

        public int PaginasEnteras { get; set; }

        public List<long> Bytes { get; } = new();

        public List<long> Formulas { get; } = new();

        public void Anotar(string paso, double ms)
        {
            if (!Ms.TryGetValue(paso, out var l))
            {
                Ms[paso] = l = new List<double>();
                Orden.Add(paso);
            }

            l.Add(ms);
        }
    }

    internal static double Mediana(IReadOnlyList<double> x)
    {
        if (x.Count == 0)
        {
            return 0;
        }

        var o = x.OrderBy(v => v).ToList();
        return o.Count % 2 == 1 ? o[o.Count / 2] : (o[o.Count / 2 - 1] + o[o.Count / 2]) / 2;
    }

    /// <summary>
    /// «dotnet run -- tiempos [LIBRO [HOJA]] [--n 10] [--sin-guardar] [--como-antes] [--salida archivo.md]
    /// [--paginas CARPETA]»: mide todos los libros de Plantillas/Hojas (o el que se diga) y escribe la tabla.
    /// Con «--paginas», deja por hoja la pagina (pagina.html) y lo que se le manda con cada dato
    /// (valores-01.json...), para medir en un navegador lo que tarda la pagina en ponerlos.
    /// </summary>
    public static int Medir(string carpetaHojas, string[] args)
    {
        var n = 10;
        var guardar = true;
        var comoAntes = false;
        string? salida = null;
        string? paginas = null;
        var sueltos = new List<string>();

        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--n" when i + 1 < args.Length:
                    n = int.Parse(args[++i], Inv);
                    break;
                case "--sin-guardar":
                    guardar = false;
                    break;
                case "--como-antes":
                    comoAntes = true;
                    break;
                case "--salida" when i + 1 < args.Length:
                    salida = args[++i];
                    break;
                case "--paginas" when i + 1 < args.Length:
                    paginas = args[++i];
                    break;
                default:
                    sueltos.Add(args[i]);
                    break;
            }
        }

        var libros = sueltos.Count > 0
            ? new List<string> { File.Exists(sueltos[0]) ? sueltos[0] : Path.Combine(carpetaHojas, sueltos[0]) }
            : Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => new FileInfo(f).Length).ToList();
        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias-tiempos");
        Directory.CreateDirectory(dir);
        var todas = new List<Medidas>();

        foreach (var ruta in libros)
        {
            var nombre = Path.GetFileName(ruta);
            var hojas = sueltos.Count > 1 ? new List<string> { sueltos[1] } : HojasDe(ruta);

            foreach (var hoja in hojas)
            {
                try
                {
                    var m = MedirHoja(ruta, hoja, n, guardar, comoAntes, dir, paginas);
                    todas.Add(m);
                    Imprimir(m);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"== {nombre} · {hoja}: NO SE PUDO MEDIR: {ex.GetType().Name}: {ex.Message}");
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        var md = Tabla(todas);
        var destino = salida ?? Path.Combine(dir, "tiempos.md");
        File.WriteAllText(destino, md, new UTF8Encoding(false));
        Console.WriteLine();
        Console.WriteLine("Tabla en " + destino);
        return 0;
    }

    /// <summary>La hoja que la ventana abre primero (la del catalogo) y, en los libros grandes, otras.</summary>
    private static List<string> HojasDe(string ruta)
    {
        var nombre = Path.GetFileName(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        var entrada = CatalogoMemoria.Hojas.FirstOrDefault(h => string.Equals(h.Archivo, nombre, StringComparison.OrdinalIgnoreCase));
        var propuestas = CatalogoMemoria.HojasPropuestas(entrada, formato.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
        var res = new List<string>();

        if (propuestas.FirstOrDefault() is { } primera)
        {
            res.Add(primera);
        }

        if (HojasExtra.TryGetValue(nombre, out var extra))
        {
            res.AddRange(extra.Where(e => formato.Hoja(e) is not null && !res.Contains(e)));
        }

        return res;
    }

    private static double Ms(Stopwatch r) => r.Elapsed.TotalMilliseconds;

    /// <summary>Como MainWindow.MacrosDe: la huella del proyecto de VBA y, la primera vez, las macros leidas.</summary>
    private static string HuellaDeMacros(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: true);

        if (zip.GetEntry("xl/vbaProject.bin") is { } e)
        {
            using var s = e.Open();
            return Convert.ToHexString(SHA256.HashData(s));
        }

        fs.Position = 0;
        return MacrosDeCadLink.AgregaModulos(fs) ? "sin proyecto de VBA" : string.Empty;
    }

    private static Medidas MedirHoja(string ruta, string hoja, int n, bool guardar, bool comoAntes, string dir, string? paginas = null)
    {
        var nombre = Path.GetFileName(ruta);
        var m = new Medidas { Libro = nombre, Hoja = hoja };
        var copia = Path.Combine(dir, nombre);
        File.Copy(ruta, copia, overwrite: true);
        File.SetAttributes(copia, File.GetAttributes(copia) & ~FileAttributes.ReadOnly);
        var armador = new ArmadorMemoria(string.Empty);
        var r = Stopwatch.StartNew();

        // ---------------------------------------------------------------- abrir la hoja

        // MotorAsync (en segundo plano).
        var calc = LibroCalculo.Abrir(copia);
        calc.SoloLoQueDepende = Environment.GetEnvironmentVariable("TIEMPOS_TODO") != "1";
        m.Anotar("abrir · leer el cálculo", Ms(r));

        // PintarAppAsync: el libro con su formato, en el hilo de la ventana.
        r.Restart();
        var formato = armador.Libro(copia, out var error) ?? throw new InvalidOperationException(error);
        m.Anotar("abrir · leer el libro con formato (ventana)", Ms(r));

        r.Restart();
        BotonesMacro.Leer(copia).TryGetValue(hoja, out var botones);
        m.Anotar("abrir · botones (ventana)", Ms(r));

        // MacrosDe (lo pide Html por los botones y el Worksheet_Change de cada dato).
        r.Restart();
        MacrosDelLibro? macros = null;

        if (HuellaDeMacros(copia).Length > 0)
        {
            using var fs = new FileStream(copia, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            macros = MacrosDelLibro.Leer(fs);
        }

        m.Anotar("abrir · macros (ventana)", Ms(r));
        var motivos = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        string? Motivo(string macro)
        {
            if (macros is null)
            {
                return "CadLink no pudo leer las macros del libro";
            }

            if (!motivos.TryGetValue(macro, out var x))
            {
                motivos[macro] = x = macros.Revisar(macro);
            }

            return x;
        }

        var antes = calc.FormulasCalculadas;
        r.Restart();
        var app = AppDeHoja.Armar(calc, formato, hoja, nombre, botones);
        m.Anotar("abrir · armar la app", Ms(r));
        m.Notas.Add($"al abrir se calcularon {calc.FormulasCalculadas - antes:N0} fórmulas de {calc.Formulas:N0}; armar: "
                    + string.Join(", ", app.Tiempos.Where(t => t.Milisegundos >= 1).Select(t => $"{t.Paso} {t.Milisegundos:0} ms")));

        var hojas = formato.Hojas.Where(h => !h.Oculta || h.Nombre == hoja).Select(h => h.Nombre).ToList();
        r.Restart();
        var firmaPagina = copia + "|" + app.Firma + "|False";
        var valoresPagina = new Dictionary<string, string>();
        GeneradorApp.Valores(app, valoresPagina);
        var html = GeneradorApp.Html(app, nombre, hojas, false, null, Motivo);
        File.WriteAllText(Path.Combine(dir, "app.html"), html, new UTF8Encoding(false));
        m.Anotar("abrir · escribir la página (ventana)", Ms(r));
        var carpetaPagina = paginas is null ? null
            : Path.Combine(paginas, string.Concat((Path.GetFileNameWithoutExtension(nombre) + " - " + hoja.Trim()).Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ' ' ? '_' : ch)));

        if (carpetaPagina is not null)
        {
            Directory.CreateDirectory(carpetaPagina);
            File.WriteAllText(Path.Combine(carpetaPagina, "pagina.html"), html, new UTF8Encoding(false));
        }
        m.Notas.Add($"la página pesa {html.Length / 1024:N0} KB; {app.Datos} datos y {app.Resultados} resultados");

        // ---------------------------------------------------------------- los datos

        var ediciones = Ediciones(app, n);
        var codigo = macros?.Fuentes.HojaPorCodigo.FirstOrDefault(kv => string.Equals(kv.Value, hoja, StringComparison.OrdinalIgnoreCase)).Key;
        var conEvento = codigo is not null && macros!.TieneEvento(codigo, "Worksheet_Change");
        var anfitrion = new PruebaMacros.AnfitrionDePrueba { Boton = 7 };

        if (ediciones.Count == 0)
        {
            m.Notas.Add("la hoja no tiene datos que se puedan cambiar");
        }

        foreach (var e in ediciones)
        {
            var total = Stopwatch.StartNew();
            r.Restart();

            if (!calc.Escribir(hoja, e.Fila, e.Columna, e.Valor, out var err))
            {
                m.Notas.Add($"no se pudo escribir {LibroConFormato.NombreColumna(e.Columna)}{e.Fila}: {err}");
                continue;
            }

            m.Anotar("dato · escribir", Ms(r));

            if (conEvento)
            {
                r.Restart();
                macros!.Evento(codigo!, "Worksheet_Change", calc, formato, copia, anfitrion, hoja, new RangoCeldas(e.Fila, e.Columna, e.Fila, e.Columna));
                m.Anotar("dato · macro de la hoja (Worksheet_Change)", Ms(r));
            }

            antes = calc.FormulasCalculadas;
            r.Restart();
            app = AppDeHoja.Armar(calc, formato, hoja, nombre, botones);
            m.Anotar("dato · armar la app", Ms(r));

            foreach (var (paso, ms) in app.Tiempos)
            {
                m.Anotar("dato · armar · " + paso, ms);
            }

            m.Formulas.Add(calc.FormulasCalculadas - antes);

            r.Restart();
            var firma = copia + "|" + app.Firma + "|False";
            m.Anotar("dato · firma (ventana)", Ms(r));

            r.Restart();

            if (firma == firmaPagina)
            {
                var nuevos = GeneradorApp.Valores(app, valoresPagina);
                m.Anotar("dato · valores para la página (ventana)", Ms(r));
                m.Bytes.Add(Encoding.UTF8.GetByteCount(nuevos));

                if (carpetaPagina is not null)
                {
                    File.WriteAllText(Path.Combine(carpetaPagina, $"valores-{m.Ediciones + 1:00}.json"), nuevos, new UTF8Encoding(false));
                }
            }
            else
            {
                firmaPagina = firma;
                valoresPagina.Clear();
                GeneradorApp.Valores(app, valoresPagina);
                html = GeneradorApp.Html(app, nombre, hojas, false, null, Motivo);
                File.WriteAllText(Path.Combine(dir, "app.html"), html, new UTF8Encoding(false));
                m.Anotar("dato · página entera (ventana)", Ms(r));
                m.Bytes.Add(Encoding.UTF8.GetByteCount(html));
                m.PaginasEnteras++;
            }

            m.Anotar("dato · total", Ms(total));
            m.Ediciones++;
        }

        if (!guardar || m.Ediciones == 0)
        {
            return m;
        }

        // ---------------------------------------------------------------- tras la pausa: guardar

        // GuardarCalculoAsync (en segundo plano, con el turno del libro).
        if (Environment.GetEnvironmentVariable("TIEMPOS_PERFIL") == "1")
        {
            r.Restart();
            calc.Recalcular();
            m.Anotar("guardar · (perfil) recalcular todo el libro", Ms(r));
        }

        r.Restart();
        calc.Guardar(copia);
        m.Anotar("guardar · guardar el libro", Ms(r));

        if (comoAntes)
        {
            // Guardado de antes: las secciones del libro (lo leia del archivo) y olvidar el libro leido.
            r.Restart();
            SeccionesDelLibro.Leer(LibroConFormato.Abrir(copia));
            m.Anotar("guardar · secciones del libro (ventana)", Ms(r));
            armador.Olvidar(copia);

            // El siguiente PintarAppAsync (el reloj de 1.5 s): el libro con formato otra vez, los botones
            // (cambio la fecha) y la app.
            r.Restart();
            formato = armador.Libro(copia, out error) ?? throw new InvalidOperationException(error);
            m.Anotar("guardar · volver a leer el libro (ventana)", Ms(r));

            r.Restart();
            BotonesMacro.Leer(copia).TryGetValue(hoja, out botones);
            m.Anotar("guardar · botones (ventana)", Ms(r));
        }
        else
        {
            // Lo de ahora (MainWindow.Rapidez.cs, LeerLoGuardado): en segundo plano y sin el turno (un dato no lo
            // espera), lo guardado se lee una vez y, la primera vez, las secciones del libro en otra lectura...
            r.Restart();
            var fi = new FileInfo(copia);
            var sello = (fi.LastWriteTimeUtc, fi.Length);
            var leido = ArmadorMemoria.LeerGuardadoPorCadLink(copia) ?? throw new InvalidOperationException("no se pudo leer lo guardado");
            var otra = LibroConFormato.Abrir(copia);
            var secciones = SeccionesDelLibro.Leer(otra);
            var conTabla = secciones.Count > 0 || SeccionesDelLibro.TieneLaTabla(otra);
            m.Anotar("guardar · leer lo guardado (fondo, sin el turno; la 1.ª vez con las secciones)", Ms(r));
            m.Notas.Add(conTabla ? $"trae la tabla de secciones ({secciones.Count} secciones): se revisa en cada guardado" : "no trae la tabla de secciones: no se vuelve a buscar");

            // ...y en la ventana solo se pone en las caches.
            r.Restart();
            armador.Recordar(copia, leido, sello.LastWriteTimeUtc, sello.Length);
            m.Anotar("guardar · caches (ventana)", Ms(r));

            // El siguiente PintarAppAsync: el libro sale de la cache (en segundo plano) y los botones tambien.
            r.Restart();
            formato = armador.Libro(copia, out error) ?? throw new InvalidOperationException(error);
            m.Anotar("guardar · el libro de la cache (fondo)", Ms(r));
        }

        r.Restart();
        HuellaDeMacros(copia);
        m.Anotar("guardar · macros (ventana)", Ms(r));

        r.Restart();
        app = AppDeHoja.Armar(calc, formato, hoja, nombre, botones);
        m.Anotar("guardar · armar la app", Ms(r));

        r.Restart();
        var firma2 = copia + "|" + app.Firma + "|False";

        if (firma2 == firmaPagina)
        {
            GeneradorApp.Valores(app, valoresPagina);
        }
        else
        {
            valoresPagina.Clear();
            GeneradorApp.Valores(app, valoresPagina);
            GeneradorApp.Html(app, nombre, hojas, false, null, Motivo);
            m.Notas.Add("después de guardar se escribió la página entera");
        }

        m.Anotar("guardar · firma y valores (ventana)", Ms(r));

        // Un dato que llega mientras se guarda: antes esperaba a que terminara el guardado; ahora lo cancela
        // (entre formula y formula, o entre hoja y hoja) y espera solo a eso. Se escriben los mismos datos
        // otra vez (hay que volver a calcular y guardar) y se cancela a los 20 ms de empezar.
        if (!comoAntes && ediciones.Count > 0)
        {
            foreach (var e in ediciones.Take(3))
            {
                calc.Escribir(hoja, e.Fila, e.Columna, e.Valor == "0" ? "1" : "0", out _);
            }

            using var cancelar = new CancellationTokenSource();
            var turno = new SemaphoreSlim(1, 1);
            var guardando = Task.Run(() =>
            {
                turno.Wait();

                try
                {
                    calc.Guardar(copia, null, cancelar.Token);
                    return "terminó";
                }
                catch (OperationCanceledException)
                {
                    return "se canceló";
                }
                finally
                {
                    turno.Release();
                }
            });
            Thread.Sleep(20);
            r.Restart();
            cancelar.Cancel();
            turno.Wait();
            m.Anotar("guardar · un dato que llega a media guardada espera", Ms(r));
            turno.Release();
            m.Notas.Add($"el guardado que se cortó a los 20 ms {guardando.Result}");
        }

        return m;
    }

    /// <summary>
    /// Los datos que se escriben: primero los que mueven mas resultados de la hoja (los tipicos: el
    /// claro, la carga, f'c), luego otros al azar (siempre los mismos); numeros un 10 % mas (enteros,
    /// uno mas) y en las listas la opcion siguiente.
    /// </summary>
    private static List<Edicion> Ediciones(AppDeHoja app, int n)
    {
        var datos = app.Celdas.Where(c => c.EsDato && Otro(c, 0) is not null).ToList();

        if (datos.Count == 0)
        {
            return new List<Edicion>();
        }

        var deQuien = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (id, precedentes) in app.Explicacion.Precedentes)
        {
            foreach (var p in precedentes)
            {
                if (!deQuien.TryGetValue(p, out var l))
                {
                    deQuien[p] = l = new List<string>();
                }

                l.Add(id);
            }
        }

        int Mueve(CampoApp c)
        {
            var vistos = new HashSet<string>(StringComparer.Ordinal);
            var pila = new Stack<string>();
            pila.Push(ExplicacionDeHoja.Id(c.Fila, c.Columna));

            while (pila.Count > 0)
            {
                if (!deQuien.TryGetValue(pila.Pop(), out var l))
                {
                    continue;
                }

                foreach (var x in l.Where(vistos.Add))
                {
                    pila.Push(x);
                }
            }

            return vistos.Count;
        }

        var porImportancia = datos.Select(c => (Campo: c, Mueve: Mueve(c))).OrderByDescending(x => x.Mueve).ThenBy(x => x.Campo.Fila).ThenBy(x => x.Campo.Columna).ToList();
        var elegidos = porImportancia.Take((n + 1) / 2).Select(x => x.Campo).ToList();
        var azar = new Random(1234);
        var resto = porImportancia.Skip(elegidos.Count).Select(x => x.Campo).OrderBy(_ => azar.Next()).ToList();
        elegidos.AddRange(resto.Take(n - elegidos.Count));
        var res = new List<Edicion>();

        for (var i = 0; res.Count < n && i < n * 3; i++)
        {
            var c = elegidos[i % elegidos.Count];
            var vuelta = i / elegidos.Count;

            if (Otro(c, vuelta) is { } v)
            {
                res.Add(new Edicion(c.Fila, c.Columna, v, c.Opciones is null ? "número" : "lista"));
            }
        }

        return res;
    }

    /// <summary>Otro valor para un dato: la opcion siguiente de su lista, o el numero un 10 % mas (enteros: uno mas).</summary>
    private static string? Otro(CampoApp c, int vuelta)
    {
        if (c.Opciones is { Count: >= 2 } op)
        {
            var i = op.ToList().FindIndex(o => string.Equals(o, c.Crudo, StringComparison.OrdinalIgnoreCase));
            return op[(i + 1 + vuelta) % op.Count];
        }

        if (c.Crudo.StartsWith('=') || !double.TryParse(c.Crudo, NumberStyles.Float, Inv, out var d))
        {
            return null;
        }

        if (d == Math.Floor(d) && Math.Abs(d) < 1000)
        {
            return (d + 1 + vuelta).ToString(Inv);
        }

        return Math.Round(d * (1.1 + 0.05 * vuelta), 6).ToString("R", Inv);
    }

    private static void Imprimir(Medidas m)
    {
        Console.WriteLine($"== {m.Libro} · {m.Hoja}: {m.Ediciones} datos · {m.PaginasEnteras} con la página entera · " +
                          $"fórmulas recalculadas por dato (mediana) {Mediana(m.Formulas.Select(x => (double)x).ToList()):N0} · " +
                          $"enviado a la página (mediana) {Mediana(m.Bytes.Select(x => (double)x).ToList()) / 1024:0.0} KB");

        foreach (var paso in m.Orden)
        {
            var l = m.Ms[paso];
            Console.WriteLine(l.Count == 1
                ? $"     {paso,-58} {l[0],9:0.0} ms"
                : $"     {paso,-58} {Mediana(l),9:0.0} ms (peor {l.Max(),8:0.0})");
        }

        foreach (var nota in m.Notas)
        {
            Console.WriteLine("     · " + nota);
        }
    }

    /// <summary>La tabla para el reporte: una fila por hoja, con la mediana y el peor de cada paso.</summary>
    internal static string Tabla(IReadOnlyList<Medidas> todas)
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Libro · hoja | Abrir (ms) | Dato: total (mediana / peor) | escribir | macro | armar | de ello recalcular | firma + valores (ventana) | Páginas enteras | Fórmulas por dato | Guardar | Tras guardar (ventana) | Dato a media guardada |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");

        foreach (var m in todas)
        {
            string MP(string paso) => m.Ms.TryGetValue(paso, out var l) ? $"{Mediana(l):0} / {l.Max():0}" : "–";
            var abrir = m.Ms.Where(kv => kv.Key.StartsWith("abrir", StringComparison.Ordinal)).Sum(kv => kv.Value.Sum());
            var ventana = new List<double>();

            for (var i = 0; i < m.Ediciones; i++)
            {
                var x = 0.0;

                foreach (var paso in new[] { "dato · firma (ventana)", "dato · valores para la página (ventana)", "dato · página entera (ventana)" })
                {
                    if (m.Ms.TryGetValue(paso, out var l) && i < l.Count)
                    {
                        x += l[i];
                    }
                }

                ventana.Add(x);
            }

            var trasGuardar = m.Ms.Where(kv => kv.Key.StartsWith("guardar", StringComparison.Ordinal) && kv.Key.Contains("(ventana)")).Sum(kv => kv.Value.Sum());
            var guardar = m.Ms.TryGetValue("guardar · guardar el libro", out var g) ? g[0] : 0;
            sb.Append("| ").Append(m.Libro.Replace(".xlsm", string.Empty).Replace(".xlsx", string.Empty)).Append(" · ").Append(m.Hoja.Trim())
              .Append(" | ").Append(abrir.ToString("0", Inv))
              .Append(" | ").Append(MP("dato · total"))
              .Append(" | ").Append(MP("dato · escribir"))
              .Append(" | ").Append(MP("dato · macro de la hoja (Worksheet_Change)"))
              .Append(" | ").Append(MP("dato · armar la app"))
              .Append(" | ").Append(MP("dato · armar · recalcular"))
              .Append(" | ").Append(ventana.Count == 0 ? "–" : $"{Mediana(ventana):0} / {ventana.Max():0}")
              .Append(" | ").Append(m.PaginasEnteras.ToString(Inv)).Append(" de ").Append(m.Ediciones.ToString(Inv))
              .Append(" | ").Append(m.Formulas.Count == 0 ? "–" : Mediana(m.Formulas.Select(x => (double)x).ToList()).ToString("N0", Inv))
              .Append(" | ").Append(guardar == 0 ? "–" : guardar.ToString("0", Inv))
              .Append(" | ").Append(trasGuardar == 0 ? "–" : trasGuardar.ToString("0", Inv))
              .Append(" | ").Append(m.Ms.TryGetValue("guardar · un dato que llega a media guardada espera", out var espera) ? espera[0].ToString("0", Inv) : "–")
              .AppendLine(" |");
        }

        return sb.ToString();
    }
}
