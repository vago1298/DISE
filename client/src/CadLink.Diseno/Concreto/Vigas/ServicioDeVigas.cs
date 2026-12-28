namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  ESTADOS LÍMITE DE SERVICIO DE VIGAS: DEFLEXIONES Y AGRIETAMIENTO (NTC-Concreto 2023, 13.2,
//  13.4, 13.5, 13.6, 2.2.7 y 2.2.10)
//
//  DEFLEXIONES (13.4)
//    - Inmediata (13.4.3): con Ec de la tabla 2.2.1 (capa común) y el momento de inercia
//      efectivo de la tabla 13.4.3.2, la forma de Bischoff que adopta la NTC 2023:
//          Ie = Ig                                     si Mser ≤ (2/3)Mag
//          Ie = Iag / [1 − ((2/3)Mag/Mser)²(1 − Iag/Ig)]  si Mser > (2/3)Mag,
//      con Mag = ff·Ig/(h/2) (ec. 13.4.3.3) y ff el módulo de rotura nominal de 2.2.7.3. En una
//      viga T se usa yt, la distancia del centroide a la fibra en tensión, en lugar de h/2 (que
//      es yt en una rectangular).
//    - En claros continuos Ie es el promedio (I1 + I2 + 2I3)/4 (ec. 13.4.3.5); continuo en un
//      solo extremo, (I1 + 2I3)/3; simplemente apoyado, el del centro; en voladizos, el del
//      empotramiento.
//    - Para carga uniforme, la flecha al centro es 5L²/(48EcIe)·[Mc + 0.1(M1 + M2)], con los
//      momentos de los apoyos negativos; con M1 = M2 = 0 es la 5wL⁴/384EI de libro. En voladizo,
//      M·L²/(4EcIe), que es la wL⁴/8EI.
//    - Diferida (13.4.4): la inmediata de la carga muerta más la viva sostenida por
//      λΔ = ξ/(1 + 50ρ'), con ρ' al centro del claro (al empotramiento en voladizos) y ξ de la
//      tabla 13.4.4.1 (2.0 con 60 meses o más). En Clase 2 se duplica (13.4.4.2). El coeficiente
//      de flujo plástico Cf de 2.2.10 (2.0 en 1A, 1.6 en 1B, 4.0 en Clase 2) remite a 13.4.4: el
//      2.0 de 1A y el 4.0 de Clase 2 son justo el ξ de 60 meses y su doble. 13.4.4.1 no distingue
//      1B de 1A: se usa la tabla para toda la Clase 1, que queda del lado de la seguridad en 1B.
//    - Límites (13.4.1.1), con deflexiones a largo plazo: 0.5 cm + L/240 si no se dañan otros
//      elementos; 0.3 cm + L/480 si se dañan. Se compara la total (inmediata con toda la viva
//      más la diferida), que es lo más exigente que admite el texto.
//
//  AGRIETAMIENTO (13.5 y 13.6)
//    - 6.3.7.2.2 pide en vigas la separación de 13.6: s ≤ 38(2 800/fs) − 2.5cc ≤ 30(2 800/fs),
//      en cm (tabla 13.6.2), con fs del momento de servicio o (2/3)fy (13.6.2.1).
//    - 13.5.1 da el parámetro GL = fs·∛(dc·A)·h2/h1 y sus límites por exposición; 13.5.2 acepta
//      cumplir 13.6 en su lugar. Como 6.3.7.2.2 ya pide 13.6, GL se informa, no se revisa.
//
//  Adaptado de desktop_app/src/engine/capacidad.ts (verificarDeflexionViga, seccionFisurada,
//  verificarFisuracionViga) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia
//  MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023: el original
//  usaba la Ie de Branson de la E.060 9.6.2, fr = 2√f'c y el Z de la E.060 9.9.3.
// ============================================================================

/// <summary>Los momentos de servicio de un claro en sus tres secciones, kg-cm: positivos con tensión abajo.</summary>
/// <param name="Izquierdo">En el apoyo izquierdo (negativo si es continuo); en un voladizo, en el empotramiento.</param>
/// <param name="Centro">Al centro del claro.</param>
/// <param name="Derecho">En el apoyo derecho.</param>
public sealed record MomentosDeServicio(double Izquierdo, double Centro, double Derecho)
{
    /// <summary>Sin momento.</summary>
    public static MomentosDeServicio Nulos { get; } = new(0, 0, 0);

    /// <summary>La suma de dos estados de carga.</summary>
    public MomentosDeServicio Mas(MomentosDeServicio otro) => new(Izquierdo + otro.Izquierdo, Centro + otro.Centro, Derecho + otro.Derecho);
}

/// <summary>Un claro de viga para calcular su deflexión.</summary>
/// <param name="Viga">La sección y sus materiales.</param>
/// <param name="Claro">El claro, cm (6.3.2.1: el libre en vigas monolíticas con sus apoyos).</param>
/// <param name="ArmadoCentro">El acero al centro del claro (en un voladizo, el del empotramiento va en <paramref name="ArmadoIzquierdo"/>).</param>
/// <param name="Muerta">Momentos de servicio de la carga muerta.</param>
/// <param name="VivaMaxima">Momentos de servicio de la carga viva máxima (para la flecha inmediata).</param>
/// <param name="VivaSostenida">Momentos de la parte de la viva que actúa en forma permanente (la viva media de la NTC-Criterios).</param>
/// <param name="ArmadoIzquierdo">El acero en el apoyo izquierdo (si es continuo, o en el empotramiento del voladizo).</param>
/// <param name="ArmadoDerecho">El acero en el apoyo derecho (si es continuo).</param>
/// <param name="ContinuoIzquierdo">El claro es continuo en su extremo izquierdo.</param>
/// <param name="ContinuoDerecho">El claro es continuo en su extremo derecho.</param>
/// <param name="Voladizo">Es un voladizo empotrado en el extremo izquierdo.</param>
/// <param name="MesesDeCargaSostenida">Duración de la carga sostenida, meses (tabla 13.4.4.1).</param>
/// <param name="DanaOtrosElementos">Si al flexionarse daña otros elementos (13.4.1.1.b).</param>
public sealed record ClaroADeflexion(
    VigaDeConcreto Viga, double Claro, ArmadoDeSeccion ArmadoCentro, MomentosDeServicio Muerta, MomentosDeServicio VivaMaxima,
    MomentosDeServicio VivaSostenida, ArmadoDeSeccion? ArmadoIzquierdo = null, ArmadoDeSeccion? ArmadoDerecho = null,
    bool ContinuoIzquierdo = false, bool ContinuoDerecho = false, bool Voladizo = false, double MesesDeCargaSostenida = 60,
    bool DanaOtrosElementos = false);

/// <summary>La sección transformada agrietada: profundidad del eje neutro y momento de inercia.</summary>
/// <param name="Kd">Profundidad del eje neutro desde la fibra comprimida, cm.</param>
/// <param name="Iag">Momento de inercia de la sección transformada agrietada, cm⁴.</param>
public sealed record SeccionAgrietada(double Kd, double Iag);

/// <summary>Las propiedades de la sección bruta para el agrietamiento.</summary>
/// <param name="Ig">Momento de inercia de la sección bruta, cm⁴.</param>
/// <param name="Yt">Distancia del centroide a la fibra extrema en tensión, cm.</param>
/// <param name="Mag">Momento de agrietamiento, ff·Ig/yt (ec. 13.4.3.3), kg-cm.</param>
public sealed record SeccionBruta(double Ig, double Yt, double Mag);

/// <summary>Lo que se calculó de la deflexión de un claro.</summary>
public sealed class ResultadoDeDeflexion : ResultadoDeRevision
{
    /// <summary>Módulo de elasticidad del concreto, kg/cm².</summary>
    public double Ec { get; init; }

    /// <summary>Relación modular Es/Ec.</summary>
    public double N { get; init; }

    /// <summary>Módulo de rotura nominal ff (2.2.7.3), kg/cm².</summary>
    public double ModuloDeRotura { get; init; }

    /// <summary>Ie promedio con la muerta, cm⁴.</summary>
    public double IeMuerta { get; init; }

    /// <summary>Ie promedio con la muerta más la viva máxima, cm⁴.</summary>
    public double IeTotal { get; init; }

    /// <summary>Ie promedio con la muerta más la viva sostenida, cm⁴.</summary>
    public double IeSostenida { get; init; }

    /// <summary>Inmediata de la carga muerta, cm.</summary>
    public double InmediataMuerta { get; init; }

    /// <summary>Inmediata de la muerta más la viva máxima, cm.</summary>
    public double InmediataTotal { get; init; }

    /// <summary>Inmediata de la muerta más la viva sostenida, cm.</summary>
    public double InmediataSostenida { get; init; }

    /// <summary>La inmediata que se debe a la viva máxima, cm.</summary>
    public double InmediataViva => InmediataTotal - InmediataMuerta;

    /// <summary>ξ de la tabla 13.4.4.1 (×2 en Clase 2).</summary>
    public double Xi { get; init; }

    /// <summary>ρ' al centro del claro (o al empotramiento del voladizo).</summary>
    public double CuantiaDeCompresion { get; init; }

    /// <summary>λΔ = ξ/(1 + 50ρ') (ec. 13.4.4.1).</summary>
    public double LambdaDelta { get; init; }

    /// <summary>La diferida: λΔ por la inmediata sostenida, cm.</summary>
    public double Diferida { get; init; }

    /// <summary>La total a largo plazo: inmediata con toda la viva más la diferida, cm.</summary>
    public double Total { get; init; }

    /// <summary>El límite de 13.4.1.1, cm.</summary>
    public double Limite { get; init; }
}

/// <summary>El esfuerzo en servicio y la separación de las varillas a tensión de una sección.</summary>
public sealed class ResultadoDeAgrietamiento : ResultadoDeRevision
{
    /// <summary>Esfuerzo en las varillas más cercanas a la cara a tensión, kg/cm².</summary>
    public double Fs { get; init; }

    /// <summary>Recubrimiento libre de esas varillas a la cara a tensión, cm.</summary>
    public double Cc { get; init; }

    /// <summary>La separación máxima de la tabla 13.6.2, cm.</summary>
    public double SeparacionMaxima { get; init; }

    /// <summary>La separación entre centros de las varillas de la capa más cercana, cm.</summary>
    public double Separacion { get; init; }

    /// <summary>El parámetro GL de 13.5.1, kg/cm.</summary>
    public double Gl { get; init; }

    /// <summary>El límite de GL de la tabla 13.5.1 con la exposición dada; 0 si no se dio.</summary>
    public double LimiteGl { get; init; }
}

/// <summary>La clasificación de exposición de la tabla 4.4.1 (para los límites de GL de 13.5.1).</summary>
public enum ClaseDeExposicion
{
    /// <summary>A1.</summary>
    A1,

    /// <summary>A2.</summary>
    A2,

    /// <summary>B1.</summary>
    B1,

    /// <summary>B2.</summary>
    B2,

    /// <summary>C.</summary>
    C,

    /// <summary>D.</summary>
    D
}

/// <summary>Las secciones agrietada y bruta de una viga.</summary>
public static class SeccionesTransformadas
{
    /// <summary>
    /// Ig y yt de la sección bruta (rectangular o T con el patín arriba) para el momento que pone
    /// en tensión al lecho dado, y su momento de agrietamiento Mag = ff·Ig/yt (ec. 13.4.3.3).
    /// </summary>
    public static SeccionBruta Bruta(VigaDeConcreto viga, Lecho enTension)
    {
        var s = viga.Seccion;
        var h = s.H;
        var bw = s.Bw;
        var vuelo = s.EsT ? s.Bf - bw : 0;
        var hf = s.EsT ? s.Hf : 0;
        var area = (bw * h) + (vuelo * hf);
        var yArriba = ((bw * h * h / 2) + (vuelo * hf * hf / 2)) / area;
        var ig = (bw * h * h * h / 12) + (bw * h * Math.Pow((h / 2) - yArriba, 2))
                 + (vuelo * hf * hf * hf / 12) + (vuelo * hf * Math.Pow(yArriba - (hf / 2), 2));
        var yt = enTension == Lecho.Inferior ? h - yArriba : yArriba;
        return new SeccionBruta(ig, yt, ReglasDeVigas.ModuloDeRotura(viga.Concreto) * ig / yt);
    }

    /// <summary>
    /// La sección transformada agrietada con el lecho dado en tensión: el acero de tensión vale
    /// n veces su área y el de compresión (n − 1) veces, porque desplaza concreto; el concreto en
    /// tensión no cuenta (13.2.1).
    /// </summary>
    /// <param name="viga">La sección y sus materiales.</param>
    /// <param name="armado">Las varillas de los dos lechos.</param>
    /// <param name="enTension">El lecho en tensión.</param>
    /// <param name="n">Relación modular Es/Ec.</param>
    public static SeccionAgrietada Agrietada(VigaDeConcreto viga, ArmadoDeSeccion armado, Lecho enTension, double n)
    {
        var s = viga.SeccionPara(enTension);
        var capas = viga.Capas(armado, enTension);
        var bf = s.EsT ? s.Bf : s.Bw;
        var hf = s.EsT ? s.Hf : 0;
        var bw = s.Bw;

        // Momento estático del concreto comprimido respecto al eje neutro y su momento de inercia.
        double Estatico(double kd) => kd <= hf || !s.EsT
            ? bf * kd * kd / 2
            : (bf * hf * (kd - (hf / 2))) + (bw * Math.Pow(kd - hf, 2) / 2);

        double Inercia(double kd) => kd <= hf || !s.EsT
            ? bf * kd * kd * kd / 3
            : (bf * hf * hf * hf / 12) + (bf * hf * Math.Pow(kd - (hf / 2), 2)) + (bw * Math.Pow(kd - hf, 3) / 3);

        double Balance(double kd) => Estatico(kd)
                                     + capas.Where(k => k.Profundidad < kd).Sum(k => (n - 1) * k.As * (kd - k.Profundidad))
                                     - capas.Where(k => k.Profundidad >= kd).Sum(k => n * k.As * (k.Profundidad - kd));

        double lo = 1e-6, hi = s.H;

        for (var i = 0; i < 100; i++)
        {
            var m = (lo + hi) / 2;

            if (Balance(m) > 0)
            {
                hi = m;
            }
            else
            {
                lo = m;
            }
        }

        var kdN = (lo + hi) / 2;
        var iag = Inercia(kdN)
                  + capas.Where(k => k.Profundidad < kdN).Sum(k => (n - 1) * k.As * Math.Pow(kdN - k.Profundidad, 2))
                  + capas.Where(k => k.Profundidad >= kdN).Sum(k => n * k.As * Math.Pow(k.Profundidad - kdN, 2));
        return new SeccionAgrietada(kdN, iag);
    }

    /// <summary>
    /// Ie de la tabla 13.4.3.2: Ig si Mser ≤ (2/3)Mag; si no, Iag/[1 − ((2/3)Mag/Mser)²(1 − Iag/Ig)].
    /// </summary>
    public static double InerciaEfectiva(double mser, double mag, double ig, double iag)
    {
        mser = Math.Abs(mser);

        if (mser <= 2.0 / 3.0 * mag)
        {
            return ig;
        }

        var r = 2.0 / 3.0 * mag / mser;
        return Math.Min(ig, iag / (1 - (r * r * (1 - (iag / ig)))));
    }
}

/// <summary>Las deflexiones de vigas no presforzadas (13.4).</summary>
public static class DeflexionDeVigas
{
    /// <summary>ξ de la tabla 13.4.4.1: 1.0 a 3 meses, 1.2 a 6, 1.4 a 12 y 2.0 a 60 o más; entre ellos se interpola.</summary>
    /// <remarks>Con menos de 3 meses se toma 1.0, el primer renglón de la tabla.</remarks>
    public static double Xi(double meses)
    {
        var puntos = new[] { (3.0, 1.0), (6.0, 1.2), (12.0, 1.4), (60.0, 2.0) };

        if (meses <= puntos[0].Item1)
        {
            return puntos[0].Item2;
        }

        for (var i = 1; i < puntos.Length; i++)
        {
            if (meses <= puntos[i].Item1)
            {
                var (m0, x0) = puntos[i - 1];
                var (m1, x1) = puntos[i];
                return x0 + ((x1 - x0) * (meses - m0) / (m1 - m0));
            }
        }

        return 2.0;
    }

    /// <summary>El límite de 13.4.1.1, cm: 0.5 + L/240, o 0.3 + L/480 si se dañan otros elementos.</summary>
    public static double Limite(double claro, bool danaOtrosElementos) =>
        danaOtrosElementos ? 0.3 + (claro / 480) : 0.5 + (claro / 240);

    /// <summary>Calcula y revisa la deflexión a largo plazo de un claro.</summary>
    public static ResultadoDeDeflexion Calcular(ClaroADeflexion c)
    {
        var viga = c.Viga;
        var ec = viga.Concreto.Ec;
        var n = viga.Acero.Es / ec;
        var l = c.Claro;

        var izq = c.ArmadoIzquierdo ?? c.ArmadoCentro;
        var der = c.ArmadoDerecho ?? c.ArmadoCentro;

        // Ie de una sección con su momento: el lecho en tensión lo da el signo.
        double Ie(ArmadoDeSeccion a, double m)
        {
            var lecho = m >= 0 ? Lecho.Inferior : Lecho.Superior;
            var bruta = SeccionesTransformadas.Bruta(viga, lecho);
            var agr = SeccionesTransformadas.Agrietada(viga, a, lecho, n);
            return SeccionesTransformadas.InerciaEfectiva(m, bruta.Mag, bruta.Ig, agr.Iag);
        }

        double IePromedio(MomentosDeServicio m)
        {
            if (c.Voladizo)
            {
                return Ie(izq, m.Izquierdo);
            }

            var i3 = Ie(c.ArmadoCentro, m.Centro);

            if (c.ContinuoIzquierdo && c.ContinuoDerecho)
            {
                return (Ie(izq, m.Izquierdo) + Ie(der, m.Derecho) + (2 * i3)) / 4;
            }

            if (c.ContinuoIzquierdo)
            {
                return (Ie(izq, m.Izquierdo) + (2 * i3)) / 3;
            }

            if (c.ContinuoDerecho)
            {
                return (Ie(der, m.Derecho) + (2 * i3)) / 3;
            }

            return i3;
        }

        double Flecha(MomentosDeServicio m, double ie)
        {
            if (c.Voladizo)
            {
                return Math.Abs(m.Izquierdo) * l * l / (4 * ec * ie);
            }

            var m1 = c.ContinuoIzquierdo ? m.Izquierdo : 0;
            var m2 = c.ContinuoDerecho ? m.Derecho : 0;
            return 5 * l * l / (48 * ec * ie) * (m.Centro + (0.1 * (m1 + m2)));
        }

        var total = c.Muerta.Mas(c.VivaMaxima);
        var sostenida = c.Muerta.Mas(c.VivaSostenida);
        var ieM = IePromedio(c.Muerta);
        var ieT = IePromedio(total);
        var ieS = IePromedio(sostenida);
        var dM = Flecha(c.Muerta, ieM);
        var dT = Flecha(total, ieT);
        var dS = Flecha(sostenida, ieS);

        // ρ' al centro (acero de arriba) o, en voladizos, en el empotramiento (acero de abajo).
        var rhoP = c.Voladizo
            ? izq.Inferior.Area / (viga.Bw * viga.PeralteEfectivo(izq, Lecho.Superior))
            : c.ArmadoCentro.Superior.Area / (viga.Bw * viga.PeralteEfectivo(c.ArmadoCentro, Lecho.Inferior));
        var xi = Xi(c.MesesDeCargaSostenida) * (viga.Concreto.Clase == ClaseConcreto.Clase2 ? 2 : 1);
        var lambda = xi / (1 + (50 * rhoP));
        var diferida = lambda * dS;
        var limite = Limite(l, c.DanaOtrosElementos);

        var r = new ResultadoDeDeflexion
        {
            Ec = ec,
            N = n,
            ModuloDeRotura = ReglasDeVigas.ModuloDeRotura(viga.Concreto),
            IeMuerta = ieM,
            IeTotal = ieT,
            IeSostenida = ieS,
            InmediataMuerta = dM,
            InmediataTotal = dT,
            InmediataSostenida = dS,
            Xi = xi,
            CuantiaDeCompresion = rhoP,
            LambdaDelta = lambda,
            Diferida = diferida,
            Total = dT + diferida,
            Limite = limite
        };

        r.Agregar(Revision.Maximo("Deflexión a largo plazo", ReglasDeVigas.Inciso(c.DanaOtrosElementos ? "13.4.1.1.b" : "13.4.1.1.a"),
            r.Total, limite, "cm",
            $"inmediata {dT:0.000} cm (13.4.3) + diferida λΔ·{dS:0.000} = {diferida:0.000} cm (13.4.4), λΔ = {lambda:0.000}; "
            + (c.DanaOtrosElementos ? "0.3 cm + L/480" : "0.5 cm + L/240")));

        if (viga.Concreto.EsClase1B)
        {
            r.Avisos.Add("Concreto Clase 1B: 13.4.4.1 aplica ξ a toda la Clase 1; su coeficiente de flujo plástico (Cf = 1.6, "
                         + "2.2.10) es menor que el de 1A, así que la diferida queda del lado de la seguridad.");
        }

        return r;
    }
}

/// <summary>El control del agrietamiento de vigas (13.5 y 13.6).</summary>
public static class AgrietamientoDeVigas
{
    /// <summary>El límite de GL de la tabla 13.5.1, kg/cm.</summary>
    public static double LimiteGl(ClaseDeExposicion e) => e switch
    {
        ClaseDeExposicion.A1 => 40_000,
        ClaseDeExposicion.A2 or ClaseDeExposicion.B1 => 30_000,
        _ => 20_000
    };

    /// <summary>
    /// Revisa la separación de las varillas de la cara a tensión (6.3.7.2.2 y 13.6) con fs del
    /// momento de servicio (13.6.2.1) y calcula el parámetro GL de 13.5.1.
    /// </summary>
    /// <param name="viga">La sección y sus materiales.</param>
    /// <param name="armado">Las varillas de los dos lechos.</param>
    /// <param name="enTension">El lecho en tensión.</param>
    /// <param name="momentoDeServicio">Momento sin factorizar, kg-cm (en magnitud); si no se da, fs = (2/3)fy.</param>
    /// <param name="exposicion">La exposición de la tabla 4.4.1, para el límite de GL.</param>
    /// <param name="nombre">Cómo se llama la sección en la memoria.</param>
    public static ResultadoDeAgrietamiento Revisar(
        VigaDeConcreto viga, ArmadoDeSeccion armado, Lecho enTension, double? momentoDeServicio = null,
        ClaseDeExposicion? exposicion = null, string nombre = "Sección")
    {
        var lecho = armado.De(enTension);
        var n = viga.Acero.Es / viga.Concreto.Ec;
        var agr = SeccionesTransformadas.Agrietada(viga, armado, enTension, n);
        var db1 = lecho.Capa1.Count > 0 ? lecho.Capa1.Max(g => g.Diametro.DiametroCm) : 0;
        var y1 = viga.H - (viga.AlPanoDelEstribo + (db1 / 2));
        var fs = momentoDeServicio is double m
            ? n * Math.Abs(m) * (y1 - agr.Kd) / agr.Iag
            : 2.0 / 3.0 * viga.Acero.Fy;
        var cc = viga.AlPanoDelEstribo;
        var sMax = ReglasDeVigas.SeparacionPorAgrietamiento(fs, cc);
        var barras = lecho.BarrasEnCapa1;
        var s = ReglasDeVigas.SeparacionEntreCentros(viga, barras, db1);

        // GL (13.5.1): dc al centro de la varilla más cercana, A = 2dc·b/N con N varillas
        // equivalentes de la más gruesa, h2/h1 del eje neutro a la cara y al centroide del acero.
        var dc = viga.AlPanoDelEstribo + (db1 / 2);
        var mayor = lecho.Todas.Select(g => g.Diametro.AreaCm2).DefaultIfEmpty(1).Max();
        var nEq = Math.Max(1, lecho.Area / mayor);
        var area = 2 * dc * viga.Bw / nEq;
        var d = viga.PeralteEfectivo(lecho);
        var gl = fs * Math.Cbrt(dc * area) * (viga.H - agr.Kd) / Math.Max(d - agr.Kd, 1e-6);

        var r = new ResultadoDeAgrietamiento
        {
            Fs = fs,
            Cc = cc,
            SeparacionMaxima = sMax,
            Separacion = s,
            Gl = gl,
            LimiteGl = exposicion is ClaseDeExposicion e ? LimiteGl(e) : 0
        };

        var notaFs = momentoDeServicio is null ? "fs = (2/3)fy (13.6.2.1)" : $"fs = {fs:0} kg/cm² del momento de servicio (13.6.2.1)";

        if (barras >= 2)
        {
            r.Agregar(Revision.Maximo($"{nombre}: separación de las varillas a tensión", ReglasDeVigas.Inciso("6.3.7.2.2 y 13.6.2"),
                s, sMax, "cm", notaFs));
        }
        else
        {
            r.Agregar(Revision.Maximo($"{nombre}: ancho de la cara a tensión con una sola varilla", ReglasDeVigas.Inciso("13.6.3"),
                viga.Bw, sMax, "cm", notaFs));
        }

        if (exposicion is ClaseDeExposicion ex)
        {
            r.Avisos.Add($"{nombre}: GL = {gl:0} kg/cm, límite {LimiteGl(ex):0} kg/cm para exposición {ex} (13.5.1)"
                         + (gl <= LimiteGl(ex) ? "." : ": no lo cumple, pero 13.5.2 acepta cumplir 13.6 en su lugar, que es lo que se revisa."));
        }

        return r;
    }
}
