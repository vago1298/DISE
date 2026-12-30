using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [10] LOS DIBUJOS DE LAS HOJAS, DIBUJADOS POR CADLINK (DRAWINGML A SVG, SIN EXCEL)
//
//  Con los libros de Plantillas/Hojas tal cual (no se tocan: lo que se escribe va al calculo en
//  memoria) y con un libro chico que se arma aqui mismo, en memoria, para los casos con numeros:
//    - todos los dibujos de todos los libros se dibujan sin excepcion y su SVG es XML valido; cuantas
//      formas hay y cuantas salen (las que no salen son botones, ocultas o graficas);
//    - un grupo con chOff/chExt pone a su hijo donde debe; una punta de flecha sale en su extremo; un
//      guion da su stroke-dasharray; un schemeClr con lumMod da el color del tema; una imagen lleva
//      su recorte; los botones de macro no salen;
//    - un texto ligado da el valor nuevo despues de escribir un dato en el LibroCalculo (en el libro
//      chico y en uno de la empresa);
//    - las imagenes PNG del libro de sismo van con su MIME; la ecuacion de Mo sale traducida;
//    - en la app, cada figura queda en el apartado de su renglon, la pagina lleva el SVG, en oscuro el
//      papel sigue blanco, y las hojas sin dibujos quedan como antes (sin nada nuevo en la firma ni en
//      la pagina); Valores manda los textos ligados que cambian; el script de la pagina los pone
//      (node, js/pagina.js).
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaDibujos
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Salida => Path.Combine(Path.GetTempPath(), "prueba-memorias", "dibujos");

    private static string NombreDeArchivo(string s) => string.Concat(s.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));

    // ------------------------------------------------------------------ medir (dotnet run -- dibujos)

    /// <summary>
    /// Cada hoja con dibujos de cada libro: formas que hay y que salen, milisegundos de la primera vez
    /// (sin lo guardado), KB del SVG y los avisos; cada figura va a la salida como .svg.
    /// </summary>
    public static int Medir(string ruta, string? soloHoja)
    {
        var libros = Directory.Exists(ruta) ? Directory.GetFiles(ruta).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string> { ruta };
        Directory.CreateDirectory(Salida);
        var malos = 0;

        foreach (var libro in libros)
        {
            var fmt = LibroConFormato.Abrir(libro);
            var total = (Hay: 0, Salen: 0, Botones: 0, Ocultas: 0, Graficas: 0, Sin: 0);
            Console.WriteLine($"== {Path.GetFileName(libro)}");

            foreach (var h in fmt.Hojas.Where(h => soloHoja is null || h.Nombre == soloHoja))
            {
                DibujosDeHoja.Olvidar();
                var d = DibujosDeHoja.Leer(fmt, h.Nombre);

                if (d.Conteo.Hay + d.Conteo.Graficas == 0)
                {
                    continue;
                }

                var reloj = System.Diagnostics.Stopwatch.StartNew();
                _ = DibujosDeHoja.Leer(fmt, h.Nombre);
                var guardado = reloj.Elapsed.TotalMilliseconds;
                var kb = 0.0;
                var k = 0;

                foreach (var f in d.Figuras)
                {
                    var svg = f.Svg(l => WebUtility.HtmlEncode(l.Guardado), documento: true);
                    kb += Encoding.UTF8.GetByteCount(svg) / 1024.0;

                    try
                    {
                        XDocument.Parse(svg);
                    }
                    catch (System.Xml.XmlException ex)
                    {
                        malos++;
                        Console.WriteLine($"     SVG NO VALIDO en la figura {f.Indice}: {ex.Message}");
                    }

                    File.WriteAllText(Path.Combine(Salida, NombreDeArchivo($"{Path.GetFileNameWithoutExtension(libro)} - {h.Nombre} - {k++}.svg")), svg, new UTF8Encoding(false));
                }

                var c = d.Conteo;
                total = (total.Hay + c.Hay, total.Salen + c.Salen, total.Botones + c.Botones, total.Ocultas + c.Ocultas, total.Graficas + c.Graficas, total.Sin + c.SinDibujar);
                Console.WriteLine($"   [{h.Nombre}]{(h.Oculta ? " (oculta)" : string.Empty)} formas {c.Hay} · salen {c.Salen} · botones {c.Botones} · ocultas {c.Ocultas} · " +
                                  $"sin dibujar {c.SinDibujar} · vacías {c.Vacias} · gráficas {c.Graficas} · figuras {d.Figuras.Count} (en la app {d.Figuras.Count(f => !f.SoloMarcas)}) · " +
                                  $"ligados {d.Figuras.Sum(f => f.Ligados.Count)} · {d.Milisegundos:0.0} ms (guardado {guardado:0.00} ms) · {kb:0.0} KB");

                foreach (var a in d.Avisos.Take(6))
                {
                    Console.WriteLine("       aviso: " + a);
                }
            }

            Console.WriteLine($"   TOTAL formas {total.Hay} · salen {total.Salen} · botones {total.Botones} · ocultas {total.Ocultas} · sin dibujar {total.Sin} · gráficas {total.Graficas}");
        }

        Console.WriteLine(malos == 0 ? "todos los SVG son XML válido" : $"{malos} SVG no válidos");
        return malos == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ la seccion [10]

    public static void Todo(string carpetaHojas, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(Salida);
        TodosLosLibros(carpetaHojas);
        LibroChico();
        ImagenesYEcuaciones(carpetaHojas);
        TextoLigadoEnLibro(carpetaHojas);
        EnLaApp(carpetaHojas);
        LaVistaComoHoja(carpetaHojas);
        ElScript(carpetaHojas, arnes);
    }

    /// <summary>Los libros de la empresa (los .xlsm y los de las NTC con dibujos), sin los que pueda estar escribiendo otro.</summary>
    private static IEnumerable<string> Libros(string carpeta) =>
        Directory.GetFiles(carpeta).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.Ordinal);

    /// <summary>
    /// Todos los dibujos de todos los libros: sin excepcion, XML valido, y cada forma contada (sale,
    /// es boton, esta oculta, esta vacia o no se pudo dibujar).
    /// </summary>
    private static void TodosLosLibros(string carpeta)
    {
        var errores = new List<string>();
        var noValidos = new List<string>();
        var cuentas = new List<string>();
        var (hay, salen, botones, ocultas, vacias, sin, graficas, figuras, hojas) = (0, 0, 0, 0, 0, 0, 0, 0, 0);
        var porLibro = new Dictionary<string, ConteoDeFormas>(StringComparer.Ordinal);

        foreach (var ruta in Libros(carpeta))
        {
            LibroConFormato fmt;

            try
            {
                fmt = LibroConFormato.Abrir(ruta);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                errores.Add(Path.GetFileName(ruta) + ": " + ex.Message);
                continue;
            }

            var total = ConteoDeFormas.Cero;

            foreach (var h in fmt.Hojas)
            {
                DibujosDeUnaHoja d;

                try
                {
                    d = DibujosDeHoja.Leer(fmt, h.Nombre);

                    foreach (var f in d.Figuras)
                    {
                        // Las dos formas del SVG: como archivo (la vista como hoja) y dentro de la pagina.
                        XDocument.Parse(f.Svg(l => WebUtility.HtmlEncode(l.Guardado), documento: true));
                        XDocument.Parse(f.Svg(l => "<span class=\"dl\" id=\"" + DibujoApp.Id(l) + "\">" + WebUtility.HtmlEncode(l.Guardado) + "</span>"));
                    }
                }
                catch (System.Xml.XmlException ex)
                {
                    noValidos.Add($"{Path.GetFileName(ruta)} / {h.Nombre}: {ex.Message}");
                    continue;
                }
                catch (Exception ex)
                {
                    errores.Add($"{Path.GetFileName(ruta)} / {h.Nombre}: {ex.GetType().Name} {ex.Message}");
                    continue;
                }

                var c = d.Conteo;

                if (c.Salen + c.Botones + c.Ocultas + c.Vacias + c.SinDibujar != c.Hay)
                {
                    cuentas.Add($"{Path.GetFileName(ruta)} / {h.Nombre}: hay {c.Hay}, salen {c.Salen}, botones {c.Botones}, ocultas {c.Ocultas}, vacías {c.Vacias}, sin dibujar {c.SinDibujar}");
                }

                errores.AddRange(d.Avisos.Where(a => a.Contains("no se pudo dibujar", StringComparison.Ordinal)).Select(a => $"{Path.GetFileName(ruta)} / {h.Nombre}: {a}"));
                total = new ConteoDeFormas(total.Hay + c.Hay, total.Salen + c.Salen, total.Botones + c.Botones, total.Ocultas + c.Ocultas,
                    total.Graficas + c.Graficas, total.SinDibujar + c.SinDibujar, total.Vacias + c.Vacias);
                figuras += d.Figuras.Count;
                hojas += d.Dibujos.Count > 0 ? 1 : 0;
            }

            porLibro[Path.GetFileName(ruta)] = total;
            (hay, salen, botones, ocultas, vacias, sin, graficas) = (hay + total.Hay, salen + total.Salen, botones + total.Botones, ocultas + total.Ocultas,
                vacias + total.Vacias, sin + total.SinDibujar, graficas + total.Graficas);
        }

        Check("todos los dibujos de todos los libros de Plantillas/Hojas se dibujan sin excepción", errores.Count == 0, string.Join(" | ", errores.Take(5)));
        Check($"y el SVG de cada figura es XML válido, como archivo y dentro de la página ({figuras} figuras de {hojas} hojas)", noValidos.Count == 0,
            string.Join(" | ", noValidos.Take(5)));
        Check("cada forma está contada: sale, es botón de macro, está oculta, está vacía o no se pudo dibujar", cuentas.Count == 0, string.Join(" | ", cuentas.Take(5)));
        Console.WriteLine($"        formas {hay} · salen {salen} · botones {botones} · ocultas o controles {ocultas} · vacías {vacias} · sin dibujar {sin} · gráficas (en vivo) {graficas}");

        foreach (var (libro, c) in porLibro.Where(kv => kv.Value.Hay > 0))
        {
            Console.WriteLine($"          {libro}: {c.Hay} formas · salen {c.Salen}");
        }

        Check("ninguna forma de los libros se queda sin dibujar por no entenderse (EMF, figura desconocida)", sin == 0, sin.ToString(Inv));
        var acero = porLibro.GetValueOrDefault("Conexiones de Acero.xlsm");
        Check("Conexiones de Acero: sus 4 557 formas, y salen 4 553 (4 controles ocultos)", acero is { Hay: 4557, Salen: 4553, Ocultas: 4 },
            acero is null ? "no está" : $"{acero.Hay} · {acero.Salen} · {acero.Ocultas}");
        var muros = porLibro.GetValueOrDefault("Rev. Muros.Mampo.xlsm");
        Check("los botones de macro no salen: las 16 formas del PANEL de muros son botones", muros is { Hay: 16, Botones: 16, Salen: 0 },
            muros is null ? "no está" : $"{muros.Hay} · {muros.Botones} · {muros.Salen}");
        var modos = porLibro.GetValueOrDefault("MODOS DE VIBRACION.xlsm");
        Check("MODOS DE VIBRACIÓN: en la hoja solo trae su gráfica (en vivo) y 9 botones de formulario ocultos; sus formas son de la gráfica",
            modos is { Hay: 9, Ocultas: 9, Salen: 0, Graficas: 1 }, modos is null ? "no está" : $"{modos.Hay} · {modos.Ocultas} · {modos.Graficas}");
    }

    // ------------------------------------------------------------------ el libro chico, con numeros

    private const string Png1x1 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    /// <summary>
    /// Un libro chico, armado aqui (nada de Excel), con un dibujo de cada cosa que se revisa con
    /// numeros. Columnas y renglones por omision: A mide 48 pt y cada renglon 15 pt.
    /// </summary>
    private static string LibroDePrueba()
    {
        const string Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        const string Am = "http://schemas.openxmlformats.org/drawingml/2006/main";
        string Desde(int col, int fila, long dx = 0, long dy = 0) =>
            $"<xdr:from><xdr:col>{col}</xdr:col><xdr:colOff>{dx}</xdr:colOff><xdr:row>{fila}</xdr:row><xdr:rowOff>{dy}</xdr:rowOff></xdr:from>";
        string Sp(int id, string nombre, string xfrm, string geo, string resto, string atributos = "macro=\"\" textlink=\"\"", string nv = "") =>
            $"<xdr:sp {atributos}><xdr:nvSpPr><xdr:cNvPr id=\"{id}\" name=\"{nombre}\"{nv}/><xdr:cNvSpPr/></xdr:nvSpPr><xdr:spPr>{xfrm}{geo}{resto}</xdr:spPr></xdr:sp>";
        string Xfrm(long x, long y, long cx, long cy) => $"<a:xfrm><a:off x=\"{x}\" y=\"{y}\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm>";
        const string Rect = "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>";
        const string Linea = "<a:prstGeom prst=\"line\"><a:avLst/></a:prstGeom>";

        var dibujo = new StringBuilder();
        dibujo.Append($"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><xdr:wsDr xmlns:xdr=\"{Xdr}\" xmlns:a=\"{Am}\" ")
              .Append("xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");

        // 1. Un grupo (twoCellAnchor de B3 a D6, 100 × 50 pt) con chOff (1000, 2000) y chExt (100, 50): su
        //    hijo en (1010, 2020) de 20 × 10 va en la hoja en (48 + 10, 30 + 20) = (58, 50).
        dibujo.Append("<xdr:twoCellAnchor>").Append(Desde(1, 2)).Append("<xdr:to><xdr:col>3</xdr:col><xdr:colOff>50800</xdr:colOff><xdr:row>5</xdr:row><xdr:rowOff>63500</xdr:rowOff></xdr:to>")
              .Append("<xdr:grpSp><xdr:nvGrpSpPr><xdr:cNvPr id=\"2\" name=\"Grupo\"/><xdr:cNvGrpSpPr/></xdr:nvGrpSpPr><xdr:grpSpPr><a:xfrm><a:off x=\"609600\" y=\"381000\"/>")
              .Append("<a:ext cx=\"1270000\" cy=\"635000\"/><a:chOff x=\"1000\" y=\"2000\"/><a:chExt cx=\"100\" cy=\"50\"/></a:xfrm></xdr:grpSpPr>")
              .Append(Sp(3, "Hijo", Xfrm(1010, 2020, 20, 10), Rect, "<a:solidFill><a:srgbClr val=\"FF0000\"/></a:solidFill><a:ln><a:noFill/></a:ln>"))
              .Append("</xdr:grpSp><xdr:clientData/></xdr:twoCellAnchor>");

        // 2. Una cota: linea de (0, 150) a (100, 150) de 1 pt, con guion y punta al final (tailEnd).
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(0, 10)).Append("<xdr:ext cx=\"1270000\" cy=\"0\"/>")
              .Append(Sp(4, "Cota", Xfrm(0, 1905000, 1270000, 0), Linea,
                  "<a:noFill/><a:ln w=\"12700\"><a:solidFill><a:srgbClr val=\"000000\"/></a:solidFill><a:prstDash val=\"dash\"/><a:round/><a:tailEnd type=\"triangle\" w=\"sm\" len=\"sm\"/></a:ln>"))
              .Append("<xdr:clientData/></xdr:oneCellAnchor>");

        // 3. Otra de (0, 180) a (100, 180), de 0.5 pt, punto y raya, con la punta al principio (headEnd).
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(0, 12)).Append("<xdr:ext cx=\"1270000\" cy=\"0\"/>")
              .Append(Sp(5, "Eje", Xfrm(0, 2286000, 1270000, 0), Linea,
                  "<a:noFill/><a:ln w=\"6350\"><a:solidFill><a:srgbClr val=\"7F7F7F\"/></a:solidFill><a:prstDash val=\"dashDot\"/><a:headEnd type=\"triangle\" w=\"sm\" len=\"sm\"/></a:ln>"))
              .Append("<xdr:clientData/></xdr:oneCellAnchor>");

        // 4. Un rectangulo con el color del tema: accent1 (4472C4) con lumMod 75 % es 2F5597, el «más oscuro 25 %» de Excel; absoluteAnchor en (192, 30).
        dibujo.Append("<xdr:absoluteAnchor><xdr:pos x=\"2438400\" y=\"381000\"/><xdr:ext cx=\"254000\" cy=\"127000\"/>")
              .Append(Sp(6, "Tema", Xfrm(2438400, 381000, 254000, 127000), Rect, "<a:solidFill><a:schemeClr val=\"accent1\"><a:lumMod val=\"75000\"/></a:schemeClr></a:solidFill>"))
              .Append("<xdr:clientData/></xdr:absoluteAnchor>");

        // 5. Un texto ligado a B1 (=A1*3): Excel guardo «6».
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(4, 7)).Append("<xdr:ext cx=\"762000\" cy=\"152400\"/>")
              .Append("<xdr:sp macro=\"\" textlink=\"$B$1\"><xdr:nvSpPr><xdr:cNvPr id=\"7\" name=\"Ligado\"/><xdr:cNvSpPr txBox=\"1\"/></xdr:nvSpPr><xdr:spPr>")
              .Append(Xfrm(2438400, 1333500, 762000, 152400)).Append(Rect).Append("<a:noFill/></xdr:spPr><xdr:txBody><a:bodyPr wrap=\"none\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"ctr\"/>")
              .Append("<a:lstStyle/><a:p><a:pPr algn=\"ctr\"/><a:fld id=\"{00000000-0000-0000-0000-000000000001}\" type=\"TxLink\"><a:rPr lang=\"es-MX\" sz=\"900\" b=\"1\">")
              .Append("<a:solidFill><a:srgbClr val=\"1F4E79\"/></a:solidFill><a:latin typeface=\"Arial\"/></a:rPr><a:pPr algn=\"ctr\"/><a:t>6</a:t></a:fld></a:p></xdr:txBody></xdr:sp>")
              .Append("<xdr:clientData/></xdr:oneCellAnchor>");

        // 6. Una imagen PNG de 40 × 20 pt en G3, con un cuarto recortado a la izquierda (srcRect l = 25 %).
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(6, 2)).Append("<xdr:ext cx=\"508000\" cy=\"254000\"/>")
              .Append("<xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"8\" name=\"Imagen 1\"/><xdr:cNvPicPr/></xdr:nvPicPr><xdr:blipFill><a:blip r:embed=\"rId1\"/>")
              .Append("<a:srcRect l=\"25000\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill><xdr:spPr>").Append(Xfrm(3657600, 381000, 508000, 254000))
              .Append(Rect).Append("</xdr:spPr></xdr:pic><xdr:clientData/></xdr:oneCellAnchor>");

        // 7. Un boton de macro (no sale), una forma oculta (no sale) y una imagen EMF (no se puede: aviso).
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(8, 2)).Append("<xdr:ext cx=\"762000\" cy=\"190500\"/>")
              .Append(Sp(9, "Boton", Xfrm(0, 0, 762000, 190500), "<a:prstGeom prst=\"roundRect\"><a:avLst/></a:prstGeom>",
                  "<a:solidFill><a:srgbClr val=\"DDEBF7\"/></a:solidFill>", "macro=\"[0]!Hola\" textlink=\"\""))
              .Append("<xdr:clientData/></xdr:oneCellAnchor>");
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(8, 5)).Append("<xdr:ext cx=\"254000\" cy=\"127000\"/>")
              .Append(Sp(10, "Oculta", Xfrm(0, 0, 254000, 127000), Rect, "<a:solidFill><a:srgbClr val=\"00FF00\"/></a:solidFill>", nv: " hidden=\"1\""))
              .Append("<xdr:clientData/></xdr:oneCellAnchor>");
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(8, 8)).Append("<xdr:ext cx=\"254000\" cy=\"127000\"/>")
              .Append("<xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"11\" name=\"Imagen EMF\"/><xdr:cNvPicPr/></xdr:nvPicPr><xdr:blipFill><a:blip r:embed=\"rId2\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill>")
              .Append("<xdr:spPr>").Append(Xfrm(0, 0, 254000, 127000)).Append(Rect).Append("</xdr:spPr></xdr:pic><xdr:clientData/></xdr:oneCellAnchor>");

        // 8. Una ecuacion de Office (a14:m) con su formato lineal en mc:Fallback: la fraccion a/b.
        const string Mm = "http://schemas.openxmlformats.org/officeDocument/2006/math";
        dibujo.Append("<xdr:oneCellAnchor>").Append(Desde(0, 14)).Append("<xdr:ext cx=\"762000\" cy=\"304800\"/>")
              .Append("<mc:AlternateContent xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\" xmlns:a14=\"http://schemas.microsoft.com/office/drawing/2010/main\">")
              .Append("<mc:Choice Requires=\"a14\"><xdr:sp macro=\"\" textlink=\"\"><xdr:nvSpPr><xdr:cNvPr id=\"12\" name=\"Ecuacion\"/><xdr:cNvSpPr txBox=\"1\"/></xdr:nvSpPr><xdr:spPr>")
              .Append(Xfrm(0, 2667000, 762000, 304800)).Append(Rect).Append("<a:noFill/></xdr:spPr><xdr:txBody><a:bodyPr wrap=\"none\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\"/><a:lstStyle/><a:p>")
              .Append($"<a14:m><m:oMathPara xmlns:m=\"{Mm}\"><m:oMath><m:f><m:num><m:r><m:t>𝑎</m:t></m:r></m:num><m:den><m:r><m:t>𝑏</m:t></m:r></m:den></m:f></m:oMath></m:oMathPara></a14:m>")
              .Append("</a:p></xdr:txBody></xdr:sp></mc:Choice><mc:Fallback><xdr:sp macro=\"\" textlink=\"\"><xdr:nvSpPr><xdr:cNvPr id=\"12\" name=\"Ecuacion\"/><xdr:cNvSpPr txBox=\"1\"/></xdr:nvSpPr>")
              .Append("<xdr:spPr>").Append(Xfrm(0, 2667000, 762000, 304800)).Append(Rect).Append("<a:noFill/></xdr:spPr><xdr:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:t>LINEAL a/b</a:t></a:r></a:p></xdr:txBody></xdr:sp>")
              .Append("</mc:Fallback></mc:AlternateContent><xdr:clientData/></xdr:oneCellAnchor>");
        dibujo.Append("</xdr:wsDr>");

        const string Tema = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><a:theme xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" name=\"Office\"><a:themeElements>"
                            + "<a:clrScheme name=\"Office\"><a:dk1><a:sysClr val=\"windowText\" lastClr=\"000000\"/></a:dk1><a:lt1><a:sysClr val=\"window\" lastClr=\"FFFFFF\"/></a:lt1>"
                            + "<a:dk2><a:srgbClr val=\"44546A\"/></a:dk2><a:lt2><a:srgbClr val=\"E7E6E6\"/></a:lt2><a:accent1><a:srgbClr val=\"4472C4\"/></a:accent1><a:accent2><a:srgbClr val=\"ED7D31\"/></a:accent2>"
                            + "<a:accent3><a:srgbClr val=\"A5A5A5\"/></a:accent3><a:accent4><a:srgbClr val=\"FFC000\"/></a:accent4><a:accent5><a:srgbClr val=\"5B9BD5\"/></a:accent5><a:accent6><a:srgbClr val=\"70AD47\"/></a:accent6>"
                            + "<a:hlink><a:srgbClr val=\"0563C1\"/></a:hlink><a:folHlink><a:srgbClr val=\"954F72\"/></a:folHlink></a:clrScheme>"
                            + "<a:fontScheme name=\"Office\"><a:majorFont><a:latin typeface=\"Calibri Light\"/></a:majorFont><a:minorFont><a:latin typeface=\"Calibri\"/></a:minorFont></a:fontScheme>"
                            + "<a:fmtScheme name=\"Office\"><a:fillStyleLst/><a:lnStyleLst><a:ln w=\"6350\"/><a:ln w=\"12700\"/><a:ln w=\"19050\"/></a:lnStyleLst></a:fmtScheme></a:themeElements></a:theme>";

        var partes = new Dictionary<string, string>
        {
            ["[Content_Types].xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                                      + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                                      + "<Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"emf\" ContentType=\"image/x-emf\"/>"
                                      + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
                                      + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
                                      + "<Override PartName=\"/xl/drawings/drawing1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>"
                                      + "<Override PartName=\"/xl/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/>"
                                      + "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>",
            ["_rels/.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                              + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>",
            ["xl/workbook.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
                                  + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Hoja1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>",
            ["xl/_rels/workbook.xml.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                                             + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                                             + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>"
                                             + "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/theme\" Target=\"theme/theme1.xml\"/></Relationships>",
            ["xl/styles.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
                                + "<fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>"
                                + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
                                + "<cellXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/></cellXfs></styleSheet>",
            ["xl/theme/theme1.xml"] = Tema,
            ["xl/worksheets/sheet1.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
                                           + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheetFormatPr defaultRowHeight=\"15\"/><sheetData>"
                                           + "<row r=\"1\"><c r=\"A1\"><v>2</v></c><c r=\"B1\"><f>A1*3</f><v>6</v></c></row></sheetData><drawing r:id=\"rId1\"/></worksheet>",
            ["xl/worksheets/_rels/sheet1.xml.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                                                      + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing1.xml\"/></Relationships>",
            ["xl/drawings/drawing1.xml"] = dibujo.ToString(),
            ["xl/drawings/_rels/drawing1.xml.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                                                      + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/image1.png\"/>"
                                                      + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/image2.emf\"/></Relationships>",
        };

        var ruta = Path.Combine(Salida, "libro-chico.xlsx");

        using (var fs = new FileStream(ruta, FileMode.Create, FileAccess.Write))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (nombre, xml) in partes)
            {
                using var s = zip.CreateEntry(nombre).Open();
                var b = new UTF8Encoding(false).GetBytes(xml);
                s.Write(b, 0, b.Length);
            }

            using (var s = zip.CreateEntry("xl/media/image1.png").Open())
            {
                var b = Convert.FromBase64String(Png1x1);
                s.Write(b, 0, b.Length);
            }

            using (var s = zip.CreateEntry("xl/media/image2.emf").Open())
            {
                s.Write(new byte[] { 1, 0, 0, 0, 88, 0, 0, 0 }, 0, 8);
            }
        }

        return ruta;
    }

    /// <summary>El SVG de un dibujo (como archivo) por su nombre.</summary>
    private static string SvgDe(DibujosDeUnaHoja d, string nombre) =>
        d.Figuras.FirstOrDefault(f => f.Dibujos.Any(x => x.Nombre == nombre))?.Svg(l => WebUtility.HtmlEncode(l.Guardado), documento: true) ?? string.Empty;

    private static void LibroChico()
    {
        var ruta = LibroDePrueba();
        var fmt = LibroConFormato.Abrir(ruta);
        var d = DibujosDeHoja.Leer(fmt, "Hoja1");
        var c = d.Conteo;
        Check("libro chico: 10 formas, salen 7 (un botón de macro, una oculta y una imagen EMF no)",
            c is { Hay: 10, Salen: 7, Botones: 1, Ocultas: 1, SinDibujar: 1 }, $"{c}");
        Check("el grupo con chOff/chExt pone a su hijo donde debe: (1010, 2020) del grupo es (58, 50) pt en la hoja, de 20 × 10",
            SvgDe(d, "Grupo").Contains("<path d=\"M58 50L78 50L78 60L58 60Z\" fill=\"#FF0000\"", StringComparison.Ordinal),
            Regex.Match(SvgDe(d, "Grupo"), "<path d=\"[^\"]*\"").Value);

        var cota = SvgDe(d, "Cota");
        Check("la punta del final (tailEnd) sale en el extremo derecho y apunta hacia afuera: pico en (100, 150), base 3.97 pt atrás",
            cota.Contains("<path d=\"M100 150L96.03 151.98L96.03 148.02Z\" fill=\"#000000\"/>", StringComparison.Ordinal), Regex.Match(cota, "<path d=\"M100[^\"]*\"").Value);
        Check("y la línea llega hasta dentro de la punta, no hasta su pico (96.63)", cota.Contains("<path d=\"M0 150L96.63 150\"", StringComparison.Ordinal),
            Regex.Match(cota, "<path d=\"M0 150[^\"]*\"").Value);
        Check("el guion «dash» de una línea de 1 pt da stroke-dasharray=\"4 3\" (múltiplos del grueso)", cota.Contains("stroke-dasharray=\"4 3\"", StringComparison.Ordinal));
        var eje = SvgDe(d, "Eje");
        Check("la punta del principio (headEnd) sale en el extremo izquierdo: pico en (0, 180)",
            eje.Contains("<path d=\"M0 180L3.97 178.02L3.97 181.98Z\"", StringComparison.Ordinal), Regex.Match(eje, "<path d=\"M0 180L3[^\"]*\"").Value);
        Check("«dashDot» de 0.5 pt se dibuja con un pixel (0.75 pt) y sus guiones de 3 2.25 0.75 2.25",
            eje.Contains("stroke-width=\"0.75\" stroke-dasharray=\"3 2.25 0.75 2.25\"", StringComparison.Ordinal));
        Check("un schemeClr accent1 con lumMod 75 % da 2F5597 (el «más oscuro 25 %» de Excel), en su absoluteAnchor (192, 30)",
            SvgDe(d, "Tema").Contains("<path d=\"M192 30L212 30L212 40L192 40Z\" fill=\"#2F5597\"", StringComparison.Ordinal));
        Check("y el resolvedor de colores da lo de Excel con los colores del tema de Office 2023: accent1 156082 con lumMod 75 % es 104862",
            ColoresDeOffice.Leer(XElement.Parse("<a:schemeClr xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" val=\"accent1\"><a:lumMod val=\"75000\"/></a:schemeClr>"),
                new[] { "FFFFFF", "000000", "E8E8E8", "0E2841", "156082", "E97132", "196B24", "0F9ED5", "A02B93", "4EA72E", "467886", "96607D" })?.Rgb == "104862");

        var imagen = SvgDe(d, "Imagen 1");
        Check("la imagen PNG va como data:image/png con su recorte: 25 % a la izquierda (la imagen mide 53.33 pt y empieza 13.33 pt antes)",
            imagen.Contains("data:image/png;base64,", StringComparison.Ordinal) && imagen.Contains("<clipPath id=", StringComparison.Ordinal)
            && imagen.Contains("<image x=\"274.67\" y=\"30\" width=\"53.33\" height=\"20\"", StringComparison.Ordinal), Regex.Match(imagen, "<image [^h]*").Value);
        Check("la imagen EMF no se dibuja y se avisa", d.Avisos.Any(a => a.Contains("EMF", StringComparison.Ordinal)), string.Join(" | ", d.Avisos));
        Check("el botón de macro y la forma oculta no salen", d.Dibujos.All(x => x.Nombre is not ("Boton" or "Oculta")));

        var ecuacion = SvgDe(d, "Ecuacion");
        Check("la ecuación de Office sale traducida (fracción con su raya, letras en cursiva) y no su formato lineal",
            ecuacion.Contains("border-bottom:0.07em solid currentColor", StringComparison.Ordinal) && ecuacion.Contains("font-style:italic\">a<", StringComparison.Ordinal)
            && !ecuacion.Contains("LINEAL", StringComparison.Ordinal));

        // El texto ligado: lo de la celda de ahora, con la app.
        var ligado = d.Dibujos.FirstOrDefault(x => x.Nombre == "Ligado")?.Ligados.FirstOrDefault();
        Check("el texto ligado lleva su celda (Hoja1!B1) y lo que guardó Excel («6»)", ligado is { Hoja: "Hoja1", Fila: 1, Columna: 2, Guardado: "6" }, $"{ligado}");
        var calc = LibroCalculo.Abrir(ruta);
        var app = AppDeHoja.Armar(calc, fmt, "Hoja1", "libro-chico.xlsx");
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        var antes = app.Dibujos.SelectMany(x => x.Textos).FirstOrDefault();
        calc.Escribir("Hoja1", 1, 1, "5", out _);
        var otra = AppDeHoja.Armar(calc, fmt, "Hoja1", "libro-chico.xlsx");
        var despues = otra.Dibujos.SelectMany(x => x.Textos).FirstOrDefault();
        var cambios = JsonDocument.Parse(GeneradorApp.Valores(otra, anteriores)).RootElement;
        var id = ligado is null ? "dl?" : DibujoApp.Id(ligado);
        Check("después de escribir A1 = 5 en el LibroCalculo, el texto ligado dice «15» (=A1*3) y Valores lo manda por su id",
            antes == "6" && despues == "15" && cambios.TryGetProperty(id, out var cv) && cv.GetProperty("t").GetString() == "15",
            $"{antes} → {despues} · {cambios}");
        Check("la firma no cambia con el texto ligado (cambian los valores, no lo que se ve)", app.Firma == otra.Firma && app.Firma.Contains("|dib:", StringComparison.Ordinal));
        var html = GeneradorApp.Html(otra, "CHICO", new[] { "Hoja1" }, oscuro: false);
        Check("la página lleva el texto ligado con su id dentro del SVG", html.Contains($"<span class=\"dl\" id=\"{id}\">15</span>", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ libros de la empresa

    private static void ImagenesYEcuaciones(string carpeta)
    {
        var sismo = Path.Combine(carpeta, "1. ANALISIS SISMICO DINAMICO.xlsm");

        if (!File.Exists(sismo))
        {
            Check("está el libro de sismo", false, sismo);
            return;
        }

        var fmt = LibroConFormato.Abrir(sismo);
        var er = DibujosDeHoja.Leer(fmt, "ESPECTRO (ER) MOC 2015");
        var svgEr = string.Concat(er.Figuras.Select(f => f.Svg(l => l.Guardado, documento: true)));
        var pngs = Regex.Matches(svgEr, "href=\"data:image/png;base64,").Count;
        Check($"las imágenes del espectro (ER) van como PNG con su MIME ({pngs}; la .wdp que acompaña a una no cuenta)", pngs == er.Conteo.Salen && pngs >= 9, $"{pngs} de {er.Conteo.Salen}");
        var irr = DibujosDeHoja.Leer(fmt, "CONDICIONES DE IRREGULARIDAD");
        var svgIrr = string.Concat(irr.Figuras.Select(f => f.Svg(l => l.Guardado, documento: true)));
        Check("y las 10 de CONDICIONES DE IRREGULARIDAD, cada una con su recorte cuando lo trae",
            Regex.Matches(svgIrr, "href=\"data:image/png;base64,").Count == 10 && Regex.Matches(svgIrr, "<clipPath").Count == 3,
            $"{Regex.Matches(svgIrr, "href=\"data:image/png").Count} · {Regex.Matches(svgIrr, "<clipPath").Count}");

        var mt = DibujosDeHoja.Leer(fmt, "MOMENTOS TORSIONANTES DINAMICO");
        var mo = mt.Figuras.SelectMany(f => f.Dibujos).FirstOrDefault(x => x.Nombre == "CuadroTexto 3");
        var svgMo = mo is null ? string.Empty : DibujosDeHoja.ParaLaVista(fmt, "MOMENTOS TORSIONANTES DINAMICO").Where(p => p.Dibujo.Nombre == "CuadroTexto 3")
            .Select(p => Encoding.UTF8.GetString(Convert.FromBase64String(p.Src[(p.Src.IndexOf(',') + 1)..]))).FirstOrDefault() ?? string.Empty;
        Check("la ecuación de Mo (MOMENTOS TORSIONANTES) sale de su OMML: la llave que crece con el arreglo de dos renglones, sus índices, y no el formato lineal",
            svgMo.Contains("M9 1Q4 1 4 10", StringComparison.Ordinal) && svgMo.Contains("flex-direction:column;align-items:flex-start", StringComparison.Ordinal)
            && svgMo.Contains("0.05", StringComparison.Ordinal) && !svgMo.Contains("█", StringComparison.Ordinal),
            svgMo.Length > 300 ? svgMo[..300] : svgMo);
        Check("y sus letras matemáticas de Unicode (𝑀, 𝑜, 𝑛) se escriben como letras normales en cursiva, para cualquier letra de la PC",
            mo?.Textos.Any(t => t.Contains("𝑀", StringComparison.Ordinal)) == true && svgMo.Contains("font-style:italic\">M</span>", StringComparison.Ordinal)
            && !svgMo.Contains("𝑀", StringComparison.Ordinal));
    }

    /// <summary>Un texto ligado de un libro de la empresa cambia al cambiar el dato del que sale.</summary>
    private static void TextoLigadoEnLibro(string carpeta)
    {
        var ruta = Path.Combine(carpeta, "ZAPATA_CORRIDA_NTC2023.xlsm");

        if (!File.Exists(ruta))
        {
            Check("está el libro de zapata corrida", false, ruta);
            return;
        }

        var calc = LibroCalculo.Abrir(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        var app = AppDeHoja.Armar(calc, fmt, "ZAPATA CENTRAL", "zapata.xlsm");
        var anchoB = app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().FirstOrDefault(r => r.Etiqueta.StartsWith("Ancho de la zapata", StringComparison.Ordinal));
        var ligados = app.Dibujos.SelectMany(d => d.Figura.Ligados.Zip(d.Textos)).ToList();
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);

        if (anchoB is null || anchoB.Valores.Count == 0 || ligados.Count == 0)
        {
            Check("ZAPATA CENTRAL trae el dato B y textos ligados en su croquis", false, $"{anchoB?.Etiqueta} · {ligados.Count}");
            return;
        }

        var dato = anchoB.Valores[0];
        calc.Escribir("ZAPATA CENTRAL", dato.Fila, dato.Columna, "2", out _);
        var otra = AppDeHoja.Armar(calc, fmt, "ZAPATA CENTRAL", "zapata.xlsm");
        var nuevos = otra.Dibujos.SelectMany(d => d.Figura.Ligados.Zip(d.Textos)).ToList();
        var cambiaron = ligados.Zip(nuevos).Where(x => x.First.Second != x.Second.Second).ToList();
        var cambios = JsonDocument.Parse(GeneradorApp.Valores(otra, anteriores)).RootElement;
        var zapata = cambiaron.Select(x => x.Second.Second).FirstOrDefault(t => t.StartsWith("Zapata central B", StringComparison.Ordinal)) ?? string.Empty;
        Check("ZAPATA CENTRAL: con B = 2 m, los textos ligados del croquis cambian (la leyenda dice «Zapata central B = 2.00 m…») y van en Valores",
            zapata.StartsWith("Zapata central B = 2.00 m", StringComparison.Ordinal)
            && cambiaron.All(x => cambios.TryGetProperty(DibujoApp.Id(x.Second.First), out var v) && v.GetProperty("t").GetString() == x.Second.Second),
            $"{cambiaron.Count} cambiaron: " + string.Join(" | ", cambiaron.Select(x => x.Second.Second)));
        Check("y la firma de la app no cambia (la página no se vuelve a escribir)", app.Firma == otra.Firma);
    }

    // ------------------------------------------------------------------ en la app

    private static void EnLaApp(string carpeta)
    {
        var casos = new[]
        {
            ("ZAPATA_CORRIDA_NTC2023.xlsm", "ZAPATA CENTRAL"),
            ("LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", "L. ENTREPISO (TABLERO 1 PB)"),
            ("LOSA DE ESCALERA NTC2023.xlsx", "ESCALERA RAMPA"),
            ("LOSA DE CIMENTACION NTC2023.xlsm", "CALCULO"),
            ("Conexiones de Acero.xlsm", "UNION VIGA-COLUMNA"),
            ("6. Cadenas y Castillos.xlsm", "Cadenas y Castillos"),
            ("1. ANALISIS SISMICO DINAMICO.xlsm", "MOMENTOS TORSIONANTES DINAMICO"),
        };
        var malos = new List<string>();
        var medidas = new List<string>();

        foreach (var (libro, hoja) in casos)
        {
            var ruta = Path.Combine(carpeta, libro);

            if (!File.Exists(ruta))
            {
                malos.Add(libro + ": no está");
                continue;
            }

            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var botones = BotonesMacro.Leer(ruta).GetValueOrDefault(hoja);
            DibujosDeHoja.Olvidar();
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var app = AppDeHoja.Armar(calc, fmt, hoja, libro, botones);
            var primera = reloj.Elapsed.TotalMilliseconds;
            reloj.Restart();
            var otra = AppDeHoja.Armar(calc, fmt, hoja, libro, botones);
            var segunda = reloj.Elapsed.TotalMilliseconds;
            var html = GeneradorApp.Html(app, libro, new[] { hoja }, oscuro: false);
            var oscuro = GeneradorApp.Html(app, libro, new[] { hoja }, oscuro: true);
            var dibujos = app.Dibujos.ToList();
            // Sin las imagenes de la norma que no salen en la app (ImagenesDeLaApp: la diapositiva de MOMENTOS TORSIONANTES).
            var figuras = DibujosDeHoja.Leer(fmt, hoja).Figuras.Count(f => !f.SoloMarcas && !f.Dibujos.All(d => ImagenesDeLaApp.NoSale(libro, hoja, d.Nombre)));
            medidas.Add($"{hoja}: {dibujos.Count} figuras · app {primera:0} ms la primera vez, {segunda:0} ms con lo guardado · página {Encoding.UTF8.GetByteCount(html) / 1024} KB");

            if (dibujos.Count == 0 || dibujos.Count != figuras)
            {
                malos.Add($"{hoja}: {dibujos.Count} figuras en la app de {figuras}");
            }

            // Cada figura en el apartado de su renglon: el ultimo de su panel que empieza en su renglon o antes.
            foreach (var b in app.Bloques)
            {
                foreach (var d in b.Partes.OfType<DibujoApp>())
                {
                    var f1 = d.Figura.Celdas.Fila1;
                    var esperado = app.Bloques.LastOrDefault(x => x.Panel == b.Panel && x.Fila <= f1) ?? app.Bloques[0];

                    if (!ReferenceEquals(esperado, b))
                    {
                        malos.Add($"{hoja}: la figura del renglón {f1} quedó en «{b.Titulo}» (renglón {b.Fila}) y no en «{esperado.Titulo}» ({esperado.Fila})");
                    }
                }
            }

            if (Regex.Matches(html, "<div class=\"dibujo\" id=\"d\\d+\"><svg xmlns=\"http://www.w3.org/2000/svg\"").Count != dibujos.Count)
            {
                malos.Add($"{hoja}: la página no lleva el SVG de cada figura");
            }

            if (!oscuro.Contains(".dibujo{width:fit-content;max-width:100%;margin:8px 0 12px 0;padding:6px;background:#ffffff;border:1px solid #343b45;", StringComparison.Ordinal))
            {
                malos.Add($"{hoja}: en oscuro el papel del dibujo no es blanco con el borde del tema");
            }

            if (app.Firma != otra.Firma || !ReferenceEquals(dibujos.FirstOrDefault()?.Figura, otra.Dibujos.FirstOrDefault()?.Figura))
            {
                malos.Add($"{hoja}: la segunda vez el dibujo no sale de lo guardado");
            }
        }

        foreach (var m in medidas)
        {
            Console.WriteLine("        " + m);
        }

        Check("en la app, cada figura queda en el apartado de su renglón, la página lleva su SVG, en oscuro el papel sigue blanco, y la segunda vez sale de lo guardado",
            malos.Count == 0, string.Join(" | ", malos.Take(6)));

        // Las hojas sin dibujos quedan como antes: nada nuevo en la firma, en la pagina ni en los valores.
        var sinDibujos = new List<string>();
        var revisadas = 0;

        foreach (var ruta in Libros(carpeta).Where(r => Path.GetFileName(r) is "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm" or "2. ANALISIS DE CARGAS.xlsm" or "Rev. Muros.Mampo.xlsm"
                                                         or "ZAPATA AISLADA - NTC 2023.xlsx" or "MODOS DE VIBRACION.xlsm"))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var botones = BotonesMacro.Leer(ruta);

            foreach (var h in fmt.Hojas.Where(h => !h.Oculta).Take(8))
            {
                var app = AppDeHoja.Armar(calc, fmt, h.Nombre, Path.GetFileName(ruta), botones.GetValueOrDefault(h.Nombre));
                var html = GeneradorApp.Html(app, "x", new[] { h.Nombre }, oscuro: true);
                revisadas++;

                if (app.Dibujos.Any() || app.Firma.Contains("|dib:", StringComparison.Ordinal) || html.Contains("class=\"dibujo\"", StringComparison.Ordinal)
                    || html.Contains(".dibujo{", StringComparison.Ordinal) || html.Contains("class=\"dl\"", StringComparison.Ordinal)
                    || GeneradorApp.Valores(app).Contains("\"dl", StringComparison.Ordinal))
                {
                    sinDibujos.Add($"{Path.GetFileName(ruta)} / {h.Nombre}");
                }
            }
        }

        Check($"las hojas sin dibujos quedan como antes: ni la firma, ni la página, ni los valores traen nada de los dibujos ({revisadas} hojas)",
            sinDibujos.Count == 0 && revisadas > 10, string.Join(" | ", sinDibujos.Take(5)));
    }

    // ------------------------------------------------------------------ la vista como hoja

    /// <summary>
    /// Lo que usa la vista como hoja sin Excel (MainWindow.Hojas.cs): cada ancla con su SVG en un
    /// data: y su caja en celdas, en el mismo lugar donde la pone la tabla de la vista.
    /// </summary>
    private static void LaVistaComoHoja(string carpeta)
    {
        var ruta = Path.Combine(carpeta, "ZAPATA_CORRIDA_NTC2023.xlsm");

        if (!File.Exists(ruta))
        {
            return;
        }

        var fmt = LibroConFormato.Abrir(ruta);
        var hoja = fmt.Hoja("ZAPATA CENTRAL")!;
        var propios = DibujosDeHoja.ParaLaVista(fmt, hoja.Nombre);
        var dibujos = DibujosDeHoja.Leer(fmt, hoja.Nombre).Dibujos;
        var deExcel = ImagenesDeHoja.Leer(ruta).GetValueOrDefault(hoja.Nombre) ?? new List<ImagenDeHoja>();
        var rango = TablaDeHoja.RangoDeVista(fmt, hoja, null, propios.Select(p => p.Dibujo));
        var tabla = rango is { } rg ? TablaDeHoja.Extraer(fmt, hoja, rg) : null;
        var malos = new List<string>();

        foreach (var ((caja, src), d) in propios.Zip(dibujos))
        {
            if (!src.StartsWith("data:image/svg+xml;base64,", StringComparison.Ordinal))
            {
                malos.Add(d.Nombre + ": sin data:image/svg+xml");
                continue;
            }

            var svg = Encoding.UTF8.GetString(Convert.FromBase64String(src[(src.IndexOf(',') + 1)..]));

            try
            {
                XDocument.Parse(svg);
            }
            catch (System.Xml.XmlException ex)
            {
                malos.Add(d.Nombre + ": " + ex.Message);
            }

            // En la vista, la caja empieza donde empieza el ancla de Excel (la misma esquina que usa
            // ImagenesDeHoja), menos lo que se sale lo dibujado y un punto, y mide lo dibujado.
            var esperada = d.Tinta.Union(d.Caja).Crecer(1);
            var ancla = deExcel.FirstOrDefault(x => x.Nombre == d.Nombre);
            var (x0, y0) = tabla is null || ancla is null ? (double.NaN, double.NaN) : (tabla.X(ancla.Columna1, ancla.DesplX1), tabla.Y(ancla.Fila1, ancla.DesplY1));
            var (x1, y1) = tabla is null ? (double.NaN, double.NaN) : (tabla.X(caja.Columna1, caja.DesplX1), tabla.Y(caja.Fila1, caja.DesplY1));
            var (x2, y2) = tabla is null ? (double.NaN, double.NaN) : (tabla.X(caja.Columna2, caja.DesplX2), tabla.Y(caja.Fila2, caja.DesplY2));

            if (!(Math.Abs(x1 - (x0 + esperada.X - d.Caja.X)) < 0.5 && Math.Abs(y1 - (y0 + esperada.Y - d.Caja.Y)) < 0.5
                  && Math.Abs(x2 - x1 - esperada.Ancho) < 0.5 && Math.Abs(y2 - y1 - esperada.Alto) < 0.5))
            {
                malos.Add($"{d.Nombre}: la caja en la vista es ({x1:0.##}, {y1:0.##})–({x2:0.##}, {y2:0.##}) y el ancla de Excel empieza en ({x0:0.##}, {y0:0.##}); "
                          + $"lo dibujado mide {esperada.Ancho:0.##} × {esperada.Alto:0.##}");
            }
        }

        Check($"vista como hoja: cada ancla del croquis de ZAPATA CENTRAL va como data:image/svg+xml válido, en su lugar de la hoja ({propios.Count} anclas)",
            propios.Count == dibujos.Count && propios.Count == 2 && malos.Count == 0 && rango is { Columna2: > 10 }, string.Join(" | ", malos));
    }

    // ------------------------------------------------------------------ el script de la pagina

    /// <summary>node, si esta (la variable NODE o el PATH).</summary>
    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var nombre in new[] { "node", "node.exe" })
            {
                if (File.Exists(Path.Combine(d, nombre)))
                {
                    return Path.Combine(d, nombre);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// El script de la pagina con node: cadlink() con los valores nuevos pone el texto de ahora en
    /// cada texto ligado de los dibujos (dentro del SVG) y lo hace parpadear, como a una celda.
    /// </summary>
    private static void ElScript(string carpeta, string arnes)
    {
        var ruta = Path.Combine(carpeta, "ZAPATA_CORRIDA_NTC2023.xlsm");

        if (Node() is not { } node || !File.Exists(arnes) || !File.Exists(ruta))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var calc = LibroCalculo.Abrir(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        var app = AppDeHoja.Armar(calc, fmt, "ZAPATA CENTRAL", "zapata.xlsm");
        var html = GeneradorApp.Html(app, "ZAPATA", new[] { "ZAPATA CENTRAL" }, oscuro: true);
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        var dato = app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().First(r => r.Etiqueta.StartsWith("Ancho de la zapata", StringComparison.Ordinal)).Valores[0];
        calc.Escribir("ZAPATA CENTRAL", dato.Fila, dato.Columna, "2", out _);
        var otra = AppDeHoja.Armar(calc, fmt, "ZAPATA CENTRAL", "zapata.xlsm");
        var valores = GeneradorApp.Valores(otra, anteriores);
        var dir = Path.Combine(Salida, "script");
        Directory.CreateDirectory(dir);
        var (pagina, json) = (Path.Combine(dir, "pagina.html"), Path.Combine(dir, "valores.json"));
        File.WriteAllText(pagina, html, new UTF8Encoding(false));
        File.WriteAllText(json, valores, new UTF8Encoding(false));
        var psi = new System.Diagnostics.ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var a in new[] { arnes, "--ligados", pagina, json })
        {
            psi.ArgumentList.Add(a);
        }

        using var p = System.Diagnostics.Process.Start(psi)!;
        var salida = p.StandardOutput.ReadToEnd();
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit(60000);

        JsonElement r;

        try
        {
            r = JsonDocument.Parse(salida).RootElement;
        }
        catch (JsonException)
        {
            Check("node: el script de la página con dibujos carga", false, error.Length > 0 ? error : salida);
            return;
        }

        var esperados = JsonDocument.Parse(valores).RootElement.EnumerateObject().Where(x => x.Name.StartsWith("dl", StringComparison.Ordinal))
            .ToDictionary(x => x.Name, x => x.Value.GetProperty("t").GetString());
        var despues = r.GetProperty("despues").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString());
        Check("node: la página con dibujos carga sin errores y sus textos ligados están en el SVG",
            r.GetProperty("errores").GetArrayLength() == 0 && despues.Count == app.Dibujos.Sum(d => d.Figura.Ligados.Count) && despues.Count > 0,
            r.GetProperty("errores").ToString() + " · " + despues.Count);
        Check($"node: cadlink() pone en cada texto ligado el texto nuevo ({esperados.Count} cambiaron con B = 2 m) y los hace parpadear como a una celda",
            esperados.Count > 0 && esperados.All(kv => despues.GetValueOrDefault(kv.Key) == kv.Value)
            && r.GetProperty("parpadean").GetArrayLength() == esperados.Count && r.GetProperty("yaNoParpadean").GetBoolean()
            && r.GetProperty("enviados").GetInt32() == 0,
            r.ToString().Length > 400 ? r.ToString()[..400] : r.ToString());
    }
}
