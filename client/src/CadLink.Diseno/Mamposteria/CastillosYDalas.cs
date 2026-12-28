using CadLink.Diseno.Concreto;
using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  CASTILLOS Y DALAS (NTC-Mampostería 2023, 6.2, con el detallado de 4.2 y el anclaje de 4.1.16)
//
//  Qué revisa de un castillo o una dala:
//    - dimensiones mínimas (6.2.1.1.b, 6.2.1.2.b; 12.4.2.1 y 12.4.2.2 en Tipo II) y f'c ≥ 200 (6.2.1.3.1);
//    - refuerzo longitudinal: al menos cuatro barras y As ≥ 0.2(f'c/fy)bc·hc (6.2.2.2), barra no mayor
//      que un sexto de la menor dimensión (4.2.2.1.2), separación libre (4.2.3.1) y recubrimientos (4.2.4.1);
//    - la tensión del puntal de compresión de la mampostería (6.2.2.1), que la norma pide resistir pero
//      no cuantifica (ver TensionEnCastillo);
//    - estribos: Asc ≥ 1 000s/(fy·hc) (6.2.2.3), s ≤ 1.5t y 20 cm, y en los extremos de los castillos
//      s ≤ hc/2 en una longitud H0 = máx(H/6, 40 cm) (6.2.3.2);
//    - longitudes de desarrollo, traslapes y anclajes con el capítulo 14 de la NTC-Concreto (4.2.6.1.2,
//      4.2.7.3), con el aumento de 20db de 4.2.7.5.3 y el empotramiento en cimientos de 4.1.16.5.
//
//  Y propone un armado que CadLink pueda dibujar: número de barras iguales y su número, estribo y
//  separaciones. El algoritmo de selección (el menor acero que cubre lo requerido entre 4, 6 y 8 barras)
//  y el reparto de castillos intermedios vienen del programa original; los límites, de la NTC.
//
//  Lo que se quitó del original: la tabla 11 de la E.070 (fuerzas Vc, T y C de las columnas de
//  confinamiento con el factor Vm1/Ve1), el núcleo confinado An y las separaciones s1 a s4 de la E.070,
//  el «Ts = V·Lm/(2L)» de la viga solera y el As mínimo de 0.1f'c·Ac/fy. Nada de eso existe en la NTC.
//
//  Adaptado de motor/albanileria/diseno.py y motor/albanileria_engine.py de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Mampostería 2023.
// ============================================================================

/// <summary>Castillo (elemento vertical) o dala (horizontal).</summary>
public enum TipoDeConfinante
{
    /// <summary>Elemento vertical de concreto reforzado que confina al muro (6.2.1.1).</summary>
    Castillo,

    /// <summary>Elemento horizontal: de desplante, de cerramiento o intermedia (6.2.1.2).</summary>
    Dala
}

/// <summary>
/// La sección de un castillo o una dala con su refuerzo. Las barras van en pares a lo ancho, bc, y en
/// capas a lo largo del peralte, hc: cuatro barras son dos capas de dos.
/// </summary>
/// <param name="Bc">Dimensión perpendicular al plano del muro, cm (notación de la norma).</param>
/// <param name="Hc">Dimensión paralela al plano del muro: el peralte del castillo a lo largo del muro o el de la dala, cm.</param>
/// <param name="Separacion">s, separación de los estribos fuera de los extremos, cm.</param>
/// <param name="SeparacionEnExtremos">La de los extremos del castillo (6.2.3.2); 0 si es la misma que <paramref name="Separacion"/>.</param>
/// <param name="Recubrimiento">Recubrimiento libre de los estribos, cm (el de las barras es este más el estribo).</param>
/// <param name="FyEstribo">fy del estribo: 2 100 kg/cm² es el mínimo del alambrón (2.7.6).</param>
/// <param name="Interno">Colado dentro de piezas huecas (castillo interior o dala en piezas en U); si no, es externo y no puede ser más angosto que el muro.</param>
/// <param name="EnEsquina">Compartido por dos muros ortogonales: los 15 cm solo se piden en una dirección (6.2.1.1.b).</param>
/// <param name="EspesorDeLosaLigada">Dala ligada a una losa de concreto de al menos 10 cm: puede tener el peralte de la losa (6.2.1.2.b).</param>
public sealed record SeccionDeConfinante(
    TipoDeConfinante Tipo, double Bc, double Hc, int NumeroDeBarras, VarillaCorrugada VarillaLongitudinal,
    VarillaCorrugada Estribo, double Separacion, double SeparacionEnExtremos = 0.0, double Recubrimiento = 1.5,
    double FyEstribo = 2100.0, bool Interno = false, bool EnEsquina = false, double EspesorDeLosaLigada = 0.0)
{
    /// <summary>As, el área de las barras longitudinales, cm².</summary>
    public double AreaLongitudinal => NumeroDeBarras * VarillaLongitudinal.AreaCm2;

    /// <summary>Asc, el área de las dos ramas del estribo (comentario a 6.2.2.3), cm².</summary>
    public double AreaDeEstribo => 2.0 * Estribo.AreaCm2;

    /// <summary>La separación de los estribos en los extremos del castillo, cm.</summary>
    public double SeparacionExtrema => SeparacionEnExtremos > 0 ? SeparacionEnExtremos : Separacion;

    /// <summary>Recubrimiento libre de las barras longitudinales, cm.</summary>
    public double RecubrimientoDeBarras => Recubrimiento + Estribo.DiametroCm;

    /// <summary>Número de capas a lo largo de hc: las barras van de dos en dos (con un número impar, la capa de en medio lleva una).</summary>
    public int Capas => Math.Max(1, (NumeroDeBarras + 1) / 2);

    /// <summary>
    /// Las capas de acero a lo largo de hc, con su profundidad medida desde una cara del elemento, cm. Las
    /// usa el método general de flexocompresión del muro y el dibujo.
    /// </summary>
    public IReadOnlyList<CapaDeAcero> CapasDeAcero
    {
        get
        {
            var borde = RecubrimientoDeBarras + (VarillaLongitudinal.DiametroCm / 2.0);
            var capas = new List<CapaDeAcero>();

            if (Capas == 1)
            {
                capas.Add(new CapaDeAcero(AreaLongitudinal, Hc / 2.0));
                return capas;
            }

            var paso = (Hc - (2.0 * borde)) / (Capas - 1);
            var restantes = NumeroDeBarras;

            for (var i = 0; i < Capas; i++)
            {
                // Con barras impares la capa central lleva una sola: así sale simétrico.
                var enCapa = (NumeroDeBarras % 2 == 1 && i == Capas / 2) ? 1 : Math.Min(2, restantes);
                restantes -= enCapa;
                capas.Add(new CapaDeAcero(enCapa * VarillaLongitudinal.AreaCm2, borde + (i * paso)));
            }

            return capas;
        }
    }

    /// <summary>La separación libre entre las dos barras de una capa, a lo ancho bc, cm.</summary>
    public double SeparacionLibreTransversal => Bc - (2.0 * RecubrimientoDeBarras) - (2.0 * VarillaLongitudinal.DiametroCm);

    /// <summary>La separación libre entre capas a lo largo de hc, cm; infinita con una sola capa.</summary>
    public double SeparacionLibreEntreCapas => Capas < 2
        ? double.PositiveInfinity
        : ((Hc - (2.0 * RecubrimientoDeBarras) - VarillaLongitudinal.DiametroCm) / (Capas - 1)) - VarillaLongitudinal.DiametroCm;

    /// <summary>Como se escribe en el plano: «4#3, E#2 @ 20 cm».</summary>
    public string Descripcion => Invariant(
        $"{NumeroDeBarras}{VarillaLongitudinal.Nombre}, E{Estribo.Nombre} @ {Separacion:0.#} cm")
        + (SeparacionEnExtremos > 0 && Math.Abs(SeparacionEnExtremos - Separacion) > 1e-9
            ? Invariant($" (@ {SeparacionEnExtremos:0.#} cm en los extremos)")
            : string.Empty);
}

/// <summary>Dónde y cómo trabaja un castillo o una dala: lo que pide su revisión además de la sección.</summary>
/// <param name="EspesorDelMuro">t, espesor de la mampostería del muro que confina, cm.</param>
/// <param name="AlturaLibre">H, altura libre del muro, cm: da H0 = máx(H/6, 40 cm) en los castillos (6.2.3.2).</param>
/// <param name="TensionDelPuntal">La tensión que le deja el puntal de compresión de la mampostería, kg (6.2.2.1); ver <see cref="DisenoDeConfinantes.TensionEnCastillo"/>.</param>
/// <param name="PrimerNivel">En el primer nivel de mampostería los traslapes van solo en el tercio medio (4.2.7.5.2).</param>
/// <param name="TraslapaTodasLasBarras">Más del 50 % del refuerzo se traslapa en una misma sección: el traslape crece 20db (4.2.7.5.3).</param>
/// <param name="AnclajeDisponible">Longitud de empotramiento del castillo en la cimentación, cm; 0 si no se revisa (4.1.16.3).</param>
/// <param name="CimientoDePiedra">El castillo se empotra en un cimiento de piedra: al menos 40 cm y Ldh (4.1.16.5, 9.4.4).</param>
public sealed record UsoDelConfinante(
    double EspesorDelMuro, double AlturaLibre = 0.0, TipoDeEstructura Estructura = TipoDeEstructura.TipoI,
    double TensionDelPuntal = 0.0, bool PrimerNivel = false, bool TraslapaTodasLasBarras = true,
    double AnclajeDisponible = 0.0, bool CimientoDePiedra = false);

/// <summary>Lo que sale de revisar un castillo o una dala.</summary>
public sealed class ResultadoDeConfinante : ResultadoDeRevision
{
    /// <summary>La sección revisada.</summary>
    public required SeccionDeConfinante Seccion { get; init; }

    /// <summary>0.2(f'c/fy)bc·hc (ec. 6.2.3.2 del texto, inciso 6.2.2.2), cm².</summary>
    public double AceroMinimo { get; init; }

    /// <summary>El acero que pide la tensión del puntal, T/(FR·fy), cm².</summary>
    public double AceroPorPuntal { get; init; }

    /// <summary>1 000s/(fy·hc) con la separación de la sección (ec. 6.2.3.3 del texto, inciso 6.2.2.3), cm².</summary>
    public double EstriboMinimo { get; init; }

    /// <summary>La separación máxima de estribos, mín(1.5t, 20 cm), cm.</summary>
    public double SeparacionMaxima { get; init; }

    /// <summary>hc/2 en los extremos de los castillos (6.2.3.2); 0 si no aplica (dalas y estructuras Tipo II).</summary>
    public double SeparacionMaximaEnExtremos { get; init; }

    /// <summary>H0 = máx(H/6, 40 cm), la longitud de cada extremo del castillo con estribos a hc/2 (6.2.3.2); 0 si no aplica.</summary>
    public double LongitudEnExtremos { get; init; }

    /// <summary>Ld a tensión de las barras longitudinales (NTC-Concreto 14.4.2), cm.</summary>
    public double LongitudDeDesarrollo { get; init; }

    /// <summary>El traslape de las barras longitudinales (NTC-Concreto 14.5 y 4.2.7.5.3), cm.</summary>
    public double LongitudDeTraslape { get; init; }

    /// <summary>Ldh de las barras con doblez estándar (NTC-Concreto 14.4.3), cm.</summary>
    public double LongitudConGancho { get; init; }

    /// <summary>El tramo recto después del doblez de 135° del estribo: máx(6db, 3.5 cm) (4.2.5.4), cm.</summary>
    public double GanchoDeEstribo { get; init; }
}

/// <summary>
/// El armado propuesto de un castillo o una dala, listo para dibujar: la sección (barras, estribos y
/// separaciones) y las longitudes de detallado.
/// </summary>
/// <param name="LongitudEnExtremos">H0 redondeada al centímetro: el tramo de cada extremo del castillo con estribos a la separación extrema.</param>
/// <param name="Suficiente">Falso si ninguna combinación de barras que cabe cubre el acero requerido: hay que agrandar la sección.</param>
/// <param name="AceroRequerido">El As que pidió el diseño: el mayor del mínimo de 6.2.2.2 y el del puntal, cm².</param>
/// <param name="LongitudDeDesarrollo">Ld a tensión de las barras, cm.</param>
/// <param name="LongitudDeTraslape">Traslape de las barras (con los 20db de 4.2.7.5.3 en castillos), cm.</param>
/// <param name="LongitudConGancho">Ldh de las barras, cm.</param>
/// <param name="GanchoDeEstribo">Tramo recto del doblez de 135° del estribo, cm.</param>
public sealed record ArmadoDeConfinante(
    SeccionDeConfinante Seccion, double AceroRequerido, double LongitudEnExtremos, double LongitudDeDesarrollo,
    double LongitudDeTraslape, double LongitudConGancho, double GanchoDeEstribo, bool Suficiente)
{
    /// <summary>«4#3, E#2 @ 19.5 cm (@ 7.5 cm en 42 cm de cada extremo)».</summary>
    public string Descripcion => Invariant($"{Seccion.NumeroDeBarras}{Seccion.VarillaLongitudinal.Nombre}, E{Seccion.Estribo.Nombre} @ {Seccion.Separacion:0.#} cm")
        + (LongitudEnExtremos > 0
            ? Invariant($" (@ {Seccion.SeparacionExtrema:0.#} cm en {LongitudEnExtremos:0} cm de cada extremo)")
            : string.Empty);
}

/// <summary>La revisión y el diseño de castillos y dalas.</summary>
public static class DisenoDeConfinantes
{
    /// <summary>
    /// As mínimo del castillo o la dala: 0.2(f'c/fy)bc·hc (6.2.2.2). Es el doble de la fuerza que agrieta el
    /// concreto a tensión pura, tomando esa resistencia como un décimo de f'c (comentario a 6.2.2).
    /// </summary>
    public static double AceroMinimo(double bc, double hc, MaterialConcreto c, MaterialAcero a) => 0.2 * c.Fc / a.Fy * bc * hc;

    /// <summary>Asc mínimo de los estribos a la separación s: 1 000s/(fy·hc) en kg y cm (6.2.2.3).</summary>
    public static double EstriboMinimo(double s, double fyEstribo, double hc) => 1000.0 * s / (fyEstribo * hc);

    /// <summary>La separación máxima de los estribos: 1.5t y 20 cm (6.2.2.3, 12.4.2.3).</summary>
    public static double SeparacionMaxima(double espesorDelMuro) => Math.Min(1.5 * espesorDelMuro, 20.0);

    /// <summary>
    /// H0 = máx(H/6, 40 cm): la longitud de cada extremo del castillo en que los estribos van a hc/2 o menos
    /// (6.2.3.2). H es la altura libre del muro entre los elementos que le dan apoyo lateral.
    /// </summary>
    public static double LongitudEnExtremos(double alturaLibre) => Math.Max(alturaLibre / 6.0, 40.0);

    /// <summary>
    /// La tensión que el puntal de compresión de un tablero le deja a un castillo: su componente vertical,
    /// Vu·H/Le, con Le la distancia entre los ejes de los castillos extremos del muro (6.2.2.1).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 6.2.2.1 pide que el refuerzo longitudinal del castillo «resista la componente vertical del puntal de
    /// compresión que se desarrolla en la mampostería», pero no da la fórmula. Se usa el modelo de puntal
    /// diagonal de cada tablero entre castillos: el tablero de longitud Lp toma Vu·Lp/Le del cortante, y su
    /// puntal, que va de esquina a esquina, tiene componente vertical (Vu·Lp/Le)·H/Lp = Vu·H/Le en todos los
    /// castillos, sin importar cuántos haya. Se omite la carga vertical, que descomprime el puntal en
    /// tensión: es del lado de la seguridad.
    /// </para>
    /// <para>
    /// No se suma a la tensión de la flexión del muro: esa la revisa la flexocompresión del muro (6.4.2) con
    /// el acero de los castillos extremos.
    /// </para>
    /// </remarks>
    public static double TensionEnCastillo(double vu, double alturaLibre, double longitudEntreEjes) =>
        longitudEntreEjes > 0 ? Math.Abs(vu) * alturaLibre / longitudEntreEjes : 0.0;

    /// <summary>
    /// La componente horizontal del puntal del tablero más largo, que la dala lleva al puntal (6.2.2.1):
    /// Vu·Lp/Le, con Lp el tablero más largo entre ejes de castillos y Le la suma de los tableros.
    /// </summary>
    /// <remarks>
    /// Con el sismo en los dos sentidos la dala trabaja a tensión en uno de ellos, así que se pide que su
    /// acero la resista. Es conservador cuando la losa reparte el cortante a lo largo de la dala.
    /// </remarks>
    public static double TensionEnDala(double vu, double tableroMasLargo, double longitudEntreEjes) =>
        longitudEntreEjes > 0 ? Math.Abs(vu) * tableroMasLargo / longitudEntreEjes : 0.0;

    /// <summary>
    /// Las posiciones (ejes, cm desde el inicio del muro) de los castillos de un muro: uno en cada extremo
    /// y los intermedios que hagan falta para que ninguna separación entre ejes pase de 1.5H ni de 4 m
    /// (6.2.1.1.a), repartidos a partes iguales.
    /// </summary>
    /// <remarks>
    /// La separación se mide entre ejes, que es lo conservador: con castillos de 15 cm en un muro de 4 m y
    /// H = 2.5 m, entre ejes hay 3.85 m &gt; 1.5H = 3.75 m y se pide un castillo intermedio. Con las caras
    /// interiores (3.70 m) no se pediría. Las intersecciones con otros muros (que también llevan castillo)
    /// se agregan aparte.
    /// </remarks>
    public static IReadOnlyList<double> PosicionesDeCastillos(double longitud, double alturaLibre, double hcExtremos)
    {
        var a = hcExtremos / 2.0;
        var b = longitud - (hcExtremos / 2.0);
        var maximo = Math.Min(1.5 * alturaLibre, 400.0);
        var tramos = Math.Max(1, (int)Math.Ceiling(((b - a) / maximo) - 1e-9));
        return Enumerable.Range(0, tramos + 1).Select(i => a + ((b - a) * i / tramos)).ToList();
    }

    /// <summary>
    /// El elemento de concreto que puede sustituir a la dala en el borde inferior de una ventana o en el
    /// remate de un pretil (6.2.3.3 y 6.2.5.4): al menos 6 cm de ancho (t si es externo) y 10 cm de peralte, con
    /// barras corrugadas ancladas en los castillos que en conjunto fluyan con 2 950 kg o más.
    /// </summary>
    /// <param name="ancho">Ancho del elemento, cm.</param>
    /// <param name="peralte">Peralte del elemento, cm.</param>
    /// <param name="areaDeAcero">Área de las barras longitudinales, cm².</param>
    /// <param name="espesorDelMuro">t, cm: lo pide el elemento externo.</param>
    public static ResultadoDeRevision ElementoDeBordeDeAbertura(double ancho, double peralte, double areaDeAcero, MaterialAcero a,
        double espesorDelMuro, bool externo)
    {
        const string N = "NTC-Mampostería 2023, ";
        var r = new ResultadoDeRevision();
        r.Agregar(Revision.Minimo("Ancho del elemento de borde de la abertura", N + "6.2.5.4", ancho, externo ? Math.Max(6.0, espesorDelMuro) : 6.0, "cm",
            externo ? "externo: no menos que t" : ""));
        r.Agregar(Revision.Minimo("Peralte del elemento de borde de la abertura", N + "6.2.5.4", peralte, 10.0, "cm"));
        r.Agregar(Revision.Minimo("Fuerza de fluencia de sus barras", N + "6.2.5.4", areaDeAcero * a.Fy, 2950.0, "kg", "29 kN (2 950 kg) en conjunto"));
        return r;
    }

    /// <summary>Revisa un castillo o una dala con todo lo de 6.2, 4.2 y 4.1.16.</summary>
    public static ResultadoDeConfinante Revisar(SeccionDeConfinante s, UsoDelConfinante uso, MaterialConcreto c, MaterialAcero a)
    {
        const string N = "NTC-Mampostería 2023, ";
        var castillo = s.Tipo == TipoDeConfinante.Castillo;
        var tipoII = uso.Estructura == TipoDeEstructura.TipoII;
        var t = uso.EspesorDelMuro;
        var nombre = castillo ? "castillo" : "dala";

        var asMin = AceroMinimo(s.Bc, s.Hc, c, a);
        var asPuntal = uso.TensionDelPuntal / (FactoresDeResistencia.PuntalesYTensores * a.Fy);
        var sMax = SeparacionMaxima(t);
        var extremosAplican = castillo && !tipoII;
        var h0 = extremosAplican && uso.AlturaLibre > 0 ? LongitudEnExtremos(uso.AlturaLibre) : 0.0;

        var ld = Desarrollo.Tension(s.VarillaLongitudinal, c, a);
        var traslape = Desarrollo.TraslapeTension(s.VarillaLongitudinal, c, a)
                       + (castillo && uso.TraslapaTodasLasBarras ? 20.0 * s.VarillaLongitudinal.DiametroCm : 0.0);
        var ldh = Desarrollo.Gancho(s.VarillaLongitudinal, c, a);

        var r = new ResultadoDeConfinante
        {
            Seccion = s,
            AceroMinimo = asMin,
            AceroPorPuntal = asPuntal,
            EstriboMinimo = EstriboMinimo(s.Separacion, s.FyEstribo, s.Hc),
            SeparacionMaxima = sMax,
            SeparacionMaximaEnExtremos = extremosAplican ? s.Hc / 2.0 : 0.0,
            LongitudEnExtremos = h0,
            LongitudDeDesarrollo = ld,
            LongitudDeTraslape = traslape,
            LongitudConGancho = ldh,
            GanchoDeEstribo = Math.Max(6.0 * s.Estribo.DiametroCm, 3.5)
        };

        // Dimensiones.
        var anchoMinimo = tipoII ? 10.0 : 12.0;
        var incisoDim = castillo ? (tipoII ? "12.4.2.1" : "6.2.1.1.b") : (tipoII ? "12.4.2.2" : "6.2.1.2.b");
        r.Agregar(Revision.Minimo($"Ancho bc del {nombre} (perpendicular al muro)", N + incisoDim, s.Bc, anchoMinimo, "cm"));

        if (castillo)
        {
            var peralte = s.EnEsquina ? Math.Max(s.Bc, s.Hc) : s.Hc;
            r.Agregar(Revision.Minimo("Peralte hc del castillo (paralelo al muro)", N + incisoDim, peralte, 15.0, "cm",
                s.EnEsquina ? "castillo de esquina: los 15 cm basta tenerlos en una dirección" : ""));

            if (!s.Interno || tipoII)
            {
                r.Agregar(Revision.Minimo("Menor dimensión del castillo contra el espesor del muro", N + incisoDim,
                    Math.Min(s.Bc, s.Hc), t, "cm", tipoII ? "en Tipo II ninguna dimensión es menor que t" : "castillo externo: sus dimensiones no son menores que t"));
            }
        }
        else
        {
            var losa = s.EspesorDeLosaLigada >= 10.0 - 1e-9;
            r.Agregar(Revision.Minimo("Peralte hc de la dala", N + incisoDim, s.Hc, losa ? Math.Min(15.0, s.EspesorDeLosaLigada) : 15.0, "cm",
                losa ? "ligada a una losa de concreto de 10 cm o más: puede tener el peralte de la losa" : ""));

            if (!s.Interno)
            {
                r.Agregar(Revision.Minimo("Ancho de la dala externa contra el espesor del muro", N + incisoDim, s.Bc, t, "cm"));
            }
        }

        r.Agregar(Revision.Minimo($"f'c del concreto del {nombre}", N + "6.2.1.3.1", c.Fc, 200.0, "kg/cm²"));

        // Refuerzo longitudinal.
        r.Agregar(Revision.Minimo("Número de barras longitudinales", N + "6.2.2.2", s.NumeroDeBarras, 4, ""));
        r.Agregar(Revision.Minimo("Acero longitudinal As ≥ 0.2(f'c/fy)bc·hc", N + "6.2.2.2", s.AreaLongitudinal, asMin, "cm²"));
        r.Agregar(Revision.Maximo("Diámetro de la barra más gruesa ≤ 1/6 de la menor dimensión", N + "4.2.2.1.2",
            s.VarillaLongitudinal.DiametroCm, Math.Min(s.Bc, s.Hc) / 6.0, "cm"));

        var libreMinima = Math.Max(s.VarillaLongitudinal.DiametroCm, 2.5);
        r.Agregar(Revision.Minimo("Separación libre entre barras", N + "4.2.3.1",
            Math.Min(s.SeparacionLibreTransversal, s.SeparacionLibreEntreCapas), libreMinima, "cm", "no menor que db ni que 2.5 cm"));
        r.Agregar(Revision.Minimo("Recubrimiento libre de las barras longitudinales", N + "4.2.4.1.1", s.RecubrimientoDeBarras, 2.0, "cm"));
        r.Agregar(Revision.Minimo("Recubrimiento libre de los estribos", N + "4.2.4.1.1", s.Recubrimiento, 1.0, "cm"));

        if (uso.TensionDelPuntal > 0)
        {
            r.Agregar(Revision.Resistencia(
                castillo ? "Componente vertical del puntal de la mampostería" : "Componente horizontal del puntal de la mampostería",
                N + "6.2.2.1", uso.TensionDelPuntal, FactoresDeResistencia.PuntalesYTensores * s.AreaLongitudinal * a.Fy, "kg",
                "resistencia FR·As·fy con el FR de tensores de la NTC-Concreto (tabla 3.8.2.1, h); 6.2.2.1 no da la fórmula"));
        }

        // Estribos.
        r.Agregar(Revision.Minimo("Diámetro del estribo (alambrón ≥ 5.5 mm)", N + "2.7.7", s.Estribo.DiametroCm, 0.55, "cm"));
        r.Agregar(Revision.Minimo("fy del estribo", N + "2.7.6", s.FyEstribo, 2100.0, "kg/cm²", "mínimo del alambrón"));

        if (tipoII)
        {
            // 12.4.2.3: alambrón del no. 2 con fy = 2 100 kg/cm², o lo que pida la ec. de 6.2.2.3.
            var alambron = 2.0 * CatalogoVarillas.Numero(2).AreaCm2 * 2100.0 / s.FyEstribo;
            r.Agregar(Revision.Minimo("Área de las dos ramas del estribo (Tipo II)", N + "12.4.2.3", s.AreaDeEstribo,
                Math.Min(alambron, r.EstriboMinimo), "cm²", "alambrón del no. 2 de fy = 2 100 kg/cm² o la ec. de 6.2.2.3"));
        }
        else
        {
            r.Agregar(Revision.Minimo("Área de las dos ramas del estribo, Asc ≥ 1 000s/(fy·hc)", N + "6.2.2.3", s.AreaDeEstribo, r.EstriboMinimo, "cm²",
                Invariant($"con s = {s.Separacion:0.#} cm y fy = {s.FyEstribo:0} kg/cm²")));
        }

        r.Agregar(Revision.Maximo("Separación de los estribos", N + (tipoII ? "12.4.2.3" : "6.2.2.3"), s.Separacion, sMax, "cm", "no más de 1.5t ni de 20 cm"));

        if (extremosAplican)
        {
            r.Agregar(Revision.Maximo("Separación de los estribos en los extremos del castillo", N + "6.2.3.2", s.SeparacionExtrema, s.Hc / 2.0, "cm",
                h0 > 0 ? Invariant($"en H0 = máx(H/6, 40 cm) = {h0:0.#} cm de cada extremo") : "en H0 = máx(H/6, 40 cm) de cada extremo"));
        }

        if (castillo && uso.PrimerNivel)
        {
            r.Avisos.Add(Invariant($"Primer nivel: las barras del castillo se traslapan solo en el tercio medio del entrepiso y con estribos a hc/2 = {s.Hc / 2.0:0.#} cm en todo el traslape (4.2.7.5.2)."));
        }

        if (!castillo)
        {
            r.Avisos.Add("En la dala no se traslapa más del 50 % del refuerzo en una misma sección (4.2.7.2).");
        }

        if (Desarrollo.FueraDeLaTabla(s.VarillaLongitudinal))
        {
            r.Avisos.Add($"La {s.VarillaLongitudinal.Nombre} no aparece con su número en la tabla 14.4.2.4 de la NTC-Concreto: se usó el renglón de las no. 7 a 11.");
        }

        // Anclaje en la cimentación.
        if (castillo && uso.AnclajeDisponible > 0)
        {
            var requerido = uso.CimientoDePiedra ? Math.Max(40.0, ldh) : ldh;
            r.Agregar(Revision.Minimo("Empotramiento del castillo en la cimentación", N + (uso.CimientoDePiedra ? "4.1.16.5" : "4.1.16.3"),
                uso.AnclajeDisponible, requerido, "cm",
                uso.CimientoDePiedra ? "en cimiento de piedra: no menos de 40 cm ni de Ldh" : "con doblez estándar de 90° cerca del fondo (4.1.16.4): Ldh de la NTC-Concreto 14.4.3"));
        }

        return r;
    }

    /// <summary>
    /// Propone el armado de un castillo o una dala de sección bc × hc: el menor acero con 4, 6 u 8 barras
    /// iguales que cubre el mínimo de 6.2.2.2 y la tensión del puntal, que cabe con las separaciones de 4.2.3.1
    /// y no pasa de un sexto de la menor dimensión; y el estribo con la mayor separación que permite 6.2.2.3
    /// (redondeada a medio centímetro), con hc/2 en los extremos de los castillos (6.2.3.2).
    /// </summary>
    /// <param name="estribo">El estribo con que se empieza (el alambrón #2 si es null); si con él la separación queda por debajo de 5 cm, se prueba el siguiente.</param>
    public static ArmadoDeConfinante Proponer(
        TipoDeConfinante tipo, double bc, double hc, UsoDelConfinante uso, MaterialConcreto c, MaterialAcero a,
        VarillaCorrugada? estribo = null, double fyEstribo = 2100.0, double recubrimiento = 1.5, bool interno = false, bool enEsquina = false,
        double espesorDeLosaLigada = 0.0)
    {
        var castillo = tipo == TipoDeConfinante.Castillo;
        var tipoII = uso.Estructura == TipoDeEstructura.TipoII;
        var requerido = Math.Max(AceroMinimo(bc, hc, c, a), uso.TensionDelPuntal / (FactoresDeResistencia.PuntalesYTensores * a.Fy));
        var e0 = estribo ?? CatalogoVarillas.Numero(2);

        // Estribo y separación: la mayor que dejan 1.5t, 20 cm y Asc ≥ 1 000s/(fy·hc), en múltiplos de 0.5 cm.
        var est = e0;
        double s = 0;

        foreach (var e in CatalogoVarillas.Todas.Where(v => v.Octavos >= e0.Octavos && v.Octavos <= 5))
        {
            est = e;
            var porArea = 2.0 * e.AreaCm2 * fyEstribo * hc / 1000.0;
            var tope = SeparacionMaxima(uso.EspesorDelMuro);

            if (tipoII && e.Octavos >= 2 && fyEstribo >= 2100.0 - 1e-9)
            {
                porArea = double.PositiveInfinity;   // 12.4.2.3: el alambrón #2 de 2 100 kg/cm² basta
            }

            s = Math.Floor((Math.Min(tope, porArea) / 0.5) + 1e-9) * 0.5;

            if (s >= 5.0)
            {
                break;
            }
        }

        var sExtremos = castillo && !tipoII ? Math.Min(s, Math.Floor((hc / 2.0 / 0.5) + 1e-9) * 0.5) : 0.0;
        var h0 = castillo && !tipoII && uso.AlturaLibre > 0 ? Math.Ceiling(LongitudEnExtremos(uso.AlturaLibre) - 1e-9) : 0.0;

        SeccionDeConfinante Seccion(int n, VarillaCorrugada v) =>
            new(tipo, bc, hc, n, v, est, s, sExtremos, recubrimiento, fyEstribo, interno, enEsquina, espesorDeLosaLigada);

        var opciones = new List<SeccionDeConfinante>();

        foreach (var n in new[] { 4, 6, 8 })
        {
            foreach (var v in CatalogoVarillas.Longitudinales)
            {
                var sec = Seccion(n, v);
                var libre = Math.Max(v.DiametroCm, 2.5);

                if (v.DiametroCm <= (Math.Min(bc, hc) / 6.0) + 1e-9
                    && sec.SeparacionLibreTransversal >= libre - 1e-9
                    && sec.SeparacionLibreEntreCapas >= libre - 1e-9)
                {
                    opciones.Add(sec);
                }
            }
        }

        var validas = opciones.Where(o => o.AreaLongitudinal >= requerido - 1e-9).ToList();
        var elegida = validas.Count > 0
            ? validas.OrderBy(o => Math.Round(o.AreaLongitudinal, 3)).ThenBy(o => o.NumeroDeBarras).ThenBy(o => o.VarillaLongitudinal.Octavos).First()
            : opciones.Count > 0
                ? opciones.OrderByDescending(o => o.AreaLongitudinal).First()
                : Seccion(4, CatalogoVarillas.Numero(3));

        var traslape = Desarrollo.TraslapeTension(elegida.VarillaLongitudinal, c, a)
                       + (castillo && uso.TraslapaTodasLasBarras ? 20.0 * elegida.VarillaLongitudinal.DiametroCm : 0.0);

        return new ArmadoDeConfinante(
            elegida, requerido, h0, Desarrollo.Tension(elegida.VarillaLongitudinal, c, a), traslape,
            Desarrollo.Gancho(elegida.VarillaLongitudinal, c, a), Math.Max(6.0 * est.DiametroCm, 3.5), validas.Count > 0 && s >= 5.0);
    }
}
