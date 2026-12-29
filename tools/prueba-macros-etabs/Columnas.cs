using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Integracion;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LOS BOTONES DE CADLINK DEL LIBRO COLUMNAS DE CONCRETO - NTC 2023, CONTRA EL ETABS DE PRUEBA
//
//  «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» y «CALCULAR TODAS LAS COLUMNAS» (los modulos
//  CadLinkColumnas y CadLinkEtabs que CadLink agrega en memoria al libro, un .xlsx sin macros:
//  Macros/MacrosDeCadLink.cs), corridos sobre una copia del libro con un modelo de tres pisos:
//    - columnas con «COLUMNA DE CONCRETO» en las notas de su seccion (una escrita «  columna  de
//      concréto (eje B) »), de tres secciones y dos concretos, etiquetas desordenadas (C10 antes que C2
//      en el modelo), una dibujada de arriba hacia abajo, una que arranca sobre una trabe y otra en un
//      apoyo de un piso de arriba (cimentacion escalonada), una sin f'c en ETABS y una sin fuerzas;
//    - el armado de las secciones: una para revisar («Reinforcement to be Checked»: se usa), una para
//      disenar, una con una varilla metrica y una sin armado de columna (las tres con el de COLUMNA);
//    - lo que no debe salir y se cuenta: una columna circular, una sin la marca, una de acero, una cuya
//      seccion no deja leer sus notas y una barra marcada inclinada; trabes de dos peraltes que llegan a
//      los nudos de arriba (la altura libre);
//    - fuerzas en las combinaciones de la lista de la hoja (dos envolventes con «Max» y «Min» en cada
//      estacion, una de gravedad escrita sin espacios en el modelo) y en una que no esta en la lista, con
//      valores diez veces mayores, para que se note si se usara; tres estaciones por columna.
//  Lo esperado de cada renglon se calcula aqui de las fuerzas del modelo (Esperado), no con el codigo
//  del modulo. El resumen de cada columna se compara con el que da COLUMNA con esa columna escrita a
//  mano en una copia limpia del libro (AMano), con las demandas que arma el motor de CadLink para esa
//  barra (EnsambleDeColumnas.Combinaciones), y con la revision del motor (RevisionDeColumnas, con el
//  criterio de Bresler, como lo hace tools/prueba-hojas-ntc con este libro).
// ============================================================================

internal static class PruebaColumnas
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "COLUMNAS DE CONCRETO - NTC 2023.xlsx";

    // Las combinaciones de la lista del grupo B de la hoja ETABS («ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX,
    // 1.4 CARGA MAX»): en el modelo, la de gravedad sin espacios (se encuentra igual). CM+CV no esta en la lista.
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOL Y DIN";
    private const string Grav = "1.3CM+1.5CVMAX";
    private const string Max = "1.4 CARGA MAX";
    private const string Servicio = "CM+CV";

    private static readonly string[] Lista = { EnvX, EnvY, Grav, Max };

    private const int Fila0 = 15;
    private const int NDat = 20;      // B..U
    private const int ColRes = 23;    // W
    private const int ColCrudo = 33;  // AG
    private const int NRes = 9;

    /// <summary>Las secciones de frame: nombre, tipo, t3, t2 (cm), material y notas.</summary>
    private static readonly (string Nombre, eFramePropType Tipo, double T3, double T2, string Material, string Notas)[] Secciones =
    {
        ("C60X40", eFramePropType.Rectangular, 60, 40, "CONC250", "COLUMNA DE CONCRETO"),
        ("C50X50", eFramePropType.Rectangular, 50, 50, "CONC300", "  columna  de concréto (eje B) "),
        ("C45X45", eFramePropType.Rectangular, 45, 45, "CONC250", "Columna de Concreto"),
        ("CX", eFramePropType.Rectangular, 40, 40, "CONCX", "COLUMNA DE CONCRETO"),
        ("C30X30", eFramePropType.Rectangular, 30, 30, "CONC250", "COLUMNA DE CONCRETO"),
        ("C40X40", eFramePropType.Rectangular, 40, 40, "CONC250", string.Empty),
        ("CIR50", eFramePropType.Circle, 50, 50, "CONC250", "COLUMNA DE CONCRETO"),
        ("W14X90", eFramePropType.I, 36, 37, "A992", "COLUMNA DE ACERO"),
        ("CSD", eFramePropType.SD, 50, 50, "CONC250", "COLUMNA DE CONCRETO"),
        ("V30X60", eFramePropType.Rectangular, 60, 30, "CONC250", "TRABE DE CONCRETO"),
        ("V25X50", eFramePropType.Rectangular, 50, 25, "CONC250", "TRABE DE CONCRETO"),
    };

    private static readonly Dictionary<string, double?> Fc = new() { ["CONC250"] = 250, ["CONC300"] = 300, ["CONCX"] = null };

    /// <summary>
    /// Una barra vertical del modelo: su nombre, etiqueta, piso, sección, dónde (x, y en cm) y sus cotas de abajo y de arriba con
    /// sus nudos; sus fuerzas: Pg (kg de compresión), M3s y M2s (kg·cm, las del sismo) y Vs (kg); si se dibujó de arriba hacia abajo,
    /// si tiene fuerzas y, en la inclinada, la x de arriba.
    /// </summary>
    private sealed record Col(string Nombre, string Etiqueta, string Piso, string Seccion, double X, double Y, double Zb, double Zt, string NudoB, string NudoT,
        double Pg, double M3s, double M2s, double Vs, bool AlReves = false, bool ConFuerzas = true, double? XArriba = null);

    private static readonly (string Piso, double Zb, double Zt)[] Pisos = { ("N1", 0, 350), ("N2", 350, 650), ("N3", 650, 950) };

    /// <summary>Las columnas que deben salir, en el orden del modelo (no en el de la hoja).</summary>
    private static readonly Col[] Columnas =
    {
        new("3", "C10", "N1", "C45X45", 1200, 0, 0, 350, "C1-0", "C1-350", 120_000, 1_400_000, 1_100_000, 9_000),
        new("1", "C1", "N1", "C60X40", 0, 0, 0, 350, "A1-0", "A1-350", 150_000, 2_300_000, 900_000, 13_000),
        new("2", "C2", "N1", "C50X50", 600, 0, 0, 350, "B1-0", "B1-350", 210_000, 2_600_000, 2_400_000, 16_000),
        new("4", "C3", "N1", "C60X40", 0, 500, 0, 350, "A2-0", "A2-350", 130_000, 4_400_000, 1_200_000, 22_000, AlReves: true),
        new("5", "C4", "N1", "CX", 600, 500, 0, 350, "B2-0", "B2-350", 80_000, 1_000_000, 900_000, 7_000),
        new("11", "C1", "N2", "C60X40", 0, 0, 350, 650, "A1-350", "A1-650", 95_000, 1_900_000, 700_000, 11_000),
        new("13", "C10", "N2", "C45X45", 1200, 0, 350, 650, "C1-350", "C1-650", 75_000, 1_200_000, 900_000, 8_000),
        new("14", "C3", "N2", "C60X40", 0, 500, 350, 650, "A2-350", "A2-650", 85_000, 2_000_000, 800_000, 12_000),
        new("15", "C9", "N2", "C50X50", 300, 250, 350, 650, "P9-350", "P9-650", 60_000, 900_000, 800_000, 6_000),
        new("16", "C11", "N2", "C50X50", 2400, 500, 350, 650, "S11-350", "S11-650", 70_000, 1_100_000, 1_000_000, 8_000),
        new("21", "C1", "N3", "C60X40", 0, 0, 650, 950, "A1-650", "A1-950", 40_000, 1_500_000, 600_000, 9_000),
        new("23", "C10", "N3", "C45X45", 1200, 0, 650, 950, "C1-650", "C1-950", 30_000, 900_000, 700_000, 6_000),
        new("25", "C12", "N3", "C30X30", 2400, 1000, 350, 950, "T12-350", "T12-950", 80_000, 300_000, 300_000, 2_000),
    };

    /// <summary>
    /// El orden de la hoja: del piso más alto al más bajo y en cada piso por etiqueta (C2 antes que C10). C12 es de doble altura
    /// (de N2 a N3, sin piso en medio) y esbelta: la que sale inestable.
    /// </summary>
    private static readonly string[] Orden =
        { "C1|N3", "C10|N3", "C12|N3", "C1|N2", "C3|N2", "C9|N2", "C10|N2", "C11|N2", "C1|N1", "C2|N1", "C3|N1", "C4|N1", "C10|N1" };

    /// <summary>El renglón de la hoja ETABS de una columna («C11|N2»).</summary>
    private static int FilaDe(string clave) => Fila0 + Array.IndexOf(Orden, clave);

    /// <summary>Lo que no debe salir (se cuenta y se dice).</summary>
    private static readonly Col[] Otras =
    {
        new("6", "C5", "N1", "CIR50", 1200, 500, 0, 350, "C2-0", "C2-350", 90_000, 1_000_000, 1_000_000, 8_000),
        new("7", "C6", "N1", "C40X40", 1800, 0, 0, 350, "D1-0", "D1-350", 60_000, 800_000, 800_000, 6_000),
        new("8", "C7", "N1", "W14X90", 1800, 500, 0, 350, "D2-0", "D2-350", 60_000, 800_000, 800_000, 6_000),
        new("9", "C8", "N1", "CSD", 2400, 0, 0, 350, "E1-0", "E1-350", 60_000, 800_000, 800_000, 6_000),
        new("12", "C2", "N2", "C50X50", 600, 0, 350, 650, "B1-350", "B1-650", 150_000, 2_000_000, 2_000_000, 12_000, ConFuerzas: false),
        new("24", "D1", "N3", "C60X40", 0, 500, 650, 950, "A2-650", "X1-950", 20_000, 400_000, 300_000, 3_000, XArriba: 300),
    };

    /// <summary>Las trabes: nombre, sección y sus nudos (las cotas, de los de las columnas).</summary>
    private static readonly (string Nombre, string Seccion, string NudoI, string NudoJ)[] Trabes =
    {
        ("B1", "V30X60", "A1-350", "B1-350"), ("B2", "V25X50", "B1-350", "C1-350"), ("B3", "V30X60", "A2-350", "B2-350"), ("B4", "V30X60", "A1-350", "P9-350"),
        ("B11", "V30X60", "A1-650", "B1-650"), ("B12", "V25X50", "B1-650", "C1-650"), ("B13", "V30X60", "A2-650", "B2-650"),
        ("B21", "V25X50", "A1-950", "C1-950"),
    };

    /// <summary>Los nudos con apoyo (reacciones en JointReact): los de la base y el de la columna C11 de N2 (cimentación escalonada).</summary>
    private static readonly string[] Apoyos = { "A1-0", "B1-0", "C1-0", "A2-0", "S11-350" };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Leer(plantilla, salida);
        MasDe24(plantilla, salida);
        Avisos(plantilla, salida);
        SoloEnEseLibro(hojas, salida);
        Cuarenta(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static (string Nombre, eFramePropType Tipo, double T3, double T2, string Material, string Notas) Seccion(string nombre) =>
        Secciones.First(s => s.Nombre == nombre);

    /// <summary>Los nudos de todas las barras del modelo y sus coordenadas.</summary>
    private static Dictionary<string, (double X, double Y, double Z)> Nudos(IEnumerable<Col> barras)
    {
        var d = new Dictionary<string, (double X, double Y, double Z)>(StringComparer.Ordinal);

        foreach (var c in barras)
        {
            d.TryAdd(c.NudoB, (c.X, c.Y, c.Zb));
            d.TryAdd(c.NudoT, (c.XArriba ?? c.X, c.Y, c.Zt));
        }

        // Los extremos de las trabes que no son de una columna (B2-650, el de la de arriba de C4).
        d.TryAdd("B2-650", (600, 500, 650));
        return d;
    }

    /// <summary>El modelo de prueba; «extra»: envolventes de más, como ENVOL X DIN (para pasar de los 24 renglones).</summary>
    private static void Modelo(IEnumerable<Col> columnas, IEnumerable<Col>? otras = null, string notasDeC60 = "COLUMNA DE CONCRETO", int extra = 0)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeColumnas.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver

        foreach (var s in Secciones)
        {
            ModeloFalsoDeFuerzas.Secciones.Add(new ModeloFalsoDeFuerzas.SeccionFalsa(s.Nombre, s.Tipo, s.T3, s.T2, s.Material, s.Nombre == "C60X40" ? notasDeC60 : s.Notas));
        }

        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC300", eMatType.Concrete, 300));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONCX", eMatType.Concrete, 280));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("A992", eMatType.Steel));
        ModeloFalsoDeMuros.SinFc.Add("CONCX");

        // El armado de las secciones: C60X40 para revisar (4 barras #8 en cada cara b, 3 en cada cara h, estribo #3 con 3 ramas en
        // cada dirección, recubrimiento de 4.5 cm); C50X50 para diseñar; C45X45 con una varilla métrica. CX no tiene.
        ModeloFalsoDeColumnas.Armados["C60X40"] = new ModeloFalsoDeColumnas.ArmadoDeColumna("#8", 4, 3, "#3", 3, 3, 4.5, Separacion: 15);
        ModeloFalsoDeColumnas.Armados["C50X50"] = new ModeloFalsoDeColumnas.ArmadoDeColumna("#8", 4, 4, "#3", 3, 3, 4, ParaDisenar: true);
        ModeloFalsoDeColumnas.Armados["C45X45"] = new ModeloFalsoDeColumnas.ArmadoDeColumna("25", 3, 3, "#3", 3, 3, 4);

        ModeloFalsoDeFuerzas.Casos.AddRange(new[] { ("CM", eLoadCaseType.LinearStatic, 4), ("CVMAX", eLoadCaseType.LinearStatic, 4),
            ("SX DIN", eLoadCaseType.ResponseSpectrum, 4), ("SY DIN", eLoadCaseType.ResponseSpectrum, 4), ("MODAL", eLoadCaseType.Modal, 4) });
        ModeloFalsoDeFuerzas.Patrones.AddRange(new[] { ("CM", eLoadPatternType.Dead), ("CVMAX", eLoadPatternType.Live) });
        ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
        {
            ("DINX", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.1), (eCNameType.LoadCase, "SX DIN", 1.0) }),
            (EnvX, 1, new List<(eCNameType, string, double)> { (eCNameType.LoadCombo, "DINX", 1.0) }),
            (EnvY, 1, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "SY DIN", 1.0), (eCNameType.LoadCase, "CM", 1.1) }),
            (Grav, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.3), (eCNameType.LoadCase, "CVMAX", 1.5) }),
            (Max, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.4), (eCNameType.LoadCase, "CVMAX", 1.4) }),
            (Servicio, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.0), (eCNameType.LoadCase, "CVMAX", 1.0) }),
        });

        for (var k = 1; k <= extra; k++)
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add(($"ENV{k}", 1, new List<(eCNameType, string, double)> { (eCNameType.LoadCombo, "DINX", 1.0) }));
        }

        foreach (var (p, zb, zt) in Pisos)
        {
            ModeloFalsoDeFuerzas.Pisos.Add((p, zt, zt - zb));
        }

        var todas = columnas.Concat(otras ?? Array.Empty<Col>()).ToList();
        var nudos = Nudos(todas);

        foreach (var c in todas)
        {
            var (i, j) = c.AlReves ? (c.NudoT, c.NudoB) : (c.NudoB, c.NudoT);
            var (pi, pj) = (nudos[i], nudos[j]);
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(c.Nombre, c.Etiqueta, c.Piso, c.Seccion, i, j, pi.X, pi.Y, pi.Z, pj.X, pj.Y, pj.Z));

            if (c.ConFuerzas)
            {
                foreach (var r in Renglones(c, extra))
                {
                    ModeloFalsoDeFuerzas.Fuerzas.Add(new ModeloFalsoDeFuerzas.Renglon(c.Nombre, r.Sta, r.Combo, r.Paso, r.P, r.V2, r.V3, r.T, r.M2, r.M3));
                }
            }
        }

        foreach (var (n, s, i, j) in Trabes)
        {
            if (nudos.TryGetValue(i, out var pi) && nudos.TryGetValue(j, out var pj))
            {
                var piso = Pisos.First(p => Math.Abs(p.Zt - pi.Z) < 1).Piso;
                ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(n, n, piso, s, i, j, pi.X, pi.Y, pi.Z, pj.X, pj.Y, pj.Z));
            }
        }

        // Los apoyos: una reacción en la combinación de gravedad de cada nudo con apoyo (las de los nudos que hay en el modelo).
        foreach (var a in Apoyos.Where(nudos.ContainsKey))
        {
            ModeloFalsoDeFuerzas.Reacciones.Add(new ModeloFalsoDeFuerzas.Reaccion(a, Grav, string.Empty, 100, 200, 50_000, 0, 0, 0));
        }
    }

    /// <summary>
    /// Las fuerzas de una barra como las da FrameForce (kg y kg·cm, P positiva en tensión), en sus tres estaciones (0, L/2 y L desde
    /// el nudo I): la gravedad con un renglón por estación (sin paso) y cada envolvente con dos («Max» y «Min», el mayor y el menor de
    /// cada componente). En la de arriba hacia abajo, la estación 0 es la de arriba. La flexión del sismo va en curvatura doble.
    /// </summary>
    private static IEnumerable<(string Combo, double Sta, string Paso, double P, double V2, double V3, double T, double M2, double M3)> Renglones(Col c, int extra = 0)
    {
        var s0 = Seccion(c.Seccion);
        var largo = c.Zt - c.Zb;
        var peso = 2.4e-3 * s0.T3 * s0.T2 * largo;
        var envolventes = new List<(string, double, double)> { (EnvX, 1.0, 0.3), (EnvY, 0.3, 1.0) };

        for (var k = 1; k <= extra; k++)
        {
            envolventes.Add(($"ENV{k}", 0.5 + (0.1 * k), 0.2));
        }

        foreach (var sta in new[] { 0.0, largo / 2, largo })
        {
            var u = (c.AlReves ? largo - sta : sta) / largo;    // 0 abajo, 1 arriba
            var pg = -(c.Pg + (peso * (1 - u)));
            var m3g = c.M3s * (0.06 - (0.14 * u));
            var m2g = c.M2s * (0.05 - (0.11 * u));
            yield return (Grav, sta, string.Empty, pg, 0.03 * c.Vs, 0.02 * c.Vs, 1000, m2g, m3g);
            yield return (Max, sta, string.Empty, 1.08 * pg, 1.08 * 0.03 * c.Vs, 1.08 * 0.02 * c.Vs, 1000, 1.08 * m2g, 1.08 * m3g);

            foreach (var (combo, fx, fy) in envolventes)
            {
                var pe = ((fx * 0.15) + (fy * 0.05)) * c.Pg;
                var m3e = Math.Abs(fx * c.M3s * (1 - (1.8 * u)));
                var m2e = Math.Abs(fy * c.M2s * (1 - (1.8 * u)));
                yield return (combo, sta, "Max", (0.95 * pg) + pe, (0.03 * c.Vs) + (fx * c.Vs), (0.02 * c.Vs) + (fy * 0.7 * c.Vs), 1000 + (fx * 4000), m2g + m2e, m3g + m3e);
                yield return (combo, sta, "Min", (1.05 * pg) - pe, (0.03 * c.Vs) - (fx * c.Vs), (0.02 * c.Vs) - (fy * 0.7 * c.Vs), 1000 - (fx * 4000), m2g - m2e, m3g - m3e);
            }

            yield return (Servicio, sta, string.Empty, 10 * pg, 10 * c.Vs, 10 * c.Vs, 0, 10 * c.M2s, 10 * c.M3s);
        }
    }

    // ------------------------------------------------------------------ lo esperado, de las fuerzas

    private static double R3(double x) => Math.Round(x, 3);

    /// <summary>
    /// Los renglones de _FUERZAS de una columna: por combinación de la lista, abajo (la estación de menor cota) y luego arriba, en el
    /// orden de ETABS, en t y t·m a tres decimales.
    /// </summary>
    private static List<object?[]> FuerzasEsperadas(Col c, string[] lista, int extra = 0)
    {
        var res = new List<object?[]>();
        var todos = Renglones(c, extra).ToList();
        var largo = c.Zt - c.Zb;
        var (abajo, arriba) = c.AlReves ? (largo, 0.0) : (0.0, largo);

        foreach (var k in lista)
        {
            foreach (var (lugar, sta) in new[] { ("abajo", abajo), ("arriba", arriba) })
            {
                foreach (var r in todos.Where(r => r.Combo == k && Math.Abs(r.Sta - sta) < 1e-9))
                {
                    res.Add(new object?[] { c.Etiqueta, c.Piso, k, lugar, r.Paso.Length > 0 ? r.Paso : null,
                        R3(r.P / 1000), R3(r.V2 / 1000), R3(r.V3 / 1000), R3(r.T / 100000), R3(r.M2 / 100000), R3(r.M3 / 100000) });
                }
            }
        }

        return res;
    }

    /// <summary>El peralte de la trabe más peraltada que llega al nudo de arriba de una columna, cm.</summary>
    private static double Peralte(Col c) =>
        Trabes.Where(t => t.NudoI == c.NudoT || t.NudoJ == c.NudoT).Select(t => Seccion(t.Seccion).T3).DefaultIfEmpty(0).Max();

    /// <summary>El renglón de la hoja ETABS de una columna: B a U.</summary>
    private static object?[] Esperado(Col c, string[] lista, int extra = 0)
    {
        var s = Seccion(c.Seccion);
        var f = FuerzasEsperadas(c, lista, extra);
        var deAbajo = Columnas.Concat(Otras).Any(x => x.NudoT == c.NudoB);
        var pb = !deAbajo && (Apoyos.Contains(c.NudoB) || c.Zb <= 0 + 10) ? "SI" : "NO";
        var ter = c.Zb < 0 + ((950 - 0) / 3.0) - 1e-6 ? "SI" : "NO";
        var arm = ModeloFalsoDeColumnas.Armados.TryGetValue(c.Seccion, out var a) && !a.ParaDisenar && a.Varilla.StartsWith('#') ? a : null;
        return new object?[]
        {
            c.Etiqueta, c.Piso, c.Seccion, s.T3, s.T2, (c.Zt - c.Zb) / 100, (c.Zt - c.Zb - Peralte(c)) / 100, Fc[s.Material], pb, ter,
            arm?.Varilla, arm is null ? null : (double)arm.BarrasR2, arm is null ? null : (double)arm.BarrasR3, arm?.Estribo,
            arm is null ? null : (double)arm.RamasR2, arm is null ? null : (double)arm.RamasR3, arm?.Recubrimiento,
            f.Max(x => -(double)x[5]!), f.Max(x => Math.Abs((double)x[9]!)), f.Max(x => Math.Abs((double)x[10]!)),
        };
    }

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Igual(object? a, object? b) =>
        a is double x && b is double y ? Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Abs(y)) : T(a) == T(b);

    // ------------------------------------------------------------------ las demandas del motor

    /// <summary>Una demanda como se escribe en COMBINACIONES: t y t·m (la parte lateral de cada momento es el momento).</summary>
    private sealed record Demanda(string Nombre, bool Sismo, double Pu, double MxI, double MxS, double MyI, double MyS, double Vx, double Vy);

    /// <summary>
    /// La barra del motor con las fuerzas de los dos extremos de su renglón de _FUERZAS (las que ve la hoja, en kg y kg·cm), para que
    /// el motor arme sus demandas (EnsambleDeColumnas.Combinaciones).
    /// </summary>
    private static BarraDelModelo Barra(Col c, List<object?[]> fuerzas)
    {
        var s = Seccion(c.Seccion);
        var largo = c.Zt - c.Zb;
        var (zi, zj) = c.AlReves ? (c.Zt, c.Zb) : (c.Zb, c.Zt);
        var b = new BarraDelModelo
        {
            Nombre = c.Nombre,
            Etiqueta = c.Etiqueta,
            Nivel = c.Piso,
            Seccion = new SeccionDeBarra(s.Nombre, FormaDeSeccion.Rectangular, s.T3, s.T2, s.Material),
            I = new PuntoDelModelo(c.X, c.Y, zi),
            J = new PuntoDelModelo(c.X, c.Y, zj),
            NudoI = c.AlReves ? c.NudoT : c.NudoB,
            NudoJ = c.AlReves ? c.NudoB : c.NudoT,
        };

        foreach (var f in fuerzas)
        {
            var abajo = (string)f[3]! == "abajo";
            var sta = abajo == !c.AlReves ? 0.0 : largo;
            b.Agregar((string)f[2]!, new FuerzaEnEstacion(sta, (string?)f[4] ?? string.Empty, 1000 * (double)f[5]!, 1000 * (double)f[6]!, 1000 * (double)f[7]!,
                1e5 * (double)f[8]!, 1e5 * (double)f[9]!, 1e5 * (double)f[10]!));
        }

        return b;
    }

    /// <summary>Las demandas que arma el motor para esa barra con las combinaciones de la lista (las envolventes, con sismo), en t y t·m.</summary>
    private static List<Demanda> DemandasDelMotor(BarraDelModelo b, string[] lista, ICollection<string> sismo)
    {
        var avisos = new List<string>();
        var elegidas = lista.Select(n => new CombinacionElegida(n, sismo.Contains(n))).ToList();
        return EnsambleDeColumnas.Combinaciones(b, elegidas, true, avisos)
            .Select(k => new Demanda(k.Nombre, k.ConSismo, k.Pu / 1000, k.MuxInferior / 1e5, k.MuxSuperior / 1e5, k.MuyInferior / 1e5, k.MuySuperior / 1e5,
                k.Vux / 1000, k.Vuy / 1000)).ToList();
    }

    /// <summary>
    /// Las tandas de demandas de CALCULAR cuando no caben en los 24 renglones: en cada una la de menor y la de mayor Pu con sismo y la
    /// de mayor Pu, y las demás repartidas en orden (escrito aquí aparte del módulo, con la regla de su encabezado).
    /// </summary>
    private static List<List<Demanda>> TandasDe(List<Demanda> d)
    {
        if (d.Count <= 24)
        {
            return new List<List<Demanda>> { d };
        }

        var sis = d.Where(x => x.Sismo).ToList();
        var fijas = new HashSet<Demanda>();

        if (sis.Count > 0)
        {
            fijas.Add(sis.Aggregate((a, b) => b.Pu < a.Pu ? b : a));
            fijas.Add(sis.Aggregate((a, b) => b.Pu > a.Pu ? b : a));
        }

        fijas.Add(d.Aggregate((a, b) => b.Pu > a.Pu ? b : a));
        var resto = d.Where(x => !fijas.Contains(x)).ToList();
        var cupo = 24 - fijas.Count;
        var res = new List<List<Demanda>>();

        for (var k = 0; k < resto.Count; k += cupo)
        {
            var chunk = resto.Skip(k).Take(cupo).ToHashSet();
            res.Add(d.Where(x => fijas.Contains(x) || chunk.Contains(x)).ToList());
        }

        return res;
    }

    // ------------------------------------------------------------------ el libro a mano y el motor

    private static (string Hoja, int Fila, int Columna) Donde(LibroCalculo l, string nombre)
    {
        var n = l.NombresDefinidosParaPrueba().First(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        var m = Regex.Match(n.Formula, @"^=?(?:'(?<h>(?:[^']|'')+)'|(?<h>[^!]+))!\$?(?<c>[A-Z]{1,3})\$?(?<f>\d+)");
        return (m.Groups["h"].Value.Replace("''", "'"), int.Parse(m.Groups["f"].Value, Inv), m.Groups["c"].Value.Aggregate(0, (k, ch) => (k * 26) + (ch - 'A' + 1)));
    }

    private static object? Valor(LibroCalculo l, string nombre, int fila = 0, int columna = 0)
    {
        var (h, f, c) = Donde(l, nombre);
        return l.Valor(h, f + fila, c + columna);
    }

    private static double Num(LibroCalculo l, string nombre, int fila = 0) => Valor(l, nombre, fila) is double d ? d : double.NaN;

    private static string Txt(LibroCalculo l, string nombre, int fila = 0, int columna = 0) => Convert.ToString(Valor(l, nombre, fila, columna), Inv) ?? string.Empty;

    private static void Escribir(LibroCalculo l, string nombre, object? valor, int fila = 0)
    {
        var (h, f, c) = Donde(l, nombre);
        var texto = valor switch { null => string.Empty, double d => d.ToString("R", Inv), _ => Convert.ToString(valor, Inv) ?? string.Empty };

        if (!l.Escribir(h, f + fila, c, texto, out var error))
        {
            throw new InvalidOperationException($"No se pudo escribir «{texto}» en {nombre}: {error}");
        }
    }

    /// <summary>Lo que un renglón de la hoja ETABS le pone a COLUMNA, a mano: lo que trae (lo vacío se queda el de la plantilla).</summary>
    private static void EscribirColumna(LibroCalculo l, object?[] fila)
    {
        Escribir(l, "co_b", fila[3]);
        Escribir(l, "co_h", fila[4]);
        Escribir(l, "co_alt", fila[6]);

        if (fila[7] is double fc)
        {
            Escribir(l, "co_fc", fc);
        }

        Escribir(l, "co_pb", fila[8]);
        Escribir(l, "co_ter", fila[9]);

        if (fila[10] is string v)
        {
            foreach (var n in new[] { "co_vesq", "co_vx", "co_vy" })
            {
                Escribir(l, n, v);
            }

            Escribir(l, "co_nx", (double)fila[11]! - 2);
            Escribir(l, "co_ny", (double)fila[12]! - 2);
            Escribir(l, "co_ve", fila[13]);
            Escribir(l, "co_vg", fila[13]);
            Escribir(l, "co_gx", (double)fila[14]! - 2);
            Escribir(l, "co_gy", (double)fila[15]! - 2);
            Escribir(l, "co_rec", fila[16]);
        }
    }

    /// <summary>Las demandas en COMBINACIONES, a mano (lo demás de COMBINACIONES, vacío; βdns vacío y la parte lateral igual al momento).</summary>
    private static void EscribirDemandas(LibroCalculo l, IReadOnlyList<Demanda> d)
    {
        for (var i = 0; i < 24; i++)
        {
            var x = i < d.Count ? d[i] : null;
            Escribir(l, "co_kn", x?.Nombre, i);
            Escribir(l, "co_ks", x is null ? null : x.Sismo ? "SI" : "NO", i);
            Escribir(l, "co_kp", x?.Pu, i);
            Escribir(l, "co_kmxi", x?.MxI, i);
            Escribir(l, "co_kmxs", x?.MxS, i);
            Escribir(l, "co_kmyi", x?.MyI, i);
            Escribir(l, "co_kmys", x?.MyS, i);
            Escribir(l, "co_kvx", x?.Vx, i);
            Escribir(l, "co_kvy", x?.Vy, i);
            Escribir(l, "co_kbd", null, i);
            Escribir(l, "co_klxi", x?.MxI, i);
            Escribir(l, "co_klxs", x?.MxS, i);
            Escribir(l, "co_klyi", x?.MyI, i);
            Escribir(l, "co_klys", x?.MyS, i);
        }
    }

    /// <summary>
    /// El resumen de una columna escrita a mano en una copia limpia del libro: sus datos en COLUMNA por nombre y sus demandas en
    /// COMBINACIONES. Lo que no cumple, la revisión de mayor D/C (las de «D/C», no las de SI/NO: barras alternas y barras sin soporte
    /// con carga alta) y lo demás se leen de COLUMNA. Con varias tandas, lo peor de todas.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] fila, IReadOnlyList<List<Demanda>> tandas)
    {
        var estado = "CUMPLE";
        var lista = new List<string>();
        double dc = -1, dv = -1, estab = 0, gob = -1, lo = 0, so = 0;
        string dcComb = string.Empty, dvComb = string.Empty, gobNom = string.Empty;
        bool inestable = false, esbelta = false;

        foreach (var d in tandas)
        {
            var copia = Path.Combine(salida, "columnas-a-mano.xlsx");
            File.Copy(plantilla, copia, overwrite: true);
            var l = LibroCalculo.Abrir(copia);
            EscribirColumna(l, fila);
            EscribirDemandas(l, d);

            if (Txt(l, "co_estado") != "CUMPLE")
            {
                estado = "NO CUMPLE";
            }

            var siNo = new[] { Donde(l, "co_rv_alt").Fila, Donde(l, "co_rv_sop").Fila };

            for (var f = 1; f <= 600; f++)
            {
                if (!l.EsFormula("COLUMNA", f, 4) || l.Valor("COLUMNA", f, 4) is not string s || s.Trim() is not ("CUMPLE" or "NO CUMPLE"))
                {
                    continue;
                }

                var nombre = (Convert.ToString(l.Valor("COLUMNA", f, 2), Inv) ?? string.Empty).Trim();
                nombre = nombre.StartsWith("Revisión: ", StringComparison.OrdinalIgnoreCase) ? nombre[10..].Trim() : nombre;
                nombre = nombre.EndsWith('=') ? nombre[..^1].Trim() : nombre;

                if (s.Trim() == "NO CUMPLE" && !lista.Contains(nombre))
                {
                    lista.Add(nombre);
                }

                if (!siNo.Contains(f) && l.Valor("COLUMNA", f, 3) is double rel && rel > gob)
                {
                    (gob, gobNom) = (rel, nombre);
                }
            }

            if (Num(l, "co_dcmax") > dc)
            {
                (dc, dcComb) = (Num(l, "co_dcmax"), Txt(l, "co_dcnom") + ", " + Txt(l, "co_dcub"));
            }

            foreach (var e in new[] { "x", "y" })
            {
                if (Num(l, "co_vr" + e) > dv)
                {
                    dv = Num(l, "co_vr" + e);
                    dvComb = "en " + e + ": " + Txt(l, "co_kn", (int)Num(l, "co_gv" + e) - 1);
                }
            }

            estab = Math.Max(estab, Num(l, "co_estab"));
            inestable |= Txt(l, "co_rv_estab", 0, 1) == "NO CUMPLE";
            esbelta |= Txt(l, "co_rv_esbx", 0, 1) == "NO CUMPLE" || Txt(l, "co_rv_esby", 0, 1) == "NO CUMPLE";
            (lo, so) = (Num(l, "co_loreq"), Num(l, "co_somax"));
        }

        var esb = (inestable ? "INESTABLE: Pu/0.75Pc = " + estab.ToString("0.00", Inv) : estab > 0 ? "Estable: Pu/0.75Pc = " + estab.ToString("0.00", Inv) : "Estable")
                  + (esbelta ? "; H'/r > 100" : string.Empty);
        var conf = lo > 0 ? $"lo ≥ {lo.ToString("0", Inv)} cm, so ≤ {so.ToString("0.0", Inv)} cm" : $"Sin extremos confinados; s ≤ {so.ToString("0.0", Inv)} cm";
        return new object?[]
        {
            lista.Count == 0 && estado == "CUMPLE" ? "CUMPLE" : "NO CUMPLE", dc, dcComb, dv, dvComb, esb, conf,
            gob >= 0 ? $"{gobNom} ({gob.ToString("0.000", Inv)})" : null, lista.Count == 0 ? null : string.Join(" · ", lista),
        };
    }

    private static VarillaCorrugada Varilla(string n) => CatalogoVarillas.Por(n) ?? throw new InvalidOperationException(n);

    /// <summary>
    /// La misma columna en el motor de CadLink (como ColumnasDelLibro de tools/prueba-hojas-ntc): lo de la hoja COLUMNA de la
    /// plantilla, con lo que trae el renglón (b, h, H, f'c, planta baja, tercio inferior y el armado) y las demandas del motor.
    /// </summary>
    private static ResultadoDeColumna Motor(LibroCalculo l, object?[] fila, IEnumerable<Demanda> demandas)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        var concreto = new MaterialConcreto(fila[7] is double fc ? fc : Num(l, "co_fc"), ClaseConcreto.Clase1,
            Txt(l, "co_agr") == "BASALTICO" ? AgregadoGrueso.Basaltico : AgregadoGrueso.Calizo);
        var acero = new MaterialAcero(Num(l, "co_fy"));
        var conArmado = fila[10] is string;
        var vl = conArmado ? Varilla((string)fila[10]!) : null;
        var estribo = conArmado ? Varilla((string)fila[13]!) : Varilla(Txt(l, "co_ve"));
        var armado = conArmado
            ? ArmadosDeColumna.Rectangular((double)fila[3]!, (double)fila[4]!, vl!, (int)(double)fila[11]! - 2, vl, (int)(double)fila[12]! - 2, vl, concreto, acero,
                (double)fila[16]!, estribo)
            : ArmadosDeColumna.Rectangular((double)fila[3]!, (double)fila[4]!, Varilla(Txt(l, "co_vesq")), (int)Num(l, "co_nx"), Varilla(Txt(l, "co_vx")),
                (int)Num(l, "co_ny"), Varilla(Txt(l, "co_vy")), concreto, acero, Num(l, "co_rec"), estribo);
        DatosDeEsbeltez Esbeltez(string e) => new()
        {
            Restringida = Si("co_res" + e),
            FactorK = Num(l, "co_k" + e),
            Fas = Num(l, "co_fas" + e) > 0 ? Num(l, "co_fas" + e) : null,
            SegundoOrden = Si("co_so2"),
            CargasEntreApoyos = Si("co_cea"),
            BetaDs = Num(l, "co_bds"),
        };
        var t = new RefuerzoTransversal
        {
            Estribo = estribo,
            Grapa = conArmado ? estribo : Varilla(Txt(l, "co_vg")),
            GrapasParalelasAX = conArmado ? (int)(double)fila[14]! - 2 : (int)Num(l, "co_gx"),
            GrapasParalelasAY = conArmado ? (int)(double)fila[15]! - 2 : (int)Num(l, "co_gy"),
            SeparacionConfinada = Num(l, "co_so"),
            SeparacionCentral = Num(l, "co_s"),
            LongitudConfinada = Num(l, "co_lo"),
            SeparacionEnNudo = Num(l, "co_snu"),
            SeparacionEnTraslape = Num(l, "co_stra"),
        };
        var col = new ColumnaDeConcreto
        {
            Armado = armado,
            Ductilidad = Txt(l, "co_duc") switch { "ALTA" => Ductilidad.Alta, "MEDIA" => Ductilidad.Media, _ => Ductilidad.Baja },
            AlturaLibre = 100 * (double)fila[6]!,
            PlantaBaja = (string)fila[8]! == "SI",
            Grupo = Txt(l, "co_grupo") switch { "A" => GrupoDeEstructura.A, "B1" => GrupoDeEstructura.B1, _ => GrupoDeEstructura.B2 },
            TercioInferior = (string)fila[9]! == "SI",
            SistemaDual = Si("co_dual"),
            ApoyaElementosDiscontinuos = Si("co_disc"),
            TamanoAgregado = Num(l, "co_tma"),
            EsbeltezEnX = Esbeltez("x"),
            EsbeltezEnY = Esbeltez("y"),
            Combinaciones = demandas.Select(d => new CombinacionDeColumna
            {
                Nombre = d.Nombre, ConSismo = d.Sismo, Pu = 1000 * d.Pu,
                MuxInferior = 1e5 * d.MxI, MuxSuperior = 1e5 * d.MxS, MuyInferior = 1e5 * d.MyI, MuySuperior = 1e5 * d.MyS,
                MuxInferiorLateral = 1e5 * d.MxI, MuxSuperiorLateral = 1e5 * d.MxS, MuyInferiorLateral = 1e5 * d.MyI, MuySuperiorLateral = 1e5 * d.MyS,
                Vux = 1000 * d.Vx, Vuy = 1000 * d.Vy,
            }).ToList(),
            CortanteMaximoPorVigasX = Num(l, "co_vvx") > 0 ? 1000 * Num(l, "co_vvx") : null,
            CortanteMaximoPorVigasY = Num(l, "co_vvy") > 0 ? 1000 * Num(l, "co_vvy") : null,
            NudoConfinadoPorVigas = Si("co_nuc"),
            Criterio = CriterioBiaxial.Bresler,
        };
        return RevisionDeColumnas.Revisar(col, t);
    }

    /// <summary>La mayor V/VR de una dirección en el motor: la fuerza de diseño contra la resistencia en lo y fuera de lo.</summary>
    private static double VSobreVr(CortanteDeColumna? c) => c is null ? 0 : Math.Max(c.VDiseno / c.VREnLo, c.VDiseno / c.VRFuera);

    private static Dictionary<(int Fila, int Columna), object?> Hoja(LibroCalculo c, string hoja, int filas, int columnas) =>
        c.Valores(hoja, new RangoCeldas(1, 1, filas, columnas));

    private static bool TieneMacros(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        return z.GetEntry("xl/vbaProject.bin") is not null;
    }

    private static string Libro_xml(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open());
        return s.ReadToEnd();
    }

    /// <summary>
    /// Compara el resumen que escribió CALCULAR (AG:AO, y W:AE que lo muestra) de cada renglón con el de COLUMNA a mano y con el motor.
    /// Devuelve los que no cumplen.
    /// </summary>
    private static List<string> Comparar(LibroCalculo calc, string plantilla, string salida, IReadOnlyList<Col> orden, string[] lista, int extra, string que)
    {
        // V/VR: con todas las demandas en un cálculo, la de la hoja es la del motor (1e-6). En tandas, el Mpr máximo del intervalo de Pu
        // con sismo (8.4.6.1.1) sale de las Pu de las combinaciones de cada tanda y de los vértices del diagrama, y el motor lo busca en
        // todo el intervalo: difieren en diezmilésimas (se pide 0.1 %).
        var tolV = extra > 0 ? 1e-3 : 1e-6;
        var plant = LibroCalculo.Abrir(plantilla);
        var sismo = new[] { EnvX, EnvY }.Concat(Enumerable.Range(1, extra).Select(k => $"ENV{k}")).ToHashSet();
        var diferentes = new List<string>();
        var conElMotor = new List<string>();
        var noCumplen = new List<string>();
        var peorDc = 0.0;

        for (var i = 0; i < orden.Count; i++)
        {
            var c = orden[i];
            var fila = Enumerable.Range(2, NDat).Select(k => calc.Valor("ETABS", Fila0 + i, k)).ToArray();
            var d = DemandasDelMotor(Barra(c, FuerzasEsperadas(c, lista, extra)), lista, sismo);
            var esperado = AMano(plantilla, salida, fila, TandasDe(d));
            var crudo = Enumerable.Range(ColCrudo, NRes).Select(k => calc.Valor("ETABS", Fila0 + i, k)).ToArray();
            var visto = Enumerable.Range(ColRes, NRes).Select(k => calc.Valor("ETABS", Fila0 + i, k)).ToArray();

            for (var j = 0; j < NRes; j++)
            {
                if (!Igual(crudo[j], esperado[j]) || !Igual(visto[j], crudo[j] ?? string.Empty))
                {
                    diferentes.Add($"{LibroConFormato.NombreColumna(ColCrudo + j)}{Fila0 + i}: «{T(crudo[j])}» (en {LibroConFormato.NombreColumna(ColRes + j)} «{T(visto[j])}») y a mano «{T(esperado[j])}»");
                }
            }

            if (T(crudo[0]) == "NO CUMPLE")
            {
                noCumplen.Add($"{c.Etiqueta} ({c.Piso})");
            }

            // El motor: estado, la mayor D/C de flexocompresión (los diagramas de la hoja son vértices de la poligonal del motor:
            // ≤ 0.5 %, como en tools/prueba-hojas-ntc), la mayor V/VR, la estabilidad y lo y so del confinamiento.
            var rm = Motor(plant, fila, d);
            var dcMotor = rm.RelacionDeFlexocompresion;
            var dvMotor = Math.Max(VSobreVr(rm.CortanteX), VSobreVr(rm.CortanteY));
            var inestableMotor = rm.Esbeltez.Any(e => !e.Estable) || rm.Revisiones.Any(x => x.Concepto.StartsWith("Estabilidad", StringComparison.Ordinal) && !x.Cumple);
            // Una columna inestable: la hoja da D/C = 99 y el motor infinito.
            var dif = crudo[1] is not double dcHoja ? double.PositiveInfinity : dcMotor >= 50 ? (dcHoja >= 50 ? 0 : 1) : Math.Abs(dcHoja - dcMotor) / Math.Max(1e-3, dcMotor);
            peorDc = Math.Max(peorDc, double.IsFinite(dif) ? dif : 0);
            var conf = rm.LongitudConfinadaRequerida > 0
                ? $"lo ≥ {rm.LongitudConfinadaRequerida.ToString("0", Inv)} cm, so ≤ {rm.SeparacionConfinadaMaxima.ToString("0.0", Inv)} cm"
                : $"Sin extremos confinados; s ≤ {rm.SeparacionConfinadaMaxima.ToString("0.0", Inv)} cm";

            if ((T(crudo[0]) == "CUMPLE") != rm.Cumple || dif > 5e-3 || crudo[3] is not double dvHoja || Math.Abs(dvHoja - dvMotor) > tolV * Math.Max(1, dvMotor)
                || T(crudo[5]).StartsWith("INESTABLE", StringComparison.Ordinal) != inestableMotor || T(crudo[6]) != conf)
            {
                conElMotor.Add($"{c.Etiqueta} ({c.Piso}): hoja {T(crudo[0])} D/C {T(crudo[1])} V/VR {T(crudo[3])} «{T(crudo[5])}» «{T(crudo[6])}»; motor "
                               + $"{(rm.Cumple ? "CUMPLE" : "NO CUMPLE")} D/C {dcMotor:0.######} V/VR {dvMotor:0.######} inestable {inestableMotor} «{conf}» "
                               + $"[{string.Join("; ", rm.Fallas.Select(f => f.ToString()).Take(4))}]");
            }

            if (c.Etiqueta + "|" + c.Piso is "C1|N1" or "C12|N3")
            {
                Console.WriteLine($"        {c.Etiqueta} ({c.Piso}): " + string.Join(" | ", crudo.Select(T)));
            }
        }

        Check($"{que}: el resumen de cada columna (cumple, D/C y V/VR con su combinación, esbeltez, confinamiento, la revisión que gobierna y lo que no cumple) "
              + "es el que da COLUMNA con esa columna y las demandas del motor escritas a mano, y W:AE lo muestran", diferentes.Count == 0, string.Join(" · ", diferentes.Take(4)));
        Check($"{que}: y es el del motor de columnas de CadLink (CadLink.Diseno): estado, D/C de flexocompresión (la mayor diferencia, {peorDc:P3}), V/VR, estabilidad y confinamiento",
            conElMotor.Count == 0, string.Join(" ‖ ", conElMotor.Take(3)));
        return noCumplen;
    }

    // ------------------------------------------------------------------ leer y calcular

    private static void Leer(string plantilla, string salida)
    {
        Console.WriteLine("[columnas] LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO y CALCULAR TODAS LAS COLUMNAS");
        Modelo(Columnas, Otras);
        ModeloFalsoDeFuerzas.Seleccionados.Add("MODAL");            // lo que tenía seleccionado el usuario para la salida
        var copia = Path.Combine(salida, "COLUMNAS (2).xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var columnaAntes = Hoja(calc, "COLUMNA", 400, 8);
        var combAntes = Hoja(calc, "COMBINACIONES", 60, 20);
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var macro in new[] { MacrosDeCadLink.LeerColumnas, MacrosDeCadLink.CalcularColumnas })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{macro}» completo", macros.Revisar(macro) is null, macros.Revisar(macro) ?? string.Empty);
        }

        Check("el libro no tiene macros (un .xlsx) y los módulos de CadLink están en memoria (CadLinkEtabs y CadLinkColumnas)",
            !TieneMacros(copia) && macros.Modulos.Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloColumnas })
            && ProyectoVba.Leer(copia).Modulos.Count == 0 && macros.Errores.Count == 0, string.Join(", ", macros.Modulos.Select(m => m.Nombre)) + " " + string.Join(" | ", macros.Errores));
        Check("MacrosDeCadLink.AgregaModulos dice que este .xlsx tiene macros de CadLink (la App las lee entonces)",
            MacrosDeCadLink.AgregaModulos(new MemoryStream(File.ReadAllBytes(copia))));

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, host, "ETABS");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"LEER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var unidades = string.Join(" ", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Distinct());
        Check("ETABS se quedó con las unidades del modelo (Ton-m) y las fuerzas de las columnas se pidieron en kgf-cm",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C),
            $"{Simulador.Unidades}; {unidades}");
        Check("y con lo que tenía seleccionado para la salida (MODAL)", ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "MODAL" }),
            string.Join(", ", ModeloFalsoDeFuerzas.Seleccionados));
        Check("el cuadro dice cuántas columnas y cuántas por sección («13 … C30X30: 1 · C45X45: 3 · C50X50: 3 · C60X40: 5 · CX: 1») y cuántos renglones de fuerzas (156)",
            aviso.StartsWith("13 columnas de concreto leídas de ETABS", StringComparison.Ordinal)
            && aviso.Contains("C30X30: 1 · C45X45: 3 · C50X50: 3 · C60X40: 5 · CX: 1", StringComparison.Ordinal)
            && aviso.Contains("Fuerzas: 156 renglones de FrameForce", StringComparison.Ordinal), aviso);
        Check("y de dónde sale el armado: el de ETABS en las secciones para revisar; el de COLUMNA en las demás, con el porqué",
            aviso.Contains("Con el armado de su sección en ETABS («Reinforcement to be Checked»): C60X40: 5.", StringComparison.Ordinal)
            && aviso.Contains("Con el armado de la hoja COLUMNA: C30X30 (sin armado de columna en ETABS): 1 · C45X45 (varilla «25» que no está en la hoja (#3 a #12)): 3 · "
                              + "C50X50 (en ETABS es para diseñar): 3 · CX (sin armado de columna en ETABS): 1.", StringComparison.Ordinal), aviso);
        Check("y cuenta y nombra lo que no se leyó: sin la marca (concreto y acero), la circular, la de notas que no se leen, la inclinada y la sin fuerzas",
            aviso.Contains("2 barras verticales sin «COLUMNA DE CONCRETO» en las notas de su sección (C40X40: 1 · W14X90: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 columna circular (CIR50: 1): la hoja COLUMNA es de sección rectangular", StringComparison.Ordinal)
            && aviso.Contains("1 barra vertical cuya sección no deja leer sus notas (CSD: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 barra con la marca que no es vertical (más de 1 cm en planta): D1 (N3)", StringComparison.Ordinal)
            && aviso.Contains("1 columna sin resultados en sus dos extremos en las combinaciones: C2 (N2)", StringComparison.Ordinal), aviso);
        Check("las trabes no se mencionan; dice qué combinaciones tienen sismo y qué material no da su f'c",
            !aviso.Contains("V30X60", StringComparison.Ordinal) && !aviso.Contains("V25X50", StringComparison.Ordinal)
            && aviso.Contains("Con sismo, por su definición en ETABS: ENVOL X DIN, ENVOL Y DIN.", StringComparison.Ordinal)
            && aviso.Contains("Sin f'c en ETABS (se usa el de la hoja COLUMNA): CONCX: 1.", StringComparison.Ordinal), aviso);
        Check("«Combinaciones con sismo» quedó con las del modelo que tienen espectro", Txt(calc, "co_etsis") == "ENVOL X DIN, ENVOL Y DIN", Txt(calc, "co_etsis"));

        // Los renglones: en orden de piso (de arriba hacia abajo) y de etiqueta, y cada uno con lo esperado.
        var leidos = Enumerable.Range(0, Orden.Length + 2).Select(i => T(calc.Valor("ETABS", Fila0 + i, 2)) + "|" + T(calc.Valor("ETABS", Fila0 + i, 3))).ToList();
        Check($"el orden: N3 C1, C10, C12; N2 C1, C3, C9, C10, C11; N1 C1, C2, C3, C4, C10 ({string.Join(" ", leidos.Take(Orden.Length))})",
            leidos.Take(Orden.Length).SequenceEqual(Orden) && leidos.Skip(Orden.Length).All(x => x == "|"), string.Join(" ", leidos));
        var orden = Orden.Select(o => Columnas.First(x => x.Etiqueta + "|" + x.Piso == o)).ToList();
        var malos = new List<string>();

        for (var i = 0; i < orden.Count; i++)
        {
            var e = Esperado(orden[i], Lista);

            for (var j = 0; j < NDat; j++)
            {
                if (!Igual(calc.Valor("ETABS", Fila0 + i, 2 + j), e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{Fila0 + i}: {T(calc.Valor("ETABS", Fila0 + i, 2 + j))} (se esperaba {T(e[j])})");
                }
            }
        }

        Check("cada renglón trae etiqueta, piso, sección, b = t3 y h = t2, L, H (L menos la trabe más peraltada de arriba), f'c (vacío sin f'c), planta baja, "
              + "tercio inferior, el armado de ETABS (vacío si no es para revisar) y los mayores Pu, Mux y Muy, como salen del modelo", malos.Count == 0, string.Join(" · ", malos.Take(8)));
        Check("planta baja: las de la base y la que arranca en un apoyo de un piso de arriba (C11, N2); no las que tienen columna abajo ni las que arrancan "
              + "sobre una trabe (C9) o en el aire (C12)",
            T(calc.Valor("ETABS", FilaDe("C11|N2"), 10)) == "SI" && T(calc.Valor("ETABS", FilaDe("C9|N2"), 10)) == "NO" && T(calc.Valor("ETABS", FilaDe("C1|N2"), 10)) == "NO"
            && T(calc.Valor("ETABS", FilaDe("C12|N3"), 10)) == "NO" && Orden.Where(o => o.EndsWith("N1", StringComparison.Ordinal)).All(o => T(calc.Valor("ETABS", FilaDe(o), 10)) == "SI"));

        var fz = new List<string>();
        var k = 0;

        foreach (var c in orden)
        {
            foreach (var e in FuerzasEsperadas(c, Lista))
            {
                for (var j = 0; j < 11; j++)
                {
                    if (!Igual(calc.Valor("_FUERZAS", 5 + k, 2 + j), e[j]))
                    {
                        fz.Add($"{LibroConFormato.NombreColumna(2 + j)}{5 + k}: {T(calc.Valor("_FUERZAS", 5 + k, 2 + j))} (se esperaba {T(e[j])})");
                    }
                }

                k++;
            }
        }

        Check($"_FUERZAS: {k} renglones, los de FrameForce en los dos extremos (P, V2, V3, T, M2 y M3 en t y t·m), por combinación de la lista, abajo (el de menor "
              + "cota, también en la dibujada al revés) y luego arriba, con su paso en las envolventes", fz.Count == 0 && calc.Valor("_FUERZAS", 5 + k, 2) is null, string.Join(" · ", fz.Take(6)));
        Check("la combinación que no está en la lista (CM+CV, diez veces mayor) no se leyó, ni la estación de en medio",
            Enumerable.Range(0, k).All(i => T(calc.Valor("_FUERZAS", 5 + i, 4)) != Servicio) && k == 12 * orden.Count);

        // CALCULAR TODAS LAS COLUMNAS
        var r2 = macros.Correr(MacrosDeCadLink.CalcularColumnas, calc, fmt, copia, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"CALCULAR terminó ({r2.Estado}, {r2.Pasos} instrucciones, {r2.Tiempo.TotalSeconds:0.00} s)", r2.Estado == EstadoMacro.Terminada,
            $"{r2.Mensaje} en {r2.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var columnaDespues = Hoja(calc, "COLUMNA", 400, 8);
        var combDespues = Hoja(calc, "COMBINACIONES", 60, 20);
        var cambiadas = columnaAntes.Keys.Union(columnaDespues.Keys).Where(x => !Igual(columnaAntes.GetValueOrDefault(x), columnaDespues.GetValueOrDefault(x)))
            .Select(x => "COLUMNA!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila)
            .Concat(combAntes.Keys.Union(combDespues.Keys).Where(x => !Igual(combAntes.GetValueOrDefault(x), combDespues.GetValueOrDefault(x)))
                .Select(x => "COMBINACIONES!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila))
            .ToList();
        Check("COLUMNA y COMBINACIONES quedaron como estaban antes de calcular (todas sus celdas)", cambiadas.Count == 0, string.Join(", ", cambiadas.Take(8)));

        var noCumplen = Comparar(calc, plantilla, salida, orden, Lista, 0, "13 columnas");
        var cumplen = orden.Count - noCumplen.Count;
        Check($"el cuadro dice cuántas cumplen y cuáles no ({cumplen} y {noCumplen.Count})",
            cuadro.StartsWith("13 columnas calculadas con la hoja COLUMNA", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {(cumplen == 1 ? "cumple" : "cumplen")} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal)), cuadro);
        Check("hay columnas que cumplen y columnas que no (la prueba distingue)", noCumplen.Count is > 0 and < 13, string.Join(", ", noCumplen));
        Check("la columna esbelta de doble altura (C12, H = 6 m) sale inestable, y las demás estables",
            T(calc.Valor("ETABS", FilaDe("C12|N3"), ColCrudo + 5)).StartsWith("INESTABLE: Pu/0.75Pc = ", StringComparison.Ordinal)
            && Orden.Where(o => o != "C12|N3").All(o => T(calc.Valor("ETABS", FilaDe(o), ColCrudo + 5)).StartsWith("Estable", StringComparison.Ordinal)),
            string.Join(" | ", Orden.Select(o => T(calc.Valor("ETABS", FilaDe(o), ColCrudo + 5)))));
        var dcConEtabs = calc.Valor("ETABS", Fila0, ColCrudo + 1);

        // Guardado y vuelto a abrir: sigue sin macros, con las columnas, sus fuerzas, su resumen y el área de impresión hasta la
        // última columna.
        calc.Guardar(copia);
        var vuelto = LibroCalculo.Abrir(copia);
        var xml = Libro_xml(copia);
        Check("guardado (lo que sale con «Exportar a Excel»): sin macros, con las columnas, el resumen, las fuerzas y «Combinaciones con sismo»",
            !TieneMacros(copia) && T(vuelto.Valor("ETABS", Fila0, 2)) == "C1" && T(vuelto.Valor("ETABS", Fila0 + 12, 2)) == "C10" && T(vuelto.Valor("ETABS", Fila0, ColRes)) is "CUMPLE" or "NO CUMPLE"
            && T(vuelto.Valor("ETABS", Fila0, ColCrudo)) == T(vuelto.Valor("ETABS", Fila0, ColRes)) && T(vuelto.Valor("_FUERZAS", 5, 4)) == EnvX && Txt(vuelto, "co_etsis") == "ENVOL X DIN, ENVOL Y DIN");
        Check("y el área de impresión de la hoja ETABS llega a la última columna (A1:AE27)",
            Regex.IsMatch(xml, "<definedName name=\"_xlnm.Print_Area\" localSheetId=\"4\">(?:'|&apos;|&#39;)?ETABS(?:'|&apos;|&#39;)?!\\$A\\$1:\\$AE\\$27</definedName>"),
            Regex.Match(xml, "_xlnm.Print_Area\" localSheetId=\"4\">[^<]*").Value);
        var fv = LibroConFormato.Abrir(copia);
        Check("las hojas visibles siguen siendo COLUMNA, COMBINACIONES, DIAGRAMA, NUDO y ETABS; _FUERZAS va oculta",
            fv.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "COLUMNA", "COMBINACIONES", "DIAGRAMA", "NUDO", "ETABS" })
            && fv.Hojas.Any(h => h.Nombre == "_FUERZAS" && h.Oculta));

        // La hoja como app, como la pinta la App después de la macro: una tabla con un renglón por columna; b, h, H, f'c y lo demás en
        // verde son datos y el resultado sale en verde o en rojo.
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault("ETABS");
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(copia), "ETABS", "COLUMNAS (2).xlsx", botones);
        var tabla = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault();
        var resultados = tabla?.Filas.Select(f => f.OfType<CampoApp>().FirstOrDefault(c => c.Columna == ColRes)).ToList();
        Check($"la hoja ETABS como app: una tabla de 13 renglones con su encabezado ({tabla?.Filas.Count} renglones, {tabla?.Encabezados.Count} columnas)",
            tabla is not null && tabla.Filas.Count == 13 && tabla.Encabezados.Count >= 28 && tabla.Encabezados.Contains("b (cm)") && tabla.Encabezados.Contains("Resultado"));
        Check("en cada renglón b, h, H, la planta baja y el tercio inferior son datos (y el armado, si lo trae) y el resultado es un resultado en verde o en rojo",
            tabla is not null && tabla.Filas.All(f => new[] { 5, 6, 8, 10, 11 }.All(k => f.OfType<CampoApp>().Any(c => c.Columna == k && c.EsDato)))
            && tabla.Filas.Count(f => new[] { 12, 13, 14, 15, 16, 17, 18 }.All(k => f.OfType<CampoApp>().Any(c => c.Columna == k && c.EsDato))) == 5
            && resultados!.All(c => c is { EsDato: false } && c.Estado is "cumple" or "no-cumple"),
            string.Join(", ", resultados?.Select(c => c is null ? "—" : $"{c.Texto}:{c.Estado}") ?? Array.Empty<string>()));
        Check("y sus dos botones de CadLink van en el apartado de la lectura", app.Botones.Count(b => MacrosDeCadLink.EsDeCadLink(b.Macro)) == 2
            && app.Bloques.First(b => b.Botones.Count > 0).Titulo == "1. LECTURA DE ETABS");

        // Un dato cambiado a mano en la hoja ETABS (el f'c de la primera, y su armado borrado: se queda el de COLUMNA) se usa al calcular.
        vuelto.Escribir("ETABS", Fila0, 9, "350", out _);

        for (var c = 12; c <= 18; c++)
        {
            vuelto.Escribir("ETABS", Fila0, c, string.Empty, out _);
        }

        var fvu = LibroConFormato.Abrir(copia);
        var mv = MacrosDelLibro.Leer(copia);
        mv.Correr(MacrosDeCadLink.CalcularColumnas, vuelto, fvu, copia, new Anfitrion(), "ETABS");
        var filaA = Enumerable.Range(2, NDat).Select(c => vuelto.Valor("ETABS", Fila0, c)).ToArray();
        var c1 = orden[0];
        var dA = DemandasDelMotor(Barra(c1, FuerzasEsperadas(c1, Lista)), Lista, new HashSet<string> { EnvX, EnvY });
        var eA = AMano(plantilla, salida, filaA, TandasDe(dA));
        Check("un dato cambiado a mano en la hoja ETABS (f'c = 350 en la primera, y su armado borrado: el de COLUMNA) se usa al calcular",
            Equals(filaA[7], 350.0) && filaA[10] is null && Enumerable.Range(0, NRes).All(j => Igual(vuelto.Valor("ETABS", Fila0, ColCrudo + j), eA[j]))
            && !Igual(vuelto.Valor("ETABS", Fila0, ColCrudo + 1), dcConEtabs),
            string.Join(" | ", Enumerable.Range(0, NRes).Select(j => $"{T(vuelto.Valor("ETABS", Fila0, ColCrudo + j))} / {T(eA[j])}")));

        // Otra vez LEER con menos columnas: borra lo leído, las fuerzas y el resumen.
        Modelo(Columnas.Take(2));
        r = macros.Correr(MacrosDeCadLink.LeerColumnas, vuelto, fv, copia, host, "ETABS");
        Check("LEER otra vez borra lo leído, las fuerzas y el resumen (2 columnas, sin resumen)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor("ETABS", Fila0 + 2, 2)).Length == 0 && vuelto.Valor("ETABS", Fila0, ColCrudo) is null
            && vuelto.Valor("ETABS", Fila0 + 3, ColCrudo) is null && T(vuelto.Valor("ETABS", Fila0, ColRes)).Length == 0 && vuelto.Valor("_FUERZAS", 5 + 24, 2) is null
            && vuelto.Valor("_FUERZAS", 5 + 23, 2) is not null, r.Estado + " " + T(vuelto.Valor("ETABS", Fila0 + 2, 2)) + " " + T(vuelto.Valor("ETABS", Fila0, ColCrudo)));
    }

    // ------------------------------------------------------------------ más de 24 demandas

    private static void MasDe24(string plantilla, string salida)
    {
        Console.WriteLine("[columnas] más demandas que renglones de COMBINACIONES: en tandas, con las de Pu extrema en cada una");
        const int extra = 4;
        var lista = Lista.Concat(Enumerable.Range(1, extra).Select(k => $"ENV{k}")).ToArray();
        var columnas = Columnas.Where(c => c.Etiqueta == "C1").ToArray();
        Modelo(columnas, extra: extra);
        var copia = Path.Combine(salida, "columnas-50.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        Escribir(calc, "co_etcombB", string.Join(", ", lista));
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, host, "ETABS");
        Check("con seis envolventes y dos de gravedad, la lectura dice que las seis tienen sismo", Txt(calc, "co_etsis") == "ENVOL X DIN, ENVOL Y DIN, ENV1, ENV2, ENV3, ENV4",
            Txt(calc, "co_etsis"));
        var r = macros.Correr(MacrosDeCadLink.CalcularColumnas, calc, fmt, copia, host, "ETABS");
        var orden = new[] { "C1|N3", "C1|N2", "C1|N1" }.Select(o => columnas.First(x => x.Etiqueta + "|" + x.Piso == o)).ToList();
        Check($"50 demandas por columna (6 envolventes por 8 esquinas y 2 de gravedad) en tandas de 24 ({r.Estado}, {r.Tiempo.TotalSeconds:0.0} s)", r.Estado == EstadoMacro.Terminada);
        Comparar(calc, plantilla, salida, orden, lista, extra, "en tandas");
    }

    // ------------------------------------------------------------------ los avisos

    private static void Avisos(string plantilla, string salida)
    {
        Console.WriteLine("[columnas] avisos: sin análisis, ETABS cerrado, sin marca, ETABS que falla, combinaciones que faltan");
        var copia = Path.Combine(salida, "columnas-avisos.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Modelo(Columnas.Take(2));
        macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, new Anfitrion(), "ETABS");
        Check("(dos columnas leídas para empezar)", T(calc.Valor("ETABS", Fila0 + 1, 2)).Length > 0);

        string Uno(Action antes)
        {
            antes();
            var h = new Anfitrion();
            macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, h, "ETABS");
            return string.Join(" | ", h.Mensajes);
        }

        bool SinCambio() => T(calc.Valor("ETABS", Fila0, 2)) == "C1" && T(calc.Valor("ETABS", Fila0 + 1, 2)) == "C10" && calc.Valor("ETABS", Fila0 + 2, 2) is null;

        var m1 = Uno(() =>
        {
            Modelo(Columnas);
            Simulador.Bloqueado = false;
        });
        Check("con el modelo sin analizar: «El modelo no tiene resultados. Corra el análisis en ETABS.» y la hoja no cambia",
            m1 == "El modelo no tiene resultados. Corra el análisis en ETABS." && SinCambio(), m1);
        var m2 = Uno(() =>
        {
            Modelo(Columnas);
            Simulador.Cerrado = true;
        });
        Check("con ETABS cerrado: «No se encontró ETABS abierto.» y la hoja no cambia", m2 == "No se encontró ETABS abierto." && SinCambio(), m2);
        var m3 = Uno(() => Modelo(Columnas.Where(c => c.Seccion == "C60X40"), notasDeC60: "COLUMNA PRINCIPAL"));
        Check("sin ninguna sección con «COLUMNA DE CONCRETO»: dice dónde se marca en ETABS, cuenta las que no la tienen y la hoja no cambia",
            m3.StartsWith("No se leyó ninguna columna", StringComparison.Ordinal)
            && m3.Contains("Define > Section Properties > Frame Sections > la sección > Modify/Show Property > Notes", StringComparison.Ordinal)
            && m3.Contains("Barras verticales sin la marca (por sección): C60X40: 5.", StringComparison.Ordinal) && SinCambio(), m3);
        var m4 = Uno(() =>
        {
            Modelo(Columnas);
            ModeloFalsoDeFuerzas.FallarGetAllFrames = true;
            ModeloFalsoDeFuerzas.Seleccionados.Add(EnvY);
        });
        Check("si ETABS falla a media lectura (GetAllFrames), lo dice, ETABS se queda con sus unidades (Ton-m) y su selección, y la hoja no cambia",
            m4.StartsWith("No se pudo leer el modelo de ETABS (error 1004: ETABS no dio la lista de frames (FrameObj.GetAllFrames))", StringComparison.Ordinal)
            && Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { EnvY }) && SinCambio(), m4);

        // El grupo A: dos de sus combinaciones no existen en el modelo; se dicen y se leen las demás.
        Modelo(Columnas.Take(2));
        Escribir(calc, "co_etgrupo", "A");
        var h5 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, h5, "ETABS");
        var m5 = h5.Mensajes.LastOrDefault() ?? string.Empty;
        Check("con el grupo A, las que no existen («1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX») se dicen y las columnas se leen con las envolventes (8 renglones cada una)",
            m5.Contains("No existen en el modelo (se omiten):", StringComparison.Ordinal) && m5.Contains("1.5 CM + 1.7 CVMAX", StringComparison.Ordinal)
            && m5.Contains("1.5 CARGA MAX", StringComparison.Ordinal) && m5.Contains("Fuerzas: 16 renglones", StringComparison.Ordinal), m5);
        Escribir(calc, "co_etgrupo", "B");

        // CALCULAR sin columnas, y con una columna sin fuerzas (una etiqueta que no está en _FUERZAS).
        var vacia = Path.Combine(salida, "columnas-vacia.xlsx");
        File.Copy(plantilla, vacia, overwrite: true);
        var cv = LibroCalculo.Abrir(vacia);
        var h6 = new Anfitrion();
        MacrosDelLibro.Leer(vacia).Correr(MacrosDeCadLink.CalcularColumnas, cv, LibroConFormato.Abrir(vacia), vacia, h6, "ETABS");
        Check("CALCULAR con la hoja vacía: «La hoja ETABS no tiene columnas. Pulse «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO».»",
            h6.Mensajes.SequenceEqual(new[] { "La hoja ETABS no tiene columnas. Pulse «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO»." }), string.Join(" | ", h6.Mensajes));
        calc.Escribir("ETABS", Fila0, 2, "C99", out _);
        var h7 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.CalcularColumnas, calc, fmt, copia, h7, "ETABS");
        var m7 = h7.Mensajes.LastOrDefault() ?? string.Empty;
        Check("una columna sin fuerzas en _FUERZAS no se calcula y se dice por qué; las demás sí",
            T(calc.Valor("ETABS", Fila0, ColCrudo)) == "NO SE CALCULÓ" && T(calc.Valor("ETABS", Fila0, ColCrudo + 8)).Contains("_FUERZAS", StringComparison.Ordinal)
            && T(calc.Valor("ETABS", Fila0 + 1, ColCrudo)) is "CUMPLE" or "NO CUMPLE" && m7.Contains("No se calcularon:", StringComparison.Ordinal) && m7.Contains("C99 (N1)", StringComparison.Ordinal), m7);

        // Una hoja ETABS que cambió (un encabezado distinto): no se escribe nada.
        calc.Escribir("ETABS", 14, 5, "b", out _);
        var h8 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, h8, "ETABS");
        Check("si la hoja ETABS no es la que conoce el módulo (un encabezado cambiado), lo dice y no lee nada",
            h8.Mensajes.SingleOrDefault()?.StartsWith("La hoja ETABS no es la que conoce CadLink: en E14 dice «b» y se esperaba «b (cm)»", StringComparison.Ordinal) == true,
            string.Join(" | ", h8.Mensajes));
    }

    // ------------------------------------------------------------------ los botones, solo en ese libro

    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[columnas] los botones de CadLink salen solo en el libro de columnas de concreto");
        var conBotones = new List<string>();

        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x).Where(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloColumnas + ".", StringComparison.Ordinal)).ToList();
            var m = MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloColumnas);

            if (b.Count > 0 || m)
            {
                conBotones.Add(Path.GetFileName(ruta));
            }
        }

        Check($"de los libros de Plantillas/Hojas, solo COLUMNAS DE CONCRETO trae los botones y el módulo de CadLinkColumnas ({string.Join(" · ", conBotones)})",
            conBotones.SequenceEqual(new[] { Libro }));
        var copia = Path.Combine(salida, "COLUMNAS (3).xlsx");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault("ETABS") ?? new List<BotonMacro>();
        Check($"en la copia con otro nombre también, en la hoja ETABS junto a la lectura ({string.Join(" · ", etabs.Select(x => $"{x.Texto} {LibroConFormato.NombreColumna(x.Columna1)}{x.Fila1}"))})",
            etabs.Count == 2 && etabs[0].Texto == "LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO" && etabs[1].Texto == "CALCULAR TODAS LAS COLUMNAS"
            && etabs.All(x => x.Fila1 == 5 && x.Columna1 > 10) && botones.Keys.All(k => k == "ETABS"));

        var f = ProyectoVba.Leer(copia);
        Check("el libro se reconoce por sus hojas y sus nombres definidos (y no es el de muros)", MacrosDeCadLink.EsLibroDeColumnas(f) && !MacrosDeCadLink.EsLibroDeMuros(f));
        f.Nombres.Remove("co_etsis");
        Check("un libro al que le falta un nombre que usa el módulo (co_etsis) no es el de columnas: ni módulos ni botones",
            !MacrosDeCadLink.EsLibroDeColumnas(f) && MacrosDeCadLink.Modulos(f).Count == 0 && MacrosDeCadLink.Botones(f, "ETABS", null).Count == 0);
        var g = ProyectoVba.Leer(copia);
        g.Hojas.Remove("_FUERZAS");
        Check("ni uno sin la hoja _FUERZAS", !MacrosDeCadLink.EsLibroDeColumnas(g));
        Check("los nombres de sus macros son de CadLink (la App no se las pide a Excel)",
            MacrosDeCadLink.EsDeCadLink(MacrosDeCadLink.LeerColumnas) && MacrosDeCadLink.EsDeCadLink("[0]!" + MacrosDeCadLink.CalcularColumnas));
    }

    // ------------------------------------------------------------------ cuarenta columnas

    private static void Cuarenta(string plantilla, string salida)
    {
        Console.WriteLine("[columnas] cuarenta columnas (cuánto tarda)");
        var cols = new List<Col>();

        for (var p = 0; p < 10; p++)
        {
            for (var q = 0; q < 4; q++)
            {
                var (piso, zb, zt) = Pisos[q % 3];
                var x = 600.0 * p;
                var y = 500.0 * (q / 3) + 2000;
                cols.Add(new Col($"K{p}-{q}", $"C{p + 1}{(q == 3 ? "B" : string.Empty)}", piso, p % 2 == 0 ? "C60X40" : "C45X45", x, y, zb, zt,
                    $"K{p}-{q}-b", $"K{p}-{q}-t", 60_000 + (8_000 * p), 800_000 + (100_000 * p), 500_000 + (50_000 * q), 6_000 + (500 * p)));
            }
        }

        Modelo(cols);
        var copia = Path.Combine(salida, "columnas-cuarenta.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr(MacrosDeCadLink.LeerColumnas, calc, fmt, copia, host, "ETABS");
        var r2 = macros.Correr(MacrosDeCadLink.CalcularColumnas, calc, fmt, copia, host, "ETABS");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        calc.Guardar(copia);
        Console.WriteLine($"        LEER {r1.Tiempo.TotalSeconds:0.00} s ({r1.Pasos} instrucciones) · CALCULAR {r2.Tiempo.TotalSeconds:0.00} s ({r2.Pasos} instrucciones, "
                          + $"{r2.Tiempo.TotalSeconds / 40:0.00} s por columna) · guardar {reloj.Elapsed.TotalSeconds:0.00} s");
        Check($"40 columnas: LEER en {r1.Tiempo.TotalSeconds:0.00} s y CALCULAR en {r2.Tiempo.TotalSeconds:0.00} s",
            r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("40 columnas de concreto leídas", StringComparison.Ordinal))
            && host.Mensajes.Any(m => m.StartsWith("40 columnas calculadas", StringComparison.Ordinal)) && r1.Tiempo.TotalSeconds < 30 && r2.Tiempo.TotalSeconds < 180,
            string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0])));
    }
}
