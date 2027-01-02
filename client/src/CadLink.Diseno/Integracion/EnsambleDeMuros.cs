using CadLink.Diseno.Mamposteria;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  LAS FUERZAS DE LOS PIERS PARA LOS MUROS DE MAMPOSTERÍA CONFINADA
//
//  De cada pier, en la base de su nivel («Bottom» de PierForce, la sección crítica del entrepiso),
//  las combinaciones de diseño a CombinacionDeMuro: Pu positiva en compresión (la P del pier es
//  negativa en compresión, como en las barras), Vu = |V2| y Mu = |M3| en el plano del muro, M2 fuera
//  del plano. El factor de carga de la combinación es el de sus permanentes, con el que
//  CombinacionDeMuro saca la P sin factor que pide VmR (NTC-Mampostería 2023, 6.5.2.3).
//
//  Una combinación de varios valores (renglones Max y Min: PierForce no dice cuál es cuál) se vuelve
//  dos: la de mayor y la de menor compresión, cada una con el mayor |V| y |M| de la estación. La de
//  menor compresión es la que da «el menor valor» de P que pide 6.5.2.3 para el cortante.
//
//  Los muros de concreto (piers de concreto) los diseña el módulo Concreto/Muros, que no está aquí.
//
//  Escrito desde cero para CadLink (el original usaba las fuerzas de pier por caso en
//  albanileria_engine.py, con la E.070).
// ============================================================================

/// <summary>Las combinaciones de los piers para el diseño de muros de mampostería.</summary>
public static class EnsambleDeMuros
{
    /// <summary>Las combinaciones de diseño de un pier en la base de su nivel.</summary>
    public static IReadOnlyList<CombinacionDeMuro> Combinaciones(PierDelModelo pier, SeleccionDeCombinaciones s, List<string> avisos)
    {
        var salida = new List<CombinacionDeMuro>();

        foreach (var d in s.Diseno)
        {
            if (!pier.Fuerzas.TryGetValue(d.Nombre, out var renglones))
            {
                avisos.Add($"El pier {pier.Identificacion} no tiene resultados de «{d.Nombre}».");
                continue;
            }

            var base0 = renglones.Where(x => x.EnLaBase).ToList();

            if (base0.Count == 0)
            {
                avisos.Add($"El pier {pier.Identificacion} no trae la fuerza de abajo («Bottom») de «{d.Nombre}».");
                continue;
            }

            var v = base0.Max(x => Math.Abs(x.V2));
            var mPlano = base0.Max(x => Math.Abs(x.M3));
            var mFuera = base0.Max(x => Math.Abs(x.M2));
            var pMax = base0.Max(x => -x.P);
            var pMin = base0.Min(x => -x.P);

            if (base0.Count == 1 || Math.Abs(pMax - pMin) < 1e-6)
            {
                salida.Add(new CombinacionDeMuro(d.Nombre, pMax, v, mPlano, d.FactorDePermanentes, mFuera));
                continue;
            }

            salida.Add(new CombinacionDeMuro($"{d.Nombre} (mayor compresión)", pMax, v, mPlano, d.FactorDePermanentes, mFuera));
            salida.Add(new CombinacionDeMuro($"{d.Nombre} (menor compresión)", pMin, v, mPlano, d.FactorDePermanentes, mFuera));
        }

        return salida;
    }
}
