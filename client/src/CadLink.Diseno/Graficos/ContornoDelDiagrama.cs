using System.Globalization;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  EL CONTORNO Mx–My A LA Pu DE UNA DEMANDA (EL PANEL DE AL LADO DE LA VISTA 3D)
//
//  El corte de la superficie de interacción a la carga axial de una demanda: el contorno que la
//  demanda (Mux, Muy) no debe pasar, con el punto de la demanda, en un cuadro con sus ejes en t·m.
//  Es la lectura 2D de la revisión biaxial de 5.4.1.1: la vista 3D enseña la forma y este cuadro
//  enseña cuánto le falta o le sobra a una demanda.
//
//  COMO EL ORIGINAL. El cuadro es cuadrado y centrado, con la misma escala en Mx y en My, y la
//  escala es la misma para todas las demandas del diagrama: sale del mayor momento de todos sus
//  contornos y de todas sus demandas (con 12 % de aire, hasta media marca redonda), así el cuadro
//  no salta al pasar de una demanda a otra. Los ejes: marco fino, rejilla tenue en las marcas
//  redondas, rayitas hacia afuera, los ejes M = 0 marcados, los números que no caben uno sí y otro
//  no, y los títulos de los ejes junto a su eje (My arriba a la izquierda y Mx abajo a la derecha).
//  El contorno lleva relleno muy claro y borde gris pizarra.
//
//  LO QUE CAMBIA. El punto de la demanda va verde si cumple y rojo si no, igual que en la vista 3D
//  (el original lo pintaba naranja, el color de sus diagramas P–M, que CadLink no tiene); el
//  título dice la Pu y la D/C («P-MX-MY · Pu = 123.4 t · D/C 0.85»); y si la Pu queda fuera de la
//  superficie, el cuadro lo dice. Los títulos de los ejes no se apartan midiendo en pantalla: el
//  título del cuadro va 22 px más arriba y no los alcanza.
//
//  Adaptado de desktop_app/src/components/views/graficosComunes.tsx (SuperficieInteraccion,
//  InteraccionBiaxial y ContornoCombinacionSvg) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>El contorno Mx–My de la superficie a la Pu de una demanda, con su punto.</summary>
public static class ContornoDelDiagrama
{
    /// <summary>La letra de los ejes del contorno (la de TINTA_CONTORNO del original: 9 + 3 px).</summary>
    private const double LetraDeEjes = 12;

    /// <summary>
    /// El cuadro con ejes y marcas (t·m), el contorno de la superficie a la Pu de esa demanda (relleno
    /// muy claro, borde gris pizarra) y su punto, con el título «P-MX-MY · Pu = 123.4 t · D/C 0.85».
    /// La escala es la misma para todas las demandas del diagrama. Si la Pu queda fuera de la
    /// superficie lo dice en el cuadro.
    /// </summary>
    /// <param name="d">El diagrama.</param>
    /// <param name="demanda">El índice de la demanda en <see cref="DiagramaDeInteraccion3D.Demandas"/>.</param>
    /// <param name="ancho">Ancho del lienzo, px.</param>
    /// <param name="alto">Alto del lienzo, px.</param>
    /// <param name="oscuro">Tema oscuro.</param>
    public static Escena2D Dibujar(DiagramaDeInteraccion3D d, int demanda, double ancho, double alto, bool oscuro = false)
    {
        ArgumentNullException.ThrowIfNull(d);
        var t = oscuro ? Tinta.Oscura : Tinta.Clara;
        var escena = new Escena2D(ancho, alto) { Fondo = t.Fondo };
        var w = escena.Ancho;
        var h = escena.Alto;

        if (demanda < 0 || demanda >= d.Demandas.Count)
        {
            if (w >= 1 && h >= 1)
            {
                escena.Primitivas.Add(new Texto(new Punto2D(w / 2, h / 2), "Sin demandas.", t.Tenue, 11,
                    AlineacionHorizontal.Centro, AlineacionVertical.Centro) { Capa = "aviso" });
            }

            return escena;
        }

        var de = d.Demandas[demanda];
        var (nombreArriba, nombreAbajo) = Formato.Limites(d.Tipo);
        var titulo = $"P-MX-MY · Pu = {Formato.Toneladas(de.Demanda.Pu)} t · D/C {Formato.Relacion(de.Relacion)}";

        // El cuadro: cuadrado, centrado en el alto del panel y un poco a la derecha (los números de My van a su izquierda).
        const double arriba = 26, abajo = 34;
        var lado = Math.Min(w - 76, h - arriba - abajo);

        if (lado <= 40)
        {
            // Sin lugar para el cuadro: queda el título, para que se sepa qué demanda es.
            if (w >= 1 && h >= 1)
            {
                escena.Primitivas.Add(new Texto(new Punto2D(w / 2, h / 2), titulo, t.Texto, 11,
                    AlineacionHorizontal.Centro, AlineacionVertical.Centro, true) { Capa = "titulo" });
            }

            return escena;
        }

        var lim = Limite(d);
        var cy = (arriba + h - abajo) / 2;
        var ejes = new Ejes(v => (w / 2) + 6 + (v / lim * (lado / 2)), v => cy - (v / lim * (lado / 2)), w, h);

        // El título junto al cuadro que nombra.
        escena.Primitivas.Add(EnLineaBase(w / 2, Math.Max(15, cy - (lado / 2) - 28), titulo, t.Texto, 11, AlineacionHorizontal.Centro, true, "titulo"));
        Ejes2D(escena, ejes, new[] { -lim, lim }, new[] { -lim, lim }, "Mx (t·m)", "My (t·m)", t);

        if (de.Contorno.Count > 2)
        {
            var puntos = de.Contorno.Select(m => new Punto2D(ejes.X(UnidadesMks.KgCmATonMetro(m.Mx)), ejes.Y(UnidadesMks.KgCmATonMetro(m.My)))).ToArray();
            escena.Primitivas.Add(new Poligono(puntos, t.Phi.ConOpacidad(0.06), t.Phi, 1.8) { Capa = "contorno" });
        }
        else
        {
            // La Pu queda fuera de la superficie: a esa carga no hay contorno.
            var fuera = de.Demanda.Pu > 0
                ? $"({nombreArriba} = {Formato.Toneladas(d.Superficie.Arriba(d.Tipo))} t)"
                : $"({nombreAbajo} = {Formato.Toneladas(d.Superficie.Abajo(d.Tipo))} t)";
            var x0 = ejes.X(0);
            escena.Primitivas.Add(new Texto(new Punto2D(x0, cy - 9), $"Pu = {Formato.Toneladas(de.Demanda.Pu)} t queda fuera de la superficie", t.Texto, 11,
                AlineacionHorizontal.Centro, AlineacionVertical.Centro) { Capa = "aviso" });
            escena.Primitivas.Add(new Texto(new Punto2D(x0, cy + 9), fuera, t.Tenue, 11, AlineacionHorizontal.Centro, AlineacionVertical.Centro) { Capa = "aviso" });
        }

        // La demanda: un poco mayor que en la vista 3D y con borde, porque es una sola.
        var punto = new Punto2D(ejes.X(UnidadesMks.KgCmATonMetro(de.Demanda.Mux)), ejes.Y(UnidadesMks.KgCmATonMetro(de.Demanda.Muy)));
        escena.Primitivas.Add(new Circulo(punto, 4.2, de.Cumple ? VistaDelDiagrama3D.Cumple : VistaDelDiagrama3D.NoCumple, t.Texto, 0.9) { Capa = "demanda" });
        return escena;
    }

    /// <summary>
    /// El límite de los dos ejes, t·m: el mayor momento de todos los contornos y de todas las
    /// demandas del diagrama (y al menos 1 t·m), con aire hasta media marca redonda (rangoLibre).
    /// </summary>
    internal static double Limite(DiagramaDeInteraccion3D d)
    {
        var valores = new List<double> { 1 };

        foreach (var x in d.Demandas)
        {
            foreach (var m in x.Contorno)
            {
                valores.Add(Math.Abs(UnidadesMks.KgCmATonMetro(m.Mx)));
                valores.Add(Math.Abs(UnidadesMks.KgCmATonMetro(m.My)));
            }

            valores.Add(Math.Abs(UnidadesMks.KgCmATonMetro(x.Demanda.Mux)));
            valores.Add(Math.Abs(UnidadesMks.KgCmATonMetro(x.Demanda.Muy)));
        }

        // Los valores van con los dos signos, así que el rango queda centrado en cero.
        var mayor = valores.Max();
        return RangoLibre(new[] { -mayor, mayor }).Hasta;
    }

    /// <summary>
    /// Las marcas redondas entre min y max: la primera de 1, 2, 5 o 10 veces una potencia de 10 que
    /// deja a lo más n + 1 intervalos (marcas del original).
    /// </summary>
    internal static List<double> Marcas(double min, double max, int n = 5)
    {
        var salida = new List<double>();
        var paso = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1e-9, (max - min) / n))));
        var p = paso * 10;

        foreach (var f in new[] { 1.0, 2, 5, 10 })
        {
            if ((max - min) / (f * paso) <= n + 1)
            {
                p = f * paso;
                break;
            }
        }

        if (!(p > 0) || !double.IsFinite(p))
        {
            return salida;
        }

        for (var i = Math.Ceiling(min / p); (i * p) <= max + 1e-9; i++)
        {
            salida.Add(Math.Round(i * p * 1e6, MidpointRounding.AwayFromZero) / 1e6);
        }

        return salida;
    }

    /// <summary>
    /// Los límites de un eje con aire: 12 % más allá de los datos y hasta media marca redonda, sin
    /// pegarse al máximo (rangoLibre del original).
    /// </summary>
    internal static (double Desde, double Hasta) RangoLibre(IReadOnlyCollection<double> valores)
    {
        var lo = Math.Min(0, valores.Count == 0 ? 0 : valores.Min());
        var hi = Math.Max(0, valores.Count == 0 ? 0 : valores.Max());
        var rango = hi - lo;
        var aire = 0.12 * (rango != 0 ? rango : 1);
        var q0 = lo < 0 ? lo - aire : 0;
        var q1 = hi > 0 ? hi + aire : 0;
        var m = Marcas(q0, q1);
        var tramo = q1 - q0;

        // Media marca: sin holgura de más.
        var paso = (m.Count > 1 ? m[1] - m[0] : (tramo != 0 ? tramo : 1)) / 2;
        return (Math.Floor((q0 / paso) - 1e-9) * paso, Math.Ceiling((q1 / paso) + 1e-9) * paso);
    }

    /// <summary>Un número de eje: signo menos tipográfico y sin ceros de más (numEje del original).</summary>
    private static string NumeroDeEje(double v) =>
        v < 0 ? "\u2212" + Math.Abs(v).ToString("0.######", CultureInfo.InvariantCulture) : v.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>El ancho aproximado de un texto, px (anchoTexto del original: 0.56 de la altura por letra).</summary>
    private static double AnchoTexto(string s, double fs) => s.Length * fs * MedidasDeTexto.AnchoPorLetra;

    /// <summary>Un texto acomodado por su línea base, como los del SVG del original.</summary>
    private static Texto EnLineaBase(double x, double lineaBase, string s, Color32 color, double tamano, AlineacionHorizontal horizontal, bool negrita, string capa) =>
        new(new Punto2D(x, MedidasDeTexto.AnclaParaLineaBase(lineaBase, tamano, AlineacionVertical.Abajo)), s, color, tamano, horizontal, AlineacionVertical.Abajo, negrita)
        {
            Capa = capa
        };

    /// <summary>
    /// Los ejes del cuadro (Ejes2D del original): marco fino del área de datos, rejilla tenue en las
    /// marcas redondas, rayitas hacia afuera, los ejes M = 0 marcados y los números y títulos de los
    /// ejes. Los números que no caben se alternan (el cero siempre va).
    /// </summary>
    private static void Ejes2D(Escena2D escena, Ejes e, double[] xs, double[] ys, string etX, string etY, Tinta t)
    {
        var x0 = Math.Min(0, xs.Min());
        var x1 = Math.Max(0, xs.Max());
        var y0 = Math.Min(0, ys.Min());
        var y1 = Math.Max(0, ys.Max());
        var mx = Marcas(x0, x1);
        var my = Marcas(y0, y1);
        const double fsN = LetraDeEjes - 2, fsT = LetraDeEjes - 1, rayita = 3;
        var l = e.X(x0);
        var r = e.X(x1);
        var b = e.Y(y0);
        var tt = e.Y(y1);
        var p = escena.Primitivas;

        // Los rótulos que no caben entre dos marcas: uno sí y otro no, siempre con el cero.
        var pasoX = mx.Count > 1 ? Math.Abs(e.X(mx[1]) - e.X(mx[0])) : double.PositiveInfinity;
        var pasoY = my.Count > 1 ? Math.Abs(e.Y(my[0]) - e.Y(my[1])) : double.PositiveInfinity;
        var anchoX = mx.Count == 0 ? 0 : mx.Max(v => AnchoTexto(NumeroDeEje(v), fsN));
        var saltoX = pasoX < anchoX + 6 ? 2 : 1;
        var saltoY = pasoY < fsN * 1.7 ? 2 : 1;

        static bool Ver(List<double> lista, int salto, double v) =>
            salto == 1 || (long)Math.Round(v / (lista.Count > 1 ? lista[1] - lista[0] : 1), MidpointRounding.AwayFromZero) % salto == 0;

        // El número de la esquina de abajo se apoya sobre el marco: no choca con el primero de Mx.
        double YNum(double v) => Math.Abs(e.Y(v) - b) < 0.5 ? b - 1 : e.Y(v) + (fsN * 0.35);
        var xNumY = l - rayita - 3;
        var cabeIzq = xNumY - AnchoTexto(etY, fsT) >= 2 && l + AnchoTexto(etY, fsT) > (e.W / 2) - 40;
        var numEnT = my.Any(v => Ver(my, saltoY, v) && Math.Abs(e.Y(v) - tt) < 0.5);
        var yTitY = Math.Max(fsT, tt - (numEnT ? 10 : 6));
        var yTitX = Math.Min(e.H - 4, b + rayita + fsN + 4 + fsT + 2);

        // La rejilla tenue (las líneas de los ejes y del marco van aparte).
        foreach (var v in mx.Where(v => v != 0 && Math.Abs(e.X(v) - l) > 0.5 && Math.Abs(e.X(v) - r) > 0.5))
        {
            p.Add(new Linea(new Punto2D(e.X(v), b), new Punto2D(e.X(v), tt), t.Rejilla, 0.5) { Capa = "rejilla" });
        }

        foreach (var v in my.Where(v => v != 0 && Math.Abs(e.Y(v) - b) > 0.5 && Math.Abs(e.Y(v) - tt) > 0.5))
        {
            p.Add(new Linea(new Punto2D(l, e.Y(v)), new Punto2D(r, e.Y(v)), t.Rejilla, 0.5) { Capa = "rejilla" });
        }

        p.Add(new Poligono(new[] { new Punto2D(l, tt), new Punto2D(r, tt), new Punto2D(r, b), new Punto2D(l, b) },
            Color32.Transparente, t.Rejilla, 0.9) { Capa = "marco" });

        // Los ejes M = 0, más marcados que la rejilla.
        if (x0 < 0 && x1 > 0)
        {
            p.Add(new Linea(new Punto2D(e.X(0), b), new Punto2D(e.X(0), tt), t.Ejes, 0.8) { Capa = "ejes" });
        }

        if (y0 < 0 && y1 > 0)
        {
            p.Add(new Linea(new Punto2D(l, e.Y(0)), new Punto2D(r, e.Y(0)), t.Ejes, 0.8) { Capa = "ejes" });
        }

        foreach (var v in mx)
        {
            p.Add(new Linea(new Punto2D(e.X(v), b), new Punto2D(e.X(v), b + rayita), t.Ejes, 0.6) { Capa = "marcas" });
        }

        foreach (var v in my)
        {
            p.Add(new Linea(new Punto2D(l - rayita, e.Y(v)), new Punto2D(l, e.Y(v)), t.Ejes, 0.6) { Capa = "marcas" });
        }

        foreach (var v in mx.Where(v => Ver(mx, saltoX, v)))
        {
            p.Add(EnLineaBase(e.X(v), b + rayita + fsN + 1, NumeroDeEje(v), t.Tenue, fsN, AlineacionHorizontal.Centro, false, "numeros"));
        }

        foreach (var v in my.Where(v => Ver(my, saltoY, v)))
        {
            p.Add(EnLineaBase(xNumY, YNum(v), NumeroDeEje(v), t.Tenue, fsN, AlineacionHorizontal.Derecha, false, "numeros"));
        }

        p.Add(EnLineaBase(r, yTitX, etX, t.Texto, fsT, AlineacionHorizontal.Derecha, false, "titulos"));
        p.Add(cabeIzq
            ? EnLineaBase(xNumY, Math.Max(fsT, tt - (fsN * 0.35) - 6), etY, t.Texto, fsT, AlineacionHorizontal.Derecha, false, "titulos")
            : EnLineaBase(l, yTitY, etY, t.Texto, fsT, AlineacionHorizontal.Izquierda, false, "titulos"));
    }

    /// <summary>Las escalas del cuadro: de t·m a píxeles.</summary>
    private sealed record Ejes(Func<double, double> X, Func<double, double> Y, double W, double H);

    /// <summary>Los colores de la App (los de index.css del original), claros y oscuros.</summary>
    private sealed record Tinta(Color32 Fondo, Color32 Texto, Color32 Tenue, Color32 Rejilla, Color32 Ejes, Color32 Phi)
    {
        public static readonly Tinta Clara = new(Color32.DeHex("#FFFFFF"), Color32.DeHex("#1F2328"), Color32.DeHex("#6B7280"),
            Color32.DeHex("#DCDFE3"), Color32.DeHex("#4B5563"), Color32.DeHex("#334155"));

        public static readonly Tinta Oscura = new(Color32.DeHex("#15191E"), Color32.DeHex("#E3E7EC"), Color32.DeHex("#98A2AE"),
            Color32.DeHex("#343B45"), Color32.DeHex("#AAB3BF"), Color32.DeHex("#CBD5E1"));
    }
}
