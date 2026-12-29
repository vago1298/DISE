using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace CadLink.Etabs;

/// <summary>
/// Conexión a la instancia de ETABS (o SAP2000) que ya está abierta, con la secuencia de
/// STRUCTURAL DESIGN.
/// </summary>
/// <remarks>
/// <para>
/// Es <b>la única secuencia de conexión de CadLink</b>: la usan los lectores (EtabsReader,
/// FuerzasEtabs, EspectrosCsi...) y también las macros de los libros que corre CadLink, porque su
/// <c>GetObject(, "CSI.ETABS.API.ETABSObject")</c> y su <c>Helper.GetObject(...)</c> llegan aquí por
/// <see cref="ObjetosCsi"/>. Es la de <c>ConectorEtabs.conectar</c> de STRUCTURAL DESIGN
/// (motor/etabs/oapi/conector.py), en este orden:
/// </para>
/// <list type="number">
///   <item>el <b>Helper de la librería</b> de CSI (ETABSv1.dll o SAP2000v1.dll):
///     <c>helper.GetObject("CSI.ETABS.API.ETABSObject")</c>; y el Helper registrado por COM;</item>
///   <item>el <b>objeto activo</b>: <c>GetActiveObject(ProgID)</c>, el <c>GetObject(, ...)</c> de VBA;</item>
///   <item>con varias instancias abiertas, <c>GetObjectProcess(ProgID, pid)</c> con <b>cada proceso</b>
///     del programa (STRUCTURAL DESIGN no lo hace; CadLink ya lo hacía y se queda);</item>
///   <item>el <b>último recurso</b>: si el programa está abierto pero no se deja enganchar y se sabe qué
///     modelo tiene (el pedido, o el .EDB / .SDB de la línea de comandos de su proceso), abrir ese
///     modelo en <b>otra ventana</b> del programa por la API, <b>solo si el usuario acepta</b> (tarda y
///     ocupa una licencia: lo pregunta <see cref="ConfirmarAbrirModelo"/>, que pone la App), para leer.
///     CadLink nunca guarda sobre su archivo y la cierra sin guardar (<see cref="CerrarVentanasDeCadLink"/>).</item>
/// </list>
/// <para>
/// Una vía sirve solo si entrega el <c>SapModel</c> (<see cref="IntentarSapModel"/>), y con un
/// <see cref="ModeloPedido"/> solo si <c>GetModelFilename</c> dice que es ese: la sesión del usuario
/// nunca se cambia de modelo (podría tener cambios sin guardar), como en <c>FuenteEtabs._conectar</c>.
/// Las unidades se guardan al conectar y se regresan al cerrar (<see cref="RegresarUnidades"/>).
/// </para>
/// <para>
/// A propósito <b>no</b> se arranca ETABS si el usuario no lo tiene abierto (salvo que se pida un
/// modelo y se acepte): arrancarlo consume una licencia y tarda mucho. Lo que solo existe en Windows
/// (GetActiveObject, los procesos con su línea de comandos, el registro) está en
/// <see cref="SistemaCsi"/>, que la prueba reemplaza (<see cref="Sistema"/>).
/// </para>
/// <para>
/// <b>Con qué librería.</b> La secuencia es la misma con las dos librerías de la API de CSI: la del
/// programa (ETABSv1.dll o SAP2000v1.dll, el modo «ETABS 21», por omisión) y la común (CSiAPIv1.dll,
/// el modo «ETABS 22+»). Las vías se prueban primero con la del modo que eligió el usuario
/// (<see cref="EtabsAssembly.Modo"/>) y, si no está o no conecta, con la del otro; el último recurso va
/// una sola vez, después. Lo que se usó queda en <see cref="Libreria"/>, y si no fue la del modo,
/// <see cref="AvisoDeLibreria"/> dice por qué. Ver ModoConexion.cs.
/// </para>
/// </remarks>
public sealed class EtabsConnection : IDisposable
{
    private const int UnidadesKnMC = 6;

    /// <summary>
    /// A qué programa de CSI se conecta.
    /// </summary>
    /// <remarks>
    /// <b>El lector es el mismo para los dos.</b> CSI comparte la OAPI entre ETABS y
    /// SAP2000: la misma interfaz <c>cOAPI</c>, el mismo <c>SapModel</c> y las mismas
    /// llamadas para pisos, marcos y áreas. Lo único que cambia de verdad es el
    /// <b>ProgID</b> con el que se pide el objeto activo, así que no hace falta un lector
    /// aparte: basta decirle a la conexión a quién buscar.
    /// </remarks>
    /// <remarks>
    /// Se llama <c>ProgramaCsi</c> y no <c>Programa</c> porque ya hay una propiedad
    /// <see cref="Programa"/> que guarda el nombre y la versión que reporta el programa
    /// una vez conectado. Son dos cosas distintas: esto es a quién se BUSCA, y aquello es
    /// qué se ENCONTRÓ.
    /// </remarks>
    public enum ProgramaCsi
    {
        /// <summary>ETABS.</summary>
        Etabs,

        /// <summary>SAP2000.</summary>
        Sap2000
    }

    /// <summary>El programa al que se conecta esta instancia.</summary>
    public ProgramaCsi Destino { get; init; } = ProgramaCsi.Etabs;

    /// <summary>Nombre para los mensajes y la bitácora.</summary>
    public string NombreDelDestino => Destino == ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS";

    /// <summary>ProgID del objeto de aplicación, según el destino.</summary>
    /// <remarks>
    /// Son los dos ProgID que registra el instalador de CSI. El de SAP2000 se llama
    /// <c>SapObject</c> y no <c>SAP2000Object</c>, que es el error tipico al escribirlo
    /// de memoria.
    /// </remarks>
    private string ProgIdApp => Destino == ProgramaCsi.Sap2000
        ? "CSI.SAP2000.API.SapObject"
        : "CSI.ETABS.API.ETABSObject";

    /// <summary>
    /// Prefijo de los tipos del ensamblado de la API.
    /// </summary>
    /// <remarks>
    /// <b>Esto era el fallo grande.</b> Los tipos de la interop llevan el nombre del
    /// programa en su espacio de nombres: <c>ETABSv1.Helper</c> en la librería de ETABS y
    /// <c>SAP2000v1.Helper</c> en la de SAP2000. Al pedir el tipo por su nombre en duro,
    /// en la librería de SAP2000 devolvía <c>null</c>, la vía del Helper se caía y todo
    /// terminaba en el camino de respaldo, que fallaba con «Object does not match target
    /// type». Y como el mensaje se armaba con la palabra ETABS, parecía que la lectura se
    /// hubiera ido a ETABS cuando lo que pasaba es que se buscaba un tipo que no existe.
    /// </remarks>
    private string PrefijoTipos => Destino == ProgramaCsi.Sap2000 ? "SAP2000v1" : "ETABSv1";

    /// <summary>
    /// El espacio de nombres de los tipos de la librería que está puesta: el del programa
    /// (<see cref="PrefijoTipos"/>) o, con la común, CSiAPIv1 (el que se espera; si no es, el Helper se
    /// encuentra por su interfaz).
    /// </summary>
    private string EspacioDeLaLibreria => EtabsAssembly.Libreria == ModoConexion.Etabs22 ? LibreriasCsi.EspacioComun : PrefijoTipos;

    /// <summary>ProgIDs de Helper conocidos, del más nuevo al más viejo.</summary>
    /// <remarks>
    /// Cada programa tiene los suyos, y se prueban en ese orden porque el nombre cambió
    /// entre versiones. Si el Helper no aparece, la conexión sigue por el camino del
    /// objeto activo, que no lo necesita.
    /// </remarks>
    private string[] ProgIdsHelper => Destino == ProgramaCsi.Sap2000
        ? new[] { "SAP2000v1.Helper", "CSI.SAP2000.API.Helper", "SAP2000v20.Helper" }
        : new[] { "ETABSv1.Helper", "CSI.ETABS.API.Helper", "ETABS2016.Helper" };

    /// <summary>La extensión de los modelos del destino: la que se busca en la línea de comandos.</summary>
    private string Extension => Destino == ProgramaCsi.Sap2000 ? ".sdb" : ".edb";

    private object? _etabs;
    private object? _sapModel;
    private int? _unidadesOriginales;
    private readonly List<string> _bitacora = new();

    // El Helper de la librería y su tipo: los usa la vía de cada proceso y, en el último recurso,
    // CreateObject para abrir el modelo en otra ventana. Son de la librería que está puesta
    // (_libreriaEnUso): al cambiar de librería se vuelven a buscar.
    private object? _helper;
    private Type? _tipoHelper;
    private bool _helperBuscado;
    private ModoConexion? _libreriaEnUso;

    // Lo que se averiguó en esta conexión: los procesos del programa (se piden una vez), el modelo
    // que tenía una sesión que sí respondió pero no era el pedido, y por qué no se abrió el modelo.
    private IReadOnlyList<ProcesoCsi>? _procesos;
    private string? _otroModelo;
    private string? _motivo;

    /// <summary>
    /// La interfaz <c>cOAPI</c> del ensamblado, tomada del tipo de retorno de
    /// <c>GetObject</c>. Es la vía buena para llegar a <c>SapModel</c>.
    /// </summary>
    /// <remarks>
    /// <b>Aquí estaba el error de fondo.</b> El objeto que entrega ETABS llega a
    /// .NET como <c>System.__ComObject</c>, un envoltorio opaco: pedirle
    /// <c>GetType().GetProperty("SapModel")</c> devuelve <c>null</c> siempre, porque
    /// el tipo en tiempo de ejecución no declara nada. La propiedad hay que pedirla
    /// a la <b>interfaz que la declara</b>, y entonces el runtime hace por su cuenta
    /// el <c>QueryInterface</c> hacia ella. Sin esta pieza el diagnóstico repetía
    /// «el tipo no expone la propiedad» sin que hubiera nada roto en ETABS.
    /// </remarks>
    private Type? _tipoOapi;

    // ==================================================================
    // Lo que se le puede pedir a la secuencia
    // ==================================================================

    /// <summary>
    /// Lo que solo existe en Windows (GetActiveObject, procesos y su línea de comandos, el
    /// registro). La prueba lo reemplaza para recorrer la secuencia con el ETABS de prueba.
    /// </summary>
    public static SistemaCsi Sistema { get; set; } = new();

    /// <summary>
    /// Quién decide el último recurso (abrir el modelo en otra ventana) cuando la conexión no trae
    /// el suyo: lo pone la App al arrancar con un cuadro de Sí/No. Sin nada, no se abre nunca.
    /// </summary>
    public static Func<AperturaPropuesta, bool>? ConfirmacionPorOmision { get; set; }

    /// <summary>La vía que se prueba primero: la que pidió la macro (GetObject(, ...) es el objeto activo).</summary>
    public ViaCsi Primera { get; init; } = ViaCsi.Helper;

    /// <summary>
    /// El modelo que se quiere (el «ruta_modelo» de STRUCTURAL DESIGN). Con él, una sesión con otro
    /// modelo no se usa ni se toca, y si ninguna responde es ese el que se ofrece abrir.
    /// </summary>
    public string? ModeloPedido { get; init; }

    /// <summary>Si se puede llegar al último recurso (con permiso del usuario).</summary>
    public bool PuedeAbrirElModelo { get; init; } = true;

    /// <summary>
    /// Para el último recurso: true si el usuario acepta abrir el modelo en otra ventana. Si es
    /// null, <see cref="ConfirmacionPorOmision"/>. Es un delegado para poder probarlo.
    /// </summary>
    public Func<AperturaPropuesta, bool>? ConfirmarAbrirModelo { get; init; }

    /// <summary>
    /// Los modelos que ya se ofreció abrir y no se quiso (en la misma macro): no se vuelve a
    /// preguntar. Una macro suele probar dos vías seguidas (GetObject y el Helper).
    /// </summary>
    public ISet<string>? NoAbrir { get; init; }

    /// <summary>
    /// True: no se cambian las unidades al conectar, solo se guardan para regresarlas al final.
    /// Es lo de las macros, que ponen las suyas.
    /// </summary>
    public bool SoloGuardarUnidades { get; init; }

    // ==================================================================
    // Lo que se encontró
    // ==================================================================

    public object SapModel =>
        _sapModel ?? throw new EtabsException($"No hay conexión con {NombreDelDestino}.");

    /// <summary>El objeto de la aplicación (<c>cOAPI</c>): lo que recibe una macro de su GetObject.</summary>
    public object Aplicacion =>
        _etabs ?? throw new EtabsException($"No hay conexión con {NombreDelDestino}.");

    /// <summary>La interfaz <c>cOAPI</c> de la librería, si se supo.</summary>
    public Type? InterfazOapi => _tipoOapi;

    public string Programa { get; private set; } = string.Empty;

    /// <summary>La versión que da la API (GetProgramInfo), vacía si no la da.</summary>
    public string VersionDelPrograma { get; private set; } = string.Empty;

    /// <summary>El nivel del programa que da la API (Ultimate, Plus...), vacío si no lo da.</summary>
    public string NivelDelPrograma { get; private set; } = string.Empty;

    public string Modelo { get; private set; } = string.Empty;

    /// <summary>El modo que estaba elegido al conectar (con qué librería se empezó).</summary>
    public ModoConexion Modo { get; private set; } = ModoConexion.Etabs21;

    /// <summary>Con qué librería se conectó: la del modo o, si esa no estaba o no conectó, la del otro.</summary>
    public ModoConexion Libreria { get; private set; } = ModoConexion.Etabs21;

    /// <summary>El archivo de la librería con que se conectó (ruta completa).</summary>
    public string ArchivoDeLibreria { get; private set; } = string.Empty;

    /// <summary>La versión del archivo de esa librería; vacía si no se sabe.</summary>
    public string VersionDeLibreria { get; private set; } = string.Empty;

    /// <summary>
    /// Si se conectó con la librería del otro modo: por qué (la del modo no estaba, o no conectó) y con
    /// cuál sí. Null si fue con la del modo.
    /// </summary>
    public string? AvisoDeLibreria { get; private set; }

    /// <summary>«Conectado con la librería de ETABS 22 o más reciente (CSiAPIv1.dll)».</summary>
    public string TextoDeLibreria => LibreriasCsi.ConectadoCon(Libreria, Destino);

    /// <summary>Por dónde se conectó (para la bitácora y los mensajes).</summary>
    public string Via { get; private set; } = string.Empty;

    /// <summary>Si el modelo está en una ventana que abrió CadLink (el último recurso).</summary>
    public bool AbiertoPorCadLink { get; private set; }

    /// <summary>
    /// Lo que respondió <c>GetObject</c> del Helper de la librería cuando falló: es lo que una macro
    /// recibe si ninguna vía responde, para que diga lo mismo que en Excel.
    /// </summary>
    public Exception? ErrorDelHelper { get; private set; }

    /// <summary>
    /// Qué se intentó y qué pasó en cada intento. Se muestra al usuario cuando la
    /// conexión falla, para no dejarlo adivinando.
    /// </summary>
    public string Diagnostico => string.Join(Environment.NewLine, _bitacora);

    /// <summary>
    /// Se conecta con la secuencia de STRUCTURAL DESIGN, probando cada vía hasta que una entregue
    /// un <c>SapModel</c> utilizable.
    /// </summary>
    /// <remarks>
    /// <b>La prueba de que una vía sirve es que entregue el SapModel</b>, no que
    /// devuelva un objeto.
    /// <para>
    /// Antes esto era <c>PorObjetoActivo() ?? PorHelper()</c>, y ahí estaba el
    /// error: la vía del objeto activo <i>sí</i> devuelve un objeto, así que la del
    /// Helper nunca llegaba a probarse. Cuando ese objeto fallaba al pedirle el
    /// SapModel con <c>InvalidCastException</c>, se abandonaba todo teniendo
    /// todavía sin usar la vía que CSI documenta, que es precisamente la del
    /// Helper. Ahora cada candidato se valida y solo se falla si fallan todos.
    /// </para>
    /// </remarks>
    public void Conectar()
    {
        // ANTES de cargar la libreria: la de ETABS y la de SAP2000 son distintas, y los
        // tipos del enlace temprano salen de ella. Sin esto se encontraba el objeto de
        // SAP2000 pero se intentaba castear con las interfaces de ETABS, y fallaba con
        // «Object does not match target type». Ver EtabsAssembly.ParaSap2000.
        EtabsAssembly.ParaSap2000 = Destino == ProgramaCsi.Sap2000;

        _bitacora.Clear();
        _helper = null;
        _tipoHelper = null;
        _helperBuscado = false;
        _libreriaEnUso = null;
        _tipoOapi = null;
        _procesos = null;
        _otroModelo = null;
        _motivo = null;
        Via = string.Empty;
        AbiertoPorCadLink = false;
        ErrorDelHelper = null;
        AvisoDeLibreria = null;
        Modo = EtabsAssembly.Modo;

        // Las vías, con la librería del modo y, si no está o no conecta, con la del otro: las dos le
        // hablan al mismo programa. Cada librería se carga antes que sus vías, venga por donde venga el
        // objeto: sus interfaces son las que le sacan el SapModel (IntentarSapModel), también al objeto
        // activo.
        var librerias = LibreriasCsi.EnOrden(Modo);

        foreach (var libreria in librerias)
        {
            if (UsarLibreria(libreria) && ProbarLasVias())
            {
                break;
            }
        }

        // Una ventana que CadLink ya abrió con el modelo (en otra lectura o en otra macro): se usa
        // sin volver a preguntar ni a abrir. Y si nada, el último recurso, UNA vez (es el que pregunta),
        // con la primera librería que trae su Helper: la del modo, si está.
        if (_sapModel is null && !UsarVentanaDeCadLink() && PuedeAbrirElModelo)
        {
            foreach (var libreria in librerias)
            {
                if (UsarLibreria(libreria, anotar: false) && HelperDeLaLibreria() is not null)
                {
                    AbrirElModeloEnOtraVentana();
                    break;
                }
            }
        }

        if (_sapModel is null)
        {
            throw new EtabsException(MensajeSinConexion());
        }

        // Si no fue con la del modo, se dice por qué y con cuál.
        AvisoDeLibreria = Libreria == Modo
            ? null
            : LibreriasCsi.AvisoDeOtraLibreria(Modo, Libreria, Destino, EtabsAssembly.UltimaBusqueda(Destino, Modo)?.Encontrada is not null);
        _bitacora.Add(TextoDeLibreria + (AvisoDeLibreria is null ? "." : ". " + AvisoDeLibreria));

        LeerInfo();

        if (SoloGuardarUnidades)
        {
            GuardarUnidades();
        }
        else
        {
            FijarUnidades();
        }
    }

    /// <summary>
    /// Pone la librería de un modo para lo que sigue (sus interfaces le hablan al programa) y, si es otra,
    /// olvida el Helper y la interfaz cOAPI de la anterior. False si no se encontró.
    /// </summary>
    private bool UsarLibreria(ModoConexion libreria, bool anotar = true)
    {
        var desde = EtabsAssembly.Bitacora.Count;
        EtabsAssembly.Libreria = libreria;
        var asm = EtabsAssembly.Cargar();

        // Lo que anotó la búsqueda, en la bitácora de esta conexión. Con un for y no con foreach: la
        // bitácora de la librería es de todos (una macro puede estar escribiendo en ella).
        for (var i = desde; i < EtabsAssembly.Bitacora.Count; i++)
        {
            _bitacora.Add(EtabsAssembly.Bitacora[i]);
        }

        if (_libreriaEnUso != libreria)
        {
            _helper = null;
            _tipoHelper = null;
            _helperBuscado = false;
            _tipoOapi = null;
            _libreriaEnUso = libreria;
        }

        if (anotar)
        {
            var cual = $"{LibreriasCsi.Dll(libreria, Destino)}, la librería de {LibreriasCsi.NombreDeLaLibreria(libreria, Destino)}";
            _bitacora.Add(asm is null ? $"— {cual}: no se encontró." : $"— Con {cual}: {EtabsAssembly.RutaCargada}");
        }

        return asm is not null;
    }

    /// <summary>Las vías de la secuencia, con la librería que está puesta. True si una entregó el modelo.</summary>
    private bool ProbarLasVias()
    {
        // La secuencia de STRUCTURAL DESIGN: el Helper de la librería, el objeto activo y, con varias
        // instancias, cada proceso. La librería va PRIMERO: es la vía que de verdad funciona; las
        // demás se conservan de respaldo. Una macro que pidió otra (GetObject(, ...)) empieza por esa.
        var vias = new (string Nombre, ViaCsi Via, Func<IEnumerable<object>> Candidatos)[]
        {
            ("el Helper de la librería (GetObject)", ViaCsi.Helper, PorEnsamblado),
            ("el Helper registrado por COM", ViaCsi.Helper, PorHelper),
            ("el objeto activo por su ProgID (GetActiveObject)", ViaCsi.ObjetoActivo, PorObjetoActivo),
            ("su proceso (GetObjectProcess)", ViaCsi.PorProceso, PorProceso)
        };

        foreach (var (nombre, _, candidatos) in vias.OrderBy(v => v.Via == Primera ? 0 : 1))
        {
            if (candidatos().Any(c => Aceptar(c, nombre)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>La librería puesta es la de la conexión: su modo, su archivo y su versión.</summary>
    private void TomarLaLibreria()
    {
        Libreria = EtabsAssembly.Libreria;
        ArchivoDeLibreria = EtabsAssembly.RutaCargada;
        VersionDeLibreria = EtabsAssembly.VersionCargada;
    }

    /// <summary>
    /// Pone en EtabsAssembly el programa y la librería de esta conexión: sus interfaces son las que le
    /// hablan a sus objetos. Para usarla después de que otra conexión cambió de librería (las macros, al
    /// regresar las unidades: ObjetosCsi.AlTerminarLaMacro).
    /// </summary>
    public void UsarSuLibreria()
    {
        EtabsAssembly.ParaSap2000 = Destino == ProgramaCsi.Sap2000;
        EtabsAssembly.Libreria = Libreria;
        EtabsAssembly.Cargar();
    }

    /// <summary>
    /// Lo que dice «Probar conexión»: el modo, la librería que se usó (archivo y versión), el programa con
    /// su versión (si la API la da), el modelo abierto y por dónde se conectó; y el aviso si fue con la
    /// librería del otro modo.
    /// </summary>
    public string ResumenDeLaConexion()
    {
        var s = new StringBuilder();
        s.AppendLine($"Modo     : {LibreriasCsi.Nombre(Modo)} (botón «{LibreriasCsi.TextoDelBoton(Modo)}» de la barra de arriba)");
        s.AppendLine($"Librería : {LibreriasCsi.Dll(Libreria, Destino)}" + (VersionDeLibreria.Length > 0 ? $", versión {VersionDeLibreria}" : string.Empty));
        s.AppendLine($"           {ArchivoDeLibreria}");
        s.AppendLine($"Programa : {Programa}" + (NivelDelPrograma.Length > 0 ? $" ({NivelDelPrograma})" : string.Empty));
        s.AppendLine($"Modelo   : {Modelo}");
        s.Append($"Vía      : {Via}");

        if (AvisoDeLibreria is { } aviso)
        {
            s.AppendLine().AppendLine().Append("Aviso    : ").Append(aviso);
        }

        return s.ToString();
    }

    /// <summary>
    /// Un candidato sirve si entrega el SapModel y, si se pidió un modelo, si es ese. Si sirve, es la
    /// conexión; si no, se suelta.
    /// </summary>
    private bool Aceptar(object candidato, string via)
    {
        var sap = IntentarSapModel(candidato);

        if (sap is null)
        {
            Soltar(candidato);
            return false;
        }

        if (ModeloPedido is { Length: > 0 } pedido)
        {
            var archivo = Archivo(sap);

            if (!MismoArchivo(archivo, pedido))
            {
                // Como STRUCTURAL DESIGN: nunca se cambia el modelo de la sesión del usuario.
                _otroModelo ??= archivo.Length > 0 ? archivo : "un modelo sin guardar";
                _bitacora.Add($"{NombreDelDestino} por {via} tiene abierto «{_otroModelo}», no «{pedido}»: esa sesión no se usa ni se toca.");
                Soltar(sap);
                Soltar(candidato);
                return false;
            }
        }

        _etabs = candidato;
        _sapModel = sap;
        Via = via;
        AbiertoPorCadLink = EsVentanaDeCadLink(candidato);
        TomarLaLibreria();
        _bitacora.Add($"CONECTADO por: {via}.");
        return true;
    }

    /// <summary>
    /// Pide el <c>SapModel</c> a un candidato, probando los tres mecanismos de
    /// enlace tardío. Devuelve <c>null</c> si ninguno funciona.
    /// </summary>
    /// <remarks>
    /// Hacen falta tres porque <c>InvalidCastException: Specified cast is not
    /// valid</c> al pedir <c>SapModel</c> es justo lo que ocurre cuando el objeto
    /// que entrega la ROT no se puede usar por <c>IDispatch</c>: la API de ETABS es
    /// un ensamblado .NET expuesto por COM, y según cómo quede el envoltorio, la
    /// llamada hay que hacerla por reflexión sobre el tipo real o sobre la interfaz
    /// que declara la propiedad, no por <c>IDispatch</c>.
    /// </remarks>
    private object? IntentarSapModel(object candidato)
    {
        // El tipo REAL del candidato se anota siempre. Es el dato que faltaba para
        // entender el diagnóstico: si aquí sale 'System.__ComObject', ya se sabe que
        // ninguna vía basada en GetType() puede funcionar, y no hay que seguir
        // buscando el problema en ETABS.
        _bitacora.Add($"Objeto de {NombreDelDestino}: tipo en ejecución '{candidato.GetType().FullName}'.");

        // 1) LA VIA BUENA: la interfaz cOAPI que declara la propiedad, sacada del
        //    ensamblado. Va primero porque es la única que funciona con el
        //    envoltorio COM, que es el caso normal.
        foreach (var tipo in TiposQueDeclaranSapModel())
        {
            try
            {
                var prop = tipo.GetProperty("SapModel");
                if (prop is null)
                {
                    continue;
                }

                var sap = prop.GetValue(candidato);
                if (sap is not null)
                {
                    _bitacora.Add($"SapModel: obtenido por la interfaz '{tipo.FullName}'.");
                    return sap;
                }

                _bitacora.Add($"SapModel por '{tipo.Name}': devolvió vacío.");
            }
            catch (Exception ex)
            {
                _bitacora.Add($"SapModel por '{tipo.Name}': " + Detalle(ex));
            }
        }

        // 2) IDispatch, que es lo que hace VBA
        try
        {
            var sap = Com.Get(candidato, "SapModel");
            if (sap is not null)
            {
                _bitacora.Add("SapModel: obtenido por IDispatch.");
                return sap;
            }
        }
        catch (Exception ex)
        {
            _bitacora.Add("SapModel por IDispatch: " + Detalle(ex));
        }

        // 3) Reflexión sobre el tipo real del envoltorio
        try
        {
            var prop = candidato.GetType().GetProperty("SapModel");
            var sap = prop?.GetValue(candidato);
            if (sap is not null)
            {
                _bitacora.Add("SapModel: obtenido por reflexión sobre el tipo.");
                return sap;
            }

            _bitacora.Add("SapModel por reflexión: el tipo no expone la propiedad.");
        }
        catch (Exception ex)
        {
            _bitacora.Add("SapModel por reflexión: " + Detalle(ex));
        }

        // 4) Reflexión sobre las interfaces que el propio tipo declara implementar
        foreach (var iface in candidato.GetType().GetInterfaces())
        {
            try
            {
                var prop = iface.GetProperty("SapModel");
                if (prop is null)
                {
                    continue;
                }

                var sap = prop.GetValue(candidato);
                if (sap is not null)
                {
                    _bitacora.Add($"SapModel: obtenido por la interfaz '{iface.Name}'.");
                    return sap;
                }
            }
            catch (Exception ex)
            {
                _bitacora.Add($"SapModel por la interfaz '{iface.Name}': " + Detalle(ex));
            }
        }

        return null;
    }

    /// <summary>
    /// Tipos del ensamblado de ETABS que declaran <c>SapModel</c>, el más probable
    /// primero.
    /// </summary>
    /// <remarks>
    /// Primero el tipo de retorno de <c>GetObject</c>, que es el dato más fiable que
    /// existe: el propio ensamblado dice qué interfaz devuelve. Después, por si esa
    /// vía no se recorrió, cualquier tipo del ensamblado que declare la propiedad.
    /// Se busca <b>por miembro y no por nombre de tipo</b> a propósito: si CSI
    /// renombra <c>cOAPI</c> en una versión futura, esto sigue funcionando.
    /// </remarks>
    private IEnumerable<Type> TiposQueDeclaranSapModel()
    {
        var vistos = new HashSet<Type>();

        if (_tipoOapi is not null && vistos.Add(_tipoOapi))
        {
            yield return _tipoOapi;
        }

        foreach (var t in EtabsAssembly.TiposQueDeclaran("SapModel"))
        {
            if (vistos.Add(t))
            {
                yield return t;
            }
        }
    }

    /// <summary>
    /// Busca un método por nombre en el tipo <b>y en sus interfaces</b>.
    /// </summary>
    /// <remarks>
    /// <b>Por esto fallaba la vía de la librería con «el Helper no tiene
    /// GetObject(string)».</b> <c>Helper</c> implementa <c>cHelper</c>, y cuando una
    /// clase implementa una interfaz de forma <b>explícita</b>, sus métodos no
    /// aparecen al preguntárselos a la clase: hay que preguntárselos a la interfaz.
    /// El método sí existía; se estaba mirando en el sitio equivocado.
    /// <para>
    /// La firma exacta se prueba primero y el nombre después, porque una versión
    /// puede declarar el parámetro de otro modo y aquí lo que importa es encontrar
    /// el método, no validar su firma.
    /// </para>
    /// </remarks>
    private MethodInfo? MetodoDe(Type tipo, string nombre, params Type[] firma)
    {
        MethodInfo? PorNombre(Type t)
        {
            try
            {
                return t.GetMethod(nombre, firma)
                       ?? t.GetMethods().FirstOrDefault(m =>
                              m.Name == nombre &&
                              m.GetParameters().Length == firma.Length);
            }
            catch (Exception)
            {
                // Un tipo que no se puede reflejar simplemente no aporta.
                return null;
            }
        }

        var encontrado = PorNombre(tipo);
        if (encontrado is not null)
        {
            return encontrado;
        }

        foreach (var iface in tipo.GetInterfaces())
        {
            encontrado = PorNombre(iface);
            if (encontrado is not null)
            {
                _bitacora.Add(
                    $"Librería: '{nombre}' se encontró en la interfaz " +
                    $"'{iface.Name}', no en la clase '{tipo.Name}'.");
                return encontrado;
            }
        }

        return null;
    }

    // ==================================================================
    // Las vías de la secuencia
    // ==================================================================

    /// <summary>
    /// 1. El <c>Helper</c> de la librería: <c>GetObject(ProgID)</c>, que se engancha a la instancia
    /// que ya está abierta.
    /// </summary>
    /// <remarks>
    /// Al cargar el ensamblado, los objetos que devuelve son tipos .NET de verdad
    /// y la reflexión sobre ellos funciona con normalidad. Es el equivalente de la
    /// <i>referencia</i> a ETABSv1.dll que tiene la macro de VBA, pero resuelta en
    /// tiempo de ejecución, para no atar el binario a una versión de ETABS.
    /// </remarks>
    private IEnumerable<object> PorEnsamblado()
    {
        var obj = GetObjectDelHelper();

        if (obj is not null)
        {
            yield return obj;
        }
    }

    private object? GetObjectDelHelper()
    {
        var helper = HelperDeLaLibreria();

        if (helper is null || _tipoHelper is null)
        {
            return null;
        }

        var tipoHelper = _tipoHelper;

        try
        {
            var m = MetodoDe(tipoHelper, "GetObject", typeof(string));
            if (m is not null)
            {
                // El tipo de RETORNO es la interfaz cOAPI. Se guarda porque es la
                // única forma fiable de llegar después a SapModel.
                _tipoOapi = m.ReturnType;
                _bitacora.Add($"Librería: GetObject devuelve '{m.ReturnType.FullName}'.");

                var obj = m.Invoke(helper, new object?[] { ProgIdApp });
                if (obj is not null)
                {
                    _bitacora.Add($"Librería: GetObject entregó el objeto de {NombreDelDestino}.");
                    return obj;
                }

                _bitacora.Add("Librería: GetObject devolvió vacío.");
            }
            else
            {
                // Si no se encuentra, se LISTA lo que el Helper sí tiene. Sin esto,
                // el mensaje anterior («no tiene GetObject») dejaba el problema sin
                // salida: no había modo de saber cómo se llama el método de verdad.
                _bitacora.Add(
                    "Librería: no se encontró GetObject(string) ni en el Helper ni en " +
                    "sus interfaces. Métodos disponibles: " + MiembrosDe(tipoHelper));
            }
        }
        catch (Exception ex)
        {
            // Lo que dijo el Helper es lo que verá una macro si ninguna vía responde.
            ErrorDelHelper ??= ex is TargetInvocationException { InnerException: { } interna } ? interna : ex;
            _bitacora.Add("Librería, GetObject: " + Detalle(ex));
        }

        return null;
    }

    /// <summary>El Helper de la librería, creado una vez por conexión. Null si no hay librería o no lo trae.</summary>
    private object? HelperDeLaLibreria()
    {
        // Se busca una sola vez por conexión: lo piden tres vías y el último recurso, y sin librería
        // cada búsqueda vuelve a recorrer los procesos y las carpetas de CSI.
        if (_helperBuscado)
        {
            return _helper;
        }

        _helperBuscado = true;

        // La librería ya la cargó UsarLibreria (y su búsqueda ya está en la bitácora): aquí sale de la
        // cache. Lo que anote una búsqueda nueva también se incorpora.
        var desde = EtabsAssembly.Bitacora.Count;
        var asm = EtabsAssembly.Cargar();

        for (var i = desde; i < EtabsAssembly.Bitacora.Count; i++)
        {
            _bitacora.Add(EtabsAssembly.Bitacora[i]);
        }

        if (asm is null)
        {
            _bitacora.Add($"Librería de {NombreDelDestino}: no se encontró.");
            return null;
        }

        Type? tipoHelper;
        try
        {
            // El Helper del espacio de nombres de la librería (ETABSv1, SAP2000v1 o, en la común,
            // CSiAPIv1); si no, el del programa; y si no, la clase que implementa cHelper: la búsqueda
            // tolerante, porque el espacio de nombres de la común no se pudo confirmar.
            tipoHelper = asm.GetType(EspacioDeLaLibreria + ".Helper")
                         ?? asm.GetType(PrefijoTipos + ".Helper")
                         ?? LibreriasCsi.ClaseHelper(asm);
        }
        catch (Exception ex)
        {
            _bitacora.Add("Librería: no se pudieron leer sus tipos: " + Detalle(ex));
            return null;
        }

        if (tipoHelper is null)
        {
            _bitacora.Add("Librería: no tiene la clase 'Helper'. ¿Es de otro programa?");
            return null;
        }

        try
        {
            _helper = Activator.CreateInstance(tipoHelper);
        }
        catch (Exception ex)
        {
            _bitacora.Add("Librería: no se pudo crear el Helper: " + Detalle(ex));
            return null;
        }

        if (_helper is null)
        {
            _bitacora.Add("Librería: el Helper salió vacío.");
            return null;
        }

        _tipoHelper = tipoHelper;
        return _helper;
    }

    /// <summary>
    /// 3. <c>GetObjectProcess(ProgID, pid)</c> con cada proceso del programa: hace falta cuando hay
    /// VARIAS instancias abiertas, porque entonces GetObject no sabe a cuál engancharse, y cuando
    /// GetObject falla con el programa abierto.
    /// </summary>
    private IEnumerable<object> PorProceso()
    {
        var helper = HelperDeLaLibreria();
        var tipoHelper = _tipoHelper;
        var m = helper is null || tipoHelper is null ? null : MetodoDe(tipoHelper, "GetObjectProcess", typeof(string), typeof(int));

        if (helper is null || m is null)
        {
            yield break;
        }

        _tipoOapi ??= m.ReturnType;

        foreach (var p in Procesos())
        {
            var obj = ObjetoDelProceso(helper, m, p.Pid);

            if (obj is not null)
            {
                yield return obj;
            }
        }
    }

    private object? ObjetoDelProceso(object helper, MethodInfo m, int pid)
    {
        try
        {
            var obj = m.Invoke(helper, new object?[] { ProgIdApp, pid });
            if (obj is not null)
            {
                _bitacora.Add($"Librería: GetObjectProcess entregó {NombreDelDestino} (pid {pid}).");
                return obj;
            }

            _bitacora.Add($"Librería, GetObjectProcess(pid {pid}): devolvió vacío.");
        }
        catch (Exception ex)
        {
            _bitacora.Add($"Librería, GetObjectProcess(pid {pid}): " + Detalle(ex));
        }

        return null;
    }

    /// <summary>Los procesos del programa, preguntados una vez por conexión.</summary>
    private IReadOnlyList<ProcesoCsi> Procesos()
    {
        if (_procesos is not null)
        {
            return _procesos;
        }

        try
        {
            _procesos = Sistema.Procesos(Destino);
        }
        catch (Exception ex)
        {
            _bitacora.Add("No se pudo listar los procesos: " + Detalle(ex));
            _procesos = Array.Empty<ProcesoCsi>();
        }

        _bitacora.Add(_procesos.Count == 0
            ? $"No hay ningún proceso de {NombreDelDestino} corriendo."
            : $"Procesos de {NombreDelDestino}: " + string.Join(", ", _procesos.Select(p => $"pid {p.Pid}")));
        return _procesos;
    }

    /// <summary>
    /// Los procesos del programa que están corriendo: su pid y, si se deja leer, su ejecutable.
    /// La implementación de Windows de <see cref="SistemaCsi.Procesos"/>.
    /// </summary>
    internal static List<ProcesoCsi> ProcesosEtabs(ProgramaCsi programa)
    {
        var lista = new List<ProcesoCsi>();

        // Se mira la bandera ESTÁTICA de EtabsAssembly, que Conectar fija con el destino antes de
        // llegar aquí: si quien pregunta es de otro programa, no hay procesos que darle.
        if ((programa == ProgramaCsi.Sap2000) != EtabsAssembly.ParaSap2000)
        {
            return lista;
        }

        try
        {
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    // El nombre del proceso depende del programa: 'ETABS' o 'SAP2000', y EMPIEZA
                    // con él (ETABS.exe, SAP2000.exe). Con «contiene» entraba cualquier proceso que
                    // lo dijera en medio, como la prueba «prueba-macros-etabs».
                    if (p.ProcessName.StartsWith(
                            EtabsAssembly.ParaSap2000 ? "sap2000" : "etabs",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        lista.Add(new ProcesoCsi(p.Id, EjecutableDe(p)));
                    }
                }
                catch (InvalidOperationException)
                {
                    // El proceso terminó mientras se leía.
                }
                finally
                {
                    p.Dispose();
                }
            }
        }
        catch (Exception)
        {
            // Sin la lista de procesos solo se pierde este respaldo.
        }

        return lista;
    }

    /// <summary>El ejecutable de un proceso; null si no se deja leer (otro usuario, o administrador).</summary>
    private static string? EjecutableDe(Process p)
    {
        try
        {
            return p.MainModule?.FileName;
        }
        catch (Exception)
        {
            // MainModule falla si el proceso es de otra arquitectura o si no hay permisos.
            return null;
        }
    }

    /// <summary>2. El objeto activo: <c>GetActiveObject(ProgID)</c>, el <c>GetObject(, ...)</c> de VBA.</summary>
    private IEnumerable<object> PorObjetoActivo()
    {
        object? obj = null;

        try
        {
            obj = Sistema.ObjetoActivo(ProgIdApp);
            _bitacora.Add(obj is null ? $"Objeto activo '{ProgIdApp}': no hay." : $"Objeto activo '{ProgIdApp}': encontrado.");
        }
        catch (Exception ex)
        {
            _bitacora.Add($"Objeto activo '{ProgIdApp}': {Detalle(ex)}");
        }

        if (obj is not null)
        {
            yield return obj;
        }
    }

    /// <summary>El Helper registrado por COM con su ProgID: el <c>CreateObject</c> del Helper en VBA.</summary>
    private IEnumerable<object> PorHelper()
    {
        foreach (var progId in ProgIdsHelper)
        {
            var obj = GetObjectDelHelperRegistrado(progId);

            if (obj is not null)
            {
                yield return obj;
            }
        }
    }

    private object? GetObjectDelHelperRegistrado(string progId)
    {
        try
        {
            var helper = Sistema.HelperRegistrado(progId);
            if (helper is null)
            {
                _bitacora.Add($"Helper '{progId}': no está registrado.");
                return null;
            }

            var obj = Com.Call(helper, "GetObject", new object?[] { ProgIdApp });
            if (obj is not null)
            {
                _bitacora.Add($"Helper '{progId}': entregó el objeto de {NombreDelDestino}.");
                return obj;
            }

            _bitacora.Add($"Helper '{progId}': devolvió vacío.");
        }
        catch (Exception ex)
        {
            _bitacora.Add($"Helper '{progId}': {Detalle(ex)}");
        }

        return null;
    }

    // ==================================================================
    // 4. El último recurso: el modelo en otra ventana, por la API
    // ==================================================================

    /// <summary>
    /// Si el programa está abierto pero no se deja enganchar y se sabe qué modelo tiene, se ofrece
    /// abrirlo en otra ventana del programa, por la API. Solo con permiso: tarda y ocupa una licencia.
    /// </summary>
    /// <remarks>
    /// Es el último paso de <c>ConectorEtabs.conectar</c>: <c>helper.CreateObject(ruta del exe)</c>,
    /// <c>ApplicationStart()</c> y <c>SapModel.File.OpenFile(modelo)</c>. El modelo es el pedido o el
    /// que dice la línea de comandos del proceso (<c>detectar_modelo_abierto_en_windows</c>), y el
    /// ejecutable el del mismo proceso (la misma versión que tiene abierta el usuario) o el
    /// instalado. Con el programa cerrado y sin modelo pedido no se ofrece nada: no hay qué leer.
    /// </remarks>
    private void AbrirElModeloEnOtraVentana()
    {
        // Sin el Helper de la librería no hay con qué abrirlo: no se le pregunta al usuario algo que
        // no se puede hacer (el mensaje será el de la librería que falta).
        if (HelperDeLaLibreria() is null || _tipoHelper is null)
        {
            return;
        }

        var procesos = Procesos();
        var modelo = ModeloPedido;

        if (_otroModelo is not null)
        {
            _motivo = $"{NombreDelDestino} tiene abierto «{_otroModelo}» y no «{ModeloPedido}». CadLink no le cambia el " +
                      $"modelo a tu sesión (podría tener cambios sin guardar): abre «{ModeloPedido}» en {NombreDelDestino}, " +
                      "o lee el que tienes abierto.";
            return;
        }

        if (modelo is null)
        {
            if (procesos.Count == 0)
            {
                _motivo = $"{NombreDelDestino} no está abierto.";
                return;
            }

            modelo = ModeloDeLaLineaDeComandos(procesos);

            if (modelo is null)
            {
                _motivo = $"{NombreDelDestino} está abierto, pero no se deja enganchar y no se pudo saber qué modelo tiene: " +
                          $"su línea de comandos no lo dice (el modelo se abrió desde {NombreDelDestino}, no con doble clic en el " +
                          "archivo) o Windows no la deja leer (pasa cuando uno de los dos programas corre como administrador " +
                          "y el otro no).";
                return;
            }
        }

        if (!File.Exists(modelo))
        {
            _motivo = $"No se encontró el archivo del modelo «{modelo}».";
            return;
        }

        var clave = Normal(modelo);

        if (NoAbrir?.Contains(clave) == true)
        {
            _motivo = $"{NombreDelDestino} está abierto con «{modelo}», pero no se deja enganchar, y no se quiso abrir ese modelo en otra ventana.";
            return;
        }

        var exe = procesos.Select(p => p.Ejecutable).FirstOrDefault(e => !string.IsNullOrEmpty(e) && File.Exists(e));

        if (exe is null)
        {
            try
            {
                exe = Sistema.Instalaciones(Destino).FirstOrDefault(File.Exists);
            }
            catch (Exception ex)
            {
                _bitacora.Add("No se pudo buscar dónde está instalado: " + Detalle(ex));
            }
        }

        var propuesta = new AperturaPropuesta(Destino, modelo, exe, procesos.Count > 0);
        var confirmar = ConfirmarAbrirModelo ?? ConfirmacionPorOmision;
        bool si;

        try
        {
            si = confirmar?.Invoke(propuesta) == true;
        }
        catch (Exception ex)
        {
            _bitacora.Add("No se pudo preguntar si se abre el modelo: " + Detalle(ex));
            si = false;
        }

        var respuesta = si ? "Sí" : confirmar is null ? "nadie lo puede decidir aquí" : "No";
        _bitacora.Add($"¿Abrir «{modelo}» en otra ventana de {NombreDelDestino}? {respuesta}.");

        if (!si)
        {
            NoAbrir?.Add(clave);
            _motivo = procesos.Count > 0
                ? $"{NombreDelDestino} está abierto con «{modelo}», pero no se deja enganchar, y no se aceptó abrir ese modelo en otra ventana."
                : $"{NombreDelDestino} no está abierto y no se aceptó abrir «{modelo}».";
            return;
        }

        Abrir(modelo, exe);
    }

    /// <summary>El primer .EDB (o .SDB) que existe en la línea de comandos de los procesos.</summary>
    private string? ModeloDeLaLineaDeComandos(IReadOnlyList<ProcesoCsi> procesos)
    {
        IReadOnlyDictionary<int, string> lineas;

        try
        {
            lineas = Sistema.LineasDeComandos(procesos.Select(p => p.Pid).ToList());
        }
        catch (Exception ex)
        {
            _bitacora.Add("No se pudo leer la línea de comandos de los procesos: " + Detalle(ex));
            return null;
        }

        foreach (var p in procesos)
        {
            if (!lineas.TryGetValue(p.Pid, out var linea))
            {
                _bitacora.Add($"Línea de comandos del pid {p.Pid}: no se pudo leer.");
                continue;
            }

            _bitacora.Add($"Línea de comandos del pid {p.Pid}: {linea}");

            if (SistemaCsi.ModelosEnLaLinea(linea, Extension).FirstOrDefault(File.Exists) is { } m)
            {
                return Path.GetFullPath(m);
            }
        }

        return null;
    }

    /// <summary>Abre el modelo en una ventana nueva del programa, por la API, y lo deja como la conexión.</summary>
    private void Abrir(string modelo, string? exe)
    {
        var helper = HelperDeLaLibreria();
        var reloj = Stopwatch.StartNew();
        object? app = null;

        if (helper is null || _tipoHelper is null)
        {
            _motivo = $"No se pudo abrir «{modelo}»: hace falta el Helper de la librería de {NombreDelDestino}.";
            return;
        }

        try
        {
            // Con el ejecutable del proceso (la misma versión del usuario) o el instalado; si no se
            // sabe ninguno, la versión que registró CSI para su ProgID.
            if (exe is not null && MetodoDe(_tipoHelper, "CreateObject", typeof(string)) is { } crear)
            {
                app = crear.Invoke(helper, new object?[] { exe });
                _bitacora.Add($"Librería: CreateObject({exe}).");
            }

            if (app is null && MetodoDe(_tipoHelper, "CreateObjectProgID", typeof(string)) is { } porProgId)
            {
                app = porProgId.Invoke(helper, new object?[] { ProgIdApp });
                _bitacora.Add($"Librería: CreateObjectProgID({ProgIdApp}).");
            }

            if (app is null)
            {
                throw new EtabsException($"la librería no pudo crear {NombreDelDestino} (CreateObject).");
            }

            // ApplicationStart con lo que diga su firma: en ETABS no lleva nada y en SAP2000 trae
            // unidades, visible y archivo, todos opcionales.
            var arranque = Com.Call(app, "ApplicationStart", Array.Empty<object?>());
            if (arranque is not null && Convert.ToInt32(arranque, System.Globalization.CultureInfo.InvariantCulture) != 0)
            {
                throw new EtabsException($"{NombreDelDestino} no arrancó (ApplicationStart devolvió {arranque}).");
            }

            var sap = IntentarSapModel(app) ?? throw new EtabsException($"la ventana nueva de {NombreDelDestino} no entregó el SapModel.");
            var archivoDeLaApi = Com.TryGet(sap, "File") ?? throw new EtabsException($"{NombreDelDestino} no expone File para abrir el modelo.");
            var abrio = Com.CallRet(archivoDeLaApi, "OpenFile", new object?[] { modelo });
            if (abrio != 0)
            {
                throw new EtabsException($"{NombreDelDestino} no pudo abrir el modelo (OpenFile devolvió {abrio}).");
            }

            var abierto = Archivo(sap);
            if (!MismoArchivo(abierto, modelo))
            {
                throw new EtabsException($"{NombreDelDestino} dice que tiene abierto «{abierto}» y no «{modelo}».");
            }

            lock (Ventanas)
            {
                Ventanas.Add(new VentanaDeCadLink(Destino, abierto, app, sap, _tipoOapi, MetodoParaCerrar(), EtabsAssembly.Libreria));
            }

            _etabs = app;
            _sapModel = sap;
            Via = $"una ventana nueva de {NombreDelDestino} que abrió CadLink con «{Path.GetFileName(abierto)}»";
            AbiertoPorCadLink = true;
            TomarLaLibreria();
            _bitacora.Add($"CONECTADO por: {Via} ({reloj.Elapsed.TotalSeconds:0.0} s). CadLink no guarda nada en ella y la cierra sin guardar.");
        }
        catch (Exception ex)
        {
            _motivo = $"No se pudo abrir «{modelo}» en otra ventana de {NombreDelDestino}: " +
                      (ex is EtabsException ? ex.Message : Detalle(ex));
            _bitacora.Add(_motivo);

            // La ventana que alcanzó a arrancar no se queda ocupando una licencia.
            if (app is not null)
            {
                try
                {
                    Com.Call(app, "ApplicationExit", new object?[] { false });
                }
                catch (Exception)
                {
                    // Si ya no responde, no hay nada que cerrar.
                }

                Soltar(app);
            }
        }
    }

    // ==================================================================
    // Las ventanas que abrió CadLink
    // ==================================================================

    /// <summary>
    /// Una ventana del programa que abrió CadLink con un modelo (el último recurso), con la librería con
    /// que se abrió: es la que le habla.
    /// </summary>
    private sealed record VentanaDeCadLink(ProgramaCsi Programa, string Modelo, object Aplicacion, object SapModel, Type? InterfazOapi, MethodInfo? Salir, ModoConexion Libreria);

    /// <summary>
    /// Las ventanas que abrió CadLink: se reusan (no se vuelve a preguntar ni a abrir) hasta que
    /// CadLink se cierra o el usuario las cierra.
    /// </summary>
    private static readonly List<VentanaDeCadLink> Ventanas = new();

    /// <summary>Cuántas ventanas del programa tiene abiertas CadLink.</summary>
    public static int VentanasDeCadLink
    {
        get
        {
            lock (Ventanas)
            {
                return Ventanas.Count;
            }
        }
    }

    private bool UsarVentanaDeCadLink()
    {
        VentanaDeCadLink[] candidatas;

        lock (Ventanas)
        {
            candidatas = Ventanas.Where(v => v.Programa == Destino && (ModeloPedido is null || MismoArchivo(v.Modelo, ModeloPedido))).ToArray();
        }

        foreach (var v in candidatas)
        {
            string archivo;

            // Se le habla con la librería con que se abrió, aunque el modo haya cambiado después.
            if (!UsarLibreria(v.Libreria, anotar: false))
            {
                continue;
            }

            try
            {
                archivo = Convert.ToString(Com.Call(v.SapModel, "GetModelFilename", new object?[] { true }), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch (Exception ex)
            {
                // El usuario la cerró, o ya no responde: se olvida.
                _bitacora.Add($"La ventana de {NombreDelDestino} que abrió CadLink con «{v.Modelo}» ya no responde ({Detalle(ex)}).");
                lock (Ventanas)
                {
                    Ventanas.Remove(v);
                }

                continue;
            }

            _etabs = v.Aplicacion;
            _sapModel = v.SapModel;
            _tipoOapi ??= v.InterfazOapi;
            Via = $"la ventana de {NombreDelDestino} que abrió CadLink con «{Path.GetFileName(archivo)}»";
            AbiertoPorCadLink = true;
            TomarLaLibreria();
            _bitacora.Add($"CONECTADO por: {Via}.");
            return true;
        }

        return false;
    }

    /// <summary>
    /// ApplicationExit(bool) de la librería del programa, guardado al abrir la ventana: al cerrar
    /// CadLink la librería cargada puede ser la del otro programa.
    /// </summary>
    private static MethodInfo? MetodoParaCerrar()
    {
        foreach (var t in EtabsAssembly.TiposQueDeclaran("ApplicationExit"))
        {
            try
            {
                if (t.GetMethods().FirstOrDefault(m => m.Name == "ApplicationExit" && m.GetParameters().Length == 1) is { } salir)
                {
                    return salir;
                }
            }
            catch (Exception)
            {
                // Un tipo que no se puede reflejar no aporta.
            }
        }

        return null;
    }

    private static bool EsVentanaDeCadLink(object obj)
    {
        lock (Ventanas)
        {
            return Ventanas.Any(v => ReferenceEquals(v.Aplicacion, obj) || ReferenceEquals(v.SapModel, obj));
        }
    }

    /// <summary>
    /// Cierra sin guardar (<c>ApplicationExit(false)</c>) las ventanas que abrió CadLink. Lo llama
    /// la App al cerrarse. Devuelve cuántas cerró; lo que no responde en unos segundos se deja.
    /// </summary>
    public static int CerrarVentanasDeCadLink(Action<string>? anotar = null)
    {
        VentanaDeCadLink[] todas;

        lock (Ventanas)
        {
            todas = Ventanas.ToArray();
            Ventanas.Clear();
        }

        var cerradas = 0;

        foreach (var v in todas)
        {
            var nombre = SistemaCsi.NombreDe(v.Programa);

            if (v.Salir is not { } salir)
            {
                anotar?.Invoke($"La ventana de {nombre} con «{v.Modelo}» no trae ApplicationExit: ciérrala a mano, sin guardar.");
                continue;
            }

            // En otro hilo y con tiempo: CadLink no se queda colgado al cerrarse si esa ventana no
            // contesta (diez segundos; ETABS se cierra en menos).
            var salida = Task.Run(() => salir.Invoke(v.Aplicacion, new object?[] { false }));

            try
            {
                if (salida.Wait(TimeSpan.FromSeconds(10)))
                {
                    cerradas++;
                    anotar?.Invoke($"Se cerró sin guardar la ventana de {nombre} que abrió CadLink con «{v.Modelo}».");
                }
                else
                {
                    anotar?.Invoke($"La ventana de {nombre} con «{v.Modelo}» no contestó: ciérrala a mano, sin guardar.");
                }
            }
            catch (AggregateException ex)
            {
                anotar?.Invoke($"La ventana de {nombre} con «{v.Modelo}» no se pudo cerrar ({Detalle(ex.GetBaseException())}).");
            }
        }

        return cerradas;
    }

    /// <summary>
    /// Lista los métodos públicos de un tipo y de sus interfaces, para el diagnóstico.
    /// </summary>
    /// <remarks>
    /// Es para que un fallo de nombre <b>se resuelva en un solo intento</b>. Decirle
    /// al usuario «el Helper no tiene GetObject» no le sirve de nada; enseñarle la
    /// lista de lo que sí tiene convierte el siguiente diagnóstico en la respuesta.
    /// </remarks>
    private static string MiembrosDe(Type tipo)
    {
        try
        {
            var nombres = new SortedSet<string>(StringComparer.Ordinal);

            void Recoger(Type t)
            {
                foreach (var m in t.GetMethods())
                {
                    if (m.IsSpecialName)
                    {
                        continue;
                    }

                    var args = string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name));
                    nombres.Add($"{m.Name}({args})");
                }
            }

            Recoger(tipo);

            foreach (var i in tipo.GetInterfaces())
            {
                Recoger(i);
            }

            return nombres.Count == 0 ? "(ninguno)" : string.Join(", ", nombres.Take(40));
        }
        catch (Exception ex)
        {
            return "(no se pudieron leer: " + ex.GetType().Name + ")";
        }
    }

    /// <summary>Mensaje de error útil: tipo, HRESULT y texto, desenvolviendo el interno.</summary>
    internal static string Detalle(Exception ex)
    {
        var e = ex;
        while (e is TargetInvocationException && e.InnerException is not null)
        {
            e = e.InnerException;
        }

        var s = new StringBuilder();
        s.Append(e.GetType().Name);

        if (e is COMException com)
        {
            s.Append($" 0x{(uint)com.HResult:X8}");
        }

        s.Append(": ").Append(e.Message.Replace(Environment.NewLine, " "));
        return s.ToString();
    }

    /// <summary>El mensaje cuando ninguna vía entregó el modelo.</summary>
    private string MensajeSinConexion()
    {
        // Si no se encontró ninguna de las dos librerías, ese es el problema de fondo y hay que decirlo
        // así (qué archivos se buscaron y dónde), en lugar de mandar a revisar el programa.
        if (LibreriasCsi.EnOrden(Modo).All(l => EtabsAssembly.UltimaBusqueda(Destino, l)?.Encontrada is null))
        {
            return EtabsAssembly.MensajeNoEncontrada();
        }

        var motivo = string.IsNullOrEmpty(_motivo) ? string.Empty : _motivo + "\n\n";

        return $"No pude obtener el modelo de {NombreDelDestino}.\n\n" + motivo +
               $"Las librerías de la API que se probaron (modo «{LibreriasCsi.TextoDelBoton(Modo)}», primero la suya):\n" +
               LibreriasCsi.Renglones(Destino, Modo) + "\n\n" +
               "Con cada una se probaron las vías de STRUCTURAL DESIGN (el Helper de la librería, el objeto\n" +
               $"activo y cada proceso de {NombreDelDestino}) y, al final, con su permiso, abrir el modelo en otra ventana.\n\n" +
               "Revisa que:\n" +
               $"  1. {NombreDelDestino} esté abierto, con un modelo cargado.\n" +
               $"  2. {NombreDelDestino} no tenga ningún cuadro de diálogo esperando " +
               "respuesta.\n" +
               $"  3. {NombreDelDestino} y esta aplicación corran igual: si " +
               $"{NombreDelDestino} está como\n" +
               "     administrador y esta aplicación no, o al revés, no se ven\n" +
               "     entre sí. Ciérralos y abre los dos del mismo modo.\n\n" +
               "Detalle de cada intento:\n" + Diagnostico;
    }

    // ==================================================================
    // Información y unidades
    // ==================================================================

    private void LeerInfo()
    {
        try
        {
            object?[] a = { string.Empty, string.Empty, string.Empty };
            Com.Call(SapModel, "GetProgramInfo", a, 0, 1, 2);
            Programa = $"{a[0]} {a[1]}".Trim();
            VersionDelPrograma = Convert.ToString(a[1], System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
            NivelDelPrograma = Convert.ToString(a[2], System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        }
        catch (Exception ex)
        {
            _bitacora.Add("GetProgramInfo: " + Detalle(ex));
            Programa = $"{NombreDelDestino} (versión no reportada)";
            VersionDelPrograma = string.Empty;
            NivelDelPrograma = string.Empty;
        }

        try
        {
            var r = Com.Call(SapModel, "GetModelFilename", new object?[] { true });
            Modelo = r?.ToString() ?? string.Empty;
        }
        catch (Exception ex)
        {
            _bitacora.Add("GetModelFilename: " + Detalle(ex));
            Modelo = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(Modelo))
        {
            Modelo = "(modelo sin guardar)";
        }
    }

    /// <summary>El archivo del modelo abierto (GetModelFilename), vacío si no contesta.</summary>
    private string Archivo(object sap)
    {
        try
        {
            return Convert.ToString(Com.Call(sap, "GetModelFilename", new object?[] { true }), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        }
        catch (Exception ex)
        {
            _bitacora.Add("GetModelFilename: " + Detalle(ex));
            return string.Empty;
        }
    }

    /// <summary>Si dos rutas son el mismo archivo (Windows no distingue mayúsculas).</summary>
    public static bool MismoArchivo(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);

    private static string Normal(string ruta)
    {
        try
        {
            return Path.GetFullPath(ruta.Trim().Trim('"'));
        }
        catch (Exception)
        {
            return ruta.Trim();
        }
    }

    /// <summary>
    /// Pone kN·m·C para leer en metros, guardando las unidades del usuario.
    /// </summary>
    /// <remarks>
    /// La macro las cambia y nunca las restaura: el ingeniero deja ETABS en kgf-cm,
    /// corre la macro, y lo encuentra en kN-m. Aquí se devuelven en <see cref="Dispose"/>.
    /// </remarks>
    private void FijarUnidades()
    {
        GuardarUnidades();

        try
        {
            Com.Call(SapModel, "SetPresentUnits", new object?[] { UnidadesKnMC });
        }
        catch (Exception ex)
        {
            _bitacora.Add("SetPresentUnits: " + Detalle(ex) + " (se leerá con las unidades actuales)");
        }
    }

    private void GuardarUnidades()
    {
        _unidadesOriginales = UnidadesDe(SapModel);
    }

    private static int? UnidadesDe(object sap)
    {
        try
        {
            var actuales = Com.Call(sap, "GetPresentUnits", Array.Empty<object?>());
            return actuales is null ? null : Convert.ToInt32(actuales, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Si el programa sigue contestando por esta conexión (GetModelFilename, lo mismo que se le
    /// pregunta a una ventana que abrió CadLink): false si el usuario lo cerró o ya no responde. Es lo
    /// que revisa ObjetosCsi antes de darle esta conexión a otra macro de la misma corrida.
    /// </summary>
    internal bool Responde()
    {
        if (_sapModel is null)
        {
            return false;
        }

        try
        {
            Com.Call(_sapModel, "GetModelFilename", new object?[] { true });
            return true;
        }
        catch (Exception ex)
        {
            _bitacora.Add("GetModelFilename: " + Detalle(ex) + " (ya no contesta)");
            return false;
        }
    }

    /// <summary>
    /// Regresa al programa las unidades que tenía al conectar, si cambiaron (las cambió la lectura o
    /// la macro). Devuelve qué hizo («de Ton-m-C a kgf-cm-C») o null si no hizo falta.
    /// </summary>
    public string? RegresarUnidades()
    {
        if (_sapModel is null || _unidadesOriginales is not { } antes)
        {
            return null;
        }

        var ahora = UnidadesDe(_sapModel);

        if (ahora == antes)
        {
            return null;
        }

        try
        {
            Com.Call(_sapModel, "SetPresentUnits", new object?[] { antes });
            return $"de {NombreDeUnidades(ahora)} a {NombreDeUnidades(antes)}";
        }
        catch (Exception)
        {
            // No vale la pena tapar el error real con este.
            return null;
        }
    }

    /// <summary>El nombre de unas unidades de la API (eUnits): 6 → «kN-m-C».</summary>
    public static string NombreDeUnidades(int? unidades) => unidades switch
    {
        1 => "lb-in-F",
        2 => "lb-ft-F",
        3 => "kip-in-F",
        4 => "kip-ft-F",
        5 => "kN-mm-C",
        6 => "kN-m-C",
        7 => "kgf-mm-C",
        8 => "kgf-m-C",
        9 => "N-mm-C",
        10 => "N-m-C",
        11 => "Ton-mm-C",
        12 => "Ton-m-C",
        13 => "kN-cm-C",
        14 => "kgf-cm-C",
        15 => "N-cm-C",
        16 => "Ton-cm-C",
        null => "(unidades que no se pudieron leer)",
        _ => $"unidades {unidades}",
    };

    /// <summary>Suelta una referencia COM que no se va a usar (nunca la de una ventana de CadLink).</summary>
    private static void Soltar(object? obj)
    {
        if (obj is null || !Marshal.IsComObject(obj) || EsVentanaDeCadLink(obj))
        {
            return;
        }

        try
        {
            Marshal.FinalReleaseComObject(obj);
        }
        catch (Exception)
        {
            // Soltar la referencia es limpieza; si falla no cambia nada.
        }
    }

    public void Dispose()
    {
        RegresarUnidades();

        // La ventana que abrió CadLink no se suelta: se reusa hasta que CadLink se cierra.
        Soltar(_sapModel);
        Soltar(_etabs);

        _sapModel = null;
        _etabs = null;
    }
}
