using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS LLAMADAS DE UNA MACRO A ETABS Y SAP2000, CON RELOJ
//
//  «SINCRONIZAR CON ETABS» del libro 2. ANALISIS DE CARGAS: despues de «Aceptar», la macro le pide a
//  ETABS desbloquear el modelo, crear los patrones que falten, la tabla de Load Sets editada y
//  aplicarla (SetModelIsLocked, LoadPatterns.Add, SetTableForEditingArray, ApplyEditedTables). Una
//  llamada a ETABS no regresa hasta que ETABS contesta, y ETABS a veces no contesta: tiene un cuadro
//  suyo abierto esperando una respuesta (y queda detras de CadLink), esta corriendo el analisis, el
//  modelo es grande o se trabo. Antes, el hilo de la macro se quedaba ahi para siempre: la barra de
//  estado seguia en «Corriendo», el libro seguia ocupado, nada decia que pasaba y «Detener macro» no
//  hacia nada, porque el interprete solo lo revisa entre instrucciones. CadLink se veia congelado.
//
//  Ahora cada llamada a un objeto de otro programa va en un hilo aparte y la macro la espera con reloj:
//    - si contesta enseguida (casi siempre), es lo mismo de antes;
//    - a los 5 s (Aviso) la barra de estado dice que ETABS no contesta, que se le pidio y que hacer, y lo
//      va contando;
//    - a los 30 s (Pregunta) pregunta una vez si seguir esperando o detener la macro, salvo en lo que
//      tarda por naturaleza (correr el analisis, abrir o guardar el modelo, arrancar el programa:
//      Largas), donde solo se avisa;
//    - «Detener macro» deja de esperar en ese momento.
//  Si se deja de esperar, la macro se detiene (MacroDetenida, con el porque) y lo que ya hizo se queda,
//  como al detenerla en Excel. La llamada sigue en su hilo hasta que el programa conteste: puede hacer
//  lo que se le pidio despues, y eso se anota en la bitacora. Al terminar, la App no le regresa sus
//  unidades a ese programa (IAnfitrionVba.NoContesto): tampoco contestaria, «Detener macro» tardaria
//  10 s mas en detener la macro, y un cambio de unidades que llegara tarde podria caer a la mitad de la
//  siguiente macro. El cuadro final dice que se revisen. Es lo que hace Excel con VBA cuando el
//  otro programa no contesta («Microsoft Excel está esperando a que otra aplicación complete una acción
//  OLE»), con la diferencia de que aqui la ventana de CadLink nunca se traba.
//
//  Para que la llamada pueda ir en otro hilo, el de las macros es MTA (MacrosDelLibro.EnSuHilo): los
//  objetos de ETABS que recibe una macro (un proceso aparte) se pueden usar desde cualquier hilo MTA.
//  Lo que es de CadLink (su Helper, que hace la conexion con la secuencia de STRUCTURAL DESIGN y guarda
//  lo de la corrida en el hilo de la macro) se sigue llamando en el hilo de la macro.
// ============================================================================

/// <summary>Cuanto se espera a ETABS o SAP2000 antes de avisar y de preguntar, y como se hace.</summary>
public static class EsperaDeOtroPrograma
{
    /// <summary>Desde cuando la barra de estado dice que el programa no contesta.</summary>
    public static TimeSpan Aviso { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Cuando se pregunta (una vez por llamada) si seguir esperando.</summary>
    public static TimeSpan Pregunta { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Lo que tarda por naturaleza: solo se avisa, no se pregunta («Detener macro» sigue sirviendo).</summary>
    public static readonly IReadOnlySet<string> Largas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "RunAnalysis", "StartDesign", "OpenFile", "Save", "ApplicationStart", "CreateObject", "CreateObjectProgID", "InitializeNewModel",
    };

    /// <summary>El texto del boton «Detener macro» de la App: el aviso y la pregunta lo nombran.</summary>
    public const string BotonDetener = "Detener macro";

    // Lo que se le pidio, dicho para el ingeniero (lo demas va solo con su nombre de la API).
    private static readonly Dictionary<string, string> Que = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ApplyEditedTables"] = "aplicar las tablas editadas",
        ["SetTableForEditingArray"] = "pasarle una tabla editada",
        ["GetTableForEditingArray"] = "leer una tabla",
        ["GetTableForDisplayArray"] = "leer una tabla",
        ["SetModelIsLocked"] = "bloquear o desbloquear el modelo (al desbloquearlo borra los resultados del análisis)",
        ["GetModelIsLocked"] = "decir si el modelo está bloqueado",
        ["RunAnalysis"] = "correr el análisis",
        ["SetPresentUnits"] = "cambiar las unidades",
        ["RefreshView"] = "redibujar su ventana",
        ["OpenFile"] = "abrir el modelo",
        ["Save"] = "guardar el modelo",
        ["ApplicationExit"] = "cerrarse",
        ["SetLoadUniformLoadSet"] = "asignar un Load Set a las losas",
    };

    private static readonly string[] Librerias = { "ETABS", "SAP2000", "CSiAPI", "CSiBridge", "SAFE" };

    private static readonly ConcurrentDictionary<Type, bool> DeLibreria = new();

    /// <summary>
    /// Un objeto de otro programa: un COM (el ETABS de verdad) o un objeto de una libreria de CSI (ETABSv1,
    /// SAP2000v1, CSiAPIv1; tambien el ETABS de prueba). No lo es el Helper de CadLink.
    /// </summary>
    public static bool DeOtroPrograma(object real) =>
        Marshal.IsComObject(real) || DeLibreria.GetOrAdd(real.GetType(), t => t.Assembly.GetName().Name is { } n
            && Librerias.Any(p => n.StartsWith(p, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Hace la llamada. Si el objeto es de otro programa, en otro hilo y con reloj (ver arriba); lo demas,
    /// aqui mismo. Las excepciones de la llamada salen igual que si se hubiera hecho aqui.
    /// </summary>
    internal static object? Llamar(PuenteNet puente, ObjetoExterno o, string miembro, Func<object?> llamada)
    {
        if (!DeOtroPrograma(o.Real))
        {
            return llamada();
        }

        // «Detener macro» ya se pulso: no se le pide nada mas al programa.
        if (puente.Detener.IsCancellationRequested)
        {
            throw new MacroDetenida();
        }

        ProgresoDeMacro.Llamada();

        // Para medir (apagado en la App): cuantas llamadas y cuanto tardo el programa en contestarlas.
        using var medida = ContadoresDeMacro.Activos ? ContadoresDeMacro.Medir("ETABS o SAP2000 · " + miembro) : default;
        var enCurso = new EnCurso(llamada);
        ThreadPool.QueueUserWorkItem(static e => e.Correr(), enCurso, preferLocal: false);

        if (enCurso.Hecho.Wait(Rebanada))
        {
            return enCurso.Resultado();
        }

        var programa = Programa(o);
        var que = Nombre(o, miembro);
        var anfitrion = puente.Anfitrion;
        var larga = Largas.Contains(miembro);
        TimeSpan? avisado = null;
        var preguntado = false;

        while (!enCurso.Hecho.Wait(Rebanada))
        {
            var t = enCurso.Reloj.Elapsed;

            if (puente.Detener.IsCancellationRequested)
            {
                throw Abandonar(enCurso, anfitrion, programa, que, t, "pulsaste «" + BotonDetener + "»");
            }

            if (t >= Aviso && (avisado is not { } antes || t - antes >= TimeSpan.FromSeconds(1)))
            {
                avisado = t;
                anfitrion?.Estado(TextoDeEspera(programa, que, t, larga));
            }

            if (!preguntado && !larga && t >= Pregunta && anfitrion is not null)
            {
                preguntado = true;

                // 4 = Sí y No; 48 = signo de admiración. 7 = No.
                if (anfitrion.Mensaje(TextoDePregunta(programa, que, t), 4 + 48, programa + " no contesta · CadLink") == 7)
                {
                    throw Abandonar(enCurso, anfitrion, programa, que, enCurso.Reloj.Elapsed, "no quisiste seguir esperando");
                }
            }
        }

        if (avisado is not null)
        {
            anfitrion?.Anotar($"{programa} tardó {Segundos(enCurso.Reloj.Elapsed)} s en contestar {que}.");
            anfitrion?.Estado(null);
        }

        return enCurso.Resultado();
    }

    /// <summary>Cada cuanto se revisa si ya contesto (y si se pulso «Detener macro»).</summary>
    private static TimeSpan Rebanada => Aviso < TimeSpan.FromMilliseconds(400) ? TimeSpan.FromMilliseconds(20) : TimeSpan.FromMilliseconds(100);

    private static MacroDetenida Abandonar(EnCurso enCurso, IAnfitrionVba? anfitrion, string programa, string que, TimeSpan t, string porque)
    {
        var s = Segundos(t);
        anfitrion?.Anotar($"CadLink dejó de esperar a {programa} ({porque}): {que} no contestó en {s} s.");

        // Si contesta despues, se anota (la macro ya se detuvo y no lo usa).
        enCurso.AlContestarTarde = d => anfitrion?.Anotar($"{programa} contestó {que} {Segundos(d)} s después de que se le pidió; la macro ya se había detenido.");
        anfitrion?.Estado(null);

        // Al terminar la macro no se le pide nada mas (sus unidades): tampoco contestaria, y la macro tardaria en detenerse.
        anfitrion?.NoContesto(programa);

        return new MacroDetenida(
            $"CadLink dejó de esperar a {programa} porque {porque}: no contestó en {s} s a lo que le pidió la macro ({que}).\n\n" +
            $"{programa} puede hacerlo después. Antes de volver a pulsar el botón, revisa en {programa} que no tenga un cuadro abierto " +
            "(a veces queda detrás de CadLink) y que el modelo y sus unidades estén como esperas: CadLink no le regresó sus unidades, " +
            "porque no contestaba. Lo que la macro alcanzó a hacer se quedó en el libro, como en Excel.");
    }

    internal static string TextoDeEspera(string programa, string que, TimeSpan t, bool larga) =>
        larga
            ? $"{programa} sigue trabajando ({que}): {Segundos(t)} s. Para dejar de esperar, pulsa «{BotonDetener}»."
            : $"{programa} no contesta desde hace {Segundos(t)} s ({que}). Si tiene un cuadro abierto, contéstalo en {programa} " +
              $"(puede estar detrás de CadLink); para dejar de esperar, pulsa «{BotonDetener}».";

    internal static string TextoDePregunta(string programa, string que, TimeSpan t) =>
        $"{programa} no contesta desde hace {Segundos(t)} s.\n\n" +
        $"La macro le pidió: {que}.\n\n" +
        $"Puede ser que {programa}:\n" +
        "  • tenga un cuadro abierto esperando una respuesta (a veces queda detrás de CadLink: revisa su ventana);\n" +
        "  • esté corriendo el análisis o guardando el modelo;\n" +
        "  • tenga un modelo grande y esté tardando, o se haya trabado.\n\n" +
        "¿Seguir esperando?\n\n" +
        $"Sí: CadLink sigue esperando (puedes pulsar «{BotonDetener}» cuando quieras).\n" +
        $"No: la macro se detiene. Lo que {programa} esté haciendo puede terminar después: revisa el modelo.";

    /// <summary>ETABS, SAP2000 o, con la libreria comun de CSI, cualquiera de los dos.</summary>
    internal static string Programa(ObjetoExterno o)
    {
        var n = (o.Interfaz ?? o.Real.GetType()).Namespace;

        if (string.IsNullOrEmpty(n) || n.StartsWith("System", StringComparison.Ordinal))
        {
            n = o.Real.GetType().Assembly.GetName().Name ?? string.Empty;
        }

        return n.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase) ? "SAP2000"
            : n.StartsWith("CSiAPI", StringComparison.OrdinalIgnoreCase) ? "ETABS o SAP2000"
            : "ETABS";
    }

    /// <summary>«DatabaseTables.ApplyEditedTables (aplicar las tablas editadas)».</summary>
    internal static string Nombre(ObjetoExterno o, string miembro)
    {
        var tipo = o.NombreDeTipo;

        // Las interfaces de CSI se llaman cDatabaseTables, cSapModel...: sin la «c».
        if (tipo.Length > 1 && tipo[0] == 'c' && char.IsUpper(tipo[1]))
        {
            tipo = tipo[1..];
        }

        return $"{tipo}.{miembro}" + (Que.TryGetValue(miembro, out var dicho) ? $", {dicho}" : string.Empty);
    }

    private static string Segundos(TimeSpan t) => t.TotalSeconds.ToString(t.TotalSeconds < 10 ? "0.0" : "0", CultureInfo.InvariantCulture);

    /// <summary>Una llamada en su hilo: el resultado o lo que tiro, y cuando termino.</summary>
    private sealed class EnCurso
    {
        private readonly Func<object?> _llamada;
        private object? _resultado;
        private ExceptionDispatchInfo? _error;
        private Action<TimeSpan>? _alContestarTarde;

        public EnCurso(Func<object?> llamada) => _llamada = llamada;

        public ManualResetEventSlim Hecho { get; } = new(false);

        public Stopwatch Reloj { get; } = Stopwatch.StartNew();

        /// <summary>Lo que se hace si contesta despues de que la macro dejo de esperarla.</summary>
        public Action<TimeSpan>? AlContestarTarde
        {
            set
            {
                _alContestarTarde = value;

                // Contesto justo ahora: se dice ya.
                if (Hecho.IsSet)
                {
                    Avisar();
                }
            }
        }

        public void Correr()
        {
            try
            {
                _resultado = _llamada();
            }
            catch (Exception ex)
            {
                _error = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                Reloj.Stop();
                Hecho.Set();
                Avisar();
            }
        }

        private void Avisar()
        {
            try
            {
                Interlocked.Exchange(ref _alContestarTarde, null)?.Invoke(Reloj.Elapsed);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                // La ventana que anotaba ya no esta: no importa.
            }
        }

        public object? Resultado()
        {
            _error?.Throw();
            return _resultado;
        }
    }
}
