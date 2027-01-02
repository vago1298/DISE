namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  EFECTOS DE ESBELTEZ: EL MÉTODO DE AMPLIFICACIÓN DE MOMENTOS (NTC-Concreto 2023, 3.3.5 y 3.3.6)
//
//  CUÁNDO SE DESPRECIAN (3.3.5.2.1.1): solo en miembros con extremos restringidos lateralmente y
//  H'/r < 34 − 12M1/M2. La NTC no pone el tope de 40 del ACI y la E.060. Con extremos NO
//  restringidos los efectos nunca se desprecian (3.3.5.2.2.2). Con extremos restringidos y
//  H'/r > 100 el método no vale: hace falta el análisis de segundo orden de 3.3.6 (3.3.5.2.2.1).
//
//  SIN DESPLAZAMIENTO LATERAL (3.3.5.2.4): Mc = Fab·M2, Fab = Cm/(1 − Pu/0.75Pc) ≥ 1,
//  Cm = 0.6 + 0.4M1/M2 ≥ 0.4, Pc = π²(EI)ef/H'², (EI)ef = 0.4EcIg/(1 + βdns). M2 no se toma menor
//  que Pu por la excentricidad mínima de 5.3.2 (el texto de 3.3.5.2.4.3 dice «5.2.3»: es errata, la
//  excentricidad mínima está en 5.3.2); si la mínima gobierna, Cm = 1. Con cargas entre apoyos,
//  Cm = 1 (3.3.5.2.4.4).
//
//  CON DESPLAZAMIENTO LATERAL (3.3.5.2.5): los momentos de los extremos se amplifican en su parte
//  «s», la de las cargas que desplazan lateralmente: M = Mns + Fas·Ms (ecs. 3.3.5.2.5.1.a y b), con
//  Fas = 1/(1 − λest) (λest = Wu·δi/(hi·Vi), ec. 3.3.5.2.5.2.c) o 1/(1 − ΣPu/0.75ΣPc), o de un
//  análisis de segundo orden (Fas = 1, los momentos ya traen el P-Δ). Si además
//  H'/r ≥ 35/√(Pu/(f'c·Ag)), se revisa la amplificación a lo largo del miembro con 3.3.5.2.4.1 y
//  esos M1 y M2 (3.3.5.2.5.5).
//
//  El programa original solo tenía marcos sin desplazamiento, con k = βd = Cm = 1, y venía apagado
//  por omisión (problema 4 de la revisión técnica). Aquí están los dos casos y se aplican siempre:
//  si no se dan datos, la columna se supone restringida con k = 1 y βdns de la combinación (0.6
//  por omisión, el valor que el comentario de 3.3.5.2.4.1 acepta para simplificar).
//
//  Adaptado de motor/columnas/esbeltez.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Los datos de esbeltez de una columna en una dirección de flexión.</summary>
public sealed class DatosDeEsbeltez
{
    /// <summary>
    /// ¿Extremos restringidos lateralmente (sin desplazamiento lateral apreciable, 3.3.5.1.2)? Ver
    /// <see cref="EsbeltezDeColumnas.EsRestringida"/> para el criterio b) de esa sección.
    /// </summary>
    public bool Restringida { get; init; } = true;

    /// <summary>
    /// El factor de longitud efectiva k (3.3.5.1.3): del nomograma o de la ec. 3.3.5.1.3.b en
    /// restringidas; 1 es conservador. En no restringidas, para Pc se usa al menos 1 (3.3.5.2.5.2).
    /// </summary>
    public double FactorK { get; init; } = 1.0;

    /// <summary>La longitud libre H, cm; 0 para tomar la altura libre de la columna.</summary>
    public double Longitud { get; init; }

    /// <summary>
    /// El factor Fas de 3.3.5.2.5.2 calculado con los datos del entrepiso (ver
    /// <see cref="EsbeltezDeColumnas.FasPorIndiceDeEstabilidad"/> y
    /// <see cref="EsbeltezDeColumnas.FasPorCargasCriticas"/>). Si no se da en una columna no
    /// restringida, se estima con la columna sola y se avisa.
    /// </summary>
    public double? Fas { get; init; }

    /// <summary>Los momentos del análisis ya son de segundo orden (P-Δ): Fas = 1 (3.3.5.2.5.2.c).</summary>
    public bool SegundoOrden { get; init; }

    /// <summary>Hay cargas transversales entre los apoyos: Cm = 1 (3.3.5.2.4.4).</summary>
    public bool CargasEntreApoyos { get; init; }

    /// <summary>
    /// βds para el Pc de las columnas no restringidas (3.3.5.2.5.2 lo usa en lugar de βdns): la
    /// fracción sostenida del cortante de entrepiso; 0 con sismo o viento.
    /// </summary>
    public double BetaDs { get; init; }
}

/// <summary>La amplificación de momentos de una combinación en una dirección de flexión.</summary>
/// <param name="Eje">La flexión revisada.</param>
/// <param name="EsbeltezEfectiva">H'/r.</param>
/// <param name="LimiteParaDespreciar">34 − 12M1/M2 (3.3.5.2.1.1); infinito negativo si no se puede despreciar.</param>
/// <param name="Despreciable">Se despreciaron los efectos de esbeltez.</param>
/// <param name="Restringida">Extremos restringidos lateralmente.</param>
/// <param name="Fas">Factor de los extremos (3.3.5.2.5.2); 1 en restringidas.</param>
/// <param name="MomentoInferior">Momento del extremo inferior ya amplificado por Fas, kg-cm.</param>
/// <param name="MomentoSuperior">Momento del extremo superior ya amplificado por Fas, kg-cm.</param>
/// <param name="RevisarALoLargo">Hay que revisar Mc a lo largo del miembro (3.3.5.2.4 o 3.3.5.2.5.5).</param>
/// <param name="M2">El mayor momento de los extremos usado para Mc (con la excentricidad mínima), con su signo, kg-cm.</param>
/// <param name="Cm">El factor Cm.</param>
/// <param name="Pc">La carga crítica, kg; con Fas infinito, la de la columna sola si Fas se estimó con ella, o 0 si vino del entrepiso.</param>
/// <param name="Fab">El factor Fab (infinito si Pu ≥ 0.75Pc, o si Fas es infinito: entonces la columna es inestable).</param>
/// <param name="Mc">El momento amplificado Fab·M2 con el signo de M2, kg-cm.</param>
/// <param name="McSinMinimo">
/// El momento amplificado con el M2 del análisis, sin la excentricidad mínima, kg-cm: el que acompaña
/// al otro eje cuando en ese otro se aplica la mínima (se aplica en cada eje por separado).
/// </param>
/// <param name="Nota">Cómo se obtuvo, para la memoria.</param>
public sealed record ResultadoDeEsbeltez(
    EjeDeFlexion Eje, double EsbeltezEfectiva, double LimiteParaDespreciar, bool Despreciable, bool Restringida, double Fas,
    double MomentoInferior, double MomentoSuperior, bool RevisarALoLargo, double M2, double Cm, double Pc, double Fab, double Mc,
    double McSinMinimo, string Nota)
{
    /// <summary>¿La columna es estable con esta carga (Pu &lt; 0.75Pc, y Fas finito en las no restringidas)?</summary>
    public bool Estable => double.IsFinite(Fab);
}

/// <summary>Las cuentas de esbeltez de 3.3.5.</summary>
public static class EsbeltezDeColumnas
{
    /// <summary>
    /// El criterio b) de 3.3.5.1.2 para suponer extremos restringidos: Q·δi/hi ≤ 0.08·Vi/Wu
    /// (ec. 3.3.5.1.2).
    /// </summary>
    /// <param name="q">Factor de comportamiento sísmico Q.</param>
    /// <param name="desplazamientoRelativo">δi, desplazamiento relativo del entrepiso producido por Vi, cm.</param>
    /// <param name="alturaDeEntrepiso">hi, entre ejes, cm.</param>
    /// <param name="cortanteDeEntrepiso">Vi, kg.</param>
    /// <param name="cargaAcumulada">Wu, las cargas muertas y vivas de diseño acumuladas desde arriba hasta el entrepiso, kg.</param>
    /// <remarks>
    /// La ecuación sale del texto en un orden revuelto (δiVi arriba, Q ≤ 0.08 en medio y hiWu abajo):
    /// es Q·δi/hi ≤ 0.08·Vi/Wu, la forma de la NTC 2017, equivalente a Q·Wu·δi/(hi·Vi) ≤ 0.08.
    /// </remarks>
    public static bool EsRestringida(double q, double desplazamientoRelativo, double alturaDeEntrepiso, double cortanteDeEntrepiso, double cargaAcumulada) =>
        q * desplazamientoRelativo / alturaDeEntrepiso <= 0.08 * cortanteDeEntrepiso / cargaAcumulada;

    /// <summary>El índice de estabilidad λest = Wu·δi/(hi·Vi) (ec. 3.3.5.2.5.2.c; ya sin Q, como dice su comentario).</summary>
    public static double IndiceDeEstabilidad(double cargaAcumulada, double desplazamientoRelativo, double alturaDeEntrepiso, double cortanteDeEntrepiso) =>
        cargaAcumulada * desplazamientoRelativo / (alturaDeEntrepiso * cortanteDeEntrepiso);

    /// <summary>
    /// Fas = 1/(1 − λest) ≥ 1 (ec. 3.3.5.2.5.2.a); infinito si λest ≥ 1. Si pasa de 1.5 la norma
    /// pide usar la ec. 3.3.5.2.5.2.b o un análisis de segundo orden (3.3.5.2.5.3).
    /// </summary>
    public static double FasPorIndiceDeEstabilidad(double indice) => indice >= 1 ? double.PositiveInfinity : Math.Max(1.0, 1.0 / (1.0 - indice));

    /// <summary>Fas = 1/(1 − ΣPu/0.75ΣPc) ≥ 1 (ec. 3.3.5.2.5.2.b); infinito si ΣPu ≥ 0.75ΣPc.</summary>
    public static double FasPorCargasCriticas(double sumaPu, double sumaPc)
    {
        var razon = sumaPu / (0.75 * sumaPc);
        return razon >= 1 ? double.PositiveInfinity : Math.Max(1.0, 1.0 / (1.0 - razon));
    }

    /// <summary>(EI)ef = 0.4·Ec·Ig/(1 + β), kg-cm² (ec. 3.3.5.2.4.1.e); β es βdns (o βds en no restringidas).</summary>
    public static double RigidezEfectiva(MaterialConcreto c, double ig, double beta) => 0.4 * c.Ec * ig / (1.0 + Math.Clamp(beta, 0.0, 1.0));

    /// <summary>Pc = π²(EI)ef/H'², kg (ec. 3.3.5.2.4.1.d).</summary>
    public static double CargaCritica(double rigidezEfectiva, double longitudEfectiva) => Math.PI * Math.PI * rigidezEfectiva / (longitudEfectiva * longitudEfectiva);

    /// <summary>El límite de 3.3.5.2.1.1: H'/r &lt; 34 − 12M1/M2.</summary>
    public static double LimiteParaDespreciar(double m1SobreM2) => 34.0 - (12.0 * m1SobreM2);

    /// <summary>Cm = 0.6 + 0.4M1/M2 ≥ 0.4 (ec. 3.3.5.2.4.1.c).</summary>
    public static double Cm(double m1SobreM2) => Math.Max(0.4, 0.6 + (0.4 * m1SobreM2));

    /// <summary>
    /// M1/M2 con su signo: positivo en curvatura sencilla (los dos momentos de los extremos del
    /// mismo signo en la convención de la sección), negativo en doble; 1 si los dos son cero
    /// (3.3.5.2.1.1).
    /// </summary>
    public static double RelacionDeMomentos(double mInferior, double mSuperior)
    {
        var mayor = Math.Max(Math.Abs(mInferior), Math.Abs(mSuperior));

        if (mayor < 1e-9)
        {
            return 1.0;
        }

        var menor = Math.Min(Math.Abs(mInferior), Math.Abs(mSuperior));
        var signo = mInferior * mSuperior >= 0 ? 1.0 : -1.0;
        return signo * menor / mayor;
    }

    /// <summary>
    /// La amplificación de los momentos de una combinación en una dirección de flexión (3.3.5.2).
    /// </summary>
    /// <param name="seccion">La sección (Ig, Ag, la excentricidad mínima).</param>
    /// <param name="eje">La flexión revisada: X para Mx, Y para My.</param>
    /// <param name="pu">Carga axial de diseño, kg (compresión positiva).</param>
    /// <param name="mInferior">Momento de diseño en el extremo inferior, kg-cm, en la convención de la sección.</param>
    /// <param name="mSuperior">En el extremo superior.</param>
    /// <param name="mInferiorLateral">La parte de <paramref name="mInferior"/> que producen las cargas que desplazan lateralmente (Ms), kg-cm.</param>
    /// <param name="mSuperiorLateral">La parte lateral de <paramref name="mSuperior"/>.</param>
    /// <param name="betaDns">βdns de la combinación (3.3.5.2.4.2), no más de 1.</param>
    /// <param name="datos">Restricción, k, Fas.</param>
    /// <param name="alturaLibre">H de la columna, cm (si <see cref="DatosDeEsbeltez.Longitud"/> es 0).</param>
    public static ResultadoDeEsbeltez Amplificar(
        SeccionArmada seccion, EjeDeFlexion eje, double pu, double mInferior, double mSuperior, double mInferiorLateral,
        double mSuperiorLateral, double betaDns, DatosDeEsbeltez datos, double alturaLibre)
    {
        var inercias = seccion.Forma.InerciasCentroidales;
        var ig = eje == EjeDeFlexion.X ? inercias.Ixx : inercias.Iyy;
        var r = Math.Sqrt(ig / seccion.Ag);
        var h = datos.Longitud > 0 ? datos.Longitud : alturaLibre;
        var k = datos.FactorK;
        var esbeltez = k * h / r;
        var mMinimo = Math.Max(pu, 0) * seccion.ExcentricidadMinima(eje);
        var c = seccion.Concreto;

        if (datos.Restringida)
        {
            var relacion = RelacionDeMomentos(mInferior, mSuperior);
            var limite = LimiteParaDespreciar(relacion);

            if (esbeltez < limite || pu <= 0)
            {
                return new ResultadoDeEsbeltez(eje, esbeltez, limite, true, true, 1.0, mInferior, mSuperior, false,
                    Mayor(mInferior, mSuperior), 1.0, double.PositiveInfinity, 1.0, Mayor(mInferior, mSuperior), Mayor(mInferior, mSuperior),
                    pu <= 0 ? "sin compresión: no hay efectos de esbeltez" : $"H'/r = {esbeltez:0.0} < 34 − 12M1/M2 = {limite:0.0}: se desprecian (3.3.5.2.1.1)");
            }

            var (m2, cm, pc, fab, mc, mcSinMinimo, nota) = Fab(c, ig, k * h, pu, mInferior, mSuperior, mMinimo, betaDns, datos.CargasEntreApoyos);
            return new ResultadoDeEsbeltez(eje, esbeltez, limite, false, true, 1.0, mInferior, mSuperior, true, m2, cm, pc, fab, mc, mcSinMinimo,
                $"restringida, H'/r = {esbeltez:0.0} ≥ {limite:0.0}; {nota}");
        }

        // No restringida: los extremos se amplifican en su parte lateral (3.3.5.2.5.1).
        double fas;
        string origen;

        if (datos.SegundoOrden)
        {
            fas = 1.0;
            origen = "Fas = 1: los momentos ya son de segundo orden (3.3.5.2.5.2.c)";
        }
        else if (datos.Fas is double dado)
        {
            fas = Math.Max(1.0, dado);
            origen = $"Fas = {fas:0.000} del entrepiso (3.3.5.2.5.2)"
                     + (fas > 1.5 ? "; si salió de la ec. 3.3.5.2.5.2.a y pasa de 1.5, 3.3.5.2.5.3 pide la ec. b o un análisis de segundo orden" : string.Empty);
        }
        else
        {
            // Sin los datos del entrepiso: ΣPu/ΣPc con la columna sola, k ≥ 1 y βds (3.3.5.2.5.2.b).
            var pcSola = CargaCritica(RigidezEfectiva(c, ig, datos.BetaDs), Math.Max(1.0, k) * h);
            fas = FasPorCargasCriticas(Math.Max(pu, 0), pcSola);
            origen = $"Fas = {fas:0.000} estimado con la columna sola (Pu/0.75Pc, Pc = {pcSola:0}); la ec. 3.3.5.2.5.2.b pide las sumas del entrepiso";
        }

        if (!double.IsFinite(fas))
        {
            // Fas infinito: ΣPu ≥ 0.75ΣPc (o λest ≥ 1), el entrepiso es inestable y los momentos de los
            // extremos no se pueden amplificar (3.3.5.2.5.2). Se devuelve inestable (Fab infinito), con
            // la Pc de la columna sola si Fas se estimó con ella (para la revisión Pu < 0.75Pc) o 0 si
            // vino del entrepiso, y los momentos sin amplificar, solo como referencia. Antes salía
            // estable, con los momentos infinitos (o NaN si la parte lateral era cero) y sin aviso.
            var pcInestable = datos.SegundoOrden || datos.Fas is not null ? 0.0 : CargaCritica(RigidezEfectiva(c, ig, datos.BetaDs), Math.Max(1.0, k) * h);
            return new ResultadoDeEsbeltez(eje, esbeltez, double.NegativeInfinity, false, false, fas, mInferior, mSuperior, false,
                Mayor(mInferior, mSuperior), 1.0, pcInestable, double.PositiveInfinity, Mayor(mInferior, mSuperior), Mayor(mInferior, mSuperior),
                $"no restringida (3.3.5.2.2.2); {origen}: inestable, Fas infinito (3.3.5.2.5.2); momentos sin amplificar");
        }

        var mi = mInferior - mInferiorLateral + (fas * mInferiorLateral);
        var ms = mSuperior - mSuperiorLateral + (fas * mSuperiorLateral);
        var aLoLargo = pu > 0 && esbeltez >= 35.0 / Math.Sqrt(pu / (c.Fc * seccion.Ag));

        if (!aLoLargo)
        {
            return new ResultadoDeEsbeltez(eje, esbeltez, double.NegativeInfinity, false, false, fas, mi, ms, false,
                Mayor(mi, ms), 1.0, double.PositiveInfinity, 1.0, Mayor(mi, ms), Mayor(mi, ms),
                $"no restringida (3.3.5.2.2.2); {origen}; H'/r = {esbeltez:0.0} < 35/√(Pu/f'cAg): sin revisión a lo largo (3.3.5.2.5.5)");
        }

        // 3.3.5.2.5.5: Mc de 3.3.5.2.4.1 con M1 y M2 amplificados. Se toma k = 1 para Pc: la
        // longitud entre puntos restringidos del propio miembro.
        var (m2b, cmb, pcb, fabb, mcb, mcbSinMinimo, notab) = Fab(c, ig, h, pu, mi, ms, mMinimo, betaDns, datos.CargasEntreApoyos);
        return new ResultadoDeEsbeltez(eje, esbeltez, double.NegativeInfinity, false, false, fas, mi, ms, true, m2b, cmb, pcb, fabb, mcb, mcbSinMinimo,
            $"no restringida; {origen}; H'/r = {esbeltez:0.0} ≥ 35/√(Pu/f'cAg): revisión a lo largo (3.3.5.2.5.5), {notab}");
    }

    /// <summary>Mc = Fab·M2 de 3.3.5.2.4.1, con y sin la excentricidad mínima.</summary>
    private static (double M2, double Cm, double Pc, double Fab, double Mc, double McSinMinimo, string Nota) Fab(
        MaterialConcreto c, double ig, double longitudEfectiva, double pu, double mInferior, double mSuperior, double mMinimo,
        double betaDns, bool cargasEntreApoyos)
    {
        var m2 = Mayor(mInferior, mSuperior);
        var relacion = RelacionDeMomentos(mInferior, mSuperior);
        var cm = cargasEntreApoyos ? 1.0 : Cm(relacion);
        var nota = cargasEntreApoyos ? "Cm = 1 por cargas entre apoyos (3.3.5.2.4.4)" : $"Cm = {cm:0.000}";
        var pc = CargaCritica(RigidezEfectiva(c, ig, betaDns), longitudEfectiva);
        double Amplificador(double cmi) => pu >= 0.75 * pc ? double.PositiveInfinity : Math.Max(1.0, cmi / (1.0 - (pu / (0.75 * pc))));
        var sinMinimo = Amplificador(cm) * m2;

        if (Math.Abs(m2) < mMinimo)
        {
            m2 = (m2 < 0 ? -1 : 1) * mMinimo;
            cm = 1.0;
            nota = "M2 = Pu·emín y Cm = 1 (3.3.5.2.4.3 con la excentricidad mínima de 5.3.2)";
        }

        var fab = Amplificador(cm);
        return (m2, cm, pc, fab, fab * m2, double.IsNaN(sinMinimo) ? 0.0 : sinMinimo, $"{nota}, Pc = {pc:0}, Fab = {fab:0.000}");
    }

    /// <summary>El de mayor valor absoluto, con su signo.</summary>
    private static double Mayor(double a, double b) => Math.Abs(a) >= Math.Abs(b) ? a : b;
}
