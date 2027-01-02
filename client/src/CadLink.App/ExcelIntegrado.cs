using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CadLink.App;

/// <summary>
/// Excel DENTRO de la ventana de CadLink: la ventana de Excel se vuelve hija de este control.
/// </summary>
/// <remarks>
/// <para>
/// Es el mismo Excel (el motor de CadLink, o el del usuario si ya tenia el libro abierto): las
/// formulas, las graficas, los botones de las macros, los controles de opcion y los cuadros que
/// abren las macros funcionan como siempre, sin otra ventana. Lo que se escribe aqui lo lee la
/// memoria en vivo, igual que antes.
/// </para>
/// <para>
/// Se hace con SetParent: a la ventana de Excel se le quitan el marco y la barra de titulo, se
/// vuelve WS_CHILD de un contenedor propio y se acomoda al tamaño del control. Al quitar el
/// control (o al cerrar CadLink) se le regresan su estilo y su lugar en el escritorio.
/// </para>
/// </remarks>
public sealed class ExcelIntegrado : HwndHost
{
    private const int GWL_STYLE = -16;
    private const long WS_CHILD = 0x40000000L, WS_VISIBLE = 0x10000000L, WS_CLIPCHILDREN = 0x02000000L, WS_CLIPSIBLINGS = 0x04000000L;
    private const long WS_CAPTION = 0x00C00000L, WS_THICKFRAME = 0x00040000L, WS_SYSMENU = 0x00080000L,
                       WS_MINIMIZEBOX = 0x00020000L, WS_MAXIMIZEBOX = 0x00010000L, WS_POPUP = 0x80000000L;
    private const uint SWP_NOZORDER = 0x0004, SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040, SWP_NOACTIVATE = 0x0010;

    private readonly IntPtr _excel;
    private IntPtr _contenedor;
    private long _estiloOriginal;
    private bool _metida;

    public ExcelIntegrado(IntPtr ventanaExcel)
    {
        _excel = ventanaExcel;
    }

    public IntPtr VentanaExcel => _excel;

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        _contenedor = CreateWindowEx(0, "static", string.Empty,
            (int)(WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS), 0, 0, 100, 100,
            hwndParent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Meter();
        return new HandleRef(this, _contenedor);
    }

    private void Meter()
    {
        if (_metida || _excel == IntPtr.Zero || _contenedor == IntPtr.Zero)
        {
            return;
        }

        _estiloOriginal = (uint)GetWindowLong(_excel, GWL_STYLE);
        var estilo = (_estiloOriginal & ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_POPUP)) | WS_CHILD | WS_VISIBLE;
        SetWindowLong(_excel, GWL_STYLE, unchecked((int)(uint)estilo));
        SetParent(_excel, _contenedor);
        _metida = true;
        Acomodar();
    }

    /// <summary>Regresa Excel al escritorio con su estilo (se llama antes de quitar el control).</summary>
    public void Soltar(bool ocultar = false)
    {
        if (!_metida)
        {
            return;
        }

        _metida = false;

        try
        {
            if (ocultar)
            {
                ShowWindow(_excel, 0);   // SW_HIDE: otra ventana de Excel toma su lugar
            }

            SetParent(_excel, IntPtr.Zero);
            SetWindowLong(_excel, GWL_STYLE, unchecked((int)(uint)_estiloOriginal));
            SetWindowPos(_excel, IntPtr.Zero, 80, 80, 1100, 750, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_NOACTIVATE);
        }
        catch (Exception ex) when (ex is ExternalException or EntryPointNotFoundException)
        {
        }
    }

    private void Acomodar()
    {
        if (!_metida || _contenedor == IntPtr.Zero)
        {
            return;
        }

        GetClientRect(_contenedor, out var r);
        SetWindowPos(_excel, IntPtr.Zero, 0, 0, Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top),
            SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    }

    protected override void OnWindowPositionChanged(Rect rcBoundingBox)
    {
        base.OnWindowPositionChanged(rcBoundingBox);
        Acomodar();
    }

    /// <summary>El foco del teclado a Excel (al hacer clic en el control).</summary>
    public void Enfocar()
    {
        if (_metida)
        {
            SetFocus(_excel);
        }
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        Soltar();
        DestroyWindow(hwnd.Handle);
        _contenedor = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);

    // El estilo cabe en 32 bits: GetWindowLong sirve igual en 32 y 64 bits.
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int cmd);
}
