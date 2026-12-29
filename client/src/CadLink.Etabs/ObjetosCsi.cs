using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace CadLink.Etabs;

// ============================================================================
//  ETABS Y SAP2000 PARA LAS MACROS QUE CORRE CADLINK
//
//  Las macros de los libros piden la API como en VBA:
//      Set myHelper = New ETABSv1.Helper                          ' o CreateObject("ETABSv1.Helper")
//      Set myETABSObject = myHelper.GetObject("CSI.ETABS.API.ETABSObject")
//      Set obj = GetObject(, "CSI.ETABS.API.ETABSObject")         ' el ETABS abierto, sin Helper
//      Dim mySapModel As ETABSv1.cSapModel                        ' el tipo dice por que interfaz hablarle
//  y SAP2000 igual con SAP2000v1 y «CSI.SAP2000.API.SapObject».
//
//  Aqui se resuelve cada cosa con las librerias de CSI que ya carga CadLink (EtabsAssembly: la
//  ETABSv1.dll del ETABS que esta corriendo; la SAP2000v1.dll de SAP2000). Las dos pueden estar
//  cargadas a la vez: hay macros del libro de sismo que hablan con ETABS y otras con SAP2000.
//  CadLink.Memorias no conoce esta libreria (es net8.0 y esta es de Windows): CadLink.App le
//  pasa estas funciones al interprete.
//
//  LA CONEXION ES LA DE LOS LECTORES DE CADLINK (EtabsConnection.Conectar, la de STRUCTURAL
//  DESIGN): GetObject(, ProgID) y el GetObject del Helper no prueban solo su via. Si la que pidio la
//  macro falla, CadLink prueba las demas (el Helper de la libreria, el objeto activo, cada proceso
//  y, con permiso del usuario, el modelo en otra ventana) antes de decir que no hay ETABS. Por eso
//  «New ETABSv1.Helper» da el Helper de CadLink (HelperCsi), con los mismos metodos que el de CSI.
//  Asi las macros de los libros se conectan como STRUCTURAL DESIGN sin cambiarlas.
//
//  LAS UNIDADES. Muchas macros cambian las unidades de ETABS y no las regresan («Conectar ETABS»
//  de MODOS deja Ton-m). CadLink guarda las que tenia el programa cuando la macro se conecto y se
//  las regresa al terminar la macro (AlTerminarLaMacro, en el hilo de la macro): en Excel el
//  ingeniero encontraba ETABS en otras unidades; con CadLink, no. Si el programa no contesta en 10 s
//  (EsperaAlTerminar), la macro termina igual y se dice que se revisen las unidades; si la macro se
//  detuvo porque el programa no contestaba (NoContesto), ni se intenta.
//
//  UNA CONEXION POR CORRIDA. Una corrida es lo que pasa desde que se pulsa un boton hasta que su
//  macro termina, con todas las macros que esta llame. Cada macro del libro hace su propio «New
//  ETABSv1.Helper» y su GetObject; si un boton llama a varias (el «LEER TODO DE ETABS» de CadLink en
//  Rev. Muros.Mampo llama a cinco), la segunda y las demas reciben la conexion que ya hizo la corrida
//  con ese programa, si sigue contestando (Viva), en vez de recorrer otra vez la secuencia. Asi hay
//  una sola conexion, y al final se regresan una vez las unidades que tenia el programa antes de la
//  primera. Si ya no contesta (el usuario cerro ETABS a la mitad), se conecta de nuevo.
//
//  EL MODO DE CONEXION (ModoConexion.cs). En el modo «ETABS 22+» la libreria es la comun de CSI,
//  CSiAPIv1.dll, para ETABS y para SAP2000, y las macros no cambian: lo que escriben con el nombre de
//  la libreria de su programa («New ETABSv1.Helper», «ETABSv1.cSapModel», «ETABSv1.eUnits»...) se
//  resuelve contra la libreria cargada, por el nombre corto del tipo (cSapModel, eUnits) y el Helper
//  tambien por su interfaz cHelper. Si la libreria del modo no esta, se usa la del otro; y si la macro
//  se conecto con la del otro (la del modo no conecto), sus tipos salen de esa.
// ============================================================================

public static class ObjetosCsi
{
    // Las librerias cargadas para las macros, por modo y programa, con su archivo (si el archivo ya no
    // esta, se vuelve a buscar). En el modo ETABS 22+ las dos de un programa pueden ser la misma.
    private static readonly Dictionary<(ModoConexion Libreria, bool Sap), (Assembly Asm, string Ruta)> Cargadas = new();

    /// <summary>Lo que se hizo (para el diagnostico de una macro que no conecta).</summary>
    public static List<string> Bitacora { get; } = new();

    /// <summary>
    /// Lo de la macro que esta corriendo en este hilo (cada libro corre sus macros en su hilo, una a
    /// la vez): sus conexiones, para usarlas otra vez en la misma corrida y regresar las unidades al
    /// terminar, y los modelos que el usuario no quiso abrir en otra ventana, para no preguntarle dos
    /// veces en la misma macro.
    /// </summary>
    [ThreadStatic]
    private static EstadoDeLaMacro? _macro;

    private sealed class EstadoDeLaMacro
    {
        public List<EtabsConnection> Conexiones { get; } = new();

        public HashSet<string> NoAbrir { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>La libreria con que se conecto la macro la ultima vez: sus objetos son de esa.</summary>
        public ModoConexion? Libreria { get; set; }

        /// <summary>Los programas a los que CadLink dejo de esperar en esta macro (NoContesto).</summary>
        public HashSet<string> NoContestaron { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// La macro de este hilo dejo de esperar a ese programa porque no contestaba («ETABS», «SAP2000» o, con la
    /// libreria comun de CSI, «ETABS o SAP2000»: CadLink.Memorias/Macros/EsperaDeOtroPrograma). Al terminar la
    /// macro no se le regresan sus unidades (AlTerminarLaMacro).
    /// </summary>
    public static void NoContesto(string programa) => _macro?.NoContestaron.Add(programa);

    /// <summary>
    /// La libreria para las macros de un programa: la del modo (o, si la macro ya se conecto, la de su
    /// conexion) y, si no esta, la del otro modo: ETABSv1 o SAP2000v1, o la comun CSiAPIv1. Se carga la
    /// primera vez que se pide.
    /// </summary>
    public static Assembly? Libreria(bool sap)
    {
        foreach (var libreria in LibreriasCsi.EnOrden(_macro?.Libreria ?? EtabsAssembly.Modo))
        {
            if (Cargada(libreria, sap) is { } asm)
            {
                return asm;
            }
        }

        return null;
    }

    private static Assembly? Cargada(ModoConexion libreria, bool sap)
    {
        lock (Cargadas)
        {
            if (Cargadas.TryGetValue((libreria, sap), out var c) && EtabsConnection.Sistema.ExisteArchivo(c.Ruta))
            {
                return c.Asm;
            }
        }

        var programa = sap ? EtabsConnection.ProgramaCsi.Sap2000 : EtabsConnection.ProgramaCsi.Etabs;
        var dll = LibreriasCsi.Dll(libreria, programa);

        // Que la lectura de modelos de CadLink siga con la libreria que tenia.
        using (EtabsAssembly.Conservar())
        {
            EtabsAssembly.ParaSap2000 = sap;
            EtabsAssembly.Libreria = libreria;
            var asm = EtabsAssembly.Cargar();

            if (asm is null)
            {
                Bitacora.Add($"No se encontró {dll}, la librería de {LibreriasCsi.NombreDeLaLibreria(libreria, programa)}.");
                return null;
            }

            lock (Cargadas)
            {
                Cargadas[(libreria, sap)] = (asm, EtabsAssembly.RutaCargada);
            }

            Bitacora.Add($"Librería {dll} ({LibreriasCsi.NombreDeLaLibreria(libreria, programa)}): {EtabsAssembly.RutaCargada}");
            return asm;
        }
    }

    private static bool EsDeSap(string nombre) =>
        nombre.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase) || nombre.Contains(".SAP2000.", StringComparison.OrdinalIgnoreCase);

    /// <summary>Un tipo de la API por su nombre de VBA («ETABSv1.cSapModel», «SAP2000v1.eUnits», «cSapModel»).</summary>
    public static Type? Tipo(string nombre)
    {
        var sap = EsDeSap(nombre);

        if (!sap && !nombre.StartsWith("ETABSv1.", StringComparison.OrdinalIgnoreCase) && nombre.Contains('.'))
        {
            return null;
        }

        var asm = Libreria(sap);

        if (asm is null)
        {
            return null;
        }

        var t = asm.GetType(nombre, throwOnError: false, ignoreCase: true);

        if (t is not null)
        {
            return t;
        }

        // Por su nombre corto: «cSapModel» sin el espacio de nombres, y en el modo ETABS 22+, donde la
        // libreria es la comun, «ETABSv1.cSapModel» es el cSapModel de CSiAPIv1.
        var corto = nombre[(nombre.LastIndexOf('.') + 1)..];

        try
        {
            return asm.GetExportedTypes().FirstOrDefault(x => string.Equals(x.Name, corto, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// New ETABSv1.Helper / CreateObject("ETABSv1.Helper"): el Helper de CadLink (HelperCsi), que
    /// lleva dentro el de la libreria. Null si no es de CSI o no esta instalado.
    /// </summary>
    /// <remarks>
    /// No se le da a la macro el Helper de CSI tal cual porque su GetObject solo prueba su via: si
    /// falla, la macro dice «No se encontró ETABS abierto» con ETABS abierto. El de CadLink hace lo
    /// mismo y, si esa via falla, prueba las demas de la secuencia. La interfaz va vacia: se le habla
    /// por sus propios metodos (GetObject, GetObjectProcess, CreateObject...).
    /// </remarks>
    public static object? Crear(string clase, out Type? interfaz)
    {
        interfaz = null;
        var c = clase.Trim();
        var esHelper = c.EndsWith(".Helper", StringComparison.OrdinalIgnoreCase) || c.Equals("Helper", StringComparison.OrdinalIgnoreCase);

        if (!esHelper || !(c.StartsWith("ETABS", StringComparison.OrdinalIgnoreCase) || c.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase)
                           || c.StartsWith("CSI.", StringComparison.OrdinalIgnoreCase) || c.Equals("Helper", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var sap = EsDeSap(c);
        var asm = Libreria(sap);

        if (asm is null)
        {
            return null;
        }

        var prefijo = sap ? "SAP2000v1" : "ETABSv1";

        // En el modo ETABS 22+ la libreria es la comun y su Helper no se llama «ETABSv1.Helper»: se busca
        // por su nombre corto y, si no, por su interfaz cHelper.
        var tipo = asm.GetType(prefijo + ".Helper", false) ?? Tipo(prefijo + ".Helper") ?? LibreriasCsi.ClaseHelper(asm);

        if (tipo is null || tipo.IsInterface || tipo.IsAbstract)
        {
            Bitacora.Add($"La librería {Path.GetFileName(asm.Location)} no trae {prefijo}.Helper.");
            return null;
        }

        try
        {
            var h = Activator.CreateInstance(tipo);

            if (h is null)
            {
                return null;
            }

            var cHelper = Tipo(prefijo + ".cHelper") ?? tipo.GetInterfaces().FirstOrDefault(i => i.Name == "cHelper");
            Bitacora.Add($"{prefijo}.Helper creado con {Path.GetFileName(asm.Location)} (el de CadLink, con la secuencia de conexión).");
            return new HelperCsi(sap ? EtabsConnection.ProgramaCsi.Sap2000 : EtabsConnection.ProgramaCsi.Etabs, h, cHelper);
        }
        catch (Exception ex) when (ex is TargetInvocationException or MissingMethodException or COMException or TypeLoadException)
        {
            Bitacora.Add($"No se pudo crear {prefijo}.Helper: {ex.GetBaseException().Message}");
            return null;
        }
    }

    /// <summary>
    /// GetObject(, "CSI.ETABS.API.ETABSObject"): el ETABS (o SAP2000) que esta abierto, con su
    /// interfaz cOAPI. Empieza por el objeto activo, que es lo que pidio la macro, y si no responde
    /// sigue con las demas vias de la secuencia. Null si no hay ninguno.
    /// </summary>
    public static object? Obtener(string? ruta, string? clase, out Type? interfaz)
    {
        interfaz = null;

        if (string.IsNullOrWhiteSpace(clase))
        {
            return null;
        }

        var c = clase.Trim();

        if (!c.StartsWith("CSI.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var sap = EsDeSap(c);
        var programa = sap ? EtabsConnection.ProgramaCsi.Sap2000 : EtabsConnection.ProgramaCsi.Etabs;

        // Solo el objeto de la aplicacion de ETABS o de SAP2000 va por la secuencia; cualquier otro
        // ProgID de CSI se pide tal cual a Windows, como antes.
        if (!string.Equals(c, ProgIdDe(programa), StringComparison.OrdinalIgnoreCase))
        {
            return ObjetoActivoTalCual(c, sap, out interfaz);
        }

        var cx = Conectar(programa, ViaCsi.ObjetoActivo, $"GetObject(, \"{c}\")", out _);

        if (cx is null)
        {
            return null;
        }

        interfaz = cx.InterfazOapi ?? Tipo((sap ? "SAP2000v1" : "ETABSv1") + ".cOAPI");
        return cx.Aplicacion;
    }

    private static object? ObjetoActivoTalCual(string progId, bool sap, out Type? interfaz)
    {
        interfaz = null;

        try
        {
            var obj = EtabsConnection.Sistema.ObjetoActivo(progId);

            if (obj is not null)
            {
                interfaz = Tipo((sap ? "SAP2000v1" : "ETABSv1") + ".cOAPI");
                Bitacora.Add($"GetObject(, \"{progId}\"): encontrado.");
            }

            return obj;
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or EntryPointNotFoundException or DllNotFoundException)
        {
            Bitacora.Add($"GetObject(, \"{progId}\"): no hay uno abierto ({ex.Message}).");
            return null;
        }
    }

    /// <summary>El ProgID del objeto de la aplicacion del programa.</summary>
    internal static string ProgIdDe(EtabsConnection.ProgramaCsi programa) =>
        programa == EtabsConnection.ProgramaCsi.Sap2000 ? "CSI.SAP2000.API.SapObject" : "CSI.ETABS.API.ETABSObject";

    /// <summary>
    /// La conexion de una macro: la secuencia de los lectores (EtabsConnection) empezando por la via
    /// que pidio la macro, sin cambiar las unidades (las pone la macro) pero guardandolas para
    /// regresarlas al terminar. Si la corrida ya se conecto a ese programa y sigue contestando, es esa
    /// (ver «Una conexion por corrida» arriba). Null si nada responde; entonces
    /// <paramref name="errorDelHelper"/> es lo que dijo el GetObject del Helper de CSI.
    /// </summary>
    internal static EtabsConnection? Conectar(EtabsConnection.ProgramaCsi programa, ViaCsi primera, string quien, out Exception? errorDelHelper)
    {
        errorDelHelper = null;
        var estado = _macro ??= new EstadoDeLaMacro();

        if (Viva(estado, programa) is { } viva)
        {
            // Sus objetos son de la libreria con que se conecto (otra conexion de la corrida, con el otro
            // programa, pudo cambiarla).
            estado.Libreria = viva.Libreria;
            Bitacora.Add($"{quien}: la conexión de esta corrida con {viva.NombreDelDestino} ({viva.Modelo}).");
            return viva;
        }

        // Las interfaces con que el interprete le habla al objeto salen de aqui (Tipo, QuienDeclara).
        if (Libreria(programa == EtabsConnection.ProgramaCsi.Sap2000) is null)
        {
            Bitacora.Add($"{quien}: no se encontró la librería de {SistemaCsi.NombreDe(programa)} " +
                         $"(ni {LibreriasCsi.Dll(ModoConexion.Etabs21, programa)} ni {LibreriasCsi.DllComun}).");
            return null;
        }

        var cx = new EtabsConnection { Destino = programa, Primera = primera, SoloGuardarUnidades = true, NoAbrir = estado.NoAbrir };

        // Que la lectura de modelos de CadLink siga con la libreria que tenia.
        using (EtabsAssembly.Conservar())
        {
            try
            {
                cx.Conectar();
                estado.Conexiones.Add(cx);

                // Los tipos de la macro, de aquí en adelante, salen de la librería con que se conectó
                // (puede ser la del otro modo): se carga para Tipo y QuienDeclara si no lo estaba.
                estado.Libreria = cx.Libreria;
                Cargada(cx.Libreria, programa == EtabsConnection.ProgramaCsi.Sap2000);
                Bitacora.Add($"{quien}: conectado a {cx.NombreDelDestino} por {cx.Via} con {LibreriasCsi.Dll(cx.Libreria, programa)} ({cx.Modelo}).");
                return cx;
            }
            catch (EtabsException ex)
            {
                errorDelHelper = cx.ErrorDelHelper;
                Bitacora.Add($"{quien}: {ex.Message.Split('\n')[0]}");
                return null;
            }
        }
    }

    /// <summary>
    /// La ultima conexion de la corrida con ese programa, si sigue contestando; null si no hay o si ya
    /// no contesta (entonces se conecta de nuevo, y al final se le regresan las unidades a las dos: de
    /// la ultima a la primera, como siempre).
    /// </summary>
    private static EtabsConnection? Viva(EstadoDeLaMacro estado, EtabsConnection.ProgramaCsi programa)
    {
        var cx = estado.Conexiones.LastOrDefault(c => c.Destino == programa);

        if (cx is null)
        {
            return null;
        }

        // Con su libreria (sus interfaces le hablan), sin cambiar la de los lectores de CadLink.
        using (EtabsAssembly.Conservar())
        {
            cx.UsarSuLibreria();

            if (cx.Responde())
            {
                return cx;
            }
        }

        Bitacora.Add($"La conexión de esta corrida con {cx.NombreDelDestino} ya no contesta: se vuelve a conectar.");
        return null;
    }

    /// <summary>
    /// Al terminar una macro (en su hilo): a cada programa al que se conecto se le regresan las
    /// unidades que tenia, aunque la macro no lo haga. Como la corrida usa una conexion por programa
    /// (Viva), es una vez por programa; si hubo que conectar otra vez, se regresan de la ultima a la
    /// primera, para que quede lo de antes de la primera. No suelta los objetos: la macro puede
    /// tenerlos en una variable del modulo para el siguiente boton.
    /// </summary>
    public static void AlTerminarLaMacro(Action<string>? anotar = null)
    {
        var estado = _macro;
        _macro = null;

        if (estado is null || estado.Conexiones.Count == 0)
        {
            return;
        }

        using (EtabsAssembly.Conservar())
        {
            foreach (var cx in Enumerable.Reverse(estado.Conexiones))
            {
                // El programa y la libreria de esa conexion (la del modo o la del otro): sus interfaces
                // son las que le hablan.
                cx.UsarSuLibreria();

                // La macro se detuvo porque el programa no contestaba (CadLink.Memorias/Macros/EsperaDeOtroPrograma):
                // no se le pide nada. Tampoco contestaria, «Detener macro» tardaria EsperaAlTerminar mas, y si la
                // llamada se quedara pendiente, el cambio de unidades le llegaria cuando conteste, quiza a la mitad de
                // la siguiente macro (que ya puso las suyas). El cuadro de la macro detenida dice que se revisen.
                if (estado.NoContestaron.Contains(cx.NombreDelDestino) || estado.NoContestaron.Contains("ETABS o SAP2000"))
                {
                    var sinUnidades = $"{cx.NombreDelDestino} no contestaba (CadLink dejó de esperarlo): no se le regresaron sus unidades; " +
                                      $"revísalas en {cx.NombreDelDestino}.";
                    Bitacora.Add(sinUnidades);
                    anotar?.Invoke(sinUnidades);
                    continue;
                }

                // Con tiempo, en otro hilo: si el programa deja de contestar justo aqui, la macro no puede
                // quedarse esperando al terminar.
                string? cambio = null;

                if (!AntesDe(EsperaAlTerminar, () => cambio = cx.RegresarUnidades()))
                {
                    var noContesto = $"{cx.NombreDelDestino} no contestó en {EsperaAlTerminar.TotalSeconds:0} s cuando CadLink le iba a regresar " +
                                     $"sus unidades: revísalas en {cx.NombreDelDestino}.";
                    Bitacora.Add(noContesto);
                    anotar?.Invoke(noContesto);
                    continue;
                }

                if (cambio is not null)
                {
                    var texto = $"CadLink regresó {cx.NombreDelDestino} a sus unidades ({cambio}): la macro no las dejó como estaban.";
                    Bitacora.Add(texto);
                    anotar?.Invoke(texto);
                }
            }
        }

        // Si la macro se conecto con la libreria del otro modo, se dice (una vez por aviso).
        foreach (var aviso in estado.Conexiones.Select(c => c.AvisoDeLibreria).OfType<string>().Distinct())
        {
            Bitacora.Add(aviso);
            anotar?.Invoke(aviso);
        }
    }

    /// <summary>Lo que se espera al programa cuando la macro termina (regresarle sus unidades).</summary>
    public static TimeSpan EsperaAlTerminar { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Hace algo con el programa en otro hilo y lo espera a lo mas ese tiempo. False si no termino (se
    /// queda en su hilo hasta que el programa conteste). El hilo de las macros es MTA: los objetos del
    /// programa que tiene la conexion se pueden usar desde ahi.
    /// </summary>
    private static bool AntesDe(TimeSpan espera, Action accion)
    {
        var listo = new ManualResetEventSlim(false);
        Exception? error = null;

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                accion();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                listo.Set();
            }
        });

        if (!listo.Wait(espera))
        {
            return false;
        }

        if (error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }

        return true;
    }

    /// <summary>
    /// Las interfaces de las librerias cargadas que declaran un miembro: primero las de la libreria del
    /// modo (o la de la ultima conexion de la macro), y de ETABS antes que de SAP2000.
    /// </summary>
    public static IEnumerable<Type> QuienDeclara(string miembro)
    {
        List<Assembly> librerias;
        var primera = _macro?.Libreria ?? EtabsAssembly.Modo;

        lock (Cargadas)
        {
            librerias = Cargadas
                .OrderBy(kv => kv.Key.Libreria == primera ? 0 : 1)
                .ThenBy(kv => kv.Key.Sap ? 1 : 0)
                .Select(kv => kv.Value.Asm)
                .Distinct()
                .ToList();
        }

        foreach (var asm in librerias)
        {
            Type[] tipos;

            try
            {
                tipos = asm.GetExportedTypes();
            }
            catch (Exception ex) when (ex is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException)
            {
                continue;
            }

            foreach (var t in tipos.Where(t => t.IsInterface))
            {
                MemberInfo[] ms;

                try
                {
                    ms = t.GetMember(miembro, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                }
                catch (Exception ex) when (ex is NotSupportedException or TypeLoadException)
                {
                    continue;
                }

                if (ms.Length > 0)
                {
                    yield return t;
                }
            }
        }
    }
}

/// <summary>
/// El Helper que reciben las macros («New ETABSv1.Helper», «CreateObject("ETABSv1.Helper")»): los
/// mismos metodos que el cHelper de CSI. GetObject hace lo que el de CSI y, si esa via falla, prueba
/// las demas de la secuencia de conexion antes de decir que no hay ETABS; lo demas va directo al
/// Helper de la libreria, que lleva dentro.
/// </summary>
public sealed class HelperCsi
{
    private readonly EtabsConnection.ProgramaCsi _programa;
    private readonly object _real;
    private readonly Type? _interfaz;

    internal HelperCsi(EtabsConnection.ProgramaCsi programa, object real, Type? interfaz)
    {
        _programa = programa;
        _real = real;
        _interfaz = interfaz;
    }

    /// <summary>GetObject(ProgID): la secuencia de conexion, empezando por el Helper de la libreria.</summary>
    public object? GetObject(string typeName)
    {
        // Un ProgID que no es el de la aplicacion de este programa se le pide al Helper tal cual.
        if (!string.Equals(typeName?.Trim(), ObjetosCsi.ProgIdDe(_programa), StringComparison.OrdinalIgnoreCase))
        {
            return Real("GetObject", typeName);
        }

        var prefijo = _programa == EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000v1" : "ETABSv1";
        var cx = ObjetosCsi.Conectar(_programa, ViaCsi.Helper, $"{prefijo}.Helper.GetObject(\"{typeName}\")", out var error);

        if (cx is not null)
        {
            return cx.Aplicacion;
        }

        // Nada respondio: lo que habria dicho el Helper de CSI, para que la macro diga lo mismo que en Excel.
        if (error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }

        return null;
    }

    /// <summary>GetObjectProcess(ProgID, pid): la macro ya dice a que proceso; va directo.</summary>
    public object? GetObjectProcess(string typeName, int pid) => Real("GetObjectProcess", typeName, pid);

    /// <summary>CreateObject(ruta del ejecutable): una instancia nueva que pidio la macro.</summary>
    public object? CreateObject(string fullPath) => Real("CreateObject", fullPath);

    /// <summary>CreateObjectProgID(ProgID): una instancia nueva de la version registrada.</summary>
    public object? CreateObjectProgID(string progID) => Real("CreateObjectProgID", progID);

    /// <summary>La version de la API.</summary>
    public double GetOAPIVersionNumber() => Convert.ToDouble(Real("GetOAPIVersionNumber") ?? 0d, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Un metodo del Helper de CSI por su interfaz (cHelper: sus metodos son explicitos).</summary>
    private object? Real(string metodo, params object?[] args)
    {
        foreach (var t in new[] { _interfaz }.Concat(_real.GetType().GetInterfaces()).Append(_real.GetType()))
        {
            if (t is null)
            {
                continue;
            }

            var m = t.GetMethods().FirstOrDefault(x => x.Name == metodo && x.GetParameters().Length == args.Length);

            if (m is not null)
            {
                return m.Invoke(_real, args);
            }
        }

        throw new MissingMethodException($"El Helper de CSI no tiene {metodo} con {args.Length} argumentos.");
    }
}
