using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [19] LA MEMORIA: UNA SOLA SECCION POR LIBRO, LO QUE NO APLICA NO SALE, Y LOS DIBUJOS
//
//  1. Sin capitulos duplicados: tres copias del libro de trabes y tres de zapata aislada (con otros
//     nombres y medidas en sus hojas) salen como «4.2 DISEÑO DE TRABES DE CONCRETO» y «5.1 DISEÑO DE
//     ZAPATAS AISLADAS», una vez en el indice, en la portada del capitulo y en el Word, y adentro cada
//     copia con su subtitulo; las figuras siguen la numeracion del capitulo. El orden es el del
//     catalogo (los muros de concreto, agregados despues, son la 4.1). Una memoria de antes, con las
//     copias en secciones separadas y en otro orden, se abre junta y en orden sin perder nada.
//  2. Lo que no se ocupa no sale: el reforzamiento con placas de la trabe con «¿Refuerza? = NO» no
//     sale (tabla, vista previa, Word e imagen de Excel en partes) y con SI si; los demas bloques de
//     BloquesOpcionales se encuentran en sus libros, y algunos se prueban con las dos opciones.
//  3. Los dibujos: los croquis de las hojas (formas de Excel, casi todos fuera del area de impresion)
//     salen despues de su pedazo, como escena del motor en la vista previa y EMF en el Word, sin Excel
//     y con la imagen de Excel (solo los que Excel no copio); el refuerzo del muro sale como figura
//     numerada despues de MURO (y de DATOS de Rev. Muros), con sus notas; la casilla los quita.
// ============================================================================

internal static class PruebaMemoriaJunta
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        Juntas(carpetaHojas, Path.Combine(salida, "Edificio con tres trabes"));
        MemoriaVieja(carpetaHojas, Path.Combine(salida, "Memoria vieja con trabes repetidas"));
        LoQueNoAplica(carpetaHojas, Path.Combine(salida, "Lo que no aplica"));
        LosDibujos(carpetaHojas, Path.Combine(salida, "Los dibujos"));
    }

    // ------------------------------------------------------------------------------------ 3

    private static List<(string Nombre, byte[] Datos)> Emfs(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        return z.Entries.Where(e => e.FullName.StartsWith("word/media/", StringComparison.Ordinal) && e.FullName.EndsWith(".emf", StringComparison.Ordinal))
            .Select(e =>
            {
                using var ms = new MemoryStream();
                using (var st = e.Open())
                {
                    st.CopyTo(ms);
                }

                return (e.FullName, ms.ToArray());
            }).ToList();
    }

    private static void LosDibujos(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);

        // Los croquis de CONEXION CORTANTE: el area de impresion es B:E y los croquis van de la E a la R y abajo.
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "LOS DIBUJOS" });
        var acero = Agregar(p, carpetaHojas, carpeta, "acero");
        acero.Fuente!.Hojas = new List<HojaIncluida> { new() { Nombre = "CONEXION CORTANTE" } };
        var armador = new ArmadorMemoria(carpeta);
        var libro = armador.Libro(ArchivoMemoria.Absoluta(carpeta, acero.Fuente.Archivo), out _)!;
        var figuras = DibujosDeHoja.Leer(libro, "CONEXION CORTANTE").Figuras.Where(f => !f.SoloMarcas).ToList();
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var doc = armador.Armar(p);
        var ms = reloj.ElapsedMilliseconds;
        var croquis = doc.Cuerpo.OfType<BloqueCroquis>().ToList();
        Check($"sin Excel, los {figuras.Count} croquis de CONEXION CORTANTE salen en la memoria (antes ninguno), cada uno después del pedazo donde empieza",
            croquis.Count == figuras.Count && croquis.All(c => c.Hoja == "CONEXION CORTANTE" && c.Escena.Primitivas.Count > 10)
            && doc.Cuerpo.IndexOf(croquis[0]) > doc.Cuerpo.FindIndex(b => b is BloqueTabla) && doc.Cuerpo[doc.Cuerpo.IndexOf(croquis[0]) - 1] is BloqueTabla,
            $"{croquis.Count} de {figuras.Count}");
        var primero = figuras[0];
        var esc = croquis[0].Escena;
        var textosEsc = esc.Primitivas.OfType<CadLink.Diseno.Graficos.Texto>().Select(t => t.Cadena).ToList();
        Check("la escena del croquis lleva sus formas y sus textos (con lo que dicen sus celdas), a su tamaño (Excel al 100 %)",
            Math.Abs(esc.Ancho - primero.Caja.Ancho * 4 / 3) < 0.01 && textosEsc.Any(t => t.Contains("Viga secundaria", StringComparison.Ordinal))
            && esc.Primitivas.OfType<CadLink.Diseno.Graficos.Poligono>().Count() >= 5,
            string.Join(" | ", textosEsc.Take(8)));
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(carpeta, "croquis.html"), html, Encoding.UTF8);
        Check($"en la vista previa, cada croquis es un SVG del motor ({ms} ms en armar la memoria)",
            Regex.Matches(html, "<div class=\"croquis\"").Count == croquis.Count);
        var docx = Path.Combine(carpeta, "croquis.docx");
        GeneradorWord.Escribir(doc, docx);
        var emfs = Emfs(docx);
        var leidos = emfs.Select(e => LectorEmf.Leer(e.Datos)).ToList();
        Check("en el Word, cada croquis es un EMF que se lee completo (estructura, objetos, textos de Arial)",
            emfs.Count == croquis.Count && leidos.All(l => l.Bien && l.Registros > 20),
            string.Join(" | ", leidos.SelectMany(l => l.Problemas).Take(5)));
        var w = LeerDocumento(docx);
        Check("y va centrado, sin pie ni número (es parte de la hoja)", Regex.Matches(w, "name=\"croquis.emf\"").Count == croquis.Count && !w.Contains("SEQ Fig", StringComparison.Ordinal));

        // Con la imagen de Excel: solo los que Excel no copio enteros (los de fuera del area).
        var imagenes = new Dictionary<string, string>();
        var png = Path.Combine(carpeta, "pedazo.png");
        File.WriteAllBytes(png, Png1x1());

        foreach (var pd in armador.PedidosDeImagen(p))
        {
            imagenes[pd.Clave] = png;
        }

        var conImagen = armador.Armar(p, imagenes: imagenes).Cuerpo.OfType<BloqueCroquis>().Count();
        var areas = TablaDeHoja.Rangos(libro, libro.Hoja("CONEXION CORTANTE")!, null);
        var adentro = figuras.Count(f => areas.Any(a => f.Celdas.Fila1 >= a.Fila1 && f.Celdas.Fila2 <= a.Fila2 && f.Celdas.Columna1 >= a.Columna1 && f.Celdas.Columna2 <= a.Columna2));
        Check("con la imagen de Excel salen los que Excel no copia (fuera del área de impresión), y no se repiten los de adentro",
            conImagen == figuras.Count - adentro && conImagen > 0, $"{conImagen} de {figuras.Count} ({adentro} adentro)");

        // La casilla de los dibujos los quita.
        acero.Fuente.Diagramas = false;
        Check("con la casilla «Con sus dibujos» apagada no sale ningún croquis", !armador.Armar(p).Cuerpo.OfType<BloqueCroquis>().Any());
        Check("la casilla se ve con los libros que traen croquis o figuras de CadLink (Conexiones de Acero, MUROS DE CONCRETO ARMADO)",
            ArmadorMemoria.TieneFiguras(libro)
            && ArmadorMemoria.TieneFiguras(LibroConFormato.Abrir(Path.Combine(carpetaHojas, "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx"))));

        // El refuerzo del muro de concreto armado: figura numerada despues de MURO (y de su diagrama 3D).
        var q = EditorMemoria.Nueva();
        var muro = Agregar(q, carpetaHojas, carpeta, "muros-concreto");
        var dq = armador.Armar(q);
        var dibujos = dq.Cuerpo.OfType<BloqueDibujo>().ToList();
        var diag = dq.Cuerpo.OfType<BloqueDiagrama>().FirstOrDefault();
        Check("el refuerzo del muro de concreto armado sale como figura numerada (4.2) después del diagrama de MURO, con su pie y sus notas de la norma",
            dibujos.Count == 1 && dibujos[0].Hoja == "MURO" && dibujos[0].Numero == "4.2" && diag is { Numero: "4.1" }
            && dq.Cuerpo.IndexOf(dibujos[0]) == dq.Cuerpo.IndexOf(diag) + 1 && dibujos[0].Figura.Escenas.Count >= 2 && dibujos[0].Figura.Notas.Count > 0
            && dq.Figuras.Select(f => f.Numero).SequenceEqual(new[] { "4.1", "4.2" }),
            string.Join(" | ", dibujos.Select(d => $"{d.Numero} {d.Pie} ({d.Figura.Escenas.Count} escenas, {d.Figura.Notas.Count} notas)")));
        var paginaMuro = GeneradorHtml.Escribir(dq, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(carpeta, "muro.html"), paginaMuro, Encoding.UTF8);
        var htmlM = WebUtility.HtmlDecode(paginaMuro);
        var docxM = Path.Combine(carpeta, "muro.docx");
        GeneradorWord.Escribir(dq, docxM);
        var wM = WebUtility.HtmlDecode(LeerDocumento(docxM));
        var emfM = Emfs(docxM).Select(e => LectorEmf.Leer(e.Datos)).ToList();
        Check("en la vista previa y en el Word: su pie en el índice de figuras, sus SVG o su EMF (que se lee completo) y sus notas",
            dibujos.Count == 1 && htmlM.Contains($"<figcaption>Fig. 4.2 {dibujos[0].Pie}</figcaption>", StringComparison.Ordinal)
            && wM.Contains($"Fig. 4.2 {dibujos[0].Pie}", StringComparison.Ordinal) && wM.Contains(dibujos[0].Figura.Notas[0], StringComparison.Ordinal)
            && emfM.Count >= 2 && emfM.All(l => l.Bien), string.Join(" | ", emfM.SelectMany(l => l.Problemas).Take(3)));
        muro.Fuente!.Diagramas = false;
        Check("con la casilla apagada, ni diagrama ni refuerzo", !armador.Armar(q).Figuras.Any());

        // Rev. Muros: DATOS lleva el muro tipico con el refuerzo de E69.
        var r = EditorMemoria.Nueva();
        var mampo = Agregar(r, carpetaHojas, carpeta, "muros");
        mampo.Fuente!.Hojas = new List<HojaIncluida> { new() { Nombre = "DATOS" } };
        var dr = armador.Armar(r).Cuerpo.OfType<BloqueDibujo>().ToList();
        Check("Rev. Muros: con DATOS en la memoria sale el refuerzo del muro típico como figura numerada, una por lámina de E69",
            dr.Count >= 1 && dr.All(d => d.Hoja == "DATOS" && d.Numero.StartsWith("4.", StringComparison.Ordinal) && d.Pie.Contains("Refuerzo", StringComparison.OrdinalIgnoreCase)),
            string.Join(" | ", dr.Select(d => d.Numero + " " + d.Pie)));
    }

    // ------------------------------------------------------------------------------------ 2

    /// <summary>Los textos de las tablas de una seccion de la memoria armada (los del libro de esa seccion).</summary>
    private static List<string> Textos(MemoriaArmada doc, string libro) =>
        doc.Cuerpo.OfType<BloqueTabla>().Where(t => t.Libro == libro).SelectMany(t => t.Tabla.Filas).SelectMany(f => f.Celdas)
            .Where(c => c is not null && c.Texto.Length > 0).Select(c => c!.Texto.Trim()).ToList();

    private static void LoQueNoAplica(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);

        // Cada bloque de la lista se encuentra en su libro (su titulo, su final y la celda de su condicion): si un
        // libro cambia y ya no se encuentra, el bloque sale siempre (nunca se esconde de mas), y esto lo dice.
        var malos = new List<string>();
        var tabla = new List<string>();

        foreach (var b in BloquesOpcionales.Registrados)
        {
            var libro = LibroConFormato.Abrir(Path.Combine(carpetaHojas, b.Libro));
            var hojas = libro.Hojas.Where(h => b.Hoja.EndsWith('*')
                ? h.Nombre.Trim().StartsWith(b.Hoja[..^1].Trim(), StringComparison.OrdinalIgnoreCase)
                : string.Equals(h.Nombre.Trim(), b.Hoja.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var h in hojas.Select(x => libro.Hoja(x.Nombre)!))
            {
                var z = BloquesOpcionales.Zona(h, b);
                var cumple = BloquesOpcionales.Cumple(libro, h, b.SoloSi, (n, f, c) => libro.Hoja(n)!.Celdas.TryGetValue((f, c), out var x) ? x.Valor : null);

                if (z is null || cumple is null)
                {
                    malos.Add($"{h.Nombre} «{b.Desde}»: {(z is null ? "no se encontró" : "su condición no se entiende")}");
                }
                else
                {
                    tabla.Add($"{h.Nombre} {z.Value.Fila1}-{z.Value.Fila2}{(b.Columnas is null ? string.Empty : " " + b.Columnas)} si {b.SoloSi}: {(cumple.Value ? "sale" : "no sale")}");
                }
            }

            if (hojas.Count == 0)
            {
                malos.Add($"{b.Libro}: no tiene la hoja {b.Hoja}");
            }
        }

        Console.WriteLine("        " + string.Join("\n        ", tabla));
        Check($"los {BloquesOpcionales.Registrados.Count} bloques que dependen de una opción se encuentran en sus libros, con su final y la celda de su condición",
            malos.Count == 0 && tabla.Count >= BloquesOpcionales.Registrados.Count, string.Join(" | ", malos));

        // La trabe: con «¿Refuerza? = NO» (como viene) y con SI.
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "LO QUE NO APLICA" });
        var trabe = Agregar(p, carpetaHojas, carpeta, "trabes");
        var libroTrabe = Path.GetFileName(ArchivoMemoria.Absoluta(carpeta, trabe.Fuente!.Archivo));
        var rutaTrabe = ArchivoMemoria.Absoluta(carpeta, trabe.Fuente.Archivo);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var textos = Textos(doc, libroTrabe);
        Check("con «¿Refuerza? = NO» el bloque «REFORZAMIENTO CON PLACAS DE ACERO» no sale en la memoria; las deflexiones de su lado, sí",
            !textos.Contains("REFORZAMIENTO CON PLACAS DE ACERO") && !textos.Contains("¿Refuerza? =") && !textos.Contains("MR reforz. =")
            && textos.Contains("REVISION DE DEFLEXIONES (13.4)") && textos.Contains("Δ total ≤ Δ adm") && textos.Contains("REVISION POR TORSION (5.8 y 6.3.5.5)"),
            string.Join(" | ", textos.Where(t => t.Contains("REFORZ", StringComparison.Ordinal))));
        var paginaTrabe = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(carpeta, "trabe-sin-reforzamiento.html"), paginaTrabe, Encoding.UTF8);
        var html = WebUtility.HtmlDecode(paginaTrabe);
        var docx = Path.Combine(carpeta, "trabe-sin-reforzamiento.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = WebUtility.HtmlDecode(LeerDocumento(docx));
        Check("ni en la vista previa ni en el Word",
            !html.Contains("REFORZAMIENTO CON PLACAS", StringComparison.Ordinal) && !w.Contains("REFORZAMIENTO CON PLACAS", StringComparison.Ordinal)
            && html.Contains("REVISION DE DEFLEXIONES", StringComparison.Ordinal) && w.Contains("REVISION DE DEFLEXIONES", StringComparison.Ordinal));
        var tablas = doc.Cuerpo.OfType<BloqueTabla>().Where(t => t.Libro == libroTrabe).ToList();
        Check("los renglones que solo traían el reforzamiento (158 a 164) ya no salen, y la tabla cubre su cuadrícula",
            tablas.All(t => !t.Tabla.FilasExcel.Any(f => f is >= 158 and <= 164))
            && tablas.All(t => t.Tabla.Filas.All(f => f.Celdas.Where(c => c is not null).Sum(c => c!.ColSpan) <= t.Tabla.AnchosPt.Count)));

        // Como imagen de Excel: los renglones 135 a 157 van en su propia imagen, sin las columnas del bloque (T:AL), a la
        // misma escala, pegada a la izquierda.
        var pedidos = armador.PedidosDeImagen(p);
        var conBlanco = pedidos.Where(x => x.Hoja == "TRABE" && x.Pieza.ColumnasFuera.Contains(20)).ToList();
        Check("como imagen de Excel, la parte de los renglones 135 a 157 se pide sin las columnas T a AL (las oculta Excel al copiarla)",
            conBlanco.Count == 1 && conBlanco[0].Pieza.Rango.Fila1 == 135 && conBlanco[0].Pieza.Rango.Fila2 == 157
            && conBlanco[0].BloquesDeColumnas.Any(b => b.Desde <= 20 && b.Hasta >= 38),
            string.Join(" | ", pedidos.Where(x => x.Hoja == "TRABE").Select(x => x.Pieza.Firma)));
        var imagenes = new Dictionary<string, string>();
        var png = Path.Combine(carpeta, "pedazo.png");
        File.WriteAllBytes(png, Png1x1());

        foreach (var pd in pedidos)
        {
            imagenes[pd.Clave] = png;
        }

        var conImagen = armador.Armar(p, imagenes: imagenes);
        var partes = conImagen.Cuerpo.OfType<BloqueImagenCalculo>().Where(x => x.Hoja == "TRABE").ToList();
        var angosta = partes.FirstOrDefault(x => x.Fraccion < 0.999);
        Check("y sale a la misma escala que lo demás (menos del ancho de la hoja, desde la orilla izquierda) y sin salto de página antes",
            angosta is { Margen: 0, SaltoAntes: false } && angosta.Fraccion is > 0.3 and < 0.8 && partes.Count(x => x.Fraccion < 0.999) == 1,
            string.Join(" | ", partes.Select(x => $"{x.Rango} {x.Fraccion:0.00} {x.Margen:0.00} {x.SaltoAntes}")));
        var docxImg = Path.Combine(carpeta, "trabe-como-imagen.docx");
        GeneradorWord.Escribir(conImagen, docxImg);
        var wImg = LeerDocumento(docxImg);
        Check("en el Word, esa parte va alineada a la izquierda con su ancho; las otras, centradas al ancho de la hoja",
            Regex.IsMatch(wImg, "<w:ind w:left=\"0\"/><w:jc w:val=\"left\"/></w:pPr><w:r><w:drawing>") && Regex.Matches(wImg, "<w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>").Count >= 2);

        // Con «¿Refuerza? = SI» sale completo.
        Escribir(carpeta, trabe, "TRABE", (136, 24, "SI"));
        var doc2 = armador.Armar(p);
        var textos2 = Textos(doc2, libroTrabe);
        Check("con «¿Refuerza? = SI» el reforzamiento sale completo (sus 30 renglones, hasta «Anclas/cara»)",
            textos2.Contains("REFORZAMIENTO CON PLACAS DE ACERO") && textos2.Contains("MR reforz. =") && textos2.Contains("Anclas/cara =")
            && !armador.PedidosDeImagen(p).Any(x => x.Hoja == "TRABE" && x.Pieza.ColumnasFuera.Contains(20)));

        // El cimiento de piedra: la estabilidad a torsion del de lindero.
        var q = EditorMemoria.Nueva();
        var cimiento = Agregar(q, carpetaHojas, carpeta, "cimiento-piedra");
        var libroCim = Path.GetFileName(ArchivoMemoria.Absoluta(carpeta, cimiento.Fuente!.Archivo));
        var central = Textos(armador.Armar(q), libroCim);
        Escribir(carpeta, cimiento, "CIMIENTO DE PIEDRA", (16, 3, "LINDERO"));
        var lindero = Textos(armador.Armar(q), libroCim);
        Check("cimiento de piedra: «7. CIMIENTO DE LINDERO…» no sale si es CENTRAL y sí si es LINDERO; lo demás sale igual",
            !central.Any(t => t.StartsWith("7. CIMIENTO DE LINDERO", StringComparison.Ordinal)) && lindero.Any(t => t.StartsWith("7. CIMIENTO DE LINDERO", StringComparison.Ordinal))
            && central.Contains("6. PRESIÓN SOBRE EL TERRENO (cargas factorizadas + peso propio)") && central.Any(t => t.StartsWith("8. DALA", StringComparison.Ordinal)));

        // La conexion a cortante: soldada (como viene) o atornillada.
        var a = EditorMemoria.Nueva();
        var acero = Agregar(a, carpetaHojas, carpeta, "acero");
        acero.Fuente!.Hojas = new List<HojaIncluida> { new() { Nombre = "CONEXION CORTANTE" }, new() { Nombre = "PLACA BASE" } };
        var libroAcero = Path.GetFileName(ArchivoMemoria.Absoluta(carpeta, acero.Fuente!.Archivo));
        var soldada = Textos(armador.Armar(a), libroAcero);
        Escribir(carpeta, acero, "CONEXION CORTANTE", (53, 3, "ATORNILLADA"));
        Escribir(carpeta, acero, "PLACA BASE", (144, 3, "LLAVE"));
        var atornillada = Textos(armador.Armar(a), libroAcero);
        bool Hay(List<string> t, string x) => t.Any(y => y.StartsWith(x, StringComparison.Ordinal));
        Check("conexión a cortante SOLDADA: sin «6. TORNILLOS» ni los datos de los tornillos; con «6B. SOLDADURA…»",
            !Hay(soldada, "6. TORNILLOS") && !Hay(soldada, "Datos de la unión atornillada") && !Hay(soldada, "Revisión: Paso s ≥ 3d")
            && Hay(soldada, "6B. SOLDADURA") && Hay(soldada, "Datos de la unión soldada") && Hay(soldada, "7. PLACA DE CORTANTE")
            && Hay(soldada, "Revisión: La placa cabe en el alma"));
        Check("ATORNILLADA: al revés, y lo común (7. PLACA DE CORTANTE) sale con las dos",
            Hay(atornillada, "6. TORNILLOS") && Hay(atornillada, "Revisión: Paso s ≥ 3d") && !Hay(atornillada, "6B. SOLDADURA")
            && !Hay(atornillada, "Datos de la unión soldada") && Hay(atornillada, "7. PLACA DE CORTANTE"));
        Check("placa base: con FRICCION no sale la llave de cortante ni el cortante en las anclas; con LLAVE sale la llave y no la fricción; la interacción, con las dos",
            !Hay(soldada, "Llave de cortante") && !Hay(soldada, "Cortante en las anclas") && Hay(soldada, "Revisión: Fricción: Vu ≤ Rn")
            && Hay(atornillada, "Llave de cortante") && !Hay(atornillada, "Revisión: Fricción: Vu ≤ Rn") && !Hay(atornillada, "Cortante en las anclas")
            && Hay(soldada, "Revisión: Interacción tensión–cortante") && Hay(atornillada, "Revisión: Interacción tensión–cortante"));
    }

    /// <summary>Copia un libro del catalogo a la memoria y lo agrega como lo hace «Agregar hoja» (o «Copia nueva»).</summary>
    private static SeccionMemoria Agregar(ProyectoMemoria p, string carpetaHojas, string carpeta, string clave)
    {
        var entrada = CatalogoMemoria.Buscar(clave)!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        return EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            entrada.Titulo, entrada.Capitulo);
    }

    /// <summary>Escribe datos en la copia de una seccion con el motor de CadLink y la guarda (como al editarla en CadLink).</summary>
    private static void Escribir(string carpeta, SeccionMemoria s, string hoja, params (int Fila, int Columna, string Texto)[] datos)
    {
        var ruta = ArchivoMemoria.Absoluta(carpeta, s.Fuente!.Archivo);
        var calc = LibroCalculo.Abrir(ruta);

        foreach (var (f, c, t) in datos)
        {
            calc.Escribir(hoja, f, c, t, out var error);

            if (error is not null)
            {
                throw new InvalidOperationException(error);
            }
        }

        calc.Guardar(ruta);
    }

    private static void Juntas(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO CON TRES TRABES", Ubicacion = "OAXACA DE JUÁREZ, OAXACA" });

        // Como en el ejemplo del usuario: primero las trabes (y las zapatas), una copia por trabe; los muros
        // de concreto, despues. Las copias se intercalan, como si se hubieran agregado en ese orden.
        var t1 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var z1 = Agregar(p, carpetaHojas, carpeta, "zapata-aislada");
        var t2 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var z2 = Agregar(p, carpetaHojas, carpeta, "zapata-aislada");
        var t3 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var z3 = Agregar(p, carpetaHojas, carpeta, "zapata-aislada");
        var muro = Agregar(p, carpetaHojas, carpeta, "muros-concreto");

        // Cada trabe con su nombre y sus medidas (TRABE F6, F25 y F26); dos zapatas con otro nombre y otro
        // ancho (C16, y la tercera se queda como la primera: dice lo mismo).
        Escribir(carpeta, t1, "TRABE", (6, 6, "T-1"));
        Escribir(carpeta, t2, "TRABE", (6, 6, "T-2"), (25, 6, "30"), (26, 6, "60"));
        Escribir(carpeta, t3, "TRABE", (6, 6, "T-3 (eje 4)"), (25, 6, "20"), (26, 6, "40"));
        Escribir(carpeta, z2, "ZAPATA AISLADA", (16, 3, "Z-2"));

        // Una captura en la segunda trabe: es una figura del capitulo 4.
        Directory.CreateDirectory(Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes));
        var png = Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes, "trabe T-2.png");
        File.WriteAllBytes(png, Png1x1());
        t2.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(carpeta, png), Pie = "ARMADO DE LA TRABE T-2 EN ETABS" });
        t3.Texto = "Esta trabe se revisó con los momentos del eje 4.";

        var numeros = EditorMemoria.NumerarVisibles(p);
        Check("los muros de concreto, agregados después, son la 4.1 (el orden del catálogo); las tres trabes, todas en la 4.2; las tres zapatas, en la 5.1",
            numeros[muro] == "4.1" && new[] { t1, t2, t3 }.All(s => numeros[s] == "4.2") && new[] { z1, z2, z3 }.All(s => numeros[s] == "5.1"),
            string.Join(", ", EditorMemoria.Visibles(p).Where(s => s.Nivel > 1 && s.Fuente is not null).Select(s => numeros[s] + " " + s.Titulo)));
        var orden = EditorMemoria.Visibles(p);
        Check("las copias van juntas y en su orden, detrás de la primera",
            orden.IndexOf(t2) == orden.IndexOf(t1) + 1 && orden.IndexOf(t3) == orden.IndexOf(t2) + 1 && orden.IndexOf(z2) == orden.IndexOf(z1) + 1
            && orden.IndexOf(z3) == orden.IndexOf(z2) + 1 && orden.IndexOf(muro) < orden.IndexOf(t1));
        Check("en la lista de la memoria también: «Agregar hoja» pone cada copia junto a las de su libro",
            p.Secciones.IndexOf(t2) == p.Secciones.IndexOf(t1) + 1 && p.Secciones.IndexOf(z3) == p.Secciones.IndexOf(z2) + 1);

        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var titulos = doc.Indice.Select(t => t.Completo).ToList();
        Check("en el índice, cada libro una vez: 4.1 MUROS, 4.2 TRABES, 5.1 ZAPATAS, y ninguna 4.3 ni 5.2",
            titulos.Count(t => t == "4.2 DISEÑO DE TRABES DE CONCRETO") == 1 && titulos.Count(t => t == "5.1 DISEÑO DE ZAPATAS AISLADAS") == 1
            && titulos.Contains("4.1 DISEÑO DE MUROS DE CONCRETO ARMADO") && !titulos.Any(t => t.StartsWith("4.3", StringComparison.Ordinal) || t.StartsWith("5.2", StringComparison.Ordinal)),
            string.Join(" | ", titulos));
        var cap4 = doc.Cuerpo.OfType<BloqueTitulo>().First(t => t.Nivel == 1 && t.Numero == "4");
        Check("la portada del capítulo 4 lista 4.1 y 4.2, una vez cada una",
            cap4.Contenido.Select(c => c.Texto).SequenceEqual(new[] { "4.1 DISEÑO DE MUROS DE CONCRETO ARMADO", "4.2 DISEÑO DE TRABES DE CONCRETO" }),
            string.Join(" | ", cap4.Contenido.Select(c => c.Texto)));
        Check("un solo título 4.2 en el cuerpo y uno 5.1",
            doc.Cuerpo.OfType<BloqueTitulo>().Count(t => t.Numero == "4.2") == 1 && doc.Cuerpo.OfType<BloqueTitulo>().Count(t => t.Numero == "5.1") == 1);

        var copias = doc.Cuerpo.OfType<BloqueCopia>().ToList();
        var esperados = new[]
        {
            "Trabe T-1 (25 × 50 cm)", "Trabe T-2 (30 × 60 cm)", "Trabe T-3 (eje 4) (20 × 40 cm)",
            "Zapata Z-1 CENTRAL: 2.60 × 2.90 m", "Zapata Z-2 CENTRAL: 2.60 × 2.90 m", "Zapata Z-1 CENTRAL: 2.60 × 2.90 m (3)",
        };
        Check("cada copia lleva su subtítulo con lo que dice su hoja (nombre y medidas); la tercera zapata, igual a la primera, con su lugar",
            copias.Select(c => c.Texto).SequenceEqual(esperados), string.Join(" | ", copias.Select(c => c.Texto)));
        Check("el subtítulo lleva el Id de su copia (para saltar a ella) y la segunda y la tercera empiezan en hoja nueva",
            copias.Select(c => c.Id).SequenceEqual(new[] { t1, t2, t3, z1, z2, z3 }.Select(s => s.Id))
            && copias.Select(c => c.SaltoAntes).SequenceEqual(new[] { false, true, true, false, true, true }));

        // El orden en el cuerpo: el titulo 4.2, la copia 1 con sus tablas, la 2 con su figura y sus tablas, la 3 con su texto.
        int En(Bloque b) => doc.Cuerpo.IndexOf(b);
        var t42 = doc.Cuerpo.OfType<BloqueTitulo>().First(t => t.Numero == "4.2");
        var deTrabes = doc.Cuerpo.Skip(En(t42) + 1).TakeWhile(b => b is not BloqueTitulo).ToList();
        var resumen = string.Join(" ", deTrabes.Select(b => b switch
        {
            BloqueCopia c => "[" + c.Texto[..9] + "]",
            BloqueTabla t => "T",
            BloqueImagen i => "Fig" + i.Numero,
            BloqueParrafo => "P",
            _ => b.GetType().Name,
        }));
        // Despues de sus tablas, cada hoja TRABE lleva la figura del armado de su trabe (seccion [20]).
        Check("dentro de la 4.2: cada copia, una tras otra, con sus tablas y el armado de su trabe; la figura de la T-2 bajo su subtítulo; el texto de la T-3 bajo el suyo",
            Regex.IsMatch(resumen, @"^\[Trabe T-1\]( T)+ BloqueDibujoDeTrabe \[Trabe T-2\] Fig4\.\d+( T)+ BloqueDibujoDeTrabe \[Trabe T-3\] P( T)+ BloqueDibujoDeTrabe$"), resumen);
        var figuras = doc.Figuras.Select(f => f.Numero).ToList();
        Check("las figuras siguen la numeración del capítulo 4 (la del muro y la de la trabe), sin saltos ni repetidas",
            figuras.Count >= 2 && figuras.Select((n, k) => n == $"4.{k + 1}").All(x => x), string.Join(", ", figuras));

        // La vista previa.
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html, Encoding.UTF8);
        var texto = WebUtility.HtmlDecode(html);
        Check("en la vista previa, un solo título 4.2 y un solo 5.1, cada uno una vez en el índice",
            Regex.Matches(texto, ">4\\.2 DISEÑO DE TRABES DE CONCRETO</h2>").Count == 1 && Regex.Matches(texto, ">4\\.2 DISEÑO DE TRABES DE CONCRETO</span>").Count == 1
            && Regex.Matches(texto, ">5\\.1 DISEÑO DE ZAPATAS AISLADAS</h2>").Count == 1);
        Check("y los seis subtítulos, con el id de su copia",
            esperados.All(e => texto.Contains($">{e}</p>", StringComparison.Ordinal))
            && new[] { t1, t2, t3, z1, z2, z3 }.All(s => html.Contains($"<p class=\"copia\" id=\"s-{s.Id}\">", StringComparison.Ordinal)));

        // El Word.
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        var xml = LeerDocumento(docx);
        var valido = true;

        try
        {
            _ = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException)
        {
            valido = false;
        }

        var w = WebUtility.HtmlDecode(xml);
        Check("en el Word, el XML está bien formado, el título 4.2 sale una vez como título (con su marcador) y una vez en el índice",
            valido && Regex.Matches(w, "<w:t[^>]*>4\\.2 DISEÑO DE TRABES DE CONCRETO</w:t>").Count == 2
            && Regex.Matches(w, "<w:t[^>]*>4\\.3 ").Count == 0 && w.Contains($"w:name=\"_Sec_{t1.Id}\"", StringComparison.Ordinal));
        Check("cada copia con su subtítulo (negritas, raya abajo, sin estilo de título) y su marcador; la segunda y la tercera en hoja nueva",
            new[] { t1, t2, t3, z1, z2, z3 }.Select((s, k) => (s, k)).All(x =>
                Regex.IsMatch(w, "<w:p><w:pPr><w:keepNext/>" + (x.k % 3 == 0 ? string.Empty : "<w:pageBreakBefore/>") + "<w:pBdr>.{0,240}w:name=\"_Sec_" + x.s.Id
                                 + "\"/>.{0,200}<w:t xml:space=\"preserve\">" + Regex.Escape(esperados[x.k]) + "</w:t>")));

        // La lista de la ventana (ArmadorMemoria.Subtitulos).
        var subs = armador.Subtitulos(p);
        Check("la lista de la ventana tiene el subtítulo de cada copia (y nada de las secciones que van solas)",
            subs.Count == 6 && subs[t2] == "Trabe T-2 (30 × 60 cm)" && !subs.ContainsKey(muro));

        // El que se le pone a una copia manda (el boton que diseña todas las trabes de ETABS lo pone).
        t2.Subtitulo = "Trabe TR-12 del eje B";
        Check("un subtítulo puesto a la copia (SeccionMemoria.Subtitulo) manda sobre lo que dice la hoja",
            armador.Subtitulos(p)[t2] == "Trabe TR-12 del eje B");

        // Una sola trabe: sale como siempre, sin subtitulo.
        var sola = EditorMemoria.Nueva();
        var unica = Agregar(sola, carpetaHojas, carpeta, "trabes");
        var docSolo = armador.Armar(sola);
        Check("con una sola trabe la sección sale como siempre: sin subtítulo, como la 4.1",
            !docSolo.Cuerpo.OfType<BloqueCopia>().Any() && EditorMemoria.NumerarVisibles(sola)[unica] == "4.1");

        // En el capitulo 3 (dos losas) tambien, desde la ronda 9 («si junta las losas aunque sean del mismo libro»): una sola 3.1.
        // Lo demas del capitulo 3 se prueba en [22].
        var losas = EditorMemoria.Nueva();
        var l1 = Agregar(losas, carpetaHojas, carpeta, "losa-una-direccion");
        var l2 = Agregar(losas, carpetaHojas, carpeta, "losa-una-direccion");
        var nl = EditorMemoria.NumerarVisibles(losas);
        Check("en el capítulo 3 (sistema de piso) dos copias del mismo libro también son una sola sección (3.1): el usuario lo pidió en la ronda 9",
            nl[l1] == "3.1" && nl[l2] == "3.1", nl[l1] + " " + nl[l2]);
    }

    /// <summary>Una memoria hecha antes: las trabes repetidas en secciones separadas, en el orden en que se agregaron.</summary>
    private static void MemoriaVieja(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "MEMORIA VIEJA" });
        var t1 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var col = Agregar(p, carpetaHojas, carpeta, "columnas-concreto");
        var muro = Agregar(p, carpetaHojas, carpeta, "muros-concreto");

        // Como las armaba la version anterior: cada seccion al final de su capitulo, y la segunda trabe al
        // final (alguien la bajo), con su titulo, su texto y sus hojas propias.
        var cap4 = p.Secciones.FindIndex(s => s.Plantilla == "cap:elementos");
        p.Secciones.Remove(t1);
        p.Secciones.Remove(col);
        p.Secciones.Remove(muro);
        p.Secciones.InsertRange(cap4 + 1, new[] { t1, col, muro });
        var entrada = CatalogoMemoria.Buscar("trabes")!;
        var rel2 = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var t2 = new SeccionMemoria
        {
            Nivel = 2,
            Titulo = "DISEÑO DE TRABES DE CONCRETO (EJE B)",
            Plantilla = "trabes",
            Texto = "La trabe del eje B lleva el refuerzo de la azotea.",
            Fuente = new FuenteExcel { Archivo = rel2, ComoImagen = false, Hojas = { new HojaIncluida { Nombre = "TRABE", Rango = "B2:R100" } } },
        };
        p.Secciones.Insert(p.Secciones.IndexOf(muro) + 1, t2);
        t1.Texto = "Texto de la sección de trabes.";
        var ruta = Path.Combine(carpeta, "vieja" + ArchivoMemoria.Extension);
        ArchivoMemoria.Guardar(p, ruta);

        // El archivo de antes no trae «SeccionesEnOrden» ni «Subtitulo».
        var json = Regex.Replace(File.ReadAllText(ruta), ",\\s*\"SeccionesEnOrden\": true", string.Empty);
        File.WriteAllText(ruta, json, new UTF8Encoding(false));
        var antes = ArchivoMemoria.Copiar(p);
        var leida = ArchivoMemoria.Leer(ruta);
        var ids = leida.Secciones.Select(s => s.Id).ToList();
        var capitulo = leida.Secciones.SkipWhile(s => s.Plantilla != "cap:elementos").Skip(1).TakeWhile(s => s.Nivel > 1).Select(s => s.Id).ToList();
        Check("al abrir la memoria vieja el capítulo 4 queda en el orden del catálogo, con las dos trabes juntas: muros, trabe, trabe del eje B, columnas",
            !json.Contains("SeccionesEnOrden", StringComparison.Ordinal)
            && capitulo.SequenceEqual(new[] { muro.Id, t1.Id, t2.Id, col.Id }), string.Join(", ", capitulo.Select(id => leida.Secciones.First(s => s.Id == id).Titulo)));
        Check("sin perder nada: las mismas secciones con sus títulos, textos, hojas, rangos y casillas",
            ids.Count == antes.Secciones.Count && antes.Secciones.All(a => leida.Secciones.FirstOrDefault(s => s.Id == a.Id) is { } s
                && s.Titulo == a.Titulo && s.Texto == a.Texto && s.Incluir == a.Incluir && s.Siempre == a.Siempre
                && (s.Fuente is null) == (a.Fuente is null)
                && (s.Fuente is null || (s.Fuente.Archivo == a.Fuente!.Archivo && s.Fuente.ComoImagen == a.Fuente.ComoImagen
                    && s.Fuente.Hojas.Select(h => h.Nombre + "|" + h.Rango).SequenceEqual(a.Fuente.Hojas.Select(h => h.Nombre + "|" + h.Rango))))));
        var nv = EditorMemoria.NumerarVisibles(leida);
        var lt1 = leida.Secciones.First(s => s.Id == t1.Id);
        var lt2 = leida.Secciones.First(s => s.Id == t2.Id);
        Check("se numera 4.1 muros, 4.2 las dos trabes, 4.3 columnas",
            nv[leida.Secciones.First(s => s.Id == muro.Id)] == "4.1" && nv[lt1] == "4.2" && nv[lt2] == "4.2" && nv[leida.Secciones.First(s => s.Id == col.Id)] == "4.3");
        var doc = new ArmadorMemoria(carpeta).Armar(leida);
        var copias = doc.Cuerpo.OfType<BloqueCopia>().ToList();
        var i2 = doc.Cuerpo.FindIndex(b => b is BloqueCopia c && c.Id == t2.Id);
        Check("el título que se le había puesto a la segunda trabe queda como su subtítulo, con su texto debajo; la primera, con el nombre de su hoja",
            copias.Count == 2 && copias[0].Texto.StartsWith("Envolvente de C25, C26", StringComparison.Ordinal) && copias[1].Texto == "DISEÑO DE TRABES DE CONCRETO (EJE B)"
            && i2 > 0 && doc.Cuerpo[i2 + 1] is BloqueParrafo { Texto: "La trabe del eje B lleva el refuerzo de la azotea." },
            string.Join(" | ", copias.Select(c => c.Texto)));
        Check("el texto de la sección sale una vez, arriba, y la segunda trabe sale como tabla de Word (su casilla) con su rango",
            doc.Cuerpo.OfType<BloqueParrafo>().Count(x => x.Texto == "Texto de la sección de trabes.") == 1
            && doc.Cuerpo.Skip(i2).OfType<BloqueTabla>().FirstOrDefault() is { Tabla.Rango: var r } && r.Fila1 == 2 && r.Columna2 <= 18);

        // Ya en orden, lo que el usuario mueva se respeta al volver a abrir (solo las copias siguen juntas).
        ArchivoMemoria.Guardar(leida, ruta);
        var otraVez = ArchivoMemoria.Leer(ruta);
        var col2 = otraVez.Secciones.First(s => s.Id == col.Id);
        EditorMemoria.Mover(otraVez, col2, -1);
        EditorMemoria.Mover(otraVez, col2, -1);
        ArchivoMemoria.Guardar(otraVez, ruta);
        var movida = ArchivoMemoria.Leer(ruta);
        var cap = movida.Secciones.SkipWhile(s => s.Plantilla != "cap:elementos").Skip(1).TakeWhile(s => s.Nivel > 1).Select(s => s.Id).ToList();
        Check("después, lo que se mueve con «Subir» se respeta al volver a abrir; una copia no se separa de las de su libro",
            cap.SequenceEqual(new[] { muro.Id, col.Id, t1.Id, t2.Id }),
            string.Join(", ", cap.Select(id => movida.Secciones.First(s => s.Id == id).Titulo)));
    }

    private static string LeerDocumento(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        using var r = new StreamReader(z.GetEntry("word/document.xml")!.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>Un PNG de 1 × 1 blanco.</summary>
    private static byte[] Png1x1() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");
}
