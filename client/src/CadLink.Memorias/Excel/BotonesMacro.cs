using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LOS BOTONES DE MACRO DE UN LIBRO
//
//  Los libros de la empresa traen dos clases de boton, y los dos se leen aqui:
//    - botones de formulario (Insertar > Controles de formulario > Boton): viven en el dibujo
//      VML de la hoja (xl/drawings/vmlDrawingN.vml), con su macro en <x:FmlaMacro> y su lugar en
//      <x:Anchor> (columna, desplazamiento en pixeles, renglon, desplazamiento... desde 0);
//    - formas con «Asignar macro»: viven en el dibujo de la hoja (xl/drawings/drawingN.xml),
//      con el atributo macro="[0]!Nombre" y su lugar en <xdr:from>/<xdr:to> (EMU).
//  La pestaña «Hojas de cálculo» los dibuja donde estan, y al pulsarlos CadLink corre la macro
//  en Excel (ExcelMotor.EjecutarMacro).
//  A los del libro se suman los botones de CadLink que le tocan (Macros/MacrosDeCadLink), que no
//  estan en el archivo: su macro es de un modulo que CadLink agrega en memoria.
// ============================================================================

/// <summary>Un boton de macro de una hoja. Filas y columnas desde 1; desplazamientos en puntos.</summary>
public sealed record BotonMacro(
    string Texto,
    string Macro,
    int Columna1, double DesplX1, int Fila1, double DesplY1,
    int Columna2, double DesplX2, int Fila2, double DesplY2,
    string? Relleno, string? ColorTexto)
{
    /// <summary>El nombre de la macro sin el «[0]!» del libro.</summary>
    public string Nombre => Macro.Contains('!') ? Macro[(Macro.LastIndexOf('!') + 1)..] : Macro;
}

public static class BotonesMacro
{
    private const string Rels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Los botones de cada hoja (por nombre de hoja). Un libro sin botones da un diccionario vacio.</summary>
    public static Dictionary<string, List<BotonMacro>> Leer(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Leer(fs);
    }

    public static Dictionary<string, List<BotonMacro>> Leer(Stream flujo)
    {
        var res = new Dictionary<string, List<BotonMacro>>(StringComparer.Ordinal);

        try
        {
            using var zip = new ZipArchive(flujo, ZipArchiveMode.Read, leaveOpen: true);

            XDocument? Xml(string parte)
            {
                var e = zip.GetEntry(parte);

                if (e is null)
                {
                    return null;
                }

                using var s = e.Open();

                try
                {
                    return XDocument.Load(s);
                }
                catch (System.Xml.XmlException)
                {
                    return null;
                }
            }

            var wb = Xml("xl/workbook.xml");
            var wbRels = Xml("xl/_rels/workbook.xml.rels");

            if (wb?.Root is null || wbRels?.Root is null)
            {
                return res;
            }

            XNamespace m = wb.Root.Name.Namespace;
            XNamespace r = R;
            XNamespace pr = Rels;

            foreach (var h in wb.Root.Descendants(m + "sheet"))
            {
                var nombre = (string?)h.Attribute("name") ?? string.Empty;
                var id = (string?)h.Attribute(r + "id");
                var destino = wbRels.Root.Elements(pr + "Relationship").FirstOrDefault(x => (string?)x.Attribute("Id") == id)?.Attribute("Target")?.Value;

                if (destino is null)
                {
                    continue;
                }

                var hoja = Resolver("xl/workbook.xml", destino);
                var rels = Xml(RelsDe(hoja));

                if (rels?.Root is null)
                {
                    continue;
                }

                var lista = new List<BotonMacro>();

                foreach (var rel in rels.Root.Elements(pr + "Relationship"))
                {
                    var tipo = (string?)rel.Attribute("Type") ?? string.Empty;
                    var t = (string?)rel.Attribute("Target");

                    if (t is null || (string?)rel.Attribute("TargetMode") == "External")
                    {
                        continue;
                    }

                    var parte = Resolver(hoja, t);

                    if (tipo.EndsWith("/vmlDrawing", StringComparison.Ordinal))
                    {
                        lista.AddRange(DeVml(zip, parte));
                    }
                    else if (tipo.EndsWith("/drawing", StringComparison.Ordinal) && Xml(parte) is { } dib)
                    {
                        lista.AddRange(DeDibujo(dib));
                    }
                }

                if (lista.Count > 0)
                {
                    res[nombre] = lista;
                }
            }

            BotonesDeCadLink(zip, wb, m, res);
        }
        catch (InvalidDataException)
        {
        }

        return res;
    }

    /// <summary>
    /// Los botones de CadLink de este libro, si los tiene (Macros/MacrosDeCadLink: los de la hoja ETABS
    /// de TRABES y de MUROS DE CONCRETO ARMADO, y los de SAP2000 de la hoja MODOS de MODOS DE
    /// VIBRACION), junto a los del libro. No estan en el archivo: salen en la app de la hoja y en la
    /// vista como hoja como los demas, y al pulsarlos CadLink corre su modulo, que agrega en memoria.
    /// Solo se lee el proyecto de VBA (en un .xlsx, sus hojas y nombres) si el libro tiene las hojas de
    /// uno de esos libros: en los demas, leer sus botones cuesta lo mismo que antes.
    /// </summary>
    private static void BotonesDeCadLink(ZipArchive zip, XDocument wb, XNamespace m, Dictionary<string, List<BotonMacro>> res)
    {
        var hojas = wb.Root!.Descendants(m + "sheet").Select(h => ((string?)h.Attribute("name") ?? string.Empty).Trim()).ToList();
        var conBotones = Macros.MacrosDeCadLink.HojasConBotones
            .Where(h => hojas.Contains(h.Hoja, StringComparer.OrdinalIgnoreCase) && hojas.Contains(h.Otra, StringComparer.OrdinalIgnoreCase))
            .Select(h => h.Hoja)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (conBotones.Count == 0)
        {
            return;
        }

        Macros.FuentesDelLibro fuentes;

        try
        {
            fuentes = Macros.ProyectoVba.Leer(zip);
        }
        catch (InvalidDataException)
        {
            // Un proyecto de VBA que no se entiende: los botones del libro se quedan, los de CadLink no van.
            return;
        }

        foreach (var hoja in conBotones)
        {
            var nombre = hojas.First(h => string.Equals(h, hoja, StringComparison.OrdinalIgnoreCase));
            var clave = res.Keys.FirstOrDefault(k => string.Equals(k.Trim(), nombre, StringComparison.OrdinalIgnoreCase)) ?? nombre;
            res.TryGetValue(clave, out var ya);
            var nuevos = Macros.MacrosDeCadLink.Botones(fuentes, hoja, ya);

            if (nuevos.Count > 0)
            {
                res[clave] = (ya ?? new List<BotonMacro>()).Concat(nuevos).ToList();
            }
        }
    }

    // ---------------------------------------------------------------- formas con macro

    private static IEnumerable<BotonMacro> DeDibujo(XDocument d)
    {
        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";

        foreach (var anc in d.Root!.Elements().Where(e => e.Name == xdr + "twoCellAnchor" || e.Name == xdr + "oneCellAnchor"))
        {
            var forma = anc.Descendants().FirstOrDefault(e => (e.Name == xdr + "sp" || e.Name == xdr + "pic" || e.Name == xdr + "grpSp")
                                                             && ((string?)e.Attribute("macro"))?.Length > 0);

            if (forma is null)
            {
                continue;
            }

            var (c1, x1, f1, y1) = Punto(anc.Element(xdr + "from"), xdr);
            int c2, f2;
            double x2, y2;

            if (anc.Element(xdr + "to") is { } to)
            {
                (c2, x2, f2, y2) = Punto(to, xdr);
            }
            else
            {
                // oneCellAnchor: el tamaño viene en <xdr:ext>; se pone todo en la misma celda.
                var ext = anc.Element(xdr + "ext");
                (c2, x2, f2, y2) = (c1, x1 + Emu(ext?.Attribute("cx")), f1, y1 + Emu(ext?.Attribute("cy")));
            }

            var texto = string.Join(" ", forma.Descendants(a + "p")
                .Select(p => string.Concat(p.Descendants(a + "t").Select(t => t.Value)).Trim())
                .Where(t => t.Length > 0));

            var spPr = forma.Descendants(xdr + "spPr").FirstOrDefault();
            var relleno = (string?)spPr?.Element(a + "solidFill")?.Element(a + "srgbClr")?.Attribute("val");
            var colorTexto = (string?)forma.Descendants(a + "rPr").FirstOrDefault()?.Element(a + "solidFill")?.Element(a + "srgbClr")?.Attribute("val");

            yield return new BotonMacro(texto, (string)forma.Attribute("macro")!, c1, x1, f1, y1, c2, x2, f2, y2, relleno, colorTexto);
        }
    }

    private static (int Col, double X, int Fila, double Y) Punto(XElement? e, XNamespace xdr)
    {
        int Ent(string n) => int.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        double Pt(string n) => double.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;
        return (Ent("col") + 1, Pt("colOff"), Ent("row") + 1, Pt("rowOff"));
    }

    private static double Emu(XAttribute? a) =>
        double.TryParse((string?)a, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;

    // ---------------------------------------------------------------- botones de formulario

    private static IEnumerable<BotonMacro> DeVml(ZipArchive zip, string parte)
    {
        var e = zip.GetEntry(parte);

        if (e is null)
        {
            yield break;
        }

        // El VML de Excel no siempre es XML bien formado (trae <br> sueltos): se lee con
        // expresiones, como lo leen los demas programas.
        string texto;

        using (var s = new StreamReader(e.Open()))
        {
            texto = s.ReadToEnd();
        }

        foreach (System.Text.RegularExpressions.Match sh in System.Text.RegularExpressions.Regex.Matches(texto, @"<v:shape\b.*?</v:shape>",
                     System.Text.RegularExpressions.RegexOptions.Singleline))
        {
            var x = sh.Value;
            var macro = System.Text.RegularExpressions.Regex.Match(x, @"<x:FmlaMacro>([^<]*)</x:FmlaMacro>").Groups[1].Value.Trim();
            var ancla = System.Text.RegularExpressions.Regex.Match(x, @"<x:Anchor>([^<]*)</x:Anchor>").Groups[1].Value;

            if (macro.Length == 0 || ancla.Length == 0)
            {
                continue;
            }

            var n = ancla.Split(',').Select(v => int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var k) ? k : 0).ToArray();

            if (n.Length < 8)
            {
                continue;
            }

            var caja = System.Text.RegularExpressions.Regex.Match(x, @"<v:textbox\b.*?</v:textbox>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;
            caja = System.Text.RegularExpressions.Regex.Replace(caja, @"<br\s*/?>", " ");
            var leyenda = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(caja, "<[^>]+>", " "));
            leyenda = System.Text.RegularExpressions.Regex.Replace(leyenda, @"\s+", " ").Trim();

            // Los desplazamientos del ancla VML vienen en pixeles (96 ppp): 0.75 pt cada uno.
            yield return new BotonMacro(leyenda, macro,
                n[0] + 1, n[1] * 0.75, n[2] + 1, n[3] * 0.75,
                n[4] + 1, n[5] * 0.75, n[6] + 1, n[7] * 0.75, null, null);
        }
    }

    // ---------------------------------------------------------------- rutas

    private static string RelsDe(string parte)
    {
        var i = parte.LastIndexOf('/');
        return $"{parte[..i]}/_rels/{parte[(i + 1)..]}.rels";
    }

    private static string Resolver(string origen, string destino)
    {
        if (destino.StartsWith('/'))
        {
            return destino.TrimStart('/');
        }

        var pila = origen.Split('/').SkipLast(1).ToList();

        foreach (var p in destino.Split('/'))
        {
            if (p == "..")
            {
                if (pila.Count > 0)
                {
                    pila.RemoveAt(pila.Count - 1);
                }
            }
            else if (p.Length > 0 && p != ".")
            {
                pila.Add(p);
            }
        }

        return string.Join("/", pila);
    }
}
