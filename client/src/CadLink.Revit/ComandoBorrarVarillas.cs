using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;

namespace CadLink.Revit;

/// <summary>
/// El boton <b>Borrar varillas</b>: un renglon por tipo de armadura del modelo, con cuantas varillas
/// tiene; se marcan los tipos -o «Marcar todas»- y se borran. Con piezas seleccionadas, solo las suyas.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoBorrarVarillas : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData?.Application?.ActiveUIDocument;
        var doc = uidoc?.Document;

        if (uidoc is null || doc is null)
        {
            message = "Abre un proyecto de Revit.";
            return Result.Failed;
        }

        if (doc.IsFamilyDocument)
        {
            TaskDialog.Show("CadLink", "Las varillas se borran en un PROYECTO, no en el editor de familias.");
            return Result.Cancelled;
        }

        // Lo seleccionado: varillas sueltas o piezas que las alojan.
        var seleccion = uidoc.Selection.GetElementIds().Select(id => id.Value).ToHashSet();
        var todas = BorrarVarillas.Varillas(doc, null);
        var deSeleccion = seleccion.Count > 0 ? BorrarVarillas.Varillas(doc, seleccion) : new List<Rebar>();

        if (todas.Count == 0)
        {
            TaskDialog.Show("CadLink", "El modelo no tiene varillas.");
            return Result.Cancelled;
        }

        // ---- El cuadro ----
        var raiz = new DockPanel { Margin = new Thickness(12) };
        var titulo = new TextBlock
        {
            Text = "Elige de que piezas y marca los tipos de varilla que quieres borrar:",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var lista = new StackPanel();
        var casillas = new List<(CheckBox Casilla, BorrarVarillas.TipoEnUso Tipo)>();
        var resumen = new TextBlock { Foreground = System.Windows.Media.Brushes.DimGray, Margin = new Thickness(0, 8, 0, 8), TextWrapping = TextWrapping.Wrap };

        var soloCadLink = new CheckBox { Content = "Solo las que puso CadLink (las puestas a mano no se tocan)", IsChecked = false, Margin = new Thickness(0, 4, 0, 0) };
        var soloSeleccion = new CheckBox
        {
            Content = $"Solo las de lo seleccionado ({deSeleccion.Count} varilla(s))",
            IsChecked = deSeleccion.Count > 0,
            IsEnabled = deSeleccion.Count > 0,
            Margin = new Thickness(0, 4, 0, 0)
        };

        // DE QUE PIEZAS: todas (la general), solo las de Structural Framing o solo las de Structural Columns.
        var deTodas = new RadioButton { Content = "Todas las varillas del modelo", IsChecked = true, GroupName = "anfitrion", Margin = new Thickness(0, 2, 0, 2) };
        var deFraming = new RadioButton { Content = "Solo las de trabes (Structural Framing)", GroupName = "anfitrion", Margin = new Thickness(0, 2, 0, 2) };
        var deColumns = new RadioButton { Content = "Solo las de columnas (Structural Columns)", GroupName = "anfitrion", Margin = new Thickness(0, 2, 0, 2) };

        BorrarVarillas.Anfitrion Cual() =>
            deFraming.IsChecked == true ? BorrarVarillas.Anfitrion.Framing
            : deColumns.IsChecked == true ? BorrarVarillas.Anfitrion.Columns
            : BorrarVarillas.Anfitrion.Todas;

        List<Rebar> Alcance() => BorrarVarillas.DeAnfitrion(doc, soloSeleccion.IsChecked == true ? deSeleccion : todas, Cual());

        List<Rebar> ABorrar() => BorrarVarillas.Elegidas(
            Alcance(),
            casillas.Where(c => c.Casilla.IsChecked == true).Select(c => c.Tipo.Id).ToHashSet(),
            soloCadLink.IsChecked == true);

        var borrar = new Button { Content = "Borrar", Padding = new Thickness(18, 5, 18, 5), Margin = new Thickness(0, 0, 8, 0) };

        void Refrescar()
        {
            var n = ABorrar().Count;
            resumen.Text = n == 0 ? "Marca al menos un tipo." : $"Se van a borrar {n} varilla(s). Un Ctrl+Z las regresa.";
            borrar.IsEnabled = n > 0;
        }

        void Llenar()
        {
            var antes = casillas.Where(c => c.Casilla.IsChecked == true).Select(c => c.Tipo.Id).ToHashSet();
            lista.Children.Clear();
            casillas.Clear();

            foreach (var t in BorrarVarillas.Tipos(doc, Alcance()))
            {
                var c = new CheckBox
                {
                    Content = $"{t.Nombre}   ({t.Todas} varilla(s), {t.DeCadLink} de CadLink)",
                    IsChecked = antes.Contains(t.Id),
                    Margin = new Thickness(0, 2, 0, 2)
                };
                c.Checked += (_, _) => Refrescar();
                c.Unchecked += (_, _) => Refrescar();
                casillas.Add((c, t));
                lista.Children.Add(c);
            }

            Refrescar();
        }

        soloCadLink.Checked += (_, _) => Refrescar();
        soloCadLink.Unchecked += (_, _) => Refrescar();
        deTodas.Checked += (_, _) => Llenar();
        deFraming.Checked += (_, _) => Llenar();
        deColumns.Checked += (_, _) => Llenar();
        soloSeleccion.Checked += (_, _) => Llenar();
        soloSeleccion.Unchecked += (_, _) => Llenar();

        var marcar = new Button { Content = "Marcar todas", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        marcar.Click += (_, _) =>
        {
            var si = !casillas.All(c => c.Casilla.IsChecked == true);

            foreach (var (c, _) in casillas)
            {
                c.IsChecked = si;
            }

            Refrescar();
        };

        var cancelar = new Button { Content = "Cancelar", Padding = new Thickness(14, 5, 14, 5), IsCancel = true };

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        botones.Children.Add(marcar);
        botones.Children.Add(borrar);
        botones.Children.Add(cancelar);

        var opciones = new StackPanel();
        opciones.Children.Add(deTodas);
        opciones.Children.Add(deFraming);
        opciones.Children.Add(deColumns);
        opciones.Children.Add(soloCadLink);
        opciones.Children.Add(soloSeleccion);
        opciones.Children.Add(resumen);

        DockPanel.SetDock(titulo, Dock.Top);
        DockPanel.SetDock(botones, Dock.Bottom);
        DockPanel.SetDock(opciones, Dock.Bottom);
        raiz.Children.Add(titulo);
        raiz.Children.Add(botones);
        raiz.Children.Add(opciones);
        raiz.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var ventana = new Window
        {
            Title = "Borrar varillas: CadLink",
            Content = raiz,
            Width = 620,
            Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };

        borrar.Click += (_, _) => ventana.DialogResult = true;

        try
        {
            var asa = commandData!.Application?.MainWindowHandle;

            if (asa is not null)
            {
                new WindowInteropHelper(ventana).Owner = asa.Value;
            }
        }
        catch (Exception)
        {
            // Cosmetico.
        }

        Llenar();

        if (ventana.ShowDialog() != true)
        {
            return Result.Cancelled;
        }

        var elegidas = ABorrar();
        var (borradas, error) = BorrarVarillas.Borrar(doc, elegidas);

        TaskDialog.Show("CadLink", borradas < 0
            ? "No se borraron las varillas: " + error
            : $"Se borraron {borradas} varilla(s).\n\nUn Ctrl+Z las regresa.");

        return borradas < 0 ? Result.Failed : Result.Succeeded;
    }
}
