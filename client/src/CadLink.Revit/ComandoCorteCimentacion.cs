using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadLink.Revit.Nucleo;

// WPF y la Revit API tienen tipos con el MISMO nombre. Aqui se usan los de WPF.
using Grid = System.Windows.Controls.Grid;
using TextBox = System.Windows.Controls.TextBox;

namespace CadLink.Revit;

/// <summary>
/// El boton <b>Corte de cimentación</b>: un corte por cada TIPO de zapata corrida (Floor), con el
/// terreno hasta la profundidad que se escriba, la plantilla, las cotas, las notas y el titulo.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class ComandoCorteCimentacion : IExternalCommand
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
            TaskDialog.Show("CadLink", "Los cortes se hacen en un PROYECTO, no en el editor de familias.");
            return Result.Cancelled;
        }

        var zapatas = CorteCimentacion.Zapatas(doc);

        if (zapatas.Count == 0)
        {
            TaskDialog.Show("CadLink", "No encontré zapatas corridas: Floors que alojen varillas o cuyo tipo diga ZAPATA o ZC.\n\n"
                                       + "Ármalas antes con «Armar cimentación» o «Armar losas».");
            return Result.Cancelled;
        }

        // ---- El cuadro: un renglon por tipo ----
        var filas = new List<(CheckBox Crear, TextBox Desplante, TextBox Nombre, string Tipo, Element Zapata)>();
        var reja = new Grid { Margin = new Thickness(0, 8, 0, 8) };

        foreach (var ancho in new[] { 50.0, 240, 60, 110, 0 })
        {
            reja.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = ancho > 0 ? new GridLength(ancho) : new GridLength(1, GridUnitType.Star)
            });
        }

        void Celda(UIElement e, int fila, int col)
        {
            Grid.SetRow(e, fila);
            Grid.SetColumn(e, col);
            reja.Children.Add(e);
        }

        reja.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var encabezados = new[] { "Crear", "Tipo de zapata (Floor)", "Piezas", "Desplante (m)", "Nombre del corte" };

        for (var i = 0; i < encabezados.Length; i++)
        {
            Celda(new TextBlock { Text = encabezados[i], FontWeight = FontWeights.SemiBold, Margin = new Thickness(4) }, 0, i);
        }

        for (var i = 0; i < zapatas.Count; i++)
        {
            var (tipo, zapata, piezas) = zapatas[i];
            reja.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var crear = new CheckBox { IsChecked = true, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var desplante = new TextBox { Text = "1.20", Margin = new Thickness(4, 2, 4, 2) };
            var nombre = new TextBox { Text = $"Corte cimentación {tipo}", Margin = new Thickness(4, 2, 4, 2) };

            Celda(crear, i + 1, 0);
            Celda(new TextBlock { Text = tipo, Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center }, i + 1, 1);
            Celda(new TextBlock { Text = piezas.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center }, i + 1, 2);
            Celda(desplante, i + 1, 3);
            Celda(nombre, i + 1, 4);
            filas.Add((crear, desplante, nombre, tipo, zapata));
        }

        var plantilla = new TextBox { Text = "5", Width = 60, Margin = new Thickness(6, 0, 0, 0) };
        var plantillaFila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        plantillaFila.Children.Add(new TextBlock { Text = "Plantilla de concreto pobre (cm):", VerticalAlignment = VerticalAlignment.Center });
        plantillaFila.Children.Add(plantilla);

        var actualizar = new CheckBox
        {
            Content = "Actualizar los cortes que ya existen con ese nombre (se rehacen en su misma hoja; lo dibujado a mano en ellos se pierde)",
            IsChecked = true,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var nota = new TextBlock
        {
            Text = "Desplante: del nivel del terreno al fondo de la zapata. El corte va a media zapata, perpendicular a su eje, a 1:10.",
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var crearBoton = new Button { Content = "Crear cortes", Padding = new Thickness(18, 5, 18, 5), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancelar = new Button { Content = "Cancelar", Padding = new Thickness(14, 5, 14, 5), IsCancel = true };
        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        botones.Children.Add(crearBoton);
        botones.Children.Add(cancelar);

        var abajo = new StackPanel();
        abajo.Children.Add(plantillaFila);
        abajo.Children.Add(actualizar);
        abajo.Children.Add(nota);

        var raiz = new DockPanel { Margin = new Thickness(12) };
        var titulo = new TextBlock { Text = "Un corte de cimentación por cada tipo de zapata corrida:", FontSize = 14, FontWeight = FontWeights.SemiBold };
        DockPanel.SetDock(titulo, Dock.Top);
        DockPanel.SetDock(botones, Dock.Bottom);
        DockPanel.SetDock(abajo, Dock.Bottom);
        raiz.Children.Add(titulo);
        raiz.Children.Add(botones);
        raiz.Children.Add(abajo);
        raiz.Children.Add(new ScrollViewer { Content = reja, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var ventana = new Window
        {
            Title = "Corte de cimentación: CadLink",
            Content = raiz,
            Width = 820,
            Height = 480,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };

        crearBoton.Click += (_, _) => ventana.DialogResult = true;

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

        if (ventana.ShowDialog() != true)
        {
            return Result.Cancelled;
        }

        static double? Numero(string s) =>
            double.TryParse((s ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

        var pedidos = new List<CorteCimentacion.Pedido>();
        var malos = new List<string>();

        foreach (var (crear, desplante, nombre, tipo, zapata) in filas.Where(f => f.Crear.IsChecked == true))
        {
            if (Numero(desplante.Text) is not { } d || d <= 0 || d > 10)
            {
                malos.Add(tipo);
                continue;
            }

            var n = nombre.Text.Trim().Length > 0 ? nombre.Text.Trim() : $"Corte cimentación {tipo}";
            pedidos.Add(new CorteCimentacion.Pedido(zapata, tipo, n, d));
        }

        if (pedidos.Count == 0)
        {
            TaskDialog.Show("CadLink", malos.Count > 0 ? "Revisa el desplante de: " + string.Join(", ", malos) : "No marcaste ningún tipo.");
            return Result.Cancelled;
        }

        var plantillaM = (Numero(plantilla.Text) ?? 5) / 100;
        var (r, vistas) = CorteCimentacion.Crear(doc, pedidos, Math.Max(0, plantillaM), actualizar.IsChecked == true);

        if (vistas.Count > 0)
        {
            try
            {
                uidoc.ActiveView = vistas[0];
            }
            catch (Exception)
            {
                // Queda en el navegador.
            }
        }

        var sb = new StringBuilder();
        sb.Append("Cortes de cimentación creados: ").Append(vistas.Count).AppendLine();

        if (malos.Count > 0)
        {
            sb.AppendLine("Sin crear, por su desplante: " + string.Join(", ", malos));
        }

        if (r.Avisos.Count > 0)
        {
            sb.AppendLine().AppendLine(Agrupador.Texto(r.Avisos, 6, "Hay algo que decir de"));
        }

        if (r.Errores.Count > 0)
        {
            sb.AppendLine().AppendLine(Agrupador.Texto(r.Errores));
        }

        TaskDialog.Show("CadLink", sb.ToString());
        return Result.Succeeded;
    }
}
