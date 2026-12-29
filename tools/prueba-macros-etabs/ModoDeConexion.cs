using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;
using Comun = CSiAPIv1;
using Sap = SAP2000v1;

// ============================================================================
//  EL MODO DE CONEXION: «ETABS 21» (ETABSv1.dll y SAP2000v1.dll, por omision) O «ETABS 22+» (CSiAPIv1.dll)
//
//  Con tres librerias de prueba en la carpeta de la prueba: el ETABS de prueba (ETABSv1), el SAP2000
//  de prueba (SAP2000v1) y la libreria comun de prueba (CSiAPIv1: el mismo ETABS de prueba con otro
//  espacio de nombres, y SAP2000 en su Helper; ver CsiApiFalso). Cada una tiene su simulador, asi que
//  se ve con cual hablo CadLink: para que no quede duda, la que no se debe usar se deja «cerrada».
//  Lo de Windows lo pone SistemaDePrueba (Conexion.cs), que tambien «quita» una libreria sin borrarla.
//
//  Se comprueba: por omision se usa ETABSv1; en el modo nuevo se carga CSiAPIv1 y conecta, con la misma
//  secuencia (proceso y ultimo recurso incluidos); «Probar conexion» dice el modo, la libreria (archivo y
//  version), el programa y el modelo; si falta la libreria del modo, o no conecta, se usa la otra y se
//  dice; sin ninguna, el mensaje dice que archivos se buscaron y donde; el modo se guarda y se lee;
//  SAP2000 en el modo nuevo; los lectores dan lo mismo con las dos; y las macros de los libros («LLENAR
//  NIVELES» de ZAPATA CORRIDA, «Conectar Etabs» y «Extraer Modos» de MODOS DE VIBRACION) funcionan en
//  el modo nuevo y dejan el libro igual que en el de siempre, con su vbaProject.bin intacto.
// ============================================================================

internal static class PruebaModoDeConexion
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static readonly string Carpeta = AppContext.BaseDirectory;

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        var sistema = new SistemaDePrueba();
        var antes = EtabsConnection.Sistema;
        var rutaAntes = PreferenciaDeConexion.Ruta;
        EtabsConnection.Sistema = sistema;
        var carpeta = Path.Combine(salida, "modo-de-conexion");
        Directory.CreateDirectory(carpeta);

        try
        {
            PorOmision(sistema);
            ElModoNuevo(sistema, carpeta);
            LaQueFalta(sistema);
            Ninguna(sistema);
            LaPreferencia(carpeta);
            ConSap2000(sistema);
            LosLectores(sistema);
            LasMacros(sistema, hojas, salida);
        }
        finally
        {
            EtabsAssembly.Modo = ModoConexion.Etabs21;
            EtabsConnection.CerrarVentanasDeCadLink();
            EtabsConnection.Sistema = antes;
            EtabsConnection.ConfirmacionPorOmision = null;
            PreferenciaDeConexion.Ruta = rutaAntes;
            Reiniciar(sistema);

            // Lo que siga lee ETABS con la librería de ETABS, como al arrancar.
            EtabsAssembly.ParaSap2000 = false;
            EtabsAssembly.Libreria = ModoConexion.Etabs21;
            EtabsAssembly.Cargar();
        }
    }

    private static void Reiniciar(SistemaDePrueba sistema)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        Comun.Simulador.Reiniciar();
        Comun.ModeloFalsoDeFuerzas.Reiniciar();
        Sap.SimuladorSap.Reiniciar();
        sistema.Limpiar();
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

    private static bool No(AperturaPropuesta p) => false;

    private static bool Termina(string ruta, string archivo) => Path.GetFileName(ruta).Equals(archivo, StringComparison.Ordinal);

    private static string Corto(string? texto, int largo) => texto is null ? "(nada)" : texto.Length <= largo ? texto : texto[..largo] + "…";

    // ------------------------------------------------------------------ por omision

    private static void PorOmision(SistemaDePrueba sistema)
    {
        Console.WriteLine("[modo de conexión] por omisión: ETABS 21, con ETABSv1.dll");
        Reiniciar(sistema);

        // La común también está abierta: aun así, por omisión no se usa.
        Comun.Simulador.Cerrado = false;

        Check("por omisión el modo es ETABS 21 (lo de siempre)", EtabsAssembly.Modo == ModoConexion.Etabs21, EtabsAssembly.Modo.ToString());

        using var cx = new EtabsConnection { ConfirmarAbrirModelo = No };
        var e = Conectar(cx);
        Check($"y se conecta con ETABSv1.dll, sin pedirle nada a CSiAPIv1 ({Path.GetFileName(cx.ArchivoDeLibreria)}, {cx.Programa})",
            e.Length == 0 && cx.Libreria == ModoConexion.Etabs21 && Termina(cx.ArchivoDeLibreria, "ETABSv1.dll") && cx.Programa == "ETABS (prueba) 21.0.0"
            && Comun.SimuladorComun.Pedidos.Count == 0 && cx.AvisoDeLibreria is null, e.Split('\n')[0]);
        Check($"«{cx.TextoDeLibreria}»", cx.TextoDeLibreria == "Conectado con la librería de ETABS 21 o anterior (ETABSv1.dll)");
    }

    // ------------------------------------------------------------------ el modo nuevo

    private static void ElModoNuevo(SistemaDePrueba sistema, string carpeta)
    {
        Console.WriteLine("[modo de conexión] ETABS 22+: CSiAPIv1.dll, con la misma secuencia");
        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs22;

        // ETABSv1 «cerrado»: si CadLink lo usara, no conectaría.
        Simulador.Cerrado = true;
        Comun.Simulador.Cerrado = false;
        Comun.Simulador.Unidades = Comun.eUnits.Ton_m_C;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"en el modo ETABS 22+ se carga CSiAPIv1.dll y se conecta por su Helper, el primer paso ({cx.Via}; {cx.Programa})",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs22 && Termina(cx.ArchivoDeLibreria, "CSiAPIv1.dll") && Termina(EtabsAssembly.RutaCargada, "CSiAPIv1.dll")
                && cx.Via.Contains("Helper de la librería", StringComparison.Ordinal) && cx.Programa == "ETABS (prueba) 22.0.0"
                && Comun.SimuladorComun.Pedidos.SequenceEqual(new[] { "CSI.ETABS.API.ETABSObject" }) && cx.AvisoDeLibreria is null, e.Split('\n')[0]);
            Check($"«{cx.TextoDeLibreria}»", cx.TextoDeLibreria == "Conectado con la librería de ETABS 22 o más reciente (CSiAPIv1.dll)");
            Check("se lee en kN-m", Comun.Simulador.Unidades == Comun.eUnits.kN_m_C, Comun.Simulador.Unidades.ToString());

            var r = cx.ResumenDeLaConexion();
            Check("«Probar conexión» dice el modo, la librería (archivo y versión), la versión del programa y el modelo",
                r.Contains("Modo     : ETABS 22 o más reciente (botón «ETABS 22+» de la barra de arriba)", StringComparison.Ordinal)
                && r.Contains("Librería : CSiAPIv1.dll, versión 22.0.0.0", StringComparison.Ordinal) && r.Contains("           " + cx.ArchivoDeLibreria, StringComparison.Ordinal)
                && r.Contains("Programa : ETABS (prueba) 22.0.0 (Ultimate)", StringComparison.Ordinal)
                && r.Contains("Modelo   : " + Comun.Simulador.ModeloDeLaSesion, StringComparison.Ordinal) && !r.Contains("Aviso", StringComparison.Ordinal), r);
        }

        Check("y al cerrar la conexión ETABS vuelve a sus unidades (Ton-m)", Comun.Simulador.Unidades == Comun.eUnits.Ton_m_C, Comun.Simulador.Unidades.ToString());

        // La misma secuencia: GetObject falla y un proceso entrega.
        Comun.Simulador.GetObjectFalla = true;
        Comun.Simulador.ProcesosQueEntregan.Add(4242);
        sistema.DeEtabs.Add(new ProcesoCsi(4242, null));

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"la misma secuencia: el GetObject de CSiAPIv1 falla y su GetObjectProcess entrega por el pid 4242 ({cx.Via})",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs22 && cx.Via.Contains("proceso", StringComparison.Ordinal)
                && cx.Diagnostico.Contains("Librería, GetObject: COMException 0x800401E3", StringComparison.Ordinal), e.Split('\n')[0]);
        }

        // Y el último recurso, con el CreateObject de la común; una sola pregunta aunque haya dos librerías.
        Comun.Simulador.ProcesosQueEntregan.Clear();
        var modelo = Path.Combine(carpeta, "Edificio 22.EDB");
        File.WriteAllText(modelo, "modelo de prueba");
        var exe = Path.Combine(carpeta, "ETABS 22", "ETABS.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "exe");
        sistema.DeEtabs[0] = new ProcesoCsi(4242, exe);
        sistema.Lineas[4242] = $"\"{exe}\" \"{modelo}\"";
        var preguntas = 0;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = _ => ++preguntas > 0 })
        {
            var e = Conectar(cx);
            Check("el último recurso también: se pregunta una vez y CSiAPIv1 abre el modelo en otra ventana (CreateObject, OpenFile)",
                e.Length == 0 && preguntas == 1 && cx.AbiertoPorCadLink && cx.Libreria == ModoConexion.Etabs22
                && Comun.Simulador.Creadas.SequenceEqual(new[] { exe }) && Comun.Simulador.Abiertos.SequenceEqual(new[] { modelo }) && Simulador.Creadas.Count == 0, e.Split('\n')[0]);
        }

        // Aunque el modo cambie, esa ventana se sigue usando con la librería con que se abrió.
        EtabsAssembly.Modo = ModoConexion.Etabs21;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = _ => ++preguntas > 0 })
        {
            var e = Conectar(cx);
            Check("al cambiar de modo, la ventana que abrió CadLink se reusa con su librería, sin volver a preguntar",
                e.Length == 0 && preguntas == 1 && cx.AbiertoPorCadLink && cx.Libreria == ModoConexion.Etabs22 && Comun.Simulador.Creadas.Count == 1, e.Split('\n')[0]);
        }

        var cerradas = EtabsConnection.CerrarVentanasDeCadLink();
        Check("y al cerrar CadLink se cierra sin guardar", cerradas == 1 && Comun.Simulador.Salidas.SequenceEqual(new[] { false }) && Comun.Simulador.Guardados.Count == 0);
        EtabsAssembly.Modo = ModoConexion.Etabs22;
    }

    // ------------------------------------------------------------------ la librería que falta o no conecta

    private static void LaQueFalta(SistemaDePrueba sistema)
    {
        Console.WriteLine("[modo de conexión] si la librería del modo no está o no conecta, la del otro, y se dice");
        Reiniciar(sistema);
        Comun.Simulador.Cerrado = false;
        EtabsAssembly.Modo = ModoConexion.Etabs22;
        sistema.Ocultas.Add("CSiAPIv1.dll");

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"modo ETABS 22+ sin CSiAPIv1.dll: se conecta con ETABSv1.dll ({Path.GetFileName(cx.ArchivoDeLibreria)})",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs21 && Termina(cx.ArchivoDeLibreria, "ETABSv1.dll") && Comun.SimuladorComun.Pedidos.Count == 0, e.Split('\n')[0]);
            Check($"y lo dice: «{cx.AvisoDeLibreria}»",
                cx.AvisoDeLibreria == "No se encontró CSiAPIv1.dll, la librería del modo ETABS 22 o más reciente: CadLink se conectó con la de ETABS 21 o anterior " +
                "(ETABSv1.dll). Si siempre pasa, cambia el modo con el botón «ETABS 22+» de la barra de arriba."
                && cx.TextoDeLibreria == "Conectado con la librería de ETABS 21 o anterior (ETABSv1.dll)"
                && cx.ResumenDeLaConexion().Contains("Aviso    : No se encontró CSiAPIv1.dll", StringComparison.Ordinal));
            Check("el resumen de «Leer modelo» lo dice primero", EtabsReader.Leer(cx).Avisos.FirstOrDefault() == cx.AvisoDeLibreria);
        }

        sistema.Ocultas.Clear();
        sistema.Ocultas.Add("ETABSv1.dll");
        EtabsAssembly.Modo = ModoConexion.Etabs21;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"al revés, modo ETABS 21 sin ETABSv1.dll: se conecta con CSiAPIv1.dll y lo dice («{Corto(cx.AvisoDeLibreria, 60)}»)",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs22 && Termina(cx.ArchivoDeLibreria, "CSiAPIv1.dll")
                && cx.AvisoDeLibreria?.StartsWith("No se encontró ETABSv1.dll, la librería del modo ETABS 21 o anterior: CadLink se conectó con la de ETABS 22 o más reciente (CSiAPIv1.dll).", StringComparison.Ordinal) == true,
                e.Split('\n')[0]);
        }

        // La del modo está pero no conecta (en la prueba cada librería tiene su ETABS: la común, «cerrada»).
        sistema.Ocultas.Clear();
        Comun.Simulador.Cerrado = true;
        Comun.SimuladorComun.Pedidos.Clear();
        EtabsAssembly.Modo = ModoConexion.Etabs22;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check("modo ETABS 22+ con CSiAPIv1.dll que no conecta: se prueba ETABSv1.dll, conecta y lo dice",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs21 && Comun.SimuladorComun.Pedidos.Count > 0
                && cx.AvisoDeLibreria?.StartsWith("Con CSiAPIv1.dll, la librería del modo ETABS 22 o más reciente, no se pudo conectar: CadLink se conectó con la de ETABS 21 o anterior (ETABSv1.dll).", StringComparison.Ordinal) == true
                && cx.Diagnostico.Contains("— Con CSiAPIv1.dll, la librería de ETABS 22 o más reciente: ", StringComparison.Ordinal)
                && cx.Diagnostico.Contains("— Con ETABSv1.dll, la librería de ETABS 21 o anterior: ", StringComparison.Ordinal), e.Split('\n')[0] + " · " + cx.AvisoDeLibreria);
        }
    }

    // ------------------------------------------------------------------ ninguna

    private static void Ninguna(SistemaDePrueba sistema)
    {
        Console.WriteLine("[modo de conexión] sin conexión: qué librerías se buscaron y dónde");
        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs21;
        sistema.Ocultas.UnionWith(new[] { "ETABSv1.dll", "CSiAPIv1.dll" });

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check("sin ninguna de las dos librerías, el mensaje dice qué archivos buscó (los dos) y dónde, y qué hacer",
                e.StartsWith("No encontré la librería de la API de ETABS: ni ETABSv1.dll (modo «ETABS 21») ni CSiAPIv1.dll (modo «ETABS 22+»).", StringComparison.Ordinal)
                && e.Contains("Busqué estos archivos:", StringComparison.Ordinal)
                && e.Contains("ETABSv1.dll, la librería de ETABS 21 o anterior (la del modo elegido): no se encontró. Se buscó en:", StringComparison.Ordinal)
                && e.Contains("      " + Path.Combine(Carpeta, "ETABSv1.dll"), StringComparison.Ordinal)
                && e.Contains("CSiAPIv1.dll, la librería de ETABS 22 o más reciente: no se encontró. Se buscó en:", StringComparison.Ordinal)
                && e.Contains("      " + Path.Combine(Carpeta, "CSiAPIv1.dll"), StringComparison.Ordinal)
                && e.Contains("\"rutaLibreriaEtabs\"", StringComparison.Ordinal), e);
        }

        // Las dos están y ninguna conecta: el mensaje de siempre, con las dos librerías y su ruta.
        sistema.Ocultas.Clear();
        Simulador.Cerrado = true;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check("las dos están y ninguna conecta (ETABS cerrado): «ETABS no está abierto.», con las dos librerías que se probaron y dónde están",
                e.Contains("ETABS no está abierto.", StringComparison.Ordinal)
                && e.Contains("Las librerías de la API que se probaron (modo «ETABS 21», primero la suya):", StringComparison.Ordinal)
                && e.Contains("ETABSv1.dll, la librería de ETABS 21 o anterior (la del modo elegido): " + Path.Combine(Carpeta, "ETABSv1.dll"), StringComparison.Ordinal)
                && e.Contains("CSiAPIv1.dll, la librería de ETABS 22 o más reciente: " + Path.Combine(Carpeta, "CSiAPIv1.dll"), StringComparison.Ordinal)
                && e.Contains("Detalle de cada intento", StringComparison.Ordinal), e);
        }
    }

    // ------------------------------------------------------------------ la preferencia

    private static void LaPreferencia(string carpeta)
    {
        Console.WriteLine("[modo de conexión] el modo se guarda y se lee (y el botón)");
        Check("el archivo va junto a preferencias.json (LocalApplicationData\\CadLink), con su propio nombre",
            PreferenciaDeConexion.RutaPorOmision() == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "conexion-csi.json"),
            PreferenciaDeConexion.RutaPorOmision());

        var ruta = Path.Combine(carpeta, "CadLink", PreferenciaDeConexion.Archivo);

        if (Directory.Exists(Path.GetDirectoryName(ruta)))
        {
            Directory.Delete(Path.GetDirectoryName(ruta)!, recursive: true);
        }

        PreferenciaDeConexion.Ruta = ruta;
        EtabsAssembly.Modo = ModoConexion.Etabs22;
        Check("sin archivo, el modo es ETABS 21", PreferenciaDeConexion.Cargar() == ModoConexion.Etabs21 && EtabsAssembly.Modo == ModoConexion.Etabs21);

        var guardado = PreferenciaDeConexion.Cambiar(ModoConexion.Etabs22);
        Check($"al cambiarlo se guarda, creando la carpeta ({(File.Exists(ruta) ? File.ReadAllText(ruta) : "sin archivo")})",
            guardado && EtabsAssembly.Modo == ModoConexion.Etabs22 && File.Exists(ruta) && File.ReadAllText(ruta).Contains("\"Etabs22\"", StringComparison.Ordinal));

        EtabsAssembly.Modo = ModoConexion.Etabs21;
        Check("y al arrancar se lee", PreferenciaDeConexion.Cargar() == ModoConexion.Etabs22 && EtabsAssembly.Modo == ModoConexion.Etabs22);

        File.WriteAllText(ruta, "{ esto no es JSON");
        Check("un archivo que no se entiende da ETABS 21", PreferenciaDeConexion.Cargar() == ModoConexion.Etabs21);
        File.WriteAllText(ruta, "{\"modo\":\"Etabs99\"}");
        Check("y un modo que no existe, también", PreferenciaDeConexion.Leer() == ModoConexion.Etabs21);
        PreferenciaDeConexion.Cambiar(ModoConexion.Etabs21);
        Check("de regreso a ETABS 21", PreferenciaDeConexion.Leer() == ModoConexion.Etabs21 && EtabsAssembly.Modo == ModoConexion.Etabs21);

        var a21 = LibreriasCsi.AyudaDelBoton(ModoConexion.Etabs21);
        var a22 = LibreriasCsi.AyudaDelBoton(ModoConexion.Etabs22);
        Check("el botón dice el modo («ETABS 21», «ETABS 22+») y su globo dice qué librería es cada uno y a cuál cambia el clic",
            LibreriasCsi.TextoDelBoton(ModoConexion.Etabs21) == "ETABS 21" && LibreriasCsi.TextoDelBoton(ModoConexion.Etabs22) == "ETABS 22+"
            && a21.StartsWith("Modo de conexión con ETABS y SAP2000: ETABS 21 o anterior.", StringComparison.Ordinal) && a21.Contains("ETABSv1.dll o SAP2000v1.dll", StringComparison.Ordinal)
            && a21.Contains("CSiAPIv1.dll", StringComparison.Ordinal) && a21.EndsWith("Clic para cambiar a «ETABS 22+». Se recuerda para la próxima vez.", StringComparison.Ordinal)
            && a22.EndsWith("Clic para cambiar a «ETABS 21». Se recuerda para la próxima vez.", StringComparison.Ordinal), a21);
        Check("y la barra de estado dice el modo nuevo al cambiar",
            LibreriasCsi.AlCambiar(ModoConexion.Etabs22).StartsWith("Modo de conexión: ETABS 22 o más reciente (CSiAPIv1.dll).", StringComparison.Ordinal)
            && LibreriasCsi.AlCambiar(ModoConexion.Etabs21).StartsWith("Modo de conexión: ETABS 21 o anterior (ETABSv1.dll y SAP2000v1.dll).", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ SAP2000

    private static void ConSap2000(SistemaDePrueba sistema)
    {
        Console.WriteLine("[modo de conexión] SAP2000 en el modo ETABS 22+");
        Reiniciar(sistema);

        // El SAP2000 de prueba (SAP2000v1) también abierto: aun así, en el modo nuevo va por la común.
        Sap.SimuladorSap.Abierto = true;
        Comun.SimuladorComun.Sap2000Abierto = true;
        Comun.Simulador.Unidades = Comun.eUnits.kgf_m_C;
        EtabsAssembly.Modo = ModoConexion.Etabs22;

        using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Sap2000, ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check($"SAP2000 en el modo ETABS 22+: CSiAPIv1.dll y no SAP2000v1.dll; su Helper, con el ProgID de SAP2000 ({cx.Programa}, {cx.Modelo})",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs22 && Termina(cx.ArchivoDeLibreria, "CSiAPIv1.dll")
                && Comun.SimuladorComun.Pedidos.SequenceEqual(new[] { "CSI.SAP2000.API.SapObject" }) && cx.Programa == "SAP2000 (prueba) 26.0.0"
                && cx.Modelo == Comun.SimuladorComun.ModeloDeSap2000, e.Split('\n')[0]);
            Check($"«{cx.TextoDeLibreria}»", cx.TextoDeLibreria == "Conectado con la librería de SAP2000 26 o más reciente (CSiAPIv1.dll)");
            Check("y lee en kN-m", Comun.Simulador.Unidades == Comun.eUnits.kN_m_C);
        }

        Check("y SAP2000 vuelve a sus unidades (kgf-m)", Comun.Simulador.Unidades == Comun.eUnits.kgf_m_C, Comun.Simulador.Unidades.ToString());

        EtabsAssembly.Modo = ModoConexion.Etabs21;

        using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Sap2000, ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            Check("en el modo ETABS 21, SAP2000 sigue con SAP2000v1.dll",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs21 && Termina(cx.ArchivoDeLibreria, "SAP2000v1.dll") && cx.Modelo == Sap.SimuladorSap.ModeloDeLaSesion, e.Split('\n')[0]);
        }
    }

    // ------------------------------------------------------------------ los lectores

    /// <summary>El modelo de MODOS DE VIBRACION (Modos.cs) en la librería común de prueba, como PruebaModos.ModeloEnEtabs.</summary>
    private static void ModeloEnComun(Comun.eUnits unidades = Comun.eUnits.kgf_cm_C)
    {
        Comun.Simulador.Reiniciar();
        Comun.ModeloFalsoDeFuerzas.Reiniciar();
        Comun.Simulador.Cerrado = false;
        Comun.Simulador.Bloqueado = true;
        Comun.Simulador.Unidades = unidades;
        var m = Comun.ModeloFalsoDeFuerzas.Puntos;

        foreach (var n in PruebaModos.Nudos)
        {
            m[n.Nombre] = (n.X * 100, n.Y * 100, n.Z * 100);
            Comun.ModeloFalsoDeFuerzas.PisoDeNudo[n.Nombre] = n.Piso;
        }

        foreach (var b in PruebaModos.Barras)
        {
            var (i, j) = (PruebaModos.Nudos.First(n => n.Nombre == b.I), PruebaModos.Nudos.First(n => n.Nombre == b.J));
            Comun.ModeloFalsoDeFuerzas.Barras.Add(new Comun.ModeloFalsoDeFuerzas.Barra(b.Nombre, b.Nombre, j.Piso, "C40X40", b.I, b.J,
                i.X * 100, i.Y * 100, i.Z * 100, j.X * 100, j.Y * 100, j.Z * 100));
        }

        foreach (var a in PruebaModos.Areas)
        {
            Comun.ModeloFalsoDeFuerzas.Areas.Add((a.Nombre, a.Nudos));
        }

        foreach (var c in PruebaModos.Casos)
        {
            Comun.ModeloFalsoDeFuerzas.Casos.Add((c.Nombre, c.Modal ? Comun.eLoadCaseType.Modal : Comun.eLoadCaseType.LinearStatic, 4));
        }

        foreach (var (caso, modos) in new[] { ("Modal", PruebaModos.Modos), ("Modal-Ritz", PruebaModos.ModosRitz) })
        {
            foreach (var o in modos)
            {
                Comun.ModeloFalsoDeFuerzas.Modos.Add(new Comun.ModeloFalsoDeFuerzas.ModoFalso(caso, o.Numero, o.T, o.UX, o.UY, 0.0001 * o.Numero, 0.002, 0.003, o.RZ));

                for (var k = 0; k < PruebaModos.Nudos.Length; k++)
                {
                    var f = caso == "Modal" ? 1 : 7;
                    Comun.ModeloFalsoDeFuerzas.DesplazamientosModales.Add(new Comun.ModeloFalsoDeFuerzas.DesplazamientoModal(caso, o.Numero, PruebaModos.Nudos[k].Nombre,
                        f * PruebaModos.Despl(o.Numero, k, 0), f * PruebaModos.Despl(o.Numero, k, 1), f * PruebaModos.Despl(o.Numero, k, 2)));
                }
            }
        }
    }

    /// <summary>Los lectores de CadLink (el modelo y los casos) dan lo mismo con las dos librerías.</summary>
    private static void LosLectores(SistemaDePrueba sistema)
    {
        Console.WriteLine("[modo de conexión] los lectores de CadLink siguen el modo");
        Reiniciar(sistema);
        PruebaModos.ModeloEnEtabs();
        EtabsAssembly.Modo = ModoConexion.Etabs21;
        (int Puntos, int Frames, int Areas, int Elementos, string Casos) con21, con22;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            Conectar(cx);
            var m = EtabsReader.Leer(cx);
            con21 = (m.Puntos, m.Frames, m.Areas, m.Elementos.Count, string.Join(",", FuerzasEtabs.LeerCasos(cx).Casos.Select(c => c.Nombre)));
        }

        Simulador.Cerrado = true;
        ModeloEnComun();
        EtabsAssembly.Modo = ModoConexion.Etabs22;

        using (var cx = new EtabsConnection { ConfirmarAbrirModelo = No })
        {
            var e = Conectar(cx);
            var m = EtabsReader.Leer(cx);
            con22 = (m.Puntos, m.Frames, m.Areas, m.Elementos.Count, string.Join(",", FuerzasEtabs.LeerCasos(cx).Casos.Select(c => c.Nombre)));
            Check($"«Leer modelo» y los casos de carga, en el modo ETABS 22+ con CSiAPIv1.dll, dan lo mismo que con ETABSv1.dll ({con22.Puntos} puntos, {con22.Frames} frames, {con22.Areas} áreas, {con22.Elementos} elementos; casos {con22.Casos})",
                e.Length == 0 && cx.Libreria == ModoConexion.Etabs22 && con22 == con21 && con22.Puntos == 13 && con22.Frames == 16
                && con22.Casos == "Dead,Live,Modal,Modal-Ritz,SX", $"{con21} / {con22}");
        }
    }

    // ------------------------------------------------------------------ las macros

    private static void LasMacros(SistemaDePrueba sistema, string hojas, string salida)
    {
        Console.WriteLine("[modo de conexión] las macros de los libros en el modo ETABS 22+");
        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs22;

        // Lo que las macros escriben con el nombre de la librería de su programa se resuelve contra la común.
        Check("lo que escriben las macros (ETABSv1.cSapModel, ETABSv1.eUnits, ETABSv1.cHelper, SAP2000v1.cOAPI) se resuelve contra CSiAPIv1",
            ObjetosCsi.Tipo("ETABSv1.cSapModel")?.FullName == "CSiAPIv1.cSapModel" && ObjetosCsi.Tipo("ETABSv1.eUnits")?.FullName == "CSiAPIv1.eUnits"
            && ObjetosCsi.Tipo("ETABSv1.cHelper")?.FullName == "CSiAPIv1.cHelper" && ObjetosCsi.Tipo("SAP2000v1.cOAPI")?.FullName == "CSiAPIv1.cOAPI"
            && ObjetosCsi.Tipo("cSapModel")?.FullName == "CSiAPIv1.cSapModel",
            $"{ObjetosCsi.Tipo("ETABSv1.cSapModel")?.FullName} · {ObjetosCsi.Tipo("ETABSv1.eUnits")?.FullName}");

        // «LLENAR NIVELES» de ZAPATA CORRIDA: New ETABSv1.Helper y su GetObject; ETABSv1 «cerrado».
        Simulador.Cerrado = true;
        Comun.Simulador.Cerrado = false;
        Comun.Simulador.Pisos.Add(("PB", 3.2, 3.2));
        Comun.Simulador.Pisos.Add(("N1", 6.1, 2.9));
        Comun.Simulador.Masas["PB"] = 12.5;
        Comun.Simulador.Masas["N1"] = 11.0;
        ObjetosCsi.Bitacora.Clear();
        const string zapata = "ZAPATA_CORRIDA_NTC2023.xlsm";
        var copia = Path.Combine(salida, "modo22-" + zapata);
        File.Copy(Path.Combine(hojas, zapata), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r = macros.Correr("LlenarNivelesETABS", calc, LibroConFormato.Abrir(copia), copia, host, "MOMENTO DE VOLTEO");
        var formula = calc.NombresDefinidosParaPrueba().First(n => n.Nombre == "niv_ini").Formula.TrimStart('=');
        var hoja = formula[..formula.LastIndexOf('!')].Trim('\'');
        LibroConFormato.Referencia(formula[(formula.LastIndexOf('!') + 1)..].Replace("$", string.Empty), out var fila, out var col);
        string V(int df, int dc) => PruebaModos.T(calc.Valor(hoja, fila + df, col + dc));
        Check($"«LLENAR NIVELES» de ZAPATA CORRIDA (New ETABSv1.Helper) en el modo ETABS 22+: el Helper de CadLink sale de CSiAPIv1.dll y llena los niveles ({V(0, 0)} {V(0, 2)} m, {V(1, 0)} {V(1, 2)} m)",
            r.Estado == EstadoMacro.Terminada && host.Mensajes.Any(m => m.StartsWith("Niveles exportados: 2", StringComparison.Ordinal))
            && V(0, 0) == "N1" && V(0, 2) == "2.9" && V(1, 0) == "PB" && V(1, 2) == "3.2"
            && ObjetosCsi.Bitacora.Any(b => b.Contains("ETABSv1.Helper creado con CSiAPIv1.dll", StringComparison.Ordinal))
            && ObjetosCsi.Bitacora.Any(b => b.Contains("ETABSv1.Helper.GetObject", StringComparison.Ordinal) && b.Contains("con CSiAPIv1.dll", StringComparison.Ordinal)),
            $"{r.Estado} {r.Mensaje} {r.Donde} · {string.Join(" | ", host.Mensajes)} · {string.Join(" | ", ObjetosCsi.Bitacora.TakeLast(4))}");
        Check("y ETABS quedó en sus unidades (kN-m)", Comun.Simulador.Unidades == Comun.eUnits.kN_m_C, Comun.Simulador.Unidades.ToString());

        // Si la librería del modo no conecta, la macro se conecta con la del otro y su bitácora lo dice.
        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs22;
        Simulador.Pisos.Add(("PB", 3.2, 3.2));
        Simulador.Pisos.Add(("N1", 6.1, 2.9));
        Simulador.Masas["PB"] = 12.5;
        Simulador.Masas["N1"] = 11.0;
        var respaldo = Path.Combine(salida, "modo22-respaldo-" + zapata);
        File.Copy(Path.Combine(hojas, zapata), respaldo, overwrite: true);
        var hostRespaldo = new Anfitrion();
        var rRespaldo = MacrosDelLibro.Leer(respaldo).Correr("LlenarNivelesETABS", LibroCalculo.Abrir(respaldo), LibroConFormato.Abrir(respaldo), respaldo, hostRespaldo, "MOMENTO DE VOLTEO");
        Check("si CSiAPIv1 no conecta, «LLENAR NIVELES» se conecta con ETABSv1.dll, llena los niveles y su bitácora dice con cuál",
            rRespaldo.Estado == EstadoMacro.Terminada && hostRespaldo.Mensajes.Any(m => m.StartsWith("Niveles exportados: 2", StringComparison.Ordinal))
            && Comun.SimuladorComun.Pedidos.Count > 0
            && hostRespaldo.Bitacora.Any(b => b.StartsWith("Con CSiAPIv1.dll, la librería del modo ETABS 22 o más reciente, no se pudo conectar: CadLink se conectó con la de ETABS 21 o anterior (ETABSv1.dll).", StringComparison.Ordinal)),
            $"{rRespaldo.Estado} · {string.Join(" | ", hostRespaldo.Mensajes)} · {string.Join(" | ", hostRespaldo.Bitacora.TakeLast(3))}");

        // MODOS DE VIBRACION: «Conectar Etabs» (GetObject(, ...) y el Helper) y «Extraer Modos», en los dos
        // modos con el mismo modelo; lo que dejan en MODOS y _DATOS tiene que ser igual, celda por celda.
        var plantilla = Path.Combine(hojas, PruebaModos.Libro);
        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs21;
        PruebaModos.ModeloEnEtabs();
        var con21 = Modos(plantilla, Path.Combine(salida, "modo21-modos.xlsm"));

        Reiniciar(sistema);
        EtabsAssembly.Modo = ModoConexion.Etabs22;
        Simulador.Cerrado = true;
        ModeloEnComun();
        var con22 = Modos(plantilla, Path.Combine(salida, "modo22-modos.xlsm"));
        Check($"«Conectar Etabs» y «Extraer Modos» de MODOS DE VIBRACION en el modo ETABS 22+ dicen lo del libro ({con22.Mensajes})",
            con22.Ok && con22.Mensajes.StartsWith("Conexion establecida.", StringComparison.Ordinal) && con22.Mensajes.Contains("12 modos extraidos correctamente.", StringComparison.Ordinal),
            con22.Mensajes);
        Check("hablaron con CSiAPIv1 (su simulador recibió los casos pedidos) y ETABS volvió a kgf-cm al terminar cada botón",
            Comun.Simulador.CasosParaMostrar?.SequenceEqual(new[] { "Modal" }) == true && Comun.Simulador.Unidades == Comun.eUnits.kgf_cm_C && Simulador.CasosParaMostrar is null,
            Comun.Simulador.Unidades.ToString());

        var distintas = new List<string>();

        foreach (var (h, rango) in new[] { ("MODOS", new RangoCeldas(1, 1, 200, 16)), ("_DATOS", new RangoCeldas(1, 1, 720, 150)) })
        {
            var a = con21.Calculo.Valores(h, rango);
            var b = con22.Calculo.Valores(h, rango);
            distintas.AddRange(a.Keys.Union(b.Keys).Where(k => !PruebaModos.Igual(a.GetValueOrDefault(k), b.GetValueOrDefault(k)))
                .Select(k => $"{h}!{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}"));
        }

        Check($"MODOS (A1:P200) y _DATOS (A1:ET720) quedan igual que en el modo ETABS 21, celda por celda ({distintas.Count} distintas; 12 modos, {PruebaModos.T(con22.Calculo.Valor("MODOS", 30, 5))} s el primero)",
            con21.Ok && distintas.Count == 0 && PruebaModos.T(con22.Calculo.Valor("MODOS", 30, 5)) == "0.452", string.Join("; ", distintas.Take(6)));
        Check("y el xl/vbaProject.bin del libro guardado es idéntico byte por byte al de la plantilla",
            PruebaModos.Parte(con22.Ruta, "xl/vbaProject.bin").SequenceEqual(PruebaModos.Parte(plantilla, "xl/vbaProject.bin")));
    }

    private sealed record ResultadoModos(bool Ok, string Mensajes, string Ruta, LibroCalculo Calculo);

    /// <summary>«Conectar Etabs» y «Extraer Modos» sobre una copia del libro; lo guardado, vuelto a abrir.</summary>
    private static ResultadoModos Modos(string plantilla, string copia)
    {
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var r1 = macros.Correr("Boton_ConectarETABS", calc, fmt, copia, host, "MODOS");
        var r2 = macros.Correr("Boton_ExtraerModos", calc, fmt, copia, host, "MODOS");
        calc.Guardar(copia);
        var mensajes = string.Join(" | ", host.Mensajes.Select(m => m.Split('\n')[0].Trim()));
        return new ResultadoModos(r1.Estado == EstadoMacro.Terminada && r2.Estado == EstadoMacro.Terminada, mensajes, copia, LibroCalculo.Abrir(copia));
    }
}
