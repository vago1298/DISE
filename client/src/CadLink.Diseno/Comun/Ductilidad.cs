namespace CadLink.Diseno;

/// <summary>
/// El grado de ductilidad con que se detalla la estructura de concreto (NTC-Concreto 2023, capítulos
/// 6, 7 y 8). Decide qué requisitos aplican a cada viga, columna, muro y conexión.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye al «sistema estructural» del programa original (pórticos, muros, dual I y II de la
/// E.060 peruana): en las NTC el detallado no depende del sistema sino del grado de ductilidad, y el
/// sistema con su ductilidad dan el factor de comportamiento sísmico Q de la NTC-Sismo (tabla
/// 4.3.1). Por ejemplo, un marco de ductilidad alta usa Q = 4 y se detalla con el capítulo 8.
/// </para>
/// <para>
/// La NTC-Sismo 4.2.c pide que el detallado de los elementos verticales corresponda al mayor Q de las
/// dos direcciones de análisis: ese es el grado que se elige aquí.
/// </para>
/// </remarks>
public enum Ductilidad
{
    /// <summary>Capítulo 6. Q = 2 en marcos (NTC-Sismo tabla 4.3.1).</summary>
    Baja,

    /// <summary>Capítulo 7, que remite al 6 y agrega requisitos. Q = 3 en marcos.</summary>
    Media,

    /// <summary>Capítulo 8: marcos y muros dúctiles. Q = 4 en marcos.</summary>
    Alta
}

/// <summary>Lo que se deriva del grado de ductilidad.</summary>
public static class GradoDeDuctilidad
{
    /// <summary>El capítulo de la NTC-Concreto 2023 que rige el detallado.</summary>
    public static int Capitulo(Ductilidad d) => d switch
    {
        Ductilidad.Baja => 6,
        Ductilidad.Media => 7,
        _ => 8
    };

    /// <summary>Como se dice en una memoria: «ductilidad alta (NTC-Concreto, capítulo 8)».</summary>
    public static string Nombre(Ductilidad d) => d switch
    {
        Ductilidad.Baja => "ductilidad baja (NTC-Concreto, capítulo 6)",
        Ductilidad.Media => "ductilidad media (NTC-Concreto, capítulo 7)",
        _ => "ductilidad alta (NTC-Concreto, capítulo 8)"
    };
}
