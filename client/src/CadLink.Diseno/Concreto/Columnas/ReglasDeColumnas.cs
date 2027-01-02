namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LOS LÍMITES DE LAS COLUMNAS SEGÚN SU GRADO DE DUCTILIDAD (NTC-Concreto 2023, 6.4, 7.4, 8.4,
//  14.2.3, 14.7)
//
//  Las constantes que cambian de un grado de ductilidad a otro, en un solo sitio y con su inciso.
//  Qué aplica en cada grado: el capítulo 7 (media) «aplica los requisitos de 6.4, además de los
//  señalados» (7.4.1); el 8 (alta) los «de los capítulos precedentes» (8.2.2), así que la separación
//  máxima de barras de 7.4.4.1.1 vale también en alta. Donde 8.4 da su propio valor (cuantía
//  máxima 0.04, separación de estribos, longitud lo, hx) ese sustituye al de 6.4 y 7.4.
//
//  Del programa original no quedó ninguna constante: los 6db y 10 cm de So, los 25 cm de S, el
//  Lo de 50 cm y el hx de 35 cm de la E.060 21.6.4 se cambiaron por los de la NTC en cada grado.
//
//  Escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>El grupo de la estructura según la NTC-Criterios: cambia la dimensión mínima de 6.4.2.1.1.</summary>
public enum GrupoDeEstructura
{
    /// <summary>Grupo A (esenciales).</summary>
    A,

    /// <summary>Subgrupo B1.</summary>
    B1,

    /// <summary>Subgrupo B2.</summary>
    B2
}

/// <summary>Los límites de diseño de columnas que dependen del grado de ductilidad.</summary>
public static class ReglasDeColumnas
{
    /// <summary>La cita de un inciso en el formato de la memoria: «NTC-Concreto 2023, 8.4.5.3».</summary>
    public static string Inciso(string inciso) => "NTC-Concreto 2023, " + inciso;

    /// <summary>
    /// La dimensión transversal mínima, cm: 30 en ductilidad alta (8.4.2.1); en baja y media, 25 en el
    /// Subgrupo B2 y 30 en el Grupo A y el Subgrupo B1 (6.4.2.1.1).
    /// </summary>
    public static double DimensionMinima(Ductilidad d, GrupoDeEstructura grupo) =>
        d == Ductilidad.Alta || grupo != GrupoDeEstructura.B2 ? 30.0 : 25.0;

    /// <summary>El inciso de la dimensión mínima.</summary>
    public static string IncisoDeDimensionMinima(Ductilidad d) => d == Ductilidad.Alta ? "8.4.2.1" : "6.4.2.1.1";

    /// <summary>La relación entre la dimensión transversal mayor y la menor no excede 4 (6.4.2.1.1).</summary>
    public const double RelacionDeLadosMaxima = 4.0;

    /// <summary>En alta, la menor dimensión entre la perpendicular a ella no baja de 0.4 (8.4.2.2).</summary>
    public const double RelacionDeLadosMinimaAlta = 0.4;

    /// <summary>En alta, la altura libre entre la menor dimensión no pasa de 15 (8.4.2.4).</summary>
    public const double AlturaEntreDimensionMaxima = 15.0;

    /// <summary>
    /// El fy máximo para diseñar marcos a flexión y carga axial (5.3.3.1 con la tabla 2.4.2.2.4.a):
    /// 5 600 kg/cm² en ductilidad baja y 7 000 en media y alta.
    /// </summary>
    public static double FyMaximo(Ductilidad d) => d == Ductilidad.Baja ? 5600.0 : 7000.0;

    /// <summary>La cuantía mínima de refuerzo longitudinal: 0.01 (6.4.3.1.1 y 8.4.4.1).</summary>
    public const double CuantiaMinima = 0.01;

    /// <summary>La cuantía máxima: 0.06 en baja y media (6.4.3.1.1), 0.04 en alta (8.4.4.1).</summary>
    public static double CuantiaMaxima(Ductilidad d) => d == Ductilidad.Alta ? 0.04 : 0.06;

    /// <summary>El inciso de las cuantías.</summary>
    public static string IncisoDeCuantias(Ductilidad d) => d == Ductilidad.Alta ? "8.4.4.1" : "6.4.3.1.1";

    /// <summary>
    /// Número mínimo de barras: cuatro dentro de estribos rectangulares y seis dentro de zunchos o
    /// estribos circulares (6.4.4.1.1 y 8.4.4.2).
    /// </summary>
    public static int BarrasMinimas(bool circular) => circular ? 6 : 4;

    /// <summary>
    /// La separación máxima entre centros de barras longitudinales que pasan por el nudo: el mayor
    /// de 20 cm y un tercio de la dimensión transversal en esa dirección (7.4.4.1.1). Vale en media
    /// y, por 8.2.2, en alta; en baja la norma no la pide.
    /// </summary>
    public static double SeparacionMaximaEntreBarras(double dimensionTransversal) => Math.Max(20.0, dimensionTransversal / 3.0);

    /// <summary>
    /// ¿La carga axial es alta? Pu &gt; 0.3Ag·f'c o f'c &gt; 700 kg/cm²: entonces cada barra del
    /// perímetro necesita soporte lateral y hx baja (6.4.4.4.2.6.f, 7.4.4.2.4.f y 8.4.5.2.f) y en
    /// alta entra el término con Pu de la tabla 8.4.5.4. Pu es la mayor compresión con sismo.
    /// </summary>
    public static bool CargaAxialAlta(double puMaxima, double ag, double fc) => puMaxima > 0.3 * ag * fc || fc > 700.0;

    /// <summary>
    /// hx máximo, la separación de las barras soportadas por esquinas de estribo o grapas alrededor
    /// del perímetro, cm: 50 en baja y media (30 con carga alta), 35 en alta (20 con carga alta).
    /// </summary>
    public static double HxMaximo(Ductilidad d, bool cargaAlta) => d == Ductilidad.Alta ? (cargaAlta ? 20.0 : 35.0) : (cargaAlta ? 30.0 : 50.0);

    /// <summary>El inciso de hx.</summary>
    public static string IncisoDeHx(Ductilidad d) => d switch
    {
        Ductilidad.Alta => "8.4.5.2.e y f",
        Ductilidad.Media => "7.4.4.2.4.e y f",
        _ => "6.4.4.4.2.6.e y f"
    };

    /// <summary>
    /// so en ductilidad baja (6.4.4.4.2.4) y media (7.4.4.2.2), cm: el menor de 8db de la barra
    /// longitudinal más delgada y 20 cm en Grado 42 (6db y 15 cm en Grado 56, 5db y 15 cm en 70) y
    /// un cuarto de la menor dimensión de la sección.
    /// </summary>
    public static double SeparacionConfinadaBajaYMedia(MaterialAcero acero, double dbMenor, double dimensionMenor)
    {
        var (veces, tope) = acero.Grado >= 70 ? (5.0, 15.0) : acero.Grado >= 56 ? (6.0, 15.0) : (8.0, 20.0);
        return Math.Min(Math.Min(veces * dbMenor, tope), dimensionMenor / 4.0);
    }

    /// <summary>so de la ec. 8.4.5.3: 10 + (35 − hx)/3, en cm, no más de 15 ni menos de 10.</summary>
    public static double SoPorHx(double hx) => Math.Clamp(10.0 + ((35.0 - hx) / 3.0), 10.0, 15.0);

    /// <summary>
    /// La separación del refuerzo de confinamiento en alta (8.4.5.3), cm: el menor de un cuarto de la
    /// menor dimensión, 6db de la barra longitudinal más delgada en Grado 42 (5db en 56, 4db en 70)
    /// y so de la ec. 8.4.5.3.
    /// </summary>
    public static double SeparacionConfinadaAlta(MaterialAcero acero, double dbMenor, double dimensionMenor, double hx)
    {
        var veces = acero.Grado >= 70 ? 4.0 : acero.Grado >= 56 ? 5.0 : 6.0;
        return Math.Min(Math.Min(dimensionMenor / 4.0, veces * dbMenor), SoPorHx(hx));
    }

    /// <summary>La separación en la zona confinada según el grado (8.4.5.3 en alta; 6.4.4.4.2.4 y 7.4.4.2.2 en baja y media), cm.</summary>
    public static double SeparacionConfinada(Ductilidad d, MaterialAcero acero, double dbMenor, double dimensionMenor, double hx) =>
        d == Ductilidad.Alta ? SeparacionConfinadaAlta(acero, dbMenor, dimensionMenor, hx) : SeparacionConfinadaBajaYMedia(acero, dbMenor, dimensionMenor);

    /// <summary>El inciso de la separación confinada.</summary>
    public static string IncisoDeSeparacionConfinada(Ductilidad d) => d switch
    {
        Ductilidad.Alta => "8.4.5.3",
        Ductilidad.Media => "7.4.4.2.2",
        _ => "6.4.4.4.2.4"
    };

    /// <summary>
    /// La longitud de la zona confinada medida desde la cara del nudo, cm. Baja y media
    /// (6.4.4.4.2.4, 7.4.4.2.2): el mayor de H/6, la mayor dimensión de la sección, 60 cm y, en
    /// planta baja o el primer nivel sujeto a sismo, H/2. Alta (8.4.5.1): el mayor del peralte mayor
    /// de la columna, H/6 y 60 cm; en el extremo inferior de la planta baja llega a H/2 (8.4.5.1.1).
    /// </summary>
    /// <param name="alturaLibre">H, cm.</param>
    /// <param name="dimensionMayor">La mayor dimensión (o el mayor peralte) de la sección, cm.</param>
    /// <param name="plantaBaja">Columna de planta baja o del primer nivel sujeto a sismo.</param>
    /// <param name="extremoInferior">Se pide la del pie de la columna (en alta solo ahí cuenta H/2).</param>
    public static double LongitudConfinada(Ductilidad d, double alturaLibre, double dimensionMayor, bool plantaBaja, bool extremoInferior = true)
    {
        var lo = Math.Max(Math.Max(alturaLibre / 6.0, dimensionMayor), 60.0);
        var mitad = plantaBaja && (d != Ductilidad.Alta || extremoInferior);
        return mitad ? Math.Max(lo, alturaLibre / 2.0) : lo;
    }

    /// <summary>El inciso de la longitud confinada.</summary>
    public static string IncisoDeLongitudConfinada(Ductilidad d) => d switch
    {
        Ductilidad.Alta => "8.4.5.1 y 8.4.5.1.1",
        Ductilidad.Media => "7.4.4.2.2",
        _ => "6.4.4.4.2.4"
    };

    /// <summary>
    /// La separación máxima de estribos cerrados de 14.7.3.2.b, cm: el menor de 16db de la barra
    /// longitudinal (la más delgada) y 48db del estribo.
    /// </summary>
    public static double SeparacionDeEstribosCerrados(double dbLongitudinal, double dbEstribo) => Math.Min(16.0 * dbLongitudinal, 48.0 * dbEstribo);

    /// <summary>
    /// Fuera de lo en ductilidad alta (8.4.5.5), cm: el menor de 15 cm y 8db de la barra longitudinal
    /// más delgada en Grado 42 (6db en 56, 5db en 70).
    /// </summary>
    public static double SeparacionFueraDeLoAlta(MaterialAcero acero, double dbMenor)
    {
        var veces = acero.Grado >= 70 ? 5.0 : acero.Grado >= 56 ? 6.0 : 8.0;
        return Math.Min(15.0, veces * dbMenor);
    }

    /// <summary>
    /// La separación máxima del refuerzo por cortante de la tabla 6.4.4.4.5.1 (columnas no
    /// presforzadas), cm: d/2 y 60 cm, o d/4 y 30 cm si Vs pasa de 1.1√f'c·bw·d. Se aplica «si se
    /// requiere refuerzo transversal para resistir la fuerza cortante».
    /// </summary>
    public static double SeparacionPorCortante(double d, bool vsAlto) => vsAlto ? Math.Min(d / 4.0, 30.0) : Math.Min(d / 2.0, 60.0);

    /// <summary>
    /// El número mínimo de la varilla del estribo (14.7.3.3): #3 si las barras longitudinales son
    /// del #10 o menores, #4 si son del #11 o mayores (el #12 mexicano) o paquetes. Los capítulos
    /// 6, 7 y 8 piden además que no sea menor que el #3.
    /// </summary>
    public static double OctavosMinimosDelEstribo(VarillaCorrugada barraMayor) => barraMayor.Octavos >= 11 ? 4.0 : 3.0;

    /// <summary>kf = f'c/1 750 + 0.6 ≥ 1.0, con f'c en kg/cm² (ec. 8.4.5.4.a).</summary>
    public static double Kf(double fc) => Math.Max(1.0, (fc / 1750.0) + 0.6);

    /// <summary>kn = nl/(nl − 2) (ec. 8.4.5.4.b), con nl las barras del perímetro soportadas por esquinas de estribo o ganchos de 135°.</summary>
    public static double Kn(int nl) => nl > 2 ? nl / (nl - 2.0) : double.PositiveInfinity;

    /// <summary>
    /// fyt para el refuerzo de confinamiento: no más de 7 000 kg/cm² (tabla 2.4.2.2.4.a, «apoyo
    /// lateral de barras longitudinales o confinamiento del concreto», y 14.7.4.3).
    /// </summary>
    public static double FytDeConfinamiento(MaterialAcero acero) => Math.Min(acero.Fy, 7000.0);

    /// <summary>
    /// fyt para la resistencia a cortante (5.5.2.4.3 con la tabla 2.4.2.2.4.a): no más de
    /// 4 200 kg/cm², o 5 600 en marcos de ductilidad alta (su nota 8 incluye estribos y grapas).
    /// </summary>
    public static double FytDeCortante(MaterialAcero acero, Ductilidad d) => Math.Min(acero.Fy, d == Ductilidad.Alta ? 5600.0 : 4200.0);

    /// <summary>
    /// Ash/(s·bc) de estribos rectangulares en alta (tabla 8.4.5.4): el mayor de
    /// a) 0.3(Ag/Ach − 1)f'c/fyt y b) 0.09f'c/fyt; y con carga alta, también
    /// c) 0.2kf·kn·Pu/(fyt·Ach).
    /// </summary>
    /// <returns>El valor y la ecuación que gobierna.</returns>
    public static (double Valor, string Ecuacion) AshEntreSbc(double ag, double ach, double fc, double fyt, bool cargaAlta, double pu, int nl)
    {
        var a = 0.3 * ((ag / ach) - 1.0) * fc / fyt;
        var b = 0.09 * fc / fyt;
        var c = cargaAlta ? 0.2 * Kf(fc) * Kn(nl) * Math.Max(pu, 0) / (fyt * ach) : 0.0;

        if (c > a && c > b)
        {
            return (c, "tabla 8.4.5.4.c: 0.2kf·kn·Pu/(fyt·Ach)");
        }

        return a >= b ? (a, "tabla 8.4.5.4.a: 0.3(Ag/Ach − 1)f'c/fyt") : (b, "tabla 8.4.5.4.b: 0.09f'c/fyt");
    }

    /// <summary>
    /// ρs del refuerzo helicoidal o los estribos circulares en alta (tabla 8.4.5.4): el mayor de
    /// d) 0.45(Ag/Ach − 1)f'c/fyt y e) 0.12f'c/fyt; con carga alta, también f) 0.35kf·Pu/(fyt·Ach).
    /// En baja y media, el zuncho cumple 14.7.4.3: 0.45(Ag/Ach − 1)f'c/fyt.
    /// </summary>
    public static (double Valor, string Ecuacion) CuantiaVolumetrica(Ductilidad d, double ag, double ach, double fc, double fyt, bool cargaAlta, double pu)
    {
        var dd = 0.45 * ((ag / ach) - 1.0) * fc / fyt;

        if (d != Ductilidad.Alta)
        {
            return (dd, "ec. 14.7.4.3: 0.45(Ag/Ach − 1)f'c/fyt");
        }

        var e = 0.12 * fc / fyt;
        var f = cargaAlta ? 0.35 * Kf(fc) * Math.Max(pu, 0) / (fyt * ach) : 0.0;

        if (f > dd && f > e)
        {
            return (f, "tabla 8.4.5.4.f: 0.35kf·Pu/(fyt·Ach)");
        }

        return dd >= e ? (dd, "tabla 8.4.5.4.d: 0.45(Ag/Ach − 1)f'c/fyt") : (e, "tabla 8.4.5.4.e: 0.12f'c/fyt");
    }

    /// <summary>
    /// El refuerzo mínimo por cortante de toda columna (6.4.3.2.1): Av,mín/s = el mayor de
    /// 0.2√f'c·bw/fyt y 3.5·bw/fyt, en cm²/cm.
    /// </summary>
    public static double AvMinimoEntreS(MaterialConcreto c, double bw, double fyt) => Math.Max(0.2 * Math.Sqrt(c.Fc), 3.5) * bw / fyt;

    /// <summary>
    /// El paso libre del zuncho (14.7.4.1), cm: al menos el mayor de 2.5 cm y 1.5 veces el agregado,
    /// y no más de 8 cm.
    /// </summary>
    public static (double Minimo, double Maximo) PasoLibreDelZuncho(double tamanoAgregado) => (Math.Max(2.5, 1.5 * tamanoAgregado), 8.0);

    /// <summary>
    /// La separación del refuerzo transversal dentro del nudo, cm. Baja (6.9.7.1.1.4): 20 cm dentro
    /// del peralte de la viga más alta, salvo nudos confinados por vigas transversales en todas las
    /// direcciones. Media (7.9.2.4): el so de 7.4.4.2.2. Alta (8.5.3): el de la columna (8.4.5.3), o
    /// hasta 15 cm si el nudo está confinado por cuatro vigas que cumplen 8.5.5.3 (8.5.3.2.a).
    /// </summary>
    public static double SeparacionEnNudo(Ductilidad d, double soDeLaColumna, bool confinadoPorVigas) => d switch
    {
        Ductilidad.Alta => confinadoPorVigas ? 15.0 : soDeLaColumna,
        Ductilidad.Media => soDeLaColumna,
        _ => confinadoPorVigas ? double.PositiveInfinity : 20.0
    };

    /// <summary>El inciso del refuerzo transversal del nudo.</summary>
    public static string IncisoDelNudo(Ductilidad d) => d switch
    {
        Ductilidad.Alta => "8.5.3",
        Ductilidad.Media => "7.9.2.4 y 6.9.7.1.1",
        _ => "6.9.7.1.1"
    };

    /// <summary>
    /// Los índices (entre 0 y n − 1) de las barras intermedias de una cara que soportan g grapas,
    /// repartidas lo más parejo posible y en forma simétrica.
    /// </summary>
    public static IReadOnlyList<int> IntermediasSoportadas(int n, int g)
    {
        g = Math.Clamp(g, 0, n);
        var lista = new SortedSet<int>();

        for (var k = 0; k < g; k++)
        {
            var i = (int)Math.Round((k + 1.0) * (n + 1) / (g + 1), MidpointRounding.AwayFromZero) - 1;
            lista.Add(Math.Clamp(i, 0, n - 1));
        }

        // Si dos cayeron en la misma, se completa con la libre más cercana al centro.
        var centro = (n - 1) / 2.0;

        while (lista.Count < g)
        {
            var libre = Enumerable.Range(0, n).Where(i => !lista.Contains(i)).MinBy(i => Math.Abs(i - centro));
            lista.Add(libre);
        }

        return lista.ToList();
    }
}
