using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  UN PERFILADOR SIMPLE PARA LAS MACROS (ronda 9, «que las macros sirvan sin que se trabe la app»)
//
//  Cuantas veces se hace cada cosa que pesa en una macro (resolver un nombre, buscar una hoja, escribir
//  una celda, llamar a ETABS, guardar una hoja) y cuanto tarda en total. Apagado no cuesta nada mas que
//  revisar un bool; lo prende la prueba (tools/prueba-macros-etabs/Fluidez.cs) para decir donde se va el
//  tiempo de una macro con un modelo de tamaño real.
// ============================================================================

/// <summary>Contadores y relojes de lo que hace una macro (para medir; apagados en la App).</summary>
public static class ContadoresDeMacro
{
    private static readonly ConcurrentDictionary<string, long[]> _cuentas = new(StringComparer.Ordinal);

    /// <summary>Si se cuenta (por omision no).</summary>
    public static bool Activos { get; set; }

    /// <summary>Una vez mas «que».</summary>
    public static void Contar(string que, long cuantas = 1)
    {
        if (Activos)
        {
            var c = _cuentas.GetOrAdd(que, _ => new long[2]);
            Interlocked.Add(ref c[0], cuantas);
        }
    }

    /// <summary>Cuenta «que» y su tiempo, hasta el Dispose.</summary>
    public static Medida Medir(string que) => Activos ? new Medida(que, Stopwatch.GetTimestamp()) : default;

    public readonly struct Medida : IDisposable
    {
        private readonly string? _que;
        private readonly long _desde;

        internal Medida(string que, long desde)
        {
            _que = que;
            _desde = desde;
        }

        public void Dispose()
        {
            if (_que is null)
            {
                return;
            }

            var c = _cuentas.GetOrAdd(_que, _ => new long[2]);
            Interlocked.Increment(ref c[0]);
            Interlocked.Add(ref c[1], Stopwatch.GetTimestamp() - _desde);
        }
    }

    public static void EmpezarDeCero() => _cuentas.Clear();

    /// <summary>Lo contado, de lo que mas tardo a lo que menos: «que ×veces (ms)».</summary>
    public static string Texto() => _cuentas.IsEmpty
        ? "(nada contado)"
        : string.Join(" · ", _cuentas.OrderByDescending(kv => kv.Value[1]).ThenByDescending(kv => kv.Value[0])
            .Select(kv => kv.Value[1] > 0
                ? $"{kv.Key} ×{kv.Value[0].ToString("N0", CultureInfo.InvariantCulture)} ({(double)kv.Value[1] / Stopwatch.Frequency * 1000:0} ms)"
                : $"{kv.Key} ×{kv.Value[0].ToString("N0", CultureInfo.InvariantCulture)}"));
}
