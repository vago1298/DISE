using System.Globalization;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS FUNCIONES Y CONSTANTES DE VBA
//
//  Las que usan las macros de los libros (Len, Trim, InStr, Replace, Split, Format, Round,
//  CDbl, IIf, UBound, RGB, MsgBox...) y las demas comunes de VBA, con sus reglas: Round y CLng
//  redondean al par, Val ignora los espacios y lee hasta donde hay numero, InStr y Replace
//  comparan binario salvo vbTextCompare u Option Compare Text, Split("") da un arreglo vacio
//  (UBound -1), Format usa los formatos de numero de Excel y los de fecha de VBA (n = minutos),
//  con los nombres de los meses en español.
//  Las constantes vb* y xl* tienen los valores de Office.
// ============================================================================

internal static class Biblioteca
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");
    private static readonly Random Azar = new();

    private static readonly HashSet<string> Funciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abs", "Array", "Asc", "AscW", "AscB", "Atn", "Beep", "CBool", "CByte", "CCur", "CDate", "CDbl", "CDec", "Choose", "Chr", "ChrW", "ChrB",
        "CInt", "CLng", "CLngLng", "CLngPtr", "Cos", "CreateObject", "CSng", "CStr", "CurDir", "CVar", "CVErr", "Date", "DateAdd",
        "DateDiff", "DatePart", "DateSerial", "DateValue", "Day", "Dir", "DoEvents", "Environ", "Error", "Exp", "FileLen", "Filter",
        "Fix", "Format", "FormatNumber", "FormatPercent", "FormatCurrency", "FreeFile", "GetObject", "Hex", "Hour", "IIf", "InputBox", "InStr",
        "InStrRev", "Int", "IsArray", "IsDate", "IsEmpty", "IsError", "IsMissing", "IsNull", "IsNumeric", "IsObject", "Join", "LBound",
        "LCase", "Left", "Len", "LenB", "Log", "LTrim", "Mid", "MidB", "Minute", "MkDir", "Month", "MonthName", "MsgBox", "Now", "Oct",
        "QBColor", "Randomize", "Replace", "RGB", "Right", "Rnd", "Round", "RTrim", "Second", "Sgn", "Sin", "Space", "Split", "Sqr",
        "Str", "StrComp", "StrConv", "String", "StrReverse", "Switch", "Tan", "Time", "Timer", "TimeSerial", "TimeValue", "Trim",
        "TypeName", "UBound", "UCase", "Val", "VarType", "Weekday", "WeekdayName", "Year", "Kill", "Shell", "SendKeys", "AppActivate",

        // No son de VBA: solo los modulos de CadLink los usan (Interprete.Juntar). Un procedimiento del
        // libro con el mismo nombre se encuentra antes que estos.
        "CadLinkJuntarCuadros", "CadLinkCuadros",
    };

    public static bool EsFuncion(string nombre) => Funciones.Contains(nombre);

    public static object? Llamar(Interprete it, string nombre, ArgsVba a, ModuloVba modulo)
    {
        var compararTexto = modulo.CompararTexto;

        object? A(int i) => a[i];
        bool Hay(int i) => i < a.Count && a[i] is not Ausente;
        string S(int i) => Vba.ACadena(a[i]);
        double D(int i) => Vba.ADouble(a[i]);
        int L(int i) => Vba.ALong(a[i]);

        switch (nombre.ToLowerInvariant())
        {
            // ---------------------------------------------------------- texto
            case "len":
            case "lenb":
            {
                var v = Vba.Simple(A(0));
                return v is Nulo ? Nulo.Valor : Vba.ACadena(v).Length * (nombre.Length == 4 ? 2 : 1);
            }

            case "left":
            {
                var v = Vba.Simple(A(0));

                if (v is Nulo)
                {
                    return Nulo.Valor;
                }

                var s = Vba.ACadena(v);
                var n = L(1);
                return n < 0 ? throw new ErrorVba(5) : s[..Math.Min(n, s.Length)];
            }

            case "right":
            {
                var v = Vba.Simple(A(0));

                if (v is Nulo)
                {
                    return Nulo.Valor;
                }

                var s = Vba.ACadena(v);
                var n = L(1);
                return n < 0 ? throw new ErrorVba(5) : s[Math.Max(0, s.Length - n)..];
            }

            case "mid":
            case "midb":
            {
                var v = Vba.Simple(A(0));

                if (v is Nulo)
                {
                    return Nulo.Valor;
                }

                var s = Vba.ACadena(v);
                var ini = L(1);

                if (ini < 1)
                {
                    throw new ErrorVba(5);
                }

                if (ini > s.Length)
                {
                    return string.Empty;
                }

                var largo = Hay(2) ? L(2) : s.Length;

                if (largo < 0)
                {
                    throw new ErrorVba(5);
                }

                return s.Substring(ini - 1, Math.Min(largo, s.Length - ini + 1));
            }

            case "trim":
                return Vba.Simple(A(0)) is Nulo ? Nulo.Valor : S(0).Trim(' ');
            case "ltrim":
                return Vba.Simple(A(0)) is Nulo ? Nulo.Valor : S(0).TrimStart(' ');
            case "rtrim":
                return Vba.Simple(A(0)) is Nulo ? Nulo.Valor : S(0).TrimEnd(' ');
            case "ucase":
                return Vba.Simple(A(0)) is Nulo ? Nulo.Valor : S(0).ToUpper(Mx);
            case "lcase":
                return Vba.Simple(A(0)) is Nulo ? Nulo.Valor : S(0).ToLower(Mx);
            case "space":
                return new string(' ', Math.Max(0, L(0)));
            case "string":
            {
                var n = L(0);
                var c = Vba.Simple(A(1));
                var ch = c is string cs ? (cs.Length > 0 ? cs[0] : throw new ErrorVba(5)) : (char)Vba.ALong(c);
                return new string(ch, Math.Max(0, n));
            }

            case "strreverse":
            {
                var arr = S(0).ToCharArray();
                Array.Reverse(arr);
                return new string(arr);
            }

            case "chr":
            case "chrb":
            {
                var n = L(0);

                if (n is < 0 or > 255)
                {
                    throw new ErrorVba(5);
                }

                return Encoding.GetEncoding(1252).GetString(new[] { (byte)n });
            }

            case "chrw":
                return ((char)(L(0) & 0xFFFF)).ToString();
            case "asc":
            case "ascb":
            {
                var s = S(0);

                if (s.Length == 0)
                {
                    throw new ErrorVba(5);
                }

                var b = Encoding.GetEncoding(1252).GetBytes(s[..1]);
                return (int)b[0];
            }

            case "ascw":
            {
                var s = S(0);
                return s.Length == 0 ? throw new ErrorVba(5) : (int)s[0];
            }

            case "instr":
            {
                // InStr([inicio,] texto, buscado [, comparacion])
                var conInicio = a.Count >= 3 || (a.Count == 2 && false);
                var desplaza = conInicio && Vba.EsNumero(Vba.Simple(A(0))) && a.Count >= 3 ? 1 : 0;
                var inicio = desplaza == 1 ? L(0) : 1;
                var v1 = Vba.Simple(A(desplaza));
                var v2 = Vba.Simple(A(desplaza + 1));

                if (v1 is Nulo || v2 is Nulo)
                {
                    return Nulo.Valor;
                }

                var s1 = Vba.ACadena(v1);
                var s2 = Vba.ACadena(v2);
                var texto = Hay(desplaza + 2) ? L(desplaza + 2) == 1 : compararTexto;

                if (inicio < 1)
                {
                    throw new ErrorVba(5);
                }

                if (inicio > s1.Length)
                {
                    return s2.Length == 0 && inicio == s1.Length + 1 ? inicio : 0;
                }

                if (s2.Length == 0)
                {
                    return inicio;
                }

                var k = s1.IndexOf(s2, inicio - 1, texto ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
                return k + 1;
            }

            case "instrrev":
            {
                var s1 = S(0);
                var s2 = S(1);
                var inicio = Hay(2) ? L(2) : -1;
                var texto = Hay(3) ? L(3) == 1 : compararTexto;

                if (inicio == -1)
                {
                    inicio = s1.Length;
                }

                if (inicio > s1.Length || s1.Length == 0)
                {
                    return 0;
                }

                if (s2.Length == 0)
                {
                    return inicio;
                }

                if (inicio < s2.Length)
                {
                    return 0;
                }

                var k = s1.LastIndexOf(s2, inicio - 1, texto ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
                return k + 1;
            }

            case "replace":
            {
                var s = S(0);
                var buscar = S(1);
                var poner = S(2);
                var inicio = Hay(3) ? L(3) : 1;
                var veces = Hay(4) ? L(4) : -1;
                var texto = Hay(5) ? L(5) == 1 : compararTexto;

                if (inicio < 1)
                {
                    throw new ErrorVba(5);
                }

                s = inicio > s.Length ? string.Empty : s[(inicio - 1)..];

                if (buscar.Length == 0 || veces == 0)
                {
                    return s;
                }

                var sb = new StringBuilder();
                var p = 0;
                var hechas = 0;
                var cmp = texto ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

                while (p <= s.Length)
                {
                    var k = s.IndexOf(buscar, p, cmp);

                    if (k < 0 || (veces >= 0 && hechas >= veces))
                    {
                        break;
                    }

                    sb.Append(s, p, k - p).Append(poner);
                    p = k + buscar.Length;
                    hechas++;
                }

                sb.Append(s, p, s.Length - p);
                return sb.ToString();
            }

            case "split":
            {
                var s = S(0);
                var sep = Hay(1) ? S(1) : " ";
                var limite = Hay(2) ? L(2) : -1;

                if (s.Length == 0)
                {
                    return new ArregloVba(new[] { 0 }, new[] { 0 }, TipoVba.String, null, null);
                }

                string[] partes;

                if (sep.Length == 0)
                {
                    partes = new[] { s };
                }
                else
                {
                    partes = limite > 0
                        ? s.Split(sep, limite, StringSplitOptions.None)
                        : s.Split(sep, StringSplitOptions.None);
                }

                return ArregloVba.DeLista(partes.Cast<object?>().ToList(), 0, TipoVba.String);
            }

            case "join":
            {
                if (Vba.Simple(A(0)) is not ArregloVba arr)
                {
                    throw new ErrorVba(13);
                }

                var sep = Hay(1) ? S(1) : " ";
                return string.Join(sep, arr.Datos.Select(Vba.ACadena));
            }

            case "filter":
            {
                if (Vba.Simple(A(0)) is not ArregloVba arr)
                {
                    throw new ErrorVba(13);
                }

                var buscado = S(1);
                var incluir = !Hay(2) || Vba.ABooleano(A(2));
                var texto = Hay(3) ? L(3) == 1 : compararTexto;
                var cmp = texto ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                var r = arr.Datos.Select(Vba.ACadena).Where(x => x.Contains(buscado, cmp) == incluir).Cast<object?>().ToList();
                return ArregloVba.DeLista(r, 0, TipoVba.String);
            }

            case "strcomp":
            {
                var v1 = Vba.Simple(A(0));
                var v2 = Vba.Simple(A(1));

                if (v1 is Nulo || v2 is Nulo)
                {
                    return Nulo.Valor;
                }

                var texto = Hay(2) ? L(2) == 1 : compararTexto;
                return Vba.CompararTextos(Vba.ACadena(v1), Vba.ACadena(v2), texto);
            }

            case "strconv":
            {
                var s = S(0);
                return L(1) switch
                {
                    1 => s.ToUpper(Mx),
                    2 => s.ToLower(Mx),
                    3 => Mx.TextInfo.ToTitleCase(s.ToLower(Mx)),
                    _ => s,
                };
            }

            case "hex":
                return Vba.Redondear(D(0)).ToString("X", Inv);
            case "oct":
                return Convert.ToString(Vba.Redondear(D(0)), 8);
            case "str":
            {
                var v = Vba.Simple(A(0));
                var s = Vba.ACadena(v);
                return Vba.EsNumero(v) && !s.StartsWith('-') ? " " + s : s;
            }

            case "val":
                return Valor(S(0));

            case "format":
                return Formatear(A(0), Hay(1) ? S(1) : null);

            case "formatnumber":
            case "formatcurrency":
            {
                var d = Hay(1) ? L(1) : 2;

                if (d < 0)
                {
                    d = 2;
                }

                var t = D(0).ToString("N" + d.ToString(Inv), Inv);
                return nombre.Equals("formatcurrency", StringComparison.OrdinalIgnoreCase) ? "$" + t : t;
            }

            case "formatpercent":
            {
                var d = Hay(1) ? L(1) : 2;
                return (D(0) * 100).ToString("N" + Math.Max(d, 0).ToString(Inv), Inv) + "%";
            }

            // ---------------------------------------------------------- conversiones
            case "cstr":
                return Vba.ACadena(A(0));
            case "cdbl":
                return D(0);
            case "csng":
                return (float)D(0);
            case "clng":
            case "clngptr":
                return L(0);
            case "clnglng":
                return Vba.Redondear(D(0));
            case "cint":
                return Vba.AInteger(A(0));
            case "cbyte":
                return Vba.Convertir(A(0), TipoVba.Byte);
            case "cbool":
                return Vba.ABooleano(A(0));
            case "cdate":
            case "datevalue":
                return nombre.Equals("datevalue", StringComparison.OrdinalIgnoreCase) ? Vba.AFecha(A(0)).Date : Vba.AFecha(A(0));
            case "ccur":
            case "cdec":
                return Vba.Convertir(A(0), TipoVba.Currency);
            case "cvar":
                return Vba.Simple(A(0));
            case "cverr":
                return Vba.ErrorDeNumero(L(0));
            case "error":
                return ErrorVba.Descripcion(Hay(0) ? L(0) : it.Err.Numero);

            // ---------------------------------------------------------- numeros
            case "abs":
            {
                var v = Vba.Simple(A(0));
                return v switch
                {
                    null => 0,
                    Nulo => Nulo.Valor,
                    int i => Math.Abs((long)i) is var l && l <= int.MaxValue ? (int)l : (double)l,
                    short s => (short)Math.Abs(s),
                    long l => Math.Abs(l),
                    float f => Math.Abs(f),
                    decimal m => Math.Abs(m),
                    _ => Math.Abs(Vba.ADouble(v)),
                };
            }

            case "sgn":
                return Math.Sign(D(0));
            case "int":
            case "fix":
            {
                var v = Vba.Simple(A(0));

                if (v is Nulo)
                {
                    return Nulo.Valor;
                }

                if (v is int or short or long or byte)
                {
                    return v;
                }

                var d = Vba.ADouble(v);
                return nombre.Equals("int", StringComparison.OrdinalIgnoreCase) ? Math.Floor(d) : Math.Truncate(d);
            }

            case "round":
            {
                var v = Vba.Simple(A(0));

                if (v is Nulo)
                {
                    return Nulo.Valor;
                }

                var n = Hay(1) ? L(1) : 0;

                if (n < 0)
                {
                    throw new ErrorVba(5);
                }

                return Math.Round(Vba.ADouble(v), Math.Min(n, 15), MidpointRounding.ToEven);
            }

            case "sqr":
            {
                var d = D(0);
                return d < 0 ? throw new ErrorVba(5) : Math.Sqrt(d);
            }

            case "exp":
                return Math.Exp(D(0));
            case "log":
            {
                var d = D(0);
                return d <= 0 ? throw new ErrorVba(5) : Math.Log(d);
            }

            case "sin":
                return Math.Sin(D(0));
            case "cos":
                return Math.Cos(D(0));
            case "tan":
                return Math.Tan(D(0));
            case "atn":
                return Math.Atan(D(0));
            case "rnd":
                return (float)Azar.NextDouble();
            case "randomize":
            case "beep":
                return null;
            case "rgb":
                return (Math.Clamp(L(0), 0, 255)) + (Math.Clamp(L(1), 0, 255) * 256) + (Math.Clamp(L(2), 0, 255) * 65536);
            case "qbcolor":
            {
                int[] c = { 0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xC0C0C0, 0x808080, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF };
                var n = L(0);
                return n is >= 0 and < 16 ? c[n] : throw new ErrorVba(5);
            }

            // ---------------------------------------------------------- pruebas
            case "isnumeric":
            {
                var v = Vba.Simple(A(0));
                return v switch
                {
                    null => true,
                    string s => Vba.NumeroDeTexto(s) is not null && !s.Trim().Equals("Verdadero", StringComparison.OrdinalIgnoreCase)
                                && !s.Trim().Equals("Falso", StringComparison.OrdinalIgnoreCase) && !s.Trim().Equals("True", StringComparison.OrdinalIgnoreCase)
                                && !s.Trim().Equals("False", StringComparison.OrdinalIgnoreCase),
                    _ => Vba.EsNumero(v),
                };
            }

            case "isempty":
                return A(0) is null;
            case "isnull":
                return Vba.Simple(A(0)) is Nulo;
            case "iserror":
                return Vba.Simple(A(0)) is ErrorExcel;
            case "isarray":
                return Vba.Simple(A(0)) is ArregloVba;
            case "isobject":
                return A(0) is IObjetoVba or ObjetoExterno or Nada;
            case "ismissing":
                return A(0) is Ausente;
            case "isdate":
            {
                var v = Vba.Simple(A(0));
                return v is DateTime || (v is string s && DateTime.TryParse(s, Mx, DateTimeStyles.None, out _));
            }

            case "typename":
                return Vba.NombreDeTipo(A(0));
            case "vartype":
                return Vba.TipoVar(Vba.Simple(A(0)));

            // ---------------------------------------------------------- arreglos
            case "array":
                return ArregloVba.DeLista(a.Todos().ToList(), modulo.BaseUno ? 1 : 0);
            case "lbound":
            case "ubound":
            {
                if (Vba.Simple(A(0)) is not ArregloVba arr)
                {
                    throw new ErrorVba(13);
                }

                var d = Hay(1) ? L(1) : 1;

                if (d < 1 || d > arr.Dimensiones)
                {
                    throw new ErrorVba(9);
                }

                return nombre.Equals("lbound", StringComparison.OrdinalIgnoreCase) ? arr.Inferior[d - 1] : arr.Superior(d - 1);
            }

            // ---------------------------------------------------------- decisiones
            case "iif":
                return Vba.ABooleano(Vba.Simple(A(0)) is Nulo ? false : A(0)) ? A(1) : A(2);
            case "choose":
            {
                var i = (int)Math.Floor(D(0));
                return i >= 1 && i < a.Count ? A(i) : Nulo.Valor;
            }

            case "switch":
                for (var i = 0; i + 1 < a.Count; i += 2)
                {
                    if (Vba.ABooleano(A(i)))
                    {
                        return A(i + 1);
                    }
                }

                return Nulo.Valor;

            // ---------------------------------------------------------- fechas
            case "now":
                return DateTime.Now;
            case "date":
                return DateTime.Today;
            case "time":
                return new DateTime(1899, 12, 30) + DateTime.Now.TimeOfDay;
            case "timer":
                return (float)DateTime.Now.TimeOfDay.TotalSeconds;
            case "year":
                return Vba.AFecha(A(0)).Year;
            case "month":
                return Vba.AFecha(A(0)).Month;
            case "day":
                return Vba.AFecha(A(0)).Day;
            case "hour":
                return Vba.AFecha(A(0)).Hour;
            case "minute":
                return Vba.AFecha(A(0)).Minute;
            case "second":
                return Vba.AFecha(A(0)).Second;
            case "weekday":
            {
                var primero = Hay(1) ? L(1) : 1;
                var dia = (int)Vba.AFecha(A(0)).DayOfWeek + 1;
                return ((dia - primero + 7) % 7) + 1;
            }

            case "weekdayname":
                return Mx.DateTimeFormat.GetDayName((DayOfWeek)((L(0) - 1) % 7));
            case "monthname":
            {
                var m = L(0);
                return Hay(1) && Vba.ABooleano(A(1)) ? Mx.DateTimeFormat.GetAbbreviatedMonthName(m) : Mx.DateTimeFormat.GetMonthName(m);
            }

            case "dateserial":
                return new DateTime(1, 1, 1).AddYears(L(0) - 1).AddMonths(L(1) - 1).AddDays(L(2) - 1);
            case "timeserial":
                return new DateTime(1899, 12, 30).AddHours(L(0)).AddMinutes(L(1)).AddSeconds(L(2));
            case "timevalue":
                return new DateTime(1899, 12, 30) + Vba.AFecha(A(0)).TimeOfDay;
            case "dateadd":
            {
                var t = Vba.AFecha(A(2));
                var n = D(1);
                return S(0).ToLowerInvariant() switch
                {
                    "yyyy" => t.AddYears((int)n),
                    "q" => t.AddMonths((int)n * 3),
                    "m" => t.AddMonths((int)n),
                    "y" or "d" or "w" => t.AddDays(n),
                    "ww" => t.AddDays(n * 7),
                    "h" => t.AddHours(n),
                    "n" => t.AddMinutes(n),
                    "s" => t.AddSeconds(n),
                    _ => throw new ErrorVba(5),
                };
            }

            case "datediff":
            {
                var t1 = Vba.AFecha(A(1));
                var t2 = Vba.AFecha(A(2));
                return S(0).ToLowerInvariant() switch
                {
                    "yyyy" => t2.Year - t1.Year,
                    "q" => ((t2.Year - t1.Year) * 4) + ((t2.Month - 1) / 3) - ((t1.Month - 1) / 3),
                    "m" => ((t2.Year - t1.Year) * 12) + t2.Month - t1.Month,
                    "y" or "d" => (int)(t2.Date - t1.Date).TotalDays,
                    "w" or "ww" => (int)((t2.Date - t1.Date).TotalDays / 7),
                    "h" => (int)Math.Floor((t2 - t1).TotalHours),
                    "n" => (int)Math.Floor((t2 - t1).TotalMinutes),
                    "s" => (int)Math.Floor((t2 - t1).TotalSeconds),
                    _ => throw new ErrorVba(5),
                };
            }

            case "datepart":
            {
                var t = Vba.AFecha(A(1));
                return S(0).ToLowerInvariant() switch
                {
                    "yyyy" => t.Year,
                    "q" => ((t.Month - 1) / 3) + 1,
                    "m" => t.Month,
                    "y" => t.DayOfYear,
                    "d" => t.Day,
                    "w" => (int)t.DayOfWeek + 1,
                    "h" => t.Hour,
                    "n" => t.Minute,
                    "s" => t.Second,
                    _ => throw new ErrorVba(5),
                };
            }

            // ---------------------------------------------------------- sistema
            case "environ":
            {
                var v = Vba.Simple(A(0));

                if (Vba.EsNumero(v))
                {
                    var vars = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>().ToList();
                    var i = Vba.ALong(v);
                    return i >= 1 && i <= vars.Count ? $"{vars[i - 1].Key}={vars[i - 1].Value}" : string.Empty;
                }

                var nombreVar = Vba.ACadena(v);
                var valor = Environment.GetEnvironmentVariable(nombreVar);

                // En Linux (las pruebas) no hay USERPROFILE: la carpeta del usuario.
                if (valor is null && nombreVar.Equals("USERPROFILE", StringComparison.OrdinalIgnoreCase))
                {
                    valor = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                }

                return valor ?? string.Empty;
            }

            case "curdir":
                return Environment.CurrentDirectory;
            case "dir":
                return it.Dir(Hay(0) ? S(0) : null);
            case "filelen":
            {
                var f = new FileInfo(S(0));
                return f.Exists ? (int)Math.Min(f.Length, int.MaxValue) : throw new ErrorVba(53);
            }

            case "mkdir":
                Directory.CreateDirectory(S(0));
                return null;
            case "freefile":
                return it.ArchivoLibre();
            case "doevents":
                it.Anfitrion.Esperar();
                return 0;
            case "createobject":
                return it.CrearObjeto(S(0));
            case "getobject":
                return it.ObtenerObjeto(Hay(0) ? S(0) : null, Hay(1) ? S(1) : null);
            case "msgbox":
            {
                var texto = Hay(0) ? S(0) : string.Empty;
                var botones = Hay(1) ? L(1) : 0;
                var titulo = Hay(2) ? S(2) : "Microsoft Excel";
                it.MensajeRepetido(texto);

                // Un cuadro que CadLink contesta solo (RespuestasDeCadLink: la lista, con el libro, la macro y el texto).
                if (it.RespuestaSola(texto, botones, modulo) is { } sola)
                {
                    return sola;
                }

                // El aviso de una macro del libro que corre un boton de CadLink que junta los cuadros:
                // va a su cuadro final (Interprete.Juntar) y la macro sigue como si se hubiera pulsado Aceptar.
                if (it.Juntar(texto, botones, titulo, modulo))
                {
                    return 1;
                }

                return it.Anfitrion.Mensaje(texto, botones, titulo);
            }

            case "cadlinkjuntarcuadros":
                it.JuntarCuadros(!Hay(0) || Vba.ABooleano(A(0)), modulo);
                return null;
            case "cadlinkcuadros":
                return it.RecogerCuadros(modulo);

            case "inputbox":
                return it.Anfitrion.Pedir(Hay(0) ? S(0) : string.Empty, Hay(1) ? S(1) : "Microsoft Excel", Hay(2) ? S(2) : string.Empty) ?? string.Empty;
            case "kill":
            case "shell":
            case "sendkeys":
            case "appactivate":
                throw new NoSoportadoEnCadLink(nombre);
        }

        throw new NoSoportadoEnCadLink(nombre);
    }

    /// <summary>Val: el numero del principio del texto (los espacios no cuentan; «&H» hexadecimal).</summary>
    internal static double Valor(string s)
    {
        var t = new string(s.Where(c => c is not (' ' or '\t' or '\n' or '\r')).ToArray());

        if (t.StartsWith("&H", StringComparison.OrdinalIgnoreCase))
        {
            var hex = new string(t[2..].TakeWhile(Uri.IsHexDigit).ToArray());
            return hex.Length == 0 ? 0 : Convert.ToInt64(hex, 16);
        }

        var i = 0;

        if (i < t.Length && t[i] is '+' or '-')
        {
            i++;
        }

        while (i < t.Length && char.IsDigit(t[i]))
        {
            i++;
        }

        if (i < t.Length && t[i] == '.')
        {
            i++;

            while (i < t.Length && char.IsDigit(t[i]))
            {
                i++;
            }
        }

        if (i < t.Length && t[i] is 'e' or 'E' or 'd' or 'D')
        {
            var j = i + 1;

            if (j < t.Length && t[j] is '+' or '-')
            {
                j++;
            }

            if (j < t.Length && char.IsDigit(t[j]))
            {
                while (j < t.Length && char.IsDigit(t[j]))
                {
                    j++;
                }

                i = j;
            }
        }

        var num = t[..i].Replace('d', 'e').Replace('D', 'e');
        return double.TryParse(num, NumberStyles.Float, Inv, out var d) ? d : 0;
    }

    // ------------------------------------------------------------------ Format

    /// <summary>Format de VBA.</summary>
    internal static string Formatear(object? valor, string? formato)
    {
        var v = Vba.Simple(valor);

        if (v is Nulo or null && string.IsNullOrEmpty(formato))
        {
            return string.Empty;
        }

        if (string.IsNullOrEmpty(formato))
        {
            return Vba.ACadena(v);
        }

        switch (formato.ToLowerInvariant())
        {
            case "general number":
                return Vba.ACadena(Vba.ADouble(v));
            case "currency":
                return "$" + Vba.ADouble(v).ToString("N2", Inv);
            case "fixed":
                return Vba.ADouble(v).ToString("0.00", Inv);
            case "standard":
                return Vba.ADouble(v).ToString("N2", Inv);
            case "percent":
                return (Vba.ADouble(v) * 100).ToString("0.00", Inv) + "%";
            case "scientific":
                return Vba.ADouble(v).ToString("0.00E+00", Inv);
            case "yes/no":
                return Vba.ADouble(v) != 0 ? "Sí" : "No";
            case "true/false":
                return Vba.ADouble(v) != 0 ? "Verdadero" : "Falso";
            case "on/off":
                return Vba.ADouble(v) != 0 ? "Activado" : "Desactivado";
            case "general date":
                return Vba.Fecha(Vba.AFecha(v));
            case "long date":
                return Vba.AFecha(v).ToString("dddd, d' de 'MMMM' de 'yyyy", Mx);
            case "medium date":
                return Vba.AFecha(v).ToString("dd-MMM-yy", Mx);
            case "short date":
                return Vba.AFecha(v).ToString("dd/MM/yyyy", Inv);
            case "long time":
            case "medium time":
                return Vba.AFecha(v).ToString("hh:mm:ss tt", Inv);
            case "short time":
                return Vba.AFecha(v).ToString("HH:mm", Inv);
        }

        if (v is DateTime t || (EsFormatoDeFecha(formato) && v is string sf && DateTime.TryParse(sf, Mx, DateTimeStyles.None, out t)))
        {
            return FormatearFecha(t, formato);
        }

        if (EsFormatoDeFecha(formato) && Vba.EsNumero(v))
        {
            return FormatearFecha(DateTime.FromOADate(Vba.ADouble(v)), formato);
        }

        if (v is string s && Vba.NumeroDeTexto(s) is null)
        {
            return FormatoNumero.FormatearTexto(s, formato);
        }

        var d = Vba.ADouble(v);
        return FormatoNumero.Formatear(d, formato).Texto;
    }

    private static bool EsFormatoDeFecha(string f)
    {
        var sinTextos = System.Text.RegularExpressions.Regex.Replace(f, "\"[^\"]*\"|\\\\.", string.Empty);
        return System.Text.RegularExpressions.Regex.IsMatch(sinTextos, "[dDyYhHnNsS]|[mM]{1,4}(?![^\\[]*\\])") && !sinTextos.Contains('0') && !sinTextos.Contains('#');
    }

    private static string FormatearFecha(DateTime t, string f)
    {
        var sb = new StringBuilder();
        var hayAmPm = f.Contains("AM/PM", StringComparison.OrdinalIgnoreCase) || f.Contains("A/P", StringComparison.OrdinalIgnoreCase);
        var ultimoEraHora = false;
        var i = 0;

        while (i < f.Length)
        {
            var c = f[i];

            if (c == '"')
            {
                var fin = f.IndexOf('"', i + 1);
                fin = fin < 0 ? f.Length : fin;
                sb.Append(f, i + 1, fin - i - 1);
                i = fin + 1;
                continue;
            }

            if (c == '\\' && i + 1 < f.Length)
            {
                sb.Append(f[i + 1]);
                i += 2;
                continue;
            }

            if (string.Compare(f, i, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)
            {
                sb.Append(t.Hour < 12 ? "a. m." : "p. m.");
                i += 5;
                continue;
            }

            if (string.Compare(f, i, "A/P", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
            {
                sb.Append(t.Hour < 12 ? "a" : "p");
                i += 3;
                continue;
            }

            var n = 1;

            while (i + n < f.Length && char.ToLowerInvariant(f[i + n]) == char.ToLowerInvariant(c))
            {
                n++;
            }

            switch (char.ToLowerInvariant(c))
            {
                case 'd':
                    sb.Append(n switch
                    {
                        1 => t.Day.ToString(Inv),
                        2 => t.Day.ToString("00", Inv),
                        3 => Mx.DateTimeFormat.GetAbbreviatedDayName(t.DayOfWeek),
                        _ => Mx.DateTimeFormat.GetDayName(t.DayOfWeek),
                    });
                    ultimoEraHora = false;
                    break;
                case 'm':
                {
                    // Despues de una hora (o antes de segundos), «mm» son minutos, como en Excel.
                    var siguienteSegundos = f.IndexOf('s', i + n) is var ks && ks > 0 && f[(i + n)..ks].Trim(':', ' ').Length == 0;

                    if ((ultimoEraHora || siguienteSegundos) && n <= 2)
                    {
                        sb.Append(n == 1 ? t.Minute.ToString(Inv) : t.Minute.ToString("00", Inv));
                    }
                    else
                    {
                        sb.Append(n switch
                        {
                            1 => t.Month.ToString(Inv),
                            2 => t.Month.ToString("00", Inv),
                            3 => Mx.DateTimeFormat.GetAbbreviatedMonthName(t.Month),
                            _ => Mx.DateTimeFormat.GetMonthName(t.Month),
                        });
                    }

                    ultimoEraHora = false;
                    break;
                }

                case 'y':
                    sb.Append(n <= 2 ? (t.Year % 100).ToString("00", Inv) : t.Year.ToString(Inv));
                    ultimoEraHora = false;
                    break;
                case 'h':
                {
                    var h = hayAmPm ? ((t.Hour + 11) % 12) + 1 : t.Hour;
                    sb.Append(n == 1 ? h.ToString(Inv) : h.ToString("00", Inv));
                    ultimoEraHora = true;
                    break;
                }

                case 'n':
                    sb.Append(n == 1 ? t.Minute.ToString(Inv) : t.Minute.ToString("00", Inv));
                    ultimoEraHora = false;
                    break;
                case 's':
                    sb.Append(n == 1 ? t.Second.ToString(Inv) : t.Second.ToString("00", Inv));
                    ultimoEraHora = false;
                    break;
                default:
                    sb.Append(c, n);

                    if (c is not (':' or ' '))
                    {
                        ultimoEraHora = false;
                    }

                    break;
            }

            i += n;
        }

        return sb.ToString();
    }

    // ------------------------------------------------------------------ constantes

    public static bool Constante(string nombre, out object? valor) => Constantes.TryGetValue(nombre, out valor);

    private static readonly Dictionary<string, object?> Constantes = Crear();

    private static Dictionary<string, object?> Crear()
    {
        var d = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["vbCrLf"] = "\r\n",
            ["vbCr"] = "\r",
            ["vbLf"] = "\n",
            ["vbNewLine"] = "\r\n",
            ["vbTab"] = "\t",
            ["vbNullString"] = string.Empty,
            ["vbNullChar"] = "\0",
            ["vbBack"] = "\b",
            ["vbFormFeed"] = "\f",
            ["vbVerticalTab"] = "\v",
            ["vbObjectError"] = -2147221504,
            ["vbTrue"] = -1,
            ["vbFalse"] = 0,
            ["vbUseDefault"] = -2,
        };

        void N(int v, params string[] nombres)
        {
            foreach (var n in nombres)
            {
                d[n] = v;
            }
        }

        // MsgBox
        N(0, "vbOKOnly", "vbDefaultButton1", "vbApplicationModal", "vbBinaryCompare", "vbEmpty", "vbBlack", "vbGeneralDate", "vbUseSystemDayOfWeek");
        N(1, "vbOKCancel", "vbOK", "vbTextCompare", "vbNull", "vbUpperCase", "vbSunday", "vbLongDate", "vbFirstJan1");
        N(2, "vbAbortRetryIgnore", "vbCancel", "vbInteger", "vbLowerCase", "vbMonday", "vbShortDate", "vbDatabaseCompare");
        N(3, "vbYesNoCancel", "vbAbort", "vbLong", "vbProperCase", "vbTuesday", "vbLongTime");
        N(4, "vbYesNo", "vbRetry", "vbSingle", "vbWednesday", "vbShortTime");
        N(5, "vbRetryCancel", "vbIgnore", "vbDouble", "vbThursday");
        N(6, "vbYes", "vbCurrency", "vbFriday");
        N(7, "vbNo", "vbDate", "vbSaturday");
        N(8, "vbString");
        N(9, "vbObject");
        N(10, "vbError");
        N(11, "vbBoolean");
        N(12, "vbVariant");
        N(14, "vbDecimal");
        N(17, "vbByte");
        N(20, "vbLongLong");
        N(8192, "vbArray");
        N(16, "vbCritical");
        N(32, "vbQuestion");
        N(48, "vbExclamation");
        N(64, "vbInformation");
        N(256, "vbDefaultButton2");
        N(512, "vbDefaultButton3");
        N(4096, "vbSystemModal");
        N(255, "vbRed");
        N(65280, "vbGreen");
        N(16711680, "vbBlue");
        N(65535, "vbYellow");
        N(16711935, "vbMagenta");
        N(16776960, "vbCyan");
        N(16777215, "vbWhite");

        // Excel
        N(1, "xlAscending", "xlBetween", "xlCategory", "xlCellValue", "xlContinuous", "xlHairline", "xlScreen", "xlValidAlertStop",
            "xlValidateWholeNumber", "xlYes", "xlWhole", "xlGeneral", "xlSolid", "xlByRows", "xlNext", "xlA1", "xlPortrait",
            "xlPatternSolid", "xlNumbers", "xlLabelPositionBelow", "xlMarkerStyleSquare", "xlHAlignGeneral", "xlPaperLetter", "xlLandscapeNo");
        N(2, "xlNo", "xlThin", "xlValue", "xlPart", "xlDescending", "xlByColumns", "xlPrevious", "xlLandscape", "xlNotBetween",
            "xlExpression", "xlCellTypeConstants", "xlValidateDecimal", "xlValidAlertWarning", "xlUnderlineStyleSingle", "xlBitmap", "xlCalculationSemiautomatic",
            "xlTextValues", "xlMarkerStyleDiamond", "xlPrinter");
        N(3, "xlEqual", "xlValidateList", "xlValidAlertInformation", "xlMarkerStyleTriangle");
        N(4, "xlThick", "xlNotEqual", "xlCellTypeBlanks", "xlDashDot", "xlLine", "xlLogical", "xlValidateDate");
        N(5, "xlGreater", "xlDashDotDot", "xlDiagonalDown", "xlValidateTime");
        N(6, "xlLess", "xlDiagonalUp", "xlValidateTextLength", "xlCSV");
        N(7, "xlGreaterEqual", "xlEdgeLeft", "xlCenterAcrossSelection", "xlHAlignCenterAcrossSelection", "xlValidateCustom");
        N(8, "xlLessEqual", "xlEdgeTop", "xlMarkerStyleCircle", "xlPasteColumnWidths");
        N(9, "xlEdgeBottom", "xlTextString");
        N(10, "xlEdgeRight");
        N(11, "xlInsideVertical", "xlCellTypeLastCell", "xlLastCell");
        N(12, "xlInsideHorizontal", "xlCellTypeVisible");
        N(13, "xlSlantDashDot");
        N(16, "xlErrors");
        N(0, "xlContains", "xlSheetHidden", "xlSortNormal", "xlSortOnValues", "xlValidateInputOnly", "xlGuess", "xlTypePDF", "xlLabelPositionAbove",
            "xlNoChange", "xlXlsx");
        N(2, "xlSheetVeryHidden");
        N(-1, "xlSheetVisible");
        N(-4105, "xlCalculationAutomatic", "xlAutomatic", "xlColorIndexAutomatic", "xlMarkerStyleAutomatic");
        N(-4135, "xlCalculationManual", "xlManual");
        N(-4108, "xlCenter", "xlVCenter", "xlHAlignCenter", "xlVAlignCenter", "xlLabelPositionCenter");
        N(-4121, "xlDown", "xlShiftDown");
        N(-4162, "xlUp", "xlShiftUp");
        N(-4159, "xlToLeft", "xlShiftToLeft");
        N(-4161, "xlToRight", "xlShiftToRight");
        N(-4131, "xlLeft", "xlHAlignLeft", "xlLabelPositionLeft");
        N(-4152, "xlRight", "xlHAlignRight", "xlLabelPositionRight", "xlLegendPositionRight");
        N(-4160, "xlTop", "xlVAlignTop", "xlLegendPositionTop");
        N(-4107, "xlBottom", "xlVAlignBottom", "xlLegendPositionBottom");
        N(-4130, "xlJustify", "xlHAlignJustify", "xlVAlignJustify");
        N(-4117, "xlDistributed", "xlHAlignDistributed", "xlVAlignDistributed");
        N(-4142, "xlNone", "xlLineStyleNone", "xlColorIndexNone", "xlMarkerStyleNone", "xlTickMarkNone", "xlUnderlineStyleNone", "xlPatternNone");
        N(-4138, "xlMedium");
        N(-4147, "xlPicture");
        N(-4163, "xlValues", "xlPasteValues");
        N(-4123, "xlFormulas", "xlCellTypeFormulas");
        N(-4122, "xlPasteFormats");
        N(-4104, "xlPasteAll");
        N(-4119, "xlDouble", "xlUnderlineStyleDouble");
        N(-4115, "xlDash");
        N(-4118, "xlDot");
        N(-4150, "xlR1C1");
        N(-4167, "xlWorksheet");
        N(-4169, "xlXYScatter");
        N(-4168, "xlMarkerStyleX");
        N(74, "xlXYScatterLines");
        N(75, "xlXYScatterLinesNoMarkers");
        N(51, "xlColumnClustered", "xlOpenXMLWorkbook");
        N(52, "xlOpenXMLWorkbookMacroEnabled");
        N(57, "xlBarClustered");
        N(2042, "xlErrNA");
        N(2007, "xlErrDiv0");
        N(2015, "xlErrValue");
        N(2023, "xlErrRef");
        N(2029, "xlErrName");
        N(2036, "xlErrNum");
        N(2000, "xlErrNull");
        N(5, "xlThemeColorAccent1");

        // Office (formas y graficas: CadLink las deja a Excel, pero el nombre se conoce).
        N(-1, "msoTrue");
        N(0, "msoFalse", "msoEditingAuto", "msoSegmentLine");
        N(1, "msoAlignCenter", "msoArrowheadNarrow", "msoArrowheadShort", "msoEditingCorner", "msoTextOrientationHorizontal");
        N(2, "msoArrowheadTriangle");
        N(3, "msoChart");
        return d;
    }
}
