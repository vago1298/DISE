using System.Globalization;
using System.IO.Compression;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LOS BOTONES DE CADLINK DEL LIBRO CONEXIONES DE ACERO, CONTRA EL ETABS DE PRUEBA
//
//  «LEER DE ETABS TODAS LAS VIGAS DE ACERO» y «CALCULAR TODAS LAS VIGAS» (el modulo CadLinkAcero que
//  CadLink agrega en memoria al libro, con CadLinkEtabs), corridos sobre una copia del libro de la
//  empresa con un modelo de tres pisos:
//    - vigas IR de cuatro perfiles (W10X12, W12X26, W16X31 y W18X50), con etiquetas desordenadas (B10
//      antes que B2 en el modelo), una con una lista de selección automática (AUTOW, su sección de
//      análisis es W16X31), una con el modificador de I33 de la barra en 0.2 (la deflexión gobierna), el peso de la sección
//      W16X31 con su modificador en 1.1, y un larguero inclinado W18X50 que se lee por la nota «VIGA DE
//      ACERO» de su sección;
//    - lo que no debe salir: cuatro columnas W14X90, dos contravientos HSS (inclinados) y una trabe de
//      concreto; y lo que se omite y se dice: un ángulo horizontal (no es IR), dos perfiles que no están
//      en IMCA5 (W12X15 y uno con el nombre de IMCA, «IR 305X38.7», que la regla del libro no reconoce),
//      una viga sin resultados y una sección que no se puede leer; una viga sin resultados en la
//      combinación de servicio, que se lee con «sin resultado» en la deflexión, y una con carga axial
//      mayor que 0.1·A·Fy (un colector), que se calcula y se dice;
//    - fuerzas en las combinaciones de C5 (grupo B; una con otros espacios en el modelo), en la de
//      servicio (C3) y en los casos de Q3 y Q6 (DEAD con el peso propio y CMEDIA), y en una combinación
//      que no está en C5, con valores diez veces mayores para que se note si se usara.
//  Los números esperados de cada renglón se calculan aquí de las fuerzas del modelo (la envolvente, de
//  sus renglones; la deflexión y las cargas equivalentes, con las fórmulas de una viga simplemente
//  apoyada con carga uniforme), y cada renglón se compara también con el que da «1. LEER VIGAS
//  SELECCIONADAS EN ETABS» del libro con esas vigas seleccionadas. El resumen de cada viga, escribiendo
//  esa viga a mano en REVISION DE VIGAS de una copia limpia (por los nombres de sus renglones), y con el
//  botón «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS» del libro.
// ============================================================================

internal static class PruebaAcero
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "Conexiones de Acero.xlsm";
    private const string Hoja = "ETABS";
    private const string Revision = "REVISION DE VIGAS";
    private const int Fila0 = 10;
    private const int ColRes = 30;   // AD

    // Las combinaciones del libro (C3, y C5 con el grupo B de C4) y los casos de Q3 y Q6, como en el modelo.
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOL Y DIN";
    private const string Grav = "1.3CM+1.5CVMAX";      // en C5: «1.3 CM + 1.5 CVMAX»
    private const string CargaMax = "1.4 CARGA MAX";
    private const string Servicio = "CM+CMEDIA";
    private const string Otra = "1.1 CM + 1.1 CVINST";  // no está en C5: no cuenta
    private const string Muerta = "DEAD";
    private const string Viva = "CMEDIA";

    private const double E = 2_039_000;                // kgf/cm²
    private const double Gamma = 7.849e-3;             // kgf/cm³

    /// <summary>
    /// Una barra del modelo: sus nudos, su carga muerta sin el peso propio, la viva media y la máxima (kgf/cm), el momento de
    /// sismo en los extremos (kgf·cm), la carga axial (kgf), sus estaciones y el desplazamiento vertical de sus nudos en
    /// servicio (cm). Sin servicio: no tiene fuerzas en la combinación de servicio; sin fuerzas: no tiene ninguna.
    /// </summary>
    private sealed record Barra(string Nombre, string Etiqueta, string Piso, string Seccion, double X1, double Y1, double Z1, double X2, double Y2, double Z2,
        double Wd = 0, double Wl = 0, double Wmax = 0, double S = 0, double P = 0, int Estaciones = 11, double U3i = -0.05, double U3j = -0.08,
        bool ConServicio = true, bool ConFuerzas = true)
    {
        public double L => Math.Sqrt(Math.Pow(X2 - X1, 2) + Math.Pow(Y2 - Y1, 2) + Math.Pow(Z2 - Z1, 2));
    }

    /// <summary>Las secciones: nombre, tipo de ETABS, material, notas, peralte, ancho, área (cm²), I33 (cm⁴) y el perfil de IMCA5 que le toca.</summary>
    private static readonly (string Nombre, int Tipo, string Material, string Notas, double D, double B, double A, double I33, string? Imca)[] Secciones =
    {
        ("W10X12", 1, "A992Fy50", "", 25.1, 10.1, 22.84, 2239, "W - 10'' x 12.03 lb/ft"),
        ("W12X26", 1, "A992Fy50", "", 31.0, 16.5, 49.35, 8491, "W - 12'' x 26.07 lb/ft"),
        ("W16X31", 1, "A992Fy50", "", 40.3, 14.0, 58.90, 15609, "W - 16'' x 31.04 lb/ft"),
        ("W18X50", 1, "A992Fy50", "Viga de acero (largueros de la cubierta)", 45.7, 19.0, 94.84, 33299, "W - 18'' x 50.06 lb/ft"),
        ("W14X90", 1, "A992Fy50", "", 35.6, 36.8, 171.0, 41582, "W - 14'' x 90.04 lb/ft"),
        ("HSS6X6X3/8", 6, "A500GrB", "", 15.2, 15.2, 48.9, 2390, null),
        ("LI4X4X1/4", 4, "A36", "", 10.2, 10.2, 12.5, 128, null),
        ("W12X15", 1, "A992Fy50", "", 30.5, 10.1, 28.4, 5000, null),
        ("IR 305X38.7", 1, "A992Fy50", "", 31.0, 16.5, 49.4, 8491, null),
        ("AUTOW", 12, "", "", 0, 0, 0, 0, null),
        ("T25X50", 8, "CONC250", "TRABE DE CONCRETO", 50, 25, 1250, 260417, null),
    };

    /// <summary>Las vigas que deben salir, en el orden del modelo (no en el de la hoja).</summary>
    private static readonly Barra[] Vigas =
    {
        new("1", "B3", "AZOTEA", "W12X26", 0, 0, 1050, 600, 0, 1050, Wd: 2.0, Wl: 1.0, Wmax: 1.5, S: 150_000, P: -800),
        new("2", "B10", "AZOTEA", "W16X31", 0, 600, 1050, 800, 600, 1050, Wd: 3.0, Wl: 1.2, Wmax: 2.0, S: 400_000, P: 1200, U3i: -0.06, U3j: -0.06),
        new("3", "B1", "AZOTEA", "W10X12", 0, 1200, 1050, 400, 1200, 1050, Wd: 3.0, Wl: 1.5, Wmax: 2.5, S: 120_000, Estaciones: 9),   // más corta que la Lb de la hoja
        new("4", "B2", "AZOTEA", "AUTOW", 0, 1800, 1050, 700, 1800, 1050, Wd: 2.5, Wl: 1.0, Wmax: 1.8, S: 250_000, P: 300),
        new("5", "R1", "AZOTEA", "W18X50", 0, 2400, 1050, 900, 2400, 1150, Wd: 2.0, Wl: 0.5, Wmax: 1.0, S: 300_000, P: -2500, U3i: -0.02, U3j: -0.10),
        new("7", "B1", "N2", "W12X26", 0, 0, 700, 600, 0, 700, Wd: 3.5, Wl: 2.0, Wmax: 3.0, S: 350_000, P: 500),
        new("8", "B2", "N2", "W16X31", 0, 600, 700, 900, 600, 700, Wd: 9.0, Wl: 5.0, Wmax: 6.0, S: 600_000, P: -1500),
        new("12", "B1", "N1", "W16X31", 0, 0, 350, 800, 0, 350, Wd: 4.0, Wl: 2.0, Wmax: 3.0, S: 500_000, P: -25_000),   // con carga axial: un colector
        new("13", "B2", "N1", "W10X12", 0, 600, 350, 450, 600, 350, Wd: 1.5, Wl: 0.8, Wmax: 1.2, S: 80_000, ConServicio: false),
    };

    /// <summary>Lo que no debe salir (columnas, contravientos, concreto) y lo que se omite y se dice.</summary>
    private static readonly Barra[] Otras =
    {
        new("6", "D1", "AZOTEA", "LI4X4X1/4", 0, 3000, 1050, 600, 3000, 1050, Wd: 0.2, Wl: 0.1, Wmax: 0.1),      // horizontal, no es IR
        new("9", "B12", "N2", "W12X15", 0, 1200, 700, 600, 1200, 700, Wd: 2, Wl: 1, Wmax: 1.5),               // no está en IMCA5
        new("10", "B13", "N2", "IR 305X38.7", 0, 1800, 700, 600, 1800, 700, Wd: 2, Wl: 1, Wmax: 1.5),         // el nombre de IMCA: tampoco
        new("11", "B5", "N2", "W12X26", 0, 2400, 700, 600, 2400, 700, ConFuerzas: false),                      // sin resultados
        new("14", "B3", "N1", "T25X50", 0, 1200, 350, 600, 1200, 350, Wd: 5, Wl: 2, Wmax: 3),                 // trabe de concreto
        new("15", "B4", "N1", "SD-RARA", 0, 1800, 350, 600, 1800, 350, Wd: 1, Wl: 1, Wmax: 1),                // sección que no se puede leer
        new("21", "C1", "N1", "W14X90", 0, 0, 0, 0, 0, 350, Wd: 1, Wl: 1, Wmax: 1),                            // columnas
        new("22", "C2", "N1", "W14X90", 800, 0, 0, 800, 0, 350, Wd: 1, Wl: 1, Wmax: 1),
        new("23", "C1", "N2", "W14X90", 0, 0, 350, 0, 0, 700, Wd: 1, Wl: 1, Wmax: 1),
        new("24", "C2", "N2", "W14X90", 800, 0, 350, 800, 0, 700, Wd: 1, Wl: 1, Wmax: 1),
        new("31", "D1", "N1", "HSS6X6X3/8", 0, 0, 0, 800, 0, 350, Wd: 0.1, Wl: 0, Wmax: 0),                   // contravientos
        new("32", "D2", "N2", "HSS6X6X3/8", 0, 0, 350, 800, 0, 700, Wd: 0.1, Wl: 0, Wmax: 0),
    };

    /// <summary>Las barras con su modificador de I33 (sexto) distinto de 1: N2 B1 se deforma más de lo que permite la hoja (la deflexión gobierna).</summary>
    private static readonly Dictionary<string, double[]> ModificadoresDeBarras = new() { ["7"] = new[] { 1, 1, 1, 1, 1, 0.2, 1, 1.0 } };

    /// <summary>El peso de la sección W16X31 con su modificador (octavo) en 1.1: el peso propio de ETABS también.</summary>
    private static readonly Dictionary<string, double[]> ModificadoresDeSecciones = new() { ["W16X31"] = new[] { 1, 1, 1, 1, 1, 1, 1, 1.1 } };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Leer(plantilla, salida);
        Avisos(plantilla, salida);
        SoloEnEseLibro(hojas, salida);
        Cien(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static string SeccionDeAnalisis(Barra b) => b.Seccion == "AUTOW" ? "W16X31" : b.Seccion;

    /// <summary>El peso propio de ETABS de una barra (kgf/cm): área por peso volumétrico por los modificadores del peso.</summary>
    private static double PesoPropio(Barra b)
    {
        var s = Secciones.First(x => x.Nombre == SeccionDeAnalisis(b));
        var fw = (ModificadoresDeBarras.TryGetValue(b.Nombre, out var mb) ? mb[7] : 1) * (ModificadoresDeSecciones.TryGetValue(s.Nombre, out var ms) ? ms[7] : 1);
        return s.A * Gamma * fw;
    }

    private static double EI(Barra b)
    {
        var s = Secciones.First(x => x.Nombre == SeccionDeAnalisis(b));
        var fi = (ModificadoresDeBarras.TryGetValue(b.Nombre, out var mb) ? mb[5] : 1) * (ModificadoresDeSecciones.TryGetValue(s.Nombre, out var ms) ? ms[5] : 1);
        return E * s.I33 * fi;
    }

    private static void Modelo(IEnumerable<Barra> vigas, IEnumerable<Barra>? otras = null)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeAcero.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver
        ModeloFalsoDeFuerzas.Seleccionados.Add("Modal");   // lo que tenía seleccionado para la salida: tiene que volver

        foreach (var s in Secciones)
        {
            ModeloFalsoDeFuerzas.Secciones.Add(new ModeloFalsoDeFuerzas.SeccionFalsa(s.Nombre, (eFramePropType)s.Tipo, s.D, s.B, s.Material, s.Notas));

            if (s.A > 0)
            {
                ModeloFalsoDeAcero.Secciones[s.Nombre] = new ModeloFalsoDeAcero.PropiedadesDeSeccion(s.A, s.I33, s.I33 / 10, 2 * s.I33 / s.D, s.I33 / 5 / s.B, 1.12 * 2 * s.I33 / s.D,
                    1.5 * s.I33 / 5 / s.B, s.A / 20, s.D * 0.6, s.A * 0.5);
            }
        }

        foreach (var (nombre, tipo, peso) in new[] { ("A992Fy50", eMatType.Steel, Gamma), ("A500GrB", eMatType.Steel, Gamma), ("A36", eMatType.Steel, Gamma), ("CONC250", eMatType.Concrete, 2.4e-3) })
        {
            ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material(nombre, tipo, tipo == eMatType.Concrete ? 250 : 0));
            ModeloFalsoDeAcero.Materiales[nombre] = new ModeloFalsoDeAcero.Isotropo(tipo == eMatType.Concrete ? 221_359 : E, 0.3, (tipo == eMatType.Concrete ? 221_359 : E) / 2.6, peso);
        }

        foreach (var (k, v) in ModificadoresDeBarras)
        {
            ModeloFalsoDeAcero.ModificadoresDeBarras[k] = v;
        }

        foreach (var (k, v) in ModificadoresDeSecciones)
        {
            ModeloFalsoDeAcero.ModificadoresDeSecciones[k] = v;
        }

        foreach (var (n, t) in new[] { ("Modal", eLoadCaseType.Modal), (Muerta, eLoadCaseType.LinearStatic), (Viva, eLoadCaseType.LinearStatic), ("VIVAMAX", eLoadCaseType.LinearStatic) })
        {
            ModeloFalsoDeFuerzas.Casos.Add((n, t, 4));
        }

        foreach (var c in new[] { EnvX, EnvY, Grav, CargaMax, Servicio, Otra })
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, c.StartsWith("ENVOL", StringComparison.Ordinal) ? 1 : 0, new List<(eCNameType, string, double)>()));
        }

        foreach (var b in vigas.Concat(otras ?? Array.Empty<Barra>()))
        {
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(b.Nombre, b.Etiqueta, b.Piso, b.Seccion, "I" + b.Nombre, "J" + b.Nombre, b.X1, b.Y1, b.Z1, b.X2, b.Y2, b.Z2));

            if (b.Seccion == "AUTOW")
            {
                ModeloFalsoDeFuerzas.Automaticas[b.Nombre] = ("W16X31", "AUTOW");
            }

            if (b.ConFuerzas && Secciones.Any(s => s.Nombre == SeccionDeAnalisis(b) && s.A > 0))
            {
                Fuerzas(b);
            }
        }
    }

    /// <summary>Las cargas uniformes de cada combinación y caso (kgf/cm), con el peso propio en la muerta.</summary>
    private static double W(Barra b, string combo)
    {
        var wd = b.Wd + PesoPropio(b);
        return combo switch
        {
            EnvX or EnvY => 1.1 * (wd + b.Wl),
            Grav => (1.3 * wd) + (1.5 * b.Wmax),
            CargaMax => 1.4 * (wd + b.Wmax),
            Servicio => wd + b.Wl,
            Muerta => wd,
            Viva => b.Wl,
            Otra => 10 * (wd + b.Wl),
            _ => 0,
        };
    }

    /// <summary>
    /// Las curvas de cada combinación y caso como las da ETABS, cada una seguida, estación por estación: viga simplemente
    /// apoyada con carga uniforme, M = w·x(L−x)/2 y V = w(L/2 − x), y en las envolventes de sismo ±|S(1 − 2x/L)| y ±2S/L;
    /// la axial, constante (±P en las envolventes).
    /// </summary>
    private static IEnumerable<(string Combo, string Paso, double X, double P, double V2, double M3)> Curvas(Barra b)
    {
        var l = b.L;
        var xs = Enumerable.Range(0, b.Estaciones).Select(k => l * k / (b.Estaciones - 1)).ToList();

        foreach (var (combo, s, p) in new[] { (EnvX, b.S, b.P), (EnvY, 0.6 * b.S, 0.6 * b.P) })
        {
            foreach (var (paso, signo) in new[] { ("Max", 1.0), ("Min", -1.0) })
            {
                foreach (var x in xs)
                {
                    var w = W(b, combo);
                    yield return (combo, paso, x, signo * p, (w * ((l / 2) - x)) + (signo * 2 * s / l), (w * x * (l - x) / 2) + (signo * Math.Abs(s * (1 - (2 * x / l)))));
                }
            }
        }

        foreach (var combo in new[] { Grav, CargaMax, Servicio, Muerta, Viva, Otra })
        {
            if (combo == Servicio && !b.ConServicio)
            {
                continue;
            }

            var w = W(b, combo);

            foreach (var x in xs)
            {
                yield return (combo, string.Empty, x, combo == Grav ? 0.3 * b.P : 0, w * ((l / 2) - x), w * x * (l - x) / 2);
            }
        }
    }

    private static void Fuerzas(Barra b)
    {
        foreach (var (combo, paso, x, p, v2, m3) in Curvas(b))
        {
            ModeloFalsoDeFuerzas.Fuerzas.Add(new(b.Nombre, x, combo, paso, p, v2, 0, 0, 0, m3));
        }

        if (b.ConServicio)
        {
            ModeloFalsoDeAcero.Desplazamientos.Add(new("I" + b.Nombre, Servicio, string.Empty, 0, 0, b.U3i));
            ModeloFalsoDeAcero.Desplazamientos.Add(new("J" + b.Nombre, Servicio, string.Empty, 0, 0, b.U3j));
        }

        // Los de los casos (no se usan para U3: la deflexión se mide con la combinación de servicio).
        ModeloFalsoDeAcero.Desplazamientos.Add(new("I" + b.Nombre, Muerta, string.Empty, 0, 0, 10 * b.U3i));
        ModeloFalsoDeAcero.Desplazamientos.Add(new("J" + b.Nombre, Muerta, string.Empty, 0, 0, 10 * b.U3j));
    }

    // ------------------------------------------------------------------ lo esperado, de las fuerzas

    /// <summary>
    /// El renglón de la hoja ETABS que corresponde a una viga (B..X), calculado aquí: la envolvente de las combinaciones de
    /// C5 de sus renglones (Pu con su signo, Vu, Mu+, Mu−, la combinación de cada una), la deflexión de una viga simplemente
    /// apoyada (5wL⁴/384EI y la absoluta con los nudos) y las cargas equivalentes (la muerta sin el peso propio y la viva).
    /// Los que salen de integrar, con su tolerancia (Aprox).
    /// </summary>
    private static object?[] Esperado(Barra b)
    {
        var f = new object?[23];
        var s = SeccionDeAnalisis(b);
        var curvas = Curvas(b).Where(c => c.Combo is EnvX or EnvY or Grav or CargaMax).ToList();
        string Clave((string Combo, string Paso, double X, double P, double V2, double M3) c) => c.Combo;
        double pmax = 0, vmax = 0, mpos = 0, mneg = 0;
        string cv = string.Empty;

        foreach (var c in curvas)
        {
            if (Math.Abs(c.P) > Math.Abs(pmax))
            {
                pmax = c.P;
            }

            if (Math.Abs(c.V2) > vmax)
            {
                (vmax, cv) = (Math.Abs(c.V2), Clave(c));
            }

            mpos = Math.Max(mpos, c.M3);
            mneg = Math.Min(mneg, c.M3);
        }

        string DeMaximo(double m) => curvas.FirstOrDefault(c => c.M3 == m).Combo ?? string.Empty;
        (f[0], f[1], f[2], f[3], f[4], f[5]) = (b.Etiqueta, b.Piso, double.Parse(b.Nombre, Inv), s, Secciones.First(x => x.Nombre == s).Imca, b.L);
        (f[6], f[7], f[8], f[9], f[10]) = (pmax, vmax, mpos, mneg, Math.Max(mpos, -mneg));
        (f[11], f[12], f[19]) = (mpos >= -mneg ? DeMaximo(mpos) : DeMaximo(mneg), cv, mpos > 0 ? DeMaximo(mpos) : null);

        var ei = EI(b);
        var l = b.L;

        if (b.ConServicio)
        {
            var w = W(b, Servicio);
            double Flecha(double x) => w * x * ((l * l * l) - (2 * l * x * x) + (x * x * x)) / (24 * ei);
            var rel = 5 * w * Math.Pow(l, 4) / (384 * ei);
            var abs = Enumerable.Range(0, 2001).Select(k => l * k / 2000).Max(x => Math.Abs(b.U3i + ((b.U3j - b.U3i) * x / l) - Flecha(x)));
            (f[13], f[14], f[15], f[16]) = (new Aprox(rel), b.U3i, b.U3j, new Aprox(abs));
            (f[17], f[18]) = (new Aprox(l / rel), rel <= l / 240 ? "CUMPLE" : "NO CUMPLE");
        }
        else
        {
            f[13] = "sin resultado";
        }

        (f[20], f[21], f[22]) = (new Aprox(100 * b.Wd), 0.0, new Aprox(100 * b.Wl));
        return f;
    }

    /// <summary>Un número que sale de integrar (la deflexión, las cargas equivalentes): se compara con 0.5 % de tolerancia.</summary>
    private sealed record Aprox(double Valor);

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        Aprox a => "≈" + a.Valor.ToString("0.####", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Igual(object? a, object? b) => b switch
    {
        Aprox x => a is double y && Math.Abs(y - x.Valor) <= 0.005 * Math.Max(Math.Abs(x.Valor), 1e-9),
        _ => a is double x2 && b is double y2 ? Math.Abs(x2 - y2) <= 1e-9 * Math.Max(1, Math.Abs(y2)) : T(a) == T(b),
    };

    // ------------------------------------------------------------------ leer y calcular

    private static void Leer(string plantilla, string salida)
    {
        Console.WriteLine("[acero] LEER DE ETABS TODAS LAS VIGAS DE ACERO y CALCULAR TODAS LAS VIGAS");
        Modelo(Vigas, Otras);
        var copia = Path.Combine(salida, "Conexiones de Acero (2).xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var antes = Valores(calc, Revision, 170, 8);
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var macro in new[] { MacrosDeCadLink.LeerVigasDeAcero, MacrosDeCadLink.CalcularVigasDeAcero })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{macro}» completo", macros.Revisar(macro) is null, macros.Revisar(macro) ?? string.Empty);
        }

        Check("los módulos de CadLink están en las macros en memoria (CadLinkEtabs y CadLinkAcero) y no en el archivo",
            macros.Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloAcero) && macros.Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloEtabs)
            && ProyectoVba.Leer(copia).Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloAcero && m.Nombre != MacrosDeCadLink.ModuloEtabs));

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, host, Hoja);
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"LEER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        Check("un solo cuadro, el del final", host.Mensajes.Count == 1, string.Join(" | ", host.Mensajes));
        var unidades = string.Join(" ", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Distinct());
        Check("ETABS se quedó con las unidades del modelo (Ton-m) y las fuerzas y los desplazamientos se pidieron en kgf-cm",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C),
            $"{Simulador.Unidades}; {unidades}");
        Check("y con lo que tenía seleccionado para la salida (Modal)", ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "Modal" }),
            string.Join(", ", ModeloFalsoDeFuerzas.Seleccionados));
        Check("el cuadro dice cuántas vigas y cuántas por sección («9 vigas de acero leídas … W10X12: 2 · W12X26: 2 · W16X31: 4 · W18X50: 1»)",
            aviso.StartsWith("9 vigas de acero leídas de ETABS", StringComparison.Ordinal) && aviso.Contains("W10X12: 2 · W12X26: 2 · W16X31: 4 · W18X50: 1", StringComparison.Ordinal), aviso);
        Check("y lo que no se leyó, contado y con nombre: el ángulo, los dos perfiles que no están en IMCA5, la viga sin resultados y la sección que no se lee",
            aviso.Contains("1 viga de acero con una sección que no es IR (LI4X4X1/4: 1)", StringComparison.Ordinal)
            && aviso.Contains("2 vigas IR cuyo perfil no está en la hoja IMCA5 (IR 305X38.7: 1 · W12X15: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 viga sin resultados en las combinaciones de diseño: B5 (N2)", StringComparison.Ordinal)
            && aviso.Contains("1 sección cuya forma o material no se pudo leer (SD-RARA: 1; 1 barra): no se sabe si es una viga de acero.", StringComparison.Ordinal), aviso);
        Check("la que no tiene deflexión de servicio, el larguero leído por su nota, y las columnas y los contravientos que no son vigas",
            aviso.Contains("Sin deflexión de la combinación de servicio («sin resultado» en la columna O): B2 (N1)", StringComparison.Ordinal)
            && aviso.Contains("Inclinadas que se tratan como vigas por la nota «VIGA DE ACERO» de su sección: W18X50: 1", StringComparison.Ordinal)
            && aviso.Contains("No son vigas (no se leen): 4 columnas y 2 contravientos de acero", StringComparison.Ordinal), aviso);
        Check("la trabe de concreto (T25X50) no se menciona", !aviso.Contains("T25X50", StringComparison.Ordinal), aviso);

        // Los renglones: en orden de piso (de arriba hacia abajo) y de etiqueta, y cada uno con lo esperado.
        var orden = new[] { "3", "4", "1", "2", "5", "7", "8", "12", "13" };
        var leidos = Enumerable.Range(0, 11).Select(i => T(calc.Valor(Hoja, Fila0 + i, 4))).ToList();
        Check($"el orden: AZOTEA B1, B2, B3, B10, R1; N2 B1, B2; N1 B1, B2 (nombres {string.Join(" ", leidos.Take(9))})",
            leidos.Take(9).SequenceEqual(orden) && leidos.Skip(9).All(x => x.Length == 0), string.Join(" ", leidos));

        var malos = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var e = Esperado(Vigas.First(v => v.Nombre == orden[i]));

            for (var j = 0; j < 23; j++)
            {
                var v = calc.Valor(Hoja, Fila0 + i, 2 + j);

                if (!Igual(v, e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{Fila0 + i}: {T(v)} (se esperaba {T(e[j])})");
                }
            }
        }

        Check("cada renglón trae etiqueta, piso, nombre, sección de análisis, perfil de IMCA5, L, Pu, Vu, Mu+ y Mu− con sus combinaciones, la deflexión y las cargas equivalentes, como salen de las fuerzas",
            malos.Count == 0, string.Join(" · ", malos.Take(8)));
        var e1 = Esperado(Vigas[0]);
        Console.WriteLine($"        AZOTEA B3: Mu {T(e1[10])} ({e1[11]}), Vu {T(e1[7])} ({e1[12]}), Pu {T(e1[6])}, Δ {T(e1[13])}, wCM {T(e1[20])}, wCV {T(e1[22])}");
        Check("las fuerzas de la combinación que no está en C5 (1.1 CM + 1.1 CVINST, diez veces mayores) no se usaron",
            Enumerable.Range(0, 9).All(i => T(calc.Valor(Hoja, Fila0 + i, 13)) != Otra && T(calc.Valor(Hoja, Fila0 + i, 14)) != Otra));
        Check("las fórmulas de L/Δ y Δ ≤ L/240 de la macro, en los renglones con deflexión (y no en el que no la tiene)",
            Enumerable.Range(0, 8).All(i => calc.EsFormula(Hoja, Fila0 + i, 19) && calc.EsFormula(Hoja, Fila0 + i, 20))
            && !calc.EsFormula(Hoja, Fila0 + 8, 19) && !calc.EsFormula(Hoja, Fila0 + 8, 20));
        var listas = Enumerable.Range(0, 8).Select(i => T(calc.Valor(Hoja, 10 + i, 27)) + "/" + T(calc.Valor(Hoja, 10 + i, 28))).ToList();
        Check($"en AA y AB, los casos y las combinaciones del modelo, como los deja la macro ({string.Join(" · ", listas.Take(6))})",
            T(calc.Valor(Hoja, 9, 27)) == "Casos de carga del modelo" && listas[0] == "Modal/" + EnvX && listas[3] == "VIVAMAX/" + CargaMax && listas[5] == "/" + Otra && listas[6] == "/");

        // Lo mismo que «1. LEER VIGAS SELECCIONADAS EN ETABS» del libro con esas vigas seleccionadas (con «Solo vigas» en NO:
        // el larguero inclinado es un contraviento para ETABS y el libro lo saltaría).
        var otra = Path.Combine(salida, "acero-seleccionadas.xlsm");
        File.Copy(plantilla, otra, overwrite: true);
        ModeloFalsoDeFuerzas.Seleccion.AddRange(orden);
        var calc2 = LibroCalculo.Abrir(otra);
        calc2.Escribir(Hoja, 6, 3, "NO", out _);
        var h2 = new Anfitrion();
        var r2 = MacrosDelLibro.Leer(otra).Correr("LeerVigasSeleccionadasETABS", calc2, LibroConFormato.Abrir(otra), otra, h2, Hoja);
        var porNombre = Enumerable.Range(0, 9).GroupBy(i => T(calc2.Valor(Hoja, Fila0 + i, 4))).ToDictionary(g => g.Key, g => g.First());
        var distintos = new List<string>();

        for (var i = 0; i < 9; i++)
        {
            if (!porNombre.TryGetValue(T(calc.Valor(Hoja, Fila0 + i, 4)), out var k))
            {
                distintos.Add("falta " + T(calc.Valor(Hoja, Fila0 + i, 4)));
                continue;
            }

            for (var j = 2; j <= 24; j++)
            {
                var a = calc.Valor(Hoja, Fila0 + i, j);
                var b = calc2.Valor(Hoja, Fila0 + k, j);

                if (!Igual(a, b))
                {
                    distintos.Add($"{LibroConFormato.NombreColumna(j)}{Fila0 + i}: {T(a)} y el libro {T(b)}");
                }
            }
        }

        for (var i = 0; i < 12; i++)
        {
            foreach (var j in new[] { 27, 28 })
            {
                if (!Igual(calc.Valor(Hoja, 9 + i, j), calc2.Valor(Hoja, 9 + i, j)))
                {
                    distintos.Add($"{LibroConFormato.NombreColumna(j)}{9 + i}");
                }
            }
        }

        Check($"cada renglón es el mismo, número por número, que da «1. LEER VIGAS SELECCIONADAS EN ETABS» del libro, y también AA y AB ({r2.Estado}, {r2.Pasos} instrucciones)",
            r2.Estado == EstadoMacro.Terminada && distintos.Count == 0, string.Join(" · ", distintos.Take(8)) + " " + r2.Mensaje + " " + string.Join(" | ", h2.Mensajes));

        // El botón de REVISION DE VIGAS del libro (LeerVigaETABSaRevision: lo más crítico de las seleccionadas) también corre
        // en CadLink; antes se detenía en PerfilIMCA5 («No coinciden los tipos» en mt.SubMatches(0)).
        var otra2 = Path.Combine(salida, "acero-boton-revision.xlsm");
        File.Copy(plantilla, otra2, overwrite: true);
        var c4 = LibroCalculo.Abrir(otra2);
        var h4 = new Anfitrion();
        var r5 = MacrosDelLibro.Leer(otra2).Correr("LeerVigaETABSaRevision", c4, LibroConFormato.Abrir(otra2), otra2, h4, Revision);
        var muMax = orden.Where(n => n != "5").Max(n => (double)Esperado(Vigas.First(v => v.Nombre == n))[10]!);
        Check($"el botón de REVISION DE VIGAS del libro (LeerVigaETABSaRevision) corre en CadLink y escribe el Mu más crítico ({r5.Estado}, Mu = {T(c4.Valor(Revision, 9, 3))})",
            r5.Estado == EstadoMacro.Terminada && c4.Valor(Revision, 9, 3) is double mu && Math.Abs(mu - muMax) < 1e-6 * muMax
            && h4.Mensajes.Any(m => m.StartsWith("Valores más críticos de 8 viga(s) cargados en REVISION DE VIGAS", StringComparison.Ordinal)),
            $"{r5.Mensaje} en {r5.Donde} · " + string.Join(" | ", h4.Mensajes.Select(m => m.Split('\n')[0])));
        var h5 = new Anfitrion();
        var r6 = MacrosDelLibro.Leer(otra2).Correr("LeerVigasETABSaSecundarias", c4, LibroConFormato.Abrir(otra2), otra2, h5, "VIGAS SECUNDARIAS");
        Check($"y el de VIGAS SECUNDARIAS (LeerVigasETABSaSecundarias) también ({r6.Estado})",
            r6.Estado == EstadoMacro.Terminada && h5.Mensajes.Any(m => m.StartsWith("Valores más críticos de 8 viga(s) cargados en VIGAS SECUNDARIAS", StringComparison.Ordinal)),
            $"{r6.Mensaje} en {r6.Donde} · " + string.Join(" | ", h5.Mensajes.Select(m => m.Split('\n')[0])));
        ModeloFalsoDeFuerzas.Seleccion.Clear();

        // CALCULAR TODAS LAS VIGAS
        var r3 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, host, Hoja);
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"CALCULAR terminó ({r3.Estado}, {r3.Pasos} instrucciones, {r3.Tiempo.TotalSeconds:0.00} s)", r3.Estado == EstadoMacro.Terminada, $"{r3.Mensaje} en {r3.Donde}");
        var encabezados = Enumerable.Range(ColRes, 10).Select(c => T(calc.Valor(Hoja, 9, c))).ToList();
        Check($"los encabezados en el renglón 9, de AD a AM, con AC vacía ({string.Join(" | ", encabezados)})",
            encabezados.SequenceEqual(new[] { "Resultado", "No cumple", "D/C flexión", "D/C cortante", "D/C deflexión", "Gobierna", "Sección", "Pandeo lateral", "Lb (cm)", "Observaciones" })
            && calc.Valor(Hoja, 9, 29) is null && calc.Valor(Hoja, Fila0, 29) is null);

        var despues = Valores(calc, Revision, 170, 8);
        var cambiadas = antes.Keys.Union(despues.Keys).Where(k => !Igual(antes.GetValueOrDefault(k), despues.GetValueOrDefault(k))).ToList();
        Check("la hoja REVISION DE VIGAS quedó como estaba antes de calcular (todas sus celdas)", cambiadas.Count == 0,
            string.Join(", ", cambiadas.Take(8).Select(k => $"{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}")));

        // El resumen de cada viga: lo que da REVISION DE VIGAS con esa viga escrita a mano, por los nombres de sus renglones.
        var diferentes = new List<string>();
        var noCumplen = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var fila = Enumerable.Range(2, 23).Select(c => calc.Valor(Hoja, Fila0 + i, c)).ToArray();
            var esperado = AMano(plantilla, salida, fila);
            var hay = Enumerable.Range(ColRes, 10).Select(c => calc.Valor(Hoja, Fila0 + i, c)).ToArray();

            for (var j = 0; j < 10; j++)
            {
                if (!Igual(hay[j], esperado[j]))
                {
                    diferentes.Add($"{LibroConFormato.NombreColumna(ColRes + j)}{Fila0 + i}: «{T(hay[j])}» y a mano «{T(esperado[j])}»");
                }
            }

            if (T(hay[0]) == "NO CUMPLE")
            {
                noCumplen.Add($"{fila[0]} ({fila[1]})");
            }

            Console.WriteLine("        " + string.Join(" | ", hay.Select(T)));
        }

        Check("el resumen de cada viga (si cumple, lo que no cumple, las D/C, la que gobierna, la sección, el pandeo lateral, Lb y las observaciones) es el que da REVISION DE VIGAS con esa viga escrita a mano",
            diferentes.Count == 0, string.Join(" · ", diferentes.Take(5)));
        var largos = Enumerable.Range(0, orden.Length).SelectMany(i => Enumerable.Range(ColRes, 10).Select(c => T(calc.Valor(Hoja, Fila0 + i, c)))).Where(t => t.Length > 80).ToList();
        Check("los textos del resumen son de 80 letras o menos (la app de la hoja deja fuera de su tabla un renglón con un texto más largo)", largos.Count == 0,
            string.Join(" | ", largos));
        var cumplen = 9 - noCumplen.Count;
        Check($"el cuadro dice cuántas cumplen y cuáles no ({cumplen} y {noCumplen.Count}), la que no tiene deflexión, la que lleva carga axial y que Lb y Cb son los de la hoja",
            cuadro.StartsWith("9 vigas calculadas con la hoja REVISION DE VIGAS", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {(cumplen == 1 ? "cumple" : "cumplen")} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal))
            && cuadro.Contains("Sin deflexión de ETABS (no se revisó su deflexión): B2 (N1)", StringComparison.Ordinal)
            && cuadro.Contains("Con carga axial mayor que 0.1·A·Fy (16.1.2.1", StringComparison.Ordinal) && cuadro.Contains("revíselas aparte): B1 (N1).", StringComparison.Ordinal)
            && cuadro.Contains("Lb = 445 cm (o L, en las vigas más cortas) y el factor Cb («CUATRO MOMENTOS») son los de REVISION DE VIGAS", StringComparison.Ordinal), cuadro);
        Check("hay vigas que cumplen y vigas que no (la prueba distingue)", noCumplen.Count is > 0 and < 9, string.Join(", ", noCumplen));

        // Guardado: las macros del libro tal cual, y lo leído y calculado se queda.
        calc.Guardar(copia);
        Check("el xl/vbaProject.bin del libro guardado es idéntico byte por byte al de la plantilla", Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")));
        var vuelto = LibroCalculo.Abrir(copia);
        Check("vuelto a abrir, el libro trae los renglones y los resúmenes", T(vuelto.Valor(Hoja, Fila0, 4)) == "3" && T(vuelto.Valor(Hoja, Fila0, ColRes)) is "CUMPLE" or "NO CUMPLE"
                                                                          && T(vuelto.Valor(Hoja, 9, ColRes)) == "Resultado");
        var fv = LibroConFormato.Abrir(copia);
        var hv = fv.Hoja(Hoja)!;
        var eRes = fv.Estilos.Estilo(hv.EstiloEn(9, ColRes));
        var eX = fv.Estilos.Estilo(hv.EstiloEn(9, 24));
        Check($"los encabezados nuevos tienen el estilo de los de la tabla (relleno {eRes.Relleno}, negrita {eRes.Negrita})", eRes.Relleno == eX.Relleno && eRes.Negrita == eX.Negrita);

        // Igual que «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS» del libro, renglón por renglón.
        var conElBoton = new List<string>();

        foreach (var i in new[] { 0, 4, 6, 8 })
        {
            var copiaB = Path.Combine(salida, "acero-boton.xlsm");
            File.Copy(copia, copiaB, overwrite: true);
            var cb = LibroCalculo.Abrir(copiaB);
            var rb = MacrosDelLibro.Leer(copiaB).Correr("EnviarFilaARevision", cb, LibroConFormato.Abrir(copiaB), copiaB, new Anfitrion(), Hoja, (Fila0 + i, 3));
            var fila = Enumerable.Range(2, 23).Select(c => cb.Valor(Hoja, Fila0 + i, c)).ToArray();
            var acotada = LbAcotada(cb, fila);

            if (acotada)
            {
                // Lo que haría el usuario después del botón en una viga más corta que la Lb de la hoja: Lb = L.
                var rl = Enumerable.Range(5, 396).First(x => (Convert.ToString(cb.Valor(Revision, x, 2), Inv) ?? string.Empty).StartsWith("Longitud sin soporte lateral", StringComparison.Ordinal));
                cb.Escribir(Revision, rl, 3, ((double)fila[5]!).ToString("R", Inv), out _);
            }

            var resumen = Resumen(cb, fila, acotada);

            for (var j = 0; j < 10; j++)
            {
                if (rb.Estado != EstadoMacro.Terminada || !Igual(calc.Valor(Hoja, Fila0 + i, ColRes + j), resumen[j]))
                {
                    conElBoton.Add($"{LibroConFormato.NombreColumna(ColRes + j)}{Fila0 + i} ({rb.Estado}: «{T(calc.Valor(Hoja, Fila0 + i, ColRes + j))}» y «{T(resumen[j])}»)");
                }
            }
        }

        Check("y es el mismo que da REVISION DE VIGAS después de «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS» del libro (cuatro renglones: uno sin deflexión y uno más corto que la Lb de la hoja, con Lb = L escrita a mano)",
            conElBoton.Count == 0, string.Join(", ", conElBoton.Take(6)));

        // La hoja ETABS como app: los botones de CadLink junto a los del libro.
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault(Hoja);
        var app = AppDeHoja.Armar(vuelto, fv, Hoja, "Conexiones de Acero (2).xlsm", botones);
        Check("en la app de la hoja ETABS salen los dos botones del libro y los dos de CadLink", app.Botones.Count(b => MacrosDeCadLink.EsDeCadLink(b.Macro)) == 2 && app.Botones.Count() == 4,
            string.Join(" · ", app.Botones.Select(b => b.Texto)));

        // Otra vez LEER con menos vigas: borra lo leído y los resultados.
        Modelo(Vigas.Take(2));
        r = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, vuelto, fv, copia, host, Hoja);
        Check("LEER otra vez borra lo leído antes y los resultados del cálculo (2 vigas, sin resumen)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor(Hoja, Fila0 + 2, 4)).Length == 0 && vuelto.Valor(Hoja, Fila0, ColRes) is null && vuelto.Valor(Hoja, Fila0 + 2, ColRes) is null
            && T(vuelto.Valor(Hoja, 9, ColRes)) == "Resultado", r.Estado + " " + T(vuelto.Valor(Hoja, Fila0 + 2, 4)) + " " + T(vuelto.Valor(Hoja, Fila0, ColRes)));

        // Si ETABS no da la orientación de diseño, se decide por la geometría y sale lo mismo.
        Modelo(Vigas, Otras);
        ModeloFalsoDeAcero.FallarGetDesignOrientation = true;
        var geo = Path.Combine(salida, "acero-geometria.xlsm");
        File.Copy(plantilla, geo, overwrite: true);
        var c3 = LibroCalculo.Abrir(geo);
        var h3 = new Anfitrion();
        var r4 = MacrosDelLibro.Leer(geo).Correr(MacrosDeCadLink.LeerVigasDeAcero, c3, LibroConFormato.Abrir(geo), geo, h3, Hoja);
        var otrosRenglones = Enumerable.Range(0, 10).SelectMany(i => Enumerable.Range(2, 23).Where(c => !Igual(c3.Valor(Hoja, Fila0 + i, c), calc2.Valor(Hoja, Fila0 + porNombre.GetValueOrDefault(T(c3.Valor(Hoja, Fila0 + i, 4)), 50), c)))
            .Select(c => $"{LibroConFormato.NombreColumna(c)}{Fila0 + i}")).ToList();
        Check($"si ETABS no da la orientación de diseño (GetDesignOrientation), la geometría decide y salen las mismas vigas, con los mismos renglones ({r4.Estado})",
            r4.Estado == EstadoMacro.Terminada && T(c3.Valor(Hoja, Fila0 + 8, 4)) == "13" && T(c3.Valor(Hoja, Fila0 + 9, 4)).Length == 0 && otrosRenglones.Count == 0
            && (h3.Mensajes.LastOrDefault() ?? string.Empty).Contains("4 columnas y 2 contravientos", StringComparison.Ordinal),
            string.Join(", ", otrosRenglones.Take(6)) + " " + (h3.Mensajes.LastOrDefault() ?? string.Empty));
    }

    /// <summary>
    /// El resumen que da REVISION DE VIGAS de una copia limpia con esa viga escrita a mano: cada dato en la columna C del
    /// renglón que lo nombra en la columna B (Identificación, Mu, Vu, L, el perfil y, si la viga tiene deflexión de ETABS, el
    /// origen ETABS y la deflexión), como se llena en Excel.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] fila)
    {
        var copia = Path.Combine(salida, "acero-a-mano.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var c = LibroCalculo.Abrir(copia);
        int Renglon(string nombre) => Enumerable.Range(5, 396).First(r => (Convert.ToString(c.Valor(Revision, r, 2), Inv) ?? string.Empty).StartsWith(nombre, StringComparison.Ordinal));

        void Poner(string nombre, object? v)
        {
            if (!c.Escribir(Revision, Renglon(nombre), 3, v is double d ? d.ToString("R", Inv) : T(v), out var error))
            {
                throw new InvalidOperationException(error);
            }
        }

        Poner("Identificación", $"{T(fila[0])} / {T(fila[1])} (ETABS {T(fila[2])})");
        Poner("Momento último de diseño", fila[10]);
        Poner("Cortante último de diseño", fila[7]);
        Poner("Longitud de la viga", fila[5]);
        Poner("Perfil (hoja IMCA5)", fila[4]);

        if (fila[13] is double)
        {
            Poner("Origen de la deflexión total", "ETABS");
            Poner("Deflexión total de ETABS", fila[13]);
        }

        // Lb es la de la hoja, salvo en una viga más corta: entonces Lb = L.
        var acotada = LbAcotada(c, fila);

        if (acotada)
        {
            Poner("Longitud sin soporte lateral", fila[5]);
        }

        return Resumen(c, fila, acotada);
    }

    /// <summary>Si la Lb de la hoja es mayor que la viga (y entonces se revisa con Lb = L).</summary>
    private static bool LbAcotada(LibroCalculo c, object?[] fila)
    {
        var r = Enumerable.Range(5, 396).First(x => (Convert.ToString(c.Valor(Revision, x, 2), Inv) ?? string.Empty).StartsWith("Longitud sin soporte lateral", StringComparison.Ordinal));
        return c.Valor(Revision, r, 3) is double lb && fila[5] is double l && lb > l;
    }

    /// <summary>
    /// El resumen de lo que hay ahora en REVISION DE VIGAS (AD..AM), como lo pide la prueba: las revisiones de la columna D
    /// (las de deflexión, solo si la viga tiene deflexión de ETABS), las D/C de la columna C de los renglones de flexión,
    /// cortante y deflexión, la mayor, el tipo de sección, el comportamiento, Lb y las observaciones.
    /// </summary>
    private static object?[] Resumen(LibroCalculo c, object?[] fila, bool acotada)
    {
        int Renglon(string nombre) => Enumerable.Range(5, 396).First(r => (Convert.ToString(c.Valor(Revision, r, 2), Inv) ?? string.Empty).StartsWith(nombre, StringComparison.Ordinal));
        double? N(int r) => c.Valor(Revision, r, 3) is double d ? d : null;
        var conDelta = fila[13] is double;
        // Cada revisión con su nombre corto (el de la hoja hasta « (», «:» o « ≤»).
        var revisiones = new[]
        {
            ("Revisión: Sección tipo", "Sección tipo 1, 2 o 3"), ("Revisión: Flexión", "Flexión"), ("Revisión: Cortante", "Cortante"),
            ("Revisión: Deflexión total", "Deflexión total"), ("Revisión: Deflexión con elementos", "Deflexión con elementos no estructurales"),
            ("Revisión: Deflexión por carga viva", "Deflexión por carga viva"),
        };
        var malas = revisiones.Where(x => conDelta || !x.Item2.StartsWith("Deflexión", StringComparison.Ordinal))
            .Where(x => T(c.Valor(Revision, Renglon(x.Item1), 4)) == "NO CUMPLE").Select(x => x.Item2).ToList();
        var dcM = N(Renglon("Revisión: Flexión"));
        var dcV = N(Renglon("Revisión: Cortante"));
        var dcD = conDelta ? revisiones.Skip(3).Select(x => N(Renglon(x.Item1))).Where(x => x is not null).DefaultIfEmpty(null).Max() : null;
        var gob = new[] { ("Flexión", dcM), ("Cortante", dcV), ("Deflexión", dcD) }.Where(x => x.Item2 is not null).OrderByDescending(x => x.Item2).Select(x => x.Item1).FirstOrDefault();
        var obs = acotada ? "Lb = L: la de la hoja (445 cm) es mayor que L" : null;

        // Con carga axial mayor que 0.1·A·Fy (16.1.2.1), con el área y el Fy de la hoja.
        var py10 = 0.1 * (double)c.Valor(Revision, Renglon("Área, A"), 3)! * (double)c.Valor(Revision, Renglon("Esfuerzo de fluencia, Fy"), 3)!;

        if (fila[6] is double pu && Math.Abs(pu) > py10)
        {
            var axial = $"Pu = {Math.Abs(pu) / 1000:0.0} t > 0.1·A·Fy = {py10 / 1000:0.0} t: revísela en {(pu < 0 ? "flexocompresión (9.1)" : "flexotensión (9.2)")}";
            obs = obs is null ? axial : obs + " · " + axial;
        }

        if (!conDelta)
        {
            var sin = "Sin deflexión de ETABS: no se revisó la deflexión";
            obs = obs is null ? sin : obs + " · " + sin;
        }

        var congruencia = T(c.Valor(Revision, Renglon("Congruencia de datos"), 3));

        if (congruencia != "DATOS CONGRUENTES")
        {
            obs = obs is null ? congruencia : obs + " · " + congruencia;
        }

        return new object?[]
        {
            malas.Count == 0 ? "CUMPLE" : "NO CUMPLE", malas.Count == 0 ? null : string.Join(" · ", malas), dcM, dcV, dcD, gob,
            "Tipo " + T(c.Valor(Revision, Renglon("Tipo de la sección"), 3)), T(c.Valor(Revision, Renglon("Comportamiento"), 3)),
            c.Valor(Revision, Renglon("Longitud sin soporte lateral"), 3), obs,
        };
    }

    private static Dictionary<(int Fila, int Columna), object?> Valores(LibroCalculo c, string hoja, int filas, int columnas) =>
        c.Valores(hoja, new RangoCeldas(1, 1, filas, columnas));

    private static byte[] Parte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    // ------------------------------------------------------------------ los avisos

    private static void Avisos(string plantilla, string salida)
    {
        Console.WriteLine("[acero] los avisos: sin analizar, ETABS cerrado, una combinación que falta, un caso que falta, sin vigas de acero, ETABS que falla");
        var copia = Path.Combine(salida, "acero-avisos.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var original = Valores(calc, Hoja, 80, 40);
        bool SinCambio() => Valores(calc, Hoja, 80, 40).Count == original.Count && Valores(calc, Hoja, 80, 40).All(kv => Igual(kv.Value, original.GetValueOrDefault(kv.Key)));

        string Correr(Action? preparar = null)
        {
            Modelo(Vigas, Otras);
            preparar?.Invoke();
            var h = new Anfitrion();
            macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, h, Hoja);
            return string.Join(" | ", h.Mensajes);
        }

        var m1 = Correr(() => Simulador.Bloqueado = false);
        Check("con el modelo sin analizar: «El modelo no tiene resultados. Corra el análisis en ETABS.» y la hoja no cambia",
            m1 == "El modelo no tiene resultados. Corra el análisis en ETABS." && SinCambio(), m1);
        var m2 = Correr(() => Simulador.Cerrado = true);
        Check("con ETABS cerrado: «No se encontró ETABS abierto.» y la hoja no cambia", m2 == "No se encontró ETABS abierto." && SinCambio(), m2);
        var m3 = Correr(() => ModeloFalsoDeFuerzas.Combinaciones.RemoveAll(c => c.Nombre == CargaMax));
        Check("si una combinación de diseño de C5 no existe: lo dice (como la macro del libro), no lee nada y ETABS se queda con sus unidades",
            m3.StartsWith("Estas combinaciones de diseño no existen en el modelo (celda C5, grupo B):", StringComparison.Ordinal) && m3.Contains("1.4 CARGA MAX", StringComparison.Ordinal)
            && SinCambio() && Simulador.Unidades == eUnits.Ton_m_C, m3);
        var m4 = Correr(() => ModeloFalsoDeFuerzas.Combinaciones.RemoveAll(c => c.Nombre == Servicio));
        Check("si la combinación de servicio de C3 no existe: el aviso de la macro, y no lee nada",
            m4 == "La combinación de servicio 'CM+CMEDIA' no existe en el modelo.\r\nEscriba en la celda C3 el nombre que usa ETABS." && SinCambio(), m4);

        var m5 = Correr(() => ModeloFalsoDeFuerzas.Casos.RemoveAll(c => c.Nombre == Viva));
        Check("si un caso de Q3 a Q6 no existe: lee todo menos las cargas equivalentes, y lo dice",
            m5.StartsWith("9 vigas de acero leídas", StringComparison.Ordinal) && m5.Contains("El caso de carga 'CMEDIA' (celdas Q3 a Q6) no existe en el modelo", StringComparison.Ordinal)
            && calc.Valor(Hoja, Fila0, 22) is null && calc.Valor(Hoja, Fila0, 24) is null && calc.Valor(Hoja, Fila0, 15) is double, m5);

        // Si ETABS falla a media lectura, sus unidades regresan igual y la hoja no cambia.
        original = Valores(calc, Hoja, 80, 40);
        var m6 = Correr(() => ModeloFalsoDeFuerzas.FallarGetAllFrames = true);
        Check("si ETABS falla a media lectura (GetAllFrames), lo dice, ETABS se queda con sus unidades (Ton-m) y su salida, y la hoja no cambia",
            m6.StartsWith("No se pudo leer el modelo de ETABS", StringComparison.Ordinal) && Simulador.Unidades == eUnits.Ton_m_C
            && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "Modal" }) && SinCambio(), m6);

        // Un modelo sin vigas de acero: dice qué se lee y no borra lo que había.
        var m7 = Correr(() =>
        {
            ModeloFalsoDeFuerzas.Barras.RemoveAll(b => ModeloFalsoDeFuerzas.Secciones.FirstOrDefault(s => s.Nombre == b.Seccion)?.Material != "CONC250" && !b.Seccion.StartsWith("W14", StringComparison.Ordinal));
        });
        Check("sin vigas de acero (solo la trabe de concreto y las columnas): dice qué barras se leen, cuenta las columnas, y la hoja no cambia",
            m7.StartsWith("No se leyó ninguna viga de acero: la hoja ETABS se quedó como estaba.", StringComparison.Ordinal)
            && m7.Contains("orientación de diseño es viga", StringComparison.Ordinal) && m7.Contains("4 columnas", StringComparison.Ordinal) && SinCambio(), m7);

        // CALCULAR sin vigas en la hoja.
        var limpio = Path.Combine(salida, "acero-sin-vigas.xlsm");
        File.Copy(plantilla, limpio, overwrite: true);
        var cl = LibroCalculo.Abrir(limpio);

        for (var f = Fila0; f <= 80; f++)
        {
            cl.Escribir(Hoja, f, 4, string.Empty, out _);
        }

        var hc = new Anfitrion();
        MacrosDelLibro.Leer(limpio).Correr(MacrosDeCadLink.CalcularVigasDeAcero, cl, LibroConFormato.Abrir(limpio), limpio, hc, Hoja);
        Check("CALCULAR con la hoja ETABS sin vigas: dice que hay que leerlas primero", (hc.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("La hoja ETABS no tiene vigas.", StringComparison.Ordinal),
            string.Join(" | ", hc.Mensajes));

        // La plantilla trae 65 vigas de un modelo de verdad (leídas con el botón 1): CALCULAR las revisa sin leer nada de ETABS.
        var tal = Path.Combine(salida, "acero-plantilla.xlsm");
        File.Copy(plantilla, tal, overwrite: true);
        var ct = LibroCalculo.Abrir(tal);
        var ht = new Anfitrion();
        var rt = MacrosDelLibro.Leer(tal).Correr(MacrosDeCadLink.CalcularVigasDeAcero, ct, LibroConFormato.Abrir(tal), tal, ht, Hoja);
        var cuadro = ht.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"las 65 vigas que trae la plantilla (de un modelo de verdad) se calculan sin leer de ETABS ({rt.Tiempo.TotalSeconds:0.0} s): {cuadro.Split('\n')[0].Trim()}",
            rt.Estado == EstadoMacro.Terminada && cuadro.StartsWith("65 vigas calculadas", StringComparison.Ordinal), cuadro);

        // Lb decide: la misma corrida con Lb = 50 cm (el patín con soporte lateral continuo) y con «=C11» (Lb = L de cada viga).
        var resultados = new List<string>();

        foreach (var lb in new[] { "50", "=C11" })
        {
            var t2 = Path.Combine(salida, "acero-plantilla-lb.xlsm");
            File.Copy(plantilla, t2, overwrite: true);
            var ct2 = LibroCalculo.Abrir(t2);
            ct2.Escribir(Revision, 12, 3, lb, out _);
            var ht2 = new Anfitrion();
            MacrosDelLibro.Leer(t2).Correr(MacrosDeCadLink.CalcularVigasDeAcero, ct2, LibroConFormato.Abrir(t2), t2, ht2, Hoja);
            var lbs = Enumerable.Range(0, 65).All(i => Igual(ct2.Valor(Hoja, Fila0 + i, ColRes + 8), lb == "50" ? 50.0 : ct2.Valor(Hoja, Fila0 + i, 7)));
            resultados.Add($"{lb}: {(ht2.Mensajes.LastOrDefault() ?? string.Empty).Split('\n')[0].Split(": ").Last().Trim()} (Lb de cada viga {(lbs ? "bien" : "mal")}, la hoja {(ct2.EsFormula(Revision, 12, 3) == (lb != "50") ? "como estaba" : "cambió")})");
        }

        Check($"con Lb = 50 cm en REVISION DE VIGAS cumplen las 65; con «=C11» cada una se revisa con Lb = su L, y la fórmula vuelve ({string.Join(" · ", resultados)})",
            resultados.Count == 2 && resultados[0] == "50: 65 cumplen y 0 no. (Lb de cada viga bien, la hoja como estaba)"
            && resultados[1] == "=C11: 0 cumplen y 65 no. (Lb de cada viga bien, la hoja como estaba)", string.Join(" · ", resultados));
    }

    // ------------------------------------------------------------------ los botones, solo en ese libro

    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[acero] los botones de CadLink salen solo en Conexiones de Acero");
        var conBotones = new List<string>();

        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x).Where(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloAcero + ".", StringComparison.Ordinal)).ToList();
            var m = ruta.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase) && MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloAcero);

            if (b.Count > 0 || m)
            {
                conBotones.Add(Path.GetFileName(ruta));
            }
        }

        Check($"de los libros de Plantillas/Hojas, solo Conexiones de Acero trae los botones y el módulo de CadLinkAcero ({string.Join(" · ", conBotones)})",
            conBotones.SequenceEqual(new[] { Libro }));
        // CadLinkEtabs, el que comparten, nunca va solo: va con el módulo del libro que lo usa (aquí, CadLinkAcero).
        var conEtabs = Directory.GetFiles(hojas, "*.xls*").OrderBy(x => x).Select(x => (Libro: Path.GetFileName(x), Modulos: MacrosDelLibro.Leer(x).Modulos.Select(m => m.Nombre).ToList()))
            .Where(x => x.Modulos.Contains(MacrosDeCadLink.ModuloEtabs)).ToList();
        Check($"y CadLinkEtabs, el que comparten, va solo en los libros con otro módulo de CadLink que lo usa ({string.Join(" · ", conEtabs.Select(x => x.Libro))})",
            conEtabs.Any(x => x.Libro == Libro && x.Modulos.Contains(MacrosDeCadLink.ModuloAcero))
            && conEtabs.All(x => x.Modulos.Any(m => m.StartsWith("CadLink", StringComparison.Ordinal) && m != MacrosDeCadLink.ModuloEtabs)));

        var copia = Path.Combine(salida, "ACERO (2).xlsm");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault(Hoja) ?? new List<BotonMacro>();
        var textos = string.Join(" · ", etabs.Select(x => $"{x.Texto} {LibroConFormato.NombreColumna(x.Columna1)}{x.Fila1}:{LibroConFormato.NombreColumna(x.Columna2)}{x.Fila2}"));
        Check($"en la copia con otro nombre también, en la hoja ETABS a la derecha de los del libro y a su altura ({textos})",
            etabs.Count == 4 && etabs[2].Texto == "LEER DE ETABS TODAS LAS VIGAS DE ACERO" && etabs[3].Texto == "CALCULAR TODAS LAS VIGAS"
            && etabs[2].Fila1 == etabs[1].Fila1 && etabs[2].Columna1 > etabs[1].Columna2 && etabs[3].Columna1 == etabs[2].Columna2
            && (botones.GetValueOrDefault(Revision)?.Count ?? 0) == 1);

        var f = new FuentesDelLibro();
        f.Hojas.AddRange(new[] { Hoja, Revision, "IMCA5" });
        Check("un libro con las hojas ETABS, REVISION DE VIGAS e IMCA5 pero sin el módulo ETABS_Vigas no es Conexiones de Acero", !MacrosDeCadLink.EsLibroDeAcero(f));
        var t = ProyectoVba.Leer(copia);
        Check("con el módulo y las hojas sí lo es", MacrosDeCadLink.EsLibroDeAcero(t) && MacrosDeCadLink.Modulos(t).Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloAcero }));
        t.Hojas.Remove("IMCA5");
        Check("ni uno sin la hoja IMCA5", !MacrosDeCadLink.EsLibroDeAcero(t) && MacrosDeCadLink.Modulos(t).Count == 0);
    }

    // ------------------------------------------------------------------ muchas vigas

    private static void Cien(string plantilla, string salida)
    {
        Console.WriteLine("[acero] 150 vigas (cuánto tarda)");
        var vigas = new List<Barra>();
        var pisos = new[] { ("N1", 350.0), ("N2", 700.0), ("AZOTEA", 1050.0) };

        for (var p = 0; p < 3; p++)
        {
            for (var k = 0; k < 50; k++)
            {
                var l = 450 + (25 * (k % 9));
                var s = new[] { "W12X26", "W16X31", "W10X12" }[k % 3];
                vigas.Add(new Barra($"{(p * 100) + k + 1}", $"B{k + 1}", pisos[p].Item1, s, 0, 300 * k, pisos[p].Item2, l, 300 * k, pisos[p].Item2,
                    Wd: 1.5 + (0.1 * (k % 7)), Wl: 0.8, Wmax: 1.2, S: 100_000 + (20_000 * (k % 5))));
            }
        }

        Modelo(vigas);
        var copia = Path.Combine(salida, "acero-cien.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, host, Hoja);
        var r2 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, host, Hoja);
        Console.WriteLine($"        LEER {r1.Tiempo.TotalSeconds:0.00} s ({r1.Pasos} instrucciones, {ModeloFalsoDeAcero.LlamadasDePropiedades} GetSectProps, {ModeloFalsoDeAcero.LlamadasDeDesplazamientos} JointDispl) · CALCULAR {r2.Tiempo.TotalSeconds:0.00} s ({r2.Pasos} instrucciones)");
        Check($"150 vigas: LEER en {r1.Tiempo.TotalSeconds:0.00} s y CALCULAR en {r2.Tiempo.TotalSeconds:0.00} s; las propiedades se piden una vez por sección y cada nudo una vez",
            r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("150 vigas de acero leídas", StringComparison.Ordinal))
            && host.Mensajes.Any(m => m.StartsWith("150 vigas calculadas", StringComparison.Ordinal)) && ModeloFalsoDeAcero.LlamadasDePropiedades == 3
            && ModeloFalsoDeAcero.LlamadasDeDesplazamientos == 300 && r1.Tiempo.TotalSeconds < 60 && r2.Tiempo.TotalSeconds < 120,
            string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0])) + $" · {ModeloFalsoDeAcero.LlamadasDePropiedades} · {ModeloFalsoDeAcero.LlamadasDeDesplazamientos}");
    }
}
