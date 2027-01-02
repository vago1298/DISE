using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS GRAFICAS QUE HACE O BORRA UNA MACRO
//
//  Varias macros de los libros de la empresa dibujan graficas de Excel: los cortantes de entrepiso del
//  libro de sismo («FUERZA CORTANTE»: borra las de la hoja y hace una por direccion, con sus etiquetas
//  por nivel), el diagrama de interaccion P-M de los muros de concreto de Rev. Muros (una en DIAGRAMA P-M
//  y una por muro en GRAFICAS P-M) y la de cortantes del libro de cargas. Antes, por eso, esos botones se
//  mandaban a Excel; ahora la macro corre en CadLink (Macros/GraficasVba.cs) y aqui se anota lo que hizo:
//  las graficas de cada hoja (las que traia y siguen, y las nuevas), con su lugar, su tipo, sus series
//  (de que celdas salen X y Y, colores, marcadores, etiquetas) y sus ejes.
//
//  Al guardar (Poner) se escriben como las guarda Excel: una parte xl/charts/chartN.xml por grafica
//  nueva (c:chartSpace con su c:scatterChart, c:lineChart o c:barChart, las referencias a las celdas y
//  sus valores de ahora en la cache), su marco en el dibujo de la hoja (xdr:twoCellAnchor con
//  xdr:graphicFrame), sus relaciones y sus tipos. Las borradas salen del dibujo y del archivo. Asi la
//  vista de la hoja en CadLink las dibuja (LibroConFormato las lee del archivo como las demas) y al
//  exportar a Excel estan ahi.
// ============================================================================

/// <summary>Una serie de una grafica de macro.</summary>
internal sealed class SerieDeMacro
{
    public string? Nombre { get; set; }

    /// <summary>La referencia de las X (o categorias): «'STORY SHEARS'!$C$3:$C$9», o null.</summary>
    public string? RefX { get; set; }

    public string? RefY { get; set; }

    /// <summary>Valores escritos (Values = Array(...)) cuando no salen de celdas.</summary>
    public List<double>? X { get; set; }

    public List<double>? Y { get; set; }

    /// <summary>El tipo de grafica de esta serie (xlChartType), si no es el de la grafica.</summary>
    public int? Tipo { get; set; }

    public string? ColorLinea { get; set; }

    public double? GrosorLinea { get; set; }

    public bool? ConLinea { get; set; }

    /// <summary>xlMarkerStyle: 8 circulo, 2 rombo, 1 cuadro, 3 triangulo, -4142 ninguno.</summary>
    public int? Marcador { get; set; }

    public double? TamanoMarcador { get; set; }

    public string? RellenoMarcador { get; set; }

    public string? BordeMarcador { get; set; }

    public bool Etiquetas { get; set; }

    /// <summary>El texto de la etiqueta de cada punto (desde 1) y si va a la izquierda, derecha, arriba o abajo.</summary>
    public Dictionary<int, (string? Texto, string? Lugar)> EtiquetasDePunto { get; } = new();
}

/// <summary>Un eje de una grafica de macro (xlCategory = 1, xlValue = 2).</summary>
internal sealed class EjeDeMacro
{
    public string? Titulo { get; set; }

    public double? Minimo { get; set; }

    public double? Maximo { get; set; }

    public double? Unidad { get; set; }

    public string? Formato { get; set; }

    public bool Rejilla { get; set; }

    public bool Logaritmico { get; set; }
}

/// <summary>Una grafica de una hoja: la que ya traia (ParteDelArchivo) o una que hizo la macro.</summary>
internal sealed class GraficaDeMacro
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public string Nombre { get; set; } = "Gráfico 1";

    /// <summary>La parte de la grafica en el archivo (xl/charts/chart3.xml) si ya estaba; null si es nueva.</summary>
    public string? ParteDelArchivo { get; set; }

    /// <summary>Donde esta (en celdas, desde 1, con lo que se mete en la ultima en EMU, como xdr:from / xdr:to).</summary>
    public (int Col, long DX, int Fila, long DY) De { get; set; }

    public (int Col, long DX, int Fila, long DY) A { get; set; }

    /// <summary>En puntos, como los da ChartObject.Left/Top/Width/Height.</summary>
    public double Izquierda { get; set; }

    public double Arriba { get; set; }

    public double Ancho { get; set; } = 360;

    public double Alto { get; set; } = 216;

    /// <summary>xlChartType: -4169 xlXYScatter, 74 xlXYScatterLines, 75 xlXYScatterLinesNoMarkers, 72/73 suaves, 4 xlLine, 65 xlLineMarkers, 51 columnas, 57 barras.</summary>
    public int Tipo { get; set; } = 51;

    public string? Titulo { get; set; }

    public bool ConTitulo { get; set; }

    public double? TamanoTitulo { get; set; }

    public string? ColorTitulo { get; set; }

    public bool ConLeyenda { get; set; } = true;

    public List<SerieDeMacro> Series { get; } = new();

    public Dictionary<int, EjeDeMacro> Ejes { get; } = new() { [1] = new EjeDeMacro(), [2] = new EjeDeMacro() };

    /// <summary>La macro cambio una grafica que ya traia la hoja (se vuelve a escribir entera).</summary>
    public bool Cambio { get; set; }

    private bool EsDispersion => Tipo is -4169 or 72 or 73 or 74 or 75;

    private bool EsBarras => Tipo is 51 or 52 or 53 or 57 or 58 or 59;

    // ------------------------------------------------------------------ el archivo

    private const string NsC = "http://schemas.openxmlformats.org/drawingml/2006/chart";
    private const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string TipoGrafica = "application/vnd.openxmlformats-officedocument.drawingml.chart+xml";
    private const string TipoDibujo = "application/vnd.openxmlformats-officedocument.drawing+xml";
    private const string RelGrafica = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart";
    private const string RelDibujo = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing";

    /// <summary>
    /// Pone las graficas de la hoja en el archivo: quita del dibujo las que ya no estan y agrega las nuevas
    /// (con su parte, su relacion y su tipo); si la hoja no tenia dibujo, se le hace uno.
    /// </summary>
    internal static void Poner(EscritorLibro.PartesNuevas partes, LibroCalculo libro, HojaCalculo hoja, IReadOnlyList<GraficaDeMacro> graficas)
    {
        if (hoja.Parte is null || partes.Texto(hoja.Parte) is not { } xmlHoja)
        {
            return;
        }

        var tipos = partes.Texto("[Content_Types].xml") ?? string.Empty;
        var relsHoja = EstructuraDeHojas.RelsDe(hoja.Parte);
        var rels = partes.Texto(relsHoja);
        string? dibujo = null;
        string? ridDibujo = null;

        if (rels is not null)
        {
            var m = Regex.Match(rels, "<Relationship\\b(?=[^>]*\\bType=\"[^\"]*/drawing\")[^>]*/>");

            if (m.Success && LibroCalculo.Atributo(m.Value, "Target") is { } t)
            {
                dibujo = EstructuraDeHojas.Absoluta(hoja.Parte, t);
                ridDibujo = LibroCalculo.Atributo(m.Value, "Id");
            }
        }

        string xmlDibujo;
        string relsDibujoTexto;

        if (dibujo is null || partes.Texto(dibujo) is not { } d0)
        {
            // Sin dibujo: uno nuevo, con su relacion desde la hoja y su <drawing r:id> en ella.
            dibujo = Libre(partes, "xl/drawings/drawing", ".xml");
            xmlDibujo = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"" + NsA + "\"></xdr:wsDr>";
            relsDibujoTexto = RelsVacias;
            rels ??= RelsVacias;
            ridDibujo = Siguiente(rels);
            rels = rels.Replace("</Relationships>", "<Relationship Id=\"" + ridDibujo + "\" Type=\"" + RelDibujo + "\" Target=\"" + EstructuraDeHojas.Relativa(hoja.Parte, dibujo) + "\"/></Relationships>");
            partes.Cambiar(relsHoja, rels);
            tipos = ConTipo(tipos, dibujo, TipoDibujo);
            xmlHoja = PonerDibujo(xmlHoja, ridDibujo);
            partes.Cambiar(hoja.Parte, xmlHoja);
        }
        else
        {
            xmlDibujo = d0;
            relsDibujoTexto = partes.Texto(EstructuraDeHojas.RelsDe(dibujo)) ?? RelsVacias;
        }

        // Las graficas que ya estaban: las que la macro borro (o cambio entera) salen del dibujo.
        var siguen = new HashSet<string>(graficas.Where(g => g.ParteDelArchivo is not null && !g.Cambio).Select(g => g.ParteDelArchivo!), StringComparer.OrdinalIgnoreCase);
        var ridsQueSalen = new List<string>();

        foreach (Match rel in Regex.Matches(relsDibujoTexto, "<Relationship\\b(?=[^>]*\\bType=\"[^\"]*/chart\")[^>]*/>"))
        {
            if (LibroCalculo.Atributo(rel.Value, "Target") is { } t && LibroCalculo.Atributo(rel.Value, "Id") is { } id
                && !siguen.Contains(EstructuraDeHojas.Absoluta(dibujo, t)))
            {
                ridsQueSalen.Add(id);
                var parte = EstructuraDeHojas.Absoluta(dibujo, t);
                partes.Borrar(parte);
                partes.Borrar(EstructuraDeHojas.RelsDe(parte));
                tipos = Regex.Replace(tipos, "<Override\\b(?=[^>]*\\bPartName=\"/" + Regex.Escape(parte) + "\")[^>]*/>", string.Empty, RegexOptions.IgnoreCase);
                relsDibujoTexto = relsDibujoTexto.Replace(rel.Value, string.Empty);
            }
        }

        foreach (var id in ridsQueSalen)
        {
            xmlDibujo = Regex.Replace(xmlDibujo, "<xdr:(twoCellAnchor|oneCellAnchor|absoluteAnchor)\\b(?:(?!</xdr:\\1>).)*?r:id=\"" + Regex.Escape(id) + "\"(?:(?!</xdr:\\1>).)*</xdr:\\1>",
                string.Empty, RegexOptions.Singleline);
        }

        // Las nuevas (y las que cambio entera): su parte, su relacion y su marco.
        var idMarco = Regex.Matches(xmlDibujo, "<xdr:cNvPr\\b[^>]*\\bid=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value, Inv)).DefaultIfEmpty(1).Max() + 1;

        foreach (var g in graficas.Where(g => g.ParteDelArchivo is null || g.Cambio))
        {
            var parte = Libre(partes, "xl/charts/chart", ".xml");
            partes.Cambiar(parte, g.Xml(libro, hoja));
            tipos = ConTipo(tipos, parte, TipoGrafica);
            var rid = Siguiente(relsDibujoTexto);
            relsDibujoTexto = relsDibujoTexto.Replace("</Relationships>", "<Relationship Id=\"" + rid + "\" Type=\"" + RelGrafica + "\" Target=\"" + EstructuraDeHojas.Relativa(dibujo, parte) + "\"/></Relationships>");
            xmlDibujo = xmlDibujo.Replace("</xdr:wsDr>", g.Marco(idMarco++, rid) + "</xdr:wsDr>");
            g.ParteDelArchivo = parte;
            g.Cambio = false;
        }

        partes.Cambiar(dibujo, xmlDibujo);
        partes.Cambiar(EstructuraDeHojas.RelsDe(dibujo), relsDibujoTexto);

        if (tipos.Length > 0)
        {
            partes.Cambiar("[Content_Types].xml", tipos);
        }
    }

    private const string RelsVacias = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"></Relationships>";

    private static string Siguiente(string rels) =>
        "rId" + (Regex.Matches(rels, "\\bId=\"rId(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value, Inv)).DefaultIfEmpty(0).Max() + 1).ToString(Inv);

    private static string ConTipo(string tipos, string parte, string tipo) =>
        tipos.Length == 0 || Regex.IsMatch(tipos, "PartName=\"/" + Regex.Escape(parte) + "\"", RegexOptions.IgnoreCase)
            ? tipos
            : tipos.Replace("</Types>", "<Override PartName=\"/" + parte + "\" ContentType=\"" + tipo + "\"/></Types>");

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

    /// <summary>El &lt;drawing r:id&gt; de la hoja, en su lugar del esquema (antes de legacyDrawing, tableParts, extLst...).</summary>
    private static string PonerDibujo(string xml, string rid)
    {
        var nuevo = "<drawing r:id=\"" + rid + "\"/>";

        if (!Regex.IsMatch(xml, "<worksheet\\b[^>]*\\bxmlns:r="))
        {
            xml = Regex.Replace(xml, "<worksheet\\b", "<worksheet xmlns:r=\"" + NsR + "\"");
        }

        foreach (var despues in new[] { "<legacyDrawing", "<legacyDrawingHF", "<drawingHF", "<picture", "<oleObjects", "<controls", "<webPublishItems", "<tableParts", "<extLst", "</worksheet>" })
        {
            var i = xml.IndexOf(despues, StringComparison.Ordinal);

            if (i >= 0)
            {
                return xml[..i] + nuevo + xml[i..];
            }
        }

        return xml;
    }

    /// <summary>El marco de la grafica en el dibujo (xdr:twoCellAnchor con su xdr:graphicFrame).</summary>
    private string Marco(int id, string rid) =>
        "<xdr:twoCellAnchor editAs=\"oneCell\">" +
        "<xdr:from><xdr:col>" + (De.Col - 1).ToString(Inv) + "</xdr:col><xdr:colOff>" + De.DX.ToString(Inv) + "</xdr:colOff><xdr:row>" + (De.Fila - 1).ToString(Inv) + "</xdr:row><xdr:rowOff>" + De.DY.ToString(Inv) + "</xdr:rowOff></xdr:from>" +
        "<xdr:to><xdr:col>" + (A.Col - 1).ToString(Inv) + "</xdr:col><xdr:colOff>" + A.DX.ToString(Inv) + "</xdr:colOff><xdr:row>" + (A.Fila - 1).ToString(Inv) + "</xdr:row><xdr:rowOff>" + A.DY.ToString(Inv) + "</xdr:rowOff></xdr:to>" +
        "<xdr:graphicFrame macro=\"\"><xdr:nvGraphicFramePr><xdr:cNvPr id=\"" + id.ToString(Inv) + "\" name=\"" + SecurityElement.Escape(Nombre) + "\"/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr>" +
        "<xdr:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/></xdr:xfrm>" +
        "<a:graphic><a:graphicData uri=\"" + NsC + "\"><c:chart xmlns:c=\"" + NsC + "\" xmlns:r=\"" + NsR + "\" r:id=\"" + rid + "\"/></a:graphicData></a:graphic>" +
        "</xdr:graphicFrame><xdr:clientData/></xdr:twoCellAnchor>";

    /// <summary>La grafica como c:chartSpace, con las referencias de sus series y sus valores de ahora en la cache.</summary>
    internal string Xml(LibroCalculo libro, HojaCalculo hoja)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n");
        sb.Append("<c:chartSpace xmlns:c=\"").Append(NsC).Append("\" xmlns:a=\"").Append(NsA).Append("\" xmlns:r=\"").Append(NsR).Append("\">");
        sb.Append("<c:roundedCorners val=\"0\"/><c:chart>");

        if (ConTitulo && !string.IsNullOrEmpty(Titulo))
        {
            sb.Append("<c:title>").Append(Rico(Titulo, TamanoTitulo ?? 14, ColorTitulo, negrita: true)).Append("<c:overlay val=\"0\"/></c:title><c:autoTitleDeleted val=\"0\"/>");
        }
        else
        {
            sb.Append("<c:autoTitleDeleted val=\"1\"/>");
        }

        sb.Append("<c:plotArea><c:layout/>");
        var grupo = EsDispersion ? "scatterChart" : EsBarras ? "barChart" : "lineChart";
        sb.Append("<c:").Append(grupo).Append('>');

        if (EsDispersion)
        {
            sb.Append("<c:scatterStyle val=\"").Append(Tipo is 72 or 73 ? "smoothMarker" : "lineMarker").Append("\"/>");
        }
        else if (EsBarras)
        {
            sb.Append("<c:barDir val=\"").Append(Tipo is 57 or 58 or 59 ? "bar" : "col").Append("\"/><c:grouping val=\"clustered\"/>");
        }
        else
        {
            sb.Append("<c:grouping val=\"standard\"/>");
        }

        sb.Append("<c:varyColors val=\"0\"/>");

        for (var i = 0; i < Series.Count; i++)
        {
            Serie(sb, Series[i], i, libro, hoja);
        }

        if (EsBarras)
        {
            sb.Append("<c:gapWidth val=\"150\"/>");
        }
        else if (!EsDispersion)
        {
            sb.Append("<c:marker val=\"1\"/>");
        }

        sb.Append("<c:axId val=\"500000001\"/><c:axId val=\"500000002\"/></c:").Append(grupo).Append('>');

        // Los ejes: en dispersion los dos son de valores (abajo X, a la izquierda Y).
        Eje(sb, EsDispersion ? "valAx" : "catAx", 500000001, 500000002, "b", Ejes[1]);
        Eje(sb, "valAx", 500000002, 500000001, "l", Ejes[2]);
        sb.Append("</c:plotArea>");

        if (ConLeyenda)
        {
            sb.Append("<c:legend><c:legendPos val=\"r\"/><c:overlay val=\"0\"/></c:legend>");
        }

        sb.Append("<c:plotVisOnly val=\"1\"/><c:dispBlanksAs val=\"gap\"/></c:chart></c:chartSpace>");
        return sb.ToString();
    }

    private static string Rico(string texto, double tamano, string? color, bool negrita) =>
        "<c:tx><c:rich><a:bodyPr/><a:lstStyle/>" +
        string.Concat(texto.Replace("\r\n", "\n").Split('\n').Select(renglon =>
            "<a:p><a:pPr><a:defRPr sz=\"" + ((int)Math.Round(tamano * 100)).ToString(Inv) + "\" b=\"" + (negrita ? "1" : "0") + "\"/></a:pPr><a:r><a:rPr lang=\"es-MX\" sz=\"" +
            ((int)Math.Round(tamano * 100)).ToString(Inv) + "\" b=\"" + (negrita ? "1" : "0") + "\">" +
            (color is null ? string.Empty : "<a:solidFill><a:srgbClr val=\"" + color + "\"/></a:solidFill>") + "</a:rPr><a:t>" + SecurityElement.Escape(renglon) + "</a:t></a:r></a:p>")) +
        "</c:rich></c:tx>";

    private static readonly string[] Colores = { "4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47" };

    private void Serie(StringBuilder sb, SerieDeMacro s, int i, LibroCalculo libro, HojaCalculo hoja)
    {
        var tipo = s.Tipo ?? Tipo;
        var sinLinea = s.ConLinea == false || tipo == -4169;
        var color = s.ColorLinea ?? Colores[i % Colores.Length];
        sb.Append("<c:ser><c:idx val=\"").Append(i.ToString(Inv)).Append("\"/><c:order val=\"").Append(i.ToString(Inv)).Append("\"/>");

        if (s.Nombre is not null)
        {
            sb.Append("<c:tx><c:v>").Append(SecurityElement.Escape(s.Nombre)).Append("</c:v></c:tx>");
        }

        sb.Append("<c:spPr>");

        if (EsBarras)
        {
            sb.Append("<a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill>");
        }
        else if (sinLinea)
        {
            sb.Append("<a:ln w=\"19050\"><a:noFill/></a:ln>");
        }
        else
        {
            sb.Append("<a:ln w=\"").Append(((long)Math.Round((s.GrosorLinea ?? 2.25) * 12700)).ToString(Inv)).Append("\" cap=\"rnd\"><a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill><a:round/></a:ln>");
        }

        sb.Append("</c:spPr>");

        if (!EsBarras)
        {
            var conMarcas = s.Marcador is { } mk ? mk != -4142 : tipo is -4169 or 74 or 72 or 65;
            sb.Append("<c:marker>");

            if (!conMarcas)
            {
                sb.Append("<c:symbol val=\"none\"/>");
            }
            else
            {
                var simbolo = s.Marcador switch
                {
                    2 => "diamond",
                    1 => "square",
                    3 => "triangle",
                    -4168 => "x",
                    5 => "star",
                    -4118 => "dot",
                    -4115 => "dash",
                    9 => "plus",
                    _ => "circle",
                };
                var relleno = s.RellenoMarcador ?? color;
                sb.Append("<c:symbol val=\"").Append(simbolo).Append("\"/><c:size val=\"").Append(((int)Math.Clamp(s.TamanoMarcador ?? 5, 2, 72)).ToString(Inv)).Append("\"/>");
                sb.Append("<c:spPr><a:solidFill><a:srgbClr val=\"").Append(relleno).Append("\"/></a:solidFill><a:ln w=\"9525\"><a:solidFill><a:srgbClr val=\"")
                  .Append(s.BordeMarcador ?? relleno).Append("\"/></a:solidFill></a:ln></c:spPr>");
            }

            sb.Append("</c:marker>");
        }

        if (s.Etiquetas || s.EtiquetasDePunto.Count > 0)
        {
            sb.Append("<c:dLbls>");

            foreach (var kv in s.EtiquetasDePunto.OrderBy(kv => kv.Key))
            {
                var punto = kv.Key;
                var texto = kv.Value.Texto;
                var lugar = kv.Value.Lugar;
                sb.Append("<c:dLbl><c:idx val=\"").Append((punto - 1).ToString(Inv)).Append("\"/>");

                if (texto is not null)
                {
                    sb.Append(Rico(texto, 9, null, negrita: true));
                }

                if (lugar is not null)
                {
                    sb.Append("<c:dLblPos val=\"").Append(lugar).Append("\"/>");
                }

                sb.Append("<c:showLegendKey val=\"0\"/><c:showVal val=\"1\"/><c:showCatName val=\"0\"/><c:showSerName val=\"0\"/><c:showPercent val=\"0\"/><c:showBubbleSize val=\"0\"/></c:dLbl>");
            }

            sb.Append("<c:showLegendKey val=\"0\"/><c:showVal val=\"").Append(s.Etiquetas ? "1" : "0").Append("\"/><c:showCatName val=\"0\"/><c:showSerName val=\"0\"/><c:showPercent val=\"0\"/><c:showBubbleSize val=\"0\"/></c:dLbls>");
        }

        var (ex, ey) = EsDispersion ? ("xVal", "yVal") : ("cat", "val");

        if (s.RefX is not null || s.X is not null)
        {
            Valores(sb, ex, s.RefX, s.X, libro, hoja);
        }

        Valores(sb, ey, s.RefY, s.Y ?? new List<double>(), libro, hoja);

        if (EsDispersion)
        {
            sb.Append("<c:smooth val=\"").Append(tipo is 72 or 73 ? "1" : "0").Append("\"/>");
        }

        sb.Append("</c:ser>");
    }

    /// <summary>Los valores de la serie: su referencia y la cache con lo que dan ahora, o una lista fija.</summary>
    private static void Valores(StringBuilder sb, string elemento, string? referencia, List<double>? fijos, LibroCalculo libro, HojaCalculo hoja)
    {
        sb.Append("<c:").Append(elemento).Append('>');

        if (referencia is not null)
        {
            var valores = new List<object?>();

            if (GraficasDeHoja.Referencia(referencia, hoja.Nombre) is { } r && libro.Hoja(r.Hoja) is { } h)
            {
                for (var f = r.Rango.Fila1; f <= r.Rango.Fila2 && valores.Count < 32000; f++)
                {
                    for (var c = r.Rango.Columna1; c <= r.Rango.Columna2 && valores.Count < 32000; c++)
                    {
                        valores.Add(libro.Valor(h.Nombre, f, c));
                    }
                }
            }

            var numeros = valores.All(v => v is null or double or int or long or bool);
            var etiqueta = numeros ? "numRef" : "strRef";
            sb.Append("<c:").Append(etiqueta).Append("><c:f>").Append(SecurityElement.Escape(referencia)).Append("</c:f><c:").Append(numeros ? "numCache" : "strCache").Append('>');

            if (numeros)
            {
                sb.Append("<c:formatCode>General</c:formatCode>");
            }

            sb.Append("<c:ptCount val=\"").Append(valores.Count.ToString(Inv)).Append("\"/>");

            for (var i = 0; i < valores.Count; i++)
            {
                if (valores[i] is null)
                {
                    continue;
                }

                var texto = valores[i] switch
                {
                    double d => d.ToString("R", Inv),
                    bool b => b ? "1" : "0",
                    IFormattable fm => fm.ToString(null, Inv),
                    var o => Convert.ToString(o, Inv) ?? string.Empty,
                };
                sb.Append("<c:pt idx=\"").Append(i.ToString(Inv)).Append("\"><c:v>").Append(SecurityElement.Escape(texto)).Append("</c:v></c:pt>");
            }

            sb.Append("</c:").Append(numeros ? "numCache" : "strCache").Append("></c:").Append(etiqueta).Append('>');
        }
        else
        {
            var lista = fijos ?? new List<double>();
            sb.Append("<c:numLit><c:formatCode>General</c:formatCode><c:ptCount val=\"").Append(lista.Count.ToString(Inv)).Append("\"/>");

            for (var i = 0; i < lista.Count; i++)
            {
                sb.Append("<c:pt idx=\"").Append(i.ToString(Inv)).Append("\"><c:v>").Append(lista[i].ToString("R", Inv)).Append("</c:v></c:pt>");
            }

            sb.Append("</c:numLit>");
        }

        sb.Append("</c:").Append(elemento).Append('>');
    }

    private static void Eje(StringBuilder sb, string tipo, int id, int cruza, string lugar, EjeDeMacro e)
    {
        sb.Append("<c:").Append(tipo).Append("><c:axId val=\"").Append(id.ToString(Inv)).Append("\"/><c:scaling>");

        if (e.Logaritmico)
        {
            sb.Append("<c:logBase val=\"10\"/>");
        }

        sb.Append("<c:orientation val=\"minMax\"/>");

        if (e.Maximo is { } mx)
        {
            sb.Append("<c:max val=\"").Append(mx.ToString("R", Inv)).Append("\"/>");
        }

        if (e.Minimo is { } mn)
        {
            sb.Append("<c:min val=\"").Append(mn.ToString("R", Inv)).Append("\"/>");
        }

        sb.Append("</c:scaling><c:delete val=\"0\"/><c:axPos val=\"").Append(lugar).Append("\"/>");

        if (e.Rejilla)
        {
            sb.Append("<c:majorGridlines><c:spPr><a:ln w=\"9525\"><a:solidFill><a:srgbClr val=\"DCDCDC\"/></a:solidFill></a:ln></c:spPr></c:majorGridlines>");
        }

        if (!string.IsNullOrEmpty(e.Titulo))
        {
            sb.Append("<c:title>").Append(Rico(e.Titulo, 10, null, negrita: true)).Append("<c:overlay val=\"0\"/></c:title>");
        }

        sb.Append("<c:numFmt formatCode=\"").Append(SecurityElement.Escape(e.Formato ?? "General")).Append("\" sourceLinked=\"").Append(e.Formato is null ? "1" : "0").Append("\"/>");
        sb.Append("<c:majorTickMark val=\"out\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"nextTo\"/>");
        sb.Append("<c:crossAx val=\"").Append(cruza.ToString(Inv)).Append("\"/><c:crosses val=\"autoZero\"/>");

        if (tipo == "valAx")
        {
            sb.Append("<c:crossBetween val=\"midCat\"/>");

            if (e.Unidad is { } u && u > 0)
            {
                sb.Append("<c:majorUnit val=\"").Append(u.ToString("R", Inv)).Append("\"/>");
            }
        }
        else
        {
            sb.Append("<c:auto val=\"1\"/><c:lblAlgn val=\"ctr\"/><c:lblOffset val=\"100\"/><c:noMultiLvlLbl val=\"0\"/>");
        }

        sb.Append("</c:").Append(tipo).Append('>');
    }

    /// <summary>Las graficas que trae la hoja en el archivo: su nombre, su parte y su lugar (en celdas).</summary>
    internal static List<GraficaDeMacro> DelArchivo(string ruta, string? parteHoja)
    {
        var res = new List<GraficaDeMacro>();

        if (parteHoja is null)
        {
            return res;
        }

        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Read);

        string? Texto(string parte)
        {
            var e = zip.GetEntry(parte);

            if (e is null)
            {
                return null;
            }

            using var r = new StreamReader(e.Open());
            return r.ReadToEnd();
        }

        if (Texto(EstructuraDeHojas.RelsDe(parteHoja)) is not { } rels)
        {
            return res;
        }

        var md = Regex.Match(rels, "<Relationship\\b(?=[^>]*\\bType=\"[^\"]*/drawing\")[^>]*/>");

        if (!md.Success || LibroCalculo.Atributo(md.Value, "Target") is not { } td)
        {
            return res;
        }

        var dibujo = EstructuraDeHojas.Absoluta(parteHoja, td);

        if (Texto(dibujo) is not { } xml || Texto(EstructuraDeHojas.RelsDe(dibujo)) is not { } relsDibujo)
        {
            return res;
        }

        var destinos = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (Match m in Regex.Matches(relsDibujo, "<Relationship\\b(?=[^>]*\\bType=\"[^\"]*/chart\")[^>]*/>"))
        {
            if (LibroCalculo.Atributo(m.Value, "Id") is { } id && LibroCalculo.Atributo(m.Value, "Target") is { } t)
            {
                destinos[id] = EstructuraDeHojas.Absoluta(dibujo, t);
            }
        }

        foreach (Match anc in Regex.Matches(xml, "<xdr:(twoCellAnchor|oneCellAnchor|absoluteAnchor)\\b.*?</xdr:\\1>", RegexOptions.Singleline))
        {
            var chart = Regex.Match(anc.Value, "<c:chart\\b[^>]*\\br:id=\"([^\"]+)\"");

            if (!chart.Success || !destinos.TryGetValue(chart.Groups[1].Value, out var parte))
            {
                continue;
            }

            int N(string patron) => Regex.Match(anc.Value, patron, RegexOptions.Singleline) is { Success: true } m && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, Inv, out var v) ? v : 0;
            long L(string patron) => Regex.Match(anc.Value, patron, RegexOptions.Singleline) is { Success: true } m && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, Inv, out var v) ? v : 0;
            var nombre = Regex.Match(anc.Value, "<xdr:cNvPr\\b[^>]*\\bname=\"([^\"]*)\"");
            res.Add(new GraficaDeMacro
            {
                Nombre = nombre.Success ? System.Net.WebUtility.HtmlDecode(nombre.Groups[1].Value) : parte,
                ParteDelArchivo = parte,
                De = (N("<xdr:from>.*?<xdr:col>(\\d+)</xdr:col>") + 1, L("<xdr:from>.*?<xdr:colOff>(-?\\d+)</xdr:colOff>"), N("<xdr:from>.*?<xdr:row>(\\d+)</xdr:row>") + 1, L("<xdr:from>.*?<xdr:rowOff>(-?\\d+)</xdr:rowOff>")),
                A = (N("<xdr:to>.*?<xdr:col>(\\d+)</xdr:col>") + 1, L("<xdr:to>.*?<xdr:colOff>(-?\\d+)</xdr:colOff>"), N("<xdr:to>.*?<xdr:row>(\\d+)</xdr:row>") + 1, L("<xdr:to>.*?<xdr:rowOff>(-?\\d+)</xdr:rowOff>")),
            });
        }

        return res;
    }
}
