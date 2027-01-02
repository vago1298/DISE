using System.IO;
using System.Runtime.CompilerServices;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Proyecto;

namespace CadLink.App;

/// <summary>
/// La base de materiales del libro de cargas: tus materiales de un proyecto a otro.
/// </summary>
/// <remarks>
/// <para>
/// El libro «2. ANALISIS DE CARGAS» trae la hoja BASE DE MATERIALES (las tablas 1.A y 1.B de la NTC-CyA 2023 y,
/// abajo, TUS MATERIALES); el de las NTC 2023 (ronda 27) los trae al final de su hoja MATERIALES (nombre MAT_TUYOS). Lo que agregas ahí vive en el libro de ese proyecto; para que te sirva en los
/// siguientes, CadLink lo guarda en tu archivo (LocalApplicationData\CadLink\materiales-cargas.json) y lo pone en
/// cada libro de cargas que abre. Las reglas y la lógica están en CadLink.Memorias/Proyecto/BaseDeMateriales.cs;
/// aquí solo se llaman:
///   - al mostrar la copia de trabajo de un libro de cargas (nunca el de la empresa, en Plantillas), o al hacerse
///     esa copia con el primer dato escrito: BaseDeMateriales.Unir, una vez por cada vez que CadLink lee el libro
///     (otra vez si Excel lo cambió);
///   - al escribir un dato en la hoja BASE DE MATERIALES: lo que tenía el renglón antes y, ya escrito,
///     BaseDeMateriales.AlEscribir (lo agregado o cambiado entra en tu archivo; lo borrado sale).
/// </para>
/// </remarks>
public partial class MainWindow
{
    /// <summary>Tu archivo de materiales, leído la primera vez que hace falta.</summary>
    private ArchivoDeMateriales? _tusMateriales;

    /// <summary>
    /// Tu archivo se usa en segundo plano, con el turno de cada libro: dos libros de cargas (al cambiar de uno a otro)
    /// no lo leen ni lo escriben a la vez.
    /// </summary>
    private readonly object _candadoTusMateriales = new();

    /// <summary>Los cálculos de libros de cargas que ya tienen tus materiales (cada vez que CadLink lee el libro es otro).</summary>
    private readonly ConditionalWeakTable<LibroCalculo, object> _conTusMateriales = new();

    private ArchivoDeMateriales TusMateriales => _tusMateriales ??= ArchivoDeMateriales.Leer();

    /// <summary>La copia de trabajo de un libro de cargas con su base (por sus hojas, no por su nombre); nunca la de la empresa.</summary>
    private bool EsCopiaDeCargas(string ruta)
    {
        if (_hojaRuta is null || !string.Equals(Path.GetFullPath(ruta), Path.GetFullPath(_hojaRuta), StringComparison.OrdinalIgnoreCase)
            || Path.GetFullPath(ruta).StartsWith(Path.GetFullPath(CarpetaPlantillas), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // La hoja BASE DE MATERIALES del libro de antes, o TUS MATERIALES de la hoja MATERIALES del de las NTC 2023 (ronda 27).
        return _armadorHojas.Libro(ruta, out _) is { } libro && BaseDeMateriales.TieneBase(libro);
    }

    /// <summary>
    /// Al mostrar un libro de cargas: le pone tus materiales y pasa a tu archivo los suyos. Lo que cambia en el
    /// libro se guarda con lo demás (el guardado de siempre, en unos segundos). La barra de estado dice qué pasó.
    /// </summary>
    private async Task PonerTusMaterialesAsync(string? ruta)
    {
        if (ruta is null || !EsCopiaDeCargas(ruta))
        {
            return;
        }

        var motor = await MotorAsync(ruta);

        if (motor is null || _conTusMateriales.TryGetValue(motor.Libro, out _))
        {
            return;
        }

        _conTusMateriales.Add(motor.Libro, this);
        UnionDeMateriales? union = null;
        string? error = null;

        await Task.Run(() =>
        {
            motor.Turno.Wait();

            try
            {
                lock (_candadoTusMateriales)
                {
                    union = BaseDeMateriales.Unir(motor.Libro, TusMateriales);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                error = ex.Message;
            }
            finally
            {
                motor.Turno.Release();
            }
        });

        if (union is { CambioElLibro: true })
        {
            _hojasPorGuardar.Add(ruta);
            _timerGuardarHoja?.Stop();
            _timerGuardarHoja?.Start();
            _appClave = string.Empty;
            _hojaFirma = string.Empty;
            _ = PintarHojaAsync();
        }

        var texto = error is not null ? "No se pudieron poner tus materiales en la base: " + error
            : TusMateriales.Error is { } e ? "Tu base de materiales: " + e + "."
            : union?.Texto() ?? string.Empty;

        if (texto.Length > 0)
        {
            HojaEstadoText.Text = texto;
        }
    }

    /// <summary>
    /// Un dato escrito en la vista de la hoja: lo de siempre (EscribirEnCadLinkAsync) y, si es un renglón de TUS
    /// MATERIALES, a tu archivo (lo que tenía antes, para saber si se borró o se le cambió el nombre).
    /// </summary>
    private async Task EscribirConTusMaterialesAsync(string ruta, string hoja, int fila, int columna, string valor)
    {
        var esCopia = EsCopiaDeCargas(ruta);

        // Una copia recién hecha (el primer dato escrito en la hoja de la empresa, en cualquier hoja): primero tus
        // materiales, así la lista de ANALISIS ya los trae y lo que se escribe va encima de eso.
        if (esCopia)
        {
            await PonerTusMaterialesAsync(ruta);
        }

        var motor = esCopia ? await MotorAsync(ruta) : null;

        if (!esCopia || motor is null || !string.Equals(hoja, BaseDeMateriales.HojaDe(motor.Libro), StringComparison.OrdinalIgnoreCase))
        {
            await EscribirEnCadLinkAsync(ruta, hoja, fila, columna, valor);
            return;
        }

        var antes = await Task.Run(() =>
        {
            motor.Turno.Wait();

            try
            {
                return BaseDeMateriales.Leer(motor.Libro, fila);
            }
            finally
            {
                motor.Turno.Release();
            }
        });

        await EscribirEnCadLinkAsync(ruta, hoja, fila, columna, valor);

        var texto = await Task.Run(() =>
        {
            motor.Turno.Wait();

            try
            {
                lock (_candadoTusMateriales)
                {
                    return BaseDeMateriales.AlEscribir(motor.Libro, fila, antes, TusMateriales);
                }
            }
            finally
            {
                motor.Turno.Release();
            }
        });

        if (texto is not null)
        {
            HojaEstadoText.Text += " · " + texto;
        }
    }
}
