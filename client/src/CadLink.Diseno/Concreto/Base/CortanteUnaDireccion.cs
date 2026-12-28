namespace CadLink.Diseno.Concreto;

// ============================================================================
//  FUERZA CORTANTE EN UNA DIRECCIÓN (NTC-Concreto 2023, 5.5)
//
//  La resistencia es la del concreto más la del acero transversal, cada una con su FR = 0.75:
//  VR = FR·Vc + FR·Vs (ec. 5.5.1.1). Lo que cambió respecto de las NTC anteriores, y que hay que
//  tener presente al leer una memoria vieja:
//
//    - Vc ya no depende de M/Vd; con refuerzo mínimo es 0.5λ√f'c·bw·d o 2λρw^(1/3)√f'c·bw·d,
//      con el término de la carga axial Pu/6Ag (ecs. 5.5.3.1.1);
//    - en elementos sin refuerzo en el alma —zapatas, losas gruesas— aparece el factor de tamaño
//      λs (ec. 5.5.3.2.1.b): un peralte grande resiste menos esfuerzo cortante;
//    - el límite de la sección es Vu ≤ FR(Vc + 2.2√f'c·bw·d) (ec. 5.5.2.2).
//
//  Adaptado de motor/core/cortante.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>La contribución del concreto y de qué ecuación salió.</summary>
/// <param name="Vc">Resistencia nominal del concreto, kg (sin FR).</param>
public sealed record ResistenciaDelConcreto(double Vc, string Ecuacion)
{
    /// <summary>VcR = FR·Vc, kg.</summary>
    public double VcR => FactoresDeResistencia.Cortante * Vc;
}

/// <summary>Las cuentas de cortante en una dirección.</summary>
public static class CortanteUnaDireccion
{
    /// <summary>
    /// Vc de un elemento no presforzado con al menos el refuerzo transversal mínimo (5.5.3.1). Se
    /// calculan las dos ecuaciones permitidas, 5.5.3.1.1.a y 5.5.3.1.1.b, y se usa la mayor: la norma
    /// permite «cualquiera de las dos».
    /// </summary>
    /// <param name="bw">Ancho del alma, cm (con el aumento por patín de 5.5.2.1 ya incluido en bwd si se usa <see cref="AreaEfectiva"/>).</param>
    /// <param name="d">Peralte efectivo, cm.</param>
    /// <param name="rhoW">Cuantía del acero de tensión, As/(bw·d).</param>
    /// <param name="pu">Carga axial, kg: positiva en compresión, negativa en tensión, cero en vigas.</param>
    /// <param name="ag">Área bruta, cm² (solo cuenta si hay carga axial).</param>
    public static ResistenciaDelConcreto ConRefuerzoMinimo(
        MaterialConcreto c, double bw, double d, double rhoW, double pu = 0, double ag = 0, double? bwd = null)
    {
        var area = bwd ?? (bw * d);
        var raiz = c.RaizFcCortante;

        // 5.5.3.1.2.b: Pu/6Ag no pasa de 0.05 f'c.
        var axial = ag > 0 ? Math.Min(pu / (6 * ag), 0.05 * c.Fc) : 0.0;

        var vcA = ((0.5 * c.Lambda * raiz) + axial) * area;
        var vcB = ((2.0 * c.Lambda * Math.Cbrt(Math.Max(rhoW, 0)) * raiz) + axial) * area;
        var (vc, ec) = vcA >= vcB ? (vcA, "5.5.3.1.1.a") : (vcB, "5.5.3.1.1.b");

        // 5.5.3.1.2.a: no más de 1.25√f'c·bw·d; no hace falta tomarlo menor que 0.25√f'c·bw·d,
        // salvo con tensión neta, donde el comentario permite contribuciones menores.
        var techo = 1.25 * raiz * area;
        var piso = 0.25 * raiz * area;

        if (vc > techo)
        {
            (vc, ec) = (techo, ec + ", limitada a 1.25√f'c·bw·d (5.5.3.1.2.a)");
        }
        else if (pu >= 0 && vc < piso)
        {
            (vc, ec) = (piso, ec + ", con el mínimo de 0.25√f'c·bw·d (5.5.3.1.2.a)");
        }

        return new ResistenciaDelConcreto(Math.Max(0, vc), ec);
    }

    /// <summary>
    /// Vc de un elemento sin refuerzo en el alma —zapatas, losas de cimentación, losas en una
    /// dirección gruesas— (5.5.3.2.1): (2λsλρw^(1/3)√f'c + Pu/6Ag)·bw·d, con el factor de tamaño
    /// λs = √(2/(1 + 0.04d)) ≤ 1, d en cm (ec. 5.5.3.2.1.b).
    /// </summary>
    public static ResistenciaDelConcreto SinRefuerzo(MaterialConcreto c, double bw, double d, double rhoW, double pu = 0, double ag = 0)
    {
        var lambdaS = FactorDeTamano(d);
        var axial = ag > 0 ? Math.Min(pu / (6 * ag), 0.05 * c.Fc) : 0.0;
        var vc = ((2.0 * lambdaS * c.Lambda * Math.Cbrt(Math.Max(rhoW, 0)) * c.RaizFcCortante) + axial) * bw * d;
        return new ResistenciaDelConcreto(Math.Max(0, vc), $"5.5.3.2.1.a con λs = {lambdaS:0.000}");
    }

    /// <summary>λs = √(2/(1 + 0.04d)) ≤ 1.0, con d en cm (ec. 5.5.3.2.1.b).</summary>
    public static double FactorDeTamano(double dCm) => Math.Min(1.0, Math.Sqrt(2.0 / (1.0 + (0.04 * dCm))));

    /// <summary>
    /// El bw·d con el aumento por patín en compresión de 5.5.2.1: se suman t² en vigas T e I y t²/2
    /// en vigas L.
    /// </summary>
    public static double AreaEfectiva(double bw, double d, double tPatin = 0, bool patinEnCompresion = false, bool unSoloLado = false) =>
        (bw * d) + (patinEnCompresion && tPatin > 0 ? (unSoloLado ? tPatin * tPatin / 2 : tPatin * tPatin) : 0);

    /// <summary>
    /// El límite de la sección (ec. 5.5.2.2): Vu ≤ FR(Vc + 2.2√f'c·bw·d). Si no se cumple, hay que
    /// agrandar la sección: ningún estribo lo arregla.
    /// </summary>
    public static Revision LimiteDeLaSeccion(double vu, double vc, MaterialConcreto c, double bw, double d) =>
        Revision.Resistencia(
            "Dimensiones de la sección por cortante", "NTC-Concreto 2023, 5.5.2.2",
            vu, FactoresDeResistencia.Cortante * (vc + (2.2 * c.RaizFcCortante * bw * d)), "kg",
            "Si no cumple, hay que aumentar la sección o el f'c.");

    /// <summary>Vs de estribos perpendiculares al eje: Av·fyt·d/s (ec. 5.5.3.6.1.b, sin FR), kg.</summary>
    /// <param name="av">Área de todas las ramas en la separación s, cm².</param>
    public static double Vs(double av, double fyt, double d, double s) => s > 0 ? av * fyt * d / s : 0.0;

    /// <summary>
    /// La separación de estribos que da la resistencia que falta: s = FR·Av·fyt·d/(Vu − FR·Vc).
    /// Infinito si el concreto basta solo.
    /// </summary>
    public static double SeparacionPorResistencia(double vu, double vc, double av, double fyt, double d)
    {
        var falta = vu - (FactoresDeResistencia.Cortante * vc);
        return falta <= 0 ? double.PositiveInfinity : FactoresDeResistencia.Cortante * av * fyt * d / falta;
    }
}
