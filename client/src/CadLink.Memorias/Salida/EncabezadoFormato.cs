using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL ENCABEZADO Y EL PIE DE LA MEMORIA, PARA LA VISTA PREVIA
//
//  En el Word, el encabezado y el pie son los del formato de la empresa tal cual (el logo GP,
//  «REALIZA: GRUPO INTEGRAL DE PROYECTOS Y CONSTRUCCIONES», la direccion, el teléfono y la
//  cedula). La vista previa es HTML y no puede pintar un encabezado de Word, asi que aqui se
//  leen sus textos y su logo del mismo formato y se acomodan igual: logo a la izquierda con el
//  nombre debajo, la empresa y la direccion a la derecha, una linea; y abajo una linea con el
//  telefono a la izquierda y la cedula a la derecha.
//
//  Se lee del formato, no se escribe aqui: si la empresa cambia su encabezado en el formato,
//  la vista previa lo sigue sola.
// ============================================================================

/// <summary>Un renglon del encabezado o del pie, con su formato.</summary>
public sealed record LineaEncabezado(string Texto, double TamanoPt, bool Negrita, string Color);

public sealed class EncabezadoFormato
{
    /// <summary>El logo como «data:image/png;base64,...», o null.</summary>
    public string? Logo { get; private set; }

    /// <summary>Debajo del logo (nombre y profesion).</summary>
    public List<LineaEncabezado> Izquierda { get; } = new();

    /// <summary>A la derecha (quien realiza, la empresa y su direccion).</summary>
    public List<LineaEncabezado> Derecha { get; } = new();

    /// <summary>Hay un renglon «PROYECTO: ...» (el campo REF NOM) debajo de la linea en las hojas del cuerpo.</summary>
    public LineaEncabezado? Proyecto { get; private set; }

    public LineaEncabezado? PieIzquierda { get; private set; }

    public LineaEncabezado? PieDerecha { get; private set; }

    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Gris = "000000";

    private static readonly Regex Huecos = new(@"\s{3,}", RegexOptions.CultureInvariant);

    /// <summary>
    /// El encabezado y el pie de un apartado del formato: 0 = portada, 1 = indice, 2 = cuerpo.
    /// Null si el formato no trae encabezado.
    /// </summary>
    public static EncabezadoFormato? Leer(Stream docx, int apartado)
    {
        try
        {
            using var zip = new ZipArchive(docx, ZipArchiveMode.Read, leaveOpen: true);

            XDocument? Xml(string nombre)
            {
                var e = zip.GetEntry(nombre);

                if (e is null)
                {
                    return null;
                }

                using var s = e.Open();
                return XDocument.Load(s);
            }

            XNamespace w = W;
            XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            var doc = Xml("word/document.xml");
            var rels = Xml("word/_rels/document.xml.rels");

            if (doc is null || rels is null)
            {
                return null;
            }

            var secciones = doc.Descendants(w + "sectPr").Where(s => s.Parent?.Name.LocalName != "sectPrChange").ToList();

            if (secciones.Count == 0)
            {
                return null;
            }

            var sect = secciones.Count >= 3
                ? apartado switch { 0 => secciones[0], 1 => secciones[1], _ => secciones[^1] }
                : secciones[Math.Min(apartado, secciones.Count - 1)];

            string? Destino(string tipo)
            {
                var id = (string?)sect.Elements(w + tipo + "Reference").FirstOrDefault(e => (string?)e.Attribute(w + "type") == "default")?.Attribute(r + "id");
                var t = id is null ? null : (string?)rels.Root!.Elements().FirstOrDefault(e => (string?)e.Attribute("Id") == id)?.Attribute("Target");
                return t is null ? null : "word/" + t.TrimStart('/');
            }

            var res = new EncabezadoFormato();

            if (Destino("header") is { } enc && Xml(enc) is { } xEnc)
            {
                foreach (var (texto, jc, linea) in Parrafos(xEnc))
                {
                    if (texto.StartsWith("PROYECTO:", StringComparison.OrdinalIgnoreCase))
                    {
                        res.Proyecto = linea with { Texto = "PROYECTO:" };
                        continue;
                    }

                    var destino = jc == "right" ? res.Derecha : res.Izquierda;

                    foreach (var parte in Huecos.Split(texto).Where(p => p.Trim().Length > 0))
                    {
                        destino.Add(linea with { Texto = parte.Trim() });
                    }
                }

                res.Logo = LogoDe(zip, enc);
            }

            if (Destino("footer") is { } pie && Xml(pie) is { } xPie)
            {
                foreach (var (texto, _, linea) in Parrafos(xPie))
                {
                    var partes = Huecos.Split(texto).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();

                    // El numero de pagina (un campo PAGE) no se pinta: en la vista previa no hay paginas reales.
                    if (partes.Count == 0 || partes.All(p => p.All(char.IsDigit)))
                    {
                        continue;
                    }

                    res.PieIzquierda ??= linea with { Texto = partes[0] };

                    if (partes.Count > 1)
                    {
                        res.PieDerecha ??= linea with { Texto = partes[^1] };
                    }
                }
            }

            return res;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or System.Xml.XmlException)
        {
            return null;
        }
    }

    /// <summary>Los parrafos de mas adentro (los de los cuadros de texto cuentan), sin la version de reserva (mc:Fallback).</summary>
    private static IEnumerable<(string Texto, string Jc, LineaEncabezado Linea)> Parrafos(XDocument x)
    {
        XNamespace w = W;
        x.Descendants().Where(e => e.Name.LocalName == "Fallback").Remove();

        foreach (var p in x.Descendants(w + "p").Where(p => !p.Descendants(w + "p").Any()))
        {
            var sb = new StringBuilder();

            foreach (var e in p.Descendants())
            {
                if (e.Name == w + "t")
                {
                    sb.Append(e.Value);
                }
                else if (e.Name == w + "br" || e.Name == w + "tab")
                {
                    sb.Append("     ");
                }
            }

            var texto = sb.ToString();

            if (texto.Trim().Length == 0)
            {
                continue;
            }

            var jc = (string?)p.Element(w + "pPr")?.Element(w + "jc")?.Attribute(w + "val") ?? "left";

            // El formato del primer renglon con texto manda en todo el parrafo.
            var rpr = p.Descendants(w + "r").FirstOrDefault(rr => rr.Elements(w + "t").Any(t => t.Value.Trim().Length > 0))?.Element(w + "rPr");
            var tam = double.TryParse((string?)rpr?.Element(w + "sz")?.Attribute(w + "val"), NumberStyles.Float, CultureInfo.InvariantCulture, out var mp) ? mp / 2 : 11;
            var negrita = rpr?.Element(w + "b") is { } b && (string?)b.Attribute(w + "val") is null or "1" or "true";
            var color = (string?)rpr?.Element(w + "color")?.Attribute(w + "val");

            // Sin color propio el texto es negro; Word lo ve gris porque atenua todo el encabezado (la
            // vista previa hace lo mismo con la opacidad).
            if (color is null or "auto")
            {
                color = Gris;
            }

            yield return (texto, jc, new LineaEncabezado(texto, tam, negrita, color));
        }
    }

    /// <summary>La primera imagen PNG o JPG que usa el encabezado, como data URI.</summary>
    private static string? LogoDe(ZipArchive zip, string parte)
    {
        var i = parte.LastIndexOf('/');
        var rels = zip.GetEntry($"{parte[..i]}/_rels/{parte[(i + 1)..]}.rels");

        if (rels is null)
        {
            return null;
        }

        XDocument d;

        using (var s = rels.Open())
        {
            d = XDocument.Load(s);
        }

        foreach (var rel in d.Root!.Elements())
        {
            var t = (string?)rel.Attribute("Target");

            if (t is null || !((string?)rel.Attribute("Type") ?? string.Empty).EndsWith("/image", StringComparison.Ordinal))
            {
                continue;
            }

            var ext = Path.GetExtension(t).ToLowerInvariant();

            if (ext is not (".png" or ".jpg" or ".jpeg"))
            {
                continue;
            }

            var e = zip.GetEntry("word/" + t.TrimStart('/').Replace("../", string.Empty));

            if (e is null)
            {
                continue;
            }

            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return $"data:image/{(ext == ".png" ? "png" : "jpeg")};base64,{Convert.ToBase64String(ms.ToArray())}";
        }

        return null;
    }
}
