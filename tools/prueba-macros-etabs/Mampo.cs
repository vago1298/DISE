using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LAS MACROS DE ETABS DEL LIBRO Rev. Muros.Mampo, CORRIDAS POR CADLINK CONTRA EL ETABS DE PRUEBA
//
//  Lo primero que necesita un boton «LEER TODO DE ETABS» para este libro: que sus macros, sin tocarlas,
//  corran en el interprete de CadLink. Un modelo de dos pisos (PB y N1) con un muro de mamposteria en X
//  (M1X, 4 m) y uno de concreto en Y (M1Y, 3 m), con las secciones marcadas en sus notas como las marca
//  el libro («MURO DE MAMPOSTERIA», «CONCRETO»):
//    - «Actualizar_LongitudMuros» (boton 2 del PANEL): longitud y altura de cada pier por piso en la
//      hoja LONGITUD DE MUROS;
//    - «Actualizar_DIN_B» (boton 3, grupo B, analisis dinamico): P, V2 y M3 criticos (el maximo absoluto,
//      arriba y abajo, de las cuatro combinaciones del grupo B), material y espesor en ELEM. MECA.; luego
//      los antepechos (no hay) y «actualizar filas».
//  Lo esperado se calcula aqui de las fuerzas del modelo. Una combinacion del grupo A con fuerzas diez
//  veces mayores no debe usarse, y ETABS tiene que quedar en las unidades del usuario.
// ============================================================================

internal static class PruebaMampo
{
    private const string Libro = "Rev. Muros.Mampo.xlsm";

    // Las cuatro combinaciones de ExportarElemMecanicosB (grupo B), la de servicio de DATOS E53 y una del grupo A.
    private static readonly string[] GrupoB = { "1.3 CM + 1.5 CVMAX", "1.4 CARGA MAX", "ENVOL X DIN", "ENVOL Y DIN" };
    private const string Servicio = "CM + CVINST";
    private const string GrupoA = "1.5 CM + 1.7 CVMAX";

    // Los pisos (m) y los muros: pier, de abajo arriba sus pisos, extremos en planta (cm), sección.
    private static readonly (string Piso, double Elevacion, double Altura)[] Pisos = { ("PB", 3.0, 3.0), ("N1", 5.8, 2.8) };

    private static readonly (string Pier, double X0, double Y0, double X1, double Y1, string Seccion, string Notas, double Espesor)[] Muros =
    {
        ("M1X", 0, 0, 400, 0, "MAMPO15", "MURO DE MAMPOSTERIA", 15),
        ("M1Y", 0, 0, 0, 300, "MURO20", "CONCRETO", 20),
    };

    // Las macros del PANEL que van a ETABS, las de filas y las que llaman. Capturas_a_Word y Diagrama_PM_Todos no corren en
    // CadLink (Word y gráficas de Excel): se comprueba aparte que lo dice.
    private static readonly string[] DeEtabs =
    {
        "NombrarPier_Consolidado", "Actualizar_LongitudMuros", "Extract_WallLengths_SumByPier", "Actualizar_DIN_A", "Actualizar_DIN_B",
        "Actualizar_EST_A", "Actualizar_EST_B", "ExportarElemMecanicosA", "ExportarElemMecanicosB", "ExportarElemMecanicosESTA",
        "ExportarElemMecanicosESTB", "Actualizar_Antepechos", "AsignarSpandrel_Antepechos", "Distorsiones_ETABS", "ActualizarFilasMuros",
        "MostrarNiveles",
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        Console.WriteLine($"[{Libro}] las macros de ETABS del libro, en CadLink");
        var copia = Path.Combine(salida, Libro);
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var macros = MacrosDelLibro.Leer(copia);
        var noCorren = DeEtabs.Where(m => macros.Revisar(m) is not null).Select(m => $"{m}: {macros.Revisar(m)}").ToList();
        Check($"MacrosDelLibro.Revisar: CadLink corre completas las {DeEtabs.Length} macros del PANEL (las de ETABS y las de filas) y las que llaman", noCorren.Count == 0, string.Join(" | ", noCorren));
        Check("y dice por qué no corren «Capturas_a_Word» (Word) y «Diagrama_PM_Todos» (gráficas de Excel)",
            macros.Revisar("Capturas_a_Word") is not null && macros.Revisar("Diagrama_PM_Todos") is not null,
            $"{macros.Revisar("Capturas_a_Word")} / {macros.Revisar("Diagrama_PM_Todos")}");

        // ---- botón 2: longitud de muros
        Modelo();
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var host = new Anfitrion();
        var r = macros.Correr("Actualizar_LongitudMuros", calc, fmt, copia, host, "PANEL");
        Check($"«Actualizar_LongitudMuros» terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde}");
        Check("dijo lo mismo que en Excel: «Proceso completado. Muros X en filas 2-201 | Muros Y en filas 204+»",
            host.Mensajes.FirstOrDefault() == "Proceso completado. Muros X en filas 2-201 | Muros Y en filas 204+", string.Join(" | ", host.Mensajes));

        const string Lon = "LONGITUD DE MUROS";
        string V(string hoja, int fila, int col) => calc.Valor(hoja, fila, col) is { } v ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty : "(vacía)";
        var x = $"{V(Lon, 2, 1)} {V(Lon, 2, 2)} × {V(Lon, 2, 3)} / {V(Lon, 2, 5)} {V(Lon, 2, 6)} × {V(Lon, 2, 7)}";
        Check($"LONGITUD DE MUROS, muros en X (fila 2, PB / N1): {x}", x == "M1X 4 × 3 / M1X 4 × 2.8");
        var y = $"{V(Lon, 204, 1)} {V(Lon, 204, 2)} × {V(Lon, 204, 3)} / {V(Lon, 204, 5)} {V(Lon, 204, 6)} × {V(Lon, 204, 7)}";
        Check($"y en Y (fila 204): {y}", y == "M1Y 3 × 3 / M1Y 3 × 2.8");
        Check("ETABS quedó en las unidades del usuario (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());

        // ---- botón 3, grupo B, dinámico
        Modelo();
        host = new Anfitrion();
        r = macros.Correr("Actualizar_DIN_B", calc, fmt, copia, host, "PANEL");
        Check($"«Actualizar_DIN_B» terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde}");
        var aviso = host.Mensajes.FirstOrDefault() ?? string.Empty;
        Check("«Exportacion completada» con 2 pisos sin la base, 1 muro en X, 1 en Y y las 4 combinaciones del grupo B",
            aviso.StartsWith("Exportacion completada.", StringComparison.Ordinal) && aviso.Contains("2 (sin BASE)") && aviso.Contains("Muros X       :  1")
            && aviso.Contains("Muros Y       :  1") && aviso.Contains("4 de 4"), aviso);
        Check("sin errores (los antepechos, que no hay, en silencio)", !host.Mensajes.Any(m => m.Contains("Error", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", host.Mensajes));
        Check("y «actualizar filas» cuenta un muro en X y uno en Y en PB y en 1N",
            host.Mensajes.LastOrDefault() is { } f && f.Contains("PB:  X = 1   Y = 1") && f.Contains("1N:  X = 1   Y = 1"), host.Mensajes.LastOrDefault() ?? string.Empty);

        const string Em = "ELEM. MECA.";
        Check("el encabezado de ELEM. MECA. dice GRUPO B (DATOS E16 saca de ahí el factor de carga 1.3)", V(Em, 1, 2).Contains("GRUPO B"), V(Em, 1, 2));

        for (var s = 0; s < Pisos.Length; s++)
        {
            foreach (var (m, fila) in new[] { (Muros[0], 6), (Muros[1], 207) })
            {
                var c = 2 + (10 * s);
                var e = Esperado(m.Pier, Pisos[s].Piso);
                var hoja = string.Join(" · ", Enumerable.Range(0, 9).Select(k => V(Em, fila, c + k)));
                var debe = string.Join(" · ", new[] { m.Pier, e.CP, F(e.P), e.CV, F(e.V2), e.CM, F(e.M3), m.Notas, F(m.Espesor) });
                Check($"ELEM. MECA. {m.Pier} en {Pisos[s].Piso}: {hoja}", hoja == debe, "se esperaba " + debe);
            }
        }

        Check("ETABS quedó en las unidades del usuario (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());
    }

    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static void Modelo()
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver
        Simulador.Pisos.AddRange(Pisos);

        foreach (var m in Muros)
        {
            ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea(m.Seccion, true, m.Espesor, m.Seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA", m.Notas));
        }

        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));

        foreach (var c in GrupoB.Append(Servicio).Append(GrupoA))
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, 0, new List<(eCNameType, string, double)>()));
        }

        var n = 0;

        foreach (var m in Muros)
        {
            for (var s = 0; s < Pisos.Length; s++)
            {
                n++;
                var (zb, zt) = (100 * (Pisos[s].Elevacion - Pisos[s].Altura), 100 * Pisos[s].Elevacion);
                var enX = m.Y0 == m.Y1;
                ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(m.Pier, Pisos[s].Piso, enX ? 0 : 90, enX ? m.X1 - m.X0 : m.Y1 - m.Y0, m.Espesor,
                    (m.X0 + m.X1) / 2, (m.Y0 + m.Y1) / 2, zb, zt, m.Seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA"));
                var p = new[] { $"P{n}a", $"P{n}b", $"P{n}c", $"P{n}d" };
                ModeloFalsoDeFuerzas.Puntos[p[0]] = (m.X0, m.Y0, zb);
                ModeloFalsoDeFuerzas.Puntos[p[1]] = (m.X1, m.Y1, zb);
                ModeloFalsoDeFuerzas.Puntos[p[2]] = (m.X1, m.Y1, zt);
                ModeloFalsoDeFuerzas.Puntos[p[3]] = (m.X0, m.Y0, zt);
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", Pisos[s].Piso, m.Seccion, m.Pier, "None", p);
                ModeloFalsoDeFuerzas.FuerzasDePiers.AddRange(Fuerzas(m.Pier, Pisos[s].Piso, enX));
            }
        }
    }

    /// <summary>
    /// Las fuerzas de un pier en un piso como las da PierForce (kg y kg·cm, P negativa en compresión), arriba y
    /// abajo: la gravedad con un renglón en cada lugar, cada envolvente con dos (máximo y mínimo); la mayor
    /// P en 1.4 CARGA MAX, el mayor cortante y momento en la envolvente de la dirección del muro (el mínimo,
    /// para que se vea que se escribe con su signo); la del grupo A, diez veces mayor.
    /// </summary>
    private static IEnumerable<ModeloFalsoDeFuerzas.RenglonDePier> Fuerzas(string pier, string piso, bool enX)
    {
        var g = (piso == "PB" ? 20_000.0 : 10_000.0) * (enX ? 1 : 1.5);

        foreach (var (lugar, k) in new[] { ("Top", 0.9), ("Bottom", 1.0) })
        {
            ModeloFalsoDeFuerzas.RenglonDePier R(string c, double p, double v2, double m3) => new(piso, pier, c, lugar, k * p, k * v2, 0.01 * g, 0, 0.5 * g, k * m3);
            yield return R(GrupoB[0], -1.3 * g, 0.04 * g, 9 * g);
            yield return R(GrupoB[1], -1.5 * g, 0.05 * g, 10 * g);
            var (fx, fy) = enX ? (1.0, 0.3) : (0.3, 1.0);
            yield return R(GrupoB[2], -0.9 * g, fx * 0.50 * g, fx * 70 * g);
            yield return R(GrupoB[2], -1.1 * g, -fx * 0.52 * g, -fx * 72 * g);
            yield return R(GrupoB[3], -0.9 * g, fy * 0.50 * g, fy * 70 * g);
            yield return R(GrupoB[3], -1.1 * g, -fy * 0.52 * g, -fy * 72 * g);
            yield return R(Servicio, -1.0 * g, 0.03 * g, 6 * g);
            yield return R(GrupoA, -15 * g, 5 * g, 700 * g);
        }
    }

    /// <summary>Lo que ELEM. MECA. tiene que decir de un pier en un piso: P, V2 y M3 de mayor valor absoluto (con su signo y su combinación) de las del grupo B.</summary>
    private static (string CP, double P, string CV, double V2, string CM, double M3) Esperado(string pier, string piso)
    {
        var rs = ModeloFalsoDeFuerzas.FuerzasDePiers.Where(r => r.Pier == pier && r.Piso == piso && GrupoB.Contains(r.Combinacion)).ToList();
        var p = rs.OrderByDescending(r => Math.Abs(r.P)).First();
        var v = rs.OrderByDescending(r => Math.Abs(r.V2)).First();
        var m = rs.OrderByDescending(r => Math.Abs(r.M3)).First();
        return (p.Combinacion, p.P, v.Combinacion, v.V2, m.Combinacion, m.M3);
    }
}
