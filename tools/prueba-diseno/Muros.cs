using CadLink.Diseno;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Muros;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  MUROS DE CONCRETO (NTC-Concreto 2023, 5.3, 5.7, 6.5, 7.5, 8.7, 3.8.2.8 y 14.7)
//
//  Cada número esperado está hecho a mano con la ecuación que se cita (los productos y raíces se
//  hicieron con calculadora). Datos comunes:
//    f'c = 300 kg/cm² (√300 = 17.320508), f''c = 255, β1 = 0.85, fy = 4 200, Es = 2×10⁶,
//    εty = 0.002 (Grado 42). Recubrimiento libre 3 cm.
//    Áreas: #3 0.712557, #4 1.266769, #6 2.850230, #8 5.067075 cm².
//    Una barra #6 del borde con estribo #3 queda a 3 + 0.9525 + 0.9525 = 4.905 cm de la cara; una
//    vertical #4 de la malla con horizontal #4 por fuera, a 3 + 1.27 + 0.635 = 4.905 cm.
//
//  MURO W1, el ejemplo completo: 20×300 cm, ductilidad alta, Hm = Hn = 15 m (cinco niveles de
//  3 m), H = 270 cm. Malla #4@20 en las dos direcciones, dos capas. Elementos de borde de 42 cm en
//  los dos extremos con 8#6 (4 columnas × 2 filas) y dos estribos #3 encadenados a 5 cm.
//    Columnas del borde: de 150 − 4.905 = 145.095 a 150 − 42 + 4.905 = 112.905, cada
//    32.19/3 = 10.73 cm: 145.095, 134.365, 123.635, 112.905; filas y = ±5.095.
//    Malla: tramo libre de −108 a 108 (216 cm) con bordes en los dos lados: n = ⌈216/20⌉ = 11,
//    Δ = 19.6364, la primera a Δ/2 de −108: x = −98.1818 … 98.1818; capas en y = ±5.095.
//    Ast = 16·2.850230 + 22·1.266769 = 45.60368 + 27.86892 = 73.4726 cm².
// ============================================================================

internal static partial class Programa
{
    private static readonly MaterialConcreto MurosF300 = new(300);
    private static readonly MaterialConcreto MurosF250 = new(250);
    private static readonly MaterialAcero MurosAcero = new();
    private static readonly VarillaCorrugada MurosN3 = CatalogoVarillas.Numero(3);
    private static readonly VarillaCorrugada MurosN4 = CatalogoVarillas.Numero(4);
    private static readonly VarillaCorrugada MurosN6 = CatalogoVarillas.Numero(6);
    private static readonly VarillaCorrugada MurosN8 = CatalogoVarillas.Numero(8);

    private static MallaDePano MurosMalla4() => new(MurosN4, 20, MurosN4, 20, 2);

    private static PlantillaDeBorde MurosBorde42() => new(42, MurosN6, 4, 2) { Separacion = 5, EstribosCerrados = 2 };

    private static SeccionDeMuro MurosW1(bool conBordes = true) =>
        SeccionesDeMuro.Rectangular(300, 20, MurosMalla4(), MurosF300, MurosAcero, conBordes ? MurosBorde42() : null);

    /// <summary>Las fuerzas de W1 (t y t-m convertidos): base, z = 3 m y la punta.</summary>
    private static List<FuerzasDeMuro> MurosFuerzasW1(double vSismo = 58)
    {
        static FuerzasDeMuro F(string c, bool s, double z, double p, double v2, double m3, double? v2s, double? nu = null) =>
            FuerzasDeMuro.EnToneladas(c, s, z, z >= 15 ? UbicacionEnElTramo.Superior : UbicacionEnElTramo.Inferior, p, v2, 0, 0, m3, v2s)
                with { CompresionPermanente = nu is double n ? n * 1000 : null };

        return new List<FuerzasDeMuro>
        {
            F("+SX", true, 0, 150, vSismo + 2, 400, vSismo, 99),
            F("-SX", true, 0, 150, -(vSismo + 2), -400, -vSismo, 99),
            F("0.9CM+SX", true, 0, 120, 58, 390, 58, 99),
            F("1.3CM+1.5CV", false, 0, 200, 2, 10, null, 99),
            F("+SX", true, 3, 130, 55, 250, 53),
            F("+SX", true, 15, 10, 5, 0, 5)
        };
    }

    private static MuroDeConcreto MurosMuroW1(SeccionDeMuro? s = null, double vSismo = 58) =>
        MuroDeConcreto.DeUnTramo(s ?? MurosW1(), 1500, Ductilidad.Alta, MurosFuerzasW1(vSismo), "W1") with
        {
            AlturaLibre = 270,
            DesplazamientoX = 2.0,
            Q = 4,
            RPrima = 2,
            Niveles = 5
        };

    private static Revision MurosRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"no hay revisión «{concepto}»");

    private static bool MurosHay(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.Any(x => x.Concepto.Contains(concepto, StringComparison.Ordinal));

    [Seccion(40, "Muros: la sección (paños, malla, elementos de borde, T, L, C y ancho efectivo)")]
    private static void MurosSeccion()
    {
        var w1 = MurosW1();
        Casi("W1: Ag = 20·300 = 6 000 cm²", w1.Ag, 6000, 1e-9);
        Igual("W1: 16 barras de borde + 22 de malla", w1.Barras.Count, 38);
        CasiRel("W1: Ast = 73.4726 cm²", w1.Ast, 73.47258, 1e-6);
        var borde = w1.BarrasDeBorde(1).Select(b => b.Barra.X).Distinct().OrderBy(x => x).ToList();
        Casi("columna exterior del borde a 150 − 4.905", borde[^1], 145.095, 1e-9);
        Casi("columna interior del borde a 150 − 42 + 4.905", borde[0], 112.905, 1e-9);
        Casi("filas del borde a ±(10 − 4.905)", w1.BarrasDeBorde(0).Max(b => b.Barra.Y), 5.095, 1e-9);
        var malla = w1.BarrasDeMalla(0).Select(b => b.Barra.X).Distinct().OrderBy(x => x).ToList();
        Igual("11 posiciones de la malla", malla.Count, 11);
        Casi("primera vertical a Δ/2 = 9.8182 del borde (−108)", malla[0], -98.18182, 1e-4);
        Casi("Δ = 216/11 = 19.6364", malla[1] - malla[0], 19.63636, 1e-4);
        Casi("Acv en x = 20·300", w1.Acv(DireccionDelMuro.X), 6000, 1e-9);
        Casi("Lm en x = 300", w1.Longitud(DireccionDelMuro.X), 300, 1e-9);
        Check("W1 es doblemente simétrica (no aplica 3.8.2.3)", !w1.Armada.Asimetrica);

        // El arreglo del borde: núcleo 42 − 6 = 36 por 20 − 6 = 14; dos estribos sobre 4 columnas
        // (0–2 y 1–3): ramas paralelas al espesor 2·2 = 4, a lo largo 2. Largo de cada estribo
        // 2·10.73 + 1.905 + 0.9525 = 24.3175, ancho 2·5.095 + 2.8575 = 13.0475: 1.8638. Traslape
        // 10.73 + 2.8575 = 13.5875 cm. hx = 10.73 (todas las columnas son esquinas de estribo).
        var a = ArregloDeBorde.De(w1.Bordes[1], w1.Recubrimiento);
        Casi("bc a lo largo = 36", a.BcLargo, 36, 1e-9);
        Casi("bc en el espesor = 14", a.BcCorto, 14, 1e-9);
        Casi("Ag = 840 y Ach = 504", a.Ag + a.Ach, 1344, 1e-9);
        Igual("ramas paralelas al espesor: 4", a.RamasParalelasAlCorto, 4);
        Igual("ramas a lo largo: 2", a.RamasParalelasAlLargo, 2);
        Casi("hx = 10.73", a.Hx, 10.73, 1e-9);
        CasiRel("relación de aspecto de los estribos 24.3175/13.0475", a.RelacionDeAspecto, 1.863767, 1e-6);
        Casi("traslape de los estribos 13.5875", a.Traslape, 13.5875, 1e-9);
        Igual("ninguna barra sin soporte", a.BarrasSinSoporte, 0);

        // T: patín de 200×20 en x = 0…20 y alma hasta x = 300 (t = 20). Ag = 20·200 + 280·20 = 9 600;
        // x̄ = (4 000·10 + 5 600·160)/9 600 = 97.5. En el encuentro en T la malla que pasa es la del
        // patín (el que sigue de largo): de orilla a orilla, y = ±95.095, ⌈190.19/20⌉ = 10 tramos de
        // 19.019, 11 posiciones; el alma, de la cara del patín (x = 20) al borde (258): ⌈238/20⌉ = 12.
        // Barras: 2·11 + 2·12 + 8 = 54.
        var t = SeccionesDeMuro.T(300, 20, 200, 20, MurosMalla4(), MurosMalla4(), MurosF300, MurosAcero, bordeDelAlma: MurosBorde42());
        Casi("T: Ag = 9 600", t.Ag, 9600, 1e-9);
        Casi("T: x̄ = 97.5", t.Centroide.X, 97.5, 1e-9);
        Casi("T: ȳ = 0", t.Centroide.Y, 0, 1e-9);
        Igual("T: 54 barras", t.Barras.Count, 54);
        Casi("T: el patín lleva barras en el encuentro (y = 0)", t.BarrasDeMalla(1).Count(b => Math.Abs(b.Barra.Y) < 1e-9), 2, 1e-12);
        Casi("T: Acv en x (alma con el encuentro) = 20·300", t.Acv(DireccionDelMuro.X), 6000, 1e-9);
        Casi("T: Acv en y (patín) = 20·200", t.Acv(DireccionDelMuro.Y), 4000, 1e-9);
        Casi("T: primera vertical del patín a 4.905 de la orilla", t.BarrasDeMalla(1).Min(b => b.Barra.Y), -95.095, 1e-9);
        Check("la T es asimétrica (3.8.2.3)", t.Armada.Asimetrica);

        // Ancho efectivo del patín (8.7.6.2): con 3 m de muro arriba, 0.25·300 = 75 cm de cada lado
        // de la cara del alma: el patín cuenta de y = −85 a 85; sale 2·15·20 = 600 cm² y las 4
        // verticales a |y| = 95.095. Con 15 m arriba (375 cm) no se recorta nada.
        var tramos = t.IntervalosEfectivos(DireccionDelMuro.X, 300);
        Igual("el patín se recorta con 3 m arriba", tramos.Count, 1);
        Casi("cuenta desde y = −85", tramos[1][0].Desde, -85, 1e-9);
        Casi("hasta y = 85", tramos[1][0].Hasta, 85, 1e-9);
        var ef = t.ArmadaEfectiva(DireccionDelMuro.X, 300);
        Casi("Ag efectiva = 9 600 − 600", ef.Ag, 9000, 1e-9);
        Igual("quedan 54 − 4 barras", ef.Barras.Count, 50);
        Casi("los momentos siguen referidos al centroide completo", ef.Referencia.X, 97.5, 1e-9);
        Check("con 15 m arriba no se recorta", ReferenceEquals(t.ArmadaEfectiva(DireccionDelMuro.X, 1500), t.Armada));

        // L: brazo x de 200×25 y brazo y de 150×20 con la esquina exterior en el origen.
        // Ag = 5 000 + 3 000 − 500 = 7 500; x̄ = (5 000·100 + 3 000·10 − 500·10)/7 500 = 70;
        // ȳ = (5 000·12.5 + 3 000·75 − 500·12.5)/7 500 = 37.5.
        var l = SeccionesDeMuro.L(200, 150, 20, 25, MurosMalla4(), MurosMalla4(), MurosF300, MurosAcero);
        Casi("L: Ag = 7 500", l.Ag, 7500, 1e-9);
        Casi("L: x̄ = 70", l.Centroide.X, 70, 1e-9);
        Casi("L: ȳ = 37.5", l.Centroide.Y, 37.5, 1e-9);

        // C del enunciado: respaldo 20×300 y patines de 150×20: Ag = 6 000 + 2·130·20 = 11 200;
        // x̄ = (6 000·10 + 5 200·85)/11 200 = 44.8214. Es el mismo polígono que el ejemplo de columnas.
        var cc = SeccionesDeMuro.C(300, 20, 150, 20, MurosMalla4(), MurosMalla4(), MurosF300, MurosAcero,
            bordeEnPuntas: MurosBorde42() with { EstribosCerrados = 1 }, bordeEnEsquinas: MurosBorde42() with { EstribosCerrados = 1 });
        var poligono = new SeccionDeConcreto(new IFiguraDeConcreto[] { new PoligonoDeConcreto(new[] {
            new PuntoXY(0, 0), new PuntoXY(150, 0), new PuntoXY(150, 20), new PuntoXY(20, 20),
            new PuntoXY(20, 280), new PuntoXY(150, 280), new PuntoXY(150, 300), new PuntoXY(0, 300) }) });
        Casi("C: Ag = 11 200", cc.Ag, 11200, 1e-9);
        Casi("C: igual al polígono del ejemplo", cc.Ag, poligono.Area, 1e-9);
        Casi("C: x̄ = 44.8214", cc.Centroide.X, 44.821429, 1e-6);
        Casi("C: ȳ = 150", cc.Centroide.Y, 150, 1e-9);
        Check("C: los elementos de borde de las esquinas no se traslapan", cc.Bordes.Count >= 4);
        Check("C: un borde que se sale del concreto se rechaza", Lanza(() => new SeccionDeMuro(cc.Panos,
            new[] { new ElementoDeBorde("fuera", new RectanguloEnPlanta(140, 100, 160, 120), MurosN6, 2, 2) }, MurosF300, MurosAcero)));
    }

    private static bool Lanza(Action a)
    {
        try
        {
            a();
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    [Seccion(41, "Muros: flexocompresión con el análisis de secciones de columnas (3.6, 5.3, 6.5.4.2.2)")]
    private static void MurosFlexocompresion()
    {
        var w1 = MurosW1();

        // θ = 0 (comprime +x), c = 60: a = 51, Cc = 255·51·20 = 260 100 kg en x = 124.5. Barras:
        // εs = 0.003(60 − d)/60 con d = 150 − x; las de los bordes en +x (d = 4.905, 15.635, 26.365,
        // 37.095) fluyen y descuentan f''c; la malla de +x a −x pasa de compresión a fy en tensión.
        // Con la suma de las 38 barras (calculadora): P = 144 799.06 kg, My = 56 540 858 kg-cm,
        // εt = 0.003(295.095 − 60)/60 = 0.011755 → controlada por tensión, FR = 0.90.
        var e = w1.Armada.Estado(0, 60);
        CasiRel("P con c = 60 (3.6.1)", e.P, 144_799.0586, 1e-8);
        CasiRel("My con c = 60", e.My, 56_540_857.998, 1e-8);
        Casi("Mx = 0", e.Mx, 0, 1e-6);
        CasiRel("εt = 0.011755", e.Et, 0.0117548, 1e-4);
        Casi("FR = 0.90 (tabla 3.8.2.2)", w1.Armada.FactorDeResistencia(e), 0.90, 1e-12);

        // La demanda a 0.8 del punto de diseño (0.9P, 0.9My) da relación radial 0.8.
        var sup = w1.Armada.Superficie();
        CasiRel("D/C = 0.8 sobre el meridiano θ = 0 (5.3)", sup.RelacionRadial(0.8 * 0.9 * e.P, 0, 0.8 * 0.9 * e.My), 0.8, 2e-3);

        // Por la revisión del muro: M3 es el momento en el plano (My) y M2 el de fuera del plano (Mx).
        //   Base, 150 t y 400 t-m: D/C = 0.67809 (punto de diseño con el mismo P/M, calculadora).
        //   z = 3 m: 130 t con M3 = 250 t-m, pero Hm/L = 5 ≥ 2 y Hcr = el mayor de L = 300 y
        //   Mu/4Vu = 4×10⁷/(4·60 000) = 166.7 → 300 cm: a 3 m el momento de diseño es el de la base,
        //   400 t-m (6.5.4.2.2), y D/C(130 t, 400 t-m) = 0.72043. Esa estación gobierna el tramo.
        var r = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1());
        var baseSx = r.Flexocompresion.First(x => x.Combinacion == "+SX" && x.Altura == 0);
        CasiRel("D/C(150 t, 400 t-m) = 0.67809", baseSx.Relacion, 0.67809, 3e-3);
        var z3 = r.Flexocompresion.First(x => x.Combinacion == "+SX" && Math.Abs(x.Altura - 300) < 1e-9);
        Casi("a 3 m el M3 de diseño es el de la base (6.5.4.2.2)", z3.M3Diseno, 4e7, 1e-3);
        CasiRel("D/C(130 t, 400 t-m) = 0.72043", z3.Relacion, 0.72043, 3e-3);
        CasiRel("gobierna la de 3 m", MurosRev(r, "Flexocompresión").Valor, 0.72043, 3e-3);

        // Más arriba de Hcr el diagrama es paralelo a la recta base–punta: a 9 m,
        // M = 4×10⁷ + (0 − 4×10⁷)(900 − 300)/1 500 = 2.4×10⁷ kg-cm (mayor que los 150 t-m del análisis).
        var conNueve = MurosMuroW1() with
        {
            Fuerzas = MurosFuerzasW1().Append(FuerzasDeMuro.EnToneladas("+SX", true, 9, UbicacionEnElTramo.Inferior, 60, 30, 0, 0, 150, 29)).ToList()
        };
        var r9 = RevisionDeMurosDeConcreto.Revisar(conNueve);
        Casi("a 9 m: M3 de diseño = 2.4×10⁷ kg-cm", r9.Flexocompresion.First(x => Math.Abs(x.Altura - 900) < 1e-9).M3Diseno, 2.4e7, 1e-3);

        // El mismo momento fuera del plano (M2) no cabe en un muro de 20 cm.
        var fuera = MurosMuroW1() with { Fuerzas = new[] { FuerzasDeMuro.EnToneladas("M2", false, 0, UbicacionEnElTramo.Inferior, 150, 0, 0, 400, 0) } };
        Check("400 t-m fuera del plano: D/C > 5", RevisionDeMurosDeConcreto.Revisar(fuera).RelacionDeFlexocompresion > 5);

        // T, θ = 0 (comprime la punta del alma), c = 80: a = 68 (todo en el alma), con las 54 barras:
        // P = 226 957.03 kg, My = 83 931 628 kg-cm respecto de x̄ = 97.5; εt = 0.008066 → 0.90, y como
        // Pn < 0.1f'c·Ag = 288 000 kg el tope de 3.8.2.3 no corta.
        // θ = π (comprime el patín), c = 15: a = 12.75 dentro del patín: P = 478 976.54, My = −86 772 441.
        var t = SeccionesDeMuro.T(300, 20, 200, 20, MurosMalla4(), MurosMalla4(), MurosF300, MurosAcero, bordeDelAlma: MurosBorde42());
        var et = t.Armada.Estado(0, 80);
        CasiRel("T, θ = 0, c = 80: P", et.P, 226_957.0307, 1e-8);
        CasiRel("T, θ = 0, c = 80: My", et.My, 83_931_628.12, 1e-8);
        var ep = t.Armada.Estado(Math.PI, 15);
        CasiRel("T, θ = π, c = 15: P", ep.P, 478_976.5382, 1e-8);
        CasiRel("T, θ = π, c = 15: My", ep.My, -86_772_440.93, 1e-8);
        Casi("FR del estado θ = 0 = 0.90", t.Armada.FactorDeResistencia(et), 0.90, 1e-12);
        var st = t.Armada.Superficie();
        CasiRel("T: D/C = 0.8 a 0.8 del punto de diseño", st.RelacionRadial(0.8 * 0.9 * et.P, 0, 0.8 * 0.9 * et.My), 0.8, 2e-3);
    }

    [Seccion(42, "Muros: cortante en el plano, amplificación de 8.7.4, FR de 3.8.2.8.1 y fricción (5.7)")]
    private static void MurosCortante()
    {
        var r = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1());
        var amp = r.Amplificaciones[DireccionDelMuro.X];

        // Tabla 8.7.4.3.3 con Hmsc/Lm = 1 500/300 = 5 ≥ 2: Ωv = 1.5 y ωv = 0.8 + 0.13·15^(1/3) =
        // 0.8 + 0.13·2.466212 = 1.120608; Ωv·ωv = 1.680911 ≤ 2.0 (8.7.4.3.4). El programa original
        // topaba en R/2: aquí el tope es el 2.0 de la norma.
        Casi("Ωv = 1.5", amp.OmegaV, 1.5, 1e-12);
        CasiRel("ωv = 1.120608", amp.OmegaMinusculaV, 1.1206076, 1e-6);
        CasiRel("Ωv·ωv = 1.680911", amp.Factor("+SX"), 1.6809114, 1e-6);
        Casi("FR = 0.75: con Ωv ≥ 1.5 no aplica 3.8.2.8.1 (8.7.5.6)", r.FactoresDeCortante[DireccionDelMuro.X], 0.75, 1e-12);

        // Ve = (60 − 58) + 1.680911·58 = 99.4929 t (8.7.4.3.2).
        // VR = 0.75(0.53·17.320508 + 0.0063338·4 200)·6 000 = 0.75(9.17987 + 26.60214)·6 000
        //    = 0.75(55 079.2 + 159 612.9) = 161 019.05 kg; tope 0.75·2.12·17.320508·6 000 = 165 237.6.
        var c = r.Cortantes.First(x => x.Combinacion == "+SX" && x.Altura == 0);
        CasiRel("Ve = 99 492.9 kg", c.Ve, 99_492.859, 1e-6);
        CasiRel("VR = 161 019.05 kg (ec. 8.7.5.1)", c.Resistencia.VR, 161_019.054, 1e-6);
        CasiRel("tope FR·2.12√f'c·Acv = 165 237.6 kg (8.7.5.4)", c.LimiteDeLaSeccion, 165_237.647, 1e-6);
        CasiRel("ρt que pide: (99 492.9/0.75 − 55 079.2)/(4 200·6 000) = 0.0030785", c.RhoTRequerida, 0.00307849, 1e-5);
        CasiRel("a 3 m: Ve = 2 + 1.680911·53 = 91.0883 t", r.Cortantes.First(x => x.Combinacion == "+SX" && Math.Abs(x.Altura - 300) < 1e-9).Ve, 91_088.30, 1e-6);
        Check("el cortante cumple", MurosRev(r, "Cortante en el plano en x").Cumple);
        Casi("la combinación de gravedad no se amplifica", r.Cortantes.First(x => x.Combinacion == "1.3CM+1.5CV").Factor, 1.0, 1e-12);

        // Ωv = Mpr/Mu en la sección crítica (8.7.4.3.3): Mpr con 1.25fy a 150 t = 652.493 t-m (análisis
        // de la sección con 1.25fy, calculadora): Ωv = 652.493/400 = 1.631232 y Ωv·ωv = 1.827971;
        // en «0.9CM+SX», Mpr(120 t) = 625.005 t-m: Ωv = 625.005/390 = 1.602576, Ωv·ωv = 1.795859.
        var rm = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1() with { OmegaVConMpr = true });
        var am = rm.Amplificaciones[DireccionDelMuro.X];
        CasiRel("Ωv = Mpr/Mu de +SX = 1.631232", am.OmegaDe("+SX"), 1.631232, 1e-4);
        CasiRel("Ωv de 0.9CM+SX = 1.602576", am.OmegaDe("0.9CM+SX"), 1.602576, 1e-4);
        CasiRel("Ve de +SX = 2 + 1.827971·58 = 108.022 t", rm.Cortantes.First(x => x.Combinacion == "+SX" && x.Altura == 0).Ve, 108_022.33, 1e-4);

        // Muro bajo (Hm = 4.5 m: Hmsc/Lm = 1.5): Ωv = 1 + 0.5(1.5 − 1) = 1.25 < 1.5 y ωv = 1.
        // 3.8.2.8.1: Vn = (0.80·17.320508 + 26.60214)·6 000 = 242 751.3, con su tope 2.12√f'c·Acv =
        // 220 316.9 → 220 316.9 kg; el cortante al llegar a Mn: Vu·Mn/Mu = 100·570.449/200 = 285.22 t
        // > Vn → FR = 0.60 y VR = 0.6·220 316.9 = 132 190.1 kg.
        var bajo = MuroDeConcreto.DeUnTramo(MurosW1(), 450, Ductilidad.Alta,
            new[] { FuerzasDeMuro.EnToneladas("+SX", true, 0, UbicacionEnElTramo.Inferior, 150, 100, 0, 0, 200, 100) }, "bajo") with { AlturaLibre = 270 };
        var rb = RevisionDeMurosDeConcreto.Revisar(bajo);
        Casi("muro bajo: Ωv = 1.25 (tabla 8.7.4.3.3)", rb.Amplificaciones[DireccionDelMuro.X].OmegaV, 1.25, 1e-12);
        Casi("muro bajo: ωv = 1", rb.Amplificaciones[DireccionDelMuro.X].OmegaMinusculaV, 1.0, 1e-12);
        Casi("FR = 0.60 (3.8.2.8.1)", rb.FactoresDeCortante[DireccionDelMuro.X], 0.60, 1e-12);
        CasiRel("VR = 0.6·220 316.9 = 132 190.1 kg", rb.Cortantes[0].Resistencia.VR, 132_190.118, 1e-6);
        CasiRel("Ve = 1.25·100 = 125 t", rb.Cortantes[0].Ve, 125_000, 1e-9);

        // Dos segmentos que comparten la fuerza (8.7.5.4), f'c = 300: A con Acv = Acm = 6 000 y
        // Vn = 214 692.1 (el de W1); B con Acv = Acm = 2 000 y Vn = 100 000. B se topa en
        // 2.65·17.320508·2 000 = 91 798.7 → VR = 0.75·91 798.7 = 68 849.0; A, 0.75·214 692.1 = 161 019.1.
        // El grupo: 0.75·2.12·17.320508·8 000 = 220 316.9 < 161 019.1 + 68 849.0 = 229 868.1 → 220 316.9.
        var seg = CortanteDeMuros.Segmentos(new[]
        {
            new SegmentoDeMuro("A", 6000, 6000, 214_692.07, 150_000),
            new SegmentoDeMuro("B", 2000, 2000, 100_000, 60_000)
        }, MurosF300);
        CasiRel("segmento B topado en FR·2.65√f'c·Acm = 68 849.0", MurosRev(seg, "segmento «B»").Limite, 68_849.02, 1e-6);
        CasiRel("el grupo topado en FR·2.12√f'c·ΣAcv = 220 316.9", MurosRev(seg, "segmentos que comparten").Limite, 220_316.86, 1e-6);
        Check("210 t ≤ 220.3 t: el grupo cumple", MurosRev(seg, "segmentos que comparten").Cumple);

        // Fricción en la junta de la base (5.7.2.1), superficie rugosa (8.7.11.1): μ = 1.0,
        // Avf = 22·1.266769 = 27.8689 cm², Nu = 99 t: VR = 0.75·1.0(27.8689·4 200 + 99 000)
        // = 0.75·216 049.4 = 162 037.1 kg; el tope min(0.2·300, 34 + 24, 110)·6 000 = 348 000 no rige.
        var j = r.Juntas.First(x => x.Combinacion == "+SX");
        CasiRel("Avf = 27.8689 cm²", j.Avf, 27.868911, 1e-6);
        CasiRel("VR por fricción = 162 037.1 kg", j.VR, 162_037.07, 1e-6);
        Check("la junta cumple", MurosRev(r, "Cortante por fricción").Cumple);
        Check("en alta la junta se pide rugosa (8.7.11.1)", MurosRev(r, "Superficie de las juntas").Cumple);
        var lisa = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1() with { Juntas = SuperficieDeJunta.Lisa });
        Check("una junta lisa en alta no cumple 8.7.11.1", !MurosRev(lisa, "Superficie de las juntas").Cumple);
    }

    [Seccion(43, "Muros: elementos de borde del muro W1 de ductilidad alta (8.7.7, 8.7.3.2.4)")]
    private static void MurosBordesAlta()
    {
        var r = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1());
        var b = r.Bordes.First(x => x.Direccion == DireccionDelMuro.X && x.Sentido > 0);

        // δu = δ·Q·R' = 2·4·2 = 16 cm (NTC-Sismo 1.7): δu/Hmsc = 16/1 500 = 0.0106667.
        // Lm/(600·1.5·δu/Hmsc) = 300/(600·1.5·0.0106667) = 31.25 cm (ec. 8.7.7.2.a).
        // c de 150 t con la resistencia nominal y θ = 0 (bisección del equilibrio a mano): 60.8935 cm.
        Igual("por desplazamientos: Hmsc/Lm = 5 y continuo", b.Metodo, MetodoDeBordes.Desplazamientos);
        CasiRel("δu/Hmsc = 0.0106667", b.DeltaUEntreHmsc, 0.0106667, 1e-5);
        CasiRel("c límite = 31.25 cm", b.CLimite, 31.25, 1e-6);
        CasiRel("c = 60.8935 cm", b.C, 60.8935, 1e-4);
        Check("se requiere elemento de borde (60.89 ≥ 31.25)", b.Requerido);
        CasiRel("longitud: el mayor de 60.8935 − 30 y 30.447 = 30.8935 cm (8.7.7.4.a)", b.LongitudRequerida, 30.8935, 1e-4);
        Casi("confinados 42 cm desde la orilla", b.ProfundidadConfinada, 42, 1e-9);
        Casi("altura: el mayor de 300 y Mu/4Vu = 168 cm (8.7.7.2.b.1)", b.AlturaRequerida, 300, 1e-9);
        Check("el lado −x es igual", r.Bordes.First(x => x.Direccion == DireccionDelMuro.X && x.Sentido < 0).Requerido);

        // b = 20 < √(300·60.8935/40) = 21.37: va por δc (8.7.7.2.b.3):
        // δc/Hmsc = (4 − (1/50)(300/20)(60.8935/20) − 99 492.9/(2.1·17.320508·6 000))/100
        //         = (4 − 0.913402 − 0.455892)/100 = 0.0263071 ≥ 1.5·0.0106667 = 0.016.
        var dc = MurosRev(r, "Capacidad de distorsión δc/Hmsc ≥ 1.5δu/Hmsc, extremo +x");
        CasiRel("δc/Hmsc = 0.0263071", dc.Valor, 0.0263071, 1e-4);
        Casi("contra 1.5δu/Hmsc = 0.016", dc.Limite, 0.016, 1e-9);
        Check("δc ≥ 2δu: no se piden grapas en el alma (8.7.7.4.i)", !MurosHay(r, "Grapas en las verticales del alma"));
        Casi("b ≥ H/16 = 270/16", MurosRev(r, "Ancho de la zona de compresión, extremo +x").Limite, 16.875, 1e-9);

        // Estribos (8.7.7.4.e): el menor de 20/3 = 6.667, so = 10 + (35 − 10.73)/3 = 18.09 → 15, y
        // 6db = 11.43 dentro de la zona crítica (tabla 8.7.7.5.b): 6.667 cm.
        Casi("separación máxima 6.667 cm", MurosRev(r, "Separación de estribos, elemento «B2»").Limite, 20.0 / 3, 1e-9);
        Casi("hx máximo: el menor de 35 y 2·20/3", MurosRev(r, "hx del elemento de borde, elemento «B2»").Limite, 40.0 / 3, 1e-9);

        // Ash (tabla 8.7.7.4.g): 0.3(840/504 − 1)·300/4 200 = 0.0142857 > 0.09·300/4 200 = 0.0064286.
        //   Ramas paralelas al espesor: 4·0.712557 = 2.850229 ≥ 0.0142857·5·36 = 2.571429 cm².
        //   Ramas a lo largo: 2·0.712557 = 1.425115 ≥ 0.0142857·5·14 = 1.0 cm².
        var ash1 = MurosRev(r, "Ash de las ramas paralelas al lado menor, elemento «B2»");
        CasiRel("Ash requerida (lado menor) = 2.571429", ash1.Limite, 2.5714286, 1e-6);
        CasiRel("Ash colocada = 2.850229", ash1.Valor, 2.8502292, 1e-6);
        CasiRel("Ash requerida (lado mayor) = 1.0", MurosRev(r, "Ash de las ramas paralelas al lado mayor, elemento «B2»").Limite, 1.0, 1e-6);

        // Anclaje de la malla horizontal en el núcleo (8.7.7.4.k): 42 − 6 − 0.9525 = 35.0475 cm
        // contra Ldh = el mayor de 0.075·4 200·1.27/17.320508 = 400.05/17.320508 = 23.0969, 8db y 15 cm.
        var anc = MurosRev(r, "Anclaje de las horizontales del paño «muro» en el núcleo, elemento «B2»");
        CasiRel("Ldh = 23.0969 cm", anc.Limite, 23.09690, 1e-5);
        Casi("disponible 35.0475 cm", anc.Valor, 35.0475, 1e-9);

        // 8.7.3.2.4.a: en 0.15·300 = 45 cm del extremo hay 8#6 = 22.8018 cm² en 45·20 = 900 cm²:
        // ρ = 0.0253354 ≥ 1.6·17.320508/4 200 = 0.0065983.
        var ext = MurosRev(r, "Cuantía en el extremo +x");
        CasiRel("ρ del extremo = 0.0253354", ext.Valor, 0.0253354, 1e-5);
        CasiRel("mínimo 1.6√f'c/fy = 0.0065983", ext.Limite, 0.0065983, 1e-4);

        // Todo cumple salvo el espesor: un muro de ductilidad alta pide t ≥ 25 cm (8.7.3.1.1.c).
        var fallas = r.Fallas.ToList();
        Igual("W1 solo falla por espesor", fallas.Count, 1);
        Check("la falla es t = 20 < 25 cm (8.7.3.1.1.c)", fallas.Count == 1 && fallas[0].Concepto.StartsWith("Espesor del muro", StringComparison.Ordinal) && fallas[0].Limite == 25.0,
            string.Join("; ", fallas.Select(f => f.ToString())));
    }

    [Seccion(44, "Muros: muro en T de ductilidad media (7.5, 8.7.7)")]
    private static void MurosT()
    {
        var t = SeccionesDeMuro.T(300, 20, 200, 20, MurosMalla4(), MurosMalla4(), MurosF300, MurosAcero, bordeDelAlma: MurosBorde42());
        var f = new[]
        {
            FuerzasDeMuro.EnToneladas("+SX", true, 0, UbicacionEnElTramo.Inferior, 120, 50, 0, 0, 300),
            FuerzasDeMuro.EnToneladas("-SX", true, 0, UbicacionEnElTramo.Inferior, 120, -50, 0, 0, -300)
        };
        var muro = MuroDeConcreto.DeUnTramo(t, 1500, Ductilidad.Media, f, "T1") with
        {
            AlturaLibre = 270,
            DesplazamientoX = 2.0,
            Q = 3,
            RPrima = 2,
            Niveles = 5
        };
        var r = RevisionDeMurosDeConcreto.Revisar(muro);

        // Media: δu = 2·3·2 = 12 cm, δu/Hmsc = 0.008, c límite = 300/(600·1.5·0.008) = 41.667 cm.
        // c con 120 t (calculadora): comprimiendo la punta del alma, 61.3752 cm → se requiere, con
        // longitud el mayor de 31.3752 y 30.6876; comprimiendo el patín, 8.5347 cm → no.
        var punta = r.Bordes.First(x => x.Direccion == DireccionDelMuro.X && x.Sentido > 0);
        var patin = r.Bordes.First(x => x.Direccion == DireccionDelMuro.X && x.Sentido < 0);
        CasiRel("c límite = 41.667 cm", punta.CLimite, 41.6667, 1e-5);
        CasiRel("c en la punta del alma = 61.3752 cm", punta.C, 61.3752, 1e-4);
        Check("la punta del alma requiere elemento de borde", punta.Requerido);
        CasiRel("su longitud = 31.3752 cm", punta.LongitudRequerida, 31.3752, 1e-4);
        CasiRel("c del lado del patín = 8.5347 cm", patin.C, 8.5347, 1e-3);
        Check("el patín no lo requiere", !patin.Requerido);

        // En media la separación es la menor de la tabla 8.7.7.5.b (6db = 11.43) y b/3 = 6.667 (7.5.3.1.2).
        Casi("separación en media: 6.667 (7.5.3.1.2)", MurosRev(r, "Separación de estribos, elemento «punta del alma»").Limite, 20.0 / 3, 1e-9);

        // Cortante en media: sin amplificar (6.5.4.3.1). En x, VR = 161 019.05 y el tope 2√f'c·Acv =
        // 2·17.320508·6 000 = 207 846.1 (6.5.5.3.2); Ve = 50 t.
        var cx = r.Cortantes.First(x => x.Direccion == DireccionDelMuro.X);
        Casi("en media no se amplifica", cx.Ve, 50_000, 1e-9);
        CasiRel("tope de baja y media = 207 846.1 kg", cx.LimiteDeLaSeccion, 207_846.097, 1e-6);
        CasiRel("VR en x = 161 019.05", cx.Resistencia.VR, 161_019.054, 1e-6);

        // En y resiste el patín: Acv = 4 000, Hm/Lm = 7.5: VR = 0.75·35.78201·4 000 = 107 346.0.
        CasiRel("VR en y (el patín) = 107 346.0 kg", r.Cortantes.First(x => x.Direccion == DireccionDelMuro.Y).Resistencia.VR, 107_346.03, 1e-5);

        // Flexión en el plano del patín (y): sin δy se usa δu/Hmsc = 0.005: c límite = 200/4.5 = 44.444;
        // c con 120 t (θ = π/2) = 69.0877 cm → se requiere en las puntas del patín, con longitud
        // 69.0877 − 20 = 49.0877 cm, y no hay: no cumple (caso de «borde requerido y no puesto»).
        var py = r.Bordes.First(x => x.Direccion == DireccionDelMuro.Y && x.Sentido > 0);
        CasiRel("c límite en y = 44.444 cm", py.CLimite, 44.4444, 1e-5);
        CasiRel("c en la punta del patín = 69.0877 cm", py.C, 69.0877, 1e-4);
        Check("la punta del patín requiere elemento de borde", py.Requerido);
        var ly = MurosRev(r, "Longitud del elemento de borde, extremo +y");
        Check("y no lo tiene: 0 < 49.09 cm", !ly.Cumple && ly.Valor == 0 && Math.Abs(ly.Limite - 49.0877) < 1e-3, ly.ToString());
        Check("y falla el refuerzo transversal de ese borde", !MurosRev(r, "Refuerzo transversal del elemento de borde, extremo +y").Cumple);
    }

    [Seccion(45, "Muros: ductilidad baja (6.5: αc, cuantías, tope de la sección, bordes por esfuerzos)")]
    private static void MurosBaja()
    {
        // W3: 15×250, f'c = 250 (√250 = 15.811388), malla #3@25 en una capa al centro, Hm = 4.5 m
        // (Hm/Lm = 1.8), dos niveles de 2.8 m. ρ = 0.712557/(15·25) = 0.0019002.
        // αc = 0.80 − 0.27(1.8 − 1.5)/0.5 = 0.638 (6.5.5.3.3).
        var malla = new MallaDePano(MurosN3, 25, MurosN3, 25, 1);
        var s = SeccionesDeMuro.Rectangular(250, 15, malla, MurosF250, MurosAcero);
        Igual("W3: 11 verticales de orilla a orilla (⌈241.14/25⌉ = 10 tramos)", s.Barras.Count, 11);
        var paneles = CortanteDeMuros.Panos(s, DireccionDelMuro.X, Ductilidad.Baja, 450, 50_000);
        CasiRel("αc = 0.638", paneles[0].AlfaC, 0.638, 1e-9);

        // Tensión neta (6.5.5.3.4): αc = 0.53(1 − 30 000/(35·3 750)) = 0.408857.
        CasiRel("αc con 30 t de tensión = 0.408857", CortanteDeMuros.Panos(s, DireccionDelMuro.X, Ductilidad.Baja, 450, -30_000)[0].AlfaC, 0.4088571, 1e-6);

        // Cortante bajo: umbral 0.13·0.75·0.638·15.811388·3 750 = 3 688.3 kg (6.5.6.1); con 3 t rige la
        // tabla 6.5.6.1: ρt ≥ 0.0020 (no cumple) y ρl ≥ 0.0012 (cumple). Espesor mínimo con dos niveles
        // de 2.8 m: 10 cm (6.5.3.2.1).
        var grav = MuroDeConcreto.DeUnTramo(s, 450, Ductilidad.Baja,
            new[] { FuerzasDeMuro.EnToneladas("grav", false, 0, UbicacionEnElTramo.Inferior, 50, 3, 0, 0, 5) }, "W3") with { AlturaLibre = 280, Niveles = 2 };
        var rg = RevisionDeMurosDeConcreto.Revisar(grav);
        var rt = MurosRev(rg, "ρt de la malla");
        Check("con Vu ≤ umbral, ρt = 0.0019 < 0.0020 (tabla 6.5.6.1)", !rt.Cumple && Math.Abs(rt.Limite - 0.0020) < 1e-12, rt.ToString());
        Check("ρl = 0.0019 ≥ 0.0012", MurosRev(rg, "ρl de la malla").Cumple && Math.Abs(MurosRev(rg, "ρl de la malla").Limite - 0.0012) < 1e-12);
        Casi("espesor mínimo 10 cm en dos niveles (6.5.3.2.1)", MurosRev(rg, "Espesor del muro").Limite, 10, 1e-12);
        Check("una capa basta con Vu/Acv < 0.6√f'c", !MurosHay(rg, "Capas de refuerzo"));

        // Con sismo, 130 t de cortante y 60 t-m: el tope 2√f'c·Acv = 2·15.811388·3 750 = 118 585.4 kg
        // (6.5.5.3.2) no cumple; Vu/Acv = 34.7 ≥ 0.6√f'c = 9.49 pide dos capas (6.5.7.1.3); y como
        // Vu > el umbral, ρt ≥ 0.0025 (6.5.6.2.b).
        // Bordes en un sistema de muros (6.5.3.3 → 7.5.3.1 → 8.7.7.3, Hm/Lm < 2): σ = 50 000/3 750 +
        // 6×10⁶·125/(15·250³/12) = 13.333 + 38.4 = 51.733 ≥ 0.2·250 = 50 → se requiere; c(50 t) =
        // 27.412 cm, longitud el mayor de 27.412 − 25 y 13.706 = 13.706 cm, y no hay borde.
        var sismo = grav with
        {
            Fuerzas = new[]
            {
                FuerzasDeMuro.EnToneladas("+SX", true, 0, UbicacionEnElTramo.Inferior, 50, 130, 0, 0, 60),
                FuerzasDeMuro.EnToneladas("-SX", true, 0, UbicacionEnElTramo.Inferior, 50, -130, 0, 0, -60)
            }
        };
        var rs = RevisionDeMurosDeConcreto.Revisar(sismo);
        var tope = MurosRev(rs, "Tope de la sección por cortante");
        CasiRel("tope 2√f'c·Acv = 118 585.4 kg", tope.Limite, 118_585.412, 1e-6);
        Check("130 t excede el tope de la sección (6.5.5.3.2)", !tope.Cumple);
        Check("pide dos capas y tiene una", !MurosRev(rs, "Capas de refuerzo").Cumple);
        Casi("ρt mínima 0.0025 con Vu sobre el umbral", MurosRev(rs, "ρt de la malla").Limite, Math.Max(0.0025, rs.Cortantes.Max(x => x.RhoTRequerida)), 1e-12);
        var bs = rs.Bordes.First(x => x.Sentido > 0);
        Igual("por esfuerzos", bs.Metodo, MetodoDeBordes.Esfuerzos);
        CasiRel("σ = 51.733 kg/cm²", bs.Esfuerzo, 51.7333, 1e-5);
        Check("se requiere elemento de borde", bs.Requerido);
        CasiRel("c(50 t) = 27.412 cm", bs.C, 27.4121, 1e-4);
        Check("borde requerido y no puesto: no cumple la longitud", !MurosRev(rs, "Longitud del elemento de borde, extremo +x").Cumple);

        // En un sistema dual de baja no se piden elementos de borde (6.5.3.3).
        var dual = RevisionDeMurosDeConcreto.Revisar(sismo with { SistemaDual = true });
        Check("dual de baja: no se evalúan bordes", dual.Bordes.All(x => x.Metodo == MetodoDeBordes.NoSeRequieren && !x.Requerido));
        Check("dual de baja: sin revisión de longitud de borde", !MurosHay(dual, "Longitud del elemento de borde"));
    }

    [Seccion(46, "Muros: casos que no cumplen (tope de cortante, borde requerido y no puesto)")]
    private static void MurosNoCumplen()
    {
        // W1 sin elementos de borde: c con 150 t crece (menos acero de tensión en los extremos) y sigue
        // por arriba de 31.25 cm: se requiere y no hay estribos.
        var r = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1(MurosW1(conBordes: false)));
        var b = r.Bordes.First(x => x.Direccion == DireccionDelMuro.X && x.Sentido > 0);
        Check("sin bordes también se requiere", b.Requerido && b.C > 31.25);
        var l = MurosRev(r, "Longitud del elemento de borde, extremo +x");
        Check("longitud confinada 0 < requerida", !l.Cumple && l.Valor == 0, l.ToString());
        Check("falta el refuerzo transversal del borde", !MurosRev(r, "Refuerzo transversal del elemento de borde, extremo +x").Cumple);

        // Cortante que pasa del tope: Vush = 118 t → Ve = 2 + 1.680911·118 = 200.348 t > FR·2.12√f'c·Acv
        // = 165.238 t (8.7.5.4); VR también queda en 161.019 t.
        var rv = RevisionDeMurosDeConcreto.Revisar(MurosMuroW1(vSismo: 118));
        var tope = MurosRev(rv, "Tope de la sección por cortante en x");
        CasiRel("Ve = 200 347.5 kg", tope.Valor, 200_347.54, 1e-6);
        Check("excede el tope de la sección", !tope.Cumple);
        Check("y la resistencia", !MurosRev(rv, "Cortante en el plano en x").Cumple);

        // La junta con ese cortante tampoco: 200.3 t > 162.0 t.
        Check("la fricción en la base no cumple", !MurosRev(rv, "Cortante por fricción").Cumple);
    }

    [Seccion(47, "Muros: vigas de acoplamiento de ductilidad alta (8.7.8, 8.7.10)")]
    private static void MurosAcoplamiento()
    {
        // Ln = 150, h = 100 (Ln/h = 1.5), bw = 30, f'c = 300, Vu = 110 t ≥ 1.1·17.320508·3 000 = 57.16 t:
        // diagonales obligatorias (8.7.8.2). Grupos de 8#8 con el centroide a 15 cm de las caras:
        // α = atan((100 − 30)/150) = 25.0169°, sen α = 0.422885; VR = 2·0.85·40.5366·4 200·0.422885 =
        // 122 396.3 kg, topado en FR·2.65√f'c·Acm = 0.85·2.65·17.320508·3 000 = 117 043.3 kg.
        // Confinamiento de toda la sección (d), #4 a 10 cm: Ag = 3 000, Ach = 22·92 = 2 024,
        // 0.3(3 000/2 024 − 1)·300/4 200 = 0.0103331: con 4 ramas verticales 5.0671 ≥ 0.0103331·10·22
        // = 2.2733 y con 8 horizontales 10.1341 ≥ 0.0103331·10·92 = 9.5065. Separación: la tabla
        // 8.7.8.4.c da el menor de 6·2.54 = 15.24 y 15 cm. 1.25Ld = 1.25·4 200·2.54/(5.3·17.320508) = 145.26.
        var viga = new VigaDeAcoplamiento
        {
            Nombre = "VA-1",
            ClaroLibre = 150,
            Peralte = 100,
            Ancho = 30,
            Concreto = MurosF300,
            Acero = MurosAcero,
            Vu = 110_000,
            Refuerzo = RefuerzoDeAcoplamiento.DiagonalConfinadoEnToda,
            VarillaDiagonal = MurosN8,
            BarrasPorGrupo = 8,
            LechosPorGrupo = 2,
            CentroideDelGrupo = 15,
            Estribo = MurosN4,
            Separacion = 10,
            RamasParalelasAlPeralte = 4,
            RamasParalelasAlAncho = 8,
            SeparacionEntreRamas = 13
        };
        var r = VigasDeAcoplamiento.Revisar(viga);
        Igual("rige 8.7.8.2", r.Clasificacion, "8.7.8.2");
        Check("diagonales obligatorias", r.DiagonalesRequeridas);
        CasiRel("α = 25.0169°", viga.Alfa * 180 / Math.PI, 25.016893, 1e-6);
        CasiRel("VR = tope 117 043.3 kg", r.VR, 117_043.333, 1e-6);
        CasiRel("Ash vertical requerida 2.2733", MurosRev(r, "Ash en la primera dirección").Limite, 2.2732919, 1e-6);
        CasiRel("Ash horizontal requerida 9.5065", MurosRev(r, "Ash en la segunda dirección").Limite, 9.5064935, 1e-6);
        Casi("separación máxima 15 cm", MurosRev(r, "Separación longitudinal").Limite, 15, 1e-9);
        CasiRel("1.25Ld = 145.26 cm", r.DesarrolloDeDiagonales, 145.2635, 1e-5);
        Check("la viga cumple", r.Cumple, string.Join("; ", r.Fallas));

        // Con Vu = 120 t ya no alcanza (el tope de 117 t rige); armada como viga, falta la diagonal.
        Check("con 120 t no cumple", !VigasDeAcoplamiento.Revisar(viga with { Vu = 120_000 }).Cumple);
        Check("sin diagonales no cumple 8.7.8.2", !MurosRev(VigasDeAcoplamiento.Revisar(viga with { Refuerzo = RefuerzoDeAcoplamiento.Convencional }), "Diagonales").Cumple);

        // Muros acoplados (8.7.10.3): Ln/h = 1.5, 3 y 6 → la menor < 2 y solo 2/3 de los niveles ≤ 5.
        var ma = VigasDeAcoplamiento.MurosAcoplados(new[] { viga, viga with { ClaroLibre = 300 }, viga with { ClaroLibre = 600 } });
        Check("Ln/h = 1.5 < 2 no cumple 8.7.10.3.a", !MurosRev(ma, "Ln/h de las vigas").Cumple);
        CasiRel("fracción con Ln/h ≤ 5 = 2/3", MurosRev(ma, "Fracción de niveles").Valor, 2.0 / 3, 1e-12);
    }

    [Seccion(48, "Muros: diseño automático (malla, elementos de borde y salida para Revit)")]
    private static void MurosDiseno()
    {
        // Un muro de 25×300 (el espesor mínimo de alta) con las fuerzas de W1, sin malla ni bordes útiles.
        var plantilla = SeccionesDeMuro.Rectangular(300, 25, new MallaDePano(MurosN3, 45, MurosN3, 45, 1), MurosF300, MurosAcero);
        var muro = MurosMuroW1(plantilla);
        var p = DisenoDeMuros.Disenar(muro);
        Check("el armado propuesto cumple todas las revisiones", p.Cumple, string.Join("; ", p.Resultado.Fallas));

        var m = p.Mallas.Single();
        var s = p.Muro.Tramos[0].Seccion;
        var malla = s.Panos[0].Malla;

        // Lo que pide la norma, a mano: dos capas (Hm/Lm = 5 ≥ 2, 8.7.3.2.2); ρt ≥ el mayor de 0.0025 y
        // la del cortante (99 492.9/0.75 − 0.53·17.320508·7 500)/(4 200·7 500) = (132 657.1 − 68 849.0)/
        // 31 500 000 = 0.0020257: rige 0.0025; ρl ≥ 0.0025; separaciones ≤ el menor de 3·25 y 45 cm,
        // múltiplos de 2.5 cm.
        Igual("dos parrillas", m.DosParrillas, true);
        Check("ρt ≥ 0.0025", malla.CuantiaHorizontal(25) >= 0.0025, malla.Descripcion);
        CasiRel("la ρt que pide el cortante es 0.0020257", p.Resultado.Cortantes.Max(x => x.RhoTRequerida), 0.0020257, 1e-4);
        Check("ρl ≥ 0.0025", malla.CuantiaVertical(25) >= 0.0025, malla.Descripcion);
        Check("separaciones ≤ 45 y múltiplos de 2.5", m.SeparacionVerticalCm <= 45 && m.SeparacionHorizontalCm <= 45
            && Math.Abs((m.SeparacionVerticalCm / 2.5) - Math.Round(m.SeparacionVerticalCm / 2.5)) < 1e-9
            && Math.Abs((m.SeparacionHorizontalCm / 2.5) - Math.Round(m.SeparacionHorizontalCm / 2.5)) < 1e-9, m.Descripcion);
        Casi("Revit: separación de las verticales en metros", m.SeparacionVerticalM, m.SeparacionVerticalCm / 100, 1e-12);
        Check("la varilla va como la escribe CadLink («#n»)", m.VarillaVertical.StartsWith('#') && CatalogoVarillas.Por(m.VarillaHorizontal) is not null);
        Check("elementos de borde en los dos extremos", p.Bordes.Count == 2 && p.Bordes.All(b => b.Barras >= 4 && b.SeparacionCm > 0), string.Join("; ", p.Bordes.Select(b => b.Descripcion)));

        // Si se requieren, su largo cubre el de 8.7.7.4.a.
        foreach (var b in p.Resultado.Bordes.Where(b => b.Requerido))
        {
            Check($"borde {b.Extremo}: confinado {b.ProfundidadConfinada:0.#} ≥ {b.LongitudRequerida:0.#} cm", b.ProfundidadConfinada >= b.LongitudRequerida - 1e-9);
        }
    }

    [Seccion(49, "Muros: reglas de la norma por grado de ductilidad")]
    private static void MurosReglas()
    {
        // αc (6.5.5.3.3, 8.7.5.1): 0.80 hasta 1.5, 0.53 desde 2.0; a 1.75, 0.80 − 0.27·0.5 = 0.665.
        Casi("αc(1.0) = 0.80", ReglasDeMuros.AlfaC(1.0), 0.80, 1e-12);
        Casi("αc(1.75) = 0.665", ReglasDeMuros.AlfaC(1.75), 0.665, 1e-12);
        Casi("αc(2.5) = 0.53", ReglasDeMuros.AlfaC(2.5), 0.53, 1e-12);

        // Tabla 8.7.4.3.3: Ωv(0.5) = 1, Ωv(1.5) = 1.25, Ωv(3) = 1.5; ωv con Hn = 27 m: 0.8 + 0.13·3 = 1.19.
        Casi("Ωv(0.5) = 1", ReglasDeMuros.OmegaV(0.5), 1.0, 1e-12);
        Casi("Ωv(1.5) = 1.25", ReglasDeMuros.OmegaV(1.5), 1.25, 1e-12);
        Casi("Ωv(3) = 1.5", ReglasDeMuros.OmegaV(3), 1.5, 1e-12);
        Casi("ωv(Hmsc/Lm = 3, Hn = 27 m) = 1.19", ReglasDeMuros.OmegaMinusculaV(3, 27), 1.19, 1e-12);
        Casi("ωv(1.5) = 1", ReglasDeMuros.OmegaMinusculaV(1.5, 27), 1.0, 1e-12);

        // Con Hn = 125 m: ωv = 0.8 + 0.13·5 = 1.45 y 1.5·1.45 = 2.175 → se topa en 2.0 (8.7.4.3.4).
        var alto = MuroDeConcreto.DeUnTramo(MurosW1(), 12_500, Ductilidad.Alta, Array.Empty<FuerzasDeMuro>());
        var a = CortanteDeMuros.Amplificacion(alto, DireccionDelMuro.X, 300, null);
        Casi("ωv con Hn = 125 m = 1.45", a.OmegaMinusculaV, 1.45, 1e-12);
        Casi("Ωv·ωv = 2.175 sin tope", a.ProductoSinTope("x"), 2.175, 1e-12);
        Casi("con el tope de 8.7.4.3.4: 2.0", a.Factor("x"), 2.0, 1e-12);

        // Cuantías (tabla 6.5.6.1 y ec. 6.5.6.2).
        Casi("ρl de la tabla con #4: 0.0012", ReglasDeMuros.CuantiaDeLaTabla(MurosN4, true), 0.0012, 1e-12);
        Casi("ρt de la tabla con #6: 0.0025", ReglasDeMuros.CuantiaDeLaTabla(MurosN6, false), 0.0025, 1e-12);
        // Hm/Lm = 1, ρt = 0.004: 0.0025 + 0.5·1.5·0.0015 = 0.003625, que no necesita pasar de la ρt del cortante (0.003).
        Casi("ec. 6.5.6.2 topada por la ρt del cortante", ReglasDeMuros.CuantiaVerticalMinima(1.0, 0.004, 0.003), 0.003, 1e-12);
        Casi("ec. 6.5.6.2 sin tope", ReglasDeMuros.CuantiaVerticalMinima(1.0, 0.004, 0.005), 0.003625, 1e-12);

        // Espesores mínimos.
        Casi("alta: 25 cm", ReglasDeMuros.EspesorMinimo(Ductilidad.Alta, 300, true, 5, false).Minimo, 25, 1e-12);
        Casi("media con H = 4 m: 0.06·400 = 24 cm", ReglasDeMuros.EspesorMinimo(Ductilidad.Media, 400, true, 5, false).Minimo, 24, 1e-12);
        Casi("media con análisis de pandeo: 18 cm", ReglasDeMuros.EspesorMinimo(Ductilidad.Media, 400, true, 5, true).Minimo, 18, 1e-12);
        Casi("baja de carga con H = 3 m: 0.06·300 = 18 cm", ReglasDeMuros.EspesorMinimo(Ductilidad.Baja, 300, true, 5, false).Minimo, 18, 1e-12);

        // Separaciones en orillas (tablas 6.5.3.4, 7.5.3.1.3 y 8.7.7.5.b) con #6 (1.905 cm).
        Casi("8.7.7.5.b Grado 42 en la zona crítica: 6·1.905", ReglasDeMuros.SeparacionDeLaTabla8775(MurosAcero, 1.905, true), 11.43, 1e-12);
        Casi("8.7.7.5.b Grado 42 fuera: 8·1.905", ReglasDeMuros.SeparacionDeLaTabla8775(MurosAcero, 1.905, false), 15.24, 1e-12);
        Casi("8.7.7.5.b Grado 56 en la zona crítica: 5·1.905", ReglasDeMuros.SeparacionDeLaTabla8775(new MaterialAcero(5600), 1.905, true), 9.525, 1e-12);
        Casi("6.5.7.4.1 con t = 15: t/2 = 7.5", ReglasDeMuros.SeparacionConRestriccionLateral(MurosAcero, 1.905, 15), 7.5, 1e-12);

        // Bordes: δu/Hmsc no menor que 0.005 (8.7.7.2.a) y δc/Hmsc no menor que 0.015 (8.7.7.2.b).
        CasiRel("c límite con δu/Hmsc = 0.003 → 0.005: 300/4.5", ReglasDeMuros.ProfundidadLimite(300, 0.003), 66.6667, 1e-5);
        Casi("δc/Hmsc no baja de 0.015", ReglasDeMuros.DistorsionDeCapacidad(300, 20, 200, 1e5, MurosF300, 6000), 0.015, 1e-12);

        // Fricción (tablas 5.7.2.1 y 5.7.2.3) con f'c = 300 y Ac = 6 000.
        Casi("μ rugosa = 1.0", ReglasDeMuros.CoeficienteDeFriccion(SuperficieDeJunta.Rugosa, 1), 1.0, 1e-12);
        Casi("μ lisa con λ = 0.75: 0.45", ReglasDeMuros.CoeficienteDeFriccion(SuperficieDeJunta.Lisa, 0.75), 0.45, 1e-12);
        Casi("tope rugosa: min(60, 58, 110)·6 000", ReglasDeMuros.FriccionMaxima(SuperficieDeJunta.Rugosa, 300, 6000), 348_000, 1e-9);
        Casi("tope lisa: min(60, 55)·6 000", ReglasDeMuros.FriccionMaxima(SuperficieDeJunta.Lisa, 300, 6000), 330_000, 1e-9);
    }
}
