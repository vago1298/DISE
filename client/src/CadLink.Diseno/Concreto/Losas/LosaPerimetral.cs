namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  LOSA MACIZA PERIMETRALMENTE APOYADA (NTC-Concreto 2023, 3.4, 6.7, 5.2, 5.5, 13.4 y 4.13)
//
//  Un tablero rectangular apoyado en vigas o muros en sus cuatro lados, por metro de ancho:
//
//    1. MOMENTOS de la tabla 3.4.2.1 (CoeficientesDeTablero) o de un análisis externo. Con los
//       tableros vecinos se revisa 3.4.2.1 c) y se distribuye el desequilibrio (3.4.3.1); el borde
//       común se diseña con el mayor de los dos negativos ya distribuidos.
//    2. FLEXIÓN (5.2) con el peralte real de cada lecho: el refuerzo del claro corto va por fuera
//       (abajo en el lecho inferior, arriba en el superior) y el del largo por dentro, con d menor en
//       un diámetro. La malla superior usa su propio d, no h. As,mín = 0.0018·Ag en cada dirección
//       (6.7.6.1.1, que cubre también 13.8.2.1.1), s ≤ 2h y 45 cm en las secciones críticas
//       (6.7.7.2.2) y la sección controlada por tensión (6.7.3.3.1).
//    3. FRANJAS DE COLUMNA: 0.60 de los momentos de la franja central (nota 1 de la tabla 3.4.2.1). Se
//       informan; la revisión supone la malla de la franja central en todo el ancho, del lado seguro.
//    4. ESQUINAS exteriores (6.7.7.3.1): si dos bordes adyacentes son discontinuos y los apoyos son
//       muros o vigas con αf > 1, refuerzo superior e inferior para el positivo máximo del tablero en
//       un quinto del claro largo desde la esquina, en dos capas paralelas a los lados (6.7.7.3.1.3).
//    5. CORTANTE en una dirección a d del paño (6.7.4.3.2) contra VcR sin estribos (5.5.3.2.1). La
//       NTC 2023 no trae una expresión del cortante de losas perimetrales (la de la edición 2004,
//       (a1/2 − d)(0.95 − 0.5m)w, ya no está). Aquí se toma, como criterio propio, la franja corta
//       al centro del borde largo con su área tributaria a 45°: Vu = wu(a1/2 − d), aumentado 15 % si
//       el tablero tiene bordes continuos y discontinuos (como la tabla 3.3.3.4). Es mayor que la
//       expresión de 2004. Un análisis externo puede dar Vu directamente.
//    6. ESPESOR mínimo de la tabla 6.7.3.1.2 (con αfm del proyectista y +10 % si un borde discontinuo
//       no tiene viga con αf ≥ 0.8, 6.7.3.1.2.1). Si no se cumple, la flecha se calcula (6.7.3.2.1)
//       con 13.4 en la franja central corta: δ = 5a1²/(48·Ec·Ie)·[Mc − 0.1(M1 + M2)] con los momentos
//       de servicio de la misma tabla, Ie de la tabla 13.4.3.2 promediado con 13.4.3.5 y la diferida
//       λΔ = ξ/(1 + 50ρ'), contra 13.4.1.1 con el claro corto (13.4.1.2: el claro que da el mayor
//       cociente deflexión/claro, con apoyos que no se deforman). Es un método de franjas: se dice así.
//    7. RECUBRIMIENTO de 4.13.2.2 b) y 4.13.3.2.
//
//  No se implementan las cargas concentradas de 3.4.5 ni los tableros no rectangulares.
//
//  Escrito desde cero con la NTC-Concreto 2023 (el original analizaba las losas por elementos
//  finitos con una sola combinación; aquí se puede recibir ese resultado en MomentosDeTablero).
// ============================================================================

/// <summary>Un tablero de losa maciza perimetralmente apoyada. Longitudes en cm y cargas en kg/m².</summary>
public sealed record TableroPerimetral
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "T-1";

    /// <summary>Claro corto a1 entre ejes de apoyos, cm.</summary>
    public required double ClaroCorto { get; init; }

    /// <summary>Claro largo a2 entre ejes de apoyos, cm.</summary>
    public required double ClaroLargo { get; init; }

    /// <summary>Ancho de las vigas o muros de apoyo, cm (para los claros libres).</summary>
    public double AnchoDeApoyos { get; init; }

    /// <summary>Espesor h, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>Los bordes discontinuos (los demás son continuos con otro tablero).</summary>
    public IReadOnlyCollection<BordeDeTablero> BordesDiscontinuos { get; init; } = Array.Empty<BordeDeTablero>();

    /// <summary>Losa colada monolíticamente con sus apoyos: caso I de la tabla 3.4.2.1; si no, caso II.</summary>
    public bool Monolitico { get; init; } = true;

    /// <summary>Carga muerta adicional al peso propio, kg/m².</summary>
    public double CargaMuerta { get; init; }

    /// <summary>Carga viva máxima Wm, kg/m².</summary>
    public double CargaViva { get; init; }

    /// <summary>Carga viva media W (sostenida, para la flecha diferida), kg/m².</summary>
    public double CargaVivaMedia { get; init; }

    /// <summary>Muros apoyados en el tablero (3.4.4.2).</summary>
    public IReadOnlyList<MuroSobreTablero> Muros { get; init; } = Array.Empty<MuroSobreTablero>();

    /// <summary>Los tableros vecinos en los bordes continuos (3.4.2.1 c y 3.4.3.1).</summary>
    public IReadOnlyList<VecinoDeBorde> Vecinos { get; init; } = Array.Empty<VecinoDeBorde>();

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 2.0;

    /// <summary>La exposición (tabla 4.13.3.1); null: solo 4.13.2.2 b).</summary>
    public ExposicionDeLosa? Exposicion { get; init; }

    /// <summary>Factor de carga de la muerta (NTC-Criterios, grupo B: 1.3).</summary>
    public double FactorDeCargaMuerta { get; init; } = 1.3;

    /// <summary>Factor de carga de la viva (NTC-Criterios, grupo B: 1.5).</summary>
    public double FactorDeCargaViva { get; init; } = 1.5;

    /// <summary>Peso volumétrico del concreto, kg/m³.</summary>
    public double PesoDelConcreto { get; init; } = 2400;

    /// <summary>
    /// αfm, el promedio de αf = Ecb·Ib/(Ecs·Is) de las vigas del tablero (tabla 6.7.3.1.2, con la viga
    /// T o L de 6.7.4.1.7). Con muros o trabes de rigidez suficiente es mayor que 2.
    /// </summary>
    public required double AlfaFm { get; init; }

    /// <summary>Los bordes discontinuos tienen viga de borde con αf ≥ 0.8 (6.7.3.1.2.1); si no, h mínimo +10 %.</summary>
    public bool VigasDeBordeRigidas { get; init; } = true;

    /// <summary>
    /// La losa se apoya en muros de borde o alguna viga de borde tiene αf &gt; 1.0, así que las esquinas
    /// exteriores están restringidas (6.7.7.3.1).
    /// </summary>
    public bool EsquinasRestringidas { get; init; } = true;

    /// <summary>La losa soporta elementos que se dañan con las flechas (13.4.1.1 b).</summary>
    public bool SoportaElementosQueSeDanan { get; init; }

    /// <summary>Duración de la carga sostenida, meses (tabla 13.4.4.1).</summary>
    public double MesesDeCargaSostenida { get; init; } = 60;

    /// <summary>Peso propio, kg/m².</summary>
    public double PesoPropio => PesoDelConcreto * Espesor / 100.0;

    /// <summary>Claro libre corto, cm.</summary>
    public double ClaroLibreCorto => ClaroCorto - AnchoDeApoyos;

    /// <summary>Claro libre largo, cm.</summary>
    public double ClaroLibreLargo => ClaroLargo - AnchoDeApoyos;

    /// <summary>El a1 de cálculo de la tabla 3.4.2.1: libre en el caso I; entre ejes sin exceder el libre más 2h en el II.</summary>
    public double A1 => Monolitico ? ClaroLibreCorto : Math.Min(ClaroCorto, ClaroLibreCorto + (2 * Espesor));

    /// <summary>El a2 de cálculo.</summary>
    public double A2 => Monolitico ? ClaroLibreLargo : Math.Min(ClaroLargo, ClaroLibreLargo + (2 * Espesor));

    /// <summary>m = a1/a2.</summary>
    public double RelacionDeLados => A1 / A2;

    /// <summary>La carga uniforme equivalente de los muros (3.4.4.2), kg/m².</summary>
    public double CargaDeMuros => Muros.Sum(w => w.Peso / (A1 / 100.0 * A2 / 100.0) * CoeficientesDeTablero.FactorDeMuro(RelacionDeLados, w.ParaleloAlLadoCorto));

    /// <summary>La carga muerta total (peso propio, adicional y muros equivalentes), kg/m².</summary>
    public double CargaMuertaTotal => PesoPropio + CargaMuerta + CargaDeMuros;

    /// <summary>wu = FCM·CM + FCV·Wm, kg/m².</summary>
    public double CargaUltima => (FactorDeCargaMuerta * CargaMuertaTotal) + (FactorDeCargaViva * CargaViva);

    /// <summary>El borde es discontinuo.</summary>
    public bool EsDiscontinuo(BordeDeTablero b) => BordesDiscontinuos.Contains(b);
}

/// <summary>
/// El armado de un tablero. El lecho inferior corto va por fuera; el superior en los bordes largos
/// (varillas en la dirección corta) va por fuera y el de los bordes cortos por dentro.
/// </summary>
public sealed record ArmadoDeLosaPerimetral
{
    /// <summary>Lecho inferior, varillas paralelas al claro corto.</summary>
    public required MallaDeLosa InferiorCorto { get; init; }

    /// <summary>Lecho inferior, varillas paralelas al claro largo.</summary>
    public required MallaDeLosa InferiorLargo { get; init; }

    /// <summary>Lecho superior en el borde largo superior (varillas en la dirección corta); null si no lleva.</summary>
    public MallaDeLosa? BordeLargoSuperior { get; init; }

    /// <summary>Lecho superior en el borde largo inferior.</summary>
    public MallaDeLosa? BordeLargoInferior { get; init; }

    /// <summary>Lecho superior en el borde corto izquierdo (varillas en la dirección larga).</summary>
    public MallaDeLosa? BordeCortoIzquierdo { get; init; }

    /// <summary>Lecho superior en el borde corto derecho.</summary>
    public MallaDeLosa? BordeCortoDerecho { get; init; }

    /// <summary>
    /// Refuerzo superior de las esquinas exteriores, dos capas paralelas a los lados (6.7.7.3.1.3); null
    /// si no hay esquinas exteriores restringidas.
    /// </summary>
    public MallaDeLosa? EsquinaSuperior { get; init; }

    /// <summary>Refuerzo inferior adicional en las esquinas exteriores, en cada dirección; null si basta la malla inferior.</summary>
    public MallaDeLosa? EsquinaInferiorAdicional { get; init; }

    /// <summary>El lecho superior de un borde.</summary>
    public MallaDeLosa? Superior(BordeDeTablero b) => b switch
    {
        BordeDeTablero.LargoSuperior => BordeLargoSuperior,
        BordeDeTablero.LargoInferior => BordeLargoInferior,
        BordeDeTablero.CortoIzquierdo => BordeCortoIzquierdo,
        _ => BordeCortoDerecho
    };
}

/// <summary>La flecha al centro del tablero por la franja central corta.</summary>
/// <param name="Inmediata">Con la muerta y toda la viva, cm.</param>
/// <param name="Sostenida">Inmediata con la carga sostenida, cm.</param>
/// <param name="Diferida">λΔ por la sostenida, cm.</param>
/// <param name="Total">Inmediata más diferida, cm.</param>
/// <param name="Limite">El de 13.4.1.1 con el claro corto, cm.</param>
/// <param name="InerciaEfectiva">Ie promedio con la carga total, cm⁴ por metro.</param>
public sealed record DeflexionDeTablero(double Inmediata, double Sostenida, double Diferida, double Total, double Limite, double InerciaEfectiva);

/// <summary>Lo que se revisó de un tablero perimetral.</summary>
public sealed class ResultadoDeLosaPerimetral : ResultadoDeRevision
{
    /// <summary>Los momentos de diseño (después de distribuir el desequilibrio con los vecinos).</summary>
    public required MomentosDeTablero Momentos { get; init; }

    /// <summary>El armado revisado.</summary>
    public required ArmadoDeLosaPerimetral Armado { get; init; }

    /// <summary>Las secciones de flexión revisadas (franja central).</summary>
    public List<SeccionDeLosa> Secciones { get; } = new();

    /// <summary>Los momentos de las franjas de columna (0.60 de la central), por la misma clave de Secciones.</summary>
    public Dictionary<string, double> FranjasDeColumna { get; } = new();

    /// <summary>Peralte efectivo del lecho inferior corto, cm.</summary>
    public double DCortoInferior { get; init; }

    /// <summary>Peralte efectivo del lecho inferior largo, cm.</summary>
    public double DLargoInferior { get; init; }

    /// <summary>Cortante último a d del paño, kg/m.</summary>
    public double Vu { get; set; }

    /// <summary>VcR sin estribos, kg/m.</summary>
    public double VcR { get; set; }

    /// <summary>El momento de las esquinas exteriores (6.7.7.3.1), kg-cm/m; 0 si no hay.</summary>
    public double MomentoDeEsquina { get; set; }

    /// <summary>Distancia desde la esquina en que va el refuerzo de esquina, cm (un quinto del claro largo).</summary>
    public double LongitudDeEsquina { get; set; }

    /// <summary>La flecha calculada (siempre se calcula; es revisión solo si el espesor no exime).</summary>
    public DeflexionDeTablero? Deflexion { get; set; }

    /// <summary>El espesor mínimo de la tabla 6.7.3.1.2 que exime de calcular flechas, cm (null con αfm ≤ 0.2).</summary>
    public double? EspesorMinimo { get; set; }
}

/// <summary>El diseño y la revisión de losas perimetralmente apoyadas.</summary>
public static class DisenoDeLosaPerimetral
{
    private static readonly BordeDeTablero[] Bordes =
    {
        BordeDeTablero.LargoSuperior, BordeDeTablero.LargoInferior, BordeDeTablero.CortoIzquierdo, BordeDeTablero.CortoDerecho
    };

    /// <summary>Propone las mallas de menos acero y revisa el tablero.</summary>
    /// <param name="momentos">Momentos de un análisis externo; null: la tabla 3.4.2.1.</param>
    /// <param name="minimos">
    /// Ronda 28: los momentos de un análisis del modelo (ETABS o SAP2000) para compararlos: en cada lugar se diseña con el mayor de los
    /// de la tabla (ya con la distribución entre vecinos) y estos; null = solo la tabla (o «momentos»).
    /// </param>
    public static ResultadoDeLosaPerimetral Disenar(TableroPerimetral t, MomentosDeTablero? momentos = null, IReadOnlyList<VarillaCorrugada>? varillas = null,
        MomentosDeTablero? minimos = null)
    {
        if (ClarosInvertidos(t))
        {
            // Con a1 > a2 no hay mallas que proponer: Revisar dice qué falta en los datos.
            var m5 = new MallaDeLosa(CatalogoVarillas.Numero(5), ReglasDeLosas.SeparacionMinima);
            return Revisar(t, new ArmadoDeLosaPerimetral { InferiorCorto = m5, InferiorLargo = m5 }, momentos, minimos);
        }

        var mom = EnvolventeConElModelo(ConVecinos(t, momentos ?? CoeficientesDeTablero.Momentos(t), null), minimos);
        var h = t.Espesor;
        var rec = t.Recubrimiento;
        var c = t.Concreto;
        var a = t.Acero;
        var sMax = ReglasDeLosas.SeparacionMaximaDosDirecciones(h, seccionCritica: true);
        var asMin = ReglasDeLosas.AceroMinimo(100, h);

        MallaDeLosa Malla(double mu, Func<VarillaCorrugada, double> d, bool conMinimo = true)
        {
            double? Req(VarillaCorrugada v)
            {
                var asf = Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(100, h), d(v), c, a);
                return asf is null ? null : (conMinimo ? Math.Max(asf.Value, asMin) : asf.Value);
            }

            return ReglasDeLosas.ElegirMalla(Req, sMax, varillas) ?? new MallaDeLosa(CatalogoVarillas.Numero(5), ReglasDeLosas.SeparacionMinima);
        }

        var infC = Malla(mom.PositivoCorto, v => h - rec - (v.DiametroCm / 2));
        var infL = Malla(mom.PositivoLargo, v => h - rec - infC.Varilla.DiametroCm - (v.DiametroCm / 2));
        MallaDeLosa? Sup(BordeDeTablero b, double dbCruce) =>
            mom.Negativo(b) > 0 ? Malla(mom.Negativo(b), v => h - rec - dbCruce - (v.DiametroCm / 2)) : null;

        var ls = Sup(BordeDeTablero.LargoSuperior, 0);
        var li = Sup(BordeDeTablero.LargoInferior, 0);
        var dbCruce = new[] { ls, li }.Where(m => m is not null).Select(m => m!.Varilla.DiametroCm).DefaultIfEmpty(0).Max();
        var ci = Sup(BordeDeTablero.CortoIzquierdo, dbCruce);
        var cd = Sup(BordeDeTablero.CortoDerecho, dbCruce);

        MallaDeLosa? esqSup = null;
        MallaDeLosa? esqInf = null;

        if (EsquinasExteriores(t) > 0)
        {
            var mEsq = Math.Max(mom.PositivoCorto, mom.PositivoLargo);
            esqSup = Malla(mEsq, v => h - rec - (1.5 * v.DiametroCm));
            var dL = h - rec - infC.Varilla.DiametroCm - (infL.Varilla.DiametroCm / 2);
            var req = Flexion.AceroRequerido(mEsq, SeccionDeViga.Rectangular(100, h), dL, c, a);

            if (req is double r && r > infL.AceroPorMetro + 1e-9)
            {
                var falta = r - infL.AceroPorMetro;
                esqInf = ReglasDeLosas.ElegirMalla(_ => falta, sMax, varillas);
            }
        }

        var armado = new ArmadoDeLosaPerimetral
        {
            InferiorCorto = infC,
            InferiorLargo = infL,
            BordeLargoSuperior = ls,
            BordeLargoInferior = li,
            BordeCortoIzquierdo = ci,
            BordeCortoDerecho = cd,
            EsquinaSuperior = esqSup,
            EsquinaInferiorAdicional = esqInf
        };
        return Revisar(t, armado, momentos, minimos);
    }

    /// <summary>Revisa el tablero con su armado.</summary>
    /// <param name="momentos">Momentos de un análisis externo; null: la tabla 3.4.2.1.</param>
    /// <param name="minimos">Ronda 28: los del modelo; en cada lugar, el mayor (ver Disenar).</param>
    public static ResultadoDeLosaPerimetral Revisar(TableroPerimetral t, ArmadoDeLosaPerimetral armado, MomentosDeTablero? momentos = null, MomentosDeTablero? minimos = null)
    {
        if (ClarosInvertidos(t))
        {
            // a1 es el claro corto (3.4.2.1 y tabla 3.4.2.1) y los bordes se nombran por su largo: con
            // a1 > a2 no se sabe cuáles bordes son los largos, así que no se adivina. Es un dato que no
            // cumple, como en la hoja LOSA EN DOS DIRECCIONES (antes era una excepción que detenía todo).
            var inv = new ResultadoDeLosaPerimetral
            {
                Momentos = momentos ?? CoeficientesDeTablero.Momentos(t),
                Armado = armado,
                DCortoInferior = t.Espesor - t.Recubrimiento - (armado.InferiorCorto.Varilla.DiametroCm / 2),
                DLargoInferior = t.Espesor - t.Recubrimiento - armado.InferiorCorto.Varilla.DiametroCm - (armado.InferiorLargo.Varilla.DiametroCm / 2)
            };
            inv.Agregar(Revision.Maximo("Claro corto no mayor que el claro largo, a1 ≤ a2", ReglasDeLosas.Inciso("3.4.2.1 y tabla 3.4.2.1"),
                t.ClaroCorto, t.ClaroLargo, "cm", "a1 es el claro corto: capture a1 como el menor y nombre los bordes según su largo"));
            inv.Avisos.Add($"El claro corto ({t.ClaroCorto:0} cm) es mayor que el largo ({t.ClaroLargo:0} cm): no se revisó lo demás.");
            return inv;
        }

        var c = t.Concreto;
        var a = t.Acero;
        var h = t.Espesor;
        var rec = t.Recubrimiento;
        var deTabla = momentos is null;
        var mom0 = momentos ?? CoeficientesDeTablero.Momentos(t);
        var revisionesDeVecinos = new List<Revision>();
        var mom = EnvolventeConElModelo(ConVecinos(t, mom0, revisionesDeVecinos), minimos);

        var dbC = armado.InferiorCorto.Varilla.DiametroCm;
        var dCortoInf = h - rec - (dbC / 2);
        var dLargoInf = h - rec - dbC - (armado.InferiorLargo.Varilla.DiametroCm / 2);
        var dbCruce = new[] { armado.BordeLargoSuperior, armado.BordeLargoInferior }.Where(m => m is not null)
            .Select(m => m!.Varilla.DiametroCm).DefaultIfEmpty(0).Max();

        double DSuperior(BordeDeTablero b, MallaDeLosa m) =>
            b is BordeDeTablero.LargoSuperior or BordeDeTablero.LargoInferior
                ? h - rec - (m.Varilla.DiametroCm / 2)
                : h - rec - dbCruce - (m.Varilla.DiametroCm / 2);

        var r = new ResultadoDeLosaPerimetral { Momentos = mom, Armado = armado, DCortoInferior = dCortoInf, DLargoInferior = dLargoInf };
        r.Avisos.Add($"Momentos: {mom.Origen}; wu = {mom.CargaUltima:0.0} kg/m².");
        r.Avisos.AddRange(mom.Avisos);

        // 1. Limitaciones del método de coeficientes (3.4.2.1).
        if (deTabla)
        {
            var limite = t.Monolitico ? 2.5 : 1.5;
            // Sin carga muerta (un peso volumétrico de cero) la relación es infinita si hay viva y cero si no hay nada.
            var relacion = t.CargaMuertaTotal > 0 ? t.CargaViva / t.CargaMuertaTotal : t.CargaViva > 0 ? double.PositiveInfinity : 0;
            r.Agregar(Revision.Maximo("Relación carga viva / carga muerta para usar la tabla 3.4.2.1", ReglasDeLosas.Inciso("3.4.2.1 d)"),
                relacion, limite, "", t.Monolitico ? "losa monolítica con sus apoyos" : "losa no monolítica"));

            if (t.Muros.Count > 0)
            {
                var lineal = t.Muros.Sum(w => w.Peso) / (t.A1 / 100.0 * t.A2 / 100.0);
                var total = t.PesoPropio + t.CargaMuerta + lineal + t.CargaViva;
                r.Agregar(Revision.Maximo("Carga de muros entre la carga total, para la carga equivalente", ReglasDeLosas.Inciso("3.4.4.3"),
                    lineal / total, 0.5, "", $"equivalente {t.CargaDeMuros:0.0} kg/m² con el factor de la tabla 3.4.4.2"));
            }
        }

        foreach (var rv in revisionesDeVecinos)
        {
            r.Agregar(rv);
        }

        // 2. Recubrimiento.
        var dbMax = new[] { armado.InferiorCorto, armado.InferiorLargo, armado.BordeLargoSuperior, armado.BordeLargoInferior, armado.BordeCortoIzquierdo, armado.BordeCortoDerecho }
            .Where(m => m is not null).Max(m => m!.Varilla.DiametroCm);
        var rmin = t.Exposicion is ExposicionDeLosa ex ? ReglasDeLosas.RecubrimientoMinimo(dbMax, ex, c) : Math.Max(dbMax, 1.5);
        r.Agregar(Revision.Minimo("Recubrimiento libre", ReglasDeLosas.Inciso(t.Exposicion is null ? "4.13.2.2 b)" : "4.13.2.2 b) y 4.13.3.2"), rec, rmin, "cm"));

        // 3. Flexión, franja central (las secciones de momento máximo son críticas: s ≤ 2h y 45 cm).
        var sMax = ReglasDeLosas.SeparacionMaximaDosDirecciones(h, seccionCritica: true);
        var mrC = ReglasDeLosas.RevisarFlexion(r, "positivo corto (lecho inferior)", mom.PositivoCorto, armado.InferiorCorto, h, dCortoInf, c, a, sMax, "6.7.7.2.2", "6.7.3.3.1");
        r.Secciones.Add(new SeccionDeLosa("positivo corto", mom.PositivoCorto, mrC, armado.InferiorCorto));
        var mrL = ReglasDeLosas.RevisarFlexion(r, "positivo largo (lecho inferior)", mom.PositivoLargo, armado.InferiorLargo, h, dLargoInf, c, a, sMax, "6.7.7.2.2", "6.7.3.3.1");
        r.Secciones.Add(new SeccionDeLosa("positivo largo", mom.PositivoLargo, mrL, armado.InferiorLargo));

        foreach (var b in Bordes)
        {
            var mu = mom.Negativo(b);
            var malla = armado.Superior(b);
            var donde = $"negativo en el borde {Nombre(b)}{(t.EsDiscontinuo(b) ? " (discontinuo)" : "")}";

            if (mu <= 0 && malla is null)
            {
                continue;
            }

            if (malla is null)
            {
                r.Agregar(Revision.Resistencia($"Flexión, {donde}: falta el lecho superior", ReglasDeLosas.Inciso("5.2"), mu, 0, "kg-cm/m"));
                r.Secciones.Add(new SeccionDeLosa(donde, mu, 0, null));
                continue;
            }

            var mr = ReglasDeLosas.RevisarFlexion(r, donde + " (lecho superior)", mu, malla, h, DSuperior(b, malla), c, a, sMax, "6.7.7.2.2", "6.7.3.3.1");
            r.Secciones.Add(new SeccionDeLosa(donde, mu, mr, malla));
        }

        foreach (var s in r.Secciones)
        {
            r.FranjasDeColumna[s.Donde] = CoeficientesDeTablero.FactorDeFranjaDeColumna * s.Mu;
        }

        r.Avisos.Add($"Franjas de columna (de borde, de ancho a1/4 = {t.ClaroCorto / 4:0} cm, 6.7.4.1.4): 0.60 de los momentos de la franja central; se revisó con la malla de la franja central en todo el ancho.");

        // 4. Esquinas exteriores (6.7.7.3.1).
        var esquinas = EsquinasExteriores(t);

        if (esquinas > 0)
        {
            var mEsq = Math.Max(mom.PositivoCorto, mom.PositivoLargo);
            r.MomentoDeEsquina = mEsq;
            r.LongitudDeEsquina = t.ClaroLargo / 5;

            if (armado.EsquinaSuperior is MallaDeLosa es)
            {
                // Dos capas paralelas a los lados: la de dentro tiene d = h − r − 1.5·db.
                var dEsq = h - rec - (1.5 * es.Varilla.DiametroCm);
                var res = Flexion.Resistencia(SeccionDeViga.Rectangular(100, h), new[] { new CapaDeAcero(es.AceroPorMetro, dEsq) }, c, a);
                r.Agregar(Revision.Resistencia("Refuerzo superior de esquina", ReglasDeLosas.Inciso("6.7.7.3.1"), mEsq, res.MR, "kg-cm/m",
                    $"{es.Texto} en dos capas paralelas a los lados, en {r.LongitudDeEsquina:0} cm desde la esquina (6.7.7.3.1.2); {esquinas} esquina(s)"));
                r.Agregar(Revision.Maximo("Separación del refuerzo de esquina", ReglasDeLosas.Inciso("6.7.7.2.2"), es.Separacion, sMax, "cm"));
            }
            else
            {
                r.Agregar(Revision.Resistencia("Refuerzo superior de esquina: no se colocó", ReglasDeLosas.Inciso("6.7.7.3.1"), mEsq, 0, "kg-cm/m",
                    $"{esquinas} esquina(s) exterior(es) restringida(s)"));
            }

            var extra = armado.EsquinaInferiorAdicional?.AceroPorMetro ?? 0;
            var resL = Flexion.Resistencia(SeccionDeViga.Rectangular(100, h), new[] { new CapaDeAcero(armado.InferiorLargo.AceroPorMetro + extra, dLargoInf) }, c, a);
            var resC = Flexion.Resistencia(SeccionDeViga.Rectangular(100, h), new[] { new CapaDeAcero(armado.InferiorCorto.AceroPorMetro + extra, dCortoInf) }, c, a);
            r.Agregar(Revision.Resistencia("Refuerzo inferior de esquina, dirección larga", ReglasDeLosas.Inciso("6.7.7.3.1"), mEsq, resL.MR, "kg-cm/m",
                extra > 0 ? $"malla inferior más {armado.EsquinaInferiorAdicional!.Texto} en la esquina" : "la malla inferior larga"));
            r.Agregar(Revision.Resistencia("Refuerzo inferior de esquina, dirección corta", ReglasDeLosas.Inciso("6.7.7.3.1"), mEsq, resC.MR, "kg-cm/m"));
        }

        // 5. Cortante a d del paño (6.7.4.3.2).
        var mixto = t.BordesDiscontinuos.Count is > 0 and < 4;
        var vu = mom.CortanteUltimo ?? ((mixto ? 1.15 : 1.0) * mom.CargaUltima / 100.0 * ((t.ClaroLibreCorto / 2) - dCortoInf));
        var mallasCortas = new[] { armado.InferiorCorto, armado.BordeLargoSuperior, armado.BordeLargoInferior }.Where(m => m is not null).Select(m => m!.AceroPorMetro);
        var rho = mallasCortas.Min() / (100 * dCortoInf);
        var vc = CortanteUnaDireccion.SinRefuerzo(c, 100, dCortoInf, rho);
        r.Vu = vu;
        r.VcR = vc.VcR;
        r.Agregar(Revision.Resistencia("Cortante a d del paño, sin estribos", ReglasDeLosas.Inciso("6.7.4.3.2, 6.7.5.3.1.1 y 5.5.3.2.1"), vu, vc.VcR, "kg/m",
            mom.CortanteUltimo is null
                ? $"Vu = {(mixto ? "1.15·" : "")}wu(a1/2 − d) con el área tributaria a 45° (criterio propio; la NTC 2023 no da una expresión); {vc.Ecuacion}"
                : $"Vu del análisis; {vc.Ecuacion}"));

        // 6. Espesor mínimo y flechas.
        Deflexiones(r, t, armado, mom, dCortoInf);
        return r;
    }

    /// <summary>¿El claro «corto» que se dio es mayor que el largo?</summary>
    private static bool ClarosInvertidos(TableroPerimetral t) => t.ClaroCorto > t.ClaroLargo + 1e-9;

    /// <summary>Cuántas esquinas exteriores restringidas hay (dos bordes adyacentes discontinuos).</summary>
    public static int EsquinasExteriores(TableroPerimetral t)
    {
        if (!t.EsquinasRestringidas)
        {
            return 0;
        }

        var n = 0;

        foreach (var largo in new[] { BordeDeTablero.LargoSuperior, BordeDeTablero.LargoInferior })
        {
            foreach (var corto in new[] { BordeDeTablero.CortoIzquierdo, BordeDeTablero.CortoDerecho })
            {
                if (t.EsDiscontinuo(largo) && t.EsDiscontinuo(corto))
                {
                    n++;
                }
            }
        }

        return n;
    }

    private static string Nombre(BordeDeTablero b) => b switch
    {
        BordeDeTablero.LargoSuperior => "largo superior",
        BordeDeTablero.LargoInferior => "largo inferior",
        BordeDeTablero.CortoIzquierdo => "corto izquierdo",
        _ => "corto derecho"
    };

    /// <summary>
    /// 3.4.2.1 c) y 3.4.3.1 con los vecinos: el negativo de cada borde común queda en el mayor de los
    /// dos ya distribuidos.
    /// </summary>
    /// <summary>Los momentos de la tabla 3.4.2.1 con la distribución entre los vecinos del tablero (3.4.3.1), kg-cm/m.</summary>
    public static MomentosDeTablero MomentosConVecinos(TableroPerimetral t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return ConVecinos(t, CoeficientesDeTablero.Momentos(t), null);
    }

    /// <summary>
    /// Ronda 28: en cada lugar (positivos corto y largo, negativo de cada borde) el mayor de «mom» y de los del modelo; sin los del
    /// modelo, «mom» tal cual. Un valor del modelo en 0 (no se leyó ahí) no cambia nada.
    /// </summary>
    public static MomentosDeTablero EnvolventeConElModelo(MomentosDeTablero mom, MomentosDeTablero? delModelo)
    {
        ArgumentNullException.ThrowIfNull(mom);

        if (delModelo is null)
        {
            return mom;
        }

        var r = mom with
        {
            PositivoCorto = Math.Max(mom.PositivoCorto, delModelo.PositivoCorto),
            PositivoLargo = Math.Max(mom.PositivoLargo, delModelo.PositivoLargo),
        };
        var cambiados = new List<string>();

        if (delModelo.PositivoCorto > mom.PositivoCorto)
        {
            cambiados.Add("positivo corto");
        }

        if (delModelo.PositivoLargo > mom.PositivoLargo)
        {
            cambiados.Add("positivo largo");
        }

        foreach (var b in Bordes)
        {
            if (delModelo.Negativo(b) > mom.Negativo(b))
            {
                r = r.ConNegativo(b, delModelo.Negativo(b));
                cambiados.Add("negativo " + Nombre(b));
            }
        }

        return r with
        {
            Origen = mom.Origen + "; comparados con los de " + delModelo.Origen + " (se diseña con el mayor en cada lugar)",
            Avisos = mom.Avisos.Append(cambiados.Count == 0
                ? $"Los momentos de {delModelo.Origen} no pasan de los de la tabla en ningún lugar: se diseña con los de la tabla."
                : $"Los momentos de {delModelo.Origen} son mayores en: {string.Join(", ", cambiados)}; ahí se diseña con ellos.").ToList(),
        };
    }

    private static MomentosDeTablero ConVecinos(TableroPerimetral t, MomentosDeTablero mom, List<Revision>? revisiones)
    {
        var d = t.Espesor - t.Recubrimiento - 0.635;
        var kPropio = d * d * d / t.A1;

        foreach (var v in t.Vecinos)
        {
            if (t.EsDiscontinuo(v.Borde))
            {
                continue;
            }

            var m = mom.Negativo(v.Borde);
            var menor = Math.Min(m, v.MomentoNegativo);
            revisiones?.Add(Revision.Maximo($"Diferencia de negativos con el tablero vecino, borde {Nombre(v.Borde)}", ReglasDeLosas.Inciso("3.4.2.1 c)"),
                Math.Abs(m - v.MomentoNegativo), 0.5 * menor, "kg-cm/m", "no más del 50 % del menor"));

            var kVecino = v.Peralte * v.Peralte * v.Peralte / v.ClaroCorto;
            var (propio, vecino) = CoeficientesDeTablero.DistribuirDesequilibrio(m, kPropio, v.MomentoNegativo, kVecino, t.Monolitico);
            mom = mom.ConNegativo(v.Borde, Math.Max(propio, vecino)) with
            {
                Avisos = mom.Avisos.Append($"Borde {Nombre(v.Borde)}: {m:0} y {v.MomentoNegativo:0} kg-cm/m quedan en {propio:0} y {vecino:0} tras distribuir {(t.Monolitico ? "2/3 del" : "todo el")} desequilibrio con rigideces d³/a1 (3.4.3.1); se diseña con {Math.Max(propio, vecino):0}.").ToList()
            };
        }

        return mom;
    }

    /// <summary>El espesor mínimo (tabla 6.7.3.1.2) y la flecha de la franja central corta (13.4).</summary>
    private static void Deflexiones(ResultadoDeLosaPerimetral r, TableroPerimetral t, ArmadoDeLosaPerimetral armado, MomentosDeTablero mom, double dCortoInf)
    {
        var c = t.Concreto;
        var a = t.Acero;
        var h = t.Espesor;
        var hayDiscontinuos = t.BordesDiscontinuos.Count > 0;
        var hmin = ReglasDeLosas.EspesorMinimoDosDirecciones(t.ClaroLibreLargo, t.ClaroLibreCorto, t.AlfaFm, a, hayDiscontinuos && !t.VigasDeBordeRigidas);
        bool exime;

        if (hmin is double hm)
        {
            // No es una revisión que falle: con h menor que el de la tabla rige la flecha calculada (6.7.3.1.2, 6.7.3.2.1).
            exime = h >= hm - 1e-9;
            r.EspesorMinimo = hm;
            r.Avisos.Add($"Espesor h = {h:0.#} cm {(exime ? "≥" : "<")} h mín = {hm:0.00} cm de la tabla 6.7.3.1.2 (Ln = {t.ClaroLibreLargo:0} cm, " +
                         $"β = {t.ClaroLibreLargo / t.ClaroLibreCorto:0.000}, αfm = {t.AlfaFm:0.##}{(hayDiscontinuos && !t.VigasDeBordeRigidas ? ", +10 % por 6.7.3.1.2.1" : "")}): " +
                         (exime ? "no se necesita calcular las flechas (6.7.3.2.2)." : "se calculan las flechas y rigen (6.7.3.2.1 a)."));
        }
        else
        {
            r.Avisos.Add("αfm ≤ 0.2: el espesor mínimo es el de la tabla 6.7.3.1.1 (losas planas), que no se revisa aquí; la flecha calculada rige.");
            exime = false;
        }

        // Momentos de servicio: los de diseño escalados de wu a la carga de servicio (la misma distribución).
        var wTotal = t.CargaMuertaTotal + t.CargaViva;
        var wSost = t.CargaMuertaTotal + t.CargaVivaMedia;
        // Sin carga (wu = 0) no hay momentos ni flecha: antes 0/0 daba NaN y la flecha no cumplía.
        var kT = mom.CargaUltima > 0 ? wTotal / mom.CargaUltima : 0;
        var kS = mom.CargaUltima > 0 ? wSost / mom.CargaUltima : 0;
        var ec = c.Ec;
        var nMod = a.Es / ec;
        var ig = 100 * h * h * h / 12;
        var mag = ReglasDeLosas.ModuloDeRotura(c) * ig / (h / 2);
        var l = t.A1;
        var sup1 = armado.BordeLargoSuperior;
        var sup2 = armado.BordeLargoInferior;
        var cont1 = !t.EsDiscontinuo(BordeDeTablero.LargoSuperior);
        var cont2 = !t.EsDiscontinuo(BordeDeTablero.LargoInferior);
        var iag3 = ReglasDeLosas.SeccionAgrietada(100, dCortoInf, armado.InferiorCorto.AceroPorMetro, nMod).Iag;

        double IagSup(MallaDeLosa? m) => m is null ? 0 : ReglasDeLosas.SeccionAgrietada(100, h - t.Recubrimiento - (m.Varilla.DiametroCm / 2), m.AceroPorMetro, nMod).Iag;

        double Ie(double k)
        {
            var m1 = k * mom.NegativoLargoSuperior;
            var m2 = k * mom.NegativoLargoInferior;
            var mc = k * mom.PositivoCorto;
            var i3 = ReglasDeLosas.InerciaEfectiva(mc, mag, ig, iag3);
            var i1 = sup1 is null ? ig : ReglasDeLosas.InerciaEfectiva(m1, mag, ig, IagSup(sup1));
            var i2 = sup2 is null ? ig : ReglasDeLosas.InerciaEfectiva(m2, mag, ig, IagSup(sup2));
            return cont1 && cont2 ? (i1 + i2 + (2 * i3)) / 4 : cont1 ? (i1 + (2 * i3)) / 3 : cont2 ? (i2 + (2 * i3)) / 3 : i3;
        }

        double Flecha(double k, double ie)
        {
            var mc = k * mom.PositivoCorto;
            var extremos = k * (mom.NegativoLargoSuperior + mom.NegativoLargoInferior);
            return 5 * l * l / (48 * ec * ie) * Math.Max(0, mc - (0.1 * extremos));
        }

        var ieT = Ie(kT);
        var ieS = Ie(kS);
        var inmediata = Flecha(kT, ieT);
        var sostenida = Flecha(kS, ieS);
        var lambda = ReglasDeLosas.Xi(t.MesesDeCargaSostenida, c);   // ρ' = 0 al centro (13.4.4.1)
        var diferida = lambda * sostenida;
        var total = inmediata + diferida;
        var limite = ReglasDeLosas.DeflexionLimite(t.ClaroCorto, t.SoportaElementosQueSeDanan);
        r.Deflexion = new DeflexionDeTablero(inmediata, sostenida, diferida, total, limite, ieT);

        if (t.CargaVivaMedia <= 0 && t.CargaViva > 0)
        {
            r.Avisos.Add("No se dio la carga viva media: la flecha diferida se calculó solo con la carga muerta.");
        }

        if (!exime || t.SoportaElementosQueSeDanan)
        {
            r.Agregar(Revision.Maximo("Flecha a largo plazo al centro del tablero", ReglasDeLosas.Inciso("6.7.3.2.1, 13.4.1 y 13.4.4"), total, limite, "cm",
                $"franja central corta: inmediata {inmediata:0.000} + λΔ·sostenida = {lambda:0.00}·{sostenida:0.000} cm; Ie = {ieT:0} cm⁴/m"));
        }
        else
        {
            r.Avisos.Add($"El espesor cumple la tabla 6.7.3.1.2: la flecha calculada ({total:0.00} cm contra {limite:0.00} cm) es informativa.");
        }
    }
}
