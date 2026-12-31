using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CadLink.Memorias.Vista3D;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CadLink.App;

// ============================================================================
//  LA VISTA 3D DEL MODELO CON EL MOTOR GRAFICO DE STRUCTURAL DESIGN
//
//  Se pidio: «en mi vista 3D ocupa el motor grafico de structural design». La pestaña «Vista 3D» del
//  visor del modelo es ahora un WebView2 con three.js, como el 3D de STRUCTURAL DESIGN: camara
//  ortografica que abre como «Set 3D View» de ETABS, luz, aristas, suelo grillado, cubo de vistas y
//  cada pieza con su seccion real extruida (CadLink.Memorias/Vista3D).
//
//  LOS MISMOS CONTROLES DE SIEMPRE. Las casillas de «Mostrar», los botones de las vistas y la lista
//  del corte siguen en WPF y le mandan a la pagina lo que toca (vista.aplicar y vista.preset). La
//  pagina se vuelve a escribir solo cuando cambia el MODELO; el tema, los filtros y el corte se le
//  mandan sin recargarla, asi no se pierde el punto de vista.
//
//  LA VISTA EXTRUIDA SE ESCONDE mientras el motor funciona: la vista nueva ya es extruida (con la
//  seccion real, no un prisma rectangular) y tener dos pestañas que enseñan lo mismo solo confunde.
//
//  EL RESPALDO. Si no hay WebView2 Runtime, o la pagina avisa que no hay WebGL (una tarjeta de video
//  sin soporte, un escritorio remoto viejo), se vuelve a las dos vistas pintadas en WPF de siempre
//  (VistaModelo.Dibujar3D y DibujarExtruido), con su pestaña extruida.
//
//  EL «ESPACIO AEREO». El WebView2 es una ventana de Windows dentro de la de WPF, y la pestaña entera
//  esta dentro de un ScrollViewer: al desplazarse, una ventana hija no se recorta sola y pintaria encima
//  de la barra de botones. RecortarVista3D le pone a la ventana la region que de verdad se ve
//  (SetWindowRgn) cada vez que cambia el acomodo.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public partial class MainWindow
{
    private WebView2? _web3D;

    /// <summary>El arranque del WebView2 del 3D, uno solo aunque lo pidan varios redibujos a la vez.</summary>
    private Task<bool>? _web3DArranque;

    /// <summary>No hay motor (sin WebView2 Runtime o sin WebGL): se usan los lienzos de WPF.</summary>
    private bool _web3DSinMotor;

    /// <summary>La página ya se escribió al menos una vez, y con este modelo.</summary>
    private bool _web3DCargado;

    private object? _web3DModelo;

    /// <summary>La página avisó que terminó de armarse: ya entiende <c>vista.aplicar</c>.</summary>
    private bool _web3DLista;

    private int _vuelta3D;

    private ScrollViewer? _scroll3D;

    private Rect _recorte3D = Rect.Empty;

    /// <summary>¿La vista 3D la dibuja el motor de STRUCTURAL DESIGN?</summary>
    private bool Vista3DConMotor => !_web3DSinMotor && _web3D?.CoreWebView2 is not null;

    private static string RutaVista3D()
    {
        var carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "vista3d");
        Directory.CreateDirectory(carpeta);
        return Path.Combine(carpeta, "modelo.html");
    }

    /// <summary>Tema, filtros y corte de la vista, tal como están en la ventana.</summary>
    private EstadoVista3D EstadoDelVisor3D() => new()
    {
        Oscuro = Tema.Oscuro,
        VerColumnas = VerColumnasChk.IsChecked == true,
        VerTrabes = VerTrabesChk.IsChecked == true,
        VerDiagonales = VerDiagonalesChk.IsChecked == true,
        VerMuros = VerMurosChk.IsChecked == true,
        VerLosas = VerLosasChk.IsChecked == true,
        CorteEje = _vista.CorteEje,
        CorteEnX = _vista.CorteEnX,
        CorteOrdenada = _vista.CorteOrdenada,
        CorteEspesorM = _vista.CorteEspesorM,
        CorteHaciaMas = _vista.CorteHaciaMas,
    };

    /// <summary>
    /// Pone la vista 3D al día: escribe la página si cambió el modelo y, si no, le manda el estado.
    /// </summary>
    private async Task ActualizarVista3DAsync()
    {
        if (_web3DSinMotor || !await AsegurarVista3DAsync() || _web3D?.CoreWebView2 is not { } core)
        {
            return;
        }

        try
        {
            var (r, g, b) = PaginaVista3D.Fondo(Tema.Oscuro);
            _web3D.DefaultBackgroundColor = System.Drawing.Color.FromArgb(r, g, b);
            var estado = EstadoDelVisor3D();
            var modelo = _vista.Modelo;

            if (!_web3DCargado || !ReferenceEquals(_web3DModelo, modelo))
            {
                _web3DCargado = true;
                _web3DModelo = modelo;
                _web3DLista = false;

                // La escena y la página fuera del hilo de la ventana: un modelo grande son miles de piezas.
                var html = await Task.Run(() => PaginaVista3D.Html(EscenaDelModelo.Json(modelo), estado));
                var ruta = RutaVista3D();
                await File.WriteAllTextAsync(ruta, html, new UTF8Encoding(false));
                core.Navigate(new Uri(ruta).AbsoluteUri + "?v=" + (++_vuelta3D).ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }

            if (_web3DLista)
            {
                await core.ExecuteScriptAsync("window.vista && vista.aplicar(" + EscenaVista3D.EstadoJson(estado) + ")");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or COMException)
        {
            UsarLienzos3D("No se pudo abrir la vista 3D: " + ex.Message);
        }
    }

    /// <summary>Un botón de vista (ISO, FRENTE, LADO, PLANTA, ENCUADRAR) en la página.</summary>
    private async Task PresetVista3DAsync(string? nombre)
    {
        if (!Vista3DConMotor || !_web3DLista || _web3D?.CoreWebView2 is not { } core
            || nombre is not ("ISO" or "FRENTE" or "LADO" or "PLANTA" or "ENCUADRAR"))
        {
            return;
        }

        try
        {
            await core.ExecuteScriptAsync("window.vista && vista.preset('" + nombre + "')");
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException)
        {
        }
    }

    private Task<bool> AsegurarVista3DAsync() => _web3DArranque ??= CrearVista3DAsync();

    private async Task<bool> CrearVista3DAsync()
    {
        try
        {
            var wv = new WebView2();
            var (r, g, b) = PaginaVista3D.Fondo(Tema.Oscuro);
            wv.DefaultBackgroundColor = System.Drawing.Color.FromArgb(r, g, b);
            Vista3DWebHost.Child = wv;
            Vista3DWebHost.Visibility = Visibility.Visible;

            // Si la pestaña no está a la vista, esto espera a que se abra: el WebView2 necesita su ventana.
            await wv.EnsureCoreWebView2Async(await EntornoWebAsync());
            var s = wv.CoreWebView2.Settings;
            s.AreDevToolsEnabled = false;
            s.IsStatusBarEnabled = false;

            // El botón derecho mueve la vista: el menú del navegador estorbaría. Y Ctrl + rueda no
            // agranda la página: la rueda ya es el zoom del modelo.
            s.AreDefaultContextMenusEnabled = false;
            s.IsZoomControlEnabled = false;
            wv.CoreWebView2.WebMessageReceived += OnVista3DMensaje;
            wv.CoreWebView2.NavigationCompleted += (_, e) =>
            {
                // Una navegación cortada por la siguiente (se leyó otro modelo) no es una falla.
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    UsarLienzos3D("La vista 3D no cargó (" + e.WebErrorStatus + ").");
                }
            };
            _web3D = wv;
            wv.LayoutUpdated += (_, _) => RecortarVista3D();

            // Con el motor, la pestaña extruida sobra: la vista 3D ya enseña cada pieza con su sección.
            Vista3DCanvas.Visibility = Visibility.Collapsed;

            if (ReferenceEquals(VistaTabs.SelectedItem, ExtruidaTab))
            {
                VistaTabs.SelectedIndex = 0;
            }

            ExtruidaTab.Visibility = Visibility.Collapsed;
            return true;
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or InvalidOperationException)
        {
            UsarLienzos3D(null);
            return false;
        }
    }

    /// <summary>Lo que avisa la página: que ya está lista, o que no pudo (sin WebGL).</summary>
    private void OnVista3DMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? tipo = null;
        string? mensaje = null;

        try
        {
            using var j = System.Text.Json.JsonDocument.Parse(e.WebMessageAsJson);

            if (j.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                tipo = j.RootElement.TryGetProperty("tipo", out var t) ? t.GetString() : null;
                mensaje = j.RootElement.TryGetProperty("mensaje", out var m) ? m.GetString() : null;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            return;
        }

        if (tipo == "lista")
        {
            // Lo que haya cambiado mientras cargaba (una casilla, el tema, el corte) se le manda ahora.
            _web3DLista = true;
            _ = ActualizarVista3DAsync();
        }
        else if (tipo == "sinWebGL")
        {
            UsarLienzos3D("La vista 3D necesita WebGL y no está disponible en este equipo" +
                          (string.IsNullOrWhiteSpace(mensaje) ? "" : " (" + mensaje + ")") + ": se usa la vista de siempre.");
        }
    }

    /// <summary>Vuelve a las vistas pintadas en WPF (sin WebView2 o sin WebGL).</summary>
    private void UsarLienzos3D(string? aviso)
    {
        if (_web3DSinMotor)
        {
            return;
        }

        _web3DSinMotor = true;
        _web3DLista = false;

        if (_web3D is { } wv)
        {
            wv.CoreWebView2?.Stop();
            Vista3DWebHost.Child = null;
            wv.Dispose();
            _web3D = null;
        }

        Vista3DWebHost.Child = null;
        Vista3DWebHost.Visibility = Visibility.Collapsed;
        Vista3DCanvas.Visibility = Visibility.Visible;
        ExtruidaTab.Visibility = Visibility.Visible;

        if (aviso is not null)
        {
            StatusText.Text = aviso;
        }

        RedibujarVistas();
    }

    // ======================================================================
    //  EL RECORTE DE LA VENTANA DEL WebView2 AL SCROLLVIEWER
    // ======================================================================

    /// <summary>
    /// Le pone a la ventana del WebView2 solo la parte que se ve dentro del ScrollViewer de la pestaña.
    /// </summary>
    private void RecortarVista3D()
    {
        if (_web3D is not { } wv || !wv.IsVisible || wv.Handle == IntPtr.Zero
            || PresentationSource.FromVisual(wv)?.CompositionTarget is not { } destino)
        {
            return;
        }

        _scroll3D ??= Ancestro<ScrollViewer>(wv);
        var caja = new Rect(0, 0, wv.ActualWidth, wv.ActualHeight);
        var visible = caja;

        if (_scroll3D is { } sv && sv.IsAncestorOf(wv))
        {
            var enSv = wv.TransformToAncestor(sv).TransformBounds(caja);
            enSv.Intersect(new Rect(0, 0, sv.ViewportWidth, sv.ViewportHeight));
            visible = enSv.IsEmpty ? new Rect(0, 0, 0, 0) : sv.TransformToDescendant(wv).TransformBounds(enSv);
        }

        if (visible == _recorte3D)
        {
            return;
        }

        _recorte3D = visible;
        var m = destino.TransformToDevice;

        if (visible.Width >= caja.Width - 0.5 && visible.Height >= caja.Height - 0.5)
        {
            // Entera a la vista: sin región, que es lo normal.
            _ = SetWindowRgn(wv.Handle, IntPtr.Zero, true);
            return;
        }

        var region = CreateRectRgn(
            (int)Math.Floor(visible.Left * m.M11), (int)Math.Floor(visible.Top * m.M22),
            (int)Math.Ceiling(visible.Right * m.M11), (int)Math.Ceiling(visible.Bottom * m.M22));

        // Con éxito, la región pasa a ser de Windows; si falla, hay que soltarla aquí.
        if (region != IntPtr.Zero && SetWindowRgn(wv.Handle, region, true) == 0)
        {
            _ = DeleteObject(region);
        }
    }

    private static T? Ancestro<T>(DependencyObject d) where T : DependencyObject
    {
        for (var p = VisualTreeHelper.GetParent(d); p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is T t)
            {
                return t;
            }
        }

        return null;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int izquierda, int arriba, int derecha, int abajo);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr objeto);
}
