using System.Globalization;
using CadLink.Diseno.Integracion;
using CadLink.Etabs;
using ETABSv1;

// =====================================================================================
//  PRUEBA EJECUTABLE DE LA LECTURA DE FUERZAS DE ETABS PARA EL DISEÑO CON LAS NTC
// =====================================================================================
//  Con el ETABS de prueba (EtabsFalso): un modelo de dos columnas por eje en una cuadrícula con
//  origen en (1000, 500) cm y girada 30°, dos vigas (una dibujada al revés), una columna con punto
//  cardinal y desplazamiento, una diagonal de acero, un pier y los nudos de la base. El ETABS de
//  prueba guarda todo en kgf y cm y lo entrega EN LAS UNIDADES ACTUALES: si CadLink no pidiera kgf-cm,
//  los números saldrían en kN-m y la prueba lo notaría.
//
//      cd tools/prueba-fuerzas-etabs
//      dotnet run
// =====================================================================================

var fallos = 0;
var bien = 0;

void Check(string que, bool ok, string detalle = "")
{
    Console.WriteLine($"  {(ok ? "OK   " : "FALLA")} {que}" + (ok || detalle.Length == 0 ? string.Empty : "   — " + detalle));

    if (ok)
    {
        bien++;
    }
    else
    {
        fallos++;
    }
}

bool Casi(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol * Math.Max(1, Math.Abs(b));

EtabsAssembly.RutaConfigurada = Path.Combine(AppContext.BaseDirectory, "ETABSv1.dll");

const string U1 = "1.3CM+1.5CV";
const string U2 = "1.1CM+1.1CV+SX";
const string U3 = "1.1CM+1.1CV+SY";
const string S1 = "CM+CV";
var c30 = Math.Cos(Math.PI / 6);

(double X, double Y) G(double x, double y) => (1000 + (x * c30) - (y * 0.5), 500 + (x * 0.5) + (y * c30));

void Modelo()
{
    Simulador.Reiniciar();
    ModeloFalsoDeFuerzas.Reiniciar();
    Simulador.Unidades = eUnits.Ton_m_C;   // las del usuario
    var f = ModeloFalsoDeFuerzas.Pisos;
    f.Add(("N1", 350, 350));
    f.Add(("N2", 650, 300));
    ModeloFalsoDeFuerzas.Sistemas.Add(new ModeloFalsoDeFuerzas.Sistema("G1", 1000, 500, 30, new[] { "1", "2" }, new[] { 0.0, 600 }, new[] { "A", "B" }, new[] { 0.0, 500 }));
    ModeloFalsoDeFuerzas.Secciones.AddRange(new[]
    {
        new ModeloFalsoDeFuerzas.SeccionFalsa("C50X50", eFramePropType.Rectangular, 50, 50, "CONC250"),
        new ModeloFalsoDeFuerzas.SeccionFalsa("C50X30", eFramePropType.Rectangular, 50, 30, "CONC250"),
        new ModeloFalsoDeFuerzas.SeccionFalsa("V30X60", eFramePropType.Rectangular, 60, 30, "CONC250"),
        new ModeloFalsoDeFuerzas.SeccionFalsa("W8X31", eFramePropType.I, 20.3, 20.3, "A992")
    });

    var esquinas = new[] { (0.0, 0.0), (600.0, 0.0), (0.0, 500.0), (600.0, 500.0) };

    for (var k = 0; k < 4; k++)
    {
        var (x, y) = G(esquinas[k].Item1, esquinas[k].Item2);
        ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra($"{k + 1}", $"C{k + 1}", "N1", "C50X50", $"B{k + 1}", $"P{k + 1}", x, y, 0, x, y, 350, 30));
    }

    var (a0x, a0y) = G(0, 0);
    var (a1x, a1y) = G(600, 0);
    var (b0x, b0y) = G(0, 500);
    var (b1x, b1y) = G(600, 500);
    ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("5", "B1", "N1", "V30X60", "P1", "P2", a0x, a0y, 350, a1x, a1y, 350));
    ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("6", "B2", "N1", "V30X60", "P4", "P3", b1x, b1y, 350, b0x, b0y, 350));   // al revés
    ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("7", "C5", "N1", "C50X30", "B7", "P7", 3000, 3000, 0, 3000, 3000, 350, 0, 1, 5, 0));
    ModeloFalsoDeFuerzas.Barras.Add(new ModeloFalsoDeFuerzas.Barra("8", "D1", "N1", "W8X31", "B7", "P8", 3000, 3000, 0, 3300, 3000, 350));
    ModeloFalsoDeFuerzas.Puntos["W1"] = (2000, 2000, 0);
    ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier("M1", "N1", 90, 250, 20, 2000, 2000, 0, 350));

    // Casos con estados distintos: si se leyeran todos con el del primero (el error del original), VIENTO saldría terminado.
    ModeloFalsoDeFuerzas.Casos.AddRange(new[]
    {
        ("CM", eLoadCaseType.LinearStatic, 4), ("CV", eLoadCaseType.LinearStatic, 4), ("SX", eLoadCaseType.LinearStatic, 4),
        ("SY", eLoadCaseType.ResponseSpectrum, 4), ("MODAL", eLoadCaseType.Modal, 4), ("VIENTO", eLoadCaseType.LinearStatic, 1),
        ("SISMO NL", eLoadCaseType.NonlinearStatic, 3)
    });
    ModeloFalsoDeFuerzas.Patrones.AddRange(new[] { ("CM", eLoadPatternType.Dead), ("CV", eLoadPatternType.Live), ("SX", eLoadPatternType.Quake), ("VIENTO", eLoadPatternType.Wind) });
    List<(eCNameType, string, double)> T(params (string N, double F)[] t) => t.Select(x => (eCNameType.LoadCase, x.N, x.F)).ToList();
    ModeloFalsoDeFuerzas.Combinaciones.AddRange(new[]
    {
        (U1, 0, T(("CM", 1.3), ("CV", 1.5))), (U2, 0, T(("CM", 1.1), ("CV", 1.1), ("SX", 1.0))), (U3, 0, T(("CM", 1.1), ("CV", 1.1), ("SY", 1.0))),
        (S1, 0, T(("CM", 1.0), ("CV", 1.0))),
        ("ENV", 1, new List<(eCNameType, string, double)> { (eCNameType.LoadCombo, U1, 1), (eCNameType.LoadCombo, U2, 1), (eCNameType.LoadCombo, U3, 1) }),
        ("W1", 0, T(("CM", 1.1), ("VIENTO", 1.1)))
    });

    // Las vigas: M(x) = −wL²/12 + w·x(L − x)/2, V = −w(L/2 − x) desde el extremo izquierdo; la «6» está al revés,
    // así que ETABS mide desde la derecha y da V2 con el signo contrario (M3 igual).
    foreach (var (obj, alReves) in new[] { ("5", false), ("6", true) })
    {
        for (var d = 0.0; d <= 600; d += 150)
        {
            var x = alReves ? 600 - d : d;
            var s = alReves ? -1 : 1;
            double M(double w) => (-w * 600 * 600 / 12) + (w * x * (600 - x) / 2);
            double V(double w) => -w * (300 - x);
            var ms = 1_000_000 * (1 - (2 * x / 600));
            var my = Math.Abs(300_000 * (1 - (2 * x / 600)));
            var rs = ModeloFalsoDeFuerzas.Fuerzas;
            rs.Add(new(obj, d, U1, "", 0, s * V(50), 0, 0, 0, M(50)));
            rs.Add(new(obj, d, U2, "", -3000, s * (V(40) + (2e6 / 600)), 0, 0, 0, M(40) + ms));
            rs.Add(new(obj, d, U3, "Max", -1000, s > 0 ? V(40) + 1000 : -(V(40) - 1000), 0, 0, 0, M(40) + my));
            rs.Add(new(obj, d, U3, "Min", -5000, s > 0 ? V(40) - 1000 : -(V(40) + 1000), 0, 0, 0, M(40) - my));
            rs.Add(new(obj, d, S1, "", 0, s * V(35), 0, 0, 0, M(35)));
        }
    }

    foreach (var obj in new[] { "1", "2", "3", "4", "7" })
    {
        foreach (var (d, t) in new[] { (0.0, 0.0), (175.0, 0.5), (350.0, 1.0) })
        {
            double L(double a, double b) => a + ((b - a) * t);
            var rs = ModeloFalsoDeFuerzas.Fuerzas;
            rs.Add(new(obj, d, U1, "", -100_000, -2000, 1500, 0, L(150_000, -200_000), L(-100_000, 120_000)));
            rs.Add(new(obj, d, U2, "", -85_000, 9000, 1000, 0, L(50_000, -50_000), L(1_800_000, -1_440_000)));
            rs.Add(new(obj, d, U3, "Max", -70_000, -1000, 6000, 0, L(1_000_000, 800_000), L(220_000, 350_000)));
            rs.Add(new(obj, d, U3, "Min", -100_000, -2000, -4000, 0, L(-900_000, -900_000), L(-380_000, -150_000)));
            rs.Add(new(obj, d, S1, "", -75_000, -1400, 1000, 0, L(100_000, -130_000), L(-70_000, 80_000)));
        }
    }

    ModeloFalsoDeFuerzas.Fuerzas.Add(new("8", 0, U1, "", -5000, 0, 0, 0, 0, 0));

    ModeloFalsoDeFuerzas.FuerzasDePiers.AddRange(new ModeloFalsoDeFuerzas.RenglonDePier[]
    {
        new("N1", "M1", U2, "Top", -32_000, 9000, 400, 0, 20_000, 600_000),
        new("N1", "M1", U2, "Bottom", -40_000, 12_000, 500, 0, 30_000, 2_500_000),
        new("N1", "M1", U3, "Bottom", -30_000, 15_000, 800, 0, 60_000, 2_800_000),
        new("N1", "M1", U3, "Bottom", -50_000, -15_000, -800, 0, -60_000, -2_800_000)
    });

    foreach (var nudo in new[] { "B1", "B2", "B3", "B4", "B7", "W1" })
    {
        var rs = ModeloFalsoDeFuerzas.Reacciones;
        rs.Add(new(nudo, U1, "", -1000, 800, 105_000, 200_000, -300_000, 0));
        rs.Add(new(nudo, U2, "", -8000, 500, 95_000, 100_000, -2_000_000, 0));
        rs.Add(new(nudo, U3, "Max", 3000, 9000, 110_000, 1_800_000, 400_000, 0));
        rs.Add(new(nudo, U3, "Min", -3400, -11_000, 70_000, -1_800_000, -600_000, 0));
        rs.Add(new(nudo, S1, "", -700, 600, 80_000, 150_000, -220_000, 0));
    }

    // El usuario tenía seleccionado CM para la salida.
    ModeloFalsoDeFuerzas.Seleccionados.Add("CM");
}

Console.WriteLine("=====================================================================");
Console.WriteLine(" CASOS Y COMBINACIONES (LeerCasos)");
Console.WriteLine("=====================================================================");

Modelo();

using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var mc = FuerzasEtabs.LeerCasos(cx);
    string Estado(string n) => mc.Caso(n)?.Estado.ToString() ?? "(no está)";
    Check("GetCaseStatus leído caso por caso: CM terminado, VIENTO sin correr, SISMO NL sin terminar",
        Estado("CM") == "Terminado" && Estado("VIENTO") == "SinCorrer" && Estado("SISMO NL") == "SinTerminar",
        $"{Estado("CM")}, {Estado("VIENTO")}, {Estado("SISMO NL")}");
    Check("la naturaleza sale del tipo (patrón o espectro), no del nombre",
        string.Join(" ", mc.Casos.Select(c => $"{c.Nombre}={c.Naturaleza}"))
        == "CM=Muerta CV=Viva SX=Sismo SY=Sismo MODAL=Otra VIENTO=Viento SISMO NL=Desconocida",
        string.Join(" ", mc.Casos.Select(c => $"{c.Nombre}={c.Naturaleza}")));
    Check("SY es de espectro de respuesta (eLoadCaseType 4)", mc.Caso("SY")!.EsEspectral);
    var u1 = mc.Combinacion(U1)!;
    Check("1.3CM+1.5CV con sus términos", u1.Tipo == TipoDeCombinacion.SumaLineal && string.Join(" ", u1.Partes.Select(c => c.Factor.ToString(CultureInfo.InvariantCulture) + "·" + c.Nombre)) == "1.3·CM 1.5·CV");
    var env = mc.Combinacion("ENV")!;
    Check("ENV es envolvente de combinaciones (eCNameType.LoadCombo)", env.Tipo == TipoDeCombinacion.Envolvente && env.Partes.All(c => c.EsCombinacion));
    Check("W1 no está analizada (lleva VIENTO)", mc.EstadoDe("W1") == EstadoDelCaso.SinCorrer);
    Check("LeerCasos no cambia las unidades (kN-m de la conexión)", Simulador.Unidades == eUnits.kN_m_C, Simulador.Unidades.ToString());
}

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" LOS ESTADOS DE CARGA Y LAS COMBINACIONES PARA 2.1.2 DE LA MEMORIA (CargasCsi, ronda 26)");
Console.WriteLine("=====================================================================");

Modelo();
ModeloFalsoDeFuerzas.PesoPropio["CM"] = 1.0;
ModeloFalsoDeFuerzas.SinPesoPropio.Add("VIENTO");

using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var antes = Simulador.Unidades;
    var c = CargasCsi.Leer(cx);
    Check("los patrones con su tipo (eLoadPatternType) y su multiplicador de peso propio (LoadPatterns.GetLoadType y GetSelfWTMultiplier)",
        string.Join(" ", c.Patrones.Select(p => $"{p.Nombre}:{p.Tipo}:{(p.PesoPropio is { } w ? w.ToString(CultureInfo.InvariantCulture) : "-")}")) == "CM:1:1 CV:3:0 SX:5:0 VIENTO:6:-",
        string.Join(" ", c.Patrones.Select(p => $"{p.Nombre}:{p.Tipo}:{p.PesoPropio}")));
    Check("los casos con su tipo (LoadCases.GetTypeOAPI: estático 1, espectro 4, modal 3, no lineal 2)",
        string.Join(" ", c.Casos.Select(x => $"{x.Nombre}:{x.Tipo}")) == "CM:1 CV:1 SX:1 SY:4 MODAL:3 VIENTO:1 SISMO NL:2");
    var env = c.Combinaciones.First(x => x.Nombre == "ENV");
    Check("las combinaciones con su tipo y sus términos con su factor (RespCombo.GetTypeOAPI y GetCaseList); ENV es envolvente de combinaciones",
        c.Combinaciones.Count == 6 && c.Combinaciones[0].Tipo == 0 && string.Join(" ", c.Combinaciones[0].Terminos.Select(t => t.Factor.ToString(CultureInfo.InvariantCulture) + "·" + t.Nombre)) == "1.3·CM 1.5·CV"
        && env.Tipo == 1 && env.Terminos.All(t => t.EsCombinacion) && env.Terminos.Count == 3);
    Check("lo que no responde se dice en español (el multiplicador de VIENTO) y lo demás se lee igual",
        c.Avisos.Count == 1 && c.Avisos[0].Contains("«VIENTO»", StringComparison.Ordinal) && c.Avisos[0].Contains("GetSelfWTMultiplier", StringComparison.Ordinal), string.Join(" | ", c.Avisos));
    Check("no cambia las unidades (no hace falta: tipos, multiplicadores y factores no tienen)", Simulador.Unidades == antes, Simulador.Unidades.ToString());
}

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" EL MODELO CON SUS FUERZAS (Leer)");
Console.WriteLine("=====================================================================");

Modelo();
ModeloDeFuerzas m;

using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    Check("la conexión pone kN-m (como siempre)", Simulador.Unidades == eUnits.kN_m_C);
    m = FuerzasEtabs.Leer(cx, new[] { U1, U2, U3, S1, "NO EXISTE" });
    Check("todas las lecturas de resultados se hicieron en kgf-cm (eUnits 14)",
        ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.Count > 0 && ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas.All(u => u == eUnits.kgf_cm_C),
        string.Join(",", ModeloFalsoDeFuerzas.UnidadesDeLasLlamadas));
    Check("al terminar, las unidades quedan como estaban antes de la lectura", Simulador.Unidades == eUnits.kN_m_C, Simulador.Unidades.ToString());
    Check("y la selección de salida del usuario también (solo CM)", ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { "CM" }), string.Join(",", ModeloFalsoDeFuerzas.Seleccionados));
}

Check("al cerrar la conexión, las del usuario (Ton-m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());

var niveles = string.Join(" ", m.Niveles.Select(n => FormattableString.Invariant($"{n.Nombre}:{n.Elevacion}/{n.Altura}")));
Check("niveles en cm", niveles == "N1:350/350 N2:650/300", niveles);

// La cuadrícula con su origen y su giro: el eje 2 pasa por (1000 + 600·cos30, 500 + 600·sen30) y corre en (−sen30, cos30).
var e2 = m.Ejes.Single(e => e.Nombre == "2");
Check("el eje 2, con el origen y el giro del sistema", Casi(e2.X0, 1000 + (600 * c30)) && Casi(e2.Y0, 800) && Casi(e2.Ux, -0.5) && Casi(e2.Uy, c30),
    $"({e2.X0}, {e2.Y0}) dir ({e2.Ux}, {e2.Uy})");
var eb = m.Ejes.Single(e => e.Nombre == "B");
Check("el eje B pasa por (750, 933.01) y corre en (cos30, sen30)", Casi(eb.X0, 750) && Casi(eb.Y0, 500 + (500 * c30)) && Casi(eb.Ux, c30));

Check("ocho barras: cinco columnas, dos vigas y una diagonal",
    m.Barras.Count == 8 && m.Barras.Count(b => b.Tipo == TipoDeBarra.Columna) == 5 && m.Barras.Count(b => b.Tipo == TipoDeBarra.Viga) == 2
    && m.Barras.Count(b => b.Tipo == TipoDeBarra.Diagonal) == 1);
var va = m.Barras.Single(b => b.Nombre == "5");
Check("la viga B1: etiqueta, nivel y sección en cm (t3 = 60, t2 = 30)",
    va.Etiqueta == "B1" && va.Nivel == "N1" && va.Seccion.Nombre == "V30X60" && va.Seccion.T3 == 60 && va.Seccion.T2 == 30 && va.Seccion.Material == "CONC250");
Check("sus nudos en cm", Casi(va.J.X, G(600, 0).X) && Casi(va.J.Z, 350) && va.NudoI == "P1");
Check("la diagonal de acero no es rectangular y se avisa", m.Barras.Single(b => b.Nombre == "8").Seccion.Forma == FormaDeSeccion.Otra
    && m.Avisos.Any(a => a.Contains("W8X31", StringComparison.Ordinal)));
// C5 de 50 × 30 con punto cardinal 1 (abajo a la izquierda): el centro se corre t3/2 = 25 sobre el eje 2 (+x) y t2/2 = 15
// sobre el 3 (+y); más el desplazamiento de 5 cm en x: (30, 15).
var c5 = m.Barras.Single(b => b.Nombre == "7");
Check("la columna con punto cardinal 1 y desplazamiento: centro corrido (30, 15) cm", Casi(c5.CorrimientoX, 30) && Casi(c5.CorrimientoY, 15), $"({c5.CorrimientoX}, {c5.CorrimientoY})");
Check("las columnas a 30°", m.Barras.Where(b => b.Seccion.Nombre == "C50X50").All(b => b.Angulo == 30));

// Las fuerzas, en kgf y kgf-cm aunque ETABS estuviera en kN-m: 1.3CM+1.5CV en el extremo I de B1:
// M3 = −50·600²/12 = −1 500 000 kgf-cm, V2 = −50·300 = −15 000 kgf.
var f0 = va.Fuerzas[U1].Single(r => r.Distancia == 0);
Check("M3 = −1 500 000 kgf-cm y V2 = −15 000 kgf en el extremo I (unidades del motor)", Casi(f0.M3, -1_500_000) && Casi(f0.V2, -15_000), $"{f0.M3}, {f0.V2}");
Check("las estaciones en cm (0, 150, …, 600)", string.Join(" ", va.Fuerzas[U1].Select(r => r.Distancia)) == "0 150 300 450 600");
Check("la combinación espectral trae sus pasos Max y Min", va.Fuerzas[U3].Count == 10 && va.Fuerzas[U3].Count(r => r.Paso == "Max") == 5);
var vb = m.Barras.Single(b => b.Nombre == "6");
Check("la viga dibujada al revés trae V2 con el signo de ETABS (−15 000 en su I, que está a la derecha: +15 000 en el sentido de la viga)",
    Casi(vb.Fuerzas[U1].Single(r => r.Distancia == 0).V2, -15_000) && vb.I.X > vb.J.X);
Check("con las combinaciones pedidas leídas", m.Leidas.SetEquals(new[] { U1, U2, U3, S1 }), string.Join(",", m.Leidas));
Check("y un aviso por la que no existe", m.Avisos.Any(a => a.Contains("«NO EXISTE» no es un caso ni una combinación", StringComparison.Ordinal)));
Check("en una llamada por combinación con el grupo «All»", ModeloFalsoDeFuerzas.FrameForcePorGrupo == 4 && ModeloFalsoDeFuerzas.FrameForcePorObjeto == 0,
    $"{ModeloFalsoDeFuerzas.FrameForcePorGrupo} / {ModeloFalsoDeFuerzas.FrameForcePorObjeto}");

var m1 = m.Piers.Single();
Check("el pier M1: largo 250, espesor 20 y su centro en cm", m1.Nombre == "M1" && m1.Nivel == "N1" && Casi(m1.LongitudInferior, 250) && Casi(m1.EspesorSuperior, 20)
    && Casi(m1.CentroSuperior.Z, 350));
Check("sus fuerzas por combinación, con Top y Bottom", m1.Fuerzas[U2].Count == 2 && Casi(m1.Fuerzas[U2].Single(x => x.EnLaBase).P, -40_000) && m1.Fuerzas[U3].Count == 2);

Check("seis nudos con reacción", string.Join(",", m.Apoyos.Select(a => a.Nudo)) == "B1,B2,B3,B4,B7,W1", string.Join(",", m.Apoyos.Select(a => a.Nudo)));
var b1 = m.Apoyos.Single(a => a.Nudo == "B1");
Check("la reacción de B1 en kgf (F3 = 105 000) y en su lugar", Casi(b1.Reacciones[U1].Single().F3, 105_000) && Casi(b1.Posicion.X, 1000) && Casi(b1.Posicion.Z, 0));
Check("el nudo del muro (sin barras) toma su lugar de PointObj", Casi(m.Apoyos.Single(a => a.Nudo == "W1").Posicion.X, 2000));
Check("con los pasos de la espectral", b1.Reacciones[U3].Select(r => r.Paso).SequenceEqual(new[] { "Max", "Min" }));

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" SIN EL GRUPO «All»: BARRA POR BARRA");
Console.WriteLine("=====================================================================");

Modelo();
ModeloFalsoDeFuerzas.Grupos.Clear();
ModeloDeFuerzas m2;

using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    m2 = FuerzasEtabs.Leer(cx, new[] { U1, U2, U3, S1 });
}

Check("sin el grupo, FrameForce barra por barra (8 × 4 llamadas)", ModeloFalsoDeFuerzas.FrameForcePorGrupo == 0 && ModeloFalsoDeFuerzas.FrameForcePorObjeto == 32,
    $"{ModeloFalsoDeFuerzas.FrameForcePorGrupo} / {ModeloFalsoDeFuerzas.FrameForcePorObjeto}");
Check("con los mismos resultados", Casi(m2.Barras.Single(b => b.Nombre == "5").Fuerzas[U1].Single(r => r.Distancia == 0).M3, -1_500_000));
Check("las reacciones nudo por nudo (las del muro no: su nudo no es de una barra)", string.Join(",", m2.Apoyos.Select(a => a.Nudo)) == "B1,B2,B3,B4,B7");
Check("y se avisa que no hubo grupo", m2.Avisos.Any(a => a.Contains("no tiene el grupo «All»", StringComparison.Ordinal)));

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" DEL MODELO LEÍDO AL ENSAMBLE");
Console.WriteLine("=====================================================================");

var sel = new SeleccionDeCombinaciones
{
    Diseno = new[] { new CombinacionElegida(U1, false, 1.3), new CombinacionElegida(U2, true, 1.1), new CombinacionElegida(U3, true, 1.1) },
    Servicio = new[] { S1 }
};
var rev = CombinacionesDelModelo.Revisar(m, sel);
Check("la selección se revisa sin avisos contra lo leído", rev.Avisos.Count == 0 && rev.HayConQueDisenar, string.Join(" / ", rev.Avisos));
var vigas = EnsambleDeVigas.Ensamblar(m, sel);
Check("las vigas toman el nombre de su eje girado", string.Join(", ", vigas.Vigas.Select(v => v.Nombre).OrderBy(x => x, StringComparer.Ordinal)) == "N1 Eje A, N1 Eje B",
    string.Join(", ", vigas.Vigas.Select(v => v.Nombre)));
var ta = vigas.Vigas.Single(v => v.Nombre == "N1 Eje A").Tramos[0];
var tb = vigas.Vigas.Single(v => v.Nombre == "N1 Eje B").Tramos[0];
Check("claro libre 550 cm (columnas de 50 giradas con la viga)", Casi(ta.ClaroLibre, 550) && Casi(tb.ClaroLibre, 550));
// En el paño izquierdo (25 cm del eje): 1.3CM+1.5CV da V = −50·275 = −13 750 en las dos, aunque la B esté al revés.
Check("V en el paño izquierdo = −13 750 en las dos vigas (la invertida ya con su signo)",
    Casi(ta.Estaciones[0].VuMinimo, -13_750) && Casi(tb.Estaciones[0].VuMinimo, -13_750), $"{ta.Estaciones[0].VuMinimo}, {tb.Estaciones[0].VuMinimo}");
var zapatas = EnsambleDeZapatas.Ensamblar(m, sel);
Check("cuatro zapatas con 1 + 1 + 8 cargas últimas y una de servicio (y la columna sin vigas, C5: 5)",
    zapatas.Zapatas.Count == 5 && zapatas.Zapatas.All(z => z.Ultimas.Count == 10 && z.Servicio.Count == 1));
var z1 = zapatas.Zapatas.Single(z => z.Apoyo.Nudo == "B1").Ultimas.Single(u => u.Nombre == U1);
Check("la carga de la zapata: P = F3, Mx = M1, My = −M2, Vx = −F1, Vy = −F2", z1.P == 105_000 && z1.Mx == 200_000 && z1.My == 300_000 && z1.Vx == 1000 && z1.Vy == -800);

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(fallos == 0 ? $" RESULTADO: todo bien ({bien})" : $" RESULTADO: {fallos} fallaron");
Console.WriteLine("=====================================================================");
return fallos == 0 ? 0 : 1;
