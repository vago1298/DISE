using System.Globalization;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  LOS DATOS DE UN MURO DE CONCRETO PARA REVISARLO O DISEÑARLO
//
//  El muro (un pier de ETABS) con sus tramos en altura —cada uno con su sección: el armado cambia
//  de un grupo de pisos a otro—, su grado de ductilidad, sus alturas y las fuerzas del pier por
//  combinación en la base y en otras alturas, ya factorizadas con la NTC-Criterios. Los factores de
//  carga no se aplican aquí.
//
//  LA CONVENCIÓN (la de los ejes locales del pier):
//    - x es el eje local 2 y y el local 3. Unidades kg, cm y kg-cm. P > 0 es compresión.
//    - V2 es el cortante en x y V3 en y.
//    - M3 > 0 comprime el extremo +x; M2 > 0 comprime la cara +y. En el análisis de la sección
//      (módulo de columnas) M3 es My y M2 es Mx, respecto del centroide de la sección bruta.
//    - Las alturas se miden desde el desplante del muro (o desde la parte superior del cajón de
//      cimentación, 6.5.1.4 y 8.7.1.2), en cm.
//  Para pasar de ETABS hay que acomodar los signos de su pier a esta convención; lo hace quien
//  lee el modelo.
//
//  Escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>En qué extremo de su tramo está una estación de fuerzas: la base o la punta del piso.</summary>
public enum UbicacionEnElTramo
{
    /// <summary>La parte inferior del tramo («Bottom» de ETABS): la estación pertenece al tramo que empieza ahí.</summary>
    Inferior,

    /// <summary>La parte superior («Top»): pertenece al tramo que termina ahí.</summary>
    Superior
}

/// <summary>El estado de la superficie de una junta de colado (tabla 5.7.2.1).</summary>
public enum SuperficieDeJunta
{
    /// <summary>a) Concreto construido monolíticamente: μ = 1.4λ.</summary>
    Monolitica,

    /// <summary>b) Contra concreto endurecido limpio, con rugosidades de 6 mm o más: μ = 1.0λ (8.7.11.1 la pide en alta).</summary>
    Rugosa,

    /// <summary>c) Contra concreto endurecido limpio que no se hizo rugoso intencionalmente: μ = 0.6λ.</summary>
    Lisa
}

/// <summary>Las fuerzas del pier de una combinación en una estación (una altura), ya factorizadas.</summary>
public sealed record FuerzasDeMuro
{
    /// <summary>La combinación, como se llama en la memoria: «1.1CM + 1.1CV + SX».</summary>
    public string Combinacion { get; init; } = string.Empty;

    /// <summary>La combinación incluye el sismo.</summary>
    public bool ConSismo { get; init; }

    /// <summary>La altura de la estación sobre el desplante, cm.</summary>
    public double Altura { get; init; }

    /// <summary>Si la estación es la base o la punta de su tramo.</summary>
    public UbicacionEnElTramo Ubicacion { get; init; } = UbicacionEnElTramo.Inferior;

    /// <summary>Carga axial, kg (compresión positiva).</summary>
    public double P { get; init; }

    /// <summary>Cortante en x (eje local 2), kg.</summary>
    public double V2 { get; init; }

    /// <summary>Cortante en y (eje local 3), kg.</summary>
    public double V3 { get; init; }

    /// <summary>Momento alrededor del eje local 2, kg-cm (positivo comprime la cara +y).</summary>
    public double M2 { get; init; }

    /// <summary>Momento alrededor del eje local 3, kg-cm (positivo comprime el extremo +x).</summary>
    public double M3 { get; init; }

    /// <summary>
    /// La parte de V2 debida a la componente horizontal del sismo, ya con su factor de carga, kg:
    /// es la Vush que se amplifica en 8.7.4.3.2. Si no se da, se amplifica todo V2.
    /// </summary>
    public double? V2Sismo { get; init; }

    /// <summary>La parte de V3 debida al sismo, kg.</summary>
    public double? V3Sismo { get; init; }

    /// <summary>
    /// La compresión neta permanente a través de la junta, Nu de 5.7.2.4, kg: con el factor de carga
    /// que dé la menor compresión (el comentario de 5.7.2.4). Si no se da, se toma cero.
    /// </summary>
    public double? CompresionPermanente { get; init; }

    /// <summary>El cortante en la dirección, kg.</summary>
    public double Cortante(DireccionDelMuro d) => d == DireccionDelMuro.X ? V2 : V3;

    /// <summary>El momento en el plano de los paños de esa dirección (M3 para x, M2 para y), kg-cm.</summary>
    public double Momento(DireccionDelMuro d) => d == DireccionDelMuro.X ? M3 : M2;

    /// <summary>La parte sísmica del cortante en la dirección, kg (null si no se dio).</summary>
    public double? CortanteSismico(DireccionDelMuro d) => d == DireccionDelMuro.X ? V2Sismo : V3Sismo;

    /// <summary>Las fuerzas con P en t, V en t y M en t-m, y la altura en m, como las da ETABS.</summary>
    public static FuerzasDeMuro EnToneladas(
        string combinacion, bool conSismo, double alturaM, UbicacionEnElTramo ubicacion, double pTon, double v2Ton, double v3Ton,
        double m2Tm, double m3Tm, double? v2SismoTon = null, double? v3SismoTon = null) => new()
        {
            Combinacion = combinacion,
            ConSismo = conSismo,
            Altura = UnidadesMks.MetrosACm(alturaM),
            Ubicacion = ubicacion,
            P = UnidadesMks.TonAKg(pTon),
            V2 = UnidadesMks.TonAKg(v2Ton),
            V3 = UnidadesMks.TonAKg(v3Ton),
            M2 = UnidadesMks.TonMetroAKgCm(m2Tm),
            M3 = UnidadesMks.TonMetroAKgCm(m3Tm),
            V2Sismo = v2SismoTon is double a ? UnidadesMks.TonAKg(a) : null,
            V3Sismo = v3SismoTon is double b ? UnidadesMks.TonAKg(b) : null
        };

    /// <inheritdoc/>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Combinacion} a {Altura:0} cm: P = {P:0} kg, V2 = {V2:0}, V3 = {V3:0} kg, M2 = {M2:0}, M3 = {M3:0} kg-cm");
}

/// <summary>Un tramo del muro en altura con su sección (un piso o un grupo de pisos con el mismo armado).</summary>
/// <param name="Nombre">«PB», «N1 a N3».</param>
/// <param name="Desde">Altura de su base sobre el desplante, cm.</param>
/// <param name="Hasta">Altura de su parte superior, cm.</param>
/// <param name="Seccion">La sección.</param>
public sealed record TramoDeMuro(string Nombre, double Desde, double Hasta, SeccionDeMuro Seccion)
{
    /// <summary>¿El tramo toca el intervalo de alturas [a, b]?</summary>
    public bool Toca(double a, double b) => Hasta >= a - 1e-6 && Desde <= b + 1e-6;
}

/// <summary>Un muro de concreto para revisar o diseñar (un record, para cambiarle el armado con <c>with</c>).</summary>
public sealed record MuroDeConcreto
{
    /// <summary>Cómo se llama: el «label» del pier.</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>Los tramos, de abajo hacia arriba.</summary>
    public required IReadOnlyList<TramoDeMuro> Tramos { get; init; }

    /// <summary>El grado de ductilidad (6.5, 7.5 u 8.7).</summary>
    public Ductilidad Ductilidad { get; init; } = Ductilidad.Baja;

    /// <summary>Hm: la altura total del muro, del desplante a la punta, cm.</summary>
    public double AlturaTotal { get; init; }

    /// <summary>La altura de la sección crítica (donde se espera la fluencia por flexión) sobre el desplante, cm.</summary>
    public double AlturaDeLaSeccionCritica { get; init; }

    /// <summary>Hn: la altura de la estructura hasta el nivel más alto del sistema sismorresistente, cm (0: la del muro).</summary>
    public double AlturaDelEdificio { get; init; }

    /// <summary>H: la altura no restringida lateralmente (la libre del entrepiso), cm.</summary>
    public double AlturaLibre { get; init; }

    /// <summary>Niveles de la construcción (0 si no se conoce): 7.5.2.2 y 8.7.1.4 no admiten muros de media ni de alta con dos o menos.</summary>
    public int Niveles { get; init; }

    /// <summary>Forma un sistema dual de la tabla 4.3.1 de la NTC-Sismo (6.5.3.3 y 6.5.7.4.2 en baja).</summary>
    public bool SistemaDual { get; init; }

    /// <summary>Es muro de carga (6.5.3.2); si no, de relleno.</summary>
    public bool MuroDeCarga { get; init; } = true;

    /// <summary>Es continuo desde la base de la estructura hasta su punta (8.7.3.2.4 y 8.7.7.2).</summary>
    public bool ContinuoDesdeLaBase { get; init; } = true;

    /// <summary>Se diseña para tener una sola sección crítica por flexión y carga axial (8.7.3.2.4, 8.7.7.2).</summary>
    public bool UnaSeccionCritica { get; init; } = true;

    /// <summary>
    /// Se hizo un análisis de pandeo lateral de los bordes o se les dio restricción lateral: se acepta
    /// t &lt; 0.06H (7.5.2.1 y 8.7.3.1.1).
    /// </summary>
    public bool AnalisisDePandeo { get; init; }

    /// <summary>
    /// δ en la punta del muro en x del análisis con el espectro reducido, con el factor de carga de
    /// la combinación, cm. δu = δ·Q·R' (NTC-Sismo 1.7) para 8.7.7.2.a.
    /// </summary>
    public double? DesplazamientoX { get; init; }

    /// <summary>δ en la punta en y, cm.</summary>
    public double? DesplazamientoY { get; init; }

    /// <summary>Q de la NTC-Sismo (tabla 4.3.1). Si no se da, el de un sistema de muros con esta ductilidad.</summary>
    public double? Q { get; init; }

    /// <summary>R' de la NTC-Sismo (3.3; R' = R para Seguridad de Vida, ec. 3.3.2a). Si no se da, R0 con k1 = 1 y k2 = 0.</summary>
    public double? RPrima { get; init; }

    /// <summary>Tomar Ωv como Mpr/Mu en la sección crítica (8.7.4.3.3) en vez de la tabla 8.7.4.3.3.</summary>
    public bool OmegaVConMpr { get; init; }

    /// <summary>La superficie de las juntas de colado. Si no se da: rugosa en alta (8.7.11.1), lisa en baja y media.</summary>
    public SuperficieDeJunta? Juntas { get; init; }

    /// <summary>Las alturas de las juntas de colado, cm. Si no se dan, la base de cada tramo.</summary>
    public IReadOnlyList<double>? AlturasDeJuntas { get; init; }

    /// <summary>La distancia libre a las almas del muro vecino más cercano, cm (6.5.5.1.1.3.a y 8.7.6.2).</summary>
    public double DistanciaAlAlmaVecina { get; init; } = double.PositiveInfinity;

    /// <summary>f'c del sistema de piso donde cruza el muro, kg/cm² (6.5.2.3.2 y 8.7.7.4.h); 0 si es el del muro.</summary>
    public double ConcretoDelPiso { get; init; }

    /// <summary>Las fuerzas del pier: una fila por combinación y estación.</summary>
    public IReadOnlyList<FuerzasDeMuro> Fuerzas { get; init; } = Array.Empty<FuerzasDeMuro>();

    /// <summary>Cuántas inclinaciones del eje neutro tiene la superficie de interacción.</summary>
    public int Meridianos { get; init; } = 72;

    /// <summary>Hmsc: la altura del muro arriba de la sección crítica, cm.</summary>
    public double Hmsc => AlturaTotal - AlturaDeLaSeccionCritica;

    /// <summary>Hn en metros, como la pide la tabla 8.7.4.3.3.</summary>
    public double HnMetros => UnidadesMks.CmAMetros(AlturaDelEdificio > 0 ? AlturaDelEdificio : AlturaTotal);

    /// <summary>La superficie de las juntas que se usa.</summary>
    public SuperficieDeJunta JuntasUsadas => Juntas ?? (Ductilidad == Ductilidad.Alta ? SuperficieDeJunta.Rugosa : SuperficieDeJunta.Lisa);

    /// <summary>El tramo al que pertenece una estación (por su altura y su ubicación), o null si no cae en ninguno.</summary>
    public TramoDeMuro? TramoDe(FuerzasDeMuro f)
    {
        const double tol = 1e-6;

        foreach (var t in Tramos)
        {
            var dentro = f.Ubicacion == UbicacionEnElTramo.Inferior
                ? f.Altura >= t.Desde - tol && f.Altura < t.Hasta - tol
                : f.Altura > t.Desde + tol && f.Altura <= t.Hasta + tol;

            if (dentro)
            {
                return t;
            }
        }

        // Una estación fuera de los tramos se asigna al más cercano.
        return Tramos.Count == 0 ? null : Tramos.MinBy(t => Math.Min(Math.Abs(f.Altura - t.Desde), Math.Abs(f.Altura - t.Hasta)));
    }

    /// <summary>Un muro de un solo tramo, del desplante a la punta.</summary>
    public static MuroDeConcreto DeUnTramo(SeccionDeMuro seccion, double alturaTotal, Ductilidad ductilidad, IReadOnlyList<FuerzasDeMuro> fuerzas, string nombre = "") => new()
    {
        Nombre = nombre,
        Tramos = new[] { new TramoDeMuro(nombre.Length > 0 ? nombre : "único", 0, alturaTotal, seccion) },
        AlturaTotal = alturaTotal,
        Ductilidad = ductilidad,
        Fuerzas = fuerzas
    };
}
