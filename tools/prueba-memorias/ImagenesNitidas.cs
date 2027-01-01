using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [33] RONDA 21: LAS IMAGENES DE EXCEL NITIDAS EN EL WORD Y LAS HOJAS DE TITULO A MEDIA HOJA
//
//  1. El dibujo vectorial (EMF) de Excel: ImagenVectorial.EsVectorial cuenta sus registros (textos,
//     trazos, mapas de bits); un EMF que solo trae una foto no cuenta como dibujo y el Word lleva el PNG.
//  2. El PNG de respaldo: a unos 400 ppp al ancho de la hoja (EscalaDePng) y, en el Word, con sus ppp
//     (pHYs) los de lo que mide en la pagina; el trozo es valido (CRC) y va antes de los datos.
//  3. El Word lleva «no comprimir imagenes» (w:doNotAutoCompressPictures, en su lugar de CT_Settings).
//  4. El nombre de las imagenes en la carpeta de la memoria sube a «v3» (las de antes se rehacen y se borran).
//  5. Cada hoja de titulo va en su apartado (encabezado, pie y margenes del formato, la numeracion seguida)
//     con lo suyo en una tabla flotante sin bordes, centrada a lo alto y a lo ancho de los margenes.
// ============================================================================

internal static class PruebaImagenesNitidas
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public static void Todo(string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        DibujoVectorial();
        PngConSusPpp();
        WordConLasImagenes(salida);
        NombreEnLaCarpeta();
        HojasDeTitulo(salida);
    }

    // ------------------------------------------------------------------------------------ 1. el EMF

    private static void DibujoVectorial()
    {
        // EXTTEXTOUTW = 84, POLYLINE16 = 87, STRETCHDIBITS = 81, BITBLT = 76.
        var conTexto = Emf((84, 76), (87, 40), (84, 76));
        var foto = Emf((81, 80));
        var fotoYTexto = Emf((81, 80), (84, 76));
        var trazos = Emf((87, 40), (43, 24));
        var vacio = Emf();
        var (t, z, m) = ImagenVectorial.Registros(conTexto);
        Check("EMF: cuenta sus registros de texto, de trazo y de mapa de bits", (t, z, m) == (2, 1, 0) && ImagenVectorial.Registros(foto) == (0, 0, 1),
            $"{t} {z} {m}");
        Check("EMF: con textos o solo con trazos es dibujo; una foto sola en el EMF no",
            ImagenVectorial.EsVectorial(conTexto) && ImagenVectorial.EsVectorial(trazos) && ImagenVectorial.EsVectorial(fotoYTexto)
            && ImagenVectorial.EsVectorial(vacio) && !ImagenVectorial.EsVectorial(foto) && !ImagenVectorial.EsVectorial(Png(4, 4)));

        // Un registro mal medido no hace que se lea fuera del archivo.
        var roto = Emf((84, 76));
        BitConverter.GetBytes(4000).CopyTo(roto, 108 + 4);
        Check("EMF: un registro con un tamaño que se sale del archivo detiene la lectura", ImagenVectorial.Registros(roto) == (0, 0, 0));
    }

    // ------------------------------------------------------------------------------------ 2. el PNG

    private static void PngConSusPpp()
    {
        // Un rango del ancho de la hoja (540 pt), uno angosto (150 pt) y uno muy alto (500 × 1500 pt).
        double Pixeles(double anchoPt, double altoPt) => anchoPt * ImagenVectorial.EscalaDePng(anchoPt, altoPt) * 96 / 72;
        var ancho = Pixeles(540, 700);
        Check("PNG: un rango del ancho de la hoja sale de unos 2800 pixeles (400 ppp en 7 pulgadas; antes 2100)",
            Math.Abs(ancho - 2800) < 2, $"{ancho:0}");
        Check("PNG: uno angosto sale a 10 veces (2000 pixeles para 150 pt) y uno muy alto no pasa de 4000 pt de grafico",
            Math.Abs(Pixeles(150, 100) - 2000) < 2 && 1500 * ImagenVectorial.EscalaDePng(500, 1500) <= 4000.001,
            $"{Pixeles(150, 100):0} {1500 * ImagenVectorial.EscalaDePng(500, 1500):0}");

        var png = Png(300, 200);
        var con = MedidasImagen.ConResolucion(png, 400);
        var otra = MedidasImagen.ConResolucion(con, 250);
        var trozos = Trozos(otra);
        Check("PNG: lleva sus ppp (pHYs en metros) y se pueden cambiar sin repetir el trozo",
            MedidasImagen.Resolucion(png) is null && Math.Abs(MedidasImagen.Resolucion(con)!.Value - 400) < 0.03
            && Math.Abs(MedidasImagen.Resolucion(otra)!.Value - 250) < 0.03 && trozos.Count(x => x.Tipo == "pHYs") == 1,
            string.Join(",", trozos.Select(x => x.Tipo)));
        Check("PNG: el pHYs va despues de IHDR y antes de IDAT, todos los trozos con su CRC, los datos de la imagen iguales",
            trozos.Select(x => x.Tipo).SequenceEqual(new[] { "IHDR", "pHYs", "IDAT", "IEND" }) && trozos.All(x => x.CrcBien)
            && Trozos(png).First(x => x.Tipo == "IDAT").Datos.SequenceEqual(trozos.First(x => x.Tipo == "IDAT").Datos)
            && MedidasImagen.Pixeles(otra) == (300, 200));
        Check("PNG: lo que no es PNG (un EMF) o unos ppp sin sentido se quedan como estaban",
            MedidasImagen.ConResolucion(Emf(), 300).SequenceEqual(Emf()) && ReferenceEquals(MedidasImagen.ConResolucion(png, 0), png));
    }

    // ------------------------------------------------------------------------------------ 3. el Word

    private static MemoriaArmada ConUnCalculo(string png)
    {
        var doc = new MemoriaArmada { Datos = new DatosMemoria { Proyecto = "IMAGENES" } };
        doc.Cuerpo.Add(new BloqueTitulo(1, "1", "CONSIDERACIONES DE PROYECTO", "c1") { Contenido = new[] { (2, "1.1 INTRODUCCIÓN", (string?)null) } });
        doc.Cuerpo.Add(new BloqueTitulo(2, "1.1", "INTRODUCCIÓN", "s11") { Rotulo = "1.CONSIDERACIONES DE PROYECTO" });
        doc.Cuerpo.Add(new BloqueImagenCalculo(png, 540, "LIBRO", "HOJA", "A1:L40", false));
        return doc;
    }

    private static (string Documento, string Settings, Dictionary<string, byte[]> Medios) Leer(string docx)
    {
        using var z = ZipFile.OpenRead(docx);

        string Texto(string parte)
        {
            using var r = new StreamReader(z.GetEntry(parte)!.Open());
            return r.ReadToEnd();
        }

        var medios = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        foreach (var e in z.Entries.Where(e => e.FullName.StartsWith("word/media/clk", StringComparison.Ordinal)))
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            medios[e.FullName] = ms.ToArray();
        }

        return (Texto("word/document.xml"), Texto("word/settings.xml"), medios);
    }

    private static void WordConLasImagenes(string salida)
    {
        var carpeta = Path.Combine(salida, "word");
        Directory.CreateDirectory(carpeta);
        var png = Path.Combine(carpeta, ImagenVectorial.NombreEnCache("prueba"));
        File.WriteAllBytes(png, Png(2800, 2000));

        // Sin EMF: el PNG, con sus ppp los de lo que mide en la hoja.
        var docx = Path.Combine(carpeta, "sin-emf.docx");
        GeneradorWord.Escribir(ConUnCalculo(png), docx);
        var (documento, settings, medios) = Leer(docx);
        var i = documento.IndexOf("name=\"calculo\"", StringComparison.Ordinal);
        var ext = System.Text.RegularExpressions.Regex.Match(documento[documento.LastIndexOf("<wp:extent ", i, StringComparison.Ordinal)..], "cx=\"(\\d+)\"");
        var cx = long.Parse(ext.Groups[1].Value);
        var pngWord = medios.Values.FirstOrDefault(b => MedidasImagen.Pixeles(b) == (2800, 2000) && b[0] == 0x89);
        var esperado = 2800 / (cx / 914400.0);
        var ppp = pngWord is null ? null : MedidasImagen.Resolucion(pngWord);
        Check("Word sin EMF: el PNG del cálculo lleva sus ppp (pHYs) según lo que mide en la hoja (2800 px en 7 pulgadas = 400 ppp)",
            ppp is { } v && Math.Abs(v - esperado) < 0.05 && Math.Abs(esperado - 400) < 1, $"{ppp:0.0} / {esperado:0.0}");

        // Con un EMF de dibujo: el EMF, al mismo tamaño en la hoja.
        var emf = Path.ChangeExtension(png, ".emf");
        File.WriteAllBytes(emf, Emf((84, 76), (87, 40)));
        var docxEmf = Path.Combine(carpeta, "con-emf.docx");
        GeneradorWord.Escribir(ConUnCalculo(png), docxEmf);
        var (documentoEmf, _, mediosEmf) = Leer(docxEmf);
        var iE = documentoEmf.IndexOf("name=\"calculo\"", StringComparison.Ordinal);
        var extE = System.Text.RegularExpressions.Regex.Match(documentoEmf[documentoEmf.LastIndexOf("<wp:extent ", iE, StringComparison.Ordinal)..], "cx=\"(\\d+)\"");
        Check("Word con un EMF de dibujo: lleva el EMF (y no el PNG), del mismo ancho en la hoja",
            mediosEmf.Keys.Any(k => k.EndsWith(".emf", StringComparison.Ordinal)) && !mediosEmf.Values.Any(b => MedidasImagen.Pixeles(b) == (2800, 2000) && b[0] == 0x89)
            && extE.Groups[1].Value == ext.Groups[1].Value);

        // Con un EMF que solo es una foto: el PNG, como sin EMF.
        File.WriteAllBytes(emf, Emf((81, 80)));
        var docxFoto = Path.Combine(carpeta, "emf-foto.docx");
        GeneradorWord.Escribir(ConUnCalculo(png), docxFoto);
        var (_, _, mediosFoto) = Leer(docxFoto);
        Check("Word con un EMF que solo trae una foto: lleva el PNG a 400 ppp (ImagenVectorial.Hermana no lo toma)",
            ImagenVectorial.Hermana(png) is null && !mediosFoto.Keys.Any(k => k.EndsWith(".emf", StringComparison.Ordinal))
            && mediosFoto.Values.Any(b => MedidasImagen.Pixeles(b) == (2800, 2000) && b[0] == 0x89));
        File.Delete(emf);

        // settings.xml: «no comprimir imagenes», una vez, en su lugar del esquema.
        var raiz = XDocument.Parse(settings).Root!;
        var hijos = raiz.Elements().Select(e => e.Name).ToList();
        var donde = hijos.IndexOf(W + "doNotAutoCompressPictures");
        int Pos(XName n) => hijos.IndexOf(n);
        var antes = new[] { "updateFields", "compat", "rsids", "themeFontLang", "clrSchemeMapping", "doNotIncludeSubdocsInStats" }
            .Select(n => Pos(W + n)).Where(x => x >= 0).ToList();
        var despues = hijos.Select((n, k) => (n, k))
            .Where(x => x.n.Namespace != W && x.n.LocalName != "mathPr" || x.n.LocalName is "decimalSymbol" or "listSeparator" or "shapeDefaults" or "captions")
            .Select(x => x.k).ToList();
        Check("Word: settings.xml lleva «no comprimir imágenes» (w:doNotAutoCompressPictures) una vez, después de compat/rsids/clrSchemeMapping y antes de decimalSymbol y de los w14/w15",
            donde >= 0 && hijos.Count(n => n == W + "doNotAutoCompressPictures") == 1 && antes.All(x => x < donde) && despues.All(x => x > donde),
            string.Join(" ", hijos.Select(n => n.LocalName)));

        // La plantilla basica (sin formato de la empresa) tambien.
        var basico = Path.Combine(carpeta, "basico.docx");
        GeneradorWord.Escribir(ConUnCalculo(png), basico, formatoBasico: true);
        Check("Word con el formato básico: también «no comprimir imágenes»", Leer(basico).Settings.Contains("doNotAutoCompressPictures"));
    }

    // ------------------------------------------------------------------------------------ 4. la carpeta

    private static void NombreEnLaCarpeta()
    {
        Check("las imágenes de Excel se guardan como «v3 huella.png» (antes «v2»: se rehacen una vez)",
            ImagenVectorial.NombreEnCache("abc") == "v3 abc.png" && ImagenVectorial.PrefijoCache == "v3 ");
        Check("las de una versión anterior se reconocen para borrarlas; las de ahora y los archivos del usuario no",
            ImagenVectorial.EsDeCache("v2 abc.png") && ImagenVectorial.EsDeCache("v3 abc.emf") && ImagenVectorial.EsDeCache("v12 x.png")
            && ImagenVectorial.EsDeCacheVieja("v2 abc.png") && ImagenVectorial.EsDeCacheVieja("v2 abc.emf") && !ImagenVectorial.EsDeCacheVieja("v3 abc.png")
            && !ImagenVectorial.EsDeCache("vista.png") && !ImagenVectorial.EsDeCache("v abc.png") && !ImagenVectorial.EsDeCache("planta v2 .png")
            && !ImagenVectorial.EsDeCache("v2x abc.png"));
    }

    // ------------------------------------------------------------------------------------ 5. hojas de titulo

    private static void HojasDeTitulo(string salida)
    {
        var carpeta = Path.Combine(salida, "titulos");
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "HOJAS DE TÍTULO" });
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var docx = Path.Combine(carpeta, "hojas-de-titulo.docx");
        GeneradorWord.Escribir(doc, docx);
        var (xml, _, _) = Leer(docx);
        var d = XDocument.Parse(xml);
        var cuerpo = d.Root!.Element(W + "body")!;

        var hojas = 0;

        for (var k = 0; k < doc.Cuerpo.Count; k++)
        {
            if (doc.Cuerpo[k] is BloqueTitulo { Nivel: >= 2 } t)
            {
                hojas++;

                if (t.Nivel == 2 && k + 1 < doc.Cuerpo.Count && doc.Cuerpo[k + 1] is BloqueTitulo { Nivel: 3, PegadoAlPadre: true })
                {
                    k++;
                }
            }
        }

        var tablas = cuerpo.Elements(W + "tbl").Where(t => (string?)t.Element(W + "tblPr")?.Element(W + "tblpPr")?.Attribute(W + "tblpYSpec") == "center").ToList();
        Check($"cada hoja de título es una tabla flotante centrada ({tablas.Count} tablas, {hojas} hojas de título)", hojas > 5 && tablas.Count == hojas);

        bool Bien(XElement t)
        {
            var tp = t.Element(W + "tblPr")!;
            var pp = tp.Element(W + "tblpPr")!;
            var antes = t.ElementsBeforeSelf().LastOrDefault();
            var despues = t.ElementsAfterSelf().FirstOrDefault();
            var celdas = t.Descendants(W + "tc").ToList();
            var bordes = tp.Element(W + "tblBorders")?.Elements().ToList() ?? new List<XElement>();
            return (string?)pp.Attribute(W + "vertAnchor") == "margin" && (string?)pp.Attribute(W + "tblpXSpec") == "center"
                   && celdas.Count == 1 && t.Descendants(W + "tbl").Count() == 0
                   && bordes.Count == 6 && bordes.All(b => (string?)b.Attribute(W + "val") == "nil")
                   && tp.Elements().Select(e => e.Name.LocalName).SequenceEqual(new[] { "tblpPr", "tblOverlap", "tblW", "tblBorders", "tblLayout", "tblCellMar" })
                   // empieza apartado (y hoja) y lo cierra el parrafo que le sigue
                   && antes?.Element(W + "pPr")?.Element(W + "sectPr") is not null
                   && despues?.Name == W + "p" && despues.Element(W + "pPr")?.Element(W + "sectPr") is not null
                   // las tres barras rojas y el titulo van dentro
                   && System.Text.RegularExpressions.Regex.Matches(t.ToString(), "srgbClr val=\"FF0000\"").Count == 3
                   && t.Descendants(W + "bookmarkStart").Any(b => ((string?)b.Attribute(W + "name") ?? string.Empty).StartsWith("_Sec_", StringComparison.Ordinal));
        }

        var malas = tablas.Where(t => !Bien(t)).ToList();
        Check("la tabla: una celda sin bordes, centrada en los márgenes, entre dos cambios de apartado, con sus tres barras rojas y el título con su marcador",
            tablas.Count > 0 && malas.Count == 0, malas.FirstOrDefault()?.ToString()[..Math.Min(600, malas.First().ToString().Length)] ?? string.Empty);

        // El ancho de la tabla es el ancho util del formato, y el renglon de despues casi no mide.
        var ancho = Math.Round(GeneradorWord.AnchoUtilPt(null) * 20);
        Check("la tabla mide el ancho útil de la hoja y el párrafo que cierra el apartado casi no ocupa (1 pt)",
            tablas.All(t => Math.Abs(double.Parse((string)t.Element(W + "tblPr")!.Element(W + "tblW")!.Attribute(W + "w")!) - ancho) <= 1
                            && (string?)t.ElementsAfterSelf().First().Element(W + "pPr")?.Element(W + "spacing")?.Attribute(W + "line") == "20"),
            ancho.ToString());

        // Los apartados del cuerpo: el encabezado y el pie del formato en todos, los margenes y el tamaño del formato, ninguno
        // centrado a lo alto (ya no hace falta), y solo el primero empieza la numeracion en 1.
        var secciones = d.Descendants(W + "sectPr").ToList();
        var delCuerpo = secciones.Skip(2).ToList();
        var formato = delCuerpo[^1];
        string? Atr(XElement s, string e, string a) => (string?)s.Element(W + e)?.Attribute(W + a);
        Check($"los {delCuerpo.Count} apartados del cuerpo llevan el encabezado, el pie, la hoja y los márgenes del formato",
            delCuerpo.Count > tablas.Count && delCuerpo.All(s =>
                s.Elements(W + "headerReference").Count() == formato.Elements(W + "headerReference").Count() && s.Elements(W + "headerReference").Any()
                && s.Elements(W + "footerReference").Any()
                && Atr(s, "pgSz", "w") == Atr(formato, "pgSz", "w") && Atr(s, "pgSz", "h") == Atr(formato, "pgSz", "h")
                && Atr(s, "pgSz", "orient") == Atr(formato, "pgSz", "orient")
                && Atr(s, "pgMar", "top") == Atr(formato, "pgMar", "top") && Atr(s, "pgMar", "left") == Atr(formato, "pgMar", "left")
                && Atr(s, "pgMar", "header") == Atr(formato, "pgMar", "header")));
        Check("la numeración sigue: solo el primer apartado del cuerpo empieza en 1, y ninguno lleva w:vAlign",
            delCuerpo[0].Element(W + "pgNumType") is not null && delCuerpo.Skip(1).All(s => s.Element(W + "pgNumType") is null)
            && delCuerpo.All(s => s.Element(W + "vAlign") is null));
        Check("ningún apartado empieza en la misma hoja (sin w:type continuo) y no quedan saltos de página junto al cambio de apartado",
            delCuerpo.All(s => Atr(s, "type", "val") is null or "nextPage")
            && tablas.All(t => t.ElementsBeforeSelf().LastOrDefault()?.Descendants(W + "br").Any(b => (string?)b.Attribute(W + "type") == "page") != true));
    }

    // ------------------------------------------------------------------------------------ utilidades

    /// <summary>Un EMF con su encabezado (108 bytes), los registros pedidos (tipo y tamaño, llenos de ceros) y EMR_EOF.</summary>
    private static byte[] Emf(params (uint Tipo, int Largo)[] registros)
    {
        var total = 108 + registros.Sum(r => r.Largo) + 20;
        var b = new byte[total];
        void Ent(int i, int v) => BitConverter.GetBytes(v).CopyTo(b, i);
        Ent(0, 1);
        Ent(4, 108);
        Ent(16, 576); Ent(20, 864);
        Ent(32, 15240); Ent(36, 22860);
        Ent(40, 0x464D4520);
        Ent(44, 0x00010000);
        Ent(48, total);
        Ent(52, registros.Length + 2);
        Ent(56, 1);
        Ent(72, 1920); Ent(76, 1080);
        Ent(80, 508); Ent(84, 286);
        var i = 108;

        foreach (var (tipo, largo) in registros)
        {
            Ent(i, (int)tipo);
            Ent(i + 4, largo);
            i += largo;
        }

        Ent(i, 14);
        Ent(i + 4, 20);
        Ent(i + 16, 20);
        return b;
    }

    private static List<(string Tipo, byte[] Datos, bool CrcBien)> Trozos(byte[] png)
    {
        var res = new List<(string, byte[], bool)>();
        var i = 8;

        while (i + 12 <= png.Length)
        {
            var n = (png[i] << 24) | (png[i + 1] << 16) | (png[i + 2] << 8) | png[i + 3];
            var tipo = Encoding.ASCII.GetString(png, i + 4, 4);
            var datos = png[(i + 8)..(i + 8 + n)];
            var crc = (uint)((png[i + 8 + n] << 24) | (png[i + 9 + n] << 16) | (png[i + 10 + n] << 8) | png[i + 11 + n]);
            res.Add((tipo, datos, crc == Crc(png[(i + 4)..(i + 8 + n)])));
            i += n + 12;
        }

        return res;
    }

    private static byte[] Png(int ancho, int alto)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        void Trozo(string tipo, byte[] datos)
        {
            var t = Encoding.ASCII.GetBytes(tipo);
            ms.Write(new[] { (byte)(datos.Length >> 24), (byte)(datos.Length >> 16), (byte)(datos.Length >> 8), (byte)datos.Length });
            ms.Write(t);
            ms.Write(datos);
            var c = Crc(t.Concat(datos).ToArray());
            ms.Write(new[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c });
        }

        var ihdr = new byte[13];
        ihdr[0] = (byte)(ancho >> 24); ihdr[1] = (byte)(ancho >> 16); ihdr[2] = (byte)(ancho >> 8); ihdr[3] = (byte)ancho;
        ihdr[4] = (byte)(alto >> 24); ihdr[5] = (byte)(alto >> 16); ihdr[6] = (byte)(alto >> 8); ihdr[7] = (byte)alto;
        ihdr[8] = 8;
        ihdr[9] = 0; // gris
        Trozo("IHDR", ihdr);

        using var comp = new MemoryStream();

        using (var z = new ZLibStream(comp, CompressionLevel.Fastest, true))
        {
            var renglon = new byte[ancho + 1];

            for (var y = 0; y < alto; y++)
            {
                renglon[1 + (y % ancho)] = 255;
                z.Write(renglon);
            }
        }

        Trozo("IDAT", comp.ToArray());
        Trozo("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static uint Crc(byte[] datos)
    {
        var c = 0xFFFFFFFFu;

        foreach (var b in datos)
        {
            c ^= b;

            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
        }

        return c ^ 0xFFFFFFFFu;
    }
}
