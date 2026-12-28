using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  LA SECCIÓN DE UN MURO DE CONCRETO: PAÑOS, MALLA Y ELEMENTOS DE BORDE
//
//  Un muro (un «pier» de ETABS) se describe en planta, en los ejes locales del pier: x es el eje
//  local 2 (a lo largo del muro principal) y y el eje local 3. Se arma con:
//
//    - PAÑOS: cada uno es el eje de un tramo recto de muro con su espesor, paralelo a x o a y.
//      Un extremo que llega al eje de otro paño se prolonga medio espesor de ese paño, así las
//      esquinas (L), los encuentros (T) y los cruces quedan llenos, igual que el concreto real.
//      Rectangular, T, L, C, I, Z, cajones y muros compuestos salen de juntar paños.
//    - MALLA de cada paño: el refuerzo distribuido vertical y horizontal, en una o dos capas, con
//      su varilla y su separación (6.5.6, 6.5.7, 8.7.3.2).
//    - ELEMENTOS DE BORDE: rectángulos de concreto con barras concentradas en su perímetro y
//      estribos cerrados y grapas (8.7.7). En una esquina el cuadrado común es de un solo
//      elemento; el del otro paño empieza en su cara.
//
//  Con eso se arma la SeccionArmada del módulo de columnas, que hace el análisis por
//  compatibilidad de deformaciones de 3.6 para cualquier forma. La forma se obtiene uniendo los
//  rectángulos de los paños sobre una rejilla con todos sus bordes: cada celda cubierta es concreto
//  y las celdas vecinas se juntan en rectángulos que no se traslapan, que es lo que pide
//  SeccionDeConcreto. Como todos los paños son paralelos a x o a y, la unión sale exacta.
//
//  LAS BARRAS DE LA MALLA se reparten en los tramos libres de cada paño —lo que no ocupan los
//  elementos de borde ni los encuentros con otros paños— a una separación que no pasa de la
//  pedida: junto a un extremo libre del muro va una barra al recubrimiento; junto a un elemento de
//  borde o a un encuentro, la primera queda a media separación de él. Las cuantías ρl y ρt se
//  calculan con la varilla y la separación especificadas (Ab·capas/(t·s)), que es como las define
//  la norma (notación de ρl y ρt), no contando barras.
//
//  EL ANCHO EFECTIVO DE LOS PATINES (6.5.5.1.1.3 y 8.7.6.2): para la flexión en una dirección, un
//  paño perpendicular que recibe almas es un patín y solo cuenta hasta la menor de la mitad de la
//  distancia libre al alma vecina y un cuarto de la altura del muro arriba de la sección. Se arma
//  una sección efectiva por dirección, que conserva el punto de referencia de los momentos (el
//  centroide de la sección completa, el de las fuerzas del pier de ETABS).
//
//  Adaptado de motor/muros/seccion.py (Panel, ZonaBorde, SeccionMuro: _extension, tramo_corte,
//  largo_muro, posiciones_malla, armar) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Una dirección en planta del muro, en los ejes locales del pier.</summary>
public enum DireccionDelMuro
{
    /// <summary>x, el eje local 2: el cortante V2 y el momento M3 (que comprime el extremo +x o −x).</summary>
    X,

    /// <summary>y, el eje local 3: el cortante V3 y el momento M2.</summary>
    Y
}

/// <summary>Un rectángulo en planta con los lados paralelos a x y a y, cm.</summary>
/// <param name="X0">x mínima, cm.</param>
/// <param name="Y0">y mínima, cm.</param>
/// <param name="X1">x máxima, cm.</param>
/// <param name="Y1">y máxima, cm.</param>
public readonly record struct RectanguloEnPlanta(double X0, double Y0, double X1, double Y1)
{
    /// <summary>Ancho en x, cm.</summary>
    public double Ancho => X1 - X0;

    /// <summary>Alto en y, cm.</summary>
    public double Alto => Y1 - Y0;

    /// <summary>Área, cm².</summary>
    public double Area => Math.Max(0, Ancho) * Math.Max(0, Alto);

    /// <summary>¿El punto cae dentro (con tolerancia)?</summary>
    public bool Contiene(double x, double y, double tolerancia = 1e-7) =>
        x >= X0 - tolerancia && x <= X1 + tolerancia && y >= Y0 - tolerancia && y <= Y1 + tolerancia;

    /// <summary>El lado menor, cm.</summary>
    public double LadoMenor => Math.Min(Ancho, Alto);

    /// <summary>El lado mayor, cm.</summary>
    public double LadoMayor => Math.Max(Ancho, Alto);

    /// <summary>Lo que mide en una dirección, cm.</summary>
    public double Medida(DireccionDelMuro d) => d == DireccionDelMuro.X ? Ancho : Alto;

    /// <summary>El mismo rectángulo girado (múltiplos de 90°) alrededor del origen.</summary>
    public RectanguloEnPlanta Girado(double grados)
    {
        var a = PoligonoDeConcreto.Giro(new PuntoXY(X0, Y0), grados);
        var b = PoligonoDeConcreto.Giro(new PuntoXY(X1, Y1), grados);
        return new RectanguloEnPlanta(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }
}

/// <summary>
/// El refuerzo distribuido de un paño: barras verticales y horizontales en una o dos capas.
/// </summary>
/// <remarks>
/// En el plano del muro las verticales forman ρl y las horizontales ρt (notación de la norma: ρl es
/// perpendicular y ρt paralela a la fuerza cortante en el plano). Es lo que el complemento de
/// Revit llama «una o dos parrillas».
/// </remarks>
/// <param name="Vertical">La varilla de las barras verticales.</param>
/// <param name="SeparacionVertical">La separación entre barras verticales (medida a lo largo del muro), cm.</param>
/// <param name="Horizontal">La varilla de las barras horizontales.</param>
/// <param name="SeparacionHorizontal">La separación entre barras horizontales (medida en altura), cm.</param>
/// <param name="Capas">1: una capa al centro del espesor; 2: una capa junto a cada cara (6.5.7.1.3).</param>
public sealed record MallaDePano(
    VarillaCorrugada Vertical, double SeparacionVertical, VarillaCorrugada Horizontal, double SeparacionHorizontal, int Capas = 2)
{
    /// <summary>
    /// Las horizontales terminan con doblez estándar que abraza las verticales de la orilla o se
    /// anclan con doblez en el núcleo del elemento de borde (8.7.7.4.k y 8.7.7.5.a).
    /// </summary>
    public bool HorizontalesConGancho { get; init; } = true;

    /// <summary>Las verticales del alma llevan grapas que las soportan lateralmente (6.5.7.4.1 y 8.7.7.4.i).</summary>
    public bool ConGrapas { get; init; }

    /// <summary>Separación vertical de esas grapas, cm (8.7.7.4.i pide no más de 30 cm).</summary>
    public double SeparacionDeGrapas { get; init; } = 30.0;

    /// <summary>ρl: Ab·capas/(t·s) de las verticales.</summary>
    public double CuantiaVertical(double espesor) => Capas * Vertical.AreaCm2 / (espesor * SeparacionVertical);

    /// <summary>ρt: Ab·capas/(t·s) de las horizontales.</summary>
    public double CuantiaHorizontal(double espesor) => Capas * Horizontal.AreaCm2 / (espesor * SeparacionHorizontal);

    /// <summary>Como se escribe en un plano: «V #4@20, H #4@20, 2 capas».</summary>
    public string Descripcion => string.Create(CultureInfo.InvariantCulture,
        $"V {Vertical.Nombre}@{SeparacionVertical:0.#}, H {Horizontal.Nombre}@{SeparacionHorizontal:0.#}, {Capas} {(Capas == 1 ? "capa" : "capas")}");
}

/// <summary>
/// Un paño del muro: el eje de un tramo recto en planta, su espesor y su malla. Debe ser paralelo
/// a x o a y.
/// </summary>
/// <param name="Nombre">Para la memoria: «alma», «patín».</param>
/// <param name="Inicio">Un extremo del eje, cm.</param>
/// <param name="Fin">El otro extremo del eje, cm.</param>
/// <param name="Espesor">t, cm.</param>
/// <param name="Malla">El refuerzo distribuido.</param>
public sealed record PanoDeMuro(string Nombre, PuntoXY Inicio, PuntoXY Fin, double Espesor, MallaDePano Malla)
{
    /// <summary>Largo del eje, cm (sin las prolongaciones en los encuentros).</summary>
    public double Largo => Math.Sqrt(((Fin.X - Inicio.X) * (Fin.X - Inicio.X)) + ((Fin.Y - Inicio.Y) * (Fin.Y - Inicio.Y)));

    /// <summary>La dirección del eje.</summary>
    public DireccionDelMuro Direccion => Math.Abs(Fin.X - Inicio.X) >= Math.Abs(Fin.Y - Inicio.Y) ? DireccionDelMuro.X : DireccionDelMuro.Y;

    /// <summary>¿El eje es paralelo a x o a y?</summary>
    public bool EsOrtogonal => Math.Min(Math.Abs(Fin.X - Inicio.X), Math.Abs(Fin.Y - Inicio.Y)) <= 1e-6 * Math.Max(1.0, Largo);

    /// <summary>La coordenada del eje en la dirección perpendicular (y del eje de un paño paralelo a x), cm.</summary>
    public double Ordenada => Direccion == DireccionDelMuro.X ? (Inicio.Y + Fin.Y) / 2 : (Inicio.X + Fin.X) / 2;

    /// <summary>El mismo paño girado (múltiplos de 90°) alrededor del origen.</summary>
    public PanoDeMuro Girado(double grados) =>
        this with { Inicio = PoligonoDeConcreto.Giro(Inicio, grados), Fin = PoligonoDeConcreto.Giro(Fin, grados) };
}

/// <summary>
/// Un elemento de borde (o refuerzo concentrado en una orilla): un rectángulo del muro con barras
/// en su perímetro y, si se especifican, estribos cerrados y grapas.
/// </summary>
/// <remarks>
/// <para>
/// Las barras se apoyan en los estribos: su centro queda a recubrimiento + diámetro del estribo +
/// db/2 de cada lado del rectángulo. Van <see cref="BarrasEnX"/> posiciones a lo largo de x y
/// <see cref="BarrasEnY"/> a lo largo de y, en el perímetro (como las caras de una columna).
/// </para>
/// <para>
/// Los estribos cerrados se encadenan a lo largo del lado mayor (<see cref="EstribosCerrados"/>, cada uno
/// traslapado con el siguiente en un vano, para que su relación de aspecto no pase de dos,
/// 8.7.7.4.f) y las grapas soportan barras intermedias: las paralelas al lado menor soportan
/// columnas de barras intermedias y las paralelas al lado mayor, filas intermedias.
/// </para>
/// </remarks>
/// <param name="Nombre">«B1», «borde izquierdo».</param>
/// <param name="Zona">El rectángulo, cm.</param>
/// <param name="VarillaLongitudinal">La varilla longitudinal.</param>
/// <param name="BarrasEnX">Posiciones de barras a lo largo de x (al menos 2).</param>
/// <param name="BarrasEnY">Posiciones de barras a lo largo de y (al menos 2).</param>
public sealed record ElementoDeBorde(string Nombre, RectanguloEnPlanta Zona, VarillaCorrugada VarillaLongitudinal, int BarrasEnX, int BarrasEnY)
{
    /// <summary>La varilla de los estribos y las grapas.</summary>
    public VarillaCorrugada Estribo { get; init; } = CatalogoVarillas.Numero(3);

    /// <summary>La separación vertical de los estribos, cm; 0 si no lleva estribos (barras sueltas).</summary>
    public double Separacion { get; init; }

    /// <summary>Estribos cerrados encadenados a lo largo del lado mayor (1 = uno solo perimetral).</summary>
    public int EstribosCerrados { get; init; } = 1;

    /// <summary>Grapas paralelas a x (con dobleces de 135°, 8.4.5.2.b).</summary>
    public int GrapasEnX { get; init; }

    /// <summary>Grapas paralelas a y.</summary>
    public int GrapasEnY { get; init; }

    /// <summary>¿Lleva estribos?</summary>
    public bool ConEstribos => Separacion > 0;

    /// <summary>¿El lado mayor es el de x?</summary>
    public bool LargoEnX => Zona.Ancho >= Zona.Alto;

    /// <summary>Número de barras longitudinales.</summary>
    public int NumeroDeBarras => (2 * Math.Max(2, BarrasEnX)) + (2 * Math.Max(0, BarrasEnY - 2));

    /// <summary>Área de las barras longitudinales, cm².</summary>
    public double AreaDeAcero => NumeroDeBarras * VarillaLongitudinal.AreaCm2;

    /// <summary>Como se escribe en un plano: «8#6, E#3@5 + 2G».</summary>
    public string Descripcion
    {
        get
        {
            var barras = NumeroDeBarras.ToString(CultureInfo.InvariantCulture) + VarillaLongitudinal.Nombre;

            if (!ConEstribos)
            {
                return barras + ", sin estribos";
            }

            var estribos = (EstribosCerrados > 1 ? EstribosCerrados.ToString(CultureInfo.InvariantCulture) + " " : string.Empty) + "E" + Estribo.Nombre + "@"
                           + Separacion.ToString("0.#", CultureInfo.InvariantCulture);
            var grapas = GrapasEnX + GrapasEnY > 0 ? " + " + (GrapasEnX + GrapasEnY).ToString(CultureInfo.InvariantCulture) + "G" : string.Empty;
            return barras + ", " + estribos + grapas;
        }
    }

    /// <summary>El mismo elemento girado (múltiplos de 90°) alrededor del origen; las grapas cambian de dirección.</summary>
    public ElementoDeBorde Girado(double grados)
    {
        var cuarto = (int)Math.Round(grados / 90.0);
        var cambia = Math.Abs(cuarto) % 2 == 1;
        return this with
        {
            Zona = Zona.Girado(grados),
            BarrasEnX = cambia ? BarrasEnY : BarrasEnX,
            BarrasEnY = cambia ? BarrasEnX : BarrasEnY,
            GrapasEnX = cambia ? GrapasEnY : GrapasEnX,
            GrapasEnY = cambia ? GrapasEnX : GrapasEnY
        };
    }
}

/// <summary>De dónde sale una barra de la sección.</summary>
public enum OrigenDeBarra
{
    /// <summary>De la malla vertical de un paño.</summary>
    Malla,

    /// <summary>De un elemento de borde.</summary>
    Borde
}

/// <summary>Una barra vertical de la sección del muro, con su origen.</summary>
/// <param name="Barra">La barra para el análisis de la sección.</param>
/// <param name="VarillaLongitudinal">Su varilla.</param>
/// <param name="Origen">Malla o elemento de borde.</param>
/// <param name="Indice">El índice del paño (malla) o del elemento de borde.</param>
public sealed record BarraDeMuro(BarraDeSeccion Barra, VarillaCorrugada VarillaLongitudinal, OrigenDeBarra Origen, int Indice);

/// <summary>
/// La sección de un muro: paños con su malla, elementos de borde, materiales, y la sección armada
/// para el análisis por compatibilidad de deformaciones.
/// </summary>
public sealed class SeccionDeMuro
{
    /// <summary>Lo que se tolera al decidir si un extremo llega al eje de otro paño, cm.</summary>
    private const double Tolerancia = 1.0;

    private readonly Dictionary<string, SeccionArmada> _efectivas = new();

    /// <summary>Arma la sección.</summary>
    /// <param name="panos">Los paños, paralelos a x o a y.</param>
    /// <param name="bordes">Los elementos de borde; no deben traslaparse ni salirse del concreto.</param>
    /// <param name="concreto">El concreto.</param>
    /// <param name="acero">El acero de refuerzo.</param>
    /// <param name="recubrimiento">
    /// Recubrimiento libre a la barra más exterior (la horizontal de la malla o el estribo del
    /// borde), cm. En muros es 0.75 veces el de la tabla 4.13.3.1 (4.13.3.2), nunca menos que el
    /// diámetro de la barra (4.13.2.2).
    /// </param>
    public SeccionDeMuro(
        IEnumerable<PanoDeMuro> panos, IEnumerable<ElementoDeBorde>? bordes, MaterialConcreto concreto, MaterialAcero acero,
        double recubrimiento = 3.0)
    {
        Panos = panos.ToList();
        Bordes = (bordes ?? Enumerable.Empty<ElementoDeBorde>()).ToList();
        Concreto = concreto;
        Acero = acero;
        Recubrimiento = recubrimiento;

        if (Panos.Count == 0)
        {
            throw new ArgumentException("El muro necesita al menos un paño.", nameof(panos));
        }

        foreach (var p in Panos)
        {
            if (p.Largo <= 0 || p.Espesor <= 0)
            {
                throw new ArgumentException($"El paño «{p.Nombre}» necesita largo y espesor mayores que cero.", nameof(panos));
            }

            if (!p.EsOrtogonal)
            {
                throw new ArgumentException($"El paño «{p.Nombre}» no es paralelo a x ni a y: los paños se describen en los ejes locales del pier.", nameof(panos));
            }

            if (p.Malla.SeparacionVertical <= 0 || p.Malla.SeparacionHorizontal <= 0 || p.Malla.Capas is < 1 or > 2)
            {
                throw new ArgumentException($"La malla del paño «{p.Nombre}» necesita separaciones positivas y una o dos capas.", nameof(panos));
            }
        }

        Rectangulos = Panos.Select((p, i) => RectanguloDelPano(i)).ToList();
        var piezas = Rejilla.Union(Rectangulos);
        Forma = new SeccionDeConcreto(piezas.Select(r => (IFiguraDeConcreto)PoligonoDeConcreto.Rectangulo(r.X0, r.Y0, r.X1, r.Y1)));

        for (var i = 0; i < Bordes.Count; i++)
        {
            var b = Bordes[i];

            if (b.Zona.Ancho <= 0 || b.Zona.Alto <= 0 || b.BarrasEnX < 2 || b.BarrasEnY < 2)
            {
                throw new ArgumentException($"El elemento de borde «{b.Nombre}» necesita un rectángulo con área y al menos 2×2 barras.", nameof(bordes));
            }

            if (Rejilla.AreaCubierta(b.Zona, Rectangulos) < b.Zona.Area - 1e-6)
            {
                throw new ArgumentException($"El elemento de borde «{b.Nombre}» se sale del concreto del muro.", nameof(bordes));
            }

            for (var j = 0; j < i; j++)
            {
                if (Interseccion(b.Zona, Bordes[j].Zona) > 1e-6)
                {
                    throw new ArgumentException($"Los elementos de borde «{Bordes[j].Nombre}» y «{b.Nombre}» se traslapan.", nameof(bordes));
                }
            }
        }

        Barras = GenerarBarras();
        Armada = new SeccionArmada(Forma, Barras.Select(b => b.Barra), concreto, acero);
    }

    /// <summary>Los paños.</summary>
    public IReadOnlyList<PanoDeMuro> Panos { get; }

    /// <summary>Los elementos de borde.</summary>
    public IReadOnlyList<ElementoDeBorde> Bordes { get; }

    /// <summary>El concreto.</summary>
    public MaterialConcreto Concreto { get; }

    /// <summary>El acero de refuerzo.</summary>
    public MaterialAcero Acero { get; }

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; }

    /// <summary>El concreto de cada paño (con las prolongaciones de los encuentros), en el orden de <see cref="Panos"/>.</summary>
    public IReadOnlyList<RectanguloEnPlanta> Rectangulos { get; }

    /// <summary>La forma de concreto (la unión de los paños).</summary>
    public SeccionDeConcreto Forma { get; }

    /// <summary>Las barras verticales: las de la malla y las de los elementos de borde.</summary>
    public IReadOnlyList<BarraDeMuro> Barras { get; }

    /// <summary>La sección armada completa, con los momentos referidos al centroide bruto.</summary>
    public SeccionArmada Armada { get; }

    /// <summary>Área bruta, Ag, cm².</summary>
    public double Ag => Forma.Area;

    /// <summary>Centroide de la sección bruta, cm: el punto de referencia de los momentos.</summary>
    public PuntoXY Centroide => Forma.Centroide;

    /// <summary>Área total del refuerzo vertical, cm².</summary>
    public double Ast => Armada.Ast;

    /// <summary>La longitud de la sección en una dirección (Lm de la amplificación y de los bordes), cm.</summary>
    public double Longitud(DireccionDelMuro d) => d == DireccionDelMuro.X ? Forma.AnchoX : Forma.AltoY;

    /// <summary>El menor espesor de los paños, cm.</summary>
    public double EspesorMinimo => Panos.Min(p => p.Espesor);

    /// <summary>Los índices de los paños paralelos a una dirección: los que resisten el cortante en su plano.</summary>
    public IReadOnlyList<int> PanosParalelos(DireccionDelMuro d) =>
        Enumerable.Range(0, Panos.Count).Where(i => Panos[i].Direccion == d).ToList();

    /// <summary>La longitud del concreto del paño a lo largo de su eje, con las prolongaciones de los encuentros, cm.</summary>
    public double LongitudDelPano(int i) => Rectangulos[i].Medida(Panos[i].Direccion);

    /// <summary>
    /// Acv del paño (notación): el espesor del alma por la longitud de la sección en la dirección de
    /// la fuerza cortante, cm².
    /// </summary>
    public double AcvDelPano(int i) => Panos[i].Espesor * LongitudDelPano(i);

    /// <summary>Acv de una dirección: la suma de la de los paños paralelos a ella, cm².</summary>
    public double Acv(DireccionDelMuro d) => PanosParalelos(d).Sum(AcvDelPano);

    /// <summary>
    /// La longitud total del muro al que pertenece el paño, Lm: la del concreto continuo de su recta,
    /// sumando los paños alineados con él aunque tengan otro espesor, cm. Es la que da Hm/Lm de αc.
    /// </summary>
    public double LongitudDeLaLinea(int i)
    {
        var p = Panos[i];
        var d = p.Direccion;
        var (lo, hi) = Extension(Rectangulos[i], d);
        var crece = true;

        while (crece)
        {
            crece = false;

            for (var j = 0; j < Panos.Count; j++)
            {
                if (j == i || Panos[j].Direccion != d || Math.Abs(Panos[j].Ordenada - p.Ordenada) > Tolerancia)
                {
                    continue;
                }

                var (a, b) = Extension(Rectangulos[j], d);

                if (a <= hi + Tolerancia && b >= lo - Tolerancia && (a < lo - 1e-9 || b > hi + 1e-9))
                {
                    (lo, hi) = (Math.Min(lo, a), Math.Max(hi, b));
                    crece = true;
                }
            }
        }

        return hi - lo;
    }

    /// <summary>Las barras de la malla de un paño.</summary>
    public IEnumerable<BarraDeMuro> BarrasDeMalla(int pano) => Barras.Where(b => b.Origen == OrigenDeBarra.Malla && b.Indice == pano);

    /// <summary>Las barras de un elemento de borde.</summary>
    public IEnumerable<BarraDeMuro> BarrasDeBorde(int borde) => Barras.Where(b => b.Origen == OrigenDeBarra.Borde && b.Indice == borde);

    /// <summary>
    /// La sección armada para la flexión en una dirección, con el ancho efectivo de los patines de
    /// 6.5.5.1.1.3 y 8.7.6.2: cada paño perpendicular que recibe almas de esa dirección cuenta hasta
    /// la menor de la mitad de la distancia libre al alma más cercana y 0.25 veces la altura del muro
    /// arriba de la sección, medida desde la cara del alma. Si ningún patín se recorta, es
    /// <see cref="Armada"/>.
    /// </summary>
    /// <param name="d">La dirección de la flexión: X para M3 (almas paralelas a x).</param>
    /// <param name="alturaArriba">La altura total del muro arriba de la sección en consideración, cm.</param>
    /// <param name="distanciaAlAlmaVecina">
    /// La distancia libre del paño de las almas de este muro al de las almas del muro vecino más
    /// cercano, cm (infinita si no se conoce o no hay).
    /// </param>
    /// <remarks>
    /// Los momentos se siguen refiriendo al centroide de la sección completa: es el punto en que
    /// ETABS reporta las fuerzas del pier, y cambiarlo cambiaría los momentos de la demanda.
    /// </remarks>
    public SeccionArmada ArmadaEfectiva(DireccionDelMuro d, double alturaArriba, double distanciaAlAlmaVecina = double.PositiveInfinity)
    {
        var permitidos = IntervalosEfectivos(d, alturaArriba, distanciaAlAlmaVecina);

        if (permitidos.Count == 0)
        {
            return Armada;
        }

        var clave = string.Join(";", permitidos.OrderBy(k => k.Key).Select(k =>
            k.Key.ToString(CultureInfo.InvariantCulture) + ":" + string.Join(",", k.Value.Select(v => string.Create(CultureInfo.InvariantCulture, $"{v.Desde:0.###}-{v.Hasta:0.###}")))));

        if (_efectivas.TryGetValue(clave, out var hecha))
        {
            return hecha;
        }

        bool Dentro(double x, double y)
        {
            for (var i = 0; i < Rectangulos.Count; i++)
            {
                if (!Rectangulos[i].Contiene(x, y, 0))
                {
                    continue;
                }

                if (!permitidos.TryGetValue(i, out var tramos))
                {
                    return true;
                }

                var s = Panos[i].Direccion == DireccionDelMuro.X ? x : y;

                if (tramos.Any(t => s >= t.Desde - 1e-9 && s <= t.Hasta + 1e-9))
                {
                    return true;
                }
            }

            return false;
        }

        var cortesX = new List<double>();
        var cortesY = new List<double>();

        foreach (var (i, tramos) in permitidos)
        {
            var destino = Panos[i].Direccion == DireccionDelMuro.X ? cortesX : cortesY;

            foreach (var t in tramos)
            {
                destino.Add(t.Desde);
                destino.Add(t.Hasta);
            }
        }

        var piezas = Rejilla.Union(Rectangulos, Dentro, cortesX, cortesY);
        var forma = new SeccionDeConcreto(piezas.Select(r => (IFiguraDeConcreto)PoligonoDeConcreto.Rectangulo(r.X0, r.Y0, r.X1, r.Y1)));
        var barras = Barras.Where(b => piezas.Any(r => r.Contiene(b.Barra.X, b.Barra.Y, 1e-6))).Select(b => b.Barra);
        var armada = new SeccionArmada(forma, barras, Concreto, Acero, referencia: Centroide);
        _efectivas[clave] = armada;
        return armada;
    }

    /// <summary>
    /// Los paños que trabajan como patín para la flexión en la dirección d y se recortan por su
    /// ancho efectivo: el tramo de su eje que sí cuenta. Vacío si ninguno se recorta.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<(double Desde, double Hasta)>> IntervalosEfectivos(
        DireccionDelMuro d, double alturaArriba, double distanciaAlAlmaVecina = double.PositiveInfinity)
    {
        var salida = new Dictionary<int, IReadOnlyList<(double Desde, double Hasta)>>();
        var cuarto = 0.25 * Math.Max(0, alturaArriba);

        for (var f = 0; f < Panos.Count; f++)
        {
            var patin = Panos[f];

            if (patin.Direccion == d)
            {
                continue;
            }

            var rp = Rectangulos[f];
            var (p0, p1) = Extension(rp, patin.Direccion);

            // Las almas de la dirección d que llegan al patín o lo cruzan: su eje cae dentro del
            // largo del patín y su concreto entra en la franja del patín.
            var almas = new List<(double Centro, double Mitad)>();

            for (var w = 0; w < Panos.Count; w++)
            {
                var alma = Panos[w];

                if (w == f || alma.Direccion != d)
                {
                    continue;
                }

                var rw = Rectangulos[w];
                var (w0, w1) = Extension(rw, d);
                var (f0, f1) = Franja(rp, patin.Direccion);
                var eje = alma.Ordenada;

                if (eje >= p0 - Tolerancia && eje <= p1 + Tolerancia && w0 <= f1 + Tolerancia && w1 >= f0 - Tolerancia)
                {
                    almas.Add((eje, alma.Espesor / 2));
                }
            }

            if (almas.Count == 0)
            {
                continue;
            }

            almas.Sort((a, b) => a.Centro.CompareTo(b.Centro));
            var tramos = new List<(double Desde, double Hasta)>();

            for (var k = 0; k < almas.Count; k++)
            {
                var (centro, mitad) = almas[k];
                var abajo = k > 0 ? ((centro - mitad) - (almas[k - 1].Centro + almas[k - 1].Mitad)) / 2 : distanciaAlAlmaVecina / 2;
                var arriba = k < almas.Count - 1 ? ((almas[k + 1].Centro - almas[k + 1].Mitad) - (centro + mitad)) / 2 : distanciaAlAlmaVecina / 2;
                var desde = centro - mitad - Math.Min(cuarto, Math.Max(0, abajo));
                var hasta = centro + mitad + Math.Min(cuarto, Math.Max(0, arriba));
                tramos.Add((Math.Max(p0, desde), Math.Min(p1, hasta)));
            }

            // Se juntan los que se tocan.
            var unidos = new List<(double Desde, double Hasta)>();

            foreach (var t in tramos.OrderBy(t => t.Desde))
            {
                if (unidos.Count > 0 && t.Desde <= unidos[^1].Hasta + 1e-9)
                {
                    unidos[^1] = (unidos[^1].Desde, Math.Max(unidos[^1].Hasta, t.Hasta));
                }
                else
                {
                    unidos.Add(t);
                }
            }

            var cubre = unidos.Count == 1 && unidos[0].Desde <= p0 + 1e-6 && unidos[0].Hasta >= p1 - 1e-6;

            if (!cubre)
            {
                salida[f] = unidos;
            }
        }

        return salida;
    }

    /// <summary>
    /// Una sección igual con otra malla y otros elementos de borde (para el diseño automático).
    /// </summary>
    public SeccionDeMuro Con(IEnumerable<PanoDeMuro>? panos = null, IEnumerable<ElementoDeBorde>? bordes = null) =>
        new(panos ?? Panos, bordes ?? Bordes, Concreto, Acero, Recubrimiento);

    /// <summary>
    /// Lo que mide la intersección de dos rectángulos, cm².
    /// </summary>
    internal static double Interseccion(RectanguloEnPlanta a, RectanguloEnPlanta b)
    {
        var w = Math.Min(a.X1, b.X1) - Math.Max(a.X0, b.X0);
        var h = Math.Min(a.Y1, b.Y1) - Math.Max(a.Y0, b.Y0);
        return w > 0 && h > 0 ? w * h : 0.0;
    }

    /// <summary>El tramo que ocupa un rectángulo a lo largo de una dirección, cm.</summary>
    internal static (double Desde, double Hasta) Extension(RectanguloEnPlanta r, DireccionDelMuro d) =>
        d == DireccionDelMuro.X ? (r.X0, r.X1) : (r.Y0, r.Y1);

    /// <summary>El tramo que ocupa un rectángulo en la dirección perpendicular a d (su franja), cm.</summary>
    internal static (double Desde, double Hasta) Franja(RectanguloEnPlanta r, DireccionDelMuro d) =>
        d == DireccionDelMuro.X ? (r.Y0, r.Y1) : (r.X0, r.X1);

    /// <summary>
    /// El concreto del paño: su eje, prolongado en cada extremo que llega al eje de otro paño no
    /// paralelo hasta la cara de ese paño, por su espesor.
    /// </summary>
    private RectanguloEnPlanta RectanguloDelPano(int i)
    {
        var p = Panos[i];
        double Prolongacion(PuntoXY extremo)
        {
            var e = 0.0;

            for (var j = 0; j < Panos.Count; j++)
            {
                var q = Panos[j];

                if (j == i || q.Direccion == p.Direccion)
                {
                    continue;
                }

                if (DistanciaAlSegmento(extremo, q.Inicio, q.Fin) <= Tolerancia)
                {
                    e = Math.Max(e, q.Espesor / 2);
                }
            }

            return e;
        }

        var e1 = Prolongacion(p.Inicio);
        var e2 = Prolongacion(p.Fin);
        var t = p.Espesor / 2;

        if (p.Direccion == DireccionDelMuro.X)
        {
            var (a, b, ea, eb) = p.Inicio.X <= p.Fin.X ? (p.Inicio.X, p.Fin.X, e1, e2) : (p.Fin.X, p.Inicio.X, e2, e1);
            return new RectanguloEnPlanta(a - ea, p.Ordenada - t, b + eb, p.Ordenada + t);
        }

        var (c, dd, ec, ed) = p.Inicio.Y <= p.Fin.Y ? (p.Inicio.Y, p.Fin.Y, e1, e2) : (p.Fin.Y, p.Inicio.Y, e2, e1);
        return new RectanguloEnPlanta(p.Ordenada - t, c - ec, p.Ordenada + t, dd + ed);
    }

    private static double DistanciaAlSegmento(PuntoXY p, PuntoXY a, PuntoXY b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var l2 = (dx * dx) + (dy * dy);
        var t = l2 <= 0 ? 0 : Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / l2, 0, 1);
        var x = a.X + (t * dx) - p.X;
        var y = a.Y + (t * dy) - p.Y;
        return Math.Sqrt((x * x) + (y * y));
    }

    /// <summary>Genera las barras de los elementos de borde y de la malla.</summary>
    private List<BarraDeMuro> GenerarBarras()
    {
        var salida = new List<BarraDeMuro>();

        // Elementos de borde: barras en el perímetro del núcleo.
        for (var k = 0; k < Bordes.Count; k++)
        {
            var b = Bordes[k];
            var inset = Recubrimiento + (b.ConEstribos ? b.Estribo.DiametroCm : 0) + (b.VarillaLongitudinal.DiametroCm / 2);
            var xs = Repartir(b.Zona.X0 + inset, b.Zona.X1 - inset, b.BarrasEnX);
            var ys = Repartir(b.Zona.Y0 + inset, b.Zona.Y1 - inset, b.BarrasEnY);

            for (var j = 0; j < ys.Count; j++)
            {
                for (var i = 0; i < xs.Count; i++)
                {
                    var perimetro = j == 0 || j == ys.Count - 1 || i == 0 || i == xs.Count - 1;

                    if (perimetro)
                    {
                        salida.Add(new BarraDeMuro(BarraDeSeccion.De(b.VarillaLongitudinal, xs[i], ys[j]), b.VarillaLongitudinal, OrigenDeBarra.Borde, k));
                    }
                }
            }
        }

        // La malla de cada paño en sus tramos libres.
        for (var i = 0; i < Panos.Count; i++)
        {
            var p = Panos[i];
            var m = p.Malla;
            var d = p.Direccion;
            var r = Rectangulos[i];
            var (s0, s1) = Extension(r, d);
            var (f0, f1) = Franja(r, d);

            // Lo que ocupan los elementos de borde y los paños no paralelos que cruzan la franja.
            var ocupados = new List<(double, double)>();

            foreach (var b in Bordes)
            {
                var (b0, b1) = Franja(b.Zona, d);

                if (Math.Min(b1, f1) - Math.Max(b0, f0) > 0.5)
                {
                    ocupados.Add(Extension(b.Zona, d));
                }
            }

            for (var j = 0; j < Panos.Count; j++)
            {
                if (j == i || Panos[j].Direccion == d)
                {
                    continue;
                }

                var (q0, q1) = Franja(Rectangulos[j], d);

                if (Math.Min(q1, f1) - Math.Max(q0, f0) > 0.5)
                {
                    var (e0, e1) = Extension(Rectangulos[j], d);

                    if (Math.Min(e1, s1) - Math.Max(e0, s0) > 1e-9 && !DuenoDelEncuentro(i, j))
                    {
                        ocupados.Add((e0, e1));
                    }
                }
            }

            var cv = Recubrimiento + m.Horizontal.DiametroCm + (m.Vertical.DiametroCm / 2);
            var offsets = m.Capas >= 2 ? new[] { -((p.Espesor / 2) - cv), (p.Espesor / 2) - cv } : new[] { 0.0 };

            foreach (var (a, b, aLibre, bLibre) in TramosLibres(s0, s1, ocupados, i))
            {
                foreach (var s in PosicionesDeMalla(a, b, aLibre, bLibre, cv, m.SeparacionVertical))
                {
                    foreach (var o in offsets)
                    {
                        var (x, y) = d == DireccionDelMuro.X ? (s, p.Ordenada + o) : (p.Ordenada + o, s);
                        salida.Add(new BarraDeMuro(BarraDeSeccion.De(m.Vertical, x, y), m.Vertical, OrigenDeBarra.Malla, i));
                    }
                }
            }
        }

        return salida;
    }

    /// <summary>
    /// ¿La malla del paño i pasa por su encuentro con el paño j? En un encuentro en T pasa la del
    /// paño que sigue de largo; en una esquina (los dos terminan ahí) o en un cruce (ninguno
    /// termina), la del de menor índice. Así el cuadrado común lleva las barras de un solo paño.
    /// </summary>
    private bool DuenoDelEncuentro(int i, int j)
    {
        bool EnSuPunta(int a, int b)
        {
            var d = Panos[a].Direccion;
            var (s0, s1) = Extension(Rectangulos[a], d);
            var (e0, e1) = Extension(Rectangulos[b], d);
            return e0 <= s0 + 1e-6 || e1 >= s1 - 1e-6;
        }

        var puntaI = EnSuPunta(i, j);
        var puntaJ = EnSuPunta(j, i);
        return puntaI == puntaJ ? i < j : puntaJ;
    }

    /// <summary>
    /// Los tramos libres [a, b] de un paño y si cada extremo es una orilla libre del concreto (donde
    /// va una barra al recubrimiento) o un borde ocupado (elemento de borde, encuentro o paño
    /// alineado que continúa).
    /// </summary>
    private IEnumerable<(double A, double B, bool ALibre, bool BLibre)> TramosLibres(double s0, double s1, List<(double, double)> ocupados, int pano)
    {
        var lista = ocupados.Select(o => (Math.Max(o.Item1, s0), Math.Min(o.Item2, s1))).Where(o => o.Item2 > o.Item1 + 1e-9).OrderBy(o => o.Item1).ToList();
        var cursor = s0;
        var libres = new List<(double, double)>();

        foreach (var (a, b) in lista)
        {
            if (a > cursor + 1e-6)
            {
                libres.Add((cursor, a));
            }

            cursor = Math.Max(cursor, b);
        }

        if (s1 > cursor + 1e-6)
        {
            libres.Add((cursor, s1));
        }

        var p = Panos[pano];

        // Una orilla es libre si a medio centímetro afuera ya no hay concreto de otro paño.
        bool Orilla(double s, double haciaAfuera)
        {
            var (x, y) = p.Direccion == DireccionDelMuro.X ? (s + (0.5 * haciaAfuera), p.Ordenada) : (p.Ordenada, s + (0.5 * haciaAfuera));
            return !Rectangulos.Where((_, j) => j != pano).Any(q => q.Contiene(x, y, 0));
        }

        foreach (var (a, b) in libres)
        {
            var aLibre = Math.Abs(a - s0) < 1e-6 && Orilla(s0, -1);
            var bLibre = Math.Abs(b - s1) < 1e-6 && Orilla(s1, 1);
            yield return (a, b, aLibre, bLibre);
        }
    }

    /// <summary>
    /// Las posiciones de las verticales de la malla en un tramo libre [a, b], a una separación que no
    /// pasa de s: con barra al recubrimiento junto a una orilla libre y a media separación de un borde
    /// ocupado.
    /// </summary>
    internal static List<double> PosicionesDeMalla(double a, double b, bool aLibre, bool bLibre, double alRecubrimiento, double s)
    {
        var pa = aLibre ? a + alRecubrimiento : a;
        var pb = bLibre ? b - alRecubrimiento : b;
        var largo = pb - pa;
        var salida = new List<double>();

        if (largo <= 1e-6)
        {
            if (aLibre || bLibre)
            {
                salida.Add((a + b) / 2);
            }

            return salida;
        }

        if (aLibre && bLibre)
        {
            var n = Math.Max(1, (int)Math.Ceiling((largo / s) - 1e-9));

            for (var k = 0; k <= n; k++)
            {
                salida.Add(pa + (largo * k / n));
            }
        }
        else if (aLibre || bLibre)
        {
            // Una barra en la orilla y las demás a Δ, con la última a Δ/2 del borde ocupado.
            var n = Math.Max(1, (int)Math.Ceiling((largo / s) + 0.5 - 1e-9));
            var paso = largo / (n - 0.5);

            for (var k = 0; k < n; k++)
            {
                salida.Add(aLibre ? pa + (k * paso) : pb - (k * paso));
            }

            salida.Sort();
        }
        else
        {
            // Entre dos bordes ocupados muy juntos no se mete una barra: las de los bordes ya quedan a menos de s.
            if (largo < 0.5 * s)
            {
                return salida;
            }

            var n = Math.Max(1, (int)Math.Ceiling((largo / s) - 1e-9));
            var paso = largo / n;

            for (var k = 0; k < n; k++)
            {
                salida.Add(pa + ((k + 0.5) * paso));
            }
        }

        return salida;
    }

    /// <summary>n posiciones repartidas por igual de a a b (con los extremos).</summary>
    internal static List<double> Repartir(double a, double b, int n)
    {
        n = Math.Max(2, n);
        return Enumerable.Range(0, n).Select(k => a + ((b - a) * k / (n - 1))).ToList();
    }
}

/// <summary>
/// Uniones y áreas de rectángulos paralelos a los ejes sobre una rejilla con todos sus bordes: la
/// unión sale exacta y en rectángulos que no se traslapan.
/// </summary>
internal static class Rejilla
{
    /// <summary>La unión de los rectángulos, como rectángulos sin traslapes.</summary>
    public static List<RectanguloEnPlanta> Union(IReadOnlyList<RectanguloEnPlanta> rects) =>
        Union(rects, (x, y) => rects.Any(r => r.Contiene(x, y, 0)), null, null);

    /// <summary>
    /// Las celdas de la rejilla de los rectángulos (más los cortes extra) cuyo centro cumple el
    /// predicado, juntadas en rectángulos: primero por renglones y luego los renglones iguales.
    /// </summary>
    public static List<RectanguloEnPlanta> Union(
        IReadOnlyList<RectanguloEnPlanta> rects, Func<double, double, bool> dentro, IEnumerable<double>? cortesX, IEnumerable<double>? cortesY)
    {
        var xs = Unicos(rects.SelectMany(r => new[] { r.X0, r.X1 }).Concat(cortesX ?? Enumerable.Empty<double>()));
        var ys = Unicos(rects.SelectMany(r => new[] { r.Y0, r.Y1 }).Concat(cortesY ?? Enumerable.Empty<double>()));
        var tiras = new List<RectanguloEnPlanta>();

        for (var j = 0; j + 1 < ys.Count; j++)
        {
            var yc = (ys[j] + ys[j + 1]) / 2;
            var i = 0;

            while (i + 1 < xs.Count)
            {
                if (!dentro((xs[i] + xs[i + 1]) / 2, yc))
                {
                    i++;
                    continue;
                }

                var k = i;

                while (k + 1 < xs.Count - 1 && dentro((xs[k + 1] + xs[k + 2]) / 2, yc))
                {
                    k++;
                }

                tiras.Add(new RectanguloEnPlanta(xs[i], ys[j], xs[k + 1], ys[j + 1]));
                i = k + 1;
            }
        }

        // Se juntan en vertical las tiras con el mismo ancho que se tocan.
        var salida = new List<RectanguloEnPlanta>();

        foreach (var t in tiras.OrderBy(t => t.X0).ThenBy(t => t.X1).ThenBy(t => t.Y0))
        {
            var k = salida.FindIndex(s => Math.Abs(s.X0 - t.X0) < 1e-9 && Math.Abs(s.X1 - t.X1) < 1e-9 && Math.Abs(s.Y1 - t.Y0) < 1e-9);

            if (k >= 0)
            {
                salida[k] = salida[k] with { Y1 = t.Y1 };
            }
            else
            {
                salida.Add(t);
            }
        }

        return salida;
    }

    /// <summary>El área de <paramref name="zona"/> que cubren los rectángulos, cm².</summary>
    public static double AreaCubierta(RectanguloEnPlanta zona, IReadOnlyList<RectanguloEnPlanta> rects)
    {
        var todos = rects.Append(zona).ToList();
        return Union(todos, (x, y) => zona.Contiene(x, y, 0) && rects.Any(r => r.Contiene(x, y, 0)), null, null).Sum(r => r.Area);
    }

    /// <summary>El área de las celdas que cumplen el predicado, sobre la rejilla de los rectángulos y los cortes, cm².</summary>
    public static double Area(IReadOnlyList<RectanguloEnPlanta> rects, Func<double, double, bool> dentro, IEnumerable<double>? cortesX = null, IEnumerable<double>? cortesY = null) =>
        Union(rects, dentro, cortesX, cortesY).Sum(r => r.Area);

    private static List<double> Unicos(IEnumerable<double> valores)
    {
        var lista = valores.Where(double.IsFinite).OrderBy(v => v).ToList();
        var salida = new List<double>();

        foreach (var v in lista)
        {
            if (salida.Count == 0 || v - salida[^1] > 1e-7)
            {
                salida.Add(v);
            }
        }

        return salida;
    }
}
