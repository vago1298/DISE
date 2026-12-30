using System.Diagnostics;
using System.Globalization;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LO QUE LLEVA UNA MACRO (para la barra de estado de la App mientras corre)
//
//  El usuario: «que las macros sirvan sin que se trabe la app». La macro corre en su hilo y no le
//  pide nada a la ventana para decir como va: la App lee esto con su reloj (MainWindow.Macros.cs,
//  dos veces por segundo) y lo pone en la barra de estado: el procedimiento que corre, cuanto
//  lleva, cuantas llamadas a ETABS o SAP2000 y cuantas celdas ha escrito. Lo que la macro escribe
//  en Application.StatusBar va antes (lo guarda el anfitrion de la App).
//
//  Lo escribe el hilo de la macro (con Interlocked) y lo lee el de la ventana: los numeros son de
//  64 bits y el procedimiento es una referencia, asi que leerlos a la mitad no da basura.
// ============================================================================

/// <summary>Como va una macro mientras corre (lo lee la App para la barra de estado).</summary>
public sealed class ProgresoDeMacro
{
    [ThreadStatic]
    private static ProgresoDeMacro? _deEsteHilo;

    private static readonly NumberFormatInfo Miles = new() { NumberGroupSeparator = " ", NumberDecimalDigits = 0 };

    private readonly Stopwatch _reloj = Stopwatch.StartNew();
    private long _llamadas;
    private long _celdas;
    private volatile bool _corriendo = true;

    internal ProgresoDeMacro(string macro) => Macro = macro;

    /// <summary>El de antes de la primera macro: nada corre.</summary>
    public static ProgresoDeMacro Ninguno { get; } = new(string.Empty) { _corriendo = false };

    /// <summary>La macro del boton («Actualizar_DIN_B», «CadLinkMampo.LeerTodoDeEtabs»).</summary>
    public string Macro { get; }

    /// <summary>False cuando ya termino.</summary>
    public bool Corriendo => _corriendo;

    public TimeSpan Tiempo => _reloj.Elapsed;

    /// <summary>Las llamadas de la macro a ETABS o SAP2000 (o a otro programa).</summary>
    public long LlamadasAOtroPrograma => Interlocked.Read(ref _llamadas);

    /// <summary>Las celdas que ha escrito la macro.</summary>
    public long CeldasEscritas => Interlocked.Read(ref _celdas);

    /// <summary>Las instrucciones de VBA que lleva.</summary>
    public long Instrucciones => _interprete is { } it ? it.Pasos - _pasos0 : 0;

    /// <summary>El procedimiento que corre ahora («ExportarElemMecanicosB»), o null.</summary>
    public string? Procedimiento => _interprete?.ProcedimientoActual;

    private Interprete? _interprete;
    private long _pasos0;

    /// <summary>El de la macro que corre en este hilo (el de las macros del libro), o null.</summary>
    internal static ProgresoDeMacro? DeEsteHilo => _deEsteHilo;

    internal void Empezar(Interprete it)
    {
        _interprete = it;
        _pasos0 = it.Pasos;
        _deEsteHilo = this;
    }

    internal void Terminar()
    {
        _corriendo = false;
        _reloj.Stop();

        if (ReferenceEquals(_deEsteHilo, this))
        {
            _deEsteHilo = null;
        }
    }

    /// <summary>Una llamada mas a ETABS o SAP2000 (en el hilo de la macro).</summary>
    internal static void Llamada()
    {
        if (_deEsteHilo is { } p)
        {
            Interlocked.Increment(ref p._llamadas);
        }
    }

    /// <summary>Una celda mas escrita (en el hilo de la macro).</summary>
    internal static void Celda()
    {
        if (_deEsteHilo is { } p)
        {
            Interlocked.Increment(ref p._celdas);
        }
    }

    /// <summary>
    /// Para la barra de estado: «ExportarElemMecanicosB · 12 s · 3 520 llamadas a ETABS · 4 210 celdas escritas». Lo que no ha
    /// pasado no se dice.
    /// </summary>
    public string Texto()
    {
        var partes = new List<string>();

        if (Procedimiento is { Length: > 0 } p)
        {
            partes.Add(p);
        }

        partes.Add(Segundos(Tiempo));

        var n = LlamadasAOtroPrograma;
        var c = CeldasEscritas;

        if (n > 0)
        {
            partes.Add(n.ToString("N0", Miles) + (n == 1 ? " llamada a ETABS o SAP2000" : " llamadas a ETABS o SAP2000"));
        }

        if (c > 0)
        {
            partes.Add(c.ToString("N0", Miles) + (c == 1 ? " celda escrita" : " celdas escritas"));
        }

        return string.Join(" · ", partes);
    }

    private static string Segundos(TimeSpan t) =>
        t.TotalSeconds < 60
            ? ((int)t.TotalSeconds).ToString(CultureInfo.InvariantCulture) + " s"
            : ((int)t.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " min " + t.Seconds.ToString("00", CultureInfo.InvariantCulture) + " s";
}
