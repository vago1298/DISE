namespace CadLink.Diseno.Concreto.Vigas;

// ============================================================================
//  REVISIÓN DE UN TRAMO DE VIGA (NTC-Concreto 2023, 6.3.2, 6.3.3.1, 6.3.7.3.10, 6.3.7.7, 6.3.8,
//  7.3.2, 7.3.3.1, 7.3.4.1, 8.3.2 y 8.3.3)
//
//  Lo que no se ve en una sección sola: la geometría del tramo según su ductilidad, las barras
//  corridas y los requisitos de marcos dúctiles que comparan RESISTENCIAS entre secciones:
//
//    - en el paño de cada unión viga–columna, MR positivo ≥ 1/2 del MR negativo de ese paño
//      (8.3.3.2 en alta; 7.3.4.1.2 en media, que contiene al 1/3 de 7.3.3.1);
//    - en cualquier sección, MR positivo y negativo ≥ 1/4 del mayor MR de los paños de las dos
//      uniones (8.3.3.2, 7.3.4.1.2; contiene al 1/5 de 7.3.3.1). La sección que manda es la que
//      solo tiene las corridas: se revisa aparte;
//    - al menos dos barras corridas del #4 en cada lecho (8.3.3.1, 7.3.4.1.1; 6.3.5.1.1 en baja).
//
//  Todo con las resistencias del acero colocado. El programa original comparaba los mínimos
//  sísmicos con la DEMANDA (Mu) en lugar de la resistencia (problema 3 de la revisión técnica):
//  con Mu⁻ = 20 y MR⁻ = 26 t-m pedía 10 t-m de M⁺ en el paño en vez de 13. Aquí no.
//
//  7.3.3.1 y 7.3.4.1.2 piden cosas distintas en el mismo inciso 7.3 (1/3 y 1/5 contra 1/2 y 1/4):
//  como las dos aplican, gobierna la más exigente, 7.3.4.1.2, y cumplirla cumple la otra.
//
//  Adaptado de motor/core/tramo_continuo.py (factores_capacidad_sismica) y de las verificaciones
//  de motor/core/detallador_continuo.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Una sección de un tramo con su armado y sus momentos de diseño.</summary>
/// <param name="Nombre">«Paño izquierdo», «centro del claro»…</param>
/// <param name="Armado">El acero longitudinal que cruza esa sección.</param>
/// <param name="MuPositivo">Momento de diseño positivo, kg-cm.</param>
/// <param name="MuNegativo">Momento de diseño negativo, en magnitud, kg-cm.</param>
public sealed record SeccionDeTramo(string Nombre, ArmadoDeSeccion Armado, double MuPositivo = 0, double MuNegativo = 0);

/// <summary>Un tramo de viga para revisar: sus tres secciones críticas, sus corridas y su geometría.</summary>
/// <param name="Viga">La sección, sus materiales y su ductilidad.</param>
/// <param name="ClaroLibre">Ln, de paño a paño, cm.</param>
/// <param name="PanoIzquierdo">La sección del paño izquierdo.</param>
/// <param name="Centro">La sección de momento positivo máximo.</param>
/// <param name="PanoDerecho">La sección del paño derecho.</param>
/// <param name="Corridos">Las varillas que corren todo el tramo en cada lecho (sin bastones).</param>
/// <param name="NudoIzquierdo">El paño izquierdo es una unión viga–columna (no un extremo libre ni una viga de apoyo).</param>
/// <param name="NudoDerecho">Lo mismo en el paño derecho.</param>
/// <param name="ContinuoIzquierdo">El extremo izquierdo es continuo (para 6.3.7.3.10 y la tabla 6.3.3.1.1).</param>
/// <param name="ContinuoDerecho">El extremo derecho es continuo.</param>
/// <param name="AnchoDeColumna">Ancho de las columnas a las que llega, normal a la viga, cm (0: no se revisa).</param>
/// <param name="Excentricidad">Distancia horizontal entre el eje de la viga y el de la columna, cm.</param>
/// <param name="SeparacionDeApoyosLaterales">Distancia entre apoyos que impiden el pandeo lateral, cm (0: no se revisa).</param>
/// <param name="EsPerimetral">Viga del perímetro de la estructura (6.3.7.7.1).</param>
/// <param name="ReservaSuperior">Área del lecho superior apartada para torsión, cm².</param>
/// <param name="ReservaInferior">Área del lecho inferior apartada para torsión, cm².</param>
/// <param name="CuatroTercios">Aceptar 6.3.5.1.3 (solo en ductilidad baja).</param>
/// <param name="ApoyosMonoliticos">
/// Los extremos no continuos están colados con su apoyo (una columna extrema): el refuerzo
/// positivo que entra al apoyo es el de extremos continuos, 1/4 (6.3.7.3.10.2). Si no, son
/// libremente apoyados y piden 1/3 (6.3.7.3.10.1).
/// </param>
public sealed record TramoParaRevisar(
    VigaDeConcreto Viga, double ClaroLibre, SeccionDeTramo PanoIzquierdo, SeccionDeTramo Centro, SeccionDeTramo PanoDerecho,
    ArmadoDeSeccion Corridos, bool NudoIzquierdo = true, bool NudoDerecho = true,
    bool ContinuoIzquierdo = true, bool ContinuoDerecho = true, double AnchoDeColumna = 0, double Excentricidad = 0,
    double SeparacionDeApoyosLaterales = 0, bool EsPerimetral = false, double ReservaSuperior = 0, double ReservaInferior = 0,
    bool CuatroTercios = false, bool ApoyosMonoliticos = true);

/// <summary>Lo que cumple un tramo de viga: sus secciones y los requisitos entre secciones.</summary>
public sealed class ResultadoDeTramo : ResultadoDeRevision
{
    /// <summary>Las secciones críticas revisadas: paño izquierdo, centro y paño derecho.</summary>
    public IReadOnlyList<ResultadoDeSeccion> Secciones { get; init; } = Array.Empty<ResultadoDeSeccion>();

    /// <summary>La sección que solo tiene las corridas (la de menor resistencia del tramo).</summary>
    public ResultadoDeSeccion? SoloCorridos { get; init; }

    /// <summary>El mayor MR, positivo o negativo, en los paños de las uniones viga–columna, kg-cm.</summary>
    public double MRMaximoEnPanos { get; init; }
}

/// <summary>La revisión de tramos de viga según su grado de ductilidad.</summary>
public static class TramosDeVigas
{
    /// <summary>Revisa la geometría, las secciones críticas y los requisitos entre secciones de un tramo.</summary>
    public static ResultadoDeTramo Revisar(TramoParaRevisar t)
    {
        var viga = t.Viga;
        var secciones = new[] { t.PanoIzquierdo, t.Centro, t.PanoDerecho }
            .Select(s => SeccionesDeVigas.Revisar(viga, s.Armado, s.MuPositivo, s.MuNegativo, s.Nombre,
                t.ReservaSuperior, t.ReservaInferior, cuatroTercios: t.CuatroTercios))
            .ToList();

        // La sección con solo las corridas: se revisan sus mínimos y su resistencia (sin demanda:
        // la demanda ya está cubierta en las tres secciones críticas).
        var corridos = SeccionesDeVigas.Revisar(viga, t.Corridos, 0, 0, "Sección con solo las corridas",
            t.ReservaSuperior, t.ReservaInferior);

        var panos = new List<ResultadoDeSeccion>();

        if (t.NudoIzquierdo)
        {
            panos.Add(secciones[0]);
        }

        if (t.NudoDerecho)
        {
            panos.Add(secciones[2]);
        }

        var mrMax = panos.Count == 0 ? 0 : panos.Max(s => Math.Max(s.MRPositivo, s.MRNegativo));

        var r = new ResultadoDeTramo { Secciones = secciones, SoloCorridos = corridos, MRMaximoEnPanos = mrMax };

        RevisarMaterialYGeometria(r, t);

        foreach (var s in secciones)
        {
            foreach (var rev in s.Revisiones)
            {
                r.Agregar(rev);
            }
        }

        // De la sección de solo corridas interesan los mínimos de alta (en cada lecho de toda
        // sección, 8.3.3.1); la colocación ya se revisó en las críticas.
        if (viga.Ductilidad == Ductilidad.Alta)
        {
            foreach (var rev in corridos.Revisiones.Where(x => x.Concepto.Contains("acero mínimo", StringComparison.Ordinal)))
            {
                r.Agregar(rev);
            }
        }

        RevisarCorridas(r, t, secciones);

        if (viga.Ductilidad != Ductilidad.Baja)
        {
            RevisarMarcoDuctil(r, t, secciones, corridos, mrMax);
        }

        return r;
    }

    private static void RevisarMaterialYGeometria(ResultadoDeTramo r, TramoParaRevisar t)
    {
        var viga = t.Viga;
        var d = viga.Ductilidad;

        r.Agregar(Revision.Minimo("Resistencia del concreto", ReglasDeVigas.Inciso("tabla 2.2.6.3 y 6.2.1.1"), viga.Concreto.Fc, 250,
            "kg/cm²", "f'c mínimo en estructuras de ductilidad baja, media y alta"));

        if (d != Ductilidad.Baja)
        {
            r.Agregar(Revision.Minimo("Concreto de peso normal (λ)", ReglasDeVigas.Inciso(d == Ductilidad.Media ? "7.2.2.2" : "8.2.3.1"),
                viga.Concreto.Lambda, 1.0, "", "no se permite concreto ligero en elementos que resisten sismo"));
        }

        r.Agregar(Revision.Minimo("Peralte de la viga", ReglasDeVigas.Inciso("6.3.3.1.1"), viga.H, 25, "cm",
            "en ningún caso menos de 250 mm"));
        r.Agregar(Revision.Maximo("Relación peralte / ancho, h/bw", ReglasDeVigas.Inciso(d == Ductilidad.Media ? "7.3.2.1.b" : "6.3.2.2"),
            viga.H / viga.Bw, ReglasDeVigas.RelacionPeralteAnchoMaxima(d), ""));

        if (d == Ductilidad.Media)
        {
            r.Agregar(Revision.Minimo("Ancho de la viga", ReglasDeVigas.Inciso("7.3.2.1.c"), viga.Bw, 25, "cm"));
        }
        else if (d == Ductilidad.Alta)
        {
            r.Agregar(Revision.Minimo("Ancho de la viga", ReglasDeVigas.Inciso("8.3.2.3"), viga.Bw, Math.Max(0.3 * viga.H, 25), "cm",
                "el mayor de 0.3h y 250 mm"));
        }

        if (d != Ductilidad.Baja && t.AnchoDeColumna > 0)
        {
            var inciso = d == Ductilidad.Media ? "7.3.2.1.c" : "8.3.2.3";
            r.Agregar(Revision.Maximo("Ancho de la viga contra el de la columna", ReglasDeVigas.Inciso(inciso), viga.Bw, t.AnchoDeColumna, "cm"));

            // 8.3.2.4 dice «bw/10 de la columna normal a la viga»: se lee como la dimensión de la
            // columna normal a la viga entre 10 (el bc/8 de media dice lo mismo con 8).
            var limite = d == Ductilidad.Media ? t.AnchoDeColumna / 8 : t.AnchoDeColumna / 10;
            r.Agregar(Revision.Maximo("Excentricidad del eje de la viga respecto al de la columna",
                ReglasDeVigas.Inciso(d == Ductilidad.Media ? "7.3.2.1.d" : "8.3.2.4"), Math.Abs(t.Excentricidad), limite, "cm"));
        }

        // Claro libre: en media y alta, al menos 4h; en baja, con L ≤ 4h es viga de gran peralte (6.3.8).
        r.Agregar(Revision.Minimo("Claro libre", ReglasDeVigas.Inciso(d switch
            {
                Ductilidad.Baja => "6.3.8.1.1.a",
                Ductilidad.Media => "7.3.2.1.a",
                _ => "8.3.2.1"
            }), t.ClaroLibre, 4 * viga.H, "cm",
            d == Ductilidad.Baja ? "con L ≤ 4h es viga de gran peralte: se diseña con 6.3.8 y el capítulo 10" : "al menos 4h"));

        if (t.SeparacionDeApoyosLaterales > 0)
        {
            if (d == Ductilidad.Alta)
            {
                r.Agregar(Revision.Maximo("Separación de apoyos laterales entre el ancho", ReglasDeVigas.Inciso("8.3.2.2"),
                    t.SeparacionDeApoyosLaterales / viga.Bw, 30, ""));
            }
            else
            {
                var b = viga.Seccion.EsT ? Math.Min(viga.Seccion.Bf, viga.Bw) : viga.Bw;
                r.Agregar(Revision.Maximo("Separación de apoyos laterales", ReglasDeVigas.Inciso("6.3.2.7.1.a"),
                    t.SeparacionDeApoyosLaterales, 35 * b, "cm", "35 veces el menor ancho en compresión"));
            }
        }

        // Peralte mínimo sin calcular deflexiones: no es una falla, es la condición para no calcularlas.
        var condicion = t.ContinuoIzquierdo && t.ContinuoDerecho ? CondicionDeApoyo.AmbosExtremosContinuos
            : t.ContinuoIzquierdo || t.ContinuoDerecho ? CondicionDeApoyo.UnExtremoContinuo
            : CondicionDeApoyo.SimplementeApoyada;
        var hMin = ReglasDeVigas.PeralteMinimo(t.ClaroLibre, condicion, viga.Acero);

        if (viga.H < hMin)
        {
            r.Avisos.Add($"h = {viga.H:0.#} cm es menor que el peralte mínimo de la tabla 6.3.3.1.1 ({hMin:0.#} cm): "
                         + "hay que calcular las deflexiones con 13.4 (6.3.3.2.1).");
        }
    }

    private static void RevisarCorridas(ResultadoDeTramo r, TramoParaRevisar t, IReadOnlyList<ResultadoDeSeccion> secciones)
    {
        var viga = t.Viga;
        var d = viga.Ductilidad;
        var numero4 = CatalogoVarillas.Numero(4).DiametroCm;

        foreach (var lecho in new[] { Lecho.Superior, Lecho.Inferior })
        {
            var corrida = t.Corridos.De(lecho);
            var txt = lecho == Lecho.Superior ? "superiores" : "inferiores";

            // En baja, 6.3.5.1.1 pide las dos corridas del #4 donde hay tensión por el análisis.
            var hayTension = lecho == Lecho.Superior
                ? new[] { t.PanoIzquierdo, t.Centro, t.PanoDerecho }.Any(s => s.MuNegativo > 0)
                : new[] { t.PanoIzquierdo, t.Centro, t.PanoDerecho }.Any(s => s.MuPositivo > 0);

            if (d == Ductilidad.Baja && !hayTension)
            {
                continue;
            }

            var inciso = d switch { Ductilidad.Baja => "6.3.5.1.1", Ductilidad.Media => "7.3.4.1.1", _ => "8.3.3.1" };
            r.Agregar(Revision.Minimo($"Barras corridas {txt}", ReglasDeVigas.Inciso(inciso), corrida.Barras, 2, "",
                "al menos dos barras corridas del #4"));
            r.Agregar(Revision.Minimo($"Diámetro de las barras corridas {txt}", ReglasDeVigas.Inciso(inciso),
                corrida.TieneBarras ? corrida.DiametroMenor : 0, numero4, "cm", "no menores que el #4"));
        }

        var inferiorMaximo = secciones.Max(s => s.Armado.Inferior.Area);
        var corridaInferior = t.Corridos.Inferior.Area;

        if (d == Ductilidad.Media)
        {
            r.Agregar(Revision.Minimo("Área de las corridas inferiores", ReglasDeVigas.Inciso("7.3.4.1.1"), corridaInferior,
                inferiorMaximo / 4, "cm²", "un cuarto del área máxima de las barras inferiores del claro"));
        }

        // Refuerzo positivo que entra al apoyo (6.3.7.3.10.1 y .2): lo dan las corridas inferiores.
        var libre = !t.ApoyosMonoliticos && (!t.ContinuoIzquierdo || !t.ContinuoDerecho);

        if (t.ContinuoIzquierdo || t.ContinuoDerecho || t.ApoyosMonoliticos)
        {
            r.Agregar(Revision.Minimo("Refuerzo positivo que entra a los apoyos continuos", ReglasDeVigas.Inciso("6.3.7.3.10.2"),
                corridaInferior, inferiorMaximo / 4, "cm²", "un cuarto del refuerzo de momento positivo máximo"));
        }

        if (libre)
        {
            r.Agregar(Revision.Minimo("Refuerzo positivo que entra a los apoyos libres", ReglasDeVigas.Inciso("6.3.7.3.10.1"),
                corridaInferior, inferiorMaximo / 3, "cm²", "un tercio del refuerzo de momento positivo máximo"));
        }

        // Integridad estructural de vigas perimetrales (6.3.7.7.1). En las demás basta 6.3.7.7.2.b:
        // la NTC pide estribos cerrados en toda viga (14.7.2.1), así que siempre se cumple.
        if (t.EsPerimetral)
        {
            var superiorMaximo = Math.Max(secciones[0].Armado.Superior.Area, secciones[2].Armado.Superior.Area);
            r.Agregar(Revision.Minimo("Integridad: refuerzo positivo continuo", ReglasDeVigas.Inciso("6.3.7.7.1.a"),
                corridaInferior, inferiorMaximo / 4, "cm²", "un cuarto del refuerzo de momento positivo máximo, no menos de dos barras"));
            r.Agregar(Revision.Minimo("Integridad: refuerzo negativo continuo", ReglasDeVigas.Inciso("6.3.7.7.1.b"),
                t.Corridos.Superior.Area, superiorMaximo / 6, "cm²", "un sexto del refuerzo negativo en el apoyo, no menos de dos barras"));
        }
    }

    private static void RevisarMarcoDuctil(
        ResultadoDeTramo r, TramoParaRevisar t, IReadOnlyList<ResultadoDeSeccion> secciones, ResultadoDeSeccion corridos, double mrMax)
    {
        var alta = t.Viga.Ductilidad == Ductilidad.Alta;
        var inciso = ReglasDeVigas.Inciso(alta ? "8.3.3.2" : "7.3.4.1.2 (contiene a 7.3.3.1)");

        foreach (var (s, esNudo) in new[] { (secciones[0], t.NudoIzquierdo), (secciones[2], t.NudoDerecho) })
        {
            if (!esNudo)
            {
                continue;
            }

            r.Agregar(Revision.Minimo($"{s.Nombre}: MR positivo contra la mitad del MR negativo", inciso, s.MRPositivo,
                0.5 * s.MRNegativo, "kg-cm", $"MR⁻ = {s.MRNegativo:0} kg-cm en el mismo paño"));
        }

        if (mrMax <= 0)
        {
            return;
        }

        foreach (var s in secciones.Append(corridos))
        {
            r.Agregar(Revision.Minimo($"{s.Nombre}: MR positivo contra un cuarto del mayor de los paños", inciso,
                s.MRPositivo, 0.25 * mrMax, "kg-cm", $"mayor MR en los paños de las uniones: {mrMax:0} kg-cm"));
            r.Agregar(Revision.Minimo($"{s.Nombre}: MR negativo contra un cuarto del mayor de los paños", inciso,
                s.MRNegativo, 0.25 * mrMax, "kg-cm", $"mayor MR en los paños de las uniones: {mrMax:0} kg-cm"));
        }
    }
}
