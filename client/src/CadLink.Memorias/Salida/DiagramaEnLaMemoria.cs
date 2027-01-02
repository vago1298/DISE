using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL DIAGRAMA DE INTERACCION 3D COMO FIGURA DE LA MEMORIA
//
//  Las hojas con el bloque CadLink_3D (columnas y muros de concreto armado) llevan en la memoria,
//  despues de sus calculos, una figura numerada con los dos dibujos del panel del diagrama: a la
//  izquierda la superficie de interaccion 3D con las demandas en verde o en rojo, y a la derecha el
//  contorno Mx–My a la Pu de la demanda resaltada. Los dos los dibuja el motor (VistaDelDiagrama3D
//  y ContornoDelDiagrama) con la vista que guarda la hoja (azimut, elevacion y demanda resaltada),
//  las D/C de la hoja y los colores del tema claro, que son los del papel. Aqui solo se acomodan en
//  el ancho util de la hoja y se escriben: en SVG para la vista previa (SvgDeEscena, el mismo de la
//  vista de la hoja) y en EMF para el Word (EmfDeEscena). Las dos salidas usan la misma disposicion
//  y las mismas escenas: lo que se ve en la vista previa es lo que sale en el Word.
//
//  LA DISPOSICION. Lado a lado, como el panel: la 3D de 384 × 320 px y el contorno de 276 × 320,
//  12 px entre los dos; son 672 px, que en los 504 pt de la hoja carta quedan a 0.75 pt por px (los
//  96 ppp de la pantalla): la letra mas chica de los dibujos (10 px, los numeros de los ejes) sale de
//  7.5 pt. Si la hoja es tan angosta que esa letra quedaria de menos de 6.5 pt, van uno bajo el otro:
//  la 3D de 420 × 330 px y el contorno de 330 × 300, centrados en 480 px. La figura completa, con su
//  pie, cabe en lo alto util de la hoja (ArmadorMemoria.AltoUtilPt): si no, se achica.
//
//  La disposicion de los dos dibujos es la del panel InteraccionBiaxial
//  (desktop_app/src/components/views/graficosComunes.tsx) de STRUCTURAL DESIGN (© 2026 Luis Maldonado
//  de la Torre, licencia MIT; ver AGRADECIMIENTOS.md), como en la ventana del diagrama y en la vista
//  de la hoja; las medidas para el papel y la escritura en SVG y EMF son de CadLink.
// ============================================================================

/// <summary>
/// Donde van los dos dibujos del diagrama en la figura, en px del lienzo, y cuantos puntos del papel
/// mide cada px.
/// </summary>
/// <param name="LadoALado">La 3D a la izquierda y el contorno a la derecha; si no, uno bajo el otro.</param>
/// <param name="PtPorPx">Puntos del papel por px del lienzo.</param>
/// <param name="AnchoPx">Ancho del lienzo, px.</param>
/// <param name="AltoPx">Alto del lienzo, px.</param>
/// <param name="Vista">La 3D: esquina de arriba a la izquierda y tamaño, px.</param>
/// <param name="Contorno">El contorno: esquina de arriba a la izquierda y tamaño, px.</param>
public sealed record DisposicionDelDiagrama(
    bool LadoALado, double PtPorPx, double AnchoPx, double AltoPx,
    (double X, double Y, double Ancho, double Alto) Vista, (double X, double Y, double Ancho, double Alto) Contorno)
{
    /// <summary>Lo que mide la figura a lo ancho en el papel, pt.</summary>
    public double AnchoPt => AnchoPx * PtPorPx;

    /// <summary>Lo que mide a lo alto, pt.</summary>
    public double AltoPt => AltoPx * PtPorPx;
}

/// <summary>El diagrama de interaccion 3D de una hoja como figura de la memoria: su disposicion, sus escenas, su SVG y su EMF.</summary>
public static class DiagramaEnLaMemoria
{
    /// <summary>Lo que va entre los dos dibujos, px.</summary>
    public const double Separacion = 12;

    /// <summary>La letra mas chica de los dibujos del motor (los numeros de los ejes del contorno), px.</summary>
    public const double LetraMasChicaPx = 10;

    /// <summary>Con menos que esto en el papel para esa letra, los dibujos van uno bajo el otro, pt.</summary>
    public const double LetraMinimaPt = 6.5;

    /// <summary>Lo que se deja para el pie bajo el dibujo al ver si la figura cabe en la hoja, pt.</summary>
    public const double AltoDelPiePt = 30;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Como van los dos dibujos en una hoja de <paramref name="anchoUtilPt"/> de ancho util (ver el encabezado del archivo).</summary>
    public static DisposicionDelDiagrama Disposicion(double anchoUtilPt)
    {
        var ancho = double.IsFinite(anchoUtilPt) && anchoUtilPt > 0 ? anchoUtilPt : EscalaTabla.AnchoUtilCartaPt;
        DisposicionDelDiagrama d;
        const double anchoLado = 384 + Separacion + 276;

        if (ancho / anchoLado * LetraMasChicaPx >= LetraMinimaPt)
        {
            d = new DisposicionDelDiagrama(true, ancho / anchoLado, anchoLado, 320, (0, 0, 384, 320), (384 + Separacion, 0, 276, 320));
        }
        else
        {
            d = new DisposicionDelDiagrama(false, ancho / 480, 480, 330 + Separacion + 300, (30, 0, 420, 330), (75, 330 + Separacion, 330, 300));
        }

        // Con su pie, la figura cabe a lo alto de la hoja.
        var maximo = ArmadorMemoria.AltoUtilPt - AltoDelPiePt;
        return d.AltoPt > maximo ? d with { PtPorPx = maximo / d.AltoPx } : d;
    }

    /// <summary>
    /// Los dos dibujos del motor con la vista de la hoja (azimut, elevacion, la demanda resaltada) y los
    /// colores del tema claro: la 3D y el contorno Mx–My a la Pu de la resaltada («Sin demandas.» si no hay).
    /// </summary>
    /// <exception cref="ArgumentException">Si la figura no tiene diagrama (su bloque esta mal).</exception>
    public static (Escena2D Vista, Escena2D Contorno) Escenas(FiguraInteraccionApp f, DisposicionDelDiagrama d)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(d);

        if (f.Diagrama is not { } diagrama)
        {
            throw new ArgumentException("La figura no tiene diagrama: " + (f.Aviso ?? "su bloque está mal."), nameof(f));
        }

        var resaltada = f.Resaltada is int r && r >= 0 && r < diagrama.Demandas.Count ? r : (int?)null;
        var vista = new VistaDelDiagrama3D { Azimut = f.Azimut, Elevacion = f.Elevacion, Oscuro = false };
        return (vista.Dibujar(diagrama, d.Vista.Ancho, d.Vista.Alto, resaltada),
            ContornoDelDiagrama.Dibujar(diagrama, resaltada ?? -1, d.Contorno.Ancho, d.Contorno.Alto, oscuro: false));
    }

    // ---------------------------------------------------------------- la vista previa (HTML)

    private static readonly object Candado = new();

    // Las ultimas figuras escritas: la vista previa se rehace con cada cambio, y el dibujo solo cambia con su huella.
    private static readonly LinkedList<(string Clave, string Html)> Hechas = new();

    /// <summary>
    /// La figura para la vista previa: los dos SVG del motor en su lugar (el mismo que en el Word) y el pie
    /// «Fig. 4.1 …», con el id «f-4.1» que usa el indice de figuras. Sin diagrama, nada.
    /// </summary>
    public static string Html(BloqueDiagrama b, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(b);

        if (b.Figura.Diagrama is null)
        {
            return string.Empty;
        }

        var d = Disposicion(anchoUtilPt);
        var clave = b.Figura.Huella + "|" + b.Numero + "|" + b.Pie + "|" + d.PtPorPx.ToString("R", Inv) + "|" + d.LadoALado;

        lock (Candado)
        {
            if (Hechas.FirstOrDefault(x => x.Clave == clave) is { Html: { } ya })
            {
                return ya;
            }
        }

        var (vista, contorno) = Escenas(b.Figura, d);
        var sb = new StringBuilder(512 * 1024);
        sb.Append("<figure id=\"f-").Append(H(b.Numero)).Append("\" class=\"diag3d\">")
          .Append("<div class=\"d3\" style=\"position:relative;margin:0 auto;width:").Append(Pt(d.AnchoPt)).Append(";height:").Append(Pt(d.AltoPt)).Append("\">");
        Lienzo(sb, vista, d.Vista, d.PtPorPx, "Superficie de interacción 3D: " + b.Pie);
        Lienzo(sb, contorno, d.Contorno, d.PtPorPx, "Contorno Mx–My a la Pu de la demanda resaltada");
        sb.Append("</div><figcaption>Fig. ").Append(H(b.Numero)).Append(' ').Append(H(b.Pie)).Append("</figcaption></figure>");
        var html = sb.ToString();

        lock (Candado)
        {
            Hechas.AddFirst((clave, html));

            while (Hechas.Count > 8)
            {
                Hechas.RemoveLast();
            }
        }

        return html;
    }

    /// <summary>
    /// Un dibujo en su lugar de la figura: el SVG del motor al tamaño de su recuadro (viewBox), con su
    /// nombre para los lectores de pantalla y sin los id de SvgDeEscena («fondo», «primitivas»), que se
    /// repetirian con dos dibujos en la pagina.
    /// </summary>
    private static void Lienzo(StringBuilder sb, Escena2D e, (double X, double Y, double Ancho, double Alto) lugar, double k, string nombre)
    {
        var svg = SvgDeEscena.Escribir(e);
        var cabeza = "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(nombre) + "\" width=\"100%\" height=\"100%\"";
        svg = CabezaDelSvg.Replace(svg, _ => cabeza, 1)
            .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
            .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);
        sb.Append("<div style=\"position:absolute;left:").Append(Pt(lugar.X * k)).Append(";top:").Append(Pt(lugar.Y * k))
          .Append(";width:").Append(Pt(lugar.Ancho * k)).Append(";height:").Append(Pt(lugar.Alto * k)).Append("\">")
          .Append(svg.TrimEnd()).Append("</div>");
    }

    private static readonly Regex CabezaDelSvg = new("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"[^\"]*\" height=\"[^\"]*\"", RegexOptions.CultureInvariant);

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Pt(double v) => Math.Round(v, 2).ToString("0.##", Inv) + "pt";

    // ---------------------------------------------------------------- el Word (EMF)

    /// <summary>
    /// El EMF de la figura para el Word, con las mismas escenas y la misma disposicion que la vista
    /// previa; mide <see cref="DisposicionDelDiagrama.AnchoPt"/> × <see cref="DisposicionDelDiagrama.AltoPt"/> en el papel.
    /// </summary>
    /// <exception cref="ArgumentException">Si la figura no tiene diagrama.</exception>
    public static byte[] Emf(BloqueDiagrama b, DisposicionDelDiagrama d)
    {
        ArgumentNullException.ThrowIfNull(b);
        var (vista, contorno) = Escenas(b.Figura, d);
        return EmfDeEscena.Escribir(
            new[] { new EscenaEnLienzo(vista, d.Vista.X, d.Vista.Y), new EscenaEnLienzo(contorno, d.Contorno.X, d.Contorno.Y) },
            d.AnchoPx, d.AltoPx, d.AnchoPt, $"Fig. {b.Numero} {b.Pie}");
    }
}
