using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  UN PEDAZO DE HOJA COMO IMAGEN VECTORIAL, SIN EXCEL
//
//  Lo que hacia Excel con Range.CopyPicture (xlScreen, xlPicture): el rango tal como se ve, como dibujo
//  vectorial (EMF) que Word pega y que se ve nitido con cualquier zoom, al imprimir y en el PDF. Aqui lo
//  dibuja CadLink con la tabla de la memoria (TablaDeHoja.Extraer: los valores de ahora con su formato de
//  numero, sin lo oculto, las combinadas) como una escena del motor: los rellenos, los bordes de cada
//  celda con su grueso y su color, y los textos con su tamaño, negritas, color, alineacion y ajuste. La
//  escena se escribe como EMF con EmfDeEscena (la de los croquis y los dibujos de la memoria) y como SVG
//  para la vista previa: es la misma escena.
//
//  Como en Excel, un texto que no cabe y no se ajusta pasa a las celdas vacias de al lado (a la derecha
//  si va a la izquierda, a los dos lados si va centrado); si aun asi no cabe (o la celda se ajusta y no
//  caben sus renglones) la letra se achica lo necesario, en lugar de cortarse o salir «####». La letra es
//  Arial (la de los dibujos de la memoria; la que trae cualquier Windows), con el tamaño de la hoja.
//  Lo que no se dibuja: el texto girado (va derecho y achicado), la cursiva, las imagenes y formas de la
//  hoja (los croquis van aparte) y la cuadricula de Excel (las hojas de la empresa la llevan apagada).
//
//  Lo usa «CAPTURAS DE HOJAS A WORD» (Macros/WordDeCadLink.cs): cada captura va como su imagen, al ancho
//  que le pone la macro, una por pagina.
// ============================================================================

/// <summary>
/// Un pedazo de hoja como imagen vectorial de CadLink (sin Excel): en el Word un EMF, en la vista previa un SVG, centrado.
/// «AnchoPt»: lo que mide a lo ancho en la pagina (0 = su tamaño, como Excel al 100 %); nunca pasa del ancho ni del alto util.
/// </summary>
public sealed record BloqueHojaComoImagen(TablaMemoria Tabla, string Libro, double AnchoPt) : Bloque;

public static class HojaComoImagen
{
    /// <summary>Lo que se deja entre la orilla de la celda y su texto, pt (Excel deja unos 2 px).</summary>
    private const double Margen = 1.5;

    /// <summary>Lo mas que se achica una letra para que quepa.</summary>
    private const double Achicar = 0.45;

    /// <summary>El alto de un renglon de texto, en em (Arial con su interlineado).</summary>
    private const double Renglon = 1.15;

    /// <summary>La escena de la tabla, en pt (1 unidad = 1 pt, como Excel al 100 %).</summary>
    public static Escena2D Escena(TablaMemoria t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var xs = new double[t.AnchosPt.Count + 1];
        var ys = new double[t.Filas.Count + 1];

        for (var c = 0; c < t.AnchosPt.Count; c++)
        {
            xs[c + 1] = xs[c] + Math.Max(0, t.AnchosPt[c]);
        }

        for (var f = 0; f < t.Filas.Count; f++)
        {
            ys[f + 1] = ys[f] + Math.Max(0, t.Filas[f].AltoPt);
        }

        var escena = new Escena2D(Math.Max(1, xs[^1]), Math.Max(1, ys[^1]));
        var ocupacion = t.Ocupacion();
        var celdas = new List<(CeldaTabla Celda, int F, int C, int F2, int C2)>();

        for (var f = 0; f < t.Filas.Count; f++)
        {
            for (var c = 0; c < t.Filas[f].Celdas.Count && c < t.AnchosPt.Count; c++)
            {
                if (t.Filas[f].Celdas[c] is { } celda)
                {
                    celdas.Add((celda, f, c, Math.Min(t.Filas.Count, f + celda.RowSpan), Math.Min(t.AnchosPt.Count, c + celda.ColSpan)));
                }
            }
        }

        // Primero los rellenos (abajo de todo), luego los textos y encima los bordes, como Excel.
        foreach (var (celda, f, c, f2, c2) in celdas)
        {
            if (celda.Estilo.Relleno is { Length: 6 } relleno && Color(relleno) is var fondo && fondo != Color32.Rgb(255, 255, 255))
            {
                escena.Primitivas.Add(new Diseno.Graficos.Poligono(Rect(xs[c], ys[f], xs[c2], ys[f2]), fondo, Color32.Transparente, 0) { Capa = "relleno" });
            }
        }

        foreach (var (celda, f, c, f2, c2) in celdas)
        {
            Textos(escena, t, ocupacion, xs, ys, celda, f, c, f2, c2);
        }

        foreach (var (celda, f, c, f2, c2) in celdas)
        {
            var e = celda.Estilo;
            Borde(escena, e.Arriba, xs[c], ys[f], xs[c2], ys[f]);
            Borde(escena, e.Izquierdo, xs[c], ys[f], xs[c], ys[f2]);
            Borde(escena, celda.Abajo, xs[c], ys[f2], xs[c2], ys[f2]);
            Borde(escena, celda.Derecho, xs[c2], ys[f], xs[c2], ys[f2]);
        }

        return escena;
    }

    /// <summary>
    /// El EMF de la tabla a <paramref name="anchoPt"/> de ancho en el papel (el alto en proporcion). Si la tabla es mas
    /// ancha que lo que cabe en las coordenadas del EMF (327 mm), se dibuja a lo que cabe: es un dibujo vectorial y Word
    /// lo pone al tamaño de la pagina.
    /// </summary>
    public static byte[] Emf(TablaMemoria t, double anchoPt, string descripcion = "")
    {
        var escena = Escena(t);
        var max = 900.0 * Math.Min(1, escena.Ancho / Math.Max(escena.Alto, 1e-9));   // 900 pt = 317 mm: cabe en 16 bits
        var ancho = Math.Clamp(anchoPt, 1, Math.Max(1, Math.Min(900, max)));
        return EmfDeEscena.Escribir(new[] { new EscenaEnLienzo(escena, 0, 0) }, escena.Ancho, escena.Alto, ancho, descripcion);
    }

    /// <summary>
    /// Lo que mide en la pagina (pt): «anchoPt» (0 = su tamaño), sin pasar del ancho util ni del alto util, con su
    /// proporcion. Asi la pone la macro de capturas (AjustarUltimaImagen) y asi la pone la memoria.
    /// </summary>
    public static (double Ancho, double Alto) Tamano(TablaMemoria t, double anchoPt, double anchoUtilPt, double altoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(t);
        var w = Math.Max(1, t.AnchoTotalPt);
        var h = Math.Max(1, t.Filas.Sum(x => Math.Max(0, x.AltoPt)));
        var k = (anchoPt > 0 ? anchoPt : w) / w;
        k = Math.Min(k, Math.Min(anchoUtilPt / w, altoUtilPt / h));
        return (w * k, h * k);
    }

    /// <summary>El SVG de la tabla para la vista previa (la misma escena que el EMF).</summary>
    public static string Svg(TablaMemoria t) => SvgDeEscena.Escribir(Escena(t));

    // ---------------------------------------------------------------- los textos

    private static void Textos(Escena2D escena, TablaMemoria t, (CeldaTabla Celda, int Fila, int Columna)?[,] ocupacion, double[] xs, double[] ys,
        CeldaTabla celda, int f, int c, int f2, int c2)
    {
        var texto = (celda.Texto ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');

        if (texto.Trim().Length == 0)
        {
            return;
        }

        var e = celda.Estilo;
        var tam = Math.Max(1, e.TamanoPt);
        var color = Color(celda.ColorFormato ?? e.ColorTexto);
        var alineacion = celda.Alineacion;
        var sangria = alineacion == "left" ? e.Sangria * 7.5 : alineacion == "right" ? e.Sangria * 7.5 : 0;
        var x0 = xs[c];
        var x1 = xs[c2];
        var y0 = ys[f];
        var y1 = ys[f2];

        // Los renglones: los de la celda si se ajusta (partidos al ancho); si no, uno solo.
        var ancho = Math.Max(1, x1 - x0 - 2 * Margen - sangria);
        List<string> renglones;

        if (e.Ajustar || e.Horizontal is "justify" or "distributed")
        {
            renglones = Partir(texto, tam, e.Negrita, ancho);

            // Si no caben a lo alto, se achica la letra (y se vuelven a partir).
            var k = 1.0;

            while (k > Achicar && renglones.Count * tam * k * Renglon > (y1 - y0) + 0.01)
            {
                k -= 0.05;
                renglones = Partir(texto, tam * k, e.Negrita, ancho);
            }

            tam *= Math.Max(k, Achicar);
        }
        else
        {
            renglones = new List<string> { texto.Replace('\n', ' ') };
            var largo = EmfDeEscena.AnchoEnArial(renglones[0], tam, e.Negrita);

            // Como Excel: el texto que no cabe pasa a las celdas vacias de al lado (no en las combinadas ni en las que se ajustan).
            if (largo > ancho && f2 == f + 1 && c2 == c + 1)
            {
                var (izq, der) = Vecinas(t, ocupacion, f, c, alineacion);
                var falta = largo - ancho;

                if (alineacion == "center")
                {
                    var lado = falta / 2;
                    var a = Math.Min(lado, x0 - xs[izq]);
                    var b = Math.Min(lado, xs[der + 1] - x1);
                    x0 -= a;
                    x1 += b;
                }
                else if (alineacion == "right")
                {
                    x0 -= Math.Min(falta, x0 - xs[izq]);
                }
                else
                {
                    x1 += Math.Min(falta, xs[der + 1] - x1);
                }

                ancho = Math.Max(1, x1 - x0 - 2 * Margen - sangria);
            }

            if (largo > ancho)
            {
                tam *= Math.Max(Achicar, ancho / largo);
            }

            // Un renglon mas alto que la celda (letra grande en un renglon bajo) tambien se achica.
            if (tam * Renglon > (y1 - y0) && y1 - y0 > 1)
            {
                tam = Math.Max(tam * Achicar, (y1 - y0) / Renglon);
            }
        }

        var alto = renglones.Count * tam * Renglon;
        var arriba = e.VerticalCelda switch
        {
            "top" => y0 + Margen / 2,
            "center" or "justify" or "distributed" => (y0 + y1 - alto) / 2,
            _ => y1 - alto - Margen / 2,
        };

        for (var i = 0; i < renglones.Count; i++)
        {
            var r = renglones[i];

            if (r.Length == 0)
            {
                continue;
            }

            // La linea base de Arial en su renglon (sube 0.905 em y baja 0.212 em), centrada en el alto del renglon.
            var y = MedidasDeTexto.AnclaParaLineaBase(arriba + i * tam * Renglon + tam * ((Renglon - 1.117) / 2 + 0.905), tam, AlineacionVertical.Arriba);
            var (x, h) = alineacion switch
            {
                "center" => ((x0 + x1) / 2, AlineacionHorizontal.Centro),
                "right" => (x1 - Margen - sangria, AlineacionHorizontal.Derecha),
                _ => (x0 + Margen + sangria, AlineacionHorizontal.Izquierda),
            };
            escena.Primitivas.Add(new Texto(new Punto2D(x, y), r, color, tam, h, AlineacionVertical.Arriba, e.Negrita) { Capa = "texto" });

            if (e.Subrayado)
            {
                var largo = EmfDeEscena.AnchoEnArial(r, tam, e.Negrita);
                var desde = h switch { AlineacionHorizontal.Centro => x - largo / 2, AlineacionHorizontal.Derecha => x - largo, _ => x };
                var yl = MedidasDeTexto.LineaBase(new Texto(new Punto2D(x, y), r, color, tam)) + tam * 0.1;
                escena.Primitivas.Add(new Linea(new Punto2D(desde, yl), new Punto2D(desde + largo, yl), color, Math.Max(0.3, tam / 16)) { Capa = "texto" });
            }
        }
    }

    /// <summary>Hasta donde se puede extender el texto de (f, c) por las celdas vacias de su renglon: la primera y la ultima columna.</summary>
    private static (int Izquierda, int Derecha) Vecinas(TablaMemoria t, (CeldaTabla Celda, int Fila, int Columna)?[,] ocupacion, int f, int c, string alineacion)
    {
        bool Vacia(int col) =>
            ocupacion[f, col] is { } o && o.Fila == f && o.Columna == col && o.Celda.ColSpan == 1 && o.Celda.RowSpan == 1
            && string.IsNullOrWhiteSpace(o.Celda.Texto);

        var der = c;

        if (alineacion != "right")
        {
            while (der + 1 < t.AnchosPt.Count && Vacia(der + 1))
            {
                der++;
            }
        }

        var izq = c;

        if (alineacion is "right" or "center")
        {
            while (izq - 1 >= 0 && Vacia(izq - 1))
            {
                izq--;
            }
        }

        return (izq, der);
    }

    /// <summary>El texto en renglones de a lo mas «ancho» pt (por palabras; una palabra mas larga va sola).</summary>
    private static List<string> Partir(string texto, double tam, bool negrita, double ancho)
    {
        var res = new List<string>();

        foreach (var parrafo in texto.Split('\n'))
        {
            var palabras = parrafo.Split(' ');
            var actual = string.Empty;

            foreach (var p in palabras)
            {
                var prueba = actual.Length == 0 ? p : actual + " " + p;

                if (actual.Length > 0 && EmfDeEscena.AnchoEnArial(prueba, tam, negrita) > ancho)
                {
                    res.Add(actual);
                    actual = p;
                }
                else
                {
                    actual = prueba;
                }
            }

            res.Add(actual);
        }

        while (res.Count > 1 && res[^1].Length == 0)
        {
            res.RemoveAt(res.Count - 1);
        }

        return res;
    }

    // ---------------------------------------------------------------- bordes y colores

    private static void Borde(Escena2D escena, BordeExcel b, double x0, double y0, double x1, double y1)
    {
        if (!b.Hay)
        {
            return;
        }

        var color = string.IsNullOrEmpty(b.Color) || b.Color.Length != 6 ? Color32.Rgb(0, 0, 0) : Color(b.Color);
        var punteada = b.Estilo.Contains("dash", StringComparison.OrdinalIgnoreCase) || b.Estilo.Contains("dot", StringComparison.OrdinalIgnoreCase);

        if (b.Estilo == "double")
        {
            // Dos rayas finas separadas por una.
            var (dx, dy) = y0 == y1 ? (0.0, 0.75) : (0.75, 0.0);
            escena.Primitivas.Add(new Linea(new Punto2D(x0 - dx, y0 - dy), new Punto2D(x1 - dx, y1 - dy), color, 0.4) { Capa = "borde" });
            escena.Primitivas.Add(new Linea(new Punto2D(x0 + dx, y0 + dy), new Punto2D(x1 + dx, y1 + dy), color, 0.4) { Capa = "borde" });
            return;
        }

        escena.Primitivas.Add(new Linea(new Punto2D(x0, y0), new Punto2D(x1, y1), color, b.GruesoPt, punteada) { Capa = "borde" });
    }

    private static IReadOnlyList<Punto2D> Rect(double x0, double y0, double x1, double y1) =>
        new[] { new Punto2D(x0, y0), new Punto2D(x1, y0), new Punto2D(x1, y1), new Punto2D(x0, y1) };

    private static Color32 Color(string? rrggbb) =>
        rrggbb is { Length: 6 } ? Color32.DeHex("#" + rrggbb) : Color32.Rgb(0, 0, 0);
}
