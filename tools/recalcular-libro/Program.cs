using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;

namespace CadLink.Herramientas.Recalcular;

// ============================================================================
//  RECALCULAR UN LIBRO CON EL MOTOR DE CADLINK
//
//  Uso:
//      recalcular-libro LIBRO                    recalcula y guarda en el mismo archivo
//      recalcular-libro LIBRO --revisar          solo informa (no escribe nada)
//      recalcular-libro LIBRO --celdas "TRABE!F55,'Hoja con espacios'!C3"
//                                                imprime lo que calcula CadLink en esas celdas
//
//  POR QUÉ HACE FALTA. Las correcciones de los libros se hacen sobre su XML, para no tocar nada
//  más del archivo (macros, botones, formato). Al cambiar una fórmula, el resultado que Excel
//  guardó al lado se queda viejo, y CadLink lo usa de dos maneras: la memoria y la app de la hoja
//  lo muestran si no recalculan, y la prueba de las memorias compara sus cuentas contra él. Con el
//  mismo motor de la aplicación (LibroCalculo + EscritorLibro) se escriben solo los resultados que
//  cambiaron y se pide a Excel recalcular al abrir.
//
//  LO QUE SE COMPRUEBA ANTES DE DAR POR BUENO EL ARCHIVO:
//    - que el motor calcule todas las fórmulas (sin funciones que no conozca ni fórmulas que no
//      entienda): si no, el resultado guardado de esas celdas sería el de CadLink adivinando;
//    - que xl/vbaProject.bin (las macros) quede byte por byte igual: el usuario pidió dejar las
//      macros intactas, todas;
//    - que fuera de las hojas y de workbook.xml (donde va fullCalcOnLoad) ninguna parte cambie;
//    - que, vuelto a abrir, CadLink dé exactamente lo que quedó guardado.
// ============================================================================

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0 || !File.Exists(args[0]))
        {
            Console.Error.WriteLine("Uso: recalcular-libro LIBRO.xlsm [--revisar] [--celdas \"Hoja!A1,Hoja!B2\"]");
            return 2;
        }

        var ruta = Path.GetFullPath(args[0]);
        var revisar = args.Contains("--revisar");
        var celdas = Opcion(args, "--celdas");
        var ok = true;

        var antes = Partes(ruta);
        var libro = LibroCalculo.Abrir(ruta);
        var cmp = libro.CompararConExcel(60);
        Console.WriteLine($"{Path.GetFileName(ruta)}: {libro.Hojas.Count} hoja(s), {cmp.Formulas} fórmula(s).");

        if (!libro.CalculaTodo)
        {
            ok = false;
            Console.WriteLine("  NO CALCULA TODO:");

            foreach (var f in libro.NoSoportadas)
            {
                Console.WriteLine($"    función que el motor no conoce: {f}");
            }

            foreach (var f in libro.Invalidas.Take(20))
            {
                Console.WriteLine($"    fórmula que no entiende: {f}");
            }
        }

        Console.WriteLine($"  contra lo guardado: {cmp.Iguales} de {cmp.Formulas} iguales, {cmp.SinResultadoDeExcel} sin resultado guardado, {cmp.Diferentes.Count} distintos (se listan hasta 60):");

        foreach (var d in cmp.Diferentes)
        {
            Console.WriteLine($"    {d.Hoja}!{d.Celda}: guardado {Texto(d.Excel)} -> CadLink {Texto(d.CadLink)}   ={d.Formula}");
        }

        if (celdas is not null)
        {
            ImprimirCeldas(libro, celdas);
        }

        if (revisar)
        {
            Console.WriteLine("  (--revisar: no se escribió nada)");
            return ok ? 0 : 1;
        }

        libro.Guardar(ruta);
        var despues = Partes(ruta);

        // Las macros y todo lo que no son hojas ni workbook.xml deben quedar idénticos.
        foreach (var (nombre, hash) in antes)
        {
            if (!despues.TryGetValue(nombre, out var h2))
            {
                ok = false;
                Console.WriteLine($"  FALTA la parte {nombre} después de guardar.");
                continue;
            }

            var esperable = nombre.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)
                            || nombre.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase)
                            || nombre.Equals("xl/calcChain.xml", StringComparison.OrdinalIgnoreCase);

            if (hash != h2 && !esperable)
            {
                ok = false;
                Console.WriteLine($"  CAMBIÓ {nombre}, que no debía cambiar.");
            }
        }

        foreach (var nombre in despues.Keys.Except(antes.Keys))
        {
            Console.WriteLine($"  parte nueva: {nombre}");
        }

        if (antes.TryGetValue("xl/vbaProject.bin", out var vba))
        {
            var igual = despues.TryGetValue("xl/vbaProject.bin", out var vba2) && vba == vba2;
            ok &= igual;
            Console.WriteLine(igual ? "  macros (xl/vbaProject.bin): idénticas" : "  MACROS CAMBIADAS (xl/vbaProject.bin)");
        }

        var otra = LibroCalculo.Abrir(ruta);
        var cmp2 = otra.CompararConExcel(20);
        var todoIgual = cmp2.Diferentes.Count == 0;
        ok &= todoIgual;
        Console.WriteLine($"  vuelto a abrir: {cmp2.Iguales} de {cmp2.Formulas} iguales a lo guardado" + (todoIgual ? "" : $", {cmp2.Diferentes.Count} DISTINTOS"));

        foreach (var d in cmp2.Diferentes)
        {
            Console.WriteLine($"    {d.Hoja}!{d.Celda}: guardado {Texto(d.Excel)} -> CadLink {Texto(d.CadLink)}");
        }

        Console.WriteLine(ok ? "  LISTO" : "  HAY PROBLEMAS (ver arriba)");
        return ok ? 0 : 1;
    }

    private static string? Opcion(string[] args, string nombre)
    {
        var i = Array.IndexOf(args, nombre);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>El hash de cada parte del paquete, para saber cuáles cambiaron.</summary>
    private static Dictionary<string, string> Partes(string ruta)
    {
        using var zip = ZipFile.OpenRead(ruta);
        var salida = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var e in zip.Entries)
        {
            using var s = e.Open();
            salida[e.FullName] = Convert.ToHexString(SHA256.HashData(s));
        }

        return salida;
    }

    private static void ImprimirCeldas(LibroCalculo libro, string lista)
    {
        foreach (var r in lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var m = Regex.Match(r, @"^(?:'(?<h>[^']+)'|(?<h>[^!]+))!\$?(?<c>[A-Za-z]{1,3})\$?(?<f>\d+)$");

            if (!m.Success)
            {
                Console.WriteLine($"  {r}: no es una referencia «Hoja!A1»");
                continue;
            }

            var hoja = m.Groups["h"].Value;
            var col = m.Groups["c"].Value.ToUpperInvariant().Aggregate(0, (n, ch) => (n * 26) + (ch - 'A' + 1));
            var fila = int.Parse(m.Groups["f"].Value, CultureInfo.InvariantCulture);
            Console.WriteLine($"  {r} = {Texto(libro.Valor(hoja, fila, col))}");
        }
    }

    private static string Texto(object? v) => v switch
    {
        null => "(vacía)",
        double d => d.ToString("G10", CultureInfo.InvariantCulture),
        string s => "«" + s + "»",
        _ => v.ToString() ?? string.Empty
    };
}
