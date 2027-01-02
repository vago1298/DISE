using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Mamposteria;

// ============================================================================
//  FLEXOCOMPRESIÓN EN EL PLANO DE UN MURO CONFINADO (NTC-Mampostería 2023, 6.4.2)
//
//  Dos métodos, los dos de la norma:
//
//    - El OPTATIVO (6.4.2.2), para muros con el mismo acero en sus dos castillos extremos: una recta de
//      interacción que parte de Mo = As·fy·d' (flexión pura) y crece con la carga axial hasta PR/3, y luego
//      baja hasta PR. Es el que usan las hojas de cálculo y la práctica; el comentario dice que es, en
//      general, conservador.
//
//    - El GENERAL (6.4.2.1), con las hipótesis de 4.1.8: sección plana, la mampostería no resiste tensión,
//      falla con εmu = 0.003 y su curva esfuerzo-deformación es LINEAL hasta la falla (4.1.8.1.f): el bloque
//      de compresión es un triángulo con f'm en la fibra extrema, no el rectángulo de Whitney del
//      concreto. FR sale de la deformación neta de tensión con la tabla 4.1.6.3.1 (0.6 a 0.8), y se aplica
//      el mismo FR a la carga y al momento. Se usa cuando los castillos extremos no son iguales, o si se
//      pide.
//
//  La mampostería se toma de espesor t en toda la longitud L, castillos incluidos, que es como la norma
//  mide AT = t·L (4.1.8.1.a: material homogéneo). No se descuenta el área de las barras.
//
//  Escrito desde cero con la NTC-Mampostería 2023: el programa original no revisaba la flexocompresión
//  de los muros de albañilería (la E.070 la reparte en las fuerzas T y C de las columnas).
// ============================================================================

/// <summary>El resultado de la flexocompresión en el plano para una carga axial.</summary>
/// <param name="MR">Momento resistente de diseño a esa carga axial, kg-cm.</param>
/// <param name="FR">El factor de resistencia que se usó.</param>
/// <param name="Metodo">«optativo (6.4.2.2)» o «general (6.4.2.1)».</param>
/// <param name="ProfundidadDelEjeNeutro">c del método general, cm; 0 en el optativo.</param>
/// <param name="DeformacionNetaDeTension">εt del método general (positiva en tensión); 0 en el optativo.</param>
public sealed record ResultadoDeFlexocompresion(double MR, double FR, string Metodo, double ProfundidadDelEjeNeutro = 0.0, double DeformacionNetaDeTension = 0.0);

/// <summary>Un punto del diagrama de interacción de diseño de un muro (método general).</summary>
/// <param name="PR">FR·Pn, kg (compresión positiva).</param>
/// <param name="MR">FR·Mn, kg-cm.</param>
public readonly record struct PuntoDelDiagramaDeMuro(double PR, double MR, double FR, double ProfundidadDelEjeNeutro);

/// <summary>La flexocompresión en el plano de los muros confinados.</summary>
public static class FlexocompresionDeMuros
{
    private const double DeformacionMaxima = 0.003;

    /// <summary>
    /// MR del método optativo (6.4.2.2): con 0 ≤ Pu ≤ PR/3, MR = FR·Mo + 0.3Pu·d con FR = 0.8 (ec. 6.4.2.2.1.a);
    /// con Pu &gt; PR/3, MR = (1.5FR·Mo + 0.15PR·d)(1 − Pu/PR) con FR = 0.6 (ec. 6.4.2.2.1.b). Con tensión se
    /// interpola entre la tensión pura y Mo, afectando el resultado por 0.8 (6.4.2.2.2).
    /// </summary>
    /// <param name="pu">Carga axial de diseño, kg, positiva en compresión.</param>
    /// <param name="pr">PR de 6.4.1.1, con su FE, kg.</param>
    /// <param name="mo">Mo = As·fy·d', la resistencia nominal a flexión pura, kg-cm (As de un castillo extremo).</param>
    /// <param name="d">Distancia del centroide del acero de tensión a la fibra más comprimida, cm.</param>
    /// <param name="tensionPura">ΣAs·fy de todos los castillos, kg.</param>
    /// <remarks>
    /// <para>
    /// La ec. 6.4.2.2.1.b sale del texto como «(1.5FRMo + 0.15PRd)×(1 − Pu/PR)»: el FR es el de Pu &gt; PR/3,
    /// 0.6, así que el momento salta hacia abajo justo en PR/3 (de 0.8Mo + 0.1PR·d a 0.6Mo + 0.1PR·d), como
    /// se ve en la figura 6.4.2.2.1.
    /// </para>
    /// <para>
    /// La interpolación a tensión se hace entre los puntos de diseño (0.8·ΣAs·fy, 0) y (0, 0.8Mo): «afectando
    /// el resultado por FR = 0.8» se lee como que las dos coordenadas llevan el factor.
    /// </para>
    /// </remarks>
    public static ResultadoDeFlexocompresion Optativo(double pu, double pr, double mo, double d, double tensionPura)
    {
        const string metodo = "optativo (6.4.2.2)";

        if (pu < 0)
        {
            var tension = FactoresDeMamposteria.FlexionControladaPorTension * tensionPura;
            var mr = tension > 0 ? FactoresDeMamposteria.FlexionControladaPorTension * mo * Math.Max(0.0, 1.0 - (-pu / tension)) : 0.0;
            return new ResultadoDeFlexocompresion(mr, FactoresDeMamposteria.FlexionControladaPorTension, metodo);
        }

        var fr = FactoresDeMamposteria.MetodoOptativo(pu, pr);

        if (pu <= (pr / 3.0) + 1e-9)
        {
            return new ResultadoDeFlexocompresion((fr * mo) + (0.3 * pu * d), fr, metodo);
        }

        var mrAlta = ((1.5 * fr * mo) + (0.15 * pr * d)) * (1.0 - (pu / pr));
        return new ResultadoDeFlexocompresion(Math.Max(0.0, mrAlta), fr, metodo);
    }

    /// <summary>
    /// MR del método general (6.4.2.1) a la carga axial de diseño Pu: se busca la profundidad c del eje
    /// neutro con FR·Pn(c) = Pu y MR = FR·Mn(c), con la compresión en uno y otro extremo del muro; manda el
    /// menor. Cero si Pu queda fuera del diagrama (más compresión o más tensión de la que resiste).
    /// </summary>
    /// <param name="capas">El acero de todos los castillos, con su posición desde el inicio del muro, cm.</param>
    /// <param name="transicionComoCompresion">Usar FR = 0.6 en la zona de transición (nota [1] de la tabla 4.1.6.3.1).</param>
    public static ResultadoDeFlexocompresion General(
        double pu, double longitud, double espesor, double fm, IReadOnlyList<CapaDeAcero> capas, MaterialAcero acero,
        bool transicionComoCompresion = false)
    {
        var izquierda = GeneralEnUnSentido(pu, longitud, espesor, fm, capas, acero, transicionComoCompresion);
        var espejo = capas.Select(k => new CapaDeAcero(k.As, longitud - k.Profundidad)).ToList();
        var derecha = GeneralEnUnSentido(pu, longitud, espesor, fm, espejo, acero, transicionComoCompresion);
        return izquierda.MR <= derecha.MR ? izquierda : derecha;
    }

    /// <summary>
    /// El diagrama de interacción de diseño con el método general, con la compresión en el inicio del muro:
    /// de la tensión pura a la compresión pura, ordenado por carga axial.
    /// </summary>
    public static IReadOnlyList<PuntoDelDiagramaDeMuro> Diagrama(
        double longitud, double espesor, double fm, IReadOnlyList<CapaDeAcero> capas, MaterialAcero acero, int puntos = 60)
    {
        var lista = new List<PuntoDelDiagramaDeMuro>();

        foreach (var c in Profundidades(longitud, Math.Max(puntos, 4)))
        {
            var (pn, mn, et) = Equilibrio(c, longitud, espesor, fm, capas, acero);
            var fr = FactoresDeMamposteria.MetodoGeneral(et, acero.Ety);
            lista.Add(new PuntoDelDiagramaDeMuro(fr * pn, fr * mn, fr, c));
        }

        return lista.OrderBy(p => p.PR).ToList();
    }

    private static ResultadoDeFlexocompresion GeneralEnUnSentido(
        double pu, double longitud, double espesor, double fm, IReadOnlyList<CapaDeAcero> capas, MaterialAcero acero, bool transicion)
    {
        const string metodo = "general (6.4.2.1)";

        double G(double c)
        {
            var (pn, _, et) = Equilibrio(c, longitud, espesor, fm, capas, acero);
            return (FactoresDeMamposteria.MetodoGeneral(et, acero.Ety, transicion) * pn) - pu;
        }

        var cs = Profundidades(longitud, 240).ToList();
        ResultadoDeFlexocompresion? mejor = null;

        for (var i = 1; i < cs.Count; i++)
        {
            var a = cs[i - 1];
            var b = cs[i];
            var ga = G(a);
            var gb = G(b);

            if (Math.Sign(ga) == Math.Sign(gb) && Math.Abs(ga) > 1e-9 && Math.Abs(gb) > 1e-9)
            {
                continue;
            }

            // Bisección: FR·Pn crece con c casi siempre, pero el FR variable puede doblar la curva en la
            // transición; por eso se buscan todos los cruces y manda el menor momento.
            for (var k = 0; k < 80; k++)
            {
                var m = 0.5 * (a + b);
                var gm = G(m);

                if (Math.Sign(gm) == Math.Sign(ga))
                {
                    a = m;
                    ga = gm;
                }
                else
                {
                    b = m;
                }
            }

            var c = 0.5 * (a + b);
            var (_, mn, et) = Equilibrio(c, longitud, espesor, fm, capas, acero);
            var fr = FactoresDeMamposteria.MetodoGeneral(et, acero.Ety, transicion);
            var r = new ResultadoDeFlexocompresion(Math.Max(0.0, fr * mn), fr, metodo, c, et);

            if (mejor is null || r.MR < mejor.MR)
            {
                mejor = r;
            }
        }

        return mejor ?? new ResultadoDeFlexocompresion(0.0, FactoresDeMamposteria.FlexionControladaPorCompresion, metodo);
    }

    /// <summary>Profundidades del eje neutro de 0.001L a 100L en progresión geométrica.</summary>
    private static IEnumerable<double> Profundidades(double longitud, int n)
    {
        for (var i = 0; i <= n; i++)
        {
            yield return longitud * Math.Pow(10.0, -3.0 + (5.0 * i / n));
        }
    }

    /// <summary>
    /// Pn, Mn (respecto al centro del muro) y εt para el eje neutro a la profundidad c, con la compresión en
    /// el inicio del muro (4.1.8): triángulo de esfuerzos de la mampostería con f'm en la fibra extrema
    /// (trapecio si c &gt; L) y acero elastoplástico.
    /// </summary>
    internal static (double Pn, double Mn, double Et) Equilibrio(
        double c, double longitud, double espesor, double fm, IReadOnlyList<CapaDeAcero> capas, MaterialAcero acero)
    {
        double compresion;
        double centroide;

        if (c <= longitud)
        {
            compresion = 0.5 * fm * espesor * c;
            centroide = c / 3.0;
        }
        else
        {
            var lejano = fm * (c - longitud) / c;
            compresion = espesor * longitud * (fm + lejano) / 2.0;
            centroide = longitud * (fm + (2.0 * lejano)) / (3.0 * (fm + lejano));
        }

        var pn = compresion;
        var mn = compresion * ((longitud / 2.0) - centroide);
        var masLejana = 0.0;

        foreach (var k in capas)
        {
            var e = DeformacionMaxima * (c - k.Profundidad) / c;
            var f = Math.Clamp(acero.Es * e, -acero.Fy, acero.Fy) * k.As;
            pn += f;
            mn += f * ((longitud / 2.0) - k.Profundidad);
            masLejana = Math.Max(masLejana, k.Profundidad);
        }

        return (pn, mn, DeformacionMaxima * (masLejana - c) / c);
    }
}
