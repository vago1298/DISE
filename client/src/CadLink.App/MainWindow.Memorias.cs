using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace CadLink.App;

/// <summary>Un renglon de la lista de capitulos: el numero, el titulo y como se ve.</summary>
public sealed class SeccionVista
{
    public SeccionVista(SeccionMemoria seccion, string texto, int nivel, bool sale)
    {
        Seccion = seccion;
        Texto = texto;
        Sangria = new Thickness((Math.Clamp(nivel, 1, 3) - 1) * 14, 1, 0, 1);
        Peso = nivel <= 1 ? FontWeights.SemiBold : FontWeights.Normal;
        Opacidad = sale ? 1.0 : 0.45;
    }

    public SeccionMemoria Seccion { get; }
    public string Texto { get; }
    public Thickness Sangria { get; }
    public FontWeight Peso { get; }
    public double Opacidad { get; }
}

/// <summary>Una hoja del libro de la seccion, con su casilla y su rango.</summary>
public sealed class HojaElegible : INotifyPropertyChanged
{
    private bool _incluida;
    private string _rango = string.Empty;

    public HojaElegible(string nombre, bool oculta, bool incluida, string? rango)
    {
        Nombre = nombre;
        Etiqueta = oculta ? nombre + "  (oculta)" : nombre;
        _incluida = incluida;
        _rango = rango ?? string.Empty;
    }

    public string Nombre { get; }

    public string Etiqueta { get; }

    public bool Incluida
    {
        get => _incluida;
        set
        {
            if (_incluida != value)
            {
                _incluida = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Incluida)));
            }
        }
    }

    public string Rango
    {
        get => _rango;
        set
        {
            if (_rango != value)
            {
                _rango = value ?? string.Empty;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Rango)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// La pestaña «Memorias de cálculo»: arma la memoria con las hojas de calculo de la empresa,
/// la muestra en vivo y la exporta a Word y a Excel.
/// </summary>
/// <remarks>
/// <para>
/// Todo lo que no es ventana vive en CadLink.Memorias (se prueba en Linux con
/// tools/prueba-memorias). Aqui solo se edita el proyecto, se vigila la carpeta y Excel, y se
/// pinta la vista previa en un WebView2.
/// </para>
/// <para>
/// «Tiempo real» son dos caminos: (1) cada 1.5 s se le piden a Excel abierto, por COM, los
/// valores de las hojas de la memoria (ExcelEnVivo), asi la vista sigue a lo que se teclea sin
/// guardar; (2) un FileSystemWatcher sobre la carpeta de la memoria ve cuando un libro se guarda
/// o cuando MDOC Viento deja un reporte nuevo, y lo vuelve a leer.
/// </para>
/// <para>
/// La vista previa y el Word se arman en segundo plano con una COPIA del proyecto
/// (ArchivoMemoria.Copiar), para que la ventana siga editando mientras tanto.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private ProyectoMemoria? _memoria;
    private string? _rutaMemoria;
    private ArmadorMemoria? _armador;
    private SeccionMemoria? _seccionActual;
    private bool _cargandoMemoria;
    private readonly ObservableCollection<HojaElegible> _hojasElegibles = new();

    private DispatcherTimer? _timerVista;
    private DispatcherTimer? _timerVivo;
    private DispatcherTimer? _timerGuardar;
    private FileSystemWatcher? _vigiaMemoria;

    private WebView2? _vistaMemoria;
    private bool _vistaSinWebView;
    private bool _renderEnCurso;
    private bool _renderPendiente;

    // ---------------------------------------------------------------- que la vista previa no se quede en bucle
    //
    // «Cuando actualizo la memoria en tiempo real porque modifiqué el espectro, se queda actualizando y nunca termina, se queda en
    // bucle y no me deja detenerlo» (el usuario, ronda 20). Habia dos vueltas sin fin: (1) con imagenes de Excel pendientes (el libro
    // con calculo sin guardar, o valores que cambian) la vista se rehacia entera cada 450 ms sin limite; (2) las imagenes que hace
    // CadLink se guardan en la carpeta de la memoria (imagenes\.calculos, con su temporal .tmp.png y el borrado de la vieja), y el
    // vigilante de la carpeta las tomaba como cambios del usuario y volvia a rehacer la vista. Ahora: lo de CadLink no cuenta como
    // cambio; los pendientes se reintentan con espera y hasta un tope (despues, «se hacen al exportar el Word»); si un libro cambia
    // solo una y otra vez se deja de seguirlo un rato; y «Detener» para la vista previa hasta que el usuario cambie algo o la reanude.

    /// <summary>Reintentos seguidos por imagenes pendientes (se reinicia cuando ya no falta ninguna o cambia algo del usuario).</summary>
    private int _reintentosDeImagenes;

    /// <summary>Tope de reintentos por imagenes pendientes: unos 40 s con la espera de abajo.</summary>
    private const int TopeDeReintentos = 12;

    /// <summary>Espera entre reintentos por imagenes pendientes (no 450 ms: deja trabajar a la ventana).</summary>
    private static readonly TimeSpan EsperaDeReintento = TimeSpan.FromSeconds(3);

    /// <summary>La vista previa detenida con «Detener»: no se rehace sola hasta un cambio del usuario o «Reanudar».</summary>
    private bool _vistaDetenida;

    /// <summary>Cuando cambio cada libro por ultima vez sin que lo cambiara CadLink (para ver si cambia solo, en bucle).</summary>
    private readonly Dictionary<string, List<DateTime>> _cambiosDeLibro = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Libros que cambian solos una y otra vez: no se siguen hasta esta hora.</summary>
    private readonly Dictionary<string, DateTime> _libroEnPausa = new(StringComparer.OrdinalIgnoreCase);

    private DispatcherTimer? _timerReintento;

    /// <summary>Un reintento de la vista previa despues de la espera (uno a la vez).</summary>
    private void ProgramarReintento()
    {
        if (_timerReintento is null)
        {
            var timer = new DispatcherTimer { Interval = EsperaDeReintento };
            _timerReintento = timer;
            timer.Tick += (_, _) =>
            {
                timer.Stop();

                if (!_vistaDetenida)
                {
                    ProgramarVista(delUsuario: false);
                }
            };
        }

        _timerReintento.Stop();
        _timerReintento.Start();
    }

    /// <summary>Lo que se muestra del boton «Detener» / «Reanudar»: mientras se rehace, o detenida.</summary>
    private void MostrarDetener()
    {
        if (MemoriaDetenerButton is null)
        {
            return;
        }

        var rehaciendo = _renderEnCurso || _renderPendiente || _timerReintento?.IsEnabled == true || _timerVista?.IsEnabled == true;
        MemoriaDetenerButton.Visibility = _vistaDetenida || rehaciendo ? Visibility.Visible : Visibility.Collapsed;
        MemoriaDetenerButton.Content = _vistaDetenida ? "Reanudar" : "Detener";
        MemoriaDetenerButton.ToolTip = _vistaDetenida
            ? "La vista previa está detenida: pulsa para rehacerla con lo de ahora."
            : "Detiene la actualización de la vista previa (la memoria y tus libros no cambian). Se reanuda al cambiar algo o con «Reanudar».";
    }

    private void OnMemoriaDetener(object sender, RoutedEventArgs e)
    {
        if (_vistaDetenida)
        {
            _vistaDetenida = false;
            _reintentosDeImagenes = 0;
            _libroEnPausa.Clear();
            ProgramarVista();
            Estado("Vista previa reanudada.");
        }
        else
        {
            _vistaDetenida = true;
            _renderPendiente = false;
            _timerVista?.Stop();
            _timerReintento?.Stop();
            Estado("Vista previa detenida: se reanuda al cambiar algo de la memoria o con «Reanudar». Exportar a Word o PDF sigue funcionando.");
        }

        MostrarDetener();
    }

    /// <summary>
    /// ¿Es un archivo que escribe CadLink mismo en la carpeta de la memoria (las imagenes de Excel de imagenes\.calculos, sus
    /// temporales, la vista previa)? Esos no son cambios del usuario: rehacer la vista por ellos la dejaba en bucle.
    /// </summary>
    private bool EsArchivoDeCadLink(string ruta)
    {
        var nombre = Path.GetFileName(ruta);

        if (nombre.Contains(".tmp", StringComparison.OrdinalIgnoreCase) || ImagenVectorial.EsDeCache(nombre))
        {
            return true;
        }

        try
        {
            var cache = Path.GetFullPath(Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaImagenes, ".calculos"));
            return Path.GetFullPath(ruta).StartsWith(cache, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>
    /// Un libro que cambia solo una y otra vez (mas de 5 veces en 30 s, sin que lo guarde CadLink: el Excel escondido de las imagenes
    /// que lo guarda al soltarlo, una formula volatil...): se deja de seguir 60 s, en lugar de rehacer la vista sin fin. True si se pausa.
    /// </summary>
    private bool CambiaSolo(string ruta)
    {
        var ahora = DateTime.Now;

        if (_libroEnPausa.TryGetValue(ruta, out var hasta))
        {
            if (ahora < hasta)
            {
                return true;
            }

            _libroEnPausa.Remove(ruta);
        }

        if (!_cambiosDeLibro.TryGetValue(ruta, out var veces))
        {
            _cambiosDeLibro[ruta] = veces = new List<DateTime>();
        }

        veces.RemoveAll(t => ahora - t > TimeSpan.FromSeconds(30));
        veces.Add(ahora);

        if (veces.Count <= 5)
        {
            return false;
        }

        veces.Clear();
        _libroEnPausa[ruta] = ahora.AddSeconds(60);
        Estado($"«{Path.GetFileName(ruta)}» cambia solo una y otra vez: la vista previa deja de seguirlo un minuto para no quedarse en bucle. " +
               "Guarda el libro o pulsa «Reanudar» para verlo al día.");
        return true;
    }
    private int _vueltaVista;
    private double _scrollPendiente;
    private string? _irASeccion;

    private Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? _ultimosVivos;
    private string _firmaVivos = string.Empty;
    private double? _anchoUtilPt;
    private IReadOnlyList<EncabezadoFormato?>? _encabezados;

    private static CoreWebView2Environment? _entornoWeb;

    private string CarpetaMemoria => Path.GetDirectoryName(_rutaMemoria!)!;

    private static string CarpetaPlantillas => Path.Combine(AppContext.BaseDirectory, "Plantillas");

    /// <summary>Se llama una vez desde el constructor.</summary>
    private void IniciarMemoriasYViento()
    {
        foreach (var h in CatalogoMemoria.Hojas)
        {
            var cap = CatalogoMemoria.CapituloDe(h.Capitulo);
            MemoriaCatalogoCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{h.Titulo}  (cap. {cap?.Orden})",
                ToolTip = h.Descripcion + (h.Archivo.Length > 0 ? $"\n{h.Archivo}" : "\nSe genera en la pestaña Viento (CFE 2020)"),
                Tag = h,
            });
        }

        MemoriaCatalogoCombo.SelectedIndex = 0;
        IniciarHojas();
        MemHojasList.ItemsSource = _hojasElegibles;

        _timerVista = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _timerVista.Tick += async (_, _) =>
        {
            _timerVista.Stop();
            await PintarVistaAsync();
        };

        _timerGuardar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _timerGuardar.Tick += (_, _) =>
        {
            _timerGuardar.Stop();
            GuardarMemoria(silencioso: true);
        };

        _timerVivo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _timerVivo.Tick += (_, _) =>
        {
            RevisarExcelEnVivo();
            RevisarHojaEnVivo();
        };
        _timerVivo.Start();

        // SelectionChanged sube desde las listas y combos de adentro de las pestañas: solo
        // cuenta el del propio TabControl.
        Sheets.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.OriginalSource, Sheets))
            {
                return;
            }

            // Excel integrado: fuera de su pestaña se guarda y se esconde; al volver, regresa.
            if (!ReferenceEquals(Sheets.SelectedItem, HojasTab) && _excelIntegrado is not null)
            {
                QuitarExcelIntegrado(recordar: true);
            }

            if (ReferenceEquals(Sheets.SelectedItem, VientoTab))
            {
                _ = IniciarVientoAsync();
            }
            else if (ReferenceEquals(Sheets.SelectedItem, MemoriasTab) && _memoria is not null)
            {
                ProgramarVista();
            }
            else if (ReferenceEquals(Sheets.SelectedItem, HojasTab))
            {
                // Lo que esta en la memoria abierta, en verde.
                RefrescarListaHojas();

                if (_hojaEntrada is null)
                {
                    return;
                }

                // La copia de trabajo depende de la memoria abierta: se vuelve a buscar.
                _hojaRuta = _hojaFija ?? CopiaDeTrabajo(_hojaEntrada);
                LlenarPestanasDeHoja();
            }
        };

        Closed += (_, _) =>
        {
            if (_timerGuardar.IsEnabled)
            {
                GuardarMemoria(silencioso: true);
            }

            _timerVivo.Stop();
            _vigiaMemoria?.Dispose();
            DetenerViento();
        };
    }

    // ==================================================================
    //  CREAR, ABRIR, GUARDAR
    // ==================================================================

    private void OnMemoriaNueva(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Nueva memoria de cálculo: elige dónde y con qué nombre",
            Filter = "Memoria de cálculo (*.memoria.json)|*.memoria.json",
            FileName = "Memoria de cálculo",
            AddExtension = false,
            OverwritePrompt = true,
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        var nombre = NombreSinExtension(dlg.FileName);
        var carpeta = Path.GetDirectoryName(dlg.FileName)!;

        // La memoria es una carpeta con sus libros, imagenes y el reporte de viento: si la
        // carpeta elegida ya tiene cosas, se le hace una propia adentro.
        var vacia = !Directory.Exists(carpeta) || !Directory.EnumerateFileSystemEntries(carpeta).Any();

        if (!vacia && !string.Equals(Path.GetFileName(carpeta), nombre, StringComparison.OrdinalIgnoreCase))
        {
            carpeta = Path.Combine(carpeta, nombre);
        }

        Directory.CreateDirectory(carpeta);
        var ruta = Path.Combine(carpeta, nombre + ArchivoMemoria.Extension);

        var p = EditorMemoria.Nueva(new DatosMemoria
        {
            // «Memoria de cálculo» es el nombre que trae el cuadro de guardar, no el del proyecto.
            Proyecto = nombre.StartsWith("memoria de c", StringComparison.OrdinalIgnoreCase) ? string.Empty : nombre.ToUpperInvariant(),
        });
        PonerIngeniero(p.Datos);

        try
        {
            ArchivoMemoria.Guardar(p, ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo crear la memoria:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        CargarMemoria(p, ruta);
        Estado($"Memoria creada en {carpeta}. Agrega las hojas de cálculo con «Agregar hoja».");
    }

    private static string NombreSinExtension(string ruta)
    {
        var n = Path.GetFileName(ruta);

        if (n.EndsWith(ArchivoMemoria.Extension, StringComparison.OrdinalIgnoreCase))
        {
            n = n[..^ArchivoMemoria.Extension.Length];
        }
        else if (n.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            n = n[..^5];
        }

        return n.Trim().Length == 0 ? "Memoria de cálculo" : n.Trim();
    }

    private void OnMemoriaAbrir(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Abrir memoria de cálculo",
            Filter = "Memoria de cálculo (*.memoria.json)|*.memoria.json|Todos los archivos|*.*",
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            CargarMemoria(ArchivoMemoria.Leer(dlg.FileName), dlg.FileName);
            Estado("Memoria abierta: " + dlg.FileName);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo abrir la memoria:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnMemoriaGuardar(object sender, RoutedEventArgs e)
    {
        if (_memoria is null)
        {
            Estado("Primero crea o abre una memoria.");
            return;
        }

        GuardarMemoria(silencioso: false);
    }

    private void GuardarMemoria(bool silencioso)
    {
        _timerGuardar?.Stop();

        if (_memoria is null || _rutaMemoria is null)
        {
            return;
        }

        try
        {
            ArchivoMemoria.Guardar(_memoria, _rutaMemoria);
            Estado($"Guardado {DateTime.Now:HH:mm:ss}" + (silencioso ? string.Empty : " · " + _rutaMemoria));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Estado("No se pudo guardar: " + ex.Message);
        }
    }

    private void CargarMemoria(ProyectoMemoria p, string ruta)
    {
        if (_memoria is not null && _timerGuardar?.IsEnabled == true)
        {
            GuardarMemoria(silencioso: true);
        }

        _memoria = p;
        _rutaMemoria = Path.GetFullPath(ruta);
        // Con la carpeta de los libros de la empresa, la memoria deja fuera las secciones con los datos de ejemplo.
        _armador = new ArmadorMemoria(CarpetaMemoria) { CarpetaPlantillas = Path.Combine(CarpetaPlantillas, "Hojas") };
        _seccionActual = null;
        _ultimosVivos = null;
        _firmaVivos = string.Empty;
        _anchoUtilPt = null;
        _encabezados = null;

        foreach (var sub in new[] { ArchivoMemoria.CarpetaHojas, ArchivoMemoria.CarpetaViento, ArchivoMemoria.CarpetaImagenes })
        {
            Directory.CreateDirectory(Path.Combine(CarpetaMemoria, sub));
        }

        EditorMemoria.QuitarTextosAutomaticos(p);
        EditorMemoria.QuitarLugaresVacios(p);

        // Las memorias de antes guardaban el nombre generico del programa como empresa.
        if (string.IsNullOrWhiteSpace(p.Datos.Empresa) || p.Datos.Empresa == "MiEmpresa")
        {
            p.Datos.Empresa = RotulosEmpresa.EmpresaModelo;
        }

        _cargandoMemoria = true;

        try
        {
            var d = p.Datos;
            MemProyectoBox.Text = d.Proyecto;
            MemUbicacionBox.Text = d.Ubicacion;
            MemPropietarioBox.Text = d.Propietario;
            MemSolicitanteBox.Text = d.Solicitante;
            MemCalculoBox.Text = d.Calculo;
            MemCargoBox.Text = d.Cargo;
            MemCedulaBox.Text = d.Cedula;
            MemFechaBox.Text = d.Fecha;
            MemCiudadBox.Text = d.Ciudad;
            MemEmpresaBox.Text = d.Empresa;
            MemIngenieroBox.Text = d.Ingeniero;
            MemProfesionBox.Text = d.Profesion;
            MemDireccionBox.Text = d.Direccion.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            MemTelefonoBox.Text = d.Telefono;
            MemAreaBox.Text = d.AreaConstruccion;
            MemAlturaBox.Text = d.AlturaEdificio;
            MemLongXBox.Text = d.LongitudX;
            MemLongYBox.Text = d.LongitudY;
            MemCapacidadBox.Text = d.CapacidadSuelo;
            MemZonaBox.Text = d.ZonaSismica;
            MemSueloBox.Text = d.TipoSuelo;
            MemGrupoBox.Text = d.Clasificacion;
            MemQBox.Text = d.Q;
            MemPortadaText.Text = string.IsNullOrWhiteSpace(d.ImagenPortada) ? "sin imagen" : Path.GetFileName(d.ImagenPortada);
        }
        finally
        {
            _cargandoMemoria = false;
        }

        VigilarCarpeta();
        RefrescarLista();

        if (p.Secciones.Count > 0)
        {
            MemoriaSeccionesList.SelectedIndex = 0;
        }

        SincronizarSeccionesDeLaMemoria();

        // Si MDOC Viento ya esta corriendo, que guarde en la carpeta de esta memoria.
        _ = ActualizarCarpetaVientoAsync();

        // Un reporte de viento que se genero con la memoria cerrada entra ahora.
        foreach (var x in Directory.GetFiles(Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaViento), "*.xlsx"))
        {
            AsegurarSeccionViento(x);
        }

        ProgramarVista();
    }

    private void MarcarCambio(bool refrescarLista = false)
    {
        if (_memoria is null)
        {
            return;
        }

        if (refrescarLista)
        {
            RefrescarLista();
        }

        _timerGuardar?.Stop();
        _timerGuardar?.Start();
        ProgramarVista();
    }

    private void Estado(string texto) => MemoriaEstadoText.Text = texto;

    // ==================================================================
    //  DATOS DEL PROYECTO
    // ==================================================================

    private void OnMemoriaDatoCambiado(object sender, RoutedEventArgs e)
    {
        if (_cargandoMemoria || _memoria is null)
        {
            return;
        }

        var d = _memoria.Datos;
        d.Proyecto = MemProyectoBox.Text;
        d.Ubicacion = MemUbicacionBox.Text;
        d.Propietario = MemPropietarioBox.Text;
        d.Solicitante = MemSolicitanteBox.Text;
        d.Calculo = MemCalculoBox.Text;
        d.Cargo = MemCargoBox.Text;
        d.Cedula = MemCedulaBox.Text;
        d.Fecha = MemFechaBox.Text;
        d.Ciudad = MemCiudadBox.Text;
        d.Empresa = MemEmpresaBox.Text;
        d.Ingeniero = MemIngenieroBox.Text;
        d.Profesion = MemProfesionBox.Text;
        d.Direccion = MemDireccionBox.Text.Replace("\r\n", "\n");
        d.Telefono = MemTelefonoBox.Text;
        d.AreaConstruccion = MemAreaBox.Text;
        d.AlturaEdificio = MemAlturaBox.Text;
        d.LongitudX = MemLongXBox.Text;
        d.LongitudY = MemLongYBox.Text;
        d.CapacidadSuelo = MemCapacidadBox.Text;
        d.ZonaSismica = MemZonaBox.Text;
        d.TipoSuelo = MemSueloBox.Text;
        d.Clasificacion = MemGrupoBox.Text;
        d.Q = MemQBox.Text;

        // Lo del ingeniero se recuerda para la siguiente memoria.
        if (sender is FrameworkElement { Name: "MemCalculoBox" or "MemCargoBox" or "MemCedulaBox" or "MemIngenieroBox" or "MemProfesionBox"
                or "MemEmpresaBox" or "MemDireccionBox" or "MemTelefonoBox" or "MemCiudadBox" })
        {
            GuardarIngeniero(d);
        }

        MarcarCambio();
    }

    /// <summary>Los datos del ingeniero y la empresa, recordados entre memorias.</summary>
    private sealed class DatosIngeniero
    {
        public string Calculo { get; set; } = string.Empty;
        public string Cargo { get; set; } = "ESTRUCTURISTA";
        public string Cedula { get; set; } = string.Empty;
        public string Ingeniero { get; set; } = RotulosEmpresa.IngenieroModelo;
        public string Profesion { get; set; } = RotulosEmpresa.ProfesionModelo;
        public string Empresa { get; set; } = RotulosEmpresa.EmpresaModelo;
        public string Direccion { get; set; } = RotulosEmpresa.DireccionModelo;
        public string Telefono { get; set; } = RotulosEmpresa.TelefonoModelo;
        public string Ciudad { get; set; } = string.Empty;
    }

    private static string RutaIngeniero =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "memorias-ingeniero.json");

    private static void GuardarIngeniero(DatosMemoria d)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RutaIngeniero)!);
            var x = new DatosIngeniero
            {
                Calculo = d.Calculo, Cargo = d.Cargo, Cedula = d.Cedula, Ingeniero = d.Ingeniero, Profesion = d.Profesion,
                Empresa = d.Empresa, Direccion = d.Direccion, Telefono = d.Telefono, Ciudad = d.Ciudad,
            };
            File.WriteAllText(RutaIngeniero, System.Text.Json.JsonSerializer.Serialize(x, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No recordarlo no impide trabajar.
        }
    }

    /// <summary>Pone en una memoria nueva los datos del ultimo ingeniero que se usaron.</summary>
    private static void PonerIngeniero(DatosMemoria d)
    {
        DatosIngeniero? x = null;

        try
        {
            if (File.Exists(RutaIngeniero))
            {
                x = System.Text.Json.JsonSerializer.Deserialize<DatosIngeniero>(File.ReadAllText(RutaIngeniero));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
        }

        if (x is null)
        {
            return;
        }

        d.Calculo = x.Calculo;
        d.Cargo = x.Cargo;
        d.Cedula = x.Cedula;
        d.Ingeniero = x.Ingeniero;
        d.Profesion = x.Profesion;
        d.Empresa = x.Empresa;
        d.Direccion = x.Direccion;
        d.Telefono = x.Telefono;
        d.Ciudad = x.Ciudad;
    }

    // ==================================================================
    //  LISTA DE CAPITULOS Y SECCIONES
    // ==================================================================

    private void RefrescarLista()
    {
        if (_memoria is null)
        {
            MemoriaSeccionesList.ItemsSource = null;
            return;
        }

        var numeros = NumerosDeLaMemoria();

        // Las copias de un mismo libro (dos trabes) salen en una sola seccion: cada una con su subtitulo.
        var subtitulos = _armador?.Subtitulos(_memoria) ?? new Dictionary<SeccionMemoria, string>();
        var lista = _memoria.Secciones.Select(s =>
        {
            var sale = numeros.TryGetValue(s, out var n);
            var titulo = string.IsNullOrWhiteSpace(s.Titulo) ? "(sin título)" : s.Titulo;

            if (subtitulos.TryGetValue(s, out var sub))
            {
                titulo += " · " + sub;
            }
            // Una seccion que no sale porque su libro tiene los datos de ejemplo de la plantilla lo dice.
            var deEjemplo = !sale && _armador?.EsDeEjemplo(s) == true ? "  (datos de ejemplo)" : string.Empty;
            return new SeccionVista(s, sale ? $"{n}{(s.Nivel <= 1 ? "." : string.Empty)}  {titulo}" : $"—  {titulo}{deEjemplo}", s.Nivel, sale);
        }).ToList();

        _cargandoMemoria = true;

        try
        {
            MemoriaSeccionesList.ItemsSource = lista;
            MemoriaSeccionesList.SelectedItem = lista.FirstOrDefault(v => ReferenceEquals(v.Seccion, _seccionActual));
        }
        finally
        {
            _cargandoMemoria = false;
        }
    }

    private void OnMemoriaSeccionElegida(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoMemoria)
        {
            return;
        }

        _seccionActual = (MemoriaSeccionesList.SelectedItem as SeccionVista)?.Seccion;
        MostrarSeccion();

        // La vista previa salta a la seccion elegida.
        if (_seccionActual is not null)
        {
            _irASeccion = _seccionActual.Id;
            _ = SaltarASeccionAsync(_seccionActual.Id);
        }
    }

    private void MostrarSeccion()
    {
        var s = _seccionActual;
        MemoriaEditorPanel.IsEnabled = s is not null;

        foreach (var h in _hojasElegibles)
        {
            h.PropertyChanged -= OnHojaElegibleCambiada;
        }

        _hojasElegibles.Clear();
        _cargandoMemoria = true;

        try
        {
            MemTituloBox.Text = s?.Titulo ?? string.Empty;
            MemSeccionTitulo.Text = s is null
                ? "Elige un capítulo o sección de la lista"
                : (_memoria is not null && NumerosDeLaMemoria().TryGetValue(s, out var num) ? num + (s.Nivel <= 1 ? ". " : " ") : "(no sale) ") + s.Titulo;
            MemNivelCombo.SelectedIndex = s is null ? -1 : Math.Clamp(s.Nivel, 1, 3) - 1;
            MemApareceCombo.SelectedIndex = s is null ? -1 : !s.Incluir ? 2 : s.Siempre ? 1 : 0;
            MemTextoBox.Text = s?.Texto ?? string.Empty;
            MemImagenesList.ItemsSource = s?.Imagenes.ToList();
            MemPieBox.Text = string.Empty;
            MostrarFiguras3D();

            var fuente = s?.Fuente;
            MemFuentePanel.Visibility = fuente is null ? Visibility.Collapsed : Visibility.Visible;
            MemHojaPorPaginaCheck.IsChecked = fuente?.HojaPorPagina ?? true;
            MemComoImagenCheck.IsChecked = fuente?.ComoImagen ?? true;
            MemDiagramasCheck.IsChecked = fuente?.Diagramas ?? true;
            MemDiagramasCheck.Visibility = Visibility.Collapsed;
            MemUsarEjemploCheck.IsChecked = fuente?.UsarDatosDeEjemplo ?? false;
            MemUsarEjemploCheck.Visibility = Visibility.Collapsed;

            if (fuente is null || _armador is null)
            {
                MemLibroText.Text = string.Empty;
                return;
            }

            if (string.IsNullOrWhiteSpace(fuente.Archivo))
            {
                MemLibroText.Text = "Sin libro todavía.";
                return;
            }

            var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, fuente.Archivo);
            var libro = _armador.Libro(ruta, out var error);
            MemLibroText.Text = libro is null ? $"{fuente.Archivo}\n{error}" : fuente.Archivo;

            // El libro todavia tiene los datos de ejemplo de su plantilla: sus calculos no van en la memoria, salvo con
            // «Usar estos datos en la memoria» (la casilla solo se ve en ese caso).
            if (libro is not null && _armador.TieneDatosDeEjemplo(s!))
            {
                MemUsarEjemploCheck.Visibility = Visibility.Visible;
                MemLibroText.Text += fuente.UsarDatosDeEjemplo
                    ? "\nTiene los datos de ejemplo de la plantilla: van en la memoria porque marcaste «Usar estos datos en la memoria»."
                    : "\nTiene los datos de ejemplo de la plantilla: no va en la memoria hasta que lo llenes o lo diseñes desde ETABS.";
            }

            if (libro is null)
            {
                return;
            }

            // La casilla de los dibujos de CadLink (el diagrama de interaccion 3D, el refuerzo del muro), solo si el libro lleva alguno.
            MemDiagramasCheck.Visibility = ArmadorMemoria.TieneFiguras(libro) ? Visibility.Visible : Visibility.Collapsed;

            foreach (var h in libro.Hojas)
            {
                // El rango que se muestra es el de la tabla de la hoja (no el de su grafica aparte).
                var elegida = fuente.Hojas.FirstOrDefault(x => string.Equals(x.Nombre, h.Nombre, StringComparison.Ordinal) && x.Grafico is null)
                              ?? fuente.Hojas.FirstOrDefault(x => string.Equals(x.Nombre, h.Nombre, StringComparison.Ordinal));
                var he = new HojaElegible(h.Nombre, h.Oculta, elegida is not null, elegida?.Rango);
                he.PropertyChanged += OnHojaElegibleCambiada;
                _hojasElegibles.Add(he);
            }
        }
        finally
        {
            _cargandoMemoria = false;
        }
    }

    private void OnMemoriaSeccionCambiada(object sender, RoutedEventArgs e)
    {
        var s = _seccionActual;

        if (_cargandoMemoria || s is null)
        {
            return;
        }

        var antes = (s.Titulo, s.Nivel, s.Incluir, s.Siempre);
        s.Titulo = MemTituloBox.Text;
        s.Nivel = MemNivelCombo.SelectedIndex < 0 ? s.Nivel : MemNivelCombo.SelectedIndex + 1;

        // Aparece: 0 = automatico (si tiene contenido), 1 = siempre, 2 = nunca.
        var aparece = MemApareceCombo.SelectedIndex < 0 ? 0 : MemApareceCombo.SelectedIndex;
        s.Incluir = aparece != 2;
        s.Siempre = aparece == 1;
        s.Texto = MemTextoBox.Text;

        if (s.Fuente is not null)
        {
            s.Fuente.HojaPorPagina = MemHojaPorPaginaCheck.IsChecked == true;
            s.Fuente.ComoImagen = MemComoImagenCheck.IsChecked == true;
            s.Fuente.Diagramas = MemDiagramasCheck.IsChecked == true;
        }

        // La lista solo se rehace si cambio algo que se ve en ella (y el texto, que puede
        // hacer aparecer un capitulo que estaba vacio).
        MarcarCambio(refrescarLista: antes != (s.Titulo, s.Nivel, s.Incluir, s.Siempre) || ReferenceEquals(sender, MemTextoBox));

        if (_memoria is not null)
        {
            MemSeccionTitulo.Text = (NumerosDeLaMemoria().TryGetValue(s, out var num) ? num + (s.Nivel <= 1 ? ". " : " ") : "(no sale) ") + s.Titulo;
        }
    }

    /// <summary>
    /// «Usar estos datos en la memoria»: la seccion sale aunque su libro tenga los datos de ejemplo de la plantilla. Cambia si
    /// sale y su numero (y el de las que siguen): se rehacen la lista, el editor y la vista previa.
    /// </summary>
    private void OnMemoriaUsarEjemplo(object sender, RoutedEventArgs e)
    {
        var s = _seccionActual;

        if (_cargandoMemoria || s is null || s.Fuente is null)
        {
            return;
        }

        s.Fuente.UsarDatosDeEjemplo = MemUsarEjemploCheck.IsChecked == true;
        MarcarCambio(refrescarLista: true);
        MostrarSeccion();
    }

    /// <summary>
    /// El numero de cada seccion que sale, como lo pone la memoria: sin las secciones que solo traen un libro con los datos de
    /// ejemplo de su plantilla (ArmadorMemoria.Numeros).
    /// </summary>
    private Dictionary<SeccionMemoria, string> NumerosDeLaMemoria() =>
        _armador?.Numeros(_memoria!) ?? EditorMemoria.NumerarVisibles(_memoria!);

    private void OnHojaElegibleCambiada(object? sender, PropertyChangedEventArgs e)
    {
        var s = _seccionActual;

        if (_cargandoMemoria || s is null || s.Fuente is null)
        {
            return;
        }

        // Las hojas que siguen marcadas conservan lo que les puso el catalogo: la condicion (el
        // espectro ER o el EPR) y su grafica aparte. Antes se rehacian solo con nombre y rango,
        // y al marcar otra hoja se perdian (salian los dos espectros y ninguna grafica).
        var antes = s.Fuente.Hojas;
        var nuevas = new List<HojaIncluida>();

        foreach (var h in _hojasElegibles.Where(x => x.Incluida))
        {
            var rango = string.IsNullOrWhiteSpace(h.Rango) ? null : h.Rango.Trim();
            var suyas = antes.Where(x => string.Equals(x.Nombre, h.Nombre, StringComparison.Ordinal)).ToList();

            if (suyas.Count == 0)
            {
                nuevas.Add(new HojaIncluida { Nombre = h.Nombre, Rango = rango });
                continue;
            }

            // El rango escrito es el de la tabla de la hoja (la primera que no es grafica).
            if (suyas.FirstOrDefault(x => x.Grafico is null) is { } tabla)
            {
                tabla.Rango = rango;
            }

            nuevas.AddRange(suyas);
        }

        s.Fuente.Hojas = nuevas;

        var malos = _hojasElegibles.Where(h => h.Incluida && !string.IsNullOrWhiteSpace(h.Rango) && !RangoCeldas.TryParse(h.Rango, out _))
            .Select(h => h.Nombre).ToList();

        if (malos.Count > 0)
        {
            var lista = string.Join(" / ", malos);
            Estado($"El rango de {lista} no se entiende; se usa el automático. Escríbelo como A1:K60.");
        }

        MarcarCambio(refrescarLista: true);
    }

    private void OnMemoriaSubir(object sender, RoutedEventArgs e) => Mover(-1);

    private void OnMemoriaBajar(object sender, RoutedEventArgs e) => Mover(+1);

    private void Mover(int direccion)
    {
        if (_memoria is null || _seccionActual is null)
        {
            return;
        }

        if (!EditorMemoria.Mover(_memoria, _seccionActual, direccion))
        {
            Estado(direccion < 0 ? "Ya está hasta arriba." : "Ya está hasta abajo.");
            return;
        }

        MarcarCambio(refrescarLista: true);
    }

    private void OnMemoriaQuitar(object sender, RoutedEventArgs e)
    {
        if (_memoria is null || _seccionActual is null)
        {
            return;
        }

        var i = _memoria.Secciones.IndexOf(_seccionActual);
        var bloque = EditorMemoria.Bloque(_memoria, i);
        var texto = bloque.Count > 1
            ? $"¿Quitar «{_seccionActual.Titulo}» y lo que tiene dentro ({bloque.Count - 1} secciones)?"
            : $"¿Quitar «{_seccionActual.Titulo}»?";

        if (MessageBox.Show(this, texto + "\n\nLos libros de Excel se quedan en la carpeta de la memoria.\nPara solo ocultarla, pon «Aparece: Nunca».",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _memoria.Secciones.RemoveRange(i, bloque.Count);
        _seccionActual = i < _memoria.Secciones.Count ? _memoria.Secciones[i] : _memoria.Secciones.LastOrDefault();
        MarcarCambio(refrescarLista: true);
        MostrarSeccion();
    }

    // ==================================================================
    //  AGREGAR HOJAS, LIBROS, TEXTO E IMAGENES
    // ==================================================================

    private bool HayMemoria()
    {
        if (_memoria is not null)
        {
            return true;
        }

        MessageBox.Show(this, "Primero crea una memoria («Nueva memoria») o abre una.", AppInfo.ProductName,
            MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private void OnMemoriaAgregarHoja(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria() || (MemoriaCatalogoCombo.SelectedItem as ComboBoxItem)?.Tag is not HojaCatalogo entrada)
        {
            return;
        }

        if (entrada.Clave == CatalogoMemoria.ClaveViento)
        {
            Sheets.SelectedItem = VientoTab;
            VientoEstadoText.Text = "Calcula en MDOC Viento y en el paso «Reporte» pulsa «Excel»: el reporte se guarda en la carpeta de la memoria y entra solo como sección.";
            return;
        }

        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", entrada.Archivo);

        if (!File.Exists(plantilla))
        {
            MessageBox.Show(this, $"No se encontró la hoja de cálculo de la empresa:\n{plantilla}\n\nVuelve a instalar CadLink.",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Su lugar en la memoria modelo ya tiene libro: ¿otra copia (otra trabe, otro nivel)?
        if (_memoria!.Secciones.Any(s => s.Plantilla == entrada.Clave && s.Fuente is not null)
            && MessageBox.Show(this, $"La memoria ya tiene «{entrada.Titulo}».\n¿Agregar otra copia de la hoja (por ejemplo, para otra trabe u otro nivel)?",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        AgregarLibro(plantilla, entrada, entrada.Capitulo, entrada.Titulo);
    }

    private void OnMemoriaAgregarLibro(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria())
        {
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = "Agregar un libro de Excel a la memoria",
            Filter = "Libros de Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        AgregarLibro(dlg.FileName, null, CapituloActual() ?? "elementos", Path.GetFileNameWithoutExtension(dlg.FileName).ToUpperInvariant());
    }

    /// <summary>La clave del capitulo donde esta la seccion elegida, o null.</summary>
    private string? CapituloActual()
    {
        if (_memoria is null || _seccionActual is null)
        {
            return null;
        }

        for (var i = _memoria.Secciones.IndexOf(_seccionActual); i >= 0; i--)
        {
            var s = _memoria.Secciones[i];

            if (s.Nivel <= 1 && s.Plantilla?.StartsWith(CatalogoMemoria.PrefijoCapitulo, StringComparison.Ordinal) == true)
            {
                return s.Plantilla[CatalogoMemoria.PrefijoCapitulo.Length..];
            }
        }

        return null;
    }

    private void AgregarLibro(string origen, HojaCatalogo? entrada, string capitulo, string titulo,
        (List<SeccionDelLibro> Secciones, bool ConTabla)? leidas = null)
    {
        string rel;

        try
        {
            // El libro de la memoria es una COPIA en su carpeta «hojas»: los datos de esta
            // obra no tocan la plantilla de la empresa ni otra memoria.
            rel = DentroDeLaMemoria(origen)
                ? ArchivoMemoria.Relativa(CarpetaMemoria, origen)
                : ExportadorExcel.CopiarPlantilla(origen, CarpetaMemoria);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo copiar el libro:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var hojas = new List<string>();
        var libro = _armador!.Libro(ArchivoMemoria.Absoluta(CarpetaMemoria, rel), out var error);

        if (libro is not null)
        {
            hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
        }

        SeccionMemoria s;

        if (entrada is null && _seccionActual is not null)
        {
            // Un libro propio va donde esta lo elegido, aunque sea un capitulo agregado a mano.
            var nivel = Math.Max(2, Math.Min(3, _seccionActual.Nivel == 1 ? 2 : _seccionActual.Nivel));
            s = EditorMemoria.AgregarTitulo(_memoria!, _seccionActual, nivel, titulo)!;
            s.Siempre = false;
            s.Fuente = new FuenteExcel { Archivo = rel, Hojas = hojas.Select(h => new HojaIncluida { Nombre = h }).ToList() };
        }
        else
        {
            s = EditorMemoria.AgregarHoja(_memoria!, entrada, rel, hojas, titulo, capitulo);
        }

        // Las secciones del libro: ya leidas en el hilo de la macro (las copias de un boton de CadLink), o se leen ahora.
        if (leidas is { } ya)
        {
            PasarSeccionesLeidas(ArchivoMemoria.Absoluta(CarpetaMemoria, rel), ya.Secciones, ya.ConTabla);
        }
        else
        {
            SincronizarSeccionesDeLibro(ArchivoMemoria.Absoluta(CarpetaMemoria, rel));
        }

        _seccionActual = s;
        MarcarCambio(refrescarLista: true);
        MostrarSeccion();
        MemoriaSeccionesList.ScrollIntoView(MemoriaSeccionesList.SelectedItem);

        Estado(libro is null
            ? error ?? "No se pudo leer el libro."
            : $"Se agregó «{s.Titulo}». Pulsa «Abrir en Excel» para capturar los datos: la vista previa sigue a Excel mientras escribes.");
    }

    private bool DentroDeLaMemoria(string ruta) =>
        _rutaMemoria is not null
        && Path.GetFullPath(ruta).StartsWith(CarpetaMemoria + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private void OnMemoriaAgregarCapitulo(object sender, RoutedEventArgs e) => AgregarTitulo(1);

    private void OnMemoriaAgregarSeccion(object sender, RoutedEventArgs e) => AgregarTitulo(2);

    private void OnMemoriaAgregarSubseccion(object sender, RoutedEventArgs e) => AgregarTitulo(3);

    /// <summary>
    /// Agrega un capitulo, seccion o subseccion como en el indice de Word, despues de lo elegido
    /// y dentro de su padre. Lo nuevo «aparece siempre» para que se vea al momento en el indice y
    /// en el documento, aunque todavia no tenga nada.
    /// </summary>
    private void AgregarTitulo(int nivel)
    {
        if (!HayMemoria())
        {
            return;
        }

        var titulo = nivel switch { 1 => "NUEVO CAPÍTULO", 2 => "NUEVA SECCIÓN", _ => "NUEVA SUBSECCIÓN" };
        var s = EditorMemoria.AgregarTitulo(_memoria!, _seccionActual, nivel, titulo);

        if (s is null)
        {
            Estado("Elige primero la sección donde va la subsección (por ejemplo, 2.3).");
            return;
        }

        _seccionActual = s;
        MarcarCambio(refrescarLista: true);
        MostrarSeccion();
        MemoriaSeccionesList.ScrollIntoView(MemoriaSeccionesList.SelectedItem);
        MemTituloBox.Focus();
        MemTituloBox.SelectAll();
        var n = NumerosDeLaMemoria().GetValueOrDefault(s, string.Empty);
        Estado($"Se agregó «{n} {titulo}». Escribe su nombre en «Título»; ya está en el índice y su número se pone solo según dónde quede.");
    }

    /// <summary>Doble clic en la lista: a escribir el nombre.</summary>
    private void OnMemoriaSeccionDobleClic(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_seccionActual is null)
        {
            return;
        }

        MemTituloBox.Focus();
        MemTituloBox.SelectAll();
    }

    private void OnMemoriaAgregarImagen(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria() || _seccionActual is null)
        {
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = "Agregar figuras (plantas, renders, capturas de ETABS...)",
            Filter = "Imágenes (*.png;*.jpg;*.jpeg;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp",
            Multiselect = true,
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        var carpeta = Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaImagenes);
        Directory.CreateDirectory(carpeta);

        foreach (var origen in dlg.FileNames)
        {
            try
            {
                var destino = origen;

                if (!DentroDeLaMemoria(origen))
                {
                    var nombre = Path.GetFileNameWithoutExtension(origen);
                    var ext = Path.GetExtension(origen);
                    destino = Path.Combine(carpeta, nombre + ext);

                    for (var n = 2; File.Exists(destino); n++)
                    {
                        destino = Path.Combine(carpeta, $"{nombre} ({n}){ext}");
                    }

                    File.Copy(origen, destino);
                }

                _seccionActual.Imagenes.Add(new ImagenMemoria
                {
                    Archivo = ArchivoMemoria.Relativa(CarpetaMemoria, destino),
                    Pie = Path.GetFileNameWithoutExtension(origen).ToUpperInvariant(),
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Estado("No se pudo copiar la imagen: " + ex.Message);
            }
        }

        MemImagenesList.ItemsSource = _seccionActual.Imagenes.ToList();
        MarcarCambio(refrescarLista: true);
    }

    /// <summary>
    /// Pega la captura que esta en el portapapeles (Impr Pant, Win+Mayús+S, «Copiar» en ETABS o
    /// AutoCAD) como figura de la seccion elegida, sin guardarla antes en un archivo. Tambien
    /// pega imagenes copiadas en el Explorador.
    /// </summary>
    private void OnMemoriaPegarImagen(object sender, RoutedEventArgs e) => PegarImagen();

    private bool PegarImagen()
    {
        if (_memoria is null || _rutaMemoria is null || _seccionActual is null)
        {
            Estado("Elige primero en la lista la sección donde va la captura.");
            return false;
        }

        var carpeta = Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaImagenes);
        Directory.CreateDirectory(carpeta);
        var nuevas = 0;

        try
        {
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } img)
            {
                var destino = Path.Combine(carpeta, $"captura {DateTime.Now:yyyy-MM-dd HH.mm.ss}.png");

                for (var n = 2; File.Exists(destino); n++)
                {
                    destino = Path.Combine(carpeta, $"captura {DateTime.Now:yyyy-MM-dd HH.mm.ss} ({n}).png");
                }

                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));

                using (var fs = File.Create(destino))
                {
                    enc.Save(fs);
                }

                _seccionActual.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(CarpetaMemoria, destino), Pie = string.Empty });
                nuevas++;
            }
            else if (Clipboard.ContainsFileDropList())
            {
                foreach (var origen in Clipboard.GetFileDropList().Cast<string>()
                             .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp"))
                {
                    var destino = Path.Combine(carpeta, Path.GetFileName(origen));

                    for (var n = 2; File.Exists(destino); n++)
                    {
                        destino = Path.Combine(carpeta, $"{Path.GetFileNameWithoutExtension(origen)} ({n}){Path.GetExtension(origen)}");
                    }

                    File.Copy(origen, destino);
                    _seccionActual.Imagenes.Add(new ImagenMemoria
                    {
                        Archivo = ArchivoMemoria.Relativa(CarpetaMemoria, destino),
                        Pie = Path.GetFileNameWithoutExtension(origen).ToUpperInvariant(),
                    });
                    nuevas++;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or NotSupportedException)
        {
            Estado("No se pudo pegar la imagen: " + ex.Message);
            return false;
        }

        if (nuevas == 0)
        {
            Estado("No hay ninguna imagen copiada. Haz la captura (Win+Mayús+S o Impr Pant) y vuelve a pegar.");
            return false;
        }

        MemImagenesList.ItemsSource = _seccionActual.Imagenes.ToList();
        MemImagenesList.SelectedIndex = _seccionActual.Imagenes.Count - 1;
        MarcarCambio(refrescarLista: true);
        MemPieBox.Focus();
        Estado(nuevas == 1 ? "Captura pegada. Escribe su pie de figura." : $"{nuevas} imágenes pegadas.");
        return true;
    }

    /// <summary>Ctrl+V en la pestaña (fuera de un cuadro de texto) pega la captura.</summary>
    private void OnMemoriasTeclaPrevia(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.V && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control
            && e.OriginalSource is not TextBox && (Clipboard.ContainsImage() || Clipboard.ContainsFileDropList()))
        {
            e.Handled = PegarImagen();
        }
    }

    private void OnMemoriaImagenElegida(object sender, SelectionChangedEventArgs e)
    {
        _cargandoMemoria = true;

        try
        {
            MemPieBox.Text = (MemImagenesList.SelectedItem as ImagenMemoria)?.Pie ?? string.Empty;
        }
        finally
        {
            _cargandoMemoria = false;
        }
    }

    private void OnMemoriaPieCambiado(object sender, RoutedEventArgs e)
    {
        if (_cargandoMemoria || MemImagenesList.SelectedItem is not ImagenMemoria img)
        {
            return;
        }

        img.Pie = MemPieBox.Text;
        MarcarCambio();
    }

    private void OnMemoriaQuitarImagen(object sender, RoutedEventArgs e)
    {
        if (_seccionActual is null || MemImagenesList.SelectedItem is not ImagenMemoria img)
        {
            return;
        }

        _seccionActual.Imagenes.Remove(img);
        MemImagenesList.ItemsSource = _seccionActual.Imagenes.ToList();
        MarcarCambio(refrescarLista: true);
    }

    private void OnMemoriaAbrirExcel(object sender, RoutedEventArgs e)
    {
        if (_seccionActual?.Fuente is not { } f || string.IsNullOrWhiteSpace(f.Archivo) || _rutaMemoria is null)
        {
            return;
        }

        var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo);

        if (!File.Exists(ruta))
        {
            Estado("No se encontró el libro: " + ruta);
            return;
        }

        try
        {
            ExcelEnVivo.Abrir(ruta);
            Estado($"Abriendo «{Path.GetFileName(ruta)}» en Excel. Lo que escribas ahí aparece en la vista previa en un par de segundos.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Estado("No se pudo abrir Excel: " + ex.Message);
        }
    }

    private void OnMemoriaCambiarLibro(object sender, RoutedEventArgs e)
    {
        if (_seccionActual?.Fuente is not { } f || _armador is null)
        {
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = "Elegir el libro de Excel de esta sección",
            Filter = "Libros de Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm",
            InitialDirectory = Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaHojas),
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            f.Archivo = DentroDeLaMemoria(dlg.FileName)
                ? ArchivoMemoria.Relativa(CarpetaMemoria, dlg.FileName)
                : ExportadorExcel.CopiarPlantilla(dlg.FileName, CarpetaMemoria);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Estado("No se pudo copiar el libro: " + ex.Message);
            return;
        }

        var libro = _armador.Libro(ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo), out _);
        f.Hojas = libro is null
            ? new List<HojaIncluida>()
            : CatalogoMemoria.HojasPropuestas(CatalogoMemoria.Buscar(_seccionActual.Plantilla), libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList())
                .Select(n => new HojaIncluida { Nombre = n }).ToList();

        MarcarCambio(refrescarLista: true);
        MostrarSeccion();
    }

    // ==================================================================
    //  EXPORTAR
    // ==================================================================

    /// <summary>
    /// El .docx de otro formato que eligio el usuario, o null: lo normal, el Word se arma con
    /// el formato de la empresa que va dentro de CadLink (GeneradorWord.RecursoFormato).
    /// </summary>
    private string? PlantillaWord()
    {
        if (_memoria?.PlantillaWord is { Length: > 0 } propia && _rutaMemoria is not null)
        {
            var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, propia);

            if (File.Exists(ruta))
            {
                return ruta;
            }
        }

        return null;
    }

    private void OnMemoriaImagenPortada(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria())
        {
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = "Imagen de la portada (por ejemplo, el modelo 3D de ETABS). Cancelar = quitarla",
            Filter = "Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
        };

        if (dlg.ShowDialog(this) != true)
        {
            if (!string.IsNullOrEmpty(_memoria!.Datos.ImagenPortada)
                && MessageBox.Show(this, "¿Quitar la imagen de la portada?", AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _memoria.Datos.ImagenPortada = string.Empty;
                MemPortadaText.Text = "sin imagen";
                MarcarCambio();
            }

            return;
        }

        try
        {
            var destino = dlg.FileName;

            if (!DentroDeLaMemoria(destino))
            {
                destino = Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaImagenes, "portada" + Path.GetExtension(dlg.FileName).ToLowerInvariant());
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                File.Copy(dlg.FileName, destino, overwrite: true);
            }

            _memoria!.Datos.ImagenPortada = ArchivoMemoria.Relativa(CarpetaMemoria, destino);
            MemPortadaText.Text = Path.GetFileName(destino);
            MarcarCambio();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Estado("No se pudo copiar la imagen de la portada: " + ex.Message);
        }
    }

    private void OnMemoriaPlantillaWord(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria())
        {
            return;
        }

        if (!string.IsNullOrEmpty(_memoria!.PlantillaWord))
        {
            var r = MessageBox.Show(this,
                $"Esta memoria toma el formato de:\n{_memoria.PlantillaWord}\n\nSí = elegir otro .docx.\nNo = volver al formato de la empresa (el de tu memoria, incluido en CadLink).",
                AppInfo.ProductName, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

            if (r == MessageBoxResult.Cancel)
            {
                return;
            }

            if (r == MessageBoxResult.No)
            {
                _memoria.PlantillaWord = null;
                _anchoUtilPt = null;
                _encabezados = null;
                MarcarCambio();
                Estado("El Word se armará con el formato de la empresa.");
                return;
            }
        }

        var dlg = new OpenFileDialog
        {
            Title = "Tomar el formato (encabezados, pies, estilos, márgenes) de otro .docx",
            Filter = "Documentos de Word (*.docx)|*.docx",
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        _memoria.PlantillaWord = ArchivoMemoria.Relativa(CarpetaMemoria, dlg.FileName);
        _anchoUtilPt = null;
        _encabezados = null;
        MarcarCambio();
        Estado("Plantilla de Word: " + dlg.FileName + ". De ella se toman estilos, encabezados, pies y márgenes; su contenido no se copia.");
    }

    private async void OnMemoriaExportarWord(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria() || _armador is null)
        {
            return;
        }

        GuardarMemoria(silencioso: true);
        var nombre = string.IsNullOrWhiteSpace(_memoria!.Datos.Proyecto) ? NombreSinExtension(_rutaMemoria!) : _memoria.Datos.Proyecto;
        nombre = string.Concat(nombre.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();

        var dlg = new SaveFileDialog
        {
            Title = "Exportar la memoria a Word",
            Filter = "Documento de Word (*.docx)|*.docx",
            FileName = $"Memoria de cálculo - {nombre}.docx",
            InitialDirectory = CarpetaMemoria,
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        var ruta = dlg.FileName;
        Estado("Generando el Word...");
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            var avisos = await ArmarWordAsync(ruta);

            Estado("Word generado: " + ruta);
            var extra = avisos.Count == 0 ? string.Empty : "\n\nRevisa estos avisos:\n- " + string.Join("\n- ", avisos.Take(8));

            if (MessageBox.Show(this, $"Memoria exportada a Word:\n{ruta}\n\nAl abrirla, Word pregunta si actualiza los campos: di que Sí para que el índice traiga los números de página.{extra}\n\n¿Abrirla ahora?",
                    AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
            }
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, $"No se pudo escribir el Word. Si está abierto en Word, ciérralo y vuelve a intentar.\n\n{ex.Message}",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex) when (ex is InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            MessageBox.Show(this, "No se pudo generar el Word:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>
    /// «Hacer PDF»: la memoria completa en PDF, con el nombre «MEMORIA DE CÁLCULO NOMBRE DEL
    /// PROYECTO.pdf» en mayusculas (ArchivoMemoria.NombrePdf).
    /// </summary>
    /// <remarks>
    /// Se arma el mismo Word que «Word» (a un temporal) y Word lo pasa a PDF con los campos al
    /// dia (indice con paginas, nombre del proyecto en el encabezado), asi el PDF es identico al
    /// Word. Sin Word en la PC, el PDF sale de la vista previa (WebView2), que tiene las mismas
    /// paginas carta, encabezados y pies.
    /// </remarks>
    private async void OnMemoriaHacerPdf(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria() || _armador is null)
        {
            return;
        }

        GuardarMemoria(silencioso: true);

        var dlg = new SaveFileDialog
        {
            Title = "Hacer el PDF de la memoria de cálculo",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            FileName = ArchivoMemoria.NombrePdf(_memoria!.Datos, NombreSinExtension(_rutaMemoria!)),
            InitialDirectory = CarpetaMemoria,
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        var pdf = dlg.FileName;
        var temporal = Path.Combine(Path.GetTempPath(), "CadLink", "pdf", Guid.NewGuid().ToString("N") + ".docx");
        Cursor = System.Windows.Input.Cursors.Wait;
        string? motivo = null;
        var deLaVista = false;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(temporal)!);
            Estado("Haciendo el PDF: armando la memoria...");
            var avisos = await ArmarWordAsync(temporal);

            if (WordPdf.HayWord)
            {
                Estado("Haciendo el PDF con Word (actualiza el índice y los números de página)...");
                motivo = await WordPdf.ConvertirAsync(temporal, pdf);
            }
            else
            {
                motivo = "No hay Word instalado.";
            }

            // Sin Word (o si Word fallo): el PDF de la vista previa.
            if (motivo is not null && _vistaMemoria?.CoreWebView2 is { } core)
            {
                Estado("Haciendo el PDF desde la vista previa...");
                var ajustes = core.Environment.CreatePrintSettings();
                ajustes.Orientation = CoreWebView2PrintOrientation.Portrait;
                ajustes.PageWidth = 8.5;
                ajustes.PageHeight = 11;
                ajustes.MarginTop = 0;
                ajustes.MarginBottom = 0;
                ajustes.MarginLeft = 0;
                ajustes.MarginRight = 0;
                ajustes.ShouldPrintBackgrounds = true;
                ajustes.ShouldPrintHeaderAndFooter = false;

                if (await core.PrintToPdfAsync(pdf, ajustes))
                {
                    deLaVista = true;
                    motivo = null;
                }
            }

            if (motivo is not null)
            {
                MessageBox.Show(this, "No se pudo hacer el PDF.\n\n" + motivo, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                Estado("No se pudo hacer el PDF: " + motivo);
                return;
            }

            Estado("PDF listo: " + pdf);
            var nota = deLaVista ? "\n\n(No hay Word en esta PC: el PDF salió de la vista previa.)" : string.Empty;
            var extra = avisos.Count == 0 ? string.Empty : "\n\nRevisa estos avisos:\n- " + string.Join("\n- ", avisos.Take(8));

            if (MessageBox.Show(this, $"PDF de la memoria listo:\n{pdf}{nota}{extra}\n\n¿Abrirlo ahora?",
                    AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(pdf) { UseShellExecute = true });
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            MessageBox.Show(this, $"No se pudo hacer el PDF. Si ya está abierto en otro programa, ciérralo y vuelve a intentar.\n\n{ex.Message}",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            Cursor = null;

            try
            {
                File.Delete(temporal);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// Arma el Word de la memoria en «ruta», con lo ultimo de Excel (y de lo calculado en
    /// CadLink) y sus imagenes. Devuelve los avisos de la memoria.
    /// </summary>
    private async Task<IReadOnlyList<string>> ArmarWordAsync(string ruta)
    {
        // Lo ultimo de Excel, aunque no se haya guardado; lo calculado en CadLink, al archivo.
        foreach (var libro in _motores.Keys.ToList())
        {
            GuardarCalculoAhora(libro);
        }

        GuardarHojasEditadas();
        var vivos = LeerVivos(out _, out _);
        _ultimoCambioVivos = DateTime.MinValue;
        var imagenes = await ExportarImagenesAsync(vivos);
        var copia = ArchivoMemoria.Copiar(_memoria!);
        var armador = _armador!;
        var plantilla = PlantillaWord();

        return await Task.Run(() =>
        {
            var doc = armador.Armar(copia, vivos, imagenes);
            GeneradorWord.Escribir(doc, ruta, plantilla);
            return (IReadOnlyList<string>)doc.Avisos;
        });
    }

    private void OnMemoriaExportarExcel(object sender, RoutedEventArgs e)
    {
        if (!HayMemoria())
        {
            return;
        }

        LeerVivos(out _, out var sinGuardar);

        if (sinGuardar.Count > 0
            && MessageBox.Show(this,
                $"Estos libros tienen cambios sin guardar en Excel:\n- {string.Join("\n- ", sinGuardar)}\n\nLa copia lleva lo último que se guardó. ¿Continuar de todos modos?\n(Mejor: guárdalos en Excel con Ctrl+G y vuelve a exportar.)",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        var dlg = new OpenFolderDialog
        {
            Title = "Carpeta donde copiar los libros de Excel de la memoria",
            InitialDirectory = CarpetaMemoria,
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            // Lo calculado en CadLink que aun no se guarda va a los libros antes de copiarlos:
            // salen con el formato con que los subio la empresa y los datos de ahora.
            foreach (var ruta in _motores.Keys.ToList())
            {
                GuardarCalculoAhora(ruta);
            }

            var (copiados, faltantes) = ExportadorExcel.Copiar(_memoria!, CarpetaMemoria, dlg.FolderName);
            var msg = $"Se copiaron {copiados.Count} libros de Excel, con sus fórmulas y macros, a:\n{dlg.FolderName}";

            if (faltantes.Count > 0)
            {
                msg += "\n\nNo se encontraron:\n- " + string.Join("\n- ", faltantes);
            }

            MessageBox.Show(this, msg, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            Process.Start(new ProcessStartInfo(dlg.FolderName) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudieron copiar los libros:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ==================================================================
    //  TIEMPO REAL: EXCEL ABIERTO Y LA CARPETA
    // ==================================================================

    private Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? LeerVivos(out bool conectado, out List<string> sinGuardar)
    {
        conectado = false;
        sinGuardar = new List<string>();

        if (_memoria is null || _armador is null)
        {
            return null;
        }

        var pedidos = _armador.Pedidos(_memoria);
        var vivos = ExcelEnVivo.Leer(pedidos, out conectado, out sinGuardar);
        return vivos.Count == 0 ? null : vivos;
    }

    private readonly Dictionary<string, string> _imagenesHechas = new(StringComparer.Ordinal);

    /// <summary>Imagenes que faltaron en la ultima vuelta de la vista previa (se hacen en la siguiente).</summary>
    private int _imagenesPendientes;

    /// <summary>Cuando cambiaron por ultima vez los valores de Excel (para no rehacer imagenes mientras se escribe).</summary>
    private DateTime _ultimoCambioVivos = DateTime.MinValue;

    /// <summary>Todas las imagenes, para el Word: de a poco, sin trabar la ventana, con el avance a la vista.</summary>
    private async Task<Dictionary<string, string>?> ExportarImagenesAsync(Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        Dictionary<string, string>? imagenes;
        var vueltas = 0;

        do
        {
            imagenes = ImagenesDeCalculo(vivos, TimeSpan.FromMilliseconds(250));
            _ultimoCambioVivos = DateTime.MinValue;

            if (_imagenesPendientes > 0)
            {
                Estado($"Preparando las imágenes de Excel para el Word... faltan {_imagenesPendientes}.");
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            }
        }
        while (_imagenesPendientes > 0 && ++vueltas < 400);

        return imagenes;
    }

    /// <summary>
    /// Las imagenes de Excel de los calculos que van «como imagen», como en la memoria modelo.
    /// Se hacen con Excel (ExcelMotor.Imagen) en el hilo de la ventana, y se reusan mientras el
    /// libro y sus valores no cambien. Sin Excel, la memoria usa las tablas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Para que CadLink no se trabe: cada imagen tarda en Excel, y una memoria con el libro de
    /// sismo o el de muros tiene decenas. En la vista previa («presupuesto») se hacen solo las
    /// que quepan en ese tiempo (al menos una); las demas se dejan para la siguiente vuelta,
    /// unos instantes despues, y mientras tanto se muestra la imagen anterior de ese pedazo (o
    /// la tabla). Ademas, mientras se esta escribiendo en Excel (valores que cambian hace menos
    /// de 2 s) no se rehace ninguna: se espera a que se termine de escribir.
    /// </para>
    /// <para>
    /// Al exportar a Word se hacen todas (ExportarImagenesAsync), dejando respirar a la ventana
    /// entre imagen e imagen.
    /// </para>
    /// </remarks>
    private Dictionary<string, string>? ImagenesDeCalculo(Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos,
        TimeSpan? presupuesto = null)
    {
        _imagenesPendientes = 0;

        if (_memoria is null || _armador is null || !ExcelMotor.HayExcel)
        {
            return null;
        }

        var res = new Dictionary<string, string>(StringComparer.Ordinal);
        var carpeta = Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaImagenes, ".calculos");
        BorrarImagenesViejas(carpeta);
        var nuevas = 0;
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var escribiendo = presupuesto is not null && DateTime.Now - _ultimoCambioVivos < TimeSpan.FromSeconds(2);

        // Cada pedazo de hoja que cabe en una pagina (bloques de columnas, tablas largas
        // partidas), con lo que no sale oculto al copiarlo.
        foreach (var pd in _armador.PedidosDeImagen(_memoria, vivos))
        {
            var clave = pd.Clave;
            var fi = new FileInfo(pd.Ruta);

            if (!fi.Exists)
            {
                continue;
            }

            IReadOnlyDictionary<(int Fila, int Columna), object?>? v = null;
            vivos?.TryGetValue(pd.ClaveValores, out v);
            var marca = clave + "|" + fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var valores = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
            {
                [marca] = v ?? new Dictionary<(int Fila, int Columna), object?>(),
            };

            // Una grafica cambia con los datos de su hoja (la tabla del espectro): su imagen se
            // rehace cuando cambian los valores en vivo de esa hoja, no solo al guardar.
            if (pd.Grafico is not null && vivos is not null)
            {
                var prefijo = ArmadorMemoria.Clave(pd.Ruta) + "|" + pd.Hoja + "|";

                foreach (var (k, valoresHoja) in vivos.Where(x => x.Key.StartsWith(prefijo, StringComparison.Ordinal)))
                {
                    valores[marca + "|" + k] = valoresHoja;
                }
            }

            // «v3»: las imagenes de antes («v2»: PNG a 300 ppp, el EMF sin revisar) se rehacen una vez.
            var huella = Firma(valores);
            var png = Path.Combine(carpeta, ImagenVectorial.NombreEnCache(huella));

            if (!File.Exists(png))
            {
                // Sin tiempo en esta vuelta (o se esta escribiendo en Excel, o lo calculado en
                // CadLink aun no llega al archivo): se queda la imagen anterior de este pedazo,
                // si la hay, y se hace en la siguiente vuelta.
                if (escribiendo || TieneCalculoSinGuardar(pd.Ruta) || (presupuesto is { } tope && nuevas > 0 && reloj.Elapsed > tope))
                {
                    _imagenesPendientes++;

                    if (_imagenesHechas.TryGetValue(clave, out var anterior) && File.Exists(anterior))
                    {
                        res[clave] = anterior;
                    }

                    continue;
                }

                if (nuevas == 0)
                {
                    Estado("Preparando las imágenes de Excel de los cálculos...");
                }

                if (pd.Grafico is { } grafico)
                {
                    // Una grafica sola (la primera del espectro), dibujada por Excel por su
                    // nombre: sin las capturas de PRODISIS ni las otras graficas de junto.
                    var vectoriales = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                    var formas = ExcelMotor.ImagenesDeFormas(pd.Ruta, pd.Hoja, new[] { grafico }, vectoriales);

                    if (!formas.TryGetValue(grafico, out var bytes) || !GuardarImagen(png, bytes))
                    {
                        Estado(ExcelMotor.Error ?? $"Excel no entregó la gráfica «{grafico}» de la hoja «{pd.Hoja}».");
                        continue;
                    }

                    // Su dibujo vectorial, para que en el Word se vea nitida (ImagenVectorial).
                    if (vectoriales.TryGetValue(grafico, out var emf))
                    {
                        GuardarImagen(Path.ChangeExtension(png, ".emf"), emf);
                    }
                }
                // Los castillos y cadenas sin datos no salen en la imagen (siguen en el libro).
                else if (!ExcelMotor.Imagen(pd.Ruta, pd.Hoja, pd.Pieza.Rango, png, pd.BloquesDeFilas, pd.BloquesDeColumnas))
                {
                    Estado((ExcelMotor.Error ?? "No se pudo hacer la imagen del cálculo.") + " Se usa la tabla.");
                    continue;
                }

                nuevas++;
            }

            if (_imagenesHechas.TryGetValue(clave, out var vieja) && vieja != png)
            {
                try
                {
                    File.Delete(vieja);
                    File.Delete(Path.ChangeExtension(vieja, ".emf"));
                }
                catch (IOException)
                {
                }
            }

            _imagenesHechas[clave] = png;
            res[clave] = png;
        }

        return res;
    }

    private void RevisarExcelEnVivo()
    {
        // Solo mientras se mira la memoria: leer Excel cada segundo y medio no tiene caso si
        // se esta dibujando secciones en otra pestaña.
        if (_memoria is null || !ReferenceEquals(Sheets.SelectedItem, MemoriasTab) || WindowState == WindowState.Minimized)
        {
            return;
        }

        var vivos = LeerVivos(out var conectado, out var sinGuardar);
        var firma = Firma(vivos);

        if (firma != _firmaVivos)
        {
            _firmaVivos = firma;
            _ultimosVivos = vivos;
            _ultimoCambioVivos = DateTime.Now;
            ProgramarVista();
        }

        if (conectado && vivos is not null)
        {
            var libros = vivos.Keys.Select(k => k.Split('|')[0]).Distinct().Count();
            MemoriaEstadoText.Text = $"● En vivo con Excel: {libros} libro(s) de esta memoria abiertos" +
                                     (sinGuardar.Count > 0 ? $" · sin guardar: {string.Join(", ", sinGuardar)}" : string.Empty);
        }
    }

    /// <summary>Las carpetas de imagenes ya revisadas en esta sesion (BorrarImagenesViejas).</summary>
    private readonly HashSet<string> _carpetasSinViejas = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Una vez por carpeta y sesion: borra las imagenes de Excel de una version anterior («v2 huella.png» y su
    /// «.emf»), que ya no se usan (las de ahora llevan ImagenVectorial.PrefijoCache). Solo dentro de
    /// «imagenes\.calculos», que es de CadLink.
    /// </summary>
    private void BorrarImagenesViejas(string carpeta)
    {
        if (!_carpetasSinViejas.Add(carpeta) || !Directory.Exists(carpeta))
        {
            return;
        }

        try
        {
            foreach (var viejo in Directory.EnumerateFiles(carpeta))
            {
                var ext = Path.GetExtension(viejo);

                if (ImagenVectorial.EsDeCacheVieja(Path.GetFileName(viejo))
                    && (ext.Equals(".png", StringComparison.OrdinalIgnoreCase) || ext.Equals(".emf", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        File.Delete(viejo);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // Abierta en otro programa: se borra en otra sesion.
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Guarda el PNG de una grafica (primero a un temporal, para no dejar uno a medias).</summary>
    private static bool GuardarImagen(string destino, byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            var tmp = destino + ".tmp" + Path.GetExtension(destino);
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, destino, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Firma(Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        if (vivos is null)
        {
            return string.Empty;
        }

        // FNV-1a sobre todos los valores: barato, y basta con saber si algo cambio.
        var h = 2166136261u;

        void Mezclar(string s)
        {
            foreach (var c in s)
            {
                h = (h ^ c) * 16777619u;
            }
        }

        foreach (var (clave, valores) in vivos.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            Mezclar(clave);

            foreach (var (pos, v) in valores)
            {
                Mezclar(pos.Fila.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Mezclar(pos.Columna.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Mezclar(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "∅");
            }
        }

        return h.ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
    }

    private void VigilarCarpeta()
    {
        _vigiaMemoria?.Dispose();
        _vigiaMemoria = null;

        if (_rutaMemoria is null)
        {
            return;
        }

        try
        {
            var v = new FileSystemWatcher(CarpetaMemoria)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };

            void Cambio(string ruta) => Dispatcher.InvokeAsync(() => ArchivoCambiado(ruta));

            v.Changed += (_, e) => Cambio(e.FullPath);
            v.Created += (_, e) => Cambio(e.FullPath);
            v.Renamed += (_, e) => Cambio(e.FullPath);
            v.Deleted += (_, e) => Cambio(e.FullPath);
            v.EnableRaisingEvents = true;
            _vigiaMemoria = v;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            Estado("No se pudo vigilar la carpeta de la memoria: los cambios se ven al pulsar Guardar. " + ex.Message);
        }
    }

    private void ArchivoCambiado(string ruta)
    {
        if (_armador is null || _memoria is null)
        {
            return;
        }

        var nombre = Path.GetFileName(ruta);
        var ext = Path.GetExtension(ruta).ToLowerInvariant();

        // Los temporales de Excel (~$Libro.xlsm, 8A3F21C0) y el propio .memoria.json no cuentan, ni lo que escribe CadLink mismo
        // (las imagenes de Excel de imagenes\.calculos y sus temporales): rehacer la vista por ellos la dejaba en bucle.
        if (nombre.StartsWith("~$", StringComparison.Ordinal) || ext is ".tmp" or ".json" || nombre.EndsWith(".memoria.json.tmp", StringComparison.OrdinalIgnoreCase)
            || EsArchivoDeCadLink(ruta))
        {
            return;
        }

        if (ext is ".xlsx" or ".xlsm")
        {
            // Lo que CadLink mismo acaba de guardar ya esta en sus caches (MainWindow.Rapidez.cs).
            if (LoGuardoCadLink(ruta))
            {
                return;
            }

            _armador.Olvidar(ruta);

            // Un libro que cambia solo una y otra vez no rehace la vista sin fin (se queda en sus caches olvidadas: la siguiente
            // vista lo lee al dia).
            if (CambiaSolo(ruta))
            {
                return;
            }

            // Las secciones del libro (castillos y cadenas) pasan solas a «Secciones Concreto».
            SincronizarSeccionesDeLibro(ruta);

            var enViento = string.Equals(Path.GetFileName(Path.GetDirectoryName(ruta)), ArchivoMemoria.CarpetaViento, StringComparison.OrdinalIgnoreCase);

            if (enViento && ext == ".xlsx" && File.Exists(ruta))
            {
                AsegurarSeccionViento(ruta);
            }

            ProgramarVista();
        }
        else if (ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp")
        {
            ProgramarVista();
        }
    }

    /// <summary>
    /// El reporte .xlsx de MDOC Viento que aparece en la carpeta «viento» entra como seccion
    /// «Analisis por viento» del capitulo 2, con todas sus hojas. Si ya esta, solo se refresca.
    /// </summary>
    private void AsegurarSeccionViento(string ruta)
    {
        if (_memoria is null || _rutaMemoria is null)
        {
            return;
        }

        var rel = ArchivoMemoria.Relativa(CarpetaMemoria, ruta);

        if (_memoria.Secciones.Any(s => s.Fuente is not null && string.Equals(s.Fuente.Archivo, rel, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var libro = _armador?.Libro(ruta, out _);

        if (libro is null)
        {
            return;
        }

        var hojas = libro.Hojas.Select(h => h.Nombre).ToList();
        var entrada = CatalogoMemoria.Buscar(CatalogoMemoria.ClaveViento)!;

        // Una seccion de viento cuyo reporte ya no existe se reusa (se renombro el proyecto en MDOC).
        var vieja = _memoria.Secciones.FirstOrDefault(s => s.Plantilla == CatalogoMemoria.ClaveViento
            && (s.Fuente is null || string.IsNullOrWhiteSpace(s.Fuente.Archivo) || !File.Exists(ArchivoMemoria.Absoluta(CarpetaMemoria, s.Fuente.Archivo))));

        if (vieja is not null)
        {
            vieja.Fuente = new FuenteExcel { Archivo = rel, Hojas = hojas.Select(h => new HojaIncluida { Nombre = h }).ToList() };
        }
        else
        {
            var hay = _memoria.Secciones.Any(s => s.Plantilla == CatalogoMemoria.ClaveViento);
            var titulo = hay ? $"{entrada.Titulo} — {Path.GetFileNameWithoutExtension(ruta).ToUpperInvariant()}" : entrada.Titulo;
            EditorMemoria.AgregarHoja(_memoria, entrada, rel, hojas, titulo);
        }

        MarcarCambio(refrescarLista: true);
        Estado($"Se agregó el reporte de viento «{Path.GetFileName(ruta)}» a la memoria.");
    }

    // ==================================================================
    //  VISTA PREVIA
    // ==================================================================

    /// <summary>
    /// Rehace la vista previa en un momento. «delUsuario»: un cambio de verdad (de la memoria, de un libro, de los valores en vivo), que
    /// reanuda la vista detenida y vuelve a dar sus reintentos a las imagenes; false, un reintento por imagenes pendientes.
    /// </summary>
    private void ProgramarVista(bool delUsuario = true)
    {
        if (_memoria is null || _timerVista is null)
        {
            return;
        }

        if (delUsuario)
        {
            _reintentosDeImagenes = 0;
            _timerReintento?.Stop();

            if (_vistaDetenida)
            {
                _vistaDetenida = false;
                Estado("Vista previa reanudada por el cambio.");
            }
        }
        else if (_vistaDetenida)
        {
            return;
        }

        _timerVista.Stop();
        _timerVista.Start();
        MostrarDetener();
    }

    private static async Task<CoreWebView2Environment> EntornoWebAsync()
    {
        // Una sola carpeta de datos para las dos vistas web, en LocalAppData: la carpeta del
        // programa puede no ser escribible.
        _entornoWeb ??= await CoreWebView2Environment.CreateAsync(null,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "WebView2"));
        return _entornoWeb;
    }

    private async Task<bool> AsegurarVistaMemoriaAsync()
    {
        if (_vistaMemoria?.CoreWebView2 is not null)
        {
            return true;
        }

        if (_vistaSinWebView)
        {
            return false;
        }

        try
        {
            var wv = new WebView2();
            MemoriaVistaHost.Child = wv;
            await wv.EnsureCoreWebView2Async(await EntornoWebAsync());
            wv.CoreWebView2.Settings.AreDevToolsEnabled = false;
            wv.CoreWebView2.Settings.IsStatusBarEnabled = false;

            // Ronda 28: la página avisa en qué hoja se está y cuántas lleva («Hoja 12 de 63», MainWindow.Paneles.cs).
            wv.CoreWebView2.WebMessageReceived += OnMemoriaVistaMensaje;
            wv.CoreWebView2.NavigationCompleted += async (_, _) =>
            {
                try
                {
                    if (_irASeccion is { } id)
                    {
                        _irASeccion = null;
                        await wv.CoreWebView2.ExecuteScriptAsync($"var e=document.getElementById('s-{id}'); if(e) e.scrollIntoView();");
                    }
                    else if (_scrollPendiente > 0)
                    {
                        await wv.CoreWebView2.ExecuteScriptAsync(
                            $"window.scrollTo(0,{_scrollPendiente.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
                    }
                }
                catch (InvalidOperationException)
                {
                }
            };

            // Los enlaces del indice se quedan en la vista; cualquier otro, al navegador.
            wv.CoreWebView2.NewWindowRequested += (_, a) => a.Handled = true;
            _vistaMemoria = wv;
            return true;
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _vistaSinWebView = true;
            var aviso = new TextBlock
            {
                Margin = new Thickness(20),
                TextWrapping = TextWrapping.Wrap,
                Text = "La vista previa necesita el «Microsoft Edge WebView2 Runtime», que viene con Windows 10 y 11. " +
                       "Instálalo desde https://developer.microsoft.com/microsoft-edge/webview2/ y vuelve a abrir CadLink.\n\n" +
                       "Mientras tanto la memoria se puede editar y exportar a Word y a Excel igual. " +
                       "La vista se guarda como HTML en: " + RutaVista(),
            };
            MemoriaVistaHost.Child = aviso;
            return false;
        }
    }

    private static string RutaVista()
    {
        var carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "memorias");
        Directory.CreateDirectory(carpeta);
        return Path.Combine(carpeta, "vista-previa.html");
    }

    private async Task PintarVistaAsync()
    {
        if (_memoria is null || _armador is null)
        {
            return;
        }

        if (_vistaDetenida)
        {
            MostrarDetener();
            return;
        }

        if (_renderEnCurso)
        {
            _renderPendiente = true;
            return;
        }

        _renderEnCurso = true;
        var reintentar = false;
        MostrarDetener();

        try
        {
            var copia = ArchivoMemoria.Copiar(_memoria);
            var armador = _armador;
            var vivos = _ultimosVivos;
            var imagenes = ImagenesDeCalculo(vivos, TimeSpan.FromMilliseconds(400));
            var pendientes = _imagenesPendientes;
            var oscuro = Tema.Oscuro;
            var plantilla = PlantillaWord();
            _anchoUtilPt ??= await Task.Run(() => GeneradorWord.AnchoUtilPt(plantilla));
            _encabezados ??= await Task.Run(() => GeneradorWord.Encabezados(plantilla));
            var ancho = _anchoUtilPt.Value;
            var encabezados = _encabezados;
            var ruta = RutaVista();

            var avisos = await Task.Run(() =>
            {
                var doc = armador.Armar(copia, vivos, imagenes);
                File.WriteAllText(ruta, GeneradorHtml.Escribir(doc, ancho, oscuro, encabezados), new UTF8Encoding(false));
                return doc.Avisos.Count;
            });

            if (await AsegurarVistaMemoriaAsync() && _vistaMemoria?.CoreWebView2 is { } core)
            {
                try
                {
                    var y = await core.ExecuteScriptAsync("window.scrollY");
                    _scrollPendiente = double.TryParse(y, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
                }
                catch (InvalidOperationException)
                {
                    _scrollPendiente = 0;
                }

                // Un parametro distinto en cada vuelta obliga a recargar el archivo.
                core.Navigate(new Uri(ruta).AbsoluteUri + "?v=" + (++_vueltaVista).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (avisos > 0 && _ultimosVivos is null)
            {
                MemoriaEstadoText.Text = $"La vista previa tiene {avisos} aviso(s) en amarillo: revísalos antes de exportar.";
            }

            // Faltan imagenes de Excel: se siguen haciendo en otra vuelta, con espera y hasta un tope (antes era cada 450 ms sin fin).
            // Lo que falta por calculo sin guardar se guarda ya, para que la siguiente vuelta las pueda hacer.
            if (pendientes > 0 && ++_reintentosDeImagenes <= TopeDeReintentos)
            {
                foreach (var ruta2 in _motores.Where(kv => kv.Value.Libro.HayCambios).Select(kv => kv.Key).ToList())
                {
                    GuardarCalculoAhora(ruta2);
                }

                Estado($"Preparando las imágenes de Excel de los cálculos... faltan {pendientes} (vuelta {_reintentosDeImagenes} de {TopeDeReintentos}; «Detener» la para).");
                reintentar = true;
            }
            else if (pendientes > 0)
            {
                Estado($"Faltan {pendientes} imagen(es) de Excel en la vista previa: se ve la tabla en su lugar, y se hacen al exportar el Word o el PDF.");
            }
            else
            {
                _reintentosDeImagenes = 0;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException)
        {
            Estado("No se pudo armar la vista previa: " + ex.Message);
        }
        finally
        {
            _renderEnCurso = false;

            // Un cambio que llego mientras se armaba: otra vuelta enseguida. Un reintento por imagenes: con espera.
            if (_renderPendiente && !_vistaDetenida)
            {
                _renderPendiente = false;
                ProgramarVista(delUsuario: false);
            }
            else if (reintentar && !_vistaDetenida)
            {
                ProgramarReintento();
            }

            MostrarDetener();
        }
    }

    private async Task SaltarASeccionAsync(string id)
    {
        if (_vistaMemoria?.CoreWebView2 is not { } core)
        {
            return;
        }

        try
        {
            await core.ExecuteScriptAsync($"var e=document.getElementById('s-{id}'); if(e) e.scrollIntoView({{behavior:'smooth'}});");
            _irASeccion = null;
        }
        catch (InvalidOperationException)
        {
        }
    }
}
