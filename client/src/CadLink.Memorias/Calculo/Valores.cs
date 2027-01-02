using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS VALORES Y LAS REGLAS DE EXCEL
//
//  Un valor es null (celda vacia), double, string, bool, ErrorExcel, un Rango (una
//  referencia) o una Matriz. Las conversiones siguen las reglas de Excel, que es lo que hace
//  que el resultado sea el mismo:
//    - vacio vale 0 en una cuenta y "" en un texto; VERDADERO vale 1;
//    - un texto que es numero («2.5», «50%», «1,250») se convierte en una cuenta; si no, #VALUE!;
//    - los numeros se comparan con 15 cifras significativas (en Excel 0.1+0.2=0.3 es VERDADERO);
//    - los textos se comparan sin distinguir mayusculas, y al ordenar: numeros < textos < logicos;
//    - un numero se vuelve texto con hasta 15 cifras («1/3&""» = «0.333333333333333»).
// ============================================================================

internal static class ConvExcel
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>A numero, como en una cuenta: double o ErrorExcel.</summary>
    public static object Numero(object? v) => v switch
    {
        null => 0.0,
        double d => d,
        bool b => b ? 1.0 : 0.0,
        string s => TextoANumero(s) is { } n ? n : ErroresExcel.Valor,
        ErrorExcel e => e,
        Matriz m => Numero(m.V[0, 0]),
        _ => ErroresExcel.Valor,
    };

    /// <summary>«2.5», « 3 », «1,250.5», «50%», «$1,200», «-1.5E-3»: el numero; si no, null.</summary>
    public static double? TextoANumero(string s)
    {
        var t = s.Trim();

        if (t.Length == 0)
        {
            return null;
        }

        var factor = 1.0;

        if (t.EndsWith('%'))
        {
            factor = 0.01;
            t = t[..^1].TrimEnd();
        }

        if (t.StartsWith('$'))
        {
            t = t[1..].TrimStart();
        }
        else if (t.StartsWith("-$", StringComparison.Ordinal))
        {
            t = "-" + t[2..];
        }

        if (t.Length == 0 || !(char.IsDigit(t[0]) || t[0] is '.' or '-' or '+'))
        {
            return null;
        }

        return double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, Inv, out var d) ? d * factor : null;
    }

    /// <summary>A texto, como en «&»: sin el error (se revisa antes).</summary>
    public static string Texto(object? v) => v switch
    {
        null => string.Empty,
        string s => s,
        double d => NumeroATexto(d),
        // El Excel de la empresa esta en español.
        bool b => b ? "VERDADERO" : "FALSO",
        ErrorExcel e => e.Texto,
        Matriz m => Texto(m.V[0, 0]),
        _ => string.Empty,
    };

    /// <summary>Un numero como lo vuelve texto Excel: hasta 15 cifras significativas, sin ceros de mas.</summary>
    public static string NumeroATexto(double d)
    {
        if (d == 0)
        {
            return "0";
        }

        var a = Math.Abs(d);

        if (a >= 1e15 || a < 1e-9)
        {
            // Notacion cientifica como la de Excel: 1.5E+20, 1E-10.
            return d.ToString("0.##############E+00", Inv);
        }

        try
        {
            var m = (decimal)d;
            var t = m.ToString(Inv);

            if (t.Contains('.'))
            {
                t = t.TrimEnd('0').TrimEnd('.');
            }

            return t;
        }
        catch (OverflowException)
        {
            return d.ToString("G15", Inv);
        }
    }

    /// <summary>A VERDADERO/FALSO, como en IF o AND: bool o ErrorExcel.</summary>
    public static object Logico(object? v) => v switch
    {
        null => false,
        bool b => b,
        double d => d != 0,
        string s when s.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || s.Equals("VERDADERO", StringComparison.OrdinalIgnoreCase) => true,
        string s when s.Equals("FALSE", StringComparison.OrdinalIgnoreCase) || s.Equals("FALSO", StringComparison.OrdinalIgnoreCase) => false,
        ErrorExcel e => e,
        Matriz m => Logico(m.V[0, 0]),
        _ => ErroresExcel.Valor,
    };

    /// <summary>Redondea a 15 cifras significativas (lo que Excel compara).</summary>
    public static double R15(double x)
    {
        if (x == 0 || double.IsNaN(x) || double.IsInfinity(x))
        {
            return x;
        }

        var e = (int)Math.Floor(Math.Log10(Math.Abs(x)));
        var escala = Math.Pow(10, 14 - e);

        if (double.IsInfinity(escala) || escala == 0)
        {
            return x;
        }

        return Math.Round(x * escala) / escala;
    }

    public static int CompararNumeros(double a, double b)
    {
        if (a == b)
        {
            return 0;
        }

        var m = Math.Max(Math.Abs(a), Math.Abs(b));

        if (Math.Abs(a - b) > m * 1e-13)
        {
            return a < b ? -1 : 1;
        }

        var ra = R15(a);
        var rb = R15(b);
        return ra == rb ? 0 : (ra < rb ? -1 : 1);
    }

    private static int OrdenDeTipo(object? v) => v switch
    {
        double => 1,
        string => 2,
        bool => 3,
        _ => 0,
    };

    /// <summary>
    /// Compara como los operadores de Excel: un vacio toma el tipo del otro (0, "" o FALSO);
    /// numeros &lt; textos &lt; logicos. Los errores se revisan antes.
    /// </summary>
    public static int Comparar(object? a, object? b)
    {
        if (a is null && b is null)
        {
            return 0;
        }

        a ??= b switch
        {
            double => 0.0,
            string => string.Empty,
            bool => false,
            _ => 0.0,
        };
        b ??= a switch
        {
            double => 0.0,
            string => string.Empty,
            bool => false,
            _ => 0.0,
        };

        return (a, b) switch
        {
            (double x, double y) => CompararNumeros(x, y),
            (string x, string y) => CompararTextos(x, y),
            (bool x, bool y) => x.CompareTo(y),
            _ => OrdenDeTipo(a).CompareTo(OrdenDeTipo(b)),
        };
    }

    public static int CompararTextos(string x, string y)
    {
        if (string.Equals(x, y, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var c = string.Compare(x, y, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        return c == 0 ? string.CompareOrdinal(x.ToUpperInvariant(), y.ToUpperInvariant()) : c;
    }

    /// <summary>Lo que Excel guarda como entero (indices de columna, de renglon, cantidad de caracteres): se trunca.</summary>
    public static object Entero(object? v)
    {
        var n = Numero(v);
        return n is double d ? Math.Truncate(d) : n;
    }
}

/// <summary>Las operaciones de Excel, una por una o elemento por elemento.</summary>
internal static class OperarExcel
{
    public static object? Binario(string op, object? a, object? b)
    {
        if (op == "&")
        {
            if (a is ErrorExcel ea)
            {
                return ea;
            }

            if (b is ErrorExcel eb)
            {
                return eb;
            }

            return ConvExcel.Texto(a) + ConvExcel.Texto(b);
        }

        if (op is "=" or "<>" or "<" or ">" or "<=" or ">=")
        {
            if (a is ErrorExcel ea)
            {
                return ea;
            }

            if (b is ErrorExcel eb)
            {
                return eb;
            }

            var c = ConvExcel.Comparar(a, b);
            return op switch
            {
                "=" => c == 0,
                "<>" => c != 0,
                "<" => c < 0,
                ">" => c > 0,
                "<=" => c <= 0,
                _ => c >= 0,
            };
        }

        var na = ConvExcel.Numero(a);

        if (na is ErrorExcel e1)
        {
            return e1;
        }

        var nb = ConvExcel.Numero(b);

        if (nb is ErrorExcel e2)
        {
            return e2;
        }

        var x = (double)na;
        var y = (double)nb;
        double r;

        switch (op)
        {
            case "+":
                r = x + y;
                return Cero(r, x, y);
            case "-":
                r = x - y;
                return Cero(r, x, -y);
            case "*":
                r = x * y;
                break;
            case "/":
                if (y == 0)
                {
                    return ErroresExcel.Div0;
                }

                r = x / y;
                break;
            case "^":
                if (x == 0 && y == 0)
                {
                    return ErroresExcel.Num;
                }

                if (x == 0 && y < 0)
                {
                    return ErroresExcel.Div0;
                }

                r = Math.Pow(x, y);
                break;
            default:
                return ErroresExcel.Valor;
        }

        return double.IsNaN(r) || double.IsInfinity(r) ? ErroresExcel.Num : r;
    }

    // Excel pone en cero una suma que solo deja ruido de redondeo (0.3-0.1-0.2).
    private static object Cero(double r, double x, double y)
    {
        if (double.IsNaN(r) || double.IsInfinity(r))
        {
            return ErroresExcel.Num;
        }

        if (r != 0 && Math.Abs(r) < Math.Max(Math.Abs(x), Math.Abs(y)) * 1e-15)
        {
            return 0.0;
        }

        return r;
    }

    public static Matriz Elemento(Matriz m, Func<object?, object?> f)
    {
        var r = new object?[m.Filas, m.Columnas];

        for (var i = 0; i < m.Filas; i++)
        {
            for (var j = 0; j < m.Columnas; j++)
            {
                r[i, j] = f(m.V[i, j]);
            }
        }

        return new Matriz(r);
    }

    /// <summary>Dos matrices (o una matriz y un valor), elemento por elemento, como Excel: lo que no alcanza da #N/A.</summary>
    public static object? Matrices(object? a, object? b, Func<object?, object?, object?> f)
    {
        var ma = a as Matriz;
        var mb = b as Matriz;
        var filas = Math.Max(ma?.Filas ?? 1, mb?.Filas ?? 1);
        var cols = Math.Max(ma?.Columnas ?? 1, mb?.Columnas ?? 1);
        var r = new object?[filas, cols];

        object? En(Matriz? m, object? v, int i, int j)
        {
            if (m is null)
            {
                return v;
            }

            var ii = m.Filas == 1 ? 0 : i;
            var jj = m.Columnas == 1 ? 0 : j;
            return ii < m.Filas && jj < m.Columnas ? m.V[ii, jj] : ErroresExcel.NA;
        }

        for (var i = 0; i < filas; i++)
        {
            for (var j = 0; j < cols; j++)
            {
                r[i, j] = f(En(ma, a, i, j), En(mb, b, i, j));
            }
        }

        return new Matriz(r);
    }
}

/// <summary>Los comodines de Excel en las busquedas exactas y en los criterios: * ? y ~.</summary>
internal static class ComodinExcel
{
    public static bool Tiene(string patron) => patron.IndexOfAny(new[] { '*', '?', '~' }) >= 0;

    private static readonly Dictionary<string, Regex> Cache = new(StringComparer.Ordinal);

    public static Regex Expresion(string patron)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(patron, out var r))
            {
                return r;
            }

            var sb = new StringBuilder("^");

            for (var i = 0; i < patron.Length; i++)
            {
                var c = patron[i];

                if (c == '~' && i + 1 < patron.Length && patron[i + 1] is '*' or '?' or '~')
                {
                    sb.Append(Regex.Escape(patron[i + 1].ToString()));
                    i++;
                }
                else if (c == '*')
                {
                    sb.Append(".*");
                }
                else if (c == '?')
                {
                    sb.Append('.');
                }
                else
                {
                    sb.Append(Regex.Escape(c.ToString()));
                }
            }

            sb.Append('$');
            r = new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

            if (Cache.Count > 2000)
            {
                Cache.Clear();
            }

            Cache[patron] = r;
            return r;
        }
    }

    public static bool Coincide(string texto, string patron) => Expresion(patron).IsMatch(texto);
}
