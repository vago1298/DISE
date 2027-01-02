using System.Globalization;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS DESPLAZAMIENTOS DE SERVICIO Y DE COLAPSO DE LA HOJA (MDOC CFE 2015, 3.3.7.1 Y 3.3.7.2)
//
//  En «1. ANALISIS SISMICO DINAMICO.xlsm» la hoja DESPLAZAMIENTOS HORIZONTALES trae cuatro tablas, las que
//  llena la macro ETABS_Actualizar_Todo (modulo DERIVAS) con la tabla Story Drifts de ETABS:
//    - servicio (3.3.7.1), casos SERVICIO X / SERVICIO Y: «DIRECCIÓN X» en el renglon 7 y «DIRECCIÓN Y» en el 22;
//    - colapso (3.3.7.2), casos SX_DIN / SY_DIN: renglones 42 y 56, con «Q=» (J40) del sistema estructural.
//  Cada renglon es un entrepiso («Base - PB», «PB - 1er Niv»…) con su ALTURA (m), el limite (Өservicio u
//  Өcolapso), «∆real (mm)» (el desplazamiento del nivel de arriba del entrepiso, el que da ETABS: acumulado
//  desde la base), «Өreal» (la distorsion) y, en colapso, «Өdiseño» = Өreal·Q, la que se revisa.
//
//  Aqui se leen esas tablas para dibujar como se mueve el edificio en la memoria (Salida/DesplazamientosEnLaMemoria).
//  CadLink no calcula nada del MDOC: lee lo que dice la hoja (con el motor de formulas de CadLink o los valores
//  de Excel). LAS TABLAS SE RECONOCEN POR SU CONTENIDO: el rotulo «DIRECCIÓN X» o «DIRECCIÓN Y» con «ENTREPISO»,
//  «ALTURA» y «∆real» en el mismo renglon; el estado lo dice el encabezado del limite («Өservicio» / «Өcolapso»)
//  o, si no, el titulo de arriba («… SERVICIO …» / «… COLAPSO …»). Los renglones sin altura (los niveles que la
//  obra no tiene) no cuentan.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un entrepiso de una tabla de desplazamientos de la hoja.</summary>
/// <param name="Nombre">«PB - 1er Niv».</param>
/// <param name="Nivel">El nivel de arriba del entrepiso («1er Niv»), el que se desplaza Desplazamiento.</param>
/// <param name="Altura">La altura del entrepiso, m.</param>
/// <param name="Desplazamiento">El desplazamiento del nivel de arriba como lo da la hoja («∆real», mm).</param>
/// <param name="Distorsion">La distorsion que se revisa: Өreal en servicio, Өdiseño (Өreal·Q) en colapso.</param>
/// <param name="Limite">La distorsion permisible de la hoja (Өservicio u Өcolapso).</param>
/// <param name="Revision">Lo que dice «¿CUMPLE?», o null.</param>
/// <param name="Fila">El renglon de la hoja.</param>
public sealed record EntrepisoDesplazado(string Nombre, string Nivel, double Altura, double Desplazamiento, double Distorsion, double Limite,
    string? Revision, int Fila);

/// <summary>Una tabla de desplazamientos de la hoja: un estado limite en una direccion.</summary>
public sealed class DesplazamientosDeUnaDireccion
{
    /// <summary>«servicio» o «colapso».</summary>
    public string Estado { get; init; } = string.Empty;

    /// <summary>«X» o «Y».</summary>
    public string Direccion { get; init; } = string.Empty;

    public string Hoja { get; init; } = string.Empty;

    /// <summary>La celda del rotulo «DIRECCIÓN X» (renglon y columna).</summary>
    public int Fila { get; init; }

    public int Columna { get; init; }

    /// <summary>Los entrepisos de abajo hacia arriba (solo los que tienen altura).</summary>
    public IReadOnlyList<EntrepisoDesplazado> Entrepisos { get; init; } = Array.Empty<EntrepisoDesplazado>();

    /// <summary>
    /// Por cuanto se multiplican los desplazamientos de la hoja para revisar: 1 en servicio; en colapso, Q (Өdiseño / Өreal, o
    /// el «Q=» de la hoja).
    /// </summary>
    public double Factor { get; init; } = 1;

    /// <summary>La celda de «Q=» de la hoja, si la hay (colapso).</summary>
    public string? CeldaFactor { get; init; }

    public bool EsColapso => Estado == "colapso";

    /// <summary>El entrepiso con la mayor distorsion (la que se revisa), o null sin entrepisos.</summary>
    public EntrepisoDesplazado? Gobierna => Entrepisos.Count == 0 ? null : Entrepisos.MaxBy(e => e.Distorsion);

    /// <summary>El entrepiso con la mayor razon distorsion / limite.</summary>
    public EntrepisoDesplazado? MasCercaDelLimite => Entrepisos.Where(e => e.Limite > 0).MaxBy(e => e.Distorsion / e.Limite) ?? Gobierna;

    /// <summary>El desplazamiento que se dibuja de cada nivel, mm: el de la hoja por el factor (en colapso, el de diseño).</summary>
    public double DesplazamientoDeDiseno(EntrepisoDesplazado e) => e.Desplazamiento * Factor;

    /// <summary>Todos los entrepisos cumplen (la distorsion no pasa del limite).</summary>
    public bool Cumple => Entrepisos.All(e => e.Limite <= 0 || e.Distorsion <= e.Limite * (1 + 1e-9));
}

public static class DesplazamientosDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Las tablas de desplazamientos de la hoja (servicio y colapso, X y Y), en el orden de la hoja; con «solo», las que tienen
    /// su rotulo «DIRECCIÓN …» dentro de alguno de esos rangos. Vacio si la hoja no las tiene. Nunca lanza por un dato mal escrito.
    /// </summary>
    public static IReadOnlyList<DesplazamientosDeUnaDireccion> Leer(LibroCalculo calc, string hoja, IReadOnlyList<RangoCeldas>? solo = null)
    {
        ArgumentNullException.ThrowIfNull(calc);

        if (calc.Hoja(hoja) is null)
        {
            return Array.Empty<DesplazamientosDeUnaDireccion>();
        }

        var v = calc.Valores(hoja, new RangoCeldas(1, 1, 2000, 60));
        string? T(int f, int c) => v.TryGetValue((f, c), out var o) && o is string s && s.Trim().Length > 0 ? s.Trim() : null;
        double? N(int f, int c) => v.TryGetValue((f, c), out var o) && o is double d && double.IsFinite(d) ? d : null;
        string Nt(int f, int c) => T(f, c) is { } s ? SismoDeHoja.Normal(s) : string.Empty;

        var res = new List<DesplazamientosDeUnaDireccion>();

        foreach (var ((f, c), _) in v.OrderBy(x => x.Key.Fila).ThenBy(x => x.Key.Columna))
        {
            var rotulo = Nt(f, c);

            if (rotulo is not ("direccion x" or "direccion y"))
            {
                continue;
            }

            if (solo is { Count: > 0 } && !solo.Any(r => r.Contiene(f, c)))
            {
                continue;
            }

            // Los encabezados, en el mismo renglon a la derecha.
            int? Col(Func<string, bool> es)
            {
                for (var k = c + 1; k <= c + 14; k++)
                {
                    if (es(Nt(f, k)))
                    {
                        return k;
                    }
                }

                return null;
            }

            var cEntrepiso = Col(t => t.StartsWith("entrepiso", StringComparison.Ordinal));
            var cAltura = Col(t => t.StartsWith("altura", StringComparison.Ordinal));
            var cReal = Col(t => t.Contains("real (mm)", StringComparison.Ordinal) || t is "∆real" or "δreal");
            var cLimite = Col(t => t.EndsWith("servicio", StringComparison.Ordinal) || t.EndsWith("colapso", StringComparison.Ordinal));
            var cDistReal = Col(t => t.Length > 1 && t.EndsWith("real", StringComparison.Ordinal) && !t.Contains('%') && !t.Contains("mm", StringComparison.Ordinal));
            var cDistDiseno = Col(t => t.Length > 1 && (t.EndsWith("diseno", StringComparison.Ordinal)) && !t.Contains('%'));
            var cRevision = Col(t => t.Contains("cumple", StringComparison.Ordinal));

            if (cEntrepiso is null || cAltura is null || cReal is null || cDistReal is null)
            {
                continue;
            }

            var estado = cLimite is { } cl && Nt(f, cl).EndsWith("colapso", StringComparison.Ordinal) ? "colapso"
                : cLimite is { } cl2 && Nt(f, cl2).EndsWith("servicio", StringComparison.Ordinal) ? "servicio"
                : TituloDeArriba(v, f) ?? (cDistDiseno is null ? "servicio" : "colapso");

            var entrepisos = new List<EntrepisoDesplazado>();

            for (var r = f + 1; r <= f + 60; r++)
            {
                // Se acaba en el siguiente rotulo o en un renglon sin entrepiso ni altura.
                if (Nt(r, c) is "direccion x" or "direccion y" || (T(r, cEntrepiso.Value) is null && N(r, cAltura.Value) is null))
                {
                    break;
                }

                if (N(r, cAltura.Value) is not { } h || h <= 0 || N(r, cReal.Value) is not { } u)
                {
                    continue;
                }

                var nombre = T(r, cEntrepiso.Value) ?? $"Entrepiso {entrepisos.Count + 1}";
                var distReal = N(r, cDistReal.Value) ?? 0;
                var dist = cDistDiseno is { } cd && N(r, cd) is { } dd ? dd : distReal;
                var limite = cLimite is { } cli && N(r, cli) is { } li ? li : 0;
                entrepisos.Add(new EntrepisoDesplazado(nombre, NivelDeArriba(nombre, entrepisos.Count + 1), h, u, dist, limite,
                    cRevision is { } cr ? T(r, cr) : null, r));
            }

            // El factor de colapso: el «Q=» de la hoja (arriba de la tabla) o Өdiseño / Өreal del primer entrepiso que se mueve.
            var factor = 1.0;
            string? celdaFactor = null;

            if (estado == "colapso")
            {
                if (BuscarQ(v, f, hoja) is { } q)
                {
                    (factor, celdaFactor) = q;
                }
                else if (cDistDiseno is { } cd2 && entrepisos.Select(e => (e.Fila, R: N(e.Fila, cDistReal.Value) ?? 0, D: N(e.Fila, cd2) ?? 0))
                             .FirstOrDefault(x => x.R > 0) is { R: > 0 } x)
                {
                    factor = x.D / x.R;
                }
            }

            res.Add(new DesplazamientosDeUnaDireccion
            {
                Estado = estado,
                Direccion = rotulo.EndsWith('x') ? "X" : "Y",
                Hoja = hoja,
                Fila = f,
                Columna = c,
                Entrepisos = entrepisos,
                Factor = factor > 0 && double.IsFinite(factor) ? factor : 1,
                CeldaFactor = celdaFactor,
            });
        }

        return res;
    }

    /// <summary>«PB - 1er Niv» → «1er Niv»; «10mo Niv-» o sin guion → «Nivel n».</summary>
    internal static string NivelDeArriba(string entrepiso, int n)
    {
        var i = entrepiso.LastIndexOf('-');
        var arriba = i >= 0 ? entrepiso[(i + 1)..].Trim() : string.Empty;
        return arriba.Length > 0 ? arriba : "Nivel " + n.ToString(Inv);
    }

    // El titulo de arriba de la tabla (a lo mas 10 renglones): «… COLAPSO» o «… SERVICIO / LIMITACIÓN DE DAÑOS …».
    private static string? TituloDeArriba(Dictionary<(int Fila, int Columna), object?> v, int fila)
    {
        foreach (var o in v.Where(x => x.Key.Fila < fila && x.Key.Fila >= fila - 10).OrderByDescending(x => x.Key.Fila).Select(x => x.Value))
        {
            if (o is not string s)
            {
                continue;
            }

            var t = SismoDeHoja.Normal(s);

            if (t.Contains("colapso", StringComparison.Ordinal))
            {
                return "colapso";
            }

            if (t.Contains("servicio", StringComparison.Ordinal) || t.Contains("limitacion de danos", StringComparison.Ordinal))
            {
                return "servicio";
            }
        }

        return null;
    }

    // «Q=» con un numero a su derecha, a lo mas 6 renglones arriba de la tabla.
    private static (double Q, string Celda)? BuscarQ(Dictionary<(int Fila, int Columna), object?> v, int fila, string hoja)
    {
        foreach (var ((f, c), o) in v.Where(x => x.Key.Fila < fila && x.Key.Fila >= fila - 6).OrderByDescending(x => x.Key.Fila))
        {
            if (o is string s && SismoDeHoja.Normal(s).Replace(" ", string.Empty, StringComparison.Ordinal) is "q=" or "q"
                && v.TryGetValue((f, c + 1), out var q) && q is double d && d > 0 && double.IsFinite(d))
            {
                return (d, hoja + "!" + LibroConFormato.NombreColumna(c + 1) + f.ToString(Inv));
            }
        }

        return null;
    }
}
