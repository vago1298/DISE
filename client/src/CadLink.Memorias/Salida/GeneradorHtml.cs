using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  VISTA PREVIA EN HTML
//
//  Pinta el MemoriaArmada como hojas carta con los estilos de la memoria modelo (Arial 12,
//  titulos azul marino en mayusculas) y las tablas de Excel con su formato. Se muestra en el
//  WebView2 de la pestaña «Memorias de cálculo» y se regenera cada vez que cambia algo.
//
//  Las tablas se escalan igual que en el Word (EscalaTabla.Factor), para que lo que se ve aqui sea
//  lo que sale alla.
// ============================================================================

public static class EscalaTabla
{
    /// <summary>Ancho util de una hoja carta con los margenes de la plantilla (1077 twips por lado).</summary>
    public const double AnchoUtilCartaPt = (12240 - (2 * 1077)) / 20.0;

    /// <summary>Lo que se encoge una tabla para caber en el ancho de la pagina (nunca se agranda).</summary>
    public static double Factor(TablaMemoria t, double anchoUtilPt) =>
        t.AnchoTotalPt <= 0 ? 1 : Math.Min(1, anchoUtilPt / t.AnchoTotalPt);

    /// <summary>El tamaño de letra escalado, sin bajar de 4.5 pt (abajo de eso no se lee impreso).</summary>
    public static double Letra(double tamano, double factor) => Math.Max(4.5, Math.Round(tamano * factor * 2, MidpointRounding.AwayFromZero) / 2);
}

public static class GeneradorHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Escribir(MemoriaArmada doc, double anchoUtilPt = EscalaTabla.AnchoUtilCartaPt, bool oscuro = false)
    {
        var sb = new StringBuilder(64 * 1024);
        var d = doc.Datos;

        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>")
          .Append(H(string.IsNullOrWhiteSpace(d.Proyecto) ? "Memoria de cálculo" : d.Proyecto))
          .Append("</title><style>")
          .Append(Css(anchoUtilPt, oscuro))
          .Append("</style></head><body>");

        // ---- portada
        sb.Append("<div class=\"pagina portada\">");
        sb.Append("<p class=\"tit-portada\">MEMORIA DE CÁLCULO</p>");
        sb.Append("<p class=\"proy-portada\">").Append(H(Vacio(d.Proyecto, "(nombre del proyecto)"))).Append("</p>");
        Info(sb, "PROYECTO", d.Proyecto);
        Info(sb, "UBICACIÓN", d.Ubicacion);
        Info(sb, "PROPIETARIO", d.Propietario);
        Info(sb, "CALCULÓ", d.Calculo);
        Info(sb, "FECHA", d.Fecha);

        if (doc.ImagenPortada is { } imgPortada)
        {
            sb.Append("<img class=\"img-portada\" src=\"").Append(H(new Uri(imgPortada).AbsoluteUri)).Append("\" alt=\"\">");
        }

        sb.Append("</div>");

        // ---- indice
        sb.Append("<div class=\"pagina\"><p class=\"tit-indice\">Contenido</p>");

        foreach (var t in doc.Indice)
        {
            sb.Append("<p class=\"toc").Append(t.Nivel.ToString(Inv)).Append("\"><a href=\"#s-").Append(H(t.Id)).Append("\">")
              .Append(H(t.Numero)).Append(t.Nivel == 1 ? ". " : " ").Append(H(t.Texto)).Append("</a></p>");
        }

        if (doc.Figuras.Count > 0)
        {
            sb.Append("<p class=\"tit-indice\" style=\"margin-top:18pt\">ÍNDICE DE FIGURAS</p>");

            foreach (var f in doc.Figuras)
            {
                sb.Append("<p class=\"tocfig\">Fig. ").Append(H(f.Numero)).Append(' ').Append(H(f.Pie)).Append("</p>");
            }
        }

        sb.Append("<p class=\"nota-indice\">Los números de página los pone Word al abrir el documento exportado.</p></div>");

        // ---- cuerpo
        sb.Append("<div class=\"pagina cuerpo\">");
        var primero = true;

        foreach (var b in doc.Cuerpo)
        {
            switch (b)
            {
                case BloqueTitulo t:
                {
                    // La misma paginacion que el Word (GeneradorWord.Titulo): capitulo, seccion y
                    // subseccion abren hoja, salvo la subseccion pegada al titulo de su seccion.
                    var nueva = t.Nivel switch { 1 => !primero, 2 => true, _ => !t.PegadoAlPadre };

                    if (nueva && !primero)
                    {
                        sb.Append("</div><div class=\"pagina cuerpo\">");
                    }

                    if (t.Nivel == 2 && t.Rotulo.Length > 0)
                    {
                        sb.Append("<p class=\"rotulo2\">").Append(H(t.Rotulo)).Append("</p>");
                    }
                    else if (t.Nivel == 3 && nueva && t.Rotulo.Length > 0)
                    {
                        sb.Append("<p class=\"rotulo3\">").Append(H(t.Rotulo)).Append("</p>");
                    }

                    var portada = t.Nivel == 1 && t.Contenido.Count > 0;
                    sb.Append("<h").Append(t.Nivel.ToString(Inv)).Append(" id=\"s-").Append(H(t.Id)).Append('"')
                      .Append(portada ? " class=\"cap\"" : string.Empty).Append('>')
                      .Append(H(t.Completo))
                      .Append("</h").Append(t.Nivel.ToString(Inv)).Append('>');

                    if (portada)
                    {
                        foreach (var (nivel, texto) in t.Contenido)
                        {
                            sb.Append("<p class=\"lista-cap").Append(nivel == 3 ? " n3" : string.Empty).Append("\">").Append(H(texto)).Append(".</p>");
                        }
                    }

                    break;
                }
                case BloqueParrafo p:
                    var clase = p.Tipo switch
                    {
                        TipoParrafo.Subtitulo => "sub",
                        TipoParrafo.Vineta => "vin",
                        TipoParrafo.Centrado => "cen",
                        _ => "par",
                    };
                    sb.Append("<p class=\"").Append(clase).Append("\">").Append(H(p.Texto)).Append("</p>");
                    break;
                case BloqueImagen im:
                    sb.Append("<figure><img src=\"").Append(H(new Uri(im.Ruta).AbsoluteUri)).Append("\" alt=\"\">")
                      .Append("<figcaption>Fig. ").Append(H(im.Numero)).Append(' ').Append(H(im.Pie)).Append("</figcaption></figure>");
                    break;
                case BloqueTabla bt:
                    if (bt.SaltoAntes)
                    {
                        sb.Append("<div class=\"salto\" title=\"Salto de página\"></div>");
                    }

                    sb.Append("<div class=\"origen\">").Append(H(bt.Libro)).Append(" · hoja «").Append(H(bt.Tabla.Hoja))
                      .Append("» · ").Append(H(bt.Tabla.Rango.ToString())).Append("</div>");
                    Tabla(sb, bt.Tabla, anchoUtilPt);
                    break;
                case BloqueAviso a:
                    sb.Append("<div class=\"aviso\">⚠ ").Append(H(a.Texto)).Append("</div>");
                    break;
            }

            primero = false;
        }

        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    /// <summary>
    /// Una hoja de calculo sola, a su tamaño real (sin encoger), para la pestaña «Hojas de
    /// cálculo»: es lo que se ve mientras se calcula en Excel, con los valores en vivo.
    /// </summary>
    public static string Hoja(TablaMemoria? tabla, string titulo, string? aviso, bool oscuro)
    {
        var sb = new StringBuilder(64 * 1024);
        var fondo = oscuro ? "#1e1f22" : "#e9ebee";
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(H(titulo)).Append("</title><style>")
          .Append("html,body{margin:0;background:").Append(fondo).Append(";}")
          .Append("body{padding:14px;font-family:Segoe UI,Arial,sans-serif;}")
          .Append(".hoja{background:#fff;display:inline-block;padding:12px;box-shadow:0 1px 4px rgba(0,0,0,.35);}")
          .Append(".aviso{background:#fff4ce;border:1px solid #e0b100;color:#5c4400;padding:6px 8px;margin:0 0 10px 0;font-size:12px;}")
          .Append("table.xl{border-collapse:collapse;table-layout:fixed;}")
          .Append("table.xl td{overflow:hidden;white-space:nowrap;padding:0 1.5pt;line-height:1.15;}")
          .Append("</style></head><body>");

        if (!string.IsNullOrEmpty(aviso))
        {
            sb.Append("<div class=\"aviso\">").Append(H(aviso)).Append("</div>");
        }

        sb.Append("<div class=\"hoja\">");

        if (tabla is null || tabla.Filas.Count == 0)
        {
            sb.Append("<p>La hoja está vacía.</p>");
        }
        else
        {
            Tabla(sb, tabla, double.MaxValue);
        }

        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    private static string Vacio(string s, string reemplazo) => string.IsNullOrWhiteSpace(s) ? reemplazo : s;

    private static void Info(StringBuilder sb, string etiqueta, string valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        sb.Append("<p class=\"info\">").Append(H(etiqueta)).Append(": ").Append(H(valor)).Append("</p>");
    }

    public static void Tabla(StringBuilder sb, TablaMemoria t, double anchoUtilPt)
    {
        var k = EscalaTabla.Factor(t, anchoUtilPt);

        sb.Append("<table class=\"xl\" style=\"width:").Append(Pt(t.AnchoTotalPt * k)).Append("\"><colgroup>");

        foreach (var a in t.AnchosPt)
        {
            sb.Append("<col style=\"width:").Append(Pt(a * k)).Append("\">");
        }

        sb.Append("</colgroup>");

        foreach (var fila in t.Filas)
        {
            sb.Append("<tr style=\"height:").Append(Pt(fila.AltoPt * k)).Append("\">");

            foreach (var c in fila.Celdas)
            {
                if (c is null)
                {
                    continue;
                }

                var e = c.Estilo;
                sb.Append("<td");

                if (c.ColSpan > 1)
                {
                    sb.Append(" colspan=\"").Append(c.ColSpan.ToString(Inv)).Append('"');
                }

                if (c.RowSpan > 1)
                {
                    sb.Append(" rowspan=\"").Append(c.RowSpan.ToString(Inv)).Append('"');
                }

                sb.Append(" style=\"");
                sb.Append("font-family:'").Append(H(e.Fuente.Replace("'", string.Empty))).Append("',Arial,sans-serif;");
                sb.Append("font-size:").Append(Pt(EscalaTabla.Letra(e.TamanoPt, k))).Append(';');

                if (e.Negrita)
                {
                    sb.Append("font-weight:bold;");
                }

                if (e.Cursiva)
                {
                    sb.Append("font-style:italic;");
                }

                if (e.Subrayado || e.Tachado)
                {
                    sb.Append("text-decoration:").Append(e.Subrayado ? "underline " : string.Empty).Append(e.Tachado ? "line-through" : string.Empty).Append(';');
                }

                var color = c.ColorFormato ?? e.ColorTexto;

                if (color != "000000")
                {
                    sb.Append("color:#").Append(color).Append(';');
                }

                if (e.Relleno is { } r)
                {
                    sb.Append("background:#").Append(r).Append(';');
                }

                sb.Append("text-align:").Append(c.Alineacion).Append(';');
                sb.Append("vertical-align:").Append(e.VerticalCelda switch { "top" => "top", "center" => "middle", _ => "bottom" }).Append(';');

                if (e.Ajustar)
                {
                    sb.Append("white-space:pre-wrap;");
                }

                if (e.Sangria > 0)
                {
                    sb.Append("padding-left:").Append(Pt((e.Sangria * 7) * k)).Append(';');
                }

                Borde(sb, "left", e.Izquierdo, k);
                Borde(sb, "top", e.Arriba, k);
                Borde(sb, "right", c.Derecho, k);
                Borde(sb, "bottom", c.Abajo, k);
                sb.Append("\">");

                var texto = H(c.Texto).Replace("\n", "<br>");

                if (e.Vertical == "superscript")
                {
                    texto = "<sup>" + texto + "</sup>";
                }
                else if (e.Vertical == "subscript")
                {
                    texto = "<sub>" + texto + "</sub>";
                }

                sb.Append(texto).Append("</td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</table>");

        if (t.Recortada)
        {
            sb.Append("<div class=\"aviso\">La hoja sigue: se muestran los primeros ").Append(TablaDeHoja.MaximoFilas.ToString(Inv))
              .Append(" renglones.</div>");
        }
    }

    private static void Borde(StringBuilder sb, string lado, BordeExcel b, double k)
    {
        if (!b.Hay)
        {
            return;
        }

        var estilo = b.Estilo switch
        {
            "double" => "double",
            "dotted" or "hair" => "dotted",
            "dashed" or "mediumDashed" or "dashDot" or "dashDotDot" or "mediumDashDot" or "mediumDashDotDot" or "slantDashDot" => "dashed",
            _ => "solid",
        };

        var grueso = b.Estilo == "double" ? 2.0 : Math.Max(0.5, b.GruesoPt * Math.Max(k, 0.6));
        sb.Append("border-").Append(lado).Append(':').Append(Pt(grueso)).Append(' ').Append(estilo).Append(" #").Append(b.Color).Append(';');
    }

    private static string Pt(double v) => v.ToString("0.##", Inv) + "pt";

    private static string H(string s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Css(double anchoUtilPt, bool oscuro)
    {
        var fondo = oscuro ? "#1e1f22" : "#e9ebee";
        var pagina = 612; // carta: 8.5 in = 612 pt
        var margen = (pagina - anchoUtilPt) / 2;

        return $@"
html,body{{margin:0;background:{fondo};}}
body{{padding:18px 0;font-family:Arial,Helvetica,sans-serif;font-size:12pt;color:#000;}}
.pagina{{background:#fff;width:{Pt(anchoUtilPt)};min-height:200pt;margin:0 auto 18px auto;padding:54pt {Pt(margen)};box-shadow:0 1px 4px rgba(0,0,0,.35);}}
.portada{{min-height:640pt;}}
.tit-portada{{text-align:center;font-weight:bold;font-size:36pt;margin:12pt 0 0 0;}}
.proy-portada{{text-align:center;font-weight:bold;font-size:18pt;margin:0 0 24pt 0;}}
.img-portada{{display:block;margin:12pt auto 0 auto;max-width:323pt;max-height:337pt;opacity:.95;}}
h1.cap{{margin-top:180pt;}}
.lista-cap{{text-align:right;margin:0 192pt 3pt 0;color:#002060;font-weight:bold;font-size:18pt;}}
.lista-cap.n3{{font-size:14pt;}}
.rotulo2{{font-weight:bold;margin:0 0 14pt 85pt;text-indent:-50pt;}}
.rotulo3{{font-weight:bold;text-align:center;margin:0 0 10pt 0;}}
h2{{text-align:center;}}
.info{{text-align:center;font-weight:bold;margin:6pt 68pt;line-height:1.5;}}
.tit-indice{{color:#2F5496;font-size:16pt;margin:0 0 10pt 0;}}
.toc1{{color:#800000;font-weight:bold;text-transform:uppercase;font-size:14pt;margin:10pt 0 0 0;}}
.toc2{{margin:3pt 0 0 18pt;text-transform:uppercase;font-size:11pt;}}
.toc3{{margin:2pt 0 0 36pt;font-size:10.5pt;}}
.tocfig{{margin:2pt 0 0 0;font-size:11pt;}}
.toc1 a,.toc2 a,.toc3 a{{color:inherit;text-decoration:none;}}
.toc1 a:hover,.toc2 a:hover,.toc3 a:hover{{text-decoration:underline;}}
.nota-indice{{color:#888;font-size:9pt;font-style:italic;margin-top:24pt;}}
h1{{color:#002060;font-size:22pt;text-transform:uppercase;margin:12pt 0 6pt 0;}}
h2{{color:#002060;font-size:20pt;text-transform:uppercase;margin:12pt 0 6pt 0;line-height:1.5;}}
h3{{color:#1F3763;font-size:16pt;margin:12pt 0 4pt 0;line-height:1.5;}}
.par{{text-align:justify;margin:0 0 8pt 0;}}
.sub{{font-weight:bold;margin:12pt 0 6pt 0;}}
.vin{{text-align:justify;margin:0 0 4pt 36pt;text-indent:-14pt;}}
.vin::before{{content:'•';display:inline-block;width:14pt;}}
.cen{{text-align:center;margin:0 0 6pt 0;}}
figure{{margin:12pt 0;text-align:center;}}
figure img{{max-width:100%;max-height:640pt;}}
figcaption{{font-style:italic;margin-top:4pt;}}
.origen{{font-size:8pt;color:#8a8a8a;margin:10pt 0 2pt 0;font-family:Segoe UI,Arial,sans-serif;}}
.salto{{border-top:2px dashed #b9c3d6;margin:18pt -{Pt(margen)} 8pt -{Pt(margen)};}}
.aviso{{background:#fff4ce;border:1px solid #e0b100;color:#5c4400;padding:6pt 8pt;margin:8pt 0;font-size:10pt;font-family:Segoe UI,Arial,sans-serif;}}
table.xl{{border-collapse:collapse;table-layout:fixed;margin:0 auto 6pt auto;}}
table.xl td{{overflow:hidden;white-space:nowrap;padding:0 1.5pt;line-height:1.15;}}
";
    }
}
