using System.IO;
using System.Windows;
using System.Windows.Threading;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;

namespace CadLink.App;

/// <summary>
/// Que las macros corran sin que se trabe la ventana (ronda 9: «que las macros sirvan sin que se trabe la app, la extracción
/// de elementos mecánicos, etc.»).
/// </summary>
/// <remarks>
/// <para>
/// Lo que se midio (tools/prueba-macros-etabs, modo «fluidez», con el ETABS de prueba y modelos de tamaño real: Rev. Muros con
/// 350 muros en 10 niveles, trabes con 1 500 barras): la macro ya corria en su hilo y le pedia poco a esta ventana (los cuadros y
/// la barra de estado). Lo que la trababa estaba alrededor de la macro:
/// </para>
/// <list type="bullet">
/// <item>al pulsar el boton, lo que el usuario acababa de escribir se guardaba y se volvia a leer EN ESTE HILO
/// (GuardarCalculoAhora): en Rev. Muros, 1.6 a 3 s sin responder antes de que la macro empezara;</item>
/// <item>mientras corria, el reloj de la vista (cada 1.5 s) empezaba a pintar la hoja con el libro de antes de la macro y se
/// quedaba esperando el turno del libro; al terminar la macro, ese pintado viejo iba primero (armar la app de la hoja otra vez,
/// segundos en Rev. Muros) y el guardado esperaba detras; luego otro pintado;</item>
/// <item>la barra de estado decia «Corriendo…» y nada mas, sin saber cuanto llevaba ni que hacia; cada barra de estado de la
/// macro era un Dispatcher.InvokeAsync con prioridad Normal (antes que pintar y que el raton);</item>
/// <item>cada libro que hace «DISEÑAR TODAS LAS TRABES» se leia, recalculaba y buscaba sus secciones en este hilo, uno por uno,
/// mientras la macro esperaba;</item>
/// <item>lo que el usuario escribia en la pagina mientras corria la macro se quedaba en la pagina sin calcularse.</item>
/// </list>
/// <para>
/// Ahora: lo escrito se guarda antes en segundo plano; mientras corre un boton la vista no se rehace (se pinta una vez al
/// terminar, despues del unico guardado); la barra la pone un reloj de esta ventana dos veces por segundo, con lo que la macro
/// escribio en Application.StatusBar y lo que CadLink sabe (ProgresoDeMacro: el procedimiento, el tiempo, las llamadas a ETABS y
/// las celdas escritas), sin que la macro le pida nada; la pagina dice que la macro esta corriendo y no deja escribir (se puede
/// desplazar, cambiar de pestaña y pulsar «Detener macro»); y cada copia de un boton se lee en el hilo de la macro, antes de
/// pasarla aqui. Lo pesado de guardar tambien bajo (CadLink.Memorias/Calculo/EscritorLibro.cs).
/// </para>
/// </remarks>
public partial class MainWindow
{
    /// <summary>Un boton de macro esta corriendo (no un Worksheet_Change): la vista de la hoja no se rehace hasta que termine.</summary>
    private bool _botonCorriendo;

    /// <summary>El reloj de la barra de estado mientras corre un boton.</summary>
    private DispatcherTimer? _relojDeLaMacro;

    /// <summary>
    /// La barra de estado mientras corre el boton: dos veces por segundo, con prioridad Background (despues de pintar y de
    /// atender al raton y al teclado), lee lo que lleva la macro. La macro no le pide nada a la ventana para esto.
    /// </summary>
    private void EmpezarBarraDeLaMacro(string leyenda, MacrosDelLibro macros, AnfitrionDeMacros anfitrion)
    {
        _relojDeLaMacro?.Stop();
        var reloj = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        reloj.Tick += (_, _) => HojaEstadoText.Text = TextoDeLaBarra(leyenda, macros.Progreso, anfitrion.UltimoEstado);
        _relojDeLaMacro = reloj;
        reloj.Start();
    }

    private void TerminarBarraDeLaMacro()
    {
        _relojDeLaMacro?.Stop();
        _relojDeLaMacro = null;
    }

    /// <summary>
    /// «▶ ExportarElemMecanicosB: 1 240 de 3 600 resultados · M3_ElemMeca_DIN_B · 12 s · 3 520 llamadas a ETABS o SAP2000»: lo que
    /// escribio la macro en su barra de estado (si escribio) y lo que CadLink sabe de ella.
    /// </summary>
    private static string TextoDeLaBarra(string leyenda, ProgresoDeMacro progreso, string? barraDeLaMacro)
    {
        var lleva = progreso.Corriendo ? progreso.Texto() : "preparando el libro";
        var dice = string.IsNullOrWhiteSpace(barraDeLaMacro) ? $"«{leyenda}» en CadLink" : barraDeLaMacro.Trim();
        return $"▶ {dice} · {lleva} · la ventana sigue libre; para pararla pulsa «{EsperaDeOtroPrograma.BotonDetener}».";
    }

    /// <summary>
    /// Lo que el usuario escribio y aun no se guarda va al archivo antes de la macro (si no se pudiera terminar en CadLink, el
    /// libro vuelve a lo del archivo), en segundo plano: antes era GuardarCalculoAhora en este hilo.
    /// </summary>
    private async Task GuardarAntesDeLaMacroAsync(string ruta)
    {
        if (!_motores.TryGetValue(ruta, out var m) || !m.Libro.HayCambios)
        {
            return;
        }

        HojaEstadoText.Text = "Guardando lo que escribiste antes de correr la macro…";

        // El que iba en segundo plano se deja: este guarda ya.
        m.Guardando?.Cancel();
        string? error = null;
        LoGuardado? leido = null;
        var buscarSecciones = !_sinSeccionesDeLibro.Contains(ruta);

        await Task.Run(() =>
        {
            m.Turno.Wait();

            try
            {
                if (m.Libro.HayCambios)
                {
                    m.Libro.Guardar(ruta);
                    leido = LeerLoGuardado(ruta, buscarSecciones);
                }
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

        Guardado(ruta, m, error, leido);
    }

    /// <summary>Si un guardado de segundo plano de este libro va a la mitad, se espera a que termine (sin trabar la ventana).</summary>
    private static async Task EsperarGuardadoAsync(MotorDeLibro m)
    {
        while (m.Guardando is not null)
        {
            await Task.Delay(50);
        }
    }

    /// <summary>
    /// La pagina de la hoja dice que la macro esta corriendo y no deja escribir ni pulsar sus botones mientras tanto (lo que se
    /// escribiera no entraria al calculo: lo tiene la macro). Se puede desplazar. Al terminar se quita.
    /// </summary>
    private async Task BloquearVistaDeLaHojaAsync(bool bloquear, string leyenda)
    {
        if (_vistaHoja?.CoreWebView2 is not { } core)
        {
            return;
        }

        var aviso = $"▶ Corre «{leyenda}» en CadLink: mientras tanto no se puede escribir en el libro. Puedes desplazarte, cambiar de pestaña " +
                    $"o pulsar «{EsperaDeOtroPrograma.BotonDetener}» (abajo).";
        var js = bloquear
            ? "(function(t){var d=document.getElementById('cadlink-macro');if(!d){d=document.createElement('div');d.id='cadlink-macro';" +
              "d.setAttribute('role','status');d.style.cssText='position:fixed;left:0;right:0;top:0;z-index:2147483647;padding:8px 14px;" +
              "background:#9a3412;color:#fff;font:600 13px \"Segoe UI\",Arial,sans-serif;box-shadow:0 2px 6px rgba(0,0,0,.35)';" +
              "document.body.appendChild(d);}d.textContent=t;" +
              "document.querySelectorAll('input,select,textarea,button').forEach(function(e){if(!e.disabled){e.disabled=true;e.setAttribute('data-cadlink-macro','1');}});" +
              "document.querySelectorAll('[contenteditable=\"true\"]').forEach(function(e){e.setAttribute('contenteditable','false');e.setAttribute('data-cadlink-macro','2');});" +
              "})(" + System.Text.Json.JsonSerializer.Serialize(aviso) + ")"
            : "(function(){var d=document.getElementById('cadlink-macro');if(d){d.remove();}" +
              "document.querySelectorAll('[data-cadlink-macro]').forEach(function(e){if(e.getAttribute('data-cadlink-macro')==='2'){e.setAttribute('contenteditable','true');}" +
              "else{e.disabled=false;}e.removeAttribute('data-cadlink-macro');});})()";

        try
        {
            await core.ExecuteScriptAsync(js);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            // La pagina se estaba cargando: al terminar la macro se vuelve a pintar de todos modos.
        }
    }

    /// <summary>
    /// Una copia que escribio un boton de CadLink, leida en el hilo de la macro antes de pasarla a la ventana: el libro para la
    /// memoria (ArmadorMemoria.Libro, que en un libro chico tambien lo recalcula) y sus secciones. Asi AgregarLibro no lee nada en
    /// la ventana (antes: un libro leido dos veces y recalculado por cada copia de «DISEÑAR TODAS LAS TRABES»).
    /// </summary>
    private (List<SeccionDelLibro> Secciones, bool ConTabla)? LeerCopiaFueraDeLaVentana(string ruta)
    {
        try
        {
            _armador?.Libro(ruta, out _);
            var libro = LibroConFormato.Abrir(ruta);
            var secciones = SeccionesDelLibro.Leer(libro);
            return (secciones, secciones.Count > 0 || SeccionesDelLibro.TieneLaTabla(libro));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return null;
        }
    }

    /// <summary>Las secciones ya leidas de un libro (LeerCopiaFueraDeLaVentana), como las pasa SincronizarSeccionesDeLibro.</summary>
    private void PasarSeccionesLeidas(string ruta, List<SeccionDelLibro> secciones, bool conTabla)
    {
        if (!conTabla)
        {
            _sinSeccionesDeLibro.Add(ruta);
        }
        else
        {
            _sinSeccionesDeLibro.Remove(ruta);
        }

        PasarSeccionesDeLibro(ruta, secciones);
    }
}
