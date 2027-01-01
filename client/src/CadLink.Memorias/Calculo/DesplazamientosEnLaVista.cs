using System.Globalization;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA VISTA DE DESPLAZAMIENTOS HORIZONTALES: CADA TABLA CON SU MODELO 3D A UN LADO (RONDA 22)
//
//  «que cada tabla tenga a lado su modelo 3D de cómo se mueve». En la app de la hoja DESPLAZAMIENTOS HORIZONTALES del libro de sismo
//  (la que tiene las cuatro tablas de DesplazamientosDeHoja), cada una de las cuatro tablas (servicio X y Y, colapso X y Y) lleva a su
//  derecha el modelo deformado por su caso, animado como los modos (Salida/DesplazamientosHtml), con lo que leyo de ETABS o de SAP2000
//  el boton de CadLink (DesplazamientosDeEtabs, en la parte de CadLink de la copia). Antes de leer, en su lugar va el boton.
//
//  Aqui solo se junta lo que hace falta: cual TablaApp es cual tabla de la hoja (la que empieza a lo mas tres renglones abajo de su
//  rotulo «DIRECCIÓN X/Y»), lo leido, los nombres de los casos (los escritos en la vista o los de siempre) y si el modelo cambio.
//  Va como una parte de su apartado (antes de la primera tabla), y GeneradorApp pone cada tabla con su 3D.
// ============================================================================

/// <summary>Lo de la vista de DESPLAZAMIENTOS HORIZONTALES: las cuatro tablas, lo leido de ETABS o SAP2000 y los nombres de los casos.</summary>
public sealed class DesplazamientosApp
{
    public string Hoja { get; init; } = string.Empty;

    /// <summary>Las tablas de la hoja (DesplazamientosDeHoja), en su orden.</summary>
    public IReadOnlyList<DesplazamientosDeUnaDireccion> Tablas { get; init; } = Array.Empty<DesplazamientosDeUnaDireccion>();

    /// <summary>El papel («servicio-x»…) de cada TablaApp, por su primer renglon.</summary>
    public IReadOnlyDictionary<int, string> RolPorFila { get; init; } = new Dictionary<int, string>();

    /// <summary>Lo leido del programa, o null si todavia no.</summary>
    public DesplazamientosDeEtabs? Leidos { get; init; }

    /// <summary>El aviso de que el archivo del modelo cambio desde que se leyo, o null.</summary>
    public string? Viejo { get; init; }

    /// <summary>Lo escrito en la vista para el nombre de cada caso (en el orden de DesplazamientosDeEtabs.Roles), o vacio.</summary>
    public IReadOnlyList<string> Escritos { get; init; } = Array.Empty<string>();

    /// <summary>El nombre que se busca de cada caso: el escrito o el de siempre.</summary>
    public string Buscado(RolDeDesplazamientos r)
    {
        var i = DesplazamientosDeEtabs.Roles.ToList().IndexOf(r);
        return i >= 0 && i < Escritos.Count && Escritos[i].Length > 0 ? Escritos[i] : r.PorOmision;
    }

    /// <summary>La tabla de la hoja de un papel, o null.</summary>
    public DesplazamientosDeUnaDireccion? Tabla(string rol) =>
        DesplazamientosDeEtabs.Roles.FirstOrDefault(r => r.Rol == rol) is { } r ? Tablas.FirstOrDefault(t => t.Estado == r.Estado && t.Direccion == r.Direccion) : null;

    /// <summary>El papel de una tabla de la app, o null si no es una de las cuatro.</summary>
    public string? RolDe(TablaApp t) => RolPorFila.TryGetValue(t.Fila1, out var r) ? r : null;

    /// <summary>Ronda 23: las secciones leidas con los desplazamientos (la parte de CadLink de la copia), o null: la vista «Extruido».</summary>
    public SeccionesDelModelo? Secciones { get; init; }

    /// <summary>Ronda 23: lo escogido en la vista («lineas» o «extruido», el dato de CadLink de la hoja), o null si nunca se escogio.</summary>
    public string? Estilo { get; init; }

    /// <summary>
    /// Para la firma de la pagina: cambia si se leyo otra cosa (tambien las secciones) o si cambian los nombres escritos. Lo escogido
    /// («Líneas» o «Extruido») no: lo cambia la pagina misma.
    /// </summary>
    public string Huella => (Leidos?.Huella ?? "sin") + "|" + string.Join(",", Escritos) + "|" + (Viejo is null ? "" : "viejo") + (Secciones is { } s ? "|sec:" + s.Huella : string.Empty);
}

public static class DesplazamientosEnLaVista
{
    /// <summary>
    /// Lo de la vista si la hoja es la de DESPLAZAMIENTOS HORIZONTALES del libro de sismo (con sus tablas de la hoja y la hoja CORTANTE
    /// BASAL X) y sus tablas estan en la app; null en las demas.
    /// </summary>
    public static DesplazamientosApp? Leer(LibroCalculo calc, string hoja, IReadOnlyList<BloqueApp> bloques)
    {
        if (!hoja.Trim().StartsWith("DESPLAZAMIENTOS", StringComparison.OrdinalIgnoreCase)
            || !calc.Hojas.Any(h => h.Nombre.Trim().StartsWith("CORTANTE BASAL", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        IReadOnlyList<DesplazamientosDeUnaDireccion> tablas;

        try
        {
            tablas = DesplazamientosDeHoja.Leer(calc, hoja);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or ArgumentException)
        {
            return null;
        }

        var enLaApp = bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        var roles = new Dictionary<int, string>();

        foreach (var t in tablas)
        {
            if (DesplazamientosDeEtabs.Rol(t.Estado, t.Direccion) is { } r && enLaApp.FirstOrDefault(a => a.Fila1 > t.Fila && a.Fila1 <= t.Fila + 3) is { } a
                && !roles.ContainsKey(a.Fila1) && !roles.ContainsValue(r.Rol))
            {
                roles[a.Fila1] = r.Rol;
            }
        }

        if (roles.Count == 0)
        {
            return null;
        }

        var leidos = calc.DesplazamientosLeidos(hoja);
        return new DesplazamientosApp
        {
            Hoja = hoja,
            Tablas = tablas,
            RolPorFila = roles,
            Leidos = leidos,
            Viejo = leidos?.Viejo(),
            Escritos = DesplazamientosDeEtabs.Roles.Select(r => calc.Dato(hoja, r.Dato) ?? string.Empty).ToList(),
            Secciones = calc.SeccionesLeidas(),
            Estilo = EstiloDeVista3D.Escogido(calc, hoja),
        };
    }

    /// <summary>La pone en el apartado de la primera de sus tablas, antes de ella.</summary>
    public static void Poner(List<BloqueApp> bloques, DesplazamientosApp? d)
    {
        if (d is null)
        {
            return;
        }

        foreach (var b in bloques)
        {
            var i = b.Partes.FindIndex(p => p is TablaApp t && d.RolDe(t) is not null);

            if (i >= 0)
            {
                // Despues de las notas de arriba de la tabla (el titulo de servicio y «Derivas obtenidas de ETABS…»), justo antes de ella.
                b.Partes.Insert(i, d);
                return;
            }
        }
    }

    internal static string N(double v, string formato = "0.###") => v.ToString(formato, CultureInfo.InvariantCulture);
}
