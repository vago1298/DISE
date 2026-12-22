using System.Globalization;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LAS SECCIONES QUE TRAE UN LIBRO DE CALCULO (CASTILLOS Y CADENAS)
//
//  El libro «6. Cadenas y Castillos» tiene una tabla con una seccion por renglon: ID, t, h,
//  r, f'c, varillas (dos diametros), estribo y separacion. CadLink la lee y pasa cada seccion
//  a la pestaña «Secciones Concreto», con su ID, para dibujarla sin capturarla dos veces.
//
//  La tabla se encuentra por sus encabezados («ID», «t (cm)», «h (cm)»...), no por su lugar:
//  si se agregan renglones o columnas al libro, se sigue leyendo. Los renglones ocultos y los
//  que no tienen ID o medidas no son secciones. En el formato vertical (para que quepa en la
//  hoja de la memoria) el estribo y su separacion van en una segunda tabla, debajo, con el
//  mismo ID: se juntan por el ID.
// ============================================================================

/// <summary>Una seccion leida del libro. Medidas en cm; diametros como numero de varilla (3 = #3).</summary>
public sealed record SeccionDelLibro(
    string Id, double T, double H, double Recubrimiento, double Fc,
    int N1, double Diam1, int N2, double Diam2,
    double Estribo, double Separacion, double SeparacionExtremos);

public static class SeccionesDelLibro
{
    /// <summary>Las secciones de todas las hojas del libro que traen la tabla. Lista vacia si no la trae.</summary>
    public static List<SeccionDelLibro> Leer(LibroConFormato libro,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null)
    {
        var res = new List<SeccionDelLibro>();

        foreach (var info in libro.Hojas)
        {
            if (libro.Hoja(info.Nombre) is { } hoja)
            {
                res.AddRange(DeHoja(hoja, vivos));
            }
        }

        return res;
    }

    private static string Norm(string s) =>
        string.Concat((s ?? string.Empty).ToLowerInvariant().Where(c => !char.IsWhiteSpace(c) && c != '¿' && c != '?'))
            .Replace("°", string.Empty).Replace("º", string.Empty).Replace("´", "'").Replace("’", "'");

    private static IEnumerable<SeccionDelLibro> DeHoja(HojaConFormato hoja, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        object? Valor(int f, int c)
        {
            if (vivos is not null && vivos.TryGetValue((f, c), out var v))
            {
                return v;
            }

            return hoja.Celdas.TryGetValue((f, c), out var cel) ? cel.Valor : null;
        }

        string Texto(int f, int c) => Convert.ToString(Valor(f, c), CultureInfo.InvariantCulture) ?? string.Empty;

        double Num(int f, int c) => Valor(f, c) switch
        {
            double d => d,
            string s when double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
            _ => 0,
        };

        // Los renglones de encabezados: los que tienen «ID». La tabla principal trae ademas
        // «t (cm)», «h (cm)» y las varillas; el libro en formato vertical pone los estribos en
        // una segunda tabla debajo («ID», «# Var Est», «s (cm)», «s extremos»), que se junta
        // con la principal por el ID.
        var tablas = new List<(int Fila, int Col, Dictionary<string, int> Cols, List<int> Cant, List<int> VarN)>();

        foreach (var ((fila, col), cel) in hoja.Celdas.Where(kv => kv.Value.Valor is string s && Norm(s) == "id")
                     .OrderBy(kv => kv.Key.Item1).ThenBy(kv => kv.Key.Item2).ToList())
        {
            var cols = new Dictionary<string, int>();
            var varN = new List<int>();
            var cant = new List<int>();

            for (var c = col; c <= col + 40; c++)
            {
                var t = Norm(Texto(fila, c));

                if (t.Length == 0)
                {
                    continue;
                }

                if (t.StartsWith("cantidaddevarillas", StringComparison.Ordinal))
                {
                    cant.Add(c);
                }
                else if (t.StartsWith("varn", StringComparison.Ordinal))
                {
                    varN.Add(c);
                }
                else if (t.StartsWith("#varest", StringComparison.Ordinal))
                {
                    cols.TryAdd("est", c);
                }
                else if (t.StartsWith("t(cm)", StringComparison.Ordinal))
                {
                    cols.TryAdd("t", c);
                }
                else if (t.StartsWith("h(cm)", StringComparison.Ordinal))
                {
                    cols.TryAdd("h", c);
                }
                else if (t.StartsWith("r(cm)", StringComparison.Ordinal))
                {
                    cols.TryAdd("r", c);
                }
                else if (t.StartsWith("f'c", StringComparison.Ordinal) || t.StartsWith("fc", StringComparison.Ordinal))
                {
                    cols.TryAdd("fc", c);
                }
                else if (t == "estribos" || t == "s(cm)" || t.StartsWith("separacion", StringComparison.Ordinal))
                {
                    cols.TryAdd("s", c);
                }
                else if (t.StartsWith("sextremos", StringComparison.Ordinal))
                {
                    cols.TryAdd("sext", c);
                }
            }

            tablas.Add((fila, col, cols, cant, varN));
        }

        // Los estribos de las tablas aparte, por ID.
        var estribos = new Dictionary<string, (double Est, double S, double SExt)>(StringComparer.OrdinalIgnoreCase);

        foreach (var (fila, col, cols, _, _) in tablas.Where(x => !x.Cols.ContainsKey("t") && !x.Cols.ContainsKey("h")
                     && (x.Cols.ContainsKey("est") || x.Cols.ContainsKey("s"))))
        {
            for (var f = fila + 1; f <= fila + 300; f++)
            {
                if (hoja.FilasOcultas.Contains(f))
                {
                    continue;
                }

                var id = Texto(f, col).Trim();
                var s = cols.TryGetValue("s", out var cs) ? Num(f, cs) : 0;

                if (id.Length == 0)
                {
                    if (s == 0)
                    {
                        break;
                    }

                    continue;
                }

                estribos.TryAdd(id, (cols.TryGetValue("est", out var ce) ? Num(f, ce) : 0, s,
                    cols.TryGetValue("sext", out var cx) ? Num(f, cx) : 0));
            }
        }

        foreach (var (fila, col, cols, cant, varN) in tablas)
        {
            if (!cols.ContainsKey("t") || !cols.ContainsKey("h") || cant.Count == 0 || varN.Count == 0)
            {
                continue;
            }

            for (var f = fila + 1; f <= fila + 300; f++)
            {
                if (hoja.FilasOcultas.Contains(f))
                {
                    continue;
                }

                var id = Texto(f, col).Trim();

                if (id.Length == 0)
                {
                    // Se termina la tabla en el primer renglon visible sin ID y sin medidas.
                    if (Num(f, cols["t"]) == 0 && Num(f, cols["h"]) == 0)
                    {
                        break;
                    }

                    continue;
                }

                var t = Num(f, cols["t"]);
                var h = Num(f, cols["h"]);

                if (t <= 0 || h <= 0)
                {
                    continue;
                }

                var s = cols.TryGetValue("s", out var cs) ? Num(f, cs) : 0;
                var sExt = cols.TryGetValue("sext", out var ce) ? Num(f, ce) : 0;
                var est = cols.TryGetValue("est", out var cest) ? Num(f, cest) : 0;

                // Lo que no esta en la tabla principal sale de la de estribos, por el ID.
                if (estribos.TryGetValue(id, out var otra))
                {
                    est = est > 0 ? est : otra.Est;
                    s = s > 0 ? s : otra.S;
                    sExt = sExt > 0 ? sExt : otra.SExt;
                }

                yield return new SeccionDelLibro(
                    id, t, h,
                    cols.TryGetValue("r", out var cr) ? Num(f, cr) : 0,
                    cols.TryGetValue("fc", out var cf) ? Num(f, cf) : 0,
                    (int)Math.Round(Num(f, cant[0])), Num(f, varN[0]),
                    cant.Count > 1 && varN.Count > 1 ? (int)Math.Round(Num(f, cant[1])) : 0,
                    varN.Count > 1 ? Num(f, varN[1]) : 0,
                    est, s, sExt > 0 ? sExt : s);
            }
        }
    }

    /// <summary>«#3», «#2.5».</summary>
    public static string Diametro(double numero) =>
        numero <= 0 ? string.Empty : "#" + numero.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>La separacion como la pide la pestaña de secciones: «7.5-20-7.5» con zonas de extremo, o «20».</summary>
    public static string Separacion(SeccionDelLibro s)
    {
        string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        if (s.Separacion <= 0)
        {
            return string.Empty;
        }

        return s.SeparacionExtremos > 0 && s.SeparacionExtremos < s.Separacion
            ? $"{N(s.SeparacionExtremos)}-{N(s.Separacion)}-{N(s.SeparacionExtremos)}"
            : N(s.Separacion);
    }

    /// <summary>El elemento de la pestaña de secciones que le toca a un ID (por su prefijo).</summary>
    public static string ElementoDe(string id)
    {
        var u = id.Trim().ToUpperInvariant();

        if (u.StartsWith("CC", StringComparison.Ordinal))
        {
            return "CADENA DE CERRAMIENTO";
        }

        if (u.StartsWith("CD", StringComparison.Ordinal))
        {
            return "CADENA DE DESPLANTE";
        }

        if (u.StartsWith("CI", StringComparison.Ordinal))
        {
            return "CADENA INTERMEDIA";
        }

        return "CASTILLO";
    }
}
