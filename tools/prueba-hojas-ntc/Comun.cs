using System.Globalization;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Pruebas.HojasNtc;

// ============================================================================
//  LO QUE USAN TODAS LAS PRUEBAS DE LIBROS: ABRIR, LEER Y ESCRIBIR POR NOMBRE, Y LA REVISION
//  QUE TODO LIBRO NUEVO TIENE QUE PASAR
//
//  Los libros se abren de client/src/CadLink.App/Plantillas/Hojas, que es de donde los toma
//  CadLink. Se calculan con LibroCalculo, el motor de formulas de la vista de la hoja: lo que
//  aqui da un numero es lo que el usuario ve en CadLink. Escribir un dato (Escribir) solo cambia
//  el libro en memoria; el archivo no se toca.
//
//  Los nombres definidos de las hojas («co_fc», «za_B») son la forma de hablar de una celda sin
//  depender de en que renglon quedo: las pruebas leen y escriben por nombre.
// ============================================================================

internal static partial class Programa
{
    /// <summary>La carpeta de los libros de la empresa (y de los nuevos).</summary>
    private static string CarpetaHojas
    {
        get
        {
            // Para correr estas pruebas desde otra carpeta (una copia de la prueba fuera del
            // repositorio): CADLINK_HOJAS dice donde estan los libros.
            if (Environment.GetEnvironmentVariable("CADLINK_HOJAS") is { Length: > 0 } fuera && Directory.Exists(fuera))
            {
                return fuera;
            }

            var d = new DirectoryInfo(AppContext.BaseDirectory);

            while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "client", "src", "CadLink.App", "Plantillas", "Hojas")))
            {
                d = d.Parent;
            }

            return d is null
                ? throw new DirectoryNotFoundException("No se encontró client/src/CadLink.App/Plantillas/Hojas.")
                : Path.Combine(d.FullName, "client", "src", "CadLink.App", "Plantillas", "Hojas");
        }
    }

    private static string RutaDeLibro(string archivo) => Path.Combine(CarpetaHojas, archivo);

    /// <summary>El libro calculado por CadLink (cada llamada lo lee de nuevo: sin datos escritos antes).</summary>
    private static LibroCalculo Calculo(string archivo) => LibroCalculo.Abrir(RutaDeLibro(archivo));

    /// <summary>Hoja, renglón y columna de un nombre definido que es una celda o un rango (el de arriba a la izquierda).</summary>
    private static (string Hoja, int Fila, int Columna) Donde(LibroCalculo l, string nombre)
    {
        var n = l.NombresDefinidosParaPrueba().FirstOrDefault(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase));

        if (n.Nombre is null)
        {
            throw new KeyNotFoundException($"El libro no tiene el nombre «{nombre}».");
        }

        var m = Regex.Match(n.Formula, @"^=?(?:'(?<h>(?:[^']|'')+)'|(?<h>[^!]+))!\$?(?<c>[A-Z]{1,3})\$?(?<f>\d+)");

        if (!m.Success)
        {
            throw new FormatException($"El nombre «{nombre}» no es una celda: {n.Formula}");
        }

        return (m.Groups["h"].Value.Replace("''", "'"), int.Parse(m.Groups["f"].Value, CultureInfo.InvariantCulture),
            m.Groups["c"].Value.Aggregate(0, (k, ch) => (k * 26) + (ch - 'A' + 1)));
    }

    /// <summary>Lo que vale un nombre (su celda), calculado por CadLink.</summary>
    private static object? Valor(LibroCalculo l, string nombre)
    {
        var (h, f, c) = Donde(l, nombre);
        return l.Valor(h, f, c);
    }

    /// <summary>Lo que vale un nombre como número; NaN si no es número (un error, un texto).</summary>
    private static double Num(LibroCalculo l, string nombre) => Valor(l, nombre) is double d ? d : double.NaN;

    /// <summary>Lo que vale un nombre como texto.</summary>
    private static string Txt(LibroCalculo l, string nombre) => Convert.ToString(Valor(l, nombre), CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>Escribe un dato por su nombre (como lo escribiría el usuario en la vista de la hoja).</summary>
    private static void Escribir(LibroCalculo l, string nombre, object valor)
    {
        var (h, f, c) = Donde(l, nombre);
        var texto = valor is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(valor, CultureInfo.InvariantCulture) ?? string.Empty;

        if (!l.Escribir(h, f, c, texto, out var error))
        {
            throw new InvalidOperationException($"No se pudo escribir «{texto}» en {nombre}: {error}");
        }
    }

    /// <summary>Lo que vale una celda («COLUMNA», «C20»).</summary>
    private static object? Celda(LibroCalculo l, string hoja, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return l.Valor(hoja, f, c);
    }

    /// <summary>
    /// Lo que todo libro nuevo tiene que cumplir, con sus datos de ejemplo:
    ///   - CadLink calcula todas sus fórmulas (no usa funciones que el motor no conozca);
    ///   - ninguna fórmula de las hojas visibles da error (#¡VALOR!, #¡DIV/0!, #¿NOMBRE?, #¡REF!,
    ///     #¡NUM!); #N/A se permite, que es como se dejan fuera de una gráfica los puntos que no van;
    ///   - cada hoja visible se ve como app (AppDeHoja), con datos y resultados, y las revisiones
    ///     salen en verde o en rojo;
    ///   - cada hoja visible tiene área de impresión (para la memoria);
    ///   - las gráficas se leen (CadLink las dibuja en vivo);
    ///   - si lleva el diagrama de interacción 3D, sus nombres apuntan a rangos que existen.
    /// </summary>
    private static void RevisarLibroNuevo(string archivo, int minimoDeDatos = 3)
    {
        var ruta = RutaDeLibro(archivo);
        Check($"{archivo}: está en Plantillas/Hojas", File.Exists(ruta));

        if (!File.Exists(ruta))
        {
            return;
        }

        var l = LibroCalculo.Abrir(ruta);
        Check($"{archivo}: CadLink calcula todas sus fórmulas", l.CalculaTodo,
            string.Join(", ", l.NoSoportadas.Concat(l.Invalidas.Take(5))));

        var formato = LibroConFormato.Abrir(ruta);
        var visibles = formato.Hojas.Where(h => !h.Oculta).ToList();
        Check($"{archivo}: tiene hojas visibles", visibles.Count > 0);

        foreach (var info in visibles)
        {
            var valores = l.ValoresDeFormulas(info.Nombre);
            var errores = valores.Where(kv => kv.Value is ErrorExcel e && e.Texto != "#N/A")
                .Select(kv => $"{LibroConFormato.NombreColumna(kv.Key.Columna)}{kv.Key.Fila} {((ErrorExcel)kv.Value!).Texto}").ToList();
            Check($"{archivo} · {info.Nombre}: ninguna fórmula da error con los datos de ejemplo", errores.Count == 0,
                string.Join(", ", errores.Take(8)) + (errores.Count > 8 ? $" … y {errores.Count - 8} más" : string.Empty));
            Check($"{archivo} · {info.Nombre}: tiene área de impresión", info.AreaDeImpresion.Count > 0);

            var app = AppDeHoja.Armar(l, formato, info.Nombre, archivo);
            Check($"{archivo} · {info.Nombre}: se ve como app, con datos y resultados ({app.Datos} datos, {app.Resultados} resultados)",
                app.Resultados > 0 && (app.Datos >= minimoDeDatos || info.Nombre != visibles[0].Nombre));

            var hoja = formato.Hoja(info.Nombre)!;

            foreach (var g in hoja.Graficas)
            {
                Check($"{archivo} · {info.Nombre}: la gráfica «{g.Titulo}» se lee, con {g.Series.Count} serie(s)", g.Series.Count > 0);
            }

            var revisiones = app.Celdas.Where(c => c.Texto is "CUMPLE" or "NO CUMPLE").ToList();

            if (revisiones.Count > 0)
            {
                Check($"{archivo} · {info.Nombre}: sus {revisiones.Count} revisiones salen en verde o en rojo",
                    revisiones.All(c => c.Estado is "cumple" or "no-cumple"));
            }
        }

        // Los colores de los dos temas de la app, los de STRUCTURAL DESIGN: las gráficas llevan el del
        // tema claro (el papel) y CadLink_Colores da el par del oscuro de cada uno (AppDeHoja lo cambia).
        var colores = visibles.SelectMany(h => formato.Hoja(h.Nombre)!.Graficas).SelectMany(g => g.Series)
            .SelectMany(s => new[] { s.Color, s.ColorMarcador }).OfType<string>().Select(c => c.ToUpperInvariant()).Distinct().ToList();

        if (colores.Count > 0)
        {
            var hay = formato.Nombres.TryGetValue("CadLink_Colores", out var nc);
            Check($"{archivo}: tiene CadLink_Colores (el par del tema oscuro de cada color de sus gráficas)", hay);

            if (hay)
            {
                string? Hex(int f, int c) => Convert.ToString(l.Valor(nc.Hoja, f, c), CultureInfo.InvariantCulture)?.Trim().ToUpperInvariant();
                var pares = Enumerable.Range(nc.Rango.Fila1, nc.Rango.Filas)
                    .Select(f => (Claro: Hex(f, nc.Rango.Columna2 - 1), Oscuro: Hex(f, nc.Rango.Columna2))).ToList();
                Check($"{archivo}: CadLink_Colores son pares «RRGGBB» (claro y oscuro)",
                    nc.Rango.Columnas >= 2 && pares.All(p => p.Claro is { } a && Regex.IsMatch(a, "^[0-9A-F]{6}$") && p.Oscuro is { } b && Regex.IsMatch(b, "^[0-9A-F]{6}$")),
                    string.Join(", ", pares.Select(p => $"{p.Claro}/{p.Oscuro}")));
                var sinPar = colores.Where(c => pares.All(p => p.Claro != c)).ToList();
                Check($"{archivo}: cada color de sus gráficas ({colores.Count}) tiene su par del tema oscuro", sinPar.Count == 0, string.Join(", ", sinPar));
            }
        }

        if (formato.Nombres.ContainsKey("CadLink_3D"))
        {
            foreach (var n in new[] { "CadLink_3D", "CadLink_3D_Seccion", "CadLink_3D_Barras", "CadLink_3D_Demandas", "CadLink_3D_Vista" })
            {
                Check($"{archivo}: el diagrama 3D tiene su nombre «{n}»", formato.Nombres.ContainsKey(n));
            }

            if (formato.Nombres.TryGetValue("CadLink_3D_Seccion", out var s))
            {
                var claves = Enumerable.Range(s.Rango.Fila1, s.Rango.Filas).Select(f => Convert.ToString(l.Valor(s.Hoja, f, s.Rango.Columna1), CultureInfo.InvariantCulture)).ToList();
                var forma = Enumerable.Range(s.Rango.Fila1, s.Rango.Filas).Where(f => Equals(l.Valor(s.Hoja, f, s.Rango.Columna1), "Forma"))
                    .Select(f => Convert.ToString(l.Valor(s.Hoja, f, s.Rango.Columna1 + 1), CultureInfo.InvariantCulture)).FirstOrDefault();
                Check($"{archivo}: la sección del diagrama 3D dice su forma ({forma})", forma is "RECTANGULAR" or "CIRCULAR" or "POLIGONAL",
                    string.Join(", ", claves));
            }
        }
    }
}
