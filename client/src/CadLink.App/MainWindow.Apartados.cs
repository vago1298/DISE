using System.Windows;
using System.Windows.Controls;
using CadLink.Memorias.Proyecto;

namespace CadLink.App;

/// <summary>Un renglón del panel de la pestaña «Hojas de cálculo», listo para pintarse.</summary>
/// <remarks>
/// Lo que dice cada renglón (título, detalle, globo, verde de la memoria, elegido, las hojas)
/// sale de <see cref="PanelDeHojas.Renglones"/> en CadLink.Memorias, donde se prueba; aquí solo
/// se pasa a lo que pide la plantilla de MainWindow.xaml (visibilidades, márgenes, brocha).
/// </remarks>
public sealed class RenglonHojasVista
{
    /// <summary>Verde claro de lo que está en la memoria; con transparencia para que se lea también con el tema oscuro.</summary>
    public static readonly System.Windows.Media.Brush VerdeMemoria = Congelado(System.Windows.Media.Color.FromArgb(0x70, 0x9C, 0xD6, 0x8F));

    /// <summary>Sin fondo (el mismo color que Brushes.Transparent): deja ver el resalte del renglón.</summary>
    public static readonly System.Windows.Media.Brush SinFondo = Congelado(System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF));

    private static System.Windows.Media.Brush Congelado(System.Windows.Media.Color c)
    {
        var b = new System.Windows.Media.SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public RenglonHojasVista(RenglonDeHojas renglon)
    {
        Renglon = renglon;
        Hojas = renglon.Hojas.Select(h => new HojaDelLibroVista(this, h.Nombre, h.EnMemoria, h.Ayuda)).ToList();
    }

    public RenglonDeHojas Renglon { get; }

    public TipoDeRenglon Tipo => Renglon.Tipo;
    public string Titulo => Renglon.Titulo;
    public string Detalle => Renglon.Detalle;
    public string Ayuda => Renglon.Ayuda;
    public bool Elegido => Renglon.Elegido;

    /// <summary>En verde: un elemento (o la puerta de una subpágina) con algo en la memoria. El encabezado no se pinta.</summary>
    public bool EnMemoria => Renglon.EnMemoria && Tipo != TipoDeRenglon.Apartado;

    public bool EsApartado => Tipo == TipoDeRenglon.Apartado;
    public bool EsPendiente => Tipo == TipoDeRenglon.Pendiente;
    public bool EsRegreso => Tipo == TipoDeRenglon.Regreso;
    public System.Windows.Media.Brush Fondo => EnMemoria ? VerdeMemoria : SinFondo;

    /// <summary>Lo que se pulsa es un botón; el título de la subpágina y los de sus grupos, no.</summary>
    public Visibility VerBoton => Tipo is TipoDeRenglon.Pagina or TipoDeRenglon.Grupo ? Visibility.Collapsed : Visibility.Visible;
    public Visibility VerPagina => Tipo == TipoDeRenglon.Pagina ? Visibility.Visible : Visibility.Collapsed;
    public Visibility VerGrupo => Tipo == TipoDeRenglon.Grupo ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// La flecha del encabezado: ► cerrado, ▼ abierto. Son de los caracteres que trae Segoe UI
    /// (como «▲ Subir» de la memoria); los triángulos chicos (▸ ▾) no.
    /// </summary>
    public string Marca => Renglon.Abierto ? "▼" : "►";
    public Visibility VerMarca => EsApartado ? Visibility.Visible : Visibility.Collapsed;
    public Visibility VerFlecha => Tipo == TipoDeRenglon.Subpagina ? Visibility.Visible : Visibility.Collapsed;
    public Visibility VerDetalle => Detalle.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Los elementos van un poco adentro, debajo de su encabezado.</summary>
    public Thickness Sangria => Tipo is TipoDeRenglon.Elemento or TipoDeRenglon.Pendiente or TipoDeRenglon.Subpagina
        ? new Thickness(8, 1, 0, 1)
        : EsApartado ? new Thickness(0, 4, 0, 1) : new Thickness(0, 1, 0, 1);

    /// <summary>El detalle del encabezado, alineado con su título (después de la flecha).</summary>
    public Thickness SangriaDetalle => EsApartado ? new Thickness(14, 0, 0, 0) : new Thickness(0);

    /// <summary>Las hojas (pestañas) del elemento, como botones chicos.</summary>
    public IReadOnlyList<HojaDelLibroVista> Hojas { get; }
    public Visibility HojasVisibles => Renglon.VerHojas ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>Una hoja (pestaña) de un elemento en el panel; en verde si entra en la memoria.</summary>
public sealed record HojaDelLibroVista(RenglonHojasVista Renglon, string Nombre, bool EnMemoria, string? Explicacion)
{
    public System.Windows.Media.Brush Fondo => EnMemoria ? RenglonHojasVista.VerdeMemoria : RenglonHojasVista.SinFondo;

    public string Ayuda => (Explicacion is null ? string.Empty : Explicacion + ". ")
                           + (EnMemoria ? "Esta hoja está en la memoria de cálculo. Pulsa para verla." : "Pulsa para ver esta hoja.");
}

/// <summary>
/// El panel de la pestaña «Hojas de cálculo»: los apartados (análisis, sistema de piso, muros
/// estructurales, concreto, acero, cimentación) con sus cálculos, y la subpágina de las conexiones
/// de acero. Qué hay en cada apartado, cómo entra un libro nuevo de Plantillas/Hojas y qué está en
/// la memoria lo decide CadLink.Memorias (Proyecto/Apartados.cs); aquí se pinta y se atienden los
/// clics.
/// </summary>
/// <remarks>
/// Es un acordeón: cada apartado se abre o se cierra con su encabezado, y pueden estar abiertos
/// varios a la vez. Se eligió así y no con una página por apartado porque se ven todos los
/// apartados de un vistazo y los abiertos se quedan como se dejaron. La subpágina de conexiones sí
/// es otra página en el mismo panel, con «◄ Acero» para regresar, como pidió el usuario. Los
/// renglones son botones (no una lista con selección): así un encabezado, un pendiente o «◄ Acero»
/// no se quedan «seleccionados», y volver a pulsar el elemento elegido lo vuelve a abrir.
/// </remarks>
public partial class MainWindow
{
    private PanelDeHojas _panelHojas = ApartadosDeHojas.Armar();
    private readonly EstadoDelPanel _estadoPanel = new();

    private static string CarpetaHojasPlantillas => Path.Combine(CarpetaPlantillas, "Hojas");

    /// <summary>Vuelve a armar el panel con los libros que hay hoy en Plantillas/Hojas (los nuevos entran solos).</summary>
    private void ArmarPanelDeHojas()
    {
        try
        {
            _panelHojas = ApartadosDeHojas.Armar(Directory.Exists(CarpetaHojasPlantillas)
                ? Directory.GetFiles(CarpetaHojasPlantillas)
                : Array.Empty<string>());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin poder leer la carpeta se quedan los apartados de siempre.
            _panelHojas = ApartadosDeHojas.Armar();
        }
    }

    /// <summary>
    /// Los libros nuevos de Plantillas/Hojas también se pueden agregar desde «Agregar hoja» de la
    /// memoria, con su entrada hecha al vuelo (van al final de su capítulo).
    /// </summary>
    private void AgregarLibrosNuevosAlCatalogoDeLaMemoria()
    {
        foreach (var l in _panelHojas.LibrosNuevos)
        {
            var cap = CatalogoMemoria.CapituloDe(l.Entrada.Capitulo);
            MemoriaCatalogoCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{l.Entrada.Titulo}  (cap. {cap?.Orden}, libro nuevo)",
                ToolTip = $"{l.Entrada.Descripcion}\n{l.Archivo}",
                Tag = l.Entrada,
            });
        }
    }

    /// <summary>Pinta los renglones del panel con lo que está en la memoria abierta.</summary>
    private void PintarPanelDeHojas()
    {
        var memoria = new EstadoDeLaMemoria(_memoria);
        var renglones = _panelHojas.Renglones(_estadoPanel, memoria, h => HojasDelLibro(h, memoria));
        HojasApartadosList.ItemsSource = renglones.Select(r => new RenglonHojasVista(r)).ToList();
    }

    /// <summary>
    /// Las hojas del libro de una entrada: de la copia de la memoria si ya está en ella; si no, de
    /// la hoja de la empresa. Null si no se pudo leer.
    /// </summary>
    private IReadOnlyList<(string Nombre, bool Oculta)>? HojasDelLibro(HojaCatalogo h, EstadoDeLaMemoria memoria)
    {
        var ruta = memoria.De(h.Clave).EnMemoria && CopiaDeTrabajo(h) is { } copia ? copia : Path.Combine(CarpetaHojasPlantillas, h.Archivo);
        return File.Exists(ruta) && _armadorHojas.Libro(ruta, out _) is { } libro
            ? libro.Hojas.Select(x => (x.Nombre, x.Oculta || CatalogoMemoria.OcultaEnCadLink(h, x.Nombre))).ToList()
            : null;
    }

    /// <summary>Un renglón pulsado: abre o cierra el apartado, entra o sale de la subpágina, o abre el cálculo.</summary>
    private void OnRenglonDeHojasPulsado(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not RenglonHojasVista v)
        {
            return;
        }

        var r = v.Renglon;

        switch (r.Tipo)
        {
            case TipoDeRenglon.Apartado:
                _estadoPanel.Alternar(r.Clave);
                PintarPanelDeHojas();
                return;

            case TipoDeRenglon.Subpagina:
                _estadoPanel.Pagina = r.Elemento?.Subpagina;
                PintarPanelDeHojas();
                HojasApartadosScroll.ScrollToTop();
                return;

            case TipoDeRenglon.Regreso:
                _estadoPanel.Pagina = null;
                _estadoPanel.Abiertos.Add(r.Clave);
                PintarPanelDeHojas();
                return;

            case TipoDeRenglon.Pendiente:
                HojaEstadoText.Text = $"«{r.Titulo}»: {r.Ayuda}";
                return;

            case TipoDeRenglon.Elemento when r.Elemento is { } el:
                ElegirElemento(el, el.PrimeraHoja);
                return;
        }
    }

    /// <summary>Una hoja de un elemento, pulsada en el panel: se abre su libro en esa hoja.</summary>
    private void OnHojaDelLibroPulsada(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not HojaDelLibroVista h || h.Renglon.Renglon.Elemento is not { } el)
        {
            return;
        }

        e.Handled = true;

        // Si ese libro ya está abierto (otra parte del de acero, u otra hoja del mismo), solo se
        // cambia de hoja: no se vuelve a leer el libro. Abierto desde la memoria («Editar en
        // CadLink», _hojaFija) se abre el del panel, como al elegirlo.
        if (_hojaFija is null && _hojaEntrada is not null && _hojaEntrada.Clave == el.Entrada?.Clave
            && HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == h.Nombre) is { } item)
        {
            if (_estadoPanel.Elegido != el.Clave)
            {
                _estadoPanel.Elegido = el.Clave;
                PintarPanelDeHojas();
            }

            _hojaPreferida = h.Nombre;
            HojaPestanaCombo.SelectedItem = item;
            return;
        }

        ElegirElemento(el, h.Nombre);
    }

    /// <summary>
    /// Abre el libro de un elemento, como antes al elegirlo en la lista, y va a su hoja: «hoja», o
    /// la de siempre del libro si es null. El viento lleva a su pestaña.
    /// </summary>
    private void ElegirElemento(ElementoDeHojas el, string? hoja)
    {
        if (el.Entrada is not { } entrada)
        {
            return;
        }

        if (entrada.Clave == CatalogoMemoria.ClaveViento)
        {
            Sheets.SelectedItem = VientoTab;
            return;
        }

        _estadoPanel.Elegido = el.Clave;
        PintarPanelDeHojas();

        _hojaEntrada = entrada;
        _hojaFija = null;
        _hojaPreferida = hoja;
        _hojaRuta = CopiaDeTrabajo(entrada);
        LlenarPestanasDeHoja();
    }

    /// <summary>
    /// Otra hoja del mismo libro, elegida en el selector o en la lista de la app: si es de otro
    /// elemento del libro (el de acero tiene uno por hoja), el panel marca ese.
    /// </summary>
    private void SeguirHojaEnElPanel(string hoja)
    {
        if (_hojaFija is not null || _hojaEntrada is null)
        {
            return;
        }

        var clave = _hojaEntrada.Clave;
        var el = _panelHojas.Elementos.FirstOrDefault(x => x.Entrada?.Clave == clave
                                                            && x.Hojas?.Any(h => string.Equals(h.Nombre.Trim(), hoja.Trim(), StringComparison.OrdinalIgnoreCase)) == true);

        // El libro de sismo: una hoja de las NTC 2023 es del elemento de las NTC 2023, una del MDOC del de MOC 2015 (sus tramos).
        if (el is null && _hojaEntrada.Tramos is not null)
        {
            el = _panelHojas.ElementoDe(clave, hoja, HojaPestanaCombo.Items.Cast<ComboBoxItem>().Select(i => (string)i.Tag).ToList());
        }

        if (el is null || el.Clave == _estadoPanel.Elegido)
        {
            return;
        }

        _estadoPanel.Elegido = el.Clave;
        PintarPanelDeHojas();
    }

    /// <summary>
    /// «Editar en CadLink» desde la memoria: se marca en el panel el elemento de ese libro (y de su
    /// hoja, en el de acero) y se abre su apartado o la subpágina donde está.
    /// </summary>
    private void MarcarEnElPanel(string? clave, string? hoja)
    {
        // En un libro con tramos (el de sismo) se necesita el orden de sus hojas para saber de cual es la hoja.
        var delLibro = hoja is not null && _panelHojas.Entrada(clave) is { Tramos: not null } conTramos
            ? HojasDelLibro(conTramos, new EstadoDeLaMemoria(_memoria))?.Select(x => x.Nombre).ToList()
            : null;
        var el = _panelHojas.ElementoDe(clave, hoja, delLibro);
        _estadoPanel.Elegido = el?.Clave;

        if (el is not null)
        {
            var (apartado, subpagina) = _panelHojas.DondeEsta(el);

            if (apartado is not null)
            {
                _estadoPanel.Abiertos.Add(apartado);
            }

            _estadoPanel.Pagina = subpagina;
        }

        PintarPanelDeHojas();
    }
}
