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

            // Los libros abiertos por CadLink corren sus macros (como al abrirlos con doble clic
            // desde una carpeta de confianza). 1 = msoAutomationSecurityLow.
            try
            {
                ((object)_app).GetType().InvokeMember("AutomationSecurity", System.Reflection.BindingFlags.SetProperty, null, (object)_app, new object[] { 1 });
            }
            catch (Exception ex) when (ex is COMException or System.Reflection.TargetInvocationException or MissingMethodException)
            {
            }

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
            if (Vivo(ya))
            {
                return ya;
            }

            // El usuario cerro el libro o Excel (despues de correr una macro, Excel queda a la vista).
            _libros.Remove(clave);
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

    private static bool Vivo(object libro)
    {
        try
        {
            dynamic l = libro;
            _ = (string)l.FullName;
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidComObjectException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            // RPC_E_CALL_REJECTED: sigue vivo, solo esta ocupado con una macro.
            return ex is COMException { HResult: unchecked((int)0x80010001) or unchecked((int)0x8001010A) };
        }
    }

    /// <summary>El motor tiene abierto ese libro (en su Excel escondido o en el integrado).</summary>
    public static bool LoTiene(string ruta) => _libros.TryGetValue(ArmadorMemoria.Clave(ruta), out var l) && Vivo(l);

    /// <summary>Los libros que tiene abiertos el motor (para leer sus valores en vivo).</summary>
    public static IEnumerable<(string Clave, object Libro)> Abiertos()
    {
        foreach (var clave in _libros.Where(kv => !Vivo(kv.Value)).Select(kv => kv.Key).ToList())
        {
            _libros.Remove(clave);
        }

        return _libros.Select(kv => (kv.Key, kv.Value)).ToList();
    }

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
        var clave = ArmadorMemoria.Clave(ruta);

        if (_libros.TryGetValue(clave, out var propio) && !Vivo(propio))
        {
            // Lo cerraron en Excel: lo que quedaba ya lo guardo (o descarto) quien lo cerro.
            _libros.Remove(clave);
            return true;
        }

        dynamic? libro = ExcelEnVivo.LibroAbierto(ruta) ?? (_libros.TryGetValue(clave, out var l) ? l : null);

        if (libro is null)
        {
            return true;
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
    public static void Soltar(string ruta) => Soltar(ruta, guardar: true);

    /// <summary>Cierra el libro en el motor; «guardar» false: sin guardar (CadLink va a escribir encima lo suyo).</summary>
    public static void Soltar(string ruta, bool guardar)
    {
        var clave = ArmadorMemoria.Clave(ruta);

        if (!_libros.TryGetValue(clave, out var l))
        {
            return;
        }

        try
        {
            dynamic libro = l;
            libro.Close(guardar);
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
    /// <remarks>
    /// «ocultar»: renglones que no salen en la imagen (los castillos sin datos). Se ocultan solo
    /// para copiarla y se vuelven a mostrar enseguida; el libro no queda como modificado.
    /// </remarks>
    public static bool Imagen(string ruta, string hoja, RangoCeldas rango, string destino,
        IReadOnlyList<(int Desde, int Hasta)>? ocultar = null, IReadOnlyList<(int Desde, int Hasta)>? ocultarColumnas = null)
    {
        Error = null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return false;
        }

        dynamic? grafico = null;
        var guardado = true;
        var ocultos = new List<(int Desde, int Hasta)>();
        var columnasOcultas = new List<(int Desde, int Hasta)>();

        try
        {
            guardado = (bool)libro.Saved;
            dynamic h = libro.Worksheets.Item(hoja);

            // Por bloques seguidos: una llamada a Excel por bloque (ya vienen sin lo que el
            // libro tenia oculto, asi que al terminar se vuelven a mostrar todos).
            foreach (var (desde, hasta) in ocultar ?? Array.Empty<(int, int)>())
            {
                h.Range($"{desde}:{hasta}").EntireRow.Hidden = true;
                ocultos.Add((desde, hasta));
            }

            // Las columnas de en medio entre las de titulo (la del muro) y el bloque.
            foreach (var (desde, hasta) in ocultarColumnas ?? Array.Empty<(int, int)>())
            {
                h.Range(h.Cells(1, desde), h.Cells(1, hasta)).EntireColumn.Hidden = true;
                columnasOcultas.Add((desde, hasta));
            }

            dynamic r = h.Range(rango.ToString());
            double ancho = r.Width;
            double alto = r.Height;

            // xlPrinter (2) + xlPicture (-4147): la imagen vectorial como sale impresa. Ese dibujo
            // (EMF) se guarda tal cual para el Word, que asi se ve nitido con cualquier zoom; el PNG
            // (para la vista previa, y para el Word si no hay dibujo) se hace pegandolo en un grafico
            // temporal, a unos 400 ppp al ancho de la hoja.
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            r.CopyPicture(2, -4147);
            var emf = PortapapelesEmf.Leer();

            // Si Excel no dejo el dibujo de impresion (o solo dejo una foto dentro del EMF), se pide el
            // de pantalla (xlScreen = 1), que Excel hace con otro camino; y para el PNG se vuelve a
            // copiar el de impresion, para que la vista previa salga como siempre.
            if (emf is null || !ImagenVectorial.EsVectorial(emf))
            {
                try
                {
                    r.CopyPicture(1, -4147);

                    if (PortapapelesEmf.Leer() is { } pantalla && ImagenVectorial.EsVectorial(pantalla))
                    {
                        emf = pantalla;
                    }
                }
                catch (COMException)
                {
                    // Excel escondido a veces no deja copiar «como se ve en pantalla»: se queda el de antes.
                }

                r.CopyPicture(2, -4147);
            }

            PortapapelesEmf.GuardarJuntoA(destino, emf is not null && ImagenVectorial.EsVectorial(emf) ? emf : null);
            var escala = EscalaDeImagen(ancho, alto);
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

                if (ocultos.Count + columnasOcultas.Count > 0)
                {
                    dynamic hv = libro.Worksheets.Item(hoja);

                    foreach (var (desde, hasta) in ocultos)
                    {
                        hv.Range($"{desde}:{hasta}").EntireRow.Hidden = false;
                    }

                    foreach (var (desde, hasta) in columnasOcultas)
                    {
                        hv.Range(hv.Cells(1, desde), hv.Cells(1, hasta)).EntireColumn.Hidden = false;
                    }
                }

                // El grafico temporal (y los renglones ocultados) no cuentan como cambio del libro.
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

    /// <summary>
    /// Cuanto se agranda el dibujo de Excel para su PNG: ImagenVectorial.EscalaDePng (unos 400 ppp
    /// al ancho de la hoja de Word, 2800 pixeles, aunque el rango sea angosto y en el Word se estire
    /// al ancho de la hoja; antes 300 ppp, y antes de eso 240). Tope de 4000 puntos por lado para el
    /// grafico temporal.
    /// </summary>
    private static double EscalaDeImagen(double ancho, double alto) => ImagenVectorial.EscalaDePng(ancho, alto);

    /// <summary>
    /// Las formas de una hoja (cuadros de texto con formulas, croquis, imagenes EMF) dibujadas
    /// por Excel, en PNG, por el nombre de la forma. Con «vectoriales», ademas su dibujo
    /// vectorial (EMF) para el Word. Sin los botones de macro ni los controles
    /// de formulario (esos se dibujan como botones), ni los comentarios. Diccionario vacio si no
    /// se pudo.
    /// </summary>
    public static Dictionary<string, byte[]> ImagenesDeFormas(string ruta, string hoja, IReadOnlyCollection<string> nombres,
        Dictionary<string, byte[]>? vectoriales = null)
    {
        Error = null;
        var res = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var libro = Libro(ruta);

        if (libro is null || nombres.Count == 0)
        {
            return res;
        }

        var guardado = true;
        var tmp = Path.Combine(Path.GetTempPath(), "CadLink", "formas");
        Directory.CreateDirectory(tmp);

        try
        {
            guardado = (bool)libro.Saved;
            dynamic h = libro.Worksheets.Item(hoja);
            dynamic formas = h.Shapes;
            int total = formas.Count;

            for (var i = 1; i <= total; i++)
            {
                dynamic? grafico = null;

                try
                {
                    dynamic f = formas.Item(i);
                    string nombre = f.Name;

                    // 8 = msoFormControl, 4 = msoComment, 12 = msoOLEControlObject.
                    int tipo = f.Type;

                    if (res.ContainsKey(nombre) || !nombres.Contains(nombre) || tipo is 4 or 8 or 12 || (int)f.Visible == 0)
                    {
                        continue;
                    }

                    double ancho = f.Width;
                    double alto = f.Height;

                    if (ancho < 1 || alto < 1)
                    {
                        continue;
                    }

                    // Como la imagen de un rango: xlPrinter + xlPicture, pegada en un grafico temporal
                    // (y el dibujo vectorial, si lo piden, para el Word).
                    f.CopyPicture(2, -4147);

                    if (vectoriales is not null && PortapapelesEmf.Leer() is { } emf)
                    {
                        vectoriales[nombre] = emf;
                    }

                    var escala = EscalaDeImagen(ancho, alto);
                    grafico = h.ChartObjects().Add(0, 0, ancho * escala, alto * escala);
                    dynamic chart = grafico.Chart;
                    chart.ChartArea.Format.Line.Visible = 0;
                    chart.ChartArea.Format.Fill.Visible = 0;

                    for (var intento = 0; intento < 3 && (int)chart.Shapes.Count == 0; intento++)
                    {
                        chart.Paste();

                        if ((int)chart.Shapes.Count == 0)
                        {
                            Thread.Sleep(150);
                        }
                    }

                    if ((int)chart.Shapes.Count == 0)
                    {
                        continue;
                    }

                    dynamic pegada = chart.Shapes.Item(chart.Shapes.Count);
                    pegada.Left = 0;
                    pegada.Top = 0;
                    pegada.Width = ancho * escala;
                    pegada.Height = alto * escala;

                    var png = Path.Combine(tmp, Guid.NewGuid().ToString("N") + ".png");
                    chart.Export(png, "PNG");
                    res[nombre] = File.ReadAllBytes(png);
                    File.Delete(png);
                }
                catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or IOException)
                {
                    // Una forma que no se deja copiar no detiene a las demas.
                }
                finally
                {
                    try
                    {
                        grafico?.Delete();
                    }
                    catch (COMException)
                    {
                    }
                }
            }
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Error = "No se pudieron dibujar las formas de la hoja: " + ex.Message;
        }
        finally
        {
            try
            {
                // Los graficos temporales no cuentan como cambio del libro.
                if (guardado)
                {
                    libro.Saved = true;
                }
            }
            catch (COMException)
            {
            }
        }

        return res;
    }

    /// <summary>
    /// Corre una macro del libro, como si se pulsara su boton en Excel.
    /// </summary>
    /// <remarks>
    /// Antes se activan el libro y su hoja (las macros usan ActiveSheet y ActiveCell, como «Enviar
    /// fila activa»). Excel se muestra mientras tanto: muchas macros piden datos, enseñan avisos o
    /// formularios, conectan con ETABS o dibujan en la hoja (los modos de vibrar), y eso se tiene
    /// que ver. La macro se lanza con Application.OnTime, que regresa al momento: asi CadLink no se
    /// queda congelado con las macros largas o las que no terminan (la animacion de los modos), y
    /// la hoja de CadLink se sigue actualizando con lo que la macro va escribiendo.
    /// </remarks>
    /// <summary>
    /// Corre una macro rapida y sin preguntas (agregar o quitar renglones) sin mostrar Excel y
    /// espera a que termine. Para las que preguntan algo esta EjecutarMacro.
    /// </summary>
    public static bool EjecutarMacroSinVentana(string ruta, string macro)
    {
        Error = null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return false;
        }

        try
        {
            dynamic app = libro.Application;
            string nombre = libro.Name;
            app.Run("'" + nombre.Replace("'", "''") + "'!" + macro);
            return true;
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Error = ex.HResult == unchecked((int)0x800A03EC)
                ? $"Excel no encontró la macro «{macro}» o las macros están deshabilitadas (Centro de confianza de Excel)."
                : "Excel está ocupado (puede haber un cuadro abierto): " + ex.Message;
            return false;
        }
    }

    public static bool EjecutarMacro(string ruta, string hoja, string macro)
    {
        Error = null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return false;
        }

        try
        {
            // La macro corre en el Excel integrado de CadLink (pestaña «Hojas de cálculo»), que
            // ya esta a la vista dentro de la ventana: sus preguntas (MsgBox, InputBox,
            // formularios) salen ahi mismo. Con Excel escondido, OnTime no siempre la corria.
            dynamic app = libro.Application;
            app.ScreenUpdating = true;
            app.DisplayAlerts = true;
            app.Visible = true;
            app.UserControl = true;
            libro.Activate();

            // Tambien su ventana: con Excel dentro de CadLink puede quedar sin ventana activa, y
            // sin libro activo Excel no deja a la macro leer el modo de calculo
            // (Application.Calculation da «Error 13: No coinciden los tipos», como en
            // IRREGULARIDADES) ni usar ActiveSheet.
            try
            {
                libro.Windows.Item(1).Activate();
            }
            catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                // Sin ventana que activar: la macro corre igual (la de IRREGULARIDADES ya se cuida sola).
            }

            try
            {
                libro.Worksheets.Item(hoja).Activate();
            }
            catch (COMException)
            {
                // Hoja oculta: la macro corre igual, desde la hoja que este activa.
            }

            string nombre = libro.Name;
            var completo = "'" + nombre.Replace("'", "''") + "'!" + macro;
            app.OnTime(DateTime.Now, completo);
            return true;
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Error = ex.HResult == unchecked((int)0x800A03EC)
                ? $"Excel no encontró la macro «{macro}» o las macros están deshabilitadas (Centro de confianza de Excel)."
                : "Excel está ocupado (puede haber un cuadro abierto): " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Prepara el Excel que tiene el libro para meterlo en la ventana de CadLink: lo abre, lo
    /// pone a la vista, activa la hoja y devuelve la ventana principal de Excel (0 si no se
    /// pudo). «delUsuario»: el libro estaba en el Excel del usuario (al soltarlo se le deja
    /// a la vista).
    /// </summary>
    public static IntPtr Integrar(string ruta, string? hoja, out bool delUsuario)
    {
        Error = null;
        delUsuario = ExcelEnVivo.LibroAbierto(ruta) is not null;
        var libro = Libro(ruta);

        if (libro is null)
        {
            return IntPtr.Zero;
        }

        try
        {
            dynamic app = libro.Application;
            app.ScreenUpdating = true;
            app.DisplayAlerts = true;
            app.Visible = true;
            app.UserControl = true;
            app.WindowState = -4143;   // xlNormal: maximizada no se deja acomodar
            libro.Activate();

            if (!string.IsNullOrEmpty(hoja))
            {
                try
                {
                    libro.Worksheets.Item(hoja).Activate();
                }
                catch (COMException)
                {
                }
            }

            object h = app.Hwnd;
            return new IntPtr(Convert.ToInt64(h, CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            Error = "No se pudo mostrar Excel dentro de CadLink: " + ex.Message;
            return IntPtr.Zero;
        }
    }

    /// <summary>Activa una hoja del libro en el Excel integrado.</summary>
    public static void ActivarHoja(string ruta, string hoja)
    {
        try
        {
            Libro(ruta)?.Worksheets.Item(hoja).Activate();
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
        }
    }

    /// <summary>Al sacar Excel de CadLink: el del motor se esconde; el del usuario se queda a la vista.</summary>
    public static void Esconder(bool delUsuario)
    {
        if (delUsuario || _app is null)
        {
            return;
        }

        try
        {
            _app.Visible = false;
            _app.UserControl = false;
        }
        catch (Exception ex) when (ex is COMException or InvalidComObjectException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
        }
    }

    /// <summary>El proceso del Excel que tiene abierto el libro (para poner sus cuadros al frente), o 0.</summary>
    public static int ProcesoDe(string ruta)
    {
        try
        {
            var libro = Libro(ruta);

            if (libro is null)
            {
                return 0;
            }

            object h = libro.Application.Hwnd;
            var hwnd = new IntPtr(Convert.ToInt64(h, CultureInfo.InvariantCulture));
            _ = VentanasDeExcel.GetWindowThreadProcessId(hwnd, out var pid);
            return (int)pid;
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            return 0;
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

/// <summary>
/// Los cuadros que abre una macro con Excel escondido (MsgBox, InputBox, formularios de VBA,
/// Application.InputBox, el de errores de VBA): se buscan entre las ventanas visibles del
/// proceso de Excel y se ponen al frente, para contestarlos sin abrir Excel.
/// </summary>
internal static class VentanasDeExcel
{
    private static readonly string[] Clases = { "#32770", "ThunderDFrame", "bosa_sdm_XL9", "NUIDialog" };

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    /// <summary>
    /// Esconde las demas ventanas de libros (XLMAIN) del mismo Excel: al ponerlo a la vista para
    /// meterlo en CadLink saldrian flotando los libros que la memoria tiene abiertos.
    /// </summary>
    public static void OcultarOtras(IntPtr quedarse)
    {
        _ = GetWindowThreadProcessId(quedarse, out var pid);

        if (pid == 0)
        {
            return;
        }

        var otras = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (h != quedarse && IsWindowVisible(h) && GetWindowThreadProcessId(h, out var p) != 0 && p == pid)
            {
                var sb = new System.Text.StringBuilder(64);
                _ = GetClassName(h, sb, sb.Capacity);

                if (sb.ToString() == "XLMAIN")
                {
                    otras.Add(h);
                }
            }

            return true;
        }, IntPtr.Zero);

        foreach (var h in otras)
        {
            ShowWindow(h, 0);
        }
    }

    /// <summary>Pone al frente los cuadros visibles del proceso. Devuelve cuantos encontro.</summary>
    public static int AlFrente(int pid)
    {
        if (pid <= 0)
        {
            return 0;
        }

        var hallados = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (IsWindowVisible(h) && GetWindowThreadProcessId(h, out var p) != 0 && p == pid)
            {
                var sb = new System.Text.StringBuilder(64);
                _ = GetClassName(h, sb, sb.Capacity);

                if (Clases.Contains(sb.ToString()))
                {
                    hallados.Add(h);
                }
            }

            return true;
        }, IntPtr.Zero);

        foreach (var h in hallados)
        {
            SetForegroundWindow(h);
        }

        return hallados.Count;
    }
}
