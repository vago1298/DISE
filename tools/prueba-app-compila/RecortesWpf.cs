// ============================================================================
//  RECORTES DE WPF: lo que usa VentanaDiagramaInteraccion.cs, con la firma de WPF (.NET 8)
//
//  Cada tipo va en su espacio de nombres real y cada miembro con la firma documentada de WPF
//  (learn.microsoft.com, «System.Windows.*», .NET 8). WPF no trae anotaciones de nulos, así que
//  aquí tampoco (#nullable disable): pasar null a un parámetro de WPF no da advertencia, igual que
//  al compilar la App de verdad.
//
//  Solo están los miembros que la ventana usa. Si la ventana llega a usar otro, este proyecto no
//  compila hasta que se agregue aquí, con su firma revisada: así ninguna suposición sobre WPF pasa
//  sin que alguien la mire.
// ============================================================================

#nullable disable
#pragma warning disable CA1822, CA1052, IDE0051

using System.Globalization;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace System.Windows
{
    /// <summary>DependencyObject.</summary>
    public class DependencyObject
    {
    }

    /// <summary>DependencyProperty (solo se pasa como clave).</summary>
    public sealed class DependencyProperty
    {
    }

    /// <summary>Freezable : DependencyObject.</summary>
    public abstract class Freezable : DependencyObject
    {
        /// <summary>Freezable.Freeze().</summary>
        public void Freeze()
        {
        }

        /// <summary>Freezable.IsFrozen.</summary>
        public bool IsFrozen => false;
    }

    /// <summary>UIElement : Visual, IInputElement.</summary>
    public class UIElement : Media.Visual, IInputElement
    {
        /// <summary>UIElement.MouseDown.</summary>
        public event MouseButtonEventHandler MouseDown;

        /// <summary>UIElement.MouseUp.</summary>
        public event MouseButtonEventHandler MouseUp;

        /// <summary>UIElement.MouseMove.</summary>
        public event MouseEventHandler MouseMove;

        /// <summary>UIElement.LostMouseCapture.</summary>
        public event MouseEventHandler LostMouseCapture;

        /// <summary>UIElement.MouseWheel.</summary>
        public event MouseWheelEventHandler MouseWheel;

        /// <summary>UIElement.Visibility.</summary>
        public Visibility Visibility { get; set; }

        /// <summary>UIElement.IsEnabled.</summary>
        public bool IsEnabled { get; set; }

        /// <summary>UIElement.CaptureMouse().</summary>
        public bool CaptureMouse() => true;

        /// <summary>UIElement.ReleaseMouseCapture().</summary>
        public void ReleaseMouseCapture()
        {
        }

        /// <summary>UIElement.InvalidateVisual().</summary>
        public void InvalidateVisual()
        {
        }

        /// <summary>UIElement.OnRender(DrawingContext).</summary>
        protected virtual void OnRender(DrawingContext drawingContext)
        {
        }
    }

    /// <summary>FrameworkElement : UIElement.</summary>
    public class FrameworkElement : UIElement
    {
        /// <summary>FrameworkElement.ActualWidth.</summary>
        public double ActualWidth => 0;

        /// <summary>FrameworkElement.ActualHeight.</summary>
        public double ActualHeight => 0;

        /// <summary>FrameworkElement.Width.</summary>
        public double Width { get; set; }

        /// <summary>FrameworkElement.Height.</summary>
        public double Height { get; set; }

        /// <summary>FrameworkElement.MinWidth.</summary>
        public double MinWidth { get; set; }

        /// <summary>FrameworkElement.MinHeight.</summary>
        public double MinHeight { get; set; }

        /// <summary>FrameworkElement.MaxWidth.</summary>
        public double MaxWidth { get; set; }

        /// <summary>FrameworkElement.Margin.</summary>
        public Thickness Margin { get; set; }

        /// <summary>FrameworkElement.HorizontalAlignment.</summary>
        public HorizontalAlignment HorizontalAlignment { get; set; }

        /// <summary>FrameworkElement.VerticalAlignment.</summary>
        public VerticalAlignment VerticalAlignment { get; set; }

        /// <summary>FrameworkElement.ToolTip.</summary>
        public object ToolTip { get; set; }

        /// <summary>FrameworkElement.Style.</summary>
        public Style Style { get; set; }

        /// <summary>FrameworkElement.Cursor.</summary>
        public Cursor Cursor { get; set; }

        /// <summary>FrameworkElement.IsLoaded.</summary>
        public bool IsLoaded => false;

        /// <summary>FrameworkElement.Loaded.</summary>
        public event RoutedEventHandler Loaded;

        /// <summary>FrameworkElement.SizeChanged.</summary>
        public event SizeChangedEventHandler SizeChanged;

        /// <summary>FrameworkElement.TryFindResource(object).</summary>
        public object TryFindResource(object resourceKey) => null;

        /// <summary>FrameworkElement.SetResourceReference(DependencyProperty, object).</summary>
        public void SetResourceReference(DependencyProperty dp, object name)
        {
        }
    }

    /// <summary>Style.</summary>
    public class Style
    {
    }

    /// <summary>Window : ContentControl.</summary>
    public class Window : ContentControl
    {
        /// <summary>Window.Title.</summary>
        public string Title { get; set; }

        /// <summary>Window.WindowStartupLocation.</summary>
        public WindowStartupLocation WindowStartupLocation { get; set; }

        /// <summary>Window.ResizeMode.</summary>
        public ResizeMode ResizeMode { get; set; }

        /// <summary>Window.Owner.</summary>
        public Window Owner { get; set; }

        /// <summary>Window.ShowInTaskbar.</summary>
        public bool ShowInTaskbar { get; set; }

        /// <summary>Window.DialogResult.</summary>
        public bool? DialogResult { get; set; }

        /// <summary>Window.Show().</summary>
        public void Show()
        {
        }

        /// <summary>Window.ShowDialog().</summary>
        public bool? ShowDialog() => null;
    }

    /// <summary>Thickness.</summary>
    public struct Thickness
    {
        /// <summary>Thickness(double uniformLength).</summary>
        public Thickness(double uniformLength)
        {
        }

        /// <summary>Thickness(double left, double top, double right, double bottom).</summary>
        public Thickness(double left, double top, double right, double bottom)
        {
        }
    }

    /// <summary>Point.</summary>
    public struct Point
    {
        /// <summary>Point(double x, double y).</summary>
        public Point(double x, double y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Point.X.</summary>
        public double X { get; set; }

        /// <summary>Point.Y.</summary>
        public double Y { get; set; }
    }

    /// <summary>Rect.</summary>
    public struct Rect
    {
        /// <summary>Rect(double x, double y, double width, double height).</summary>
        public Rect(double x, double y, double width, double height)
        {
        }
    }

    /// <summary>GridLength.</summary>
    public struct GridLength
    {
        /// <summary>GridLength(double pixels).</summary>
        public GridLength(double pixels)
        {
        }

        /// <summary>GridLength(double value, GridUnitType type).</summary>
        public GridLength(double value, GridUnitType type)
        {
        }

        /// <summary>GridLength.Auto.</summary>
        public static GridLength Auto => default;
    }

    /// <summary>GridUnitType.</summary>
    public enum GridUnitType
    {
        /// <summary>Auto.</summary>
        Auto,

        /// <summary>Pixel.</summary>
        Pixel,

        /// <summary>Star.</summary>
        Star
    }

    /// <summary>HorizontalAlignment.</summary>
    public enum HorizontalAlignment
    {
        /// <summary>Left.</summary>
        Left,

        /// <summary>Center.</summary>
        Center,

        /// <summary>Right.</summary>
        Right,

        /// <summary>Stretch.</summary>
        Stretch
    }

    /// <summary>VerticalAlignment.</summary>
    public enum VerticalAlignment
    {
        /// <summary>Top.</summary>
        Top,

        /// <summary>Center.</summary>
        Center,

        /// <summary>Bottom.</summary>
        Bottom,

        /// <summary>Stretch.</summary>
        Stretch
    }

    /// <summary>TextWrapping.</summary>
    public enum TextWrapping
    {
        /// <summary>WrapWithOverflow.</summary>
        WrapWithOverflow,

        /// <summary>NoWrap.</summary>
        NoWrap,

        /// <summary>Wrap.</summary>
        Wrap
    }

    /// <summary>Visibility.</summary>
    public enum Visibility
    {
        /// <summary>Visible.</summary>
        Visible,

        /// <summary>Hidden.</summary>
        Hidden,

        /// <summary>Collapsed.</summary>
        Collapsed
    }

    /// <summary>WindowStartupLocation.</summary>
    public enum WindowStartupLocation
    {
        /// <summary>Manual.</summary>
        Manual,

        /// <summary>CenterScreen.</summary>
        CenterScreen,

        /// <summary>CenterOwner.</summary>
        CenterOwner
    }

    /// <summary>ResizeMode.</summary>
    public enum ResizeMode
    {
        /// <summary>NoResize.</summary>
        NoResize,

        /// <summary>CanMinimize.</summary>
        CanMinimize,

        /// <summary>CanResize.</summary>
        CanResize,

        /// <summary>CanResizeWithGrip.</summary>
        CanResizeWithGrip
    }

    /// <summary>FlowDirection.</summary>
    public enum FlowDirection
    {
        /// <summary>LeftToRight.</summary>
        LeftToRight,

        /// <summary>RightToLeft.</summary>
        RightToLeft
    }

    /// <summary>FontWeight.</summary>
    public struct FontWeight
    {
    }

    /// <summary>FontWeights.</summary>
    public static class FontWeights
    {
        /// <summary>FontWeights.Normal.</summary>
        public static FontWeight Normal => default;

        /// <summary>FontWeights.SemiBold.</summary>
        public static FontWeight SemiBold => default;

        /// <summary>FontWeights.Bold.</summary>
        public static FontWeight Bold => default;
    }

    /// <summary>FontStyle.</summary>
    public struct FontStyle
    {
    }

    /// <summary>FontStyles.</summary>
    public static class FontStyles
    {
        /// <summary>FontStyles.Normal.</summary>
        public static FontStyle Normal => default;
    }

    /// <summary>FontStretch.</summary>
    public struct FontStretch
    {
    }

    /// <summary>FontStretches.</summary>
    public static class FontStretches
    {
        /// <summary>FontStretches.Normal.</summary>
        public static FontStretch Normal => default;
    }

    /// <summary>RoutedEventArgs.</summary>
    public class RoutedEventArgs : EventArgs
    {
        /// <summary>RoutedEventArgs.Handled.</summary>
        public bool Handled { get; set; }
    }

    /// <summary>RoutedEventHandler.</summary>
    public delegate void RoutedEventHandler(object sender, RoutedEventArgs e);

    /// <summary>SizeChangedEventArgs.</summary>
    public class SizeChangedEventArgs : RoutedEventArgs
    {
    }

    /// <summary>SizeChangedEventHandler.</summary>
    public delegate void SizeChangedEventHandler(object sender, SizeChangedEventArgs e);

    /// <summary>MessageBoxButton.</summary>
    public enum MessageBoxButton
    {
        /// <summary>OK.</summary>
        OK,

        /// <summary>OKCancel.</summary>
        OKCancel,

        /// <summary>YesNoCancel.</summary>
        YesNoCancel,

        /// <summary>YesNo.</summary>
        YesNo
    }

    /// <summary>MessageBoxImage (los valores que usa la App).</summary>
    public enum MessageBoxImage
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Error.</summary>
        Error = 16,

        /// <summary>Warning.</summary>
        Warning = 48,

        /// <summary>Information.</summary>
        Information = 64
    }

    /// <summary>MessageBoxResult.</summary>
    public enum MessageBoxResult
    {
        /// <summary>None.</summary>
        None,

        /// <summary>OK.</summary>
        OK
    }

    /// <summary>MessageBox.</summary>
    public static class MessageBox
    {
        /// <summary>MessageBox.Show(Window, string, string, MessageBoxButton, MessageBoxImage).</summary>
        public static MessageBoxResult Show(Window owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon) =>
            MessageBoxResult.None;
    }
}

namespace System.Windows.Controls
{
    /// <summary>Control : FrameworkElement.</summary>
    public class Control : FrameworkElement
    {
        /// <summary>Control.BackgroundProperty.</summary>
        public static readonly DependencyProperty BackgroundProperty = new();

        /// <summary>Control.ForegroundProperty.</summary>
        public static readonly DependencyProperty ForegroundProperty = new();

        /// <summary>Control.Padding.</summary>
        public Thickness Padding { get; set; }

        /// <summary>Control.FontFamily.</summary>
        public FontFamily FontFamily { get; set; }

        /// <summary>Control.FontSize.</summary>
        public double FontSize { get; set; }
    }

    /// <summary>ContentControl : Control.</summary>
    public class ContentControl : Control
    {
        /// <summary>ContentControl.Content.</summary>
        public object Content { get; set; }
    }

    /// <summary>UIElementCollection.</summary>
    public class UIElementCollection
    {
        /// <summary>UIElementCollection.Add(UIElement) devuelve el índice.</summary>
        public int Add(UIElement element) => 0;
    }

    /// <summary>Panel : FrameworkElement.</summary>
    public abstract class Panel : FrameworkElement
    {
        /// <summary>Panel.Children.</summary>
        public UIElementCollection Children { get; } = new();
    }

    /// <summary>RowDefinition.</summary>
    public class RowDefinition
    {
        /// <summary>RowDefinition.Height.</summary>
        public GridLength Height { get; set; }
    }

    /// <summary>ColumnDefinition.</summary>
    public class ColumnDefinition
    {
        /// <summary>ColumnDefinition.Width.</summary>
        public GridLength Width { get; set; }
    }

    /// <summary>RowDefinitionCollection.</summary>
    public sealed class RowDefinitionCollection
    {
        /// <summary>RowDefinitionCollection.Add(RowDefinition).</summary>
        public void Add(RowDefinition value)
        {
        }
    }

    /// <summary>ColumnDefinitionCollection.</summary>
    public sealed class ColumnDefinitionCollection
    {
        /// <summary>ColumnDefinitionCollection.Add(ColumnDefinition).</summary>
        public void Add(ColumnDefinition value)
        {
        }
    }

    /// <summary>Grid : Panel.</summary>
    public class Grid : Panel
    {
        /// <summary>Grid.RowDefinitions.</summary>
        public RowDefinitionCollection RowDefinitions { get; } = new();

        /// <summary>Grid.ColumnDefinitions.</summary>
        public ColumnDefinitionCollection ColumnDefinitions { get; } = new();

        /// <summary>Grid.SetRow(UIElement, int).</summary>
        public static void SetRow(UIElement element, int value)
        {
        }

        /// <summary>Grid.SetColumn(UIElement, int).</summary>
        public static void SetColumn(UIElement element, int value)
        {
        }
    }

    /// <summary>Orientation.</summary>
    public enum Orientation
    {
        /// <summary>Horizontal.</summary>
        Horizontal,

        /// <summary>Vertical.</summary>
        Vertical
    }

    /// <summary>StackPanel : Panel.</summary>
    public class StackPanel : Panel
    {
        /// <summary>StackPanel.Orientation.</summary>
        public Orientation Orientation { get; set; }
    }

    /// <summary>WrapPanel : Panel.</summary>
    public class WrapPanel : Panel
    {
    }

    /// <summary>Dock.</summary>
    public enum Dock
    {
        /// <summary>Left.</summary>
        Left,

        /// <summary>Top.</summary>
        Top,

        /// <summary>Right.</summary>
        Right,

        /// <summary>Bottom.</summary>
        Bottom
    }

    /// <summary>DockPanel : Panel.</summary>
    public class DockPanel : Panel
    {
        /// <summary>DockPanel.SetDock(UIElement, Dock).</summary>
        public static void SetDock(UIElement element, Dock dock)
        {
        }
    }

    /// <summary>Border : Decorator : FrameworkElement.</summary>
    public class Border : FrameworkElement
    {
        /// <summary>Border.BorderBrushProperty.</summary>
        public static readonly DependencyProperty BorderBrushProperty = new();

        /// <summary>Border.BorderThickness.</summary>
        public Thickness BorderThickness { get; set; }

        /// <summary>Decorator.Child.</summary>
        public UIElement Child { get; set; }
    }

    /// <summary>TextBlock : FrameworkElement.</summary>
    public class TextBlock : FrameworkElement
    {
        /// <summary>TextBlock.ForegroundProperty.</summary>
        public static readonly DependencyProperty ForegroundProperty = new();

        /// <summary>TextBlock.Text.</summary>
        public string Text { get; set; }

        /// <summary>TextBlock.TextWrapping.</summary>
        public TextWrapping TextWrapping { get; set; }

        /// <summary>TextBlock.FontWeight.</summary>
        public FontWeight FontWeight { get; set; }

        /// <summary>TextBlock.FontSize.</summary>
        public double FontSize { get; set; }
    }

    /// <summary>ScrollBarVisibility.</summary>
    public enum ScrollBarVisibility
    {
        /// <summary>Disabled.</summary>
        Disabled,

        /// <summary>Auto.</summary>
        Auto,

        /// <summary>Hidden.</summary>
        Hidden,

        /// <summary>Visible.</summary>
        Visible
    }

    /// <summary>TextChangedEventArgs.</summary>
    public class TextChangedEventArgs : RoutedEventArgs
    {
    }

    /// <summary>TextChangedEventHandler.</summary>
    public delegate void TextChangedEventHandler(object sender, TextChangedEventArgs e);

    /// <summary>TextBox : TextBoxBase : Control.</summary>
    public class TextBox : Control
    {
        /// <summary>TextBox.Text.</summary>
        public string Text { get; set; }

        /// <summary>TextBoxBase.AcceptsReturn.</summary>
        public bool AcceptsReturn { get; set; }

        /// <summary>TextBoxBase.AcceptsTab.</summary>
        public bool AcceptsTab { get; set; }

        /// <summary>TextBox.TextWrapping.</summary>
        public TextWrapping TextWrapping { get; set; }

        /// <summary>TextBoxBase.VerticalScrollBarVisibility.</summary>
        public ScrollBarVisibility VerticalScrollBarVisibility { get; set; }

        /// <summary>TextBoxBase.HorizontalScrollBarVisibility.</summary>
        public ScrollBarVisibility HorizontalScrollBarVisibility { get; set; }

        /// <summary>TextBoxBase.TextChanged.</summary>
        public event TextChangedEventHandler TextChanged;
    }

    /// <summary>ScrollViewer : ContentControl.</summary>
    public class ScrollViewer : ContentControl
    {
        /// <summary>ScrollViewer.VerticalScrollBarVisibility.</summary>
        public ScrollBarVisibility VerticalScrollBarVisibility { get; set; }

        /// <summary>ScrollViewer.HorizontalScrollBarVisibility.</summary>
        public ScrollBarVisibility HorizontalScrollBarVisibility { get; set; }
    }

    /// <summary>Button : ButtonBase : ContentControl.</summary>
    public class Button : ContentControl
    {
        /// <summary>ButtonBase.Click.</summary>
        public event RoutedEventHandler Click;

        /// <summary>Button.IsDefault.</summary>
        public bool IsDefault { get; set; }

        /// <summary>Button.IsCancel.</summary>
        public bool IsCancel { get; set; }
    }

    /// <summary>CheckBox : ToggleButton : ButtonBase : ContentControl.</summary>
    public class CheckBox : ContentControl
    {
        /// <summary>ToggleButton.IsChecked.</summary>
        public bool? IsChecked { get; set; }

        /// <summary>ToggleButton.Checked.</summary>
        public event RoutedEventHandler Checked;

        /// <summary>ToggleButton.Unchecked.</summary>
        public event RoutedEventHandler Unchecked;
    }

    /// <summary>ItemCollection.</summary>
    public sealed class ItemCollection
    {
        /// <summary>ItemCollection.Add(object) devuelve el índice.</summary>
        public int Add(object newItem) => 0;

        /// <summary>ItemCollection.Clear().</summary>
        public void Clear()
        {
        }
    }

    /// <summary>SelectionChangedEventArgs.</summary>
    public class SelectionChangedEventArgs : RoutedEventArgs
    {
    }

    /// <summary>SelectionChangedEventHandler.</summary>
    public delegate void SelectionChangedEventHandler(object sender, SelectionChangedEventArgs e);

    /// <summary>ComboBox : Selector : ItemsControl : Control.</summary>
    public class ComboBox : Control
    {
        /// <summary>ItemsControl.Items.</summary>
        public ItemCollection Items { get; } = new();

        /// <summary>Selector.SelectedIndex.</summary>
        public int SelectedIndex { get; set; }

        /// <summary>Selector.SelectionChanged.</summary>
        public event SelectionChangedEventHandler SelectionChanged;
    }
}

namespace System.Windows.Input
{
    /// <summary>IInputElement.</summary>
    public interface IInputElement
    {
    }

    /// <summary>MouseEventArgs : InputEventArgs : RoutedEventArgs.</summary>
    public class MouseEventArgs : RoutedEventArgs
    {
        /// <summary>MouseEventArgs.GetPosition(IInputElement).</summary>
        public Point GetPosition(IInputElement relativeTo) => default;
    }

    /// <summary>MouseButtonEventArgs : MouseEventArgs.</summary>
    public class MouseButtonEventArgs : MouseEventArgs
    {
        /// <summary>MouseButtonEventArgs.ChangedButton.</summary>
        public MouseButton ChangedButton => MouseButton.Left;

        /// <summary>MouseButtonEventArgs.ClickCount.</summary>
        public int ClickCount => 1;
    }

    /// <summary>MouseWheelEventArgs : MouseEventArgs.</summary>
    public class MouseWheelEventArgs : MouseEventArgs
    {
        /// <summary>MouseWheelEventArgs.Delta.</summary>
        public int Delta => 0;
    }

    /// <summary>MouseEventHandler.</summary>
    public delegate void MouseEventHandler(object sender, MouseEventArgs e);

    /// <summary>MouseButtonEventHandler.</summary>
    public delegate void MouseButtonEventHandler(object sender, MouseButtonEventArgs e);

    /// <summary>MouseWheelEventHandler.</summary>
    public delegate void MouseWheelEventHandler(object sender, MouseWheelEventArgs e);

    /// <summary>MouseButton.</summary>
    public enum MouseButton
    {
        /// <summary>Left.</summary>
        Left,

        /// <summary>Middle.</summary>
        Middle,

        /// <summary>Right.</summary>
        Right,

        /// <summary>XButton1.</summary>
        XButton1,

        /// <summary>XButton2.</summary>
        XButton2
    }

    /// <summary>Cursor.</summary>
    public sealed class Cursor
    {
    }

    /// <summary>Cursors.</summary>
    public static class Cursors
    {
        /// <summary>Cursors.Arrow.</summary>
        public static Cursor Arrow => null;

        /// <summary>Cursors.Hand.</summary>
        public static Cursor Hand => null;

        /// <summary>Cursors.Wait.</summary>
        public static Cursor Wait => null;
    }

    /// <summary>Mouse.</summary>
    public static class Mouse
    {
        /// <summary>Mouse.OverrideCursor.</summary>
        public static Cursor OverrideCursor { get; set; }
    }
}

namespace System.Windows.Media
{
    /// <summary>Visual : DependencyObject.</summary>
    public abstract class Visual : DependencyObject
    {
    }

    /// <summary>Brush : Animatable : Freezable.</summary>
    public abstract class Brush : Freezable
    {
    }

    /// <summary>SolidColorBrush : Brush.</summary>
    public sealed class SolidColorBrush : Brush
    {
        /// <summary>SolidColorBrush(Color).</summary>
        public SolidColorBrush(Color color)
        {
        }
    }

    /// <summary>Brushes.</summary>
    public static class Brushes
    {
        /// <summary>Brushes.White.</summary>
        public static SolidColorBrush White => null;
    }

    /// <summary>Color.</summary>
    public struct Color
    {
        /// <summary>Color.FromArgb(byte, byte, byte, byte).</summary>
        public static Color FromArgb(byte a, byte r, byte g, byte b) => default;
    }

    /// <summary>PenLineJoin.</summary>
    public enum PenLineJoin
    {
        /// <summary>Miter.</summary>
        Miter,

        /// <summary>Bevel.</summary>
        Bevel,

        /// <summary>Round.</summary>
        Round
    }

    /// <summary>PenLineCap.</summary>
    public enum PenLineCap
    {
        /// <summary>Flat.</summary>
        Flat,

        /// <summary>Square.</summary>
        Square,

        /// <summary>Round.</summary>
        Round,

        /// <summary>Triangle.</summary>
        Triangle
    }

    /// <summary>DashStyle : Animatable.</summary>
    public sealed class DashStyle : Freezable
    {
        /// <summary>DashStyle(IEnumerable&lt;double&gt; dashes, double offset).</summary>
        public DashStyle(IEnumerable<double> dashes, double offset)
        {
        }
    }

    /// <summary>Pen : Animatable.</summary>
    public sealed class Pen : Freezable
    {
        /// <summary>Pen(Brush, double).</summary>
        public Pen(Brush brush, double thickness)
        {
        }

        /// <summary>Pen.LineJoin.</summary>
        public PenLineJoin LineJoin { get; set; }

        /// <summary>Pen.StartLineCap.</summary>
        public PenLineCap StartLineCap { get; set; }

        /// <summary>Pen.EndLineCap.</summary>
        public PenLineCap EndLineCap { get; set; }

        /// <summary>Pen.DashStyle.</summary>
        public DashStyle DashStyle { get; set; }
    }

    /// <summary>Geometry : Animatable.</summary>
    public abstract class Geometry : Freezable
    {
    }

    /// <summary>StreamGeometryContext.</summary>
    public abstract class StreamGeometryContext : IDisposable
    {
        /// <summary>StreamGeometryContext.BeginFigure(Point, bool, bool).</summary>
        public abstract void BeginFigure(Point startPoint, bool isFilled, bool isClosed);

        /// <summary>StreamGeometryContext.PolyLineTo(IList&lt;Point&gt;, bool, bool).</summary>
        public abstract void PolyLineTo(IList<Point> points, bool isStroked, bool isSmoothJoin);

        /// <summary>IDisposable.Dispose (cierra el contexto).</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>StreamGeometry : Geometry.</summary>
    public sealed class StreamGeometry : Geometry
    {
        /// <summary>StreamGeometry.Open().</summary>
        public StreamGeometryContext Open() => null;
    }

    /// <summary>FontFamily.</summary>
    public class FontFamily
    {
        /// <summary>FontFamily(string).</summary>
        public FontFamily(string familyName)
        {
        }
    }

    /// <summary>Typeface.</summary>
    public class Typeface
    {
        /// <summary>Typeface(FontFamily, FontStyle, FontWeight, FontStretch).</summary>
        public Typeface(FontFamily fontFamily, FontStyle style, FontWeight weight, FontStretch stretch)
        {
        }
    }

    /// <summary>FormattedText.</summary>
    public class FormattedText
    {
        /// <summary>FormattedText(string, CultureInfo, FlowDirection, Typeface, double, Brush, double pixelsPerDip).</summary>
        public FormattedText(string textToFormat, CultureInfo culture, FlowDirection flowDirection, Typeface typeface, double emSize, Brush foreground,
            double pixelsPerDip)
        {
        }

        /// <summary>FormattedText.WidthIncludingTrailingWhitespace.</summary>
        public double WidthIncludingTrailingWhitespace => 0;

        /// <summary>FormattedText.Height.</summary>
        public double Height => 0;
    }

    /// <summary>DrawingContext.</summary>
    public abstract class DrawingContext : IDisposable
    {
        /// <summary>DrawingContext.DrawRectangle(Brush, Pen, Rect).</summary>
        public abstract void DrawRectangle(Brush brush, Pen pen, Rect rectangle);

        /// <summary>DrawingContext.DrawGeometry(Brush, Pen, Geometry).</summary>
        public abstract void DrawGeometry(Brush brush, Pen pen, Geometry geometry);

        /// <summary>DrawingContext.DrawLine(Pen, Point, Point).</summary>
        public abstract void DrawLine(Pen pen, Point point0, Point point1);

        /// <summary>DrawingContext.DrawEllipse(Brush, Pen, Point, double, double).</summary>
        public abstract void DrawEllipse(Brush brush, Pen pen, Point center, double radiusX, double radiusY);

        /// <summary>DrawingContext.DrawText(FormattedText, Point).</summary>
        public abstract void DrawText(FormattedText formattedText, Point origin);

        /// <summary>IDisposable.Dispose (cierra el contexto).</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>DpiScale.</summary>
    public struct DpiScale
    {
        /// <summary>DpiScale.PixelsPerDip.</summary>
        public double PixelsPerDip => 1;
    }

    /// <summary>VisualTreeHelper.</summary>
    public static class VisualTreeHelper
    {
        /// <summary>VisualTreeHelper.GetDpi(Visual).</summary>
        public static DpiScale GetDpi(Visual visual) => default;
    }

    /// <summary>DrawingVisual : ContainerVisual : Visual.</summary>
    public class DrawingVisual : Visual
    {
        /// <summary>DrawingVisual.RenderOpen().</summary>
        public DrawingContext RenderOpen() => null;
    }

    /// <summary>VisualBrush : TileBrush : Brush.</summary>
    public sealed class VisualBrush : Brush
    {
        /// <summary>VisualBrush(Visual).</summary>
        public VisualBrush(Visual visual)
        {
        }
    }

    /// <summary>PixelFormat.</summary>
    public struct PixelFormat
    {
    }

    /// <summary>PixelFormats.</summary>
    public static class PixelFormats
    {
        /// <summary>PixelFormats.Pbgra32.</summary>
        public static PixelFormat Pbgra32 => default;
    }
}

namespace System.Windows.Media.Imaging
{
    /// <summary>BitmapSource : ImageSource.</summary>
    public abstract class BitmapSource : Freezable
    {
    }

    /// <summary>RenderTargetBitmap : BitmapSource.</summary>
    public sealed class RenderTargetBitmap : BitmapSource
    {
        /// <summary>RenderTargetBitmap(int, int, double, double, PixelFormat).</summary>
        public RenderTargetBitmap(int pixelWidth, int pixelHeight, double dpiX, double dpiY, PixelFormat pixelFormat)
        {
        }

        /// <summary>RenderTargetBitmap.Render(Visual).</summary>
        public void Render(Visual visual)
        {
        }
    }

    /// <summary>BitmapFrame : BitmapSource.</summary>
    public abstract class BitmapFrame : BitmapSource
    {
        /// <summary>BitmapFrame.Create(BitmapSource).</summary>
        public static BitmapFrame Create(BitmapSource source) => null;
    }

    /// <summary>BitmapEncoder.</summary>
    public abstract class BitmapEncoder
    {
        /// <summary>BitmapEncoder.Frames.</summary>
        public IList<BitmapFrame> Frames { get; set; } = new List<BitmapFrame>();

        /// <summary>BitmapEncoder.Save(Stream).</summary>
        public void Save(Stream stream)
        {
        }
    }

    /// <summary>PngBitmapEncoder : BitmapEncoder.</summary>
    public sealed class PngBitmapEncoder : BitmapEncoder
    {
    }
}

namespace Microsoft.Win32
{
    /// <summary>SaveFileDialog : FileDialog : CommonDialog.</summary>
    public sealed class SaveFileDialog
    {
        /// <summary>FileDialog.Title.</summary>
        public string Title { get; set; }

        /// <summary>FileDialog.Filter.</summary>
        public string Filter { get; set; }

        /// <summary>FileDialog.FileName.</summary>
        public string FileName { get; set; }

        /// <summary>FileDialog.DefaultExt.</summary>
        public string DefaultExt { get; set; }

        /// <summary>FileDialog.AddExtension.</summary>
        public bool AddExtension { get; set; }

        /// <summary>SaveFileDialog.OverwritePrompt.</summary>
        public bool OverwritePrompt { get; set; }

        /// <summary>CommonDialog.ShowDialog(Window).</summary>
        public bool? ShowDialog(System.Windows.Window owner) => null;
    }
}
