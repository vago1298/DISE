using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  DEL PROYECTO AL DOCUMENTO
//
//  Recorre las secciones que salen, numera, sustituye los campos y, donde la seccion tiene
//  un libro de Excel, lee sus hojas y las convierte en tablas. El resultado (MemoriaArmada)
//  es lo mismo para la vista previa y para el Word: los dos generadores solo lo pintan, asi
//  que lo que se ve en pantalla es lo que sale en el archivo.
//
//  Los libros se guardan en memoria mientras no cambie su fecha ni su tamaño: con la vista
//  previa al dia se arma el documento cada vez que se teclea algo, y releer la revision de
//  muros (20 MB) en cada tecla no es opcion.
// ============================================================================

public abstract record Bloque;

/// <summary>
/// Un titulo numerado, con lo que hace falta para paginarlo como la memoria modelo:
/// <list type="bullet">
/// <item>«Rotulo»: el renglon que va arriba de la pagina de una seccion (el capitulo para
/// una 1.2, la seccion para una 2.3.4);</item>
/// <item>«Contenido»: en un capitulo, la lista de sus secciones que aparecen (su portada);</item>
/// <item>«PegadoAlPadre»: va en la misma pagina que el titulo de arriba, porque este no
/// trae nada (2.1 DATOS DE ENTRADA seguido de 2.1.1).</item>
/// </list>
/// «Id» es el de la seccion, para saltar a ella desde la lista.
/// </summary>
public sealed record BloqueTitulo(int Nivel, string Numero, string Texto, string Id) : Bloque
{
    public string Rotulo { get; init; } = string.Empty;

    public IReadOnlyList<(int Nivel, string Texto, string? Clave)> Contenido { get; init; } = Array.Empty<(int, string, string?)>();

    /// <summary>La clave de su lugar en la memoria modelo («introduccion», «datos-salida»...), o null.</summary>
    public string? Clave { get; init; }

    public bool PegadoAlPadre { get; init; }

    public string Completo => Numero + (Nivel == 1 ? ". " : " ") + Texto;
}

public enum TipoParrafo
{
    Normal,
    Subtitulo,
    Vineta,
    Centrado,
    Sangria,
    Derecha,
    Vacio,
    SaltoDePagina,

    /// <summary>Un subtitulo que empieza hoja (ronda 27: cada sistema del analisis de cargas), si no esta ya al principio de una.</summary>
    SubtituloEnHojaNueva,
}

public sealed record BloqueParrafo(string Texto, TipoParrafo Tipo) : Bloque;

/// <summary>Los calculos de una hoja. «SaltoAntes»: empieza en pagina nueva.</summary>
public sealed record BloqueTabla(TablaMemoria Tabla, string Libro, bool SaltoAntes) : Bloque;

/// <summary>Una figura numerada: va en el indice de figuras con su numero («1.3») y su pie.</summary>
public abstract record BloqueFigura(string Numero, string Pie) : Bloque;

/// <summary>Una figura con su numero («1.3») y su pie.</summary>
public sealed record BloqueImagen(string Ruta, string Numero, string Pie) : BloqueFigura(Numero, Pie)
{
    /// <summary>Lo que mide a lo ancho, pt (ImagenMemoria.AnchoPt), o null.</summary>
    public double? AnchoPt { get; init; }
}

/// <summary>
/// El diagrama de interaccion 3D de una hoja con el bloque CadLink_3D (columnas y muros de concreto
/// armado), como figura numerada despues de los calculos de esa hoja: la superficie con las demandas y el
/// contorno Mx–My a la Pu de la resaltada, con la vista y las D/C de la hoja. Lo dibuja
/// DiagramaEnLaMemoria: SVG en la vista previa y EMF en el Word.
/// </summary>
public sealed record BloqueDiagrama(Calculo.FiguraInteraccionApp Figura, string Numero, string Pie, string Libro, string Hoja)
    : BloqueFigura(Numero, Pie);

/// <summary>Los calculos de una hoja como imagen de Excel, sin numero ni pie; «AnchoPt» = el ancho del rango.</summary>
public sealed record BloqueImagenCalculo(string Ruta, double AnchoPt, string Libro, string Hoja, string Rango, bool SaltoAntes) : Bloque
{
    /// <summary>
    /// Lo que mide a lo ancho, como parte del ancho de la hoja (1 = todo). Menos de 1 en la parte de un pedazo
    /// que lleva celdas en blanco (un bloque que no aplica a la derecha): esas columnas no se copian y lo demas
    /// sale a la misma escala que el resto del pedazo, pegado a la izquierda.
    /// </summary>
    public double Fraccion { get; init; } = 1;

    /// <summary>Lo que se recorre desde la orilla izquierda, como parte del ancho de la hoja.</summary>
    public double Margen { get; init; }
}

/// <summary>
/// El subtitulo de una copia de un libro que va varias veces en la misma seccion («Trabe T-1 (25 × 50 cm)»,
/// «Zapata 2»): sin numero, no entra al indice. «Id» es el de la seccion de esa copia, para saltar a ella
/// desde la lista. «SaltoAntes»: empieza en pagina nueva (la segunda copia y las que siguen, con «Cada hoja
/// en pagina nueva»).
/// </summary>
public sealed record BloqueCopia(string Texto, string Id, bool SaltoAntes) : Bloque;

/// <summary>Un aviso para quien edita (falta el libro, la hoja no existe...). No sale en el Word.</summary>
public sealed record BloqueAviso(string Texto) : Bloque;

public sealed class MemoriaArmada
{
    public DatosMemoria Datos { get; init; } = new();

    /// <summary>Ruta absoluta de la imagen de la portada, o null.</summary>
    public string? ImagenPortada { get; init; }
    public List<BloqueTitulo> Indice { get; } = new();

    /// <summary>Las figuras numeradas, en orden: las imagenes de las secciones y los diagramas de interaccion de las hojas.</summary>
    public List<BloqueFigura> Figuras { get; } = new();
    public List<Bloque> Cuerpo { get; } = new();
    public List<string> Avisos { get; } = new();

    /// <summary>Solo el cuerpo, sin portada ni indices (el documento de «CAPTURAS DE HOJAS A WORD», Macros/WordDeCadLink.cs).</summary>
    public bool SoloCuerpo { get; init; }
}

/// <summary>Un rango que conviene leer de Excel en vivo, si el libro esta abierto.</summary>
public readonly record struct PedidoEnVivo(string Ruta, string Hoja, RangoCeldas Rango);

/// <summary>Un pedazo de una hoja que va como imagen de Excel: se copia «Pieza.Rango» con lo de «Pieza» oculto.</summary>
public sealed record PedidoDeImagen(string Ruta, string Hoja, PiezaDeHoja Pieza)
{
    /// <summary>El nombre de la grafica, si el pedido es una grafica sola (y no un rango).</summary>
    public string? Grafico { get; init; }

    /// <summary>
    /// Lo que hay que ocultar al copiar, en bloques seguidos («10-40»): sin lo que el libro ya
    /// tiene oculto (asi se vuelve a mostrar solo lo que se oculto). Ocultar por bloques es una
    /// llamada a Excel por bloque y no una por renglon: con los muros eran cientos.
    /// </summary>
    public IReadOnlyList<(int Desde, int Hasta)> BloquesDeFilas { get; init; } = Array.Empty<(int, int)>();

    public IReadOnlyList<(int Desde, int Hasta)> BloquesDeColumnas { get; init; } = Array.Empty<(int, int)>();

    public static List<(int Desde, int Hasta)> Bloques(IEnumerable<int> numeros)
    {
        var res = new List<(int, int)>();

        foreach (var n in numeros.Distinct().OrderBy(x => x))
        {
            if (res.Count > 0 && res[^1].Item2 == n - 1)
            {
                res[^1] = (res[^1].Item1, n);
            }
            else
            {
                res.Add((n, n));
            }
        }

        return res;
    }

    public string Clave => Grafico is { } g ? ArmadorMemoria.ClaveGrafico(Ruta, Hoja, g) : ArmadorMemoria.ClaveImagen(Ruta, Hoja, Pieza);

    /// <summary>La de los valores en vivo (los de la caja del pedazo).</summary>
    public string ClaveValores => ArmadorMemoria.ClaveVivo(Ruta, Hoja, Pieza.Caja);
}

public sealed partial class ArmadorMemoria
{
    private readonly object _candado = new();
    private readonly Dictionary<string, (DateTime Fecha, long Tamano, LibroConFormato Libro)> _cache =
        new(StringComparer.OrdinalIgnoreCase);

    public ArmadorMemoria(string carpeta) => Carpeta = carpeta;

    /// <summary>La carpeta de la memoria: contra ella se resuelven las rutas relativas.</summary>
    public string Carpeta { get; set; }

    /// <summary>Normaliza una ruta para usarla de clave (los pedidos en vivo y la cache).</summary>
    public static string Clave(string ruta) => Path.GetFullPath(ruta).ToLowerInvariant();

    /// <summary>El libro leido (de la cache si no ha cambiado), o null con el motivo.</summary>
    public LibroConFormato? Libro(string ruta, out string? error)
    {
        error = null;

        if (!File.Exists(ruta))
        {
            error = $"No se encontró el libro «{Path.GetFileName(ruta)}» en la carpeta de la memoria.";
            return null;
        }

        var fi = new FileInfo(ruta);

        lock (_candado)
        {
            if (_cache.TryGetValue(ruta, out var c) && c.Fecha == fi.LastWriteTimeUtc && c.Tamano == fi.Length)
            {
                return c.Libro;
            }
        }

        try
        {
            var libro = LibroConFormato.Abrir(ruta);

            // Un libro de la empresa copiado con una version anterior trae las areas de
            // impresion viejas: en la memoria salen las de ahora (el archivo no se toca).
            CatalogoMemoria.PonerAreasNuevas(libro, Path.GetFileName(ruta));

            // Un libro que pide recalcular al abrir (lo guardo un programa, no Excel) puede no
            // traer resultados: los calcula CadLink, asi la memoria sale completa sin Excel.
            ResultadosDeCadLink(libro, ruta, fi.Length);

            lock (_candado)
            {
                _cache[ruta] = (fi.LastWriteTimeUtc, fi.Length, libro);
            }

            return libro;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            // Excel escribe el archivo en varios pasos al guardar: si se lee justo a la mitad,
            // falla. Se usa la version anterior si la hay; el vigilante volvera a pedirlo.
            lock (_candado)
            {
                if (_cache.TryGetValue(ruta, out var c))
                {
                    return c.Libro;
                }
            }

            error = $"No se pudo leer «{Path.GetFileName(ruta)}»: {ex.Message}";
            return null;
        }
    }

    /// <summary>Olvida un libro de la cache (cuando el vigilante ve que cambio).</summary>
    public void Olvidar(string ruta)
    {
        lock (_candado)
        {
            _cache.Remove(ruta);
        }
    }

    /// <summary>
    /// El libro que CadLink acaba de guardar (LibroCalculo.Guardar), leido otra vez como lo lee Libro pero
    /// sin ResultadosDeCadLink: el archivo ya trae los resultados que calculo CadLink (los que cambiaron
    /// se escribieron), asi que recalcular todo el libro otra vez solo da lo mismo (en MUROS DE CONCRETO
    /// eran 2.5 s en el hilo de la ventana despues de cada guardado). Se puede llamar en segundo plano;
    /// despues, Recordar lo pone en la cache. Null si no se pudo leer (entonces Libro lo lee como siempre).
    /// </summary>
    public static LibroConFormato? LeerGuardadoPorCadLink(string ruta)
    {
        try
        {
            var libro = LibroConFormato.Abrir(ruta);
            CatalogoMemoria.PonerAreasNuevas(libro, Path.GetFileName(ruta));
            return libro;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return null;
        }
    }

    /// <summary>
    /// Pone en la cache un libro ya leido (LeerGuardadoPorCadLink) con la fecha y el tamaño que tenia el
    /// archivo cuando se leyo: el siguiente Libro(ruta) lo da sin leerlo. Si el archivo ya no es ese (otro
    /// lo cambio mientras tanto), no se pone y Libro lo lee como siempre. False si no se puso.
    /// </summary>
    public bool Recordar(string ruta, LibroConFormato libro, DateTime fecha, long tamano)
    {
        var fi = new FileInfo(ruta);

        if (!fi.Exists || fi.Length != tamano || fi.LastWriteTimeUtc != fecha)
        {
            return false;
        }

        lock (_candado)
        {
            _cache[ruta] = (fecha, tamano, libro);
        }

        return true;
    }

    /// <summary>
    /// La copia de trabajo recien hecha de un libro (byte por byte: mismo tamaño) toma lo ya leido del
    /// original, que deja de estar en la cache (lo que se lea despues del original se lee de el). Asi el
    /// primer dato de una hoja de la empresa no vuelve a leer el libro entero. False si no habia nada que
    /// mover (no estaba leido, o el original cambio).
    /// </summary>
    public bool Mover(string origen, string destino)
    {
        var fo = new FileInfo(origen);
        var fd = new FileInfo(destino);

        lock (_candado)
        {
            if (!fo.Exists || !fd.Exists || fd.Length != fo.Length || !_cache.TryGetValue(origen, out var c)
                || c.Fecha != fo.LastWriteTimeUtc || c.Tamano != fo.Length)
            {
                return false;
            }

            _cache.Remove(origen);
            c.Libro.Ruta = destino;
            _cache[destino] = (fd.LastWriteTimeUtc, fd.Length, c.Libro);
            return true;
        }
    }

    /// <summary>
    /// Los resultados que calcula CadLink para un libro que pide recalcular al abrir. Solo en
    /// libros de hasta 8 MB: la revision de muros (un millon de formulas) trae los de Excel y
    /// recalcularla tarda varios segundos.
    /// </summary>
    private static void ResultadosDeCadLink(LibroConFormato libro, string ruta, long tamano)
    {
        if (!libro.RecalcularAlAbrir || tamano > 8_000_000)
        {
            return;
        }

        try
        {
            // Solo para sus resultados: no se escribe nada, asi que no hace falta anotar lo que lee cada formula.
            var calculo = Calculo.LibroCalculo.Abrir(ruta);
            calculo.SoloLoQueDepende = false;
            calculo.Recalcular();
            libro.Calculados = calculo.ValoresDeFormulas;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Xml.XmlException or InvalidOperationException)
        {
            // Sin calculo: la memoria usa lo que guardo el libro.
        }
    }

    /// <summary>Los rangos de las hojas que salen en la memoria, para pedirlos a Excel en vivo.</summary>
    public List<PedidoEnVivo> Pedidos(ProyectoMemoria p)
    {
        var lista = new List<PedidoEnVivo>();

        foreach (var s in EditorMemoria.Visibles(p))
        {
            if (s.Fuente is not { } f || f.Hojas.Count == 0 || string.IsNullOrWhiteSpace(f.Archivo))
            {
                continue;
            }

            var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);
            var libro = Libro(ruta, out _);

            if (libro is null)
            {
                continue;
            }

            foreach (var h in f.Hojas)
            {
                var hoja = libro.Hoja(h.Nombre);

                if (hoja is null || !Cumple(libro, h.SoloSi))
                {
                    continue;
                }

                // Una grafica que dibuja CadLink: las celdas de sus series (la tabla del espectro llega a 10 s; el area de
                // impresion, a 5), para que diga lo mismo que Excel en pantalla.
                if (h.Grafico is not null)
                {
                    if (GraficaQueDibujaCadLink(hoja, h.Grafico) is { } gr)
                    {
                        lista.AddRange(RangosDeLaGrafica(gr, hoja.Nombre).Where(x => libro.Hoja(x.Hoja) is not null)
                            .Select(x => new PedidoEnVivo(ruta, libro.Hoja(x.Hoja)!.Nombre, x.Rango)));
                    }

                    continue;
                }

                // Cada area con sus titulos (lo que se repite en cada pedazo).
                foreach (var r in TablaDeHoja.Cajas(libro, hoja, h.Rango))
                {
                    lista.Add(new PedidoEnVivo(ruta, hoja.Nombre, r));
                }
            }
        }

        return lista;
    }

    /// <summary>
    /// Arma el documento. «vivos» trae, por pedido, los valores que Excel tiene ahora mismo
    /// (clave = Clave(ruta) | hoja | rango); puede ser null.
    /// </summary>
    /// <summary>
    /// «'HOJA'!M8=ER»: el valor guardado de esa celda es ese (sin distinguir mayusculas). Sin
    /// condicion, o con una que no se entiende, la hoja sale.
    /// </summary>
    public static bool Cumple(LibroConFormato libro, string? condicion)
    {
        if (string.IsNullOrWhiteSpace(condicion) || condicion.IndexOf('=') is var igual && igual <= 0)
        {
            return true;
        }

        var izq = condicion[..igual].Trim();
        var valor = condicion[(igual + 1)..].Trim().Trim('"');
        var excl = izq.LastIndexOf('!');

        if (excl <= 0)
        {
            return true;
        }

        var nombre = izq[..excl].Trim().Trim('\'');

        if (libro.Hoja(nombre) is not { } hoja || !LibroConFormato.Referencia(izq[(excl + 1)..].Replace("$", string.Empty), out var f, out var c))
        {
            return true;
        }

        var actual = hoja.Celdas.TryGetValue((f, c), out var cel)
            ? Convert.ToString(cel.Valor, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty
            : string.Empty;
        return string.Equals(actual, valor, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>La nota que va bajo cada captura de desplazamientos en la memoria modelo.</summary>
    public const string NotaDesplazamientos = "NOTA: El programa ETABS exagera la imagen para observar mejor los desplazamientos.";

    /// <summary>Lo que cabe a lo alto de la hoja del cuerpo (pt), para partir las tablas largas.</summary>
    public const double AltoUtilPt = 590;

    /// <summary>
    /// Ronda 28: lo que se achican la grafica de una hoja y los dibujos de CadLink que la siguen (la grafica del espectro y el mapa de
    /// las zonas sismicas) para que quepan en una hoja con su nota. «haz que todo eso entre en una sola hoja, haz más pequeño las dos
    /// cosas para que entre el texto debajo del mapa de México».
    /// </summary>
    public const double EscalaDeLaGraficaConSuMapa = 0.8;

    /// <summary>
    /// El alto que se cuenta para la grafica, el mapa y la nota juntos (pt): el alto util de la hoja de la vista previa (el del Word,
    /// AltoUtilPt, menos lo que ocupa alli de mas el encabezado), con aire.
    /// </summary>
    public const double AltoParaJuntarPt = 540;

    /// <summary>
    /// Ronda 28: si despues de la grafica de una hoja («desde») vinieron otros croquis de CadLink (el mapa de las zonas sismicas) y, al
    /// final, su nota (la de PRODISIS), van juntos en una hoja: los croquis al 80 % (o menos, si aun no caben con la nota en
    /// AltoParaJuntarPt) y con «conservar con el siguiente», asi que si no caben debajo de la tabla pasan juntos a la hoja siguiente.
    /// Con un solo croquis (sin el mapa) o con otra cosa en medio, se quedan como estaban.
    /// </summary>
    internal static void JuntarEnUnaHoja(MemoriaArmada doc, int desde, double anchoUtilPt = EscalaTabla.AnchoUtilCartaPt)
    {
        if (desde < 0 || desde >= doc.Cuerpo.Count)
        {
            return;
        }

        var partes = doc.Cuerpo.GetRange(desde, doc.Cuerpo.Count - desde);
        var croquis = partes.TakeWhile(b => b is BloqueCroquis).Cast<BloqueCroquis>().ToList();
        var resto = partes.Skip(croquis.Count).ToList();

        if (croquis.Count < 2 || resto.Count > 1 || resto.Count == 1 && resto[0] is not BloqueParrafo { Tipo: TipoParrafo.Normal })
        {
            return;
        }

        var nota = resto.Count == 1 ? AltoDeParrafoPt(((BloqueParrafo)resto[0]).Texto, anchoUtilPt) : 0;
        var altos = croquis.Sum(c => CroquisEnLaMemoria.Tamano(c, anchoUtilPt).Alto);
        var aire = croquis.Count * 12.0;
        var escala = Math.Min(EscalaDeLaGraficaConSuMapa, altos <= 0 ? 1 : (AltoParaJuntarPt - aire - nota) / altos);
        escala = Math.Max(0.5, escala);

        for (var i = 0; i < croquis.Count; i++)
        {
            doc.Cuerpo[desde + i] = croquis[i] with { Escala = escala, ConLaSiguiente = i < croquis.Count - 1 || resto.Count == 1 };
        }
    }

    /// <summary>Lo que mide un parrafo normal de la memoria (Arial de 12 pt, renglones de 13.8 pt, 8 pt despues), pt; a lo largo, con aire.</summary>
    public static double AltoDeParrafoPt(string texto, double anchoUtilPt)
    {
        var ancho = Math.Max(100, anchoUtilPt - 40);
        var renglones = Math.Max(1, Math.Ceiling(EmfDeEscena.AnchoEnArial(texto ?? string.Empty, 12, false) * 1.05 / ancho));
        return (renglones * 13.8) + 8;
    }

    /// <summary>
    /// Los pedazos que van como imagen de Excel (secciones con «ComoImagen»), cada uno con lo que
    /// se oculta al copiarlo. «vivos»: lo que Excel tiene ahora (para saber que renglones no
    /// salen); puede ser null.
    /// </summary>
    public List<PedidoDeImagen> PedidosDeImagen(ProyectoMemoria p,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos = null)
    {
        var lista = new List<PedidoDeImagen>();

        foreach (var s in EditorMemoria.Visibles(p))
        {
            // Las de ejemplo no salen (ArmadorMemoria.Ejemplos.cs): no hace falta su imagen.
            if (s.Fuente is not { ComoImagen: true } f || f.Hojas.Count == 0 || string.IsNullOrWhiteSpace(f.Archivo) || EsDeEjemplo(s, vivos))
            {
                continue;
            }

            var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);

            if (Libro(ruta, out _) is not { } libro)
            {
                continue;
            }

            // El libro de cargas de las NTC 2023: esas hojas las pinta CadLink (ArmadorMemoria.Cargas.cs), sin imagen de Excel.
            var deCadLink = Calculo.CargasNtc2023.EsLibro(libro);

            foreach (var h in f.Hojas)
            {
                if (libro.Hoja(h.Nombre) is not { } hoja || !Cumple(libro, h.SoloSi) || (deCadLink && CargasEnLaMemoria.LaPintaCadLink(h.Nombre)))
                {
                    continue;
                }

                // Una grafica sola: la dibuja CadLink (GraficaEnLaMemoria); si no sabe, Excel por su nombre (ExcelMotor.ImagenesDeFormas).
                if (h.Grafico is { Length: > 0 } g)
                {
                    if (TieneGrafica(hoja, g) && GraficaQueDibujaCadLink(hoja, g) is null)
                    {
                        lista.Add(new PedidoDeImagen(ruta, hoja.Nombre, new PiezaDeHoja(new RangoCeldas(1, 1, 1, 1), new RangoCeldas(1, 1, 1, 1),
                            new SortedSet<int>(), new SortedSet<int>())) { Grafico = g });
                    }

                    continue;
                }

                foreach (var pz in Piezas(libro, hoja, ruta, h.Rango, vivos, GraficasAparte(f, h)).SelectMany(x => PartesDeLaImagen(hoja, x)).Select(x => x.Parte))
                {
                    lista.Add(new PedidoDeImagen(ruta, hoja.Nombre, pz)
                    {
                        BloquesDeFilas = PedidoDeImagen.Bloques(pz.FilasFuera.Where(f => !hoja.FilasOcultas.Contains(f))),
                        BloquesDeColumnas = PedidoDeImagen.Bloques(pz.ColumnasFuera.Where(c => !hoja.ColumnasOcultas.Contains(c))),
                    });
                }
            }
        }

        return lista;
    }

    private static List<PiezaDeHoja> Piezas(LibroConFormato libro, HojaConFormato hoja, string ruta, string? rango,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, bool graficasAparte) =>
        TablaDeHoja.Piezas(libro, hoja, rango,
            caja => vivos is not null && vivos.TryGetValue(ClaveVivo(ruta, hoja.Nombre, caja), out var v) ? v : null,
            EscalaTabla.AnchoUtilCartaPt, AltoUtilPt, graficasAparte, CatalogoMemoria.FinDeHoja(Path.GetFileName(ruta), hoja.Nombre),
            BloquesOpcionales.QueNoSalen(libro, hoja, (h, f, c) => ValorDe(libro, ruta, h, f, c, vivos)),
            CatalogoMemoria.CorteDeTabla(Path.GetFileName(ruta), hoja.Nombre));

    /// <summary>Lo que dice una celda: lo que Excel tiene en pantalla si el libro esta abierto, o lo del libro.</summary>
    private static object? ValorDe(LibroConFormato libro, string ruta, string hoja, int fila, int columna,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        if (vivos is not null)
        {
            var prefijo = Clave(ruta) + "|" + hoja + "|";

            foreach (var (clave, valores) in vivos)
            {
                if (clave.StartsWith(prefijo, StringComparison.Ordinal) && valores.TryGetValue((fila, columna), out var v))
                {
                    return v;
                }
            }
        }

        return libro.Hoja(hoja) is { } h && h.Celdas.TryGetValue((fila, columna), out var cel) ? cel.Valor : null;
    }

    /// <summary>
    /// Como va un pedazo como imagen de Excel: entero, o en partes si lleva celdas en blanco (un bloque que no aplica
    /// en unas columnas). Excel solo oculta renglones y columnas enteros, asi que los renglones con celdas en blanco
    /// van en su propia imagen sin esas columnas, a la misma escala que lo demas («Fraccion» y «Margen»: lo que mide
    /// y donde empieza, como parte del ancho del pedazo).
    /// </summary>
    public static List<(PiezaDeHoja Parte, double Fraccion, double Margen)> PartesDeLaImagen(HojaConFormato hoja, PiezaDeHoja pz)
    {
        ArgumentNullException.ThrowIfNull(hoja);
        ArgumentNullException.ThrowIfNull(pz);

        if (pz.CeldasFuera.Count == 0)
        {
            return new List<(PiezaDeHoja, double, double)> { (pz, 1, 0) };
        }

        var r = pz.Rango;
        var visibles = Enumerable.Range(r.Columna1, r.Columnas)
            .Where(c => !hoja.ColumnasOcultas.Contains(c) && !pz.ColumnasFuera.Contains(c) && hoja.AnchoColumna(c) > 0.01).ToList();
        var total = visibles.Sum(c => TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c)));
        var filas = Enumerable.Range(r.Fila1, r.Filas).Where(f => !pz.FilasFuera.Contains(f)).ToList();

        // Cada renglon con las columnas que van en blanco; los seguidos con las mismas, en una parte.
        string Blancas(int f) => string.Join(",", pz.CeldasFuera.Where(z => z.Fila1 <= f && f <= z.Fila2).SelectMany(z => Enumerable.Range(z.Columna1, z.Columnas)).Distinct().OrderBy(c => c));
        var res = new List<(PiezaDeHoja, double, double)>();
        var k = 0;

        while (k < filas.Count)
        {
            var clave = Blancas(filas[k]);
            var j = k;

            while (j + 1 < filas.Count && Blancas(filas[j + 1]) == clave)
            {
                j++;
            }

            var propias = filas.GetRange(k, j - k + 1).ToHashSet();
            var cols = clave.Length == 0 ? new HashSet<int>() : clave.Split(',').Select(int.Parse).ToHashSet();
            var rango = new RangoCeldas(filas[k], r.Columna1, filas[j], r.Columna2);
            var filasFuera = new SortedSet<int>(Enumerable.Range(rango.Fila1, rango.Filas).Where(f => !propias.Contains(f)));
            var columnasFuera = new SortedSet<int>(pz.ColumnasFuera.Concat(cols));
            var quedan = visibles.Where(c => !cols.Contains(c)).ToList();
            var ancho = quedan.Sum(c => TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c)));
            var antes = quedan.Count == 0 ? 0 : visibles.TakeWhile(c => c < quedan[0]).Sum(c => TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c)));

            if (quedan.Count > 0 && total > 0)
            {
                res.Add((new PiezaDeHoja(rango, pz.Caja, filasFuera, columnasFuera), ancho / total, antes / total));
            }

            k = j + 1;
        }

        return res;
    }

    /// <summary>
    /// Las graficas de esta hoja van aparte, cada una por su nombre (el espectro: solo la
    /// primera): las areas de impresion que solo tienen dibujos no salen con la tabla. Asi un
    /// libro copiado antes, con el area de las graficas que traia tambien la captura de
    /// PRODISIS, ya no la pone.
    /// </summary>
    private static bool GraficasAparte(FuenteExcel f, HojaIncluida h) =>
        h.Grafico is null && f.Hojas.Any(x => x.Grafico is not null && string.Equals(x.Nombre, h.Nombre, StringComparison.Ordinal));

    /// <summary>
    /// Arma el documento. «vivos»: los valores que Excel tiene ahora mismo (clave = ClaveVivo);
    /// «imagenes»: la imagen PNG de cada rango que va como imagen (misma clave). Lo que no
    /// tenga imagen sale como tabla.
    /// </summary>
    public MemoriaArmada Armar(ProyectoMemoria p,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos = null,
        IReadOnlyDictionary<string, string>? imagenes = null)
    {
        _imagenes = imagenes;
        _datos = p.Datos;
        _figuras3D = p.Figuras3D;
        _librosDeLaMemoria = p.Secciones.Where(x => x.Incluir && x.Fuente is { Archivo.Length: > 0 }).Select(x => ArchivoMemoria.Absoluta(Carpeta, x.Fuente!.Archivo))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var portada = string.IsNullOrWhiteSpace(p.Datos.ImagenPortada) ? null : ArchivoMemoria.Absoluta(Carpeta, p.Datos.ImagenPortada);
        var doc = new MemoriaArmada { Datos = p.Datos, ImagenPortada = portada is not null && File.Exists(portada) ? portada : null };

        if (portada is not null && doc.ImagenPortada is null)
        {
            Avisar(doc, $"No se encontró la imagen de la portada «{p.Datos.ImagenPortada}».");
        }
        // Las secciones que solo traen un libro con los datos de ejemplo de su plantilla no salen (ArmadorMemoria.Ejemplos.cs):
        // queda su aviso donde irian. Las que tienen algo mas salen sin esos calculos, con el aviso.
        var candidatas = EditorMemoria.Visibles(p);
        var ejemplo = candidatas.Where(x => EsDeEjemplo(x, vivos)).ToHashSet();
        var visibles = ejemplo.Count == 0 ? candidatas : EditorMemoria.Visibles(p, ejemplo.Contains);
        var numeros = EditorMemoria.Numerar(new ProyectoMemoria { Secciones = visibles });
        var avisosAlFinal = new List<string>();
        var avisosAntes = ejemplo.Count == 0
            ? new Dictionary<SeccionMemoria, List<string>>()
            : AvisosDeEjemplo(p, candidatas, visibles, ejemplo, numeros, avisosAlFinal);
        var capitulo = "1";
        var figura = 0;

        // Las copias de un mismo libro en los capitulos 3, 4 y 5 salen en una sola seccion: la primera da el
        // titulo, el numero y el texto, y cada una lleva su subtitulo (ver CopiasDeUnLibro.cs).
        var copias = EditorMemoria.Copias(visibles);
        var subtitulos = Subtitulos(p, visibles, copias);
        bool EsCopia(SeccionMemoria x) => copias.TryGetValue(x, out var c) && c.Orden > 0;

        string Completo(SeccionMemoria x) =>
            (numeros.TryGetValue(x, out var nx) ? nx : string.Empty) + (x.Nivel <= 1 ? ". " : " ") + Campos.Sustituir(x.Titulo, p.Datos).Trim();

        for (var i = 0; i < visibles.Count; i++)
        {
            var s = visibles[i];
            var nivel = Math.Clamp(s.Nivel, 1, 3);
            var numero = numeros.TryGetValue(s, out var n) ? n : string.Empty;

            foreach (var aviso in avisosAntes.GetValueOrDefault(s) ?? new List<string>())
            {
                Avisar(doc, aviso);
            }
            var titulo = Campos.Sustituir(s.Titulo, p.Datos).Trim();

            // El padre que aparece (el capitulo de una seccion, la seccion de una subseccion).
            SeccionMemoria? padre = null;

            for (var j = i - 1; j >= 0; j--)
            {
                if (Math.Clamp(visibles[j].Nivel, 1, 3) < nivel)
                {
                    padre = visibles[j];
                    break;
                }
            }

            // La portada del capitulo lista sus secciones y subsecciones que aparecen.
            var contenido = new List<(int, string, string?)>();

            if (nivel == 1)
            {
                for (var j = i + 1; j < visibles.Count && Math.Clamp(visibles[j].Nivel, 1, 3) > 1; j++)
                {
                    if (!EsCopia(visibles[j]))
                    {
                        contenido.Add((Math.Clamp(visibles[j].Nivel, 1, 3), Completo(visibles[j]), visibles[j].Plantilla));
                    }
                }
            }

            // La segunda copia de un libro (y las que siguen) no lleva titulo: va dentro de la seccion de la
            // primera, con su subtitulo, su texto si es otro, sus figuras y sus calculos.
            if (copias.TryGetValue(s, out var copia) && copia.Orden > 0)
            {
                var cabeza = copia.Cabeza;
                var sub = subtitulos.GetValueOrDefault(s, string.Empty);
                doc.Cuerpo.Add(new BloqueCopia(sub, s.Id, s.Fuente?.HojaPorPagina ?? true));
                var donde = $"{numero} {Campos.Sustituir(cabeza.Titulo, p.Datos).Trim()} · {sub}";

                if (s.Texto.Trim().Length > 0 && s.Texto.Trim() != cabeza.Texto.Trim())
                {
                    foreach (var par in Parrafos(Campos.Sustituir(s.Texto, p.Datos)))
                    {
                        doc.Cuerpo.Add(par);
                    }
                }

                AgregarImagenes(doc, s, numero, donde, capitulo, ref figura);

                if (ejemplo.Contains(s))
                {
                    Avisar(doc, $"{donde}: {TextoDeEjemplo}");
                }
                else if (s.Fuente is { } fc && fc.Hojas.Count > 0)
                {
                    AgregarCalculos(doc, s, fc, numero, Campos.Sustituir(cabeza.Titulo, p.Datos).Trim() + " · " + sub, vivos, () => $"{capitulo}.{++figura}");
                }

                continue;
            }

            // Una subseccion que sigue directo al titulo de su padre, sin nada en medio, va en
            // la misma pagina (asi esta en la memoria modelo: 2.1 y 2.1.1 juntos).
            var pegado = nivel == 3 && i > 0 && ReferenceEquals(visibles[i - 1], padre) && !EditorMemoria.TieneContenidoPropio(padre!);

            var rotulo = padre is null
                ? string.Empty
                : nivel == 2
                    ? (numeros.TryGetValue(padre, out var np) ? np + "." : string.Empty) + Campos.Sustituir(padre.Titulo, p.Datos).Trim()
                    : Completo(padre);

            var bt = new BloqueTitulo(nivel, numero, titulo, s.Id)
            {
                Rotulo = rotulo,
                Contenido = contenido,
                PegadoAlPadre = pegado,
                Clave = s.Plantilla,
            };

            doc.Cuerpo.Add(bt);
            doc.Indice.Add(bt);

            if (s.Nivel <= 1)
            {
                capitulo = numero;
                figura = 0;
            }

            foreach (var par in Parrafos(Campos.Sustituir(s.Texto, p.Datos)))
            {
                doc.Cuerpo.Add(par);
            }

            AgregarImagenes(doc, s, numero, $"{numero} {titulo}", capitulo, ref figura);

            // Ronda 26: 2.1.2, los estados de carga y las combinaciones leidos del modelo (modelo\cargas.json), como tablas de ETABS.
            if (s.Plantilla == EstadosDeCargaEnLaMemoria.Seccion)
            {
                AgregarCargas(doc, $"{numero} {titulo}");
            }

            // La primera copia de un libro que va varias veces: despues del texto y las figuras de la seccion,
            // su subtitulo, y luego sus calculos.
            if (copias.ContainsKey(s))
            {
                doc.Cuerpo.Add(new BloqueCopia(subtitulos.GetValueOrDefault(s, string.Empty), s.Id, false));
            }

            if (ejemplo.Contains(s))
            {
                Avisar(doc, $"{numero} {titulo}{(copias.ContainsKey(s) ? " · " + subtitulos.GetValueOrDefault(s, string.Empty) : string.Empty)}: {TextoDeEjemplo}");
            }
            else if (s.Fuente is { } f && f.Hojas.Count > 0)
            {
                // Los diagramas de interaccion de las hojas siguen la numeracion de las figuras del capitulo.
                // El libro de cargas de las NTC 2023 (ronda 27): sus sistemas los pinta CadLink (ArmadorMemoria.Cargas.cs).
                if (!AgregarCargasNtc(doc, s, f, numero, titulo, vivos, () => $"{capitulo}.{++figura}"))
                {
                    AgregarCalculos(doc, s, f, numero, titulo, vivos, () => $"{capitulo}.{++figura}");
                }
            }
        }

        foreach (var aviso in avisosAlFinal)
        {
            Avisar(doc, aviso);
        }

        return doc;
    }

    /// <summary>Las tablas de 2.1.2 con lo que guardo «Agregar vistas del modelo»; sin eso, nada.</summary>
    private void AgregarCargas(MemoriaArmada doc, string donde)
    {
        Vista3D.CargasDelModelo? c;

        try
        {
            c = Vista3D.CargasDelModelo.Leer(Carpeta);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Avisar(doc, $"{donde}: no se pudieron leer los estados de carga guardados ({ex.Message}). Vuelve a pulsar «Agregar vistas del modelo».");
            return;
        }

        // Sin leer el modelo, 2.1.2 sale como antes (con lo que el usuario le haya puesto).
        if (c is null || !c.TieneAlgo)
        {
            return;
        }

        doc.Cuerpo.AddRange(EstadosDeCargaEnLaMemoria.Tablas(c));
    }

    /// <summary>Las figuras que se pegaron en la seccion, numeradas en su capitulo («donde»: «4.2 TRABES» para los avisos).</summary>
    private void AgregarImagenes(MemoriaArmada doc, SeccionMemoria s, string numero, string donde, string capitulo, ref int figura)
    {
        foreach (var img in s.Imagenes)
        {
            var ruta = ArchivoMemoria.Absoluta(Carpeta, img.Archivo);

            if (!File.Exists(ruta))
            {
                Avisar(doc, $"{donde}: no se encontró la imagen «{img.Archivo}».");
                continue;
            }

            figura++;
            var bi = new BloqueImagen(ruta, $"{capitulo}.{figura}", Campos.Sustituir(img.Pie, _datos).Trim()) { AnchoPt = img.AnchoPt is > 0 ? img.AnchoPt : null };
            doc.Cuerpo.Add(bi);
            doc.Figuras.Add(bi);

            // Desplazamientos, como en la memoria modelo: cada captura de ETABS con su nota;
            // la tabla del libro va despues de las capturas.
            if (s.Plantilla is "desplazamientos-els" or "desplazamientos-colapso")
            {
                foreach (var par in Parrafos(NotaDesplazamientos))
                {
                    doc.Cuerpo.Add(par);
                }
            }
        }
    }

    private void AgregarCalculos(MemoriaArmada doc, SeccionMemoria s, FuenteExcel f, string numero, string titulo,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, Func<string> siguienteFigura)
    {
        if (string.IsNullOrWhiteSpace(f.Archivo))
        {
            Avisar(doc, $"{numero} {titulo}: la sección no tiene libro de Excel.");
            return;
        }

        var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);
        var libro = Libro(ruta, out var error);

        if (libro is null)
        {
            Avisar(doc, $"{numero} {titulo}: {error}");
            return;
        }

        var primera = true;
        var hojas = f.Hojas.Where(x => Cumple(libro, x.SoloSi)).ToList();

        // El diagrama de interaccion 3D de la hoja que trae el bloque CadLink_3D (columnas y muros de
        // concreto armado) va despues de los calculos de esa hoja: de su ultima entrada, si sale en
        // varios rangos. Con «Diagramas» apagado, o sin la hoja del ancla, la seccion sale como antes.
        var hojaDelDiagrama = f.Diagramas ? HojaDelDiagrama(libro) : null;
        var conDiagrama = hojaDelDiagrama is null
            ? -1
            : hojas.FindLastIndex(x => x.Grafico is null && ReferenceEquals(libro.Hoja(x.Nombre), hojaDelDiagrama));
        var indice = -1;

        void DiagramaDespues(int i)
        {
            if (i == conDiagrama)
            {
                AgregarDiagrama(doc, ruta, libro, hojaDelDiagrama!, vivos, numero, titulo, siguienteFigura);
            }

            // Los dibujos de CadLink de esta hoja (el refuerzo del muro, el mapa sismico...), despues de su ultima entrada
            // (tambien de su grafica aparte: el mapa va despues de la grafica del espectro) y del diagrama.
            if (f.Diagramas && libro.Hoja(hojas[i].Nombre) is { } hd
                && i == hojas.FindLastIndex(x => ReferenceEquals(libro.Hoja(x.Nombre), hd)))
            {
                // Las partes de la hoja que lleva esta seccion (sin rango, toda): los desplazamientos dibujan solo las suyas.
                var entradas = hojas.Where(x => x.Grafico is null && ReferenceEquals(libro.Hoja(x.Nombre), hd)).ToList();
                var rangos = entradas.Count == 0 || entradas.Any(x => string.IsNullOrWhiteSpace(x.Rango))
                    ? null
                    : entradas.SelectMany(x => TablaDeHoja.Rangos(libro, hd, x.Rango)).ToList();
                AgregarDibujos(doc, ruta, libro, hd, vivos, numero, titulo, siguienteFigura, rangos);
            }

            // La nota de la a0r y la c de PRODISIS (capturadas por el usuario), despues de la hoja de espectro, con o sin los dibujos.
            if (libro.Hoja(hojas[i].Nombre) is { } hn && i == hojas.FindLastIndex(x => ReferenceEquals(libro.Hoja(x.Nombre), hn)))
            {
                AgregarNotaDePRODISIS(doc, ruta, libro, hn, vivos);
            }

            // El armado de la trabe de una hoja TRABE (TrabeEnLaMemoria), despues de su ultima entrada.
            TrabeDespues(doc, ruta, libro, hojas, i, f, vivos, numero, titulo, siguienteFigura);
        }

        // Los croquis que ya salieron en la seccion, por hoja (una hoja puede ir en varias entradas).
        var croquisPuestos = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

        foreach (var h in hojas)
        {
            indice++;
            var hoja = libro.Hoja(h.Nombre);

            if (hoja is null)
            {
                Avisar(doc, $"{numero} {titulo}: el libro «{Path.GetFileName(ruta)}» no tiene la hoja «{h.Nombre}».");
                continue;
            }

            if (h.Grafico is { Length: > 0 } grafico)
            {
                if (!TieneGrafica(hoja, grafico))
                {
                    Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» ya no tiene la gráfica «{grafico}» (¿se le cambió el nombre?).");
                    DiagramaDespues(indice);
                    continue;
                }

                // La dibuja CadLink, con Excel y sin Excel, justo debajo de su tabla (la del espectro: hasta 3 s desde la ronda 23), con los
                // valores de sus celdas (los de Excel en pantalla, si esta abierto). Una que CadLink no sabe dibujar (de
                // barras, de area) sale como imagen de Excel, si la hay.
                var desdeLaGrafica = doc.Cuerpo.Count;

                if (GraficaDeLaMemoria(libro, ruta, hoja, grafico, vivos) is { } escena)
                {
                    doc.Cuerpo.Add(new BloqueCroquis(escena, Path.GetFileName(ruta), hoja.Nombre, grafico));
                    primera = false;
                }
                else if (_imagenes is not null && _imagenes.TryGetValue(ClaveGrafico(ruta, hoja.Nombre, grafico), out var pngG) && File.Exists(pngG))
                {
                    doc.Cuerpo.Add(new BloqueImagenCalculo(pngG, 0, Path.GetFileName(ruta), hoja.Nombre, grafico, f.HojaPorPagina && !primera));
                    primera = false;
                }
                else if (_imagenes is null)
                {
                    Avisar(doc, $"{numero} {titulo}: la gráfica «{grafico}» sale en la memoria cuando CadLink tenga Excel.");
                }

                // Lo que va despues de la ultima entrada de la hoja (el mapa sismico, despues de la grafica del espectro).
                DiagramaDespues(indice);

                // Ronda 28: la grafica, el mapa y la nota de PRODISIS, en una sola hoja.
                JuntarEnUnaHoja(doc, desdeLaGrafica);
                continue;
            }

            // Cada area de impresion en pedazos que caben en la hoja (con sus titulos).
            var piezas = Piezas(libro, hoja, ruta, h.Rango, vivos, GraficasAparte(f, h));

            if (piezas.Count == 0)
            {
                Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» está vacía.");
                DiagramaDespues(indice);
                continue;
            }

            // Los croquis de la hoja (formas de Excel), despues del pedazo donde empiezan; con la casilla de los dibujos.
            var croquis = f.Diagramas ? Croquis(libro, hoja) : new List<(FiguraDeDibujos, Diseno.Graficos.Escena2D)>();

            if (!croquisPuestos.TryGetValue(hoja.Nombre, out var puestos))
            {
                croquisPuestos[hoja.Nombre] = puestos = new HashSet<int>();
            }

            foreach (var pz in piezas)
            {
                var r = pz.Rango;
                var esUltimo = ReferenceEquals(pz, piezas[^1]);

                // Un pedazo sin nada que se vea (solo renglones en blanco, lo que sobra tras un salto de pagina de la hoja) no sale: su
                // hoja nueva quedaba en blanco (ronda 25). Sus croquis si, si los hay.
                if (PedazoVacio(libro, hoja, pz, ruta, vivos))
                {
                    PonerCroquis(doc, croquis, puestos, pz, comoImagen: false, esUltimo, Path.GetFileName(ruta), hoja.Nombre);
                    continue;
                }

                // Como imagen de Excel: el pedazo entero o, si lleva celdas en blanco, sus partes (todas, o va como tabla).
                var partes = PartesDeLaImagen(hoja, pz);
                var pngs = partes.Select(x => _imagenes is not null && _imagenes.TryGetValue(ClaveImagen(ruta, hoja.Nombre, x.Parte), out var p) && File.Exists(p) ? p : null).ToList();

                if (f.ComoImagen && partes.Count > 0 && pngs.All(x => x is not null))
                {
                    for (var k = 0; k < partes.Count; k++)
                    {
                        var (parte, fraccion, margen) = partes[k];
                        var rp = parte.Rango;
                        var ancho = Enumerable.Range(rp.Columna1, rp.Columnas)
                            .Where(c => !hoja.ColumnasOcultas.Contains(c) && !parte.ColumnasFuera.Contains(c))
                            .Sum(c => TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c)));
                        doc.Cuerpo.Add(new BloqueImagenCalculo(pngs[k]!, ancho, Path.GetFileName(ruta), hoja.Nombre, rp.ToString(), k == 0 && f.HojaPorPagina && !primera)
                        {
                            Fraccion = fraccion,
                            Margen = margen,
                        });
                    }

                    primera = false;
                    PonerCroquis(doc, croquis, puestos, pz, comoImagen: true, esUltimo, Path.GetFileName(ruta), hoja.Nombre);
                    continue;
                }

                IReadOnlyDictionary<(int Fila, int Columna), object?>? enVivo = null;
                vivos?.TryGetValue(ClaveVivo(ruta, hoja.Nombre, pz.Caja), out enVivo);

                // Sin los renglones que no son dato (castillos sin medidas, muros que no existen).
                var tabla = TablaDeHoja.Extraer(libro, hoja, r, enVivo, pz.FilasFuera.ToList(), pz.ColumnasFuera.ToList(), pz.CeldasFuera);

                // La primera hoja de la seccion va pegada a su titulo; las demas, con
                // «una hoja por pagina», empiezan en pagina nueva como al imprimir.
                doc.Cuerpo.Add(new BloqueTabla(tabla, Path.GetFileName(ruta), f.HojaPorPagina && !primera));
                primera = false;
                PonerCroquis(doc, croquis, puestos, pz, comoImagen: false, esUltimo, Path.GetFileName(ruta), hoja.Nombre);

                if (tabla.FormulasSinValor > 0 && enVivo is null)
                {
                    Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» tiene {tabla.FormulasSinValor} fórmulas sin resultado guardado. " +
                                "Ábrela en Excel (botón «Abrir en Excel») y guárdala: los resultados aparecen en cuanto Excel calcula.");
                }

                if (tabla.Recortada)
                {
                    Avisar(doc, $"{numero} {titulo}: la hoja «{h.Nombre}» tiene más de {TablaDeHoja.MaximoFilas} renglones visibles; " +
                                "se copiaron los primeros. Indica un rango para elegir cuáles.");
                }
            }

            DiagramaDespues(indice);
        }
    }

    // ---------------------------------------------------------------- el diagrama de interaccion 3D

    /// <summary>¿El libro trae el diagrama de interaccion 3D (el ancla CadLink_3D en una de sus hojas)?</summary>
    public static bool TieneDiagrama(LibroConFormato libro) => HojaDelDiagrama(libro) is not null;

    /// <summary>La hoja donde esta el ancla CadLink_3D del libro, o null si no la trae.</summary>
    private static HojaConFormato? HojaDelDiagrama(LibroConFormato libro) =>
        libro.Nombres.TryGetValue(Calculo.FiguraDeHoja.NombreAncla, out var ancla) ? libro.Hoja(ancla.Hoja) : null;

    /// <summary>
    /// La figura del diagrama de la hoja, numerada, despues de sus calculos. Si el bloque esta mal, no va y
    /// queda el aviso de lo que le falta; lo que no impide dibujar (una D/C de la hoja que no es numero)
    /// tambien se avisa.
    /// </summary>
    private void AgregarDiagrama(MemoriaArmada doc, string ruta, LibroConFormato libro, HojaConFormato hoja,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, string numero, string titulo,
        Func<string> siguienteFigura)
    {
        var figura = Diagrama(ruta, libro, hoja, vivos, out var error);

        if (figura is null)
        {
            Avisar(doc, $"{numero} {titulo}: el diagrama de interacción 3D de la hoja «{hoja.Nombre}» no sale: {error}");
            return;
        }

        if (figura.Diagrama is null)
        {
            Avisar(doc, $"{numero} {titulo}: {figura.Aviso ?? "No se puede dibujar el diagrama de interacción 3D."} La sección sale sin el diagrama.");
            return;
        }

        foreach (var nota in figura.Notas)
        {
            Avisar(doc, $"{numero} {titulo}: diagrama de interacción 3D: {nota}");
        }

        var bloque = new BloqueDiagrama(figura, siguienteFigura(), PieDelDiagrama(figura), Path.GetFileName(ruta), hoja.Nombre);
        doc.Cuerpo.Add(bloque);
        doc.Figuras.Add(bloque);
    }

    /// <summary>
    /// «Diagrama de interacción de diseño de la columna de 40 × 50 cm, 4#8 + 6#6»: el tipo de la
    /// superficie y el titulo del bloque (con su articulo si empieza con «Columna» o «Muro»; si no,
    /// despues de dos puntos).
    /// </summary>
    public static string PieDelDiagrama(Calculo.FiguraInteraccionApp f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var tipo = f.Diagrama?.Tipo switch
        {
            Diseno.Concreto.Columnas.TipoDeResistencia.Nominal => "nominal",
            Diseno.Concreto.Columnas.TipoDeResistencia.Probable => "probable",
            _ => "de diseño",
        };
        var t = (f.Titulo ?? string.Empty).Trim();

        if (t.Length == 0 || t == Calculo.FiguraDeHoja.TituloPorOmision)
        {
            return "Diagrama de interacción " + tipo;
        }

        var palabra = new string(t.TakeWhile(char.IsLetter).ToArray()).ToLowerInvariant();
        var articulo = palabra switch
        {
            "columna" or "sección" or "seccion" or "pila" => "de la ",
            "muro" or "elemento" or "pilar" => "del ",
            _ => null,
        };

        return articulo is null
            ? $"Diagrama de interacción {tipo}: {t}"
            : $"Diagrama de interacción {tipo} {articulo}{char.ToLowerInvariant(t[0])}{t[1..]}";
    }

    /// <summary>Los diagramas ya armados, por libro y hoja: su firma (archivo y valores de Excel) y la figura.</summary>
    private readonly Dictionary<string, (string Firma, Calculo.FiguraInteraccionApp Figura)> _diagramas = new(StringComparer.Ordinal);

    /// <summary>
    /// El diagrama de la hoja con lo que calcula CadLink ahora: el libro guardado y, si esta abierto en
    /// Excel, los datos que Excel tiene en pantalla («vivos», los de las areas de impresion de sus
    /// hojas). Los datos se escriben en un calculo propio del libro (el archivo no se toca) y CadLink
    /// recalcula el bloque, que sale de formulas de una hoja oculta: asi la figura dice lo mismo que las
    /// tablas aunque Excel no haya guardado. Se guarda mientras no cambien el archivo ni esos valores; la
    /// superficie, ademas, la guarda FiguraDeHoja por su seccion.
    /// </summary>
    private Calculo.FiguraInteraccionApp? Diagrama(string ruta, LibroConFormato libro, HojaConFormato hoja,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, out string? error)
    {
        error = null;
        var cual = Clave(ruta) + "|" + hoja.Nombre;
        var enVivo = DatosEnVivo(ruta, vivos);
        string firma;

        try
        {
            var fi = new FileInfo(ruta);
            firma = fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|"
                    + fi.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Huella(enVivo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return null;
        }

        lock (_candado)
        {
            if (_diagramas.TryGetValue(cual, out var ya) && ya.Firma == firma)
            {
                return ya.Figura;
            }
        }

        Calculo.LibroCalculo calc;

        try
        {
            calc = Calculo.LibroCalculo.Abrir(ruta);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException
                                       or InvalidOperationException)
        {
            // Excel escribe el archivo en varios pasos: si se lee a la mitad, va el dibujo anterior.
            lock (_candado)
            {
                if (_diagramas.TryGetValue(cual, out var anterior))
                {
                    return anterior.Figura;
                }
            }

            error = $"no se pudo leer «{Path.GetFileName(ruta)}» ({ex.Message}).";
            return null;
        }

        // Lo que Excel tiene en pantalla y no ha guardado: los datos (no las formulas, que recalcula CadLink).
        foreach (var ((h, f, c), v) in enVivo)
        {
            if (v is ErrorExcel || calc.Hoja(h) is null || calc.EsFormula(h, f, c) || Calculo.LibroCalculo.Iguales(calc.Valor(h, f, c), v))
            {
                continue;
            }

            calc.Escribir(h, f, c, ComoSeEscribe(v), out _);
        }

        var figura = Calculo.FiguraDeHoja.Leer(calc, libro, hoja, vivos: null);

        if (figura is null)
        {
            error = "el libro ya no trae el ancla CadLink_3D en esa hoja.";
            return null;
        }

        lock (_candado)
        {
            _diagramas[cual] = (firma, figura);
        }

        return figura;
    }

    /// <summary>Los valores de Excel de todas las hojas del libro que vienen en «vivos», por hoja y celda.</summary>
    private static SortedDictionary<(string Hoja, int Fila, int Columna), object?> DatosEnVivo(string ruta,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        var res = new SortedDictionary<(string Hoja, int Fila, int Columna), object?>(Comparer<(string Hoja, int Fila, int Columna)>.Create((a, b) =>
        {
            var c = string.CompareOrdinal(a.Hoja, b.Hoja);
            return c != 0 ? c : a.Fila != b.Fila ? a.Fila.CompareTo(b.Fila) : a.Columna.CompareTo(b.Columna);
        }));

        if (vivos is null)
        {
            return res;
        }

        // La clave es «ruta|hoja|rango» (ClaveVivo): la hoja va entre la ruta y el ultimo «|».
        var prefijo = Clave(ruta) + "|";

        foreach (var (clave, valores) in vivos)
        {
            var corte = clave.LastIndexOf('|');

            if (!clave.StartsWith(prefijo, StringComparison.Ordinal) || corte < prefijo.Length)
            {
                continue;
            }

            var hoja = clave[prefijo.Length..corte];

            foreach (var ((f, c), v) in valores)
            {
                res[(hoja, f, c)] = v;
            }
        }

        return res;
    }

    /// <summary>La huella de los valores en vivo (vacia sin ellos): si no cambia, el dibujo tampoco.</summary>
    private static string Huella(SortedDictionary<(string Hoja, int Fila, int Columna), object?> enVivo)
    {
        if (enVivo.Count == 0)
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder(enVivo.Count * 16);

        foreach (var ((h, f, c), v) in enVivo)
        {
            sb.Append(h).Append('!').Append(f).Append(',').Append(c).Append('=').Append(v switch
            {
                double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                null => string.Empty,
                _ => Calculo.ConvExcel.Texto(v),
            }).Append('\u0001');
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>Un valor de Excel como se escribe en la celda: el numero exacto, el texto como texto, VERDADERO o FALSO, o vacio.</summary>
    private static string ComoSeEscribe(object? v) => v switch
    {
        double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        bool b => b ? "VERDADERO" : "FALSO",
        string s => "'" + s,
        null => string.Empty,
        _ => "'" + Calculo.ConvExcel.Texto(v),
    };

    private IReadOnlyDictionary<string, string>? _imagenes;

    // Los datos de la memoria que se esta armando (los campos de los pies de las figuras).
    private DatosMemoria _datos = new();

    // Los libros de las secciones de la memoria que se arma (rutas completas): un dibujo de una hoja puede usar otro (los desplazamientos,
    // el modelo del libro de los modos).
    private List<string> _librosDeLaMemoria = new();

    public static string ClaveVivo(string ruta, string hoja, RangoCeldas r) => $"{Clave(ruta)}|{hoja}|{r}";

    /// <summary>La de la imagen de una grafica de la hoja.</summary>
    public static string ClaveGrafico(string ruta, string hoja, string grafico) => $"{Clave(ruta)}|{hoja}|grafico:{grafico}";

    /// <summary>La hoja tiene un dibujo con ese nombre (la grafica «Gráfico 2»).</summary>
    private static bool TieneGrafica(HojaConFormato hoja, string nombre) =>
        hoja.Dibujos.Any(d => string.Equals(d.Nombre.Trim(), nombre.Trim(), StringComparison.Ordinal));

    /// <summary>La grafica de la hoja con ese nombre, si CadLink sabe dibujarla (GraficaEnLaMemoria); null si no.</summary>
    private static GraficaExcel? GraficaQueDibujaCadLink(HojaConFormato hoja, string nombre) =>
        hoja.Graficas.FirstOrDefault(g => string.Equals(g.Nombre.Trim(), nombre.Trim(), StringComparison.Ordinal) && GraficaEnLaMemoria.SabeDibujar(g));

    /// <summary>Los rangos de donde salen las series de una grafica (sin repetir), con su hoja.</summary>
    private static IEnumerable<(string Hoja, RangoCeldas Rango)> RangosDeLaGrafica(GraficaExcel g, string hoja) =>
        g.Series.SelectMany(s => new[] { s.RefX, s.RefY, s.RefNombre })
            .Select(x => GraficasDeHoja.Referencia(x, hoja)).OfType<(string Hoja, RangoCeldas Rango)>().Distinct();

    // Las graficas ya dibujadas, por libro, hoja y grafica: su firma (los valores de sus series) y la escena.
    private readonly Dictionary<string, (string Firma, Diseno.Graficos.Escena2D? Escena)> _graficas = new(StringComparer.Ordinal);

    /// <summary>
    /// La grafica «nombre» de la hoja dibujada por CadLink (GraficaEnLaMemoria), con los valores de sus celdas: los de Excel
    /// en pantalla si el libro esta abierto, o los del libro. Null si CadLink no la sabe dibujar o no tiene puntos.
    /// </summary>
    private Diseno.Graficos.Escena2D? GraficaDeLaMemoria(LibroConFormato libro, string ruta, HojaConFormato hoja, string nombre,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos)
    {
        if (GraficaQueDibujaCadLink(hoja, nombre) is not { } g)
        {
            return null;
        }

        // Lo de Excel en pantalla, por hoja (ValorDe busca en todos los pedidos de la hoja).
        var series = GraficaEnLaMemoria.Series(g, hoja.Nombre, (h, f, c) => ValorDe(libro, ruta, libro.Hoja(h)?.Nombre ?? h, f, c, vivos));
        var firma = string.Join("|", series.Select(s => s.Nombre + ":" + s.Color + ":" + string.Join(";", s.Tramos.Select(t =>
            string.Join(",", t.Select(p => p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + p.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))))));
        var cual = Clave(ruta) + "|" + hoja.Nombre + "|" + nombre;

        lock (_candado)
        {
            if (_graficas.TryGetValue(cual, out var ya) && ya.Firma == firma)
            {
                return ya.Escena;
            }
        }

        var escena = series.Count == 0 ? null : GraficaEnLaMemoria.Escena(g, series);

        lock (_candado)
        {
            _graficas[cual] = (firma, escena);
        }

        return escena;
    }

    /// <summary>La de la imagen de un pedazo: su rango y lo que se oculta.</summary>
    public static string ClaveImagen(string ruta, string hoja, PiezaDeHoja pz) => $"{Clave(ruta)}|{hoja}|{pz.Firma}";

    private static void Avisar(MemoriaArmada doc, string texto)
    {
        doc.Avisos.Add(texto);
        doc.Cuerpo.Add(new BloqueAviso(texto));
    }

    /// <summary>
    /// Convierte el texto editado en parrafos. Marcas, al principio del renglon:
    /// «# » subtitulo en negritas · «- » viñeta · «* » renglon con sangria (sin viñeta, como
    /// «4.1. Estructura del Grupo B») · «> » centrado · «>> » a la derecha en negritas (la
    /// firma) · «---» salto de pagina. Un renglon vacio deja un renglon en blanco.
    /// </summary>
    public static IEnumerable<BloqueParrafo> Parrafos(string texto)
    {
        var lineas = (texto ?? string.Empty).Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).ToList();

        // Los renglones vacios del principio SI cuentan (bajan el texto en la hoja, como en la
        // presentacion de la introduccion); los del final no.
        while (lineas.Count > 0 && lineas[^1].Trim().Length == 0)
        {
            lineas.RemoveAt(lineas.Count - 1);
        }

        foreach (var linea in lineas)
        {
            var t = linea.TrimStart();

            if (t.Length == 0)
            {
                yield return new BloqueParrafo(string.Empty, TipoParrafo.Vacio);
            }
            else if (t == "---")
            {
                yield return new BloqueParrafo(string.Empty, TipoParrafo.SaltoDePagina);
            }
            else if (t.StartsWith("# ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Subtitulo);
            }
            else if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("• ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Vineta);
            }
            else if (t.StartsWith("* ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Sangria);
            }
            else if (t.StartsWith(">> ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[3..].Trim(), TipoParrafo.Derecha);
            }
            else if (t.StartsWith("> ", StringComparison.Ordinal))
            {
                yield return new BloqueParrafo(t[2..].Trim(), TipoParrafo.Centrado);
            }
            else
            {
                yield return new BloqueParrafo(t, TipoParrafo.Normal);
            }
        }
    }
}
