namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  TORSIÓN EN VIGAS (NTC-Concreto 2023, 5.8, 6.2.3.4, 6.3.2.5, 6.3.5.5, 6.3.7.5 y 6.3.7.6.3)
//
//  Lo que se calcula, en este orden:
//
//    1. Acp y pcp de la sección (5.8.1.3: en una T se cuenta la losa a cada lado hasta la
//       proyección del alma bajo la losa, no más de 4t; se desprecia si con ella Acp²/pcp baja).
//    2. El umbral Tch = 0.27λ√f'c(Acp²/pcp) (tabla 5.8.2.5.1.a): con Tu < FR·Tch la torsión se
//       desprecia (5.8.2.5.1) y no hacen falta los mínimos de 6.3.5.5 ni el detallado de 6.3.7.5
//       y 6.3.7.6.3 (6.2.3.4.1).
//    3. Torsión de compatibilidad (5.8.2.3): en una estructura hiperestática donde la torsión
//       baja al agrietarse el elemento, Tu puede reducirse a Tcr = λ√f'c(Acp²/pcp) (tabla
//       5.8.2.3.1), redistribuyendo momentos y cortantes. En la de equilibrio (5.8.2.2) Tu queda
//       como sale del análisis. El texto dice «Tcr», sin FR; el ACI 318-19 22.7.3.2 permite φTcr.
//       Aquí se sigue la NTC, que pide un 33 % más de refuerzo que el ACI.
//    4. Las dimensiones de la sección (ec. 5.8.3.1.2.a, sección maciza):
//       √[(Vu/bw·d)² + (Tu·ph/1.7Aoh²)²] ≤ FR(Vc/bw·d + 2√f'c).
//    5. El refuerzo: At/s = Tu/(FR·2·Ao·fyt·cotθ) con θ = 45° y Ao = 0.85Aoh (5.8.3.2.2,
//       5.8.3.2.3.1.a); Al = (At/s)·ph·(fyt/fy)·cot²θ (5.8.3.2.3). Para torsión, fyt y fy no
//       pasan de 4 200 kg/cm², el refuerzo longitudinal y el transversal (tabla 2.4.2.2.4.a).
//    6. Los mínimos: (Av + 2At)/s ≥ máx(0.2√f'c, 3.5)·bw/fyt (6.3.5.5.2, el total de las ramas)
//       y Al,mín = el menor de 1.33√f'c·Acp/fy − (At/s)·ph·fyt/fy y 1.33√f'c·Acp/fy −
//       (1.75bw/fyt)·ph·fyt/fy (6.3.5.5.3).
//    7. El detallado: estribos cerrados a no más de ph/8 ni 30 cm (6.3.7.6.3.3); barras
//       longitudinales repartidas en el perímetro a no más de 30 cm, una en cada esquina, de
//       diámetro ≥ 0.042s y no menor que el #3 (6.3.7.5.1 y .2), extendidas bt + d más allá de
//       donde las pide el análisis (6.3.7.5.3).
//
//  El refuerzo de torsión se SUMA al de cortante y al de flexión (6.2.3.4.3): CortanteDeVigas
//  lo suma a los estribos y el detallador aparta Al de los lechos y de la piel.
//
//  La reducción de Al en la zona de compresión por flexión de 6.3.4.4 no se aplica: queda del
//  lado de la seguridad.
//
//  Adaptado de motor/core/torsion.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Cómo actúa la torsión en el elemento (5.8.2.1).</summary>
public enum TipoDeTorsion
{
    /// <summary>La torsión es necesaria para el equilibrio (5.8.2.2): Tu completo.</summary>
    Equilibrio,

    /// <summary>De compatibilidad (5.8.2.3): Tu puede reducirse a Tcr redistribuyendo momentos.</summary>
    Compatibilidad
}

/// <summary>La torsión de diseño de un tramo, para sus zonas extremas y central.</summary>
/// <param name="TuExtremos">Tu en la sección crítica de los extremos (a d del paño, 6.3.2.5.3), kg-cm.</param>
/// <param name="TuCentro">El mayor Tu fuera de las zonas extremas, kg-cm.</param>
/// <param name="Tipo">De equilibrio o de compatibilidad.</param>
public sealed record TorsionEnTramo(double TuExtremos, double TuCentro, TipoDeTorsion Tipo = TipoDeTorsion.Compatibilidad);

/// <summary>Las propiedades de la sección para torsión.</summary>
/// <param name="Acp">Área encerrada por el perímetro exterior, cm².</param>
/// <param name="Pcp">Perímetro exterior, cm.</param>
/// <param name="Aoh">Área encerrada por el eje del estribo cerrado exterior, cm².</param>
/// <param name="Ph">Perímetro del eje del estribo cerrado exterior, cm.</param>
/// <param name="Bt">Ancho de la parte de la sección que contiene los estribos de torsión (el alma), cm.</param>
public sealed record SeccionATorsion(double Acp, double Pcp, double Aoh, double Ph, double Bt)
{
    /// <summary>Ao = 0.85Aoh, que 5.8.3.2.2 permite tomar.</summary>
    public double Ao => 0.85 * Aoh;
}

/// <summary>Lo que pide la torsión en una zona de la viga.</summary>
public sealed class ResultadoDeTorsion : ResultadoDeRevision
{
    /// <summary>Las propiedades de la sección.</summary>
    public SeccionATorsion Seccion { get; init; } = new(0, 0, 0, 0, 0);

    /// <summary>Tu del análisis, kg-cm.</summary>
    public double TuAnalisis { get; init; }

    /// <summary>Tu con que se diseña (reducido a Tcr si es de compatibilidad), kg-cm.</summary>
    public double TuDiseno { get; init; }

    /// <summary>Momento de agrietamiento, Tcr (tabla 5.8.2.3.1), kg-cm.</summary>
    public double Tcr { get; init; }

    /// <summary>Umbral, Tch (tabla 5.8.2.5.1.a), kg-cm.</summary>
    public double Tch { get; init; }

    /// <summary>¿Se puede despreciar? (Tu &lt; FR·Tch, 5.8.2.5.1).</summary>
    public bool Despreciable { get; init; }

    /// <summary>At/s de una rama del estribo cerrado (5.8.3.2.2), cm²/cm.</summary>
    public double AtSobreS { get; init; }

    /// <summary>Al de cálculo (5.8.3.2.3), cm².</summary>
    public double AlCalculado { get; init; }

    /// <summary>Al,mín (6.3.5.5.3), cm².</summary>
    public double AlMinimo { get; init; }

    /// <summary>El Al que se coloca: el mayor de los dos, cm².</summary>
    public double AlRequerido => Math.Max(AlCalculado, AlMinimo);

    /// <summary>La separación máxima de los estribos de torsión: el menor de ph/8 y 30 cm (6.3.7.6.3.3).</summary>
    public double SeparacionMaxima { get; init; }

    /// <summary>
    /// Qué parte de Al va en cada cara: arriba y abajo en proporción del ancho del núcleo, y en
    /// cada costado en proporción de su altura (Al se reparte en el perímetro, 6.3.7.5.1), cm².
    /// </summary>
    public double AlPorCaraHorizontal { get; init; }

    /// <summary>La parte de Al de cada cara lateral, cm².</summary>
    public double AlPorCaraVertical { get; init; }
}

/// <summary>El diseño por torsión de vigas.</summary>
public static class TorsionDeVigas
{
    /// <summary>
    /// Acp, pcp, Aoh y ph de la viga. En una T se cuenta el patín como pide 5.8.1.3: a cada lado
    /// del alma, lo que salga la viga abajo de la losa, no más de 4t, y se desprecia si con él
    /// Acp²/pcp es menor que sin él. Aoh y ph salen del eje del estribo en el alma (los patines no
    /// llevan estribos cerrados).
    /// </summary>
    public static SeccionATorsion Propiedades(VigaDeConcreto viga)
    {
        var bw = viga.Bw;
        var h = viga.H;
        var acp = bw * h;
        var pcp = 2 * (bw + h);

        if (viga.Seccion.EsT)
        {
            var t = viga.Seccion.Hf;
            var vuelo = Math.Min(Math.Min(h - t, 4 * t), (viga.Seccion.Bf - bw) / 2);

            if (vuelo > 0)
            {
                var acpT = acp + (2 * vuelo * t);
                var pcpT = pcp + (4 * vuelo);

                if (acpT * acpT / pcpT > acp * acp / pcp)
                {
                    acp = acpT;
                    pcp = pcpT;
                }
            }
        }

        var eje = viga.Recubrimiento + (viga.EstriboDeCalculo.DiametroCm / 2);
        var x0 = Math.Max(0, bw - (2 * eje));
        var y0 = Math.Max(0, h - (2 * eje));
        return new SeccionATorsion(acp, pcp, x0 * y0, 2 * (x0 + y0), bw);
    }

    /// <summary>Tcr = λ√f'c(Acp²/pcp), con carga axial ×√(1 + Pu/(1.1Ag√f'c)) (tabla 5.8.2.3.1), kg-cm.</summary>
    public static double MomentoDeAgrietamiento(VigaDeConcreto viga, double pu = 0)
    {
        var p = Propiedades(viga);
        var c = viga.Concreto;
        var raiz = Math.Sqrt(Math.Min(c.Fc, 1000.0));
        return c.Lambda * raiz * p.Acp * p.Acp / p.Pcp * FactorAxial(viga, pu, 1.1);
    }

    /// <summary>Tch = 0.27λ√f'c(Acp²/pcp), con carga axial ×√(1 + Pu/(1.1Ag√f'c)) (tabla 5.8.2.5.1.a), kg-cm.</summary>
    public static double Umbral(VigaDeConcreto viga, double pu = 0)
    {
        var p = Propiedades(viga);
        var c = viga.Concreto;
        var raiz = Math.Sqrt(Math.Min(c.Fc, 1000.0));
        return 0.27 * c.Lambda * raiz * p.Acp * p.Acp / p.Pcp * FactorAxial(viga, pu, 1.1);
    }

    private static double FactorAxial(VigaDeConcreto viga, double pu, double k)
    {
        if (pu == 0)
        {
            return 1.0;
        }

        var ag = viga.AreaBruta;
        return Math.Sqrt(Math.Max(0, 1 + (pu / (k * ag * Math.Sqrt(Math.Min(viga.Concreto.Fc, 1000.0))))));
    }

    /// <summary>
    /// Revisa y diseña la torsión de una zona de la viga.
    /// </summary>
    /// <param name="viga">La sección, sus materiales y su estribo.</param>
    /// <param name="tu">Tu del análisis en la sección crítica (factorizado), kg-cm.</param>
    /// <param name="vu">Vu que actúa con él, kg.</param>
    /// <param name="d">Peralte efectivo, cm.</param>
    /// <param name="vc">El Vc nominal que se usa en esa zona (0 donde 7.3.3.2 u 8.3.5.2 lo anulan), kg.</param>
    /// <param name="tipo">De equilibrio o de compatibilidad (5.8.2.1).</param>
    /// <param name="pu">Carga axial, kg (positiva en compresión).</param>
    /// <param name="zona">Cómo se llama la zona en la memoria.</param>
    public static ResultadoDeTorsion Revisar(
        VigaDeConcreto viga, double tu, double vu, double d, double vc, TipoDeTorsion tipo = TipoDeTorsion.Compatibilidad,
        double pu = 0, string zona = "Viga")
    {
        var p = Propiedades(viga);
        var c = viga.Concreto;
        // Tabla 2.4.2.2.4.a: para momento torsionante, 420 MPa (4 200 kg/cm²) como máximo en el
        // refuerzo longitudinal y en el transversal.
        var fyt = Math.Min(viga.AceroDeEstribos.Fy, 4200.0);
        var fy = Math.Min(viga.Acero.Fy, 4200.0);
        var fr = FactoresDeResistencia.Torsion;
        var raiz = Math.Sqrt(Math.Min(c.Fc, 1000.0));
        tu = Math.Abs(tu);

        var tcr = MomentoDeAgrietamiento(viga, pu);
        var tch = Umbral(viga, pu);
        var despreciable = tu < fr * tch;
        var tuDiseno = despreciable ? 0 : tipo == TipoDeTorsion.Compatibilidad ? Math.Min(tu, tcr) : tu;

        // Refuerzo (θ = 45°, cot θ = 1): se calcula aunque se desprecie, con Tu = 0 da cero.
        var bw = viga.Bw;
        var atS = tuDiseno / (fr * 2 * p.Ao * fyt);
        var al = atS * p.Ph * fyt / fy;
        var base14 = 1.33 * raiz * p.Acp / fy;
        var alMin = despreciable ? 0 : Math.Max(0, Math.Min(base14 - (atS * p.Ph * fyt / fy), base14 - (1.75 * bw / fyt * p.Ph * fyt / fy)));
        var alTotal = Math.Max(al, alMin);

        // Al se reparte en el perímetro del núcleo (6.3.7.5.1): x0 arriba y abajo, y0 en cada costado.
        var eje = viga.Recubrimiento + (viga.EstriboDeCalculo.DiametroCm / 2);
        var x0 = Math.Max(0, bw - (2 * eje));
        var y0 = Math.Max(0, viga.H - (2 * eje));

        var r = new ResultadoDeTorsion
        {
            Seccion = p,
            TuAnalisis = tu,
            TuDiseno = tuDiseno,
            Tcr = tcr,
            Tch = tch,
            Despreciable = despreciable,
            AtSobreS = atS,
            AlCalculado = al,
            AlMinimo = alMin,
            SeparacionMaxima = Math.Min(p.Ph / 8, 30.0),
            AlPorCaraHorizontal = p.Ph > 0 ? alTotal * x0 / p.Ph : 0,
            AlPorCaraVertical = p.Ph > 0 ? alTotal * y0 / p.Ph : 0
        };

        if (despreciable)
        {
            r.Avisos.Add($"{zona}: Tu = {tu:0} kg-cm < FR·Tch = {fr * tch:0} kg-cm: la torsión se desprecia (5.8.2.5.1) y no "
                         + "hacen falta los mínimos de 6.3.5.5 ni el detallado de 6.3.7.5 y 6.3.7.6.3 (6.2.3.4.1).");
            return r;
        }

        if (tipo == TipoDeTorsion.Compatibilidad && tu > tcr)
        {
            r.Avisos.Add($"{zona}: torsión de compatibilidad: Tu se reduce de {tu:0} a Tcr = {tcr:0} kg-cm (5.8.2.3.1); los "
                         + "momentos y cortantes de los elementos que llegan deben ajustarse para conservar el equilibrio.");
        }

        // Dimensiones de la sección (ec. 5.8.3.1.2.a), en esfuerzos.
        var esfuerzo = Math.Sqrt(Math.Pow(vu / (bw * d), 2) + Math.Pow(tuDiseno * p.Ph / (1.7 * p.Aoh * p.Aoh), 2));
        r.Agregar(Revision.Resistencia($"{zona}: dimensiones de la sección por cortante y torsión", ReglasDeVigas.Inciso("5.8.3.1.2.a"),
            esfuerzo, fr * ((vc / (bw * d)) + (2.0 * raiz)), "kg/cm²", "√[(Vu/bw·d)² + (Tu·ph/1.7Aoh²)²] ≤ FR(Vc/bw·d + 2√f'c)"));

        return r;
    }

    /// <summary>
    /// La separación de estribos que pide la torsión junto con el cortante en una zona, cm: las dos
    /// ramas del estribo cerrado exterior llevan la torsión y su parte del cortante,
    /// 2Ab/s ≥ (2/n)·Av/s + 2At/s (5.8.3.2.2 sumado al cortante, 6.2.3.4.3).
    /// </summary>
    /// <param name="t">La torsión revisada de la zona.</param>
    /// <param name="estribo">La varilla del estribo cerrado.</param>
    /// <param name="ramas">Las ramas del estribo en la sección (las de cortante).</param>
    /// <param name="avSobreSCortante">El Av/s que pide el cortante (todas las ramas), cm²/cm.</param>
    public static double SeparacionPorTorsionYCortante(ResultadoDeTorsion t, VarillaCorrugada estribo, int ramas, double avSobreSCortante)
    {
        var requerido = ((2.0 / ramas) * avSobreSCortante) + (2 * t.AtSobreS);
        return requerido > 0 ? 2 * estribo.AreaCm2 / requerido : double.PositiveInfinity;
    }

    /// <summary>
    /// Las revisiones de los estribos de torsión colocados en una zona: el estribo cerrado sumado
    /// al cortante (6.2.3.4.3), su separación (6.3.7.6.3.3) y el mínimo de (Av + 2At)/s (6.3.5.5.2).
    /// </summary>
    /// <param name="t">La torsión revisada de la zona; aquí se agregan las revisiones.</param>
    /// <param name="viga">La sección y su acero transversal.</param>
    /// <param name="estribo">La varilla del estribo cerrado.</param>
    /// <param name="ramas">Las ramas del estribo en la sección (las de cortante).</param>
    /// <param name="s">La separación de los estribos, cm.</param>
    /// <param name="avSobreSCortante">El Av/s que pide el cortante en la zona (todas las ramas), cm²/cm.</param>
    /// <param name="zona">Cómo se llama la zona en la memoria.</param>
    public static void RevisarEstribos(
        ResultadoDeTorsion t, VigaDeConcreto viga, VarillaCorrugada estribo, int ramas, double s, double avSobreSCortante, string zona)
    {
        if (t.Despreciable)
        {
            return;
        }

        var ab = estribo.AreaCm2;
        var requerido = ((2.0 / ramas) * avSobreSCortante) + (2 * t.AtSobreS);
        t.Agregar(Revision.Minimo($"{zona}: estribo cerrado por cortante y torsión", ReglasDeVigas.Inciso("5.8.3.2.2 y 6.2.3.4.3"),
            2 * ab / s, requerido, "cm²/cm", $"2Ab/s ≥ (2/n)Av/s + 2At/s, con At/s = {t.AtSobreS:0.0000} cm²/cm"));
        t.Agregar(Revision.Maximo($"{zona}: separación de los estribos de torsión", ReglasDeVigas.Inciso("6.3.7.6.3.3"),
            s, t.SeparacionMaxima, "cm", "el menor de ph/8 y 30 cm"));

        var raiz = Math.Sqrt(viga.Concreto.Fc);
        var fyt = Math.Min(viga.AceroDeEstribos.Fy, 4200.0);
        t.Agregar(Revision.Minimo($"{zona}: acero transversal mínimo por torsión, (Av + 2At)/s", ReglasDeVigas.Inciso("6.3.5.5.2"),
            ramas * ab / s, Math.Max(0.2 * raiz, 3.5) * viga.Bw / fyt, "cm²/cm", "el área de todas las ramas"));
    }

    /// <summary>
    /// Las revisiones del acero longitudinal de torsión colocado: su área (5.8.3.2.3 y 6.3.5.5.3)
    /// y el diámetro mínimo de sus barras (6.3.7.5.2).
    /// </summary>
    /// <param name="t">La torsión revisada de la zona; aquí se agregan las revisiones.</param>
    /// <param name="alColocado">El acero longitudinal que se aparta para torsión, cm².</param>
    /// <param name="diametroLongitudinalMenor">La varilla longitudinal más delgada del perímetro, cm.</param>
    /// <param name="s">La separación de los estribos, cm.</param>
    /// <param name="zona">Cómo se llama la zona en la memoria.</param>
    public static void RevisarLongitudinal(ResultadoDeTorsion t, double alColocado, double diametroLongitudinalMenor, double s, string zona)
    {
        if (t.Despreciable)
        {
            return;
        }

        t.Agregar(Revision.Minimo($"{zona}: acero longitudinal por torsión", ReglasDeVigas.Inciso("5.8.3.2.3 y 6.3.5.5.3"),
            alColocado, t.AlRequerido, "cm²", $"Al = {t.AlCalculado:0.00} cm², Al,mín = {t.AlMinimo:0.00} cm²"));
        t.Agregar(Revision.Minimo($"{zona}: diámetro de las barras longitudinales de torsión", ReglasDeVigas.Inciso("6.3.7.5.2"),
            diametroLongitudinalMenor, Math.Max(0.042 * s, CatalogoVarillas.Numero(3).DiametroCm), "cm",
            "al menos 0.042 veces la separación de los estribos y no menor que el #3"));
    }
}
