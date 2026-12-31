using System.Windows;
using System.Windows.Controls.Primitives;

namespace CadLink.App;

// ============================================================================
//  «HOJAS Y DATOS DEL LIBRO…»: LO QUE ERA EL PASO «3. HOJA DE CÁLCULO» DEL EDITOR DE LA MEMORIA
//
//  «elimina el punto 3. de la tabla izquierda de la memoria de cálculo, y el punto 4 conviértelo en el punto 3» (el usuario, ronda
//  21). El paso 3 ya no esta en el panel de la seccion; lo que tenia que no esta en otro lugar de CadLink (que hojas del libro salen y con
//  que rango, «Usar estos datos en la memoria», cambiar el libro, los dibujos de CadLink como figuras, como se pega) va en una ventanita
//  (MemLibroPopup, MainWindow.xaml) que abre el boton «Hojas y datos del libro…» debajo del titulo de la seccion. Sus controles son los
//  de antes, con los mismos nombres: MainWindow.Memorias.cs los llena y los lee igual (MostrarSeccion, OnMemoriaSeccionCambiada). El
//  boton es MemFuentePanel: se esconde en una seccion sin libro, como el paso 3.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public partial class MainWindow
{
    /// <summary>El boton abre la ventanita (se cierra al pulsar fuera de ella o con uno de sus botones).</summary>
    private void OnMemoriaHojasDelLibro(object sender, RoutedEventArgs e) => MemLibroPopup.IsOpen = true;

    /// <summary>
    /// Un boton de la ventanita (Editar en CadLink, Abrir en Excel, Cambiar libro...) la cierra despues de hacer lo suyo: «Editar en
    /// CadLink» cambia de pestaña y la ventanita se quedaria encima. Las casillas no la cierran (tambien son ButtonBase).
    /// </summary>
    private void OnMemoriaLibroPopupClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ButtonBase and not ToggleButton)
        {
            MemLibroPopup.IsOpen = false;
        }
    }

    /// <summary>Si el boton deja de verse (otra pestaña, otra seccion sin libro), la ventanita se cierra.</summary>
    private void OnMemoriaHojasDelLibroVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
        {
            MemLibroPopup.IsOpen = false;
        }
    }
}
