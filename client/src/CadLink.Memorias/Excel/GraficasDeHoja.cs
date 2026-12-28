using System.Globalization;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LAS GRAFICAS DE UNA HOJA, COMO LAS DEFINE EL LIBRO (xl/charts/chartN.xml)
//
//  Para dibujarlas en la app de la hoja (AppDeHoja) en vivo, con los valores que calcula
//  CadLink: no se usa la imagen de Excel ni los valores guardados en la grafica (los de la
//  ultima vez que Excel la dibujo), sino de que celdas sale cada serie. Asi, al cambiar la zona
//  o el suelo del espectro, la grafica cambia al momento, como en Excel.
//
//  De cada grafica se lee lo que se necesita para dibujarla igual: el tipo (dispersion, lineas,
//  barras o area), el titulo, cada serie (su nombre o la celda del nombre, el rango de X o de
//  categorias, el de Y, su color, el grueso de la linea, si lleva linea y sus marcadores: figura,
//  tamaño, relleno y borde) y los dos ejes (titulo, minimo, maximo, escala logaritmica, formato de
//  numero). Los colores del tema («accent1», «tx2», con lumMod/lumOff) se pasan a RGB con el tema
//  del libro. Las series de solo puntos de los libros nuevos (las demandas) no llevan linea
//  («<a:ln><a:noFill/></a:ln>») y su color es el de su marcador (c:marker/c:spPr).
// ============================================================================

/// <summary>Una serie: de donde salen sus valores y como se dibuja.</summary>
/// <remarks>
/// «Color» es el de la linea (o el del marcador en una serie de solo puntos). Las series de solo
/// puntos (las demandas de los libros nuevos, Grafica de tools/hojas_ntc/libro.py) llevan
/// «&lt;a:ln&gt;&lt;a:noFill/&gt;&lt;/a:ln&gt;»: Linea es false y el color sale del marcador.
/// </remarks>
public sealed record SerieDeGrafica(
    string Nombre, string? RefNombre, string? RefX, string RefY, string Color, double AnchoPt, bool Marcadores)
{
    /// <summary>Lleva linea; false si la serie dice «sin linea» (a:ln con a:noFill).</summary>
    public bool Linea { get; init; } = true;

    /// <summary>El relleno del marcador (c:marker/c:spPr), «RRGGBB», o null para el de la serie.</summary>
    public string? ColorMarcador { get; init; }

    /// <summary>El borde del marcador (c:marker/c:spPr/a:ln), «RRGGBB», o null sin borde.</summary>
    public string? BordeMarcador { get; init; }

    /// <summary>El tamaño del marcador (c:marker/c:size), puntos; 5 si no lo dice, como Excel.</summary>
    public double TamanoMarcador { get; init; } = 5;

    /// <summary>La figura del marcador (c:marker/c:symbol): circle, square, diamond, triangle...</summary>
    public string Simbolo { get; init; } = "circle";
}

/// <summary>Un eje: titulo, escala y formato de sus numeros.</summary>
public sealed record EjeDeGrafica(string Titulo, double? Minimo, double? Maximo, bool Logaritmico, string? Formato, bool Oculto)
{
    public static readonly EjeDeGrafica Vacio = new(string.Empty, null, null, false, null, false);
}

/// <summary>
/// Una grafica de la hoja. «Tipo»: dispersion, lineas, barras o area. «Celdas»: las que tapa en
/// la hoja (para saber en que apartado va). «Leyenda»: t, b, l, r o null si no lleva.
/// </summary>
public sealed record GraficaExcel(string Nombre, RangoCeldas Celdas, string Tipo, string Titulo,
    IReadOnlyList<SerieDeGrafica> Series, EjeDeGrafica EjeX, EjeDeGrafica EjeY, string? Leyenda);

public static class GraficasDeHoja
{
    private static readonly XNamespace C = "http://schemas.openxmlformats.org/drawingml/2006/chart";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Lee una grafica (chartN.xml). null si no es una que se sepa dibujar.</summary>
    public static GraficaExcel? Leer(XDocument d, string nombre, RangoCeldas celdas, IReadOnlyList<string> tema)
    {
        var chart = d.Root?.Element(C + "chart");
        var plot = chart?.Element(C + "plotArea");

        if (chart is null || plot is null)
        {
            return null;
        }

        // El primer grupo que se sabe dibujar; las series de los demas grupos del mismo tipo
        // tambien (una grafica combinada de lineas y dispersion se dibuja como la primera).
        var grupos = plot.Elements().Where(e => e.Name.LocalName is "scatterChart" or "lineChart" or "barChart" or "areaChart").ToList();

        if (grupos.Count == 0)
        {
            return null;
        }

        var tipo = grupos[0].Name.LocalName switch
        {
            "scatterChart" => "dispersion",
            "barChart" => "barras",
            "areaChart" => "area",
            _ => "lineas",
        };

        var estilo = (string?)grupos[0].Element(C + "scatterStyle")?.Attribute("val") ?? string.Empty;
        var series = new List<SerieDeGrafica>();
        var indice = 0;

        foreach (var g in grupos)
        {
            foreach (var s in g.Elements(C + "ser"))
            {
                var idx = int.TryParse((string?)s.Element(C + "idx")?.Attribute("val"), NumberStyles.Integer, Inv, out var i) ? i : indice;
                indice++;
                var (nombreSerie, refNombre) = Texto(s.Element(C + "tx"));
                var refX = Ref(s.Element(C + "xVal") ?? s.Element(C + "cat"));
                var refY = Ref(s.Element(C + "yVal") ?? s.Element(C + "val"));

                if (refY is null)
                {
                    continue;
                }

                var spPr = s.Element(C + "spPr");
                var linea = spPr?.Element(A + "ln");

                // «<a:ln><a:noFill/></a:ln>»: sin linea (una serie de solo puntos). El color de sus
                // puntos es el del marcador: c:marker/c:spPr, con su borde y su tamaño.
                var sinLinea = linea?.Element(A + "noFill") is not null;
                var marcador = s.Element(C + "marker");
                var spMarcador = marcador?.Element(C + "spPr");
                var colorMarcador = Color(spMarcador?.Element(A + "solidFill"), tema);
                var bordeMarcador = Color(spMarcador?.Element(A + "ln")?.Element(A + "solidFill"), tema);
                var color = Color(linea?.Element(A + "solidFill"), tema)
                            ?? Color(spPr?.Element(A + "solidFill"), tema)
                            ?? (sinLinea ? colorMarcador : null)
                            ?? ColorAutomatico(idx, tema);
                var ancho = double.TryParse((string?)linea?.Attribute("w"), NumberStyles.Float, Inv, out var w) ? w / 12700.0 : 2.25;
                var tamano = double.TryParse((string?)marcador?.Element(C + "size")?.Attribute("val"), NumberStyles.Float, Inv, out var tm) ? tm : 5;

                // Marcadores: los de la serie; si no dice, los del estilo de la grafica (dispersion
                // «lineMarker» y «smoothMarker», y las de lineas, los llevan; «smooth»/«line» no).
                var simbolo = (string?)marcador?.Element(C + "symbol")?.Attribute("val");
                var marcadores = simbolo is null
                    ? tipo == "lineas" || estilo is "lineMarker" or "smoothMarker" or "marker"
                    : simbolo != "none";
                series.Add(new SerieDeGrafica(nombreSerie.Length > 0 ? nombreSerie : $"Serie {series.Count + 1}", refNombre, refX, refY,
                    color, Math.Clamp(ancho, 0.5, 6), marcadores && tipo is "dispersion" or "lineas")
                {
                    // En barras y areas la «linea» es el borde: siempre se pinta su relleno.
                    Linea = !sinLinea || tipo is "barras" or "area",
                    ColorMarcador = colorMarcador,
                    BordeMarcador = bordeMarcador,
                    TamanoMarcador = Math.Clamp(tamano, 2, 72),
                    Simbolo = simbolo is null or "none" or "auto" ? "circle" : simbolo,
                });
            }
        }

        if (series.Count == 0)
        {
            return null;
        }

        // Los ejes: en dispersion los dos son de valores (abajo = X, a la izquierda = Y); en las
        // demas, el de categorias es X.
        var ejes = plot.Elements().Where(e => e.Name.LocalName is "valAx" or "catAx" or "dateAx").ToList();
        string? Pos(XElement e) => (string?)e.Element(C + "axPos")?.Attribute("val");
        var ejeX = tipo == "dispersion"
            ? ejes.FirstOrDefault(e => e.Name.LocalName == "valAx" && Pos(e) is "b" or "t") ?? ejes.FirstOrDefault()
            : ejes.FirstOrDefault(e => e.Name.LocalName is "catAx" or "dateAx") ?? ejes.FirstOrDefault(e => Pos(e) is "b" or "t");
        var ejeY = ejes.FirstOrDefault(e => !ReferenceEquals(e, ejeX) && e.Name.LocalName == "valAx");

        var borrado = (string?)chart.Element(C + "autoTitleDeleted")?.Attribute("val") is "1" or "true";
        var titulo = chart.Element(C + "title") is { } t ? Texto(t.Element(C + "tx")).Texto : string.Empty;

        if (titulo.Length == 0 && !borrado && chart.Element(C + "title") is not null && series.Count == 1)
        {
            // Sin texto propio, Excel pone el nombre de la unica serie.
            titulo = series[0].Nombre;
        }

        var leyenda = chart.Element(C + "legend") is { } l ? (string?)l.Element(C + "legendPos")?.Attribute("val") ?? "r" : null;
        return new GraficaExcel(nombre, celdas, tipo, borrado ? string.Empty : titulo, series, Eje(ejeX), Eje(ejeY), leyenda);
    }

    private static EjeDeGrafica Eje(XElement? e)
    {
        if (e is null)
        {
            return EjeDeGrafica.Vacio;
        }

        var esc = e.Element(C + "scaling");
        double? Num(string n) =>
            double.TryParse((string?)esc?.Element(C + n)?.Attribute("val"), NumberStyles.Float, Inv, out var v) ? v : null;
        var titulo = e.Element(C + "title") is { } t ? Texto(t.Element(C + "tx")).Texto : string.Empty;
        var formato = (string?)e.Element(C + "numFmt")?.Attribute("formatCode");
        return new EjeDeGrafica(titulo, Num("min"), Num("max"), esc?.Element(C + "logBase") is not null,
            formato is null or "General" ? null : formato, (string?)e.Element(C + "delete")?.Attribute("val") is "1" or "true");
    }

    /// <summary>El texto de un c:tx (enriquecido, una referencia con su ultimo valor, o fijo) y la referencia, si la hay.</summary>
    private static (string Texto, string? Ref) Texto(XElement? tx)
    {
        if (tx is null)
        {
            return (string.Empty, null);
        }

        if (tx.Element(C + "strRef") is { } sr)
        {
            var cache = string.Concat(sr.Descendants(C + "v").Select(v => v.Value));
            return (cache.Trim(), (string?)sr.Element(C + "f"));
        }

        if (tx.Element(C + "rich") is { } rich)
        {
            // Un parrafo por renglon.
            var parrafos = rich.Elements(A + "p").Select(p => string.Concat(p.Descendants(A + "t").Select(x => x.Value)));
            return (string.Join(" ", parrafos.Where(p => p.Length > 0)).Trim(), null);
        }

        return (string.Concat(tx.Descendants(C + "v").Select(v => v.Value)).Trim(), null);
    }

    private static string? Ref(XElement? e) =>
        e is null ? null : (string?)(e.Element(C + "numRef") ?? e.Element(C + "strRef") ?? e.Element(C + "multiLvlStrRef"))?.Element(C + "f");

    // ------------------------------------------------------------------ colores

    /// <summary>
    /// Un a:solidFill a «RRGGBB» (srgbClr, schemeClr, sysClr o prstClr con sus modificadores:
    /// lumMod/lumOff, shade, tint...), o null. Lo resuelve ColoresDeOffice, el mismo de los dibujos
    /// de la hoja; la opacidad no cuenta en las graficas.
    /// </summary>
    public static string? Color(XElement? relleno, IReadOnlyList<string> tema) => ColoresDeOffice.De(relleno, tema)?.Rgb;

    /// <summary>El color que Excel da a la serie «idx» cuando no trae uno: accent1..6, y despues mas oscuros.</summary>
    public static string ColorAutomatico(int idx, IReadOnlyList<string> tema)
    {
        var baseColor = tema.Count >= 10 ? tema[4 + (Math.Abs(idx) % 6)] : "4472C4";
        var vuelta = Math.Abs(idx) / 6;

        if (vuelta == 0)
        {
            return baseColor.ToUpperInvariant();
        }

        var (h, s, l) = ColoresDeOffice.Hsl(baseColor);
        return ColoresDeOffice.Rgb(h, s, Math.Clamp(l * (vuelta % 2 == 1 ? 0.6 : 1.3), 0, 1));
    }

    // ------------------------------------------------------------------ referencias

    /// <summary>
    /// «'ESPECTRO (ER) MOC 2015'!$B$19:$B$1019» → (hoja, rango). Sin hoja, la de la grafica. null si
    /// no es un rango (un nombre definido, una matriz fija).
    /// </summary>
    public static (string Hoja, RangoCeldas Rango)? Referencia(string? formula, string hojaPorOmision)
    {
        if (string.IsNullOrWhiteSpace(formula))
        {
            return null;
        }

        var f = formula.Trim().TrimStart('=').Trim('(', ')');
        var hoja = hojaPorOmision;
        var i = f.LastIndexOf('!');

        if (i > 0)
        {
            hoja = f[..i];

            if (hoja.Length >= 2 && hoja[0] == '\'' && hoja[^1] == '\'')
            {
                hoja = hoja[1..^1].Replace("''", "'");
            }

            f = f[(i + 1)..];
        }

        return RangoCeldas.TryParse(f.Replace("$", string.Empty), out var r) ? (hoja, r) : null;
    }
}
