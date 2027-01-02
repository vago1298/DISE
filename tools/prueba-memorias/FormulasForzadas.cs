using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [23] ESCRIBIR A MANO SOBRE LAS FORMULAS QUE EL LIBRO PRESENTA COMO DATO
//
//  «arréglalo para que deje a mano»: la cantidad de bastones (G77, G81, G85) y «Colocar» de la piel (F98)
//  de la hoja TRABE, y las celdas verdes de Conexiones de Acero que traen una formula por omision. Se
//  escribe encima como en Excel (el resultado tiene que ser el de recalcular todo el libro desde cero con
//  ese valor), «↺ automático» vuelve a poner la formula del libro, y lo forzado se guarda en el libro (la
//  formula, en la parte de CadLink), se vuelve a abrir, se exporta y lo ven las macros.
//
//  «dotnet run -- forzar» corre solo esta seccion; «dotnet run -- forzables» cuenta, libro por libro, las
//  celdas que la regla deja forzar (el inventario del reporte forzar9.md).
// ============================================================================

internal static partial class PruebaForzar
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Por libro y hoja visible: el color de los datos, las formulas con ese color y las notas que dicen que se puede forzar.</summary>
    public static int Inventario(string carpetaHojas)
    {
        var nota = new Regex(@"forzar|sobrescrib|escriba un n[uú]mero|por omisi[oó]n", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var total = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var formato = LibroConFormato.Abrir(ruta);
            var enLibro = 0;
            var lineas = new List<string>();

            foreach (var info in formato.Hojas.Where(h => !h.Oculta))
            {
                if (formato.Hoja(info.Nombre) is not { } hf)
                {
                    continue;
                }

                var celdas = CeldasForzables.De(calc, formato, info.Nombre);
                var area = TablaDeHoja.RangoDeVista(formato, hf) ?? new RangoCeldas(1, 1, 1, 1);
                var columnas = Enumerable.Range(area.Columna1, area.Columnas).Where(c => !hf.ColumnasOcultas.Contains(c) && hf.AnchoColumna(c) > 0.01).ToList();
                var filas = Enumerable.Range(area.Fila1, area.Filas).Where(f => !hf.FilasOcultas.Contains(f) && hf.AltoFila(f) >= 0.5).ToList();
                var color = CeldasForzables.ColorDeDatos(calc, formato, hf, filas, columnas);
                var notas = hf.Celdas.Where(kv => kv.Value.Valor is string s && nota.IsMatch(s)).Select(kv => LibroConFormato.NombreColumna(kv.Key.Columna) + kv.Key.Fila.ToString(Inv)).ToList();

                if (celdas.Count == 0 && notas.Count == 0)
                {
                    continue;
                }

                var datosDelColor = color is null ? 0 : filas.Sum(f => columnas.Count(c => calc.Clase(info.Nombre, f, c) == ClaseDeCelda.Valor && calc.EsDato(info.Nombre, f, c)
                    && string.Equals(formato.Estilos.Estilo(hf.EstiloEn(f, c)).Relleno, color, StringComparison.OrdinalIgnoreCase)));
                enLibro += celdas.Count;
                lineas.Add($"    {info.Nombre}: color {color ?? "—"} ({datosDelColor} datos con él), {celdas.Count} forzables"
                           + (celdas.Count > 0 ? " (" + string.Join(", ", celdas.Take(14).Select(x => LibroConFormato.NombreColumna(x.Columna) + x.Fila.ToString(Inv))) + (celdas.Count > 14 ? ", …" : string.Empty) + ")" : string.Empty)
                           + (notas.Count > 0 ? $"; notas que lo dicen: {string.Join(", ", notas.Take(8))}" : string.Empty));
            }

            total += enLibro;
            Console.WriteLine($"{Path.GetFileName(ruta)}: {enLibro}");
            lineas.ForEach(Console.WriteLine);
        }

        Console.WriteLine($"TOTAL: {total}");
        return 0;
    }
}
