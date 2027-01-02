using CadLink.Diseno;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  COLUMNAS DE CONCRETO (NTC-Concreto 2023, 3.3.5, 3.6, 3.8.2, 5.3 a 5.5, 6.4, 6.9, 7.4, 7.9,
//  8.4, 8.5, 14.2.3, 14.5 y 14.7)
//
//  Cada número esperado está hecho a mano con la ecuación que se cita. Datos comunes:
//    f'c = 250 kg/cm², f''c = 0.85·250 = 212.5, β1 = 0.85, fy = 4 200, Es = 2×10⁶ (εy = 0.0021,
//    εty = 0.002 en Grado 42), √250 = 15.8114.
//    Recubrimiento libre 4 cm al estribo #3 (db 0.9525): una barra #6 (db 1.905, A 2.850230) queda
//    con su centro a 4 + 0.9525 + 0.9525 = 5.905 cm de la cara.
//    Columna 40×40 con 8#6: barras en (±14.095, ±14.095), (0, ±14.095) y (±14.095, 0);
//    Ast = 8·2.850230 = 22.80184 cm².
// ============================================================================

internal static partial class Programa
{
    private static readonly MaterialConcreto ColumnasConcreto = new(250);
    private static readonly MaterialAcero ColumnasAcero = new();
    private static readonly VarillaCorrugada ColumnasN3 = CatalogoVarillas.Numero(3);
    private static readonly VarillaCorrugada ColumnasN4 = CatalogoVarillas.Numero(4);
    private static readonly VarillaCorrugada ColumnasN6 = CatalogoVarillas.Numero(6);
    private static readonly VarillaCorrugada ColumnasN8 = CatalogoVarillas.Numero(8);
    private static readonly VarillaCorrugada ColumnasN10 = CatalogoVarillas.Numero(10);

    /// <summary>La 40×40 con 8#6: una barra intermedia en cada cara.</summary>
    private static ArmadoDeColumna Columnas4040() =>
        ArmadosDeColumna.Rectangular(40, 40, ColumnasN6, 1, null, 1, null, ColumnasConcreto, ColumnasAcero);

    private static Revision ColumnasRev(ResultadoDeRevision r, string concepto) =>
        r.Revisiones.FirstOrDefault(x => x.Concepto.Contains(concepto, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"no hay revisión «{concepto}»");

    [Seccion(30, "Columnas: análisis de la sección 40×40 con 8#6 (3.6, 3.8.2.2, 5.3.2)")]
    private static void ColumnasAnalisis()
    {
        var s = Columnas4040().Seccion;

        // c = 20 cm con la fibra +y comprimida (θ = 90°): a = 0.85·20 = 17 cm.
        //   Concreto: Cc = 212.5·40·17 = 144 500 kg, a 20 − 8.5 = 11.5 cm del centro.
        //   Lecho de arriba (d = 5.905): ε = 0.003(20 − 5.905)/20 = 0.00211425 > εy → fy, dentro del
        //   bloque: 4 200 − 212.5 = 3 987.5 → F = 3·2.850230·3 987.5 = 34 095.87 kg.
        //   Barras de en medio (d = 20): ε = 0 → 0 (y quedan fuera del bloque: 20 > 17).
        //   Lecho de abajo (d = 34.095): ε = −0.00211425 → −fy → F = −3·2.850230·4 200 = −35 912.89 kg.
        //   P = 144 500 + 34 095.87 − 35 912.89 = 142 682.98 kg.
        //   Mx = 144 500·11.5 + 34 095.87·14.095 + 35 912.89·14.095 = 1 661 750 + 480 581.3 + 506 192.2
        //      = 2 648 523.5 kg-cm (positivo: comprime +y).
        var e = s.Estado(Math.PI / 2, 20);
        CasiRel("P con c = 20 cm (3.6.1)", e.P, 142_682.979, 1e-7);
        CasiRel("Mx con c = 20 cm (3.6.1)", e.Mx, 2_648_523.53, 1e-7);
        Casi("My = 0 por simetría", e.My, 0, 1e-6);
        Casi("a = β1·c = 17 cm (3.6.1.e)", e.A, 17, 1e-12);
        CasiRel("εt = 0.003(34.095 − 20)/20 = 0.00211425", e.Et, 0.00211425, 1e-9);

        // Compresión pura: P0 = 212.5(1 600 − 22.80184) + 4 200·22.80184 = 335 154.6 + 95 767.7 = 430 922.3 kg.
        // Tensión pura: −4 200·22.80184 = −95 767.71 kg.
        CasiRel("P0 = f''c(Ag − Ast) + fy·Ast = 430 922.3 kg", s.P0, 430_922.323, 1e-8);
        CasiRel("Tensión pura = −fy·Ast = −95 767.71 kg", s.PTension, -95_767.714, 1e-8);
        Casi("en compresión pura el momento es cero (acero simétrico)", s.CompresionPura().Mx, 0, 1e-6);

        // FR en tres zonas (tabla 3.8.2.2), εt del lecho de abajo (dt = 34.095):
        //   c = 50: εt = 0.003(34.095 − 50)/50 = −0.000954 ≤ εty → controlada por compresión, 0.65;
        //   c = 20: εt = 0.00211425 → transición: 0.65 + 0.25(0.00011425)/0.003 = 0.659521;
        //   c = 6:  εt = 0.003(34.095 − 6)/6 = 0.0140475 ≥ 0.005 → controlada por tensión, 0.90.
        Casi("FR con c = 50: compresión, 0.65", s.FactorDeResistencia(s.Estado(Math.PI / 2, 50)), 0.65, 1e-12);
        CasiRel("FR con c = 20: transición, 0.659521", s.FactorDeResistencia(e), 0.6595208333, 1e-9);
        Casi("FR con c = 6: tensión, 0.90", s.FactorDeResistencia(s.Estado(Math.PI / 2, 6)), 0.90, 1e-12);
        Check("la 40×40 con 8#6 es simétrica: no aplica 3.8.2.3", !s.Asimetrica);

        var sup = s.Superficie();

        // PR0 = 0.65·P0 = 0.65·430 922.3 = 280 099.5 kg.
        CasiRel("PR0 = 0.65·P0 (5.4.1.2)", sup.PR0, 280_099.510, 1e-8);

        // El tope por excentricidad mínima (5.3.2.1): emín = el mayor de 0.05·40 = 2 cm y 2 cm = 2 cm.
        // e = Mx/P = 2 cm se da con c = 43.989 cm: a = 37.391, Cc = 212.5·40·37.391 = 317 823; lecho de
        // arriba a fy (ε = 0.002597), en medio ε = 0.003(43.989 − 20)/43.989 = 0.001636 → 3 272, abajo
        // ε = 0.000675 → 1 350; con el descuento del concreto en las tres capas: P = 379 081.6 kg y
        // Mx = 758 163.3 kg-cm; εt < εty → FR = 0.65 → PR,máx = 0.65·379 081.6 = 246 403.1 kg.
        // La superficie interpola en línea recta entre puntos de cada meridiano (cuerda adentro de la
        // curva): da un poco menos, del lado de la seguridad.
        Casi("excentricidad mínima de Mx: 2 cm (5.3.2.1)", s.ExcentricidadMinima(EjeDeFlexion.X), 2.0, 1e-12);
        CasiRel("PR,máx con e = 2 cm (5.3.2.1)", sup.PRMaxima, 246_403.06, 1e-3);
        Check("el tope interpolado no pasa del exacto", sup.PRMaxima <= 246_403.07);
        Casi("una carga axial pura se revisa contra el tope", sup.RelacionRadial(sup.PRMaxima, 0, 0), 1.0, 1e-12);

        // Relación D/C uniaxial: 0.8 del punto de diseño con c = 20 → 0.8.
        var fr = s.FactorDeResistencia(e);
        CasiRel("D/C radial = 0.8 sobre el meridiano de 90° (5.3.1)", sup.RelacionRadial(0.8 * fr * e.P, 0.8 * fr * e.Mx, 0), 0.8, 1e-3);
        Check("con 1.2 veces el punto de diseño no cumple", sup.RelacionRadial(1.2 * fr * e.P, 1.2 * fr * e.Mx, 0) > 1.0);

        // Flexión pura (Pu = 0): MR es el corte de la superficie de diseño en P = 0 en la dirección x.
        var mr0 = sup.CapacidadEnDireccion(0, 1, 0);
        CasiRel("con Pu = 0 la relación es Mu/MR", sup.RelacionRadial(0, 0.5 * mr0, 0), 0.5, 1e-9);

        // El diagrama uniaxial de diseño: la primera fila es el tope y la última la tensión de diseño.
        var dg = sup.Diagrama(EjeDeFlexion.X, TipoDeResistencia.Diseno, 20);
        CasiRel("el diagrama arranca en PR,máx", dg[0].P, sup.PRMaxima, 1e-6);
        CasiRel("y termina en 0.9·(−fy·Ast) = −86 190.9 kg", dg[^1].P, -86_190.94, 1e-5);
        Check("en la sección simétrica el diagrama es simétrico", dg.All(p => Math.Abs(p.MPositivo + p.MNegativo) <= 1e-6 * Math.Max(1, p.MPositivo)));
    }

    [Seccion(31, "Columnas: flexión biaxial, sección L, 3.8.2.3 y diagramas por corte (3.6, 3.8.2.3, 5.4)")]
    private static void ColumnasBiaxial()
    {
        var s = Columnas4040().Seccion;
        var sup = s.Superficie();

        // θ = 45° (fibra más comprimida en la esquina (20, 20)), c = 25: a = 21.25. El bloque es
        // x + y ≥ (40/√2 − 21.25)·√2 = 9.948: un triángulo de catetos 40 − 9.948 = 30.052 cm, área
        // 30.052²/2 = 451.5625 cm² y centroide en x = y = 20 − 30.052/3 = 9.9827. Cc = 212.5·451.5625 = 95 957.0.
        // Profundidades d = 28.284 − (x + y)/√2 y esfuerzos (εs = 0.003(25 − d)/25):
        //   (14.095, 14.095): d = 8.351, ε = 0.0019979 → 3 995.8 − 212.5 (en el bloque) = 3 783.3
        //   (0, 14.095) y (14.095, 0): d = 18.318, ε = 0.0008018 → 1 603.7 − 212.5 = 1 391.2
        //   (−14.095, 14.095) y (14.095, −14.095): d = 28.284, ε = −0.0003941 → −788.2
        //   (0, −14.095) y (−14.095, 0): d = 38.251, ε = −0.0015901 → −3 180.2
        //   (−14.095, −14.095): d = 48.217, ε = −0.0027861 → −4 200
        //   P = 95 957.0 + 2.850230(3 783.3 + 2·1 391.2 − 2·788.2 − 2·3 180.2 − 4 200) = 80 078.2 kg
        //   Mx = My = 95 957.0·9.9827 + 2.850230·Σ fs·y = 1 462 281 kg-cm (simétrica respecto de la diagonal).
        //   εt = 0.0027861 → FR = 0.65 + 0.25(0.0007861)/0.003 = 0.715509.
        var e = s.Estado(Math.PI / 4, 25);
        CasiRel("P con θ = 45° y c = 25", e.P, 80_078.191, 1e-7);
        CasiRel("Mx con θ = 45° y c = 25", e.Mx, 1_462_281.32, 1e-7);
        CasiRel("My = Mx por la simetría diagonal", e.My, e.Mx, 1e-9);
        var fr = s.FactorDeResistencia(e);
        CasiRel("FR = 0.715509 (transición)", fr, 0.7155094474, 1e-8);

        // La demanda biaxial 0.7·FR·(P, Mx, My) está sobre el rayo de ese punto: D/C = 0.7.
        CasiRel("D/C biaxial radial = 0.70 (5.4.1.1)", sup.RelacionRadial(0.7 * fr * e.P, 0.7 * fr * e.Mx, 0.7 * fr * e.My), 0.70, 1e-3);
        Check("con la demanda al 105 % del punto, no cumple", sup.RelacionRadial(1.05 * fr * e.P, 1.05 * fr * e.Mx, 1.05 * fr * e.My) > 1.0);

        // Bresler (5.4.1.2) en la rectangular: con Muy = 0, PRx es la de excentricidad nula, es decir
        // el tope de 5.3.2 (PR,máx), y 1/PR = 1/PR,máx + 1/PRy − 1/PR0.
        var b = sup.Bresler(100_000, 1_000_000, 0)!;
        CasiRel("Bresler: PRx con ex = 0 es PR,máx", b.PRx, sup.PRMaxima, 1e-9);
        CasiRel("Bresler: PR de la ec. 5.4.1.2.a", b.PR, 1 / ((1 / b.PRx) + (1 / b.PRy) - (1 / b.PR0)), 1e-12);
        Igual("Bresler usa 5.4.1.2.a con carga axial grande", b.Ecuacion, "5.4.1.2.a");
        var chica = sup.Bresler(5_000, 1_000_000, 500_000)!;
        Check("con PR/PR0 < 0.1 Bresler pasa a 5.4.1.2.b", chica.Ecuacion.StartsWith("5.4.1.2.b", StringComparison.Ordinal), chica.Ecuacion);
        CasiRel("5.4.1.2.b: Mux/MRx + Muy/MRy", chica.Relacion, (1_000_000 / chica.MRx) + (500_000 / chica.MRy), 1e-12);

        // --- Una L con el eje neutro inclinado (no paralelo a ningún lado) ---
        // L de 60×60 con brazos de 20: vértices (0,0) (60,0) (60,20) (20,20) (20,60) (0,60).
        // Área 1 200 + 800 = 2 000 cm²; centroide x = (1 200·30 + 800·10)/2 000 = 22, y = 22.
        // 8#6 en (5,5) (30,5) (55,5) (55,15) (15,15) (5,30) (5,55) (15,55).
        var l = new SeccionArmada(
            new SeccionDeConcreto(new IFiguraDeConcreto[]
            {
                new PoligonoDeConcreto(new[] { new PuntoXY(0, 0), new PuntoXY(60, 0), new PuntoXY(60, 20), new PuntoXY(20, 20), new PuntoXY(20, 60), new PuntoXY(0, 60) })
            }),
            new[] { (5.0, 5.0), (30, 5), (55, 5), (55, 15), (15, 15), (5, 30), (5, 55), (15, 55) }.Select(p => BarraDeSeccion.De(ColumnasN6, p.Item1, p.Item2)),
            ColumnasConcreto, ColumnasAcero);
        Casi("centroide de la L, x = 22", l.Referencia.X, 22, 1e-9);
        Casi("centroide de la L, y = 22", l.Referencia.Y, 22, 1e-9);
        Check("la L es asimétrica: aplica 3.8.2.3", l.Asimetrica);

        // θ = 240° (u = (−0.5, −0.866): la fibra más comprimida es la esquina (0, 0)), c = 20, a = 17.
        // El bloque es 0.5x + 0.866y ≤ 17: un triángulo de catetos 17/0.5 = 34 y 17/0.866 = 19.630
        // (no llega al hueco: en (20, 20) la proyección vale 27.3 > 17). Área 34·19.630/2 = 333.708 cm²,
        // centroide (11.333, 6.5433); Cc = 212.5·333.708 = 70 913.0 kg.
        // Profundidad d = 0.5x + 0.866y y εs = 0.003(20 − d)/20:
        //   (5,5): d = 6.830 → 3 951.0 − 212.5 = 3 738.5      (30,5): d = 19.330 → 201.0
        //   (55,5): d = 31.830 → −3 549.0                       (55,15): d = 40.490 → −4 200
        //   (15,15): d = 20.490 → −147.1                        (5,30): d = 28.481 → −2 544.2
        //   (5,55): d = 50.131 → −4 200                         (15,55): d = 55.131 → −4 200
        //   P = 70 913.0 + 2.850230·(3 738.5 + 201.0 − 3 549.0 − 4 200 − 147.1 − 2 544.2 − 4 200 − 4 200)
        //     = 70 913.0 − 42 471.1 = 28 441.9 kg
        //   Mx = Σ F(y − 22) = 70 913.0(6.5433 − 22) + Σ barras = −1 876 362 kg-cm
        //   My = Σ F(x − 22) = −1 248 306 kg-cm;  εt = 0.003(55.131 − 20)/20 = 0.0052697.
        var el = l.Estado(240 * Math.PI / 180, 20);
        CasiRel("L: P con el eje neutro a 240°", el.P, 28_441.898, 1e-7);
        CasiRel("L: Mx con el eje neutro a 240°", el.Mx, -1_876_361.99, 1e-7);
        CasiRel("L: My con el eje neutro a 240°", el.My, -1_248_306.23, 1e-7);
        CasiRel("L: εt = 0.0052697", el.Et, 0.0052697096, 1e-7);

        // Lo que usarán los muros: con la P y la dirección del momento se recupera el eje neutro.
        var inverso = l.EjeNeutroPara(el.P, el.Mx, el.My)!;
        Casi("eje neutro recuperado: θ = 240°", inverso.ThetaGrados, 240, 1e-6);
        Casi("eje neutro recuperado: c = 20 cm", inverso.C, 20, 1e-6);
        Check("con una tensión mayor que la del acero no hay eje neutro", l.EjeNeutroPara(-200_000, 1, 0) is null);

        // 3.8.2.3 a mano: FRc = 0.65, Ag = 2 000 → 0.1f'cAg = 50 000; con Pnb = 300 000, PbR = 195 000.
        // Para Pn = 150 000 y FR de la tabla 0.85: k = 0.25/(195 000 − 50 000) = 1.72414×10⁻⁶,
        // FR* = (0.65 + k·195 000)/(1 + k·150 000) = 0.986207/1.258621 = 0.783562 (PR = 117 534 y la
        // recta da ahí 0.65 + 0.25(195 000 − 117 534)/145 000 = 0.783562). Gobierna el tope.
        CasiRel("3.8.2.3: el tope baja el FR a 0.783562", l.FactorParaSeccionAsimetrica(0.85, 150_000, 300_000), 0.7835616, 1e-6);
        Casi("3.8.2.3: con PR < 0.1f'cAg no hay tope", l.FactorParaSeccionAsimetrica(0.85, 40_000, 300_000), 0.85, 1e-12);
        Casi("3.8.2.3: en la zona de compresión no cambia", l.FactorParaSeccionAsimetrica(0.65, 320_000, 300_000), 0.65, 1e-12);

        // --- Una T: el diagrama P–My por corte de la superficie no es el meridiano de θ = 0° ---
        // T de patín 80×20 arriba y alma de 30, alto 60. Con θ = 0° (eje neutro vertical) la T no es
        // simétrica respecto de x: el estado da también Mx ≠ 0. El corte Mx = 0 (diagrama uniaxial
        // de verdad) gira el eje neutro hasta anular Mx.
        var t = ArmadosDeColumna.T(80, 60, 20, 30, ColumnasN6, 25, ColumnasConcreto, ColumnasAcero).Seccion;
        var meridiano = t.EstadoConCarga(0, 50_000)!;
        Check("T: el meridiano de θ = 0° tiene Mx ≠ 0", Math.Abs(meridiano.Mx) > 0.02 * Math.Abs(meridiano.My), $"Mx = {meridiano.Mx:0}, My = {meridiano.My:0}");
        var uniaxial = t.EjeNeutroPara(50_000, 0, 1)!;
        Casi("T: el corte uniaxial tiene Mx = 0", uniaxial.Mx / uniaxial.My, 0, 1e-6);
        Check("T: el eje neutro del corte no es vertical", Math.Abs(uniaxial.ThetaGrados) > 0.5 && Math.Abs(uniaxial.ThetaGrados - 360) > 0.5, $"θ = {uniaxial.ThetaGrados:0.00}°");
        var supT = t.Superficie();
        CasiRel("T: el corte de la superficie da el mismo My", supT.MomentoUniaxial(50_000, EjeDeFlexion.Y, 1, TipoDeResistencia.Nominal), uniaxial.My, 1e-6);
        // En P–Mx la T no es simétrica: con el patín comprimido (Mx > 0) el acero de tensión es el del
        // alma, y con el alma comprimida (Mx < 0) trabaja a tensión el del patín, que tiene más barras.
        // El corte de la superficie (interpolado) coincide con el eje neutro exacto de cada sentido.
        var corteX = supT.Corte(50_000, EjeDeFlexion.X, TipoDeResistencia.Nominal)!.Value;
        var patin = t.EjeNeutroPara(50_000, 1, 0)!;
        var alma = t.EjeNeutroPara(50_000, -1, 0)!;
        CasiRel("T: Mx⁺ del corte contra el exacto (patín comprimido)", corteX.Maximo, patin.Mx, 5e-3);
        CasiRel("T: Mx⁻ del corte contra el exacto (alma comprimida)", corteX.Minimo, alma.Mx, 5e-3);
        Check("T: los dos sentidos son distintos", Math.Abs(corteX.Maximo + corteX.Minimo) > 0.1 * corteX.Maximo, $"{corteX.Maximo:0} contra {-corteX.Minimo:0}");
    }

    [Seccion(32, "Columnas: requisitos por grado de ductilidad (6.4, 7.4, 8.4, 14.2.3, 14.7)")]
    private static void ColumnasRequisitos()
    {
        var armado = Columnas4040();
        ColumnaDeConcreto Columna(Ductilidad d, ArmadoDeColumna a, double pu = 60_000, bool plantaBaja = false, GrupoDeEstructura g = GrupoDeEstructura.B1) => new()
        {
            Armado = a,
            Ductilidad = d,
            AlturaLibre = 300,
            PlantaBaja = plantaBaja,
            Grupo = g,
            Combinaciones = new[] { new CombinacionDeColumna { Nombre = "sismo", Pu = pu, ConSismo = true } }
        };

        var simple = new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 10, SeparacionCentral = 15, LongitudConfinada = 60 };

        // Baja (6.4.4.4.2.4): so = el menor de 8·1.905 = 15.24, 20 y 40/4 = 10 → 10 cm;
        // lo = el mayor de 300/6 = 50, 40 y 60 → 60 cm. Media (7.4.4.2.2): lo mismo.
        var baja = RevisionDeColumnas.Revisar(Columna(Ductilidad.Baja, armado), simple);
        Casi("so en baja = b/4 = 10 cm (6.4.4.4.2.4)", baja.SeparacionConfinadaMaxima, 10, 1e-12);
        Casi("lo en baja = 60 cm (6.4.4.4.2.4)", baja.LongitudConfinadaRequerida, 60, 1e-12);
        var media = RevisionDeColumnas.Revisar(Columna(Ductilidad.Media, armado), simple);
        Casi("so en media = 10 cm (7.4.4.2.2)", media.SeparacionConfinadaMaxima, 10, 1e-12);

        // Alta: sin grapas solo las esquinas tienen soporte: hx = 2·14.095 = 28.19 cm;
        // so de la ec. 8.4.5.3 = 10 + (35 − 28.19)/3 = 12.27; so = el menor de 10, 6·1.905 = 11.43 y
        // 12.27 → 10 cm; fuera de lo (8.4.5.5) el menor de 15 y 8·1.905 = 15.24 → 15 cm.
        var alta = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, armado), simple);
        Casi("hx sin grapas = 28.19 cm", alta.Arreglo.Hx, 28.19, 1e-9);
        CasiRel("so de la ec. 8.4.5.3 = 12.27 cm", ReglasDeColumnas.SoPorHx(28.19), 12.27, 1e-9);
        Casi("so en alta = 10 cm (8.4.5.3)", alta.SeparacionConfinadaMaxima, 10, 1e-12);
        Casi("fuera de lo en alta = 15 cm (8.4.5.5)", alta.SeparacionCentralMaxima, 15, 1e-12);
        var enPlantaBaja = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, armado, plantaBaja: true), simple);
        Casi("en planta baja lo = H/2 = 150 cm (8.4.5.1.1)", enPlantaBaja.LongitudConfinadaRequerida, 150, 1e-12);

        // Ash en alta (tabla 8.4.5.4) con s = 10: Ach = 32² = 1 024, Ag/Ach − 1 = 0.5625;
        // a) 0.3·0.5625·250/4 200 = 0.0100446; b) 0.09·250/4 200 = 0.0053571 → a).
        // Ash = 0.0100446·10·32 = 3.2143 cm². Un #3 de dos ramas da 1.4251: no cumple.
        var ashX = ColumnasRev(alta, "Ash de las ramas paralelas a x en lo");
        CasiRel("Ash requerido = 3.2143 cm² (tabla 8.4.5.4.a)", ashX.Limite, 3.2142857, 1e-6);
        Check("#3 de dos ramas no alcanza Ash", !ashX.Cumple);

        // #4 con una grapa en cada dirección: 3·1.26677 = 3.8003 cm² ≥ 3.2143: cumple.
        var conGrapas = new RefuerzoTransversal
        {
            Estribo = ColumnasN4, GrapasParalelasAX = 1, GrapasParalelasAY = 1, SeparacionConfinada = 10, SeparacionCentral = 15,
            LongitudConfinada = 60
        };
        var alta2 = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, armado), conGrapas);
        CasiRel("Ash colocado con #4 y una grapa = 3.8003 cm²", ColumnasRev(alta2, "Ash de las ramas paralelas a x en lo").Valor, 3.8003060, 1e-6);
        Check("con #4 y grapas cumple Ash", ColumnasRev(alta2, "Ash de las ramas paralelas a y en lo").Cumple);
        Casi("con las grapas hx = 14.095 cm", alta2.Arreglo.Hx, 14.095, 1e-9);

        // Carga alta: Pu = 200 000 > 0.3·1 600·250 = 120 000 → c) 0.2·kf·kn·Pu/(fyt·Ach) con
        // kf = el mayor de 1 y 250/1 750 + 0.6 = 0.743 → 1, nl = 8 soportadas → kn = 8/6:
        // 0.2·1·1.3333·200 000/(4 200·1 024) = 0.0124008 > 0.0100446 → Ash = 3.9683 cm² > 3.8003: no cumple.
        var cargada = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, armado, pu: 200_000), conGrapas);
        var ashC = ColumnasRev(cargada, "Ash de las ramas paralelas a x en lo");
        CasiRel("Ash con carga alta = 3.9683 cm² (tabla 8.4.5.4.c)", ashC.Limite, 3.9682540, 1e-6);
        Check("con carga alta el mismo arreglo ya no cumple", !ashC.Cumple);
        Check("con carga alta hx ≤ 20 cm y todas soportadas", ColumnasRev(cargada, "Separación hx").Cumple && ColumnasRev(cargada, "sin soporte lateral").Cumple);
        Check("sin grapas, con carga alta faltan barras soportadas (8.4.5.2.f)",
            !ColumnasRev(RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, armado, pu: 200_000), simple), "Barras del perímetro sin soporte lateral").Cumple);

        // Geometría: 25×60 en alta no llega a 30 cm (8.4.2.1); 25/60 = 0.417 ≥ 0.4 (8.4.2.2).
        var angosta = ArmadosDeColumna.Rectangular(25, 60, ColumnasN6, 0, null, 2, null, ColumnasConcreto, ColumnasAcero);
        var rAngosta = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, angosta), simple);
        Check("25 cm no cumple la dimensión mínima de alta (8.4.2.1)", !ColumnasRev(rAngosta, "Dimensión transversal mínima").Cumple);
        CasiRel("25/60 = 0.4167 (8.4.2.2)", ColumnasRev(rAngosta, "Menor dimensión entre la perpendicular").Valor, 25.0 / 60, 1e-9);
        Check("en baja y Subgrupo B2 los 25 cm sí cumplen (6.4.2.1.1)",
            ColumnasRev(RevisionDeColumnas.Revisar(Columna(Ductilidad.Baja, angosta, g: GrupoDeEstructura.B2), simple), "Dimensión transversal mínima").Cumple);

        // Cuantías: 12#10 en 40×40: 12·7.91730 = 95.008 cm² → ρ = 0.05938: pasa de 0.04 (alta) y no de 0.06 (baja).
        var cargadaDeAcero = ArmadosDeColumna.Rectangular(40, 40, ColumnasN10, 2, null, 2, null, ColumnasConcreto, ColumnasAcero);
        CasiRel("ρ = 0.05938", cargadaDeAcero.Seccion.Cuantia, 0.0593800, 1e-4);
        Check("ρ > 0.04 no cumple en alta (8.4.4.1)", !ColumnasRev(RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, cargadaDeAcero), simple), "Cuantía máxima").Cumple);
        Check("ρ < 0.06 cumple en baja (6.4.3.1.1)", ColumnasRev(RevisionDeColumnas.Revisar(Columna(Ductilidad.Baja, cargadaDeAcero), simple), "Cuantía máxima").Cumple);

        // Media: 60×60 con solo 4#8. Centros a 4 + 0.9525 + 1.27 = 6.2225 cm de la cara: separación
        // 60 − 12.445 = 47.555 > el mayor de 20 y 60/3 = 20 (7.4.4.1.1); ρ = 4·5.06707/3 600 = 0.00563 < 0.01.
        var esquinas = ArmadosDeColumna.Rectangular(60, 60, ColumnasN8, 0, null, 0, null, ColumnasConcreto, ColumnasAcero);
        var rEsquinas = RevisionDeColumnas.Revisar(Columna(Ductilidad.Media, esquinas), simple);
        CasiRel("separación entre centros = 47.555 cm", ColumnasRev(rEsquinas, "Separación entre centros").Valor, 47.555, 1e-9);
        Check("47.555 > 20 no cumple 7.4.4.1.1", !ColumnasRev(rEsquinas, "Separación entre centros").Cumple);
        Check("ρ = 0.0056 no cumple el mínimo de 0.01", !ColumnasRev(rEsquinas, "Cuantía mínima").Cumple);

        // 14.2.3: la separación libre mínima es el mayor de 1.5·1.905 = 2.86, 1.5·2 = 3 y 4 → 4 cm.
        Casi("separación libre mínima con #6 = 4 cm (14.2.3)", ColumnasRev(baja, "Separación libre entre barras").Limite, 4, 1e-12);
        // Cuatro barras en una circular: menos de seis (6.4.4.1.1).
        var circular = ArmadosDeColumna.Circular(40, 4, ColumnasN8, ColumnasConcreto, ColumnasAcero);
        Check("cuatro barras en una circular no cumplen (6.4.4.1.1)",
            !ColumnasRev(RevisionDeColumnas.Revisar(Columna(Ductilidad.Baja, circular), simple), "Número de barras").Cumple);

        // T de 80×60 (patín de 20, alma de 30), recubrimiento 4: el núcleo es la unión de los de sus dos
        // estribos: patín 72×12 = 864, alma 22×52 = 1 144, menos el traslape 22×12 = 264 → Ach = 1 744 cm².
        // Ag/Ach − 1 = 2 800/1 744 − 1 = 0.60550 → Ash/(s·bc) = 0.3·0.6055·250/4 200 = 0.010813; con s = 10,
        // las ramas paralelas a y del patín (bc = 72) piden 0.010813·10·72 = 7.785 cm²: un #3 de dos ramas no alcanza.
        var t = ArmadosDeColumna.T(80, 60, 20, 30, ColumnasN6, 25, ColumnasConcreto, ColumnasAcero);
        Casi("Ach de la T = 1 744 cm²", t.AreaDelNucleo, 1744, 1e-9);
        var rT = RevisionDeColumnas.Revisar(Columna(Ductilidad.Alta, t), simple);
        var ashPatin = ColumnasRev(rT, "Ash de las ramas paralelas a y en lo, brazo 1");
        CasiRel("T: Ash de las ramas en y del patín = 7.785 cm²", ashPatin.Limite, 0.3 * (2800.0 / 1744 - 1) * 250 / 4200 * 10 * 72, 1e-9);
        Check("T: sin grapas en el patín no cumple Ash", !ashPatin.Cumple);

        // Alta: 1.25Ld de #6 contra H/2 (8.4.4.4): Ld = 4 200·1.905/(6.6·15.8114) = 76.67 cm (tabla 14.4.2.4)
        // → 1.25·76.67 = 95.84 ≤ 150. Traslape clase B: 1.3·76.67 = 99.67 cm ≤ H/2 = 150 (8.4.4.5).
        CasiRel("1.25Ld de #6 = 95.84 cm (8.4.4.4)", ColumnasRev(alta, "1.25Ld").Valor, 95.8386, 1e-4);
        CasiRel("traslape clase B en alta = 99.67 cm (8.4.4.5)", alta.Traslape!.Longitud, 99.6722, 1e-4);
        Check("en alta el traslape va en la mitad central (de H/4 a 3H/4)", alta.Traslape.Obligatoria && Math.Abs(alta.Traslape.Desde - 75) < 1e-9 && Math.Abs(alta.Traslape.Hasta - 225) < 1e-9);

        // Baja, todo en compresión (Pu = 300 t con 1 t-m: e = 0.33 cm): traslape a compresión (14.5.5.1)
        // = 0.0073·4 200·1.905 = 58.41 cm. Los estribos #3 de dos ramas a 15 cm dan 1.4251 cm² en cada
        // dirección, más que 0.0015·40·15 = 0.9: se permite ×0.83 (6.4.4.3.2.1.a): 0.83·58.41 = 48.48 cm.
        var compresion = RevisionDeColumnas.Revisar(new ColumnaDeConcreto
        {
            Armado = armado, Ductilidad = Ductilidad.Baja, AlturaLibre = 300,
            Combinaciones = new[] { new CombinacionDeColumna { Nombre = "carga", Pu = 300_000, MuxInferior = 100_000, MuxSuperior = -100_000 } }
        }, simple);
        Igual("con toda la sección comprimida el traslape es a compresión", compresion.Traslape!.Tipo, "a compresión");
        CasiRel("Ltc = 0.83·0.0073·4 200·1.905 = 48.48 cm (14.5.5.1 y 6.4.4.3.2.1.a)", compresion.Traslape.Longitud, 48.4797, 1e-4);
    }

    [Seccion(33, "Columnas: cortante con carga axial y por capacidad (5.5, 6.4.3.2, 7.4.3, 8.4.6)")]
    private static void ColumnasCortante()
    {
        var armado = Columnas4040();
        var t = new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 10, SeparacionCentral = 15, LongitudConfinada = 60 };

        // Baja: Vu del análisis. Vx: bw = 40, d = 0.8·40 = 32 (5.5.2.3.a); acero de tensión del lado
        // x < 0: 3#6 = 8.5507 → ρ = 8.5507/1 280 = 0.006680.
        //   Pu = 60 000: Pu/6Ag = 60 000/9 600 = 6.25 (≤ 0.05·250 = 12.5);
        //   5.5.3.1.1.a: (0.5·15.8114 + 6.25)·1 280 = 18 119.3; 5.5.3.1.1.b: (2·0.006680^⅓·15.8114 + 6.25)·1 280 = 15 623.3 → a).
        //   Vs (s = 15) = 2·0.712557·4 200·32/15 = 12 769.0; VR = 0.75(18 119.3 + 12 769.0) = 23 166.2 kg.
        var baja = RevisionDeColumnas.Revisar(new ColumnaDeConcreto
        {
            Armado = armado, Ductilidad = Ductilidad.Baja, AlturaLibre = 300,
            Combinaciones = new[] { new CombinacionDeColumna { Nombre = "1.1(CM+CV)+SX", Pu = 60_000, Vux = 15_000, ConSismo = true } }
        }, t);
        CasiRel("Vc con Pu = 60 t (5.5.3.1.1.a)", baja.CortanteX!.VcFuera, 18_119.289, 1e-6);
        CasiRel("VR fuera de lo = 23 166.2 kg", baja.CortanteX.VRFuera, 23_166.238, 1e-6);
        Casi("en baja el cortante de diseño es el del análisis", baja.CortanteX.VDiseno, 15_000, 1e-9);
        Check("cumple", ColumnasRev(baja, "Cortante en x, fuera de lo").Cumple);

        // Alta: cortante por capacidad (8.4.6.1.1). Con c = 15 y 1.25fy = 5 250 (θ = 90°):
        //   a = 12.75, Cc = 212.5·40·12.75 = 108 375; arriba ε = 0.001819 → 3 638.0 − 212.5;
        //   en medio ε = −0.001 → −2 000; abajo ε = −0.003819 → −5 250:
        //   Ppr = 108 375 + 8.5507·3 425.5 − 5.7005·2 000 − 8.5507·5 250 = 81 373.35 kg y
        //   Mpr = 108 375·(20 − 6.375) + 8.5507·3 425.5·14.095 + 8.5507·5 250·14.095 = 2 522 197.6 kg-cm.
        // Con las combinaciones de sismo entre Pu = 15 000 y 81 373.35, el mayor Mpr sale en 81 373.35:
        //   Ve = 2·2 522 197.6/300 = 16 814.65 kg.
        // Con Pu = 15 000 < Ag·f'c/20 = 20 000 y el sismo dando todo Ve, Vc = 0 en lo (8.4.6.2.1):
        //   VR = 0.75·Vs(s = 10) = 0.75·2·0.712557·4 200·32/10 = 0.75·19 153.5 = 14 365.2 < 16 814.65 → no cumple.
        //   Fuera de lo, Vc(15 000) = (7.9057 + 1.5625)·1 280 = 12 119.3 y VR = 0.75(12 119.3 + 12 769.0) = 18 666.2 → cumple.
        var sismo = new[]
        {
            new CombinacionDeColumna { Nombre = "1.1(CM+CV)+SX", Pu = 81_373.35016933046, Vux = 5_000, ConSismo = true },
            new CombinacionDeColumna { Nombre = "0.9CM−SX", Pu = 15_000, Vux = -4_000, ConSismo = true }
        };
        var col = new ColumnaDeConcreto { Armado = armado, Ductilidad = Ductilidad.Alta, AlturaLibre = 300, Combinaciones = sismo };
        var alta = RevisionDeColumnas.Revisar(col, t);
        CasiRel("Mpr con 1.25fy y la Pu que da el mayor momento (8.4.6.1.1)", alta.CortanteX!.MprPositivo, 2_522_197.62, 1e-6);
        CasiRel("Ve = (Mpr⁺ + Mpr⁻)/H = 16 814.65 kg", alta.CortanteX.Ve, 16_814.651, 1e-6);
        Check("Vc = 0 en lo con Pu < Ag·f'c/20 (8.4.6.2.1)", alta.CortanteX.VcNulo && alta.CortanteX.VcEnLo == 0);
        CasiRel("VR en lo = 0.75·Vs = 14 365.2 kg", alta.CortanteX.VREnLo, 14_365.157, 1e-6);
        Check("en lo no cumple con #3 a 10 cm", !ColumnasRev(alta, "Cortante en x, zona confinada").Cumple);
        CasiRel("VR fuera de lo = 18 666.2 kg", alta.CortanteX.VRFuera, 18_666.238, 1e-6);
        Check("fuera de lo sí cumple", ColumnasRev(alta, "Cortante en x, fuera de lo").Cumple);

        // Con s = 7.5 en lo: Vs = 25 538.1 → VR = 19 153.5 ≥ 16 814.65.
        var cerrado = RevisionDeColumnas.Revisar(col, new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 7.5, SeparacionCentral = 15, LongitudConfinada = 60 });
        CasiRel("con s = 7.5 cm, VR en lo = 19 153.5 kg", cerrado.CortanteX!.VREnLo, 19_153.543, 1e-6);
        Check("y cumple", ColumnasRev(cerrado, "Cortante en x, zona confinada").Cumple);

        // El límite de la sección (5.5.2.2) usa el Vc de la ecuación, no el anulado:
        // 0.75(12 119.3 + 2.2·15.8114·1 280) = 42 483.1 kg.
        CasiRel("límite de la sección con el Vc de la ecuación (5.5.2.2)", ColumnasRev(alta, "Dimensiones de la sección por cortante en x").Limite, 42_483.118, 1e-6);

        // Av mínimo (6.4.3.2.1) con s = 15: el mayor de 0.2·15.8114 = 3.16 y 3.5 → 3.5·40·15/4 200 = 0.5 cm².
        Casi("Av mínimo = 0.5 cm² (6.4.3.2.1)", ColumnasRev(alta, "Refuerzo mínimo por cortante en x").Limite, 0.5, 1e-9);

        // Ve limitado por las vigas (8.4.6.1.1): si las vigas solo dan 12 000 kg, ese es Ve (pero no menos que Vu).
        var limitada = RevisionDeColumnas.Revisar(col with { CortanteMaximoPorVigasX = 12_000 }, t);
        Casi("Ve limitado por las vigas", limitada.CortanteX!.Ve, 12_000, 1e-9);
    }

    [Seccion(34, "Columnas: columna fuerte–viga débil y cortante en el nudo (6.4.2.2, 7.4.2.2, 8.4.3, 6.9, 8.5)")]
    private static void ColumnasNudos()
    {
        var sup = Columnas4040().Seccion.Superficie();

        // Columnas nominales (fy, FR = 1), θ = 90°:
        //   abajo con c = 12: a = 10.2, Cc = 86 700; arriba ε = 0.001524 → 3 047.5 − 212.5; en medio ε = −0.002 → −4 000;
        //   abajo −4 200: P = 52 226.5 kg, Mn = 2 139 702.0 kg-cm;
        //   la otra carga de la misma columna, c = 15: P = 90 351.6 kg, Mn = 2 395 649.6 → manda la menor, 2 139 702.0;
        //   arriba con c = 10: P = 31 587.2 kg, Mn = 1 914 641.3 kg-cm.
        // ΣMnc = 2 139 702.0 + 1 914 641.3 = 4 054 343.3 kg-cm (igual en los dos sentidos: secciones simétricas).
        var abajo = new ColumnaEnNudo { Superficie = sup, CargasAxiales = new[] { 52_226.47335177618, 90_351.57331458923 } };
        var arriba = new ColumnaEnNudo { Superficie = sup, CargasAxiales = new[] { 31_587.199840687485 } };
        var cumple = NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
        {
            Nombre = "Nudo B-2", Ductilidad = Ductilidad.Alta, ColumnaInferior = abajo, ColumnaSuperior = arriba,
            VigasSentidoPositivo = 3_000_000, VigasSentidoNegativo = 3_000_000
        });
        CasiRel("ΣMnc con la Pu de menor momento = 4 054 343 kg-cm (8.4.3.2)", cumple.SumaColumnasPositivo, 4_054_343.22, 1e-6);
        Casi("el factor de alta es 1.2", cumple.Factor, 1.2, 1e-12);
        Check("4 054 343 ≥ 1.2·3 000 000 = 3 600 000: cumple", cumple.Cumple);

        // Con vigas de ΣMprb = 3 500 000: 1.2·3 500 000 = 4 200 000 > 4 054 343 → no cumple.
        var noCumple = NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
        {
            Nombre = "Nudo C-2", Ductilidad = Ductilidad.Alta, ColumnaInferior = abajo, ColumnaSuperior = arriba,
            VigasSentidoPositivo = 3_500_000, VigasSentidoNegativo = 3_000_000
        });
        Check("1.2·3 500 000 = 4 200 000 > 4 054 343: no cumple en el sentido positivo", !noCumple.Revisiones[0].Cumple);
        Check("en el sentido negativo sí", noCumple.Revisiones[1].Cumple);

        // Baja: factor 1.0 con ΣMnb = 4 000 000 < 4 054 343: cumple; media: 1.2·3 500 000 no.
        Check("baja: ΣMnc > ΣMnb cumple con 4 000 000 (6.4.2.2.2)", NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
        {
            Ductilidad = Ductilidad.Baja, ColumnaInferior = abajo, ColumnaSuperior = arriba, VigasSentidoPositivo = 4_000_000, VigasSentidoNegativo = 4_000_000
        }).Cumple);
        Check("media: 1.2ΣMnb no cumple con 3 500 000 (7.4.2.2.2)", !NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
        {
            Ductilidad = Ductilidad.Media, ColumnaInferior = abajo, ColumnaSuperior = arriba, VigasSentidoPositivo = 3_500_000, VigasSentidoNegativo = 3_500_000
        }).Cumple);

        // Azotea: sin columna arriba y Pu = 31 587 < Ag·f'c/10 = 40 000 → no se revisa (8.4.3.1).
        var azotea = NudosDeColumnas.ColumnaFuerte(new NudoDeMarco
        {
            Ductilidad = Ductilidad.Alta, ColumnaInferior = arriba, VigasSentidoPositivo = 9_000_000, VigasSentidoNegativo = 9_000_000
        });
        Check("en azotea con poca carga no se revisa (8.4.3.1)", azotea.Revisiones.Count == 0 && azotea.Avisos.Count == 1);

        // Cortante en el nudo, alta (8.5.5): columna 40×40, vigas de 30 cm con 3#6 arriba
        // (8.55069 cm²) y 3#5 abajo (5.93798 cm²), Vcol = 10 000 kg.
        //   Vuj = 1.25·4 200·(8.55069 + 5.93798) − 10 000 = 44 891.1 + 31 174.4 − 10 000 = 66 065.5 kg.
        //   Aj = 40·el menor de (30 + 40)/2 = 35, 30 + 40 y 40 = 40·35 = 1 400 cm² (6.9.5.2.2).
        //   Columna y viga continuas, nudo confinado: VRj = 5.5·0.85·15.8114·1 400 = 103 485.5 kg (tabla 8.5.5.3).
        var a3n6 = 3 * ColumnasN6.AreaCm2;
        var a3n5 = 3 * CatalogoVarillas.Numero(5).AreaCm2;
        var interior = NudosDeColumnas.Cortante(new NudoACortante
        {
            Nombre = "Nudo B-2 en x", Ductilidad = Ductilidad.Alta, Concreto = ColumnasConcreto, PeralteDelNudo = 40, AnchoDeColumna = 40,
            AnchoDeViga = 30, AsSuperiorIzquierda = a3n6, AsInferiorIzquierda = a3n5, AsSuperiorDerecha = a3n6, AsInferiorDerecha = a3n5,
            CortanteDeColumna = 10_000, ConfinadoPorVigasTransversales = true, PeralteDeViga = 50, DiametroDeBarraDeViga = 1.905
        });
        CasiRel("Vuj = 66 065.5 kg (8.5.5.1)", interior.Vuj, 66_065.502, 1e-6);
        Casi("Aj = 1 400 cm² (6.9.5.2.2)", interior.AreaEfectiva, 1400, 1e-9);
        CasiRel("VRj = 5.5·0.85·√f'c·Aj = 103 485.5 kg (tabla 8.5.5.3)", interior.VRj, 103_485.536, 1e-6);
        Check("el nudo interior cumple", interior.Cumple);

        // Nudo exterior (viga de un lado), sin confinar: Vuj = 44 891.1 − 10 000 = 34 891.1;
        // VRj = 3.5·0.85·15.8114·1 400 = 65 854.4 → cumple. Con 6#6 arriba (17.1014): Vuj = 79 782.2 → no cumple.
        var exterior = new NudoACortante
        {
            Nombre = "Nudo A-2 en x", Ductilidad = Ductilidad.Alta, Concreto = ColumnasConcreto, PeralteDelNudo = 40, AnchoDeColumna = 40,
            AnchoDeViga = 30, AsSuperiorIzquierda = a3n6, AsInferiorIzquierda = a3n5, CortanteDeColumna = 10_000, VigaContinua = false,
            PeralteDeViga = 50, DiametroDeBarraDeViga = 1.905
        };
        var rExterior = NudosDeColumnas.Cortante(exterior);
        CasiRel("exterior: VRj = 3.5·0.85·√f'c·Aj = 65 854.4 kg", rExterior.VRj, 65_854.432, 1e-6);
        CasiRel("exterior: Vuj = 34 891.1 kg", rExterior.Vuj, 34_891.116, 1e-6);
        Check("el exterior con 3#6 cumple", rExterior.Cumple);
        Check("con 6#6 arriba ya no", !NudosDeColumnas.Cortante(new NudoACortante
        {
            Nombre = "Nudo A-2 en x", Ductilidad = Ductilidad.Alta, Concreto = ColumnasConcreto, PeralteDelNudo = 40, AnchoDeColumna = 40,
            AnchoDeViga = 30, AsSuperiorIzquierda = 2 * a3n6, AsInferiorIzquierda = a3n5, CortanteDeColumna = 10_000, VigaContinua = false
        }).Cumple);

        // 8.5.2.5: el peralte del nudo, al menos 20·1.905 = 38.1 cm y h/2 = 25: 40 ≥ 38.1.
        Casi("peralte mínimo del nudo = 20db = 38.1 cm (8.5.2.5.a)", ColumnasRev(interior, "peralte del nudo").Limite, 38.1, 1e-9);

        // Baja (6.9): fuerzas con fy (Mn): Vuj = 4 200·14.48867 − 10 000 = 50 852.4; tabla 6.9.5.2.1 con FR = 0.75:
        // continuas y confinado, 6.4·0.75·15.8114·1 400 = 106 252.5 kg.
        var baja = NudosDeColumnas.Cortante(new NudoACortante
        {
            Ductilidad = Ductilidad.Baja, Concreto = ColumnasConcreto, PeralteDelNudo = 40, AnchoDeColumna = 40, AnchoDeViga = 30,
            AsSuperiorIzquierda = a3n6, AsInferiorDerecha = a3n5, AsSuperiorDerecha = a3n6, AsInferiorIzquierda = a3n5,
            CortanteDeColumna = 10_000, ConfinadoPorVigasTransversales = true
        });
        CasiRel("baja: Vuj con fy = 50 852.4 kg (6.9.4.2.3)", baja.Vuj, 50_852.401, 1e-6);
        CasiRel("baja: VR = 6.4·0.75·√f'c·Aj = 106 252.5 kg (tabla 6.9.5.2.1)", baja.VRj, 106_252.529, 1e-6);
    }

    [Seccion(35, "Columnas: esbeltez y amplificación de momentos (3.3.5)")]
    private static void ColumnasEsbeltez()
    {
        // 30×30 con 4#8, H = 400 cm, k = 1, βdns = 0.6, Pu = 60 t.
        //   Ig = 30⁴/12 = 67 500 cm⁴, r = √(67 500/900) = 8.6603, H'/r = 400/8.6603 = 46.19.
        //   Ec = 14 000√250 = 221 359.4 (tabla 2.2.1, clase 1, caliza).
        //   (EI)ef = 0.4·221 359.4·67 500/1.6 = 3.73544×10⁹ kg-cm² (ec. 3.3.5.2.4.1.e).
        //   Pc = π²·3.73544×10⁹/400² = 230 420.7 kg; 0.75Pc = 172 815.6.
        var s = ArmadosDeColumna.Rectangular(30, 30, ColumnasN8, 0, null, 0, null, ColumnasConcreto, ColumnasAcero).Seccion;
        var datos = new DatosDeEsbeltez();

        // Curvatura sencilla con M1 = M2 = 2 t-m: M1/M2 = 1 → límite 34 − 12 = 22 < 46.19: no se desprecia.
        // Cm = 0.6 + 0.4 = 1; Fab = 1/(1 − 60 000/172 815.6) = 1.531842; Mc = 1.531842·200 000 = 306 368.3 kg-cm.
        var e1 = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, 200_000, 200_000, 0, 0, 0.6, datos, 400);
        CasiRel("H'/r = 46.19", e1.EsbeltezEfectiva, 46.188022, 1e-7);
        Casi("límite para despreciar = 22 (3.3.5.2.1.1)", e1.LimiteParaDespreciar, 22, 1e-12);
        Check("no se desprecia", !e1.Despreciable && e1.RevisarALoLargo);
        CasiRel("Pc = 230 420.7 kg (ec. 3.3.5.2.4.1.d)", e1.Pc, 230_420.749, 1e-7);
        CasiRel("Fab = 1.531842 (ec. 3.3.5.2.4.1.b)", e1.Fab, 1.5318415, 1e-7);
        CasiRel("Mc = Fab·M2 = 306 368.3 kg-cm", e1.Mc, 306_368.30, 1e-7);

        // Curvatura doble con M1 = −1.5 y M2 = 2 t-m: M1/M2 = −0.75 → límite 43 < 46.19: no se desprecia,
        // pero Cm = 0.6 − 0.3 = 0.3 → 0.4 y Fab = 0.4/0.6528 = 0.613 → 1 (Fab ≥ 1): Mc = M2.
        var e2 = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, -150_000, 200_000, 0, 0, 0.6, datos, 400);
        Casi("Cm mínimo 0.4 (ec. 3.3.5.2.4.1.c)", e2.Cm, 0.4, 1e-12);
        Casi("Fab no baja de 1", e2.Fab, 1.0, 1e-12);

        // Con H = 350: H'/r = 40.41 < 34 + 12 = 46 en curvatura doble → se desprecia.
        Check("con H = 350 y curvatura doble se desprecia (3.3.5.2.1.1)",
            EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, -200_000, 200_000, 0, 0, 0.6, datos, 350).Despreciable);

        // Momento mínimo (3.3.5.2.4.3 con 5.3.2): M2 = 0.5 t-m < Pu·emín = 60 000·2 = 120 000 →
        // M2 = 120 000 y Cm = 1: Mc = 1.531842·120 000 = 183 821.0 kg-cm.
        var e3 = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, 50_000, 50_000, 0, 0, 0.6, datos, 400);
        CasiRel("con la excentricidad mínima, Mc = 183 821 kg-cm", e3.Mc, 183_820.98, 1e-7);
        Casi("y Cm = 1", e3.Cm, 1, 1e-12);

        // Sin restricción lateral (3.3.5.2.5): Fas = 1/(1 − λest) con λest = 0.1 → 1.111111 (ec. 3.3.5.2.5.2.a).
        // Extremo inferior: Mns = 0.5 t-m y Ms = 1.5 t-m → M = 50 000 + 1.1111·150 000 = 216 666.7 kg-cm.
        // Con k = 1.2: H'/r = 55.43 < 35/√(60 000/(250·900)) = 67.78 → sin revisión a lo largo (3.3.5.2.5.5).
        var lateral = new DatosDeEsbeltez { Restringida = false, FactorK = 1.2, Fas = EsbeltezDeColumnas.FasPorIndiceDeEstabilidad(0.1) };
        CasiRel("Fas con λest = 0.1", lateral.Fas!.Value, 1.1111111, 1e-7);
        var e4 = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, 200_000, -200_000, 150_000, -150_000, 0.6, lateral, 400);
        CasiRel("extremo inferior M = Mns + Fas·Ms = 216 666.7 kg-cm", e4.MomentoInferior, 216_666.667, 1e-7);
        CasiRel("extremo superior con su signo", e4.MomentoSuperior, -216_666.667, 1e-7);
        Check("no restringida nunca se desprecia; aquí no pide la revisión a lo largo", !e4.Despreciable && !e4.RevisarALoLargo);

        // Sin datos del entrepiso, Fas con la columna sola: k = 1.2, βds = 0 → (EI)ef = 0.4EcIg,
        // Pc = π²·0.4·221 359.4·67 500/480² = 256 023.1 → Fas = 1/(1 − 60 000/192 017.3) = 1.454486.
        var sinDatos = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, 200_000, -200_000, 150_000, -150_000, 0.6,
            new DatosDeEsbeltez { Restringida = false, FactorK = 1.2 }, 400);
        CasiRel("Fas estimado con la columna sola = 1.454486", sinDatos.Fas, 1.4544859, 1e-6);

        // Y si con la columna sola Pu ≥ 0.75Pc (200 000 ≥ 0.75·256 023.1 = 192 017.3 kg), Fas = 1/(1 − Pu/0.75Pc) es
        // infinito (ec. 3.3.5.2.5.2.b): la columna es inestable. Antes salía «estable», con los momentos de los extremos
        // infinitos (NaN si la parte lateral era cero) y sin revisión de estabilidad en ese eje.
        var sinDatosInestable = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 200_000, 200_000, -200_000, 150_000, -150_000, 0.6,
            new DatosDeEsbeltez { Restringida = false, FactorK = 1.2 }, 400);
        Check("Fas infinito con la columna sola: inestable", !sinDatosInestable.Estable && double.IsPositiveInfinity(sinDatosInestable.Fas));
        CasiRel("con la Pc de la columna sola = 256 023.1 kg", sinDatosInestable.Pc, 256_023.1, 1e-6);
        Check("y los momentos sin amplificar, finitos", sinDatosInestable.MomentoInferior == 200_000 && sinDatosInestable.MomentoSuperior == -200_000);
        var noRestringida = new ColumnaDeConcreto
        {
            Armado = ArmadosDeColumna.Rectangular(30, 30, ColumnasN8, 0, null, 0, null, ColumnasConcreto, ColumnasAcero),
            Ductilidad = Ductilidad.Baja, AlturaLibre = 400, EsbeltezEnX = new DatosDeEsbeltez { Restringida = false, FactorK = 1.2 },
            Combinaciones = new[]
            {
                new CombinacionDeColumna
                {
                    Nombre = "sismo", Pu = 200_000, MuxInferior = 200_000, MuxSuperior = -200_000, MuxInferiorLateral = 150_000, MuxSuperiorLateral = -150_000, BetaDns = 0.6
                }
            }
        };
        var ri = RevisionDeColumnas.Revisar(noRestringida, new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 7.5, SeparacionCentral = 15, LongitudConfinada = 70 });
        var estX = ri.Revisiones.First(x => x.Concepto.StartsWith("Estabilidad de la columna (Mx)", StringComparison.Ordinal));
        CasiRel("la revisión de estabilidad en x: Pu/0.75Pc = 200 000/192 017.3 = 1.04157 (3.3.5.2.5.2)", estX.Indice, 200_000 / (0.75 * 256_023.1), 1e-6);
        Check("y no cumple, como la flexocompresión", !estX.Cumple && !ColumnasRev(ri, "Flexocompresión: sismo").Cumple);

        // Fas infinito que viene del entrepiso (λest ≥ 1): no hay Pc de la columna sola que comparar; la revisión dice inestable.
        var entrepiso = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 60_000, 200_000, -200_000, 150_000, -150_000, 0.6,
            new DatosDeEsbeltez { Restringida = false, FactorK = 1.2, Fas = EsbeltezDeColumnas.FasPorIndiceDeEstabilidad(1.1) }, 400);
        Check("Fas del entrepiso infinito (λest = 1.1): inestable, Pc = 0", !entrepiso.Estable && entrepiso.Pc == 0);
        var re = RevisionDeColumnas.Revisar(noRestringida with
        {
            EsbeltezEnX = new DatosDeEsbeltez { Restringida = false, FactorK = 1.2, Fas = EsbeltezDeColumnas.FasPorIndiceDeEstabilidad(1.1) },
            Combinaciones = new[]
            {
                new CombinacionDeColumna
                {
                    Nombre = "sismo", Pu = 60_000, MuxInferior = 200_000, MuxSuperior = -200_000, MuxInferiorLateral = 150_000, MuxSuperiorLateral = -150_000, BetaDns = 0.6
                }
            }
        }, new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 7.5, SeparacionCentral = 15, LongitudConfinada = 70 });
        Check("y su revisión no cumple (1 = estable)", !re.Revisiones.First(x => x.Concepto.StartsWith("Estabilidad de la columna (Mx)", StringComparison.Ordinal)).Cumple);

        // El criterio de 3.3.5.1.2.b: Q·δ/h = 4·1.2/300 = 0.016 > 0.08·V/Wu = 0.08·50/400 = 0.01 → no restringida.
        Check("Q·δ/h = 0.016 > 0.01: no restringida (3.3.5.1.2.b)", !EsbeltezDeColumnas.EsRestringida(4, 1.2, 300, 50_000, 400_000));
        Check("con δ = 0.6 cm: 0.008 ≤ 0.01, restringida", EsbeltezDeColumnas.EsRestringida(4, 0.6, 300, 50_000, 400_000));

        // Inestable: Pu = 180 000 ≥ 0.75Pc = 172 815.6 → Fab infinito y la revisión no cumple.
        var inestable = EsbeltezDeColumnas.Amplificar(s, EjeDeFlexion.X, 180_000, 200_000, 200_000, 0, 0, 0.6, datos, 400);
        Check("Pu ≥ 0.75Pc: inestable", !inestable.Estable);
        var columna = new ColumnaDeConcreto
        {
            Armado = ArmadosDeColumna.Rectangular(30, 30, ColumnasN8, 0, null, 0, null, ColumnasConcreto, ColumnasAcero),
            Ductilidad = Ductilidad.Baja, AlturaLibre = 400,
            Combinaciones = new[] { new CombinacionDeColumna { Nombre = "carga", Pu = 180_000, MuxInferior = 200_000, MuxSuperior = 200_000 } }
        };
        var r = RevisionDeColumnas.Revisar(columna, new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 7.5, SeparacionCentral = 15, LongitudConfinada = 70 });
        Check("la revisión de la columna inestable no cumple", !ColumnasRev(r, "Estabilidad de la columna").Cumple && !ColumnasRev(r, "Flexocompresión: carga").Cumple);

        // En la revisión, la demanda amplificada entra además de los dos extremos.
        var conAmplificacion = RevisionDeColumnas.Revisar(columna with
        {
            Combinaciones = new[] { new CombinacionDeColumna { Nombre = "carga", Pu = 60_000, MuxInferior = 200_000, MuxSuperior = 200_000 } }
        }, new RefuerzoTransversal { Estribo = ColumnasN3, SeparacionConfinada = 7.5, SeparacionCentral = 15, LongitudConfinada = 70 });
        // My = 0 en los dos extremos: en y gobierna la excentricidad mínima y se revisa aparte, sola:
        // Mcy = 1.531842·60 000·2 = 183 821.0 kg-cm (3.3.5.2.4.3, cada eje por separado).
        var amplificada = conAmplificacion.Demandas.Single(d => d.Ubicacion == "a lo largo (amplificados)");
        CasiRel("la demanda a lo largo lleva Mc = 306 368.3 kg-cm", amplificada.Mux, 306_368.30, 1e-7);
        Casi("sin My del análisis", amplificada.Muy, 0, 1e-9);
        var minima = conAmplificacion.Demandas.Single(d => d.Ubicacion == "a lo largo, excentricidad mínima en y");
        CasiRel("la mínima en y, amplificada, sola", minima.Muy, 183_820.98, 1e-7);
        Check("la amplificada gobierna sobre los extremos", conAmplificacion.DemandaGobernante == amplificada);
    }

    [Seccion(36, "Columnas: diseño automático y renglón de CadLink")]
    private static void ColumnasDiseno()
    {
        // 40×40 de ductilidad alta, H = 300, con cuatro combinaciones (en t y t-m).
        var plantilla = new ColumnaDeConcreto
        {
            Armado = Columnas4040(),
            Ductilidad = Ductilidad.Alta,
            AlturaLibre = 300,
            Combinaciones = new[]
            {
                CombinacionDeColumna.EnToneladas("1.3CM+1.5CV", 150, 2, -3, 1, -1, 1.5, 2, false),
                CombinacionDeColumna.EnToneladas("1.1(CM+CV)+SX", 110, 12, -11, 4, -4, 8, 3, true),
                CombinacionDeColumna.EnToneladas("1.1(CM+CV)-SX", 60, -12, 11, -4, 4, -8, -3, true),
                CombinacionDeColumna.EnToneladas("0.9CM+SY", 40, 4, -4, 13, -12, 3, 9, true)
            }
        };

        var d = DisenoDeColumnas.Disenar(plantilla);
        Check("el diseño cumple todas las revisiones", d.Cumple, string.Join("; ", d.Revision.Fallas));
        Check("D/C ≤ 1", d.Revision.RelacionDeFlexocompresion <= 1.0);
        Check("ρ ≥ 0.01", d.Armado.Seccion.Cuantia >= 0.01 - 1e-12);

        // Es el de menor área: el candidato anterior de la lista (si lo hay) no resiste.
        var candidatos = DisenoDeColumnas.Candidatos(plantilla, new OpcionesDeDisenoDeColumna());
        var i = candidatos.ToList().FindIndex(a => a.Descripcion == d.Armado.Descripcion && Math.Abs(a.Seccion.Ast - d.Armado.Seccion.Ast) < 1e-9);
        Check("el armado elegido está en la lista de candidatos", i >= 0);

        if (i > 0)
        {
            var anterior = candidatos[i - 1];
            Check("el candidato de menor área no resiste", anterior.Seccion.Ast >= d.Armado.Seccion.Ast - 1e-9
                || RevisionDeColumnas.RelacionMaxima(plantilla with { Armado = anterior }, anterior.Seccion.Superficie()) > 1.0);
        }

        // El renglón de CadLink: esquinas, intermedias por cara, estribo y «so-s-so».
        var f = d.Fila!;
        Igual("dos barras de esquina por lecho", f.NEsqSup, 2);
        Igual("la varilla de esquina", f.DiamEsqSup, d.Armado.Esquina!.Nombre);
        Igual("intermedias arriba = las de la cara de ancho b", f.NIntSup, d.Armado.IntermediasEnCaraX);
        Igual("intermedias laterales por lado", f.NInter, d.Armado.IntermediasEnCaraY);
        Igual("separaciones so-s-so", f.SeparacionCm, d.Transversal.Separaciones);
        Check("lo es múltiplo de 5 cm y cubre la que pide la norma", f.LongitudConfinadaCm % 5 == 0 && f.LongitudConfinadaCm >= d.Revision.LongitudConfinadaRequerida);
        Check("so está en múltiplos de 2.5 cm", d.Transversal.SeparacionConfinada % 2.5 == 0);

        // Una sección que no alcanza ni con la cuantía máxima: se avisa.
        var imposible = DisenoDeColumnas.Disenar(plantilla with
        {
            Combinaciones = new[] { CombinacionDeColumna.EnToneladas("excesiva", 400, 40, -40, 30, -30, 5, 5, true) }
        });
        Check("con cargas excesivas el diseño avisa y no cumple", !imposible.Cumple && imposible.Avisos.Any(a => a.Contains("agrandar la sección", StringComparison.Ordinal)));

        // Circular de 50 cm con zuncho, ductilidad baja: ρs ≥ 0.45(Ag/Ach − 1)f'c/fyt (14.7.4.3) y paso libre ≤ 8 cm.
        var circular = DisenoDeColumnas.Disenar(new ColumnaDeConcreto
        {
            Armado = ArmadosDeColumna.Circular(50, 8, ColumnasN6, ColumnasConcreto, ColumnasAcero, zunchos: true),
            Ductilidad = Ductilidad.Baja,
            AlturaLibre = 300,
            Combinaciones = new[] { CombinacionDeColumna.EnToneladas("carga", 120, 5, -5, 3, -3, 2, 2, false) }
        }, new OpcionesDeDisenoDeColumna { Zuncho = true });
        Check("la circular con zuncho cumple", circular.Cumple, string.Join("; ", circular.Revision.Fallas));
        Igual("la circular va como COLUMNA CIRCULAR", circular.Fila!.Elemento, "COLUMNA CIRCULAR");
        Igual("con hélice", circular.Fila.ZunchoHelicoidal, "SI");
        Check("al menos seis barras en el círculo", circular.Fila.NVarTotal >= 6);
    }

    [Seccion(38, "Columnas: el análisis de secciones visto desde los muros (3.6)")]
    private static void ColumnasParaMuros()
    {
        // Muro de 300×20 (largo en x) con 10 cm² en un extremo, en x = −140, y P = 50 t. Con My > 0
        // (comprime +x), el acero de x = −140 (d = 290) fluye: T = 10·4 200 = 42 000 kg. Equilibrio:
        //   212.5·20·0.85c = 42 000 + 50 000 → c = 92 000/3 612.5 = 25.4671 cm (a = 21.6471);
        //   εs = 0.003(290 − 25.467)/25.467 = 0.0312 > εy ✓.
        //   My = 92 000·(150 − 21.6471/2) + 42 000·140 = 12 804 235 + 5 880 000 = 18 684 235 kg-cm.
        var muro = new SeccionArmada(SeccionDeConcreto.Rectangular(300, 20), new[] { new BarraDeSeccion(-140, 0, 10, 1.59) },
            ColumnasConcreto, ColumnasAcero);
        var e = muro.EjeNeutroPara(50_000, 0, 1)!;
        CasiRel("muro: c = 25.467 cm con P = 50 t", e.C, 25.467128, 1e-6);
        Casi("muro: el eje neutro es perpendicular a x (θ = 0°)", Math.Abs(e.ThetaGrados - 360 * Math.Round(e.ThetaGrados / 360)), 0, 1e-6);
        CasiRel("muro: My = 18 684 235 kg-cm", e.My, 18_684_235.3, 1e-6);
        CasiRel("muro: la P del estado es la pedida", e.P, 50_000, 1e-9);
        CasiRel("muro: deformación del acero = 0.003(290 − c)/c", -e.Deformacion(-140, 0), 0.003 * (290 - 25.467128) / 25.467128, 1e-6);

        // Una sección C (canal de 300 de alma por 150 de patines, espesores 20) con barras repartidas,
        // como la armaría el módulo de muros: el mismo código del informe.
        var c = new SeccionDeConcreto(new IFiguraDeConcreto[]
        {
            new PoligonoDeConcreto(new[]
            {
                new PuntoXY(0, 0), new PuntoXY(150, 0), new PuntoXY(150, 20), new PuntoXY(20, 20), new PuntoXY(20, 280),
                new PuntoXY(150, 280), new PuntoXY(150, 300), new PuntoXY(0, 300)
            })
        });
        var barras = new List<BarraDeSeccion>();
        for (var y = 10.0; y <= 290; y += 20) barras.Add(BarraDeSeccion.De(CatalogoVarillas.Numero(4), 10, y));
        for (var x = 30.0; x <= 140; x += 20) { barras.Add(BarraDeSeccion.De(CatalogoVarillas.Numero(4), x, 10)); barras.Add(BarraDeSeccion.De(CatalogoVarillas.Numero(4), x, 290)); }
        var seccion = new SeccionArmada(c, barras, new MaterialConcreto(300), ColumnasAcero);
        var superficie = seccion.Superficie();
        var dc = superficie.RelacionRadial(80_000, 0, 3_000_000);
        var eje = seccion.EjeNeutroPara(80_000, 0, 3_000_000)!;
        Check("C: la sección no es simétrica en x (aplica 3.8.2.3)", seccion.Asimetrica);
        Check("C: hay eje neutro y su P es la pedida", Math.Abs(eje.P - 80_000) < 1e-6 * 80_000);
        Casi("C: el momento del estado va en la dirección pedida (Mx = 0)", eje.Mx / eje.My, 0, 1e-6);
        Check("C: la demanda queda adentro de la superficie de diseño", dc > 0 && dc < 1, $"D/C = {dc:0.000}");
        CasiRel("C: el corte P–My nominal coincide con el eje neutro exacto",
            superficie.Corte(80_000, EjeDeFlexion.Y, TipoDeResistencia.Nominal)!.Value.Maximo, eje.My, 5e-3);

        // La misma C con barras solo en el alma (x = 10). Con My > 0 la dirección pedida cae justo en
        // θ = 0, que la vuelta completa evalúa dos veces (0 y 2π) con ruidos de redondeo de signo
        // contrario; antes el barrido no veía cruce y devolvía null. A mano, los 15 #4 fluyen
        // (εs = 0.003(140 − 18.4)/18.4 = 0.020) y el bloque son las puntas de los dos patines:
        //   T = 15·1.2668·4 200 = 79 806 kg; 80 000 + T = 0.85·300·(2·20)·a → a = 15.667 cm, c = a/0.85;
        //   x̄ = (6 000·10 + 5 200·85)/11 200 = 44.821 cm; My = (80 000 + T)(150 − a/2 − x̄) + T(x̄ − 10).
        var soloAlma = new SeccionArmada(c, barras.Where(b => b.X < 15), new MaterialConcreto(300), ColumnasAcero);
        var enAlma = soloAlma.EjeNeutroPara(80_000, 0, 3_000_000);
        var tAlma = 15 * ColumnasN4.AreaCm2 * ColumnasAcero.Fy;
        var aAlma = (80_000 + tAlma) / (0.85 * 300 * 40);
        var xAlma = ((6_000 * 10) + (5_200 * 85.0)) / 11_200;
        Check("C solo con barras en el alma: hay eje neutro con My puro (θ = 0)", enAlma is not null);
        CasiRel("C solo alma: c = a/β1", enAlma!.C, aAlma / 0.85, 1e-6);
        CasiRel("C solo alma: My a mano", enAlma.My, ((80_000 + tAlma) * (150 - (aAlma / 2) - xAlma)) + (tAlma * (xAlma - 10)), 1e-6);
        Casi("C solo alma: sin Mx", enAlma.Mx / enAlma.My, 0, 1e-9);
    }

    [Seccion(37, "Columnas: ejemplo completo, 50×50 de ductilidad media (6.4, 7.4)")]
    private static void ColumnasEjemplo()
    {
        // Columna de planta tipo de un marco de ductilidad media (Q = 3): 50×50, f'c = 250, 12#6
        // (dos intermedias por cara), estribo #3 con una grapa en cada dirección, so = s = 12.5 cm,
        // lo = 60; H = 280 cm. Fuerzas de ETABS ya factorizadas, en t y t-m.
        var armado = ArmadosDeColumna.Rectangular(50, 50, ColumnasN6, 2, null, 2, null, ColumnasConcreto, ColumnasAcero);
        var columna = new ColumnaDeConcreto
        {
            Armado = armado,
            Ductilidad = Ductilidad.Media,
            AlturaLibre = 280,
            Combinaciones = new[]
            {
                CombinacionDeColumna.EnToneladas("1.3CM+1.5CV", 180, 3, -4, 2, -2, 2.5, 1.5, false),
                CombinacionDeColumna.EnToneladas("1.1(CM+CV)+SX+0.3SY", 140, 6, -6, 18, -17, 12, 4, true),
                CombinacionDeColumna.EnToneladas("0.9CM-SX-0.3SY", 50, -6, 6, -18, 17, -12, -4, true)
            }
        };
        var t = new RefuerzoTransversal
        {
            Estribo = ColumnasN3, GrapasParalelasAX = 1, GrapasParalelasAY = 1, SeparacionConfinada = 12.5, SeparacionCentral = 12.5, LongitudConfinada = 60
        };
        var r = RevisionDeColumnas.Revisar(columna, t);

        // 12#6: Ast = 34.2028 cm², ρ = 34.2028/2 500 = 0.013681.
        CasiRel("ρ = 0.013681", armado.Seccion.Cuantia, 0.0136811, 1e-5);
        // lo = el mayor de 280/6 = 46.7, 50 y 60 → 60 (7.4.4.2.2); so = el menor de 15.24, 20 y 50/4 = 12.5 → 12.5.
        Casi("lo = 60 cm", r.LongitudConfinadaRequerida, 60, 1e-12);
        Casi("so = 12.5 cm", r.SeparacionConfinadaMaxima, 12.5, 1e-12);
        // Con una grapa por cara se soporta la segunda intermedia: hx = 2/3 de 50 − 2·5.905 = 25.46 cm ≤ 50.
        CasiRel("hx = 25.46 cm (7.4.4.2.4.e)", r.Arreglo.Hx, 2.0 / 3 * 38.19, 1e-9);
        Check("barras alternas soportadas (14.7.3.4.a)", r.Arreglo.AlternasSoportadas);
        // Media: separación entre centros 38.19/3 = 12.73 ≤ 20 (7.4.4.1.1).
        CasiRel("separación entre centros = 12.73 cm", ColumnasRev(r, "Separación entre centros").Valor, 38.19 / 3, 1e-9);

        Check("el ejemplo cumple todo", r.Cumple, string.Join("; ", r.Fallas));
        Check("la flexocompresión gobierna con la combinación de sismo", r.DemandaGobernante!.Combinacion.Contains("SX", StringComparison.Ordinal));
        Check("en media hay cortante por capacidad", r.CortanteX!.Ve > 0 && r.CortanteY!.Ve > 0);

        // Con My = 18 t-m el acero trabaja a tensión: traslape clase B de #6, 1.3Ld = 99.67 cm.
        Igual("traslape clase B", r.Traslape!.Tipo, "clase B");
        CasiRel("de 99.67 cm (tabla 14.5.2.1)", r.Traslape.Longitud, 99.6722, 1e-4);

        // Fuera de lo con s = 20 no alcanza el cortante por capacidad: con Pu = 50 t,
        // Vc = (0.5·15.8114 + 50 000/15 000)·50·40 = 22 478.05 kg y Vs = 3·0.712557·4 200·40/20 = 17 956.44;
        // VR = 0.75(22 478.05 + 17 956.44) = 30 325.87 kg < Ve (el de 2Mpr/H pasa de 36 t).
        var separado = RevisionDeColumnas.Revisar(columna, new RefuerzoTransversal
        {
            Estribo = ColumnasN3, GrapasParalelasAX = 1, GrapasParalelasAY = 1, SeparacionConfinada = 12.5, SeparacionCentral = 20, LongitudConfinada = 60
        });
        CasiRel("VR fuera de lo con s = 20 = 30 325.87 kg", separado.CortanteX!.VRFuera, 30_325.87, 1e-5);
        Check("con s = 20 cm fuera de lo no cumple el cortante", !ColumnasRev(separado, "Cortante en x, fuera de lo").Cumple);

        // La misma columna sin grapas: hx = 38.19 ≤ 50 todavía, pero quedan dos barras seguidas sin
        // soporte en cada cara: no cumple 14.7.3.4.a.
        var sinGrapas = RevisionDeColumnas.Revisar(columna, new RefuerzoTransversal
        {
            Estribo = ColumnasN3, SeparacionConfinada = 12.5, SeparacionCentral = 20, LongitudConfinada = 60
        });
        Check("sin grapas no cumple 14.7.3.4.a", !ColumnasRev(sinGrapas, "Barras alternas sin soporte").Cumple);
        Check("y con lo de 40 cm tampoco cumple la longitud confinada", !ColumnasRev(RevisionDeColumnas.Revisar(columna, new RefuerzoTransversal
        {
            Estribo = ColumnasN3, GrapasParalelasAX = 1, GrapasParalelasAY = 1, SeparacionConfinada = 12.5, SeparacionCentral = 20, LongitudConfinada = 40
        }), "Longitud de la zona confinada").Cumple);
    }
}
