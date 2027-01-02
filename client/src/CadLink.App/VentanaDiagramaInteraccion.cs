using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Graficos;
using CadLink.Diseno.Integracion;
using CadLink.Etabs;
using Microsoft.Win32;

namespace CadLink.App;

// ============================================================================
//  EL DIAGRAMA DE INTERACCIÓN 3D DE UNA COLUMNA O DE UN MURO DE CONCRETO ARMADO
//
//  La superficie ϕPn–ϕMnx–ϕMny de la sección con las NTC-Concreto 2023 (FR por punto de la tabla
//  3.8.2.2 y el tope de compresión de 5.3.2), los puntos de demanda de cada combinación con su
//  relación D/C y, al lado, el contorno Mx–My a la Pu de la combinación elegida. Es el panel
//  «InteraccionBiaxial» de STRUCTURAL DESIGN, que el usuario pidió dentro de CadLink: para las
//  columnas de las tablas de secciones y para los muros de concreto armado (allá se llaman
//  «placas»; aquí no).
//
//  POR QUÉ ESTA VENTANA CASI NO CALCULA NADA. Todo lo que no es pintar vive en el motor,
//  CadLink.Diseno.Graficos, que es net8.0 y se prueba en cualquier máquina (tools/prueba-diseno):
//  la malla, la cámara, la proyección, el orden de pintado, los colores, el contorno y hasta la
//  posición de cada texto. El motor entrega una «escena» de polígonos, líneas, círculos y textos
//  en píxeles, y aquí solo se pintan, en el orden en que llegan. Así lo que no se puede probar sin
//  Windows (WPF) se reduce a un recorrido de una lista, y la parte con cuentas sí está probada.
//
//  POR QUÉ NO VIEWPORT3D. La App ya lo explica en VistaModelo: WPF 3D no tiene líneas (las aristas
//  de la malla y los ejes), no ordena las caras translúcidas y su grosor de línea cambiaría con la
//  distancia. Con la proyección hecha a mano el dibujo es el mismo en la pantalla, en el PNG y en
//  el SVG, porque los tres salen de la misma escena.
//
//  DE DÓNDE SALEN LAS DEMANDAS. Se pegan o se escriben (Nombre, P, Mx, My en t y t·m, P positiva
//  en compresión), o se leen de ETABS: las columnas elegidas, en sus dos extremos, o los piers de
//  los muros, arriba y abajo, con las combinaciones elegidas (DemandasDelDiagrama, con la misma
//  convención que el diseño: Pu = −P, Mx = −M2, My = M3).
//
//  Adaptado de desktop_app/src/components/views/graficosComunes.tsx (SuperficieInteraccion,
//  InteraccionBiaxial y ContornoCombinacionSvg) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>
/// De dónde sale la sección del diagrama: una fila de las tablas de secciones de concreto (con la
/// sección ya armada a partir de sus varillas) o un muro de concreto armado que se captura en la
/// ventana.
/// </summary>
public sealed class OrigenDelDiagrama
{
    /// <summary>«C-1 · COLUMNA 40 × 60 cm».</summary>
    public string Titulo { get; init; } = "Muro de concreto armado";

    /// <summary>Lo que se dice bajo el título: el armado como lo da la tabla.</summary>
    public string Descripcion { get; init; } = string.Empty;

    /// <summary>
    /// Arma la sección con el f'c y el fy que estén en la ventana, kg/cm². Null en un muro de
    /// concreto armado: ese lo arma el formulario de la ventana.
    /// </summary>
    /// <remarks>
    /// Es una función y no una sección porque f'c y fy se pueden cambiar en la ventana sin volver a
    /// la tabla: las varillas y la forma son las de la fila, los materiales los que se escriban.
    /// </remarks>
    public Func<double, double, SeccionArmada>? Seccion { get; init; }

    /// <summary>f'c de la fila, kg/cm².</summary>
    public double Fc { get; init; } = 250;

    /// <summary>fy, kg/cm². Las tablas de CadLink no lo guardan: 4 200 si no se cambia aquí.</summary>
    public double Fy { get; init; } = 4200;

    /// <summary>¿Es un muro de concreto armado (sin fila de tabla)?</summary>
    public bool EsMuro => Seccion is null;

    /// <summary>
    /// La base de la fila, cm: en x de la sección, sobre el eje local 2 de ETABS (la misma regla de
    /// EtabsReader y de EnsambleDeColumnas: la «Base» de CadLink es t3). El diámetro si es circular.
    /// Con ella y la altura se proponen, al leer de ETABS, las columnas de la misma sección.
    /// </summary>
    public double BaseCm { get; init; }

    /// <summary>La altura de la fila, cm (t2 de ETABS). El diámetro si es circular.</summary>
    public double AlturaCm { get; init; }

    /// <summary>Sección circular.</summary>
    public bool Circular { get; init; }
}

/// <summary>La ventana del diagrama de interacción 3D.</summary>
public sealed class VentanaDiagramaInteraccion : Window
{
    /// <summary>Meridianos de la superficie: cada 10°. Con 72 la forma casi no cambia y tarda el doble.</summary>
    private const int Meridianos = 36;

    /// <summary>Puntos de cada meridiano en la malla.</summary>
    private const int PuntosPorMeridiano = 32;

    private const string AyudaDelRaton =
        "Arrastra con el botón izquierdo para girar, con el derecho o la rueda apretada para mover, rueda para acercar, " +
        "doble clic para la vista inicial. Un clic en un punto lo elige.";

    private static readonly int[] VarillasDeMuro = { 3, 4, 5, 6, 8, 10, 12 };

    private readonly OrigenDelDiagrama _origen;
    private readonly string _producto;
    private readonly VistaDelDiagrama3D _vista = new();
    private readonly LienzoDeEscena _lienzo3D = new();
    private readonly LienzoDeEscena _lienzoContorno = new();
    private readonly Grid _areaDeDibujo = new();
    private readonly TextBlock _titulo = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _descripcion = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private readonly TextBlock _resumen = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _avisos = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _bajoElCursor = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 4, 6, 4), Text = AyudaDelRaton };
    private readonly TextBlock _relacion = new() { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly ComboBox _selector = new() { MinWidth = 120 };
    private readonly TextBox _demandas = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        TextWrapping = TextWrapping.NoWrap,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        FontFamily = new FontFamily("Consolas"),
        Height = 170
    };

    private readonly TextBox _fc = new();
    private readonly TextBox _fy = new();
    private readonly CheckBox _aristas = new() { Content = "Aristas de la malla", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
    private readonly ComboBox _resistencia = new();

    // El formulario del muro de concreto armado.
    private readonly ComboBox _forma = new();
    private readonly TextBox _largo = new() { Text = "300" };
    private readonly TextBox _espesor = new() { Text = "20" };
    private readonly TextBox _largoPatin = new() { Text = "200" };
    private readonly TextBox _espesorPatin = new() { Text = "20" };
    private readonly ComboBox _varillaVertical = new();
    private readonly TextBox _separacion = new() { Text = "20" };
    private readonly ComboBox _capas = new();
    private readonly CheckBox _conBordes = new() { Content = "Con elementos de borde", Margin = new Thickness(0, 6, 0, 2) };
    private readonly TextBox _longitudBorde = new() { Text = "40" };
    private readonly ComboBox _varillaBorde = new();
    private readonly TextBox _barrasAlLargo = new() { Text = "3" };
    private readonly TextBox _barrasEnElEspesor = new() { Text = "2" };
    private readonly TextBox _recubrimiento = new() { Text = "3" };
    private readonly TextBlock _rotuloLargo = new();
    private readonly TextBlock _rotuloEspesor = new();
    private readonly TextBlock _rotuloLargoPatin = new();
    private readonly TextBlock _rotuloEspesorPatin = new();

    private DiagramaDeInteraccion3D? _diagrama;
    private int? _resaltada;
    private bool _llenandoSelector;

    // El arrastre: dónde estaba el ratón la última vez, dónde empezó y con qué botón.
    private Point? _ultimo;
    private Point _inicio;
    private MouseButton? _boton;
    private bool _seMovio;

    /// <summary>Abre el diagrama de esa sección.</summary>
    /// <param name="origen">La fila de la tabla o un muro de concreto armado.</param>
    /// <param name="oscuro">El tema de la App (el dibujo se pinta con la tinta de ese tema).</param>
    /// <param name="producto">El nombre del programa, para los cuadros de mensaje.</param>
    public VentanaDiagramaInteraccion(OrigenDelDiagrama origen, bool oscuro, string producto)
    {
        _origen = origen ?? throw new ArgumentNullException(nameof(origen));
        _producto = producto;
        _vista.Oscuro = oscuro;

        Title = "Diagrama de interacción 3D · " + origen.Titulo;
        Width = 1240;
        Height = 800;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        SetResourceReference(BackgroundProperty, "WindowBrush");
        SetResourceReference(ForegroundProperty, "TextBrush");

        _fc.Text = Numero(origen.Fc);
        _fy.Text = Numero(origen.Fy);
        _titulo.Text = origen.Titulo;
        _descripcion.Text = origen.Descripcion;
        _descripcion.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        _resumen.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        _bajoElCursor.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        Content = Armar();

        // Hasta que la ventana tiene tamaño no hay lienzo en que encuadrar.
        Loaded += (_, _) => Calcular();
    }

    // ------------------------------------------------------------------------------------
    //  La ventana
    // ------------------------------------------------------------------------------------

    private UIElement Armar()
    {
        var raiz = new Grid { Margin = new Thickness(12) };
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var panel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };

        if (_origen.EsMuro)
        {
            panel.Children.Add(Apartado("Muro de concreto armado", FormularioDelMuro()));
        }

        panel.Children.Add(Apartado("Materiales", Materiales()));
        panel.Children.Add(Apartado("Demandas", PanelDeDemandas()));
        panel.Children.Add(Apartado("Vista", Opciones()));
        panel.Children.Add(_avisos);

        var izquierda = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(izquierda, 0);
        raiz.Children.Add(izquierda);

        var derecha = new Grid();
        derecha.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        derecha.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        derecha.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var cabeza = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        cabeza.Children.Add(_titulo);
        cabeza.Children.Add(_descripcion);
        Grid.SetRow(cabeza, 0);
        derecha.Children.Add(cabeza);

        // Como el original: la 3D a la izquierda y el contorno a la derecha, del mismo ancho.
        _areaDeDibujo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        _areaDeDibujo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var marco3D = new Grid();
        marco3D.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        marco3D.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_lienzo3D, 0);
        Grid.SetRow(_bajoElCursor, 1);
        marco3D.Children.Add(_lienzo3D);
        marco3D.Children.Add(_bajoElCursor);
        var borde3D = Marco(marco3D);
        Grid.SetColumn(borde3D, 0);
        _areaDeDibujo.Children.Add(borde3D);

        var marcoContorno = new Grid { Margin = new Thickness(8, 0, 0, 0) };
        marcoContorno.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        marcoContorno.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_lienzoContorno, 0);
        marcoContorno.Children.Add(_lienzoContorno);
        var selector = Selector();
        Grid.SetRow(selector, 1);
        marcoContorno.Children.Add(selector);
        var bordeContorno = Marco(marcoContorno);
        Grid.SetColumn(bordeContorno, 1);
        _areaDeDibujo.Children.Add(bordeContorno);

        Grid.SetRow(_areaDeDibujo, 1);
        derecha.Children.Add(_areaDeDibujo);

        Grid.SetRow(_resumen, 2);
        derecha.Children.Add(_resumen);

        Grid.SetColumn(derecha, 1);
        raiz.Children.Add(derecha);

        _lienzo3D.SizeChanged += (_, _) => Pintar3D();
        _lienzoContorno.SizeChanged += (_, _) => PintarContorno();
        Raton();
        return raiz;
    }

    /// <summary>Un apartado del panel de la izquierda: su título y su contenido.</summary>
    private static UIElement Apartado(string titulo, UIElement contenido)
    {
        var s = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        var t = new TextBlock { Text = titulo, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(0, 0, 0, 4) };
        t.SetResourceReference(TextBlock.ForegroundProperty, "BrandDarkBrush");
        s.Children.Add(t);
        s.Children.Add(contenido);
        return s;
    }

    /// <summary>Un renglón «rótulo — caja — unidad».</summary>
    private static UIElement Campo(TextBlock rotulo, FrameworkElement control, string unidad = "")
    {
        var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        rotulo.TextWrapping = TextWrapping.Wrap;
        control.VerticalAlignment = VerticalAlignment.Center;
        var u = new TextBlock { Text = unidad, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        Grid.SetColumn(rotulo, 0);
        Grid.SetColumn(control, 1);
        Grid.SetColumn(u, 2);
        g.Children.Add(rotulo);
        g.Children.Add(control);
        g.Children.Add(u);
        return g;
    }

    private static UIElement Campo(string rotulo, FrameworkElement control, string unidad = "") =>
        Campo(new TextBlock { Text = rotulo }, control, unidad);

    /// <summary>El borde de un lienzo, con el color de los bordes del tema.</summary>
    private static Border Marco(UIElement contenido)
    {
        var b = new Border { BorderThickness = new Thickness(1), Child = contenido };
        b.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        return b;
    }

    private Button Boton(string texto, Action alPulsar, string ayuda = "")
    {
        var b = new Button { Content = texto, Margin = new Thickness(0, 4, 6, 0), Padding = new Thickness(10, 3, 10, 3) };

        if (TryFindResource("SecondaryButtonStyle") is Style estilo)
        {
            b.Style = estilo;
        }

        if (ayuda.Length > 0)
        {
            b.ToolTip = ayuda;
        }

        b.Click += (_, _) => alPulsar();
        return b;
    }

    private UIElement FormularioDelMuro()
    {
        var s = new StackPanel();
        _forma.Items.Add("Rectangular");
        _forma.Items.Add("T");
        _forma.Items.Add("L");
        _forma.Items.Add("C");
        _forma.SelectedIndex = 0;
        _forma.SelectionChanged += (_, _) => RotulosDelMuro();

        foreach (var n in VarillasDeMuro)
        {
            _varillaVertical.Items.Add("#" + n.ToString(CultureInfo.InvariantCulture));
            _varillaBorde.Items.Add("#" + n.ToString(CultureInfo.InvariantCulture));
        }

        _varillaVertical.SelectedIndex = Array.IndexOf(VarillasDeMuro, 4);
        _varillaBorde.SelectedIndex = Array.IndexOf(VarillasDeMuro, 6);
        _capas.Items.Add("1 (al centro del espesor)");
        _capas.Items.Add("2 (una junto a cada cara)");
        _capas.SelectedIndex = 1;

        s.Children.Add(Campo("Forma en planta", _forma));
        s.Children.Add(Campo(_rotuloLargo, _largo, "cm"));
        s.Children.Add(Campo(_rotuloEspesor, _espesor, "cm"));
        s.Children.Add(Campo(_rotuloLargoPatin, _largoPatin, "cm"));
        s.Children.Add(Campo(_rotuloEspesorPatin, _espesorPatin, "cm"));
        s.Children.Add(Campo("Varilla vertical", _varillaVertical));
        s.Children.Add(Campo("Separación", _separacion, "cm"));
        s.Children.Add(Campo("Capas de malla", _capas));
        s.Children.Add(_conBordes);
        s.Children.Add(Campo("Largo del borde", _longitudBorde, "cm"));
        s.Children.Add(Campo("Varilla del borde", _varillaBorde));
        s.Children.Add(Campo("Varillas a lo largo", _barrasAlLargo));
        s.Children.Add(Campo("Varillas en el espesor", _barrasEnElEspesor));
        s.Children.Add(Campo("Recubrimiento libre", _recubrimiento, "cm"));

        var nota = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            Text = "Ejes como en ETABS: el eje 2 del pier va a lo largo del muro, en x de la sección. My es el momento en el plano " +
                   "del muro (M3 del pier) y Mx el de fuera del plano (−M2). Los bordes van en los extremos libres y en las esquinas."
        };
        nota.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        s.Children.Add(nota);
        RotulosDelMuro();
        return s;
    }

    /// <summary>Qué es cada medida según la forma (las de SeccionesDeMuro).</summary>
    private void RotulosDelMuro()
    {
        var forma = _forma.SelectedIndex;
        (_rotuloLargo.Text, _rotuloEspesor.Text, _rotuloLargoPatin.Text, _rotuloEspesorPatin.Text) = forma switch
        {
            1 => ("Largo del alma (en x, con el patín)", "Espesor del alma", "Largo del patín (en y)", "Espesor del patín"),
            2 => ("Largo del brazo en x", "Espesor del brazo en x", "Largo del brazo en y", "Espesor del brazo en y"),
            3 => ("Largo del alma (en y)", "Espesor del alma", "Largo de los patines (en x, con el alma)", "Espesor de los patines"),
            _ => ("Largo (en x)", "Espesor", "(solo T, L y C)", "(solo T, L y C)")
        };
        _largoPatin.IsEnabled = forma > 0;
        _espesorPatin.IsEnabled = forma > 0;
    }

    private UIElement Materiales()
    {
        var s = new StackPanel();
        s.Children.Add(Campo("f'c", _fc, "kg/cm²"));
        s.Children.Add(Campo("fy", _fy, "kg/cm²"));
        s.Children.Add(Boton(_origen.EsMuro ? "Calcular el diagrama" : "Volver a calcular", Calcular,
            "Arma la superficie con estos datos (tarda menos de un segundo)."));
        return s;
    }

    private UIElement PanelDeDemandas()
    {
        var s = new StackPanel();
        var ayuda = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
            Text = "Un renglón por combinación: nombre, P (t, positiva en compresión), Mx y My (t·m). Se pueden pegar de Excel " +
                   "(columnas separadas por tabulador) o leer de ETABS."
        };
        ayuda.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        s.Children.Add(ayuda);
        s.Children.Add(_demandas);

        var botones = new WrapPanel();
        botones.Children.Add(Boton("Aplicar", () => AplicarDemandas(new List<string>()), "Revisa estas demandas contra la superficie."));
        botones.Children.Add(Boton("Leer de ETABS…", LeerDeEtabs,
            _origen.EsMuro
                ? "Conecta con el ETABS abierto, eliges las combinaciones y los piers, y trae sus fuerzas arriba y abajo."
                : "Conecta con el ETABS abierto, eliges las combinaciones y las columnas, y trae sus fuerzas en los dos extremos."));
        botones.Children.Add(Boton("Borrar", () =>
        {
            _demandas.Text = string.Empty;
            AplicarDemandas(new List<string>());
        }));
        s.Children.Add(botones);
        return s;
    }

    private UIElement Opciones()
    {
        var s = new StackPanel();
        _resistencia.Items.Add("De diseño (con FR)");
        _resistencia.Items.Add("Nominal (FR = 1)");
        _resistencia.SelectedIndex = 0;
        _resistencia.SelectionChanged += (_, _) =>
        {
            if (IsLoaded)
            {
                Calcular();
            }
        };
        _aristas.Checked += (_, _) => Pintar3D();
        _aristas.Unchecked += (_, _) => Pintar3D();
        s.Children.Add(Campo("Superficie", _resistencia));
        s.Children.Add(_aristas);

        var botones = new WrapPanel();
        botones.Children.Add(Boton("Vista inicial", () =>
        {
            _vista.Restablecer();
            Pintar3D();
        }));
        botones.Children.Add(Boton("Guardar imagen…", GuardarImagen, "PNG de los dos dibujos tal como se ven, o SVG de cada uno."));
        s.Children.Add(botones);
        return s;
    }

    private UIElement Selector()
    {
        var anterior = Boton("‹", () => Mover(-1), "La demanda anterior.");
        var siguiente = Boton("›", () => Mover(1), "La siguiente.");
        anterior.Margin = new Thickness(0);
        siguiente.Margin = new Thickness(4, 0, 0, 0);
        _selector.Margin = new Thickness(4, 0, 0, 0);
        _selector.SelectionChanged += (_, _) =>
        {
            if (!_llenandoSelector && _selector.SelectedIndex >= 0)
            {
                Resaltar(_selector.SelectedIndex);
            }
        };

        var g = new Grid { Margin = new Thickness(6) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(anterior, 0);
        Grid.SetColumn(_selector, 1);
        Grid.SetColumn(siguiente, 2);
        Grid.SetColumn(_relacion, 3);
        g.Children.Add(anterior);
        g.Children.Add(_selector);
        g.Children.Add(siguiente);
        g.Children.Add(_relacion);
        return g;
    }

    // ------------------------------------------------------------------------------------
    //  Calcular
    // ------------------------------------------------------------------------------------

    /// <summary>Arma la sección y la superficie con lo que está en la ventana, y revisa las demandas.</summary>
    private void Calcular()
    {
        var errores = new List<string>();
        var fc = Positivo(_fc, "f'c", errores);
        var fy = Positivo(_fy, "fy", errores);
        SeccionArmada? seccion = null;
        var titulo = _origen.Titulo;

        if (errores.Count == 0)
        {
            try
            {
                if (_origen.Seccion is { } armar)
                {
                    seccion = armar(fc, fy);
                }
                else if (DatosDelMuro(fc, fy, errores) is { } muro)
                {
                    seccion = SeccionesDelDiagrama.Muro(muro);
                    titulo = muro.Descripcion;
                }
            }
            catch (ArgumentException ex)
            {
                errores.Add("No se pudo armar la sección: " + ex.Message);
            }
        }

        if (seccion is null)
        {
            Avisar(errores);
            return;
        }

        var demandas = DemandasDeLaCaja(errores);
        var tipo = _resistencia.SelectedIndex == 1 ? TipoDeResistencia.Nominal : TipoDeResistencia.Diseno;
        Mouse.OverrideCursor = Cursors.Wait;

        try
        {
            _diagrama = new DiagramaDeInteraccion3D(seccion, demandas, tipo, Meridianos, PuntosPorMeridiano, titulo);
            _resaltada = _diagrama.IndiceDelGobernante;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException)
        {
            // Una sección rara (sin varillas, un contorno degenerado) no debe tumbar la App.
            _diagrama = null;
            _resaltada = null;
            errores.Add("No se pudo armar la superficie de interacción: " + ex.Message);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }

        Avisar(errores);
        Refrescar();
    }

    /// <summary>Las demandas de la caja contra la superficie que ya está (sin volver a calcularla).</summary>
    private void AplicarDemandas(List<string> avisos)
    {
        if (_diagrama is not { } d)
        {
            Calcular();
            return;
        }

        var demandas = DemandasDeLaCaja(avisos);
        _diagrama = d.ConDemandas(demandas);
        _resaltada = _diagrama.IndiceDelGobernante;
        Avisar(avisos);
        Refrescar();
    }

    private List<DemandaDeInteraccion> DemandasDeLaCaja(List<string> errores)
    {
        var propios = new List<string>();
        var lista = DemandasDelDiagrama.DeTexto(_demandas.Text ?? string.Empty, propios);
        errores.AddRange(propios.Select(e => "Demandas: " + e));
        return lista;
    }

    private DatosDeMuroDeConcreto? DatosDelMuro(double fc, double fy, List<string> errores)
    {
        var forma = _forma.SelectedIndex switch
        {
            1 => FormaDeMuroDeConcreto.T,
            2 => FormaDeMuroDeConcreto.L,
            3 => FormaDeMuroDeConcreto.C,
            _ => FormaDeMuroDeConcreto.Rectangular
        };

        var largo = Positivo(_largo, _rotuloLargo.Text, errores);
        var espesor = Positivo(_espesor, _rotuloEspesor.Text, errores);
        double largoPatin = 0;
        double espesorPatin = 0;

        if (forma != FormaDeMuroDeConcreto.Rectangular)
        {
            largoPatin = Positivo(_largoPatin, _rotuloLargoPatin.Text, errores);
            espesorPatin = Positivo(_espesorPatin, _rotuloEspesorPatin.Text, errores);
        }

        var separacion = Positivo(_separacion, "la separación", errores);
        var recubrimiento = Positivo(_recubrimiento, "el recubrimiento", errores);
        var conBordes = _conBordes.IsChecked == true;
        double longitudBorde = 40;
        var alLargo = 3;
        var enElEspesor = 2;

        if (conBordes)
        {
            longitudBorde = Positivo(_longitudBorde, "el largo del borde", errores);
            alLargo = Entero(_barrasAlLargo, "las varillas del borde a lo largo", 2, errores);
            enElEspesor = Entero(_barrasEnElEspesor, "las varillas del borde en el espesor", 2, errores);
        }

        if (errores.Count > 0)
        {
            return null;
        }

        return new DatosDeMuroDeConcreto
        {
            Forma = forma,
            Largo = largo,
            Espesor = espesor,
            LargoPatin = largoPatin,
            EspesorPatin = espesorPatin,
            VarillaVertical = VarillasDeMuro[Math.Max(0, _varillaVertical.SelectedIndex)],
            SeparacionVertical = separacion,
            Capas = _capas.SelectedIndex == 0 ? 1 : 2,
            ConBordes = conBordes,
            LongitudDeBorde = longitudBorde,
            VarillaDeBorde = VarillasDeMuro[Math.Max(0, _varillaBorde.SelectedIndex)],
            BarrasDeBordeAlLargo = alLargo,
            BarrasDeBordeEnElEspesor = enElEspesor,
            Fc = fc,
            Fy = fy,
            Recubrimiento = recubrimiento
        };
    }

    // ------------------------------------------------------------------------------------
    //  Pintar
    // ------------------------------------------------------------------------------------

    /// <summary>Todo de nuevo: los dos dibujos, el selector y el resumen.</summary>
    private void Refrescar()
    {
        if (_diagrama is { } d)
        {
            _titulo.Text = d.Titulo.Length > 0 ? d.Titulo : _origen.Titulo;
            _resumen.Text = string.Join(Environment.NewLine, d.Resumen);
        }
        else
        {
            _resumen.Text = string.Empty;
        }

        LlenarSelector();
        Pintar3D();
        PintarContorno();
    }

    private void Pintar3D()
    {
        _vista.Malla = _aristas.IsChecked == true;
        var w = _lienzo3D.ActualWidth;
        var h = _lienzo3D.ActualHeight;
        _lienzo3D.Escena = _diagrama is { } d && w > 20 && h > 20 ? _vista.Dibujar(d, w, h, _resaltada) : null;
    }

    private void PintarContorno()
    {
        var w = _lienzoContorno.ActualWidth;
        var h = _lienzoContorno.ActualHeight;

        // Con un índice que no existe, el motor dibuja el cuadro con «Sin demandas.».
        _lienzoContorno.Escena = _diagrama is { } d && w > 20 && h > 20
            ? ContornoDelDiagrama.Dibujar(d, _resaltada ?? -1, w, h, _vista.Oscuro)
            : null;
    }

    private void LlenarSelector()
    {
        _llenandoSelector = true;
        _selector.Items.Clear();

        if (_diagrama is { } d)
        {
            foreach (var x in d.Demandas)
            {
                _selector.Items.Add(x.Etiqueta);
            }
        }

        _selector.SelectedIndex = _resaltada ?? -1;
        _llenandoSelector = false;
        PonerRelacion();
    }

    private void Resaltar(int i)
    {
        if (_diagrama is not { } d || i < 0 || i >= d.Demandas.Count)
        {
            return;
        }

        _resaltada = i;

        if (_selector.SelectedIndex != i)
        {
            _llenandoSelector = true;
            _selector.SelectedIndex = i;
            _llenandoSelector = false;
        }

        PonerRelacion();
        Pintar3D();
        PintarContorno();
    }

    private void Mover(int paso)
    {
        if (_diagrama is { } d && d.Demandas.Count > 0)
        {
            var n = d.Demandas.Count;
            Resaltar((((_resaltada ?? 0) + paso) % n + n) % n);
        }
    }

    private void PonerRelacion()
    {
        if (_diagrama is { } d && _resaltada is int i && i < d.Demandas.Count)
        {
            var x = d.Demandas[i];
            _relacion.Text = "D/C " + Relacion(x.Relacion);
            _relacion.SetResourceReference(TextBlock.ForegroundProperty, x.Cumple ? "SuccessBrush" : "DangerBrush");
        }
        else
        {
            _relacion.Text = string.Empty;
        }
    }

    private void Avisar(IReadOnlyCollection<string> avisos)
    {
        _avisos.Text = string.Join(Environment.NewLine, avisos.Select(a => "• " + a));
        _avisos.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
    }

    // ------------------------------------------------------------------------------------
    //  El ratón, como los OrbitControls del original
    // ------------------------------------------------------------------------------------

    private void Raton()
    {
        _lienzo3D.MouseDown += (_, e) =>
        {
            if (_diagrama is null)
            {
                return;
            }

            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
            {
                _vista.Restablecer();
                Pintar3D();
                e.Handled = true;
                return;
            }

            var p = e.GetPosition(_lienzo3D);
            _ultimo = p;
            _inicio = p;
            _boton = e.ChangedButton;
            _seMovio = false;
            _lienzo3D.CaptureMouse();
            e.Handled = true;
        };

        _lienzo3D.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(_lienzo3D);

            if (_ultimo is Point antes && _boton is MouseButton boton)
            {
                // Un clic que se mueve tres píxeles ya es arrastre: así un clic en un punto no gira la vista.
                if (Math.Abs(p.X - _inicio.X) + Math.Abs(p.Y - _inicio.Y) > 3)
                {
                    _seMovio = true;
                }

                if (boton == MouseButton.Left)
                {
                    _vista.Girar(p.X - antes.X, p.Y - antes.Y);
                }
                else
                {
                    _vista.Desplazar(p.X - antes.X, p.Y - antes.Y);
                }

                _ultimo = p;
                Pintar3D();
                return;
            }

            if (_diagrama is { } d)
            {
                var i = _vista.DemandaEn(d, _lienzo3D.ActualWidth, _lienzo3D.ActualHeight, new Punto2D(p.X, p.Y));
                _lienzo3D.Cursor = i is null ? Cursors.Arrow : Cursors.Hand;
                _bajoElCursor.Text = i is int k ? d.Demandas[k].Etiqueta : AyudaDelRaton;
            }
        };

        _lienzo3D.MouseUp += (_, e) =>
        {
            if (_boton is null)
            {
                return;
            }

            var eraClic = !_seMovio && _boton == MouseButton.Left;
            var p = e.GetPosition(_lienzo3D);
            _ultimo = null;
            _boton = null;
            _lienzo3D.ReleaseMouseCapture();

            if (eraClic && _diagrama is { } d
                && _vista.DemandaEn(d, _lienzo3D.ActualWidth, _lienzo3D.ActualHeight, new Punto2D(p.X, p.Y)) is int i)
            {
                Resaltar(i);
            }
        };

        _lienzo3D.LostMouseCapture += (_, _) =>
        {
            _ultimo = null;
            _boton = null;
        };

        _lienzo3D.MouseWheel += (_, e) =>
        {
            var p = e.GetPosition(_lienzo3D);
            _vista.Acercar(Math.Pow(1.1, e.Delta / 120.0), new Punto2D(p.X, p.Y), _lienzo3D.ActualWidth, _lienzo3D.ActualHeight);
            Pintar3D();
            e.Handled = true;
        };
    }

    // ------------------------------------------------------------------------------------
    //  ETABS
    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Las demandas desde el ETABS abierto: se eligen las combinaciones y los elementos, y se traen
    /// sus fuerzas con FuerzasEtabs (en kgf-cm; ETABS se queda con sus unidades al terminar).
    /// </summary>
    private void LeerDeEtabs()
    {
        var avisos = new List<string>();

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            using var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs };
            cx.Conectar();
            var casos = FuerzasEtabs.LeerCasos(cx);
            Mouse.OverrideCursor = null;

            var propuesta = CombinacionesDelModelo.Proponer(casos);
            var nombres = casos.Combinaciones.Select(c => c.Nombre).Concat(casos.Casos.Select(c => c.Nombre))
                .Distinct(StringComparer.Ordinal).ToList();

            if (nombres.Count == 0)
            {
                MessageBox.Show(this, "El modelo abierto en ETABS no tiene casos ni combinaciones.", _producto,
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var textos = nombres.Select(n => $"{n}  ·  {CombinacionesDelModelo.Estado(casos.EstadoDe(n))}").ToList();
            var marcadas = nombres.Select(n => propuesta.DeDiseno(n) is not null).ToList();
            var elegidas = Elegir("Combinaciones", "Las combinaciones de diseño con que se revisa la sección (ya factorizadas: " +
                                  "CadLink no aplica factores de carga). Vienen marcadas las que se proponen para diseño.", textos, marcadas);

            if (elegidas is null || elegidas.Count == 0)
            {
                return;
            }

            var nombresElegidos = elegidas.Select(i => nombres[i]).ToList();
            Mouse.OverrideCursor = Cursors.Wait;
            var m = FuerzasEtabs.Leer(cx, nombresElegidos, new OpcionesDeLecturaDeFuerzas { LeerPiers = _origen.EsMuro, LeerReacciones = false });
            Mouse.OverrideCursor = null;
            avisos.AddRange(m.Avisos);

            var diseno = nombresElegidos.Select(n => propuesta.DeDiseno(n) ?? new CombinacionElegida(n)).ToList();
            var demandas = _origen.EsMuro ? DeLosPiers(m, diseno, avisos) : DeLasColumnas(m, diseno, avisos);

            if (demandas is null)
            {
                return;
            }

            _demandas.Text = DemandasDelDiagrama.ATexto(demandas);
            AplicarDemandas(avisos);
        }
        catch (EtabsException ex)
        {
            MessageBox.Show(this, ex.Message, _producto, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private List<DemandaDeInteraccion>? DeLasColumnas(ModeloDeFuerzas m, IReadOnlyList<CombinacionElegida> diseno, List<string> avisos)
    {
        var columnas = m.Barras.Where(b => b.Tipo == TipoDeBarra.Columna).OrderBy(b => b.Etiqueta, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Inferior.Z).ToList();

        if (columnas.Count == 0)
        {
            MessageBox.Show(this, "El modelo no tiene columnas (barras verticales).", _producto, MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }

        // Se proponen las de la misma sección, con la misma orientación: la Base de la fila es t3
        // (sobre el eje 2) y la Altura t2. Una girada (t3 y t2 al revés) cambiaría Mx por My.
        bool Igual(double a, double b) => Math.Abs(a - b) <= 0.5;
        bool DeLaFila(BarraDelModelo b) => _origen.Circular
            ? b.Seccion.Forma == FormaDeSeccion.Circular && Igual(b.Seccion.T3, _origen.BaseCm)
            : b.Seccion.Forma == FormaDeSeccion.Rectangular && Igual(b.Seccion.T3, _origen.BaseCm) && Igual(b.Seccion.T2, _origen.AlturaCm);

        string Medidas(SeccionDeBarra s) => s.Forma == FormaDeSeccion.Circular ? $"Ø {Numero(s.T3)}" : $"{Numero(s.T3)} × {Numero(s.T2)}";

        var textos = columnas.Select(b => $"{b.Identificacion}  ·  {b.Seccion.Nombre} ({Medidas(b.Seccion)} cm)").ToList();
        var marcadas = columnas.Select(DeLaFila).ToList();
        var ayuda = marcadas.Any(x => x)
            ? "Vienen marcadas las de la misma sección que la fila, con la misma orientación (base sobre el eje 2)."
            : "Ninguna columna del modelo tiene las medidas de la fila con la misma orientación: elige las que correspondan. " +
              "Si una está girada (base y altura al revés), su Mx y su My salen cambiados.";
        var elegidas = Elegir("Columnas", ayuda + " De cada una se toman las fuerzas abajo y arriba.", textos, marcadas);

        if (elegidas is null || elegidas.Count == 0)
        {
            return null;
        }

        var salida = new List<DemandaDeInteraccion>();

        foreach (var i in elegidas)
        {
            salida.AddRange(DemandasDelDiagrama.DeColumna(columnas[i], diseno, avisos));
        }

        return salida;
    }

    private List<DemandaDeInteraccion>? DeLosPiers(ModeloDeFuerzas m, IReadOnlyList<CombinacionElegida> diseno, List<string> avisos)
    {
        var piers = m.Piers.OrderBy(p => p.Nombre, StringComparer.OrdinalIgnoreCase).ToList();

        if (piers.Count == 0)
        {
            MessageBox.Show(this, "El modelo no tiene piers. En ETABS, asigna una etiqueta de pier a los muros (Assign → Shell → Pier Label) y vuelve a correr el análisis.",
                _producto, MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }

        var textos = piers.Select(p => $"{p.Identificacion}  ·  {Numero(p.LongitudInferior)} × {Numero(p.EspesorInferior)} cm").ToList();
        var elegidos = Elegir("Muros de concreto armado (piers)",
            "Los piers del muro: de cada uno se toman las fuerzas arriba y abajo. ETABS toma el pier como un muro recto; en una T, " +
            "una L o una C, el eje 2 del pier debe ir a lo largo del eje x de la sección capturada.",
            textos, piers.Select(_ => false).ToList());

        if (elegidos is null || elegidos.Count == 0)
        {
            return null;
        }

        var salida = new List<DemandaDeInteraccion>();

        foreach (var i in elegidos)
        {
            salida.AddRange(DemandasDelDiagrama.DeMuro(piers[i], diseno, avisos));
        }

        return salida;
    }

    /// <summary>Un cuadro con casillas para elegir de una lista larga, con un filtro.</summary>
    /// <returns>Los índices marcados, o null si se canceló.</returns>
    private List<int>? Elegir(string titulo, string ayuda, IReadOnlyList<string> textos, IReadOnlyList<bool> marcadas)
    {
        var casillas = textos.Select((t, i) => new CheckBox { Content = t, IsChecked = marcadas[i], Margin = new Thickness(2) }).ToList();
        var lista = new StackPanel();

        foreach (var c in casillas)
        {
            lista.Children.Add(c);
        }

        var filtro = new TextBox { Margin = new Thickness(0, 0, 0, 6) };
        filtro.TextChanged += (_, _) =>
        {
            var f = filtro.Text.Trim();

            foreach (var c in casillas)
            {
                var texto = c.Content as string ?? string.Empty;
                c.Visibility = f.Length == 0 || texto.Contains(f, StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
            }
        };

        var explicacion = new TextBlock { Text = ayuda, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        var rotuloFiltro = new TextBlock { Text = "Filtrar:", Margin = new Thickness(0, 0, 0, 2) };
        var todas = new Button { Content = "Marcar las visibles", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 2, 8, 2) };
        var ninguna = new Button { Content = "Desmarcar las visibles", Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(8, 2, 8, 2) };
        var aceptar = new Button { Content = "Aceptar", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 6, 0) };
        var cancelar = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90 };

        todas.Click += (_, _) =>
        {
            foreach (var c in casillas.Where(c => c.Visibility == Visibility.Visible))
            {
                c.IsChecked = true;
            }
        };

        ninguna.Click += (_, _) =>
        {
            foreach (var c in casillas.Where(c => c.Visibility == Visibility.Visible))
            {
                c.IsChecked = false;
            }
        };

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        botones.Children.Add(todas);
        botones.Children.Add(ninguna);
        botones.Children.Add(aceptar);
        botones.Children.Add(cancelar);

        var raiz = new DockPanel { Margin = new Thickness(12) };
        DockPanel.SetDock(explicacion, Dock.Top);
        DockPanel.SetDock(rotuloFiltro, Dock.Top);
        DockPanel.SetDock(filtro, Dock.Top);
        DockPanel.SetDock(botones, Dock.Bottom);
        raiz.Children.Add(explicacion);
        raiz.Children.Add(rotuloFiltro);
        raiz.Children.Add(filtro);
        raiz.Children.Add(botones);
        raiz.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var cuadro = new Window
        {
            Title = titulo,
            Owner = this,
            Content = raiz,
            Width = 560,
            Height = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.CanResizeWithGrip
        };
        cuadro.SetResourceReference(BackgroundProperty, "WindowBrush");
        cuadro.SetResourceReference(ForegroundProperty, "TextBrush");
        aceptar.Click += (_, _) => cuadro.DialogResult = true;

        if (cuadro.ShowDialog() != true)
        {
            return null;
        }

        return casillas.Select((c, i) => (c, i)).Where(x => x.c.IsChecked == true).Select(x => x.i).ToList();
    }

    // ------------------------------------------------------------------------------------
    //  Guardar
    // ------------------------------------------------------------------------------------

    private void GuardarImagen()
    {
        if (_diagrama is not { } d)
        {
            return;
        }

        var dialogo = new SaveFileDialog
        {
            Title = "Guardar el diagrama de interacción",
            Filter = "Imagen PNG (*.png)|*.png|Dibujo SVG (*.svg)|*.svg",
            FileName = NombreDeArchivo(d.Titulo.Length > 0 ? d.Titulo : _origen.Titulo),
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialogo.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (dialogo.FileName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                // Dos archivos: el SVG es de una escena, y aquí hay dos dibujos.
                var w = Math.Max(400, _lienzo3D.ActualWidth);
                var h = Math.Max(300, _lienzo3D.ActualHeight);
                File.WriteAllText(dialogo.FileName, SvgDeEscena.Escribir(_vista.Dibujar(d, w, h, _resaltada)), Encoding.UTF8);
                var contorno = Path.Combine(Path.GetDirectoryName(dialogo.FileName) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(dialogo.FileName) + " - contorno.svg");
                var wc = Math.Max(300, _lienzoContorno.ActualWidth);
                var hc = Math.Max(300, _lienzoContorno.ActualHeight);
                File.WriteAllText(contorno, SvgDeEscena.Escribir(ContornoDelDiagrama.Dibujar(d, _resaltada ?? -1, wc, hc, _vista.Oscuro)), Encoding.UTF8);
            }
            else
            {
                GuardarPng(_areaDeDibujo, dialogo.FileName);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo guardar la imagen: " + ex.Message, _producto, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>El elemento como se ve, al doble de resolución (para que se lea en una memoria impresa).</summary>
    /// <remarks>
    /// Se pinta a través de un VisualBrush en un DrawingVisual y no con Render(elemento) directo:
    /// RenderTargetBitmap toma el desplazamiento del elemento dentro de su padre, y el dibujo salía
    /// corrido y recortado.
    /// </remarks>
    private static void GuardarPng(FrameworkElement elemento, string ruta)
    {
        const double escala = 2;
        var ancho = Math.Max(1.0, elemento.ActualWidth);
        var alto = Math.Max(1.0, elemento.ActualHeight);
        var visual = new DrawingVisual();

        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ancho, alto));
            dc.DrawRectangle(new VisualBrush(elemento), null, new Rect(0, 0, ancho, alto));
        }

        var mapa = new RenderTargetBitmap((int)Math.Ceiling(ancho * escala), (int)Math.Ceiling(alto * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        mapa.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(mapa));

        using var archivo = File.Create(ruta);
        png.Save(archivo);
    }

    private static string NombreDeArchivo(string titulo)
    {
        var invalidos = Path.GetInvalidFileNameChars();
        var limpio = new string(titulo.Select(c => invalidos.Contains(c) ? '-' : c).ToArray()).Trim();
        return "Diagrama de interacción - " + (limpio.Length > 80 ? limpio[..80] : limpio);
    }

    // ------------------------------------------------------------------------------------
    //  Números
    // ------------------------------------------------------------------------------------

    private static string Numero(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Relacion(double r) =>
        double.IsPositiveInfinity(r) ? "∞" : double.IsNaN(r) ? "?" : r.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Un número mayor que cero, con punto o coma decimal; si no, anota el error.</summary>
    private static double Positivo(TextBox caja, string que, List<string> errores)
    {
        var t = (caja.Text ?? string.Empty).Trim().Replace(',', '.');

        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 && double.IsFinite(v))
        {
            return v;
        }

        errores.Add($"«{que}» debe ser un número mayor que cero (dice «{caja.Text}»).");
        return 0;
    }

    private static int Entero(TextBox caja, string que, int minimo, List<string> errores)
    {
        if (int.TryParse((caja.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= minimo)
        {
            return n;
        }

        errores.Add($"«{que}» debe ser un entero de {minimo} o más (dice «{caja.Text}»).");
        return minimo;
    }
}

/// <summary>
/// Pinta una <see cref="Escena2D"/> del motor tal cual: primero el fondo y luego las primitivas en
/// el orden de la lista (es el orden del pintor; reordenarlas cambiaría qué tapa a qué).
/// </summary>
internal sealed class LienzoDeEscena : FrameworkElement
{
    // Con unas 1 100 caras por cuadro y pocos colores distintos, crear una brocha y una pluma por
    // cara se notaría al girar. Se guardan congeladas por color y grosor.
    private readonly Dictionary<Color32, SolidColorBrush> _pinceles = new();
    private readonly Dictionary<(Color32 Color, double Grosor, bool Punteada), Pen> _plumas = new();
    private readonly Typeface _normal = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private readonly Typeface _negrita = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private Escena2D? _escena;

    /// <summary>Lo que se pinta; al cambiarla se repinta.</summary>
    public Escena2D? Escena
    {
        get => _escena;
        set
        {
            _escena = value;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;

        if (w <= 0 || h <= 0)
        {
            return;
        }

        // El fondo entero, aunque no haya escena: sin él el elemento no recibe el ratón.
        dc.DrawRectangle(_escena is null ? Brushes.White : Pincel(_escena.Fondo), null, new Rect(0, 0, w, h));

        if (_escena is null)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var p in _escena.Primitivas)
        {
            switch (p)
            {
                case Poligono q when q.Puntos.Count >= 3:
                    dc.DrawGeometry(q.Relleno.Visible ? Pincel(q.Relleno) : null, PlumaO(q.Borde, q.Grosor, false), Figura(q.Puntos, true, true));
                    break;

                case Polilinea q when q.Puntos.Count >= 2:
                    if (PlumaO(q.Color, q.Grosor, false) is { } pluma)
                    {
                        dc.DrawGeometry(null, pluma, Figura(q.Puntos, false, q.Cerrada));
                    }

                    break;

                case Linea l:
                    if (PlumaO(l.Color, l.Grosor, l.Punteada) is { } trazo)
                    {
                        dc.DrawLine(trazo, Punto(l.A), Punto(l.B));
                    }

                    break;

                case Circulo c:
                    dc.DrawEllipse(c.Relleno.Visible ? Pincel(c.Relleno) : null, PlumaO(c.Borde, c.Grosor, false), Punto(c.Centro), c.Radio, c.Radio);
                    break;

                case Texto t when t.Cadena.Length > 0:
                    Escribir(dc, t, dpi);
                    break;
            }
        }
    }

    /// <summary>
    /// El texto con su caja anclada como dice el motor: la Posicion es un punto de la caja del
    /// renglón (no de la línea base), y la alineación dice cuál.
    /// </summary>
    private void Escribir(DrawingContext dc, Texto t, double dpi)
    {
        var ft = new FormattedText(t.Cadena, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, t.Negrita ? _negrita : _normal,
            Math.Max(1.0, t.Tamano), Pincel(t.Color), dpi);
        var x = t.Posicion.X - t.Horizontal switch
        {
            AlineacionHorizontal.Centro => ft.WidthIncludingTrailingWhitespace / 2,
            AlineacionHorizontal.Derecha => ft.WidthIncludingTrailingWhitespace,
            _ => 0
        };
        var y = t.Posicion.Y - t.Vertical switch
        {
            AlineacionVertical.Centro => ft.Height / 2,
            AlineacionVertical.Abajo => ft.Height,
            _ => 0
        };
        dc.DrawText(ft, new Point(x, y));
    }

    private static Point Punto(Punto2D p) => new(p.X, p.Y);

    private static StreamGeometry Figura(IReadOnlyList<Punto2D> puntos, bool relleno, bool cerrada)
    {
        var g = new StreamGeometry();

        using (var ctx = g.Open())
        {
            ctx.BeginFigure(Punto(puntos[0]), relleno, cerrada);
            ctx.PolyLineTo(puntos.Skip(1).Select(Punto).ToList(), true, true);
        }

        g.Freeze();
        return g;
    }

    private SolidColorBrush Pincel(Color32 c)
    {
        if (!_pinceles.TryGetValue(c, out var b))
        {
            b = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
            b.Freeze();
            _pinceles[c] = b;
        }

        return b;
    }

    /// <summary>La pluma, o null si no se ve (transparente o de grosor cero).</summary>
    private Pen? PlumaO(Color32 c, double grosor, bool punteada)
    {
        if (!c.Visible || !(grosor > 0))
        {
            return null;
        }

        var clave = (c, grosor, punteada);

        if (!_plumas.TryGetValue(clave, out var p))
        {
            p = new Pen(Pincel(c), grosor)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };

            // En WPF el guion se mide en grosores de la pluma: 4 y 3 píxeles.
            if (punteada)
            {
                p.DashStyle = new DashStyle(new[] { 4.0 / grosor, 3.0 / grosor }, 0);
            }

            p.Freeze();
            _plumas[clave] = p;
        }

        return p;
    }
}
