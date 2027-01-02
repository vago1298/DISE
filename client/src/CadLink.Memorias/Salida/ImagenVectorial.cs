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
//
//  Ronda 21 («que se vea tal y como en el Excel, alta calidad»): el EMF se revisa (EsVectorial: un EMF que
//  solo trae un mapa de bits no es mas nitido que el PNG); el PNG de respaldo (vista previa, o si Excel no
//  entrego el dibujo) va a unos 400 ppp al ancho de la hoja y lleva sus ppp (pHYs, MedidasImagen.ConResolucion)
//  segun lo que mide en la pagina; el Word lleva «no comprimir imagenes» (doNotAutoCompressPictures), para
//  que Word no las baje a 220 ppp al guardar ni al hacer el PDF. Las imagenes de antes («v2») se rehacen.
// ============================================================================

public static class ImagenVectorial
{
    /// <summary>
    /// El EMF hermano de una imagen («huella.png» → «huella.emf»), si existe, es valido y es un dibujo de
    /// verdad (EsVectorial); si no, null y el Word lleva el PNG.
    /// </summary>
    public static string? Hermana(string ruta)
    {
        try
        {
            var emf = Path.ChangeExtension(ruta, ".emf");

            if (string.Equals(emf, ruta, StringComparison.OrdinalIgnoreCase) || !File.Exists(emf))
            {
                return null;
            }

            var datos = File.ReadAllBytes(emf);
            return datos.Length > 88 && EsEmf(datos) && EsVectorial(datos) ? emf : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// ¿El EMF es un dibujo (textos y trazos) y no solo una foto metida en un EMF? Excel a veces entrega su
    /// imagen como un mapa de bits dentro del EMF (EMR_STRETCHDIBITS y parecidos, sin ningun texto): ese EMF
    /// no se ve mas nitido que el PNG a 400 ppp (y suele ser de menos pixeles), asi que el Word lleva el PNG.
    /// Con un texto basta para tomarlo como dibujo (un logo dentro del rango no lo vuelve foto). Un EMF sin
    /// mapas de bits es dibujo aunque no tenga textos (Excel puede pasar las letras a trazos).
    /// </summary>
    public static bool EsVectorial(byte[] b)
    {
        var (textos, _, mapas) = Registros(b);
        return EsEmf(b) && (mapas == 0 || textos > 0);
    }

    /// <summary>
    /// Cuantos registros de texto, de trazo (lineas, poligonos, rectangulos, curvas, caminos) y de mapa de
    /// bits lleva el EMF ([MS-EMF] 2.1.1, RecordType). Se recorre registro por registro con su tamaño; si uno
    /// esta mal (tamaño que no es multiplo de 4 o que se sale del archivo) se para ahi.
    /// </summary>
    public static (int Textos, int Trazos, int Mapas) Registros(byte[] b)
    {
        int textos = 0, trazos = 0, mapas = 0;

        if (!EsEmf(b))
        {
            return (0, 0, 0);
        }

        var i = 0;

        while (i + 8 <= b.Length)
        {
            var tipo = BitConverter.ToUInt32(b, i);
            var largo = BitConverter.ToUInt32(b, i + 4);

            if (largo < 8 || largo % 4 != 0 || largo > b.Length - i)
            {
                break;
            }

            switch (tipo)
            {
                // EXTTEXTOUTA, EXTTEXTOUTW, POLYTEXTOUTA, POLYTEXTOUTW, SMALLTEXTOUT.
                case 83 or 84 or 96 or 97 or 108:
                    textos++;
                    break;

                // POLYBEZIER, POLYGON, POLYLINE, POLYBEZIERTO, POLYLINETO, POLYPOLYLINE, POLYPOLYGON, ELLIPSE,
                // RECTANGLE, ROUNDRECT, ARC, CHORD, PIE, LINETO, ARCTO, POLYDRAW, FILLPATH, STROKEANDFILLPATH,
                // STROKEPATH, FILLRGN, FRAMERGN, PAINTRGN, los ...16 (85 a 92).
                case 2 or 3 or 4 or 5 or 6 or 7 or 8 or 42 or 43 or 44 or 45 or 46 or 47 or 54 or 55 or 56
                    or 62 or 63 or 64 or 71 or 72 or 74 or (>= 85 and <= 92):
                    trazos++;
                    break;

                // BITBLT, STRETCHBLT, MASKBLT, PLGBLT, SETDIBITSTODEVICE, STRETCHDIBITS, ALPHABLEND, TRANSPARENTBLT.
                case 76 or 77 or 78 or 79 or 80 or 81 or 114 or 116:
                    mapas++;
                    break;
            }

            if (tipo == 14)
            {
                break;
            }

            i += (int)largo;
        }

        return (textos, trazos, mapas);
    }

    /// <summary>Los ppp del PNG de una imagen de Excel al ancho de la hoja de Word (antes 300, y antes 240).</summary>
    public const double PppDePng = 400;

    /// <summary>El ancho util de la hoja carta de la memoria, en pulgadas (8.5 menos los margenes de 0.75).</summary>
    public const double AnchoHojaPulgadas = 7;

    /// <summary>
    /// Cuanto se agranda el dibujo de Excel (un rango o una grafica de «anchoPt» × «altoPt» puntos) en el grafico
    /// temporal que se exporta a PNG: que el PNG mida PppDePng × AnchoHojaPulgadas pixeles de ancho (2800), aunque
    /// el rango sea angosto y en el Word se estire al ancho de la hoja. Chart.Export saca 96 pixeles por cada 72
    /// puntos del grafico. Entre 3.5 y 10 veces, y el grafico no pasa de 4000 puntos por lado (Excel no hace
    /// graficos mas grandes).
    /// </summary>
    public static double EscalaDePng(double anchoPt, double altoPt)
    {
        var porAncho = PppDePng * AnchoHojaPulgadas * 72 / 96 / Math.Max(anchoPt, 1);
        var tope = Math.Min(4000 / Math.Max(anchoPt, 1), 4000 / Math.Max(altoPt, 1));
        return Math.Max(1, Math.Min(Math.Clamp(porAncho, 3.5, 10), tope));
    }

    /// <summary>
    /// El prefijo de las imagenes de Excel guardadas en «imagenes\.calculos» («v3 huella.png» y «v3 huella.emf»).
    /// Sube cuando cambia como se hacen, para que las de antes se rehagan una vez: «v2» = el EMF junto al PNG a
    /// 300 ppp; «v3» = el EMF se revisa (dibujo de verdad, con xlPrinter y si no con xlScreen) y el PNG va a 400 ppp.
    /// </summary>
    public const string PrefijoCache = "v3 ";

    /// <summary>El nombre del PNG de una imagen de Excel en la carpeta de imagenes de la memoria, por su huella.</summary>
    public static string NombreEnCache(string huella) => PrefijoCache + huella + ".png";

    /// <summary>¿Es una imagen de Excel de la carpeta de imagenes de la memoria, de esta version o de una anterior («v2 ...», «v3 ...»)?</summary>
    public static bool EsDeCache(string nombre)
    {
        var espacio = nombre.IndexOf(' ');

        if (espacio < 2 || nombre[0] != 'v')
        {
            return false;
        }

        for (var i = 1; i < espacio; i++)
        {
            if (!char.IsAsciiDigit(nombre[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>¿Es una imagen de Excel de una version anterior (para borrarla: ya no se usa)?</summary>
    public static bool EsDeCacheVieja(string nombre) => EsDeCache(nombre) && !nombre.StartsWith(PrefijoCache, StringComparison.Ordinal);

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
