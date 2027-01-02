using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using CadLink.Memorias.Proyecto;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CadLink.App;

/// <summary>
/// La pestaña «Viento (CFE 2020)»: MDOC Viento 2020 dentro de CadLink.
/// </summary>
/// <remarks>
/// <para>
/// MDOC Viento es un programa de Python con interfaz web local, validado contra los ejemplos
/// del manual de CFE. No se reescribe: se arranca como proceso hijo en modo embebido
/// (<c>MDOC_Viento.pyw --embebido</c>), que en vez de abrir su propio navegador escribe el
/// puerto en la primera linea, y su interfaz se muestra aqui en un WebView2.
/// </para>
/// <para>
/// Sus reportes y proyectos se guardan en la carpeta «viento» de la memoria abierta
/// (variable MDOC_CARPETA al arrancar y /api/carpeta al cambiar de memoria). Al generar el
/// reporte en Excel, el vigilante de la carpeta lo agrega solo a la memoria.
/// </para>
/// <para>
/// El proceso termina cuando CadLink cierra su entrada estandar; si CadLink se cae, la
/// tuberia se cierra igual y MDOC se va con el. Python se busca primero junto al programa
/// (el instalador lo trae en la carpeta «python») y si no, el de la PC.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private static readonly HttpClient ClienteViento = new() { Timeout = TimeSpan.FromSeconds(5) };

    private Process? _mdoc;
    private int _puertoViento;
    private WebView2? _vistaViento;
    private bool _arrancandoViento;

    private static string CarpetaMdoc => Path.Combine(AppContext.BaseDirectory, "MdocViento");

    private string? CarpetaVientoDeLaMemoria =>
        _rutaMemoria is null ? null : Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaViento);

    private async Task IniciarVientoAsync()
    {
        if (_arrancandoViento || (_mdoc is not null && !_mdoc.HasExited))
        {
            return;
        }

        _arrancandoViento = true;

        try
        {
            var script = Path.Combine(CarpetaMdoc, "MDOC_Viento.pyw");

            if (!File.Exists(script))
            {
                VientoEstadoText.Text = "No se encontró MDOC Viento en " + CarpetaMdoc + ". Vuelve a instalar CadLink.";
                return;
            }

            VientoEstadoText.Text = "Abriendo MDOC Viento...";
            string? error = null;

            foreach (var (exe, previos) in Pythons())
            {
                var info = new ProcessStartInfo(exe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    WorkingDirectory = CarpetaMdoc,
                };

                foreach (var a in previos)
                {
                    info.ArgumentList.Add(a);
                }

                info.ArgumentList.Add("-u");
                info.ArgumentList.Add(script);
                info.ArgumentList.Add("--embebido");
                info.Environment["MDOC_EMBEBIDO"] = "1";
                info.Environment["PYTHONIOENCODING"] = "utf-8";
                info.Environment["PYTHONUTF8"] = "1";

                if (CarpetaVientoDeLaMemoria is { } carpeta)
                {
                    info.Environment["MDOC_CARPETA"] = carpeta;
                }

                Process? p;

                try
                {
                    p = Process.Start(info);
                }
                catch (Win32Exception)
                {
                    continue;
                }

                if (p is null)
                {
                    continue;
                }

                var linea = p.StandardOutput.ReadLineAsync();
                var listo = await Task.WhenAny(linea, Task.Delay(TimeSpan.FromSeconds(25)));

                if (listo == linea && linea.Result is { } l && l.StartsWith("MDOC_PUERTO=", StringComparison.Ordinal)
                    && int.TryParse(l["MDOC_PUERTO=".Length..], out var puerto))
                {
                    _mdoc = p;
                    _puertoViento = puerto;
                    break;
                }

                error = p.HasExited ? $"{exe} terminó con código {p.ExitCode}" : $"{exe} no respondió";
                Matar(p);
            }

            if (_mdoc is null)
            {
                VientoEstadoText.Text = "No se pudo abrir MDOC Viento: hace falta Python 3.10 o posterior. " +
                                        "Vuelve a instalar CadLink (el instalador lo trae) o instálalo de python.org." +
                                        (error is null ? string.Empty : $" ({error})");
                return;
            }

            if (_vistaViento?.CoreWebView2 is null)
            {
                try
                {
                    var wv = new WebView2();
                    VientoHost.Child = wv;
                    await wv.EnsureCoreWebView2Async(await EntornoWebAsync());
                    _vistaViento = wv;
                }
                catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
                {
                    // Sin WebView2, MDOC se usa en el navegador, como antes.
                    var url = $"http://127.0.0.1:{_puertoViento}/";
                    VientoEstadoText.Text = "Falta el WebView2 Runtime: MDOC Viento se abrió en el navegador (" + url + ").";
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    return;
                }
            }

            // Siempre por 127.0.0.1: el servidor de MDOC rechaza cualquier otro nombre de host.
            _vistaViento.CoreWebView2.Navigate($"http://127.0.0.1:{_puertoViento}/");
            VientoEstadoText.Text = CarpetaVientoDeLaMemoria is { } c
                ? $"MDOC Viento 2020 · los reportes se guardan en la memoria abierta ({c}). El reporte Excel entra solo como sección."
                : "MDOC Viento 2020 · sin memoria abierta: los reportes van a Documentos\\MDOC Viento 2020.";
        }
        finally
        {
            _arrancandoViento = false;
        }
    }

    /// <summary>Los Python a probar, en orden: el que trae CadLink, el lanzador «py» y el «python» del PATH.</summary>
    private static IEnumerable<(string Exe, string[] Previos)> Pythons()
    {
        var propio = Path.Combine(AppContext.BaseDirectory, "python", "python.exe");

        if (File.Exists(propio))
        {
            yield return (propio, Array.Empty<string>());
        }

        yield return ("py", new[] { "-3" });
        yield return ("python", Array.Empty<string>());
    }

    /// <summary>Le dice a MDOC Viento en que carpeta guardar (la de la memoria abierta).</summary>
    private async Task ActualizarCarpetaVientoAsync()
    {
        if (_puertoViento <= 0 || _mdoc is null || _mdoc.HasExited)
        {
            return;
        }

        try
        {
            var cuerpo = JsonSerializer.Serialize(new { carpeta = CarpetaVientoDeLaMemoria ?? string.Empty });
            using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");
            using var r = await ClienteViento.PostAsync($"http://127.0.0.1:{_puertoViento}/api/carpeta", contenido);

            if (r.IsSuccessStatusCode && CarpetaVientoDeLaMemoria is { } c)
            {
                VientoEstadoText.Text = $"MDOC Viento 2020 · los reportes se guardan en la memoria abierta ({c}).";

                // La interfaz muestra la carpeta en «Acerca de»: se recarga para que diga la nueva.
                _vistaViento?.CoreWebView2?.Reload();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            VientoEstadoText.Text = "No se pudo avisar a MDOC Viento de la carpeta nueva: pulsa «Reiniciar».";
        }
    }

    private async void OnVientoReiniciar(object sender, RoutedEventArgs e)
    {
        DetenerViento();
        await IniciarVientoAsync();
    }

    private void DetenerViento()
    {
        var p = _mdoc;
        _mdoc = null;
        _puertoViento = 0;

        if (p is not null)
        {
            Matar(p);
        }
    }

    private static void Matar(Process p)
    {
        try
        {
            if (!p.HasExited)
            {
                // Cerrar la entrada es la señal de MDOC para salir; si en 2 s no salio, se mata.
                p.StandardInput.Close();

                if (!p.WaitForExit(2000))
                {
                    p.Kill(entireProcessTree: true);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or IOException)
        {
        }
        finally
        {
            p.Dispose();
        }
    }
}
