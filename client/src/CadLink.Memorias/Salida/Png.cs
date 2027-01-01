using System.Buffers.Binary;
using System.IO.Compression;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  UN PNG DE COLOR (RGB, 8 BITS) ESCRITO POR CADLINK (RONDA 25)
//
//  Las vistas del modelo de 2.1.1 (Salida/VistasDelModelo.cs) se pintan pixel por pixel en CadLink y se guardan como PNG:
//  sin System.Drawing (no esta en Linux ni en net8.0 pelado) y sin instalar nada. IHDR, un IDAT con zlib (el filtro «Sub»
//  en cada renglon: el cielo degradado y las caras lisas se comprimen mucho mejor que sin filtro), pHYs con los ppp y IEND.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Escribe un PNG RGB de 8 bits.</summary>
public static class Png
{
    private static readonly uint[] Tabla = HacerTabla();

    /// <summary>El PNG de «rgb» (3 bytes por pixel, renglon por renglon, de arriba abajo); «ppp» va en su pHYs si es mayor que 0.</summary>
    public static byte[] Rgb(int ancho, int alto, byte[] rgb, double ppp = 0)
    {
        ArgumentNullException.ThrowIfNull(rgb);

        if (ancho <= 0 || alto <= 0 || rgb.Length < ancho * alto * 3)
        {
            throw new ArgumentException("El tamaño de la imagen no cuadra con sus pixeles.", nameof(rgb));
        }

        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), ancho);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), alto);
        ihdr[8] = 8;
        ihdr[9] = 2;
        Trozo(ms, "IHDR", ihdr);

        if (ppp > 1)
        {
            var phys = new byte[9];
            var ppm = (uint)Math.Round(ppp / 0.0254);
            BinaryPrimitives.WriteUInt32BigEndian(phys.AsSpan(0), ppm);
            BinaryPrimitives.WriteUInt32BigEndian(phys.AsSpan(4), ppm);
            phys[8] = 1;
            Trozo(ms, "pHYs", phys);
        }

        using var crudo = new MemoryStream();

        using (var z = new ZLibStream(crudo, CompressionLevel.Optimal, leaveOpen: true))
        {
            var renglon = new byte[1 + (ancho * 3)];

            for (var y = 0; y < alto; y++)
            {
                var o = y * ancho * 3;
                renglon[0] = 1;

                for (var k = 0; k < ancho * 3; k++)
                {
                    var antes = k >= 3 ? rgb[o + k - 3] : (byte)0;
                    renglon[1 + k] = (byte)(rgb[o + k] - antes);
                }

                z.Write(renglon);
            }
        }

        Trozo(ms, "IDAT", crudo.ToArray());
        Trozo(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void Trozo(Stream s, string tipo, byte[] datos)
    {
        Span<byte> n = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(n, datos.Length);
        s.Write(n);
        var t = System.Text.Encoding.ASCII.GetBytes(tipo);
        s.Write(t);
        s.Write(datos);
        var crc = 0xFFFFFFFFu;

        foreach (var b in t)
        {
            crc = Tabla[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        foreach (var b in datos)
        {
            crc = Tabla[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        BinaryPrimitives.WriteUInt32BigEndian(n, crc ^ 0xFFFFFFFFu);
        s.Write(n);
    }

    private static uint[] HacerTabla()
    {
        var t = new uint[256];

        for (var n = 0u; n < 256; n++)
        {
            var c = n;

            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            t[n] = c;
        }

        return t;
    }
}
