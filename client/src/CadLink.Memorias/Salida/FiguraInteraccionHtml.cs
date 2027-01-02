using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL DIAGRAMA DE INTERACCION 3D EN LA VISTA DE LA HOJA (HTML)
//
//  Como el panel de STRUCTURAL DESIGN y como la ventana VentanaDiagramaInteraccion de CadLink: a la
//  izquierda la superficie 3D (la escena de VistaDelDiagrama3D, en SVG con SvgDeEscena) y a la
//  derecha, del mismo alto, el contorno Mx–My a la Pu de la demanda resaltada
//  (ContornoDelDiagrama); abajo los botones y el resumen del diagrama. Los dos dibujos salen del
//  motor ya hechos, con la paleta de STRUCTURAL DESIGN del tema de la app (claro u oscuro): aqui
//  solo se ponen en la pagina.
//
//  LOS BOTONES. Girar ◀ ▶ (azimut ±15°), ver desde mas arriba o mas abajo (elevacion ±10°), la
//  vista inicial y la demanda anterior y la siguiente. Cada uno lleva la celda de la vista que le
//  toca (data-f, data-c) y el valor que escribe en ella (data-v), ya calculado: la pagina lo manda
//  con {f, c, v} como cualquier dato, y la ventana lo escribe en la hoja, recalcula y manda el
//  dibujo nuevo (GeneradorApp.Valores). La vista inicial cambia dos celdas: el boton lleva la
//  primera que cambia y data-sigue, y la pagina lo vuelve a pulsar sobre el dibujo nuevo, que ya
//  trae la otra. Un boton que no puede hacer nada (la elevacion ya en 89°, una sola demanda, el
//  libro abierto en Excel) va apagado y dice por que.
//
//  Adaptado de desktop_app/src/components/views/graficosComunes.tsx (InteraccionBiaxial) de
//  STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

internal static class FiguraInteraccionHtml
{
    /// <summary>El id del recuadro en la pagina y la clave del dibujo en GeneradorApp.Valores.</summary>
    public const string Id = "f3d";

    /// <summary>El lienzo de la 3D, px: el SVG se escala al ancho de la tarjeta (viewBox).</summary>
    public const double Ancho3D = 600;

    public const double Alto3D = 440;

    /// <summary>El del contorno, del mismo alto (como en la ventana: 1.25 a 1 de ancho, mas o menos).</summary>
    public const double AnchoContorno = 420;

    public const double AltoContorno = 440;

    /// <summary>Lo que giran los botones, grados.</summary>
    public const double PasoDeAzimut = 15;

    public const double PasoDeElevacion = 10;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly object Candado = new();

    // El ultimo dibujo escrito, por su huella con el tema: la pagina y el primer Valores de la
    // ventana piden el mismo, y girar lo pide una sola vez.
    private static (string Clave, string Html)? _ultimo;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>La huella del dibujo con el tema: si no cambia, la pagina ya lo tiene.</summary>
    public static string Huella(FiguraInteraccionApp f, bool oscuro) => f.Huella + (oscuro ? "|oscuro" : "|claro");

    /// <summary>Lo de adentro del recuadro (todo lo que cambia): los dibujos, los botones, el resumen, o el aviso.</summary>
    public static string Contenido(FiguraInteraccionApp f, bool oscuro)
    {
        var clave = Huella(f, oscuro);

        lock (Candado)
        {
            if (_ultimo is { } u && u.Clave == clave)
            {
                return u.Html;
            }
        }

        var html = Escribir(f, oscuro);

        lock (Candado)
        {
            _ultimo = (clave, html);
        }

        return html;
    }

    private static string Escribir(FiguraInteraccionApp f, bool oscuro)
    {
        var sb = new StringBuilder(256 * 1024);
        sb.Append("<div class=\"f3d-cabeza\"><span class=\"f3d-titulo\">").Append(H(f.Titulo))
          .Append("</span><span class=\"f3d-sub\">Diagrama de interacción P–Mx–My</span></div>");

        if (f.Diagrama is not { } d)
        {
            sb.Append("<div class=\"f3d-aviso\">").Append(H(f.Aviso ?? "No se puede dibujar el diagrama de interacción 3D.")).Append("</div>");
            Notas(sb, f);
            return sb.ToString();
        }

        // Los dos dibujos, del motor: la 3D con la vista de la hoja y el contorno a la Pu de la resaltada.
        var vista = new VistaDelDiagrama3D { Azimut = f.Azimut, Elevacion = f.Elevacion, Oscuro = oscuro };
        var resaltada = f.Resaltada is int r && r >= 0 && r < d.Demandas.Count ? r : (int?)null;
        sb.Append("<div class=\"f3d-lienzos\"><div class=\"f3d-lienzo f3d-3d\">")
          .Append(EnLinea(SvgDeEscena.Escribir(vista.Dibujar(d, Ancho3D, Alto3D, resaltada)), "Superficie de interacción 3D de " + f.Titulo))
          .Append("</div><div class=\"f3d-lienzo f3d-cont\">")
          .Append(EnLinea(SvgDeEscena.Escribir(ContornoDelDiagrama.Dibujar(d, resaltada ?? -1, AnchoContorno, AltoContorno, oscuro)),
              "Contorno Mx–My a la Pu de la demanda resaltada"))
          .Append("</div></div>");

        // Los botones de la vista.
        var az = f.Azimut;
        var el = f.Elevacion;
        sb.Append("<div class=\"f3d-mandos\"><div class=\"f3d-grupo\"><span class=\"f3d-rot\">Vista</span>");
        Boton(sb, f, "izq", Flecha("M7,1 2,5 7,9Z"), f.CeldaAzimut, FiguraDeHoja.Normalizar(az + PasoDeAzimut), $"Girar a la izquierda (azimut +{N(PasoDeAzimut)}°)");
        Boton(sb, f, "der", Flecha("M3,1 8,5 3,9Z"), f.CeldaAzimut, FiguraDeHoja.Normalizar(az - PasoDeAzimut), $"Girar a la derecha (azimut −{N(PasoDeAzimut)}°)");
        var arriba = Math.Min(VistaDelDiagrama3D.ElevacionMaxima, el + PasoDeElevacion);
        var abajo = Math.Max(-VistaDelDiagrama3D.ElevacionMaxima, el - PasoDeElevacion);
        Boton(sb, f, "sube", Flecha("M1,7 5,2 9,7Z"), f.CeldaElevacion, arriba, $"Ver desde más arriba (elevación +{N(PasoDeElevacion)}°)", arriba == el ? "La elevación ya es la mayor (89°)." : null);
        Boton(sb, f, "baja", Flecha("M1,3 5,8 9,3Z"), f.CeldaElevacion, abajo, $"Ver desde más abajo (elevación −{N(PasoDeElevacion)}°)", abajo == el ? "La elevación ya es la menor (−89°)." : null);

        // La vista inicial: la primera de sus dos celdas que cambia; si cambian las dos, la pagina
        // vuelve a pulsarlo sobre el dibujo nuevo (data-sigue).
        var cambiaAzimut = az != VistaDelDiagrama3D.AzimutInicial && f.CeldaAzimut is not null;
        var cambiaElevacion = el != VistaDelDiagrama3D.ElevacionInicial && f.CeldaElevacion is not null;
        var inicial = $"La vista inicial (azimut {N(VistaDelDiagrama3D.AzimutInicial)}°, elevación {N(VistaDelDiagrama3D.ElevacionInicial)}°)";

        if (cambiaAzimut)
        {
            Boton(sb, f, "inicio", H("Vista inicial"), f.CeldaAzimut, VistaDelDiagrama3D.AzimutInicial, inicial, sigue: cambiaElevacion);
        }
        else if (cambiaElevacion)
        {
            Boton(sb, f, "inicio", H("Vista inicial"), f.CeldaElevacion, VistaDelDiagrama3D.ElevacionInicial, inicial);
        }
        else
        {
            // Nada que escribir: ya esta en la inicial, o lo que falta cambiar no se puede escribir.
            // Mandar un valor que no cambia nada dejaria la pagina esperando un dibujo que no llega.
            var yaEsta = az == VistaDelDiagrama3D.AzimutInicial && el == VistaDelDiagrama3D.ElevacionInicial;
            Boton(sb, f, "inicio", H("Vista inicial"), null, 0, inicial,
                yaEsta ? "Ya está en la vista inicial." : f.SinBotones ?? "Las celdas de la vista tienen fórmulas: los botones no las cambian.");
        }

        sb.Append("<span class=\"f3d-num\">azimut ").Append(Grados(az)).Append(" · elevación ").Append(Grados(el)).Append("</span></div>");

        // La demanda resaltada: su contorno es el del panel de la derecha.
        var n = d.Demandas.Count;
        sb.Append("<div class=\"f3d-grupo\"><span class=\"f3d-rot\">Demanda</span>");
        var unaSola = n <= 1 ? (n == 0 ? "Sin demandas." : "Es la única demanda.") : null;
        Boton(sb, f, "ant", H("‹"), f.CeldaDemanda, ((((resaltada ?? 0) - 1) % Math.Max(1, n) + Math.Max(1, n)) % Math.Max(1, n)) + 1, "La demanda anterior", unaSola);

        if (resaltada is int k)
        {
            var x = d.Demandas[k];
            sb.Append("<span class=\"f3d-dem ").Append(x.Cumple ? "cumple" : "no-cumple").Append("\">")
              .Append((k + 1).ToString(Inv)).Append(" de ").Append(n.ToString(Inv)).Append(" · ").Append(H(x.Etiqueta)).Append("</span>");
        }
        else
        {
            sb.Append("<span class=\"f3d-dem\">Sin demandas</span>");
        }

        Boton(sb, f, "sig", H("›"), f.CeldaDemanda, (((resaltada ?? 0) + 1) % Math.Max(1, n)) + 1, "La demanda siguiente", unaSola);
        sb.Append("</div></div>");

        // El resumen del motor (superficie, seccion, limites, cuantas cumplen y la que gobierna).
        sb.Append("<ul class=\"f3d-resumen\">");

        foreach (var linea in d.Resumen)
        {
            sb.Append("<li>").Append(H(linea)).Append("</li>");
        }

        sb.Append("</ul><p class=\"f3d-nota\">")
          .Append(H(n == 0 ? "La hoja no trae demandas."
              : f.RelacionesDeLaHoja == n ? "Las D/C son las de la hoja (las de su tabla)."
              : f.RelacionesDeLaHoja == 0 ? "Las D/C las calcula CadLink sobre la superficie (la hoja no las da)."
              : $"{f.RelacionesDeLaHoja} de {n} D/C son las de la hoja; las demás las calcula CadLink sobre la superficie."))
          .Append(" P positiva en compresión; Mx comprime la cara +y y My la +x (t·m).</p>");

        if (f.SinBotones is { } sin)
        {
            sb.Append("<p class=\"f3d-nota\">").Append(H(sin)).Append("</p>");
        }

        Notas(sb, f);
        return sb.ToString();
    }

    private static void Notas(StringBuilder sb, FiguraInteraccionApp f)
    {
        foreach (var nota in f.Notas)
        {
            sb.Append("<p class=\"f3d-nota\">").Append(H(nota)).Append("</p>");
        }
    }

    /// <summary>
    /// Un boton de la vista: manda «valor» a «celda». Apagado si no tiene celda (los botones no pueden
    /// escribir la vista: dice por que) o si «apagado» dice por que no haria nada. «contenido» va tal
    /// cual (HTML ya escrito: un texto codificado o una flecha).
    /// </summary>
    private static void Boton(StringBuilder sb, FiguraInteraccionApp f, string accion, string contenido, (int Fila, int Columna)? celda,
        double valor, string ayuda, string? apagado = null, bool sigue = false)
    {
        var porque = apagado ?? (celda is null ? f.SinBotones ?? "Esta celda de la vista tiene una fórmula: los botones no la cambian." : null);
        sb.Append("<button type=\"button\" class=\"b3d\" data-a=\"").Append(accion).Append('"');

        if (porque is null && celda is { } c)
        {
            sb.Append(" data-f=\"").Append(c.Fila.ToString(Inv)).Append("\" data-c=\"").Append(c.Columna.ToString(Inv))
              .Append("\" data-v=\"").Append(N(valor)).Append('"');

            if (sigue)
            {
                sb.Append(" data-sigue=\"1\"");
            }

            sb.Append(" title=\"").Append(H(ayuda)).Append("\" aria-label=\"").Append(H(ayuda)).Append("\">");
        }
        else
        {
            sb.Append(" disabled title=\"").Append(H(ayuda + ". " + porque)).Append("\" aria-label=\"").Append(H(ayuda)).Append("\">");
        }

        sb.Append(contenido).Append("</button>");
    }

    /// <summary>
    /// Una flecha dibujada (un triangulo de 10 × 10 del color del boton): «◀ ▶ ▲ ▼» como letras
    /// dependen de que la letra de la maquina las tenga.
    /// </summary>
    private static string Flecha(string trazo) =>
        "<svg class=\"f3d-flecha\" viewBox=\"0 0 10 10\" width=\"10\" height=\"10\" aria-hidden=\"true\"><path d=\"" + trazo + "\" fill=\"currentColor\"/></svg>";

    /// <summary>
    /// El SVG del motor dentro de la pagina: con su nombre para los lectores de pantalla y sin los id
    /// de SvgDeEscena («fondo», «primitivas»), que se repetirian con dos dibujos en la misma pagina.
    /// </summary>
    private static string EnLinea(string svg, string nombre) =>
        svg.Replace("<svg xmlns=\"http://www.w3.org/2000/svg\"", "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(nombre) + "\"",
                StringComparison.Ordinal)
           .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
           .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);

    /// <summary>Un numero como lo escribe la pagina en una celda: hasta 6 decimales, punto decimal y sin «-0».</summary>
    private static string N(double v)
    {
        var r = Math.Round(v, 6);
        return (r == 0 ? 0 : r).ToString("0.######", Inv);
    }

    /// <summary>Un angulo para leerlo: «−45°», con el signo menos tipografico.</summary>
    private static string Grados(double v)
    {
        var t = N(v);
        return (t.StartsWith('-') ? "\u2212" + t[1..] : t) + "°";
    }
}
