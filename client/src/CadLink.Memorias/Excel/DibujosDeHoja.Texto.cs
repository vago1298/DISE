using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  EL TEXTO DE LOS DIBUJOS: CUADROS DE TEXTO, TEXTOS LIGADOS Y ECUACIONES
//
//  El texto de cada forma va como HTML dentro de un foreignObject del SVG, y no como <text> con
//  los cortes de renglon calculados aqui: para cortar renglones hace falta medir cada letra, y eso
//  solo lo sabe quien la dibuja. El navegador de CadLink (WebView2, el mismo Chromium de las
//  capturas) dibuja el foreignObject dentro de la pagina y tambien dentro de un <img> SVG, y con
//  HTML salen solos el ajuste de renglones, la alineacion, el anclaje arriba/centro/abajo (flex),
//  los sub y superindices y las ecuaciones (fracciones, raices, llaves). El HTML va bien formado
//  (XHTML), asi el SVG sigue siendo XML valido.
//
//  Del cuadro (a:bodyPr) se toman los margenes (lIns, tIns, rIns, bIns), el anclaje (anchor t,
//  ctr, b), el ajuste (wrap square o none: sin ajuste el texto crece desde su alineacion y puede
//  salirse del cuadro, como en Excel), el recorte (vertOverflow clip), el texto vertical (vert,
//  vert270) y el giro del texto; del parrafo, la alineacion, la sangria, el interlineado y el
//  espacio antes y despues; de cada tramo, el tamaño, negritas, cursivas, subrayado, tachado,
//  color, letra (la del tema con +mn-lt), sub y superindice (baseline) y mayusculas. Lo que no dice
//  un tramo sale de la lista de estilos del cuadro, del parrafo y del estilo de la forma (su
//  fontRef: la letra y el color del tema), y si no, de lo de Excel: 11 pt, la letra del tema, negro.
//
//  TEXTO LIGADO. Una forma con textlink="$C$5" muestra el texto de esa celda con su formato de
//  numero. Su texto (el a:fld type="TxLink", o todo el cuadro si no lo trae) es un hueco del SVG
//  (TextoLigado): quien lo pinta pone el texto de ahora; si no hay quien, el que guardo Excel.
//
//  ECUACIONES. Las de Office (a14:m con m:oMathPara, dentro de un mc:AlternateContent cuyo
//  mc:Fallback trae la misma ecuacion en formato lineal, «𝑀𝑜_𝑛^𝑡={█(…)┤») se pasan a HTML:
//  fraccion, sub y superindices (tambien juntos y antes de la base), delimitadores que crecen con
//  lo que encierran, arreglos de ecuaciones y matrices, raiz, n-arios (sumas e integrales con sus
//  limites), funciones, acentos, barras y limites. Las letras matematicas de Unicode (𝑀, ℎ) se
//  escriben como letras en cursiva: asi se ven con cualquier letra, no solo con Cambria Math.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public static partial class DibujosDeHoja
{
    /// <summary>Como se escribe un tramo de texto.</summary>
    private sealed record Letras(double Tamano, bool Negrita, bool Cursiva, bool Subrayado, bool Tachado, double Base,
        string Color, string Fuente, string Mayusculas)
    {
        public static Letras PorOmision(string color, string fuente) => new(11, false, false, false, false, 0, color, fuente, "none");
    }

    /// <summary>La letra que mas usan los textos de la forma (con las del tema ya resueltas); vacio si no trae textos.</summary>
    private static string LetraPrincipal(XElement forma, TemaDelLibro tema)
    {
        var cuenta = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var rPr in forma.Descendants().Where(e => e.Name == A + "rPr" || e.Name == A + "defRPr" || e.Name == A + "endParaRPr"))
        {
            if ((string?)rPr.Element(A + "latin")?.Attribute("typeface") is { Length: > 0 } f)
            {
                var nombre = Fuente(f, tema);
                cuenta[nombre] = cuenta.GetValueOrDefault(nombre) + 1;
            }
        }

        return cuenta.Count == 0 ? (forma.Descendants(A + "t").Any() ? tema.Menor : string.Empty) : cuenta.MaxBy(kv => kv.Value).Key;
    }

    /// <summary>«+mn-lt» y «+mj-lt» son la letra del cuerpo y la de titulos del tema.</summary>
    private static string Fuente(string nombre, TemaDelLibro tema) => nombre switch
    {
        "+mn-lt" or "+mn-ea" or "+mn-cs" => tema.Menor,
        "+mj-lt" or "+mj-ea" or "+mj-cs" => tema.Mayor,
        _ => nombre,
    };

    /// <summary>
    /// La familia de CSS de una letra de Office, con las que se le parecen por si no esta en la PC
    /// (Arial y Liberation Sans miden igual; Carlito es Calibri).
    /// </summary>
    private static string Familia(string fuente)
    {
        var f = fuente.Replace("'", string.Empty);
        var resto = f switch
        {
            "Arial" => "'Liberation Sans',Arimo,sans-serif",
            "Calibri" => "Carlito,'Segoe UI',sans-serif",
            "Cambria Math" => "'STIX Two Math','Latin Modern Math','Times New Roman',serif",
            "Cambria" or "Times New Roman" or "Georgia" or "Garamond" or "Book Antiqua" => "'Times New Roman',serif",
            "Courier New" or "Consolas" or "Lucida Console" => "monospace",
            _ when f.Contains("Narrow", StringComparison.OrdinalIgnoreCase) => "'Arial Narrow',sans-serif",
            _ when f.StartsWith("Aptos", StringComparison.Ordinal) => "Calibri,Carlito,'Segoe UI',sans-serif",
            _ => "Arial,sans-serif",
        };
        return "'" + f + "'," + resto;
    }

    // ------------------------------------------------------------------ el cuadro de texto

    /// <summary>
    /// El texto de una forma (xdr:txBody) en su caja: «m» lleva la caja de la forma (0..cx, 0..cy
    /// EMU) a la hoja; «textoEn» es el rectangulo de texto de la figura. true si se escribio algo.
    /// </summary>
    private static bool Texto(XElement sp, Matriz m, double cx, double cy, Caja textoEn, Lienzo lz)
    {
        var cuerpo = sp.Element(Xdr + "txBody");

        if (cuerpo is null)
        {
            return false;
        }

        var ctx = lz.Ctx;
        var tema = ctx.TemaLibro;
        var estilo = sp.Element(Xdr + "style");
        var refLetra = estilo?.Element(A + "fontRef");
        var colorBase = ColoresDeOffice.De(refLetra, tema.Colores) ?? new ColorOffice(tema.Colores.Count > 1 ? tema.Colores[1] : "000000", 1);
        var fuenteBase = (string?)refLetra?.Attribute("idx") == "major" ? tema.Mayor : tema.Menor;
        var bodyPr = cuerpo.Element(A + "bodyPr");
        var lstStyle = cuerpo.Element(A + "lstStyle");
        var parrafos = cuerpo.Elements(A + "p").ToList();

        // El texto ligado: la celda de textlink (de esta hoja si no dice otra).
        TextoLigado? ligado = null;

        if ((string?)sp.Attribute("textlink") is { Length: > 0 } tl && Celda(tl, ctx) is var (hojaL, filaL, colL))
        {
            var guardado = string.Join("\n", parrafos.Select(p => string.Concat(p.Descendants(A + "t").Select(t => t.Value))));
            ligado = new TextoLigado(ctx.Ligados++, hojaL, filaL, colL, guardado);
        }

        var hayTexto = ligado is not null || parrafos.Any(p => p.Descendants(A + "t").Any(t => t.Value.Trim().Length > 0)
                                                          || p.Descendants(M + "t").Any(t => t.Value.Trim().Length > 0));

        if (!hayTexto)
        {
            return false;
        }

        // La caja del texto en la hoja: sin giro aparte (el giro va en el foreignObject).
        var (x0, y0) = m.Aplicar(textoEn.X, textoEn.Y);
        var (x1, y1) = m.Aplicar(textoEn.X2, textoEn.Y);
        var (x2, y2) = m.Aplicar(textoEn.X, textoEn.Y2);
        var (mx, my) = m.Aplicar(textoEn.X + textoEn.Ancho / 2, textoEn.Y + textoEn.Alto / 2);
        var ancho = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        var alto = Math.Sqrt((x2 - x0) * (x2 - x0) + (y2 - y0) * (y2 - y0));
        var giro = Math.Atan2(y1 - y0, x1 - x0) * 180 / Math.PI;

        // Un espejo no voltea el texto (flipH lo deja igual; flipV lo deja de cabeza, como Office).
        if (m.A * m.D - m.B * m.C < 0)
        {
            giro += 180;
        }

        giro += Numero((string?)bodyPr?.Attribute("rot")) / 60000.0;

        if ((string?)bodyPr?.Attribute("upright") is "1" or "true")
        {
            giro = 0;
        }

        // Texto vertical: el cuadro se gira y se cambian ancho y alto.
        var vert = (string?)bodyPr?.Attribute("vert") ?? "horz";

        if (vert is "vert" or "eaVert" or "wordArtVert" or "mongolianVert")
        {
            giro += 90;
            (ancho, alto) = (alto, ancho);
        }
        else if (vert is "vert270" or "wordArtVertRtl")
        {
            giro += 270;
            (ancho, alto) = (alto, ancho);
        }

        giro %= 360;

        if (giro < 0)
        {
            giro += 360;
        }

        double Ins(string n, double porOmision) => (string?)bodyPr?.Attribute(n) is { } v ? Numero(v) / Emu : porOmision;
        var (iz, ar, de, ab) = (Ins("lIns", 7.2), Ins("tIns", 3.6), Ins("rIns", 7.2), Ins("bIns", 3.6));
        var sinAjuste = (string?)bodyPr?.Attribute("wrap") == "none";
        var anclaje = (string?)bodyPr?.Attribute("anchor") switch { "ctr" => "center", "b" => "flex-end", _ => "flex-start" };

        // vertOverflow / horzOverflow="clip" no recortan: con una letra que no es la de Excel el texto
        // mide un poco distinto, y en los cuadros viejos (los de Cadenas y Castillos, de un .xls) la
        // letra no cabe en su cuadro; recortado, la «h» del croquis quedaba en media letra. Es mejor
        // que se salga un poco a que se corte; lo que se sale cuenta para la caja de la figura.
        const bool recortar = false;
        var autoAjuste = bodyPr?.Element(A + "normAutofit");
        var escalaLetra = autoAjuste?.Attribute("fontScale") is { } fs ? Math.Clamp(Numero((string?)fs) / 100000, 0.1, 1) : 1;
        var menosRenglon = autoAjuste?.Attribute("lnSpcReduction") is { } lr ? Math.Clamp(Numero((string?)lr) / 100000, 0, 0.9) : 0;

        // Lo que vale para todo el cuadro: la letra y el color del estilo, y el nivel 1 de su lista.
        var base0 = Letras.PorOmision(colorBase.Rgb, fuenteBase);
        base0 = ConPropiedades(base0, lstStyle?.Element(A + "lvl1pPr")?.Element(A + "defRPr"), tema);

        // Si todos los tramos dicen su letra, el cuadro lleva la que mas usan (la del tema no la usa
        // ninguno): asi los tramos no la repiten y ninguno hereda una que no pidio.
        var letrasDeTramos = parrafos.SelectMany(p => p.Elements().Where(e => e.Name == A + "r" || e.Name == A + "fld"))
            .Select(r => (string?)r.Element(A + "rPr")?.Element(A + "latin")?.Attribute("typeface")).ToList();

        if (letrasDeTramos.Count > 0 && letrasDeTramos.All(f => f is { Length: > 0 }))
        {
            base0 = base0 with { Fuente = letrasDeTramos.GroupBy(f => Fuente(f!, tema)).MaxBy(g => g.Count())!.Key };
        }
        var (anchoC, altoC) = (Math.Max(ancho, 1), Math.Max(alto, 1));
        var (fx, fy) = (mx - anchoC / 2, my - altoC / 2);
        var sb = lz.Sb;
        sb.Append("<foreignObject x=\"").Append(N(fx)).Append("\" y=\"").Append(N(fy)).Append("\" width=\"").Append(N(anchoC)).Append("\" height=\"")
          .Append(N(altoC)).Append("\" style=\"overflow:visible\"");

        if (Math.Abs(giro) > 0.01)
        {
            sb.Append(" transform=\"rotate(").Append(N(giro)).Append(' ').Append(N(mx)).Append(' ').Append(N(my)).Append(")\"");
        }

        sb.Append("><div xmlns=\"http://www.w3.org/1999/xhtml\" style=\"box-sizing:border-box;width:").Append(N(anchoC)).Append("px;height:")
          .Append(N(altoC)).Append("px;padding:").Append(N(ar)).Append("px ").Append(N(de)).Append("px ").Append(N(ab)).Append("px ").Append(N(iz))
          .Append("px;display:flex;flex-direction:column;justify-content:").Append(anclaje).Append(";overflow:").Append(recortar ? "hidden" : "visible")
          .Append(";font-size:").Append(N(base0.Tamano * escalaLetra)).Append("px");

        if (base0.Color != "000000")
        {
            sb.Append(";color:#").Append(base0.Color);
        }

        if (!string.Equals(base0.Fuente, lz.Letra, StringComparison.Ordinal))
        {
            sb.Append(";font-family:").Append(Escapar(Familia(base0.Fuente)));
        }

        sb.Append("\">");

        // Lo que mide el texto (a ojo: media letra por caracter), para que la figura no corte lo que se sale del cuadro.
        var anchoTexto = 0.0;
        var altoTexto = 0.0;
        var primero = true;

        foreach (var p in parrafos)
        {
            var (anchoP, altoP) = Parrafo(p, lstStyle, base0, escalaLetra, menosRenglon, sinAjuste, ligado, primero, lz);
            primero = false;
            anchoTexto = Math.Max(anchoTexto, anchoP);
            altoTexto += altoP;
        }

        sb.Append("</div></foreignObject>");

        // Hasta donde llega: la caja, y lo que se sale de ella segun su alineacion y su anclaje.
        var adentroX = anchoC - iz - de;
        var adentroY = altoC - ar - ab;
        var salX = sinAjuste ? Math.Max(0, anchoTexto - adentroX) : 0;
        var salY = recortar ? 0 : Math.Max(0, altoTexto - adentroY);
        var (sx1, sx2) = (fx - salX, fx + anchoC + salX);
        var (sy1, sy2) = anclaje switch
        {
            "center" => (fy - salY / 2, fy + altoC + salY / 2),
            "flex-end" => (fy - salY, fy + altoC),
            _ => (fy, fy + altoC + salY),
        };

        if (Math.Abs(giro) > 0.01)
        {
            // Girado: la caja de lo girado.
            var r = Math.Sqrt((sx2 - sx1) * (sx2 - sx1) + (sy2 - sy1) * (sy2 - sy1)) / 2;
            lz.Tinta(mx, my, r);
        }
        else
        {
            lz.Tinta(sx1, sy1);
            lz.Tinta(sx2, sy2);
        }

        return true;
    }

    /// <summary>
    /// Un parrafo: su alineacion y sus tramos. Devuelve lo que mide a ojo (ancho y alto en puntos).
    /// El primer parrafo de un cuadro ligado lleva el hueco del texto ligado; los demas, nada.
    /// </summary>
    private static (double Ancho, double Alto) Parrafo(XElement p, XElement? lstStyle, Letras base0, double escala, double menosRenglon,
        bool sinAjuste, TextoLigado? ligado, bool primero, Lienzo lz)
    {
        var tema = lz.Ctx.TemaLibro;
        var pPr = p.Element(A + "pPr");
        var nivel = Math.Clamp(Entero((string?)pPr?.Attribute("lvl")) + 1, 1, 9);
        var pLista = lstStyle?.Element(A + $"lvl{nivel}pPr");
        var letras = ConPropiedades(base0, pLista?.Element(A + "defRPr"), tema);
        letras = ConPropiedades(letras, pPr?.Element(A + "defRPr"), tema);
        var algn = (string?)pPr?.Attribute("algn") ?? (string?)pLista?.Attribute("algn") ?? "l";

        // Una ecuacion en su propio parrafo se centra (m:jc de m:oMathPara, centerGroup por omision).
        if (p.Element(A14 + "m")?.Element(M + "oMathPara") is { } omp && p.Elements(A + "r").All(r => r.Descendants(A + "t").All(t => t.Value.Trim().Length == 0)))
        {
            algn = (string?)omp.Element(M + "oMathParaPr")?.Element(M + "jc")?.Attribute(M + "val") switch
            {
                "left" => "l",
                "right" => "r",
                _ => "ctr",
            };
        }

        var alinear = algn switch { "ctr" => "center", "r" => "right", "just" or "justLow" or "dist" or "thaiDist" => "justify", _ => "left" };
        var flex = algn switch { "ctr" => "center", "r" => "flex-end", _ => "flex-start" };
        var sb = lz.Sb;

        // Interlineado: «sencillo» es 1.2 veces la letra; spcPct lo multiplica y spcPts lo fija.
        var lnSpc = pPr?.Element(A + "lnSpc") ?? pLista?.Element(A + "lnSpc");
        string? renglon = null;

        if (lnSpc?.Element(A + "spcPct") is { } pct)
        {
            renglon = N3(1.2 * Numero((string?)pct.Attribute("val")) / 100000 * (1 - menosRenglon));
        }
        else if (lnSpc?.Element(A + "spcPts") is { } pts)
        {
            renglon = N(Numero((string?)pts.Attribute("val")) / 100) + "px";
        }
        else if (menosRenglon > 0)
        {
            renglon = N3(1.2 * (1 - menosRenglon));
        }

        double Espacio(XElement? e) => e?.Element(A + "spcPts") is { } sp
            ? Numero((string?)sp.Attribute("val")) / 100
            : e?.Element(A + "spcPct") is { } pc ? Numero((string?)pc.Attribute("val")) / 100000 * letras.Tamano * 1.2 : 0;
        var antes = Espacio(pPr?.Element(A + "spcBef") ?? pLista?.Element(A + "spcBef"));
        var despues = Espacio(pPr?.Element(A + "spcAft") ?? pLista?.Element(A + "spcAft"));
        var sangria = Numero((string?)(pPr?.Attribute("marL") ?? pLista?.Attribute("marL"))) / Emu;
        var primeraLinea = Numero((string?)(pPr?.Attribute("indent") ?? pLista?.Attribute("indent"))) / Emu;

        var estiloP = new StringBuilder();

        if (sinAjuste)
        {
            estiloP.Append("display:flex;justify-content:").Append(flex).Append(";white-space:pre");
        }
        else
        {
            estiloP.Append("text-align:").Append(alinear).Append(";white-space:pre-wrap;overflow-wrap:break-word");
        }

        if (renglon is not null)
        {
            estiloP.Append(";line-height:").Append(renglon);
        }

        if (antes > 0)
        {
            estiloP.Append(";margin-top:").Append(N(antes)).Append("px");
        }

        if (despues > 0)
        {
            estiloP.Append(";margin-bottom:").Append(N(despues)).Append("px");
        }

        if (sangria > 0)
        {
            estiloP.Append(";padding-left:").Append(N(sangria)).Append("px");
        }

        if (Math.Abs(primeraLinea) > 0.01 && !sinAjuste)
        {
            estiloP.Append(";text-indent:").Append(N(primeraLinea)).Append("px");
        }

        // Un cuadro ligado sin a:fld (o con otro texto) muestra solo la celda, con la letra de su primer tramo.
        var tramos = p.Elements().Where(e => e.Name == A + "r" || e.Name == A + "br" || e.Name == A + "fld" || e.Name == A14 + "m").ToList();

        if (ligado is not null)
        {
            if (!primero)
            {
                return (0, 0);
            }

            var fld = p.Elements(A + "fld").FirstOrDefault(f => (string?)f.Attribute("type") == "TxLink")
                      ?? p.Elements(A + "fld").FirstOrDefault() ?? p.Elements(A + "r").FirstOrDefault();
            tramos = fld is null ? new List<XElement>() : new List<XElement> { fld };
        }

        var tamano = letras.Tamano;
        var largo = 0.0;

        // Vacio: un renglon del tamaño de su final (endParaRPr).
        if (tramos.Count == 0 && ligado is null)
        {
            var fin = ConPropiedades(letras, p.Element(A + "endParaRPr"), tema);
            sb.Append("<div style=\"").Append(estiloP).Append(";font-size:").Append(N(fin.Tamano * escala)).Append("px\"><br/></div>");
            return (0, fin.Tamano * escala * 1.2 + antes + despues);
        }

        sb.Append("<div style=\"").Append(estiloP).Append("\">");

        if (sinAjuste)
        {
            sb.Append("<span style=\"text-align:").Append(alinear).Append("\">");
        }

        var renglones = 1;
        var largoRenglon = 0.0;

        foreach (var t in tramos)
        {
            if (t.Name == A + "br")
            {
                sb.Append("<br/>");
                renglones++;
                largo = Math.Max(largo, largoRenglon);
                largoRenglon = 0;
                continue;
            }

            if (t.Name == A14 + "m")
            {
                var html = Ecuacion(t, letras, escala, lz);
                sb.Append(html.Html);
                largoRenglon += html.Ancho;

                // Una ecuacion de varios pisos (fraccion, arreglo) es mas alta que un renglon.
                tamano = Math.Max(tamano, html.Tamano * html.Alto * 1.1);
                continue;
            }

            var l = ConPropiedades(letras, t.Element(A + "rPr"), tema);
            var texto = string.Concat(t.Elements(A + "t").Select(x => x.Value)).Replace('\v', '\n');
            tamano = Math.Max(tamano, l.Tamano);
            sb.Append("<span style=\"").Append(Estilo(l, letras, escala, lz)).Append("\">");

            if (ligado is not null)
            {
                // El hueco: lo pone quien pinta (el texto de la celda de ahora).
                lz.Hueco(ligado);
                lz.Textos.Add(ligado.Guardado);
                largoRenglon += ligado.Guardado.Length * 0.55 * l.Tamano * escala;
            }
            else
            {
                if (l.Fuente == "Cambria Math")
                {
                    sb.Append(LetrasMatematicas(texto, cursivaPorOmision: false));
                }
                else
                {
                    sb.Append(Escapar(texto));
                }

                lz.Textos.Add(texto);
                largoRenglon += texto.Length * 0.55 * l.Tamano * escala * (l.Negrita ? 1.08 : 1);
                renglones += texto.Count(ch => ch == '\n');
            }

            sb.Append("</span>");
        }

        if (sinAjuste)
        {
            sb.Append("</span>");
        }

        sb.Append("</div>");
        largo = Math.Max(largo, largoRenglon);
        return (largo + sangria, renglones * tamano * escala * 1.2 + antes + despues);
    }

    /// <summary>Las propiedades de un tramo (a:rPr, a:defRPr, a:endParaRPr) sobre las que ya trae.</summary>
    private static Letras ConPropiedades(Letras l, XElement? rPr, TemaDelLibro tema)
    {
        if (rPr is null)
        {
            return l;
        }

        bool? Si(string n) => (string?)rPr.Attribute(n) switch { "1" or "true" => true, "0" or "false" => false, _ => null };
        var tamano = rPr.Attribute("sz") is { } sz && Numero((string?)sz) > 0 ? Numero((string?)sz) / 100 : l.Tamano;
        var u = (string?)rPr.Attribute("u");
        var strike = (string?)rPr.Attribute("strike");
        var color = ColoresDeOffice.De(rPr.Element(A + "solidFill"), tema.Colores)?.Rgb ?? l.Color;
        var fuente = (string?)rPr.Element(A + "latin")?.Attribute("typeface") is { Length: > 0 } f ? Fuente(f, tema) : l.Fuente;
        return l with
        {
            Tamano = tamano,
            Negrita = Si("b") ?? l.Negrita,
            Cursiva = Si("i") ?? l.Cursiva,
            Subrayado = u is null ? l.Subrayado : u != "none",
            Tachado = strike is null ? l.Tachado : strike != "noStrike",
            Base = rPr.Attribute("baseline") is { } b ? Numero((string?)b) / 100000 : l.Base,
            Color = color,
            Fuente = fuente,
            Mayusculas = (string?)rPr.Attribute("cap") ?? l.Mayusculas,
        };
    }

    /// <summary>El estilo de un tramo: solo lo que cambia contra lo del cuadro (su letra, su color).</summary>
    private static string Estilo(Letras l, Letras delCuadro, double escala, Lienzo lz)
    {
        var sb = new StringBuilder();
        var tamano = l.Tamano * escala;

        if (Math.Abs(l.Base) > 1e-6)
        {
            // Sub y superindice: dos tercios del tamaño, subido o bajado lo que dice baseline.
            sb.Append("font-size:").Append(N(tamano * 2 / 3)).Append("px;vertical-align:").Append(N(l.Base * tamano)).Append("px");
        }
        else
        {
            sb.Append("font-size:").Append(N(tamano)).Append("px");
        }

        if (l.Negrita)
        {
            sb.Append(";font-weight:700");
        }

        if (l.Cursiva)
        {
            sb.Append(";font-style:italic");
        }

        if (l.Subrayado || l.Tachado)
        {
            sb.Append(";text-decoration:").Append(l.Subrayado ? "underline" : string.Empty).Append(l.Subrayado && l.Tachado ? " " : string.Empty)
              .Append(l.Tachado ? "line-through" : string.Empty);
        }

        if (l.Color != delCuadro.Color)
        {
            sb.Append(";color:#").Append(l.Color);
        }

        // La letra del cuadro es la que hereda el tramo (la del cuadro, o la del ancla si es la misma).
        if (!string.Equals(l.Fuente, delCuadro.Fuente, StringComparison.Ordinal))
        {
            sb.Append(";font-family:").Append(Escapar(Familia(l.Fuente)));
        }

        if (l.Mayusculas == "all")
        {
            sb.Append(";text-transform:uppercase");
        }
        else if (l.Mayusculas == "small")
        {
            sb.Append(";font-variant:small-caps");
        }

        return sb.ToString();
    }

    /// <summary>La celda de un textlink («$C$5», «'Hoja 1'!C5» o un nombre del libro): hoja, renglon y columna.</summary>
    private static (string Hoja, int Fila, int Columna)? Celda(string textlink, Contexto ctx)
    {
        var t = textlink.Trim().TrimStart('=');

        if (GraficasDeHoja.Referencia(t, ctx.Hoja.Nombre) is { } r)
        {
            return (ctx.Libro.Info(r.Hoja)?.Nombre ?? r.Hoja, r.Rango.Fila1, r.Rango.Columna1);
        }

        return ctx.Libro.Nombres.TryGetValue(t, out var n) ? (n.Hoja, n.Rango.Fila1, n.Rango.Columna1) : null;
    }

    // ------------------------------------------------------------------ letras matematicas

    /// <summary>
    /// Las letras matematicas de Unicode (𝑀 U+1D440, 𝐌 negrita, 𝑴, ℎ) como letras normales en
    /// cursiva o negrita, para que se vean con cualquier letra. «cursivaPorOmision»: en una ecuacion
    /// las letras sueltas van en cursiva aunque esten escritas normales, como en Office.
    /// </summary>
    private static string LetrasMatematicas(string texto, bool cursivaPorOmision)
    {
        var sb = new StringBuilder();
        var tramo = new StringBuilder();
        var (negritaT, cursivaT) = (false, false);

        void Cerrar()
        {
            if (tramo.Length == 0)
            {
                return;
            }

            var s = Escapar(tramo.ToString());

            if (negritaT || cursivaT)
            {
                sb.Append("<span style=\"").Append(cursivaT ? "font-style:italic" : "font-style:normal").Append(negritaT ? ";font-weight:700" : string.Empty)
                  .Append("\">").Append(s).Append("</span>");
            }
            else
            {
                sb.Append(s);
            }

            tramo.Clear();
        }

        foreach (var runa in texto.EnumerateRunes())
        {
            var v = runa.Value;
            string letra;
            bool negrita = false, cursiva = false;

            if (v == 0x210E)
            {
                (letra, cursiva) = ("h", true);
            }
            else if (v >= 0x1D400 && v <= 0x1D4CF)
            {
                // Negrita, cursiva y negrita cursiva: A-Z y a-z de 52 en 52.
                var k = v - 0x1D400;
                var bloque = k / 52;
                var i = k % 52;
                letra = ((char)(i < 26 ? 'A' + i : 'a' + i - 26)).ToString();
                negrita = bloque is 0 or 2;
                cursiva = bloque is 1 or 2;

                if (bloque > 2)
                {
                    letra = runa.ToString();
                    negrita = cursiva = false;
                }
            }
            else if (v >= 0x1D7CE && v <= 0x1D7D7)
            {
                (letra, negrita) = (((char)('0' + v - 0x1D7CE)).ToString(), true);
            }
            else
            {
                letra = runa.ToString();
                cursiva = cursivaPorOmision && Rune.IsLetter(runa) && v < 0x2000;
            }

            if (negrita != negritaT || cursiva != cursivaT)
            {
                Cerrar();
                (negritaT, cursivaT) = (negrita, cursiva);
            }

            tramo.Append(letra);
        }

        Cerrar();
        return sb.ToString();
    }

    // ------------------------------------------------------------------ ecuaciones (OMML)

    /// <summary>
    /// Una ecuacion de Office (a14:m) en HTML, con lo que mide a ojo (ancho en puntos, alto en
    /// renglones y el tamaño de su letra: el de sus tramos, que traen su a:rPr).
    /// </summary>
    private static (string Html, double Ancho, double Alto, double Tamano) Ecuacion(XElement m, Letras letras, double escala, Lienzo lz)
    {
        var sb = new StringBuilder();
        var texto = new StringBuilder();
        var tamanos = m.Descendants(M + "r").Select(r => Numero((string?)r.Element(A + "rPr")?.Attribute("sz")) / 100).Where(t => t > 0).ToList();
        var tamano = (tamanos.Count > 0 ? tamanos.GroupBy(t => t).MaxBy(g => g.Count())!.Key : letras.Tamano) * escala;
        sb.Append("<span style=\"font-family:").Append(Escapar(Familia("Cambria Math"))).Append(";font-style:normal;font-weight:400;white-space:nowrap;font-size:")
          .Append(N(tamano)).Append("px;line-height:1.15\">");

        foreach (var e in m.Elements())
        {
            if (e.Name == M + "oMathPara")
            {
                var primera = true;

                foreach (var om in e.Elements(M + "oMath"))
                {
                    sb.Append(primera ? string.Empty : "<br/>");
                    sb.Append(Omml(om, letras, escala, texto));
                    primera = false;
                }
            }
            else if (e.Name == M + "oMath")
            {
                sb.Append(Omml(e, letras, escala, texto));
            }
        }

        sb.Append("</span>");
        lz.Textos.Add(texto.ToString());
        var alto = m.Descendants(M + "oMath").Select(x => Alto(x)).DefaultIfEmpty(1).Max();
        return (sb.ToString(), texto.Length * 0.5 * tamano, alto, tamano);
    }

    /// <summary>
    /// Un delimitador que crece con lo que encierra: un trazo (SVG dentro del HTML) que se estira al
    /// alto del renglon de la ecuacion, como los de Office; los que no se conocen, su letra.
    /// </summary>
    private static string Estirado(string c)
    {
        var d = c switch
        {
            "(" => "M8 1Q0 50 8 99",
            ")" => "M2 1Q10 50 2 99",
            "[" => "M8 1H3V99H8",
            "]" => "M2 1H7V99H2",
            "{" => "M9 1Q4 1 4 10V40Q4 50 0 50Q4 50 4 60V90Q4 99 9 99",
            "}" => "M1 1Q6 1 6 10V40Q6 50 10 50Q6 50 6 60V90Q6 99 1 99",
            "|" => "M5 0V100",
            "‖" => "M3 0V100M7 0V100",
            "⟨" or "〈" => "M8 1L2 50L8 99",
            "⟩" or "〉" => "M2 1L8 50L2 99",
            "⌊" => "M3 0V99H8",
            "⌋" => "M7 0V99H2",
            "⌈" => "M8 1H3V100",
            "⌉" => "M2 1H7V100",
            _ => null,
        };

        return d is null
            ? "<span style=\"align-self:center\">" + Escapar(c) + "</span>"
            : "<span style=\"display:flex;width:0.42em;margin:0 0.06em\"><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 100\" preserveAspectRatio=\"none\" "
              + "style=\"width:100%;height:100%;overflow:visible\"><path d=\"" + d + "\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.2\" "
              + "vector-effect=\"non-scaling-stroke\"/></svg></span>";
    }

    /// <summary>
    /// Lo alto de un pedazo de ecuacion, en renglones: para que crezcan las llaves y los parentesis,
    /// y para que la figura no corte una ecuacion que se sale de su cuadro (los indices arriba y
    /// abajo hacen mas alto el renglon).
    /// </summary>
    private static double Alto(XElement? e) => e is null ? 1 : e.Name.LocalName switch
    {
        "f" when (string?)e.Element(M + "fPr")?.Element(M + "type")?.Attribute(M + "val") is not ("lin" or "skw") =>
            (Alto(e.Element(M + "num")) + Alto(e.Element(M + "den"))) * 0.9,
        "eqArr" => e.Elements(M + "e").Sum(x => Alto(x)),
        "m" => e.Elements(M + "mr").Sum(mr => mr.Elements(M + "e").Select(x => Alto(x)).DefaultIfEmpty(1).Max()),
        "nary" => Math.Max(1.6, Alto(e.Element(M + "e"))),
        "sSubSup" or "sPre" => Math.Max(1.6, Alto(e.Element(M + "e"))),
        "sSub" or "sSup" => Math.Max(1.3, Alto(e.Element(M + "e"))),
        "rad" => Alto(e.Element(M + "e")) + 0.15,
        "acc" or "bar" or "limLow" or "limUpp" or "groupChr" => Alto(e.Element(M + "e")) + 0.35,
        _ => e.Elements().Select(x => Alto(x)).DefaultIfEmpty(1).Max(),
    };

    /// <summary>Los hijos de un pedazo de ecuacion, uno tras otro.</summary>
    private static string Hijos(XElement? e, Letras l, double escala, StringBuilder texto) =>
        e is null ? string.Empty : string.Concat(e.Elements().Select(x => Omml(x, l, escala, texto)));

    private static string Val(XElement? e, string porOmision) => (string?)e?.Attribute(M + "val") ?? porOmision;

    /// <summary>Una apilada de pedazos (de arriba abajo), centrados o a la izquierda, con su linea base en «base».</summary>
    private static string Pila(string alinear, string vertical, double renglon, params string[] pisos) =>
        "<span style=\"display:inline-flex;flex-direction:column;align-items:" + alinear + ";vertical-align:" + vertical + ";line-height:"
        + N3(renglon) + "\">" + string.Concat(pisos.Select(p => "<span>" + p + "</span>")) + "</span>";

    /// <summary>Un pedazo de una ecuacion de Office (OMML) en HTML.</summary>
    private static string Omml(XElement e, Letras l, double escala, StringBuilder texto)
    {
        const string Chico = "<span style=\"font-size:70%\">";
        string Sub(XElement? x) => Chico + Hijos(x, l, escala, texto) + "</span>";

        switch (e.Name.LocalName)
        {
            case "oMath":
            case "e":
            case "num":
            case "den":
            case "sub":
            case "sup":
            case "deg":
            case "lim":
            case "fName":
            case "box":
                return Hijos(e, l, escala, texto);
            case "r":
            {
                var t = string.Concat(e.Elements(M + "t").Select(x => x.Value));
                texto.Append(t);
                var rPr = e.Element(M + "rPr");
                var normal = rPr?.Element(M + "nor") is not null || Val(rPr?.Element(M + "sty"), "i") is "p" or "b";
                var tamano = (string?)e.Element(A + "rPr")?.Attribute("sz") is { } sz && Numero(sz) > 0 ? Numero(sz) / 100 * escala : 0;
                var color = ColoresDeOffice.De(e.Element(A + "rPr")?.Element(A + "solidFill"), Array.Empty<string>())?.Rgb;
                var estilo = (tamano > 0 && Math.Abs(tamano - l.Tamano * escala) > 0.01 ? "font-size:" + N(tamano) + "px;" : string.Empty)
                             + (color is not null && color != l.Color ? "color:#" + color + ";" : string.Empty)
                             + (Val(rPr?.Element(M + "sty"), string.Empty) is "b" or "bi" ? "font-weight:700;" : string.Empty);
                var html = LetrasMatematicas(t, cursivaPorOmision: !normal);
                return estilo.Length > 0 ? "<span style=\"" + estilo.TrimEnd(';') + "\">" + html + "</span>" : html;
            }
            case "f":
            {
                var tipo = Val(e.Element(M + "fPr")?.Element(M + "type"), "bar");
                var num = Hijos(e.Element(M + "num"), l, escala, texto);
                var den = Hijos(e.Element(M + "den"), l, escala, texto);

                if (tipo is "lin" or "skw")
                {
                    return num + "/" + den;
                }

                var raya = tipo == "noBar" ? string.Empty : "border-bottom:0.07em solid currentColor;";
                return "<span style=\"display:inline-flex;flex-direction:column;align-items:center;vertical-align:middle;margin:0 0.12em;line-height:1.15\">"
                       + "<span style=\"padding:0 0.15em;" + raya + "\">" + num + "</span><span style=\"padding:0 0.15em\">" + den + "</span></span>";
            }
            case "sSub":
                return Hijos(e.Element(M + "e"), l, escala, texto) + "<span style=\"font-size:70%;vertical-align:-0.35em\">"
                       + Hijos(e.Element(M + "sub"), l, escala, texto) + "</span>";
            case "sSup":
                return Hijos(e.Element(M + "e"), l, escala, texto) + "<span style=\"font-size:70%;vertical-align:0.6em\">"
                       + Hijos(e.Element(M + "sup"), l, escala, texto) + "</span>";
            case "sSubSup":
            {
                // El sub y el super uno sobre otro, a la derecha de la base: la pila sube su primer piso
                // (el super) y el segundo queda abajo de la linea.
                var b = Hijos(e.Element(M + "e"), l, escala, texto);
                var arriba = Hijos(e.Element(M + "sup"), l, escala, texto);
                var abajo = Hijos(e.Element(M + "sub"), l, escala, texto);
                return b + "<span style=\"display:inline-flex;flex-direction:column;vertical-align:0.62em;font-size:70%;line-height:1.05;margin-left:0.04em\">"
                       + "<span>" + arriba + "</span><span>" + abajo + "</span></span>";
            }
            case "sPre":
            {
                var arriba = Hijos(e.Element(M + "sup"), l, escala, texto);
                var abajo = Hijos(e.Element(M + "sub"), l, escala, texto);
                return "<span style=\"display:inline-flex;flex-direction:column;align-items:flex-end;vertical-align:0.62em;font-size:70%;line-height:1.05;margin-right:0.04em\">"
                       + "<span>" + arriba + "</span><span>" + abajo + "</span></span>" + Hijos(e.Element(M + "e"), l, escala, texto);
            }
            case "d":
            {
                var dPr = e.Element(M + "dPr");
                var abre = Val(dPr?.Element(M + "begChr"), "(");
                var cierra = Val(dPr?.Element(M + "endChr"), ")");
                var separa = Val(dPr?.Element(M + "sepChr"), "|");
                var partes = e.Elements(M + "e").ToList();
                var dentro = string.Join("<span style=\"margin:0 0.15em\">" + Escapar(separa) + "</span>", partes.Select(x => Hijos(x, l, escala, texto)));
                var alto = partes.Select(x => Alto(x)).DefaultIfEmpty(1).Max();
                texto.Append(abre).Append(cierra);

                // El delimitador crece con lo que encierra: en un renglon, su letra; mas alto (una llave
                // con un arreglo de dos ecuaciones), un trazo estirado al alto de lo de adentro.
                if (alto <= 1.3)
                {
                    return Escapar(abre) + dentro + Escapar(cierra);
                }

                return "<span style=\"display:inline-flex;align-items:stretch;vertical-align:middle\">" + (abre.Length > 0 ? Estirado(abre) : string.Empty)
                       + "<span style=\"display:inline-flex;align-items:center\">" + dentro + "</span>" + (cierra.Length > 0 ? Estirado(cierra) : string.Empty) + "</span>";
            }
            case "eqArr":
                return "<span style=\"display:inline-flex;flex-direction:column;align-items:flex-start;vertical-align:middle;line-height:1.2;margin:0 0.1em\">"
                       + string.Concat(e.Elements(M + "e").Select(x => "<span>" + Hijos(x, l, escala, texto) + "</span>")) + "</span>";
            case "m":
            {
                var filas = e.Elements(M + "mr").ToList();
                var columnas = filas.Select(f => f.Elements(M + "e").Count()).DefaultIfEmpty(1).Max();
                return "<span style=\"display:inline-grid;grid-template-columns:repeat(" + Math.Max(1, columnas).ToString(Inv)
                       + ",auto);column-gap:0.8em;row-gap:0.1em;align-items:center;justify-items:center;vertical-align:middle;margin:0 0.1em\">"
                       + string.Concat(filas.SelectMany(f => f.Elements(M + "e")).Select(x => "<span>" + Hijos(x, l, escala, texto) + "</span>")) + "</span>";
            }
            case "rad":
            {
                var sinGrado = Val(e.Element(M + "radPr")?.Element(M + "degHide"), "0") is "1" or "on" or "true";
                var grado = sinGrado ? string.Empty : Hijos(e.Element(M + "deg"), l, escala, texto);
                texto.Append('√');
                return "<span style=\"white-space:nowrap\">" + (grado.Length > 0 ? "<span style=\"font-size:60%;vertical-align:0.9em;margin-right:-0.3em\">" + grado + "</span>" : string.Empty)
                       + "√<span style=\"border-top:0.07em solid currentColor;padding:0.05em 0.1em 0 0.1em\">" + Hijos(e.Element(M + "e"), l, escala, texto) + "</span></span>";
            }
            case "nary":
            {
                var nPr = e.Element(M + "naryPr");
                var signo = Val(nPr?.Element(M + "chr"), "∫");
                var integral = signo is "∫" or "∬" or "∭" or "∮" or "∯" or "∰";
                var debajo = Val(nPr?.Element(M + "limLoc"), integral ? "subSup" : "undOvr") == "undOvr";
                var sinSub = Val(nPr?.Element(M + "subHide"), "0") is "1" or "on" or "true";
                var sinSup = Val(nPr?.Element(M + "supHide"), "0") is "1" or "on" or "true";
                var abajo = sinSub ? string.Empty : Sub(e.Element(M + "sub"));
                var arriba = sinSup ? string.Empty : Sub(e.Element(M + "sup"));
                var cuerpo = Hijos(e.Element(M + "e"), l, escala, texto);
                texto.Append(signo);
                var grande = "<span style=\"font-size:150%;line-height:1\">" + Escapar(signo) + "</span>";

                return debajo
                    ? Pila("center", "middle", 1.05, arriba, grande, abajo) + cuerpo
                    : grande + "<span style=\"display:inline-flex;flex-direction:column;vertical-align:0.62em;font-size:70%;line-height:1.3\"><span>"
                             + Hijos(e.Element(M + "sup"), l, escala, texto) + "</span><span>" + Hijos(e.Element(M + "sub"), l, escala, texto) + "</span></span>" + cuerpo;
            }
            case "func":
                return "<span style=\"font-style:normal\">" + Hijos(e.Element(M + "fName"), l, escala, texto) + "</span>&#8201;" + Hijos(e.Element(M + "e"), l, escala, texto);
            case "acc":
            {
                var acento = Val(e.Element(M + "accPr")?.Element(M + "chr"), "\u0302") switch
                {
                    "\u0300" => "`",
                    "\u0301" => "´",
                    "\u0302" => "ˆ",
                    "\u0303" => "˜",
                    "\u0304" or "\u0305" => "¯",
                    "\u0306" => "˘",
                    "\u0307" => "˙",
                    "\u0308" => "¨",
                    "\u030C" => "ˇ",
                    "\u20D7" => "→",
                    "\u20D6" => "←",
                    { } c => c,
                };
                return Pila("center", "bottom", 0.9, "<span style=\"font-size:80%\">" + Escapar(acento) + "</span>", Hijos(e.Element(M + "e"), l, escala, texto));
            }
            case "bar":
            {
                var arriba = Val(e.Element(M + "barPr")?.Element(M + "pos"), "bot") == "top";
                return "<span style=\"" + (arriba ? "border-top" : "border-bottom") + ":0.07em solid currentColor\">" + Hijos(e.Element(M + "e"), l, escala, texto) + "</span>";
            }
            case "limLow":
                return Pila("center", "top", 1.1, Hijos(e.Element(M + "e"), l, escala, texto), Sub(e.Element(M + "lim")));
            case "limUpp":
                return Pila("center", "bottom", 1.1, Sub(e.Element(M + "lim")), Hijos(e.Element(M + "e"), l, escala, texto));
            case "groupChr":
            {
                var gPr = e.Element(M + "groupChrPr");
                var arriba = Val(gPr?.Element(M + "pos"), "bot") == "top";
                var signo = "<span style=\"font-size:80%\">" + Escapar(Val(gPr?.Element(M + "chr"), arriba ? "⏞" : "⏟")) + "</span>";
                var cuerpo = Hijos(e.Element(M + "e"), l, escala, texto);
                return arriba ? Pila("center", "bottom", 0.9, signo, cuerpo) : Pila("center", "top", 0.9, cuerpo, signo);
            }
            case "borderBox":
                return "<span style=\"border:0.07em solid currentColor;padding:0 0.1em\">" + Hijos(e.Element(M + "e"), l, escala, texto) + "</span>";
            case "phant":
            {
                var ver = Val(e.Element(M + "phantPr")?.Element(M + "show"), "0") is "1" or "on" or "true";
                return ver ? Hijos(e.Element(M + "e"), l, escala, texto) : "<span style=\"visibility:hidden\">" + Hijos(e.Element(M + "e"), l, escala, texto) + "</span>";
            }
            default:
                // Las propiedades (…Pr, ctrlPr) no se ven; lo que no se conoce, sus pedazos.
                return e.Name.LocalName.EndsWith("Pr", StringComparison.Ordinal) ? string.Empty : Hijos(e, l, escala, texto);
        }
    }
}
