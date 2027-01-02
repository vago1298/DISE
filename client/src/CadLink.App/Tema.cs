using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace CadLink.App;

/// <summary>
/// El <b>tema</b> de la ventana: claro u oscuro, y cómo se cambia en caliente.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué se mutan los colores y no se cambia el diccionario.</b> Lo natural
/// parecería tener dos <c>ResourceDictionary</c>, <c>Claro.xaml</c> y
/// <c>Oscuro.xaml</c>, e intercambiarlos en <c>App.Current.Resources</c>. No funciona
/// aquí: los 221 usos de la paleta son <c>StaticResource</c>, y un
/// <c>StaticResource</c> se resuelve <b>una sola vez</b>, al cargar el árbol visual.
/// Con la ventana ya abierta, sustituir el diccionario no repinta nada, porque cada
/// control se quedó con la referencia a la brocha vieja.
/// </para>
/// <para>
/// La alternativa sería pasar esos 221 usos a <c>DynamicResource</c>. Es mucho más
/// invasivo y además rompería las comprobaciones que exigen
/// <c>CellStyle="{StaticResource Celda…}"</c> y
/// <c>Background="{StaticResource PreviewFondoBrush}"</c> literales.
/// </para>
/// <para>
/// Lo que sí funciona, y es lo que se hace: <b>mutar el <c>Color</c> de las brochas</b>.
/// Las <c>SolidColorBrush</c> declaradas en XAML no están <c>Frozen</c>, así que
/// cambiarles el color repinta en el sitio todos los controles que la usan, sin tocar
/// ni una referencia y sin recargar la ventana. La paleta es la misma en los dos temas;
/// lo único que cambia son sus valores.
/// </para>
/// <para>
/// <b>El lienzo de la vista previa se queda CLARO en los dos temas</b>, y no es un
/// olvido. El dibujo que va encima se pinta desde código con dos docenas de brochas
/// oscuras —el azul del concreto, el negro de los contornos, el gris de las cotas— y
/// sobre fondo oscuro desaparecería. Además es la convención en CAD: tinta oscura sobre
/// papel claro. Así que <c>PreviewFondoBrush</c> vale lo mismo en los dos temas, y el
/// dibujo se sigue leyendo igual. Si algún día se quiere una previa oscura, hay que
/// invertir <b>también</b> la tinta, que es un trabajo aparte.
/// </para>
/// </remarks>
public static class Tema
{
    /// <summary>Si está puesto el tema oscuro.</summary>
    public static bool Oscuro { get; private set; }

    /// <summary>
    /// Colores del tema <b>claro</b>. Adaptados de <c>desktop_app/src/index.css</c> de STRUCTURAL
    /// DESIGN (Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md): las variables
    /// <c>--sb-*</c> de <c>:root</c>, que son también los de la página de la hoja como app
    /// (<c>GeneradorApp.Css</c> en CadLink.Memorias). Junto a cada brocha, su variable.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Están aquí y no solo en el XAML porque hay que poder <b>volver</b> a ellos: una
    /// vez que se muta la brocha, el valor original del XAML se pierde. Los iniciales de
    /// <c>Theme/ExcelTabs.xaml</c> son estos mismos.
    /// </para>
    /// <para>
    /// No vienen de STRUCTURAL DESIGN los que tienen significado: el rojo, el ámbar y el verde
    /// de errores, avisos y CUMPLE (son texto sobre la ventana y así se leen a más de 4.5:1;
    /// la página usa #dc2626 y #2e9d4a en negritas), el aviso amarillo y la tinta oscura de la
    /// cuadrícula. <c>DisabledTextBrush</c> es el texto al 45 %, como los controles
    /// desactivados de STRUCTURAL DESIGN (<c>.sb-input:disabled { opacity: 0.45 }</c>).
    /// <c>BrandHoverBrush</c> es el azul del botón principal bajo el ratón: un paso más oscuro
    /// que <c>--sb-brand</c> (el <c>--sb-titlebar</c> del tema oscuro), para que el texto blanco
    /// se siga leyendo.
    /// </para>
    /// </remarks>
    private static readonly Dictionary<string, string> Claro = new()
    {
        ["WindowBrush"] = "#FFF9F9F9",            // --sb-app
        ["SurfaceBrush"] = "#FFFFFFFF",           // --sb-bg
        ["CardBrush"] = "#FFFBFBFB",              // --sb-panel
        ["TotalesBrush"] = "#FFF3F3F3",           // --sb-chrome

        ["TabStripBrush"] = "#FFF9F9F9",          // --sb-app (menús, barra de herramientas y de estado)
        ["TabInactiveBrush"] = "#FFF3F3F3",       // --sb-chrome
        ["TabHoverBrush"] = "#FFE8EBEF",          // --sb-hover-ui

        ["BorderBrush"] = "#FFDCDFE3",            // --sb-border
        ["TextBrush"] = "#FF1F2328",              // --sb-text
        ["GridTextBrush"] = "#FF1F2328",          // --sb-text
        ["MutedTextBrush"] = "#FF6B7280",         // --sb-text-dim
        ["DisabledTextBrush"] = "#FF9A9C9E",      // --sb-text al 45 % sobre --sb-bg
        ["ToolbarPressedBrush"] = "#FFD9DDE3",    // --sb-select-ui

        ["SelectionBrush"] = "#FFD9DDE3",         // --sb-select-ui
        ["FocoBrush"] = "#FF1C3557",              // --sb-brand
        ["SombraBrush"] = "#FF1C3557",            // --sb-titlebar

        ["BrandBrush"] = "#FF1C3557",             // --sb-brand
        ["BrandHoverBrush"] = "#FF142640",        // --sb-titlebar del tema oscuro
        ["BrandDarkBrush"] = "#FF1C3557",         // --sb-brand (los títulos de las tarjetas de la página)
        ["AccentBrush"] = "#FFFFA30F",            // brand de tailwind.config.js

        ["DangerBrush"] = "#FFC0392B",            // se queda (significado)
        ["WarningBrush"] = "#FFB07908",           // se queda (significado)
        ["SuccessBrush"] = "#FF1B7A33",           // se queda (significado)

        ["GridRowBrush"] = "#FFFFFFFF",           // --sb-bg
        ["GridAltRowBrush"] = "#FFFBFBFB",        // --sb-panel (renglones pares de las tablas de la página)
        ["GridLineBrush"] = "#FFDCDFE3",          // --sb-border
        ["HeaderBrush"] = "#FFF3F3F3",            // --sb-chrome (encabezado de las tablas de la página)

        ["NoticeFondoBrush"] = "#FFFFF6DC",       // se queda (aviso)
        ["NoticeBordeBrush"] = "#FFE6C97A",       // se queda (aviso)
        ["NoticeTextoBrush"] = "#FF7A5B00",       // se queda (aviso)
    };

    /// <summary>
    /// Colores del tema <b>oscuro</b>: los de STRUCTURAL DESIGN en su tema oscuro (las variables
    /// <c>--sb-*</c> de <c>.dark</c> en <c>desktop_app/src/index.css</c>), los mismos de la página
    /// de la hoja como app en oscuro.
    /// </summary>
    /// <remarks>
    /// <para>
    /// No es el claro invertido, y STRUCTURAL DESIGN ya resolvió lo que antes se eligió a mano
    /// con estas reglas, que se siguen cumpliendo:
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     <b>Los grises suben en escalones.</b> Las superficies (<c>--sb-bg</c>) más oscuras
    ///     que la ventana (<c>--sb-app</c>) y que las tarjetas (<c>--sb-panel</c>), como en
    ///     STRUCTURAL DESIGN; la pestaña elegida es la superficie, más oscura que la tira.
    ///   </item>
    ///   <item>
    ///     <b>El azul de marca se ACLARA.</b> <c>BrandDarkBrush</c> se usa como color de
    ///     <i>texto</i> en los títulos, en los encabezados de la hoja y en el botón de guardar;
    ///     en oscuro es el azul claro de STRUCTURAL DESIGN para texto sobre su barra de título
    ///     (<c>--sb-titlebar-dim</c>), que se lee a más de 7:1 sobre todos los fondos.
    ///   </item>
    ///   <item>
    ///     <b>La cuadrícula va en un gris INTERMEDIO</b>, no en negro, y no cambió. El marco es
    ///     oscuro y las celdas conservan sus pasteles claros, así que si las filas fueran también
    ///     negras el salto sería durísimo justo donde está la vista.
    ///   </item>
    ///   <item>
    ///     <b>Los nueve colores de celda de la hoja NO se tocan.</b> No están en esta
    ///     tabla a propósito, así que en oscuro conservan sus pasteles. Es lo que pidió
    ///     el usuario: <i>«deja los colores de las columnas de las secciones
    ///     estructurales de concreto»</i>. Y tiene sentido: esos tonos son la única cosa
    ///     que separa los 27 grupos de columnas al capturar, y son la referencia que ya
    ///     tiene memorizada de la hoja de Excel. Cambiarlos con el tema obligaría a
    ///     reaprenderlos.
    ///   </item>
    /// </list>
    /// <para>
    /// La consecuencia es que la <b>cuadrícula de captura se queda clara</b> aunque el
    /// resto de la ventana esté oscuro, y eso es intencionado: es la superficie de
    /// trabajo, con sus colores de referencia y su texto en tinta oscura. El marco, las
    /// barras, las pestañas, las tarjetas y los paneles sí se oscurecen.
    /// </para>
    /// </remarks>
    private static readonly Dictionary<string, string> Noche = new()
    {
        ["WindowBrush"] = "#FF1B1F24",            // --sb-app
        ["SurfaceBrush"] = "#FF15191E",           // --sb-bg
        ["CardBrush"] = "#FF1C2128",              // --sb-panel
        ["TotalesBrush"] = "#FF232930",           // --sb-chrome

        ["TabStripBrush"] = "#FF1B1F24",          // --sb-app (menús, barra de herramientas y de estado)
        ["TabInactiveBrush"] = "#FF232930",       // --sb-chrome
        ["TabHoverBrush"] = "#FF2C333C",          // --sb-hover-ui

        ["BorderBrush"] = "#FF343B45",            // --sb-border
        ["TextBrush"] = "#FFE3E7EC",              // --sb-text
        ["GridTextBrush"] = "#FF1F2328",          // --sb-text del tema claro: la cuadrícula se queda clara
        ["MutedTextBrush"] = "#FF98A2AE",         // --sb-text-dim
        ["DisabledTextBrush"] = "#FF72767B",      // --sb-text al 45 % sobre --sb-bg
        ["ToolbarPressedBrush"] = "#FF36404B",    // --sb-select-ui

        ["SelectionBrush"] = "#FF36404B",         // --sb-select-ui
        ["FocoBrush"] = "#FF5B86C4",              // --sb-brand
        ["SombraBrush"] = "#FF000000",            // sombra negra, como las de STRUCTURAL DESIGN

        ["BrandBrush"] = "#FF5B86C4",             // --sb-brand
        ["BrandHoverBrush"] = "#FF1C3557",        // --sb-brand del tema claro
        ["BrandDarkBrush"] = "#FFA9BAD3",         // --sb-titlebar-dim
        ["AccentBrush"] = "#FFFFA30F",            // brand de tailwind.config.js

        ["DangerBrush"] = "#FFE45A4A",            // se queda (significado)
        ["WarningBrush"] = "#FFE0A82E",           // se queda (significado)
        ["SuccessBrush"] = "#FF3FB56B",           // se queda (significado)

        ["GridRowBrush"] = "#FF4A4A4A",           // se queda (gris intermedio de la cuadrícula)
        ["GridAltRowBrush"] = "#FF525252",        // se queda
        ["GridLineBrush"] = "#FF6A6A6A",          // se queda
        ["HeaderBrush"] = "#FF232930",            // --sb-chrome (encabezado de las tablas de la página)

        ["NoticeFondoBrush"] = "#FF3A3320",       // se queda (aviso)
        ["NoticeBordeBrush"] = "#FF7A6A32",       // se queda (aviso)
        ["NoticeTextoBrush"] = "#FFF0DFA0",       // se queda (aviso)
    };

    /// <summary>Pone el tema pedido, repintando en caliente.</summary>
    public static void Aplicar(bool oscuro)
    {
        var paleta = oscuro ? Noche : Claro;

        var recursos = Application.Current?.Resources;

        if (recursos is null)
        {
            return;
        }

        foreach (var (clave, hex) in paleta)
        {
            // Si la brocha no existe se salta en silencio: puede pasar mientras se
            // reorganiza el XAML, y una ventana con un color viejo es mejor que una
            // excepcion al arrancar.
            var color = (Color)ColorConverter.ConvertFromString(hex);

            // Camino 1: mutar la brocha que ya está. Repinta en el sitio, y funciona
            // igual con StaticResource que con DynamicResource.
            if (recursos[clave] is SolidColorBrush brocha && !brocha.IsFrozen)
            {
                brocha.Color = color;
                continue;
            }

            // Camino 2: la brocha está CONGELADA, así que mutarla lanzaría excepción.
            //
            // Y esto pasa de verdad: WPF congela los Freezable de un ResourceDictionary
            // cargado de BAML cuando puede, y entonces el camino 1 no hacía nada y el
            // tema «no aplicaba» sin dar ningún error. Era exactamente el síntoma que se
            // reportó. Aquí se SUSTITUYE el recurso, que es lo que obliga a que las
            // referencias sean DynamicResource: una StaticResource ya resuelta no se
            // enteraría del cambio.
            recursos[clave] = new SolidColorBrush(color);
        }

        Oscuro = oscuro;
    }

    /// <summary>Cambia al otro tema y lo recuerda.</summary>
    public static void Alternar()
    {
        Aplicar(!Oscuro);
        Guardar();
    }

    /// <summary>Texto para el botón: dice a qué tema se va, no en cuál se está.</summary>
    public static string TextoDelBoton => Oscuro ? "Tema claro" : "Tema oscuro";

    // ==================================================================
    //  Recordar la elección
    // ==================================================================
    //
    // Va en %LOCALAPPDATA%, imitando a CadLink.Licensing.LicenseCache, y NO en el
    // .clk del proyecto: el tema es del usuario y de su maquina, no del trabajo. Si
    // viviera en el proyecto, abrir el archivo de un compañero te cambiaria el tema, y
    // habria que subir la version del formato.

    private const string Carpeta = "CadLink";
    private const string Archivo = "preferencias.json";

    private sealed class Preferencias
    {
        public bool TemaOscuro { get; set; }
    }

    private static string Ruta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Carpeta, Archivo);

    /// <summary>
    /// Lee la preferencia y la aplica. Se llama al arrancar.
    /// </summary>
    /// <remarks>
    /// Cualquier fallo se traga a propósito: si el archivo no está, está corrupto o no
    /// hay permiso, el programa arranca en claro. Quedarse sin abrir por no poder leer
    /// una preferencia de color sería absurdo.
    /// </remarks>
    public static void Cargar()
    {
        var oscuro = false;

        try
        {
            if (File.Exists(Ruta))
            {
                var p = JsonSerializer.Deserialize<Preferencias>(File.ReadAllText(Ruta));
                oscuro = p?.TemaOscuro ?? false;
            }
        }
        catch (Exception)
        {
            oscuro = false;
        }

        Aplicar(oscuro);
    }

    /// <summary>Guarda la preferencia. Si no se puede, no pasa nada.</summary>
    private static void Guardar()
    {
        try
        {
            var dir = Path.GetDirectoryName(Ruta);

            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(
                Ruta,
                JsonSerializer.Serialize(new Preferencias { TemaOscuro = Oscuro }));
        }
        catch (Exception)
        {
            // El tema ya está puesto en esta sesión; solo no se recordará.
        }
    }
}
