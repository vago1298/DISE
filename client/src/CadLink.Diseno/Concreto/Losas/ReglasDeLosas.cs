namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  REGLAS DE LOSAS MACIZAS (NTC-Concreto 2023, 6.6, 6.7, 4.13, 13.4 y 13.8)
//
//  Lo que piden por igual las losas en una dirección, las perimetrales y las rampas de escalera,
//  por metro de ancho:
//
//    - acero mínimo de flexión 0.0018·Ag cerca de la cara en tensión (6.6.6.1.1, 6.7.6.1.1) y por
//      contracción y temperatura 0.0018 en cualquier sección (13.8.2.1.1), perpendicular al de
//      flexión en una dirección (6.6.7.5.1);
//    - separación máxima: 3h y 450 mm en una dirección (6.6.7.1.2); 2h y 450 mm en las secciones
//      críticas de una losa en dos direcciones y 3h y 450 mm en las demás (6.7.7.2.2); 5h y 450 mm
//      el de temperatura (6.6.7.5.2.1). El original usaba 3h y 40 cm (E.060 9.8.1);
//    - las losas se diseñan controladas por tensión (6.6.3.3.1, 6.7.3.3.1);
//    - espesor mínimo para no calcular flechas (tabla 6.6.3.1.1 con 6.6.3.1.1.1; tabla 6.7.3.1.2 con
//      6.7.3.1.2.1);
//    - recubrimiento libre: no menor que db ni que 15 mm (4.13.2.2.b), ni que 0.75 veces el de la
//      tabla 4.13.3.1 según la exposición (4.13.3.2);
//    - deflexiones (13.4): Ie de la tabla 13.4.3.2 con el momento de agrietamiento de 13.4.3.3 y
//      el módulo de rotura nominal de 2.2.7.3, el promedio de 13.4.3.5, la diferida con
//      λΔ = ξ/(1 + 50ρ') (13.4.4.1) y los límites de 13.4.1.1.
//
//  Las fórmulas de deflexión son las mismas que usa Concreto/Vigas (ServicioDeVigas); se repiten
//  aquí porque la compilación de estos módulos no depende de las vigas, y la capa común no las
//  trae (ver el informe).
//
//  Escrito desde cero con la NTC-Concreto 2023 (el original tenía la Ie de Branson y la tabla
//  9.1 de la E.060 en losas/deflexiones.py).
// ============================================================================

/// <summary>La clasificación de exposición de la tabla 4.4.1, para el recubrimiento de la tabla 4.13.3.1.</summary>
public enum ExposicionDeLosa
{
    /// <summary>A1: interior de edificios, sin agresividad.</summary>
    A1,

    /// <summary>A2.</summary>
    A2,

    /// <summary>B1.</summary>
    B1,

    /// <summary>B2.</summary>
    B2,

    /// <summary>C.</summary>
    C
}

/// <summary>Cómo está apoyado un claro de losa en una dirección para su espesor mínimo (tabla 6.6.3.1.1).</summary>
public enum ApoyoDeClaro
{
    /// <summary>Simplemente apoyado: L/20.</summary>
    Simple,

    /// <summary>Continuo (o empotrado) en un extremo: L/24.</summary>
    UnExtremoContinuo,

    /// <summary>Continuo en los dos extremos: L/28.</summary>
    AmbosExtremosContinuos,

    /// <summary>Voladizo: L/10.</summary>
    Voladizo
}

/// <summary>Una malla de losa: la varilla y su separación.</summary>
/// <param name="Varilla">La varilla.</param>
/// <param name="Separacion">Separación entre centros, cm.</param>
public sealed record MallaDeLosa(VarillaCorrugada Varilla, double Separacion)
{
    /// <summary>Acero por metro de ancho, cm²/m.</summary>
    public double AceroPorMetro => Varilla.AreaCm2 * 100.0 / Separacion;

    /// <summary>Como se escribe en el plano: «#3 @ 20».</summary>
    public string Texto => $"{Varilla.Nombre} @ {Separacion:0.#}";

    public override string ToString() => Texto;
}

/// <summary>Las reglas comunes de las losas macizas.</summary>
public static class ReglasDeLosas
{
    /// <summary>Paso con que se proponen separaciones, cm.</summary>
    public const double PasoDeSeparacion = 2.5;

    /// <summary>La menor separación que se propone, cm.</summary>
    public const double SeparacionMinima = 10.0;

    /// <summary>Las varillas que se proponen en losas.</summary>
    public static IReadOnlyList<VarillaCorrugada> VarillasUsuales { get; } = new[]
    {
        CatalogoVarillas.Numero(3), CatalogoVarillas.Numero(4), CatalogoVarillas.Numero(5)
    };

    /// <summary>Cita: «NTC-Concreto 2023, 6.6.6.1.1».</summary>
    public static string Inciso(string inciso) => "NTC-Concreto 2023, " + inciso;

    /// <summary>As mínimo por flexión o por temperatura, 0.0018·b·h (6.6.6.1.1, 6.7.6.1.1, 13.8.2.1.1), cm².</summary>
    public static double AceroMinimo(double b, double h) => 0.0018 * b * h;

    /// <summary>Separación máxima del refuerzo de flexión en una dirección: el menor de 3h y 45 cm (6.6.7.1.2).</summary>
    public static double SeparacionMaximaUnaDireccion(double h) => Math.Min(3 * h, 45.0);

    /// <summary>Separación máxima en dos direcciones: 2h y 45 cm en secciones críticas, 3h y 45 cm en las demás (6.7.7.2.2).</summary>
    public static double SeparacionMaximaDosDirecciones(double h, bool seccionCritica) => Math.Min((seccionCritica ? 2 : 3) * h, 45.0);

    /// <summary>Separación máxima del acero por cambios volumétricos: el menor de 5h y 45 cm (6.6.7.5.2.1).</summary>
    public static double SeparacionMaximaPorTemperatura(double h) => Math.Min(5 * h, 45.0);

    /// <summary>
    /// Espesor mínimo de una losa maciza en una dirección para no calcular deflexiones (tabla
    /// 6.6.3.1.1): L/20, L/24, L/28 o L/10, por (0.4 + fy/7 000) si fy ≠ 4 200 (6.6.3.1.1.1).
    /// </summary>
    public static double EspesorMinimoUnaDireccion(double claro, ApoyoDeClaro apoyo, MaterialAcero a)
    {
        var divisor = apoyo switch
        {
            ApoyoDeClaro.Simple => 20.0,
            ApoyoDeClaro.UnExtremoContinuo => 24.0,
            ApoyoDeClaro.AmbosExtremosContinuos => 28.0,
            _ => 10.0
        };
        var factor = Math.Abs(a.Fy - 4200.0) < 1.0 ? 1.0 : 0.4 + (a.Fy / 7000.0);
        return claro / divisor * factor;
    }

    /// <summary>
    /// Espesor mínimo de una losa en dos direcciones con vigas o muros en todos los lados (tabla
    /// 6.7.3.1.2): con αfm &gt; 2, Ln(0.8 + fy/14 000)/(36 + 9β) ≥ 9 cm; con 0.2 &lt; αfm ≤ 2,
    /// Ln(0.8 + fy/14 000)/(36 + 5β(αfm − 0.2)) ≥ 13 cm. Ln es el claro libre largo y β el cociente
    /// de los claros libres. Aumentado 10 % si un borde discontinuo no tiene viga de borde con
    /// αf ≥ 0.8 (6.7.3.1.2.1). Null con αfm ≤ 0.2 (rige la tabla 6.7.3.1.1 de losas planas).
    /// </summary>
    public static double? EspesorMinimoDosDirecciones(double claroLibreLargo, double claroLibreCorto, double alfaFm, MaterialAcero a, bool bordeDiscontinuoSinViga)
    {
        if (alfaFm <= 0.2)
        {
            return null;
        }

        var beta = claroLibreLargo / claroLibreCorto;
        var numerador = claroLibreLargo * (0.8 + (a.Fy / 14000.0));
        var h = alfaFm > 2.0
            ? Math.Max(numerador / (36 + (9 * beta)), 9.0)
            : Math.Max(numerador / (36 + (5 * beta * (alfaFm - 0.2))), 13.0);
        return bordeDiscontinuoSinViga ? 1.1 * h : h;
    }

    /// <summary>
    /// El recubrimiento libre mínimo de una losa, cm: el mayor de db, 1.5 cm (4.13.2.2.b) y 0.75
    /// veces el de la tabla 4.13.3.1 (4.13.3.2), con la columna del f'c tabulado inmediato inferior.
    /// </summary>
    public static double RecubrimientoMinimo(double db, ExposicionDeLosa exposicion, MaterialConcreto c)
    {
        double[] resistencias = { 200, 250, 300, 400, 500, 600, 700 };
        double[][] tabla =
        {
            new double[] { 25, 25, 20, 20, 20, 15, 15 },
            new double[] { 40, 35, 30, 25, 25, 20, 20 },
            new double[] { 50, 40, 35, 30, 30, 25, 25 },
            new double[] { double.NaN, 50, 45, 40, 35, 30, 30 },
            new double[] { double.NaN, double.NaN, double.NaN, double.NaN, 70, 65, 60 }
        };
        var columna = 0;

        for (var i = 0; i < resistencias.Length; i++)
        {
            if (c.Fc >= resistencias[i] - 1e-9)
            {
                columna = i;
            }
        }

        var mm = tabla[(int)exposicion][columna];

        if (double.IsNaN(mm))
        {
            mm = tabla[(int)exposicion].First(v => !double.IsNaN(v));
        }

        return Math.Max(Math.Max(db, 1.5), 0.75 * mm / 10.0);
    }

    /// <summary>
    /// El módulo de rotura nominal ff de 2.2.7.3, kg/cm²: 0.7 veces el medio de la tabla 2.2.1 en
    /// Clase 1 (2√f'c en 1A; 2.70√f'c con caliza y 2.54√f'c con basalto en 1B) y 0.9 veces 1.4√f'c
    /// en Clase 2. Es la misma regla de ReglasDeVigas.ModuloDeRotura.
    /// </summary>
    public static double ModuloDeRotura(MaterialConcreto c)
    {
        var r = Math.Sqrt(c.Fc);

        if (c.Clase == ClaseConcreto.Clase2)
        {
            return 0.9 * 1.4 * r;
        }

        var medio = c.EsClase1B ? (c is { Agregado: AgregadoGrueso.Calizo } ? 2.70 : 2.54) * r : 2.0 * r;
        return 0.7 * medio;
    }

    /// <summary>
    /// Iag de una sección rectangular de ancho b con acero de tensión As a d (y de compresión As' a
    /// d', con (n − 1)As'), y la profundidad kd del eje neutro, cm⁴ y cm.
    /// </summary>
    public static (double Kd, double Iag) SeccionAgrietada(double b, double d, double As, double n, double asCompresion = 0, double dPrima = 0)
    {
        if (As <= 0)
        {
            return (0, 0);
        }

        // b·kd²/2 + (n − 1)As'(kd − d') = n·As(d − kd).
        var a = b / 2;
        var bb = (n * As) + ((n - 1) * asCompresion);
        var cc = -((n * As * d) + ((n - 1) * asCompresion * dPrima));
        var kd = (-bb + Math.Sqrt((bb * bb) - (4 * a * cc))) / (2 * a);
        var iag = (b * kd * kd * kd / 3) + (n * As * (d - kd) * (d - kd)) + ((n - 1) * asCompresion * (kd - dPrima) * (kd - dPrima));
        return (kd, iag);
    }

    /// <summary>
    /// Ie de la tabla 13.4.3.2: Ig si Mser ≤ (2/3)Mag; si no, Iag/[1 − ((2/3)Mag/Mser)²(1 − Iag/Ig)].
    /// </summary>
    public static double InerciaEfectiva(double mser, double mag, double ig, double iag)
    {
        mser = Math.Abs(mser);

        if (mser <= (2.0 / 3.0 * mag) || iag <= 0)
        {
            return ig;
        }

        var r = 2.0 / 3.0 * mag / mser;
        return Math.Min(ig, iag / (1 - (r * r * (1 - (iag / ig)))));
    }

    /// <summary>ξ de la tabla 13.4.4.1 (interpolado), ×2 en Clase 2 (13.4.4.2).</summary>
    public static double Xi(double meses, MaterialConcreto c)
    {
        double[] t = { 3, 6, 12, 60 };
        double[] x = { 1.0, 1.2, 1.4, 2.0 };
        double xi;

        if (meses <= t[0])
        {
            xi = x[0];
        }
        else if (meses >= t[^1])
        {
            xi = x[^1];
        }
        else
        {
            var i = Array.FindIndex(t, v => v >= meses);
            xi = x[i - 1] + ((x[i] - x[i - 1]) * (meses - t[i - 1]) / (t[i] - t[i - 1]));
        }

        return c.Clase == ClaseConcreto.Clase2 ? 2 * xi : xi;
    }

    /// <summary>La deflexión límite de 13.4.1.1, cm: 0.5 + L/240, o 0.3 + L/480 si se dañan otros elementos.</summary>
    public static double DeflexionLimite(double claro, bool danaOtrosElementos) =>
        danaOtrosElementos ? 0.3 + (claro / 480) : 0.5 + (claro / 240);

    /// <summary>
    /// La malla de menos acero por metro que da el requerido con s entre 10 cm y el máximo, en pasos
    /// de 2.5 cm; null si ninguna alcanza.
    /// </summary>
    /// <param name="requerido">As requerido por metro según la varilla (cambia d); null si con esa varilla la sección no alcanza.</param>
    public static MallaDeLosa? ElegirMalla(Func<VarillaCorrugada, double?> requerido, double separacionMaxima, IReadOnlyList<VarillaCorrugada>? varillas = null)
    {
        MallaDeLosa? mejor = null;
        var sMax = Math.Floor((separacionMaxima / PasoDeSeparacion) + 1e-9) * PasoDeSeparacion;

        foreach (var v in varillas ?? VarillasUsuales)
        {
            var req = requerido(v);

            if (req is null)
            {
                continue;
            }

            for (var s = sMax; s >= SeparacionMinima - 1e-9; s -= PasoDeSeparacion)
            {
                var m = new MallaDeLosa(v, s);

                if (m.AceroPorMetro + 1e-9 < req.Value)
                {
                    continue;
                }

                if (mejor is null || m.AceroPorMetro < mejor.AceroPorMetro - 1e-9)
                {
                    mejor = m;
                }

                break;
            }
        }

        return mejor;
    }

    /// <summary>
    /// Revisa a flexión un metro de losa con su malla: MR (5.2), el mínimo y la sección controlada por
    /// tensión. Devuelve MR, kg-cm.
    /// </summary>
    /// <param name="incisoTension">
    /// El inciso de «controlada por tensión»: 6.6.3.3.1 en losas en una dirección, 6.7.3.3.1 en dos
    /// direcciones (las dos remiten a la tabla 3.8.2.2).
    /// </param>
    public static double RevisarFlexion(ResultadoDeRevision r, string donde, double mu, MallaDeLosa malla, double h, double d, MaterialConcreto c, MaterialAcero a, double separacionMaxima, string incisoSeparacion, string incisoTension = "6.6.3.3.1")
    {
        var seccion = SeccionDeViga.Rectangular(100, h);
        var res = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(malla.AceroPorMetro, d) }, c, a);
        r.Agregar(Revision.Resistencia($"Flexión, {donde}", Inciso("5.2"), mu, res.MR, "kg-cm/m", $"{malla.Texto} cm, d = {d:0.00} cm"));
        r.Agregar(Revision.Minimo($"Acero mínimo, {donde}", Inciso("6.6.6.1.1 y 6.7.6.1.1"), malla.AceroPorMetro, AceroMinimo(100, h), "cm²/m", "0.0018·b·h"));
        r.Agregar(Revision.Maximo($"Separación, {donde}", Inciso(incisoSeparacion), malla.Separacion, separacionMaxima, "cm"));

        if (mu > 0)
        {
            r.Agregar(Revision.Minimo($"Sección controlada por tensión, {donde}", Inciso(incisoTension + " y tabla 3.8.2.2"), res.Et, a.Ety + 0.003, "", $"εt = {res.Et:0.0000}"));
        }

        return res.MR;
    }
}
