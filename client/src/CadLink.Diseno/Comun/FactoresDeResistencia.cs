namespace CadLink.Diseno;

/// <summary>
/// Los factores de resistencia, FR, de la NTC-Concreto 2023 (3.8.2): la resistencia de diseño es
/// la nominal multiplicada por FR.
/// </summary>
/// <remarks>
/// <para>
/// <b>El cambio grande respecto de las NTC anteriores</b> es la flexión y la flexocompresión: ya
/// no hay un FR fijo por tipo de elemento, sino uno que depende de la deformación unitaria neta de
/// tensión, εt, como en el ACI 318-19 (tabla 3.8.2.2). Una sección con εt grande (controlada por
/// tensión, dúctil) usa 0.90; una controlada por compresión usa 0.65 —0.75 con zunchos—, y entre
/// las dos se interpola.
/// </para>
/// <para>
/// El programa original usaba los φ de la E.060 peruana (0.90, 0.85, 0.70); ninguno se conservó.
/// </para>
/// </remarks>
public static class FactoresDeResistencia
{
    /// <summary>Flexión en una sección controlada por tensión (tabla 3.8.2.2, e y f).</summary>
    public const double ControladaPorTension = 0.90;

    /// <summary>Controlada por compresión, con refuerzo helicoidal (zunchos) según 14.7.4 (tabla 3.8.2.2.a).</summary>
    public const double CompresionConZunchos = 0.75;

    /// <summary>Controlada por compresión, con estribos (tabla 3.8.2.2.b).</summary>
    public const double CompresionConEstribos = 0.65;

    /// <summary>Fuerza cortante (tabla 3.8.2.1.b). Los capítulos 6, 7 y 8 piden revisiones adicionales.</summary>
    public const double Cortante = 0.75;

    /// <summary>Torsión (tabla 3.8.2.1.c).</summary>
    public const double Torsion = 0.75;

    /// <summary>
    /// Cortante en dos direcciones —punzonamiento de losas y zapatas— en estructuras sujetas a
    /// acciones permanentes, variables y sismo (tabla 3.8.2.1.d).
    /// </summary>
    public const double CortanteDosDireccionesConSismo = 0.65;

    /// <summary>Aplastamiento en el concreto (tabla 3.8.2.1.e).</summary>
    public const double Aplastamiento = 0.65;

    /// <summary>Ménsulas (tabla 3.8.2.1.g).</summary>
    public const double Mensulas = 0.75;

    /// <summary>Puntales, tensores, zonas nodales y áreas de apoyo del capítulo 10 (tabla 3.8.2.1.h).</summary>
    public const double PuntalesYTensores = 0.75;

    /// <summary>Concreto simple (tabla 3.8.2.1.j).</summary>
    public const double ConcretoSimple = 0.60;

    /// <summary>
    /// Cortante en marcos o muros de ductilidad alta (y muros prefabricados de media) cuando la
    /// resistencia nominal a cortante del miembro es menor que el cortante asociado a desarrollar su
    /// resistencia nominal a momento (3.8.2.8.1): el elemento fallaría por cortante antes de fluir.
    /// </summary>
    public const double CortanteSinCapacidadAFlexion = 0.60;

    /// <summary>Uniones viga–columna de marcos de ductilidad alta y vigas de acoplamiento con barras en diagonal (3.8.2.8.4).</summary>
    public const double NudosYAcoplamientoDuctilidadAlta = 0.85;

    /// <summary>
    /// FR para momento, carga axial o los dos juntos según la deformación unitaria neta de tensión
    /// del acero más alejado de la fibra comprimida (tabla 3.8.2.2).
    /// </summary>
    /// <param name="et">εt, positiva en tensión.</param>
    /// <param name="ety">εty del acero (ver <see cref="MaterialAcero.Ety"/>).</param>
    /// <param name="zunchos">Refuerzo helicoidal que cumple 14.7.4; si no, estribos.</param>
    public static double Flexocompresion(double et, double ety, bool zunchos = false)
    {
        var compresion = zunchos ? CompresionConZunchos : CompresionConEstribos;

        if (et <= ety)
        {
            return compresion;
        }

        if (et >= ety + 0.003)
        {
            return ControladaPorTension;
        }

        // Transición: 0.75 + 0.15(εt − εty)/0.003 con zunchos, 0.65 + 0.25(εt − εty)/0.003 sin ellos.
        return compresion + ((ControladaPorTension - compresion) * (et - ety) / 0.003);
    }

    /// <summary>Cómo se clasifica la sección por su εt (tabla 3.8.2.2), para decirlo en la memoria.</summary>
    public static string Clasificacion(double et, double ety) =>
        et <= ety ? "controlada por compresión"
        : et >= ety + 0.003 ? "controlada por tensión"
        : "en transición";
}
