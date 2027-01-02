using System.Globalization;
using System.Text.RegularExpressions;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS HOJAS NUEVAS, COPIADAS, BORRADAS Y RENOMBRADAS, EN EL ARCHIVO
//
//  Lo que una macro hizo con las hojas (LibroCalculoHojas.cs) se pone en el libro al guardar, como lo
//  guardaria Excel:
//    - una hoja nueva es una parte nueva (xl/worksheets/sheetN.xml): en blanco, o la de la hoja de
//      origen tal cual (formato, anchos, combinadas, validaciones), con sus dibujos, botones, graficas e
//      impresora copiados en partes nuevas (las imagenes se comparten) y sin el nombre de codigo de la de
//      origen (Excel le pone otro al abrirla);
//    - una hoja borrada se quita con sus dibujos, botones y graficas;
//    - <sheets> de workbook.xml queda en el orden del calculo, con el nombre de ahora de cada hoja;
//    - los nombres locales (localSheetId, tambien las areas de impresion) se mueven al lugar nuevo de su
//      hoja, y los de una hoja borrada se quitan.
//  Las celdas de las hojas nuevas las escribe despues EscritorLibro, como las de las demas.
// ============================================================================

internal static class EstructuraDeHojas
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string TipoHoja = "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml";
    private const string RelHoja = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet";

    internal const string HojaEnBlanco =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n" +
        "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
        "<dimension ref=\"A1\"/><sheetViews><sheetView workbookViewId=\"0\"/></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/><sheetData/>" +
        "<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/></worksheet>";

    /// <summary>Pone las hojas del calculo en el archivo. Devuelve, por parte, el lugar de cada hoja (desde 0).</summary>
    public static Dictionary<string, int> Poner(EscritorLibro.PartesNuevas partes, LibroCalculo libro)
    {
        var wb = partes.Texto("xl/workbook.xml") ?? throw new InvalidDataException("El libro no tiene workbook.xml.");
        var rels = partes.Texto("xl/_rels/workbook.xml.rels") ?? "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>";
        var tipos = partes.Texto("[Content_Types].xml") ?? string.Empty;

        // Las hojas del archivo, en su orden: su <sheet> y su parte.
        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(rels, "<Relationship\\b[^>]*>"))
        {
            if (LibroCalculo.Atributo(m.Value, "Id") is { } id && LibroCalculo.Atributo(m.Value, "Target") is { } t)
            {
                destinos[id] = Absoluta("xl/workbook.xml", t);
            }
        }

        var delArchivo = Regex.Matches(wb, "<sheet\\b[^>]*/>").Select(m => (Etiqueta: m.Value,
            Parte: LibroCalculo.Atributo(m.Value, "r:id") is { } rid && destinos.TryGetValue(rid, out var p) ? p : null)).ToList();
        var maxId = delArchivo.Select(s => int.TryParse(LibroCalculo.Atributo(s.Etiqueta, "sheetId"), NumberStyles.Integer, Inv, out var n) ? n : 0).DefaultIfEmpty(0).Max();

        // Las borradas: fuera su relacion, su tipo y sus partes (dibujos, botones, graficas, impresora).
        foreach (var (_, parte) in libro.HojasBorradas)
        {
            if (libro.Hojas.Any(h => string.Equals(h.Parte, parte, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            rels = Regex.Replace(rels, "<Relationship\\b(?=[^>]*\\bTarget=\"(?:/xl/|)" + Regex.Escape(Relativa("xl/workbook.xml", parte)) + "\")[^>]*/>", string.Empty);
            rels = Regex.Replace(rels, "<Relationship\\b(?=[^>]*\\bTarget=\"/" + Regex.Escape(parte) + "\")[^>]*/>", string.Empty);
            tipos = QuitarConSusPartes(partes, parte, tipos);
        }

        // Las nuevas: su parte, su relacion y su tipo.
        var siguienteRid = Regex.Matches(rels, "\\bId=\"rId(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value, Inv)).DefaultIfEmpty(0).Max() + 1;
        var nuevosSheet = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var h in libro.Hojas.Where(h => !h.Externa && h.Plantilla is not null && h.Parte is null))
        {
            var parte = Libre(partes, "xl/worksheets/sheet", ".xml");
            string xml;

            if (h.Plantilla is { Length: > 0 } plantilla && partes.Texto(plantilla) is { } origen)
            {
                xml = Copiar(partes, plantilla, parte, origen, ref tipos);
            }
            else
            {
                xml = HojaEnBlanco;
            }

            partes.Cambiar(parte, xml);
            tipos = ConTipo(tipos, parte, TipoHoja);
            var rid = "rId" + (siguienteRid++).ToString(Inv);
            rels = rels.Replace("</Relationships>", "<Relationship Id=\"" + rid + "\" Type=\"" + RelHoja + "\" Target=\"" + Relativa("xl/workbook.xml", parte) + "\"/></Relationships>");
            nuevosSheet[parte] = "<sheet name=\"" + System.Security.SecurityElement.Escape(h.Nombre) + "\" sheetId=\"" + (++maxId).ToString(Inv) + "\" r:id=\"" + rid + "\"/>";
            h.Parte = parte;
        }

        // <sheets> en el orden del calculo, con el nombre de ahora.
        var orden = libro.Hojas.Where(h => !h.Externa && h.Parte is not null).ToList();
        var lugar = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var sb = new System.Text.StringBuilder();

        foreach (var h in orden)
        {
            string? elemento = null;

            if (nuevosSheet.TryGetValue(h.Parte!, out var nuevo))
            {
                elemento = nuevo;
            }
            else if (delArchivo.FirstOrDefault(s => string.Equals(s.Parte, h.Parte, StringComparison.OrdinalIgnoreCase)) is { Etiqueta: { } x })
            {
                elemento = Regex.Replace(x, "\\bname=\"[^\"]*\"", "name=\"" + System.Security.SecurityElement.Escape(h.Nombre).Replace("$", "$$") + "\"");
            }

            if (elemento is not null)
            {
                lugar[h.Parte!] = lugar.Count;
                sb.Append(elemento);
            }
        }

        var bloque = Regex.Match(wb, "<sheets>.*?</sheets>|<sheets/>", RegexOptions.Singleline);

        if (bloque.Success)
        {
            wb = wb[..bloque.Index] + "<sheets>" + sb + "</sheets>" + wb[(bloque.Index + bloque.Length)..];
        }

        // Los nombres locales: al lugar nuevo de su hoja; los de una hoja que ya no esta, fuera. Los que nombran
        // una hoja borrada dan #¡REF!, como en Excel.
        wb = Regex.Replace(wb, "<definedName\\b([^>]*)>(.*?)</definedName>", m =>
        {
            var atr = m.Groups[1].Value;

            if (LibroCalculo.Atributo(atr, "localSheetId") is { } ls && int.TryParse(ls, NumberStyles.Integer, Inv, out var viejo))
            {
                var parte = viejo >= 0 && viejo < delArchivo.Count ? delArchivo[viejo].Parte : null;

                if (parte is null || !lugar.TryGetValue(parte, out var nuevoLugar))
                {
                    return string.Empty;
                }

                atr = Regex.Replace(atr, "\\blocalSheetId=\"[^\"]*\"", "localSheetId=\"" + nuevoLugar.ToString(Inv) + "\"");
            }

            var formula = m.Groups[2].Value;

            foreach (var (nombre, _) in libro.HojasBorradas)
            {
                var esc = System.Security.SecurityElement.Escape(nombre);
                formula = Regex.Replace(formula, "(?:&apos;|')" + Regex.Escape(esc.Replace("&apos;", "&apos;&apos;")) + "(?:&apos;|')!\\$?[A-Z]+\\$?\\d+(?::\\$?[A-Z]+\\$?\\d+)?", "#REF!");
                formula = Regex.Replace(formula, "(?<![\\w.])" + Regex.Escape(esc) + "!\\$?[A-Z]+\\$?\\d+(?::\\$?[A-Z]+\\$?\\d+)?", "#REF!");
            }

            return "<definedName" + atr + ">" + formula + "</definedName>";
        }, RegexOptions.Singleline);
        wb = Regex.Replace(wb, "<definedNames>\\s*</definedNames>", string.Empty);

        // La hoja activa de la ventana tiene que existir.
        wb = Regex.Replace(wb, "\\bactiveTab=\"(\\d+)\"", m => int.Parse(m.Groups[1].Value, Inv) < orden.Count ? m.Value : "activeTab=\"0\"");

        partes.Cambiar("xl/workbook.xml", wb);
        partes.Cambiar("xl/_rels/workbook.xml.rels", rels);

        if (tipos.Length > 0)
        {
            partes.Cambiar("[Content_Types].xml", tipos);
        }

        return lugar;
    }

    /// <summary>
    /// La copia de la hoja «plantilla» en «destino»: su XML sin el nombre de codigo ni la marca de hoja elegida,
    /// y sus relaciones con copias nuevas de sus dibujos, botones, graficas e impresora (las imagenes se
    /// comparten). Las tablas (tableParts) no se copian: sus nombres no pueden repetirse.
    /// </summary>
    private static string Copiar(EscritorLibro.PartesNuevas partes, string plantilla, string destino, string xml, ref string tipos)
    {
        xml = Regex.Replace(xml, "(<sheetPr\\b[^>]*?)\\s+codeName=\"[^\"]*\"", "$1");
        xml = Regex.Replace(xml, "(<sheetView\\b[^>]*?)\\s+tabSelected=\"[^\"]*\"", "$1");
        xml = Regex.Replace(xml, "<tableParts\\b[^>]*?(?:/>|>.*?</tableParts>)", string.Empty, RegexOptions.Singleline);

        var relsOrigen = RelsDe(plantilla);

        if (partes.Texto(relsOrigen) is not { } rels)
        {
            return xml;
        }

        // El VML de los botones lleva un numero (o:idmap) que no se puede repetir en el libro: el de la copia es otro,
        // y sus formas (y los <control shapeId> de la hoja) se numeran con el.
        int? mapaViejo = null;
        int? mapaNuevo = null;
        var nuevas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var t0 = tipos;

        rels = Regex.Replace(rels, "<Relationship\\b[^>]*/>", m =>
        {
            var r = m.Value;

            if (LibroCalculo.Atributo(r, "TargetMode") == "External" || LibroCalculo.Atributo(r, "Target") is not { } t)
            {
                return r;
            }

            var tipo = LibroCalculo.Atributo(r, "Type") ?? string.Empty;

            if (tipo.EndsWith("/table", StringComparison.Ordinal))
            {
                return string.Empty;
            }

            if (tipo.EndsWith("/image", StringComparison.Ordinal) || tipo.EndsWith("/hyperlink", StringComparison.Ordinal))
            {
                return r;
            }

            var origen = Absoluta(plantilla, t);

            if (!nuevas.TryGetValue(origen, out var copia))
            {
                copia = CopiarParte(partes, origen, ref t0, ref mapaViejo, ref mapaNuevo);
                nuevas[origen] = copia;
            }

            return Regex.Replace(r, "\\bTarget=\"[^\"]*\"", "Target=\"" + Relativa(destino, copia) + "\"");
        });

        tipos = t0;

        if (mapaViejo is { } mv && mapaNuevo is { } mn)
        {
            xml = Regex.Replace(xml, "(<control\\b[^>]*\\bshapeId=\")(\\d+)\"", m =>
            {
                var id = int.Parse(m.Groups[2].Value, Inv);
                return m.Groups[1].Value + (id / 1024 == mv ? (mn * 1024) + (id % 1024) : id).ToString(Inv) + "\"";
            });
        }

        partes.Cambiar(RelsDe(destino), rels);
        return xml;
    }

    /// <summary>Una copia de la parte (y de lo que ella relaciona, salvo imagenes) con un nombre libre en su carpeta.</summary>
    private static string CopiarParte(EscritorLibro.PartesNuevas partes, string origen, ref string tipos, ref int? mapaViejo, ref int? mapaNuevo)
    {
        var punto = origen.LastIndexOf('.');
        var raiz = Regex.Replace(punto > 0 ? origen[..punto] : origen, "\\d+$", string.Empty);
        var ext = punto > 0 ? origen[punto..] : string.Empty;
        var destino = Libre(partes, raiz, ext);
        var tipo = TipoDe(tipos, origen);

        if (ext.Equals(".vml", StringComparison.OrdinalIgnoreCase) && partes.Texto(origen) is { } vml)
        {
            var m = Regex.Match(vml, "<o:idmap\\b[^>]*\\bdata=\"(\\d+)[^\"]*\"");

            if (m.Success)
            {
                mapaViejo = int.Parse(m.Groups[1].Value, Inv);
                mapaNuevo = MapaLibre(partes);
                var mv = mapaViejo.Value;
                var mn = mapaNuevo.Value;
                vml = Regex.Replace(vml, "(<o:idmap\\b[^>]*\\bdata=\")[^\"]*\"", "${1}" + mn.ToString(Inv) + "\"");
                vml = Regex.Replace(vml, "_x0000_s(\\d+)", x =>
                {
                    var id = int.Parse(x.Groups[1].Value, Inv);
                    return "_x0000_s" + (id / 1024 == mv ? (mn * 1024) + (id % 1024) : id).ToString(Inv);
                });
            }

            partes.Cambiar(destino, vml);
        }
        else
        {
            partes.CopiarBytes(origen, destino);
        }

        if (tipo is not null)
        {
            tipos = ConTipo(tipos, destino, tipo);
        }

        // Lo que relaciona (las graficas de un dibujo): copias tambien; las imagenes se comparten.
        if (partes.Texto(RelsDe(origen)) is { } rels)
        {
            var mv0 = mapaViejo;
            var mn0 = mapaNuevo;
            var t0 = tipos;
            rels = Regex.Replace(rels, "<Relationship\\b[^>]*/>", m =>
            {
                var r = m.Value;
                var tr = LibroCalculo.Atributo(r, "Type") ?? string.Empty;

                if (LibroCalculo.Atributo(r, "TargetMode") == "External" || LibroCalculo.Atributo(r, "Target") is not { } t
                    || tr.EndsWith("/image", StringComparison.Ordinal) || tr.EndsWith("/hyperlink", StringComparison.Ordinal))
                {
                    return r;
                }

                var sub = CopiarParte(partes, Absoluta(origen, t), ref t0, ref mv0, ref mn0);
                return Regex.Replace(r, "\\bTarget=\"[^\"]*\"", "Target=\"" + Relativa(destino, sub) + "\"");
            });
            tipos = t0;
            partes.Cambiar(RelsDe(destino), rels);
        }

        return destino;
    }

    /// <summary>Quita la parte, sus relaciones y lo que solo ella usaba (dibujos, botones, graficas, impresora); las imagenes se quedan.</summary>
    private static string QuitarConSusPartes(EscritorLibro.PartesNuevas partes, string parte, string tipos)
    {
        if (partes.Texto(RelsDe(parte)) is { } rels)
        {
            foreach (Match m in Regex.Matches(rels, "<Relationship\\b[^>]*/>"))
            {
                var tr = LibroCalculo.Atributo(m.Value, "Type") ?? string.Empty;

                if (LibroCalculo.Atributo(m.Value, "TargetMode") == "External" || LibroCalculo.Atributo(m.Value, "Target") is not { } t
                    || tr.EndsWith("/image", StringComparison.Ordinal) || tr.EndsWith("/hyperlink", StringComparison.Ordinal))
                {
                    continue;
                }

                tipos = QuitarConSusPartes(partes, Absoluta(parte, t), tipos);
            }

            partes.Borrar(RelsDe(parte));
        }

        partes.Borrar(parte);
        return Regex.Replace(tipos, "<Override\\b(?=[^>]*\\bPartName=\"/" + Regex.Escape(parte) + "\")[^>]*/>", string.Empty, RegexOptions.IgnoreCase);
    }

    private static string? TipoDe(string tipos, string parte)
    {
        var m = Regex.Match(tipos, "<Override\\b(?=[^>]*\\bPartName=\"/" + Regex.Escape(parte) + "\")[^>]*/>", RegexOptions.IgnoreCase);
        return m.Success ? LibroCalculo.Atributo(m.Value, "ContentType") : null;
    }

    private static string ConTipo(string tipos, string parte, string tipo) =>
        tipos.Length == 0 || TipoDe(tipos, parte) is not null
            ? tipos
            : tipos.Replace("</Types>", "<Override PartName=\"/" + parte + "\" ContentType=\"" + tipo + "\"/></Types>");

    /// <summary>«xl/worksheets/sheet» + el primer numero libre + «.xml».</summary>
    private static string Libre(EscritorLibro.PartesNuevas partes, string raiz, string ext)
    {
        var ya = new HashSet<string>(partes.Nombres(), StringComparer.OrdinalIgnoreCase);
        var n = 1;

        while (ya.Contains(raiz + n.ToString(Inv) + ext))
        {
            n++;
        }

        return raiz + n.ToString(Inv) + ext;
    }

    /// <summary>Un o:idmap que no usa ningun VML del libro.</summary>
    private static int MapaLibre(EscritorLibro.PartesNuevas partes)
    {
        var usados = new HashSet<int>();

        foreach (var n in partes.Nombres().Where(n => n.EndsWith(".vml", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            if (partes.Texto(n) is { } v)
            {
                foreach (Match m in Regex.Matches(v, "<o:idmap\\b[^>]*\\bdata=\"([\\d,]+)\""))
                {
                    foreach (var x in m.Groups[1].Value.Split(','))
                    {
                        if (int.TryParse(x, NumberStyles.Integer, Inv, out var k))
                        {
                            usados.Add(k);
                        }
                    }
                }
            }
        }

        var libre = 1;

        while (usados.Contains(libre))
        {
            libre++;
        }

        return libre;
    }

    internal static string RelsDe(string parte)
    {
        var i = parte.LastIndexOf('/');
        return i < 0 ? "_rels/" + parte + ".rels" : parte[..(i + 1)] + "_rels/" + parte[(i + 1)..] + ".rels";
    }

    /// <summary>El destino de una relacion de «desde» como ruta del archivo («../drawings/drawing3.xml» → «xl/drawings/drawing3.xml»).</summary>
    internal static string Absoluta(string desde, string destino)
    {
        destino = destino.Replace('\\', '/');

        if (destino.StartsWith('/'))
        {
            return destino.TrimStart('/');
        }

        var carpeta = desde.Contains('/') ? desde[..desde.LastIndexOf('/')].Split('/').ToList() : new List<string>();

        foreach (var p in destino.Split('/'))
        {
            if (p == "..")
            {
                if (carpeta.Count > 0)
                {
                    carpeta.RemoveAt(carpeta.Count - 1);
                }
            }
            else if (p != ".")
            {
                carpeta.Add(p);
            }
        }

        return string.Join("/", carpeta);
    }

    /// <summary>La ruta de «parte» vista desde «desde» («xl/workbook.xml» → «worksheets/sheet28.xml»).</summary>
    internal static string Relativa(string desde, string parte)
    {
        var a = desde.Contains('/') ? desde[..desde.LastIndexOf('/')].Split('/') : Array.Empty<string>();
        var b = parte.Split('/');
        var comun = 0;

        while (comun < a.Length && comun < b.Length - 1 && string.Equals(a[comun], b[comun], StringComparison.OrdinalIgnoreCase))
        {
            comun++;
        }

        return string.Join("/", Enumerable.Repeat("..", a.Length - comun).Concat(b.Skip(comun)));
    }
}
