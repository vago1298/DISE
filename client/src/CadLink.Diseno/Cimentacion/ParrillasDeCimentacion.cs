using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  PARRILLAS DE ZAPATAS: ELECCIÓN DE VARILLA Y SEPARACIÓN, Y ANCLAJE DESDE LA SECCIÓN CRÍTICA
//
//  Una parrilla es una varilla a una separación uniforme en todo el ancho (9.4.7.7). Para elegirla
//  se recorren los diámetros permitidos y, en cada uno, la mayor separación (en pasos de 2.5 cm,
//  entre 10 cm y la máxima de la norma) que da el acero requerido; gana la de menos acero. Es el
//  criterio del programa original (armado.py: parrilla), con los límites de la NTC:
//
//    - acero mínimo 0.0018·b·h (6.7.6.1.1, al que remite 9.4.7.2; 6.6.6.1.1 en zapatas corridas);
//    - separación máxima: en zapatas que trabajan en dos direcciones, el menor de 2h y 45 cm en
//      las secciones críticas (6.7.7.2.2); en las de una dirección, el menor de 3h y 45 cm
//      (6.6.7.1.2). El original usaba 3h y 40 cm de la E.060;
//    - separación libre mínima de 14.2.1 (capa común), que con 10 cm se cumple siempre hasta el #8.
//
//  El número de varillas en un ancho W es n = ⌈(W − 2r)/s⌉ + 1, así la separación real nunca pasa
//  de s, y el acero colocado es n·ab (no ab·W/s).
//
//  ANCLAJE (9.2.5.4, 14.4). La sección crítica para el desarrollo es la de flexión (la cara de la
//  columna). Si en el volado, menos el recubrimiento, cabe la Ld recta de 14.4.2, la varilla va
//  recta; si no, con doblez estándar y Ldh de 14.4.3; si tampoco cabe, no cumple.
//
//  Adaptado de motor/cimentacion/armado.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>
/// Una parrilla en una dirección: la varilla y su separación. Si se da una separación distinta en la
/// franja central (9.4.7.8), esa rige en el ancho de la franja y la general en el resto.
/// </summary>
/// <param name="Varilla">La varilla.</param>
/// <param name="Separacion">Separación entre centros, cm.</param>
public sealed record ParrillaDeZapata(VarillaCorrugada Varilla, double Separacion)
{
    /// <summary>Separación en la franja central de una zapata rectangular, cm; null si es uniforme.</summary>
    public double? SeparacionCentral { get; init; }

    /// <summary>Cómo se escribe en el plano: «#5 @ 15».</summary>
    public string Texto => SeparacionCentral is double sc
        ? $"{Varilla.Nombre} @ {sc:0.#} (franja central) y @ {Separacion:0.#} cm"
        : $"{Varilla.Nombre} @ {Separacion:0.#} cm";

    public override string ToString() => Texto;
}

/// <summary>Las cuentas de parrillas de zapatas y su anclaje.</summary>
public static class ParrillasDeCimentacion
{
    /// <summary>Paso de las separaciones que se proponen, cm.</summary>
    public const double PasoDeSeparacion = 2.5;

    /// <summary>La menor separación que se propone, cm: por colado y vibrado.</summary>
    public const double SeparacionMinima = 10.0;

    /// <summary>Las varillas que se proponen en parrillas de cimentación.</summary>
    public static IReadOnlyList<VarillaCorrugada> VarillasUsuales { get; } = new[]
    {
        CatalogoVarillas.Numero(4), CatalogoVarillas.Numero(5), CatalogoVarillas.Numero(6), CatalogoVarillas.Numero(8)
    };

    /// <summary>Cuántas varillas a una separación s caben en el ancho W con recubrimiento lateral r: ⌈(W − 2r)/s⌉ + 1.</summary>
    public static int NumeroDeVarillas(double ancho, double separacion, double recubrimiento)
    {
        var libre = Math.Max(0, ancho - (2 * recubrimiento));
        return (int)Math.Ceiling((libre / separacion) - 1e-9) + 1;
    }

    /// <summary>El acero colocado en el ancho, cm².</summary>
    public static double AceroColocado(ParrillaDeZapata p, double ancho, double recubrimiento) =>
        NumeroDeVarillas(ancho, p.Separacion, recubrimiento) * p.Varilla.AreaCm2;

    /// <summary>
    /// El acero colocado dentro de una franja [a, b] de la dimensión que reparte la parrilla, con
    /// la separación central si la hay en [centro − anchoCentral/2, centro + anchoCentral/2], cm².
    /// </summary>
    /// <param name="ancho">La dimensión total que reparte la parrilla, cm (las varillas van de −ancho/2 + r a ancho/2 − r).</param>
    public static double AceroEnFranja(ParrillaDeZapata p, double ancho, double recubrimiento, double a, double b, double centro, double anchoCentral)
    {
        return Posiciones(p, ancho, recubrimiento, centro, anchoCentral).Count(x => x >= a - 1e-6 && x <= b + 1e-6) * p.Varilla.AreaCm2;
    }

    /// <summary>Las posiciones de las varillas en la dimensión que reparten (origen al centro), cm.</summary>
    public static List<double> Posiciones(ParrillaDeZapata p, double ancho, double recubrimiento, double centro, double anchoCentral)
    {
        var x0 = (-ancho / 2) + recubrimiento;
        var x1 = (ancho / 2) - recubrimiento;
        var salida = new List<double>();

        if (p.SeparacionCentral is not double sc || anchoCentral <= 0)
        {
            var n = NumeroDeVarillas(ancho, p.Separacion, recubrimiento);
            var s = n > 1 ? (x1 - x0) / (n - 1) : 0;

            for (var i = 0; i < n; i++)
            {
                salida.Add(x0 + (i * s));
            }

            return salida;
        }

        // Franja central centrada en el elemento y recorrida para que quede dentro de la zapata.
        var c0 = Math.Max(x0, centro - (anchoCentral / 2));
        var c1 = Math.Min(x1, c0 + anchoCentral);
        c0 = Math.Max(x0, c1 - anchoCentral);
        var nc = (int)Math.Ceiling(((c1 - c0) / sc) - 1e-9) + 1;

        for (var i = 0; i < nc; i++)
        {
            salida.Add(c0 + (i * (c1 - c0) / Math.Max(nc - 1, 1)));
        }

        void Tramo(double desde, double hasta)
        {
            var largo = hasta - desde;

            if (largo <= 1e-6)
            {
                return;
            }

            var k = (int)Math.Ceiling((largo / p.Separacion) - 1e-9);

            for (var i = 1; i <= k; i++)
            {
                salida.Add(desde + (i * largo / k));
            }
        }

        Tramo(c1, x1);
        var izquierda = new List<double>();
        var largoIzq = c0 - x0;

        if (largoIzq > 1e-6)
        {
            var k = (int)Math.Ceiling((largoIzq / p.Separacion) - 1e-9);

            for (var i = 1; i <= k; i++)
            {
                izquierda.Add(c0 - (i * largoIzq / k));
            }
        }

        salida.AddRange(izquierda);
        salida.Sort();
        return salida;
    }

    /// <summary>
    /// La parrilla de menos acero que da <paramref name="requerido"/> en el ancho, con s entre 10 cm
    /// y <paramref name="separacionMaxima"/> en pasos de 2.5 cm; null si ninguna varilla alcanza.
    /// </summary>
    /// <param name="requeridoPorVarilla">El acero requerido según la varilla (cambia d), cm²; null si con esa varilla la sección no alcanza.</param>
    /// <param name="ademas">Otra condición que debe cumplir la parrilla (la franja central de 9.4.7.8, por ejemplo); null: ninguna.</param>
    public static ParrillaDeZapata? Elegir(
        Func<VarillaCorrugada, double?> requeridoPorVarilla, double ancho, double recubrimiento, double separacionMaxima,
        IReadOnlyList<VarillaCorrugada>? varillas = null, Func<ParrillaDeZapata, bool>? ademas = null)
    {
        ParrillaDeZapata? mejor = null;
        var mejorArea = double.PositiveInfinity;
        var sMax = Math.Floor((separacionMaxima / PasoDeSeparacion) + 1e-9) * PasoDeSeparacion;

        foreach (var v in varillas ?? VarillasUsuales)
        {
            var req = requeridoPorVarilla(v);

            if (req is null)
            {
                continue;
            }

            for (var s = sMax; s >= SeparacionMinima - 1e-9; s -= PasoDeSeparacion)
            {
                var p = new ParrillaDeZapata(v, s);
                var colocado = AceroColocado(p, ancho, recubrimiento);

                if (colocado + 1e-9 < req.Value || (ademas is not null && !ademas(p)))
                {
                    continue;
                }

                if (colocado < mejorArea - 1e-9)
                {
                    mejor = p;
                    mejorArea = colocado;
                }

                break;
            }
        }

        return mejor;
    }

    /// <summary>
    /// Revisa el anclaje de una varilla de la parrilla desde la sección crítica: recta si cabe Ld
    /// (14.4.2), con doblez estándar si cabe Ldh (14.4.3). Devuelve la revisión y si lleva gancho.
    /// </summary>
    /// <param name="disponible">Del paño de la sección crítica al extremo de la varilla (volado menos recubrimiento), cm.</param>
    /// <param name="superior">Lleva más de 30 cm de concreto fresco debajo (ψp = 1.3).</param>
    public static (Revision Revision, bool ConGancho) Anclaje(
        string direccion, VarillaCorrugada v, MaterialConcreto c, MaterialAcero a, double disponible, bool superior, double recubrimiento)
    {
        var cond = new CondicionDeAnclaje(SeparacionYRecubrimientoAmplios: recubrimiento >= v.DiametroCm, BarraSuperior: superior);
        var ld = Desarrollo.Tension(v, c, a, cond);

        if (disponible >= ld - 1e-9)
        {
            return (Revision.Minimo($"Longitud para desarrollar la varilla recta, {direccion}", "NTC-Concreto 2023, 9.2.5.4 y 14.4.2",
                disponible, ld, "cm", $"Ld de {v.Nombre} = {ld:0.0} cm desde la cara (sección crítica de flexión)"), false);
        }

        var ldh = Desarrollo.Gancho(v, c, a, recubrimientoAmplio: recubrimiento >= 6.5);
        return (Revision.Minimo($"Longitud para desarrollar la varilla con doblez estándar, {direccion}", "NTC-Concreto 2023, 9.2.5.4 y 14.4.3",
            disponible, ldh, "cm",
            $"no cabe la Ld recta ({ld:0.0} cm): lleva doblez estándar, Ldh = {ldh:0.0} cm{(recubrimiento >= 6.5 ? " con ψr = 0.7" : "")}"), true);
    }
}
