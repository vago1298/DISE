using System.Globalization;
using System.IO.Compression;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Sap = SAP2000v1;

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
    private const int ColClaro = 25; // Y
    private const int ColLb = 26;    // Z
    private const int ColLbL = 29;   // AC
    private const int ColLeida = 40; // AN (oculta)
    private const int ColNotaLb = 41;  // AO: de dónde salió la Lb (una fórmula)
    private const int ColLbLeida = 42; // AP (oculta): la Lb que se leyó
    private const int ColTextoLb = 43; // AQ (oculta): la nota de la lectura

    /// <summary>Lo que dice «Lb: de dónde sale» de una viga a la que no le llega nada: su Lb es su claro.</summary>
    private const string SinSecundarias = "el claro: no le llegan secundarias";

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
    /// servicio (cm). Sin servicio: no tiene fuerzas en la combinación de servicio; sin fuerzas: no tiene ninguna. Sus nudos se
    /// llaman «I» y «J» con su nombre, salvo que se den (I y J: dos barras que comparten un nudo).
    /// </summary>
    private sealed record Barra(string Nombre, string Etiqueta, string Piso, string Seccion, double X1, double Y1, double Z1, double X2, double Y2, double Z2,
        double Wd = 0, double Wl = 0, double Wmax = 0, double S = 0, double P = 0, int Estaciones = 11, double U3i = -0.05, double U3j = -0.08,
        bool ConServicio = true, bool ConFuerzas = true, string? I = null, string? J = null)
    {
        public double L => Math.Sqrt(Math.Pow(X2 - X1, 2) + Math.Pow(Y2 - Y1, 2) + Math.Pow(Z2 - Z1, 2));

        public string NudoI => I ?? "I" + Nombre;

        public string NudoJ => J ?? "J" + Nombre;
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
        ("W14X176", 1, "A992Fy50", "", 38.6, 39.6, 335.0, 89_500, null),                                              // del catálogo AISC 16, no está en IMCA5
        ("W12X26 LARGUERO", 1, "A992Fy50", "Viga de acero (larguero de la cubierta)", 31.0, 16.5, 49.35, 8491, "W - 12'' x 26.07 lb/ft"),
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
        Claros(plantilla, salida);
        LbQueSeQueda(plantilla, salida);
        Secundarias(plantilla, salida);
        SecundariasEnSap2000(plantilla, salida);
        Avisos(plantilla, salida);
        SoloEnEseLibro(hojas, salida);
        Cien(plantilla, salida);
        Sap2000(plantilla, salida);
        CatalogoDeSap2000(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static string SeccionDeAnalisis(Barra b) => b.Seccion == "AUTOW" ? "W16X31" : b.Seccion;

    /// <summary>El peso propio de ETABS de una barra (kgf/cm): área por peso volumétrico por los modificadores del peso.</summary>
    private static double PesoPropio(Barra b)
    {
        var s = DatosDeSeccion(SeccionDeAnalisis(b));
        var fw = (ModificadoresDeBarras.TryGetValue(b.Nombre, out var mb) ? mb[7] : 1) * (ModificadoresDeSecciones.TryGetValue(s.Nombre, out var ms) ? ms[7] : 1);
        return s.A * Gamma * fw;
    }

    private static double EI(Barra b)
    {
        var s = DatosDeSeccion(SeccionDeAnalisis(b));
        var fi = (ModificadoresDeBarras.TryGetValue(b.Nombre, out var mb) ? mb[5] : 1) * (ModificadoresDeSecciones.TryGetValue(s.Nombre, out var ms) ? ms[5] : 1);
        return E * s.I33 * fi;
    }

    /// <summary>Las secciones de un modelo de SAP2000 que no están en Secciones (las del catálogo AISC 16): área e I33.</summary>
    private static readonly Dictionary<string, (double A, double I33)> OtrasSecciones = new(StringComparer.Ordinal);

    private static (string Nombre, double A, double I33) DatosDeSeccion(string nombre) =>
        Secciones.Any(x => x.Nombre == nombre) ? Secciones.Where(x => x.Nombre == nombre).Select(x => (x.Nombre, x.A, x.I33)).First() : (nombre, OtrasSecciones[nombre].A, OtrasSecciones[nombre].I33);

    private static void Modelo(IEnumerable<Barra> vigas, IEnumerable<Barra>? otras = null)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeAcero.Reiniciar();
        ModeloFalsoDeClaros.Reiniciar();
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
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(b.Nombre, b.Etiqueta, b.Piso, b.Seccion, b.NudoI, b.NudoJ, b.X1, b.Y1, b.Z1, b.X2, b.Y2, b.Z2));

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

        // Un nudo que comparten dos barras se da una vez (el de la primera).
        void Desplazar(string nudo, string combo, double u3)
        {
            if (ModeloFalsoDeAcero.Desplazamientos.All(d => d.Nudo != nudo || d.Combinacion != combo))
            {
                ModeloFalsoDeAcero.Desplazamientos.Add(new(nudo, combo, string.Empty, 0, 0, u3));
            }
        }

        if (b.ConServicio)
        {
            Desplazar(b.NudoI, Servicio, b.U3i);
            Desplazar(b.NudoJ, Servicio, b.U3j);
        }

        // Los de los casos (no se usan para U3: la deflexión se mide con la combinación de servicio).
        Desplazar(b.NudoI, Muerta, 10 * b.U3i);
        Desplazar(b.NudoJ, Muerta, 10 * b.U3j);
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

        // Lo que agrega CadLink a la derecha de cada renglón: el claro (aquí, el largo de cada viga: ninguna está partida en tramos),
        // Lb = el claro, Lb/L (una fórmula) y de qué programa y barra son.
        var conLb = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var (l, claro, lb, lbl, leida) = (calc.Valor(Hoja, Fila0 + i, 7), calc.Valor(Hoja, Fila0 + i, ColClaro), calc.Valor(Hoja, Fila0 + i, ColLb),
                calc.Valor(Hoja, Fila0 + i, ColLbL), T(calc.Valor(Hoja, Fila0 + i, ColLeida)));

            var (nota, lbLeida, textoLb) = (T(calc.Valor(Hoja, Fila0 + i, ColNotaLb)), calc.Valor(Hoja, Fila0 + i, ColLbLeida), T(calc.Valor(Hoja, Fila0 + i, ColTextoLb)));

            if (!Igual(claro, l) || !Igual(lb, l) || !calc.EsFormula(Hoja, Fila0 + i, ColLbL) || !Igual(lbl, 1.0) || leida != $"ETABS {orden[i]} | {Archivo(Simulador.ModeloDeLaSesion)}"
                || !calc.EsFormula(Hoja, Fila0 + i, ColNotaLb) || nota != SinSecundarias || !Igual(lbLeida, l) || textoLb != SinSecundarias)
            {
                conLb.Add($"renglón {Fila0 + i}: L {T(l)}, claro {T(claro)}, Lb {T(lb)}, Lb/L {T(lbl)}, «{leida}», «{nota}», leída {T(lbLeida)}, «{textoLb}»");
            }
        }

        Check("a la derecha de cada renglón, lo de CadLink: el claro (aquí el largo de cada viga, ninguna está partida en tramos), Lb = el claro (no les llegan " +
              "secundarias), Lb/L (una fórmula: 1.00), «ETABS», el nombre de la barra y el archivo del modelo, y de dónde salió la Lb («el claro: no le llegan " +
              "secundarias», una fórmula que muestra la nota oculta de la lectura); el cuadro dice de dónde sale Lb",
            conLb.Count == 0 && aviso.Contains("Lb (columna «Lb (cm)»): la mayor separación entre los puntos donde está arriostrada cada viga, sus apoyos y donde le llegan " +
                                               "las secundarias (o la cruza otra viga, o le llega un contraviento fuera de su plano); sin secundarias, su claro (columna «Claro (cm)», " +
                                               "de apoyo a apoyo). De dónde salió cada una: columna «Lb: de dónde sale».", StringComparison.Ordinal)
            && !aviso.Contains("Vigas partidas en tramos", StringComparison.Ordinal) && !aviso.Contains("ya tenía", StringComparison.Ordinal)
            && !aviso.Contains("Con secundarias", StringComparison.Ordinal),
            string.Join(" · ", conLb.Take(4)) + " " + aviso);
        Check($"las notas de las secciones I se leen con PropFrame.GetISection, el nombre de la API de ETABS y de SAP2000 ({ModeloFalsoDeClaros.LlamadasDeGetISection} llamadas), " +
              "y el larguero inclinado se leyó por su nota",
            ModeloFalsoDeClaros.LlamadasDeGetISection > 0 && aviso.Contains("Inclinadas que se tratan como vigas por la nota", StringComparison.Ordinal));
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
        Check($"los encabezados en el renglón 9, de AD a AM ({string.Join(" | ", encabezados)}), y los de las columnas de Lb: Y «Claro (cm)», Z «Lb (cm)», AC «Lb/L», " +
              "AN «Leída de», AO «Lb: de dónde sale», AP «Lb leída (cm)» y AQ «Nota de la Lb»",
            encabezados.SequenceEqual(new[] { "Resultado", "No cumple", "D/C flexión", "D/C cortante", "D/C deflexión", "Gobierna", "Sección", "Pandeo lateral", "Lb (cm)", "Observaciones" })
            && T(calc.Valor(Hoja, 9, ColClaro)) == "Claro (cm)" && T(calc.Valor(Hoja, 9, ColLb)) == "Lb (cm)" && T(calc.Valor(Hoja, 9, ColLbL)) == "Lb/L"
            && T(calc.Valor(Hoja, 9, ColLeida)) == "Leída de" && T(calc.Valor(Hoja, 9, ColNotaLb)) == "Lb: de dónde sale"
            && T(calc.Valor(Hoja, 9, ColLbLeida)) == "Lb leída (cm)" && T(calc.Valor(Hoja, 9, ColTextoLb)) == "Nota de la Lb");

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
            var esperado = AMano(plantilla, salida, fila, (double)calc.Valor(Hoja, Fila0 + i, ColLb)!);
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
        Check($"el cuadro dice cuántas cumplen y cuáles no ({cumplen} y {noCumplen.Count}), la que no tiene deflexión, la que lleva carga axial, que Lb es la de cada renglón y Cb el de la hoja",
            cuadro.StartsWith("9 vigas calculadas con la hoja REVISION DE VIGAS", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {(cumplen == 1 ? "cumple" : "cumplen")} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal))
            && cuadro.Contains("Sin deflexión de ETABS (no se revisó su deflexión): B2 (N1)", StringComparison.Ordinal)
            && cuadro.Contains("Con carga axial mayor que 0.1·A·Fy (16.1.2.1", StringComparison.Ordinal) && cuadro.Contains("revíselas aparte): B1 (N1).", StringComparison.Ordinal)
            && cuadro.Contains("Lb es la de cada renglón (columna «Lb (cm)» de la hoja ETABS): al leer las vigas con CadLink, la mayor separación entre las secundarias " +
                               "que le llegan, o su claro (de apoyo a apoyo) si no le llega ninguna.", StringComparison.Ordinal)
            && cuadro.Contains("El factor Cb («CUATRO MOMENTOS») es el de REVISION DE VIGAS, el mismo para todas las vigas.", StringComparison.Ordinal)
            && !cuadro.Contains("Sin Lb en su renglón", StringComparison.Ordinal), cuadro);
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
        Check($"los encabezados nuevos tienen el estilo de los de la tabla (relleno {eRes.Relleno}, negrita {eRes.Negrita})", eRes.Relleno == eX.Relleno && eRes.Negrita == eX.Negrita
            && fv.Estilos.Estilo(hv.EstiloEn(9, ColLb)).Relleno == eX.Relleno);
        Check($"las columnas AN («Leída de»), AP («Lb leída») y AQ («Nota de la Lb») van ocultas (anchos {hv.AnchoColumna(ColLeida):0.##}, {hv.AnchoColumna(ColLbLeida):0.##} y " +
              $"{hv.AnchoColumna(ColTextoLb):0.##}), y Y, Z, AC y AO («Lb: de dónde sale») se ven",
            hv.AnchoColumna(ColLeida) <= 0.01 && hv.AnchoColumna(ColLbLeida) <= 0.01 && hv.AnchoColumna(ColTextoLb) <= 0.01
            && hv.AnchoColumna(ColClaro) > 1 && hv.AnchoColumna(ColLb) > 1 && hv.AnchoColumna(ColLbL) > 1 && hv.AnchoColumna(ColNotaLb) > 1);

        // Igual que «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS» del libro, renglón por renglón.
        var conElBoton = new List<string>();

        foreach (var i in new[] { 0, 4, 6, 8 })
        {
            var copiaB = Path.Combine(salida, "acero-boton.xlsm");
            File.Copy(copia, copiaB, overwrite: true);
            var cb = LibroCalculo.Abrir(copiaB);
            var rb = MacrosDelLibro.Leer(copiaB).Correr("EnviarFilaARevision", cb, LibroConFormato.Abrir(copiaB), copiaB, new Anfitrion(), Hoja, (Fila0 + i, 3));
            var fila = Enumerable.Range(2, 23).Select(c => cb.Valor(Hoja, Fila0 + i, c)).ToArray();

            // Lo que haría el usuario después del botón: escribir en REVISION DE VIGAS la Lb del renglón (el botón 2 no la cambia).
            var rl = Enumerable.Range(5, 396).First(x => (Convert.ToString(cb.Valor(Revision, x, 2), Inv) ?? string.Empty).StartsWith("Longitud sin soporte lateral", StringComparison.Ordinal));
            cb.Escribir(Revision, rl, 3, ((double)cb.Valor(Hoja, Fila0 + i, ColLb)!).ToString("R", Inv), out _);
            var resumen = Resumen(cb, fila);

            for (var j = 0; j < 10; j++)
            {
                if (rb.Estado != EstadoMacro.Terminada || !Igual(calc.Valor(Hoja, Fila0 + i, ColRes + j), resumen[j]))
                {
                    conElBoton.Add($"{LibroConFormato.NombreColumna(ColRes + j)}{Fila0 + i} ({rb.Estado}: «{T(calc.Valor(Hoja, Fila0 + i, ColRes + j))}» y «{T(resumen[j])}»)");
                }
            }
        }

        Check("y es el mismo que da REVISION DE VIGAS después de «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS» del libro y la Lb del renglón escrita a mano (cuatro renglones, uno sin deflexión)",
            conElBoton.Count == 0, string.Join(", ", conElBoton.Take(6)));

        // La hoja ETABS como app: los botones de CadLink junto a los del libro.
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault(Hoja);
        var app = AppDeHoja.Armar(vuelto, fv, Hoja, "Conexiones de Acero (2).xlsm", botones);
        Check("en la app de la hoja ETABS salen los dos botones del libro y los tres de CadLink (leer de ETABS, leer de SAP2000 y calcular)",
            app.Botones.Count(b => MacrosDeCadLink.EsDeCadLink(b.Macro)) == 3 && app.Botones.Count() == 5
            && app.Botones.Select(b => b.Macro).Contains(MacrosDeCadLink.LeerVigasDeAceroSap2000),
            string.Join(" · ", app.Botones.Select(b => b.Texto)));

        // Otra vez LEER con menos vigas: borra lo leído y los resultados.
        Modelo(Vigas.Take(2));
        r = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, vuelto, fv, copia, host, Hoja);
        Check("LEER otra vez borra lo leído antes y los resultados del cálculo (2 vigas, sin resumen, y sin nada de su Lb abajo de ellas)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor(Hoja, Fila0 + 2, 4)).Length == 0 && vuelto.Valor(Hoja, Fila0, ColRes) is null && vuelto.Valor(Hoja, Fila0 + 2, ColRes) is null
            && T(vuelto.Valor(Hoja, 9, ColRes)) == "Resultado" && vuelto.Valor(Hoja, Fila0 + 2, ColNotaLb) is null && vuelto.Valor(Hoja, Fila0 + 2, ColLbLeida) is null
            && vuelto.Valor(Hoja, Fila0 + 2, ColTextoLb) is null && T(vuelto.Valor(Hoja, Fila0 + 1, ColNotaLb)) == SinSecundarias,
            r.Estado + " " + T(vuelto.Valor(Hoja, Fila0 + 2, 4)) + " " + T(vuelto.Valor(Hoja, Fila0, ColRes)));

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
    /// renglón que lo nombra en la columna B (Identificación, Mu, Vu, L, el perfil, Lb y, si la viga tiene deflexión del
    /// modelo, el origen ETABS y la deflexión), como se llena en Excel. «obsLb»: lo que dice CALCULAR de su Lb, si algo.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] fila, double lb, string programa = "ETABS", string? obsLb = null)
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

        Poner("Identificación", $"{T(fila[0])} / {T(fila[1])} ({programa} {T(fila[2])})");
        Poner("Momento último de diseño", fila[10]);
        Poner("Cortante último de diseño", fila[7]);
        Poner("Longitud de la viga", fila[5]);
        Poner("Perfil (hoja IMCA5)", fila[4]);

        if (fila[13] is double)
        {
            Poner("Origen de la deflexión total", "ETABS");
            Poner("Deflexión total de ETABS", fila[13]);
        }

        // Lb es la del renglón.
        Poner("Longitud sin soporte lateral", lb);
        return Resumen(c, fila, programa, obsLb);
    }

    /// <summary>
    /// El resumen de lo que hay ahora en REVISION DE VIGAS (AD..AM), como lo pide la prueba: las revisiones de la columna D
    /// (las de deflexión, solo si la viga tiene deflexión del modelo), las D/C de la columna C de los renglones de flexión,
    /// cortante y deflexión, la mayor, el tipo de sección, el comportamiento, Lb y las observaciones.
    /// </summary>
    private static object?[] Resumen(LibroCalculo c, object?[] fila, string programa = "ETABS", string? obsLb = null)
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
        var obs = obsLb;

        // Con carga axial mayor que 0.1·A·Fy (16.1.2.1), con el área y el Fy de la hoja.
        var py10 = 0.1 * (double)c.Valor(Revision, Renglon("Área, A"), 3)! * (double)c.Valor(Revision, Renglon("Esfuerzo de fluencia, Fy"), 3)!;

        if (fila[6] is double pu && Math.Abs(pu) > py10)
        {
            var axial = $"Pu = {Math.Abs(pu) / 1000:0.0} t > 0.1·A·Fy = {py10 / 1000:0.0} t: revísela en {(pu < 0 ? "flexocompresión (9.1)" : "flexotensión (9.2)")}";
            obs = obs is null ? axial : obs + " · " + axial;
        }

        if (!conDelta)
        {
            var sin = $"Sin deflexión de {programa}: no se revisó la deflexión";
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

        // La plantilla trae 65 vigas de un modelo de verdad (leídas con el botón 1, sin Lb en su renglón): CALCULAR las revisa sin
        // leer nada de ETABS, con Lb = L, su claro (no se sabe si el modelo las partía en tramos).
        var tal = Path.Combine(salida, "acero-plantilla.xlsm");
        File.Copy(plantilla, tal, overwrite: true);
        var ct = LibroCalculo.Abrir(tal);
        var ht = new Anfitrion();
        var rt = MacrosDelLibro.Leer(tal).Correr(MacrosDeCadLink.CalcularVigasDeAcero, ct, LibroConFormato.Abrir(tal), tal, ht, Hoja);
        var cuadro = ht.Mensajes.LastOrDefault() ?? string.Empty;
        var lbsL = Enumerable.Range(0, 65).All(i => Igual(ct.Valor(Hoja, Fila0 + i, ColRes + 8), ct.Valor(Hoja, Fila0 + i, 7))
                                                    && T(ct.Valor(Hoja, Fila0 + i, ColRes + 9)).StartsWith("Lb = L (sin Lb en el renglón)", StringComparison.Ordinal));
        var dcs = Enumerable.Range(0, 65).Select(i => ct.Valor(Hoja, Fila0 + i, ColRes + 2) as double? ?? 0).ToList();
        Check($"las 65 vigas que trae la plantilla (de un modelo de verdad, W12X14 de 4.47 a 4.88 m) se calculan sin leer de ETABS con Lb = L, su claro " +
              $"({rt.Tiempo.TotalSeconds:0.0} s): {cuadro.Split('\n')[0].Trim()} D/C de flexión de {dcs.Min():0.00} a {dcs.Max():0.00}",
            rt.Estado == EstadoMacro.Terminada && cuadro.StartsWith("65 vigas calculadas", StringComparison.Ordinal) && cuadro.Contains(": 0 cumplen y 65 no.", StringComparison.Ordinal)
            && lbsL && cuadro.Contains("Sin Lb en su renglón (se revisaron con Lb = L, su longitud): B39 (Story5)", StringComparison.Ordinal)
            && T(ct.Valor(Revision, 12, 3)) == "445" && T(ct.Valor(Hoja, 9, ColLb)) == "Lb (cm)" && ct.EsFormula(Hoja, Fila0, ColLbL), cuadro);

        // Con la Lb escrita en cada renglón (columna Z): con 50 cm (el patín con soporte lateral continuo de la losa) cumplen las 65;
        // con 240 cm, también (la más cargada, Mu = 5.85 t·m y L = 4.88 m, llega a D/C 0.98); con 250 cm ya no todas.
        var resultados = new List<string>();

        foreach (var lb in new[] { 50, 240, 250, 300 })
        {
            var t2 = Path.Combine(salida, "acero-plantilla-lb.xlsm");
            File.Copy(plantilla, t2, overwrite: true);
            var ct2 = LibroCalculo.Abrir(t2);

            for (var i = 0; i < 65; i++)
            {
                ct2.Escribir(Hoja, Fila0 + i, ColLb, lb.ToString(Inv), out _);
            }

            var ht2 = new Anfitrion();
            MacrosDelLibro.Leer(t2).Correr(MacrosDeCadLink.CalcularVigasDeAcero, ct2, LibroConFormato.Abrir(t2), t2, ht2, Hoja);
            var lbs = Enumerable.Range(0, 65).All(i => Igual(ct2.Valor(Hoja, Fila0 + i, ColRes + 8), (double)lb) && T(ct2.Valor(Hoja, Fila0 + i, ColRes + 9)).Length == 0);
            resultados.Add($"{lb}: {(ht2.Mensajes.LastOrDefault() ?? string.Empty).Split('\n')[0].Split(": ").Last().Trim()} (Lb de cada viga {(lbs ? "bien" : "mal")}, " +
                           $"REVISION DE VIGAS {(T(ct2.Valor(Revision, 12, 3)) == "445" ? "como estaba" : "cambió")})");
        }

        Check($"con su Lb escrita en el renglón cumplen las 65 con Lb = 50 cm y con 240 cm, y ya no todas con 250 cm ({string.Join(" · ", resultados)})",
            resultados.Count == 4 && resultados[0] == "50: 65 cumplen y 0 no. (Lb de cada viga bien, REVISION DE VIGAS como estaba)"
            && resultados[1] == "240: 65 cumplen y 0 no. (Lb de cada viga bien, REVISION DE VIGAS como estaba)"
            && !resultados[2].StartsWith("250: 65 cumplen", StringComparison.Ordinal) && resultados[2].EndsWith("(Lb de cada viga bien, REVISION DE VIGAS como estaba)", StringComparison.Ordinal),
            string.Join(" · ", resultados));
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
        Check($"en la copia con otro nombre también, en la hoja ETABS a la derecha de los del libro y a su altura: leer de ETABS, leer de SAP2000 y calcular ({textos})",
            etabs.Count == 5 && etabs[2].Texto == "LEER DE ETABS TODAS LAS VIGAS DE ACERO" && etabs[3].Texto == "LEER DE SAP2000 TODAS LAS VIGAS DE ACERO"
            && etabs[4].Texto == "CALCULAR TODAS LAS VIGAS" && etabs[3].Nombre == MacrosDeCadLink.LeerVigasDeAceroSap2000
            && etabs[2].Fila1 == etabs[1].Fila1 && etabs[3].Fila1 == etabs[1].Fila1 && etabs[2].Columna1 > etabs[1].Columna2
            && etabs[3].Columna1 == etabs[2].Columna2 && etabs[4].Columna1 == etabs[3].Columna2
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

        // Tres pisos con trabes de una pieza (seis por piso, de 30 m, con columnas en sus extremos) y secundarias en línea a través
        // de ellas (nueve ejes, cinco crujías de 8 m): en cada trabe interior se unen dos secundarias en línea, y la trabe pasa por
        // ahí sin partirse. Es lo que más busca el claro. Ninguna se junta: las secundarias, 800; las trabes, 3000.
        var piso = new List<Barra>();
        string Nd(int p, double x, double y) => string.Create(Inv, $"p{p}_{x:0}_{y:0}");

        for (var p = 0; p < 3; p++)
        {
            var z = 350.0 * (p + 1);

            for (var g = 0; g <= 5; g++)
            {
                var y = 800.0 * g;
                piso.Add(new Barra($"T{p}{g}", $"T{g + 1}", pisos[p].Item1, "W16X31", 0, y, z, 3000, y, z, Wd: 3, Wl: 1, Wmax: 2, S: 200_000, I: Nd(p, 0, y), J: Nd(p, 3000, y)));

                foreach (var x in new[] { 0.0, 3000 })
                {
                    piso.Add(new Barra($"C{p}{g}{x:0}", $"C{g}", pisos[p].Item1, "W14X90", x, y, z - 350, x, y, z, Wd: 1, Wl: 1, Wmax: 1, I: Nd(p - 1, x, y), J: Nd(p, x, y)));
                }
            }

            for (var e = 1; e <= 9; e++)
            {
                for (var g = 0; g < 5; g++)
                {
                    var (x, y1, y2) = (300.0 * e, 800.0 * g, 800.0 * (g + 1));
                    piso.Add(new Barra($"S{p}{e}{g}", $"S{e}{g}", pisos[p].Item1, "W12X26", x, y1, z, x, y2, z, Wd: 1.5, Wl: 0.8, Wmax: 1.2, S: 60_000, I: Nd(p, x, y1), J: Nd(p, x, y2)));
                }
            }
        }

        var vigasDelPiso = piso.Where(b => !b.Nombre.StartsWith('C')).ToList();
        Modelo(vigasDelPiso, piso.Where(b => b.Nombre.StartsWith('C')));
        var copia2 = Path.Combine(salida, "acero-secundarias.xlsm");
        File.Copy(plantilla, copia2, overwrite: true);
        var c2 = LibroCalculo.Abrir(copia2);
        var h2 = new Anfitrion();
        var r3 = MacrosDelLibro.Leer(copia2).Correr(MacrosDeCadLink.LeerVigasDeAcero, c2, LibroConFormato.Abrir(copia2), copia2, h2, Hoja);
        var filas = Renglones(c2);

        // Las secundarias (W12X26) se juntarían a través de la trabe si la trabe no las sostuviera: la trabe (W16X31) es más fuerte y pasa
        // por su nudo. Su Lb es su claro; la de las trabes, la separación entre secundarias (3 m).
        var malos = vigasDelPiso.Where(b => !filas.TryGetValue(b.Nombre, out var f) || !Igual(c2.Valor(Hoja, f, ColClaro), b.Nombre.StartsWith('T') ? 3000.0 : 800.0)
                                            || !Igual(c2.Valor(Hoja, f, ColLb), b.Nombre.StartsWith('T') ? 300.0 : 800.0)
                                            || T(c2.Valor(Hoja, f, ColNotaLb)) != (b.Nombre.StartsWith('T') ? "separación entre secundarias: 10 tramos, el mayor de 3.00 m" : SinSecundarias))
            .Select(b => $"{b.Nombre} (claro {T(c2.Valor(Hoja, filas.GetValueOrDefault(b.Nombre, 9), ColClaro))}, Lb {T(c2.Valor(Hoja, filas.GetValueOrDefault(b.Nombre, 9), ColLb))})").ToList();
        Console.WriteLine($"        {vigasDelPiso.Count} vigas con secundarias en línea: LEER {r3.Tiempo.TotalSeconds:0.00} s ({r3.Pasos} instrucciones, {ModeloFalsoDeClaros.LlamadasDeGetRestraint} GetRestraint)");
        Check($"{vigasDelPiso.Count} vigas con secundarias en línea a través de las trabes: LEER en {r3.Tiempo.TotalSeconds:0.00} s; las secundarias no se juntan (la trabe, más fuerte, " +
              $"las sostiene: 800, y Lb 800) y las trabes llevan su claro (3000) y la Lb de la separación entre secundarias (300); los nudos se ven por su geometría " +
              $"({ModeloFalsoDeClaros.LlamadasDeGetRestraint} GetRestraint: ninguno, la trabe ya decide)",
            r3.Estado == EstadoMacro.Terminada && filas.Count == vigasDelPiso.Count && malos.Count == 0 && ModeloFalsoDeClaros.LlamadasDeGetRestraint == 0
            && r3.Tiempo.TotalSeconds < 60, string.Join(", ", malos.Take(8)) + " " + (h2.Mensajes.LastOrDefault() ?? string.Empty));
    }

    // ------------------------------------------------------------------ el claro de cada viga (su Lb al leer)

    /// <summary>
    /// Un piso con vigas W12X26 partidas en tramos de varias maneras, para el claro de cada una. Los nudos se llaman por su
    /// lugar («n450_600»), así dos barras que acaban en el mismo punto comparten el nudo. Sin S1, B1 y B2 quedan unidas por
    /// un nudo sin nada más (la prueba de la Lb que se queda al volver a leer).
    /// </summary>
    private static List<Barra> PisoConTramos(bool conS1 = true)
    {
        const double z = 350;
        static string N(double x, double y) => string.Create(Inv, $"n{x:0}_{y:0}");
        Barra V(string nombre, double xa, double ya, double xb, double yb, string seccion = "W12X26") =>
            new(nombre, nombre, "N1", seccion, xa, ya, z, xb, yb, z, Wd: 2.0, Wl: 1.0, Wmax: 1.5, S: 50_000, I: N(xa, ya), J: N(xb, yb));
        var b = new List<Barra>
        {
            V("A1", 0, 0, 450, 0), V("A2", 450, 0, 900, 0),                                            // partida en un nudo sin nada: 900
            V("B1", 0, 600, 450, 600), V("B2", 450, 600, 900, 600),                                    // partida donde le llega S1: 900, y Lb 450
            V("G1", 0, 1200, 900, 1200, "W16X31"),                                                     // la trabe, de una pieza y más fuerte: Lb 450
            V("S2", 450, 1200, 450, 1800),                                                             // S1 y S2 en línea; G1 pasa por su nudo
            V("E1", 0, 2400, 450, 2400), V("E2", 450, 2400, 900, 2400),                                // con un apoyo en medio: 450
            V("F1", 0, 3000, 450, 3000), V("F2", 450, 3000, 900, 3060),                                // con un quiebre de 7.6°: la suya
            V("H1", 0, 3600, 300, 3600), V("H2", 300, 3600, 600, 3600), V("H3", 600, 3600, 900, 3600), // tres tramos: 900
            V("K1", 0, 4200, 450, 4200), V("K2", 450, 4200, 900, 4200),                                // una columna de corrido pasa por su nudo
            V("M1", 0, 4800, 450, 4800), V("M2", 450, 4800, 900, 4800),                                // una trabe en diagonal (más fuerte) pasa por su nudo
            V("DG", 150, 4500, 750, 5100, "W16X31"),
        };

        if (conS1)
        {
            b.Add(V("S1", 450, 600, 450, 1200));
        }

        // Las columnas W14X90: una en cada extremo de A (dos barras en un nudo, pero no en línea) y una de corrido por K (de 0 a
        // 7 m, sin nudo en el piso).
        b.Add(new Barra("C1", "C1", "N1", "W14X90", 0, 0, 0, 0, 0, z, Wd: 1, Wl: 1, Wmax: 1, I: "c1b", J: N(0, 0)));
        b.Add(new Barra("C2", "C2", "N1", "W14X90", 900, 0, 0, 900, 0, z, Wd: 1, Wl: 1, Wmax: 1, I: "c2b", J: N(900, 0)));
        b.Add(new Barra("CK", "CK", "N1", "W14X90", 450, 4200, 0, 450, 4200, 700, Wd: 1, Wl: 1, Wmax: 1, I: "ckb", J: "ckt"));
        return b;
    }

    /// <summary>
    /// El claro que debe salir para cada viga de PisoConTramos, de cuántas barras es, su Lb y lo que dice «Lb: de dónde sale». B1 y B2:
    /// la secundaria S1 que les llega no corta su claro (S1 se apoya en ellas), y su Lb es la separación; G1: le llegan S1 y S2 a la
    /// mitad; DG: le llegan M1 y M2 a la mitad (DG, más fuerte, las sostiene).
    /// </summary>
    private static readonly Dictionary<string, (double Claro, int Tramos, double Lb, string Nota)> ClarosEsperados = new()
    {
        ["A1"] = (900, 2, 900, SinSecundarias), ["A2"] = (900, 2, 900, SinSecundarias),
        ["B1"] = (900, 2, 450, "separación entre secundarias: 2 tramos, el mayor de 4.50 m"), ["B2"] = (900, 2, 450, "separación entre secundarias: 2 tramos, el mayor de 4.50 m"),
        ["G1"] = (900, 1, 450, "separación entre secundarias: 2 tramos, el mayor de 4.50 m"),
        ["S1"] = (600, 1, 600, SinSecundarias), ["S2"] = (600, 1, 600, SinSecundarias),
        ["E1"] = (450, 1, 450, SinSecundarias), ["E2"] = (450, 1, 450, SinSecundarias), ["F1"] = (450, 1, 450, SinSecundarias),
        ["F2"] = (Math.Sqrt((450 * 450) + (60 * 60)), 1, Math.Sqrt((450 * 450) + (60 * 60)), SinSecundarias),
        ["H1"] = (900, 3, 900, SinSecundarias), ["H2"] = (900, 3, 900, SinSecundarias), ["H3"] = (900, 3, 900, SinSecundarias),
        ["K1"] = (450, 1, 450, SinSecundarias), ["K2"] = (450, 1, 450, SinSecundarias), ["M1"] = (450, 1, 450, SinSecundarias), ["M2"] = (450, 1, 450, SinSecundarias),
        ["DG"] = (Math.Sqrt(2 * 600 * 600), 1, Math.Sqrt(2 * 300 * 300), "separación entre secundarias: 2 tramos, el mayor de 4.24 m"),
    };

    /// <summary>El renglón de la hoja ETABS de cada viga, por su nombre (columna D).</summary>
    private static Dictionary<string, int> Renglones(LibroCalculo c) =>
        Enumerable.Range(Fila0, 400).Where(f => T(c.Valor(Hoja, f, 4)).Length > 0).ToDictionary(f => T(c.Valor(Hoja, f, 4)), f => f);

    private static void Claros(string plantilla, string salida)
    {
        Console.WriteLine("[acero] el claro de cada viga y su Lb: las partidas en tramos por un nudo que no las sostiene se juntan (también donde les llega una secundaria); por uno que las sostiene, no");
        Modelo(PisoConTramos());
        ModeloFalsoDeClaros.Apoyos["n450_2400"] = new[] { true, true, true, false, false, false };
        var copia = Path.Combine(salida, "acero-claros.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, host, Hoja);
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        var filas = Renglones(calc);
        var malos = new List<string>();

        foreach (var (nombre, (claro, _, lb, nota)) in ClarosEsperados)
        {
            if (!filas.TryGetValue(nombre, out var f))
            {
                malos.Add("falta " + nombre);
                continue;
            }

            var l = (double)calc.Valor(Hoja, f, 7)!;

            if (!Igual(calc.Valor(Hoja, f, ColClaro), claro) || !Igual(calc.Valor(Hoja, f, ColLb), lb) || !Igual(calc.Valor(Hoja, f, ColLbL), lb / l)
                || !Igual(calc.Valor(Hoja, f, ColLbLeida), lb) || T(calc.Valor(Hoja, f, ColNotaLb)) != nota || T(calc.Valor(Hoja, f, ColTextoLb)) != nota)
            {
                malos.Add($"{nombre}: L {T(l)}, claro {T(calc.Valor(Hoja, f, ColClaro))} (se esperaba {claro:0.##}), Lb {T(calc.Valor(Hoja, f, ColLb))} (se esperaba {lb:0.##}), " +
                          $"Lb/L {T(calc.Valor(Hoja, f, ColLbL))}, «{T(calc.Valor(Hoja, f, ColNotaLb))}»");
            }
        }

        Check($"LEER terminó con las {ClarosEsperados.Count} vigas del piso ({r.Estado}) y no lee las columnas", r.Estado == EstadoMacro.Terminada && filas.Count == ClarosEsperados.Count
            && aviso.StartsWith($"{ClarosEsperados.Count} vigas de acero leídas de ETABS", StringComparison.Ordinal) && aviso.Contains("No son vigas (no se leen): 3 columnas", StringComparison.Ordinal), aviso);
        Check("el claro de cada viga, su Lb, Lb/L y de dónde salió la Lb: A1 y A2, partidas por un nudo sin nada, 900 (Lb/L 2.00); H1, H2 y H3, tres tramos, 900 (3.00); " +
              "B1 y B2, partidas donde les llega la secundaria S1: su claro sigue (900) y su Lb es la separación (450); G1, la trabe de una pieza donde llegan S1 y S2: " +
              "900 y Lb 450; S1 y S2 (pasa la trabe G1, más fuerte), E1 y E2 (un apoyo), F1 y F2 (un quiebre), K1 y K2 (pasa una columna) y M1 y M2 (pasa la " +
              "trabe en diagonal DG, más fuerte) se quedan con lo suyo; DG, Lb 424 (le llegan M1 y M2 a la mitad)", malos.Count == 0, string.Join(" · ", malos));
        Check("el cuadro dice cuáles vigas están partidas en tramos, con su claro, y cuáles tienen secundarias, con su Lb",
            aviso.Contains("Vigas partidas en tramos en el modelo (su claro suma los tramos que siguen en línea recta por nudos que no la sostienen): " +
                           "A1 (N1): 2 tramos, 900 cm · A2 (N1): 2 tramos, 900 cm · B1 (N1): 2 tramos, 900 cm · B2 (N1): 2 tramos, 900 cm · " +
                           "H1 (N1): 3 tramos, 900 cm · H2 (N1): 3 tramos, 900 cm · H3 (N1): 3 tramos, 900 cm.", StringComparison.Ordinal)
            && aviso.Contains("Con secundarias (su Lb es menor que su claro): B1 (N1): 4.50 de 9.00 m · B2 (N1): 4.50 de 9.00 m · DG (N1): 4.24 de 8.49 m · " +
                              "G1 (N1): 4.50 de 9.00 m.", StringComparison.Ordinal), aviso);
        Check($"el apoyo se ve con PointObj.GetRestraint, una vez por nudo y solo donde la geometría no decide ({ModeloFalsoDeClaros.LlamadasDeGetRestraint} llamadas: " +
              "los nudos donde siguen dos tramos en línea sin una columna ni una trabe más fuerte)",
            ModeloFalsoDeClaros.LlamadasDeGetRestraint is > 0 and <= 9, ModeloFalsoDeClaros.LlamadasDeGetRestraint.ToString(Inv));

        // CALCULAR con esas Lb: el resumen de A1 es el de REVISION DE VIGAS con Lb = 900 escrita a mano; el de B1, con 450 (la separación).
        var r2 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, host, Hoja);
        var distintos = new List<string>();

        foreach (var nombre in new[] { "A1", "B1", "G1", "H2", "F2" })
        {
            var f = filas[nombre];
            var fila = Enumerable.Range(2, 23).Select(c => calc.Valor(Hoja, f, c)).ToArray();
            var esperado = AMano(plantilla, salida, fila, ClarosEsperados[nombre].Lb);

            for (var j = 0; j < 10; j++)
            {
                if (!Igual(calc.Valor(Hoja, f, ColRes + j), esperado[j]))
                {
                    distintos.Add($"{nombre} {LibroConFormato.NombreColumna(ColRes + j)}: «{T(calc.Valor(Hoja, f, ColRes + j))}» y a mano «{T(esperado[j])}»");
                }
            }
        }

        Check($"CALCULAR revisa cada viga con la Lb de su renglón: A1 con 900, B1 y G1 con 450 (la separación entre secundarias), H2 con 900 y F2 con la suya, como a mano ({r2.Estado})",
            r2.Estado == EstadoMacro.Terminada && distintos.Count == 0 && Igual(calc.Valor(Hoja, filas["A1"], ColRes + 8), 900.0) && Igual(calc.Valor(Hoja, filas["B1"], ColRes + 8), 450.0),
            string.Join(" · ", distintos.Take(4)));
        calc.Guardar(copia);
    }

    // ------------------------------------------------------------------ la Lb escrita a mano se queda al volver a leer

    private static void LbQueSeQueda(string plantilla, string salida)
    {
        Console.WriteLine("[acero] la Lb escrita a mano se queda al volver a leer; la leída se vuelve a medir; la de otra viga no se usa");
        Modelo(PisoConTramos());
        var copia = Path.Combine(salida, "acero-lb-escrita.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, host, Hoja);
        var filas = Renglones(calc);
        var antes = (B1: calc.Valor(Hoja, filas["B1"], ColLb) as double?, B2: calc.Valor(Hoja, filas["B2"], ColLb) as double?);
        calc.Escribir(Hoja, filas["A1"], ColLb, "120", out _);
        calc.Escribir(Hoja, filas["G1"], ColLb, "300", out _);
        var notaA1 = T(calc.Valor(Hoja, filas["A1"], ColNotaLb));

        // El modelo cambia: sin S1, a B1 y B2 ya no les llega una secundaria (su Lb pasa de 450 a 900, su claro sigue en 900).
        Modelo(PisoConTramos(conS1: false));
        var h2 = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, h2, Hoja);
        var aviso = h2.Mensajes.LastOrDefault() ?? string.Empty;
        filas = Renglones(calc);
        double? Z(string nombre) => calc.Valor(Hoja, filas[nombre], ColLb) as double?;
        double? Y(string nombre) => calc.Valor(Hoja, filas[nombre], ColClaro) as double?;
        string AO(string nombre) => T(calc.Valor(Hoja, filas[nombre], ColNotaLb));
        Check($"al volver a leer, la Lb escrita se queda (A1 {Z("A1")}, G1 {Z("G1")}) y la leída se vuelve a medir (B1 {antes.B1} → {Z("B1")} y B2 {antes.B2} → {Z("B2")}: " +
              $"sin S1 ya no les llega una secundaria; A2 {Z("A2")}), con el claro en Y; y el cuadro lo dice",
            r.Estado == EstadoMacro.Terminada && Z("A1") == 120 && Z("G1") == 300 && Y("A1") == 900 && Y("G1") == 900 && antes.B1 == 450 && antes.B2 == 450
            && Z("B1") == 900 && Z("B2") == 900 && Y("B1") == 900 && Z("A2") == 900 && Igual(calc.Valor(Hoja, filas["A1"], ColLbL), 120.0 / 450)
            && aviso.Contains("2 vigas se quedaron con la Lb que ya tenían escrita en la hoja (por su nombre).", StringComparison.Ordinal), aviso);
        Check($"«Lb: de dónde sale» dice que la escribió el usuario y cuál se había leído, en cuanto se escribe («{notaA1}») y después de volver a leer (A1 «{AO("A1")}», " +
              $"G1 «{AO("G1")}»: la trabe sigue con S2 a la mitad); la leída queda en AP",
            notaA1 == "escrita a mano (la leída: 900 cm)" && AO("A1") == "escrita a mano (la leída: 900 cm)" && AO("G1") == "escrita a mano (la leída: 450 cm)"
            && Igual(calc.Valor(Hoja, filas["G1"], ColLbLeida), 450.0) && AO("B1") == SinSecundarias
            && T(calc.Valor(Hoja, filas["G1"], ColTextoLb)) == "separación entre secundarias: 2 tramos, el mayor de 4.50 m");

        // Una hoja leída antes de que hubiera AP (la Lb leída) y AQ: su Lb leída era su claro (Y). G1, de 900, con su Lb = el claro, se vuelve a
        // medir (450, le llega S2); B2, con 300 escrita a mano, se queda.
        foreach (var c in new[] { ColNotaLb, ColLbLeida, ColTextoLb })
        {
            calc.Escribir(Hoja, filas["G1"], c, string.Empty, out _);
            calc.Escribir(Hoja, filas["B2"], c, string.Empty, out _);
        }

        calc.Escribir(Hoja, filas["G1"], ColLb, "900", out _);
        calc.Escribir(Hoja, filas["B2"], ColLb, "300", out _);
        var h7 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, h7, Hoja);
        filas = Renglones(calc);
        Check($"con una hoja leída antes de que hubiera la Lb leída (AP), la del claro se vuelve a medir (G1 {Z("G1")}) y la escrita a mano se queda (B2 {Z("B2")})",
            Z("G1") == 450 && Z("B2") == 300 && AO("G1") == "separación entre secundarias: 2 tramos, el mayor de 4.50 m" && AO("B2") == "escrita a mano (la leída: 900 cm)",
            h7.Mensajes.LastOrDefault() ?? string.Empty);
        calc.Escribir(Hoja, filas["B2"], ColLb, "900", out _);
        calc.Escribir(Hoja, filas["G1"], ColLb, "300", out _);

        var r2 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, h2, Hoja);
        var obsA1 = T(calc.Valor(Hoja, filas["A1"], ColRes + 9));
        Check($"CALCULAR usa la Lb escrita: A1 con 120 cm y G1 con 300 ({T(calc.Valor(Hoja, filas["A1"], ColRes + 8))} y {T(calc.Valor(Hoja, filas["G1"], ColRes + 8))})",
            r2.Estado == EstadoMacro.Terminada && Igual(calc.Valor(Hoja, filas["A1"], ColRes + 8), 120.0) && Igual(calc.Valor(Hoja, filas["G1"], ColRes + 8), 300.0)
            && !obsA1.Contains("Lb", StringComparison.Ordinal), obsA1);

        // El botón 1 del libro cambia las vigas de la hoja (borra B:X y escribe las seleccionadas) y no toca Y, Z ni AN: esa Lb
        // es de otras vigas. CALCULAR no la usa: la borra, revisa esas vigas con Lb = L y lo dice.
        ModeloFalsoDeFuerzas.Seleccion.AddRange(new[] { "H1", "K2" });
        var r3 = macros.Correr("LeerVigasSeleccionadasETABS", calc, fmt, copia, new Anfitrion(), Hoja);
        ModeloFalsoDeFuerzas.Seleccion.Clear();
        var ajenas = T(calc.Valor(Hoja, Fila0, 4)) == "H1" && T(calc.Valor(Hoja, Fila0 + 1, 4)) == "K2" && T(calc.Valor(Hoja, Fila0, ColLeida)).StartsWith("ETABS A1 | ", StringComparison.Ordinal)
                     && calc.Valor(Hoja, Fila0, ColLb) is double;
        var h3 = new Anfitrion();
        var r4 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, h3, Hoja);
        var cuadro = h3.Mensajes.LastOrDefault() ?? string.Empty;
        var limpias = Enumerable.Range(Fila0 + 2, 30).All(f => calc.Valor(Hoja, f, ColClaro) is null && calc.Valor(Hoja, f, ColLb) is null && calc.Valor(Hoja, f, ColLbL) is null
                                                             && calc.Valor(Hoja, f, ColLeida) is null && calc.Valor(Hoja, f, ColRes) is null
                                                             && calc.Valor(Hoja, f, ColNotaLb) is null && calc.Valor(Hoja, f, ColLbLeida) is null && calc.Valor(Hoja, f, ColTextoLb) is null);
        var sinLoDeOtra = Enumerable.Range(Fila0, 2).All(f => T(calc.Valor(Hoja, f, ColNotaLb)).Length == 0 && calc.EsFormula(Hoja, f, ColNotaLb)
                                                             && calc.Valor(Hoja, f, ColLbLeida) is null && calc.Valor(Hoja, f, ColTextoLb) is null);
        Check($"después del botón 1 ({r3.Estado}; los renglones 10 y 11 son H1 y K2 con la Lb de A1 y A2: {ajenas}), CALCULAR no usa esa Lb: la borra, revisa con Lb = L y lo dice; " +
              "lo de CadLink de los renglones que ya no tienen viga se borra",
            r3.Estado == EstadoMacro.Terminada && ajenas && r4.Estado == EstadoMacro.Terminada && cuadro.StartsWith("2 vigas calculadas", StringComparison.Ordinal)
            && Igual(calc.Valor(Hoja, Fila0, ColRes + 8), 300.0) && Igual(calc.Valor(Hoja, Fila0 + 1, ColRes + 8), 450.0)
            && T(calc.Valor(Hoja, Fila0, ColRes + 9)).StartsWith("Lb = L (su Lb era de otra viga)", StringComparison.Ordinal)
            && calc.Valor(Hoja, Fila0, ColLb) is null && calc.Valor(Hoja, Fila0, ColLeida) is null && limpias && sinLoDeOtra
            && cuadro.Contains("La Lb de estos renglones era de otras vigas («1. LEER VIGAS SELECCIONADAS EN ETABS» cambió las vigas de la hoja): se borró y se revisaron con Lb = L. " +
                               "Escriba su Lb o vuelva a leerlas con «LEER DE ETABS TODAS LAS VIGAS DE ACERO»: H1 (N1), K2 (N1).", StringComparison.Ordinal), cuadro);

        // La Lb escrita en un renglón del botón 1 se usa al calcular. Al volver a leer con CadLink no se toma: no se sabe de qué
        // modelo es ese renglón; el cuadro lo dice.
        calc.Escribir(Hoja, Fila0, ColLb, "200", out _);
        macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, new Anfitrion(), Hoja);
        var conLaSuya = Igual(calc.Valor(Hoja, Fila0, ColRes + 8), 200.0) && !T(calc.Valor(Hoja, Fila0, ColRes + 9)).Contains("Lb", StringComparison.Ordinal);
        var h5 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, h5, Hoja);
        filas = Renglones(calc);
        const string noSeTomo = "No se tomó la Lb escrita de un renglón que no es de una viga de este modelo (de otro archivo, del botón 1 del libro o de una barra que ya no está)";
        Check($"la Lb escrita en un renglón del botón 1 (H1, 200 cm) se usa al calcular ({conLaSuya}); al volver a leer con CadLink no se toma (Lb {Z("H1")}, el claro) y se dice",
            conLaSuya && Z("H1") == 900 && Y("H1") == 900 && (h5.Mensajes.LastOrDefault() ?? string.Empty).Contains(noSeTomo, StringComparison.Ordinal), h5.Mensajes.LastOrDefault() ?? string.Empty);

        // Un libro copiado de otra obra: las barras se llaman igual («A1») pero son de otro modelo. La Lb escrita no se toma.
        calc.Escribir(Hoja, filas["A1"], ColLb, "120", out _);
        Simulador.ModeloDeLaSesion = @"C:\Modelos\Otra obra.EDB";
        var h6 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerVigasDeAcero, calc, fmt, copia, h6, Hoja);
        filas = Renglones(calc);
        Check($"con el modelo de otro archivo (otra obra, con las mismas barras) la Lb escrita no se toma (A1: Lb {Z("A1")}, el claro) y se dice; AN dice el archivo nuevo",
            Z("A1") == 900 && (h6.Mensajes.LastOrDefault() ?? string.Empty).Contains(noSeTomo, StringComparison.Ordinal)
            && T(calc.Valor(Hoja, filas["A1"], ColLeida)) == "ETABS A1 | Otra obra.EDB", h6.Mensajes.LastOrDefault() ?? string.Empty);
    }

    // ------------------------------------------------------------------ la Lb: la separación entre secundarias

    /// <summary>El nudo de un punto, por su lugar: dos barras que acaban en el mismo punto lo comparten.</summary>
    private static string En(double x, double y, double z) => string.Create(Inv, $"p{x:0}_{y:0}_{z:0}");

    /// <summary>Una viga horizontal a 3.50 m, con cargas (para que tenga resultados), de un nudo a otro por su lugar.</summary>
    private static Barra Vh(string nombre, string seccion, double xa, double ya, double xb, double yb) =>
        new(nombre, nombre, "N1", seccion, xa, ya, 350, xb, yb, 350, Wd: 2.0, Wl: 1.0, Wmax: 1.5, S: 50_000, I: En(xa, ya, 350), J: En(xb, yb, 350));

    /// <summary>Una barra cualquiera (una columna, un contraviento) de un punto a otro.</summary>
    private static Barra Bx(string nombre, string seccion, double xa, double ya, double za, double xb, double yb, double zb) =>
        new(nombre, nombre, "N1", seccion, xa, ya, za, xb, yb, zb, Wd: 1, Wl: 1, Wmax: 1, I: En(xa, ya, za), J: En(xb, yb, zb));

    /// <summary>Una viga horizontal con una columna W14X90 abajo de cada extremo.</summary>
    private static IEnumerable<Barra> ConColumnas(Barra v) => new[]
    {
        v, Bx(v.Nombre + "-c1", "W14X90", v.X1, v.Y1, 0, v.X1, v.Y1, 350), Bx(v.Nombre + "-c2", "W14X90", v.X2, v.Y2, 0, v.X2, v.Y2, 350),
    };

    /// <summary>
    /// Una trabe de 9 m (W16X31) del eje y = «y» con sus columnas, partida en los puntos «cortes» (o de una pieza), y la trabe de enfrente
    /// (y + 600, de una pieza) con sus columnas; entre las dos, secundarias W12X26 en las x de «secundarias», que acaban en las dos.
    /// </summary>
    private static List<Barra> TrabeConSecundarias(string nombre, double y, double[] secundarias, bool partida)
    {
        var b = new List<Barra>();
        var cortes = partida ? secundarias : Array.Empty<double>();
        var xs = new[] { 0.0 }.Concat(cortes).Append(900).ToList();

        for (var k = 0; k + 1 < xs.Count; k++)
        {
            b.Add(Vh(xs.Count > 2 ? $"{nombre}-{k + 1}" : nombre, "W16X31", xs[k], y, xs[k + 1], y));
        }

        b.Add(Bx(nombre + "-c1", "W14X90", 0, y, 0, 0, y, 350));
        b.Add(Bx(nombre + "-c2", "W14X90", 900, y, 0, 900, y, 350));
        b.AddRange(ConColumnas(Vh(nombre + "E", "W16X31", 0, y + 600, 900, y + 600)));
        b.AddRange(secundarias.Select((x, k) => Vh($"{nombre}S{k + 1}", "W12X26", x, y, x, y + 600)));
        return b;
    }

    /// <summary>Una lectura de la hoja ETABS de una copia del libro: el libro, sus macros, el cuadro y el renglón de cada viga.</summary>
    private sealed record Lectura(LibroCalculo Calc, LibroConFormato Fmt, MacrosDelLibro Macros, string Ruta)
    {
        public string Aviso { get; set; } = string.Empty;

        public ResultadoMacro? Resultado { get; set; }

        public Dictionary<string, int> Filas { get; set; } = new();
    }

    private static Lectura Copia(string plantilla, string salida, string archivo)
    {
        var copia = Path.Combine(salida, archivo);
        File.Copy(plantilla, copia, overwrite: true);
        return new Lectura(LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), MacrosDelLibro.Leer(copia), copia);
    }

    /// <summary>Corre «LEER DE ETABS (o DE SAP2000) TODAS LAS VIGAS DE ACERO» con el modelo que ya está puesto.</summary>
    private static Lectura LeerVigas(Lectura l, bool sap = false)
    {
        var h = new Anfitrion();
        l.Resultado = l.Macros.Correr(sap ? MacrosDeCadLink.LeerVigasDeAceroSap2000 : MacrosDeCadLink.LeerVigasDeAcero, l.Calc, l.Fmt, l.Ruta, h, Hoja);
        l.Aviso = h.Mensajes.LastOrDefault() ?? string.Empty;
        l.Filas = Renglones(l.Calc);
        return l;
    }

    private static string Separacion(int tramos, double lb, string de = "secundarias") =>
        string.Create(Inv, $"separación entre {de}: {tramos} tramos, el mayor de {lb / 100:0.00} m");

    /// <summary>
    /// Lo que no salió como se esperaba: de cada viga, su claro, su Lb (la de Z y la leída de AP) y lo que dice «Lb: de dónde sale» (AO, la
    /// fórmula, y AQ, la nota que muestra).
    /// </summary>
    private static List<string> Distintas(Lectura l, IEnumerable<(string Nombre, double Claro, double Lb, string Nota)> esperadas)
    {
        var malos = new List<string>();

        foreach (var (n, claro, lb, nota) in esperadas)
        {
            if (!l.Filas.TryGetValue(n, out var f))
            {
                malos.Add("falta " + n);
                continue;
            }

            var (c, z, ao, ap, aq) = (l.Calc.Valor(Hoja, f, ColClaro), l.Calc.Valor(Hoja, f, ColLb), T(l.Calc.Valor(Hoja, f, ColNotaLb)), l.Calc.Valor(Hoja, f, ColLbLeida),
                T(l.Calc.Valor(Hoja, f, ColTextoLb)));

            if (!Igual(c, claro) || !Igual(z, lb) || !Igual(ap, lb) || ao != nota || aq != nota || !l.Calc.EsFormula(Hoja, f, ColNotaLb))
            {
                malos.Add($"{n}: claro {T(c)} (se esperaba {claro:0.##}), Lb {T(z)} (se esperaba {lb:0.##}), «{ao}»" + (ao == nota ? string.Empty : $" (se esperaba «{nota}»)"));
            }
        }

        return malos;
    }

    private static void Secundarias(string plantilla, string salida)
    {
        Console.WriteLine("[acero] la Lb de cada viga: la mayor separación entre las secundarias que le llegan (una trabe de una pieza o partida, secundarias continuas, vigas que se cruzan, contravientos)");
        var en2 = new[] { 200.0, 500 };
        var en3 = new[] { 100.0, 350, 700 };

        // Dos trabes de una pieza: a la de y = 0 le llegan dos secundarias (en x = 200 y 500: tramos de 2, 3 y 4 m) y a la de y = 1500, tres (en
        // x = 100, 350 y 700: tramos de 1, 2.5, 3.5 y 2 m). Y una sin secundarias.
        var unaPieza = TrabeConSecundarias("G", 0, en2, partida: false).Concat(TrabeConSecundarias("H", 1500, en3, partida: false))
            .Concat(ConColumnas(Vh("SOLA", "W16X31", 0, 3000, 900, 3000))).ToList();
        Modelo(unaPieza);
        var a = LeerVigas(Copia(plantilla, salida, "acero-secundarias-1.xlsm"));
        var esperadasA = new List<(string, double, double, string)>
        {
            ("G", 900, 400, Separacion(3, 400)), ("GE", 900, 400, Separacion(3, 400)), ("GS1", 600, 600, SinSecundarias), ("GS2", 600, 600, SinSecundarias),
            ("H", 900, 350, Separacion(4, 350)), ("HE", 900, 350, Separacion(4, 350)), ("HS1", 600, 600, SinSecundarias), ("HS2", 600, 600, SinSecundarias),
            ("HS3", 600, 600, SinSecundarias), ("SOLA", 900, 900, SinSecundarias),
        };
        var malos = Distintas(a, esperadasA);
        Check($"una trabe de una pieza con 2 secundarias a 2, 3 y 4 m: Lb = 400, la mayor separación; con 3 (1, 2.5, 3.5 y 2 m): Lb = 350; las secundarias, con su claro " +
              $"(600); una trabe sin secundarias, con su claro (900); «Lb: de dónde sale» lo dice ({a.Resultado?.Estado})",
            a.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0 && a.Filas.Count == esperadasA.Count, string.Join(" · ", malos) + " " + a.Aviso);
        Check("el cuadro de LEER nombra las vigas con secundarias, con su Lb y su claro, y no dice que estén partidas",
            a.Aviso.Contains("Con secundarias (su Lb es menor que su claro): GE (N1): 4.00 de 9.00 m · G (N1): 4.00 de 9.00 m · HE (N1): 3.50 de 9.00 m · " +
                             "H (N1): 3.50 de 9.00 m.", StringComparison.Ordinal)
            && !a.Aviso.Contains("Vigas partidas en tramos", StringComparison.Ordinal), a.Aviso);

        // Las mismas trabes partidas en los nudos de sus secundarias: el mismo claro y la misma Lb en cada tramo.
        Modelo(TrabeConSecundarias("G", 0, en2, partida: true).Concat(TrabeConSecundarias("H", 1500, en3, partida: true))
            .Concat(ConColumnas(Vh("SOLA", "W16X31", 0, 3000, 900, 3000))));
        var b = LeerVigas(Copia(plantilla, salida, "acero-secundarias-2.xlsm"));
        var esperadasB = esperadasA.Where(e => e.Item1 is not ("G" or "H"))
            .Concat(Enumerable.Range(1, 3).Select(k => ($"G-{k}", 900.0, 400.0, Separacion(3, 400))))
            .Concat(Enumerable.Range(1, 4).Select(k => ($"H-{k}", 900.0, 350.0, Separacion(4, 350)))).ToList();
        malos = Distintas(b, esperadasB);
        Check("las mismas trabes partidas en los nudos de sus secundarias (3 y 4 tramos): la secundaria que llega no corta el claro (se apoya en la trabe): cada tramo con " +
              "el claro de la trabe (900) y la misma Lb (400 y 350)",
            b.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0 && b.Filas.Count == esperadasB.Count
            && b.Aviso.Contains("G-1 (N1): 3 tramos, 900 cm · G-2 (N1): 3 tramos, 900 cm · G-3 (N1): 3 tramos, 900 cm · H-1 (N1): 4 tramos, 900 cm", StringComparison.Ordinal),
            string.Join(" · ", malos) + " " + b.Aviso);

        // CALCULAR con la Lb de la separación, como a mano; y la Lb escrita a mano se queda al volver a leer.
        var hc = new Anfitrion();
        var rc = a.Macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, a.Calc, a.Fmt, a.Ruta, hc, Hoja);
        var distintos = new List<string>();

        foreach (var (n, lb) in new[] { ("G", 400.0), ("H", 350.0), ("GS1", 600.0) })
        {
            var f = a.Filas[n];
            var fila = Enumerable.Range(2, 23).Select(c => a.Calc.Valor(Hoja, f, c)).ToArray();
            var esperado = AMano(plantilla, salida, fila, lb);

            for (var j = 0; j < 10; j++)
            {
                if (!Igual(a.Calc.Valor(Hoja, f, ColRes + j), esperado[j]))
                {
                    distintos.Add($"{n} {LibroConFormato.NombreColumna(ColRes + j)}: «{T(a.Calc.Valor(Hoja, f, ColRes + j))}» y a mano «{T(esperado[j])}»");
                }
            }
        }

        Check($"CALCULAR revisa la trabe con la separación entre secundarias (G con 400, H con 350) y la secundaria con su claro, como a mano ({rc.Estado})",
            rc.Estado == EstadoMacro.Terminada && distintos.Count == 0 && Igual(a.Calc.Valor(Hoja, a.Filas["G"], ColRes + 8), 400.0), string.Join(" · ", distintos.Take(4)));
        a.Calc.Escribir(Hoja, a.Filas["G"], ColLb, "120", out _);
        Modelo(unaPieza);
        LeerVigas(a);
        Check($"la Lb escrita a mano se queda al volver a leer (G: {T(a.Calc.Valor(Hoja, a.Filas["G"], ColLb))}, «{T(a.Calc.Valor(Hoja, a.Filas["G"], ColNotaLb))}») y la leída se " +
              $"vuelve a medir (GE: {T(a.Calc.Valor(Hoja, a.Filas["GE"], ColLb))})",
            Igual(a.Calc.Valor(Hoja, a.Filas["G"], ColLb), 120.0) && T(a.Calc.Valor(Hoja, a.Filas["G"], ColNotaLb)) == "escrita a mano (la leída: 400 cm)"
            && Igual(a.Calc.Valor(Hoja, a.Filas["G"], ColLbLeida), 400.0) && Igual(a.Calc.Valor(Hoja, a.Filas["GE"], ColLb), 400.0)
            && a.Aviso.Contains("Una viga se quedó con la Lb que ya tenía escrita en la hoja (por su nombre).", StringComparison.Ordinal), a.Aviso);

        // En la app de la hoja, «Lb: de dónde sale» es una columna más de la tabla de vigas.
        a.Calc.Guardar(a.Ruta);
        var vuelto = LibroCalculo.Abrir(a.Ruta);
        var app = AppDeHoja.Armar(vuelto, LibroConFormato.Abrir(a.Ruta), Hoja, "acero-secundarias-1.xlsm", BotonesMacro.Leer(a.Ruta).GetValueOrDefault(Hoja));
        var tabla = app.Bloques.SelectMany(x => x.Partes).OfType<TablaApp>().FirstOrDefault(t => t.Columnas.Contains(ColNotaLb) && t.Columnas.Contains(4));
        var notas = tabla is null ? new List<string>() : tabla.Filas.Select(f => f[tabla.Columnas.ToList().IndexOf(ColNotaLb)]).Select(x => x is CampoApp c ? c.Texto : T(x)).ToList();
        Check($"en la app de la hoja, «Lb: de dónde sale» sale en la tabla de las vigas, un renglón por viga ({notas.Count} de {esperadasA.Count}: «{string.Join("» · «", notas.Take(3))}»…)",
            tabla is not null && notas.Count == esperadasA.Count && notas.Contains(Separacion(3, 400)) && notas.Contains("escrita a mano (la leída: 400 cm)")
            && tabla.Columnas.Contains(ColLb) && !tabla.Columnas.Contains(ColLbLeida) && !tabla.Columnas.Contains(ColTextoLb),
            tabla is null ? "sin tabla" : string.Join(" | ", tabla.Encabezados));

        // El libro se queda calculado (para verlo como app: acero-secundarias-1.xlsm en la carpeta de la prueba).
        a.Macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, a.Calc, a.Fmt, a.Ruta, new Anfitrion(), Hoja);
        a.Calc.Guardar(a.Ruta);

        // Secundarias continuas sobre varias trabes. Cuatro trabes (W16X31, de 9 m, en y = 0, 8, 16 y 24 m) y una secundaria W12X26 en x = 4.5 m:
        //  - de una pieza que cruza las trabes de una pieza, sin nudo en el cruce: ETABS las une ahí al analizar;
        //  - partida en las trabes (tres barras en línea): la trabe, más fuerte, la sostiene;
        //  - de una pieza, con las trabes partidas donde las cruza: la secundaria pasa sin partirse por su nudo.
        List<Barra> Continua(int como)
        {
            var b2 = new List<Barra>();

            foreach (var (n, yy) in new[] { ("TA", 0.0), ("TB", 800.0), ("TC", 1600.0), ("TD", 2400.0) })
            {
                if (como == 3 && n is "TB" or "TC")
                {
                    b2.AddRange(new[] { Vh(n + "1", "W16X31", 0, yy, 450, yy), Vh(n + "2", "W16X31", 450, yy, 900, yy) });
                    b2.Add(Bx(n + "-c1", "W14X90", 0, yy, 0, 0, yy, 350));
                    b2.Add(Bx(n + "-c2", "W14X90", 900, yy, 0, 900, yy, 350));
                }
                else
                {
                    b2.AddRange(ConColumnas(Vh(n, "W16X31", 0, yy, 900, yy)));
                }
            }

            b2.AddRange(como == 2
                ? new[] { Vh("SC1", "W12X26", 450, 0, 450, 800), Vh("SC2", "W12X26", 450, 800, 450, 1600), Vh("SC3", "W12X26", 450, 1600, 450, 2400) }
                : new[] { Vh("SC", "W12X26", 450, 0, 450, 2400) });
            return b2;
        }

        Modelo(Continua(1));
        var c1 = LeerVigas(Copia(plantilla, salida, "acero-secundarias-3.xlsm"));
        var deTrabes = new[] { "TA", "TB", "TC", "TD" }.Select(n => (n, 900.0, 450.0, Separacion(2, 450))).ToList();
        malos = Distintas(c1, deTrabes.Append(("SC", 2400.0, 800.0, Separacion(3, 800, "trabes"))));
        Check("una secundaria continua de una pieza sobre cuatro trabes de una pieza (se cruzan sin nudo: ETABS las une al analizar): su Lb es la separación entre trabes " +
              "(800 de su largo de 2400) y la de cada trabe, la separación hasta la secundaria (450)", c1.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0,
            string.Join(" · ", malos) + " " + c1.Aviso);
        Modelo(Continua(2));
        var c2 = LeerVigas(Copia(plantilla, salida, "acero-secundarias-4.xlsm"));
        malos = Distintas(c2, deTrabes.Concat(new[] { "SC1", "SC2", "SC3" }.Select(n => (n, 800.0, 800.0, SinSecundarias))));
        Check("la misma secundaria partida en las trabes (tres barras en línea): no se junta a través de ellas (la trabe, más fuerte, la sostiene): claro y Lb de 800; " +
              "las trabes, 450", c2.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0, string.Join(" · ", malos) + " " + c2.Aviso);
        Modelo(Continua(3));
        var c3 = LeerVigas(Copia(plantilla, salida, "acero-secundarias-5.xlsm"));
        malos = Distintas(c3, new[] { ("TA", 900.0, 450.0, Separacion(2, 450)), ("TD", 900.0, 450.0, Separacion(2, 450)) }
            .Concat(new[] { "TB1", "TB2", "TC1", "TC2" }.Select(n => (n, 900.0, 450.0, Separacion(2, 450))))
            .Append(("SC", 2400.0, 800.0, Separacion(3, 800, "trabes"))));
        Check("la secundaria de una pieza con las trabes partidas donde las cruza: la secundaria, más débil, pasa por su nudo sin sostenerlas (claro 900 y Lb 450) y " +
              "las trabes la arriostran (Lb 800)", c3.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0, string.Join(" · ", malos) + " " + c3.Aviso);

        // Dos vigas que se cruzan y siguen las dos, partidas en el cruce: X (W16X31) de x = 0 a 9 m en y = 450 y Y de y = 0 a 9 m en x = 450, que
        // acaba en dos trabes. Sostiene la de mayor I33: con Y W12X26, X; con Y W16X31 (igual), ninguna (las dos siguen); con Y W18X50, Y.
        List<Barra> Cruce(string seccionY) =>
            ConColumnas(Vh("X1", "W16X31", 0, 450, 450, 450)).Take(2).Concat(ConColumnas(Vh("X2", "W16X31", 450, 450, 900, 450)).Where(x => x.Nombre != "X2-c1"))
                .Concat(new[] { Vh("Y1", seccionY, 450, 0, 450, 450), Vh("Y2", seccionY, 450, 450, 450, 900) })
                .Concat(ConColumnas(Vh("YA", "W18X50", 0, 0, 900, 0))).Concat(ConColumnas(Vh("YB", "W18X50", 0, 900, 900, 900))).ToList();
        var cruces = new List<string>();

        foreach (var (seccion, x, y) in new[]
                 {
                     ("W12X26", (900.0, 450.0, Separacion(2, 450)), (450.0, 450.0, SinSecundarias)),
                     ("W16X31", (900.0, 450.0, Separacion(2, 450)), (900.0, 450.0, Separacion(2, 450))),
                     ("W18X50", (450.0, 450.0, SinSecundarias), (900.0, 450.0, Separacion(2, 450))),
                 })
        {
            Modelo(Cruce(seccion));
            var l = LeerVigas(Copia(plantilla, salida, "acero-cruce.xlsm"));
            cruces.AddRange(Distintas(l, new[] { ("X1", x.Item1, x.Item2, x.Item3), ("X2", x.Item1, x.Item2, x.Item3), ("Y1", y.Item1, y.Item2, y.Item3), ("Y2", y.Item1, y.Item2, y.Item3) })
                .Select(m => $"Y {seccion}: {m}"));
        }

        Check("dos vigas que se cruzan y siguen las dos: sostiene la de mayor I33 (la otra acaba ahí su claro, y las dos se arriostran en el cruce); si son iguales, " +
              "ninguna: las dos siguen (claro 900 y Lb 450)", cruces.Count == 0, string.Join(" · ", cruces));

        // Lo que arriostra y lo que no, a la mitad de una trabe de una pieza: un contraviento que llega fuera de su plano, sí; uno en su plano (un
        // marco en V invertida), no; una columna que llega abajo o que pasa de corrido, no. Y uno en su plano que llega donde la trabe está
        // partida la sostiene (corta su claro, como antes).
        Modelo(ConColumnas(Vh("CF", "W16X31", 0, 0, 900, 0)).Append(Bx("CF-d", "HSS6X6X3/8", 450, -400, 0, 450, 0, 350))
            .Concat(ConColumnas(Vh("CP", "W16X31", 0, 1500, 900, 1500))).Append(Bx("CP-d", "HSS6X6X3/8", 0, 1500, 0, 450, 1500, 350))
            .Concat(ConColumnas(Vh("CL", "W16X31", 0, 3000, 900, 3000))).Append(Bx("CL-c", "W14X90", 450, 3000, 0, 450, 3000, 350))
            .Concat(ConColumnas(Vh("CC", "W16X31", 0, 4500, 900, 4500))).Append(Bx("CC-c", "W14X90", 450, 4500, 0, 450, 4500, 700))
            .Concat(new[] { Vh("CV1", "W16X31", 0, 6000, 450, 6000), Vh("CV2", "W16X31", 450, 6000, 900, 6000), Bx("CV-d", "HSS6X6X3/8", 0, 6000, 0, 450, 6000, 350) })
            .Append(Bx("CV-c1", "W14X90", 0, 6000, 0, 0, 6000, 350)).Append(Bx("CV-c2", "W14X90", 900, 6000, 0, 900, 6000, 350)));
        var d = LeerVigas(Copia(plantilla, salida, "acero-secundarias-6.xlsm"));
        malos = Distintas(d, new[]
        {
            ("CF", 900.0, 450.0, Separacion(2, 450, "contravientos")), ("CP", 900.0, 900.0, SinSecundarias), ("CL", 900.0, 900.0, SinSecundarias),
            ("CC", 900.0, 900.0, SinSecundarias), ("CV1", 450.0, 450.0, SinSecundarias), ("CV2", 450.0, 450.0, SinSecundarias),
        });
        Check("a la mitad de una trabe de una pieza, la arriostra un contraviento que llega fuera de su plano (Lb 450, «contravientos») y no uno en su plano, ni una columna " +
              "que llega abajo o pasa de corrido (Lb 900); uno en su plano que llega donde la trabe está partida la sostiene (450 y 450)",
            d.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0, string.Join(" · ", malos) + " " + d.Aviso);
    }

    /// <summary>
    /// Lo mismo con SAP2000: la trabe de una pieza con dos secundarias y partida en sus nudos, el cruce de dos vigas partidas, y la secundaria
    /// continua. Lo que cambia: dos barras que se cruzan sin un nudo en el cruce no están unidas en SAP2000 (si no se dividen), y no cuentan.
    /// </summary>
    private static void SecundariasEnSap2000(string plantilla, string salida)
    {
        Console.WriteLine("[acero] la Lb con SAP2000: la misma regla, con su geometría");
        Modelo(Array.Empty<Barra>());
        Simulador.Cerrado = true;
        var malos = new List<string>();
        var en2 = new[] { 200.0, 500 };

        foreach (var partida in new[] { false, true })
        {
            ModeloSap(TrabeConSecundarias("G", 0, en2, partida));
            var l = LeerVigas(Copia(plantilla, salida, "acero-secundarias-sap.xlsm"), sap: true);
            var trabe = partida ? new[] { "G-1", "G-2", "G-3" } : new[] { "G" };
            malos.AddRange(Distintas(l, trabe.Append("GE").Select(n => (n, 900.0, 400.0, Separacion(3, 400)))
                .Concat(new[] { ("GS1", 600.0, 600.0, SinSecundarias), ("GS2", 600.0, 600.0, SinSecundarias) })).Select(m => (partida ? "partida: " : "de una pieza: ") + m));

            if (l.Resultado?.Estado != EstadoMacro.Terminada)
            {
                malos.Add(l.Aviso);
            }
        }

        Check("con SAP2000, la trabe de una pieza con 2 secundarias y la misma partida en sus nudos: el mismo claro (900) y la misma Lb (400, la mayor separación)",
            malos.Count == 0, string.Join(" · ", malos));

        // La secundaria continua de una pieza sobre trabes de una pieza: en SAP2000 no están unidas donde se cruzan sin nudo; cuentan solo las
        // trabes donde acaba (TA y TD, sus nudos están sobre ellas).
        var cont = new List<Barra>();

        foreach (var (n, yy) in new[] { ("TA", 0.0), ("TB", 800.0), ("TC", 1600.0), ("TD", 2400.0) })
        {
            cont.AddRange(ConColumnas(Vh(n, "W16X31", 0, yy, 900, yy)));
        }

        cont.Add(Vh("SC", "W12X26", 450, 0, 450, 2400));
        ModeloSap(cont);
        var c = LeerVigas(Copia(plantilla, salida, "acero-secundarias-sap-2.xlsm"), sap: true);
        malos = Distintas(c, new[]
        {
            ("TA", 900.0, 450.0, Separacion(2, 450)), ("TB", 900.0, 900.0, SinSecundarias), ("TC", 900.0, 900.0, SinSecundarias), ("TD", 900.0, 450.0, Separacion(2, 450)),
            ("SC", 2400.0, 2400.0, SinSecundarias),
        });
        Check("con SAP2000, la secundaria de una pieza que cruza trabes de una pieza sin nudo en el cruce no las arriostra ni la arriostran (SAP2000 no las une): Lb = su " +
              "largo (2400) y 900 en las trabes que cruza; las trabes donde acaba, 450", c.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0,
            string.Join(" · ", malos) + " " + c.Aviso);

        // El cruce de dos vigas partidas en un nudo que comparten: la de mayor I33 sostiene a la otra, como con ETABS.
        ModeloSap(ConColumnas(Vh("X1", "W16X31", 0, 450, 450, 450)).Take(2).Concat(ConColumnas(Vh("X2", "W16X31", 450, 450, 900, 450)).Where(x => x.Nombre != "X2-c1"))
            .Concat(new[] { Vh("Y1", "W12X26", 450, 0, 450, 450), Vh("Y2", "W12X26", 450, 450, 450, 900) })
            .Concat(ConColumnas(Vh("YA", "W18X50", 0, 0, 900, 0))).Concat(ConColumnas(Vh("YB", "W18X50", 0, 900, 900, 900))));
        var cr = LeerVigas(Copia(plantilla, salida, "acero-secundarias-sap-3.xlsm"), sap: true);
        malos = Distintas(cr, new[]
        {
            ("X1", 900.0, 450.0, Separacion(2, 450)), ("X2", 900.0, 450.0, Separacion(2, 450)), ("Y1", 450.0, 450.0, SinSecundarias), ("Y2", 450.0, 450.0, SinSecundarias),
        });
        Check("con SAP2000, dos vigas que se cruzan en un nudo que comparten: la de mayor I33 (X) sigue con Lb 450 y sostiene a la otra (Y1 y Y2, 450)",
            cr.Resultado?.Estado == EstadoMacro.Terminada && malos.Count == 0, string.Join(" · ", malos) + " " + cr.Aviso);
        Simulador.Cerrado = false;
    }

    /// <summary>El archivo de una ruta de Windows («C:\Modelos\Edificio.EDB» → «Edificio.EDB»), como lo da GetModelFilename(False).</summary>
    private static string Archivo(string ruta) => ruta[(ruta.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];

    // ------------------------------------------------------------------ SAP2000

    private const string P1 = "Z = 3.50 m";
    private const string P2 = "Z = 7.00 m";
    private const string P3 = "Z = 7.00 a 8.00 m";

    /// <summary>
    /// Las vigas del modelo chico de SAP2000: en el renglón, la etiqueta es su nombre y el piso su elevación. 103 y 104 están
    /// partidas en un nudo sin nada (claro 800); 105 y 106, en un nudo con apoyo (cada una lo suyo; 106 sin resultados en la
    /// combinación de servicio); 109 es un larguero inclinado que se lee por la nota de su sección.
    /// </summary>
    private static readonly Barra[] VigasSap =
    {
        new("101", "101", P1, "W12X26", 0, 0, 350, 600, 0, 350, Wd: 2.0, Wl: 1.0, Wmax: 1.5, S: 150_000, P: -800, I: "s1", J: "s2"),
        new("102", "102", P1, "W16X31", 0, 600, 350, 800, 600, 350, Wd: 3.0, Wl: 1.2, Wmax: 2.0, S: 400_000, P: 1200, U3i: -0.06, U3j: -0.06, I: "s3", J: "s4"),
        new("103", "103", P1, "W10X12", 0, 1200, 350, 400, 1200, 350, Wd: 1.0, Wl: 0.5, Wmax: 0.8, S: 60_000, U3i: -0.05, U3j: -0.10, I: "s5", J: "s6"),
        new("104", "104", P1, "W10X12", 400, 1200, 350, 800, 1200, 350, Wd: 1.0, Wl: 0.5, Wmax: 0.8, S: 60_000, U3i: -0.10, U3j: -0.05, I: "s6", J: "s7"),
        new("105", "105", P1, "W10X12", 0, 1800, 350, 400, 1800, 350, Wd: 1.5, Wl: 0.6, Wmax: 1.0, S: 50_000, U3i: -0.05, U3j: 0, I: "s8", J: "s9"),
        new("106", "106", P1, "W10X12", 400, 1800, 350, 800, 1800, 350, Wd: 1.5, Wl: 0.6, Wmax: 1.0, S: 50_000, U3i: 0, U3j: -0.05, ConServicio: false, I: "s9", J: "s10"),
        new("108", "108", P2, "W18X50", 0, 0, 700, 900, 0, 700, Wd: 2.0, Wl: 0.5, Wmax: 1.0, S: 300_000, I: "s11", J: "s12"),
        new("109", "109", P3, "W12X26 LARGUERO", 0, 600, 700, 500, 600, 800, Wd: 0.8, Wl: 0.3, Wmax: 0.5, S: 20_000, I: "s13", J: "s14"),
    };

    /// <summary>Lo demás del modelo de SAP2000: un perfil que no está en IMCA5, una inclinada sin la nota, columnas, un contraviento y una trabe de concreto.</summary>
    private static readonly Barra[] OtrasSap =
    {
        new("107", "107", P1, "W14X176", 0, 2400, 350, 600, 2400, 350, Wd: 2, Wl: 1, Wmax: 1.5, I: "s15", J: "s16"),
        new("110", "110", P3, "W12X26", 0, 1200, 700, 500, 1200, 800, Wd: 0.8, Wl: 0.3, Wmax: 0.5, I: "s17", J: "s18"),
        new("201", "201", "", "W14X90", 0, 0, 0, 0, 0, 350, Wd: 1, Wl: 1, Wmax: 1, I: "s0a", J: "s1"),
        new("202", "202", "", "W14X90", 600, 0, 0, 600, 0, 350, Wd: 1, Wl: 1, Wmax: 1, I: "s0b", J: "s2"),
        new("301", "301", "", "HSS6X6X3/8", 0, 0, 0, 600, 0, 350, Wd: 0.1, I: "s0a", J: "s2"),
        new("401", "401", "", "T25X50", 0, 3000, 350, 600, 3000, 350, Wd: 5, Wl: 2, Wmax: 3, I: "s19", J: "s20"),
    };

    /// <summary>
    /// El modelo en el SAP2000 de prueba: los nudos en metros (como los guarda SimuladorSap), las barras con sus secciones, las
    /// secciones, los materiales, los mismos modificadores, casos y combinaciones que el de ETABS, y las fuerzas y desplazamientos
    /// de cada barra (las curvas de Curvas). SAP2000 abierto, analizado, en kip-in y con DEAD seleccionado para la salida.
    /// </summary>
    private static void ModeloSap(IEnumerable<Barra> barras, IEnumerable<(string Nombre, int Tipo, string Material, string Notas, double D, double B, double A, double I33)>? secciones = null)
    {
        Sap.SimuladorSap.Reiniciar();
        Sap.ModeloSapDeAcero.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.Bloqueado = true;
        Sap.SimuladorSap.Unidades = Sap.eUnits.kip_in_F;
        Sap.ModeloSapDeAcero.Seleccionados.Add(Muerta);

        var todas = (secciones ?? Secciones.Select(x => (x.Nombre, x.Tipo, x.Material, x.Notas, x.D, x.B, x.A, x.I33))).ToList();
        var conArea = todas.Where(x => x.A > 0).Select(x => x.Nombre).ToHashSet(StringComparer.Ordinal);
        OtrasSecciones.Clear();

        foreach (var s in todas)
        {
            Sap.ModeloSapDeAcero.Secciones.Add(new(s.Nombre, (Sap.eFramePropType)s.Tipo, s.Material, s.Notas, s.D, s.B, s.A, s.I33));

            if (Secciones.All(x => x.Nombre != s.Nombre))
            {
                OtrasSecciones[s.Nombre] = (s.A, s.I33);
            }
        }

        foreach (var (nombre, tipo, peso) in new[] { ("A992Fy50", Sap.eMatType.Steel, Gamma), ("A500GrB", Sap.eMatType.Steel, Gamma), ("A36", Sap.eMatType.Steel, Gamma), ("CONC250", Sap.eMatType.Concrete, 2.4e-3) })
        {
            Sap.ModeloSapDeAcero.Materiales.Add(new(nombre, tipo, tipo == Sap.eMatType.Concrete ? 221_359 : E, peso));
        }

        foreach (var (k, v) in ModificadoresDeBarras)
        {
            Sap.ModeloSapDeAcero.ModificadoresDeBarras[k] = v;
        }

        foreach (var (k, v) in ModificadoresDeSecciones)
        {
            Sap.ModeloSapDeAcero.ModificadoresDeSecciones[k] = v;
        }

        foreach (var (n, t) in new[] { ("MODAL", Sap.eLoadCaseType.Modal), (Muerta, Sap.eLoadCaseType.LinearStatic), (Viva, Sap.eLoadCaseType.LinearStatic), ("VIVAMAX", Sap.eLoadCaseType.LinearStatic) })
        {
            Sap.SimuladorSap.Casos.Add((n, t));
        }

        Sap.ModeloSapDeAcero.Combinaciones.AddRange(new[] { EnvX, EnvY, Grav, CargaMax, Servicio, Otra });

        void Nudo(string nombre, double x, double y, double z)
        {
            if (Sap.SimuladorSap.Nudos.All(n => n.Nombre != nombre))
            {
                Sap.SimuladorSap.Nudos.Add((nombre, x / 100, y / 100, z / 100));
            }
        }

        void Desplazar(string nudo, double u3)
        {
            if (Sap.ModeloSapDeAcero.Desplazamientos.All(d => d.Nudo != nudo))
            {
                Sap.ModeloSapDeAcero.Desplazamientos.Add(new(nudo, Servicio, u3));
            }
        }

        foreach (var b in barras)
        {
            Nudo(b.NudoI, b.X1, b.Y1, b.Z1);
            Nudo(b.NudoJ, b.X2, b.Y2, b.Z2);
            Sap.SimuladorSap.Barras.Add((b.Nombre, b.NudoI, b.NudoJ));
            Sap.ModeloSapDeAcero.SeccionDeBarra[b.Nombre] = (SeccionDeAnalisis(b), b.Seccion == "AUTOW" ? "AUTOW" : string.Empty);

            if (b.ConFuerzas && conArea.Contains(SeccionDeAnalisis(b)))
            {
                foreach (var (combo, paso, x, p, v2, m3) in Curvas(b))
                {
                    Sap.ModeloSapDeAcero.Fuerzas.Add(new(b.Nombre, x, combo, paso, p, v2, m3));
                }

                if (b.ConServicio)
                {
                    Desplazar(b.NudoI, b.U3i);
                    Desplazar(b.NudoJ, b.U3j);
                }
            }
        }
    }

    private static void Sap2000(string plantilla, string salida)
    {
        Console.WriteLine("[acero] LEER DE SAP2000 TODAS LAS VIGAS DE ACERO y CALCULAR TODAS LAS VIGAS, contra el SAP2000 de prueba");
        Modelo(Array.Empty<Barra>());
        Simulador.Cerrado = true;                  // ETABS cerrado: lo que se lee es de SAP2000
        ModeloSap(VigasSap.Concat(OtrasSap));
        Sap.ModeloSapDeAcero.Apoyos["s9"] = new[] { false, false, true, false, false, false };
        var copia = Path.Combine(salida, "acero-sap2000.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Check("MacrosDelLibro.Revisar: CadLink corre «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO» completo", macros.Revisar(MacrosDeCadLink.LeerVigasDeAceroSap2000) is null,
            macros.Revisar(MacrosDeCadLink.LeerVigasDeAceroSap2000) ?? string.Empty);

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerVigasDeAceroSap2000, calc, fmt, copia, host, Hoja);
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"LEER DE SAP2000 terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s), con un solo cuadro", r.Estado == EstadoMacro.Terminada && host.Mensajes.Count == 1,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" | ", host.Mensajes)} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var unidadesSap = string.Join(" ", Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Distinct());
        var salidaSap = string.Join(" · ", Sap.ModeloSapDeAcero.Seleccionados);
        Check("SAP2000 se quedó con sus unidades (kip-in), los resultados y las coordenadas se pidieron en kgf-cm, y su salida volvió a la de antes (DEAD)",
            Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Count > 0
            && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.All(u => u == Sap.eUnits.kgf_cm_C) && Sap.ModeloSapDeAcero.Seleccionados.SetEquals(new[] { Muerta }),
            $"{Sap.SimuladorSap.Unidades}; {unidadesSap}; {salidaSap}");
        Check("el cuadro dice cuántas vigas y de qué secciones, el perfil que no está en IMCA5, el larguero por su nota, y las columnas y los contravientos por su inclinación",
            aviso.StartsWith("8 vigas de acero leídas de SAP2000", StringComparison.Ordinal)
            && aviso.Contains("W10X12: 4 · W12X26: 1 · W12X26 LARGUERO: 1 · W16X31: 1 · W18X50: 1", StringComparison.Ordinal)
            && aviso.Contains("1 viga IR cuyo perfil no está en la hoja IMCA5 (W14X176: 1): revísela con su perfil escrito a mano en REVISION DE VIGAS.", StringComparison.Ordinal)
            && aviso.Contains("Inclinadas que se tratan como vigas por la nota «VIGA DE ACERO» de su sección: W12X26 LARGUERO: 1.", StringComparison.Ordinal)
            && aviso.Contains("No son vigas (no se leen): 2 columnas y 2 contravientos de acero, por su inclinación (SAP2000 no da la orientación de diseño).", StringComparison.Ordinal)
            && aviso.Contains("Vigas partidas en tramos en el modelo (su claro suma los tramos que siguen en línea recta por nudos que no la sostienen): " +
                              "103 (Z = 3.50 m): 2 tramos, 800 cm · 104 (Z = 3.50 m): 2 tramos, 800 cm.", StringComparison.Ordinal)
            && aviso.Contains("Sin deflexión de la combinación de servicio («sin resultado» en la columna O): 106 (Z = 3.50 m)", StringComparison.Ordinal)
            && !aviso.Contains("T25X50", StringComparison.Ordinal), aviso);

        // Los renglones: del más alto al más bajo (el larguero, el techo y el piso), y en cada uno por nombre; cada uno como sale de las
        // fuerzas, con la etiqueta = el nombre y el piso = la elevación.
        var orden = new[] { "109", "108", "101", "102", "103", "104", "105", "106" };
        var leidos = Enumerable.Range(0, 10).Select(i => T(calc.Valor(Hoja, Fila0 + i, 4))).ToList();
        Check($"el orden: el larguero (Z = 7.00 a 8.00 m), la del techo (Z = 7.00 m) y las del piso (Z = 3.50 m) por nombre ({string.Join(" ", leidos.Take(8))})",
            leidos.Take(8).SequenceEqual(orden) && leidos.Skip(8).All(x => x.Length == 0), string.Join(" ", leidos));
        var malos = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var e = Esperado(VigasSap.First(v => v.Nombre == orden[i]));

            for (var j = 0; j < 23; j++)
            {
                if (!Igual(calc.Valor(Hoja, Fila0 + i, 2 + j), e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{Fila0 + i}: {T(calc.Valor(Hoja, Fila0 + i, 2 + j))} (se esperaba {T(e[j])})");
                }
            }

            var claro = orden[i] is "103" or "104" ? 800 : VigasSap.First(v => v.Nombre == orden[i]).L;

            if (!Igual(calc.Valor(Hoja, Fila0 + i, ColClaro), claro) || !Igual(calc.Valor(Hoja, Fila0 + i, ColLb), claro)
                || T(calc.Valor(Hoja, Fila0 + i, ColLeida)) != $"SAP2000 {orden[i]} | {Archivo(Sap.SimuladorSap.ModeloDeLaSesion)}")
            {
                malos.Add($"{orden[i]}: claro {T(calc.Valor(Hoja, Fila0 + i, ColClaro))}, Lb {T(calc.Valor(Hoja, Fila0 + i, ColLb))}, «{T(calc.Valor(Hoja, Fila0 + i, ColLeida))}»");
            }
        }

        Check("cada renglón de SAP2000 es como el de ETABS (perfil de IMCA5, L, Pu, Vu, Mu+ y Mu− con sus combinaciones, la deflexión y las cargas equivalentes), con su claro " +
              "(103 y 104: 800), su Lb y «SAP2000», el nombre de la barra y el archivo", malos.Count == 0, string.Join(" · ", malos.Take(8)));

        // CALCULAR, igual que con los renglones de ETABS.
        var r2 = macros.Correr(MacrosDeCadLink.CalcularVigasDeAcero, calc, fmt, copia, host, Hoja);
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        var distintos = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            var fila = Enumerable.Range(2, 23).Select(c => calc.Valor(Hoja, Fila0 + i, c)).ToArray();
            var esperado = AMano(plantilla, salida, fila, (double)calc.Valor(Hoja, Fila0 + i, ColLb)!, "SAP2000");

            for (var j = 0; j < 10; j++)
            {
                if (!Igual(calc.Valor(Hoja, Fila0 + i, ColRes + j), esperado[j]))
                {
                    distintos.Add($"{orden[i]} {LibroConFormato.NombreColumna(ColRes + j)}: «{T(calc.Valor(Hoja, Fila0 + i, ColRes + j))}» y a mano «{T(esperado[j])}»");
                }
            }
        }

        Check($"CALCULAR revisa los renglones de SAP2000 igual (con su Lb, la que dice SAP2000 en la identificación) y el resumen es el de REVISION DE VIGAS a mano ({r2.Estado})",
            r2.Estado == EstadoMacro.Terminada && distintos.Count == 0 && cuadro.StartsWith("8 vigas calculadas con la hoja REVISION DE VIGAS", StringComparison.Ordinal)
            && cuadro.Contains("Sin deflexión de SAP2000 (no se revisó su deflexión): 106 (Z = 3.50 m).", StringComparison.Ordinal)
            && T(calc.Valor(Hoja, Fila0 + 7, ColRes + 9)).Contains("Sin deflexión de SAP2000: no se revisó la deflexión", StringComparison.Ordinal),
            string.Join(" · ", distintos.Take(5)) + " " + cuadro);
        calc.Guardar(copia);
        Check("con SAP2000 tampoco cambian las macros del libro: el xl/vbaProject.bin guardado es el de la plantilla", Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")));

        // Si PropFrame.GetMaterial no contesta, el material de una I sale de sus datos (GetISection): las mismas vigas, los mismos renglones.
        ModeloSap(VigasSap.Concat(OtrasSap));
        Sap.ModeloSapDeAcero.Apoyos["s9"] = new[] { false, false, true, false, false, false };
        Sap.ModeloSapDeAcero.FallarGetMaterial = true;
        var otra = Path.Combine(salida, "acero-sap2000-material.xlsm");
        File.Copy(plantilla, otra, overwrite: true);
        var c2 = LibroCalculo.Abrir(otra);
        var h2 = new Anfitrion();
        MacrosDelLibro.Leer(otra).Correr(MacrosDeCadLink.LeerVigasDeAceroSap2000, c2, LibroConFormato.Abrir(otra), otra, h2, Hoja);
        var iguales = Enumerable.Range(0, 9).All(i => Enumerable.Range(2, 25).All(c => Igual(c2.Valor(Hoja, Fila0 + i, c), calc.Valor(Hoja, Fila0 + i, c))));
        Check($"si PropFrame.GetMaterial no contesta, el material de cada I sale de GetISection: los mismos renglones ({Sap.ModeloSapDeAcero.LlamadasDeGetISection} llamadas)",
            iguales && (h2.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("8 vigas de acero leídas de SAP2000", StringComparison.Ordinal), h2.Mensajes.LastOrDefault() ?? string.Empty);

        // Los avisos.
        var avisos = Path.Combine(salida, "acero-sap2000-avisos.xlsm");
        File.Copy(plantilla, avisos, overwrite: true);
        var ca = LibroCalculo.Abrir(avisos);
        var fa = LibroConFormato.Abrir(avisos);
        var ma = MacrosDelLibro.Leer(avisos);
        var original = Valores(ca, Hoja, 80, 40);

        string Correr(Action preparar)
        {
            ModeloSap(VigasSap.Concat(OtrasSap));
            preparar();
            var h = new Anfitrion();
            ma.Correr(MacrosDeCadLink.LeerVigasDeAceroSap2000, ca, fa, avisos, h, Hoja);
            return string.Join(" | ", h.Mensajes);
        }

        bool SinCambio() => Valores(ca, Hoja, 80, 40).Count == original.Count && Valores(ca, Hoja, 80, 40).All(kv => Igual(kv.Value, original.GetValueOrDefault(kv.Key)));
        var m1 = Correr(() => Sap.SimuladorSap.Abierto = false);
        Check("con SAP2000 cerrado: «No se encontró SAP2000 abierto.» y la hoja no cambia", m1 == "No se encontró SAP2000 abierto." && SinCambio(), m1);
        var m2 = Correr(() => Sap.SimuladorSap.Bloqueado = false);
        Check("con el modelo de SAP2000 sin analizar: «El modelo no tiene resultados. Corra el análisis en SAP2000.»", m2 == "El modelo no tiene resultados. Corra el análisis en SAP2000." && SinCambio(), m2);
        var m3 = Correr(() => Sap.ModeloSapDeAcero.Combinaciones.Remove(CargaMax));
        Check("si una combinación de diseño no existe en SAP2000: lo dice y no lee nada", m3.Contains("1.4 CARGA MAX", StringComparison.Ordinal)
            && m3.Contains("Revise el nombre en SAP2000 o corrija la celda C5. No se leyó nada.", StringComparison.Ordinal) && SinCambio() && Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F, m3);
        var m4 = Correr(() => Sap.SimuladorSap.Barras.Add(("999", "s1", "nudo-que-no-existe")));
        Check("si SAP2000 falla a media lectura (una barra con un nudo que no da), lo dice, SAP2000 se queda con sus unidades (kip-in) y su salida, y la hoja no cambia",
            m4.StartsWith("No se pudo leer el modelo de SAP2000 (error 1004: SAP2000 no dio las coordenadas del nudo nudo-que-no-existe", StringComparison.Ordinal)
            && Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F && Sap.ModeloSapDeAcero.Seleccionados.SetEquals(new[] { Muerta }) && SinCambio(), m4);
        Simulador.Cerrado = false;
    }

    /// <summary>Los 289 perfiles W del catálogo AISC 16 (AISC16.xml de SAP2000 y de ETABS), con el nombre que les dan.</summary>
    private const string CatalogoAisc16 =
        "W44X408 W44X368 W44X335 W44X290 W44X262 W44X230 W40X655 W40X593 W40X503 W40X431 W40X397 W40X372 W40X362 W40X324 W40X297 W40X277 W40X249 W40X215 " +
        "W40X199 W40X392 W40X331 W40X327 W40X294 W40X278 W40X264 W40X235 W40X211 W40X183 W40X167 W40X149 W36X925 W36X853 W36X802 W36X723 W36X652 W36X529 " +
        "W36X487 W36X441 W36X395 W36X361 W36X330 W36X302 W36X282 W36X262 W36X247 W36X231 W36X387 W36X350 W36X318 W36X286 W36X256 W36X232 W36X210 W36X194 " +
        "W36X182 W36X170 W36X160 W36X150 W36X135 W33X387 W33X354 W33X318 W33X291 W33X263 W33X241 W33X221 W33X201 W33X169 W33X152 W33X141 W33X130 W33X118 " +
        "W30X391 W30X357 W30X326 W30X292 W30X261 W30X235 W30X211 W30X191 W30X173 W30X148 W30X132 W30X124 W30X116 W30X108 W30X99 W30X90 W27X539 W27X368 W27X336 " +
        "W27X307 W27X281 W27X258 W27X235 W27X217 W27X194 W27X178 W27X161 W27X146 W27X129 W27X114 W27X102 W27X94 W27X84 W24X370 W24X335 W24X306 W24X279 W24X250 " +
        "W24X229 W24X207 W24X192 W24X176 W24X162 W24X146 W24X131 W24X117 W24X104 W24X103 W24X94 W24X84 W24X76 W24X68 W24X62 W24X55 W21X275 W21X248 W21X223 " +
        "W21X201 W21X182 W21X166 W21X147 W21X132 W21X122 W21X111 W21X101 W21X93 W21X83 W21X73 W21X68 W21X62 W21X55 W21X48 W21X57 W21X50 W21X44 W18X311 W18X283 " +
        "W18X258 W18X234 W18X211 W18X192 W18X175 W18X158 W18X143 W18X130 W18X119 W18X106 W18X97 W18X86 W18X76 W18X71 W18X65 W18X60 W18X55 W18X50 W18X46 W18X40 " +
        "W18X35 W16X100 W16X89 W16X77 W16X67 W16X57 W16X50 W16X45 W16X40 W16X36 W16X31 W16X26 W14X873 W14X808 W14X730 W14X665 W14X605 W14X550 W14X500 W14X455 " +
        "W14X426 W14X398 W14X370 W14X342 W14X311 W14X283 W14X257 W14X233 W14X211 W14X193 W14X176 W14X159 W14X145 W14X132 W14X120 W14X109 W14X99 W14X90 W14X82 " +
        "W14X74 W14X68 W14X61 W14X53 W14X48 W14X43 W14X38 W14X34 W14X30 W14X26 W14X22 W12X336 W12X305 W12X279 W12X252 W12X230 W12X210 W12X190 W12X170 W12X152 " +
        "W12X136 W12X120 W12X106 W12X96 W12X87 W12X79 W12X72 W12X65 W12X58 W12X53 W12X50 W12X45 W12X40 W12X35 W12X30 W12X26 W12X22 W12X19 W12X16 W12X14 W10X112 " +
        "W10X100 W10X88 W10X77 W10X68 W10X60 W10X54 W10X49 W10X45 W10X39 W10X33 W10X30 W10X26 W10X22 W10X19 W10X17 W10X15 W10X12 W8X67 W8X58 W8X48 W8X40 W8X35 " +
        "W8X31 W8X28 W8X24 W8X21 W8X18 W8X15 W8X13 W8X10 W6X25 W6X20 W6X15 W6X16 W6X12 W6X9 W6X8.5 W5X19 W5X16 W4X13";

    /// <summary>
    /// Los perfiles del catálogo de SAP2000 se llaman como en ETABS: una viga de cada perfil W del catálogo AISC 16 en el SAP2000
    /// de prueba, y la búsqueda en IMCA5 del libro (PerfilIMCA5, la del botón 1) encuentra cada uno, con el peso que le toca, salvo
    /// los 20 pesados que IMCA5 no tiene, que se dicen.
    /// </summary>
    private static void CatalogoDeSap2000(string plantilla, string salida)
    {
        Console.WriteLine("[acero] los perfiles W del catálogo AISC 16 de SAP2000 en IMCA5");
        var nombres = CatalogoAisc16.Split(' ');
        var secciones = nombres.Select(n => (n, 1, "A992Fy50", string.Empty, 30.0, 15.0, 50.0, 10_000.0)).ToList();
        var vigas = nombres.Select((n, k) => new Barra((1001 + k).ToString(Inv), (1001 + k).ToString(Inv), P1, n, 0, 300 * k, 350, 600, 300 * k, 350, Wd: 1, Wl: 0.5, Wmax: 0.8,
            S: 50_000, Estaciones: 3, I: "a" + k, J: "b" + k)).ToList();
        Modelo(Array.Empty<Barra>());
        Simulador.Cerrado = true;
        ModeloSap(vigas, secciones);
        var copia = Path.Combine(salida, "acero-catalogo-sap2000.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var host = new Anfitrion();
        var r = MacrosDelLibro.Leer(copia).Correr(MacrosDeCadLink.LeerVigasDeAceroSap2000, calc, LibroConFormato.Abrir(copia), copia, host, Hoja);
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        var filas = Renglones(calc);
        var mal = new List<string>();

        foreach (var (nombre, k) in nombres.Select((n, k) => (n, k)))
        {
            if (!filas.TryGetValue((1001 + k).ToString(Inv), out var f))
            {
                continue;
            }

            // «W12X26» es «W - 12'' x 26.07 lb/ft»: el mismo peralte y casi el mismo peso.
            var perfil = T(calc.Valor(Hoja, f, 6));
            var m = System.Text.RegularExpressions.Regex.Match(nombre, @"^W(\d+)X([\d.]+)$");
            var p = System.Text.RegularExpressions.Regex.Match(perfil, @"^W - (\d+)'' x ([\d.]+) lb/ft$");

            if (!p.Success || p.Groups[1].Value != m.Groups[1].Value || Math.Abs(double.Parse(p.Groups[2].Value, Inv) - double.Parse(m.Groups[2].Value, Inv)) > 0.6)
            {
                mal.Add($"{nombre} → «{perfil}»");
            }
        }

        const string faltan = "W14X176: 1 · W14X808: 1 · W14X873: 1 · W18X192: 1 · W21X223: 1 · W21X248: 1 · W21X275: 1 · W36X231: 1 · W36X286: 1 · W36X318: 1 · " +
                              "W36X350: 1 · W36X387: 1 · W36X441: 1 · W36X723: 1 · W36X802: 1 · W36X853: 1 · W36X925: 1 · W40X655: 1 · W44X368: 1 · W44X408: 1";
        Check($"de los {nombres.Length} perfiles W del catálogo AISC 16 de SAP2000, la búsqueda en IMCA5 del libro encuentra {filas.Count}, cada uno con su peralte y su peso " +
              $"({r.Tiempo.TotalSeconds:0.0} s); los 20 que no están en IMCA5 (los más pesados) se dicen con su nombre",
            r.Estado == EstadoMacro.Terminada && nombres.Length == 289 && filas.Count == 269 && mal.Count == 0
            && aviso.Contains("20 vigas IR cuyo perfil no está en la hoja IMCA5 (" + faltan + ")", StringComparison.Ordinal),
            string.Join(" · ", mal.Take(6)) + " " + aviso);
        Simulador.Cerrado = false;
    }
}
