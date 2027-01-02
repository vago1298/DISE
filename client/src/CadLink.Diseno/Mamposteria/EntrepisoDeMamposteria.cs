using CadLink.Diseno.Sismo;
using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  LA REVISIÓN DEL ENTREPISO PARA EL SISMO (NTC-Mampostería 2023, 4.1.10 a 4.1.14 y 12.3.2.4;
//  NTC-Sismo 2023, 1.7, 3.3, 4.2 y tabla 4.3.3)
//
//  Dos revisiones de conjunto, además de la de cada muro:
//
//    - RESISTENCIA. VRi ≥ 0.8Vui en cada entrepiso y dirección (ec. 4.1.10.1), con
//      VRi = FR Σ(0.5v'm + 0.3σi + η(ph·fyh)e)AT y σi ≤ 3.33v'm (ec. 4.1.12.1). σi es el peso desde la
//      azotea entre el área de TODOS los muros del entrepiso (de las dos direcciones), salvo con vigueta y
//      bovedilla en una sola dirección, que va muro por muro (4.1.12.2). Los muros de concreto suman su
//      resistencia (4.1.12.4) con el factor α = 0.8 que sugiere el comentario.
//
//    - DISTORSIONES. γli = γℓr·Q·R ≤ γmáx (ec. 4.1.14.1), con Q y γSV de la tabla 4.3.3 (capa común,
//      FactoresSismicos.Mamposteria) y la distorsión del análisis con el espectro reducido y CON el factor
//      de carga, porque la NTC-Sismo considera la de Seguridad de Vida un estado límite de falla (1.7). En el
//      grupo A, γSV no pasa de 0.004 y el sistema debe llevar refuerzo horizontal (NTC-Sismo 4.2.k). Si se da,
//      también Ocupación Inmediata (γ·R' con R' = 0.75R ≤ γOI, 1.7 y ec. 3.3.2b).
//
//  Y el MÉTODO SIMPLIFICADO de las estructuras Tipo II (12.3.2.4): el cortante del entrepiso se reparte
//  entre los muros en proporción a su área efectiva AE = FAE·AT, con FAE = (1.33L/H)² ≤ 1 (ec.
//  12.3.2.4.2.a), y cada muro se revisa con 12.4.3. Con él no se pide 4.1.10 (12.3.1.2). En Tipo I la
//  norma NO usa FAE: el comentario a 4.1.12 dice que se omite a propósito.
//
//  Del programa original: la idea de sumar las resistencias de los muros de un entrepiso por dirección
//  y compararlas con el cortante del entrepiso (su «ΣVm ≥ VE»). Se quitó la densidad mínima de muros
//  Z·U·S·N/56 (7.1.2b de la E.070), que la NTC no tiene, y el «ΣVm ≥ 3VE responde elásticamente».
//
//  Adaptado de motor/albanileria_engine.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia
//  MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Mampostería 2023.
// ============================================================================

/// <summary>Un entrepiso de muros de mampostería en una dirección de análisis.</summary>
public sealed record EntrepisoDeMamposteria
{
    /// <summary>El nombre del entrepiso («PB», «N1»).</summary>
    public string Nombre { get; init; } = "";

    /// <summary>«X» o «Y».</summary>
    public string Direccion { get; init; } = "X";

    /// <summary>Los muros de la dirección de análisis (los de menos de 15° de inclinación cuentan completos, 6.3.3).</summary>
    public required IReadOnlyList<MuroConfinado> Muros { get; init; }

    /// <summary>ΣAT de todos los muros del entrepiso, de las dos direcciones, cm² (4.1.12.1).</summary>
    public required double AreaDeTodosLosMuros { get; init; }

    /// <summary>W, el peso total desde la azotea hasta este entrepiso, sin factor de carga, kg; sin la parte que llevan columnas (4.1.12.3).</summary>
    public required double PesoTotal { get; init; }

    /// <summary>Vui, la fuerza cortante de diseño del entrepiso: la suma de las fuerzas sísmicas de arriba por su factor de carga, kg (4.1.11.1).</summary>
    public required double CortanteDeDiseno { get; init; }

    /// <summary>
    /// σ de cada muro, en el orden de <see cref="Muros"/>, kg/cm²: con vigueta y bovedilla en una sola
    /// dirección (4.1.12.2) o si se quiere muro por muro. Null usa σi = W/ΣAT para todos.
    /// </summary>
    public IReadOnlyList<double>? EsfuerzosPorMuro { get; init; }

    /// <summary>ΣVR de los muros de concreto de la dirección, calculada con la NTC-Concreto, kg (4.1.12.4).</summary>
    public double ResistenciaDeMurosDeConcreto { get; init; }

    /// <summary>α del comentario a 4.1.12: la fracción de la resistencia de los muros de concreto que se suma (0.8).</summary>
    public double FactorDeMurosDeConcreto { get; init; } = 0.8;

    /// <summary>El sistema de la tabla 4.3.3; null lo deduce de las piezas y del refuerzo horizontal de los muros.</summary>
    public SistemaDeMamposteria? Sistema { get; init; }

    /// <summary>Niveles de la estructura, para la nota 1 de la tabla 4.3.3 (más de seis reducen Q y γSV).</summary>
    public int Niveles { get; init; } = 1;

    /// <summary>Estructura del grupo A: γSV ≤ 0.004 y solo confinada con refuerzo horizontal (NTC-Sismo 4.2.k).</summary>
    public bool GrupoA { get; init; }

    /// <summary>R', el factor de sobre-resistencia con que se redujo el espectro de Seguridad de Vida (NTC-Sismo 3.3; ver <see cref="SobreResistencia"/>).</summary>
    public double FactorRPrima { get; init; } = 2.0;

    /// <summary>Altura del entrepiso entre los planos medios de las losas, cm, para la distorsión.</summary>
    public double AlturaDeEntrepiso { get; init; }

    /// <summary>Δ, el desplazamiento relativo del entrepiso con el espectro reducido, del caso de sismo SIN factor de carga, cm; null si no se revisa.</summary>
    public double? DesplazamientoRelativo { get; init; }

    /// <summary>El factor de carga que lleva Δ (1.1 en las combinaciones con sismo; 1 si el desplazamiento ya viene factorizado).</summary>
    public double FactorDeCargaDelDesplazamiento { get; init; } = 1.1;

    /// <summary>Δ con el espectro ELÁSTICO (Q = 1) para Ocupación Inmediata, sin factor de carga, cm; null si no se revisa.</summary>
    public double? DesplazamientoOcupacionInmediata { get; init; }
}

/// <summary>Lo que sale de revisar un entrepiso.</summary>
public sealed class ResultadoDeEntrepiso : ResultadoDeRevision
{
    /// <summary>El entrepiso revisado.</summary>
    public required EntrepisoDeMamposteria Entrepiso { get; init; }

    /// <summary>σi = W/ΣAT, kg/cm² (antes del tope de 3.33v'm).</summary>
    public double EsfuerzoPromedio { get; init; }

    /// <summary>La contribución de cada muro a VRi, kg, en el orden de los muros.</summary>
    public List<double> ResistenciaPorMuro { get; } = new();

    /// <summary>VRi, kg (ec. 4.1.12.1 más los muros de concreto).</summary>
    public double ResistenciaDelEntrepiso { get; init; }

    /// <summary>Q, γSV y γOI de la tabla 4.3.3 con que se revisó.</summary>
    public required FactoresDeComportamiento Factores { get; init; }

    /// <summary>γSV con que se revisó (con el tope del grupo A).</summary>
    public double DistorsionLimite { get; init; }

    /// <summary>γli = Δ·FC·Q·R'/h; NaN si no se dio Δ.</summary>
    public double DistorsionInelastica { get; init; } = double.NaN;
}

/// <summary>Un muro en el método simplificado de las estructuras Tipo II (12.3.2.4).</summary>
/// <param name="Coordenada">Posición del eje del muro perpendicular a la dirección de análisis, cm (para la excentricidad).</param>
/// <param name="CargaAxial">P del muro sin factor de carga, kg, con la combinación que dé el menor valor (12.4.3.2.1).</param>
public sealed record MuroDelMetodoSimplificado(MuroConfinado Muro, double Coordenada, double CargaAxial);

/// <summary>Un entrepiso de una estructura Tipo II que se analiza con el método simplificado (12.3.2.4).</summary>
public sealed record EntrepisoTipoII
{
    /// <summary>El nombre del entrepiso.</summary>
    public string Nombre { get; init; } = "";

    /// <summary>Los muros de la dirección de análisis con su posición y su carga axial.</summary>
    public required IReadOnlyList<MuroDelMetodoSimplificado> Muros { get; init; }

    /// <summary>Vu,j, el cortante de diseño del entrepiso en la dirección, kg (método estático de la NTC-Sismo).</summary>
    public required double CortanteDeDiseno { get; init; }

    /// <summary>Posición del centro de cortante del entrepiso, en la misma coordenada de los muros, cm.</summary>
    public required double CentroDeCortante { get; init; }

    /// <summary>B, la dimensión de la planta medida paralela a la excentricidad, cm (12.3.2.4.2.b).</summary>
    public required double DimensionEnPlanta { get; init; }

    /// <summary>Las dimensiones mayor y menor de la planta, cm (12.3.2.4.2.d y e).</summary>
    public required double DimensionMayor { get; init; }

    /// <summary>La dimensión menor de la planta, cm.</summary>
    public required double DimensionMenor { get; init; }

    /// <summary>HTot, la altura de la estructura sin pretiles, cm (12.3.2.4.2.f).</summary>
    public required double AlturaTotal { get; init; }

    /// <summary>Niveles sobre el terreno (12.3.2.4.2.f: no más de dos).</summary>
    public int Niveles { get; init; } = 2;

    /// <summary>12.3.2.4.2.a: al menos 75 % de las cargas verticales en muros continuos desde la cimentación y ligados por losas.</summary>
    public bool CargasEnMurosContinuos { get; init; } = true;

    /// <summary>12.3.2.4.2.c: dos muros perimetrales paralelos, cada uno de al menos la mitad de la planta.</summary>
    public bool MurosPerimetrales { get; init; } = true;

    /// <summary>12.3.2.4.2.g: el apéndice de azotea no pasa del 15 % de la planta alta.</summary>
    public bool ApendiceMenorQue15 { get; init; } = true;

    /// <summary>12.3.2.4.2.h: áreas aproximadamente rectangulares con lado corto de no más de 4 m.</summary>
    public bool TablerosDeHasta4m { get; init; } = true;
}

/// <summary>Lo que sale del método simplificado.</summary>
public sealed class ResultadoDelMetodoSimplificado : ResultadoDeRevision
{
    /// <summary>El entrepiso revisado.</summary>
    public required EntrepisoTipoII Entrepiso { get; init; }

    /// <summary>FAE de cada muro (ec. 12.3.2.4.2.a).</summary>
    public List<double> FactoresDeAreaEfectiva { get; } = new();

    /// <summary>Vu,i de cada muro (ec. 12.3.2.4.2.b), kg.</summary>
    public List<double> CortantePorMuro { get; } = new();

    /// <summary>VR de cada muro (12.4.3), kg.</summary>
    public List<double> ResistenciaPorMuro { get; } = new();

    /// <summary>es, la excentricidad torsional estática, cm.</summary>
    public double Excentricidad { get; init; }
}

/// <summary>Las revisiones de entrepiso de la mampostería.</summary>
public static class RevisionDeEntrepisos
{
    private const string N = "NTC-Mampostería 2023, ";

    /// <summary>
    /// FAE = (1.33L/H)² ≤ 1 (ec. 12.3.2.4.2.a): corrige la rigidez de los muros cortos, que trabajan más a
    /// flexión que a cortante. Solo se usa en el método simplificado de Tipo II.
    /// </summary>
    public static double FactorDeAreaEfectiva(double longitud, double alturaLibre) => Math.Min(1.0, Math.Pow(1.33 * longitud / alturaLibre, 2));

    /// <summary>
    /// El sistema de la tabla 4.3.3 que corresponde a los muros: de piezas huecas si alguno lo es, y «con
    /// refuerzo horizontal» solo si TODOS lo llevan (nota [2] de la tabla).
    /// </summary>
    public static SistemaDeMamposteria SistemaDe(IReadOnlyList<MuroConfinado> muros)
    {
        var huecas = muros.Any(m => m.Mamposteria.Pieza.EsHueca);
        var refuerzo = muros.Count > 0 && muros.All(m => m.Refuerzo is not null && m.Refuerzo.CuantiaResistenteEfectiva(m.Mamposteria, m.Espesor) > 0);
        return (huecas, refuerzo) switch
        {
            (false, true) => SistemaDeMamposteria.ConfinadaMacizaConRefuerzoHorizontal,
            (false, false) => SistemaDeMamposteria.ConfinadaMaciza,
            (true, true) => SistemaDeMamposteria.ConfinadaHuecaConRefuerzoHorizontal,
            _ => SistemaDeMamposteria.ConfinadaHueca
        };
    }

    /// <summary>
    /// La contribución de un muro a VRi con el esfuerzo σ (kg/cm², ya con su tope) de la ec. 4.1.12.1:
    /// FR(0.5v'm + 0.3σ + η(ph·fyh)e)AT.
    /// </summary>
    /// <remarks>
    /// η es el de 6.5.3.4.1.d (4.1.12.1 remite ahí) con la parte de la mampostería de esta misma ecuación,
    /// VmR = FR(0.5v'm + 0.3σ)AT; así la contribución queda k0k1·VmR + FR·ηs·(ph·fyh)e·AT, igual que en la
    /// revisión del muro pero sin el factor f, que 4.1.12.1 no lleva.
    /// </remarks>
    public static double ResistenciaDelMuro(MuroConfinado m, double sigma)
    {
        var fr = FactoresDeMamposteria.Cortante;
        var at = m.AreaBruta;
        var vmr = fr * ((0.5 * m.Mamposteria.Vm) + (0.3 * sigma)) * at;
        var efectiva = m.Refuerzo?.CuantiaResistenteEfectiva(m.Mamposteria, m.Espesor) ?? 0.0;

        if (m.Refuerzo is null || efectiva <= 0)
        {
            return vmr;
        }

        var k0 = RevisionDeMuros.FactorK0(m.AlturaLibre, m.Longitud);
        var k1 = Math.Max(0.0, 1.0 - (0.045 * efectiva));
        return (k0 * k1 * vmr) + (fr * m.Refuerzo.EtaS(m.Mamposteria) * efectiva * at);
    }

    /// <summary>Revisa la resistencia a cortante y las distorsiones de un entrepiso (4.1.10 a 4.1.14).</summary>
    public static ResultadoDeEntrepiso Revisar(EntrepisoDeMamposteria e)
    {
        var sistema = e.Sistema ?? SistemaDe(e.Muros);
        var factores = FactoresSismicos.Mamposteria(sistema, e.Niveles);
        var limite = e.GrupoA ? Math.Min(factores.GammaSV, 0.004) : factores.GammaSV;
        var sigma = e.AreaDeTodosLosMuros > 0 ? e.PesoTotal / e.AreaDeTodosLosMuros : 0.0;
        var porMuro = new List<double>();

        for (var i = 0; i < e.Muros.Count; i++)
        {
            var m = e.Muros[i];
            var s = e.EsfuerzosPorMuro is { } lista && i < lista.Count ? lista[i] : sigma;
            porMuro.Add(ResistenciaDelMuro(m, Math.Min(s, 3.33 * m.Mamposteria.Vm)));
        }

        var concreto = e.FactorDeMurosDeConcreto * e.ResistenciaDeMurosDeConcreto;
        var vri = porMuro.Sum() + concreto;
        var gamma = double.NaN;

        if (e.DesplazamientoRelativo is { } delta && e.AlturaDeEntrepiso > 0)
        {
            gamma = Distorsiones.Inelastico(delta * e.FactorDeCargaDelDesplazamiento, factores.Q, e.FactorRPrima) / e.AlturaDeEntrepiso;
        }

        var r = new ResultadoDeEntrepiso
        {
            Entrepiso = e,
            EsfuerzoPromedio = sigma,
            ResistenciaDelEntrepiso = vri,
            Factores = factores,
            DistorsionLimite = limite,
            DistorsionInelastica = gamma
        };

        r.ResistenciaPorMuro.AddRange(porMuro);

        var topados = e.Muros.Where(m => sigma > 3.33 * m.Mamposteria.Vm).ToList();
        r.Agregar(Revision.Resistencia($"Cortante del entrepiso {e.Nombre} en {e.Direccion}: 0.8Vui ≤ VRi", N + "4.1.10.1",
            0.8 * e.CortanteDeDiseno, vri, "kg",
            Invariant($"VRi = FR Σ(0.5v'm + 0.3σi + η(ph·fyh)e)AT (ec. 4.1.12.1) con σi = {sigma:0.###} kg/cm²")
            + (topados.Count > 0 ? " (topado en 3.33v'm)" : "")
            + (concreto > 0 ? Invariant($" + α·VR de muros de concreto = {concreto:0} kg (4.1.12.4)") : "")));

        if (!double.IsNaN(gamma))
        {
            r.Agregar(Revision.Maximo($"Distorsión inelástica del entrepiso {e.Nombre} en {e.Direccion} (Seguridad de Vida)",
                N + "4.1.14.1; NTC-Sismo 2023, 1.7 y tabla 4.3.3", gamma, limite, "",
                Invariant($"γli = Δ·FC·Q·R'/h con FC = {e.FactorDeCargaDelDesplazamiento:0.##}, Q = {factores.Q:0.#}, R' = {e.FactorRPrima:0.###}; {factores.Fuente}")
                + (e.GrupoA ? "; grupo A: γSV ≤ 0.004 (NTC-Sismo 4.2.k)" : "")));
        }

        if (e.DesplazamientoOcupacionInmediata is { } dOI && e.AlturaDeEntrepiso > 0 && factores.GammaOI > 0)
        {
            var rOI = 0.75 * e.FactorRPrima;
            var gOI = dOI * e.FactorDeCargaDelDesplazamiento * rOI / e.AlturaDeEntrepiso;
            r.Agregar(Revision.Maximo($"Distorsión de Ocupación Inmediata del entrepiso {e.Nombre} en {e.Direccion}",
                "NTC-Sismo 2023, 1.7, ec. 3.3.2b y tabla 4.3.3", gOI, factores.GammaOI, "",
                Invariant($"espectro elástico (Q = 1) por R' = 0.75R = {rOI:0.###} y FC = {e.FactorDeCargaDelDesplazamiento:0.##}")));
        }

        if (e.GrupoA)
        {
            var conRefuerzo = e.Muros.Count(m => m.Refuerzo is not null && m.Refuerzo.CuantiaResistenteEfectiva(m.Mamposteria, m.Espesor) > 0);
            r.Agregar(Revision.Minimo("Muros con refuerzo horizontal (grupo A)", "NTC-Sismo 2023, 4.2.k y nota [3] de la tabla 4.3.3",
                conRefuerzo, e.Muros.Count, "muros", "en el grupo A solo se admite mampostería confinada con refuerzo horizontal"));
        }

        var internos = e.Muros.Where(m => m.Espesor < 20.0 && m.Castillos.Any(c => c.Seccion.Interno)).ToList();

        if (internos.Count > 0)
        {
            r.Agregar(Revision.Maximo("Q con castillos internos en muros de menos de 20 cm", N + "6.2.4.2", factores.Q, 1.5, ""));
        }

        if (e.Muros.Any(m => m.Estructura == TipoDeEstructura.TipoII))
        {
            r.Avisos.Add("Estructura Tipo II: si se analiza con el método simplificado de 12.3.2.4, la revisión 4.1.10 no hace falta (12.3.1.2).");
        }

        if (e.Muros.Any(m => m.Longitud < 100.0))
        {
            r.Avisos.Add("Hay muros de menos de 1 m: el comentario a 4.1.12 recomienda despreciarlos en VRi; aquí se sumaron.");
        }

        r.Avisos.Add("Las distorsiones límite de la tabla 4.3.3 son de estructuras regulares: con irregularidades el capítulo 5 de la NTC-Sismo las reduce, y eso no se revisa aquí.");
        return r;
    }

    /// <summary>
    /// El método simplificado de las estructuras Tipo II (12.3.2.4): requisitos a) a h) de 12.3.2.4.2, reparto
    /// de Vu,j con AE = FAE·AT (ec. 12.3.2.4.2.b) y la resistencia de cada muro con 12.4.3.
    /// </summary>
    public static ResultadoDelMetodoSimplificado MetodoSimplificado(EntrepisoTipoII e)
    {
        var fae = e.Muros.Select(m => FactorDeAreaEfectiva(m.Muro.Longitud, m.Muro.AlturaLibre)).ToList();
        var ae = e.Muros.Select((m, i) => fae[i] * m.Muro.AreaBruta).ToList();
        var suma = ae.Sum();
        var momento = e.Muros.Select((m, i) => ae[i] * (m.Coordenada - e.CentroDeCortante)).Sum();
        var es = suma > 0 ? Math.Abs(momento) / suma : 0.0;

        var r = new ResultadoDelMetodoSimplificado { Entrepiso = e, Excentricidad = es };
        r.FactoresDeAreaEfectiva.AddRange(fae);

        r.Agregar(Revision.Minimo("Cargas verticales en muros continuos y ligados (12.3.2.4.2.a)", N + "12.3.2.4.2.a", e.CargasEnMurosContinuos ? 1 : 0, 1, "", "lo declara el proyectista"));
        r.Agregar(Revision.Maximo("Excentricidad torsional estática es", N + "12.3.2.4.2.b", es, 0.1 * e.DimensionEnPlanta, "cm",
            "es = |Σ AE·x|/ΣAE respecto al centro de cortante; no más de 0.1B"));
        r.Agregar(Revision.Minimo("Dos muros perimetrales paralelos de al menos la mitad de la planta (12.3.2.4.2.c)", N + "12.3.2.4.2.c", e.MurosPerimetrales ? 1 : 0, 1, "", "lo declara el proyectista"));
        r.Agregar(Revision.Maximo("Relación de dimensiones de la planta", N + "12.3.2.4.2.d", e.DimensionMayor / e.DimensionMenor, 2.0, ""));
        r.Agregar(Revision.Maximo("Altura entre dimensión menor de la planta", N + "12.3.2.4.2.e", e.AlturaTotal / e.DimensionMenor, 1.5, ""));
        r.Agregar(Revision.Maximo("Altura de la estructura", N + "12.3.2.4.2.f", e.AlturaTotal, 550.0, "cm"));
        r.Agregar(Revision.Maximo("Niveles de la estructura", N + "12.3.2.4.2.f", e.Niveles, 2, ""));
        r.Agregar(Revision.Minimo("Apéndice de azotea de no más del 15 % de la planta alta (12.3.2.4.2.g)", N + "12.3.2.4.2.g", e.ApendiceMenorQue15 ? 1 : 0, 1, "", "lo declara el proyectista"));
        r.Agregar(Revision.Minimo("Tableros rectangulares de lado corto ≤ 4 m (12.3.2.4.2.h)", N + "12.3.2.4.2.h", e.TablerosDeHasta4m ? 1 : 0, 1, "", "lo declara el proyectista"));

        for (var i = 0; i < e.Muros.Count; i++)
        {
            var m = e.Muros[i];
            var vu = suma > 0 ? e.CortanteDeDiseno * ae[i] / suma : 0.0;
            var muroTipoII = m.Muro with { Estructura = TipoDeEstructura.TipoII };
            var (vmr, vsr, _) = RevisionDeMuros.ResistenciaACortante(muroTipoII, m.CargaAxial);
            r.CortantePorMuro.Add(vu);
            r.ResistenciaPorMuro.Add(vmr + vsr);
            var nombre = string.IsNullOrEmpty(m.Muro.Nombre) ? Invariant($"{i + 1}") : m.Muro.Nombre;
            r.Agregar(Revision.Resistencia($"Cortante del muro {nombre} (método simplificado)", N + "12.3.2.4.2.i y 12.4.3", vu, vmr + vsr, "kg",
                Invariant($"FAE = {fae[i]:0.###}, Vu,i = Vu,j·AE/ΣAE; VmR = FR(0.5v'm·AT + 0.3P) ≤ 1.5FR·v'm·AT con P = {m.CargaAxial:0} kg")
                + (vsr > 0 ? Invariant($"; VsR = {vsr:0} kg (12.4.3.3.2)") : "")));
        }

        r.Avisos.Add("El método simplificado ignora torsión, volteo y flexibilidad del diafragma (12.3.2.4.2) y no pide 4.1.10 (12.3.1.2); cada muro sigue necesitando su revisión a compresión y flexocompresión.");
        return r;
    }
}
