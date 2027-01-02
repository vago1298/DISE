using System.Globalization;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS DIBUJOS DE LOS TABLEROS LEIDOS DE ETABS O SAP2000 (RONDA 27)
//
//  «No se te olvide que cuando se agregue a la memoria de cálculo se agreguen imágenes de referencia». Dibujos de CadLink
//  (escenas 2D, px; van en la vista como SVG y en el Word como EMF), con la geometría leída del modelo:
//    - LA PLANTA de un piso: cada tablero con su número, pintado por su estado (verde cumple, rojo no cumple, ámbar si hay
//      que revisar la flecha en la hoja FLECHAS; gris los que no se escogieron), los bordes discontinuos con línea gruesa,
//      las trabes y los muros que apoyan la losa en gris, los ejes con sus cotas y la leyenda;
//    - EL TABLERO, como en los libros de texto: el claro corto a1 y el largo a2 acotados, los bordes continuos achurados
//      del lado del vecino, las franjas de columna (a1/4) y la central, los momentos de diseño de cada borde y de los
//      positivos, el armado de cada lecho y el refuerzo de las esquinas exteriores en a2/5;
//    - EL CORTE DE LA NERVADURA: el firme, las nervaduras con su ancho y su separación, el peralte, los casetones y las
//      varillas de cada lecho;
//    - LA TABLA DE RESULTADOS: un renglón por tablero (o por tipo), para la memoria.
// ============================================================================

public static class DibujoDeLosas
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static readonly Color32 Tinta = Color32.Rgb(34, 36, 42);
    public static readonly Color32 Gris = Color32.Rgb(150, 154, 160);
    public static readonly Color32 GrisClaro = Color32.Rgb(236, 237, 239);
    public static readonly Color32 Verde = Color32.Rgb(46, 125, 50);
    public static readonly Color32 VerdeClaro = Color32.Rgb(200, 230, 201);
    public static readonly Color32 Rojo = Color32.Rgb(198, 40, 40);
    public static readonly Color32 RojoClaro = Color32.Rgb(255, 205, 210);
    public static readonly Color32 Ambar = Color32.Rgb(196, 140, 10);
    public static readonly Color32 AmbarClaro = Color32.Rgb(255, 236, 179);
    public static readonly Color32 Azul = Color32.Rgb(21, 101, 192);
    public static readonly Color32 AzulClaro = Color32.Rgb(227, 238, 250);

    private static string N(double v, string f = "0.00") => v.ToString(f, Inv);

    private static void T(Escena2D e, double x, double y, string s, double tam, Color32? c = null, AlineacionHorizontal h = AlineacionHorizontal.Centro,
        AlineacionVertical v = AlineacionVertical.Centro, bool negrita = false, string capa = "textos") =>
        e.Primitivas.Add(new Texto(new Punto2D(x, y), s, c ?? Tinta, tam, h, v, negrita) { Capa = capa });

    private static void L(Escena2D e, double x1, double y1, double x2, double y2, Color32 c, double g, bool punteada = false, string capa = "lineas") =>
        e.Primitivas.Add(new Linea(new Punto2D(x1, y1), new Punto2D(x2, y2), c, g, punteada) { Capa = capa });

    private static void R(Escena2D e, double x0, double y0, double x1, double y1, Color32 relleno, Color32 borde, double g, string capa = "tableros") =>
        e.Primitivas.Add(new Poligono(new[] { new Punto2D(x0, y0), new Punto2D(x1, y0), new Punto2D(x1, y1), new Punto2D(x0, y1) }, relleno, borde, g) { Capa = capa });

    /// <summary>El color de un tablero por su estado.</summary>
    public static (Color32 Relleno, Color32 Borde) Colores(TableroDeLaVista t) =>
        !t.Elegido ? (GrisClaro, Gris) : !t.Cumple ? (RojoClaro, Rojo) : t.RequiereFlecha ? (AmbarClaro, Ambar) : (VerdeClaro, Verde);

    /// <summary>Una cota horizontal entre x1 y x2 a la altura y, con su texto arriba.</summary>
    private static void CotaH(Escena2D e, double x1, double x2, double y, string texto, double tam)
    {
        L(e, x1, y, x2, y, Tinta, 1, capa: "cotas");
        L(e, x1, y - 5, x1, y + 5, Tinta, 1, capa: "cotas");
        L(e, x2, y - 5, x2, y + 5, Tinta, 1, capa: "cotas");
        T(e, (x1 + x2) / 2, y - 4, texto, tam, v: AlineacionVertical.Abajo, capa: "cotas");
    }

    private static void CotaV(Escena2D e, double y1, double y2, double x, string texto, double tam)
    {
        L(e, x, y1, x, y2, Tinta, 1, capa: "cotas");
        L(e, x - 5, y1, x + 5, y1, Tinta, 1, capa: "cotas");
        L(e, x - 5, y2, x + 5, y2, Tinta, 1, capa: "cotas");
        T(e, x - 6, (y1 + y2) / 2, texto, tam, h: AlineacionHorizontal.Derecha, capa: "cotas");
    }

    // ------------------------------------------------------------------ la planta

    /// <summary>La planta de un piso con sus tableros numerados y pintados por su estado (ver el encabezado).</summary>
    /// <remarks>
    /// Ronda 28: «el más crítico» del piso (el que va detallado en la memoria) con un marco azul, y las losas que no se diseñan (las
    /// escaleras y la losacero) en gris rayado con su motivo, para que se vea dónde quedan; las dos cosas con su renglón en la leyenda.
    /// </remarks>
    public static Escena2D Planta(LosasApp app, string piso, double anchoPx = 940, double altoMaxPx = 560, TableroDeLaVista? critico = null)
    {
        var ts = app.Tableros.Where(t => t.Planta.Piso == piso).ToList();
        var fuera = app.Excluidas.Where(x => x.Piso == piso).ToList();
        var e0 = new Escena2D(anchoPx, 200);

        if (ts.Count == 0)
        {
            return e0;
        }

        var x0 = Math.Min(ts.Min(t => t.Planta.X0), fuera.Select(x => x.X0).DefaultIfEmpty(double.MaxValue).Min());
        var x1 = Math.Max(ts.Max(t => t.Planta.X1), fuera.Select(x => x.X1).DefaultIfEmpty(double.MinValue).Max());
        var y0 = Math.Min(ts.Min(t => t.Planta.Y0), fuera.Select(x => x.Y0).DefaultIfEmpty(double.MaxValue).Min());
        var y1 = Math.Max(ts.Max(t => t.Planta.Y1), fuera.Select(x => x.Y1).DefaultIfEmpty(double.MinValue).Max());
        const double margenIzq = 70, margenDer = 200, margenArriba = 44, margenAbajo = 64;
        var k = Math.Min((anchoPx - margenIzq - margenDer) / Math.Max(x1 - x0, 0.1), (altoMaxPx - margenArriba - margenAbajo) / Math.Max(y1 - y0, 0.1));
        var alto = Math.Ceiling(((y1 - y0) * k) + margenArriba + margenAbajo);
        var e = new Escena2D(anchoPx, alto);
        double X(double x) => margenIzq + ((x - x0) * k);
        double Y(double y) => margenArriba + ((y1 - y) * k);

        T(e, margenIzq, 18, $"Planta de {piso}: {ts.Count(t => t.Elegido)} de {ts.Count} tableros diseñados", 17, h: AlineacionHorizontal.Izquierda, negrita: true);

        var z = ts.Average(t => t.Planta.Elevacion);
        var tam = Math.Clamp(Math.Min(ts.Min(t => t.Planta.LadoX), ts.Min(t => t.Planta.LadoY)) * k / 4.2, 11, 20);

        foreach (var t in ts)
        {
            var (rel, bor) = Colores(t);
            var p = t.Planta;
            R(e, X(p.X0), Y(p.Y1), X(p.X1), Y(p.Y0), rel, bor, 1.2);
        }

        // Las que no se diseñan: gris claro, rayadas a 45°, con su motivo corto.
        foreach (var x in fuera)
        {
            var (ax, ay, bx, by) = (X(x.X0), Y(x.Y1), X(x.X1), Y(x.Y0));
            R(e, ax, ay, bx, by, GrisClaro, Gris, 1, "excluidas");
            var paso = 10.0;

            for (var d = paso; d < (bx - ax) + (by - ay); d += paso)
            {
                // Del borde izquierdo o de abajo hacia arriba a la derecha, recortada al rectángulo.
                var (sx, sy) = (ax + Math.Max(0, d - (by - ay)), by - Math.Min(d, by - ay));
                var (ex, ey) = (ax + Math.Min(d, bx - ax), by - Math.Max(0, d - (bx - ax)));
                L(e, sx, sy, ex, ey, Gris, 0.6, capa: "excluidas");
            }

            var corto = x.Motivo.StartsWith("losacero", StringComparison.Ordinal) ? "LOSACERO" : "ESCALERA";
            // Del tamaño en que cabe a lo ancho (8 letras a ~0.62 de su tamaño).
            T(e, (ax + bx) / 2, (ay + by) / 2, corto, Math.Clamp((bx - ax - 4) / (corto.Length * 0.62), 6, 14), Gris, negrita: true, capa: "excluidas");
        }

        // Los apoyos del piso (trabes y muros), en gris, sobre los rellenos y debajo de los bordes y los textos.
        foreach (var a in app.Leidas?.Apoyos.Where(a => Math.Abs(a.Z - z) <= 0.05) ?? Enumerable.Empty<ApoyoLeido>())
        {
            L(e, X(a.X1), Y(a.Y1), X(a.X2), Y(a.Y2), Gris, 3, capa: "apoyos");
        }

        foreach (var t in ts)
        {
            var p = t.Planta;
            var bor = Colores(t).Borde;

            // Los bordes discontinuos: línea gruesa.
            foreach (var (lado, b) in t.Bordes)
            {
                if (!b.Discontinuo)
                {
                    continue;
                }

                var (ax, ay, bx, by) = lado switch
                {
                    LadoEnPlanta.Sur => (p.X0, p.Y0, p.X1, p.Y0),
                    LadoEnPlanta.Norte => (p.X0, p.Y1, p.X1, p.Y1),
                    LadoEnPlanta.Oeste => (p.X0, p.Y0, p.X0, p.Y1),
                    _ => (p.X1, p.Y0, p.X1, p.Y1),
                };
                L(e, X(ax), Y(ay), X(bx), Y(by), Tinta, 3.2, capa: "bordes");
            }

            var c = p.Centro;

            if (ReferenceEquals(t, critico))
            {
                R(e, X(p.X0) + 3, Y(p.Y1) + 3, X(p.X1) - 3, Y(p.Y0) - 3, Color32.Transparente, Azul, 3.2, "critico");
            }

            T(e, X(c.X), Y(c.Y) - (tam * 0.55), t.Nombre, tam, bor, negrita: true);
            T(e, X(c.X), Y(c.Y) + (tam * 0.6), t.Elegido ? (t.Cumple ? "D/C " + N(t.DemandaCapacidad) : "NO CUMPLE") : "—", tam * 0.72, bor);
        }

        // Los ejes: las x y las y de los bordes, acotadas abajo y a la izquierda.
        var xs = ts.SelectMany(t => new[] { t.Planta.X0, t.Planta.X1 }).OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 0.05) { l.Add(v); } return l; });
        var ys = ts.SelectMany(t => new[] { t.Planta.Y0, t.Planta.Y1 }).OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 0.05) { l.Add(v); } return l; });
        var yc = Y(y0) + 26;

        for (var i = 0; i + 1 < xs.Count && xs.Count <= 16; i++)
        {
            CotaH(e, X(xs[i]), X(xs[i + 1]), yc + 14, N(xs[i + 1] - xs[i]), 12);
        }

        var xc = X(x0) - 14;

        for (var i = 0; i + 1 < ys.Count && ys.Count <= 16; i++)
        {
            CotaV(e, Y(ys[i]), Y(ys[i + 1]), xc, N(ys[i + 1] - ys[i]), 12);
        }

        // La leyenda.
        var lx = anchoPx - margenDer + 24;
        var ly = margenArriba + 6;
        foreach (var (rel, bor, texto) in new[]
                 {
                     (VerdeClaro, Verde, "Cumple"), (AmbarClaro, Ambar, "Revisar flecha"), (RojoClaro, Rojo, "No cumple"), (GrisClaro, Gris, "No escogido"),
                 })
        {
            R(e, lx, ly, lx + 22, ly + 16, rel, bor, 1.2, "leyenda");
            T(e, lx + 30, ly + 8, texto, 12.5, h: AlineacionHorizontal.Izquierda, capa: "leyenda");
            ly += 26;
        }

        L(e, lx, ly + 8, lx + 22, ly + 8, Tinta, 3.2, capa: "leyenda");
        T(e, lx + 30, ly + 8, "Borde discontinuo", 12.5, h: AlineacionHorizontal.Izquierda, capa: "leyenda");
        ly += 26;
        L(e, lx, ly + 8, lx + 22, ly + 8, Gris, 3, capa: "leyenda");
        T(e, lx + 30, ly + 8, "Trabe o muro de apoyo", 12.5, h: AlineacionHorizontal.Izquierda, capa: "leyenda");
        ly += 26;

        if (critico is not null)
        {
            R(e, lx, ly, lx + 22, ly + 16, Color32.Transparente, Azul, 3, "leyenda");
            T(e, lx + 30, ly + 8, "Más crítico (detallado)", 12.5, h: AlineacionHorizontal.Izquierda, capa: "leyenda");
            ly += 26;
        }

        if (fuera.Count > 0)
        {
            R(e, lx, ly, lx + 22, ly + 16, GrisClaro, Gris, 1, "leyenda");
            L(e, lx + 4, ly + 16, lx + 20, ly, Gris, 0.6, capa: "leyenda");
            T(e, lx + 30, ly + 8, "No se diseña", 12.5, h: AlineacionHorizontal.Izquierda, capa: "leyenda");
            ly += 26;
        }

        ly += 4;
        T(e, lx, ly, "Cotas en m, entre ejes.", 12, Gris, AlineacionHorizontal.Izquierda, capa: "leyenda");

        // El norte.
        var nx = anchoPx - 40;
        var ny = alto - 70;
        e.Primitivas.Add(new Poligono(new[] { new Punto2D(nx, ny - 22), new Punto2D(nx + 9, ny + 8), new Punto2D(nx, ny + 2), new Punto2D(nx - 9, ny + 8) }, Tinta, Tinta, 1) { Capa = "norte" });
        T(e, nx, ny + 20, "Y", 13, negrita: true, capa: "norte");
        return e;
    }

    // ------------------------------------------------------------------ el tablero

    /// <summary>El tablero como en los libros de texto (ver el encabezado). Con el claro largo horizontal.</summary>
    public static Escena2D Tablero(TableroDeLaVista t, double anchoPx = 940)
    {
        var m = t.Maciza ?? throw new ArgumentException("El tablero no es de losa maciza.", nameof(t));
        var tab = m.Tablero;
        var r = m.Resultado;
        var mom = r.Momentos;
        var arm = r.Armado;
        var a1 = tab.ClaroCorto / 100;
        var a2 = tab.ClaroLargo / 100;
        const double izq = 150, der = 250, arriba = 96, abajo = 112;
        var k = Math.Min((anchoPx - izq - der) / a2, 330 / a1);
        var w = a2 * k;
        var h = a1 * k;
        var e = new Escena2D(anchoPx, Math.Ceiling(h + arriba + abajo));
        var (x0, y0, x1, y1) = (izq, arriba, izq + w, arriba + h);

        T(e, 14, 20, $"{t.Nombre} · {t.Planta.Piso} · h = {N(tab.Espesor, "0.#")} cm · wu = {N(mom.CargaUltima, "0")} kg/m² · {(tab.Monolitico ? "caso I" : "caso II")} · m = {N(tab.RelacionDeLados, "0.000")}",
            16, h: AlineacionHorizontal.Izquierda, negrita: true);
        T(e, 14, 44, "Tablero " + Tipo(mom.Tipo) + (t.Planta.LargoEnX ? "; claro largo en X del modelo" : "; claro largo en Y del modelo (girado)"), 13.5, Gris, AlineacionHorizontal.Izquierda);

        // Las franjas: de columna (a1/4 en cada borde) y la central.
        var f = h / 4;
        var fl = w * (a1 / a2) / 4;
        R(e, x0, y0, x1, y1, Color32.Rgb(255, 255, 255), Tinta, 1.6, "tablero");
        R(e, x0 + fl, y0 + f, x1 - fl, y1 - f, AzulClaro, Color32.Transparente, 0, "franjas");
        L(e, x0, y0 + f, x1, y0 + f, Azul, 0.9, true, "franjas");
        L(e, x0, y1 - f, x1, y1 - f, Azul, 0.9, true, "franjas");
        L(e, x0 + fl, y0, x0 + fl, y1, Azul, 0.9, true, "franjas");
        L(e, x1 - fl, y0, x1 - fl, y1, Azul, 0.9, true, "franjas");
        T(e, x1 - fl - 6, y1 - f - 10, "franja central", 11.5, Azul, AlineacionHorizontal.Derecha);
        T(e, x1 - 6, y0 + 12, "franja de columna a1/4", 11, Azul, AlineacionHorizontal.Derecha);

        // Los bordes: los continuos achurados hacia afuera (el lado del vecino); los discontinuos con línea gruesa.
        foreach (var b in new[] { BordeDeTablero.LargoSuperior, BordeDeTablero.LargoInferior, BordeDeTablero.CortoIzquierdo, BordeDeTablero.CortoDerecho })
        {
            var (ax, ay, bx, by, nx, ny) = b switch
            {
                BordeDeTablero.LargoSuperior => (x0, y0, x1, y0, 0.0, -1.0),
                BordeDeTablero.LargoInferior => (x0, y1, x1, y1, 0.0, 1.0),
                BordeDeTablero.CortoIzquierdo => (x0, y0, x0, y1, -1.0, 0.0),
                _ => (x1, y0, x1, y1, 1.0, 0.0),
            };

            if (tab.EsDiscontinuo(b))
            {
                L(e, ax, ay, bx, by, Tinta, 4, capa: "bordes");
            }
            else
            {
                var largo = Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay)));
                var pasos = (int)(largo / 11);

                for (var i = 0; i <= pasos; i++)
                {
                    var px = ax + ((bx - ax) * i / Math.Max(pasos, 1));
                    var py = ay + ((by - ay) * i / Math.Max(pasos, 1));
                    L(e, px, py, px + (nx * 12) + (ny * 7), py + (ny * 12) + (nx * 7), Gris, 0.9, capa: "achurado");
                }
            }
        }

        // Los negativos de cada borde y su armado superior.
        string Neg(BordeDeTablero b)
        {
            var v = mom.Negativo(b) / 100;
            var malla = arm.Superior(b);
            return (tab.EsDiscontinuo(b) ? "disc. " : "cont. ") + "M− = " + N(v, "0") + " kg-m/m" + (malla is null ? string.Empty : " · " + malla.Texto);
        }

        T(e, (x0 + x1) / 2, y0 - 22, Neg(BordeDeTablero.LargoSuperior), 13, Rojo, v: AlineacionVertical.Abajo);
        T(e, (x0 + x1) / 2, y1 + 24, Neg(BordeDeTablero.LargoInferior), 13, Rojo, v: AlineacionVertical.Arriba);
        T(e, x0 + 10, (y0 + y1) / 2 - 10, "M− = " + N(mom.Negativo(BordeDeTablero.CortoIzquierdo) / 100, "0"), 12.5, Rojo, AlineacionHorizontal.Izquierda);
        T(e, x0 + 10, (y0 + y1) / 2 + 10, arm.BordeCortoIzquierdo?.Texto ?? (tab.EsDiscontinuo(BordeDeTablero.CortoIzquierdo) ? "disc." : ""), 12, Rojo, AlineacionHorizontal.Izquierda);
        T(e, x1 + 20, (y0 + y1) / 2 - 10, "M− = " + N(mom.Negativo(BordeDeTablero.CortoDerecho) / 100, "0"), 12.5, Rojo, AlineacionHorizontal.Izquierda);
        T(e, x1 + 20, (y0 + y1) / 2 + 10, arm.BordeCortoDerecho?.Texto ?? (tab.EsDiscontinuo(BordeDeTablero.CortoDerecho) ? "disc." : ""), 12, Rojo, AlineacionHorizontal.Izquierda);

        // Los positivos al centro, con su dirección.
        var cx = (x0 + x1) / 2;
        var cy = (y0 + y1) / 2;
        L(e, cx - (w * 0.28), cy + 16, cx + (w * 0.28), cy + 16, Verde, 1.6, capa: "positivos");
        L(e, cx, cy - (h * 0.30), cx, cy + (h * 0.30), Verde, 1.6, capa: "positivos");
        T(e, cx + 8, cy - (h * 0.22), $"M+ corto = {N(mom.PositivoCorto / 100, "0")} · inf. {arm.InferiorCorto.Texto}", 12.5, Verde, AlineacionHorizontal.Izquierda);
        T(e, cx - (w * 0.27), cy + 30, $"M+ largo = {N(mom.PositivoLargo / 100, "0")} · inf. {arm.InferiorLargo.Texto}", 12.5, Verde, AlineacionHorizontal.Izquierda);

        // Las esquinas exteriores.
        if (arm.EsquinaSuperior is { } esq && r.LongitudDeEsquina > 0)
        {
            var le = r.LongitudDeEsquina / 100 * k;
            foreach (var (lb, cb, ex, ey) in new[]
                     {
                         (BordeDeTablero.LargoSuperior, BordeDeTablero.CortoIzquierdo, x0, y0), (BordeDeTablero.LargoSuperior, BordeDeTablero.CortoDerecho, x1 - le, y0),
                         (BordeDeTablero.LargoInferior, BordeDeTablero.CortoIzquierdo, x0, y1 - le), (BordeDeTablero.LargoInferior, BordeDeTablero.CortoDerecho, x1 - le, y1 - le),
                     })
            {
                if (tab.EsDiscontinuo(lb) && tab.EsDiscontinuo(cb))
                {
                    R(e, ex, ey, ex + le, ey + le, AmbarClaro.ConOpacidad(0.85), Ambar, 1.2, "esquinas");
                    T(e, ex + (le / 2), ey + (le / 2), "esq.", 11, Ambar);
                }
            }

            T(e, 14, e.Alto - 18, $"Esquinas exteriores: {esq.Texto} arriba y abajo, en dos capas paralelas a los lados, en a2/5 = {N(r.LongitudDeEsquina, "0")} cm desde la esquina (6.7.7.3.1).",
                12, Ambar, AlineacionHorizontal.Izquierda);
        }

        // Las cotas.
        CotaH(e, x0, x1, y1 + 62, $"a2 = {N(a2)} m (claro largo)", 13);
        CotaV(e, y0, y1, x0 - 40, $"a1 = {N(a1)} m", 13);

        // La leyenda de la derecha.
        var lx = x1 + 120;
        var ly = y0;
        T(e, lx, ly, "Bordes", 13, h: AlineacionHorizontal.Izquierda, negrita: true);
        ly += 22;
        for (var i = 0; i < 3; i++)
        {
            L(e, lx + (i * 7), ly + 10, lx + (i * 7) + 7, ly, Gris, 0.9, capa: "leyenda");
        }

        T(e, lx + 30, ly + 5, "continuo (achurado)", 12, h: AlineacionHorizontal.Izquierda);
        ly += 22;
        L(e, lx, ly + 5, lx + 22, ly + 5, Tinta, 4, capa: "leyenda");
        T(e, lx + 30, ly + 5, "discontinuo", 12, h: AlineacionHorizontal.Izquierda);
        ly += 26;
        T(e, lx, ly, "Momentos por metro,", 12, Gris, AlineacionHorizontal.Izquierda);
        T(e, lx, ly + 16, "tabla 3.4.2.1 y 3.4.3.1", 12, Gris, AlineacionHorizontal.Izquierda);
        ly += 40;
        T(e, lx, ly, (t.Cumple ? "CUMPLE" : "NO CUMPLE") + " · D/C " + N(t.DemandaCapacidad), 13.5, t.Cumple ? Verde : Rojo, AlineacionHorizontal.Izquierda, negrita: true);
        T(e, lx, ly + 18, $"Vu = {N(r.Vu, "0")} ≤ VcR = {N(r.VcR, "0")} kg/m", 12, Tinta, AlineacionHorizontal.Izquierda);
        return e;
    }

    private static string Tipo(TipoDeTablero? t) => t switch
    {
        TipoDeTablero.Interior => "interior",
        TipoDeTablero.BordeConLadoCortoDiscontinuo => "de borde con un lado corto discontinuo",
        TipoDeTablero.BordeConLadoLargoDiscontinuo => "de borde con un lado largo discontinuo",
        TipoDeTablero.Esquina => "de esquina",
        TipoDeTablero.ExtremoConLadoLargoContinuo => "extremo con el lado largo continuo",
        TipoDeTablero.ExtremoConLadoCortoContinuo => "extremo con el lado corto continuo",
        TipoDeTablero.Aislado => "aislado",
        _ => string.Empty,
    };

    // ------------------------------------------------------------------ la nervadura

    /// <summary>El corte de la losa nervada (ver el encabezado): tres nervaduras con el firme, acotado.</summary>
    public static Escena2D CorteNervada(TableroDeLaVista t, double anchoPx = 940)
    {
        var d = t.DatosNervada ?? throw new ArgumentException("El tablero no es de losa nervada.", nameof(t));
        const double izq = 90, arriba = 70;
        var k = Math.Min((anchoPx - izq - 400) / (3 * d.Separacion), 300 / d.Peralte);
        var alto = Math.Ceiling((d.Peralte * k) + arriba + 110);
        var e = new Escena2D(anchoPx, alto);
        var ancho = 3 * d.Separacion * k;
        var (x0, y0) = (izq, arriba);
        var tf = d.Firme * k;
        var hh = d.Peralte * k;
        var bw = d.AnchoNervadura * k;
        var concreto = Color32.Rgb(214, 216, 220);

        T(e, 14, 20, $"{t.Nombre} · {t.Planta.Piso} · corte de la losa nervada: h = {N(d.Peralte, "0.#")} cm, firme t = {N(d.Firme, "0.#")} cm, bw = {N(d.AnchoNervadura, "0.#")} cm, s = {N(d.Separacion, "0.#")} cm",
            15.5, h: AlineacionHorizontal.Izquierda, negrita: true);

        // El firme y las nervaduras.
        R(e, x0, y0, x0 + ancho, y0 + tf, concreto, Tinta, 1.4, "concreto");

        for (var i = 0; i < 3; i++)
        {
            var cx = x0 + ((i + 0.5) * d.Separacion * k);
            R(e, cx - (bw / 2), y0 + tf, cx + (bw / 2), y0 + hh, concreto, Tinta, 1.4, "concreto");

            // Las varillas: abajo la de X (y la de Y encima) y arriba las superiores.
            var rb = Math.Max(3.5, 0.8 * k);
            var rec = d.Recubrimiento * k;
            e.Primitivas.Add(new Circulo(new Punto2D(cx, y0 + hh - rec - rb), rb, Tinta, Tinta, 1) { Capa = "varillas" });
            e.Primitivas.Add(new Circulo(new Punto2D(cx, y0 + rec + rb), rb, Tinta, Tinta, 1) { Capa = "varillas" });

            // El casetón entre nervaduras.
            if (i < 2)
            {
                var c0 = cx + (bw / 2);
                var c1 = cx + (d.Separacion * k) - (bw / 2);
                R(e, c0 + 2, y0 + tf + 2, c1 - 2, y0 + hh, Color32.Rgb(250, 250, 250), Gris, 0.8, "caseton");
                T(e, (c0 + c1) / 2, y0 + tf + ((hh - tf) / 2), "casetón", 12, Gris);
            }
        }

        // Las cotas.
        var cx0 = x0 + (0.5 * d.Separacion * k);
        CotaH(e, cx0, cx0 + (d.Separacion * k), y0 + hh + 34, $"s = {N(d.Separacion, "0.#")} cm", 12.5);
        CotaH(e, cx0 - (bw / 2), cx0 + (bw / 2), y0 + hh + 70, $"bw = {N(d.AnchoNervadura, "0.#")}", 12.5);
        CotaV(e, y0, y0 + hh, x0 - 14, $"h = {N(d.Peralte, "0.#")}", 12.5);
        CotaV(e, y0, y0 + tf, x0 + ancho + 50, $"t = {N(d.Firme, "0.#")}", 12.5);

        // El armado a la derecha.
        var lx = x0 + ancho + 70;
        var ly = y0 + 10;
        foreach (var renglon in new[]
                 {
                     "Por nervadura (franja de columna / central):",
                     $"X: sup. {d.NColumnaNegX} / {d.NCentralNegX} #{N(d.VarillaSuperiorX, "0.#")}",
                     $"X: inf. {d.NColumnaPosX} / {d.NCentralPosX} #{N(d.VarillaInferiorX, "0.#")}",
                     $"Y: sup. {d.NColumnaNegY} / {d.NCentralNegY} #{N(d.VarillaSuperiorY, "0.#")}",
                     $"Y: inf. {d.NColumnaPosY} / {d.NCentralPosY} #{N(d.VarillaInferiorY, "0.#")}",
                     $"Zona maciza: {d.NMacizaX} #{N(d.VarillaSuperiorX, "0.#")} (X), {d.NMacizaY} #{N(d.VarillaSuperiorY, "0.#")} (Y)",
                     $"Zona maciza {N(d.ZonaMaciza, "0")} cm desde el paño",
                     t.Cumple ? "CUMPLE · D/C " + N(t.DemandaCapacidad) : "NO CUMPLE · D/C " + N(Math.Min(t.DemandaCapacidad, 99)),
                 })
        {
            T(e, lx, ly, renglon, 12.5, renglon.StartsWith("CUMPLE", StringComparison.Ordinal) ? Verde : renglon.StartsWith("NO", StringComparison.Ordinal) ? Rojo : Tinta,
                AlineacionHorizontal.Izquierda, negrita: renglon.Contains("CUMPLE", StringComparison.Ordinal));
            ly += 20;
        }

        return e;
    }

    // ------------------------------------------------------------------ la tabla

    /// <summary>Las columnas de la tabla de resultados.</summary>
    public static IReadOnlyList<string> Encabezados(bool nervada) => nervada
        ? new[] { "Tablero", "Piso", "l1 × l2 (m)", "h / t (cm)", "Tipo", "CM / CV (kg/m²)", "wu (kg/m²)", "Armado", "Gobierna", "D/C", "Estado" }
        : new[] { "Tablero", "Piso", "a1 × a2 (m)", "h (cm)", "Bordes disc.", "CM / CV (kg/m²)", "wu (kg/m²)", "Armado", "Gobierna", "D/C", "Estado" };

    /// <summary>El renglón de un tablero en la tabla.</summary>
    public static IReadOnlyList<string> Renglon(TableroDeLaVista t, int iguales = 1)
    {
        var nombre = t.Nombre + (iguales > 1 ? $" (y {iguales - 1} iguales, {t.Grupo})" : string.Empty);
        var estado = t.Estado + (t.RequiereFlecha ? "; revisar flecha" : string.Empty);

        if (t.Maciza is { } m)
        {
            var tab = m.Tablero;
            var disc = string.Join(", ", t.Bordes.Where(b => b.Value.Discontinuo).Select(b => b.Key switch { LadoEnPlanta.Sur => "S", LadoEnPlanta.Norte => "N", LadoEnPlanta.Oeste => "O", _ => "E" }));
            return new[]
            {
                nombre, t.Planta.Piso, $"{N(tab.ClaroCorto / 100)} × {N(tab.ClaroLargo / 100)}", N(tab.Espesor, "0.#"), disc.Length == 0 ? "ninguno" : disc,
                $"{N(t.Cargas.CM, "0")} / {N(t.Cargas.CVMax, "0")}", N(m.Resultado.Momentos.CargaUltima, "0"), DisenoDeTableros.ArmadoCorto(m.Resultado.Armado),
                m.Gobierna?.Concepto ?? string.Empty, N(m.DemandaCapacidad), estado,
            };
        }

        var d = t.DatosNervada!;
        return new[]
        {
            nombre, t.Planta.Piso, $"{N(d.L1)} × {N(d.L2)}", $"{N(d.Peralte, "0.#")} / {N(d.Firme, "0.#")}",
            d.Tipo switch { TipoDeTableroNervado.Interior => "interior", TipoDeTableroNervado.DeBorde => "de borde", _ => "de esquina" },
            $"{N(t.Cargas.CM, "0")} / {N(t.Cargas.CVMax, "0")}", N(t.Nervada?.V("GEOMETRIA!C68") ?? 0, "0"), TableroDeLaVista.ArmadoNervado(d),
            t.Gobierna, N(Math.Min(t.DemandaCapacidad, 99)), estado,
        };
    }

    /// <summary>
    /// Una tabla como dibujo (para la memoria): encabezado en negritas sobre gris, renglones con el estado en color. Las columnas del
    /// armado (7) y de lo que gobierna (8) se parten en renglones a su ancho; las demás van del ancho de su texto.
    /// </summary>
    public static Escena2D Tabla(IReadOnlyList<string> encabezados, IReadOnlyList<IReadOnlyList<string>> renglones, double anchoPx = 1300)
    {
        const double tam = 13, pad = 6;
        var n = encabezados.Count;
        var partidas = new Dictionary<int, double> { [7] = 300, [8] = 210 };
        var anchos = encabezados.Select((h, i) => partidas.TryGetValue(i, out var w) ? w
            : Math.Max(MedidasDeTexto.Ancho(h, tam, true), renglones.Select(r => MedidasDeTexto.Ancho(r[i], tam)).DefaultIfEmpty(0).Max()) + (2 * pad)).ToArray();
        var lineas = renglones.Select(r => Enumerable.Range(0, n).Select(i => partidas.ContainsKey(i) ? Partir(r[i], anchos[i] - (2 * pad), tam, i == 7 ? " · " : " ") : new List<string> { r[i] }).ToList()).ToList();
        var altoEnc = (tam * 1.4) + (2 * pad);
        var altos = lineas.Select(l => (l.Max(c => Math.Max(1, c.Count)) * tam * 1.3) + (2 * pad)).ToList();
        var e = new Escena2D(anchos.Sum() + 2, Math.Ceiling(altoEnc + altos.Sum() + 2));
        var y = 1.0;
        var x = 1.0;

        for (var i = 0; i < n; i++)
        {
            R(e, x, y, x + anchos[i], y + altoEnc, Color32.Rgb(225, 228, 233), Tinta, 0.8, "encabezado");
            T(e, x + (anchos[i] / 2), y + (altoEnc / 2), encabezados[i], tam, negrita: true);
            x += anchos[i];
        }

        y += altoEnc;

        for (var rI = 0; rI < renglones.Count; rI++)
        {
            x = 1;
            var estado = renglones[rI][^1];
            var colorEstado = estado.StartsWith("NO", StringComparison.Ordinal) ? Rojo : estado.Contains("revisar", StringComparison.Ordinal) ? Ambar : Verde;

            for (var i = 0; i < n; i++)
            {
                R(e, x, y, x + anchos[i], y + altos[rI], rI % 2 == 0 ? Color32.Rgb(255, 255, 255) : Color32.Rgb(247, 248, 250), Tinta, 0.6, "celdas");
                var ls = lineas[rI][i];

                if (partidas.ContainsKey(i))
                {
                    var yy = y + (altos[rI] / 2) - ((ls.Count - 1) * tam * 1.3 / 2);

                    foreach (var linea in ls)
                    {
                        T(e, x + pad, yy, linea, tam, h: AlineacionHorizontal.Izquierda);
                        yy += tam * 1.3;
                    }
                }
                else
                {
                    T(e, x + (anchos[i] / 2), y + (altos[rI] / 2), ls[0], tam, i == n - 1 ? colorEstado : Tinta, negrita: i == n - 1);
                }

                x += anchos[i];
            }

            y += altos[rI];
        }

        return e;
    }

    private static List<string> Partir(string texto, double ancho, double tam, string separador)
    {
        var res = new List<string>();
        var actual = string.Empty;

        foreach (var parte in texto.Split(separador))
        {
            var prueba = actual.Length == 0 ? parte : actual + separador + parte;

            if (MedidasDeTexto.Ancho(prueba, tam) <= ancho || actual.Length == 0)
            {
                actual = prueba;
            }
            else
            {
                res.Add(actual);
                actual = parte;
            }
        }

        if (actual.Length > 0)
        {
            res.Add(actual);
        }

        return res;
    }
}
