namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  FUERZA CORTANTE EN MUROS DE CONCRETO (NTC-Concreto 2023, 6.5.4.3, 6.5.5.3, 6.5.5.4, 8.7.4,
//  8.7.5, 3.8.2.8.1 y 5.7)
//
//  EN EL PLANO, por dirección: lo resisten los paños paralelos a ella, cada uno con su
//  Acv = t·(largo de su concreto en esa dirección, con los encuentros) (notación de Acv):
//      VR = FR(αc·λ√f'c + ρt·fyt)·Acv                         (ecs. 6.5.5.3.3 y 8.7.5.1)
//    - αc según Hm/Lm del muro al que pertenece el paño (0.80 a 0.53); con tensión neta,
//      αc = 0.53(1 + Pu/35Ag) ≥ 0 (ec. 6.5.5.3.4). La ec. 8.7.5.1 de alta no la repite, pero 8.2.2
//      hace valer 6.5 en alta, y solo puede bajar la resistencia: se aplica en los tres grados.
//    - ρt es la cuantía horizontal de la malla del paño; fyt ≤ 7 000 en alta y 4 200 en baja y
//      media (tabla 2.4.2.2.4.a).
//    - El TOPE DE LA SECCIÓN: en baja y media, Vu ≤ 2√f'c·Acv en cualquier sección horizontal
//      (6.5.5.3.2); en alta, VR ≤ FR·2.12√f'c·Acv para los segmentos que resisten en común la fuerza
//      lateral (los paños paralelos de la sección) y FR·2.65√f'c·Acm para cada uno (8.7.5.4). Si no
//      se cumple, hay que agrandar el muro: ningún refuerzo lo arregla.
//
//  LA FUERZA DE DISEÑO (8.7.4.3, solo en alta): la parte del cortante debida al sismo, Vush, se
//  amplifica con Ωv·ωv: Ve = (Vu − Vush) + Ωv·ωv·Vush, con Ωv y ωv de la tabla 8.7.4.3.3 según
//  Hmsc/Lm (o Ωv = Mpr/Mu en la sección crítica, si así se pide) y Ωv·ωv ≤ 2.0 (8.7.4.3.4). En
//  baja y media se diseña con el Vu del análisis (6.5.4.3.1).
//
//  EL FR: 0.75 (tabla 3.8.2.1.b). En alta, 0.60 si la resistencia nominal a cortante es menor
//  que el cortante asociado a desarrollar la resistencia nominal a flexión (3.8.2.8.1), salvo
//  donde Ωv ≥ 1.5 (8.7.5.6): con esa amplificación ya se cubre la sobre-resistencia.
//
//  FUERA DEL PLANO (6.5.5.4.1): según 5.5, sin refuerzo en el alma (5.5.3.8.2 → ec. 5.5.3.2.1.a con
//  el factor de tamaño), con la capa de tensión de la malla.
//
//  JUNTAS DE COLADO (5.7, 6.5.7.6 y 8.7.11): VR = FR·μ(Avf·fy + Nu) (ec. 5.7.2.1) con fy ≤ 4 200,
//  μ de la tabla 5.7.2.1 y VR/FR no más que la tabla 5.7.2.3. Avf es la malla vertical de los
//  paños de la dirección: el acero concentrado de los extremos trabaja a tensión por la flexión,
//  y 5.7.2.5 pide sumar a Avf el acero de esas tensiones en vez de contarlo dos veces.
//
//  Del original se quitaron el Ø = 0.85, el tope 2.6√f'c·Acv, el factor de tensión
//  (1 − Nu/35Ag) de la E.060 11.10.6 (aquí es el αc de 6.5.5.3.4), y la amplificación por Mn/Mua
//  con 1.5 ≤ Mn/Mua ≤ R, que además estaba topada en R/2 por error (revisión, problema 1).
//
//  Adaptado de motor/muros/diseno.py (DisenoMuro.corte, corte_fuera_plano, rho_h_requerido y
//  friccion) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
//  AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Lo que aporta un paño a la resistencia a cortante en su plano (nominal, sin FR).</summary>
/// <param name="Pano">El índice del paño.</param>
/// <param name="Nombre">Su nombre.</param>
/// <param name="Acv">t·L de su concreto en la dirección del cortante, cm².</param>
/// <param name="Lm">La longitud del muro al que pertenece, en esa dirección, cm.</param>
/// <param name="HmEntreLm">Hm/Lm.</param>
/// <param name="AlfaC">αc (6.5.5.3.3, 6.5.5.3.4 o 8.7.5.1).</param>
/// <param name="RhoT">ρt: la cuantía horizontal de su malla.</param>
/// <param name="Fyt">fyt que se usa, kg/cm².</param>
/// <param name="Vc">αc·λ√f'c·Acv, kg.</param>
/// <param name="Vs">ρt·fyt·Acv, kg.</param>
public sealed record CortanteDePano(
    int Pano, string Nombre, double Acv, double Lm, double HmEntreLm, double AlfaC, double RhoT, double Fyt, double Vc, double Vs);

/// <summary>La resistencia a cortante en el plano de una dirección, con una carga axial.</summary>
/// <param name="Direccion">La dirección.</param>
/// <param name="Panos">Lo que aporta cada paño paralelo.</param>
/// <param name="Acv">La suma de Acv, cm².</param>
/// <param name="Vn">ΣVc + ΣVs, kg.</param>
/// <param name="VnMaximo">El tope nominal de la sección: 2.12√f'c·Acv en alta (8.7.5.4); infinito en baja y media, cuyo tope es sobre Vu.</param>
/// <param name="FR">El factor de resistencia.</param>
/// <param name="VR">FR·min(Vn, VnMaximo), kg.</param>
public sealed record ResistenciaACortante(
    DireccionDelMuro Direccion, IReadOnlyList<CortanteDePano> Panos, double Acv, double Vn, double VnMaximo, double FR, double VR)
{
    /// <summary>ΣVc, kg.</summary>
    public double Vc => Panos.Sum(p => p.Vc);

    /// <summary>ΣVs, kg.</summary>
    public double Vs => Panos.Sum(p => p.Vs);
}

/// <summary>La amplificación del cortante de 8.7.4.3 en una dirección.</summary>
/// <param name="Direccion">La dirección.</param>
/// <param name="Aplica">Ductilidad alta: se amplifica la parte sísmica.</param>
/// <param name="Lm">La longitud del muro en la dirección, cm.</param>
/// <param name="HmscEntreLm">Hmsc/Lm.</param>
/// <param name="OmegaV">Ωv de la tabla 8.7.4.3.3 (o el mayor Mpr/Mu, si se pidió).</param>
/// <param name="OmegaMinusculaV">ωv de la tabla 8.7.4.3.3.</param>
/// <param name="ConMpr">Ωv se tomó como Mpr/Mu de cada combinación en la sección crítica.</param>
/// <param name="OmegaPorCombinacion">Ωv = Mpr/Mu de cada combinación con sismo en la sección crítica (si se pidió).</param>
public sealed record AmplificacionDeCortante(
    DireccionDelMuro Direccion, bool Aplica, double Lm, double HmscEntreLm, double OmegaV, double OmegaMinusculaV, bool ConMpr,
    IReadOnlyDictionary<string, double> OmegaPorCombinacion)
{
    /// <summary>Ωv de la combinación: el suyo si se calculó con Mpr/Mu, si no el de la tabla (o el mayor de la sección crítica).</summary>
    public double OmegaDe(string combinacion) =>
        ConMpr && OmegaPorCombinacion.TryGetValue(combinacion, out var o) ? o : OmegaV;

    /// <summary>Ωv·ωv de la combinación, con el tope de 2.0 (8.7.4.3.4); 1 si no aplica.</summary>
    public double Factor(string combinacion) =>
        Aplica ? Math.Min(OmegaDe(combinacion) * OmegaMinusculaV, ReglasDeMuros.ProductoMaximoDeAmplificacion) : 1.0;

    /// <summary>Ωv·ωv sin el tope, para la memoria.</summary>
    public double ProductoSinTope(string combinacion) => Aplica ? OmegaDe(combinacion) * OmegaMinusculaV : 1.0;
}

/// <summary>El cortante en el plano de una estación y su revisión.</summary>
/// <param name="Combinacion">La combinación.</param>
/// <param name="Altura">La altura de la estación, cm.</param>
/// <param name="Tramo">El tramo.</param>
/// <param name="Direccion">La dirección.</param>
/// <param name="Vu">|V| del análisis, kg.</param>
/// <param name="VuSismo">La parte sísmica que se amplificó, kg.</param>
/// <param name="Factor">Ωv·ωv con su tope (1 si no se amplifica).</param>
/// <param name="Ve">El cortante de diseño, kg.</param>
/// <param name="Resistencia">La resistencia con la carga axial de la estación.</param>
/// <param name="LimiteDeLaSeccion">El tope de la sección contra el que se compara Ve, kg.</param>
/// <param name="RhoTRequerida">La ρt que pide el cortante: (Ve/FR − ΣVc)/(fyt·Acv), al menos 0.</param>
public sealed record CortanteEnElPlano(
    string Combinacion, double Altura, string Tramo, DireccionDelMuro Direccion, double Vu, double VuSismo, double Factor, double Ve,
    ResistenciaACortante Resistencia, double LimiteDeLaSeccion, double RhoTRequerida)
{
    /// <summary>Ve/VR.</summary>
    public double Relacion => Resistencia.VR > 0 ? Ve / Resistencia.VR : double.PositiveInfinity;
}

/// <summary>El cortante fuera del plano de una estación (5.5, sin refuerzo en el alma).</summary>
/// <param name="Combinacion">La combinación.</param>
/// <param name="Altura">La altura, cm.</param>
/// <param name="Tramo">El tramo.</param>
/// <param name="Direccion">La dirección del cortante.</param>
/// <param name="Vu">|V|, kg.</param>
/// <param name="VR">FR·ΣVc de los paños, kg.</param>
public sealed record CortanteFueraDelPlano(string Combinacion, double Altura, string Tramo, DireccionDelMuro Direccion, double Vu, double VR);

/// <summary>El cortante por fricción en una junta de colado (5.7).</summary>
/// <param name="Combinacion">La combinación.</param>
/// <param name="Altura">La altura de la junta, cm.</param>
/// <param name="Direccion">La dirección del cortante.</param>
/// <param name="Ve">El cortante de diseño en la junta, kg.</param>
/// <param name="Avf">El acero vertical que cruza la junta en los paños de esa dirección, cm².</param>
/// <param name="Nu">La compresión permanente que le toca a esos paños, kg.</param>
/// <param name="Mu">μ de la tabla 5.7.2.1.</param>
/// <param name="Ac">El área de contacto de esos paños, cm².</param>
/// <param name="VR">FR·min(μ(Avf·fy + Nu), tope de la tabla 5.7.2.3), kg.</param>
public sealed record FriccionEnJunta(
    string Combinacion, double Altura, DireccionDelMuro Direccion, double Ve, double Avf, double Nu, double Mu, double Ac, double VR)
{
    /// <summary>El tramo cuya base es la junta.</summary>
    public string Tramo { get; init; } = string.Empty;

    /// <summary>El tope de VR/FR de la tabla 5.7.2.3 gobierna: más acero no sube la resistencia.</summary>
    public bool TopeGobierna { get; init; }

    /// <summary>El Avf que pide Ve: (Ve/(FR·μ) − Nu)/fy, cm² (con fy ≤ 4 200).</summary>
    public double AvfRequerida { get; init; }
}

/// <summary>Un segmento vertical de muro que comparte una fuerza lateral con otros (8.7.5.4).</summary>
/// <param name="Nombre">Cómo se llama.</param>
/// <param name="Acv">Su Acv: espesor del alma por su longitud en la dirección del cortante, cm².</param>
/// <param name="Acm">Acm: el área de su sección de concreto, cm².</param>
/// <param name="Vn">Su resistencia nominal (αc√f'c + ρt·fyt)Acv, kg.</param>
/// <param name="Vu">El cortante de diseño que le toca, kg.</param>
public sealed record SegmentoDeMuro(string Nombre, double Acv, double Acm, double Vn, double Vu);

/// <summary>Las cuentas de cortante de los muros.</summary>
public static class CortanteDeMuros
{
    /// <summary>
    /// El reparto entre segmentos verticales que resisten en común una fuerza lateral (8.7.5.4):
    /// la resistencia de cada uno no pasa de FR·2.65√f'c·Acm, y la de todos juntos no pasa de
    /// FR·2.12√f'c·ΣAcv. Se revisa cada segmento con su cortante y el grupo con la suma.
    /// </summary>
    public static ResultadoDeRevision Segmentos(IReadOnlyList<SegmentoDeMuro> segmentos, MaterialConcreto c, double fr = FactoresDeResistencia.Cortante)
    {
        var r = new ResultadoDeRevision();
        var raiz = Math.Sqrt(c.Fc);
        var suma = 0.0;

        foreach (var g in segmentos)
        {
            var vr = fr * Math.Min(g.Vn, ReglasDeMuros.CoeficienteDelSegmento * raiz * g.Acm);
            suma += vr;
            r.Agregar(Revision.Resistencia($"Cortante del segmento «{g.Nombre}»", ReglasDeMuros.Inciso("8.7.5.4"), g.Vu, vr, "kg",
                "FR·Vn sin pasar de FR·2.65√f'c·Acm"));
        }

        var tope = fr * ReglasDeMuros.CoeficienteDelGrupo * raiz * segmentos.Sum(g => g.Acv);
        r.Agregar(Revision.Resistencia("Cortante de los segmentos que comparten la fuerza lateral", ReglasDeMuros.Inciso("8.7.5.4"),
            segmentos.Sum(g => g.Vu), Math.Min(suma, tope), "kg", "ΣVR sin pasar de FR·2.12√f'c·ΣAcv"));
        return r;
    }

    /// <summary>
    /// Lo que aporta cada paño paralelo a la dirección, con la carga axial del muro (para el αc de
    /// tensión de 6.5.5.3.4).
    /// </summary>
    /// <param name="hm">Hm del muro (o, en un segmento, la altura que dé el mayor Hm/Lm de 8.7.5.2), cm.</param>
    /// <param name="pu">La carga axial de la combinación, kg (negativa en tensión).</param>
    public static IReadOnlyList<CortanteDePano> Panos(SeccionDeMuro s, DireccionDelMuro d, Ductilidad ductilidad, double hm, double pu)
    {
        var c = s.Concreto;
        var raiz = ductilidad == Ductilidad.Alta ? Math.Sqrt(c.Fc) : c.RaizFcCortante;
        var fyt = ReglasDeMuros.FytDeCortante(s.Acero, ductilidad);
        var salida = new List<CortanteDePano>();

        foreach (var i in s.PanosParalelos(d))
        {
            var p = s.Panos[i];
            var acv = s.AcvDelPano(i);
            var lm = s.LongitudDeLaLinea(i);
            var r = hm / lm;
            var alfa = pu < 0 ? Math.Min(ReglasDeMuros.AlfaC(r), ReglasDeMuros.AlfaCEnTension(pu, s.Ag)) : ReglasDeMuros.AlfaC(r);
            var rho = p.Malla.CuantiaHorizontal(p.Espesor);
            salida.Add(new CortanteDePano(i, p.Nombre, acv, lm, r, alfa, rho, fyt, alfa * c.Lambda * raiz * acv, rho * fyt * acv));
        }

        return salida;
    }

    /// <summary>La resistencia a cortante en el plano de la dirección (ecs. 6.5.5.3.3 y 8.7.5.1 con 8.7.5.4).</summary>
    public static ResistenciaACortante Resistencia(SeccionDeMuro s, DireccionDelMuro d, Ductilidad ductilidad, double hm, double pu, double fr)
    {
        var panos = Panos(s, d, ductilidad, hm, pu);
        var acv = panos.Sum(p => p.Acv);
        var vn = panos.Sum(p => p.Vc + p.Vs);
        var tope = ductilidad == Ductilidad.Alta ? ReglasDeMuros.CoeficienteDelGrupo * Math.Sqrt(s.Concreto.Fc) * acv : double.PositiveInfinity;
        return new ResistenciaACortante(d, panos, acv, vn, tope, fr, fr * Math.Min(vn, tope));
    }

    /// <summary>
    /// El tope de la sección en la unidad de Ve, kg: 2√f'c·Acv en baja y media (6.5.5.3.2, sobre Vu)
    /// y FR·2.12√f'c·Acv en alta (8.7.5.4, sobre VR).
    /// </summary>
    public static double LimiteDeLaSeccion(SeccionDeMuro s, DireccionDelMuro d, Ductilidad ductilidad, double fr)
    {
        var acv = s.Acv(d);
        return ductilidad == Ductilidad.Alta
            ? fr * ReglasDeMuros.CoeficienteDelGrupo * Math.Sqrt(s.Concreto.Fc) * acv
            : ReglasDeMuros.CortanteMaximoBajaYMedia(s.Concreto, acv);
    }

    /// <summary>
    /// La amplificación de 8.7.4.3 en la dirección: Ωv y ωv de la tabla 8.7.4.3.3 con Hmsc/Lm.
    /// </summary>
    /// <param name="lm">La longitud de la sección crítica en la dirección, cm.</param>
    /// <param name="omegaPorCombinacion">Ωv = Mpr/Mu por combinación en la sección crítica; si se da, se usa en vez de la tabla.</param>
    public static AmplificacionDeCortante Amplificacion(
        MuroDeConcreto muro, DireccionDelMuro d, double lm, IReadOnlyDictionary<string, double>? omegaPorCombinacion)
    {
        var r = lm > 0 ? muro.Hmsc / lm : 0.0;
        var omegaMinuscula = ReglasDeMuros.OmegaMinusculaV(r, muro.HnMetros);
        var conMpr = omegaPorCombinacion is { Count: > 0 };
        var omega = conMpr ? omegaPorCombinacion!.Values.Max() : ReglasDeMuros.OmegaV(r);
        return new AmplificacionDeCortante(d, muro.Ductilidad == Ductilidad.Alta, lm, r, omega, omegaMinuscula, conMpr,
            omegaPorCombinacion ?? new Dictionary<string, double>());
    }

    /// <summary>
    /// El cortante de diseño de una estación: (Vu − Vush) + Ωv·ωv·Vush en alta con sismo (8.7.4.3.2);
    /// si no se dio la parte sísmica, se amplifica todo Vu, del lado de la seguridad.
    /// </summary>
    public static (double Vu, double VuSismo, double Factor, double Ve) CortanteDeDiseno(FuerzasDeMuro f, DireccionDelMuro d, AmplificacionDeCortante a)
    {
        var vu = Math.Abs(f.Cortante(d));

        if (!a.Aplica || !f.ConSismo)
        {
            return (vu, 0.0, 1.0, vu);
        }

        var vs = Math.Min(vu, Math.Abs(f.CortanteSismico(d) ?? vu));
        var k = a.Factor(f.Combinacion);
        return (vu, vs, k, vu - vs + (k * vs));
    }

    /// <summary>La ρt que pide un cortante de diseño: (Ve/FR − ΣVc)/(fyt·Acv), al menos 0.</summary>
    public static double CuantiaHorizontalRequerida(double ve, ResistenciaACortante r)
    {
        var fyt = r.Panos.Count > 0 ? r.Panos[0].Fyt : 4200.0;
        return r.Acv > 0 && r.FR > 0 ? Math.Max(0.0, ((ve / r.FR) - r.Vc) / (fyt * r.Acv)) : 0.0;
    }

    /// <summary>
    /// FR para cortante en alta (3.8.2.8.1): 0.60 si Vn es menor que el cortante asociado a la
    /// resistencia nominal a flexión, salvo con Ωv ≥ 1.5 (8.7.5.6); 0.75 en los demás casos.
    /// </summary>
    /// <param name="vn">La resistencia nominal a cortante de la sección crítica, kg.</param>
    /// <param name="cortantePorMn">El cortante cuando la base llega a su Mn: Vu·Mn/Mu, kg.</param>
    public static double FactorDeResistencia(Ductilidad d, double omegaV, double vn, double cortantePorMn) =>
        d == Ductilidad.Alta && omegaV < 1.5 - 1e-9 && vn < cortantePorMn
            ? FactoresDeResistencia.CortanteSinCapacidadAFlexion
            : FactoresDeResistencia.Cortante;

    /// <summary>
    /// La resistencia fuera del plano en la dirección d de los paños perpendiculares a ella (5.5 sin
    /// refuerzo en el alma, ec. 5.5.3.2.1.a), con la carga axial repartida por área, kg.
    /// </summary>
    public static double ResistenciaFueraDelPlano(SeccionDeMuro s, DireccionDelMuro d, double pu)
    {
        var otra = d == DireccionDelMuro.X ? DireccionDelMuro.Y : DireccionDelMuro.X;
        var c = s.Concreto;
        var vc = 0.0;

        foreach (var i in s.PanosParalelos(otra))
        {
            var p = s.Panos[i];
            var m = p.Malla;
            var bw = s.LongitudDelPano(i);
            var peralte = m.Capas >= 2 ? p.Espesor - s.Recubrimiento - m.Horizontal.DiametroCm - (m.Vertical.DiametroCm / 2) : p.Espesor / 2;
            var rho = m.Vertical.AreaCm2 / (m.SeparacionVertical * peralte);
            var area = bw * p.Espesor;
            vc += CortanteUnaDireccion.SinRefuerzo(c, bw, peralte, rho, pu * area / s.Ag, area).Vc;
        }

        return FactoresDeResistencia.Cortante * vc;
    }

    /// <summary>El cortante por fricción en una junta (ec. 5.7.2.1 con la tabla 5.7.2.3).</summary>
    /// <param name="ve">El cortante de diseño en la junta, kg.</param>
    /// <param name="nu">La compresión permanente de todo el muro, kg; a la dirección le toca la parte de su área.</param>
    public static FriccionEnJunta Friccion(
        SeccionDeMuro s, DireccionDelMuro d, SuperficieDeJunta superficie, string combinacion, double altura, double ve, double nu)
    {
        var panos = s.PanosParalelos(d);
        var avf = panos.SelectMany(s.BarrasDeMalla).Sum(b => b.Barra.Area);
        var ac = panos.Sum(s.AcvDelPano);
        var parte = Math.Max(0.0, nu) * ac / s.Ag;
        var mu = ReglasDeMuros.CoeficienteDeFriccion(superficie, s.Concreto.Lambda);
        var fy = ReglasDeMuros.FyDeFriccion(s.Acero);
        var porFriccion = mu * ((avf * fy) + parte);
        var tope = ReglasDeMuros.FriccionMaxima(superficie, s.Concreto.Fc, ac);
        var requerida = Math.Max(0.0, ((ve / (FactoresDeResistencia.Cortante * mu)) - parte) / fy);
        return new FriccionEnJunta(combinacion, altura, d, ve, avf, parte, mu, ac, FactoresDeResistencia.Cortante * Math.Min(porFriccion, tope))
        {
            TopeGobierna = tope < porFriccion,
            AvfRequerida = requerida
        };
    }
}
