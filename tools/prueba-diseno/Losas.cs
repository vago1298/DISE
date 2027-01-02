using CadLink.Diseno;
using CadLink.Diseno.Concreto.Escaleras;
using CadLink.Diseno.Concreto.Losas;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  LOSAS Y ESCALERAS (NTC-Concreto 2023, 3.3.2.2, 3.3.3, 3.4, 6.6, 6.7, 13.4)
//
//  Cada número esperado está hecho a mano con la ecuación que se cita. Datos comunes:
//    f'c = 250 kg/cm² (f''c = 212.5, √250 = 15.8114), fy = 4 200, Ec = 14 000√250 = 221 359 kg/cm²;
//    #3: db = 0.9525 cm, ab = 0.712557 cm²; #4: db = 1.27, ab = 1.266769.
//    Momentos por metro de ancho en kg-cm/m; cargas en kg/m².
// ============================================================================

internal static partial class Programa
{
    private static readonly MaterialConcreto LosConcreto = new(250);

    private static Revision LosRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"no hay revisión «{concepto}»");

    private static MallaDeLosa LosMalla(int numero, double s) => new(CatalogoVarillas.Numero(numero), s);

    [Seccion(70, "Losas: franja continua de tres claros con alternancia de la carga viva (3.3.2.2)")]
    private static void LosAlternancia()
    {
        // Tres claros de 400 cm articulados en los extremos; muerta 300 y viva 500 kg/m² sin factores ni peso propio:
        // wD = 3 y wL = 5 kg/cm por metro de ancho. La viva pasa del 75 % de la muerta: se alterna (3.3.2.2.3 y .5).
        var claros = Enumerable.Repeat(new ClaroDeFranja(400, 300, 500), 3).ToList();
        var env = AnalisisDeFranjas.Envolvente(claros, ExtremoDeLaFranja.Articulado, ExtremoDeLaFranja.Articulado, 0, 1.0, 1.0);
        Check("se usaron los patrones de alternancia", env.ConAlternancia);

        // Claro central con 0.75 de la viva solo en él (y la muerta en todos): MB = MC = −0.1·3·L² − 0.05·3.75·L² = −78 000;
        // M al centro = 6.75·400²/8 − 78 000 = 57 000 kg-cm. Con toda la carga en todos los claros (lo que hacía el original,
        // sin alternar) sale 0.025·8·L² = 32 000: 1.78 veces menos.
        Casi("M+ del claro central = 57 000 kg-cm/m (con alternancia)", env.Maximos[1].Max(), 57_000, 1e-6);
        // Claro extremo: rige la carga total: MB = −0.1·8·L² = −128 000; M(160) = 8·160·240/2 − 320·160 = 102 400.
        Casi("M+ del claro extremo = 102 400 kg-cm/m (carga total)", env.Maximos[0].Max(), 102_400, 1e-6);
        Casi("M− en el primer apoyo interior = −128 000 kg-cm/m", env.Minimos[0][AnalisisDeFranjas.Estaciones], -128_000, 1e-6);

        // Con la viva de 200 ≤ 0.75·300 basta la carga completa (3.3.2.2.3): M+ central = 0.025·5·L² = 20 000.
        var sin = AnalisisDeFranjas.Envolvente(Enumerable.Repeat(new ClaroDeFranja(400, 300, 200), 3).ToList(),
            ExtremoDeLaFranja.Articulado, ExtremoDeLaFranja.Articulado, 0, 1.0, 1.0);
        Check("sin alternancia con viva ≤ 75 % de la muerta", !sin.ConAlternancia);
        Casi("M+ central sin alternancia = 20 000 kg-cm/m", sin.Maximos[1].Max(), 20_000, 1e-6);

        // Dos claros iguales con carga uniforme: MB = −wL²/8 (comprobación del método de rigideces).
        var (_, der) = AnalisisDeFranjas.MomentosEnExtremos(new[] { new ClaroDeFranja(400, 0, 0), new ClaroDeFranja(400, 0, 0) },
            new[] { 3.0, 3.0 }, ExtremoDeLaFranja.Articulado, ExtremoDeLaFranja.Articulado);
        Casi("dos claros: MB = −wL²/8 = −60 000 kg-cm", der[0], -60_000, 1e-6);
        // Voladizo de 100 cm: M en su apoyo = −wL²/2.
        var (_, derV) = AnalisisDeFranjas.MomentosEnExtremos(new[] { new ClaroDeFranja(400, 0, 0), new ClaroDeFranja(100, 0, 0) { EsVoladizo = true } },
            new[] { 3.0, 3.0 }, ExtremoDeLaFranja.Articulado, ExtremoDeLaFranja.Articulado);
        Casi("voladizo: M en el apoyo = −3·100²/2 = −15 000 kg-cm", derV[0], -15_000, 1e-6);
    }

    [Seccion(71, "Losas: losa en una dirección por los coeficientes de 3.3.3 y su revisión")]
    private static void LosUnaDireccion()
    {
        // Tres claros de 400 cm entre ejes sobre vigas de 25 cm (Ln = 375), h = 17 (≥ L/24 = 16.7 de la tabla 6.6.3.1.1:
        // no se calculan flechas), muerta adicional 150, viva 250, colada monolíticamente con sus vigas de borde.
        // pp = 408; wu = (1.3·558 + 1.5·250)/100 = 11.004 kg/cm.
        var losa = new LosaEnUnaDireccion
        {
            Espesor = 17,
            Claros = Enumerable.Repeat(new ClaroDeFranja(400, 150, 250) { CargaVivaMedia = 100 }, 3).ToList(),
            ExtremoIzquierdo = ExtremoDeLaFranja.Monolitico,
            ExtremoDerecho = ExtremoDeLaFranja.Monolitico,
            AnchosDeApoyo = new double[] { 25, 25, 25, 25 },
            Concreto = LosConcreto,
            Metodo = MetodoDeAnalisisDeLosa.Coeficientes
        };
        var armado = new ArmadoDeLosaEnUnaDireccion
        {
            Inferior = new[] { LosMalla(3, 15), LosMalla(3, 15), LosMalla(3, 15) },
            Superior = new MallaDeLosa?[] { LosMalla(3, 20), LosMalla(4, 20), LosMalla(4, 20), LosMalla(3, 20) },
            Temperatura = LosMalla(3, 20)
        };
        var r = DisenoDeLosaEnUnaDireccion.Revisar(losa, armado);
        double Mu(string donde) => r.Secciones.First(s => s.Donde == donde).Mu;

        // Tabla 3.3.3.2: extremos monolíticos wuLn²/14 = 110 531.3; interior wuLn²/16 = 96 714.8; negativo interior
        // wuLn²/10 = 154 743.8 (Ln promedio, 3.3.3.2.1); exterior con viga de borde wuLn²/24 = 64 476.6 kg-cm/m.
        CasiRel("M+ del claro extremo = wuLn²/14 = 110 531.3", Mu("claro 1, positivo"), 110_531.25, 1e-6);
        CasiRel("M+ del claro interior = wuLn²/16 = 96 714.8", Mu("claro 2, positivo"), 96_714.844, 1e-6);
        CasiRel("M− interior = wuLn²/10 = 154 743.8", Mu("apoyo 2, negativo"), 154_743.75, 1e-6);
        CasiRel("M− exterior = wuLn²/24 = 64 476.6", Mu("apoyo 1, negativo"), 64_476.563, 1e-6);
        // Tabla 3.3.3.4: 1.15·wuLn/2 en la cara exterior del primer apoyo interior, a d = 14.365 del paño: 2 214.7 kg/m.
        CasiRel("Vu = 1.15·wu·Ln/2 − wu·d = 2 214.7 kg/m", LosRev(r, "Cortante a d del paño").Valor, 2_214.6650, 1e-6);
        Check("avisa que los coeficientes no se redistribuyen (3.3.3.3)", r.Avisos.Any(a => a.Contains("3.3.3.3", StringComparison.Ordinal)));
        Check("con h ≥ L/24 la flecha es informativa (no hay revisión de flecha)", !r.Revisiones.Any(x => x.Concepto.StartsWith("Flecha", StringComparison.Ordinal)));
        Check("la losa por coeficientes cumple", r.Cumple, string.Join("; ", r.Fallas));

        // Claros que difieren más de 20 % (300 y 400): no aplica 3.3.3.1 e) y se usa el análisis elástico.
        var dispar = losa with { Claros = new[] { new ClaroDeFranja(300, 150, 250), new ClaroDeFranja(400, 150, 250), new ClaroDeFranja(300, 150, 250) } };
        var rd = DisenoDeLosaEnUnaDireccion.Revisar(dispar, armado);
        Check("claros dispares: avisa y pasa al análisis elástico", rd.Avisos.Any(a => a.Contains("3.3.3.1", StringComparison.Ordinal)) && rd.Envolvente is not null);

        // Casos que NO cumplen. #3 @ 30 abajo: 2.375 cm²/m < 0.0018·100·17 = 3.06 (6.6.6.1.1), aunque su MR =
        // 0.9·2.375·4 200(14.524 − 0.235) = 128 285 sí da el positivo extremo de 110 531.
        var pobre = armado with { Inferior = new[] { LosMalla(3, 30), LosMalla(3, 30), LosMalla(3, 30) } };
        var rp = DisenoDeLosaEnUnaDireccion.Revisar(losa, pobre);
        Check("con #3 @ 30 abajo NO cumple el acero mínimo", !LosRev(rp, "Acero mínimo, claro 1").Cumple);
        Check("pero sí la flexión", LosRev(rp, "Flexión, claro 1, positivo").Cumple);
        // Con h = 12 (< L/24) la flecha se calcula y rige: a largo plazo pasa de 0.5 + 400/240 = 2.17 cm.
        var delgada = DisenoDeLosaEnUnaDireccion.Revisar(losa with { Espesor = 12 }, armado);
        Check("con h = 12 la flecha rige y NO cumple", !LosRev(delgada, "Flecha a largo plazo, claro 1").Cumple);

        // El diseño automático cumple.
        var dis = DisenoDeLosaEnUnaDireccion.Disenar(losa);
        Check("el diseño automático cumple", dis.Cumple, string.Join("; ", dis.Fallas));
    }

    /// <summary>El tablero de 5 × 6 m de la prueba 72.</summary>
    private static TableroPerimetral LosTablero56() => new()
    {
        Nombre = "T-5x6",
        ClaroCorto = 500,
        ClaroLargo = 600,
        AnchoDeApoyos = 25,
        Espesor = 13,
        BordesDiscontinuos = new[] { BordeDeTablero.LargoInferior, BordeDeTablero.CortoIzquierdo },
        Monolitico = true,
        CargaMuerta = 150,
        CargaViva = 190,
        CargaVivaMedia = 80,
        Concreto = LosConcreto,
        AlfaFm = 2.5
    };

    private static ArmadoDeLosaPerimetral LosArmado56() => new()
    {
        InferiorCorto = LosMalla(3, 20),
        InferiorLargo = LosMalla(3, 20),
        BordeLargoSuperior = LosMalla(3, 15),
        BordeLargoInferior = LosMalla(3, 20),
        BordeCortoIzquierdo = LosMalla(3, 20),
        BordeCortoDerecho = LosMalla(3, 15),
        EsquinaSuperior = LosMalla(3, 20)
    };

    [Seccion(72, "Losas: losa maciza perimetral de 5 × 6 m, tablero de esquina (tabla 3.4.2.1, 6.7, 13.4)")]
    private static void LosPerimetral()
    {
        // Claros de 500 × 600 entre ejes sobre vigas de 25 cm, colada monolíticamente (caso I: claros libres a1 = 475,
        // a2 = 575, m = 0.826087). h = 13 (pp = 312), muerta adicional 150, Wm = 190 y W = 80 kg/m²;
        // wu = 1.3·462 + 1.5·190 = 885.6 kg/m². Bordes discontinuos: el largo inferior y el corto izquierdo (de esquina).
        var t = LosTablero56();
        var m = CoeficientesDeTablero.Momentos(t);
        Igual("tipo de tablero: de esquina", m.Tipo, TipoDeTablero.Esquina);
        CasiRel("m = a1/a2 = 475/575 = 0.826087", t.RelacionDeLados, 0.82608696, 1e-7);
        CasiRel("wu = 885.6 kg/m²", m.CargaUltima, 885.6, 1e-9);

        // Coeficientes interpolados entre m = 0.8 y 0.9 (caso I): positivo corto 338 + 0.26087(306 − 338) = 329.652,
        // negativo continuo corto 675 + 0.26087(557 − 675) = 644.217. M = coef·10⁻⁴·wu·a1² = coef·199.8135 kg-cm/m.
        CasiRel("coeficiente positivo corto = 329.652", m.Coeficientes[MomentoDeTablero.PositivoCorto], 329.65217, 1e-6);
        CasiRel("M+ corto = 65 868.95 kg-cm/m", m.PositivoCorto, 65_868.955, 1e-6);
        CasiRel("M+ largo = 284.348·199.8135 = 56 816.53", m.PositivoLargo, 56_816.534, 1e-6);
        CasiRel("M− borde largo superior (continuo) = 644.217·199.8135 = 128 723.3", m.NegativoLargoSuperior, 128_723.33, 1e-6);
        CasiRel("M− borde largo inferior (discontinuo, caso I) = 241.913·199.8135 = 48 337.5", m.NegativoLargoInferior, 48_337.492, 1e-6);
        CasiRel("M− borde corto izquierdo (discontinuo) = 262.435·199.8135 = 52 438.0", m.NegativoCortoIzquierdo, 52_438.012, 1e-6);
        CasiRel("M− borde corto derecho (continuo) = 484.522·199.8135 = 96 814.0", m.NegativoCortoDerecho, 96_813.985, 1e-6);

        var r = DisenoDeLosaPerimetral.Revisar(t, LosArmado56());
        // Peraltes reales: corto abajo por fuera d = 13 − 2 − 0.476 = 10.524; largo por dentro 9.571 (no h ni el mismo d).
        Casi("d del lecho inferior corto = 10.524 cm", r.DCortoInferior, 10.52375, 1e-9);
        Casi("d del lecho inferior largo = 9.571 cm", r.DLargoInferior, 9.57125, 1e-9);
        // #3 @ 20 = 3.5628 cm²/m: MR corto = 136 985, largo = 124 158; superior #3 @ 15 en el borde continuo largo,
        // por fuera: MR = 180 540; en el corto derecho, por dentro: 163 436 kg-cm/m.
        CasiRel("MR del positivo corto = 136 985", r.Secciones.First(s => s.Donde == "positivo corto").MR, 136_985.19, 1e-6);
        CasiRel("MR del positivo largo con su d = 9.571: 124 158", r.Secciones.First(s => s.Donde == "positivo largo").MR, 124_157.55, 1e-6);
        CasiRel("MR del lecho superior en el borde largo superior = 180 540", LosRev(r, "Flexión, negativo en el borde largo superior").Limite, 180_539.51, 1e-6);
        CasiRel("MR del lecho superior en el borde corto derecho (por dentro) = 163 436", LosRev(r, "Flexión, negativo en el borde corto derecho").Limite, 163_435.99, 1e-6);
        // Franjas de columna: 0.60 de la central.
        CasiRel("franja de columna, positivo corto = 0.6·65 869", r.FranjasDeColumna["positivo corto"], 0.6 * 65_868.955, 1e-6);
        // Esquina exterior (borde largo inferior con corto izquierdo): Mu = M+ máximo = 65 869, en a2/5 = 120 cm.
        CasiRel("momento de esquina = M+ máximo = 65 869 (6.7.7.3.1)", r.MomentoDeEsquina, 65_868.955, 1e-6);
        Casi("refuerzo de esquina en 600/5 = 120 cm (6.7.7.3.1.2)", r.LongitudDeEsquina, 120, 1e-9);
        // Cortante (criterio propio, área tributaria a 45°): Vu = 1.15·8.856·(475/2 − 10.524) = 2 311.6 kg/m;
        // VcR = 0.75·2·λs·ρ^(1/3)·√f'c·100·d con ρ = 3.5628/1 052.4 → 3 747.8 kg/m.
        CasiRel("Vu = 1.15·wu(a1/2 − d) = 2 311.6 kg/m", r.Vu, 2_311.6169, 1e-6);
        CasiRel("VcR = 3 747.8 kg/m", r.VcR, 3_747.7582, 1e-6);
        // Espesor: Ln(0.8 + fy/14 000)/(36 + 9β) = 575·1.1/(36 + 9·1.21053) = 13.488 cm > 13: se calcula la flecha.
        CasiRel("h mín de la tabla 6.7.3.1.2 = 13.488 cm", r.EspesorMinimo!.Value, 13.487654, 1e-6);
        // Flecha de la franja central corta (13.4): Ie = (I1 + 2I3)/3 = 5 965 cm⁴ con la carga total; inmediata 0.6311,
        // sostenida 0.2297, total 0.6311 + 2·0.2297 = 1.0906 cm ≤ 0.5 + 500/240 = 2.583 cm.
        CasiRel("flecha inmediata = 0.6311 cm", r.Deflexion!.Inmediata, 0.63112782, 1e-5);
        CasiRel("flecha total a largo plazo = 1.0906 cm", r.Deflexion.Total, 1.0905900, 1e-5);
        Check("la flecha rige como revisión y cumple", LosRev(r, "Flecha a largo plazo").Cumple);
        Check("el tablero cumple", r.Cumple, string.Join("; ", r.Fallas));

        // NO cumple: sin el refuerzo superior de la esquina exterior.
        var sinEsquina = DisenoDeLosaPerimetral.Revisar(t, LosArmado56() with { EsquinaSuperior = null });
        Check("sin refuerzo de esquina NO cumple 6.7.7.3.1", !LosRev(sinEsquina, "Refuerzo superior de esquina").Cumple);
        // NO cumple: viva de 1 200 kg/m² (1 200/462 = 2.6 > 2.5): no se puede usar la tabla 3.4.2.1.
        var pesada = DisenoDeLosaPerimetral.Revisar(t with { CargaViva = 1200 }, LosArmado56());
        Check("con viva/muerta = 2.6 NO se puede usar la tabla (3.4.2.1 d)", !LosRev(pesada, "Relación carga viva / carga muerta").Cumple);
        // El diseño automático cumple.
        var dis = DisenoDeLosaPerimetral.Disenar(t);
        Check("el diseño automático del tablero cumple", dis.Cumple, string.Join("; ", dis.Fallas));

        // La sección controlada por tensión de una losa en dos direcciones es la de 6.7.3.3.1 (antes citaba 6.6.3.3.1, la de
        // las losas en una dirección; las dos remiten a la tabla 3.8.2.2).
        Check("controlada por tensión: cita 6.7.3.3.1", r.Revisiones.Where(x => x.Concepto.StartsWith("Sección controlada por tensión", StringComparison.Ordinal))
            .All(x => x.Clausula.Contains("6.7.3.3.1", StringComparison.Ordinal) && !x.Clausula.Contains("6.6.3.3.1", StringComparison.Ordinal)));

        // a1 > a2 (6 × 5 m capturado al revés): a1 es el claro corto (3.4.2.1) y los bordes se nombran por su largo, así que no
        // se adivina cuáles son los largos. Antes era una ArgumentException; ahora es una revisión que no cumple, con a1/a2 = 1.2.
        var alReves = DisenoDeLosaPerimetral.Revisar(t with { ClaroCorto = 600, ClaroLargo = 500 }, LosArmado56());
        Check("a1 > a2: NO cumple, sin excepción, y no revisa lo demás", !alReves.Cumple && alReves.Revisiones.Count == 1);
        CasiRel("a1 > a2: D/C = a1/a2 = 1.2", alReves.Revisiones[0].Indice, 1.2, 1e-12);
        Check("a1 > a2: Disenar tampoco lanza", !DisenoDeLosaPerimetral.Disenar(t with { ClaroCorto = 600, ClaroLargo = 500 }).Cumple);

        // Sin ninguna carga (ni peso propio, γ = 0): no hay momentos ni flecha. Antes 0/0 daba NaN en la relación viva/muerta y
        // en la flecha, y las dos «no cumplían».
        var vacia = DisenoDeLosaPerimetral.Revisar(t with { PesoDelConcreto = 0, CargaMuerta = 0, CargaViva = 0, CargaVivaMedia = 0 }, LosArmado56());
        Check("sin cargas: ningún NaN", vacia.Revisiones.All(x => !double.IsNaN(x.Valor)));
        Casi("sin cargas: relación viva/muerta = 0", LosRev(vacia, "Relación carga viva / carga muerta").Valor, 0, 1e-15);
        Casi("sin cargas: flecha = 0", vacia.Deflexion!.Total, 0, 1e-15);
        Check("sin cargas: cumple", vacia.Cumple, string.Join("; ", vacia.Fallas));

        // Distribución del desequilibrio (3.4.3.1): monolíticos, 2/3 en proporción a d³/a1.
        var (p1, v1) = CoeficientesDeTablero.DistribuirDesequilibrio(100, 1, 70, 1, true);
        Casi("desequilibrio 30 con rigideces iguales: 100 − 2/3·30/2 = 90", p1, 90, 1e-12);
        Casi("y el vecino 70 + 10 = 80", v1, 80, 1e-12);
    }

    [Seccion(73, "Losas: comparación con el tablero 1 PB del libro LOSA MACIZA - NTC 2023")]
    private static void LosLibroLosaMaciza()
    {
        // Datos de la hoja «L. ENTREPISO (TABLERO 1 PB)»: 3.70 × 4.25 m, apoyos de 15 cm, h = 12, caso II (no
        // monolítico), un lado largo discontinuo; muerta 153 + 288, Wm = 190: wu = 858.3 kg/m² (C77).
        var t = new TableroPerimetral
        {
            ClaroCorto = 370, ClaroLargo = 425, AnchoDeApoyos = 15, Espesor = 12, Monolitico = false,
            BordesDiscontinuos = new[] { BordeDeTablero.LargoInferior },
            CargaMuerta = 153, CargaViva = 190, CargaVivaMedia = 80, Concreto = LosConcreto, AlfaFm = 2.5,
            Recubrimiento = 1.525
        };
        var m = CoeficientesDeTablero.Momentos(t);
        // Caso II: a1 = mín(370, 355 + 24) = 370 y a2 = 425, como el libro (C12, C13); m = 0.870588 (C14).
        CasiRel("wu = 858.3 kg/m² (C77)", m.CargaUltima, 858.3, 1e-9);
        CasiRel("M− continuo corto = 762.860 kg-m/m (C93)", m.NegativoLargoSuperior, 76_285.972, 1e-6);
        CasiRel("M− continuo largo = 834.605 kg-m/m (C97)", m.NegativoCortoIzquierdo, 83_460.461, 1e-6);
        CasiRel("M+ corto = 395.150 kg-m/m (C109)", m.PositivoCorto, 39_514.986, 1e-6);
        CasiRel("M+ largo = 333.082 kg-m/m (C113)", m.PositivoLargo, 33_308.154, 1e-6);
        Casi("M− en el borde discontinuo del caso II = 0 (C101)", m.NegativoLargoInferior, 0, 1e-12);

        // Lo que el libro hacía distinto antes de corregirlo con las NTC 2023 (tools/ntc2023_losas.py): usaba
        // d = h − r = 10 en las dos direcciones (C37), cuando el lecho largo va por dentro, un diámetro más arriba; y
        // su cortante (C175) era la expresión de la edición 2004, (a1/2 − d)(0.95 − 0.5m)wu·1.15 = 889.1 kg/m. Ahora
        // el libro usa d − db en el lecho largo y, como aquí (la NTC 2023 no trae expresión), el área tributaria a d
        // del paño, que da casi el doble. Recubrimiento libre 1.525 = r − db/2 del libro.
        var r = DisenoDeLosaPerimetral.Revisar(t, new ArmadoDeLosaPerimetral
        {
            InferiorCorto = LosMalla(3, 24), InferiorLargo = LosMalla(3, 24),
            BordeLargoSuperior = LosMalla(3, 24), BordeCortoIzquierdo = LosMalla(3, 24), BordeCortoDerecho = LosMalla(3, 24)
        });
        Casi("d del lecho inferior largo = 12 − 1.525 − 0.9525 − 0.476 = 9.046 cm (el libro corregido, 9.05; antes usaba 10)", r.DLargoInferior, 9.04625, 1e-9);
        CasiRel("Vu = 1.15·8.583·(177.5 − 9.999) = 1 653.3 kg/m (el libro: 889.1 con la expresión de 2004)", r.Vu, 1_653.3127, 1e-6);
        Check("el recubrimiento libre de 1.525 cm NO cumple (como marca el libro en C41: mínimo 1.875 con A1)",
            !DisenoDeLosaPerimetral.Revisar(t with { Exposicion = ExposicionDeLosa.A1 }, r.Armado).Revisiones.First(x => x.Concepto == "Recubrimiento libre").Cumple);
    }

    [Seccion(74, "Escaleras: escalera de un tramo con descanso superior, apoyos articulados (NO cumple la flecha)")]
    private static void LosEscalera()
    {
        // Huella 28, contrahuella 17.5, 10 huellas (280 cm en planta), garganta 12, descanso superior de 120 cm:
        // claro 400 cm. cos θ = 28/√(28² + 17.5²) = 0.847998. Acabados 100, viva 350, media 150 kg/m².
        var e = new EscaleraDeUnTramo
        {
            Huella = 28, Contrahuella = 17.5, Huellas = 10, Garganta = 12, DescansoSuperior = 120,
            CargaMuerta = 100, CargaViva = 350, CargaVivaMedia = 150, Concreto = LosConcreto
        };
        var armado = new ArmadoDeEscalera { Inferior = LosMalla(4, 15), Transversal = LosMalla(3, 25) };
        var r = DisenoDeEscalera.Revisar(e, armado);

        // Peso de la rampa en planta γ(t/cos θ + cp/2) = 2 400(14.151 + 8.75)/100 = 549.62 kg/m²; descanso 288.
        CasiRel("peso propio de la rampa = 549.62 kg/m² en planta", e.PesoDeLaRampa, 549.62332, 1e-6);
        CasiRel("wu rampa = 1.3·649.62 + 1.5·350 = 1 369.51 kg/m²", r.CargaUltimaRampa, 1_369.5103, 1e-6);
        CasiRel("wu descanso = 1.3·388 + 525 = 1 029.4 kg/m²", r.CargaUltimaDescanso, 1_029.4, 1e-9);
        // Simplemente apoyada: RA = [13.6951·280·260 + 10.294·120·60]/400 = 2 677.80 kg; V = 0 en x = 195.53;
        // Mmáx = 2 677.80·195.53 − 13.6951·195.53²/2 = 261 795 kg-cm/m (las estaciones de 1 cm dan 261 793).
        CasiRel("M+ máximo = 261 795 kg-cm/m", r.MomentoPositivo, 261_794.92, 1e-5);
        // #4 @ 15 = 8.4451 cm²/m, d = 12 − 2 − 0.635 = 9.365: MR = 0.9·8.4451·4 200(9.365 − 0.8346) = 272 313.
        CasiRel("MR del lecho inferior = 272 313 kg-cm/m", LosRev(r, "Flexión, positivo").Limite, 272_313.03, 1e-6);
        // Cortante: abajo, a d·cos θ del eje en la rampa, (2 677.80 − 13.6951·7.9415)·cos θ = 2 178.5; arriba, en el
        // descanso, a d del eje: |2 677.80 − 3 834.63 − 10.294·110.635| = 2 295.7 kg/m (rige). VcR = 4 623.1 (λs = 1).
        CasiRel("Vu perpendicular al eje = 2 295.7 kg/m", r.Vu, 2_295.7048, 1e-6);
        CasiRel("VcR = 4 623.1 kg/m", r.VcR, 4_623.1197, 1e-6);
        // Flecha: t mín = 450.2/20 = 22.5 cm > 12 → se calcula. Trabajo virtual con ds = dx/cos θ en la rampa:
        // inmediata 4.029 + 2·3.130 = 10.29 cm > 0.5 + 400/240 = 2.17 cm: NO CUMPLE.
        CasiRel("garganta mínima con la longitud desarrollada = 22.51 cm", r.EspesorMinimo, (280 / 0.847998304) / 20 + 6, 1e-3);
        CasiRel("flecha total = 10.289 cm", r.Deflexion!.Total, 10.289065, 1e-4);
        Check("NO cumple la flecha", !LosRev(r, "Flecha vertical").Cumple);
        Check("solo falla la flecha", r.Fallas.All(f => f.Concepto.StartsWith("Flecha", StringComparison.Ordinal)), string.Join("; ", r.Fallas));
        // Quiebre rampa–descanso superior con el lecho inferior en tensión: cruzar y prolongar ld = 51.1 cm.
        CasiRel("ld del #4 para el quiebre = 4 200·1.27/(6.6·√250) = 51.11 cm", r.LongitudDeDesarrollo, 51.113906, 1e-6);
        Check("avisa el cruce de varillas en el quiebre", r.Avisos.Any(a => a.Contains("Quiebre rampa–descanso superior", StringComparison.Ordinal)));

        // Criterio del proyectista (E.060, no NTC): α = 0.8, M⁻ = M⁺/3 en un apoyo inferior monolítico.
        var k = DisenoDeEscalera.Revisar(e with { ApoyoInferior = ExtremoDeLaFranja.Monolitico, Criterio = new CriterioDeMomentosDelProyectista(0.8, 1.0 / 3.0) }, armado);
        CasiRel("criterio: M⁺ = 0.8·261 793 = 209 435", k.MomentoPositivo, 209_434.73, 1e-6);
        CasiRel("criterio: M⁻ = M⁺/3 = 69 812", k.NegativoInferior, 69_811.576, 1e-6);
        Check("el resultado dice que el criterio no es de la NTC", k.Avisos.Any(a => a.Contains("no es de la NTC", StringComparison.Ordinal)));
        Check("y que da menos que el análisis elástico (M⁻ mínimo wuLn²/24 = 91 301 en el apoyo monolítico)",
            k.Avisos.Any(a => a.Contains("momentos menores", StringComparison.Ordinal)) && Math.Abs(k.Elasticos.NegativoInferior - 91_300.688) < 0.01);
        Check("sin lecho superior en el apoyo monolítico NO cumple", !LosRev(k, "negativo en el apoyo inferior").Cumple);
    }

    [Seccion(75, "Escaleras: rampa recta biempotrada (M = wL²/12 con cualquier inclinación) y diseño automático")]
    private static void LosEscaleraEmpotrada()
    {
        // Rampa sola de 12 huellas de 30 (360 cm), contrahuella 17, garganta 15, empotrada en los dos extremos.
        // cos θ = 0.870022; pp = 2 400(15/0.870022 + 8.5)/100 = 617.78; wu = (1.3·717.78 + 525)/100 = 14.5812 kg/cm.
        // Con la flexibilidad uniforme en la rampa, MA = MB = −wL²/12 = −157 476.7 y M al centro = wL²/24 = 78 738.3.
        var e = new EscaleraDeUnTramo
        {
            Huella = 30, Contrahuella = 17, Huellas = 12, Garganta = 15,
            ApoyoInferior = ExtremoDeLaFranja.Empotrado, ApoyoSuperior = ExtremoDeLaFranja.Empotrado,
            CargaMuerta = 100, CargaViva = 350, CargaVivaMedia = 150, Concreto = LosConcreto
        };
        var r = DisenoDeEscalera.Disenar(e);
        CasiRel("M⁻ en los apoyos = wL²/12 = 157 476.7 kg-cm/m", r.NegativoInferior, 157_476.67, 1e-6);
        CasiRel("igual arriba", r.NegativoSuperior, 157_476.67, 1e-6);
        CasiRel("M⁺ al centro = wL²/24 = 78 738.3 kg-cm/m", r.MomentoPositivo, 78_738.335, 1e-6);
        Check("lleva lecho superior en los dos apoyos", r.Armado.SuperiorEnApoyoInferior is not null && r.Armado.SuperiorEnApoyoSuperior is not null);
        Check("el diseño automático cumple la resistencia", r.Fallas.All(f => f.Concepto.StartsWith("Flecha", StringComparison.Ordinal)), string.Join("; ", r.Fallas));
    }
}
