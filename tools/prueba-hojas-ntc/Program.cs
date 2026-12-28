using System.Globalization;
using System.Reflection;

namespace CadLink.Pruebas.HojasNtc;

/// <summary>Marca un método de pruebas: se corre en ese orden y con ese título.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class SeccionAttribute : Attribute
{
    public SeccionAttribute(int orden, string titulo)
    {
        Orden = orden;
        Titulo = titulo;
    }

    public int Orden { get; }

    public string Titulo { get; }
}

/// <summary>
/// La prueba de las hojas de cálculo del diseño con las NTC 2023 (Plantillas/Hojas).
/// </summary>
/// <remarks>
/// Las secciones son métodos estáticos privados de esta clase parcial marcados con
/// <see cref="SeccionAttribute"/>, uno o varios por archivo de libro. Se descubren por reflexión:
/// agregar un libro es agregar su archivo, sin tocar este.
/// </remarks>
internal static partial class Programa
{
    private static readonly List<string> Fallos = new();

    private static int _comprobaciones;

    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        Console.WriteLine("============================================================");
        Console.WriteLine(" Prueba de las hojas de cálculo con las NTC 2023");
        Console.WriteLine("============================================================");

        var secciones = typeof(Programa)
            .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Select(m => (Metodo: m, Marca: m.GetCustomAttribute<SeccionAttribute>()))
            .Where(x => x.Marca is not null)
            .OrderBy(x => x.Marca!.Orden)
            .ThenBy(x => x.Metodo.Name, StringComparer.Ordinal)
            .ToList();

        var filtros = args.Select(a => a.ToLowerInvariant()).ToList();

        foreach (var (metodo, marca) in secciones)
        {
            var nombre = (marca!.Titulo + " " + metodo.Name).ToLowerInvariant();

            if (filtros.Count > 0 && !filtros.Any(f => nombre.Contains(f, StringComparison.Ordinal)))
            {
                continue;
            }

            Console.WriteLine();
            Console.WriteLine("-- " + marca.Titulo + " --");

            try
            {
                metodo.Invoke(null, null);
            }
            catch (TargetInvocationException e)
            {
                Check($"{marca.Titulo}: la sección terminó sin excepciones", false, e.InnerException?.ToString() ?? e.ToString());
            }
        }

        Console.WriteLine();
        Console.WriteLine("============================================================");

        if (Fallos.Count > 0)
        {
            Console.WriteLine($" FALLARON {Fallos.Count} de {_comprobaciones}:");

            foreach (var f in Fallos)
            {
                Console.WriteLine("   - " + f);
            }

            Console.WriteLine("============================================================");
            return 1;
        }

        Console.WriteLine($" TODAS LAS COMPROBACIONES PASARON ({_comprobaciones})");
        Console.WriteLine("============================================================");
        return 0;
    }

    private static void Check(string nombre, bool ok, string detalle = "")
    {
        _comprobaciones++;
        Console.WriteLine((ok ? "  OK    " : "  FALLA ") + nombre + (ok || detalle.Length == 0 ? "" : "  -> " + detalle));

        if (!ok)
        {
            Fallos.Add(nombre + (detalle.Length == 0 ? "" : "  -> " + detalle));
        }
    }

    private static void Igual(string nombre, object? dio, object? esperado) =>
        Check(nombre, Equals(dio, esperado), $"esperaba «{esperado}» y dio «{dio}»");

    /// <summary>Iguales con tolerancia absoluta.</summary>
    private static void Casi(string nombre, double dio, double esperado, double tol = 1e-9) =>
        Check(nombre, Math.Abs(dio - esperado) <= tol, $"esperaba {esperado} y dio {dio}");

    /// <summary>Iguales con tolerancia relativa: 0.001 es una parte en mil.</summary>
    private static void CasiRel(string nombre, double dio, double esperado, double tolRel = 1e-3) =>
        Check(nombre, Math.Abs(dio - esperado) <= tolRel * Math.Max(1e-12, Math.Abs(esperado)),
            $"esperaba {esperado} y dio {dio} ({(esperado == 0 ? 0 : (dio - esperado) / esperado * 100):0.###} %)");
}
