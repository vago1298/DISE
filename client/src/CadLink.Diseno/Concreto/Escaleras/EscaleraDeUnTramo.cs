using CadLink.Diseno.Concreto.Losas;

namespace CadLink.Diseno.Concreto.Escaleras;

// ============================================================================
//  ESCALERA DE CONCRETO DE UN TRAMO (NTC-Concreto 2023, 6.6 con 5.2, 5.5, 13.4 y 13.8)
//
//  Un tramo recto: descanso inferior (opcional), rampa y descanso superior (opcional), con un apoyo
//  en cada extremo, diseñado como losa maciza en una dirección inclinada de un metro de ancho:
//
//    - GEOMETRÍA: cos θ = p/√(p² + cp²), rampa de n·p en planta, garganta t perpendicular a la rampa.
//    - CARGAS por m² en planta: rampa γ(t/cos θ + cp/2), descanso γ·t, más los acabados y la viva
//      (que se dan en planta). Combinación del grupo B de la NTC-Criterios: 1.3 CM + 1.5 CV (los
//      factores se pueden cambiar). Un solo claro: no hay alternancia de la viva (3.3.2.2).
//    - ANÁLISIS: viga quebrada entre los ejes de sus apoyos con la carga vertical por longitud en
//      planta. Los momentos de la estática son los de la viga horizontal de igual claro. Con apoyos
//      empotrados, los momentos de extremo salen de la compatibilidad de giros con la flexibilidad
//      real de cada tramo: ds = dx/cos θ en la rampa (EI constante a lo largo del eje). Se desprecian
//      la fuerza axial de la rampa y el empuje horizontal entre apoyos fijos.
//    - APOYOS: articulado, monolítico (se analiza articulado y el paño lleva al menos wu·Ln²/24, como
//      la tabla 3.3.3.2 para losas en una dirección monolíticas con su viga de borde) o empotrado.
//    - FLEXIÓN (5.2), As,mín = 0.0018·b·t (6.6.6.1.1), s ≤ 3t y 45 cm (6.6.7.1.2), controlada por
//      tensión (6.6.3.3.1); transversal por temperatura 0.0018·b·t con s ≤ 5t y 45 cm (13.8.2.1.1,
//      6.6.7.5).
//    - CORTANTE a d del paño (6.6.4.4.2), la componente perpendicular al eje (V·cos θ en la rampa),
//      contra VcR sin estribos (5.5.3.2.1).
//    - DEFLEXIONES: el espesor mínimo de la tabla 6.6.3.1.1 con la longitud desarrollada (del lado
//      seguro); si no exime, la flecha vertical al centro por trabajo virtual con la misma
//      flexibilidad, Ie de la tabla 13.4.3.2 promediado (13.4.3.5) y λΔ = ξ (13.4.4.1), contra
//      13.4.1.1 con el claro en planta.
//    - QUIEBRES: donde el lecho en tensión cambia de dirección hacia afuera del concreto (el inferior
//      en el quiebre rampa–descanso superior; el superior en el quiebre descanso inferior–rampa), las
//      varillas se cruzan y se prolongan ld (14.4.2); se informa ld.
//
//  REGLAS DEL PROGRAMA ORIGINAL QUE NO SON DE LA NTC: el original (práctica de la E.060) tomaba M⁺ =
//  α·Mmáx con α = 1.0, 0.9 u 0.8 según los apoyos y M⁻ = M⁺/3 o M⁺/2. Aquí solo existen como
//  CriterioDeMomentosDelProyectista, que el proyectista elige a sabiendas; el resultado lo dice y
//  compara con los momentos elásticos.
//
//  Adaptado de motor/escaleras/diseno.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>
/// Criterio del proyectista para los momentos de la escalera, que NO es de la NTC: M⁺ = α·Mmáx de la
/// viga simplemente apoyada y M⁻ = FraccionNegativa·M⁺ en los apoyos no articulados (práctica de la
/// E.060: α = 1.0, 0.9 u 0.8; M⁻ = M⁺/3 en losas, vigas chatas, muros y cimientos, o M⁺/2 en vigas
/// peraltadas y muros de concreto armado).
/// </summary>
/// <param name="Alfa">α, entre 0.8 y 1.0 en esa práctica.</param>
/// <param name="FraccionNegativa">M⁻/M⁺.</param>
public sealed record CriterioDeMomentosDelProyectista(double Alfa, double FraccionNegativa);

/// <summary>Un tramo de escalera. Longitudes en cm (en planta salvo la garganta) y cargas en kg/m² en planta.</summary>
public sealed record EscaleraDeUnTramo
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "E-1";

    /// <summary>Huella p, cm.</summary>
    public required double Huella { get; init; }

    /// <summary>Contrahuella (peralte del escalón) cp, cm.</summary>
    public required double Contrahuella { get; init; }

    /// <summary>Huellas en la rampa: su proyección en planta es Huellas·p.</summary>
    public required int Huellas { get; init; }

    /// <summary>Garganta t, espesor de la losa perpendicular a la rampa, cm.</summary>
    public required double Garganta { get; init; }

    /// <summary>Descanso inferior en planta, del eje del apoyo inferior al arranque de la rampa, cm (0: no hay).</summary>
    public double DescansoInferior { get; init; }

    /// <summary>Descanso superior en planta, del final de la rampa al eje del apoyo superior, cm (0: no hay).</summary>
    public double DescansoSuperior { get; init; }

    /// <summary>Espesor de los descansos, cm; null: la garganta.</summary>
    public double? EspesorDeDescanso { get; init; }

    /// <summary>El apoyo inferior.</summary>
    public ExtremoDeLaFranja ApoyoInferior { get; init; } = ExtremoDeLaFranja.Articulado;

    /// <summary>El apoyo superior.</summary>
    public ExtremoDeLaFranja ApoyoSuperior { get; init; } = ExtremoDeLaFranja.Articulado;

    /// <summary>Ancho del apoyo inferior (viga o muro), cm.</summary>
    public double AnchoDeApoyoInferior { get; init; }

    /// <summary>Ancho del apoyo superior, cm.</summary>
    public double AnchoDeApoyoSuperior { get; init; }

    /// <summary>Acabados y demás carga muerta adicional al peso propio, kg/m² en planta.</summary>
    public double CargaMuerta { get; init; }

    /// <summary>Carga viva máxima Wm, kg/m² en planta.</summary>
    public double CargaViva { get; init; }

    /// <summary>Carga viva media W (sostenida), kg/m² en planta.</summary>
    public double CargaVivaMedia { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 2.0;

    /// <summary>La exposición (tabla 4.13.3.1); null: solo 4.13.2.2 b).</summary>
    public ExposicionDeLosa? Exposicion { get; init; }

    /// <summary>Factor de carga de la muerta.</summary>
    public double FactorDeCargaMuerta { get; init; } = 1.3;

    /// <summary>Factor de carga de la viva.</summary>
    public double FactorDeCargaViva { get; init; } = 1.5;

    /// <summary>Peso volumétrico del concreto, kg/m³.</summary>
    public double PesoDelConcreto { get; init; } = 2400;

    /// <summary>El criterio del proyectista (no de la NTC); null: momentos del análisis elástico.</summary>
    public CriterioDeMomentosDelProyectista? Criterio { get; init; }

    /// <summary>La escalera soporta elementos que se dañan con las flechas.</summary>
    public bool SoportaElementosQueSeDanan { get; init; }

    /// <summary>Duración de la carga sostenida, meses.</summary>
    public double MesesDeCargaSostenida { get; init; } = 60;

    /// <summary>cos θ.</summary>
    public double CosTheta => Huella / Math.Sqrt((Huella * Huella) + (Contrahuella * Contrahuella));

    /// <summary>θ, grados.</summary>
    public double Inclinacion => Math.Atan2(Contrahuella, Huella) * 180 / Math.PI;

    /// <summary>Proyección de la rampa en planta, cm.</summary>
    public double ProyeccionDeLaRampa => Huellas * Huella;

    /// <summary>Claro en planta entre ejes de apoyos, cm.</summary>
    public double Claro => DescansoInferior + ProyeccionDeLaRampa + DescansoSuperior;

    /// <summary>Claro libre en planta, cm.</summary>
    public double ClaroLibre => Claro - (AnchoDeApoyoInferior / 2) - (AnchoDeApoyoSuperior / 2);

    /// <summary>Longitud desarrollada a lo largo del eje, cm.</summary>
    public double LongitudDesarrollada => DescansoInferior + (ProyeccionDeLaRampa / CosTheta) + DescansoSuperior;

    /// <summary>Peso propio de la rampa por m² en planta: γ(t/cos θ + cp/2), kg/m².</summary>
    public double PesoDeLaRampa => PesoDelConcreto * ((Garganta / CosTheta) + (Contrahuella / 2)) / 100.0;

    /// <summary>Peso propio de un descanso, kg/m².</summary>
    public double PesoDelDescanso => PesoDelConcreto * (EspesorDeDescanso ?? Garganta) / 100.0;
}

/// <summary>El armado de la escalera, por metro de ancho.</summary>
public sealed record ArmadoDeEscalera
{
    /// <summary>Lecho inferior longitudinal (rampa y descansos).</summary>
    public required MallaDeLosa Inferior { get; init; }

    /// <summary>Lecho superior longitudinal en el apoyo inferior; null si no lleva.</summary>
    public MallaDeLosa? SuperiorEnApoyoInferior { get; init; }

    /// <summary>Lecho superior longitudinal en el apoyo superior; null si no lleva.</summary>
    public MallaDeLosa? SuperiorEnApoyoSuperior { get; init; }

    /// <summary>Refuerzo transversal por contracción y temperatura.</summary>
    public required MallaDeLosa Transversal { get; init; }
}

/// <summary>Lo que se revisó de una escalera.</summary>
public sealed class ResultadoDeEscalera : ResultadoDeRevision
{
    /// <summary>El armado revisado.</summary>
    public required ArmadoDeEscalera Armado { get; init; }

    /// <summary>Carga última de la rampa y del descanso, kg/m² en planta.</summary>
    public double CargaUltimaRampa { get; init; }

    /// <summary>Carga última de los descansos, kg/m² en planta.</summary>
    public double CargaUltimaDescanso { get; init; }

    /// <summary>Momento positivo de diseño, kg-cm/m.</summary>
    public double MomentoPositivo { get; set; }

    /// <summary>Dónde está el máximo positivo, cm en planta desde el eje del apoyo inferior.</summary>
    public double PosicionDelPositivo { get; set; }

    /// <summary>Negativo de diseño en el paño del apoyo inferior, kg-cm/m (magnitud).</summary>
    public double NegativoInferior { get; set; }

    /// <summary>Negativo de diseño en el paño del apoyo superior, kg-cm/m (magnitud).</summary>
    public double NegativoSuperior { get; set; }

    /// <summary>Los momentos del análisis elástico con los apoyos dados (para comparar con el criterio del proyectista), kg-cm/m.</summary>
    public (double Positivo, double NegativoInferior, double NegativoSuperior) Elasticos { get; set; }

    /// <summary>Cortante perpendicular al eje a d del paño, kg/m.</summary>
    public double Vu { get; set; }

    /// <summary>VcR sin estribos, kg/m.</summary>
    public double VcR { get; set; }

    /// <summary>Peralte efectivo del refuerzo longitudinal, cm.</summary>
    public double D { get; init; }

    /// <summary>ld del lecho inferior, para cruzarlo en el quiebre (14.4.2), cm.</summary>
    public double LongitudDeDesarrollo { get; set; }

    /// <summary>La flecha calculada.</summary>
    public DeflexionDeClaro? Deflexion { get; set; }

    /// <summary>La garganta mínima de la tabla 6.6.3.1.1 con la longitud desarrollada, cm.</summary>
    public double EspesorMinimo { get; set; }
}

/// <summary>La viga quebrada de la escalera vista en planta: cargas por tramo y flexibilidad 1/cos θ en la rampa.</summary>
internal sealed class VigaDeEscalera
{
    private readonly (double A, double B, double Q, double Omega)[] _tramos;

    /// <summary>Arma la viga; q en kg/cm por metro de ancho.</summary>
    public VigaDeEscalera(double claro, IEnumerable<(double A, double B, double Q, double Omega)> tramos, bool empotradaA, bool empotradaB)
    {
        L = claro;
        _tramos = tramos.Where(t => t.B > t.A + 1e-9).ToArray();
        RA = _tramos.Sum(t => t.Q * (t.B - t.A) * (L - ((t.A + t.B) / 2)) / L);

        double MA(double x) => 1 - (x / L);
        double MB(double x) => x / L;

        if (empotradaA && empotradaB)
        {
            var faa = Integrar(x => MA(x) * MA(x));
            var fab = Integrar(x => MA(x) * MB(x));
            var fbb = Integrar(x => MB(x) * MB(x));
            var ga = -Integrar(x => M0(x) * MA(x));
            var gb = -Integrar(x => M0(x) * MB(x));
            var det = (faa * fbb) - (fab * fab);
            MomentoA = ((ga * fbb) - (fab * gb)) / det;
            MomentoB = ((faa * gb) - (fab * ga)) / det;
        }
        else if (empotradaA)
        {
            MomentoA = -Integrar(x => M0(x) * MA(x)) / Integrar(x => MA(x) * MA(x));
        }
        else if (empotradaB)
        {
            MomentoB = -Integrar(x => M0(x) * MB(x)) / Integrar(x => MB(x) * MB(x));
        }
    }

    /// <summary>Claro, cm.</summary>
    public double L { get; }

    /// <summary>Reacción izquierda de la viga simplemente apoyada, kg.</summary>
    public double RA { get; }

    /// <summary>Momento de extremo izquierdo (negativo si hay empotramiento), kg-cm.</summary>
    public double MomentoA { get; }

    /// <summary>Momento de extremo derecho, kg-cm.</summary>
    public double MomentoB { get; }

    /// <summary>Momento de la viga simplemente apoyada, kg-cm.</summary>
    public double M0(double x)
    {
        var m = RA * x;

        foreach (var t in _tramos)
        {
            var c = Math.Clamp(x - t.A, 0, t.B - t.A);
            m -= t.Q * c * (x - (t.A + (c / 2)));
        }

        return m;
    }

    /// <summary>Momento con los de extremo, kg-cm.</summary>
    public double M(double x) => M0(x) + (MomentoA * (1 - (x / L))) + (MomentoB * x / L);

    /// <summary>Cortante vertical, kg.</summary>
    public double V(double x)
    {
        var v = RA + ((MomentoB - MomentoA) / L);

        foreach (var t in _tramos)
        {
            v -= t.Q * Math.Clamp(x - t.A, 0, t.B - t.A);
        }

        return v;
    }

    /// <summary>El tramo está en la rampa en x.</summary>
    public bool EnRampa(double x) => _tramos.Any(t => t.Omega > 1 + 1e-12 && x >= t.A - 1e-9 && x <= t.B + 1e-9);

    /// <summary>
    /// ∫ f(x)·ω(x) dx en el claro con Simpson por intervalos entre los cambios de tramo (y los cortes
    /// dados): exacto para polinomios de hasta tercer grado en cada intervalo.
    /// </summary>
    public double Integrar(Func<double, double> f, params double[] cortes)
    {
        var puntos = _tramos.SelectMany(t => new[] { t.A, t.B }).Concat(cortes).Append(0).Append(L)
            .Where(p => p >= -1e-9 && p <= L + 1e-9).Select(p => Math.Clamp(p, 0, L)).Distinct().OrderBy(p => p).ToList();
        var suma = 0.0;

        for (var i = 0; i + 1 < puntos.Count; i++)
        {
            var a = puntos[i];
            var b = puntos[i + 1];

            if (b - a < 1e-9)
            {
                continue;
            }

            var mitad = (a + b) / 2;
            var omega = _tramos.FirstOrDefault(t => mitad >= t.A && mitad <= t.B).Omega;
            omega = omega <= 0 ? 1 : omega;
            suma += omega * (b - a) / 6 * (f(a) + (4 * f(mitad)) + f(b));
        }

        return suma;
    }
}

/// <summary>El diseño y la revisión de escaleras de un tramo.</summary>
public static class DisenoDeEscalera
{
    /// <summary>Propone las mallas de menos acero y revisa la escalera.</summary>
    public static ResultadoDeEscalera Disenar(EscaleraDeUnTramo e, IReadOnlyList<VarillaCorrugada>? varillas = null)
    {
        var t = e.Garganta;
        var rec = e.Recubrimiento;
        var (pos, negInf, negSup, _, _) = Demandas(e, e.FactorDeCargaMuerta, e.FactorDeCargaViva);
        var asMin = ReglasDeLosas.AceroMinimo(100, t);
        var sMax = ReglasDeLosas.SeparacionMaximaUnaDireccion(t);

        MallaDeLosa Malla(double mu)
        {
            double? Req(VarillaCorrugada v)
            {
                var asf = Flexion.AceroRequerido(mu, SeccionDeViga.Rectangular(100, t), t - rec - (v.DiametroCm / 2), e.Concreto, e.Acero);
                return asf is null ? null : Math.Max(asf.Value, asMin);
            }

            return ReglasDeLosas.ElegirMalla(Req, sMax, varillas) ?? new MallaDeLosa(CatalogoVarillas.Numero(5), ReglasDeLosas.SeparacionMinima);
        }

        var armado = new ArmadoDeEscalera
        {
            Inferior = Malla(pos),
            SuperiorEnApoyoInferior = negInf > 0 ? Malla(negInf) : null,
            SuperiorEnApoyoSuperior = negSup > 0 ? Malla(negSup) : null,
            Transversal = ReglasDeLosas.ElegirMalla(_ => asMin, ReglasDeLosas.SeparacionMaximaPorTemperatura(t), varillas)
                          ?? new MallaDeLosa(CatalogoVarillas.Numero(3), ReglasDeLosas.SeparacionMinima)
        };
        return Revisar(e, armado);
    }

    /// <summary>Revisa la escalera con su armado.</summary>
    public static ResultadoDeEscalera Revisar(EscaleraDeUnTramo e, ArmadoDeEscalera armado)
    {
        var c = e.Concreto;
        var a = e.Acero;
        var t = e.Garganta;
        var rec = e.Recubrimiento;
        var db = armado.Inferior.Varilla.DiametroCm;
        var d = t - rec - (db / 2);
        var fd = e.FactorDeCargaMuerta;
        var fl = e.FactorDeCargaViva;
        var (pos, negInf, negSup, viga, xPos) = Demandas(e, fd, fl);
        var r = new ResultadoDeEscalera
        {
            Armado = armado,
            D = d,
            CargaUltimaRampa = (fd * (e.PesoDeLaRampa + e.CargaMuerta)) + (fl * e.CargaViva),
            CargaUltimaDescanso = (fd * (e.PesoDelDescanso + e.CargaMuerta)) + (fl * e.CargaViva),
            MomentoPositivo = pos,
            PosicionDelPositivo = xPos,
            NegativoInferior = negInf,
            NegativoSuperior = negSup
        };

        r.Avisos.Add($"θ = {e.Inclinacion:0.00}°, cos θ = {e.CosTheta:0.0000}; claro en planta {e.Claro:0} cm, longitud desarrollada {e.LongitudDesarrollada:0} cm; " +
                     $"peso propio de la rampa γ(t/cos θ + cp/2) = {e.PesoDeLaRampa:0.0} kg/m² en planta.");

        var elastico = DemandasElasticas(e, fd, fl);
        r.Elasticos = (elastico.Pos, elastico.NegInf, elastico.NegSup);

        if (e.Criterio is CriterioDeMomentosDelProyectista k)
        {
            r.Avisos.Add($"Momentos con el CRITERIO DEL PROYECTISTA (no es de la NTC): M⁺ = {k.Alfa:0.##}·Mmáx de la viga simplemente apoyada y M⁻ = {k.FraccionNegativa:0.###}·M⁺ en los apoyos no articulados (práctica de la E.060).");

            if (pos < elastico.Pos - 1e-6 || negInf < elastico.NegInf - 1e-6 || negSup < elastico.NegSup - 1e-6)
            {
                r.Avisos.Add($"El criterio del proyectista da momentos menores que el análisis elástico con los apoyos dados: M⁺ {pos:0} contra {elastico.Pos:0}, M⁻ inferior {negInf:0} contra {elastico.NegInf:0}, M⁻ superior {negSup:0} contra {elastico.NegSup:0} kg-cm/m.");
            }
        }

        // Recubrimiento.
        var rmin = e.Exposicion is ExposicionDeLosa ex ? ReglasDeLosas.RecubrimientoMinimo(db, ex, c) : Math.Max(db, 1.5);
        r.Agregar(Revision.Minimo("Recubrimiento libre", ReglasDeLosas.Inciso(e.Exposicion is null ? "4.13.2.2 b)" : "4.13.2.2 b) y 4.13.3.2"), rec, rmin, "cm"));

        // Flexión.
        var sMax = ReglasDeLosas.SeparacionMaximaUnaDireccion(t);
        ReglasDeLosas.RevisarFlexion(r, "positivo (lecho inferior)", pos, armado.Inferior, t, d, c, a, sMax, "6.6.7.1.2");

        void Negativo(string donde, double mu, MallaDeLosa? m)
        {
            if (mu <= 0 && m is null)
            {
                return;
            }

            if (m is null)
            {
                r.Agregar(Revision.Resistencia($"Flexión, negativo en el {donde}: falta el lecho superior", ReglasDeLosas.Inciso("5.2"), mu, 0, "kg-cm/m"));
                return;
            }

            ReglasDeLosas.RevisarFlexion(r, $"negativo en el {donde} (lecho superior)", mu, m, t, t - rec - (m.Varilla.DiametroCm / 2), c, a, sMax, "6.6.7.1.2");
        }

        Negativo("apoyo inferior", negInf, armado.SuperiorEnApoyoInferior);
        Negativo("apoyo superior", negSup, armado.SuperiorEnApoyoSuperior);

        // Transversal por temperatura.
        r.Agregar(Revision.Minimo("Acero transversal por contracción y temperatura", ReglasDeLosas.Inciso("13.8.2.1.1 y 6.6.6.4.1"), armado.Transversal.AceroPorMetro,
            ReglasDeLosas.AceroMinimo(100, t), "cm²/m", $"{armado.Transversal.Texto}, perpendicular al principal (6.6.7.5.1)"));
        r.Agregar(Revision.Maximo("Separación del acero transversal", ReglasDeLosas.Inciso("6.6.7.5.2.1"), armado.Transversal.Separacion,
            ReglasDeLosas.SeparacionMaximaPorTemperatura(t), "cm", "el menor de 5t y 45 cm"));

        // Cortante perpendicular al eje a d del paño.
        double Critica(bool inferior)
        {
            var cara = inferior ? e.AnchoDeApoyoInferior / 2 : e.Claro - (e.AnchoDeApoyoSuperior / 2);
            var enRampa = inferior ? e.DescansoInferior <= cara + 1e-9 : e.DescansoSuperior <= (e.AnchoDeApoyoSuperior / 2) + 1e-9;
            var paso = d * (enRampa ? e.CosTheta : 1.0);
            var x = Math.Clamp(inferior ? cara + paso : cara - paso, 0, e.Claro);
            var v = Math.Abs(viga.V(x));
            return viga.EnRampa(x) ? v * e.CosTheta : v;
        }

        var vu = Math.Max(Critica(true), Critica(false));
        var asMenor = new[] { armado.Inferior, armado.SuperiorEnApoyoInferior, armado.SuperiorEnApoyoSuperior }.Where(m => m is not null).Min(m => m!.AceroPorMetro);
        var vc = CortanteUnaDireccion.SinRefuerzo(c, 100, d, asMenor / (100 * d));
        r.Vu = vu;
        r.VcR = vc.VcR;
        r.Agregar(Revision.Resistencia("Cortante a d del paño, sin estribos", ReglasDeLosas.Inciso("6.6.4.4.2 y 5.5.3.2.1"), vu, vc.VcR, "kg/m",
            $"componente perpendicular al eje (V·cos θ en la rampa); {vc.Ecuacion}"));

        // Quiebres: ld para cruzar las varillas.
        r.LongitudDeDesarrollo = Desarrollo.Tension(armado.Inferior.Varilla, c, a);

        if (e.DescansoSuperior > 0 && viga.M(e.DescansoInferior + e.ProyeccionDeLaRampa) > 0)
        {
            r.Avisos.Add($"Quiebre rampa–descanso superior: el lecho inferior en tensión cambia de dirección hacia afuera del concreto; las varillas deben cruzarse y prolongarse ld = {r.LongitudDeDesarrollo:0} cm (14.4.2) más allá del quiebre.");
        }

        if (e.DescansoInferior > 0 && viga.M(e.DescansoInferior) < 0)
        {
            r.Avisos.Add("Quiebre descanso inferior–rampa con negativo: el lecho superior en tensión cambia de dirección hacia afuera del concreto; cruce las varillas y prolónguelas su ld.");
        }

        Deflexiones(r, e, armado, d);
        return r;
    }

    /// <summary>La viga de la escalera con unos factores de carga y los apoyos dados.</summary>
    private static VigaDeEscalera Viga(EscaleraDeUnTramo e, double fd, double fl, double viva)
    {
        var x1 = e.DescansoInferior;
        var x2 = x1 + e.ProyeccionDeLaRampa;
        double Q(double pp) => ((fd * (pp + e.CargaMuerta)) + (fl * viva)) / 100.0;
        var tramos = new[]
        {
            (0.0, x1, Q(e.PesoDelDescanso), 1.0),
            (x1, x2, Q(e.PesoDeLaRampa), 1.0 / e.CosTheta),
            (x2, e.Claro, Q(e.PesoDelDescanso), 1.0)
        };
        return new VigaDeEscalera(e.Claro, tramos, e.ApoyoInferior == ExtremoDeLaFranja.Empotrado, e.ApoyoSuperior == ExtremoDeLaFranja.Empotrado);
    }

    /// <summary>El positivo máximo y su posición, y los negativos en los paños (magnitudes), de una viga.</summary>
    private static (double Pos, double X, double NegInf, double NegSup) Extremos(EscaleraDeUnTramo e, VigaDeEscalera v)
    {
        var pos = double.NegativeInfinity;
        var xPos = 0.0;
        const int n = 400;

        for (var i = 0; i <= n; i++)
        {
            var x = e.Claro * i / n;
            var m = v.M(x);

            if (m > pos)
            {
                pos = m;
                xPos = x;
            }
        }

        var negInf = Math.Max(0, -v.M(e.AnchoDeApoyoInferior / 2));
        var negSup = Math.Max(0, -v.M(e.Claro - (e.AnchoDeApoyoSuperior / 2)));
        return (Math.Max(0, pos), xPos, negInf, negSup);
    }

    /// <summary>Los momentos del análisis elástico con los apoyos dados, con el mínimo wu·Ln²/24 en apoyos monolíticos.</summary>
    private static (double Pos, double NegInf, double NegSup) DemandasElasticas(EscaleraDeUnTramo e, double fd, double fl)
    {
        var v = Viga(e, fd, fl, e.CargaViva);
        var (pos, _, negInf, negSup) = Extremos(e, v);
        var wu = Math.Max((fd * (e.PesoDeLaRampa + e.CargaMuerta)) + (fl * e.CargaViva), (fd * (e.PesoDelDescanso + e.CargaMuerta)) + (fl * e.CargaViva)) / 100.0;
        var minimo = wu * e.ClaroLibre * e.ClaroLibre / 24;

        if (e.ApoyoInferior == ExtremoDeLaFranja.Monolitico)
        {
            negInf = Math.Max(negInf, minimo);
        }

        if (e.ApoyoSuperior == ExtremoDeLaFranja.Monolitico)
        {
            negSup = Math.Max(negSup, minimo);
        }

        return (pos, negInf, negSup);
    }

    /// <summary>Las demandas de diseño: elásticas o con el criterio del proyectista.</summary>
    private static (double Pos, double NegInf, double NegSup, VigaDeEscalera Viga, double XPos) Demandas(EscaleraDeUnTramo e, double fd, double fl)
    {
        var viga = Viga(e, fd, fl, e.CargaViva);
        var (_, xPos, _, _) = Extremos(e, viga);

        if (e.Criterio is CriterioDeMomentosDelProyectista k)
        {
            var simple = Viga(e with { ApoyoInferior = ExtremoDeLaFranja.Articulado, ApoyoSuperior = ExtremoDeLaFranja.Articulado }, fd, fl, e.CargaViva);
            var (m0, x0, _, _) = Extremos(e, simple);
            var pos = k.Alfa * m0;
            var negInf = e.ApoyoInferior == ExtremoDeLaFranja.Articulado ? 0 : k.FraccionNegativa * pos;
            var negSup = e.ApoyoSuperior == ExtremoDeLaFranja.Articulado ? 0 : k.FraccionNegativa * pos;
            return (pos, negInf, negSup, viga, x0);
        }

        var el = DemandasElasticas(e, fd, fl);
        return (el.Pos, el.NegInf, el.NegSup, viga, xPos);
    }

    /// <summary>El espesor mínimo (tabla 6.6.3.1.1 con la longitud desarrollada) y la flecha vertical al centro.</summary>
    private static void Deflexiones(ResultadoDeEscalera r, EscaleraDeUnTramo e, ArmadoDeEscalera armado, double d)
    {
        var c = e.Concreto;
        var a = e.Acero;
        var t = e.Garganta;
        var contInf = e.ApoyoInferior == ExtremoDeLaFranja.Empotrado;
        var contSup = e.ApoyoSuperior == ExtremoDeLaFranja.Empotrado;
        var apoyo = contInf && contSup ? ApoyoDeClaro.AmbosExtremosContinuos : contInf || contSup ? ApoyoDeClaro.UnExtremoContinuo : ApoyoDeClaro.Simple;
        // No es una revisión que falle: con t menor que el de la tabla rige la flecha calculada (6.6.3.2.1).
        var hmin = ReglasDeLosas.EspesorMinimoUnaDireccion(e.LongitudDesarrollada, apoyo, a);
        var exime = t >= hmin - 1e-9;
        r.EspesorMinimo = hmin;
        r.Avisos.Add($"Garganta t = {t:0.#} cm {(exime ? "≥" : "<")} t mín = {hmin:0.00} cm de la tabla 6.6.3.1.1 con la longitud desarrollada " +
                     $"{e.LongitudDesarrollada:0} cm ({apoyo}){(exime ? "." : ": se calcula la flecha y rige (6.6.3.2.1).")}");

        var total = Viga(e, 1.0, 1.0, e.CargaViva);
        var sostenida = Viga(e, 1.0, 1.0, e.CargaVivaMedia);
        var ec = c.Ec;
        var nMod = a.Es / ec;
        var ig = 100 * t * t * t / 12;
        var mag = ReglasDeLosas.ModuloDeRotura(c) * ig / (t / 2);
        var iag3 = ReglasDeLosas.SeccionAgrietada(100, d, armado.Inferior.AceroPorMetro, nMod).Iag;
        var xc = e.Claro / 2;

        double IagSup(MallaDeLosa? m) => m is null ? 0 : ReglasDeLosas.SeccionAgrietada(100, t - e.Recubrimiento - (m.Varilla.DiametroCm / 2), m.AceroPorMetro, nMod).Iag;

        double Ie(VigaDeEscalera v)
        {
            var i3 = ReglasDeLosas.InerciaEfectiva(v.M(xc), mag, ig, iag3);
            var i1 = armado.SuperiorEnApoyoInferior is null ? ig : ReglasDeLosas.InerciaEfectiva(v.M(e.AnchoDeApoyoInferior / 2), mag, ig, IagSup(armado.SuperiorEnApoyoInferior));
            var i2 = armado.SuperiorEnApoyoSuperior is null ? ig : ReglasDeLosas.InerciaEfectiva(v.M(e.Claro - (e.AnchoDeApoyoSuperior / 2)), mag, ig, IagSup(armado.SuperiorEnApoyoSuperior));
            return contInf && contSup ? (i1 + i2 + (2 * i3)) / 4 : contInf ? (i1 + (2 * i3)) / 3 : contSup ? (i2 + (2 * i3)) / 3 : i3;
        }

        // Trabajo virtual con una carga unitaria vertical al centro de la viga simplemente apoyada (teorema de reducción).
        double Unitario(double x) => x <= xc ? x * (e.Claro - xc) / e.Claro : xc * (e.Claro - x) / e.Claro;
        double Flecha(VigaDeEscalera v, double ie) => v.Integrar(x => v.M(x) * Unitario(x), xc) / (ec * ie);

        var ieT = Ie(total);
        var ieS = Ie(sostenida);
        var inmediata = Flecha(total, ieT);
        var deSostenida = Flecha(sostenida, ieS);
        var lambda = ReglasDeLosas.Xi(e.MesesDeCargaSostenida, c);
        var diferida = lambda * deSostenida;
        var largo = inmediata + diferida;
        var limite = ReglasDeLosas.DeflexionLimite(e.Claro, e.SoportaElementosQueSeDanan);
        r.Deflexion = new DeflexionDeClaro(1, inmediata, deSostenida, diferida, largo, limite, ieT);

        if (!exime || e.SoportaElementosQueSeDanan)
        {
            r.Agregar(Revision.Maximo("Flecha vertical a largo plazo al centro", ReglasDeLosas.Inciso("6.6.3.2.1, 13.4.1.1, 13.4.3 y 13.4.4"), largo, limite, "cm",
                $"inmediata {inmediata:0.000} + λΔ·sostenida = {lambda:0.00}·{deSostenida:0.000} cm; Ie = {ieT:0} cm⁴/m; límite con el claro en planta"));
        }
        else
        {
            r.Avisos.Add($"La garganta cumple la tabla 6.6.3.1.1: la flecha calculada ({largo:0.00} cm contra {limite:0.00} cm) es informativa.");
        }
    }
}
