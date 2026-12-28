namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  REVISIÓN DE UNA SECCIÓN DE VIGA (NTC-Concreto 2023, 5.2, 6.3.3, 6.3.5, 6.3.7.2, 7.3.4, 8.3.3)
//
//  Con el armado dado: MR positivo y negativo por compatibilidad de deformaciones (capa común),
//  acero mínimo y máximo de cada lecho según el grado de ductilidad, sección controlada por
//  tensión, separación de varillas (mínima de 14.2 y máxima por agrietamiento de 13.6) y refuerzo
//  de piel si h pasa de 90 cm.
//
//  Qué lecho se revisa como «en tensión»:
//    - en ductilidad alta, los dos, siempre: 8.3.3.1 pide el mínimo en cada lecho de toda
//      sección, porque con sismo los dos lechos se alternan en tensión;
//    - en ductilidad baja y media, el que tenga momento de diseño (6.3.5.1.1: «en toda sección
//      donde se requiera refuerzo a tensión según el análisis»).
//
//  La regla de 4/3 de 6.3.5.1.3 (si el acero colocado es un tercio mayor que el que pide el
//  análisis no hace falta el mínimo) solo se acepta en ductilidad baja y a petición. El programa
//  original la tenía activa por omisión también en vigas sísmicas (problema 2 de la revisión
//  técnica); en ductilidad alta la NTC la excluye de hecho, porque 8.3.3.1 pide el mínimo por su
//  cuenta, y en media no se aplica porque 7.3.4.1.1 exige además dos barras corridas del #4 en
//  ambos lechos.
//
//  Adaptado de motor/core/flexion.py y de las verificaciones de motor/core/detallador_continuo.py
//  de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
//  Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Lo que resiste y lo que cumple una sección de viga con su armado.</summary>
public sealed class ResultadoDeSeccion : ResultadoDeRevision
{
    /// <summary>Cómo se llama la sección en la memoria: «paño izquierdo», «centro del claro».</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>El armado revisado.</summary>
    public ArmadoDeSeccion Armado { get; init; } = new(LechoDeBarras.Vacio, LechoDeBarras.Vacio);

    /// <summary>Momento de diseño positivo (lecho inferior en tensión), kg-cm.</summary>
    public double MuPositivo { get; init; }

    /// <summary>Momento de diseño negativo, en magnitud, kg-cm.</summary>
    public double MuNegativo { get; init; }

    /// <summary>Peralte efectivo con momento positivo (al centroide del lecho inferior), cm.</summary>
    public double PeraltePositivo { get; init; }

    /// <summary>Peralte efectivo con momento negativo (al centroide del lecho superior), cm.</summary>
    public double PeralteNegativo { get; init; }

    /// <summary>La resistencia a momento positivo.</summary>
    public ResultadoFlexion Positivo { get; init; } = new(0, 0.9, 0, 0, 0, false);

    /// <summary>La resistencia a momento negativo.</summary>
    public ResultadoFlexion Negativo { get; init; } = new(0, 0.9, 0, 0, 0, false);

    /// <summary>MR positivo, kg-cm.</summary>
    public double MRPositivo => Positivo.MR;

    /// <summary>MR negativo, kg-cm.</summary>
    public double MRNegativo => Negativo.MR;

    /// <summary>As,mín del lecho inferior (6.3.5.1.2), cm².</summary>
    public double AsMinimoInferior { get; init; }

    /// <summary>As,mín del lecho superior, cm².</summary>
    public double AsMinimoSuperior { get; init; }

    /// <summary>As máximo con el lecho inferior en tensión, según la ductilidad, cm².</summary>
    public double AsMaximoInferior { get; init; }

    /// <summary>As máximo con el lecho superior en tensión, cm².</summary>
    public double AsMaximoSuperior { get; init; }

    /// <summary>La separación máxima por agrietamiento (13.6.2) con que se revisó, cm.</summary>
    public double SeparacionMaximaPorAgrietamiento { get; init; }
}

/// <summary>La revisión de secciones de viga.</summary>
public static class SeccionesDeVigas
{
    /// <summary>
    /// Revisa una sección de viga con su armado y sus momentos de diseño (ya factorizados).
    /// </summary>
    /// <param name="viga">La sección de concreto, sus materiales y su ductilidad.</param>
    /// <param name="armado">Las varillas de los dos lechos.</param>
    /// <param name="muPositivo">Momento de diseño positivo, kg-cm (0 si no hay).</param>
    /// <param name="muNegativo">Momento de diseño negativo, en magnitud, kg-cm (0 si no hay).</param>
    /// <param name="nombre">Cómo se llama la sección en la memoria.</param>
    /// <param name="reservaSuperior">Área del lecho superior apartada para la torsión (6.2.3.4.3), cm².</param>
    /// <param name="reservaInferior">Área del lecho inferior apartada para la torsión, cm².</param>
    /// <param name="esfuerzoDeServicio">fs en servicio para 13.6.2, kg/cm²; si no se da, (2/3)fy (13.6.2.1).</param>
    /// <param name="cuatroTercios">
    /// Aceptar 6.3.5.1.3: si el acero colocado es al menos 4/3 del requerido por el análisis, no
    /// se exige As,mín. Solo vale en ductilidad baja; en media y alta se ignora.
    /// </param>
    public static ResultadoDeSeccion Revisar(
        VigaDeConcreto viga, ArmadoDeSeccion armado, double muPositivo = 0, double muNegativo = 0,
        string nombre = "Sección", double reservaSuperior = 0, double reservaInferior = 0,
        double? esfuerzoDeServicio = null, bool cuatroTercios = false)
    {
        var pos = viga.Resistencia(armado, Lecho.Inferior, reservaInferior);
        var neg = viga.Resistencia(armado, Lecho.Superior, reservaSuperior);
        var fs = esfuerzoDeServicio ?? (2.0 / 3.0 * viga.Acero.Fy);
        var cc = viga.AlPanoDelEstribo;
        var sMax = ReglasDeVigas.SeparacionPorAgrietamiento(fs, cc);

        var r = new ResultadoDeSeccion
        {
            Nombre = nombre,
            Armado = armado,
            MuPositivo = Math.Max(0, muPositivo),
            MuNegativo = Math.Abs(muNegativo),
            PeraltePositivo = viga.PeralteEfectivo(armado, Lecho.Inferior),
            PeralteNegativo = viga.PeralteEfectivo(armado, Lecho.Superior),
            Positivo = pos,
            Negativo = neg,
            AsMinimoInferior = ReglasDeVigas.AceroMinimo(viga, viga.PeralteEfectivo(armado, Lecho.Inferior), Lecho.Inferior),
            AsMinimoSuperior = ReglasDeVigas.AceroMinimo(viga, viga.PeralteEfectivo(armado, Lecho.Superior), Lecho.Superior),
            AsMaximoInferior = ReglasDeVigas.AceroMaximo(viga, armado, Lecho.Inferior),
            AsMaximoSuperior = ReglasDeVigas.AceroMaximo(viga, armado, Lecho.Superior),
            SeparacionMaximaPorAgrietamiento = sMax
        };

        RevisarLecho(r, viga, armado, Lecho.Inferior, r.MuPositivo, pos, reservaInferior, sMax, cuatroTercios);
        RevisarLecho(r, viga, armado, Lecho.Superior, r.MuNegativo, neg, reservaSuperior, sMax, cuatroTercios);
        RevisarColocacion(r, viga, armado, fs);
        return r;
    }

    private static void RevisarLecho(
        ResultadoDeSeccion r, VigaDeConcreto viga, ArmadoDeSeccion armado, Lecho lecho, double mu,
        ResultadoFlexion res, double reserva, double sMax, bool cuatroTercios)
    {
        var nombre = r.Nombre;
        var signo = lecho == Lecho.Inferior ? "positivo" : "negativo";
        var lechoTxt = lecho == Lecho.Inferior ? "lecho inferior" : "lecho superior";
        var barras = armado.De(lecho);
        var area = barras.Area;
        var d = viga.PeralteEfectivo(armado, lecho);
        var alta = viga.Ductilidad == Ductilidad.Alta;
        var enTension = alta || mu > 0;

        if (mu > 0)
        {
            var nota = $"MR con {barras} en tensión y {armado.De(VigaDeConcreto.Otro(lecho))} en compresión; FR = {res.FR:0.000} "
                       + $"({FactoresDeResistencia.Clasificacion(res.Et, viga.Acero.Ety)}, εt = {res.Et:0.0000})"
                       + (reserva > 0 ? $"; sin {reserva:0.00} cm² apartados para torsión" : string.Empty);
            r.Agregar(Revision.Resistencia($"{nombre}: momento {signo}", ReglasDeVigas.Inciso("5.2.2 y 6.2.3.1.1.a"),
                mu, res.MR, "kg-cm", nota));
        }

        if (!enTension)
        {
            return;
        }

        // As,mín (6.3.5.1.2); en alta en cada lecho de toda sección (8.3.3.1).
        var asMin = lecho == Lecho.Inferior ? r.AsMinimoInferior : r.AsMinimoSuperior;
        var notaMin = $"el mayor de 0.8√f'c/fy·b·d y 14/fy·b·d con d = {d:0.0} cm";

        if (cuatroTercios && viga.Ductilidad == Ductilidad.Baja && mu > 0)
        {
            var requerido = Flexion.AceroRequerido(mu, viga.SeccionPara(lecho), d, viga.Concreto, viga.Acero) ?? double.PositiveInfinity;

            if (4.0 / 3.0 * requerido < asMin)
            {
                asMin = 4.0 / 3.0 * requerido;
                notaMin = $"se aceptó 6.3.5.1.3: 4/3 del acero que pide el análisis ({requerido:0.00} cm²)";
            }
        }

        // El acero de torsión se suma al de flexión (6.2.3.4.3): el mínimo se revisa sin él.
        r.Agregar(Revision.Minimo($"{nombre}: acero mínimo, {lechoTxt}",
            ReglasDeVigas.Inciso(alta ? "8.3.3.1 y 6.3.5.1.2" : "6.3.5.1.2"), area - reserva, asMin, "cm²",
            reserva > 0 ? $"{notaMin}; sin los {reserva:0.00} cm² de torsión" : notaMin));

        // Acero máximo según la ductilidad.
        var asMax = lecho == Lecho.Inferior ? r.AsMaximoInferior : r.AsMaximoSuperior;
        var fraccion = ReglasDeVigas.FraccionDelBalanceado(viga.Ductilidad);

        if (fraccion is double f)
        {
            r.Agregar(Revision.Maximo($"{nombre}: acero máximo, {lechoTxt}",
                ReglasDeVigas.Inciso(ReglasDeVigas.IncisoDelAceroMaximo(viga.Ductilidad)), area, asMax, "cm²",
                $"{f * 100:0} % del área balanceada ({asMax / f:0.00} cm², 5.2.1.2, con el acero de compresión)"));
        }
        else
        {
            var rho = area / (viga.Bw * d);
            r.Agregar(Revision.Maximo($"{nombre}: cuantía de tensión, {lechoTxt}", ReglasDeVigas.Inciso("8.3.3.1"),
                rho, ReglasDeVigas.CuantiaMaximaAlta(viga.Acero), "",
                $"ρ = As/(bw·d) = {area:0.00}/({viga.Bw:0.#}·{d:0.0}); 5.2.1.2.1 remite aquí con Q = 4"));
        }

        // Sección controlada por tensión (6.3.3.3.1).
        if (res.Et < double.PositiveInfinity)
        {
            r.Agregar(Revision.Minimo($"{nombre}: deformación neta de tensión, momento {signo}", ReglasDeVigas.Inciso("6.3.3.3.1"),
                res.Et, viga.Acero.Ety + 0.003, "",
                "la viga debe ser controlada por tensión (tabla 3.8.2.2): εt ≥ εty + 0.003"));
        }

        // Agrietamiento: separación de las varillas de la cara a tensión (6.3.7.2.2 → 13.6.2).
        if (mu > 0 && barras.BarrasEnCapa1 > 0)
        {
            var n = barras.BarrasEnCapa1;
            var dbMax = barras.Capa1.Max(g => g.Diametro.DiametroCm);

            if (n >= 2)
            {
                r.Agregar(Revision.Maximo($"{nombre}: separación de varillas a tensión, {lechoTxt}",
                    ReglasDeVigas.Inciso("6.3.7.2.2 y 13.6.2"), ReglasDeVigas.SeparacionEntreCentros(viga, n, dbMax), sMax, "cm",
                    $"38(2 800/fs) − 2.5cc ≤ 30(2 800/fs), con cc = {viga.AlPanoDelEstribo:0.0} cm"));
            }
            else
            {
                r.Agregar(Revision.Maximo($"{nombre}: ancho de la cara a tensión con una sola varilla, {lechoTxt}",
                    ReglasDeVigas.Inciso("13.6.3"), viga.Bw, sMax, "cm"));
            }
        }
    }

    private static void RevisarColocacion(ResultadoDeSeccion r, VigaDeConcreto viga, ArmadoDeSeccion armado, double fs)
    {
        var disponible = ReglasDeVigas.AnchoDisponible(viga);

        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            var l = armado.De(lecho);
            var txt = lecho == Lecho.Superior ? "lecho superior" : "lecho inferior";

            // Cada esquina del estribo abraza una varilla (14.7.1.2): dos por lecho, al menos.
            r.Agregar(Revision.Minimo($"{r.Nombre}: varillas en el {txt}", ReglasDeVigas.Inciso("14.7.1.2"),
                l.Barras, 2, "", "una en cada esquina del estribo"));

            foreach (var (capa, num) in new[] { (l.Capa1, 1), (l.Capa2, 2) })
            {
                if (capa.Count == 0)
                {
                    continue;
                }

                r.Agregar(Revision.Maximo($"{r.Nombre}: ancho que ocupan las varillas, {txt}, capa {num}",
                    ReglasDeVigas.Inciso("14.2.1"), ReglasDeVigas.AnchoQueOcupan(capa, viga.TamanoAgregado), disponible, "cm",
                    "diámetros más la separación libre: el mayor de 2.5 cm, db y 1.5 veces el agregado"));
            }
        }

        // Refuerzo de piel con h > 90 cm (6.3.7.2.3), repartido en toda la altura entre los lechos
        // (en una viga continua la cara a tensión cambia a lo largo del claro).
        if (viga.H > 90.0)
        {
            var cc = viga.AlPanoDelEstribo;
            var sPiel = ReglasDeVigas.SeparacionPorAgrietamiento(fs, cc);
            var alto = viga.H - (2 * viga.AlPanoDelEstribo) - ((armado.Superior.DiametroMayor + armado.Inferior.DiametroMayor) / 2);
            var s = alto / (armado.PielPorCara + 1);
            r.Agregar(Revision.Maximo($"{r.Nombre}: separación del refuerzo de piel", ReglasDeVigas.Inciso("6.3.7.2.3 y 13.6.2"),
                s, sPiel, "cm", $"{armado.PielPorCara} varillas por cara en {alto:0.0} cm entre los lechos"));
        }
    }
}
