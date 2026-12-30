using System.Globalization;
using System.Xml.Linq;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL FORMATO QUE PONE UNA MACRO
//
//  Las macros de los libros no solo escriben valores: pintan (Interior.Color), ponen negritas y
//  bordes, combinan celdas, ocultan renglones, cambian anchos, ponen listas (Validation). Todo
//  eso se anota aqui mientras corre la macro y se guarda en el libro (EscritorLibro), para que
//  al exportarlo a Excel y en la memoria salga como lo dejaria Excel.
//
//  Los estilos se hacen como Excel: cada combinacion nueva es un «xf» nuevo en styles.xml,
//  copia del que tenia la celda con solo lo que cambio (la fuente, el relleno, un borde, el
//  formato de numero o la alineacion). Asi la celda conserva todo lo demas de su estilo (el
//  tamaño, el tema, la proteccion), y la misma combinacion no se repite: se busca antes.
// ============================================================================

/// <summary>Un cambio de formato: que se cambia y a que («negrita»/«1», «relleno»/«FF0000», «borde:top»/«thin|000000»).</summary>
internal readonly record struct CambioDeEstilo(string Que, string? Valor);

/// <summary>Lo que cambio una macro en el formato de una hoja.</summary>
internal sealed class CambiosDeHoja
{
    public Dictionary<(int Fila, int Columna), int> Estilos { get; } = new();

    /// <summary>Alto de renglon en puntos (null = automatico).</summary>
    public Dictionary<int, double?> Altos { get; } = new();

    public Dictionary<int, bool> FilasOcultas { get; } = new();

    /// <summary>Ancho de columna como lo guarda Excel (caracteres + relleno).</summary>
    public Dictionary<int, double> Anchos { get; } = new();

    public Dictionary<int, bool> ColumnasOcultas { get; } = new();

    /// <summary>Las celdas combinadas de la hoja (null: no cambiaron).</summary>
    public List<RangoCeldas>? Combinadas { get; set; }

    /// <summary>Las validaciones de la hoja (null: no cambiaron).</summary>
    public List<ValidacionDeHoja>? Validaciones { get; set; }

    /// <summary>Los formatos condicionales de la hoja (null: no cambiaron). FormatoCondicional.cs.</summary>
    public List<ReglaCondicional>? Condicionales { get; set; }

    /// <summary>Las graficas de la hoja (null: no cambiaron): las que siguen y las nuevas. GraficaDeMacro.cs.</summary>
    public List<GraficaDeMacro>? Graficas { get; set; }

    /// <summary>Lo mismo para la copia de una hoja (ws.Copy): cada lista es otra.</summary>
    public CambiosDeHoja Copia()
    {
        var c = new CambiosDeHoja
        {
            Combinadas = Combinadas?.ToList(),
            Validaciones = Validaciones?.Select(v => v.Copia()).ToList(),
            Condicionales = Condicionales?.Select(r => r.Copia()).ToList(),
        };

        foreach (var (k, v) in Estilos)
        {
            c.Estilos[k] = v;
        }

        foreach (var (k, v) in Altos)
        {
            c.Altos[k] = v;
        }

        foreach (var (k, v) in FilasOcultas)
        {
            c.FilasOcultas[k] = v;
        }

        foreach (var (k, v) in Anchos)
        {
            c.Anchos[k] = v;
        }

        foreach (var (k, v) in ColumnasOcultas)
        {
            c.ColumnasOcultas[k] = v;
        }

        return c;
    }

    public bool Vacia => Estilos.Count == 0 && Altos.Count == 0 && FilasOcultas.Count == 0 && Anchos.Count == 0
                         && ColumnasOcultas.Count == 0 && Combinadas is null && Validaciones is null && Condicionales is null && Graficas is null;
}

/// <summary>
/// Una validacion de datos (&lt;dataValidation&gt;): sus rangos, sus atributos tal como van en el XML
/// (type, operator, allowBlank, showInputMessage, prompt...) y sus formulas.
/// </summary>
internal sealed class ValidacionDeHoja
{
    public List<RangoCeldas> Rangos { get; set; } = new();

    public Dictionary<string, string> Atributos { get; } = new(StringComparer.Ordinal);

    public string? Formula1 { get; set; }

    public string? Formula2 { get; set; }

    /// <summary>Las validaciones de una hoja, leidas de su XML.</summary>
    public static List<ValidacionDeHoja> Leer(string xmlHoja)
    {
        var res = new List<ValidacionDeHoja>();
        var bloque = System.Text.RegularExpressions.Regex.Match(xmlHoja, "<dataValidations\\b[^>]*>(.*?)</dataValidations>", System.Text.RegularExpressions.RegexOptions.Singleline);

        if (!bloque.Success)
        {
            return res;
        }

        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(bloque.Groups[1].Value,
                     "<dataValidation\\b([^>]*?)(?:/>|>(.*?)</dataValidation>)", System.Text.RegularExpressions.RegexOptions.Singleline))
        {
            var v = new ValidacionDeHoja();

            foreach (System.Text.RegularExpressions.Match a in System.Text.RegularExpressions.Regex.Matches(m.Groups[1].Value, "([\\w:]+)=\"([^\"]*)\""))
            {
                if (a.Groups[1].Value == "sqref")
                {
                    foreach (var parte in a.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (RangoCeldas.TryParse(parte, out var r))
                        {
                            v.Rangos.Add(r);
                        }
                    }
                }
                else
                {
                    v.Atributos[a.Groups[1].Value] = System.Net.WebUtility.HtmlDecode(a.Groups[2].Value);
                }
            }

            var cuerpo = m.Groups[2].Value;
            var f1 = System.Text.RegularExpressions.Regex.Match(cuerpo, "<formula1>(.*?)</formula1>", System.Text.RegularExpressions.RegexOptions.Singleline);
            var f2 = System.Text.RegularExpressions.Regex.Match(cuerpo, "<formula2>(.*?)</formula2>", System.Text.RegularExpressions.RegexOptions.Singleline);
            v.Formula1 = f1.Success ? System.Net.WebUtility.HtmlDecode(f1.Groups[1].Value) : null;
            v.Formula2 = f2.Success ? System.Net.WebUtility.HtmlDecode(f2.Groups[1].Value) : null;

            if (v.Rangos.Count > 0)
            {
                res.Add(v);
            }
        }

        return res;
    }

    public ValidacionDeHoja Copia()
    {
        var v = new ValidacionDeHoja { Rangos = Rangos.ToList(), Formula1 = Formula1, Formula2 = Formula2 };

        foreach (var (k, x) in Atributos)
        {
            v.Atributos[k] = x;
        }

        return v;
    }

    public string Xml()
    {
        var sb = new System.Text.StringBuilder("<dataValidation");

        foreach (var (k, v) in Atributos)
        {
            sb.Append(' ').Append(k).Append("=\"").Append(System.Security.SecurityElement.Escape(v)).Append('"');
        }

        sb.Append(" sqref=\"").Append(string.Join(" ", Rangos.Select(r => r.ToString()))).Append("\">");

        if (Formula1 is not null)
        {
            sb.Append("<formula1>").Append(System.Security.SecurityElement.Escape(Formula1)).Append("</formula1>");
        }

        if (Formula2 is not null)
        {
            sb.Append("<formula2>").Append(System.Security.SecurityElement.Escape(Formula2)).Append("</formula2>");
        }

        return sb.Append("</dataValidation>").ToString();
    }
}

/// <summary>Lo que cambio una macro en el formato del libro, hasta que se guarda.</summary>
internal sealed class CambiosDeFormato
{
    public CambiosDeFormato(EstilosDelLibro estilos) => Estilos = estilos;

    public EstilosDelLibro Estilos { get; }

    public Dictionary<string, CambiosDeHoja> Hojas { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Hojas que la macro oculto o mostro: «visible», «hidden» o «veryHidden».</summary>
    public Dictionary<string, string> EstadoDeHojas { get; } = new(StringComparer.OrdinalIgnoreCase);

    public CambiosDeHoja Hoja(string nombre)
    {
        if (!Hojas.TryGetValue(nombre, out var h))
        {
            Hojas[nombre] = h = new CambiosDeHoja();
        }

        return h;
    }

    public bool Vacios => !Estilos.Cambiaron && EstadoDeHojas.Count == 0 && Hojas.Values.All(h => h.Vacia);
}

/// <summary>Los estilos del libro (styles.xml) con los que va agregando la macro.</summary>
internal sealed class EstilosDelLibro
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly XDocument _doc;
    private readonly XDocument? _tema;
    private readonly XNamespace _m;
    private readonly Dictionary<(int Base, CambioDeEstilo Cambio), int> _hechos = new();
    private readonly Dictionary<string, int> _xfs = new(StringComparer.Ordinal);
    private EstilosExcel _leidos;
    private bool _sucio;

    public EstilosDelLibro(XDocument? estilos, XDocument? tema)
    {
        _doc = estilos ?? XDocument.Parse(
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/></cellXfs></styleSheet>");
        _tema = tema;
        _m = _doc.Root!.Name.Namespace;
        _leidos = EstilosExcel.Leer(_doc, _tema);

        var i = 0;

        foreach (var xf in Coleccion("cellXfs").Elements(_m + "xf"))
        {
            _xfs.TryAdd(xf.ToString(SaveOptions.DisableFormatting), i++);
        }
    }

    public bool Cambiaron { get; private set; }

    public int Cantidad => Coleccion("cellXfs").Elements(_m + "xf").Count();

    public EstiloCelda Estilo(int xf)
    {
        // Los estilos solo se agregan al final (Derivar, IdDeFormato): uno que ya estaba no cambia, y se da sin volver a
        // leer todos. Antes se leian todos otra vez con cada estilo nuevo (los bordes de ELEM. MECA. de Rev. Muros:
        // cientos de veces por macro).
        if (_sucio && xf >= _leidos.Cantidad)
        {
            using var medida = Macros.ContadoresDeMacro.Medir("estilos del libro leídos otra vez");
            _leidos = EstilosExcel.Leer(_doc, _tema);
            _sucio = false;
        }

        return _leidos.Estilo(xf);
    }

    /// <summary>El styles.xml con los estilos nuevos.</summary>
    public string Xml() => "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n" + _doc.Root!.ToString(SaveOptions.DisableFormatting);

    private XElement Coleccion(string nombre)
    {
        var e = _doc.Root!.Element(_m + nombre);

        if (e is not null)
        {
            return e;
        }

        // Se crea en su lugar del esquema (numFmts, fonts, fills, borders, cellStyleXfs, cellXfs...).
        e = new XElement(_m + nombre);
        var orden = new[] { "numFmts", "fonts", "fills", "borders", "cellStyleXfs", "cellXfs", "cellStyles", "dxfs", "tableStyles", "colors", "extLst" };
        var mio = Array.IndexOf(orden, nombre);
        var despues = _doc.Root!.Elements().FirstOrDefault(x => Array.IndexOf(orden, x.Name.LocalName) > mio);

        if (despues is not null)
        {
            despues.AddBeforeSelf(e);
        }
        else
        {
            _doc.Root.Add(e);
        }

        return e;
    }

    /// <summary>Agrega un elemento a una coleccion (o encuentra uno igual) y devuelve su indice.</summary>
    private int Agregar(string coleccion, XElement nuevo)
    {
        var col = Coleccion(coleccion);
        var texto = nuevo.ToString(SaveOptions.DisableFormatting);
        var i = 0;

        foreach (var e in col.Elements(nuevo.Name))
        {
            if (e.ToString(SaveOptions.DisableFormatting) == texto)
            {
                return i;
            }

            i++;
        }

        col.Add(nuevo);
        col.SetAttributeValue("count", (i + 1).ToString(Inv));
        return i;
    }

    private XElement? Elemento(string coleccion, string nombre, int i) =>
        Coleccion(coleccion).Elements(_m + nombre).ElementAtOrDefault(i);

    /// <summary>
    /// El formato de una regla de formato condicional (un &lt;dxf&gt;: la fuente y el relleno que pone la regla),
    /// agregado a styles.xml o el igual que ya estaba; devuelve su indice (el dxfId de la regla).
    /// </summary>
    public int AgregarDxf(string? colorFuente, bool? negrita, bool? cursiva, string? relleno)
    {
        var dxf = new XElement(_m + "dxf");

        if (colorFuente is not null || negrita is not null || cursiva is not null)
        {
            var font = new XElement(_m + "font");

            if (negrita is { } b)
            {
                font.Add(new XElement(_m + "b", b ? null : new XAttribute("val", "0")));
            }

            if (cursiva is { } i)
            {
                font.Add(new XElement(_m + "i", i ? null : new XAttribute("val", "0")));
            }

            if (colorFuente is not null)
            {
                font.Add(new XElement(_m + "color", new XAttribute("rgb", "FF" + colorFuente)));
            }

            dxf.Add(font);
        }

        if (relleno is not null)
        {
            dxf.Add(new XElement(_m + "fill", new XElement(_m + "patternFill", new XElement(_m + "bgColor", new XAttribute("rgb", "FF" + relleno)))));
        }

        var n = Agregar("dxfs", dxf);
        Cambiaron = true;
        return n;
    }

    /// <summary>El estilo que resulta de aplicar el cambio al estilo «xf» (se crea si no estaba).</summary>
    public int Derivar(int xf, CambioDeEstilo cambio)
    {
        if (cambio.Que == "limpiar")
        {
            return 0;
        }

        if (_hechos.TryGetValue((xf, cambio), out var ya))
        {
            return ya;
        }

        var baseXf = Elemento("cellXfs", "xf", xf) ?? Elemento("cellXfs", "xf", 0) ?? new XElement(_m + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0));
        var nuevo = new XElement(baseXf);
        var que = cambio.Que;
        var v = cambio.Valor;

        if (que is "negrita" or "cursiva" or "subrayado" or "tachado" or "colorFuente" or "tamano" or "fuente")
        {
            var fuente = new XElement(Elemento("fonts", "font", Entero(nuevo, "fontId")) ?? new XElement(_m + "font"));
            CambiarFuente(fuente, que, v);
            nuevo.SetAttributeValue("fontId", Agregar("fonts", fuente).ToString(Inv));
            nuevo.SetAttributeValue("applyFont", "1");
        }
        else if (que == "relleno")
        {
            var relleno = v is null
                ? new XElement(_m + "fill", new XElement(_m + "patternFill", new XAttribute("patternType", "none")))
                : new XElement(_m + "fill", new XElement(_m + "patternFill", new XAttribute("patternType", "solid"),
                    new XElement(_m + "fgColor", new XAttribute("rgb", "FF" + v)), new XElement(_m + "bgColor", new XAttribute("indexed", "64"))));
            nuevo.SetAttributeValue("fillId", (v is null ? 0 : Agregar("fills", relleno)).ToString(Inv));
            nuevo.SetAttributeValue("applyFill", "1");
        }
        else if (que.StartsWith("borde:", StringComparison.Ordinal))
        {
            var borde = new XElement(Elemento("borders", "border", Entero(nuevo, "borderId")) ?? new XElement(_m + "border"));
            CambiarBorde(borde, que[6..], v);
            nuevo.SetAttributeValue("borderId", Agregar("borders", borde).ToString(Inv));
            nuevo.SetAttributeValue("applyBorder", "1");
        }
        else if (que == "formato")
        {
            nuevo.SetAttributeValue("numFmtId", IdDeFormato(v ?? "General").ToString(Inv));
            nuevo.SetAttributeValue("applyNumberFormat", "1");
        }
        else if (que is "horizontal" or "vertical" or "ajustar" or "sangria" or "rotacion")
        {
            var al = nuevo.Element(_m + "alignment");

            if (al is null)
            {
                al = new XElement(_m + "alignment");
                nuevo.AddFirst(al);
            }

            var atributo = que switch
            {
                "horizontal" => "horizontal",
                "vertical" => "vertical",
                "ajustar" => "wrapText",
                "sangria" => "indent",
                _ => "textRotation",
            };

            // Lo que vale por omision no se escribe (general, bottom, 0).
            var omision = v is null || (que == "horizontal" && v == "general") || (que == "vertical" && v == "bottom") || v == "0";
            al.SetAttributeValue(atributo, omision ? null : v);

            if (!al.HasAttributes)
            {
                al.Remove();
            }

            nuevo.SetAttributeValue("applyAlignment", "1");
        }

        var texto = nuevo.ToString(SaveOptions.DisableFormatting);

        if (!_xfs.TryGetValue(texto, out var indice))
        {
            var col = Coleccion("cellXfs");
            col.Add(nuevo);
            indice = col.Elements(_m + "xf").Count() - 1;
            col.SetAttributeValue("count", (indice + 1).ToString(Inv));
            _xfs[texto] = indice;
            Cambiaron = true;
            _sucio = true;
        }

        _hechos[(xf, cambio)] = indice;
        return indice;
    }

    private static int Entero(XElement e, string atributo) =>
        int.TryParse((string?)e.Attribute(atributo), NumberStyles.Integer, Inv, out var n) ? n : 0;

    // El orden de los hijos de <font> que escribe Excel.
    private static readonly string[] OrdenFuente = { "b", "i", "strike", "condense", "extend", "outline", "shadow", "u", "vertAlign", "sz", "color", "name", "family", "charset", "scheme" };

    private void PonerEnOrden(XElement padre, XElement hijo, string[] orden)
    {
        padre.Element(hijo.Name)?.Remove();
        var mio = Array.IndexOf(orden, hijo.Name.LocalName);
        var despues = padre.Elements().FirstOrDefault(x => Array.IndexOf(orden, x.Name.LocalName) > mio);

        if (despues is not null)
        {
            despues.AddBeforeSelf(hijo);
        }
        else
        {
            padre.Add(hijo);
        }
    }

    private void CambiarFuente(XElement f, string que, string? v)
    {
        switch (que)
        {
            case "negrita":
            case "cursiva":
            case "tachado":
            {
                var n = que == "negrita" ? "b" : que == "cursiva" ? "i" : "strike";

                if (v == "1")
                {
                    PonerEnOrden(f, new XElement(_m + n), OrdenFuente);
                }
                else
                {
                    f.Element(_m + n)?.Remove();
                }

                break;
            }

            case "subrayado":
                if (v is null or "none")
                {
                    f.Element(_m + "u")?.Remove();
                }
                else
                {
                    PonerEnOrden(f, v == "single" ? new XElement(_m + "u") : new XElement(_m + "u", new XAttribute("val", v)), OrdenFuente);
                }

                break;
            case "colorFuente":
                PonerEnOrden(f, v is null ? new XElement(_m + "color", new XAttribute("theme", "1")) : new XElement(_m + "color", new XAttribute("rgb", "FF" + v)), OrdenFuente);
                break;
            case "tamano":
                PonerEnOrden(f, new XElement(_m + "sz", new XAttribute("val", v ?? "11")), OrdenFuente);
                break;
            case "fuente":
                PonerEnOrden(f, new XElement(_m + "name", new XAttribute("val", v ?? "Calibri")), OrdenFuente);

                // Con «scheme» Excel usaria la fuente del tema y no la escrita.
                f.Element(_m + "scheme")?.Remove();
                break;
        }
    }

    private static readonly string[] OrdenBorde = { "start", "end", "left", "right", "top", "bottom", "diagonal", "vertical", "horizontal" };

    /// <summary>«thin|000000»: estilo y color (vacio = sin linea; sin color = el que tenia).</summary>
    private void CambiarBorde(XElement b, string lado, string? v)
    {
        // Excel 2010+ a veces escribe start/end en vez de left/right: se pasan a left/right.
        foreach (var (viejo, nuevoNombre) in new[] { ("start", "left"), ("end", "right") })
        {
            if (b.Element(_m + viejo) is { } e && b.Element(_m + nuevoNombre) is null)
            {
                e.Name = _m + nuevoNombre;
            }
            else
            {
                b.Element(_m + viejo)?.Remove();
            }
        }

        foreach (var n in new[] { "left", "right", "top", "bottom", "diagonal" })
        {
            if (b.Element(_m + n) is null)
            {
                PonerEnOrden(b, new XElement(_m + n), OrdenBorde);
            }
        }

        var partes = (v ?? string.Empty).Split('|');
        var estilo = partes[0];
        var color = partes.Length > 1 && partes[1].Length > 0 ? partes[1] : null;
        var elemento = b.Element(_m + lado)!;
        var colorViejo = elemento.Element(_m + "color");
        elemento.RemoveAll();

        if (estilo.Length == 0)
        {
            return;
        }

        elemento.SetAttributeValue("style", estilo);
        elemento.Add(color is not null ? new XElement(_m + "color", new XAttribute("rgb", "FF" + color)) : colorViejo ?? new XElement(_m + "color", new XAttribute("indexed", "64")));
    }

    private int IdDeFormato(string codigo)
    {
        for (var id = 0; id <= 49; id++)
        {
            if (EstilosExcel.FormatosIntegrados(id) == codigo && (id == 0 || codigo != "General"))
            {
                return id;
            }
        }

        if (codigo.Equals("General", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var col = Coleccion("numFmts");
        var max = 163;

        foreach (var nf in col.Elements(_m + "numFmt"))
        {
            var id = Entero(nf, "numFmtId");

            if ((string?)nf.Attribute("formatCode") == codigo)
            {
                return id;
            }

            max = Math.Max(max, id);
        }

        col.Add(new XElement(_m + "numFmt", new XAttribute("numFmtId", (max + 1).ToString(Inv)), new XAttribute("formatCode", codigo)));
        col.SetAttributeValue("count", col.Elements(_m + "numFmt").Count().ToString(Inv));
        _sucio = true;
        Cambiaron = true;
        return max + 1;
    }
}
