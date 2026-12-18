using System.Globalization;
using System.Runtime.InteropServices;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.App;

/// <summary>
/// Excel como MOTOR DE CALCULO, invisible, para editar las hojas desde CadLink.
/// </summary>
/// <remarks>
/// <para>
/// Los calculos de las hojas de la empresa son sus formulas y macros de Excel; no se reescriben.
/// Cuando se escribe un dato en la pestaña «Hojas de cálculo», CadLink lo escribe en el libro con
/// Excel por detras (una instancia propia, sin ventana), Excel recalcula, y CadLink lee los
/// resultados y vuelve a pintar la hoja. Despues de una pausa se guarda el libro: el vigilante de
/// la memoria ve el archivo nuevo y la memoria se actualiza sola.
/// </para>
/// <para>
/// Si el libro ya esta abierto en el Excel del usuario (con «Abrir en Excel»), se escribe en ESE
/// Excel, para no tener dos copias del mismo archivo con datos distintos.
/// </para>
/// <para>
/// Tambien hace la imagen de un rango (Range.CopyPicture + un grafico temporal + Chart.Export),
/// que es como estan pegados los calculos en la memoria modelo.
/// </para>
/// <para>
/// Todo se llama desde el hilo de la ventana (STA), que es donde se creo el objeto COM.
/// </para>
/// </remarks>
internal static class ExcelMotor
{
    private static dynamic? _app;
    private static readonly Dictionary<string, object> _libros = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>El ultimo error, para mostrarlo.</summary>
    public static string? Error { get; private set; }

    /// <summary>Hay Excel en la PC.</summary>
    public static bool HayExcel => Type.GetTypeFromProgID("Excel.Application") is not null;

    private static dynamic? App()
    {
        if (_app is not null)
        {
            try
            {
                _ = _app.Version;
                return _app;
            }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                // El usuario cerro el Excel del motor desde el Administrador de tareas.
                _app = null;
                _libros.Clear();
            }
        }

        var tipo = Type.GetTypeFromProgID("Excel.Application");

        if (tipo is null)
        {
            Error = "No hay Microsoft Excel instalado en esta PC.";
            return null;
        }

        try
        {
            _app = Activator.CreateInstance(tipo);
            _app!.Visible = false;
            _app.DisplayAlerts = false;
            _app.ScreenUpdating = false;
            _app.UserControl = false;
            return _app;
        }
        catch (COMException ex)
        {
            Error = "No se pudo arrancar Excel: " + ex.Message;
            _app = null;
            return null;
        }
    }

    /// <summary>El libro abierto: en el Excel del usuario si ya lo tiene, o en el del motor.</summary>
    private static dynamic? Libro(string ruta)
    {
        var clave = ArmadorMemoria.Clave(ruta);

        if (ExcelEnVivo.LibroAbierto(ruta) is { } delUsuario)
        {
            return delUsuario;
        }

        if (_libros.TryGetValue(clave, out var ya))
        {
            return ya;
        }

        var app = App();

        if (app is null)
        {
            return null;
        }

        try
        {
            object libro = app.Workbooks.Open(ruta, 0 /* UpdateLinks */, false /* ReadOnly */);
            _libros[clave] = libro;
            return libro;
        }
        catch (COMException ex)
        {
            Error = $"Excel no pudo abrir «{Path.GetFileName(ruta)}»: {ex.Message}";
            return null;
        }
    }

    /// <summary>Los libros que tiene abiertos el motor (para leer sus valores en vivo).</summary>
    public static IEnumerable<(string Clave, object Libro)> Abiertos() => _libros.Select(kv => (kv.Key, kv.Value)).ToList();

    /// <summary>
    /// Escribe un dato en una celda y recalcula. El texto se escribe como numero si lo es
    /// (con punto o coma decimal), como formula si empieza con «=», o como texto.
    /// </summary>
    public static bool Escribir(string ruta, string hoja, int fila, int columna, string texto)
    {
        Error = null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return false;
        }

        try
        {
            dynamic celda = libro.Worksheets.Item(hoja).Cells(fila, columna);
            var t = (texto ?? string.Empty).Trim();

            if (t.Length == 0)
            {
                celda.ClearContents();
            }
            else if (t.StartsWith('='))
            {
                celda.Formula = t;
            }
            else if (Numero(t) is { } n)
            {
                celda.Value2 = n;
            }
            else
            {
                celda.Value2 = t;
            }

            libro.Application.Calculate();
            return true;
        }
        catch (COMException ex)
        {
            Error = ex.HResult == unchecked((int)0x800A03EC)
                ? "Excel no dejó escribir en esa celda (la hoja puede estar protegida)."
                : "Excel está ocupado: " + ex.Message;
            return false;
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException ex)
        {
            Error = ex.Message;
            return false;
        }
    }

    /// <summary>«250», «2.5», «1,250.5» y «2,5» (coma decimal) como numero; si no, null.</summary>
    private static double? Numero(string t)
    {
        if (!t.Contains('.') && t.Count(c => c == ',') == 1 && !System.Text.RegularExpressions.Regex.IsMatch(t, @",\d{3}$"))
        {
            t = t.Replace(',', '.');
        }

        return double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    /// <summary>Los valores calculados de un rango, o null.</summary>
    public static Dictionary<(int Fila, int Columna), object?>? Leer(string ruta, string hoja, RangoCeldas rango)
    {
        var libro = ExcelEnVivo.LibroAbierto(ruta) ?? (_libros.TryGetValue(ArmadorMemoria.Clave(ruta), out var l) ? l : null);
        return libro is null ? null : ExcelEnVivo.LeerRango((object)libro, new PedidoEnVivo(ruta, hoja, rango));
    }

    /// <summary>Guarda el libro (el vigilante de la memoria lo vuelve a leer y la memoria se actualiza).</summary>
    public static bool Guardar(string ruta)
    {
        dynamic? libro = ExcelEnVivo.LibroAbierto(ruta) ?? (_libros.TryGetValue(ArmadorMemoria.Clave(ruta), out var l) ? l : null);

        if (libro is null)
        {
            return false;
        }

        try
        {
            if (!(bool)libro.Saved)
            {
                libro.Save();
            }

            return true;
        }
        catch (COMException ex)
        {
            Error = "No se pudo guardar el libro: " + ex.Message;
            return false;
        }
    }

    /// <summary>Cierra el libro en el motor (guardando), para abrirlo en el Excel del usuario.</summary>
    public static void Soltar(string ruta)
    {
        var clave = ArmadorMemoria.Clave(ruta);

        if (!_libros.TryGetValue(clave, out var l))
        {
            return;
        }

        try
        {
            dynamic libro = l;
            libro.Close(true);
        }
        catch (COMException)
        {
        }

        _libros.Remove(clave);
        Marshal.ReleaseComObject(l);
    }

    /// <summary>
    /// La imagen PNG de un rango, como la pega Excel (formato de impresion, a doble resolucion).
    /// Devuelve false si no se pudo; la memoria usa entonces la tabla.
    /// </summary>
    public static bool Imagen(string ruta, string hoja, RangoCeldas rango, string destino)
    {
        Error = null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return false;
        }

        dynamic? grafico = null;
        var guardado = true;

        try
        {
            guardado = (bool)libro.Saved;
            dynamic h = libro.Worksheets.Item(hoja);
            dynamic r = h.Range(rango.ToString());
            double ancho = r.Width;
            double alto = r.Height;

            // xlPrinter (2) + xlPicture (-4147): la imagen vectorial como sale impresa.
            r.CopyPicture(2, -4147);
            const double escala = 2.5;
            grafico = h.ChartObjects().Add(0, 0, ancho * escala, alto * escala);
            dynamic chart = grafico.Chart;
            chart.ChartArea.Format.Line.Visible = 0;
            chart.ChartArea.Format.Fill.Visible = 0;

            // Pegar en un grafico a veces sale vacio a la primera: se reintenta.
            for (var intento = 0; intento < 3; intento++)
            {
                chart.Paste();

                if ((int)chart.Shapes.Count > 0)
                {
                    break;
                }

                Thread.Sleep(150);
            }

            if ((int)chart.Shapes.Count == 0)
            {
                Error = "Excel no entregó la imagen del rango.";
                return false;
            }

            dynamic forma = chart.Shapes.Item(chart.Shapes.Count);
            forma.Left = 0;
            forma.Top = 0;
            forma.Width = ancho * escala;
            forma.Height = alto * escala;

            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            var tmp = destino + ".tmp.png";
            chart.Export(tmp, "PNG");
            File.Move(tmp, destino, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or IOException)
        {
            Error = "No se pudo hacer la imagen del cálculo: " + ex.Message;
            return false;
        }
        finally
        {
            try
            {
                grafico?.Delete();

                // El grafico temporal no cuenta como cambio del libro.
                if (guardado)
                {
                    libro.Saved = true;
                }
            }
            catch (COMException)
            {
            }
        }
    }

    /// <summary>Al cerrar CadLink: guarda y cierra lo del motor y apaga su Excel.</summary>
    public static void Apagar()
    {
        foreach (var ruta in _libros.Keys.ToList())
        {
            Soltar(ruta);
        }

        if (_app is not null)
        {
            try
            {
                _app.Quit();
            }
            catch (COMException)
            {
            }

            Marshal.ReleaseComObject((object)_app);
            _app = null;
        }
    }
}
