namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA IMAGEN VECTORIAL (EMF) DE UN CALCULO, PARA EL WORD
//
//  Excel copia un rango como dibujo vectorial (Range.CopyPicture con xlPicture: un EMF, el
//  mismo que se pega en Word con «Pegar como imagen»). Antes CadLink solo guardaba un PNG de
//  ese dibujo (a unos 240 ppp): al ver la pagina completa en Word, Word achica el PNG y las
//  letras y las lineas finas se ven dentadas («pixeleado de lejos»). Con el EMF, Word dibuja
//  las letras y las lineas como texto y trazos: se ven nitidas con cualquier zoom, al imprimir
//  y en el PDF (Word lo exporta como vector).
//
//  ExcelMotor guarda el EMF junto al PNG, con el mismo nombre («huella.png» y «huella.emf»).
//  El Word usa el EMF si esta y es valido; la vista previa (HTML) sigue con el PNG, que el
//  navegador no dibuja EMF. Si no hay EMF (una memoria hecha antes, o Excel no lo entrego), el
//  Word usa el PNG como antes.
// ============================================================================

public static class ImagenVectorial
{
    /// <summary>El EMF hermano de una imagen («huella.png» → «huella.emf»), si existe y es valido; si no, null.</summary>
    public static string? Hermana(string ruta)
    {
        try
        {
            var emf = Path.ChangeExtension(ruta, ".emf");

            if (string.Equals(emf, ruta, StringComparison.OrdinalIgnoreCase) || !File.Exists(emf))
            {
                return null;
            }

            using var fs = new FileStream(emf, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var cabeza = new byte[88];
            return fs.Length > 88 && fs.Read(cabeza, 0, cabeza.Length) == cabeza.Length && EsEmf(cabeza) ? emf : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// ¿Es un EMF? El primer registro es el encabezado (tipo 1, EMR_HEADER) y lleva la firma
    /// « EMF» en el byte 40 ([MS-EMF] 2.3.4.2).
    /// </summary>
    public static bool EsEmf(byte[] b) =>
        b.Length >= 88 && BitConverter.ToUInt32(b, 0) == 1 && BitConverter.ToUInt32(b, 40) == 0x464D4520;

    /// <summary>
    /// Las medidas del dibujo, en centesimas de milimetro (el «Frame» del encabezado: lo que
    /// mide en el papel). (0, 0) si no se puede leer.
    /// </summary>
    public static (int Ancho, int Alto) Medidas(byte[] b)
    {
        if (!EsEmf(b))
        {
            return (0, 0);
        }

        // Frame: RECTL (izquierda, arriba, derecha, abajo) en los bytes 24 a 39.
        var ancho = BitConverter.ToInt32(b, 32) - BitConverter.ToInt32(b, 24);
        var alto = BitConverter.ToInt32(b, 36) - BitConverter.ToInt32(b, 28);
        return ancho > 0 && alto > 0 ? (ancho, alto) : (0, 0);
    }
}
