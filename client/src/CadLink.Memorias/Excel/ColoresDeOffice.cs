using System.Globalization;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LOS COLORES DE DRAWINGML (FORMAS, CUADROS DE TEXTO Y GRAFICAS DE LOS LIBROS)
//
//  Las graficas (GraficasDeHoja) y los dibujos de la hoja (DibujosDeHoja) dicen sus colores
//  igual: un elemento de color (srgbClr «C55A11», schemeClr «accent1» del tema, sysClr
//  «windowText», prstClr «black», scrgbClr en porcentajes lineales, hslClr) seguido de sus
//  modificadores, que Office aplica en el orden en que vienen:
//    - lumMod / lumOff (lo que pone Excel en «Más oscuro 25 %» o «Más claro 40 %»): sobre la
//      luminosidad en HSL, como Office;
//    - shade / tint: mezcla con negro o con blanco («un tint de 10 % es 10 % del color y 90 % de
//      blanco», dice la norma), en RGB lineal, como lo hace Office (y LibreOffice al leerlo);
//    - satMod / satOff, hueMod / hueOff, comp, inv, gray;
//    - alpha / alphaMod / alphaOff: la opacidad, que va aparte (fill-opacity en el SVG).
//  «phClr» es el color que pone la referencia del estilo de la forma (xdr:style): el lnRef o el
//  fillRef con su color, sobre el estilo del tema.
//
//  Antes cada grafica resolvia aqui solo lumMod/lumOff/shade/tint en HSL (GraficasDeHoja.Color);
//  ahora las dos partes usan este mismo, y GraficasDeHoja.Color da lo mismo que antes para lo que
//  traen las graficas de los libros (lumMod y lumOff; ninguna usa shade ni tint).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un color resuelto: «RRGGBB» y su opacidad (1 = opaco).</summary>
public readonly record struct ColorOffice(string Rgb, double Alfa)
{
    public static readonly ColorOffice Negro = new("000000", 1);
}

public static class ColoresDeOffice
{
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // El orden en que Excel cuenta los colores del tema (EstilosExcel.ColoresDelTema): lt1, dk1,
    // lt2, dk2, accent1..6, hlink, folHlink. En las hojas de calculo bg1 = lt1 y tx1 = dk1.
    private static readonly Dictionary<string, int> Esquema = new(StringComparer.Ordinal)
    {
        ["bg1"] = 0, ["lt1"] = 0, ["tx1"] = 1, ["dk1"] = 1, ["bg2"] = 2, ["lt2"] = 2, ["tx2"] = 3, ["dk2"] = 3,
        ["accent1"] = 4, ["accent2"] = 5, ["accent3"] = 6, ["accent4"] = 7, ["accent5"] = 8, ["accent6"] = 9,
        ["hlink"] = 10, ["folHlink"] = 11,
    };

    // Los colores con nombre de DrawingML (prstClr) que se ven en libros de ingenieria; los demas
    // nombres no se entienden (el color queda sin resolver, como antes).
    private static readonly Dictionary<string, string> Nombrados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["black"] = "000000", ["white"] = "FFFFFF", ["red"] = "FF0000", ["green"] = "008000", ["blue"] = "0000FF",
        ["yellow"] = "FFFF00", ["cyan"] = "00FFFF", ["aqua"] = "00FFFF", ["magenta"] = "FF00FF", ["fuchsia"] = "FF00FF",
        ["gray"] = "808080", ["grey"] = "808080", ["dkGray"] = "A9A9A9", ["ltGray"] = "D3D3D3", ["silver"] = "C0C0C0",
        ["maroon"] = "800000", ["navy"] = "000080", ["olive"] = "808000", ["purple"] = "800080", ["teal"] = "008080",
        ["orange"] = "FFA500", ["brown"] = "A52A2A", ["lime"] = "00FF00", ["pink"] = "FFC0CB", ["gold"] = "FFD700",
        ["dkBlue"] = "00008B", ["dkRed"] = "8B0000", ["dkGreen"] = "006400", ["ltBlue"] = "ADD8E6", ["ltGreen"] = "90EE90",
    };

    /// <summary>Es un elemento de color de DrawingML.</summary>
    public static bool EsColor(XElement e) =>
        e.Name.Namespace == A && e.Name.LocalName is "srgbClr" or "schemeClr" or "sysClr" or "prstClr" or "scrgbClr" or "hslClr";

    /// <summary>
    /// El color que lleva dentro un elemento (a:solidFill, a:lnRef, a:fillRef, a:fontRef, a:fgClr...):
    /// su primer hijo de color con sus modificadores. null si no trae color o no se entiende.
    /// </summary>
    public static ColorOffice? De(XElement? contenedor, IReadOnlyList<string> tema, ColorOffice? phClr = null) =>
        contenedor?.Elements().FirstOrDefault(EsColor) is { } c ? Leer(c, tema, phClr) : null;

    /// <summary>Un elemento de color (srgbClr, schemeClr...) con sus modificadores.</summary>
    public static ColorOffice? Leer(XElement c, IReadOnlyList<string> tema, ColorOffice? phClr = null)
    {
        double r, g, b;
        var alfa = 1.0;

        switch (c.Name.LocalName)
        {
            case "srgbClr":
                if (!Hex((string?)c.Attribute("val"), out r, out g, out b))
                {
                    return null;
                }

                break;
            case "schemeClr":
                var val = (string?)c.Attribute("val") ?? string.Empty;

                if (val == "phClr")
                {
                    if (phClr is not { } ph || !Hex(ph.Rgb, out r, out g, out b))
                    {
                        return null;
                    }

                    alfa = ph.Alfa;
                }
                else if (!Esquema.TryGetValue(val, out var i) || i >= tema.Count || !Hex(tema[i], out r, out g, out b))
                {
                    return null;
                }

                break;
            case "sysClr":
                var sys = (string?)c.Attribute("lastClr")
                          ?? ((string?)c.Attribute("val") is "window" or "menu" or "btnFace" or "highlightText" ? "FFFFFF" : "000000");

                if (!Hex(sys, out r, out g, out b))
                {
                    return null;
                }

                break;
            case "prstClr":
                if (!Nombrados.TryGetValue((string?)c.Attribute("val") ?? string.Empty, out var hex) || !Hex(hex, out r, out g, out b))
                {
                    return null;
                }

                break;
            case "scrgbClr":
                // Porcentajes en RGB lineal (scRGB): se pasan a sRGB.
                r = Srgb(Porcentaje(c, "r"));
                g = Srgb(Porcentaje(c, "g"));
                b = Srgb(Porcentaje(c, "b"));
                break;
            case "hslClr":
                (r, g, b) = DeHsl(Numero(c, "hue") / 21600000.0, Porcentaje(c, "sat"), Porcentaje(c, "lum"));
                break;
            default:
                return null;
        }

        foreach (var m in c.Elements())
        {
            var v = Numero(m, "val") / 100000.0;

            switch (m.Name.LocalName)
            {
                case "lumMod":
                case "lumOff":
                case "satMod":
                case "satOff":
                case "hueMod":
                case "hueOff":
                {
                    var (h, s, l) = AHsl(r, g, b);

                    switch (m.Name.LocalName)
                    {
                        case "lumMod":
                            l *= v;
                            break;
                        case "lumOff":
                            l += v;
                            break;
                        case "satMod":
                            s *= v;
                            break;
                        case "satOff":
                            s += v;
                            break;
                        case "hueMod":
                            h *= v;
                            break;
                        default:
                            // hueOff viene en 60 000 avos de grado, no en porcentaje.
                            h += Numero(m, "val") / 21600000.0;
                            break;
                    }

                    h -= Math.Floor(h);
                    (r, g, b) = DeHsl(h, Math.Clamp(s, 0, 1), Math.Clamp(l, 0, 1));
                    break;
                }
                case "shade":
                    r = Srgb(Lineal(r) * v);
                    g = Srgb(Lineal(g) * v);
                    b = Srgb(Lineal(b) * v);
                    break;
                case "tint":
                    r = Srgb(1 - (1 - Lineal(r)) * v);
                    g = Srgb(1 - (1 - Lineal(g)) * v);
                    b = Srgb(1 - (1 - Lineal(b)) * v);
                    break;
                case "comp":
                {
                    var (h, s, l) = AHsl(r, g, b);
                    (r, g, b) = DeHsl((h + 0.5) % 1, s, l);
                    break;
                }
                case "inv":
                    (r, g, b) = (1 - r, 1 - g, 1 - b);
                    break;
                case "gray":
                    var gris = 0.3 * r + 0.59 * g + 0.11 * b;
                    (r, g, b) = (gris, gris, gris);
                    break;
                case "alpha":
                    alfa = v;
                    break;
                case "alphaMod":
                    alfa *= v;
                    break;
                case "alphaOff":
                    alfa += v;
                    break;
            }
        }

        return new ColorOffice(Hex(r, g, b), Math.Clamp(alfa, 0, 1));
    }

    // ------------------------------------------------------------------ HSL (el de Office)

    /// <summary>«RRGGBB» a (tono, saturacion, luminosidad), cada uno de 0 a 1.</summary>
    internal static (double H, double S, double L) Hsl(string rgb)
    {
        Hex(rgb, out var r, out var g, out var b);
        return AHsl(r, g, b);
    }

    /// <summary>(tono, saturacion, luminosidad) a «RRGGBB».</summary>
    internal static string Rgb(double h, double s, double l)
    {
        var (r, g, b) = DeHsl(h, s, l);
        return Hex(r, g, b);
    }

    private static (double H, double S, double L) AHsl(double r, double g, double b)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;

        if (max - min < 1e-12)
        {
            return (0, 0, l);
        }

        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        var h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h / 6, s, l);
    }

    private static (double R, double G, double B) DeHsl(double h, double s, double l)
    {
        double Canal(double p, double q, double t)
        {
            t = t < 0 ? t + 1 : t > 1 ? t - 1 : t;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }

        if (s < 1e-12)
        {
            return (l, l, l);
        }

        var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        var p = 2 * l - q;
        return (Canal(p, q, h + 1 / 3.0), Canal(p, q, h), Canal(p, q, h - 1 / 3.0));
    }

    // ------------------------------------------------------------------ sRGB y RGB lineal

    private static double Lineal(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

    private static double Srgb(double c)
    {
        c = Math.Clamp(c, 0, 1);
        return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
    }

    // ------------------------------------------------------------------ lectura

    private static bool Hex(string? rgb, out double r, out double g, out double b)
    {
        r = g = b = 0;

        if (rgb is null || rgb.Length != 6 || !int.TryParse(rgb, NumberStyles.HexNumber, Inv, out var n))
        {
            return false;
        }

        r = ((n >> 16) & 0xFF) / 255.0;
        g = ((n >> 8) & 0xFF) / 255.0;
        b = (n & 0xFF) / 255.0;
        return true;
    }

    private static string Hex(double r, double g, double b) =>
        string.Concat(new[] { r, g, b }.Select(x => ((int)Math.Round(Math.Clamp(x, 0, 1) * 255)).ToString("X2", Inv)));

    private static double Numero(XElement e, string atributo) =>
        double.TryParse((string?)e.Attribute(atributo), NumberStyles.Float, Inv, out var v) ? v : 0;

    // Los porcentajes de DrawingML: «50000» o, en libros de otros programas, «50%».
    private static double Porcentaje(XElement e, string atributo)
    {
        var t = (string?)e.Attribute(atributo) ?? "0";
        return t.EndsWith('%')
            ? (double.TryParse(t.TrimEnd('%'), NumberStyles.Float, Inv, out var p) ? p / 100 : 0)
            : (double.TryParse(t, NumberStyles.Float, Inv, out var v) ? v / 100000.0 : 0);
    }
}
