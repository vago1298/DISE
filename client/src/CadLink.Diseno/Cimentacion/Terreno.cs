namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  EL TERRENO: CAPACIDAD DE CARGA DE CIMENTACIONES SOMERAS (NTC-Cimentaciones 2023, 3.3 y 3.4)
//
//  LA NTC TRABAJA CON ESTADOS LÍMITE. La revisión de falla de una zapata o una losa es la
//  desigualdad 3.4.2.1:
//
//      ΣQ·FC / A' < r
//
//  la suma de las acciones verticales en el nivel de desplante, cada una con su factor de carga
//  (el peso del suelo con factor unitario, 3.3.1), entre el área efectiva A' = B'·L' (3.4.2.3.7 a
//  3.4.2.3.9), contra la CAPACIDAD DE CARGA UNITARIA REDUCIDA r: la capacidad neta multiplicada por
//  el factor de resistencia FR de 3.3.3 (0.35 o 0.65) más la presión vertical total pv al nivel
//  de desplante (3.3.4, 3.4.2.3.2 y 3.4.2.3.3a).
//
//  EL «qadm» NO ES UN CONCEPTO DE LA NTC. El programa original comparaba la presión de servicio
//  con una presión admisible qadm (y con 1.3·qadm con sismo, criterio de la E.060 peruana). Eso es
//  diseño por esfuerzos permisibles: la NTC no lo tiene. Lo más cercano es el comentario de
//  3.4.2: el geotecnista da «un valor preliminar de presión de contacto máxima recomendable» que
//  sirve para dimensionar en primera aproximación, y el dimensionamiento se ajusta hasta cumplir
//  3.4.2.1 y el estado límite de servicio. Por eso aquí el terreno se recibe de cuatro maneras:
//
//    a) ResistenciaDeDiseno: el informe geotécnico da r, la capacidad de carga unitaria reducida
//       (ya con su FR y su pv). Es la forma de la NTC y la de los libros de Excel del usuario.
//    b) CapacidadUltimaNeta: el informe da la capacidad última neta qn; aquí se aplica el FR de
//       3.3.3 (que depende de la zona, de si la zapata es de colindancia y de Df) y se suma pv.
//    c) Parametros: cu o φ y los pesos volumétricos, con las ecuaciones analíticas 3.4.2.3.2 y
//       3.4.2.3.3 (suelos sensiblemente uniformes, 3.4.2.3.1), en cada combinación con su B', L'
//       y su inclinación δ (3.4.2.3.6).
//    d) PresionAdmisible: la práctica de «capacidad admisible». Se usa solo como la presión de
//       contacto máxima recomendable del comentario de 3.4.2, contra la presión de SERVICIO; la
//       revisión de falla 3.4.2.1 no se puede hacer con ella y se avisa.
//
//  Escrito desde cero con la NTC-Cimentaciones 2023 (el programa original solo tenía qadm y la
//  tabla de Morrison para el módulo de reacción).
// ============================================================================

/// <summary>Las zonas geotécnicas de la Ciudad de México (NTC-Cimentaciones, capítulo 2).</summary>
public enum ZonaGeotecnica
{
    /// <summary>Zona I, lomas.</summary>
    I,

    /// <summary>Zona II, transición.</summary>
    II,

    /// <summary>Zona III, lacustre.</summary>
    III
}

/// <summary>Cómo se tratan los suelos en las ecuaciones analíticas (3.4.2.3.1): puramente cohesivos o puramente friccionantes.</summary>
public enum ComportamientoDelSuelo
{
    /// <summary>Ec. 3.4.2.3.2: r = cu·Nc·FR + pv.</summary>
    Cohesivo,

    /// <summary>Ec. 3.4.2.3.3a: r = [p̄v(Nq − 1) + γ·B·Nγ/2]·FR + pv.</summary>
    Friccionante
}

/// <summary>En qué forma da el estudio de mecánica de suelos la resistencia del terreno.</summary>
public enum FormaDelDatoDelTerreno
{
    /// <summary>r, la capacidad de carga unitaria reducida (ya con FR y pv), kg/cm².</summary>
    ResistenciaDeDiseno,

    /// <summary>La capacidad de carga última neta, kg/cm²; aquí se aplican FR (3.3.3) y pv.</summary>
    CapacidadUltimaNeta,

    /// <summary>Los parámetros del suelo para las ecuaciones 3.4.2.3.2 y 3.4.2.3.3.</summary>
    Parametros,

    /// <summary>Una presión admisible de servicio: no es un concepto de la NTC (ver el encabezado).</summary>
    PresionAdmisible
}

/// <summary>Los parámetros del suelo bajo el desplante para las ecuaciones analíticas de 3.4.2.3.</summary>
public sealed record ParametrosDelSuelo
{
    /// <summary>Si se trata como cohesivo o friccionante (3.4.2.3.1).</summary>
    public required ComportamientoDelSuelo Comportamiento { get; init; }

    /// <summary>cu, la cohesión aparente de un ensaye UU, kg/cm² (suelo cohesivo).</summary>
    public double CohesionAparente { get; init; }

    /// <summary>φ, el ángulo de fricción interna, grados (suelo friccionante).</summary>
    public double AnguloDeFriccion { get; init; }

    /// <summary>γm, peso volumétrico total del suelo arriba del nivel freático, kg/m³.</summary>
    public required double PesoVolumetrico { get; init; }

    /// <summary>γ', peso volumétrico sumergido, kg/m³; si no se da, γm − 1 000.</summary>
    public double PesoSumergido { get; init; }

    /// <summary>
    /// La profundidad del nivel freático desde la superficie, cm, en la posición más desfavorable
    /// durante la vida útil (3.4.2.3.5). Infinita si no hay agua.
    /// </summary>
    public double NivelFreatico { get; init; } = double.PositiveInfinity;

    /// <summary>γ' a usar: el dado o γm − γw con γw = 1 000 kg/m³.</summary>
    public double GammaSumergido => PesoSumergido > 0 ? PesoSumergido : Math.Max(0, PesoVolumetrico - 1000.0);
}

/// <summary>Los datos geométricos de una revisión de capacidad de carga: los de cada combinación.</summary>
/// <param name="AnchoEfectivo">B', el menor de los lados efectivos (3.4.2.3.7), cm.</param>
/// <param name="LargoEfectivo">L', el mayor (3.4.2.3.8), cm.</param>
/// <param name="Desplante">Df, profundidad de desplante, cm.</param>
/// <param name="TanDelta">tan δ, la inclinación de la resultante respecto a la vertical (3.4.2.3.6).</param>
/// <param name="EsCircular">Cimiento circular (o se pide tratarlo como cuadrado en los coeficientes).</param>
public sealed record CasoDeCapacidad(double AnchoEfectivo, double LargoEfectivo, double Desplante, double TanDelta, bool EsCircular);

/// <summary>La capacidad de carga unitaria reducida que resultó, con lo necesario para la memoria.</summary>
/// <param name="R">r, kg/cm².</param>
/// <param name="FR">El factor de resistencia de 3.3.3 (0 si r se recibió hecho).</param>
/// <param name="Pv">pv, la presión vertical total al desplante, kg/cm².</param>
/// <param name="Ecuacion">De dónde salió, para la memoria.</param>
public sealed record ResistenciaDelTerreno(double R, double FR, double Nc, double Nq, double NGamma, double Pv, double PvEfectiva, string Ecuacion);

/// <summary>
/// El terreno de apoyo tal como lo entrega el estudio de mecánica de suelos, y la capacidad de carga
/// reducida r de la NTC-Cimentaciones que se deriva de él.
/// </summary>
public sealed class TerrenoDeCimentacion
{
    private TerrenoDeCimentacion(FormaDelDatoDelTerreno forma, double valor, ParametrosDelSuelo? parametros, ZonaGeotecnica zona, double gamma, string fuente)
    {
        Forma = forma;
        Valor = valor;
        Parametros = parametros;
        Zona = zona;
        PesoVolumetricoDelRelleno = gamma;
        Fuente = fuente;
    }

    /// <summary>La forma del dato.</summary>
    public FormaDelDatoDelTerreno Forma { get; }

    /// <summary>El valor dado (r, la capacidad neta o la presión admisible), kg/cm²; 0 con parámetros.</summary>
    public double Valor { get; }

    /// <summary>Los parámetros del suelo, si se dieron.</summary>
    public ParametrosDelSuelo? Parametros { get; }

    /// <summary>La zona geotécnica, para el FR de 3.3.3.</summary>
    public ZonaGeotecnica Zona { get; }

    /// <summary>El peso volumétrico del suelo sobre el desplante para calcular pv, kg/m³.</summary>
    public double PesoVolumetricoDelRelleno { get; }

    /// <summary>De dónde sale el dato (el estudio, su fecha): se cita en la memoria.</summary>
    public string Fuente { get; }

    /// <summary>¿Se puede revisar el estado límite de falla 3.4.2.1? No con una presión admisible.</summary>
    public bool PermiteRevisarFalla => Forma != FormaDelDatoDelTerreno.PresionAdmisible;

    /// <summary>El informe da r, la capacidad de carga unitaria reducida (con FR y pv), kg/cm².</summary>
    /// <param name="zona">
    /// La zona geotécnica del predio. Con r ya dada no cambia el FR, pero sí el asentamiento máximo de
    /// la tabla 3.1.1.2.2.3 (5 o 2.5 cm en la zona I, 30 o 15 cm en las zonas II y III); antes se
    /// fijaba la zona I y un predio de la zona II o III se revisaba con el límite de la zona I.
    /// </param>
    public static TerrenoDeCimentacion ConResistenciaDeDiseno(double r, string fuente = "estudio de mecánica de suelos", ZonaGeotecnica zona = ZonaGeotecnica.I) =>
        new(FormaDelDatoDelTerreno.ResistenciaDeDiseno, r, null, zona, 1600, fuente);

    /// <summary>
    /// El informe da la capacidad última neta qn, kg/cm²; aquí se aplica el FR de 3.3.3 y se suma
    /// pv = γ·Df con el peso volumétrico dado (kg/m³).
    /// </summary>
    public static TerrenoDeCimentacion ConCapacidadNeta(double qNeta, ZonaGeotecnica zona, double pesoVolumetrico, string fuente = "estudio de mecánica de suelos") =>
        new(FormaDelDatoDelTerreno.CapacidadUltimaNeta, qNeta, null, zona, pesoVolumetrico, fuente);

    /// <summary>Se calcula r con los parámetros del suelo (3.4.2.3.2 y 3.4.2.3.3).</summary>
    public static TerrenoDeCimentacion ConParametros(ParametrosDelSuelo parametros, ZonaGeotecnica zona, string fuente = "parámetros del estudio de mecánica de suelos") =>
        new(FormaDelDatoDelTerreno.Parametros, 0, parametros, zona, parametros.PesoVolumetrico, fuente);

    /// <summary>
    /// Una presión admisible de servicio, kg/cm². Solo se compara con la presión de contacto de
    /// servicio, como la «presión de contacto máxima recomendable» del comentario de 3.4.2.
    /// </summary>
    /// <param name="zona">La zona geotécnica del predio, para el asentamiento máximo (ver <see cref="ConResistenciaDeDiseno"/>).</param>
    public static TerrenoDeCimentacion ConPresionAdmisible(double qadm, string fuente = "estudio de mecánica de suelos", ZonaGeotecnica zona = ZonaGeotecnica.I) =>
        new(FormaDelDatoDelTerreno.PresionAdmisible, qadm, null, zona, 1600, fuente);

    /// <summary>
    /// FR de la capacidad de carga (3.3.3): 0.35 en zapatas de cualquier tipo en la zona I y en las
    /// de colindancia desplantadas a menos de 5 m en las zonas II y III; 0.65 en los demás casos.
    /// </summary>
    public static double FactorDeResistencia(ZonaGeotecnica zona, bool colindancia, double desplante) =>
        zona == ZonaGeotecnica.I || (colindancia && desplante < 500.0) ? 0.35 : 0.65;

    /// <summary>
    /// r para un caso, kg/cm², o null si el dato es una presión admisible (no hay r de la NTC).
    /// </summary>
    /// <param name="colindancia">La zapata es de colindancia (3.3.3.a).</param>
    public ResistenciaDelTerreno? Resistencia(CasoDeCapacidad caso, bool colindancia)
    {
        switch (Forma)
        {
            case FormaDelDatoDelTerreno.ResistenciaDeDiseno:
                return new ResistenciaDelTerreno(Valor, 0, 0, 0, 0, 0, 0, "r dada por el estudio de mecánica de suelos (" + Fuente + ")");

            case FormaDelDatoDelTerreno.CapacidadUltimaNeta:
            {
                var fr = FactorDeResistencia(Zona, colindancia, caso.Desplante);
                var pv = PesoVolumetricoDelRelleno / 1e6 * caso.Desplante;
                return new ResistenciaDelTerreno((Valor * fr) + pv, fr, 0, 0, 0, pv, pv,
                    "r = FR·qn + pv (NTC-Cimentaciones 3.3.4)");
            }

            case FormaDelDatoDelTerreno.Parametros:
                return Analitica(caso, colindancia);

            default:
                return null;
        }
    }

    /// <summary>Las ecuaciones 3.4.2.3.2 y 3.4.2.3.3 con las correcciones de 3.4.2.3.5 a 3.4.2.3.9.</summary>
    private ResistenciaDelTerreno Analitica(CasoDeCapacidad caso, bool colindancia)
    {
        var s = Parametros!;
        var fr = FactorDeResistencia(Zona, colindancia, caso.Desplante);
        var df = caso.Desplante;
        var b = Math.Max(1e-9, Math.Min(caso.AnchoEfectivo, caso.LargoEfectivo));
        var l = Math.Max(caso.AnchoEfectivo, caso.LargoEfectivo);
        var gm = s.PesoVolumetrico / 1e6;    // kg/cm³
        var gsum = s.GammaSumergido / 1e6;
        const double gw = 1000.0 / 1e6;

        // pv total y p̄v efectiva al desplante; el agua solo cuenta si el nivel freático está arriba de Df.
        var pv = gm * df;
        var u = s.NivelFreatico < df ? gw * (df - s.NivelFreatico) : 0.0;

        if (s.NivelFreatico < df)
        {
            pv = (gm * s.NivelFreatico) + ((gsum + gw) * (df - s.NivelFreatico));
        }

        var pve = pv - u;

        // Inclinación de la resultante (3.4.2.3.6): Nc y Nq por (1 − tan δ)²; δ ≥ 45° da r = 0
        // (comentario de 3.4.2.3.6: entonces solo rige el deslizamiento).
        if (caso.TanDelta >= 1.0)
        {
            return new ResistenciaDelTerreno(pv, fr, 0, 0, 0, pv, pve, "δ ≥ 45°: r = pv (comentario de 3.4.2.3.6)");
        }

        var inclinacion = Math.Pow(1 - caso.TanDelta, 2);

        if (s.Comportamiento == ComportamientoDelSuelo.Cohesivo)
        {
            // Nc = 5.14(1 + 0.25·Df/B + 0.25·B/L), con Df/B ≤ 2 y B/L ≤ 1 (ec. 3.4.2.3.3b).
            var dfb = Math.Min(df / b, 2.0);
            var bl = caso.EsCircular ? 1.0 : Math.Min(b / l, 1.0);
            var nc = 5.14 * (1 + (0.25 * dfb) + (0.25 * bl)) * inclinacion;
            var r = (s.CohesionAparente * nc * fr) + pv;
            return new ResistenciaDelTerreno(r, fr, nc, 0, 0, pv, pve, "r = cu·Nc·FR + pv (ec. 3.4.2.3.2)");
        }

        var phi = s.AnguloDeFriccion * Math.PI / 180.0;
        var tan = Math.Tan(phi);

        // Nq = e^(π·tan φ)·tan²(45° + φ/2) (ec. 3.4.2.3.3c), por 1 + (B/L)tan φ en rectángulos y
        // 1 + tan φ en círculos o cuadrados. Nγ = 2(Nq + 1)tan φ (ec. 3.4.2.3.3d), con el Nq sin
        // corregir por forma, por 1 − 0.4·B/L o por 0.6.
        var nq0 = Math.Exp(Math.PI * tan) * Math.Pow(Math.Tan((Math.PI / 4) + (phi / 2)), 2);
        var forma = caso.EsCircular ? 1.0 : b / l;
        var nq = nq0 * (1 + (forma * tan)) * inclinacion;
        var ng = 2 * (nq0 + 1) * tan * (caso.EsCircular ? 0.6 : 1 - (0.4 * forma));

        // γ bajo el desplante (3.4.2.3.5): si B es mayor que la profundidad Z del agua bajo el
        // desplante, γ = γ' + (Z/B)(γm − γ').
        var z = s.NivelFreatico - df;
        var gamma = z >= b ? gm : z <= 0 ? gsum : gsum + (z / b * (gm - gsum));
        var rf = ((((pve * (nq - 1)) + (gamma * b * ng / 2))) * fr) + pv;
        return new ResistenciaDelTerreno(rf, fr, 0, nq, ng, pv, pve, "r = [p̄v(Nq − 1) + γBNγ/2]·FR + pv (ec. 3.4.2.3.3a)");
    }

    /// <summary>
    /// El asentamiento inmediato de un medio homogéneo (ec. 3.4.3.2.1): δ = αe·B·(1 − ν²)·q0/E, con
    /// αe = 1.29·log(L/B) + 0.95, en cm.
    /// </summary>
    /// <param name="b">Ancho, cm.</param>
    /// <param name="l">Largo, cm.</param>
    /// <param name="q0">Presión de contacto, kg/cm².</param>
    /// <param name="modulo">E del suelo, kg/cm².</param>
    /// <param name="poisson">ν.</param>
    public static double AsentamientoInmediato(double b, double l, double q0, double modulo, double poisson)
    {
        var bb = Math.Min(b, l);
        var ll = Math.Max(b, l);
        var alfa = (1.29 * Math.Log10(ll / bb)) + 0.95;
        return alfa * bb * (1 - (poisson * poisson)) * q0 / modulo;
    }

    /// <summary>
    /// El asentamiento máximo de la tabla 3.1.1.2.2.3, cm: en la zona I 5 cm en construcciones
    /// aisladas y 2.5 cm en colindantes; en las zonas II y III, 30 y 15 cm. Es el valor medio en el
    /// área de la construcción, no el de una zapata.
    /// </summary>
    public static double AsentamientoMaximo(ZonaGeotecnica zona, bool colindante) =>
        zona == ZonaGeotecnica.I ? (colindante ? 2.5 : 5.0) : (colindante ? 15.0 : 30.0);
}
