using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Sap = SAP2000v1;

// ============================================================================
//  DESPLAZAMIENTOS HORIZONTALES: «LEER DESPLAZAMIENTOS DE ETABS / SAP2000» (RONDA 22)
//
//  El boton de CadLink de la vista de DESPLAZAMIENTOS HORIZONTALES (CadLinkDesplazamientos.bas, que CadLink agrega en memoria al libro
//  de sismo) contra el ETABS y el SAP2000 de prueba, con el modelo chico de los modos (13 nudos, 16 barras, 2 muros y 2 losas):
//    - ETABS con los casos de espectro SX_DIN y SY_DIN (StepType «Max») y las combinaciones SERVICIO X y SERVICIO Y (Max y Min):
//      cada nudo con el valor de mayor magnitud (con su signo), en mm; la geometria en m; por el grupo «All» y, sin el, nudo por
//      nudo (lo mismo); ETABS vuelve a sus unidades y a los casos que tenia seleccionados para la salida;
//    - lo guardado esta en la parte de CadLink de la copia (customXml), y no en una hoja: las hojas, el vbaProject.bin y la
//      plantilla no cambian;
//    - los nombres: variantes («SERVICIO_X», «SERVX», «SX DIN»), el que se escribe en la vista y el que falta (el cuadro dice cuales
//      hay); ninguno: no se guarda nada;
//    - una falla de la API (una excepcion, «COM target does not implement IDispatch») se dice en el cuadro, sin tronar, y ETABS
//      vuelve a sus unidades; sin ETABS abierto o con el modelo sin analizar, se dice;
//    - SAP2000 (sus combinaciones y sus unidades kip-in).
// ============================================================================

internal static class PruebaDesplazamientos
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Hoja = MacrosDeCadLink.HojaDeDesplazamientos;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    /// <summary>El desplazamiento de un nudo de prueba en un papel (cm): crece con la altura, X o Y segun el caso; la base no se mueve.</summary>
    internal static (double U1, double U2, double U3, double R3) Despl(string rol, int nudo)
    {
        var n = PruebaModos.Nudos[nudo];
        var h = n.Z / 6.4;
        var f = rol.StartsWith("colapso", StringComparison.Ordinal) ? 2.4 : 0.35;
        var x = rol.EndsWith("x", StringComparison.Ordinal);
        var principal = Math.Round(f * h * (1 + (0.02 * (x ? n.Y : n.X))), 6);
        var otra = Math.Round(0.1 * f * h, 6);
        return x ? (principal, otra, -0.001 * h, 0.0002 * h) : (otra, principal, -0.001 * h, -0.0002 * h);
    }

    private static readonly (string Rol, string Nombre, bool Combo)[] DelModelo =
    {
        ("servicio-x", "SERVICIO X", true), ("servicio-y", "SERVICIO Y", true), ("colapso-x", "SX_DIN", false), ("colapso-y", "SY_DIN", false),
    };

    /// <summary>El modelo de los modos en el ETABS de prueba, con los cuatro casos y sus desplazamientos (cm).</summary>
    private static void ModeloEnEtabs(IReadOnlyList<(string Rol, string Nombre, bool Combo)> casos, eUnits unidades = eUnits.kgf_cm_C)
    {
        PruebaModos.ModeloEnEtabs(unidades);
        ModeloFalsoDeAcero.Reiniciar();
        ModeloFalsoDeFuerzas.Casos.Add(("SX", ETABSv1.eLoadCaseType.LinearStatic, 4));

        foreach (var (rol, nombre, combo) in casos)
        {
            if (combo)
            {
                ModeloFalsoDeFuerzas.Combinaciones.Add((nombre, 0, new List<(eCNameType, string, double)> { (eCNameType.LoadCase, "SX", 1) }));
            }
            else
            {
                ModeloFalsoDeFuerzas.Casos.Add((nombre, ETABSv1.eLoadCaseType.ResponseSpectrum, 4));
            }

            for (var k = 0; k < PruebaModos.Nudos.Length; k++)
            {
                var (u1, u2, u3, r3) = Despl(rol, k);
                var nudo = PruebaModos.Nudos[k].Nombre;

                if (combo)
                {
                    // La envolvente: Max y Min; en el nudo 11 la Min es la de mayor magnitud (se guarda con su signo).
                    var fMin = nudo == "11" ? -1.5 : -0.5;
                    ModeloFalsoDeAcero.Desplazamientos.Add(new ModeloFalsoDeAcero.Desplazamiento(nudo, nombre, "Max", u1, u2, u3, 0, 0, r3));
                    ModeloFalsoDeAcero.Desplazamientos.Add(new ModeloFalsoDeAcero.Desplazamiento(nudo, nombre, "Min", fMin * u1, fMin * u2, fMin * u3, 0, 0, fMin * r3));
                }
                else
                {
                    ModeloFalsoDeAcero.Desplazamientos.Add(new ModeloFalsoDeAcero.Desplazamiento(nudo, nombre, "Max", Math.Abs(u1), Math.Abs(u2), Math.Abs(u3), 0, 0, Math.Abs(r3)));
                }
            }
        }

        // Lo que el usuario tenia seleccionado para la salida: tiene que quedar igual.
        ModeloFalsoDeFuerzas.Seleccionados.Clear();
        ModeloFalsoDeFuerzas.Seleccionados.Add("Dead");
    }

    /// <summary>Lo esperado de un nudo en un papel, mm (la envolvente con su signo).</summary>
    private static (double U1, double U2, double U3, double R3) Esperado(string rol, int k, bool combo)
    {
        var (u1, u2, u3, r3) = Despl(rol, k);
        var f = combo ? (PruebaModos.Nudos[k].Nombre == "11" ? -1.5 : 1) : 1;
        return combo ? (10 * f * u1, 10 * f * u2, 10 * f * u3, f * r3) : (10 * Math.Abs(u1), 10 * Math.Abs(u2), 10 * Math.Abs(u3), Math.Abs(r3));
    }

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static byte[] Parte(string ruta, string nombre)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(nombre)!.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static List<string> Partes(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        return z.Entries.Select(e => e.FullName).ToList();
    }

    private sealed record Corrida(string Copia, LibroCalculo Calculo, EstadoMacro Estado, string Mensaje, List<string> Mensajes);

    private static Corrida Correr(string plantilla, string salida, string nombre, string macro, Action<LibroCalculo>? antes = null)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        antes?.Invoke(calc);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r = macros.Correr(macro, calc, fmt, copia, host, Hoja);
        calc.Guardar(copia);
        return new Corrida(copia, LibroCalculo.Abrir(copia), r.Estado, (r.Mensaje ?? string.Empty) + " " + (r.Donde ?? string.Empty), host.Mensajes);
    }

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var plantilla = Path.Combine(hojas, LibroSismo);
        var hash = Hash(plantilla);
        salida = Path.Combine(salida, "desplazamientos");
        Directory.CreateDirectory(salida);

        Console.WriteLine("[desplazamientos] el módulo de CadLink va en memoria en el libro de sismo, y en ningún otro");
        var con = Directory.GetFiles(hojas, "*.xlsm").OrderBy(f => f)
            .Where(f => MacrosDelLibro.Leer(f).Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloDesplazamientos)).Select(Path.GetFileName).ToList();
        Check($"de los libros de Plantillas/Hojas, solo el de sismo trae CadLinkDesplazamientos ({string.Join(" · ", con)})", con.SequenceEqual(new[] { LibroSismo }));
        var macrosSismo = MacrosDelLibro.Leer(plantilla);
        Check("CadLink corre las dos macros completas (Revisar no encuentra nada que pida Excel)",
            macrosSismo.Revisar(MacrosDeCadLink.LeerDesplazamientosEtabs) is null && macrosSismo.Revisar(MacrosDeCadLink.LeerDesplazamientosSap2000) is null,
            (macrosSismo.Revisar(MacrosDeCadLink.LeerDesplazamientosEtabs) ?? string.Empty) + " / " + (macrosSismo.Revisar(MacrosDeCadLink.LeerDesplazamientosSap2000) ?? string.Empty));
        Check("y no están en el archivo (el proyecto de VBA del libro no cambia) ni agregan botones a la hoja",
            ProyectoVba.Leer(plantilla).Modulos.All(m => m.Nombre != MacrosDeCadLink.ModuloDesplazamientos)
            && !BotonesMacro.Leer(plantilla).Values.SelectMany(x => x).Any(b => b.Macro.StartsWith(MacrosDeCadLink.ModuloDesplazamientos, StringComparison.Ordinal)));

        // ------------------------------------------------------------ ETABS, por el grupo «All»
        Console.WriteLine("[desplazamientos] ETABS: SERVICIO X/Y (combinaciones, Max y Min) y SX_DIN/SY_DIN (espectro, Max), por el grupo «All»");
        ModeloEnEtabs(DelModelo);
        ModeloFalsoDeAcero.DesplazamientosPorGrupo = true;
        var e = Correr(plantilla, salida, "etabs-grupo.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        var msg = e.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"la macro terminó y dijo lo que leyó: {msg.Split('\n')[0].Trim()}", e.Estado == EstadoMacro.Terminada && e.Mensajes.Count == 1
            && msg.StartsWith("Desplazamientos leídos de ETABS", StringComparison.Ordinal) && msg.Contains("13 nudos, 16 barras y 4 áreas", StringComparison.Ordinal)
            && msg.Contains("«SERVICIO X» (combinación, envolvente", StringComparison.Ordinal) && msg.Contains("«SX_DIN» (caso, envolvente", StringComparison.Ordinal)
            && msg.Contains("kgf-cm", StringComparison.Ordinal) && msg.Contains("Prueba espectros.EDB", StringComparison.Ordinal), e.Estado + " " + e.Mensaje + " · " + msg);
        Check("ETABS volvió a sus unidades (kgf-cm) y a lo que tenía seleccionado para la salida (Dead)",
            Simulador.Unidades == eUnits.kgf_cm_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "Dead" }),
            Simulador.Unidades + " · " + string.Join(",", ModeloFalsoDeFuerzas.Seleccionados));
        Check("leyó los resultados en kN-m (metros), una llamada por caso (el grupo «All»)",
            ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count == 4 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kN_m_C),
            string.Join(",", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas));
        var d = e.Calculo.DesplazamientosLeidos(Hoja);
        Comparar("ETABS (grupo)", d, DelModelo);
        // La copia guardada sin leer nada (CadLink recalcula y escribe los valores de las hojas al guardar): las hojas tienen que ser esas.
        var sinLeer = Path.Combine(salida, "sin-leer.xlsm");
        File.Copy(plantilla, sinLeer, overwrite: true);
        LibroCalculo.Abrir(sinLeer).Guardar(sinLeer);
        var parteNueva = Partes(e.Copia).Where(p => p.StartsWith("customXml/item", StringComparison.Ordinal) && !p.Contains("Props", StringComparison.Ordinal))
            .FirstOrDefault(p => System.Text.Encoding.UTF8.GetString(Parte(e.Copia, p)).Contains(DesplazamientosDeEtabs.Urn, StringComparison.Ordinal));
        var hojasIguales = Partes(sinLeer).Where(p => p.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)).All(p => Parte(sinLeer, p).SequenceEqual(Parte(e.Copia, p)));
        Check($"en la parte de CadLink de la copia ({parteNueva}, con el urn de los desplazamientos), no en una hoja: las hojas son las de la copia guardada sin leer y el vbaProject.bin el de la plantilla",
            parteNueva is not null && !Partes(plantilla).Contains(parteNueva) && hojasIguales && Parte(plantilla, "xl/vbaProject.bin").SequenceEqual(Parte(e.Copia, "xl/vbaProject.bin")));
        var bytes = parteNueva is null ? 0 : Parte(e.Copia, parteNueva).Length;
        Console.WriteLine($"        la parte de CadLink: {bytes} bytes para 13 nudos y 4 casos");

        // ------------------------------------------------------------ ETABS, nudo por nudo
        Console.WriteLine("[desplazamientos] ETABS sin el grupo «All»: nudo por nudo, lo mismo");
        ModeloEnEtabs(DelModelo, eUnits.Ton_m_C);
        var e2 = Correr(plantilla, salida, "etabs-nudos.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Check("terminó y volvió a Ton-m; 13 llamadas por caso (ObjectElm)", e2.Estado == EstadoMacro.Terminada && Simulador.Unidades == eUnits.Ton_m_C
            && ModeloFalsoDeAcero.LlamadasDeDesplazamientos == 52, $"{e2.Estado} {Simulador.Unidades} {ModeloFalsoDeAcero.LlamadasDeDesplazamientos}");
        Comparar("ETABS (nudo por nudo)", e2.Calculo.DesplazamientosLeidos(Hoja), DelModelo);

        // ------------------------------------------------------------ las variantes y lo que falta
        Console.WriteLine("[desplazamientos] los nombres: variantes, el de la vista y el que falta");
        var variantes = new[] { ("servicio-x", "SERVICIO_X", true), ("servicio-y", "servy", true), ("colapso-x", "SX DIN", false), ("colapso-y", "OTRO", false) };
        ModeloEnEtabs(variantes);
        var v = Correr(plantilla, salida, "etabs-variantes.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        var mv = v.Mensajes.LastOrDefault() ?? string.Empty;
        var dv = v.Calculo.DesplazamientosLeidos(Hoja);
        Check("«SERVICIO_X», «servy» y «SX DIN» se toman por SERVICIO X, SERVICIO Y y SX_DIN (como están en el modelo)",
            dv is not null && dv.Casos.Select(c => c.Rol + "=" + c.Nombre).SequenceEqual(new[] { "servicio-x=SERVICIO_X", "servicio-y=servy", "colapso-x=SX DIN" }),
            string.Join(", ", dv?.Casos.Select(c => c.Rol + "=" + c.Nombre) ?? Array.Empty<string>()));
        Check("SY_DIN no está: el cuadro lo dice y dice qué casos y combinaciones hay en el modelo",
            mv.Contains("Colapso en Y: no hay un caso ni una combinación «SY_DIN»", StringComparison.Ordinal) && mv.Contains("Casos del modelo: ", StringComparison.Ordinal)
            && mv.Contains("OTRO", StringComparison.Ordinal) && mv.Contains("Combinaciones: SERVICIO_X, servy", StringComparison.Ordinal), mv);

        ModeloEnEtabs(variantes);
        var hojaDatos = Hoja;
        var v2 = Correr(plantilla, salida, "etabs-configurado.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs,
            c => c.Escribir(hojaDatos, LibroCalculo.FilaDeDatos, 14, "otro", out _));
        Check("con el nombre escrito en la vista («otro» para colapso en Y, en el dato de CadLink) se leen los cuatro",
            v2.Calculo.DesplazamientosLeidos(Hoja)?.Casos.Count == 4 && v2.Calculo.DesplazamientosLeidos(Hoja)?.Caso("colapso-y")?.Nombre == "OTRO"
            && v2.Calculo.Dato(Hoja, DesplazamientosDeEtabs.Roles[3].Dato) == "otro", string.Join(" | ", v2.Mensajes));

        ModeloEnEtabs(new[] { ("servicio-x", "A", true), ("servicio-y", "B", true), ("colapso-x", "C", false), ("colapso-y", "D", false) });
        var n = Correr(plantilla, salida, "etabs-ninguno.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Check("sin ninguno de los cuatro: lo dice, con los nombres que hay, y no guarda nada", n.Estado == EstadoMacro.Terminada
            && n.Mensajes.LastOrDefault()?.Contains("no está ninguno de los cuatro casos", StringComparison.Ordinal) == true
            && n.Calculo.DesplazamientosLeidos() is null && Simulador.Unidades == eUnits.kgf_cm_C, string.Join(" | ", n.Mensajes));

        // ------------------------------------------------------------ las fallas
        Console.WriteLine("[desplazamientos] las fallas de la API, ETABS cerrado y el modelo sin analizar");
        ModeloEnEtabs(DelModelo);
        ModeloFalsoDeAcero.DesplazamientosPorGrupo = true;
        ModeloFalsoDeAcero.FallarJointDispl = true;
        var f1 = Correr(plantilla, salida, "etabs-falla1.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Check("JointDispl lanza («COM target does not implement IDispatch»): el cuadro lo dice, la macro termina, no se guarda nada y ETABS vuelve a kgf-cm",
            f1.Estado == EstadoMacro.Terminada && f1.Mensajes.LastOrDefault()?.Contains("COM target does not implement IDispatch", StringComparison.Ordinal) == true
            && f1.Calculo.DesplazamientosLeidos() is null && Simulador.Unidades == eUnits.kgf_cm_C, f1.Estado + " " + f1.Mensaje + " " + string.Join(" | ", f1.Mensajes));

        ModeloEnEtabs(DelModelo);
        ModeloFalsoDeFuerzas.FallarCoordenadas = true;
        var f2 = Correr(plantilla, salida, "etabs-falla2.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Check("GetCoordCartesian lanza a la mitad: «No se pudieron leer los desplazamientos de ETABS: …IDispatch», sin tronar; ETABS vuelve a sus unidades y a su selección",
            f2.Estado == EstadoMacro.Terminada && f2.Mensajes.LastOrDefault()?.StartsWith("No se pudieron leer los desplazamientos de ETABS", StringComparison.Ordinal) == true
            && f2.Mensajes.Last().Contains("IDispatch", StringComparison.Ordinal) && f2.Calculo.DesplazamientosLeidos() is null
            && Simulador.Unidades == eUnits.kgf_cm_C && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "Dead" }), f2.Estado + " " + f2.Mensaje + " " + string.Join(" | ", f2.Mensajes));

        ModeloEnEtabs(DelModelo);
        Simulador.Bloqueado = false;
        var f3 = Correr(plantilla, salida, "etabs-sin-analisis.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Check("el modelo sin analizar (desbloqueado): lo dice y no guarda nada", f3.Mensajes.LastOrDefault()?.Contains("corre el análisis", StringComparison.Ordinal) == true
            && f3.Calculo.DesplazamientosLeidos() is null, string.Join(" | ", f3.Mensajes));

        ModeloEnEtabs(DelModelo);
        Simulador.Cerrado = true;
        var f4 = Correr(plantilla, salida, "etabs-cerrado.xlsm", MacrosDeCadLink.LeerDesplazamientosEtabs);
        Simulador.Cerrado = false;
        Check("sin ETABS abierto: «No se encontró ETABS abierto», sin tronar", f4.Estado == EstadoMacro.Terminada
            && f4.Mensajes.LastOrDefault()?.StartsWith("No se encontró ETABS abierto", StringComparison.Ordinal) == true, f4.Estado + " " + string.Join(" | ", f4.Mensajes));

        // ------------------------------------------------------------ SAP2000
        Console.WriteLine("[desplazamientos] SAP2000: las mismas combinaciones y casos, en kip-in");
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        PruebaModos.ModeloEnSap2000(Sap.eUnits.kip_in_F);
        Sap.ModeloSapDeAcero.Reiniciar();

        foreach (var (rol, nombre, combo) in DelModelo)
        {
            if (combo)
            {
                Sap.ModeloSapDeAcero.Combinaciones.Add(nombre);
            }
            else
            {
                Sap.SimuladorSap.Casos.Add((nombre, Sap.eLoadCaseType.ResponseSpectrum));
            }

            for (var k = 0; k < PruebaModos.Nudos.Length; k++)
            {
                var (u1, u2, u3, r3) = Despl(rol, k);
                var nudo = PruebaModos.Nudos[k].Nombre;

                if (combo)
                {
                    var fMin = nudo == "11" ? -1.5 : -0.5;
                    Sap.ModeloSapDeAcero.DesplazamientosCompletos.Add(new Sap.ModeloSapDeAcero.DesplazamientoCompleto(nudo, nombre, "Max", u1, u2, u3, r3));
                    Sap.ModeloSapDeAcero.DesplazamientosCompletos.Add(new Sap.ModeloSapDeAcero.DesplazamientoCompleto(nudo, nombre, "Min", fMin * u1, fMin * u2, fMin * u3, fMin * r3));
                }
                else
                {
                    Sap.ModeloSapDeAcero.DesplazamientosCompletos.Add(new Sap.ModeloSapDeAcero.DesplazamientoCompleto(nudo, nombre, "Max", Math.Abs(u1), Math.Abs(u2), Math.Abs(u3), Math.Abs(r3)));
                }
            }
        }

        var s = Correr(plantilla, salida, "sap2000.xlsm", MacrosDeCadLink.LeerDesplazamientosSap2000);
        var ms = s.Mensajes.LastOrDefault() ?? string.Empty;
        Check($"terminó con SAP2000: {ms.Split('\n')[0].Trim()}", s.Estado == EstadoMacro.Terminada && ms.StartsWith("Desplazamientos leídos de SAP2000 24.0.0", StringComparison.Ordinal)
            && ms.Contains("kip-in", StringComparison.Ordinal), s.Estado + " " + s.Mensaje + " · " + ms);
        Check("SAP2000 volvió a kip-in y leyó en kN-m", Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F
            && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.All(u => u == Sap.eUnits.kN_m_C) && Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Count == 52,
            Sap.SimuladorSap.Unidades + " · " + Sap.ModeloSapDeAcero.UnidadesDeLasLlamadas.Count);
        Comparar("SAP2000", s.Calculo.DesplazamientosLeidos(Hoja), DelModelo);
        Sap.SimuladorSap.Reiniciar();
        Sap.ModeloSapDeAcero.Reiniciar();

        Check("la plantilla del libro de sismo no cambió (SHA-256)", Hash(plantilla) == hash);
    }

    /// <summary>Lo guardado contra el modelo: los nudos en m, las barras y areas por indice y cada caso en mm.</summary>
    private static void Comparar(string quien, DesplazamientosDeEtabs? d, IReadOnlyList<(string Rol, string Nombre, bool Combo)> casos)
    {
        if (d is null)
        {
            Check($"{quien}: la copia guardada y vuelta a abrir trae lo leído", false);
            return;
        }

        var nudos = PruebaModos.Nudos;
        var idx = d.Nombres.Select((x, i) => (x, i)).ToDictionary(p => p.x, p => p.i);
        var geo = d.Nudos == 13 && nudos.All(m => idx.TryGetValue(m.Nombre, out var i)
                  && Math.Abs(d.Xyz[3 * i] - m.X) < 1e-4 && Math.Abs(d.Xyz[(3 * i) + 1] - m.Y) < 1e-4 && Math.Abs(d.Xyz[(3 * i) + 2] - m.Z) < 1e-4);
        var queGeo = $"{quien}: la geometría (13 nudos en m, 16 barras, 2 muros y 2 losas por sus índices)";
        var detalleGeo = d.Nudos + " " + d.NumeroDeBarras + " " + d.NumeroDeAreas + " " + string.Join(",", d.Areas.Take(8));
        Check(queGeo, geo && d.NumeroDeBarras == 16 && d.NumeroDeAreas == 4 && d.Areas[0] == 1 && d.Areas[6] == 0, detalleGeo);

        var peor = 0.0;

        foreach (var (rol, _, combo) in casos)
        {
            var c = d.Caso(rol);

            if (c is null)
            {
                peor = double.PositiveInfinity;
                continue;
            }

            for (var k = 0; k < nudos.Length; k++)
            {
                var (u1, u2, u3, r3) = Esperado(rol, k, combo);
                var i = idx[nudos[k].Nombre];
                peor = Math.Max(peor, new[] { Math.Abs(c.U[4 * i] - u1), Math.Abs(c.U[(4 * i) + 1] - u2), Math.Abs(c.U[(4 * i) + 2] - u3), 1000 * Math.Abs(c.U[(4 * i) + 3] - r3) }.Max());
            }
        }

        Check($"{quien}: los cuatro casos en mm, cada nudo con su envolvente (Max de SX_DIN; en SERVICIO X el nudo 11 con la Min, −1.5×, con su signo); diferencia máx. {peor.ToString("0.#####", Inv)}",
            peor < 1e-3 && d.Casos.Count == casos.Count && d.Casos.All(c => c.EsEnvolvente && c.ConResultado == 13)
            && d.Caso("servicio-x")!.EsCombinacion && !d.Caso("colapso-x")!.EsCombinacion);
    }
}
