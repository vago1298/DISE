using System.Globalization;

namespace CadLink.Diseno;

/// <summary>
/// Una varilla corrugada del catálogo mexicano, nombrada por octavos de pulgada: «#4» mide 4/8".
/// </summary>
/// <remarks>
/// El diámetro sale de la fórmula y no de una tabla escrita a mano: la varilla número n mide n/8
/// de pulgada exactos. Es la misma regla de <c>Varilla.DiametrosCm</c> de la aplicación, que ya
/// encontró una tabla redondeada que dejaba el área del #2 un 12 % baja; aquí no se repite el
/// error y <c>tools/validar.py</c> comprueba que las dos tablas den los mismos diámetros.
/// </remarks>
/// <param name="Octavos">El número de la varilla: 2.5, 3, 4, 5, 6, 8, 10, 12.</param>
public sealed record VarillaCorrugada(double Octavos)
{
    /// <summary>Como se escribe en los planos: «#4», «#2.5».</summary>
    public string Nombre => "#" + Octavos.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Diámetro nominal, db, en cm.</summary>
    public double DiametroCm => Octavos / 8.0 * 2.54;

    /// <summary>Área nominal, en cm².</summary>
    public double AreaCm2 => Math.PI * DiametroCm * DiametroCm / 4.0;

    /// <summary>Peso, en kg/m, con el peso volumétrico del acero (7 850 kg/m³).</summary>
    public double PesoKgPorMetro => AreaCm2 * 1e-4 * 7850.0;

    public override string ToString() => Nombre;
}

/// <summary>Las varillas que se consiguen en México y su búsqueda por nombre.</summary>
public static class CatalogoVarillas
{
    /// <summary>
    /// Todo el catálogo, de menor a mayor. El #2 es alambrón liso, que solo se usa en estribos de
    /// castillos y dalas; el #2.5 es el estribo usual de vigas y columnas pequeñas.
    /// </summary>
    public static readonly IReadOnlyList<VarillaCorrugada> Todas = new[]
    {
        new VarillaCorrugada(2), new VarillaCorrugada(2.5), new VarillaCorrugada(3), new VarillaCorrugada(4),
        new VarillaCorrugada(5), new VarillaCorrugada(6), new VarillaCorrugada(8), new VarillaCorrugada(10),
        new VarillaCorrugada(12)
    };

    /// <summary>Las que se proponen como refuerzo longitudinal de vigas, columnas y muros: del #3 al #12.</summary>
    public static IReadOnlyList<VarillaCorrugada> Longitudinales => Todas.Where(v => v.Octavos >= 3).ToList();

    /// <summary>Las que se proponen como estribos: del #2.5 al #5.</summary>
    public static IReadOnlyList<VarillaCorrugada> DeEstribos => Todas.Where(v => v.Octavos >= 2.5 && v.Octavos <= 5).ToList();

    /// <summary>
    /// La varilla con ese nombre, en cualquier forma de captura: «4», «#4», «No. 4», «var 4»,
    /// «#2.5». Null si no es del catálogo: nunca se inventa un diámetro.
    /// </summary>
    public static VarillaCorrugada? Por(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return null;
        }

        var t = nombre.Trim().ToUpperInvariant().Replace(" ", string.Empty);
        var i = t.IndexOf('#');
        i = i >= 0 ? i + 1 : 0;

        while (i < t.Length && !char.IsDigit(t[i]))
        {
            i++;
        }

        var j = i;

        while (j < t.Length && (char.IsDigit(t[j]) || t[j] == '.'))
        {
            j++;
        }

        if (j == i || !double.TryParse(t[i..j].TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
        {
            return null;
        }

        return Todas.FirstOrDefault(v => Math.Abs(v.Octavos - n) < 1e-9);
    }

    /// <summary>La varilla del número dado; lanza si no es del catálogo.</summary>
    public static VarillaCorrugada Numero(double octavos) =>
        Todas.FirstOrDefault(v => Math.Abs(v.Octavos - octavos) < 1e-9)
        ?? throw new ArgumentOutOfRangeException(nameof(octavos), octavos, "No es una varilla del catálogo mexicano.");
}
