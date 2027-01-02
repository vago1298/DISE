using System.Globalization;
using System.IO.Compression;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LA MACRO DE ETABS DEL LIBRO VIGA HSS - NTC 2023, CORRIDA POR CADLINK CONTRA EL ETABS DE PRUEBA
//
//  «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)» de la hoja VIGA OR (módulo ETABS_VigasOR, LeerVigasOR_ETABS),
//  sin tocarla, en el intérprete de CadLink, sobre una copia del libro que subió el usuario. El modelo:
//    - tres vigas OR seleccionadas: B20, horizontal, HSS6X6X1/4; B21, inclinada (12°, la cuerda de una
//      cubierta), HSS8X4X1/4, con compresión y las fuerzas mayores; y B40, un tubo de 13 × 9 cm que no
//      está en IMCA5;
//    - y lo que se omite y se dice: una columna HSS (vertical: ETABS la clasifica como Column) y una viga
//      IR (no es tubo);
//    - las combinaciones del grupo B que lee la macro, una con otros espacios en el modelo
//      («1.3CM+1.5CVMAX»), sin «ENVOL Y DIN» (falta y se avisa), y las del grupo A con fuerzas diez
//      veces mayores, para que se note si se usaran con el grupo B.
//  Lo esperado se calcula aquí con la regla de la macro (el índice |P|/R + |M3|/MRx + |M2|/MRy de cada
//  paso de cada combinación, con las resistencias de la hoja con el perfil de la primera viga y el claro
//  que tenía), de las fuerzas del modelo. Luego: el grupo A, nada que leer y el modelo sin analizar.
// ============================================================================

internal static class PruebaVigaHss
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "VIGA HSS - NTC 2023.xlsm";
    private const string Macro = "LeerVigasOR_ETABS";
    private const string Hoja = "VIGA OR";
    private const string Detalle = "ETABS";

    // Las combinaciones como están en el modelo. La macro pide «1.3 CM + 1.5 CVMAX» y la encuentra sin espacios.
    private const string GravB = "1.3CM+1.5CVMAX";
    private const string CargaMaxB = "1.4 CARGA MAX";
    private const string EnvX = "ENVOL X DIN";
    private const string CargaMaxA = "1.5 CARGA MAX";
    private const string GravA = "1.5CM + 1.7CVMAX";

    /// <summary>Una barra: su sección, sus extremos (cm), el momento de referencia M (kgf·cm) y la compresión P (kgf).</summary>
    private sealed record Barra(string Nombre, string Etiqueta, string Piso, string Seccion, double X1, double Y1, double Z1, double X2, double Y2, double Z2,
        double M = 0, double P = 0)
    {
        public double L => Math.Sqrt(Math.Pow(X2 - X1, 2) + Math.Pow(Y2 - Y1, 2) + Math.Pow(Z2 - Z1, 2));
    }

    private static readonly Barra[] Barras =
    {
        new("B20", "B20", "Story4", "HSS6X6X1/4", 0, 0, 300, 600, 0, 300, M: 150_000),
        new("C1", "C1", "Story4", "HSS6X6X1/4", 0, 0, 0, 0, 0, 300),
        new("B21", "B21", "Story4", "HSS8X4X1/4", 0, 500, 300, 800, 500, 470, M: 300_000, P: 2_000),
        new("B30", "B30", "Story4", "W12X26", 0, 800, 300, 600, 800, 300, M: 900_000),
        new("B40", "B40", "Story4", "TUBO13X9", 0, 1000, 300, 400, 1000, 300, M: 50_000),
    };

    private static readonly string[] Vigas = { "B20", "B21", "B40" };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Console.WriteLine($"[{Libro}] «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)» del libro, en CadLink");

        if (!File.Exists(plantilla))
        {
            Check($"el libro {Libro} está en Plantillas/Hojas", false);
            return;
        }

        var macros = MacrosDelLibro.Leer(plantilla);
        Check($"MacrosDelLibro.Revisar: CadLink corre «{Macro}» completo", macros.Revisar(Macro) is null, macros.Revisar(Macro) ?? string.Empty);
        var boton = BotonesMacro.Leer(plantilla).GetValueOrDefault(Hoja)?.FirstOrDefault();
        Check("la hoja VIGA OR trae su botón «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)» con esa macro (la vista de la hoja lo pinta)",
            boton is { Texto: "LEER VIGAS DE ETABS (LO MÁS CRÍTICO)" } && boton.Macro.EndsWith(Macro, StringComparison.Ordinal), $"{boton?.Texto} → {boton?.Macro}");

        GrupoB(plantilla, salida);
        GrupoA(plantilla, salida);
        NadaQueLeer(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static void Modelo(bool analizado = true)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeAcero.Reiniciar();
        ModeloFalsoDeTubos.Reiniciar();
        Simulador.Bloqueado = analizado;
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver

        // Las medidas de ETABS (cm): los tubos AISC con su espesor de diseño (0.233 in), uno que no está en IMCA5 y una IR.
        foreach (var (nombre, t3, t2, t) in new[] { ("HSS6X6X1/4", 15.24, 15.24, 0.5918), ("HSS8X4X1/4", 20.32, 10.16, 0.5918), ("TUBO13X9", 13.0, 9.0, 0.4) })
        {
            ModeloFalsoDeFuerzas.Secciones.Add(new ModeloFalsoDeFuerzas.SeccionFalsa(nombre, ModeloFalsoDeTubos.Tubo, t3, t2, "A500GrC"));
            ModeloFalsoDeTubos.Espesores[nombre] = (t, t);
        }

        ModeloFalsoDeFuerzas.Secciones.Add(new ModeloFalsoDeFuerzas.SeccionFalsa("W12X26", eFramePropType.I, 31.0, 16.5, "A992Fy50"));

        foreach (var c in new[] { GravB, CargaMaxB, EnvX, CargaMaxA, GravA, "CM+CVINST" })
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, c == EnvX ? 1 : 0, new List<(eCNameType, string, double)>()));
        }

        ModeloFalsoDeFuerzas.Casos.Add(("DEAD", eLoadCaseType.LinearStatic, 4));

        foreach (var b in Barras)
        {
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(b.Nombre, b.Etiqueta, b.Piso, b.Seccion, "I" + b.Nombre, "J" + b.Nombre,
                b.X1, b.Y1, b.Z1, b.X2, b.Y2, b.Z2));
            ModeloFalsoDeFuerzas.Fuerzas.AddRange(Fuerzas(b));
        }

        ModeloFalsoDeFuerzas.Seleccion.AddRange(Barras.Select(b => b.Nombre));
    }

    /// <summary>
    /// Lo que da FrameForce de una barra (kgf y kgf·cm; P negativa en compresión), en cinco estaciones: en las de gravedad, un momento
    /// de viga empotrada (−M en los extremos, +M/2 al centro) por el factor de la combinación, su cortante, la compresión y un poco
    /// de eje débil; en la envolvente, con sismo, dos pasos (Max y Min); las del grupo A, unas diez veces mayores.
    /// </summary>
    private static IEnumerable<ModeloFalsoDeFuerzas.Renglon> Fuerzas(Barra b)
    {
        var l = b.L;

        foreach (var (combo, k) in new[] { (GravB, 1.0), (CargaMaxB, 1.15), (CargaMaxA, 11.5), (GravA, 9.0), ("CM+CVINST", 0.7) })
        {
            for (var i = 0; i <= 4; i++)
            {
                var u = i / 4.0;
                var v2 = k * 6 * b.M * (1 - (2 * u)) / l;
                yield return new(b.Nombre, u * l, combo, string.Empty, -k * b.P, v2, 0.05 * v2, 0, 0.05 * k * b.M, k * b.M * ((6 * u * (1 - u)) - 1));
            }
        }

        foreach (var (paso, s) in new[] { ("Max", 1.0), ("Min", -1.0) })
        {
            for (var i = 0; i <= 4; i++)
            {
                var u = i / 4.0;
                var v2 = (0.8 * 6 * b.M * (1 - (2 * u)) / l) + (s * 0.8 * b.M / l);
                yield return new(b.Nombre, u * l, EnvX, paso, -(1 - (s * 0.4)) * b.P, v2, s * 0.6 * b.M / l, 0, s * 0.3 * b.M,
                    (0.8 * b.M * ((6 * u * (1 - u)) - 1)) + (s * 0.4 * b.M));
            }
        }
    }

    // ------------------------------------------------------------------ lo esperado

    private sealed record Critico(string Combo, double Pu, double Mx, double My, double VH, double VB, double Indice);

    /// <summary>
    /// Lo más crítico de una barra con la regla de la macro: de cada combinación (las del grupo que hay en el modelo) y cada paso,
    /// la compresión (o la tensión), el mayor |M3| y |M2| y el índice; el mayor índice gana. Los cortantes, los mayores de todo.
    /// </summary>
    private static Critico Esperado(Barra b, IReadOnlyList<string> combos, (double Rc, double Rt, double MRx, double MRy) r)
    {
        var mejor = (Combo: string.Empty, Pu: 0.0, Mx: 0.0, My: 0.0, I: -1.0);
        double vh = 0, vb = 0;

        foreach (var c in combos)
        {
            foreach (var g in Fuerzas(b).Where(x => x.Combinacion == c).GroupBy(x => x.Paso))
            {
                var (pMin, pMax) = (g.Min(x => x.P), g.Max(x => x.P));
                vh = Math.Max(vh, g.Max(x => Math.Abs(x.V2)));
                vb = Math.Max(vb, g.Max(x => Math.Abs(x.V3)));
                var (mx, my) = (g.Max(x => Math.Abs(x.M3)), g.Max(x => Math.Abs(x.M2)));
                var (pu, ix) = pMin < 0 ? (-pMin, (-pMin / r.Rc) + (mx / r.MRx) + (my / r.MRy)) : (-pMax, (pMax / r.Rt) + (mx / r.MRx) + (my / r.MRy));

                if (ix > mejor.I)
                {
                    mejor = (c + (g.Key.Length == 0 ? string.Empty : $" ({g.Key})"), pu, mx, my, ix);
                }
            }
        }

        return new Critico(mejor.Combo, mejor.Pu, mejor.Mx, mejor.My, vh, vb, mejor.I);
    }

    /// <summary>Las resistencias que lee la macro de la hoja: con el perfil de la primera viga y el claro que ya tenía la hoja.</summary>
    private static (double Rc, double Rt, double MRx, double MRy) Resistencias(string plantilla, string salida, string perfil)
    {
        var copia = Path.Combine(salida, "viga-hss-resistencias.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var c = LibroCalculo.Abrir(copia);
        c.Escribir(Hoja, 8, 3, perfil, out _);
        return (N(c, 134), N(c, 135), N(c, 86), N(c, 100));
    }

    private static double N(LibroCalculo c, int fila, int col = 3, string hoja = Hoja) => c.Valor(hoja, fila, col) is double d ? d : double.NaN;

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Cerca(object? v, double esperado) => v is double d && Math.Abs(d - esperado) <= 1e-6 * Math.Max(1, Math.Abs(esperado));

    // ------------------------------------------------------------------ las corridas

    private static (LibroCalculo Calc, Anfitrion Host, ResultadoMacro R, string Copia) Correr(string plantilla, string salida, string nombre, string? grupo = null)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);

        if (grupo is not null)
        {
            calc.Escribir(Hoja, 35, 3, grupo, out _);
        }

        var host = new Anfitrion();
        var r = MacrosDelLibro.Leer(copia).Correr(Macro, calc, LibroConFormato.Abrir(copia), copia, host, Hoja);
        return (calc, host, r, copia);
    }

    private static void GrupoB(string plantilla, string salida)
    {
        Modelo();
        var (calc, host, r, copia) = Correr(plantilla, salida, "viga-hss-grupo-b.xlsm");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"grupo B: la macro terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        Check("un solo cuadro, el del final", host.Mensajes.Count == 1, string.Join(" | ", host.Mensajes));
        Check($"ETABS se quedó con las unidades del modelo (t, m) y las fuerzas se pidieron en kgf-cm ({ModeloFalsoDeTubos.Llamadas} veces GetTube)",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0
            && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C) && ModeloFalsoDeTubos.Llamadas > 0,
            $"{Simulador.Unidades}; {string.Join(" ", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Distinct())}");

        // Lo esperado: el perfil de la primera viga (B20) en IMCA5, y con él las resistencias de la hoja.
        const string Perfil = "HSS - 6\" x 1/4\"";
        var res = Resistencias(plantilla, salida, Perfil);
        var combos = new[] { GravB, CargaMaxB, EnvX };
        var esperados = Vigas.Select(n => (Nombre: n, E: Esperado(Barras.First(b => b.Nombre == n), combos, res))).ToList();
        var rige = esperados.MaxBy(x => x.E.Indice);
        Check($"rige B21 (la inclinada, con su compresión), con «ENVOL X DIN (Min)»: índice {rige.E.Indice:0.000} con Rc = {res.Rc:0} kg, MRx = {res.MRx:0} kg·cm del perfil {Perfil}",
            rige.Nombre == "B21" && rige.E.Combo == EnvX + " (Min)", $"{rige.Nombre} {rige.E.Combo}");

        // VIGA OR: lo de la viga que rige, y los cortantes mayores de todas.
        var b21 = Barras.First(b => b.Nombre == "B21");
        var malos = new List<string>();

        void Dato(int fila, object esperado)
        {
            var v = calc.Valor(Hoja, fila, 3);
            var bien = esperado is double d ? Cerca(v, d) : T(v) == T(esperado);

            if (!bien)
            {
                malos.Add($"C{fila}: {T(v)} (se esperaba {T(esperado)})");
            }
        }

        Dato(7, "Lo más crítico de 3 vigas: B21/Story4");
        Dato(8, Perfil);
        Dato(36, Math.Round(b21.L, 1, MidpointRounding.ToEven));
        Dato(38, "CAPTURA");
        Dato(47, Math.Round(rige.E.Mx, 0, MidpointRounding.ToEven));
        Dato(48, Math.Round(rige.E.My, 0, MidpointRounding.ToEven));
        Dato(49, Math.Round(esperados.Max(x => x.E.VH), 0, MidpointRounding.ToEven));
        Dato(50, Math.Round(esperados.Max(x => x.E.VB), 0, MidpointRounding.ToEven));
        Dato(51, Math.Round(rige.E.Pu, 0, MidpointRounding.ToEven));
        Check("VIGA OR: identificación, perfil de IMCA5, claro de la inclinada (a lo largo de la barra), origen CAPTURA, Mux, Muy, Pu de la que rige y los cortantes mayores",
            malos.Count == 0, string.Join(" · ", malos));
        Check("la hoja se recalculó con lo leído: Mux de diseño = el capturado y su revisión de flexión CUMPLE",
            Cerca(calc.Valor(Hoja, 52, 3), N(calc, 47)) && T(calc.Valor(Hoja, 88, 4)) == "CUMPLE" && T(calc.Valor(Hoja, 141, 3)).Contains("claro 8.18 m", StringComparison.Ordinal),
            $"{T(calc.Valor(Hoja, 52, 3))} · {T(calc.Valor(Hoja, 88, 4))} · {T(calc.Valor(Hoja, 141, 3))}");

        // ETABS: un renglón por viga, en el orden de la selección, con la que rige marcada.
        var filas = new List<string>();

        for (var i = 0; i < Vigas.Length; i++)
        {
            var b = Barras.First(x => x.Nombre == Vigas[i]);
            var e = esperados[i].E;
            var f = 6 + i;
            var perfil = b.Seccion switch { "HSS6X6X1/4" => Perfil, "HSS8X4X1/4" => "HSS - 8\" x 4\" x 1/4\"", _ => string.Empty };
            var incl = Math.Atan(Math.Abs(b.Z2 - b.Z1) / Math.Max(Math.Sqrt(Math.Pow(b.X2 - b.X1, 2) + Math.Pow(b.Y2 - b.Y1, 2)), 1e-6)) * 180 / 3.14159265358979;
            var bien = T(calc.Valor(Detalle, f, 2)) == b.Etiqueta && T(calc.Valor(Detalle, f, 3)) == b.Piso && T(calc.Valor(Detalle, f, 4)) == b.Nombre
                       && T(calc.Valor(Detalle, f, 5)) == b.Seccion && T(calc.Valor(Detalle, f, 6)) == perfil && Cerca(calc.Valor(Detalle, f, 7), b.L)
                       && T(calc.Valor(Detalle, f, 8)) == e.Combo && Cerca(calc.Valor(Detalle, f, 9), e.Pu) && Cerca(calc.Valor(Detalle, f, 10), e.Mx)
                       && Cerca(calc.Valor(Detalle, f, 12), e.My) && Cerca(calc.Valor(Detalle, f, 14), e.VH) && Cerca(calc.Valor(Detalle, f, 15), e.VB)
                       && Cerca(calc.Valor(Detalle, f, 16), e.Indice) && Cerca(calc.Valor(Detalle, f, 18), incl)
                       && T(calc.Valor(Detalle, f, 17)) == (b.Nombre == rige.Nombre ? "<< RIGE" : string.Empty);

            if (!bien)
            {
                filas.Add($"renglón {f} ({b.Nombre}): " + string.Join(" | ", Enumerable.Range(2, 17).Select(c => T(calc.Valor(Detalle, f, c)))) +
                          $" · se esperaba {e.Combo} Pu {e.Pu} Mx {e.Mx} My {e.My} VH {e.VH:0.###} VB {e.VB:0.###} índice {e.Indice:0.#####} incl {incl:0.###}");
            }
        }

        Check("ETABS: un renglón por viga (B20, B21 y B40, en el orden de la selección) con su sección, su perfil de IMCA5 (el tubo de 13 × 9 no está), L, la combinación crítica, Pu, Mux, Muy, los cortantes, el índice, «<< RIGE» y la inclinación",
            filas.Count == 0 && T(calc.Valor(Detalle, 9, 2)).Length == 0, string.Join(" ;; ", filas));
        Check("ni la columna HSS (vertical, ETABS la clasifica como Column) ni la IR salen en ETABS",
            Enumerable.Range(6, 6).All(f => T(calc.Valor(Detalle, f, 2)) is not ("C1" or "B30")));
        Check("las fuerzas del grupo A (diez veces mayores) no se usaron con el grupo B",
            Enumerable.Range(6, 3).All(f => T(calc.Valor(Detalle, f, 8)) is var c && c != CargaMaxA && c != GravA));

        Console.WriteLine("        el cuadro: " + aviso.Replace("\r\n", " / ").Replace("\n", " / "));
        Check("el cuadro dice lo más crítico, las combinaciones del grupo que usó y la que falta",
            aviso.StartsWith("Lo más crítico de 3 viga(s), escrito en VIGA OR:", StringComparison.Ordinal)
            && aviso.Contains("B21/Story4, ENVOL X DIN (Min)", StringComparison.Ordinal)
            && aviso.Contains($"Combinaciones (grupo B): {GravB}, {CargaMaxB}, {EnvX}", StringComparison.Ordinal)
            && aviso.Contains("ATENCIÓN: no existen en el modelo y no se usaron: ENVOL Y DIN.", StringComparison.Ordinal), aviso);
        Check("y avisa el perfil de la primera, las secciones distintas, la columna, la IR y el tubo que no está en IMCA5",
            aviso.Contains($"Perfil: {Perfil}", StringComparison.Ordinal)
            && aviso.Contains("ATENCIÓN: las vigas tienen secciones distintas; se puso el perfil de la primera.", StringComparison.Ordinal)
            && aviso.Contains("1 barra(s) OR que ETABS clasifica como columnas se omitieron.", StringComparison.Ordinal)
            && aviso.Contains("1 barra(s) seleccionadas no son de sección tubular y se omitieron.", StringComparison.Ordinal)
            && aviso.Contains("Secciones de ETABS que no se encontraron en IMCA5: TUBO13X9.", StringComparison.Ordinal), aviso);

        // Guardado: con lo leído, y las macros del libro intactas.
        calc.Guardar(copia);
        var otra = LibroCalculo.Abrir(copia);
        Check("guardado: el libro se vuelve a abrir con lo que leyó de ETABS", T(otra.Valor(Hoja, 7, 3)) == "Lo más crítico de 3 vigas: B21/Story4" && T(otra.Valor(Detalle, 7, 17)) == "<< RIGE");
        Check("y el xl/vbaProject.bin del libro guardado es idéntico byte por byte al de la plantilla",
            Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")));
    }

    private static void GrupoA(string plantilla, string salida)
    {
        Modelo();
        var (calc, host, r, _) = Correr(plantilla, salida, "viga-hss-grupo-a.xlsm", grupo: "A");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        const string Perfil = "HSS - 6\" x 1/4\"";
        var res = Resistencias(plantilla, salida, Perfil);
        var e = Esperado(Barras.First(b => b.Nombre == "B21"), new[] { CargaMaxA, GravA, EnvX }, res);
        Check($"grupo A: la macro terminó y usó «1.5 CARGA MAX», «1.5CM + 1.7CVMAX» y la envolvente ({r.Estado})",
            r.Estado == EstadoMacro.Terminada && aviso.Contains($"Combinaciones (grupo A): {CargaMaxA}, {GravA}, {EnvX}", StringComparison.Ordinal)
            && aviso.Contains("ATENCIÓN: no existen en el modelo y no se usaron: ENVOL Y DIN.", StringComparison.Ordinal), $"{r.Mensaje} · {aviso}");
        Check($"rige B21 con «{e.Combo}»: Mux = {e.Mx:0} kg·cm y Pu = {e.Pu:0} kg en VIGA OR",
            e.Combo == CargaMaxA && Cerca(calc.Valor(Hoja, 47, 3), Math.Round(e.Mx, 0, MidpointRounding.ToEven))
            && Cerca(calc.Valor(Hoja, 51, 3), Math.Round(e.Pu, 0, MidpointRounding.ToEven)) && T(calc.Valor(Detalle, 7, 8)) == CargaMaxA,
            $"{T(calc.Valor(Hoja, 47, 3))} · {T(calc.Valor(Hoja, 51, 3))} · {T(calc.Valor(Detalle, 7, 8))}");
        Check("y con esas fuerzas la flexión en X ya no cumple (la hoja lo dice)", T(calc.Valor(Hoja, 88, 4)) == "NO CUMPLE", T(calc.Valor(Hoja, 88, 4)));
    }

    private static void NadaQueLeer(string plantilla, string salida)
    {
        // Solo la columna y la IR seleccionadas: nada que leer, y la hoja no cambia.
        Modelo();
        ModeloFalsoDeFuerzas.Seleccion.Clear();
        ModeloFalsoDeFuerzas.Seleccion.AddRange(new[] { "C1", "B30" });
        var (calc, host, r, _) = Correr(plantilla, salida, "viga-hss-nada.xlsm");
        var antes = LibroCalculo.Abrir(plantilla);
        Check("sin vigas OR seleccionadas: lo dice, cuenta lo que omitió y no cambia la hoja",
            r.Estado == EstadoMacro.Terminada && host.Mensajes.Count == 1
            && host.Mensajes[0].StartsWith("Entre lo seleccionado en ETABS no hay vigas de sección OR (horizontales o inclinadas).", StringComparison.Ordinal)
            && host.Mensajes[0].Contains("1 barra(s) OR que ETABS clasifica como columnas se omitieron.", StringComparison.Ordinal)
            && host.Mensajes[0].Contains("1 barra(s) no son de sección tubular.", StringComparison.Ordinal)
            && new[] { 7, 8, 36, 47, 48 }.All(f => T(calc.Valor(Hoja, f, 3)) == T(antes.Valor(Hoja, f, 3))) && Simulador.Unidades == eUnits.Ton_m_C,
            string.Join(" | ", host.Mensajes));

        // El modelo sin analizar.
        Modelo(analizado: false);
        (_, host, r, _) = Correr(plantilla, salida, "viga-hss-sin-analisis.xlsm");
        Check("con el modelo sin analizar dice que corra el análisis, como en Excel",
            r.Estado == EstadoMacro.Terminada && host.Mensajes.SequenceEqual(new[] { "El modelo no tiene resultados. Corra el análisis en ETABS y vuelva a intentarlo." }),
            string.Join(" | ", host.Mensajes));
    }

    private static byte[] Parte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}
