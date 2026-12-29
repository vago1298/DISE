using System.Windows;
using CadLink.Etabs;

namespace CadLink.App;

// ============================================================================
//  EL MODO DE CONEXIÓN CON ETABS Y SAP2000: EL BOTÓN DE LA BARRA DE ARRIBA Y EL MENÚ
//
//  «ETABS 21» (por omisión): la librería de cada programa, ETABSv1.dll o SAP2000v1.dll, lo de siempre.
//  «ETABS 22+»: la librería común de CSI, CSiAPIv1.dll, de la carpeta del programa. Lo usan todas las
//  lecturas (modelo, fuerzas, piers, espectros) y las macros de los libros: todo pasa por
//  CadLink.Etabs (EtabsConnection y ObjetosCsi), que empieza por la librería del modo y, si no está o
//  no conecta, prueba la del otro y lo dice. Aquí solo se elige, se muestra y se recuerda
//  (PreferenciaDeConexion, en %LOCALAPPDATA%\CadLink\conexion-csi.json, junto a preferencias.json);
//  los textos salen de CadLink.Etabs/ModoConexion.cs. El modo guardado lo lee App.OnStartup.
// ============================================================================

public partial class MainWindow
{
    /// <summary>El botón y las dos opciones del menú ETABS / SAP2000 dicen el modo de ahora.</summary>
    private void ActualizarModoEtabs()
    {
        var modo = EtabsAssembly.Modo;
        ModoEtabsButton.Content = LibreriasCsi.TextoDelBoton(modo);
        ModoEtabsButton.ToolTip = LibreriasCsi.AyudaDelBoton(modo);
        ModoEtabs21Menu.IsChecked = modo == ModoConexion.Etabs21;
        ModoEtabs22Menu.IsChecked = modo == ModoConexion.Etabs22;

        // La palomita que se ve: la plantilla del menú no dibuja la de IsChecked (ver el XAML).
        ModoEtabs21Palomita.Visibility = modo == ModoConexion.Etabs21 ? Visibility.Visible : Visibility.Hidden;
        ModoEtabs22Palomita.Visibility = modo == ModoConexion.Etabs22 ? Visibility.Visible : Visibility.Hidden;
    }

    /// <summary>
    /// Al cargarse el botón: el modo que se leyó al arrancar. Va en su Loaded y no en el constructor de
    /// la ventana para no tocarlo: es lo único que este botón necesita del arranque.
    /// </summary>
    private void OnModoEtabsCargado(object sender, RoutedEventArgs e) => ActualizarModoEtabs();

    /// <summary>El botón de la barra de arriba: cambia al otro modo.</summary>
    private void OnCambiarModoEtabs(object sender, RoutedEventArgs e) => PonerModoEtabs(LibreriasCsi.OtroModo(EtabsAssembly.Modo));

    /// <summary>ETABS / SAP2000 → «Modo ETABS 21 o anterior».</summary>
    private void OnModoEtabs21(object sender, RoutedEventArgs e) => PonerModoEtabs(ModoConexion.Etabs21);

    /// <summary>ETABS / SAP2000 → «Modo ETABS 22 o más reciente».</summary>
    private void OnModoEtabs22(object sender, RoutedEventArgs e) => PonerModoEtabs(ModoConexion.Etabs22);

    /// <summary>
    /// Pone el modo, lo recuerda para la próxima vez y lo dice en la barra de estado. La siguiente
    /// conexión (una lectura o una macro) empieza por la librería de ese modo.
    /// </summary>
    private void PonerModoEtabs(ModoConexion modo)
    {
        var guardado = PreferenciaDeConexion.Cambiar(modo);
        ActualizarModoEtabs();
        StatusText.Text = LibreriasCsi.AlCambiar(modo) + (guardado ? string.Empty : " (No se pudo guardar para la próxima vez.)");
    }
}
