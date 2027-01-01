using System.Globalization;
using System.Text;
using System.Xml;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  EL SVG DE UNA ESCENA 2D
//
//  Escribe la escena tal cual, una primitiva por elemento, para las pruebas y para exportar el
//  dibujo. El fondo va en un rectángulo aparte y las primitivas dentro de <g id="primitivas">, en el
//  orden de pintado: así se pueden contar y comparar con la escena.
//
//  Los textos se colocan por su línea base, que se calcula con las medidas de Segoe UI
//  (MedidasDeTexto): es lo único que el SVG no sabe hacer igual que WPF sin medir la letra.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>El escritor SVG de una escena 2D.</summary>
public static class SvgDeEscena
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El SVG de la escena: un documento XML completo, en píxeles.</summary>
    public static string Escribir(Escena2D escena)
    {
        ArgumentNullException.ThrowIfNull(escena);
        var sb = new StringBuilder(256 + (escena.Primitivas.Count * 120));
        var w = N(escena.Ancho);
        var h = N(escena.Alto);
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(w).Append("\" height=\"").Append(h)
          .Append("\" viewBox=\"0 0 ").Append(w).Append(' ').Append(h)
          .Append("\" font-family=\"Segoe UI, Arial, Helvetica, sans-serif\">\n");
        sb.Append("<rect id=\"fondo\" x=\"0\" y=\"0\" width=\"").Append(w).Append("\" height=\"").Append(h).Append('"');
        Relleno(sb, escena.Fondo);
        sb.Append("/>\n<g id=\"primitivas\">\n");

        foreach (var p in escena.Primitivas)
        {
            Elemento(sb, p);
            sb.Append('\n');
        }

        sb.Append("</g>\n</svg>\n");
        return sb.ToString();
    }

    private static void Elemento(StringBuilder sb, Primitiva p)
    {
        switch (p)
        {
            case Poligono g:
                sb.Append("<polygon");
                Clase(sb, p);
                sb.Append(" points=\"");
                Puntos(sb, g.Puntos);
                sb.Append('"');
                Relleno(sb, g.Relleno);
                Trazo(sb, g.Borde, g.Grosor);
                sb.Append(" stroke-linejoin=\"round\"/>");
                break;

            case Linea l:
                sb.Append("<line");
                Clase(sb, p);
                sb.Append(" x1=\"").Append(N(l.A.X)).Append("\" y1=\"").Append(N(l.A.Y))
                  .Append("\" x2=\"").Append(N(l.B.X)).Append("\" y2=\"").Append(N(l.B.Y)).Append('"');
                Trazo(sb, l.Color, l.Grosor);
                sb.Append(l.Punteada ? " stroke-dasharray=\"4 3\"" : string.Empty).Append(" stroke-linecap=\"round\"/>");
                break;

            case Polilinea q:
                sb.Append(q.Cerrada ? "<polygon" : "<polyline");
                Clase(sb, p);
                sb.Append(" points=\"");
                Puntos(sb, q.Puntos);
                sb.Append("\" fill=\"none\"");
                Trazo(sb, q.Color, q.Grosor);
                sb.Append(" stroke-linejoin=\"round\" stroke-linecap=\"round\"/>");
                break;

            case Circulo c:
                sb.Append("<circle");
                Clase(sb, p);
                sb.Append(" cx=\"").Append(N(c.Centro.X)).Append("\" cy=\"").Append(N(c.Centro.Y)).Append("\" r=\"").Append(N(c.Radio)).Append('"');
                Relleno(sb, c.Relleno);
                Trazo(sb, c.Borde, c.Grosor);
                sb.Append("/>");
                break;

            case Texto t:
                sb.Append("<text");
                Clase(sb, p);
                sb.Append(" x=\"").Append(N(t.Posicion.X)).Append("\" y=\"").Append(N(MedidasDeTexto.LineaBase(t)))
                  .Append("\" font-size=\"").Append(N(t.Tamano)).Append('"');
                sb.Append(t.Horizontal switch
                {
                    AlineacionHorizontal.Centro => " text-anchor=\"middle\"",
                    AlineacionHorizontal.Derecha => " text-anchor=\"end\"",
                    _ => string.Empty
                });
                sb.Append(t.Negrita ? " font-weight=\"bold\"" : string.Empty);
                Relleno(sb, t.Color);
                sb.Append('>').Append(Escapar(t.Cadena)).Append("</text>");
                break;

            case ImagenRgb im:
                sb.Append("<image");
                Clase(sb, p);
                sb.Append(" x=\"").Append(N(im.Esquina.X)).Append("\" y=\"").Append(N(im.Esquina.Y)).Append("\" width=\"").Append(N(im.Ancho))
                  .Append("\" height=\"").Append(N(im.Alto)).Append("\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,")
                  .Append(Convert.ToBase64String(im.Png)).Append("\"/>");
                break;

            default:
                // Una primitiva que este escritor no conoce: un comentario no cuenta como elemento,
                // así que se pone un grupo vacío para que siga habiendo uno por primitiva.
                sb.Append("<g class=\"desconocida\"/>");
                break;
        }
    }

    private static void Clase(StringBuilder sb, Primitiva p)
    {
        if (p.Capa.Length > 0)
        {
            sb.Append(" class=\"").Append(Escapar(p.Capa)).Append('"');
        }
    }

    private static void Puntos(StringBuilder sb, IReadOnlyList<Punto2D> puntos)
    {
        for (var i = 0; i < puntos.Count; i++)
        {
            sb.Append(i == 0 ? string.Empty : " ").Append(N(puntos[i].X)).Append(',').Append(N(puntos[i].Y));
        }
    }

    private static void Relleno(StringBuilder sb, Color32 c)
    {
        if (!c.Visible)
        {
            sb.Append(" fill=\"none\"");
            return;
        }

        sb.Append(" fill=\"").Append(c.Hex).Append('"');

        if (c.A < 255)
        {
            sb.Append(" fill-opacity=\"").Append(Opacidad(c)).Append('"');
        }
    }

    private static void Trazo(StringBuilder sb, Color32 c, double grosor)
    {
        if (!c.Visible || !(grosor > 0))
        {
            sb.Append(" stroke=\"none\"");
            return;
        }

        sb.Append(" stroke=\"").Append(c.Hex).Append("\" stroke-width=\"").Append(N(grosor)).Append('"');

        if (c.A < 255)
        {
            sb.Append(" stroke-opacity=\"").Append(Opacidad(c)).Append('"');
        }
    }

    private static string Opacidad(Color32 c) => Math.Round(c.Opacidad, 3).ToString("0.###", Inv);

    /// <summary>Un número con dos decimales a lo más y sin «-0».</summary>
    private static string N(double v)
    {
        var r = Math.Round(double.IsFinite(v) ? v : 0, 2);
        return (r == 0 ? 0 : r).ToString("0.##", Inv);
    }

    /// <summary>El texto con &amp;, &lt;, &gt; y comillas escapados, sin los caracteres que XML no admite.</summary>
    private static string Escapar(string s)
    {
        var sb = new StringBuilder(s.Length + 8);

        for (var i = 0; i < s.Length; i++)
        {
            var ch = s[i];

            switch (ch)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&apos;"); break;
                default:
                    if (char.IsHighSurrogate(ch) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    {
                        // Un carácter fuera del plano básico (un emoji en un nombre): va completo.
                        sb.Append(ch).Append(s[i + 1]);
                        i++;
                    }
                    else if (XmlConvert.IsXmlChar(ch))
                    {
                        sb.Append(ch);
                    }

                    break;
            }
        }

        return sb.ToString();
    }
}
