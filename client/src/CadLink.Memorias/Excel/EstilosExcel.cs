using System.Globalization;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  ESTILOS DE UN LIBRO DE EXCEL (xl/styles.xml + xl/theme/theme1.xml)
//
//  Cada celda guarda un indice «s» a la lista cellXfs; cada xf junta una fuente, un relleno,
//  un borde, un formato de numero y una alineacion. Aqui se resuelve todo eso a un
//  EstiloCelda con colores ya en RGB, para que la vista previa y el Word no tengan que
//  saber nada de temas, tintes ni paletas indexadas.
// ============================================================================

/// <summary>Un borde de un lado: su estilo de Excel («thin», «medium», «double»...) y su color.</summary>
public readonly record struct BordeExcel(string Estilo, string Color)
{
    public bool Hay => !string.IsNullOrEmpty(Estilo) && Estilo != "none";

    /// <summary>Grueso en puntos, aproximado al que dibuja Excel.</summary>
    public double GruesoPt => Estilo switch
    {
        "hair" => 0.25,
        "thin" or "dotted" or "dashed" or "dashDot" or "dashDotDot" => 0.5,
        "medium" or "mediumDashed" or "mediumDashDot" or "mediumDashDotDot" or "slantDashDot" => 1.0,
        "thick" => 1.5,
        "double" => 1.5,
        _ => 0.5,
    };
}

/// <summary>El estilo ya resuelto de una celda.</summary>
public sealed record EstiloCelda
{
    public string Fuente { get; init; } = "Calibri";
    public double TamanoPt { get; init; } = 11;
    public bool Negrita { get; init; }
    public bool Cursiva { get; init; }
    public bool Subrayado { get; init; }
    public bool Tachado { get; init; }
    /// <summary>«superscript», «subscript» o vacio.</summary>
    public string Vertical { get; init; } = string.Empty;
    /// <summary>Color del texto, «RRGGBB».</summary>
    public string ColorTexto { get; init; } = "000000";
    /// <summary>Color de relleno «RRGGBB», o null si la celda no tiene relleno.</summary>
    public string? Relleno { get; init; }
    public BordeExcel Izquierdo { get; init; }
    public BordeExcel Derecho { get; init; }
    public BordeExcel Arriba { get; init; }
    public BordeExcel Abajo { get; init; }
    /// <summary>«general», «left», «center», «right», «justify», «centerContinuous», «fill», «distributed».</summary>
    public string Horizontal { get; init; } = "general";
    /// <summary>«top», «center», «bottom» (el de omision de Excel), «justify», «distributed».</summary>
    public string VerticalCelda { get; init; } = "bottom";
    public bool Ajustar { get; init; }
    public int Sangria { get; init; }
    public int Rotacion { get; init; }
    public string FormatoNumero { get; init; } = "General";

    public static readonly EstiloCelda PorOmision = new();
}

public sealed class EstilosExcel
{
    private readonly List<EstiloCelda> _xfs = new();

    private EstilosExcel() { }

    public EstiloCelda Estilo(int indice) =>
        indice >= 0 && indice < _xfs.Count ? _xfs[indice] : _xfs.Count > 0 ? _xfs[0] : EstiloCelda.PorOmision;

    public int Cantidad => _xfs.Count;

    /// <summary>
    /// Los 12 colores del tema del libro, «RRGGBB», en el orden de Excel: lt1, dk1, lt2, dk2,
    /// accent1..accent6, hlink, folHlink (los de las graficas: accent1 es la primera serie).
    /// </summary>
    public IReadOnlyList<string> ColoresDelTema { get; private set; } = Array.Empty<string>();

    /// <summary>Lee los estilos. Si falta alguna parte, se usan los de omision de Excel.</summary>
    public static EstilosExcel Leer(XDocument? estilos, XDocument? tema)
    {
        var res = new EstilosExcel();
        var colores = ColoresTema(tema);
        res.ColoresDelTema = colores;

        if (estilos?.Root is null)
        {
            res._xfs.Add(EstiloCelda.PorOmision);
            return res;
        }

        XNamespace m = estilos.Root.Name.Namespace;
        var indexados = PaletaIndexada(estilos.Root.Element(m + "colors")?.Element(m + "indexedColors"), m);

        var formatos = new Dictionary<int, string>();

        foreach (var nf in estilos.Root.Element(m + "numFmts")?.Elements(m + "numFmt") ?? Enumerable.Empty<XElement>())
        {
            if (int.TryParse((string?)nf.Attribute("numFmtId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                formatos[id] = (string?)nf.Attribute("formatCode") ?? "General";
            }
        }

        var fuentes = new List<(string Nombre, double Tam, bool B, bool I, bool U, bool S, string Vert, string Color)>();

        foreach (var f in estilos.Root.Element(m + "fonts")?.Elements(m + "font") ?? Enumerable.Empty<XElement>())
        {
            var nombre = (string?)f.Element(m + "name")?.Attribute("val") ?? "Calibri";
            var tam = Numero((string?)f.Element(m + "sz")?.Attribute("val"), 11);
            var u = f.Element(m + "u");
            fuentes.Add((
                nombre,
                tam,
                Activo(f.Element(m + "b")),
                Activo(f.Element(m + "i")),
                u is not null && (string?)u.Attribute("val") != "none",
                Activo(f.Element(m + "strike")),
                (string?)f.Element(m + "vertAlign")?.Attribute("val") ?? string.Empty,
                Color(f.Element(m + "color"), colores, indexados) ?? "000000"));
        }

        var rellenos = new List<string?>();

        foreach (var f in estilos.Root.Element(m + "fills")?.Elements(m + "fill") ?? Enumerable.Empty<XElement>())
        {
            var p = f.Element(m + "patternFill");
            var tipo = (string?)p?.Attribute("patternType") ?? "none";

            if (p is null || tipo == "none")
            {
                // Un degradado se aproxima con su primer color: mejor eso que nada.
                var g = f.Element(m + "gradientFill")?.Elements(m + "stop").FirstOrDefault()?.Element(m + "color");
                rellenos.Add(g is null ? null : Color(g, colores, indexados));
                continue;
            }

            // En «solid» el color es el fgColor. En las tramas (gray125, darkGrid...) se usa
            // tambien el fgColor: la trama no se puede copiar a Word celda por celda, y el color
            // de la trama es el que el ojo ve.
            var c = Color(p.Element(m + "fgColor"), colores, indexados)
                    ?? (tipo == "solid" ? null : Color(p.Element(m + "bgColor"), colores, indexados));

            // gray125 sin color es el relleno de reserva que Excel pone siempre en el indice 1.
            rellenos.Add(tipo == "gray125" && p.Element(m + "fgColor") is null ? null : c);
        }

        var bordes = new List<(BordeExcel I, BordeExcel D, BordeExcel A, BordeExcel B)>();

        foreach (var b in estilos.Root.Element(m + "borders")?.Elements(m + "border") ?? Enumerable.Empty<XElement>())
        {
            BordeExcel Lado(string nombre)
            {
                var e = b.Element(m + nombre);

                if (e is null)
                {
                    return default;
                }

                var est = (string?)e.Attribute("style") ?? string.Empty;
                return new BordeExcel(est, Color(e.Element(m + "color"), colores, indexados) ?? "000000");
            }

            var izq = Lado("left");
            var der = Lado("right");

            // Excel 2010+ escribe «start»/«end» en algunos libros en lugar de left/right.
            if (!izq.Hay)
            {
                izq = Lado("start");
            }

            if (!der.Hay)
            {
                der = Lado("end");
            }

            bordes.Add((izq, der, Lado("top"), Lado("bottom")));
        }

        foreach (var xf in estilos.Root.Element(m + "cellXfs")?.Elements(m + "xf") ?? Enumerable.Empty<XElement>())
        {
            var fId = Entero(xf.Attribute("fontId"));
            var rId = Entero(xf.Attribute("fillId"));
            var bId = Entero(xf.Attribute("borderId"));
            var nId = Entero(xf.Attribute("numFmtId"));
            var al = xf.Element(m + "alignment");

            var fuente = fId < fuentes.Count ? fuentes[fId] : ("Calibri", 11d, false, false, false, false, string.Empty, "000000");
            var borde = bId < bordes.Count ? bordes[bId] : default;

            res._xfs.Add(new EstiloCelda
            {
                Fuente = fuente.Item1,
                TamanoPt = fuente.Item2,
                Negrita = fuente.Item3,
                Cursiva = fuente.Item4,
                Subrayado = fuente.Item5,
                Tachado = fuente.Item6,
                Vertical = fuente.Item7,
                ColorTexto = fuente.Item8,
                Relleno = rId < rellenos.Count ? rellenos[rId] : null,
                Izquierdo = borde.I,
                Derecho = borde.D,
                Arriba = borde.A,
                Abajo = borde.B,
                Horizontal = (string?)al?.Attribute("horizontal") ?? "general",
                VerticalCelda = (string?)al?.Attribute("vertical") ?? "bottom",
                Ajustar = Activo(al?.Attribute("wrapText")) || Activo(al?.Attribute("shrinkToFit")),
                Sangria = Entero(al?.Attribute("indent")),
                Rotacion = Entero(al?.Attribute("textRotation")),
                FormatoNumero = formatos.TryGetValue(nId, out var cod) ? cod : FormatosIntegrados(nId),
            });
        }

        if (res._xfs.Count == 0)
        {
            res._xfs.Add(EstiloCelda.PorOmision);
        }

        return res;
    }

    private static bool Activo(XElement? e) =>
        e is not null && (string?)e.Attribute("val") is null or "1" or "true";

    private static bool Activo(XAttribute? a) => (string?)a is "1" or "true";

    private static int Entero(XAttribute? a) =>
        int.TryParse((string?)a, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static double Numero(string? s, double omision) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : omision;

    /// <summary>Los formatos de numero integrados de Excel, los que no vienen escritos en el libro.</summary>
    public static string FormatosIntegrados(int id) => id switch
    {
        1 => "0",
        2 => "0.00",
        3 => "#,##0",
        4 => "#,##0.00",
        5 => "$#,##0;-$#,##0",
        6 => "$#,##0;[Red]-$#,##0",
        7 => "$#,##0.00;-$#,##0.00",
        8 => "$#,##0.00;[Red]-$#,##0.00",
        9 => "0%",
        10 => "0.00%",
        11 => "0.00E+00",
        12 => "# ?/?",
        13 => "# ??/??",
        14 => "dd/mm/yyyy",
        15 => "d-mmm-yy",
        16 => "d-mmm",
        17 => "mmm-yy",
        18 => "h:mm AM/PM",
        19 => "h:mm:ss AM/PM",
        20 => "h:mm",
        21 => "h:mm:ss",
        22 => "dd/mm/yyyy h:mm",
        37 => "#,##0 ;(#,##0)",
        38 => "#,##0 ;[Red](#,##0)",
        39 => "#,##0.00;(#,##0.00)",
        40 => "#,##0.00;[Red](#,##0.00)",
        45 => "mm:ss",
        46 => "[h]:mm:ss",
        47 => "mm:ss.0",
        48 => "##0.0E+0",
        49 => "@",
        _ => "General",
    };

    // ------------------------------------------------------------------ colores

    /// <summary>
    /// Los colores del tema en el orden en que los cuenta Excel: 0 = lt1, 1 = dk1, 2 = lt2,
    /// 3 = dk2, 4..9 = accent1..6, 10 = hlink, 11 = folHlink. En el XML del tema vienen
    /// como dk1, lt1, dk2, lt2...: los dos primeros pares van al reves, y es un error clasico.
    /// </summary>
    private static List<string> ColoresTema(XDocument? tema)
    {
        var porOmision = new List<string>
        {
            "FFFFFF", "000000", "E7E6E6", "44546A", "4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47", "0563C1", "954F72",
        };

        var esquema = tema?.Root?.Descendants().FirstOrDefault(e => e.Name.LocalName == "clrScheme");

        if (esquema is null)
        {
            return porOmision;
        }

        string? De(string nombre)
        {
            var e = esquema.Elements().FirstOrDefault(x => x.Name.LocalName == nombre);
            var c = e?.Elements().FirstOrDefault();

            return c?.Name.LocalName switch
            {
                "srgbClr" => (string?)c.Attribute("val"),
                "sysClr" => (string?)c.Attribute("lastClr") ?? ((string?)c.Attribute("val") == "window" ? "FFFFFF" : "000000"),
                _ => null,
            };
        }

        var orden = new[] { "lt1", "dk1", "lt2", "dk2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink" };
        var lista = new List<string>();

        for (var i = 0; i < orden.Length; i++)
        {
            lista.Add((De(orden[i]) ?? porOmision[i]).ToUpperInvariant());
        }

        return lista;
    }

    private static List<string> PaletaIndexada(XElement? propia, XNamespace m)
    {
        if (propia is not null)
        {
            var l = propia.Elements(m + "rgbColor")
                .Select(e => Argb((string?)e.Attribute("rgb")) ?? "000000")
                .ToList();

            if (l.Count > 0)
            {
                return l;
            }
        }

        return Paleta.ToList();
    }

    /// <summary>La paleta indexada clasica de Excel (indices 0 a 63).</summary>
    private static readonly string[] Paleta =
    {
        "000000", "FFFFFF", "FF0000", "00FF00", "0000FF", "FFFF00", "FF00FF", "00FFFF",
        "000000", "FFFFFF", "FF0000", "00FF00", "0000FF", "FFFF00", "FF00FF", "00FFFF",
        "800000", "008000", "000080", "808000", "800080", "008080", "C0C0C0", "808080",
        "9999FF", "993366", "FFFFCC", "CCFFFF", "660066", "FF8080", "0066CC", "CCCCFF",
        "000080", "FF00FF", "FFFF00", "00FFFF", "800080", "800000", "008080", "0000FF",
        "00CCFF", "CCFFFF", "CCFFCC", "FFFF99", "99CCFF", "FF99CC", "CC99FF", "FFCC99",
        "3366FF", "33CCCC", "99CC00", "FFCC00", "FF9900", "FF6600", "666699", "969696",
        "003366", "339966", "003300", "333300", "993300", "993366", "333399", "333333",
    };

    private static string? Argb(string? argb)
    {
        if (string.IsNullOrEmpty(argb))
        {
            return null;
        }

        return (argb.Length == 8 ? argb[2..] : argb).ToUpperInvariant();
    }

    /// <summary>Un elemento color de Excel (rgb, theme + tint, indexed o auto) a «RRGGBB».</summary>
    private static string? Color(XElement? e, List<string> tema, List<string> indexados)
    {
        if (e is null)
        {
            return null;
        }

        string? baseColor = null;

        if ((string?)e.Attribute("rgb") is { } rgb)
        {
            baseColor = Argb(rgb);
        }
        else if (int.TryParse((string?)e.Attribute("theme"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var t))
        {
            baseColor = t >= 0 && t < tema.Count ? tema[t] : null;
        }
        else if (int.TryParse((string?)e.Attribute("indexed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ix))
        {
            // 64 = color del sistema para el texto (negro), 65 = para el fondo (blanco).
            baseColor = ix == 64 ? "000000" : ix == 65 ? "FFFFFF" : ix >= 0 && ix < indexados.Count ? indexados[ix] : null;
        }
        else if (Activo(e.Attribute("auto")))
        {
            baseColor = "000000";
        }

        if (baseColor is null)
        {
            return null;
        }

        var tinte = Numero((string?)e.Attribute("tint"), 0);
        return tinte == 0 ? baseColor : Tenir(baseColor, tinte);
    }

    /// <summary>
    /// Aplica el «tint» de Excel: aclara (tinte &gt; 0) u oscurece (tinte &lt; 0) la luminosidad
    /// en el espacio HLS, que es como lo hace Excel.
    /// </summary>
    public static string Tenir(string rrggbb, double tinte)
    {
        if (rrggbb.Length != 6)
        {
            return rrggbb;
        }

        var r = Convert.ToInt32(rrggbb[..2], 16) / 255.0;
        var g = Convert.ToInt32(rrggbb.Substring(2, 2), 16) / 255.0;
        var b = Convert.ToInt32(rrggbb.Substring(4, 2), 16) / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        double h = 0, s = 0;

        if (max != min)
        {
            var d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);

            if (max == r)
            {
                h = ((g - b) / d) + (g < b ? 6 : 0);
            }
            else if (max == g)
            {
                h = ((b - r) / d) + 2;
            }
            else
            {
                h = ((r - g) / d) + 4;
            }

            h /= 6;
        }

        l = tinte < 0 ? l * (1 + tinte) : (l * (1 - tinte)) + tinte;
        l = Math.Clamp(l, 0, 1);

        double R, G, B;

        if (s == 0)
        {
            R = G = B = l;
        }
        else
        {
            var q = l < 0.5 ? l * (1 + s) : l + s - (l * s);
            var p = (2 * l) - q;
            R = Hue(p, q, h + (1.0 / 3));
            G = Hue(p, q, h);
            B = Hue(p, q, h - (1.0 / 3));
        }

        return string.Concat(
            ((int)Math.Round(R * 255)).ToString("X2", CultureInfo.InvariantCulture),
            ((int)Math.Round(G * 255)).ToString("X2", CultureInfo.InvariantCulture),
            ((int)Math.Round(B * 255)).ToString("X2", CultureInfo.InvariantCulture));
    }

    private static double Hue(double p, double q, double t)
    {
        if (t < 0)
        {
            t += 1;
        }

        if (t > 1)
        {
            t -= 1;
        }

        if (t < 1.0 / 6)
        {
            return p + ((q - p) * 6 * t);
        }

        if (t < 0.5)
        {
            return q;
        }

        if (t < 2.0 / 3)
        {
            return p + ((q - p) * ((2.0 / 3) - t) * 6);
        }

        return p;
    }
}
