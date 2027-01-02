using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Vigas;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  VIGAS DE CONCRETO (NTC-Concreto 2023, 5.2, 5.5, 5.8, 6.3, 7.3, 8.3, 13.4 a 13.6 y 14)
//
//  Cada número esperado está hecho a mano con la ecuación que se cita. Datos comunes:
//    f'c = 250 kg/cm², f''c = 0.85·250 = 212.5, β1 = 0.85, fy = 4 200, Es = 2×10⁶ (0.003Es = 6 000),
//    √250 = 15.8114; recubrimiento libre 4 cm al estribo #3 (db = 0.9525 cm): las varillas se
//    apoyan a 4.9525 cm de la cara.
//    Varillas: #3 db 0.9525, A 0.71256; #4 db 1.27, A 1.26677; #5 db 1.5875, A 1.97933;
//              #6 db 1.905, A 2.85023; #8 db 2.54, A 5.06707.
//
//  Para la compresión con acero de compresión se resuelve el equilibrio a mano:
//    f''c·β1·b·c + As'·(6 000(c − d')/c − f''c·[si a > d']) = As·fy, que es una cuadrática en c.
// ============================================================================

internal static partial class Programa
{
    private static readonly VarillaCorrugada VigasN3 = CatalogoVarillas.Numero(3);
    private static readonly VarillaCorrugada VigasN4 = CatalogoVarillas.Numero(4);
    private static readonly VarillaCorrugada VigasN5 = CatalogoVarillas.Numero(5);
    private static readonly VarillaCorrugada VigasN6 = CatalogoVarillas.Numero(6);
    private static readonly VarillaCorrugada VigasN8 = CatalogoVarillas.Numero(8);

    private static VigaDeConcreto VigasRectangular(double b, double h, Ductilidad d, double fc = 250) =>
        new(SeccionDeViga.Rectangular(b, h), new MaterialConcreto(fc), new MaterialAcero(), d);

    private static Revision VigasRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"no hay revisión «{concepto}»");

    private static bool VigasHayRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.Any(x => x.Concepto.Contains(concepto, StringComparison.Ordinal));

    [Seccion(20, "Vigas: sección 30×60 de ductilidad alta (5.2, 6.3.3.3, 6.3.5, 8.2.4, 8.3.3.1)")]
    private static void VigasSeccionAlta()
    {
        // 30×60, f'c = 250, ductilidad alta. Paño con 4#6 arriba (11.4009 cm²) y 3#6 abajo (8.5507).
        // Centro de las varillas a 4.9525 + 1.905/2 = 5.905 cm de cada cara: d = 60 − 5.905 = 54.095.
        var viga = VigasRectangular(30, 60, Ductilidad.Alta);
        var armado = ArmadoDeSeccion.Simple(4, VigasN6, 3, VigasN6);
        var r = SeccionesDeVigas.Revisar(viga, armado, 1_000_000, 2_000_000, "Paño");

        Casi("d = 60 − (4 + 0.9525 + 1.905/2) = 54.095 cm", r.PeralteNegativo, 54.095, 1e-9);

        // MR negativo: 4#6 a tensión, 3#6 a compresión con d' = 5.905. Suponiendo a > d':
        // 5 418.75c² + [8.5507(6 000 − 212.5) − 11.4009·4 200]c − 8.5507·6 000·5.905 = 0
        // 5 418.75c² + 1 603.25c − 302 950.9 = 0 → c = 7.3307 cm, a = 6.2311 > 5.905 (sí está dentro);
        // f's = 6 000(7.3307 − 5.905)/7.3307 = 1 166.9 < fy. Cc = 212.5·30·6.2311 = 39 723.2,
        // Cs = 8.5507(1 166.9 − 212.5) = 8 160.7; Mn = 39 723.2(54.095 − 3.1155) + 8 160.7(54.095 − 5.905)
        // = 2 418 329 kg-cm; εt = 0.003(54.095 − 7.3307)/7.3307 = 0.0191 ≥ 0.005 → FR = 0.9, MR = 2 176 496.
        CasiRel("c del MR negativo por compatibilidad (3.6)", r.Negativo.C, 7.330686, 1e-5);
        CasiRel("MR negativo = 0.9·2 418 329 = 2 176 496 kg-cm (5.2.2)", r.MRNegativo, 2_176_496.2, 1e-6);
        Casi("controlada por tensión: FR = 0.9 (tabla 3.8.2.2)", r.Negativo.FR, 0.9, 1e-12);

        // MR positivo: 3#6 a tensión, 4#6 a compresión. Con a > d' sale a < d', así que el acero de
        // arriba queda fuera del bloque: 5 418.75c² + (11.4009·6 000 − 8.5507·4 200)c − 11.4009·6 000·5.905 = 0
        // → 5 418.75c² + 32 492.6c − 403 934.5 = 0 → c = 6.1415, a = 5.2202 < 5.905 ✓, f's = 231.0;
        // Mn = 212.5·30·5.2202(54.095 − 2.6101) + 11.4009·231.0·48.19 = 1 840 293 → MR = 1 656 263.
        CasiRel("MR positivo = 0.9·1 840 293 = 1 656 263 kg-cm", r.MRPositivo, 1_656_263.5, 1e-6);

        // Mpr con 1.25fy = 5 250 y FR = 1 (8.2.4): negativo 5 418.75c² − 10 367.7c − 302 950.9 = 0
        // → c = 8.4948, a = 7.2205, f's = 1 829.2, Mn = 2 990 032; positivo 5 418.75c² + 23 514.4c
        // − 403 934.5 = 0 → c = 6.7326, a = 5.7227 < d', f's = 737.6, Mn = 2 274 342.
        CasiRel("Mpr negativo con 1.25fy y FR = 1 (8.2.4)", viga.MomentoProbable(armado, Lecho.Superior), 2_990_032.4, 1e-6);
        CasiRel("Mpr positivo con 1.25fy y FR = 1 (8.2.4)", viga.MomentoProbable(armado, Lecho.Inferior), 2_274_342.0, 1e-6);

        // As,mín = máx(0.8√250/4 200 = 0.003012, 14/4 200 = 0.003333)·30·54.095 = 5.4095 cm² (6.3.5.1.2).
        Casi("As,mín = 14/fy·b·d = 5.4095 cm² (6.3.5.1.2)", r.AsMinimoSuperior, 5.4095, 1e-9);
        // Alta: cuantía máxima 0.025 (8.3.3.1) → 0.025·30·54.095 = 40.571 cm².
        Casi("As máximo en alta = 0.025·b·d = 40.571 cm² (8.3.3.1)", r.AsMaximoSuperior, 40.571250, 1e-6);
        CasiRel("ρ = 11.4009/(30·54.095) = 0.007025", VigasRev(r, "cuantía de tensión, lecho superior").Valor, 0.0070253, 1e-4);

        // Separación por agrietamiento con fs = 2/3fy = 2 800: 38 − 2.5·4.9525 = 25.619 cm (13.6.2);
        // 4#6 repartidas: (30 − 2·4.9525 − 1.905)/3 = 6.063 cm.
        Casi("s máx = 38(2 800/2 800) − 2.5cc = 25.619 cm (13.6.2)", r.SeparacionMaximaPorAgrietamiento, 25.61875, 1e-9);
        Casi("separación de las 4#6 = 18.19/3 = 6.063 cm", VigasRev(r, "separación de varillas a tensión, lecho superior").Valor, 6.063333, 1e-5);
        // 14.2.1: 4·1.905 + 3·3.0 = 16.62 ≤ 30 − 2·4.9525 = 20.095.
        Casi("ancho que ocupan 4#6 = 16.62 cm (14.2.1)", VigasRev(r, "ancho que ocupan las varillas, lecho superior").Valor, 16.62, 1e-9);
        Check("la sección cumple todo", r.Cumple, string.Join("; ", r.Fallas));
        Check("en alta se revisa el mínimo de los dos lechos (8.3.3.1)", VigasHayRev(r, "acero mínimo, lecho inferior") && VigasHayRev(r, "acero mínimo, lecho superior"));
        Igual("la cita lleva el formato de la guía", VigasRev(r, "acero mínimo, lecho superior").Clausula, "NTC-Concreto 2023, 8.3.3.1 y 6.3.5.1.2");
    }

    [Seccion(21, "Vigas: secciones que no cumplen y la regla de 4/3 (6.3.3.3.1, 6.3.5, 8.3.3.1)")]
    private static void VigasSeccionesQueNoCumplen()
    {
        // 25×40 de ductilidad baja con 3#8 abajo (15.2012 cm²) y 2#3 arriba (1.4251, d' = 4.9525 + 0.476 = 5.4288).
        // d = 40 − (4.9525 + 1.27) = 33.7775. Equilibrio: 4 515.6c² + [1.4251(6 000 − 212.5) − 15.2012·4 200]c
        // − 1.4251·6 000·5.4288 = 0 → 4 515.6c² − 55 597.3c − 46 419.6 = 0 → c = 13.097 (a = 11.13 > d' ✓,
        // f's = 3 513 < fy ✓); εt = 0.003(33.7775 − 13.097)/13.097 = 0.004737 < 0.005: no está controlada por tensión.
        var baja = VigasRectangular(25, 40, Ductilidad.Baja);
        var a1 = new ArmadoDeSeccion(LechoDeBarras.De(2, VigasN3), LechoDeBarras.De(3, VigasN8));
        var r1 = SeccionesDeVigas.Revisar(baja, a1, 1_500_000, 0, "Sobrerreforzada");
        CasiRel("εt = 0.004737", r1.Positivo.Et, 0.0047370, 1e-4);
        Check("no cumple 6.3.3.3.1 (εt < 0.005)", !VigasRev(r1, "deformación neta de tensión").Cumple);
        // FR en transición: 0.65 + 0.25(0.004737 − 0.002)/0.003 = 0.8781.
        CasiRel("FR = 0.65 + 0.25(εt − εty)/0.003 = 0.8781", r1.Positivo.FR, 0.878085, 1e-5);
        // As,b con el acero de compresión (5.2.1.2): cb = 0.003/(0.003 + 0.0021)·33.7775 = 19.869, ab = 16.889;
        // Cc = 212.5·25·16.889 = 89 721.5; ε's = 0.003(19.869 − 5.4288)/19.869 = 0.00218 → fluye, dentro del bloque:
        // Cs = 1.4251(4 200 − 212.5) = 5 682.6 → As,b = (89 721.5 + 5 682.6)/4 200 = 22.715 cm².
        CasiRel("As balanceada con el acero de compresión = 22.715 cm² (5.2.1.2)", ReglasDeVigas.AreaBalanceada(baja, a1, Lecho.Inferior), 22.71527, 1e-5);
        // 0.9·22.715 = 20.444 ≥ 15.20: el 90 % no gobierna; gobierna εt (lo que dice la nota del módulo).
        Check("el 90 % del balanceado sí cumple (6.3.5.2.1)", VigasRev(r1, "acero máximo, lecho inferior").Cumple);
        Casi("límite del 90 %: 20.444 cm²", VigasRev(r1, "acero máximo, lecho inferior").Limite, 20.443742, 1e-4);
        Check("la sección no cumple", !r1.Cumple);

        // Alta, 30×50 con 4#8 + 3#8 en segunda capa: capa 2 a 4.9525 + 2.54 + 2.54 + 1.27 = 11.3025 cm;
        // centroide (4·6.2225 + 3·11.3025)/7 = 8.3996 → d = 41.6004; ρ = 35.4695/(30·41.6004) = 0.02842 > 0.025.
        var alta = VigasRectangular(30, 50, Ductilidad.Alta);
        var a2 = new ArmadoDeSeccion(LechoDeBarras.De(2, VigasN8), LechoDeBarras.De(4, VigasN8).MasEnCapa2(3, VigasN8));
        var r2 = SeccionesDeVigas.Revisar(alta, a2, 2_000_000, 0, "Mucho acero");
        CasiRel("ρ = 0.02842 (8.3.3.1)", VigasRev(r2, "cuantía de tensión, lecho inferior").Valor, 0.0284208, 1e-4);
        Check("pasa de 0.025: no cumple 8.3.3.1", !VigasRev(r2, "cuantía de tensión, lecho inferior").Cumple);

        // Mínimo en alta en los dos lechos aunque no haya demanda: 2#4 abajo = 2.5335 < 14/4 200·30·54.4125 = 5.4413.
        var a3 = new ArmadoDeSeccion(LechoDeBarras.De(4, VigasN6), LechoDeBarras.De(2, VigasN4));
        var r3 = SeccionesDeVigas.Revisar(VigasRectangular(30, 60, Ductilidad.Alta), a3, 0, 1_500_000, "Poco abajo");
        Casi("As,mín abajo con d = 54.4125 = 5.4413 cm²", VigasRev(r3, "acero mínimo, lecho inferior").Limite, 5.441250, 1e-6);
        Check("en alta 2#4 abajo no cumple el mínimo (8.3.3.1)", !VigasRev(r3, "acero mínimo, lecho inferior").Cumple);
        // El mismo armado en baja, sin momento positivo: 6.3.5.1.1 solo pide el mínimo donde hay tensión.
        var r3b = SeccionesDeVigas.Revisar(VigasRectangular(30, 60, Ductilidad.Baja), a3, 0, 1_500_000, "Poco abajo");
        Check("en baja sin M⁺ no se pide el mínimo abajo", !VigasHayRev(r3b, "acero mínimo, lecho inferior") && r3b.Cumple);

        // 4/3 (6.3.5.1.3), solo en baja: 30×60 con 2#5 abajo (3.9587), d = 60 − 5.7463 = 54.2538, Mu⁺ = 500 000.
        // As,mín = 14/4 200·30·54.2538 = 5.4254 > 3.9587 → no cumple. As requerido: q = 1 − √(1 − 2·500 000/
        // (0.9·30·54.2538²·212.5)) = 1 − √(1 − 0.059213) = 0.030058 → As = 0.030058·30·54.2538·212.5/4 200
        // = 2.4753 cm²; 4/3·2.4753 = 3.3004 ≤ 3.9587 → con la regla cumple.
        var a4 = new ArmadoDeSeccion(LechoDeBarras.De(2, VigasN4), LechoDeBarras.De(2, VigasN5));
        var sinRegla = SeccionesDeVigas.Revisar(VigasRectangular(30, 60, Ductilidad.Baja), a4, 500_000, 0, "4/3");
        var conRegla = SeccionesDeVigas.Revisar(VigasRectangular(30, 60, Ductilidad.Baja), a4, 500_000, 0, "4/3", cuatroTercios: true);
        var media = SeccionesDeVigas.Revisar(VigasRectangular(30, 60, Ductilidad.Media), a4, 500_000, 0, "4/3", cuatroTercios: true);
        Check("sin 4/3, 2#5 no llega al mínimo", !VigasRev(sinRegla, "acero mínimo, lecho inferior").Cumple);
        CasiRel("con 4/3 el mínimo es 4/3·2.4753 = 3.3004 cm² (6.3.5.1.3)", VigasRev(conRegla, "acero mínimo, lecho inferior").Limite, 3.300379, 1e-4);
        Check("con 4/3 cumple en baja", VigasRev(conRegla, "acero mínimo, lecho inferior").Cumple);
        Check("en media la regla de 4/3 no se aplica aunque se pida", !VigasRev(media, "acero mínimo, lecho inferior").Cumple);

        // Agrietamiento: 60 de ancho con 2#6: s = 60 − 2·4.9525 − 1.905 = 48.19 > 25.62 (13.6.2).
        var ancha = SeccionesDeVigas.Revisar(VigasRectangular(60, 60, Ductilidad.Baja), ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6), 600_000, 0, "Ancha");
        Casi("separación de 2#6 en 60 cm = 48.19 cm", VigasRev(ancha, "separación de varillas a tensión").Valor, 48.19, 1e-9);
        Check("no cumple 6.3.7.2.2 / 13.6.2", !VigasRev(ancha, "separación de varillas a tensión").Cumple);
    }

    [Seccion(22, "Vigas: geometría y requisitos de marco dúctil con resistencias (7.3.2, 7.3.4.1, 8.3.2, 8.3.3)")]
    private static void VigasMarcoDuctil()
    {
        // Tramo de 30×60 en alta, Ln = 5 m: paños con 4#6 arriba y 3#6 abajo; centro y corridas 2#6 / 3#6.
        // Paños (sección 20): MR⁻ = 2 176 496, MR⁺ = 1 656 263 ≥ 2 176 496/2 = 1 088 248 (8.3.3.2).
        // Solo corridas, MR⁻ (2#6 arriba, 3#6 abajo): 5 418.75c² + 27 362.2c − 302 950.9 = 0 → c = 5.367
        // (el acero de abajo queda en tensión ligera, f's = −601), Mn = 1 259 158 → MR = 1 133 242;
        // MR⁺ (3#6, con 2#6 arriba): 5 418.75c² − 1 710.1c − 201 967.3 = 0 → c = 6.265, Mn = 1 840 716 → MR = 1 656 644.
        // 1/4 del mayor de los paños: 0.25·2 176 496 = 544 124: los dos cumplen.
        var viga = VigasRectangular(30, 60, Ductilidad.Alta);
        var pano = ArmadoDeSeccion.Simple(4, VigasN6, 3, VigasN6);
        var corridas = ArmadoDeSeccion.Simple(2, VigasN6, 3, VigasN6);
        var t = new TramoParaRevisar(viga, 500,
            new SeccionDeTramo("Paño izquierdo", pano, 900_000, 2_000_000),
            new SeccionDeTramo("Centro", corridas, 1_000_000, 0),
            new SeccionDeTramo("Paño derecho", pano, 900_000, 2_000_000),
            corridas, AnchoDeColumna: 40, Excentricidad: 2);
        var r = TramosDeVigas.Revisar(t);
        CasiRel("mayor MR de los paños = 2 176 496", r.MRMaximoEnPanos, 2_176_496.2, 1e-6);
        CasiRel("límite de 1/2 del MR⁻ en el paño = 1 088 248 (8.3.3.2)", VigasRev(r, "Paño izquierdo: MR positivo contra la mitad").Limite, 1_088_248.1, 1e-6);
        CasiRel("límite de 1/4 = 544 124 (8.3.3.2)", VigasRev(r, "Sección con solo las corridas: MR negativo contra un cuarto").Limite, 544_124.06, 1e-6);
        CasiRel("MR⁻ con solo corridas = 1 133 242", VigasRev(r, "Sección con solo las corridas: MR negativo contra un cuarto").Valor, 1_133_242.2, 1e-6);
        CasiRel("MR⁺ con solo corridas = 1 656 644", VigasRev(r, "Sección con solo las corridas: MR positivo contra un cuarto").Valor, 1_656_644.1, 1e-6);
        // Geometría de alta: bw = 30 ≥ máx(0.3·60, 25) = 25; Ln = 500 ≥ 4h = 240; bw ≤ 40; e = 2 ≤ 40/10 = 4.
        Casi("bw mínimo en alta = máx(0.3h, 25) = 25 cm (8.3.2.3)", VigasRev(r, "Ancho de la viga").Limite, 25, 1e-12);
        Casi("excentricidad máxima = bc/10 = 4 cm (8.3.2.4)", VigasRev(r, "Excentricidad").Limite, 4, 1e-12);
        Check("el tramo cumple", r.Cumple, string.Join("; ", r.Fallas));

        // El error del programa original (problema 3): Mu⁻ = 20 t-m y un paño con 3#8 arriba, 2#6 abajo.
        // MR⁻ (3#8, d = 53.7775; 2#6 abajo a 5.905): 5 418.75c² − 30 853.7c − 201 967.3 = 0 → c = 9.583, a = 8.146,
        // f's = 2 302.9, Mn = 3 151 568 → MR⁻ = 2 836 411. MR⁺ (2#6, con 3#8 a 6.2225 fuera del bloque):
        // 5 418.75c² + 67 265.4c − 567 537.7 = 0 → c = 5.762, Mn = 1 263 987 → MR⁺ = 1 137 588.
        // Con la demanda pediría 0.5·20 = 10 t-m y pasaría; con la resistencia pide 2 836 411/2 = 1 418 206: no cumple.
        var paño2 = new ArmadoDeSeccion(LechoDeBarras.De(3, VigasN8), LechoDeBarras.De(2, VigasN6));
        var t2 = t with
        {
            PanoIzquierdo = new SeccionDeTramo("Paño izquierdo", paño2, 0, 2_000_000),
            PanoDerecho = new SeccionDeTramo("Paño derecho", paño2, 0, 2_000_000),
            Corridos = ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6),
            Centro = new SeccionDeTramo("Centro", ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6), 800_000, 0)
        };
        var r2 = TramosDeVigas.Revisar(t2);
        var mitad = VigasRev(r2, "Paño izquierdo: MR positivo contra la mitad");
        CasiRel("MR⁺ del paño = 1 137 588", mitad.Valor, 1_137_588.0, 1e-6);
        CasiRel("se compara con MR⁻/2 = 1 418 206, no con Mu⁻/2 = 1 000 000", mitad.Limite, 1_418_205.5, 1e-6);
        Check("no cumple aunque cumpliría contra la demanda", !mitad.Cumple && mitad.Valor > 1_000_000);
        // En media el requisito es el mismo (7.3.4.1.2, que contiene el 1/3 de 7.3.3.1); en baja no existe.
        var r2m = TramosDeVigas.Revisar(t2 with { Viga = VigasRectangular(30, 60, Ductilidad.Media) });
        Check("en media tampoco cumple (7.3.4.1.2)", !VigasRev(r2m, "Paño izquierdo: MR positivo contra la mitad").Cumple
                                                      && VigasRev(r2m, "Paño izquierdo: MR positivo contra la mitad").Clausula.Contains("7.3.4.1.2"));
        var r2b = TramosDeVigas.Revisar(t2 with { Viga = VigasRectangular(30, 60, Ductilidad.Baja) });
        Check("en baja no se pide", !VigasHayRev(r2b, "MR positivo contra la mitad"));

        // Geometría que no cumple. Alta con bw = 20: menor que 25 (8.3.2.3); Ln = 1.80 < 4·50 = 2 m (8.3.2.1).
        var angosta = TramosDeVigas.Revisar(new TramoParaRevisar(VigasRectangular(20, 50, Ductilidad.Alta), 180,
            new SeccionDeTramo("Paño izquierdo", ArmadoDeSeccion.Simple(2, VigasN5, 2, VigasN5), 300_000, 400_000),
            new SeccionDeTramo("Centro", ArmadoDeSeccion.Simple(2, VigasN5, 2, VigasN5), 200_000, 0),
            new SeccionDeTramo("Paño derecho", ArmadoDeSeccion.Simple(2, VigasN5, 2, VigasN5), 300_000, 400_000),
            ArmadoDeSeccion.Simple(2, VigasN5, 2, VigasN5)));
        Check("bw = 20 < 25 no cumple 8.3.2.3", !VigasRev(angosta, "Ancho de la viga").Cumple);
        Check("Ln = 180 < 4h = 200 no cumple 8.3.2.1", !VigasRev(angosta, "Claro libre").Cumple && VigasRev(angosta, "Claro libre").Limite == 200);
        // Media con h/bw = 110/25 = 4.4 > 4 (7.3.2.1.b).
        var alta = TramosDeVigas.Revisar(new TramoParaRevisar(VigasRectangular(25, 110, Ductilidad.Media), 800,
            new SeccionDeTramo("Paño izquierdo", ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6), 0, 0),
            new SeccionDeTramo("Centro", ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6), 0, 0),
            new SeccionDeTramo("Paño derecho", ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6), 0, 0),
            ArmadoDeSeccion.Simple(2, VigasN6, 2, VigasN6)));
        Casi("h/bw = 4.4", VigasRev(alta, "Relación peralte").Valor, 4.4, 1e-12);
        Check("h/bw > 4 no cumple en media (7.3.2.1.b)", !VigasRev(alta, "Relación peralte").Cumple);
        // Corridas que no llegan al #4 (8.3.3.1): 2#3 corridas arriba en alta.
        var r4 = TramosDeVigas.Revisar(t with { Corridos = ArmadoDeSeccion.Simple(2, VigasN3, 3, VigasN6) });
        Check("corridas del #3 no cumplen 8.3.3.1", !VigasRev(r4, "Diámetro de las barras corridas superiores").Cumple);
    }

    [Seccion(23, "Vigas: cortante por capacidad y estribos (5.5, 6.3.7.6, 8.3.4, 8.3.5)")]
    private static void VigasCortante()
    {
        // Tramo de 30×60 en alta, Ln = 500, paños con 4#6 arriba y 3#6 abajo. wu = 30 kg/cm → Vg = 30·500/2 = 7 500 kg.
        // Envolvente del análisis: 16 000 kg en los paños, 6 000 al centro (lineal).
        // Mpr⁻ = 2 990 032 y Mpr⁺ = 2 274 342 (sección 20): (Mpr⁻ + Mpr⁺)/Ln = 5 264 374/500 = 10 528.7 kg.
        // Ve = 7 500 + 10 528.7 = 18 028.7 kg en cada paño (8.3.5.1). Cortante del sismo 10 528.7 ≥ Ve/2 = 9 014.4 y
        // Pu = 0 < Ag·f'c/20 → Vc = 0 en la zona confinada (8.3.5.2).
        var viga = VigasRectangular(30, 60, Ductilidad.Alta);
        var pano = ArmadoDeSeccion.Simple(4, VigasN6, 3, VigasN6);
        var env = new[] { new CortanteEnEstacion(0, 16_000), new CortanteEnEstacion(250, 6_000), new CortanteEnEstacion(500, 16_000) };
        var r = CortanteDeVigas.Disenar(new TramoACortante(viga, 500, pano, pano, env,
            CortanteDeVigas.CortanteIsostaticoUniforme(30, 500), CortanteDeVigas.CortanteIsostaticoUniforme(30, 500)));

        CasiRel("cortante del sismo (Mpr⁻ + Mpr⁺)/Ln = 10 528.7 kg", r.CortanteSismicoIzquierdo, 10_528.749, 1e-6);
        CasiRel("Ve = Vg + (Mpr⁻ + Mpr⁺)/Ln = 18 028.7 kg (8.3.5.1)", r.VeIzquierdo, 18_028.749, 1e-6);
        Check("Vc = 0 en las dos zonas confinadas (8.3.5.2)", r.VcNulaIzquierda && r.VcNulaDerecha && r.VcIzquierdo == 0);
        // Fuera de la zona: Vc = 0.5√250·30·54.095 = 12 829.8 kg (la ec. b da 2·0.005269^(1/3)·√250·bd = 8 930, menor).
        CasiRel("Vc al centro = 0.5√f'c·bw·d = 12 829.8 kg (5.5.3.1.1.a)", r.VcCentro, 12_829.756, 1e-6);

        // Ramas: las 4#6 de arriba van a 6.063 cm (4.16 cm libres ≤ 15) y en alta se soporta la de esquina y una sí y
        // otra no (14.7.3.4, 8.3.4.2): varillas 1, 3 y 4 → 3 ramas.
        Igual("tres ramas por las 4#6 (14.7.3.4)", r.Ramas, 3);
        Igual("estribo #3", r.Estribo.Nombre, "#3");
        // Zona confinada: el menor de d/4 = 13.52, 15 y 6db = 6·1.905 = 11.43 (8.3.4.3); por resistencia, con Vc = 0,
        // s = 0.75·3·0.71256·4 200·54.095/18 028.7 = 20.2 cm. Manda 11.43 → a 2.5 cm: 10 cm.
        Casi("So = 10 cm (6db = 11.43 redondeado a 2.5)", r.SeparacionIzquierda, 10, 1e-12);
        // Centro: en x = 2h = 120, Ve = 7 500 − 15 000·120/500 + 10 528.7 = 14 428.7 > Vu = 11 200;
        // s = 0.75·2.1377·4 200·54.095/(14 428.7 − 0.75·12 829.8) = 75.8; manda d/2 = 27.05 (8.3.4.5) → 25 cm.
        CasiRel("cortante de diseño al borde de la zona confinada = 14 428.7 kg", r.CortanteCentro, 14_428.749, 1e-6);
        Casi("S = 25 cm (d/2 = 27.05)", r.SeparacionCentro, 25, 1e-12);
        Igual("formato de CadLink", r.FormatoCadLink, "10-25-10");
        Casi("zona confinada de 2h = 120 cm (8.3.4.1.a)", r.LongitudConfinada, 120, 1e-12);
        // 1 a 5 cm y ⌈(120 − 5)/10⌉ = 12 más: 13 estribos en cada extremo.
        Igual("13 estribos en la zona confinada", r.EstribosIzquierda, 13);
        // Límite de la sección: 0.75(12 829.8 + 2.2·15.8114·1 622.85) = 51 960.5 kg (5.5.2.2).
        CasiRel("límite de la sección (5.5.2.2)", VigasRev(r, "Extremo izquierdo: dimensiones").Limite, 51_960.51, 1e-6);
        // VR en la zona confinada = 0.75(0 + 2.1377·4 200·54.095/10) = 36 425.8 kg.
        CasiRel("VR en la zona confinada = 36 425.8 kg", VigasRev(r, "Extremo izquierdo: fuerza cortante").Limite, 36_425.77, 1e-6);
        Check("Ln/4 = 125 ≥ 120: el alzado de CadLink cubre la zona", r.CubreAlzadoCadLink);
        Check("cumple todo", r.Cumple, string.Join("; ", r.Fallas));

        // Los mismos paños con estribos dados «15-30-15» de 2 ramas #3 (zona de Ln/4 = 125, como dibuja CadLink):
        // 15 > 11.43 (8.3.4.3), 30 > 27.05 (8.3.4.5), 2 < 3 ramas, y VR = 0.75·1.42511·4 200·54.095/15 = 0.75·21 585.6 = 16 189.2 < 18 028.7.
        var dados = CortanteDeVigas.Disenar(new TramoACortante(viga, 500, pano, pano, env, 7_500, 7_500,
            Dados: new EstribosDados(VigasN3, 2, 15, 30, 15)));
        Check("15 cm no cumple 8.3.4.3", !VigasRev(dados, "Extremo izquierdo: separación de estribos").Cumple);
        Check("30 cm no cumple 8.3.4.5", !VigasRev(dados, "Centro del claro: separación de estribos").Cumple);
        CasiRel("VR con #3 @ 15 de dos ramas y Vc = 0 = 16 189.2 kg", VigasRev(dados, "Extremo izquierdo: fuerza cortante").Limite, 16_189.23, 1e-6);
        Check("no resiste Ve", !VigasRev(dados, "Extremo izquierdo: fuerza cortante").Cumple);
        Check("le faltan ramas", !VigasRev(dados, "Ramas del estribo").Cumple);

        // Ductilidad baja: sin Ve ni zona confinada; zonas de Ln/4 como CadLink. Vu = 16 000 en el paño:
        // s = 0.75·1.4251·4 200·54.095/(16 000 − 9 622.3) = 38.1; manda d/2 = 27.05 → 25. Centro en x = 125:
        // Vu = 16 000 − 40·125 = 11 000 → s = 242 835/(11 000 − 9 622.3) = 176 → 25. «25-25-25».
        var baja = CortanteDeVigas.Disenar(new TramoACortante(VigasRectangular(30, 60, Ductilidad.Baja), 500, pano, pano, env));
        Igual("baja: «25-25-25»", baja.FormatoCadLink, "25-25-25");
        Casi("baja: Ve = 0", baja.VeIzquierdo, 0, 1e-12);
        Casi("baja: la zona extrema es Ln/4 = 125 cm", baja.LongitudIzquierda, 125, 1e-12);

        // Media con bw = 45 > 40: cuatro ramas en la zona confinada (7.3.5.2.1.e).
        var ancha = new VigaDeConcreto(SeccionDeViga.Rectangular(45, 60), new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Media);
        var rm = CortanteDeVigas.Disenar(new TramoACortante(ancha, 500, pano, pano, env, 7_500, 7_500));
        Igual("media con bw = 45: cuatro ramas (7.3.5.2.1.e)", rm.Ramas, 4);
    }

    [Seccion(24, "Vigas: torsión (5.8, 6.3.5.5, 6.3.7.6.3)")]
    private static void VigasTorsion()
    {
        // 30×60: Acp = 1 800, pcp = 180, Acp²/pcp = 18 000 cm³. Tcr = √250·18 000 = 284 605 kg-cm (tabla 5.8.2.3.1);
        // Tch = 0.27·284 605 = 76 843 (tabla 5.8.2.5.1.a); FR·Tch = 0.75·76 843 = 57 632.5.
        // Núcleo al eje del estribo: x0 = 30 − 2(4 + 0.476) = 21.0475, y0 = 51.0475; Aoh = 1 074.42, ph = 144.19, Ao = 913.26.
        var viga = VigasRectangular(30, 60, Ductilidad.Baja);
        var d = 54.095;
        var vc = 0.5 * Math.Sqrt(250) * 30 * d;
        var p = TorsionDeVigas.Propiedades(viga);
        CasiRel("Aoh = 21.0475·51.0475 = 1 074.42 cm²", p.Aoh, 1_074.4223, 1e-6);
        CasiRel("ph = 2(21.0475 + 51.0475) = 144.19 cm", p.Ph, 144.19, 1e-9);
        CasiRel("Tcr = λ√f'c·Acp²/pcp = 284 605 kg-cm", TorsionDeVigas.MomentoDeAgrietamiento(viga), 284_604.99, 1e-6);
        CasiRel("Tch = 0.27√f'c·Acp²/pcp = 76 843 kg-cm", TorsionDeVigas.Umbral(viga), 76_843.35, 1e-6);

        var chica = TorsionDeVigas.Revisar(viga, 50_000, 15_000, d, vc);
        Check("Tu = 50 000 < FR·Tch = 57 632: se desprecia (5.8.2.5.1)", chica.Despreciable && chica.AtSobreS == 0 && chica.Revisiones.Count == 0);

        // Equilibrio, Tu = 300 000 con Vu = 15 000: √[(15 000/1 622.85)² + (300 000·144.19/(1.7·1 074.42²))²] = 23.90
        // ≤ 0.75(12 829.8/1 622.85 + 2·15.811) = 29.65 kg/cm² (5.8.3.1.2.a).
        // At/s = 300 000/(0.75·2·913.26·4 200) = 0.052142 cm²/cm; Al = 0.052142·144.19 = 7.5183 cm².
        // Al,mín = el menor de 1.33√250·1 800/4 200 − 7.5183 = 9.0125 − 7.5183 = 1.4942 y 9.0125 − 1.75·30/4 200·144.19 = 7.2101 → 1.4942.
        var eq = TorsionDeVigas.Revisar(viga, 300_000, 15_000, d, vc, TipoDeTorsion.Equilibrio);
        CasiRel("esfuerzo combinado = 23.90 kg/cm²", VigasRev(eq, "dimensiones de la sección").Valor, 23.901826, 1e-5);
        CasiRel("límite FR(Vc/bwd + 2√f'c) = 29.65 kg/cm²", VigasRev(eq, "dimensiones de la sección").Limite, 29.646353, 1e-6);
        CasiRel("At/s = Tu/(FR·2·Ao·fyt) = 0.052142 cm²/cm (5.8.3.2.2)", eq.AtSobreS, 0.05214189, 1e-6);
        CasiRel("Al = (At/s)·ph = 7.5183 cm² (5.8.3.2.3)", eq.AlCalculado, 7.518339, 1e-6);
        CasiRel("Al,mín = 1.4942 cm² (6.3.5.5.3)", eq.AlMinimo, 1.494152, 1e-4);
        // Con acero Grado 56 nada cambia: para torsión fy y fyt no pasan de 4 200 kg/cm² (tabla 2.4.2.2.4.a). Sin el
        // tope saldría Al = 7.5183·4 200/5 600 = 5.64 cm².
        var g56 = TorsionDeVigas.Revisar(new VigaDeConcreto(SeccionDeViga.Rectangular(30, 60), new MaterialConcreto(250), new MaterialAcero(5600),
            Ductilidad.Baja), 300_000, 15_000, d, vc, TipoDeTorsion.Equilibrio);
        CasiRel("Grado 56: At/s con fyt = 4 200 (tabla 2.4.2.2.4.a)", g56.AtSobreS, 0.05214189, 1e-6);
        CasiRel("Grado 56: Al con fy = 4 200, no 5.64 cm²", g56.AlCalculado, 7.518339, 1e-6);
        Casi("s máx = ph/8 = 18.02 cm (6.3.7.6.3.3)", eq.SeparacionMaxima, 18.02375, 1e-9);
        // Con cortante: Av/s = (15 000 − 0.75·12 829.8)/(0.75·4 200·54.095) = 0.031559; estribo de 2 ramas #3:
        // 2Ab/s ≥ (2/2)·0.031559 + 2·0.052142 = 0.135843 → s ≤ 1.42511/0.135843 = 10.49 cm.
        var avs = (15_000 - (0.75 * vc)) / (0.75 * 4200 * d);
        CasiRel("s por torsión y cortante = 10.49 cm (6.2.3.4.3)", TorsionDeVigas.SeparacionPorTorsionYCortante(eq, VigasN3, 2, avs), 10.4908, 1e-4);
        // Al se reparte: x0/ph arriba y abajo, y0/ph en cada costado: 7.5183·21.0475/144.19 = 1.0975.
        CasiRel("Al de la cara de arriba = 1.0975 cm²", eq.AlPorCaraHorizontal, 1.097450, 1e-5);

        // Equilibrio con Tu = 400 000: el esfuerzo combinado es 30.81 > 29.65: la sección no alcanza.
        var grande = TorsionDeVigas.Revisar(viga, 400_000, 15_000, d, vc, TipoDeTorsion.Equilibrio);
        CasiRel("esfuerzo con Tu = 400 000 = 30.81 kg/cm²", VigasRev(grande, "dimensiones de la sección").Valor, 30.808955, 1e-5);
        Check("no cumple 5.8.3.1.2.a", !grande.Cumple);
        // De compatibilidad, Tu se reduce a Tcr = 284 605 (5.8.2.3): esfuerzo 22.86, At/s = 0.049466.
        var comp = TorsionDeVigas.Revisar(viga, 400_000, 15_000, d, vc, TipoDeTorsion.Compatibilidad);
        CasiRel("de compatibilidad Tu = Tcr", comp.TuDiseno, 284_604.99, 1e-6);
        CasiRel("At/s con Tcr = 0.049466 cm²/cm", comp.AtSobreS, 0.04946614, 1e-6);
        Check("de compatibilidad sí cumple", comp.Cumple);
    }

    [Seccion(25, "Vigas: deflexiones (13.4)")]
    private static void VigasDeflexiones()
    {
        // Simplemente apoyada, 30×60, L = 600 cm, 3#6 abajo (d = 54.095) y 2#4 arriba (d' = 5.5875).
        // Ec = 14 000√250 = 221 359 kg/cm² (tabla 2.2.1), n = 2×10⁶/221 359 = 9.0351.
        // Ig = 30·60³/12 = 540 000 cm⁴; ff = 0.7·2√250 = 22.136 kg/cm² (2.2.7.3); Mag = 22.136·540 000/30 = 398 447;
        // (2/3)Mag = 265 631 kg-cm. Agrietada: 15kd² + [(n−1)·2.5335 + n·8.5507]kd − [(n−1)·2.5335·5.5875 + n·8.5507·54.095] = 0
        // → kd = 13.9736 cm, Iag = 30·13.9736³/3 + 8.0351·2.5335·8.3861² + 9.0351·8.5507·40.1214² = 153 078 cm⁴.
        var viga = VigasRectangular(30, 60, Ductilidad.Baja);
        var armado = ArmadoDeSeccion.Simple(2, VigasN4, 3, VigasN6);
        var agr = SeccionesTransformadas.Agrietada(viga, armado, Lecho.Inferior, 2e6 / (14000 * Math.Sqrt(250)));
        CasiRel("kd de la sección agrietada = 13.9736 cm", agr.Kd, 13.973571, 1e-5);
        CasiRel("Iag = 153 078 cm⁴", agr.Iag, 153_078.0, 1e-5);
        CasiRel("Mag = ff·Ig/(h/2) = 398 447 kg-cm (13.4.3.3)", SeccionesTransformadas.Bruta(viga, Lecho.Inferior).Mag, 398_446.99, 1e-6);

        // Cargas de servicio: muerta 20 kg/cm, viva máxima 10, viva sostenida 4 → M = wL²/8 = 900 000, 450 000, 180 000.
        // CM + CV: M = 1 350 000; Ie = 153 078/[1 − (265 631/1 350 000)²(1 − 153 078/540 000)] = 157 446 cm⁴ (tabla 13.4.3.2).
        // De libro: δ = 5wL⁴/(384EcIe) = 5·30·600⁴/(384·221 359·157 446) = 1.4526 cm.
        // CM + CV sostenida (w = 24): Ie = 160 014, δ = 1.1434 cm. λΔ = 2/(1 + 50·2.5335/(30·54.095)) = 2/1.07806 = 1.8552
        // (13.4.4.1, 60 meses). Diferida = 1.8552·1.1434 = 2.1212; total = 1.4526 + 2.1212 = 3.5738 > 0.5 + 600/240 = 3.0 cm.
        var m = (double w) => new MomentosDeServicio(0, w * 600 * 600 / 8, 0);
        var r = DeflexionDeVigas.Calcular(new ClaroADeflexion(viga, 600, armado, m(20), m(10), m(4)));
        CasiRel("Ie con CM + CV = 157 446 cm⁴", r.IeTotal, 157_445.69, 1e-5);
        CasiRel("inmediata = 5wL⁴/(384EcIe) = 1.4526 cm (fórmula de libro)", r.InmediataTotal,
            5 * 30 * Math.Pow(600, 4) / (384 * 14000 * Math.Sqrt(250) * 157_445.69), 1e-5);
        CasiRel("inmediata de la muerta = 0.9338 cm", r.InmediataMuerta, 0.933840, 1e-5);
        CasiRel("λΔ = ξ/(1 + 50ρ') = 1.8552", r.LambdaDelta, 1.855187, 1e-5);
        CasiRel("total = 3.5738 cm", r.Total, 3.573795, 1e-5);
        Casi("límite 0.5 + L/240 = 3.0 cm (13.4.1.1.a)", r.Limite, 3.0, 1e-12);
        Check("no cumple el límite", !r.Cumple);

        // Más ligera: 12, 6 y 2.4 kg/cm → total 0.8273 + 1.8552·0.6308 = 1.9976 cm ≤ 3.0; con daño a otros
        // elementos el límite baja a 0.3 + 600/480 = 1.55 cm (13.4.1.1.b) y no cumple.
        var ligera = DeflexionDeVigas.Calcular(new ClaroADeflexion(viga, 600, armado, m(12), m(6), m(2.4)));
        CasiRel("total con cargas ligeras = 1.9976 cm", ligera.Total, 1.997550, 1e-5);
        Check("cumple 13.4.1.1.a", ligera.Cumple);
        var conDano = DeflexionDeVigas.Calcular(new ClaroADeflexion(viga, 600, armado, m(12), m(6), m(2.4), DanaOtrosElementos: true));
        Casi("límite con daño = 1.55 cm", conDano.Limite, 1.55, 1e-12);
        Check("con daño no cumple", !conDano.Cumple);

        // Empotrada en los dos extremos sin agrietar (w = 8: M = −240 000 en los apoyos < 265 631, Ie = Ig):
        // 5L²/(48EcIg)·[wL²/24 − 0.1·2·wL²/12] = wL⁴/(384EcIg) = 8·600⁴/(384·221 359·540 000) = 0.022588 cm.
        var emp = DeflexionDeVigas.Calcular(new ClaroADeflexion(viga, 600, armado,
            new MomentosDeServicio(-240_000, 120_000, -240_000), MomentosDeServicio.Nulos, MomentosDeServicio.Nulos,
            armado, armado, ContinuoIzquierdo: true, ContinuoDerecho: true));
        CasiRel("continua en los dos extremos = wL⁴/(384EI) (13.4.3.5 con Ie = Ig)", emp.InmediataMuerta, 0.0225877, 1e-5);
        // Voladizo de 2 m, w = 5: M = 100 000 → ML²/(4EcIg) = wL⁴/(8EcIg) = 0.0083658 cm.
        var vol = DeflexionDeVigas.Calcular(new ClaroADeflexion(viga, 200, armado,
            new MomentosDeServicio(-100_000, 0, 0), MomentosDeServicio.Nulos, MomentosDeServicio.Nulos, armado, Voladizo: true));
        CasiRel("voladizo = wL⁴/(8EcIg)", vol.InmediataMuerta, 0.00836581, 1e-5);
        // ξ de la tabla 13.4.4.1 con interpolación: 9 meses → 1.2 + 0.2·3/6 = 1.3.
        Casi("ξ a 9 meses = 1.3", DeflexionDeVigas.Xi(9), 1.3, 1e-12);
        Casi("ξ a 60 meses = 2.0", DeflexionDeVigas.Xi(120), 2.0, 1e-12);
    }

    [Seccion(26, "Vigas: agrietamiento y refuerzo de piel (6.3.7.2, 13.5, 13.6)")]
    private static void VigasAgrietamiento()
    {
        // La sección de 25 (3#6 abajo, 2#4 arriba) con Ms = 1 350 000 kg-cm: fs = n·Ms(y1 − kd)/Iag
        // = 9.0351·1 350 000·(54.095 − 13.9736)/153 078 = 3 196.9 kg/cm² (13.6.2.1).
        // s máx = el menor de 38(2 800/3 196.9) − 2.5·4.9525 = 20.90 y 30(2 800/3 196.9) = 26.28 → 20.90 cm.
        var viga = VigasRectangular(30, 60, Ductilidad.Baja);
        var armado = ArmadoDeSeccion.Simple(2, VigasN4, 3, VigasN6);
        var r = AgrietamientoDeVigas.Revisar(viga, armado, Lecho.Inferior, 1_350_000, ClaseDeExposicion.A1);
        CasiRel("fs del momento de servicio = 3 196.9 kg/cm²", r.Fs, 3_196.902, 1e-5);
        CasiRel("s máx = 20.90 cm (tabla 13.6.2)", r.SeparacionMaxima, 20.90097, 1e-5);
        Casi("separación de las 3#6 = 9.095 cm", r.Separacion, 9.095, 1e-9);
        Check("cumple 6.3.7.2.2", r.Cumple);
        // GL = fs·∛(dc·A)·h2/h1 con dc = 5.905, A = 2·5.905·30/3 = 118.1: 3 196.9·∛697.4·(60 − 13.97)/(54.095 − 13.97)
        // = 3 196.9·8.868·1.1472 = 32 522 kg/cm ≤ 40 000 (A1, tabla 13.5.1).
        CasiRel("GL = 32 522 kg/cm (13.5.1)", r.Gl, 32_522.47, 1e-5);
        Casi("límite de GL en A1 = 40 000", r.LimiteGl, 40_000, 1e-12);

        // Piel con h = 100 > 90 (6.3.7.2.3): entre lechos 100 − 2·4.9525 − 1.905 = 88.19 cm; sin piel s = 88.19 > 25.62;
        // con 3 por cara s = 88.19/4 = 22.05 ≤ 25.62.
        var peraltada = VigasRectangular(30, 100, Ductilidad.Baja);
        var sinPiel = SeccionesDeVigas.Revisar(peraltada, ArmadoDeSeccion.Simple(2, VigasN6, 3, VigasN6), 1_000_000, 0);
        var conPiel = SeccionesDeVigas.Revisar(peraltada, ArmadoDeSeccion.Simple(2, VigasN6, 3, VigasN6) with { PielPorCara = 3, Piel = VigasN4 }, 1_000_000, 0);
        Casi("sin piel la separación es 88.19 cm", VigasRev(sinPiel, "refuerzo de piel").Valor, 88.19, 1e-9);
        Check("sin piel no cumple 6.3.7.2.3", !VigasRev(sinPiel, "refuerzo de piel").Cumple);
        Casi("con 3 por cara: 22.05 cm", VigasRev(conPiel, "refuerzo de piel").Valor, 22.0475, 1e-9);
        Check("con 3 por cara cumple", VigasRev(conPiel, "refuerzo de piel").Cumple);
        Check("con h ≤ 90 no se pide piel", !VigasHayRev(SeccionesDeVigas.Revisar(viga, armado, 1_000_000, 0), "refuerzo de piel"));
    }

    [Seccion(27, "Vigas: detallador de una viga continua de dos claros (6.3.5, 6.3.7.3, 14.4)")]
    private static void VigasDetalladorBaja()
    {
        // Dos claros libres de 600 cm sobre columnas de 50, 30×60, ductilidad baja. Una sola combinación de gravedad
        // con w = 40 kg/cm: en el claro 1, M(x) = −800 000(1 − x/600) − 1 500 000·x/600 + 20x(600 − x)
        // = −800 000 + 10 833.3x − 20x²; V(x) = 10 833.3 − 40x. El claro 2 es su espejo.
        var est1 = new List<EstacionDeEnvolvente>();
        var est2 = new List<EstacionDeEnvolvente>();

        for (var x = 0.0; x <= 600 + 1e-9; x += 10)
        {
            var m1 = -800_000 + (10_833.333333 * x) - (20 * x * x);
            var v1 = 10_833.333333 - (40 * x);
            est1.Add(new EstacionDeEnvolvente(x, m1, m1, v1, v1));
            var xm = 600 - x;
            var m2 = -800_000 + (10_833.333333 * xm) - (20 * xm * xm);
            est2.Add(new EstacionDeEnvolvente(x, m2, m2, -(10_833.333333 - (40 * xm)), -(10_833.333333 - (40 * xm))));
        }

        var seccion = SeccionDeViga.Rectangular(30, 60);
        var viga = new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(50), new ApoyoDeViga(50), new ApoyoDeViga(50) },
            new[] { new TramoDeVigaContinua(600, seccion, est1), new TramoDeVigaContinua(600, seccion, est2) },
            new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Baja);
        var r = DetalladorDeVigas.Detallar(viga);

        // Corridas: el mínimo con d = 54.095 es 14/4 200·30·54.095 = 5.4095 cm²; con dos barras solo alcanza el #6
        // (2#4 = 2.53, 2#5 = 3.96, 2#6 = 5.70). Arriba el tercio central no tiene negativo (M(200) = +566 667,
        // M(400) = +333 333), así que manda el mínimo. Abajo, MR⁺ de 2#6 (con 2#6 arriba) = 1 132 314 ≥ M⁺ máx
        // = M(270.8) = 667 014: no hace falta bastón al centro.
        Igual("corridas superiores: 2#6 de esquina, sin intermedias", (r.Superior.NEsquina, r.Superior.DiametroEsquina.Nombre, r.Superior.NIntermedias), (2, "#6", 0));
        Igual("corridas inferiores: 2#6", (r.Inferior.NEsquina, r.Inferior.DiametroEsquina.Nombre, r.Inferior.NIntermedias), (2, "#6", 0));

        // MR⁻ de las corridas (2#6 arriba, 2#6 abajo, que queda en tensión ligera): 5 418.75c² + 10 260.8c − 201 967.3 = 0
        // → c = 5.2313, a = 4.4466, Mn = 1 258 127 → MR = 1 132 314 kg-cm. En el paño exterior Mu⁻ = 800 000: no hace falta
        // bastón. En el interior Mu⁻ = 1 500 000.
        // Bastón en la cama (capa 2, a 4.9525 + 1.905 + 2.5 + db/2 de la cara): 1#4 da MR = 1 346 195 < 1.5×10⁶;
        // 2#4 (2.53 cm²) da 1 559 426 ≥ 1.5×10⁶; 1#5 da 1 465 044 <; 1#6 (2.85 cm²) y 2#5 (3.96) también alcanzan pero
        // con más área. Se elige 2#4.
        var t1 = r.Tramos[0];
        var t2 = r.Tramos[1];
        Igual("el claro 1 lleva un solo bastón", t1.BastonesDeLaPieza.Count, 1);
        var b1 = t1.BastonesDeLaPieza[0];
        Igual("bastón superior del extremo derecho, 2#4", (b1.TextoLecho, b1.TextoUbicacion, b1.Cantidad, b1.Diametro.Nombre),
            ("Superior", "Extremo derecho", 2, "#4"));

        // Corte teórico: −800 000 + 10 833.3x − 20x² = −1 132 314 → 20x² − 10 833.3x − 332 314 = 0 → x = 570.78:
        // a 29.22 cm del paño interior. d de la sección con el bastón: centroide de 2#6 a 5.905 y 2#4 a 9.9925 →
        // 7.163 → d = 52.837 ≥ 12db = 15.24. Corte + d = 82.06; Ld del #4 superior (ψp = 1.3, más de 30 cm de concreto
        // abajo) = 4 200·1.3/(6.6·15.811)·1.27 = 66.45 cm. Gobierna 82.06 → a 5 cm: 85 cm (6.3.7.3.4).
        var c1 = t1.Cortes.Single();
        CasiRel("corte teórico a 29.22 cm del paño", c1.CorteTeorico, 29.2227, 2e-3);
        CasiRel("extensión d = 52.837 cm (6.3.7.3.4)", c1.Extension, 52.8373, 1e-4);
        CasiRel("Ld del #4 superior = 66.45 cm (14.4.2.4)", c1.Ld, 66.44808, 1e-5);
        Casi("longitud real 0.85 m", b1.LongitudM, 0.85, 1e-12);
        Check("gobierna el corte teórico más d", c1.Gobierna.Contains("corte teórico más d", StringComparison.Ordinal), c1.Gobierna);
        // La varilla cruza el apoyo: 85 + 50 + 85 = 220 cm.
        Casi("la varilla mide 2.20 m de punta a punta", c1.LongitudFisica, 220, 1e-9);
        // 6.3.7.3.6: el corte (x = 515) cae en zona de tensión (M = −525 333) con Vu = 10 833.3 − 40·515 = 9 766.7;
        // VR con los estribos de esa zona (#3 @ 20, por 16db del #4 = 20.3 cm, 14.7.3.2.b) = 0.75(12 531.7 +
        // 1.4251·4 200·52.837/20) = 21 258 → 2VR/3 = 14 172 ≥ 9 766.7: el corte se acepta sin alargar.
        CasiRel("VR donde se corta = 21 258 kg", VigasRev(t1, "Corte del bastón extremo derecho superior").Limite, 2.0 / 3.0 * 21_258.2, 2e-4);
        Check("el corte en zona de tensión cumple 6.3.7.3.6.a", VigasRev(t1, "Corte del bastón extremo derecho superior").Cumple);
        // Estribos: extremo exterior y centro a d/2 = 27.05 → 25; el extremo interior a 16db del #4 = 20.32 → 20.
        Igual("estribos del claro 1: «25-25-20»", t1.Cortante.FormatoCadLink, "25-25-20");
        Igual("y del claro 2, su espejo: «20-25-25»", t2.Cortante.FormatoCadLink, "20-25-25");
        var b2 = t2.BastonesDeLaPieza.Single();
        Igual("el claro 2 lleva el mismo bastón en su extremo izquierdo", (b2.TextoUbicacion, b2.Cantidad, b2.LongitudM), ("Extremo izquierdo", 2, 0.85));
        // Anclaje de las corridas en las columnas extremas: Ldh del #6 = 0.075·4 200/√250·1.905 = 37.95 ≤ 50 − 5 = 45 cm.
        CasiRel("Ldh del #6 = 37.95 cm (14.4.3.1)", VigasRev(r, "Apoyo 1: anclaje con doblez").Valor, 37.95208, 1e-5);
        Check("toda la viga cumple", r.Cumple, string.Join("; ", r.Fallas.Select(f => f.ToString())));
        Check("sin piel (h = 60)", t1.PielPorCara == 0 && t1.Piel is null);

        // Alcance (6.3.1.1): con Pu = 50 000 kg > f'c·Ag/10 = 250·1 800/10 = 45 000 kg el claro 1 ya no es un miembro a
        // flexión y la revisión lo dice; el claro 2, sin carga axial, no la lleva.
        var conAxial = DetalladorDeVigas.Detallar(viga with
        {
            Tramos = new[] { new TramoDeVigaContinua(600, seccion, est1, CargaAxial: 50_000), new TramoDeVigaContinua(600, seccion, est2) }
        });
        var axial = VigasRev(conAxial.Tramos[0], "Carga axial de un miembro a flexión");
        Casi("límite f'c·Ag/10 = 45 000 kg (6.3.1.1)", axial.Limite, 45_000, 1e-9);
        Check("con Pu = 50 000 kg no cumple", !axial.Cumple && !conAxial.Cumple);
        Check("el claro sin carga axial no lleva esa revisión", !VigasHayRev(conAxial.Tramos[1], "Carga axial"));
    }

    [Seccion(28, "Vigas: detallador con ductilidad alta y casos que no cumplen (7.3, 8.3, 8.5)")]
    private static void VigasDetalladorAlta()
    {
        // La misma viga en alta con sismo: M = gravedad ± 1 200 000(1 − 2x/600) (12 t-m en los paños, de signo opuesto),
        // V = gravedad ± 2·1 200 000/600. Vg de la combinación sísmica: 0.85·40·600/2 = 10 200 kg en cada paño.
        var est = new List<EstacionDeEnvolvente>();

        for (var x = 0.0; x <= 600 + 1e-9; x += 10)
        {
            var mg = (20 * 600 * x) - (20 * x * x) - (40 * 600 * 600 / 12.0);
            var ms = 1_200_000 * (1 - (2 * x / 600));
            var vg = (20 * 600) - (40 * x);
            est.Add(new EstacionDeEnvolvente(x, Math.Max(mg + ms, mg - ms), Math.Min(mg + ms, mg - ms), Math.Abs(vg) + 4_000, -(Math.Abs(vg) + 4_000)));
        }

        var tramo = new TramoDeVigaContinua(600, SeccionDeViga.Rectangular(30, 60), est, 10_200, 10_200);
        var viga = new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(50, AnchoNormal: 50), new ApoyoDeViga(50, AnchoNormal: 50), new ApoyoDeViga(50, AnchoNormal: 50) },
            new[] { tramo, tramo }, new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Alta);
        var r = DetalladorDeVigas.Detallar(viga);
        Check("la viga de alta cumple todas sus revisiones", r.Cumple, string.Join("; ", r.Fallas.Select(f => f.ToString())));

        foreach (var t in r.Tramos)
        {
            var f = t.RevisionDeFlexion;
            var izq = f.Secciones[0];
            var der = f.Secciones[2];
            // Con las resistencias del armado propuesto: MR⁺ ≥ MR⁻/2 en los paños y ≥ MR máx/4 en la de solo corridas.
            Check($"{t.Nombre}: MR⁺ ≥ MR⁻/2 en los dos paños (8.3.3.2)", izq.MRPositivo >= (0.5 * izq.MRNegativo) - 1e-6 && der.MRPositivo >= (0.5 * der.MRNegativo) - 1e-6);
            Check($"{t.Nombre}: las corridas dan al menos 1/4 del mayor MR de los paños", f.SoloCorridos!.MRNegativo >= (0.25 * f.MRMaximoEnPanos) - 1e-6
                                                                                       && f.SoloCorridos.MRPositivo >= (0.25 * f.MRMaximoEnPanos) - 1e-6);
            // Zona confinada 2h = 120 y So ≤ el menor de d/4 y 15 cm y 6db de la varilla más delgada del paño.
            Casi($"{t.Nombre}: zona confinada de 120 cm", t.Cortante.LongitudConfinada, 120, 1e-12);
            var dbMin = new[] { t.PanoIzquierdo.Superior, t.PanoIzquierdo.Inferior }.Min(l => l.DiametroMenor);
            Check($"{t.Nombre}: So ≤ 6db y 15 cm (8.3.4.3)", t.Cortante.SeparacionIzquierda <= Math.Min(15, 6 * dbMin) + 1e-9, $"So = {t.Cortante.SeparacionIzquierda}, 6db = {6 * dbMin}");
            // Ve = Vg + (Mpr⁻ + Mpr⁺)/Ln con los Mpr del armado propuesto, recalculados aquí con la misma regla.
            var vigaT = new VigaDeConcreto(SeccionDeViga.Rectangular(30, 60), new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Alta, Estribo: t.Cortante.Estribo);
            var ve = 10_200 + ((vigaT.MomentoProbable(t.PanoIzquierdo, Lecho.Superior) + vigaT.MomentoProbable(t.PanoDerecho, Lecho.Inferior)) / 600);
            CasiRel($"{t.Nombre}: Ve = Vg + (Mpr⁻ + Mpr⁺)/Ln", t.Cortante.VeIzquierdo, ve, 1e-9);
            Check($"{t.Nombre}: las corridas son del #4 o más y al menos dos", t.Superior.Barras >= 2 && t.Superior.DiametroEsquina.Octavos >= 4 && t.Inferior.Barras >= 2);
            Check($"{t.Nombre}: formato «So-S-So»", t.Cortante.FormatoCadLink.Split('-').Length == 3);
        }

        // Nudo interior en alta: 50 ≥ el mayor de 20db de la varilla más gruesa que lo cruza y h/2 = 30 (8.5.2.5).
        Check("ancho del nudo interior (8.5.2.5)", VigasRev(r, "Apoyo 2: peralte del nudo").Cumple);
        // En alta el doblez se mide desde el núcleo: Ldh = fy·db/(17√f'c) ≤ 50 − 4 − 5 = 41 cm (8.5.6.1).
        Casi("disponible para el doblez en alta = 41 cm", VigasRev(r, "Apoyo 1: anclaje con doblez").Limite, 41, 1e-12);

        // La misma viga en media. El doblez también se mide desde el paño del núcleo: 50 − 4 − 5 = 41 cm, y en media
        // Ldh = 1.25·0.075·fy/√f'c·db (14.4.3.1 y 7.3.4.1.3): #6 → 1.25·37.952 = 47.44 > 41, no cabe;
        // #5 → 1.25·0.075·4 200/15.811·1.5875 = 39.53 ≤ 41; #4 → 31.63. Las corridas salen de los diámetros que anclan,
        // con el menor número de barras que da el mínimo max(0.8√f'c, 14)/fy·b·d = 14/4 200·30·d (6.3.5.1):
        //   #5: d = 60 − 4.9525 − 0.79375 = 54.254 → 5.4254 cm²: 2#5 = 3.959 no alcanza, 3#5 = 5.938 sí;
        //   #4: d = 54.4125 → 5.4413 cm²: hacen falta 5#4 = 6.334.
        // Quedan 3#5 en cada lecho (en baja y en alta fueron 2#6): para CadLink, 2 de esquina y 1 intermedia del #5.
        var media = DetalladorDeVigas.Detallar(new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(50, AnchoNormal: 50), new ApoyoDeViga(50, AnchoNormal: 50), new ApoyoDeViga(50, AnchoNormal: 50) },
            new[] { tramo, tramo }, new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Media));
        Igual("media: corridas superiores 2#5 de esquina + 1#5 intermedia", (media.Superior.NEsquina, media.Superior.DiametroEsquina.Nombre,
            media.Superior.NIntermedias, media.Superior.DiametroIntermedias.Nombre), (2, "#5", 1, "#5"));
        Igual("media: corridas inferiores 3#5", (media.Inferior.Barras, media.Inferior.DiametroEsquina.Nombre), (3, "#5"));
        var anclaje = VigasRev(media, "Apoyo 1: anclaje con doblez");
        CasiRel("media: Ldh del #5 = 39.53 cm, la más larga de las que anclan (7.3.4.1.3)", anclaje.Valor, 39.533406, 1e-6);
        Casi("media: disponible 50 − 4 − 5 = 41 cm", anclaje.Limite, 41, 1e-12);
        Check("la viga de media cumple todas sus revisiones", media.Cumple, string.Join("; ", media.Fallas.Select(f => f.ToString())));

        foreach (var t in media.Tramos)
        {
            // Zona confinada de 2h = 120 cm (7.3.5.2.1.b) con So ≤ el menor de d/4 (≥ 12.9), 8db de la varilla más
            // delgada del paño y 24de = 22.86 cm (7.3.5.2.1.d).
            Casi($"media, {t.Nombre}: zona confinada de 120 cm", t.Cortante.LongitudConfinada, 120, 1e-12);
            var dbMin = new[] { t.PanoIzquierdo.Superior, t.PanoIzquierdo.Inferior, t.PanoDerecho.Superior, t.PanoDerecho.Inferior }.Min(l => l.DiametroMenor);
            Check($"media, {t.Nombre}: So ≤ 8db y 24de (7.3.5.2.1.d)",
                Math.Max(t.Cortante.SeparacionIzquierda, t.Cortante.SeparacionDerecha) <= Math.Min(8 * dbMin, 22.86) + 1e-9,
                $"So = {t.Cortante.SeparacionIzquierda}/{t.Cortante.SeparacionDerecha}, 8db = {8 * dbMin}");
        }

        // Caso que no cumple: columnas extremas de 40 cm. Disponible 40 − 4 − 5 = 31 cm < Ldh del #4 en media = 31.63:
        // ningún doblez cabe. Se avisa, se eligen las corridas sin esa condición y la revisión del apoyo falla.
        var angosta = DetalladorDeVigas.Detallar(new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(40, AnchoNormal: 50), new ApoyoDeViga(50, AnchoNormal: 50), new ApoyoDeViga(40, AnchoNormal: 50) },
            new[] { tramo, tramo }, new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Media));
        var sinDoblez = VigasRev(angosta, "Apoyo 1: anclaje con doblez");
        Casi("columna extrema de 40: disponible 31 cm", sinDoblez.Limite, 31, 1e-12);
        Check("y no cabe ni el doblez del #4 (31.63 cm)", !sinDoblez.Cumple && sinDoblez.Valor >= 31.626687 - 1e-6, $"Ldh = {sinDoblez.Valor}");
        Check("se avisa que conviene ampliar el apoyo o anclar con cabeza (14.4.4)", angosta.Avisos.Any(a => a.Contains("14.4.4", StringComparison.Ordinal)));
        Check("la viga con columnas extremas de 40 no cumple", !angosta.Cumple);

        // Una viga que no alcanza: 20×40 en alta con 30 t-m en los apoyos. La revisión lo dice.
        var malas = new List<EstacionDeEnvolvente>();

        for (var x = 0.0; x <= 500 + 1e-9; x += 25)
        {
            var mm = 3_000_000 * (1 - (2 * x / 500));
            malas.Add(new EstacionDeEnvolvente(x, Math.Abs(mm), -Math.Abs(mm), 15_000, -15_000));
        }

        var chica = DetalladorDeVigas.Detallar(new VigaContinuaDeConcreto(
            new[] { new ApoyoDeViga(40), new ApoyoDeViga(40) },
            new[] { new TramoDeVigaContinua(500, SeccionDeViga.Rectangular(20, 40), malas, 8_000, 8_000) },
            new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Alta));
        Check("la viga de 20×40 no cumple", !chica.Cumple);
        Check("falla el ancho mínimo de alta (8.3.2.3)", chica.Fallas.Any(f => f.Clausula.Contains("8.3.2.3")));
        Check("y el momento negativo del paño", chica.Fallas.Any(f => f.Concepto.Contains("momento negativo", StringComparison.Ordinal)));
    }

    [Seccion(29, "Vigas: reglas por ductilidad (6.3.3.1, 7.3.4.1.3, 8.5.6.1, 2.2.7, 14.7.3.4)")]
    private static void VigasReglas()
    {
        var baja = VigasRectangular(30, 60, Ductilidad.Baja);
        var media = VigasRectangular(30, 60, Ductilidad.Media);
        var alta = VigasRectangular(30, 60, Ductilidad.Alta);

        // Ld del #6 inferior: fy/(6.6√f'c)·db = 4 200/(6.6·15.811)·1.905 = 76.67 cm; en media ×1.25 = 95.84 (7.3.4.1.3).
        CasiRel("Ld del #6 en baja = 76.67 cm", ReglasDeVigas.LongitudDeDesarrollo(baja, VigasN6, Lecho.Inferior), 76.670859, 1e-6);
        CasiRel("Ld del #6 en media = 1.25·76.67 = 95.84 cm (7.3.4.1.3)", ReglasDeVigas.LongitudDeDesarrollo(media, VigasN6, Lecho.Inferior), 95.838574, 1e-6);
        // Con doblez: baja 0.075·4 200/√250·1.905 = 37.95 (14.4.3.1); media 1.25·37.95 = 47.44; alta 4 200·1.905/(17·15.811) = 29.77 (8.5.6.1).
        CasiRel("Ldh del #6 en baja = 37.95 cm", ReglasDeVigas.LongitudConGancho(baja, VigasN6), 37.952075, 1e-6);
        CasiRel("Ldh del #6 en media = 47.44 cm", ReglasDeVigas.LongitudConGancho(media, VigasN6), 47.440094, 1e-6);
        CasiRel("Ldh del #6 en alta = fy·db/(17√f'c) = 29.77 cm (8.5.6.1)", ReglasDeVigas.LongitudConGancho(alta, VigasN6), 29.766334, 1e-6);
        // Porcentajes del balanceado: 90 % en baja (6.3.5.2.1), 75 % en media (7.3.4.2.1), ninguno en alta.
        Check("90 % en baja, 75 % en media, cuantía fija en alta", ReglasDeVigas.FraccionDelBalanceado(Ductilidad.Baja) == 0.90
                                                                   && ReglasDeVigas.FraccionDelBalanceado(Ductilidad.Media) == 0.75
                                                                   && ReglasDeVigas.FraccionDelBalanceado(Ductilidad.Alta) is null);
        Check("cuantía máxima de alta: 0.025, 0.020 y 0.015 (8.3.3.1)", ReglasDeVigas.CuantiaMaximaAlta(new MaterialAcero()) == 0.025
                                                                         && ReglasDeVigas.CuantiaMaximaAlta(new MaterialAcero(5600)) == 0.020
                                                                         && ReglasDeVigas.CuantiaMaximaAlta(new MaterialAcero(7000)) == 0.015);
        // Sin acero de compresión el área balanceada general coincide con la de la capa común (5.2.1.3.1).
        var simple = new ArmadoDeSeccion(LechoDeBarras.Vacio, LechoDeBarras.De(3, VigasN6));
        CasiRel("As,b sin compresión = la de la capa común", ReglasDeVigas.AreaBalanceada(baja, simple, Lecho.Inferior),
            Flexion.AceroBalanceado(SeccionDeViga.Rectangular(30, 60), 54.095, new MaterialConcreto(250), new MaterialAcero()), 1e-9);
        // Peralte mínimo (tabla 6.3.3.1.1): 600/16 = 37.5 cm; con Grado 56, ×(0.4 + 5 600/7 000) = ×1.2 → 45 cm.
        Casi("h mín simplemente apoyada = L/16 = 37.5", ReglasDeVigas.PeralteMinimo(600, CondicionDeApoyo.SimplementeApoyada, new MaterialAcero()), 37.5, 1e-12);
        Casi("con Grado 56 ×1.2 = 45 (6.3.3.1.1.1)", ReglasDeVigas.PeralteMinimo(600, CondicionDeApoyo.SimplementeApoyada, new MaterialAcero(5600)), 45, 1e-9);
        Casi("nunca menos de 25 cm", ReglasDeVigas.PeralteMinimo(200, CondicionDeApoyo.AmbosExtremosContinuos, new MaterialAcero()), 25, 1e-12);
        // Módulo de rotura nominal (2.2.7.3): 0.7·2√250 = 22.136; Clase 1B caliza 500: 0.7·2.70√500 = 42.26; Clase 2 de 200: 0.9·1.4√200 = 17.82.
        CasiRel("ff Clase 1A = 0.7·2√f'c", ReglasDeVigas.ModuloDeRotura(new MaterialConcreto(250)), 22.135944, 1e-6);
        CasiRel("ff Clase 1B caliza = 0.7·2.70√f'c", ReglasDeVigas.ModuloDeRotura(new MaterialConcreto(500)), 42.261685, 1e-6);
        CasiRel("ff Clase 2 = 0.9·1.4√f'c", ReglasDeVigas.ModuloDeRotura(new MaterialConcreto(200, ClaseConcreto.Clase2)), 17.819091, 1e-6);
        // Soporte lateral (14.7.3.4): 3 varillas → 2 ramas; 4 → 3; 6 en 50 cm de ancho de #6: p = (50 − 9.905 − 1.905)/5 = 7.64,
        // libres 5.73 ≤ 15, en alta 2p = 15.3 ≤ 35 → 1, 3, 5 y 6: 4 ramas.
        Igual("3 varillas: 2 ramas", CortanteDeVigas.RamasPorSoporteLateral(alta, LechoDeBarras.De(3, VigasN6), true), 2);
        Igual("4 varillas: 3 ramas", CortanteDeVigas.RamasPorSoporteLateral(alta, LechoDeBarras.De(4, VigasN6), true), 3);
        Igual("6 varillas en 50 cm: 4 ramas", CortanteDeVigas.RamasPorSoporteLateral(VigasRectangular(50, 60, Ductilidad.Alta), LechoDeBarras.De(6, VigasN6), true), 4);
        // Barras que caben (14.2.1): #6 en 30 cm: (20.095 + 3)/(1.905 + 3) = 4.7 → 4.
        Igual("caben 4#6 en una capa de 30 cm", ReglasDeVigas.BarrasQueCaben(alta, VigasN6), 4);
        // Barra superior (ψp = 1.3): en 30×60 sí (60 − 4.95 − 1.9 > 30); en 30×35, no.
        Check("ψp = 1.3 en 30×60 y no en 30×35", ReglasDeVigas.EsBarraSuperior(alta, VigasN6) && !ReglasDeVigas.EsBarraSuperior(VigasRectangular(30, 35, Ductilidad.Alta), VigasN6));
    }
}
