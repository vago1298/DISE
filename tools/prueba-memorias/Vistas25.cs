using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [40] RONDA 25: LAS VISTAS DEL MODELO EN LA MEMORIA (2.1.1 Y 2.2.1), «FIGURAS 3D: LÍNEAS / EXTRUIDO» DE LA MEMORIA, SIN LA
//  FORMULA QUE REDIBUJABA CADLINK EN LAS HOJAS DE TORSION Y SIN HOJAS EN BLANCO ENTRE SUS PEDAZOS
//
//  A. La opcion de la memoria (ProyectoMemoria.Figuras3D) gana a la de la copia del libro; sin ella, la del libro.
//  B. Ni «Motn=» ni la excentricidad: los cuadros de texto no salen como croquis (con y sin imagenes de Excel).
//  C. 2.3.5 sin hojas en blanco: sin pedazos vacios, sin dos saltos seguidos, sin parrafo suelto detras de una tabla.
//  D. Las cuatro vistas «realistas» de 2.1.1 (frontal, lateral, posterior y azotea): PNG pintados por CadLink.
//  E. Las de 2.2.1: muros y losas por su propiedad, barras por su seccion, con su nombre y su leyenda (EMF y SVG).
//  F. «Agregar vistas del modelo»: el modelo leido en la carpeta de la memoria, 2.1.1 y 2.2.1 creadas y llenas.
//
//  Nada depende de la fecha de hoy.
// ============================================================================

internal static class PruebaVistas25
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var plantilla = Path.Combine(carpetaHojas, "1. ANALISIS SISMICO DINAMICO.xlsm");
        var antes = File.ReadAllBytes(plantilla);
        var carpeta = Path.Combine(salida, "sismo");
        var (p, _, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        var torsion = p.Secciones.First(s => s.Plantilla == "torsion" && s.Fuente is not null);

        // Las tres hojas de torsion en 2.3.5 (la de la memoria modelo es la DINAMICO; las otras dos, para la prueba).
        foreach (var h in new[] { "MOMENTOS TORSIONANTES ESTATICO", "CÁLCULO DE TORSIÓN" })
        {
            torsion.Fuente!.Hojas.Add(new HojaIncluida { Nombre = h });
        }

        var armador = new ArmadorMemoria(carpeta);
        SinFormulaDeTorsion(armador, p, carpeta);
        SinHojasEnBlanco(armador, p, carpeta);
        Check("[40] la plantilla del libro de sismo no cambió (byte a byte)", File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(antes));
    }

    // ------------------------------------------------------------------------------------ B. sin la formula

    private static readonly string[] Formulas = { "Motn=", "𝑀𝑜𝑡𝑛=", "𝑒𝑛=𝐶𝑅", "𝑒𝑑𝑛=1.5" };

    private static void SinFormulaDeTorsion(ArmadorMemoria armador, ProyectoMemoria p, string carpeta)
    {
        foreach (var conImagen in new[] { false, true })
        {
            var cual = conImagen ? "con imágenes de Excel" : "como tablas de Word";
            var doc = armador.Armar(p, imagenes: conImagen ? Imagenes(armador, p, carpeta) : null);
            var b235 = De(doc, "2.3.5");
            var croquis = b235.OfType<BloqueCroquis>().ToList();
            Check($"[40.B] 2.3.5 {cual}: ningún croquis de CadLink de las hojas de torsión (los cuadros de texto de Mo y de la excentricidad no se redibujan)",
                croquis.Count == 0, string.Join(" | ", croquis.Select(c => c.Hoja + ": " + c.Nombre)));
            var textos = b235.OfType<BloqueCroquis>().SelectMany(c => c.Escena.Primitivas.OfType<CadLink.Diseno.Graficos.Texto>()).Select(t => t.Cadena).ToList();
            var docx = Path.Combine(carpeta, conImagen ? "b-imagen.docx" : "b-tabla.docx");
            GeneradorWord.Escribir(doc, docx);
            var w = Documento(docx);
            var emf = Emfs(docx).SelectMany(x => LectorEmf.Leer(x).Dibujos).Where(d => d.Cadena is not null).Select(d => d.Cadena!).ToList();
            var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
            var hay = Formulas.Where(f => w.Contains(f, StringComparison.Ordinal) || html.Contains(f, StringComparison.Ordinal)
                                          || emf.Any(x => x.Contains(f, StringComparison.Ordinal)) || textos.Any(x => x.Contains(f, StringComparison.Ordinal))).ToList();
            Check($"[40.B] {cual}: «Motn=» (ni con sus letras de ecuación «𝑀𝑜𝑡𝑛=») ni «en=CR−CM» ni «edn=1.5 en» en el Word (texto y EMF) ni en la vista previa",
                hay.Count == 0, string.Join(", ", hay));
        }

        // La regla: cuadros de texto fuera; imagenes y croquis de verdad, no.
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, p.Secciones.First(s => s.Plantilla == "torsion" && s.Fuente is not null).Fuente!.Archivo));
        var figuras = DibujosDeHoja.Leer(libro, "MOMENTOS TORSIONANTES DINAMICO").Figuras;
        var calculo = DibujosDeHoja.Leer(libro, "CÁLCULO DE TORSIÓN").Figuras;
        Check("[40.B] la regla: el cuadro de texto «CuadroTexto 3» (la fórmula de Mo) es solo texto; las imágenes pegadas de CÁLCULO DE TORSIÓN no",
            figuras.Any(f => f.Dibujos.Any(d => d.Nombre == "CuadroTexto 3") && ArmadorMemoria.SoloCuadrosDeTexto(f))
            && calculo.Count > 0 && calculo.All(f => !ArmadorMemoria.SoloCuadrosDeTexto(f) && !ArmadorMemoria.SinCroquis("CÁLCULO DE TORSIÓN", f))
            && ArmadorMemoria.EsHojaDeTorsion(" momentos torsionantes estatico "));
    }

    // ------------------------------------------------------------------------------------ C. sin hojas en blanco

    private static void SinHojasEnBlanco(ArmadorMemoria armador, ProyectoMemoria p, string carpeta)
    {
        var torsion = p.Secciones.First(s => s.Plantilla == "torsion" && s.Fuente is not null);
        var dinamico = torsion.Fuente!.Hojas.First(h => h.Nombre == "MOMENTOS TORSIONANTES DINAMICO");
        var viejo = dinamico.Rango;

        // Un area de impresion de dos areas, la segunda solo con renglones en blanco (A95:L130): antes era un pedazo sin nada, en su hoja.
        var ruta = ArchivoMemoria.Absoluta(carpeta, torsion.Fuente.Archivo);
        var original = File.ReadAllBytes(ruta);
        var conAreaVacia = ConAreaDeImpresion(original, "'MOMENTOS TORSIONANTES DINAMICO'!$A$1:$L$89",
            "'MOMENTOS TORSIONANTES DINAMICO'!$A$1:$L$89,'MOMENTOS TORSIONANTES DINAMICO'!$A$95:$L$130");

        foreach (var (rango, como) in new[]
                 {
                     ((string?)null, "su área de impresión"), ("A1:L160", "con 70 renglones en blanco de más al final (A1:L160)"),
                     ("vacia", "con una segunda área de impresión en blanco (A95:L130)"),
                 })
        {
            dinamico.Rango = rango == "vacia" ? null : rango;
            File.WriteAllBytes(ruta, rango == "vacia" ? conAreaVacia : original);
            File.SetLastWriteTimeUtc(ruta, new DateTime(2020, 1, 1, 0, 0, rango == "vacia" ? 2 : 1, DateTimeKind.Utc));

            if (rango == "vacia")
            {
                var piezas = TablaDeHoja.Piezas(LibroConFormato.Abrir(ruta), LibroConFormato.Abrir(ruta).Hoja("MOMENTOS TORSIONANTES DINAMICO")!, null);
                Check("[40.C] la hoja con la segunda área en blanco sí da un pedazo sin nada (el caso que dejaba la hoja en blanco)",
                    piezas.Any(x => x.Rango.Fila1 >= 95), string.Join(" ", piezas.Select(x => x.Rango.ToString())));
            }

            foreach (var conImagen in new[] { false, true })
            {
                var cual = (conImagen ? "con imágenes de Excel" : "como tablas de Word") + ", " + como;
                var doc = armador.Armar(p, imagenes: conImagen ? Imagenes(armador, p, carpeta) : null);
                var b235 = De(doc, "2.3.5");
                var tablas = b235.OfType<BloqueTabla>().ToList();
                var imagenes = b235.OfType<BloqueImagenCalculo>().ToList();
                Check($"[40.C] 2.3.5 {cual}: ningún pedazo sin nada que se vea (cada tabla con texto; ni una imagen de renglones en blanco)",
                    (conImagen ? imagenes.Count >= 3 : tablas.Count >= 3)
                    && tablas.All(t => t.Tabla.Filas.Count > 0 && t.Tabla.Filas.Any(f => f.Celdas.Any(c => c is not null && c.Texto.Trim().Length > 0)))
                    && imagenes.All(i => !RangoCeldas.TryParse(i.Rango, out var r) || r.Fila1 <= 89)
                    && tablas.All(t => t.Tabla.Rango.Fila1 <= 89),
                    string.Join(" | ", b235.Select(b => b is BloqueTabla t ? "T " + t.Tabla.Rango : b is BloqueImagenCalculo ic ? "I " + ic.Rango : b.GetType().Name)));
                var docx = Path.Combine(carpeta, $"c-{(conImagen ? "imagen" : "tabla")}-{rango?.Replace(":", "") ?? "area"}.docx");
                GeneradorWord.Escribir(doc, docx);
                var w = Documento(docx);
                var i0 = w.IndexOf("2.3.5 MOMENTOS TORSIONANTES</w:t>", w.IndexOf("2.3.5 MOMENTOS TORSIONANTES</w:t>", StringComparison.Ordinal) + 10, StringComparison.Ordinal);
                var i1 = w.IndexOf("2.3.6 ", i0, StringComparison.Ordinal);
                var tramo = i0 > 0 && i1 > i0 ? w[i0..i1] : string.Empty;
                RevisarSaltos(tramo, $"2.3.5 {cual}");
                RevisarSaltos(w, $"todo el Word {cual}");
            }
        }

        dinamico.Rango = viejo;
        File.WriteAllBytes(ruta, original);
        File.SetLastWriteTimeUtc(ruta, new DateTime(2020, 1, 1, 0, 0, 3, DateTimeKind.Utc));
    }

    /// <summary>El libro con otra area de impresion (el texto del nombre _xlnm.Print_Area cambiado en xl/workbook.xml).</summary>
    private static byte[] ConAreaDeImpresion(byte[] libro, string antes, string despues)
    {
        using var ms = new MemoryStream();
        ms.Write(libro);

        using (var z = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            var e = z.GetEntry("xl/workbook.xml")!;
            string xml;

            using (var r = new StreamReader(e.Open()))
            {
                xml = r.ReadToEnd();
            }

            var cambiado = xml.Replace(WebUtility.HtmlEncode(antes).Replace("&#39;", "'"), WebUtility.HtmlEncode(despues).Replace("&#39;", "'"), StringComparison.Ordinal);

            if (cambiado == xml)
            {
                throw new InvalidOperationException("No se encontró el área de impresión " + antes);
            }

            e.Delete();
            var n = z.CreateEntry("xl/workbook.xml");

            using var w = new StreamWriter(n.Open(), new UTF8Encoding(false));
            w.Write(cambiado);
        }

        return ms.ToArray();
    }

    /// <summary>En el XML del cuerpo: sin dos saltos seguidos, sin un parrafo suelto entre una tabla y el que empieza hoja nueva.</summary>
    internal static void RevisarSaltos(string w, string cual)
    {
        var parrafos = Regex.Matches(w, "<w:p>(?:(?!</w:p>).)*?</w:p>|<w:p/>|</w:tbl>|<w:tbl>", RegexOptions.Singleline).Select(m => m.Value).ToList();
        bool Salto(string x) => x.Contains("<w:pageBreakBefore/>", StringComparison.Ordinal) || x.Contains("<w:br w:type=\"page\"/>", StringComparison.Ordinal)
                                || x.Contains("<w:sectPr", StringComparison.Ordinal);
        bool Vacio(string x) => x == "<w:p/>" || (!x.Contains("<w:r>", StringComparison.Ordinal) && !x.Contains("<w:r ", StringComparison.Ordinal) && !Salto(x));
        var dobles = 0;
        var sueltos = 0;
        var trasTabla = 0;

        for (var k = 1; k < parrafos.Count; k++)
        {
            // Un salto y, sin nada en medio, otro (el de un parrafo con pageBreakBefore, un w:br o un cambio de apartado).
            var a = parrafos[k - 1];
            var b = parrafos[k];

            if (Salto(a) && Salto(b) && !a.Contains("<w:sectPr", StringComparison.Ordinal) && !a.Contains("<w:drawing>", StringComparison.Ordinal)
                && !a.Contains("<w:t", StringComparison.Ordinal))
            {
                dobles++;
            }

            // Detras de una tabla, un parrafo vacio y luego el del salto: el vacio es el que se iba solo a otra hoja.
            if (a == "</w:tbl>" && Vacio(b) && k + 1 < parrafos.Count && Salto(parrafos[k + 1]))
            {
                sueltos++;
            }

            if (a == "</w:tbl>" && b.StartsWith("<w:p>", StringComparison.Ordinal) && b.Contains("<w:br w:type=\"page\"/>", StringComparison.Ordinal))
            {
                trasTabla++;
            }
        }

        var trasImagen = Regex.Matches(w, "</w:drawing></w:r></w:p><w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>").Count;
        Check($"[40.C] {cual}: nunca dos saltos de página seguidos, ni un párrafo vacío entre una tabla y su hoja nueva, ni un salto suelto tras una tabla o una imagen",
            w.Length > 0 && dobles == 0 && sueltos == 0 && trasTabla == 0 && trasImagen == 0, $"{dobles} dobles, {sueltos} sueltos, {trasTabla} tras tabla, {trasImagen} tras imagen");
    }

    private static List<Bloque> De(MemoriaArmada m, string numero)
    {
        var i = m.Cuerpo.FindIndex(b => b is BloqueTitulo t && t.Numero == numero);
        var j = i < 0 ? -1 : m.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : m.Cuerpo.GetRange(i + 1, (j < 0 ? m.Cuerpo.Count : j) - i - 1);
    }

    private static string Documento(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        using var r = new StreamReader(z.GetEntry("word/document.xml")!.Open());
        return r.ReadToEnd();
    }

    private static List<byte[]> Emfs(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        var res = new List<byte[]>();

        foreach (var e in z.Entries.Where(x => x.FullName.EndsWith(".emf", StringComparison.OrdinalIgnoreCase)))
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            res.Add(ms.ToArray());
        }

        return res;
    }

    internal static Dictionary<string, string> Imagenes(ArmadorMemoria armador, ProyectoMemoria p, string carpeta)
    {
        var imagenes = new Dictionary<string, string>();
        var libros = new Dictionary<string, LibroConFormato>(StringComparer.OrdinalIgnoreCase);
        var dir = Path.Combine(carpeta, "imagenes-excel");
        Directory.CreateDirectory(dir);

        foreach (var pd in armador.PedidosDeImagen(p).Where(x => x.Grafico is null))
        {
            if (!libros.TryGetValue(pd.Ruta, out var libro))
            {
                libros[pd.Ruta] = libro = LibroConFormato.Abrir(pd.Ruta);
            }

            var h = libro.Hoja(pd.Hoja)!;
            var rr = pd.Pieza.Rango;
            var ancho = Enumerable.Range(rr.Columna1, rr.Columnas).Where(c => !h.ColumnasOcultas.Contains(c) && !pd.Pieza.ColumnasFuera.Contains(c))
                .Sum(c => TablaDeHoja.AnchoEnPuntos(h.AnchoColumna(c)));
            var alto = Enumerable.Range(rr.Fila1, rr.Filas).Where(f => !h.FilasOcultas.Contains(f) && !pd.Pieza.FilasFuera.Contains(f)).Sum(h.AltoFila);
            var png = Path.Combine(dir, $"p{imagenes.Count}.png");
            File.WriteAllBytes(png, PngBlanco(200, Math.Max(1, (int)Math.Round(200 * alto / Math.Max(1, ancho)))));
            imagenes[pd.Clave] = png;
        }

        return imagenes;
    }

    internal static byte[] PngBlanco(int ancho, int alto)
    {
        var px = new byte[ancho * alto * 3];
        Array.Fill(px, (byte)255);
        return CadLink.Memorias.Salida.Png.Rgb(ancho, alto, px);
    }
}
