using System.Globalization;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Complementos;

// ============================================================================
//  EL COMPLEMENTO DE UBICACION EN ESTA SESION DE CADLINK
//
//  Uno por proceso: se busca la primera vez que se necesita (la vista de ESPECTRO (ER) pregunta si hay), se abre
//  con la contraseña la primera vez que se pulsa «Calcular con <Nombre>» y se cierra al cerrar CadLink (Cerrar,
//  desde la ventana). Sin carpeta de complementos no hay nada: Estado da null y la vista no muestra nada.
//
//  Lo que hace la ventana con el boton (MainWindow.Complementos.cs): CalcularSitio (fuera del hilo de la ventana:
//  abrir puede tardar un segundo) y luego Poner sobre el calculo del libro (con su turno), que escribe con
//  RespuestaEnRocaDeHoja.PonerDelComplemento. El ultimo mensaje (bien o con el error, como «Contraseña
//  incorrecta») queda para la pagina hasta el siguiente.
//
//  La contraseña solo pasa: de la pagina a CalcularSitio y de ahi a ComplementoDeUbicacion.Abrir. No se guarda aqui
//  ni en el mensaje.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Lo que la vista necesita del complemento: su nombre, si ya se abrio, y el ultimo mensaje de esa hoja.</summary>
/// <param name="Vuelta">Cuenta los mensajes: con el mismo texto dos veces, la pagina igual recibe un estado nuevo.</param>
public sealed record UbicacionApp(string Nombre, bool Abierto, string? Mensaje, bool Bien, int Vuelta);

/// <summary>Lo que dio CalcularSitio: el sitio y la respuesta, o el error.</summary>
public sealed record ResultadoDeUbicacion(double Longitud, double Latitud, RespuestaDeUbicacion? Respuesta, string? Error, string Nombre, string Nota);

public static class SesionDeUbicacion
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly object Candado = new();
    private static bool _buscado;
    private static bool _cerrada;
    private static ComplementoDeUbicacion? _actual;
    private static IReadOnlyList<string> _problemas = Array.Empty<string>();
    private static readonly Dictionary<string, (string Texto, bool Bien)> Mensajes = new(StringComparer.Ordinal);
    private static int _vuelta;

    /// <summary>
    /// Cambia cada que cambia lo que la vista muestra del complemento (se busca, se abre, un mensaje nuevo, se cierra): la vista de la hoja
    /// guarda su recuadro por la version del calculo y por esta (SismoDeHoja.Leer).
    /// </summary>
    public static int Version
    {
        get
        {
            lock (Candado)
            {
                return _vuelta;
            }
        }
    }

    /// <summary>El complemento del equipo (se busca una vez), o null si no hay carpeta de complementos o ninguno cumple el contrato.</summary>
    public static ComplementoDeUbicacion? Actual
    {
        get
        {
            lock (Candado)
            {
                if (!_buscado && !_cerrada)
                {
                    _buscado = true;
                    _vuelta++;
                    _actual = ComplementoDeUbicacion.Buscar(ComplementoDeUbicacion.CarpetaDelEquipo(), out _problemas);
                }

                return _actual;
            }
        }
    }

    /// <summary>Lo que se salto al buscar y por que (diagnostico).</summary>
    public static IReadOnlyList<string> Problemas
    {
        get
        {
            lock (Candado)
            {
                return _problemas;
            }
        }
    }

    /// <summary>Para la vista de la hoja: null si no hay complemento (no se muestra nada).</summary>
    public static UbicacionApp? Estado(string hoja)
    {
        if (Actual is not { } c)
        {
            return null;
        }

        lock (Candado)
        {
            var m = Mensajes.TryGetValue(hoja, out var x) ? x : ((string Texto, bool Bien)?)null;
            return new UbicacionApp(c.Nombre, c.Abierto, m?.Texto, m?.Bien ?? false, _vuelta);
        }
    }

    /// <summary>
    /// Lo que hace el boton, sin tocar el libro: revisa el sitio, abre el complemento (con la contraseña, solo la primera vez) y le pide la
    /// respuesta en roca. El error queda como mensaje de la hoja.
    /// </summary>
    public static ResultadoDeUbicacion CalcularSitio(string hoja, string? longitud, string? latitud, string? contrasena)
    {
        if (Actual is not { } c)
        {
            return new ResultadoDeUbicacion(0, 0, null, "No hay complemento de ubicación en este equipo.", string.Empty, string.Empty);
        }

        ResultadoDeUbicacion Error(double lon, double lat, string texto)
        {
            Mensaje(hoja, texto, false);
            return new ResultadoDeUbicacion(lon, lat, null, texto, c.Nombre, c.Nota);
        }

        var lon = LibroCalculo.NumeroConSigno(longitud);
        var lat = LibroCalculo.NumeroConSigno(latitud);

        if (lon is not { } x || lat is not { } y)
        {
            return Error(0, 0, "Escribe la longitud y la latitud del sitio en grados con decimales (por ejemplo, longitud −96.7242 y latitud 17.0646).");
        }

        if (x < -180 || x > 180 || y < -90 || y > 90)
        {
            return Error(x, y, "La longitud va de −180 a 180 y la latitud de −90 a 90 grados.");
        }

        // En Mexico la longitud es oeste: negativa. Sin el signo, el sitio cae en Asia.
        if (x > 0)
        {
            return Error(x, y, $"La longitud va con su signo: al oeste es negativa (en México, de −118 a −86). ¿Es {RespuestaEnRocaDeHoja.Coordenada(-x)}?");
        }

        lock (Candado)
        {
            if (c.Cerrado)
            {
                return Error(x, y, "El complemento ya se cerró.");
            }

            if (!c.Abierto)
            {
                if (string.IsNullOrEmpty(contrasena))
                {
                    return Error(x, y, $"Escribe la contraseña de «{c.Nombre}» (se pide una vez cada que abres CadLink).");
                }

                if (c.Abrir(contrasena) is { } error)
                {
                    return Error(x, y, error);
                }

                _vuelta++;
            }

            if (c.RespuestaEnRoca(x, y, out var e) is not { } r)
            {
                return Error(x, y, e ?? "El complemento no dio respuesta.");
            }

            return new ResultadoDeUbicacion(x, y, r, null, c.Nombre, c.Nota);
        }
    }

    /// <summary>
    /// Escribe en la hoja del sitio lo que dio CalcularSitio (RespuestaEnRocaDeHoja.PonerDelComplemento) y deja el mensaje. Se llama con el turno
    /// del calculo del libro. Null si se pudo, o el error.
    /// </summary>
    public static string? Poner(LibroCalculo calc, string hoja, ResultadoDeUbicacion r)
    {
        if (r.Respuesta is not { } x)
        {
            return r.Error ?? "No hay respuesta que poner.";
        }

        if (RespuestaEnRocaDeHoja.PonerDelComplemento(calc, hoja, r.Longitud, r.Latitud, x, r.Nota) is { } error)
        {
            Mensaje(hoja, error, false);
            return error;
        }

        Mensaje(hoja, Texto(r), true);
        return null;
    }

    /// <summary>El mensaje de lo calculado: «Calculado con …: a0r = 220.59 cm/s², …».</summary>
    public static string Texto(ResultadoDeUbicacion r) => r.Respuesta is not { } x
        ? r.Error ?? string.Empty
        : $"Calculado con {r.Nombre} en longitud {RespuestaEnRocaDeHoja.Coordenada(r.Longitud)}°, latitud {RespuestaEnRocaDeHoja.Coordenada(r.Latitud)}°: " +
          $"a0r = {x.A0r.ToString("0.00", Inv)} cm/s², c = {x.C.ToString("0.00", Inv)} cm/s², Tr = {x.Tr.ToString("0.00", Inv)} años, " +
          $"v máx = {Math.Round(x.V).ToString("0", Inv)} cm/s, d máx = {Math.Round(x.D).ToString("0", Inv)} cm (zona {FactoresDeSitioMdoc.Zona(x.A0r)} por la a0r).";

    private static void Mensaje(string hoja, string texto, bool bien)
    {
        lock (Candado)
        {
            Mensajes[hoja] = (texto, bien);
            _vuelta++;
        }
    }

    /// <summary>Al cerrar CadLink: el complemento suelta sus datos y ya no se vuelve a buscar en esta sesion.</summary>
    public static void Cerrar()
    {
        lock (Candado)
        {
            _actual?.Cerrar();
            _actual = null;
            _cerrada = true;
            Mensajes.Clear();
            _vuelta++;
        }
    }

    /// <summary>Cierra el que haya y lo vuelve a buscar la proxima vez (para las pruebas, o si se instala uno con CadLink abierto).</summary>
    public static void BuscarOtraVez()
    {
        lock (Candado)
        {
            _actual?.Cerrar();
            _actual = null;
            _buscado = false;
            _cerrada = false;
            _problemas = Array.Empty<string>();
            Mensajes.Clear();
            _vuelta++;
        }
    }
}
