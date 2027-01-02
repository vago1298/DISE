using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS CROQUIS DE LAS HOJAS EN LA MEMORIA
//
//  Los libros traen croquis hechos con formas (la conexion con sus tornillos y cotas, la zapata con su
//  armado, el tablero de la losa). Casi todos estan A UN LADO de lo que se imprime: en Conexiones de
//  Acero el area de impresion es B:E y los croquis van de la F a la R, o abajo del area (el «RESUMEN PARA
//  EL DIBUJANTE»). La imagen de Excel de la memoria es la del area de impresion, asi que no los llevaba;
//  y la tabla de Word (sin Excel) no lleva ningun dibujo. El usuario: «en la memoria de calculo igual
//  agrega imagenes de los Excel para rellenar, pon atencion a esto».
//
//  Ahora cada croquis de la hoja (una FiguraDeDibujos de DibujosDeHoja: las formas que se tocan) sale en la
//  memoria despues del pedazo de la hoja donde empieza (o del ultimo, si esta abajo del area), sin numero:
//  es parte de la hoja, como la imagen de sus calculos. Con la imagen de Excel solo los que Excel no copio
//  enteros (los que no caen completos en el pedazo); con la tabla de Word, todos.
//
//  Para el Word hace falta un dibujo que Word abra sin complementos: el SVG de DibujosDeHoja lleva sus
//  textos en HTML (foreignObject), que Word no dibuja. Aqui ese SVG se pasa a una escena 2D del motor
//  (Escena2D: poligonos, lineas, circulos y textos de un renglon), y la escena sale como SVG en la vista
//  previa y como EMF en el Word (EmfDeEscena), igual en los dos. Lo que se pierde: las imagenes pegadas
//  dentro de un croquis y los textos girados (no los hay en los croquis de los libros de hoy, salvo
//  alguno vertical), y las ecuaciones salen como su texto, en un renglon.
// ============================================================================

/// <summary>Un croquis de la hoja (formas de Excel dibujadas por CadLink), sin numero, despues del pedazo de su hoja.</summary>
public sealed record BloqueCroquis(Escena2D Escena, string Libro, string Hoja, string Nombre) : Bloque
{
    /// <summary>
    /// Ronda 28: lo que se achica (1 = a su tamaño). La grafica del espectro y el mapa de las zonas sismicas van al 80 % (o menos)
    /// para caber en una hoja con la nota de PRODISIS (ArmadorMemoria.JuntarEnUnaHoja).
    /// </summary>
    public double Escala { get; init; } = 1;

    /// <summary>
    /// Ronda 28: va en la misma hoja que lo que sigue (en el Word, «conservar con el siguiente»; en la vista previa, en un mismo
    /// bloque que la paginacion no parte).
    /// </summary>
    public bool ConLaSiguiente { get; init; }
}

/// <summary>Lo que mide un croquis en la memoria.</summary>
public static class CroquisEnLaMemoria
{
    /// <summary>Puntos del papel por px de la escena: a su tamaño (0.75, Excel al 100 %), o mas chico para caber a lo ancho y a lo alto.</summary>
    public static double PtPorPx(Escena2D e, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(e);
        return Math.Min(0.75, Math.Min(anchoUtilPt / Math.Max(1, e.Ancho), ArmadorMemoria.AltoUtilPt * 0.9 / Math.Max(1, e.Alto)));
    }

    /// <summary>Puntos del papel por px de la escena de un croquis de la memoria, con lo que se achica (Escala).</summary>
    public static double PtPorPx(BloqueCroquis cq, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(cq);
        return PtPorPx(cq.Escena, anchoUtilPt) * Math.Clamp(cq.Escala, 0.05, 1);
    }

    /// <summary>Lo que mide en la hoja (pt), con su escala.</summary>
    public static (double Ancho, double Alto) Tamano(BloqueCroquis cq, double anchoUtilPt)
    {
        var k = PtPorPx(cq, anchoUtilPt);
        return (cq.Escena.Ancho * k, cq.Escena.Alto * k);
    }
}

/// <summary>Pasa el SVG de un croquis (DibujosDeHoja) a una escena 2D del motor (ver el encabezado del archivo).</summary>
public static class EscenaDeCroquis
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace Xhtml = "http://www.w3.org/1999/xhtml";

    /// <summary>Px de la escena por punto de la hoja: el croquis a su tamaño, como Excel al 100 %.</summary>
    public const double PxPorPt = 4.0 / 3;

    /// <summary>La escena del croquis, en px desde la esquina de su caja; «ligado» da el texto de cada texto ligado (sin escapar).</summary>
    public static Escena2D Escena(FiguraDeDibujos figura, Func<TextoLigado, string> ligado)
    {
        ArgumentNullException.ThrowIfNull(figura);
        ArgumentNullException.ThrowIfNull(ligado);
        var caja = figura.Caja;
        var svg = figura.Svg(l => System.Security.SecurityElement.Escape(ligado(l)) ?? string.Empty, documento: true);
        var escena = new Escena2D(caja.Ancho * PxPorPt, caja.Alto * PxPorPt);
        XElement raiz;

        try
        {
            raiz = XElement.Parse(svg);
        }
        catch (System.Xml.XmlException)
        {
            return escena;
        }

        var c = new Conversion(escena, caja);
        c.Recorrer(raiz, 0, 0, 0);
        return escena;
    }

    private sealed class Conversion(Escena2D escena, Caja caja)
    {
        private Punto2D P(double x, double y) => new((x - caja.X) * PxPorPt, (y - caja.Y) * PxPorPt);

        public void Recorrer(XElement e, double giro, double gx, double gy)
        {
            foreach (var hijo in e.Elements())
            {
                var (g, x0, y0) = Giro(hijo, giro, gx, gy);

                switch (hijo.Name.LocalName)
                {
                    case "g":
                        Recorrer(hijo, g, x0, y0);
                        break;
                    case "path":
                        Trazo(hijo, g, x0, y0);
                        break;
                    case "ellipse":
                        Elipse(hijo, g, x0, y0);
                        break;
                    case "rect" when hijo.Parent?.Name.LocalName != "clipPath":
                        Rectangulo(hijo, g, x0, y0);
                        break;
                    case "foreignObject" when Math.Abs(g) < 0.5:
                        Textos(hijo);
                        break;
                }
            }
        }

        /// <summary>«rotate(g x y)» del elemento (o el de su grupo).</summary>
        private static (double Giro, double X, double Y) Giro(XElement e, double giro, double gx, double gy)
        {
            var m = Regex.Match((string?)e.Attribute("transform") ?? string.Empty, @"rotate\(\s*([-\d.eE]+)\s+([-\d.eE]+)\s+([-\d.eE]+)\s*\)");
            return m.Success ? (giro + ANumero(m.Groups[1].Value), ANumero(m.Groups[2].Value), ANumero(m.Groups[3].Value)) : (giro, gx, gy);
        }

        private Punto2D Girado(double x, double y, double giro, double gx, double gy)
        {
            if (Math.Abs(giro) < 1e-9)
            {
                return P(x, y);
            }

            var a = giro * Math.PI / 180;
            var (dx, dy) = (x - gx, y - gy);
            return P(gx + (dx * Math.Cos(a)) - (dy * Math.Sin(a)), gy + (dx * Math.Sin(a)) + (dy * Math.Cos(a)));
        }

        private void Trazo(XElement e, double giro, double gx, double gy)
        {
            var (relleno, linea, grueso, punteada) = Pintura(e);

            if (!relleno.Visible && !(linea.Visible && grueso > 0))
            {
                return;
            }

            // M, L, C y Z, en coordenadas absolutas (es lo que escribe DibujosDeHoja); cada M empieza otro trazo.
            var tramos = new List<(List<Punto2D> Puntos, bool Cerrado)>();
            List<Punto2D>? actual = null;
            var (cx, cy) = (0.0, 0.0);
            var fichas = Regex.Matches((string?)e.Attribute("d") ?? string.Empty, @"[MLCZmlcz]|-?\d*\.?\d+(?:[eE][-+]?\d+)?").Select(x => x.Value).ToList();
            var i = 0;
            var op = 'M';

            double Sig() => i < fichas.Count ? ANumero(fichas[i++]) : 0;

            while (i < fichas.Count)
            {
                if (char.IsLetter(fichas[i][0]))
                {
                    op = char.ToUpperInvariant(fichas[i][0]);
                    i++;

                    if (op == 'Z')
                    {
                        if (actual is not null)
                        {
                            tramos[^1] = (actual, true);
                        }

                        continue;
                    }
                }

                switch (op)
                {
                    case 'M':
                        (cx, cy) = (Sig(), Sig());
                        actual = new List<Punto2D> { Girado(cx, cy, giro, gx, gy) };
                        tramos.Add((actual, false));
                        op = 'L';
                        break;
                    case 'L':
                        (cx, cy) = (Sig(), Sig());
                        actual?.Add(Girado(cx, cy, giro, gx, gy));
                        break;
                    case 'C':
                    {
                        var (x1, y1, x2, y2, x3, y3) = (Sig(), Sig(), Sig(), Sig(), Sig(), Sig());

                        for (var k = 1; k <= 12; k++)
                        {
                            var t = k / 12.0;
                            var u = 1 - t;
                            var x = (u * u * u * cx) + (3 * u * u * t * x1) + (3 * u * t * t * x2) + (t * t * t * x3);
                            var y = (u * u * u * cy) + (3 * u * u * t * y1) + (3 * u * t * t * y2) + (t * t * t * y3);
                            actual?.Add(Girado(x, y, giro, gx, gy));
                        }

                        (cx, cy) = (x3, y3);
                        break;
                    }
                    default:
                        i++;
                        break;
                }
            }

            foreach (var (puntos, cerrado) in tramos.Where(t => t.Puntos.Count >= 2))
            {
                if (relleno.Visible && puntos.Count >= 3)
                {
                    escena.Primitivas.Add(new CadLink.Diseno.Graficos.Poligono(puntos, relleno, cerrado ? linea : Color32.Transparente, cerrado ? grueso : 0));

                    if (!cerrado && linea.Visible && grueso > 0)
                    {
                        escena.Primitivas.Add(new Polilinea(puntos, linea, grueso, false));
                    }
                }
                else if (linea.Visible && grueso > 0)
                {
                    if (punteada && puntos.Count == 2)
                    {
                        escena.Primitivas.Add(new Linea(puntos[0], puntos[1], linea, grueso, Punteada: true));
                    }
                    else
                    {
                        escena.Primitivas.Add(new Polilinea(puntos, linea, grueso, cerrado));
                    }
                }
            }
        }

        private void Elipse(XElement e, double giro, double gx, double gy)
        {
            var (relleno, linea, grueso, _) = Pintura(e);
            var (cx, cy, rx, ry) = (ANumero((string?)e.Attribute("cx")), ANumero((string?)e.Attribute("cy")), ANumero((string?)e.Attribute("rx")), ANumero((string?)e.Attribute("ry")));

            if (rx <= 0 || ry <= 0)
            {
                return;
            }

            var puntos = Enumerable.Range(0, 32).Select(k => Girado(cx + (rx * Math.Cos(k * Math.PI / 16)), cy + (ry * Math.Sin(k * Math.PI / 16)), giro, gx, gy)).ToList();
            escena.Primitivas.Add(new CadLink.Diseno.Graficos.Poligono(puntos, relleno, linea, linea.Visible ? grueso : 0));
        }

        private void Rectangulo(XElement e, double giro, double gx, double gy)
        {
            var (relleno, linea, grueso, _) = Pintura(e);

            if (!relleno.Visible && !(linea.Visible && grueso > 0))
            {
                return;
            }

            var (x, y, w, h) = (ANumero((string?)e.Attribute("x")), ANumero((string?)e.Attribute("y")), ANumero((string?)e.Attribute("width")), ANumero((string?)e.Attribute("height")));
            var puntos = new List<Punto2D> { Girado(x, y, giro, gx, gy), Girado(x + w, y, giro, gx, gy), Girado(x + w, y + h, giro, gx, gy), Girado(x, y + h, giro, gx, gy) };
            escena.Primitivas.Add(new CadLink.Diseno.Graficos.Poligono(puntos, relleno, linea, linea.Visible ? grueso : 0));
        }

        /// <summary>El relleno, la linea, su grueso en px y si es punteada, de los atributos del elemento.</summary>
        private static (Color32 Relleno, Color32 Linea, double Grueso, bool Punteada) Pintura(XElement e)
        {
            static Color32 Color(string? hex, string? opacidad)
            {
                if (hex is null || !hex.StartsWith('#') || hex.Length != 7)
                {
                    return Color32.Transparente;
                }

                try
                {
                    return Color32.DeHex(hex, opacidad is null ? 1 : Math.Clamp(ANumero(opacidad), 0, 1));
                }
                catch (FormatException)
                {
                    return Color32.Transparente;
                }
            }

            var relleno = (string?)e.Attribute("fill") is { } f ? Color(f, (string?)e.Attribute("fill-opacity")) : Color32.Rgb(0, 0, 0);
            var linea = Color((string?)e.Attribute("stroke"), (string?)e.Attribute("stroke-opacity"));
            var grueso = (string?)e.Attribute("stroke-width") is { } sw ? ANumero(sw) * PxPorPt : PxPorPt;
            return (relleno, linea, grueso, e.Attribute("stroke-dasharray") is not null);
        }

        // ---------------------------------------------------------------- los textos

        private sealed record Tramo(string Texto, double Tamano, bool Negrita, Color32 Color);

        private void Textos(XElement fo)
        {
            var (x, y, w, h) = (ANumero((string?)fo.Attribute("x")), ANumero((string?)fo.Attribute("y")), ANumero((string?)fo.Attribute("width")), ANumero((string?)fo.Attribute("height")));

            if (fo.Elements().FirstOrDefault() is not { } caja0)
            {
                return;
            }

            var estilo = Estilo(caja0);
            var (pa, pd, pb, pi) = Relleno(estilo.GetValueOrDefault("padding"));
            var tamano = Px(estilo.GetValueOrDefault("font-size"), 11);
            var color = ColorCss(estilo.GetValueOrDefault("color"), Color32.Rgb(0, 0, 0));
            var anchoDentro = Math.Max(1, w - pi - pd);

            // Los renglones de cada parrafo, con su alineacion.
            var renglones = new List<(List<Tramo> Tramos, string Alineacion, double Alto)>();

            foreach (var p in caja0.Elements())
            {
                var ep = Estilo(p);
                var alineacion = ep.GetValueOrDefault("justify-content") ?? ep.GetValueOrDefault("text-align") ?? "flex-start";
                var ajustar = ep.GetValueOrDefault("white-space") is not ("pre" or "nowrap");
                var interlineado = ep.GetValueOrDefault("line-height");
                var tramos = new List<List<Tramo>> { new() };
                Juntar(p, tamano, false, color, tramos);

                foreach (var r in tramos)
                {
                    foreach (var partido in ajustar ? Partir(r, anchoDentro) : new List<List<Tramo>> { r })
                    {
                        var t = partido.Count == 0 ? tamano : partido.Max(z => z.Tamano);
                        var alto = interlineado is { } li
                            ? li.EndsWith("px", StringComparison.Ordinal) ? Px(li, t * 1.2) : t * ANumero(li)
                            : t * 1.2;
                        renglones.Add((partido, alineacion, alto));
                    }
                }
            }

            var total = renglones.Sum(r => r.Alto);
            var y0 = estilo.GetValueOrDefault("justify-content") switch
            {
                "center" => y + pa + ((h - pa - pb - total) / 2),
                "flex-end" => y + h - pb - total,
                _ => y + pa,
            };

            foreach (var (tramos, alineacion, alto) in renglones)
            {
                var ancho = tramos.Sum(t => EmfDeEscena.AnchoEnArial(t.Texto, t.Tamano, t.Negrita));
                var xi = alineacion switch
                {
                    "center" => x + pi + ((anchoDentro - ancho) / 2),
                    "flex-end" or "right" => x + w - pd - ancho,
                    _ => x + pi,
                };
                var medio = y0 + (alto / 2);

                foreach (var t in tramos.Where(t => t.Texto.Length > 0))
                {
                    if (t.Texto.Trim().Length > 0)
                    {
                        escena.Primitivas.Add(new Texto(P(xi, medio), t.Texto, t.Color, t.Tamano * PxPorPt, AlineacionHorizontal.Izquierda, AlineacionVertical.Centro, t.Negrita));
                    }

                    xi += EmfDeEscena.AnchoEnArial(t.Texto, t.Tamano, t.Negrita);
                }

                y0 += alto;
            }
        }

        /// <summary>Los tramos de texto de un parrafo, con la letra de su span; un br empieza otro renglon.</summary>
        private static void Juntar(XElement e, double tamano, bool negrita, Color32 color, List<List<Tramo>> renglones)
        {
            var est = Estilo(e);
            tamano = est.TryGetValue("font-size", out var fs) ? Px(fs, tamano) : tamano;
            negrita = est.TryGetValue("font-weight", out var fw) ? fw is "700" or "bold" : negrita;
            color = est.TryGetValue("color", out var co) ? ColorCss(co, color) : color;
            var mayus = est.GetValueOrDefault("text-transform") == "uppercase";

            foreach (var n in e.Nodes())
            {
                switch (n)
                {
                    case XText t:
                        var texto = t.Value.Replace('\u00A0', ' ');
                        renglones[^1].Add(new Tramo(mayus ? texto.ToUpperInvariant() : texto, tamano, negrita, color));
                        break;
                    case XElement { Name.LocalName: "br" }:
                        renglones.Add(new List<Tramo>());
                        break;
                    case XElement x:
                        Juntar(x, tamano, negrita, color, renglones);
                        break;
                }
            }
        }

        /// <summary>Un renglon que no cabe, partido por palabras al ancho del cuadro (con las medidas de Arial).</summary>
        private static List<List<Tramo>> Partir(List<Tramo> renglon, double ancho)
        {
            var res = new List<List<Tramo>> { new() };
            var usado = 0.0;

            foreach (var t in renglon)
            {
                foreach (var palabra in Regex.Split(t.Texto, @"(?<=\s)"))
                {
                    if (palabra.Length == 0)
                    {
                        continue;
                    }

                    var a = EmfDeEscena.AnchoEnArial(palabra, t.Tamano, t.Negrita);

                    if (usado > 0 && usado + EmfDeEscena.AnchoEnArial(palabra.TrimEnd(), t.Tamano, t.Negrita) > ancho + 0.5)
                    {
                        res.Add(new List<Tramo>());
                        usado = 0;
                    }

                    res[^1].Add(t with { Texto = palabra });
                    usado += a;
                }
            }

            return res;
        }

        private static Dictionary<string, string> Estilo(XElement e)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var par in ((string?)e.Attribute("style") ?? string.Empty).Split(';'))
            {
                var k = par.IndexOf(':');

                if (k > 0)
                {
                    d[par[..k].Trim()] = par[(k + 1)..].Trim();
                }
            }

            return d;
        }

        private static (double Arriba, double Derecha, double Abajo, double Izquierda) Relleno(string? css)
        {
            var v = (css ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Px(x, 0)).ToList();
            return v.Count switch
            {
                4 => (v[0], v[1], v[2], v[3]),
                2 => (v[0], v[1], v[0], v[1]),
                1 => (v[0], v[0], v[0], v[0]),
                _ => (0, 0, 0, 0),
            };
        }

        private static double Px(string? css, double omision) =>
            css is { Length: > 0 } && double.TryParse(css.Replace("px", string.Empty, StringComparison.Ordinal).Trim(), NumberStyles.Float, Inv, out var v) ? v : omision;

        private static Color32 ColorCss(string? css, Color32 omision)
        {
            if (css is not { Length: 7 } || css[0] != '#')
            {
                return omision;
            }

            try
            {
                return Color32.DeHex(css);
            }
            catch (FormatException)
            {
                return omision;
            }
        }
    }

    private static double ANumero(string? s) => double.TryParse(s, NumberStyles.Float, Inv, out var v) ? v : 0;
}
