using CadLink.Diseno.Concreto;
using static System.FormattableString;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  EL REFUERZO HORIZONTAL DE UN MURO CONFINADO (NTC-Mampostería 2023, 6.5.3 y 6.5.4)
//
//  Dos maneras de reforzar a cortante un muro confinado:
//    - barras o alambres corrugados en las juntas de mortero, continuos entre castillos y anclados en
//      ellos con dobleces a 90° (6.5.3, 4.2.6.2); la escalerilla no cuenta (6.5.3.1.2);
//    - malla de alambre soldado recubierta de mortero tipo I (6.5.4, 4.2.6.3).
//
//  Aquí van la cuantía resistente ph·fyh, sus límites y el detallado. La contribución a la resistencia,
//  VsR, la calcula la revisión del muro, porque depende de su VmR (6.5.3.4).
//
//  Escrito desde cero con la NTC-Mampostería 2023: el refuerzo horizontal de la E.070 del programa
//  original (ρ ≥ 0.001, «8.6.1») no tiene equivalente en la NTC, que pide ph·fyh ≥ 3 kg/cm².
// ============================================================================

/// <summary>El tipo de refuerzo horizontal.</summary>
public enum TipoDeRefuerzoHorizontal
{
    /// <summary>Barras o alambres corrugados en las juntas (6.5.3).</summary>
    BarrasEnJuntas,

    /// <summary>Malla de alambre soldado recubierta de mortero (6.5.4).</summary>
    MallaRecubierta
}

/// <summary>El refuerzo horizontal de un muro confinado.</summary>
/// <param name="Area">
/// Con barras: Ash, el área de las barras de una junta reforzada, cm². Con malla: el área de los alambres
/// horizontales por metro de altura de una cara, cm²/m (solo cuentan los horizontales, 6.5.4.2.1).
/// </param>
/// <param name="Separacion">sh, la separación de las juntas reforzadas (o de los alambres horizontales de la malla), cm.</param>
/// <param name="Fyh">fyh, esfuerzo de fluencia especificado, kg/cm².</param>
/// <param name="DiametroCm">Diámetro de la barra o del alambre, cm.</param>
/// <param name="Caras">Caras del muro con malla (1 o 2).</param>
/// <param name="EspesorDeJunta">hj, espesor de la junta horizontal de mortero, cm.</param>
/// <param name="AlturaDeHilada">Altura de una hilada (pieza más junta), cm, para el límite de seis hiladas; 0 si no se revisa.</param>
/// <param name="Escalerilla">Armadura plana de alambres soldados: no se permite para resistir el sismo (6.5.3.1.2).</param>
/// <param name="RecubrimientoDeMortero">Espesor del mortero sobre la malla, cm (6.5.4.1.5).</param>
public sealed record RefuerzoHorizontal(
    TipoDeRefuerzoHorizontal Tipo, double Area, double Separacion, double Fyh, double DiametroCm, int Caras = 1,
    double EspesorDeJunta = 1.0, double AlturaDeHilada = 0.0, bool Escalerilla = false, double RecubrimientoDeMortero = 0.0)
{
    /// <summary>ph = Ash/(sh·t) (ec. 6.5.3.4.1.b), con t el espesor de la mampostería (6.5.4.2.3).</summary>
    public double Cuantia(double espesor) => Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas
        ? Area / (Separacion * espesor)
        : Area * Caras / (100.0 * espesor);

    /// <summary>La cuantía resistente ph·fyh, kg/cm².</summary>
    public double CuantiaResistente(double espesor) => Cuantia(espesor) * Fyh;

    /// <summary>El mínimo de ph·fyh: 3 kg/cm² con barras (6.5.3.3.1) y 2.5 con malla (6.5.4.2.4).</summary>
    public double CuantiaResistenteMinima => Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas ? 3.0 : 2.5;

    /// <summary>
    /// El máximo de ph·fyh. Con barras, 0.15f'm·fan, pero no menos de 3 ni más de 0.05hj·fyh/sh (6.5.3.3.2);
    /// con malla, 0.15f'm·fan (6.5.4.2.4), sin bajar del mínimo.
    /// </summary>
    /// <remarks>
    /// Con f'm·fan ≤ 20 kg/cm² (el tabique rojo de f'm = 20, por ejemplo) el máximo de las barras es el
    /// mismo mínimo, 3 kg/cm²: ningún armado real lo cumple exacto. El comentario a 6.5.3.4 dice que en ese
    /// caso «puede aceptarse incluir el refuerzo mínimo»; la revisión se hace tal como dice el texto y se
    /// avisa. Con malla el texto no dice «pero no menor que», pero se aplica el mismo criterio del
    /// comentario para no exigir algo imposible.
    /// </remarks>
    public double CuantiaResistenteMaxima(MaterialDeMamposteria m)
    {
        var porResistencia = Math.Max(0.15 * m.Fm * m.Pieza.FactorDeAreaNeta, CuantiaResistenteMinima);

        return Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas
            ? Math.Min(porResistencia, 0.05 * EspesorDeJunta * Fyh / Separacion)
            : porResistencia;
    }

    /// <summary>
    /// (ph·fyh)e, la cuantía resistente efectiva: ph·fyh sin pasar de 0.1f'm·fan (ec. 6.5.3.4.1.c). Cero si el
    /// refuerzo no puede contar: escalerilla, o por debajo del mínimo de 6.5.3.3.1 o 6.5.4.2.4.
    /// </summary>
    public double CuantiaResistenteEfectiva(MaterialDeMamposteria m, double espesor)
    {
        var phfyh = CuantiaResistente(espesor);

        if (Escalerilla || phfyh < CuantiaResistenteMinima - 1e-9)
        {
            return 0.0;
        }

        return Math.Min(phfyh, m.CuantiaResistenteLimite);
    }

    /// <summary>ηs: el de la mampostería con barras (ec. 6.5.3.4.1.g) y 0.5 con malla (6.5.4.3.3).</summary>
    public double EtaS(MaterialDeMamposteria m) => Tipo == TipoDeRefuerzoHorizontal.MallaRecubierta ? 0.5 : m.EtaS;

    /// <summary>Barras o alambres corrugados en juntas: <paramref name="porJunta"/> barras de diámetro <paramref name="diametroCm"/> cada <paramref name="separacion"/> cm.</summary>
    public static RefuerzoHorizontal Barras(int porJunta, double diametroCm, double separacion, double fyh,
        double espesorDeJunta = 1.0, double alturaDeHilada = 0.0) =>
        new(TipoDeRefuerzoHorizontal.BarrasEnJuntas, porJunta * Math.PI * diametroCm * diametroCm / 4.0, separacion, fyh, diametroCm,
            1, espesorDeJunta, alturaDeHilada);

    /// <summary>Malla de alambre soldado: el área de sus alambres horizontales por metro y cara (la 6×6-10/10 da 0.61 cm²/m).</summary>
    public static RefuerzoHorizontal Malla(double areaPorMetro, double separacionDeAlambres, double fyh, double diametroCm,
        int caras = 1, double recubrimientoDeMortero = 1.5) =>
        new(TipoDeRefuerzoHorizontal.MallaRecubierta, areaPorMetro, separacionDeAlambres, fyh, diametroCm, caras, 0.0, 0.0, false, recubrimientoDeMortero);

    /// <summary>
    /// Las revisiones del refuerzo horizontal en un muro de espesor <paramref name="espesor"/> confinado por
    /// castillos de peralte <paramref name="hcCastillo"/> (para el anclaje, 4.2.6.2).
    /// </summary>
    public IReadOnlyList<Revision> Revisar(MaterialDeMamposteria m, double espesor, double hcCastillo, double recubrimientoDelCastillo,
        MaterialConcreto concretoDelCastillo, List<string> avisos)
    {
        const string N = "NTC-Mampostería 2023, ";
        var r = new List<Revision>();
        var phfyh = CuantiaResistente(espesor);
        var maxima = CuantiaResistenteMaxima(m);

        if (Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas)
        {
            r.Add(Revision.Maximo("Escalerilla como refuerzo para sismo", N + "6.5.3.1.2", Escalerilla ? 1.0 : 0.0, 0.0, "",
                "no se permite: los alambres se fracturan en las soldaduras"));
            r.Add(Revision.Maximo("fyh del refuerzo horizontal", N + "6.5.3.1.3", Fyh, 6000.0, "kg/cm²"));
            r.Add(Revision.Minimo("Diámetro del refuerzo horizontal", N + "4.2.2.2.1", DiametroCm, 0.35, "cm"));
            r.Add(Revision.Maximo("Diámetro del refuerzo horizontal contra la junta (3/4 hj)", N + "4.2.2.2.1", DiametroCm, 0.75 * EspesorDeJunta, "cm",
                "salvo piezas especiales con canal en U"));
            var sMax = AlturaDeHilada > 0 ? Math.Min(45.0, 6.0 * AlturaDeHilada) : 45.0;
            r.Add(Revision.Maximo("Separación sh del refuerzo horizontal", N + "6.5.3.2.1", Separacion, sMax, "cm",
                AlturaDeHilada > 0 ? "no más de seis hiladas ni de 45 cm" : "no más de 45 cm (y de seis hiladas, que no se revisó)"));
            r.Add(Revision.Minimo("Cuantía resistente ph·fyh", N + "6.5.3.3.1", phfyh, CuantiaResistenteMinima, "kg/cm²"));
            r.Add(Revision.Maximo("Cuantía resistente máxima ph·fyh", N + "6.5.3.3.2", phfyh, maxima, "kg/cm²",
                Invariant($"0.15f'm·fan = {0.15 * m.Fm * m.Pieza.FactorDeAreaNeta:0.##}, no menos de 3 ni más de 0.05hj·fyh/sh = {0.05 * EspesorDeJunta * Fyh / Separacion:0.##}")));

            // Anclaje con doblez a 90° dentro del castillo; la sección crítica es la cara del castillo (4.2.6.2.5).
            var alambre = new VarillaCorrugada(DiametroCm / 2.54 * 8.0);
            var ldh = Desarrollo.Gancho(alambre, concretoDelCastillo, new MaterialAcero(Fyh));
            var disponible = hcCastillo - recubrimientoDelCastillo;
            r.Add(Revision.Minimo("Anclaje del refuerzo horizontal en el castillo", N + "4.2.6.2.5", disponible, ldh, "cm",
                Invariant($"Ldh de la NTC-Concreto 14.4.3.1 (mínimo 15 cm) contra hc − recubrimiento = {disponible:0.#} cm")));
        }
        else
        {
            r.Add(Revision.Maximo("fyh de la malla", N + "6.5.4.1.3", Fyh, 5000.0, "kg/cm²"));
            r.Add(Revision.Minimo("Cuantía resistente ph·fyh de la malla", N + "6.5.4.2.4", phfyh, CuantiaResistenteMinima, "kg/cm²",
                "solo los alambres horizontales y el espesor de la mampostería"));
            r.Add(Revision.Maximo("Cuantía resistente máxima de la malla", N + "6.5.4.2.4", phfyh, maxima, "kg/cm²", "0.15f'm·fan"));
            r.Add(Revision.Minimo("Recubrimiento de mortero tipo I sobre la malla", N + "6.5.4.1.5", RecubrimientoDeMortero, 1.5, "cm"));
            avisos.Add("La malla lleva la misma área por metro en las dos direcciones (6.5.4.1.2), se ancla según 4.2.6.3 y no se traslapa a lo largo del muro (4.2.7.7).");
        }

        if (Math.Abs(maxima - CuantiaResistenteMinima) < 1e-9 && Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas)
        {
            avisos.Add(Invariant($"Con f'm·fan = {m.Fm * m.Pieza.FactorDeAreaNeta:0.##} kg/cm² el máximo de ph·fyh (6.5.3.3.2) coincide con el mínimo, 3 kg/cm²; el comentario a 6.5.3.4 acepta poner el refuerzo mínimo. La resistencia se calcula con (ph·fyh)e ≤ 0.1f'm·fan = {m.CuantiaResistenteLimite:0.##} kg/cm²."));
        }

        return r;
    }

    /// <summary>«2 alambres de 5 mm @ 24 cm (ph·fyh = 7.01 kg/cm²)».</summary>
    public string Descripcion(double espesor) => Tipo == TipoDeRefuerzoHorizontal.BarrasEnJuntas
        ? Invariant($"{Area / (Math.PI * DiametroCm * DiametroCm / 4.0):0} de {DiametroCm * 10.0:0.#} mm @ {Separacion:0.#} cm (ph·fyh = {CuantiaResistente(espesor):0.##} kg/cm²)")
        : Invariant($"malla de {Area:0.##} cm²/m en {Caras} cara(s) (ph·fyh = {CuantiaResistente(espesor):0.##} kg/cm²)");
}
