using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Sismo;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  LA REVISIÓN DE UN MURO DE CONCRETO (NTC-Concreto 2023, 6.5, 7.5, 8.7, 5.3, 5.5, 5.7 y 14)
//
//  Con sus tramos y sus fuerzas, contra todas las combinaciones y estaciones:
//    1. GEOMETRÍA: espesor mínimo (tabla 6.5.3.2, 7.5.2.1, 8.7.3.1.1.c y d), L/t (tabla 6.5.3.1,
//       8.7.3.1.1.b), Pu ≤ 0.3Ag·f'c en alta (8.7.3.1.1.a), fy (tabla 2.4.2.2.4.a), construcciones de
//       dos niveles (7.5.2.2, 8.7.1.4) y el concreto del piso (6.5.2.3.2, 8.7.7.4.h).
//    2. FLEXOCOMPRESIÓN: la relación demanda/capacidad radial de cada estación contra la superficie
//       de diseño del módulo de columnas (5.3, 6.5.5.1.1, 8.7.6.1), con el ancho efectivo de los
//       patines (6.5.5.1.1.3, 8.7.6.2) y el momento de diseño constante en la altura crítica
//       (6.5.4.2.2).
//    3. CORTANTE: en el plano con la amplificación de alta (8.7.4.3) y el tope de la sección
//       (6.5.5.3.2, 8.7.5.4); fuera del plano (6.5.5.4); juntas de colado (5.7).
//    4. LÍMITES DEL REFUERZO: cuantías (6.5.6, 8.7.3.2.1, 8.7.5.3), separaciones (6.5.7.1.1,
//       6.5.7.2.1, 8.7.3.2.1), dos capas (6.5.7.1.3, 8.7.3.2.2), restricción lateral (6.5.7.4.1) y la
//       cuantía de los extremos en alta (8.7.3.2.4).
//    5. ELEMENTOS DE BORDE: BordesDeMuros (8.7.7, 7.5.3.1, 6.5.3.3, 6.5.3.4, 6.5.7.4.2).
//
//  Del programa original se tomó la revisión de cada combinación con su propia carga axial, la
//  separación por dirección (los paños paralelos al cortante), el Ωv de la sección crítica que se
//  lleva a los pisos de arriba y la fricción en las juntas con la malla del alma. Se quitaron la
//  curva M-φ por fibras (la NTC lee c del análisis por compatibilidad con εcu = 0.003), las
//  cuantías y separaciones de la E.060 y la zona bajo vigas perpendiculares de la E.060 21.9.3.5,
//  que la NTC no pide en muros.
//
//  Adaptado de motor/muros/diseno.py (DisenoMuro: flexocompresion, corte, cuantias, disenar) y
//  motor/muros_engine.py (disenar_muro) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Una demanda de flexocompresión revisada contra la superficie de interacción.</summary>
/// <param name="Combinacion">La combinación.</param>
/// <param name="Altura">La altura de la estación, cm.</param>
/// <param name="Tramo">El tramo.</param>
/// <param name="Pu">Carga axial, kg.</param>
/// <param name="M2">M2 del análisis, kg-cm.</param>
/// <param name="M3">M3 del análisis, kg-cm.</param>
/// <param name="M2Diseno">M2 de diseño (con 6.5.4.2.2), kg-cm.</param>
/// <param name="M3Diseno">M3 de diseño, kg-cm.</param>
/// <param name="Seccion">La dirección cuya sección efectiva se usó (la del momento mayor).</param>
/// <param name="Relacion">Demanda/capacidad radial (5.3 con las hipótesis de 3.6).</param>
public sealed record DemandaDeMuro(
    string Combinacion, double Altura, string Tramo, double Pu, double M2, double M3, double M2Diseno, double M3Diseno,
    DireccionDelMuro Seccion, double Relacion);

/// <summary>Los límites de la malla de un paño en un tramo, para revisarla o proponerla.</summary>
/// <param name="Tramo">El tramo.</param>
/// <param name="Pano">El índice del paño.</param>
/// <param name="RhoLMinima">ρl mínima (vertical).</param>
/// <param name="RhoTMinima">ρt mínima (horizontal), con la que pide el cortante.</param>
/// <param name="SeparacionVerticalMaxima">Separación máxima de las verticales, cm.</param>
/// <param name="SeparacionHorizontalMaxima">Separación máxima de las horizontales, cm.</param>
/// <param name="DosCapas">Se requieren dos capas.</param>
/// <param name="ConGrapas">Las verticales del alma requieren grapas (6.5.7.4.1 u 8.7.7.4.i).</param>
/// <param name="RhoTPorCortante">La ρt que pide el cortante de diseño.</param>
/// <param name="ConEcuacion">ρl mínima sale de la ec. 6.5.6.2 (con la ρt colocada); si no, de la tabla 6.5.6.1.</param>
public sealed record RequisitosDeMalla(
    string Tramo, int Pano, double RhoLMinima, double RhoTMinima, double SeparacionVerticalMaxima, double SeparacionHorizontalMaxima,
    bool DosCapas, bool ConGrapas, double RhoTPorCortante, bool ConEcuacion);

/// <summary>Lo que resulta de revisar un muro de concreto.</summary>
public sealed class ResultadoDeMuroDeConcreto : ResultadoDeRevision
{
    /// <summary>El muro revisado.</summary>
    public required MuroDeConcreto Muro { get; init; }

    /// <summary>Las demandas de flexocompresión revisadas, una por estación.</summary>
    public List<DemandaDeMuro> Flexocompresion { get; } = new();

    /// <summary>Los cortantes en el plano, uno por estación y dirección.</summary>
    public List<CortanteEnElPlano> Cortantes { get; } = new();

    /// <summary>Los cortantes fuera del plano.</summary>
    public List<CortanteFueraDelPlano> CortantesFueraDelPlano { get; } = new();

    /// <summary>El cortante por fricción en las juntas de colado.</summary>
    public List<FriccionEnJunta> Juntas { get; } = new();

    /// <summary>Los elementos de borde de cada tramo, dirección y extremo.</summary>
    public List<BordeDeMuro> Bordes { get; } = new();

    /// <summary>La amplificación del cortante por dirección (8.7.4.3).</summary>
    public Dictionary<DireccionDelMuro, AmplificacionDeCortante> Amplificaciones { get; } = new();

    /// <summary>El FR de cortante por dirección (0.75, o 0.60 por 3.8.2.8.1).</summary>
    public Dictionary<DireccionDelMuro, double> FactoresDeCortante { get; } = new();

    /// <summary>Los límites de la malla de cada paño de cada tramo.</summary>
    public List<RequisitosDeMalla> Mallas { get; } = new();

    /// <summary>Los paños (tramo, índice) cuyas verticales del alma requieren grapas (6.5.7.4.1, 8.7.7.4.i).</summary>
    public HashSet<(string Tramo, int Pano)> AlmasConGrapas { get; } = new();

    /// <summary>La mayor relación de flexocompresión.</summary>
    public double RelacionDeFlexocompresion => Flexocompresion.Count == 0 ? 0 : Flexocompresion.Max(d => d.Relacion);

    /// <summary>La mayor relación Ve/VR en el plano.</summary>
    public double RelacionDeCortante => Cortantes.Count == 0 ? 0 : Cortantes.Max(c => c.Relacion);

    /// <summary>¿Algún extremo de algún tramo requiere elemento de borde?</summary>
    public bool RequiereElementosDeBorde => Bordes.Any(b => b.Requerido);
}

/// <summary>La revisión de muros de concreto.</summary>
public static class RevisionDeMurosDeConcreto
{
    /// <summary>Revisa el muro con todas sus fuerzas.</summary>
    public static ResultadoDeMuroDeConcreto Revisar(MuroDeConcreto muro)
    {
        if (muro.Tramos.Count == 0)
        {
            throw new ArgumentException("El muro necesita al menos un tramo con su sección.", nameof(muro));
        }

        if (muro.AlturaTotal <= 0)
        {
            throw new ArgumentException("Falta la altura total del muro, Hm.", nameof(muro));
        }

        var ctx = new ContextoDeMuro(muro);
        var r = new ResultadoDeMuroDeConcreto { Muro = muro };
        r.Avisos.AddRange(ctx.Avisos);

        RevisarGeometria(ctx, r);
        RevisarFlexocompresion(ctx, r);
        RevisarCortante(ctx, r);
        RevisarRefuerzo(ctx, r);
        BordesDeMuros.Revisar(ctx, r);
        RevisarExtremos(ctx, r);
        RevisarJuntas(ctx, r);
        AvisosGenerales(ctx, r);
        return r;
    }

    /// <summary>Una condición que se cumple o no, como revisión (0 cumple, 1 no).</summary>
    internal static Revision Condicion(string concepto, string inciso, bool cumple, string nota) =>
        Revision.Maximo(concepto, ReglasDeMuros.Inciso(inciso), cumple ? 0 : 1, 0, "", nota);

    internal static string Nombre(DireccionDelMuro d) => d == DireccionDelMuro.X ? "x" : "y";

    internal static string Cm(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    private static void RevisarGeometria(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var d = muro.Ductilidad;

        if (d != Ductilidad.Baja && muro.Niveles is > 0 and <= 2)
        {
            r.Agregar(Condicion("Muros de ductilidad media o alta en construcciones de hasta dos niveles",
                d == Ductilidad.Alta ? "8.7.1.4" : "7.5.2.2", false,
                $"la construcción tiene {muro.Niveles} niveles: no se permiten muros de {GradoDeDuctilidad.Nombre(d)}"));
        }

        foreach (var t in muro.Tramos)
        {
            var s = t.Seccion;
            var estaciones = ctx.EstacionesDe(t).ToList();
            var puMax = estaciones.Count == 0 ? 0.0 : estaciones.Max(e => e.P);

            r.Agregar(Revision.Maximo($"fy de diseño, tramo «{t.Nombre}»", ReglasDeMuros.Inciso("tabla 2.4.2.2.4.a"),
                s.Acero.Fy, ReglasDeMuros.FyMaximoDeFlexion, "kg/cm²"));

            var (minimo, inciso) = ReglasDeMuros.EspesorMinimo(d, muro.AlturaLibre, muro.MuroDeCarga, muro.Niveles, muro.AnalisisDePandeo);
            var nota = muro.AlturaLibre > 0
                ? $"con H = {Cm(muro.AlturaLibre)} cm"
                : "sin la altura no restringida H solo se revisa el mínimo absoluto";

            if (d == Ductilidad.Baja)
            {
                nota += "; la tabla rige los muros del método simplificado (su nota 1): con un análisis de resistencia y estabilidad se acepta menos (6.5.3.2)";
            }

            r.Agregar(Revision.Minimo($"Espesor del muro, tramo «{t.Nombre}»", ReglasDeMuros.Inciso(inciso), s.EspesorMinimo, minimo, "cm", nota));

            for (var i = 0; i < s.Panos.Count; i++)
            {
                var p = s.Panos[i];
                var largo = s.LongitudDeLaLinea(i);
                var tope = ReglasDeMuros.RelacionLargoEspesorMaxima(puMax, s.Ag, s.Concreto.Fc);
                r.Agregar(Revision.Maximo($"L/t del paño «{p.Nombre}», tramo «{t.Nombre}»",
                    ReglasDeMuros.Inciso(d == Ductilidad.Alta ? "8.7.3.1.1.b" : "tabla 6.5.3.1"), largo / p.Espesor, tope, "",
                    $"L = {Cm(largo)} cm, t = {Cm(p.Espesor)} cm; 40 si Pu ≥ 0.3Ag·f'c"));
            }

            if (d == Ductilidad.Alta && puMax > 0.3 * s.Ag * s.Concreto.Fc)
            {
                r.Avisos.Add($"Tramo «{t.Nombre}»: Pu = {puMax:0} kg > 0.3Ag·f'c = {0.3 * s.Ag * s.Concreto.Fc:0} kg; según 8.7.3.1.1 el muro " +
                             "se revisa además con 8.7.2 y como columna de ductilidad alta (8.4).");
            }

            if (puMax > 0.2 * s.Ag * s.Concreto.Fc)
            {
                if (muro.ConcretoDelPiso > 0)
                {
                    r.Agregar(Revision.Minimo($"f'c del sistema de piso, tramo «{t.Nombre}»", ReglasDeMuros.Inciso("6.5.2.3.2"),
                        muro.ConcretoDelPiso, 0.8 * s.Concreto.Fc, "kg/cm²", "con Pu > 0.2Ag·f'c el concreto del piso es al menos 0.8f'c del muro"));
                }
                else
                {
                    r.Avisos.Add($"Tramo «{t.Nombre}»: con Pu > 0.2Ag·f'c el concreto del piso en el espesor del muro debe tener al menos 0.8f'c del muro (6.5.2.3.2).");
                }
            }
        }
    }

    private static void RevisarFlexocompresion(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var inciso = muro.Ductilidad == Ductilidad.Alta ? "8.7.6.1 y 5.3" : "6.5.5.1.1 y 5.3";

        foreach (var (f, t) in ctx.Estaciones)
        {
            var (m2, m3) = ctx.MomentosDeDiseno(f, t);
            var d = Math.Abs(m3) >= Math.Abs(m2) ? DireccionDelMuro.X : DireccionDelMuro.Y;
            var sup = ctx.Superficie(ctx.Armada(t, d, f.Altura));
            var dc = sup.RelacionRadial(f.P, m2, m3);
            r.Flexocompresion.Add(new DemandaDeMuro(f.Combinacion, f.Altura, t.Nombre, f.P, f.M2, f.M3, m2, m3, d, dc));
        }

        foreach (var t in muro.Tramos)
        {
            var g = r.Flexocompresion.Where(x => x.Tramo == t.Nombre).MaxBy(x => x.Relacion);

            if (g is null)
            {
                r.Avisos.Add($"Tramo «{t.Nombre}»: no tiene fuerzas; no se revisó su flexocompresión.");
                continue;
            }

            r.Agregar(Revision.Resistencia($"Flexocompresión, tramo «{t.Nombre}»", ReglasDeMuros.Inciso(inciso), g.Relacion, 1.0, "",
                string.Create(CultureInfo.InvariantCulture,
                    $"{g.Combinacion} a {g.Altura:0} cm: Pu = {g.Pu:0} kg, M2 = {g.M2Diseno:0} y M3 = {g.M3Diseno:0} kg-cm; relación radial contra la superficie de diseño")));
        }
    }

    private static void RevisarCortante(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var duc = muro.Ductilidad;
        var critico = ctx.TramoCritico;

        foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
        {
            if (!muro.Tramos.Any(t => t.Seccion.PanosParalelos(d).Count > 0))
            {
                continue;
            }

            var lm = critico.Seccion.Longitud(d);
            IReadOnlyDictionary<string, double>? omegas = null;

            if (duc == Ductilidad.Alta && muro.OmegaVConMpr)
            {
                omegas = OmegaConMpr(ctx, d, r);
            }

            var amp = CortanteDeMuros.Amplificacion(muro, d, lm, omegas);
            r.Amplificaciones[d] = amp;
            var fr = FactorDeCortante(ctx, d, amp, r);
            r.FactoresDeCortante[d] = fr;

            foreach (var (f, t) in ctx.Estaciones)
            {
                if (t.Seccion.PanosParalelos(d).Count == 0)
                {
                    continue;
                }

                var (vu, vs, k, ve) = CortanteDeMuros.CortanteDeDiseno(f, d, amp);
                var res = CortanteDeMuros.Resistencia(t.Seccion, d, duc, muro.AlturaTotal, f.P, fr);
                var lim = CortanteDeMuros.LimiteDeLaSeccion(t.Seccion, d, duc, fr);
                r.Cortantes.Add(new CortanteEnElPlano(f.Combinacion, f.Altura, t.Nombre, d, vu, vs, k, ve, res, lim,
                    CortanteDeMuros.CuantiaHorizontalRequerida(ve, res)));
            }

            if (amp.Aplica && ctx.Estaciones.Any(e => e.F.ConSismo && e.F.CortanteSismico(d) is null))
            {
                r.Avisos.Add($"En {Nombre(d)}, hay combinaciones con sismo sin la parte sísmica del cortante: se amplificó todo el cortante (8.7.4.3.2).");
            }

            var incisoR = duc == Ductilidad.Alta ? "8.7.5.1" : "6.5.5.3.3";
            var incisoL = duc == Ductilidad.Alta ? "8.7.5.4" : "6.5.5.3.2";

            foreach (var t in muro.Tramos)
            {
                var lista = r.Cortantes.Where(c => c.Tramo == t.Nombre && c.Direccion == d).ToList();

                if (lista.Count == 0)
                {
                    continue;
                }

                var g = lista.MaxBy(c => c.Relacion)!;
                var notaAmp = amp.Aplica
                    ? string.Create(CultureInfo.InvariantCulture, $"; Ve = (Vu − Vush) + Ωv·ωv·Vush con Ωv·ωv = {g.Factor:0.###} (8.7.4.3)")
                    : string.Empty;
                r.Agregar(Revision.Resistencia($"Cortante en el plano en {Nombre(d)}, tramo «{t.Nombre}»", ReglasDeMuros.Inciso(incisoR),
                    g.Ve, g.Resistencia.VR, "kg",
                    string.Create(CultureInfo.InvariantCulture,
                        $"{g.Combinacion} a {g.Altura:0} cm; VR = FR(αc·√f'c + ρt·fyt)Acv con FR = {g.Resistencia.FR:0.##}{notaAmp}")));

                var h = lista.MaxBy(c => c.Ve / c.LimiteDeLaSeccion)!;
                r.Agregar(Revision.Resistencia($"Tope de la sección por cortante en {Nombre(d)}, tramo «{t.Nombre}»", ReglasDeMuros.Inciso(incisoL),
                    h.Ve, h.LimiteDeLaSeccion, "kg",
                    (duc == Ductilidad.Alta ? "FR·2.12√f'c·Acv" : "2√f'c·Acv") + "; si no cumple hay que agrandar el muro o subir f'c: el refuerzo no lo arregla"));
            }
        }

        // Fuera del plano: las direcciones sin paños paralelos (6.5.5.4.1).
        foreach (var (f, t) in ctx.Estaciones)
        {
            foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
            {
                if (t.Seccion.PanosParalelos(d).Count > 0)
                {
                    continue;
                }

                r.CortantesFueraDelPlano.Add(new CortanteFueraDelPlano(f.Combinacion, f.Altura, t.Nombre, d, Math.Abs(f.Cortante(d)),
                    CortanteDeMuros.ResistenciaFueraDelPlano(t.Seccion, d, f.P)));
            }
        }

        foreach (var g in r.CortantesFueraDelPlano.GroupBy(c => (c.Tramo, c.Direccion)))
        {
            var peor = g.MaxBy(c => c.VR > 0 ? c.Vu / c.VR : double.PositiveInfinity)!;
            r.Agregar(Revision.Resistencia($"Cortante fuera del plano en {Nombre(g.Key.Direccion)}, tramo «{g.Key.Tramo}»",
                ReglasDeMuros.Inciso("6.5.5.4.1 y 5.5.3.2.1"), peor.Vu, peor.VR, "kg",
                $"{peor.Combinacion} a {Cm(peor.Altura)} cm; el concreto solo, con el factor de tamaño λs"));
        }
    }

    /// <summary>Ωv = Mpr/Mu de cada combinación con sismo en la sección crítica (8.7.4.3.3).</summary>
    private static Dictionary<string, double> OmegaConMpr(ContextoDeMuro ctx, DireccionDelMuro d, ResultadoDeMuroDeConcreto r)
    {
        var salida = new Dictionary<string, double>();
        var eje = d == DireccionDelMuro.X ? EjeDeFlexion.Y : EjeDeFlexion.X;
        var sup = ctx.Superficie(ctx.Armada(ctx.TramoCritico, d, ctx.Muro.AlturaDeLaSeccionCritica));

        foreach (var f in ctx.Criticas.Where(f => f.ConSismo))
        {
            var mu = f.Momento(d);

            if (Math.Abs(mu) < 1e-6)
            {
                continue;
            }

            var mpr = sup.MomentoUniaxial(f.P, eje, Math.Sign(mu), TipoDeResistencia.Probable);
            var omega = mpr / Math.Abs(mu);

            if (omega < 1.0)
            {
                r.Avisos.Add(string.Create(CultureInfo.InvariantCulture,
                    $"En {Nombre(d)}, {f.Combinacion}: Mpr/Mu = {omega:0.###} < 1 (la sección no resiste Mu); se usa Ωv = 1."));
                omega = 1.0;
            }

            salida[f.Combinacion] = Math.Max(salida.GetValueOrDefault(f.Combinacion), omega);
        }

        return salida;
    }

    /// <summary>
    /// El FR de cortante de la dirección: 0.60 en alta si en alguna combinación con sismo de la
    /// sección crítica Vn es menor que Vu·Mn/Mu (3.8.2.8.1), salvo con Ωv ≥ 1.5 (8.7.5.6).
    /// </summary>
    private static double FactorDeCortante(ContextoDeMuro ctx, DireccionDelMuro d, AmplificacionDeCortante amp, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;

        if (muro.Ductilidad != Ductilidad.Alta || amp.OmegaV >= 1.5 - 1e-9)
        {
            return FactoresDeResistencia.Cortante;
        }

        var sismicas = ctx.Criticas.Where(f => f.ConSismo && Math.Abs(f.Momento(d)) > 1e-6).ToList();

        if (sismicas.Count == 0)
        {
            return FactoresDeResistencia.Cortante;
        }

        var eje = d == DireccionDelMuro.X ? EjeDeFlexion.Y : EjeDeFlexion.X;
        var sup = ctx.Superficie(ctx.Armada(ctx.TramoCritico, d, muro.AlturaDeLaSeccionCritica));
        var pMin = sismicas.Min(f => f.P);
        var pMax = sismicas.Max(f => f.P);

        foreach (var f in sismicas)
        {
            var signo = Math.Sign(f.Momento(d));
            var mn = sup.MomentoMaximoEnIntervalo(pMin, pMax, eje, signo, TipoDeResistencia.Nominal);
            var vPorMn = Math.Abs(f.Cortante(d)) * mn / Math.Abs(f.Momento(d));
            var res = CortanteDeMuros.Resistencia(ctx.TramoCritico.Seccion, d, muro.Ductilidad, muro.AlturaTotal, f.P, 1.0);
            var vn = Math.Min(res.Vn, res.VnMaximo);
            var fr = CortanteDeMuros.FactorDeResistencia(muro.Ductilidad, amp.OmegaV, vn, vPorMn);

            if (fr < FactoresDeResistencia.Cortante)
            {
                r.Avisos.Add(string.Create(CultureInfo.InvariantCulture,
                    $"En {Nombre(d)}, {f.Combinacion}: Vn = {vn:0} kg < Vu·Mn/Mu = {vPorMn:0} kg con Ωv = {amp.OmegaV:0.###} < 1.5: FR = 0.60 (3.8.2.8.1)."));
                return fr;
            }
        }

        return FactoresDeResistencia.Cortante;
    }

    private static void RevisarRefuerzo(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var duc = muro.Ductilidad;

        foreach (var t in muro.Tramos)
        {
            var s = t.Seccion;
            var c = s.Concreto;

            for (var i = 0; i < s.Panos.Count; i++)
            {
                var p = s.Panos[i];
                var m = p.Malla;
                var d = p.Direccion;
                var esp = p.Espesor;
                var rhoL = m.CuantiaVertical(esp);
                var rhoT = m.CuantiaHorizontal(esp);
                var linea = s.LongitudDeLaLinea(i);
                var hmLm = muro.AlturaTotal / linea;
                var cortantes = r.Cortantes.Where(x => x.Tramo == t.Nombre && x.Direccion == d).ToList();
                var ve = cortantes.Count == 0 ? 0.0 : cortantes.Max(x => x.Ve);
                var fr = r.FactoresDeCortante.GetValueOrDefault(d, FactoresDeResistencia.Cortante);
                var resistencia = CortanteDeMuros.Resistencia(s, d, duc, muro.AlturaTotal, 0, fr);
                var acv = resistencia.Acv;
                var requiereCortante = cortantes.Any(x => x.Ve > x.Resistencia.FR * x.Resistencia.Vc);
                var rhoTCortante = cortantes.Count == 0 ? 0.0 : cortantes.Max(x => x.RhoTRequerida);
                var alfa = resistencia.Panos.FirstOrDefault(x => x.Pano == i)?.AlfaC ?? ReglasDeMuros.AlfaC(hmLm);
                var nombre = $"paño «{p.Nombre}», tramo «{t.Nombre}»";
                double rhoLMin, rhoTMin;
                var conEcuacion = true;

                if (duc == Ductilidad.Alta)
                {
                    rhoTMin = Math.Max(ReglasDeMuros.CuantiaMinima, rhoTCortante);
                    rhoLMin = Math.Max(ReglasDeMuros.CuantiaMinima, ReglasDeMuros.CuantiaVerticalMinima(hmLm, rhoT, rhoTCortante));
                    r.Agregar(Revision.Minimo($"ρt de la malla, {nombre}", ReglasDeMuros.Inciso("8.7.3.2.1 y 8.7.5.1"), rhoT, rhoTMin, "",
                        "0.0025 y la que pide el cortante de diseño"));
                    r.Agregar(Revision.Minimo($"ρl de la malla, {nombre}", ReglasDeMuros.Inciso("8.7.3.2.1 y ec. 6.5.6.2"), rhoL, rhoLMin, ""));

                    if (hmLm <= 2.0)
                    {
                        rhoLMin = Math.Max(rhoLMin, rhoT);
                        r.Agregar(Revision.Minimo($"ρl ≥ ρt con Hm/Lm ≤ 2, {nombre}", ReglasDeMuros.Inciso("8.7.5.3"), rhoL, rhoT, "",
                            string.Create(CultureInfo.InvariantCulture, $"Hm/Lm = {hmLm:0.##}")));
                    }
                }
                else if (ve <= ReglasDeMuros.UmbralDeRefuerzoMinimo(c, alfa, acv, fr))
                {
                    conEcuacion = false;
                    rhoLMin = ReglasDeMuros.CuantiaDeLaTabla(m.Vertical, true);
                    rhoTMin = Math.Max(ReglasDeMuros.CuantiaDeLaTabla(m.Horizontal, false), rhoTCortante);
                    r.Agregar(Revision.Minimo($"ρt de la malla, {nombre}", ReglasDeMuros.Inciso("tabla 6.5.6.1"), rhoT, rhoTMin, "",
                        "Vu ≤ 0.13FR·αc·λ√f'c·Acv"));
                    r.Agregar(Revision.Minimo($"ρl de la malla, {nombre}", ReglasDeMuros.Inciso("tabla 6.5.6.1"), rhoL, rhoLMin, ""));
                }
                else
                {
                    rhoTMin = Math.Max(ReglasDeMuros.CuantiaMinima, rhoTCortante);
                    rhoLMin = ReglasDeMuros.CuantiaVerticalMinima(hmLm, rhoT, rhoTCortante);
                    r.Agregar(Revision.Minimo($"ρt de la malla, {nombre}", ReglasDeMuros.Inciso("6.5.6.2.b y 6.5.5.3.3"), rhoT, rhoTMin, "",
                        "0.0025 y la que pide el cortante"));
                    r.Agregar(Revision.Minimo($"ρl de la malla, {nombre}", ReglasDeMuros.Inciso("ec. 6.5.6.2"), rhoL, rhoLMin, "",
                        string.Create(CultureInfo.InvariantCulture, $"Hm/Lm = {hmLm:0.##}")));
                }

                var sv = ReglasDeMuros.SeparacionVerticalMaxima(esp, linea, requiereCortante);
                var sh = ReglasDeMuros.SeparacionHorizontalMaxima(esp, linea, requiereCortante);
                var incisoS = duc == Ductilidad.Alta ? "6.5.7.1.1 y 8.7.3.2.1" : "6.5.7.1.1";
                r.Agregar(Revision.Maximo($"Separación de las verticales, {nombre}", ReglasDeMuros.Inciso(incisoS), m.SeparacionVertical, sv, "cm",
                    requiereCortante ? "3t, 45 cm y L/3 (se requiere refuerzo por cortante)" : "3t y 45 cm"));
                r.Agregar(Revision.Maximo($"Separación de las horizontales, {nombre}", ReglasDeMuros.Inciso(duc == Ductilidad.Alta ? "6.5.7.2.1 y 8.7.3.2.1" : "6.5.7.2.1"),
                    m.SeparacionHorizontal, sh, "cm", requiereCortante ? "3t, 45 cm y L/5 (se requiere refuerzo por cortante)" : "3t y 45 cm"));

                // 8.7.3.2.2.b permite una capa con b ≤ 200 mm si el acero dentro de c va en dos capas; no
                // se aplica: en alta el muro ya pide t ≥ 250 mm (8.7.3.1.1.c).
                var dosCapas = ReglasDeMuros.RequiereDosCapas(duc, c, esp, ve, acv, hmLm);

                if (dosCapas)
                {
                    r.Agregar(Revision.Minimo($"Capas de refuerzo, {nombre}", ReglasDeMuros.Inciso(ReglasDeMuros.IncisoDeDosCapas(duc)), m.Capas, 2, "",
                        duc == Ductilidad.Alta ? "Vu > 0.5λ√f'c·Acv o Hm/Lm ≥ 2" : "t ≥ 15 cm y Vu/Acv ≥ 0.6√f'c"));
                }

                var grapas = false;

                if (duc == Ductilidad.Baja && s.Ast > 0.01 * s.Ag && rhoL > 0.01)
                {
                    grapas = true;
                    r.AlmasConGrapas.Add((t.Nombre, i));
                    r.Agregar(Condicion($"Restricción lateral de las verticales, {nombre}", "6.5.7.4.1", m.ConGrapas,
                        "con Ast > 0.01Ag el refuerzo vertical se restringe con estribos o grapas según 14.7"));
                }

                r.Mallas.Add(new RequisitosDeMalla(t.Nombre, i, rhoLMin, rhoTMin, sv, sh, dosCapas, grapas, rhoTCortante, conEcuacion));
            }
        }
    }

    /// <summary>La cuantía de los extremos de los muros de alta continuos con una sección crítica (8.7.3.2.4).</summary>
    private static void RevisarExtremos(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;

        if (muro.Ductilidad != Ductilidad.Alta || !muro.ContinuoDesdeLaBase || !muro.UnaSeccionCritica)
        {
            return;
        }

        foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
        {
            var sc = ctx.TramoCritico.Seccion;

            if (sc.PanosParalelos(d).Count == 0)
            {
                continue;
            }

            var lm = sc.Longitud(d);

            if (muro.Hmsc / lm < 2.0)
            {
                continue;
            }

            var mu3v = ctx.Criticas.Where(f => f.ConSismo && Math.Abs(f.Cortante(d)) > 1e-9)
                .Select(f => Math.Abs(f.Momento(d)) / (3 * Math.Abs(f.Cortante(d)))).DefaultIfEmpty(0).Max();
            var altura = Math.Max(lm, mu3v);
            var zc = muro.AlturaDeLaSeccionCritica;

            foreach (var t in muro.Tramos.Where(t => t.Toca(zc - altura, zc + altura)))
            {
                var s = t.Seccion;
                var lmT = s.Longitud(d);
                var minimo = ReglasDeMuros.CuantiaMinimaEnExtremos(s.Concreto, s.Acero);

                foreach (var signo in new[] { 1, -1 })
                {
                    var extremo = Extremo(s.Rectangulos, d, signo);
                    var dist = 0.15 * lmT;

                    foreach (var i in s.PanosParalelos(d))
                    {
                        var rp = s.Rectangulos[i];

                        if (Profundidad(rp, d, signo, extremo, cercana: true) > 1e-6)
                        {
                            continue;
                        }

                        var zona = Recortar(rp, d, signo, extremo, dist);
                        var area = zona.Area;
                        var acero = s.Barras.Where(b => zona.Contiene(b.Barra.X, b.Barra.Y)).Sum(b => b.Barra.Area);
                        r.Agregar(Revision.Minimo(
                            $"Cuantía en el extremo {(signo > 0 ? "+" : "−")}{Nombre(d)} del paño «{s.Panos[i].Nombre}», tramo «{t.Nombre}»",
                            ReglasDeMuros.Inciso("8.7.3.2.4.a"), area > 0 ? acero / area : 0, minimo, "",
                            string.Create(CultureInfo.InvariantCulture,
                                $"en 0.15Lm = {dist:0.#} cm por el espesor; se extiende {altura:0} cm arriba y abajo de la sección crítica (8.7.3.2.4.b)")));
                    }
                }
            }

            r.Avisos.Add(string.Create(CultureInfo.InvariantCulture,
                $"En {Nombre(d)}: no se termina más de la mitad del refuerzo de 8.7.3.2.4.a en una misma sección (8.7.3.2.4.c); se extiende {altura:0} cm arriba y abajo de la sección crítica."));
        }
    }

    private static void RevisarJuntas(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var alturas = muro.AlturasDeJuntas ?? muro.Tramos.Select(t => t.Desde).Distinct().ToList();
        var superficie = muro.JuntasUsadas;
        var sinNu = false;

        foreach (var (f, t) in ctx.Estaciones)
        {
            if (f.Ubicacion != UbicacionEnElTramo.Inferior || !alturas.Any(z => Math.Abs(z - f.Altura) <= 1.0))
            {
                continue;
            }

            foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
            {
                var corte = r.Cortantes.FirstOrDefault(c => c.Direccion == d && c.Combinacion == f.Combinacion && Math.Abs(c.Altura - f.Altura) < 1e-6 && c.Tramo == t.Nombre);

                if (corte is null)
                {
                    continue;
                }

                sinNu |= f.CompresionPermanente is null;
                r.Juntas.Add(CortanteDeMuros.Friccion(t.Seccion, d, superficie, f.Combinacion, f.Altura, corte.Ve, f.CompresionPermanente ?? 0.0)
                    with { Tramo = t.Nombre });
            }
        }

        foreach (var g in r.Juntas.GroupBy(j => (j.Altura, j.Direccion)))
        {
            var peor = g.MaxBy(j => j.VR > 0 ? j.Ve / j.VR : double.PositiveInfinity)!;
            r.Agregar(Revision.Resistencia($"Cortante por fricción en la junta a {Cm(g.Key.Altura)} cm, en {Nombre(g.Key.Direccion)}",
                ReglasDeMuros.Inciso("5.7.2.1 y tabla 5.7.2.3"), peor.Ve, peor.VR, "kg",
                string.Create(CultureInfo.InvariantCulture,
                    $"{peor.Combinacion}: μ = {peor.Mu:0.##}, Avf = {peor.Avf:0.##} cm² de la malla vertical, Nu = {peor.Nu:0} kg")));
        }

        if (sinNu)
        {
            r.Avisos.Add("En las juntas de colado se tomó Nu = 0 donde no se dio la compresión permanente (5.7.2.4).");
        }

        if (muro.Ductilidad == Ductilidad.Alta && r.Juntas.Count > 0)
        {
            r.Agregar(Condicion("Superficie de las juntas de construcción", "8.7.11.1", superficie != SuperficieDeJunta.Lisa,
                "en alta las superficies se preparan según la condición b) de la tabla 5.7.2.1 (rugosidades de 6 mm)"));
        }
    }

    private static void AvisosGenerales(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        r.Avisos.Add("No se revisan los efectos de esbeltez fuera del plano (6.5.4.1.1 con 3.3.5 o 6.5.8) ni las aberturas (6.5.5.1.1.2, 6.5.7.5).");

        if (muro.Ductilidad == Ductilidad.Alta)
        {
            r.Avisos.Add("8.7.3.2.3: el refuerzo longitudinal se desarrolla con 1.25fy donde puede fluir y no se traslapa en las regiones de borde a lo largo de " +
                         "hi (≤ 6 m) arriba y Ld abajo de la sección crítica; el refuerzo transversal de los bordes entra Ld (o 30 cm en zapatas) en el apoyo (8.7.7.4.j).");
        }
        else
        {
            r.Avisos.Add("6.5.7.1.4 y 6.5.7.1.5: el refuerzo de flexión se concentra en los extremos, en (0.25 − 0.1Hm/L)L ≤ 0.4Hm si Hm/L ≤ 1.2 o en 0.15L si Hm/L > 1.2.");
        }
    }

    /// <summary>La coordenada de la fibra extrema de la dirección y el sentido: la mayor x (signo +) o la menor.</summary>
    internal static double Extremo(IEnumerable<RectanguloEnPlanta> rects, DireccionDelMuro d, int signo)
    {
        var lista = rects.ToList();
        return d == DireccionDelMuro.X
            ? (signo > 0 ? lista.Max(r => r.X1) : lista.Min(r => r.X0))
            : (signo > 0 ? lista.Max(r => r.Y1) : lista.Min(r => r.Y0));
    }

    /// <summary>La profundidad desde la fibra extrema del lado cercano (o lejano) de un rectángulo, cm.</summary>
    internal static double Profundidad(RectanguloEnPlanta r, DireccionDelMuro d, int signo, double extremo, bool cercana)
    {
        var (a, b) = d == DireccionDelMuro.X ? (r.X0, r.X1) : (r.Y0, r.Y1);
        var cerca = signo > 0 ? extremo - b : a - extremo;
        var lejos = signo > 0 ? extremo - a : b - extremo;
        return cercana ? cerca : lejos;
    }

    /// <summary>La profundidad de un punto desde la fibra extrema, cm.</summary>
    internal static double Profundidad(double x, double y, DireccionDelMuro d, int signo, double extremo) =>
        d == DireccionDelMuro.X ? (signo > 0 ? extremo - x : x - extremo) : (signo > 0 ? extremo - y : y - extremo);

    /// <summary>La parte de un rectángulo hasta una profundidad desde la fibra extrema.</summary>
    internal static RectanguloEnPlanta Recortar(RectanguloEnPlanta r, DireccionDelMuro d, int signo, double extremo, double profundidad)
    {
        var limite = signo > 0 ? extremo - profundidad : extremo + profundidad;

        return d == DireccionDelMuro.X
            ? (signo > 0 ? r with { X0 = Math.Max(r.X0, limite) } : r with { X1 = Math.Min(r.X1, limite) })
            : (signo > 0 ? r with { Y0 = Math.Max(r.Y0, limite) } : r with { Y1 = Math.Min(r.Y1, limite) });
    }
}

/// <summary>
/// Lo que la revisión necesita de todo el muro a la vez: las estaciones con su tramo, las de la
/// sección crítica y las superficies de interacción ya calculadas.
/// </summary>
internal sealed class ContextoDeMuro
{
    private readonly Dictionary<SeccionArmada, SuperficieDeInteraccion> _superficies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, FuerzasDeMuro> _base = new();
    private readonly Dictionary<string, FuerzasDeMuro> _punta = new();

    /// <summary>Reparte las estaciones en sus tramos y encuentra las de la sección crítica.</summary>
    public ContextoDeMuro(MuroDeConcreto muro)
    {
        Muro = muro;
        Estaciones = muro.Fuerzas.Select(f => (F: f, T: muro.TramoDe(f)!)).Where(e => e.T is not null).ToList();
        var zc = muro.AlturaDeLaSeccionCritica;
        var criticas = muro.Fuerzas.Where(f => Math.Abs(f.Altura - zc) <= 1.0).ToList();

        if (criticas.Count == 0 && muro.Fuerzas.Count > 0)
        {
            var menor = muro.Fuerzas.Where(f => f.Altura >= zc - 1.0).Select(f => f.Altura).DefaultIfEmpty(muro.Fuerzas.Min(f => f.Altura)).Min();
            criticas = muro.Fuerzas.Where(f => Math.Abs(f.Altura - menor) <= 1.0).ToList();
            Avisos.Add($"No hay fuerzas en la sección crítica (a {zc:0} cm): se usaron las de {menor:0} cm para Ωv, la altura crítica y los elementos de borde.");
        }

        Criticas = criticas;
        TramoCritico = muro.Tramos.FirstOrDefault(t => zc >= t.Desde - 1e-6 && zc < t.Hasta - 1e-6) ?? muro.Tramos[0];

        foreach (var f in criticas)
        {
            if (!_base.TryGetValue(f.Combinacion, out var b) || Math.Abs(f.M3) + Math.Abs(f.M2) > Math.Abs(b.M3) + Math.Abs(b.M2))
            {
                _base[f.Combinacion] = f;
            }
        }

        foreach (var f in muro.Fuerzas)
        {
            if (!_punta.TryGetValue(f.Combinacion, out var p) || f.Altura > p.Altura)
            {
                _punta[f.Combinacion] = f;
            }
        }

        if (muro.Fuerzas.Count == 0)
        {
            Avisos.Add("El muro no tiene fuerzas: solo se revisan los límites que no dependen de ellas.");
        }
    }

    /// <summary>El muro.</summary>
    public MuroDeConcreto Muro { get; }

    /// <summary>Cada estación con el tramo al que pertenece.</summary>
    public List<(FuerzasDeMuro F, TramoDeMuro T)> Estaciones { get; }

    /// <summary>Las estaciones de la sección crítica (o, si no hay, las más bajas).</summary>
    public IReadOnlyList<FuerzasDeMuro> Criticas { get; }

    /// <summary>El tramo que contiene la sección crítica.</summary>
    public TramoDeMuro TramoCritico { get; }

    /// <summary>Lo que hay que avisar de las fuerzas.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>Las estaciones de un tramo (por su nombre y su base: el diseño cambia la sección del tramo, no sus fuerzas).</summary>
    public IEnumerable<FuerzasDeMuro> EstacionesDe(TramoDeMuro t) =>
        Estaciones.Where(e => e.T.Nombre == t.Nombre && Math.Abs(e.T.Desde - t.Desde) < 1e-6).Select(e => e.F);

    /// <summary>La sección armada efectiva de un tramo para la flexión en d a la altura z (6.5.5.1.1.3, 8.7.6.2).</summary>
    public SeccionArmada Armada(TramoDeMuro t, DireccionDelMuro d, double z) =>
        t.Seccion.ArmadaEfectiva(d, Math.Max(0, Muro.AlturaTotal - z), Muro.DistanciaAlAlmaVecina);

    /// <summary>La superficie de interacción de una sección armada, calculada una sola vez.</summary>
    public SuperficieDeInteraccion Superficie(SeccionArmada a)
    {
        if (!_superficies.TryGetValue(a, out var s))
        {
            s = a.Superficie(Muro.Meridianos);
            _superficies[a] = s;
        }

        return s;
    }

    /// <summary>
    /// Los momentos de diseño de una estación con 6.5.4.2.2: en muros con Hm/L ≥ 2, el de la base
    /// a lo largo de Hcr = el mayor de L y Mu/4Vu, y arriba una recta paralela a la que une los
    /// momentos de la base y de la punta. Se usa el mayor del análisis y del diagrama desplazado.
    /// </summary>
    public (double M2, double M3) MomentosDeDiseno(FuerzasDeMuro f, TramoDeMuro t)
    {
        var zc = Muro.AlturaDeLaSeccionCritica;

        if (f.Altura <= zc + 1.0 || !_base.TryGetValue(f.Combinacion, out var b))
        {
            return (f.M2, f.M3);
        }

        var punta = _punta.GetValueOrDefault(f.Combinacion);
        var hmsc = Muro.Hmsc;

        double Desplazado(DireccionDelMuro d)
        {
            var actual = f.Momento(d);
            var l = t.Seccion.Longitud(d);

            if (l <= 0 || Muro.AlturaTotal / l < 2.0)
            {
                return actual;
            }

            var mb = b.Momento(d);
            var mt = punta is not null && punta.Altura >= Muro.AlturaTotal - 1.0 ? punta.Momento(d) : 0.0;
            var hcr = ReglasDeMuros.AlturaCritica(l, mb, b.Cortante(d));
            var z = f.Altura - zc;
            var m = z <= hcr ? mb : mb + ((mt - mb) * (z - hcr) / hmsc);

            if (m * mb < 0)
            {
                m = 0;
            }

            return Math.Abs(m) > Math.Abs(actual) ? m : actual;
        }

        return (Desplazado(DireccionDelMuro.Y), Desplazado(DireccionDelMuro.X));
    }
}
