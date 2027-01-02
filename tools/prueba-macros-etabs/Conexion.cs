using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Sap = SAP2000v1;

// ============================================================================
//  LA CONEXION CON ETABS Y SAP2000, COMO STRUCTURAL DESIGN, CONTRA LOS PROGRAMAS DE PRUEBA
//
//  La secuencia de EtabsConnection.Conectar (la que usan los lectores de CadLink y las macros de los
//  libros): el Helper de la libreria, el objeto activo, GetObjectProcess con cada proceso y, con
//  permiso, el modelo en otra ventana. Lo que solo existe en Windows (GetActiveObject, los procesos
//  con su ejecutable y su linea de comandos, el registro) lo da aqui SistemaDePrueba; lo de CSI, el
//  ETABS de prueba (EtabsFalso) y el SAP2000 de prueba (Sap2000Falso), que anotan cada ventana que
//  se crea, cada archivo que se abre o se guarda y cada ApplicationExit.
// ============================================================================

/// <summary>Lo que diria Windows, puesto por la prueba.</summary>
internal sealed class SistemaDePrueba : SistemaCsi
{
    public object? Activo { get; set; }

    public List<ProcesoCsi> DeEtabs { get; } = new();

    public List<ProcesoCsi> DeSap { get; } = new();

    public Dictionary<int, string> Lineas { get; } = new();

    public List<string> Instalados { get; } = new();

    /// <summary>Las librerías que la prueba «quita» (por el nombre del archivo: CSiAPIv1.dll...), sin borrarlas.</summary>
    public HashSet<string> Ocultas { get; } = new(StringComparer.OrdinalIgnoreCase);

    public override bool ExisteArchivo(string ruta) => !Ocultas.Contains(Path.GetFileName(ruta)) && base.ExisteArchivo(ruta);

    public override object? ObjetoActivo(string progId) => Activo;

    public override IReadOnlyList<ProcesoCsi> Procesos(EtabsConnection.ProgramaCsi programa) => programa == EtabsConnection.ProgramaCsi.Sap2000 ? DeSap : DeEtabs;

    public override IReadOnlyDictionary<int, string> LineasDeComandos(IReadOnlyList<int> pids) => Lineas.Where(kv => pids.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);

    public override IEnumerable<string> Instalaciones(EtabsConnection.ProgramaCsi programa) => Instalados;

    public override object? HelperRegistrado(string progId) => null;

    public void Limpiar()
    {
        Activo = null;
        DeEtabs.Clear();
        DeSap.Clear();
        Lineas.Clear();
        Instalados.Clear();
        Ocultas.Clear();
    }
}

internal static class PruebaConexion
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var sistema = new SistemaDePrueba();
        var antes = EtabsConnection.Sistema;
        EtabsConnection.Sistema = sistema;

        try
        {
            var carpeta = Path.Combine(salida, "conexion");
            Directory.CreateDirectory(carpeta);
            LaSecuencia(sistema, carpeta);
            ElUltimoRecurso(sistema, carpeta);
            ElModeloPedido(sistema);
            LaLineaDeComandos();
            ConSap2000(sistema);
            LasMacros(sistema, hojas, salida, carpeta);
        }
        finally
        {
            EtabsConnection.CerrarVentanasDeCadLink();
            EtabsConnection.Sistema = antes;
            EtabsConnection.ConfirmacionPorOmision = null;
            Simulador.Reiniciar();
            Sap.SimuladorSap.Reiniciar();
        }
    }

    private static string Conectar(EtabsConnection cx)
    {
        try
        {
            cx.Conectar();
            return string.Empty;
        }
        catch (EtabsException e)
        {
            return e.Message;
        }
    }

    /// <summary>Las tres vías, en el orden de STRUCTURAL DESIGN.</summary>
    private static void LaSecuencia(SistemaDePrueba sistema, string carpeta)
    {
        Console.WriteLine("[conexión] la secuencia de STRUCTURAL DESIGN");
        Simulador.Reiniciar();
        sistema.Limpiar();
        var preguntas = new List<AperturaPropuesta>();
        bool No(AperturaPropuesta p)
        {
            preguntas.Add(p);
            return false;
        }

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"ETABS abierto: conecta por el Helper de la librería, el primer paso ({cx.Via})",
                e.Length == 0 && cx.Via.Contains("Helper de la librería", StringComparison.Ordinal) && !cx.AbiertoPorCadLink && cx.Modelo == Simulador.ModeloDeLaSesion, e);
        }

        // GetObject falla con ETABS abierto: el objeto activo responde.
        Simulador.GetObjectFalla = true;
        sistema.Activo = new wOAPI();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"GetObject del Helper falla y el objeto activo responde: conecta por GetActiveObject ({cx.Via})",
                e.Length == 0 && cx.Via.Contains("objeto activo", StringComparison.Ordinal) && cx.Diagnostico.Contains("Librería, GetObject: COMException 0x800401E3", StringComparison.Ordinal), e);
        }

        // Una macro con GetObject(, ...) pide el objeto activo: va primero aunque el Helper funcione.
        Simulador.GetObjectFalla = false;

        using (var cx = new EtabsConnection { Primera = ViaCsi.ObjetoActivo, ConfirmarAbrirModelo = No })
        {
            Conectar(cx);
            Check("la vía que pide una macro va primero (GetObject(, ...) es el objeto activo)", cx.Via.Contains("objeto activo", StringComparison.Ordinal) && !cx.Diagnostico.Contains("Librería, GetObject", StringComparison.Ordinal));
        }

        // Varias instancias: GetObject no sabe a cuál engancharse; cada proceso con GetObjectProcess.
        Simulador.GetObjectFalla = true;
        sistema.Activo = null;
        sistema.DeEtabs.AddRange(new[] { new ProcesoCsi(4100, null), new ProcesoCsi(4242, null) });
        Simulador.ProcesosQueEntregan.Add(4242);

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"GetObject falla, no hay objeto activo y hay dos ETABS: GetObjectProcess con cada proceso, el 4100 no y el 4242 sí ({cx.Via})",
                e.Length == 0 && cx.Via.Contains("proceso", StringComparison.Ordinal) && cx.Diagnostico.Contains("GetObjectProcess(pid 4100)", StringComparison.Ordinal)
                && cx.Diagnostico.Contains("GetObjectProcess entregó ETABS (pid 4242)", StringComparison.Ordinal), e);
            Check("y no hizo falta preguntar nada", preguntas.Count == 0 && Simulador.Creadas.Count == 0);
        }

        // Las unidades se guardan al conectar y se regresan al cerrar.
        Simulador.Unidades = eUnits.Ton_m_C;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            Conectar(cx);
            Check("al conectar se guardan las unidades del usuario (Ton-m) y se lee en kN-m", Simulador.Unidades == eUnits.kN_m_C);
        }

        Check("y al cerrar la conexión regresan (Ton-m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());

        // ETABS cerrado: no hay a quién preguntarle nada.
        Simulador.Cerrado = true;
        sistema.Limpiar();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check("ETABS cerrado: no conecta, no pregunta nada, no abre nada y lo dice («ETABS no está abierto.»)",
                e.Contains("ETABS no está abierto.", StringComparison.Ordinal) && preguntas.Count == 0 && Simulador.Creadas.Count == 0
                && e.Contains("Detalle de cada intento", StringComparison.Ordinal) && e.Contains("No hay ningún proceso de ETABS corriendo.", StringComparison.Ordinal), e.Split('\n')[0]);
        }
    }

    /// <summary>El paso 4: el modelo en otra ventana, solo con permiso, sin guardar nunca.</summary>
    private static void ElUltimoRecurso(SistemaDePrueba sistema, string carpeta)
    {
        Console.WriteLine("[conexión] el último recurso: el modelo en otra ventana, con permiso");
        Simulador.Reiniciar();
        sistema.Limpiar();
        Simulador.GetObjectFalla = true;
        var modelo = Path.Combine(carpeta, "Edificio Oaxaca.EDB");
        File.WriteAllBytes(modelo, System.Text.Encoding.UTF8.GetBytes("modelo de prueba: CadLink no lo debe cambiar"));
        var original = File.ReadAllBytes(modelo);
        var exe = Path.Combine(carpeta, "ETABS 21", "ETABS.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "exe");
        sistema.DeEtabs.Add(new ProcesoCsi(5150, exe));
        sistema.Lineas[5150] = $"\"{exe}\" \"{modelo}\"";
        var preguntas = new List<AperturaPropuesta>();
        var respuesta = false;
        bool Responder(AperturaPropuesta p)
        {
            preguntas.Add(p);
            return respuesta;
        }

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("ETABS abierto que no se deja enganchar: el modelo sale de la línea de comandos de su proceso y se pregunta antes de abrirlo",
                preguntas.Count == 1 && preguntas[0].Modelo == modelo && preguntas[0].Ejecutable == exe && preguntas[0].ProgramaAbierto, e.Split('\n')[0]);
            Check("sin permiso no se abre nada y el mensaje lo dice",
                Simulador.Creadas.Count == 0 && e.Contains("no se aceptó abrir ese modelo en otra ventana", StringComparison.Ordinal), e.Split('\n')[0]);
            Check("el cuadro dice qué modelo, que tarda, que ocupa una licencia y que nunca guarda sobre su archivo",
                preguntas[0].Texto.Contains(modelo, StringComparison.Ordinal) && preguntas[0].Texto.Contains("licencia", StringComparison.Ordinal)
                && preguntas[0].Texto.Contains("nunca guarda sobre tu archivo", StringComparison.Ordinal) && preguntas[0].Texto.EndsWith("¿Abrir el modelo en otra ventana de ETABS?", StringComparison.Ordinal));
        }

        respuesta = true;
        preguntas.Clear();
        Simulador.Unidades = eUnits.kgf_cm_C;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check($"con permiso: CreateObject con el ETABS de ese proceso, ApplicationStart y File.OpenFile del modelo ({cx.Via})",
                e.Length == 0 && cx.AbiertoPorCadLink && Simulador.Creadas.SequenceEqual(new[] { exe }) && Simulador.Arrancadas == 1 && Simulador.Abiertos.SequenceEqual(new[] { modelo }), e.Split('\n')[0]);
            Check("y GetModelFilename dice que es ese modelo", EtabsConnection.MismoArchivo(cx.Modelo, modelo), cx.Modelo);
            Check("se lee en kN-m", Simulador.Unidades == eUnits.kN_m_C);
        }

        Check("al cerrar la lectura las unidades regresan (kgf-cm) y la ventana de CadLink se queda abierta para la siguiente",
            Simulador.Unidades == eUnits.kgf_cm_C && EtabsConnection.VentanasDeCadLink == 1 && Simulador.Salidas.Count == 0);

        preguntas.Clear();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("la siguiente conexión usa esa ventana: no pregunta ni abre otra", e.Length == 0 && cx.AbiertoPorCadLink && preguntas.Count == 0 && Simulador.Creadas.Count == 1);
        }

        var notas = new List<string>();
        var cerradas = EtabsConnection.CerrarVentanasDeCadLink(notas.Add);
        Check("al cerrarse CadLink la ventana se cierra SIN GUARDAR (ApplicationExit(false)), y nunca se llamó a Save",
            cerradas == 1 && Simulador.Salidas.SequenceEqual(new[] { false }) && Simulador.Guardados.Count == 0 && EtabsConnection.VentanasDeCadLink == 0, string.Join(" | ", notas));
        Check("el archivo del usuario sigue igual, byte por byte", File.ReadAllBytes(modelo).SequenceEqual(original));

        // Si el usuario cierra la ventana que abrió CadLink, se nota y se vuelve a preguntar.
        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            Conectar(cx);
            ((cOAPI)cx.Aplicacion).ApplicationExit(false);
        }

        preguntas.Clear();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("si el usuario cierra esa ventana, CadLink se da cuenta y vuelve a preguntar antes de abrir otra",
                e.Length == 0 && preguntas.Count == 1 && Simulador.Creadas.Count == 3 && cx.Diagnostico.Contains("ya no responde", StringComparison.Ordinal), e.Split('\n')[0]);
        }

        EtabsConnection.CerrarVentanasDeCadLink();

        // Sin el ejecutable del proceso (no se deja leer): el instalado (registro y carpetas de siempre).
        sistema.DeEtabs[0] = new ProcesoCsi(5150, null);
        var instalado = Path.Combine(carpeta, "ETABS 22", "ETABS.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(instalado)!);
        File.WriteAllText(instalado, "exe");
        sistema.Instalados.Add(instalado);
        Simulador.Creadas.Clear();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("sin el ejecutable del proceso, se abre con el instalado (registro de Windows, ETABS 23 a 18)", e.Length == 0 && Simulador.Creadas.SequenceEqual(new[] { instalado }), e.Split('\n')[0]);
        }

        EtabsConnection.CerrarVentanasDeCadLink();

        // Sin saber qué modelo tiene: la línea de comandos no lo dice, o no se deja leer.
        sistema.Lineas[5150] = $"\"{exe}\"";
        preguntas.Clear();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("si la línea de comandos no dice el modelo, no se pregunta ni se abre nada, y se dice por qué",
                preguntas.Count == 0 && e.Contains("no se pudo saber qué modelo tiene", StringComparison.Ordinal), e.Split('\n')[0]);
        }

        sistema.Lineas.Clear();

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = Responder })
        {
            var e = Conectar(cx);
            Check("ni si Windows no deja leerla (ETABS como administrador): el mensaje lo explica",
                preguntas.Count == 0 && e.Contains("administrador", StringComparison.Ordinal) && cx.Diagnostico.Contains("Línea de comandos del pid 5150: no se pudo leer.", StringComparison.Ordinal), e.Split('\n')[0]);
        }

        // Sin quién decida (la App no puso su cuadro): nunca se abre.
        sistema.Lineas[5150] = $"\"{exe}\" \"{modelo}\"";
        EtabsConnection.ConfirmacionPorOmision = null;

        using (var cx = new EtabsConnection())
        {
            var e = Conectar(cx);
            Check("si nadie puede decidir (sin el cuadro de la App), no se abre", e.Length > 0 && Simulador.Creadas.Count == 1 && cx.Diagnostico.Contains("nadie lo puede decidir", StringComparison.Ordinal));
        }
    }

    /// <summary>Con un modelo pedido: la sesión del usuario solo se usa si tiene ese modelo, y nunca se cambia.</summary>
    private static void ElModeloPedido(SistemaDePrueba sistema)
    {
        Console.WriteLine("[conexión] con un modelo pedido (GetModelFilename)");
        Simulador.Reiniciar();
        sistema.Limpiar();
        var preguntas = 0;

        using (var cx = new EtabsConnection { ModeloPedido = @"C:\Modelos\Otro.EDB", ConfirmarAbrirModelo = _ => ++preguntas > 0 })
        {
            var e = Conectar(cx);
            Check("si ETABS tiene abierto otro modelo, esa sesión no se usa ni se le cambia el modelo, y se dice cuál tiene",
                e.Contains(@"ETABS tiene abierto «C:\Modelos\Prueba espectros.EDB» y no «C:\Modelos\Otro.EDB»", StringComparison.Ordinal) && preguntas == 0
                && Simulador.Abiertos.Count == 0 && Simulador.Creadas.Count == 0, e.Split('\n')[0]);
        }

        using (var cx = new EtabsConnection { ModeloPedido = Simulador.ModeloDeLaSesion })
        {
            var e = Conectar(cx);
            Check("si es el pedido, se usa", e.Length == 0 && cx.Via.Contains("Helper", StringComparison.Ordinal));
        }
    }

    private static void LaLineaDeComandos()
    {
        Console.WriteLine("[conexión] el modelo en la línea de comandos");
        var a = SistemaCsi.ModelosEnLaLinea("\"C:\\Program Files\\Computers and Structures\\ETABS 21\\ETABS.exe\" \"D:\\Proyectos\\Casa Oaxaca\\Modelo final.EDB\"", ".edb");
        var b = SistemaCsi.ModelosEnLaLinea("C:\\CSI\\ETABS.exe C:\\Mis modelos\\Edificio A.edb /x", ".edb");
        var c = SistemaCsi.ModelosEnLaLinea("\"C:\\Program Files\\Computers and Structures\\SAP2000 24\\SAP2000.exe\" \"\\\\servidor\\obras\\Nave.SDB\"", ".sdb");
        var d = SistemaCsi.ModelosEnLaLinea("\"C:\\Program Files\\Computers and Structures\\ETABS 21\\ETABS.exe\"", ".edb");
        Check($"entre comillas ({string.Join(" · ", a)}), sin comillas y con espacios ({string.Join(" · ", b)}), de SAP2000 en un servidor ({string.Join(" · ", c)}) y sin modelo",
            a.SequenceEqual(new[] { @"D:\Proyectos\Casa Oaxaca\Modelo final.EDB" }) && b.SequenceEqual(new[] { @"C:\Mis modelos\Edificio A.edb" })
            && c.SequenceEqual(new[] { @"\\servidor\obras\Nave.SDB" }) && d.Count == 0);
    }

    /// <summary>SAP2000: la misma secuencia, con su librería.</summary>
    private static void ConSap2000(SistemaDePrueba sistema)
    {
        Console.WriteLine("[conexión] SAP2000");
        Simulador.Reiniciar();
        sistema.Limpiar();
        Sap.SimuladorSap.Reiniciar();
        Sap.SimuladorSap.Abierto = true;
        Sap.SimuladorSap.GetObjectFalla = true;
        Sap.SimuladorSap.ProcesosQueEntregan.Add(6200);
        Sap.SimuladorSap.Unidades = Sap.eUnits.kgf_m_C;
        sistema.DeSap.Add(new ProcesoCsi(6200, null));

        using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Sap2000 })
        {
            var e = Conectar(cx);
            Check($"SAP2000: GetObject falla y GetObjectProcess entrega, con la librería de SAP2000 aunque la configuración diga ETABSv1.dll ({Path.GetFileName(EtabsAssembly.RutaCargada)})",
                e.Length == 0 && cx.Via.Contains("proceso", StringComparison.Ordinal) && cx.Modelo == Sap.SimuladorSap.ModeloDeLaSesion
                && EtabsAssembly.RutaCargada.EndsWith("SAP2000v1.dll", StringComparison.Ordinal), e.Split('\n')[0]);
            Check("y lee en kN-m", Sap.SimuladorSap.Unidades == Sap.eUnits.kN_m_C);
        }

        Check("y SAP2000 vuelve a sus unidades (kgf-m)", Sap.SimuladorSap.Unidades == Sap.eUnits.kgf_m_C);
        Sap.SimuladorSap.Reiniciar();

        // Lo que sigue lee ETABS: la librería de ETABS, como al arrancar.
        EtabsAssembly.ParaSap2000 = false;
        EtabsAssembly.Cargar();
    }

    /// <summary>Las macros de los libros se conectan con la misma secuencia.</summary>
    private static void LasMacros(SistemaDePrueba sistema, string hojas, string salida, string carpeta)
    {
        Console.WriteLine("[conexión] las macros de los libros, por la misma secuencia");

        // «LLENAR NIVELES» de ZAPATA CORRIDA: New ETABSv1.Helper y myHelper.GetObject, nada más.
        Simulador.Reiniciar();
        sistema.Limpiar();
        Simulador.Pisos.Add(("PB", 3.2, 3.2));
        Simulador.Pisos.Add(("N1", 6.1, 2.9));
        Simulador.Masas["PB"] = 12.5;
        Simulador.Masas["N1"] = 11.0;
        Simulador.GetObjectFalla = true;
        Simulador.ProcesosQueEntregan.Add(4242);
        sistema.DeEtabs.Add(new ProcesoCsi(4242, null));
        ObjetosCsi.Bitacora.Clear();
        var libro = "ZAPATA_CORRIDA_NTC2023.xlsm";
        var copia = Path.Combine(salida, "conexion-" + libro);
        File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r = macros.Correr("LlenarNivelesETABS", LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), copia, host, "MOMENTO DE VOLTEO");
        Check("una macro del libro que solo usa el Helper (LLENAR NIVELES): su GetObject falla y CadLink la conecta por GetObjectProcess",
            r.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("Niveles exportados: 2", StringComparison.Ordinal))
            && ObjetosCsi.Bitacora.Any(b => b.Contains("ETABSv1.Helper.GetObject", StringComparison.Ordinal) && b.Contains("por su proceso (GetObjectProcess)", StringComparison.Ordinal)),
            string.Join(" | ", host.Mensajes) + " · " + string.Join(" | ", ObjetosCsi.Bitacora.TakeLast(3)));

        // ETABS cerrado: la macro dice lo suyo, sin preguntar nada.
        Simulador.Cerrado = true;
        sistema.Limpiar();
        var preguntas = new List<AperturaPropuesta>();
        EtabsConnection.ConfirmacionPorOmision = p =>
        {
            preguntas.Add(p);
            return false;
        };
        var h2 = new Anfitrion();
        macros.Correr("LlenarNivelesETABS", LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), copia, h2, "MOMENTO DE VOLTEO");
        Check($"con ETABS cerrado no se pregunta nada y la macro recibe lo que habría dicho el Helper de CSI («{h2.Mensajes.FirstOrDefault()?.Split('\n')[0]}»)",
            h2.Mensajes.Count > 0 && h2.Mensajes[0].Contains("No hay CSI.ETABS.API.ETABSObject", StringComparison.Ordinal)
            && !h2.Mensajes.Any(m => m.StartsWith("Niveles exportados", StringComparison.Ordinal)) && preguntas.Count == 0, string.Join(" | ", h2.Mensajes));

        // MODOS «Conectar Etabs»: GetObject(, ...) y, si no, el Helper. Con ETABS abierto que no se
        // deja enganchar y el modelo en la línea de comandos, se pregunta UNA vez en la macro.
        PruebaModos.ModeloEnEtabs();
        Simulador.GetObjectFalla = true;
        var modelo = Path.Combine(carpeta, "Modos de prueba.EDB");
        File.WriteAllText(modelo, "modelo");
        sistema.DeEtabs.Add(new ProcesoCsi(7300, null));
        sistema.Lineas[7300] = $"\"C:\\ETABS 21\\ETABS.exe\" \"{modelo}\"";
        var modos = Path.Combine(salida, "conexion-modos.xlsm");
        File.Copy(Path.Combine(hojas, PruebaModos.Libro), modos, overwrite: true);
        var mm = MacrosDelLibro.Leer(modos);
        var calc = LibroCalculo.Abrir(modos);
        var fmt = LibroConFormato.Abrir(modos);
        var h3 = new Anfitrion();
        mm.Correr("Boton_ConectarETABS", calc, fmt, modos, h3, "MODOS");
        Check($"«Conectar Etabs» con ETABS que no se deja enganchar: pregunta una sola vez aunque la macro pruebe GetObject y el Helper; con «No», dice lo suyo («{h3.Mensajes.LastOrDefault()?.Split('\n')[0]}»)",
            preguntas.Count == 1 && preguntas[0].Modelo == modelo && h3.Mensajes.Count == 1 && h3.Mensajes[0].StartsWith("No se detecto ETABS.", StringComparison.Ordinal)
            && T(calc.Valor("MODOS", 20, 10)) == "Sin conexion");

        // Con «Sí»: CadLink abre el modelo en otra ventana y la macro lee de ahí; la ventana se reusa en
        // «Extraer Modos» sin volver a preguntar; las unidades del usuario regresan al terminar cada botón.
        preguntas.Clear();
        EtabsConnection.ConfirmacionPorOmision = p =>
        {
            preguntas.Add(p);
            return true;
        };
        Simulador.Unidades = eUnits.kgf_cm_C;
        var h4 = new Anfitrion();
        mm.Correr("Boton_ConectarETABS", calc, fmt, modos, h4, "MODOS");
        var h5 = new Anfitrion();
        var r5 = mm.Correr("Boton_ExtraerModos", calc, fmt, modos, h5, "MODOS");
        Check($"con «Sí»: «Conectar Etabs» y «Extraer Modos» leen del modelo abierto por CadLink, que se pregunta y se abre una sola vez ({Simulador.Creadas.Count} ventana)",
            preguntas.Count == 1 && Simulador.Creadas.Count == 1 && Simulador.Abiertos.SequenceEqual(new[] { modelo })
            && h4.Mensajes.LastOrDefault()?.StartsWith("Conexion establecida.", StringComparison.Ordinal) == true
            && r5.Estado == EstadoMacro.Terminada && h5.Mensajes.LastOrDefault()?.StartsWith("12 modos extraidos correctamente.", StringComparison.Ordinal) == true,
            string.Join(" | ", h4.Mensajes.Concat(h5.Mensajes).Select(m => m.Split('\n')[0])));
        Check("al terminar cada botón ETABS vuelve a kgf-cm (la macro lo deja en Ton-m) y no se guardó nada",
            Simulador.Unidades == eUnits.kgf_cm_C && Simulador.Guardados.Count == 0 && h5.Bitacora.Any(b => b.Contains("CadLink regresó ETABS a sus unidades", StringComparison.Ordinal)));
        EtabsConnection.CerrarVentanasDeCadLink();
        Check("y al cerrar CadLink esa ventana se cierra sin guardar", Simulador.Salidas.SequenceEqual(new[] { false }));
    }

    private static string T(object? v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
}
