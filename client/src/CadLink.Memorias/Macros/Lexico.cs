using System.Globalization;
using System.Text;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS PALABRAS DE UN MODULO DE VBA
//
//  CadLink corre las macros de los libros el mismo (ver Interprete): el primer paso es partir
//  el codigo en palabras, como lo hace el editor de VBA:
//    - un comentario empieza con «'» (o Rem) y llega al final del renglon;
//    - « _» al final de un renglon lo continua en el siguiente;
//    - «:» separa dos instrucciones del mismo renglon (o cierra una etiqueta: «EH:»);
//    - los textos van entre comillas, y «""» es una comilla dentro del texto;
//    - los numeros pueden llevar tipo (1#, 2&) o ser hexadecimales (&H1F);
//    - los nombres pueden llevar tipo ($, %, &, #, !, @): Trim$, Mid$.
//  Del parentesis se recuerda si lleva espacio antes: en una instruccion, «Foo (x)» pasa «(x)»
//  como argumento y «ws.Cells(1, 2).Value = 5» indexa. Asi lo escribe el editor de VBA.
// ============================================================================

public enum TipoPalabra
{
    Nombre,
    Numero,
    Texto,
    Fecha,
    Simbolo,
    FinDeInstruccion,
    Fin,
}

/// <summary>Una palabra: su tipo, su texto (o valor), el renglon y si lleva espacio antes.</summary>
public sealed record Palabra(TipoPalabra Tipo, string Texto, object? Valor, int Renglon, bool EspacioAntes)
{
    public bool Es(string texto) => (Tipo is TipoPalabra.Nombre or TipoPalabra.Simbolo) && string.Equals(Texto, texto, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Tipo == TipoPalabra.FinDeInstruccion ? "⏎" : Texto;
}

/// <summary>Un error de sintaxis en el codigo de una macro (con su renglon).</summary>
public sealed class ErrorDeSintaxis : Exception
{
    public ErrorDeSintaxis(string mensaje, int renglon) : base($"renglón {renglon}: {mensaje}") => Renglon = renglon;

    public int Renglon { get; }
}

public static class Lexico
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Las palabras del codigo. Los renglones vacios no dan nada; cada renglon termina en FinDeInstruccion.</summary>
    public static List<Palabra> Partir(string codigo)
    {
        var res = new List<Palabra>();
        var t = codigo.Replace("\r\n", "\n").Replace('\r', '\n');
        var i = 0;
        var renglon = 1;
        var espacio = false;

        void Agregar(TipoPalabra tipo, string texto, object? valor = null)
        {
            res.Add(new Palabra(tipo, texto, valor, renglon, espacio));
            espacio = false;
        }

        void FinDeRenglon()
        {
            if (res.Count > 0 && res[^1].Tipo != TipoPalabra.FinDeInstruccion)
            {
                Agregar(TipoPalabra.FinDeInstruccion, "\n");
            }
        }

        while (i < t.Length)
        {
            var ch = t[i];

            if (ch == '\n')
            {
                FinDeRenglon();
                renglon++;
                i++;
                espacio = false;
                continue;
            }

            if (ch is ' ' or '\t' or '\u00A0')
            {
                espacio = true;
                i++;
                continue;
            }

            // « _» al final del renglon: sigue en el siguiente.
            if (ch == '_' && (i == 0 || t[i - 1] is ' ' or '\t'))
            {
                var j = i + 1;

                while (j < t.Length && t[j] is ' ' or '\t')
                {
                    j++;
                }

                if (j >= t.Length || t[j] == '\n')
                {
                    i = j + 1;
                    renglon++;
                    espacio = true;
                    continue;
                }
            }

            if (ch == '\'')
            {
                while (i < t.Length && t[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (ch == '"')
            {
                var sb = new StringBuilder();
                i++;

                while (true)
                {
                    if (i >= t.Length || t[i] == '\n')
                    {
                        throw new ErrorDeSintaxis("falta cerrar las comillas de un texto", renglon);
                    }

                    if (t[i] == '"')
                    {
                        if (i + 1 < t.Length && t[i + 1] == '"')
                        {
                            sb.Append('"');
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    sb.Append(t[i]);
                    i++;
                }

                Agregar(TipoPalabra.Texto, sb.ToString(), sb.ToString());
                continue;
            }

            if (char.IsDigit(ch) || (ch == '.' && i + 1 < t.Length && char.IsDigit(t[i + 1]) && !TerminaEnValor(res, espacio)))
            {
                i = Numero(t, i, out var valor, out var texto);
                Agregar(TipoPalabra.Numero, texto, valor);
                continue;
            }

            if (ch == '&' && i + 1 < t.Length && (t[i + 1] is 'H' or 'h' or 'O' or 'o') && i + 2 < t.Length && Uri.IsHexDigit(t[i + 2]))
            {
                var hex = t[i + 1] is 'H' or 'h';
                var j = i + 2;

                while (j < t.Length && (hex ? Uri.IsHexDigit(t[j]) : t[j] is >= '0' and <= '7'))
                {
                    j++;
                }

                var digitos = t[(i + 2)..j];
                var largo = Convert.ToInt64(digitos, hex ? 16 : 8);

                // &HFFFF es -1 (Integer) y &HFFFFFFFF es -1 (Long), como en VBA.
                object v = digitos.Length <= 4 ? (int)(short)largo : (int)(uint)largo;

                if (j < t.Length && t[j] is '&' or '%' or '^')
                {
                    if (t[j] == '&')
                    {
                        v = (int)(uint)largo;
                    }

                    j++;
                }

                Agregar(TipoPalabra.Numero, t[i..j], v);
                i = j;
                continue;
            }

            if (ch == '#' && FechaLiteral(t, i, out var fin, out var fecha))
            {
                Agregar(TipoPalabra.Fecha, t[i..fin], fecha);
                i = fin;
                continue;
            }

            if (char.IsLetter(ch) || ch == '_' || ch == '[')
            {
                var j = i;
                string nombre;

                if (ch == '[')
                {
                    // [Nombre con espacios]
                    var cierre = t.IndexOf(']', i);

                    if (cierre < 0)
                    {
                        throw new ErrorDeSintaxis("falta cerrar el corchete", renglon);
                    }

                    nombre = t[(i + 1)..cierre];
                    j = cierre + 1;
                }
                else
                {
                    while (j < t.Length && (char.IsLetterOrDigit(t[j]) || t[j] == '_'))
                    {
                        j++;
                    }

                    nombre = t[i..j];

                    // El tipo pegado al nombre (Trim$, x%, n&); «!» solo si no sigue un nombre (a!b es otra cosa).
                    if (j < t.Length && t[j] is '$' or '%' or '#' or '@'
                        || (j < t.Length && t[j] == '&' && !(j + 1 < t.Length && (char.IsLetterOrDigit(t[j + 1]) || t[j + 1] == '_')) && !EsConcatenacion(t, j))
                        || (j < t.Length && t[j] == '!' && !(j + 1 < t.Length && (char.IsLetter(t[j + 1]) || t[j + 1] == '['))))
                    {
                        nombre += t[j];
                        j++;
                    }
                }

                // Rem: comentario hasta el final del renglon (solo al principio de una instruccion).
                if (string.Equals(nombre, "Rem", StringComparison.OrdinalIgnoreCase)
                    && (res.Count == 0 || res[^1].Tipo == TipoPalabra.FinDeInstruccion || res[^1].Es(":")))
                {
                    while (i < t.Length && t[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                Agregar(TipoPalabra.Nombre, nombre);
                i = j;
                continue;
            }

            // Simbolos de dos letras primero.
            if (i + 1 < t.Length)
            {
                var dos = t.Substring(i, 2);

                if (dos is "<=" or ">=" or "<>" or ":=" or "=<" or "=>" or "><")
                {
                    Agregar(TipoPalabra.Simbolo, dos switch { "=<" => "<=", "=>" => ">=", "><" => "<>", _ => dos });
                    i += 2;
                    continue;
                }
            }

            if ("()=,.+-*/\\^&<>:;!#?{}".IndexOf(ch) >= 0)
            {
                if (ch == ':')
                {
                    // «:» separa instrucciones; el parser decide si cierra una etiqueta.
                    Agregar(TipoPalabra.Simbolo, ":");
                    i++;
                    continue;
                }

                Agregar(TipoPalabra.Simbolo, ch.ToString());
                i++;
                continue;
            }

            throw new ErrorDeSintaxis($"no se entiende «{ch}»", renglon);
        }

        FinDeRenglon();
        res.Add(new Palabra(TipoPalabra.Fin, string.Empty, null, renglon, false));
        return res;
    }

    /// <summary>«x&y» es «x & y» (concatenar); «x&» al final es un Long.</summary>
    private static bool EsConcatenacion(string t, int j)
    {
        var k = j + 1;

        while (k < t.Length && t[k] is ' ' or '\t')
        {
            k++;
        }

        return k < t.Length && t[k] is '"' or '(' || (k < t.Length && (char.IsLetterOrDigit(t[k]) || t[k] == '_') && k > j + 1);
    }

    /// <summary>Lo anterior es un valor (entonces «.5» no puede empezar un numero: es «x.5»... que no se usa).</summary>
    private static bool TerminaEnValor(List<Palabra> res, bool espacio) =>
        !espacio && res.Count > 0 && res[^1].Tipo is TipoPalabra.Nombre or TipoPalabra.Numero && !res[^1].Es("=");

    private static int Numero(string t, int i, out object valor, out string texto)
    {
        var j = i;

        while (j < t.Length && char.IsDigit(t[j]))
        {
            j++;
        }

        var decimales = false;

        if (j < t.Length && t[j] == '.' && j + 1 <= t.Length)
        {
            decimales = true;
            j++;

            while (j < t.Length && char.IsDigit(t[j]))
            {
                j++;
            }
        }

        if (j < t.Length && t[j] is 'E' or 'e' or 'D' or 'd')
        {
            var k = j + 1;

            if (k < t.Length && t[k] is '+' or '-')
            {
                k++;
            }

            if (k < t.Length && char.IsDigit(t[k]))
            {
                decimales = true;
                j = k;

                while (j < t.Length && char.IsDigit(t[j]))
                {
                    j++;
                }
            }
        }

        var cuerpo = t[i..j].Replace('D', 'E').Replace('d', 'E');
        var sufijo = j < t.Length && t[j] is '#' or '!' or '@' or '&' or '%' or '^' && !(j + 1 < t.Length && char.IsLetterOrDigit(t[j + 1])) ? t[j] : '\0';

        if (sufijo != '\0')
        {
            j++;
        }

        texto = t[i..j];
        var d = double.Parse(cuerpo, NumberStyles.Float, Inv);

        valor = sufijo switch
        {
            '#' or '!' => d,
            '@' => (decimal)d,
            '&' => (int)d,
            '%' => (short)d,
            _ when decimales => d,
            _ when d is >= short.MinValue and <= short.MaxValue => (short)d,
            _ when d is >= int.MinValue and <= int.MaxValue => (int)d,
            _ => d,
        };

        return j;
    }

    /// <summary>Una fecha escrita «#1/31/2024#» o «#12:30:00#».</summary>
    private static bool FechaLiteral(string t, int i, out int fin, out DateTime fecha)
    {
        fin = i;
        fecha = default;
        var cierre = t.IndexOf('#', i + 1);

        if (cierre < 0 || cierre - i > 40 || t[(i + 1)..cierre].Contains('\n'))
        {
            return false;
        }

        var cuerpo = t[(i + 1)..cierre];

        if (!System.Text.RegularExpressions.Regex.IsMatch(cuerpo, @"^\s*[\d/:\- APMapm]+\s*$")
            || !DateTime.TryParse(cuerpo, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.AllowWhiteSpaces, out fecha))
        {
            return false;
        }

        fin = cierre + 1;
        return true;
    }
}
