namespace CadLink.Diseno;

/// <summary>
/// Las unidades del diseño: kilogramo fuerza y centímetro, el sistema gravitacional (MKS) que las
/// NTC escriben entre paréntesis junto a cada ecuación.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué no el SI.</b> Las NTC 2023 dan cada ecuación en SI (N, mm, MPa) y, entre paréntesis,
/// en kg y cm (NTC-Concreto 1.2.2). Las constantes de las dos versiones no son la misma cuenta
/// convertida con todos sus decimales: 0.17√f'c en MPa se vuelve 0.5√f'c en kg/cm², y la norma
/// las redondea a su manera. Usar las de kg y cm, tal como vienen impresas, deja cada línea de
/// código comparable a simple vista con el inciso que cita, y es el sistema en que trabajan los
/// libros de Excel de las memorias, las tablas de secciones de CadLink y los planos.
/// </para>
/// <para>
/// Por dentro todo va en kg, cm, kg-cm y kg/cm². Las toneladas y los metros aparecen solo al
/// recibir fuerzas de ETABS o al escribir un resultado para el usuario, con estas conversiones.
/// </para>
/// </remarks>
public static class UnidadesMks
{
    /// <summary>Kilogramos fuerza en una tonelada fuerza.</summary>
    public const double KgPorTonelada = 1000.0;

    /// <summary>kg-cm en una t-m.</summary>
    public const double KgCmPorTonMetro = 100_000.0;

    /// <summary>kg/cm² en un MPa (1 MPa = 1 N/mm² = 10.1972 kg/cm²).</summary>
    public const double KgCm2PorMPa = 10.197162129779;

    public static double TonAKg(double t) => t * KgPorTonelada;

    public static double KgATon(double kg) => kg / KgPorTonelada;

    public static double TonMetroAKgCm(double tm) => tm * KgCmPorTonMetro;

    public static double KgCmATonMetro(double kgcm) => kgcm / KgCmPorTonMetro;

    public static double MetrosACm(double m) => m * 100.0;

    public static double CmAMetros(double cm) => cm / 100.0;
}
