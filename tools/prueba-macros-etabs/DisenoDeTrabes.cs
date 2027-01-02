using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Vigas;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;
using ETABSv1;
using Sap = SAP2000v1;

// ============================================================================
//  «DISEÑAR TODAS LAS TRABES», «DISEÑAR TRABE» Y «AGREGAR TRABE», CONTRA EL ETABS Y EL SAP2000 DE PRUEBA
//
//  Los tres botones de CadLink del libro de trabes (CadLinkTrabes.bas): un diseño por cada sección de
//  trabe que usa el modelo, cada uno en su libro (la primera en el libro donde se pulsa, sin preguntar, si
//  todavía tiene la trabe de ejemplo de la hoja de la empresa: DatosDeEjemplo), con el armado del detallador
//  de vigas de CadLink y revisado con la hoja TRABE. El modelo:
//    - dos secciones de trabe usadas, T25X50 (tres trabes en dos pisos) y T30X60 (dos), y una definida que
//      ningún frame usa (T20X40), que no debe salir;
//    - una contratrabe y una columna usadas, que tampoco;
//    - las fuerzas en las combinaciones de D7 (grupo A), con valores de una obra normal.
//  Lo esperado sale de los renglones de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» (ya probados en
//  Trabes.cs, contra las fuerzas): la envolvente de cada sección; y el armado, del detallador llamado aquí con
//  esos datos (MotorAMano), no con el código del botón.
// ============================================================================

internal static class PruebaDisenoDeTrabes
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm";
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOL Y DIN";
    private const string Grav = "1.5 CM + 1.7 CVMAX";

    /// <summary>Una trabe del modelo: carga w (kgf/cm) y momento de sismo S (kgf·cm) en sus extremos.</summary>
    private sealed record Trabe(string Nombre, string Etiqueta, string Piso, string Seccion, double Largo, double Y, double W, double S);

    private static readonly (string Piso, double Z)[] Pisos = { ("N1", 300), ("AZOTEA", 600) };

    private static readonly Trabe[] Trabes =
    {
        new("1", "B1", "AZOTEA", "T25X50", 600, 0, 20, 600_000),
        new("2", "B2", "AZOTEA", "T25X50", 500, 600, 18, 500_000),
        new("3", "B1", "N1", "T25X50", 600, 0, 22, 900_000),
        new("4", "B3", "N1", "T30X60", 750, 1200, 25, 1_200_000),
        new("5", "B4", "AZOTEA", "T30X60", 700, 1200, 22, 1_000_000),
    };

    /// <summary>Las revisiones de TRABE (las fórmulas que dan «<=…» o «=>…»), por su celda.</summary>
    private static readonly string[] Revisiones =
    {
        "L10", "L59", "L61", "L63", "M66", "M70", "M77", "M81", "M85", "L90", "L92", "L94", "L106", "L157", "AD43", "AD44", "AD46", "AD47", "AD49",
        "AD50", "AD63", "AD72", "AD100", "AD101", "AD103", "AD117", "AD130", "AD131", "AD132", "AD146", "AD148", "AD159", "AD163",
    };

    /// <summary>Los datos del armado de TRABE que escribe un diseño.</summary>
    private static readonly string[] Armado = { "B66", "G66", "B67", "G67", "B70", "G70", "B71", "G71", "B77", "B81", "B85", "F50", "X91", "F99" };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Botones(plantilla, salida);
        var filas = Renglones(plantilla, salida);
        DisenarTodasEnEtabs(plantilla, salida, filas);
        ReglaDelEjemplo(plantilla, salida);
        DisenarUnaYAgregar(plantilla, salida);
        EnLaMemoria(plantilla, salida);
        DisenarTodasEnSap2000(plantilla, salida, filas);
    }

    // ------------------------------------------------------------------ el modelo

    private static void Modelo(IEnumerable<Trabe> trabes)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Sap.SimuladorSap.Reiniciar();              // SAP2000 cerrado: lo que se lee es de ETABS
        Simulador.Bloqueado = true;
        Simulador.Unidades = eUnits.Ton_m_C;
        var m = ModeloFalsoDeFuerzas.Secciones;
        m.Add(new("T25X50", eFramePropType.Rectangular, 50, 25, "CONC250", "TRABE DE CONCRETO"));
        m.Add(new("T30X60", eFramePropType.Rectangular, 60, 30, "CONC250", "Trabe de concreto"));
        m.Add(new("T35X70", eFramePropType.Rectangular, 70, 35, "CONC250", "TRABE DE CONCRETO"));
        m.Add(new("T20X40", eFramePropType.Rectangular, 40, 20, "CONC250", "TRABE DE CONCRETO"));   // definida, sin frames
        m.Add(new("CT40X80", eFramePropType.Rectangular, 80, 40, "CONC250", "CONTRATRABE DE CONCRETO"));
        m.Add(new("C50X50", eFramePropType.Rectangular, 50, 50, "CONC250", "COLUMNA DE CONCRETO"));

        double Z(string piso) => Pisos.First(p => p.Piso == piso).Z;

        foreach (var t in trabes)
        {
            ModeloFalsoDeFuerzas.Barras.Add(new(t.Nombre, t.Etiqueta, t.Piso, t.Seccion, "I" + t.Nombre, "J" + t.Nombre, 0, t.Y, Z(t.Piso), t.Largo, t.Y, Z(t.Piso)));
            Fuerzas(t);
        }

        ModeloFalsoDeFuerzas.Barras.Add(new("20", "CT1", "N1", "CT40X80", "I20", "J20", 0, 2400, 0, 600, 2400, 0));
        ModeloFalsoDeFuerzas.Barras.Add(new("21", "C1", "N1", "C50X50", "I21", "J21", 0, 0, 0, 0, 0, 300));
        Fuerzas(new Trabe("20", "CT1", "N1", "CT40X80", 600, 2400, 60, 3_000_000));
        Fuerzas(new Trabe("21", "C1", "N1", "C50X50", 300, 0, 10, 1_000_000));
        ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
        {
            (EnvX, 1, new List<(eCNameType, string, double)>()), (EnvY, 1, new List<(eCNameType, string, double)>()),
            (Grav, 0, new List<(eCNameType, string, double)>()),
        });
    }

    private static double Mg(Trabe t, double x) => (t.W * x * (t.Largo - x) / 2) - (t.W * t.Largo * t.Largo / 12);

    private static double Vg(Trabe t, double x) => t.W * ((t.Largo / 2) - x);

    /// <summary>Las curvas como las da ETABS (o SAP2000): cada combinación y paso seguidos, en 11 estaciones.</summary>
    private static IEnumerable<(string Combo, string Paso, double X, double V2, double M3)> Curvas(Trabe t)
    {
        var xs = Enumerable.Range(0, 11).Select(k => t.Largo * k / 10).ToList();

        foreach (var (combo, s) in new[] { (EnvX, t.S), (EnvY, 0.6 * t.S) })
        {
            foreach (var (paso, signo) in new[] { ("Max", 1.0), ("Min", -1.0) })
            {
                foreach (var x in xs)
                {
                    yield return (combo, paso, x, (0.8 * Vg(t, x)) + (signo * 2 * s / t.Largo), (0.8 * Mg(t, x)) + (signo * Math.Abs(s * (1 - (2 * x / t.Largo)))));
                }
            }
        }

        foreach (var x in xs)
        {
            yield return (Grav, string.Empty, x, Vg(t, x), Mg(t, x));
        }
    }

    private static void Fuerzas(Trabe t)
    {
        foreach (var (combo, paso, x, v2, m3) in Curvas(t))
        {
            ModeloFalsoDeFuerzas.Fuerzas.Add(new(t.Nombre, x, combo, paso, 0, v2, 0, 0, 0, m3));
        }
    }

    // ------------------------------------------------------------------ lo que se espera

    /// <summary>Los renglones de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» del mismo modelo, por nombre de frame.</summary>
    private static Dictionary<string, object?[]> Renglones(string plantilla, string salida)
    {
        Console.WriteLine("[diseño de trabes] los renglones de LEER DE ETABS (para la envolvente esperada)");
        Modelo(Trabes);
        var copia = Path.Combine(salida, "trabes-renglones.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var r = MacrosDelLibro.Leer(copia).Correr(MacrosDeCadLink.LeerTodas, calc, LibroConFormato.Abrir(copia), copia, new Anfitrion(), "ETABS");
        var filas = new Dictionary<string, object?[]>(StringComparer.Ordinal);

        for (var i = 0; i < 20 && calc.Valor("ETABS", 11 + i, 4) is { } nombre; i++)
        {
            filas[T(nombre)] = Enumerable.Range(0, 40).Select(j => calc.Valor("ETABS", 11 + i, 2 + j)).ToArray();
        }

        Check($"LEER da los 5 renglones de las trabes ({r.Estado})", r.Estado == EstadoMacro.Terminada && filas.Count == 5, string.Join(" ", filas.Keys));
        return filas;
    }

    /// <summary>La envolvente de las trabes de una sección: la mayor b, h y L, y el mayor de cada momento, cortante y décimo.</summary>
    private static double[] Envolvente(Dictionary<string, object?[]> filas, string seccion)
    {
        var de = Trabes.Where(t => t.Seccion == seccion).Select(t => filas[t.Nombre]).ToList();
        var e = new double[40];

        foreach (var j in new[] { 5, 6, 7, 8, 10, 12, 14, 16 }.Concat(Enumerable.Range(18, 22)))
        {
            e[j] = de.Max(f => Convert.ToDouble(f[j], Inv));
        }

        return e;
    }

    /// <summary>
    /// El detallador llamado aquí con los datos de esa trabe (la envolvente de los renglones y lo que la hoja de la empresa tiene
    /// para todas: f'c 250, fy 4 200, recubrimiento 2.5, apoyos de 25 cm, agregado de 19 mm, redondeo de 2.5 cm), armados aparte.
    /// </summary>
    private static ArmadoDeVigaContinua MotorAMano(double[] e, double tu = 0.8)
    {
        double b = e[5], h = e[6], l = e[7] * 100, c1 = 25, c2 = 25;
        var ln = l - ((c1 + c2) / 2);
        var est = new List<EstacionDeEnvolvente>();
        var vi = e[14] * 1000;
        var vd = e[16] * 1000;
        double V(double x) => vi - ((vi + vd) * x / ln);
        var puntos = Enumerable.Range(0, 11).Select(k => (X: (k / 10.0 * l) - (c1 / 2), Neg: e[18 + k], Pos: e[29 + k])).ToList();

        double En(double x, Func<(double X, double Neg, double Pos), double> v)
        {
            var i = Math.Max(0, puntos.FindLastIndex(p => p.X <= x));
            return i >= puntos.Count - 1 ? v(puntos[^1]) : v(puntos[i]) + ((v(puntos[i + 1]) - v(puntos[i])) * (x - puntos[i].X) / (puntos[i + 1].X - puntos[i].X));
        }

        var xs = new[] { 0.0 }.Concat(puntos.Select(p => p.X).Where(x => x > 1e-6 && x < ln - 1e-6)).Append(ln).ToList();
        var xmax = xs.OrderByDescending(x => En(x, p => p.Pos)).First();

        foreach (var x in xs)
        {
            var neg = x == 0 ? e[8] : x == ln ? e[12] : En(x, p => p.Neg);
            var pos = x == xmax ? Math.Max(En(x, p => p.Pos), e[10]) : En(x, p => p.Pos);
            est.Add(new EstacionDeEnvolvente(x, pos * 1e5, -neg * 1e5, V(x), V(x), tu * 1e5));
        }

        var largas = new[] { 4, 5, 6, 8 }.Select(n => CatalogoVarillas.Numero(n)).ToList();
        return DetalladorDeVigas.Detallar(new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(c1), new ApoyoDeViga(c2) }, new[] { new TramoDeVigaContinua(ln, SeccionDeViga.Rectangular(b, h), est) },
            new MaterialConcreto(250), new MaterialAcero(4200), Ductilidad.Baja, Recubrimiento: 2.5, TamanoAgregado: 1.9, PasoDeSeparacion: 2.5)
        {
            DiametrosCorridos = largas,
            DiametrosBastones = largas,
            DiametrosEstribos = new[] { 3, 4, 5 }.Select(n => CatalogoVarillas.Numero(n)).ToList(),
            BastonesEnCama = false,
        });
    }

    // ------------------------------------------------------------------ los botones

    private static void Botones(string plantilla, string salida)
    {
        Console.WriteLine("[diseño de trabes] los botones DISEÑAR TODAS LAS TRABES, DISEÑAR TRABE y AGREGAR TRABE");
        var copia = Path.Combine(salida, "TRABES (3).xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var m in new[] { MacrosDeCadLink.DisenarTodas, MacrosDeCadLink.DisenarUna, MacrosDeCadLink.AgregarUna })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{m}» completo", macros.Revisar(m) is null, macros.Revisar(m) ?? string.Empty);
        }

        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault("ETABS") ?? new List<BotonMacro>();
        var trabe = botones.GetValueOrDefault("TRABE") ?? new List<BotonMacro>();
        var diseno = new[] { "DISEÑAR TODAS LAS TRABES", "DISEÑAR TRABE", "AGREGAR TRABE" };
        var enEtabs = etabs.Where(b => diseno.Contains(b.Texto)).ToList();
        var enTrabe = trabe.Where(b => diseno.Contains(b.Texto)).ToList();
        Check($"los tres van en la hoja ETABS, abajo de los otros (renglones 6 a 8, desde J): {string.Join(" · ", enEtabs.Select(b => $"{b.Texto} {LibroConFormato.NombreColumna(b.Columna1)}{b.Fila1}"))}",
            enEtabs.Select(b => b.Texto).SequenceEqual(diseno) && enEtabs.All(b => b.Fila1 == 6 && b.Fila2 == 8) && enEtabs[0].Columna1 == 10
            && enEtabs.Zip(enEtabs.Skip(1)).All(p => p.First.Columna2 <= p.Second.Columna1) && etabs.Count == 7);
        Check($"y en la hoja TRABE, arriba, entre el título y «GRUPO =» (renglones 3 y 4): {string.Join(" · ", enTrabe.Select(b => $"{b.Texto} {LibroConFormato.NombreColumna(b.Columna1)}{b.Fila1}"))}",
            enTrabe.Select(b => b.Texto).SequenceEqual(diseno) && enTrabe.All(b => b.Fila1 == 3 && b.Fila2 == 4) && trabe.Count == 4);
        var app = AppDeHoja.Armar(LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), "TRABE", "TRABES (3).xlsm", trabe);
        Check("en la app de la hoja TRABE salen los tres, en su primer apartado, junto al del libro",
            app.Botones.Count() == 4 && app.Bloques[0].Botones.Count(b => diseno.Contains(b.Texto)) == 3);
        Check("los tres son de CadLink (no se le mandan a Excel)", diseno.All(t => MacrosDeCadLink.EsDeCadLink(etabs.First(b => b.Texto == t).Macro)));
    }

    // ------------------------------------------------------------------ DISEÑAR TODAS (ETABS)

    private static void DisenarTodasEnEtabs(string plantilla, string salida, Dictionary<string, object?[]> filas)
    {
        Console.WriteLine("[diseño de trabes] DISEÑAR TODAS LAS TRABES con el modelo de ETABS");
        Modelo(Trabes);
        var carpeta = CarpetaLimpia(Path.Combine(salida, "diseño-etabs"));
        var libro = Path.Combine(carpeta, Libro);
        File.Copy(plantilla, libro);
        var calc = LibroCalculo.Abrir(libro);
        var fmt = LibroConFormato.Abrir(libro);
        var macros = MacrosDelLibro.Leer(libro);
        var host = new AnfitrionConCopias(carpeta, plantilla);
        var r = macros.Correr(MacrosDeCadLink.DisenarTodas, calc, fmt, libro, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"DISEÑAR TODAS terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" | ", host.Mensajes)} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        Console.WriteLine("        " + cuadro.Replace("\n", "\n        ", StringComparison.Ordinal));
        Check("ETABS se quedó con sus unidades (Ton-m) y las fuerzas se pidieron en kgf-cm",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C));
        Check("no preguntó nada: el libro tenía la trabe de ejemplo de la hoja de la empresa y la primera trabe (T25X50) va en él",
            host.Preguntas.Count == 0 && host.Pedidos.Count == 0, string.Join(" | ", host.Preguntas));
        Check("el cuadro: 2 trabes diseñadas, las dos cumplen, T25X50 en este libro y T30X60 en su copia; nada de T20X40 (sin frames), la columna ni la contratrabe (que se cuenta)",
            cuadro.StartsWith("2 trabes diseñadas con el detallador de CadLink", StringComparison.Ordinal) && cuadro.Contains(": 2 cumplen y 0 no.", StringComparison.Ordinal)
            && cuadro.Contains("T25X50 (25 × 50 cm, 3 trabes): CUMPLE", StringComparison.Ordinal) && cuadro.Contains("T30X60 (30 × 60 cm, 2 trabes): CUMPLE", StringComparison.Ordinal)
            && cuadro.Contains("→ en este libro (en lugar de la trabe de ejemplo de la hoja de la empresa)", StringComparison.Ordinal)
            && cuadro.Contains("→ TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T30X60.xlsm", StringComparison.Ordinal)
            && !cuadro.Contains("T20X40", StringComparison.Ordinal) && !cuadro.Contains("C50X50", StringComparison.Ordinal)
            && cuadro.Contains("Se saltó 1 contratrabe (CT40X80: 1)", StringComparison.Ordinal), cuadro);

        var copia = Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T30X60.xlsm");
        Check("una sola copia nueva, la de T30X60, avisada al anfitrión (para la memoria)",
            host.Copias.Count == 1 && host.Copias[0] == (copia, "T30X60", true) && Directory.GetFiles(carpeta, "*.xlsm").Length == 2,
            string.Join(" · ", host.Copias) + " · " + string.Join(" · ", Directory.GetFiles(carpeta).Select(Path.GetFileName)));

        // Este libro, guardado como lo guarda la App al terminar la macro, y la copia: cada uno con su trabe.
        calc.Guardar(libro);
        var huella = Huella(plantilla);

        foreach (var (archivo, seccion) in new[] { (libro, "T25X50"), (copia, "T30X60") })
        {
            var c = LibroCalculo.Abrir(archivo);
            var e = Envolvente(filas, seccion);
            var nombre = Path.GetFileName(archivo);
            Check($"{nombre}: Trabe = {seccion}, Ubicación = «{T(c.Valor("TRABE", 7, 6))}»",
                T(c.Valor("TRABE", 6, 6)) == seccion && T(c.Valor("TRABE", 7, 6)).StartsWith("Envolvente de " + Trabes.Count(t => t.Seccion == seccion) + " trabes (ETABS): ", StringComparison.Ordinal));
            var malos = new List<string>();

            void Igual(string celda, double esperado)
            {
                LibroConFormato.Referencia(celda, out var f, out var col);

                if (c.Valor("TRABE", f, col) is not double v || Math.Abs(v - esperado) > 1e-9 * Math.Max(1, Math.Abs(esperado)))
                {
                    malos.Add($"{celda} = {T(c.Valor("TRABE", f, col))} (se esperaba {esperado.ToString("R", Inv)})");
                }
            }

            Igual("F25", e[5]);
            Igual("F26", e[6]);
            Igual("F28", e[7]);
            Igual("F37", e[8]);
            Igual("F39", e[10]);
            Igual("F41", e[12]);
            Igual("F43", e[14]);
            Igual("F44", e[16]);

            for (var k = 0; k <= 10; k++)
            {
                Igual("AU" + (7 + k), e[18 + k]);
                Igual("AV" + (7 + k), e[29 + k]);
            }

            Check($"{nombre}: b, h, L, los momentos, los cortantes y la envolvente a décimos son los de sus trabes (la mayor de cada una)", malos.Count == 0, string.Join(" · ", malos.Take(6)));
            var fallas = Revisiones.Where(x => S(c, x).StartsWith("=>", StringComparison.Ordinal)).Select(x => $"{x}: {S(c, x)}").ToList();
            Check($"{nombre}: la hoja TRABE dice que cumple todas sus revisiones ({S(c, "AN20")}; {S(c, "AN21")}; {S(c, "AN29")})", fallas.Count == 0, string.Join(" · ", fallas));

            // El armado, el del detallador con los mismos datos.
            var m = MotorAMano(e);
            var t1 = m.Tramos[0];
            var esperado = DelMotor(m);
            var distintos = Distintos(c, esperado);

            // Con la torsión de la hoja de la empresa (Tu = 0.8 t·m, que no viene de ETABS), la hoja pide más piel que el motor
            // (AD130: Al/2 en los lados): es lo único que se ajusta, y el cuadro lo dice.
            var piel = c.Valor("TRABE", 99, 6) is double p99 ? p99 : 0;
            var ajuste = Bloque(cuadro, seccion);
            var soloPiel = distintos.All(x => x.StartsWith("F99 ", StringComparison.Ordinal)) && (distintos.Count == 0 || ajuste.Contains($"La hoja pidió más que el motor: piel del #{piel.ToString(Inv)}", StringComparison.Ordinal));
            var bastones = string.Join(", ", t1.BastonesDeLaPieza);
            var queDifiere = string.Join(" · ", distintos) + " · " + ajuste;
            Check($"{nombre}: el armado es el del detallador de vigas para los mismos datos (corridas {m.Superior}/{m.Inferior}, estribos {t1.Cortante.Estribo} «{t1.Cortante.FormatoCadLink}», " +
                  $"bastones {bastones}); la hoja solo pidió más piel por la torsión, y el cuadro lo dice", soloPiel, queDifiere);
            var varillas = new[] { "B66", "B67", "B70", "B71", "B77", "B81", "B85", "F99" }.Select(x => { LibroConFormato.Referencia(x, out var f, out var col); return c.Valor("TRABE", f, col); }).ToList();
            Check($"{nombre}: las varillas longitudinales son del #4 al #8 y el estribo del #3 al #5 (el #2 nunca: solo es de estribos de castillos)",
                varillas.All(v => v is double d && d >= 4 && d <= 8) && c.Valor("TRABE", 50, 6) is double est && est >= 3 && est <= 5, string.Join(" ", varillas.Select(T)));
            Check($"{nombre}: las cantidades de bastones son las fórmulas de la hoja (G77 {T(c.Valor("TRABE", 77, 7))}, G81 {T(c.Valor("TRABE", 81, 7))}, G85 {T(c.Valor("TRABE", 85, 7))})",
                new[] { 77, 81, 85 }.All(f => c.EsFormula("TRABE", f, 7)));
            Check($"{nombre}: sus macros son las de la empresa, byte por byte", Huella(archivo) == huella);
        }

        // Lo que la hoja TRABE de la copia no tiene de la trabe de este libro: parte de la hoja de antes.
        var cc = LibroCalculo.Abrir(copia);
        Check("la copia trae la hoja ETABS de este libro (la de siempre) y su TRABE solo lo de T30X60", T(cc.Valor("ETABS", 11, 2)) == T(calc.Valor("ETABS", 11, 2)));

        // El ingeniero cambia el diseño de la copia: las corridas de arriba del #8.
        var editada = LibroCalculo.Abrir(copia);
        editada.Escribir("TRABE", 66, 2, "8", out _);
        editada.Escribir("TRABE", 66, 7, "3", out _);
        editada.Guardar(copia);
        var antes = File.ReadAllBytes(copia);

        // DISEÑAR TODAS otra vez: ya tienen su diseño, no se toca nada.
        var host2 = new AnfitrionConCopias(carpeta, plantilla);
        var calc2 = LibroCalculo.Abrir(libro);
        var r2 = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarTodas, calc2, LibroConFormato.Abrir(libro), libro, host2, "ETABS");
        var cuadro2 = host2.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"DISEÑAR TODAS otra vez: las dos ya tienen su diseño y no se tocan, sin preguntar ({r2.Estado})",
            r2.Estado == EstadoMacro.Terminada && cuadro2.StartsWith("No se diseñó ninguna trabe: todas las del modelo ya tienen su diseño", StringComparison.Ordinal)
            && cuadro2.Contains("T25X50: en este libro", StringComparison.Ordinal) && cuadro2.Contains("T30X60: TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T30X60.xlsm", StringComparison.Ordinal)
            && host2.Preguntas.Count == 0 && host2.Copias.Count == 0 && File.ReadAllBytes(copia).SequenceEqual(antes), cuadro2);

        // Una sección nueva en el modelo: solo esa se diseña, en su copia; la editada se queda.
        var conOtra = Trabes.Append(new Trabe("6", "B5", "N1", "T35X70", 800, 1800, 30, 2_000_000)).ToArray();
        Modelo(conOtra);
        var host3 = new AnfitrionConCopias(carpeta, plantilla);
        var calc3 = LibroCalculo.Abrir(libro);
        var r3 = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarTodas, calc3, LibroConFormato.Abrir(libro), libro, host3, "ETABS");
        var cuadro3 = host3.Mensajes.LastOrDefault() ?? string.Empty;
        var nueva = Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T35X70.xlsm");
        Check($"con una sección nueva (T35X70), DISEÑAR TODAS diseña solo esa, en su copia, y dice cuáles ya tenían diseño ({r3.Estado})",
            r3.Estado == EstadoMacro.Terminada && cuadro3.StartsWith("1 trabe diseñada", StringComparison.Ordinal) && cuadro3.Contains("T35X70 (35 × 70 cm, 1 trabe):", StringComparison.Ordinal)
            && cuadro3.Contains("Ya tenían su diseño y no se tocaron", StringComparison.Ordinal) && host3.Copias.Count == 1 && host3.Copias[0].Ruta == nueva && File.Exists(nueva)
            && host3.Preguntas.Count == 0, cuadro3);
        Check("y el diseño editado (T30X60 con 3 Ø#8 arriba) se quedó como lo dejó el ingeniero",
            File.ReadAllBytes(copia).SequenceEqual(antes) && T(LibroCalculo.Abrir(copia).Valor("TRABE", 66, 2)) == "8");
        Check("este libro se quedó con su trabe (T25X50)", T(calc3.Valor("TRABE", 6, 6)) == "T25X50");
    }

    // ------------------------------------------------------------------ «es el ejemplo»

    /// <summary>
    /// Las celdas de TRABE que dicen cuál es la trabe: las que escribe un diseño (las de CeldasDeLaTrabe en CadLinkTrabes.bas,
    /// que las busca por sus etiquetas). Lo demás (f'c, apoyos, Tu…) no cuenta.
    /// </summary>
    private const string CeldasDeLaTrabe =
        "F6,F7,F25,F26,F28,F37,F38,F39,F40,F41,F42,F43,F44,F45,AU7:AV17,B66,G66,B67,G67,B70,G70,B71,G71,B77,G77,B81,G81,B85,G85,F50,X91,F99,F98";

    private static bool EsElEjemplo(LibroCalculo libro, LibroCalculo plantilla) =>
        DatosDeEjemplo.EsElEjemplo(libro, plantilla, "TRABE", DatosDeEjemplo.Celdas(CeldasDeLaTrabe));

    /// <summary>La regla de DatosDeEjemplo con el libro de trabes: qué cuenta como «todavía tiene la trabe de ejemplo».</summary>
    private static void ReglaDelEjemplo(string plantilla, string salida)
    {
        Console.WriteLine("[diseño de trabes] la regla de «todavía tiene la trabe de ejemplo» (DatosDeEjemplo)");
        var empresa = LibroCalculo.Abrir(plantilla);
        var copia = Path.Combine(salida, "trabes-ejemplo.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var c = LibroCalculo.Abrir(copia);
        Check("una copia nueva de la hoja de la empresa es el ejemplo (en sus celdas de trabe y en toda la hoja)",
            EsElEjemplo(c, empresa) && DatosDeEjemplo.EsElEjemplo(c, empresa, "TRABE") && DatosDeEjemplo.EsElEjemplo(copia, plantilla, "TRABE", CeldasDeLaTrabe));

        c.Escribir("TRABE", 46, 6, "0", out _);
        c.Escribir("TRABE", 10, 6, "300", out _);
        Check("con Tu = 0 y f'c = 300 (datos de la obra, no de la trabe) sigue siendo la trabe de ejemplo; la hoja entera ya no",
            EsElEjemplo(c, empresa) && DatosDeEjemplo.Diferencia(c, empresa, "TRABE") == "TRABE!F10 = 300 (la hoja de la empresa: 250)",
            DatosDeEjemplo.Diferencia(c, empresa, "TRABE") ?? "(igual)");

        c.Escribir("TRABE", 25, 6, "30", out _);
        var d = DatosDeEjemplo.Diferencia(c, empresa, "TRABE", DatosDeEjemplo.Celdas(CeldasDeLaTrabe));
        Check($"con b = 30 ya es una trabe del ingeniero («{d}»)", d == "TRABE!F25 = 30 (la hoja de la empresa: 25)");

        var c2 = LibroCalculo.Abrir(copia);
        c2.Escribir("TRABE", 43, 6, "=17.304", out _);
        var d2 = DatosDeEjemplo.Diferencia(c2, empresa, "TRABE", DatosDeEjemplo.Celdas(CeldasDeLaTrabe));
        Check($"una fórmula escrita donde la hoja de la empresa tiene un dato, aunque dé lo mismo, ya es del ingeniero («{d2}»)",
            d2 == "TRABE!F43 tiene la fórmula =17.304 (la hoja de la empresa: 17.304)");

        var c3 = LibroCalculo.Abrir(copia);
        c3.Escribir("TRABE", 6, 6, "  " + T(empresa.Valor("TRABE", 6, 6)) + " ", out _);
        Check("los espacios de las orillas de un texto no cuentan", EsElEjemplo(c3, empresa));
        Check("un libro sin la hoja TRABE no es el ejemplo (no se sabe)",
            DatosDeEjemplo.Diferencia(c, empresa, "NO EXISTE") == "el libro no tiene la hoja NO EXISTE");
        Check("«F6, $F$7; AU7:AV17» se lee como 3 rangos (24 celdas)",
            DatosDeEjemplo.Celdas("F6, $F$7; AU7:AV17") is { Count: 3 } rs && rs.Sum(r => (r.Fila2 - r.Fila1 + 1) * (r.Columna2 - r.Columna1 + 1)) == 24);
    }

    // ------------------------------------------------------------------ DISEÑAR TRABE y AGREGAR TRABE

    private static void DisenarUnaYAgregar(string plantilla, string salida)
    {
        Console.WriteLine("[diseño de trabes] DISEÑAR TRABE (la lista y una escogida) y AGREGAR TRABE");
        Modelo(Trabes);
        var empresa = LibroCalculo.Abrir(plantilla);
        var carpeta = CarpetaLimpia(Path.Combine(salida, "diseño-una"));
        var libro = Path.Combine(carpeta, Libro);
        File.Copy(plantilla, libro);
        var calc = LibroCalculo.Abrir(libro);
        var host = new AnfitrionConCopias(carpeta, plantilla);
        host.Respuestas.Enqueue("2");
        var r = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarUna, calc, LibroConFormato.Abrir(libro), libro, host, "TRABE");
        var lista = host.Pedidos.FirstOrDefault() ?? string.Empty;
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"DISEÑAR TRABE terminó ({r.Estado})", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde} · {string.Join(" | ", host.Mensajes)}");
        Check("la lista: las secciones usadas, con b × h, cuántas trabes y sus pisos; ni la definida sin frames ni la contratrabe ni la columna",
            lista.Contains("1) T25X50 · 25 × 50 cm · 3 trabes en AZOTEA, N1", StringComparison.Ordinal) && lista.Contains("2) T30X60 · 30 × 60 cm · 2 trabes en AZOTEA, N1", StringComparison.Ordinal)
            && !lista.Contains("3)", StringComparison.Ordinal) && !lista.Contains("T20X40", StringComparison.Ordinal) && !lista.Contains("CT40X80", StringComparison.Ordinal), lista);
        Check("se diseñó solo la escogida (T30X60), sin preguntar, en este libro (tenía la trabe de ejemplo): ninguna copia",
            host.Preguntas.Count == 0 && host.Copias.Count == 0 && T(calc.Valor("TRABE", 6, 6)) == "T30X60" && Directory.GetFiles(carpeta, "*.xlsm").Length == 1
            && cuadro.StartsWith("1 trabe diseñada", StringComparison.Ordinal) && cuadro.Contains("→ en este libro (en lugar de la trabe de ejemplo", StringComparison.Ordinal),
            cuadro + " · " + string.Join(" | ", host.Preguntas));
        Check("y el libro ya no es el ejemplo", !EsElEjemplo(calc, empresa));
        calc.Guardar(libro);

        // Volver a diseñar la escogida pregunta (lo editado se perdería); con «No», nada cambia.
        var calc2 = LibroCalculo.Abrir(libro);
        var host2 = new AnfitrionConCopias(carpeta, plantilla);
        host2.Respuestas.Enqueue("T30X60");
        host2.Botones.Enqueue(7);
        var r2 = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarUna, calc2, LibroConFormato.Abrir(libro), libro, host2, "TRABE");
        Check("escoger por su nombre la que ya tiene diseño (en este libro) pregunta antes, y con «No» el libro no cambia",
            r2.Estado == EstadoMacro.Terminada && host2.Preguntas.Count == 1 && host2.Preguntas[0].Contains("La trabe T30X60 ya tiene su diseño (en este libro)", StringComparison.Ordinal)
            && DatosDeEjemplo.Diferencia(calc2, LibroCalculo.Abrir(libro), "TRABE") is null && host2.Copias.Count == 0
            && (host2.Pedidos.FirstOrDefault() ?? string.Empty).Contains("2) T30X60 · 30 × 60 cm · 2 trabes en AZOTEA, N1 (ya diseñada: en este libro)", StringComparison.Ordinal),
            string.Join(" | ", host2.Preguntas));

        // Otra desde este libro, que ya tiene una trabe del modelo: va a su copia, sin preguntar, y este libro se queda con la suya.
        var host3 = new AnfitrionConCopias(carpeta, plantilla);
        host3.Respuestas.Enqueue("1");
        var r3 = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarUna, calc2, LibroConFormato.Abrir(libro), libro, host3, "TRABE");
        var copia = Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T25X50.xlsm");
        Check($"desde un libro con una trabe del modelo, DISEÑAR TRABE (T25X50) va a su copia sin preguntar y el libro no cambia ({r3.Estado})",
            r3.Estado == EstadoMacro.Terminada && host3.Preguntas.Count == 0 && host3.Copias.Count == 1 && host3.Copias[0] == (copia, "T25X50", true)
            && T(LibroCalculo.Abrir(copia).Valor("TRABE", 6, 6)) == "T25X50" && DatosDeEjemplo.Diferencia(calc2, LibroCalculo.Abrir(libro), "TRABE") is null,
            string.Join(" | ", host3.Mensajes));

        // AGREGAR TRABE desde un libro que ya tiene una trabe: un libro nuevo con la hoja de la empresa y el nombre que se escribe.
        var host4 = new AnfitrionConCopias(carpeta, plantilla);
        var r4 = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.AgregarUna, calc2, LibroConFormato.Abrir(libro), libro, host4, "TRABE");
        var agregada = Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T-2.xlsm");
        var nuevo = File.Exists(agregada) ? LibroCalculo.Abrir(agregada) : null;
        Check($"AGREGAR TRABE desde un libro con su trabe propone «T-2» (ya hay una copia), hace su libro con la hoja de la empresa y ese nombre en «Trabe =», «Ubicación =» en blanco ({r4.Estado})",
            r4.Estado == EstadoMacro.Terminada && (host4.Pedidos.FirstOrDefault() ?? string.Empty).StartsWith("Nombre de la trabe nueva", StringComparison.Ordinal)
            && host4.Copias.Count == 1 && host4.Copias[0] == (agregada, "T-2", true) && nuevo is not null && T(nuevo.Valor("TRABE", 6, 6)) == "T-2"
            && T(nuevo.Valor("TRABE", 7, 6)).Length == 0 && Igual(nuevo.Valor("TRABE", 37, 6), empresa.Valor("TRABE", 37, 6))
            && Igual(nuevo.Valor("TRABE", 66, 2), empresa.Valor("TRABE", 66, 2)) && Huella(agregada) == Huella(plantilla) && !EsElEjemplo(nuevo, empresa)
            && T(calc2.Valor("TRABE", 6, 6)) == "T30X60",
            string.Join(" | ", host4.Mensajes) + " · " + string.Join(" · ", host4.Copias));

        // Un nombre que ya está no se repite.
        var host5 = new AnfitrionConCopias(carpeta, plantilla);
        host5.Respuestas.Enqueue("T25X50");
        MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.AgregarUna, calc2, LibroConFormato.Abrir(libro), libro, host5, "TRABE");
        Check("AGREGAR TRABE con un nombre que ya tiene otra copia lo dice y no hace nada",
            host5.Copias.Count == 0 && (host5.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("Ya hay una trabe que se llama «T25X50»", StringComparison.Ordinal), string.Join(" | ", host5.Mensajes));

        // AGREGAR TRABE desde un libro con la trabe de ejemplo: la trabe nueva es la de ese libro, y ya no es el ejemplo.
        var carpeta2 = CarpetaLimpia(Path.Combine(salida, "diseño-agregar-aqui"));
        var libro2 = Path.Combine(carpeta2, Libro);
        File.Copy(plantilla, libro2);
        var calc4 = LibroCalculo.Abrir(libro2);
        var host6 = new AnfitrionConCopias(carpeta2, plantilla);
        var r6 = MacrosDelLibro.Leer(libro2).Correr(MacrosDeCadLink.AgregarUna, calc4, LibroConFormato.Abrir(libro2), libro2, host6, "TRABE");
        var datos = new[] { "F25", "F26", "F28", "F37", "F43", "B66", "G66", "F50", "AU7", "F10", "F46" };
        var iguales = datos.All(x => { LibroConFormato.Referencia(x, out var f, out var col); return Igual(calc4.Valor("TRABE", f, col), empresa.Valor("TRABE", f, col)); });
        Check($"AGREGAR TRABE desde un libro con la trabe de ejemplo: la trabe «T-1» va en él (sin copia), «Ubicación =» en blanco y lo demás con los datos de la hoja de la empresa ({r6.Estado})",
            r6.Estado == EstadoMacro.Terminada && host6.Copias.Count == 0 && Directory.GetFiles(carpeta2, "*.xlsm").Length == 1 && T(calc4.Valor("TRABE", 6, 6)) == "T-1"
            && T(calc4.Valor("TRABE", 7, 6)).Length == 0 && iguales && host6.Preguntas.Count == 0
            && (host6.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("Trabe «T-1» agregada en este libro, en lugar de la trabe de ejemplo", StringComparison.Ordinal),
            string.Join(" | ", host6.Mensajes));
        Check("y queda marcada como suya: ya no es el ejemplo (su «Trabe =»)",
            DatosDeEjemplo.Diferencia(calc4, empresa, "TRABE", DatosDeEjemplo.Celdas(CeldasDeLaTrabe)) is { } d6 && d6.StartsWith("TRABE!F6 = «T-1»", StringComparison.Ordinal));
        calc4.Guardar(libro2);
        Check("guardado, sus macros son las de la empresa, byte por byte", Huella(libro2) == Huella(plantilla));

        // DISEÑAR TODAS desde ese libro (una trabe llenada a mano): no se toca; todas van en copias, sin preguntar.
        var calc5 = LibroCalculo.Abrir(libro2);
        var host7 = new AnfitrionConCopias(carpeta2, plantilla);
        var r7 = MacrosDelLibro.Leer(libro2).Correr(MacrosDeCadLink.DisenarTodas, calc5, LibroConFormato.Abrir(libro2), libro2, host7, "ETABS");
        var cuadro7 = host7.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"DISEÑAR TODAS desde un libro con una trabe hecha con AGREGAR TRABE: las dos trabes del modelo en copias, sin preguntar, y el libro no cambia ({r7.Estado})",
            r7.Estado == EstadoMacro.Terminada && host7.Preguntas.Count == 0 && host7.Copias.Count == 2 && host7.Copias.All(x => x.Nueva)
            && DatosDeEjemplo.Diferencia(calc5, LibroCalculo.Abrir(libro2), "TRABE") is null
            && cuadro7.StartsWith("2 trabes diseñadas", StringComparison.Ordinal) && !cuadro7.Contains("→ en este libro", StringComparison.Ordinal)
            && cuadro7.Contains("Este libro tiene una trabe llenada a mano («Trabe = T-1»; TRABE!F6 = «T-1»", StringComparison.Ordinal), cuadro7);

        // Un libro con la trabe de ejemplo editada a mano (b = 35, el nombre de la plantilla): tampoco se toca.
        var carpeta3 = CarpetaLimpia(Path.Combine(salida, "diseño-editada"));
        var libro3 = Path.Combine(carpeta3, Libro);
        File.Copy(plantilla, libro3);
        var calc6 = LibroCalculo.Abrir(libro3);
        calc6.Escribir("TRABE", 25, 6, "35", out _);
        var host8 = new AnfitrionConCopias(carpeta3, plantilla);
        var r8 = MacrosDelLibro.Leer(libro3).Correr(MacrosDeCadLink.DisenarTodas, calc6, LibroConFormato.Abrir(libro3), libro3, host8, "ETABS");
        var cuadro8 = host8.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"DISEÑAR TODAS desde un libro con la trabe de ejemplo editada (b = 35): no se toca, las dos en copias, sin preguntar ({r8.Estado})",
            r8.Estado == EstadoMacro.Terminada && host8.Preguntas.Count == 0 && host8.Copias.Count == 2 && Igual(calc6.Valor("TRABE", 25, 6), 35.0)
            && Igual(calc6.Valor("TRABE", 6, 6), empresa.Valor("TRABE", 6, 6)) && Igual(calc6.Valor("TRABE", 37, 6), empresa.Valor("TRABE", 37, 6))
            && cuadro8.Contains("TRABE!F25 = 35 (la hoja de la empresa: 25)", StringComparison.Ordinal), cuadro8);

        // Sin dónde poner las copias (otro anfitrión), los botones lo dicen y no hacen nada.
        var sinCopias = new Anfitrion();
        MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarTodas, calc2, LibroConFormato.Abrir(libro), libro, sinCopias, "ETABS");
        Check("un anfitrión que no hace copias: DISEÑAR TODAS lo dice y no lee el modelo",
            (sinCopias.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("Aquí CadLink no puede hacer copias de este libro", StringComparison.Ordinal));

        // Sin hoja de la empresa conocida: no se sabe si es el ejemplo, y no se escribe encima.
        var carpeta4 = CarpetaLimpia(Path.Combine(salida, "diseño-sin-plantilla"));
        var libro4 = Path.Combine(carpeta4, Libro);
        File.Copy(plantilla, libro4);
        var calc7 = LibroCalculo.Abrir(libro4);
        var host9 = new AnfitrionConCopias(carpeta4, null);
        var r9 = MacrosDelLibro.Leer(libro4).Correr(MacrosDeCadLink.DisenarTodas, calc7, LibroConFormato.Abrir(libro4), libro4, host9, "ETABS");
        Check($"sin la hoja de la empresa (otro anfitrión), el libro no se toca y las dos van en copias ({r9.Estado})",
            r9.Estado == EstadoMacro.Terminada && host9.Copias.Count == 2 && host9.Preguntas.Count == 0 && DatosDeEjemplo.Diferencia(calc7, empresa, "TRABE") is null,
            host9.Mensajes.LastOrDefault() ?? string.Empty);
    }

    // ------------------------------------------------------------------ con una memoria abierta

    /// <summary>
    /// Como la App con una memoria abierta: la copia de trabajo del libro de trabes en la carpeta «hojas» de la memoria (la hoja
    /// de la empresa, con su trabe de ejemplo) y su sección; cada copia nueva entra a la memoria con la suya. Después de DISEÑAR
    /// TODAS, ninguna sección de la memoria tiene la trabe de ejemplo.
    /// </summary>
    private static void EnLaMemoria(string plantilla, string salida)
    {
        Console.WriteLine("[diseño de trabes] DISEÑAR TODAS con una memoria abierta: ninguna sección con la trabe de ejemplo");
        Modelo(Trabes);
        var empresa = LibroCalculo.Abrir(plantilla);
        var mem = CarpetaLimpia(Path.Combine(salida, "diseño-memoria"));
        var p = EditorMemoria.Nueva();
        var entrada = CatalogoMemoria.Buscar("trabes")!;
        var rel = ExportadorExcel.CopiarPlantilla(plantilla, mem);
        EditorMemoria.AgregarHoja(p, entrada, rel, new[] { "TRABE" }, entrada.Titulo, entrada.Capitulo);
        var libro = ArchivoMemoria.Absoluta(mem, rel);
        var hojas = Path.Combine(mem, ArchivoMemoria.CarpetaHojas);
        var host = new AnfitrionConCopias(hojas, plantilla)
        {
            AlAgregar = ruta => EditorMemoria.AgregarHoja(p, entrada, ArchivoMemoria.Relativa(mem, ruta), new[] { "TRABE" }, entrada.Titulo, entrada.Capitulo),
        };

        bool ConEjemplo(SeccionMemoria s) => s.Fuente is { } f && EsElEjemplo(LibroCalculo.Abrir(ArchivoMemoria.Absoluta(mem, f.Archivo)), empresa);
        Check("antes: la memoria tiene una sección de trabes, con la trabe de ejemplo", p.Secciones.Count(s => s.Fuente is not null) == 1 && p.Secciones.Count(ConEjemplo) == 1);

        var calc = LibroCalculo.Abrir(libro);
        var r = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarTodas, calc, LibroConFormato.Abrir(libro), libro, host, "ETABS");
        calc.Guardar(libro);                       // como la App al terminar la macro
        var conFuente = p.Secciones.Where(s => s.Fuente is not null).ToList();
        var trabes = conFuente.Select(s => T(LibroCalculo.Abrir(ArchivoMemoria.Absoluta(mem, s.Fuente!.Archivo)).Valor("TRABE", 6, 6))).ToList();
        var cuales = string.Join(" y ", trabes);
        Check($"después: dos secciones, una por trabe del modelo ({cuales}), y ninguna con la trabe de ejemplo ({r.Estado})",
            r.Estado == EstadoMacro.Terminada && host.Preguntas.Count == 0 && conFuente.Count == 2 && trabes.SequenceEqual(new[] { "T25X50", "T30X60" })
            && !conFuente.Any(ConEjemplo), string.Join(" | ", host.Mensajes));

        // Otra copia de trabajo con la trabe de ejemplo («Copia nueva»), cuando todas las trabes del modelo ya tienen su libro: no
        // hay trabe nueva que poner en ella, así que se queda como está, y el cuadro lo dice.
        var rel2 = ExportadorExcel.CopiarPlantilla(plantilla, mem);
        EditorMemoria.AgregarHoja(p, entrada, rel2, new[] { "TRABE" }, entrada.Titulo, entrada.Capitulo);
        var libro2 = ArchivoMemoria.Absoluta(mem, rel2);
        var calc2 = LibroCalculo.Abrir(libro2);
        var host2 = new AnfitrionConCopias(hojas, plantilla);
        var r2 = MacrosDelLibro.Leer(libro2).Correr(MacrosDeCadLink.DisenarTodas, calc2, LibroConFormato.Abrir(libro2), libro2, host2, "ETABS");
        var cuadro2 = host2.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"desde otra copia con la trabe de ejemplo, si todas ya tienen su libro: nada se diseña y el cuadro dice que esa copia sigue con el ejemplo ({r2.Estado})",
            r2.Estado == EstadoMacro.Terminada && host2.Copias.Count == 0 && host2.Preguntas.Count == 0 && EsElEjemplo(calc2, empresa)
            && cuadro2.StartsWith("No se diseñó ninguna trabe", StringComparison.Ordinal)
            && cuadro2.Contains("Este libro todavía tiene la trabe de ejemplo de la hoja de la empresa: todas las trabes del modelo ya tienen su libro.", StringComparison.Ordinal), cuadro2);
    }

    // ------------------------------------------------------------------ DISEÑAR TODAS (SAP2000)

    private static void DisenarTodasEnSap2000(string plantilla, string salida, Dictionary<string, object?[]> filas)
    {
        Console.WriteLine("[diseño de trabes] DISEÑAR TODAS LAS TRABES con el modelo de SAP2000");
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Simulador.Cerrado = true;                  // ETABS cerrado
        Sap.SimuladorSap.Reiniciar();
        Sap.ModeloSapDeAcero.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.Bloqueado = true;
        Sap.SimuladorSap.Unidades = Sap.eUnits.kip_in_F;
        var secciones = Sap.ModeloSapDeAcero.Secciones;
        secciones.Add(new("T25X50", Sap.eFramePropType.Rectangular, "CONC250", "TRABE DE CONCRETO", 50, 25, 1250, 260_417));
        secciones.Add(new("T20X40", Sap.eFramePropType.Rectangular, "CONC250", "TRABE DE CONCRETO", 40, 20, 800, 106_667));
        secciones.Add(new("CT40X80", Sap.eFramePropType.Rectangular, "CONC250", "CONTRATRABE DE CONCRETO", 80, 40, 3200, 1_706_667));
        Sap.ModeloSapDeAcero.Combinaciones.AddRange(new[] { EnvX, EnvY, Grav });
        var sapTrabes = new[] { new Trabe("101", "101", "Z = 3.00 m", "T25X50", 600, 0, 20, 600_000), new Trabe("102", "102", "Z = 3.00 m", "T25X50", 500, 600, 18, 500_000) };

        foreach (var t in sapTrabes.Append(new Trabe("103", "103", "Z = 0.00 m", "CT40X80", 600, 1200, 60, 3_000_000)))
        {
            var z = t.Seccion == "CT40X80" ? 0 : 300;
            Sap.SimuladorSap.Nudos.Add(("i" + t.Nombre, 0, t.Y / 100, z / 100.0));
            Sap.SimuladorSap.Nudos.Add(("j" + t.Nombre, t.Largo / 100, t.Y / 100, z / 100.0));
            Sap.SimuladorSap.Barras.Add((t.Nombre, "i" + t.Nombre, "j" + t.Nombre));
            Sap.ModeloSapDeAcero.SeccionDeBarra[t.Nombre] = (t.Seccion, string.Empty);

            foreach (var (combo, paso, x, v2, m3) in Curvas(t))
            {
                Sap.ModeloSapDeAcero.Fuerzas.Add(new(t.Nombre, x, combo, paso, 0, v2, m3));
            }
        }

        var carpeta = CarpetaLimpia(Path.Combine(salida, "diseño-sap2000"));
        var libro = Path.Combine(carpeta, Libro);
        File.Copy(plantilla, libro);
        var calc = LibroCalculo.Abrir(libro);

        // Sin la torsión de ejemplo de la hoja de la empresa (Tu = 0.8 t·m): el armado es el del motor tal cual. Tu es un dato
        // de la obra y no de la trabe: el libro sigue teniendo la trabe de ejemplo, y el diseño va en él con Tu = 0.
        calc.Escribir("TRABE", 46, 6, "0", out _);
        var host = new AnfitrionConCopias(carpeta, plantilla);
        var r = MacrosDelLibro.Leer(libro).Correr(MacrosDeCadLink.DisenarTodas, calc, LibroConFormato.Abrir(libro), libro, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Console.WriteLine("        " + cuadro.Replace("\n", "\n        ", StringComparison.Ordinal));
        calc.Guardar(libro);
        var copia = libro;
        Check($"con SAP2000: una sola trabe (T25X50, la usada), sin preguntar, en este libro (tenía la trabe de ejemplo, con Tu = 0) y sin copias ({r.Estado})",
            r.Estado == EstadoMacro.Terminada && cuadro.StartsWith("1 trabe diseñada", StringComparison.Ordinal) && cuadro.Contains("con lo que dice el modelo de SAP2000", StringComparison.Ordinal)
            && cuadro.Contains("T25X50 (25 × 50 cm, 2 trabes): CUMPLE", StringComparison.Ordinal) && !cuadro.Contains("T20X40", StringComparison.Ordinal)
            && cuadro.Contains("Se saltó 1 contratrabe (CT40X80: 1)", StringComparison.Ordinal) && host.Copias.Count == 0 && host.Preguntas.Count == 0
            && cuadro.Contains("→ en este libro", StringComparison.Ordinal) && Igual(calc.Valor("TRABE", 46, 6), 0.0), $"{r.Mensaje} en {r.Donde} · {cuadro}");
        Check("SAP2000 se quedó con sus unidades (kip-in) y los resultados se pidieron en kgf-cm",
            Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Count > 0 && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.All(u => u == Sap.eUnits.kgf_cm_C),
            string.Join(" ", Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Distinct()));

        if (File.Exists(copia))
        {
            var c = LibroCalculo.Abrir(copia);
            var fallas = Revisiones.Where(x => S(c, x).StartsWith("=>", StringComparison.Ordinal)).Select(x => $"{x}: {S(c, x)}").ToList();
            Check($"el libro: Trabe = T25X50, sus trabes por su elevación («{T(c.Valor("TRABE", 7, 6))}»), b × h = 25 × 50, L = 6 m y CUMPLE",
                T(c.Valor("TRABE", 6, 6)) == "T25X50" && T(c.Valor("TRABE", 7, 6)) == "Envolvente de 2 trabes (SAP2000): Z = 3.00 m 101, 102"
                && Igual(c.Valor("TRABE", 25, 6), 25.0) && Igual(c.Valor("TRABE", 26, 6), 50.0) && Igual(c.Valor("TRABE", 28, 6), 6.0) && fallas.Count == 0, string.Join(" · ", fallas));

            // Las barras 101 y 102 son como los frames 1 y 2 del modelo de ETABS: la misma envolvente, y el armado del motor sin ajustes.
            var e = new double[40];

            foreach (var j in new[] { 5, 6, 7, 8, 10, 12, 14, 16 }.Concat(Enumerable.Range(18, 22)))
            {
                e[j] = new[] { filas["1"], filas["2"] }.Max(f => Convert.ToDouble(f[j], Inv));
            }

            var envolvente = new[] { (37, 8), (39, 10), (41, 12), (43, 14), (44, 16) }.All(p => Igual(c.Valor("TRABE", p.Item1, 6), e[p.Item2]))
                             && Enumerable.Range(0, 11).All(k => Igual(c.Valor("TRABE", 7 + k, 47), e[18 + k]) && Igual(c.Valor("TRABE", 7 + k, 48), e[29 + k]));
            var m = MotorAMano(e, tu: 0);
            var distintos = Distintos(c, DelMotor(m));
            Check($"y su envolvente es la de las mismas trabes en ETABS, y su armado el del detallador sin ajustes (corridas {m.Superior}/{m.Inferior}, estribos {m.Tramos[0].Cortante.Estribo})",
                envolvente && distintos.Count == 0 && !cuadro.Contains("La hoja pidió más", StringComparison.Ordinal), string.Join(" · ", distintos));
        }

        Simulador.Cerrado = false;
        Sap.SimuladorSap.Reiniciar();
    }

    /// <summary>El armado que dice el detallador, en los datos de la hoja (Armado).</summary>
    private static double[] DelMotor(ArmadoDeVigaContinua m)
    {
        var t1 = m.Tramos[0];
        double Bas(Lecho l, UbicacionDeBaston u, double siNo) =>
            t1.BastonesDeLaPieza.FirstOrDefault(x => x.Lecho == l && (x.Ubicacion == u || (u != UbicacionDeBaston.Centro && x.Ubicacion == UbicacionDeBaston.AmbosExtremos)))?.Diametro.Octavos ?? siNo;
        double Otra(CorridoPropuesto c) => c.NIntermedias > 0 ? c.DiametroIntermedias.Octavos : c.DiametroEsquina.Octavos;
        return new[]
        {
            m.Superior.DiametroEsquina.Octavos, m.Superior.NEsquina, Otra(m.Superior), m.Superior.NIntermedias,
            m.Inferior.DiametroEsquina.Octavos, m.Inferior.NEsquina, Otra(m.Inferior), m.Inferior.NIntermedias,
            Bas(Lecho.Superior, UbicacionDeBaston.ExtremoIzquierdo, m.Superior.DiametroEsquina.Octavos), Bas(Lecho.Inferior, UbicacionDeBaston.Centro, m.Inferior.DiametroEsquina.Octavos),
            Bas(Lecho.Superior, UbicacionDeBaston.ExtremoDerecho, m.Superior.DiametroEsquina.Octavos), t1.Cortante.Estribo.Octavos, t1.Cortante.Ramas,
            t1.PielPorCara > 0 && t1.Piel is not null ? t1.Piel.Octavos : 4,
        };
    }

    /// <summary>Los datos del armado de la hoja que no son los del motor: «F99 = 4 (motor 3)».</summary>
    private static List<string> Distintos(LibroCalculo c, double[] esperado)
    {
        var hoja = Armado.Select(x => { LibroConFormato.Referencia(x, out var f, out var col); return c.Valor("TRABE", f, col); }).ToList();
        return Armado.Select((x, i) => (x, i)).Where(p => hoja[p.i] is not double v || Math.Abs(v - esperado[p.i]) > 1e-9)
            .Select(p => $"{p.x} = {T(hoja[p.i])} (motor {esperado[p.i].ToString(Inv)})").ToList();
    }

    /// <summary>Lo que dice el cuadro de una trabe (su renglón y los que siguen, hasta la siguiente).</summary>
    private static string Bloque(string cuadro, string seccion)
    {
        cuadro = cuadro.Replace("\r\n", "\n", StringComparison.Ordinal);
        var i = cuadro.IndexOf("  " + seccion + " (", StringComparison.Ordinal);

        if (i < 0)
        {
            return string.Empty;
        }

        var j = cuadro.IndexOf("\n  T", i + 3, StringComparison.Ordinal);
        var k = cuadro.IndexOf("\n\n", i, StringComparison.Ordinal);
        var fin = new[] { j, k, cuadro.Length }.Where(x => x > i).Min();
        return cuadro[i..fin];
    }

    // ------------------------------------------------------------------ utilidades

    private static string CarpetaLimpia(string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    private static string Huella(string libro)
    {
        using var z = ZipFile.OpenRead(libro);
        using var s = z.GetEntry("xl/vbaProject.bin")!.Open();
        return Convert.ToHexString(SHA256.HashData(s));
    }

    private static string S(LibroCalculo c, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var col);
        return c.Valor("TRABE", f, col) is string s ? s.Trim() : string.Empty;
    }

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Igual(object? a, object? b) =>
        a is double x && b is double y ? Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Abs(y)) : T(a) == T(b);
}

/// <summary>
/// El anfitrión de la prueba con copias, como la App: la carpeta de las copias (la de la memoria o la de las sueltas), la
/// hoja de la empresa y el aviso de cada copia; contesta las preguntas y los InputBox con lo que la prueba ponga en cola.
/// </summary>
internal sealed class AnfitrionConCopias : IAnfitrionVba
{
    private readonly Anfitrion _a = new();
    private readonly string _carpeta;
    private readonly string? _plantilla;

    public AnfitrionConCopias(string carpeta, string? plantilla)
    {
        _carpeta = carpeta;
        _plantilla = plantilla;
    }

    public List<string> Mensajes => _a.Mensajes;

    public List<string> Bitacora => _a.Bitacora;

    /// <summary>Los cuadros con Sí/No (lo que preguntó la macro).</summary>
    public List<string> Preguntas { get; } = new();

    /// <summary>Los InputBox (su texto).</summary>
    public List<string> Pedidos { get; } = new();

    /// <summary>Lo que se contesta a los InputBox, en orden (sin nada: lo que propone la macro).</summary>
    public Queue<string?> Respuestas { get; } = new();

    /// <summary>El botón que se pulsa en las preguntas, en orden (sin nada: «Sí»).</summary>
    public Queue<int> Botones { get; } = new();

    public List<(string Ruta, string Nombre, bool Nueva)> Copias { get; } = new();

    public int Mensaje(string texto, int botones, string titulo)
    {
        if ((botones & 7) is 3 or 4)
        {
            Preguntas.Add(texto);
            return Botones.Count > 0 ? Botones.Dequeue() : 6;
        }

        return _a.Mensaje(texto, botones, titulo);
    }

    public string? Pedir(string texto, string titulo, string porOmision)
    {
        Pedidos.Add(texto);
        return Respuestas.Count > 0 ? Respuestas.Dequeue() : porOmision;
    }

    public void Estado(string? texto) => _a.Estado(texto);

    public void Anotar(string linea) => _a.Anotar(linea);

    public void Esperar() => _a.Esperar();

    public ObjetoExterno? Crear(string clase) => _a.Crear(clase);

    public ObjetoExterno? Obtener(string? ruta, string? clase) => _a.Obtener(ruta, clase);

    public Type? Tipo(string nombre) => _a.Tipo(nombre);

    public IEnumerable<Type> QuienDeclara(string miembro) => _a.QuienDeclara(miembro);

    public void AlTerminar() => _a.AlTerminar();

    public string? CarpetaDeCopias() => _carpeta;

    public string? PlantillaDelLibro() => _plantilla;

    /// <summary>Lo que hace la App con una copia nueva (con memoria abierta: la agrega a la memoria con su sección).</summary>
    public Action<string>? AlAgregar { get; init; }

    public void CopiaLista(string ruta, string nombre, bool nueva)
    {
        Copias.Add((ruta, nombre, nueva));

        if (nueva)
        {
            AlAgregar?.Invoke(ruta);
        }
    }
}
