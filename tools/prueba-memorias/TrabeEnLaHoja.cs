using System.Globalization;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [19] EL ARMADO DE LA TRABE (HOJA TRABE): EL ALZADO Y LOS CORTES EN LA VISTA DE LA HOJA Y EN LA MEMORIA
//
//  Con «TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm» tal cual, en memoria (el archivo no se toca). Lo que
//  se espera se lee aqui de las celdas de la hoja por su direccion (F25…F32, B66:G71, B77:G85, X62, X71, X83,
//  X84, X91, X123, X124, F99, F105) y se cuenta con formulas de esta prueba, no con las del dibujo. Los datos
//  se cambian con LibroCalculo.Escribir, como cuando el usuario escribe en la vista.
//
//  «dotnet run -- trabe» corre solo esta seccion; «dotnet run -- trabe-demo [CARPETA]» escribe las paginas de
//  ejemplo (la hoja en claro y en oscuro, y la figura de la memoria con su EMF vuelto a dibujar).
// ============================================================================

internal static partial class PruebaTrabe
{
    public const string LibroTrabes = "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm";
    private const string HojaTrabe = "TRABE";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private sealed record Libro(string Ruta, LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones);

    private static Libro Abrir(string ruta) => new(ruta, LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), BotonesMacro.Leer(ruta));

    private static AppDeHoja App(Libro l, string hoja = HojaTrabe) =>
        AppDeHoja.Armar(l.Calc, l.Formato, hoja, Path.GetFileName(l.Ruta), l.Botones.GetValueOrDefault(hoja));

    private static string Pagina(AppDeHoja app, bool oscuro = false) =>
        GeneradorApp.Html(app, Path.GetFileNameWithoutExtension(app.Libro), new[] { app.Hoja }, oscuro);

    private static void Escribir(Libro l, int f, int c, string v, string hoja = HojaTrabe)
    {
        if (!l.Calc.Escribir(hoja, f, c, v, out var error))
        {
            throw new InvalidOperationException($"no se pudo escribir {hoja}!{LibroConFormato.NombreColumna(c)}{f}: {error}");
        }
    }

    private static double N(Libro l, int f, int c, string hoja = HojaTrabe) => l.Calc.Valor(hoja, f, c) switch
    {
        double d => d,
        string s when double.TryParse(s, NumberStyles.Float, Inv, out var d) => d,
        _ => double.NaN,
    };

    /// <summary>Escribe las paginas de ejemplo (claro y oscuro) y la figura de la memoria.</summary>
    public static int Demo(string carpetaHojas, string salida)
    {
        Directory.CreateDirectory(salida);
        var l = Abrir(Path.Combine(carpetaHojas, LibroTrabes));
        var app = App(l);

        foreach (var oscuro in new[] { false, true })
        {
            var archivo = Path.Combine(salida, $"trabe-{(oscuro ? "oscuro" : "claro")}.html");
            File.WriteAllText(archivo, Pagina(app, oscuro), new UTF8Encoding(false));
            Console.WriteLine(archivo);
        }

        // Un caso con apoyos extremos y tres ramas, para verlo.
        Escribir(l, 31, 6, "EXTREMO");
        Escribir(l, 32, 6, "EXTREMO");
        Escribir(l, 91, 24, "3");
        var otra = Path.Combine(salida, "trabe-extremos-claro.html");
        File.WriteAllText(otra, Pagina(App(l)), new UTF8Encoding(false));
        Console.WriteLine(otra);
        return 0;
    }
}
