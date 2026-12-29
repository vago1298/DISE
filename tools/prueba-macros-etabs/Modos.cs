using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Sap = SAP2000v1;

// ============================================================================
//  MODOS DE VIBRACION: LA EXTRACCION DE ETABS DEL LIBRO Y LA DE SAP2000 DE CADLINK
//
//  El mismo modelo chico (dos niveles: columnas y trabes, dos muros y dos losas, una de cinco
//  vertices; 13 nudos, 16 barras, 4 areas y 12 modos del caso «Modal», mas otro caso modal que no
//  se pide) en el ETABS de prueba y en el SAP2000 de prueba, cada uno con los campos de sus tablas.
//    - ETABS: los botones del libro, «Conectar Etabs» y «Extraer Modos» (ModConexion, ModExtraccion,
//      ModModelo, ModDiagnostico), como los corre CadLink.
//    - SAP2000: los botones de CadLink, «Conectar SAP2000» y «Extraer modos de SAP2000»
//      (CadLinkModos, que CadLink agrega en memoria al libro).
//  Lo que se espera de TBL_MODOS y de _DATOS (nudos, conectividad con sus indices, desplazamientos
//  por modo y contadores) se calcula aqui, del modelo, y no con el codigo del libro; y lo que deja
//  SAP2000 se compara celda por celda con lo que deja ETABS: tienen que tener la misma forma.
// ============================================================================

internal static class PruebaModos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal const string Libro = "MODOS DE VIBRACION.xlsm";

    // ------------------------------------------------------------------ el modelo (en metros)

    /// <summary>Base (1-4), N1 a 3.2 m (5-8), N2 a 6.4 m (9-12) y el 13 en el borde de la losa de N2.</summary>
    internal static readonly (string Nombre, string Piso, double X, double Y, double Z)[] Nudos =
    {
        ("1", "Base", 0, 0, 0), ("2", "Base", 6, 0, 0), ("3", "Base", 6, 5, 0), ("4", "Base", 0, 5, 0),
        ("5", "N1", 0, 0, 3.2), ("6", "N1", 6, 0, 3.2), ("7", "N1", 6, 5, 3.2), ("8", "N1", 0, 5, 3.2),
        ("9", "N2", 0, 0, 6.4), ("10", "N2", 6, 0, 6.4), ("11", "N2", 6, 5, 6.4), ("12", "N2", 0, 5, 6.4),
        ("13", "N2", 3, 5, 6.4),
    };

    /// <summary>Ocho columnas y ocho trabes.</summary>
    internal static readonly (string Nombre, string I, string J)[] Barras =
    {
        ("C1", "1", "5"), ("C2", "2", "6"), ("C3", "3", "7"), ("C4", "4", "8"),
        ("C5", "5", "9"), ("C6", "6", "10"), ("C7", "7", "11"), ("C8", "8", "12"),
        ("B1", "5", "6"), ("B2", "6", "7"), ("B3", "7", "8"), ("B4", "8", "5"),
        ("B5", "9", "10"), ("B6", "10", "11"), ("B7", "11", "13"), ("B8", "12", "9"),
    };

    /// <summary>Dos muros en x = 0 (uno por piso) y dos losas; la de N2 con cinco vertices.</summary>
    internal static readonly (string Nombre, string[] Nudos)[] Areas =
    {
        ("W1", new[] { "1", "4", "8", "5" }),
        ("F1", new[] { "5", "6", "7", "8" }),
        ("W2", new[] { "5", "8", "12", "9" }),
        ("F2", new[] { "9", "10", "11", "13", "12" }),
    };

    internal static readonly (string Nombre, bool Modal)[] Casos = { ("Dead", false), ("Live", false), ("Modal", true), ("Modal-Ritz", true), ("SX", false) };

    /// <summary>
    /// Los 12 modos de «Modal» (periodo, UX, UY, RZ; UZ, RX y RY chicos): dos traslacionales y uno
    /// torsional al principio, uno que no mueve masa (el 9) y el ultimo que ya casi no aporta.
    /// </summary>
    internal static readonly (int Numero, double T, double UX, double UY, double RZ)[] Modos =
    {
        (1, 0.452, 0.712, 0.0185, 0.021), (2, 0.418, 0.017, 0.705, 0.031), (3, 0.351, 0.024, 0.028, 0.689),
        (4, 0.142, 0.135, 0.004, 0.002), (5, 0.131, 0.003, 0.142, 0.005), (6, 0.112, 0.005, 0.006, 0.138),
        (7, 0.085, 0.051, 0.001, 0.001), (8, 0.079, 0.001, 0.056, 0.002), (9, 0.068, 0, 0, 0),
        (10, 0.061, 0.028, 0.002, 0.049), (11, 0.055, 0.006, 0.023, 0.003), (12, 0.049, 0.015, 0.0072, 0.028),
    };

    /// <summary>Tres modos de otro caso modal que no se pide: no pueden aparecer en la hoja.</summary>
    internal static readonly (int Numero, double T, double UX, double UY, double RZ)[] ModosRitz = { (1, 0.9, 0.5, 0.5, 0.5), (2, 0.8, 0.4, 0.4, 0.4), (3, 0.7, 0.1, 0.1, 0.1) };

    /// <summary>El desplazamiento de un nudo en un modo (dir 0 = UX, 1 = UY, 2 = UZ): crece con la altura; la base no se mueve.</summary>
    internal static double Despl(int modo, int nudo, int dir)
    {
        var n = Nudos[nudo];
        var h = n.Z / 6.4;
        var signo = modo % 2 == 0 ? -1 : 1;
        return dir switch
        {
            0 => Math.Round(signo * h * (0.01 + (0.001 * modo)) * (1 + (0.05 * n.X)), 9),
            1 => Math.Round(h * (0.02 - (0.0007 * modo)) * (1 + (0.03 * n.Y)), 9),
            _ => Math.Round(-h * 0.0001 * modo, 9),
        };
    }

    // ------------------------------------------------------------------ los dos programas de prueba

    /// <summary>El modelo en el ETABS de prueba (en cm, como lo guarda; sale en las unidades actuales).</summary>
    internal static void ModeloEnEtabs(eUnits unidades = eUnits.kgf_cm_C)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Simulador.Bloqueado = true;
        Simulador.Unidades = unidades;
        var m = ModeloFalsoDeFuerzas.Puntos;

        foreach (var n in Nudos)
        {
            m[n.Nombre] = (n.X * 100, n.Y * 100, n.Z * 100);
            ModeloFalsoDeFuerzas.PisoDeNudo[n.Nombre] = n.Piso;
        }

        foreach (var b in Barras)
        {
            var (i, j) = (Nudos.First(n => n.Nombre == b.I), Nudos.First(n => n.Nombre == b.J));
            ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra(b.Nombre, b.Nombre, j.Piso, "C40X40", b.I, b.J,
                i.X * 100, i.Y * 100, i.Z * 100, j.X * 100, j.Y * 100, j.Z * 100));
        }

        foreach (var a in Areas)
        {
            ModeloFalsoDeFuerzas.Areas.Add((a.Nombre, a.Nudos));
        }

        foreach (var c in Casos)
        {
            ModeloFalsoDeFuerzas.Casos.Add((c.Nombre, c.Modal ? ETABSv1.eLoadCaseType.Modal : ETABSv1.eLoadCaseType.LinearStatic, 4));
        }

        foreach (var (caso, modos) in new[] { ("Modal", Modos), ("Modal-Ritz", ModosRitz) })
        {
            foreach (var o in modos)
            {
                ModeloFalsoDeFuerzas.Modos.Add(new ModeloFalsoDeFuerzas.ModoFalso(caso, o.Numero, o.T, o.UX, o.UY, 0.0001 * o.Numero, 0.002, 0.003, o.RZ));

                for (var k = 0; k < Nudos.Length; k++)
                {
                    var f = caso == "Modal" ? 1 : 7;
                    ModeloFalsoDeFuerzas.DesplazamientosModales.Add(new ModeloFalsoDeFuerzas.DesplazamientoModal(caso, o.Numero, Nudos[k].Nombre,
                        f * Despl(o.Numero, k, 0), f * Despl(o.Numero, k, 1), f * Despl(o.Numero, k, 2)));
                }
            }
        }
    }

    /// <summary>El mismo modelo en el SAP2000 de prueba (en metros; sale en las unidades actuales).</summary>
    internal static void ModeloEnSap2000(Sap.eUnits unidades = Sap.eUnits.kip_in_F)
    {
        Sap.SimuladorSap.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.Unidades = unidades;

        foreach (var n in Nudos)
        {
            Sap.SimuladorSap.Nudos.Add((n.Nombre, n.X, n.Y, n.Z));
        }

        foreach (var b in Barras)
        {
            Sap.SimuladorSap.Barras.Add(b);
        }

        foreach (var a in Areas)
        {
            Sap.SimuladorSap.Areas.Add(a);
        }

        foreach (var c in Casos)
        {
            Sap.SimuladorSap.Casos.Add((c.Nombre, c.Modal ? Sap.eLoadCaseType.Modal : Sap.eLoadCaseType.LinearStatic));
        }

        foreach (var (caso, modos) in new[] { ("Modal", Modos), ("Modal-Ritz", ModosRitz) })
        {
            foreach (var o in modos)
            {
                Sap.SimuladorSap.Modos.Add((caso, o.Numero, o.T, o.UX, o.UY, 0.0001 * o.Numero, 0.002, 0.003, o.RZ));

                for (var k = 0; k < Nudos.Length; k++)
                {
                    var f = caso == "Modal" ? 1 : 7;
                    Sap.SimuladorSap.Desplazamientos.Add((caso, o.Numero, Nudos[k].Nombre, f * Despl(o.Numero, k, 0), f * Despl(o.Numero, k, 1), f * Despl(o.Numero, k, 2)));
                }
            }
        }
    }

    // ------------------------------------------------------------------ la prueba

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, Libro);
        SoloEnEseLibro(hojas, salida);
        var etabs = ConEtabs(plantilla, salida);
        var sap = ConSap2000(plantilla, salida);
        MismaForma(etabs, sap);
        Avisos(plantilla, salida);
    }

    /// <summary>Los botones de SAP2000 y su modulo salen solo en MODOS DE VIBRACION, en la hoja MODOS.</summary>
    private static void SoloEnEseLibro(string hojas, string salida)
    {
        Console.WriteLine("[modos] los botones de SAP2000 salen solo en el libro de modos");
        var con = new List<string>();

        foreach (var ruta in Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f))
        {
            var b = BotonesMacro.Leer(ruta).Values.SelectMany(x => x).Count(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloModos + ".", StringComparison.Ordinal));
            var m = ruta.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase) && MacrosDelLibro.Leer(ruta).Modulos.Any(x => x.Nombre == MacrosDeCadLink.ModuloModos);

            if (b > 0 || m)
            {
                con.Add(Path.GetFileName(ruta));
            }
        }

        Check($"de los libros de Plantillas/Hojas, solo MODOS DE VIBRACION trae los botones de SAP2000 y el módulo CadLinkModos ({string.Join(" · ", con)})",
            con.SequenceEqual(new[] { Libro }));

        var copia = Path.Combine(salida, "MODOS (2).xlsm");
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var botones = BotonesMacro.Leer(copia);
        var modos = botones.GetValueOrDefault("MODOS") ?? new List<BotonMacro>();
        var deEtabs = modos.FirstOrDefault(x => x.Nombre == "Boton_ExtraerModos");
        var nuevos = modos.Where(x => MacrosDeCadLink.EsDeCadLink(x.Macro)).ToList();
        var textos = string.Join(" · ", nuevos.Select(x => $"{x.Texto} ({LibroConFormato.NombreColumna(x.Columna1)}{x.Fila1}:{LibroConFormato.NombreColumna(x.Columna2)}{x.Fila2})"));
        Check($"en una copia con otro nombre también, en la hoja MODOS junto a los 9 del libro, a la altura de «Extraer Modos» y a su derecha, fuera del marco ({textos})",
            modos.Count == 11 && nuevos.Count == 2 && nuevos[0].Texto == "Conectar SAP2000" && nuevos[1].Texto == "Extraer modos de SAP2000"
            && deEtabs is not null && nuevos.All(x => x.Fila1 == deEtabs.Fila1 && x.Fila2 == deEtabs.Fila2 && x.Columna1 >= 16)
            && nuevos[0].Macro == MacrosDeCadLink.ConectarSap2000 && nuevos[1].Macro == MacrosDeCadLink.ExtraerModosSap2000
            && !botones.Where(kv => kv.Key != "MODOS").SelectMany(kv => kv.Value).Any(x => MacrosDeCadLink.EsDeCadLink(x.Macro)));

        var app = AppDeHoja.Armar(LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), "MODOS", "MODOS (2).xlsm", modos);
        var bloque = app.Bloques.FirstOrDefault(b => b.Botones.Any(x => x.Nombre == "Boton_ConectarETABS"));
        Check($"y en la app de la hoja MODOS, en el mismo apartado que «Conectar Etabs» ({bloque?.Titulo})",
            bloque is not null && bloque.Botones.Count(x => MacrosDeCadLink.EsDeCadLink(x.Macro)) == 2 && app.Botones.Count() == 11);

        var macros = MacrosDelLibro.Leer(copia);
        Check("CadLink corre los dos completos (Revisar no encuentra nada que pida Excel)",
            macros.Revisar(MacrosDeCadLink.ConectarSap2000) is null && macros.Revisar(MacrosDeCadLink.ExtraerModosSap2000) is null,
            (macros.Revisar(MacrosDeCadLink.ConectarSap2000) ?? string.Empty) + " / " + (macros.Revisar(MacrosDeCadLink.ExtraerModosSap2000) ?? string.Empty));
        Check("el módulo está en las macros en memoria y no en el archivo",
            macros.Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloModos) && ProyectoVba.Leer(copia).Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloModos)
            && macros.Fuentes.Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloModos));

        var f = new FuentesDelLibro();
        f.Hojas.AddRange(new[] { "MODOS", "_DATOS" });
        Check("un libro con las hojas MODOS y _DATOS pero sin las macros de modos no es el de modos", !MacrosDeCadLink.EsLibroDeModos(f) && MacrosDeCadLink.Modulos(f).Count == 0);
        var sinDatos = ProyectoVba.Leer(copia);
        sinDatos.Hojas.Remove("_DATOS");
        Check("ni el de modos sin la hoja _DATOS", !MacrosDeCadLink.EsLibroDeModos(sinDatos));
    }

    /// <summary>Lo que dejo una extraccion: el libro guardado, vuelto a abrir.</summary>
    private sealed record Resultado(string Ruta, LibroCalculo Calculo, LibroConFormato Formato, List<string> Mensajes);

    /// <summary>«Conectar Etabs» y «Extraer Modos» del libro, contra el ETABS de prueba.</summary>
    private static Resultado ConEtabs(string plantilla, string salida)
    {
        Console.WriteLine("[modos] ETABS: «Conectar Etabs» y «Extraer Modos» del libro");
        ModeloEnEtabs(eUnits.kgf_cm_C);
        var copia = Path.Combine(salida, "modos-etabs.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();

        var r1 = macros.Correr("Boton_ConectarETABS", calc, fmt, copia, host, "MODOS");
        Check($"«Conectar Etabs» terminó y dice lo del libro: {Primera(host.Mensajes)}",
            r1.Estado == EstadoMacro.Terminada && host.Mensajes.LastOrDefault()?.StartsWith("Conexion establecida.", StringComparison.Ordinal) == true
            && host.Mensajes.Last().Contains("5 casos de carga cargados en la lista", StringComparison.Ordinal), $"{r1.Estado} {r1.Mensaje} {r1.Donde}");
        Check("la lista de casos (LST_CASOS) trae los del modelo, en su orden",
            Enumerable.Range(0, 6).Select(i => T(calc.Valor("_DATOS", 3 + i, 1))).SequenceEqual(Casos.Select(c => c.Nombre).Append(string.Empty)));
        Check("y el estado dice «Conectado»", T(calc.Valor("MODOS", 20, 10)) == "Conectado");
        Check("ETABS volvió a sus unidades al terminar el botón (la macro lo deja en Ton-m; CadLink regresa kgf-cm)",
            Simulador.Unidades == eUnits.kgf_cm_C && host.Bitacora.Any(b => b.Contains("CadLink regresó ETABS a sus unidades (de Ton-m-C a kgf-cm-C)", StringComparison.Ordinal)),
            Simulador.Unidades + " · " + string.Join(" | ", host.Bitacora.Where(b => b.Contains("unidades", StringComparison.Ordinal))));

        host.Mensajes.Clear();
        var r2 = macros.Correr("Boton_ExtraerModos", calc, fmt, copia, host, "MODOS");
        Check($"«Extraer Modos» terminó ({r2.Pasos} instrucciones, {r2.Tiempo.TotalSeconds:0.00} s): {Primera(host.Mensajes)}",
            r2.Estado == EstadoMacro.Terminada && host.Mensajes.Count == 1 && host.Mensajes[0].StartsWith("12 modos extraidos correctamente.", StringComparison.Ordinal),
            $"{r2.Estado} {r2.Mensaje} {r2.Donde} · {string.Join(" | ", host.Mensajes)}");
        Check("y ETABS volvió a kgf-cm", Simulador.Unidades == eUnits.kgf_cm_C, Simulador.Unidades.ToString());
        Check("pidió las tablas solo del caso modal elegido (Modal), sin combinaciones",
            Simulador.CasosParaMostrar?.SequenceEqual(new[] { "Modal" }) == true && Simulador.CombinacionesParaMostrar?.Count == 0);

        var reloj = System.Diagnostics.Stopwatch.StartNew();
        calc.Guardar(copia);
        Console.WriteLine($"        guardar el libro: {reloj.Elapsed.TotalSeconds:0.00} s");
        Check("el xl/vbaProject.bin del libro guardado es idéntico byte por byte al de la plantilla", Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")));
        var res = new Resultado(copia, LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), host.Mensajes.ToList());
        Esperados("ETABS", res);
        return res;
    }

    /// <summary>«Conectar SAP2000» y «Extraer modos de SAP2000» de CadLink, contra el SAP2000 de prueba.</summary>
    private static Resultado ConSap2000(string plantilla, string salida)
    {
        Console.WriteLine("[modos] SAP2000: «Conectar SAP2000» y «Extraer modos de SAP2000» (CadLinkModos)");

        // ETABS abierto pero sin modelo, para que se note si algo se le pidiera a él.
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloEnSap2000(Sap.eUnits.kip_in_F);
        var copia = Path.Combine(salida, "modos-sap2000.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();

        var r1 = macros.Correr(MacrosDeCadLink.ConectarSap2000, calc, fmt, copia, host, "MODOS");
        Check($"«Conectar SAP2000» terminó: {Primera(host.Mensajes)}",
            r1.Estado == EstadoMacro.Terminada && host.Mensajes.LastOrDefault()?.StartsWith("Conexión establecida con SAP2000.", StringComparison.Ordinal) == true
            && host.Mensajes.Last().Contains("5 casos de carga cargados en la lista", StringComparison.Ordinal), $"{r1.Estado} {r1.Mensaje} {r1.Donde}");
        Check("la lista de casos trae los de SAP2000 y el estado dice «Conectado (SAP2000)»",
            Enumerable.Range(0, 6).Select(i => T(calc.Valor("_DATOS", 3 + i, 1))).SequenceEqual(Casos.Select(c => c.Nombre).Append(string.Empty))
            && T(calc.Valor("MODOS", 20, 10)) == "Conectado (SAP2000)");

        host.Mensajes.Clear();
        var r2 = macros.Correr(MacrosDeCadLink.ExtraerModosSap2000, calc, fmt, copia, host, "MODOS");
        Check($"«Extraer modos de SAP2000» terminó ({r2.Pasos} instrucciones, {r2.Tiempo.TotalSeconds:0.00} s): {Primera(host.Mensajes)}",
            r2.Estado == EstadoMacro.Terminada && host.Mensajes.Count == 1 && host.Mensajes[0].StartsWith("12 modos extraídos de SAP2000.", StringComparison.Ordinal),
            $"{r2.Estado} {r2.Mensaje} {r2.Donde} · {string.Join(" | ", host.Mensajes)}");
        Check("leyó en Ton-m (las coordenadas en metros, como de ETABS) y SAP2000 volvió a sus unidades (kip-in)",
            Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F, Sap.SimuladorSap.Unidades.ToString());
        Check("pidió las tablas solo del caso Modal", Sap.SimuladorSap.CasosParaMostrar?.SequenceEqual(new[] { "Modal" }) == true);
        Check("nunca le pidió nada a ETABS ni guardó en SAP2000", Sap.SimuladorSap.Guardados.Count == 0 && Simulador.CasosParaMostrar is null);

        calc.Guardar(copia);
        Check("el xl/vbaProject.bin guardado es idéntico al de la plantilla (CadLinkModos no se escribe en el libro)",
            Parte(copia, "xl/vbaProject.bin").SequenceEqual(Parte(plantilla, "xl/vbaProject.bin")) && ProyectoVba.Leer(copia).Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloModos));
        var res = new Resultado(copia, LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), host.Mensajes.ToList());
        Esperados("SAP2000", res);
        return res;
    }

    /// <summary>TBL_MODOS y _DATOS contra lo calculado aqui del modelo.</summary>
    private static void Esperados(string programa, Resultado r)
    {
        var c = r.Calculo;

        // TBL_MODOS (D30:M129): modo, periodo, UX, UY, RZ, sumas y tipo; los demas renglones vacios y ocultos.
        double sx = 0, sy = 0;
        var malos = new List<string>();

        for (var i = 0; i < Modos.Length; i++)
        {
            var o = Modos[i];
            (sx, sy) = (sx + o.UX, sy + o.UY);
            var fila = 30 + i;
            var tipo = o.UX >= o.UY && o.UX >= o.RZ ? "Traslacional X" : o.UY >= o.UX && o.UY >= o.RZ ? "Traslacional Y" : "Torsional";
            var esperado = new object[] { (double)o.Numero, o.T, o.UX, o.UY, o.RZ, sx, sy, tipo };

            for (var k = 0; k < esperado.Length; k++)
            {
                if (!Igual(c.Valor("MODOS", fila, 4 + k), esperado[k]))
                {
                    malos.Add($"{LibroConFormato.NombreColumna(4 + k)}{fila} = {T(c.Valor("MODOS", fila, 4 + k))} (se esperaba {T(esperado[k])})");
                }
            }
        }

        var vacios = Enumerable.Range(30 + Modos.Length, 100 - Modos.Length).All(f => Enumerable.Range(4, 10).All(k => c.Valor("MODOS", f, k) is null));
        var ocultas = r.Formato.Hoja("MODOS")!.FilasOcultas;
        Check($"{programa}: TBL_MODOS con los 12 modos (modo, periodo, UX, UY, RZ, ΣUX, ΣUY, tipo), calculados aparte del modelo",
            malos.Count == 0, string.Join("; ", malos.Take(5)));
        Check($"{programa}: lo demás de TBL_MODOS vacío y oculto (renglones 42 a 129), los 12 a la vista",
            vacios && Enumerable.Range(42, 88).All(ocultas.Contains) && !Enumerable.Range(30, 12).Any(ocultas.Contains));

        // Los fundamentales y el diagnostico (con las cuentas del modelo).
        var fundamental = Modos.OrderByDescending(o => o.T).First();
        var maxX = Modos.OrderByDescending(o => o.UX).First();
        var maxY = Modos.OrderByDescending(o => o.UY).First();
        var maxR = Modos.OrderByDescending(o => o.RZ).First();
        Check($"{programa}: fundamentales X = {T(c.Valor("MODOS", 147, 10))}, Y = {T(c.Valor("MODOS", 148, 10))}, torsional = {T(c.Valor("MODOS", 149, 10))}",
            Igual(c.Valor("MODOS", 147, 10), (double)maxX.Numero) && Igual(c.Valor("MODOS", 148, 10), (double)maxY.Numero) && Igual(c.Valor("MODOS", 149, 10), (double)maxR.Numero));
        var resumen = T(c.Valor("MODOS", 134, 3));
        var objetivo = Acumulado(0.8);
        Check($"{programa}: el diagnóstico trae el fundamental, las sumas y dónde se alcanza el 80 % ({resumen[..Math.Min(70, resumen.Length)]}…)",
            resumen.StartsWith($"El modo fundamental es el modo {fundamental.Numero}, traslacional x, con un periodo de {fundamental.T.ToString("0.000", Inv)} s.", StringComparison.Ordinal)
            && resumen.Contains($"Con {Modos.Length} modos se alcanza {(sx * 100).ToString("0.0", Inv)} % de masa participativa en X y {(sy * 100).ToString("0.0", Inv)} % en Y.", StringComparison.Ordinal)
            && Enumerable.Range(137, 6).Select(f => T(c.Valor("MODOS", f, 3))).Contains($"La masa participativa objetivo se alcanza en el modo {objetivo.X} para X y en el modo {objetivo.Y} para Y.")
            && Enumerable.Range(137, 6).Any(f => T(c.Valor("MODOS", f, 3)).StartsWith("El modo 9 no moviliza masa", StringComparison.Ordinal)),
            resumen + " | " + string.Join(" | ", Enumerable.Range(137, 6).Select(f => T(c.Valor("MODOS", f, 3)))));

        // _DATOS: nudos (C:F), conectividad (H:R), desplazamientos (T:DE, tres por modo) y contadores (ES).
        var nudos = new List<string>();

        for (var i = 0; i < Nudos.Length; i++)
        {
            var n = Nudos[i];

            if (T(c.Valor("_DATOS", 3 + i, 3)) != n.Nombre || !Cerca(c.Valor("_DATOS", 3 + i, 4), n.X) || !Cerca(c.Valor("_DATOS", 3 + i, 5), n.Y) || !Cerca(c.Valor("_DATOS", 3 + i, 6), n.Z))
            {
                nudos.Add($"renglón {3 + i}: {T(c.Valor("_DATOS", 3 + i, 3))} {T(c.Valor("_DATOS", 3 + i, 4))} {T(c.Valor("_DATOS", 3 + i, 5))} {T(c.Valor("_DATOS", 3 + i, 6))}");
            }
        }

        Check($"{programa}: DAT_NUDOS con los 13 nudos (nombre y x, y, z en metros), y nada de lo que traía la plantilla (457 nudos)",
            nudos.Count == 0 && Enumerable.Range(3 + Nudos.Length, 460).All(f => Enumerable.Range(3, 4).All(k => c.Valor("_DATOS", f, k) is null)), string.Join("; ", nudos.Take(4)));

        int Indice(string nudo) => Array.FindIndex(Nudos, n => n.Nombre == nudo) + 1;
        var conex = new List<string>();
        var esperadas = Barras.Select(b => new double[] { 1, 0, 2, Indice(b.I), Indice(b.J) })
            .Concat(Areas.Select(a => new double[] { 2, a.Nudos.Select(x => Nudos[Indice(x) - 1].Z).Distinct().Count() > 1 ? 1 : 0, a.Nudos.Length }
                .Concat(a.Nudos.Select(x => (double)Indice(x))).ToArray())).ToList();

        for (var i = 0; i < esperadas.Count; i++)
        {
            for (var k = 0; k < 11; k++)
            {
                var v = c.Valor("_DATOS", 3 + i, 8 + k);
                var ok = k < esperadas[i].Length ? Igual(v, esperadas[i][k]) : v is null;

                if (!ok)
                {
                    conex.Add($"{LibroConFormato.NombreColumna(8 + k)}{3 + i} = {T(v)}");
                }
            }
        }

        Check($"{programa}: DAT_CONEX con las 16 barras (tipo 1, 2 vértices) y las 4 áreas (tipo 2: los muros con EsMuro = 1, la losa de 5 vértices), por índice de nudo",
            conex.Count == 0 && Enumerable.Range(3 + esperadas.Count, 700).All(f => Enumerable.Range(8, 11).All(k => c.Valor("_DATOS", f, k) is null)), string.Join("; ", conex.Take(5)));

        var despl = new List<string>();

        for (var i = 0; i < Nudos.Length; i++)
        {
            for (var m = 0; m < Modos.Length; m++)
            {
                for (var d = 0; d < 3; d++)
                {
                    var v = c.Valor("_DATOS", 3 + i, 20 + (m * 3) + d);

                    if (!Cerca(v, Despl(m + 1, i, d)))
                    {
                        despl.Add($"{LibroConFormato.NombreColumna(20 + (m * 3) + d)}{3 + i} = {T(v)} (se esperaba {Despl(m + 1, i, d).ToString("R", Inv)})");
                    }
                }
            }
        }

        Check($"{programa}: DAT_DESPL con UX, UY y UZ de cada nudo en cada uno de los 12 modos (del caso Modal, no del otro), y vacío después del modo 12",
            despl.Count == 0 && Enumerable.Range(3, Nudos.Length + 450).All(f => Enumerable.Range(20 + (3 * Modos.Length), 90 - (3 * Modos.Length)).All(k => c.Valor("_DATOS", f, k) is null))
            && Enumerable.Range(3 + Nudos.Length, 450).All(f => Enumerable.Range(20, 36).All(k => c.Valor("_DATOS", f, k) is null)),
            string.Join("; ", despl.Take(4)));
        Check($"{programa}: N_NUDOS = 13, N_CONEX = 20, N_MODOS_GUARDADOS = 12, y el dibujo guardado invalidado (VIS_MODO_DIBUJADO = 0)",
            Igual(c.Valor("_DATOS", 9, 149), 13.0) && Igual(c.Valor("_DATOS", 10, 149), 20.0) && Igual(c.Valor("_DATOS", 11, 149), 12.0) && Igual(c.Valor("_DATOS", 8, 149), 0.0),
            $"{T(c.Valor("_DATOS", 9, 149))} {T(c.Valor("_DATOS", 10, 149))} {T(c.Valor("_DATOS", 11, 149))} {T(c.Valor("_DATOS", 8, 149))}");
    }

    /// <summary>Lo que deja SAP2000 tiene la misma forma que lo que deja ETABS: celda por celda, renglones ocultos y listas.</summary>
    private static void MismaForma(Resultado etabs, Resultado sap)
    {
        Console.WriteLine("[modos] lo de SAP2000 tiene la misma forma que lo de ETABS");
        var distintas = new List<string>();

        foreach (var (hoja, rango) in new[] { ("MODOS", new RangoCeldas(1, 1, 200, 16)), ("_DATOS", new RangoCeldas(1, 1, 720, 150)) })
        {
            var a = etabs.Calculo.Valores(hoja, rango);
            var b = sap.Calculo.Valores(hoja, rango);

            foreach (var k in a.Keys.Union(b.Keys))
            {
                // El estado de la conexión dice a qué programa: es lo único que tiene que ser distinto.
                if (hoja == "MODOS" && k == (20, 10))
                {
                    continue;
                }

                if (!Igual(a.GetValueOrDefault(k), b.GetValueOrDefault(k)))
                {
                    distintas.Add($"{hoja}!{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}: {T(a.GetValueOrDefault(k))} / {T(b.GetValueOrDefault(k))}");
                }
            }
        }

        Check($"MODOS (B1:P200) y _DATOS (A1:ET720) quedan igual con SAP2000 que con ETABS, celda por celda, salvo el estado de la conexión ({distintas.Count} distintas)",
            distintas.Count == 0, string.Join("; ", distintas.Take(6)));
        Check("con los mismos renglones ocultos en MODOS",
            etabs.Formato.Hoja("MODOS")!.FilasOcultas.OrderBy(f => f).SequenceEqual(sap.Formato.Hoja("MODOS")!.FilasOcultas.OrderBy(f => f)));
        var va = Validaciones(etabs.Ruta);
        Check($"y las mismas listas (la del caso modal y la del modo a visualizar, 1 a 12): {va.Length} caracteres de <dataValidations>",
            va == Validaciones(sap.Ruta) && va.Contains("sqref=\"J10:J10\"><formula1>LST_CASOS<", StringComparison.Ordinal)
            && va.Contains("sqref=\"J153:J153\"><formula1>&quot;1,2,3,4,5,6,7,8,9,10,11,12&quot;<", StringComparison.Ordinal));
    }

    /// <summary>Los avisos con SAP2000 cerrado y con un caso modal que no existe: la hoja no cambia.</summary>
    private static void Avisos(string plantilla, string salida)
    {
        Console.WriteLine("[modos] SAP2000 cerrado y caso que no existe");
        var copia = Path.Combine(salida, "modos-avisos.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var antes = calc.Valores("MODOS", new RangoCeldas(30, 4, 41, 11));

        ModeloEnSap2000();
        Sap.SimuladorSap.Abierto = false;
        var h1 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.ConectarSap2000, calc, fmt, copia, h1, "MODOS");
        Check($"con SAP2000 cerrado, «Conectar SAP2000» dice «{Primera(h1.Mensajes)}» y el estado «Sin conexion»",
            h1.Mensajes.Count == 1 && h1.Mensajes[0].StartsWith("No se detectó SAP2000.", StringComparison.Ordinal) && T(calc.Valor("MODOS", 20, 10)) == "Sin conexion");
        var h2 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.ExtraerModosSap2000, calc, fmt, copia, h2, "MODOS");
        Check($"y «Extraer modos de SAP2000» dice «{Primera(h2.Mensajes)}» y no toca la tabla",
            h2.Mensajes.Count == 1 && h2.Mensajes[0].StartsWith("No hay conexión con SAP2000.", StringComparison.Ordinal) && Iguales(antes, calc.Valores("MODOS", new RangoCeldas(30, 4, 41, 11))));

        ModeloEnSap2000();
        calc.Escribir("MODOS", 10, 10, "NO EXISTE", out _);
        var h3 = new Anfitrion();
        macros.Correr(MacrosDeCadLink.ExtraerModosSap2000, calc, fmt, copia, h3, "MODOS");
        Check($"con un caso modal que no está en el modelo lo dice con el mensaje del libro, en SAP2000 («{Primera(h3.Mensajes)}»), y la tabla no cambia",
            h3.Mensajes.Count == 1 && h3.Mensajes[0].StartsWith("SAP2000 no devolvio datos modales.", StringComparison.Ordinal) && !h3.Mensajes[0].Contains("ETABS", StringComparison.Ordinal)
            && Iguales(antes, calc.Valores("MODOS", new RangoCeldas(30, 4, 41, 11))) && Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F,
            string.Join(" | ", h3.Mensajes));
    }

    // ------------------------------------------------------------------ apoyo

    /// <summary>En que modo se alcanza la fraccion de masa en X y en Y (con las sumas del modelo).</summary>
    private static (int X, int Y) Acumulado(double objetivo)
    {
        double sx = 0, sy = 0;
        int? kx = null, ky = null;

        foreach (var o in Modos)
        {
            (sx, sy) = (sx + o.UX, sy + o.UY);
            kx ??= sx >= objetivo ? o.Numero : null;
            ky ??= sy >= objetivo ? o.Numero : null;
        }

        return (kx ?? 0, ky ?? 0);
    }

    private static string Validaciones(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = new StreamReader(z.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var m = Regex.Match(s.ReadToEnd(), "<dataValidations\\b.*?</dataValidations>", RegexOptions.Singleline);
        return Regex.Replace(m.Value, " xr:uid=\"[^\"]*\"", string.Empty);
    }

    private static bool Iguales(Dictionary<(int Fila, int Columna), object?> a, Dictionary<(int Fila, int Columna), object?> b) =>
        a.Keys.Union(b.Keys).All(k => Igual(a.GetValueOrDefault(k), b.GetValueOrDefault(k)));

    private static string Primera(IEnumerable<string> mensajes) => (mensajes.LastOrDefault() ?? "(sin cuadro)").Split('\n')[0].Trim();

    internal static string T(object? v) => v switch
    {
        null => string.Empty,
        double d => d.ToString("R", Inv),
        _ => Convert.ToString(v, Inv)?.Trim() ?? string.Empty,
    };

    private static bool Cerca(object? v, double esperado) => v is double d && Math.Abs(d - esperado) <= 1e-9 * Math.Max(1, Math.Abs(esperado));

    internal static bool Igual(object? a, object? b) => (a, b) switch
    {
        (null, null) => true,
        (double x, double y) => Math.Abs(x - y) <= 1e-12 * Math.Max(1, Math.Abs(y)),
        (string x, string y) => x == y,
        _ => T(a) == T(b) && a?.GetType() == b?.GetType(),
    };

    internal static byte[] Parte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}
