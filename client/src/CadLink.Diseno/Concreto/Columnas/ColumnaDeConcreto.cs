using System.Globalization;

namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LOS DATOS DE UNA COLUMNA PARA REVISARLA O DISEÑARLA
//
//  La columna (su armado, su grado de ductilidad, su altura libre y dónde está) y las fuerzas de
//  diseño de cada combinación en sus dos extremos, ya factorizadas con la NTC-Criterios. Los
//  factores de carga no se aplican aquí: llegan como dato, igual que en las vigas.
//
//  Convención: kg y kg-cm; P positiva en compresión; Mx positivo comprime la cara +y, My la +x
//  (ver SeccionArmada). Vux es el cortante en la dirección x, que acompaña a My; Vuy, en y, va con
//  Mx. Para pasar de ETABS hay que acomodar los ejes locales a esta convención.
//
//  Escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las fuerzas de diseño de una combinación (ya factorizadas) en los extremos de la columna.</summary>
public sealed class CombinacionDeColumna
{
    /// <summary>Cómo se llama en la memoria: «1.1(CM + CV) + SX».</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>Carga axial de diseño, kg (compresión positiva). Es la misma en los dos extremos.</summary>
    public double Pu { get; init; }

    /// <summary>Mx en el extremo inferior, kg-cm.</summary>
    public double MuxInferior { get; init; }

    /// <summary>Mx en el extremo superior, kg-cm.</summary>
    public double MuxSuperior { get; init; }

    /// <summary>My en el extremo inferior, kg-cm.</summary>
    public double MuyInferior { get; init; }

    /// <summary>My en el extremo superior, kg-cm.</summary>
    public double MuySuperior { get; init; }

    /// <summary>La parte de <see cref="MuxInferior"/> de las cargas que desplazan lateralmente (Ms de 3.3.5.2.5), kg-cm.</summary>
    public double MuxInferiorLateral { get; init; }

    /// <summary>La parte lateral de <see cref="MuxSuperior"/>, kg-cm.</summary>
    public double MuxSuperiorLateral { get; init; }

    /// <summary>La parte lateral de <see cref="MuyInferior"/>, kg-cm.</summary>
    public double MuyInferiorLateral { get; init; }

    /// <summary>La parte lateral de <see cref="MuySuperior"/>, kg-cm.</summary>
    public double MuySuperiorLateral { get; init; }

    /// <summary>Cortante en la dirección x, kg (va con My).</summary>
    public double Vux { get; init; }

    /// <summary>Cortante en la dirección y, kg (va con Mx).</summary>
    public double Vuy { get; init; }

    /// <summary>La combinación incluye el sismo.</summary>
    public bool ConSismo { get; init; }

    /// <summary>
    /// βdns: la carga axial factorizada sostenida (muerta y viva sostenida) entre la total de la
    /// combinación, no más de 1 (3.3.5.2.4.2). 0.6 por omisión, el valor que el comentario de
    /// 3.3.5.2.4.1 acepta para simplificar.
    /// </summary>
    public double BetaDns { get; init; } = 0.6;

    /// <summary>Una combinación con las fuerzas en toneladas y t-m, como las da ETABS (ya en la convención de este módulo).</summary>
    public static CombinacionDeColumna EnToneladas(
        string nombre, double puTon, double muxInferiorTm, double muxSuperiorTm, double muyInferiorTm, double muySuperiorTm,
        double vuxTon, double vuyTon, bool conSismo) => new()
        {
            Nombre = nombre,
            Pu = UnidadesMks.TonAKg(puTon),
            MuxInferior = UnidadesMks.TonMetroAKgCm(muxInferiorTm),
            MuxSuperior = UnidadesMks.TonMetroAKgCm(muxSuperiorTm),
            MuyInferior = UnidadesMks.TonMetroAKgCm(muyInferiorTm),
            MuySuperior = UnidadesMks.TonMetroAKgCm(muySuperiorTm),
            Vux = UnidadesMks.TonAKg(vuxTon),
            Vuy = UnidadesMks.TonAKg(vuyTon),
            ConSismo = conSismo
        };

    /// <inheritdoc/>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Nombre}: Pu = {Pu:0} kg, Mx = {MuxInferior:0}/{MuxSuperior:0}, My = {MuyInferior:0}/{MuySuperior:0} kg-cm");
}

/// <summary>Con qué se revisa la flexión biaxial.</summary>
public enum CriterioBiaxial
{
    /// <summary>Las hipótesis generales de 3.6: la relación radial contra la superficie (5.4.1.1).</summary>
    General,

    /// <summary>La fórmula de Bresler de 5.4.1.2 (solo secciones rectangulares; las demás usan la general).</summary>
    Bresler
}

/// <summary>Una columna para revisar o diseñar (un record, para cambiarle el armado con <c>with</c>).</summary>
public sealed record ColumnaDeConcreto
{
    /// <summary>El armado longitudinal (con la sección y los materiales).</summary>
    public required ArmadoDeColumna Armado { get; init; }

    /// <summary>El grado de ductilidad (capítulos 6, 7 u 8).</summary>
    public Ductilidad Ductilidad { get; init; } = Ductilidad.Baja;

    /// <summary>La altura libre H, cm (definición de H en la notación: hasta la cara inferior de la viga más peraltada).</summary>
    public double AlturaLibre { get; init; }

    /// <summary>Columna de planta baja o del primer nivel sujeto a sismo: lo llega a H/2 (6.4.4.4.2.4.d, 7.4.4.2.2.d, 8.4.5.1.1).</summary>
    public bool PlantaBaja { get; init; }

    /// <summary>El grupo de la estructura (6.4.2.1.1: 25 cm de dimensión mínima en el Subgrupo B2, 30 en los demás).</summary>
    public GrupoDeEstructura Grupo { get; init; } = GrupoDeEstructura.B1;

    /// <summary>
    /// Ductilidad baja: la columna está en el tercio inferior de la estructura, donde se piden los
    /// extremos confinados de 6.4.4.4.2.4 a 6.4.4.4.2.8 (6.4.4.4.2.3).
    /// </summary>
    public bool TercioInferior { get; init; } = true;

    /// <summary>
    /// Ductilidad baja: la estructura es un sistema dual (tabla 4.3.1 de la NTC-Sismo); entonces solo
    /// se piden 6.4.4.4.2.1 y 6.4.4.4.2.2 (6.4.4.4.1.4.1).
    /// </summary>
    public bool SistemaDual { get; init; }

    /// <summary>
    /// La columna recibe reacciones de elementos rígidos discontinuos (muros) con una fuerza axial
    /// sísmica mayor que Ag·f'c/10: va confinada en toda su altura (6.4.4.4.2.8, 7.4.4.2.6, 8.4.5.6).
    /// </summary>
    public bool ApoyaElementosDiscontinuos { get; init; }

    /// <summary>Tamaño máximo del agregado, cm (14.2.3).</summary>
    public double TamanoAgregado { get; init; } = 2.0;

    /// <summary>Esbeltez para la flexión Mx (pandeo en el plano y–z); si no se da, restringida con k = 1.</summary>
    public DatosDeEsbeltez? EsbeltezEnX { get; init; }

    /// <summary>Esbeltez para la flexión My; si no se da, restringida con k = 1.</summary>
    public DatosDeEsbeltez? EsbeltezEnY { get; init; }

    /// <summary>Las combinaciones de diseño.</summary>
    public IReadOnlyList<CombinacionDeColumna> Combinaciones { get; init; } = Array.Empty<CombinacionDeColumna>();

    /// <summary>
    /// El cortante en x que dan las resistencias probables de las vigas que llegan a los nudos, kg:
    /// Ve no necesita pasar de él (8.4.6.1.1). Si no se da, no se limita.
    /// </summary>
    public double? CortanteMaximoPorVigasX { get; init; }

    /// <summary>Lo mismo para el cortante en y, kg.</summary>
    public double? CortanteMaximoPorVigasY { get; init; }

    /// <summary>
    /// Los traslapes se alternan: no más de la mitad de las barras en una sección y los de barras
    /// vecinas separados al menos Ld (tabla 6.4.4.3.2.2, clase A con esfuerzo ≤ 0.5fy).
    /// </summary>
    public bool TraslapesAlternados { get; init; }

    /// <summary>
    /// El nudo de arriba está confinado por vigas en sus cuatro caras (6.9.5.2.5 en baja y media;
    /// 8.5.5.3.a y b en alta): cambia el refuerzo transversal del nudo (6.9.7.1.1.1, 8.5.3.2).
    /// </summary>
    public bool NudoConfinadoPorVigas { get; init; }

    /// <summary>Con qué se revisa la flexión biaxial.</summary>
    public CriterioBiaxial Criterio { get; init; } = CriterioBiaxial.General;

    /// <summary>Cuántas inclinaciones del eje neutro tiene la superficie de interacción.</summary>
    public int Meridianos { get; init; } = 72;
}
