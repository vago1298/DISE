using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LOS BOTONES DE CADLINK DEL LIBRO ZAPATA AISLADA - NTC 2023, CONTRA EL ETABS DE PRUEBA
//
//  «LEER DE ETABS TODAS LAS ZAPATAS» y «CALCULAR TODAS LAS ZAPATAS» (los modulos CadLinkZapatas y
//  CadLinkEtabs que CadLink agrega en memoria al libro, un .xlsx sin macros: Macros/MacrosDeCadLink.cs),
//  corridos sobre una copia del libro con un modelo chico:
//    - seis columnas de concreto que arrancan en un apoyo, con «COLUMNA DE CONCRETO» en las notas de su
//      seccion (una escrita «  columna de concréto (marco 2) »): rectangulares con giro de 0, 90, 180 y
//      270 grados, una circular y dos f'c; desordenadas en el modelo (C10 antes que C1). En la hoja, a
//      una se le cambian las medidas y el armado, a otra se le pone de esquina (sus envolventes no caben
//      en los 12 renglones de COMBINACIONES: se calcula en dos tandas) y a otra se le borra el peralte
//      (se queda el de la hoja);
//    - lo que no debe salir y se cuenta: un apoyo con una columna sin la marca (un castillo), una girada
//      30 grados, una con su punto de inserción fuera del nudo, una con la marca y de otra forma, dos
//      apoyos de un muro (a uno le llega tambien una columna), uno al que llega una losa, uno sin columna
//      y uno con dos columnas; lo que se ignora: una contratrabe entre dos apoyos, los nudos de las
//      columnas de arriba y una columna que arranca en un nudo sin apoyo;
//    - reacciones en las combinaciones de la lista de la hoja (dos envolventes con dos renglones, una de
//      gravedad escrita sin espacios en el modelo y la de servicio) y en una que no esta en la lista, con
//      valores diez veces mayores, para que se note si se usara.
//  Lo esperado de cada renglon se calcula aqui de las reacciones del modelo (Esperado), no con el codigo
//  del modulo; el resumen de cada zapata, escribiendo esa zapata a mano en ZAPATA AISLADA y COMBINACIONES
//  de una copia limpia del libro (por sus nombres definidos, con LibroCalculo: AMano), y con el motor de
//  CadLink (CadLink.Diseno, Cimentacion/ZapataAislada), como lo hace tools/prueba-hojas-ntc con este libro
//  (Motor).
// ============================================================================

internal static class PruebaZapatas
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "ZAPATA AISLADA - NTC 2023.xlsx";

    // Las de la lista del grupo B de la hoja ETABS («ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX»): en el
    // modelo, la de gravedad sin espacios (se encuentra igual). La de servicio, «CM + CVMAX». CM+CV no esta en la lista.
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOL Y DIN";
    private const string Grav = "1.3CM+1.5CVMAX";
    private const string Max = "1.4 CARGA MAX";
    private const string Serv = "CM + CVMAX";
    private const string Otra = "CM+CV";

    private static readonly string[] ListaDiseno = { EnvX, EnvY, Grav, Max };

    private static readonly string[] ListaServicio = { Serv };

    /// <summary>El factor de las permanentes de cada combinación por su definición: el de CM (ENVOL X DIN por DINX).</summary>
    private static readonly Dictionary<string, double> Fc = new() { [EnvX] = 1.1, [EnvY] = 1.1, [Grav] = 1.3, [Max] = 1.4 };

    /// <summary>
    /// Una columna del modelo que arranca en un apoyo: etiqueta, nudo de abajo, dónde (cm), sección, giro de sus ejes y sus
    /// fuerzas para las reacciones: Pg (kg, compresión), Vs (kg) y Ms (kg·cm), y su punto cardinal.
    /// </summary>
    private sealed record Columna(string Etiqueta, string Nudo, double X, double Y, string Seccion, double Angulo, double Pg, double Vs, double Ms, int Cardinal = 10);

    /// <summary>Las secciones: nombre, tipo, T3, T2 (cm), material y notas.</summary>
    private static readonly (string Nombre, eFramePropType Tipo, double T3, double T2, string Material, string Notas)[] Secciones =
    {
        ("C40X60", eFramePropType.Rectangular, 60, 40, "CONC250", "COLUMNA DE CONCRETO"),
        ("C50X50", eFramePropType.Rectangular, 50, 50, "CONC300", "  columna de concréto (marco 2) "),
        ("D50", eFramePropType.Circle, 50, 0, "CONC250", "Columna de Concreto"),
        ("C30X30", eFramePropType.Rectangular, 30, 30, "CONC250", "CASTILLO"),
        ("CI40", eFramePropType.I, 40, 30, "CONC250", "COLUMNA DE CONCRETO"),
        ("CT30X60", eFramePropType.Rectangular, 60, 30, "CONC250", "CONTRATRABE DE CONCRETO"),
    };

    /// <summary>Las zapatas que deben salir, en el orden del modelo (no en el de la hoja).</summary>
    private static readonly Columna[] Zapatas =
    {
        new("C10", "10", 600, 500, "C40X60", 270, 200_000, 8_000, 2_200_000),
        new("C1", "1", 0, 0, "C40X60", 0, 120_000, 6_000, 1_500_000),
        new("C2", "2", 600, 0, "C40X60", 90, 240_000, 9_000, 2_500_000),
        new("C3", "3", 1200, 0, "D50", 0, 110_000, 5_000, 1_200_000),
        new("C4", "4", 0, 500, "C50X50", 180, 150_000, 7_000, 1_800_000),
        new("C5", "5", 1200, 500, "C40X60", 0, 50_000, 3_000, 600_000),
    };

    /// <summary>El orden de la hoja: por la elevación del apoyo y por la etiqueta (C2 antes que C10).</summary>
    private static readonly string[] Orden = { "C1", "C2", "C3", "C4", "C5", "C10" };

    /// <summary>Lo que no debe salir (se cuenta y se dice).</summary>
    private static readonly Columna[] Otras =
    {
        new("C6", "6", 1800, 0, "C30X30", 0, 80_000, 4_000, 800_000),
        new("C7", "7", 1800, 500, "C40X60", 30, 80_000, 4_000, 800_000),
        new("C8", "8", 2400, 0, "C40X60", 0, 80_000, 4_000, 800_000, Cardinal: 4),
        new("C9", "9", 2400, 500, "CI40", 0, 80_000, 4_000, 800_000),
        new("C11", "W1", 0, 1000, "C40X60", 0, 80_000, 4_000, 800_000),
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        Leer(plantilla, salida);
        Proponer(plantilla, salida);
        Avisos(plantilla, salida);
        SoloEnEseLibro(hojas, salida);
        Cuarenta(plantilla, salida);
    }

    // ------------------------------------------------------------------ el modelo

    private static (string Nombre, eFramePropType Tipo, double T3, double T2, string Material, string Notas) Seccion(string nombre) =>
        Secciones.First(s => s.Nombre == nombre);

    /// <summary>
    /// El modelo de prueba: las columnas de las zapatas y las otras, con un segundo piso encima; «extras»: el muro, la losa,
    /// el apoyo sin columna, el de dos columnas, la contratrabe y la columna sobre un nudo sin apoyo.
    /// </summary>
    private static void Modelo(IEnumerable<Columna> zapatas, IEnumerable<Columna>? otras = null, string notasC40 = "COLUMNA DE CONCRETO", bool extras = true)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeZapatas.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver

        foreach (var s in Secciones)
        {
            ModeloFalsoDeFuerzas.Secciones.Add(new ModeloFalsoDeFuerzas.SeccionFalsa(s.Nombre, s.Tipo, s.T3, s.T2, s.Material, s.Nombre == "C40X60" ? notasC40 : s.Notas));
        }

        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC300", eMatType.Concrete, 300));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MURO25", true, 25, "CONC250", "MURO DE CONCRETO"));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("LOSA10", false, 10, "CONC250", "LOSA"));

        // Los casos, sus patrones y las combinaciones: dos envolventes de espectro (una por una combinación lineal) y dos de
        // gravedad; la de servicio; CM+CV no está en la lista.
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
            (Serv, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.0), (eCNameType.LoadCase, "CVMAX", 1.0) }),
            (Otra, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CM", 1.0), (eCNameType.LoadCase, "CVMAX", 1.0) }),
        });

        foreach (var c in zapatas.Concat(otras ?? Array.Empty<Columna>()))
        {
            ColumnaConApoyo(c);
        }

        if (!extras)
        {
            return;
        }

        // El muro: un paño de MURO25 entre W1 y W2 (a W1 le llega también la columna C11, si está); los dos apoyos tienen
        // reacciones.
        ModeloFalsoDeMuros.Pano("A1", "W1", "PB", "MURO25", "M1", "None", "W1", "W2", "W2_1", "W1_1");
        Nudo("W1", 0, 1000, 0, "Base");
        Nudo("W2", 400, 1000, 0, "Base");
        Reacciones("W2", 90_000, 4_000, 800_000);

        if (!ModeloFalsoDeFuerzas.Reacciones.Any(r => r.Nudo == "W1"))
        {
            Reacciones("W1", 90_000, 4_000, 800_000);
        }

        // La losa: un paño de LOSA10 con uno de sus nudos apoyado.
        ModeloFalsoDeMuros.Pano("F1", "F1", "Base", "LOSA10", "None", "None", "L1", "L2", "L3", "L4");
        Nudo("L1", 3000, 1000, 0, "Base");
        Reacciones("L1", 30_000, 1_000, 100_000);

        // Un apoyo sin columna ni muro, y uno donde arrancan dos columnas.
        Nudo("50", 3000, 0, 0, "Base");
        Reacciones("50", 40_000, 2_000, 300_000);
        Nudo("60", 3600, 0, 0, "Base");
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("F12", "C12", "PB", "C40X60", "60", "60_1", 3600, 0, 0, 3600, 0, 300));
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("F13", "C13", "PB", "C40X60", "60", "60_2", 3600, 0, 0, 3600, 0, 150));
        Reacciones("60", 70_000, 3_000, 500_000);

        // Lo que se ignora: una contratrabe entre los apoyos 1 y 2, y una columna que arranca en un nudo sin apoyo (sobre
        // una trabe).
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("B1", "CT1", "Base", "CT30X60", "1", "2", 0, 0, 0, 600, 0, 0));
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("F20", "C20", "N1", "C40X60", "T1", "T1_1", 900, 250, 300, 900, 250, 600));
    }

    private static void Nudo(string nombre, double x, double y, double z, string piso)
    {
        ModeloFalsoDeFuerzas.Puntos[nombre] = (x, y, z);
        ModeloFalsoDeFuerzas.PisoDeNudo[nombre] = piso;
    }

    /// <summary>Una columna de dos pisos que arranca en su apoyo, con sus reacciones.</summary>
    private static void ColumnaConApoyo(Columna c)
    {
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("F" + c.Etiqueta, c.Etiqueta, "PB", c.Seccion, c.Nudo, c.Nudo + "_1", c.X, c.Y, 0, c.X, c.Y, 300,
            c.Angulo, c.Cardinal));
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("G" + c.Etiqueta, c.Etiqueta, "N1", c.Seccion, c.Nudo + "_1", c.Nudo + "_2", c.X, c.Y, 300, c.X, c.Y, 600,
            c.Angulo, c.Cardinal));
        ModeloFalsoDeFuerzas.PisoDeNudo[c.Nudo] = "Base";
        ModeloFalsoDeFuerzas.PisoDeNudo[c.Nudo + "_1"] = "PB";
        ModeloFalsoDeFuerzas.PisoDeNudo[c.Nudo + "_2"] = "N1";
        ModeloFalsoDeZapatas.Etiquetas[c.Nudo] = "P" + c.Nudo;
        Reacciones(c.Nudo, c.Pg, c.Vs, c.Ms);
    }

    private static void Reacciones(string nudo, double pg, double vs, double ms)
    {
        foreach (var r in Renglones(pg, vs, ms))
        {
            ModeloFalsoDeFuerzas.Reacciones.Add(new ModeloFalsoDeFuerzas.Reaccion(nudo, r.Combo, r.Paso, r.F1, r.F2, r.F3, r.M1, r.M2, r.M3));
        }
    }

    /// <summary>
    /// Las reacciones de un apoyo como las da JointReact (kg y kg·cm, la fuerza del apoyo sobre la estructura: F3 positiva
    /// hacia arriba con la columna en compresión), en el orden de ETABS: las de gravedad con un renglón, cada envolvente con
    /// dos (el máximo y el mínimo de cada componente, de distinto tamaño para que se note cuál se toma), la de servicio y una
    /// que no está en la lista.
    /// </summary>
    private static IEnumerable<(string Combo, string Paso, double F1, double F2, double F3, double M1, double M2, double M3)> Renglones(double pg, double vs, double ms)
    {
        yield return (Grav, string.Empty, 0.02 * vs, -0.015 * vs, pg, 0.03 * ms, -0.025 * ms, 1_000);
        yield return (Max, string.Empty, 0.025 * vs, -0.02 * vs, 1.06 * pg, 0.035 * ms, -0.03 * ms, 1_200);
        yield return (EnvX, "Max", vs, 0.24 * vs, 0.97 * pg, 0.24 * ms, 0.95 * ms, 5_000);
        yield return (EnvX, "Min", -0.9 * vs, -0.25 * vs, 0.70 * pg, -0.22 * ms, -ms, -5_000);
        yield return (EnvY, "Max", 0.3 * vs, 0.95 * vs, 0.95 * pg, 0.9 * ms, 0.28 * ms, 4_000);
        yield return (EnvY, "Min", -0.32 * vs, -vs, 0.72 * pg, -ms, -0.3 * ms, -4_000);
        yield return (Serv, string.Empty, 0.01 * vs, 0.0, 0.75 * pg, 0.02 * ms, -0.015 * ms, 600);
        yield return (Otra, string.Empty, 10 * vs, 10 * vs, 10 * pg, 10 * ms, 10 * ms, 0);
    }

    // ------------------------------------------------------------------ lo esperado, de las reacciones

    private static double R3(double x) => Math.Round(x, 3);

    /// <summary>Los renglones de _FUERZAS de un apoyo: las de diseño y luego la de servicio, en t y t·m a tres decimales.</summary>
    private static List<object?[]> FuerzasEsperadas(Columna c)
    {
        var res = new List<object?[]>();
        var todos = Renglones(c.Pg, c.Vs, c.Ms).ToList();

        foreach (var (lista, tipo) in new[] { (ListaDiseno, "diseño"), (ListaServicio, "servicio") })
        {
            foreach (var combo in lista)
            {
                var rs = todos.Where(r => r.Combo == combo).ToList();

                for (var i = 0; i < rs.Count; i++)
                {
                    var r = rs[i];
                    res.Add(new object?[] { c.Nudo, combo, tipo, rs.Count > 1 ? i + 1.0 : null,
                        R3(r.F1 / 1000), R3(r.F2 / 1000), R3(r.F3 / 1000), R3(r.M1 / 100000), R3(r.M2 / 100000), R3(r.M3 / 100000) });
                }
            }
        }

        return res;
    }

    /// <summary>El renglón de la hoja ETABS de una zapata (B a T), con la posición, las medidas y el armado de la plantilla.</summary>
    private static object?[] Esperado(Columna c, LibroCalculo plantilla)
    {
        var s = Seccion(c.Seccion);
        var circular = s.Tipo == eFramePropType.Circle;
        var a = c.Angulo % 180;
        var (cx, cy) = circular ? (s.T3, s.T3) : Math.Abs(a - 90) < 1 ? (s.T2, s.T3) : (s.T3, s.T2);
        var fc = s.Material == "CONC300" ? 300.0 : 250.0;
        var pu = FuerzasEsperadas(c).Where(x => (string)x[2]! == "diseño").Max(x => (double)x[6]!);
        return new object?[]
        {
            "Z-" + c.Etiqueta, c.Etiqueta, c.Nudo, "Base", c.X / 100, c.Y / 100, circular ? "CIRCULAR" : "RECTANGULAR", cx, cy, fc,
            Valor(plantilla, "za_pos"), Valor(plantilla, "za_B"), Valor(plantilla, "za_L"), Valor(plantilla, "za_h"), Valor(plantilla, "za_nbx"),
            Valor(plantilla, "za_sx"), Valor(plantilla, "za_nby"), Valor(plantilla, "za_sy"), pu,
        };
    }

    /// <summary>Una demanda como se escribe en COMBINACIONES (t y t·m).</summary>
    private sealed record Demanda(string Nombre, bool Sismo, double FC, double P, double Mx, double My, double Vx, double Vy);

    /// <summary>
    /// Las demandas de un apoyo, de sus reacciones: cada combinación de la lista en su orden; una con un renglón tal cual
    /// (P = F3, Mx = M1, My = −M2, Vx = −F1, Vy = −F2); una con dos, como la de mayor y la de menor P con los mayores |M1|,
    /// |M2|, |F1| y |F2|, y con los dos signos en la dirección en que la columna no está centrada.
    /// </summary>
    private static (List<Demanda> D, List<Demanda> S) Demandas(Columna c, bool cenX, bool cenY)
    {
        var f = FuerzasEsperadas(c);
        var d = new List<Demanda>();
        var s = new List<Demanda>();

        foreach (var (lista, tipo, destino) in new[] { (ListaDiseno, "diseño", d), (ListaServicio, "servicio", s) })
        {
            foreach (var combo in lista)
            {
                var rs = f.Where(x => (string)x[1]! == combo && (string)x[2]! == tipo).ToList();
                var sismo = combo is EnvX or EnvY;
                var fc = Fc.GetValueOrDefault(combo, 1.0);
                double V(int i) => (double)rs[0][i]!;

                if (rs.Count == 1)
                {
                    destino.Add(new Demanda(combo, sismo, fc, V(6), V(7), -V(8), -V(4), -V(5)));
                    continue;
                }

                double Mx(int i) => rs.Max(x => Math.Abs((double)x[i]!));
                var (pmax, pmin) = (rs.Max(x => (double)x[6]!), rs.Min(x => (double)x[6]!));

                foreach (var (p, nombreP) in new[] { (pmax, "Pmáx"), (pmin, "Pmín") }.Take(Math.Abs(pmax - pmin) < 0.0005 ? 1 : 2))
                {
                    foreach (var sy in cenY ? new[] { 1 } : new[] { 1, -1 })
                    {
                        foreach (var sx in cenX ? new[] { 1 } : new[] { 1, -1 })
                        {
                            var nombre = combo + " (" + nombreP + (cenY ? string.Empty : sy > 0 ? ", +Mx" : ", −Mx") + (cenX ? string.Empty : sx > 0 ? ", +My" : ", −My") + ")";
                            destino.Add(new Demanda(nombre, sismo, fc, p, sy * Mx(7), sx * Mx(8), sx * Mx(4), sy * Mx(5)));
                        }
                    }
                }
            }
        }

        return (d, s);
    }

    private static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv) ?? string.Empty,
    };

    private static bool Igual(object? a, object? b) =>
        a is double x && b is double y ? Math.Abs(x - y) <= 1e-9 * Math.Max(1, Math.Abs(y)) : T(a) == T(b);

    // ------------------------------------------------------------------ el libro a mano y el motor

    private static (string Hoja, int Fila, int Columna, int Fila2) Donde(LibroCalculo l, string nombre)
    {
        var n = l.NombresDefinidosParaPrueba().First(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        var m = Regex.Match(n.Formula, @"^=?(?:'(?<h>(?:[^']|'')+)'|(?<h>[^!]+))!\$?(?<c>[A-Z]{1,3})\$?(?<f>\d+)(?::\$?[A-Z]{1,3}\$?(?<f2>\d+))?");
        var f = int.Parse(m.Groups["f"].Value, Inv);
        return (m.Groups["h"].Value.Replace("''", "'"), f, m.Groups["c"].Value.Aggregate(0, (k, ch) => (k * 26) + (ch - 'A' + 1)),
            m.Groups["f2"].Success ? int.Parse(m.Groups["f2"].Value, Inv) : f);
    }

    private static object? Valor(LibroCalculo l, string nombre, int fila = 0, int columna = 0)
    {
        var (h, f, c, _) = Donde(l, nombre);
        return l.Valor(h, f + fila, c + columna);
    }

    private static double Num(LibroCalculo l, string nombre) => Valor(l, nombre) is double d ? d : double.NaN;

    private static string Txt(LibroCalculo l, string nombre) => Convert.ToString(Valor(l, nombre), Inv) ?? string.Empty;

    private static void Escribir(LibroCalculo l, string nombre, object? valor, int fila = 0, int columna = 0)
    {
        var (h, f, c, _) = Donde(l, nombre);
        var texto = valor switch { null => string.Empty, double d => d.ToString("R", Inv), _ => Convert.ToString(valor, Inv) ?? string.Empty };

        if (!l.Escribir(h, f + fila, c + columna, texto, out var error))
        {
            throw new InvalidOperationException($"No se pudo escribir «{texto}» en {nombre}: {error}");
        }
    }

    /// <summary>Los datos de un renglón (B a T) en ZAPATA AISLADA, por su nombre; uno vacío se queda con el de la hoja.</summary>
    private static void EscribirZapata(LibroCalculo l, object?[] fila)
    {
        foreach (var (k, nombre) in new[] { (0, "za_nombre"), (6, "za_forma"), (7, "za_cx"), (8, "za_cy"), (9, "za_fcc"), (10, "za_pos"), (11, "za_B"), (12, "za_L"),
                     (13, "za_h"), (14, "za_nbx"), (15, "za_sx"), (16, "za_nby"), (17, "za_sy") })
        {
            if (fila[k] is not null && T(fila[k]).Trim().Length > 0)
            {
                Escribir(l, nombre, fila[k]);
            }
        }
    }

    /// <summary>Las demandas de una tanda en COMBINACIONES: 12 de diseño (nombre, sismo, FC, P, Mx, My, Vx, Vy y la P favorable vacía) y 6 de servicio.</summary>
    private static void EscribirCombinaciones(LibroCalculo l, IReadOnlyList<Demanda> d, IReadOnlyList<Demanda> s)
    {
        for (var i = 0; i < 12; i++)
        {
            var x = i < d.Count ? d[i] : null;
            var v = x is null ? new object?[9] : new object?[] { x.Nombre, x.Sismo ? "SI" : "NO", x.FC, x.P, x.Mx, x.My, x.Vx, x.Vy, null };

            for (var j = 0; j < 9; j++)
            {
                Escribir(l, "za_cd_nombre", v[j], i, j);
            }
        }

        for (var i = 0; i < 6; i++)
        {
            var x = i < s.Count ? s[i] : null;
            var v = x is null ? new object?[6] : new object?[] { x.Nombre, x.P, x.Mx, x.My, x.Vx, x.Vy };

            for (var j = 0; j < 6; j++)
            {
                Escribir(l, "za_cs_nombre", v[j], i, j);
            }
        }
    }

    /// <summary>La D/C de una revisión (su celda C), o −1 si no aplica (N/A en la D) o no es número; 999 como mucho.</summary>
    private static double Dc(LibroCalculo l, string nombre)
    {
        var e = Convert.ToString(Valor(l, nombre, 0, 1), Inv)?.Trim().ToUpperInvariant();
        return e == "N/A" || Valor(l, nombre) is not double v ? -1 : Math.Min(v, 999);
    }

    /// <summary>
    /// El resumen de una zapata escrita a mano en una copia limpia: sus datos en ZAPATA AISLADA por nombre y las demandas en
    /// COMBINACIONES, en tandas de 12 y 6 si no caben; de varias tandas, lo peor. Lo mismo que se escribe de AF a AN.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] fila, List<Demanda> d, List<Demanda> s, Action<LibroCalculo>? antes = null)
    {
        var copia = Path.Combine(salida, "zapatas-a-mano.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var l = LibroCalculo.Abrir(copia);
        antes?.Invoke(l);
        EscribirZapata(l, fila);
        var estado = "CUMPLE";
        var lista = new List<string>();
        double dct = -1, pz = -1, dv = -1, df = -1, gob = -1;
        object? q = null, r = null;
        var gobTxt = string.Empty;
        var tandas = Math.Max((d.Count + 11) / 12, (s.Count + 5) / 6);
        var (hg, fg1, cg, fg2) = Donde(l, "za_gob_dc");
        var (hr, fr1, cr, _) = Donde(l, "za_gob_rev");

        for (var t = 0; t < tandas; t++)
        {
            EscribirCombinaciones(l, d.Skip(12 * t).Take(12).ToList(), s.Skip(6 * t).Take(6).ToList());

            if (Txt(l, "za_estado") != "CUMPLE")
            {
                estado = "NO CUMPLE";
            }

            // Las revisiones de ZAPATA AISLADA que dicen NO CUMPLE: las fórmulas de la columna D.
            for (var f = 1; f <= 400; f++)
            {
                if (l.EsFormula("ZAPATA AISLADA", f, 4) && l.Valor("ZAPATA AISLADA", f, 4) is string x && x.Trim() == "NO CUMPLE")
                {
                    var nombre = (Convert.ToString(l.Valor("ZAPATA AISLADA", f, 2), Inv) ?? string.Empty).Trim();
                    nombre = nombre.StartsWith("Revisión: ", StringComparison.OrdinalIgnoreCase) ? nombre[10..].Trim() : nombre;
                    nombre = nombre.EndsWith('=') ? nombre[..^1].Trim() : nombre;

                    if (!lista.Contains(nombre))
                    {
                        lista.Add(nombre);
                    }
                }
            }

            var permite = Num(l, "za_permite") == 1;
            var v = Dc(l, permite ? "za_rv_cap" : "za_rv_adm");

            if (v > dct)
            {
                (dct, q, r) = (v, Valor(l, permite ? "za_cap_q" : "za_srv_qmax"), Valor(l, permite ? "za_cap_r" : "za_qa"));
            }

            pz = Math.Max(pz, Dc(l, "za_rv_pz"));
            dv = Math.Max(dv, Math.Max(Dc(l, "za_rv_vx"), Dc(l, "za_rv_vy")));
            df = Math.Max(df, Math.Max(Dc(l, "za_rv_fx"), Dc(l, "za_rv_fy")));

            for (var k = 0; k <= fg2 - fg1; k++)
            {
                if (l.Valor(hg, fg1 + k, cg) is double g && g >= 0 && g > gob)
                {
                    gob = g;
                    gobTxt = (Convert.ToString(l.Valor(hr, fr1 + k, cr), Inv) ?? string.Empty).Replace("Revisión: ", string.Empty);
                }
            }
        }

        return new object?[]
        {
            estado == "CUMPLE" && lista.Count == 0 ? "CUMPLE" : "NO CUMPLE", dct >= 0 ? q : null, dct >= 0 ? r : null, dct >= 0 ? dct : null, pz >= 0 ? pz : null,
            dv >= 0 ? dv : null, df >= 0 ? df : null,
            gob >= 0 ? "D/C = " + Math.Min(gob, 999).ToString("0.00", Inv) + " · " + gobTxt : null,
            lista.Count == 0 ? null : string.Join(" · ", lista),
        };
    }

    /// <summary>
    /// La misma zapata en el motor de CadLink (como MotorZA de tools/prueba-hojas-ntc): todo lo de la hoja ZAPATA AISLADA
    /// de la copia con el renglón ya escrito, y todas las demandas en una sola corrida (el motor no tiene renglones).
    /// </summary>
    private static ResultadoDeZapataAislada Motor(LibroCalculo l, List<Demanda> d, List<Demanda> s)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        var pos = Txt(l, "za_pos");
        var circular = Txt(l, "za_forma") == "CIRCULAR";
        var (cx, cy, B, L) = (Num(l, "za_cx"), circular ? Num(l, "za_cx") : Num(l, "za_cy"), Num(l, "za_B"), Num(l, "za_L"));
        var sx = pos is "LINDERO +x" or "ESQUINA +x +y" or "ESQUINA +x -y" ? 1 : pos is "LINDERO -x" or "ESQUINA -x +y" or "ESQUINA -x -y" ? -1 : 0;
        var sy = pos is "LINDERO +y" or "ESQUINA +x +y" or "ESQUINA -x +y" ? 1 : pos is "LINDERO -y" or "ESQUINA +x -y" or "ESQUINA -x -y" ? -1 : 0;
        var (xc, yc) = (sx != 0 ? sx * ((B * 50) - (cx / 2)) : Num(l, "za_x0"), sy != 0 ? sy * ((L * 50) - (cy / 2)) : Num(l, "za_y0"));
        var columna = circular ? ElementoSobreZapata.DeDiametro(cx) : ElementoSobreZapata.Rectangular(cx, cy);

        if (Math.Abs(Num(l, "za_fcc") - Num(l, "za_fc")) > 1e-9)
        {
            columna = columna with { Concreto = new MaterialConcreto(Num(l, "za_fcc")) };
        }

        var z = new ZapataAislada
        {
            Nombre = Txt(l, "za_nombre"), Lx = B * 100, Ly = L * 100, Espesor = Num(l, "za_h"), Desplante = Num(l, "za_Df") * 100, Columna = columna,
            PosicionX = xc, PosicionY = yc, BrazoDeLasFuerzas = Num(l, "za_h") + Num(l, "za_hf"), Concreto = new MaterialConcreto(Num(l, "za_fc")),
            Acero = new MaterialAcero(Num(l, "za_fy")), Recubrimiento = Num(l, "za_rec"),
        };
        VarillaCorrugada Var(string n) => CatalogoVarillas.Numero((int)Num(l, n));
        var a = new ArmadoDeZapata
        {
            InferiorX = new ParrillaDeZapata(Var("za_nbx"), Num(l, "za_sx")),
            InferiorY = new ParrillaDeZapata(Var("za_nby"), Num(l, "za_sy")),
            SuperiorX = Si("za_sup") ? new ParrillaDeZapata(Var("za_nbsx"), Num(l, "za_ssx")) : null,
            SuperiorY = Si("za_sup") ? new ParrillaDeZapata(Var("za_nbsy"), Num(l, "za_ssy")) : null,
            XEnLaCapaInferior = Txt(l, "za_capa") == "X",
            Espigas = Num(l, "za_nesp") > 0 ? new EspigasDeColumna((int)Num(l, "za_nesp"), Var("za_nbesp")) : null,
        };
        var (u, sv, t, cr) = CargasYTerreno(l, d, s);
        return RevisionDeZapataAislada.Revisar(z, a, u, t, cr, sv.Count > 0 ? sv : null);
    }

    /// <summary>Las demandas, el terreno y los criterios de la hoja ZAPATA AISLADA de la copia, para el motor (como MotorZA de tools/prueba-hojas-ntc).</summary>
    private static (List<CargaEnCimentacion> U, List<CargaEnCimentacion> S, TerrenoDeCimentacion T, CriteriosDeZapata C) CargasYTerreno(
        LibroCalculo l, List<Demanda> d, List<Demanda> s)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        var u = d.Select(k => CargaEnCimentacion.EnToneladas(k.Nombre, k.P, k.Mx, k.My, k.Vx, k.Vy) with { ConSismo = k.Sismo, FactorDePermanentes = k.FC }).ToList();
        var sv = s.Select(k => CargaEnCimentacion.EnToneladas(k.Nombre, k.P, k.Mx, k.My, k.Vx, k.Vy) with { FactorDePermanentes = 1.0 }).ToList();
        var zona = Txt(l, "za_zona") switch { "III" => ZonaGeotecnica.III, "II" => ZonaGeotecnica.II, _ => ZonaGeotecnica.I };
        var t = Txt(l, "za_terr") switch
        {
            "CAPACIDAD NETA" => TerrenoDeCimentacion.ConCapacidadNeta(Num(l, "za_qn") / 10, zona, Num(l, "za_gs") * 1000),
            "PRESIÓN ADMISIBLE" => TerrenoDeCimentacion.ConPresionAdmisible(Num(l, "za_qa") / 10, zona: zona),
            _ => TerrenoDeCimentacion.ConResistenciaDeDiseno(Num(l, "za_r") / 10, zona: zona),
        };
        var cr = new CriteriosDeZapata
        {
            PesoDelConcreto = Num(l, "za_gc") * 1000, PesoDelRelleno = Num(l, "za_gr") * 1000, CargaSobreElRelleno = Num(l, "za_wp") * 1000,
            FriccionConElSuelo = Num(l, "za_mus") > 0 ? Num(l, "za_mus") : null, ModuloDelSuelo = Num(l, "za_Es") > 0 ? Num(l, "za_Es") / 10 : null,
            PoissonDelSuelo = Num(l, "za_nu"), ConstruccionColindante = Si("za_colin"), FriccionEnLaJunta = Txt(l, "za_junta") == "RUGOSA 6 mm" ? 1.0 : 0.6,
            DespreciarFactorDeTamano = Si("za_nols"), ElementoAislado = Si("za_aislado"),
        };
        return (u, sv, t, cr);
    }

    /// <summary>
    /// La propuesta de DisenoDeZapataAislada.Proponer llamado desde aquí, con los datos de la hoja ZAPATA AISLADA de la copia (con el
    /// renglón ya escrito: la columna, su f'c, su posición y su varilla) y todas las demandas: lo que la hoja tiene para todas sus
    /// zapatas se le fija (la capa de abajo, su parrilla superior o ninguna, sus espigas) y la varilla de cada dirección es la del
    /// renglón. Lo mismo que debe pedir «PROPONER LAS ZAPATAS».
    /// </summary>
    private static ZapataAisladaPropuesta ProponerDesdeAqui(LibroCalculo l, List<Demanda> d, List<Demanda> s)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        var pos = Txt(l, "za_pos");
        var circular = Txt(l, "za_forma") == "CIRCULAR";
        var columna = circular ? ElementoSobreZapata.DeDiametro(Num(l, "za_cx")) : ElementoSobreZapata.Rectangular(Num(l, "za_cx"), Num(l, "za_cy"));

        if (Math.Abs(Num(l, "za_fcc") - Num(l, "za_fc")) > 1e-9)
        {
            columna = columna with { Concreto = new MaterialConcreto(Num(l, "za_fcc")) };
        }

        VarillaCorrugada Var(string n) => CatalogoVarillas.Numero((int)Num(l, n));
        var datos = new DatosDeZapataAislada
        {
            Nombre = Txt(l, "za_nombre"), Columna = columna, Desplante = Num(l, "za_Df") * 100, AlturaDeLasFuerzas = Num(l, "za_hf"),
            Concreto = new MaterialConcreto(Num(l, "za_fc")), Acero = new MaterialAcero(Num(l, "za_fy")), Recubrimiento = Num(l, "za_rec"),
            LinderoX = pos.Contains("+x", StringComparison.Ordinal) ? 1 : pos.Contains("-x", StringComparison.Ordinal) ? -1 : 0,
            LinderoY = pos.Contains("+y", StringComparison.Ordinal) ? 1 : pos.Contains("-y", StringComparison.Ordinal) ? -1 : 0,
            Espigas = Num(l, "za_nesp") > 0 ? new EspigasDeColumna((int)Num(l, "za_nesp"), Var("za_nbesp")) : null,
            VarillaEnX = Var("za_nbx"), VarillaEnY = Var("za_nby"), XEnLaCapaInferior = Txt(l, "za_capa") == "X", ParrillaSuperiorFija = true,
            SuperiorX = Si("za_sup") ? new ParrillaDeZapata(Var("za_nbsx"), Num(l, "za_ssx")) : null,
            SuperiorY = Si("za_sup") ? new ParrillaDeZapata(Var("za_nbsy"), Num(l, "za_ssy")) : null,
        };
        var (u, sv, t, cr) = CargasYTerreno(l, d, s);
        return DisenoDeZapataAislada.Proponer(datos, u, t, cr, sv.Count > 0 ? sv : null);
    }

    /// <summary>B, L, h, sx y sy como los escribe CadLink en la columna oculta AO («2.3|2.5|60|15|17.5»).</summary>
    private static string Firma(params object?[] v) => string.Join("|", v.Select(x => x is double d ? Math.Round(d, 4).ToString("0.####", Inv) : T(x).Trim()));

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

    private static object?[] Renglon(LibroCalculo c, int fila, int desde, int n) => Enumerable.Range(desde, n).Select(k => c.Valor("ETABS", fila, k)).ToArray();

    /// <summary>Una copia de la plantilla como era antes de «PROPONER LAS ZAPATAS»: la hoja ETABS sin el encabezado de AO ni su ancho 0.</summary>
    private static void SinLaColumnaAO(string plantilla, string destino)
    {
        File.Copy(plantilla, destino, overwrite: true);
        using var z = ZipFile.Open(destino, ZipArchiveMode.Update);

        string Parte(string nombre)
        {
            using var r = new StreamReader(z.GetEntry(nombre)!.Open());
            return r.ReadToEnd();
        }

        var id = Regex.Match(Parte("xl/workbook.xml"), "<sheet [^>]*name=\"ETABS\"[^>]*r:id=\"([^\"]+)\"").Groups[1].Value;
        var destinoDeLaHoja = Regex.Match(Parte("xl/_rels/workbook.xml.rels"), $"<Relationship [^>]*Id=\"{id}\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
        var parte = "xl/" + destinoDeLaHoja.TrimStart('/').Replace("xl/", string.Empty);
        var xml = Regex.Replace(Regex.Replace(Parte(parte), "<col min=\"41\" max=\"41\"[^>]*/>", string.Empty), "<c r=\"AO15\"[^>]*>.*?</c>", string.Empty);
        z.GetEntry(parte)!.Delete();
        using var w = new StreamWriter(z.CreateEntry(parte).Open());
        w.Write(xml);
    }

    // ------------------------------------------------------------------ leer y calcular

    private static void Leer(string plantilla, string salida)
    {
        Console.WriteLine("[zapatas] LEER DE ETABS TODAS LAS ZAPATAS y CALCULAR TODAS LAS ZAPATAS");
        Modelo(Zapatas, Otras);
        ModeloFalsoDeFuerzas.Seleccionados.Add("MODAL");            // lo que tenía seleccionado el usuario para la salida
        var copia = Path.Combine(salida, "ZAPATA AISLADA (2).xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var plant = LibroCalculo.Abrir(plantilla);
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var macro in new[] { MacrosDeCadLink.LeerZapatas, MacrosDeCadLink.CalcularZapatas })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{macro}» completo", macros.Revisar(macro) is null, macros.Revisar(macro) ?? string.Empty);
        }

        Check("el libro no tiene macros (un .xlsx) y los módulos de CadLink están en memoria (CadLinkEtabs y CadLinkZapatas)",
            !TieneMacros(copia) && macros.Modulos.Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloZapatas })
            && ProyectoVba.Leer(copia).Modulos.Count == 0 && macros.Errores.Count == 0, string.Join(", ", macros.Modulos.Select(m => m.Nombre)) + " " + string.Join(" | ", macros.Errores));
        Check("MacrosDeCadLink.AgregaModulos dice que este .xlsx tiene macros de CadLink (la App las lee entonces)",
            MacrosDeCadLink.AgregaModulos(new MemoryStream(File.ReadAllBytes(copia))));

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, host, "ETABS");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"LEER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        Check("ETABS se quedó con las unidades del modelo (Ton-m) y con lo que tenía seleccionado para la salida (MODAL)",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "MODAL" }),
            $"{Simulador.Unidades}; {string.Join(", ", ModeloFalsoDeFuerzas.Seleccionados)}");
        Check("el cuadro dice cuántas zapatas y cuántas por sección («6 … C40X60: 4 · C50X50: 1 · D50: 1») y cuántos renglones de reacciones (42)",
            aviso.StartsWith("6 zapatas leídas de ETABS", StringComparison.Ordinal) && aviso.Contains("C40X60: 4 · C50X50: 1 · D50: 1", StringComparison.Ordinal)
            && aviso.Contains("Reacciones: 42 renglones de JointReact", StringComparison.Ordinal), aviso);
        Check("y cuenta y nombra lo que no se leyó: los dos apoyos del muro (uno con columna), el de la losa, el castillo, la de otra forma, la girada, la excéntrica, el de dos columnas y el sin columna",
            aviso.Contains("2 apoyos de muros (MURO25: 2): no son de zapata aislada, van en zapata corrida o losa de cimentación.", StringComparison.Ordinal)
            && aviso.Contains("1 apoyo al que llega una losa u otra área que no es muro (nudos L1)", StringComparison.Ordinal)
            && aviso.Contains("1 apoyo con una columna sin «COLUMNA DE CONCRETO» en las notas de su sección (C30X30: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 columna con la marca y de otra forma (CI40: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 columna girada: C7 (30°)", StringComparison.Ordinal)
            && aviso.Contains("1 columna con su punto de inserción fuera del nudo (otro punto cardinal o desplazamientos): C8.", StringComparison.Ordinal)
            && aviso.Contains("1 apoyo donde arrancan dos columnas o más (nudos 60).", StringComparison.Ordinal)
            && aviso.Contains("1 apoyo sin columna ni muro (nudos 50).", StringComparison.Ordinal), aviso);
        Check("la contratrabe, las columnas de arriba y la que arranca sobre una trabe no se mencionan; dice qué combinaciones tienen sismo y su FC",
            !aviso.Contains("CT30X60", StringComparison.Ordinal) && !aviso.Contains("C20", StringComparison.Ordinal) && !aviso.Contains("_1", StringComparison.Ordinal)
            && aviso.Contains("Con sismo, por su definición en ETABS: ENVOL X DIN, ENVOL Y DIN.", StringComparison.Ordinal)
            && aviso.Contains("Factor de las permanentes, el de la carga muerta en ETABS: ENVOL X DIN = 1.1, ENVOL Y DIN = 1.1, 1.3CM+1.5CVMAX = 1.3, 1.4 CARGA MAX = 1.4.", StringComparison.Ordinal),
            aviso);
        Check("«Combinaciones con sismo» y «FC» quedaron con lo del modelo (ENVOL X DIN por su combinación DINX; 1.4 CARGA MAX con su 1.4)",
            Txt(calc, "za_etsis") == "ENVOL X DIN, ENVOL Y DIN" && Txt(calc, "za_etfc") == "ENVOL X DIN = 1.1, ENVOL Y DIN = 1.1, 1.3CM+1.5CVMAX = 1.3, 1.4 CARGA MAX = 1.4",
            Txt(calc, "za_etsis") + " · " + Txt(calc, "za_etfc"));

        // Los renglones: en orden de etiqueta, y cada uno con lo esperado.
        var leidas = Enumerable.Range(0, 8).Select(i => T(calc.Valor("ETABS", 16 + i, 3))).ToList();
        Check($"el orden: C1, C2, C3, C4, C5, C10 ({string.Join(" ", leidas)})", leidas.Take(6).SequenceEqual(Orden) && leidas.Skip(6).All(x => x.Length == 0));
        var malos = new List<string>();

        for (var i = 0; i < Orden.Length; i++)
        {
            var e = Esperado(Zapatas.First(x => x.Etiqueta == Orden[i]), plant);

            for (var j = 0; j < 19; j++)
            {
                if (!Igual(calc.Valor("ETABS", 16 + i, 2 + j), e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{16 + i}: {T(calc.Valor("ETABS", 16 + i, 2 + j))} (se esperaba {T(e[j])})");
                }
            }
        }

        Check("cada renglón trae la zapata, la columna, el nudo, el piso, X, Y, la forma, cx y cy por el giro de sus ejes (90° y 270°: al revés), el f'c, la posición, las medidas y el armado de la hoja y la Pu máxima",
            malos.Count == 0, string.Join(" · ", malos.Take(8)));

        var fz = new List<string>();
        var k = 0;

        foreach (var etq in Orden)
        {
            foreach (var e in FuerzasEsperadas(Zapatas.First(x => x.Etiqueta == etq)))
            {
                for (var j = 0; j < 10; j++)
                {
                    if (!Igual(calc.Valor("_FUERZAS", 5 + k, 2 + j), e[j]))
                    {
                        fz.Add($"{LibroConFormato.NombreColumna(2 + j)}{5 + k}: {T(calc.Valor("_FUERZAS", 5 + k, 2 + j))} (se esperaba {T(e[j])})");
                    }
                }

                k++;
            }
        }

        Check($"_FUERZAS: {k} renglones, cada uno como lo da JointReact (F1 a M3 en t y t·m), por combinación de la lista (las de diseño y luego la de servicio), numerados en las envolventes",
            fz.Count == 0 && calc.Valor("_FUERZAS", 5 + k, 2) is null, string.Join(" · ", fz.Take(6)));
        Check("la combinación que no está en la lista (CM+CV, diez veces mayor) no se leyó",
            Enumerable.Range(0, k).All(i => T(calc.Valor("_FUERZAS", 5 + i, 3)) != Otra));

        // La convención: la que la columna le da a la zapata es lo contrario de la reacción, y con los vectores de ETABS el
        // motor la pasa a la de la hoja con CargaEnCimentacion.DesdeVectores (Mx = −MX, My = +MY): lo mismo que P = F3,
        // Mx = M1, My = −M2, Vx = −F1 y Vy = −F2 de las demandas de esta prueba.
        var c1 = Zapatas.First(x => x.Etiqueta == "C1");
        var convencion = Renglones(c1.Pg, c1.Vs, c1.Ms).Where(x => x.Combo is Grav or Max or Serv).Select(x =>
        {
            var m = CargaEnCimentacion.DesdeVectores(x.Combo, -x.F3, -x.M1, -x.M2, -x.F1, -x.F2);
            var e = Demandas(c1, true, true) is var (dd, ss) ? dd.Concat(ss).First(y => y.Nombre == x.Combo) : null;
            return Math.Abs(m.P / 1000 - e!.P) < 6e-4 && Math.Abs(m.Mx / 1e5 - e.Mx) < 6e-4 && Math.Abs(m.My / 1e5 - e.My) < 6e-4
                   && Math.Abs(m.Vx / 1000 - e.Vx) < 6e-4 && Math.Abs(m.Vy / 1000 - e.Vy) < 6e-4;
        }).ToList();
        Check("los signos: P = F3, Mx = M1, My = −M2, Vx = −F1 y Vy = −F2 son los de CargaEnCimentacion.DesdeVectores del motor con la acción de la columna (−R)",
            convencion.Count == 3 && convencion.All(x => x));

        // Lo que hace el usuario antes de calcular: a C2 le cambia las medidas y el armado, a C5 la pone de esquina, a C3 le
        // borra el peralte (se queda el de la hoja, que antes cambia a 55 cm).
        calc.Escribir("ETABS", 17, 13, "3.2", out _);
        calc.Escribir("ETABS", 17, 14, "3.4", out _);
        calc.Escribir("ETABS", 17, 15, "70", out _);
        calc.Escribir("ETABS", 17, 16, "6", out _);
        calc.Escribir("ETABS", 17, 18, "6", out _);
        calc.Escribir("ETABS", 20, 12, "ESQUINA +x +y", out _);
        calc.Escribir("ETABS", 18, 15, string.Empty, out _);
        Escribir(calc, "za_h", 55.0);
        var zapAntes = Hoja(calc, "ZAPATA AISLADA", 330, 6);
        var combAntes = Hoja(calc, "COMBINACIONES", 45, 22);

        var r2 = macros.Correr(MacrosDeCadLink.CalcularZapatas, calc, fmt, copia, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"CALCULAR terminó ({r2.Estado}, {r2.Pasos} instrucciones, {r2.Tiempo.TotalSeconds:0.00} s)", r2.Estado == EstadoMacro.Terminada,
            $"{r2.Mensaje} en {r2.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var zapDespues = Hoja(calc, "ZAPATA AISLADA", 330, 6);
        var combDespues = Hoja(calc, "COMBINACIONES", 45, 22);
        var cambiadas = zapAntes.Keys.Union(zapDespues.Keys).Where(x => !Igual(zapAntes.GetValueOrDefault(x), zapDespues.GetValueOrDefault(x)))
            .Select(x => "ZAPATA AISLADA!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila)
            .Concat(combAntes.Keys.Union(combDespues.Keys).Where(x => !Igual(combAntes.GetValueOrDefault(x), combDespues.GetValueOrDefault(x)))
                .Select(x => "COMBINACIONES!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila))
            .ToList();
        Check("ZAPATA AISLADA y COMBINACIONES quedaron como estaban antes de calcular (todas sus celdas, también h = 55)", cambiadas.Count == 0 && Num(calc, "za_h") == 55,
            string.Join(", ", cambiadas.Take(8)));

        var diferentes = new List<string>();
        var conElMotor = new List<string>();
        var noCumplen = new List<string>();
        var tandas = new List<string>();

        for (var i = 0; i < Orden.Length; i++)
        {
            var c = Zapatas.First(x => x.Etiqueta == Orden[i]);
            var fila = Renglon(calc, 16 + i, 2, 19);
            var pos = T(fila[10]);
            var (cenX, cenY) = (!pos.Contains('x'), !pos.Contains('y'));
            var (d, s) = Demandas(c, cenX, cenY);
            var esperado = AMano(plantilla, salida, fila, d, s, l => Escribir(l, "za_h", 55.0));
            var crudo = Renglon(calc, 16 + i, 32, 9);
            var visto = Renglon(calc, 16 + i, 22, 9);

            for (var j = 0; j < 9; j++)
            {
                if (!Igual(crudo[j], esperado[j]) || !Igual(visto[j], crudo[j] ?? string.Empty))
                {
                    diferentes.Add($"{c.Etiqueta} {LibroConFormato.NombreColumna(32 + j)}: «{T(crudo[j])}» (en {LibroConFormato.NombreColumna(22 + j)} «{T(visto[j])}») y a mano «{T(esperado[j])}»");
                }
            }

            if (T(crudo[0]) == "NO CUMPLE")
            {
                noCumplen.Add("Z-" + c.Etiqueta);
            }

            if (d.Count > 12)
            {
                tandas.Add($"{c.Etiqueta}: {d.Count} de diseño");
            }

            // El motor, con todas las demandas: el estado y las D/C del terreno, punzonamiento, cortante y flexión.
            var copia2 = Path.Combine(salida, "zapatas-motor.xlsx");
            File.Copy(plantilla, copia2, overwrite: true);
            var lm = LibroCalculo.Abrir(copia2);
            Escribir(lm, "za_h", 55.0);
            EscribirZapata(lm, fila);
            var rm = Motor(lm, d, s);
            var cap = rm.Revisiones.FirstOrDefault(x => x.Concepto.StartsWith("Capacidad de carga", StringComparison.Ordinal))?.Indice ?? -1;
            var pzm = rm.Punzonamiento is { } p ? p.EsfuerzoMaximo / p.Resistencia : -1;
            var vm = new[] { rm.CortanteEnX, rm.CortanteEnY }.Where(x => x is not null).Select(x => x!.Vu / x.VcR).DefaultIfEmpty(-1).Max();
            var fm = new[] { rm.FlexionEnX, rm.FlexionEnY }.Where(x => x is not null).Select(x => x!.MuInferior / x.MomentoResistente).DefaultIfEmpty(-1).Max();
            bool Cerca(object? hoja, double motor) => hoja is double h ? Math.Abs(h - motor) <= 1e-6 * Math.Max(1, Math.Abs(motor)) : motor < 0;

            if ((d.Count <= 12 && (T(crudo[0]) == "CUMPLE") != rm.Cumple) || !Cerca(crudo[3], cap) || !Cerca(crudo[4], pzm) || !Cerca(crudo[5], vm) || !Cerca(crudo[6], fm))
            {
                conElMotor.Add($"{c.Etiqueta}: hoja {T(crudo[0])} terreno {T(crudo[3])} pz {T(crudo[4])} v {T(crudo[5])} f {T(crudo[6])}; motor {(rm.Cumple ? "CUMPLE" : "NO CUMPLE")} "
                               + $"{cap:0.######} {pzm:0.######} {vm:0.######} {fm:0.######} [{string.Join("; ", rm.Fallas.Select(f => f.Concepto))}]");
            }

            Console.WriteLine($"        {c.Etiqueta} ({pos}, {d.Count} de diseño): " + string.Join(" | ", crudo.Select(T)));
        }

        Check("el resumen de cada zapata (resultado, presión y capacidad, D/C del terreno, punzonamiento, cortante y flexión, la que gobierna y lo que no cumple) es el que dan ZAPATA AISLADA y COMBINACIONES con esa zapata escrita a mano, y V:AD lo muestran",
            diferentes.Count == 0, string.Join(" · ", diferentes.Take(4)));
        Check("y es el del motor de CadLink (CadLink.Diseno, ZapataAislada) con todas las demandas: estado y D/C del terreno, punzonamiento, cortante en una dirección y flexión",
            conElMotor.Count == 0, string.Join(" ‖ ", conElMotor.Take(3)));
        Check($"la zapata de esquina (C5) lleva los dos signos de cada envolvente en x y en y: 18 demandas de diseño, en dos tandas ({string.Join(", ", tandas)})",
            tandas.SequenceEqual(new[] { "C5: 18 de diseño" }));
        var cumplen = Orden.Length - noCumplen.Count;
        Check($"el cuadro dice cuántas cumplen y cuáles no ({cumplen} y {noCumplen.Count})",
            cuadro.StartsWith("6 zapatas calculadas con las hojas ZAPATA AISLADA y COMBINACIONES", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {(cumplen == 1 ? "cumple" : "cumplen")} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal)), cuadro);
        Check("hay zapatas que cumplen y zapatas que no (la prueba distingue)", noCumplen.Count is > 0 and < 6, string.Join(", ", noCumplen));

        // Guardado y vuelto a abrir: sigue sin macros, con las zapatas, sus reacciones, su resumen y el área de impresión hasta la
        // última zapata.
        calc.Guardar(copia);
        var vuelto = LibroCalculo.Abrir(copia);
        var xml = Libro_xml(copia);
        Check("guardado (lo que sale con «Exportar a Excel»): sin macros, con las zapatas, el resumen, las reacciones, «Combinaciones con sismo» y «FC»",
            !TieneMacros(copia) && T(vuelto.Valor("ETABS", 16, 3)) == "C1" && T(vuelto.Valor("ETABS", 21, 3)) == "C10" && T(vuelto.Valor("ETABS", 16, 22)) is "CUMPLE" or "NO CUMPLE"
            && T(vuelto.Valor("ETABS", 16, 32)) == T(vuelto.Valor("ETABS", 16, 22)) && T(vuelto.Valor("_FUERZAS", 5, 3)) == EnvX && Txt(vuelto, "za_etsis") == "ENVOL X DIN, ENVOL Y DIN"
            && Txt(vuelto, "za_etfc").StartsWith("ENVOL X DIN = 1.1", StringComparison.Ordinal));
        Check("y el área de impresión de la hoja ETABS llega a la última zapata (A1:AD21)",
            Regex.IsMatch(xml, "<definedName name=\"_xlnm.Print_Area\" localSheetId=\"2\">(?:'|&apos;|&#39;)?ETABS(?:'|&apos;|&#39;)?!\\$A\\$1:\\$AD\\$21</definedName>"),
            Regex.Match(xml, "_xlnm.Print_Area\" localSheetId=\"2\">[^<]*").Value);
        var fv = LibroConFormato.Abrir(copia);
        Check("las hojas visibles siguen siendo ZAPATA AISLADA, COMBINACIONES y ETABS; _FUERZAS va oculta",
            fv.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "ZAPATA AISLADA", "COMBINACIONES", "ETABS" })
            && fv.Hojas.Any(h => h.Nombre == "_FUERZAS" && h.Oculta));

        // La hoja como app, como la pinta la App después de la macro: una tabla con un renglón por zapata; la forma, los lados, la
        // posición, las medidas y el armado son datos y el resultado sale en verde o en rojo.
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault("ETABS");
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(copia), "ETABS", "ZAPATA AISLADA (2).xlsx", botones);
        var tabla = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault();
        var resultados = tabla?.Filas.Select(f => f.OfType<CampoApp>().FirstOrDefault(c => c.Columna == 22)).ToList();
        Check($"la hoja ETABS como app: una tabla de 6 renglones con su encabezado ({tabla?.Filas.Count} renglones, {tabla?.Encabezados.Count} columnas)",
            tabla is not null && tabla.Filas.Count == 6 && tabla.Encabezados.Count >= 25 && tabla.Encabezados.Contains("Posición") && tabla.Encabezados.Contains("Resultado"));
        Check("en cada renglón la forma, cx, cy, f'c, la posición, B, L, h y el armado (H a S) son datos (en el de C3, sin h, uno menos) y el resultado es un resultado en verde o en rojo",
            tabla is not null && tabla.Filas.Select((f, i) => f.OfType<CampoApp>().Where(c => c.EsDato).Select(c => c.Columna).ToList())
                .Select((cols, i) => cols.SequenceEqual(Enumerable.Range(8, 12).Where(c => i != 2 || c != 15))).All(x => x)
            && resultados!.All(c => c is { EsDato: false } && c.Estado is "cumple" or "no-cumple"),
            string.Join(", ", resultados?.Select(c => c is null ? "—" : $"{c.Texto}:{c.Estado}") ?? Array.Empty<string>()));
        Check("y sus tres botones de CadLink (LEER, CALCULAR y PROPONER) van en el apartado de la lectura", app.Botones.Count(b => MacrosDeCadLink.EsDeCadLink(b.Macro)) == 3
            && app.Bloques.Where(b => b.Botones.Count > 0).Select(b => b.Titulo).SequenceEqual(new[] { "1. LECTURA DE ETABS" })
            && app.Bloques.First(b => b.Botones.Count > 0).Botones.Count == 3);

        // Otra vez LEER con menos zapatas: borra lo leído, las reacciones y el resumen, pero lo que el usuario escribió en las que
        // siguen (por su nudo: C2 con 3.20 × 3.40 × 70 y #6) se queda.
        Modelo(Zapatas.Take(3), extras: false);
        r = macros.Correr(MacrosDeCadLink.LeerZapatas, vuelto, fv, copia, host, "ETABS");
        var otraVez = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check("LEER otra vez borra lo leído, las reacciones y el resumen (3 zapatas, sin resumen)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor("ETABS", 19, 4)).Length == 0 && vuelto.Valor("ETABS", 16, 32) is null && vuelto.Valor("ETABS", 21, 32) is null
            && T(vuelto.Valor("ETABS", 16, 22)).Length == 0 && vuelto.Valor("_FUERZAS", 5 + 21, 2) is null && vuelto.Valor("_FUERZAS", 5 + 20, 2) is not null,
            r.Estado + " " + T(vuelto.Valor("ETABS", 19, 4)) + " " + T(vuelto.Valor("ETABS", 16, 32)) + " " + otraVez);
        Check("y el nombre, la posición, las medidas y el armado que el usuario les escribió se quedan (C2: 3.20 × 3.40 × 70 con #6), y lo dice",
            T(vuelto.Valor("ETABS", 17, 3)) == "C2" && Igual(vuelto.Valor("ETABS", 17, 13), 3.2) && Igual(vuelto.Valor("ETABS", 17, 14), 3.4) && Igual(vuelto.Valor("ETABS", 17, 15), 70.0)
            && Igual(vuelto.Valor("ETABS", 17, 16), 6.0) && Igual(vuelto.Valor("ETABS", 17, 18), 6.0) && Igual(vuelto.Valor("ETABS", 16, 13), 2.6)
            && otraVez.Contains("El nombre, la posición, las medidas y el armado de las 3 zapatas son los que ya tenía la hoja ETABS (por su nudo).", StringComparison.Ordinal),
            string.Join(" ", Renglon(vuelto, 17, 2, 19).Select(T)) + " · " + otraVez);

        // Por la otra vía (ETABS sin GetConnectivity: las áreas de cada nudo, de los nudos de todas las áreas), lo mismo.
        Modelo(Zapatas, Otras);
        ModeloFalsoDeZapatas.SinGetConnectivity = true;
        var otraVia = Path.Combine(salida, "zapatas-otra-via.xlsx");
        File.Copy(plantilla, otraVia, overwrite: true);
        var c2 = LibroCalculo.Abrir(otraVia);
        var h2 = new Anfitrion();
        var r3 = MacrosDelLibro.Leer(otraVia).Correr(MacrosDeCadLink.LeerZapatas, c2, LibroConFormato.Abrir(otraVia), otraVia, h2, "ETABS");
        var primera = LibroCalculo.Abrir(plantilla);
        var distintos = Enumerable.Range(0, 7).SelectMany(i => Enumerable.Range(2, 19).Where(cc => i < 6
                ? !Igual(c2.Valor("ETABS", 16 + i, cc), Esperado(Zapatas.First(x => x.Etiqueta == Orden[i]), primera)[cc - 2])
                : c2.Valor("ETABS", 16 + i, cc) is not null)
            .Select(cc => $"{LibroConFormato.NombreColumna(cc)}{16 + i}")).ToList();
        Check($"si ETABS no tiene GetConnectivity, las áreas de cada nudo salen de las de todo el modelo y se lee lo mismo ({r3.Estado}, {ModeloFalsoDeZapatas.LlamadasAGetConnectivity} llamada)",
            r3.Estado == EstadoMacro.Terminada && distintos.Count == 0 && ModeloFalsoDeZapatas.LlamadasAGetConnectivity == 1
            && (h2.Mensajes.LastOrDefault() ?? string.Empty).Contains("2 apoyos de muros (MURO25: 2)", StringComparison.Ordinal), string.Join(", ", distintos.Take(8)));
    }

    // ------------------------------------------------------------------ proponer

    /// <summary>
    /// «PROPONER LAS ZAPATAS» sobre las seis zapatas del modelo, después de que el usuario cambia algunos renglones: a C2 le escribe
    /// B, L y h (son suyas: no se tocan), a C4 le pone #6 (la varilla es un dato de la propuesta), a C10 le borra B, L y h (se
    /// propone), a C1 le pone #3 (con la que no hay zapata que cumpla: va la que sigue, #4, y se dice) y C3 (la circular) se queda
    /// como la leyó. Una que el motor no resuelve: C5 de esquina (con sus envolventes de sismo pide más de 1.5 veces el área de la
    /// centrada: lleva trabe de liga; una de lindero, igual: su ancho efectivo no pasa mucho del de la columna); se queda como
    /// estaba. Cada propuesta tiene que ser la de Proponer llamado desde aquí con los mismos datos, y cumplir con la hoja (el
    /// resumen, contra ZAPATA AISLADA y COMBINACIONES escritas a mano con ella).
    /// </summary>
    private static void Proponer(string plantilla, string salida)
    {
        Console.WriteLine("[zapatas] PROPONER LAS ZAPATAS: el dimensionamiento automático de CadLink en cada renglón y su cálculo con la hoja");
        Modelo(Zapatas, Otras);
        var copia = Path.Combine(salida, "zapatas-proponer.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Check("MacrosDelLibro.Revisar: CadLink corre «CadLinkZapatas.ProponerTodasLasZapatas» completo", macros.Revisar(MacrosDeCadLink.ProponerZapatas) is null,
            macros.Revisar(MacrosDeCadLink.ProponerZapatas) ?? string.Empty);
        Check("sus macros son de CadLink (la App no se las pide a Excel)", MacrosDeCadLink.EsDeCadLink(MacrosDeCadLink.ProponerZapatas));
        var host = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, host, "ETABS");
        var plant = LibroCalculo.Abrir(plantilla);
        var deLaHoja = Firma(Valor(plant, "za_B"), Valor(plant, "za_L"), Valor(plant, "za_h"), Valor(plant, "za_sx"), Valor(plant, "za_sy"));
        Check($"LEER apunta en la columna oculta AO lo que escribió de B, L, h, sx y sy en cada renglón (lo de la hoja ZAPATA AISLADA: «{deLaHoja}»)",
            T(calc.Valor("ETABS", 15, 41)) == "Medidas que escribió CadLink" && Enumerable.Range(16, 6).All(f => T(calc.Valor("ETABS", f, 41)) == deLaHoja)
            && calc.Valor("ETABS", 22, 41) is null, string.Join(" · ", Enumerable.Range(15, 8).Select(f => T(calc.Valor("ETABS", f, 41)))));

        // Lo que hace el usuario (renglones 16 a 21: C1, C2, C3, C4, C5 y C10).
        calc.Escribir("ETABS", 16, 16, "3", out _);
        calc.Escribir("ETABS", 16, 18, "3", out _);
        calc.Escribir("ETABS", 17, 13, "3.2", out _);
        calc.Escribir("ETABS", 17, 14, "3.4", out _);
        calc.Escribir("ETABS", 17, 15, "70", out _);
        calc.Escribir("ETABS", 19, 16, "6", out _);
        calc.Escribir("ETABS", 19, 18, "6", out _);
        calc.Escribir("ETABS", 20, 12, "ESQUINA +x +y", out _);

        foreach (var c in new[] { 13, 14, 15 })
        {
            calc.Escribir("ETABS", 21, c, string.Empty, out _);
        }

        var antes = Enumerable.Range(0, 6).Select(i => Renglon(calc, 16 + i, 2, 19)).ToList();
        var zapAntes = Hoja(calc, "ZAPATA AISLADA", 330, 6);
        var combAntes = Hoja(calc, "COMBINACIONES", 45, 22);
        var r = macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Console.WriteLine("        El cuadro: " + cuadro.Replace("\r\n", "\n").Replace("\n", "\n        | "));
        Check($"PROPONER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var cambiadas = zapAntes.Keys.Union(Hoja(calc, "ZAPATA AISLADA", 330, 6).Keys).Where(x => !Igual(zapAntes.GetValueOrDefault(x), calc.Valor("ZAPATA AISLADA", x.Fila, x.Columna)))
            .Select(x => "ZAPATA AISLADA!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila)
            .Concat(combAntes.Keys.Union(Hoja(calc, "COMBINACIONES", 45, 22).Keys).Where(x => !Igual(combAntes.GetValueOrDefault(x), calc.Valor("COMBINACIONES", x.Fila, x.Columna)))
                .Select(x => "COMBINACIONES!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila)).ToList();
        Check("ZAPATA AISLADA y COMBINACIONES quedaron como estaban", cambiadas.Count == 0, string.Join(", ", cambiadas.Take(8)));

        // Cada renglón: lo que se propuso contra Proponer llamado desde aquí; su resumen contra la hoja escrita a mano.
        var propuestas = new[] { "C1", "C3", "C4", "C10" };
        var malas = new List<string>();
        var sinCumplir = new List<string>();
        var volumen = 0.0;
        var volumenPropuestas = 0.0;

        for (var i = 0; i < Orden.Length; i++)
        {
            var c = Zapatas.First(x => x.Etiqueta == Orden[i]);
            var fila = Renglon(calc, 16 + i, 2, 19);
            var pos = T(fila[10]);
            var (d, s) = Demandas(c, !pos.Contains('x'), !pos.Contains('y'));
            var esperado = AMano(plantilla, salida, fila, d, s);
            var crudo = Renglon(calc, 16 + i, 32, 9);

            for (var j = 0; j < 9; j++)
            {
                if (!Igual(crudo[j], esperado[j]))
                {
                    malas.Add($"{c.Etiqueta} {LibroConFormato.NombreColumna(32 + j)}: «{T(crudo[j])}» y a mano «{T(esperado[j])}»");
                }
            }

            // El volumen con lo que usó la hoja: lo del renglón y, si falta, lo de ZAPATA AISLADA.
            double Med(int k, string nombre) => fila[k] is double x ? x : Num(plant, nombre);
            var v = Med(11, "za_B") * Med(12, "za_L") * Med(13, "za_h") / 100;
            volumen += v;

            if (!propuestas.Contains(c.Etiqueta))
            {
                // C2 (escrita a mano) y C5 (de esquina): se quedan como estaban.
                if (!fila.Select(T).SequenceEqual(antes[i].Select(T)) || T(calc.Valor("ETABS", 16 + i, 41)) != deLaHoja)
                {
                    malas.Add($"{c.Etiqueta} cambió: {string.Join(" ", fila.Select(T))} (antes {string.Join(" ", antes[i].Select(T))}; AO «{T(calc.Valor("ETABS", 16 + i, 41))}»)");
                }

                continue;
            }

            volumenPropuestas += v;

            // Proponer desde aquí, con la hoja limpia y el renglón como estaba antes de proponer (sus datos: la columna, su posición y
            // su varilla; B, L y h no cuentan).
            // Si con la varilla del renglón no hay zapata que cumpla, la que sigue en la lista de la hoja (las dos direcciones).
            var copia2 = Path.Combine(salida, "zapatas-proponer-aqui.xlsx");
            var conVarilla = antes[i].ToArray();
            ZapataAisladaPropuesta p;
            var siguen = new[] { 3.0, 4, 5, 6, 8, 10, 12 };

            while (true)
            {
                File.Copy(plantilla, copia2, overwrite: true);
                var lm = LibroCalculo.Abrir(copia2);
                EscribirZapata(lm, conVarilla);
                p = ProponerDesdeAqui(lm, d, s);

                if (p.Revision.Cumple || conVarilla[14] is not double vx || vx >= 12)
                {
                    break;
                }

                conVarilla[14] = siguen.First(n => n > vx);
                conVarilla[16] = siguen.First(n => n > (double)conVarilla[16]!);
            }

            var a = p.Armado;
            var deAqui = new object?[] { p.Zapata.Lx / 100, p.Zapata.Ly / 100, p.Zapata.Espesor, a.InferiorX.Varilla.Octavos, a.InferiorX.Separacion, a.InferiorY.Varilla.Octavos, a.InferiorY.Separacion };

            for (var k = 0; k < 7; k++)
            {
                if (!Igual(fila[11 + k], deAqui[k]))
                {
                    malas.Add($"{c.Etiqueta} {LibroConFormato.NombreColumna(13 + k)}: {T(fila[11 + k])} y Proponer {T(deAqui[k])}");
                }
            }

            if (!p.Revision.Cumple || T(crudo[0]) != "CUMPLE")
            {
                sinCumplir.Add($"{c.Etiqueta}: motor {(p.Revision.Cumple ? "CUMPLE" : "NO CUMPLE")}, hoja {T(crudo[0])} ({T(crudo[8])})");
            }

            if (T(calc.Valor("ETABS", 16 + i, 41)) != Firma(fila[11], fila[12], fila[13], fila[15], fila[17]))
            {
                malas.Add($"{c.Etiqueta} AO: «{T(calc.Valor("ETABS", 16 + i, 41))}»");
            }

            // Como en obra: B y L en pasos de 5 cm, h en pasos de 5 cm, las separaciones en pasos de 2.5 cm; la varilla, la del renglón.
            bool Paso(object? x, double factor, double paso) => x is double y && Math.Abs((y * factor / paso) - Math.Round(y * factor / paso)) < 1e-6;

            if (!Paso(fila[11], 100, 5) || !Paso(fila[12], 100, 5) || !Paso(fila[13], 1, 5) || !Paso(fila[15], 1, 2.5) || !Paso(fila[17], 1, 2.5)
                || !Igual(fila[14], conVarilla[14]) || !Igual(fila[16], conVarilla[16]))
            {
                malas.Add($"{c.Etiqueta} sin redondear o con otra varilla: {string.Join(" ", fila.Skip(11).Take(7).Select(T))}");
            }

            Console.WriteLine($"        {c.Etiqueta} ({pos}, {d.Count} de diseño): {T(fila[11])} × {T(fila[12])} m × {T(fila[13])} cm, #{T(fila[14])} @ {T(fila[15])} y #{T(fila[16])} @ {T(fila[17])} → {T(crudo[0])}");
        }

        Check("las cuatro propuestas (C1, C3 circular, C4 con #6 y C10 sin medidas) son las de DisenoDeZapataAislada.Proponer llamado desde C# con los mismos datos, y el resumen de cada renglón es el de la hoja escrita a mano",
            malas.Count == 0, string.Join(" · ", malas.Take(6)));
        Check("y las cuatro cumplen con el motor y con la hoja (CUMPLE)", sinCumplir.Count == 0, string.Join(" · ", sinCumplir));
        Check("C2 (B, L y h escritas a mano) y C5 (de esquina) se quedaron como estaban",
            !malas.Any(m => m.StartsWith("C2 cambió", StringComparison.Ordinal) || m.StartsWith("C5 cambió", StringComparison.Ordinal)));
        Check("el cuadro: cuántas propuso y cuántas cumplen con la hoja",
            cuadro.StartsWith("4 zapatas propuestas con el dimensionamiento automático de CadLink y calculadas con las hojas ZAPATA AISLADA y COMBINACIONES", StringComparison.Ordinal)
            && cuadro.Contains("4 cumplen con la hoja y 0 no.", StringComparison.Ordinal), cuadro);
        Check("C1 va con #4: con #3, la de su renglón, no había zapata que cumpliera (ni a 10 cm da el acero que hace falta), y el cuadro lo dice",
            Igual(calc.Valor("ETABS", 16, 16), 4.0) && Igual(calc.Valor("ETABS", 16, 18), 4.0)
            && cuadro.Contains("Con una varilla mayor que la del renglón:\r\n  Z-C1: #4 en x y en y (con #3 en x y en y, la del renglón, no había zapata que cumpliera)", StringComparison.Ordinal),
            cuadro);
        Check("dice cuál no se cambió por tener medidas a mano y cómo pedir que se proponga (Z-C2: B, L, h)",
            cuadro.Contains("No se cambió 1 zapata con medidas escritas a mano", StringComparison.Ordinal) && cuadro.Contains("borre su B, L y h", StringComparison.Ordinal)
            && cuadro.Contains("  Z-C2 (B, L, h): ", StringComparison.Ordinal), cuadro);
        Check("y por qué no se propuso la que el motor no resuelve: la de esquina, que lleva trabe de liga (y cómo quedó con lo suyo)",
            cuadro.Contains("No se propusieron (se quedaron como estaban y se calcularon así):\r\n  Z-C5: el dimensionamiento automático no encontró una zapata que cumpla: de esquina, con 1.5 veces el área de la centrada", StringComparison.Ordinal)
            && cuadro.Contains("lleva trabe de liga o va en una zapata combinada (como estaba: NO CUMPLE)", StringComparison.Ordinal), cuadro);
        var vol = $"Volumen de concreto de las 6 zapatas calculadas: {volumen.ToString("0.00", Inv)} m³ (las 4 propuestas: {volumenPropuestas.ToString("0.00", Inv)} m³).";
        Check($"y el volumen de concreto («{vol}»)", cuadro.Contains(vol, StringComparison.Ordinal), cuadro);

        // Otra vez, sin cambiar nada: lo mismo (las propuestas son de CadLink y se vuelven a proponer igual).
        var despues1 = Enumerable.Range(0, 6).Select(i => Renglon(calc, 16 + i, 2, 40)).ToList();
        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var otraVez = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check("otra vez sin cambiar nada: los mismos renglones y el mismo resumen",
            Enumerable.Range(0, 6).All(i => Renglon(calc, 16 + i, 2, 40).Select(T).SequenceEqual(despues1[i].Select(T)))
            && otraVez.StartsWith("4 zapatas propuestas", StringComparison.Ordinal) && !otraVez.Contains("varilla mayor", StringComparison.Ordinal), otraVez);

        // El usuario le sube el peralte a una propuesta (C3, 10 cm más): ya es suya y no se toca; las demás sí se proponen.
        var h3 = (double)calc.Valor("ETABS", 18, 15)!;
        calc.Escribir("ETABS", 18, 15, (h3 + 10).ToString(Inv), out _);
        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var conH = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"si el usuario cambia h de una propuesta (C3: {h3 + 10:0} cm), es suya: no se toca y el cuadro lo dice (Z-C3 (h))",
            Igual(calc.Valor("ETABS", 18, 15), h3 + 10) && conH.StartsWith("3 zapatas propuestas", StringComparison.Ordinal)
            && conH.Contains("No se cambiaron 2 zapatas con medidas escritas a mano", StringComparison.Ordinal) && conH.Contains("  Z-C3 (h): ", StringComparison.Ordinal), conH);

        // Volver a leer de ETABS: se quedan las medidas de cada renglón (por su nudo) y lo que CadLink había escrito; las propuestas
        // siguen siendo de CadLink y se vuelven a proponer.
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, host, "ETABS");
        var marcas = Enumerable.Range(16, 6).Select(f => T(calc.Valor("ETABS", f, 41))).ToList();
        Check("LEER otra vez se queda con lo que CadLink había escrito en AO de cada renglón (por su nudo)",
            Enumerable.Range(0, 6).All(i => marcas[i] == T(despues1[i][39])), string.Join(" · ", marcas));
        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var releido = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check("y PROPONER vuelve a proponer las de CadLink (C1, C4 y C10) y deja las del usuario (C2 y C3)",
            releido.StartsWith("3 zapatas propuestas", StringComparison.Ordinal) && releido.Contains("  Z-C2 (B, L, h): ", StringComparison.Ordinal)
            && releido.Contains("  Z-C3 (h): ", StringComparison.Ordinal), releido);

        // Para que se proponga una escrita a mano, se borran su B, L y h.
        foreach (var c in new[] { 13, 14, 15 })
        {
            calc.Escribir("ETABS", 17, c, string.Empty, out _);
        }

        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var borrada = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check("con B, L y h borradas, C2 se propone (4 propuestas, solo C3 escrita a mano)",
            borrada.StartsWith("4 zapatas propuestas", StringComparison.Ordinal) && !borrada.Contains("Z-C2 (", StringComparison.Ordinal) && calc.Valor("ETABS", 17, 13) is double
            && T(calc.Valor("ETABS", 17, 32)) == "CUMPLE", borrada);

        // Lo que el motor no resuelve y la hoja sí: la columna desplazada del centro (x0 en ZAPATA AISLADA). Las que van al centro en x
        // se quedan como estaban y se dice por qué (la de esquina, C5, no tiene x0: el motor tampoco la resuelve).
        var conX0 = Enumerable.Range(0, 6).Select(i => Renglon(calc, 16 + i, 2, 19)).ToList();
        Escribir(calc, "za_x0", 15.0);
        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var desplazada = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check("con x0 = 15 cm en ZAPATA AISLADA, las que van al centro en x no se proponen (el motor pone la columna al centro), se quedan como estaban y se dice por qué",
            desplazada.StartsWith("No se propuso ninguna zapata", StringComparison.Ordinal)
            && desplazada.Contains("  Z-C2: la hoja ZAPATA AISLADA tiene la columna desplazada del centro (x0 = 15 cm) y el dimensionamiento automático la pone al centro", StringComparison.Ordinal)
            && Enumerable.Range(0, 6).All(i => Renglon(calc, 16 + i, 2, 19).Select(T).SequenceEqual(conX0[i].Select(T))), desplazada);
        Escribir(calc, "za_x0", 0.0);

        // Guardado: sigue sin macros, con lo propuesto y la columna AO oculta.
        calc.Guardar(copia);
        var vuelto = LibroCalculo.Abrir(copia);
        var fv = LibroConFormato.Abrir(copia);
        Check("guardado: sin macros, con lo propuesto y lo que escribió CadLink en AO", !TieneMacros(copia) && Igual(vuelto.Valor("ETABS", 17, 13), calc.Valor("ETABS", 17, 13))
            && T(vuelto.Valor("ETABS", 17, 41)) == T(calc.Valor("ETABS", 17, 41)) && T(vuelto.Valor("ETABS", 17, 41)).Contains('|'));

        // Un libro de antes de este botón, sin la columna AO (su encabezado y su ancho 0): LEER se la pone, oculta, y PROPONER
        // funciona igual.
        var antiguo = Path.Combine(salida, "zapatas-antiguo.xlsx");
        SinLaColumnaAO(plantilla, antiguo);
        var fa0 = LibroConFormato.Abrir(antiguo);
        var ca = LibroCalculo.Abrir(antiguo);
        Modelo(Zapatas, Otras);
        var ma = MacrosDelLibro.Leer(antiguo);
        var ha = new Anfitrion();
        var leidoAntiguo = ma.Correr(MacrosDeCadLink.LeerZapatas, ca, fa0, antiguo, ha, "ETABS");
        var propuestoAntiguo = ma.Correr(MacrosDeCadLink.ProponerZapatas, ca, fa0, antiguo, ha, "ETABS");
        ca.Guardar(antiguo);
        var fa = LibroConFormato.Abrir(antiguo);
        Check("un libro de antes, sin la columna AO: LEER le pone su encabezado, oculta (ancho 0), y PROPONER propone",
            fa0.Hoja("ETABS")!.AnchoColumna(41) > 1 && leidoAntiguo.Estado == EstadoMacro.Terminada && propuestoAntiguo.Estado == EstadoMacro.Terminada
            && T(LibroCalculo.Abrir(antiguo).Valor("ETABS", 15, 41)) == "Medidas que escribió CadLink" && fa.Hoja("ETABS")!.AnchoColumna(41) < 0.01
            && (ha.Mensajes.LastOrDefault() ?? string.Empty).StartsWith("6 zapatas propuestas", StringComparison.Ordinal),
            $"{fa0.Hoja("ETABS")!.AnchoColumna(41)} → {fa.Hoja("ETABS")!.AnchoColumna(41)} · {propuestoAntiguo.Mensaje} · {(ha.Mensajes.LastOrDefault() ?? string.Empty).Split('\n')[0]}");

        // Un libro de otra versión al que le falta un nombre que lee el motor (za_nols): no se propone y se dice, sin detener la macro.
        var sinNombre = Path.Combine(salida, "zapatas-sin-nombre.xlsx");
        File.Copy(antiguo, sinNombre, overwrite: true);

        using (var z = ZipFile.Open(sinNombre, ZipArchiveMode.Update))
        {
            string xml;

            using (var rd = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open()))
            {
                xml = rd.ReadToEnd();
            }

            z.GetEntry("xl/workbook.xml")!.Delete();
            using var wr = new StreamWriter(z.CreateEntry("xl/workbook.xml").Open());
            wr.Write(Regex.Replace(xml, "<definedName name=\"za_nols\"[^>]*>[^<]*</definedName>", string.Empty));
        }

        var hn = new Anfitrion();
        var rn = MacrosDelLibro.Leer(sinNombre).Correr(MacrosDeCadLink.ProponerZapatas, LibroCalculo.Abrir(sinNombre), LibroConFormato.Abrir(sinNombre), sinNombre, hn, "ETABS");
        var mn = hn.Mensajes.LastOrDefault() ?? string.Empty;
        Check("un libro sin un nombre que lee el motor (za_nols): PROPONER termina, no propone y dice cuál falta",
            rn.Estado == EstadoMacro.Terminada && mn.Contains("la hoja ZAPATA AISLADA no tiene el nombre «za_nols» (es de otra versión del libro)", StringComparison.Ordinal)
            && !mn.Contains("zapatas propuestas", StringComparison.Ordinal), $"{rn.Estado} {rn.Mensaje} · {mn.Split('\n').FirstOrDefault()}");

        // La hoja como app: el tercer botón en el apartado de la lectura, y AO no sale en la tabla (va oculta, como AF a AN).
        var app = AppDeHoja.Armar(vuelto, fv, "ETABS", "zapatas-proponer.xlsx", BotonesMacro.Leer(copia).GetValueOrDefault("ETABS"));
        var tabla = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault();
        Check("como app: «PROPONER LAS ZAPATAS» está con los otros dos y la columna AO no sale en la tabla",
            app.Botones.Any(b => b.Texto == "PROPONER LAS ZAPATAS" && b.Macro == MacrosDeCadLink.ProponerZapatas)
            && tabla is not null && !tabla.Encabezados.Contains("Medidas que escribió CadLink"), string.Join(", ", tabla?.Encabezados ?? new List<string>()));
    }

    // ------------------------------------------------------------------ los avisos

    private static void Avisos(string plantilla, string salida)
    {
        Console.WriteLine("[zapatas] avisos: sin análisis, ETABS cerrado, sin marca, ETABS que falla, combinaciones que faltan, renglón sin reacciones");
        var copia = Path.Combine(salida, "zapatas-avisos.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Modelo(Zapatas.Take(2), extras: false);
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, new Anfitrion(), "ETABS");
        Check("(dos zapatas leídas para empezar)", T(calc.Valor("ETABS", 17, 3)).Length > 0);

        string Uno(Action antes)
        {
            antes();
            var h = new Anfitrion();
            macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, h, "ETABS");
            return string.Join(" | ", h.Mensajes);
        }

        bool SinCambio() => T(calc.Valor("ETABS", 16, 3)) == "C1" && T(calc.Valor("ETABS", 17, 3)) == "C10" && calc.Valor("ETABS", 18, 3) is null;

        var m1 = Uno(() =>
        {
            Modelo(Zapatas);
            Simulador.Bloqueado = false;
        });
        Check("con el modelo sin analizar: «El modelo no tiene resultados. Corra el análisis en ETABS.» y la hoja no cambia",
            m1 == "El modelo no tiene resultados. Corra el análisis en ETABS." && SinCambio(), m1);
        var m2 = Uno(() =>
        {
            Modelo(Zapatas);
            Simulador.Cerrado = true;
        });
        Check("con ETABS cerrado: «No se encontró ETABS abierto.» y la hoja no cambia", m2 == "No se encontró ETABS abierto." && SinCambio(), m2);
        var m3 = Uno(() => Modelo(Zapatas.Where(c => c.Seccion == "C40X60"), notasC40: "COLUMNA PRINCIPAL", extras: false));
        Check("sin ninguna sección con «COLUMNA DE CONCRETO»: dice dónde se marca en ETABS, cuenta las que no la tienen y la hoja no cambia",
            m3.StartsWith("No se leyó ninguna zapata", StringComparison.Ordinal)
            && m3.Contains("Define > Section Properties > Frame Sections > la sección > Modify/Show Property > Notes", StringComparison.Ordinal)
            && m3.Contains("4 apoyos con columnas sin «COLUMNA DE CONCRETO» en las notas de su sección (C40X60: 4)", StringComparison.Ordinal) && SinCambio(), m3);
        var m4 = Uno(() =>
        {
            Modelo(Zapatas);
            ModeloFalsoDeFuerzas.FallarGetAllFrames = true;
            ModeloFalsoDeFuerzas.Seleccionados.Add(EnvY);
        });
        Check("si ETABS falla a media lectura (GetAllFrames), lo dice, ETABS se queda con sus unidades (Ton-m) y su selección, y la hoja no cambia",
            m4.StartsWith("No se pudo leer el modelo de ETABS (error 1004: ETABS no dio la lista de barras (FrameObj.GetAllFrames))", StringComparison.Ordinal)
            && Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { EnvY }) && SinCambio(), m4);
        var m6 = Uno(() =>
        {
            Modelo(Zapatas);
            ModeloFalsoDeFuerzas.Reacciones.Clear();
        });
        Check("sin reacciones en las combinaciones de la lista: lo dice y la hoja no cambia",
            m6.StartsWith("No se leyó ninguna zapata", StringComparison.Ordinal) && m6.Contains("El modelo no tiene apoyos con reacciones en las combinaciones de la lista.", StringComparison.Ordinal)
            && SinCambio(), m6);

        // El grupo A: dos de sus combinaciones no existen en el modelo; se dicen y se leen las demás. Sin la de servicio, se dice
        // que no se revisan la presión de servicio ni el asentamiento.
        Modelo(Zapatas.Take(2), extras: false);
        Escribir(calc, "za_etgrupo", "A");
        Escribir(calc, "za_etserv", "SERVICIO");
        var h5 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, h5, "ETABS");
        var m5 = h5.Mensajes.LastOrDefault() ?? string.Empty;
        Check("con el grupo A, las que no existen («1.5 CM + 1.7 CVMAX», «1.5 CARGA MAX» y la de servicio «SERVICIO») se dicen y las zapatas se leen con las envolventes (4 renglones cada una)",
            m5.Contains("No existen en el modelo (se omiten):", StringComparison.Ordinal) && m5.Contains("1.5 CM + 1.7 CVMAX", StringComparison.Ordinal)
            && m5.Contains("1.5 CARGA MAX", StringComparison.Ordinal) && m5.Contains("SERVICIO", StringComparison.Ordinal)
            && m5.Contains("Reacciones: 8 renglones", StringComparison.Ordinal)
            && m5.Contains("Ninguna combinación de servicio de la lista existe en el modelo: no se revisan la presión de servicio ni el asentamiento.", StringComparison.Ordinal), m5);
        Escribir(calc, "za_etgrupo", "B");
        Escribir(calc, "za_etserv", Serv);

        // CALCULAR sin zapatas, y con una sin reacciones (su nudo cambiado a mano) y otra con una medida que no es positiva.
        var vacia = Path.Combine(salida, "zapatas-vacia.xlsx");
        File.Copy(plantilla, vacia, overwrite: true);
        var cv = LibroCalculo.Abrir(vacia);
        var h6 = new Anfitrion();
        MacrosDelLibro.Leer(vacia).Correr(MacrosDeCadLink.CalcularZapatas, cv, LibroConFormato.Abrir(vacia), vacia, h6, "ETABS");
        Check("CALCULAR con la hoja vacía: «La hoja ETABS no tiene zapatas. Pulse «LEER DE ETABS TODAS LAS ZAPATAS».»",
            h6.Mensajes.SequenceEqual(new[] { "La hoja ETABS no tiene zapatas. Pulse «LEER DE ETABS TODAS LAS ZAPATAS»." }), string.Join(" | ", h6.Mensajes));
        var h6b = new Anfitrion();
        MacrosDelLibro.Leer(vacia).Correr(MacrosDeCadLink.ProponerZapatas, cv, LibroConFormato.Abrir(vacia), vacia, h6b, "ETABS");
        Check("PROPONER con la hoja vacía, lo mismo", h6b.Mensajes.SequenceEqual(new[] { "La hoja ETABS no tiene zapatas. Pulse «LEER DE ETABS TODAS LAS ZAPATAS»." }),
            string.Join(" | ", h6b.Mensajes));
        Modelo(Zapatas.Take(3), extras: false);
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, new Anfitrion(), "ETABS");
        calc.Escribir("ETABS", 16, 4, "999", out _);
        calc.Escribir("ETABS", 17, 13, "-2", out _);
        var h7 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.CalcularZapatas, calc, fmt, copia, h7, "ETABS");
        var m7 = h7.Mensajes.LastOrDefault() ?? string.Empty;
        Check("una zapata sin reacciones en _FUERZAS y otra con B = −2 no se calculan y se dice por qué; la otra sí",
            T(calc.Valor("ETABS", 16, 32)) == "NO SE CALCULÓ" && T(calc.Valor("ETABS", 16, 40)).Contains("_FUERZAS", StringComparison.Ordinal)
            && T(calc.Valor("ETABS", 17, 32)) == "NO SE CALCULÓ" && T(calc.Valor("ETABS", 17, 40)) == "medidas que no son positivas: B"
            && T(calc.Valor("ETABS", 18, 32)) is "CUMPLE" or "NO CUMPLE" && m7.Contains("No se calcularon:", StringComparison.Ordinal) && m7.Contains("Z-C1: ", StringComparison.Ordinal),
            m7);
        var h8 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, h8, "ETABS");
        var m8 = h8.Mensajes.LastOrDefault() ?? string.Empty;
        Check("PROPONER con esos dos: no se proponen ni se calculan y se dice por qué una vez; la otra se propone",
            m8.StartsWith("1 zapata propuesta", StringComparison.Ordinal) && m8.Contains("No se calcularon:\r\n  Z-C1: no tiene reacciones en la hoja _FUERZAS", StringComparison.Ordinal)
            && m8.Contains("  Z-C2: medidas que no son positivas: B", StringComparison.Ordinal) && !m8.Contains("No se propusieron", StringComparison.Ordinal)
            && !m8.Contains("escritas a mano", StringComparison.Ordinal) && Igual(calc.Valor("ETABS", 17, 13), -2.0) && T(calc.Valor("ETABS", 18, 32)) == "CUMPLE", m8);

        // Una combinación con un caso estático cuyo patrón se llama distinto (la carga muerta en «PP»): su FC sale de los patrones
        // que carga; una cuyo caso no contesta: no se sabe, se usa el de NTC-Criterios y se dice.
        Modelo(Zapatas.Take(1), extras: false);
        ModeloFalsoDeFuerzas.Casos.AddRange(new[] { ("CMT", eLoadCaseType.LinearStatic, 4), ("RAROC", eLoadCaseType.LinearStatic, 4) });
        ModeloFalsoDeFuerzas.Patrones.Add(("PP", eLoadPatternType.Dead));
        ModeloFalsoDeMuros.CargasDeCasos["CMT"] = new() { ("Load", "PP", 1.0), ("Load", "CVMAX", 0.5) };
        ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
        {
            ("GRAV2", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CMT", 1.25) }),
            ("RARA", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "RAROC", 1.0) }),
        });

        foreach (var combo in new[] { "GRAV2", "RARA" })
        {
            ModeloFalsoDeFuerzas.Reacciones.Add(new ModeloFalsoDeFuerzas.Reaccion("10", combo, string.Empty, 100, -200, 90_000, 30_000, -20_000, 0));
        }

        Escribir(calc, "za_etcombB", "GRAV2, RARA");
        var h9 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, h9, "ETABS");
        var m9 = h9.Mensajes.LastOrDefault() ?? string.Empty;
        Check("el FC de un caso cuyo patrón de carga muerta se llama distinto sale de los que carga (GRAV2 = 1.25); el de uno que no se sabe, el de NTC-Criterios, y se dice (RARA, con sismo: 1.1)",
            Txt(calc, "za_etfc") == "GRAV2 = 1.25, RARA = 1.1" && Txt(calc, "za_etsis") == "RARA"
            && m9.Contains("No se pudo saber el de RARA (se usa el de NTC-Criterios", StringComparison.Ordinal), Txt(calc, "za_etfc") + " · " + m9);
        Escribir(calc, "za_etcombB", "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX");
    }

    // ------------------------------------------------------------------ los botones, solo en ese libro

    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[zapatas] los botones de CadLink salen solo en el libro de zapatas aisladas");
        var conBotones = new List<string>();

        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x).Where(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloZapatas + ".", StringComparison.Ordinal)).ToList();
            var m = MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloZapatas);

            if (b.Count > 0 || m)
            {
                conBotones.Add(Path.GetFileName(ruta));
            }
        }

        Check($"de los libros de Plantillas/Hojas, solo ZAPATA AISLADA trae los botones y el módulo CadLinkZapatas ({string.Join(" · ", conBotones)})",
            conBotones.SequenceEqual(new[] { Libro }));
        var copia = Path.Combine(salida, "ZAPATA AISLADA (3).xlsx");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault("ETABS") ?? new List<BotonMacro>();
        Check($"en la copia con otro nombre también, en la hoja ETABS junto a la lectura ({string.Join(" · ", etabs.Select(x => $"{x.Texto} {LibroConFormato.NombreColumna(x.Columna1)}{x.Fila1}"))})",
            etabs.Count == 3 && etabs[0].Texto == "LEER DE ETABS TODAS LAS ZAPATAS" && etabs[1].Texto == "CALCULAR TODAS LAS ZAPATAS" && etabs[2].Texto == "PROPONER LAS ZAPATAS"
            && etabs[2].Nombre == MacrosDeCadLink.ProponerZapatas && etabs.Zip(etabs.Skip(1)).All(p => p.First.Columna2 == p.Second.Columna1)
            && etabs.All(x => x.Fila1 == 5 && x.Columna1 > 10) && botones.Keys.All(k => k == "ETABS"));

        var f = ProyectoVba.Leer(copia);
        Check("el libro se reconoce por sus hojas y sus nombres definidos (y no es el de muros)", MacrosDeCadLink.EsLibroDeZapatas(f) && !MacrosDeCadLink.EsLibroDeMuros(f));
        f.Nombres.Remove("za_etfc");
        Check("un libro al que le falta un nombre que usa el módulo (za_etfc) no es el de zapatas: ni módulos ni botones",
            !MacrosDeCadLink.EsLibroDeZapatas(f) && MacrosDeCadLink.Modulos(f).Count == 0 && MacrosDeCadLink.Botones(f, "ETABS", null).Count == 0);
        var g = ProyectoVba.Leer(copia);
        g.Hojas.Remove("_FUERZAS");
        Check("ni uno sin la hoja _FUERZAS", !MacrosDeCadLink.EsLibroDeZapatas(g));
        Check("los nombres de sus macros son de CadLink (la App no se las pide a Excel)",
            MacrosDeCadLink.EsDeCadLink(MacrosDeCadLink.LeerZapatas) && MacrosDeCadLink.EsDeCadLink("[0]!" + MacrosDeCadLink.CalcularZapatas));
    }

    // ------------------------------------------------------------------ cuarenta zapatas

    private static void Cuarenta(string plantilla, string salida)
    {
        Console.WriteLine("[zapatas] cuarenta zapatas (cuánto tarda)");
        var columnas = new List<Columna>();

        for (var i = 0; i < 40; i++)
        {
            columnas.Add(new Columna($"C{i + 1}", $"{i + 1}", 600 * (i % 8), 500 * (i / 8), i % 3 == 0 ? "C50X50" : "C40X60", 90 * (i % 2), 80_000 + (3_000 * i), 4_000 + (100 * i), 800_000 + (30_000 * i)));
        }

        Modelo(columnas, extras: false);
        var copia = Path.Combine(salida, "zapatas-cuarenta.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr(MacrosDeCadLink.LeerZapatas, calc, fmt, copia, host, "ETABS");
        var r2 = macros.Correr(MacrosDeCadLink.CalcularZapatas, calc, fmt, copia, host, "ETABS");
        var r3 = macros.Correr(MacrosDeCadLink.ProponerZapatas, calc, fmt, copia, host, "ETABS");
        var propuestas = host.Mensajes.LastOrDefault() ?? string.Empty;
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        calc.Guardar(copia);
        Console.WriteLine($"        LEER {r1.Tiempo.TotalSeconds:0.00} s ({r1.Pasos} instrucciones) · CALCULAR {r2.Tiempo.TotalSeconds:0.00} s ({r2.Pasos} instrucciones, "
                          + $"{r2.Tiempo.TotalSeconds / 40:0.00} s por zapata) · PROPONER {r3.Tiempo.TotalSeconds:0.00} s ({r3.Tiempo.TotalSeconds / 40:0.00} s por zapata) · "
                          + $"guardar {reloj.Elapsed.TotalSeconds:0.00} s");
        Console.WriteLine("        " + propuestas.Split('\n')[0].Trim());
        Check($"40 zapatas: LEER en {r1.Tiempo.TotalSeconds:0.00} s, CALCULAR en {r2.Tiempo.TotalSeconds:0.00} s y PROPONER en {r3.Tiempo.TotalSeconds:0.00} s (las 40 propuestas cumplen con la hoja)",
            r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada && r3.Estado == EstadoMacro.Terminada
            && host.Mensajes.Any(m => m.StartsWith("40 zapatas leídas", StringComparison.Ordinal))
            && host.Mensajes.Any(m => m.StartsWith("40 zapatas calculadas", StringComparison.Ordinal)) && propuestas.StartsWith("40 zapatas propuestas", StringComparison.Ordinal)
            && propuestas.Contains("40 cumplen con la hoja y 0 no.", StringComparison.Ordinal)
            && r1.Tiempo.TotalSeconds < 30 && r2.Tiempo.TotalSeconds < 120 && r3.Tiempo.TotalSeconds < 300,
            string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0])));
    }
}
