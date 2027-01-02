using System.Globalization;

namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  EL REFUERZO TRANSVERSAL DE UNA COLUMNA: ESTRIBOS, GRAPAS Y ZUNCHOS (NTC-Concreto 2023, 14.7,
//  6.4.4.4, 7.4.4.2, 8.4.5)
//
//  Lo que se coloca y lo que de ahí sale para las revisiones:
//    - las RAMAS en cada dirección: un estribo perimetral da dos ramas paralelas a x y dos a y;
//      cada grapa suma una. Las ramas paralelas a x resisten el cortante Vx y confinan la
//      dimensión del núcleo medida en y (bc es perpendicular a las ramas, tabla 8.4.5.4);
//    - las BARRAS SOPORTADAS por una esquina de estribo o un gancho de grapa (14.7.3.4), con las
//      que se miden hx (la separación entre barras soportadas alrededor del perímetro) y la
//      distancia libre de cada barra sin soporte a una soportada;
//    - en la T y la L, un estribo cerrado por brazo (como lo dibuja el programa original), y el
//      confinamiento se revisa brazo por brazo con su propio bc y sus propias ramas, del lado de la
//      seguridad: no se cuentan las ramas del estribo del otro brazo que cruzan el encuentro.
//
//  En la rectangular, las grapas se reparten parejas y simétricas entre las barras intermedias de
//  cada cara (ReglasDeColumnas.IntermediasSoportadas): una grapa paralela a y une una barra de la
//  cara de abajo con la de arriba y soporta las dos.
//
//  Adaptado de motor/columnas/estribos.py (ramas y Ash por dirección) y
//  motor/columnas/verificaciones.py (soporte lateral, hx) de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la
//  NTC-Concreto 2023.
// ============================================================================

/// <summary>El refuerzo transversal de una columna: el que se revisa o el que propone el diseño.</summary>
public sealed class RefuerzoTransversal
{
    /// <summary>La varilla del estribo (o del zuncho).</summary>
    public VarillaCorrugada Estribo { get; init; } = CatalogoVarillas.Numero(3);

    /// <summary>La varilla de las grapas; si no se da, la del estribo (6.4.4.4.2.6.c: no mayor que la del estribo).</summary>
    public VarillaCorrugada? Grapa { get; init; }

    /// <summary>
    /// Columna rectangular: grapas paralelas a x, que cruzan la sección de una cara lateral a la
    /// otra y soportan barras intermedias de las caras de alto h.
    /// </summary>
    public int GrapasParalelasAX { get; init; }

    /// <summary>Columna rectangular: grapas paralelas a y, que soportan barras intermedias de las caras de ancho b.</summary>
    public int GrapasParalelasAY { get; init; }

    /// <summary>Columna circular: refuerzo helicoidal (zuncho) según 14.7.4; si no, estribos circulares.</summary>
    public bool Zuncho { get; init; }

    /// <summary>Separación en la zona confinada (so), cm; en el zuncho, el paso.</summary>
    public double SeparacionConfinada { get; init; }

    /// <summary>Separación fuera de la zona confinada, cm.</summary>
    public double SeparacionCentral { get; init; }

    /// <summary>Longitud de la zona confinada en cada extremo, lo, cm.</summary>
    public double LongitudConfinada { get; init; }

    /// <summary>Separación dentro del nudo, cm; 0 para usar la de la zona confinada.</summary>
    public double SeparacionEnNudo { get; init; }

    /// <summary>
    /// Separación a lo largo del traslape del refuerzo longitudinal, cm; 0 para usar la central. En
    /// alta la zona del traslape va confinada como lo (8.4.4.5).
    /// </summary>
    public double SeparacionEnTraslape { get; init; }

    /// <summary>La varilla de las grapas que se usa.</summary>
    public VarillaCorrugada GrapaUsada => Grapa ?? Estribo;

    /// <summary>La separación dentro del nudo que se usa, cm.</summary>
    public double SeparacionEnNudoUsada => SeparacionEnNudo > 0 ? SeparacionEnNudo : SeparacionConfinada;

    /// <summary>La separación a lo largo del traslape que se usa, cm.</summary>
    public double SeparacionEnTraslapeUsada => SeparacionEnTraslape > 0 ? SeparacionEnTraslape : SeparacionCentral;

    /// <summary>Las separaciones como las captura CadLink: «so-s-so» en cm.</summary>
    public string Separaciones => string.Create(CultureInfo.InvariantCulture,
        $"{SeparacionConfinada:0.#}-{SeparacionCentral:0.#}-{SeparacionConfinada:0.#}");
}

/// <summary>El confinamiento de un brazo: su núcleo y el área de las ramas en cada dirección.</summary>
/// <param name="Brazo">El rectángulo del brazo.</param>
/// <param name="Nucleo">Su núcleo, a los paños exteriores del estribo.</param>
/// <param name="AreaRamasX">Área de las ramas paralelas a x en una separación, cm².</param>
/// <param name="AreaRamasY">Área de las ramas paralelas a y, cm².</param>
public sealed record BrazoConfinado(BrazoDeSeccion Brazo, BrazoDeSeccion Nucleo, double AreaRamasX, double AreaRamasY)
{
    /// <summary>bc de las ramas paralelas a x: el núcleo medido en y, cm.</summary>
    public double BcRamasX => Nucleo.Alto;

    /// <summary>bc de las ramas paralelas a y: el núcleo medido en x, cm.</summary>
    public double BcRamasY => Nucleo.Ancho;
}

/// <summary>Lo que resulta de poner un refuerzo transversal en un armado: ramas, soporte lateral y hx.</summary>
public sealed class ArregloTransversal
{
    private ArregloTransversal(
        IReadOnlyList<int> soportadas, double hx, double libreMaxima, bool alternas, int barrasEnCaras, IReadOnlyList<BrazoConfinado> brazos,
        double areaCortanteX, double areaCortanteY)
    {
        Soportadas = soportadas;
        Hx = hx;
        LibreMaxima = libreMaxima;
        AlternasSoportadas = alternas;
        BarrasEnElPerimetro = barrasEnCaras;
        Brazos = brazos;
        AreaParaCortanteX = areaCortanteX;
        AreaParaCortanteY = areaCortanteY;
    }

    /// <summary>Índices de las barras con soporte lateral (esquina de estribo o gancho de grapa).</summary>
    public IReadOnlyList<int> Soportadas { get; }

    /// <summary>hx: la mayor separación entre centros de barras soportadas consecutivas de una cara, cm (0 en la circular).</summary>
    public double Hx { get; }

    /// <summary>La mayor distancia libre de una barra sin soporte a la soportada más cercana de cada lado, cm (14.7.3.4.b).</summary>
    public double LibreMaxima { get; }

    /// <summary>¿Hay soporte en cada esquina y en barras alternadas, sin dos barras seguidas sin soporte? (14.7.3.4.a)</summary>
    public bool AlternasSoportadas { get; }

    /// <summary>Número de barras del perímetro.</summary>
    public int BarrasEnElPerimetro { get; }

    /// <summary>¿Todas las barras del perímetro tienen soporte? (6.4.4.4.2.6.f, 7.4.4.2.4.f, 8.4.5.2.f)</summary>
    public bool TodasSoportadas => Soportadas.Count >= BarrasEnElPerimetro;

    /// <summary>nl de la ec. 8.4.5.4.b: barras del perímetro soportadas.</summary>
    public int Nl => Soportadas.Count;

    /// <summary>Los brazos con su confinamiento (uno en la rectangular, dos en la T y la L, ninguno en la circular).</summary>
    public IReadOnlyList<BrazoConfinado> Brazos { get; }

    /// <summary>Av para el cortante en x: las ramas paralelas a x del brazo que resiste ese cortante, cm².</summary>
    public double AreaParaCortanteX { get; }

    /// <summary>Av para el cortante en y, cm².</summary>
    public double AreaParaCortanteY { get; }

    /// <summary>Calcula el arreglo.</summary>
    public static ArregloTransversal De(ArmadoDeColumna armado, RefuerzoTransversal t)
    {
        var ae = t.Estribo.AreaCm2;
        var ag = t.GrapaUsada.AreaCm2;
        var barras = armado.Seccion.Barras;

        if (armado.Forma == FormaDeColumna.Circular)
        {
            // Estribo circular o zuncho: abraza todas las barras; para cortante cuentan dos ramas
            // (5.5.2.3.c y d: bw = D, d = 0.8D).
            var todas = Enumerable.Range(0, barras.Count).ToList();
            return new ArregloTransversal(todas, 0, 0, true, barras.Count, Array.Empty<BrazoConfinado>(), 2 * ae, 2 * ae);
        }

        var soportadas = new SortedSet<int>(armado.BarrasFijas);
        var brazos = new List<BrazoConfinado>();

        if (armado.Forma == FormaDeColumna.Rectangular)
        {
            var caras = armado.Caras;

            // Caras 0 y 2 son las de ancho b (paralelas a x): las soportan las grapas paralelas a y.
            foreach (var (cara, grapas) in new[] { (caras[0], t.GrapasParalelasAY), (caras[2], t.GrapasParalelasAY), (caras[1], t.GrapasParalelasAX), (caras[3], t.GrapasParalelasAX) })
            {
                var intermedias = cara.Barras.Skip(1).Take(cara.Barras.Count - 2).ToList();

                foreach (var k in ReglasDeColumnas.IntermediasSoportadas(intermedias.Count, grapas))
                {
                    soportadas.Add(intermedias[k]);
                }
            }

            var brazo = armado.Brazos[0];
            var areaX = (2 * ae) + (Math.Min(t.GrapasParalelasAX, armado.IntermediasEnCaraY) * ag);
            var areaY = (2 * ae) + (Math.Min(t.GrapasParalelasAY, armado.IntermediasEnCaraX) * ag);
            brazos.Add(new BrazoConfinado(brazo, armado.NucleoDe(brazo), areaX, areaY));
        }
        else
        {
            brazos.AddRange(armado.Brazos.Select(b => new BrazoConfinado(b, armado.NucleoDe(b), 2 * ae, 2 * ae)));
        }

        // hx, distancia libre y alternancia, cara por cara.
        double hx = 0, libre = 0;
        var alternas = true;

        foreach (var cara in armado.Caras)
        {
            var lista = cara.Barras;
            var ultima = -1;

            for (var i = 0; i < lista.Count; i++)
            {
                if (!soportadas.Contains(lista[i]))
                {
                    if (i > 0 && !soportadas.Contains(lista[i - 1]))
                    {
                        alternas = false;
                    }

                    // La soportada más cercana de cada lado, a lo largo de la cara.
                    var antes = Enumerable.Range(0, i).Reverse().FirstOrDefault(j => soportadas.Contains(lista[j]), -1);
                    var despues = Enumerable.Range(i + 1, lista.Count - i - 1).FirstOrDefault(j => soportadas.Contains(lista[j]), -1);

                    foreach (var j in new[] { antes, despues }.Where(j => j >= 0))
                    {
                        libre = Math.Max(libre, Distancia(barras[lista[i]], barras[lista[j]]) - ((barras[lista[i]].Diametro + barras[lista[j]].Diametro) / 2));
                    }

                    continue;
                }

                if (ultima >= 0)
                {
                    hx = Math.Max(hx, Distancia(barras[lista[ultima]], barras[lista[i]]));
                }

                ultima = i;
            }
        }

        var perimetro = armado.Caras.SelectMany(c => c.Barras).Distinct().Count();
        var corteX = brazos.MaxBy(b => b.Brazo.Ancho);
        var corteY = brazos.MaxBy(b => b.Brazo.Alto);
        return new ArregloTransversal(soportadas.ToList(), hx, libre, alternas, perimetro, brazos,
            corteX?.AreaRamasX ?? 0, corteY?.AreaRamasY ?? 0);
    }

    private static double Distancia(BarraDeSeccion a, BarraDeSeccion b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}
