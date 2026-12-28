using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Mamposteria;
using CadLink.Diseno.Sismo;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  MAMPOSTERÍA CONFINADA (NTC-Mampostería 2023 y lo que pide de la NTC-Sismo 2023). Cada número esperado
//  está hecho a mano con la ecuación que se cita; las áreas son las nominales de la capa común
//  (#2 = 0.316692, #3 = 0.712557, #4 = 1.266769 cm²).
//
//  El ejemplo completo es el muro M1: tabique rojo recocido (macizo de arcilla artesanal, f'p = 60
//  kg/cm², mortero tipo I) de 14 cm, 4 m de largo con sus castillos y 2.5 m de altura libre, castillos de
//  15×15 con 4#3 y f'c = 200 kg/cm².
// ============================================================================

internal static partial class Programa
{
    private static readonly MaterialConcreto ConcretoDeCastillos = new(200);
    private static readonly MaterialAcero AceroG42 = new();

    /// <summary>
    /// Tabique rojo: f'm = 20 kg/cm² de la tabla 2.8.1.4.2 (f'p = 60) y v'm de nueve muretes con media
    /// 6.3 kg/cm² y cv = 0.32: v'm = 6.3/(1 + 2.5·0.32) = 3.5 kg/cm² (ec. 2.8.2.4.6).
    /// </summary>
    private static MaterialDeMamposteria TabiqueRojo() =>
        MaterialDeMamposteria.ConTablaDeLaPieza(PiezaDeMamposteria.TabiqueDeArcillaArtesanal(60), TipoDeMortero.I,
            MaterialDeMamposteria.VmDeMuretes(6.3, 0.32))!;

    private static SeccionDeConfinante Castillo15(double s = 19.0, double recubrimiento = 2.0) =>
        new(TipoDeConfinante.Castillo, 15, 15, 4, CatalogoVarillas.Numero(3), CatalogoVarillas.Numero(2), s, 7.5, recubrimiento);

    private static MuroConfinado MuroM1(double longitud = 400, SeccionDeConfinante? castillo = null, RefuerzoHorizontal? refuerzo = null,
        TipoDeEstructura estructura = TipoDeEstructura.TipoI, MaterialDeMamposteria? material = null, string nombre = "M1")
    {
        var c = castillo ?? Castillo15();
        return new MuroConfinado
        {
            Nombre = nombre,
            Longitud = longitud,
            AlturaLibre = 250,
            Espesor = 14,
            Mamposteria = material ?? TabiqueRojo(),
            ConcretoDeConfinantes = ConcretoDeCastillos,
            Castillos = MuroConfinado.CastillosRepartidos(longitud, 250, c),
            Refuerzo = refuerzo,
            Estructura = estructura
        };
    }

    [Seccion(50, "Mampostería: materiales y factores de resistencia (cap. 2, 4.1.6, 12.2)")]
    private static void MamposteriaMateriales()
    {
        var tabique = PiezaDeMamposteria.TabiqueDeArcillaArtesanal(60);
        Igual("tabique artesanal con fan = 1: maciza (tabla 2.1.1.2)", tabique.Clase, ClaseDeLaPieza.Maciza);
        Casi("f'p mínimo del tabique macizo artesanal = 60 (tabla 2.1.2.4)", tabique.FpMinimo, 60);
        Casi("peso volumétrico mínimo del tabique artesanal = 1 300 kg/m³ (tabla 2.1.1.4)", tabique.PesoVolumetricoMinimo ?? -1, 1300);
        Casi("cp mínimo de la producción artesanal = 0.35 (2.1.2.3)", tabique.CoeficienteDeVariacionMinimo, 0.35);
        Casi("tabicón: f'p mínimo 100 (tabla 2.1.2.4)", PiezaDeMamposteria.TabiconDeConcreto(100).FpMinimo, 100);
        Igual("bloque con fan = 0.6: hueca", PiezaDeMamposteria.BloqueDeConcreto(80, 0.6).Clase, ClaseDeLaPieza.Hueca);
        Check("fan = 0.45 no es pieza estructural (tabla 2.1.1.2)", PiezaDeMamposteria.BloqueDeConcreto(80, 0.45).Clase is null);

        // f'p = fp/(1 + 2.5cp): con 30 ensayes y cp = 0.05 se toma 0.10 → 100/1.25 = 80; sin ellos, una pieza
        // artesanal usa cp ≥ 0.35 → 100/1.875 = 53.333 (ecs. 2.1.2.2 y 2.1.2.3).
        Casi("f'p con cp = 0.05 → 0.10: 100/1.25", PiezaDeMamposteria.ResistenciaDeDiseno(100, 0.05), 80, 1e-9);
        CasiRel("f'p artesanal sin los 30 ensayes: 100/(1 + 2.5·0.35)", PiezaDeMamposteria.ResistenciaDeDiseno(100, 0.05, tabique.CoeficienteDeVariacionMinimo), 100 / 1.875, 1e-12);

        // Tabla 2.8.1.4.2 (arcilla): 60 → 20; 125 entre 100 (40) y 150 (60) → 50; 250 entre 200 y 300:
        // mortero I 80 + 40/2 = 100, mortero II 70 + 20/2 = 80; 350 → 120 y 90.
        Casi("arcilla f'p = 60 → f'm = 20 (tabla 2.8.1.4.2)", MaterialDeMamposteria.FmPorTabla(tabique, TipoDeMortero.II) ?? -1, 20, 1e-12);
        Casi("arcilla f'p = 125 → 50 interpolado", MaterialDeMamposteria.FmPorTabla(tabique with { Fp = 125 }, TipoDeMortero.I) ?? -1, 50, 1e-12);
        Casi("arcilla f'p = 250, mortero I → 100", MaterialDeMamposteria.FmPorTabla(tabique with { Fp = 250 }, TipoDeMortero.I) ?? -1, 100, 1e-12);
        Casi("arcilla f'p = 250, mortero II → 80", MaterialDeMamposteria.FmPorTabla(tabique with { Fp = 250 }, TipoDeMortero.II) ?? -1, 80, 1e-12);
        Casi("arcilla f'p = 350, mortero II → 90 (≥ 300)", MaterialDeMamposteria.FmPorTabla(tabique with { Fp = 350 }, TipoDeMortero.II) ?? -1, 90, 1e-12);
        Check("arcilla f'p = 50: fuera de la tabla", MaterialDeMamposteria.FmPorTabla(tabique with { Fp = 50 }, TipoDeMortero.I) is null);

        // Tabla 2.8.1.4.1 (concreto): bloque hueco f'p = 60 → 25 (I) y 20 (II); tabicón f'p = 125 → I:
        // 50 + 25/2 = 62.5, II: 45 + 15/2 = 52.5; tabicón f'p = 80 no entra (macizo: desde 100, 2.8.1.4.1).
        Casi("bloque hueco f'p = 60, mortero I → 25", MaterialDeMamposteria.FmPorTabla(PiezaDeMamposteria.BloqueDeConcreto(60, 0.55), TipoDeMortero.I) ?? -1, 25, 1e-12);
        Casi("bloque hueco f'p = 60, mortero II → 20", MaterialDeMamposteria.FmPorTabla(PiezaDeMamposteria.BloqueDeConcreto(60, 0.55), TipoDeMortero.II) ?? -1, 20, 1e-12);
        Casi("tabicón f'p = 125, mortero I → 62.5", MaterialDeMamposteria.FmPorTabla(PiezaDeMamposteria.TabiconDeConcreto(125), TipoDeMortero.I) ?? -1, 62.5, 1e-12);
        Casi("tabicón f'p = 125, mortero II → 52.5", MaterialDeMamposteria.FmPorTabla(PiezaDeMamposteria.TabiconDeConcreto(125), TipoDeMortero.II) ?? -1, 52.5, 1e-12);
        Check("tabicón f'p = 80: los renglones 60 y 75 son solo de piezas huecas (nota [2])",
            MaterialDeMamposteria.FmPorTabla(PiezaDeMamposteria.TabiconDeConcreto(80), TipoDeMortero.I) is null);

        // Tipo II (tablas 12.2.3.1.2 y 12.2.3.2.2).
        var tipoII = MaterialDeMamposteria.TipoII(tabique, TipoDeMortero.I)!;
        Casi("Tipo II, tabique artesanal: f'm = 15", tipoII.Fm, 15);
        Casi("Tipo II: v'm = 2", tipoII.Vm, 2);
        Casi("Tipo II, tabique extruido: f'm = 20", MaterialDeMamposteria.FmTipoII(PiezaDeMamposteria.TabiqueDeArcillaExtruido(100, 0.8)) ?? -1, 20);
        Casi("Tipo II, bloque de concreto: f'm = 15", MaterialDeMamposteria.FmTipoII(PiezaDeMamposteria.BloqueDeConcreto(60, 0.55)) ?? -1, 15);

        // Ensayes: v'm = 6.3/1.8 = 3.5; con cv = 0.1 se toma 0.2 → 5/1.5; f'm de pilas con cm = 0.10 → 0.15:
        // 30/1.375 = 21.818; factor de pila con h/t = 3.5: 0.90 + 0.05 = 0.95; mortero 200/(1 + 2.5·0.2) = 133.3 → tipo I.
        Casi("v'm de muretes = 6.3/(1 + 2.5·0.32) (ec. 2.8.2.4.6)", MaterialDeMamposteria.VmDeMuretes(6.3, 0.32), 3.5, 1e-12);
        CasiRel("v'm con cv mínimo 0.20", MaterialDeMamposteria.VmDeMuretes(5, 0.1), 5 / 1.5, 1e-12);
        CasiRel("f'm de pilas con cm mínimo 0.15 (ec. 2.8.1.3.7)", MaterialDeMamposteria.FmDePilas(30, 0.10), 30 / 1.375, 1e-12);
        Casi("factor correctivo de pila h/t = 3.5 (tabla 2.8.1.3.6)", MaterialDeMamposteria.FactorCorrectivoDePila(3.5), 0.95, 1e-12);
        CasiRel("f'j del mortero (ec. 2.5.2.7)", MaterialDeMamposteria.ResistenciaDelMortero(200, 0.1), 200 / 1.5, 1e-12);
        Igual("f'j = 133 → mortero tipo I (tabla 2.5.3.1)", MaterialDeMamposteria.ClasificarMortero(200 / 1.5), TipoDeMortero.I);
        Igual("f'j = 100 → tipo II", MaterialDeMamposteria.ClasificarMortero(100), TipoDeMortero.II);
        Check("f'j = 70 no se admite (2.5.4.1.a)", MaterialDeMamposteria.ClasificarMortero(70) is null);

        // Módulos: arcilla Em = 600·20 = 12 000; sostenida 350·20 = 7 000; Gm = 0.2·12 000 = 2 400;
        // concreto Em = 800f'm; factor de área de cortante Gm/(0.4Em) = 0.5 (2.8.5.4, 2.8.6.4.1, 2.8.6.2).
        var m = TabiqueRojo();
        Casi("v'm del tabique rojo de muretes", m.Vm, 3.5, 1e-12);
        Casi("Em = 600f'm (ec. 2.8.5.4.c)", m.Em, 12000, 1e-9);
        Casi("Em sostenida = 350f'm (ec. 2.8.5.4.d)", m.EmSostenida, 7000, 1e-9);
        Casi("Gm = 0.2Em (ec. 2.8.6.4.1)", m.Gm, 2400, 1e-9);
        Casi("factor de área de cortante = 0.5 (2.8.6.2)", m.FactorDeAreaDeCortante, 0.5, 1e-12);
        Casi("Em de concreto = 800f'm (ec. 2.8.5.4.a)", (m with { Pieza = PiezaDeMamposteria.TabiconDeConcreto(125), Fm = 50 }).Em, 40000, 1e-9);
        Casi("ηs con f'm ≤ 60 = 0.55 (ec. 6.5.3.4.1.g)", m.EtaS, 0.55);
        Casi("ηs con f'm = 75: 0.55 + 0.2·15/30 = 0.65", (m with { Fm = 75 }).EtaS, 0.65, 1e-12);
        Casi("ηs con f'm ≥ 90 = 0.75", (m with { Fm = 100 }).EtaS, 0.75);
        Casi("aplastamiento ≤ 0.6f'm = 12 (2.8.3.1)", m.EsfuerzoDeAplastamiento, 12, 1e-12);
        Check("3 000 kg en 14×20: 10.7 ≤ 12 cumple", m.Aplastamiento(3000, 280).Cumple);
        Check("4 000 kg en 14×20: 14.3 > 12 NO cumple", !m.Aplastamiento(4000, 280).Cumple);

        // Revisiones de la pieza y del material.
        Check("f'p = 50 en tabique artesanal NO cumple la tabla 2.1.2.4", !PiezaDeMamposteria.TabiqueDeArcillaArtesanal(50).Revisar().All(r => r.Cumple));
        Check("el material de muretes cumple en Tipo I", m.Revisar().All(r => r.Cumple));
        Check("v'm de la tabla de Tipo II en una estructura Tipo I NO cumple (2.8.2.1)", !tipoII.Revisar(TipoDeEstructura.TipoI).All(r => r.Cumple));
        Check("y en Tipo II sí", tipoII.Revisar(TipoDeEstructura.TipoII).All(r => r.Cumple));

        // FR (4.1.6): 0.6, 0.8 y 0.7; método general: εt = 0.0035 → 0.6 + 0.2·0.0015/0.003 = 0.7.
        Casi("FR compresión = 0.6 (4.1.6.2)", FactoresDeMamposteria.Compresion, 0.6);
        Casi("FR cortante = 0.7 (4.1.6.4)", FactoresDeMamposteria.Cortante, 0.7);
        Casi("FR método general, controlada por tensión = 0.8", FactoresDeMamposteria.MetodoGeneral(0.006, 0.002), 0.8);
        Casi("FR método general, controlada por compresión = 0.6", FactoresDeMamposteria.MetodoGeneral(0.001, 0.002), 0.6);
        Casi("FR en transición = 0.7 (tabla 4.1.6.3.1)", FactoresDeMamposteria.MetodoGeneral(0.0035, 0.002), 0.7, 1e-12);
        Casi("FR en transición con la nota [1] = 0.6", FactoresDeMamposteria.MetodoGeneral(0.0035, 0.002, true), 0.6);
        Casi("FR optativo con Pu ≤ PR/3 = 0.8 (4.1.6.3.1.b)", FactoresDeMamposteria.MetodoOptativo(10, 60), 0.8);
        Casi("FR optativo con Pu > PR/3 = 0.6", FactoresDeMamposteria.MetodoOptativo(25, 60), 0.6);
    }

    [Seccion(51, "Mampostería: muro confinado de tabique rojo 14 × 400 × 250 (6.4, 6.5)")]
    private static void MamposteriaMuroDeTabique()
    {
        // Castillos: entre los ejes de los extremos hay 400 − 15 = 385 cm > 1.5H = 375 cm, así que va uno
        // intermedio (6.2.1.1.a): ejes en 7.5, 200 y 392.5 cm.
        var muro = MuroM1();
        Igual("tres castillos (6.2.1.1.a)", muro.Castillos.Count, 3);
        Casi("castillo intermedio al centro", muro.Castillos[1].Posicion, 200, 1e-9);

        // Combinaciones (kg y kg-cm, compresión positiva): C1 gravitacional 1.3CM + 1.5CV; C2 y C3 con
        // sismo, FC = 1.1, Pu = 11 000 y 7 700 kg (P sin factor 10 000 y 7 000), Vu = 9 000 kg y Mu = 18 t·m.
        var combos = new[]
        {
            new CombinacionDeMuro("1.3CM+1.5CV", 15000, 0, 0, 1.4),
            new CombinacionDeMuro("1.1(CM+CVa)+SX", 11000, 9000, 1.8e6),
            new CombinacionDeMuro("1.1(CM+CVa)-SX", 7700, 9000, 1.8e6)
        };
        var r = RevisionDeMuros.Revisar(muro, combos);

        // FE: muro interior, extremos restringidos, e = 0 ≤ t/6, sin fuerzas normales y H/t = 17.9 ≤ 20:
        // FE = 0.7 (3.1.2.3.1.a). ΣAs = 12·0.712557 = 8.550689 cm²; ΣAs·fy = 35 912.9 kg; f'm·AT = 20·5 600 =
        // 112 000 kg. PR = 0.6·0.7·(112 000 + 35 912.9) = 62 123.4 kg (ec. 6.4.1.1).
        var c1 = r.Combinaciones[0];
        Casi("FE = 0.7 (3.1.2.3.1.a)", c1.FE, 0.7);
        CasiRel("PR = 0.42(f'm·AT + ΣAs·fy) = 62 123.4 kg", c1.PR, 62123.414884, 1e-8);

        // Flexocompresión, método optativo: As del castillo extremo 4#3 = 2.850230 cm², d' = 385 cm, d = 392.5 cm.
        // Mo = 2.850230·4 200·385 = 4 608 821.2 kg-cm. C2: Pu = 11 000 ≤ PR/3 = 20 708 → FR = 0.8:
        // MR = 0.8·4 608 821.2 + 0.3·11 000·392.5 = 4 982 307.0 kg-cm (ec. 6.4.2.2.1.a). C3: 4 593 732.0.
        var c2 = r.Combinaciones[1];
        var c3 = r.Combinaciones[2];
        CasiRel("Mo = As·fy·d'", r.MomentoDeFlexionPura, 4608821.214566, 1e-9);
        CasiRel("MR con Pu = 11 000 kg (ec. 6.4.2.2.1.a)", c2.Flexion.MR, 4982306.971653, 1e-9);
        CasiRel("MR con Pu = 7 700 kg", c3.Flexion.MR, 4593731.971653, 1e-9);
        Casi("FR optativo = 0.8", c2.Flexion.FR, 0.8);

        // Cortante: H/L = 0.625 → f = 1.5 − 0.5(0.625 − 0.2)/0.8 = 1.234375 (ec. 6.5.2.4). C2: P = 11 000/1.1 =
        // 10 000 kg, VmR = 0.7(0.5·3.5·5 600 + 0.3·10 000)·1.234375 = 11 060 kg; el tope 1.5FR·v'm·AT·f =
        // 25 403 no rige (ec. 6.5.2.1). C3: P = 7 000, VmR = 0.7·11 900·1.234375 = 10 282.34 kg.
        Casi("f = 1.234375 (ec. 6.5.2.4)", r.FactorDeAspecto, 1.234375, 1e-12);
        Casi("P sin factor de C2 = 10 000 kg (6.5.2.3)", c2.CargaParaCortante, 10000, 1e-9);
        CasiRel("VmR de C2 = 11 060 kg (ec. 6.5.2.1)", c2.VmR, 11060.0, 1e-12);
        CasiRel("VmR de C3 = 10 282.34 kg", c3.VmR, 10282.34375, 1e-12);
        Casi("sin refuerzo horizontal VsR = 0", c2.VsR, 0);

        // Castillos 15×15, 4#3, E#2 @ 19 (@ 7.5 en los extremos): As ≥ 2.142857, Asc = 0.633384 ≥
        // 1 000·19/(2 100·15) = 0.603175; puntal: T = 9 000·250/385 = 5 844.2 ≤ 0.75·2.850230·4 200 = 8 978.2 kg.
        CasiRel("tensión del puntal en el castillo = Vu·H/Le (6.2.2.1)", r.TensionDelPuntalEnCastillos, 9000.0 * 250 / 385, 1e-12);
        Check("el muro M1 cumple todo", r.Cumple, string.Join(" | ", r.Fallas));
        Igual("revisa los tres castillos", r.Castillos.Count, 3);
        Check("avisa que se revisa sin aberturas (6.2.5)", r.Avisos.Any(a => a.Contains("6.2.5")));

        // NO CUMPLE: Vu = 12 000 kg con P = 7 000 kg: VmR = 10 282.3 < 12 000 (6.5.2.1); y flexión con Pu = 2 000
        // y Mu = 50 t·m: MR = 0.8·4 608 821.2 + 0.3·2 000·392.5 = 3 922 557.0 < 5 000 000 (ec. 6.4.2.2.1.a).
        var malo = RevisionDeMuros.Revisar(muro, new[]
        {
            new CombinacionDeMuro("cortante", 7700, 12000, 1.0e6),
            new CombinacionDeMuro("flexión", 2200, 2000, 5.0e6, 1.1)
        });
        Check("Vu = 12 000 > VmR = 10 282 NO cumple", !malo.Combinaciones[0].Revisiones.Single(x => x.Concepto.StartsWith("Fuerza cortante", StringComparison.Ordinal)).Cumple);
        CasiRel("MR con Pu = 2 200 kg = 3 946 107 kg-cm", malo.Combinaciones[1].Flexion.MR, (0.8 * 4608821.214566) + (0.3 * 2200 * 392.5), 1e-9);
        Check("Mu = 50 t·m > MR NO cumple (6.4.2.2)", !malo.Combinaciones[1].Revisiones.Single(x => x.Concepto.StartsWith("Momento", StringComparison.Ordinal)).Cumple);
        Check("la tensión del puntal sube con Vu = 12 000: 12 000·250/385 = 7 792 kg y aún cabe",
            Math.Abs(malo.TensionDelPuntalEnCastillos - (12000.0 * 250 / 385)) < 1e-6 && malo.Castillos[0].Cumple);

        // Tensión: Pu = −5 000 kg. VmR = 0 (6.5.2.3); MR = 0.8Mo(1 − 5 000/(0.8·35 912.9)) = 3 045 390.3 (6.4.2.2.2).
        var tension = RevisionDeMuros.Revisar(muro, new[] { new CombinacionDeMuro("tensión", -5000, 1000, 1.0e6) }).Combinaciones[0];
        Casi("con P de tensión VmR = 0 (6.5.2.3)", tension.VmR, 0);
        CasiRel("MR a tensión interpolado con FR = 0.8 (6.4.2.2.2)", tension.Flexion.MR, 3045390.304986, 1e-9);
        Check("sin refuerzo horizontal el cortante de una tensión NO cumple (6.5.1.3)", !tension.Cumple);

        // Sin el castillo intermedio la separación entre ejes es 385 > 375 cm: NO cumple 6.2.1.1.a.
        var sinIntermedio = MuroM1() with
        {
            Castillos = new[] { new CastilloDelMuro(7.5, Castillo15()), new CastilloDelMuro(392.5, Castillo15()) }
        };
        var rs = RevisionDeMuros.Revisar(sinIntermedio, combos);
        Check("dos castillos a 385 cm NO cumplen 1.5H = 375 cm (6.2.1.1.a)",
            rs.Fallas.Any(f => f.Clausula.EndsWith("6.2.1.1.a", StringComparison.Ordinal)));

        // Muro extremo con b = t: ec = t/2 − t/3 = 2.333 = t/6 (ec. 3.1.2.2.2), cumple 3.1.2.3.1.a → FE = 0.6.
        var extremo = muro with { Posicion = PosicionDelMuro.Extremo };
        Casi("muro extremo: FE = 0.6 (3.1.2.3.1.a)", RevisionDeMuros.FactorFE(extremo).FE, 0.6, 1e-12);

        // Momento fuera del plano de 0.5 t·m con Pu = 11 000: e = 50 000/11 000 = 4.545 cm, e' = 4.545 + 14/24 =
        // 5.129 cm; k = 0.8: FE = (1 − 2·5.129/14)[1 − (0.8·250/(30·14))²] = 0.26727·0.77324 = 0.20666;
        // menor que 0.7 (3.1.2.3.1.b). Con L' = 400 cm (3.1.2.4.1): 0.20666(1 − 0.625) + 0.625 = 0.70250.
        var e = 50000.0 / 11000;
        var ePrima = e + (14.0 / 24);
        var feEc = (1 - (2 * ePrima / 14)) * (1 - Math.Pow(0.8 * 250 / (30.0 * 14), 2));
        CasiRel("FE con momento fuera del plano (ec. 3.1.2.3.1)", RevisionDeMuros.FactorFE(muro, e).FE, feEc, 1e-12);
        CasiRel("FE con restricción lateral L' = 400 (ec. 3.1.2.4.1)",
            RevisionDeMuros.FactorFE(muro with { SeparacionDeRigidizantes = 400 }, e).FE, (feEc * (1 - 0.625)) + 0.625, 1e-12);
        Casi("y nunca más de 0.9", RevisionDeMuros.FactorFE(muro with { SeparacionDeRigidizantes = 200 }).FE, 0.9, 1e-12);

        // Método general (6.4.2.1) con Pu = 0 y recubrimiento de 2 cm al estribo: capas a 2 + 0.635 + 0.476 =
        // 3.111 cm de cada cara de castillo. Suponiendo que fluyen las dos capas del castillo comprimido y las
        // cuatro de tensión: 140c + 2·5 985.48 − 4·5 985.48 = 0 → c = 11 970.96/140 = 85.507 cm (se comprueba:
        // ε de la capa a 11.889 cm = 0.00258 > 0.0021 y la de 195.6 cm a tensión = 0.00386). Mn respecto al
        // centro: triángulo 11 970.96·(200 − 85.507/3) = 2 052 995 + acero 5 985.48·(385 + 385) = 4 608 821 →
        // Mn = 6 661 814; εt = 0.003(396.889 − 85.507)/85.507 = 0.0109 → FR = 0.8, MR = 5 329 451 kg-cm.
        var general = RevisionDeMuros.Revisar(muro with { Metodo = MetodoDeFlexocompresion.General }, new[] { new CombinacionDeMuro("flexión pura", 0, 0, 4.0e6) });
        var g = general.Combinaciones[0].Flexion;
        CasiRel("c del método general con Pu = 0", g.ProfundidadDelEjeNeutro, 85.506887, 1e-6);
        CasiRel("MR del método general con Pu = 0 (6.4.2.1)", g.MR, 5329451.27, 1e-6);
        Casi("FR = 0.8 controlada por tensión", g.FR, 0.8);
        Check("el método optativo (3 687 057) queda del lado seguro del general", 0.8 * 4608821.214566 < g.MR);

        // ETABS: P = −11 t (compresión), V2 = −9 t, M3 = 18 t·m → Pu = 11 000, Vu = 9 000, Mu = 1 800 000.
        var etabs = CombinacionDeMuro.DesdeEtabs("SX", -11, -9, 18);
        Check("de ETABS: compresión positiva, kg y kg-cm", etabs.Pu == 11000 && etabs.Vu == 9000 && Math.Abs(etabs.Mu - 1.8e6) < 1e-6);
    }

    [Seccion(52, "Mampostería: castillos y dalas (6.2, 4.2)")]
    private static void MamposteriaCastillosYDalas()
    {
        // Castillo 15×15 con 4#3 y E#2 @ 20 en un muro de 14 cm y H = 250, recubrimiento libre 1.5 cm.
        var uso = new UsoDelConfinante(14, 250);
        var castillo = new SeccionDeConfinante(TipoDeConfinante.Castillo, 15, 15, 4, CatalogoVarillas.Numero(3), CatalogoVarillas.Numero(2), 20, 7.5);
        var r = DisenoDeConfinantes.Revisar(castillo, uso, ConcretoDeCastillos, AceroG42);

        // As mín = 0.2(200/4 200)15·15 = 2.142857 ≤ 2.850230 (6.2.2.2); db = 0.9525 ≤ 15/6 = 2.5 (4.2.2.1.2).
        CasiRel("As mínimo = 0.2(f'c/fy)bc·hc = 2.1429 cm²", r.AceroMinimo, 2.142857142857, 1e-12);
        // Asc mín a 20 cm = 1 000·20/(2 100·15) = 0.634921 > 2·0.316692 = 0.633384: el #2 a 20 NO alcanza (6.2.2.3).
        CasiRel("Asc mínimo con s = 20", r.EstriboMinimo, 0.634920634921, 1e-12);
        Check("E#2 @ 20 en castillo de 15: Asc = 0.6334 < 0.6349 NO cumple (6.2.2.3)",
            r.Fallas.Count() == 1 && r.Fallas.Single().Clausula.EndsWith("6.2.2.3", StringComparison.Ordinal), string.Join(" | ", r.Fallas));
        // H0 = máx(250/6, 40) = 41.667 cm con s ≤ hc/2 = 7.5 cm (6.2.3.2).
        CasiRel("H0 = máx(H/6, 40 cm) = 41.667 cm (6.2.3.2)", r.LongitudEnExtremos, 250.0 / 6, 1e-12);
        Casi("s en los extremos ≤ hc/2 = 7.5", r.SeparacionMaximaEnExtremos, 7.5);
        Casi("s máxima = mín(1.5·14, 20) = 20 cm", r.SeparacionMaxima, 20);
        // Ld = 4 200/(6.6√200)·0.9525 = 42.860 cm; traslape clase B 1.3Ld + 20db = 55.718 + 19.05 = 74.768 cm
        // (4.2.7.5.3); Ldh = 0.075·4 200/√200·0.9525 = 21.216 cm; gancho del estribo máx(6·0.635, 3.5) = 3.81 cm.
        CasiRel("Ld del #3 (NTC-C 14.4.2)", r.LongitudDeDesarrollo, 42.860313305, 1e-9);
        CasiRel("traslape 1.3Ld + 20db (4.2.7.5.3)", r.LongitudDeTraslape, 74.768407297, 1e-9);
        CasiRel("Ldh del #3 (NTC-C 14.4.3)", r.LongitudConGancho, 21.215855086, 1e-9);
        Casi("tramo recto del estribo de 135° (4.2.5.4)", r.GanchoDeEstribo, 3.81, 1e-9);

        // Propuesta: 4#3 (2.85 ≥ 2.14) y E#2 a s = 0.633384·2 100·15/1 000 = 19.95 → 19.5 cm, 7.5 cm en 42 cm.
        var p = DisenoDeConfinantes.Proponer(TipoDeConfinante.Castillo, 15, 15, uso, ConcretoDeCastillos, AceroG42);
        Igual("propuesta del castillo", p.Descripcion, "4#3, E#2 @ 19.5 cm (@ 7.5 cm en 42 cm de cada extremo)");
        Check("y la propuesta cumple su revisión", DisenoDeConfinantes.Revisar(p.Seccion, uso, ConcretoDeCastillos, AceroG42).Cumple);

        // Dala 15×20 con 4#3: As mín = 0.2(200/4 200)15·20 = 2.857143 > 2.850230 NO cumple (6.2.2.2).
        var dala = new SeccionDeConfinante(TipoDeConfinante.Dala, 15, 20, 4, CatalogoVarillas.Numero(3), CatalogoVarillas.Numero(2), 20);
        var rd = DisenoDeConfinantes.Revisar(dala, uso, ConcretoDeCastillos, AceroG42);
        CasiRel("As mínimo de la dala 15×20", rd.AceroMinimo, 2.857142857143, 1e-12);
        Check("4#3 en dala 15×20 NO cumple el mínimo (6.2.2.2)", rd.Fallas.Any(f => f.Clausula.EndsWith("6.2.2.2", StringComparison.Ordinal)));
        Casi("en la dala no hay zona de extremos", rd.LongitudEnExtremos, 0);
        // Propuesta: 4#3 no alcanza; 6#3 = 4.275 < 4#4 = 5.067 → 6#3; estribos: Asc a 20 = 0.4762 ≤ 0.6334 → @ 20.
        var pd = DisenoDeConfinantes.Proponer(TipoDeConfinante.Dala, 15, 20, uso, ConcretoDeCastillos, AceroG42);
        Igual("propuesta de la dala", pd.Descripcion, "6#3, E#2 @ 20 cm");

        // Puntal: Vu = 9 000, H = 250, Le = 385, tablero de 192.5: castillo 5 844.2 kg, dala 4 500 kg (6.2.2.1).
        CasiRel("componente vertical del puntal", DisenoDeConfinantes.TensionEnCastillo(9000, 250, 385), 5844.155844, 1e-9);
        Casi("componente horizontal del puntal en la dala", DisenoDeConfinantes.TensionEnDala(9000, 192.5, 385), 4500, 1e-9);
        // Con T = 12 000 kg: As = 12 000/(0.75·4 200) = 3.810 cm² > 2.85 → 6#3 = 4.275 < 4#4 = 5.067; 6#3 cabe
        // en 15×15: tres capas a (15 − 2·2.135 − 0.9525)/2 = 4.889 cm, 3.94 cm libres ≥ 2.5 (4.2.3.1).
        var conPuntal = DisenoDeConfinantes.Proponer(TipoDeConfinante.Castillo, 15, 15, uso with { TensionDelPuntal = 12000 }, ConcretoDeCastillos, AceroG42);
        CasiRel("acero requerido por el puntal = T/(0.75fy)", conPuntal.AceroRequerido, 12000 / (0.75 * 4200), 1e-12);
        Igual("y la propuesta sube a 6#3", conPuntal.Seccion.NumeroDeBarras + conPuntal.Seccion.VarillaLongitudinal.Nombre, "6#3");
        Check("4#3 con T = 12 000 kg NO cumple el puntal (6.2.2.1)",
            !DisenoDeConfinantes.Revisar(castillo with { Separacion = 19 }, uso with { TensionDelPuntal = 12000 }, ConcretoDeCastillos, AceroG42).Cumple);

        // Dimensiones: castillo de 10×15 en muro de 14 cm: bc = 10 < 12 y menor que t (6.2.1.1.b) NO cumple.
        var angosto = DisenoDeConfinantes.Revisar(castillo with { Bc = 10, Separacion = 15 }, uso, ConcretoDeCastillos, AceroG42);
        Check("castillo de 10 cm NO cumple 6.2.1.1.b", angosto.Fallas.Count(f => f.Clausula.EndsWith("6.2.1.1.b", StringComparison.Ordinal)) == 2);
        // Barra demasiado gruesa: #8 (2.54 cm) en castillo de 15: 2.54 > 2.5 NO cumple 4.2.2.1.2.
        var grueso = DisenoDeConfinantes.Revisar(castillo with { VarillaLongitudinal = CatalogoVarillas.Numero(8), Separacion = 19 }, uso, ConcretoDeCastillos, AceroG42);
        Check("#8 en castillo de 15 cm NO cumple 4.2.2.1.2", grueso.Fallas.Any(f => f.Clausula.EndsWith("4.2.2.1.2", StringComparison.Ordinal)));
        // f'c = 150 < 200 NO cumple 6.2.1.3.1.
        Check("f'c = 150 NO cumple 6.2.1.3.1", !DisenoDeConfinantes.Revisar(castillo with { Separacion = 19 }, uso, new MaterialConcreto(150), AceroG42).Cumple);
        // Empotramiento en cimiento de piedra de 35 cm: pide máx(40, Ldh = 21.2) = 40 (4.1.16.5) NO cumple.
        var anclaje = DisenoDeConfinantes.Revisar(castillo with { Separacion = 19 }, uso with { AnclajeDisponible = 35, CimientoDePiedra = true }, ConcretoDeCastillos, AceroG42);
        Check("empotramiento de 35 cm en piedra NO cumple 4.1.16.5", anclaje.Fallas.Any(f => f.Clausula.EndsWith("4.1.16.5", StringComparison.Ordinal)));

        // Borde de ventana (6.2.5.4): 6×10 con 1#3 fluye con 0.712557·4 200 = 2 992.7 ≥ 2 950 kg; con 1#2.5,
        // 0.494835·4 200 = 2 078 kg NO; externo de 10 cm en muro de 14 NO (bc ≥ t).
        Check("borde de ventana 6×10 con 1#3 cumple", DisenoDeConfinantes.ElementoDeBordeDeAbertura(6, 10, CatalogoVarillas.Numero(3).AreaCm2, AceroG42, 14, false).Cumple);
        Check("con 1#2.5 NO cumple los 2 950 kg", !DisenoDeConfinantes.ElementoDeBordeDeAbertura(6, 10, CatalogoVarillas.Numero(2.5).AreaCm2, AceroG42, 14, false).Cumple);
        Check("externo de 10 cm en muro de 14 NO cumple", !DisenoDeConfinantes.ElementoDeBordeDeAbertura(10, 10, CatalogoVarillas.Numero(3).AreaCm2, AceroG42, 14, true).Cumple);

        // Tipo II (12.4.2): castillo 12×15 en muro de 12, E#2 de 2 100 a 18 cm (1.5t) cumple y no hay H0.
        var tipoII = DisenoDeConfinantes.Revisar(castillo with { Bc = 12, Separacion = 18, SeparacionEnExtremos = 0 },
            new UsoDelConfinante(12, 250, TipoDeEstructura.TipoII), ConcretoDeCastillos, AceroG42);
        Check("castillo Tipo II 12×15 con E#2 @ 18 cumple (12.4.2.1, 12.4.2.3)", tipoII.Cumple, string.Join(" | ", tipoII.Fallas));
        Casi("en Tipo II no aplica H0 (tabla 12.1.3)", tipoII.LongitudEnExtremos, 0);

        // Castillos repartidos: L = 1 000, H = 300 → máx 400; entre 7.5 y 992.5 hay 985 → 3 tramos de 328.33.
        var pos = DisenoDeConfinantes.PosicionesDeCastillos(1000, 300, 15);
        Igual("cuatro castillos en 10 m", pos.Count, 4);
        CasiRel("el segundo en 7.5 + 985/3", pos[1], 7.5 + (985.0 / 3), 1e-12);
    }

    [Seccion(53, "Mampostería: refuerzo horizontal y malla (6.5.3, 6.5.4, 12.4.3)")]
    private static void MamposteriaRefuerzoHorizontal()
    {
        // Muro M2: tabique extruido multiperforado (fan = 0.8, maciza) de f'p = 150 con mortero I → f'm = 60
        // (tabla 2.8.1.4.2); v'm = 6 de muretes. L = 300, H = 250, t = 12, castillos 12×20 con 4#4 en 10 y 290
        // (con 4#3 el puntal no cabe: 15 000·250/280 = 13 393 kg > 0.75·2.85·4 200 = 8 978 kg, 6.2.2.1).
        // Refuerzo: 2 alambres corrugados de 4 mm, fyh = 6 000, cada 2 hiladas de 10 cm (sh = 20 cm).
        var mat = MaterialDeMamposteria.ConTablaDeLaPieza(PiezaDeMamposteria.TabiqueDeArcillaExtruido(150, 0.8), TipoDeMortero.I, 6)!;
        Casi("f'm del extruido f'p = 150 = 60 (tabla 2.8.1.4.2)", mat.Fm, 60);
        var castillo = new SeccionDeConfinante(TipoDeConfinante.Castillo, 12, 20, 4, CatalogoVarillas.Numero(4), CatalogoVarillas.Numero(2), 18, 10);
        var refuerzo = RefuerzoHorizontal.Barras(2, 0.4, 20, 6000, 1.0, 10);
        var muro = new MuroConfinado
        {
            Nombre = "M2",
            Longitud = 300,
            AlturaLibre = 250,
            Espesor = 12,
            Mamposteria = mat,
            ConcretoDeConfinantes = ConcretoDeCastillos,
            Castillos = MuroConfinado.CastillosRepartidos(300, 250, castillo),
            Refuerzo = refuerzo
        };

        // ph = 0.251327/(20·12) = 0.0010472; ph·fyh = 6.2832 ≥ 3 (6.5.3.3.1); máx = mín(0.15·60·0.8 = 7.2,
        // 0.05·1·6 000/20 = 15) = 7.2 (6.5.3.3.2); (ph·fyh)e = mín(6.2832, 0.1·60·0.8 = 4.8) = 4.8 (ec. 6.5.3.4.1.c).
        CasiRel("ph·fyh = 6.2832 kg/cm²", refuerzo.CuantiaResistente(12), 6.283185307, 1e-9);
        Casi("cuantía máxima = 7.2 (6.5.3.3.2)", refuerzo.CuantiaResistenteMaxima(mat), 7.2, 1e-12);
        Casi("(ph·fyh)e = 4.8 (ec. 6.5.3.4.1.c)", refuerzo.CuantiaResistenteEfectiva(mat, 12), 4.8, 1e-12);

        // FE: H/t = 20.8 > 20, así que 3.1.2.3.1.b: e' = 12/24 = 0.5; (1 − 1/12)[1 − (0.8·250/360)²] = 0.633745.
        // Pu = 8 800, P = 8 000. f = 1.5 − 0.5(0.8333 − 0.2)/0.8 = 1.104167; VmR = 0.7(10 800 + 2 400)·1.104167 =
        // 10 202.5 kg. k0 = 1.3 (H/L ≤ 1), k1 = 1 − 0.045·4.8 = 0.784, ηs = 0.55 (f'm = 60):
        // η = (1.3·0.784 − 1)·10 202.5/(0.7·4.8·3 600) + 0.55 = 0.566194 (ec. 6.5.3.4.1.d);
        // VsR = 0.7·0.566194·4.8·3 600 = 6 848.69 kg; VR = 17 051.19 kg.
        var r = RevisionDeMuros.Revisar(muro, new[] { new CombinacionDeMuro("1.1(CM+CVa)+SX", 8800, 15000, 2.5e6) });
        var c = r.Combinaciones[0];
        CasiRel("FE por la ec. 3.1.2.3.1 (H/t > 20)", c.FE, 0.633744856, 1e-8);
        CasiRel("PR = 0.6·FE(60·3 600 + 2·5.06707·4 200)", c.PR, 98317.945555, 1e-8);
        CasiRel("MR = 0.8·5.06707·4 200·280 + 0.3·8 800·290 (6.4.2.2.1.a)", c.Flexion.MR, 5532703.963349, 1e-9);
        CasiRel("puntal en los castillos: 15 000·250/280 = 13 393 ≤ 15 961 kg", r.TensionDelPuntalEnCastillos, 15000.0 * 250 / 280, 1e-12);
        CasiRel("VmR del muro M2", c.VmR, 10202.5, 1e-12);
        CasiRel("η (ec. 6.5.3.4.1.d)", c.Eta, 0.566194444, 1e-8);
        CasiRel("VsR = FR·η(ph·fyh)e·AT (ec. 6.5.3.4.1.a)", c.VsR, 6848.688, 1e-9);
        Check("con refuerzo resiste Vu = 15 000 ≤ 17 051 kg", r.Cumple, string.Join(" | ", r.Fallas));
        Check("sin refuerzo, Vu = 15 000 > 10 202 NO cumple",
            !RevisionDeMuros.Revisar(muro with { Refuerzo = null }, new[] { new CombinacionDeMuro("SX", 8800, 15000, 2.5e6) }).Cumple);

        // Anclaje del alambre de 4 mm en el castillo: Ldh = máx(0.075·6 000/√200·0.4 = 12.7, 3.2, 15) = 15 cm;
        // con hc = 20 hay 20 − 1.5 = 18.5 cm; con castillos de 15 solo 13.5 cm: NO cumple (4.2.6.2.5).
        var castillo15 = castillo with { Hc = 15, SeparacionEnExtremos = 7.5 };
        var r15 = RevisionDeMuros.Revisar(muro with { Castillos = MuroConfinado.CastillosRepartidos(300, 250, castillo15) },
            new[] { new CombinacionDeMuro("SX", 8800, 15000, 2.5e6) });
        Check("alambre en castillo de 15 cm: Ldh = 15 > 13.5 NO cumple (4.2.6.2.5)", r15.Fallas.Any(f => f.Clausula.EndsWith("4.2.6.2.5", StringComparison.Ordinal)));

        // Tabique rojo (f'm·fan = 20): el máximo de ph·fyh es 3 = el mínimo (6.5.3.3.2): 2 alambres de 4 mm a 20 cm
        // dan 0.251327/(20·14)·6 000 = 5.386 > 3 → NO cumple el máximo, y se avisa.
        var rojo = RevisionDeMuros.Revisar(MuroM1(refuerzo: RefuerzoHorizontal.Barras(2, 0.4, 20, 6000)), new[] { new CombinacionDeMuro("SX", 11000, 9000, 1.8e6) });
        Check("tabique rojo con refuerzo: máximo = mínimo = 3 NO cumple (6.5.3.3.2)", rojo.Fallas.Any(f => f.Clausula.EndsWith("6.5.3.3.2", StringComparison.Ordinal)));
        Check("y se avisa del comentario a 6.5.3.4", rojo.Avisos.Any(a => a.Contains("coincide con el mínimo")));

        // Escalerilla: no cuenta (6.5.3.1.2): VsR = 0 y la revisión no cumple.
        var escalerilla = RevisionDeMuros.Revisar(muro with { Refuerzo = refuerzo with { Escalerilla = true } }, new[] { new CombinacionDeMuro("SX", 8800, 15000, 2.5e6) });
        Check("escalerilla: VsR = 0 y NO cumple 6.5.3.1.2", escalerilla.Combinaciones[0].VsR == 0 && escalerilla.Fallas.Any(f => f.Clausula.EndsWith("6.5.3.1.2", StringComparison.Ordinal)));

        // v'm = 10 obliga a refuerzo horizontal (6.5.2.2).
        var fuerte = RevisionDeMuros.Revisar(muro with { Refuerzo = null, Mamposteria = mat with { Vm = 10 } }, new[] { new CombinacionDeMuro("SX", 8800, 1000, 1e5) });
        Check("v'm = 10 sin refuerzo horizontal NO cumple 6.5.2.2", fuerte.Fallas.Any(f => f.Clausula.EndsWith("6.5.2.2", StringComparison.Ordinal)));

        // Malla 6×6-10/10 (0.61 cm²/m, alambre 3.43 mm, fyh = 5 000) en una cara: ph·fyh = 0.61/(100·12)·5 000 =
        // 2.5417 ≥ 2.5 y ≤ 0.15·60·0.8 = 7.2 (6.5.4.2.4); ηs = 0.5 (6.5.4.3.3); k1 = 1 − 0.045·2.5417 = 0.885625;
        // η = (1.3·0.885625 − 1)·10 202.5/(0.7·2.5417·3 600) + 0.5 = 0.741025; VsR = 0.7·η·2.5417·3 600 = 4 746.27.
        var malla = RefuerzoHorizontal.Malla(0.61, 15.24, 5000, 0.343);
        var rm = RevisionDeMuros.Revisar(muro with { Refuerzo = malla }, new[] { new CombinacionDeMuro("SX", 8800, 14000, 2.5e6) });
        CasiRel("ph·fyh de la malla", malla.CuantiaResistente(12), 2.541666667, 1e-9);
        CasiRel("VsR de la malla (6.5.4.3)", rm.Combinaciones[0].VsR, 4746.26578, 1e-8);
        Check("muro con malla cumple con Vu = 14 000 ≤ 14 948.8", rm.Cumple, string.Join(" | ", rm.Fallas));
        Check("la misma malla en un muro de 14 cm: 2.18 < 2.5 NO cumple 6.5.4.2.4",
            malla.CuantiaResistente(14) < 2.5 && malla.CuantiaResistenteEfectiva(mat, 14) == 0);

        // Tipo II (12.4.3): tabique artesanal, f'm = 15, v'm = 2; L = 300, t = 12; sin f: VmR = 0.7(0.5·2·3 600 +
        // 0.3·6 000) = 3 780 kg (ec. 12.4.3.2.1). Con un refuerzo de ph·fyh = 3 exactos (0.12 cm² a 20 cm, fyh =
        // 6 000): VsR = FR·AT = 0.7·3 600 = 2 520 kg en piezas macizas (ec. 12.4.3.3.2.b).
        var tipoII = MaterialDeMamposteria.TipoII(PiezaDeMamposteria.TabiqueDeArcillaArtesanal(60), TipoDeMortero.I)!;
        var muroII = muro with
        {
            Mamposteria = tipoII,
            Estructura = TipoDeEstructura.TipoII,
            Refuerzo = new RefuerzoHorizontal(TipoDeRefuerzoHorizontal.BarrasEnJuntas, 0.12, 20, 6000, 0.39)
        };
        var rII = RevisionDeMuros.Revisar(muroII, new[] { new CombinacionDeMuro("SX", 6600, 6000, 1e6) }).Combinaciones[0];
        Casi("Tipo II: VmR sin f = 3 780 kg (12.4.3.2.1)", rII.VmR, 3780, 1e-9);
        Casi("Tipo II: VsR = FR·AT con piezas macizas (12.4.3.3.2.b)", rII.VsR, 2520, 1e-9);
        Check("Tipo II: Vu = 6 000 ≤ 6 300 cumple", rII.Revisiones.Single(x => x.Concepto.StartsWith("Fuerza", StringComparison.Ordinal)).Cumple);
    }

    [Seccion(54, "Mampostería: entrepiso y distorsiones (4.1.10–4.1.14, NTC-Sismo 1.7 y 4.3.3)")]
    private static void MamposteriaEntrepiso()
    {
        // Tres muros de tabique rojo de 14 cm en X: 400, 300 y 150 cm → ΣAT = 5 600 + 4 200 + 2 100 = 11 900 cm².
        // Todos los muros del entrepiso (X e Y) suman 25 000 cm² y pesan W = 60 000 kg: σi = 2.4 kg/cm² ≤
        // 3.33·3.5 = 11.66. VRi = 0.7(0.5·3.5 + 0.3·2.4)·11 900 = 20 575.1 kg (ec. 4.1.12.1).
        var muros = new[] { MuroM1(400), MuroM1(300, nombre: "M2"), MuroM1(150, nombre: "M3") };
        var e = new EntrepisoDeMamposteria
        {
            Nombre = "PB",
            Muros = muros,
            AreaDeTodosLosMuros = 25000,
            PesoTotal = 60000,
            CortanteDeDiseno = 22000,
            Niveles = 2,
            FactorRPrima = SobreResistencia.R(SobreResistencia.R0(2, true), SobreResistencia.K1(true, mamposteria: true), 0.15, 0.5),
            AlturaDeEntrepiso = 270,
            DesplazamientoRelativo = 0.25
        };
        var r = RevisionDeEntrepisos.Revisar(e);
        Casi("σi = W/ΣAT = 2.4 kg/cm²", r.EsfuerzoPromedio, 2.4, 1e-12);
        CasiRel("VRi = 20 575.1 kg (ec. 4.1.12.1)", r.ResistenciaDelEntrepiso, 20575.1, 1e-9);

        // Sistema: piezas macizas sin refuerzo horizontal → Q = 2, γSV = 0.005 (tabla 4.3.3). R = k1R0 + k2 con
        // R0 = 2, k1 = 1, k2 = 0.5(1 − √(0.15/0.5)) = 0.226139 → R' = 2.226139 (3.3). γli = 0.25·1.1·2·2.226139/270 =
        // 0.0045347 ≤ 0.005 (4.1.14.1, con FC = 1.1 por NTC-Sismo 1.7).
        Igual("sistema deducido: confinada maciza", r.Factores.Q, 2.0);
        CasiRel("γli = Δ·FC·Q·R'/h", r.DistorsionInelastica, 0.004534727025, 1e-9);
        Check("el entrepiso cumple: 0.8·22 000 = 17 600 ≤ 20 575 y γ ≤ 0.005", r.Cumple, string.Join(" | ", r.Fallas));

        // NO CUMPLE: Vui = 27 000 → 0.8Vui = 21 600 > 20 575 (4.1.10.1).
        Check("Vui = 27 000 NO cumple 4.1.10.1", !RevisionDeEntrepisos.Revisar(e with { CortanteDeDiseno = 27000 }).Cumple);
        // Grupo A: γSV ≤ 0.004 (NTC-Sismo 4.2.k): 0.00453 > 0.004 NO cumple, y pide refuerzo horizontal en todos.
        var grupoA = RevisionDeEntrepisos.Revisar(e with { GrupoA = true, DesplazamientoOcupacionInmediata = 0.04 });
        Casi("grupo A: γSV = 0.004", grupoA.DistorsionLimite, 0.004);
        Igual("grupo A: fallan la distorsión y el refuerzo horizontal", grupoA.Fallas.Count(), 2);
        // Ocupación Inmediata: 0.04·1.1·0.75·2.226139/270 = 0.00027208 ≤ 0.0015 (1.7, ec. 3.3.2b).
        CasiRel("γ de Ocupación Inmediata", grupoA.Revisiones.Single(x => x.Concepto.StartsWith("Distorsión de Ocupación", StringComparison.Ordinal)).Valor,
            0.000272083621, 1e-8);

        // Muros de concreto (4.1.12.4): ΣVR = 10 000 kg con α = 0.8 → VRi = 20 575.1 + 8 000 = 28 575.1.
        CasiRel("con muros de concreto, α = 0.8 (comentario a 4.1.12)",
            RevisionDeEntrepisos.Revisar(e with { ResistenciaDeMurosDeConcreto = 10000 }).ResistenciaDelEntrepiso, 28575.1, 1e-9);
        // Vigueta y bovedilla, σ por muro 3, 2 y 1 (4.1.12.2): 0.7[(1.75 + 0.9)5 600 + (1.75 + 0.6)4 200 + (1.75 + 0.3)2 100] = 20 310.5.
        CasiRel("σ muro por muro (4.1.12.2)",
            RevisionDeEntrepisos.Revisar(e with { EsfuerzosPorMuro = new[] { 3.0, 2.0, 1.0 } }).ResistenciaDelEntrepiso, 20310.5, 1e-9);
        // σi = 600 000/25 000 = 24 > 3.33·3.5 = 11.655: VRi = 0.7(1.75 + 0.3·11.655)·11 900 = 43 703.3 kg.
        CasiRel("σi con tope de 3.33v'm", RevisionDeEntrepisos.Revisar(e with { PesoTotal = 600000 }).ResistenciaDelEntrepiso, 43703.345, 1e-9);

        // Con un muro reforzado (el M2 de la sección 53) y uno sin refuerzo, σ = 50 000/20 000 = 2.5:
        // M1: 0.7(1.75 + 0.75)·5 600 = 9 800; M2: k0k1·0.7(3 + 0.75)·3 600 + 0.7·0.55·4.8·3 600 =
        // 1.0192·9 450 + 6 652.8 = 16 284.24; VRi = 26 084.24 kg. Sistema: no todos reforzados → sin refuerzo horizontal.
        var reforzado = new MuroConfinado
        {
            Longitud = 300,
            AlturaLibre = 250,
            Espesor = 12,
            Mamposteria = MaterialDeMamposteria.ConTablaDeLaPieza(PiezaDeMamposteria.TabiqueDeArcillaExtruido(150, 0.8), TipoDeMortero.I, 6)!,
            ConcretoDeConfinantes = ConcretoDeCastillos,
            Castillos = MuroConfinado.CastillosRepartidos(300, 250, Castillo15() with { Bc = 12, Hc = 20 }),
            Refuerzo = RefuerzoHorizontal.Barras(2, 0.4, 20, 6000, 1.0, 10)
        };
        var mixto = RevisionDeEntrepisos.Revisar(e with { Muros = new[] { MuroM1(400), reforzado }, AreaDeTodosLosMuros = 20000, PesoTotal = 50000 });
        CasiRel("VRi con un muro reforzado (ec. 4.1.12.1)", mixto.ResistenciaDelEntrepiso, 26084.24, 1e-9);
        Igual("no todos llevan refuerzo: sistema sin refuerzo horizontal", RevisionDeEntrepisos.SistemaDe(new[] { MuroM1(400), reforzado }), SistemaDeMamposteria.ConfinadaMaciza);
        Igual("todos reforzados: con refuerzo horizontal (γSV = 0.010)", FactoresSismicos.Mamposteria(RevisionDeEntrepisos.SistemaDe(new[] { reforzado })).GammaSV, 0.010);
    }

    [Seccion(55, "Mampostería: método simplificado de Tipo II con FAE (12.3.2.4)")]
    private static void MamposteriaMetodoSimplificado()
    {
        // FAE = (1.33L/H)² ≤ 1 (ec. 12.3.2.4.2.a): L = 400 → 2.128² > 1 → 1; L = 150 → 0.798² = 0.636804.
        Casi("FAE de un muro largo = 1", RevisionDeEntrepisos.FactorDeAreaEfectiva(400, 250), 1);
        CasiRel("FAE de un muro de 1.5 m = 0.636804", RevisionDeEntrepisos.FactorDeAreaEfectiva(150, 250), 0.636804, 1e-12);

        // Tres muros Tipo II de 12 cm (f'm = 15, v'm = 2): AE = 4 800, 3 600 y 0.636804·1 800 = 1 146.25 →
        // ΣAE = 9 546.25. Con Vu,j = 8 000 kg: Vu,i = 4 022.52, 3 016.89 y 960.58 kg (ec. 12.3.2.4.2.b).
        // VmR (12.4.3.2.1) con P = 8 000, 6 000 y 3 000: 0.7(4 800 + 2 400) = 5 040, 0.7(3 600 + 1 800) = 3 780,
        // 0.7(1 800 + 900) = 1 890 kg: todos cumplen.
        var tipoII = MaterialDeMamposteria.TipoII(PiezaDeMamposteria.TabiqueDeArcillaArtesanal(60), TipoDeMortero.I)!;
        MuroConfinado Muro(double l) => MuroM1(l, Castillo15() with { Bc = 12 }, estructura: TipoDeEstructura.TipoII, material: tipoII) with { Espesor = 12 };
        var e = new EntrepisoTipoII
        {
            Nombre = "PB",
            Muros = new[]
            {
                new MuroDelMetodoSimplificado(Muro(400), 0, 8000),
                new MuroDelMetodoSimplificado(Muro(300), 800, 6000),
                new MuroDelMetodoSimplificado(Muro(150), 400, 3000)
            },
            CortanteDeDiseno = 8000,
            CentroDeCortante = 400,
            DimensionEnPlanta = 800,
            DimensionMayor = 1000,
            DimensionMenor = 800,
            AlturaTotal = 550,
            Niveles = 2
        };
        var r = RevisionDeEntrepisos.MetodoSimplificado(e);
        CasiRel("Vu del muro largo = 8 000·4 800/9 546.25", r.CortantePorMuro[0], 4022.523113, 1e-8);
        CasiRel("Vu del muro corto con FAE", r.CortantePorMuro[2], 960.584553, 1e-8);
        Casi("VmR del muro de 4 m sin f = 5 040 kg", r.ResistenciaPorMuro[0], 5040, 1e-9);
        // es = |4 800(0 − 400) + 3 600(800 − 400) + 0|/9 546.25 = 480 000/9 546.25 = 50.28 cm ≤ 0.1·800 = 80 cm.
        CasiRel("excentricidad torsional es (12.3.2.4.2.b)", r.Excentricidad, 50.281539, 1e-7);
        Check("el entrepiso Tipo II cumple con Vu,j = 8 000 kg", r.Cumple, string.Join(" | ", r.Fallas));

        // NO CUMPLE: Vu,j = 12 000 kg → 6 033.8 > 5 040 y 4 525.3 > 3 780; y con 3 niveles falla 12.3.2.4.2.f.
        var malo = RevisionDeEntrepisos.MetodoSimplificado(e with { CortanteDeDiseno = 12000, Niveles = 3 });
        Igual("con 12 000 kg y 3 niveles fallan dos muros y los niveles", malo.Fallas.Count(), 3);
        // Planta de 2 000 × 800: 2.5 > 2 NO cumple 12.3.2.4.2.d.
        Check("planta 2 000 × 800 NO cumple 12.3.2.4.2.d",
            RevisionDeEntrepisos.MetodoSimplificado(e with { DimensionMayor = 2000 }).Fallas.Any(f => f.Clausula.EndsWith("12.3.2.4.2.d", StringComparison.Ordinal)));
    }

    [Seccion(56, "Mampostería: cimiento corrido de piedra (9.3, 9.4)")]
    private static void MamposteriaCimientoDePiedra()
    {
        // Cimiento simétrico de corona 30, base 80 y altura 60 cm, piedra de 2 200 kg/m³: escarpio 60/25 = 2.4 ≥ 1.5
        // (9.4.1); área 55·60 = 3 300 cm² → 726 kg/m. Muro de 4 000 kg/m de servicio con FC = 1.3: Pu = 5 200 kg/m
        // ≤ PR = 20·(30·100) = 60 000 kg (ec. 9.3.2.1, altura/espesor medio = 1.09 ≤ 5). Presión de diseño
        // (5 200 + 1.3·726)/0.80 = 7 679.75 kg/m² ≤ 10 000 kg/m² de la NTC-Cimentaciones.
        var c = new CimientoDePiedra(30, 80, 60, false, 2200);
        Casi("pendiente del escarpio = 2.4", c.Pendiente, 2.4, 1e-12);
        Casi("peso propio = 726 kg/m", c.PesoPorMetro, 726, 1e-9);
        var r = RevisionDeCimientos.Revisar(c, new CargasDelCimiento(4000, 1.3, 10000));
        Casi("PR de la corona = 60 000 kg (9.3.2.1)", r.Revisiones[1].Limite, 60000, 1e-9);
        Casi("presión de diseño en el terreno", r.Revisiones[2].Valor, 7679.75, 1e-9);
        Check("el cimiento cumple", r.Cumple, string.Join(" | ", r.Fallas));
        Check("con 7 000 kg/m² de resistencia del terreno NO cumple", !RevisionDeCimientos.Revisar(c, new CargasDelCimiento(4000, 1.3, 7000)).Cumple);

        // Escarpio de 45/35 = 1.29 < 1.5 NO cumple 9.4.1.
        Check("escarpio 1.29 NO cumple 9.4.1", !RevisionDeCimientos.Revisar(new CimientoDePiedra(30, 100, 45, false, 2200), new CargasDelCimiento(4000, 1.3, 10000)).Cumple);

        // Lindero de corona 30, base 60 y altura 60 (escarpio 60/30 = 2): 2 700 cm² → 594 kg/m. Con 1 500 kg/m de
        // servicio la presión de contacto es (1 500 + 594)/0.6 = 3 490 kg/m² → claro máximo 6 m (tabla 9.4.3).
        var lindero = new CimientoDePiedra(30, 60, 60, true, 2200);
        Casi("tabla 9.4.3 con 3 490 kg/m² → 6 m", RevisionDeCimientos.ClaroMaximoSinTorsion((1500 + 594) / 0.6) ?? -1, 6.0);
        Check("claro de 5.5 m cumple", RevisionDeCimientos.Revisar(lindero, new CargasDelCimiento(1500, 1.3, 10000, 0, 5.5)).Cumple);
        Check("claro de 7 m NO cumple 9.4.3", !RevisionDeCimientos.Revisar(lindero, new CargasDelCimiento(1500, 1.3, 10000, 0, 7)).Cumple);
        Check("más de 5 000 kg/m²: la tabla no da claro y hay que revisar torsión", RevisionDeCimientos.ClaroMaximoSinTorsion(7656) is null);
    }
}
