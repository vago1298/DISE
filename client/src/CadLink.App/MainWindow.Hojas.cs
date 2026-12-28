using System.Text;
using System.Windows;
using System.Windows.Controls;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace CadLink.App;

/// <summary>Un renglon de la lista de hojas de calculo.</summary>
/// <remarks>
/// Lo que ya esta en la memoria abierta va en verde claro: el libro, y debajo, cada hoja (pestaña)
/// del libro, en verde las que entran en la memoria. Pulsar una hoja la muestra.
/// </remarks>
public sealed class EntradaHojaVista
{
    /// <summary>Verde claro; con transparencia para que se lea tambien con el tema oscuro.</summary>
    public static readonly System.Windows.Media.Brush VerdeMemoria = Congelado(System.Windows.Media.Color.FromArgb(0x70, 0x9C, 0xD6, 0x8F));

    private static System.Windows.Media.Brush Congelado(System.Windows.Media.Color c)
    {
        var b = new System.Windows.Media.SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public EntradaHojaVista(HojaCatalogo entrada, bool enMemoria = false, IReadOnlyList<HojaDelLibroVista>? hojas = null)
    {
        Entrada = entrada;
        var cap = CatalogoMemoria.CapituloDe(entrada.Capitulo);
        Titulo = entrada.Clave == CatalogoMemoria.ClaveViento ? "VIENTO — MDOC VIENTO 2020 (CFE)" : entrada.Titulo;
        Detalle = entrada.Descripcion + (cap is null ? string.Empty : $" · cap. {cap.Orden}") + (enMemoria ? " · en la memoria" : string.Empty);
        EnMemoria = enMemoria;
        Hojas = hojas ?? Array.Empty<HojaDelLibroVista>();
    }

    public HojaCatalogo Entrada { get; }
    public string Titulo { get; }
    public string Detalle { get; }
    public bool EnMemoria { get; }
    public System.Windows.Media.Brush Fondo => EnMemoria ? VerdeMemoria : System.Windows.Media.Brushes.Transparent;

    /// <summary>Las hojas (pestañas) visibles del libro.</summary>
    public IReadOnlyList<HojaDelLibroVista> Hojas { get; }
    public Visibility HojasVisibles => Hojas.Count > 1 || EnMemoria && Hojas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>Una hoja (pestaña) de un libro en la lista; en verde si entra en la memoria.</summary>
public sealed record HojaDelLibroVista(EntradaHojaVista? Libro, HojaCatalogo Entrada, string Nombre, bool EnMemoria)
{
    public System.Windows.Media.Brush Fondo => EnMemoria ? EntradaHojaVista.VerdeMemoria : System.Windows.Media.Brushes.Transparent;
    public string Ayuda => EnMemoria ? "Esta hoja está en la memoria de cálculo. Pulsa para verla." : "Pulsa para ver esta hoja.";
}

/// <summary>
/// La pestaña «Hojas de cálculo»: las hojas de la empresa para calcular desde CadLink.
/// </summary>
/// <remarks>
/// <para>
/// El calculo lo hace EXCEL, con las formulas y las macros de cada libro tal como estan (es lo
/// que se acordo: los calculos no se reescriben, y asi no se pierde nada de lo ya revisado).
/// CadLink guarda la copia de trabajo, la abre en Excel y muestra aqui la hoja con los valores
/// que Excel tiene en ese momento (ExcelEnVivo, cada 1.5 s), sin necesidad de guardar.
/// </para>
/// <para>
/// La copia de trabajo es la de la memoria abierta (carpeta «hojas» de la memoria, y la hoja
/// entra sola en su capitulo). Sin memoria abierta, va a Documentos\CadLink\Hojas de cálculo.
/// MDOC Viento esta en la lista para tenerlo todo en un solo lugar: lleva a su pestaña.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private readonly ArmadorMemoria _armadorHojas = new(string.Empty);
    private HojaCatalogo? _hojaEntrada;
    private string? _hojaRuta;
    private WebView2? _vistaHoja;
    private bool _hojaSinWebView;
    private string _hojaFirma = string.Empty;
    private bool _pintandoHoja;
    private bool _cargandoHojas;
    private string _hojaScroll = "0,0";

    private static string CarpetaHojasSueltas =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CadLink", "Hojas de cálculo");

    private System.Windows.Threading.DispatcherTimer? _timerGuardarHoja;
    private readonly HashSet<string> _hojasPorGuardar = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Una celda editada en la vista de la hoja: se escribe con Excel (que recalcula), se vuelve
    /// a pintar la hoja con los resultados y, tras una pausa, se guarda el libro para que la
    /// memoria lo tome.
    /// </summary>
    private void OnHojaCeldaEditada(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var fila = 0;
        var columna = 0;
        var valor = string.Empty;

        try
        {
            using var j = System.Text.Json.JsonDocument.Parse(e.WebMessageAsJson);

            // La app pide otra hoja del libro.
            if (j.RootElement.TryGetProperty("hoja", out var otraHoja))
            {
                var nombre = otraHoja.GetString();
                HojaPestanaCombo.SelectedItem = HojaPestanaCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == nombre)
                                                ?? HojaPestanaCombo.SelectedItem;
                return;
            }

            // Un boton de macro de la hoja.
            if (j.RootElement.TryGetProperty("macro", out var macro))
            {
                EjecutarBoton(macro.GetString() ?? string.Empty,
                    j.RootElement.TryGetProperty("texto", out var tx) ? tx.GetString() ?? string.Empty : string.Empty);
                return;
            }

            fila = j.RootElement.GetProperty("f").GetInt32();
            columna = j.RootElement.GetProperty("c").GetInt32();
            valor = j.RootElement.GetProperty("v").GetString() ?? string.Empty;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return;
        }

        if (_hojaEntrada is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string hoja)
        {
            return;
        }

        if (_macroCorriendo)
        {
            HojaEstadoText.Text = "Espera a que termine la macro para escribir datos.";
            return;
        }

        // La celda que se toco es la «activa» para las macros que usan ActiveCell.
        _celdaActivaApp = (fila, columna);

        // La primera vez se hace la copia de trabajo: la hoja de la empresa no se toca.
        _hojaRuta ??= CopiaDeTrabajo(_hojaEntrada) ?? NuevaCopia(_hojaEntrada);

        if (_hojaRuta is null)
        {
            return;
        }

        // Lo calcula CadLink mismo, sin Excel (MainWindow.CalculoCadLink.cs), salvo que el libro
        // este abierto en el Excel del usuario: ahi se escribe con Excel, en vivo.
        if (CalculaCadLink(_hojaRuta))
        {
            _ = EscribirEnCadLinkAsync(_hojaRuta, hoja, fila, columna, valor);
            return;
        }

        EscribirConExcel(_hojaRuta, hoja, fila, columna, valor);
    }

    /// <summary>Escribe el dato con Excel (que recalcula) y guarda el libro tras una pausa.</summary>
    private void EscribirConExcel(string ruta, string hoja, int fila, int columna, string valor)
    {
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            if (!ExcelMotor.Escribir(ruta, hoja, fila, columna, valor))
            {
                HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo escribir en Excel.";
                return;
            }
        }
        finally
        {
            Cursor = null;
        }

        HojaEstadoText.Text = $"● Calculado con Excel · {LibroConFormato.NombreColumna(columna)}{fila} = {valor} · se guarda solo en unos segundos";
        _hojasPorGuardar.Add(ruta);
        _timerGuardarHoja?.Stop();
        _timerGuardarHoja?.Start();
        _hojaFirma = string.Empty;
        _appClave = string.Empty;
        _ = PintarHojaAsync();

        // La memoria tambien sigue los valores nuevos, aunque todavia no se guarden.
        _firmaVivos = string.Empty;
    }

    /// <summary>Corre la macro de un boton de la hoja en Excel, sobre la copia de trabajo.</summary>
    /// <summary>Macros rapidas, sin preguntas: corren con Excel escondido (las de cadenas y castillos).</summary>
    private static readonly HashSet<string> MacrosSinVentana = new(StringComparer.OrdinalIgnoreCase)
    {
        "AgregarK", "AgregarCC", "AgregarCD", "AgregarCI", "QuitarRenglonesEnBlanco",
    };

    private void EjecutarBoton(string macro, string texto)
    {
        if (macro.Length == 0 || _hojaEntrada is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string hoja)
        {
            return;
        }

        // Las macros escriben en el libro: nunca en la hoja de la empresa, siempre en la copia.
        _hojaRuta ??= CopiaDeTrabajo(_hojaEntrada) ?? NuevaCopia(_hojaEntrada);

        if (_hojaRuta is null)
        {
            return;
        }

        if (_macroCorriendo)
        {
            HojaEstadoText.Text = "Espera a que termine la macro que está corriendo (o pulsa «Detener macro»).";
            return;
        }

        // CadLink corre la macro el mismo, sin abrir Excel (MainWindow.Macros.cs), salvo que use
        // algo que todavia no hace sin Excel (graficas, formas, Word) o que el libro este abierto
        // en el Excel del usuario.
        var motivo = CalculaCadLink(_hojaRuta) ? MotivoExcel(_hojaRuta, macro) : "el libro está abierto en Excel";

        if (motivo is null)
        {
            _ = CorrerOExcelAsync(_hojaRuta, hoja, macro, texto);
            return;
        }

        CorrerConExcel(_hojaRuta, hoja, macro, texto, motivo);
    }

    /// <summary>La corre CadLink; si al final no pudo (usa algo que no hace sin Excel), Excel.</summary>
    private async Task CorrerOExcelAsync(string ruta, string hoja, string macro, string texto)
    {
        if (!await CorrerEnCadLinkAsync(ruta, hoja, macro, texto))
        {
            CorrerConExcel(ruta, hoja, macro, texto, MotivoExcel(ruta, macro));
        }
    }

    /// <summary>La macro con Excel, como antes (dentro de CadLink, a la vista).</summary>
    private void CorrerConExcel(string ruta, string hoja, string macro, string texto, string? motivo)
    {
        // Un boton de CadLink no esta en el libro: Excel no lo tiene (MainWindow.Macros.cs).
        if (AvisarSiEsBotonDeCadLink(macro, texto, motivo))
        {
            return;
        }

        _hojaRuta = ruta;

        // Lo que se calculo en CadLink va al archivo antes de que Excel abra el libro.
        GuardarCalculoAhora(_hojaRuta);

        // Las de agregar y quitar renglones corren sin abrir la ventana de Excel y se guardan
        // enseguida: se ve el cambio al momento.
        if (MacrosSinVentana.Contains(macro))
        {
            if (!ExcelMotor.EjecutarMacroSinVentana(_hojaRuta, macro))
            {
                HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo correr la macro.";
                return;
            }

            _hojasPorGuardar.Add(_hojaRuta);
            _hojaFirma = string.Empty;
            _appClave = string.Empty;
            GuardarHojasEditadas();
            HojaEstadoText.Text = $"Listo: «{texto.Replace('\n', ' ').Trim()}».";
            return;
        }

        // Las demas macros (las que preguntan, las de ETABS) corren en el Excel de dentro de
        // CadLink, a la vista: asi sus cuadros salen ahi y se ve lo que hacen.
        MostrarExcelIntegrado();

        if (!ExcelMotor.EjecutarMacro(_hojaRuta, hoja, macro))
        {
            HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo correr la macro.";
            return;
        }

        var leyenda = string.IsNullOrWhiteSpace(texto) ? macro : texto.Replace('\n', ' ').Trim();
        HojaEstadoText.Text = $"▶ Corriendo «{leyenda}» con Excel" + (motivo is null ? string.Empty : $" (porque {motivo})") +
                              ". Si la macro pregunta algo, el cuadro sale al frente; lo que escriba se ve aquí y se guarda solo al terminar.";
        VigilarCuadrosDeMacro(_hojaRuta);

        // Lo que haga la macro se guarda en cuanto Excel quede libre (el guardado reintenta).
        _hojasPorGuardar.Add(_hojaRuta);
        _timerGuardarHoja?.Stop();
        _timerGuardarHoja?.Start();
        _hojaFirma = string.Empty;
        _appClave = string.Empty;
    }

    private System.Windows.Threading.DispatcherTimer? _timerCuadros;

    /// <summary>
    /// Mientras corre una macro (hasta 5 minutos), pone al frente sus cuadros (MsgBox,
    /// InputBox, formularios): con Excel escondido no habria donde contestarlos.
    /// </summary>
    private void VigilarCuadrosDeMacro(string ruta)
    {
        var pid = ExcelMotor.ProcesoDe(ruta);

        if (pid <= 0)
        {
            return;
        }

        _timerCuadros?.Stop();
        var hasta = DateTime.Now.AddMinutes(5);
        var vistos = 0;
        _timerCuadros = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _timerCuadros.Tick += (_, _) =>
        {
            var n = VentanasDeExcel.AlFrente(pid);

            if (n > vistos)
            {
                HojaEstadoText.Text = "La macro pregunta algo: contesta el cuadro que salió al frente.";
            }

            vistos = n;

            if (DateTime.Now > hasta)
            {
                _timerCuadros?.Stop();
            }
        };
        _timerCuadros.Start();
    }

    private void GuardarHojasEditadas()
    {
        _timerGuardarHoja?.Stop();

        foreach (var ruta in _hojasPorGuardar.ToList())
        {
            // Lo que se calculo en CadLink lo guarda CadLink (sin Excel), en segundo plano.
            if (TieneCalculoSinGuardar(ruta))
            {
                _ = GuardarCalculoAsync(ruta);
                continue;
            }

            if (ExcelMotor.Guardar(ruta))
            {
                _hojasPorGuardar.Remove(ruta);
                _armador?.Olvidar(ruta);
                _armadorHojas.Olvidar(ruta);
                SincronizarSeccionesDeLibro(ruta);
                HojaEstadoText.Text = $"Guardado {DateTime.Now:HH:mm:ss}: {Path.GetFileName(ruta)}" +
                                      (_memoria is null ? string.Empty : " · la memoria ya tiene los cambios.");
            }
            else
            {
                // Excel ocupado (una macro corriendo o un cuadro abierto): se vuelve a intentar.
                HojaEstadoText.Text = "Esperando a que Excel termine para guardar…";
            }
        }

        if (_hojasPorGuardar.Count > 0)
        {
            _timerGuardarHoja?.Start();
        }

        ProgramarVista();
    }

    /// <summary>Un libro elegido desde la memoria (puede ser uno propio, fuera del catalogo).</summary>
    private string? _hojaFija;
    private string? _hojaPreferida;

    /// <summary>«Editar en CadLink» en una seccion de la memoria: su libro, en la pestaña Hojas de cálculo.</summary>
    private void OnMemoriaEditarEnCadLink(object sender, RoutedEventArgs e)
    {
        if (_seccionActual?.Fuente is not { Archivo.Length: > 0 } f || _rutaMemoria is null)
        {
            return;
        }

        var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo);

        if (!File.Exists(ruta))
        {
            Estado("No se encontró el libro: " + ruta);
            return;
        }

        _hojaEntrada = CatalogoMemoria.Buscar(_seccionActual.Plantilla)
                       ?? new HojaCatalogo("propio", Path.GetFileName(ruta), "elementos", _seccionActual.Titulo, string.Empty,
                           f.Hojas.Select(h => h.Nombre).ToList(), string.Empty);
        _hojaFija = ruta;
        _hojaRuta = ruta;
        _hojaPreferida = f.Hojas.FirstOrDefault()?.Nombre;
        HojasCatalogoList.SelectedItem = null;
        Sheets.SelectedItem = HojasTab;
        LlenarPestanasDeHoja();
    }

    private void IniciarHojas()
    {
        _timerGuardarHoja = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _timerGuardarHoja.Tick += (_, _) => GuardarHojasEditadas();
        Closing += (_, _) =>
        {
            QuitarExcelIntegrado(recordar: false);

            // Lo calculado en CadLink que aun no se guarda, ya (no en segundo plano: CadLink se cierra).
            foreach (var ruta in _motores.Keys.ToList())
            {
                GuardarCalculoAhora(ruta);
            }

            GuardarHojasEditadas();
            ExcelMotor.Apagar();
        };

        RefrescarListaHojas();
        HojaEstadoText.Text = "Elige una hoja de cálculo de la lista.";
    }

    /// <summary>
    /// Vuelve a llenar la lista: en verde claro los libros que ya estan en la memoria abierta, y
    /// debajo de cada libro sus hojas (en verde las que entran en la memoria). Se conserva lo
    /// elegido.
    /// </summary>
    private void RefrescarListaHojas()
    {
        var elegida = (HojasCatalogoList.SelectedItem as EntradaHojaVista)?.Entrada.Clave;
        var lista = new List<EntradaHojaVista>();

        foreach (var h in CatalogoMemoria.Hojas)
        {
            // Las secciones del libro: la de su lugar y las demas que llenan sus otras hojas
            // (el de sismo llena 2.3.1 a 2.3.7), por el archivo.
            var archivos = _memoria?.Secciones.Where(s => s.Plantilla == h.Clave && s.Fuente is { Archivo.Length: > 0 })
                .Select(s => s.Fuente!.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>();
            var fuentes = _memoria?.Secciones.Where(s => s.Fuente is { Archivo.Length: > 0 } f && archivos.Contains(f.Archivo))
                .Select(s => s.Fuente!).ToList() ?? new List<FuenteExcel>();
            var enMemoria = h.Clave == CatalogoMemoria.ClaveViento
                ? _memoria?.Secciones.Any(s => s.Plantilla == h.Clave) == true
                : fuentes.Count > 0;
            var hojasEnMemoria = fuentes.SelectMany(f => f.Hojas.Select(x => x.Nombre)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Las hojas del libro: de la copia de la memoria si ya la hay; si no, de la hoja de la empresa.
            var nombres = new List<string>();

            if (h.Clave != CatalogoMemoria.ClaveViento)
            {
                var ruta = (CopiaDeTrabajo(h) is { } copia && enMemoria) ? copia : Path.Combine(CarpetaPlantillas, "Hojas", h.Archivo);

                if (File.Exists(ruta) && _armadorHojas.Libro(ruta, out _) is { } libro)
                {
                    nombres.AddRange(libro.Hojas.Where(x => !x.Oculta || hojasEnMemoria.Contains(x.Nombre)).Select(x => x.Nombre));
                }
            }

            var hojas = new List<HojaDelLibroVista>();
            var entrada = new EntradaHojaVista(h, enMemoria, hojas);
            hojas.AddRange(nombres.Select(n => new HojaDelLibroVista(entrada, h, n, hojasEnMemoria.Contains(n))));
            lista.Add(entrada);
        }

        _cargandoLista = true;

        try
        {
            HojasCatalogoList.ItemsSource = lista;
            HojasCatalogoList.SelectedItem = elegida is null ? null : lista.FirstOrDefault(x => x.Entrada.Clave == elegida);
        }
        finally
        {
            _cargandoLista = false;
        }
    }

    private bool _cargandoLista;

    /// <summary>Una hoja de un libro, pulsada en la lista: se elige su libro y se muestra esa hoja.</summary>
    private void OnHojaDelLibroPulsada(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not HojaDelLibroVista h)
        {
            return;
        }

        e.Handled = true;

        if (!ReferenceEquals(HojasCatalogoList.SelectedItem, h.Libro))
        {
            HojasCatalogoList.SelectedItem = h.Libro;
        }

        if (HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == h.Nombre) is { } item)
        {
            HojaPestanaCombo.SelectedItem = item;
        }
    }

    /// <summary>La copia de trabajo de una hoja: la de la memoria abierta, o la suelta en Documentos; o null.</summary>
    private string? CopiaDeTrabajo(HojaCatalogo entrada)
    {
        if (_memoria is not null && _rutaMemoria is not null)
        {
            var s = _memoria.Secciones.FirstOrDefault(x => x.Plantilla == entrada.Clave && x.Fuente is { Archivo.Length: > 0 });

            if (s?.Fuente is { } f)
            {
                var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo);
                return File.Exists(ruta) ? ruta : null;
            }

            return null;
        }

        var suelta = Path.Combine(CarpetaHojasSueltas, entrada.Archivo);
        return File.Exists(suelta) ? suelta : null;
    }

    private void OnHojaCatalogoElegida(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoLista || HojasCatalogoList.SelectedItem is not EntradaHojaVista v)
        {
            return;
        }

        if (v.Entrada.Clave == CatalogoMemoria.ClaveViento)
        {
            Sheets.SelectedItem = VientoTab;
            return;
        }

        _hojaEntrada = v.Entrada;
        _hojaFija = null;
        _hojaPreferida = null;
        _hojaRuta = CopiaDeTrabajo(v.Entrada);
        LlenarPestanasDeHoja();
    }

    /// <summary>El libro que se muestra: la copia de trabajo, o la hoja de la empresa si aun no hay copia.</summary>
    private string? LibroMostrado()
    {
        if (_hojaRuta is not null)
        {
            return _hojaRuta;
        }

        if (_hojaEntrada is null)
        {
            return null;
        }

        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", _hojaEntrada.Archivo);
        return File.Exists(plantilla) ? plantilla : null;
    }

    private void LlenarPestanasDeHoja()
    {
        _cargandoHojas = true;

        try
        {
            HojaPestanaCombo.Items.Clear();
            var ruta = LibroMostrado();

            if (ruta is null || _hojaEntrada is null)
            {
                HojaEstadoText.Text = "No se encontró la hoja de cálculo de la empresa. Vuelve a instalar CadLink.";
                return;
            }

            var libro = _armadorHojas.Libro(ruta, out var error);

            if (libro is null)
            {
                HojaEstadoText.Text = error ?? "No se pudo leer el libro.";
                return;
            }

            var propuestas = CatalogoMemoria.HojasPropuestas(_hojaEntrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());

            foreach (var h in libro.Hojas)
            {
                HojaPestanaCombo.Items.Add(new ComboBoxItem { Content = h.Oculta ? h.Nombre + "  (oculta)" : h.Nombre, Tag = h.Nombre });
            }

            var primera = _hojaPreferida ?? propuestas.FirstOrDefault();
            HojaPestanaCombo.SelectedItem = HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == primera)
                                            ?? HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault();

            EspectrosPanel.Visibility = EspectrosDelLibro.TieneEspectros(libro) ? Visibility.Visible : Visibility.Collapsed;

            HojaEstadoText.Text = _hojaRuta is null
                ? "Esta es la hoja de la empresa, en blanco. Escribe los datos aquí mismo: CadLink hace tu copia de trabajo y calcula al momento, sin Excel. " +
                  "«Calcular aquí (Excel)» abre Excel dentro de CadLink (macros de ETABS y gráficas)."
                : $"Copia de trabajo: {_hojaRuta} · escribe los datos aquí mismo: CadLink calcula al momento.";
        }
        finally
        {
            _cargandoHojas = false;
        }

        _hojaFirma = string.Empty;

        // Con Excel a la vista, el libro elegido se abre ahi; si aun no tiene copia de trabajo,
        // se regresa a la vista (la copia se hace con «Calcular aquí»).
        if (_modoExcel && _hojaRuta is not null && GuardarYMostrarExcel(_hojaRuta))
        {
            return;
        }

        if (_excelIntegrado is not null)
        {
            QuitarExcelIntegrado(recordar: false);
        }

        _ = PintarHojaAsync();
    }

    /// <summary>
    /// Manda los espectros del libro a ETABS, a SAP2000 o a los dos: los lee (con lo que Excel
    /// tenga en ese momento, si el libro esta abierto, o con lo calculado en CadLink), escribe
    /// SX.txt, SY.txt y SERVICIO.txt en la carpeta «espectros» junto al libro y los carga como
    /// funciones de espectro. Al final dice en un cuadro que se cargo en cada programa y que no
    /// (antes solo lo decia la barra de estado, y no se notaba). No usa las macros.
    /// </summary>
    private void OnEnviarEspectros(object sender, RoutedEventArgs e)
    {
        var ruta = LibroMostrado();

        if (ruta is null || _armadorHojas.Libro(ruta, out _) is not { } libro || !EspectrosDelLibro.TieneEspectros(libro))
        {
            HojaEstadoText.Text = "Este libro no trae los espectros (SISMOX, SISMOY, ESPECTROSERVICIO).";
            return;
        }

        // ETABS, SAP2000 o los dos (en ese orden).
        var destinos = EspectroDestinoCombo.SelectedIndex switch
        {
            1 => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 },
            2 => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Etabs, CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 },
            _ => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Etabs },
        };
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            // Lo escrito en CadLink va primero al archivo: los espectros salen con los datos de ahora.
            GuardarCalculoAhora(ruta);

            if (_armadorHojas.Libro(ruta, out _) is { } alDia)
            {
                libro = alDia;
            }

            var espectros = EspectrosDelLibro.Leer(libro, (hoja, rango) =>
            {
                var pedido = new PedidoEnVivo(ruta, hoja, rango);
                var leidos = ExcelEnVivo.Leer(new[] { pedido }, out _, out _);
                return leidos.TryGetValue(ArmadorMemoria.ClaveVivo(ruta, hoja, rango), out var v) ? v : null;
            });

            if (espectros.Count == 0)
            {
                HojaEstadoText.Text = "Los espectros del libro están vacíos: abre el libro en Excel («Calcular en Excel») para que calcule.";
                return;
            }

            var carpeta = Path.Combine(Path.GetDirectoryName(ruta)!, "espectros");
            var archivos = EspectrosDelLibro.EscribirTxt(espectros, carpeta);
            var informe = new List<string>();
            var algunaCargada = false;

            foreach (var destino in destinos)
            {
                informe.Add(EspectrosA(destino, espectros, carpeta, destinos.Length == 1, ref algunaCargada));
            }

            var texto = string.Join("\n\n", informe) +
                        $"\n\nArchivos de texto: {string.Join(", ", archivos.Select(Path.GetFileName))} en {carpeta}." +
                        "\nLas ordenadas van en g: en el caso de espectro el factor de escala es g (9.81 m/s²)." +
                        (algunaCargada ? "\nGuarda el modelo para conservar las funciones." : string.Empty);
            HojaEstadoText.Text = texto.Replace("\n\n", " · ").Replace('\n', ' ');
            MessageBox.Show(this, texto, "Espectros a " + string.Join(" y ", destinos.Select(d => d == CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS")),
                MessageBoxButton.OK, algunaCargada ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HojaEstadoText.Text = "No se pudieron escribir los archivos: " + ex.Message;
        }
        catch (Exception ex)
        {
            // Leer el libro o Excel no debe tirar CadLink: se informa y ya.
            HojaEstadoText.Text = "No se pudieron mandar los espectros: " + ex.Message;
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>
    /// Carga los espectros en un programa y dice cómo le fue (para el cuadro del final). Si el
    /// modelo está bloqueado (ya se corrió el análisis), el programa no deja cambiar las
    /// funciones: se pregunta antes de desbloquearlo, porque así se borran los resultados.
    /// </summary>
    private string EspectrosA(CadLink.Etabs.EtabsConnection.ProgramaCsi destino, List<EspectroDelLibro> espectros, string carpeta,
        bool conDetalle, ref bool algunaCargada)
    {
        var nombre = destino == CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS";

        try
        {
            using var cx = new CadLink.Etabs.EtabsConnection { Destino = destino };
            cx.Conectar();

            if (CadLink.Etabs.EspectrosCsi.Bloqueado(cx) == true)
            {
                if (MessageBox.Show(this,
                        $"{nombre}: el modelo está bloqueado (ya se corrió el análisis) y así no deja cambiar las funciones de espectro.\n\n" +
                        $"¿Desbloquearlo para cargar los espectros? {nombre} borra los resultados del análisis; después vuelve a correrlo (F5).",
                        "Espectros a " + nombre, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return $"{nombre}: no se cargó nada (el modelo sigue bloqueado).";
                }

                if (!CadLink.Etabs.EspectrosCsi.Desbloquear(cx))
                {
                    return $"{nombre}: no se pudo desbloquear el modelo; desbloquéalo en {nombre} (candado) e intenta de nuevo.";
                }
            }

            var resultados = CadLink.Etabs.EspectrosCsi.Enviar(cx, espectros.Select(x =>
                (x.Nombre, x.Periodos, x.Ordenadas, (string?)Path.Combine(carpeta, x.Archivo + ".txt"))));
            algunaCargada |= resultados.Any(r => r.Ok);
            return $"{nombre} ({cx.Modelo}):\n" +
                   string.Join("\n", resultados.Select(r => $"  {r.Funcion}: {(r.Ok ? "cargada" : "NO se cargó")}, {r.Mensaje}"));
        }
        catch (CadLink.Etabs.EtabsException ex)
        {
            // Sin el programa abierto el mensaje es largo (los intentos de conexion): con los dos
            // programas basta el primer renglon; con uno solo va el detalle, para saber que paso.
            var detalle = conDetalle
                ? (ex.Message.Length > 1500 ? ex.Message[..1500] + "…" : ex.Message)
                : ex.Message.Split('\n')[0].Trim();
            return $"{nombre}: no se pudo conectar (¿está abierto, con el modelo?).\n{detalle}";
        }
        catch (Exception ex)
        {
            // Lo que responda ETABS o SAP2000 no debe tirar CadLink: se informa y ya.
            return $"{nombre}: no se pudieron cargar los espectros: {ex.Message} " +
                   $"(los archivos de texto sí quedaron; en {nombre}: Define > Functions > Response Spectrum > From File).";
        }
    }

    private void OnHojaPestanaElegida(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoHojas)
        {
            return;
        }

        if (_excelIntegrado is not null && _hojaRuta is not null && (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is string h)
        {
            ExcelMotor.ActivarHoja(_hojaRuta, h);
            return;
        }

        _hojaFirma = string.Empty;
        _ = PintarHojaAsync();
    }

    private void OnHojaCalcular(object sender, RoutedEventArgs e)
    {
        if (_hojaEntrada is null)
        {
            HojaEstadoText.Text = "Elige primero una hoja de la lista.";
            return;
        }

        _hojaRuta ??= CopiaDeTrabajo(_hojaEntrada) ?? NuevaCopia(_hojaEntrada);

        if (_hojaRuta is null)
        {
            return;
        }

        // Excel dentro de CadLink; sin Excel instalado, como antes (en su ventana). Lo que se
        // calculo en CadLink se guarda antes, para que Excel lo abra con eso.
        GuardarCalculoAhora(_hojaRuta);

        if (!MostrarExcelIntegrado())
        {
            AbrirHojaEnExcel(_hojaRuta);
        }
    }

    // ---------------------------------------------------------------- Excel integrado

    private ExcelIntegrado? _excelIntegrado;
    private bool _excelDelUsuario;

    /// <summary>Se esta mostrando Excel (y no la vista); se recuerda al cambiar de pestaña.</summary>
    private bool _modoExcel;

    /// <summary>
    /// Pone el Excel de la copia de trabajo dentro de la pestaña, en lugar de la vista. Ahi se
    /// calcula, se ven las graficas y se pulsan los botones de las macros como en Excel.
    /// </summary>
    private bool MostrarExcelIntegrado()
    {
        if (_hojaRuta is null || !ExcelMotor.HayExcel)
        {
            return false;
        }

        var hoja = (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            var hwnd = ExcelMotor.Integrar(_hojaRuta, hoja, out var delUsuario);

            if (hwnd == IntPtr.Zero)
            {
                HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo mostrar Excel aquí.";
                return false;
            }

            if (_excelIntegrado is null || _excelIntegrado.VentanaExcel != hwnd)
            {
                // Excel tiene una ventana por libro: la del libro anterior se esconde.
                _excelIntegrado?.Soltar(ocultar: true);
                _excelIntegrado = new ExcelIntegrado(hwnd);
            }

            VentanasDeExcel.OcultarOtras(hwnd);

            _excelDelUsuario = delUsuario;
            HojaVistaHost.Child = _excelIntegrado;
            _modoExcel = true;

            // El boton regresa a lo que se estaba viendo: la app o la hoja como sale en la memoria.
            var regreso = _modoApp ? "Volver a la app" : "Vista para la memoria";
            HojaVistaButton.Content = regreso;
            HojaVistaButton.Visibility = Visibility.Visible;
            HojaEstadoText.Text = $"Excel dentro de CadLink: {Path.GetFileName(_hojaRuta)}. Escribe, usa las macros y mira las gráficas aquí; " +
                                  $"«{regreso}» guarda el libro y regresa.";
            return true;
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>Saca Excel de la pestaña: guarda el libro, esconde el Excel del motor y regresa la vista.</summary>
    private void QuitarExcelIntegrado(bool recordar)
    {
        if (_excelIntegrado is null)
        {
            _modoExcel = recordar && _modoExcel;
            return;
        }

        if (_hojaRuta is not null && ExcelMotor.Guardar(_hojaRuta))
        {
            _armador?.Olvidar(_hojaRuta);
            _armadorHojas.Olvidar(_hojaRuta);
            SincronizarSeccionesDeLibro(_hojaRuta);
        }

        _excelIntegrado.Soltar();

        if (ReferenceEquals(HojaVistaHost.Child, _excelIntegrado))
        {
            HojaVistaHost.Child = _vistaHoja;
        }

        _excelIntegrado = null;
        ExcelMotor.Esconder(_excelDelUsuario);
        _modoExcel = recordar;
        HojaVistaButton.Visibility = Visibility.Collapsed;
    }

    private void OnHojaVerVista(object sender, RoutedEventArgs e)
    {
        QuitarExcelIntegrado(recordar: false);
        _hojaFirma = string.Empty;
        _appFirma = string.Empty;
        _appClave = string.Empty;
        _ = PintarHojaAsync();
    }

    private void OnHojaCopiaNueva(object sender, RoutedEventArgs e)
    {
        if (_hojaEntrada is null)
        {
            HojaEstadoText.Text = "Elige primero una hoja de la lista.";
            return;
        }

        var ruta = NuevaCopia(_hojaEntrada);

        if (ruta is not null)
        {
            _hojaRuta = ruta;
            AbrirHojaEnExcel(ruta);
        }
    }

    /// <summary>
    /// Una copia nueva de la hoja de la empresa: en la memoria abierta (y su seccion), o en
    /// Documentos\CadLink\Hojas de cálculo. Devuelve su ruta, o null.
    /// </summary>
    private string? NuevaCopia(HojaCatalogo entrada)
    {
        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", entrada.Archivo);

        if (!File.Exists(plantilla))
        {
            MessageBox.Show(this, $"No se encontró la hoja de cálculo de la empresa:\n{plantilla}\n\nVuelve a instalar CadLink.",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        try
        {
            if (_memoria is not null && _rutaMemoria is not null)
            {
                // Mismo camino que «Agregar hoja» de la memoria: copia en hojas\ y seccion en su lugar.
                var antes = _memoria.Secciones.Where(s => s.Fuente is not null).Select(s => s.Fuente!.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
                AgregarLibro(plantilla, entrada, entrada.Capitulo, entrada.Titulo);
                var nueva = _memoria.Secciones.Select(s => s.Fuente?.Archivo).FirstOrDefault(a => a is not null && !antes.Contains(a));
                return nueva is null ? CopiaDeTrabajo(entrada) : ArchivoMemoria.Absoluta(CarpetaMemoria, nueva);
            }

            Directory.CreateDirectory(CarpetaHojasSueltas);
            var nombre = Path.GetFileNameWithoutExtension(entrada.Archivo);
            var ext = Path.GetExtension(entrada.Archivo);
            var destino = Path.Combine(CarpetaHojasSueltas, nombre + ext);

            for (var n = 2; File.Exists(destino); n++)
            {
                destino = Path.Combine(CarpetaHojasSueltas, $"{nombre} ({n}){ext}");
            }

            File.Copy(plantilla, destino);
            File.SetAttributes(destino, File.GetAttributes(destino) & ~FileAttributes.ReadOnly);
            return destino;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo copiar la hoja:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }

    private void AbrirHojaEnExcel(string ruta)
    {
        // Lo calculado en CadLink va al archivo antes de que Excel lo abra.
        GuardarCalculoAhora(ruta);

        try
        {
            ExcelEnVivo.Abrir(ruta);
            HojaEstadoText.Text = $"Calculando en Excel: {ruta}. Lo que escribas ahí se ve aquí en uno o dos segundos." +
                                  (_memoria is null ? " (Sin memoria abierta: la copia está en Documentos\\CadLink.)" : " La hoja ya está en la memoria.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            HojaEstadoText.Text = "No se pudo abrir Excel: " + ex.Message;
        }

        // Si la copia se agrego a la memoria, el libro se pone en verde.
        RefrescarListaHojas();
        LlenarPestanasDeHoja();
    }

    private void OnHojaExportar(object sender, RoutedEventArgs e)
    {
        var ruta = _hojaRuta;

        if (ruta is null || !File.Exists(ruta))
        {
            HojaEstadoText.Text = "Todavía no hay copia de trabajo de esta hoja: pulsa «Calcular en Excel».";
            return;
        }

        // Lo capturado en el Excel de dentro de CadLink (o calculado en CadLink) se guarda antes
        // de copiar: el libro sale con el formato con que lo subio la empresa y los datos de ahora.
        if (_excelIntegrado is not null)
        {
            ExcelMotor.Guardar(ruta);
        }

        GuardarCalculoAhora(ruta);

        ExcelEnVivo.Leer(new[] { new PedidoEnVivo(ruta, string.Empty, new RangoCeldas(1, 1, 1, 1)) }, out _, out var sinGuardar);

        if (sinGuardar.Count > 0
            && MessageBox.Show(this, "El libro tiene cambios sin guardar en Excel. La copia lleva lo último que se guardó.\n¿Continuar? (Mejor: guarda en Excel con Ctrl+G.)",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "Exportar la hoja de cálculo a Excel",
            FileName = Path.GetFileName(ruta),
            Filter = Path.GetExtension(ruta).Equals(".xlsm", StringComparison.OrdinalIgnoreCase)
                ? "Libro de Excel con macros (*.xlsm)|*.xlsm"
                : "Libro de Excel (*.xlsx)|*.xlsx",
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            using (var de = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var a = new FileStream(dlg.FileName, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                de.CopyTo(a);
            }

            HojaEstadoText.Text = "Exportado: " + dlg.FileName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo exportar:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Cada vuelta del reloj de Excel en vivo, mientras se mira esta pestaña.</summary>
    private void RevisarHojaEnVivo()
    {
        if (!ReferenceEquals(Sheets.SelectedItem, HojasTab) || WindowState == WindowState.Minimized || LibroMostrado() is null)
        {
            return;
        }

        _ = PintarHojaAsync();
    }

    /// <summary>Los dibujos ya hechos de la ultima hoja (no cambian al escribir en las celdas).</summary>
    private string _dibujosFirma = string.Empty;
    private List<(ImagenDeHoja Dibujo, string Src)> _dibujos = new();

    /// <summary>
    /// Las imagenes y dibujos de Excel de la hoja, para verla como en Excel: las imagenes salen
    /// del libro; las formas (cuadros de texto con formulas, croquis) las dibuja Excel. Las que
    /// Excel no dibuja (no hay Excel en la PC, o no la dio) las dibuja CadLink en SVG
    /// (CadLink.Memorias.Excel.DibujosDeHoja), en el lugar de su ancla, con los textos ligados que
    /// guardo el libro. Se rehacen solo si cambia el libro guardado o la hoja.
    /// </summary>
    private List<(ImagenDeHoja Dibujo, string Src)> DibujosDeHoja(string ruta, string nombreHoja, FileInfo fi)
    {
        var firma = $"{ruta}|{nombreHoja}|{fi.LastWriteTimeUtc.Ticks}|{fi.Length}";

        if (firma == _dibujosFirma)
        {
            return _dibujos;
        }

        var res = new List<(ImagenDeHoja, string)>();

        try
        {
            if (ImagenesDeHoja.Leer(ruta).TryGetValue(nombreHoja, out var lista))
            {
                var formas = lista.Where(d => d.EsForma).Select(d => d.Nombre).ToHashSet(StringComparer.Ordinal);
                var deExcel = formas.Count > 0 && ExcelMotor.HayExcel
                    ? ExcelMotor.ImagenesDeFormas(ruta, nombreHoja, formas)
                    : new Dictionary<string, byte[]>();

                // Lo que Excel no dio, de CadLink: una por ancla, en el orden del dibujo (si dos formas se
                // llaman igual, la primera toma la primera).
                var libro = formas.Any(f => !deExcel.ContainsKey(f)) ? _armadorHojas.Libro(ruta, out _) : null;
                var propios = libro is null
                    ? new List<(ImagenDeHoja Dibujo, string Src)>()
                    : global::CadLink.Memorias.Excel.DibujosDeHoja.ParaLaVista(libro, nombreHoja);

                foreach (var d in lista)
                {
                    if (d.Contenido is { } bytes && d.Tipo is { } tipo)
                    {
                        res.Add((d, $"data:{tipo};base64,{Convert.ToBase64String(bytes)}"));
                    }
                    else if (deExcel.TryGetValue(d.Nombre, out var png))
                    {
                        res.Add((d, "data:image/png;base64," + Convert.ToBase64String(png)));
                    }
                    else
                    {
                        var i = propios.FindIndex(p => p.Dibujo.Nombre == d.Nombre);

                        if (i >= 0)
                        {
                            res.Add(propios[i]);
                            propios.RemoveAt(i);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return _dibujos;
        }

        _dibujosFirma = firma;
        _dibujos = res;
        return res;
    }

    private async Task PintarHojaAsync()
    {
        var ruta = LibroMostrado();

        if (_pintandoHoja || ruta is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string nombreHoja)
        {
            return;
        }

        _pintandoHoja = true;

        try
        {
            // Como app (como MDOC Viento): MainWindow.CalculoCadLink.cs. Un libro que CadLink no
            // pudo leer se ve como hoja.
            if (_modoApp && await PintarAppAsync(ruta, nombreHoja))
            {
                return;
            }

            // Se vuelve a pedir el libro: si se guardo en Excel, la cache lo relee.
            var libro = _armadorHojas.Libro(ruta, out var error);
            var hoja = libro?.Hoja(nombreHoja);

            if (libro is null || hoja is null)
            {
                HojaEstadoText.Text = error ?? $"El libro no tiene la hoja «{nombreHoja}».";
                return;
            }

            // Todo lo que se imprime, y hasta donde llegan los botones y los dibujos.
            List<BotonMacro>? botonesVista = null;

            try
            {
                BotonesMacro.Leer(ruta).TryGetValue(hoja.Nombre, out botonesVista);
            }
            catch (IOException)
            {
            }

            var rango = TablaDeHoja.RangoDeVista(libro, hoja, botonesVista, DibujosDeHoja(ruta, hoja.Nombre, new FileInfo(ruta)).Select(d => d.Dibujo))
                        ?? default;
            var vivos = (IReadOnlyDictionary<(int Fila, int Columna), object?>?)null;

            var calculadoEnCadLink = false;

            if (rango != default && _hojaRuta is not null)
            {
                // Lo que se escribio en CadLink y aun no se guarda: los valores los da su calculo.
                if (TieneCalculoSinGuardar(ruta) && await ValoresDeCadLinkAsync(ruta, hoja.Nombre, rango) is { } calculados)
                {
                    vivos = calculados;
                    calculadoEnCadLink = true;
                }
                else
                {
                    var pedido = new PedidoEnVivo(ruta, hoja.Nombre, rango);
                    var leidos = ExcelEnVivo.Leer(new[] { pedido }, out _, out _);
                    leidos.TryGetValue(ArmadorMemoria.ClaveVivo(ruta, hoja.Nombre, rango), out vivos);
                }
            }

            var fi = new FileInfo(ruta);
            var firma = $"{nombreHoja}|{fi.LastWriteTimeUtc.Ticks}|{fi.Length}|" +
                        Firma(vivos is null ? null : new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>> { ["v"] = vivos });

            if (firma == _hojaFirma)
            {
                return;
            }

            _hojaFirma = firma;
            var oscuro = Tema.Oscuro;
            var titulo = $"{Path.GetFileName(ruta)} — {hoja.Nombre}";
            var destino = Path.Combine(Path.GetDirectoryName(RutaVista())!, "hoja.html");
            var dibujos = DibujosDeHoja(ruta, hoja.Nombre, fi);

            await Task.Run(() =>
            {
                List<BotonMacro>? botones = null;

                try
                {
                    BotonesMacro.Leer(ruta).TryGetValue(hoja.Nombre, out botones);
                }
                catch (IOException)
                {
                }

                var tabla = rango == default ? null : TablaDeHoja.Extraer(libro, hoja, rango, vivos);
                var aviso = tabla is { FormulasSinValor: > 0 } && vivos is null
                    ? "Esta hoja no trae resultados guardados: escribe cualquier dato (o pulsa «Calcular en Excel») y Excel los calcula."
                    : null;
                File.WriteAllText(destino, GeneradorHtml.Hoja(tabla, titulo, aviso, oscuro, editable: true, botones: botones, dibujos: dibujos), new UTF8Encoding(false));
            });

            if (await AsegurarVistaHojaAsync() && _vistaHoja?.CoreWebView2 is { } core)
            {
                try
                {
                    var pos = (await core.ExecuteScriptAsync("window.scrollX + ',' + window.scrollY")).Trim('"');
                    _hojaScroll = System.Text.RegularExpressions.Regex.IsMatch(pos, @"^[0-9.]+,[0-9.]+$") ? pos : "0,0";
                }
                catch (InvalidOperationException)
                {
                    _hojaScroll = "0,0";
                }

                core.Navigate(new Uri(destino).AbsoluteUri + "?v=" + (++_vueltaVista).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (vivos is not null && !calculadoEnCadLink)
            {
                HojaEstadoText.Text = $"● En vivo con Excel: {Path.GetFileName(ruta)} · hoja «{hoja.Nombre}».";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException)
        {
            HojaEstadoText.Text = "No se pudo mostrar la hoja: " + ex.Message;
        }
        finally
        {
            _pintandoHoja = false;
        }
    }

    private async Task<bool> AsegurarVistaHojaAsync()
    {
        if (_vistaHoja?.CoreWebView2 is not null)
        {
            return true;
        }

        if (_hojaSinWebView)
        {
            return false;
        }

        try
        {
            var wv = new WebView2();

            if (_excelIntegrado is null)
            {
                HojaVistaHost.Child = wv;
            }
            await wv.EnsureCoreWebView2Async(await EntornoWebAsync());
            wv.CoreWebView2.Settings.AreDevToolsEnabled = false;
            wv.CoreWebView2.Settings.IsStatusBarEnabled = false;

            // Al recargar se vuelve a donde se estaba: si no, la hoja brincaria al inicio cada
            // vez que Excel cambia un numero.
            wv.CoreWebView2.NavigationCompleted += async (_, _) =>
            {
                try
                {
                    await wv.CoreWebView2.ExecuteScriptAsync($"window.scrollTo({_hojaScroll})");
                }
                catch (InvalidOperationException)
                {
                }
            };
            // Lo que se escribe en una celda de la hoja llega aqui y se manda a Excel.
            wv.CoreWebView2.WebMessageReceived += OnHojaCeldaEditada;
            _vistaHoja = wv;
            return true;
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _hojaSinWebView = true;
            HojaVistaHost.Child = new TextBlock
            {
                Margin = new Thickness(20),
                TextWrapping = TextWrapping.Wrap,
                Text = "Para ver la hoja aquí hace falta el «Microsoft Edge WebView2 Runtime» (viene con Windows 10 y 11). " +
                       "Mientras tanto se calcula igual en Excel con «Calcular en Excel».",
            };
            return false;
        }
    }
}
