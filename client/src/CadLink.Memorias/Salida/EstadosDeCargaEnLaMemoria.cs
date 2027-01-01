using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Memorias.Vista3D;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  2.1.2 ESTADOS DE CARGA Y COMBINACIONES: LAS TABLAS DE ETABS EN LA MEMORIA (RONDA 26)
//
//  «En 2.1.2 pon mis estados de carga y combinaciones de ETABS o SAP en Word así como viene mi memoria de cálculo de ejemplo, revísalo
//  bien». En la memoria modelo (Casa Thania Ramos), 2.1.2 es la tabla «TABLE:  Load Combination Definitions» que ETABS exporta a
//  Excel, pegada como imagen: el renglon del titulo en turquesa (33CCCC), el de los encabezados («Name», «Load Name») en amarillo
//  (FFFF00), en negritas y centrados, el de las unidades en amarillo y vacio, y los renglones con una rejilla gris muy clara (E0E0E0),
//  todo en Aptos Narrow de 11 pt, sin pie ni titulo aparte.
//
//  Aqui van como tablas de Word (no como imagen: se leen, se buscan y se parten en las hojas que hagan falta, con los tres renglones de
//  arriba repetidos en cada hoja: tblHeader) con ese mismo formato, una por cada cosa que lee «Agregar vistas del modelo» (Vista3D/
//  CargasDelModelo, modelo\cargas.json):
//    TABLE:  Load Pattern Definitions       Name | Type | Self Weight Multiplier
//    TABLE:  Load Case Definitions          Name | Type
//    TABLE:  Load Combination Definitions   Name | Load Name | SF | Type   (un renglon por termino, como en ETABS y en la memoria
//                                           modelo: el nombre de la combinacion se repite en cada uno)
//  Las dos primeras columnas de la de combinaciones son las de la memoria modelo; el factor (SF) y el tipo son las de ETABS que ella
//  ocultaba: sin el factor la combinacion no dice nada. La vista previa las pinta igual (Html) y repite los encabezados al partirlas.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una tabla de ETABS en la memoria (2.1.2): su titulo, sus columnas con su ancho y sus renglones.</summary>
public sealed record BloqueTablaDelModelo(string Titulo, IReadOnlyList<string> Columnas, IReadOnlyList<double> AnchosPt, IReadOnlyList<IReadOnlyList<string>> Filas,
    IReadOnlyList<bool> ALaDerecha) : Bloque
{
    /// <summary>Lleva un renglon en blanco antes (la segunda tabla y las que siguen).</summary>
    public bool EspacioAntes { get; init; }
}

/// <summary>Las tablas de 2.1.2 y como se escriben (ver el encabezado del archivo).</summary>
public static class EstadosDeCargaEnLaMemoria
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>La letra de las tablas, la de la exportacion de ETABS a Excel de la memoria modelo.</summary>
    public const string Letra = "Aptos Narrow";

    /// <summary>Su tamaño, en medios puntos (11 pt).</summary>
    public const int MediosPuntos = 22;

    public const string ColorTitulo = "33CCCC";

    public const string ColorEncabezado = "FFFF00";

    public const string ColorRejilla = "E0E0E0";

    public const string ColorRejillaEncabezado = "C0C0C0";

    /// <summary>La clave de la seccion 2.1.2 (EditorMemoria.Nueva).</summary>
    public const string Seccion = "combinaciones";

    /// <summary>Un factor o un multiplicador como lo escribe ETABS («1», «1.1», «0.3»).</summary>
    public static string Numero(double v) => Math.Round(v, 4) is var r && r == 0 ? "0" : r.ToString("0.####", Inv);

    /// <summary>Las tablas de 2.1.2 (las que tienen algo).</summary>
    public static List<BloqueTablaDelModelo> Tablas(CargasDelModelo c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var res = new List<BloqueTablaDelModelo>();

        if (c.Patrones.Count > 0)
        {
            res.Add(new BloqueTablaDelModelo("TABLE:  Load Pattern Definitions", new[] { "Name", "Type", "Self Weight Multiplier" }, new[] { 190.0, 150, 130 },
                c.Patrones.Select(p => (IReadOnlyList<string>)new[] { p.Nombre, p.Tipo, p.PesoPropio is { } m ? Numero(m) : string.Empty }).ToList(),
                new[] { false, false, true }));
        }

        if (c.Casos.Count > 0)
        {
            res.Add(new BloqueTablaDelModelo("TABLE:  Load Case Definitions", new[] { "Name", "Type" }, new[] { 220.0, 170 },
                c.Casos.Select(x => (IReadOnlyList<string>)new[] { x.Nombre, x.Tipo }).ToList(), new[] { false, false }));
        }

        if (c.Combinaciones.Count > 0)
        {
            var filas = new List<IReadOnlyList<string>>();

            foreach (var k in c.Combinaciones)
            {
                if (k.Terminos.Count == 0)
                {
                    filas.Add(new[] { k.Nombre, string.Empty, string.Empty, k.Tipo });
                }

                filas.AddRange(k.Terminos.Select(t => (IReadOnlyList<string>)new[] { k.Nombre, t.Nombre, Numero(t.Factor), k.Tipo }));
            }

            res.Add(new BloqueTablaDelModelo("TABLE:  Load Combination Definitions", new[] { "Name", "Load Name", "SF", "Type" }, new[] { 170.0, 170, 50, 90 },
                filas, new[] { false, false, true, false }));
        }

        for (var i = 1; i < res.Count; i++)
        {
            res[i] = res[i] with { EspacioAntes = true };
        }

        return res;
    }

    // ------------------------------------------------------------------ el Word

    private static string T(string s) => WebUtility.HtmlEncode(s ?? string.Empty).Replace("&#39;", "'", StringComparison.Ordinal);

    /// <summary>
    /// La tabla de Word, centrada y sin pasar del ancho util: los tres renglones de arriba (titulo, encabezados y unidades) se repiten en
    /// cada hoja (tblHeader) y van pegados al primer renglon (keepNext); ningun renglon se parte entre dos hojas (cantSplit).
    /// </summary>
    public static void Word(StringBuilder sb, BloqueTablaDelModelo t, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(sb);
        ArgumentNullException.ThrowIfNull(t);
        var total = t.AnchosPt.Sum();
        var k = total > anchoUtilPt ? anchoUtilPt / total : 1;
        var anchos = t.AnchosPt.Select(a => (int)Math.Round(a * k * 20)).ToList();

        sb.Append("<w:tbl><w:tblPr><w:tblW w:w=\"").Append(anchos.Sum().ToString(Inv)).Append("\" w:type=\"dxa\"/><w:jc w:val=\"center\"/>")
          .Append("<w:tblLayout w:type=\"fixed\"/><w:tblCellMar><w:top w:w=\"0\" w:type=\"dxa\"/><w:left w:w=\"45\" w:type=\"dxa\"/>")
          .Append("<w:bottom w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"45\" w:type=\"dxa\"/></w:tblCellMar>")
          .Append("<w:tblLook w:val=\"0000\" w:firstRow=\"0\" w:lastRow=\"0\" w:firstColumn=\"0\" w:lastColumn=\"0\" w:noHBand=\"1\" w:noVBand=\"1\"/></w:tblPr><w:tblGrid>");

        foreach (var a in anchos)
        {
            sb.Append("<w:gridCol w:w=\"").Append(a.ToString(Inv)).Append("\"/>");
        }

        sb.Append("</w:tblGrid>");

        // El titulo, en una celda de todo el ancho.
        Renglon(sb, true, new[] { (t.Titulo, anchos.Sum(), t.AnchosPt.Count) }, ColorTitulo, ColorRejillaEncabezado, true, "left", true);
        Renglon(sb, true, t.Columnas.Select((c, i) => (c, anchos[i], 1)).ToArray(), ColorEncabezado, ColorRejillaEncabezado, true, "center", true);
        Renglon(sb, true, t.Columnas.Select((_, i) => (string.Empty, anchos[i], 1)).ToArray(), ColorEncabezado, ColorRejillaEncabezado, false, "center", true);

        for (var f = 0; f < t.Filas.Count; f++)
        {
            var fila = t.Filas[f];
            sb.Append("<w:tr><w:trPr><w:cantSplit/></w:trPr>");

            for (var i = 0; i < anchos.Count; i++)
            {
                Celda(sb, i < fila.Count ? fila[i] : string.Empty, anchos[i], 1, null, ColorRejilla, false, t.ALaDerecha[i] ? "right" : "left", f == 0);
            }

            sb.Append("</w:tr>");
        }

        sb.Append("</w:tbl>");
    }

    private static void Renglon(StringBuilder sb, bool encabezado, IReadOnlyList<(string Texto, int Ancho, int Span)> celdas, string relleno, string rejilla,
        bool negrita, string jc, bool pegado)
    {
        sb.Append("<w:tr><w:trPr><w:cantSplit/>").Append(encabezado ? "<w:tblHeader/>" : string.Empty).Append("</w:trPr>");

        foreach (var (texto, ancho, span) in celdas)
        {
            Celda(sb, texto, ancho, span, relleno, rejilla, negrita, jc, pegado);
        }

        sb.Append("</w:tr>");
    }

    private static void Celda(StringBuilder sb, string texto, int ancho, int span, string? relleno, string rejilla, bool negrita, string jc, bool pegado)
    {
        sb.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(ancho.ToString(Inv)).Append("\" w:type=\"dxa\"/>");

        if (span > 1)
        {
            sb.Append("<w:gridSpan w:val=\"").Append(span.ToString(Inv)).Append("\"/>");
        }

        sb.Append("<w:tcBorders>");

        foreach (var lado in new[] { "top", "left", "bottom", "right" })
        {
            sb.Append("<w:").Append(lado).Append(" w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"").Append(rejilla).Append("\"/>");
        }

        sb.Append("</w:tcBorders>");

        if (relleno is not null)
        {
            sb.Append("<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"").Append(relleno).Append("\"/>");
        }

        sb.Append("<w:vAlign w:val=\"bottom\"/></w:tcPr><w:p><w:pPr>").Append(pegado ? "<w:keepNext/>" : string.Empty)
          .Append("<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/><w:ind w:left=\"0\" w:right=\"0\" w:firstLine=\"0\"/><w:jc w:val=\"")
          .Append(jc).Append("\"/></w:pPr>");

        if (texto.Length > 0)
        {
            sb.Append("<w:r><w:rPr><w:rFonts w:ascii=\"").Append(Letra).Append("\" w:hAnsi=\"").Append(Letra).Append("\" w:cs=\"").Append(Letra).Append("\"/>")
              .Append(negrita ? "<w:b/><w:bCs/>" : string.Empty).Append("<w:color w:val=\"000000\"/><w:sz w:val=\"").Append(MediosPuntos.ToString(Inv))
              .Append("\"/><w:szCs w:val=\"").Append(MediosPuntos.ToString(Inv)).Append("\"/></w:rPr><w:t xml:space=\"preserve\">").Append(T(texto)).Append("</w:t></w:r>");
        }

        sb.Append("</w:p></w:tc>");
    }

    // ------------------------------------------------------------------ la vista previa

    /// <summary>La misma tabla en la vista previa: los tres renglones de arriba en su thead (la paginacion los repite al partirla).</summary>
    public static string Html(BloqueTablaDelModelo t, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(t);
        var total = t.AnchosPt.Sum();
        var k = total > anchoUtilPt ? anchoUtilPt / total : 1;
        string Pt(double v) => Math.Round(v, 2).ToString("0.##", Inv) + "pt";
        var sb = new StringBuilder(1024 + (t.Filas.Count * 160));
        sb.Append("<table class=\"csi\"").Append(t.EspacioAntes ? " style=\"margin-top:13pt\"" : string.Empty).Append("><colgroup>");

        foreach (var a in t.AnchosPt)
        {
            sb.Append("<col style=\"width:").Append(Pt(a * k)).Append("\">");
        }

        sb.Append("</colgroup><thead><tr class=\"csi-tit\"><td colspan=\"").Append(t.Columnas.Count.ToString(Inv)).Append("\">").Append(T(t.Titulo)).Append("</td></tr>")
          .Append("<tr class=\"csi-enc\">");

        foreach (var c in t.Columnas)
        {
            sb.Append("<td>").Append(T(c)).Append("</td>");
        }

        sb.Append("</tr><tr class=\"csi-uni\">").Append(string.Concat(t.Columnas.Select(_ => "<td></td>"))).Append("</tr></thead><tbody>");

        foreach (var f in t.Filas)
        {
            sb.Append("<tr>");

            for (var i = 0; i < t.Columnas.Count; i++)
            {
                sb.Append(t.ALaDerecha[i] ? "<td class=\"num\">" : "<td>").Append(T(i < f.Count ? f[i] : string.Empty)).Append("</td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    /// <summary>El CSS de las tablas en la vista previa.</summary>
    public const string Css =
        "table.csi{border-collapse:collapse;table-layout:fixed;margin:0 auto;font-family:'Aptos Narrow','Arial Narrow',Calibri,Arial,sans-serif;font-size:11pt;color:#000;}" +
        "table.csi td{border:0.5pt solid #E0E0E0;padding:0 2.25pt;line-height:1.2;white-space:nowrap;overflow:hidden;text-align:left;}" +
        "table.csi td.num{text-align:right;}" +
        "table.csi tr.csi-tit td{background:#33CCCC;font-weight:bold;border-color:#C0C0C0;}" +
        "table.csi tr.csi-enc td{background:#FFFF00;font-weight:bold;text-align:center;border-color:#C0C0C0;}" +
        "table.csi tr.csi-uni td{background:#FFFF00;border-color:#C0C0C0;height:14.5pt;}";
}
