using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  EL CIMIENTO CORRIDO DE PIEDRA BAJO UN MURO (NTC-Mampostería 2023, 9.3, 9.4 y 4.1.16)
//
//  El programa original ponía bajo cada muro del primer piso un cimiento corrido de concreto ciclópeo
//  con un sobrecimiento, dimensionado con la presión admisible del suelo: eso es práctica y norma
//  peruanas (E.050, E.070) y no tiene equivalente en la NTC. Su equivalente mexicano es el cimiento de
//  mampostería de piedra braza, que la NTC-Mampostería trata en el capítulo 9:
//
//    - escarpio: la pendiente de las caras inclinadas, medida desde la arista de la dala, no menor que
//      1.5 vertical : 1 horizontal (9.4.1);
//    - compresión en la corona: PR = FR·f'm·AT(1 − 2e/t) con FR·f'm = 20 kg/cm² (9.3.1.1, ec. 9.3.2.1), al
//      80 % si la altura es de 5 a 10 veces el espesor medio (9.3.2.1);
//    - los cimientos de lindero (un paramento vertical) se revisan a torsión, salvo que haya cimientos
//      perpendiculares a no más de lo que dice la tabla 9.4.3 (9.4.2 y 9.4.3);
//    - dala de concreto sobre el cimiento (9.4.4) y castillos empotrados al menos 40 cm y Ldh (9.4.4, 4.1.16.5).
//
//  La presión en el suelo se compara con la resistencia de diseño del terreno que da la NTC-Cimentaciones
//  (estados límite); esa resistencia la calcula quien diseña la cimentación y aquí se recibe como dato:
//  no hay una «qadm» ni el 1.3·qadm del original. Un cimiento de concreto reforzado (zapata corrida) se
//  diseña con la NTC-Concreto y no es de este módulo.
//
//  Escrito desde cero con la NTC-Mampostería 2023.
// ============================================================================

/// <summary>Un cimiento corrido de mampostería de piedra, en sección transversal.</summary>
/// <param name="AnchoDeCorona">Ancho arriba, donde se apoya la dala y el muro, cm.</param>
/// <param name="AnchoDeBase">Ancho de desplante, cm.</param>
/// <param name="Altura">Altura del cimiento de piedra, cm.</param>
/// <param name="DeLindero">Trapecio con un paramento vertical y el otro inclinado (9.4.2); si no, simétrico.</param>
/// <param name="PesoVolumetrico">Peso volumétrico de la mampostería de piedra, kg/m³ (de la NTC-Criterios o del proyecto).</param>
public sealed record CimientoDePiedra(double AnchoDeCorona, double AnchoDeBase, double Altura, bool DeLindero, double PesoVolumetrico)
{
    /// <summary>La pendiente del escarpio, vertical entre horizontal (9.4.1).</summary>
    public double Pendiente
    {
        get
        {
            var vuelo = DeLindero ? AnchoDeBase - AnchoDeCorona : (AnchoDeBase - AnchoDeCorona) / 2.0;
            return vuelo > 1e-9 ? Altura / vuelo : double.PositiveInfinity;
        }
    }

    /// <summary>El área de la sección transversal, cm².</summary>
    public double Area => (AnchoDeCorona + AnchoDeBase) / 2.0 * Altura;

    /// <summary>El peso propio por metro de cimiento, kg/m.</summary>
    public double PesoPorMetro => Area * 1e-4 * PesoVolumetrico;
}

/// <summary>Las cargas y datos del suelo con que se revisa un cimiento de piedra, por metro de cimiento.</summary>
/// <param name="CargaDeServicio">La carga del muro sin factor, kg/m (para la tabla 9.4.3).</param>
/// <param name="FactorDeCarga">El factor de carga de la combinación que se revisa (NTC-Criterios).</param>
/// <param name="ResistenciaDelSuelo">La resistencia de diseño del terreno por unidad de área según la NTC-Cimentaciones, kg/m².</param>
/// <param name="Excentricidad">e de la carga respecto del eje de la corona, cm (ec. 9.3.2.1).</param>
/// <param name="ClaroEntrePerpendiculares">Claro entre cimientos perpendiculares (ejes menos el promedio de sus anchos medios), m; 0 si no se revisa la tabla 9.4.3.</param>
public sealed record CargasDelCimiento(
    double CargaDeServicio, double FactorDeCarga, double ResistenciaDelSuelo, double Excentricidad = 0.0, double ClaroEntrePerpendiculares = 0.0);

/// <summary>La revisión del cimiento de piedra.</summary>
public static class RevisionDeCimientos
{
    private const string N = "NTC-Mampostería 2023, ";

    /// <summary>FR·f'm de la mampostería de piedras naturales con mortero tipo I o II, kg/cm² (9.3.1.1).</summary>
    public const double ResistenciaACompresion = 20.0;

    /// <summary>FR·v'm de la mampostería de piedras naturales, kg/cm² (9.3.1.1).</summary>
    public const double ResistenciaACortante = 0.6;

    /// <summary>
    /// El claro máximo entre cimientos perpendiculares para no revisar a torsión un cimiento de lindero
    /// (tabla 9.4.3), m, según la presión de contacto en kg/m²; null por encima de 5 000 kg/m², donde la
    /// tabla ya no da valor y hay que revisar la torsión.
    /// </summary>
    public static double? ClaroMaximoSinTorsion(double presionDeContacto) =>
        presionDeContacto < 2000.0 ? 10.0
        : presionDeContacto <= 2500.0 ? 9.0
        : presionDeContacto <= 3000.0 ? 7.5
        : presionDeContacto <= 4000.0 ? 6.0
        : presionDeContacto <= 5000.0 ? 4.5
        : null;

    /// <summary>Revisa un cimiento de piedra por metro de longitud.</summary>
    public static ResultadoDeRevision Revisar(CimientoDePiedra c, CargasDelCimiento q)
    {
        var r = new ResultadoDeRevision();

        r.Agregar(Revision.Minimo("Pendiente del escarpio (vertical : horizontal)", N + "9.4.1", c.Pendiente, 1.5, "",
            c.DeLindero ? "un paramento vertical y el otro inclinado" : "dos caras inclinadas, medidas desde la arista de la dala"));

        // Compresión en la corona, la sección más angosta: AT de un metro.
        var pu = q.CargaDeServicio * q.FactorDeCarga;
        var t = c.AnchoDeCorona;
        var espesorMedio = (c.AnchoDeCorona + c.AnchoDeBase) / 2.0;
        var esbeltez = c.Altura / espesorMedio;
        var factor = esbeltez <= 5.0 ? 1.0 : esbeltez <= 10.0 ? 0.8 : double.NaN;
        var pr = ResistenciaACompresion * (t * 100.0) * Math.Max(0.0, 1.0 - (2.0 * q.Excentricidad / t)) * (double.IsNaN(factor) ? 0.0 : factor);
        r.Agregar(Revision.Resistencia("Carga vertical en la corona del cimiento (por metro)", N + "9.3.2.1", pu, pr, "kg",
            Invariant($"PR = FR·f'm·AT(1 − 2e/t) con FR·f'm = 20 kg/cm² (9.3.1.1); altura/espesor medio = {esbeltez:0.##}")));

        if (double.IsNaN(factor))
        {
            r.Avisos.Add("La altura del cimiento pasa de diez veces su espesor medio: hay que considerar la esbeltez como en 3.1.2 (9.3.2.1).");
        }

        // Presión en el suelo con el peso propio, contra la resistencia de diseño de la NTC-Cimentaciones.
        var presion = (pu + (q.FactorDeCarga * c.PesoPorMetro)) / (c.AnchoDeBase / 100.0);
        r.Agregar(Revision.Resistencia("Presión de diseño en el terreno", "NTC-Cimentaciones 2023 (resistencia del terreno, dato)", presion, q.ResistenciaDelSuelo, "kg/m²",
            "(Pu + FC·peso propio)/B; la resistencia de diseño del terreno es la de la NTC-Cimentaciones"));

        if (c.DeLindero && q.ClaroEntrePerpendiculares > 0)
        {
            var contacto = (q.CargaDeServicio + c.PesoPorMetro) / (c.AnchoDeBase / 100.0);
            var maximo = ClaroMaximoSinTorsion(contacto);
            r.Agregar(Revision.Maximo("Claro entre cimientos perpendiculares (lindero sin revisar torsión)", N + "9.4.3",
                q.ClaroEntrePerpendiculares, maximo ?? 0.0, "m",
                Invariant($"presión de contacto de servicio = {contacto:0} kg/m²") + (maximo is null ? "; más de 5 000 kg/m²: hay que revisar la torsión (9.4.2)" : "")));
        }
        else if (c.DeLindero)
        {
            r.Avisos.Add("Cimiento de lindero: se revisa su estabilidad a torsión (9.4.2) salvo que haya cimientos perpendiculares a las separaciones de la tabla 9.4.3.");
        }

        r.Avisos.Add("Sobre el cimiento va una dala de concreto reforzado (9.4.4) y los castillos se empotran no menos de 40 cm ni de Ldh, rellenos con su concreto (9.4.4, 4.1.16.5); en el diseño se descuenta el área que se pierde en los cruces de cimientos (9.4.5).");
        return r;
    }
}
