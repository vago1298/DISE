using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS TABLEROS LEIDOS DE ETABS O SAP2000 EN LA MEMORIA (CAPITULO 3, SISTEMA DE PISO) (RONDA 27)
//
//  «cuando se agregue a la memoria de cálculo se agreguen imágenes de referencia». Después de la hoja LOSA EN DOS
//  DIRECCIONES (o de la RESUMEN de la nervada), si la copia trae losas leídas de ETABS o SAP2000 (LosasDelModelo), van:
//    1. la planta de cada piso con los tableros escogidos numerados y pintados por su estado (DibujoDeLosas.Planta);
//    2. de cada tipo de tablero (los iguales juntos; sin agrupar, de cada tablero) el dibujo del tablero con sus claros, sus
//       bordes achurados, sus franjas, sus momentos y su armado (losa maciza) o el corte de la nervadura con su armado
//       (nervada), hasta 12;
//    3. la tabla de resultados, un renglón por tipo (o por tablero), partida en tablas de 20 renglones.
//  La planta y los tableros van del tamaño en que caben dos por hoja con su pie (DosPorHoja, como las figuras del modelo); la
//  tabla, a todo lo ancho. Sin losas leídas no sale nada: la hoja del libro va como siempre.
// ============================================================================

internal sealed class LosasEnLaMemoria : IDibujoDeLaMemoria
{
    /// <summary>Cuántos dibujos de tablero van a lo más.</summary>
    public const int TablerosMaximos = 12;

    /// <summary>Cuántos renglones por tabla.</summary>
    public const int RenglonesPorTabla = 20;

    public string Nombre => "los tableros leídos de ETABS o SAP2000 (planta, tableros y resultados)";

    public bool PuedeLlevar(LibroConFormato libro, string hoja) =>
        LosasEnLaVista.HojaDelLibro(libro.Hojas.Select(h => h.Nombre).ToList()) is { } h && string.Equals(h, hoja.Trim(), StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        var sistemas = hoja.OtrosLibros.SelectMany(SistemasDeCargas.DelLibro).ToList();
        var app = LosasEnLaVista.Leer(hoja.Calculo, hoja.Hoja.Nombre, sistemas);
        return Figuras(app, avisos);
    }

    /// <summary>Las figuras de lo calculado (sin el libro: para las pruebas).</summary>
    public static IReadOnlyList<FiguraDeCadLink> Figuras(LosasApp? app, List<string> avisos)
    {
        if (app?.Leidas is not { } leidas || !app.Elegidos.Any())
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        var res = new List<FiguraDeCadLink>();
        var sistema = app.Nervada ? "losa nervada" : "losa maciza";
        var origen = leidas.ProgramaYVersion + (leidas.ArchivoCorto.Length > 0 ? $", {leidas.ArchivoCorto}" : string.Empty);
        var huella = app.Huella;

        foreach (var piso in app.Pisos.Where(p => app.Elegidos.Any(t => t.Planta.Piso == p)))
        {
            var e = DibujoDeLosas.Planta(app, piso);
            res.Add(new FiguraDeCadLink($"Planta de {piso}: tableros de {sistema} leídos de {origen}, numerados y pintados por su estado", new[] { e }, huella + "|planta|" + piso)
            {
                DosPorHoja = true,
            });
        }

        var tipicos = app.Elegidos.Where(t => t.Tipico).ToList();

        foreach (var t in tipicos.Take(TablerosMaximos))
        {
            var iguales = app.Elegidos.Count(x => x.Grupo.Length > 0 && x.Grupo == t.Grupo);
            var cuales = iguales > 1 ? $" ({t.Grupo}: {string.Join(", ", app.Elegidos.Where(x => x.Grupo == t.Grupo).Select(x => x.Nombre))})" : string.Empty;

            if (t.Maciza is not null)
            {
                res.Add(new FiguraDeCadLink($"Tablero {t.Nombre}{cuales}: claros, bordes continuos (achurados) y discontinuos, franjas, momentos de diseño y armado",
                    new[] { DibujoDeLosas.Tablero(t) }, huella + "|tablero|" + t.Clave) { DosPorHoja = true, Notas = Notas(t) });
            }
            else if (t.DatosNervada is not null)
            {
                res.Add(new FiguraDeCadLink($"Tablero {t.Nombre}{cuales}: corte de la losa nervada con sus nervaduras, el firme y el armado",
                    new[] { DibujoDeLosas.CorteNervada(t) }, huella + "|nervada|" + t.Clave) { DosPorHoja = true, Notas = Notas(t) });
            }
        }

        if (tipicos.Count > TablerosMaximos)
        {
            avisos.Add($"De los {tipicos.Count} tipos de tablero van dibujados los primeros {TablerosMaximos}; todos van en la tabla de resultados.");
        }

        var renglones = tipicos.Select(t => DibujoDeLosas.Renglon(t, Math.Max(1, app.Elegidos.Count(x => x.Grupo.Length > 0 && x.Grupo == t.Grupo)))).ToList();
        var partes = (int)Math.Ceiling(renglones.Count / (double)RenglonesPorTabla);

        for (var i = 0; i < partes; i++)
        {
            var trozo = renglones.Skip(i * RenglonesPorTabla).Take(RenglonesPorTabla).ToList();
            var pie = $"Resultados del diseño de los tableros de {sistema} (NTC-Concreto 2023)" + (partes > 1 ? $", {i + 1} de {partes}" : string.Empty);
            res.Add(new FiguraDeCadLink(pie, new[] { DibujoDeLosas.Tabla(DibujoDeLosas.Encabezados(app.Nervada), trozo) }, huella + "|tabla|" + i.ToString(CultureInfo.InvariantCulture))
            {
                Notas = i == partes - 1 ? NotasDeLaTabla(app) : Array.Empty<string>(),
            });
        }

        return res;
    }

    private static IReadOnlyList<string> Notas(TableroDeLaVista t)
    {
        var n = new List<string>();

        if (t.Maciza is { } m)
        {
            n.Add($"Cortante a d del paño: Vu = {m.Resultado.Vu:0} kg/m ≤ VcR = {m.Resultado.VcR:0} kg/m. Gobierna: {m.Gobierna?.Concepto} (D/C {m.DemandaCapacidad:0.00}).");

            if (m.RequiereFlecha)
            {
                n.Add($"h = {m.Tablero.Espesor:0.#} cm menor que el de la tabla 6.7.3.1.2 ({m.Resultado.EspesorMinimo:0.0} cm): la flecha se revisa en la hoja FLECHAS.");
            }
        }
        else if (t.Nervada is { } r)
        {
            n.Add($"Gobierna: {r.Gobierna?.Concepto} (D/C {Math.Min(r.Gobierna?.DC ?? 0, 99):0.00}). Revisiones que no cumplen: {r.Revisiones.Count(x => !x.Cumple && !x.Revisar)}.");

            if (r.RequiereFlecha)
            {
                n.Add("El espesor de igual inercia es menor que el de la tabla 6.7.3.1.1: revise las flechas.");
            }
        }

        return n;
    }

    private static IReadOnlyList<string> NotasDeLaTabla(LosasApp app)
    {
        var n = new List<string>
        {
            app.Nervada
                ? "Método directo con las fracciones de la tabla 6.7.2.6.4.2, nervaduras y zona maciza, punzonamiento a d/2 del paño y de la zona maciza (libro LOSA NERVADA 2D SIN CAPITEL)."
                : "Momentos con los coeficientes de la tabla 3.4.2.1 y la distribución de 3.4.3.1 entre tableros vecinos; flexión con el peralte de cada lecho, esquinas (6.7.7.3.1), cortante y espesor mínimo (tabla 6.7.3.1.2).",
            "Cargas sin factorizar del modelo (patrones y Shell Uniform Load Sets) o del análisis de cargas; el peso propio lo calcula CadLink con h·γ. Las flechas van en la hoja FLECHAS.",
        };
        var iguales = app.Elegidos.Count() - app.Elegidos.Count(t => t.Tipico);

        if (iguales > 0)
        {
            n.Add($"Los tableros iguales (mismos claros, espesor, bordes, cargas y armado) van en un solo renglón: {app.Elegidos.Count()} tableros en {app.Elegidos.Count(t => t.Tipico)} tipos.");
        }

        return n;
    }
}
