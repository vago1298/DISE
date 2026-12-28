namespace CadLink.Diseno.Sismo;

// ============================================================================
//  LO QUE EL DISEÑO DE LOS ELEMENTOS NECESITA DE LA NTC-SISMO 2023
//
//  No es el análisis sísmico (eso lo hacen ETABS y la hoja de análisis sísmico de CadLink): es lo
//  que el diseño de una viga, una columna, un muro o un muro de mampostería le pregunta a la norma
//  de sismo:
//
//    - el factor de comportamiento sísmico Q y las distorsiones límite γSV y γOI de cada sistema
//      estructural (tablas 4.3.1 y 4.3.3);
//    - el factor de sobre-resistencia R (3.3);
//    - cómo se pasa de los desplazamientos del análisis, que se hace con el espectro reducido, a los
//      que de verdad tendrá la estructura: multiplicados por QR' (1.7). Los muros de concreto lo
//      necesitan para decidir si llevan elementos de borde.
//
//  En el programa original estas preguntas las contestaba la E.030 peruana (0.75R y 0.85R para el
//  desplazamiento inelástico, el factor R del sistema, el «sismo moderado» de la mitad del severo).
//  Aquí las contesta la NTC-Sismo 2023, con su notación.
// ============================================================================

/// <summary>Los sistemas estructurales de concreto de la tabla 4.3.1 de la NTC-Sismo 2023.</summary>
public enum SistemaDeConcreto
{
    /// <summary>i) Marcos.</summary>
    Marcos,

    /// <summary>ii) Marcos de elementos prefabricados equivalentes a monolíticos.</summary>
    MarcosPrefabricados,

    /// <summary>iii) Sistema dual de marcos y muros de concreto.</summary>
    DualMarcosYMuros,

    /// <summary>iv) Sistema formado por muros de concreto.</summary>
    Muros,

    /// <summary>v) Muros de concreto prefabricado (solo ductilidad media o baja).</summary>
    MurosPrefabricados,

    /// <summary>vi) Dual de marcos y muros acoplados (solo ductilidad alta).</summary>
    DualMurosAcoplados,

    /// <summary>vii) Dual de marcos de concreto y contraventeos metálicos (media o baja).</summary>
    DualContraventeos,

    /// <summary>viii) Marcos con muros diafragma no desligados.</summary>
    MarcosConMurosDiafragma,

    /// <summary>ix) Columnas de concreto en voladizo (solo ductilidad baja).</summary>
    ColumnasEnVoladizo,

    /// <summary>xii) Dual de columnas y marcos o muros con losas planas (media o baja).</summary>
    DualConLosasPlanas,

    /// <summary>xiii) Columnas interconectadas con losas planas (solo ductilidad baja).</summary>
    LosasPlanas
}

/// <summary>Los sistemas de mampostería de la tabla 4.3.3 de la NTC-Sismo 2023.</summary>
public enum SistemaDeMamposteria
{
    ConfinadaMacizaConRefuerzoHorizontal,
    ConfinadaMaciza,
    ConfinadaHuecaConRefuerzoHorizontal,
    ConfinadaHueca,
    HuecaReforzadaInteriormente,
    NoConfinadaNiReforzada,
    PiedrasNaturales
}

/// <summary>
/// Q y las distorsiones límite de un sistema estructural.
/// </summary>
/// <param name="Q">Factor de comportamiento sísmico para Seguridad de Vida.</param>
/// <param name="GammaSV">Distorsión límite de Seguridad de Vida.</param>
/// <param name="GammaOI">Distorsión límite de Ocupación Inmediata; 0 si la tabla no la da.</param>
/// <param name="Fuente">De qué renglón de qué tabla salieron, para la memoria.</param>
public sealed record FactoresDeComportamiento(double Q, double GammaSV, double GammaOI, string Fuente);

/// <summary>Las tablas 4.3.1 y 4.3.3 de la NTC-Sismo 2023.</summary>
public static class FactoresSismicos
{
    /// <summary>
    /// Q, γSV y γOI de un sistema de concreto con su grado de ductilidad (tabla 4.3.1). Null si esa
    /// combinación no existe en la tabla (por ejemplo, columnas en voladizo de ductilidad alta).
    /// </summary>
    public static FactoresDeComportamiento? Concreto(SistemaDeConcreto sistema, Ductilidad d)
    {
        // (Q, γSV, γOI) por ductilidad: alta, media, baja. NaN = no existe en la tabla.
        (double, double, double)[] fila = sistema switch
        {
            SistemaDeConcreto.Marcos => new[] { (4.0, 0.030, 0.0075), (3.0, 0.020, 0.0075), (2.0, 0.015, 0.0075) },
            SistemaDeConcreto.MarcosPrefabricados => new[] { (4.0, 0.030, 0.0075), (3.0, 0.020, 0.0075), (2.0, 0.015, 0.0075) },
            SistemaDeConcreto.DualMarcosYMuros => new[] { (4.0, 0.020, 0.0050), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.Muros => new[] { (4.0, 0.020, 0.0050), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.MurosPrefabricados => new[] { (double.NaN, 0, 0), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.DualMurosAcoplados => new[] { (4.0, 0.020, 0.0050), (double.NaN, 0, 0), (double.NaN, 0, 0) },
            SistemaDeConcreto.DualContraventeos => new[] { (double.NaN, 0, 0), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.MarcosConMurosDiafragma => new[] { (4.0, 0.020, 0.0050), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.ColumnasEnVoladizo => new[] { (double.NaN, 0, 0), (double.NaN, 0, 0), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.DualConLosasPlanas => new[] { (double.NaN, 0, 0), (3.0, 0.015, 0.0050), (2.0, 0.010, 0.0050) },
            SistemaDeConcreto.LosasPlanas => new[] { (double.NaN, 0, 0), (double.NaN, 0, 0), (1.0, 0.005, 0.0020) },
            _ => throw new ArgumentOutOfRangeException(nameof(sistema))
        };

        var (q, sv, oi) = fila[d switch { Ductilidad.Alta => 0, Ductilidad.Media => 1, _ => 2 }];

        return double.IsNaN(q)
            ? null
            : new FactoresDeComportamiento(q, sv, oi, $"NTC-Sismo 2023, tabla 4.3.1, {Renglon(sistema)}, {GradoDeDuctilidad.Nombre(d)}");
    }

    /// <summary>
    /// Q, γSV y γOI de un sistema de mampostería (tabla 4.3.3). La tabla vale hasta 6 niveles; con
    /// más, Q baja 0.5 (nunca de 1) y γSV baja 0.004 (nunca de 0.002), como dice su nota 1.
    /// </summary>
    public static FactoresDeComportamiento Mamposteria(SistemaDeMamposteria sistema, int niveles = 1)
    {
        var (q, sv, oi, renglon) = sistema switch
        {
            SistemaDeMamposteria.ConfinadaMacizaConRefuerzoHorizontal => (2.0, 0.010, 0.0015, "confinada de piezas macizas con refuerzo horizontal"),
            SistemaDeMamposteria.ConfinadaMaciza => (2.0, 0.005, 0.0015, "confinada de piezas macizas"),
            SistemaDeMamposteria.ConfinadaHuecaConRefuerzoHorizontal => (2.0, 0.008, 0.0015, "confinada de piezas huecas con refuerzo horizontal"),
            SistemaDeMamposteria.ConfinadaHueca => (1.5, 0.004, 0.0015, "confinada de piezas huecas"),
            SistemaDeMamposteria.HuecaReforzadaInteriormente => (1.5, 0.006, 0.0, "piezas huecas reforzadas interiormente"),
            SistemaDeMamposteria.NoConfinadaNiReforzada => (1.0, 0.0015, 0.0, "no confinada ni reforzada (solo estructuras existentes)"),
            _ => (1.0, 0.0015, 0.0, "piedras naturales")
        };

        var fuente = $"NTC-Sismo 2023, tabla 4.3.3, muros de carga de mampostería {renglon}";

        if (niveles > 6)
        {
            q = Math.Max(1.0, q - 0.5);
            sv = Math.Max(0.002, sv - 0.004);
            fuente += $"; con {niveles} niveles, Q y γSV reducidos según la nota 1";
        }

        return new FactoresDeComportamiento(q, sv, oi, fuente);
    }

    private static string Renglon(SistemaDeConcreto s) => s switch
    {
        SistemaDeConcreto.Marcos => "i) marcos",
        SistemaDeConcreto.MarcosPrefabricados => "ii) marcos de elementos prefabricados",
        SistemaDeConcreto.DualMarcosYMuros => "iii) dual de marcos y muros",
        SistemaDeConcreto.Muros => "iv) muros de concreto",
        SistemaDeConcreto.MurosPrefabricados => "v) muros de concreto prefabricado",
        SistemaDeConcreto.DualMurosAcoplados => "vi) dual con muros acoplados",
        SistemaDeConcreto.DualContraventeos => "vii) dual con contraventeos metálicos",
        SistemaDeConcreto.MarcosConMurosDiafragma => "viii) marcos con muros diafragma",
        SistemaDeConcreto.ColumnasEnVoladizo => "ix) columnas en voladizo",
        SistemaDeConcreto.DualConLosasPlanas => "xii) dual con losas planas",
        _ => "xiii) columnas con losas planas"
    };
}

/// <summary>El factor de sobre-resistencia R de la NTC-Sismo 2023 (3.3).</summary>
public static class SobreResistencia
{
    /// <summary>
    /// R0, el factor básico (3.3): 2.0 para mampostería y para sistemas de concreto, acero o compuestos
    /// con Q de 3 o más; 1.75 para madera y para los de Q menor que 3.
    /// </summary>
    public static double R0(double q, bool mamposteria = false) => mamposteria || q >= 3.0 ? 2.0 : 1.75;

    /// <summary>
    /// k1, la corrección por hiperestaticidad (3.3): 0.8 con menos de tres crujías resistentes en
    /// alguna dirección; 1.0 con tres o más (y en mampostería); 1.25 en sistemas duales con tres o más.
    /// </summary>
    public static double K1(bool tresOMasCrujias, bool dual = false, bool mamposteria = false) =>
        mamposteria ? 1.0 : !tresOMasCrujias ? 0.8 : dual ? 1.25 : 1.0;

    /// <summary>k2 = 0.5[1 − (T/Ta)^½] ≥ 0, el incremento para estructuras pequeñas y rígidas (ec. 3.3.1b).</summary>
    /// <param name="t">Periodo fundamental de la estructura en la dirección de interés, s.</param>
    /// <param name="ta">El periodo Ta del espectro de diseño del sitio, s.</param>
    public static double K2(double t, double ta) =>
        ta <= 0 ? 0.0 : Math.Max(0.0, 0.5 * (1.0 - Math.Sqrt(Math.Max(0.0, t) / ta)));

    /// <summary>R = k1·R0 + k2 (ec. 3.3.1a).</summary>
    public static double R(double r0, double k1, double t, double ta) => (k1 * r0) + K2(t, ta);
}

/// <summary>La revisión de los desplazamientos con la NTC-Sismo 2023 (1.7 y capítulo 4).</summary>
public static class Distorsiones
{
    /// <summary>
    /// El desplazamiento que tendrá la estructura: el del análisis con el espectro reducido
    /// multiplicado por Q·R' (1.7, nivel de desempeño de Seguridad de Vida).
    /// </summary>
    /// <remarks>
    /// <para>
    /// El desplazamiento del análisis debe incluir el factor de carga de la combinación (1.7 y
    /// NTC-Criterios 3.4): la Seguridad de Vida es un estado límite de falla.
    /// </para>
    /// <para>
    /// Es el que sustituye al «0.75R» o «0.85R» de la E.030 del programa original: los muros de
    /// concreto lo usan para decidir si necesitan elementos de borde.
    /// </para>
    /// </remarks>
    public static double Inelastico(double desplazamientoReducido, double q, double rPrima) =>
        desplazamientoReducido * q * rPrima;

    /// <summary>
    /// La revisión de Seguridad de Vida de un entrepiso: la distorsión del análisis reducido por
    /// Q·R' no debe pasar de γSV.
    /// </summary>
    /// <param name="desplazamientoRelativoReducido">
    /// Δ entre los dos niveles del entrepiso, con el espectro reducido y con el factor de carga de la
    /// combinación (1.7), cm.
    /// </param>
    /// <param name="alturaCm">Altura del entrepiso, cm.</param>
    public static Revision SeguridadDeVida(
        double desplazamientoRelativoReducido, double alturaCm, double q, double rPrima, double gammaSV) =>
        Revision.Maximo(
            "Distorsión de entrepiso (Seguridad de Vida)", "NTC-Sismo 2023, 1.7 y tabla 4.3",
            Inelastico(desplazamientoRelativoReducido, q, rPrima) / alturaCm, gammaSV, "",
            $"Δ·Q·R'/h con Q = {q:0.##} y R' = {rPrima:0.##}");
}
