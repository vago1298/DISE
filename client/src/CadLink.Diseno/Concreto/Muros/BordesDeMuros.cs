using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Sismo;

namespace CadLink.Diseno.Concreto.Muros;

// ============================================================================
//  ELEMENTOS DE BORDE DE LOS MUROS (NTC-Concreto 2023, 8.7.7, 7.5.3.1, 6.5.3.3, 6.5.3.4, 6.5.7.4)
//
//  CUÁNDO SE REQUIEREN, en cada dirección y en cada extremo (el que comprime M3 > 0 o M3 < 0):
//    - POR DESPLAZAMIENTOS (8.7.7.2), en muros con Hmsc/Lm ≥ 2 continuos desde la base y con una
//      sola sección crítica: si 1.5δu/Hmsc ≥ Lm/(600c) (ec. 8.7.7.2.a), con δu/Hmsc ≥ 0.005. c es la
//      mayor profundidad del eje neutro de las combinaciones con sismo en la sección crítica, con
//      la resistencia nominal y el eje neutro perpendicular a la dirección del desplazamiento (el
//      análisis de secciones del módulo de columnas, εcu = 0.003). δu es el desplazamiento del
//      análisis con el espectro reducido y su factor de carga por Q·R' (NTC-Sismo 1.7, con
//      Distorsiones.Inelastico): sustituye al 0.75R o 0.85R de la E.030 del programa original. El
//      elemento sube y baja de la sección crítica el mayor de Lm y Mu/4Vu (8.7.7.2.b.1).
//    - POR ESFUERZOS (8.7.7.3), en los demás muros: donde la fibra extrema a compresión pasa de
//      0.2f'c con la sección bruta elástica (con su producto de inercia en T, L y C); se puede
//      descontinuar donde baja de 0.15f'c.
//    - En media se evalúan igual (7.5.3.1.1). En baja no se piden si el muro es parte de un sistema
//      dual con el refuerzo de 6.5.7.4.2 (6.5.3.3); en un sistema de muros, se aplica 7.5.3.1.
//
//  CÓMO SE REVISAN si se requieren (8.7.7.4): la longitud desde la fibra extrema, el mayor de
//  c − 0.1Lm y c/2 (a), confinada de hecho por elementos con estribos; con patín, todo su ancho
//  efectivo y 30 cm dentro del alma (d); el ancho (b, c y 8.7.7.2.b.2 o .3); estribos y grapas de
//  8.4.5.2, separación (e y tabla 8.7.7.5.b, o 7.5.3.1.2 en media), hx y la relación de aspecto de
//  los estribos (f), Ash (tabla 8.7.7.4.g), las grapas del alma (i) y el anclaje de la malla
//  horizontal en el núcleo (k).
//
//  CUÁNDO BASTA UN BORDE NO ESPECIAL (8.7.7.5): si no se requiere elemento de borde, las
//  horizontales llevan dobleces en la orilla salvo con Vu < 0.27√f'c·Acv (a), y si la cuantía de
//  la orilla pasa de 28/fy se confina con 8.4.5.2 a la separación de la tabla 8.7.7.5.b (b), o la
//  de la tabla 7.5.3.1.3 en media (y la 6.5.3.4 en baja).
//
//  Del programa original se tomó la idea de revisar cada extremo con su propia combinación
//  crítica, el criterio por esfuerzos con el producto de inercia y los estribos encadenados con
//  grapas donde hace falta para hx. Se quitaron la curva M-φ para leer c (la NTC lee c del
//  análisis por compatibilidad), el factor 1.5 como «criterio del proyecto» (aquí es el de la ec.
//  8.7.7.2.a), el δu de la E.030 y los límites de la E.060 21.9.7.
//
//  Adaptado de motor/muros/diseno.py (DisenoMuro.bordes, verificar_transversal,
//  disposicion_estribos, tramos_estribos y anclaje_horizontal) de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la
//  NTC-Concreto 2023.
// ============================================================================

/// <summary>Con qué criterio se decide si un extremo requiere elemento de borde.</summary>
public enum MetodoDeBordes
{
    /// <summary>Por desplazamientos (8.7.7.2).</summary>
    Desplazamientos,

    /// <summary>Por esfuerzos en la fibra extrema (8.7.7.3).</summary>
    Esfuerzos,

    /// <summary>No se evalúan: muro de ductilidad baja en un sistema dual (6.5.3.3).</summary>
    NoSeRequieren
}

/// <summary>
/// El arreglo del refuerzo transversal de un elemento de borde: núcleo, ramas en cada dirección,
/// hx y la geometría de los estribos encadenados.
/// </summary>
/// <param name="LargoEnX">El lado mayor es el de x.</param>
/// <param name="BcLargo">El núcleo medido a lo largo del lado mayor, a los paños exteriores de los estribos, cm.</param>
/// <param name="BcCorto">El núcleo a lo largo del lado menor, cm.</param>
/// <param name="Ag">Área del elemento de borde, cm².</param>
/// <param name="Ach">Área de su núcleo, cm².</param>
/// <param name="RamasParalelasAlCorto">Ramas paralelas al lado menor (confinan BcLargo): 2 por estribo más las grapas.</param>
/// <param name="RamasParalelasAlLargo">Ramas paralelas al lado mayor (confinan BcCorto): 2 más las grapas.</param>
/// <param name="Hx">La mayor separación entre barras soportadas lateralmente, cm.</param>
/// <param name="RelacionDeAspecto">El mayor largo/ancho de los estribos.</param>
/// <param name="Traslape">El menor traslape entre estribos vecinos, cm (infinito con un solo estribo).</param>
/// <param name="BarrasSinSoporte">Barras del perímetro que no quedan en esquina de estribo ni en grapa.</param>
public sealed record ArregloDeBorde(
    bool LargoEnX, double BcLargo, double BcCorto, double Ag, double Ach, int RamasParalelasAlCorto, int RamasParalelasAlLargo,
    double Hx, double RelacionDeAspecto, double Traslape, int BarrasSinSoporte)
{
    /// <summary>Calcula el arreglo de un elemento de borde.</summary>
    public static ArregloDeBorde De(ElementoDeBorde b, double recubrimiento)
    {
        var largoEnX = b.LargoEnX;
        var nL = Math.Max(2, largoEnX ? b.BarrasEnX : b.BarrasEnY);
        var nC = Math.Max(2, largoEnX ? b.BarrasEnY : b.BarrasEnX);
        var gC = Math.Clamp(largoEnX ? b.GrapasEnY : b.GrapasEnX, 0, Math.Max(0, nL - 2));
        var gL = Math.Clamp(largoEnX ? b.GrapasEnX : b.GrapasEnY, 0, Math.Max(0, nC - 2));
        var ladoL = b.Zona.LadoMayor;
        var ladoC = b.Zona.LadoMenor;
        var db = b.VarillaLongitudinal.DiametroCm;
        var de = b.ConEstribos ? b.Estribo.DiametroCm : 0.0;
        var inset = recubrimiento + de + (db / 2);
        var cols = SeccionDeMuro.Repartir(inset, ladoL - inset, nL);
        var filas = SeccionDeMuro.Repartir(inset, ladoC - inset, nC);

        if (!b.ConEstribos)
        {
            return new ArregloDeBorde(largoEnX, ladoL - (2 * recubrimiento), ladoC - (2 * recubrimiento), ladoL * ladoC,
                (ladoL - (2 * recubrimiento)) * (ladoC - (2 * recubrimiento)), 0, 0, double.PositiveInfinity, 0, double.PositiveInfinity,
                (2 * nL) + (2 * (nC - 2)));
        }

        var k = Math.Clamp(b.EstribosCerrados, 1, nL - 1);
        var rangos = Tramos(nL, k);
        var soportadas = new SortedSet<int>(rangos.SelectMany(t => new[] { t.Inicio, t.Fin }));

        for (var g = 0; g < gC; g++)
        {
            var libres = Enumerable.Range(1, nL - 2).Where(i => !soportadas.Contains(i)).ToList();

            if (libres.Count == 0)
            {
                break;
            }

            // La que parte el mayor vano: la que queda más lejos de su vecina soportada más cercana.
            var mejor = libres.MaxBy(i =>
            {
                var antes = soportadas.Where(j => j < i).DefaultIfEmpty(0).Max();
                var despues = soportadas.Where(j => j > i).DefaultIfEmpty(nL - 1).Min();
                return Math.Min(cols[i] - cols[antes], cols[despues] - cols[i]);
            });
            soportadas.Add(mejor);
        }

        var hxL = 0.0;
        var lista = soportadas.ToList();

        for (var i = 0; i + 1 < lista.Count; i++)
        {
            hxL = Math.Max(hxL, cols[lista[i + 1]] - cols[lista[i]]);
        }

        // Filas: las de las caras van en los estribos; las intermedias, en grapas paralelas al lado mayor.
        var filasSoportadas = new SortedSet<int> { 0, nC - 1 };

        foreach (var i in ReglasDeColumnas.IntermediasSoportadas(nC - 2, gL))
        {
            filasSoportadas.Add(i + 1);
        }

        var hxC = 0.0;
        var lf = filasSoportadas.ToList();

        for (var i = 0; i + 1 < lf.Count; i++)
        {
            hxC = Math.Max(hxC, filas[lf[i + 1]] - filas[lf[i]]);
        }

        var ancho = filas[^1] - filas[0] + db + de;
        var aspecto = rangos.Max(t => (cols[t.Fin] - cols[t.Inicio] + db + de) / ancho);
        var traslape = double.PositiveInfinity;

        for (var h = 0; h + 1 < rangos.Count; h++)
        {
            traslape = Math.Min(traslape, cols[rangos[h].Fin] - cols[rangos[h + 1].Inicio] + db + de);
        }

        // Sin soporte: columnas intermedias sin grapa (dos barras cada una, una por cara) y filas
        // intermedias sin grapa (dos barras, una en cada columna extrema).
        var sinSoporte = (2 * (nL - soportadas.Count)) + (2 * (nC - filasSoportadas.Count));
        var bcL = ladoL - (2 * recubrimiento);
        var bcC = ladoC - (2 * recubrimiento);
        return new ArregloDeBorde(largoEnX, bcL, bcC, ladoL * ladoC, bcL * bcC, (2 * k) + gC, 2 + gL, Math.Max(hxL, hxC), aspecto,
            traslape, sinSoporte);
    }

    /// <summary>
    /// k estribos encadenados de la primera a la última de n columnas: cada uno se traslapa con el
    /// siguiente en un vano y los vanos se reparten por igual.
    /// </summary>
    internal static List<(int Inicio, int Fin)> Tramos(int n, int k)
    {
        var vanos = n + k - 2;
        var basico = vanos / k;
        var resto = vanos % k;
        var salida = new List<(int, int)>();
        var i = 0;

        for (var h = 0; h < k; h++)
        {
            var j = Math.Min(n - 1, i + basico + (h < resto ? 1 : 0));
            salida.Add((i, j));
            i = j - 1;
        }

        return salida;
    }
}

/// <summary>El elemento de borde de un extremo de un tramo en una dirección: si se requiere y lo que hay.</summary>
/// <param name="Tramo">El tramo.</param>
/// <param name="Direccion">La dirección de la flexión (X: el momento M3).</param>
/// <param name="Sentido">+1: el extremo +x (o +y) en compresión; −1: el −x.</param>
/// <param name="Metodo">El criterio con que se decidió.</param>
/// <param name="Requerido">Se requiere elemento de borde.</param>
/// <param name="Combinacion">La combinación que da la mayor c.</param>
/// <param name="C">La mayor profundidad del eje neutro, cm.</param>
/// <param name="CLimite">Lm/(600·1.5δu/Hmsc) de la ec. 8.7.7.2.a (infinito con el criterio por esfuerzos), cm.</param>
/// <param name="DeltaUEntreHmsc">δu/Hmsc que se usó (al menos 0.005).</param>
/// <param name="Esfuerzo">El mayor esfuerzo de compresión elástico en la fibra extrema, kg/cm².</param>
/// <param name="LongitudRequerida">El mayor de c − 0.1Lm y c/2 (8.7.7.4.a), cm.</param>
/// <param name="ProfundidadConfinada">Hasta qué profundidad desde la fibra extrema hay elementos con estribos sin huecos, cm.</param>
/// <param name="AlturaRequerida">Lo que sube y baja de la sección crítica: el mayor de Lm y Mu/4Vu (8.7.7.2.b.1), cm.</param>
/// <param name="Ancho">El ancho medio de la zona de compresión sobre la longitud requerida (con el patín), cm.</param>
/// <param name="Elementos">Los índices de los elementos de borde de ese extremo.</param>
public sealed record BordeDeMuro(
    string Tramo, DireccionDelMuro Direccion, int Sentido, MetodoDeBordes Metodo, bool Requerido, string Combinacion, double C,
    double CLimite, double DeltaUEntreHmsc, double Esfuerzo, double LongitudRequerida, double ProfundidadConfinada, double AlturaRequerida,
    double Ancho, IReadOnlyList<int> Elementos)
{
    /// <summary>El extremo como se dice en la memoria: «+x», «−y».</summary>
    public string Extremo => (Sentido > 0 ? "+" : "−") + (Direccion == DireccionDelMuro.X ? "x" : "y");
}

/// <summary>La revisión de los elementos de borde de un muro.</summary>
internal static class BordesDeMuros
{
    private const double Holgura = 1e-6;

    internal static void Revisar(ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var duc = muro.Ductilidad;
        var zc = muro.AlturaDeLaSeccionCritica;
        var dualBaja = duc == Ductilidad.Baja && muro.SistemaDual;
        var critico = ctx.TramoCritico;
        var esquinas = false;

        foreach (var d in new[] { DireccionDelMuro.X, DireccionDelMuro.Y })
        {
            if (critico.Seccion.PanosParalelos(d).Count == 0)
            {
                continue;
            }

            var lm = critico.Seccion.Longitud(d);
            var metodo = dualBaja ? MetodoDeBordes.NoSeRequieren
                : muro.Hmsc / lm >= 2.0 && muro.ContinuoDesdeLaBase && muro.UnaSeccionCritica ? MetodoDeBordes.Desplazamientos
                : MetodoDeBordes.Esfuerzos;
            var (relacion, deltaU) = DeltaU(ctx, d, r);
            var cLimite = metodo == MetodoDeBordes.Desplazamientos ? ReglasDeMuros.ProfundidadLimite(lm, relacion) : double.PositiveInfinity;

            foreach (var signo in new[] { 1, -1 })
            {
                var theta = Theta(d, signo);
                var sismicas = ctx.Criticas.Where(f => f.ConSismo).ToList();
                var criticas = Filtrar(sismicas, d, signo);
                var armC = ctx.Armada(critico, d, zc);
                var (cCrit, combCrit) = MayorC(criticas.Select(f => (f, armC)), theta);
                var hext = criticas.Select(f => ReglasDeMuros.AlturaCritica(lm, f.Momento(d), f.Cortante(d))).DefaultIfEmpty(lm).Max();
                var porDesplazamiento = metodo == MetodoDeBordes.Desplazamientos && criticas.Count > 0 && cCrit >= cLimite - Holgura;
                var anterior = false;

                foreach (var t in muro.Tramos.OrderBy(t => t.Desde))
                {
                    var s = t.Seccion;

                    if (s.PanosParalelos(d).Count == 0)
                    {
                        continue;
                    }

                    var estaciones = ctx.EstacionesDe(t).ToList();
                    var conSismo = estaciones.Where(f => f.ConSismo).ToList();
                    var sentido = Filtrar(conSismo.Count > 0 ? conSismo : estaciones, d, signo);
                    var (cT, combT) = MayorC(sentido.Select(f => (f, ctx.Armada(t, d, f.Altura))), theta);

                    // En el tramo de la sección crítica, y en los que no traen fuerzas propias, rige la c
                    // de la sección crítica si es mayor.
                    if ((ReferenceEquals(t, critico) || sentido.Count == 0) && cCrit > cT)
                    {
                        (cT, combT) = (cCrit, combCrit);
                    }

                    var sigma = conSismo.Select(f => Esfuerzo(ctx, t, f, d, signo)).DefaultIfEmpty(0).Max();
                    var fc = s.Concreto.Fc;
                    var requerido = metodo switch
                    {
                        MetodoDeBordes.Desplazamientos => porDesplazamiento && t.Toca(zc - hext, zc + hext),
                        MetodoDeBordes.Esfuerzos => sigma >= ReglasDeMuros.EsfuerzoQueRequiereBorde(fc) - Holgura
                                                    || (anterior && sigma >= ReglasDeMuros.EsfuerzoParaDescontinuar(fc) - Holgura),
                        _ => false
                    };
                    anterior = requerido;

                    var lmT = s.Longitud(d);
                    var lreq = ReglasDeMuros.LongitudDeBorde(cT, lmT);
                    var rects = Rectangulos(ctx.Armada(t, d, t.Desde).Forma);
                    var extremo = RevisionDeMurosDeConcreto.Extremo(rects, d, signo);
                    var zonas = s.Bordes.Where(b => b.ConEstribos).Select(b => b.Zona).ToList();
                    var provista = ProfundidadConfinada(rects, zonas, d, signo, extremo);
                    var ancho = lreq > 0 ? AreaHasta(rects, d, signo, extremo, lreq) / lreq : 0.0;
                    var deEseExtremo = Enumerable.Range(0, s.Bordes.Count)
                        .Where(i => RevisionDeMurosDeConcreto.Profundidad(s.Bordes[i].Zona, d, signo, extremo, cercana: true) <= Math.Max(lreq, 1.0))
                        .ToList();
                    var borde = new BordeDeMuro(t.Nombre, d, signo, metodo, requerido, combT, cT, cLimite, relacion, sigma, lreq, provista,
                        hext, ancho, deEseExtremo);
                    r.Bordes.Add(borde);

                    var nombre = $"extremo {borde.Extremo}, tramo «{t.Nombre}»";

                    if (metodo == MetodoDeBordes.NoSeRequieren)
                    {
                        RevisarOrillaDual(r, t, d, signo, extremo, nombre);
                        continue;
                    }

                    // Por qué sí o por qué no: va en los avisos y en la nota de la longitud; la
                    // pregunta en sí no es una revisión que pueda fallar.
                    var motivo = metodo == MetodoDeBordes.Desplazamientos
                        ? string.Create(CultureInfo.InvariantCulture,
                            $"c = {cT:0.#} cm {(cT >= cLimite - Holgura ? "≥" : "<")} Lm/(600·1.5δu/Hmsc) = {cLimite:0.#} cm con δu/Hmsc = {relacion:0.#####}" +
                            $"{(deltaU is double du ? $" (δu = {du:0.##} cm)" : " (el mínimo)")} (8.7.7.2.a); el elemento sube y baja {hext:0} cm de la sección crítica (8.7.7.2.b.1)")
                        : string.Create(CultureInfo.InvariantCulture,
                            $"σ = {sigma:0.#} kg/cm² en la fibra extrema contra 0.2f'c = {ReglasDeMuros.EsfuerzoQueRequiereBorde(fc):0.#} (8.7.7.3)");

                    if (requerido)
                    {
                        r.Avisos.Add($"{char.ToUpper(nombre[0])}{nombre[1..]}: requiere elemento de borde: {motivo}.");
                        RevisarBordeEspecial(ctx, r, t, d, signo, borde, rects, extremo, relacion, metodo, zc, hext, nombre, motivo);
                    }
                    else
                    {
                        esquinas |= RevisarOrilla(ctx, r, t, d, signo, borde, rects, extremo, zc, hext, nombre);
                    }
                }
            }
        }

        if (esquinas)
        {
            r.Avisos.Add("8.7.7.5.c: en las esquinas donde se cruzan alma y patín, el refuerzo transversal entra en el alma y en el patín al menos el espesor del patín.");
        }
    }

    /// <summary>δu/Hmsc de la dirección (al menos 0.005) y δu, si se dio el desplazamiento (NTC-Sismo 1.7).</summary>
    private static (double Relacion, double? DeltaU) DeltaU(ContextoDeMuro ctx, DireccionDelMuro d, ResultadoDeMuroDeConcreto r)
    {
        var muro = ctx.Muro;
        var delta = d == DireccionDelMuro.X ? muro.DesplazamientoX : muro.DesplazamientoY;

        if (delta is not double dl)
        {
            r.Avisos.Add($"Sin el desplazamiento de la punta en {RevisionDeMurosDeConcreto.Nombre(d)} se usa δu/Hmsc = 0.005, el mínimo de 8.7.7.2.a.");
            return (0.005, null);
        }

        var q = muro.Q ?? FactoresSismicos.Concreto(SistemaDeConcreto.Muros, muro.Ductilidad)?.Q ?? 2.0;
        var rp = muro.RPrima ?? SobreResistencia.R0(q);

        if (muro.Q is null || muro.RPrima is null)
        {
            r.Avisos.Add(string.Create(CultureInfo.InvariantCulture,
                $"δu en {RevisionDeMurosDeConcreto.Nombre(d)} con Q = {q:0.##} y R' = {rp:0.##} supuestos (sistema de muros de la tabla 4.3.1 y R0 de NTC-Sismo 3.3): conviene darlos."));
        }

        var du = Distorsiones.Inelastico(Math.Abs(dl), q, rp);
        return (Math.Max(0.005, du / muro.Hmsc), du);
    }

    private static double Theta(DireccionDelMuro d, int signo) =>
        d == DireccionDelMuro.X ? (signo > 0 ? 0.0 : Math.PI) : (signo > 0 ? Math.PI / 2 : 3 * Math.PI / 2);

    /// <summary>Las estaciones cuyo momento en el plano comprime ese extremo; si ninguna, todas (el sismo se invierte).</summary>
    private static List<FuerzasDeMuro> Filtrar(IEnumerable<FuerzasDeMuro> fuerzas, DireccionDelMuro d, int signo)
    {
        var lista = fuerzas.ToList();
        var sismo = lista.Where(f => f.ConSismo).ToList();
        var base0 = sismo.Count > 0 ? sismo : lista;
        var del = base0.Where(f => f.Momento(d) * signo > 0).ToList();
        return del.Count > 0 ? del : base0;
    }

    /// <summary>La mayor c de las estaciones con la resistencia nominal y el eje neutro de inclinación θ (3.6.1).</summary>
    private static (double C, string Combinacion) MayorC(IEnumerable<(FuerzasDeMuro F, SeccionArmada A)> estaciones, double theta)
    {
        var mayor = 0.0;
        var comb = string.Empty;

        foreach (var (f, a) in estaciones)
        {
            var e = a.EstadoConCarga(theta, f.P);
            var peralte = a.Forma.Peralte(Math.Cos(theta), Math.Sin(theta));
            var c = e is null ? (f.P > 0 ? peralte : 0.0) : Math.Min(e.C, peralte / a.Concreto.Beta1);

            if (c > mayor)
            {
                (mayor, comb) = (c, f.Combinacion);
            }
        }

        return (mayor, comb);
    }

    /// <summary>
    /// El mayor esfuerzo elástico de compresión en la fibra extrema de ese extremo (8.7.7.3): sección
    /// bruta efectiva, flexión biaxial con su producto de inercia y los momentos de diseño, kg/cm².
    /// </summary>
    private static double Esfuerzo(ContextoDeMuro ctx, TramoDeMuro t, FuerzasDeMuro f, DireccionDelMuro d, int signo)
    {
        var a = ctx.Armada(t, d, f.Altura);
        var forma = a.Forma;
        var (m2, m3) = ctx.MomentosDeDiseno(f, t);
        var cen = forma.Centroide;

        // Los momentos vienen respecto del centroide de la sección completa; se pasan al de la efectiva.
        var mx = m2 - (f.P * (cen.Y - a.Referencia.Y));
        var my = m3 - (f.P * (cen.X - a.Referencia.X));
        var i = forma.InerciasCentroidales;
        var det = (i.Ixx * i.Iyy) - (i.Ixy * i.Ixy);

        if (det <= 0)
        {
            return f.P / forma.Area;
        }

        var ka = ((my * i.Ixx) - (mx * i.Ixy)) / det;
        var kb = ((mx * i.Iyy) - (my * i.Ixy)) / det;
        var rects = Rectangulos(forma);
        var extremo = RevisionDeMurosDeConcreto.Extremo(rects, d, signo);
        var mayor = double.NegativeInfinity;

        foreach (var r in rects)
        {
            foreach (var (x, y) in new[] { (r.X0, r.Y0), (r.X1, r.Y0), (r.X1, r.Y1), (r.X0, r.Y1) })
            {
                if (RevisionDeMurosDeConcreto.Profundidad(x, y, d, signo, extremo) > Holgura)
                {
                    continue;
                }

                mayor = Math.Max(mayor, (f.P / forma.Area) + (ka * (x - cen.X)) + (kb * (y - cen.Y)));
            }
        }

        return double.IsFinite(mayor) ? mayor : f.P / forma.Area;
    }

    private static void RevisarBordeEspecial(
        ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r, TramoDeMuro t, DireccionDelMuro d, int signo, BordeDeMuro borde,
        List<RectanguloEnPlanta> rects, double extremo, double relacion, MetodoDeBordes metodo, double zc, double hext, string nombre, string motivo)
    {
        var muro = ctx.Muro;
        var s = t.Seccion;
        var c = s.Concreto;
        var duc = muro.Ductilidad;
        var lreq = borde.LongitudRequerida;
        var zonas = s.Bordes.Where(b => b.ConEstribos).Select(b => b.Zona).ToList();

        // a) La longitud horizontal confinada.
        r.Agregar(Revision.Minimo($"Longitud del elemento de borde, {nombre}", ReglasDeMuros.Inciso("8.7.7.4.a"), borde.ProfundidadConfinada, lreq, "cm",
            string.Create(CultureInfo.InvariantCulture,
                $"el mayor de c − 0.1Lm y c/2 con c = {borde.C:0.#} cm ({borde.Combinacion}); hasta ahí todo el concreto (con el ancho efectivo del patín) va dentro de estribos. Se requiere porque {motivo}")));

        // d) Con patín en ese extremo: 30 cm dentro del alma.
        var patin = Patin(s, rects, d, signo, extremo);

        if (patin is { } pt)
        {
            var hueco = AreaSinConfinar(rects, zonas, d, signo, extremo, pt.Espesor + 30.0, pt.Almas);
            r.Agregar(Revision.Maximo($"El elemento de borde entra 30 cm en el alma, {nombre}", ReglasDeMuros.Inciso("8.7.7.4.d"), hueco, 0, "cm²",
                string.Create(CultureInfo.InvariantCulture, $"área del alma sin confinar hasta {pt.Espesor + 30.0:0.#} cm de la fibra extrema")));
        }

        // b), c) y 8.7.7.2.b: el ancho.
        if (muro.AlturaLibre > 0)
        {
            r.Agregar(Revision.Minimo($"Ancho de la zona de compresión, {nombre}", ReglasDeMuros.Inciso("8.7.7.4.b"), borde.Ancho, muro.AlturaLibre / 16, "cm",
                "b ≥ H/16 sobre la longitud del elemento de borde, con el patín si lo hay"));
        }

        var lmT = s.Longitud(d);

        if (muro.AlturaTotal / lmT >= 2.0 && muro.ContinuoDesdeLaBase && muro.UnaSeccionCritica && borde.C / lmT >= 3.0 / 8.0)
        {
            r.Agregar(Revision.Minimo($"Ancho mínimo con c/Lm ≥ 3/8, {nombre}", ReglasDeMuros.Inciso("8.7.7.4.c"), borde.Ancho, 30.0, "cm",
                string.Create(CultureInfo.InvariantCulture, $"c/Lm = {borde.C / lmT:0.###}")));
        }

        var anchoC = borde.C > 0 ? AreaHasta(rects, d, signo, extremo, borde.C) / borde.C : borde.Ancho;
        var porEstabilidad = ReglasDeMuros.AnchoPorEstabilidad(lmT, borde.C);
        double? deltaC = null;

        if (metodo == MetodoDeBordes.Desplazamientos)
        {
            var ve = r.Cortantes.Where(x => x.Direccion == d && ctx.Criticas.Any(f => f.Combinacion == x.Combinacion && Math.Abs(f.Altura - x.Altura) < 1e-6))
                .Select(x => x.Ve).DefaultIfEmpty(0).Max();
            deltaC = ReglasDeMuros.DistorsionDeCapacidad(lmT, anchoC, borde.C, ve, c, s.Acv(d));

            if (anchoC >= porEstabilidad - Holgura)
            {
                r.Agregar(Revision.Minimo($"Ancho por estabilidad b ≥ √(Lm·c/40), {nombre}", ReglasDeMuros.Inciso("8.7.7.2.b.2"), anchoC, porEstabilidad, "cm"));
            }
            else
            {
                r.Agregar(Revision.Minimo($"Capacidad de distorsión δc/Hmsc ≥ 1.5δu/Hmsc, {nombre}", ReglasDeMuros.Inciso("8.7.7.2.b.3 y ec. 8.7.7.2.b"),
                    deltaC.Value, 1.5 * relacion, "",
                    string.Create(CultureInfo.InvariantCulture, $"b = {anchoC:0.#} cm < √(Lm·c/40) = {porEstabilidad:0.#} cm; δc/Hmsc no menor que 0.015")));
            }

            // i) Si δc < 2δu, las verticales del alma van soportadas con grapas a no más de 30 cm.
            if (deltaC.Value < 2 * relacion)
            {
                foreach (var i in s.PanosParalelos(d))
                {
                    var m = s.Panos[i].Malla;
                    r.AlmasConGrapas.Add((t.Nombre, i));
                    r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Grapas en las verticales del alma, paño «{s.Panos[i].Nombre}», {nombre}", "8.7.7.4.i",
                        m.ConGrapas && m.SeparacionDeGrapas <= 30.0 + Holgura,
                        string.Create(CultureInfo.InvariantCulture, $"δc/Hmsc = {deltaC.Value:0.####} < 2δu/Hmsc = {2 * relacion:0.####}: grapas de 135° a 30 cm o menos")));
                }
            }
        }

        // h) El concreto del sistema de piso.
        if (muro.ConcretoDelPiso > 0)
        {
            r.Agregar(Revision.Minimo($"f'c del piso en el elemento de borde, {nombre}", ReglasDeMuros.Inciso("8.7.7.4.h"), muro.ConcretoDelPiso, 0.7 * c.Fc, "kg/cm²"));
        }

        // e), f), g) y k) en cada elemento con estribos de la zona requerida.
        var zonaCritica = t.Toca(zc - hext, zc + hext);
        // 8.7.7.4.f: no se piden estribos sobrepuestos con b ≥ √(Lm·c/40) y δu/Hmsc ≤ 0.012 (1), ni
        // con un patín perpendicular de ancho al menos bw y espesor al menos bw/2 (2).
        var bw = s.PanosParalelos(d).Select(i => s.Panos[i].Espesor).DefaultIfEmpty(0).Min();
        var exento = (anchoC >= porEstabilidad - Holgura && relacion <= 0.012) || (patin is { } q && q.Espesor >= (bw / 2) - Holgura);
        var usados = borde.Elementos.Where(i => s.Bordes[i].ConEstribos && RevisionDeMurosDeConcreto.Profundidad(s.Bordes[i].Zona, d, signo, extremo, cercana: true) < lreq).ToList();

        foreach (var i in usados)
        {
            RevisarTransversal(r, s, i, duc, zonaCritica, especial: true, exento, $"elemento «{s.Bordes[i].Nombre}», {nombre}");
            RevisarAnclaje(r, s, i, d, $"elemento «{s.Bordes[i].Nombre}», {nombre}");
        }

        if (usados.Count == 0)
        {
            r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Refuerzo transversal del elemento de borde, {nombre}", "8.7.7.4.e y g", false,
                "se requiere elemento de borde y no hay estribos en ese extremo"));
        }

        // l) Traslapes de las horizontales.
        if (muro.AlturaTotal / lmT >= 2.0)
        {
            var ve = r.Cortantes.Where(x => x.Direccion == d && x.Tramo == t.Nombre).Select(x => x.Ve).DefaultIfEmpty(0).Max();

            if (ve > ReglasDeMuros.CortanteQueConfinaTraslapes(c, s.Acv(d)))
            {
                r.Avisos.Add($"{nombre}: Ve > 1.0√f'c·Acv: los traslapes de las horizontales del alma se confinan con estribos o grapas a 30 cm o menos (8.7.7.4.l).");
            }
        }
    }

    /// <summary>La orilla donde no se requiere elemento de borde (8.7.7.5, 7.5.3.1.3, 6.5.3.4, 6.5.7.4.1). Devuelve si tiene esquina con patín.</summary>
    private static bool RevisarOrilla(
        ContextoDeMuro ctx, ResultadoDeMuroDeConcreto r, TramoDeMuro t, DireccionDelMuro d, int signo, BordeDeMuro borde,
        List<RectanguloEnPlanta> rects, double extremo, double zc, double hext, string nombre)
    {
        var muro = ctx.Muro;
        var s = t.Seccion;
        var c = s.Concreto;
        var duc = muro.Ductilidad;
        var acv = s.Acv(d);
        var ve = r.Cortantes.Where(x => x.Direccion == d && x.Tramo == t.Nombre).Select(x => x.Ve).DefaultIfEmpty(0).Max();

        // a) Las horizontales que terminan en la orilla llevan doblez.
        if (ve >= ReglasDeMuros.CortanteSinGanchos(c, acv))
        {
            foreach (var i in s.PanosParalelos(d))
            {
                r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Doblez de las horizontales en la orilla, paño «{s.Panos[i].Nombre}», {nombre}", "8.7.7.5.a",
                    s.Panos[i].Malla.HorizontalesConGancho, "Vu ≥ 0.27√f'c·Acv: dobleces estándar que abracen las verticales de la orilla, o estribos en U"));
            }
        }

        // b) La cuantía de la orilla.
        var orilla = Enumerable.Range(0, s.Bordes.Count)
            .Where(i => RevisionDeMurosDeConcreto.Profundidad(s.Bordes[i].Zona, d, signo, extremo, cercana: true) <= Holgura).ToList();
        var limite = ReglasDeMuros.CuantiaDeOrillaQueConfina(s.Acero);
        var zonaCritica = t.Toca(zc - hext, zc + hext);
        var inciso = duc == Ductilidad.Alta ? "8.7.7.5.b" : duc == Ductilidad.Media ? "7.5.3.1.3 y 8.7.7.5.b" : "6.5.3.3, 7.5.3.1.3 y 8.7.7.5.b";

        if (orilla.Count == 0)
        {
            var pano = s.PanosParalelos(d).FirstOrDefault(i => RevisionDeMurosDeConcreto.Profundidad(s.Rectangulos[i], d, signo, extremo, cercana: true) <= Holgura, -1);

            if (pano >= 0)
            {
                var rho = s.Panos[pano].Malla.CuantiaVertical(s.Panos[pano].Espesor);
                r.Agregar(Revision.Maximo($"Cuantía de la orilla sin refuerzo transversal, {nombre}", ReglasDeMuros.Inciso("8.7.7.5.b"), rho, limite, "",
                    "con más de 28/fy la orilla se confina con estribos según 8.4.5.2"));
            }
        }

        foreach (var i in orilla)
        {
            var b = s.Bordes[i];
            var rho = b.AreaDeAcero / b.Zona.Area;
            var etiqueta = $"elemento «{b.Nombre}», {nombre}";

            if (rho > limite)
            {
                r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Estribos en la orilla con cuantía mayor que 28/fy, {etiqueta}", inciso, b.ConEstribos,
                    string.Create(CultureInfo.InvariantCulture, $"ρ = {rho:0.#####} > 28/fy = {limite:0.#####}")));

                if (b.ConEstribos)
                {
                    RevisarTransversal(r, s, i, duc, zonaCritica, especial: false, exento: true, etiqueta);
                    r.Agregar(Revision.Minimo($"Longitud confinada de la orilla, {etiqueta}", ReglasDeMuros.Inciso("8.7.7.5.b y 8.7.7.4.a"),
                        RevisionDeMurosDeConcreto.Profundidad(b.Zona, d, signo, extremo, cercana: false), borde.LongitudRequerida, "cm",
                        "el refuerzo transversal de la orilla se coloca en la distancia de 8.7.7.4.a desde la fibra extrema"));
                }
            }
            else if (duc == Ductilidad.Baja && s.Ast > 0.01 * s.Ag)
            {
                // 6.5.7.4.1: con Ast > 0.01Ag el refuerzo vertical se restringe con estribos (se toma
                // del lado de la seguridad que el de la orilla trabaja a compresión).
                r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Restricción lateral del refuerzo de la orilla, {etiqueta}", "6.5.7.4.1", b.ConEstribos,
                    "Ast > 0.01Ag: estribos cerrados o grapas según 14.7"));

                if (b.ConEstribos)
                {
                    r.Agregar(Revision.Maximo($"Separación del refuerzo transversal en la orilla, {etiqueta}", ReglasDeMuros.Inciso("tabla 6.5.7.4.1"),
                        b.Separacion, ReglasDeMuros.SeparacionConRestriccionLateral(s.Acero, b.VarillaLongitudinal.DiametroCm, s.EspesorMinimo), "cm",
                        "el menor de 8db, t/2 y 20 cm en Grado 42"));
                }
            }
            else if (b.ConEstribos && duc == Ductilidad.Baja)
            {
                r.Agregar(Revision.Maximo($"Separación del refuerzo transversal en la orilla, {etiqueta}", ReglasDeMuros.Inciso("tabla 6.5.3.4"),
                    b.Separacion, ReglasDeMuros.SeparacionEnOrillaBajaYMedia(s.Acero, b.VarillaLongitudinal.DiametroCm), "cm"));
            }
            else if (b.ConEstribos && duc == Ductilidad.Media)
            {
                r.Agregar(Revision.Maximo($"Separación del refuerzo transversal en la orilla, {etiqueta}", ReglasDeMuros.Inciso("tabla 7.5.3.1.3"),
                    b.Separacion, ReglasDeMuros.SeparacionEnOrillaBajaYMedia(s.Acero, b.VarillaLongitudinal.DiametroCm), "cm"));
            }
        }

        return Patin(s, rects, d, signo, extremo) is not null;
    }

    /// <summary>La orilla de un muro de baja en un sistema dual (6.5.7.4.2 y tabla 6.5.3.4).</summary>
    private static void RevisarOrillaDual(ResultadoDeMuroDeConcreto r, TramoDeMuro t, DireccionDelMuro d, int signo, double extremo, string nombre)
    {
        var s = t.Seccion;

        foreach (var i in Enumerable.Range(0, s.Bordes.Count).Where(i => RevisionDeMurosDeConcreto.Profundidad(s.Bordes[i].Zona, d, signo, extremo, cercana: true) <= Holgura))
        {
            var b = s.Bordes[i];
            var a = ArregloDeBorde.De(b, s.Recubrimiento);
            var etiqueta = $"elemento «{b.Nombre}», {nombre}";
            r.Agregar(RevisionDeMurosDeConcreto.Condicion($"Refuerzo transversal del refuerzo concentrado, {etiqueta}", "6.5.3.3 y 6.5.7.4.2", b.ConEstribos,
                "en sistemas duales el refuerzo concentrado de la orilla va restringido por estribos o grapas"));

            if (b.ConEstribos)
            {
                r.Agregar(Revision.Maximo($"hx en la orilla, {etiqueta}", ReglasDeMuros.Inciso("6.5.7.4.2"), a.Hx, ReglasDeMuros.HxMaximoDualBaja, "cm"));
                r.Agregar(Revision.Maximo($"Separación del refuerzo transversal en la orilla, {etiqueta}", ReglasDeMuros.Inciso("tabla 6.5.3.4"),
                    b.Separacion, ReglasDeMuros.SeparacionEnOrillaBajaYMedia(s.Acero, b.VarillaLongitudinal.DiametroCm), "cm"));
            }
        }
    }

    /// <summary>Estribos, separación, hx, relación de aspecto y Ash de un elemento (8.4.5.2, 8.7.7.4.e a g, 7.5.3.1.2).</summary>
    private static void RevisarTransversal(ResultadoDeMuroDeConcreto r, SeccionDeMuro s, int i, Ductilidad duc, bool zonaCritica, bool especial, bool exento, string etiqueta)
    {
        var b = s.Bordes[i];
        var a = ArregloDeBorde.De(b, s.Recubrimiento);
        var db = b.VarillaLongitudinal.DiametroCm;
        var minimo = ReglasDeColumnas.OctavosMinimosDelEstribo(b.VarillaLongitudinal);
        r.Agregar(Revision.Minimo($"Varilla del estribo, {etiqueta}", ReglasDeMuros.Inciso("8.4.5.2.a y 14.7.3.3"), b.Estribo.Octavos, minimo, "octavos de pulgada",
            "no. 3 con barras hasta el no. 10; no. 4 con el no. 11 o mayores"));

        var tabla = ReglasDeMuros.SeparacionDeLaTabla8775(s.Acero, db, zonaCritica);
        double sMax;
        string inciso;

        if (!especial)
        {
            sMax = duc == Ductilidad.Alta ? tabla : ReglasDeMuros.SeparacionEnOrillaBajaYMedia(s.Acero, db);
            inciso = duc == Ductilidad.Alta ? "tabla 8.7.7.5.b" : "tabla 7.5.3.1.3";
        }
        else if (duc == Ductilidad.Alta)
        {
            sMax = Math.Min(Math.Min(b.Zona.LadoMenor / 3, ReglasDeColumnas.SoPorHx(a.Hx)), tabla);
            inciso = "8.7.7.4.e, 8.4.5.3.e y tabla 8.7.7.5.b";
        }
        else
        {
            sMax = Math.Min(tabla, b.Zona.LadoMenor / 3);
            inciso = "7.5.3.1.2";
        }

        r.Agregar(Revision.Maximo($"Separación de estribos, {etiqueta}", ReglasDeMuros.Inciso(inciso), b.Separacion, sMax, "cm",
            zonaCritica ? "dentro del mayor de Lm y Mu/4Vu de la sección crítica" : "fuera de la zona de la sección crítica"));

        var hxMax = especial ? ReglasDeMuros.HxMaximoEnBorde(b.Zona.LadoMenor) : ReglasDeMuros.HxMaximoEnOrilla;
        r.Agregar(Revision.Maximo($"hx del elemento de borde, {etiqueta}", ReglasDeMuros.Inciso(especial ? "8.7.7.4.f" : "8.4.5.2.e"), a.Hx, hxMax, "cm",
            especial ? "el menor de 35 cm y 2b/3" : "35 cm"));

        if (a.BarrasSinSoporte > 0)
        {
            r.Agregar(Revision.Maximo($"Barras sin soporte lateral, {etiqueta}", ReglasDeMuros.Inciso(especial ? "8.7.7.4.f" : "14.7.3.4"), a.BarrasSinSoporte, 0, "",
                "cada barra del perímetro va en una esquina de estribo o en una grapa de 135°"));
        }

        if (!especial)
        {
            return;
        }

        if (!exento)
        {
            r.Agregar(Revision.Maximo($"Relación de aspecto de los estribos, {etiqueta}", ReglasDeMuros.Inciso("8.7.7.4.f"), a.RelacionDeAspecto, 2.0, ""));

            if (double.IsFinite(a.Traslape))
            {
                r.Agregar(Revision.Minimo($"Traslape entre estribos vecinos, {etiqueta}", ReglasDeMuros.Inciso("8.7.7.4.f"), a.Traslape,
                    Math.Min(15.0, 2 * b.Zona.LadoMenor / 3), "cm", "el menor de 15 cm y 2b/3"));
            }
        }

        var fyt = ReglasDeColumnas.FytDeConfinamiento(s.Acero);
        var (k, ecuacion) = ReglasDeMuros.AshEntreSbc(a.Ag, a.Ach, s.Concreto.Fc, fyt);
        var ae = b.Estribo.AreaCm2;
        r.Agregar(Revision.Minimo($"Ash de las ramas paralelas al lado menor, {etiqueta}", ReglasDeMuros.Inciso("tabla 8.7.7.4.g"),
            a.RamasParalelasAlCorto * ae, k * b.Separacion * a.BcLargo, "cm²",
            string.Create(CultureInfo.InvariantCulture, $"{ecuacion} = {k:0.######}, bc = {a.BcLargo:0.#} cm, {a.RamasParalelasAlCorto} ramas")));
        r.Agregar(Revision.Minimo($"Ash de las ramas paralelas al lado mayor, {etiqueta}", ReglasDeMuros.Inciso("tabla 8.7.7.4.g"),
            a.RamasParalelasAlLargo * ae, k * b.Separacion * a.BcCorto, "cm²",
            string.Create(CultureInfo.InvariantCulture, $"bc = {a.BcCorto:0.#} cm, {a.RamasParalelasAlLargo} ramas")));
    }

    /// <summary>
    /// El anclaje de la malla horizontal en el núcleo del elemento de borde (8.7.7.4.k): con doblez,
    /// Ldh dentro del núcleo; recta, Ld y As·fy/s ≤ Ash·fyt/s de las ramas paralelas.
    /// </summary>
    private static void RevisarAnclaje(ResultadoDeMuroDeConcreto r, SeccionDeMuro s, int i, DireccionDelMuro d, string etiqueta)
    {
        var b = s.Bordes[i];
        var disponible = b.Zona.Medida(d) - (2 * s.Recubrimiento) - b.Estribo.DiametroCm;

        foreach (var p in s.PanosParalelos(d))
        {
            var (f0, f1) = SeccionDeMuro.Franja(s.Rectangulos[p], d);
            var (b0, b1) = SeccionDeMuro.Franja(b.Zona, d);

            if (Math.Min(f1, b1) - Math.Max(f0, b0) <= 0.5)
            {
                continue;
            }

            var m = s.Panos[p].Malla;
            var h = m.Horizontal;

            if (m.HorizontalesConGancho)
            {
                var ldh = Desarrollo.Gancho(h, s.Concreto, s.Acero);
                r.Agregar(Revision.Minimo($"Anclaje de las horizontales del paño «{s.Panos[p].Nombre}» en el núcleo, {etiqueta}",
                    ReglasDeMuros.Inciso("8.7.7.4.k y 14.4.3.1"), disponible, ldh, "cm", "con doblez estándar dentro del núcleo confinado"));
            }
            else
            {
                var ld = Desarrollo.Tension(h, s.Concreto, s.Acero);
                r.Agregar(Revision.Minimo($"Desarrollo recto de las horizontales del paño «{s.Panos[p].Nombre}» en el borde, {etiqueta}",
                    ReglasDeMuros.Inciso("8.7.7.4.k y 14.4.2"), disponible, ld, "cm"));
                var a = ArregloDeBorde.De(b, s.Recubrimiento);
                var ramas = (b.LargoEnX == (d == DireccionDelMuro.X)) ? a.RamasParalelasAlLargo : a.RamasParalelasAlCorto;
                var fyt = ReglasDeColumnas.FytDeConfinamiento(s.Acero);
                r.Agregar(Revision.Maximo($"As·fy/s de las horizontales contra Ash·fyt/s del borde, paño «{s.Panos[p].Nombre}», {etiqueta}",
                    ReglasDeMuros.Inciso("8.7.7.4.k"), m.Capas * h.AreaCm2 * s.Acero.Fy / m.SeparacionHorizontal,
                    ramas * b.Estribo.AreaCm2 * fyt / b.Separacion, "kg/cm"));
            }
        }
    }

    /// <summary>
    /// El patín en la fibra extrema de ese lado, si lo hay: un paño perpendicular a d que llega a
    /// la fibra extrema y recibe almas paralelas a d.
    /// </summary>
    private static (double Espesor, List<RectanguloEnPlanta> Almas)? Patin(SeccionDeMuro s, List<RectanguloEnPlanta> rects, DireccionDelMuro d, int signo, double extremo)
    {
        for (var i = 0; i < s.Panos.Count; i++)
        {
            if (s.Panos[i].Direccion == d || RevisionDeMurosDeConcreto.Profundidad(s.Rectangulos[i], d, signo, extremo, cercana: true) > Holgura)
            {
                continue;
            }

            var rp = s.Rectangulos[i];
            var almas = s.PanosParalelos(d).Select(j => s.Rectangulos[j])
                .Where(rw => Math.Min(rw.X1, rp.X1) - Math.Max(rw.X0, rp.X0) >= -Holgura && Math.Min(rw.Y1, rp.Y1) - Math.Max(rw.Y0, rp.Y0) >= -Holgura)
                .ToList();

            if (almas.Count > 0)
            {
                return (rp.Medida(d), almas);
            }
        }

        return null;
    }

    /// <summary>Los rectángulos de una forma hecha de rectángulos paralelos a los ejes.</summary>
    internal static List<RectanguloEnPlanta> Rectangulos(SeccionDeConcreto forma) =>
        forma.Llenos.OfType<PoligonoDeConcreto>()
            .Select(p => new RectanguloEnPlanta(p.Vertices.Min(v => v.X), p.Vertices.Min(v => v.Y), p.Vertices.Max(v => v.X), p.Vertices.Max(v => v.Y)))
            .ToList();

    /// <summary>El área de concreto a menos de una profundidad de la fibra extrema, cm².</summary>
    internal static double AreaHasta(List<RectanguloEnPlanta> concreto, DireccionDelMuro d, int signo, double extremo, double profundidad) =>
        concreto.Sum(r => RevisionDeMurosDeConcreto.Recortar(r, d, signo, extremo, profundidad) is var q && q.Ancho > 0 && q.Alto > 0 ? q.Area : 0.0);

    /// <summary>El área de concreto a menos de una profundidad (dentro de <paramref name="soloEn"/>, si se da) fuera de los elementos confinados, cm².</summary>
    internal static double AreaSinConfinar(
        List<RectanguloEnPlanta> concreto, List<RectanguloEnPlanta> confinados, DireccionDelMuro d, int signo, double extremo, double profundidad,
        List<RectanguloEnPlanta>? soloEn = null)
    {
        var limite = signo > 0 ? extremo - profundidad : extremo + profundidad;
        var cortes = new[] { limite };

        bool Dentro(double x, double y) =>
            RevisionDeMurosDeConcreto.Profundidad(x, y, d, signo, extremo) <= profundidad + 1e-9
            && concreto.Any(r => r.Contiene(x, y, 0))
            && (soloEn is null || soloEn.Any(r => r.Contiene(x, y, 0)))
            && !confinados.Any(r => r.Contiene(x, y, 0));

        var todos = concreto.Concat(confinados).Concat(soloEn ?? Enumerable.Empty<RectanguloEnPlanta>()).ToList();
        return Rejilla.Area(todos, Dentro, d == DireccionDelMuro.X ? cortes : null, d == DireccionDelMuro.Y ? cortes : null);
    }

    /// <summary>La mayor profundidad desde la fibra extrema hasta la que todo el concreto está dentro de elementos con estribos, cm.</summary>
    internal static double ProfundidadConfinada(List<RectanguloEnPlanta> concreto, List<RectanguloEnPlanta> confinados, DireccionDelMuro d, int signo, double extremo)
    {
        // La cobertura se pierde donde termina un elemento confinado o donde empieza concreto que no
        // está dentro de ninguno: esas son las profundidades candidatas.
        var candidatas = confinados.Select(z => RevisionDeMurosDeConcreto.Profundidad(z, d, signo, extremo, cercana: false))
            .Concat(concreto.Select(r => RevisionDeMurosDeConcreto.Profundidad(r, d, signo, extremo, cercana: true)))
            .Where(p => p > 1e-9).Distinct().OrderBy(p => p).ToList();
        var salida = 0.0;

        foreach (var p in candidatas)
        {
            if (AreaSinConfinar(concreto, confinados, d, signo, extremo, p) > 1e-6)
            {
                break;
            }

            salida = p;
        }

        return salida;
    }
}
