using Autodesk.Revit.DB;
using CadLink.Revit.Nucleo;

namespace CadLink.Revit;

/// <summary>
/// Lo que hace el ENLACE EN VIVO cuando CadLink guarda: rehace el armado de los tipos de Revit YA
/// ARMADOS con una seccion que cambio, con los tipos de armadura que se eligieron la ultima vez, y
/// actualiza sus cortes y alzados si ya existian. Lo que no estaba armado no se arma solo.
/// </summary>
internal static class ActualizarEnVivo
{
    public sealed record Resultado(ResultadoArmado Armado, List<string> Secciones, int Tipos, int Cortes);

    public static Resultado Aplicar(Document doc, ArchivoArmadoJson archivo, ISet<string> cambiadas)
    {
        var tipos = Armador.TiposArmables(doc, out var piezas);
        var trabajo = new List<Armador.TrabajoPorTipo>();
        var secciones = new List<string>();

        foreach (var t in tipos.Where(t => t.YaArmadas > 0))
        {
            var tipo = doc.GetElement(new ElementId(t.Id));
            var a = VistaCortes.SeccionDe(t, tipo is null ? null : Despiece.DescripcionDe(tipo), archivo.Armados);

            if (a is null || !cambiadas.Contains(a.Id.Trim()) || !piezas.TryGetValue(t.Id, out var deEste) || deEste.Count == 0)
            {
                continue;
            }

            // Vertical en un pilar y tendida en una viga, como al armar por tipo.
            var clase = t.Clase == ClasePieza.Columna ? "Columna" : "Trabe";

            if (a.EsHorizontal != (clase == "Trabe"))
            {
                a = JsonClone(a);
                a.Tipo = clase;
            }

            trabajo.Add(new Armador.TrabajoPorTipo(t.Nombre, deEste, a));

            if (!secciones.Contains(a.Id.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                secciones.Add(a.Id.Trim());
            }
        }

        if (trabajo.Count == 0)
        {
            return new Resultado(new ResultadoArmado(), secciones, 0, 0);
        }

        // Los tipos de armadura que se eligieron en la tabla la ultima vez; si no hay, por diametro.
        var elegidos = ArchivoVarillas.Leer();
        var porNombre = Armador.TiposDeVarilla(doc)
            .GroupBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        long? TipoDe(ArmadoJson a, VarillaArmada v) =>
            elegidos.TryGetValue(VistaArmadoPorTipo.LlaveDeVarilla(a, v), out var n) && porNombre.TryGetValue(n, out var id) ? id : null;

        var r = Armador.EjecutarPorTipo(doc, trabajo, TipoDe, true, false, Armador.TraslapeColumnas);

        // LOS CORTES Y ALZADOS QUE YA EXISTIAN de esas secciones se rehacen en su misma hoja.
        var vistas = new FilteredElementCollector(doc).OfClass(typeof(ViewSection))
            .Select(v => v.Name ?? string.Empty).ToList();

        bool TieneCorte(string id) => vistas.Any(n =>
            n.StartsWith($"Corte {id}", StringComparison.OrdinalIgnoreCase) || n.StartsWith($"Alzado {id} ", StringComparison.OrdinalIgnoreCase));

        var pedidos = trabajo
            .Where(w => TieneCorte(w.Armado.Id.Trim()))
            .GroupBy(w => w.Armado.Id.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.First().Armado, g.First().Piezas[0], string.Empty))
            .ToList();

        var cortes = 0;

        if (pedidos.Count > 0)
        {
            var (rc, hechas) = Armador.Cortes(doc, pedidos, true);
            cortes = hechas.Count;
            r.Errores.AddRange(rc.Errores);
        }

        return new Resultado(r, secciones, trabajo.Count, cortes);
    }

    private static ArmadoJson JsonClone(ArmadoJson a) =>
        System.Text.Json.JsonSerializer.Deserialize<ArmadoJson>(System.Text.Json.JsonSerializer.Serialize(a)) ?? a;
}
