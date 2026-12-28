using System.Diagnostics;
using System.Text.RegularExpressions;
using CadLink.Diseno;
using CadLink.Diseno.Cimentacion;
using CadLink.Diseno.Concreto;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Concreto.Vigas;
using CadLink.Diseno.Integracion;

namespace CadLink.Pruebas.Diseno;

// ============================================================================
//  PRUEBAS DE LA INTEGRACIÓN: DEL MODELO DE FUERZAS A LAS TABLAS DE CADLINK
//
//  Un edificio sintético de dos niveles (N1 a 350 cm, N2 a 650 cm), con la cuadrícula
//      ejes 1, 2, 3, 4 en x = 0, 600, 1100, 1700 cm;   ejes A, B, C en y = 0, 550, 1050 cm,
//  una columna en cada cruce y en cada entrepiso:
//      C40X40 en las esquinas (1A, 4A, 1C, 4C);  C30X60 girada 90° en 2B y 3B (60 en y, 30 en x);
//      C50X50 en las demás. La 4C de N2 está dibujada de arriba abajo.
//  Vigas V30X60 en los ejes A, B, C (tres claros) y V25X50 en los ejes 1 a 4 (dos claros); en N1:
//      - el claro 1-2 de los ejes A, B y C partido en x = 300, donde CRUZA una viga secundaria
//        V20X40 que corre en y (x = 300) y se apoya en las vigas A, B y C;
//      - la barra del eje B entre 2 y 3 dibujada AL REVÉS (de x = 1100 a x = 600);
//      - un muro M1 paralelo bajo la viga del eje 4 (x = 1700, de y = 150 a 400, 20 cm) y un muro
//        M2 que cruza la viga del eje C en x = 850 (corre en y, 20 cm).
//  Las fuerzas se generan con fórmulas cerradas en la convención de ETABS, para conocer de antemano
//  cada valor en el paño (ver IntBarraDeViga y IntColumna).
// ============================================================================

internal static partial class Programa
{
    private const string IntGrav = "1.3CM+1.5CV";
    private const string IntSx = "1.1CM+1.1CV+SX";
    private const string IntSy = "1.1CM+1.1CV+SY";
    private const string IntServ = "CM+CV";

    private static readonly double[] IntEjesX = { 0, 600, 1100, 1700 };
    private static readonly double[] IntEjesY = { 0, 550, 1050 };

    /// <summary>Las combinaciones del edificio, como las elegiría el usuario.</summary>
    private static SeleccionDeCombinaciones IntSeleccion() => new()
    {
        Diseno = new[] { new CombinacionElegida(IntGrav, false, 1.3), new CombinacionElegida(IntSx, true, 1.1), new CombinacionElegida(IntSy, true, 1.1) },
        Servicio = new[] { IntServ }
    };

    /// <summary>
    /// Las cargas de un claro de viga, en la convención de ETABS con x desde el centro de la columna
    /// izquierda: gravitacional M(x) = −wL²/12 + w·x(L − x)/2, V = −dM/dx = −w(L/2 − x); sismo
    /// Ms(x) = Ms0(1 − 2x/L), Vs = 2Ms0/L.
    /// </summary>
    private sealed record IntCargasDeClaro(double WDiseno, double WSismo, double MsX, double MsY, double WServicio, double T = 0, double PSismo = 0);

    /// <summary>Agrega al modelo una barra de viga que cubre [xa, xb] de un claro de centro a centro L.</summary>
    private static void IntBarraDeViga(
        ModeloDeFuerzas m, string nombre, string etiqueta, string nivel, SeccionDeBarra sec, PuntoDelModelo inicioDelClaro, double ux, double uy,
        double L, double xa, double xb, bool invertida, IntCargasDeClaro q)
    {
        PuntoDelModelo P(double x) => new(inicioDelClaro.X + (ux * x), inicioDelClaro.Y + (uy * x), inicioDelClaro.Z);
        var b = new BarraDelModelo
        {
            Nombre = nombre, Etiqueta = etiqueta, Nivel = nivel, Seccion = sec,
            I = invertida ? P(xb) : P(xa), J = invertida ? P(xa) : P(xb)
        };

        static (double M, double V) G(double w, double l, double x) => ((-w * l * l / 12) + (w * x * (l - x) / 2), -w * ((l / 2) - x));
        static (double M, double V) S(double ms0, double l, double x) => (ms0 * (1 - (2 * x / l)), 2 * ms0 / l);

        for (var d = 0.0; d <= xb - xa + 1e-9; d += 2.5)
        {
            var x = invertida ? xb - d : xa + d;
            var sv = invertida ? -1.0 : 1.0;   // V2 cambia de signo en la barra dibujada al revés; M3, T y P no.
            var (mg, vg) = G(q.WDiseno, L, x);
            b.Agregar(IntGrav, new FuerzaEnEstacion(d, "", 0, sv * vg, 0, q.T, 0, mg));

            var (ms, vs) = G(q.WSismo, L, x);
            var (mx, vx) = S(q.MsX, L, x);
            b.Agregar(IntSx, new FuerzaEnEstacion(d, "", q.PSismo, sv * (vs + vx), 0, q.T, 0, ms + mx));

            var (my, vy) = S(q.MsY, L, x);
            b.Agregar(IntSy, new FuerzaEnEstacion(d, "Max", q.PSismo + 2000, sv > 0 ? vs + Math.Abs(vy) : -(vs - Math.Abs(vy)), 0, q.T, 0, ms + Math.Abs(my)));
            b.Agregar(IntSy, new FuerzaEnEstacion(d, "Min", q.PSismo - 2000, sv > 0 ? vs - Math.Abs(vy) : -(vs + Math.Abs(vy)), 0, -q.T, 0, ms - Math.Abs(my)));

            var (mserv, vserv) = G(q.WServicio, L, x);
            b.Agregar(IntServ, new FuerzaEnEstacion(d, "", 0, sv * vserv, 0, 0, 0, mserv));
        }

        m.Barras.Add(b);
    }

    /// <summary>
    /// Una columna con sus fuerzas en la convención de ETABS, para una columna dibujada de abajo arriba
    /// (eje 1 hacia +Z): extremo de abajo y de arriba. Dibujada de arriba abajo, su eje 3 apunta a −Y:
    /// M2 y V2 cambian de signo y la distancia se mide desde arriba.
    /// </summary>
    private static void IntColumna(
        ModeloDeFuerzas m, string etiqueta, string nivel, double x, double y, double z0, double z1, SeccionDeBarra sec, double angulo, bool deArribaAbajo,
        double carga, double msx, double msy, string nudoAbajo)
    {
        var h = z1 - z0;
        var b = new BarraDelModelo
        {
            Nombre = $"{etiqueta}-{nivel}", Etiqueta = etiqueta, Nivel = nivel, Seccion = sec, Angulo = angulo,
            I = deArribaAbajo ? new PuntoDelModelo(x, y, z1) : new PuntoDelModelo(x, y, z0),
            J = deArribaAbajo ? new PuntoDelModelo(x, y, z0) : new PuntoDelModelo(x, y, z1),
            NudoI = deArribaAbajo ? string.Empty : nudoAbajo,
            NudoJ = deArribaAbajo ? nudoAbajo : string.Empty
        };

        // (P, V2, V3, M2 abajo, M2 arriba, M3 abajo, M3 arriba) por combinación y paso.
        void Agregar(string combo, string paso, double p, double v2, double v3, double m2a, double m2b, double m3a, double m3b)
        {
            foreach (var (t, d) in new[] { (0.0, 0.0), (0.5, h / 2), (1.0, h) })
            {
                var m2 = m2a + ((m2b - m2a) * t);
                var m3 = m3a + ((m3b - m3a) * t);
                b.Agregar(combo, deArribaAbajo
                    ? new FuerzaEnEstacion(h - d, paso, p, -v2, v3, 0, -m2, m3)
                    : new FuerzaEnEstacion(d, paso, p, v2, v3, 0, m2, m3));
            }
        }

        Agregar(IntGrav, "", -carga, -2000, 1500, 150_000, -200_000, -100_000, 120_000);
        Agregar(IntSx, "", -0.85 * carga, 1.8 * msx / h, 1000, 50_000, -50_000, msx, -0.8 * msx);
        Agregar(IntSy, "Max", (-0.85 * carga) + 15_000, -1000, 1000 + (1.8 * msy / h), 50_000 + msy, -50_000 + (0.8 * msy), 220_000, 350_000);
        Agregar(IntSy, "Min", (-0.85 * carga) - 15_000, -2000, 1000 - (1.8 * msy / h), 50_000 - msy, -50_000 - (0.8 * msy), -380_000, -150_000);
        Agregar(IntServ, "", -0.75 * carga, -1400, 1000, 100_000, -130_000, -70_000, 80_000);
        m.Barras.Add(b);
    }

    /// <summary>El edificio sintético completo.</summary>
    private static ModeloDeFuerzas IntEdificio()
    {
        var m = new ModeloDeFuerzas { Archivo = "Edificio sintético.EDB" };
        m.Niveles.Add(new NivelDelModelo("N1", 350, 350));
        m.Niveles.Add(new NivelDelModelo("N2", 650, 300));

        for (var i = 0; i < IntEjesX.Length; i++)
        {
            m.Ejes.Add(EjeDeCuadricula.DeSistema((i + 1).ToString(), true, IntEjesX[i], 0, 0, 0, "G1"));
        }

        for (var j = 0; j < IntEjesY.Length; j++)
        {
            m.Ejes.Add(EjeDeCuadricula.DeSistema(((char)('A' + j)).ToString(), false, IntEjesY[j], 0, 0, 0, "G1"));
        }

        // Casos y combinaciones con su estado (VIENTO sin correr) y su naturaleza por tipo.
        m.Casos.AddRange(new[]
        {
            new CasoDeCarga("CM", 1, EstadoDelCaso.Terminado, NaturalezaDeCarga.Muerta),
            new CasoDeCarga("CV", 1, EstadoDelCaso.Terminado, NaturalezaDeCarga.Viva),
            new CasoDeCarga("SX", 1, EstadoDelCaso.Terminado, NaturalezaDeCarga.Sismo),
            new CasoDeCarga("SY", CasoDeCarga.Espectral, EstadoDelCaso.Terminado, NaturalezaDeCarga.Sismo),
            new CasoDeCarga("MODAL", 3, EstadoDelCaso.Terminado, NaturalezaDeCarga.Otra),
            new CasoDeCarga("VIENTO", 1, EstadoDelCaso.SinCorrer, NaturalezaDeCarga.Viento)
        });
        ParteDeCombinacion Caso(string nombre, double f) => new(nombre, false, f);
        m.Combinaciones.AddRange(new[]
        {
            new CombinacionDeCargas(IntGrav, TipoDeCombinacion.SumaLineal, new[] { Caso("CM", 1.3), Caso("CV", 1.5) }),
            new CombinacionDeCargas(IntSx, TipoDeCombinacion.SumaLineal, new[] { Caso("CM", 1.1), Caso("CV", 1.1), Caso("SX", 1.0) }),
            new CombinacionDeCargas(IntSy, TipoDeCombinacion.SumaLineal, new[] { Caso("CM", 1.1), Caso("CV", 1.1), Caso("SY", 1.0) }),
            new CombinacionDeCargas(IntServ, TipoDeCombinacion.SumaLineal, new[] { Caso("CM", 1.0), Caso("CV", 1.0) }),
            new CombinacionDeCargas("ENVOLVENTE", TipoDeCombinacion.Envolvente,
                new[] { new ParteDeCombinacion(IntGrav, true, 1), new ParteDeCombinacion(IntSx, true, 1), new ParteDeCombinacion(IntSy, true, 1) }),
            new CombinacionDeCargas("ENV MAL", TipoDeCombinacion.Envolvente, new[] { Caso("CM", 1), Caso("CV", 1), Caso("SX", 1) }),
            new CombinacionDeCargas("VIENTO1", TipoDeCombinacion.SumaLineal, new[] { Caso("CM", 1.1), Caso("VIENTO", 1.1) })
        });
        m.Leidas.UnionWith(new[] { IntGrav, IntSx, IntSy, IntServ });

        var c40 = new SeccionDeBarra("C40X40", FormaDeSeccion.Rectangular, 40, 40, "f'c 250");
        var c50 = new SeccionDeBarra("C50X50", FormaDeSeccion.Rectangular, 50, 50, "f'c 250");
        var c3060 = new SeccionDeBarra("C30X60", FormaDeSeccion.Rectangular, 60, 30, "f'c 250");
        var v3060 = new SeccionDeBarra("V30X60", FormaDeSeccion.Rectangular, 60, 30, "f'c 250");
        var v2550 = new SeccionDeBarra("V25X50", FormaDeSeccion.Rectangular, 50, 25, "f'c 250");
        var v2040 = new SeccionDeBarra("V20X40", FormaDeSeccion.Rectangular, 40, 20, "f'c 250");

        // Columnas y nudos de la base.
        var n = 0;

        for (var j = 0; j < IntEjesY.Length; j++)
        {
            for (var i = 0; i < IntEjesX.Length; i++)
            {
                n++;
                var esquina = (i == 0 || i == 3) && (j == 0 || j == 2);
                var interior = (i == 1 || i == 2) && j == 1;
                var sec = esquina ? c40 : interior ? c3060 : c50;
                var carga = esquina ? 40_000 : interior ? 70_000 : 60_000;
                var msx = esquina ? 1_200_000 : interior ? 1_800_000 : 2_000_000;
                var etiqueta = $"C{n}";
                var nudo = $"B{n}";
                var (x, y) = (IntEjesX[i], IntEjesY[j]);
                IntColumna(m, etiqueta, "N1", x, y, 0, 350, sec, interior ? 90 : 0, false, 2 * carga, msx, (interior ? 0.5 : 0.9) * msx, nudo);
                IntColumna(m, etiqueta, "N2", x, y, 350, 650, sec, interior ? 90 : 0, i == 3 && j == 2, carga, 0.6 * msx, (interior ? 0.3 : 0.5) * msx, $"N{n}");

                var apoyo = new ApoyoDelModelo { Nudo = nudo, Posicion = new PuntoDelModelo(x, y, 0) };
                var f3 = (2 * carga) + 5000;
                apoyo.Agregar(IntGrav, new ReaccionEnApoyo("", -1000, 800, f3, 200_000, -300_000, 0));
                apoyo.Agregar(IntSx, new ReaccionEnApoyo("", -8000, 500, (0.85 * f3) + 10_000, 100_000, -msx, 0));
                apoyo.Agregar(IntSy, new ReaccionEnApoyo("Max", 3000, 9000, (0.85 * f3) + 20_000, 0.9 * msx, 400_000, 0));
                apoyo.Agregar(IntSy, new ReaccionEnApoyo("Min", -3400, -11_000, (0.85 * f3) - 20_000, -0.9 * msx, -600_000, 0));
                apoyo.Agregar(IntServ, new ReaccionEnApoyo("", -700, 600, (0.75 * f3) + 3000, 150_000, -220_000, 0));
                m.Apoyos.Add(apoyo);
            }
        }

        // Vigas en x (ejes A, B, C) y en y (ejes 1 a 4), por nivel.
        foreach (var (nivel, z, sismoX, sismoY) in new[] { ("N1", 350.0, 1_200_000.0, 300_000.0), ("N2", 650.0, 800_000.0, 300_000.0) })
        {
            var cargaX = new IntCargasDeClaro(50, 40, sismoX, sismoY, 35, 0, -3000);

            for (var j = 0; j < IntEjesY.Length; j++)
            {
                for (var i = 0; i < 3; i++)
                {
                    var l = IntEjesX[i + 1] - IntEjesX[i];
                    var inicio = new PuntoDelModelo(IntEjesX[i], IntEjesY[j], z);
                    var etiqueta = $"B{(j * 3) + i + 1}";
                    var q = j == 1 && i == 1 && nivel == "N1" ? cargaX with { T = 25_000 } : cargaX;

                    if (nivel == "N1" && i == 0)
                    {
                        // El claro 1-2 de N1, partido donde lo cruza la viga secundaria.
                        IntBarraDeViga(m, $"{etiqueta}a-{nivel}", etiqueta + "a", nivel, v3060, inicio, 1, 0, l, 0, 300, false, q);
                        IntBarraDeViga(m, $"{etiqueta}b-{nivel}", etiqueta + "b", nivel, v3060, inicio, 1, 0, l, 300, l, false, q);
                    }
                    else
                    {
                        IntBarraDeViga(m, $"{etiqueta}-{nivel}", etiqueta, nivel, v3060, inicio, 1, 0, l, 0, l, nivel == "N1" && j == 1 && i == 1, q);
                    }
                }
            }

            var cargaY = new IntCargasDeClaro(30, 24, 200_000, nivel == "N1" ? 900_000 : 600_000, 21, 0, -1500);

            for (var i = 0; i < IntEjesX.Length; i++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var l = IntEjesY[j + 1] - IntEjesY[j];
                    IntBarraDeViga(m, $"BY{i + 1}{j + 1}-{nivel}", $"BY{(i * 2) + j + 1}", nivel, v2550, new PuntoDelModelo(IntEjesX[i], IntEjesY[j], z),
                        0, 1, l, 0, l, false, cargaY);
                }
            }
        }

        // La viga secundaria de N1 en x = 300, apoyada en las vigas A, B y C.
        var cargaS = new IntCargasDeClaro(20, 16, 0, 0, 14);
        IntBarraDeViga(m, "S1-N1", "S1", "N1", v2040, new PuntoDelModelo(300, 0, 350), 0, 1, 550, 0, 550, false, cargaS);
        IntBarraDeViga(m, "S2-N1", "S2", "N1", v2040, new PuntoDelModelo(300, 550, 350), 0, 1, 500, 0, 500, false, cargaS);

        // Los muros de N1: M1 paralelo bajo la viga del eje 4 y M2 cruzando la del eje C.
        var m1 = new PierDelModelo
        {
            Nombre = "M1", Nivel = "N1", Angulo = 90, LongitudInferior = 250, EspesorInferior = 20, LongitudSuperior = 250, EspesorSuperior = 20,
            CentroInferior = new PuntoDelModelo(1700, 275, 0), CentroSuperior = new PuntoDelModelo(1700, 275, 350)
        };
        m1.Agregar(IntSx, new FuerzaDePier("Top", -32_000, 9000, 400, 0, 20_000, 600_000));
        m1.Agregar(IntSx, new FuerzaDePier("Bottom", -40_000, 12_000, 500, 0, 30_000, 2_500_000));
        m1.Agregar(IntSy, new FuerzaDePier("Bottom", -30_000, 15_000, 800, 0, 60_000, 2_800_000));
        m1.Agregar(IntSy, new FuerzaDePier("Bottom", -50_000, -15_000, -800, 0, -60_000, -2_800_000));
        m.Piers.Add(m1);
        m.Piers.Add(new PierDelModelo
        {
            Nombre = "M2", Nivel = "N1", Angulo = 90, LongitudInferior = 100, EspesorInferior = 20, LongitudSuperior = 100, EspesorSuperior = 20,
            CentroInferior = new PuntoDelModelo(850, 1050, 0), CentroSuperior = new PuntoDelModelo(850, 1050, 350)
        });

        return m;
    }

    private static VigaEnsamblada IntViga(VigasDelModelo v, string nombre) =>
        v.Vigas.FirstOrDefault(x => x.Nombre == nombre) ?? throw new InvalidOperationException($"No se ensambló «{nombre}»: hay {string.Join(", ", v.Vigas.Select(x => x.Nombre))}.");

    private static EstacionDeEnvolvente IntEn(TramoEnsamblado t, double x) => t.Estaciones.MinBy(e => Math.Abs(e.X - x));

    // ------------------------------------------------------------------------------------

    [Seccion(80, "Integración: el modelo neutro, las combinaciones elegidas y sus avisos (sin mezclar casos sin factorar)")]
    private static void IntegracionCombinaciones()
    {
        var m = IntEdificio();

        // El estado de una combinación es el peor de sus casos (Analyze.GetCaseStatus da uno por caso).
        Igual("1.3CM+1.5CV está analizada (sus dos casos terminaron)", m.EstadoDe(IntGrav), EstadoDelCaso.Terminado);
        Igual("VIENTO1 no: el caso VIENTO está sin correr", m.EstadoDe("VIENTO1"), EstadoDelCaso.SinCorrer);
        Igual("los términos de 1.1CM+1.1CV+SY con su factor", string.Join(" ", m.Terminos(IntSy).Select(t => $"{t.Factor}·{t.Caso.Nombre}")), "1.1·CM 1.1·CV 1·SY");
        Igual("ENVOLVENTE se expande a los casos de sus tres combinaciones (8 términos)", m.Terminos("ENVOLVENTE").Count, 8);

        // La propuesta sale de los tipos y los factores, no de los nombres: tres de diseño (la
        // envolvente sobra), una de servicio; ni «ENV MAL» (envuelve casos sueltos), ni VIENTO1.
        var p = CombinacionesDelModelo.Proponer(m);
        Igual("propuestas de diseño", string.Join(" | ", p.Diseno.Select(d => $"{d.Nombre} {(d.ConSismo ? "con sismo" : "sin sismo")} {d.FactorDePermanentes}")),
            $"{IntGrav} sin sismo 1.3 | {IntSx} con sismo 1.1 | {IntSy} con sismo 1.1");
        Igual("propuesta de servicio", string.Join(" | ", p.Servicio), IntServ);

        var buena = CombinacionesDelModelo.Revisar(m, IntSeleccion());
        Check("la selección buena no tiene avisos", buena.Avisos.Count == 0 && buena.HayConQueDisenar, string.Join(" / ", buena.Avisos));

        // Una selección con todo lo que no debe pasar en silencio.
        var mala = CombinacionesDelModelo.Revisar(m, new SeleccionDeCombinaciones
        {
            Diseno = new[]
            {
                new CombinacionElegida(IntGrav, false, 1.3), new CombinacionElegida("CM"), new CombinacionElegida("ENV MAL", true, 1.0),
                new CombinacionElegida("NO EXISTE"), new CombinacionElegida("VIENTO1", false, 1.1), new CombinacionElegida(IntSx, false, 1.3)
            },
            Servicio = new[] { IntSx }
        });
        bool Dice(string texto) => mala.Avisos.Any(a => a.Contains(texto, StringComparison.Ordinal));
        Check("avisa que «CM» es un caso sin factores de carga", Dice("«CM» es un CASO de carga"), string.Join(" / ", mala.Avisos));
        Check("avisa que «ENV MAL» envuelve casos sueltos sin factorar", Dice("«ENV MAL» es una envolvente que incluye casos sueltos sin combinar (CM, CV, SX)"));
        Check("«NO EXISTE» no existe y queda fuera", Dice("«NO EXISTE» no existe") && mala.Faltantes.Contains("NO EXISTE"));
        Check("VIENTO1 no está analizada (dice qué caso) y, sin resultados, queda fuera",
            Dice("«VIENTO1» no está analizada: VIENTO (sin correr)") && mala.Faltantes.Contains("VIENTO1"));
        Check("1.1CM+1.1CV+SX lleva sismo y no se marcó", Dice($"«{IntSx}» incluye casos de sismo (SX)"));
        Check("y su factor de muertas es 1.1, no 1.3", Dice($"En «{IntSx}» las cargas muertas van con factor 1.1 y se eligió 1.3"));
        Check("una de servicio con factores distintos de 1 y con sismo", Dice($"«{IntSx}» se eligió de servicio y tiene factores distintos de 1") && Dice("se eligió de servicio e incluye sismo"));
        Check("aun así hay con qué diseñar (1.3CM+1.5CV)", mala.HayConQueDisenar);

        // La envolvente de una barra: solo con las combinaciones pedidas, «Max» y «Min» juntos.
        // B1-N2 (eje A, claro 1-2, L = 600) en d = 300: 1.3CM+1.5CV M = −1 500 000 + 50·300·300/2 = 750 000;
        // SX: −1 200 000 + 40·45 000 + 0 = 600 000; SY: 600 000 ± 0. Máximo 750 000, mínimo 600 000.
        var b1 = m.Barras.Single(b => b.Nombre == "B1-N2");
        var env = CombinacionesDelModelo.Envolvente(b1, new[] { IntGrav, IntSx, IntSy });
        var centro = env.Single(e => Math.Abs(e.Distancia - 300) < 1e-9);
        Casi("M3 máximo en el centro = 750 000 kg-cm", centro.M3Max, 750_000, 1e-6);
        Casi("M3 mínimo en el centro = 600 000 kg-cm", centro.M3Min, 600_000, 1e-6);
        Check("la estación trae pasos distintos (Max y Min de SY)", centro.VariosPasos && centro.Renglones == 4);
        var soloGrav = CombinacionesDelModelo.Envolvente(b1, new[] { IntGrav }).Single(e => Math.Abs(e.Distancia - 300) < 1e-9);
        Check("con una sola combinación de un valor no hay varios pasos", !soloGrav.VariosPasos && soloGrav.Renglones == 1);
        // En el apoyo (d = 0) la de servicio CM+CV daría −35·600²/12 = −1 050 000, menos negativo que las de diseño;
        // como no se pide, no entra: el mínimo es el de SY, −1 200 000 − 300 000 = −1 500 000 (igual al de 1.3CM+1.5CV).
        var apoyo = env.First();
        Casi("en el apoyo el mínimo es −1 500 000 (no entra la de servicio)", apoyo.M3Min, -1_500_000, 1e-6);
        Igual("una combinación que la barra no trae se reporta", string.Join(",", CombinacionesDelModelo.Faltantes(b1, new[] { IntGrav, "OTRA" })), "OTRA");
    }

    [Seccion(81, "Integración: ensamble de las vigas continuas (alineación, cadenas, apoyos con su ancho, muros y vigas que cruzan)")]
    private static void IntegracionVigas()
    {
        var m = IntEdificio();
        var r = EnsambleDeVigas.Ensamblar(m, IntSeleccion());

        // N1: A, B, C, 1, 2, 3, 4 y la secundaria en x = 3.00; N2: A, B, C, 1, 2, 3, 4.
        Igual("15 vigas continuas", r.Vigas.Count, 15);
        Igual("los nombres de N1", string.Join(", ", r.Vigas.Where(v => v.Nivel == "N1").Select(v => v.Nombre).OrderBy(x => x, StringComparer.Ordinal)),
            "N1 Eje 1, N1 Eje 2, N1 Eje 3, N1 Eje 4, N1 Eje A, N1 Eje B, N1 Eje C, N1 Eje x=3.00");
        Check("ninguna barra quedó sin diseñar", r.SinDisenar.Count == 0, string.Join(" / ", r.SinDisenar.Select(sin => $"{sin.Barras}: {sin.Motivo}")));

        // Eje A de N1: columnas C40 (1A), C50 (2A, 3A), C40 (4A). Paños: 20, 575 | 625, 1075 | 1125, 1680.
        var a = IntViga(r, "N1 Eje A");
        Igual("eje A: cuatro barras (el claro 1-2 partido en x = 300) en tres claros", (a.Piezas.Count, a.Tramos.Count), (4, 3));
        Igual("la viga que cruza en x = 300 no es apoyo: 4 apoyos", a.Apoyos.Count, 4);
        Casi("apoyo 1A: de −20 a 20 cm (C40)", a.Apoyos[0].Inicio, -20, 1e-9);
        Casi("apoyo 2A: 50 cm de ancho (C50)", a.Apoyos[1].Ancho, 50, 1e-9);
        Igual("claros libres 555, 450 y 555 cm", string.Join(" ", a.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "555 450 555");
        Casi("ancho normal de la C40 = 40 cm", a.Apoyos[0].AnchoNormal, 40, 1e-9);
        Check("eje A es perimetral (6.3.7.7.1) y B no", a.EsPerimetral && !IntViga(r, "N1 Eje B").EsPerimetral);

        // Eje B: la C30X60 girada 90° mide 30 a lo largo de x (t2) y 60 en y (t3): d2·|e2·u| + d3·|e3·u| con
        // e2 = (0, 1), e3 = (−1, 0), u = (1, 0) → 60·0 + 30·1 = 30.
        var b = IntViga(r, "N1 Eje B");
        Casi("apoyo 2B en el eje B: 30 cm (columna girada)", b.Apoyos[1].Ancho, 30, 1e-9);
        Casi("y su ancho normal, 60 cm", b.Apoyos[1].AnchoNormal, 60, 1e-9);
        Igual("claros libres del eje B: 560, 470 y 560", string.Join(" ", b.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "560 470 560");
        Check("la barra del claro 2-3 quedó marcada como invertida", b.Piezas.Single(q => q.Barra.Etiqueta == "B5").Invertida);

        // Eje 2 (vigas en y): la misma columna mide 60 a lo largo de la viga.
        var e2 = IntViga(r, "N1 Eje 2");
        Casi("apoyo 2B en el eje 2: 60 cm", e2.Apoyos[1].Ancho, 60, 1e-9);
        Igual("claros del eje 2: 495 y 445", string.Join(" ", e2.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "495 445");
        Igual("en y", e2.Direccion, "Y");

        // Eje 4 de N1: el muro M1 bajo la viga (paralelo, de y = 150 a 400) parte el claro A-B en dos.
        var e4 = IntViga(r, "N1 Eje 4");
        Igual("eje 4: apoyos columna, muro, columna, columna", string.Join(" ", e4.Apoyos.Select(x => x.Tipo)), "Columna Muro Columna Columna");
        Casi("el muro paralelo ocupa de 150 a 400 cm", e4.Apoyos[1].Inicio + e4.Apoyos[1].Fin, 550, 1e-9);
        Igual("claros 130, 125 y 455", string.Join(" ", e4.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "130 125 455");
        Igual("el apoyo del muro va al detallador como muro, sin ancho normal de columna", e4.Apoyos[1].ParaElMotor(), new ApoyoDeViga(250, TipoDeApoyo.Muro, 0, 4));

        // Eje C de N1: el muro M2 cruza la viga en x = 850 (t = 20, sen θ = 1): de 840 a 860.
        var c = IntViga(r, "N1 Eje C");
        Igual("eje C: cinco apoyos (con el muro M2)", c.Apoyos.Count, 5);
        Casi("el muro M2 de 840 a 860 cm", c.Apoyos[2].Inicio, 840, 1e-9);
        Igual("claros 555, 215, 215 y 555", string.Join(" ", c.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "555 215 215 555");
        Igual("en N2 no hay muros: el eje C tiene tres claros", IntViga(r, "N2 Eje C").Tramos.Count, 3);

        // La viga secundaria: sin columnas, se apoya en las vigas A, B y C (V30X60: b = 30).
        var s = IntViga(r, "N1 Eje x=3.00");
        Igual("la secundaria se apoya en tres vigas", string.Join(" ", s.Apoyos.Select(x => x.Tipo)), "Viga Viga Viga");
        Igual("en las vigas B1a (N1), B4a (N1) y B7a (N1)", string.Join(", ", s.Apoyos.Select(x => x.Nombre)), "B1a (N1), B4a (N1), B7a (N1)");
        Igual("claros 520 y 470 (de paño a paño de las vigas de 30)", string.Join(" ", s.Tramos.Select(t => t.ClaroLibre.ToString("0.#"))), "520 470");
        Check("no es perimetral", !s.EsPerimetral);

        // La viga continua para el detallador: un apoyo más que tramos, secciones rectangulares b = t2, h = t3.
        var datos = a.ParaElMotor(new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Media);
        Igual("al detallador: 4 apoyos y 3 tramos", (datos.Apoyos.Count, datos.Tramos.Count), (4, 3));
        Igual("sección 30 × 60", (datos.Tramos[0].Seccion.Bw, datos.Tramos[0].Seccion.H), (30.0, 60.0));
        Check("perimetral para el detallador", datos.EsPerimetral);
    }

    [Seccion(82, "Integración: envolventes recortadas en el paño, signos de la barra invertida, Vg y carga axial (6.3.2.3.1, 6.3.2.4.1, 8.3.5.1)")]
    private static void IntegracionEnvolventes()
    {
        var m = IntEdificio();
        var r = EnsambleDeVigas.Ensamblar(m, IntSeleccion());

        // N2, eje A, claro 1-2: L = 600 de centro a centro, paños en x = 20 y 575 (6.3.2.3.1: Mu en el paño).
        // En el paño izquierdo (x = 20):
        //   1.3CM+1.5CV: M = −50·600²/12 + 50·20·580/2 = −1 500 000 + 290 000 = −1 210 000; V = −50·280 = −14 000.
        //   1.1CM+1.1CV+SX: Mg = −40·600²/12 + 40·20·580/2 = −968 000; Ms = 800 000(1 − 40/600) = 746 666.7
        //     → M = −221 333.3; V = −40·280 + 2·800 000/600 = −11 200 + 2 666.7 = −8 533.3.
        //   1.1CM+1.1CV+SY (espectral): −968 000 ± 300 000(1 − 40/600) = −968 000 ± 280 000 → −688 000 y −1 248 000;
        //     V = −11 200 ± 1 000.
        var t = IntViga(r, "N2 Eje A").Tramos[0];
        var izq = t.Estaciones[0];
        Casi("la primera estación está en el paño (x = 0)", izq.X, 0, 1e-9);
        Casi("Ln = 555 cm y la última estación en el otro paño", t.Estaciones[^1].X, 555, 1e-9);
        CasiRel("Mu mínimo en el paño = −1 248 000 (SY, paso Min)", izq.MuMinimo, -1_248_000, 1e-9);
        CasiRel("Mu máximo en el paño = −221 333.3 (SX)", izq.MuMaximo, -221_333.333, 1e-6);
        CasiRel("Vu mínimo en el paño = −14 000 (6.3.2.4.1)", izq.VuMinimo, -14_000, 1e-9);
        CasiRel("Vu máximo en el paño = −8 533.3", izq.VuMaximo, -8_533.333, 1e-6);
        // Al centro (x = 280 desde el paño = 300 desde el eje): 750 000 de 1.3CM+1.5CV.
        CasiRel("Mu máximo al centro = 750 000", IntEn(t, 280).MuMaximo, 750_000, 1e-9);

        // N1, eje B, claro 2-3 (B5): la barra se dibujó de x = 1100 a 600 y ETABS da V2 con el signo contrario.
        // Ensamblada, V queda de izquierda a derecha: paño izquierdo en x = 615 (15 cm del eje 2), L = 500:
        //   1.3CM+1.5CV: V = −50(250 − 15) = −11 750; M = −50·500²/12 + 50·15·485/2 = −1 041 666.7 + 181 875 = −859 791.7.
        //   SX: V = −40·235 + 2·1 200 000/500 = −9 400 + 4 800 = −4 600; Mg = −833 333.3 + 145 500 = −687 833.3;
        //       Ms = 1 200 000(1 − 30/500) = 1 128 000 → M = 440 166.7.
        //   SY: −687 833.3 ± 300 000·0.94 = −687 833.3 ± 282 000 → mínimo −969 833.3; V = −9 400 ± 1 200.
        var inv = IntViga(r, "N1 Eje B").Tramos[1];
        var p0 = inv.Estaciones[0];
        CasiRel("barra invertida: Vu mínimo en el paño izquierdo = −11 750 (no +11 750)", p0.VuMinimo, -11_750, 1e-9);
        CasiRel("y Vu máximo = −4 600", p0.VuMaximo, -4_600, 1e-9);
        CasiRel("M3 no cambia con el sentido: Mu mínimo = −969 833.3", p0.MuMinimo, -969_833.333, 1e-6);
        CasiRel("Mu máximo = 440 166.7", p0.MuMaximo, 440_166.667, 1e-6);
        Casi("Tu = 25 000 kg-cm en todo el claro (|T|, 6.3.2.5.2)", inv.Estaciones.Max(e => e.Tu), 25_000, 1e-9);
        // En el paño derecho (x_c = 485): SX da V = −40(250 − 485) + 4 800 = 9 400 + 4 800 = 14 200.
        CasiRel("en el paño derecho (x = 470) Vu máximo = +14 200 (SX)", inv.Estaciones[^1].VuMaximo, 14_200, 1e-9);

        // Vg (8.3.5.1): V_iso = V + (M(Ln) − M(0))/Ln quita el gradiente de los momentos de los extremos.
        // Con SX: Ms(485) − Ms(15) = 1 200 000·(−1.88) = −2 256 000 → /470 = −4 800 = −Vs: V_iso(15) = −9 400.
        // Con SY: promedio de Max y Min = la parte gravitacional: −9 400. Vg = 9 400 = 40·470/2 = wLn/2.
        CasiRel("Vg izquierdo = 9 400 kg = 40·470/2", inv.CortanteGravitacionalIzquierdo, 9_400, 1e-9);
        CasiRel("Vg derecho = 9 400 kg", inv.CortanteGravitacionalDerecho, 9_400, 1e-9);
        Check("se dice de dónde salió Vg", inv.OrigenDeVg.Contains("combinaciones con sismo", StringComparison.Ordinal), inv.OrigenDeVg);

        // Con una combinación gravitacional elegida, Vg sale de ella: con 1.3CM+1.5CV, 50·470/2 = 11 750.
        var conVg = EnsambleDeVigas.Ensamblar(m, new SeleccionDeCombinaciones { Diseno = IntSeleccion().Diseno, ParaCortanteGravitacional = IntGrav });
        CasiRel("con la combinación gravitacional elegida, Vg = 50·470/2 = 11 750", IntViga(conVg, "N1 Eje B").Tramos[1].CortanteGravitacionalIzquierdo, 11_750, 1e-9);

        // Carga axial con sismo: SX P = −3 000, SY Max −1 000 y Min −5 000. La menor compresión es 1 000
        // (del lado seguro para Vc); la mayor, 5 000 kg, para 6.3.1.1.
        Casi("Pu con sismo = 1 000 kg (la menor compresión)", inv.CargaAxial, 1_000, 1e-9);
        Casi("la mayor compresión = 5 000 kg", inv.CargaAxialMaxima, 5_000, 1e-9);

        // Donde se unen las dos barras del claro partido (x = 300 desde el eje 1, 280 desde el paño) se envuelve lo de las dos.
        var partido = IntViga(r, "N1 Eje A").Tramos[0];
        Check("el claro partido tiene las barras B1a y B1b", partido.Barras.Count == 2 && partido.Barras[0] == "B1a (N1)", string.Join(", ", partido.Barras));
        CasiRel("y su momento al centro es el de la fórmula (750 000)", IntEn(partido, 280).MuMaximo, 750_000, 1e-9);
        Check("todas las vigas traen todas las combinaciones", r.Vigas.All(v => v.Tramos.All(x => x.EnvolventeCompleta)));
    }

    [Seccion(83, "Integración: columnas apiladas por eje, altura libre y sus combinaciones (Pu = −P, Mx = −M2, My = M3; 8 esquinas del sismo espectral)")]
    private static void IntegracionColumnas()
    {
        var m = IntEdificio();
        var r = EnsambleDeColumnas.Ensamblar(m, IntSeleccion());

        Igual("12 pilas de 2 columnas", (r.Pilas.Count, r.Pilas.All(p => p.Columnas.Count == 2)), (12, true));
        var pila = r.Pilas.Single(p => p.Eje == "2-A");
        var c = pila.Columnas[0];
        Igual("la de abajo es la de N1", (c.Nombre, pila.Columnas[1].Nombre), ("C2 (N1)", "C2 (N2)"));
        Casi("H de N1 = 350 − 60 (la V30X60 que llega arriba) = 290 cm", c.AlturaLibre, 290, 1e-9);
        Casi("H de N2 = 300 − 60 = 240 cm", pila.Columnas[1].AlturaLibre, 240, 1e-9);
        Check("la de N1 es de planta baja y del tercio inferior (0 < 650/3); la de N2, no",
            c.PlantaBaja && c.TercioInferior && !pila.Columnas[1].PlantaBaja && !pila.Columnas[1].TercioInferior);
        Igual("la de 2B se nombra «2-B»", r.Pilas.Count(p => p.Eje == "2-B"), 1);
        Igual("base y altura de la C30X60: b = t3 = 60 (sobre el eje 2), h = t2 = 30", (r.Pilas.Single(p => p.Eje == "2-B").Columnas[0].Base, r.Pilas.Single(p => p.Eje == "2-B").Columnas[0].Altura), (60.0, 30.0));

        // 1.3CM+1.5CV de C2 (N1): P = −120 000, M2 = 150 000 abajo y −200 000 arriba, M3 = −100 000 y 120 000,
        // V2 = −2 000, V3 = 1 500. En la convención del motor: Pu = 120 000; Mx = −M2 = −150 000 / 200 000;
        // My = M3 = −100 000 / 120 000; Vux = V2 = −2 000; Vuy = V3 = 1 500.
        var g = c.Combinaciones.Single(x => x.Nombre == IntGrav);
        Igual("1.3CM+1.5CV", (g.Pu, g.MuxInferior, g.MuxSuperior, g.MuyInferior, g.MuySuperior, g.Vux, g.Vuy, g.ConSismo),
            (120_000.0, -150_000.0, 200_000.0, -100_000.0, 120_000.0, -2_000.0, 1_500.0, false));

        // SY espectral: G y S por componente; ocho esquinas. Abajo: P Max = −0.85·120 000 + 15 000 = −87 000,
        // Min = −117 000 → Pu entre 87 000 y 117 000; M2 Max = 50 000 + 1 800 000 = 1 850 000 (msy = 0.9·2 000 000),
        // Min = −1 750 000 → Mx = −M2 entre −1 850 000 y 1 750 000. En la esquina (P+, Mx+, My+): Pu = 117 000,
        // Mx abajo = 1 750 000, arriba = −M2 mínimo arriba = −(−50 000 − 1 440 000) = 1 490 000; My abajo = 220 000.
        var sy = c.Combinaciones.Where(x => x.Nombre.StartsWith(IntSy, StringComparison.Ordinal)).ToList();
        Igual("SY da 8 esquinas", sy.Count, 8);
        var mas = sy.Single(x => x.Nombre == $"{IntSy} (P+ Mx+ My+)");
        Igual("esquina (P+, Mx+, My+)", (mas.Pu, mas.MuxInferior, mas.MuxSuperior, mas.MuyInferior, mas.MuySuperior, mas.ConSismo),
            (117_000.0, 1_750_000.0, 1_490_000.0, 220_000.0, 350_000.0, true));
        var menos = sy.Single(x => x.Nombre == $"{IntSy} (P− Mx− My−)");
        Igual("esquina (P−, Mx−, My−)", (menos.Pu, menos.MuxInferior, menos.MuyInferior), (87_000.0, -1_850_000.0, -380_000.0));
        Igual("10 combinaciones por columna (1 + 1 + 8)", c.Combinaciones.Count, 10);

        // La 4C de N2 está dibujada de arriba abajo: su extremo de abajo es el nudo J (distancia H = 300). Su eje 3
        // apunta a −Y, así que ETABS da M2 con el signo contrario: Mx = −M2 sale reflejado en y (con una sección
        // simétrica es el mismo diseño). P y M3 no cambian: Pu = 40 000, My abajo = −100 000.
        var c4 = r.Pilas.Single(p => p.Eje == "4-C").Columnas[1];
        var g4 = c4.Combinaciones.Single(x => x.Nombre == IntGrav);
        Igual("columna dibujada de arriba abajo: Pu y My del extremo de abajo", (g4.Pu, g4.MuyInferior, g4.MuySuperior), (40_000.0, -100_000.0, 120_000.0));
        Igual("y Mx reflejado (+150 000 abajo)", (g4.MuxInferior, g4.MuxSuperior), (150_000.0, -200_000.0));

        // Al motor: la plantilla con la sección, H y la ductilidad.
        var datos = c.ParaElMotor(new MaterialConcreto(250), new MaterialAcero(), Ductilidad.Media);
        Igual("la plantilla del motor: 50 × 50, H = 290, planta baja", (datos.Armado.B, datos.Armado.H, datos.AlturaLibre, datos.PlantaBaja), (50.0, 50.0, 290.0, true));

        // No restringidas: todo el momento se toma como lateral para Fas (del lado seguro).
        var sway = EnsambleDeColumnas.Ensamblar(m, IntSeleccion(), restringidas: false);
        var gs = sway.Pilas.Single(p => p.Eje == "2-A").Columnas[0].Combinaciones.Single(x => x.Nombre == IntGrav);
        Check("no restringidas: la parte lateral es el momento entero", gs.MuxInferiorLateral == gs.MuxInferior && gs.MuySuperiorLateral == gs.MuySuperior);
        Check("y se avisa", sway.Avisos.Any(a => a.Contains("no restringidas", StringComparison.Ordinal)));
    }

    [Seccion(84, "Integración: zapatas con las reacciones de la base y sus cortantes (NTC-Cimentaciones 3.2.1.2.6; P = F3, Mx = M1, My = −M2, Vx = −F1, Vy = −F2)")]
    private static void IntegracionZapatas()
    {
        var m = IntEdificio();
        var r = EnsambleDeZapatas.Ensamblar(m, IntSeleccion());

        Igual("una zapata por cada columna de la base", r.Zapatas.Count, 12);
        var z = r.Zapatas.Single(x => x.Nombre == "C2 (N1)");

        // 1.3CM+1.5CV en B2: F1 = −1 000, F2 = 800, F3 = 125 000, M1 = 200 000, M2 = −300 000. La columna
        // ejerce −R sobre la zapata: P = 125 000, Mx = 200 000, My = 300 000, Vx = 1 000, Vy = −800.
        var u = z.Ultimas.Single(x => x.Nombre == IntGrav);
        Igual("1.3CM+1.5CV", (u.P, u.Mx, u.My, u.Vx, u.Vy), (125_000.0, 200_000.0, 300_000.0, 1_000.0, -800.0));
        Igual("con su factor de permanentes y sin sismo", (u.FactorDePermanentes, u.ConSismo), (1.3, false));
        var sx = z.Ultimas.Single(x => x.Nombre == IntSx);
        Check("1.1CM+1.1CV+SX lleva el cortante de la base (Vx = 8 000) y la marca de sismo", sx.Vx == 8_000 && sx.ConSismo && sx.FactorDePermanentes == 1.1);

        // SY espectral: F1 entre −3 400 y 3 000 → Vx = −F1 entre −3 000 y 3 400; M2 entre −600 000 y 400 000 →
        // My = −M2 entre −400 000 y 600 000. En las esquinas Vx va con el signo de My (V·H suma al volteo):
        // (My+) → My = 600 000 con Vx = 3 400; (My−) → −400 000 con −3 000.
        var sy = z.Ultimas.Where(x => x.Nombre.StartsWith(IntSy, StringComparison.Ordinal)).ToList();
        Igual("ocho esquinas", sy.Count, 8);
        var mas = sy.Single(x => x.Nombre == $"{IntSy} (P+ Mx+ My+)");
        Igual("(My+) con Vx+", (mas.My, mas.Vx), (600_000.0, 3_400.0));
        var menos = sy.Single(x => x.Nombre == $"{IntSy} (P− Mx− My−)");
        Igual("(My−) con Vx−", (menos.My, menos.Vx), (-400_000.0, -3_000.0));
        // P: F3 = 0.85·125 000 ± 20 000 = 106 250 ± 20 000.
        Igual("P de las esquinas: 126 250 y 86 250", (mas.P, menos.P), (126_250.0, 86_250.0));
        Igual("la de servicio, con factor 1", (z.Servicio.Single().P, z.Servicio.Single().FactorDePermanentes), (96_750.0, 1.0));

        // La columna girada (2B, C30X60 a 90°): lado 1 = t3 = 60 a 90° del eje x de la zapata.
        var zg = r.Zapatas.Single(x => x.Nombre == "C6 (N1)");
        Igual("la columna girada baja como 60 × 30 a 90°", (zg.Elemento.Lado1, zg.Elemento.Lado2, zg.Elemento.Giro), (60.0, 30.0, 90.0));
        Igual("el eje de la zapata", zg.Eje, "2-B");
        Check("sin avisos", r.Avisos.Count == 0 && r.Zapatas.All(x => x.Avisos.Count == 0), string.Join(" / ", r.Avisos));

        // Un nudo sin la combinación: se avisa, no se rellena con otra cosa.
        var falta = new List<string>();
        Check("un nudo sin reacción de una combinación no da cargas y se avisa",
            EnsambleDeZapatas.Cargas(z.Apoyo, "OTRA", false, 1.3, falta).Count == 0 && falta.Single().Contains("«OTRA»", StringComparison.Ordinal));

        // Al motor: los datos de la zapata con la columna y el desplante.
        var d = z.ParaElMotor(new MaterialConcreto(250), new MaterialAcero(), 150, "Z", 0);
        Igual("datos de la zapata: 50 × 50 a 150 cm", (d.Columna.Lado1, d.Columna.LadoEfectivo2, d.Desplante), (50.0, 50.0, 150.0));
    }

    /// <summary>El diseño completo del edificio, hecho una vez para las secciones 85 y 86 (tarda).</summary>
    private static readonly Lazy<(ResultadoDeIntegracion Resultado, double Segundos)> IntDiseno = new(() =>
    {
        var reloj = Stopwatch.StartNew();
        var r = DisenoDesdeElAnalisis.Disenar(IntEdificio(), IntSeleccion(), IntOpciones());
        return (r, reloj.Elapsed.TotalSeconds);
    });

    [Seccion(85, "Integración: diseño completo del edificio con el motor (vigas, columnas y zapatas) y lo que no cumple")]
    private static void IntegracionDisenoCompleto()
    {
        var (r, segundos) = IntDiseno.Value;
        Console.WriteLine($"        (diseño completo en {segundos:0.0} s)");

        Igual("15 vigas detalladas, 24 columnas y 12 zapatas", (r.Vigas.Count, r.Columnas.Count, r.Zapatas.Count), (15, 24, 12));

        // Lo que NO cumple en este edificio, y solo eso (los apoyos y los claros llegaron bien al detallador):
        //   - el anclaje con doblez en las columnas de esquina C40X40 (14.4.3.1 y 7.3.4.1.3): en ductilidad media se mide
        //     desde el núcleo, así que caben 40 − 5 − 4 = 31 cm, y hasta el #4 pide 1.25·0.075·4 200/√250·1.27 = 31.6 cm.
        //     En las C50X50 caben 41 cm: el #5 (39.5 cm) sí;
        //   - el claro libre de los tramos junto a los muros (7.3.2.1.a, Ln ≥ 4h): 215 < 4·60 = 240 en el eje C y
        //     130 y 125 < 4·50 = 200 en el eje 4;
        //   - la secundaria de 20 cm: el ancho de 7.3.2.1.c (25 cm) y su anclaje en las vigas de 30 (30 − 9 = 21 cm).
        var esperadas = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var v in r.Vigas)
        {
            var apoyos = v.Viga.Apoyos;

            foreach (var k in new[] { 0, apoyos.Count - 1 })
            {
                if (apoyos[k].Elementos.Any(e => m40(e)) || apoyos[k].Tipo == TipoDeApoyo.Viga)
                {
                    esperadas.Add($"{v.Viga.Nombre}: Apoyo {k + 1}: anclaje con doblez de las varillas que terminan en él");
                }
            }

            foreach (var t in v.Viga.Tramos.Where(t => t.ClaroLibre < 4 * t.BarraCentral.Seccion.T3))
            {
                esperadas.Add($"{v.Viga.Nombre}: Tramo {t.Indice + 1} ({t.BarraCentral.Etiqueta}) · Claro libre");
            }

            if (v.Viga.Tramos[0].BarraCentral.Seccion.T2 < 25)
            {
                foreach (var t in v.Viga.Tramos)
                {
                    esperadas.Add($"{v.Viga.Nombre}: Tramo {t.Indice + 1} ({t.BarraCentral.Etiqueta}) · Ancho de la viga");
                }
            }
        }

        bool m40(string elemento) => r.Columnas.Any(c => c.Columna.Nombre == elemento && c.Columna.Barra.Seccion.Nombre == "C40X40");
        var fallas = new SortedSet<string>(r.Vigas.SelectMany(v => v.Armado.Fallas.Select(f => $"{v.Viga.Nombre}: {f.Concepto}")), StringComparer.Ordinal);
        Igual("las vigas fallan justo en el anclaje de las esquinas C40, los claros cortos junto a los muros y la secundaria de 20 cm",
            string.Join(" | ", fallas), string.Join(" | ", esperadas));
        Check("son 24: 16 anclajes en las esquinas, 2 en las vigas que reciben a la secundaria, 4 claros cortos y 2 anchos", esperadas.Count == 24,
            esperadas.Count.ToString());
        Check("las vigas del eje B, que llegan a columnas C50X50, cumplen", r.Vigas.Where(v => v.Viga.Eje == "B").All(v => v.Armado.Cumple));
        Check("las columnas cumplen", r.Columnas.All(c => c.Diseno.Cumple), string.Join(" / ", r.Columnas.Where(c => !c.Diseno.Cumple).SelectMany(c => c.Diseno.Revision.Fallas.Take(2).Select(f => $"{c.Columna.Nombre}: {f}"))));
        Check("las zapatas cumplen", r.Zapatas.All(z => z.Propuesta.Revision.Cumple), string.Join(" / ", r.Zapatas.Where(z => !z.Propuesta.Revision.Cumple).SelectMany(z => z.Propuesta.Revision.Fallas.Take(2).Select(f => $"{z.Zapata.Nombre}: {f}"))));
        Check("y el resultado completo se marca como que no cumple", !r.Cumple);

        // Cada tramo trae dos corridas del #4 o más por lecho (7.3.4.1.1) y estribos «a-b-c».
        var tramos = r.Vigas.SelectMany(v => v.Armado.Tramos).ToList();
        Check("dos corridas del #4 o más en cada lecho", tramos.All(t => t.Superior.Barras >= 2 && t.Inferior.Barras >= 2 && t.Superior.DiametroEsquina.Octavos >= 4));
        Check("separaciones en el formato de CadLink «a-b-c»", tramos.All(t => t.Cortante.FormatoCadLink.Split('-').Length == 3));
        // Vg llegó al cortante por capacidad: en el claro 2-3 del eje B de N1, Ve izquierdo ≥ Vg = 9 400 kg.
        var b23 = r.Vigas.Single(v => v.Viga.Nombre == "N1 Eje B").Armado.Tramos[1];
        Check("el cortante por capacidad incluye Vg (Ve ≥ 9 400 kg)", b23.Cortante.VeIzquierdo >= 9_400, $"Ve = {b23.Cortante.VeIzquierdo:0}");

        // Las espigas de la zapata son las varillas de la columna de planta baja ya diseñada.
        var z2 = r.Zapatas.Single(z => z.Zapata.Nombre == "C2 (N1)");
        var c2 = r.Columnas.Single(c => c.Columna.Nombre == "C2 (N1)");
        Igual("espigas = las barras de la columna", (z2.Datos.Espigas!.Cantidad, z2.Datos.Espigas.Varilla.Nombre), (c2.Diseno.Armado.NumeroDeBarras, c2.Diseno.Armado.MasGruesa.Nombre));
        Check("la selección no tuvo avisos", r.Seleccion.Avisos.Count == 0, string.Join(" / ", r.Seleccion.Avisos));
        Check("y nada se esconde: la secundaria aparece en los renglones con su falla",
            r.Secciones.Single(s => s.SeccionDelModelo == "V20X40").Avisos.Any(a => a.Contains("no cumple con su propio armado", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Las opciones del diseño del edificio: f'c = 250, ductilidad media, r = 2.5 kg/cm² a 1.50 m. Para que la
    /// prueba no tarde un minuto, las columnas se diseñan con superficies de 24 meridianos (cada 15°) y con
    /// varillas #5, #6 y #8: lo que se prueba aquí es el paso de datos, no el diseño de columnas (sección 36).
    /// </summary>
    private static OpcionesDeIntegracion IntOpciones() => new()
    {
        ConcretoDeVigas = new MaterialConcreto(250),
        ConcretoDeColumnas = new MaterialConcreto(250),
        ConcretoDeZapatas = new MaterialConcreto(250),
        Ductilidad = Ductilidad.Media,
        Terreno = TerrenoDeCimentacion.ConResistenciaDeDiseno(2.5),
        Desplante = 150,
        MeridianosDeColumnas = 24,
        OpcionesDeColumnas = new OpcionesDeDisenoDeColumna { Diametros = new[] { 5.0, 6, 8 }.Select(CatalogoVarillas.Numero).ToList() }
    };

    [Seccion(86, "Integración: renglones de CadLink agrupados por tipo de sección, con el elemento que gobierna")]
    private static void IntegracionRenglones()
    {
        var r = IntDiseno.Value.Resultado;
        var trabes = r.Secciones.Where(s => s.Elemento == "TRABE").ToList();
        var columnas = r.Secciones.Where(s => s.Elemento == "COLUMNA").ToList();

        // Un renglón por sección del modelo, en orden de nombre: V20X40, V25X50, V30X60; C30X60, C40X40, C50X50.
        Igual("tres tipos de trabe", string.Join(" ", trabes.Select(s => $"{s.Id}={s.SeccionDelModelo}")), "T-1=V20X40 T-2=V25X50 T-3=V30X60");
        Igual("tres tipos de columna", string.Join(" ", columnas.Select(s => $"{s.Id}={s.SeccionDelModelo}")), "C-1=C30X60 C-2=C40X40 C-3=C50X50");

        // V30X60: N1 A (3), B (3), C (4 con el muro M2) + N2 A, B, C (3 cada una) = 19 tramos; V25X50: N1 1, 2, 3 (2) y
        // 4 (3 con el muro M1) + N2 (4 × 2) = 17; V20X40: 2.
        Igual("tramos por tipo de trabe", string.Join(" ", trabes.Select(s => s.Elementos.Count)), "2 17 19");
        Igual("columnas por tipo", string.Join(" ", columnas.Select(s => s.Elementos.Count)), "4 8 12");

        // El renglón es el del tramo que gobierna (el que cubre a más tramos del tipo), con los textos de la App.
        var t3 = trabes.Single(s => s.SeccionDelModelo == "V30X60");
        var piezas = r.Vigas.SelectMany(v => v.Viga.Tramos.Zip(v.Armado.Tramos)).Where(p => p.First.BarraCentral.Seccion.Nombre == "V30X60").ToList();
        var gob = piezas.Single(p => p.First.Nombre == t3.Gobierna).Second;
        Igual("sus corridas superiores son las del que gobierna", (t3.NEsqSup, t3.DiamEsqSup, t3.NIntSup), (gob.Superior.NEsquina, gob.Superior.DiametroEsquina.Nombre, gob.Superior.NIntermedias));
        Igual("y sus bastones", string.Join(" | ", t3.Bastones.Select(b => $"{b.Cantidad}{b.Diametro} {b.Posicion} {b.Ubicacion} {b.DistanciaM}")),
            string.Join(" | ", gob.BastonesDeLaPieza.Select(b => $"{b.Cantidad}{b.Diametro.Nombre} {b.TextoLecho} {b.TextoUbicacion} {b.LongitudM}")));
        // Los estribos envuelven al tipo: el más grueso y las menores separaciones de los extremos y del centro.
        var ext = piezas.Min(p => Math.Min(p.Second.Cortante.SeparacionIzquierda, p.Second.Cortante.SeparacionDerecha));
        var cen = piezas.Min(p => p.Second.Cortante.SeparacionCentro);
        Igual("estribos del tipo: el más grueso y las menores separaciones", (t3.Estribo, t3.SeparacionCm),
            (piezas.Select(p => p.Second.Cortante.Estribo).MaxBy(v => v.Octavos)!.Nombre, $"{ext:0.#}-{cen:0.#}-{ext:0.#}"));
        Igual("30 × 60, recubrimiento 4, f'c «250»", (t3.BaseCm, t3.AlturaCm, t3.RecubrimientoCm, t3.Fc), (30.0, 60.0, 4.0, "250"));
        Check("con los textos del cuadro de bastones", trabes.SelectMany(s => s.Bastones).All(b =>
            b.Posicion is "Superior" or "Inferior" && b.Ubicacion is "Ambos extremos" or "Extremo izquierdo" or "Extremo derecho" or "Centro"
            && b.Diametro.StartsWith('#') && b.Cantidad > 0 && b.DistanciaM > 0));
        // CadLink dibuja en una trabe un bastón superior en ambos extremos y uno inferior al centro
        // (MainWindow.BastonesCad → CadLink.Cad.Bastones.Normalizar): la bandera dice si los del renglón son así.
        static bool CabenEnLaApp(RenglonDeSeccionConcreto s) =>
            s.Bastones.GroupBy(b => b.Posicion).All(g => g.Count() == 1)
            && s.Bastones.All(b => b.Posicion == "Superior" ? b.Ubicacion == "Ambos extremos" : b.Ubicacion == "Centro");
        Check("BastonesCabenEnCadLink: a lo más uno por lecho, el superior en ambos extremos y el inferior al centro",
            trabes.All(s => s.BastonesCabenEnCadLink == CabenEnLaApp(s)), string.Join(" / ", trabes.Select(s => $"{s.Id}:{s.BastonesCabenEnCadLink}")));
        Check("y el renglón que no cabe dice qué haría CadLink con sus bastones",
            trabes.All(s => s.BastonesCabenEnCadLink != s.Avisos.Any(a => a.StartsWith("CadLink dibuja en una trabe", StringComparison.Ordinal))));
        Check("si un tramo no queda cubierto, se dice cuál y qué le falta, y el renglón queda marcado",
            trabes.All(s => s.CubreATodos == !s.Avisos.Any(a => a.Contains("pide más de lo que trae el renglón", StringComparison.Ordinal))));
        Check("el de V30X60 no cubre a todos sus tramos (piden bastones distintos) y lo dice", !t3.CubreATodos);
        var cubiertos = t3.Elementos.Count - t3.Avisos.Count(a => a.Contains("pide más", StringComparison.Ordinal));
        Check("el que gobierna cubre a la mayoría de su tipo", cubiertos * 2 > t3.Elementos.Count, $"{cubiertos} de {t3.Elementos.Count}");

        // Columnas: el longitudinal de la de mayor acero y los estribos envueltos (la zona confinada más larga
        // es la de planta baja: lo = H/2 = 145 cm, 7.4.4.2.2.d); cada columna se revisa con el renglón.
        var c3 = columnas.Single(s => s.SeccionDelModelo == "C50X50");
        var c50 = r.Columnas.Where(c => c.Columna.Barra.Seccion.Nombre == "C50X50").ToList();
        var cg = r.Columnas.Single(c => c.Columna.Nombre == c3.Gobierna);
        Check("gobierna la de mayor área de acero", c50.All(c => c.Diseno.Armado.Seccion.Ast <= cg.Diseno.Armado.Seccion.Ast + 1e-9));
        Igual("su armado longitudinal", (c3.NEsqSup, c3.DiamEsqSup, c3.NInter), (cg.Diseno.Fila!.NEsqSup, cg.Diseno.Fila.DiamEsqSup, cg.Diseno.Fila.NInter));
        var so = c50.Min(c => c.Diseno.Transversal.SeparacionConfinada);
        var sc = c50.Min(c => c.Diseno.Transversal.SeparacionCentral);
        Igual("estribos del tipo «so-s-so» con las menores separaciones", c3.SeparacionCm, $"{so:0.#}-{sc:0.#}-{so:0.#}");
        Casi("y la zona confinada más larga del tipo", c3.LongitudConfinadaCm, c50.Max(c => c.Diseno.Transversal.LongitudConfinada), 1e-9);
        Check("todas las C50X50 cumplen con el renglón (revisadas con el motor)", c3.CubreATodos, string.Join(" / ", c3.Avisos));
        Check("y se avisa que el alzado de CadLink (L/4) no alcanza para la zona confinada", c3.Avisos.Any(a => a.Contains("dibuje la zona confinada", StringComparison.Ordinal)));

        // Zapatas: por la sección de la columna que baja (todas centrales): C30X60 (2), C40X40 (4), C50X50 (6).
        var zapatas = r.RenglonesDeZapatas;
        Igual("tres tipos de zapata", string.Join(" ", zapatas.Select(z => $"{z.Id}={z.SeccionDelModelo}:{z.Elementos.Count}")), "Z-1=C30X60:2 Z-2=C40X40:4 Z-3=C50X50:6");
        var z3 = zapatas.Single(z => z.SeccionDelModelo == "C50X50");
        var zg = r.Zapatas.Single(z => z.Zapata.Nombre == z3.Gobierna);
        Check("gobierna la de mayor área", r.Zapatas.Where(z => z.Zapata.Columna.Seccion.Nombre == "C50X50").All(z => z.Propuesta.Zapata.Lx * z.Propuesta.Zapata.Ly <= (zg.Propuesta.Zapata.Lx * zg.Propuesta.Zapata.Ly) + 1e-9));
        Igual("su renglón en metros, «CENTRAL», doble parrilla «SI»/«NO»", (z3.Tipo, z3.AnchoM, z3.EspesorM, z3.DobleParrilla is "SI" or "NO", z3.TipoColumna),
            ("CENTRAL", UnidadesMks.CmAMetros(zg.Propuesta.Zapata.Lx), UnidadesMks.CmAMetros(zg.Propuesta.Zapata.Espesor), true, "COLUMNA DE CONCRETO"));
        Igual("y el ID de la columna que baja es el de su renglón (C-3)", z3.IdColumna, "C-3");
        Check("la zapata de la columna rectangular avisa que la tabla guarda un solo ancho",
            zapatas.Single(z => z.SeccionDelModelo == "C30X60").Avisos.Any(a => a.Contains("un solo ancho de columna", StringComparison.Ordinal)));
    }

    [Seccion(87, "Integración: lo que no se diseña y qué cubre un renglón (vigas sin apoyos, inclinadas, giradas, sin resultados; bastones y estribos)")]
    private static void IntegracionCasosQueNoCumplen()
    {
        var m = new ModeloDeFuerzas();
        var v = new SeccionDeBarra("V30X60", FormaDeSeccion.Rectangular, 60, 30);
        var carga = new IntCargasDeClaro(50, 40, 0, 0, 35);
        m.Leidas.UnionWith(new[] { IntGrav, IntSx, IntSy, IntServ });

        // Una viga suelta sin nada que la cargue, una inclinada, una girada 90° y una sobre dos columnas sin una combinación.
        IntBarraDeViga(m, "V1", "V1", "N1", v, new PuntoDelModelo(0, 0, 300), 1, 0, 500, 0, 500, false, carga);
        m.Barras.Add(new BarraDelModelo { Nombre = "R1", Etiqueta = "R1", Nivel = "N1", Seccion = v, I = new PuntoDelModelo(0, 2000, 300), J = new PuntoDelModelo(400, 2000, 380) });
        m.Barras.Add(new BarraDelModelo { Nombre = "G1", Etiqueta = "G1", Nivel = "N1", Seccion = v, Angulo = 90, I = new PuntoDelModelo(0, 3000, 300), J = new PuntoDelModelo(400, 3000, 300) });
        var c = new SeccionDeBarra("C40X40", FormaDeSeccion.Rectangular, 40, 40);
        IntColumna(m, "K1", "N1", 0, 1000, 0, 300, c, 0, false, 10_000, 100_000, 100_000, "A1");
        IntColumna(m, "K2", "N1", 500, 1000, 0, 300, c, 0, false, 10_000, 100_000, 100_000, "A2");
        IntBarraDeViga(m, "V2", "V2", "N1", v, new PuntoDelModelo(0, 1000, 300), 1, 0, 500, 0, 500, false, carga);
        m.Barras.Single(b => b.Nombre == "V2").Fuerzas.Remove(IntSy);

        var r = EnsambleDeVigas.Ensamblar(m, IntSeleccion());
        Check("la viga suelta queda sin diseñar «sin apoyos»", r.SinDisenar.Any(s => s.Barras == "V1 (N1)" && s.Motivo == "sin apoyos"), string.Join(" / ", r.SinDisenar.Select(sin => $"{sin.Barras}: {sin.Motivo}")));
        Check("la inclinada se avisa", r.Avisos.Any(a => a.Contains("inclinada", StringComparison.Ordinal) && a.Contains("R1 (N1)", StringComparison.Ordinal)));
        Check("la girada 90° no se diseña (su flexión principal no es M3)", r.SinDisenar.Any(s => s.Barras == "G1 (N1)" && s.Motivo.Contains("M3", StringComparison.Ordinal)));
        var v2 = IntViga(r, "N1 Eje y=10.00");
        Check("la viga sin una combinación se ensambla, avisa cuál le falta y no la rellena con otra",
            !v2.Tramos[0].EnvolventeCompleta && v2.Avisos.Any(a => a.Contains("V2 (N1) no tiene resultados de «1.1CM+1.1CV+SY»", StringComparison.Ordinal)));
        // Sin SY, el mínimo en el paño es el de 1.3CM+1.5CV: −50·500²/12 + 50·20·480/2 = −1 041 666.7 + 240 000 = −801 666.7.
        CasiRel("y su envolvente es la de las combinaciones que sí tiene", v2.Tramos[0].Estaciones[0].MuMinimo, -801_666.667, 1e-6);

        // Qué cubre un renglón: un tramo con el bastón superior en el extremo derecho cubre al que lo pide en el
        // izquierdo solo volteado; con estribos más separados, no cubre.
        var n4 = CatalogoVarillas.Numero(4);
        var n5 = CatalogoVarillas.Numero(5);
        var n3 = CatalogoVarillas.Numero(3);
        TramoDetallado Tramo(UbicacionDeBaston u, double l, double s) => new()
        {
            ClaroLibre = 500,
            Superior = CorridoPropuesto.De(Lecho.Superior, 2, n5),
            Inferior = CorridoPropuesto.De(Lecho.Inferior, 2, n5),
            BastonesDeLaPieza = new[] { new BastonPropuesto(Lecho.Superior, u, 2, n4, l) },
            Cortante = new ResultadoDeCortante { Estribo = n3, Ramas = 2, SeparacionIzquierda = 10, SeparacionCentro = s, SeparacionDerecha = 10, FormatoCadLink = $"10-{s}-10" }
        };
        var g = Tramo(UbicacionDeBaston.ExtremoDerecho, 1.5, 20);
        var p = Tramo(UbicacionDeBaston.ExtremoIzquierdo, 1.2, 20);
        Check("el bastón del extremo izquierdo no lo trae el renglón...", RenglonesDeCadLink.Faltas(g, p, false).Any(f => f.StartsWith("bastón", StringComparison.Ordinal)));
        Check("...salvo volteado (1.5 m ≥ 1.2 m del mismo 2#4)", RenglonesDeCadLink.Faltas(g, p, true).Count == 0);
        Check("estribos a 25 al centro no cubren los de 20", RenglonesDeCadLink.Faltas(Tramo(UbicacionDeBaston.ExtremoDerecho, 1.5, 25), g, false).Any(f => f.StartsWith("estribos", StringComparison.Ordinal)));
        Check("y un bastón más corto tampoco", RenglonesDeCadLink.Faltas(Tramo(UbicacionDeBaston.ExtremoDerecho, 1.0, 20), g, false).Count == 1);
        Check("el renglón propio se cubre a sí mismo", RenglonesDeCadLink.Faltas(g, g, false).Count == 0);
        // Lo que CadLink dibuja: el primer bastón de cada lecho, el superior en ambos extremos y el
        // inferior al centro; los demás se descartan. El renglón conserva los del detallador y lo avisa.
        TramoDetallado ConBastones(params BastonPropuesto[] bs) => new()
        {
            ClaroLibre = 500,
            Superior = CorridoPropuesto.De(Lecho.Superior, 2, n5),
            Inferior = CorridoPropuesto.De(Lecho.Inferior, 2, n5),
            BastonesDeLaPieza = bs,
            Cortante = g.Cortante
        };
        var fc250 = new MaterialConcreto(250);
        var caben = RenglonesDeCadLink.DeTramo(ConBastones(
            new BastonPropuesto(Lecho.Superior, UbicacionDeBaston.AmbosExtremos, 2, n4, 1.2),
            new BastonPropuesto(Lecho.Inferior, UbicacionDeBaston.Centro, 2, n4, 2.0)), 30, 60, 4, fc250, "T-1");
        Check("un bastón superior en ambos extremos y uno inferior al centro caben en CadLink",
            caben.BastonesCabenEnCadLink && !caben.Avisos.Any(a => a.StartsWith("CadLink dibuja", StringComparison.Ordinal)));
        var noCaben = RenglonesDeCadLink.DeTramo(ConBastones(
            new BastonPropuesto(Lecho.Superior, UbicacionDeBaston.ExtremoIzquierdo, 2, n4, 1.2),
            new BastonPropuesto(Lecho.Superior, UbicacionDeBaston.ExtremoDerecho, 2, n5, 1.5),
            new BastonPropuesto(Lecho.Inferior, UbicacionDeBaston.ExtremoDerecho, 2, n4, 1.0)), 30, 60, 4, fc250, "T-2");
        var aviso = noCaben.Avisos.FirstOrDefault(a => a.StartsWith("CadLink dibuja en una trabe", StringComparison.Ordinal)) ?? string.Empty;
        Check("uno distinto en cada extremo y uno inferior en el apoyo no caben", !noCaben.BastonesCabenEnCadLink, string.Join(" / ", noCaben.Avisos));
        Check("el superior izquierdo se dibujaría en ambos extremos", Regex.IsMatch(aviso, @"2#4 superior, extremo izquierdo, [\d.,]+ m se dibujaría en ambos extremos"), aviso);
        Check("el superior derecho (2#5, el mayor) se descartaría: el aviso lo nombra", Regex.IsMatch(aviso, @"2#5 superior, extremo derecho, [\d.,]+ m se descartaría"), aviso);
        Check("el inferior del apoyo se dibujaría al centro", Regex.IsMatch(aviso, @"2#4 inferior, extremo derecho, [\d.,]+ m se dibujaría al centro"), aviso);
        Igual("y el renglón trae los tres del detallador, sin juntarlos", string.Join(" | ", noCaben.Bastones.Select(b => $"{b.Cantidad}{b.Diametro} {b.Posicion} {b.Ubicacion}")),
            "2#4 Superior Extremo izquierdo | 2#5 Superior Extremo derecho | 2#4 Inferior Extremo derecho");

        // Peso: 2#5 + 2#5 por 500 cm (2·2·1.979·500 = 3 958.4) + 2#4 por 150 cm (2·1.267·150 = 380.1).
        CasiRel("el acero del tramo = 4 338.5 cm³", RenglonesDeCadLink.Peso(g), (4 * n5.AreaCm2 * 500) + (2 * n4.AreaCm2 * 150), 1e-12);
    }

    [Seccion(88, "Integración: cuadrícula con origen y giro (el original los ignoraba, problema 9 de la revisión)")]
    private static void IntegracionCuadriculaGirada()
    {
        // Un sistema de ejes con origen en (1000, 500) cm y girado 30°: ejes 1 y 2 en x local 0 y 600, A y B en y local 0 y 500.
        // El punto (x, y) local va a (1000 + x·cos30 − y·sen30, 500 + x·sen30 + y·cos30).
        var m = new ModeloDeFuerzas();
        m.Ejes.Add(EjeDeCuadricula.DeSistema("1", true, 0, 1000, 500, 30));
        m.Ejes.Add(EjeDeCuadricula.DeSistema("2", true, 600, 1000, 500, 30));
        m.Ejes.Add(EjeDeCuadricula.DeSistema("A", false, 0, 1000, 500, 30));
        m.Ejes.Add(EjeDeCuadricula.DeSistema("B", false, 500, 1000, 500, 30));
        var e2 = m.Ejes[1];
        CasiRel("el eje 2 pasa por (1000 + 600·cos30, 500 + 600·sen30) = (1519.6, 800)", e2.X0, 1000 + (600 * Math.Cos(Math.PI / 6)), 1e-12);
        Casi("y corre en la dirección local y: (−sen30, cos30)", e2.Ux, -0.5, 1e-12);

        (double X, double Y) G(double x, double y) => (1000 + (x * Math.Cos(Math.PI / 6)) - (y * 0.5), 500 + (x * 0.5) + (y * Math.Cos(Math.PI / 6)));
        var c = new SeccionDeBarra("C50X50", FormaDeSeccion.Rectangular, 50, 50);
        var v = new SeccionDeBarra("V30X60", FormaDeSeccion.Rectangular, 60, 30);
        m.Leidas.UnionWith(new[] { IntGrav, IntSx, IntSy, IntServ });
        var k = 0;

        foreach (var (x, y) in new[] { (0.0, 0.0), (600.0, 0.0), (0.0, 500.0), (600.0, 500.0) })
        {
            var (gx, gy) = G(x, y);
            IntColumna(m, $"K{++k}", "N1", gx, gy, 0, 300, c, 30, false, 50_000, 500_000, 500_000, $"A{k}");
        }

        var carga = new IntCargasDeClaro(30, 24, 300_000, 100_000, 21);
        var (x0, y0) = G(0, 0);
        var (x1, y1) = G(0, 500);
        IntBarraDeViga(m, "VA", "VA", "N1", v, new PuntoDelModelo(x0, y0, 300), Math.Cos(Math.PI / 6), 0.5, 600, 0, 600, false, carga);
        IntBarraDeViga(m, "VB", "VB", "N1", v, new PuntoDelModelo(x1, y1, 300), Math.Cos(Math.PI / 6), 0.5, 600, 0, 600, true, carga);
        IntBarraDeViga(m, "V1", "V1", "N1", v, new PuntoDelModelo(x0, y0, 300), -0.5, Math.Cos(Math.PI / 6), 500, 0, 500, false, carga);

        var r = EnsambleDeVigas.Ensamblar(m, IntSeleccion());
        Igual("las vigas toman el nombre de su eje girado", string.Join(", ", r.Vigas.Select(x => x.Nombre).OrderBy(x => x, StringComparer.Ordinal)), "N1 Eje 1, N1 Eje A, N1 Eje B");
        // La columna de 50 a 30° (su eje 2 alineado con la viga): ocupa 50 a lo largo de la viga. Ln = 600 − 50 = 550.
        Casi("claro libre 550 cm entre columnas giradas con la viga", IntViga(r, "N1 Eje A").Tramos[0].ClaroLibre, 550, 1e-6);
        Check("la viga B, dibujada al revés, tiene el mismo claro y V con el signo de la A",
            Math.Abs(IntViga(r, "N1 Eje B").Tramos[0].ClaroLibre - 550) < 1e-6
            && Math.Abs(IntViga(r, "N1 Eje B").Tramos[0].Estaciones[0].VuMinimo - IntViga(r, "N1 Eje A").Tramos[0].Estaciones[0].VuMinimo) < 1e-6);
        Igual("y las columnas el de sus dos ejes", string.Join(" ", EnsambleDeColumnas.Ensamblar(m, IntSeleccion()).Pilas.Select(p => p.Eje)), "1-A 2-A 1-B 2-B");
    }

    [Seccion(89, "Integración: fuerzas de los piers para muros de mampostería (CombinacionDeMuro, NTC-Mampostería 6.5.2.3)")]
    private static void IntegracionMuros()
    {
        var m = IntEdificio();
        var pier = m.Piers.Single(p => p.Nombre == "M1");
        var avisos = new List<string>();
        var c = EnsambleDeMuros.Combinaciones(pier, IntSeleccion(), avisos);

        // 1.3CM+1.5CV no se leyó para el pier: se avisa. SX: abajo P = −40 000 → Pu = 40 000, Vu = 12 000,
        // Mu = 2 500 000, M fuera del plano 30 000, factor 1.1. SY (dos renglones sin paso): Pu = 50 000 y 30 000
        // con |V| = 15 000 y |M| = 2 800 000.
        Check("avisa que el pier no trae 1.3CM+1.5CV", avisos.Any(a => a.Contains($"«{IntGrav}»", StringComparison.Ordinal)));
        Igual("tres combinaciones", c.Count, 3);
        var sx = c[0];
        Igual("SX: Pu, Vu, Mu, factor y M fuera del plano", (sx.Pu, sx.Vu, sx.Mu, sx.FactorDeCarga, sx.MuFueraDelPlano), (40_000.0, 12_000.0, 2_500_000.0, 1.1, 30_000.0));
        Casi("la P sin factor para VmR = 40 000/1.1", sx.CargaAxialParaCortante, 40_000 / 1.1, 1e-9);
        Igual("SY: mayor y menor compresión", (c[1].Pu, c[2].Pu, c[1].Vu, c[2].Mu), (50_000.0, 30_000.0, 15_000.0, 2_800_000.0));
    }
}
