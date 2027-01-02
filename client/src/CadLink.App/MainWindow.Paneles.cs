using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using CadLink.Memorias.Salida;
using Microsoft.Web.WebView2.Core;

namespace CadLink.App;

/// <summary>
/// Ronda 28: «haz también que tanto las tablas del lado derecho y del lado izquierdo se puedan ajustar su ancho manualmente».
/// </summary>
/// <remarks>
/// <para>
/// En «Memorias de cálculo», la lista de la izquierda y el panel de la derecha se ajustan con las barras que tienen junto a la
/// vista previa (GridSplitter en las columnas 1 y 3 de MainWindow.xaml); en «Hojas de cálculo», el panel de los apartados con la
/// suya (columna 1). Cada columna tiene su mínimo y su máximo en el XAML, y la de en medio (la vista previa o la hoja, con su
/// WebView2) toma lo que queda, así que se redimensiona sola mientras se arrastra (ShowsPreview en False: la línea de vista
/// previa de la barra quedaría detrás del WebView2). Al soltar la barra se guarda el ancho (AnchosDePaneles, en
/// %LOCALAPPDATA%\CadLink\paneles.json) y al abrir CadLink se pone el que se dejó. Doble clic en una barra: el ancho de siempre.
/// </para>
/// <para>
/// Y «Hoja 12 de 63» abajo de la vista previa: lo manda la página (GeneradorHtml.IndicadorDeHoja) cada vez que cambia la hoja que
/// más se ve (OnMemoriaVistaMensaje).
/// </para>
/// </remarks>
public partial class MainWindow
{
    // Los anchos de siempre (los del XAML).
    private const double MemoriaIzquierdaDeSiempre = 290;
    private const double MemoriaDerechaDeSiempre = 360;
    private const double HojasIzquierdaDeSiempre = 300;

    /// <summary>Pone los anchos que el usuario dejó la última vez. Se llama una vez desde el constructor.</summary>
    private void IniciarPaneles()
    {
        var anchos = AnchosDePaneles.Leer();
        PonerAncho(MemoriaColumnaIzquierda, AnchosDePaneles.Dentro(anchos, AnchosDePaneles.MemoriaIzquierda,
            MemoriaColumnaIzquierda.MinWidth, MemoriaColumnaIzquierda.MaxWidth));
        PonerAncho(MemoriaColumnaDerecha, AnchosDePaneles.Dentro(anchos, AnchosDePaneles.MemoriaDerecha,
            MemoriaColumnaDerecha.MinWidth, MemoriaColumnaDerecha.MaxWidth));
        PonerAncho(HojasColumnaIzquierda, AnchosDePaneles.Dentro(anchos, AnchosDePaneles.HojasIzquierda,
            HojasColumnaIzquierda.MinWidth, HojasColumnaIzquierda.MaxWidth));
    }

    private static void PonerAncho(ColumnDefinition columna, double? ancho)
    {
        if (ancho is { } a)
        {
            columna.Width = new GridLength(a);
        }
    }

    /// <summary>Se soltó una de las barras: se guardan los anchos de los tres paneles (el que se movió y los demás, como están).</summary>
    private void OnPanelAjustado(object sender, DragCompletedEventArgs e)
    {
        Guardar(MemoriaColumnaIzquierda, AnchosDePaneles.MemoriaIzquierda, MemoriaIzquierdaDeSiempre);
        Guardar(MemoriaColumnaDerecha, AnchosDePaneles.MemoriaDerecha, MemoriaDerechaDeSiempre);
        Guardar(HojasColumnaIzquierda, AnchosDePaneles.HojasIzquierda, HojasIzquierdaDeSiempre);

        static void Guardar(ColumnDefinition columna, string panel, double deSiempre)
        {
            // Una pestaña que no se ha mostrado tiene ActualWidth 0: se guarda lo que dice su Width (si es en píxeles).
            var ancho = columna.ActualWidth > 0 ? columna.ActualWidth : columna.Width.IsAbsolute ? columna.Width.Value : deSiempre;

            if (Math.Abs(ancho - deSiempre) < 0.5)
            {
                AnchosDePaneles.Olvidar(panel);
            }
            else
            {
                AnchosDePaneles.Guardar(panel, ancho);
            }
        }
    }

    private void OnMemoriaIzquierdaDeSiempre(object sender, MouseButtonEventArgs e) =>
        DeSiempre(MemoriaColumnaIzquierda, AnchosDePaneles.MemoriaIzquierda, MemoriaIzquierdaDeSiempre, e);

    private void OnMemoriaDerechaDeSiempre(object sender, MouseButtonEventArgs e) =>
        DeSiempre(MemoriaColumnaDerecha, AnchosDePaneles.MemoriaDerecha, MemoriaDerechaDeSiempre, e);

    private void OnHojasIzquierdaDeSiempre(object sender, MouseButtonEventArgs e) =>
        DeSiempre(HojasColumnaIzquierda, AnchosDePaneles.HojasIzquierda, HojasIzquierdaDeSiempre, e);

    private static void DeSiempre(ColumnDefinition columna, string panel, double ancho, MouseButtonEventArgs e)
    {
        columna.Width = new GridLength(ancho);
        AnchosDePaneles.Olvidar(panel);
        e.Handled = true;
    }

    /// <summary>La página de la vista previa avisa en qué hoja se está y cuántas lleva: «Hoja 12 de 63 · pág. 9» abajo de la vista.</summary>
    private void OnMemoriaVistaMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? texto;

        try
        {
            texto = GeneradorHtml.TextoDeLaHoja(e.WebMessageAsJson);
        }
        catch (ArgumentException)
        {
            return;
        }

        if (texto is not null)
        {
            MemoriaHojaText.Text = texto;
        }
    }
}
