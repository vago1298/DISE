using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  VIGAS DE ACOPLAMIENTO DE DUCTILIDAD ALTA (NTC-Concreto 2023, 8.7.8, 8.7.5.5, 8.7.10, 3.8.2.8.4)
//
//  Según su relación claro libre/peralte:
//    - Ln/h ≥ 4: es una viga de ductilidad alta (8.3) con los elementos de borde como columnas
//      (8.7.8.1); se diseña con el módulo de vigas.
//    - Ln/h < 2 y Vu ≥ 1.1√f'c·Acm: lleva dos grupos de barras diagonales que se cruzan (8.7.8.2).
//    - Las demás: diagonales, o refuerzo de viga (8.3.3 a 8.3.5) con la separación de la tabla
//      8.7.8.4.c (8.7.8.3).
//  Con diagonales (8.7.8.4): VR = 2FR·Avd·fy·sen α (ec. 8.7.8.4.a) con FR = 0.85 (3.8.2.8.4) y no
//  más de FR·2.65√f'c·Acm (8.7.5.5); cada grupo con al menos cuatro barras en dos lechos (b); y el
//  confinamiento de cada grupo (c) o de toda la sección (d), con Ash de la tabla y la separación
//  de la tabla 8.7.8.4.c. Las diagonales se desarrollan con 1.25 veces su Ld (8.7.3.2.5.b).
//
//  Sobre el texto: la ec. 8.7.8.4.a escribe el tope como «≤ 2.65√f'c·Acm» sin FR, mientras 8.7.5.5
//  dice «VR no excederá FR 2.65√f'c Acm» para las mismas vigas; se usa el de 8.7.5.5 (con FR), que
//  es la forma del ACI 318-19 18.10.7.4 (Vn ≤ 10√f'c·Acw) y la más segura.
//
//  Escrito desde cero con la NTC-Concreto 2023 (el programa original no diseña vigas de
//  acoplamiento).
// ============================================================================

/// <summary>Cómo se arma una viga de acoplamiento.</summary>
public enum RefuerzoDeAcoplamiento
{
    /// <summary>Como viga de ductilidad alta (8.3), con estribos.</summary>
    Convencional,

    /// <summary>Dos grupos de diagonales, cada uno confinado por sus estribos (8.7.8.4.c).</summary>
    DiagonalConfinadoPorGrupo,

    /// <summary>Dos grupos de diagonales con toda la sección confinada (8.7.8.4.d).</summary>
    DiagonalConfinadoEnToda
}

/// <summary>Una viga de acoplamiento entre dos muros de ductilidad alta.</summary>
public sealed record VigaDeAcoplamiento
{
    /// <summary>Cómo se llama.</summary>
    public string Nombre { get; init; } = string.Empty;

    /// <summary>Ln: el claro libre entre las caras de los muros, cm.</summary>
    public double ClaroLibre { get; init; }

    /// <summary>h: el peralte, cm.</summary>
    public double Peralte { get; init; }

    /// <summary>bw: el ancho, cm.</summary>
    public double Ancho { get; init; }

    /// <summary>El concreto.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero.</summary>
    public required MaterialAcero Acero { get; init; }

    /// <summary>La fuerza cortante de diseño, kg (sin amplificar: comentario de 8.7.4.3).</summary>
    public double Vu { get; init; }

    /// <summary>El armado.</summary>
    public RefuerzoDeAcoplamiento Refuerzo { get; init; } = RefuerzoDeAcoplamiento.DiagonalConfinadoEnToda;

    /// <summary>La varilla de las diagonales.</summary>
    public VarillaCorrugada? VarillaDiagonal { get; init; }

    /// <summary>Barras de cada grupo diagonal.</summary>
    public int BarrasPorGrupo { get; init; }

    /// <summary>Lechos de cada grupo diagonal.</summary>
    public int LechosPorGrupo { get; init; } = 2;

    /// <summary>
    /// De la cara superior (o inferior) de la viga al centroide de cada grupo diagonal en la cara del
    /// muro, cm: con él se calcula α = atan((h − 2y)/Ln).
    /// </summary>
    public double CentroideDelGrupo { get; init; }

    /// <summary>La varilla de los estribos (y grapas).</summary>
    public VarillaCorrugada Estribo { get; init; } = CatalogoVarillas.Numero(3);

    /// <summary>La separación del refuerzo transversal, cm.</summary>
    public double Separacion { get; init; }

    /// <summary>Ramas paralelas al ancho bw en cada separación (de cada grupo en c, de toda la sección en d).</summary>
    public int RamasParalelasAlAncho { get; init; } = 2;

    /// <summary>Ramas paralelas al peralte (o perpendiculares al ancho en el grupo).</summary>
    public int RamasParalelasAlPeralte { get; init; } = 2;

    /// <summary>En c): las dimensiones exteriores de los estribos de cada grupo, paralela a bw y la otra, cm.</summary>
    public double AnchoDelGrupo { get; init; }

    /// <summary>En c): la dimensión exterior del estribo del grupo perpendicular a bw, cm.</summary>
    public double AltoDelGrupo { get; init; }

    /// <summary>
    /// En c): la mayor separación, perpendicular a las diagonales, entre grapas o ramas de estribos, cm
    /// (no más de 35). En d): la mayor separación vertical y horizontal entre ellas en la sección (no más de 20).
    /// </summary>
    public double SeparacionEntreRamas { get; init; }

    /// <summary>En c): el área del refuerzo perimetral adicional en cada dirección por separación, cm².</summary>
    public double AreaPerimetral { get; init; }

    /// <summary>En c): la separación del refuerzo perimetral, cm.</summary>
    public double SeparacionPerimetral { get; init; }

    /// <summary>Recubrimiento libre, cm (4.13 a 4.15).</summary>
    public double Recubrimiento { get; init; } = 4.0;

    /// <summary>Ln/h.</summary>
    public double Relacion => ClaroLibre / Peralte;

    /// <summary>Acm = bw·h, cm².</summary>
    public double Acm => Ancho * Peralte;

    /// <summary>α, el ángulo de las diagonales con el eje de la viga, rad.</summary>
    public double Alfa => Math.Atan2(Math.Max(0, Peralte - (2 * CentroideDelGrupo)), ClaroLibre);
}

/// <summary>Lo que resulta de revisar una viga de acoplamiento.</summary>
public sealed class ResultadoDeVigaDeAcoplamiento : ResultadoDeRevision
{
    /// <summary>La viga revisada.</summary>
    public required VigaDeAcoplamiento Viga { get; init; }

    /// <summary>Qué inciso la rige: «8.7.8.1», «8.7.8.2» u «8.7.8.3».</summary>
    public string Clasificacion { get; internal set; } = string.Empty;

    /// <summary>¿Debe llevar diagonales (8.7.8.2)?</summary>
    public bool DiagonalesRequeridas { get; internal set; }

    /// <summary>VR con las diagonales y su tope, kg (0 si no lleva diagonales).</summary>
    public double VR { get; internal set; }

    /// <summary>La longitud de desarrollo de las diagonales, 1.25Ld (8.7.3.2.5.b), cm.</summary>
    public double DesarrolloDeDiagonales { get; internal set; }
}

/// <summary>La revisión de vigas de acoplamiento.</summary>
public static class VigasDeAcoplamiento
{
    /// <summary>Revisa la viga.</summary>
    public static ResultadoDeVigaDeAcoplamiento Revisar(VigaDeAcoplamiento v)
    {
        if (v.ClaroLibre <= 0 || v.Peralte <= 0 || v.Ancho <= 0)
        {
            throw new ArgumentException("La viga de acoplamiento necesita claro, peralte y ancho.", nameof(v));
        }

        var r = new ResultadoDeVigaDeAcoplamiento { Viga = v };
        var c = v.Concreto;
        var raiz = Math.Sqrt(c.Fc);
        var tope = FactoresDeResistencia.NudosYAcoplamientoDuctilidadAlta * ReglasDeMuros.CoeficienteDelSegmento * raiz * v.Acm;
        var diagonal = v.Refuerzo != RefuerzoDeAcoplamiento.Convencional;

        if (v.Relacion >= 4.0)
        {
            r.Clasificacion = "8.7.8.1";
            r.Avisos.Add("Ln/h ≥ 4: se diseña como viga de ductilidad alta (8.3), tomando el elemento de borde como columna (8.7.8.1).");
        }
        else if (v.Relacion < 2.0 && v.Vu >= 1.1 * raiz * v.Acm)
        {
            r.Clasificacion = "8.7.8.2";
            r.DiagonalesRequeridas = true;
            r.Agregar(RevisionDeMurosDeConcreto.Condicion("Diagonales que se cruzan", "8.7.8.2", diagonal,
                string.Create(CultureInfo.InvariantCulture, $"Ln/h = {v.Relacion:0.##} < 2 y Vu ≥ 1.1√f'c·Acm = {1.1 * raiz * v.Acm:0} kg")));
        }
        else
        {
            r.Clasificacion = "8.7.8.3";
        }

        if (!diagonal)
        {
            if (r.Clasificacion == "8.7.8.3" && v.Separacion > 0)
            {
                r.Agregar(Revision.Maximo("Separación del refuerzo transversal", ReglasDeMuros.Inciso("8.7.8.3 y tabla 8.7.8.4.c"), v.Separacion,
                    SeparacionDeLaTabla(v.Acero, v.VarillaDiagonal?.DiametroCm ?? v.Estribo.DiametroCm), "cm",
                    "con refuerzo de viga (8.3.3 a 8.3.5) la separación es la de la tabla 8.7.8.4.c; db de la barra longitudinal más delgada"));
            }

            r.Agregar(Revision.Resistencia("Tope de la sección por cortante", ReglasDeMuros.Inciso("8.7.5.5"), v.Vu,
                FactoresDeResistencia.Cortante * ReglasDeMuros.CoeficienteDelSegmento * raiz * v.Acm, "kg", "FR·2.65√f'c·Acm"));
            return r;
        }

        var barra = v.VarillaDiagonal ?? throw new ArgumentException("Falta la varilla de las diagonales.", nameof(v));
        var avd = v.BarrasPorGrupo * barra.AreaCm2;
        var fy = Math.Min(v.Acero.Fy, ReglasDeMuros.FyMaximoDeFlexion);
        var vr = Math.Min(2 * FactoresDeResistencia.NudosYAcoplamientoDuctilidadAlta * avd * fy * Math.Sin(v.Alfa), tope);
        r.VR = vr;
        r.Agregar(Revision.Resistencia("Cortante con diagonales", ReglasDeMuros.Inciso("ec. 8.7.8.4.a, 8.7.5.5 y 3.8.2.8.4"), v.Vu, vr, "kg",
            string.Create(CultureInfo.InvariantCulture,
                $"VR = 2FR·Avd·fy·sen α con FR = 0.85, Avd = {avd:0.##} cm², α = {v.Alfa * 180 / Math.PI:0.##}°; no más de FR·2.65√f'c·Acm = {tope:0} kg")));
        r.Agregar(Revision.Minimo("Barras de cada grupo diagonal", ReglasDeMuros.Inciso("8.7.8.4.b"), v.BarrasPorGrupo, 4, ""));
        r.Agregar(Revision.Minimo("Lechos de cada grupo diagonal", ReglasDeMuros.Inciso("8.7.8.4.b"), v.LechosPorGrupo, 2, ""));
        r.DesarrolloDeDiagonales = 1.25 * Desarrollo.Tension(barra, c, v.Acero);
        r.Avisos.Add(string.Create(CultureInfo.InvariantCulture,
            $"Las diagonales se anclan 1.25Ld = {r.DesarrolloDeDiagonales:0} cm dentro de los muros (8.7.3.2.5.b)."));

        var fyt = ReglasDeColumnas.FytDeConfinamiento(v.Acero);
        var s = v.Separacion;
        var tabla = SeparacionDeLaTabla(v.Acero, barra.DiametroCm);
        var ae = v.Estribo.AreaCm2;
        r.Agregar(Revision.Minimo("Varilla del refuerzo transversal", ReglasDeMuros.Inciso("8.4.5.2.a"), v.Estribo.Octavos, 3, "octavos de pulgada"));

        if (v.Refuerzo == RefuerzoDeAcoplamiento.DiagonalConfinadoPorGrupo)
        {
            var bc1 = v.AnchoDelGrupo;
            var bc2 = v.AltoDelGrupo;
            r.Agregar(Revision.Minimo("Estribo del grupo diagonal paralelo a bw", ReglasDeMuros.Inciso("8.7.8.4.c"), bc1, v.Ancho / 2, "cm", "al menos bw/2"));
            r.Agregar(Revision.Minimo("Estribo del grupo diagonal en el otro lado", ReglasDeMuros.Inciso("8.7.8.4.c"), bc2, v.Ancho / 5, "cm", "al menos bw/5"));
            var ag = (bc1 + (2 * v.Recubrimiento)) * (bc2 + (2 * v.Recubrimiento));
            var ach = bc1 * bc2;
            Ash(r, ag, ach, c.Fc, fyt, s, ae, v.RamasParalelasAlPeralte, bc1, v.RamasParalelasAlAncho, bc2);
            r.Agregar(Revision.Maximo("Separación del refuerzo transversal de las diagonales", ReglasDeMuros.Inciso("8.7.8.4.c, 8.4.5.3 y tabla 8.7.8.4.c"),
                s, Math.Min(tabla, Math.Min(bc1, bc2) / 4), "cm", "la tabla 8.7.8.4.c y la cuarta parte de la menor dimensión del grupo"));
            r.Agregar(Revision.Maximo("Separación entre ramas perpendicular a las diagonales", ReglasDeMuros.Inciso("8.7.8.4.c"), v.SeparacionEntreRamas, 35.0, "cm"));
            r.Agregar(Revision.Minimo("Refuerzo perimetral en cada dirección", ReglasDeMuros.Inciso("8.7.8.4.c"), v.AreaPerimetral, 0.002 * v.Ancho * v.SeparacionPerimetral, "cm²",
                "al menos 0.002·bw·s"));
            r.Agregar(Revision.Maximo("Separación del refuerzo perimetral", ReglasDeMuros.Inciso("8.7.8.4.c"), v.SeparacionPerimetral, 30.0, "cm"));
        }
        else
        {
            var bcAncho = v.Ancho - (2 * v.Recubrimiento);
            var bcPeralte = v.Peralte - (2 * v.Recubrimiento);
            Ash(r, v.Acm, bcAncho * bcPeralte, c.Fc, fyt, s, ae, v.RamasParalelasAlPeralte, bcAncho, v.RamasParalelasAlAncho, bcPeralte);
            r.Agregar(Revision.Maximo("Separación longitudinal del refuerzo transversal", ReglasDeMuros.Inciso("8.7.8.4.d y tabla 8.7.8.4.c"), s, tabla, "cm"));
            r.Agregar(Revision.Maximo("Separación de grapas y ramas en la sección", ReglasDeMuros.Inciso("8.7.8.4.d"), v.SeparacionEntreRamas, 20.0, "cm"));
            r.Avisos.Add("8.7.8.4.d: cada grapa y cada rama de estribo abraza una barra longitudinal del mismo diámetro o mayor.");
        }

        return r;
    }

    /// <summary>
    /// Los requisitos de los muros acoplados (8.7.10.3.a y b): Ln/h ≥ 2 en todos los pisos y
    /// Ln/h ≤ 5 en al menos el 90 % de los niveles.
    /// </summary>
    public static ResultadoDeRevision MurosAcoplados(IReadOnlyList<VigaDeAcoplamiento> vigas)
    {
        var r = new ResultadoDeRevision();

        if (vigas.Count == 0)
        {
            return r;
        }

        var menor = vigas.MinBy(v => v.Relacion)!;
        r.Agregar(Revision.Minimo("Ln/h de las vigas de acoplamiento", ReglasDeMuros.Inciso("8.7.10.3.a"), menor.Relacion, 2.0, "", $"la menor: «{menor.Nombre}»"));
        var cortas = vigas.Count(v => v.Relacion <= 5.0 + 1e-9) / (double)vigas.Count;
        r.Agregar(Revision.Minimo("Fracción de niveles con Ln/h ≤ 5", ReglasDeMuros.Inciso("8.7.10.3.b"), cortas, 0.90, ""));
        r.Avisos.Add("8.7.10.2: cada muro acoplado cumple Hmsc/Lm ≥ 2 y 8.7; 8.7.10.3.c: 8.7.3.2.5 en los dos extremos de las vigas.");
        return r;
    }

    /// <summary>La tabla 8.7.8.4.c, cm: el menor de 6db (Grado 42), 5db (56) o 4db (70) y 15 cm.</summary>
    public static double SeparacionDeLaTabla(MaterialAcero a, double db)
    {
        var veces = a.Grado >= 70 ? 4.0 : a.Grado >= 56 ? 5.0 : 6.0;
        return Math.Min(veces * db, 15.0);
    }

    /// <summary>Ash ≥ el mayor de 0.09s·bc·f'c/fyt y 0.3s·bc(Ag/Ach − 1)f'c/fyt en las dos direcciones (8.7.8.4.c y d).</summary>
    private static void Ash(ResultadoDeVigaDeAcoplamiento r, double ag, double ach, double fc, double fyt, double s, double ae,
        int ramasA, double bcA, int ramasB, double bcB)
    {
        var k = Math.Max(0.09 * fc / fyt, 0.3 * ((ag / ach) - 1) * fc / fyt);
        r.Agregar(Revision.Minimo("Ash en la primera dirección", ReglasDeMuros.Inciso("8.7.8.4.c y d"), ramasA * ae, k * s * bcA, "cm²",
            string.Create(CultureInfo.InvariantCulture, $"el mayor de 0.09f'c/fyt y 0.3(Ag/Ach − 1)f'c/fyt = {k:0.######}, bc = {bcA:0.#} cm")));
        r.Agregar(Revision.Minimo("Ash en la segunda dirección", ReglasDeMuros.Inciso("8.7.8.4.c y d"), ramasB * ae, k * s * bcB, "cm²",
            string.Create(CultureInfo.InvariantCulture, $"bc = {bcB:0.#} cm")));
    }
}
