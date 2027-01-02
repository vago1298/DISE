using System.Globalization;

namespace CadLink.Diseno;

/// <summary>Cómo se compara el valor con su límite.</summary>
public enum TipoDeLimite
{
    /// <summary>El valor no debe pasar del límite: Mu ≤ MR, s ≤ smáx, ρ ≤ ρmáx.</summary>
    Maximo,

    /// <summary>El valor no debe quedar por debajo del límite: As ≥ As,mín, Ld ≥ Ld,req.</summary>
    Minimo
}

/// <summary>
/// Una revisión de la norma: qué se revisa, con qué inciso, el valor y su límite, y si cumple. Es
/// el renglón de la tabla resumen de la memoria de cálculo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué un solo tipo para todas las revisiones.</b> Una resistencia (Mu ≤ MR), un mínimo
/// (As ≥ As,mín) y un límite geométrico (s ≤ d/2) se escriben igual en una memoria: concepto,
/// inciso, lo que hay, lo que pide la norma y si cumple. Con un solo tipo, la memoria, el informe de
/// fallas y la vista de CadLink se arman igual para vigas, columnas, muros y zapatas.
/// </para>
/// <para>
/// En una revisión de resistencia, <see cref="Valor"/> es la demanda (Mu, Vu) y <see cref="Limite"/>
/// la resistencia de diseño (MR, VR), con <see cref="TipoDeLimite.Maximo"/>.
/// </para>
/// </remarks>
/// <param name="Concepto">Qué se revisa, en palabras: «Momento resistente en el apoyo izquierdo».</param>
/// <param name="Clausula">El inciso de la norma: «NTC-Concreto 5.2.2.1.1».</param>
/// <param name="Unidad">La unidad de <paramref name="Valor"/> y <paramref name="Limite"/>, como se escribe: «kg-cm», «cm²».</param>
/// <param name="Nota">Lo que hay que decir además: de dónde sale el límite o qué hacer si no cumple.</param>
public sealed record Revision(
    string Concepto, string Clausula, double Valor, double Limite, TipoDeLimite Tipo, string Unidad, string Nota = "")
{
    /// <summary>Lo que se tolera por el redondeo de las cuentas: una parte en un millón.</summary>
    private const double Holgura = 1e-6;

    public bool Cumple => Tipo == TipoDeLimite.Maximo
        ? Valor <= Limite + (Holgura * Math.Max(1.0, Math.Abs(Limite)))
        : Valor >= Limite - (Holgura * Math.Max(1.0, Math.Abs(Limite)));

    /// <summary>
    /// Qué tan cerca está del límite: 1 es justo, más de 1 no cumple. En una resistencia es
    /// demanda/capacidad; en un mínimo, lo pedido/lo que hay.
    /// </summary>
    public double Indice => Tipo == TipoDeLimite.Maximo
        ? Cociente(Valor, Limite)
        : Cociente(Limite, Valor);

    private static double Cociente(double a, double b) =>
        Math.Abs(b) > 1e-12 ? a / b : (Math.Abs(a) > 1e-12 ? double.PositiveInfinity : 0.0);

    /// <summary>Una revisión de resistencia: la demanda no debe pasar de la resistencia de diseño.</summary>
    public static Revision Resistencia(string concepto, string clausula, double demanda, double resistencia, string unidad, string nota = "") =>
        new(concepto, clausula, demanda, resistencia, TipoDeLimite.Maximo, unidad, nota);

    /// <summary>Un mínimo: lo proporcionado no debe quedar por debajo de lo que pide la norma.</summary>
    public static Revision Minimo(string concepto, string clausula, double proporcionado, double minimo, string unidad, string nota = "") =>
        new(concepto, clausula, proporcionado, minimo, TipoDeLimite.Minimo, unidad, nota);

    /// <summary>Un máximo: lo proporcionado no debe pasar del límite de la norma.</summary>
    public static Revision Maximo(string concepto, string clausula, double proporcionado, double maximo, string unidad, string nota = "") =>
        new(concepto, clausula, proporcionado, maximo, TipoDeLimite.Maximo, unidad, nota);

    public override string ToString()
    {
        var signo = Tipo == TipoDeLimite.Maximo ? "≤" : "≥";
        var estado = Cumple ? "cumple" : "NO CUMPLE";
        return string.Create(CultureInfo.InvariantCulture,
            $"{Concepto} ({Clausula}): {Valor:0.###} {signo} {Limite:0.###} {Unidad} → {estado}");
    }
}

/// <summary>
/// Lo que sale de diseñar o revisar un elemento: sus revisiones y lo que hay que avisar.
/// </summary>
/// <remarks>
/// Los resultados de cada elemento (viga, columna, muro, zapata) heredan de aquí, así cualquier
/// pantalla o memoria puede listar sus revisiones sin conocer el elemento.
/// </remarks>
public class ResultadoDeRevision
{
    public List<Revision> Revisiones { get; } = new();

    /// <summary>Lo que no es una revisión pero el usuario debe leer: supuestos, datos que faltan.</summary>
    public List<string> Avisos { get; } = new();

    public bool Cumple => Revisiones.All(r => r.Cumple);

    public IEnumerable<Revision> Fallas => Revisiones.Where(r => !r.Cumple);

    /// <summary>La revisión que más cerca está de su límite (o la que más lo pasa).</summary>
    public Revision? Gobierna => Revisiones.Count == 0 ? null : Revisiones.MaxBy(r => r.Indice);

    public Revision Agregar(Revision r)
    {
        Revisiones.Add(r);
        return r;
    }
}
