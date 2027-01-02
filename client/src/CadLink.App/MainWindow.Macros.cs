using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;

namespace CadLink.App;

/// <summary>
/// Los botones de macro de las hojas los corre CadLink mismo, sin abrir Excel.
/// </summary>
/// <remarks>
/// <para>
/// Antes, cada boton abria el Excel de dentro de CadLink y la macro corria ahi. Ahora CadLink lee
/// el codigo de las macros del libro (sus modulos de VBA, tal como estan) y lo corre con su propio
/// interprete (CadLink.Memorias/Macros) sobre el mismo calculo de la app: lo que la macro escribe
/// se ve al momento, y lo que trae de ETABS o SAP2000 llega por la API directo (la misma
/// ETABSv1.dll que usaba Excel, por CadLink.Etabs/ObjetosCsi). Los MsgBox e InputBox de la macro
/// salen como cuadros de CadLink. Las macros del libro no cambian: exportar sigue entregando el
/// libro con sus macros y botones, y en Excel funcionan como siempre.
/// </para>
/// <para>
/// Ningun boton abre Excel (lo pidio el usuario). Lo que antes los mandaba a Excel ya lo hace CadLink:
/// hojas nuevas, copiadas y borradas, formato condicional, graficas, insertar y borrar renglones, las
/// capturas a Word. Antes de correr se revisa todo lo que la macro llama (MacrosDelLibro.Revisar); si
/// usa algo que CadLink todavia no hace, o la corrida llega a algo asi (EstadoMacro.NoSoportada), CadLink
/// dice que boton, que instruccion y donde (MainWindow.Hojas.cs, AvisarQueNoCorrio), y el libro se queda
/// como estaba. El inventario de tools/prueba-macros-etabs (dotnet run -- inventario) corre cada boton de
/// cada libro y dice cuales corren completos.
/// </para>
/// <para>
/// El interprete de cada libro se queda vivo mientras no cambien sus macros, como Excel con el
/// libro abierto: lo que un boton deja en una variable del modulo (la conexion de «Conectar
/// Etabs») lo encuentra el siguiente.
/// </para>
/// <para>
/// Los botones de CadLink (CadLink.Memorias/Macros/MacrosDeCadLink: «LEER DE ETABS TODAS LAS
/// TRABES DE CONCRETO» y «CALCULAR TODAS LAS TRABES» en TRABES, «Conectar SAP2000» y «Extraer modos
/// de SAP2000» en MODOS DE VIBRACION, «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» y «CALCULAR TODOS
/// LOS MUROS» en MUROS DE CONCRETO ARMADO) llegan aqui como los del libro y los corre CadLink igual.
/// El de muros es un .xlsx sin proyecto de VBA: sus unicas macros son las de CadLink, y MacrosDe las lee igual.
/// </para>
/// <para>
/// Las macros se conectan a ETABS y SAP2000 con la misma secuencia que los lectores de CadLink (la de
/// STRUCTURAL DESIGN, CadLink.Etabs/EtabsConnection), por ObjetosCsi; al terminar cada una, el
/// anfitrion le regresa al programa sus unidades (AlTerminar). El permiso para abrir el modelo en
/// otra ventana, el ultimo recurso, lo pide App.ConfirmarAbrirModelo.
/// </para>
/// <para>
/// Cada llamada de la macro a ETABS o SAP2000 va con reloj (CadLink.Memorias/Macros/EsperaDeOtroPrograma):
/// si el programa no contesta (un cuadro suyo abierto detras de CadLink, el analisis corriendo), la barra de
/// estado lo dice, a los 30 s se pregunta si seguir esperando y «Detener macro» deja de esperar. Antes la
/// macro se quedaba esperando para siempre y CadLink se veia congelado («SINCRONIZAR CON ETABS» del libro
/// de cargas).
/// </para>
/// </remarks>
public partial class MainWindow
{
    private sealed class MacrosCargadas
    {
        public MacrosCargadas(string huella, DateTime fecha, MacrosDelLibro macros)
        {
            Huella = huella;
            Fecha = fecha;
            Macros = macros;
        }

        public string Huella { get; }

        public DateTime Fecha { get; set; }

        public MacrosDelLibro Macros { get; }

        public Dictionary<string, string?> Motivos { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly Dictionary<string, MacrosCargadas?> _macrosDeLibros = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _detenerMacro;
    private bool _macroCorriendo;

    /// <summary>Las macros del libro (leidas una vez; otra vez solo si su proyecto de VBA cambio). Null si no tiene.</summary>
    private MacrosDelLibro? MacrosDe(string ruta)
    {
        DateTime fecha;

        try
        {
            fecha = File.GetLastWriteTimeUtc(ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (_macrosDeLibros.TryGetValue(ruta, out var ya) && (ya is null || ya.Fecha == fecha))
        {
            return ya?.Macros;
        }

        try
        {
            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            string huella;

            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (zip.GetEntry("xl/vbaProject.bin") is { } e)
                {
                    using var s = e.Open();
                    huella = Convert.ToHexString(SHA256.HashData(s));
                }
                else
                {
                    huella = string.Empty;
                }
            }

            // Un libro sin macros (.xlsx) solo tiene las que CadLink le agrega en memoria
            // (MacrosDeCadLink: los botones de la hoja ETABS de MUROS DE CONCRETO ARMADO); si no le
            // toca ninguna, no tiene macros. Su huella no cambia al guardarlo: el interprete se queda.
            if (huella.Length == 0)
            {
                fs.Position = 0;

                if (!MacrosDeCadLink.AgregaModulos(fs))
                {
                    _macrosDeLibros[ruta] = null;
                    return null;
                }

                huella = "sin proyecto de VBA";
            }

            // Guardar el libro (los valores) no cambia sus macros: se queda el mismo interprete.
            if (ya is not null && ya.Huella == huella)
            {
                ya.Fecha = fecha;
                return ya.Macros;
            }

            fs.Position = 0;
            var nuevas = new MacrosCargadas(huella, fecha, MacrosDelLibro.Leer(fs));
            _macrosDeLibros[ruta] = nuevas;
            return nuevas.Macros;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Null si CadLink corre esa macro; si no, lo que todavia no hace de ella (y donde).</summary>
    private string? MotivoSinCadLink(string ruta, string macro)
    {
        var m = MacrosDe(ruta);

        if (m is null)
        {
            return "CadLink no pudo leer las macros del libro";
        }

        var cargadas = _macrosDeLibros[ruta]!;

        if (!cargadas.Motivos.TryGetValue(macro, out var motivo))
        {
            motivo = m.Revisar(macro);
            cargadas.Motivos[macro] = motivo;
        }

        return motivo;
    }

    /// <summary>
    /// Corre la macro de un boton en CadLink. False si no se pudo empezar o no se pudo terminar en CadLink (ya
    /// se le dijo al usuario por que; nunca se manda a Excel).
    /// </summary>
    private async Task<bool> CorrerEnCadLinkAsync(string ruta, string hoja, string macro, string texto)
    {
        var leyenda = string.IsNullOrWhiteSpace(texto) ? macro : texto.Replace('\n', ' ').Trim();
        var macros = MacrosDe(ruta);

        if (_macroCorriendo)
        {
            return false;
        }

        if (macros is null)
        {
            AvisarQueNoCorrio(leyenda, macro, "CadLink no pudo leer las macros del libro", null, null);
            return false;
        }

        // Si el Excel escondido de CadLink tenia el libro (por las imagenes de la memoria), se suelta.
        if (ExcelMotor.LoTiene(ruta) && !TieneCalculoSinGuardar(ruta))
        {
            ExcelMotor.Soltar(ruta);
        }

        // Desde aqui el libro es de la macro: no se escribe en el, la vista no se rehace (MainWindow.Fluidez.cs) y el guardado
        // de la pausa espera; «Detener macro» ya sirve.
        _macroCorriendo = true;
        _botonCorriendo = true;
        _timerGuardarHoja?.Stop();
        _detenerMacro = new CancellationTokenSource();
        var detener = _detenerMacro.Token;
        DetenerMacroBoton.Visibility = Visibility.Visible;
        Cursor = System.Windows.Input.Cursors.AppStarting;
        var anfitrion = new AnfitrionDeMacros(this, Path.GetFileNameWithoutExtension(ruta), _hojaEntrada, conReloj: true);
        MotorDeLibro motor;
        string sinCalcular;
        ResultadoMacro resultado;

        try
        {
            // Lo que el usuario escribio va al archivo antes (si la macro no se pudiera terminar en CadLink, el libro vuelve a lo
            // de ese archivo), en segundo plano: antes trababa la ventana hasta 3 s en Rev. Muros.
            await GuardarAntesDeLaMacroAsync(ruta);
            var leido = await MotorAsync(ruta);
            var formato = await Task.Run(() => _armadorHojas.Libro(ruta, out _));

            if (leido is null || formato is null)
            {
                AvisarQueNoCorrio(leyenda, macro, "CadLink no pudo leer el libro para calcularlo", null, null);
                return false;
            }

            motor = leido;

            // Con funciones que CadLink no calcula, esas celdas conservan el resultado de Excel: la macro corre igual
            // y se dice cuales.
            sinCalcular = motor.Libro.CalculaTodo
                ? string.Empty
                : " Ojo: el libro usa funciones que CadLink no calcula (" + string.Join(", ", motor.Libro.NoSoportadas.Take(5)) + "); esas celdas conservan el resultado de Excel.";
            HojaEstadoText.Text = $"▶ Corriendo «{leyenda}» en CadLink (sin Excel; ETABS por su API)…";
            EmpezarBarraDeLaMacro(leyenda, macros, anfitrion);
            await BloquearVistaDeLaHojaAsync(true, leyenda);
            var m = motor;
            resultado = await Task.Run(() =>
            {
                m.Turno.Wait();

                try
                {
                    return macros.Correr(macro, m.Libro, formato, ruta, anfitrion, hoja, _celdaActivaApp, detener);
                }
                finally
                {
                    m.Turno.Release();
                }
            });
        }
        finally
        {
            TerminarBarraDeLaMacro();
            _macroCorriendo = false;
            _botonCorriendo = false;
            DetenerMacroBoton.Visibility = Visibility.Collapsed;
            Cursor = null;

            // El guardado de la pausa vuelve (si quedo algo pendiente de antes del boton).
            if (_hojasPorGuardar.Count > 0)
            {
                _timerGuardarHoja?.Start();
            }

            // La pagina vuelve a dejar escribir (tambien si la macro no llego a empezar).
            await BloquearVistaDeLaHojaAsync(false, leyenda);
        }

        if (resultado.Estado == EstadoMacro.NoSoportada)
        {
            // Lo que alcanzo a hacer no se guarda: el libro vuelve a lo del archivo (lo de antes del boton). La
            // proxima vez se dice antes de empezar.
            _motores.Remove(ruta);

            if (_macrosDeLibros.TryGetValue(ruta, out var mc) && mc is not null)
            {
                mc.Motivos[macro] = "usa " + resultado.Mensaje + (string.IsNullOrEmpty(resultado.Donde) ? string.Empty : " (en " + resultado.Donde + ")");
            }

            _hojaFirma = string.Empty;
            _appClave = string.Empty;
            AvisarQueNoCorrio(leyenda, macro, "usa " + resultado.Mensaje + ", que CadLink todavía no hace", resultado.Donde, null);
            await PintarHojaAsync();
            return false;
        }

        // Un solo guardado, al final, y despues un solo pintado con lo guardado (si un guardado de la pausa iba a la mitad,
        // primero ese).
        await EsperarGuardadoAsync(motor);

        if (motor.Libro.HayCambios)
        {
            HojaEstadoText.Text = $"«{leyenda}» terminó en {resultado.Tiempo.TotalSeconds:0.0} s; guardando lo que dejó en el libro…";
            await GuardarCalculoAsync(ruta);
        }

        _hojaFirma = string.Empty;
        _appClave = string.Empty;
        _firmaVivos = string.Empty;
        LlenarPestanasDeHoja();

        switch (resultado.Estado)
        {
            case EstadoMacro.Terminada:
                HojaEstadoText.Text = $"Listo: «{leyenda}» (CadLink, sin Excel, {resultado.Tiempo.TotalSeconds:0.0} s)." + sinCalcular;
                break;
            case EstadoMacro.Detenida:
                HojaEstadoText.Text = $"«{leyenda}» se detuvo. Lo que alcanzó a hacer se quedó, como en Excel.";

                // CadLink dejó de esperar a ETABS o SAP2000, que no contestaba (EsperaDeOtroPrograma):
                // se dice por qué y qué revisar antes de volver a pulsar el botón.
                if (resultado.Mensaje is { Length: > 0 } porque && porque != MacroDetenida.PorOmision)
                {
                    HojaEstadoText.Text = $"«{leyenda}» se detuvo: " + porque.Split('\n')[0];
                    MessageBox.Show(this, porque, "Macro «" + leyenda + "»", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                break;
            default:
                HojaEstadoText.Text = $"«{leyenda}» se detuvo por un error ({resultado.Donde}).";
                MessageBox.Show(this,
                    resultado.Mensaje + (string.IsNullOrEmpty(resultado.Donde) ? string.Empty : "\n\nEn: " + resultado.Donde) +
                    "\n\nLo que la macro alcanzó a hacer se quedó en el libro, como en Excel." +
                    (anfitrion.Ultimos.Count > 0 ? "\n\nÚltimo aviso: " + anfitrion.Ultimos[^1] : string.Empty),
                    "Macro «" + leyenda + "»", MessageBoxButton.OK, MessageBoxImage.Warning);
                break;
        }

        // Los libros aparte que hizo un boton de CadLink (DISEÑAR TODAS LAS TRABES, DISEÑAR TRABE, AGREGAR TRABE):
        // en el panel, y el de una sola trabe se abre aqui (MainWindow.CopiasDeBotones.cs).
        AbrirCopiaDeUnBoton(anfitrion.Copias, macro);

        await PintarHojaAsync();
        return true;
    }

    private void OnDetenerMacro(object sender, RoutedEventArgs e)
    {
        _detenerMacro?.Cancel();
        HojaEstadoText.Text = "Deteniendo la macro…";
    }

    /// <summary>La ultima celda que el usuario toco en la app (para ActiveCell, como «ENVIAR FILA ACTIVA»).</summary>
    private (int Fila, int Columna)? _celdaActivaApp;

    /// <summary>
    /// Despues de que el usuario escribe un dato en la app: el Worksheet_Change de la hoja, si lo
    /// tiene (en CARGAS filtra la tabla; en DATOS de muros acomoda lo que sale en la memoria), como
    /// lo haria Excel al escribir en la celda.
    /// </summary>
    private async Task EventoDeHojaAsync(string ruta, string hoja, int fila, int columna)
    {
        var macros = MacrosDe(ruta);

        if (macros is null || _macroCorriendo)
        {
            return;
        }

        var codigo = macros.Fuentes.HojaPorCodigo.FirstOrDefault(kv => string.Equals(kv.Value, hoja, StringComparison.OrdinalIgnoreCase)).Key;

        if (codigo is null || !macros.TieneEvento(codigo, "Worksheet_Change") || !_motores.TryGetValue(ruta, out var motor))
        {
            return;
        }

        var formato = _armadorHojas.Libro(ruta, out _);

        if (formato is null)
        {
            return;
        }

        var anfitrion = new AnfitrionDeMacros(this, Path.GetFileNameWithoutExtension(ruta));
        _macroCorriendo = true;
        ResultadoMacro? r;

        try
        {
            r = await Task.Run(() =>
            {
                motor.Turno.Wait();

                try
                {
                    return macros.Evento(codigo, "Worksheet_Change", motor.Libro, formato, ruta, anfitrion, hoja, new RangoCeldas(fila, columna, fila, columna));
                }
                finally
                {
                    motor.Turno.Release();
                }
            });
        }
        finally
        {
            _macroCorriendo = false;
        }

        if (r is null)
        {
            return;
        }

        if (r.Estado != EstadoMacro.Terminada)
        {
            HojaEstadoText.Text += $" · La macro de la hoja (Worksheet_Change) no se pudo correr en CadLink: {r.Mensaje}";
            return;
        }

        _hojaFirma = string.Empty;
        _appClave = string.Empty;
    }

    /// <summary>Los cuadros y la barra de estado de la macro, en CadLink; ETABS y SAP2000 por su API.</summary>
    private sealed class AnfitrionDeMacros : IAnfitrionVba
    {
        private readonly MainWindow _ventana;
        private readonly string _libro;
        private readonly CadLink.Memorias.Proyecto.HojaCatalogo? _entrada;
        private readonly bool _conReloj;
        private string? _ultimoEstado;

        /// <summary>
        /// «conReloj»: un boton, cuya barra de estado la pone el reloj de la ventana (MainWindow.Fluidez.cs, EmpezarBarraDeLaMacro):
        /// la barra de la macro solo se guarda aqui. Sin reloj (el Worksheet_Change de una hoja), se pone como antes.
        /// </summary>
        public AnfitrionDeMacros(MainWindow ventana, string libro, CadLink.Memorias.Proyecto.HojaCatalogo? entrada = null, bool conReloj = false)
        {
            _ventana = ventana;
            _libro = libro;
            _entrada = entrada;
            _conReloj = conReloj;
        }

        /// <summary>Lo ultimo que la macro puso en Application.StatusBar (null: la de siempre). Lo lee el reloj de la ventana.</summary>
        public string? UltimoEstado => Volatile.Read(ref _ultimoEstado);

        /// <summary>Las copias del libro que hizo la macro (CadLink.Copias: un libro por trabe): su ruta y si es nueva.</summary>
        public List<(string Ruta, bool Nueva)> Copias { get; } = new();

        /// <summary>Donde van las copias: las hojas de la memoria abierta, o las copias sueltas. Sin entrada del catalogo, ninguna.</summary>
        public string? CarpetaDeCopias() => _entrada is null ? null : _ventana.Dispatcher.Invoke(() => _ventana.CarpetaDeCopias());

        /// <summary>La hoja de la empresa del libro (Plantillas/Hojas).</summary>
        public string? PlantillaDelLibro() => _entrada is null ? null : _ventana.Dispatcher.Invoke(() => _ventana.PlantillaDe(_entrada));

        /// <summary>Una copia escrita por la macro: a la memoria abierta, en su seccion (MainWindow.CopiasDeBotones.cs).</summary>
        public void CopiaLista(string ruta, string nombre, bool nueva)
        {
            lock (Copias)
            {
                Copias.Add((ruta, nueva));
            }

            var entrada = _entrada;

            // Lo que hay que leer de la copia se lee aqui, en el hilo de la macro; a la ventana solo le toca agregarla.
            var leidas = nueva && entrada is not null ? _ventana.LeerCopiaFueraDeLaVentana(ruta) : null;
            _ventana.Dispatcher.Invoke(() => _ventana.CopiaDeUnBoton(ruta, nueva, entrada, leidas));
        }

        /// <summary>Los ultimos avisos (Debug.Print y lo que paso por dentro), para explicar un error.</summary>
        public List<string> Ultimos { get; } = new();

        private string Titulo(string titulo) =>
            string.IsNullOrWhiteSpace(titulo) || titulo == "Microsoft Excel" ? _libro + " · CadLink" : titulo;

        public int Mensaje(string texto, int botones, string titulo)
        {
            var tipo = (botones & 7) switch
            {
                1 or 2 or 5 => MessageBoxButton.OKCancel,
                3 => MessageBoxButton.YesNoCancel,
                4 => MessageBoxButton.YesNo,
                _ => MessageBoxButton.OK,
            };
            var icono = (botones & 0x70) switch
            {
                16 => MessageBoxImage.Error,
                32 => MessageBoxImage.Question,
                48 => MessageBoxImage.Warning,
                64 => MessageBoxImage.Information,
                _ => MessageBoxImage.None,
            };
            var segundo = (botones & 0x300) == 256;
            var omision = tipo switch
            {
                MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel => segundo ? MessageBoxResult.No : MessageBoxResult.Yes,
                MessageBoxButton.OKCancel => segundo ? MessageBoxResult.Cancel : MessageBoxResult.OK,
                _ => MessageBoxResult.OK,
            };

            var r = _ventana.Dispatcher.Invoke(() => MessageBox.Show(_ventana, texto, Titulo(titulo), tipo, icono, omision));

            return r switch
            {
                MessageBoxResult.Yes => 6,
                MessageBoxResult.No => 7,
                MessageBoxResult.Cancel => (botones & 7) == 2 ? 3 : 2,
                MessageBoxResult.OK => (botones & 7) is 2 or 5 ? 4 : 1,
                _ => 2,
            };
        }

        public string? Pedir(string texto, string titulo, string porOmision) =>
            _ventana.Dispatcher.Invoke(() => _ventana.PedirTexto(texto, Titulo(titulo), porOmision));

        public void Estado(string? texto)
        {
            Volatile.Write(ref _ultimoEstado, texto);

            // La de un boton la pone el reloj de la ventana (a lo mas dos veces por segundo): una macro que escribe su barra en
            // cada renglon ya no le manda un pedido por renglon a la ventana.
            if (!_conReloj)
            {
                _ventana.Dispatcher.InvokeAsync(() => _ventana.HojaEstadoText.Text = "▶ " + (texto ?? "Corriendo la macro en CadLink…"));
            }
        }

        public void Anotar(string linea)
        {
            lock (Ultimos)
            {
                Ultimos.Add(linea);

                if (Ultimos.Count > 200)
                {
                    Ultimos.RemoveAt(0);
                }
            }
        }

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => ObjetosCsi.Crear(clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public ObjetoExterno? Obtener(string? ruta, string? clase) => ObjetosCsi.Obtener(ruta, clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public Type? Tipo(string nombre) => ObjetosCsi.Tipo(nombre);

        public IEnumerable<Type> QuienDeclara(string miembro) => ObjetosCsi.QuienDeclara(miembro);

        /// <summary>Al terminar la macro, en su hilo: ETABS y SAP2000 vuelven a las unidades que tenían.</summary>
        public void AlTerminar() => ObjetosCsi.AlTerminarLaMacro(Anotar);

        /// <summary>CadLink dejó de esperar a ese programa (en el hilo de la macro): al terminar no se le piden sus unidades.</summary>
        public void NoContesto(string programa) => ObjetosCsi.NoContesto(programa);
    }

    /// <summary>El InputBox de una macro: el texto, una caja con lo que propone, Aceptar y Cancelar. Null si se cancela.</summary>
    private string? PedirTexto(string texto, string titulo, string porOmision)
    {
        var caja = new TextBox { Text = porOmision, Margin = new Thickness(0, 10, 0, 0), MinWidth = 320 };
        var aceptar = new Button { Content = "Aceptar", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var cancelar = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90 };
        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        botones.Children.Add(aceptar);
        botones.Children.Add(cancelar);
        var raiz = new StackPanel { Margin = new Thickness(16) };
        raiz.Children.Add(new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 });
        raiz.Children.Add(caja);
        raiz.Children.Add(botones);

        var ventana = new Window
        {
            Title = titulo,
            Owner = this,
            Content = raiz,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
        };

        aceptar.Click += (_, _) => ventana.DialogResult = true;
        ventana.Loaded += (_, _) =>
        {
            caja.Focus();
            caja.SelectAll();
        };

        return ventana.ShowDialog() == true ? caja.Text : null;
    }
}
