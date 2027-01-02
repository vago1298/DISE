using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  CONTRATRABES Y TRABES DE LIGA (NTC-Concreto 2023, 9.5, con las reglas de vigas de 6.3)
//
//  Con las fuerzas que se les den (del análisis de la estructura con su cimentación, 9.3.1.1, o
//  del equilibrio de una zapata de lindero):
//
//    - DIMENSIONES MÍNIMAS (9.5.1.1): la menor dimensión de la sección no menor que el claro libre
//      entre 20 ni que 450 mm, en trabes de liga y contratrabes que unen muros, pilas, pilotes o
//      zapatas.
//    - ESTRIBOS CERRADOS a no más de la mitad de la menor dimensión ni de 300 mm (9.5.1.2), además
//      de los de cortante: Vc con refuerzo mínimo (5.5.3.1.1), Vs = Av·fy·d/s (5.5.3.6.1), el
//      mínimo de la tabla 6.3.5.4.4, la separación de la tabla 6.3.7.6.2.2 y el límite de la
//      sección (5.5.2.2).
//    - FLEXIÓN en las dos caras con el análisis de la sección (5.2), el mínimo de 6.3.5.1 (al menos
//      2#4 y el mayor de 0.8√f'c/fy·b·d y 14/fy·b·d) y la sección controlada por tensión (6.3.3.3.1).
//    - Si forman parte del sistema que resiste el sismo, rigen además los requisitos de
//      ductilidad del Q del análisis (9.5.1.3): se avisa.
//
//  LA ZAPATA DE LINDERO CON TRABE DE LIGA. La columna de lindero queda a una distancia e del centro
//  de su zapata; una trabe rígida que la liga con la columna interior (a L entre ejes) toma el
//  momento P1·e y equilibra: R1 = P1·L/(L − e) bajo la zapata de lindero y R2 = P2 − P1·e/(L − e)
//  bajo la interior. La trabe trabaja con el cortante R1 − P1 y el momento P1·e. Es la salida que
//  el programa original sugería («añada una viga de conexión») sin calcularla.
//
//  Escrito desde cero con la NTC-Concreto 2023 (el original diseñaba las vigas de cimentación con
//  las reglas de la E.060 en cimentacion_engine.py).
// ============================================================================

/// <summary>Una contratrabe o trabe de liga de sección rectangular. Todo en cm.</summary>
public sealed record Contratrabe
{
    /// <summary>Como se llama.</summary>
    public string Nombre { get; init; } = "CT-1";

    /// <summary>Ancho b, cm.</summary>
    public required double Ancho { get; init; }

    /// <summary>Peralte total h, cm.</summary>
    public required double Peralte { get; init; }

    /// <summary>Claro libre entre columnas (o entre los elementos que une), cm.</summary>
    public required double ClaroLibre { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre al estribo, cm (tabla 9.2.2.2: 75 mm contra el terreno).</summary>
    public double Recubrimiento { get; init; } = 7.5;

    /// <summary>Forma parte del sistema que resiste el sismo (9.5.1.3).</summary>
    public bool ParteDelSistemaSismico { get; init; }
}

/// <summary>El armado de una contratrabe.</summary>
/// <param name="Inferiores">Número de varillas inferiores.</param>
/// <param name="VarillaInferior">Su número.</param>
/// <param name="Superiores">Número de varillas superiores.</param>
/// <param name="VarillaSuperior">Su número.</param>
/// <param name="Estribo">Varilla del estribo cerrado.</param>
/// <param name="Ramas">Ramas verticales del estribo.</param>
/// <param name="Separacion">Separación de los estribos, cm.</param>
public sealed record ArmadoDeContratrabe(
    int Inferiores, VarillaCorrugada VarillaInferior, int Superiores, VarillaCorrugada VarillaSuperior,
    VarillaCorrugada Estribo, int Ramas, double Separacion);

/// <summary>Las fuerzas de diseño de una contratrabe en una combinación (kg, kg-cm).</summary>
/// <param name="Nombre">La combinación.</param>
/// <param name="MuInferior">Momento que tensa la cara inferior, kg-cm.</param>
/// <param name="MuSuperior">Momento que tensa la cara superior (valor absoluto), kg-cm.</param>
/// <param name="Vu">Cortante, kg.</param>
public sealed record FuerzasEnContratrabe(string Nombre, double MuInferior, double MuSuperior, double Vu);

/// <summary>El equilibrio de una zapata de lindero ligada a la columna interior.</summary>
/// <param name="ReaccionDeLindero">R1 bajo la zapata de lindero, kg.</param>
/// <param name="ReaccionInterior">R2 bajo la zapata interior, kg.</param>
/// <param name="MomentoEnLaTrabe">El momento máximo en la trabe, P1·e, kg-cm (tensa la cara superior).</param>
/// <param name="CortanteEnLaTrabe">El cortante en la trabe, R1 − P1, kg.</param>
public sealed record EquilibrioDeLindero(double ReaccionDeLindero, double ReaccionInterior, double MomentoEnLaTrabe, double CortanteEnLaTrabe);

/// <summary>Las cuentas de las trabes de liga de las zapatas de lindero.</summary>
public static class TrabesDeLiga
{
    /// <summary>
    /// El equilibrio de la zapata de lindero con trabe de liga rígida: R1 = P1·L/(L − e),
    /// R2 = P2 − P1·e/(L − e), M = P1·e y V = R1 − P1.
    /// </summary>
    /// <param name="p1">Carga de la columna de lindero, kg.</param>
    /// <param name="p2">Carga de la columna interior, kg.</param>
    /// <param name="distanciaEntreEjes">L, entre los ejes de las dos columnas, cm.</param>
    /// <param name="excentricidad">e, del eje de la columna de lindero al centro de su zapata, cm.</param>
    public static EquilibrioDeLindero ZapataDeLindero(double p1, double p2, double distanciaEntreEjes, double excentricidad)
    {
        var l = distanciaEntreEjes;
        var e = excentricidad;
        var r1 = p1 * l / (l - e);
        var r2 = p2 - (p1 * e / (l - e));
        return new EquilibrioDeLindero(r1, r2, p1 * e, r1 - p1);
    }
}

/// <summary>La revisión de contratrabes y trabes de liga.</summary>
public static class RevisionDeContratrabes
{
    private const string Ntc = "NTC-Concreto 2023, ";

    /// <summary>Revisa la contratrabe con su armado para las fuerzas dadas.</summary>
    public static ResultadoDeRevision Revisar(Contratrabe t, ArmadoDeContratrabe armado, IReadOnlyList<FuerzasEnContratrabe> fuerzas)
    {
        var r = new ResultadoDeRevision();
        var c = t.Concreto;
        var a = t.Acero;
        var b = t.Ancho;
        var h = t.Peralte;
        var menor = Math.Min(b, h);
        var alEstribo = t.Recubrimiento + armado.Estribo.DiametroCm;
        var dInf = h - alEstribo - (armado.VarillaInferior.DiametroCm / 2);
        var dSup = h - alEstribo - (armado.VarillaSuperior.DiametroCm / 2);
        var asInf = armado.Inferiores * armado.VarillaInferior.AreaCm2;
        var asSup = armado.Superiores * armado.VarillaSuperior.AreaCm2;
        var seccion = SeccionDeViga.Rectangular(b, h);

        r.Agregar(Revision.Minimo("Menor dimensión de la sección", Ntc + "9.5.1.1", menor, Math.Max(t.ClaroLibre / 20, 45.0), "cm",
            $"el mayor de Ln/20 = {t.ClaroLibre / 20:0.0} cm y 45 cm"));

        // Flexión en las dos caras, con el acero de la otra cara a compresión.
        var muInf = fuerzas.Select(f => f.MuInferior).DefaultIfEmpty(0).Max();
        var muSup = fuerzas.Select(f => f.MuSuperior).DefaultIfEmpty(0).Max();
        var abajo = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(asInf, dInf), new CapaDeAcero(asSup, h - dSup) }, c, a);
        var arriba = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(asSup, dSup), new CapaDeAcero(asInf, h - dInf) }, c, a);
        r.Agregar(Revision.Resistencia("Flexión con tensión abajo", Ntc + "5.2 y 6.3", muInf, abajo.MR, "kg-cm", $"{armado.Inferiores}{armado.VarillaInferior.Nombre}, d = {dInf:0.0} cm"));
        r.Agregar(Revision.Resistencia("Flexión con tensión arriba", Ntc + "5.2 y 6.3", muSup, arriba.MR, "kg-cm", $"{armado.Superiores}{armado.VarillaSuperior.Nombre}, d = {dSup:0.0} cm"));

        var cuantiaMin = Math.Max(0.8 * Math.Sqrt(c.Fc) / Math.Min(a.Fy, 5600), 14.0 / Math.Min(a.Fy, 5600));
        var dosDel4 = 2 * CatalogoVarillas.Numero(4).AreaCm2;
        r.Agregar(Revision.Minimo("Acero mínimo inferior", Ntc + "6.3.5.1.1 y 6.3.5.1.2", asInf, Math.Max(cuantiaMin * b * dInf, dosDel4), "cm²",
            "el mayor de 0.8√f'c/fy·b·d y 14/fy·b·d, y no menos de 2#4 corridas"));
        r.Agregar(Revision.Minimo("Acero mínimo superior", Ntc + "6.3.5.1.1 y 6.3.5.1.2", asSup, Math.Max(cuantiaMin * b * dSup, dosDel4), "cm²",
            "las contratrabes trabajan con momentos de los dos signos"));

        if (muInf > 0)
        {
            r.Agregar(Revision.Minimo("Sección controlada por tensión (tensión abajo)", Ntc + "6.3.3.3.1", abajo.Et, a.Ety + 0.003, ""));
        }

        if (muSup > 0)
        {
            r.Agregar(Revision.Minimo("Sección controlada por tensión (tensión arriba)", Ntc + "6.3.3.3.1", arriba.Et, a.Ety + 0.003, ""));
        }

        // Cortante con estribos.
        var d = Math.Min(dInf, dSup);
        var vuMax = fuerzas.Select(f => f.Vu).DefaultIfEmpty(0).Max();
        var vc = CortanteUnaDireccion.ConRefuerzoMinimo(c, b, d, Math.Min(asInf, asSup) / (b * d));
        var av = armado.Ramas * armado.Estribo.AreaCm2;
        var vs = CortanteUnaDireccion.Vs(av, a.Fy, d, armado.Separacion);
        var vr = (FactoresDeResistencia.Cortante * vc.Vc) + (FactoresDeResistencia.Cortante * vs);
        r.Agregar(Revision.Resistencia("Fuerza cortante", Ntc + "5.5.1.1, 5.5.3.1.1 y 5.5.3.6.1", vuMax, vr, "kg",
            $"VcR = {vc.VcR:0} kg ({vc.Ecuacion}) y VsR = {FactoresDeResistencia.Cortante * vs:0} kg con E{armado.Estribo.Nombre} de {armado.Ramas} ramas @ {armado.Separacion:0.#} cm"));
        r.Agregar(CortanteUnaDireccion.LimiteDeLaSeccion(vuMax, vc.Vc, c, b, d));

        var avMin = Math.Max(0.2 * Math.Sqrt(c.Fc), 3.5) * b * armado.Separacion / a.Fy;
        r.Agregar(Revision.Minimo("Área mínima de estribos", Ntc + "tabla 6.3.5.4.4", av, avMin, "cm²", "el mayor de 0.2√f'c·bw·s/fyt y 3.5·bw·s/fyt"));

        var vsRequerido = Math.Max(0, (vuMax / FactoresDeResistencia.Cortante) - vc.Vc);
        var limiteVs = 1.1 * Math.Sqrt(c.Fc) * b * d;
        var sCortante = vsRequerido <= limiteVs ? Math.Min(d / 2, 60) : Math.Min(d / 4, 30);
        r.Agregar(Revision.Maximo("Separación de estribos por cortante", Ntc + "tabla 6.3.7.6.2.2", armado.Separacion, sCortante, "cm",
            vsRequerido <= limiteVs ? "el menor de d/2 y 600 mm" : "Vs > 1.1√f'c·bw·d: el menor de d/4 y 300 mm"));
        r.Agregar(Revision.Maximo("Separación de estribos cerrados de contratrabes", Ntc + "9.5.1.2", armado.Separacion, Math.Min(menor / 2, 30), "cm",
            "la mitad de la menor dimensión de la sección y 300 mm"));

        if (t.ParteDelSistemaSismico)
        {
            r.Avisos.Add("La contratrabe forma parte del sistema que resiste el sismo: cumpla además los requisitos de vigas del Q del análisis (9.5.1.3, capítulos 7 u 8).");
        }

        return r;
    }
}
