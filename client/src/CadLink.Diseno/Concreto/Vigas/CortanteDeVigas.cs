using System.Globalization;

namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  CORTANTE EN VIGAS Y SUS ESTRIBOS (NTC-Concreto 2023, 5.5, 6.3.5.4, 6.3.7.6, 7.3.2.2, 7.3.3.2,
//  7.3.5.2, 8.3.4, 8.3.5 y 14.7.3)
//
//  Diseña (o revisa) los estribos de un tramo en tres zonas: la del extremo izquierdo, la central
//  y la del extremo derecho, que es como CadLink guarda la separación: «So-S-So» en cm.
//
//  LA FUERZA CORTANTE DE DISEÑO
//    - Ductilidad baja: la del análisis (envolvente factorizada) en cada punto.
//    - Media y alta: además, la de capacidad, Ve (8.3.5.1, al que remite 7.3.2.2.1): los momentos
//      probables Mpr de los dos extremos, del mismo sentido, más el cortante de la carga
//      gravitacional factorizada. Mpr se calcula con 1.25fy y FR = 1 (8.2.4) con el acero de cada
//      paño (VigaDeConcreto.MomentoProbable). Para cada sentido del sismo:
//          V(x) = Vg(x) ± (Mpr,i + Mpr,j)/Ln,
//      y se toma la envolvente de los dos y la del análisis (6.2.3.1.1.b pide VR ≥ Vu en toda
//      combinación). Vg(x) se supone lineal entre los dos valores del paño, exacto con carga
//      uniforme; los factores de carga NO se aplican aquí: Vg llega ya factorizado con la
//      combinación sísmica de la NTC-Criterios, como dato.
//    - Vc = 0 en la zona confinada (7.3.3.2 en media; 8.3.5.2 en alta, que además pide
//      Pu < Ag·f'c/20) cuando el cortante del sismo, (Mpr,i + Mpr,j)/Ln, es al menos la mitad de
//      Ve. 8.3.5.2 no dice en qué zona; se aplica en la confinada, como 7.3.3.2 y el ACI 318-19
//      18.6.5.2. El límite de la sección (5.5.2.2) se revisa con el Vc de la ecuación: anular Vc
//      no permite achicar la sección (comentario a 8.3.5.2).
//
//  LAS SEPARACIONES
//    - Por resistencia: s = FR·Av·fyt·d/(Vu − FR·Vc) (ec. 5.5.3.6.1.b), con fyt ≤ 4 200 kg/cm²
//      (tabla 2.4.2.2.4.a, fuerza cortante).
//    - Mínimo: Av/s ≥ máx(0.2√f'c, 3.5)·bw/fyt (tabla 6.3.5.4.4); la NTC lo pide en toda viga.
//    - Tabla 6.3.7.6.2.2: d/2 y 60 cm, o d/4 y 30 cm si Vs > 1.1√f'c·bw·d; y entre ramas a lo
//      ancho, d y 60 cm, o d/2 y 30 cm.
//    - Zona confinada de media (7.3.5.2.1.d): d/4, 8db (Grado 42; 6db en 56, 5db en 70), 24 de y
//      30 cm; de alta (8.3.4.3): d/4, 15 cm, 6db (Grado 42; 5db en 56, 4db en 70). Fuera de
//      ella, d/2 (7.3.5.2.3 y 8.3.4.5).
//    - Estribos cerrados (14.7.3.2.b): no más de 16 db de la varilla longitudinal más delgada
//      ni 48 db del estribo. Es un requisito general de los estribos cerrados, y la NTC solo
//      admite estribos cerrados en vigas (14.7.2.1); se aplica en todas las zonas.
//    - Torsión, si la hay: ph/8 y 30 cm, y el estribo exterior suma At/s (TorsionDeVigas).
//
//  LAS ZONAS
//    - Media y alta: la zona confinada mide 2h desde el paño (7.3.5.2.1.b, 8.3.4.1.a), con el
//      primer estribo a no más de 5 cm (7.3.5.2.1.c, 8.3.4.3).
//    - Baja: no hay zona confinada; los extremos se toman de Ln/4, que es como CadLink reparte
//      el alzado (L/4 – L/2 – L/4, CadLink.Cad.AlzadoCad.SeparacionesCm).
//    - Si en media o alta Ln/4 es menor que 2h, el alzado de CadLink dibujaría la separación
//      central dentro de la zona confinada: se avisa.
//
//  LAS RAMAS
//    - Al menos dos; las que pida la tabla 6.3.7.6.2.2 a lo ancho; cuatro en media si bw > 40 cm
//      (7.3.5.2.1.e); y en las zonas confinadas, soporte lateral de la varilla de esquina y de una
//      sí y otra no, sin varillas a más de 15 cm libres de una soportada (14.7.3.4, que piden
//      7.3.5.2.1.a y 8.3.4.2), con las soportadas a no más de 35 cm en alta (8.3.4.2).
//
//  Adaptado de motor/core/cortante.py (calcular_cortante_capacidad, espaciamientos_normativos,
//  separacion_por_corte) y de motor/core/detallador_continuo.py (_disenar_estribos,
//  _ramas_minimas) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
//  AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023. Del programa original
//  se quitó lo que era de la E.060: el sismo × 2.5 de muros y dual I, Mn sin 1.25fy y los
//  límites de separación de su capítulo 21.
// ============================================================================

/// <summary>Una estación de la envolvente de cortante del análisis.</summary>
/// <param name="X">Distancia desde el paño izquierdo, cm.</param>
/// <param name="Vu">Fuerza cortante de diseño en magnitud (envolvente factorizada), kg.</param>
public readonly record struct CortanteEnEstacion(double X, double Vu);

/// <summary>Estribos ya elegidos, para revisarlos en lugar de diseñarlos.</summary>
/// <param name="Estribo">La varilla del estribo.</param>
/// <param name="Ramas">Ramas en la sección.</param>
/// <param name="SeparacionIzquierda">Separación en la zona del extremo izquierdo, cm.</param>
/// <param name="SeparacionCentro">Separación en la zona central, cm.</param>
/// <param name="SeparacionDerecha">Separación en la zona del extremo derecho, cm.</param>
/// <param name="LongitudIzquierda">Largo de la zona izquierda, cm (0: 2h en media y alta, Ln/4 en baja).</param>
/// <param name="LongitudDerecha">Largo de la zona derecha, cm (0: igual que la izquierda).</param>
public sealed record EstribosDados(
    VarillaCorrugada Estribo, int Ramas, double SeparacionIzquierda, double SeparacionCentro, double SeparacionDerecha,
    double LongitudIzquierda = 0, double LongitudDerecha = 0);

/// <summary>Un tramo de viga para diseñar sus estribos.</summary>
/// <param name="Viga">La sección, sus materiales, su ductilidad y su estribo.</param>
/// <param name="ClaroLibre">Ln, de paño a paño, cm.</param>
/// <param name="ArmadoIzquierdo">El acero longitudinal en el paño izquierdo (fija Mpr, d y ρ).</param>
/// <param name="ArmadoDerecho">El acero longitudinal en el paño derecho.</param>
/// <param name="Cortantes">|Vu| del análisis a lo largo del claro (envolvente factorizada).</param>
/// <param name="CortanteGravitacionalIzquierdo">
/// Vg en el paño izquierdo para 8.3.5.1: el cortante isostático de la carga gravitacional
/// factorizada de la combinación con sismo, kg. Con carga uniforme wu, wu·Ln/2.
/// </param>
/// <param name="CortanteGravitacionalDerecho">Vg en el paño derecho, kg.</param>
/// <param name="ArmadoCentro">El acero al centro del claro (para ρ y d de la zona central); si no, el menor de los paños.</param>
/// <param name="CargaAxial">Pu de diseño con sismo, kg, compresión positiva (8.3.5.2.a).</param>
/// <param name="Diametros">Las varillas de estribo permitidas; si no, del #3 al #5.</param>
/// <param name="PasoDeSeparacion">A qué múltiplo se redondean hacia abajo las separaciones, cm.</param>
/// <param name="NudoIzquierdo">El paño izquierdo es una unión viga–columna: puede formarse ahí la articulación plástica.</param>
/// <param name="NudoDerecho">Lo mismo en el paño derecho.</param>
/// <param name="Torsion">La torsión del tramo, si la hay.</param>
/// <param name="Dados">Estribos ya elegidos para revisar; si no, se diseñan.</param>
/// <param name="SeparacionMinimaPractica">
/// Por debajo de esta separación se prueba un estribo más grueso o más ramas, cm. No es de la
/// norma: es para no proponer estribos a 5 cm cuando un #4 los deja a 10.
/// </param>
public sealed record TramoACortante(
    VigaDeConcreto Viga, double ClaroLibre, ArmadoDeSeccion ArmadoIzquierdo, ArmadoDeSeccion ArmadoDerecho,
    IReadOnlyList<CortanteEnEstacion> Cortantes, double CortanteGravitacionalIzquierdo = 0, double CortanteGravitacionalDerecho = 0,
    ArmadoDeSeccion? ArmadoCentro = null, double CargaAxial = 0, IReadOnlyList<VarillaCorrugada>? Diametros = null,
    double PasoDeSeparacion = 2.5, bool NudoIzquierdo = true, bool NudoDerecho = true, TorsionEnTramo? Torsion = null,
    EstribosDados? Dados = null, double SeparacionMinimaPractica = 7.5);

/// <summary>Los estribos de un tramo y sus revisiones.</summary>
public sealed class ResultadoDeCortante : ResultadoDeRevision
{
    /// <summary>A qué distancia del paño va el primer estribo, cm (7.3.5.2.1.c, 8.3.4.3).</summary>
    public const double PrimerEstribo = 5.0;

    /// <summary>La varilla del estribo.</summary>
    public VarillaCorrugada Estribo { get; init; } = CatalogoVarillas.Numero(3);

    /// <summary>Ramas del estribo en la sección.</summary>
    public int Ramas { get; init; } = 2;

    /// <summary>Por qué esas ramas.</summary>
    public string RazonDeLasRamas { get; init; } = string.Empty;

    /// <summary>Separación en la zona del extremo izquierdo, cm.</summary>
    public double SeparacionIzquierda { get; init; }

    /// <summary>Separación en la zona central, cm.</summary>
    public double SeparacionCentro { get; init; }

    /// <summary>Separación en la zona del extremo derecho, cm.</summary>
    public double SeparacionDerecha { get; init; }

    /// <summary>La longitud de la zona confinada que pide la norma, cm: 2h en media y alta; 0 en baja.</summary>
    public double LongitudConfinada { get; init; }

    /// <summary>El largo de la zona del extremo izquierdo con que se diseñó, cm.</summary>
    public double LongitudIzquierda { get; init; }

    /// <summary>El largo de la zona del extremo derecho, cm.</summary>
    public double LongitudDerecha { get; init; }

    /// <summary>Estribos de la zona izquierda, contando el primero a 5 cm.</summary>
    public int EstribosIzquierda { get; init; }

    /// <summary>Estribos de la zona derecha, contando el primero a 5 cm.</summary>
    public int EstribosDerecha { get; init; }

    /// <summary>Como lo guarda CadLink en la celda de separación: «10-20-10», en cm.</summary>
    public string FormatoCadLink { get; init; } = string.Empty;

    /// <summary>¿El alzado de CadLink (zonas de Ln/4) cubre las zonas extremas que pide la norma?</summary>
    public bool CubreAlzadoCadLink { get; init; }

    /// <summary>Mpr negativo del paño izquierdo, kg-cm (0 en baja).</summary>
    public double MprNegativoIzquierdo { get; init; }

    /// <summary>Mpr positivo del paño izquierdo, kg-cm.</summary>
    public double MprPositivoIzquierdo { get; init; }

    /// <summary>Mpr negativo del paño derecho, kg-cm.</summary>
    public double MprNegativoDerecho { get; init; }

    /// <summary>Mpr positivo del paño derecho, kg-cm.</summary>
    public double MprPositivoDerecho { get; init; }

    /// <summary>El cortante del sismo que gobierna en el extremo izquierdo, (Mpr,i + Mpr,j)/Ln, kg.</summary>
    public double CortanteSismicoIzquierdo { get; init; }

    /// <summary>El cortante del sismo que gobierna en el extremo derecho, kg.</summary>
    public double CortanteSismicoDerecho { get; init; }

    /// <summary>Ve en el paño izquierdo (8.3.5.1), kg.</summary>
    public double VeIzquierdo { get; init; }

    /// <summary>Ve en el paño derecho, kg.</summary>
    public double VeDerecho { get; init; }

    /// <summary>La fuerza cortante de diseño en el paño izquierdo: la mayor de Ve y la del análisis, kg.</summary>
    public double CortanteIzquierdo { get; init; }

    /// <summary>La fuerza cortante de diseño en el paño derecho, kg.</summary>
    public double CortanteDerecho { get; init; }

    /// <summary>La mayor fuerza cortante de diseño de la zona central, kg.</summary>
    public double CortanteCentro { get; init; }

    /// <summary>Vc que se usa en la zona izquierda (0 si se anula), kg.</summary>
    public double VcIzquierdo { get; init; }

    /// <summary>Vc que se usa en la zona derecha, kg.</summary>
    public double VcDerecho { get; init; }

    /// <summary>Vc de la zona central, kg.</summary>
    public double VcCentro { get; init; }

    /// <summary>¿Se anuló Vc en la zona izquierda (7.3.3.2, 8.3.5.2)?</summary>
    public bool VcNulaIzquierda { get; init; }

    /// <summary>¿Se anuló Vc en la zona derecha?</summary>
    public bool VcNulaDerecha { get; init; }

    /// <summary>La torsión de las zonas extremas, si se dio.</summary>
    public ResultadoDeTorsion? TorsionExtremos { get; init; }

    /// <summary>La torsión de la zona central, si se dio.</summary>
    public ResultadoDeTorsion? TorsionCentro { get; init; }

    private Func<double, double> _cortante = _ => 0;
    private Func<double, double> _resistencia = _ => 0;

    /// <summary>La fuerza cortante de diseño a x cm del paño izquierdo, kg: la mayor de la envolvente y de Ve.</summary>
    public double CortanteEn(double x) => _cortante(x);

    /// <summary>VR = FR(Vc + Vs) a x cm del paño izquierdo, con el Vc y los estribos de la zona donde cae, kg.</summary>
    public double ResistenciaEn(double x) => _resistencia(x);

    /// <summary>Fija las dos funciones de arriba; lo usa el diseño.</summary>
    internal void FijarFunciones(Func<double, double> cortante, Func<double, double> resistencia)
    {
        _cortante = cortante;
        _resistencia = resistencia;
    }
}

/// <summary>El diseño de estribos de vigas.</summary>
public static class CortanteDeVigas
{
    /// <summary>El cortante isostático de una carga uniforme en cada paño, wu·Ln/2, kg.</summary>
    /// <param name="wu">Carga gravitacional factorizada de la combinación con sismo, kg/cm.</param>
    /// <param name="claroLibre">Ln, cm.</param>
    public static double CortanteIsostaticoUniforme(double wu, double claroLibre) => wu * claroLibre / 2;

    /// <summary>Diseña los estribos del tramo, o revisa los dados.</summary>
    public static ResultadoDeCortante Disenar(TramoACortante t)
    {
        var viga = t.Viga;
        var c = viga.Concreto;
        var bw = viga.Bw;
        var h = viga.H;
        var ln = t.ClaroLibre;
        var ductil = viga.Ductilidad != Ductilidad.Baja;
        var alta = viga.Ductilidad == Ductilidad.Alta;
        var fyt = Math.Min(viga.AceroDeEstribos.Fy, 4200.0);
        var raiz = c.RaizFcCortante;
        var centro = t.ArmadoCentro;
        var avisos = new List<string>();

        double PeralteDe(ArmadoDeSeccion a) => Math.Min(viga.PeralteEfectivo(a, Lecho.Superior), viga.PeralteEfectivo(a, Lecho.Inferior));
        double CuantiaDe(ArmadoDeSeccion a, double d) => Math.Min(a.Superior.Area, a.Inferior.Area) / (bw * d);

        var dIzq = PeralteDe(t.ArmadoIzquierdo);
        var dDer = PeralteDe(t.ArmadoDerecho);
        var dCen = centro is null ? Math.Min(dIzq, dDer) : PeralteDe(centro);
        var ag = viga.AreaBruta;

        // Momentos probables (8.2.4) y cortante del sismo (8.3.5.1).
        var mprNegI = ductil && t.NudoIzquierdo ? viga.MomentoProbable(t.ArmadoIzquierdo, Lecho.Superior) : 0;
        var mprPosI = ductil && t.NudoIzquierdo ? viga.MomentoProbable(t.ArmadoIzquierdo, Lecho.Inferior) : 0;
        var mprNegD = ductil && t.NudoDerecho ? viga.MomentoProbable(t.ArmadoDerecho, Lecho.Superior) : 0;
        var mprPosD = ductil && t.NudoDerecho ? viga.MomentoProbable(t.ArmadoDerecho, Lecho.Inferior) : 0;
        var vm1 = (mprNegI + mprPosD) / ln;   // sismo que cuelga el extremo izquierdo
        var vm2 = (mprPosI + mprNegD) / ln;   // el del otro sentido
        var vgI = t.CortanteGravitacionalIzquierdo;
        var vgD = t.CortanteGravitacionalDerecho;

        double Vg(double x) => vgI - ((vgI + vgD) * x / ln);
        double Ve(double x) => ductil ? Math.Max(Math.Abs(Vg(x) + vm1), Math.Abs(Vg(x) - vm2)) : 0;
        double Vu(double x) => Interpolar(t.Cortantes, x);
        double Diseno(double x) => Math.Max(Vu(x), Ve(x));

        if (ductil && vgI == 0 && vgD == 0)
        {
            avisos.Add("No se dio el cortante de la carga gravitacional (8.3.5.1): Ve se calculó solo con los momentos probables.");
        }

        if (ductil && viga.Seccion.EsT)
        {
            avisos.Add("En la viga T, Mpr negativo no cuenta el acero de la losa dentro del ancho efectivo (8.2.4.a): si lo hay, "
                       + "agréguelo al lecho superior para no subestimar Ve.");
        }

        // El cortante del sismo que gobierna en cada extremo y la regla de Vc = 0.
        var veI = Ve(0);
        var veD = Ve(ln);
        var sismoI = Math.Abs(Vg(0) + vm1) >= Math.Abs(Vg(0) - vm2) ? vm1 : vm2;
        var sismoD = Math.Abs(Vg(ln) - vm2) >= Math.Abs(Vg(ln) + vm1) ? vm2 : vm1;
        var axialChica = !alta || t.CargaAxial < ag * c.Fc / 20;
        var vcNulaI = ductil && t.NudoIzquierdo && axialChica && sismoI >= veI / 2 && veI > 0;
        var vcNulaD = ductil && t.NudoDerecho && axialChica && sismoD >= veD / 2 && veD > 0;

        var vcRawI = CortanteUnaDireccion.ConRefuerzoMinimo(c, bw, dIzq, CuantiaDe(t.ArmadoIzquierdo, dIzq), t.CargaAxial, ag).Vc;
        var vcRawD = CortanteUnaDireccion.ConRefuerzoMinimo(c, bw, dDer, CuantiaDe(t.ArmadoDerecho, dDer), t.CargaAxial, ag).Vc;
        var vcCen = CortanteUnaDireccion.ConRefuerzoMinimo(c, bw, dCen,
            centro is null ? Math.Min(CuantiaDe(t.ArmadoIzquierdo, dIzq), CuantiaDe(t.ArmadoDerecho, dDer)) : CuantiaDe(centro, dCen),
            t.CargaAxial, ag).Vc;
        var vcI = vcNulaI ? 0 : vcRawI;
        var vcD = vcNulaD ? 0 : vcRawD;

        var incisoVc = alta ? "8.3.5.2" : "7.3.3.2";

        if (vcNulaI)
        {
            avisos.Add($"Zona confinada izquierda: el cortante del sismo, {sismoI:0} kg, es al menos la mitad de Ve = {veI:0} kg"
                       + (alta ? " y Pu < Ag·f'c/20" : string.Empty) + $": se desprecia Vc ({incisoVc}).");
        }

        if (vcNulaD)
        {
            avisos.Add($"Zona confinada derecha: el cortante del sismo, {sismoD:0} kg, es al menos la mitad de Ve = {veD:0} kg"
                       + (alta ? " y Pu < Ag·f'c/20" : string.Empty) + $": se desprecia Vc ({incisoVc}).");
        }

        // Las zonas: 2h confinada en media y alta en los extremos que son nudo; Ln/4 en los demás.
        var lConf = ductil ? 2 * h : 0;
        // Con estribos dados sin largo de zona, el de CadLink: Ln/4 (así los dibuja el alzado).
        var lzI = t.Dados is { } dI ? (dI.LongitudIzquierda > 0 ? dI.LongitudIzquierda : ln / 4)
            : ductil && t.NudoIzquierdo ? 2 * h : ln / 4;
        var lzD = t.Dados is { } dD ? (dD.LongitudDerecha > 0 ? dD.LongitudDerecha : dD.LongitudIzquierda > 0 ? dD.LongitudIzquierda : ln / 4)
            : ductil && t.NudoDerecho ? 2 * h : ln / 4;
        var sinCentro = lzI + lzD >= ln;

        var vI = Diseno(0);
        var vD = Diseno(ln);
        var vC = sinCentro ? 0 : MaximoEntre(t.Cortantes, lzI, ln - lzD, Diseno);

        // Torsión por zona.
        ResultadoDeTorsion? torE = null, torC = null;

        if (t.Torsion is { } tor)
        {
            torE = TorsionDeVigas.Revisar(viga, tor.TuExtremos, Math.Max(vI, vD), Math.Min(dIzq, dDer), Math.Min(vcI, vcD), tor.Tipo,
                t.CargaAxial, "Torsión en los extremos");
            torC = TorsionDeVigas.Revisar(viga, tor.TuCentro, vC, dCen, vcCen, tor.Tipo, t.CargaAxial, "Torsión en el centro");
        }

        // Las varillas de cada zona que fijan límites: la más delgada (8db, 6db, 16db) y, en toda
        // la viga, la más gruesa (14.7.3.3). La zona central tiene las del centro o, si no se dio,
        // las que comparten los dos paños (las corridas).
        static IReadOnlyList<LechoDeBarras> Lechos(ArmadoDeSeccion a) => new[] { a.Superior, a.Inferior }.Where(l => l.TieneBarras).ToList();
        var lechosIzq = Lechos(t.ArmadoIzquierdo);
        var lechosDer = Lechos(t.ArmadoDerecho);
        var lechosCen = centro is null ? lechosIzq.Concat(lechosDer).ToList() : Lechos(centro);
        static double Menor(IReadOnlyList<LechoDeBarras> l) => l.Count == 0 ? CatalogoVarillas.Numero(4).DiametroCm : l.Min(x => x.DiametroMenor);
        var dbMinCen = centro is null ? Math.Max(Menor(lechosIzq), Menor(lechosDer)) : Menor(lechosCen);
        var todos = lechosIzq.Concat(lechosDer).Concat(lechosCen).ToList();
        var dbMax = todos.Count == 0 ? CatalogoVarillas.Numero(4).DiametroCm : todos.Max(l => l.DiametroMayor);
        var estriboMinimo = dbMax > CatalogoVarillas.Numero(10).DiametroCm + 1e-9 ? 4.0 : 3.0;

        var zonas = new[]
        {
            new Zona("Extremo izquierdo", vI, vcI, vcRawI, dIzq, true, t.NudoIzquierdo, torE, Menor(lechosIzq), lechosIzq),
            new Zona("Centro del claro", vC, vcCen, vcCen, dCen, false, false, torC, dbMinCen, lechosCen),
            new Zona("Extremo derecho", vD, vcD, vcRawD, dDer, true, t.NudoDerecho, torE, Menor(lechosDer), lechosDer)
        };

        // Candidatos de estribo: de menos a más ramas y de menor a mayor diámetro.
        var diametros = (t.Diametros ?? CatalogoVarillas.DeEstribos).Where(v => v.Octavos >= estriboMinimo - 1e-9)
            .OrderBy(v => v.Octavos).ToList();

        if (diametros.Count == 0)
        {
            diametros.Add(CatalogoVarillas.Numero(estriboMinimo));
        }

        Eleccion? elegida = null;

        if (t.Dados is { } dados)
        {
            elegida = Evaluar(viga, zonas, dados.Estribo, dados.Ramas, fyt, raiz, t.PasoDeSeparacion,
                new[] { dados.SeparacionIzquierda, dados.SeparacionCentro, dados.SeparacionDerecha });
        }
        else
        {
            Eleccion? mejor = null;

            foreach (var ramas in new[] { 2, 3, 4, 5, 6 })
            {
                foreach (var v in diametros)
                {
                    var e = Evaluar(viga, zonas, v, ramas, fyt, raiz, t.PasoDeSeparacion, null);

                    if (ramas < e.RamasRequeridas)
                    {
                        continue;
                    }

                    if (e.Aceptable(t.SeparacionMinimaPractica))
                    {
                        elegida = e;
                        break;
                    }

                    if (mejor is null || e.SeparacionMenor > mejor.SeparacionMenor)
                    {
                        mejor = e;
                    }
                }

                if (elegida is not null)
                {
                    break;
                }
            }

            elegida ??= mejor ?? Evaluar(viga, zonas, diametros[^1], 2, fyt, raiz, t.PasoDeSeparacion, null);

            if (!elegida.Aceptable(t.SeparacionMinimaPractica))
            {
                avisos.Add($"La resistencia pide estribos a {elegida.SeparacionMenor:0.#} cm aun con {elegida.Ramas} ramas del "
                           + $"{elegida.Estribo.Nombre}: conviene revisar la sección.");
            }
        }

        var sI = elegida.Separaciones[0];
        var sC = sinCentro ? Math.Min(elegida.Separaciones[0], elegida.Separaciones[2]) : elegida.Separaciones[1];
        var sD = elegida.Separaciones[2];
        var nI = 1 + (int)Math.Ceiling(Math.Max(0, lzI - ResultadoDeCortante.PrimerEstribo) / sI - 1e-9);
        var nD = 1 + (int)Math.Ceiling(Math.Max(0, lzD - ResultadoDeCortante.PrimerEstribo) / sD - 1e-9);
        var cubre = Math.Max(lzI, lzD) <= (ln / 4) + 1e-9;

        if (ductil && !cubre)
        {
            avisos.Add($"El alzado de CadLink reparte las zonas L/4 – L/2 – L/4: con Ln/4 = {ln / 4:0.#} cm, menor que la zona "
                       + $"confinada de {Math.Max(lzI, lzD):0.#} cm, la separación central caería dentro de ella. Dibuje la zona "
                       + "confinada con su longitud real.");
        }

        if (alta)
        {
            avisos.Add($"Traslapes del refuerzo longitudinal: solo fuera de los nudos y de 2h = {2 * h:0} cm del paño, con estribos "
                       + $"cerrados a no más de d/4 ni 10 cm a lo largo del traslape (8.3.3.4): s ≤ {Math.Min(Math.Min(dIzq, dDer) / 4, 10):0.#} cm.");
        }
        else if (ductil)
        {
            avisos.Add($"Traslapes del refuerzo longitudinal: no dentro de los nudos ni a menos de 2h = {2 * h:0} cm del paño (7.3.5.1.2).");
        }

        var r = new ResultadoDeCortante
        {
            Estribo = elegida.Estribo,
            Ramas = elegida.Ramas,
            RazonDeLasRamas = elegida.Razon,
            SeparacionIzquierda = sI,
            SeparacionCentro = sC,
            SeparacionDerecha = sD,
            LongitudConfinada = lConf,
            LongitudIzquierda = lzI,
            LongitudDerecha = lzD,
            EstribosIzquierda = nI,
            EstribosDerecha = nD,
            FormatoCadLink = $"{Cm(sI)}-{Cm(sC)}-{Cm(sD)}",
            CubreAlzadoCadLink = cubre,
            MprNegativoIzquierdo = mprNegI,
            MprPositivoIzquierdo = mprPosI,
            MprNegativoDerecho = mprNegD,
            MprPositivoDerecho = mprPosD,
            CortanteSismicoIzquierdo = ductil ? sismoI : 0,
            CortanteSismicoDerecho = ductil ? sismoD : 0,
            VeIzquierdo = veI,
            VeDerecho = veD,
            CortanteIzquierdo = vI,
            CortanteDerecho = vD,
            CortanteCentro = vC,
            VcIzquierdo = vcI,
            VcDerecho = vcD,
            VcCentro = vcCen,
            VcNulaIzquierda = vcNulaI,
            VcNulaDerecha = vcNulaD,
            TorsionExtremos = torE,
            TorsionCentro = torC
        };

        r.Avisos.AddRange(avisos);
        AgregarRevisiones(r, t, zonas, elegida, new[] { sI, sC, sD }, sinCentro, estriboMinimo, lConf, fyt, raiz);

        var avElegida = elegida.Ramas * elegida.Estribo.AreaCm2;

        double Resistencia(double x)
        {
            var (vc, d, s) = x <= lzI ? (vcI, dIzq, sI) : x >= ln - lzD ? (vcD, dDer, sD) : (vcCen, dCen, sC);
            var vs = Math.Min(CortanteUnaDireccion.Vs(avElegida, fyt, d, s), 2.2 * raiz * bw * d);
            return FactoresDeResistencia.Cortante * (vc + vs);
        }

        r.FijarFunciones(Diseno, Resistencia);
        return r;
    }

    private static string Cm(double s) => s.ToString("0.#", CultureInfo.InvariantCulture);

    private static void AgregarRevisiones(
        ResultadoDeCortante r, TramoACortante t, IReadOnlyList<Zona> zonas, Eleccion e, IReadOnlyList<double> s, bool sinCentro,
        double estriboMinimo, double lConf, double fyt, double raiz)
    {
        var viga = t.Viga;
        var c = viga.Concreto;
        var bw = viga.Bw;
        var fr = FactoresDeResistencia.Cortante;
        var ab = e.Estribo.AreaCm2;
        var av = e.Ramas * ab;

        for (var i = 0; i < zonas.Count; i++)
        {
            if (i == 1 && sinCentro)
            {
                continue;
            }

            var z = zonas[i];

            if (z.EsExtremo)
            {
                var lim = CortanteUnaDireccion.LimiteDeLaSeccion(z.V, z.VcEcuacion, c, bw, z.D);
                r.Agregar(lim with { Concepto = $"{z.Nombre}: dimensiones de la sección por cortante", Clausula = ReglasDeVigas.Inciso("5.5.2.2") });
            }

            var vs = Math.Min(CortanteUnaDireccion.Vs(av, fyt, z.D, s[i]), 2.2 * raiz * bw * z.D);
            r.Agregar(Revision.Resistencia($"{z.Nombre}: fuerza cortante", ReglasDeVigas.Inciso("5.5.1.1 y 6.2.3.1.1.b"),
                z.V, fr * (z.Vc + vs), "kg",
                $"VR = FR(Vc + Vs), Vc = {z.Vc:0} kg, Vs = Av·fyt·d/s = {vs:0} kg con {e.Ramas} ramas del {e.Estribo.Nombre} @ {s[i]:0.#} cm"));

            r.Agregar(Revision.Maximo($"{z.Nombre}: separación de estribos", ReglasDeVigas.Inciso(e.Limites[i].Inciso),
                s[i], e.Limites[i].Valor, "cm", e.Limites[i].Texto));

            r.Agregar(Revision.Minimo($"{z.Nombre}: refuerzo mínimo por cortante, Av/s", ReglasDeVigas.Inciso("tabla 6.3.5.4.4"),
                av / s[i], Math.Max(0.2 * raiz, 3.5) * bw / fyt, "cm²/cm", "el mayor de 0.2√f'c·bw/fyt y 3.5bw/fyt"));

            r.Agregar(Revision.Minimo($"{z.Nombre}: separación libre entre estribos", ReglasDeVigas.Inciso("14.7.3.2.a"),
                s[i] - e.Estribo.DiametroCm, 1.5 * viga.TamanoAgregado, "cm", "al menos 1.5 veces el tamaño máximo del agregado"));

            if (z.Torsion is { Despreciable: false } tor)
            {
                var avS = Math.Max(0, z.V - (fr * z.Vc)) / (fr * fyt * z.D);
                TorsionDeVigas.RevisarEstribos(tor, viga, e.Estribo, e.Ramas, s[i], avS, z.Nombre);

                foreach (var rev in tor.Revisiones.Where(x => x.Concepto.StartsWith(z.Nombre, StringComparison.Ordinal)))
                {
                    r.Agregar(rev);
                }
            }
        }

        foreach (var tor in new[] { r.TorsionExtremos, r.TorsionCentro })
        {
            if (tor is null)
            {
                continue;
            }

            foreach (var rev in tor.Revisiones.Where(x => x.Concepto.StartsWith("Torsión", StringComparison.Ordinal)))
            {
                r.Agregar(rev);
            }

            r.Avisos.AddRange(tor.Avisos);
        }

        r.Agregar(Revision.Minimo("Diámetro del estribo", ReglasDeVigas.Inciso("14.7.3.3"), e.Estribo.DiametroCm,
            CatalogoVarillas.Numero(estriboMinimo).DiametroCm, "cm",
            estriboMinimo > 3 ? "#4 con varillas longitudinales mayores que el #10" : "#3 con varillas longitudinales hasta el #10"));
        r.Agregar(Revision.Minimo("Ramas del estribo", ReglasDeVigas.Inciso("6.3.7.6.2.2, 7.3.5.2.1.e, 8.3.4.2 y 14.7.3.4"),
            e.Ramas, e.RamasRequeridas, "", e.Razon));

        if (lConf > 0)
        {
            foreach (var (z, n, sz) in new[] { (zonas[0], r.EstribosIzquierda, s[0]), (zonas[2], r.EstribosDerecha, s[2]) })
            {
                if (!z.EsNudo)
                {
                    continue;
                }

                var inciso = viga.Ductilidad == Ductilidad.Alta ? "8.3.4.1.a y 8.3.4.3" : "7.3.5.2.1.b y c";
                var largo = t.Dados is null ? ResultadoDeCortante.PrimerEstribo + ((n - 1) * sz)
                    : z.Nombre.EndsWith("izquierdo", StringComparison.Ordinal) ? r.LongitudIzquierda : r.LongitudDerecha;
                r.Agregar(Revision.Minimo($"{z.Nombre}: longitud de la zona confinada", ReglasDeVigas.Inciso(inciso), largo, lConf, "cm",
                    $"2h desde el paño, el primer estribo a {ResultadoDeCortante.PrimerEstribo:0} cm"));
            }
        }
    }

    /// <summary>Interpola linealmente |Vu| en x; fuera del intervalo toma el extremo.</summary>
    private static double Interpolar(IReadOnlyList<CortanteEnEstacion> env, double x)
    {
        if (env.Count == 0)
        {
            return 0;
        }

        var orden = env.OrderBy(e => e.X).ToList();

        if (x <= orden[0].X)
        {
            return Math.Abs(orden[0].Vu);
        }

        for (var i = 1; i < orden.Count; i++)
        {
            if (x <= orden[i].X)
            {
                var (a, b) = (orden[i - 1], orden[i]);
                var f = b.X > a.X ? (x - a.X) / (b.X - a.X) : 0;
                return Math.Abs(a.Vu) + ((Math.Abs(b.Vu) - Math.Abs(a.Vu)) * f);
            }
        }

        return Math.Abs(orden[^1].Vu);
    }

    /// <summary>El máximo de una función lineal a trozos entre x0 y x1: en los extremos o en las estaciones.</summary>
    private static double MaximoEntre(IReadOnlyList<CortanteEnEstacion> env, double x0, double x1, Func<double, double> f)
    {
        var xs = new List<double> { x0, x1 };
        xs.AddRange(env.Select(e => e.X).Where(x => x > x0 && x < x1));
        return xs.Max(f);
    }

    /// <summary>Lo que se sabe de una zona antes de elegir el estribo.</summary>
    private sealed record Zona(
        string Nombre, double V, double Vc, double VcEcuacion, double D, bool EsExtremo, bool EsNudo, ResultadoDeTorsion? Torsion,
        double DiametroMenor, IReadOnlyList<LechoDeBarras> Lechos);

    /// <summary>Un límite de separación con su origen.</summary>
    private sealed record Limite(double Valor, string Inciso, string Texto);

    /// <summary>Un estribo candidato con lo que da en cada zona.</summary>
    private sealed record Eleccion(
        VarillaCorrugada Estribo, int Ramas, int RamasRequeridas, string Razon, IReadOnlyList<double> Separaciones,
        IReadOnlyList<double> PorResistencia, IReadOnlyList<Limite> Limites)
    {
        /// <summary>La separación adoptada más chica, cm.</summary>
        public double SeparacionMenor => Separaciones.Min();

        /// <summary>
        /// ¿Sirve? Si la resistencia no obliga a bajar de la separación práctica en ninguna zona
        /// (cuando la norma ya pide menos, no hay estribo que lo arregle).
        /// </summary>
        public bool Aceptable(double minimaPractica) =>
            Separaciones.Select((s, i) => s >= Math.Min(minimaPractica, Limites[i].Valor) - 1e-9 || PorResistencia[i] >= Limites[i].Valor)
                .All(ok => ok) && Separaciones.All(s => s >= 5.0 - 1e-9);
    }

    private static Eleccion Evaluar(
        VigaDeConcreto viga, IReadOnlyList<Zona> zonas, VarillaCorrugada v, int ramas, double fyt, double raiz,
        double paso, IReadOnlyList<double>? dadas)
    {
        var bw = viga.Bw;
        var fr = FactoresDeResistencia.Cortante;
        var ab = v.AreaCm2;
        var av = ramas * ab;
        var de = v.DiametroCm;
        var alta = viga.Ductilidad == Ductilidad.Alta;
        var media = viga.Ductilidad == Ductilidad.Media;
        var g = viga.Acero.Grado;

        var separaciones = new List<double>();
        var porResistencia = new List<double>();
        var limites = new List<Limite>();
        var ramasReq = 2;
        var razon = "dos ramas como mínimo";

        void Ramas(int n, string porque)
        {
            if (n > ramasReq)
            {
                ramasReq = n;
                razon = porque;
            }
        }

        // Ancho entre las ramas extremas, al eje del estribo.
        var anchoRamas = bw - (2 * (viga.Recubrimiento + (de / 2)));

        for (var i = 0; i < zonas.Count; i++)
        {
            var z = zonas[i];
            var d = z.D;
            var dbMin = z.DiametroMenor;
            var vs = Math.Max(0, (z.V / fr) - z.Vc);
            var grande = vs > 1.1 * raiz * bw * d;
            var candidatos = new List<Limite>
            {
                grande
                    ? new Limite(Math.Min(d / 4, 30), "tabla 6.3.7.6.2.2", $"Vs > 1.1√f'c·bw·d: el menor de d/4 = {d / 4:0.0} y 30 cm")
                    : new Limite(Math.Min(d / 2, 60), "tabla 6.3.7.6.2.2", $"Vs ≤ 1.1√f'c·bw·d: el menor de d/2 = {d / 2:0.0} y 60 cm"),
                new Limite(Math.Min(16 * dbMin, 48 * de), "14.7.3.2.b", $"estribo cerrado: el menor de 16db = {16 * dbMin:0.0} y 48de = {48 * de:0.0} cm")
            };

            // A lo ancho (tabla 6.3.7.6.2.2).
            var aTraves = grande ? Math.Min(d / 2, 30) : Math.Min(d, 60);
            Ramas(1 + (int)Math.Ceiling((anchoRamas / aTraves) - 1e-9), $"separación de ramas a lo ancho ≤ {aTraves:0.0} cm (tabla 6.3.7.6.2.2)");

            if (z.EsExtremo && z.EsNudo && (alta || media))
            {
                if (alta)
                {
                    var k = g <= 42 ? 6 : g <= 56 ? 5 : 4;
                    candidatos.Add(new Limite(Math.Min(Math.Min(d / 4, 15), k * dbMin), "8.3.4.3",
                        $"zona confinada: el menor de d/4 = {d / 4:0.0}, 15 cm y {k}db = {k * dbMin:0.0} cm"));
                }
                else
                {
                    var k = g <= 42 ? 8 : g <= 56 ? 6 : 5;
                    candidatos.Add(new Limite(Math.Min(Math.Min(d / 4, k * dbMin), Math.Min(24 * de, 30)), "7.3.5.2.1.d",
                        $"zona confinada: el menor de d/4 = {d / 4:0.0}, {k}db = {k * dbMin:0.0}, 24de = {24 * de:0.0} y 30 cm"));

                    if (bw > 40)
                    {
                        Ramas(4, "cuatro ramas con bw > 40 cm (7.3.5.2.1.e)");
                    }
                }

                foreach (var l in z.Lechos)
                {
                    var n = RamasPorSoporteLateral(viga, l, alta);
                    Ramas(n, alta ? "soporte lateral de las varillas a no más de 35 cm (8.3.4.2 y 14.7.3.4)"
                        : "soporte lateral de la varilla de esquina y de una sí y otra no (7.3.5.2.1.a y 14.7.3.4)");
                }
            }
            else if (alta || media)
            {
                candidatos.Add(new Limite(d / 2, alta ? "8.3.4.5" : "7.3.5.2.3", $"fuera de la zona confinada: d/2 = {d / 2:0.0} cm"));
            }

            if (z.Torsion is { Despreciable: false } tor)
            {
                candidatos.Add(new Limite(tor.SeparacionMaxima, "6.3.7.6.3.3", "torsión: el menor de ph/8 y 30 cm"));
            }

            var limite = candidatos.MinBy(x => x.Valor)!;
            var sAvMin = av * fyt / (Math.Max(0.2 * raiz, 3.5) * bw);
            var sV = CortanteUnaDireccion.SeparacionPorResistencia(z.V, z.Vc, av, fyt, d);

            if (z.Torsion is { Despreciable: false } t2)
            {
                var avS = Math.Max(0, z.V - (fr * z.Vc)) / (fr * fyt * d);
                sV = Math.Min(sV, TorsionDeVigas.SeparacionPorTorsionYCortante(t2, v, ramas, avS));
            }

            var resistencia = Math.Min(sV, sAvMin);
            var s = dadas is null ? Math.Floor((Math.Min(limite.Valor, resistencia) / paso) + 1e-9) * paso : dadas[i];

            separaciones.Add(dadas is null ? Math.Max(s, Math.Min(paso, 2.5)) : s);
            porResistencia.Add(resistencia);
            limites.Add(limite);
        }

        return new Eleccion(v, ramas, ramasReq, razon, separaciones, porResistencia, limites);
    }

    /// <summary>
    /// Las ramas que pide el soporte lateral de un lecho (14.7.3.4): la varilla de cada esquina y
    /// una sí y otra no, ninguna a más de 15 cm libres de una soportada, y en alta las soportadas
    /// a no más de 35 cm (8.3.4.2). Cuenta solo la capa 1, la más cercana a la cara.
    /// </summary>
    public static int RamasPorSoporteLateral(VigaDeConcreto viga, LechoDeBarras lecho, bool alta)
    {
        var n = lecho.BarrasEnCapa1;

        if (n <= 2)
        {
            return 2;
        }

        var db = lecho.Capa1.Max(g => g.Diametro.DiametroCm);
        var p = ReglasDeVigas.SeparacionEntreCentros(viga, n, db);

        // Recorrido de izquierda a derecha: desde una soportada se salta a la siguiente que deje
        // una sola libre en medio, si la libre queda a no más de 15 cm y las soportadas a no más de 35.
        var soportadas = 1;
        var i = 0;

        while (i < n - 1)
        {
            var salto = 1;

            if (i + 2 <= n - 1 && p - db <= 15.0 + 1e-9 && (!alta || 2 * p <= 35.0 + 1e-9))
            {
                salto = 2;
            }

            i += salto;
            soportadas++;
        }

        return soportadas;
    }
}
