namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  LOS LÍMITES DE LAS VIGAS SEGÚN SU GRADO DE DUCTILIDAD (NTC-Concreto 2023, 6.3, 7.3, 8.3)
//
//  Las constantes que cambian de un grado de ductilidad a otro, en un solo sitio y con su
//  inciso: acero mínimo y máximo de flexión, relación peralte/ancho, peralte mínimo,
//  separación de varillas por agrietamiento, módulo de rotura, longitudes de desarrollo y de
//  anclaje con doblez en los apoyos.
//
//  Qué aplica en cada grado. El capítulo 7 (media) «aplica los requisitos de 6.3, además de
//  los prescritos» (7.3.1); el 8 (alta) aplica «los requisitos de los capítulos precedentes»
//  (8.2.2). Aquí se lee así: alta = 6.3 + 8.3, y el capítulo 7 solo donde el 8 lo cita
//  (7.2.2 para el acero). La única regla de 6.3 que 8.3 sustituye expresamente es el acero
//  máximo: 5.2.1.2.1 dice que con Q = 4 el máximo es el de 8.3.3.1 (una cuantía fija), no un
//  porcentaje del área balanceada; su comentario explica por qué.
//
//  Escrito desde cero con la NTC-Concreto 2023.
// ============================================================================

/// <summary>La condición de apoyo de un claro para el peralte mínimo de la tabla 6.3.3.1.1.</summary>
public enum CondicionDeApoyo
{
    /// <summary>Simplemente apoyada: L/16.</summary>
    SimplementeApoyada,

    /// <summary>Un extremo continuo: L/18.5.</summary>
    UnExtremoContinuo,

    /// <summary>Dos extremos continuos: L/21.</summary>
    AmbosExtremosContinuos,

    /// <summary>Voladizo: L/8.</summary>
    Voladizo
}

/// <summary>Los límites de diseño de vigas que dependen del grado de ductilidad.</summary>
public static class ReglasDeVigas
{
    /// <summary>La cita de un inciso en el formato de la memoria: «NTC-Concreto 2023, 8.3.3.1».</summary>
    public static string Inciso(string inciso) => "NTC-Concreto 2023, " + inciso;

    /// <summary>
    /// As,mín de un lecho en tensión (6.3.5.1.2): el mayor de 0.8√f'c/fy·bw·d y 14/fy·bw·d, con
    /// fy no mayor de 5 600 kg/cm². En una viga isostática con el patín a tensión, bw es el menor
    /// de bf y 2bw.
    /// </summary>
    /// <remarks>
    /// La 2023 pide 0.8√f'c/fy y además 14/fy, que gobierna con f'c ≤ 306 kg/cm². El libro de trabes
    /// del usuario (TRABES DE CONCRETO - NTC 2023) usaba en F55 el 0.7√f'c/fy·b·d de las NTC 2017; ya
    /// usa este (tools/ntc2023_trabes.py).
    /// </remarks>
    public static double AceroMinimo(VigaDeConcreto viga, double d, Lecho enTension)
    {
        var fy = Math.Min(viga.Acero.Fy, 5600.0);
        var b = viga.Bw;

        // El patín de la T está arriba: queda en tensión con momento negativo.
        if (viga.Isostatica && viga.Seccion.EsT && enTension == Lecho.Superior)
        {
            b = Math.Min(viga.Seccion.Bf, 2 * viga.Bw);
        }

        return Math.Max(0.8 * Math.Sqrt(viga.Concreto.Fc) / fy, 14.0 / fy) * b * d;
    }

    /// <summary>
    /// El área de acero de tensión de la falla balanceada con el armado dado (5.2.1.2): el acero
    /// de tensión llega a εy = fy/Es cuando el concreto llega a 0.003. Es el criterio general, con
    /// acero de compresión y en secciones T; el acero del otro lecho trabaja con su esfuerzo real.
    /// </summary>
    /// <remarks>
    /// Con el lecho de tensión en dos capas se toma su centroide como profundidad del acero. La
    /// capa común tiene <see cref="Flexion.AceroBalanceado"/>, que no cuenta el acero de
    /// compresión: por eso se calcula aquí.
    /// </remarks>
    public static double AreaBalanceada(VigaDeConcreto viga, ArmadoDeSeccion armado, Lecho enTension)
    {
        var s = viga.SeccionPara(enTension);
        var c = viga.Concreto;
        var a = viga.Acero;
        var d = viga.PeralteEfectivo(armado, enTension);
        var cb = MaterialConcreto.DeformacionUltima / (MaterialConcreto.DeformacionUltima + (a.Fy / a.Es)) * d;
        var ab = Math.Min(c.Beta1 * cb, s.H);
        var fuerza = c.Fcpp * s.AreaComprimida(ab);

        foreach (var k in armado.De(VigaDeConcreto.Otro(enTension)).CapasDesdeLaCara(viga.AlPanoDelEstribo, viga.SeparacionEntreCapas))
        {
            var fs = Math.Clamp(MaterialConcreto.DeformacionUltima * (cb - k.Profundidad) / cb * a.Es, -a.Fy, a.Fy);

            if (k.Profundidad < ab)
            {
                fs -= c.Fcpp;
            }

            fuerza += k.As * fs;
        }

        return Math.Max(0, fuerza / a.Fy);
    }

    /// <summary>
    /// La fracción del área balanceada que no debe pasar el acero de tensión: 0.90 en ductilidad
    /// baja (6.3.5.2.1) y 0.75 en media (7.3.4.2.1). En alta no aplica: rige la cuantía de 8.3.3.1.
    /// </summary>
    public static double? FraccionDelBalanceado(Ductilidad d) => d switch
    {
        Ductilidad.Baja => 0.90,
        Ductilidad.Media => 0.75,
        _ => null
    };

    /// <summary>La cuantía máxima de tensión en ductilidad alta (8.3.3.1): 0.025 en Grado 42, 0.020 en 56, 0.015 en 70.</summary>
    public static double CuantiaMaximaAlta(MaterialAcero a) => a.Fy <= 4200.0 + 1.0 ? 0.025 : a.Fy <= 5600.0 + 1.0 ? 0.020 : 0.015;

    /// <summary>El inciso del acero máximo de flexión según el grado de ductilidad.</summary>
    public static string IncisoDelAceroMaximo(Ductilidad d) => d switch
    {
        Ductilidad.Baja => "6.3.5.2.1",
        Ductilidad.Media => "7.3.4.2.1",
        _ => "8.3.3.1"
    };

    /// <summary>
    /// El área máxima de acero de tensión con ese lecho en tensión, cm²: el porcentaje del
    /// balanceado (baja y media) o la cuantía máxima por bw·d (alta).
    /// </summary>
    public static double AceroMaximo(VigaDeConcreto viga, ArmadoDeSeccion armado, Lecho enTension)
    {
        var fraccion = FraccionDelBalanceado(viga.Ductilidad);

        return fraccion is double f
            ? f * AreaBalanceada(viga, armado, enTension)
            : CuantiaMaximaAlta(viga.Acero) * viga.Bw * viga.PeralteEfectivo(armado, enTension);
    }

    /// <summary>La relación h/bw máxima: 6 en baja y alta (6.3.2.2), 4 en media (7.3.2.1.b).</summary>
    public static double RelacionPeralteAnchoMaxima(Ductilidad d) => d == Ductilidad.Media ? 4.0 : 6.0;

    /// <summary>
    /// El peralte mínimo de una viga no presforzada que no carga muros u otros elementos que se
    /// dañen con flechas grandes, si no se calculan las deflexiones (tabla 6.3.3.1.1), cm. Para
    /// grados mayores que 42 se multiplica por (0.4 + fy/7 000) (6.3.3.1.1.1); nunca menos de 25 cm.
    /// </summary>
    /// <remarks>La corrección por concreto ligero de 6.3.3.1.1.2 no se incluye: pide el peso volumétrico.</remarks>
    public static double PeralteMinimo(double claro, CondicionDeApoyo condicion, MaterialAcero acero)
    {
        var divisor = condicion switch
        {
            CondicionDeApoyo.SimplementeApoyada => 16.0,
            CondicionDeApoyo.UnExtremoContinuo => 18.5,
            CondicionDeApoyo.AmbosExtremosContinuos => 21.0,
            _ => 8.0
        };

        var factor = acero.Fy > 4200.0 + 1.0 ? 0.4 + (acero.Fy / 7000.0) : 1.0;
        return Math.Max(claro / divisor * factor, 25.0);
    }

    /// <summary>
    /// La separación máxima entre centros del refuerzo más cercano a la cara a tensión (tabla
    /// 13.6.2, barras corrugadas): el menor de 38(2 800/fs) − 2.5cc y 30(2 800/fs), en cm.
    /// </summary>
    /// <param name="fs">Esfuerzo en el acero en servicio, kg/cm²; 13.6.2.1 permite (2/3)fy.</param>
    /// <param name="cc">Distancia libre de la superficie de la barra a la cara de tensión, cm.</param>
    public static double SeparacionPorAgrietamiento(double fs, double cc)
    {
        var r = 2800.0 / Math.Max(fs, 1.0);
        return Math.Min((38.0 * r) - (2.5 * cc), 30.0 * r);
    }

    /// <summary>
    /// El módulo de rotura nominal, ff, kg/cm² (2.2.7.3 con la tabla 2.2.1): el medio es 2√f'c
    /// en Clase 1A, 2.70√f'c (caliza) o 2.54√f'c (basalto) en Clase 1B y 1.4√f'c en Clase 2; para
    /// diseñar se usa 0.7 veces el medio en Clase 1 y 0.9 veces en Clase 2.
    /// </summary>
    /// <remarks>
    /// Es el que pide 13.2.1 para el momento de agrietamiento («el módulo de rotura prescrito en
    /// 2.2.7») y por tanto el de 13.4.3.3. La tabla de trabes del usuario usa 2√f'c (el medio):
    /// da un momento de agrietamiento 43 % mayor y deflexiones menores.
    /// </remarks>
    public static double ModuloDeRotura(MaterialConcreto c)
    {
        var r = Math.Sqrt(c.Fc);
        double medio;

        if (c.Clase == ClaseConcreto.Clase2)
        {
            medio = 1.4 * r;
        }
        else if (c.EsClase1B)
        {
            // Con patrón y no con «c.Agregado»: tools/verificar_usings.py no ve declarado el parámetro
            // posicional Agregado de MaterialConcreto (su valor por omisión es un enum) y lo marcaría.
            medio = (c is { Agregado: AgregadoGrueso.Calizo } ? 2.70 : 2.54) * r;
        }
        else
        {
            medio = 2.0 * r;
        }

        return (c.Clase == ClaseConcreto.Clase2 ? 0.9 : 0.7) * medio;
    }

    /// <summary>
    /// ¿La varilla de un lecho superior lleva más de 30 cm de concreto fresco debajo? (ψp = 1.3,
    /// tabla 14.4.2.6).
    /// </summary>
    public static bool EsBarraSuperior(VigaDeConcreto viga, VarillaCorrugada v) =>
        viga.H - viga.AlPanoDelEstribo - v.DiametroCm > 30.0;

    /// <summary>
    /// Ld de una varilla de flexión de la viga (tabla 14.4.2.4 con la capa común), en cm. En
    /// ductilidad media se multiplica por 1.25 (7.3.4.1.3).
    /// </summary>
    /// <remarks>
    /// Se usa el primer renglón de la tabla 14.4.2.4: en las vigas de este módulo la separación
    /// libre y el recubrimiento libre son al menos db (14.2.1 y 4.13) y siempre hay estribos con al
    /// menos la cuantía mínima (la NTC la pide en toda viga, 5.5.3.1.1). 7.3.4.1.3 mide la
    /// longitud desde el paño del núcleo del apoyo; aquí se mide desde el paño del apoyo, que queda
    /// del lado de la seguridad por el recubrimiento del apoyo.
    /// </remarks>
    public static double LongitudDeDesarrollo(VigaDeConcreto viga, VarillaCorrugada v, Lecho lecho)
    {
        var cond = new CondicionDeAnclaje(SeparacionYRecubrimientoAmplios: true,
            BarraSuperior: lecho == Lecho.Superior && EsBarraSuperior(viga, v));
        var ld = Desarrollo.Tension(v, viga.Concreto, viga.Acero, cond);
        return viga.Ductilidad == Ductilidad.Media ? 1.25 * ld : ld;
    }

    /// <summary>
    /// La longitud de anclaje de una varilla de la viga que termina con doblez a 90° dentro del
    /// apoyo extremo, cm: Ldh de 14.4.3.1 en ductilidad baja; 1.25 Ldh en media (7.3.4.1.3); en
    /// alta, fy·db/(17√f'c), no menos de 8db ni 15 cm (8.5.6.1).
    /// </summary>
    public static double LongitudConGancho(VigaDeConcreto viga, VarillaCorrugada v) => viga.Ductilidad switch
    {
        Ductilidad.Alta => Math.Max(viga.Acero.Fy * v.DiametroCm / (17.0 * viga.Concreto.RaizFcDesarrollo),
            Math.Max(8.0 * v.DiametroCm, 15.0)),
        Ductilidad.Media => 1.25 * Desarrollo.Gancho(v, viga.Concreto, viga.Acero),
        _ => Desarrollo.Gancho(v, viga.Concreto, viga.Acero)
    };

    /// <summary>
    /// ¿Desde dónde se mide la longitud con doblez en el apoyo? Desde su paño en ductilidad baja
    /// (la sección crítica, 14.4.3.1); desde el paño del núcleo confinado en media (7.3.4.1.3) y
    /// alta (8.5.6.1).
    /// </summary>
    public static bool AnclajeDesdeElNucleo(Ductilidad d) => d != Ductilidad.Baja;

    /// <summary>
    /// El ancho que ocupan las varillas de una capa, cm: sus diámetros más las separaciones
    /// libres de 14.2.1 (el mayor de 2.5 cm, db y 1.5 veces el agregado) entre cada dos.
    /// </summary>
    public static double AnchoQueOcupan(IReadOnlyList<GrupoDeBarras> capa, double tamanoAgregado)
    {
        var n = capa.Sum(g => g.Cantidad);

        if (n == 0)
        {
            return 0;
        }

        var dbMax = capa.Max(g => g.Diametro.DiametroCm);
        return capa.Sum(g => g.Cantidad * g.Diametro.DiametroCm)
               + ((n - 1) * DoblecesYSeparaciones.LibreEnUnaCapa(dbMax, tamanoAgregado));
    }

    /// <summary>El ancho libre entre las caras interiores del estribo, donde van las varillas, cm.</summary>
    public static double AnchoDisponible(VigaDeConcreto viga) => viga.Bw - (2 * viga.AlPanoDelEstribo);

    /// <summary>Cuántas varillas de ese diámetro caben en una capa (14.2.1).</summary>
    public static int BarrasQueCaben(VigaDeConcreto viga, VarillaCorrugada v)
    {
        var libre = DoblecesYSeparaciones.LibreEnUnaCapa(v.DiametroCm, viga.TamanoAgregado);
        var n = (int)Math.Floor((AnchoDisponible(viga) + libre) / (v.DiametroCm + libre) + 1e-9);
        return Math.Max(n, 0);
    }

    /// <summary>
    /// La separación entre centros de las varillas de una capa repartidas en el ancho, cm: las de
    /// los extremos contra el estribo y las demás a partes iguales.
    /// </summary>
    public static double SeparacionEntreCentros(VigaDeConcreto viga, int barras, double dbMayor) =>
        barras <= 1 ? viga.Bw : (AnchoDisponible(viga) - dbMayor) / (barras - 1);
}
