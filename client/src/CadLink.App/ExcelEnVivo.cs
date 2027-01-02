using System.Diagnostics;
using System.Runtime.InteropServices;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Excel;

namespace CadLink.App;

/// <summary>
/// Lee de Excel, mientras esta abierto, los valores de las hojas que salen en la memoria.
/// </summary>
/// <remarks>
/// <para>
/// El archivo en disco solo cambia cuando se guarda. Para que la vista previa siga a Excel
/// «en tiempo real», cada segundo y medio se le piden a Excel por COM los valores de los
/// rangos que salen en la memoria (<c>Range.Value2</c>, de un jalon por rango, que es rapido).
/// El formato sigue saliendo del archivo: lo que cambia mientras se trabaja son los numeros.
/// </para>
/// <para>
/// Mismo enganche que AutoCAD (<c>AcadConnection</c>): GetActiveObject por P/Invoke, porque
/// .NET 8 no trae Marshal.GetActiveObject, y <c>dynamic</c> para no depender de la version de
/// Office. Si Excel esta ocupado (editando una celda, con un cuadro de dialogo abierto) rechaza
/// la llamada; no pasa nada, se vuelve a intentar en la siguiente vuelta.
/// </para>
/// </remarks>
internal static class ExcelEnVivo
{
    private const string ProgId = "Excel.Application";

    [DllImport("ole32.dll", PreserveSig = false)]
    private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid lpclsid);

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid rclsid, IntPtr pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

    /// <summary>El Excel abierto, o null.</summary>
    private static dynamic? Instancia()
    {
        try
        {
            CLSIDFromProgID(ProgId, out var clsid);
            GetActiveObject(ref clsid, IntPtr.Zero, out var obj);
            return obj;
        }
        catch (COMException)
        {
            return null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Los valores en vivo de los pedidos cuyos libros estan abiertos en Excel. «sinGuardar»
    /// trae los libros de la memoria que tienen cambios sin guardar.
    /// </summary>
    public static Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>> Leer(
        IReadOnlyCollection<PedidoEnVivo> pedidos, out bool conectado, out List<string> sinGuardar)
    {
        var res = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>();
        sinGuardar = new List<string>();
        conectado = false;

        if (pedidos.Count == 0)
        {
            return res;
        }

        var porRuta = pedidos.GroupBy(p => ArmadorMemoria.Clave(p.Ruta)).ToDictionary(g => g.Key, g => g.ToList());

        // Primero lo que se esta editando desde CadLink (el Excel invisible del motor).
        foreach (var (clave, libroMotor) in ExcelMotor.Abiertos())
        {
            if (!porRuta.TryGetValue(clave, out var suyos))
            {
                continue;
            }

            // Un libro que el Excel escondido solo abrio para sacar las imagenes de la memoria (guardado, sin cambios) no esta «en vivo»:
            // sus valores son los del archivo. Leerlo cada 1.5 s hacia que la memoria viera cambios que nadie hizo y se rehiciera sin fin
            // (ronda 24). Solo cuenta si tiene cambios sin guardar (una macro que corrio ahi).
            try
            {
                dynamic lm = libroMotor;

                if ((bool)lm.Saved)
                {
                    continue;
                }

                sinGuardar.Add(Path.GetFileName((string)lm.FullName));
            }
            catch (COMException)
            {
                continue;
            }

            conectado = true;

            foreach (var p in suyos)
            {
                if (LeerRango(libroMotor, p) is { } valores)
                {
                    res[ArmadorMemoria.ClaveVivo(p.Ruta, p.Hoja, p.Rango)] = valores;
                }
            }
        }

        var app = Instancia();

        if (app is null)
        {
            return res;
        }

        conectado = true;

        try
        {
            dynamic libros = app.Workbooks;
            int cuantos = libros.Count;

            for (var i = 1; i <= cuantos; i++)
            {
                dynamic? libro = null;

                try
                {
                    libro = libros.Item(i);
                    string nombre = libro.FullName;
                    string clave;

                    try
                    {
                        clave = ArmadorMemoria.Clave(nombre);
                    }
                    catch (ArgumentException)
                    {
                        // Un libro nuevo sin guardar se llama «Libro1»: no es ruta.
                        continue;
                    }

                    if (!porRuta.TryGetValue(clave, out var suyos))
                    {
                        continue;
                    }

                    bool guardado = libro.Saved;

                    if (!guardado)
                    {
                        sinGuardar.Add(Path.GetFileName(nombre));
                    }

                    foreach (var p in suyos)
                    {
                        var valores = LeerRango((object)libro, p);

                        if (valores is not null)
                        {
                            res[ArmadorMemoria.ClaveVivo(p.Ruta, p.Hoja, p.Rango)] = valores;
                        }
                    }
                }
                finally
                {
                    Soltar((object?)libro);
                }
            }

            Soltar((object?)libros);
        }
        catch (COMException)
        {
            // Excel ocupado: esta vuelta se queda con lo que se alcanzo a leer.
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
        }
        finally
        {
            Soltar((object?)app);
        }

        return res;
    }

    /// <summary>
    /// El libro con esa ruta en el Excel que el usuario tiene abierto, o null. Lo usa el motor
    /// para escribir ahi y no en otra copia.
    /// </summary>
    public static object? LibroAbierto(string ruta)
    {
        var app = Instancia();

        if (app is null)
        {
            return null;
        }

        var clave = ArmadorMemoria.Clave(ruta);

        try
        {
            dynamic libros = app.Workbooks;
            int cuantos = libros.Count;

            for (var i = 1; i <= cuantos; i++)
            {
                dynamic libro = libros.Item(i);

                try
                {
                    if (ArmadorMemoria.Clave((string)libro.FullName) == clave)
                    {
                        return (object)libro;
                    }
                }
                catch (ArgumentException)
                {
                }

                Soltar((object)libro);
            }
        }
        catch (COMException)
        {
        }

        return null;
    }

    public static Dictionary<(int Fila, int Columna), object?>? LeerRango(object objLibro, PedidoEnVivo p)
    {
        dynamic libro = objLibro;
        dynamic? hoja = null;
        dynamic? rango = null;

        try
        {
            hoja = libro.Worksheets.Item(p.Hoja);
            rango = hoja.Range(p.Rango.ToString());
            object? v = rango.Value2;
            var d = new Dictionary<(int Fila, int Columna), object?>();

            if (v is object[,] m)
            {
                var f0 = m.GetLowerBound(0);
                var c0 = m.GetLowerBound(1);

                for (var f = f0; f <= m.GetUpperBound(0); f++)
                {
                    for (var c = c0; c <= m.GetUpperBound(1); c++)
                    {
                        d[(p.Rango.Fila1 + f - f0, p.Rango.Columna1 + c - c0)] = Valor(m[f, c]);
                    }
                }
            }
            else
            {
                d[(p.Rango.Fila1, p.Rango.Columna1)] = Valor(v);
            }

            return d;
        }
        catch (COMException)
        {
            return null;
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return null;
        }
        finally
        {
            Soltar((object?)rango);
            Soltar((object?)hoja);
        }
    }

    /// <summary>Value2 a lo que entiende el nucleo: double, string, bool, ErrorExcel o null.</summary>
    private static object? Valor(object? v) => v switch
    {
        null => null,
        double d => d,
        string s => s.Length == 0 ? null : s,
        bool b => b,
        // Los errores llegan como enteros (CVErr): -2146826281 = #DIV/0!, etc.
        int e => new ErrorExcel(e switch
        {
            -2146826281 => "#¡DIV/0!",
            -2146826246 => "#N/A",
            -2146826259 => "#¿NOMBRE?",
            -2146826288 => "#¡NULO!",
            -2146826252 => "#¡NUM!",
            -2146826265 => "#¡REF!",
            -2146826273 => "#¡VALOR!",
            _ => "#ERROR",
        }),
        decimal m => (double)m,
        DateTime f => f.ToOADate(),
        _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture),
    };

    private static void Soltar(object? o)
    {
        // Sin soltar las referencias, Excel se queda vivo en el Administrador de tareas
        // despues de que el usuario lo cierra.
        if (o is not null && Marshal.IsComObject(o))
        {
            try
            {
                Marshal.ReleaseComObject(o);
            }
            catch (ArgumentException)
            {
            }
        }
    }

    /// <summary>Abre un libro en Excel: en el que ya este abierto, o arrancando Excel.</summary>
    public static void Abrir(string ruta)
    {
        // Si se estaba editando desde CadLink, se guarda y se suelta, para que Excel lo abra normal.
        ExcelMotor.Soltar(ruta);

        var app = Instancia();

        if (app is not null)
        {
            try
            {
                app.Workbooks.Open(ruta);
                app.Visible = true;
                return;
            }
            catch (COMException)
            {
                // Excel ocupado: que lo abra Windows.
            }
            finally
            {
                Soltar((object?)app);
            }
        }

        Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
    }
}
