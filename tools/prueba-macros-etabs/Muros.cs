using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CadLink.Diseno;
using CadLink.Diseno.Concreto.Muros;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LOS BOTONES DE CADLINK DEL LIBRO MUROS DE CONCRETO ARMADO - NTC 2023, CONTRA EL ETABS DE PRUEBA
//
//  «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» y «CALCULAR TODOS LOS MUROS» (los modulos CadLinkMuros
//  y CadLinkEtabs que CadLink agrega en memoria al libro, un .xlsx sin macros: Macros/MacrosDeCadLink.cs),
//  corridos sobre una copia del libro con un modelo de tres pisos:
//    - muros de concreto con «MURO DE CONCRETO» en las notas de su seccion de muro (una escrita
//      «  muro  de concréto (eje 3) »), de dos espesores y dos concretos, un pier con dos secciones
//      iguales y piers con etiquetas desordenadas (M10 antes que M1 en el modelo);
//    - lo que no debe salir y se cuenta: muros de mamposteria y uno de concreto sin la marca, un pier
//      con areas de secciones distintas (otro espesor) y otro con una sin la marca, un pier con una
//      barra asignada, uno cuya seccion cambia de abajo a arriba, uno sin fuerzas y un paño marcado
//      sin pier; lo que se ignora: un paño de un spandrel y las losas;
//    - fuerzas en las combinaciones de la lista de la hoja (dos envolventes con dos renglones en cada
//      lugar, una de gravedad escrita sin espacios en el modelo) y en una que no esta en la lista, con
//      valores diez veces mayores, para que se note si se usara.
//  Lo esperado de cada renglon se calcula aqui de las fuerzas del modelo (Esperado), no con el codigo
//  del modulo; el resumen de cada muro, escribiendo ese muro a mano en MURO y COMBINACIONES de una
//  copia limpia del libro (por sus nombres definidos, con LibroCalculo: AMano), y con el motor de
//  muros de CadLink (CadLink.Diseno, Concreto/Muros), como lo hace tools/prueba-hojas-ntc con este
//  libro (Motor).
// ============================================================================

internal static class PruebaMuros
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx";

    // Las combinaciones de la lista del grupo B de la hoja ETABS («ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX,
    // 1.4 CARGA MAX»): en el modelo, la de gravedad sin espacios (se encuentra igual). CM+CV no esta en la lista.
    private const string EnvX = "ENVOL X DIN";
    private const string EnvY = "ENVOL Y DIN";
    private const string Grav = "1.3CM+1.5CVMAX";
    private const string Max = "1.4 CARGA MAX";
    private const string Servicio = "CM+CV";

    private static readonly string[] Lista = { EnvX, EnvY, Grav, Max };

    private static readonly (string Piso, double Zb, double Zt)[] Pisos = { ("N1", 0, 320), ("N2", 320, 600), ("N3", 600, 880) };

    /// <summary>Un muro del modelo: pier, piso, secciones de sus paños, Lw (cm) y sus fuerzas: Pg (kg, compresión), Vs (kg) y Ms (kg·cm, abajo).</summary>
    private sealed record Muro(string Pier, string Piso, string[] Secciones, double Lw, double Pg, double Vs, double Ms, int Lineas = 0, double? LwArriba = null,
        bool ConFuerzas = true);

    /// <summary>Las secciones de área: nombre, de muro, espesor (cm), material y notas.</summary>
    private static readonly (string Nombre, bool EsMuro, double Espesor, string Material, string Notas)[] Secciones =
    {
        ("MURO25", true, 25, "CONC250", "MURO DE CONCRETO"),
        ("MURO25B", true, 25, "CONC250", "Muro de Concreto"),
        ("MURO20", true, 20, "CONC300", "  muro  de concréto (eje 3) "),
        ("MURO30", true, 30, "CONC250", "MURO DE CONCRETO"),
        ("MURO15", true, 15, "CONC250", string.Empty),
        ("MAMPO15", true, 15, "MAMPOSTERIA", "MURO DE MAMPOSTERIA"),
        ("MUROX", true, 20, "CONCX", "MURO DE CONCRETO"),
        ("LOSA10", false, 10, "CONC250", "LOSA"),
    };

    private static readonly Dictionary<string, double?> Fc = new() { ["CONC250"] = 250, ["CONC300"] = 300, ["CONCX"] = null };

    /// <summary>Los muros de concreto que deben salir, en el orden del modelo (no en el de la hoja).</summary>
    private static readonly Muro[] Muros =
    {
        new("M10", "N1", new[] { "MURO25" }, 250, 90_000, 60_000, 30_000_000),
        new("M1", "N1", new[] { "MURO25", "MURO25B" }, 400, 190_000, 70_000, 62_000_000),
        new("M1", "N2", new[] { "MURO25" }, 400, 120_000, 55_000, 35_000_000),
        new("M1", "N3", new[] { "MURO25" }, 400, 60_000, 30_000, 12_000_000),
        new("M2", "N1", new[] { "MURO20" }, 300, 110_000, 140_000, 40_000_000),
        new("M2", "N2", new[] { "MURO20" }, 300, 70_000, 40_000, 15_000_000),
        new("M11", "N3", new[] { "MUROX" }, 300, 40_000, 20_000, 6_000_000),
    };

    /// <summary>El orden de la hoja: del piso más alto al más bajo y en cada piso por pier (M2 antes que M10).</summary>
    private static readonly string[] Orden = { "M1|N3", "M11|N3", "M1|N2", "M2|N2", "M1|N1", "M2|N1", "M10|N1" };

    /// <summary>Lo que no debe salir (se cuenta y se dice).</summary>
    private static readonly Muro[] Otros =
    {
        new("MB1", "N1", new[] { "MAMPO15" }, 350, 30_000, 10_000, 1_000_000),
        new("MB1", "N2", new[] { "MAMPO15" }, 350, 20_000, 8_000, 800_000),
        new("M7", "N2", new[] { "MURO15" }, 300, 40_000, 10_000, 2_000_000),
        new("P5", "N1", new[] { "MURO25", "MURO30" }, 300, 80_000, 20_000, 5_000_000),
        new("P6", "N1", new[] { "MURO25", "MURO15" }, 300, 80_000, 20_000, 5_000_000),
        new("M8", "N1", new[] { "MURO25" }, 300, 80_000, 20_000, 5_000_000, Lineas: 1),
        new("M9", "N1", new[] { "MURO25" }, 300, 80_000, 20_000, 5_000_000, LwArriba: 250),
        new("M12", "N2", new[] { "MURO25" }, 300, 80_000, 20_000, 5_000_000, ConFuerzas: false),
    };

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

    private static double Zb(string piso) => Pisos.First(p => p.Piso == piso).Zb;

    private static double Zt(string piso) => Pisos.First(p => p.Piso == piso).Zt;

    private static (string Nombre, bool EsMuro, double Espesor, string Material, string Notas) Seccion(string nombre) => Secciones.First(s => s.Nombre == nombre);

    /// <summary>El modelo de prueba; «extra»: combinaciones de más, envolventes como ENVOL X DIN (para pasar de los 24 renglones).</summary>
    private static void Modelo(IEnumerable<Muro> muros, IEnumerable<Muro>? otros = null, string notasDelMuro25 = "MURO DE CONCRETO", int extra = 0)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver

        foreach (var s in Secciones)
        {
            ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea(s.Nombre, s.EsMuro, s.Espesor, s.Material, s.Nombre is "MURO25" or "MURO25B" ? notasDelMuro25 : s.Notas));
        }

        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC300", eMatType.Concrete, 300));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONCX", eMatType.Concrete, 280));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));
        ModeloFalsoDeMuros.SinFc.Add("CONCX");

        // Los casos, sus patrones y las combinaciones: dos envolventes de espectro (una por una combinación
        // lineal) y dos de gravedad; CM+CV no está en la lista.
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

        var n = 0;

        foreach (var m in muros.Concat(otros ?? Array.Empty<Muro>()))
        {
            var s0 = Seccion(m.Secciones[0]);
            ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(m.Pier, m.Piso, 0, m.Lw, s0.Espesor, 0, 0, Zb(m.Piso), Zt(m.Piso), s0.Material,
                m.Secciones.Length, m.Lineas, m.LwArriba));

            foreach (var s in m.Secciones)
            {
                n++;
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", m.Piso, s, m.Pier);
            }

            if (m.ConFuerzas)
            {
                foreach (var r in Renglones(m, extra))
                {
                    ModeloFalsoDeFuerzas.FuerzasDePiers.Add(new ModeloFalsoDeFuerzas.RenglonDePier(m.Piso, m.Pier, r.Combo, r.Lugar, r.P, r.V2, r.V3, r.T, r.M2, r.M3));
                }
            }
        }

        // Un paño marcado sin pier, uno de un spandrel (se ignora) y dos losas.
        ModeloFalsoDeMuros.Pano("A90", "A90", "N2", "MURO25");
        ModeloFalsoDeMuros.Pano("A91", "A91", "N2", "MURO25", spandrel: "S1");
        ModeloFalsoDeMuros.Pano("L1", "F1", "N1", "LOSA10");
        ModeloFalsoDeMuros.Pano("L2", "F2", "N2", "LOSA10");
    }

    /// <summary>
    /// Las fuerzas de un muro como las da PierForce (kg y kg·cm, P positiva en tensión), en el orden de ETABS:
    /// abajo y luego arriba; la gravedad con un renglón en cada lugar y cada envolvente con dos (el máximo y el
    /// mínimo de cada componente). Arriba el momento en el plano es el de abajo menos V·h.
    /// </summary>
    private static IEnumerable<(string Combo, string Lugar, double P, double V2, double V3, double T, double M2, double M3)> Renglones(Muro m, int extra = 0)
    {
        var h = Zt(m.Piso) - Zb(m.Piso);
        var peso = 2.4e-3 * m.Lw * Seccion(m.Secciones[0]).Espesor * h;   // el peso del muro en el piso, kg

        foreach (var (lugar, w) in new[] { ("Bottom", peso), ("Top", 0.0) })
        {
            var g = -(m.Pg + w);
            var arriba = lugar == "Top";
            yield return (Grav, lugar, 1.0 * g, 0.02 * m.Vs, 0.004 * m.Vs, 1500, 30_000, arriba ? 0.02 * m.Ms : 0.05 * m.Ms);
            yield return (Max, lugar, 1.08 * g, 0.03 * m.Vs, 0.004 * m.Vs, 1600, 32_000, arriba ? 0.025 * m.Ms : 0.06 * m.Ms);
            var ms = arriba ? m.Ms - (m.Vs * h) : m.Ms;
            var ps = 0.18 * m.Pg;
            var envolventes = new List<(string, double, double)> { (EnvX, 1.0, 0.3), (EnvY, 0.3, 1.0) };

            for (var k = 1; k <= extra; k++)
            {
                envolventes.Add(($"ENV{k}", 0.5 + (0.1 * k), 0.2));
            }

            foreach (var (combo, fx, fy) in envolventes)
            {
                yield return (combo, lugar, (0.9 * g) + (fx * ps), fx * m.Vs, fy * 0.05 * m.Vs, fx * 9_000, fy * 450_000, fx * ms);
                yield return (combo, lugar, (1.1 * g) - (fx * ps), -fx * m.Vs, -fy * 0.05 * m.Vs, -fx * 9_000, -fy * 380_000, -fx * ms);
            }

            yield return (Servicio, lugar, 10 * g, 10 * m.Vs, 0, 0, 0, 10 * m.Ms);
        }
    }

    // ------------------------------------------------------------------ lo esperado, de las fuerzas

    private static double R3(double x) => Math.Round(x, 3);

    /// <summary>Los renglones de _FUERZAS de un muro: por combinación de la lista, abajo y luego arriba, en t y t·m a tres decimales.</summary>
    private static List<object?[]> FuerzasEsperadas(Muro m, string[] lista, int extra = 0)
    {
        var res = new List<object?[]>();
        var todos = Renglones(m, extra).ToList();

        foreach (var c in lista)
        {
            foreach (var lugar in new[] { "Bottom", "Top" })
            {
                var rs = todos.Where(r => r.Combo == c && r.Lugar == lugar).ToList();

                for (var i = 0; i < rs.Count; i++)
                {
                    var r = rs[i];
                    res.Add(new object?[] { m.Pier, m.Piso, c, lugar == "Top" ? "arriba" : "abajo", rs.Count > 1 ? i + 1.0 : null,
                        R3(r.P / 1000), R3(r.V2 / 1000), R3(r.V3 / 1000), R3(r.T / 100000), R3(r.M2 / 100000), R3(r.M3 / 100000) });
                }
            }
        }

        return res;
    }

    /// <summary>El renglón de la hoja ETABS de un muro: B a O.</summary>
    private static object?[] Esperado(Muro m, string[] lista, int extra = 0)
    {
        var s0 = Seccion(m.Secciones[0]);
        var f = FuerzasEsperadas(m, lista, extra);
        var deEseMuro = Muros.Where(x => x.Pier == m.Pier).ToList();
        var hm = (deEseMuro.Max(x => Zt(x.Piso)) - deEseMuro.Min(x => Zb(x.Piso))) / 100;
        var abajo = f.Where(x => (string)x[3]! == "abajo").Select(x => -(double)x[5]!).ToList();
        return new object?[]
        {
            m.Pier, m.Piso, m.Lw, s0.Espesor, (Zt(m.Piso) - Zb(m.Piso)) / 100, hm, Fc[s0.Material], string.Join(", ", m.Secciones), s0.Material,
            f.Max(x => -(double)x[5]!), f.Max(x => Math.Abs((double)x[6]!)), f.Max(x => Math.Abs((double)x[10]!)), f.Max(x => Math.Abs((double)x[9]!)),
            Math.Max(0, abajo.Min()),
        };
    }

    /// <summary>Una demanda como se escribe en COMBINACIONES: t y t·m.</summary>
    private sealed record Demanda(string Nombre, bool Sismo, double Pu, double Vu, double M3, double M2, bool Abajo);

    /// <summary>
    /// Las demandas de un muro, de sus fuerzas: abajo y luego arriba, cada combinación de la lista; una con un
    /// renglón tal cual (Pu = −P, Vu = V2, M3, −M2), una con dos como la de mayor y la de menor compresión con
    /// los mayores |V2|, |M3| y |M2|.
    /// </summary>
    private static List<Demanda> Demandas(Muro m, string[] lista, int extra = 0)
    {
        var f = FuerzasEsperadas(m, lista, extra);
        var res = new List<Demanda>();

        foreach (var lugar in new[] { "abajo", "arriba" })
        {
            foreach (var c in lista)
            {
                var rs = f.Where(x => (string)x[2]! == c && (string)x[3]! == lugar).ToList();
                var sismo = c != Grav && c != Max;

                if (rs.Count == 1)
                {
                    var r = rs[0];
                    res.Add(new Demanda($"{c} ({lugar})", sismo, -(double)r[5]!, (double)r[6]!, (double)r[10]!, -(double)r[9]!, lugar == "abajo"));
                }
                else if (rs.Count > 1)
                {
                    double V(int i) => rs.Max(x => Math.Abs((double)x[i]!));
                    res.Add(new Demanda($"{c} ({lugar}, Pmáx)", sismo, rs.Max(x => -(double)x[5]!), V(6), V(10), V(9), lugar == "abajo"));
                    res.Add(new Demanda($"{c} ({lugar}, Pmín)", sismo, rs.Min(x => -(double)x[5]!), V(6), V(10), V(9), lugar == "abajo"));
                }
            }
        }

        return res;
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

    private static (string Hoja, int Fila, int Columna) Donde(LibroCalculo l, string nombre)
    {
        var n = l.NombresDefinidosParaPrueba().First(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        var m = Regex.Match(n.Formula, @"^=?(?:'(?<h>(?:[^']|'')+)'|(?<h>[^!]+))!\$?(?<c>[A-Z]{1,3})\$?(?<f>\d+)");
        return (m.Groups["h"].Value.Replace("''", "'"), int.Parse(m.Groups["f"].Value, Inv), m.Groups["c"].Value.Aggregate(0, (k, ch) => (k * 26) + (ch - 'A' + 1)));
    }

    private static object? Valor(LibroCalculo l, string nombre, int fila = 0)
    {
        var (h, f, c) = Donde(l, nombre);
        return l.Valor(h, f + fila, c);
    }

    private static double Num(LibroCalculo l, string nombre) => Valor(l, nombre) is double d ? d : double.NaN;

    private static string Txt(LibroCalculo l, string nombre) => Convert.ToString(Valor(l, nombre), Inv) ?? string.Empty;

    private static void Escribir(LibroCalculo l, string nombre, object? valor, int fila = 0)
    {
        var (h, f, c) = Donde(l, nombre);
        var texto = valor switch { null => string.Empty, double d => d.ToString("R", Inv), _ => Convert.ToString(valor, Inv) ?? string.Empty };

        if (!l.Escribir(h, f + fila, c, texto, out var error))
        {
            throw new InvalidOperationException($"No se pudo escribir «{texto}» en {nombre}: {error}");
        }
    }

    /// <summary>
    /// El resumen de un muro escrito a mano en una copia limpia: sus datos en MURO por nombre (un f'c que no
    /// trae se queda el de MURO) y las demandas en COMBINACIONES (lo demás de COMBINACIONES, vacío). Con las
    /// demandas en varios cálculos (abajo y arriba por separado), lo peor de los dos.
    /// </summary>
    private static object?[] AMano(string plantilla, string salida, object?[] fila, IReadOnlyList<List<Demanda>> calculos)
    {
        var estado = "CUMPLE";
        var lista = new List<string>();
        double? dc = null, dv = null;
        string dcComb = string.Empty, dvComb = string.Empty, metodo = string.Empty;
        bool reqp = false, reqn = false;

        foreach (var d in calculos)
        {
            var copia = Path.Combine(salida, "muros-a-mano.xlsx");
            File.Copy(plantilla, copia, overwrite: true);
            var l = LibroCalculo.Abrir(copia);
            Escribir(l, "mc_Lw", fila[2]);
            Escribir(l, "mc_t", fila[3]);
            Escribir(l, "mc_H", fila[4]);
            Escribir(l, "mc_Hm", fila[5]);

            if (fila[6] is double fc)
            {
                Escribir(l, "mc_fc", fc);
            }

            Escribir(l, "mc_Nu", fila[13]);

            for (var i = 0; i < 24; i++)
            {
                var x = i < d.Count ? d[i] : null;
                Escribir(l, "mc_kn", x?.Nombre, i);
                Escribir(l, "mc_ks", x is null ? null : x.Sismo ? "SI" : "NO", i);
                Escribir(l, "mc_kp", x?.Pu, i);
                Escribir(l, "mc_kv", x?.Vu, i);
                Escribir(l, "mc_kvs", null, i);
                Escribir(l, "mc_km3", x?.M3, i);
                Escribir(l, "mc_km2", x?.M2, i);
            }

            if (Txt(l, "mc_estado") != "CUMPLE")
            {
                estado = "NO CUMPLE";
            }

            // Las revisiones de MURO que dicen NO CUMPLE: las fórmulas de la columna D que dan CUMPLE, NO CUMPLE o N/A.
            for (var f = 1; f <= 400; f++)
            {
                if (l.EsFormula("MURO", f, 4) && l.Valor("MURO", f, 4) is string s && s.Trim() == "NO CUMPLE")
                {
                    var nombre = (Convert.ToString(l.Valor("MURO", f, 2), Inv) ?? string.Empty).Trim();
                    nombre = nombre.StartsWith("Revisión: ", StringComparison.OrdinalIgnoreCase) ? nombre[10..].Trim() : nombre;

                    if (!lista.Contains(nombre))
                    {
                        lista.Add(nombre);
                    }
                }
            }

            if (dc is null || Num(l, "mc_dcmax") > dc)
            {
                (dc, dcComb) = (Num(l, "mc_dcmax"), Txt(l, "mc_dccomb"));
            }

            if (dv is null || Num(l, "mc_dvmax") > dv)
            {
                (dv, dvComb) = (Num(l, "mc_dvmax"), Txt(l, "mc_dvcomb"));
            }

            reqp |= Num(l, "mc_reqp") == 1;
            reqn |= Num(l, "mc_reqn") == 1;
            metodo = Txt(l, "mc_metodo");
        }

        var bordes = metodo == "NO SE REQUIEREN" ? "No se piden (baja, sistema dual)"
            : (reqp && reqn ? "En los dos extremos" : reqp ? "En el extremo +x" : reqn ? "En el extremo −x" : "No se requieren") + $" (por {metodo.ToLowerInvariant()})";
        return new object?[] { lista.Count == 0 && estado == "CUMPLE" ? "CUMPLE" : "NO CUMPLE", dc, dcComb, dv, dvComb, bordes, lista.Count == 0 ? null : string.Join(" · ", lista) };
    }

    /// <summary>
    /// El mismo muro en el motor de CadLink (como MurosDelMotor de tools/prueba-hojas-ntc): la sección y lo demás
    /// de la hoja MURO de la plantilla, con Lw, t, H, Hm, f'c y Nu del renglón y las demandas en la base.
    /// </summary>
    private static ResultadoDeMuroDeConcreto Motor(LibroCalculo l, object?[] fila, IEnumerable<Demanda> demandas)
    {
        bool Si(string n) => Txt(l, n) == "SI";
        VarillaCorrugada Varilla(string n) => CatalogoVarillas.Por(Txt(l, n)) ?? throw new InvalidOperationException(n);
        var malla = new MallaDePano(Varilla("mc_vv"), Num(l, "mc_sv"), Varilla("mc_vh"), Num(l, "mc_sh"), (int)Num(l, "mc_capas"))
        {
            HorizontalesConGancho = Si("mc_gancho"),
            ConGrapas = Si("mc_grapas"),
            SeparacionDeGrapas = Num(l, "mc_sgr"),
        };
        var borde = Si("mc_be")
            ? new PlantillaDeBorde(Num(l, "mc_Lb"), Varilla("mc_vb"), (int)Num(l, "mc_nx"), (int)Num(l, "mc_ny"))
            {
                Estribo = Varilla("mc_ve"),
                Separacion = Num(l, "mc_se"),
                EstribosCerrados = (int)Num(l, "mc_ke"),
                GrapasEnElEspesor = (int)Num(l, "mc_gc"),
                GrapasAlLargo = (int)Num(l, "mc_gl"),
            }
            : null;
        var fc = fila[6] is double x ? x : Num(l, "mc_fc");
        var seccion = SeccionesDeMuro.Rectangular((double)fila[2]!, (double)fila[3]!, malla, new MaterialConcreto(fc), new MaterialAcero(Num(l, "mc_fy")), borde, Num(l, "mc_rec"));
        var nu = (double)fila[13]!;
        var fuerzas = demandas.Select(d => new FuerzasDeMuro
        {
            Combinacion = d.Nombre,
            ConSismo = d.Sismo,
            Altura = 0,
            Ubicacion = UbicacionEnElTramo.Inferior,
            P = d.Pu * 1000,
            V2 = d.Vu * 1000,
            M3 = d.M3 * 100_000,
            M2 = d.M2 * 100_000,
            V2Sismo = null,
            CompresionPermanente = nu * 1000,
        }).ToList();
        var duc = Txt(l, "mc_duc") switch { "ALTA" => Ductilidad.Alta, "MEDIA" => Ductilidad.Media, _ => Ductilidad.Baja };
        var muro = MuroDeConcreto.DeUnTramo(seccion, (double)fila[5]! * 100, duc, fuerzas, "muro") with
        {
            AlturaLibre = (double)fila[4]! * 100,
            Niveles = (int)Num(l, "mc_niv"),
            AlturaDelEdificio = Num(l, "mc_Hn") * 100,
            MuroDeCarga = Si("mc_carga"),
            SistemaDual = Si("mc_dual"),
            ContinuoDesdeLaBase = Si("mc_cont"),
            UnaSeccionCritica = Si("mc_unasc"),
            AnalisisDePandeo = Si("mc_pandeo"),
            DesplazamientoX = Num(l, "mc_delta") > 0 ? Num(l, "mc_delta") : null,
            Q = Num(l, "mc_Q") > 0 ? Num(l, "mc_Q") : null,
            RPrima = Num(l, "mc_Rp") > 0 ? Num(l, "mc_Rp") : null,
            OmegaVConMpr = Si("mc_ompr"),
            Juntas = Txt(l, "mc_junta") switch { "MONOLITICA" => SuperficieDeJunta.Monolitica, "RUGOSA" => SuperficieDeJunta.Rugosa, _ => SuperficieDeJunta.Lisa },
            ConcretoDelPiso = Num(l, "mc_fcpiso"),
            AlturaDeLaSeccionCritica = 0,
        };
        return RevisionDeMurosDeConcreto.Revisar(muro);
    }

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

    // ------------------------------------------------------------------ leer y calcular

    private static void Leer(string plantilla, string salida)
    {
        Console.WriteLine("[muros] LEER DE ETABS TODOS LOS MUROS DE CONCRETO y CALCULAR TODOS LOS MUROS");
        Modelo(Muros, Otros);
        ModeloFalsoDeFuerzas.Seleccionados.Add("MODAL");            // lo que tenía seleccionado el usuario para la salida
        var copia = Path.Combine(salida, "MUROS (2).xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var muroAntes = Hoja(calc, "MURO", 300, 8);
        var combAntes = Hoja(calc, "COMBINACIONES", 40, 18);
        var macros = MacrosDelLibro.Leer(copia);

        foreach (var macro in new[] { MacrosDeCadLink.LeerMuros, MacrosDeCadLink.CalcularMuros })
        {
            Check($"MacrosDelLibro.Revisar: CadLink corre «{macro}» completo", macros.Revisar(macro) is null, macros.Revisar(macro) ?? string.Empty);
        }

        Check("el libro no tiene macros (un .xlsx) y los módulos de CadLink están en memoria (CadLinkEtabs y CadLinkMuros)",
            !TieneMacros(copia) && macros.Modulos.Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloMuros })
            && ProyectoVba.Leer(copia).Modulos.Count == 0 && macros.Errores.Count == 0, string.Join(", ", macros.Modulos.Select(m => m.Nombre)) + " " + string.Join(" | ", macros.Errores));
        Check("MacrosDeCadLink.AgregaModulos dice que este .xlsx tiene macros de CadLink (la App las lee entonces)",
            MacrosDeCadLink.AgregaModulos(new MemoryStream(File.ReadAllBytes(copia))));

        var host = new Anfitrion();
        var r = macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, host, "ETABS");
        var aviso = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"LEER terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var unidades = string.Join(" ", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Distinct());
        Check("ETABS se quedó con las unidades del modelo (Ton-m) y las fuerzas de los piers se pidieron en kgf-cm",
            Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C),
            $"{Simulador.Unidades}; {unidades}");
        Check("y con lo que tenía seleccionado para la salida (MODAL)", ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "MODAL" }),
            string.Join(", ", ModeloFalsoDeFuerzas.Seleccionados));
        Check("el cuadro dice cuántos muros y cuántos por sección («7 … MURO20: 2 · MURO25: 3 · MURO25 y MURO25B: 1 · MUROX: 1») y cuántos renglones de fuerzas (84)",
            aviso.StartsWith("7 muros de concreto leídos de ETABS", StringComparison.Ordinal) && aviso.Contains("MURO20: 2 · MURO25: 3 · MURO25 y MURO25B: 1 · MUROX: 1", StringComparison.Ordinal)
            && aviso.Contains("Fuerzas: 84 renglones de PierForce", StringComparison.Ordinal), aviso);
        Check("y cuenta y nombra lo que no se leyó: mampostería y concreto sin la marca, secciones distintas, el paño sin pier, el pier con barras, el que cambia y el sin fuerzas",
            aviso.Contains("3 muros (pier y piso) sin «MURO DE CONCRETO» (ni «CONCRETO») en las notas de su sección (MAMPO15: 2 · MURO15: 1)", StringComparison.Ordinal)
            && aviso.Contains("2 piers con áreas de secciones distintas (otro espesor u otro material, o sin la marca): P5 (N1): MURO25 y MURO30, P6 (N1): MURO25 y MURO15", StringComparison.Ordinal)
            && aviso.Contains("1 paño de muro con la marca sin pier (MURO25: 1)", StringComparison.Ordinal)
            && aviso.Contains("1 pier con barras (frames) asignadas al pier: M8 (N1)", StringComparison.Ordinal)
            && aviso.Contains("1 pier cuya sección cambia de abajo a arriba en su piso: M9 (N1)", StringComparison.Ordinal)
            && aviso.Contains("1 muro sin resultados en las combinaciones: M12 (N2)", StringComparison.Ordinal), aviso);
        Check("el paño del spandrel (A91) y las losas no se mencionan; dice qué combinaciones tienen sismo y qué material no da su f'c",
            !aviso.Contains("S1", StringComparison.Ordinal) && !aviso.Contains("LOSA10", StringComparison.Ordinal)
            && aviso.Contains("Con sismo, por su definición en ETABS: ENVOL X DIN, ENVOL Y DIN.", StringComparison.Ordinal)
            && aviso.Contains("Sin f'c en ETABS (se usa el de la hoja MURO): CONCX: 1.", StringComparison.Ordinal), aviso);
        Check("«Combinaciones con sismo» quedó con las del modelo que tienen espectro (ENVOL X DIN por su combinación DINX)", Txt(calc, "mc_etsis") == "ENVOL X DIN, ENVOL Y DIN", Txt(calc, "mc_etsis"));

        // Los renglones: en orden de piso (de arriba hacia abajo) y de pier, y cada uno con lo esperado.
        var leidos = Enumerable.Range(0, 9).Select(i => T(calc.Valor("ETABS", 15 + i, 2)) + "|" + T(calc.Valor("ETABS", 15 + i, 3))).ToList();
        Check($"el orden: N3 M1, M11; N2 M1, M2; N1 M1, M2, M10 ({string.Join(" ", leidos.Take(7))})", leidos.Take(7).SequenceEqual(Orden) && leidos.Skip(7).All(x => x == "|"),
            string.Join(" ", leidos));
        var malos = new List<string>();

        for (var i = 0; i < Orden.Length; i++)
        {
            var m = Muros.First(x => x.Pier + "|" + x.Piso == Orden[i]);
            var e = Esperado(m, Lista);

            for (var j = 0; j < 14; j++)
            {
                if (!Igual(calc.Valor("ETABS", 15 + i, 2 + j), e[j]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(2 + j)}{15 + i}: {T(calc.Valor("ETABS", 15 + i, 2 + j))} (se esperaba {T(e[j])})");
                }
            }
        }

        Check("cada renglón trae pier, piso, Lw, t, H, Hm, f'c (vacío sin f'c), sección, material, los mayores Pu, Vu y Mu y la Nu, como salen del modelo",
            malos.Count == 0, string.Join(" · ", malos.Take(8)));

        var fz = new List<string>();
        var k = 0;

        foreach (var clave in Orden)
        {
            foreach (var e in FuerzasEsperadas(Muros.First(x => x.Pier + "|" + x.Piso == clave), Lista))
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

        Check($"_FUERZAS: {k} renglones, cada uno como lo da PierForce (P, V2, V3, T, M2 y M3 en t y t·m), por combinación de la lista, abajo y luego arriba, numerados en las envolventes",
            fz.Count == 0 && calc.Valor("_FUERZAS", 5 + k, 2) is null, string.Join(" · ", fz.Take(6)));
        Check("la combinación que no está en la lista (CM+CV, diez veces mayor) no se leyó",
            Enumerable.Range(0, k).All(i => T(calc.Valor("_FUERZAS", 5 + i, 4)) != Servicio));

        // CALCULAR TODOS LOS MUROS
        var r2 = macros.Correr(MacrosDeCadLink.CalcularMuros, calc, fmt, copia, host, "ETABS");
        var cuadro = host.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"CALCULAR terminó ({r2.Estado}, {r2.Pasos} instrucciones, {r2.Tiempo.TotalSeconds:0.00} s)", r2.Estado == EstadoMacro.Terminada,
            $"{r2.Mensaje} en {r2.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
        var muroDespues = Hoja(calc, "MURO", 300, 8);
        var combDespues = Hoja(calc, "COMBINACIONES", 40, 18);
        var cambiadas = muroAntes.Keys.Union(muroDespues.Keys).Where(x => !Igual(muroAntes.GetValueOrDefault(x), muroDespues.GetValueOrDefault(x))).Select(x => "MURO!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila)
            .Concat(combAntes.Keys.Union(combDespues.Keys).Where(x => !Igual(combAntes.GetValueOrDefault(x), combDespues.GetValueOrDefault(x))).Select(x => "COMBINACIONES!" + LibroConFormato.NombreColumna(x.Columna) + x.Fila))
            .ToList();
        Check("MURO y COMBINACIONES quedaron como estaban antes de calcular (todas sus celdas)", cambiadas.Count == 0, string.Join(", ", cambiadas.Take(8)));

        var plant = LibroCalculo.Abrir(plantilla);
        var diferentes = new List<string>();
        var conElMotor = new List<string>();
        var noCumplen = new List<string>();

        for (var i = 0; i < Orden.Length; i++)
        {
            var m = Muros.First(x => x.Pier + "|" + x.Piso == Orden[i]);
            var fila = Enumerable.Range(2, 14).Select(c => calc.Valor("ETABS", 15 + i, c)).ToArray();
            var d = Demandas(m, Lista);
            var esperado = AMano(plantilla, salida, fila, new[] { d });
            var crudo = Enumerable.Range(25, 7).Select(c => calc.Valor("ETABS", 15 + i, c)).ToArray();
            var visto = Enumerable.Range(17, 7).Select(c => calc.Valor("ETABS", 15 + i, c)).ToArray();

            for (var j = 0; j < 7; j++)
            {
                if (!Igual(crudo[j], esperado[j]) || !Igual(visto[j], crudo[j] ?? string.Empty))
                {
                    diferentes.Add($"{LibroConFormato.NombreColumna(25 + j)}{15 + i}: «{T(crudo[j])}» (en {LibroConFormato.NombreColumna(17 + j)} «{T(visto[j])}») y a mano «{T(esperado[j])}»");
                }
            }

            if (T(crudo[0]) == "NO CUMPLE")
            {
                noCumplen.Add($"{m.Pier} ({m.Piso})");
            }

            // El motor: estado, la mayor D/C de flexocompresión (con momento fuera del plano: 0.05 %), la mayor
            // Ve/VR y si cada extremo pide elemento de borde.
            var rm = Motor(plant, fila, d);
            var dcMotor = rm.Flexocompresion.Max(x => x.Relacion);
            var dvMotor = rm.Cortantes.Where(x => x.Direccion == DireccionDelMuro.X).Max(x => x.Ve / x.Resistencia.VR);
            var bp = rm.Bordes.FirstOrDefault(x => x.Direccion == DireccionDelMuro.X && x.Sentido == 1)?.Requerido == true;
            var bn = rm.Bordes.FirstOrDefault(x => x.Direccion == DireccionDelMuro.X && x.Sentido == -1)?.Requerido == true;
            var bordesHoja = T(crudo[5]);
            var bordesOk = bordesHoja.StartsWith(bp && bn ? "En los dos extremos" : bp ? "En el extremo +x" : bn ? "En el extremo −x" : "No se requieren", StringComparison.Ordinal);

            if ((T(crudo[0]) == "CUMPLE") != rm.Cumple || Math.Abs((double)crudo[1]! - dcMotor) > 5e-4 * dcMotor || Math.Abs((double)crudo[3]! - dvMotor) > 1e-6 * dvMotor || !bordesOk)
            {
                conElMotor.Add($"{m.Pier} ({m.Piso}): hoja {T(crudo[0])} D/C {T(crudo[1])} Ve/VR {T(crudo[3])} «{bordesHoja}»; motor {(rm.Cumple ? "CUMPLE" : "NO CUMPLE")} D/C {dcMotor:0.######} "
                               + $"Ve/VR {dvMotor:0.######} bordes {bp}/{bn} [{string.Join("; ", rm.Fallas.Select(f => f.ToString()))}]");
            }

            if (i == 4)
            {
                Console.WriteLine("        M1 (N1): " + string.Join(" | ", crudo.Select(T)));
            }
        }

        Check("el resumen de cada muro (cumple, D/C y Ve/VR con su combinación, elementos de borde y lo que no cumple) es el que da MURO con ese muro escrito a mano, y Q:W lo muestran",
            diferentes.Count == 0, string.Join(" · ", diferentes.Take(4)));
        Check("y es el del motor de muros de CadLink (CadLink.Diseno): estado, mayor D/C de flexocompresión, mayor Ve/VR y elementos de borde de cada extremo",
            conElMotor.Count == 0, string.Join(" ‖ ", conElMotor.Take(3)));
        var cumplen = Orden.Length - noCumplen.Count;
        Check($"el cuadro dice cuántos cumplen y cuáles no ({cumplen} y {noCumplen.Count})",
            cuadro.StartsWith("7 muros calculados con la hoja MURO", StringComparison.Ordinal)
            && cuadro.Contains($"{cumplen} {(cumplen == 1 ? "cumple" : "cumplen")} y {noCumplen.Count} no.", StringComparison.Ordinal)
            && noCumplen.All(n => cuadro.Contains(n, StringComparison.Ordinal)), cuadro);
        Check("hay muros que cumplen y muros que no (la prueba distingue)", noCumplen.Count is > 0 and < 7, string.Join(", ", noCumplen));

        // Guardado y vuelto a abrir: sigue sin macros, con los muros, sus fuerzas, su resumen y el área de
        // impresión hasta el último muro.
        calc.Guardar(copia);
        var vuelto = LibroCalculo.Abrir(copia);
        var xml = Libro_xml(copia);
        Check("guardado (lo que sale con «Exportar a Excel»): sin macros, con los muros, el resumen, las fuerzas y «Combinaciones con sismo»",
            !TieneMacros(copia) && T(vuelto.Valor("ETABS", 15, 2)) == "M1" && T(vuelto.Valor("ETABS", 21, 2)) == "M10" && T(vuelto.Valor("ETABS", 15, 17)) is "CUMPLE" or "NO CUMPLE"
            && T(vuelto.Valor("ETABS", 15, 25)) == T(vuelto.Valor("ETABS", 15, 17)) && T(vuelto.Valor("_FUERZAS", 5, 4)) == EnvX && Txt(vuelto, "mc_etsis") == "ENVOL X DIN, ENVOL Y DIN");
        Check("y el área de impresión de la hoja ETABS llega al último muro (A1:W21)",
            Regex.IsMatch(xml, "<definedName name=\"_xlnm.Print_Area\" localSheetId=\"4\">(?:'|&apos;|&#39;)?ETABS(?:'|&apos;|&#39;)?!\\$A\\$1:\\$W\\$21</definedName>"),
            Regex.Match(xml, "_xlnm.Print_Area\" localSheetId=\"4\">[^<]*").Value);
        var fv = LibroConFormato.Abrir(copia);
        Check("las hojas visibles siguen siendo MURO, COMBINACIONES, DIAGRAMA, VIGA DE ACOPLAMIENTO y ETABS; _FUERZAS va oculta",
            fv.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).SequenceEqual(new[] { "MURO", "COMBINACIONES", "DIAGRAMA", "VIGA DE ACOPLAMIENTO", "ETABS" })
            && fv.Hojas.Any(h => h.Nombre == "_FUERZAS" && h.Oculta));

        // La hoja como app, como la pinta la App después de la macro (guarda el libro y lo vuelve a leer: el área
        // de impresión, que es lo que se ve, ya llega al último muro): una tabla con un renglón por muro; Lw, t,
        // H, Hm, f'c y Nu son datos y el resultado sale en verde o en rojo.
        var botones = BotonesMacro.Leer(copia).GetValueOrDefault("ETABS");
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(copia), "ETABS", "MUROS (2).xlsx", botones);
        var tabla = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault();
        var resultados = tabla?.Filas.Select(f => f.OfType<CampoApp>().FirstOrDefault(c => c.Columna == 17)).ToList();
        Check($"la hoja ETABS como app: una tabla de 7 renglones con su encabezado ({tabla?.Filas.Count} renglones, {tabla?.Encabezados.Count} columnas)",
            tabla is not null && tabla.Filas.Count == 7 && tabla.Encabezados.Count >= 20 && tabla.Encabezados.Contains("Lw (cm)") && tabla.Encabezados.Contains("Resultado"));
        Check("en cada renglón Lw, t, H, Hm y Nu son datos y el resultado es un resultado en verde o en rojo",
            tabla is not null && tabla.Filas.All(f => f.OfType<CampoApp>().Count(c => c.EsDato) >= 5)
            && resultados!.All(c => c is { EsDato: false } && c.Estado is "cumple" or "no-cumple"),
            string.Join(", ", resultados?.Select(c => c is null ? "—" : $"{c.Texto}:{c.Estado}") ?? Array.Empty<string>()));
        Check("y sus dos botones de CadLink van en el apartado de la lectura", app.Botones.Count(b => MacrosDeCadLink.EsDeCadLink(b.Macro)) == 2
            && app.Bloques.First(b => b.Botones.Count > 0).Titulo == "1. LECTURA DE ETABS");

        // Otra vez LEER con menos muros: borra lo leído, las fuerzas y el resumen.
        Modelo(Muros.Take(2));
        r = macros.Correr(MacrosDeCadLink.LeerMuros, vuelto, fv, copia, host, "ETABS");
        Check("LEER otra vez borra lo leído, las fuerzas y el resumen (2 muros, sin resumen)",
            r.Estado == EstadoMacro.Terminada && T(vuelto.Valor("ETABS", 17, 2)).Length == 0 && vuelto.Valor("ETABS", 15, 25) is null && vuelto.Valor("ETABS", 18, 25) is null
            && T(vuelto.Valor("ETABS", 15, 17)).Length == 0 && vuelto.Valor("_FUERZAS", 5 + 24, 2) is null && vuelto.Valor("_FUERZAS", 5 + 23, 2) is not null,
            r.Estado + " " + T(vuelto.Valor("ETABS", 17, 2)) + " " + T(vuelto.Valor("ETABS", 15, 25)));

        // Por la otra vía (GetLabelNameList no responde: el piso de cada paño, uno por uno), lo mismo.
        Modelo(Muros, Otros);
        ModeloFalsoDeMuros.FallarGetLabelNameList = true;
        var otraVia = Path.Combine(salida, "muros-otra-via.xlsx");
        File.Copy(plantilla, otraVia, overwrite: true);
        var c2 = LibroCalculo.Abrir(otraVia);
        var r3 = MacrosDelLibro.Leer(otraVia).Correr(MacrosDeCadLink.LeerMuros, c2, LibroConFormato.Abrir(otraVia), otraVia, new Anfitrion(), "ETABS");
        var distintos = Enumerable.Range(0, 8).SelectMany(i => Enumerable.Range(2, 14).Where(c => !Igual(c2.Valor("ETABS", 15 + i, c), calc.Valor("ETABS", 15 + i, c)))
            .Select(c => $"{LibroConFormato.NombreColumna(c)}{15 + i}")).ToList();
        Check($"si ETABS no da el piso de los paños de un jalón (GetLabelNameList), se piden uno por uno y sale lo mismo ({r3.Estado})",
            r3.Estado == EstadoMacro.Terminada && distintos.Count == 0, string.Join(", ", distintos.Take(8)));
    }

    // ------------------------------------------------------------------ más de 24 demandas

    private static void MasDe24(string plantilla, string salida)
    {
        Console.WriteLine("[muros] más demandas que renglones de COMBINACIONES: abajo y arriba por separado");
        const int extra = 4;
        var lista = Lista.Concat(Enumerable.Range(1, extra).Select(k => $"ENV{k}")).ToArray();
        var muros = Muros.Where(m => m.Pier == "M1").ToArray();
        Modelo(muros, extra: extra);
        var copia = Path.Combine(salida, "muros-28.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        Escribir(calc, "mc_etcombB", string.Join(", ", lista));
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, host, "ETABS");
        Check("con seis envolventes y dos de gravedad, la lectura dice que las seis tienen sismo", Txt(calc, "mc_etsis") == "ENVOL X DIN, ENVOL Y DIN, ENV1, ENV2, ENV3, ENV4", Txt(calc, "mc_etsis"));
        var r = macros.Correr(MacrosDeCadLink.CalcularMuros, calc, fmt, copia, host, "ETABS");
        var difs = new List<string>();
        var orden = new[] { "M1|N3", "M1|N2", "M1|N1" };

        for (var i = 0; i < orden.Length; i++)
        {
            var m = muros.First(x => x.Pier + "|" + x.Piso == orden[i]);
            var fila = Enumerable.Range(2, 14).Select(c => calc.Valor("ETABS", 15 + i, c)).ToArray();
            var d = Demandas(m, lista, extra);
            var esperado = AMano(plantilla, salida, fila, new[] { d.Where(x => x.Abajo).ToList(), d.Where(x => !x.Abajo).ToList() });

            for (var j = 0; j < 7; j++)
            {
                if (!Igual(calc.Valor("ETABS", 15 + i, 25 + j), esperado[j]))
                {
                    difs.Add($"{LibroConFormato.NombreColumna(25 + j)}{15 + i}: «{T(calc.Valor("ETABS", 15 + i, 25 + j))}» y a mano «{T(esperado[j])}»");
                }
            }
        }

        Check($"28 demandas por muro (14 abajo y 14 arriba): cada sección en su cálculo, y el resumen es lo peor de las dos escritas a mano ({r.Estado}, {r.Tiempo.TotalSeconds:0.0} s)",
            r.Estado == EstadoMacro.Terminada && difs.Count == 0, string.Join(" · ", difs.Take(4)));
    }

    // ------------------------------------------------------------------ los avisos

    private static void Avisos(string plantilla, string salida)
    {
        Console.WriteLine("[muros] avisos: sin análisis, ETABS cerrado, sin marca, ETABS que falla, combinaciones que faltan");
        var copia = Path.Combine(salida, "muros-avisos.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Modelo(Muros.Take(2));
        macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, new Anfitrion(), "ETABS");
        Check("(dos muros leídos para empezar)", T(calc.Valor("ETABS", 16, 2)).Length > 0);

        string Uno(Action antes)
        {
            antes();
            var h = new Anfitrion();
            macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, h, "ETABS");
            return string.Join(" | ", h.Mensajes);
        }

        bool SinCambio() => T(calc.Valor("ETABS", 15, 2)) == "M1" && T(calc.Valor("ETABS", 16, 2)) == "M10" && calc.Valor("ETABS", 17, 2) is null;

        var m1 = Uno(() =>
        {
            Modelo(Muros);
            Simulador.Bloqueado = false;
        });
        Check("con el modelo sin analizar: «El modelo no tiene resultados. Corra el análisis en ETABS.» y la hoja no cambia",
            m1 == "El modelo no tiene resultados. Corra el análisis en ETABS." && SinCambio(), m1);
        var m2 = Uno(() =>
        {
            Modelo(Muros);
            Simulador.Cerrado = true;
        });
        Check("con ETABS cerrado: «No se encontró ETABS abierto.» y la hoja no cambia", m2 == "No se encontró ETABS abierto." && SinCambio(), m2);
        var m3 = Uno(() => Modelo(Muros.Where(m => m.Secciones[0] == "MURO25"), notasDelMuro25: "MURO PRINCIPAL"));
        Check("sin ninguna sección con «MURO DE CONCRETO»: dice dónde se marca en ETABS, cuenta los que no la tienen y la hoja no cambia",
            m3.StartsWith("No se leyó ningún muro", StringComparison.Ordinal)
            && m3.Contains("Define > Section Properties > Wall Sections > la sección > Modify/Show Property > Notes", StringComparison.Ordinal)
            && m3.Contains("Piers con muros sin la marca (por pier y piso): MURO25: 3 · MURO25 y MURO25B: 1.", StringComparison.Ordinal) && SinCambio(), m3);
        var m4 = Uno(() =>
        {
            Modelo(Muros);
            ModeloFalsoDeFuerzas.FallarPierForce = true;
            ModeloFalsoDeFuerzas.Seleccionados.Add(EnvY);
        });
        Check("si ETABS falla a media lectura (PierForce), lo dice, ETABS se queda con sus unidades (Ton-m) y su selección, y la hoja no cambia",
            m4.StartsWith("No se pudo leer el modelo de ETABS (error 1004: ETABS no dio las fuerzas de los piers (Results.PierForce))", StringComparison.Ordinal)
            && Simulador.Unidades == eUnits.Ton_m_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { EnvY }) && SinCambio(), m4);

        // El grupo A: dos de sus combinaciones no existen en el modelo; se dicen y se leen las demás.
        Modelo(Muros.Take(2));
        Escribir(calc, "mc_etgrupo", "A");
        var h5 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, h5, "ETABS");
        var m5 = h5.Mensajes.LastOrDefault() ?? string.Empty;
        Check("con el grupo A, las que no existen («1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX») se dicen y los muros se leen con las envolventes (8 renglones cada uno)",
            m5.Contains("No existen en el modelo (se omiten):", StringComparison.Ordinal) && m5.Contains("1.5 CM + 1.7 CVMAX", StringComparison.Ordinal)
            && m5.Contains("1.5 CARGA MAX", StringComparison.Ordinal) && m5.Contains("Fuerzas: 16 renglones", StringComparison.Ordinal), m5);

        // CALCULAR sin muros, y con un muro sin fuerzas (las de _FUERZAS borradas a mano).
        var vacia = Path.Combine(salida, "muros-vacia.xlsx");
        File.Copy(plantilla, vacia, overwrite: true);
        var cv = LibroCalculo.Abrir(vacia);
        var h6 = new Anfitrion();
        MacrosDelLibro.Leer(vacia).Correr(MacrosDeCadLink.CalcularMuros, cv, LibroConFormato.Abrir(vacia), vacia, h6, "ETABS");
        Check("CALCULAR con la hoja vacía: «La hoja ETABS no tiene muros. Pulse «LEER DE ETABS TODOS LOS MUROS DE CONCRETO».»",
            h6.Mensajes.SequenceEqual(new[] { "La hoja ETABS no tiene muros. Pulse «LEER DE ETABS TODOS LOS MUROS DE CONCRETO»." }), string.Join(" | ", h6.Mensajes));
        calc.Escribir("ETABS", 15, 2, "M99", out _);
        var h7 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.CalcularMuros, calc, fmt, copia, h7, "ETABS");
        var m7 = h7.Mensajes.LastOrDefault() ?? string.Empty;
        Check("un muro sin fuerzas en _FUERZAS no se calcula y se dice por qué; los demás sí",
            T(calc.Valor("ETABS", 15, 25)) == "NO SE CALCULÓ" && T(calc.Valor("ETABS", 15, 31)).Contains("_FUERZAS", StringComparison.Ordinal)
            && T(calc.Valor("ETABS", 16, 25)) is "CUMPLE" or "NO CUMPLE" && m7.Contains("No se calcularon:", StringComparison.Ordinal) && m7.Contains("M99 (N1)", StringComparison.Ordinal), m7);

        // Casos estáticos cuyo patrón se llama distinto: se ven los patrones que cargan (StaticLinear.GetLoads).
        // GRAV2 carga CMT (muerta y viva): sin sismo; SISEST carga SXE (un patrón de sismo): con sismo; RARA, un caso
        // que no contesta: no se sabe y se toma con sismo (se dice).
        Modelo(Muros.Take(1));
        ModeloFalsoDeFuerzas.Casos.AddRange(new[] { ("CMT", eLoadCaseType.LinearStatic, 4), ("SXE", eLoadCaseType.LinearStatic, 4), ("RAROC", eLoadCaseType.LinearStatic, 4) });
        ModeloFalsoDeFuerzas.Patrones.AddRange(new[] { ("CV2", eLoadPatternType.Live), ("SISMOX", eLoadPatternType.Quake) });
        ModeloFalsoDeMuros.CargasDeCasos["CMT"] = new() { ("Load", "CM", 1.0), ("Load", "CV2", 1.0) };
        ModeloFalsoDeMuros.CargasDeCasos["SXE"] = new() { ("Load", "SISMOX", 1.0) };
        ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
        {
            ("GRAV2", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CMT", 1.0) }),
            ("SISEST", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "CMT", 1.1), (eCNameType.LoadCase, "SXE", 1.0) }),
            ("RARA", 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "RAROC", 1.0) }),
        });

        foreach (var (combo, lugar) in new[] { ("GRAV2", "Bottom"), ("GRAV2", "Top"), ("SISEST", "Bottom"), ("SISEST", "Top"), ("RARA", "Bottom"), ("RARA", "Top") })
        {
            ModeloFalsoDeFuerzas.FuerzasDePiers.Add(new ModeloFalsoDeFuerzas.RenglonDePier("N1", "M10", combo, lugar, -90_000, 20_000, 100, 0, 10_000, 4_000_000));
        }

        Escribir(calc, "mc_etgrupo", "B");
        Escribir(calc, "mc_etcombB", "GRAV2, SISEST, RARA");
        var h9 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, h9, "ETABS");
        var m9 = h9.Mensajes.LastOrDefault() ?? string.Empty;
        Check("un caso estático con patrones de otro nombre: con sismo si alguno es de sismo (SISEST); sin sismo si ninguno (GRAV2); y uno que no se sabe se toma con sismo y se dice (RARA)",
            Txt(calc, "mc_etsis") == "SISEST, RARA" && m9.Contains("No se pudo saber si tienen sismo (se toman con sismo; corríjalo en «Combinaciones con sismo»): RARA.", StringComparison.Ordinal),
            Txt(calc, "mc_etsis") + " · " + m9);

        // La nota de Rev. Muros.Mampo: una sección de muro con «concreto» como nota también es de concreto;
        // «BLOCK DE CONCRETO» no (es mampostería).
        Modelo(Array.Empty<Muro>());
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MUROC", true, 25, "CONC250", " concreto "));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("BLOCK15", true, 15, "MAMPOSTERIA", "BLOCK DE CONCRETO"));
        ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier("M3", "N1", 0, 350, 25, 0, 0, 0, 320, "CONC250"));
        ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier("MB3", "N1", 0, 350, 15, 0, 0, 0, 320, "MAMPOSTERIA"));
        ModeloFalsoDeMuros.Pano("C1", "C1", "N1", "MUROC", "M3");
        ModeloFalsoDeMuros.Pano("C2", "C2", "N1", "BLOCK15", "MB3");

        foreach (var r in Renglones(new Muro("M3", "N1", new[] { "MURO25" }, 350, 80_000, 20_000, 5_000_000)))
        {
            ModeloFalsoDeFuerzas.FuerzasDePiers.Add(new ModeloFalsoDeFuerzas.RenglonDePier("N1", "M3", r.Combo, r.Lugar, r.P, r.V2, r.V3, r.T, r.M2, r.M3));
        }

        Escribir(calc, "mc_etcombB", "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX");
        var h8 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, h8, "ETABS");
        var m8 = h8.Mensajes.LastOrDefault() ?? string.Empty;
        Check("una sección de muro con la nota «concreto» (la de Rev. Muros.Mampo) también se lee; «BLOCK DE CONCRETO» no, y se cuenta sin la marca",
            m8.StartsWith("1 muro de concreto leído", StringComparison.Ordinal) && T(calc.Valor("ETABS", 15, 2)) == "M3" && calc.Valor("ETABS", 16, 2) is null
            && m8.Contains("1 muro (pier y piso) sin «MURO DE CONCRETO» (ni «CONCRETO») en las notas de su sección (BLOCK15: 1)", StringComparison.Ordinal), m8);
    }

    // ------------------------------------------------------------------ los botones, solo en ese libro

    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[muros] los botones de CadLink salen solo en el libro de muros de concreto");
        var conBotones = new List<string>();

        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            // CadLinkEtabs no cuenta: lo comparten los libros que leen de ETABS (también Rev. Muros.Mampo, con CadLinkMampo).
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x).Where(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloMuros + ".", StringComparison.Ordinal)).ToList();
            // CadLinkEtabs no cuenta: lo comparten los libros que leen de ETABS (columnas, zapatas aisladas, Conexiones de Acero,
            // Rev. Muros.Mampo); aquí cuenta el de muros.
            var m = MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloMuros);

            if (b.Count > 0 || m)
            {
                conBotones.Add(Path.GetFileName(ruta));
            }
        }

        Check($"de los libros de Plantillas/Hojas, solo MUROS DE CONCRETO ARMADO trae los botones y el módulo CadLinkMuros ({string.Join(" · ", conBotones)})",
            conBotones.SequenceEqual(new[] { Libro }));
        var copia = Path.Combine(salida, "MUROS (3).xlsx");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var etabs = botones.GetValueOrDefault("ETABS") ?? new List<BotonMacro>();
        Check($"en la copia con otro nombre también, en la hoja ETABS junto a la lectura ({string.Join(" · ", etabs.Select(x => $"{x.Texto} {LibroConFormato.NombreColumna(x.Columna1)}{x.Fila1}"))})",
            etabs.Count == 2 && etabs[0].Texto == "LEER DE ETABS TODOS LOS MUROS DE CONCRETO" && etabs[1].Texto == "CALCULAR TODOS LOS MUROS"
            && etabs.All(x => x.Fila1 == 5 && x.Columna1 > 10) && botones.Keys.All(k => k == "ETABS"));

        var f = ProyectoVba.Leer(copia);
        Check("el libro se reconoce por sus hojas y sus nombres definidos", MacrosDeCadLink.EsLibroDeMuros(f));
        f.Nombres.Remove("mc_etsis");
        Check("un libro al que le falta un nombre que usa el módulo (mc_etsis) no es el de muros: ni módulos ni botones",
            !MacrosDeCadLink.EsLibroDeMuros(f) && MacrosDeCadLink.Modulos(f).Count == 0 && MacrosDeCadLink.Botones(f, "ETABS", null).Count == 0);
        var g = ProyectoVba.Leer(copia);
        g.Hojas.Remove("_FUERZAS");
        Check("ni uno sin la hoja _FUERZAS", !MacrosDeCadLink.EsLibroDeMuros(g));
        Check("los nombres de sus macros son de CadLink (la App no se las pide a Excel)",
            MacrosDeCadLink.EsDeCadLink(MacrosDeCadLink.LeerMuros) && MacrosDeCadLink.EsDeCadLink("[0]!" + MacrosDeCadLink.CalcularMuros) && !MacrosDeCadLink.EsDeCadLink("LeerTrabesETABS"));
    }

    // ------------------------------------------------------------------ cuarenta muros

    private static void Cuarenta(string plantilla, string salida)
    {
        Console.WriteLine("[muros] cuarenta muros (cuánto tarda)");
        var muros = new List<Muro>();

        for (var p = 0; p < 10; p++)
        {
            foreach (var (piso, _, _) in Pisos)
            {
                muros.Add(new Muro($"M{p + 1}", piso, new[] { p % 2 == 0 ? "MURO25" : "MURO20" }, 250 + (25 * p), 60_000 + (8_000 * p), 20_000 + (4_000 * p), 8_000_000 + (2_000_000 * p)));
            }
        }

        muros.Add(new Muro("M11", "N1", new[] { "MURO25" }, 400, 100_000, 50_000, 30_000_000));
        muros.AddRange(Enumerable.Range(12, 9).Select(k => new Muro($"M{k}", "N2", new[] { "MURO25" }, 300, 50_000, 20_000, 10_000_000)));
        Modelo(muros, notasDelMuro25: "Muro de Concreto");
        var copia = Path.Combine(salida, "muros-cuarenta.xlsx");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr(MacrosDeCadLink.LeerMuros, calc, fmt, copia, host, "ETABS");
        var r2 = macros.Correr(MacrosDeCadLink.CalcularMuros, calc, fmt, copia, host, "ETABS");
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        calc.Guardar(copia);
        Console.WriteLine($"        LEER {r1.Tiempo.TotalSeconds:0.00} s ({r1.Pasos} instrucciones) · CALCULAR {r2.Tiempo.TotalSeconds:0.00} s ({r2.Pasos} instrucciones, "
                          + $"{r2.Tiempo.TotalSeconds / 40:0.00} s por muro) · guardar {reloj.Elapsed.TotalSeconds:0.00} s");
        Check($"40 muros: LEER en {r1.Tiempo.TotalSeconds:0.00} s y CALCULAR en {r2.Tiempo.TotalSeconds:0.00} s",
            r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("40 muros de concreto leídos", StringComparison.Ordinal))
            && host.Mensajes.Any(m => m.StartsWith("40 muros calculados", StringComparison.Ordinal)) && r1.Tiempo.TotalSeconds < 30 && r2.Tiempo.TotalSeconds < 120,
            string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0])));
    }
}
