using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Vista3D;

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
        Figuras3D(carpetaHojas, Path.Combine(salida, "figuras3d"));
        ElMaterial();
        LasVistas(Path.Combine(salida, "vistas"));
        LaIdentificacion();
        ElBoton(carpetaHojas, Path.Combine(salida, "boton"));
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
            var b235 = Bloques(doc, "2.3.5");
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
                var b235 = Bloques(doc, "2.3.5");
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

    private static List<Bloque> Bloques(MemoriaArmada m, string numero)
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


    // ------------------------------------------------------------------------------------ A. «Figuras 3D» de la memoria

    private static void Figuras3D(string carpetaHojas, string carpeta)
    {
        var (p, _, modos) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        List<BloqueDibujo> Modos(ProyectoMemoria pm) => new ArmadorMemoria(carpeta).Armar(pm).Cuerpo.OfType<BloqueDibujo>()
            .Where(b => b.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal)).ToList();
        bool Extruidas(List<BloqueDibujo> l) => l.Count == 3 && l.All(f => f.Figura.Escenas[0].Planas().Any(x => x.Capa is "barra-extruida" or "area-extruida"));
        bool DeLineas(List<BloqueDibujo> l) => l.Count == 3 && l.All(f => f.Figura.Escenas[0].Planas().All(x => x.Capa is not ("barra-extruida" or "area-extruida")));

        Check("[40.A] sin escoger nada (ni en la memoria ni en la hoja): los modos de 2.3.3 con líneas", DeLineas(Modos(p)));
        p.Figuras3D = EstiloDeVista3D.Extruido;
        var armador = new ArmadorMemoria(carpeta);
        var conLineas = armador.Armar(new ProyectoMemoria { Secciones = p.Secciones, Datos = p.Datos, SeccionesEnOrden = true });
        var extruidas = armador.Armar(p);
        var ext = extruidas.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal)).ToList();
        Check("[40.A] «Figuras 3D: Extruido» en la memoria: los modos salen extruidos aunque la hoja diga nada (y con el mismo armador se rehacen)",
            Extruidas(ext) && DeLineas(conLineas.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal)).ToList()));
        var desp = extruidas.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Hoja == "DESPLAZAMIENTOS HORIZONTALES").ToList();
        Check("[40.A] … y los desplazamientos de 2.3.6 y 2.3.7 también", desp.Count == 4
            && desp.All(f => f.Figura.Escenas[0].Planas().Any(x => x.Capa is "barra-extruida" or "area-extruida")), desp.Count.ToString(Inv));

        // La hoja con «Extruido» y la memoria con «Líneas»: gana la memoria; sin escoger en la memoria, la hoja.
        var cm = LibroCalculo.Abrir(modos!);
        cm.Escribir("MODOS", LibroCalculo.FilaDeDatos, 15, EstiloDeVista3D.Extruido, out _);
        cm.Guardar(modos!);
        p.Figuras3D = EstiloDeVista3D.Lineas;
        Check("[40.A] la hoja con «Extruido» y la memoria con «Líneas»: gana la memoria (líneas)", DeLineas(Modos(p)));
        p.Figuras3D = null;
        Check("[40.A] sin escoger en la memoria: lo de la hoja («Extruido»)", Extruidas(Modos(p)));
        Check("[40.A] la regla sola: memoria > hoja > líneas; un valor raro en la memoria no cuenta",
            EstiloDeVista3D.EnLaMemoria("extruido", "lineas") && !EstiloDeVista3D.EnLaMemoria("lineas", "extruido") && EstiloDeVista3D.EnLaMemoria(null, "extruido")
            && !EstiloDeVista3D.EnLaMemoria(null, null) && EstiloDeVista3D.EnLaMemoria("solido", "extruido"));

        // En el .memoria.json.
        var ruta = Path.Combine(carpeta, "p.memoria.json");
        p.Figuras3D = EstiloDeVista3D.Extruido;
        ArchivoMemoria.Guardar(p, ruta);
        var leida = ArchivoMemoria.Leer(ruta);
        p.Figuras3D = null;
        ArchivoMemoria.Guardar(p, ruta);
        Check("[40.A] se guarda en el .memoria.json («Figuras3D»: «extruido») y una memoria sin escoger no lo escribe",
            leida.Figuras3D == EstiloDeVista3D.Extruido && !File.ReadAllText(ruta).Contains("Figuras3D", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------------------------ D y E. el material

    private static void ElMaterial()
    {
        MaterialDeVista Mat(string seccion, string material = "", string tipo = "", string forma = "RECT", TipoPieza3D t = TipoPieza3D.Columna) =>
            ModeloParaVistas.De(new Pieza3D { Tipo = t, Seccion = seccion, Material = material, TipoMaterial = tipo, Forma = forma });
        var casos = new (MaterialDeVista Sale, MaterialDeVista Debe, string Que)[]
        {
            (Mat("MURO 15", "MAMPOSTERIA", t: TipoPieza3D.Muro), MaterialDeVista.Mamposteria, "material MAMPOSTERIA"),
            (Mat("MURO DE TABIQUE 15CM", "CONC250", "concreto", t: TipoPieza3D.Muro), MaterialDeVista.Mamposteria, "TABIQUE en el nombre (gana al tipo)"),
            (Mat("MAMPO/APLANADO INTERIOR 15 CM", t: TipoPieza3D.Muro), MaterialDeVista.Mamposteria, "MAMPO/APLANADO"),
            (Mat("BLOCK 12", t: TipoPieza3D.Muro), MaterialDeVista.Mamposteria, "BLOCK"),
            (Mat("IPR12X8"), MaterialDeVista.Acero, "IPR12X8"),
            (Mat("C1", "A992Fy50"), MaterialDeVista.Acero, "material A992Fy50"),
            (Mat("HSS 8X8X1/4"), MaterialDeVista.Acero, "HSS"),
            (Mat("PTR 4X4"), MaterialDeVista.Acero, "PTR"),
            (Mat("C-1", "MAT1", "acero"), MaterialDeVista.Acero, "tipo acero de ETABS"),
            (Mat("W-1", forma: "I"), MaterialDeVista.Acero, "forma I"),
            (Mat("VIGA MADERA 5X20"), MaterialDeVista.Madera, "MADERA"),
            (Mat("K 15X20", "CONC"), MaterialDeVista.Concreto, "CONC"),
            (Mat("LOSA 12", t: TipoPieza3D.Losa), MaterialDeVista.Concreto, "sin nada: concreto"),
            (Mat("M1", "MAT2", "8", t: TipoPieza3D.Muro), MaterialDeVista.Mamposteria, "tipo 8 (Masonry)"),
        };
        var mal = casos.Where(c => c.Sale != c.Debe).ToList();
        Check("[40.D] el material de cada pieza: el del modelo (nombre y tipo) o, si no dice, por el nombre de la sección; si nada, concreto",
            mal.Count == 0, string.Join(" | ", mal.Select(c => $"{c.Que}: {c.Sale}")));

        var casa = CasaDeEjemplo();
        var vuelta = ModeloParaVistas.DeJson(casa.Json());
        Check("[40.F] el modelo guardado (modelo3d.json) se lee igual: piezas, secciones, materiales, contornos y vértices",
            vuelta.Json() == casa.Json() && vuelta.Piezas.Count == casa.Piezas.Count && vuelta.Piezas.Any(x => x.Forma == "I" && x.Contorno.Length == 24)
            && vuelta.Piezas.Count(x => x.Vertices3D.Count == 4) == casa.Piezas.Count(x => x.Vertices3D.Count == 4) && vuelta.Huella == casa.Huella);
        var malo = false;

        try
        {
            ModeloParaVistas.DeJson("{\"version\":99,\"piezas\":[]}");
        }
        catch (InvalidDataException)
        {
            malo = true;
        }

        Check("[40.F] un modelo de una versión más nueva no se lee (InvalidDataException)", malo);
    }

    // ------------------------------------------------------------------------------------ D. las vistas de 2.1.1

    private static void LasVistas(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var casa = CasaDeEjemplo();
        var pintadas = new Dictionary<VistaDelRender, VistasDelModelo.VistaPintada>();

        foreach (var v in VistasDelModelo.Todas)
        {
            pintadas[v] = VistasDelModelo.Pintar(casa, v);
            File.WriteAllBytes(Path.Combine(carpeta, VistasDelModelo.Nombre(v) + ".png"), pintadas[v].Png());
        }

        // Ronda 26: recortadas al edificio (sin el fondo): cada una mide lo suyo, dentro de 2400 × 1860.
        Check("[40.D] cuatro vistas (frontal, lateral, posterior y azotea) recortadas dentro de 2400 × 1860 px, en PNG con sus ppp",
            pintadas.Count == 4 && pintadas.Values.All(x => x.Ancho is > 600 and <= 2400 && x.Alto is > 400 and <= 1860)
            && pintadas.Values.All(x => x.Png() is var b && b.Length > 10_000 && MedidasImagen.Pixeles(b) == (x.Ancho, x.Alto) && MedidasImagen.Resolucion(b) is > 150));
        Check("[40.D] cada vista en unos segundos (menos de 20 s cada una, aquí sin tarjeta de video)", pintadas.Values.All(x => x.Milisegundos < 20_000),
            string.Join(" ", pintadas.Select(x => $"{x.Key} {x.Value.Milisegundos:0} ms")));

        // Lo que se ve (ronda 26: sin cielo ni piso): las esquinas en blanco, el edificio en medio y cada material con su color.
        var f = pintadas[VistaDelRender.Frontal];
        Check("[40.D] sin fondo: las cuatro esquinas de cada vista en blanco (el papel), sin cielo azul ni piso gris",
            pintadas.Values.All(v => new[] { v.Pixel(1, 1), v.Pixel(v.Ancho - 2, 1), v.Pixel(1, v.Alto - 2), v.Pixel(v.Ancho - 2, v.Alto - 2) }
                .All(p => p.R >= 250 && p.G >= 250 && p.B >= 250)));
        int Cuenta(VistasDelModelo.VistaPintada v, Func<(byte R, byte G, byte B), bool> es)
        {
            var n = 0;

            for (var y = 0; y < v.Alto; y += 3)
            {
                for (var x = 0; x < v.Ancho; x += 3)
                {
                    n += es(v.Pixel(x, y)) ? 1 : 0;
                }
            }

            return n;
        }

        var ladrillo = Cuenta(f, q => q.R > 90 && q.R > q.G * 1.6 && q.R > q.B * 1.8);
        var mortero = Cuenta(f, q => q.R > 150 && q.G > 140 && q.B > 120 && q.R - q.B is > 10 and < 45);
        var acero = Cuenta(pintadas[VistaDelRender.Lateral], q => q.B > q.R + 15 && q.B > 70 && q.G < 160 && q.R < 140);
        var madera = Cuenta(f, q => q.R > 60 && q.R > q.B * 1.6 && q.G > q.B * 1.15 && q.R < q.G * 1.6);
        var total = (f.Ancho / 3) * (f.Alto / 3);
        Check("[40.D] la vista frontal: los muros de tabique rojo (más del 10 % de la imagen), con sus juntas de mortero; la pérgola de madera; en la lateral, las columnas de acero",
            ladrillo > total / 10 && mortero > 1000 && madera > 200 && acero > 200, $"ladrillo {ladrillo}, mortero {mortero}, madera {madera}, acero {acero} de {total}");

        // La textura del tabique: en un renglon que cruza el muro, muchos cambios (juntas) y no un color liso.
        var variacion = Enumerable.Range(0, 200).Select(k => f.Pixel(f.Ancho / 2, (f.Alto / 2) + k)).Distinct().Count();
        Check("[40.D] las caras llevan textura (no un color liso): muchos tonos en una columna de 200 px", variacion > 60, variacion.ToString(Inv));

        // Cada vista desde su lado: las cuatro distintas y la de la azotea ve la losa de arriba más que ningún muro.
        var distintas = pintadas.Values.Select(x => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(x.Rgb))).Distinct().Count();
        var azotea = pintadas[VistaDelRender.Azotea];
        var concreto = Cuenta(azotea, q => Math.Abs(q.R - q.G) < 12 && Math.Abs(q.G - q.B) < 14 && q.R is > 150 and < 235);
        Check("[40.D] las cuatro vistas son distintas (cada una desde su lado) y la de la azotea es sobre todo losa de concreto",
            distintas == 4 && concreto > Cuenta(azotea, q => q.R > 90 && q.R > q.G * 1.6 && q.R > q.B * 1.8) * 2, $"{distintas} distintas, concreto {concreto}");
        Check("[40.D] pintar dos veces da la misma imagen (sin azar)", VistasDelModelo.Pintar(casa, VistaDelRender.Lateral, 600, 465).Rgb
            .AsSpan().SequenceEqual(VistasDelModelo.Pintar(casa, VistaDelRender.Lateral, 600, 465).Rgb));
        var errorVacio = false;

        try
        {
            VistasDelModelo.Pintar(new ModeloParaVistas(), VistaDelRender.Frontal);
        }
        catch (ArgumentException)
        {
            errorVacio = true;
        }

        Check("[40.D] un modelo sin piezas no se pinta (ArgumentException, que el botón dice)", errorVacio);
        Check("[40.D] los pies de la memoria modelo: «Vista frontal de la edificación en 3D» … «Vista superior (azotea) de la edificación en 3D»",
            VistasDelModelo.Todas.Select(VistasDelModelo.Pie).SequenceEqual(new[]
            {
                "Vista frontal de la edificación en 3D", "Vista lateral de la edificación en 3D", "Vista posterior de la edificación en 3D",
                "Vista superior (azotea) de la edificación en 3D",
            }));
    }

    // ------------------------------------------------------------------------------------ E. 2.2.1

    private static void LaIdentificacion()
    {
        var casa = CasaDeEjemplo();

        foreach (var que in new[] { IdentificacionDeElementos.Que.MurosYLosas, IdentificacionDeElementos.Que.Barras })
        {
            for (var lado = 0; lado < 2; lado++)
            {
                var f = IdentificacionDeElementos.Dibujar(casa, que, lado)!;
                var cual = IdentificacionDeElementos.Pie(que, lado);
                var textos = f.Escena.Primitivas.OfType<Texto>().Where(t => t.Capa == "nombre").ToList();
                var muros = que == IdentificacionDeElementos.Que.MurosYLosas;
                var piezas = f.Rotulos.Select(r => casa.Piezas[r.Pieza]).ToList();
                Check($"[40.E] {cual}: solo {(muros ? "muros y losas" : "barras")}, cada una con el nombre de su sección",
                    piezas.Count >= 6 && piezas.All(x => (x.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa) == muros)
                    && f.Rotulos.All(r => r.Texto == casa.Piezas[r.Pieza].Seccion)
                    && (muros ? !f.Escena.Primitivas.Any(x => x.Capa == "barra") : !f.Escena.Primitivas.Any(x => x.Capa == "area")),
                    $"{f.Rotulos.Count} nombres");
                var encimados = f.Rotulos.SelectMany((a, i) => f.Rotulos.Skip(i + 1).Where(b => a.X0 < b.X1 && a.X1 > b.X0 && a.Y0 < b.Y1 && a.Y1 > b.Y0)).Count();
                Check($"[40.E] {cual}: un nombre por elemento, ninguno encimado con otro, todos dentro del dibujo y con letra de 6.5 a 11 px",
                    encimados == 0 && f.Rotulos.Select(r => r.Pieza).Distinct().Count() == f.Rotulos.Count
                    && f.Rotulos.All(r => r.X0 >= 0 && r.X1 <= IdentificacionDeElementos.AnchoDelModelo && r.Y0 >= 0 && r.Y1 <= IdentificacionDeElementos.Alto)
                    && textos.All(t => t.Tamano is >= IdentificacionDeElementos.LetraMinima and <= IdentificacionDeElementos.LetraMaxima), $"{encimados} encimados");
                var leyenda = f.Escena.Primitivas.OfType<Texto>().Where(t => t.Capa == "leyenda").Select(t => t.Cadena).ToList();
                var secciones = casa.Piezas.Where(x => (x.Tipo is TipoPieza3D.Muro or TipoPieza3D.Losa) == muros).Select(x => x.Seccion).Distinct().ToList();
                Check($"[40.E] {cual}: la leyenda con cada {(muros ? "propiedad" : "sección")} (su color distinto y cuántos la usan)",
                    secciones.All(x => leyenda.Any(l => l.StartsWith(x + " (", StringComparison.Ordinal))) && f.Leyenda.Select(x => x.Color).Distinct().Count() == f.Leyenda.Count
                    && f.Leyenda.Sum(x => x.Cuantos) == f.Elementos, string.Join(" | ", leyenda));
                var emf = LectorEmf.Leer(IdentificacionDeElementos.Emf(f, cual));
                var svg = IdentificacionDeElementos.Svg(f);
                Check($"[40.E] {cual}: el EMF (Word) es válido y lleva los nombres como texto; el SVG (vista previa) también",
                    emf.Bien && f.Rotulos.All(r => emf.Dibujos.Any(d => d.Cadena == r.Texto)) && f.Rotulos.All(r => svg.Contains(">" + WebUtility.HtmlEncode(r.Texto) + "<", StringComparison.Ordinal)),
                    string.Join("; ", emf.Problemas.Take(2)));
            }
        }

        var mamp = IdentificacionDeElementos.Colores(casa.Piezas, IdentificacionDeElementos.Que.MurosYLosas);
        var rojo = mamp.First(x => x.Seccion == "MURO DE MAMPOSTERIA 15CM").Color;
        var losa = mamp.First(x => x.Seccion == "LOSA DE CONCRETO 12CM").Color;
        Check("[40.E] como ETABS: los muros de mampostería en rojo y las losas en gris o café claro", rojo.R > 150 && rojo.G < 80 && losa.R > 140 && Math.Abs(losa.R - losa.B) < 70);
        Check("[40.E] un modelo sin barras no da figura de barras (null)",
            IdentificacionDeElementos.Dibujar(new ModeloParaVistas { Piezas = { casa.Piezas.First(x => x.Tipo == TipoPieza3D.Muro) } }, IdentificacionDeElementos.Que.Barras, 0) is null);
    }

    // ------------------------------------------------------------------------------------ F. el boton

    private static void ElBoton(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "VISTAS" });

        // Sin 2.1.1 ni 2.2.1 (alguien las quito): el boton las vuelve a crear en su lugar.
        p.Secciones.RemoveAll(x => x.Plantilla is "modelo-3d" or "identificacion" or "datos-salida");
        var casa = CasaDeEjemplo();
        var pasos = new List<string>();
        var r = VistasEnLaMemoria.Agregar(p, carpeta, casa, pasos.Add);
        var numeros = EditorMemoria.NumerarVisibles(p);
        var s211 = p.Secciones.First(x => x.Plantilla == "modelo-3d");
        var s221 = p.Secciones.First(x => x.Plantilla == "identificacion");
        Check("[40.F] «Agregar vistas del modelo»: crea 2.1.1 RENDERIZADO Y MODELO EN 3D y 2.2 DATOS DE SALIDA con 2.2.1 IDENTIFICACIÓN DE ELEMENTOS en su lugar",
            numeros.TryGetValue(s211, out var n1) && n1 == "2.1.1" && numeros.TryGetValue(s221, out var n2) && n2 == "2.2.1"
            && numeros.First(x => x.Key.Plantilla == "datos-salida").Value == "2.2" && numeros.First(x => x.Key.Plantilla == "sismo").Value == "2.3",
            string.Join(" ", numeros.Where(x => x.Key.Nivel > 1 && x.Value.StartsWith("2.", StringComparison.Ordinal)).Select(x => x.Value + " " + x.Key.Titulo)));
        // Ronda 26: cada una del ancho en que caben dos con su pie en una hoja (DosPorHoja), sin pasar del ancho util ni de 440 pt en 2.2.1.
        Check("[40.F] … con las cuatro vistas en 2.1.1 (PNG, dos por hoja) y las cuatro de 2.2.1 (EMF con su SVG, hasta 440 pt)",
            r.FigurasRender == 4 && r.FigurasIdentificacion == 4 && s211.Imagenes.Count == 4 && s221.Imagenes.Count == 4
            && s211.Imagenes.All(i => i.Archivo.EndsWith(".png", StringComparison.Ordinal) && i.AnchoPt is > 200 and <= 504 && File.Exists(ArchivoMemoria.Absoluta(carpeta, i.Archivo))
                                      && MedidasImagen.Pixeles(File.ReadAllBytes(ArchivoMemoria.Absoluta(carpeta, i.Archivo))) is var (px, py) && Math.Abs((double)i.AnchoPt! - DosPorHoja.AnchoPt(px, py, i.Pie)) < 0.01)
            && s221.Imagenes.All(i => i.AnchoPt is > 200 and <= 440)
            && s221.Imagenes.All(i => i.Archivo.EndsWith(".emf", StringComparison.Ordinal) && File.Exists(Path.ChangeExtension(ArchivoMemoria.Absoluta(carpeta, i.Archivo), ".svg")))
            && File.Exists(ModeloParaVistas.Ruta(carpeta)) && r.Avisos.Count == 0, string.Join(" | ", r.Avisos));
        Check("[40.F] dice en qué va (el guardado, las cuatro vistas y las cuatro figuras)", pasos.Count == 9 && pasos.Any(x => x.Contains("vista frontal", StringComparison.Ordinal)), string.Join(" | ", pasos));

        // En la memoria: la vista previa y el Word.
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        var docx = Path.Combine(carpeta, "vistas.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        var figuras = doc.Figuras.OfType<BloqueImagen>().ToList();
        Check("[40.F] en la memoria: 2.1.1 con «Fig. 2.1 Vista frontal de la edificación en 3D» … y 2.2.1 con «Secciones de muros de carga y losas (vista frontal)» …",
            figuras.Count == 8 && figuras[0].Numero == "2.1" && figuras[0].Pie == "Vista frontal de la edificación en 3D" && figuras[4].Pie.StartsWith("Secciones de muros de carga y losas", StringComparison.Ordinal)
            && html.Contains("Fig. 2.1 Vista frontal de la edificación en 3D", StringComparison.Ordinal), string.Join(" | ", figuras.Select(x => x.Numero + " " + x.Pie)));
        Check("[40.F] la vista previa: las de 2.2.1 con su SVG (el navegador no dibuja EMF) y cada una a su ancho",
            Regex.Matches(html, "secciones-(muros|barras)-[12]-[0-9a-f]+\\.svg").Count == 4 && !html.Contains(".emf\"", StringComparison.Ordinal)
            && s211.Imagenes.Concat(s221.Imagenes).All(i => html.Contains($"style=\"width:{i.AnchoPt!.Value.ToString("0.##", Inv)}pt\"", StringComparison.Ordinal)));
        var extents = Regex.Matches(w, "<wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>").Select(m => (long.Parse(m.Groups[1].Value, Inv) / 12700.0, long.Parse(m.Groups[2].Value, Inv) / 12700.0)).ToList();
        Check("[40.F] en el Word: las cuatro vistas y las cuatro de 2.2.1 a su ancho (EMF dentro del .docx)",
            s211.Imagenes.Concat(s221.Imagenes).All(i => extents.Any(x => Math.Abs(x.Item1 - i.AnchoPt!.Value) < 0.5))
            && Emfs(docx).Count >= 4 && w.Contains("Vista superior (azotea) de la edificación en 3D", StringComparison.Ordinal));
        RevisarSaltos(w, "el Word con las vistas del modelo");

        // Otra vez (el modelo cambio): se reemplazan el archivo y las figuras; lo que el usuario pego se queda.
        s211.Imagenes.Add(new ImagenMemoria { Archivo = "imagenes\\mi-render.png", Pie = "Render de la fachada" });
        File.WriteAllBytes(Path.Combine(carpeta, "imagenes", "mi-render.png"), PngBlanco(20, 20));
        var viejas = Directory.GetFiles(Path.Combine(carpeta, VistasEnLaMemoria.CarpetaDeFiguras)).Select(Path.GetFileName).ToHashSet();
        casa.Piezas.RemoveAt(casa.Piezas.Count - 1);
        var r2 = VistasEnLaMemoria.Agregar(p, carpeta, casa);
        var nuevas = Directory.GetFiles(Path.Combine(carpeta, VistasEnLaMemoria.CarpetaDeFiguras)).Select(Path.GetFileName).ToHashSet();
        Check("[40.F] leer otra vez reemplaza el modelo y las figuras de CadLink (otros nombres: la vista previa no se queda con las viejas); la figura del usuario se queda",
            r2.FigurasRender == 4 && s211.Imagenes.Count == 5 && s211.Imagenes.Count(VistasEnLaMemoria.EsDeCadLink) == 4 && s211.Imagenes.Any(i => i.Pie == "Render de la fachada")
            && !viejas.Overlaps(nuevas) && nuevas.Count == 4 + 8 && ModeloParaVistas.Leer(carpeta)!.Piezas.Count == casa.Piezas.Count,
            $"{viejas.Count} viejas, {nuevas.Count} nuevas");
        Check("[40.F] una memoria nueva trae 2.1.1 y 2.2.1 en su lugar y el botón no duplica secciones",
            p.Secciones.Count(x => x.Plantilla == "modelo-3d") == 1 && p.Secciones.Count(x => x.Plantilla == "identificacion") == 1
            && p.Secciones.Count(x => x.Plantilla == "datos-entrada") == 1 && p.Secciones.Count(x => x.Plantilla == "datos-salida") == 1);
        _ = carpetaHojas;
    }

    // ------------------------------------------------------------------------------------ el modelo de ejemplo

    /// <summary>
    /// Una casa de dos niveles como las de la memoria modelo: muros de mamposteria de 15 cm entre castillos de 15 × 15, con puerta y
    /// ventanas en la fachada, losas de concreto de 12 cm, dalas de 15 × 25; una cochera con columnas de acero (cajon) y una trabe IPR; y
    /// una pergola de madera en la azotea. Como lo guardaria «Agregar vistas del modelo» (Pieza3D con su material).
    /// </summary>
    internal static ModeloParaVistas CasaDeEjemplo()
    {
        var m = new ModeloParaVistas { Programa = "ETABS", Modelo = "CASA DE EJEMPLO.EDB", Leido = "2025-01-01 00:00" };
        double[] xs = { 0, 4, 8 };
        double[] ys = { 0, 5, 10 };
        double[] zs = { 0, 2.7, 5.4 };
        string[] niveles = { "Base", "Nivel 1", "Azotea" };
        var n = 0;

        Pieza3D Barra(TipoPieza3D t, string nivel, string seccion, string material, double b, double h, (double, double, double) a, (double, double, double) z2)
        {
            var p = new Pieza3D
            {
                Tipo = t, Id = "F" + (++n).ToString(Inv), Nivel = nivel, Seccion = seccion, Material = material, Ancho = b, Peralte = h,
                X1 = a.Item1, Y1 = a.Item2, Z1 = a.Item3, X2 = z2.Item1, Y2 = z2.Item2, Z2 = z2.Item3,
                Dimensiones = $"{h * 100:0} x {b * 100:0} cm",
                Contorno = new[] { -b / 2, -h / 2, b / 2, -h / 2, b / 2, h / 2, -b / 2, h / 2 },
            };

            // Las trabes cuelgan de la losa (punto de insercion arriba al centro).
            if (t == TipoPieza3D.Trabe)
            {
                (p.MovidoZI, p.MovidoZJ) = (-h / 2, -h / 2);
            }

            m.Piezas.Add(p);
            return p;
        }

        void Muro(string nivel, double xa, double ya, double xb, double yb, double za, double zb, string seccion = "MURO DE MAMPOSTERIA 15CM")
        {
            var p = new Pieza3D { Tipo = TipoPieza3D.Muro, Id = "W" + (++n).ToString(Inv), Nivel = nivel, Seccion = seccion, Material = "MAMPOSTERIA", Ancho = 0.15 };
            p.Vertices3D.AddRange(new[] { (xa, ya, za), (xb, yb, za), (xb, yb, zb), (xa, ya, zb) });
            m.Piezas.Add(p);
        }

        void Losa(string nivel, double xa, double ya, double xb, double yb, double z, string seccion = "LOSA DE CONCRETO 12CM")
        {
            var p = new Pieza3D { Tipo = TipoPieza3D.Losa, Id = "F" + (++n).ToString(Inv), Nivel = nivel, Seccion = seccion, Material = "CONC250", Ancho = 0.12 };
            p.Vertices3D.AddRange(new[] { (xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z) });
            m.Piezas.Add(p);
        }

        for (var k = 0; k < 2; k++)
        {
            var (za, zb, nivel) = (zs[k], zs[k + 1], niveles[k + 1]);

            foreach (var x in xs)
            {
                foreach (var y in ys)
                {
                    Barra(TipoPieza3D.Columna, nivel, "CASTILLO 15X15", "CONC250", 0.15, 0.15, (x, y, za), (x, y, zb));
                }
            }

            // Las dalas sobre cada eje, a la altura de la losa.
            foreach (var y in ys)
            {
                for (var i = 0; i + 1 < xs.Length; i++)
                {
                    Barra(TipoPieza3D.Trabe, nivel, "DALA 15X25", "CONC250", 0.15, 0.25, (xs[i], y, zb), (xs[i + 1], y, zb));
                }
            }

            foreach (var x in xs)
            {
                for (var j = 0; j + 1 < ys.Length; j++)
                {
                    Barra(TipoPieza3D.Trabe, nivel, "DALA 15X25", "CONC250", 0.15, 0.25, (x, ys[j], zb), (x, ys[j + 1], zb));
                }
            }

            // Los muros: la fachada (y = 0) con puerta y ventana abajo y dos ventanas arriba; los demas, llenos menos una ventana atras.
            if (k == 0)
            {
                Muro(nivel, 0, 0, 1.2, 0, za, zb);
                Muro(nivel, 2.2, 0, 4, 0, za, zb);
                Muro(nivel, 1.2, 0, 2.2, 0, za + 2.1, zb);
            }
            else
            {
                Muro(nivel, 0, 0, 1, 0, za, zb);
                Muro(nivel, 3, 0, 4, 0, za, zb);
                Muro(nivel, 1, 0, 3, 0, za, za + 0.9);
                Muro(nivel, 1, 0, 3, 0, za + 2.1, zb);
            }

            Muro(nivel, 4, 0, 5, 0, za, zb);
            Muro(nivel, 7, 0, 8, 0, za, zb);
            Muro(nivel, 5, 0, 7, 0, za, za + 0.9);
            Muro(nivel, 5, 0, 7, 0, za + 2.1, zb);
            Muro(nivel, 0, 10, 4, 10, za, zb);
            Muro(nivel, 4, 10, 5.5, 10, za, zb);
            Muro(nivel, 6.5, 10, 8, 10, za, zb);
            Muro(nivel, 5.5, 10, 6.5, 10, za, za + 1.0);
            Muro(nivel, 5.5, 10, 6.5, 10, za + 2.1, zb);

            foreach (var x in xs)
            {
                for (var j = 0; j + 1 < ys.Length; j++)
                {
                    Muro(nivel, x, ys[j], x, ys[j + 1], za, zb);
                }
            }

            Muro(nivel, 0, 5, 4, 5, za, zb, "MURO DE TABIQUE 12CM");

            for (var i = 0; i + 1 < xs.Length; i++)
            {
                for (var j = 0; j + 1 < ys.Length; j++)
                {
                    Losa(nivel, xs[i], ys[j], xs[i + 1], ys[j + 1], zb, k == 1 ? "LOSA AZOTEA 10CM" : "LOSA DE CONCRETO 12CM");
                }
            }
        }

        // La cochera: columnas de acero (cajon de 20 × 20) y trabes IPR, con su losa.
        double[] cx = { 8, 11.5 };
        double[] cy = { 0, 5 };

        foreach (var x in cx.Skip(1))
        {
            foreach (var y in cy)
            {
                var c = Barra(TipoPieza3D.Columna, "Nivel 1", "HSS 8X8X1/4", "A500GrB", 0.2, 0.2, (x, y, 0), (x, y, 2.7));
                c.Forma = "CAJON";
                c.Hueco = new[] { -0.09, -0.09, 0.09, -0.09, 0.09, 0.09, -0.09, 0.09 };
            }
        }

        double[] I(double b, double d, double tf, double tw) => new[]
        {
            -b / 2, -d / 2, b / 2, -d / 2, b / 2, -d / 2 + tf, tw / 2, -d / 2 + tf, tw / 2, d / 2 - tf, b / 2, d / 2 - tf, b / 2, d / 2,
            -b / 2, d / 2, -b / 2, d / 2 - tf, -tw / 2, d / 2 - tf, -tw / 2, -d / 2 + tf, -b / 2, -d / 2 + tf,
        };

        foreach (var (a, b) in new[] { ((8.0, 0.0), (11.5, 0.0)), ((8.0, 5.0), (11.5, 5.0)), ((11.5, 0.0), (11.5, 5.0)) })
        {
            var t = Barra(TipoPieza3D.Trabe, "Nivel 1", "IPR 12X6.5", "A992Fy50", 0.165, 0.31, (a.Item1, a.Item2, 2.7), (b.Item1, b.Item2, 2.7));
            t.Forma = "I";
            t.Contorno = I(0.165, 0.31, 0.011, 0.0066);
        }

        Losa("Nivel 1", 8, 0, 11.5, 5, 2.7, "LOSACERO CAL 22");

        // La pergola de madera en la azotea.
        foreach (var x in new[] { 4.5, 5.5, 6.5, 7.5 })
        {
            Barra(TipoPieza3D.Columna, "Pérgola", "POSTE MADERA 10X10", "MADERA PINO", 0.10, 0.10, (x, 7.5, 5.4), (x, 7.5, 7.6));
            Barra(TipoPieza3D.Columna, "Pérgola", "POSTE MADERA 10X10", "MADERA PINO", 0.10, 0.10, (x, 9.5, 5.4), (x, 9.5, 7.6));
            Barra(TipoPieza3D.Trabe, "Pérgola", "VIGA MADERA 5X20", "MADERA PINO", 0.05, 0.20, (x, 7.3, 7.6), (x, 9.7, 7.6));
        }

        // Un pretil de mamposteria en la azotea, al frente.
        Muro("Azotea", 0, 0, 8, 0, 5.4, 6.3, "PRETIL DE TABIQUE 15CM");
        return m;
    }

    /// <summary>«dotnet run -- vistas25-demo [CARPETA]»: las cuatro vistas de la casa de ejemplo en PNG (para mirarlas).</summary>
    public static int Demo(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var casa = CasaDeEjemplo();

        foreach (var v in VistasDelModelo.Todas)
        {
            var p = VistasDelModelo.Pintar(casa, v);
            var ruta = Path.Combine(carpeta, "vistas25-" + VistasDelModelo.Nombre(v) + ".png");
            File.WriteAllBytes(ruta, p.Png());
            Console.WriteLine(VistasDelModelo.Describir(v, p) + " → " + ruta);
        }

        foreach (var que in new[] { IdentificacionDeElementos.Que.MurosYLosas, IdentificacionDeElementos.Que.Barras })
        {
            for (var lado = 0; lado < IdentificacionDeElementos.Lados.Count; lado++)
            {
                var f = IdentificacionDeElementos.Dibujar(casa, que, lado)!;
                var ruta = Path.Combine(carpeta, "vistas25-" + IdentificacionDeElementos.Nombre(que, lado) + ".svg");
                File.WriteAllText(ruta, IdentificacionDeElementos.Svg(f));
                File.WriteAllBytes(Path.ChangeExtension(ruta, ".emf"), IdentificacionDeElementos.Emf(f, "demo"));
                Console.WriteLine($"{IdentificacionDeElementos.Nombre(que, lado)}: {f.Rotulos.Count} nombres de {f.Elementos} elementos → {ruta}");
            }
        }

        return 0;
    }
}
