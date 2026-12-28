namespace CadLink.Diseno.Concreto;

// ============================================================================
//  DETALLADO DEL REFUERZO (NTC-Concreto 2023, capítulo 14)
//
//  Longitudes de desarrollo a tensión, con doblez y a compresión, traslapes, dobleces estándar y
//  separaciones mínimas: lo que pide cualquier elemento para cortar, anclar o empalmar una varilla.
//
//  Las fórmulas de la NTC 2023 son las del ACI 318-19 en kg y cm (comentario a 14.4.2.7), con dos
//  diferencias a tener presentes:
//    - Ldh de una barra con doblez sigue la forma 0.075·fy·ψ/(λ√f'c)·db de versiones anteriores
//      del ACI, no la de db^1.5 del ACI 318-19 (14.4.3.1);
//    - las varillas mexicanas #10 y #12 no aparecen con su número en la tabla 14.4.2.4, que va por
//      «no. 7 a no. 11» y «no. 14 y no. 18». El #10 cae en el primer grupo. El #12 (38.1 mm) queda
//      entre el no. 11 (35.8 mm) y el no. 14 (43 mm); se le aplica el renglón «no. 7 a no. 11», que
//      es el del ACI para toda barra del no. 7 en adelante, y se avisa.
//
//  Adaptado de motor/core/cortes_teoricos.py y motor/columnas/empalmes.py de STRUCTURAL DESIGN
//  (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las constantes de la
//  E.060 peruana se reemplazaron por las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Las condiciones de una barra que se desarrolla o se traslapa a tensión.</summary>
/// <param name="SeparacionYRecubrimientoAmplios">
/// El primer renglón de la tabla 14.4.2.4: separación libre ≥ db, recubrimiento libre ≥ db y
/// estribos con al menos la cuantía mínima a lo largo de Ld; o separación libre ≥ 2db y
/// recubrimiento libre ≥ db. Si no, «otros casos», que pide un 50 % más.
/// </param>
/// <param name="BarraSuperior">Lleva más de 30 cm de concreto fresco debajo (ψp = 1.3).</param>
/// <param name="Epoxica">Cubierta con resina epoxi o galvanizada (ψe = 1.5 o 1.2).</param>
/// <param name="EpoxicaConPocoRecubrimiento">Epoxi con recubrimiento libre &lt; 3db o separación libre &lt; 6db (ψe = 1.5).</param>
public sealed record CondicionDeAnclaje(
    bool SeparacionYRecubrimientoAmplios = true, bool BarraSuperior = false, bool Epoxica = false,
    bool EpoxicaConPocoRecubrimiento = false)
{
    public static CondicionDeAnclaje Inferior { get; } = new();

    public static CondicionDeAnclaje Superior { get; } = new(BarraSuperior: true);
}

/// <summary>Las longitudes de desarrollo, en cm.</summary>
public static class Desarrollo
{
    /// <summary>
    /// Ld de una barra corrugada recta a tensión con la tabla 14.4.2.4, nunca menos de 30 cm
    /// (14.4.2.1). No lleva FR (14.4.1.3).
    /// </summary>
    public static double Tension(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, CondicionDeAnclaje? cond = null)
    {
        cond ??= CondicionDeAnclaje.Inferior;

        // La constante del denominador: no. 6 y menores, no. 7 a no. 11 (y el #12 mexicano).
        var chica = v.Octavos <= 6;
        var k = cond.SeparacionYRecubrimientoAmplios ? (chica ? 6.6 : 5.3) : (chica ? 4.4 : 3.5);

        var psiP = cond.BarraSuperior ? 1.3 : 1.0;
        var psiE = !cond.Epoxica ? 1.0 : cond.EpoxicaConPocoRecubrimiento ? 1.5 : 1.2;
        var pe = Math.Min(psiP * psiE, 1.7);

        var ld = a.Fy * pe * PsiGrado(a) / (k * c.Lambda * c.RaizFcDesarrollo) * v.DiametroCm;
        return Math.Max(ld, 30.0);
    }

    /// <summary>
    /// Ld con la ec. 14.4.2.5.a, que cuenta el recubrimiento y la separación reales:
    /// Ld = fy·ψp·ψe·ψt·ψg / (3.5λ√f'c·(cb + Ktr)/db) · db, con (cb + Ktr)/db ≤ 2.5.
    /// </summary>
    /// <param name="cb">El menor de la distancia del centro de la barra a la cara más cercana y la mitad de la separación a centros, cm.</param>
    /// <param name="ktr">
    /// Índice del refuerzo transversal, cm. Se usa Ktr = 0, que 14.4.2.5.1 permite siempre: la ec.
    /// 14.4.2.5.b del texto de la norma no se pudo leer con seguridad (sus constantes no son
    /// coherentes entre el SI y el MKS).
    /// </param>
    public static double TensionGeneral(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, double cb, CondicionDeAnclaje? cond = null, double ktr = 0)
    {
        cond ??= CondicionDeAnclaje.Inferior;
        var psiP = cond.BarraSuperior ? 1.3 : 1.0;
        var psiE = !cond.Epoxica ? 1.0 : cond.EpoxicaConPocoRecubrimiento ? 1.5 : 1.2;
        var psiT = v.Octavos <= 6 ? 0.8 : 1.0;
        var confinamiento = Math.Min(2.5, (cb + ktr) / v.DiametroCm);

        var ld = a.Fy * Math.Min(psiP * psiE, 1.7) * psiT * PsiGrado(a)
                 / (3.5 * c.Lambda * c.RaizFcDesarrollo * confinamiento) * v.DiametroCm;
        return Math.Max(ld, 30.0);
    }

    /// <summary>
    /// Ldh de una barra a tensión que termina en un doblez estándar de 90 o 180 grados (14.4.3.1):
    /// el mayor de 0.075·fy·ψe·ψr·ψc/(λ√f'c)·db, 8db y 15 cm. Se mide de la sección crítica al paño
    /// externo de la barra después del doblez.
    /// </summary>
    /// <param name="recubrimientoAmplio">
    /// ψr = 0.7: barra del no. 11 o menor, recubrimiento lateral normal al plano del doblez ≥ 6.5 cm
    /// y, si el doblez es de 90°, recubrimiento de la extensión ≥ 5 cm (tabla 14.4.3.2).
    /// </param>
    /// <param name="confinado">ψc = 0.8: dentro de estribos perpendiculares a Ldh con s ≤ 3db (tabla 14.4.3.2).</param>
    public static double Gancho(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, bool recubrimientoAmplio = false, bool confinado = false, bool epoxica = false)
    {
        var pequena = v.Octavos <= 11;
        var psiE = epoxica ? 1.2 : 1.0;
        var psiR = recubrimientoAmplio && pequena ? 0.7 : 1.0;
        var psiC = confinado && pequena ? 0.8 : 1.0;
        var ldh = 0.075 * a.Fy * psiE * psiR * psiC / (c.Lambda * c.RaizFcDesarrollo) * v.DiametroCm;
        return Math.Max(ldh, Math.Max(8 * v.DiametroCm, 15.0));
    }

    /// <summary>
    /// Ldc de una barra a compresión (14.4.9): el mayor de 0.075·fy·ψc/(λ√f'c)·db, 0.0044·fy·ψc·db y
    /// 20 cm. Los dobleces no cuentan a compresión (14.4.1.2).
    /// </summary>
    /// <param name="confinada">ψc = 0.75: zunchos o estribos cerrados del no. 4 a 10 cm o menos (tabla 14.4.9.3).</param>
    public static double Compresion(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, bool confinada = false)
    {
        var psiC = confinada ? 0.75 : 1.0;
        var l1 = 0.075 * a.Fy * psiC / (c.Lambda * c.RaizFcDesarrollo) * v.DiametroCm;
        var l2 = 0.0044 * a.Fy * psiC * v.DiametroCm;
        return Math.Max(Math.Max(l1, l2), 20.0);
    }

    /// <summary>
    /// La longitud de un traslape a tensión (tabla 14.5.2.1): clase A, el mayor de Ld y 30 cm, solo
    /// si el acero proporcionado es al menos el doble del requerido y se traslapa cuando mucho la
    /// mitad; clase B, el mayor de 1.3Ld y 30 cm, en los demás casos.
    /// </summary>
    /// <remarks>Ld no se reduce por exceso de refuerzo para calcular un traslape (14.5.1.6).</remarks>
    public static double TraslapeTension(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, CondicionDeAnclaje? cond = null, bool claseA = false) =>
        Math.Max((claseA ? 1.0 : 1.3) * Tension(v, c, a, cond), 30.0);

    /// <summary>¿El traslape a tensión puede ser clase A? (tabla 14.5.2.1).</summary>
    public static bool EsClaseA(double asProporcionada, double asRequerida, double fraccionTraslapada) =>
        asRequerida <= 0 || (asProporcionada / asRequerida >= 2.0 && fraccionTraslapada <= 0.5 + 1e-9);

    /// <summary>
    /// La longitud de un traslape a compresión, barras del no. 11 y menores (14.5.5.1): con fy ≤
    /// 4 200, el mayor de 0.0073·fy·db y 30 cm; con Grado 56, el mayor de (0.013fy − 24)db y 30 cm.
    /// En concreto Clase 2 con f'c &lt; 250 kg/cm² se multiplica por 4/3 (14.5.5.1.1).
    /// </summary>
    public static double TraslapeCompresion(VarillaCorrugada v, MaterialConcreto c, MaterialAcero a)
    {
        var l = a.Fy <= 4200.0 + 1e-6
            ? Math.Max(0.0073 * a.Fy * v.DiametroCm, 30.0)
            : Math.Max(((0.013 * a.Fy) - 24.0) * v.DiametroCm, 30.0);

        if (a.Fy > 5600.0 + 1e-6)
        {
            l = Math.Max(l, TraslapeTension(v, c, a));
        }

        return c.Clase == ClaseConcreto.Clase2 && c.Fc < 250.0 ? l * 4.0 / 3.0 : l;
    }

    /// <summary>ψg de la tabla 14.4.2.6: 1.0 en Grado 42 y 52, 1.15 en Grado 56, 1.3 en mayores.</summary>
    public static double PsiGrado(MaterialAcero a) => a.Fy <= 5200.0 + 1e-6 ? 1.0 : a.Fy <= 5600.0 + 1e-6 ? 1.15 : 1.3;

    /// <summary>¿La varilla no aparece con su número en las tablas de 14.4 (el #12 mexicano)?</summary>
    public static bool FueraDeLaTabla(VarillaCorrugada v) => v.Octavos > 11 && v.Octavos < 14;
}

/// <summary>Un doblez estándar: el diámetro interior y el tramo recto después del doblez, en cm.</summary>
public readonly record struct Doblez(double DiametroInterior, double TramoRecto);

/// <summary>Los dobleces estándar (14.3) y las separaciones mínimas entre barras (14.2).</summary>
public static class DoblecesYSeparaciones
{
    /// <summary>
    /// El doblez estándar de una barra longitudinal a tensión (tabla 14.3.1): diámetro interior de 6db
    /// del no. 3 al 8, 8db del 9 al 12 y 10db en mayores; tramo recto de 12db a 90° y el mayor de
    /// 4db y 6.5 cm a 180°.
    /// </summary>
    public static Doblez Longitudinal(VarillaCorrugada v, int grados)
    {
        var db = v.DiametroCm;
        var interior = v.Octavos <= 8 ? 6 * db : v.Octavos <= 12 ? 8 * db : 10 * db;
        var recto = grados >= 180 ? Math.Max(4 * db, 6.5) : 12 * db;
        return new Doblez(interior, recto);
    }

    /// <summary>
    /// El doblez de un estribo, grapa o zuncho (tabla 14.3.2): diámetro interior de 4db del no. 3 al 5
    /// (y el #2.5) y 6db del 6 al 8. Tramo recto: a 90°, el mayor de 6db y 8 cm del no. 3 al 5 y 12db
    /// del 6 al 8; a 135°, el mayor de 6db y 8 cm; a 180°, el mayor de 4db y 7 cm.
    /// </summary>
    /// <remarks>Para cualquier grado de ductilidad el estribo lleva dobleces de 135 grados, salvo zunchos y estribos circulares (14.3.4).</remarks>
    public static Doblez Estribo(VarillaCorrugada v, int grados)
    {
        var db = v.DiametroCm;
        var chica = v.Octavos <= 5;
        var interior = (chica ? 4 : 6) * db;
        var recto = grados >= 180 ? Math.Max(4 * db, 7.0)
            : grados >= 135 ? Math.Max(6 * db, 8.0)
            : chica ? Math.Max(6 * db, 8.0) : 12 * db;
        return new Doblez(interior, recto);
    }

    /// <summary>
    /// La separación libre mínima entre barras paralelas de una misma capa (14.2.1): el mayor de
    /// 2.5 cm, db y 1.5 veces el tamaño máximo del agregado.
    /// </summary>
    public static double LibreEnUnaCapa(double db, double tamanoAgregado = 2.0) => Math.Max(2.5, Math.Max(db, 1.5 * tamanoAgregado));

    /// <summary>La distancia vertical libre entre capas de una viga (14.2.2): el mayor de db y 2 cm.</summary>
    public static double EntreCapas(double db) => Math.Max(db, 2.0);

    /// <summary>
    /// La separación libre entre barras longitudinales de columnas, pedestales, puntales y elementos de
    /// borde de muros (14.2.3): el mayor de 1.5db, 1.5 veces el agregado y 4 cm.
    /// </summary>
    public static double LibreEnColumnas(double db, double tamanoAgregado = 2.0) =>
        Math.Max(1.5 * db, Math.Max(1.5 * tamanoAgregado, 4.0));
}
