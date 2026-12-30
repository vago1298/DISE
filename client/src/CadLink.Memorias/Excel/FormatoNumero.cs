using System.Globalization;
using System.Text;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  FORMATOS DE NUMERO DE EXCEL
//
//  En el libro se guarda el VALOR (0.123456) y el formato («0.00 "cm²"»). Lo que se ve en la
//  celda, y lo que tiene que salir en la memoria, es «0.12 cm²». Aqui se aplica el formato
//  igual que Excel para los casos que salen en hojas de calculo de ingenieria: decimales,
//  miles, porcentaje, cientifico, textos entre comillas, secciones positivo;negativo;cero;texto,
//  colores [Rojo], condiciones [>=100] y fechas.
//
//  Se usa el punto decimal y la coma de miles, que es como se escriben los formatos en el
//  XML (siempre en ingles) y como se leen en Mexico.
// ============================================================================

public static class FormatoNumero
{
    private static readonly string[] Meses =
    {
        "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre",
    };

    private static readonly string[] Dias = { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };

    /// <summary>El texto que Excel muestra para un numero con ese formato, y el color si el formato lo pide.</summary>
    public static (string Texto, string? Color) Formatear(double valor, string? formato)
    {
        if (double.IsNaN(valor) || double.IsInfinity(valor))
        {
            return ("#NUM!", null);
        }

        formato ??= "General";
        var secciones = Secciones(formato);

        // Eleccion de la seccion: con condiciones explicitas [>100] se evaluan en orden; si no,
        // positivo;negativo;cero (y la cuarta es la del texto, que aqui no aplica).
        var con = secciones.Select(Condicion).ToList();
        string seccion;
        var usarAbsoluto = false;

        if (con.Any(c => c.Tiene))
        {
            var i = con.FindIndex(c => c.Tiene && c.Cumple(valor));

            if (i < 0)
            {
                // La seccion sin condicion que sigue a las condicionales es la de «lo demas».
                i = con.FindIndex(c => !c.Tiene);
            }

            seccion = i >= 0 ? secciones[i] : secciones[0];
            usarAbsoluto = i > 0 && valor < 0;
        }
        else if (secciones.Count >= 3 && valor == 0)
        {
            seccion = secciones[2];
        }
        else if (secciones.Count >= 2 && valor < 0)
        {
            seccion = secciones[1];
            usarAbsoluto = true;
        }
        else
        {
            seccion = secciones[0];
        }

        var (limpia, color) = QuitarCorchetes(seccion);

        if (limpia.Trim().Length == 0 && seccion.Length > 0 && secciones.Count > 1)
        {
            // «0;-0;;@»: la seccion del cero vacia oculta los ceros.
            return (string.Empty, color);
        }

        var v = usarAbsoluto ? Math.Abs(valor) : valor;

        if (EsGeneral(limpia))
        {
            var g = General(v);
            return (limpia.Trim().Equals("General", StringComparison.OrdinalIgnoreCase) ? g : ConGeneral(limpia, g), color);
        }

        if (EsFecha(limpia))
        {
            return (Fecha(v, limpia), color);
        }

        return (Numero(v, limpia, usarAbsoluto), color);
    }

    /// <summary>El texto de una celda de texto con ese formato (la seccion con «@», si la hay).</summary>
    public static string FormatearTexto(string texto, string? formato)
    {
        if (string.IsNullOrEmpty(formato) || formato == "General" || formato == "@")
        {
            return texto;
        }

        var secciones = Secciones(formato);
        var s = secciones.Count >= 4 ? secciones[3] : secciones.FirstOrDefault(x => x.Contains('@'));

        if (s is null)
        {
            return texto;
        }

        var (limpia, _) = QuitarCorchetes(s);
        var sb = new StringBuilder();

        for (var i = 0; i < limpia.Length; i++)
        {
            var c = limpia[i];

            switch (c)
            {
                case '"':
                    var fin = limpia.IndexOf('"', i + 1);
                    fin = fin < 0 ? limpia.Length : fin;
                    sb.Append(limpia, i + 1, Math.Max(0, fin - i - 1));
                    i = fin;
                    break;
                case '\\' when i + 1 < limpia.Length:
                    sb.Append(limpia[++i]);
                    break;
                case '_' when i + 1 < limpia.Length:
                    sb.Append(' ');
                    i++;
                    break;
                case '*' when i + 1 < limpia.Length:
                    i++;
                    break;
                case '@':
                    sb.Append(texto);
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    // ------------------------------------------------------------------ secciones

    private static List<string> Secciones(string formato)
    {
        var lista = new List<string>();
        var sb = new StringBuilder();
        var comillas = false;
        var corchete = false;

        for (var i = 0; i < formato.Length; i++)
        {
            var c = formato[i];

            if (c == '\\' && i + 1 < formato.Length && !comillas)
            {
                sb.Append(c).Append(formato[++i]);
                continue;
            }

            if (c == '"' && !corchete)
            {
                comillas = !comillas;
            }
            else if (!comillas && c == '[')
            {
                corchete = true;
            }
            else if (!comillas && c == ']')
            {
                corchete = false;
            }

            if (c == ';' && !comillas && !corchete)
            {
                lista.Add(sb.ToString());
                sb.Clear();
                continue;
            }

            sb.Append(c);
        }

        lista.Add(sb.ToString());
        return lista;
    }

    private readonly record struct CondicionFormato(bool Tiene, string Operador, double Valor)
    {
        public bool Cumple(double v) => Operador switch
        {
            ">" => v > Valor,
            ">=" => v >= Valor,
            "<" => v < Valor,
            "<=" => v <= Valor,
            "=" => v == Valor,
            "<>" => v != Valor,
            _ => false,
        };
    }

    private static CondicionFormato Condicion(string seccion)
    {
        var i = seccion.IndexOf('[');

        while (i >= 0)
        {
            var f = seccion.IndexOf(']', i);

            if (f < 0)
            {
                break;
            }

            var dentro = seccion.Substring(i + 1, f - i - 1).Trim();

            foreach (var op in new[] { ">=", "<=", "<>", ">", "<", "=" })
            {
                if (dentro.StartsWith(op, StringComparison.Ordinal)
                    && double.TryParse(dentro[op.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                {
                    return new CondicionFormato(true, op, n);
                }
            }

            i = seccion.IndexOf('[', f);
        }

        return default;
    }

    /// <summary>Quita los [Color], [condicion] y [$-locale] y devuelve el color, si habia.</summary>
    private static (string Limpia, string? Color) QuitarCorchetes(string seccion)
    {
        var sb = new StringBuilder();
        string? color = null;
        var comillas = false;

        for (var i = 0; i < seccion.Length; i++)
        {
            var c = seccion[i];

            if (c == '"')
            {
                comillas = !comillas;
            }

            if (c == '\\' && i + 1 < seccion.Length && !comillas)
            {
                sb.Append(c).Append(seccion[++i]);
                continue;
            }

            if (c == '[' && !comillas)
            {
                var f = seccion.IndexOf(']', i);

                if (f < 0)
                {
                    break;
                }

                var dentro = seccion.Substring(i + 1, f - i - 1);
                i = f;

                if (dentro.StartsWith("$", StringComparison.Ordinal))
                {
                    // [$€-x-euro] o [$-80A]: lo que va antes del guion es el simbolo a escribir.
                    var simbolo = dentro[1..].Split('-')[0];

                    if (simbolo.Length > 0)
                    {
                        sb.Append('"').Append(simbolo.Replace("\"", string.Empty)).Append('"');
                    }

                    continue;
                }

                // [h], [mm], [ss]: horas acumuladas. Se dejan como h/m/s normales.
                if (dentro.Length > 0 && dentro.All(ch => "hHmMsS".Contains(ch)))
                {
                    sb.Append(dentro);
                    continue;
                }

                color ??= dentro.ToLowerInvariant() switch
                {
                    "red" or "rojo" => "FF0000",
                    "blue" or "azul" => "0000FF",
                    "green" or "verde" => "00FF00",
                    "black" or "negro" => "000000",
                    "white" or "blanco" => "FFFFFF",
                    "yellow" or "amarillo" => "FFFF00",
                    "magenta" => "FF00FF",
                    "cyan" or "aguamarina" => "00FFFF",
                    _ => null,
                };

                continue;
            }

            sb.Append(c);
        }

        return (sb.ToString(), color);
    }

    // Lo que va entre comillas o despues de «\\» es texto fijo: en «"#"General» (el numero de
    // varilla, «#3») el «#» no es un digito del formato, y el formato sigue siendo General.
    private static string SinTextoFijo(string s)
    {
        var sb = new StringBuilder();
        var comillas = false;

        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '"')
            {
                comillas = !comillas;
            }
            else if (!comillas && s[i] == '\\')
            {
                i++;
            }
            else if (!comillas)
            {
                sb.Append(s[i]);
            }
        }

        return sb.ToString();
    }

    private static bool EsGeneral(string s)
    {
        var sinFijo = SinTextoFijo(s);
        return sinFijo.Contains("General", StringComparison.OrdinalIgnoreCase) && !sinFijo.Any(c => c is '0' or '#' or '?');
    }

    /// <summary>«"#"General» con 3 = «#3»: el texto fijo sin comillas y el numero en lugar de «General».</summary>
    private static string ConGeneral(string formato, string numero)
    {
        var sb = new StringBuilder();
        var comillas = false;

        for (var i = 0; i < formato.Length; i++)
        {
            var c = formato[i];

            if (c == '"')
            {
                comillas = !comillas;
            }
            else if (comillas)
            {
                sb.Append(c);
            }
            else if (c == '\\' && i + 1 < formato.Length)
            {
                sb.Append(formato[++i]);
            }
            else if (string.Compare(formato, i, "General", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                sb.Append(numero);
                i += 6;
            }
            else if (c is '_' or '*')
            {
                // «_)» deja el ancho de un caracter y «*-» rellena: no se escribe nada.
                i++;
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static bool EsFecha(string s)
    {
        var comillas = false;

        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];

            if (c == '"')
            {
                comillas = !comillas;
                continue;
            }

            if (comillas)
            {
                continue;
            }

            if (c == '\\' || c == '_' || c == '*')
            {
                i++;
                continue;
            }

            // La «E» del cientifico no es fecha, y «General» ya se separo antes.
            if ("yYdDhHsS".Contains(c))
            {
                return true;
            }

            if ((c == 'm' || c == 'M') && !s.Contains('0') && !s.Contains('#'))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ General

    /// <summary>El formato «General»: hasta 11 caracteres, como Excel en una celda de ancho normal.</summary>
    public static string General(double v)
    {
        if (v == 0)
        {
            return "0";
        }

        var a = Math.Abs(v);

        if (a >= 1e11 || a < 1e-9)
        {
            var e = v.ToString("0.#####E+00", CultureInfo.InvariantCulture);
            return e;
        }

        // Excel muestra a lo mas 10 cifras significativas en General; se recortan decimales
        // hasta que el texto quepa en 11 caracteres (sin contar el signo).
        for (var dec = 10; dec >= 0; dec--)
        {
            var s = Math.Round(a, dec, MidpointRounding.AwayFromZero)
                .ToString("0." + new string('#', Math.Max(dec, 0)), CultureInfo.InvariantCulture)
                .TrimEnd('.');

            if (s.Length <= 11 || dec == 0)
            {
                return (v < 0 && s != "0" ? "-" : string.Empty) + s;
            }
        }

        return v.ToString(CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------ numeros

    private static string Numero(double v, string formato, bool seccionNegativa)
    {
        // 1) Recorrer el formato separando literales y la parte numerica.
        var prefijo = new StringBuilder();
        var sufijo = new StringBuilder();
        var enteros = new StringBuilder();   // los marcadores 0 # ? antes del punto
        var decimales = new StringBuilder(); // los de despues
        var exponente = new StringBuilder();
        var hayPunto = false;
        var hayExp = false;
        var signoExp = "+";
        var miles = false;
        var escala = 0;
        var porcentajes = 0;
        var empezoNumero = false;
        var terminoNumero = false;
        var hayFraccion = false;

        void Literal(string t)
        {
            if (!empezoNumero)
            {
                prefijo.Append(t);
            }
            else
            {
                terminoNumero = true;
                sufijo.Append(t);
            }
        }

        for (var i = 0; i < formato.Length; i++)
        {
            var c = formato[i];

            switch (c)
            {
                case '"':
                {
                    var fin = formato.IndexOf('"', i + 1);
                    fin = fin < 0 ? formato.Length : fin;
                    Literal(formato.Substring(i + 1, Math.Max(0, fin - i - 1)));
                    i = fin;
                    break;
                }
                case '\\' when i + 1 < formato.Length:
                    Literal(formato[++i].ToString());
                    break;
                case '_' when i + 1 < formato.Length:
                    // «_)» deja el hueco del parentesis: un espacio.
                    Literal(" ");
                    i++;
                    break;
                case '*' when i + 1 < formato.Length:
                    i++;
                    break;
                case '0' or '#' or '?' when !terminoNumero || hayExp:
                    empezoNumero = true;

                    if (hayExp)
                    {
                        exponente.Append(c);
                    }
                    else if (hayPunto)
                    {
                        decimales.Append(c);
                    }
                    else
                    {
                        enteros.Append(c);
                    }

                    break;
                case '.' when empezoNumero && !hayPunto && !hayExp && !terminoNumero:
                case '.' when !empezoNumero && i + 1 < formato.Length && formato[i + 1] is '0' or '#' or '?':
                    empezoNumero = true;
                    hayPunto = true;
                    break;
                case ',' when empezoNumero && !terminoNumero:
                    // Una coma entre marcadores = separador de miles; al final = dividir entre 1000.
                    var siguienteEsMarcador = i + 1 < formato.Length && formato[i + 1] is '0' or '#' or '?';

                    if (siguienteEsMarcador && !hayPunto)
                    {
                        miles = true;
                    }
                    else if (!siguienteEsMarcador)
                    {
                        escala++;
                    }

                    break;
                case '%':
                    porcentajes++;
                    Literal("%");
                    break;
                case 'E' or 'e' when empezoNumero && i + 1 < formato.Length && formato[i + 1] is '+' or '-':
                    hayExp = true;
                    signoExp = formato[i + 1].ToString();
                    i++;
                    break;
                case '/' when empezoNumero:
                    hayFraccion = true;
                    break;
                default:
                    Literal(c.ToString());
                    break;
            }
        }

        if (!empezoNumero)
        {
            // Formato sin marcadores: solo literales (p. ej. «"CUMPLE"»).
            return prefijo.ToString() + sufijo;
        }

        // Las fracciones («# ?/?», «# ??/16»: el r del espectro del MDOC, el grueso de las placas en pulgadas de
        // Conexiones de Acero) como las escribe Excel: «1/2», «5/16», «1 3/8». Antes salian con decimales y con
        // los «??» del formato pegados («.5 ??»).
        if (hayFraccion)
        {
            return CadLink.Memorias.Calculo.FuncionesExcel.FormatearComoExcel(seccionNegativa ? Math.Abs(v) : v, formato);
        }

        var x = v;

        for (var p = 0; p < porcentajes; p++)
        {
            x *= 100;
        }

        for (var e = 0; e < escala; e++)
        {
            x /= 1000;
        }

        var negativo = x < 0 && !seccionNegativa;
        x = Math.Abs(x);

        var minDec = decimales.ToString().Count(ch => ch == '0');
        var maxDec = decimales.Length;

        string cuerpo;

        if (hayExp)
        {
            var exp = x == 0 ? 0 : (int)Math.Floor(Math.Log10(x));

            // «##0.0E+0»: el exponente va en multiplos del numero de marcadores enteros.
            var grupo = enteros.Length > 1 && enteros.ToString().Contains('#') ? enteros.Length : 1;

            if (grupo > 1)
            {
                exp = (int)Math.Floor(exp / (double)grupo) * grupo;
            }

            var mant = x == 0 ? 0 : x / Math.Pow(10, exp);
            mant = Math.Round(mant, maxDec, MidpointRounding.AwayFromZero);

            if (mant >= Math.Pow(10, grupo))
            {
                mant /= Math.Pow(10, grupo);
                exp += grupo;
            }

            var m = PartesNumero(mant, enteros.ToString(), minDec, maxDec, false);
            var digitosExp = Math.Max(1, exponente.ToString().Count(ch => ch == '0'));
            var se = exp < 0 ? "-" : signoExp == "+" ? "+" : string.Empty;
            cuerpo = m + "E" + se + Math.Abs(exp).ToString(new string('0', digitosExp), CultureInfo.InvariantCulture);
        }
        else
        {
            cuerpo = PartesNumero(x, enteros.ToString(), minDec, maxDec, miles);
        }

        // «-0.00» no existe en Excel: si el redondeo dejo cero, sin signo.
        if (negativo && cuerpo.Any(ch => ch is >= '1' and <= '9'))
        {
            return "-" + prefijo + cuerpo + sufijo;
        }

        return prefijo + cuerpo + sufijo;
    }

    private static string PartesNumero(double x, string enteros, int minDec, int maxDec, bool miles)
    {
        var redondeado = Math.Round(x, Math.Min(maxDec, 15), MidpointRounding.AwayFromZero);
        var texto = redondeado.ToString("F" + Math.Min(maxDec, 15), CultureInfo.InvariantCulture);
        var punto = texto.IndexOf('.');
        var ent = punto < 0 ? texto : texto[..punto];
        var dec = punto < 0 ? string.Empty : texto[(punto + 1)..];

        // Decimales opcionales (#) que salen en cero se quitan; los «?» dejan un espacio.
        var opcionales = maxDec - minDec;

        while (opcionales > 0 && dec.Length > minDec && dec.EndsWith('0'))
        {
            dec = dec[..^1];
            opcionales--;
        }

        var minEnt = enteros.Count(ch => ch == '0');

        if (ent == "0" && minEnt == 0)
        {
            ent = string.Empty;
        }

        if (ent.Length < minEnt)
        {
            ent = new string('0', minEnt - ent.Length) + ent;
        }

        if (miles && ent.Length > 3)
        {
            var sb = new StringBuilder();
            var cuenta = 0;

            for (var i = ent.Length - 1; i >= 0; i--)
            {
                sb.Insert(0, ent[i]);

                if (++cuenta % 3 == 0 && i > 0)
                {
                    sb.Insert(0, ',');
                }
            }

            ent = sb.ToString();
        }

        if (maxDec == 0)
        {
            return ent.Length == 0 ? "0" : ent;
        }

        if (dec.Length == 0)
        {
            // «0.##» con valor entero: Excel deja el punto («5.»). En una memoria se ve como
            // error de dedo, asi que se quita.
            return ent.Length == 0 ? "0" : ent;
        }

        return ent + "." + dec;
    }

    // ------------------------------------------------------------------ fechas

    private static string Fecha(double v, string formato)
    {
        DateTime f;

        try
        {
            f = DateTime.FromOADate(v);
        }
        catch (ArgumentException)
        {
            return General(v);
        }

        var ampm = formato.Contains("AM/PM", StringComparison.OrdinalIgnoreCase)
                   || formato.Contains("A/P", StringComparison.OrdinalIgnoreCase);
        var sb = new StringBuilder();
        var anteriorFueHora = false;

        for (var i = 0; i < formato.Length; i++)
        {
            var c = formato[i];

            if (c == '"')
            {
                var fin = formato.IndexOf('"', i + 1);
                fin = fin < 0 ? formato.Length : fin;
                sb.Append(formato, i + 1, Math.Max(0, fin - i - 1));
                i = fin;
                continue;
            }

            if (c == '\\' && i + 1 < formato.Length)
            {
                sb.Append(formato[++i]);
                continue;
            }

            if (c is '_' or '*')
            {
                i++;
                continue;
            }

            if (formato.Length - i >= 5 && string.Compare(formato, i, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)
            {
                sb.Append(f.Hour < 12 ? "a. m." : "p. m.");
                i += 4;
                continue;
            }

            var n = 1;

            while (i + n < formato.Length && char.ToLowerInvariant(formato[i + n]) == char.ToLowerInvariant(c))
            {
                n++;
            }

            switch (char.ToLowerInvariant(c))
            {
                case 'y':
                    sb.Append(n <= 2 ? (f.Year % 100).ToString("00", CultureInfo.InvariantCulture) : f.Year.ToString(CultureInfo.InvariantCulture));
                    anteriorFueHora = false;
                    break;
                case 'd':
                    sb.Append(n switch
                    {
                        1 => f.Day.ToString(CultureInfo.InvariantCulture),
                        2 => f.Day.ToString("00", CultureInfo.InvariantCulture),
                        3 => Dias[(int)f.DayOfWeek][..3],
                        _ => Dias[(int)f.DayOfWeek],
                    });
                    anteriorFueHora = false;
                    break;
                case 'm':
                    // «m» despues de una hora, o antes de segundos, son minutos.
                    var resto = formato[(i + n)..].TrimStart(' ', ':');
                    var esMinuto = anteriorFueHora || resto.StartsWith('s') || resto.StartsWith('S');

                    if (esMinuto && n <= 2)
                    {
                        sb.Append(n == 1 ? f.Minute.ToString(CultureInfo.InvariantCulture) : f.Minute.ToString("00", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(n switch
                        {
                            1 => f.Month.ToString(CultureInfo.InvariantCulture),
                            2 => f.Month.ToString("00", CultureInfo.InvariantCulture),
                            3 => Meses[f.Month - 1][..3],
                            5 => Meses[f.Month - 1][..1],
                            _ => Meses[f.Month - 1],
                        });
                    }

                    anteriorFueHora = false;
                    break;
                case 'h':
                    var h = ampm ? ((f.Hour + 11) % 12) + 1 : f.Hour;
                    sb.Append(n == 1 ? h.ToString(CultureInfo.InvariantCulture) : h.ToString("00", CultureInfo.InvariantCulture));
                    anteriorFueHora = true;
                    break;
                case 's':
                    sb.Append(n == 1 ? f.Second.ToString(CultureInfo.InvariantCulture) : f.Second.ToString("00", CultureInfo.InvariantCulture));
                    anteriorFueHora = false;
                    break;
                default:
                    sb.Append(formato, i, n);
                    break;
            }

            i += n - 1;
        }

        return sb.ToString();
    }
}
