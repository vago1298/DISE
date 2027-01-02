using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  LOS MATERIALES DE LA MAMPOSTERÍA (NTC-Mampostería 2023, capítulo 2, y 12.2 para estructuras Tipo II)
//
//  Qué hay aquí:
//    - las piezas (tabique, bloque; de arcilla o de concreto) con su clasificación en macizas o huecas por
//      el área neta (tabla 2.1.1.2), su f'p mínimo (tabla 2.1.2.4) y su peso volumétrico mínimo (tabla 2.1.1.4);
//    - la mampostería (pieza + mortero) con sus resistencias de diseño f'm y v'm y sus módulos Em y Gm;
//    - los factores de resistencia FR del capítulo 4 (4.1.6).
//
//  DE DÓNDE SALEN f'm Y v'm. La NTC 2023 cambió esto respecto de la de 2004: ya no hay f*m ni v*m, y en
//  estructuras Tipo I v'm sale SOLO del ensaye de muretes (2.8.2.4): la norma no da valores indicativos.
//  f'm sale del ensaye de pilas (2.8.1.3) o de las tablas 2.8.1.4.1 (piezas de concreto) y 2.8.1.4.2
//  (piezas de arcilla) a partir del f'p de las piezas. Los únicos valores «sin ensayes» de la norma son
//  los de las estructuras Tipo II (tablas 12.2.3.1.2 y 12.2.3.2.2): f'm de 15 o 20 y v'm de 2 kg/cm².
//  Por eso no hay aquí un «v'm por omisión» para Tipo I: inventarlo sería poner un número que la norma
//  ya no da (el 3.5 kg/cm² del tabique de barro recocido era de las NTC 2004).
//
//  Escrito desde cero con la NTC-Mampostería 2023: el programa original (E.070) no tiene tablas de f'm.
// ============================================================================

/// <summary>El material de la pieza: cambia la tabla de f'm (2.8.1.4.1 o 2.8.1.4.2) y el módulo Em (2.8.5.4).</summary>
public enum MaterialDeLaPieza
{
    /// <summary>Tabique o bloque de arcilla (barro recocido, extruido o prensado).</summary>
    Arcilla,

    /// <summary>Tabicón o bloque de concreto.</summary>
    Concreto
}

/// <summary>La forma de la pieza, como la nombran las tablas 2.1.1.4 y 2.1.2.4.</summary>
public enum FormaDeLaPieza
{
    /// <summary>Tabique (pieza pequeña; el macizo de concreto es el tabicón).</summary>
    Tabique,

    /// <summary>Bloque (pieza grande, por lo general hueca).</summary>
    Bloque
}

/// <summary>La clasificación de la tabla 2.1.1.2 por el cociente de área neta entre área bruta, fan.</summary>
public enum ClaseDeLaPieza
{
    /// <summary>fan ≥ 0.75.</summary>
    Maciza,

    /// <summary>0.5 ≤ fan &lt; 0.75.</summary>
    Hueca
}

/// <summary>Cómo se fabrica la pieza: fija el coeficiente de variación mínimo de f'p (2.1.2.3).</summary>
public enum FabricacionDeLaPieza
{
    /// <summary>Producción artesanal: cp ≥ 0.35.</summary>
    Artesanal,

    /// <summary>Planta mecanizada con sistema de control de calidad (NMX-C-404): cp ≥ 0.20.</summary>
    MecanizadaConControlDeCalidad,

    /// <summary>Fabricación mecanizada sin sistema de control de calidad: cp ≥ 0.30.</summary>
    MecanizadaSinControlDeCalidad
}

/// <summary>Los morteros de la tabla 2.5.3.1.</summary>
public enum TipoDeMortero
{
    /// <summary>f'j ≥ 125 kg/cm².</summary>
    I,

    /// <summary>75 ≤ f'j &lt; 125 kg/cm².</summary>
    II
}

/// <summary>La clasificación de la estructura de 1.6: la Tipo II admite los valores y métodos simplificados del capítulo 12.</summary>
public enum TipoDeEstructura
{
    /// <summary>Las que no cumplen 1.6.1 (y todas las del grupo A): capítulos 1 a 11.</summary>
    TipoI,

    /// <summary>Hasta 250 m² y dos niveles, sin muros sobre vigas ni muros diafragma (1.6.1): capítulo 12.</summary>
    TipoII
}

/// <summary>De dónde salió una resistencia de diseño de la mampostería, para decirlo en la memoria.</summary>
public enum OrigenDeLaResistencia
{
    /// <summary>Ensaye de pilas (f'm, 2.8.1.3) o de muretes (v'm, 2.8.2.4).</summary>
    Ensaye,

    /// <summary>Tablas 2.8.1.4.1 o 2.8.1.4.2 a partir del f'p de las piezas.</summary>
    TablaDeLaPieza,

    /// <summary>Tablas 12.2.3.1.2 y 12.2.3.2.2, solo para estructuras Tipo II.</summary>
    ValorDeEstructuraTipoII
}

/// <summary>Una pieza de mampostería con su resistencia especificada de diseño a compresión, f'p.</summary>
/// <param name="FactorDeAreaNeta">fan = An/Ab en la sección más desfavorable (tabla 2.1.1.2).</param>
/// <param name="Fp">f'p, resistencia especificada de diseño a compresión sobre área bruta, kg/cm² (2.1.2).</param>
/// <param name="Multiperforada">Con más de siete perforaciones iguales y repartidas (nota [1] de la tabla 2.1.1.2).</param>
public sealed record PiezaDeMamposteria(
    MaterialDeLaPieza Material, FormaDeLaPieza Forma, double FactorDeAreaNeta, FabricacionDeLaPieza Fabricacion,
    double Fp, bool Multiperforada = false)
{
    /// <summary>
    /// Maciza con fan ≥ 0.75, hueca con fan ≥ 0.5 (tabla 2.1.1.2); null si no llega a 0.5, que la norma no
    /// admite como pieza estructural.
    /// </summary>
    /// <remarks>Los espesores mínimos de las paredes de la misma tabla dependen de la geometría de la pieza y no se revisan aquí.</remarks>
    public ClaseDeLaPieza? Clase =>
        FactorDeAreaNeta >= 0.75 - 1e-9 ? ClaseDeLaPieza.Maciza
        : FactorDeAreaNeta >= 0.5 - 1e-9 ? ClaseDeLaPieza.Hueca
        : null;

    /// <summary>¿Es hueca? Las que no llegan a 0.5 de área neta también cuentan como huecas para no sobrestimarlas.</summary>
    public bool EsHueca => Clase != ClaseDeLaPieza.Maciza;

    /// <summary>
    /// El f'p mínimo de la tabla 2.1.2.4, kg/cm²: 60 para el tabique macizo de arcilla artesanal y para
    /// tabiques y bloques huecos; 100 para tabiques y bloques macizos o multiperforados.
    /// </summary>
    public double FpMinimo =>
        EsHueca ? 60.0
        : Material == MaterialDeLaPieza.Arcilla && Forma == FormaDeLaPieza.Tabique
          && Fabricacion == FabricacionDeLaPieza.Artesanal && !Multiperforada ? 60.0
        : 100.0;

    /// <summary>
    /// El peso volumétrico neto mínimo en estado seco de la tabla 2.1.1.4, kg/m³; null si la tabla no
    /// nombra la pieza (por ejemplo, un tabique macizo de arcilla extruida).
    /// </summary>
    public double? PesoVolumetricoMinimo => (Material, Forma) switch
    {
        (MaterialDeLaPieza.Arcilla, FormaDeLaPieza.Tabique) when Fabricacion == FabricacionDeLaPieza.Artesanal && !EsHueca => 1300.0,
        (MaterialDeLaPieza.Arcilla, FormaDeLaPieza.Tabique) when EsHueca || Multiperforada => 1700.0,
        (MaterialDeLaPieza.Concreto, FormaDeLaPieza.Bloque) => 1700.0,
        (MaterialDeLaPieza.Concreto, FormaDeLaPieza.Tabique) when !EsHueca => 1500.0,
        _ => null
    };

    /// <summary>
    /// El coeficiente de variación mínimo de f'p cuando no se tienen los 30 ensayes de 2.1.2.2 (2.1.2.3):
    /// 0.20 con planta mecanizada y control de calidad, 0.30 sin control y 0.35 artesanal.
    /// </summary>
    public double CoeficienteDeVariacionMinimo => Fabricacion switch
    {
        FabricacionDeLaPieza.MecanizadaConControlDeCalidad => 0.20,
        FabricacionDeLaPieza.MecanizadaSinControlDeCalidad => 0.30,
        _ => 0.35
    };

    /// <summary>
    /// f'p = fp/(1 + 2.5cp) (ec. 2.1.2.2), con fp la media de los ensayes sobre área bruta. cp no se toma
    /// menor que 0.10 con los 30 ensayes de tres lotes (2.1.2.2), ni que <see cref="CoeficienteDeVariacionMinimo"/>
    /// con menos (2.1.2.3).
    /// </summary>
    public static double ResistenciaDeDiseno(double resistenciaMedia, double cp, double cpMinimo = 0.10) =>
        resistenciaMedia / (1.0 + (2.5 * Math.Max(cp, Math.Max(cpMinimo, 0.10))));

    /// <summary>Tabique macizo de arcilla artesanal: el tabique rojo recocido.</summary>
    public static PiezaDeMamposteria TabiqueDeArcillaArtesanal(double fp) =>
        new(MaterialDeLaPieza.Arcilla, FormaDeLaPieza.Tabique, 1.0, FabricacionDeLaPieza.Artesanal, fp);

    /// <summary>Tabique de arcilla extruido o prensado (multiperforado o hueco, según su fan).</summary>
    public static PiezaDeMamposteria TabiqueDeArcillaExtruido(double fp, double factorDeAreaNeta, bool multiperforado = true) =>
        new(MaterialDeLaPieza.Arcilla, FormaDeLaPieza.Tabique, factorDeAreaNeta, FabricacionDeLaPieza.MecanizadaConControlDeCalidad, fp, multiperforado);

    /// <summary>Bloque de concreto (por lo general hueco, fan entre 0.5 y 0.75).</summary>
    public static PiezaDeMamposteria BloqueDeConcreto(double fp, double factorDeAreaNeta) =>
        new(MaterialDeLaPieza.Concreto, FormaDeLaPieza.Bloque, factorDeAreaNeta, FabricacionDeLaPieza.MecanizadaConControlDeCalidad, fp);

    /// <summary>Tabique macizo de concreto (tabicón).</summary>
    public static PiezaDeMamposteria TabiconDeConcreto(double fp) =>
        new(MaterialDeLaPieza.Concreto, FormaDeLaPieza.Tabique, 1.0, FabricacionDeLaPieza.MecanizadaConControlDeCalidad, fp);

    /// <summary>Las revisiones de la pieza: área neta (tabla 2.1.1.2) y f'p mínimo (tabla 2.1.2.4).</summary>
    public IReadOnlyList<Revision> Revisar() => new[]
    {
        Revision.Minimo("Área neta de la pieza, fan = An/Ab", "NTC-Mampostería 2023, tabla 2.1.1.2", FactorDeAreaNeta, 0.5, "",
            "maciza con fan ≥ 0.75, hueca con fan ≥ 0.5; con menos no se permite"),
        Revision.Minimo("Resistencia de diseño de la pieza, f'p", "NTC-Mampostería 2023, tabla 2.1.2.4", Fp, FpMinimo, "kg/cm²")
    };
}

/// <summary>
/// La mampostería: la pieza con su mortero y las resistencias de diseño que se usan en el capítulo 6.
/// </summary>
/// <param name="Fm">f'm, resistencia de diseño a compresión sobre área bruta, kg/cm² (2.8.1).</param>
/// <param name="Vm">v'm, resistencia de diseño a compresión diagonal sobre área bruta, kg/cm² (2.8.2).</param>
public sealed record MaterialDeMamposteria(PiezaDeMamposteria Pieza, TipoDeMortero Mortero, double Fm, double Vm)
{
    /// <summary>De dónde salió f'm: ensaye de pilas (por omisión), tabla de la pieza o valor de Tipo II.</summary>
    public OrigenDeLaResistencia OrigenDeFm { get; init; } = OrigenDeLaResistencia.Ensaye;

    /// <summary>De dónde salió v'm: ensaye de muretes (por omisión) o valor de Tipo II.</summary>
    public OrigenDeLaResistencia OrigenDeVm { get; init; } = OrigenDeLaResistencia.Ensaye;

    /// <summary>
    /// Em para cargas de corta duración, kg/cm²: 800f'm con piezas de concreto (ec. 2.8.5.4.a) y 600f'm con
    /// arcilla y las demás (ec. 2.8.5.4.c). Es el del análisis por sismo o viento (comentario a 2.8.5).
    /// </summary>
    /// <remarks>Si hay ensaye de pilas o valores garantizados por el fabricante, esos van primero (2.8.5.1).</remarks>
    public double Em => (Pieza.Material == MaterialDeLaPieza.Concreto ? 800.0 : 600.0) * Fm;

    /// <summary>Em para cargas sostenidas: 350f'm para cualquier pieza (ecs. 2.8.5.4.b y 2.8.5.4.d).</summary>
    public double EmSostenida => 350.0 * Fm;

    /// <summary>Gm = 0.2Em (ec. 2.8.6.4.1), obligatorio cuando Em salió de 2.8.5.4.</summary>
    public double Gm => 0.2 * Em;

    /// <summary>
    /// El factor que reduce el área de cortante en el programa de análisis, con ν = 0.25: Gm/(0.4Em) = 0.5
    /// (2.8.6.2). Para muros agrietados (3.1.1.2) la rigidez efectiva usa además 0.5Gm (3.1.1.2.3).
    /// </summary>
    public double FactorDeAreaDeCortante => Gm / (0.4 * Em);

    /// <summary>
    /// ηs, la eficiencia parcial del refuerzo horizontal en juntas (ec. 6.5.3.4.1.g): 0.75 con f'm ≥ 90,
    /// 0.55 con f'm ≤ 60 kg/cm², e interpolada entre los dos. Con malla de alambre soldado es 0.5 (6.5.4.3.3).
    /// </summary>
    public double EtaS => Fm >= 90.0 ? 0.75 : Fm <= 60.0 ? 0.55 : 0.55 + (0.20 * (Fm - 60.0) / 30.0);

    /// <summary>
    /// La cuantía resistente que de verdad cuenta para la resistencia a cortante: 0.1f'm·fan (ec.
    /// 6.5.3.4.1.c), kg/cm².
    /// </summary>
    public double CuantiaResistenteLimite => 0.1 * Fm * Pieza.FactorDeAreaNeta;

    /// <summary>El esfuerzo de contacto máximo bajo una carga concentrada: 0.6f'm (2.8.3.1), kg/cm².</summary>
    public double EsfuerzoDeAplastamiento => 0.6 * Fm;

    /// <summary>
    /// f'm de las tablas 2.8.1.4.1 (concreto) y 2.8.1.4.2 (arcilla), interpolada para un mismo mortero;
    /// null si la tabla no aplica a la pieza (2.8.1.4.1) o el f'p queda por debajo de la tabla.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La tabla de concreto vale para bloques con f'p ≥ 60 y tabiques y tabicones con f'p ≥ 100 (2.8.1.4.1),
    /// y sus renglones de 60 y 75 son solo para piezas huecas (nota [2]): una pieza de concreto que no es
    /// hueca empieza en 100.
    /// </para>
    /// <para>
    /// Para usarlas, además, las piezas cumplen 2.1 y el mortero 2.5, la pieza tiene altura/espesor ≥ 0.5, las
    /// juntas miden de 10 a 12 mm (mecanizadas) o de 10 a 15 mm (artesanales) y f'p salió de ensayes (2.8.1.4.3).
    /// Eso no se puede comprobar desde aquí: lo declara quien elige este camino.
    /// </para>
    /// </remarks>
    public static double? FmPorTabla(PiezaDeMamposteria pieza, TipoDeMortero mortero)
    {
        var fp = pieza.Fp;

        if (pieza.Material == MaterialDeLaPieza.Concreto)
        {
            var minimo = pieza.EsHueca ? 60.0 : 100.0;

            if (fp < minimo - 1e-9)
            {
                return null;
            }

            double[] x = { 60.0, 75.0, 100.0, 150.0, 200.0 };
            double[] y = mortero == TipoDeMortero.I ? new[] { 25.0, 40.0, 50.0, 75.0, 100.0 } : new[] { 20.0, 35.0, 45.0, 60.0, 90.0 };
            return Interpolar(x, y, fp);
        }

        if (fp < 60.0 - 1e-9)
        {
            return null;
        }

        double[] xa = { 60.0, 75.0, 100.0, 150.0, 200.0, 300.0 };
        double[] ya = mortero == TipoDeMortero.I ? new[] { 20.0, 30.0, 40.0, 60.0, 80.0, 120.0 } : new[] { 20.0, 30.0, 40.0, 60.0, 70.0, 90.0 };
        return Interpolar(xa, ya, fp);
    }

    /// <summary>
    /// f'm de la tabla 12.2.3.1.2, solo para estructuras Tipo II: 15 kg/cm² para el tabique macizo de arcilla
    /// artesanal, el bloque de concreto y el tabicón; 20 para el tabique de arcilla extruido. Null si la tabla
    /// no nombra la pieza.
    /// </summary>
    public static double? FmTipoII(PiezaDeMamposteria pieza) => (pieza.Material, pieza.Forma) switch
    {
        (MaterialDeLaPieza.Arcilla, FormaDeLaPieza.Tabique) => pieza.Fabricacion == FabricacionDeLaPieza.Artesanal ? 15.0 : 20.0,
        (MaterialDeLaPieza.Concreto, _) => 15.0,
        _ => null
    };

    /// <summary>v'm de la tabla 12.2.3.2.2, solo para estructuras Tipo II: 2 kg/cm² para las cuatro piezas que nombra.</summary>
    public static double? VmTipoII(PiezaDeMamposteria pieza) => FmTipoII(pieza) is null ? null : 2.0;

    /// <summary>
    /// La mampostería de una estructura Tipo I con f'm de la tabla de la pieza y v'm del ensaye de muretes.
    /// Null si la tabla de f'm no aplica a esa pieza (entonces f'm sale del ensaye de pilas).
    /// </summary>
    public static MaterialDeMamposteria? ConTablaDeLaPieza(PiezaDeMamposteria pieza, TipoDeMortero mortero, double vmDeMuretes) =>
        FmPorTabla(pieza, mortero) is { } fm
            ? new MaterialDeMamposteria(pieza, mortero, fm, vmDeMuretes) { OrigenDeFm = OrigenDeLaResistencia.TablaDeLaPieza }
            : null;

    /// <summary>
    /// La mampostería de una estructura Tipo II con los valores de las tablas 12.2.3.1.2 y 12.2.3.2.2. Null
    /// si la pieza no está en esas tablas.
    /// </summary>
    public static MaterialDeMamposteria? TipoII(PiezaDeMamposteria pieza, TipoDeMortero mortero) =>
        FmTipoII(pieza) is { } fm && VmTipoII(pieza) is { } vm
            ? new MaterialDeMamposteria(pieza, mortero, fm, vm)
            {
                OrigenDeFm = OrigenDeLaResistencia.ValorDeEstructuraTipoII,
                OrigenDeVm = OrigenDeLaResistencia.ValorDeEstructuraTipoII
            }
            : null;

    /// <summary>
    /// f'm = fm/(1 + 2.5cm) de nueve pilas o más (ec. 2.8.1.3.7), con fm la media ya corregida por
    /// <see cref="FactorCorrectivoDePila"/> y cm no menor que 0.15.
    /// </summary>
    public static double FmDePilas(double mediaCorregida, double cm) => mediaCorregida / (1.0 + (2.5 * Math.Max(cm, 0.15)));

    /// <summary>
    /// El factor correctivo de la resistencia de una pila por su relación altura a espesor (tabla
    /// 2.8.1.3.6): 0.75, 0.90, 1.00, 1.05 y 1.06 para 2, 3, 4, 5 y 6, interpolado entre ellos. Fuera de 2 a 6
    /// la pila no cumple 2.8.1.3.2 y se devuelve el del extremo.
    /// </summary>
    public static double FactorCorrectivoDePila(double alturaEntreEspesor) =>
        Interpolar(new[] { 2.0, 3.0, 4.0, 5.0, 6.0 }, new[] { 0.75, 0.90, 1.00, 1.05, 1.06 }, alturaEntreEspesor);

    /// <summary>v'm = vm/(1 + 2.5cv) de nueve muretes o más (ec. 2.8.2.4.6), con cv no menor que 0.20.</summary>
    public static double VmDeMuretes(double media, double cv) => media / (1.0 + (2.5 * Math.Max(cv, 0.20)));

    /// <summary>f'j = fj/(1 + 2.5cj) del mortero o concreto de relleno (ec. 2.5.2.7), con cj no menor que 0.2.</summary>
    public static double ResistenciaDelMortero(double media, double cj) => media / (1.0 + (2.5 * Math.Max(cj, 0.20)));

    /// <summary>El tipo de mortero por su f'j (tabla 2.5.3.1); null si no llega a 75 kg/cm², que no se admite (2.5.4.1.a).</summary>
    public static TipoDeMortero? ClasificarMortero(double fj) =>
        fj >= 125.0 - 1e-9 ? TipoDeMortero.I : fj >= 75.0 - 1e-9 ? TipoDeMortero.II : null;

    /// <summary>
    /// El aplastamiento bajo una carga concentrada que se apoya directo en la mampostería (2.8.3.1): el
    /// esfuerzo de contacto no pasa de 0.6f'm.
    /// </summary>
    /// <param name="carga">La carga de diseño, kg.</param>
    /// <param name="areaDeContacto">El área de apoyo, cm².</param>
    public Revision Aplastamiento(double carga, double areaDeContacto) =>
        Revision.Resistencia("Esfuerzo de contacto bajo carga concentrada", "NTC-Mampostería 2023, 2.8.3.1",
            areaDeContacto > 0 ? carga / areaDeContacto : double.PositiveInfinity, EsfuerzoDeAplastamiento, "kg/cm²", "límite 0.6f'm");

    /// <summary>
    /// Las revisiones del material: las de la pieza y, en estructuras Tipo I, que v'm venga de ensaye (2.8.2.1).
    /// </summary>
    public IReadOnlyList<Revision> Revisar(TipoDeEstructura estructura = TipoDeEstructura.TipoI)
    {
        var r = new List<Revision>(Pieza.Revisar());

        if (estructura == TipoDeEstructura.TipoI)
        {
            r.Add(Revision.Minimo("v'm de ensaye de muretes (Tipo I)", "NTC-Mampostería 2023, 2.8.2.1",
                OrigenDeVm == OrigenDeLaResistencia.Ensaye ? 1.0 : 0.0, 1.0, "",
                "en estructuras Tipo I la norma no da valores de v'm: hay que ensayar muretes (2.8.2.4)"));
        }

        return r;
    }

    /// <summary>Como se describe en la memoria: «f'm = 20 kg/cm² (tabla 2.8.1.4.2), v'm = 3.5 kg/cm² (muretes)».</summary>
    public string Descripcion => Invariant(
        $"f'm = {Fm:0.##} kg/cm² ({Fuente(OrigenDeFm, true)}), v'm = {Vm:0.##} kg/cm² ({Fuente(OrigenDeVm, false)}), Em = {Em:0} kg/cm², Gm = {Gm:0} kg/cm²");

    private string Fuente(OrigenDeLaResistencia o, bool compresion) => o switch
    {
        OrigenDeLaResistencia.Ensaye => compresion ? "pilas, 2.8.1.3" : "muretes, 2.8.2.4",
        OrigenDeLaResistencia.TablaDeLaPieza => Pieza.Material == MaterialDeLaPieza.Concreto ? "tabla 2.8.1.4.1" : "tabla 2.8.1.4.2",
        _ => compresion ? "tabla 12.2.3.1.2" : "tabla 12.2.3.2.2"
    };

    /// <summary>Interpolación lineal en una tabla creciente; fuera de ella, el valor del extremo.</summary>
    internal static double Interpolar(double[] x, double[] y, double valor)
    {
        if (valor <= x[0])
        {
            return y[0];
        }

        for (var i = 1; i < x.Length; i++)
        {
            if (valor <= x[i])
            {
                return y[i - 1] + ((y[i] - y[i - 1]) * (valor - x[i - 1]) / (x[i] - x[i - 1]));
            }
        }

        return y[^1];
    }
}

/// <summary>
/// Los factores de resistencia de los muros de mampostería (NTC-Mampostería 2023, 4.1.6). Valen para las
/// modalidades cuyo comportamiento experimental cumple el apéndice A (4.1.6.1): la confinada y la reforzada
/// interiormente.
/// </summary>
/// <remarks>
/// No son los de la NTC-Concreto: el muro de mampostería es menos dúctil y la norma lo castiga con 0.6 a
/// compresión (contra 0.65 del concreto con estribos) y 0.8 a flexión (contra 0.9).
/// </remarks>
public static class FactoresDeMamposteria
{
    /// <summary>Muros confinados sujetos a compresión axial (4.1.6.2).</summary>
    public const double Compresion = 0.6;

    /// <summary>Flexocompresión controlada por tensión (tabla 4.1.6.3.1, c), y en el método optativo con Pu ≤ PR/3 (4.1.6.3.1.b).</summary>
    public const double FlexionControladaPorTension = 0.8;

    /// <summary>Flexocompresión controlada por compresión (tabla 4.1.6.3.1, a), y en el método optativo con Pu &gt; PR/3.</summary>
    public const double FlexionControladaPorCompresion = 0.6;

    /// <summary>Muros sujetos a fuerza cortante (4.1.6.4).</summary>
    public const double Cortante = 0.7;

    /// <summary>
    /// FR del método general de flexocompresión según la deformación unitaria neta de tensión (tabla
    /// 4.1.6.3.1): 0.6 con εt ≤ εty, 0.8 con εt ≥ εty + 0.003 y 0.6 + 0.2(εt − εty)/0.003 entre los dos.
    /// </summary>
    /// <param name="transicionComoCompresion">
    /// Usar 0.6 en toda la zona de transición, que la nota [1] de la tabla acepta.
    /// </param>
    public static double MetodoGeneral(double et, double ety, bool transicionComoCompresion = false)
    {
        if (et <= ety)
        {
            return FlexionControladaPorCompresion;
        }

        if (et >= ety + 0.003)
        {
            return FlexionControladaPorTension;
        }

        return transicionComoCompresion
            ? FlexionControladaPorCompresion
            : FlexionControladaPorCompresion + (0.2 * (et - ety) / 0.003);
    }

    /// <summary>FR del método optativo (4.1.6.3.1.b): 0.8 si Pu ≤ PR/3 y 0.6 si no. Solo afecta a MR.</summary>
    public static double MetodoOptativo(double pu, double pr) =>
        pu <= (pr / 3.0) + 1e-9 ? FlexionControladaPorTension : FlexionControladaPorCompresion;
}
