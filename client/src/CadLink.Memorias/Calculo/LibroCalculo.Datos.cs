using System.IO.Compression;
using System.Text;
using System.Xml;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  DATOS QUE GUARDA CADLINK EN EL LIBRO SIN UNA CELDA DE LA HOJA
//
//  Lo que el usuario captura en la vista de una hoja (o lo que calcula CadLink con PRODISIS) y la hoja no tiene
//  donde ponerlo: en ESPECTRO (ER) MOC 2015, la c, la velocidad y el desplazamiento maximos de «Respuesta en
//  roca» (la a0r y la Tr si tienen celda: V8 y Q11), la longitud y la latitud del sitio, de donde salieron, y
//  (hasta la ronda 17) si FRes y FSit iban «como PRODISIS» o «como la tabla de la hoja»; ahora van siempre como PRODISIS (RespuestaEnRocaDeHoja). Agregarles una celda cambiaria la plantilla de la empresa, y el usuario pidio
//  «el excel no lo toques para nada».
//
//  Donde se guardan: en el libro mismo (la copia de trabajo del usuario; CadLink nunca escribe la plantilla),
//  en una parte propia de CadLink (customXml/itemN.xml con su itemPropsN.xml), como las formulas forzadas
//  (LibroCalculo.Forzar.cs), cada cosa en su parte. Excel conserva esas partes al abrir y guardar y no las
//  muestra, asi que la copia se puede abrir en Excel, copiar o exportar sin perderlos.
//
//  Como se escriben: con el mismo mensaje {f, c, v} de la pagina que una celda, en el renglon 0 (FilaDeDatos:
//  no existe en Excel); la columna dice que dato es (DatosDeHoja). Asi la ventana no cambia: hace la copia de
//  trabajo, escribe, guarda y vuelve a pintar como con cualquier dato.
// ============================================================================

/// <summary>Un dato que CadLink guarda sin celda: la columna con que lo manda la pagina, su nombre en el libro y lo que es.</summary>
/// <param name="Columna">La «columna» del mensaje {f: 0, c, v}.</param>
/// <param name="Nombre">Su nombre en la parte de CadLink.</param>
/// <param name="Que">Para la barra de estado y los avisos: «c de PRODISIS».</param>
/// <param name="Opciones">Si es una lista: lo que puede valer; null si es un numero positivo (o vacio, que lo quita).</param>
/// <param name="Rango">Si es un numero con signo (la longitud y la latitud del sitio): de cuanto a cuanto puede ir; null si es positivo.</param>
/// <param name="SoloCadLink">Un texto que pone CadLink mismo (de donde salieron los valores), no la pagina: el renglon 0 no lo escribe.</param>
/// <param name="Calcula">No se guarda: es lo que manda «Calcular con PRODISIS» («longitud;latitud»), y CadLink calcula y escribe con ello
/// (RespuestaEnRocaDeHoja.CalcularConProdisis); o el boton del espectro para ETABS y el cortante basal, que escribe su celda
/// (EspectroDelCortante).</param>
/// <param name="Texto">Un texto libre (el nombre de un caso de ETABS para DESPLAZAMIENTOS HORIZONTALES): se guarda tal cual, sin revisar que sea numero.</param>
/// <param name="Json">Ronda 27: un JSON (los ajustes de las losas leidas de ETABS, AjustesDeLosas): largo, se guarda si es un objeto JSON.</param>
public sealed record DatoDeHoja(int Columna, string Nombre, string Que, IReadOnlyList<string>? Opciones, (double Min, double Max)? Rango = null,
    bool SoloCadLink = false, bool Calcula = false, bool Texto = false, bool Json = false);

/// <summary>Los datos que CadLink guarda sin celda (hoy, los de la respuesta en roca de PRODISIS de ESPECTRO (ER)).</summary>
public static class DatosDeHoja
{
    public static readonly IReadOnlyList<DatoDeHoja> Todos = new[]
    {
        new DatoDeHoja(1, RespuestaEnRocaDeHoja.DatoC, "c de PRODISIS", null),
        new DatoDeHoja(2, RespuestaEnRocaDeHoja.DatoV, "v máx de PRODISIS", null),
        new DatoDeHoja(3, RespuestaEnRocaDeHoja.DatoD, "d máx de PRODISIS", null),
        // El control de antes («como PRODISIS / como la tabla»): solo se lee de las copias viejas, la pagina ya no lo escribe (FSit y FRes
        // van siempre como PRODISIS, RespuestaEnRocaDeHoja).
        new DatoDeHoja(4, RespuestaEnRocaDeHoja.DatoModo, "FRes y FSit", new[] { RespuestaEnRocaDeHoja.ModoProdisis, RespuestaEnRocaDeHoja.ModoTabla }, SoloCadLink: true),

        // El sitio (se marca en el mapa; con PRODISIS, con el que se calculo) y de donde salieron los valores (RespuestaEnRocaDeHoja).
        new DatoDeHoja(5, RespuestaEnRocaDeHoja.DatoLongitud, "longitud del sitio", null, (-180, 180)),
        new DatoDeHoja(6, RespuestaEnRocaDeHoja.DatoLatitud, "latitud del sitio", null, (-90, 90)),
        new DatoDeHoja(7, RespuestaEnRocaDeHoja.DatoOrigen, "origen de la respuesta en roca", null, SoloCadLink: true),

        // «Calcular con PRODISIS»: un solo mensaje con la longitud y la latitud; CadLink calcula y escribe todo de una vez.
        new DatoDeHoja(8, RespuestaEnRocaDeHoja.DatoCalcular, "ubicación del sitio para PRODISIS", null, Calcula: true),

        // El cuadro «Respuesta en roca» de ER (como el de PRODISIS): el Tr del espectro para periodo de retorno; CadLink calcula con el sitio
        // de ER y escribe en la hoja EPR (RespuestaEnRocaDeHoja.CalcularEprDesdeEr).
        new DatoDeHoja(9, RespuestaEnRocaDeHoja.DatoCalcularEpr, "Tr del espectro para periodo de retorno (EPR)", null, Calcula: true),

        // Ronda 19: el boton de arriba de ER (y de EPR) «Espectro para ETABS y para la revisión del cortante basal: ER / EPR». No se guarda:
        // escribe 'CORTANTE BASAL X'!M8 de la copia, la celda que el libro usa para eso (EspectroDelCortante).
        new DatoDeHoja(10, EspectroDelCortante.Dato, "espectro para ETABS y el cortante basal", EspectroDelCortante.Opciones, Calcula: true),

        // Ronda 22: los nombres de los casos (o combinaciones) de ETABS o SAP2000 que lee «Leer desplazamientos» de DESPLAZAMIENTOS
        // HORIZONTALES (DesplazamientosDeEtabs.Roles); vacio = el de siempre (SERVICIO X, SERVICIO Y, SX_DIN, SY_DIN).
        new DatoDeHoja(11, DesplazamientosDeEtabs.Roles[0].Dato, "caso de servicio en X", null, Texto: true),
        new DatoDeHoja(12, DesplazamientosDeEtabs.Roles[1].Dato, "caso de servicio en Y", null, Texto: true),
        new DatoDeHoja(13, DesplazamientosDeEtabs.Roles[2].Dato, "caso de colapso en X", null, Texto: true),
        new DatoDeHoja(14, DesplazamientosDeEtabs.Roles[3].Dato, "caso de colapso en Y", null, Texto: true),

        // Ronda 23: «Líneas» o «Extruido» en la vista 3D de los modos y de DESPLAZAMIENTOS HORIZONTALES (EstiloDeVista3D); la memoria lo sigue.
        new DatoDeHoja(15, EstiloDeVista3D.Dato, "vista 3D (líneas o extruido)", EstiloDeVista3D.Opciones),

        // Ronda 27: lo que se cambia en la vista de las losas leidas de ETABS o SAP2000 (los tableros escogidos, las cargas, los
        // bordes y los parametros), un JSON (AjustesDeLosas); CadLink vuelve a diseñar todos los tableros con el.
        new DatoDeHoja(AjustesDeLosas.Columna, AjustesDeLosas.Dato, "ajustes de los tableros leídos de ETABS o SAP2000", null, Json: true),
    };

    public static DatoDeHoja? DeColumna(int columna) => Todos.FirstOrDefault(d => d.Columna == columna);

    public static DatoDeHoja? DeNombre(string nombre) => Todos.FirstOrDefault(d => d.Nombre == nombre);

    /// <summary>Para la barra de estado: «c de PRODISIS» en el renglon 0, «R16» en una celda.</summary>
    public static string NombreDeCelda(int fila, int columna) =>
        fila == LibroCalculo.FilaDeDatos
            ? DeColumna(columna)?.Que ?? "dato de CadLink"
            : Excel.LibroConFormato.NombreColumna(columna) + fila.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public sealed partial class LibroCalculo
{
    /// <summary>El renglon de los mensajes {f, c, v} que no son de una celda sino un dato de CadLink (DatosDeHoja).</summary>
    public const int FilaDeDatos = 0;

    /// <summary>El espacio de nombres de la parte de CadLink con sus datos (customXml/itemN.xml).</summary>
    public const string UrnDeDatos = "urn:cadlink:datos-de-hoja:1";

    // Su itemID: uno fijo, distinto del de las formulas forzadas (Excel pide uno por parte).
    private const string IdDeLaParteDeDatos = "{0F3B7E52-9A1C-4D6E-8B20-CAD1DA705A11}";

    private readonly Dictionary<(string Hoja, string Nombre), string> _datos = new();

    /// <summary>Un dato de CadLink de una hoja, o null si no se ha capturado.</summary>
    public string? Dato(string hoja, string nombre) => _datos.TryGetValue((hoja, nombre), out var v) ? v : null;

    /// <summary>Un dato numerico de CadLink, o null si no hay o no es numero.</summary>
    public double? DatoNumero(string hoja, string nombre) =>
        Dato(hoja, nombre) is { } t && NumeroEscrito(t) is { } n && double.IsFinite(n) ? n : null;

    /// <summary>Todos los datos de CadLink del libro (hoja, nombre, valor), en orden.</summary>
    public IReadOnlyList<(string Hoja, string Nombre, string Valor)> Datos() =>
        _datos.OrderBy(kv => kv.Key.Hoja, StringComparer.Ordinal).ThenBy(kv => kv.Key.Nombre, StringComparer.Ordinal)
            .Select(kv => (kv.Key.Hoja, kv.Key.Nombre, kv.Value)).ToList();

    /// <summary>
    /// Pone (o con vacio, quita) un dato de CadLink. Cambia la version del calculo (lo que se ve deja de estar al dia) y queda
    /// por guardar. False si no cambio.
    /// </summary>
    internal bool PonerDato(string hoja, string nombre, string? valor)
    {
        var t = (valor ?? string.Empty).Trim();

        if (t.Length == 0 ? !_datos.Remove((hoja, nombre)) : _datos.TryGetValue((hoja, nombre), out var ya) && ya == t)
        {
            return false;
        }

        if (t.Length > 0)
        {
            _datos[(hoja, nombre)] = t;
        }

        _version++;
        _cambiosSinGuardar = true;
        return true;
    }

    /// <summary>Lo que manda la pagina en el renglon 0: el dato de esa columna, con su revision.</summary>
    private bool EscribirDato(string hoja, int columna, string texto, out string? error)
    {
        error = null;

        if (Hoja(hoja) is null)
        {
            error = $"El libro no tiene la hoja «{hoja}».";
            return false;
        }

        if (DatosDeHoja.DeColumna(columna) is not { } d || d.SoloCadLink)
        {
            error = "Ese dato no lo guarda CadLink.";
            return false;
        }

        var t = (texto ?? string.Empty).Trim();

        // «Calcular con PRODISIS» no guarda lo que llega: calcula y escribe la a0r, la c, la Tr, la v, la d y el sitio (solo si CadLink trae
        // PRODISIS: RespuestaEnRocaDeHoja.ConProdisis).
        if (d.Calcula)
        {
            return d.Nombre switch
            {
                RespuestaEnRocaDeHoja.DatoCalcularEpr => RespuestaEnRocaDeHoja.CalcularEprDesdeEr(this, hoja, t, out error),
                EspectroDelCortante.Dato => EspectroDelCortante.Escribir(this, t, out error),
                _ => RespuestaEnRocaDeHoja.CalcularConProdisis(this, hoja, t, out error),
            };
        }

        if (d.Json)
        {
            // Un objeto JSON de una linea, sin caracteres de control; si no lo es, no se guarda (la pagina lo vuelve a mandar bien).
            var json = new string(t.Where(ch => !char.IsControl(ch)).ToArray()).Trim();

            if (json.Length > AjustesDeLosas.Maximo || !AjustesDeLosas.EsValido(json))
            {
                error = $"{d.Que}: no se entendieron (se quedan los de antes).";
                return false;
            }

            PonerDato(hoja, d.Nombre, json);
            return true;
        }

        if (d.Texto)
        {
            // Un nombre de caso: una sola linea, sin caracteres de control, a lo mas 120.
            var limpio = new string(t.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
            PonerDato(hoja, d.Nombre, limpio.Length > 120 ? limpio[..120] : limpio);
            return true;
        }

        if (d.Opciones is { } ops)
        {
            if (!ops.Contains(t, StringComparer.Ordinal))
            {
                error = $"{d.Que}: «{t}» no es una de las opciones ({string.Join(", ", ops)}).";
                return false;
            }
        }
        else if (t.Length > 0 && d.Rango is { } rango)
        {
            if (NumeroConSigno(t) is not { } n || n < rango.Min || n > rango.Max)
            {
                error = $"{d.Que}: escribe un número de {rango.Min.ToString(System.Globalization.CultureInfo.InvariantCulture)} a " +
                        $"{rango.Max.ToString(System.Globalization.CultureInfo.InvariantCulture)} (o déjalo vacío para quitarlo).";
                return false;
            }

            t = n.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (t.Length > 0)
        {
            if (NumeroEscrito(t) is not { } n || !double.IsFinite(n) || n <= 0)
            {
                error = $"{d.Que}: escribe un número mayor que cero (o déjalo vacío para quitarlo).";
                return false;
            }

            t = n.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }

        PonerDato(hoja, d.Nombre, t);
        return true;
    }

    /// <summary>
    /// Un numero con signo como lo escribe el usuario (la longitud y la latitud): el menos de imprenta (−) vale como menos, y la coma
    /// decimal como punto (en una coordenada no hay miles). Null si no es un numero finito.
    /// </summary>
    public static double? NumeroConSigno(string? texto)
    {
        var t = (texto ?? string.Empty).Trim().Replace('\u2212', '-').Replace(',', '.');
        return double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : null;
    }

    // ------------------------------------------------------------------ la parte en el archivo

    /// <summary>Lee la parte de CadLink con sus datos (los de hojas que ya no existen no se toman).</summary>
    private void LeerDatos(ZipArchive zip)
    {
        foreach (var (hoja, nombre, valor) in LeerDatos(zip, UrnDeDatos))
        {
            if (Hoja(hoja) is not null && DatosDeHoja.DeNombre(nombre) is not null)
            {
                _datos[(hoja, nombre)] = valor;
            }
        }
    }

    /// <summary>Los datos de CadLink de un archivo, sin abrir sus hojas (para la memoria: la c de PRODISIS no esta en ninguna celda).</summary>
    public static IReadOnlyList<(string Hoja, string Nombre, string Valor)> DatosDelArchivo(string ruta)
    {
        try
        {
            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            return LeerDatos(zip, UrnDeDatos);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return Array.Empty<(string, string, string)>();
        }
    }

    private static List<(string Hoja, string Nombre, string Valor)> LeerDatos(ZipArchive zip, string urn)
    {
        var res = new List<(string, string, string)>();

        foreach (var e in zip.Entries)
        {
            if (!EsParteDeDatos(e.FullName) || LeerParte(e) is not { } doc || doc.DocumentElement is not { } raiz || raiz.NamespaceURI != urn)
            {
                continue;
            }

            foreach (XmlElement x in raiz.GetElementsByTagName("dato", urn))
            {
                var hoja = x.GetAttribute("hoja");
                var nombre = x.GetAttribute("nombre");
                var valor = x.InnerText.Trim();

                if (hoja.Length > 0 && nombre.Length > 0 && valor.Length > 0)
                {
                    res.Add((hoja, nombre, valor));
                }
            }
        }

        return res;
    }

    /// <summary>Al guardar: la parte con los datos de ahora (se agrega, se cambia o, sin datos, se quita con todo lo suyo).</summary>
    internal static void PonerDatos(EscritorLibro.PartesNuevas partes, LibroCalculo libro)
    {
        var datos = libro.Datos();
        PonerParte(partes, UrnDeDatos, IdDeLaParteDeDatos, datos.Count == 0 ? null : XmlDeDatos(datos));
    }

    /// <summary>La parte: un elemento por dato, con su hoja, su nombre y su valor.</summary>
    internal static string XmlDeDatos(IEnumerable<(string Hoja, string Nombre, string Valor)> datos)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n");
        sb.Append("<datosDeCadLink xmlns=\"").Append(UrnDeDatos).Append("\">");

        foreach (var (hoja, nombre, valor) in datos)
        {
            sb.Append("<dato hoja=\"").Append(Esc(hoja).Replace("\"", "&quot;")).Append("\" nombre=\"").Append(Esc(nombre).Replace("\"", "&quot;"))
              .Append("\">").Append(Esc(valor)).Append("</dato>");
        }

        return sb.Append("</datosDeCadLink>").ToString();

        static string Esc(string t) => new string(t.Where(ch => ch >= 0x20 || ch is '\t').ToArray())
            .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
