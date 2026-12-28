using System.Globalization;

namespace CadLink.Diseno.Integracion;

// ============================================================================
//  LAS COMBINACIONES QUE ELIGE EL USUARIO Y LAS ENVOLVENTES QUE SALEN DE ELLAS
//
//  El diseño trabaja con las combinaciones que el usuario elige, en dos grupos:
//    - DE DISEÑO (estados límite de falla): ya factorizadas con la NTC-Criterios y Acciones
//      (1.3CM + 1.5CV, 1.1(CM + CVi + SX + 0.3SY)…). De cada una se dice si lleva sismo —cambia
//      FR, el cortante por capacidad y los requisitos sísmicos— y el factor de sus cargas
//      permanentes, con el que la cimentación factoriza su peso propio (NTC-Cimentaciones 3.3.1).
//    - DE SERVICIO (factor unitario, NTC-Cimentaciones 3.3.1): para la presión de servicio de las
//      zapatas.
//  Y, si se quiere, la combinación gravitacional que acompaña al sismo para el cortante Vg de
//  8.3.5.1; si no se da, Vg se deduce de las combinaciones con sismo (EnsambleDeVigas).
//
//  NADA SE MEZCLA EN SILENCIO. El programa original, si en una estación no encontraba renglones
//  de la envolvente elegida, envolvía TODOS los renglones de la barra —CM, CV, SX sin factorar—
//  sin decir nada (revisión técnica, problema 10). Aquí la envolvente de una barra se hace solo
//  con las combinaciones elegidas; si a una barra le falta una, se dice cuál y a qué barra, y
//  Revisar avisa además de lo que parece un error de elección:
//    - una combinación que no existe, que no está analizada (Analyze.GetCaseStatus) o cuyos
//      resultados no se leyeron;
//    - un CASO elegido como combinación de diseño (entraría sin factores de carga);
//    - una envolvente de diseño que envuelve casos sueltos sin factorar;
//    - una combinación de diseño con todos sus factores iguales a 1 (parece de servicio), o de
//      servicio con factores distintos de 1;
//    - la marca de sismo o el factor de las permanentes que no coinciden con lo que dicen los
//      tipos de los casos que la forman.
//  Lo que se sabe de cada caso sale de su TIPO en el modelo (espectro de respuesta, patrón
//  Quake, Dead, Live…), nunca de su nombre: el original sacaba la dirección del sismo de la
//  última X o Y del nombre y tomaba «SX+0.3SY» como SY (revisión técnica, problema 14).
//
//  LOS PASOS. Una combinación de varios valores (espectral o envolvente) trae en cada estación un
//  renglón «Max» y otro «Min»: la envolvente toma el mayor y el menor de todos, por componente.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Una combinación de diseño elegida por el usuario.</summary>
/// <param name="Nombre">Su nombre en el modelo.</param>
/// <param name="ConSismo">La combinación incluye el sismo.</param>
/// <param name="FactorDePermanentes">
/// El factor de carga de sus acciones permanentes (1.3 en la de cargas permanentes y variables del
/// grupo B, 1.1 con sismo): con él se factoriza el peso propio de la cimentación.
/// </param>
public sealed record CombinacionElegida(string Nombre, bool ConSismo = false, double FactorDePermanentes = 1.3);

/// <summary>Las combinaciones con que se diseña.</summary>
public sealed class SeleccionDeCombinaciones
{
    /// <summary>Las de diseño, ya factorizadas.</summary>
    public IReadOnlyList<CombinacionElegida> Diseno { get; init; } = Array.Empty<CombinacionElegida>();

    /// <summary>Las de servicio, con factor unitario.</summary>
    public IReadOnlyList<string> Servicio { get; init; } = Array.Empty<string>();

    /// <summary>
    /// La combinación de las cargas gravitacionales factorizadas que acompañan al sismo (p. ej.
    /// «1.1CM + 1.1CVi»), para Vg de 8.3.5.1. Si no se da, Vg se deduce de las combinaciones con
    /// sismo (ver EnsambleDeVigas).
    /// </summary>
    public string? ParaCortanteGravitacional { get; init; }

    /// <summary>La combinación de diseño con ese nombre, o null.</summary>
    public CombinacionElegida? DeDiseno(string nombre) => Diseno.FirstOrDefault(c => string.Equals(c.Nombre, nombre, StringComparison.Ordinal));

    /// <summary>Todos los nombres que hay que leer del modelo, sin repetir.</summary>
    public IReadOnlyList<string> Nombres
    {
        get
        {
            var lista = Diseno.Select(d => d.Nombre).Concat(Servicio).ToList();

            if (!string.IsNullOrWhiteSpace(ParaCortanteGravitacional))
            {
                lista.Add(ParaCortanteGravitacional!);
            }

            return lista.Distinct(StringComparer.Ordinal).ToList();
        }
    }
}

/// <summary>Lo que se encontró al revisar la selección contra el modelo.</summary>
public sealed class RevisionDeLaSeleccion
{
    /// <summary>Lo que el usuario debe leer antes de diseñar.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>Las combinaciones elegidas que no se pueden usar (no existen o no tienen resultados).</summary>
    public List<string> Faltantes { get; } = new();

    /// <summary>¿Hay con qué diseñar? Al menos una combinación de diseño utilizable.</summary>
    public bool HayConQueDisenar { get; init; }
}

/// <summary>El mayor y el menor de cada componente en una estación, sobre los renglones de una o varias combinaciones.</summary>
/// <param name="Distancia">Desde el nudo I, cm.</param>
/// <param name="Renglones">Cuántos renglones se envolvieron.</param>
/// <param name="VariosPasos">La estación trae renglones de pasos distintos («Max» y «Min» de una combinación espectral o envolvente).</param>
/// <param name="PMax">La mayor fuerza axial, kgf (convención de ETABS: tensión positiva).</param>
/// <param name="PMin">La menor fuerza axial (la mayor compresión), kgf.</param>
/// <param name="V2Max">El mayor cortante en la dirección del eje local 2, kgf.</param>
/// <param name="V2Min">El menor cortante en la dirección del eje local 2, kgf.</param>
/// <param name="V3Max">El mayor cortante en la dirección del eje local 3, kgf.</param>
/// <param name="V3Min">El menor cortante en la dirección del eje local 3, kgf.</param>
/// <param name="TMax">La mayor torsión, kgf-cm.</param>
/// <param name="TMin">La menor torsión, kgf-cm.</param>
/// <param name="M2Max">El mayor momento alrededor del eje local 2, kgf-cm.</param>
/// <param name="M2Min">El menor momento alrededor del eje local 2, kgf-cm.</param>
/// <param name="M3Max">El mayor momento alrededor del eje local 3, kgf-cm.</param>
/// <param name="M3Min">El menor momento alrededor del eje local 3, kgf-cm.</param>
public sealed record EnvolventeEnEstacion(
    double Distancia, int Renglones, bool VariosPasos,
    double PMax, double PMin, double V2Max, double V2Min, double V3Max, double V3Min,
    double TMax, double TMin, double M2Max, double M2Min, double M3Max, double M3Min);

/// <summary>La revisión de la selección y las envolventes de las barras.</summary>
public static class CombinacionesDelModelo
{
    /// <summary>Dos estaciones a menos de esto son la misma, cm.</summary>
    public const double MismaEstacion = 0.5;

    private static string Texto(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>
    /// Revisa la selección contra el modelo: lo que falta, lo que no está analizado y lo que parece
    /// mal elegido (ver el encabezado del archivo).
    /// </summary>
    public static RevisionDeLaSeleccion Revisar(ModeloDeFuerzas m, SeleccionDeCombinaciones s)
    {
        var avisos = new List<string>();
        var faltantes = new List<string>();

        if (s.Diseno.Count == 0)
        {
            avisos.Add("No se eligió ninguna combinación de diseño: no hay envolventes con qué diseñar.");
        }

        foreach (var nombre in s.Nombres)
        {
            if (!m.Existe(nombre))
            {
                faltantes.Add(nombre);
                avisos.Add($"«{nombre}» no existe en el modelo: no se usa.");
                continue;
            }

            var estado = m.EstadoDe(nombre);

            if (estado != EstadoDelCaso.Terminado)
            {
                var sinTerminar = m.Terminos(nombre).Where(t => t.Caso.Estado != EstadoDelCaso.Terminado)
                    .Select(t => $"{t.Caso.Nombre} ({Estado(t.Caso.Estado)})").Distinct().ToList();
                avisos.Add($"«{nombre}» no está analizada" + (sinTerminar.Count > 0 ? ": " + string.Join(", ", sinTerminar) : $" ({Estado(estado)})")
                           + ". Corra el análisis en ETABS antes de diseñar.");
            }

            if (!m.Leidas.Contains(nombre))
            {
                faltantes.Add(nombre);
                avisos.Add($"«{nombre}»: no se leyeron sus resultados; no entra a ninguna envolvente.");
            }
        }

        foreach (var elegida in s.Diseno)
        {
            RevisarDeDiseno(m, elegida, avisos);
        }

        foreach (var nombre in s.Servicio.Where(m.Existe))
        {
            var terminos = m.Terminos(nombre);

            if (terminos.Any(t => Math.Abs(t.Factor - 1.0) > 1e-6))
            {
                avisos.Add($"«{nombre}» se eligió de servicio y tiene factores distintos de 1 ("
                           + string.Join(", ", terminos.Where(t => Math.Abs(t.Factor - 1.0) > 1e-6).Select(t => $"{Texto(t.Factor)}·{t.Caso.Nombre}"))
                           + "): en servicio el factor de carga es unitario (NTC-Cimentaciones 2023, 3.3.1).");
            }

            if (terminos.Any(t => t.Caso.Naturaleza == NaturalezaDeCarga.Sismo))
            {
                avisos.Add($"«{nombre}» se eligió de servicio e incluye sismo.");
            }
        }

        if (s.ParaCortanteGravitacional is { } vg && m.Existe(vg)
            && m.Terminos(vg).Any(t => t.Caso.Naturaleza is NaturalezaDeCarga.Sismo or NaturalezaDeCarga.Viento))
        {
            avisos.Add($"«{vg}» se eligió para el cortante gravitacional Vg (8.3.5.1) e incluye acciones laterales: debe ser solo de cargas gravitacionales.");
        }

        var r = new RevisionDeLaSeleccion
        {
            HayConQueDisenar = s.Diseno.Any(d => m.Existe(d.Nombre) && m.Leidas.Contains(d.Nombre))
        };
        r.Avisos.AddRange(avisos.Distinct());
        r.Faltantes.AddRange(faltantes.Distinct());
        return r;
    }

    private static void RevisarDeDiseno(ModeloDeFuerzas m, CombinacionElegida elegida, List<string> avisos)
    {
        var nombre = elegida.Nombre;

        if (!m.Existe(nombre))
        {
            return;
        }

        if (m.Combinacion(nombre) is null)
        {
            avisos.Add($"«{nombre}» es un CASO de carga, no una combinación: entraría a las envolventes de diseño sin factores de carga "
                       + "(NTC-Criterios y Acciones, 3.4). Elija las combinaciones factorizadas.");
        }

        var combo = m.Combinacion(nombre);

        if (combo is { Tipo: TipoDeCombinacion.Envolvente } && combo.Partes.Any(c => !c.EsCombinacion))
        {
            avisos.Add($"«{nombre}» es una envolvente que incluye casos sueltos sin combinar ("
                       + string.Join(", ", combo.Partes.Where(c => !c.EsCombinacion).Select(c => c.Nombre))
                       + "): se envolverían acciones sin factorar con las de diseño.");
        }

        var terminos = m.Terminos(nombre);

        if (terminos.Count == 0)
        {
            return;
        }

        var sismo = terminos.Any(t => t.Caso.Naturaleza == NaturalezaDeCarga.Sismo);
        var conocidos = terminos.All(t => t.Caso.Naturaleza != NaturalezaDeCarga.Desconocida);

        if (m.Combinacion(nombre) is not null && !sismo && terminos.All(t => Math.Abs(t.Factor - 1.0) < 1e-6))
        {
            avisos.Add($"«{nombre}» se eligió de diseño y todos sus factores son 1: parece una combinación de servicio.");
        }

        if (sismo && !elegida.ConSismo)
        {
            avisos.Add($"«{nombre}» incluye casos de sismo ({string.Join(", ", terminos.Where(t => t.Caso.Naturaleza == NaturalezaDeCarga.Sismo).Select(t => t.Caso.Nombre).Distinct())}) "
                       + "y no se marcó «con sismo»: no se aplicarían los requisitos sísmicos ni el FR del cortante con sismo.");
        }
        else if (!sismo && elegida.ConSismo && conocidos)
        {
            avisos.Add($"«{nombre}» se marcó «con sismo» y ninguno de sus casos es de sismo por su tipo en el modelo.");
        }

        var muertas = terminos.Where(t => t.Caso.Naturaleza == NaturalezaDeCarga.Muerta).Select(t => Math.Round(t.Factor, 4)).Distinct().ToList();

        if (muertas.Count == 1 && Math.Abs(muertas[0] - elegida.FactorDePermanentes) > 0.005)
        {
            avisos.Add($"En «{nombre}» las cargas muertas van con factor {Texto(muertas[0])} y se eligió {Texto(elegida.FactorDePermanentes)} "
                       + "para las permanentes de la cimentación.");
        }
    }

    /// <summary>
    /// Propone una selección con lo que dicen los tipos y los factores del modelo (no los nombres):
    /// de diseño, las combinaciones analizadas con algún factor distinto de 1 o con sismo (sin las
    /// envolventes de combinaciones que ya se proponen: para las columnas y las zapatas hacen falta
    /// las fuerzas simultáneas de cada combinación); de servicio, las de factores unitarios sin
    /// sismo que llevan carga muerta. El usuario la revisa.
    /// </summary>
    public static SeleccionDeCombinaciones Proponer(ModeloDeFuerzas m)
    {
        var diseno = new List<CombinacionElegida>();
        var servicio = new List<string>();

        foreach (var c in m.Combinaciones.Where(c => m.EstadoDe(c.Nombre) == EstadoDelCaso.Terminado))
        {
            var t = m.Terminos(c.Nombre);

            if (t.Count == 0)
            {
                continue;
            }

            var sismo = t.Any(x => x.Caso.Naturaleza == NaturalezaDeCarga.Sismo);
            var unitarios = t.All(x => Math.Abs(x.Factor - 1.0) < 1e-6);

            // Con todos los factores en 1 no es de diseño: de servicio si no lleva sismo (y lleva
            // muerta); con sismo es de servicio sísmico (desplazamientos), que aquí no se usa.
            if (unitarios)
            {
                if (!sismo && t.Any(x => x.Caso.Naturaleza == NaturalezaDeCarga.Muerta))
                {
                    servicio.Add(c.Nombre);
                }

                continue;
            }

            // Una envolvente que envuelve casos sueltos mezclaría acciones sin factorar (problema 10).
            if (c.Tipo == TipoDeCombinacion.Envolvente && c.Partes.Any(x => !x.EsCombinacion))
            {
                continue;
            }

            var muertas = t.Where(x => x.Caso.Naturaleza == NaturalezaDeCarga.Muerta).Select(x => Math.Round(x.Factor, 4)).Distinct().ToList();
            var factor = muertas.Count == 1 ? muertas[0] : sismo ? 1.1 : 1.3;
            diseno.Add(new CombinacionElegida(c.Nombre, sismo, factor));
        }

        // Una envolvente de combinaciones que ya están en la lista sobra.
        var nombres = diseno.Select(d => d.Nombre).ToHashSet(StringComparer.Ordinal);
        diseno.RemoveAll(d => m.Combinacion(d.Nombre) is { Tipo: TipoDeCombinacion.Envolvente } e
                              && e.Partes.All(x => x.EsCombinacion && nombres.Contains(x.Nombre)));

        return new SeleccionDeCombinaciones { Diseno = diseno, Servicio = servicio };
    }

    /// <summary>
    /// La envolvente de una barra con las combinaciones dadas, estación por estación (las que están a
    /// menos de 0.5 cm se juntan). Las combinaciones que la barra no trae se ignoran aquí: quien
    /// arma la envolvente las reporta (ver <see cref="Faltantes(BarraDelModelo, IEnumerable{string})"/>).
    /// </summary>
    public static IReadOnlyList<EnvolventeEnEstacion> Envolvente(BarraDelModelo barra, IEnumerable<string> combinaciones)
    {
        var renglones = new List<FuerzaEnEstacion>();

        foreach (var c in combinaciones.Distinct(StringComparer.Ordinal))
        {
            if (barra.Fuerzas.TryGetValue(c, out var lista))
            {
                renglones.AddRange(lista);
            }
        }

        return Envolver(renglones);
    }

    /// <summary>Las combinaciones de la lista que la barra no trae.</summary>
    public static IReadOnlyList<string> Faltantes(BarraDelModelo barra, IEnumerable<string> combinaciones) =>
        combinaciones.Distinct(StringComparer.Ordinal).Where(c => !barra.Fuerzas.TryGetValue(c, out var l) || l.Count == 0).ToList();

    /// <summary>Envuelve renglones sueltos estación por estación.</summary>
    public static IReadOnlyList<EnvolventeEnEstacion> Envolver(IEnumerable<FuerzaEnEstacion> renglones)
    {
        var orden = renglones.OrderBy(r => r.Distancia).ToList();
        var salida = new List<EnvolventeEnEstacion>();
        var i = 0;

        while (i < orden.Count)
        {
            var j = i;

            while (j + 1 < orden.Count && orden[j + 1].Distancia - orden[i].Distancia <= MismaEstacion)
            {
                j++;
            }

            var grupo = orden.GetRange(i, j - i + 1);
            salida.Add(new EnvolventeEnEstacion(
                grupo.Average(g => g.Distancia), grupo.Count, grupo.Select(g => g.Paso.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1,
                grupo.Max(g => g.P), grupo.Min(g => g.P), grupo.Max(g => g.V2), grupo.Min(g => g.V2),
                grupo.Max(g => g.V3), grupo.Min(g => g.V3), grupo.Max(g => g.T), grupo.Min(g => g.T),
                grupo.Max(g => g.M2), grupo.Min(g => g.M2), grupo.Max(g => g.M3), grupo.Min(g => g.M3)));
            i = j + 1;
        }

        return salida;
    }

    /// <summary>Cómo se dice un estado en un aviso.</summary>
    public static string Estado(EstadoDelCaso e) => e switch
    {
        EstadoDelCaso.SinCorrer => "sin correr",
        EstadoDelCaso.NoPudoIniciar => "no se pudo iniciar",
        EstadoDelCaso.SinTerminar => "sin terminar",
        EstadoDelCaso.Terminado => "terminado",
        _ => "estado desconocido"
    };
}
