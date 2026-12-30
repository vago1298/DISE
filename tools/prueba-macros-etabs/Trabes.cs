using System.Globalization;
using System.IO.Compression;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LOS BOTONES DE CADLINK DEL LIBRO DE TRABES, CONTRA EL ETABS DE PRUEBA
//
//  «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» y «CALCULAR TODAS LAS TRABES» (el modulo
//  CadLinkTrabes que CadLink agrega en memoria al libro, Macros/MacrosDeCadLink.cs), corridos sobre
//  una copia del libro de la empresa con un modelo de tres pisos:
//    - trabes de dos secciones con «TRABE DE CONCRETO» en sus notas (una escrita «  trabe  de
//      concreto (eje B)»), con etiquetas desordenadas (B10 antes que B2 en el modelo);
//    - lo que no debe salir: una columna con notas «COLUMNA», un frame sin notas, una viga de acero,
//      y tres contratrabes («CONTRATRABE DE CONCRETO», «CONTRA TRABE DE CONCRETO» y «Contra-trabe de
//      concreto (eje 2)», que se cuentan: se diseñan en su propio modulo); y lo que se omite y se
//      dice: una trabe circular, una seccion cuyas notas no se pueden leer y una trabe sin resultados;
//    - fuerzas en las combinaciones de D7 (dos con otros espacios en el modelo) y en una que no esta
//      en D7, con valores enormes, para que se note si se usara.
//  Los numeros esperados de cada renglon se calculan aqui, de las fuerzas del modelo (Esperado), y no
//  con el codigo del libro; el resumen de cada trabe, escribiendo esa trabe a mano en la hoja TRABE de
//  una copia limpia (por los nombres de sus renglones, con LibroCalculo).
// ============================================================================

internal static class PruebaTrabes
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm";

    // Las combinaciones de D7 del libro (grupo A, TRABE!F5): «ENVOL X DIN, ENVOL Y DIN, 1.5 CM + 1.7 CVMAX,
    // 1.5 CARGA MAX». En el modelo, dos con otros espacios (las encuentra igual) y la ultima no existe.
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOLYDIN";
    private const string Grav = "1.5CM+1.7CVMAX";
    private const string Servicio = "CM+CV";

    /// <summary>Una trabe del modelo: carga w (kgf/cm), momento de sismo S (kgf·cm) y cuantas estaciones da ETABS.</summary>
    private sealed record Trabe(string Nombre, string Etiqueta, string Piso, string Seccion, double Largo, double Y, double W, double S, int Estaciones);

    private static readonly (string Piso, double Z)[] Pisos = { ("N1", 300), ("N2", 600), ("AZOTEA", 900) };

    /// <summary>Las secciones: (nombre, tipo, peralte, ancho, notas).</summary>
    private static readonly (string Nombre, eFramePropType Tipo, double T3, double T2, string Notas)[] Secciones =
    {
        ("T25X50", eFramePropType.Rectangular, 50, 25, "TRABE DE CONCRETO"),
        ("T30X60", eFramePropType.Rectangular, 60, 30, "  trabe  de concreto (eje B) "),
        ("C50X50", eFramePropType.Rectangular, 50, 50, "COLUMNA"),
        ("V20X40", eFramePropType.Rectangular, 40, 20, string.Empty),
        ("TC40", eFramePropType.Circle, 40, 40, "TRABE DE CONCRETO"),
        ("GEN1", eFramePropType.General, 50, 25, "TRABE DE CONCRETO"),
        ("W8X31", eFramePropType.I, 20.3, 20.3, "VIGA DE ACERO"),
        ("CT40X80", eFramePropType.Rectangular, 80, 40, "CONTRATRABE DE CONCRETO"),
        ("CT2", eFramePropType.Rectangular, 70, 35, "CONTRA TRABE DE CONCRETO"),
        ("CT3", eFramePropType.Rectangular, 60, 30, "Contra-trabe de concreto (eje 2)"),
    };

    /// <summary>Las trabes que deben salir (con fuerzas), en el orden del modelo (no en el de la hoja).</summary>
    private static readonly Trabe[] Trabes =
    {
        new("1", "B10", "AZOTEA", "T30X60", 750, 0, 30, 1_800_000, 11),
        new("2", "B2", "AZOTEA", "T25X50", 600, 600, 25, 900_000, 11),
        new("3", "B1", "AZOTEA", "T25X50", 600, 1200, 20, 600_000, 11),
        new("4", "B12", "N2", "T25X50", 800, 0, 28, 1_500_000, 9),
        new("5", "B3", "N2", "T25X50", 500, 600, 18, 400_000, 11),
        new("6", "B1", "N2", "T30X60", 750, 1200, 35, 2_400_000, 11),
        new("7", "B2", "N1", "T30X60", 800, 0, 40, 3_000_000, 9),
        new("8", "B11", "N1", "T25X50", 600, 600, 26, 1_200_000, 11),
        new("9", "B1", "N1", "T25X50", 600, 1200, 22, 800_000, 11),
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Leer(plantilla, salida);
        SoloEnEseLibro(hojas, salida);
        Cien(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static void Modelo(IEnumerable<Trabe> trabes, string notasDeLasTrabes = "TRABE DE CONCRETO", bool conOmitidos = true)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver
        var m = ModeloFalsoDeFuerzas.Secciones;

        foreach (var s in Secciones)
        {
            m.Add(new ModeloFalsoDeFuerzas.SeccionFalsa(s.Nombre, s.Tipo, s.T3, s.T2, "CONC250", s.Nombre == "T25X50" ? notasDeLasTrabes : s.Notas));
        }

        double Z(string piso) => Pisos.First(p => p.Piso == piso).Z;

        foreach (var t in trabes)
        {
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(t.Nombre, t.Etiqueta, t.Piso, t.Seccion, "I" + t.Nombre, "J" + t.Nombre,
                0, t.Y, Z(t.Piso), t.Largo, t.Y, Z(t.Piso)));
        }

        if (conOmitidos)
        {
            // Lo que no debe salir, y lo que se omite y se dice.
            var b = ModeloFalsoDeFuerzas.Barras;
            b.Add(new("10", "B7", "N1", "T25X50", "I10", "J10", 0, 1800, 300, 600, 1800, 300));        // sin resultados
            b.Add(new("11", "C1", "N1", "C50X50", "I11", "J11", 0, 0, 0, 0, 0, 300));                  // columna
            b.Add(new("12", "B20", "N1", "V20X40", "I12", "J12", 0, 2400, 300, 400, 2400, 300));       // sin notas
            b.Add(new("13", "B21", "N1", "TC40", "I13", "J13", 0, 3000, 300, 500, 3000, 300));         // circular
            b.Add(new("14", "B22", "N1", "GEN1", "I14", "J14", 0, 3600, 300, 500, 3600, 300));         // notas que no se leen
            b.Add(new("15", "D1", "N1", "W8X31", "I15", "J15", 0, 4200, 0, 400, 4200, 300));           // acero
            b.Add(new("16", "B23", "N1", "CT40X80", "I16", "J16", 0, 4800, 0, 600, 4800, 0));          // contratrabe
            b.Add(new("17", "B24", "N1", "CT2", "I17", "J17", 0, 5400, 0, 600, 5400, 0));              // «CONTRA TRABE DE CONCRETO»
            b.Add(new("18", "B25", "N1", "CT3", "I18", "J18", 0, 6000, 0, 600, 6000, 0));              // «Contra-trabe de concreto»

            foreach (var n in new[] { "11", "12", "13", "14", "15", "16", "17", "18" })
            {
                Fuerzas(new Trabe(n, "X", "N1", "X", 500, 0, 30, 500_000, 11));
            }
        }

        ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
        {
            (EnvX, 1, new List<(eCNameType, string, double)>()), (EnvY, 1, new List<(eCNameType, string, double)>()),
            (Grav, 0, new List<(eCNameType, string, double)>()), (Servicio, 0, new List<(eCNameType, string, double)>()),
        });

        foreach (var t in trabes)
        {
            Fuerzas(t);
        }
    }

    /// <summary>Gravedad: M = w·x(L−x)/2 − wL²/12, V = w(L/2 − x); sismo: ±|S(1 − 2x/L)| y ±2S/L.</summary>
    private static double Mg(Trabe t, double x) => (t.W * x * (t.Largo - x) / 2) - (t.W * t.Largo * t.Largo / 12);

    private static double Vg(Trabe t, double x) => t.W * ((t.Largo / 2) - x);

    /// <summary>Las curvas de cada combinacion como las da ETABS: cada una seguida, estacion por estacion.</summary>
    private static IEnumerable<(string Combo, string Paso, double X, double V2, double M3)> Curvas(Trabe t)
    {
        var xs = Enumerable.Range(0, t.Estaciones).Select(k => t.Largo * k / (t.Estaciones - 1)).ToList();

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

        foreach (var x in xs)
        {
            yield return (Servicio, string.Empty, x, 10 * Vg(t, x), 10 * Mg(t, x));   // no esta en D7: no cuenta
        }
    }

    private static void Fuerzas(Trabe t)
    {
        foreach (var (combo, paso, x, v2, m3) in Curvas(t))
        {
            ModeloFalsoDeFuerzas.Fuerzas.Add(new(t.Nombre, x, combo, paso, 0, v2, 0, 0, 0, m3));
        }
    }

    // ------------------------------------------------------------------ lo esperado, de las fuerzas

    /// <summary>
    /// El renglon de la hoja ETABS que corresponde a una trabe, calculado aqui de sus fuerzas: los momentos
    /// negativos en el tercio de cada extremo, el positivo con su estacion, los cortantes en cada mitad y la
    /// envolvente a cada decimo del claro interpolando cada curva; t·m y t, a tres decimales.
    /// </summary>
    private static object?[] Esperado(Trabe t)
    {
        var f = new object?[40];
        var s = Secciones.First(x => x.Nombre == t.Seccion);
        (f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7]) = (t.Etiqueta, t.Piso, t.Nombre, "BEAM", t.Seccion, s.T2, s.T3, Math.Round(t.Largo / 100, 3));
        var curvas = Curvas(t).Where(c => c.Combo != Servicio).ToList();

        string Clave((string Combo, string Paso, double X, double V2, double M3) c) => c.Combo + (c.Paso.Length > 0 ? " (" + c.Paso + ")" : string.Empty);

        (double V, string? C) Max(IEnumerable<(string Combo, string Paso, double X, double V2, double M3)> cs, Func<(string Combo, string Paso, double X, double V2, double M3), double> valor,
            Func<(string Combo, string Paso, double X, double V2, double M3), string> clave)
        {
            var mejor = (V: 0.0, C: (string?)null);

            foreach (var c in cs)
            {
                if (valor(c) > mejor.V)
                {
                    mejor = (valor(c), clave(c));
                }
            }

            return mejor;
        }

        var mi = Max(curvas.Where(c => c.X / t.Largo <= 1.0 / 3), c => -c.M3 / 100000, Clave);
        var md = Max(curvas.Where(c => c.X / t.Largo >= 2.0 / 3), c => -c.M3 / 100000, Clave);
        var mc = Max(curvas, c => c.M3 / 100000, c => Clave(c) + " x=" + (c.X / 100).ToString("0.00", Inv) + " m");
        var vi = Max(curvas.Where(c => c.X / t.Largo <= 0.5), c => Math.Abs(c.V2) / 1000, Clave);
        var vd = Max(curvas.Where(c => c.X / t.Largo > 0.5), c => Math.Abs(c.V2) / 1000, Clave);
        (f[8], f[9], f[10], f[11], f[12], f[13]) = (Math.Round(mi.V, 3), mi.C, Math.Round(mc.V, 3), mc.C, Math.Round(md.V, 3), md.C);
        (f[14], f[15], f[16], f[17]) = (Math.Round(vi.V, 3), vi.C, Math.Round(vd.V, 3), vd.C);

        for (var k = 0; k <= 10; k++)
        {
            var x = k / 10.0 * t.Largo;
            double neg = 0, pos = 0;

            foreach (var g in curvas.GroupBy(c => (c.Combo, c.Paso)))
            {
                var p = g.OrderBy(c => c.X).ToList();
                var i = Math.Max(0, p.FindLastIndex(c => c.X <= x));
                var m = i >= p.Count - 1 ? p[^1].M3 : p[i].M3 + ((p[i + 1].M3 - p[i].M3) * (x - p[i].X) / (p[i + 1].X - p[i].X));
                neg = Math.Max(neg, -m / 100000);
                pos = Math.Max(pos, m / 100000);
            }

            f[18 + k] = Math.Round(neg, 3);
            f[29 + k] = Math.Round(pos, 3);
        }

        return f;
    }

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Igual(object? a, object? b) =>
        a is double x && b is double y ? Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Abs(y)) : T(a) == T(b);

    // ------------------------------------------------------------------ leer y calcular

    private static void Leer(string plantilla, string salida)
    {
        Console.WriteLine("[trabes] LEER DE ETABS TODAS LAS TRABES DE CONCRETO y CALCULAR TODAS LAS TRABES");
        Modelo(Trabes);
        var copia = Path.Combine(salida, "TRABES (2).xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var antes = Hoja(calc, "TRABE");
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var macro in new[] { MacrosDeCadLink.LeerTodas, MacrosDeCadLink.CalcularTodas })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{macro}» completo", macros.Revisar(macro) is null, macros.Revisar(macro) ?? string.Empty);
        }

        Check("el módulo de CadLink está en las macros en memoria (CadLinkTrabes) y no en el archivo",
            macros.Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloTrabes) && ProyectoVba.Leer(copia).Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloTrabes));

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerTodas, calc, fmt, copia, host, "ETABS");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        var bitacora = string.Join(" / ", host.Bitacora.TakeLast(4));
        Check($"LEER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde} · {bitacora}");
        var unidades = string.Join(" ", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Distinct());
        Check("ETABS se quedó con las unidades del modelo (Ton-m) y las fuerzas se pidieron en kgf-cm",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C),
            $"{Simulador.Unidades}; {unidades}");
        Check("el cuadro dice cuántas trabes y cuántas por sección («9 … T25X50: 6 · T30X60: 3»)",
            aviso.StartsWith("9 trabes de concreto leídas de ETABS", StringComparison.Ordinal) && aviso.Contains("T25X50: 6 · T30X60: 3", StringComparison.Ordinal), aviso);
        Check("y dice lo que se omitió: la trabe circular, la sección sin notas legibles y la trabe sin resultados (B7)",
            aviso.Contains("1 frame con «TRABE DE CONCRETO» en una sección que no es rectangular (TC40: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 sección cuyas notas no se pudieron leer (GEN1: 1; 1 frame)", StringComparison.Ordinal)
            && aviso.Contains("1 trabe sin resultados en las combinaciones: B7 (N1)", StringComparison.Ordinal), aviso);
        Check("y la combinación de D7 que no existe en el modelo (1.5 CARGA MAX)", aviso.Contains("No existen en el modelo (se omiten):", StringComparison.Ordinal)
                                                                                && aviso.Contains("1.5 CARGA MAX", StringComparison.Ordinal), aviso);
        Check("la columna (COLUMNA), el frame sin notas y la viga de acero no se mencionan",
            !aviso.Contains("C50X50", StringComparison.Ordinal) && !aviso.Contains("V20X40", StringComparison.Ordinal) && !aviso.Contains("W8X31", StringComparison.Ordinal), aviso);
        Check("las contratrabes («CONTRATRABE DE CONCRETO», «CONTRA TRABE DE CONCRETO» y «Contra-trabe de concreto (eje 2)») no se leen y el cuadro dice cuántas se saltaron",
            aviso.Contains("Se saltaron 3 contratrabes (CT2: 1 · CT3: 1 · CT40X80: 1): las contratrabes se diseñan en su propio módulo.", StringComparison.Ordinal), aviso);

        // Los renglones: en orden de piso (de arriba hacia abajo) y de etiqueta, y cada uno con lo esperado.
        var orden = new[] { "3", "2", "1", "6", "5", "4", "9", "7", "8" };
        var leidos = Enumerable.Range(0, 12).Select(i => T(calc.Valor("ETABS", 11 + i, 4))).ToList();
        var nombres = string.Join(" ", leidos.Take(9));
        Check($"el orden: AZOTEA B1, B2, B10; N2 B1, B3, B12; N1 B1, B2, B11 (nombres {nombres})",
            leidos.Take(9).SequenceEqual(orden) && leidos.Skip(9).All(x => x.Length == 0), string.Join(" ", leidos));

        var malos = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var e = Esperado(Trabes.First(t => t.Nombre == orden[i]));

            for (var j = 0; j < 40; j++)
            {
                var v = calc.Valor("ETABS", 11 + i, 2 + j);

                if (!Igual(v, e[j] is string s && double.TryParse(s, NumberStyles.Float, Inv, out var n) ? n : e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{11 + i}: {T(v)} (se esperaba {T(e[j])})");
                }
            }
        }

        Check("cada renglón trae etiqueta, piso, sección, b, h, L, los momentos y cortantes con su combinación y las envolventes, como salen de las fuerzas",
            malos.Count == 0, string.Join(" · ", malos.Take(8)));
        var e3 = Esperado(Trabes[2]);
        Console.WriteLine($"        AZOTEA B1: Mu(−) izq {T(e3[8])} ({e3[9]}), Mu(+) {T(e3[10])} ({e3[11]}), Vu izq {T(e3[14])}, M−5 {T(e3[23])}, M+5 {T(e3[34])}");
        Check("los momentos de la combinación que no está en D7 (CM+CV, diez veces mayores) no se usaron",
            Enumerable.Range(0, 9).All(i => calc.Valor("ETABS", 11 + i, 11) is string c && !c.StartsWith(Servicio, StringComparison.Ordinal)));

        // Lo mismo que «Leer trabes seleccionadas» del libro con esas trabes seleccionadas en ETABS.
        var otra = Path.Combine(salida, "trabes-seleccionadas.xlsm");
        File.Copy(plantilla, otra, overwrite: true);
        ModeloFalsoDeFuerzas.Seleccion.AddRange(Trabes.Select(t => t.Nombre));
        var calc2 = LibroCalculo.Abrir(otra);
        var r2 = MacrosDelLibro.Leer(otra).Correr("LeerTrabesETABS", calc2, LibroConFormato.Abrir(otra), otra, new Anfitrion(), "ETABS");
        var porNombre = Enumerable.Range(0, 9).ToDictionary(i => T(calc2.Valor("ETABS", 11 + i, 4)), i => i);
        var distintos = new List<string>();

        for (var i = 0; i < 9; i++)
        {
            if (!porNombre.TryGetValue(T(calc.Valor("ETABS", 11 + i, 4)), out var k))
            {
                distintos.Add("falta " + T(calc.Valor("ETABS", 11 + i, 4)));
                continue;
            }

            for (var j = 2; j <= 41; j++)
            {
                if (!Igual(calc.Valor("ETABS", 11 + i, j), calc2.Valor("ETABS", 11 + k, j)))
                {
                    distintos.Add($"{LibroConFormato.NombreColumna(j)}{11 + i}");
                }
            }
        }

        Check($"cada renglón es el mismo que da «Leer trabes seleccionadas» del libro ({r2.Estado})", r2.Estado == EstadoMacro.Terminada && distintos.Count == 0,
            string.Join(", ", distintos.Take(10)));

        // CALCULAR TODAS LAS TRABES
        var r3 = macros.Correr(MacrosDeCadLink.CalcularTodas, calc, fmt, copia, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"CALCULAR terminó ({r3.Estado}, {r3.Pasos} instrucciones, {r3.Tiempo.TotalSeconds:0.00} s)", r3.Estado == EstadoMacro.Terminada, $"{r3.Mensaje} en {r3.Donde}");
        var encabezados = Enumerable.Range(43, 14).Select(c => T(calc.Valor("ETABS", 10, c))).ToList();
        var titulos = string.Join(" | ", encabezados);
        Check($"los encabezados en el renglón 10, de AQ a BD, con AP vacía ({titulos})",
            encabezados[0] == "Resultado" && encabezados[1] == "No cumple" && encabezados[^1] == "D/C flecha" && calc.Valor("ETABS", 10, 42) is null);

        var despues = Hoja(calc, "TRABE");
        var cambiadas = antes.Keys.Union(despues.Keys).Where(k => !Igual(antes.GetValueOrDefault(k), despues.GetValueOrDefault(k))).ToList();
        Check("la hoja TRABE quedó como estaba antes de calcular (todas sus celdas)", cambiadas.Count == 0,
            string.Join(", ", cambiadas.Take(8).Select(k => $"{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}")));

        // El resumen de cada trabe: lo que da la hoja TRABE con esa trabe escrita a mano, por sus nombres.
        var diferentes = new List<string>();
        var noCumplen = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var e = Esperado(Trabes.First(t => t.Nombre == orden[i]));
            var esperado = AMano(plantilla, salida, e);
            var hay = Enumerable.Range(43, 14).Select(c => calc.Valor("ETABS", 11 + i, c)).ToArray();

            for (var j = 0; j < 14; j++)
            {
                if (!Igual(hay[j], esperado[j]))
                {
                    diferentes.Add($"{LibroConFormato.NombreColumna(43 + j)}{11 + i}: «{T(hay[j])}» y a mano «{T(esperado[j])}»");
                }
            }

            if (T(hay[0]) == "NO CUMPLE")
            {
                noCumplen.Add($"{e[0]} ({e[1]})");
            }

            if (i == 0)
            {
                Console.WriteLine("        " + string.Join(" | ", hay.Select(T)));
            }
        }

        Check("el resumen de cada trabe (cumple, lo que no cumple con el nombre de su renglón, armado, estribos, D/C y flecha) es el que da TRABE con esa trabe escrita a mano",
            diferentes.Count == 0, string.Join(" · ", diferentes.Take(5)));
        var cumplen = 9 - noCumplen.Count;
        var verbo = cumplen == 1 ? "cumple" : "cumplen";
        Check($"el cuadro dice cuántas cumplen y cuáles no ({cumplen} y {noCumplen.Count})",
            cuadro.StartsWith("9 trabes calculadas con la hoja TRABE", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {verbo} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal)), cuadro);
        Check("hay trabes que cumplen y trabes que no (la prueba distingue)", noCumplen.Count is > 0 and < 9, string.Join(", ", noCumplen));

        // Guardado: las macros del libro tal cual, y lo leído y calculado se queda.
        calc.Guardar(copia);
        Check("el xl/vbaProject.bin del libro guardado es idéntico byte por byte al de la plantilla", Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")));
        var vuelto = LibroCalculo.Abrir(copia);
        Check("vuelto a abrir, el libro trae los renglones y los resúmenes", T(vuelto.Valor("ETABS", 11, 4)) == "3" && T(vuelto.Valor("ETABS", 11, 43)) is "CUMPLE" or "NO CUMPLE"
                                                                          && T(vuelto.Valor("ETABS", 10, 43)) == "Resultado");
        var fv = LibroConFormato.Abrir(copia);
        var h = fv.Hoja("ETABS")!;
        var e10 = fv.Estilos.Estilo(h.EstiloEn(10, 43));
        var eAo = fv.Estilos.Estilo(h.EstiloEn(10, 41));
        Check($"los encabezados nuevos tienen el estilo de los de la tabla (relleno {e10.Relleno}, negrita {e10.Negrita})", e10.Relleno == eAo.Relleno && e10.Negrita == eAo.Negrita && e10.Relleno is not null);

        // Igual que «Enviar renglón activo a TRABE» del libro, renglón por renglón.
        var conElBoton = new List<string>();

        foreach (var i in new[] { 0, 4, 8 })
        {
            var copiaB = Path.Combine(salida, "trabes-boton.xlsm");
            File.Copy(copia, copiaB, overwrite: true);
            var cb = LibroCalculo.Abrir(copiaB);
            var rb = MacrosDelLibro.Leer(copiaB).Correr("EnviarRenglonATrabe", cb, LibroConFormato.Abrir(copiaB), copiaB, new Anfitrion(), "ETABS", (11 + i, 3));
            var resumen = Resumen(cb);

            for (var j = 0; j < 14; j++)
            {
                if (rb.Estado != EstadoMacro.Terminada || !Igual(calc.Valor("ETABS", 11 + i, 43 + j), resumen[j]))
                {
                    conElBoton.Add($"{LibroConFormato.NombreColumna(43 + j)}{11 + i} ({rb.Estado})");
                }
            }
        }

        Check("y es el mismo que da TRABE después de «Enviar renglón activo a TRABE» del libro (tres renglones)", conElBoton.Count == 0, string.Join(", ", conElBoton.Take(6)));

        // Otra vez LEER: borra lo leído y los resultados.
        Modelo(Trabes.Take(2));
        r = macros.Correr(MacrosDeCadLink.LeerTodas, vuelto, fv, copia, host, "ETABS");
        Check("LEER otra vez borra lo leído antes y los resultados del cálculo (2 trabes, sin resumen)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor("ETABS", 13, 4)).Length == 0 && vuelto.Valor("ETABS", 11, 43) is null && vuelto.Valor("ETABS", 13, 43) is null
            && T(vuelto.Valor("ETABS", 10, 43)) == "Resultado", r.Estado + " " + T(vuelto.Valor("ETABS", 13, 4)) + " " + T(vuelto.Valor("ETABS", 11, 43)));

        // Sin analizar y con ETABS cerrado: los avisos de las macros del libro, y la hoja no cambia.
        Modelo(Trabes);
        Simulador.Bloqueado = false;
        var h2 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerTodas, vuelto, fv, copia, h2, "ETABS");
        Check("con el modelo sin analizar: «El modelo no tiene resultados. Corra el análisis en ETABS.» y la hoja no cambia",
            h2.Mensajes.SequenceEqual(new[] { "El modelo no tiene resultados. Corra el análisis en ETABS." }) && T(vuelto.Valor("ETABS", 13, 4)).Length == 0, string.Join(" | ", h2.Mensajes));
        Simulador.Cerrado = true;
        var h3 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerTodas, vuelto, fv, copia, h3, "ETABS");
        Check("con ETABS cerrado: «No se encontró ETABS abierto.»", h3.Mensajes.SequenceEqual(new[] { "No se encontró ETABS abierto." }), string.Join(" | ", h3.Mensajes));

        // Si ETABS falla a media lectura, sus unidades regresan igual y la hoja no cambia.
        Modelo(Trabes);
        ModeloFalsoDeFuerzas.FallarGetAllFrames = true;
        var h5 = new Anfitrion();
        var r5 = macros.Correr(MacrosDeCadLink.LeerTodas, vuelto, fv, copia, h5, "ETABS");
        var falla = h5.Mensajes.LastOrDefault() ?? string.Empty;
        Check("si ETABS falla a media lectura (GetAllFrames), lo dice, ETABS se queda con sus unidades (Ton-m) y la hoja no cambia",
            r5.Estado == EstadoMacro.Terminada && falla.StartsWith("No se pudo leer el modelo de ETABS", StringComparison.Ordinal) && Simulador.Unidades == eUnits.Ton_m_C
            && T(vuelto.Valor("ETABS", 11, 4)) == "2", falla);

        // Un modelo sin ninguna sección marcada: dice dónde se marcan y no borra lo que había.
        Modelo(Trabes.Where(t => t.Seccion == "T25X50"), "VIGA PRINCIPAL", conOmitidos: false);
        var h4 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerTodas, vuelto, fv, copia, h4, "ETABS");
        var sinMarca = h4.Mensajes.LastOrDefault() ?? string.Empty;
        Check("sin ninguna sección con «TRABE DE CONCRETO»: dice dónde se marca en ETABS y la hoja no cambia",
            sinMarca.StartsWith("No se leyó ninguna trabe", StringComparison.Ordinal)
            && sinMarca.Contains("Define > Section Properties > Frame Sections > la sección > Notes", StringComparison.Ordinal)
            && T(vuelto.Valor("ETABS", 11, 4)) == "2" && T(vuelto.Valor("ETABS", 12, 4)) == "1",
            sinMarca);
    }

    /// <summary>
    /// El resumen que da la hoja TRABE de una copia limpia con esa trabe escrita a mano: cada dato en la
    /// columna F del renglon que lo nombra en la columna B (como se llena en Excel) y la envolvente en
    /// AU7:AV17.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] f)
    {
        var copia = Path.Combine(salida, "trabes-a-mano.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var c = LibroCalculo.Abrir(copia);
        int Renglon(string nombre) => Enumerable.Range(1, 400).First(r => (Convert.ToString(c.Valor("TRABE", r, 2), Inv) ?? string.Empty).Trim() == nombre);

        void Poner(int fila, int col, object? v)
        {
            if (!c.Escribir("TRABE", fila, col, v is double d ? d.ToString("R", Inv) : v is string s && double.TryParse(s, NumberStyles.Float, Inv, out _) ? "'" + s : T(v), out var error))
            {
                throw new InvalidOperationException(error);
            }
        }

        Poner(Renglon("Trabe ="), 6, f[0]);
        Poner(Renglon("Ubicación ="), 6, $"Piso {f[1]} · {f[3]} {f[2]}");
        Poner(Renglon("b ="), 6, f[5]);
        Poner(Renglon("h ="), 6, f[6]);
        Poner(Renglon("L ="), 6, f[7]);

        foreach (var (nombre, valor, combo) in new[] { ("Mu(-) izq =", 8, 9), ("Mu(+) =", 10, 11), ("Mu(-) der =", 12, 13) })
        {
            Poner(Renglon(nombre), 6, f[valor]);
            Poner(Renglon(nombre) + 1, 6, f[combo]);
        }

        Poner(Renglon("Vu izq ="), 6, f[14]);
        Poner(Renglon("Vu der ="), 6, f[16]);
        Poner(Renglon("Vu der =") + 1, 6, (double)f[14]! >= (double)f[16]! ? f[15] : f[17]);

        for (var k = 0; k <= 10; k++)
        {
            Poner(7 + k, 47, f[18 + k]);
            Poner(7 + k, 48, f[29 + k]);
        }

        return Resumen(c);
    }

    /// <summary>Las revisiones de TRABE (las formulas que dan «<=…» o «=>…», leidas de la hoja) con el nombre de su renglon.</summary>
    private static readonly (string Celda, string Nombre)[] Revisiones =
    {
        ("L10", "f'c"), ("L59", "As (-) izq"), ("L61", "As (+)"), ("L63", "As (-) der"), ("M66", "As corrido SUPERIOR (lecho a tensión en apoyos)"),
        ("M70", "As corrido INFERIOR"), ("M77", "BASTONES SUPERIORES IZQUIERDOS"), ("M81", "BASTONES INFERIORES (CENTRO)"), ("M85", "BASTONES SUPERIORES DERECHOS"),
        ("L90", "s libre (L90)"), ("L92", "s libre (L92)"), ("L94", "s libre (L94)"), ("L106", "sep. real"), ("L157", "Δ total ≤ Δ adm"),
        ("AD43", "MR (-) izq"), ("AD44", "c/d (AD44)"), ("AD46", "MR (+)"), ("AD47", "c/d (AD47)"), ("AD49", "MR (-) der"), ("AD50", "c/d (AD50)"),
        ("AD63", "Ldh (AD63)"), ("AD72", "Ldh (AD72)"), ("AD100", "VR"), ("AD101", "Vu.adm"), ("AD103", "Corte tens."), ("AD117", "Esfuerzo"),
        ("AD130", "Lados (piel)"), ("AD131", "Arriba (centro)"), ("AD132", "Abajo"), ("AD146", "εp"), ("AD148", "MR reforz."), ("AD159", "sep. anclas"),
        ("AD163", "VR reforz."),
    };

    /// <summary>El resumen de lo que hay ahora en la hoja TRABE, como lo pide la prueba: AQ..BD.</summary>
    private static object?[] Resumen(LibroCalculo c)
    {
        object? V(string celda)
        {
            LibroConFormato.Referencia(celda, out var f, out var col);
            return c.Valor("TRABE", f, col);
        }

        string S(string celda) => V(celda) is string s ? s.Trim() : V(celda) is double d ? d.ToString(Inv) : string.Empty;
        double? N(string celda) => V(celda) is double d ? d : null;
        double? Div(string a, string b) => N(a) is { } x && N(b) is { } y && y > 0 ? x / y : null;

        var fallas = Revisiones.Where(r => S(r.Celda).StartsWith("=>", StringComparison.Ordinal)).Select(r => r.Nombre + ": " + S(r.Celda)[2..].Trim()).ToList();
        string Baston(string barras, string largo) => S(barras).Length == 0 ? string.Empty : S(barras) + (S(largo).Length > 0 ? " · L = " + S(largo) : string.Empty);
        var estribos = S("AN29");
        estribos = estribos.Contains("), ", StringComparison.Ordinal) ? estribos[..(estribos.IndexOf("), ", StringComparison.Ordinal) + 1)] : estribos;
        var dc = new[] { Div("F37", "X43"), Div("F39", "X46"), Div("F41", "X49") }.Where(x => x is not null).Select(x => x!.Value).DefaultIfEmpty(double.NaN).Max();

        return new object?[]
        {
            fallas.Count == 0 ? "CUMPLE" : "NO CUMPLE", fallas.Count == 0 ? null : string.Join(" · ", fallas),
            S("AN20").Replace(" corridas", string.Empty, StringComparison.Ordinal), NuloSiVacio(Baston("AN22", "AN25")), NuloSiVacio(Baston("AN24", "AN26")),
            S("AN21").Replace(" corridas", string.Empty, StringComparison.Ordinal), NuloSiVacio(Baston("AN23", "AN27")), estribos, S("AN30"),
            double.IsNaN(dc) ? null : dc, Div("X87", "X100"), N("F154"), N("F156"), N("F157"),
        };
    }

    private static string? NuloSiVacio(string s) => s.Length == 0 ? null : s;

    private static Dictionary<(int Fila, int Columna), object?> Hoja(LibroCalculo c, string hoja) =>
        c.Valores(hoja, new RangoCeldas(1, 1, 200, 60));

    private static byte[] Parte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    // ------------------------------------------------------------------ los botones, solo en ese libro

    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[trabes] los botones de CadLink salen solo en el libro de trabes");
        var conBotones = new List<string>();

        // Los de CadLinkTrabes: MODOS DE VIBRACION trae los suyos (CadLinkModos, Modos.cs).
        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x)
                .Where(x => MacrosDeCadLink.EsDeCadLink(x.Macro) && x.Nombre.StartsWith(MacrosDeCadLink.ModuloTrabes + ".", StringComparison.Ordinal)).ToList();
            var m = ruta.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase) ? MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloTrabes) : false;

            if (b.Count > 0 || m)
            {
                conBotones.Add(Path.GetFileName(ruta));
            }
        }

        var libros = string.Join(" · ", conBotones);
        Check($"de los libros de Plantillas/Hojas, solo TRABES trae los botones y el módulo de CadLink ({libros})",
            conBotones.SequenceEqual(new[] { Libro }));

        var copia = Path.Combine(salida, "TRABES (2).xlsm");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault("ETABS") ?? new List<BotonMacro>();
        var textos = string.Join(" · ", etabs.Select(x => x.Texto));
        Check($"en la copia con otro nombre también, en la hoja ETABS junto a los suyos ({textos})",
            etabs.Count == 7 && etabs[2].Texto == "LEER DE ETABS TODAS LAS TRABES DE CONCRETO" && etabs[3].Texto == "CALCULAR TODAS LAS TRABES"
            && etabs[2].Fila1 == etabs[1].Fila1 && etabs[2].Columna1 > etabs[1].Columna2 && (botones.GetValueOrDefault("TRABE")?.Count ?? 0) == 4);
        var app = AppDeHoja.Armar(LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), "ETABS", "TRABES (2).xlsm", etabs);
        Check("y en la app de la hoja ETABS, con los botones del libro", app.Botones.Count(x => MacrosDeCadLink.EsDeCadLink(x.Macro)) == 5 && app.Botones.Count() == 7);

        var f = new FuentesDelLibro();
        f.Hojas.AddRange(new[] { "TRABE", "ETABS" });
        Check("un libro con las hojas TRABE y ETABS pero sin ModTrabesETABS no es el de trabes", !MacrosDeCadLink.EsLibroDeTrabes(f));
        var t = ProyectoVba.Leer(copia);
        t.Hojas.Remove("ETABS");
        Check("ni uno con ModTrabesETABS sin la hoja ETABS", !MacrosDeCadLink.EsLibroDeTrabes(t) && MacrosDeCadLink.Modulos(t).Count == 0);
    }

    // ------------------------------------------------------------------ cien trabes

    /// <summary>El modelo de «n» trabes de concreto en los tres pisos (para medir cuanto tarda: tools/prueba-macros-etabs/Fluidez.cs).</summary>
    internal static void ModeloDeMuchas(int n)
    {
        var lista = new List<Trabe>();

        for (var i = 0; i < n; i++)
        {
            var (p, k) = (i % 3, i / 3);
            lista.Add(new Trabe($"{i + 1}", $"B{k + 1}", Pisos[p].Piso, k % 4 == 3 ? "T30X60" : "T25X50", 450 + (10 * (k % 8)), 300 * k, 18 + (k % 9), 300_000 + (40_000 * (k % 7)), 11));
        }

        Modelo(lista, conOmitidos: false);
    }

    private static void Cien(string plantilla, string salida)
    {
        Console.WriteLine("[trabes] cien trabes (cuánto tarda)");
        var cien = new List<Trabe>();

        for (var p = 0; p < 3; p++)
        {
            for (var k = 0; k < (p == 2 ? 34 : 33); k++)
            {
                cien.Add(new Trabe($"{(p * 100) + k + 1}", $"B{k + 1}", Pisos[p].Piso, "T25X50", 450 + (10 * (k % 8)), 300 * k, 18 + (k % 9), 300_000 + (40_000 * (k % 7)), 11));
            }
        }

        // Las notas con acento y en minúsculas: tambien es TRABE DE CONCRETO.
        Modelo(cien, "Trabe de Concréto", conOmitidos: false);
        var copia = Path.Combine(salida, "trabes-cien.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr(MacrosDeCadLink.LeerTodas, calc, fmt, copia, host, "ETABS");
        var r2 = macros.Correr(MacrosDeCadLink.CalcularTodas, calc, fmt, copia, host, "ETABS");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        calc.Guardar(copia);
        var guardar = reloj.Elapsed;
        Console.WriteLine($"        LEER {r1.Tiempo.TotalSeconds:0.00} s ({r1.Pasos} instrucciones) · CALCULAR {r2.Tiempo.TotalSeconds:0.00} s ({r2.Pasos} instrucciones) · guardar {guardar.TotalSeconds:0.00} s");
        Check($"100 trabes (notas «Trabe de Concréto»): LEER en {r1.Tiempo.TotalSeconds:0.00} s y CALCULAR en {r2.Tiempo.TotalSeconds:0.00} s",
            r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("100 trabes de concreto leídas", StringComparison.Ordinal))
            && host.Mensajes.Any(m => m.StartsWith("100 trabes calculadas", StringComparison.Ordinal)) && r1.Tiempo.TotalSeconds < 30 && r2.Tiempo.TotalSeconds < 30,
            string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0])));
    }
}
