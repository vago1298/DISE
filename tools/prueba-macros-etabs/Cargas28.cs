using System.Globalization;
using System.Security.Cryptography;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  RONDA 28: «SINCRONIZAR CON ETABS» DEL ANÁLISIS DE CARGAS DE LAS NTC 2023 (CadLinkCargas.bas), CONTRA EL ETABS DE PRUEBA
//
//  «luego en el análisis de cargas solo debe ser una sección, no dos»: el libro de antes (2. ANALISIS DE CARGAS.xlsm) ya no sale en
//  el panel, y lo que hacía su botón «SINCRONIZAR CON ETABS» (Cargas.cs) lo hace ahora el botón del mismo nombre que CadLink le pone
//  a la hoja RESUMEN del libro nuevo, con sus nombres CM_, CVMAX_ y CVINST_:
//    1. el libro se reconoce (y el de antes no), el botón sale en RESUMEN y CadLink corre completa su macro;
//    2. con «Aceptar»: crea los Load Sets que faltan, cambia los diferentes, deja los iguales y los que no son del libro, crea el
//       patrón que falta (VIVAINST, Live), una sola tabla aplicada y leída otra vez, ETABS en sus unidades, el libro sin cambiar;
//    3. otra vez: «ETABS ya está al día»;
//    4. «Cancelar»: ETABS queda como estaba;
//    5. el modelo bloqueado: «Sí» lo desbloquea y sincroniza; «No» no toca nada;
//    6. ETABS cerrado: lo dice, sin tronar;
//    7. un sistema que el proyecto no tiene (USAR_ en NO) no va a ETABS.
//  Va con la sección «cargas» (el grupo «conexion modos desplazamientos modo cargas») o sola con «cargas28».
// ============================================================================

internal static class PruebaCargas28
{
    private const string Libro = CargasNtc2023.Archivo;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);

        try
        {
            ElLibroYSuBoton(hojas, plantilla);
            LaSincronizacion(plantilla, salida);
            ElCancelar(plantilla, salida);
            ElModeloBloqueado(plantilla, salida);
            EtabsCerrado(plantilla, salida);
            UnSistemaQueNoSeUsa(plantilla, salida);
        }
        finally
        {
            Simulador.Reiniciar();
            ModeloFalsoDeFuerzas.Reiniciar();
            ModeloFalsoDeCargas.Reiniciar();
        }
    }

    // ------------------------------------------------------------------ lo que dice el libro

    /// <summary>Los sistemas de piso que van a ETABS: el proyecto los tiene (USAR_ no es NO) y tienen carga. Clave → (CM, CV máx, CV inst).</summary>
    private static Dictionary<string, (double Cm, double Wm, double Wa)> DelLibro(string libro)
    {
        var c = CargasNtc2023.Leer(LibroCalculo.Abrir(libro))!;
        return c.Losas.Where(s => s.Usar && (s.SinPesoPropio > 0 || s.Wm > 0 || s.Wa > 0))
            .ToDictionary(s => s.Clave, s => (s.SinPesoPropio, s.Wm, s.Wa), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Los Load Sets de ETABS de un conjunto: patrón → valor (kgf/m²).</summary>
    private static Dictionary<string, double> EnEtabs(string set) =>
        ModeloFalsoDeCargas.LoadSets.Where(s => s.Set == set).GroupBy(s => s.Patron).ToDictionary(g => g.Key, g => g.Sum(s => s.Valor));

    private static bool Cerca(double a, double b) => Math.Abs(a - b) < 0.01;

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static bool ComoElLibro(string set, (double Cm, double Wm, double Wa) v)
    {
        var e = EnEtabs(set);
        var pide = new[] { ("PERMANENTE", v.Cm), ("VIVAMAX", v.Wm), ("VIVAINST", v.Wa) }.Where(x => x.Item2 > 0).ToList();
        return e.Count == pide.Count && pide.All(x => e.TryGetValue(x.Item1, out var y) && Cerca(y, x.Item2));
    }

    private static string Todo(string set) => string.Join(", ", EnEtabs(set).Select(kv => $"{kv.Key} {kv.Value.ToString("0.##", Inv)}"));

    /// <summary>
    /// ETABS en t-m (las unidades del usuario), sin analizar, con los patrones Dead, PERMANENTE y VIVAMAX (falta VIVAINST) y estos Load
    /// Sets: ENTREPISO igual al libro, AZOTEA con 110 kg/m² más de carga muerta, «COCINA» (no es del libro); los demás sistemas no estan.
    /// </summary>
    private static Dictionary<string, (double Cm, double Wm, double Wa)> Modelo(string libro)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeCargas.Reiniciar();
        ModeloFalsoDeCargas.Activo = true;
        Simulador.Bloqueado = false;
        Simulador.Unidades = eUnits.Ton_m_C;
        ModeloFalsoDeFuerzas.Patrones.AddRange(new[] { ("Dead", eLoadPatternType.Dead), ("PERMANENTE", eLoadPatternType.SuperDead), ("VIVAMAX", eLoadPatternType.Live) });

        var h = DelLibro(libro);

        void Set(string nombre, double cm, double wm, double wa)
        {
            foreach (var (p, v) in new[] { ("PERMANENTE", cm), ("VIVAMAX", wm), ("VIVAINST", wa) })
            {
                if (v > 0)
                {
                    ModeloFalsoDeCargas.LoadSets.Add((nombre, p, v));
                }
            }
        }

        Set("ENTREPISO", h["ENTREPISO"].Cm, h["ENTREPISO"].Wm, h["ENTREPISO"].Wa);
        Set("AZOTEA", h["AZOTEA"].Cm + 110, h["AZOTEA"].Wm, h["AZOTEA"].Wa);
        Set("COCINA", 120, 190, 100);
        return h;
    }

    private sealed record Corrida(ResultadoMacro R, PruebaCargas.AnfitrionDeCargas Host, string Copia);

    private static Corrida Correr(string libro, string salida, string nombre, PruebaCargas.AnfitrionDeCargas host)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(libro, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var r = macros.Correr(MacrosDeCadLink.SincronizarCargas, calc, fmt, copia, host, CargasNtc2023.HojaResumen);
        return new Corrida(r, host, copia);
    }

    private static string Cuadros(Corrida c) => string.Join(" | ", c.Host.Cuadros.Select(x => x.Texto)).Replace("\r\n", " / ");

    // ------------------------------------------------------------------ 1. el libro y su botón

    private static void ElLibroYSuBoton(string hojas, string plantilla)
    {
        Console.WriteLine($"[{Libro}] «SINCRONIZAR CON ETABS» (ronda 28): el libro, su botón y su macro");
        var fuentes = ProyectoVba.Leer(plantilla);
        Check("CadLink reconoce el análisis de cargas de las NTC 2023 (hojas LOSAS y RESUMEN, nombres CARGAS_NTC2023, CM_, CVMAX_ y CVINST_)",
            MacrosDeCadLink.EsLibroDeCargas(fuentes));
        Check("y le agrega su módulo CadLinkCargas (un .xlsx sin macros: solo esas)",
            MacrosDeCadLink.Modulos(fuentes).Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloCargas }),
            string.Join(", ", MacrosDeCadLink.Modulos(fuentes).Select(m => m.Nombre)));
        var anterior = Path.Combine(hojas, "2. ANALISIS DE CARGAS.xlsm");
        Check("el libro de antes no (tiene su propio «SINCRONIZAR CON ETABS»)", !MacrosDeCadLink.EsLibroDeCargas(ProyectoVba.Leer(anterior)));

        var botones = BotonesMacro.Leer(plantilla);
        var res = botones.FirstOrDefault(kv => kv.Key.Trim() == CargasNtc2023.HojaResumen).Value ?? new List<BotonMacro>();
        var b = res.FirstOrDefault(x => x.Macro == MacrosDeCadLink.SincronizarCargas);
        Check("el botón «SINCRONIZAR CON ETABS» sale en RESUMEN, a la derecha de la tabla de las losas (L4), fuera del área de impresión (A:K)",
            b is not null && b.Texto == "SINCRONIZAR CON ETABS" && b.Columna1 == 12 && b.Fila1 == 4 && res.Count == 1,
            string.Join(", ", res.Select(x => $"{x.Texto} {x.Macro} {x.Columna1},{x.Fila1}")));
        Check("y en ninguna otra hoja", botones.Where(kv => kv.Key.Trim() != CargasNtc2023.HojaResumen).All(kv => kv.Value.All(x => x.Macro != MacrosDeCadLink.SincronizarCargas)));
        Check("la macro es de CadLink (no se manda a Excel)", MacrosDeCadLink.EsDeCadLink(MacrosDeCadLink.SincronizarCargas));
        var revisar = MacrosDelLibro.Leer(plantilla).Revisar(MacrosDeCadLink.SincronizarCargas);
        Check("CadLink la corre completa (MacrosDelLibro.Revisar)", revisar is null, revisar ?? string.Empty);

        // El contrato con el diseño de las losas desde ETABS: los Load Sets se llaman como los sistemas que busca SistemasDeCargas.
        var sistemas = SistemasDeCargas.DelLibro(plantilla).Select(s => s.Nombre).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Check("cada Load Set se llama como su sistema, el nombre que busca el diseño de las losas (SistemasDeCargas)",
            DelLibro(plantilla).Keys.All(sistemas.Contains), string.Join(", ", DelLibro(plantilla).Keys) + " / " + string.Join(", ", sistemas));
    }

    // ------------------------------------------------------------------ 2. con «Aceptar»

    private static void LaSincronizacion(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS, con «Aceptar»");
        var antes = Hash(plantilla);
        var h = Modelo(plantilla);
        var nuevos = h.Keys.Where(k => k is not ("ENTREPISO" or "AZOTEA")).ToList();
        var c = Correr(plantilla, salida, "cargas28-sincronizar.xlsx", new PruebaCargas.AnfitrionDeCargas());
        Check($"la macro terminó ({c.R.Estado}, {c.R.Pasos} instrucciones)", c.R.Estado == EstadoMacro.Terminada, $"{c.R.Mensaje} en {c.R.Donde}");

        var pregunta = c.Host.Cuadros.FirstOrDefault(x => x.Titulo == "Sincronizar con ETABS" && (x.Botones & 7) == 1).Texto?.Replace("\r\n", " / ") ?? string.Empty;
        Check($"el cuadro con Aceptar y Cancelar: «Se crearán {nuevos.Count} y se actualizarán 1 Load Sets (1 ya están iguales).»",
            pregunta.StartsWith($"Se crearán {nuevos.Count} y se actualizarán 1 Load Sets (1 ya están iguales).", StringComparison.Ordinal), Cuadros(c));
        Check("dice cuáles son nuevos, que cambia AZOTEA, que se crea el patrón VIVAINST (Live) y que los demás no se tocan",
            nuevos.All(n => pregunta.Contains("  " + n + " /", StringComparison.Ordinal)) && pregunta.Contains("Cambian: /   AZOTEA /", StringComparison.Ordinal)
            && pregunta.Contains("Patrones que se crearán: /   VIVAINST (Live)", StringComparison.Ordinal)
            && pregunta.Contains("Los demás Load Sets del modelo no se tocan. ¿Continuar?", StringComparison.Ordinal), pregunta);

        foreach (var (k, v) in h)
        {
            Check($"ETABS tiene «{k}» como el libro: {Todo(k)} (CM {v.Cm.ToString("0.##", Inv)}, CV máx. {v.Wm.ToString("0.##", Inv)}, CV inst. {v.Wa.ToString("0.##", Inv)})",
                ComoElLibro(k, v));
        }

        Check("«COCINA» (no es del libro) se quedó como estaba", Cerca(EnEtabs("COCINA").GetValueOrDefault("PERMANENTE"), 120)
            && Cerca(EnEtabs("COCINA").GetValueOrDefault("VIVAMAX"), 190) && Cerca(EnEtabs("COCINA").GetValueOrDefault("VIVAINST"), 100), Todo("COCINA"));
        Check("se creó el patrón VIVAINST como Live, y solo ese",
            ModeloFalsoDeCargas.Llamadas.Count(l => l.StartsWith("LoadPatterns.Add(", StringComparison.Ordinal)) == 1
            && ModeloFalsoDeCargas.Llamadas.Contains("LoadPatterns.Add(VIVAINST, Live)"), string.Join(" → ", ModeloFalsoDeCargas.Llamadas));
        Check("una sola tabla aplicada (SetTableForEditingArray y ApplyEditedTables) y luego leída otra vez para confirmar",
            ModeloFalsoDeCargas.Aplicadas == 1 && ModeloFalsoDeCargas.Llamadas.SkipWhile(l => l != "ApplyEditedTables").Skip(1).Contains("GetTableForEditingArray"),
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));
        var listo = c.Host.Cuadros.LastOrDefault().Texto?.Replace("\r\n", " / ") ?? string.Empty;
        Check($"y el último cuadro: «Listo.» con los {h.Count} iguales", listo.StartsWith("Listo.", StringComparison.Ordinal)
            && listo.Contains($"Load Sets del análisis de cargas: {h.Count}", StringComparison.Ordinal) && listo.Contains($"Iguales: {h.Count}", StringComparison.Ordinal)
            && listo.Contains("Diferentes: 0", StringComparison.Ordinal), listo);
        Check("ETABS quedó en las unidades del usuario (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());
        Check("el libro no cambió (ni la plantilla ni su copia: la macro no escribe celdas)", Hash(plantilla) == antes && Hash(c.Copia) == antes);

        // 3. Otra vez: ya está al día.
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS otra vez");
        var llamadas = ModeloFalsoDeCargas.Aplicadas;
        var otra = Correr(plantilla, salida, "cargas28-otra-vez.xlsx", new PruebaCargas.AnfitrionDeCargas());
        var dice = otra.Host.Cuadros.LastOrDefault().Texto ?? string.Empty;
        Check($"«ETABS ya está al día: {h.Count} Load Sets iguales al análisis de cargas.», sin preguntar ni aplicar otra tabla",
            otra.R.Estado == EstadoMacro.Terminada && dice == $"ETABS ya está al día: {h.Count} Load Sets iguales al análisis de cargas." && otra.Host.Cuadros.Count == 1
            && ModeloFalsoDeCargas.Aplicadas == llamadas, Cuadros(otra));
    }

    // ------------------------------------------------------------------ 4. «Cancelar»

    private static void ElCancelar(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS, con «Cancelar»");
        Modelo(plantilla);
        var antes = ModeloFalsoDeCargas.LoadSets.ToList();
        var c = Correr(plantilla, salida, "cargas28-cancelar.xlsx", new PruebaCargas.AnfitrionDeCargas { Sincronizar = 2 });
        Check($"la macro terminó ({c.R.Estado})", c.R.Estado == EstadoMacro.Terminada, $"{c.R.Mensaje} en {c.R.Donde}");
        Check("con «Cancelar» ETABS quedó como estaba: los mismos Load Sets, sin patrones nuevos ni tabla editada",
            ModeloFalsoDeCargas.LoadSets.SequenceEqual(antes) && ModeloFalsoDeCargas.Aplicadas == 0
            && !ModeloFalsoDeCargas.Llamadas.Any(l => l.StartsWith("SetTableForEditingArray", StringComparison.Ordinal) || l.StartsWith("LoadPatterns.Add", StringComparison.Ordinal)),
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));
        Check("sin más cuadros después de «Cancelar», y ETABS en sus unidades (t, m)", c.Host.Cuadros.Count == 1 && Simulador.Unidades == eUnits.Ton_m_C, Cuadros(c));
    }

    // ------------------------------------------------------------------ 5. el modelo bloqueado

    private static void ElModeloBloqueado(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS con el modelo bloqueado (analizado)");
        var h = Modelo(plantilla);
        Simulador.Bloqueado = true;
        var c = Correr(plantilla, salida, "cargas28-bloqueado-si.xlsx", new PruebaCargas.AnfitrionDeCargas { Desbloquear = 6 });
        Check("pregunta antes de desbloquear («El modelo está analizado. ETABS lo desbloquea y borra los resultados.»)",
            c.Host.Cuadros.Any(x => x.Texto.StartsWith("El modelo está analizado", StringComparison.Ordinal)), Cuadros(c));
        Check("con «Sí» lo desbloquea y sincroniza", !Simulador.Bloqueado && h.All(kv => ComoElLibro(kv.Key, kv.Value)) && ModeloFalsoDeCargas.Aplicadas == 1,
            string.Join(" → ", ModeloFalsoDeCargas.Llamadas));

        Modelo(plantilla);
        Simulador.Bloqueado = true;
        var antes = ModeloFalsoDeCargas.LoadSets.ToList();
        var no = Correr(plantilla, salida, "cargas28-bloqueado-no.xlsx", new PruebaCargas.AnfitrionDeCargas { Desbloquear = 7 });
        Check("con «No» no toca nada: sigue bloqueado y con los mismos Load Sets",
            no.R.Estado == EstadoMacro.Terminada && Simulador.Bloqueado && ModeloFalsoDeCargas.LoadSets.SequenceEqual(antes) && ModeloFalsoDeCargas.Aplicadas == 0,
            Cuadros(no));
        Simulador.Bloqueado = false;
    }

    // ------------------------------------------------------------------ 6. ETABS cerrado

    private static void EtabsCerrado(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS sin ETABS abierto");
        Modelo(plantilla);
        Simulador.Cerrado = true;

        try
        {
            var c = Correr(plantilla, salida, "cargas28-cerrado.xlsx", new PruebaCargas.AnfitrionDeCargas());
            Check("dice «No se encontró ETABS abierto.» y termina sin tronar", c.R.Estado == EstadoMacro.Terminada
                && c.Host.Cuadros.Count == 1 && c.Host.Cuadros[0].Texto.StartsWith("No se encontró ETABS abierto.", StringComparison.Ordinal), $"{c.R.Estado} {c.R.Mensaje} · {Cuadros(c)}");
        }
        finally
        {
            Simulador.Cerrado = false;
        }
    }

    // ------------------------------------------------------------------ 7. un sistema que el proyecto no tiene

    private static void UnSistemaQueNoSeUsa(string plantilla, string salida)
    {
        Console.WriteLine($"[{Libro}] SINCRONIZAR CON ETABS con un sistema en «NO»");
        var copia = Path.Combine(salida, "cargas28-sin-escalera.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var usar = calc.RangoDelNombre("USAR_ESCALERA");
        Check("el libro tiene USAR_ESCALERA", usar is not null);

        if (usar is not { } u)
        {
            return;
        }

        calc.Escribir(u.Hoja, u.Rango.Fila1, u.Rango.Columna1, "NO", out _);
        calc.Guardar(copia);
        var h = Modelo(copia);
        Check("con ESCALERA en NO, el libro ya no la manda", !h.ContainsKey("ESCALERA"), string.Join(", ", h.Keys));
        var c = Correr(copia, salida, "cargas28-sin-escalera-corrida.xlsx", new PruebaCargas.AnfitrionDeCargas());
        Check("y en ETABS no aparece; los demás sí", c.R.Estado == EstadoMacro.Terminada && EnEtabs("ESCALERA").Count == 0 && h.All(kv => ComoElLibro(kv.Key, kv.Value)),
            Cuadros(c));
    }
}
