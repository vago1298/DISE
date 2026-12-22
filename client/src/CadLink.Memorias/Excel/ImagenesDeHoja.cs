using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LAS IMAGENES Y DIBUJOS DE UNA HOJA (PARA VERLA COMO EN EXCEL)
//
//  La vista de la hoja en CadLink es una tabla HTML con las celdas; los dibujos de Excel
//  (imagenes pegadas, cuadros de texto con formulas de Office, croquis hechos con formas) no
//  son celdas, y sin esto no se veian. Aqui se leen del dibujo de la hoja
//  (xl/drawings/drawingN.xml) con su lugar (<xdr:from>/<xdr:to> o <xdr:ext>):
//    - una IMAGEN (<xdr:pic>) trae su archivo (xl/media/...): se muestra tal cual, sin Excel;
//    - una FORMA, un cuadro de texto o un grupo no traen imagen: la dibuja Excel
//      (ExcelMotor.ImagenesDeFormas, por su nombre). Sin Excel no se ven.
//  Los botones de macro (formas con «Asignar macro») no van aqui: son BotonesMacro.
// ============================================================================

/// <summary>
/// Un dibujo de una hoja. Filas y columnas desde 1; desplazamientos en puntos. «Contenido» y
/// «Tipo» (MIME) solo en las imagenes; las formas las dibuja Excel por su «Nombre».
/// </summary>
public sealed record ImagenDeHoja(
    string Nombre,
    int Columna1, double DesplX1, int Fila1, double DesplY1,
    int Columna2, double DesplX2, int Fila2, double DesplY2,
    byte[]? Contenido, string? Tipo)
{
    /// <summary>Es una forma (cuadro de texto, grupo...) que tiene que dibujar Excel.</summary>
    public bool EsForma => Contenido is null;
}

public static class ImagenesDeHoja
{
    private const string Rels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    /// <summary>Los dibujos de cada hoja (por nombre de hoja). Un libro sin dibujos da un diccionario vacio.</summary>
    public static Dictionary<string, List<ImagenDeHoja>> Leer(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Leer(fs);
    }

    public static Dictionary<string, List<ImagenDeHoja>> Leer(Stream flujo)
    {
        var res = new Dictionary<string, List<ImagenDeHoja>>(StringComparer.Ordinal);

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

                var lista = new List<ImagenDeHoja>();

                foreach (var rel in rels.Root.Elements(pr + "Relationship"))
                {
                    var t = (string?)rel.Attribute("Target");

                    if (t is null || (string?)rel.Attribute("TargetMode") == "External"
                        || !((string?)rel.Attribute("Type") ?? string.Empty).EndsWith("/drawing", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var parte = Resolver(hoja, t);

                    if (Xml(parte) is { } dib)
                    {
                        lista.AddRange(DeDibujo(zip, parte, dib, Xml(RelsDe(parte))));
                    }
                }

                if (lista.Count > 0)
                {
                    res[nombre] = lista;
                }
            }
        }
        catch (InvalidDataException)
        {
        }

        return res;
    }

    private static IEnumerable<ImagenDeHoja> DeDibujo(ZipArchive zip, string parte, XDocument d, XDocument? rels)
    {
        XNamespace xdr = Xdr;
        XNamespace a = A;
        XNamespace r = R;
        XNamespace pr = Rels;

        foreach (var anc in d.Root!.Elements().Where(e => e.Name == xdr + "twoCellAnchor" || e.Name == xdr + "oneCellAnchor"))
        {
            // La primera forma del ancla (un grupo cuenta como una sola, con todo lo de adentro).
            var forma = anc.Elements().FirstOrDefault(e => e.Name == xdr + "sp" || e.Name == xdr + "pic" || e.Name == xdr + "grpSp"
                                                          || e.Name == xdr + "cxnSp" || e.Name == xdr + "graphicFrame")
                        ?? anc.Descendants().FirstOrDefault(e => e.Name == xdr + "sp" || e.Name == xdr + "pic" || e.Name == xdr + "grpSp");

            // Los botones de macro se dibujan aparte, como botones; los ocultos, no.
            if (forma is null || ((string?)forma.Attribute("macro"))?.Length > 0
                || forma.Descendants(xdr + "cNvPr").FirstOrDefault() is { } nv0 && ((string?)nv0.Attribute("hidden") is "1" or "true"))
            {
                continue;
            }

            var nombre = (string?)forma.Descendants(xdr + "cNvPr").FirstOrDefault()?.Attribute("name") ?? string.Empty;
            var (c1, x1, f1, y1) = Punto(anc.Element(xdr + "from"));
            int c2, f2;
            double x2, y2;

            if (anc.Element(xdr + "to") is { } to)
            {
                (c2, x2, f2, y2) = Punto(to);
            }
            else
            {
                var ext = anc.Element(xdr + "ext");
                (c2, x2, f2, y2) = (c1, x1 + Emu(ext?.Attribute("cx")), f1, y1 + Emu(ext?.Attribute("cy")));
            }

            byte[]? contenido = null;
            string? tipo = null;

            // Una imagen sola: su archivo, tal cual.
            if (forma.Name == xdr + "pic" && forma.Descendants(a + "blip").FirstOrDefault()?.Attribute(r + "embed")?.Value is { } rid
                && rels?.Root?.Elements(pr + "Relationship").FirstOrDefault(x => (string?)x.Attribute("Id") == rid)?.Attribute("Target")?.Value is { } media)
            {
                var ruta = Resolver(parte, media);
                tipo = Path.GetExtension(ruta).ToLowerInvariant() switch
                {
                    ".png" => "image/png",
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".gif" => "image/gif",
                    ".bmp" => "image/bmp",
                    ".svg" => "image/svg+xml",
                    _ => null, // .emf/.wmf: el navegador no los muestra; los dibuja Excel.
                };

                if (tipo is not null && zip.GetEntry(ruta) is { } e)
                {
                    using var s = e.Open();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    contenido = ms.ToArray();
                }
                else
                {
                    tipo = null;
                }
            }

            yield return new ImagenDeHoja(nombre, c1, x1, f1, y1, c2, x2, f2, y2, contenido, tipo);
        }
    }

    private static (int Col, double X, int Fila, double Y) Punto(XElement? e)
    {
        XNamespace xdr = Xdr;
        int Ent(string n) => int.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        double Pt(string n) => double.TryParse(e?.Element(xdr + n)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;
        return (Ent("col") + 1, Pt("colOff"), Ent("row") + 1, Pt("rowOff"));
    }

    private static double Emu(XAttribute? a) =>
        double.TryParse((string?)a, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v / 12700.0 : 0;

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
