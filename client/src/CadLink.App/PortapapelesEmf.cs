using System.Runtime.InteropServices;

namespace CadLink.App;

/// <summary>
/// Lee del portapapeles el dibujo vectorial (EMF) que deja Excel con Range.CopyPicture(xlPicture).
/// </summary>
/// <remarks>
/// <para>
/// Es el mismo dibujo que se pega en Word con «Pegar como imagen», y es lo que hace que los
/// calculos se vean nitidos en el Word con cualquier zoom (ver CadLink.Memorias.Salida.
/// ImagenVectorial). Antes CadLink lo pegaba en un grafico temporal y lo exportaba a PNG: el PNG
/// se sigue haciendo para la vista previa, pero el Word lleva el EMF.
/// </para>
/// <para>
/// Se usa la API de Windows directamente (OpenClipboard / GetClipboardData(CF_ENHMETAFILE) /
/// GetEnhMetaFileBits) y no el portapapeles de WPF: el de WPF necesita el hilo de la ventana y
/// con los dibujos de Excel a veces entrega vacio. Excel puede entregar el dibujo «al pedirlo»
/// (render diferido): GetClipboardData se lo pide a Excel, que corre en su propio proceso, asi que
/// no hay bloqueo mientras CadLink no este esperando a Excel en ese momento.
/// </para>
/// <para>
/// Si el portapapeles esta ocupado por otro programa se reintenta unas veces; si no se puede,
/// devuelve null y el Word usa el PNG, como antes. El handle es del portapapeles: no se borra.
/// </para>
/// </remarks>
internal static class PortapapelesEmf
{
    private const uint CfEnhMetaFile = 14;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("gdi32.dll")]
    private static extern uint GetEnhMetaFileBits(IntPtr hemf, uint cbBuffer, [Out] byte[]? lpbData);

    /// <summary>Los bytes del EMF que esta en el portapapeles, o null si no hay (o no se pudo abrir).</summary>
    public static byte[]? Leer()
    {
        var abierto = false;

        for (var intento = 0; intento < 10 && !abierto; intento++)
        {
            abierto = OpenClipboard(IntPtr.Zero);

            if (!abierto)
            {
                Thread.Sleep(40);
            }
        }

        if (!abierto)
        {
            return null;
        }

        try
        {
            if (!IsClipboardFormatAvailable(CfEnhMetaFile))
            {
                return null;
            }

            var h = GetClipboardData(CfEnhMetaFile);

            if (h == IntPtr.Zero)
            {
                return null;
            }

            var n = GetEnhMetaFileBits(h, 0, null);

            if (n < 88 || n > 200_000_000)
            {
                return null;
            }

            var datos = new byte[n];
            return GetEnhMetaFileBits(h, n, datos) == n && CadLink.Memorias.Salida.ImagenVectorial.EsEmf(datos) ? datos : null;
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>
    /// Guarda el EMF del portapapeles junto a la imagen («huella.png» → «huella.emf»). Si no hay,
    /// borra el que hubiera de antes con ese nombre, para que el Word no use un dibujo viejo.
    /// </summary>
    public static void GuardarJuntoA(string png) => GuardarJuntoA(png, Leer());

    /// <summary>
    /// Guarda ese EMF junto a la imagen («huella.png» → «huella.emf»); con null borra el que hubiera
    /// de antes con ese nombre.
    /// </summary>
    public static void GuardarJuntoA(string png, byte[]? datosEmf)
    {
        var emf = Path.ChangeExtension(png, ".emf");

        try
        {
            if (datosEmf is { } datos)
            {
                var tmp = emf + ".tmp";
                File.WriteAllBytes(tmp, datos);
                File.Move(tmp, emf, overwrite: true);
            }
            else if (File.Exists(emf))
            {
                File.Delete(emf);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin el EMF el Word usa el PNG: no vale la pena detener la imagen por esto.
        }
    }
}
