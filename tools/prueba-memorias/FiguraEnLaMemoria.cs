using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [11] EL DIAGRAMA DE INTERACCION 3D EN LA MEMORIA (VISTA PREVIA Y WORD)
//
//  Una memoria con COLUMNAS DE CONCRETO y MUROS DE CONCRETO ARMADO (copiados como en la seccion [3])
//  lleva despues de los calculos de la hoja de cada ancla (COLUMNA, MURO) una figura numerada con la
//  vista 3D y el contorno Mx–My: en la vista previa, los dos SVG del motor; en el Word, un EMF que
//  se lee aqui completo con LectorEmf (estructura, objetos, y los poligonos, lineas, circulos y
//  textos de las escenas, cuantos y donde) y se vuelve a dibujar en SVG para mirarlo. Ademas: la
//  disposicion lado a lado o uno bajo el otro; que la figura cambie con los datos del libro (mas
//  acero, mas carga, la vista de la hoja, y los valores de Excel en vivo sin guardar); que un bloque
//  mal escrito deje la seccion como antes con un aviso; y que sin el bloque (un libro sin el ancla,
//  la casilla apagada y los 11 libros de la empresa) la memoria sea la misma.
// ============================================================================

internal static class PruebaFiguraEnLaMemoria
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private const string Columnas = "COLUMNAS DE CONCRETO - NTC 2023.xlsx";
    private const string Muros = "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx";

    private sealed record Memoria(string Carpeta, ProyectoMemoria Proyecto, ArmadorMemoria Armador, Dictionary<string, SeccionMemoria> Secciones)
    {
        public string Ruta(string clave) => ArchivoMemoria.Absoluta(Carpeta, Secciones[clave].Fuente!.Archivo);
    }

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        var m = Nueva(carpetaHojas, Path.Combine(salida, "Edificio con diagramas"), "columnas-concreto", "muros-concreto");
        var doc = m.Armador.Armar(m.Proyecto);
        var ancho = GeneradorWord.AnchoUtilPt();

        EnSuLugar(doc);
        var html = LaVistaPrevia(doc, ancho, salida);
        var emfs = ElWord(doc, ancho, salida);
        LosEmf(doc, emfs, ancho, salida, html);
        LaDisposicion();
        CambiaConLosDatos(m);
        BloqueRoto(carpetaHojas, salida);
        SinElBloque(carpetaHojas, salida, m);
    }

    /// <summary>Una memoria nueva con esos libros del catalogo, copiados a su carpeta como en la seccion [3].</summary>
    private static Memoria Nueva(string carpetaHojas, string carpeta, params string[] claves)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE PRUEBA", Ubicacion = "OAXACA DE JUÁREZ, OAXACA" });
        var secciones = new Dictionary<string, SeccionMemoria>(StringComparer.Ordinal);

        foreach (var clave in claves)
        {
            var entrada = CatalogoMemoria.Buscar(clave)!;
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
            secciones[clave] = EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()));
        }

        return new Memoria(carpeta, p, new ArmadorMemoria(carpeta), secciones);
    }

    private static List<BloqueDiagrama> Diagramas(MemoriaArmada doc) => doc.Cuerpo.OfType<BloqueDiagrama>().ToList();

    // ------------------------------------------------------------------------------------

    /// <summary>Las dos figuras: despues de la ultima tabla de la hoja del ancla, numeradas en el capitulo 4, con su pie y la vista de la hoja.</summary>
    private static void EnSuLugar(MemoriaArmada doc)
    {
        var d = Diagramas(doc);
        // Entre los dos va la figura del refuerzo del muro (4.2), despues del diagrama de MURO (ver [19]).
        Check("la memoria con columnas y muros lleva dos diagramas de interacción, numerados 4.1 y 4.3 en el índice de figuras (la 4.2 es el refuerzo del muro)",
            d.Count == 2 && d[0].Numero == "4.1" && d[1].Numero == "4.3" && doc.Figuras.Select(f => f.Numero).SequenceEqual(new[] { "4.1", "4.2", "4.3" })
            && doc.Figuras[1] is BloqueDibujo { Hoja: "MURO" },
            string.Join(", ", d.Select(x => x.Numero)));

        if (d.Count != 2)
        {
            return;
        }

        // Los muros de concreto van antes que las columnas, como en el catalogo (4.1 muros, 4.2 columnas),
        // aunque la memoria los agrego al reves.
        var col = d.First(x => x.Hoja == "COLUMNA");
        var muro = d.First(x => x.Hoja == "MURO");
        Check("en el orden del catálogo: la del muro es la 4.1 y la de la columna la 4.3",
            muro.Numero == "4.1" && col.Numero == "4.3", muro.Numero + " " + col.Numero);
        Check("sus pies: «Diagrama de interacción de diseño de la columna de 40 × 50 cm, 4#8 + 6#6» y «… del muro de 400 × 25 cm»",
            col.Pie == "Diagrama de interacción de diseño de la columna de 40 × 50 cm, 4#8 + 6#6" && muro.Pie == "Diagrama de interacción de diseño del muro de 400 × 25 cm",
            col.Pie + " | " + muro.Pie);

        bool Despues(BloqueDiagrama b, string hoja, string siguiente)
        {
            var i = doc.Cuerpo.IndexOf(b);
            return i > 0 && doc.Cuerpo[i - 1] is BloqueTabla { Tabla.Hoja: var h } && h == hoja
                   && doc.Cuerpo.Skip(i + 1).OfType<BloqueTabla>().FirstOrDefault()?.Tabla.Hoja == siguiente
                   && !doc.Cuerpo.Skip(i + 1).OfType<BloqueTabla>().TakeWhile(t => t.Libro == b.Libro).Any(t => t.Tabla.Hoja == hoja);
        }

        Check("cada figura va después de la última tabla de la hoja de su ancla (COLUMNA, MURO) y antes de COMBINACIONES",
            Despues(col, "COLUMNA", "COMBINACIONES") && Despues(muro, "MURO", "COMBINACIONES") && col.Libro == Columnas && muro.Libro == Muros);
        Check("con la vista guardada en CadLink_3D_Vista (azimut −45°, elevación 26°, la demanda 1) y las D/C de la hoja (9 y 14)",
            d.All(x => x.Figura is { Azimut: -45, Elevacion: 26, Resaltada: 0 }) && col.Figura.RelacionesDeLaHoja == 9 && muro.Figura.RelacionesDeLaHoja == 14,
            string.Join(" | ", d.Select(x => $"{x.Figura.Azimut} {x.Figura.Elevacion} {x.Figura.Resaltada} {x.Figura.RelacionesDeLaHoja}")));
        Check("sin avisos del diagrama", !doc.Avisos.Any(a => a.Contains("diagrama", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", doc.Avisos));
    }

    // ------------------------------------------------------------------------------------

    /// <summary>La vista previa: la figura con los dos SVG del motor en su lugar, su pie y su entrada en el indice de figuras.</summary>
    private static string LaVistaPrevia(MemoriaArmada doc, double ancho, string salida)
    {
        var html = GeneradorHtml.Escribir(doc, ancho, encabezados: GeneradorWord.Encabezados());
        File.WriteAllText(Path.Combine(salida, "vista-diagramas.html"), html, Encoding.UTF8);
        var leido = WebUtility.HtmlDecode(html);
        var disp = DiagramaEnLaMemoria.Disposicion(ancho);

        foreach (var b in Diagramas(doc))
        {
            var m = Regex.Match(html, "<figure id=\"f-" + Regex.Escape(b.Numero) + "\" class=\"diag3d\">(.*?)</figure>", RegexOptions.Singleline);
            var svgs = Regex.Matches(m.Groups[1].Value, "<svg .*?</svg>", RegexOptions.Singleline).Select(x => x.Value).ToList();
            var malos = new List<string>();

            foreach (var s in svgs)
            {
                try
                {
                    _ = XDocument.Parse(s);
                }
                catch (System.Xml.XmlException ex)
                {
                    malos.Add(ex.Message);
                }
            }

            var (vista, contorno) = DiagramaEnLaMemoria.Escenas(b.Figura, disp);
            Check($"vista previa: la figura {b.Numero} lleva los dos SVG del motor (XML válido, con su nombre y sin ids repetidos) y su pie «Fig. {b.Numero} …»",
                m.Success && svgs.Count == 2 && malos.Count == 0 && svgs.All(s => s.Contains("role=\"img\"", StringComparison.Ordinal) && !s.Contains("id=\"", StringComparison.Ordinal))
                && WebUtility.HtmlDecode(m.Groups[1].Value).Contains($"<figcaption>Fig. {b.Numero} {b.Pie}</figcaption>", StringComparison.Ordinal),
                $"{svgs.Count} SVG · {string.Join(" | ", malos)}");
            Check($"vista previa: los SVG de la figura {b.Numero} son las escenas del motor (sus {vista.Primitivas.OfType<Poligono>().Count()} polígonos de la 3D, el contorno con su título)",
                svgs.Count == 2 && Regex.Matches(svgs[0], "<polygon").Count == vista.Primitivas.Count(p => p is Poligono || p is Polilinea { Cerrada: true })
                && Regex.Matches(svgs[1], "<text").Count == contorno.Primitivas.OfType<Texto>().Count()
                && WebUtility.HtmlDecode(svgs[1]).Contains(contorno.Primitivas.OfType<Texto>().First(t => t.Capa == "titulo").Cadena, StringComparison.Ordinal));
            Check($"vista previa: la figura {b.Numero} entra en el índice de figuras con su página",
                leido.Contains($"<a href=\"#f-{b.Numero}\"><span class=\"t\">Fig. {b.Numero} {b.Pie}</span>", StringComparison.Ordinal));
        }

        var pt = (double v) => Math.Round(v, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "pt";
        Check($"vista previa: lado a lado en {ancho:0.#} pt, la 3D de {pt(disp.Vista.Ancho * disp.PtPorPx)} y el contorno a su derecha, como en el Word",
            disp.LadoALado && html.Contains($"width:{pt(disp.AnchoPt)};height:{pt(disp.AltoPt)}", StringComparison.Ordinal)
            && html.Contains($"left:{pt(disp.Contorno.X * disp.PtPorPx)};top:0pt;width:{pt(disp.Contorno.Ancho * disp.PtPorPx)}", StringComparison.Ordinal));
        return html;
    }

    // ------------------------------------------------------------------------------------

    /// <summary>El Word: se abre, sus partes y relaciones, los EMF con su tamaño y el pie de cada figura. Devuelve los EMF por figura.</summary>
    private static Dictionary<string, byte[]> ElWord(MemoriaArmada doc, double ancho, string salida)
    {
        var ruta = Path.Combine(salida, "memoria-diagramas.docx");
        GeneradorWord.Escribir(doc, ruta);
        var emfs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using var z = ZipFile.OpenRead(ruta);
        var partes = z.Entries.ToDictionary(e => e.FullName, e => e);

        string Texto(string parte)
        {
            using var r = new StreamReader(partes[parte].Open());
            return r.ReadToEnd();
        }

        byte[] Bytes(string parte)
        {
            using var s = partes[parte].Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        var malos = new List<string>();

        foreach (var e in z.Entries.Where(e => e.FullName.EndsWith(".xml", StringComparison.Ordinal) || e.FullName.EndsWith(".rels", StringComparison.Ordinal)))
        {
            try
            {
                using var s = e.Open();
                _ = XDocument.Load(s);
            }
            catch (System.Xml.XmlException ex)
            {
                malos.Add(e.FullName + ": " + ex.Message);
            }
        }

        Check($"Word: memoria-diagramas.docx se abre como ZIP y todo su XML está bien formado ({new FileInfo(ruta).Length / 1024} KB)", malos.Count == 0, string.Join(" | ", malos));
        Check("Word: [Content_Types].xml dice que los .emf son image/x-emf",
            Regex.IsMatch(Texto("[Content_Types].xml"), "<Default Extension=\"emf\" ContentType=\"image/x-emf\"\\s*/>"));

        XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";
        var rels = XDocument.Parse(Texto("word/_rels/document.xml.rels")).Root!.Elements(pr + "Relationship")
            .ToDictionary(r => (string)r.Attribute("Id")!, r => (Tipo: (string)r.Attribute("Type")!, Destino: (string)r.Attribute("Target")!));
        var rotas = rels.Where(r => r.Value.Destino.StartsWith("media/", StringComparison.Ordinal) && !partes.ContainsKey("word/" + r.Value.Destino))
            .Select(r => r.Key).ToList();
        Check("Word: ninguna relación de imagen rota", rotas.Count == 0, string.Join(", ", rotas));

        var documento = Texto("word/document.xml");
        var disp = DiagramaEnLaMemoria.Disposicion(ancho);
        var cx = (long)Math.Round(disp.AnchoPt * 12700);
        var cy = (long)Math.Round(disp.AltoPt * 12700);

        foreach (var b in Diagramas(doc))
        {
            var dibujo = Regex.Match(documento, $"<w:p><w:pPr><w:keepNext/>(?:(?!</w:p>).)*?<wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>(?:(?!</w:p>).)*?name=\"Figura {Regex.Escape(b.Numero)}\"(?:(?!</w:p>).)*?<a:blip r:embed=\"(\\w+)\"/>(?:(?!</w:p>).)*?</w:p>",
                RegexOptions.Singleline);
            var rid = dibujo.Groups[3].Value;
            var (tipo, destino) = rels.TryGetValue(rid, out var rel) ? rel : (string.Empty, string.Empty);
            var datos = destino.EndsWith(".emf", StringComparison.Ordinal) && partes.ContainsKey("word/" + destino) ? Bytes("word/" + destino) : Array.Empty<byte>();
            emfs[b.Numero] = datos;
            var marco = ImagenVectorial.Medidas(datos);
            Check($"Word: la figura {b.Numero} es un EMF ({destino}, {datos.Length / 1024} KB) en línea, de {disp.AnchoPt:0.#} × {disp.AltoPt:0.#} pt, y el marco del EMF mide lo mismo",
                dibujo.Success && tipo.EndsWith("/image", StringComparison.Ordinal) && ImagenVectorial.EsEmf(datos)
                && long.Parse(dibujo.Groups[1].Value) == cx && long.Parse(dibujo.Groups[2].Value) == cy
                && Math.Abs(marco.Ancho - (cx / 360.0)) <= 2 && Math.Abs(marco.Alto - (cy / 360.0)) <= 2,
                $"{dibujo.Groups[1].Value} × {dibujo.Groups[2].Value} EMU (se esperaban {cx} × {cy}) · marco {marco.Ancho} × {marco.Alto} (0.01 mm)");

            var partesDelNumero = b.Numero.Split('.');
            Check($"Word: su pie «Fig. {partesDelNumero[0]}.» con el campo SEQ Fig ({partesDelNumero[1]}) y «{b.Pie}», justo debajo",
                Regex.IsMatch(documento, Regex.Escape($"name=\"Figura {b.Numero}\"") + "(?:(?!<w:p>).)*?</w:p><w:p>(?:(?!</w:p>).)*?Fig\\. " + partesDelNumero[0]
                    + "\\.(?:(?!</w:p>).)*?SEQ Fig(?:(?!</w:p>).)*?<w:t xml:space=\"preserve\">" + Regex.Escape(partesDelNumero[1]) + "</w:t>(?:(?!</w:p>).)*?"
                    + Regex.Escape(System.Security.SecurityElement.Escape(" " + b.Pie)!), RegexOptions.Singleline));
        }

        Check("Word: el índice de figuras trae las dos", documento.Contains("Fig. 4.3 Diagrama de interacción de diseño de la columna", StringComparison.Ordinal)
                                                     && documento.Contains("Fig. 4.1 Diagrama de interacción de diseño del muro", StringComparison.Ordinal));
        return emfs;
    }

    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Cada EMF leido completo: su estructura y sus objetos, y lo que dibuja comparado con las escenas del
    /// motor (cuantos poligonos, polilineas, circulos y textos, y donde). Se dibuja otra vez en SVG.
    /// </summary>
    private static void LosEmf(MemoriaArmada doc, Dictionary<string, byte[]> emfs, double ancho, string salida, string html)
    {
        var disp = DiagramaEnLaMemoria.Disposicion(ancho);
        var comparacion = new StringBuilder("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>EMF de los diagramas</title>"
                                            + "<style>body{font-family:Arial,sans-serif;background:#e9ebee;margin:12px;}section{background:#fff;padding:10px;margin-bottom:14px;}"
                                            + "h2{font-size:13px;margin:4px 0 8px 0;}</style></head><body>");

        foreach (var b in Diagramas(doc))
        {
            if (!emfs.TryGetValue(b.Numero, out var datos) || datos.Length == 0)
            {
                Check($"EMF de la figura {b.Numero}: está en el Word", false);
                continue;
            }

            var l = LectorEmf.Leer(datos);
            Check($"EMF {b.Numero}: se lee completo ({l.Registros} registros, {l.Bytes} bytes, {l.Casillas} casillas): firma, versión, bytes y registros del encabezado, registros de múltiplos de 4 que miden lo que pide su tipo, EMR_EOF al final",
                l.Bien, string.Join(" | ", l.Problemas.Take(6)));
            Check($"EMF {b.Numero}: cada objeto ({l.Creados} brochas, plumas y letras) se crea en una casilla libre, se selecciona y se borra sin estar seleccionado",
                l.Creados > 0 && l.Creados == l.Borrados && l.SinSeleccionar == 0 && l.Bien);
            Check($"EMF {b.Numero}: el marco de {(l.Marco.R - l.Marco.L) / 100.0:0.#} × {(l.Marco.B - l.Marco.T) / 100.0:0.#} mm, en un aparato de 100 puntos por mm, y la descripción «CadLink · Fig. {b.Numero} …»",
                l.Aparato == (21600, 27900) && l.Milimetros == (216, 279) && l.Marco.L == 0 && l.Marco.T == 0
                && l.Descripcion == $"CadLink\0Fig. {b.Numero} {b.Pie}\0\0", $"{l.Aparato} {l.Milimetros} «{l.Descripcion.Replace('\0', '·')}»");
            Check($"EMF {b.Numero}: solo registros que cualquier lector conoce (encabezado, modos, objetos, rectángulo, POLYGON16, POLYLINE16, ELLIPSE, EXTTEXTOUTW, EOF)",
                l.Tipos.Keys.All(t => !t.StartsWith("tipo ", StringComparison.Ordinal)), string.Join(", ", l.Tipos.Select(kv => kv.Key + " " + kv.Value)));

            var (vista, contorno) = DiagramaEnLaMemoria.Escenas(b.Figura, disp);
            var k = (l.Marco.R - l.Marco.L) / disp.AnchoPx;
            var porEscena = Partir(l.Dibujos);
            Check($"EMF {b.Numero}: dos escenas, cada una con su fondo blanco del tamaño de su dibujo",
                porEscena.Count == 2 && porEscena.All(e => e.Fondo.Relleno == 0xFFFFFF)
                && Cerca(porEscena[0].Fondo.Puntos[0], disp.Vista.X * k, disp.Vista.Y * k) && Cerca(porEscena[1].Fondo.Puntos[0], disp.Contorno.X * k, disp.Contorno.Y * k)
                && Math.Abs(porEscena[1].Fondo.Puntos[1].X - ((disp.Contorno.X + disp.Contorno.Ancho) * k)) <= 2);

            if (porEscena.Count != 2)
            {
                continue;
            }

            Comparar(b.Numero, "3D", vista, porEscena[0].Dibujos, disp.Vista.X, disp.Vista.Y, k);
            Comparar(b.Numero, "contorno", contorno, porEscena[1].Dibujos, disp.Contorno.X, disp.Contorno.Y, k);
            Colores(b.Numero, vista, contorno, porEscena[0].Dibujos, porEscena[1].Dibujos);

            var svg = l.Svg();
            File.WriteAllText(Path.Combine(salida, $"figura {b.Numero} desde el emf.svg"), svg, Encoding.UTF8);
            File.WriteAllBytes(Path.Combine(salida, $"figura {b.Numero}.emf"), datos);
            var original = Regex.Match(html, "<figure id=\"f-" + Regex.Escape(b.Numero) + "\" class=\"diag3d\">.*?</figure>", RegexOptions.Singleline).Value;
            comparacion.Append("<section><h2>Fig. ").Append(WebUtility.HtmlEncode(b.Numero)).Append(" en la vista previa (SVG del motor)</h2>").Append(original)
                       .Append("<h2>La misma figura leída del EMF del Word y dibujada otra vez (LectorEmf.Svg)</h2>")
                       .Append("<div style=\"width:").Append(Math.Round(disp.AnchoPt, 2).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("pt;margin:0 auto\">")
                       .Append(svg).Append("</div></section>");
        }

        comparacion.Append("</body></html>");
        File.WriteAllText(Path.Combine(salida, "diagramas-vista-y-emf.html"), comparacion.ToString(), Encoding.UTF8);
    }

    private sealed record EscenaLeida(DibujoEmf Fondo, List<DibujoEmf> Dibujos);

    /// <summary>Lo que dibuja el EMF, por escena: cada una empieza en su rectangulo de fondo.</summary>
    private static List<EscenaLeida> Partir(IEnumerable<DibujoEmf> dibujos)
    {
        var res = new List<EscenaLeida>();

        foreach (var d in dibujos)
        {
            if (d.Tipo == "rectangulo")
            {
                res.Add(new EscenaLeida(d, new List<DibujoEmf>()));
            }
            else if (res.Count > 0)
            {
                res[^1].Dibujos.Add(d);
            }
        }

        return res;
    }

    private static bool Cerca((int X, int Y) p, double x, double y, double tolerancia = 1.01) => Math.Abs(p.X - x) <= tolerancia && Math.Abs(p.Y - y) <= tolerancia;

    /// <summary>Lo que dibuja una escena del EMF contra la escena del motor: cuantos de cada cosa y donde (a una centesima de mm).</summary>
    private static void Comparar(string numero, string cual, Escena2D e, List<DibujoEmf> leidos, double x0, double y0, double k)
    {
        (double X, double Y) A(Punto2D p) => ((x0 + p.X) * k, (y0 + p.Y) * k);

        bool Iguales(IReadOnlyList<(int X, int Y)> leidosP, IReadOnlyList<Punto2D> esperados) =>
            leidosP.Count == esperados.Count && leidosP.Zip(esperados).All(z => Cerca(z.First, A(z.Second).X, A(z.Second).Y));

        static bool Translucido(Color32 c) => c.A is > 0 and < 255;

        // Poligonos: primero los rellenos translucidos sin profundidad (van debajo de todo), luego todos en su orden.
        var esperados = e.Primitivas.OfType<Poligono>().Where(g => g.Puntos.Count >= 3 && g.Profundidad is null && Translucido(g.Relleno)).Select(g => g.Puntos)
            .Concat(e.Primitivas.OfType<Poligono>().Where(g => g.Puntos.Count >= 3 && ((g.Relleno.Visible && !(g.Profundidad is null && Translucido(g.Relleno)))
                                                                                     || (g.Borde.Visible && g.Grosor > 0))).Select(g => g.Puntos)).ToList();
        var poligonos = leidos.Where(d => d.Tipo == "poligono").ToList();
        Check($"EMF {numero}, {cual}: {poligonos.Count} polígonos, los {e.Primitivas.OfType<Poligono>().Count()} de la escena en su orden y en su lugar"
              + (esperados.Count > e.Primitivas.OfType<Poligono>().Count() ? " (y el relleno translúcido del contorno, debajo de la rejilla)" : string.Empty),
            poligonos.Count == esperados.Count && poligonos.Zip(esperados).All(z => Iguales(z.First.Puntos, z.Second)),
            $"{poligonos.Count} leídos, {esperados.Count} esperados");

        var trazos = e.Primitivas.Where(p => p is Linea { Punteada: false } or Polilinea).Select(p => p switch
        {
            Linea x => (IReadOnlyList<Punto2D>)new[] { x.A, x.B },
            Polilinea q => q.Cerrada ? q.Puntos.Append(q.Puntos[0]).ToList() : q.Puntos,
            _ => Array.Empty<Punto2D>(),
        }).ToList();
        var polilineas = leidos.Where(d => d.Tipo == "polilinea").ToList();
        Check($"EMF {numero}, {cual}: {polilineas.Count} líneas y polilíneas, las de la escena en su orden y en su lugar",
            polilineas.Count == trazos.Count && polilineas.Zip(trazos).All(z => Iguales(z.First.Puntos, z.Second)), $"{polilineas.Count} leídas, {trazos.Count} esperadas");

        var circulos = e.Primitivas.OfType<Circulo>().Select(c => (A(c.Centro).X, A(c.Centro).Y, R: c.Radio * k)).OrderBy(c => c.X).ThenBy(c => c.Y).ToList();
        var elipses = leidos.Where(d => d.Tipo == "elipse")
            .Select(d => (X: (d.Puntos[0].X + d.Puntos[1].X) / 2.0, Y: (d.Puntos[0].Y + d.Puntos[1].Y) / 2.0, R: (d.Puntos[1].X - d.Puntos[0].X) / 2.0))
            .OrderBy(c => c.X).ThenBy(c => c.Y).ToList();
        Check($"EMF {numero}, {cual}: los círculos de las demandas ({elipses.Count}), los de la escena en su lugar y de su radio",
            elipses.Count == circulos.Count && elipses.Zip(circulos).All(z => Math.Abs(z.First.X - z.Second.X) <= 1.01 && Math.Abs(z.First.Y - z.Second.Y) <= 1.01
                                                                            && Math.Abs(z.First.R - z.Second.R) <= 1.01));

        var textos = e.Primitivas.OfType<Texto>().ToList();
        var leidosT = leidos.Where(d => d.Tipo == "texto").ToList();
        var malos = new List<string>();

        for (var i = 0; i < Math.Min(textos.Count, leidosT.Count); i++)
        {
            var (t, d) = (textos[i], leidosT[i]);
            var (x, y) = (A(t.Posicion).X, (y0 + MedidasDeTexto.LineaBase(t)) * k);
            var alineacion = 24u | t.Horizontal switch { AlineacionHorizontal.Centro => 6u, AlineacionHorizontal.Derecha => 2u, _ => 0u };

            if (d.Cadena != t.Cadena || !Cerca(d.Puntos[0], x, y) || Math.Abs(Math.Abs(d.Alto) - (t.Tamano * k)) > 1.01 || d.Alto >= 0
                || (d.Peso >= 700) != t.Negrita || d.Alineacion != alineacion || d.Letra != "Arial" || d.Avances!.Count != t.Cadena.Length
                || Math.Abs(d.Avances.Sum() - EmfDeEscena.AnchoEnArial(t.Cadena, Math.Abs(d.Alto), t.Negrita)) > 1.01
                || d.ColorTexto != (uint)(t.Color.R | (t.Color.G << 8) | (t.Color.B << 16)))
            {
                malos.Add($"«{t.Cadena}» → «{d.Cadena}» en {d.Puntos[0]} (se esperaba {x:0},{y:0}), alto {d.Alto}, peso {d.Peso}, alineación {d.Alineacion}");
            }
        }

        Check($"EMF {numero}, {cual}: {leidosT.Count} textos, los de la escena: mismo texto, en Arial de su tamaño y peso, por su línea base, alineados como en el SVG y con los avances de Arial",
            leidosT.Count == textos.Count && malos.Count == 0, string.Join(" | ", malos.Take(3)));
    }

    private static uint Ref(int r, int g, int b) => (uint)(r | (g << 8) | (b << 16));

    private static uint Sobre(Color32 c, uint abajo)
    {
        var a = c.A / 255.0;
        int Canal(int v, int u) => (int)Math.Round((v * a) + (u * (1 - a)), MidpointRounding.AwayFromZero);
        return Ref(Canal(c.R, (int)(abajo & 0xFF)), Canal(c.G, (int)((abajo >> 8) & 0xFF)), Canal(c.B, (int)((abajo >> 16) & 0xFF)));
    }

    /// <summary>
    /// Los colores en el papel: las caras de la superficie, opacas con el color de la pantalla (la primera,
    /// sobre el blanco; las de adelante, teñidas por las de atrás); las aristas, mezcladas con su cara; las
    /// demandas de adentro, tenues y después de la cara que las tapa; el relleno del contorno, debajo de la rejilla.
    /// </summary>
    private static void Colores(string numero, Escena2D vista, Escena2D contorno, List<DibujoEmf> v, List<DibujoEmf> c)
    {
        var caras = vista.Primitivas.OfType<Poligono>().Where(g => g.Capa == "superficie").ToList();
        var leidas = v.Where(d => d.Tipo == "poligono").Take(caras.Count).ToList();
        var primera = caras[0];
        var sobreBlanco = caras.Zip(leidas).Count(z => z.Second.Relleno == Sobre(z.First.Relleno, 0xFFFFFF));
        Check($"EMF {numero}: las {caras.Count} caras van opacas con el color de la pantalla: la de más atrás sobre el blanco, y {caras.Count - sobreBlanco} teñidas por las caras de atrás",
            leidas.Count == caras.Count && leidas[0].Relleno == Sobre(primera.Relleno, 0xFFFFFF) && caras.Count - sobreBlanco > caras.Count / 3,
            $"primera #{leidas.FirstOrDefault()?.Relleno:X6} (esperada #{Sobre(primera.Relleno, 0xFFFFFF):X6})");
        Check($"EMF {numero}: la arista de cada cara (1F2937 con opacidad 0.16) va mezclada sobre su cara, no negra",
            caras.Zip(leidas).All(z => z.Second.Pluma is { } p && p == Sobre(z.First.Borde, z.Second.Relleno!.Value)));

        var demandas = vista.Primitivas.OfType<Circulo>().Where(x => x.Capa == "demandas").ToList();
        var puros = new[] { Ref(0x2E, 0x9D, 0x4A), Ref(0xDC, 0x26, 0x26) };
        var elipses = v.Where(d => d.Tipo == "elipse").ToList();
        var tenues = elipses.Count(d => d.Relleno is { } r && !puros.Contains(r));
        var ultimaCara = v.FindLastIndex(d => d.Tipo == "poligono" && leidas.Contains(d));
        Check($"EMF {numero}: las demandas que quedan dentro de la superficie se ven a través de ella ({tenues} de {demandas.Count}, tenues), y la resaltada encima, de su color",
            tenues > 0 && elipses.Count == demandas.Count + 1 && elipses[^1].Relleno is { } res && puros.Contains(res) && v.IndexOf(elipses[^1]) > ultimaCara);

        var rellenoContorno = contorno.Primitivas.OfType<Poligono>().First(g => g.Capa == "contorno");
        var primeroC = c.FirstOrDefault(d => d.Tipo == "poligono");
        var primeraRejilla = c.FindIndex(d => d.Tipo == "polilinea");
        Check($"EMF {numero}: el relleno tenue del contorno Mx–My va debajo de la rejilla (antes de sus líneas) y su borde gris pizarra en su lugar",
            primeroC is { Pluma: null } && primeroC.Relleno == Sobre(rellenoContorno.Relleno, 0xFFFFFF) && c.IndexOf(primeroC) < primeraRejilla
            && c.Any(d => d.Tipo == "poligono" && d.Relleno is null && d.Pluma == Ref(0x33, 0x41, 0x55)));
    }

    // ------------------------------------------------------------------------------------

    /// <summary>Lado a lado en la hoja carta; uno bajo el otro en una hoja angosta; y siempre cabe a lo alto con su pie.</summary>
    private static void LaDisposicion()
    {
        var carta = DiagramaEnLaMemoria.Disposicion(504);
        Check("disposición: en los 504 pt de la hoja carta van lado a lado, a 0.75 pt por px (la letra más chica de 7.5 pt)",
            carta is { LadoALado: true, AnchoPx: 672.0, AltoPx: 320.0 } && Math.Abs(carta.PtPorPx - 0.75) < 1e-12 && Math.Abs(carta.AltoPt - 240) < 1e-9);
        var angosta = DiagramaEnLaMemoria.Disposicion(400);
        Check("disposición: en una hoja de 400 pt (la letra quedaría de menos de 6.5 pt) van uno bajo el otro, la 3D arriba",
            !angosta.LadoALado && angosta.Contorno.Y > angosta.Vista.Y + angosta.Vista.Alto && Math.Abs(angosta.AnchoPt - 400) < 1e-9
            && angosta.AltoPt + DiagramaEnLaMemoria.AltoDelPiePt <= ArmadorMemoria.AltoUtilPt + 1e-9);
        var justa = DiagramaEnLaMemoria.Disposicion(430);
        Check("disposición: uno bajo el otro y más alto que la hoja, se achica hasta caber con su pie (590 pt)",
            !justa.LadoALado && Math.Abs(justa.AltoPt + DiagramaEnLaMemoria.AltoDelPiePt - ArmadorMemoria.AltoUtilPt) < 1e-9 && justa.AnchoPt < 430,
            $"{justa.AnchoPt:0.#} × {justa.AltoPt:0.#} pt");
    }

    // ------------------------------------------------------------------------------------

    /// <summary>El EMF de una figura de la memoria, como lo pone el Word (para comparar dibujos).</summary>
    private static byte[] Emf(BloqueDiagrama b) => DiagramaEnLaMemoria.Emf(b, DiagramaEnLaMemoria.Disposicion(GeneradorWord.AnchoUtilPt()));

    private static IEnumerable<string> TextosDelEmf(BloqueDiagrama b) => LectorEmf.Leer(Emf(b)).Dibujos.Where(d => d.Tipo == "texto").Select(d => d.Cadena!);

    /// <summary>La celda de un dato de la hoja por el nombre de su renglon en la app (la primera caja del renglon).</summary>
    private static (int Fila, int Columna) Dato(string ruta, string hoja, string etiqueta)
    {
        var app = AppDeHoja.Armar(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), hoja, Path.GetFileName(ruta));
        var c = app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().First(r => r.Etiqueta.StartsWith(etiqueta, StringComparison.Ordinal)).Valores[0];
        return (c.Fila, c.Columna);
    }

    /// <summary>La Pu de la primera combinacion en COMBINACIONES (la demanda 1, la que resalta la vista de la hoja).</summary>
    private static (int Fila, int Columna) PuDeLaPrimera(string ruta)
    {
        var app = AppDeHoja.Armar(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), "COMBINACIONES", Path.GetFileName(ruta));
        var t = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().First(x => x.Encabezados.Any(e => e.StartsWith("Pu", StringComparison.Ordinal)));
        var j = t.Encabezados.ToList().FindIndex(e => e.StartsWith("Pu", StringComparison.Ordinal));
        var c = (CampoApp)t.Filas[0][j]!;
        return (c.Fila, c.Columna);
    }

    private static void Escribir(string ruta, params (string Hoja, int Fila, int Columna, string Texto)[] datos)
    {
        var calc = LibroCalculo.Abrir(ruta);

        foreach (var (h, f, c, t) in datos)
        {
            if (!calc.Escribir(h, f, c, t, out var error))
            {
                throw new InvalidOperationException($"{h}!{f},{c}: {error}");
            }
        }

        calc.Guardar(ruta);

        // La fecha del archivo cambia aunque se guarde dos veces en el mismo instante: la cache de la memoria la mira.
        File.SetLastWriteTimeUtc(ruta, File.GetLastWriteTimeUtc(ruta).AddSeconds(1));
    }

    /// <summary>Mas acero, mas carga, otra vista de la hoja y los valores de Excel en vivo: la figura y sus D/C cambian.</summary>
    private static void CambiaConLosDatos(Memoria m)
    {
        var ruta = m.Ruta("columnas-concreto");
        BloqueDiagrama Columna(IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos = null) =>
            Diagramas(m.Armador.Armar(m.Proyecto, vivos)).First(b => b.Libro == Columnas);

        var antes = Columna();
        var emfAntes = Emf(antes);
        var dcAntes = antes.Figura.Diagrama!.Gobernante!.Relacion;
        var astAntes = antes.Figura.Diagrama.Seccion.Ast;

        // Mas acero: las cuatro esquinas de #8 a #10.
        var esquinas = Dato(ruta, "COLUMNA", "Varilla de las cuatro esquinas");
        Escribir(ruta, ("COLUMNA", esquinas.Fila, esquinas.Columna, "#10"));
        var acero = Columna();
        Check("más acero (esquinas de #8 a #10): la figura cambia, con más Ast, menos D/C y el pie con el armado nuevo (4#10)",
            acero.Figura.Diagrama!.Seccion.Ast > astAntes + 1 && acero.Figura.Diagrama.Gobernante!.Relacion < dcAntes - 0.01
            && acero.Pie.Contains("4#10", StringComparison.Ordinal) && !Emf(acero).AsSpan().SequenceEqual(emfAntes),
            $"Ast {astAntes:0.00} → {acero.Figura.Diagrama.Seccion.Ast:0.00} cm² · D/C {dcAntes:0.000} → {acero.Figura.Diagrama.Gobernante?.Relacion:0.000} · «{acero.Pie}»");
        Escribir(ruta, ("COLUMNA", esquinas.Fila, esquinas.Columna, "#8"));

        // Mas carga: la Pu de la primera combinacion (la resaltada) de 105 a 250 t.
        var pu = PuDeLaPrimera(ruta);
        Escribir(ruta, ("COMBINACIONES", pu.Fila, pu.Columna, "250"));
        var carga = Columna();
        var d0 = carga.Figura.Diagrama!.Demandas[0];
        Check("más carga (la Pu de la demanda 1 de 105 a 250 t): su punto sube, su D/C crece y el título del contorno en el EMF la dice",
            Math.Abs(d0.Demanda.Pu - 250_000) < 1e-6 && d0.Relacion > antes.Figura.Diagrama.Demandas[0].Relacion + 0.1
            && TextosDelEmf(carga).Any(t => t.StartsWith("P-MX-MY · Pu = 250.0 t · D/C ", StringComparison.Ordinal))
            && !TextosDelEmf(antes).Any(t => t.Contains("Pu = 250.0 t", StringComparison.Ordinal)),
            $"D/C {antes.Figura.Diagrama.Demandas[0].Relacion:0.000} → {d0.Relacion:0.000} · {string.Join(" | ", TextosDelEmf(carga).Where(t => t.StartsWith("P-MX", StringComparison.Ordinal)))}");
        Escribir(ruta, ("COMBINACIONES", pu.Fila, pu.Columna, "105"));

        // La vista de la hoja: azimut 30°, elevacion 40° y la demanda 2.
        var hv = LibroConFormato.Abrir(ruta).Nombres["CadLink_3D_Vista"];
        Escribir(ruta, ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1, "30"), ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1 + 1, "40"),
            ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1 + 2, "2"));
        var girada = Columna();
        Check("otra vista en CadLink_3D_Vista (30°, 40°, la demanda 2): la figura sale así y el contorno es el de la demanda 2 (Pu = 85.5 t)",
            girada.Figura is { Azimut: 30, Elevacion: 40, Resaltada: 1 } && TextosDelEmf(girada).Any(t => t.StartsWith("P-MX-MY · Pu = 85.5 t · D/C 0.75", StringComparison.Ordinal)),
            $"{girada.Figura.Azimut} {girada.Figura.Elevacion} {girada.Figura.Resaltada}");
        Escribir(ruta, ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1, "-45"), ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1 + 1, "26"),
            ("COLUMNA", hv.Rango.Fila1, hv.Rango.Columna1 + 2, "1"));

        // Con el libro abierto en Excel: la Pu que Excel tiene en pantalla, sin guardar.
        var pedido = m.Armador.Pedidos(m.Proyecto).First(x => x.Ruta == ruta && x.Hoja == "COMBINACIONES" && x.Rango.Contiene(pu.Fila, pu.Columna));
        var enPantalla = LibroCalculo.Abrir(ruta).Valores("COMBINACIONES", pedido.Rango);
        enPantalla[pu] = 250.0;
        var vivos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(pedido.Ruta, pedido.Hoja, pedido.Rango)] = enPantalla,
        };
        var fecha = File.GetLastWriteTimeUtc(ruta);
        var enVivo = Columna(vivos);
        var otraVez = Columna();
        Check("con el libro abierto en Excel (valores en vivo, sin guardar): la figura sale con la Pu de Excel (250 t) y su D/C, y el archivo no se toca",
            Math.Abs(enVivo.Figura.Diagrama!.Demandas[0].Demanda.Pu - 250_000) < 1e-6
            && Math.Abs(enVivo.Figura.Diagrama.Demandas[0].Relacion - d0.Relacion) < 1e-9 && File.GetLastWriteTimeUtc(ruta) == fecha);
        Check("y sin los valores en vivo vuelve a la del libro guardado (105 t)",
            Math.Abs(otraVez.Figura.Diagrama!.Demandas[0].Demanda.Pu - 105_000) < 1e-6 && Emf(otraVez).AsSpan().SequenceEqual(emfAntes));

        var reloj = System.Diagnostics.Stopwatch.StartNew();
        _ = m.Armador.Armar(m.Proyecto);
        Check($"armar otra vez sin cambios no vuelve a calcular el diagrama ({reloj.ElapsedMilliseconds} ms)", reloj.ElapsedMilliseconds < 1500);
    }

    // ------------------------------------------------------------------------------------

    /// <summary>Un bloque mal escrito (una forma que no existe): la seccion sale como antes y queda el aviso.</summary>
    private static void BloqueRoto(string carpetaHojas, string salida)
    {
        var m = Nueva(carpetaHojas, Path.Combine(salida, "Edificio con el bloque roto"), "columnas-concreto");
        var bien = m.Armador.Armar(m.Proyecto);
        var ruta = m.Ruta("columnas-concreto");
        Escribir(ruta, ("_CADLINK3D", 4, 2, "OCTAGONAL"));
        var roto = m.Armador.Armar(m.Proyecto);
        Check("un bloque mal escrito (Forma = OCTAGONAL): no sale la figura y queda el aviso de lo que le falta",
            Diagramas(bien).Count == 1 && Diagramas(roto).Count == 0 && roto.Figuras.Count == 0
            && roto.Avisos.Any(a => a.StartsWith("4.1 DISEÑO DE COLUMNAS DE CONCRETO: No se puede dibujar el diagrama de interacción 3D: la forma «OCTAGONAL» no existe", StringComparison.Ordinal)),
            string.Join(" | ", roto.Avisos));
        Check("y la sección sale como antes: las mismas tablas, en el mismo orden",
            Firma(roto.Cuerpo.Where(x => x is not BloqueAviso)) == Firma(bien.Cuerpo.Where(x => x is not BloqueDiagrama and not BloqueAviso)));
    }

    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Sin el bloque, la memoria de antes: un libro de columnas sin el ancla CadLink_3D, la casilla
    /// «Diagramas» apagada, y los 11 libros de la empresa (con la casilla encendida o apagada dan lo mismo).
    /// </summary>
    private static void SinElBloque(string carpetaHojas, string salida, Memoria conDiagramas)
    {
        // La casilla apagada.
        var apagada = ArchivoMemoria.Copiar(conDiagramas.Proyecto);

        foreach (var s in apagada.Secciones.Where(x => x.Fuente is not null))
        {
            s.Fuente!.Diagramas = false;
        }

        var con = conDiagramas.Armador.Armar(conDiagramas.Proyecto);
        var sin = conDiagramas.Armador.Armar(apagada);
        var rutaSin = Path.Combine(salida, "memoria-sin-diagramas.docx");
        GeneradorWord.Escribir(sin, rutaSin);
        using (var z = ZipFile.OpenRead(rutaSin))
        {
            Check("con «Diagramas» apagado la sección sale sin las figuras (y el Word, sin EMF): las mismas tablas en el mismo orden",
                Diagramas(sin).Count == 0 && sin.Figuras.Count == 0 && !z.Entries.Any(e => e.FullName.EndsWith(".emf", StringComparison.Ordinal))
                && Firma(sin.Cuerpo) == Firma(con.Cuerpo.Where(x => x is not BloqueDiagrama and not BloqueDibujo and not BloqueCroquis)));
        }

        Check("«Diagramas» se guarda en la memoria y una memoria de antes (sin él) lo trae encendido",
            ArchivoMemoria.Copiar(apagada).Secciones.Where(x => x.Fuente is not null).All(x => !x.Fuente!.Diagramas)
            && System.Text.Json.JsonSerializer.Deserialize<FuenteExcel>("{\"Archivo\":\"hojas\\\\x.xlsx\"}")!.Diagramas);

        // Un libro de columnas sin el ancla.
        var m = Nueva(carpetaHojas, Path.Combine(salida, "Edificio sin el ancla"), "columnas-concreto");
        var ruta = m.Ruta("columnas-concreto");

        using (var z = ZipFile.Open(ruta, ZipArchiveMode.Update))
        {
            var e = z.GetEntry("xl/workbook.xml")!;
            string xml;

            using (var r = new StreamReader(e.Open()))
            {
                xml = r.ReadToEnd();
            }

            e.Delete();
            var nuevo = z.CreateEntry("xl/workbook.xml");
            using var w = new StreamWriter(nuevo.Open(), new UTF8Encoding(false));
            w.Write(Regex.Replace(xml, "<definedName name=\"CadLink_3D\"[^>]*>[^<]*</definedName>", string.Empty));
        }

        var sinAncla = m.Armador.Armar(m.Proyecto);
        Check("un libro de columnas sin el ancla CadLink_3D sale como antes: sus tablas, sin figura y sin aviso",
            !ArmadorMemoria.TieneDiagrama(LibroConFormato.Abrir(ruta)) && Diagramas(sinAncla).Count == 0 && sinAncla.Avisos.Count == 0
            && Firma(sinAncla.Cuerpo.Where(x => x is BloqueTabla)) == Firma(con.Cuerpo.Where(x => x is BloqueTabla bt && bt.Libro == Columnas)),
            string.Join(" | ", sinAncla.Avisos));

        // Los 13 libros de la empresa: con la casilla encendida o apagada, la misma memoria, la misma vista previa y el mismo Word.
        var carpeta = Path.Combine(salida, "Casa con los libros de la empresa");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CASA DE PRUEBA" });
        var libros = 0;

        foreach (var entrada in CatalogoMemoria.Hojas.Where(h => h.Archivo.Length > 0 && !Program.EsLibroNuevo(h.Archivo)))
        {
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
            EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()).Take(2));
            libros += ArmadorMemoria.TieneDiagrama(libro) ? 100 : 1;
        }

        var armador = new ArmadorMemoria(carpeta);
        var encendida = armador.Armar(p);
        var q = ArchivoMemoria.Copiar(p);

        foreach (var s in q.Secciones.Where(x => x.Fuente is not null))
        {
            s.Fuente!.Diagramas = false;
        }

        var apagadaEmpresa = armador.Armar(q);

        // La hoja TRABE lleva con la opcion encendida el armado de su trabe (seccion [20]); sin el, todo lo demas es igual.
        var trabes = encendida.Cuerpo.OfType<BloqueDibujoDeTrabe>().Count();

        // Y la hoja MODOS, los modos 1, 2 y 3 deformados en 3D (seccion [31]): tambien se quitan para comparar.
        // Y la hoja DESPLAZAMIENTOS HORIZONTALES, como se mueve el edificio (seccion [33]).
        static bool EsModo3D(Bloque b) => b is BloqueDibujo { Hoja: "MODOS" or "DESPLAZAMIENTOS HORIZONTALES" };
        var modos3d = encendida.Cuerpo.Count(EsModo3D); // los 3 modos y los 4 desplazamientos
        var sinTrabe = new MemoriaArmada { Datos = encendida.Datos, ImagenPortada = encendida.ImagenPortada };
        sinTrabe.Indice.AddRange(encendida.Indice);
        sinTrabe.Figuras.AddRange(encendida.Figuras.Where(x => x is not BloqueDibujoDeTrabe && !EsModo3D(x)));
        sinTrabe.Cuerpo.AddRange(encendida.Cuerpo.Where(x => x is not BloqueDibujoDeTrabe && !EsModo3D(x)));
        sinTrabe.Avisos.AddRange(encendida.Avisos);
        encendida = sinTrabe;
        string Documento(MemoriaArmada d, string nombre)
        {
            var r = Path.Combine(salida, nombre);
            GeneradorWord.Escribir(d, r);
            using var z = ZipFile.OpenRead(r);
            using var s = new StreamReader(z.GetEntry("word/document.xml")!.Open());
            return s.ReadToEnd();
        }

        // La casilla tambien quita los croquis de las hojas (memoria8): apagada, la memoria es la de antes sin ellos. Y la hoja
        // TRABE lleva con la opcion encendida el armado de su trabe (dibujo8), que se quito arriba (sinTrabe).
        // La grafica del espectro (seccion [26]) es de la hoja, no un dibujo: sale con la casilla apagada. Es un croquis mas en el Word.
        static bool EsGrafica(Bloque b) => b is BloqueCroquis { Nombre: var n } && n.StartsWith("Gráfico", StringComparison.Ordinal);
        var graficas = apagadaEmpresa.Cuerpo.Count(EsGrafica);
        var croquisEmpresa = encendida.Cuerpo.OfType<BloqueCroquis>().Count(x => !EsGrafica(x));
        Check($"los {libros} libros de la empresa no traen el bloque: con «Diagramas» encendido o apagado la memoria es la misma salvo sus {croquisEmpresa} croquis, la figura del armado de la trabe, las de los modos 1, 2 y 3 y las de los desplazamientos, y apagada el Word no lleva croquis",
            libros == 13 && trabes == 1 && modos3d == 3 + 4 && Diagramas(encendida).Count == 0 && !encendida.Cuerpo.OfType<BloqueDibujo>().Any()
            && Firma(encendida.Cuerpo.Where(x => x is not BloqueCroquis || EsGrafica(x))) == Firma(apagadaEmpresa.Cuerpo)
            && !apagadaEmpresa.Cuerpo.OfType<BloqueCroquis>().Any(x => !EsGrafica(x)) && graficas == encendida.Cuerpo.Count(EsGrafica)
            && encendida.Avisos.SequenceEqual(apagadaEmpresa.Avisos) && croquisEmpresa > 0
            && Veces(Documento(encendida, "empresa-con-diagramas.docx"), "croquis.emf") == croquisEmpresa + graficas
            && Veces(Documento(apagadaEmpresa, "empresa-sin-diagramas.docx"), "croquis.emf") == graficas,
            $"{libros} · {trabes} trabes · {modos3d} modos · {Diagramas(encendida).Count} diagramas · {croquisEmpresa} croquis · {graficas} gráficas");
    }

    private static int Veces(string texto, string que) => (texto.Length - texto.Replace(que, string.Empty, StringComparison.Ordinal).Length) / que.Length;

    /// <summary>Lo que define una lista de bloques para compararla: tipo, titulo, tabla (hoja, rango, renglones y textos), figura y aviso.</summary>
    private static string Firma(IEnumerable<Bloque> bloques) => string.Join("\n", bloques.Select(b => b switch
    {
        BloqueTitulo t => "T " + t.Completo,
        BloqueTabla t => $"X {t.Libro} {t.Tabla.Hoja} {t.Tabla.Rango} {t.SaltoAntes} {t.Tabla.Filas.Count} "
                         + string.Join("|", t.Tabla.Filas.SelectMany(f => f.Celdas).Select(c => c?.Texto)).GetHashCode(StringComparison.Ordinal),
        BloqueImagen i => "I " + i.Numero + " " + i.Pie,
        BloqueDiagrama d => "D " + d.Numero + " " + d.Pie + " " + d.Figura.Huella.GetHashCode(StringComparison.Ordinal),
        BloqueParrafo p => "P " + p.Tipo + " " + p.Texto,
        BloqueAviso a => "A " + a.Texto,
        _ => b.GetType().Name,
    }));
}
