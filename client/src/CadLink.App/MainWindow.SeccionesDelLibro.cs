using System.Globalization;
using CadLink.App.Models;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.App;

/// <summary>
/// Las secciones del libro de castillos y cadenas pasan solas a la pestaña «Secciones Concreto».
/// </summary>
/// <remarks>
/// <para>
/// Cada vez que el libro se agrega a la memoria o se guarda (en CadLink o en Excel), se lee su
/// tabla (<see cref="SeccionesDelLibro"/>) y cada renglon con ID se vuelve una seccion: si ya hay
/// una con ese ID se ACTUALIZAN sus medidas y su armado; si no, se agrega al final.
/// </para>
/// <para>
/// Nunca se borra ninguna: las secciones capturadas a mano en la pestaña se quedan como estan,
/// y si un ID se quita del libro, su seccion se queda (puede tener cosas que se agregaron en la
/// pestaña, como la longitud o la escala). Solo se tocan los campos que vienen del libro.
/// </para>
/// </remarks>
public partial class MainWindow
{
    /// <summary>Lo ultimo que se paso de cada libro, para no repetir el trabajo si no cambio.</summary>
    private readonly Dictionary<string, string> _seccionesYaPasadas = new(StringComparer.OrdinalIgnoreCase);

    private void SincronizarSeccionesDeLibro(string ruta)
    {
        List<SeccionDelLibro> secciones;

        try
        {
            if (!File.Exists(ruta) || Path.GetFileName(ruta).StartsWith("~$", StringComparison.Ordinal))
            {
                return;
            }

            var libro = LibroConFormato.Abrir(ruta);
            secciones = SeccionesDelLibro.Leer(libro);

            // Si no trae la tabla, el guardado de CadLink no la vuelve a buscar (MainWindow.Rapidez.cs).
            if (secciones.Count == 0 && !SeccionesDelLibro.TieneLaTabla(libro))
            {
                _sinSeccionesDeLibro.Add(ruta);
            }
            else
            {
                _sinSeccionesDeLibro.Remove(ruta);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            // A media escritura de Excel: el vigilante vuelve a avisar cuando termina.
            return;
        }

        PasarSeccionesDeLibro(ruta, secciones);
    }

    /// <summary>
    /// Las secciones ya leidas del libro, a la pestaña (las lee SincronizarSeccionesDeLibro, o el guardado de
    /// CadLink en segundo plano: MainWindow.Rapidez.cs).
    /// </summary>
    private void PasarSeccionesDeLibro(string ruta, List<SeccionDelLibro> secciones)
    {
        if (secciones.Count == 0)
        {
            return;
        }

        var huella = string.Join("|", secciones);

        if (_seccionesYaPasadas.TryGetValue(ruta, out var antes) && antes == huella)
        {
            return;
        }

        _seccionesYaPasadas[ruta] = huella;
        var nuevas = 0;
        var cambiadas = 0;

        foreach (var s in secciones)
        {
            var fila = _datos.SeccionesConcreto.FirstOrDefault(r => string.Equals(r.Id?.Trim(), s.Id, StringComparison.OrdinalIgnoreCase));
            var esNueva = fila is null;

            if (fila is null)
            {
                // El elemento primero: al ponerlo, el ID toma su prefijo; luego el ID completo.
                fila = new SeccionConcretoRow { Elemento = SeccionesDelLibro.ElementoDe(s.Id) };
                fila.Id = s.Id;
            }

            var antesDeAplicar = FirmaFila(fila);
            Aplicar(fila, s);

            if (esNueva)
            {
                _datos.SeccionesConcreto.Add(fila);
                nuevas++;
            }
            else if (FirmaFila(fila) != antesDeAplicar)
            {
                cambiadas++;
            }
        }

        if (nuevas + cambiadas == 0)
        {
            return;
        }

        var texto = $"Secciones Concreto: {nuevas} nueva(s) y {cambiadas} actualizada(s) desde «{Path.GetFileName(ruta)}».";
        StatusText.Text = texto;

        if (_memoria is not null)
        {
            Estado(texto);
        }
    }

    private static string FirmaFila(SeccionConcretoRow r) => string.Join(";",
        r.BaseCm, r.AlturaCm, r.RecubrimientoCm, r.Fc, r.NEsqSup, r.DiamEsqSup, r.NEsqInf, r.DiamEsqInf,
        r.NIntSup, r.DiamIntSup, r.NIntInf, r.DiamIntInf, r.Estribo, r.SeparacionCm);

    /// <summary>
    /// Pasa una seccion del libro a la fila. Las varillas se reparten en dos lechos (arriba y
    /// abajo), primero las del primer diametro y luego las del segundo, como se arma un
    /// castillo o una cadena.
    /// </summary>
    private static void Aplicar(SeccionConcretoRow fila, SeccionDelLibro s)
    {
        fila.BaseCm = s.T;
        fila.AlturaCm = s.H;

        if (s.Recubrimiento > 0)
        {
            fila.RecubrimientoCm = s.Recubrimiento;
        }

        if (s.Fc > 0)
        {
            fila.Fc = s.Fc.ToString("0.##", CultureInfo.InvariantCulture);
        }

        var arriba1 = (s.N1 + 1) / 2;
        fila.NEsqSup = arriba1;
        fila.NEsqInf = s.N1 - arriba1;
        fila.DiamEsqSup = SeccionesDelLibro.Diametro(s.Diam1);
        fila.DiamEsqInf = fila.NEsqInf > 0 ? SeccionesDelLibro.Diametro(s.Diam1) : string.Empty;

        var arriba2 = (s.N2 + 1) / 2;
        fila.NIntSup = s.N2 > 0 ? arriba2 : 0;
        fila.NIntInf = s.N2 > 0 ? s.N2 - arriba2 : 0;
        fila.DiamIntSup = s.N2 > 0 ? SeccionesDelLibro.Diametro(s.Diam2) : string.Empty;
        fila.DiamIntInf = fila.NIntInf > 0 ? SeccionesDelLibro.Diametro(s.Diam2) : string.Empty;

        if (s.Estribo > 0)
        {
            fila.Estribo = SeccionesDelLibro.Diametro(s.Estribo);
        }

        if (SeccionesDelLibro.Separacion(s) is { Length: > 0 } sep)
        {
            fila.SeparacionCm = sep;
        }
    }

    /// <summary>Todos los libros de la memoria abierta (al abrirla).</summary>
    private void SincronizarSeccionesDeLaMemoria()
    {
        if (_memoria is null || _rutaMemoria is null)
        {
            return;
        }

        foreach (var f in _memoria.Secciones.Select(x => x.Fuente).Where(f => f is { Archivo.Length: > 0 }).Distinct())
        {
            SincronizarSeccionesDeLibro(ArchivoMemoria.Absoluta(CarpetaMemoria, f!.Archivo));
        }
    }
}
