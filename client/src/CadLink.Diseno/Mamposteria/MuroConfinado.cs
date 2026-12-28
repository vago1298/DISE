using CadLink.Diseno.Concreto;
using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  LA REVISIÓN DE UN MURO DE MAMPOSTERÍA CONFINADA (NTC-Mampostería 2023, capítulo 6)
//
//  Un muro es un pier de ETABS en un entrepiso: su geometría (L con los castillos, H libre, t), su
//  mampostería, sus castillos y su dala, el refuerzo horizontal si lo tiene y, por cada combinación de
//  carga, las fuerzas del pier ya factorizadas: Pu, Vu y Mu en su plano (y, si lo hay, el momento fuera
//  del plano). Por combinación se revisa:
//
//    - la compresión: Pu ≤ PR = FR·FE(f'm·AT + ΣAs·fy) (6.4.1.1), con FE de 3.1.2.3 o 3.1.2.4; un momento
//      fuera del plano entra como excentricidad de la carga, e = M/Pu, en FE (3.1.2.2.2.a y 3.1.2.3.1.b);
//    - la flexocompresión en el plano: Mu ≤ MR a esa Pu (6.4.2, método optativo o general);
//    - la fuerza cortante: Vu ≤ VR = VmR + VsR (6.5), con VmR de 6.5.2.1 (o 12.4.3.2.1 en Tipo II) y la
//      carga P SIN factor de carga de esa combinación (6.5.2.3), y VsR de 6.5.3.4 o 6.5.4 (12.4.3.3 en Tipo II).
//
//  Y una sola vez por muro: espesor y esbeltez (6.1.3), castillos en los extremos y a no más de 1.5H ni
//  4 m (6.2.1.1.a), dalas a no más de 3 m (6.2.1.2.a), el refuerzo horizontal obligatorio con v'm ≥ 10
//  (6.5.2.2) y la revisión completa de cada castillo y de la dala (6.2, con la tensión del puntal).
//
//  CONVENCIONES. Unidades kg y cm. Pu positiva en COMPRESIÓN (6.5.2.3); en ETABS la compresión del pier es
//  negativa: <see cref="CombinacionDeMuro.DesdeEtabs"/> cambia el signo y las unidades. Vu y Mu se toman
//  en valor absoluto (el muro es simétrico o se revisan los dos sentidos).
//
//  QUÉ SE QUITÓ DEL ORIGINAL Y POR QUÉ. El «sismo moderado = 0.5 severo», la revisión de fisuración
//  Ve ≤ 0.55Vm, el factor de amplificación 2 ≤ Vm1/Ve1 ≤ 3 y el α = Ve·L/Me de la E.070 no existen en la
//  NTC: aquí la revisión es de resistencia, con las fuerzas del análisis y la VmR de 6.5.2.1, que ya trae
//  su propio factor de forma f (6.5.2.4). El «Pg = CM + 0.25CV» se sustituye por la P sin factor de la
//  combinación (6.5.2.3). El esfuerzo admisible Fa de 7.1.1b se sustituye por PR con FE.
//
//  Adaptado de motor/albanileria/diseno.py y motor/albanileria_engine.py de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Mampostería 2023.
// ============================================================================

/// <summary>Dónde está el muro respecto de las losas que carga: decide el FE simplificado y el factor k (3.1.2.3).</summary>
public enum PosicionDelMuro
{
    /// <summary>Muro interior, limitado por losas continuas a los dos lados (k = 0.8).</summary>
    Interior,

    /// <summary>Muro extremo en que se apoyan losas (k = 1); la losa le carga con excentricidad (3.1.2.2.2.b).</summary>
    Extremo
}

/// <summary>Cómo se calcula la flexocompresión en el plano.</summary>
public enum MetodoDeFlexocompresion
{
    /// <summary>Optativo si los castillos extremos tienen el mismo acero; general si no.</summary>
    Automatico,

    /// <summary>Método optativo de 6.4.2.2 (solo con acero simétrico en los castillos extremos).</summary>
    Optativo,

    /// <summary>Método general de 6.4.2.1 con las hipótesis de 4.1.8.</summary>
    General
}

/// <summary>Un castillo del muro.</summary>
/// <param name="Posicion">Distancia del inicio del muro al eje del castillo, cm.</param>
public sealed record CastilloDelMuro(double Posicion, SeccionDeConfinante Seccion);

/// <summary>Las fuerzas de diseño de una combinación de carga en el muro, ya multiplicadas por su factor de carga.</summary>
/// <param name="Pu">Carga axial de diseño, kg, positiva en compresión.</param>
/// <param name="Vu">Fuerza cortante de diseño en el plano del muro, kg.</param>
/// <param name="Mu">Momento de diseño en el plano del muro, kg-cm (el mayor de los extremos del pier).</param>
/// <param name="FactorDeCarga">
/// El factor de carga de la combinación, para recuperar la P sin factor que pide VmR (6.5.2.3): 1.1 en
/// las combinaciones con sismo, donde todas las acciones llevan el mismo factor (NTC-Criterios 3.4).
/// </param>
/// <param name="MuFueraDelPlano">Momento normal al plano, kg-cm: el de un voladizo empotrado o el de empujes normales al muro (3.1.2.2.2.a).</param>
/// <param name="PSinFactor">La P sin factor de carga, kg, si se conoce directamente (manda sobre Pu/FactorDeCarga).</param>
public sealed record CombinacionDeMuro(
    string Nombre, double Pu, double Vu, double Mu, double FactorDeCarga = 1.1, double MuFueraDelPlano = 0.0, double? PSinFactor = null)
{
    /// <summary>
    /// La P de VmR: positiva en compresión y sin factor de carga, con las acciones permanentes, variables
    /// instantáneas y accidentales de esta combinación (6.5.2.3). Como se revisa cada combinación con la
    /// suya, la que lleva el sismo que descomprime el muro da el «menor valor» que pide la norma.
    /// </summary>
    public double CargaAxialParaCortante => PSinFactor ?? (FactorDeCarga > 0 ? Pu / FactorDeCarga : Pu);

    /// <summary>
    /// Una combinación a partir de las fuerzas de pier de ETABS en toneladas y t-m: la P de ETABS es negativa
    /// en compresión y aquí se cambia de signo; V2 y M3 son las del plano del muro y M2 la de fuera del plano.
    /// </summary>
    public static CombinacionDeMuro DesdeEtabs(
        string nombre, double pTon, double v2Ton, double m3TonMetro, double factorDeCarga = 1.1, double m2TonMetro = 0.0) =>
        new(nombre, -UnidadesMks.TonAKg(pTon), Math.Abs(UnidadesMks.TonAKg(v2Ton)), Math.Abs(UnidadesMks.TonMetroAKgCm(m3TonMetro)),
            factorDeCarga, Math.Abs(UnidadesMks.TonMetroAKgCm(m2TonMetro)));
}

/// <summary>
/// Un muro de mampostería confinada en un entrepiso, con todo lo que pide su revisión.
/// </summary>
public sealed record MuroConfinado
{
    /// <summary>El nombre del pier o del muro, para la memoria.</summary>
    public string Nombre { get; init; } = "";

    /// <summary>L, longitud del muro con sus castillos, cm (6.5.2.1: AT = t·L incluye los castillos).</summary>
    public required double Longitud { get; init; }

    /// <summary>H, altura libre entre elementos que le dan apoyo lateral, cm (una dala intermedia no la reduce, comentario a 6.1).</summary>
    public required double AlturaLibre { get; init; }

    /// <summary>t, espesor de la mampostería, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>La mampostería del muro, con f'm y v'm.</summary>
    public required MaterialDeMamposteria Mamposteria { get; init; }

    /// <summary>El concreto de los castillos y las dalas.</summary>
    public required MaterialConcreto ConcretoDeConfinantes { get; init; }

    /// <summary>El acero longitudinal de los castillos y las dalas.</summary>
    public MaterialAcero AceroDeConfinantes { get; init; } = new();

    /// <summary>Los castillos, ordenados o no, con su posición y su sección.</summary>
    public required IReadOnlyList<CastilloDelMuro> Castillos { get; init; }

    /// <summary>La dala de cerramiento del muro, si se quiere revisar con él.</summary>
    public SeccionDeConfinante? Dala { get; init; }

    /// <summary>El refuerzo horizontal (barras en juntas o malla), si lo tiene.</summary>
    public RefuerzoHorizontal? Refuerzo { get; init; }

    /// <summary>Interior o extremo, para FE (3.1.2.3).</summary>
    public PosicionDelMuro Posicion { get; init; } = PosicionDelMuro.Interior;

    /// <summary>b, longitud de apoyo de la losa en un muro extremo, cm (ec. 3.1.2.2.2); 0 toma b = t.</summary>
    public double ApoyoDeLaLosa { get; init; }

    /// <summary>L', separación de los muros transversales, contrafuertes o castillos que restringen el desplazamiento fuera del plano, cm (3.1.2.4); 0 si no se considera.</summary>
    public double SeparacionDeRigidizantes { get; init; }

    /// <summary>Los extremos superior e inferior están restringidos fuera del plano por el sistema de piso o dalas (3.1.2.3.1.a.1); si no, k = 2.</summary>
    public bool ExtremosRestringidos { get; init; } = true;

    /// <summary>Los claros que soporta difieren en más de 50 % (FE = 0.6, 3.1.2.3.1.a).</summary>
    public bool ClarosDesiguales { get; init; }

    /// <summary>La carga viva de diseño pasa de la muerta (FE = 0.6, 3.1.2.3.1.a).</summary>
    public bool VivaMayorQueMuerta { get; init; }

    /// <summary>k de la ec. 3.1.2.3.1 si se quiere fijar; null lo deduce (0.8 interior, 1 extremo, 2 sin restricción arriba).</summary>
    public double? FactorDeAlturaEfectiva { get; init; }

    /// <summary>Dalas intermedias en la altura H (6.2.1.2.a pide una a no más de 3 m).</summary>
    public int DalasIntermedias { get; init; }

    /// <summary>Tipo I o Tipo II (1.6): cambia espesores, castillos, VmR y VsR (capítulo 12).</summary>
    public TipoDeEstructura Estructura { get; init; } = TipoDeEstructura.TipoI;

    /// <summary>El método de flexocompresión en el plano (6.4.2).</summary>
    public MetodoDeFlexocompresion Metodo { get; init; } = MetodoDeFlexocompresion.Automatico;

    /// <summary>Primer nivel de mampostería: traslapes de castillos solo en el tercio medio (4.2.7.5.2).</summary>
    public bool PrimerNivel { get; init; }

    /// <summary>AT = t·L, cm².</summary>
    public double AreaBruta => Espesor * Longitud;

    /// <summary>H/L.</summary>
    public double RelacionDeAspecto => AlturaLibre / Longitud;

    /// <summary>ΣAs, el acero longitudinal de todos los castillos, cm² (6.4.1.1).</summary>
    public double AceroDeCastillos => Castillos.Sum(c => c.Seccion.AreaLongitudinal);

    /// <summary>Los castillos ordenados por posición.</summary>
    public IReadOnlyList<CastilloDelMuro> CastillosOrdenados => Castillos.OrderBy(c => c.Posicion).ToList();

    /// <summary>La distancia entre los ejes de los castillos extremos, cm.</summary>
    public double LongitudEntreEjes => Castillos.Count < 2 ? 0.0 : Castillos.Max(c => c.Posicion) - Castillos.Min(c => c.Posicion);

    /// <summary>El tablero más largo entre ejes de castillos consecutivos, cm.</summary>
    public double TableroMasLargo
    {
        get
        {
            var x = CastillosOrdenados.Select(c => c.Posicion).ToList();
            return x.Count < 2 ? Longitud : x.Zip(x.Skip(1), (a, b) => b - a).Max();
        }
    }

    /// <summary>
    /// Los castillos de un muro con la misma sección en todos: en los extremos y los intermedios que pide
    /// 6.2.1.1.a (ver <see cref="DisenoDeConfinantes.PosicionesDeCastillos"/>).
    /// </summary>
    public static IReadOnlyList<CastilloDelMuro> CastillosRepartidos(double longitud, double alturaLibre, SeccionDeConfinante seccion) =>
        DisenoDeConfinantes.PosicionesDeCastillos(longitud, alturaLibre, seccion.Hc).Select(x => new CastilloDelMuro(x, seccion)).ToList();
}

/// <summary>Lo que sale de revisar una combinación de carga en el muro.</summary>
public sealed class ResultadoDeCombinacion : ResultadoDeRevision
{
    /// <summary>La combinación revisada.</summary>
    public required CombinacionDeMuro Combinacion { get; init; }

    /// <summary>FE, el factor de excentricidad y esbeltez que se usó.</summary>
    public double FE { get; init; }

    /// <summary>De dónde salió FE: «3.1.2.3.1.a (0.7, muro interior)», etc.</summary>
    public string FuenteDeFE { get; init; } = "";

    /// <summary>PR = FR·FE(f'm·AT + ΣAs·fy), kg (6.4.1.1).</summary>
    public double PR { get; init; }

    /// <summary>La flexocompresión en el plano con la Pu de la combinación (6.4.2).</summary>
    public required ResultadoDeFlexocompresion Flexion { get; init; }

    /// <summary>P sin factor con que se calculó VmR, kg.</summary>
    public double CargaParaCortante { get; init; }

    /// <summary>VmR de 6.5.2.1 (o 12.4.3.2.1), kg.</summary>
    public double VmR { get; init; }

    /// <summary>VsR de 6.5.3.4, 6.5.4 o 12.4.3.3, kg.</summary>
    public double VsR { get; init; }

    /// <summary>VR = VmR + VsR, kg (6.5.1.1).</summary>
    public double VR => VmR + VsR;

    /// <summary>η, la eficiencia del refuerzo horizontal (ec. 6.5.3.4.1.d o .h); 0 sin refuerzo.</summary>
    public double Eta { get; init; }
}

/// <summary>Lo que sale de revisar un muro confinado: sus revisiones de una vez y las de cada combinación.</summary>
public sealed class ResultadoDeMuroConfinado : ResultadoDeRevision
{
    /// <summary>El muro revisado.</summary>
    public required MuroConfinado Muro { get; init; }

    /// <summary>El resultado de cada combinación, en el orden en que se dieron.</summary>
    public List<ResultadoDeCombinacion> Combinaciones { get; } = new();

    /// <summary>La revisión de cada castillo, en el orden del muro.</summary>
    public List<ResultadoDeConfinante> Castillos { get; } = new();

    /// <summary>La revisión de la dala, si el muro la trae.</summary>
    public ResultadoDeConfinante? Dala { get; init; }

    /// <summary>f de 6.5.2.4 (1 en estructuras Tipo II, 12.4.3.2.1).</summary>
    public double FactorDeAspecto { get; init; }

    /// <summary>Mo = As·fy·d' del método optativo, kg-cm; 0 si no aplica.</summary>
    public double MomentoDeFlexionPura { get; init; }

    /// <summary>d' entre los centroides del acero de los castillos extremos, cm.</summary>
    public double DistanciaEntreAceros { get; init; }

    /// <summary>(ph·fyh)e, kg/cm²; 0 sin refuerzo horizontal que cuente.</summary>
    public double CuantiaResistenteEfectiva { get; init; }

    /// <summary>La tensión del puntal en los castillos con el mayor Vu, kg (6.2.2.1).</summary>
    public double TensionDelPuntalEnCastillos { get; init; }

    /// <summary>La tensión del puntal en la dala con el mayor Vu, kg (6.2.2.1).</summary>
    public double TensionDelPuntalEnDala { get; init; }
}

/// <summary>La revisión de los muros de mampostería confinada.</summary>
public static class RevisionDeMuros
{
    private const string N = "NTC-Mampostería 2023, ";

    /// <summary>
    /// f de la ec. 6.5.2.4: 1.5 con H/L ≤ 0.2, 1.0 con H/L ≥ 1.0, interpolado entre los dos. En estructuras
    /// Tipo II la ec. 12.4.3.2.1 no lo lleva (f = 1).
    /// </summary>
    public static double FactorDeAspecto(double alturaLibre, double longitud, TipoDeEstructura estructura = TipoDeEstructura.TipoI)
    {
        if (estructura == TipoDeEstructura.TipoII)
        {
            return 1.0;
        }

        var r = alturaLibre / longitud;
        return r <= 0.2 ? 1.5 : r >= 1.0 ? 1.0 : 1.5 - (0.5 * (r - 0.2) / 0.8);
    }

    /// <summary>k0 de la ec. 6.5.3.4.1.e: 1.3 con H/L ≤ 1.0, 1.0 con H/L ≥ 1.5, interpolado entre los dos.</summary>
    public static double FactorK0(double alturaLibre, double longitud)
    {
        var r = alturaLibre / longitud;
        return r <= 1.0 ? 1.3 : r >= 1.5 ? 1.0 : 1.3 - (0.3 * (r - 1.0) / 0.5);
    }

    /// <summary>
    /// FE, el factor de reducción por excentricidad y esbeltez, para una excentricidad fuera del plano
    /// <paramref name="excentricidadFuera"/> (cm) además de la de la losa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Con restricción lateral de muros transversales o castillos (L' &gt; 0) se usa la ec. 3.1.2.4.1, con
    /// H/L' hasta 1 (más allá el muro queda entre rigidizantes más cercanos que su altura y FE = 0.9).
    /// </para>
    /// <para>
    /// Si no, y se cumplen las tres condiciones de 3.1.2.3.1.a (extremos restringidos, e ≤ t/6 sin fuerzas
    /// normales al plano y H/t ≤ 20), FE = 0.7 en muros interiores con claros parecidos y 0.6 en los demás. Si
    /// alguna falla, FE es el menor de ese valor y el de la ec. 3.1.2.3.1, con e' = e + t/24 (3.1.2.3.1.b).
    /// </para>
    /// <para>
    /// La excentricidad de la losa en muros extremos es ec = t/2 − b/3 (ec. 3.1.2.2.2); con b = t vale t/6,
    /// justo el límite de 3.1.2.3.1.a.2.
    /// </para>
    /// </remarks>
    public static (double FE, string Fuente) FactorFE(MuroConfinado muro, double excentricidadFuera = 0.0)
    {
        var t = muro.Espesor;
        var h = muro.AlturaLibre;
        var extremo = muro.Posicion == PosicionDelMuro.Extremo;
        var b = muro.ApoyoDeLaLosa > 0 ? muro.ApoyoDeLaLosa : t;
        var ec = extremo ? Math.Max(0.0, (t / 2.0) - (b / 3.0)) : 0.0;
        var e = ec + Math.Abs(excentricidadFuera);
        var ePrima = e + (t / 24.0);
        var k = muro.FactorDeAlturaEfectiva ?? (!muro.ExtremosRestringidos ? 2.0 : extremo ? 1.0 : 0.8);
        var simplificado = !extremo && !muro.ClarosDesiguales && !muro.VivaMayorQueMuerta ? 0.7 : 0.6;
        var ecuacion = Math.Max(0.0, 1.0 - (2.0 * ePrima / t)) * Math.Max(0.0, 1.0 - Math.Pow(k * h / (30.0 * t), 2));

        if (muro.SeparacionDeRigidizantes > 0)
        {
            var r = Math.Min(1.0, h / muro.SeparacionDeRigidizantes);
            var fe = Math.Min(0.9, (ecuacion * (1.0 - r)) + r);
            return (fe, Invariant($"ec. 3.1.2.4.1 con e' = {ePrima:0.##} cm, k = {k:0.##} y H/L' = {r:0.###}"));
        }

        var condiciones = muro.ExtremosRestringidos && e <= (t / 6.0) + 1e-9 && Math.Abs(excentricidadFuera) <= 1e-9 && h / t <= 20.0 + 1e-9;

        if (condiciones)
        {
            return (simplificado, Invariant($"3.1.2.3.1.a: {simplificado:0.#} ({(simplificado > 0.65 ? "muro interior con claros parecidos" : "muro extremo, claros desiguales o CV > CM")})"));
        }

        return (Math.Min(simplificado, ecuacion),
            Invariant($"3.1.2.3.1.b: menor de {simplificado:0.#} y la ec. 3.1.2.3.1 = {ecuacion:0.###} (e' = {ePrima:0.##} cm, k = {k:0.##})"));
    }

    /// <summary>
    /// VmR, VsR y η del muro con la carga axial sin factor <paramref name="p"/> (kg, positiva en compresión).
    /// </summary>
    /// <remarks>
    /// <para>
    /// VmR = FR(0.5v'm·AT + 0.3P)f ≤ 1.5FR·v'm·AT·f (ec. 6.5.2.1), FR = 0.7; con P de tensión, VmR = 0 (6.5.2.3).
    /// </para>
    /// <para>
    /// VsR = FR·η·(ph·fyh)e·AT (ec. 6.5.3.4.1.a), con η = (k0k1 − 1)VmR/(FR(ph·fyh)e·AT) + ηs a compresión
    /// (ec. 6.5.3.4.1.d) y η = k1ηs a tensión (ec. 6.5.3.4.1.h), k1 = 1 − α(ph·fyh)e, α = 0.045 cm²/kg. Así
    /// VR = k0k1·VmR + FR·ηs·(ph·fyh)e·AT: la parte de la mampostería crece por k0 (la resistencia máxima,
    /// no la de agrietamiento) y baja por k1 con el refuerzo. η no se acota en cero: la norma no lo hace.
    /// </para>
    /// <para>
    /// En estructuras Tipo II, VsR = 0.5FR·AT con piezas huecas y FR·AT con macizas (en kg con AT en cm²,
    /// ecs. 12.4.3.3.2.a y b), con un refuerzo que cumpla 6.5.3.1 a 6.5.3.3.
    /// </para>
    /// </remarks>
    public static (double VmR, double VsR, double Eta) ResistenciaACortante(MuroConfinado muro, double p)
    {
        var fr = FactoresDeMamposteria.Cortante;
        var at = muro.AreaBruta;
        var m = muro.Mamposteria;
        var f = FactorDeAspecto(muro.AlturaLibre, muro.Longitud, muro.Estructura);
        var vmr = p < 0 ? 0.0 : Math.Min(fr * ((0.5 * m.Vm * at) + (0.3 * p)) * f, 1.5 * fr * m.Vm * at * f);

        var efectiva = muro.Refuerzo?.CuantiaResistenteEfectiva(m, muro.Espesor) ?? 0.0;

        if (muro.Refuerzo is null || efectiva <= 0)
        {
            return (vmr, 0.0, 0.0);
        }

        if (muro.Estructura == TipoDeEstructura.TipoII)
        {
            return (vmr, (m.Pieza.EsHueca ? 0.5 : 1.0) * fr * at, double.NaN);
        }

        var k0 = FactorK0(muro.AlturaLibre, muro.Longitud);
        var k1 = Math.Max(0.0, 1.0 - (0.045 * efectiva));
        var etaS = muro.Refuerzo.EtaS(m);
        var eta = p >= 0 ? (((k0 * k1) - 1.0) * vmr / (fr * efectiva * at)) + etaS : k1 * etaS;
        return (vmr, fr * eta * efectiva * at, eta);
    }

    /// <summary>Revisa el muro con todas sus combinaciones de carga.</summary>
    public static ResultadoDeMuroConfinado Revisar(MuroConfinado muro, IEnumerable<CombinacionDeMuro> combinaciones)
    {
        var combos = combinaciones.ToList();
        var m = muro.Mamposteria;
        var t = muro.Espesor;
        var h = muro.AlturaLibre;
        var acero = muro.AceroDeConfinantes;
        var castillos = muro.CastillosOrdenados;
        var tipoII = muro.Estructura == TipoDeEstructura.TipoII;
        var vuMax = combos.Count == 0 ? 0.0 : combos.Max(c => Math.Abs(c.Vu));
        var tensionCastillo = DisenoDeConfinantes.TensionEnCastillo(vuMax, h, muro.LongitudEntreEjes);
        var tensionDala = DisenoDeConfinantes.TensionEnDala(vuMax, muro.TableroMasLargo, muro.LongitudEntreEjes);

        // Método optativo: el mismo acero en los dos castillos extremos (6.4.2.2.1).
        var simetrico = castillos.Count >= 2
            && Math.Abs(castillos[0].Seccion.AreaLongitudinal - castillos[^1].Seccion.AreaLongitudinal) < 1e-9;
        var optativo = muro.Metodo == MetodoDeFlexocompresion.Optativo
            || (muro.Metodo == MetodoDeFlexocompresion.Automatico && simetrico);
        var dPrima = castillos.Count >= 2 ? castillos[^1].Posicion - castillos[0].Posicion : 0.0;
        var d = castillos.Count >= 1 ? muro.Longitud - castillos[0].Posicion : 0.0;
        var mo = castillos.Count >= 2 ? castillos[0].Seccion.AreaLongitudinal * acero.Fy * dPrima : 0.0;
        var capas = castillos.SelectMany(c => c.Seccion.CapasDeAcero
            .Select(k => new CapaDeAcero(k.As, c.Posicion - (c.Seccion.Hc / 2.0) + k.Profundidad))).ToList();

        var dala = muro.Dala is null
            ? null
            : DisenoDeConfinantes.Revisar(muro.Dala,
                new UsoDelConfinante(t, h, muro.Estructura, tensionDala, muro.PrimerNivel), muro.ConcretoDeConfinantes, acero);

        var res = new ResultadoDeMuroConfinado
        {
            Muro = muro,
            Dala = dala,
            FactorDeAspecto = FactorDeAspecto(h, muro.Longitud, muro.Estructura),
            MomentoDeFlexionPura = optativo ? mo : 0.0,
            DistanciaEntreAceros = dPrima,
            CuantiaResistenteEfectiva = muro.Refuerzo?.CuantiaResistenteEfectiva(m, t) ?? 0.0,
            TensionDelPuntalEnCastillos = tensionCastillo,
            TensionDelPuntalEnDala = tensionDala
        };

        // Una sola vez por muro: material, geometría y confinamiento.
        foreach (var r in m.Revisar(muro.Estructura))
        {
            res.Agregar(r);
        }

        res.Agregar(Revision.Minimo("Espesor de la mampostería", N + (tipoII ? "12.4.1" : "6.1.3"), t, tipoII ? 10.0 : 12.0, "cm"));
        res.Agregar(Revision.Maximo("Relación altura libre a espesor, H/t", N + (tipoII ? "12.4.1" : "6.1.3"), h / t, 25.0, ""));

        if (castillos.Count == 0)
        {
            res.Agregar(Revision.Minimo("Castillos del muro", N + "6.2.1.1.a", 0, 2, "", "un muro sin castillos no es confinado (6.1.2)"));
        }
        else
        {
            var inicio = castillos[0].Posicion - (castillos[0].Seccion.Hc / 2.0);
            var fin = muro.Longitud - (castillos[^1].Posicion + (castillos[^1].Seccion.Hc / 2.0));
            res.Agregar(Revision.Maximo("Distancia de los extremos del muro a sus castillos", N + "6.2.1.1.a",
                Math.Max(Math.Max(inicio, fin), 0.0), 0.0, "cm", "hay castillo en cada extremo del muro"));
            res.Agregar(Revision.Maximo("Separación entre ejes de castillos", N + "6.2.1.1.a", muro.TableroMasLargo,
                Math.Min(1.5 * h, 400.0), "cm", "no más de 1.5H ni de 4 m"));
        }

        res.Agregar(Revision.Maximo("Separación vertical entre dalas", N + "6.2.1.2.a", h / (muro.DalasIntermedias + 1), 300.0, "cm",
            "dala en cada extremo horizontal del muro y a no más de 3 m"));

        if (m.Vm >= 10.0 - 1e-9)
        {
            res.Agregar(Revision.Minimo("Refuerzo horizontal obligatorio (v'm ≥ 10 kg/cm²)", N + "6.5.2.2",
                muro.Refuerzo?.CuantiaResistente(t) ?? 0.0, 3.0, "kg/cm²", "con v'm ≥ 10 kg/cm² el muro lleva refuerzo horizontal"));
        }

        if (muro.Refuerzo is not null)
        {
            var hc = castillos.Count > 0 ? castillos.Min(c => c.Seccion.Hc) : 0.0;
            var rec = castillos.Count > 0 ? castillos[0].Seccion.Recubrimiento : 0.0;

            foreach (var r in muro.Refuerzo.Revisar(m, t, hc, rec, muro.ConcretoDeConfinantes, res.Avisos))
            {
                res.Agregar(r);
            }
        }

        // Cada castillo; al muro pasan las revisiones de cada sección distinta una sola vez.
        var vistas = new HashSet<SeccionDeConfinante>();

        foreach (var c in castillos)
        {
            var rc = DisenoDeConfinantes.Revisar(c.Seccion,
                new UsoDelConfinante(t, h, muro.Estructura, tensionCastillo, muro.PrimerNivel), muro.ConcretoDeConfinantes, acero);
            res.Castillos.Add(rc);

            if (vistas.Add(c.Seccion))
            {
                var prefijo = Invariant($"Castillo {c.Seccion.Bc:0.#}×{c.Seccion.Hc:0.#} ({c.Seccion.Descripcion}): ");

                foreach (var r in rc.Revisiones)
                {
                    res.Agregar(r with { Concepto = prefijo + r.Concepto });
                }

                res.Avisos.AddRange(rc.Avisos.Where(a => !res.Avisos.Contains(a)));
            }
        }

        if (dala is not null)
        {
            var prefijo = Invariant($"Dala {dala.Seccion.Bc:0.#}×{dala.Seccion.Hc:0.#} ({dala.Seccion.Descripcion}): ");

            foreach (var r in dala.Revisiones)
            {
                res.Agregar(r with { Concepto = prefijo + r.Concepto });
            }

            res.Avisos.AddRange(dala.Avisos.Where(a => !res.Avisos.Contains(a)));
        }

        // Por combinación: compresión, flexocompresión y cortante.
        var fuerzaDeCastillos = muro.AceroDeCastillos * acero.Fy;

        foreach (var c in combos)
        {
            var pu = c.Pu;
            var eFuera = pu > 0 && Math.Abs(c.MuFueraDelPlano) > 0 ? Math.Abs(c.MuFueraDelPlano) / pu : 0.0;
            var (fe, fuenteFE) = FactorFE(muro, eFuera);
            var pr = FactoresDeMamposteria.Compresion * fe * ((m.Fm * muro.AreaBruta) + fuerzaDeCastillos);

            var flexion = optativo && castillos.Count >= 2
                ? FlexocompresionDeMuros.Optativo(pu, pr, mo, d, fuerzaDeCastillos)
                : FlexocompresionDeMuros.General(pu, muro.Longitud, t, m.Fm, capas, acero);

            var p = c.CargaAxialParaCortante;
            var (vmr, vsr, eta) = ResistenciaACortante(muro, p);

            var rc = new ResultadoDeCombinacion
            {
                Combinacion = c,
                FE = fe,
                FuenteDeFE = fuenteFE,
                PR = pr,
                Flexion = flexion,
                CargaParaCortante = p,
                VmR = vmr,
                VsR = vsr,
                Eta = double.IsNaN(eta) ? 0.0 : eta
            };

            rc.Agregar(Revision.Resistencia($"Carga vertical resistente PR [{c.Nombre}]", N + "6.4.1.1", Math.Max(pu, 0.0), pr, "kg",
                Invariant($"PR = FR·FE(f'm·AT + ΣAs·fy) con FR = 0.6 y FE = {fe:0.###} ({fuenteFE})")
                + (eFuera > 0 ? Invariant($"; incluye e = M/Pu = {eFuera:0.##} cm fuera del plano") : "")));

            rc.Agregar(Revision.Resistencia($"Momento resistente en el plano MR [{c.Nombre}]", N + (flexion.Metodo.StartsWith("opt", StringComparison.Ordinal) ? "6.4.2.2" : "6.4.2.1"),
                Math.Abs(c.Mu), flexion.MR, "kg-cm",
                Invariant($"método {flexion.Metodo} con Pu = {pu:0} kg y FR = {flexion.FR:0.##}")));

            var nota = p < 0
                ? "P de tensión: VmR = 0 (6.5.2.3) y el refuerzo horizontal toma todo el cortante (6.5.1.3)"
                : Invariant($"VmR = {vmr:0} kg con P = {p:0} kg sin factor (6.5.2.3) y f = {res.FactorDeAspecto:0.###}");

            if (vsr != 0)
            {
                nota += Invariant($"; VsR = {vsr:0} kg") + (tipoII ? " (12.4.3.3.2)" : Invariant($" con η = {rc.Eta:0.###} (6.5.3.4)"));
            }

            rc.Agregar(Revision.Resistencia($"Fuerza cortante resistente VR = VmR + VsR [{c.Nombre}]", N + (tipoII ? "12.4.3.1.1" : "6.5.1.1"),
                Math.Abs(c.Vu), rc.VR, "kg", nota));

            if (rc.Eta < 0)
            {
                rc.Avisos.Add(Invariant($"[{c.Nombre}] η = {rc.Eta:0.###} < 0: con esta cuantía la reducción k1 de la mampostería pesa más que el refuerzo (6.5.3.4); la norma no acota η."));
            }

            res.Combinaciones.Add(rc);

            foreach (var r in rc.Revisiones)
            {
                res.Agregar(r);
            }

            res.Avisos.AddRange(rc.Avisos);
        }

        // Lo que hay que decir.
        res.Avisos.Add("El muro se revisa como un tablero sin aberturas: toda abertura de más de 40 cm (60 cm en Tipo II) lleva castillos y dalas en su perímetro (6.2.5, 12.4.2.4) y cada segmento se revisa como un muro (3.2.1.8).");
        res.Avisos.Add("Las dalas son continuas en todo el perímetro de la edificación (6.1.4); los pretiles llevan castillos a no más de 4 m y dala de remate si miden más de 50 cm (6.2.1.1.c y 6.2.1.2.a).");

        if (castillos.Any(c => c.Seccion.Interno) && t < 20.0)
        {
            res.Avisos.Add("Castillos internos en un muro de menos de 20 cm: se admite como confinado solo con Q ≤ 1.5 (6.2.4.2).");
        }

        if (!simetrico && muro.Metodo == MetodoDeFlexocompresion.Optativo)
        {
            res.Avisos.Add("Se pidió el método optativo con castillos extremos de distinto acero: 6.4.2.2.1 lo admite solo con barras simétricas; se usó el As del primer castillo.");
        }

        if (m.OrigenDeFm == OrigenDeLaResistencia.TablaDeLaPieza)
        {
            res.Avisos.Add("f'm de la tabla de la pieza: vale si se cumplen a) a d) de 2.8.1.4.3 (pieza y mortero de 2.1 y 2.5, altura/espesor de la pieza ≥ 0.5, juntas de 10 a 12 mm o de 10 a 15 mm y f'p de ensaye).");
        }

        return res;
    }
}
