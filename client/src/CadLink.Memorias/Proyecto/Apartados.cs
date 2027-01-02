using System.Globalization;
using System.Text;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  LOS APARTADOS DE LA PESTAÑA «HOJAS DE CÁLCULO»
//
//  «Quiero darle más orden a los cálculos: en la sección de hojas de cálculo vas a crear
//  apartados: sistema de piso, muros estructurales, concreto, acero, cimentación» (el usuario).
//  La columna izquierda de la pestaña deja de ser una sola lista de libros: son seis apartados
//  (más «Otros libros» si hace falta), cada uno con sus elementos. Un elemento abre su libro y
//  va a su hoja; el libro de acero, que trae todo lo de acero en un solo archivo, da un
//  elemento por cada cosa que revisa, y sus conexiones van en una subpágina («de conexiones
//  salgan lo a momento, a cortante, etc.»).
//
//  Aquí está todo lo que no es pintar: qué hay en cada apartado, los pendientes (los libros que
//  el usuario va a subir), cómo entra solo un libro nuevo de Plantillas/Hojas, qué está en la
//  memoria abierta y los renglones que pinta la ventana. La ventana (MainWindow.Hojas.cs) solo
//  los pinta; la maqueta de tools/prueba-memorias («apartados-demo») pinta los mismos renglones.
//
//  El catálogo de la memoria (Catalogo.cs) no cambia: los apartados son otra forma de llegar a
//  sus mismos libros. El capítulo de la memoria sigue siendo el del catálogo (la losa de
//  escalera va al capítulo 3 aunque se elija en el apartado que sea).
// ============================================================================

/// <summary>Una hoja (pestaña) de un elemento: su nombre en el libro y qué revisa (para el globo de ayuda).</summary>
public sealed record HojaDeElemento(string Nombre, string? Ayuda = null);

/// <summary>
/// Lo que pone un libro nuevo en el lugar de un pendiente: las palabras de su nombre de archivo
/// (cada opción es un juego de palabras que deben estar todas) y el título de su sección en la
/// memoria.
/// </summary>
public sealed record PendienteDeLibro(IReadOnlyList<IReadOnlyList<string>> Palabras, string TituloMemoria)
{
    /// <summary>Las palabras como se las diría al usuario: «LOSACERO», «LOSA y ACERO».</summary>
    public string Ejemplo => string.Join(" o ", Palabras.Select(p => "«" + string.Join(" y ", p) + "»"));
}

/// <summary>
/// Un elemento de un apartado, lo que se pulsa. Es una de cuatro cosas: un libro del catálogo
/// (<see cref="Entrada"/>; si trae <see cref="Hojas"/>, son las suyas y va a la primera; si no,
/// son las del libro y va a la de siempre); un libro nuevo de Plantillas/Hojas, con una entrada
/// hecha al vuelo (<see cref="EsLibroNuevo"/>); un pendiente, sin libro todavía
/// (<see cref="Pendiente"/>); o la puerta de una subpágina (<see cref="Subpagina"/>).
/// </summary>
public sealed record ElementoDeHojas(
    string Clave,
    string Titulo,
    string Descripcion,
    HojaCatalogo? Entrada = null,
    IReadOnlyList<HojaDeElemento>? Hojas = null,
    PendienteDeLibro? Pendiente = null,
    string? Subpagina = null,
    bool EsLibroNuevo = false,
    TramoDeHojas? Tramo = null)
{
    public bool EsLibro => Entrada is not null;

    /// <summary>La hoja a la que va al elegirlo; null: la de siempre del libro (o, en un tramo que no es el primero, la suya).</summary>
    public string? PrimeraHoja => Hojas is { Count: > 0 } h ? h[0].Nombre : Tramo?.Desde;

    /// <summary>
    /// Las hojas del libro que son de este elemento: las de su tramo (el libro de sismo: MOC 2015 o NTC 2023), o todas si no tiene.
    /// </summary>
    public IReadOnlyList<(string Nombre, bool Oculta)> DelTramo(IReadOnlyList<(string Nombre, bool Oculta)> delLibro)
    {
        if (Tramo is null)
        {
            return delLibro;
        }

        var suyas = CatalogoMemoria.HojasPorTramo(Entrada, delLibro.Select(h => h.Nombre).ToList()).FirstOrDefault(g => g.Tramo == Tramo).Hojas ?? Array.Empty<string>();
        return delLibro.Where(h => suyas.Contains(h.Nombre)).ToList();
    }
}

/// <summary>Un grupo de una subpágina («A momento», «A cortante»...).</summary>
public sealed record GrupoDeHojas(string Titulo, IReadOnlyList<ElementoDeHojas> Elementos);

/// <summary>
/// Una subpágina: se abre en el mismo panel, en lugar de la lista, con «◄ Acero» para regresar.
/// </summary>
public sealed record SubpaginaDeHojas(string Clave, string Titulo, string Descripcion, string Apartado, string Regreso,
    IReadOnlyList<GrupoDeHojas> Grupos)
{
    public IEnumerable<ElementoDeHojas> Elementos => Grupos.SelectMany(g => g.Elementos);
}

/// <summary>
/// Un apartado. «Capitulo» es el de la memoria al que van sus libros nuevos (los del catálogo
/// van al suyo). «Palabras»: las del nombre de un libro nuevo que lo traen aquí.
/// </summary>
public sealed record ApartadoDeHojas(string Clave, string Titulo, string Descripcion, string Capitulo,
    IReadOnlyList<string> Palabras, IReadOnlyList<ElementoDeHojas> Elementos);

/// <summary>Un libro de Plantillas/Hojas que no está en el catálogo, y dónde quedó.</summary>
public sealed record LibroNuevo(string Archivo, string Apartado, string? Pendiente, HojaCatalogo Entrada);

/// <summary>
/// Lo que el usuario tiene abierto en el panel: los apartados abiertos (pueden ser varios), la
/// subpágina (o null) y el elemento elegido (se marca y se conserva al refrescar).
/// </summary>
public sealed class EstadoDelPanel
{
    public HashSet<string> Abiertos { get; } = new(StringComparer.Ordinal);

    public string? Pagina { get; set; }

    public string? Elegido { get; set; }

    /// <summary>Abre o cierra un apartado.</summary>
    public void Alternar(string apartado)
    {
        if (!Abiertos.Remove(apartado))
        {
            Abiertos.Add(apartado);
        }
    }
}

/// <summary>Lo que hay de un libro del catálogo en la memoria abierta.</summary>
public sealed record LibroEnMemoria(bool EnMemoria, IReadOnlySet<string> Hojas);

/// <summary>
/// Qué está en la memoria abierta, por clave del catálogo (también las «libro:...» de los libros
/// nuevos). Es la misma regla de siempre de la pestaña: el libro está si alguna sección tiene su
/// clave y su archivo, y sus hojas son las de todas las secciones con ese archivo (el de sismo
/// llena 2.3.1 a 2.3.7); el viento, si hay una sección de viento.
/// </summary>
public sealed class EstadoDeLaMemoria
{
    private static readonly LibroEnMemoria Nada = new(false, new HashSet<string>());
    private readonly ProyectoMemoria? _memoria;
    private readonly Dictionary<string, LibroEnMemoria> _hechos = new(StringComparer.Ordinal);

    public EstadoDeLaMemoria(ProyectoMemoria? memoria) => _memoria = memoria;

    public static readonly EstadoDeLaMemoria SinMemoria = new(null);

    public LibroEnMemoria De(string clave)
    {
        if (_memoria is null)
        {
            return Nada;
        }

        if (_hechos.TryGetValue(clave, out var ya))
        {
            return ya;
        }

        var archivos = _memoria.Secciones.Where(s => s.Plantilla == clave && s.Fuente is { Archivo.Length: > 0 })
            .Select(s => s.Fuente!.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fuentes = _memoria.Secciones.Where(s => s.Fuente is { Archivo.Length: > 0 } f && archivos.Contains(f.Archivo))
            .Select(s => s.Fuente!).ToList();
        var enMemoria = clave == CatalogoMemoria.ClaveViento
            ? _memoria.Secciones.Any(s => s.Plantilla == clave)
            : fuentes.Count > 0;
        var hojas = fuentes.SelectMany(f => f.Hojas.Select(h => h.Nombre.Trim())).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return _hechos[clave] = new LibroEnMemoria(enMemoria, hojas);
    }
}

/// <summary>Qué es cada renglón del panel.</summary>
public enum TipoDeRenglon
{
    /// <summary>El encabezado de un apartado: se pulsa para abrirlo o cerrarlo.</summary>
    Apartado,

    /// <summary>Un libro (o una parte del libro de acero): se pulsa para abrirlo en su hoja.</summary>
    Elemento,

    /// <summary>Un libro que todavía no está: en gris, pulsarlo solo lo explica.</summary>
    Pendiente,

    /// <summary>La puerta de una subpágina («Conexiones ►»).</summary>
    Subpagina,

    /// <summary>«◄ Acero»: regresa de la subpágina.</summary>
    Regreso,

    /// <summary>El título de la subpágina.</summary>
    Pagina,

    /// <summary>El título de un grupo de la subpágina («A MOMENTO»).</summary>
    Grupo,
}

/// <summary>Una hoja de un renglón (un botón chico); en verde si entra en la memoria.</summary>
public sealed record HojaDelRenglon(string Nombre, bool EnMemoria, string? Ayuda);

/// <summary>
/// Un renglón del panel, ya resuelto: lo que pinta la ventana tal cual. «Clave»: la del
/// apartado, del elemento o de la subpágina. «Ayuda»: el globo.
/// </summary>
public sealed record RenglonDeHojas(
    TipoDeRenglon Tipo,
    string Clave,
    string Titulo,
    string Detalle,
    string Ayuda,
    bool Abierto,
    bool EnMemoria,
    bool Elegido,
    IReadOnlyList<HojaDelRenglon> Hojas,
    ElementoDeHojas? Elemento)
{
    /// <summary>Los botones de las hojas salen si son varias, o si la única está en la memoria (como antes).</summary>
    public bool VerHojas => Hojas.Count > 1 || EnMemoria && Hojas.Count > 0;
}

/// <summary>
/// El panel armado: los apartados con sus elementos (con los libros nuevos ya en su lugar) y las
/// subpáginas. Se arma con <see cref="ApartadosDeHojas.Armar"/>.
/// </summary>
public sealed class PanelDeHojas
{
    internal PanelDeHojas(IReadOnlyList<ApartadoDeHojas> apartados, IReadOnlyList<SubpaginaDeHojas> subpaginas, IReadOnlyList<LibroNuevo> nuevos)
    {
        Apartados = apartados;
        Subpaginas = subpaginas;
        LibrosNuevos = nuevos;
    }

    public IReadOnlyList<ApartadoDeHojas> Apartados { get; }

    public IReadOnlyList<SubpaginaDeHojas> Subpaginas { get; }

    /// <summary>Los libros de la carpeta que no están en el catálogo, y dónde quedaron.</summary>
    public IReadOnlyList<LibroNuevo> LibrosNuevos { get; }

    /// <summary>Todos los elementos: los de los apartados y los de las subpáginas.</summary>
    public IEnumerable<ElementoDeHojas> Elementos => Apartados.SelectMany(a => a.Elementos).Concat(Subpaginas.SelectMany(s => s.Elementos));

    public ElementoDeHojas? Buscar(string? clave) => clave is null ? null : Elementos.FirstOrDefault(e => e.Clave == clave);

    public SubpaginaDeHojas? Subpagina(string? clave) => clave is null ? null : Subpaginas.FirstOrDefault(s => s.Clave == clave);

    /// <summary>La entrada de una clave de la memoria: la del catálogo, o la hecha al vuelo de un libro nuevo («libro:...»).</summary>
    public HojaCatalogo? Entrada(string? clave) =>
        CatalogoMemoria.Buscar(clave) ?? LibrosNuevos.FirstOrDefault(l => l.Entrada.Clave == clave)?.Entrada;

    /// <summary>
    /// El elemento donde está una hoja de un libro (para marcar dónde está lo que se edita desde
    /// la memoria): el que tiene esa hoja entre las suyas, si no el de su tramo, si no el primero de ese libro.
    /// «delLibro»: las hojas del libro, para los de un tramo (el libro de sismo: una hoja de las NTC 2023 marca ese elemento); sin
    /// ellas, el primero.
    /// </summary>
    public ElementoDeHojas? ElementoDe(string? clave, string? hoja, IReadOnlyList<string>? delLibro = null)
    {
        var deEseLibro = Elementos.Where(e => e.Entrada is { } x && x.Clave == clave).ToList();
        var tramo = hoja is not null && delLibro is not null ? CatalogoMemoria.TramoDe(deEseLibro.FirstOrDefault()?.Entrada, delLibro, hoja) : null;
        return deEseLibro.FirstOrDefault(e => hoja is not null && e.Hojas?.Any(h => Igual(h.Nombre, hoja)) == true)
               ?? (tramo is null ? null : deEseLibro.FirstOrDefault(e => e.Hojas is null && e.Tramo == tramo))
               ?? deEseLibro.FirstOrDefault(e => e.Hojas is null)
               ?? deEseLibro.FirstOrDefault();
    }

    /// <summary>
    /// El apartado y la subpágina donde está un elemento (para abrirlos al marcarlo).
    /// </summary>
    public (string? Apartado, string? Subpagina) DondeEsta(ElementoDeHojas e)
    {
        if (Apartados.FirstOrDefault(a => a.Elementos.Contains(e)) is { } ap)
        {
            return (ap.Clave, null);
        }

        return Subpaginas.FirstOrDefault(s => s.Elementos.Contains(e)) is { } sp ? (sp.Apartado, sp.Clave) : (null, null);
    }

    /// <summary>
    /// Los renglones que se pintan. «hojasDelLibro» da las hojas (nombre y si está oculta) del
    /// libro de una entrada, de la copia de la memoria si la hay y si no de Plantillas/Hojas; o
    /// null si no se pudo leer. Solo se le piden las de los elementos que se ven.
    /// </summary>
    public IReadOnlyList<RenglonDeHojas> Renglones(EstadoDelPanel estado, EstadoDeLaMemoria memoria,
        Func<HojaCatalogo, IReadOnlyList<(string Nombre, bool Oculta)>?> hojasDelLibro)
    {
        var res = new List<RenglonDeHojas>();
        var leidas = new Dictionary<string, IReadOnlyList<(string Nombre, bool Oculta)>?>(StringComparer.Ordinal);

        IReadOnlyList<(string Nombre, bool Oculta)>? Hojas(HojaCatalogo h)
        {
            if (!leidas.TryGetValue(h.Clave, out var l))
            {
                leidas[h.Clave] = l = h.Archivo.Length == 0 ? null : hojasDelLibro(h);
            }

            return l;
        }

        if (Subpagina(estado.Pagina) is { } sp)
        {
            var ap = Apartados.FirstOrDefault(a => a.Clave == sp.Apartado);
            res.Add(new RenglonDeHojas(TipoDeRenglon.Regreso, sp.Apartado, sp.Regreso, string.Empty,
                $"Regresa a la lista de {ap?.Titulo ?? sp.Apartado}.", false, false, false, Array.Empty<HojaDelRenglon>(), null));
            res.Add(new RenglonDeHojas(TipoDeRenglon.Pagina, sp.Clave, sp.Titulo, sp.Descripcion, sp.Descripcion,
                true, false, false, Array.Empty<HojaDelRenglon>(), null));

            foreach (var g in sp.Grupos)
            {
                res.Add(new RenglonDeHojas(TipoDeRenglon.Grupo, sp.Clave, g.Titulo, string.Empty, string.Empty,
                    true, false, false, Array.Empty<HojaDelRenglon>(), null));
                res.AddRange(g.Elementos.Select(e => Renglon(e, estado, memoria, Hojas)));
            }

            return res;
        }

        foreach (var ap in Apartados)
        {
            // «Otros libros» solo sale si hay alguno.
            if (ap.Elementos.Count == 0)
            {
                continue;
            }

            var abierto = estado.Abiertos.Contains(ap.Clave);
            var libros = ap.Elementos.Count(e => e.EsLibro) + ap.Elementos.Where(e => e.Subpagina is not null)
                .Sum(e => Subpagina(e.Subpagina)?.Elementos.Count(x => x.EsLibro) ?? 0);
            var pendientes = ap.Elementos.Count(e => e.Pendiente is not null);
            var enMemoria = ap.Elementos.Concat(ap.Elementos.Where(e => e.Subpagina is not null).SelectMany(e => Subpagina(e.Subpagina)?.Elementos ?? Enumerable.Empty<ElementoDeHojas>()))
                .Count(e => e.EsLibro && EstaEnMemoria(e, memoria));
            var cuenta = Cuenta(libros, pendientes, enMemoria);
            res.Add(new RenglonDeHojas(TipoDeRenglon.Apartado, ap.Clave, ap.Titulo, cuenta,
                ap.Descripcion + (abierto ? " · Pulsa para cerrarlo." : " · Pulsa para abrirlo."), abierto, enMemoria > 0, false,
                Array.Empty<HojaDelRenglon>(), null));

            if (abierto)
            {
                res.AddRange(ap.Elementos.Select(e => Renglon(e, estado, memoria, Hojas)));
            }
        }

        return res;
    }

    private static string Cuenta(int libros, int pendientes, int enMemoria)
    {
        var partes = new List<string> { libros == 1 ? "1 cálculo" : $"{libros} cálculos" };

        if (pendientes > 0)
        {
            partes.Add(pendientes == 1 ? "1 pendiente" : $"{pendientes} pendientes");
        }

        if (enMemoria > 0)
        {
            partes.Add($"{enMemoria} en la memoria");
        }

        return string.Join(" · ", partes);
    }

    private RenglonDeHojas Renglon(ElementoDeHojas e, EstadoDelPanel estado, EstadoDeLaMemoria memoria,
        Func<HojaCatalogo, IReadOnlyList<(string Nombre, bool Oculta)>?> hojasDelLibro)
    {
        var vacias = Array.Empty<HojaDelRenglon>();

        if (e.Pendiente is { } p)
        {
            return new RenglonDeHojas(TipoDeRenglon.Pendiente, e.Clave, e.Titulo, ApartadosDeHojas.TextoPendiente,
                $"{e.Descripcion}. Falta su libro de Excel: cuando subas a Plantillas/Hojas un libro con {p.Ejemplo} en el nombre, aparece aquí.",
                false, false, false, vacias, e);
        }

        if (e.Subpagina is not null)
        {
            var sp = Subpagina(e.Subpagina);
            var dentro = sp?.Elementos.Count(x => x.EsLibro && EstaEnMemoria(x, memoria)) ?? 0;
            return new RenglonDeHojas(TipoDeRenglon.Subpagina, e.Clave, e.Titulo,
                e.Descripcion + (dentro > 0 ? $" · {dentro} en la memoria" : string.Empty),
                (sp?.Descripcion ?? e.Descripcion) + " · Pulsa para verlas.", false, dentro > 0, false, vacias, e);
        }

        var entrada = e.Entrada!;
        var enLibro = memoria.De(entrada.Clave);
        var hojas = new List<HojaDelRenglon>();
        var delLibro = hojasDelLibro(entrada);
        var enMemoria = EstaEnMemoria(e, memoria, delLibro);

        if (e.Hojas is { } propias)
        {
            // Las del elemento, con su nombre exacto en el libro («PLACA GUSSET » lleva un espacio
            // al final): las que el libro ya no tenga no salen.
            foreach (var h in propias)
            {
                var nombre = delLibro?.FirstOrDefault(x => Igual(x.Nombre, h.Nombre)).Nombre ?? (delLibro is null ? h.Nombre : null);

                if (nombre is not null)
                {
                    hojas.Add(new HojaDelRenglon(nombre, enLibro.EnMemoria && enLibro.Hojas.Contains(nombre.Trim()), h.Ayuda));
                }
            }
        }
        else if (delLibro is not null)
        {
            // Las visibles del libro, y las ocultas que entran en la memoria (como antes); en un libro con tramos (el de sismo), las
            // de su tramo.
            hojas.AddRange(e.DelTramo(delLibro).Where(x => !x.Oculta || enLibro.Hojas.Contains(x.Nombre.Trim()))
                .Select(x => new HojaDelRenglon(x.Nombre, enLibro.Hojas.Contains(x.Nombre.Trim()), null)));
        }

        var cap = CatalogoMemoria.CapituloDe(entrada.Capitulo);
        var ayuda = e.Descripcion
                    + (entrada.Archivo.Length > 0 ? $" · Libro: {entrada.Archivo}" : string.Empty)
                    + (cap is null ? string.Empty : $" · En la memoria va en el capítulo {cap.Orden}. {cap.Titulo}.")
                    + (e.EsLibroNuevo ? " · Libro nuevo de Plantillas/Hojas: entra solo, al final de su capítulo." : string.Empty);
        return new RenglonDeHojas(TipoDeRenglon.Elemento, e.Clave, e.Titulo,
            e.Descripcion + (enMemoria ? " · en la memoria" : string.Empty), ayuda, false, enMemoria, estado.Elegido == e.Clave, hojas, e);
    }

    /// <summary>
    /// Si un elemento está en la memoria: el libro, y si el elemento tiene sus hojas (el de
    /// acero), alguna de ellas. Uno de un tramo (el libro de sismo), si alguna hoja de su tramo está
    /// en la memoria («delLibro»: las hojas del libro); sin ellas, solo el primer tramo cuenta (como
    /// antes, el libro entero).
    /// </summary>
    public static bool EstaEnMemoria(ElementoDeHojas e, EstadoDeLaMemoria memoria, IReadOnlyList<(string Nombre, bool Oculta)>? delLibro = null)
    {
        if (e.Entrada is not { } entrada)
        {
            return false;
        }

        var m = memoria.De(entrada.Clave);

        if (!m.EnMemoria)
        {
            return false;
        }

        if (e.Hojas is not null)
        {
            return e.Hojas.Any(h => m.Hojas.Contains(h.Nombre.Trim()));
        }

        if (e.Tramo is null)
        {
            return true;
        }

        return delLibro is null ? e.Tramo.Desde is null : e.DelTramo(delLibro).Any(h => m.Hojas.Contains(h.Nombre.Trim()));
    }

    internal static bool Igual(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Qué hay en cada apartado (en el orden en que se ven) y cómo entra un libro nuevo.
/// </summary>
public static class ApartadosDeHojas
{
    /// <summary>Lo que dice un pendiente debajo de su nombre.</summary>
    public const string TextoPendiente = "Falta su libro de Excel: cuando lo subas a Plantillas/Hojas aparece aquí.";

    /// <summary>El prefijo de la clave de un libro nuevo en la memoria: «libro:LOSACERO - NTC 2023.xlsx».</summary>
    public const string PrefijoLibro = "libro:";

    /// <summary>La subpágina de las conexiones de acero.</summary>
    public const string Conexiones = "conexiones";

    /// <summary>El apartado de los libros que no caben en ningún otro.</summary>
    public const string Otros = "otros";

    private const string Acero = "Conexiones de Acero.xlsm";

    private static PendienteDeLibro Pend(string tituloMemoria, params string[] opciones) =>
        new(opciones.Select(o => (IReadOnlyList<string>)o.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList(), tituloMemoria);

    private static ElementoDeHojas Libro(string clave, string titulo, string descripcion) =>
        new(clave, titulo, descripcion, CatalogoMemoria.Buscar(clave)
                                        ?? throw new InvalidOperationException($"La clave «{clave}» no está en el catálogo."));

    private static ElementoDeHojas DeAcero(string clave, string titulo, string descripcion, params HojaDeElemento[] hojas) =>
        new("acero:" + clave, titulo, descripcion, CatalogoMemoria.Buscar("acero")!, hojas);

    private static ElementoDeHojas Pendiente(string clave, string titulo, string descripcion, PendienteDeLibro p) =>
        new("pendiente:" + clave, titulo, descripcion, Pendiente: p);

    private static HojaDeElemento H(string nombre, string? ayuda = null) => new(nombre, ayuda);

    private static TramoDeHojas Tramo(string clave, string titulo) =>
        CatalogoMemoria.Buscar(clave)?.Tramos?.FirstOrDefault(t => t.Titulo == titulo)
        ?? throw new InvalidOperationException($"El libro «{clave}» no tiene el tramo «{titulo}».");

    /// <summary>
    /// El elemento que tenía el libro de cargas de antes (ronda 27). Ronda 28: ya no está en el panel (una sola sección de análisis de
    /// cargas); la clave se queda para quien la tenga guardada.
    /// </summary>
    public const string ClaveCargasAnterior = "cargas:anterior";

    /// <summary>El elemento del analisis sismico de las NTC 2023 (el mismo libro que «regularidad», desde ESPECTRO NTC 2023).</summary>
    public const string ClaveSismoNtc = "regularidad:ntc-2023";

    /// <summary>
    /// Las palabras de los apartados, para un libro nuevo que no llena ningún pendiente. Van en
    /// este orden porque un nombre puede traer palabras de dos: «LOSA DE CIMENTACION» es de
    /// cimentación (y no de sistema de piso), «VIGAS DE ACERO» de acero (y no de concreto) y
    /// «MUROS DE CONCRETO» de muros (y no de concreto). Una palabra vale también en plural
    /// («ZAPATAS», «CONEXIONES»). Sin acentos y en mayúsculas.
    /// </summary>
    private static readonly (string Apartado, string[] Palabras)[] PalabrasDeApartado =
    {
        ("cimentacion", new[] { "ZAPATA", "CIMENTACION", "CIMIENTO", "PILA", "PILOTE", "CONTRATRABE", "DADO" }),
        ("acero", new[] { "ACERO", "CONEXION", "SOLDADURA", "TORNILLO", "GUSSET", "CONTRAVENTEO", "ATIESADOR", "ARMADURA", "IR", "HSS", "PTR", "MONTEN" }),
        ("muros", new[] { "MURO", "MAMPOSTERIA", "CASTILLO", "CADENA", "DALA", "TABIQUE", "BLOCK" }),
        ("piso", new[] { "LOSA", "LOSACERO", "VIGUETA", "BOVEDILLA", "ALIGERADA", "NERVADA", "RETICULAR", "ENTREPISO", "AZOTEA", "ESCALERA" }),
        ("concreto", new[] { "TRABE", "VIGA", "COLUMNA", "MENSULA", "CONTENCION", "CONCRETO" }),
        ("analisis", new[] { "CARGA", "SISMO", "SISMICO", "VIENTO", "ESPECTRO", "MODO", "MODAL", "DINAMICO", "ANALISIS" }),
    };

    /// <summary>
    /// Los apartados y la subpágina de conexiones tal como se definen, sin libros nuevos. Las
    /// descripciones salen de cada libro (la hoja PORTADA del de acero dice qué revisa cada hoja).
    /// </summary>
    private static (List<ApartadoDeHojas> Apartados, List<SubpaginaDeHojas> Subpaginas) Definicion()
    {
        var analisis = new List<ElementoDeHojas>
        {
            // Ronda 28: «en el análisis de cargas solo debe ser una sección, no dos». Queda el libro de las NTC 2023; el de antes
            // (CatalogoMemoria.CargasAnterior, con sus Load Sets de ETABS) ya no sale en el panel, pero sigue en Plantillas/Hojas y una
            // memoria que lo trae lo abre desde este mismo renglón (la copia de su 1.3). Lo que hacía su «SINCRONIZAR CON ETABS» lo
            // hace el botón del mismo nombre en la hoja RESUMEN del libro nuevo (Macros/CadLinkCargas.bas).
            Libro("cargas", "Análisis de cargas (NTC 2023)", "Losas, muros, tinacos y equipos: capas, carga muerta, carga viva y resumen; «SINCRONIZAR CON ETABS» manda los Load Sets"),
            Libro(CatalogoMemoria.ClaveViento, "Viento (MDOC Viento, CFE 2020)", "Presiones de diseño por viento; se calcula en su pestaña"),
            // El libro de sismo trae los dos analisis (ronda 18: «separa el analisis sismico del MOC 2015 con el de la NTC 2023»): cada
            // uno con sus hojas (los tramos del catalogo), el de las NTC 2023 desde ESPECTRO NTC 2023. Es el mismo libro y la misma copia.
            Libro("regularidad", "Sismo dinámico (MDOC CFE 2015)", "Espectro, irregularidades, cortante basal, torsión y desplazamientos; espectros a ETABS o SAP2000")
                with { Tramo = Tramo("regularidad", CatalogoMemoria.TramoMoc2015) },
            Libro("regularidad", "Sismo dinámico (NTC 2023)", "Espectro, condiciones de irregularidad, V0 mínimo, torsión, segundo orden y tipos de estructura (NTC 2023)")
                with { Clave = ClaveSismoNtc, Tramo = Tramo("regularidad", CatalogoMemoria.TramoNtc2023) },
            Libro("modos", "Modos de vibrar", "Periodos y participación de masa de ETABS o SAP2000, con la animación de los modos"),
        };

        // La losa de escalera va aquí y no en concreto: el catálogo de la empresa la pone en el
        // capítulo 3, Sistema de piso, y el libro la diseña como losa en una dirección. Así está
        // donde también está en la memoria.
        //
        // Ronda 27: «compara esas 2 formas de calcular una losa en dos direcciones y quédate con la más completa». Queda una sola
        // «Losa maciza en dos direcciones»: el libro LOSA EN DOS DIRECCIONES - NTC 2023 (el del motor de CadLink.Diseno, con la
        // distribución entre tableros vecinos, las franjas de columna, cada lecho con su peralte, la hoja FLECHAS y «Leer de
        // ETABS» para diseñar todos los tableros del modelo). El de la empresa (LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO) sale
        // del panel pero sigue en el catálogo: las memorias que ya lo traen lo abren y lo imprimen como siempre
        // (docs/losas-desde-etabs.md, la comparación).
        var piso = new List<ElementoDeHojas>
        {
            Libro("losa-una-direccion", "Losa maciza en una dirección", "Franjas continuas con alternancia de la carga viva (NTC-Concreto 2023)"),
            Libro("losa-dos-direcciones", "Losa maciza en dos direcciones",
                "Tableros perimetralmente apoyados, tabla 3.4.2.1 (NTC-Concreto 2023); lee de ETABS o SAP2000 y diseña todos los tableros"),
            // La losa aligerada que faltaba: en las NTC (6.7.2.6) es la losa plana con casetones, y
            // este libro es esa, con sus nervaduras de 6.7.8, apoyada en columnas sin capitel. Otro
            // libro de losa aligerada (con capitel, sobre trabes) entra solo al final de este apartado.
            Libro("losa-nervada", "Losa aligerada (nervada en dos direcciones)",
                "Losa encasetonada sin capitel sobre columnas: nervaduras, zona maciza, punzonamiento y firme (NTC-Concreto 2023); lee de ETABS o SAP2000 y diseña todos los tableros"),
            Pendiente("vigueta-bovedilla", "Vigueta y bovedilla", "Sistema de piso de vigueta y bovedilla",
                Pend("DISEÑO DE LOSA DE VIGUETA Y BOVEDILLA", "VIGUETA", "BOVEDILLA")),
            Pendiente("losacero", "Losacero", "Losa de concreto sobre lámina de acero (sección compuesta)",
                Pend("DISEÑO DE LOSACERO", "LOSACERO", "LOSA ACERO", "STEEL DECK")),
            Libro("escalera", "Losa de escalera", "Escalera de rampa y escalera dentada, como losa en una dirección"),
        };

        var muros = new List<ElementoDeHojas>
        {
            Libro("muros", "Muros de carga (mampostería y concreto)",
                "Por nivel: cargas verticales, cortante sísmico, flexocompresión y antepechos de mampostería, y muros de concreto de ductilidad baja (Q = 2)"),
            Libro("muros-concreto", "Muros de concreto armado", "Flexocompresión, cortante y elementos de borde, con su diagrama de interacción (NTC-Concreto 2023)"),
            Libro("cadenas", "Cadenas y castillos", "Castillos, dalas y cadenas (NTC-Mampostería 2023); sus secciones pasan a «Secciones Concreto»"),
        };

        var concreto = new List<ElementoDeHojas>
        {
            Libro("trabes", "Trabes de concreto", "Flexión y cortante; lee y calcula todas las trabes de ETABS (NTC-Concreto 2023)"),
            Libro("trabes-ductiles", "Trabes dúctiles (Q = 3 y 4)", "Geometría, refuerzo, Mpr y cortante por capacidad (NTC-Concreto 2023, capítulos 7 y 8)"),
            Libro("columnas-concreto", "Columnas de concreto", "Flexocompresión biaxial, esbeltez, cortante y confinamiento, con su diagrama de interacción"),
            Pendiente("muros-contencion", "Muros de contención", "Muros de contención de concreto",
                Pend("DISEÑO DE MUROS DE CONTENCIÓN", "CONTENCION")),
            Pendiente("mensulas", "Ménsulas de trabes", "Ménsulas de concreto en trabes y columnas",
                Pend("DISEÑO DE MÉNSULAS", "MENSULA")),
        };

        // Casi todo lo de acero sale de un solo libro, «Conexiones de Acero.xlsm»: cada elemento abre
        // su hoja. Las descripciones y los globos de ayuda resumen lo que dice la hoja PORTADA
        // del libro. RESUMEN, ETABS, ACEROS, IMCA5 y PORTADA siguen en el selector de hojas. Las
        // vigas HSS son otro libro («VIGA HSS - NTC 2023.xlsm») y van junto a las vigas.
        var acero = new List<ElementoDeHojas>
        {
            DeAcero("vigas", "Vigas de acero",
                "Vigas IR: flexión con pandeo lateral, cortante y deflexiones; secundarias con sección compuesta; vibraciones; atiesadores",
                H("REVISION DE VIGAS", "Viga IR (W): clasificación de la sección, flexión con pandeo lateral por flexotorsión (7.3 y 7.4), cortante (8.2), deflexiones (15.4) y peso"),
                H("VIGAS SECUNDARIAS", "Vigas secundarias y terciarias simplemente apoyadas: etapa de construcción sin puntales (10.2.7), sección compuesta con conectores, cortante, deflexiones y reacción para la conexión"),
                H("VIBRACIONES", "Vibraciones verticales de entrepiso (15.5): frecuencia del tablero y aceleración por caminar y por actividades rítmicas"),
                H("ATIESADORES", "Atiesadores transversales intermedios por cortante y atiesadores de apoyo o bajo cargas concentradas")),
            Libro("viga-hss", "Vigas de acero HSS (OR)",
                "Vigas OR cuadradas o rectangulares: flexión en dos ejes con pandeo local y lateral, cortante, aplastamiento, deflexión e interacción; lee de ETABS lo más crítico"),
            Pendiente("columnas-acero", "Columnas de acero", "El libro de acero todavía no trae hoja de columnas",
                Pend("DISEÑO DE COLUMNAS DE ACERO", "COLUMNA ACERO")),
            DeAcero("placa-base", "Placa base", "Placa base de columna W o HSS: aplastamiento, espesor, anclas, llave de cortante y soldadura (capítulo 13)",
                H("PLACA BASE", "Compresión, flexocompresión o tensión con cortante: aplastamiento (13.3), espesor, anclas en tensión y cortante, llave de cortante, interacción y soldadura columna–placa")),
            DeAcero("contraventeos", "Contraventeos",
                "Diagonal sencilla, en X, en V y V invertida o K, y excéntrico en V invertida (marcos 1 a 3)",
                H("CONTRAVENTEO", "Diagonales de marcos contraventeados concéntricos: esbeltez, ancho/grueso, tensión, compresión, área neta efectiva y fuerzas para la placa gusset"),
                H("CONTRAVENTEO X", "Contraventeo concéntrico en X de ductilidad baja (Q = 2), en un entrepiso o en dos niveles"),
                H("CONTRAVENTEO V-K", "Contraventeos en V y V invertida (Q = 3, Q = 2 o sin sismo) con la viga por carga desbalanceada; en K solo sin sismo"),
                H("CONTRAVENTEO EXCENTRICO 1", "Marco 1 con contraventeo excéntrico en V invertida (16.3.1): eslabón, rotación, atiesadores, diagonal y viga fuera del eslabón"),
                H("CONTRAVENTEO EXCENTRICO 2", "Marco 2 con contraventeo excéntrico en V invertida (16.3.1)"),
                H("CONTRAVENTEO EXCENTRICO 3", "Marco 3 con contraventeo excéntrico en V invertida (16.3.1)")),
            new("acero:conexiones", "Conexiones", "A momento, a cortante y placas gusset de contraventeos", Subpagina: Conexiones),
        };

        var cimentacion = new List<ElementoDeHojas>
        {
            Libro("zapata-corrida", "Zapata corrida", "Zapata central y de lindero"),
            Libro("zapata-aislada", "Zapata aislada", "Central, de lindero o de esquina, con todas sus combinaciones"),
            Libro("zapata-combinada", "Zapata combinada", "Dos columnas en una zapata rígida: presiones, cortante, momento y punzonamiento"),
            Libro("cimiento-piedra", "Cimiento de piedra", "Cimiento corrido de piedra braza, central o de lindero (NTC-Mampostería 2023)"),
            Libro("losa-cimentacion", "Losa de cimentación", "Presiones, volteo y armado de la losa de cimentación"),
            Pendiente("pilas-pilotes", "Pilas y pilotes", "Cimentación profunda con pilas o pilotes",
                Pend("DISEÑO DE PILAS Y PILOTES", "PILA", "PILOTE")),
        };

        var conexiones = new SubpaginaDeHojas(Conexiones, "CONEXIONES",
            "Las conexiones del libro «Conexiones de Acero» (NTC-Acero 2023): cada una abre su hoja", "acero", "◄ Acero",
            new[]
            {
                new GrupoDeHojas("A MOMENTO", new[]
                {
                    DeAcero("union-viga-columna", "Viga–columna con placas en los patines",
                        "Viga IR a columna IR: placas atornilladas (precalificada, 11.9.9.6) o soldadas, placa de corte, zona del panel y columna fuerte–viga débil",
                        H("UNION VIGA-COLUMNA")),
                    DeAcero("rbs", "Viga de sección reducida (RBS)", "Precalificada (11.9.9.4): patines recortados en arco y soldados a la columna",
                        H("CONEXION RBS")),
                    DeAcero("placa-extremo", "Placa de extremo 4E, 4ES y 8ES", "Precalificada (11.9.9.5): placa de extremo extendida atornillada al patín de la columna",
                        H("CONEXION PLACA EXTREMO")),
                    DeAcero("patines-soldados", "Patines y alma soldados (WUF-W)", "Precalificada (11.9.9.7): patines y alma de la viga soldados al patín de la columna",
                        H("CONEXION PATINES SOLDADOS")),
                    DeAcero("diafragmas", "Viga IR a columna OR con diafragmas", "Precalificada (11.9.9.8): diafragmas interiores, atravesados o exteriores",
                        H("CONEXION DIAFRAGMAS")),
                    DeAcero("viga-viga", "Viga–viga soldada a momento", "Viga IR a viga IR: empalme, continuidad sobre una trabe (con placa) o cruce (solo soldadura)",
                        H("MOMENTO VIGA-VIGA SOLDADA")),
                }),
                new GrupoDeHojas("A CORTANTE", new[]
                {
                    DeAcero("cortante", "Viga secundaria a viga primaria (placa simple)",
                        "Conexión simple (11.1.1): placa soldada a la viga que soporta y atornillada a la soportada, con despatinado opcional",
                        H("CONEXION CORTANTE")),
                }),
                new GrupoDeHojas("PLACAS GUSSET DE CONTRAVENTEOS", new[]
                {
                    DeAcero("gusset", "Placa gusset de la diagonal",
                        "Whitmore, tensión, bloque de cortante, pandeo, detalle 2t y soldaduras o tornillos; cuatro hojas iguales, una por placa, con las fuerzas de CONTRAVENTEO",
                        H("PLACA GUSSET", "La placa de la diagonal de la hoja CONTRAVENTEO"),
                        H("PLACA GUSSET 1", "Otra placa (la hoja también toma sus fuerzas de CONTRAVENTEO)"),
                        H("PLACA GUSSET 2", "Otra placa (la hoja también toma sus fuerzas de CONTRAVENTEO)"),
                        H("PLACA GUSSET 3", "Otra placa (la hoja también toma sus fuerzas de CONTRAVENTEO)")),
                }),
            });

        var apartados = new List<ApartadoDeHojas>
        {
            new("analisis", "ANÁLISIS DE LA ESTRUCTURA", "Cargas, viento, sismo y modos de vibrar", "analisis", Palabras("analisis"), analisis),
            new("piso", "SISTEMA DE PISO", "Losas de entrepiso y azotea, y la losa de escalera", "piso", Palabras("piso"), piso),
            new("muros", "MUROS ESTRUCTURALES", "Muros de carga de mampostería y de concreto, castillos y cadenas", "elementos", Palabras("muros"), muros),
            new("concreto", "CONCRETO", "Trabes, columnas, muros de contención y ménsulas", "elementos", Palabras("concreto"), concreto),
            new("acero", "ACERO", "Todo lo de acero (NTC-Acero 2023): el libro «Conexiones de Acero» y las vigas HSS", "elementos", Palabras("acero"), acero),
            new("cimentacion", "CIMENTACIÓN", "Zapatas, cimientos, losa de cimentación, pilas y pilotes", "cimentacion", Palabras("cimentacion"), cimentacion),
            new(Otros, "OTROS LIBROS", "Libros de Plantillas/Hojas que no entran en ningún apartado", "elementos", Array.Empty<string>(), new List<ElementoDeHojas>()),
        };

        return (apartados, new List<SubpaginaDeHojas> { conexiones });

        static IReadOnlyList<string> Palabras(string apartado) => PalabrasDeApartado.First(p => p.Apartado == apartado).Palabras;
    }

    /// <summary>Los apartados como se definen, sin libros nuevos (los del catálogo y los pendientes).</summary>
    public static PanelDeHojas Armar() => Armar(Array.Empty<string>());

    /// <summary>
    /// Los apartados con los libros de la carpeta Plantillas/Hojas («archivos»: nombres o rutas).
    /// Un .xlsx o .xlsm que no está en el catálogo entra solo: en el lugar del pendiente que dice
    /// su nombre (el primero, por orden alfabético; los demás, justo después), si no al final del
    /// apartado que dicen sus palabras, y si no en «Otros libros». Los archivos temporales de
    /// Excel («~$...») no cuentan.
    /// </summary>
    public static PanelDeHojas Armar(IEnumerable<string> archivos)
    {
        var (apartados, subpaginas) = Definicion();

        // Dónde va cada libro se decide con los apartados como se definen: si dos libros llenan el
        // mismo pendiente, el segundo tiene que saber cuál era aunque el primero ya lo haya llenado.
        var definicion = Definicion().Apartados;
        var nuevos = new List<LibroNuevo>();
        // Los de antes que siguen en Plantillas/Hojas (el libro de cargas con sus Load Sets, ronda 27) tampoco son nuevos: tienen su elemento.
        var catalogo = CatalogoMemoria.Hojas.Concat(CatalogoMemoria.Anteriores).Where(h => h.Archivo.Length > 0).Select(h => h.Archivo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var archivo in archivos.Select(Path.GetFileName).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(a => a, StringComparer.OrdinalIgnoreCase))
        {
            if (!EsLibroDeExcel(archivo) || catalogo.Contains(archivo))
            {
                continue;
            }

            var (apartado, pendiente) = Lugar(archivo, definicion);
            var ap = apartados.First(a => a.Clave == apartado);
            var lista = (List<ElementoDeHojas>)ap.Elementos;
            var nombre = NombreDeArchivo(archivo);
            var i = pendiente is null ? -1 : lista.FindIndex(e => e.Clave == pendiente);
            var p = i >= 0 ? lista[i] : null;
            var entrada = new HojaCatalogo(PrefijoLibro + archivo, archivo, ap.Capitulo,
                p?.Pendiente?.TituloMemoria ?? nombre.ToUpperInvariant(),
                p?.Descripcion ?? "Libro de Excel de Plantillas/Hojas", null, string.Empty);
            var elemento = new ElementoDeHojas(entrada.Clave, p?.Titulo ?? nombre,
                (p is null ? string.Empty : p.Descripcion + " · ") + "Libro nuevo: " + archivo, entrada, EsLibroNuevo: true);

            if (p is not null)
            {
                lista[i] = elemento;
            }
            else if (pendiente is not null && nuevos.LastOrDefault(n => n.Pendiente == pendiente) is { } antes)
            {
                // Un segundo libro del mismo pendiente: justo después del primero.
                lista.Insert(lista.FindIndex(e => e.Clave == antes.Entrada.Clave) + 1, elemento);
            }
            else
            {
                lista.Add(elemento);
            }

            nuevos.Add(new LibroNuevo(archivo, apartado, pendiente, entrada));
        }

        return new PanelDeHojas(apartados, subpaginas, nuevos);
    }

    /// <summary>Un libro de Excel de la carpeta: .xlsx o .xlsm, que no es el temporal que deja Excel al abrirlo («~$...»).</summary>
    public static bool EsLibroDeExcel(string archivo)
    {
        var ext = Path.GetExtension(archivo);
        return !archivo.StartsWith("~$", StringComparison.Ordinal) && !archivo.StartsWith('.')
               && (ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) || ext.Equals(".xlsm", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Dónde va un libro nuevo, por las palabras de su nombre: el apartado y el pendiente que llena
    /// (o null). Primero los pendientes, que son más precisos («MUROS DE CONTENCION» llena el de
    /// muros de contención, en concreto, y no va a muros), luego las palabras de los apartados.
    /// </summary>
    public static (string Apartado, string? Pendiente) Lugar(string archivo) => Lugar(archivo, Definicion().Apartados);

    private static (string Apartado, string? Pendiente) Lugar(string archivo, IReadOnlyList<ApartadoDeHojas> apartados)
    {
        var palabras = Palabras(Path.GetFileNameWithoutExtension(archivo));

        foreach (var ap in apartados)
        {
            foreach (var e in ap.Elementos)
            {
                if (e.Pendiente is { } p && p.Palabras.Any(juego => juego.All(x => Tiene(palabras, x))))
                {
                    return (ap.Clave, e.Clave);
                }
            }
        }

        foreach (var (apartado, lista) in PalabrasDeApartado)
        {
            if (lista.Any(x => Tiene(palabras, x)))
            {
                return (apartado, null);
            }
        }

        return (Otros, null);
    }

    /// <summary>Las palabras de un nombre: en mayúsculas, sin acentos y sin signos («LOSA_MACIZA-2» da LOSA, MACIZA, 2).</summary>
    public static IReadOnlyList<string> Palabras(string texto)
    {
        var sb = new StringBuilder(texto.Length);

        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ');
        }

        return sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>La palabra está tal cual o en plural («PILA» en «PILAS», «CONEXION» en «CONEXIONES»; no en «PILASTRA»).</summary>
    private static bool Tiene(IReadOnlyList<string> palabras, string palabra) =>
        palabras.Any(p => p == palabra || p == palabra + "S" || p == palabra + "ES");

    /// <summary>El nombre que se ve de un libro nuevo: el de su archivo sin la extensión y sin guiones bajos.</summary>
    public static string NombreDeArchivo(string archivo) =>
        string.Join(' ', Path.GetFileNameWithoutExtension(archivo).Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
