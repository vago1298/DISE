using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// BORRAR VARILLAS por su tipo de armadura: las de los tipos que se marquen, o todas. Se puede
/// limitar a las que puso CadLink y a las piezas seleccionadas. Una transaccion: un Ctrl+Z las regresa.
/// </summary>
/// <remarks>
/// Solo varillas sueltas (Rebar). Las de un armado de area o de camino (Area/Path Reinforcement) son
/// parte de su sistema y no se borran una por una: se borra el sistema.
/// </remarks>
internal static class BorrarVarillas
{
    /// <summary>Un tipo de armadura que hay en el modelo y cuantas varillas lo usan.</summary>
    public sealed record TipoEnUso(long Id, string Nombre, int Todas, int DeCadLink);

    /// <summary>Si la varilla la puso CadLink: su comentario lleva la marca.</summary>
    public static bool EsDeCadLink(Element e) =>
        Llave.EsNuestra(e.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString());

    /// <summary>
    /// Las varillas del modelo, o solo las de esas piezas: las que estan seleccionadas o las que
    /// alojan las piezas seleccionadas.
    /// </summary>
    public static List<Rebar> Varillas(Document doc, ICollection<long>? soloDe)
    {
        var res = new List<Rebar>();

        foreach (var e in new FilteredElementCollector(doc).OfClass(typeof(Rebar)).WhereElementIsNotElementType())
        {
            if (e is not Rebar rb)
            {
                continue;
            }

            if (soloDe is { Count: > 0 })
            {
                long anfitrion;

                try
                {
                    anfitrion = rb.GetHostId().Value;
                }
                catch (Exception)
                {
                    anfitrion = -1;
                }

                if (!soloDe.Contains(rb.Id.Value) && !soloDe.Contains(anfitrion))
                {
                    continue;
                }
            }

            res.Add(rb);
        }

        return res;
    }

    /// <summary>De que se aloja la varilla: el elemento que la tiene.</summary>
    public enum Anfitrion
    {
        /// <summary>Cualquiera: la opcion general.</summary>
        Todas,

        /// <summary>Trabes y vigas (Structural Framing).</summary>
        Framing,

        /// <summary>Columnas (Structural Columns).</summary>
        Columns
    }

    /// <summary>Solo las varillas que aloja esa categoria.</summary>
    public static List<Rebar> DeAnfitrion(Document doc, IEnumerable<Rebar> varillas, Anfitrion a)
    {
        if (a == Anfitrion.Todas)
        {
            return varillas.ToList();
        }

        var cat = a == Anfitrion.Framing ? BuiltInCategory.OST_StructuralFraming : BuiltInCategory.OST_StructuralColumns;
        var cache = new Dictionary<long, bool>();

        return varillas.Where(v =>
        {
            long id;

            try
            {
                id = v.GetHostId().Value;
            }
            catch (Exception)
            {
                return false;
            }

            if (!cache.TryGetValue(id, out var es))
            {
                es = doc.GetElement(new ElementId(id)) is { Category: { } c } && c.BuiltInCategory == cat;
                cache[id] = es;
            }

            return es;
        }).ToList();
    }

    /// <summary>Los tipos de armadura en uso, con sus cuentas, ordenados por nombre.</summary>
    public static List<TipoEnUso> Tipos(Document doc, IEnumerable<Rebar> varillas)
    {
        return varillas
            .GroupBy(v => v.GetTypeId().Value)
            .Select(g => new TipoEnUso(
                g.Key,
                doc.GetElement(new ElementId(g.Key))?.Name ?? $"(tipo {g.Key})",
                g.Count(),
                g.Count(EsDeCadLink)))
            .OrderBy(t => t.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Las varillas que se van a borrar con lo elegido.</summary>
    public static List<Rebar> Elegidas(IEnumerable<Rebar> varillas, ICollection<long> tipos, bool soloCadLink) =>
        varillas.Where(v => tipos.Contains(v.GetTypeId().Value) && (!soloCadLink || EsDeCadLink(v))).ToList();

    /// <summary>Las borra en una transaccion. Devuelve cuantas se borraron, o -1 y el motivo.</summary>
    public static (int Borradas, string Error) Borrar(Document doc, IReadOnlyCollection<Rebar> varillas)
    {
        if (varillas.Count == 0)
        {
            return (0, string.Empty);
        }

        using var t = new Transaction(doc, "Borrar varillas (CadLink)");
        t.Start();

        try
        {
            var ids = varillas.Select(v => v.Id).ToList();
            doc.Delete(ids);
            t.Commit();
            return (ids.Count, string.Empty);
        }
        catch (Exception e)
        {
            t.RollBack();
            return (-1, e.Message);
        }
    }
}
