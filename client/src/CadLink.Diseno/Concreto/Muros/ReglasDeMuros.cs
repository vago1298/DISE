namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  LOS LÍMITES DE LOS MUROS DE CONCRETO SEGÚN SU GRADO DE DUCTILIDAD (NTC-Concreto 2023, 6.5,
//  7.5, 8.7 y 5.7)
//
//  Las constantes que cambian de un grado a otro, en un solo sitio y con su inciso. Qué aplica en
//  cada grado: media aplica 6.5 «además de los señalados» (7.5.1); alta, los requisitos «de los
//  capítulos precedentes» (8.2.2) más los de 8.7, y donde 8.7 da su propio valor (espesor de 25 cm,
//  cuantía de 0.0025, VR con su tope de la sección, amplificación del cortante) ese sustituye al de
//  6.5 y 7.5.
//
//  Del programa original no quedó ninguna constante: los αc = 0.80/0.53 que coinciden con los de
//  la E.060 11.10.5 vienen aquí de 6.5.5.3.3 y 8.7.5.1; el tope Vn ≤ 2.6√f'c·Acv, el Ø = 0.85, la
//  amplificación por Mn/Mua con 1.5 ≤ Mn/Mua ≤ R (que el original además topaba por error en R/2),
//  las cuantías y separaciones de la E.060 11.10 y 21.9 y el δu = 0.75R o 0.85R de la E.030 se
//  cambiaron por lo que dice la NTC en cada grado.
//
//  Escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>Los límites de diseño de muros de concreto que dependen del grado de ductilidad.</summary>
public static class ReglasDeMuros
{
    /// <summary>La cita de un inciso en el formato de la memoria: «NTC-Concreto 2023, 8.7.5.1».</summary>
    public static string Inciso(string inciso) => "NTC-Concreto 2023, " + inciso;

    // ------------------------------------------------------------------ cortante en el plano

    /// <summary>
    /// αc de las ecs. 6.5.5.3.3 y 8.7.5.1, en kg/cm²: 0.80 si Hm/Lm ≤ 1.5, 0.53 si Hm/Lm ≥ 2.0 y en
    /// línea recta entre los dos.
    /// </summary>
    /// <remarks>
    /// El texto de 6.5.5.3.3 dice «0.53 … para Hm/Lm ≤ 2.0», que repetiría el primer renglón; es una
    /// errata por «≥ 2.0», como dice 8.7.5.1 y como se lee del renglón de la interpolación.
    /// </remarks>
    public static double AlfaC(double hmEntreLm) =>
        hmEntreLm <= 1.5 ? 0.80 : hmEntreLm >= 2.0 ? 0.53 : 0.80 - (0.27 * (hmEntreLm - 1.5) / 0.5);

    /// <summary>
    /// αc con tensión neta en el muro (ec. 6.5.5.3.4): 0.53(1 + Pu/35Ag) ≥ 0, con Pu negativa en
    /// tensión, en kg y cm².
    /// </summary>
    public static double AlfaCEnTension(double pu, double ag) => Math.Max(0.0, 0.53 * (1.0 + (pu / (35.0 * ag))));

    /// <summary>El tope de 6.5.5.3.2 en baja y media: Vu ≤ 2√f'c·Acv, en kg.</summary>
    public static double CortanteMaximoBajaYMedia(MaterialConcreto c, double acv) => 2.0 * c.RaizFcCortante * acv;

    /// <summary>El tope de VR de los segmentos que comparten una fuerza lateral en alta: FR·2.12√f'c·Acv (8.7.5.4).</summary>
    public const double CoeficienteDelGrupo = 2.12;

    /// <summary>El tope de cada segmento en alta: FR·2.65√f'c·Acm (8.7.5.4 y 8.7.5.5).</summary>
    public const double CoeficienteDelSegmento = 2.65;

    /// <summary>
    /// fyt para la resistencia a cortante del muro (tabla 2.4.2.2.4.a): hasta 7 000 kg/cm² en muros
    /// de ductilidad alta (su nota 9: todo el refuerzo transversal de esos muros) y 4 200 en los
    /// demás («otras» del renglón de fuerza cortante).
    /// </summary>
    public static double FytDeCortante(MaterialAcero acero, Ductilidad d) => Math.Min(acero.Fy, d == Ductilidad.Alta ? 7000.0 : 4200.0);

    /// <summary>fy para cortante por fricción: no más de 4 200 kg/cm², sea cual sea el grado (5.7.2.1).</summary>
    public static double FyDeFriccion(MaterialAcero acero) => Math.Min(acero.Fy, 4200.0);

    /// <summary>fy de diseño a flexocompresión en muros (tabla 2.4.2.2.4.a): hasta 7 000 kg/cm² en los tres grados.</summary>
    public const double FyMaximoDeFlexion = 7000.0;

    // ------------------------------------------------------------------ amplificación (8.7.4.3)

    /// <summary>Ωv de la tabla 8.7.4.3.3: 1.0 si Hmsc/Lm ≤ 1.0, 1.5 si ≥ 2.0 y en línea recta entre los dos.</summary>
    public static double OmegaV(double hmscEntreLm) =>
        hmscEntreLm <= 1.0 ? 1.0 : hmscEntreLm >= 2.0 ? 1.5 : 1.0 + (0.5 * (hmscEntreLm - 1.0));

    /// <summary>ωv de la tabla 8.7.4.3.3: 1.0 si Hmsc/Lm &lt; 2.0; 0.8 + 0.13·Hn^(1/3) con Hn en metros si ≥ 2.0.</summary>
    public static double OmegaMinusculaV(double hmscEntreLm, double hnMetros) =>
        hmscEntreLm >= 2.0 ? 0.8 + (0.13 * Math.Cbrt(Math.Max(0, hnMetros))) : 1.0;

    /// <summary>
    /// El tope del producto Ωv·ωv: 2.0 (8.7.4.3.4). Su comentario explica que es el mayor factor de
    /// reducción de las ordenadas espectrales por sobre-resistencia. El programa original topaba su
    /// Mn/Mua en R/2 por error; aquí no hay R: el tope es el de la NTC.
    /// </summary>
    public const double ProductoMaximoDeAmplificacion = 2.0;

    // ------------------------------------------------------------------ cuantías y separaciones

    /// <summary>El umbral de 6.5.6.1: con Vu ≤ 0.13FR·αc·λ√f'c·Acv basta la tabla 6.5.6.1, kg.</summary>
    public static double UmbralDeRefuerzoMinimo(MaterialConcreto c, double alfaC, double acv, double fr = FactoresDeResistencia.Cortante) =>
        0.13 * fr * alfaC * c.Lambda * c.RaizFcCortante * acv;

    /// <summary>
    /// ρl y ρt mínimas de la tabla 6.5.6.1 (muros colados en sitio con barras corrugadas y fy ≥ 4 200):
    /// 0.0012 y 0.0020 con barras del no. 5 o menores; 0.0015 y 0.0025 con barras mayores.
    /// </summary>
    /// <param name="varilla">La varilla de esa dirección.</param>
    /// <param name="vertical">ρl (vertical) o ρt (horizontal).</param>
    public static double CuantiaDeLaTabla(VarillaCorrugada varilla, bool vertical) =>
        varilla.Octavos <= 5 ? (vertical ? 0.0012 : 0.0020) : (vertical ? 0.0015 : 0.0025);

    /// <summary>La cuantía mínima con cortante mayor que el umbral (6.5.6.2) y en alta (8.7.3.2.1): 0.0025.</summary>
    public const double CuantiaMinima = 0.0025;

    /// <summary>
    /// ρl mínima de la ec. 6.5.6.2: 0.0025 + 0.5(2.5 − Hm/Lm)(ρt − 0.0025), no menos de 0.0025, que
    /// no necesita pasar de la ρt que pide el cortante.
    /// </summary>
    /// <param name="hmEntreLm">Hm/Lm.</param>
    /// <param name="rhoT">La ρt colocada.</param>
    /// <param name="rhoTRequerida">
    /// La ρt que pide el cortante de 6.5.5.3.3. Se toma al menos 0.0025 (la ρt que la norma pide
    /// siempre en este caso, 6.5.6.2.b): leída al pie de la letra, una ρt «para resistir cortante»
    /// casi nula dejaría ρl por debajo del mínimo de la propia ecuación.
    /// </param>
    public static double CuantiaVerticalMinima(double hmEntreLm, double rhoT, double rhoTRequerida)
    {
        var ecuacion = Math.Max(CuantiaMinima, CuantiaMinima + (0.5 * (2.5 - hmEntreLm) * (rhoT - CuantiaMinima)));
        return Math.Min(ecuacion, Math.Max(CuantiaMinima, rhoTRequerida));
    }

    /// <summary>
    /// La separación máxima de las barras verticales, cm: el menor de 3t y 45 cm (6.5.7.1.1; 45 cm
    /// también en alta, 8.7.3.2.1) y, si se requiere refuerzo para el cortante en el plano, L/3.
    /// </summary>
    public static double SeparacionVerticalMaxima(double t, double lm, bool requiereRefuerzoPorCortante) =>
        Math.Min(Math.Min(3 * t, 45.0), requiereRefuerzoPorCortante ? lm / 3 : double.PositiveInfinity);

    /// <summary>
    /// La separación máxima de las barras horizontales, cm: el menor de 3t y 45 cm (6.5.7.2.1 y
    /// 8.7.3.2.1) y, si se requiere refuerzo para el cortante en el plano, L/5.
    /// </summary>
    public static double SeparacionHorizontalMaxima(double t, double lm, bool requiereRefuerzoPorCortante) =>
        Math.Min(Math.Min(3 * t, 45.0), requiereRefuerzoPorCortante ? lm / 5 : double.PositiveInfinity);

    /// <summary>
    /// ¿Se requieren dos capas? Baja y media (6.5.7.1.3): siempre, salvo muros de menos de 15 cm o
    /// con esfuerzo cortante medio de diseño menor que 0.6√f'c. Alta (8.7.3.2.2): si
    /// Vu &gt; 0.5λ√f'c·Acv o Hm/Lm ≥ 2.0.
    /// </summary>
    /// <param name="vu">El cortante de diseño en el plano, kg.</param>
    public static bool RequiereDosCapas(Ductilidad d, MaterialConcreto c, double t, double vu, double acv, double hmEntreLm) =>
        d == Ductilidad.Alta
            ? vu > 0.5 * c.Lambda * c.RaizFcCortante * acv || hmEntreLm >= 2.0
            : t >= 15.0 && vu / acv >= 0.6 * c.RaizFcCortante;

    /// <summary>El inciso de las dos capas.</summary>
    public static string IncisoDeDosCapas(Ductilidad d) => d == Ductilidad.Alta ? "8.7.3.2.2" : "6.5.7.1.3";

    // ------------------------------------------------------------------ dimensiones

    /// <summary>
    /// El espesor mínimo, cm, y de qué sale.
    /// Baja (tabla 6.5.3.2): de carga, el mayor de 14 cm y 0.06H; de relleno, el mayor de 10 cm y
    /// 0.04H; 10 cm en construcciones de hasta dos niveles con entrepisos de hasta 3 m (6.5.3.2.1).
    /// Media (7.5.2.1): el mayor de 18 cm y 0.06H. Alta (8.7.3.1.1.c y d): 25 cm y 0.06H.
    /// En media y alta, 0.06H no rige si se hace un análisis de pandeo lateral de los bordes o se les
    /// da restricción lateral.
    /// </summary>
    /// <remarks>
    /// 7.5.2.1 dice «el menor de 180 mm y 0.06 veces la altura», que dejaría muros de media más
    /// delgados que los de baja (de carga) en entrepisos altos, contra lo que dice su comentario
    /// («el espesor mínimo de muros de ductilidad media es mayor que el requerido para muros de
    /// ductilidad baja»); se toma «el mayor», del lado de la seguridad.
    /// </remarks>
    public static (double Minimo, string Inciso) EspesorMinimo(
        Ductilidad d, double alturaLibre, bool deCarga, int niveles, bool analisisDePandeo)
    {
        var h = Math.Max(0, alturaLibre);

        switch (d)
        {
            case Ductilidad.Alta:
                return (Math.Max(25.0, analisisDePandeo ? 0.0 : 0.06 * h), "8.7.3.1.1.c y d");
            case Ductilidad.Media:
                return (Math.Max(18.0, analisisDePandeo ? 0.0 : 0.06 * h), "7.5.2.1");
            default:
                if (niveles is > 0 and <= 2 && h <= 300.0 + 1e-9)
                {
                    return (10.0, "6.5.3.2.1");
                }

                return deCarga ? (Math.Max(14.0, 0.06 * h), "tabla 6.5.3.2.a y b") : (Math.Max(10.0, 0.04 * h), "tabla 6.5.3.2.c y d");
        }
    }

    /// <summary>La relación L/t máxima: 70 con Pu &lt; 0.3Ag·f'c y 40 con más carga (tabla 6.5.3.1 y 8.7.3.1.1.b).</summary>
    public static double RelacionLargoEspesorMaxima(double puMaxima, double ag, double fc) => puMaxima >= 0.3 * ag * fc ? 40.0 : 70.0;

    // ------------------------------------------------------------------ orillas y elementos de borde

    /// <summary>
    /// La separación vertical máxima del refuerzo transversal en las orillas de un muro de baja
    /// (tabla 6.5.3.4) o de media (tabla 7.5.3.1.3) donde no se requiere elemento de borde, cm:
    /// el menor de 8db y 20 cm en Grado 42; de 6db y 15 cm en Grados 56 y 70.
    /// </summary>
    /// <param name="db">El diámetro de la barra más delgada del refuerzo primario de flexión de la orilla, cm.</param>
    public static double SeparacionEnOrillaBajaYMedia(MaterialAcero a, double db) =>
        a.Grado >= 56 ? Math.Min(6 * db, 15.0) : Math.Min(8 * db, 20.0);

    /// <summary>
    /// La de la tabla 6.5.7.4.1 (baja, fuera del elemento de borde, con Ast &gt; 0.01Ag): la de
    /// 6.5.3.4 y además t/2, cm.
    /// </summary>
    public static double SeparacionConRestriccionLateral(MaterialAcero a, double db, double t) =>
        Math.Min(SeparacionEnOrillaBajaYMedia(a, db), t / 2);

    /// <summary>
    /// La separación de la tabla 8.7.7.5.b, cm. Dentro del mayor de Lm y Mu/4Vu arriba y abajo de
    /// la sección crítica: el menor de 6db (Grado 42), 5db (56) o 4db (70) y 15 cm. En otras
    /// ubicaciones: el menor de 8db y 20 cm (Grado 42) o de 6db y 15 cm (56 y 70).
    /// </summary>
    public static double SeparacionDeLaTabla8775(MaterialAcero a, double db, bool zonaCritica)
    {
        if (zonaCritica)
        {
            var veces = a.Grado >= 70 ? 4.0 : a.Grado >= 56 ? 5.0 : 6.0;
            return Math.Min(veces * db, 15.0);
        }

        return a.Grado >= 56 ? Math.Min(6 * db, 15.0) : Math.Min(8 * db, 20.0);
    }

    /// <summary>
    /// El límite de la profundidad del eje neutro de la ec. 8.7.7.2.a: se requieren elementos de
    /// borde si c ≥ Lm/(600·1.5·δu/Hmsc), con δu/Hmsc no menor que 0.005, cm.
    /// </summary>
    public static double ProfundidadLimite(double lm, double deltaUEntreHmsc) =>
        lm / (600.0 * 1.5 * Math.Max(deltaUEntreHmsc, 0.005));

    /// <summary>
    /// La capacidad de distorsión de la ec. 8.7.7.2.b:
    /// δc/Hmsc = (1/100)(4 − (1/50)(Lm/b)(c/b) − Vu/(2.1√f'c·Acv)), no menor que 0.015.
    /// </summary>
    /// <remarks>
    /// En la extracción del texto el «(1/50)» sale como un término aparte; la forma correcta, la del
    /// ACI 318-19 ec. 18.10.6.2b de la que se tomó, lo multiplica por (Lm/b)(c/b).
    /// </remarks>
    public static double DistorsionDeCapacidad(double lm, double b, double c, double vu, MaterialConcreto concreto, double acv) =>
        Math.Max(0.015, (4.0 - (lm / b * (c / b) / 50.0) - (vu / (2.1 * Math.Sqrt(concreto.Fc) * acv))) / 100.0);

    /// <summary>El ancho mínimo de 8.7.7.2.b.2 y 8.7.7.4.f.1: b ≥ √(Lm·c/40), cm.</summary>
    public static double AnchoPorEstabilidad(double lm, double c) => Math.Sqrt(lm * c / 40.0);

    /// <summary>El esfuerzo de la fibra extrema que pide elemento de borde: 0.2f'c (8.7.7.3).</summary>
    public static double EsfuerzoQueRequiereBorde(double fc) => 0.2 * fc;

    /// <summary>El esfuerzo debajo del cual el elemento de borde se puede descontinuar: 0.15f'c (8.7.7.3).</summary>
    public static double EsfuerzoParaDescontinuar(double fc) => 0.15 * fc;

    /// <summary>
    /// La longitud horizontal del elemento de borde desde la fibra extrema en compresión: el mayor de
    /// c − 0.1Lm y c/2 (8.7.7.4.a), cm.
    /// </summary>
    public static double LongitudDeBorde(double c, double lm) => Math.Max(c - (0.1 * lm), c / 2);

    /// <summary>hx máximo en un elemento de borde: el menor de 35 cm y 2b/3 (8.7.7.4.f), cm.</summary>
    public static double HxMaximoEnBorde(double b) => Math.Min(35.0, 2.0 * b / 3.0);

    /// <summary>
    /// Ash/(s·bc) de los estribos rectangulares del elemento de borde (tabla 8.7.7.4.g): el mayor de
    /// a) 0.3(Ag/Ach − 1)f'c/fyt y b) 0.09f'c/fyt, con Ag y Ach del elemento de borde (comentario a
    /// 8.7.7.4: Ag = Lbe·b, Ach = bc1·bc2).
    /// </summary>
    public static (double Valor, string Ecuacion) AshEntreSbc(double ag, double ach, double fc, double fyt)
    {
        var a = 0.3 * ((ag / ach) - 1.0) * fc / fyt;
        var b = 0.09 * fc / fyt;
        return a >= b ? (a, "tabla 8.7.7.4.g.a: 0.3(Ag/Ach − 1)f'c/fyt") : (b, "tabla 8.7.7.4.g.b: 0.09f'c/fyt");
    }

    /// <summary>
    /// La cuantía del refuerzo longitudinal de la orilla sobre la que hay que confinarla aunque no se
    /// requiera elemento de borde: 28/fy (8.7.7.5.b, en kg/cm²).
    /// </summary>
    public static double CuantiaDeOrillaQueConfina(MaterialAcero a) => 28.0 / a.Fy;

    /// <summary>El cortante debajo del cual las horizontales de la orilla no necesitan doblez: 0.27√f'c·Acv (8.7.7.5.a), kg.</summary>
    public static double CortanteSinGanchos(MaterialConcreto c, double acv) => 0.27 * Math.Sqrt(c.Fc) * acv;

    /// <summary>El cortante sobre el que los traslapes de las horizontales se confinan: 1.0√f'c·Acv (8.7.7.4.l), kg.</summary>
    public static double CortanteQueConfinaTraslapes(MaterialConcreto c, double acv) => 1.0 * Math.Sqrt(c.Fc) * acv;

    /// <summary>La cuantía longitudinal mínima en los extremos: 1.6√f'c/fy (8.7.3.2.4.a, en kg/cm²).</summary>
    public static double CuantiaMinimaEnExtremos(MaterialConcreto c, MaterialAcero a) => 1.6 * Math.Sqrt(c.Fc) / a.Fy;

    /// <summary>hx máximo en las orillas de muros de baja en sistemas duales: 50 cm (6.5.7.4.2).</summary>
    public const double HxMaximoDualBaja = 50.0;

    /// <summary>hx máximo del refuerzo transversal de 8.4.5.2.e en orillas confinadas sin elemento especial: 35 cm.</summary>
    public const double HxMaximoEnOrilla = 35.0;

    // ------------------------------------------------------------------ altura crítica (6.5.4.2.2)

    /// <summary>Hcr: el mayor de L y Mu/4Vu (6.5.4.2.2), cm.</summary>
    public static double AlturaCritica(double l, double mu, double vu) =>
        Math.Max(l, Math.Abs(vu) > 1e-9 ? Math.Abs(mu) / (4.0 * Math.Abs(vu)) : 0.0);

    // ------------------------------------------------------------------ cortante por fricción (5.7)

    /// <summary>μ de la tabla 5.7.2.1 (con λ; para concreto ligero λ no pasa de 0.85).</summary>
    public static double CoeficienteDeFriccion(SuperficieDeJunta s, double lambda)
    {
        var l = lambda < 1.0 ? Math.Min(lambda, 0.85) : 1.0;
        return s switch
        {
            SuperficieDeJunta.Monolitica => 1.4 * l,
            SuperficieDeJunta.Rugosa => 1.0 * l,
            _ => 0.6 * l
        };
    }

    /// <summary>
    /// El máximo de VR/FR de la tabla 5.7.2.3, kg: concreto monolítico o contra concreto endurecido
    /// con rugosidades de 6 mm, el menor de 0.2f'c·Ac, (34 + 0.08f'c)Ac y 110Ac; otros casos, el
    /// menor de 0.2f'c·Ac y 55Ac.
    /// </summary>
    /// <remarks>
    /// Las celdas de la tabla repiten FR en cada expresión («FR 0.2f'c·Ac»), aunque la columna dice
    /// que son valores máximos de VR/FR: el FR ya está afuera y no se aplica dos veces.
    /// </remarks>
    public static double FriccionMaxima(SuperficieDeJunta s, double fc, double ac) =>
        s == SuperficieDeJunta.Lisa
            ? Math.Min(0.2 * fc, 55.0) * ac
            : Math.Min(Math.Min(0.2 * fc, 34.0 + (0.08 * fc)), 110.0) * ac;
}
