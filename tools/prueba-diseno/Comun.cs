using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Sismo;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  LO COMÚN: materiales, varillas, FR, flexión, cortante, desarrollo y lo de la NTC-Sismo que usan
//  los elementos. Cada número esperado está hecho a mano con la ecuación que se cita.
// ============================================================================

internal static partial class Programa
{
    [Seccion(10, "Común: materiales, varillas y factores de resistencia")]
    private static void MaterialesYFactores()
    {
        var c250 = new MaterialConcreto(250);
        Casi("f''c = 0.85 f'c (3.6.1.e)", c250.Fcpp, 212.5);
        Casi("β1 = 0.85 hasta 300 kg/cm² (ec. 3.6.1)", c250.Beta1, 0.85);
        Casi("β1 = 1.05 − 350/1 400 = 0.80", new MaterialConcreto(350).Beta1, 0.80, 1e-12);
        Casi("β1 nunca menos de 0.65", new MaterialConcreto(700).Beta1, 0.65);
        CasiRel("Ec clase 1A caliza = 14 000√f'c (tabla 2.2.1)", c250.Ec, 14000 * Math.Sqrt(250), 1e-12);
        CasiRel("Ec clase 1A basalto = 11 000√f'c", new MaterialConcreto(250, Agregado: AgregadoGrueso.Basaltico).Ec, 11000 * Math.Sqrt(250), 1e-12);
        CasiRel("Ec clase 1B caliza = 8 500√f'c + 110 000", new MaterialConcreto(500).Ec, (8500 * Math.Sqrt(500)) + 110000, 1e-12);
        CasiRel("Ec clase 2 = 8 000√f'c", new MaterialConcreto(200, ClaseConcreto.Clase2).Ec, 8000 * Math.Sqrt(200), 1e-12);
        Casi("√f'c de desarrollo no pasa de √700 (14.4.1.4)", new MaterialConcreto(800).RaizFcDesarrollo, Math.Sqrt(700), 1e-12);

        var g42 = new MaterialAcero();
        Casi("εty del Grado 42 = 0.002 (3.8.2.4)", g42.Ety, 0.002);
        Casi("εty de otros grados = fy/Es", new MaterialAcero(5600).Ety, 5600 / 2e6, 1e-15);

        Casi("FR controlada por tensión = 0.90", FactoresDeResistencia.Flexocompresion(0.006, 0.002), 0.90);
        Casi("FR controlada por compresión con estribos = 0.65", FactoresDeResistencia.Flexocompresion(0.001, 0.002), 0.65);
        Casi("FR con zunchos = 0.75", FactoresDeResistencia.Flexocompresion(0.0, 0.002, zunchos: true), 0.75);
        Casi("FR en transición: 0.65 + 0.25(0.0035 − 0.002)/0.003 = 0.775", FactoresDeResistencia.Flexocompresion(0.0035, 0.002), 0.775, 1e-12);
        Casi("FR en transición con zunchos: 0.75 + 0.15·0.5 = 0.825", FactoresDeResistencia.Flexocompresion(0.0035, 0.002, true), 0.825, 1e-12);
        Casi("FR de cortante y torsión = 0.75 (tabla 3.8.2.1)", FactoresDeResistencia.Cortante, 0.75);

        var v4 = CatalogoVarillas.Por("4")!;
        Casi("#4 = 4/8\" = 1.27 cm", v4.DiametroCm, 1.27, 1e-12);
        CasiRel("área del #4 = π·1.27²/4 = 1.267 cm²", v4.AreaCm2, 1.2667686, 1e-6);
        Igual("«No. 5» se lee como #5", CatalogoVarillas.Por("No. 5")?.Nombre, "#5");
        Igual("«#2.5» se lee", CatalogoVarillas.Por("#2.5")?.Nombre, "#2.5");
        Check("«#7» no es del catálogo mexicano: no se inventa", CatalogoVarillas.Por("#7") is null);
        Check("los mismos números que la tabla de la aplicación (#2 a #12)",
            string.Join(",", CatalogoVarillas.Todas.Select(v => v.Nombre)) == "#2,#2.5,#3,#4,#5,#6,#8,#10,#12");
    }

    [Seccion(11, "Común: flexión (5.2)")]
    private static void FlexionBase()
    {
        var c = new MaterialConcreto(250);
        var a = new MaterialAcero();

        // 30×60 con d = 55 y 3#8 (As = 15.20 cm²). A mano: a = As·fy/(f''c·b) = 10.015 cm,
        // c = a/0.85 = 11.78, εt = 0.003(55 − 11.78)/11.78 = 0.0110 → FR = 0.9,
        // Mn = As·fy(d − a/2) = 3 191 521 kg-cm.
        var s = SeccionDeViga.Rectangular(30, 60);
        var as3 = 3 * CatalogoVarillas.Numero(8).AreaCm2;
        var r = Flexion.Resistencia(s, new[] { new CapaDeAcero(as3, 55) }, c, a);
        var aEsp = as3 * 4200 / (212.5 * 30);
        CasiRel("a = As·fy/(f''c·b)", r.A, aEsp, 1e-6);
        CasiRel("Mn = As·fy(d − a/2)", r.Mn, as3 * 4200 * (55 - (aEsp / 2)), 1e-6);
        Casi("controlada por tensión: FR = 0.9", r.FR, 0.9);
        CasiRel("igual a la ec. 5.2.2.1.1.1.a", r.MR, Flexion.MomentoResistenteSimple(30, 55, as3, c, a), 1e-6);

        var asReq = Flexion.AceroRequerido(r.MR, s, 55, c, a);
        CasiRel("el As para ese MR vuelve a dar 3#8", asReq ?? -1, as3, 1e-6);
        CasiRel("la fórmula cerrada da lo mismo", Flexion.AceroRequeridoSimple(r.MR, 30, 55, c, a) ?? -1, as3, 1e-6);

        // ρb = (212.5/4200)(6000·0.85/10200) = 0.025298 (ec. 5.2.1.3.1).
        CasiRel("ρ balanceada (ec. 5.2.1.3.1)", Flexion.CuantiaBalanceada(c, a), 212.5 / 4200 * (6000 * 0.85 / 10200), 1e-9);

        Check("un momento que no cabe sin acero de compresión da null",
            Flexion.AceroRequerido(60e5, s, 55, c, a) is null);

        // Con acero de compresión 2#5 a 5 cm: compatibilidad de deformaciones.
        var conComp = Flexion.Resistencia(s, new[] { new CapaDeAcero(as3, 55), new CapaDeAcero(2 * CatalogoVarillas.Numero(5).AreaCm2, 5) }, c, a);
        Check("con acero de compresión el eje neutro sube", conComp.C < r.C);
        Check("y el momento no baja", conComp.Mn >= r.Mn * 0.999);

        // Viga T: patín de 100×12 sobre alma de 30, mismo acero. El bloque cabe en el patín:
        // a = As·fy/(f''c·bf) = 3.0 cm < 12.
        var t = new SeccionDeViga(30, 60, 100, 12);
        var rt = Flexion.Resistencia(t, new[] { new CapaDeAcero(as3, 55) }, c, a);
        CasiRel("en la T con el bloque en el patín, a usa bf (5.2.2.1.3.1)", rt.A, as3 * 4200 / (212.5 * 100), 1e-6);
        CasiRel("ancho efectivo: 30 + 2·mín(8·12, 200/2, 600/8)", Flexion.AnchoEfectivoDelPatin(30, 12, 200, 600, true), 30 + (2 * 75), 1e-12);
    }

    [Seccion(12, "Común: cortante en una dirección (5.5)")]
    private static void CortanteBase()
    {
        var c = new MaterialConcreto(250);

        // 30×60, d = 55, ρ = 15.2/1650: 0.5√250·30·55 = 13 043 kg; 2ρ^(1/3)√250·bd = 10 941 kg.
        var rho = 3 * CatalogoVarillas.Numero(8).AreaCm2 / (30 * 55);
        var vc = CortanteUnaDireccion.ConRefuerzoMinimo(c, 30, 55, rho);
        CasiRel("Vc = 0.5λ√f'c·bw·d, la mayor de las dos (5.5.3.1.1.a)", vc.Vc, 0.5 * Math.Sqrt(250) * 30 * 55, 1e-9);
        CasiRel("VcR = 0.75·Vc", vc.VcR, 0.75 * 0.5 * Math.Sqrt(250) * 30 * 55, 1e-9);

        var conAxial = CortanteUnaDireccion.ConRefuerzoMinimo(c, 30, 55, rho, pu: 60000, ag: 30 * 60);
        CasiRel("la compresión suma Pu/6Ag·bw·d", conAxial.Vc - vc.Vc, 60000 / (6.0 * 1800) * 30 * 55, 1e-9);
        var c200 = new MaterialConcreto(200);
        var mucha = CortanteUnaDireccion.ConRefuerzoMinimo(c200, 30, 55, rho, pu: 1e7, ag: 30 * 60);
        CasiRel("Pu/6Ag no pasa de 0.05 f'c (5.5.3.1.2.b)", mucha.Vc, ((0.5 * Math.Sqrt(200)) + (0.05 * 200)) * 30 * 55, 1e-9);
        var tope = CortanteUnaDireccion.ConRefuerzoMinimo(c, 30, 55, rho, pu: 1e7, ag: 30 * 60);
        CasiRel("y Vc no pasa de 1.25√f'c·bw·d (5.5.3.1.2.a)", tope.Vc, 1.25 * Math.Sqrt(250) * 30 * 55, 1e-9);

        // Zapata de 60 cm de peralte útil: λs = √(2/(1 + 0.04·60)) = 0.7670.
        Casi("λs = √(2/(1 + 0.04d)) (ec. 5.5.3.2.1.b)", CortanteUnaDireccion.FactorDeTamano(60), Math.Sqrt(2 / 3.4), 1e-12);
        Casi("λs no pasa de 1 en peraltes chicos", CortanteUnaDireccion.FactorDeTamano(10), 1.0);
        var zap = CortanteUnaDireccion.SinRefuerzo(c, 100, 60, 0.002);
        CasiRel("Vc sin refuerzo = 2λs·ρ^(1/3)·√f'c·bw·d", zap.Vc, 2 * Math.Sqrt(2 / 3.4) * Math.Cbrt(0.002) * Math.Sqrt(250) * 6000, 1e-9);

        var vs = CortanteUnaDireccion.Vs(2 * CatalogoVarillas.Numero(3).AreaCm2, 4200, 55, 15);
        CasiRel("Vs = Av·fyt·d/s (ec. 5.5.3.6.1.b)", vs, 2 * CatalogoVarillas.Numero(3).AreaCm2 * 4200 * 55 / 15, 1e-12);
        var lim = CortanteUnaDireccion.LimiteDeLaSeccion(40000, vc.Vc, c, 30, 55);
        CasiRel("límite de la sección: FR(Vc + 2.2√f'c·bw·d) (ec. 5.5.2.2)", lim.Limite, 0.75 * (vc.Vc + (2.2 * Math.Sqrt(250) * 1650)), 1e-9);
        Check("40 t caben en la sección", lim.Cumple);
        CasiRel("T con patín en compresión: bw·d + t² (5.5.2.1)", CortanteUnaDireccion.AreaEfectiva(30, 55, 12, true), 1650 + 144, 1e-12);
    }

    [Seccion(13, "Común: desarrollo, traslapes y dobleces (capítulo 14)")]
    private static void DesarrolloBase()
    {
        var c = new MaterialConcreto(250);
        var a = new MaterialAcero();
        var v5 = CatalogoVarillas.Numero(5);
        var v8 = CatalogoVarillas.Numero(8);
        var raiz = Math.Sqrt(250);

        // Tabla 14.4.2.4: #5 → fy/(6.6√f'c)·db = 40.25·1.5875 = 63.9 cm.
        CasiRel("Ld del #5 inferior = fy/(6.6√f'c)·db", Desarrollo.Tension(v5, c, a), 4200 / (6.6 * raiz) * v5.DiametroCm, 1e-12);
        CasiRel("barra superior: ×1.3 (ψp)", Desarrollo.Tension(v5, c, a, CondicionDeAnclaje.Superior), 1.3 * 4200 / (6.6 * raiz) * v5.DiametroCm, 1e-12);
        CasiRel("#8: fy/(5.3√f'c)·db", Desarrollo.Tension(v8, c, a), 4200 / (5.3 * raiz) * v8.DiametroCm, 1e-12);
        CasiRel("otros casos del #8: fy/(3.5√f'c)·db", Desarrollo.Tension(v8, c, a, new CondicionDeAnclaje(SeparacionYRecubrimientoAmplios: false)), 4200 / (3.5 * raiz) * v8.DiametroCm, 1e-12);
        Casi("nunca menos de 30 cm (14.4.2.1.b)", Desarrollo.Tension(CatalogoVarillas.Numero(3), new MaterialConcreto(700), a), 30);
        Check("ψp·ψe no pasa de 1.7", Desarrollo.Tension(v5, c, a, new CondicionDeAnclaje(BarraSuperior: true, Epoxica: true, EpoxicaConPocoRecubrimiento: true))
                                   <= (1.7 * 4200 / (6.6 * raiz) * v5.DiametroCm) + 1e-9);

        CasiRel("Ldh del #5 = 0.075fy/√f'c·db (14.4.3.1)", Desarrollo.Gancho(v5, c, a), 0.075 * 4200 / raiz * v5.DiametroCm, 1e-12);
        CasiRel("con recubrimiento amplio ×0.7", Desarrollo.Gancho(v5, c, a, recubrimientoAmplio: true), Math.Max(0.7 * 0.075 * 4200 / raiz * v5.DiametroCm, 15), 1e-12);
        Casi("Ldh nunca menos de 15 cm", Desarrollo.Gancho(CatalogoVarillas.Numero(3), new MaterialConcreto(700), a, true, true), 15);

        CasiRel("Ldc del #5 = 0.075fy/√f'c·db (14.4.9.2.a)", Desarrollo.Compresion(v5, c, a), 0.075 * 4200 / raiz * v5.DiametroCm, 1e-12);
        CasiRel("traslape a compresión del #5 = 0.0073·fy·db (14.5.5.1.a)", Desarrollo.TraslapeCompresion(v5, c, a), 0.0073 * 4200 * v5.DiametroCm, 1e-12);
        CasiRel("traslape a tensión clase B = 1.3Ld", Desarrollo.TraslapeTension(v5, c, a), 1.3 * Desarrollo.Tension(v5, c, a), 1e-12);
        Check("clase A solo con el doble del acero y la mitad traslapada", Desarrollo.EsClaseA(10, 4.9, 0.5) && !Desarrollo.EsClaseA(10, 5.1, 0.5) && !Desarrollo.EsClaseA(10, 4, 1.0));
        Check("el #12 no aparece con su número en la tabla 14.4.2.4", Desarrollo.FueraDeLaTabla(CatalogoVarillas.Numero(12)) && !Desarrollo.FueraDeLaTabla(v8));

        var d90 = DoblecesYSeparaciones.Longitudinal(v8, 90);
        CasiRel("doblez a 90° del #8: 6db interior y 12db recto (tabla 14.3.1)", d90.DiametroInterior + d90.TramoRecto, 18 * v8.DiametroCm, 1e-12);
        var e135 = DoblecesYSeparaciones.Estribo(CatalogoVarillas.Numero(3), 135);
        Casi("estribo #3 a 135°: tramo recto el mayor de 6db y 8 cm (tabla 14.3.2)", e135.TramoRecto, 8.0);
        Casi("separación libre en vigas: el mayor de 2.5 cm, db y 1.5 agregado", DoblecesYSeparaciones.LibreEnUnaCapa(2.54, 2.0), 3.0);
        Casi("en columnas: el mayor de 1.5db, 1.5 agregado y 4 cm", DoblecesYSeparaciones.LibreEnColumnas(2.54), 4.0);
    }

    [Seccion(14, "Común: NTC-Sismo (Q, R y distorsiones)")]
    private static void SismoBase()
    {
        var marcosAlta = FactoresSismicos.Concreto(SistemaDeConcreto.Marcos, Ductilidad.Alta)!;
        Check("marcos de ductilidad alta: Q = 4, γSV = 0.030 (tabla 4.3.1)", marcosAlta.Q == 4 && Math.Abs(marcosAlta.GammaSV - 0.030) < 1e-12);
        var murosMedia = FactoresSismicos.Concreto(SistemaDeConcreto.Muros, Ductilidad.Media)!;
        Check("muros de ductilidad media: Q = 3, γSV = 0.015", murosMedia.Q == 3 && Math.Abs(murosMedia.GammaSV - 0.015) < 1e-12);
        Check("columnas en voladizo de ductilidad alta no existen en la tabla", FactoresSismicos.Concreto(SistemaDeConcreto.ColumnasEnVoladizo, Ductilidad.Alta) is null);

        var mamp = FactoresSismicos.Mamposteria(SistemaDeMamposteria.ConfinadaMacizaConRefuerzoHorizontal);
        Check("confinada maciza con refuerzo horizontal: Q = 2, γSV = 0.010 (tabla 4.3.3)", mamp.Q == 2 && Math.Abs(mamp.GammaSV - 0.010) < 1e-12);
        var alta = FactoresSismicos.Mamposteria(SistemaDeMamposteria.ConfinadaMaciza, niveles: 8);
        Check("con más de 6 niveles Q baja 0.5 y γSV 0.004 (nota 1)", alta.Q == 1.5 && Math.Abs(alta.GammaSV - 0.002) < 1e-12);

        Casi("R0 = 2 con Q ≥ 3 (3.3)", SobreResistencia.R0(4), 2.0);
        Casi("R0 = 1.75 con Q < 3", SobreResistencia.R0(2), 1.75);
        Casi("k2 = 0.5[1 − (T/Ta)^½]: con T = Ta/4, 0.25 (ec. 3.3.1b)", SobreResistencia.K2(0.25, 1.0), 0.25, 1e-12);
        Casi("k2 no es negativo", SobreResistencia.K2(2, 1), 0);
        Casi("R = k1·R0 + k2 (ec. 3.3.1a)", SobreResistencia.R(2.0, 1.25, 0.25, 1.0), 2.75, 1e-12);

        var r = Distorsiones.SeguridadDeVida(0.5, 300, 4, 2, 0.030);
        CasiRel("distorsión = Δ·Q·R'/h (1.8)", r.Valor, 0.5 * 4 * 2 / 300, 1e-12);
        Check("0.0133 ≤ 0.030 cumple", r.Cumple);
    }
}
