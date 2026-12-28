using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Diseno.Concreto;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  CIMENTACIÓN (NTC-Concreto 2023, 5.6, 5.9, 6.10.3, 9; NTC-Cimentaciones 2023, 3.3 y 3.4)
//
//  Cada número esperado está hecho a mano con la ecuación que se cita. Datos comunes:
//    f'c = 250 kg/cm² (f''c = 212.5, √250 = 15.8114), fy = 4 200, recubrimiento 7.5 cm;
//    γc = 2 400 kg/m³ = 0.0024 kg/cm³, relleno γr = 1 600 kg/m³ = 0.0016 kg/cm³.
//    #5: db = 1.5875 cm, ab = 1.97933 cm²; #6: db = 1.905, ab = 2.85023.
// ============================================================================

internal static partial class Programa
{
    private static readonly MaterialConcreto CimConcreto = new(250);

    private static Revision CimRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"no hay revisión «{concepto}»");

    private static bool CimHay(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.Any(x => x.Concepto.Contains(concepto, StringComparison.Ordinal));

    /// <summary>La zapata del ejemplo: 240 × 240 × 60, Df = 120, columna de 40 × 40 centrada.</summary>
    private static ZapataAislada CimZapata240() => new()
    {
        Nombre = "Z-1",
        Lx = 240,
        Ly = 240,
        Espesor = 60,
        Desplante = 120,
        Columna = ElementoSobreZapata.Rectangular(40, 40),
        Concreto = CimConcreto
    };

    private static ArmadoDeZapata CimArmado240() => new()
    {
        InferiorX = new ParrillaDeZapata(CatalogoVarillas.Numero(5), 15),
        InferiorY = new ParrillaDeZapata(CatalogoVarillas.Numero(5), 15),
        XEnLaCapaInferior = true,
        Espigas = new EspigasDeColumna(8, CatalogoVarillas.Numero(6))
    };

    [Seccion(60, "Cimentación: presión de contacto, método rígido y área efectiva (NTC-Cim 3.4.2.3.7, NTC-Concreto 9.3.2.4)")]
    private static void CimPresiones()
    {
        // Sin excentricidad: q = P/A = 100 000/(200·200) = 2.5 kg/cm².
        var uniforme = PresionDeContacto.Lineal(200, 200, 100_000, 0, 0);
        Casi("q uniforme = P/A = 2.5 kg/cm²", uniforme.Maxima, 2.5, 1e-9);

        // Dentro del núcleo: q = P/A ± 6P·ex/(Lx²·Ly): ex = 20 → 2.5(1 ± 6·20/200) = 4.0 y 1.0.
        var nucleo = PresionDeContacto.Lineal(200, 200, 100_000, 20, 0);
        Casi("dentro del núcleo: qmax = 2.5(1 + 0.6) = 4.0", nucleo.Maxima, 4.0, 1e-9);
        Casi("dentro del núcleo: qmin = 2.5(1 − 0.6) = 1.0", nucleo.Minima, 1.0, 1e-9);

        // Fuera del núcleo (e = 50 > 200/6): contacto de 3(100 − 50) = 150 cm y qmax = 2P/(3·Ly·(Lx/2 − e)) = 6.667.
        var tri = PresionDeContacto.Lineal(200, 200, 100_000, 50, 0);
        CasiRel("triangular: qmax = 2·100 000/(3·200·50) = 6.6667 kg/cm²", tri.Maxima, 200_000.0 / (3 * 200 * 50), 1e-6);
        CasiRel("triangular: 150 de 200 cm en contacto", tri.FraccionEnContacto, 0.75, 1e-6);
        Casi("triangular: qmin = 0", tri.Minima, 0, 1e-12);

        // Biaxial con levantamiento (resultante en la esquina del núcleo): con ex = ey = 40 sobre 200 × 200
        // la resultante sale del rombo del núcleo (40/33.3 + 40/33.3 > 1). Se comprueba el equilibrio con
        // la integral exacta de la presión sobre la zona en contacto.
        var bi = PresionDeContacto.Lineal(200, 200, 100_000, 40, 40);
        var ig = bi.Integrar(PoligonosAux.Rect(-100, -100, 100, 100));
        CasiRel("biaxial: ∫q dA = P", ig.Fuerza, 100_000, 1e-9);
        CasiRel("biaxial: ∫q·x dA = P·ex", ig.MomentoEnX, 100_000 * 40, 1e-8);
        CasiRel("biaxial: ∫q·y dA = P·ey", ig.MomentoEnY, 100_000 * 40, 1e-8);
        Check("biaxial: parte de la zapata se levanta", bi.FraccionEnContacto < 1);

        // Fuera de la zapata no hay equilibrio.
        Check("e = Lx/2: sin equilibrio (se voltea)", !PresionDeContacto.Lineal(200, 200, 100_000, 100, 0).HayEquilibrio);

        // Área efectiva: B' = 200 − 2·20 = 160, q = 100 000/(160·200) = 3.125.
        var ef = PresionDeContacto.ConAreaEfectiva(200, 200, 100_000, 20, 0);
        Casi("área efectiva: q = P/(B'·L') = 3.125 kg/cm²", ef.Maxima, 3.125, 1e-9);
        CasiRel("área efectiva: B'L'/A = 0.8", ef.FraccionEnContacto, 0.8, 1e-9);
    }

    [Seccion(61, "Cimentación: zapata aislada 240 × 240 × 60 con P = 150 t y momentos, revisada completa")]
    private static void CimZapataCompleta()
    {
        // Combinación 1.3CM + 1.5CV ya factorizada: Pu = 150 t, Mux = 10 t·m, Muy = 20 t·m, Vux = 2 t, Vuy = 1 t,
        // dadas en la cara superior de la zapata (brazo de los cortantes H = h = 60 cm).
        var u = CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 150, 10, 20, 2, 1);
        var terreno = TerrenoDeCimentacion.ConResistenciaDeDiseno(4.0, "EMS de prueba");
        var z = CimZapata240();
        var r = RevisionDeZapataAislada.Revisar(z, CimArmado240(), new[] { u }, terreno);
        var p = r.Presiones[0];

        // Pesos: zapata 0.0024·60·240² = 8 294.4 kg (×1.3 = 10 782.72); relleno 0.0016·(120 − 60)·(240² − 40²) = 5 376 kg (×1).
        // ΣQFc = 150 000 + 10 782.72 + 5 376 = 166 158.72 kg.
        CasiRel("ΣQ·FC = Pu + 1.3·peso de la zapata + relleno = 166 158.72 kg (NTC-Cim 3.3.1)", p.CargaTotal, 166_158.72, 1e-9);

        // Momentos en el fondo: Mx = 10·10⁵ + 1 000·60 = 1 060 000; My = 20·10⁵ + 2 000·60 = 2 120 000 kg-cm
        // (el cortante de la base por su brazo). ex = 2 120 000/166 158.72 = 12.7589; ey = 6.3794 cm.
        CasiRel("ex = (My + Vx·H)/ΣQ = 12.7589 cm (con el cortante de la base)", p.Ex, 12.758885, 1e-6);
        CasiRel("ey = (Mx + Vy·H)/ΣQ = 6.3794 cm", p.Ey, 6.379442, 1e-6);

        // Área efectiva: B' = 240 − 2·12.7589 = 214.4822, L' = 240 − 2·6.3794 = 227.2411 → q = 3.40914 ≤ r = 4.0.
        CasiRel("B' = Lx − 2ex = 214.4822 cm (NTC-Cim 3.4.2.3.7)", p.AnchoEfectivoX, 214.48223, 1e-6);
        CasiRel("ΣQFc/A' = 3.40914 kg/cm² (NTC-Cim 3.4.2.1)", p.PresionEfectiva, 3.4091406, 1e-6);
        Check("capacidad de carga cumple (3.409 < 4.0)", CimRev(r, "Capacidad de carga").Cumple);

        // Método rígido: dentro del núcleo (12.76/40 + 6.38/40 = 0.48 < 1): q = P/A ± My(L/2)/I ± Mx(L/2)/I, I = 240⁴/12.
        // qmax = 2.88470 + 2 120 000·120/276 480 000 + 1 060 000·120/276 480 000 = 4.26491; qmin = 1.50449 kg/cm².
        CasiRel("qmax con el método rígido = 4.26491 kg/cm²", p.PresionMaximaLineal, 4.2649083, 1e-6);
        CasiRel("qmin con el método rígido = 1.50449 kg/cm²", p.PresionMinimaLineal, 1.5044917, 1e-6);
        Casi("toda la zapata en contacto", p.FraccionEnContacto, 1.0, 1e-9);

        // Peraltes: #5 en x abajo: dx = 60 − 7.5 − 0.79375 = 51.70625; dy = 60 − 7.5 − 1.5875 − 0.79375 = 50.11875; d = 50.9125.
        Casi("dx = 51.706 cm", r.PeralteX, 51.70625, 1e-9);
        Casi("dy = 50.119 cm", r.PeralteY, 50.11875, 1e-9);

        // Flexión (reacción uniforme en el área efectiva, 9.3.2.4): q0 = 3.40914 sobre x ∈ [−94.48, 120] y y ∈ [−107.24, 120];
        // peso que gravita w = 1.3·0.0024·60 + 0.0016·60 = 0.2832 kg/cm².
        // Cara derecha (x = 20): Mu = (100²/2)(q0·227.2411 − w·240) = 5 000·(774.700 − 67.968) = 3 533 645 kg-cm.
        CasiRel("Mu en la cara +x = 3 533 645 kg-cm (9.4.7.6)", r.FlexionEnX!.MuInferior, 3_533_644.53, 1e-6);
        // Cara +y: Mu = 5 000·(q0·214.4822 − 67.968) = 3 316 160 kg-cm.
        CasiRel("Mu en la cara +y = 3 316 160 kg-cm", r.FlexionEnY!.MuInferior, 3_316_160.37, 1e-6);

        // 16#5 en 240 cm (⌈225/15⌉ + 1): As = 31.6692 cm² ≥ 0.0018·240·60 = 25.92.
        // a = 31.6692·4 200/(212.5·240) = 2.60805 cm; MR = 0.9·31.6692·4 200(51.70625 − 1.30403) = 6 033 632 kg-cm.
        CasiRel("As colocado = 16·1.97933 = 31.669 cm²", r.FlexionEnX.AceroColocado, 31.669217, 1e-6);
        CasiRel("MR en x = 0.9·As·fy(d − a/2) = 6 033 632 kg-cm", r.FlexionEnX.MomentoResistente, 6_033_632.12, 1e-6);
        Casi("As mínimo = 0.0018·240·60 = 25.92 cm² (6.7.6.1.1)", r.FlexionEnX.AceroMinimo, 25.92, 1e-9);
        Check("flexión en x cumple", CimRev(r, "Flexión en la cara, varillas en x").Cumple);
        Check("sin parrilla superior (sin momento negativo)", !r.FlexionEnX.RequiereParrillaSuperior && !r.FlexionEnY.RequiereParrillaSuperior);

        // Cortante en una dirección a d de la cara: x = 20 + 51.70625 = 71.70625.
        // Vu = 48.29375·(q0·227.2411 − 0.2832·240) = 34 130.6 kg.
        // λs = √(2/(1 + 0.04·51.70625)) = 0.807364; ρ = 31.6692/(240·51.70625) = 0.0025520, ρ^(1/3) = 0.136641;
        // Vc = 2·0.807364·0.136641·15.8114·240·51.70625 = 43 296.4 kg → VcR = 0.75·Vc = 32 472.3 kg < Vu: NO CUMPLE.
        CasiRel("Vu a d de la cara +x = 34 130.6 kg (9.4.8.2)", r.CortanteEnX!.Vu, 34_130.589, 1e-6);
        CasiRel("VcR = 0.75·2λsρ^(1/3)√f'c·b·d = 32 472.3 kg (5.5.3.2.1)", r.CortanteEnX.VcR, 32_472.285, 1e-6);
        Check("el cortante en una dirección en x NO cumple (λs y ρ^(1/3) de la NTC 2023)", !CimRev(r, "Cortante en una dirección a d de la cara, sección perpendicular a x").Cumple);

        // Punzonamiento: b1 = 40 + 50.9125 = 90.9125, bo = 363.65 cm, área interior 8 265.08 cm² (dentro del área efectiva).
        // Vu = 150 000 − (3.40914 − 0.2832)·8 265.08 = 124 163.8 kg.
        // 0.2·Vu·d = 1 264 298 kg-cm: My = 2 000 000 lo pasa (se transmite), Mx = 1 000 000 no (6.7.4.4.2.2).
        // γv = 1 − 1/(1 + 2/3) = 0.4; Jc = d·b1³/6 + b1·d³/6 + d·b1·b1²/2 = 27 503 357 cm⁴;
        // vu = 124 163.8/(363.65·50.9125) + 0.4·2 000 000·45.45625/27 503 357 = 6.70636 + 1.32221 = 8.02857 kg/cm².
        // vcR: λs(50.9125) = 0.811574; a) 0.75·0.811574·15.8114 = 9.62409 (rige), b) 14.436, c) 19.749.
        var pz = r.Punzonamiento!;
        CasiRel("Vu de punzonamiento = 124 163.8 kg", pz.Vu, 124_163.84, 1e-6);
        Casi("bo = 4(40 + d) = 363.65 cm", pz.Seccion.Bo, 363.65, 1e-6);
        CasiRel("vu = Vu/(bo·d) + γv·Msc·c/Jc = 8.02857 kg/cm² (6.7.4.4.2)", pz.EsfuerzoMaximo, 8.0285664, 1e-6);
        CasiRel("vcR = FR·λs·√f'c = 9.62409 kg/cm² (tabla 5.6.2.1.1 a)", pz.Resistencia, 9.6240888, 1e-6);
        Igual("rige la expresión a) de la tabla 5.6.2.1.1", pz.Expresion, "a");
        Casi("γv = 0.4 en columna cuadrada (ec. 6.7.4.4.2.3)", pz.GammaV1, 0.4, 1e-12);
        Check("el punzonamiento cumple", CimRev(r, "punzonamiento").Cumple);

        // 6.7.6.1.2: vuv = 6.70636 > 0.5·0.75·λs·√f'c = 4.81204 → As,mín = 5·vuv·blosa·bo/(FR·αs·fy), blosa = 40 + 2·90 = 220:
        // 5·6.70636·220·363.65/(0.75·40·4 200) = 21.291 cm²; en los 220 cm caben 14#5 = 27.71 cm².
        CasiRel("As,mín en blosa por punzonamiento = 21.291 cm² (6.7.6.1.2)", CimRev(r, "Acero en blosa por cortante en dos direcciones, varillas en x").Limite, 21.290843, 1e-6);
        CasiRel("14#5 dentro de blosa = 27.711 cm²", CimRev(r, "Acero en blosa por cortante en dos direcciones, varillas en x").Valor, 14 * 1.979326, 1e-6);

        // Aplastamiento (5.9.1.1): A1 = 1 600, A2 = (40 + 2·100)² = 57 600 (e = mín(2h = 120, 100)): √(A2/A1) = 6 → 2.
        // BR de la zapata = 0.65·2·0.85·250·1 600 = 442 000; de la columna 0.65·0.85·250·1 600 = 221 000 kg (rige, 6.10.3.3.4).
        Casi("A2 = 57 600 cm²", r.Aplastamiento!.A2, 57_600, 1e-3);
        Casi("BR = 221 000 kg (el de la columna, 6.10.3.3.4)", r.Aplastamiento.BR, 221_000, 1e-6);
        // Compresión: Pu = 150 000 ≤ BR + 0.65·22.8018·4 200 = 283 250.
        CasiRel("compresión en la interfaz: BR + 0.65·As·fy = 283 249.0 kg", CimRev(r, "Compresión en la interfaz").Limite, 221_000 + (0.65 * 22.801837 * 4200), 1e-6);
        // Espigas: 8#6 = 22.802 ≥ 0.005·1 600 = 8 cm² (6.10.3.4.1).
        Casi("espigas: 0.005·Ag = 8 cm²", CimRev(r, "Acero que cruza la interfaz").Limite, 8.0, 1e-9);
        // Fricción: VR = 0.75·0.6(22.802·4 200 + 150 000) = 110 595, con tope 0.75·mín(0.2·250·1 600, 55·1 600) = 60 000 kg.
        Casi("cortante por fricción: VR con el tope de la tabla 5.7.2.3 = 60 000 kg", CimRev(r, "Cortante por fricción").Limite, 60_000, 1e-6);
        // Anclaje de las espigas: disponible 60 − 7.5 − 2·1.5875 = 49.325 cm ≥ máx(Ldh = 26.566, Ldc = 37.952).
        CasiRel("Ldc del #6 = 0.075·4 200·1.905/√250 = 37.952 cm (14.4.9)", CimRev(r, "Longitud para anclar las espigas").Limite, 37.952075, 1e-6);
        Casi("espacio para anclar = 49.325 cm", CimRev(r, "Longitud para anclar las espigas").Valor, 49.325, 1e-9);
        // Anclaje de la parrilla: Ld del #5 = 4 200/(6.6·15.8114)·1.5875 = 63.892 ≤ 100 − 7.5 = 92.5: va recta.
        CasiRel("Ld del #5 = 63.892 cm desde la cara (14.4.2)", CimRev(r, "Longitud para desarrollar la varilla recta, parrilla inferior en x").Limite, 63.892383, 1e-6);

        Check("la zapata NO cumple (solo por cortante en una dirección)",
            !r.Cumple && r.Fallas.All(f => f.Concepto.StartsWith("Cortante en una dirección", StringComparison.Ordinal)),
            string.Join("; ", r.Fallas));
    }

    [Seccion(62, "Cimentación: zapata corrida bajo muro de mampostería (el caso de la hoja ZAPATA CENTRAL del libro)")]
    private static void CimZapataCorrida()
    {
        // Datos de la hoja ZAPATA CENTRAL de ZAPATA_CORRIDA_NTC2023.xlsm: B = 150, h = 25, Df = 80, muro de mampostería
        // c = 20, r = 12 t/m² = 1.2 kg/cm², Pu = 1.3·8 + 1.5·1.5 = 12.65 t/m y Mu = 0.5 t·m/m. Con la reacción lineal
        // (la que usa el libro, C77) para poder comparar.
        var z = new ZapataCorrida { Ancho = 150, Espesor = 25, Desplante = 80, AnchoDelMuro = 20, Muro = MaterialDelMuro.Mamposteria, Concreto = CimConcreto };
        var armado = new ArmadoDeZapataCorrida
        {
            Transversal = new ParrillaDeZapata(CatalogoVarillas.Numero(4), 25),
            Longitudinal = new ParrillaDeZapata(CatalogoVarillas.Numero(4), 20)
        };
        var u = new CargaEnCimentacion("1.3CM+1.5CV", 12_650, 0, 50_000, 0, 0);
        var cr = new CriteriosDeZapata { Distribucion = DistribucionDeReaccion.Lineal, DespreciarFactorDeTamano = true };
        var r = RevisionDeZapataCorrida.Revisar(z, armado, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(1.2), cr);
        var p = r.Presiones[0];

        // Zapata 0.0024·25·150·100 = 900 kg/m (×1.3) y relleno 0.0016·55·130·100 = 1 144 kg/m (×1, NTC-Cim 3.3.1):
        // ΣQFc = 12 650 + 1 170 + 1 144 = 14 964 kg/m, lo mismo que el libro (C51) desde que se corrigió con las NTC 2023
        // (tools/ntc2023_zapata_corrida.py): antes multiplicaba también el relleno por 1.3 y daba 15 307.2.
        Casi("ΣQFc = 12 650 + 1.3·900 + 1 144 = 14 964 kg/m (relleno con FC = 1)", p.CargaTotal, 14_964, 1e-6);
        // e = 50 000/14 964 = 3.3414 cm, B' = 143.3173, q = 14 964/(143.3173·100) = 1.04412 kg/cm² < 1.2.
        CasiRel("e = M/ΣQ = 3.3414 cm", p.Ex, 3.3413526, 1e-6);
        CasiRel("ΣQFc/B' = 1.04412 kg/cm² (lo mismo que el libro corregido; con 1.3 en el relleno daba 1.06695)", p.PresionEfectiva, 1.0441168, 1e-6);
        Check("capacidad de carga cumple", CimRev(r, "Capacidad de carga").Cumple);

        // Sección crítica a c/4 = 5 cm del eje (tabla 9.4.7.4, mampostería): volado de 70 cm, como el libro (C84).
        // q(x) = 0.9976 + 0.00177778·x; Mu = 100·[∫₅⁷⁵ q(ξ − 5)dξ − 0.078·70²/2 − 0.088·(70² − 5²)/2]
        //    = 100·(2 669.157 − 191.1 − 214.5) = 226 355.7 kg-cm/m. El relleno no está sobre el muro (de 5 a 10 cm no
        // hay relleno). El libro reparte el relleno en todo B y da 229 120 (1.2 % más, del lado seguro).
        CasiRel("Mu en la sección crítica = 226 355.7 kg-cm/m", r.Mu, 226_355.70, 1e-6);
        // #4 @ 25: As = 5.06707 cm²/m, d = 25 − 7.5 − 0.635 = 16.865, a = 1.00149, MR = 0.9·As·fy(d − a/2) = 313 433.
        Casi("d = 16.865 cm", r.D, 16.865, 1e-9);
        CasiRel("MR = 313 433 kg-cm/m (el libro, con ab = 1.27: 314 208)", r.MR, 313_433.43, 1e-6);
        // Cortante a d de la sección (x = 21.865): Vu = 100·[∫q − 0.166·53.135] = 4 876.2 kg/m (libro: 4 938.6).
        // VcR sin λs (9.3.1.6): 1.5·ρ^(1/3)·√250·100·16.865 con ρ = 0.0030045 → 5 771.7 kg/m (libro: 5 776.6).
        CasiRel("Vu a d de la sección crítica = 4 876.2 kg/m", r.Vu, 4_876.2108, 1e-6);
        CasiRel("VcR = 5 771.7 kg/m (λs despreciado, 9.3.1.6)", r.VcR, 5_771.7113, 1e-6);
        // Longitudinal: ⌈135/20⌉ + 1 = 8#4 = 10.134 ≥ 0.0018·150·25 = 6.75 cm².
        CasiRel("8#4 longitudinales = 10.134 cm² (13.8.2.1.1)", CimRev(r, "Acero longitudinal").Valor, 10.134150, 1e-6);
        Check("la zapata corrida cumple", r.Cumple, string.Join("; ", r.Fallas));

        // Caso que NO cumple: con r = 1.0 kg/cm² el terreno no alcanza (1.044 > 1.0).
        var r2 = RevisionDeZapataCorrida.Revisar(z, armado, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(1.0), cr);
        Check("con r = 1.0 kg/cm² NO cumple la capacidad de carga", !CimRev(r2, "Capacidad de carga").Cumple);

        // Proponer con r = 1.0: el ancho crece hasta que cumple el terreno.
        var (zp, _, rp) = RevisionDeZapataCorrida.Proponer(z with { Ancho = 100 }, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(1.0), cr);
        Check($"la propuesta con r = 1.0 cumple (B = {zp.Ancho:0} cm, h = {zp.Espesor:0} cm)", rp.Cumple, string.Join("; ", rp.Fallas));
        Check("y es más ancha que 150 cm", zp.Ancho > 150);
    }

    [Seccion(63, "Cimentación: zapata de lindero con excentricidad (NO cumple sola) y su trabe de liga")]
    private static void CimZapataDeLindero()
    {
        // 150 × 250 × 50, Df = 100, columna de 40 × 40 al ras del borde +x: su eje a 75 − 20 = 55 cm del centro.
        var z = new ZapataAislada
        {
            Lx = 150, Ly = 250, Espesor = 50, Desplante = 100, PosicionX = 55,
            Columna = ElementoSobreZapata.Rectangular(40, 40), Concreto = CimConcreto
        };
        var armado = CimArmado240() with { Espigas = null };
        var cr = new CriteriosDeZapata { ElementoAislado = true };
        var u = CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 60, 0, 0);
        var r = RevisionDeZapataAislada.Revisar(z, armado, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(2.5), cr);
        var p = r.Presiones[0];

        Igual("se reconoce como zapata de lindero", r.Tipo, TipoDeZapataAislada.Lindero);
        // ΣQFc = 60 000 + 1.3·4 500 + 0.0016·50·(37 500 − 1 600) = 68 722 kg; ex = 60 000·55/68 722 = 48.0196 cm > Lx/6 = 25.
        Casi("ΣQFc = 68 722 kg", p.CargaTotal, 68_722, 1e-6);
        CasiRel("ex = P·55/ΣQ = 48.0196 cm (la excentricidad de la columna)", p.Ex, 48.019557, 1e-6);
        // Método rígido: contacto 3(75 − 48.0196) = 80.94 cm (54 %), qmax = 2ΣQ/(3·Ly·(Lx/2 − e)) = 6.7923 kg/cm².
        CasiRel("solo el 54 % en contacto: 3(Lx/2 − e)/Lx = 0.53961", p.FraccionEnContacto, 0.53960886, 1e-6);
        CasiRel("qmax = 6.7923 kg/cm²", p.PresionMaximaLineal, 6.7922779, 1e-6);
        // Área efectiva: B' = 150 − 96.039 = 53.961; q = 68 722/(53.961·250) = 5.0942 > r = 2.5: NO CUMPLE.
        CasiRel("ΣQFc/A' = 5.0942 kg/cm²", p.PresionEfectiva, 5.0942084, 1e-6);
        Check("NO cumple la capacidad de carga (5.09 > 2.5)", !CimRev(r, "Capacidad de carga").Cumple);
        CasiRel("NO cumple el tercio medio: ex/(Lx/6) = 1.9208 (9.4.5, elemento aislado)", CimRev(r, "Excentricidad de la resultante").Valor, 48.019557 / 25, 1e-6);
        Check("el resultado avisa la pérdida de contacto", r.Avisos.Any(a => a.Contains("en contacto", StringComparison.Ordinal)));

        // La salida: trabe de liga a la columna interior (P2 = 100 t, a 500 cm): R1 = P1·L/(L − e) = 67 415.7 kg,
        // R2 = P2 − P1·e/(L − e) = 92 584.3 kg; la trabe toma M = P1·e = 3 300 000 kg-cm y V = R1 − P1 = 7 415.7 kg.
        var eq = TrabesDeLiga.ZapataDeLindero(60_000, 100_000, 500, 55);
        CasiRel("R1 = 67 415.7 kg", eq.ReaccionDeLindero, 67_415.730, 1e-6);
        CasiRel("R2 = 92 584.3 kg", eq.ReaccionInterior, 92_584.270, 1e-6);
        Casi("M en la trabe = P1·e = 3 300 000 kg-cm", eq.MomentoEnLaTrabe, 3_300_000, 1e-6);
        CasiRel("V en la trabe = 7 415.7 kg", eq.CortanteEnLaTrabe, 7_415.730, 1e-6);

        // Una trabe de 30 × 60 con claro libre 460 NO cumple 9.5.1.1 (menor dimensión ≥ máx(460/20, 45) = 45 cm) ni la
        // flexión: 4#6 arriba, d = 60 − 7.5 − 0.9525 − 0.9525 = 50.595; sin el acero de compresión MR = 0.9·11.401·4 200
        // ·(50.595 − 3.7556) = 2 018 566 kg-cm < 3 300 000.
        var t = new Contratrabe { Ancho = 30, Peralte = 60, ClaroLibre = 460, Concreto = CimConcreto };
        var at = new ArmadoDeContratrabe(3, CatalogoVarillas.Numero(6), 4, CatalogoVarillas.Numero(6), CatalogoVarillas.Numero(3), 2, 20);
        var rt = RevisionDeContratrabes.Revisar(t, at, new[] { new FuerzasEnContratrabe("1.3CM+1.5CV", 0, eq.MomentoEnLaTrabe, eq.CortanteEnLaTrabe) });
        Check("contratrabe 30 × 60: NO cumple la menor dimensión (30 < 45 cm, 9.5.1.1)", !CimRev(rt, "Menor dimensión").Cumple);
        var mrSup = CimRev(rt, "Flexión con tensión arriba").Limite;
        Check("MR con tensión arriba ≥ 2 018 566 kg-cm (la sección simple) y < 1.05 veces", mrSup >= 2_018_566 * 0.9999 && mrSup < 2_018_566 * 1.05, $"MR = {mrSup:0}");
        Check("NO cumple la flexión con tensión arriba (3 300 000 > MR)", !CimRev(rt, "Flexión con tensión arriba").Cumple);
    }

    [Seccion(64, "Cimentación: zapata combinada de dos columnas (NO cumple por cortante longitudinal) y su lecho superior")]
    private static void CimZapataCombinada()
    {
        // 500 × 150 × 60, Df = 100; columnas de 40 × 40 en x = ±150 con Pu = 80 t cada una.
        var u = CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 80, 0, 0);
        var z = new ZapataCombinada
        {
            Lx = 500, Ly = 150, Espesor = 60, Desplante = 100, Concreto = CimConcreto,
            Columnas = new[]
            {
                new ColumnaDeZapataCombinada("C-1", ElementoSobreZapata.Rectangular(40, 40), -150, new[] { u }),
                new ColumnaDeZapataCombinada("C-2", ElementoSobreZapata.Rectangular(40, 40), 150, new[] { u })
            }
        };
        var armado = new ArmadoDeZapataCombinada
        {
            InferiorLongitudinal = new ParrillaDeZapata(CatalogoVarillas.Numero(6), 15),
            SuperiorLongitudinal = new ParrillaDeZapata(CatalogoVarillas.Numero(6), 15),
            InferiorTransversal = new ParrillaDeZapata(CatalogoVarillas.Numero(5), 15),
            FranjaTransversal = new ParrillaDeZapata(CatalogoVarillas.Numero(5), 15)
        };
        var r = RevisionDeZapataCombinada.Revisar(z, armado, TerrenoDeCimentacion.ConResistenciaDeDiseno(3.0));

        // ΣQFc = 160 000 + 1.3·0.0024·60·75 000 + 0.0016·40·(75 000 − 3 200) = 178 635.2 kg; q = 2.38180 kg/cm².
        Casi("ΣQFc = 178 635.2 kg", r.Presiones[0].CargaTotal, 178_635.2, 1e-6);
        CasiRel("q = 2.38180 kg/cm² ≤ 3.0", r.Presiones[0].PresionEfectiva, 2.3818027, 1e-6);
        // Reacción neta por cm: (2.38180 − 0.2512)·150 = 319.5904 kg/cm.
        // Cara exterior (80 cm de volado): M = 319.5904·80²/2 = 1 022 689 kg-cm (tensión abajo).
        CasiRel("M+ en la cara exterior = 1 022 689 kg-cm", r.MuPositivo, 1_022_689.28, 1e-6);
        // Al centro: M = 319.5904·250²/2 − 80 000·150 = −2 012 800 kg-cm (tensión arriba: lleva lecho superior).
        CasiRel("M− al centro = 2 012 800 kg-cm", r.MuNegativo, 2_012_800, 1e-5);
        // 10#6 = 28.5023 cm² en 150 cm, d = 51.5475: MR = 5 351 348 kg-cm.
        CasiRel("MR del lecho superior = 5 351 348 kg-cm", CimRev(r, "Flexión longitudinal, lecho superior").Limite, 5_351_347.98, 1e-6);
        // Cortante a d de la cara interior (x = −130 + 51.5475): V = 319.5904·171.5475 − 80 000 = −25 175.1 kg;
        // VcR = 0.75·2λsρ^(1/3)√f'c·b·d con λs = 0.80820, ρ = 0.0036862: 22 895.0 kg < Vu: NO CUMPLE.
        CasiRel("Vu longitudinal a d de la cara interior = 25 175.1 kg", CimRev(r, "Cortante longitudinal").Valor, 25_175.066, 1e-6);
        CasiRel("VcR = 22 895.0 kg", CimRev(r, "Cortante longitudinal").Limite, 22_894.963, 1e-6);
        Check("NO cumple el cortante longitudinal", !CimRev(r, "Cortante longitudinal").Cumple);
        // Punzonamiento: d = 50.674, b1 = 90.674: Vu = 80 000 − 2.13060·8 221.84 = 62 482.5 kg; vu = 3.3996 ≤ 9.6392.
        CasiRel("Vu de punzonamiento de C-1 = 62 482.5 kg", r.Punzonamientos[0].Vu, 62_482.521, 1e-6);
        CasiRel("vcR = 0.75·λs·√f'c = 9.6392 kg/cm²", r.Punzonamientos[0].Resistencia, 9.6392190, 1e-6);
        // Transversal: franja c + d = 89.80 cm; M = (80 000/150)·55²/2 = 806 666.7 kg-cm; 6#5 dan MR = 2 176 965.
        CasiRel("Mu transversal en la franja = 806 666.7 kg-cm", r.MuTransversal, 806_666.67, 1e-6);
        CasiRel("MR de la franja (6#5 en 89.8 cm) = 2 176 965 kg-cm", CimRev(r, "Flexión transversal").Limite, 2_176_964.91, 1e-6);
        Check("solo falla el cortante longitudinal", r.Fallas.All(f => f.Concepto.StartsWith("Cortante longitudinal", StringComparison.Ordinal)), string.Join("; ", r.Fallas));

        // Sin lecho superior: el concreto simple da 0.60·1.33·√250·150·55²/6 = 954 198 kg-cm < 2 012 800: NO CUMPLE.
        var sin = RevisionDeZapataCombinada.Revisar(z, armado with { SuperiorLongitudinal = null }, TerrenoDeCimentacion.ConResistenciaDeDiseno(3.0));
        CasiRel("sin lecho superior: MR del concreto simple = 954 198 kg-cm (12.5.2.1)", CimRev(sin, "Flexión longitudinal negativa sin lecho superior").Limite, 954_197.52, 1e-6);
        Check("sin lecho superior NO cumple", !CimRev(sin, "Flexión longitudinal negativa sin lecho superior").Cumple);
    }

    [Seccion(65, "Cimentación: capacidad de carga con parámetros del suelo, capacidad neta y presión admisible (NTC-Cim 3.3.3, 3.4.2.3)")]
    private static void CimTerreno()
    {
        // Cohesivo (ec. 3.4.2.3.2): cu = 0.4 kg/cm², γ = 1 600 kg/m³, Df = 100, B' = 200, L' = 300.
        // Nc = 5.14(1 + 0.25·0.5 + 0.25·0.6667) = 6.63917; pv = 0.16; zona II no colindante: FR = 0.65 →
        // r = 0.4·6.63917·0.65 + 0.16 = 1.88618; zona I: FR = 0.35 → 1.08948 kg/cm².
        var cohesivo = new ParametrosDelSuelo { Comportamiento = ComportamientoDelSuelo.Cohesivo, CohesionAparente = 0.4, PesoVolumetrico = 1600 };
        var caso = new CasoDeCapacidad(200, 300, 100, 0, false);
        var r2 = TerrenoDeCimentacion.ConParametros(cohesivo, ZonaGeotecnica.II).Resistencia(caso, false)!;
        CasiRel("Nc = 5.14(1 + 0.25Df/B + 0.25B/L) = 6.63917", r2.Nc, 6.6391667, 1e-6);
        CasiRel("r = cu·Nc·FR + pv = 1.88618 kg/cm² (zona II, FR = 0.65)", r2.R, 1.8861833, 1e-6);
        CasiRel("zona I: FR = 0.35, r = 1.08948 kg/cm²", TerrenoDeCimentacion.ConParametros(cohesivo, ZonaGeotecnica.I).Resistencia(caso, false)!.R, 1.0894833, 1e-6);

        // Friccionante (ec. 3.4.2.3.3): φ = 30°, γ = 1 800, Df = 150, cuadrada de 200 en zona I (FR = 0.35).
        // Nq = e^(π tan φ)tan²(60°) = 18.4011, por 1 + tan φ = 29.0250; Nγ = 2(18.4011 + 1)tan φ·0.6 = 13.4415;
        // r = [0.27·28.025 + 0.0018·200·13.4415/2]·0.35 + 0.27 = 3.76518 kg/cm².
        var arena = new ParametrosDelSuelo { Comportamiento = ComportamientoDelSuelo.Friccionante, AnguloDeFriccion = 30, PesoVolumetrico = 1800 };
        var rf = TerrenoDeCimentacion.ConParametros(arena, ZonaGeotecnica.I).Resistencia(new CasoDeCapacidad(200, 200, 150, 0, false), false)!;
        CasiRel("Nq con forma = 29.0250", rf.Nq, 29.025015, 1e-6);
        CasiRel("Nγ con forma = 13.4415", rf.NGamma, 13.441492, 1e-6);
        CasiRel("r = [p̄v(Nq − 1) + γBNγ/2]FR + pv = 3.76518 kg/cm²", rf.R, 3.7651779, 1e-6);

        // Capacidad neta qn = 3.0 en zona II con Df = 100: de colindancia FR = 0.35 → 1.21; si no, 0.65 → 2.11 kg/cm².
        var neta = TerrenoDeCimentacion.ConCapacidadNeta(3.0, ZonaGeotecnica.II, 1600);
        CasiRel("qn de colindancia con Df < 5 m: r = 0.35·3.0 + 0.16 = 1.21", neta.Resistencia(caso, true)!.R, 1.21, 1e-9);
        CasiRel("qn sin colindancia: r = 0.65·3.0 + 0.16 = 2.11", neta.Resistencia(caso, false)!.R, 2.11, 1e-9);

        // Presión admisible: no es un concepto de la NTC; no da r y la revisión de falla no se puede hacer.
        var adm = TerrenoDeCimentacion.ConPresionAdmisible(2.0);
        Check("con presión admisible no hay r de la NTC", adm.Resistencia(caso, false) is null && !adm.PermiteRevisarFalla);
        var rz = RevisionDeZapataAislada.Revisar(CimZapata240(), CimArmado240(), new[] { CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 150, 0, 0) }, adm,
            null, new[] { CargaEnCimentacion.EnToneladas("CM+CV", 110, 0, 0) with { FactorDePermanentes = 1.0 } });
        Check("y la zapata lo avisa", rz.Avisos.Any(a => a.Contains("presión admisible", StringComparison.Ordinal)));
        Check("la presión de servicio se compara con la admisible", CimHay(rz, "Presión de contacto de servicio"));
    }

    [Seccion(66, "Cimentación: columna girada 45° y columna circular (secciones críticas de la tabla 9.4.7.4)")]
    private static void CimColumnasGiradaYCircular()
    {
        // La zapata de 240 con P = 150 t sin momentos: q = 166 158.72/57 600 = 2.88470; neto q − 0.2832 = 2.60150 kg/cm².
        var u = CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 150, 0, 0);
        var terreno = TerrenoDeCimentacion.ConResistenciaDeDiseno(4.0);
        var armado = CimArmado240() with { Espigas = null };

        // Girada 45°: el plano tangente queda a 40·cos 45° = 28.284 cm del centro (no a 20 como la caja sin girar):
        // Mu = 2.60150·240·(120 − 28.284)²/2 = 2 625 988 kg-cm.
        var girada = RevisionDeZapataAislada.Revisar(CimZapata240() with { Columna = ElementoSobreZapata.Rectangular(40, 40, 45) }, armado, new[] { u }, terreno);
        CasiRel("girada: Mu en el plano tangente = 2 625 988 kg-cm", girada.FlexionEnX!.MuInferior, 2_625_987.89, 1e-6);
        // Punzonamiento con el contorno real girado: bo = 4(40 + d) = 363.65 y Vu = 150 000 − 2.6015·90.9125² = 128 498.4 kg.
        CasiRel("girada: bo del contorno real = 363.65 cm", girada.Punzonamiento!.Seccion.Bo, 363.65, 1e-6);
        CasiRel("girada: Vu de punzonamiento = 128 498.4 kg", girada.Punzonamiento.Vu, 128_498.387, 1e-6);

        // Circular D = 45: sección de flexión a 0.4D = 18 cm del centro: Mu = 2.6015·240·102²/2 = 3 247 921 kg-cm;
        // punzonamiento con el cuadrado de igual área (lado 39.880): bo = 4(39.880 + 50.9125) = 363.171 cm.
        var circular = RevisionDeZapataAislada.Revisar(CimZapata240() with { Columna = ElementoSobreZapata.DeDiametro(45) }, armado, new[] { u }, terreno);
        CasiRel("circular: Mu a 0.4D del centro = 3 247 921 kg-cm", circular.FlexionEnX!.MuInferior, 3_247_920.72, 1e-5);
        CasiRel("circular: bo con el cuadrado de igual área = 363.171 cm", circular.Punzonamiento!.Seccion.Bo, 363.17085, 1e-6);
    }

    [Seccion(67, "Cimentación: dimensionamiento automático de la zapata aislada (Proponer) y su renglón de la tabla")]
    private static void CimProponer()
    {
        // El caso de la prueba 61 (que con 240 × 240 × 60 no pasa por cortante): la propuesta debe cumplir todo.
        var u = CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 150, 10, 20, 2, 1);
        var datos = new DatosDeZapataAislada { Columna = ElementoSobreZapata.Rectangular(40, 40), Desplante = 120, Concreto = CimConcreto, Espigas = new EspigasDeColumna(8, CatalogoVarillas.Numero(6)) };
        var prop = DisenoDeZapataAislada.Proponer(datos, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(4.0));
        Check($"la propuesta cumple ({prop.Zapata.Lx:0} × {prop.Zapata.Ly:0} × {prop.Zapata.Espesor:0})", prop.Revision.Cumple, string.Join("; ", prop.Revision.Fallas));
        Check("con ΣQFc/A' ≤ r", prop.Revision.Presiones.All(p => p.PresionEfectiva <= 4.0));
        Igual("renglón: tipo CENTRAL", prop.Fila.Tipo, "CENTRAL");
        Check("renglón: medidas en metros", Math.Abs(prop.Fila.AnchoM - (prop.Zapata.Lx / 100)) < 1e-9 && Math.Abs(prop.Fila.EspesorM - (prop.Zapata.Espesor / 100)) < 1e-9);

        // Un volado menor (5 cm por lado) ya no cumple: la propuesta es la más chica en pasos de 5 cm, o el terreno o el concreto fallan.
        var chica = prop.Zapata with { Lx = prop.Zapata.Lx - 10, Ly = prop.Zapata.Ly - 10 };
        var rc = RevisionDeZapataAislada.Revisar(chica, prop.Armado, new[] { u }, TerrenoDeCimentacion.ConResistenciaDeDiseno(4.0));
        Check("10 cm menos por lado ya no cumple (la propuesta es mínima)", !rc.Cumple);

        // De lindero con una carga grande: la propuesta no se resuelve sola y sugiere la trabe de liga o la combinada.
        var lindero = DisenoDeZapataAislada.Proponer(datos with { LinderoX = 1 }, new[] { CargaEnCimentacion.EnToneladas("1.3CM+1.5CV", 150, 0, 0) },
            TerrenoDeCimentacion.ConResistenciaDeDiseno(1.5), new CriteriosDeZapata { ElementoAislado = true });
        Igual("lindero: tipo LINDERO", lindero.Fila.Tipo, "LINDERO");
        Check("lindero: si no cumple, lo dice y sugiere la trabe de liga", lindero.Revision.Cumple || lindero.Pasos.Any(s => s.Contains("trabe de liga", StringComparison.OrdinalIgnoreCase)),
            string.Join(" | ", lindero.Pasos));
    }
}

/// <summary>Atajos de geometría para las pruebas.</summary>
internal static class PoligonosAux
{
    public static List<PuntoEnPlanta> Rect(double x0, double y0, double x1, double y1) => new()
    {
        new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)
    };
}
