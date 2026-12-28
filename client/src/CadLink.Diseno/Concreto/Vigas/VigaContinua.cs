namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  LOS DATOS Y EL RESULTADO DEL DETALLADOR DE VIGAS CONTINUAS
//
//  Entrada: los apoyos y los tramos de la viga, cada tramo con su claro libre, su sección y las
//  envolventes factorizadas de M, V y T en estaciones medidas desde su paño izquierdo; el
//  material, la ductilidad y los diámetros permitidos.
//
//  Salida: el armado propuesto en los términos en que lo guarda CadLink en su tabla de
//  secciones y en el cuadro de bastones:
//    - el lecho superior y el inferior de cada pieza: varillas de esquina (NEsqSup/DiamEsqSup,
//      NEsqInf/DiamEsqInf) y las intermedias (NIntSup/DiamIntSup, NIntInf/DiamIntInf);
//    - el refuerzo lateral por cara (NInter/DiamInter);
//    - los bastones (BastonSeccion): lecho («Superior»/«Inferior»), ubicación («Ambos
//      extremos», «Extremo izquierdo», «Extremo derecho», «Centro»), cantidad, diámetro y
//      longitud real en metros (DistanciaM). En un extremo es lo que mide del paño hacia dentro;
//      al centro, la longitud total centrada en la pieza (CadLink.Cad.Bastones.Tramos);
//    - los estribos: el número, la separación «So-S-So» y la longitud de la zona confinada.
//
//  Adaptado de motor/etabs/schemas.py (TramoContinuoDTO, NudoApoyoDTO) y de
//  motor/core/detallador_continuo.py (BarraDetallada) de STRUCTURAL DESIGN (© 2026 Luis Maldonado
//  de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Qué es cada apoyo de la viga.</summary>
public enum TipoDeApoyo
{
    /// <summary>Una columna: unión viga–columna (puede formarse ahí la articulación plástica).</summary>
    Columna,

    /// <summary>Un muro: también es unión con un elemento vertical.</summary>
    Muro,

    /// <summary>Otra viga que la recibe: no es nudo de marco.</summary>
    Viga,

    /// <summary>El extremo libre de un voladizo.</summary>
    Libre
}

/// <summary>Un apoyo de la viga continua.</summary>
/// <param name="Ancho">Dimensión del apoyo a lo largo de la viga, cm.</param>
/// <param name="Tipo">Columna, muro, viga o extremo libre.</param>
/// <param name="AnchoNormal">Dimensión de la columna normal a la viga, cm (para bw ≤ bc y la excentricidad); 0 si no se revisa.</param>
/// <param name="Recubrimiento">Recubrimiento del apoyo hasta su núcleo confinado, cm (7.3.4.1.3 y 8.5.6.1 miden desde ahí).</param>
public sealed record ApoyoDeViga(double Ancho, TipoDeApoyo Tipo = TipoDeApoyo.Columna, double AnchoNormal = 0, double Recubrimiento = 4.0)
{
    /// <summary>¿Es una unión con un elemento vertical (columna o muro)?</summary>
    public bool EsNudo => Tipo is TipoDeApoyo.Columna or TipoDeApoyo.Muro;
}

/// <summary>Una estación de las envolventes factorizadas de un tramo.</summary>
/// <param name="X">Distancia desde el paño izquierdo del tramo, cm.</param>
/// <param name="MuMaximo">El mayor momento (positivo: tensión abajo), kg-cm.</param>
/// <param name="MuMinimo">El menor momento (negativo: tensión arriba), kg-cm.</param>
/// <param name="VuMaximo">El mayor cortante, kg.</param>
/// <param name="VuMinimo">El menor cortante, kg.</param>
/// <param name="Tu">El mayor momento torsionante en magnitud, kg-cm.</param>
public readonly record struct EstacionDeEnvolvente(double X, double MuMaximo, double MuMinimo, double VuMaximo, double VuMinimo, double Tu = 0);

/// <summary>Un tramo de la viga continua.</summary>
/// <param name="ClaroLibre">Ln, de paño a paño, cm.</param>
/// <param name="Seccion">La sección de concreto (rectangular o T).</param>
/// <param name="Estaciones">Las envolventes factorizadas en estaciones, de x = 0 a x = Ln.</param>
/// <param name="CortanteGravitacionalIzquierdo">
/// Vg del cortante por capacidad (8.3.5.1) en el paño izquierdo: el cortante isostático de la carga
/// gravitacional factorizada de la combinación con sismo, kg (wu·Ln/2 con carga uniforme).
/// </param>
/// <param name="CortanteGravitacionalDerecho">Vg en el paño derecho, kg.</param>
/// <param name="CargaAxial">Pu de diseño con sismo, kg (compresión positiva).</param>
/// <param name="Torsion">Si la torsión es de equilibrio o de compatibilidad (5.8.2.1).</param>
/// <param name="Nombre">Cómo se llama en la memoria; si no se da, «Tramo 1», «Tramo 2»…</param>
public sealed record TramoDeVigaContinua(
    double ClaroLibre, SeccionDeViga Seccion, IReadOnlyList<EstacionDeEnvolvente> Estaciones,
    double CortanteGravitacionalIzquierdo = 0, double CortanteGravitacionalDerecho = 0, double CargaAxial = 0,
    TipoDeTorsion Torsion = TipoDeTorsion.Compatibilidad, string Nombre = "");

/// <summary>Una viga continua de concreto para detallar.</summary>
/// <param name="Apoyos">Los apoyos, de izquierda a derecha: uno más que los tramos.</param>
/// <param name="Tramos">Los tramos, de izquierda a derecha.</param>
/// <param name="Concreto">El concreto de toda la viga.</param>
/// <param name="Acero">El acero longitudinal (y el de los estribos).</param>
/// <param name="Ductilidad">Baja (6.3), media (7.3) o alta (8.3).</param>
/// <param name="Recubrimiento">Recubrimiento libre al estribo, cm.</param>
/// <param name="TamanoAgregado">Tamaño máximo del agregado, cm.</param>
/// <param name="EsPerimetral">Viga del perímetro de la estructura (6.3.7.7.1).</param>
/// <param name="PasoDeSeparacion">Múltiplo al que se redondean hacia abajo las separaciones de estribos, cm.</param>
/// <remarks>
/// Las varillas permitidas y la cama de bastones son propiedades <c>init</c> y no parámetros
/// posicionales: con un valor por omisión que no es número, tools/verificar_usings.py no reconoce
/// el parámetro como declarado y marca cada uso como CS1061.
/// </remarks>
public sealed record VigaContinuaDeConcreto(
    IReadOnlyList<ApoyoDeViga> Apoyos, IReadOnlyList<TramoDeVigaContinua> Tramos, MaterialConcreto Concreto, MaterialAcero Acero,
    Ductilidad Ductilidad, double Recubrimiento = 4.0, double TamanoAgregado = 2.0, bool EsPerimetral = false,
    double PasoDeSeparacion = 2.5)
{
    /// <summary>Varillas permitidas para las corridas; si no se dan, del #4 al #8.</summary>
    public IReadOnlyList<VarillaCorrugada>? DiametrosCorridos { get; init; }

    /// <summary>Varillas permitidas para los bastones; si no se dan, del #4 al #8.</summary>
    public IReadOnlyList<VarillaCorrugada>? DiametrosBastones { get; init; }

    /// <summary>Varillas permitidas para los estribos; si no se dan, del #3 al #5.</summary>
    public IReadOnlyList<VarillaCorrugada>? DiametrosEstribos { get; init; }

    /// <summary>
    /// Los bastones van en su propia capa, a 2.5 cm libres de las corridas, que es como los dibuja
    /// CadLink (cama de bastones). Con <c>false</c> van en la capa de las corridas cuando caben.
    /// </summary>
    public bool BastonesEnCama { get; init; } = true;
}

/// <summary>Dónde va un bastón en la pieza, con los textos del cuadro de CadLink.</summary>
public enum UbicacionDeBaston
{
    /// <summary>«Ambos extremos»: uno en cada extremo, cada uno desde su paño.</summary>
    AmbosExtremos,

    /// <summary>«Extremo izquierdo».</summary>
    ExtremoIzquierdo,

    /// <summary>«Extremo derecho».</summary>
    ExtremoDerecho,

    /// <summary>«Centro»: centrado en la pieza.</summary>
    Centro
}

/// <summary>Las varillas corridas de un lecho, como las guarda CadLink.</summary>
/// <param name="Lecho">Superior o inferior.</param>
/// <param name="NEsquina">Varillas de esquina (NEsqSup, NEsqInf).</param>
/// <param name="DiametroEsquina">Su número (DiamEsqSup, DiamEsqInf).</param>
/// <param name="NIntermedias">Varillas intermedias (NIntSup, NIntInf).</param>
/// <param name="DiametroIntermedias">Su número (DiamIntSup, DiamIntInf).</param>
public sealed record CorridoPropuesto(Lecho Lecho, int NEsquina, VarillaCorrugada DiametroEsquina, int NIntermedias, VarillaCorrugada DiametroIntermedias)
{
    /// <summary>Corridas de un solo diámetro: dos de esquina y el resto intermedias.</summary>
    public static CorridoPropuesto De(Lecho lecho, int cantidad, VarillaCorrugada v) => new(lecho, Math.Min(2, cantidad), v, Math.Max(0, cantidad - 2), v);

    /// <summary>Todas las varillas corridas del lecho.</summary>
    public int Barras => NEsquina + NIntermedias;

    /// <summary>Su área, cm².</summary>
    public double Area => (NEsquina * DiametroEsquina.AreaCm2) + (NIntermedias * DiametroIntermedias.AreaCm2);

    /// <summary>Como lecho de una capa.</summary>
    public LechoDeBarras ComoLecho()
    {
        var l = LechoDeBarras.De(NEsquina, DiametroEsquina);
        return NIntermedias > 0 ? l.MasEnCapa1(NIntermedias, DiametroIntermedias) : l;
    }

    /// <summary>«3#6».</summary>
    public override string ToString() =>
        DiametroIntermedias == DiametroEsquina || NIntermedias == 0
            ? $"{Barras}{DiametroEsquina.Nombre}"
            : $"{NEsquina}{DiametroEsquina.Nombre} + {NIntermedias}{DiametroIntermedias.Nombre}";
}

/// <summary>Un bastón de una pieza, como lo guarda CadLink (BastonSeccion).</summary>
/// <param name="Lecho">Superior o inferior.</param>
/// <param name="Ubicacion">Ambos extremos, extremo izquierdo, extremo derecho o centro.</param>
/// <param name="Cantidad">Varillas del bastón.</param>
/// <param name="Diametro">Su número (BastonSeccion.Diametro).</param>
/// <param name="LongitudM">
/// La longitud real en metros (DistanciaM): del paño hacia dentro en un extremo; la total,
/// centrada en la pieza, al centro.
/// </param>
public sealed record BastonPropuesto(Lecho Lecho, UbicacionDeBaston Ubicacion, int Cantidad, VarillaCorrugada Diametro, double LongitudM)
{
    /// <summary>El texto de BastonSeccion.Posicion: «Superior» o «Inferior».</summary>
    public string TextoLecho => Lecho == Lecho.Superior ? "Superior" : "Inferior";

    /// <summary>El texto de BastonSeccion.Ubicacion.</summary>
    public string TextoUbicacion => Ubicacion switch
    {
        UbicacionDeBaston.AmbosExtremos => "Ambos extremos",
        UbicacionDeBaston.ExtremoIzquierdo => "Extremo izquierdo",
        UbicacionDeBaston.ExtremoDerecho => "Extremo derecho",
        _ => "Centro"
    };

    /// <summary>«2#6 superior, ambos extremos, 2.15 m».</summary>
    public override string ToString() =>
        $"{Cantidad}{Diametro.Nombre} {TextoLecho.ToLowerInvariant()}, {TextoUbicacion.ToLowerInvariant()}, {LongitudM:0.00} m";
}

/// <summary>Cómo se obtuvo el corte de un bastón: para la memoria de cálculo.</summary>
/// <param name="Lecho">Superior o inferior.</param>
/// <param name="Lugar">«extremo izquierdo», «extremo derecho» o «centro».</param>
/// <param name="Cantidad">Varillas.</param>
/// <param name="Diametro">Su número.</param>
/// <param name="Inicio">Dónde empieza en la pieza, cm desde el paño izquierdo.</param>
/// <param name="Fin">Dónde termina, cm desde el paño izquierdo.</param>
/// <param name="CorteTeorico">Donde la barra deja de hacer falta por flexión, cm desde el paño de su apoyo (en el centro, el corte izquierdo).</param>
/// <param name="Extension">El mayor de d y 12db (6.3.7.3.4), cm.</param>
/// <param name="Ld">Longitud de desarrollo (6.3.7.3.3 con la tabla 14.4.2.4), cm.</param>
/// <param name="Gobierna">Qué regla fijó la longitud.</param>
/// <param name="LongitudFisica">El largo de la varilla de punta a punta, contando lo que cruza el apoyo y el otro tramo, cm.</param>
public sealed record CorteDeBaston(
    Lecho Lecho, string Lugar, int Cantidad, VarillaCorrugada Diametro, double Inicio, double Fin, double CorteTeorico,
    double Extension, double Ld, string Gobierna, double LongitudFisica);

/// <summary>Un tramo detallado: su armado, sus estribos y sus revisiones.</summary>
public sealed class TramoDetallado : ResultadoDeRevision
{
    /// <summary>Su posición en la viga, desde 0.</summary>
    public int Indice { get; init; }

    /// <summary>Su nombre en la memoria.</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>Ln, cm.</summary>
    public double ClaroLibre { get; init; }

    /// <summary>El lecho superior corrido de la pieza.</summary>
    public CorridoPropuesto Superior { get; init; } = CorridoPropuesto.De(Lecho.Superior, 2, CatalogoVarillas.Numero(4));

    /// <summary>El lecho inferior corrido de la pieza.</summary>
    public CorridoPropuesto Inferior { get; init; } = CorridoPropuesto.De(Lecho.Inferior, 2, CatalogoVarillas.Numero(4));

    /// <summary>Varillas laterales por cara (NInter de CadLink).</summary>
    public int PielPorCara { get; init; }

    /// <summary>Su número (DiamInter); null si no lleva.</summary>
    public VarillaCorrugada? Piel { get; init; }

    /// <summary>Los bastones de la pieza en el formato de CadLink.</summary>
    public IReadOnlyList<BastonPropuesto> BastonesDeLaPieza { get; init; } = Array.Empty<BastonPropuesto>();

    /// <summary>Cómo se cortó cada bastón.</summary>
    public IReadOnlyList<CorteDeBaston> Cortes { get; init; } = Array.Empty<CorteDeBaston>();

    /// <summary>Los estribos y su revisión.</summary>
    public ResultadoDeCortante Cortante { get; init; } = new();

    /// <summary>La revisión de las secciones críticas y de los requisitos entre secciones.</summary>
    public ResultadoDeTramo RevisionDeFlexion { get; init; } = new();

    /// <summary>El armado del paño izquierdo.</summary>
    public ArmadoDeSeccion PanoIzquierdo { get; init; } = new(LechoDeBarras.Vacio, LechoDeBarras.Vacio);

    /// <summary>El armado de la sección de máximo momento positivo.</summary>
    public ArmadoDeSeccion Centro { get; init; } = new(LechoDeBarras.Vacio, LechoDeBarras.Vacio);

    /// <summary>El armado del paño derecho.</summary>
    public ArmadoDeSeccion PanoDerecho { get; init; } = new(LechoDeBarras.Vacio, LechoDeBarras.Vacio);
}

/// <summary>El armado propuesto de toda la viga continua.</summary>
public sealed class ArmadoDeVigaContinua : ResultadoDeRevision
{
    /// <summary>Las corridas superiores de toda la viga.</summary>
    public CorridoPropuesto Superior { get; init; } = CorridoPropuesto.De(Lecho.Superior, 2, CatalogoVarillas.Numero(4));

    /// <summary>Las corridas inferiores de toda la viga.</summary>
    public CorridoPropuesto Inferior { get; init; } = CorridoPropuesto.De(Lecho.Inferior, 2, CatalogoVarillas.Numero(4));

    /// <summary>Los tramos detallados.</summary>
    public IReadOnlyList<TramoDetallado> Tramos { get; init; } = Array.Empty<TramoDetallado>();
}
