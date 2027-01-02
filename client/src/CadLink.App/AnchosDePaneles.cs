using System.Text.Json;

namespace CadLink.App;

/// <summary>
/// Ronda 28: el ancho que el usuario le dejó a los paneles que se ajustan con su barra (GridSplitter): la lista de la izquierda y
/// el panel de la derecha de «Memorias de cálculo», y el panel de los apartados de «Hojas de cálculo».
/// </summary>
/// <remarks>
/// Va en %LOCALAPPDATA%\CadLink\paneles.json, como el tema (Tema.cs, preferencias.json) y los datos del ingeniero: es del usuario y
/// de su máquina, no del proyecto. Un archivo aparte y no preferencias.json, porque Tema.Guardar escribe ese archivo entero con solo
/// su dato. Sin WPF: lo compila también tools/prueba-app-compila. Cualquier falla al leer o escribir se traga: sin el archivo, los
/// anchos de siempre.
/// </remarks>
public static class AnchosDePaneles
{
    /// <summary>La lista de secciones de la izquierda de la pestaña de memorias.</summary>
    public const string MemoriaIzquierda = "MemoriaIzquierda";

    /// <summary>El panel de la sección elegida, a la derecha de la pestaña de memorias.</summary>
    public const string MemoriaDerecha = "MemoriaDerecha";

    /// <summary>El panel de los apartados de la pestaña «Hojas de cálculo».</summary>
    public const string HojasIzquierda = "HojasIzquierda";

    /// <summary>El archivo de siempre.</summary>
    public static string Ruta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "paneles.json");

    /// <summary>Los anchos guardados (en píxeles independientes del dispositivo); vacío si no hay archivo o no se entiende.</summary>
    public static Dictionary<string, double> Leer(string? ruta = null)
    {
        var res = new Dictionary<string, double>(StringComparer.Ordinal);

        try
        {
            var r = ruta ?? Ruta;

            if (!File.Exists(r))
            {
                return res;
            }

            var leidos = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(r));

            foreach (var (k, v) in leidos ?? new Dictionary<string, double>())
            {
                if (double.IsFinite(v) && v > 0)
                {
                    res[k] = v;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            res.Clear();
        }

        return res;
    }

    /// <summary>Guarda un ancho junto a los demás. Si no se puede, no pasa nada (solo no se recordará).</summary>
    public static void Guardar(string panel, double ancho, string? ruta = null)
    {
        if (!double.IsFinite(ancho) || ancho <= 0)
        {
            return;
        }

        try
        {
            var r = ruta ?? Ruta;
            var todos = Leer(r);
            todos[panel] = Math.Round(ancho, 1);
            var dir = Path.GetDirectoryName(r);

            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(r, JsonSerializer.Serialize(todos, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    /// <summary>Olvida el ancho de un panel (vuelve al de siempre).</summary>
    public static void Olvidar(string panel, string? ruta = null)
    {
        try
        {
            var r = ruta ?? Ruta;
            var todos = Leer(r);

            if (todos.Remove(panel) && File.Exists(r))
            {
                File.WriteAllText(r, JsonSerializer.Serialize(todos, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    /// <summary>El ancho guardado dentro de los límites del panel (el archivo pudo quedar de otra pantalla), o null si no hay.</summary>
    public static double? Dentro(IReadOnlyDictionary<string, double> anchos, string panel, double minimo, double maximo) =>
        anchos.TryGetValue(panel, out var v) && double.IsFinite(v) && v > 0 ? Math.Clamp(v, minimo, Math.Max(minimo, maximo)) : null;
}
