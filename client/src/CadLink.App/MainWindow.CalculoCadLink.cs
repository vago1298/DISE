using System.IO;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.App;

/// <summary>
/// Las hojas de calculo se calculan dentro de CadLink, sin Excel, como MDOC Viento.
/// </summary>
/// <remarks>
/// <para>
/// Antes, escribir un dato en la vista de la hoja lo mandaba a Excel (escondido) y Excel
/// recalculaba. Ahora lo calcula CadLink con las formulas del libro (CadLink.Memorias.Calculo):
/// el resultado sale al momento, sin abrir Excel, y unos segundos despues se guarda en el
/// archivo cambiando solo esas celdas. El libro conserva su formato, sus macros y sus botones,
/// asi que «Exportar a Excel» lo entrega como lo subio la empresa.
/// </para>
/// <para>
/// Sigue haciendolo Excel cuando el libro esta abierto en el Excel del usuario (para no pisar lo
/// que tenga sin guardar), cuando se usa «Calcular aquí (Excel)» y para las macros (las de ETABS
/// y las de los botones). Antes de que Excel tome el libro, lo calculado en CadLink se guarda;
/// y si el Excel escondido de CadLink lo tenia abierto (para las imagenes de la memoria), se
/// cierra primero para que no guarde encima una version vieja.
/// </para>
/// <para>
/// Si un libro usa una funcion que CadLink no calcula (uno nuevo, por ejemplo), ese libro se
/// sigue calculando con Excel y se avisa cual funcion falta.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private sealed class MotorDeLibro
    {
        public MotorDeLibro(LibroCalculo libro, DateTime fecha, long tamano)
        {
            Libro = libro;
            Fecha = fecha;
            Tamano = tamano;
        }

        public LibroCalculo Libro { get; }

        public DateTime Fecha { get; set; }

        public long Tamano { get; set; }

        /// <summary>Una cosa a la vez: escribir, leer valores o guardar (las dos ultimas en segundo plano).</summary>
        public SemaphoreSlim Turno { get; } = new(1, 1);
    }

    private readonly Dictionary<string, MotorDeLibro> _motores = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Lo calcula CadLink si el libro no esta abierto en el Excel del usuario (ahi lo que se
    /// escribe va a Excel, en vivo, como antes) ni a la vista en el Excel integrado.
    /// </summary>
    private bool CalculaCadLink(string ruta)
    {
        if (_excelIntegrado is not null)
        {
            return false;
        }

        if (ExcelMotor.LoTiene(ruta))
        {
            return true;
        }

        return ExcelEnVivo.LibroAbierto(ruta) is null;
    }

    private bool TieneCalculoSinGuardar(string ruta) => _motores.TryGetValue(ruta, out var m) && m.Libro.HayCambios;

    /// <summary>Los libros que se estan leyendo: dos datos seguidos esperan la misma lectura (si no, el segundo borraria el primero).</summary>
    private readonly Dictionary<string, Task<MotorDeLibro?>> _leyendoMotor = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>El calculo del libro, leido del archivo (otra vez si Excel lo cambio y no hay nada pendiente).</summary>
    private Task<MotorDeLibro?> MotorAsync(string ruta)
    {
        var fi = new FileInfo(ruta);

        if (_motores.TryGetValue(ruta, out var m) && (m.Libro.HayCambios || (m.Fecha == fi.LastWriteTimeUtc && m.Tamano == fi.Length)))
        {
            return Task.FromResult<MotorDeLibro?>(m);
        }

        if (_leyendoMotor.TryGetValue(ruta, out var enCurso))
        {
            return enCurso;
        }

        var tarea = LeerMotorAsync(ruta, fi.LastWriteTimeUtc, fi.Length);
        _leyendoMotor[ruta] = tarea;
        return tarea;
    }

    private async Task<MotorDeLibro?> LeerMotorAsync(string ruta, DateTime fecha, long tamano)
    {
        HojaEstadoText.Text = "Preparando el cálculo en CadLink…";

        try
        {
            var libro = await Task.Run(() => LibroCalculo.Abrir(ruta));
            var m = new MotorDeLibro(libro, fecha, tamano);
            _motores[ruta] = m;
            return m;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException or InvalidOperationException)
        {
            HojaEstadoText.Text = "CadLink no pudo leer el libro para calcularlo (" + ex.Message + "); se calcula con Excel.";
            return null;
        }
        finally
        {
            _leyendoMotor.Remove(ruta);
        }
    }

    /// <summary>Un dato escrito en la vista de la hoja: lo calcula CadLink y se ve al momento.</summary>
    private async Task EscribirEnCadLinkAsync(string ruta, string hoja, int fila, int columna, string valor)
    {
        // Si el Excel escondido de CadLink tenia el libro abierto (por las imagenes de la
        // memoria), se cierra guardando: asi no guarda despues encima de lo calculado aqui.
        if (ExcelMotor.LoTiene(ruta) && !TieneCalculoSinGuardar(ruta))
        {
            ExcelMotor.Soltar(ruta);
        }

        var m = await MotorAsync(ruta);

        if (m is null)
        {
            EscribirConExcel(ruta, hoja, fila, columna, valor);
            return;
        }

        if (!m.Libro.CalculaTodo)
        {
            // Un libro con funciones que CadLink no conoce: lo sigue calculando Excel.
            EscribirConExcel(ruta, hoja, fila, columna, valor);
            HojaEstadoText.Text += " · CadLink aún no calcula: " + string.Join(", ", m.Libro.NoSoportadas.Take(6)) + ".";
            return;
        }

        string? error = null;
        var ok = await Task.Run(() =>
        {
            m.Turno.Wait();

            try
            {
                return m.Libro.Escribir(hoja, fila, columna, valor, out error);
            }
            finally
            {
                m.Turno.Release();
            }
        });

        if (!ok)
        {
            HojaEstadoText.Text = error ?? "No se pudo escribir el dato.";
            return;
        }

        HojaEstadoText.Text = $"● Calculado en CadLink · {LibroConFormato.NombreColumna(columna)}{fila} = {valor} · se guarda solo en unos segundos";
        _hojasPorGuardar.Add(ruta);
        _timerGuardarHoja?.Stop();
        _timerGuardarHoja?.Start();

        // La memoria espera a que se termine de escribir para rehacer sus imagenes.
        _ultimoCambioVivos = DateTime.Now;
        _hojaFirma = string.Empty;
        _firmaVivos = string.Empty;
        await PintarHojaAsync();
    }

    /// <summary>Los valores de un rango calculados por CadLink, o null si no hay calculo de ese libro.</summary>
    private async Task<IReadOnlyDictionary<(int Fila, int Columna), object?>?> ValoresDeCadLinkAsync(string ruta, string hoja, RangoCeldas rango)
    {
        if (!_motores.TryGetValue(ruta, out var m))
        {
            return null;
        }

        try
        {
            return await Task.Run(() =>
            {
                m.Turno.Wait();

                try
                {
                    return (IReadOnlyDictionary<(int Fila, int Columna), object?>)m.Libro.Valores(hoja, rango);
                }
                finally
                {
                    m.Turno.Release();
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            HojaEstadoText.Text = ex.Message;
            return null;
        }
    }

    /// <summary>Guarda en el archivo lo calculado en CadLink (en segundo plano). False si no se pudo.</summary>
    private async Task<bool> GuardarCalculoAsync(string ruta)
    {
        if (!_motores.TryGetValue(ruta, out var m) || !m.Libro.HayCambios)
        {
            _hojasPorGuardar.Remove(ruta);
            return true;
        }

        HojaEstadoText.Text = "Guardando lo calculado en CadLink…";
        string? error = null;

        await Task.Run(() =>
        {
            m.Turno.Wait();

            try
            {
                m.Libro.Guardar(ruta);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                error = ex.Message;
            }
            finally
            {
                m.Turno.Release();
            }
        });

        return Guardado(ruta, m, error);
    }

    /// <summary>
    /// Lo calculado en CadLink va al archivo ya (antes de que Excel tome el libro: macros,
    /// «Calcular aquí», exportar).
    /// </summary>
    private void GuardarCalculoAhora(string ruta)
    {
        if (!_motores.TryGetValue(ruta, out var m) || !m.Libro.HayCambios)
        {
            return;
        }

        string? error = null;
        Cursor = System.Windows.Input.Cursors.Wait;
        m.Turno.Wait();

        try
        {
            m.Libro.Guardar(ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error = ex.Message;
        }
        finally
        {
            m.Turno.Release();
            Cursor = null;
        }

        Guardado(ruta, m, error);
    }

    /// <summary>Guarda lo calculado en CadLink y pone Excel en la pestaña.</summary>
    private bool GuardarYMostrarExcel(string ruta)
    {
        GuardarCalculoAhora(ruta);
        return MostrarExcelIntegrado();
    }

    private bool Guardado(string ruta, MotorDeLibro m, string? error)
    {
        if (error is not null)
        {
            // Lo tiene abierto otro programa (Excel del usuario): se reintenta en unos segundos.
            HojaEstadoText.Text = "No se pudo guardar lo calculado (¿el libro está abierto en Excel?): " + error;
            _hojasPorGuardar.Add(ruta);
            _timerGuardarHoja?.Stop();
            _timerGuardarHoja?.Start();
            return false;
        }

        var fi = new FileInfo(ruta);
        m.Fecha = fi.LastWriteTimeUtc;
        m.Tamano = fi.Length;
        _hojasPorGuardar.Remove(ruta);
        _armador?.Olvidar(ruta);
        _armadorHojas.Olvidar(ruta);
        SincronizarSeccionesDeLibro(ruta);
        HojaEstadoText.Text = $"Guardado {DateTime.Now:HH:mm:ss}: {Path.GetFileName(ruta)} · calculado en CadLink" +
                              (_memoria is null ? string.Empty : " · la memoria ya tiene los cambios.");
        _hojaFirma = string.Empty;
        ProgramarVista();
        return true;
    }
}
