using System.IO;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.App;

/// <summary>
/// Que escribir un dato en la hoja como app no se sienta lento.
/// </summary>
/// <remarks>
/// <para>
/// Lo que se midio (tools/prueba-memorias, modo «tiempos», que hace lo mismo que esta ventana): armar la
/// app con cada dato tarda poco (casi siempre menos de 0.1 s), pero tras la pausa se guardaba el libro
/// (hasta 3.7 s, con el libro ocupado: el dato siguiente esperaba) y luego esta ventana volvia a leer el
/// libro entero en su propio hilo, una vez para las secciones de castillos y otra para la cache, y otra
/// vez lo recalculaba entero si el libro pedia recalcular al abrir (hasta 2.7 s sin responder, en MUROS
/// DE CONCRETO ARMADO). Con la memoria abierta, el vigilante de su carpeta lo leia otra vez y la vista
/// previa se rehacia aunque no se estuviera viendo.
/// </para>
/// <para>
/// Ahora: el guardado se deja para despues si llega un dato (GuardarCalculoAsync se cancela entre formula
/// y formula), lo guardado se lee una vez en segundo plano y lo toman la cache de la pestaña, la de la
/// memoria y las secciones del libro (ArmadorMemoria.LeerGuardadoPorCadLink y Recordar: el archivo ya trae
/// los resultados de CadLink, no hay que recalcularlo), el vigilante no toma por un cambio de fuera lo que
/// CadLink mismo guardo, la vista previa de la memoria se rehace al verla, y la copia de trabajo recien
/// hecha se queda con lo ya leido y calculado de la hoja de la empresa (el primer dato de Rev. Muros no
/// vuelve a leer el libro: eran 8 s).
/// </para>
/// </remarks>
public partial class MainWindow
{
    /// <summary>
    /// Lo que CadLink acaba de guardar, leido en segundo plano: el libro con su formato (sin el recalculo de
    /// ResultadosDeCadLink), la fecha y el tamaño que tenia el archivo al leerlo, las secciones del libro
    /// (null si no se buscaron: la ultima vez el libro no traia la tabla) y si trae la tabla.
    /// </summary>
    private sealed record LoGuardado(LibroConFormato Libro, DateTime Fecha, long Tamano, List<SeccionDelLibro>? Secciones, bool ConTabla);

    /// <summary>
    /// Los libros en los que la ultima vez no estaba la tabla de secciones (castillos y cadenas): no se
    /// vuelve a buscar en cada guardado de CadLink (buscarla lee todas las hojas: 1 s en Rev. Muros). Se
    /// vuelve a buscar cuando el archivo cambia por fuera (SincronizarSeccionesDeLibro).
    /// </summary>
    private readonly HashSet<string> _sinSeccionesDeLibro = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Lee otra vez lo que CadLink acaba de guardar en «ruta» (en segundo plano, sin usar nada de la ventana).
    /// «secciones»: buscar tambien las secciones del libro (en otra lectura, que no se queda en la cache).
    /// Null si no se pudo leer: entonces Guardado lo deja para cuando se pida, como antes.
    /// </summary>
    private static LoGuardado? LeerLoGuardado(string ruta, bool secciones)
    {
        try
        {
            var fi = new FileInfo(ruta);
            var (fecha, tamano) = (fi.LastWriteTimeUtc, fi.Length);

            if (ArmadorMemoria.LeerGuardadoPorCadLink(ruta) is not { } libro)
            {
                return null;
            }

            if (!secciones)
            {
                return new LoGuardado(libro, fecha, tamano, null, false);
            }

            // Otra lectura, que no se queda en la cache: buscar la tabla lee todas las hojas.
            var otra = LibroConFormato.Abrir(ruta);
            var leidas = SeccionesDelLibro.Leer(otra);
            return new LoGuardado(libro, fecha, tamano, leidas, leidas.Count > 0 || SeccionesDelLibro.TieneLaTabla(otra));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return null;
        }
    }

    /// <summary>La fecha y el tamaño del archivo que CadLink guardo por ultima vez, por ruta.</summary>
    private readonly Dictionary<string, (DateTime Fecha, long Tamano)> _guardadoPorCadLink = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Los libros que CadLink esta guardando en segundo plano (GuardarCalculoAsync).</summary>
    private readonly HashSet<string> _guardandoEnCadLink = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// El archivo es el que CadLink acaba de guardar (o lo esta guardando): sus caches ya lo tienen y el
    /// vigilante de la carpeta de la memoria no lo vuelve a leer. Si Excel u otro programa lo cambia, cambian
    /// su fecha o su tamaño y se lee como siempre.
    /// </summary>
    private bool LoGuardoCadLink(string ruta)
    {
        if (_guardandoEnCadLink.Contains(ruta))
        {
            return true;
        }

        if (!_guardadoPorCadLink.TryGetValue(ruta, out var g))
        {
            return false;
        }

        try
        {
            var fi = new FileInfo(ruta);
            return fi.Exists && fi.LastWriteTimeUtc == g.Fecha && fi.Length == g.Tamano;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// La vista previa de la memoria se rehace solo si se esta viendo: al volver a su pestaña se rehace
    /// sola (Sheets.SelectionChanged). Mientras se escriben datos en otra pestaña no se arma la memoria
    /// entera (ni se le piden imagenes a Excel) con cada guardado.
    /// </summary>
    private void ProgramarVistaSiSeVe()
    {
        // Lo guarda CadLink, no es un cambio del usuario: no reanuda la vista detenida ni le devuelve los reintentos a las imagenes
        // (ronda 24: guardar desde la vista previa la volvia a programar «como del usuario» y la dejaba en bucle).
        if (ReferenceEquals(Sheets.SelectedItem, MemoriasTab))
        {
            ProgramarVista(delUsuario: false);
        }
    }

    /// <summary>
    /// La copia de trabajo recien hecha de la hoja de la empresa que se estaba viendo (NuevaCopia: byte por
    /// byte, mismo tamaño) se queda con lo ya leido y calculado de ella: el calculo (el mismo objeto, con su
    /// turno), el libro leido, sus botones y sus macros, y la pagina que ya se ve sigue siendo la misma (solo
    /// cambian los valores: no se pierde el lugar ni lo que se escribe). Si algo no cuadra, no se toma nada y
    /// se lee como antes.
    /// </summary>
    private void AdoptarCalculo(string origen, string copia)
    {
        if (string.Equals(origen, copia, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        FileInfo fo, fc;

        try
        {
            fo = new FileInfo(origen);
            fc = new FileInfo(copia);

            if (!fo.Exists || !fc.Exists || fo.Length != fc.Length)
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (_motores.ContainsKey(copia) || !_motores.TryGetValue(origen, out var m) || m.Libro.HayCambios
            || m.Fecha != fo.LastWriteTimeUtc || m.Tamano != fo.Length)
        {
            return;
        }

        _motores.Remove(origen);
        m.Fecha = fc.LastWriteTimeUtc;
        m.Tamano = fc.Length;
        _motores[copia] = m;
        _armadorHojas.Mover(origen, copia);

        if (_botonesApp.Remove(origen, out var botones))
        {
            _botonesApp[copia] = (fc.LastWriteTimeUtc, botones.Botones);
        }

        if (_macrosDeLibros.Remove(origen, out var macros))
        {
            if (macros is not null)
            {
                macros.Fecha = fc.LastWriteTimeUtc;
            }

            _macrosDeLibros[copia] = macros;
        }

        // La pagina a la vista es la misma: con el libro nuevo solo se le mandan los valores.
        if (_appFirma.StartsWith(origen + "|", StringComparison.Ordinal))
        {
            _appFirma = copia + _appFirma[origen.Length..];
        }

        if (_appMostrada.StartsWith(origen + "|", StringComparison.Ordinal))
        {
            _appMostrada = copia + _appMostrada[origen.Length..];
        }
    }
}
