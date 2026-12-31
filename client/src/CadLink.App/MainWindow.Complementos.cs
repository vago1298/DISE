using System.Text.Json;
using CadLink.Memorias.Complementos;

namespace CadLink.App;

/// <summary>
/// «Calcular con …» de la vista de ESPECTRO (ER): la respuesta en roca del sitio con el complemento de ubicacion del
/// equipo, si lo tiene (CadLink.Memorias.Complementos). Sin carpeta de complementos la pagina no muestra el boton y
/// aqui no llega nada.
/// </summary>
/// <remarks>
/// La pagina manda {ubicacion: {lon, lat, contrasena}} (la contraseña solo la primera vez en la sesion). Lo que se
/// hace: abrir el complemento y pedirle la respuesta, fuera del hilo de la ventana (abrir puede tardar un segundo);
/// luego, con el turno del calculo del libro, escribir todo de una vez en la copia de trabajo (V8, Q11, la c, la v y
/// la d, como si se escribieran a mano: SesionDeUbicacion.Poner) y pintar una sola vez. La contraseña no se pone en
/// la barra de estado ni en ningun archivo; el error del complemento («Contraseña incorrecta») sale en la pagina y
/// en la barra, y todo sigue en modo usuario.
/// </remarks>
public partial class MainWindow
{
    /// <summary>Un campo de {ubicacion: …} como texto (la pagina manda texto; un numero tambien sirve).</summary>
    private static string TextoDe(JsonElement o, string nombre) =>
        o.TryGetProperty(nombre, out var x)
            ? x.ValueKind == JsonValueKind.String ? x.GetString() ?? string.Empty : x.ValueKind == JsonValueKind.Number ? x.GetRawText() : string.Empty
            : string.Empty;

    /// <summary>Al cerrar CadLink (MainWindow.Hojas.cs, IniciarHojas): el complemento, si lo hay, suelta sus datos de la memoria.</summary>
    private static void CerrarComplemento() => SesionDeUbicacion.Cerrar();

    private async Task CalcularConComplementoAsync(string ruta, string hoja, string lon, string lat, string? contrasena)
    {
        // Con el libro abierto en Excel no se escribe: la c, la v y la d van en la parte de CadLink de la copia.
        if (!CalculaCadLink(ruta))
        {
            HojaEstadoText.Text = "Cierra el libro en Excel (guárdalo antes si cambiaste algo ahí) y vuelve a pulsar «Calcular con …».";
            return;
        }

        var m = await MotorAsync(ruta);

        if (m is null || !m.Libro.CalculaTodo)
        {
            HojaEstadoText.Text = "CadLink no calcula este libro por su cuenta: la respuesta en roca no se puede poner aquí.";
            return;
        }

        HojaEstadoText.Text = "Calculando la respuesta en roca del sitio…";
        var r = await Task.Run(() => SesionDeUbicacion.CalcularSitio(hoja, lon, lat, contrasena));
        string? error = r.Error;

        if (r.Respuesta is not null)
        {
            // Si se esta guardando el libro, el guardado se deja para la siguiente pausa (como con cualquier dato).
            m.Guardando?.Cancel();
            error = await Task.Run(() =>
            {
                m.Turno.Wait();

                try
                {
                    return SesionDeUbicacion.Poner(m.Libro, hoja, r);
                }
                finally
                {
                    m.Turno.Release();
                }
            });
        }

        if (error is null)
        {
            _hojasPorGuardar.Add(ruta);
            _timerGuardarHoja?.Stop();
            _timerGuardarHoja?.Start();
            _ultimoCambioVivos = DateTime.Now;
            _firmaVivos = string.Empty;
        }

        // Con error el libro no cambia, pero la pagina tiene que mostrar el mensaje: se vuelve a armar.
        _hojaFirma = string.Empty;
        _appClave = string.Empty;
        await PintarHojaAsync();

        // Despues de pintar (pintar tambien escribe en la barra).
        HojaEstadoText.Text = error ?? "● " + SesionDeUbicacion.Texto(r) + " · se guarda solo en unos segundos";
    }
}
