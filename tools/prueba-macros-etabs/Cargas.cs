using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  «SINCRONIZAR CON ETABS» DEL LIBRO 2. ANALISIS DE CARGAS, CORRIDO POR CADLINK CONTRA EL ETABS DE PRUEBA
//
//  Lo que pidio el usuario: «corrige esta parte de cargas porque se queda congelado ahi» (en el cuadro
//  «Sincronizar con ETABS»: «Se crearán 1 y se actualizarán 4 Load Sets… ¿Continuar?»). La macro del libro
//  (ModLoadSetsETABS.SincronizarETABS), sin tocarla, en el interprete de CadLink, con la tabla «Shell
//  Uniform Load Sets» del ETABS de prueba (EtabsFalso/Cargas.cs):
//    1. la sincronizacion completa con «Aceptar»: crea el Load Set que no existe, cambia los diferentes,
//       deja los iguales y los que no se usan; trae a CARGAS el que solo esta en ETABS (con su bloque de
//       ANALISIS bien puesto: la columna «blq» de CARGAS) y al final todos los usos marcados dicen IGUAL;
//    2. «Cancelar»: ETABS queda como estaba;
//    3. el modelo bloqueado (analizado): «Sí» lo desbloquea y sincroniza; «No» no toca nada; y si ETABS no
//       lo deja desbloquear, el cuadro de la macro dice lo que contesto ETABS;
//    4. ETABS que tarda: la barra de estado lo dice y la macro termina;
//    5. ETABS que no contesta (un cuadro suyo abierto detras de CadLink): CadLink pregunta si seguir
//       esperando; «Sí» y ETABS contesta despues: termina; «No»: la macro se detiene enseguida, sin pedirle
//       sus unidades al terminar (y, con un anfitrion que no avisa, aunque ETABS tampoco conteste al
//       regresarselas); «Detener macro» deja de esperar, tambien sin los 10 s de las unidades;
//    6. las macros del libro guardado son las mismas (xl/vbaProject.bin igual);
//    7. la base de materiales en los bloques que limpian las macros (ResetBloque, al traer un Load Set de ETABS
//       y en «NUEVO LOAD SET EXCEL»): CadLink pone al dia sus formulas al terminar la macro y un material de
//       la base pesa lo que debe (CadLink.Memorias/Proyecto/BaseDeMateriales.cs).
//  Lo que de verdad pasaba en la PC del usuario no se puede ver aqui (no hay ETABS): ver
//  _tmp/hojas_sd/cargas.md y el encabezado de CadLink.Memorias/Macros/EsperaDeOtroPrograma.cs.
// ============================================================================

internal static class PruebaCargas
{
    private const string Libro = "2. ANALISIS DE CARGAS.xlsm";
    private const string Car = "CARGAS";

    // Los usos marcados de la plantilla (● en USAR, LOSA MACIZA): su renglon de CARGAS.
    private static readonly (string Uso, int Fila)[] Marcados =
    {
        ("Escaleras", 9), ("Azotea", 11), ("Azotea con tinaco", 13), ("Pasillo", 19), ("Aulas", 33),
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        var (aviso, pregunta, alTerminar) = (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta, ObjetosCsi.EsperaAlTerminar);

        try
        {
            LaSincronizacion(plantilla, salida);
            ElCancelar(plantilla, salida);
            ElModeloBloqueado(plantilla, salida);
            EtabsTarda(plantilla, salida);
            EtabsNoContesta(plantilla, salida);
            ElBotonDetener(plantilla, salida);
            LaBaseEnLosBloquesDeLasMacros(plantilla, salida);
        }
        finally
        {
            (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta, ObjetosCsi.EsperaAlTerminar) = (aviso, pregunta, alTerminar);
            ModeloFalsoDeCargas.NoContesta?.Set();
            Simulador.Reiniciar();
        }
    }

    // ------------------------------------------------------------------ el modelo de prueba

    /// <summary>Lo que dice la plantilla de cada uso (kgf/m²): CM ETABS (J), Wm (H) y Wa (G).</summary>
    private static Dictionary<string, (double Cm, double Wm, double Wa)> DeLaHoja(string plantilla)
    {
        var calc = LibroCalculo.Abrir(plantilla);
        var r = new Dictionary<string, (double, double, double)>(StringComparer.OrdinalIgnoreCase);

        foreach (var (uso, fila) in Marcados.Append(("Bodega", 18)))
        {
            r[uso] = (N(calc.Valor(Car, fila, 10)), N(calc.Valor(Car, fila, 8)), N(calc.Valor(Car, fila, 7)));
        }

        return r;
    }

    /// <summary>
    /// ETABS en t-m (las unidades del usuario), sin analizar, con los patrones del libro y estos Load Sets:
    /// Escaleras y Azotea con tinaco iguales a la hoja; Azotea con otra carga muerta; Pasillo sin VIVAINST;
    /// Bodega (no se usa) con otros valores; «Cocina» solo en ETABS; Aulas no esta.
    /// </summary>
    private static Dictionary<string, (double Cm, double Wm, double Wa)> Modelo(string plantilla)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeCargas.Activo = true;
        Simulador.Unidades = eUnits.Ton_m_C;
        ModeloFalsoDeFuerzas.Patrones.AddRange(new[]
        {
            ("Dead", eLoadPatternType.Dead), ("PERMANENTE", eLoadPatternType.SuperDead), ("VIVAMAX", eLoadPatternType.Live), ("VIVAINST", eLoadPatternType.Live),
        });

        var h = DeLaHoja(plantilla);
        void Set(string uso, double cm, double wm, double wa)
        {
            foreach (var (p, v) in new[] { ("PERMANENTE", cm), ("VIVAMAX", wm), ("VIVAINST", wa) })
            {
                if (v > 0)
                {
                    ModeloFalsoDeCargas.LoadSets.Add((uso, p, v));
                }
            }
        }

        Set("Escaleras", h["Escaleras"].Cm, h["Escaleras"].Wm, h["Escaleras"].Wa);
        Set("Azotea", h["Azotea"].Cm + 110, h["Azotea"].Wm, h["Azotea"].Wa);
        Set("Azotea con tinaco", h["Azotea con tinaco"].Cm, h["Azotea con tinaco"].Wm, h["Azotea con tinaco"].Wa);
        Set("Pasillo", h["Pasillo"].Cm, h["Pasillo"].Wm, 0);
        Set("Bodega", 999, 888, 777);
        Set("Cocina", 120, 190, 100);
        return h;
    }

    private sealed record Corrida(ResultadoMacro R, AnfitrionDeCargas Host, LibroCalculo Calc, string Copia, MacrosDelLibro Macros);

    private static Corrida Correr(string plantilla, string salida, string nombre, AnfitrionDeCargas host, string macro = "SincronizarETABS",
        CancellationToken detener = default)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var r = macros.Correr(macro, calc, fmt, copia, host, Car, null, detener);
        return new Corrida(r, host, calc, copia, macros);
    }

    private static double N(object? v) => v switch
    {
        double d => d,
        int i => i,
        string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) => x,
        _ => 0,
    };

    private static string T(object? v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>Los Load Sets de ETABS de un uso: patron → valor (kgf/m²).</summary>
    private static Dictionary<string, double> EnEtabs(string uso) =>
        ModeloFalsoDeCargas.LoadSets.Where(s => s.Set == uso).GroupBy(s => s.Patron).ToDictionary(g => g.Key, g => g.Sum(s => s.Valor));

    private static bool Cerca(double a, double b) => Math.Abs(a - b) < 0.01;

    private static string Huella(string libro)
    {
        using var z = ZipFile.OpenRead(libro);
        using var s = z.GetEntry("xl/vbaProject.bin")!.Open();
        return Convert.ToHexString(SHA256.HashData(s));
    }

    // ------------------------------------------------------------------ 1. la sincronizacion completa

    private static void LaSincronizacion(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS, con «Aceptar»");
        var macros = MacrosDelLibro.Leer(plantilla);

        foreach (var m in new[] { "SincronizarETABS", "CompararETABS", "AsignarLoadSet", "NuevoLoadSetExcel" })
        {
            Check($"CadLink corre completa «{m}» (MacrosDelLibro.Revisar)", macros.Revisar(m) is null, macros.Revisar(m) ?? string.Empty);
        }

        var hoja = Modelo(plantilla);
        var bodega = EnEtabs("Bodega");
        var c = Correr(plantilla, salida, "cargas-sincronizar.xlsm", new AnfitrionDeCargas());
        var cuadros = c.Host.Cuadros.Select(x => x.Texto).ToList();
        var todo = string.Join(" | ", cuadros).Replace("\r\n", " / ");
        Check($"la macro terminó ({c.R.Estado}, {c.R.Pasos} instrucciones, {c.R.Tiempo.TotalSeconds:0.00} s)", c.R.Estado == EstadoMacro.Terminada, $"{c.R.Mensaje} en {c.R.Donde}");

        var importados = cuadros.FirstOrDefault(x => x.StartsWith("Load Sets que solo existían en ETABS", StringComparison.Ordinal)) ?? string.Empty;
        Check("primero dice que trajo a CARGAS el Load Set que solo estaba en ETABS («Cocina»)", importados.Contains("Cocina"), todo);

        var pregunta = c.Host.Cuadros.FirstOrDefault(x => x.Titulo == "Sincronizar con ETABS" && (x.Botones & 7) == 1);
        var p = (pregunta.Texto ?? string.Empty).Replace("\r\n", " / ");
        Check($"el cuadro de la captura del usuario, con Aceptar y Cancelar: «{(p.Length > 70 ? p[..70] + "…" : p)}»",
            p.StartsWith("Se crearán 1 y se actualizarán 2 Load Sets (2 ya están iguales).", StringComparison.Ordinal) && p.Contains("Nuevos: /   Aulas")
            && p.Contains("Los demás Load Sets del modelo no se tocan. ¿Continuar?"), p);
        Check("cambian Azotea (otra carga muerta) y Pasillo (sin VIVAINST); Escaleras y Azotea con tinaco no, porque son iguales",
            p.Contains("Cambian: /   Azotea /   Pasillo") && !p.Contains("Escaleras") && !p.Contains("Azotea con tinaco"), p);

        foreach (var (uso, _) in Marcados)
        {
            var e = EnEtabs(uso);
            var (cm, wm, wa) = hoja[uso];
            var ok = Cerca(e.GetValueOrDefault("PERMANENTE"), cm) && Cerca(e.GetValueOrDefault("VIVAMAX"), wm) && Cerca(e.GetValueOrDefault("VIVAINST"), wa);
            Check($"ETABS tiene «{uso}» como la hoja: PERMANENTE {e.GetValueOrDefault("PERMANENTE"):0.##}, VIVAMAX {e.GetValueOrDefault("VIVAMAX"):0.##}, " +
                  $"VIVAINST {e.GetValueOrDefault("VIVAINST"):0.##} kgf/m²", ok, $"la hoja: {cm:0.##}, {wm:0.##}, {wa:0.##}");
        }

        Check("«Bodega» (en CARGAS, sin marcar) y «Cocina» (solo en ETABS) se quedaron como estaban en ETABS",
            EnEtabs("Bodega").OrderBy(k => k.Key).SequenceEqual(bodega.OrderBy(k => k.Key)) && Cerca(EnEtabs("Cocina").GetValueOrDefault("PERMANENTE"), 120)
            && Cerca(EnEtabs("Cocina").GetValueOrDefault("VIVAMAX"), 190), string.Join(", ", ModeloFalsoDeCargas.LoadSets));
        Check("una sola tabla aplicada (SetTableForEditingArray y ApplyEditedTables) y luego leída otra vez para confirmar",
            ModeloFalsoDeCargas.Aplicadas == 1 && ModeloFalsoDeCargas.Llamadas.SkipWhile(l => l != "ApplyEditedTables").Skip(1).Contains("GetTableForEditingArray"),
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));

        // CARGAS: «Cocina» en el primer renglon libre (31, fila 39) con su bloque de ANALISIS, y todos IGUAL.
        string K(int fila) => T(c.Calc.Valor(Car, fila, 11));
        Check($"«Cocina» quedó en CARGAS en el renglón 31 (fila 39), marcado, con Wa {T(c.Calc.Valor(Car, 39, 7))} y Wm {T(c.Calc.Valor(Car, 39, 8))}",
            T(c.Calc.Valor(Car, 39, 5)) == "Cocina" && T(c.Calc.Valor(Car, 39, 3)) == "●" && Cerca(N(c.Calc.Valor(Car, 39, 7)), 100) && Cerca(N(c.Calc.Valor(Car, 39, 8)), 190));
        Check($"y su carga muerta en su bloque de ANALISIS (el 31: B451): CM total {T(c.Calc.Valor(Car, 39, 9))}, CM ETABS {T(c.Calc.Valor(Car, 39, 10))} kgf/m²",
            Cerca(N(c.Calc.Valor(Car, 39, 9)), 120) && Cerca(N(c.Calc.Valor(Car, 39, 10)), 120)
            && T(c.Calc.Valor("ANALISIS", 453, 2)).Contains("importada de ETABS") && T(c.Calc.Valor("ANALISIS", 463, 2)) == "Σ carga muerta =",
            $"ANALISIS B453 = {T(c.Calc.Valor("ANALISIS", 453, 2))}, B463 = {T(c.Calc.Valor("ANALISIS", 463, 2))}, F463 = {T(c.Calc.Valor("ANALISIS", 463, 6))}");
        var estados = Marcados.Select(m => m.Fila).Append(39).Select(f => $"{T(c.Calc.Valor(Car, f, 5))} {K(f)}").ToList();
        Check($"al final, los 6 usos marcados dicen IGUAL en «Estado en ETABS»: {string.Join(", ", estados)}", estados.All(e => e.EndsWith(" IGUAL", StringComparison.Ordinal)));
        var listo = cuadros.LastOrDefault() ?? string.Empty;
        Check("y el último cuadro: «Listo.» con 6 iguales", listo.StartsWith("Listo.", StringComparison.Ordinal) && listo.Contains("Iguales: 6") && listo.Contains("Diferentes: 0"),
            listo.Replace("\r\n", " / "));
        Check("ETABS quedó en las unidades del usuario (t, m) y la hoja ETABS dice lo que se leyó al final",
            Simulador.Unidades == eUnits.Ton_m_C && T(c.Calc.Valor("ETABS", 2, 2)).StartsWith("Leído de ETABS:", StringComparison.Ordinal)
            && T(c.Calc.Valor("ETABS", 2, 2)).Contains($"{ModeloFalsoDeCargas.LoadSets.Count} renglones"), $"{Simulador.Unidades} · {T(c.Calc.Valor("ETABS", 2, 2))}");
        Check("ningún aviso de «ETABS no contesta» (contestó enseguida)", !c.Host.Estados.Any(e => e.Contains("no contesta", StringComparison.Ordinal)), string.Join(" | ", c.Host.Estados));

        c.Calc.Guardar(c.Copia);
        Check("el libro guardado tiene el mismo xl/vbaProject.bin que la plantilla (las macros intactas)", Huella(c.Copia) == Huella(plantilla));
    }

    // ------------------------------------------------------------------ 2. «Cancelar»

    private static void ElCancelar(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS, con «Cancelar»");
        Modelo(plantilla);
        var antes = ModeloFalsoDeCargas.LoadSets.ToList();
        var c = Correr(plantilla, salida, "cargas-cancelar.xlsm", new AnfitrionDeCargas { Sincronizar = 2 });
        Check($"la macro terminó ({c.R.Estado})", c.R.Estado == EstadoMacro.Terminada, $"{c.R.Mensaje} en {c.R.Donde}");
        Check("con «Cancelar» ETABS quedó como estaba: los mismos Load Sets, sin tabla editada ni aplicada",
            ModeloFalsoDeCargas.LoadSets.SequenceEqual(antes) && ModeloFalsoDeCargas.Aplicadas == 0
            && !ModeloFalsoDeCargas.Llamadas.Any(l => l.StartsWith("SetTableForEditingArray", StringComparison.Ordinal)),
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));
        Check("y en sus unidades (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());
    }

    // ------------------------------------------------------------------ 3. el modelo bloqueado

    private static void ElModeloBloqueado(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS con el modelo bloqueado (analizado)");
        Modelo(plantilla);
        Simulador.Bloqueado = true;
        var c = Correr(plantilla, salida, "cargas-bloqueado-si.xlsm", new AnfitrionDeCargas { Desbloquear = 6 });
        var pregunta = c.Host.Cuadros.FirstOrDefault(x => x.Texto.StartsWith("El modelo está analizado", StringComparison.Ordinal));
        Check("pregunta antes de desbloquear («El modelo está analizado. ETABS lo desbloquea y borra los resultados.»)", pregunta.Texto is not null,
            string.Join(" | ", c.Host.Cuadros.Select(x => x.Texto)));
        Check("con «Sí» lo desbloquea y sincroniza (Aulas ya está en ETABS)", !Simulador.Bloqueado && ModeloFalsoDeCargas.Aplicadas == 1 && EnEtabs("Aulas").Count > 0,
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));

        Modelo(plantilla);
        Simulador.Bloqueado = true;
        var antes = ModeloFalsoDeCargas.LoadSets.ToList();
        c = Correr(plantilla, salida, "cargas-bloqueado-no.xlsm", new AnfitrionDeCargas { Desbloquear = 7 });
        Check("con «No» no toca nada: el modelo sigue bloqueado, con sus resultados y sus Load Sets, en sus unidades",
            c.R.Estado == EstadoMacro.Terminada && Simulador.Bloqueado && ModeloFalsoDeCargas.LoadSets.SequenceEqual(antes) && Simulador.Unidades == eUnits.Ton_m_C,
            $"{c.R.Estado} {Simulador.Bloqueado} {Simulador.Unidades}");

        // ETABS que no deja desbloquear el modelo (por ejemplo, corriendo el análisis): la tabla no entra y la macro lo dice.
        Modelo(plantilla);
        Simulador.Bloqueado = true;
        ModeloFalsoDeCargas.NoSeDesbloquea = true;
        antes = ModeloFalsoDeCargas.LoadSets.ToList();
        c = Correr(plantilla, salida, "cargas-no-desbloquea.xlsm", new AnfitrionDeCargas { Desbloquear = 6 });
        var error = c.Host.Cuadros.Select(x => x.Texto).FirstOrDefault(t => t.StartsWith("ETABS reportó errores", StringComparison.Ordinal)) ?? string.Empty;
        Check($"si ETABS no lo deja desbloquear, el cuadro de la macro dice lo que contestó ETABS: «{error.Replace("\r\n", " / ")}»",
            error.Contains("locked", StringComparison.OrdinalIgnoreCase) && ModeloFalsoDeCargas.LoadSets.SequenceEqual(antes) && Simulador.Unidades == eUnits.Ton_m_C,
            string.Join(" | ", c.Host.Cuadros.Select(x => x.Texto)));
    }

    // ------------------------------------------------------------------ 4. ETABS que tarda

    private static void EtabsTarda(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS con un ETABS que tarda 1.5 s en aplicar la tabla (aviso a los 0.3 s)");
        Modelo(plantilla);
        (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta) = (TimeSpan.FromSeconds(0.3), TimeSpan.FromSeconds(20));
        ModeloFalsoDeCargas.Demora = TimeSpan.FromSeconds(1.5);
        var c = Correr(plantilla, salida, "cargas-tarda.xlsm", new AnfitrionDeCargas());
        var espera = c.Host.Estados.FirstOrDefault(e => e.StartsWith("ETABS no contesta desde hace", StringComparison.Ordinal)) ?? string.Empty;
        Check($"la barra de estado dice que ETABS no contesta y qué se le pidió: «{espera}»",
            espera.Contains("DatabaseTables.ApplyEditedTables, aplicar las tablas editadas") && espera.Contains("«Detener macro»"), string.Join(" | ", c.Host.Estados));
        Check("cuenta los segundos (un aviso por segundo) y al contestar vuelve a la de siempre",
            c.Host.Estados.Count(e => e.StartsWith("ETABS no contesta", StringComparison.Ordinal)) >= 2
            && c.Host.Estados.SkipWhile(e => !e.StartsWith("ETABS no contesta", StringComparison.Ordinal)).Contains("(la de siempre)"), string.Join(" | ", c.Host.Estados));
        Check($"la macro terminó igual ({c.R.Estado}, {c.R.Tiempo.TotalSeconds:0.0} s), sin preguntar, y la bitácora dice cuánto tardó ETABS",
            c.R.Estado == EstadoMacro.Terminada && ModeloFalsoDeCargas.Aplicadas == 1 && !c.Host.Cuadros.Any(x => x.Titulo.Contains("no contesta"))
            && c.Host.Anoto(b => b.StartsWith("ETABS tardó", StringComparison.Ordinal) && b.Contains("ApplyEditedTables")), c.Host.LaBitacora());
    }

    // ------------------------------------------------------------------ 5. ETABS que no contesta

    private static void EtabsNoContesta(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS con un ETABS que no contesta al aplicar la tabla (un cuadro suyo abierto)");
        (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta, ObjetosCsi.EsperaAlTerminar) = (TimeSpan.FromSeconds(0.2), TimeSpan.FromSeconds(0.6), TimeSpan.FromSeconds(0.5));

        // «Sí, seguir esperando», y el usuario contesta el cuadro de ETABS: la macro sigue y termina.
        Modelo(plantilla);
        var suelta = new ManualResetEventSlim(false);
        ModeloFalsoDeCargas.NoContesta = suelta;
        var host = new AnfitrionDeCargas
        {
            NoContesta = () =>
            {
                suelta.Set();
                return 6;
            },
        };
        var c = Correr(plantilla, salida, "cargas-no-contesta-si.xlsm", host);
        var q = host.Cuadros.FirstOrDefault(x => x.Titulo == "ETABS no contesta · CadLink");
        Check("a los 0.6 s CadLink pregunta si seguir esperando, con Sí y No, y dice qué se le pidió y por qué puede ser",
            q.Texto is { } tq && (q.Botones & 7) == 4 && tq.StartsWith("ETABS no contesta desde hace", StringComparison.Ordinal)
            && tq.Contains("DatabaseTables.ApplyEditedTables, aplicar las tablas editadas") && tq.Contains("cuadro abierto") && tq.Contains("¿Seguir esperando?"),
            q.Texto ?? string.Join(" | ", host.Cuadros.Select(x => x.Titulo)));
        Check($"con «Sí» sigue esperando; ETABS contesta y la macro termina como siempre ({c.R.Estado}, «{host.Cuadros.Last().Texto.Split('\r')[0]}»)",
            c.R.Estado == EstadoMacro.Terminada && ModeloFalsoDeCargas.Aplicadas == 1 && host.Cuadros.Last().Texto.StartsWith("Listo.", StringComparison.Ordinal),
            $"{c.R.Mensaje} en {c.R.Donde}");

        // «No»: la macro se detiene enseguida, aunque ETABS siga sin contestar. Al terminar no se le piden sus unidades
        // (IAnfitrionVba.NoContesto): con los 10 s de siempre para eso (EsperaAlTerminar), la macro no los espera.
        Modelo(plantilla);
        ObjetosCsi.EsperaAlTerminar = TimeSpan.FromSeconds(10);
        suelta = new ManualResetEventSlim(false);
        ModeloFalsoDeCargas.NoContesta = suelta;
        host = new AnfitrionDeCargas { NoContesta = () => 7 };
        var reloj = Stopwatch.StartNew();
        c = Correr(plantilla, salida, "cargas-no-contesta-no.xlsm", host);
        var tardo = reloj.Elapsed;
        Check($"con «No» la macro se detiene ({c.R.Estado}) en {tardo.TotalSeconds:0.0} s, aunque ETABS siga sin contestar, sin esperar los 10 s de las unidades",
            c.R.Estado == EstadoMacro.Detenida && tardo < TimeSpan.FromSeconds(6), $"{c.R.Estado} {c.R.Mensaje}");
        var porque = c.R.Mensaje ?? string.Empty;
        Check($"y dice por qué y qué revisar: «{porque.Split('\n')[0]}»",
            porque.StartsWith("CadLink dejó de esperar a ETABS porque no quisiste seguir esperando", StringComparison.Ordinal)
            && porque.Contains("DatabaseTables.ApplyEditedTables") && porque.Contains("puede hacerlo después") && porque.Contains("cuadro abierto")
            && porque.Contains("no le regresó sus unidades"), porque);
        Check("al terminar ya no se le piden sus unidades a ETABS (no contestaba) y la bitácora dice que se revisen",
            host.NoContestaron.SequenceEqual(new[] { "ETABS" }) && host.Anoto(b => b.Contains("no contestaba") && b.Contains("no se le regresaron sus unidades"))
            && !host.Anoto(b => b.Contains("regresar sus unidades")), host.LaBitacora());
        Check("no salió el cuadro final de la macro («Listo.») ni se aplicó nada mientras no contestaba", ModeloFalsoDeCargas.Aplicadas == 0
            && !host.Cuadros.Any(x => x.Texto.StartsWith("Listo.", StringComparison.Ordinal)), string.Join(" | ", host.Cuadros.Select(x => x.Texto)));

        // El usuario contesta el cuadro de ETABS: la llamada que se dejó de esperar termina después, y se anota.
        suelta.Set();
        Check("cuando ETABS contesta después, la llamada termina en su hilo (la tabla se aplica) y se anota en la bitácora",
            ModeloFalsoDeCargas.Contesto.Wait(TimeSpan.FromSeconds(5)) && Esperar(() => host.Anoto(b => b.Contains("contestó") && b.Contains("ya se había detenido")))
            && ModeloFalsoDeCargas.Aplicadas == 1, host.LaBitacora());
        Thread.Sleep(300);
        Check($"y ETABS se queda en las unidades que le puso la macro ({Simulador.Unidades}): ningún cambio de unidades le llega tarde",
            Simulador.Unidades == eUnits.kgf_m_C, Simulador.Unidades.ToString());

        // El seguro de AlTerminarLaMacro, con un anfitrion que no avisa que dejo de esperar (NoContesto por omision): ETABS
        // tampoco contesta al regresarle las unidades, la macro termina a los 0.5 s de esperarlas y la bitácora dice que se revisen.
        Modelo(plantilla);
        ObjetosCsi.EsperaAlTerminar = TimeSpan.FromSeconds(0.5);
        var suelta2 = new ManualResetEventSlim(false);
        ModeloFalsoDeCargas.NoContesta = suelta2;
        var sinAviso = new AnfitrionDeCargas { NoContesta = () => 7, AvisaNoContesto = false };
        reloj.Restart();
        c = Correr(plantilla, salida, "cargas-no-contesta-unidades.xlsm", sinAviso);
        Check($"sin ese aviso, ETABS tampoco contesta al regresarle las unidades: la macro termina igual ({c.R.Estado}, {reloj.Elapsed.TotalSeconds:0.0} s) y la bitácora dice que se revisen",
            c.R.Estado == EstadoMacro.Detenida && reloj.Elapsed < TimeSpan.FromSeconds(8)
            && sinAviso.Anoto(b => b.Contains("no contestó") && b.Contains("regresar sus unidades")), sinAviso.LaBitacora());
        suelta2.Set();
        Check("y cuando ETABS contesta, esa llamada pendiente le regresa sus unidades (t, m)",
            ModeloFalsoDeCargas.Contesto.Wait(TimeSpan.FromSeconds(5)) && Esperar(() => Simulador.Unidades == eUnits.Ton_m_C), Simulador.Unidades.ToString());
    }

    // ------------------------------------------------------------------ 6. «Detener macro»

    private static void ElBotonDetener(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] «Detener macro» mientras ETABS no contesta");
        Modelo(plantilla);

        // Con los 10 s de siempre para regresarle las unidades: «Detener macro» no los espera (NoContesto).
        (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta, ObjetosCsi.EsperaAlTerminar) = (TimeSpan.FromSeconds(0.2), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));
        var suelta = new ManualResetEventSlim(false);
        ModeloFalsoDeCargas.NoContesta = suelta;
        using var detener = new CancellationTokenSource();
        var host = new AnfitrionDeCargas();

        // Como el boton de la App: se pulsa mientras la macro espera a ETABS.
        host.AlEstado = e =>
        {
            if (e.StartsWith("ETABS no contesta", StringComparison.Ordinal))
            {
                detener.CancelAfter(TimeSpan.FromSeconds(0.3));
            }
        };
        var reloj = Stopwatch.StartNew();
        var c = Correr(plantilla, salida, "cargas-detener.xlsm", host, detener: detener.Token);
        var tardo = reloj.Elapsed;
        Check($"«Detener macro» deja de esperar a ETABS: la macro se detuvo ({c.R.Estado}) en {tardo.TotalSeconds:0.0} s, sin la pregunta ni los 10 s de las unidades",
            c.R.Estado == EstadoMacro.Detenida && tardo < TimeSpan.FromSeconds(6) && !host.Cuadros.Any(x => x.Titulo.Contains("no contesta")),
            $"{c.R.Estado} {c.R.Mensaje}");
        Check($"y dice por qué: «{(c.R.Mensaje ?? string.Empty).Split('\n')[0]}»",
            (c.R.Mensaje ?? string.Empty).StartsWith("CadLink dejó de esperar a ETABS porque pulsaste «Detener macro»", StringComparison.Ordinal), c.R.Mensaje ?? string.Empty);
        suelta.Set();
        ModeloFalsoDeCargas.Contesto.Wait(TimeSpan.FromSeconds(5));

        // Despues, con ETABS contestando otra vez, el mismo libro vuelve a sincronizar (el hilo de sus macros sigue bien).
        ModeloFalsoDeCargas.NoContesta = null;
        var otra = new AnfitrionDeCargas();
        var r = c.Macros.Correr("SincronizarETABS", c.Calc, LibroConFormato.Abrir(c.Copia), c.Copia, otra, Car);
        // ETABS hizo después lo que se le había pedido (aplicó la tabla al contestar): ya está al día.
        Check($"después, el mismo libro vuelve a sincronizar sin problema y ETABS ya tiene la tabla que aplicó al contestar ({r.Estado}, «{otra.Cuadros.LastOrDefault().Texto?.Split('\r')[0]}»)",
            r.Estado == EstadoMacro.Terminada && otra.Cuadros.LastOrDefault().Texto?.StartsWith("ETABS ya está al día", StringComparison.Ordinal) == true, $"{r.Mensaje} en {r.Donde}");
    }

    // ------------------------------------------------------------------ 7. la base en los bloques que limpian las macros

    private static void LaBaseEnLosBloquesDeLasMacros(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] la base de materiales en los bloques que limpian las macros (ResetBloque)");
        (EsperaDeOtroPrograma.Aviso, EsperaDeOtroPrograma.Pregunta) = (TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));
        const string Ana = "ANALISIS";

        // El bloque 31 (B451): el de «Cocina», que la sincronizacion trajo de ETABS. Con un material de la NTC en
        // su segundo renglon (Basalto, 2.35 a 2.6 t/m³: el de diseño es 2.6) y 5 cm de espesor, pesa 0.05 × 2 600.
        Modelo(plantilla);
        var c = Correr(plantilla, salida, "cargas-base-importado.xlsm", new AnfitrionDeCargas());
        string? error;
        var ok = c.Calc.Escribir(Ana, 454, 2, "Basalto", out error) && c.Calc.Escribir(Ana, 454, 3, "0.05", out error);
        Check($"en el bloque que la macro limpió al traer «Cocina» de ETABS, Basalto con 5 cm pesa {T(c.Calc.Valor(Ana, 454, 6))} kg/m² (0.05 × 2 600)",
            ok && Cerca(N(c.Calc.Valor(Ana, 454, 6)), 130) && Cerca(N(c.Calc.Valor(Ana, 454, 4)), 2600) && T(c.Calc.Valor(Ana, 454, 8)) == "ESPESOR",
            $"{error} · D {T(c.Calc.Valor(Ana, 454, 4))} · H {T(c.Calc.Valor(Ana, 454, 8))}");
        Check($"y entra en la carga muerta de «Cocina» en CARGAS: CM ETABS {T(c.Calc.Valor(Car, 39, 10))} kg/m² (120 + 130)", Cerca(N(c.Calc.Valor(Car, 39, 10)), 250));

        // «NUEVO LOAD SET EXCEL»: el uso nuevo va al primer renglon libre (el 31, fila 39) y su bloque lleva el entrepiso
        // sencillo de la macro. Con «Relleno de arena» de la NTC (40 kg/m² por cada 2.54 cm) de 5.08 cm: 80 kg/m².
        Simulador.Reiniciar();
        var host = new AnfitrionDeCargas { Responder = t => t.StartsWith("Nombre del nuevo Load Set", StringComparison.Ordinal) ? "Cocina nueva" : null };
        c = Correr(plantilla, salida, "cargas-base-nuevo.xlsm", host, macro: "NuevoLoadSetExcel");
        Check($"«NUEVO LOAD SET EXCEL» terminó ({c.R.Estado}) y puso «Cocina nueva» en el renglón 31 con el entrepiso sencillo de la macro",
            c.R.Estado == EstadoMacro.Terminada && T(c.Calc.Valor(Car, 39, 5)) == "Cocina nueva" && T(c.Calc.Valor(Ana, 453, 2)) == "Loseta"
            && T(c.Calc.Valor(Ana, 455, 2)) == "Losa de concreto", $"{c.R.Mensaje} en {c.R.Donde} · {string.Join(" | ", host.Cuadros.Select(x => x.Texto))}");
        var antes = N(c.Calc.Valor(Car, 39, 10));
        ok = c.Calc.Escribir(Ana, 459, 2, "Relleno de arena", out error) && c.Calc.Escribir(Ana, 459, 3, "0.0508", out error);
        Check($"en ese bloque, «Relleno de arena» (por cada 2.54 cm) de 5.08 cm pesa {T(c.Calc.Valor(Ana, 459, 6))} kg/m² y sube la CM ETABS de " +
              $"{antes:0.##} a {T(c.Calc.Valor(Car, 39, 10))} kg/m²",
            ok && Cerca(N(c.Calc.Valor(Ana, 459, 6)), 80) && Cerca(N(c.Calc.Valor(Car, 39, 10)), antes + 80), error ?? string.Empty);
        Check("y lo de la macro sigue igual: Loseta de 2 cm de MATERIALES pesa 52 kg/m² (2 600 kg/m³)", Cerca(N(c.Calc.Valor(Ana, 453, 6)), 52));
    }

    private static bool Esperar(Func<bool> hasta)
    {
        var reloj = Stopwatch.StartNew();

        while (!hasta())
        {
            if (reloj.Elapsed > TimeSpan.FromSeconds(5))
            {
                return false;
            }

            Thread.Sleep(20);
        }

        return true;
    }

    /// <summary>
    /// El anfitrion de la prueba: contesta los cuadros como el usuario (el de sincronizar, el de desbloquear y el
    /// de «ETABS no contesta» de CadLink) y anota todo. Anotar y Estado pueden llegar de otro hilo.
    /// </summary>
    /// <summary>El anfitrión de las dos pruebas de «SINCRONIZAR CON ETABS» (el libro de antes y, ronda 28, Cargas28.cs).</summary>
    internal sealed class AnfitrionDeCargas : IAnfitrionVba
    {
        public List<(string Texto, int Botones, string Titulo)> Cuadros { get; } = new();

        public List<string> Estados { get; } = new();

        public List<string> Bitacora { get; } = new();

        /// <summary>El cuadro «Sincronizar con ETABS»: 1 = Aceptar, 2 = Cancelar.</summary>
        public int Sincronizar { get; init; } = 1;

        /// <summary>«El modelo está analizado…»: 6 = Sí, 7 = No.</summary>
        public int Desbloquear { get; init; } = 6;

        /// <summary>«ETABS no contesta» de CadLink: 6 = seguir esperando, 7 = detener.</summary>
        public Func<int>? NoContesta { get; init; }

        public Action<string>? AlEstado { get; set; }

        public int Mensaje(string texto, int botones, string titulo)
        {
            lock (Cuadros)
            {
                Cuadros.Add((texto, botones, titulo));
            }

            if (titulo.EndsWith("no contesta · CadLink", StringComparison.Ordinal))
            {
                return NoContesta?.Invoke() ?? 6;
            }

            if (titulo == "Sincronizar con ETABS" && (botones & 7) == 1)
            {
                return Sincronizar;
            }

            return (botones & 7) == 4 ? Desbloquear : 1;
        }

        /// <summary>Lo que se contesta a un InputBox (null: lo que propone).</summary>
        public Func<string, string?>? Responder { get; init; }

        public string? Pedir(string texto, string titulo, string porOmision) => Responder?.Invoke(texto) ?? porOmision;

        public void Estado(string? texto)
        {
            var t = texto ?? "(la de siempre)";

            lock (Estados)
            {
                Estados.Add(t);
            }

            AlEstado?.Invoke(t);
        }

        public void Anotar(string linea)
        {
            lock (Bitacora)
            {
                Bitacora.Add(linea);
            }
        }

        /// <summary>Si la bitácora tiene un renglón así. Con el candado: la llamada que contesta tarde anota desde su hilo.</summary>
        public bool Anoto(Func<string, bool> que)
        {
            lock (Bitacora)
            {
                return Bitacora.Any(que);
            }
        }

        /// <summary>La bitácora en un renglón (para el detalle de una falla), con el candado.</summary>
        public string LaBitacora()
        {
            lock (Bitacora)
            {
                return string.Join(" | ", Bitacora);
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

        /// <summary>Como la App (MainWindow.Macros.cs), salvo que se pida lo contrario: un anfitrion que no lo avisa.</summary>
        public bool AvisaNoContesto { get; init; } = true;

        public List<string> NoContestaron { get; } = new();

        public void NoContesto(string programa)
        {
            NoContestaron.Add(programa);

            if (AvisaNoContesto)
            {
                ObjetosCsi.NoContesto(programa);
            }
        }
    }
}
