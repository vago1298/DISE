using System.Globalization;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS FORMULAS DE EXCEL, LEIDAS POR CADLINK
//
//  Para que las hojas de calculo se editen y se recalculen dentro de CadLink, sin Excel (como
//  MDOC Viento, que es codigo y no un libro), CadLink tiene que entender las formulas que
//  Excel guarda en el libro. Excel las guarda en ingles y sin el «=» («IF(C5>0,SQRT(C5),0)»),
//  en el XML de cada hoja; aqui se convierten en un arbol (Nodo) que luego se evalua con los
//  valores del libro (LibroCalculo).
//
//  Lo que se entiende es lo que traen las hojas de la empresa y lo comun de cualquier hoja de
//  ingenieria: numeros, textos, VERDADERO/FALSO, errores, referencias (A1, $A$1, A1:B5, A:A,
//  1:3, Hoja!A1, 'Hoja con espacios'!A1, libros externos [1]Hoja!A1), nombres definidos,
//  matrices constantes {1,2;3,4}, operadores con la precedencia de Excel (el menos de un
//  numero va antes que la potencia: -2^2 = 4) y funciones. Una formula que no se entiende no
//  se recalcula: conserva el resultado que guardo Excel.
// ============================================================================

/// <summary>El contexto de una evaluacion: la celda que se calcula y, en formulas compartidas, cuanto se movio de la original.</summary>
public readonly struct Contexto
{
    public Contexto(HojaCalculo hoja, int fila, int columna, int df, int dc, bool matricial)
    {
        Hoja = hoja;
        Fila = fila;
        Columna = columna;
        DF = df;
        DC = dc;
        Matricial = matricial;
    }

    public HojaCalculo Hoja { get; }

    public int Fila { get; }

    public int Columna { get; }

    /// <summary>Renglones que se movio la formula desde donde se leyo (las referencias relativas se mueven igual).</summary>
    public int DF { get; }

    public int DC { get; }

    /// <summary>Formula de matriz ({=...}): los rangos se operan elemento por elemento.</summary>
    public bool Matricial { get; }
}

/// <summary>Una referencia ya resuelta: un rango de una hoja.</summary>
public sealed class Rango
{
    public Rango(HojaCalculo hoja, int f1, int c1, int f2, int c2)
    {
        Hoja = hoja;
        F1 = Math.Min(f1, f2);
        C1 = Math.Min(c1, c2);
        F2 = Math.Max(f1, f2);
        C2 = Math.Max(c1, c2);
    }

    public HojaCalculo Hoja { get; }

    public int F1 { get; }

    public int C1 { get; }

    public int F2 { get; }

    public int C2 { get; }

    public int Filas => F2 - F1 + 1;

    public int Columnas => C2 - C1 + 1;

    public bool EsCelda => F1 == F2 && C1 == C2;
}

/// <summary>Una matriz de valores: constante ({1,2;3,4}) o lo que da un rango operado en una formula de matriz.</summary>
public sealed class Matriz
{
    public Matriz(object?[,] valores) => V = valores;

    public object?[,] V { get; }

    public int Filas => V.GetLength(0);

    public int Columnas => V.GetLength(1);
}

/// <summary>Los errores de Excel, como los guarda en el libro.</summary>
public static class ErroresExcel
{
    public static readonly ErrorExcel Div0 = new("#DIV/0!");
    public static readonly ErrorExcel Valor = new("#VALUE!");
    public static readonly ErrorExcel Ref = new("#REF!");
    public static readonly ErrorExcel Nombre = new("#NAME?");
    public static readonly ErrorExcel Num = new("#NUM!");
    public static readonly ErrorExcel NA = new("#N/A");
    public static readonly ErrorExcel Nulo = new("#NULL!");

    private static readonly ErrorExcel[] Todos = { Div0, Valor, Ref, Nombre, Num, NA, Nulo };

    /// <summary>El error con ese texto («#N/A»), tambien en español («#¡VALOR!»), o null.</summary>
    public static ErrorExcel? De(string texto)
    {
        var t = texto.Trim().ToUpperInvariant();
        t = t switch
        {
            "#¡DIV/0!" => "#DIV/0!",
            "#¡VALOR!" => "#VALUE!",
            "#¡REF!" => "#REF!",
            "#¿NOMBRE?" => "#NAME?",
            "#¡NUM!" => "#NUM!",
            "#¡NULO!" => "#NULL!",
            _ => t,
        };
        return Todos.FirstOrDefault(e => e.Texto == t);
    }
}

/// <summary>Una formula que no se pudo leer.</summary>
public sealed class FormulaInvalida : Exception
{
    public FormulaInvalida(string mensaje) : base(mensaje)
    {
    }
}

/// <summary>Un pedazo de formula ya entendido.</summary>
public abstract class Nodo
{
    internal abstract object? Evaluar(LibroCalculo l, in Contexto c);
}

internal sealed class NConstante : Nodo
{
    public NConstante(object? v) => V = v;

    public object? V { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c) => V;
}

/// <summary>Un argumento que se dejo vacio: «IF(A1,,2)».</summary>
internal sealed class NFalta : Nodo
{
    public static readonly NFalta Uno = new();

    internal override object? Evaluar(LibroCalculo l, in Contexto c) => null;
}

internal sealed class NMatriz : Nodo
{
    public NMatriz(Matriz m) => M = m;

    public Matriz M { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c) => M;
}

/// <summary>
/// Una referencia (A1, $A$1:B$5, A:A, 1:3), de la hoja de la formula o de otra. Las partes sin
/// «$» se mueven con la formula (formulas compartidas o copiadas: Contexto.DF y DC).
/// </summary>
internal sealed class NReferencia : Nodo
{
    public const int MaxFila = 1048576;
    public const int MaxColumna = 16384;

    public NReferencia(HojaCalculo? hoja, int f1, int c1, int f2, int c2, bool af1, bool ac1, bool af2, bool ac2)
    {
        Hoja = hoja;
        F1 = f1;
        C1 = c1;
        F2 = f2;
        C2 = c2;
        AF1 = af1;
        AC1 = ac1;
        AF2 = af2;
        AC2 = ac2;
    }

    /// <summary>Null = la hoja de la formula.</summary>
    public HojaCalculo? Hoja { get; }

    public int F1 { get; }

    public int C1 { get; }

    public int F2 { get; }

    public int C2 { get; }

    public bool AF1 { get; }

    public bool AC1 { get; }

    public bool AF2 { get; }

    public bool AC2 { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c)
    {
        var f1 = AF1 ? F1 : F1 + c.DF;
        var c1 = AC1 ? C1 : C1 + c.DC;
        var f2 = AF2 ? F2 : F2 + c.DF;
        var c2 = AC2 ? C2 : C2 + c.DC;

        if (f1 < 1 || c1 < 1 || f2 < 1 || c2 < 1 || f1 > MaxFila || f2 > MaxFila || c1 > MaxColumna || c2 > MaxColumna)
        {
            return ErroresExcel.Ref;
        }

        return new Rango(Hoja ?? c.Hoja, f1, c1, f2, c2);
    }
}

/// <summary>Un nombre definido del libro («SISMOX», «h», «Hoja!Nombre», «[0]!Nombre»).</summary>
internal sealed class NNombre : Nodo
{
    public NNombre(string nombre, HojaCalculo? hoja, bool delLibro = false)
    {
        Nombre = nombre;
        Hoja = hoja;
        DelLibro = delLibro;
    }

    public string Nombre { get; }

    /// <summary>«Hoja!Nombre»: el nombre local de esa hoja.</summary>
    public HojaCalculo? Hoja { get; }

    /// <summary>
    /// «[0]!Nombre»: asi escribe Excel en el archivo un nombre del libro (el libro 0 es este mismo). Se busca
    /// el nombre del libro, no el local de la hoja de la formula (LibroCalculo.ArbolDe).
    /// </summary>
    public bool DelLibro { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c) => l.EvaluarNombre(this, c);
}

internal sealed class NFuncion : Nodo
{
    public NFuncion(string nombre, Funcion? f, Nodo[] args)
    {
        Nombre = nombre;
        F = f;
        Args = args;
    }

    public string Nombre { get; }

    public Funcion? F { get; }

    public Nodo[] Args { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c) => F is null ? ErroresExcel.Nombre : F(l, Args, c);
}

internal sealed class NUnario : Nodo
{
    public NUnario(char op, Nodo a)
    {
        Op = op;
        A = a;
    }

    public char Op { get; }

    public Nodo A { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c)
    {
        var v = l.Escalar(A.Evaluar(l, c), c);

        if (v is Matriz m)
        {
            return OperarExcel.Elemento(m, x => Una(x));
        }

        return Una(v);

        object? Una(object? x)
        {
            var n = ConvExcel.Numero(x);

            if (n is not double d)
            {
                return n;
            }

            return Op switch
            {
                '-' => -d,
                '%' => d / 100,
                _ => d,
            };
        }
    }
}

internal sealed class NBinario : Nodo
{
    public NBinario(string op, Nodo a, Nodo b)
    {
        Op = op;
        A = a;
        B = b;
    }

    public string Op { get; }

    public Nodo A { get; }

    public Nodo B { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c)
    {
        var a = l.Escalar(A.Evaluar(l, c), c);
        var b = l.Escalar(B.Evaluar(l, c), c);

        if (a is Matriz || b is Matriz)
        {
            return OperarExcel.Matrices(a, b, (x, y) => OperarExcel.Binario(Op, x, y));
        }

        return OperarExcel.Binario(Op, a, b);
    }
}

/// <summary>«A1:INDEX(...)»: el rango que va de una referencia a otra.</summary>
internal sealed class NEntre : Nodo
{
    public NEntre(Nodo a, Nodo b)
    {
        A = a;
        B = b;
    }

    public Nodo A { get; }

    public Nodo B { get; }

    internal override object? Evaluar(LibroCalculo l, in Contexto c)
    {
        var a = A.Evaluar(l, c);
        var b = B.Evaluar(l, c);

        if (a is ErrorExcel ea)
        {
            return ea;
        }

        if (b is ErrorExcel eb)
        {
            return eb;
        }

        if (a is Rango ra && b is Rango rb && ReferenceEquals(ra.Hoja, rb.Hoja))
        {
            return new Rango(ra.Hoja, Math.Min(ra.F1, rb.F1), Math.Min(ra.C1, rb.C1), Math.Max(ra.F2, rb.F2), Math.Max(ra.C2, rb.C2));
        }

        return ErroresExcel.Valor;
    }
}

/// <summary>Una funcion de Excel: recibe sus argumentos sin evaluar (IF evalua solo la rama que toca).</summary>
public delegate object? Funcion(LibroCalculo l, Nodo[] args, Contexto c);

/// <summary>Lee el texto de una formula y devuelve su arbol.</summary>
internal sealed class LectorFormula
{
    private readonly string _s;
    private readonly LibroCalculo _libro;
    private int _i;

    private LectorFormula(string texto, LibroCalculo libro)
    {
        _s = texto;
        _libro = libro;
    }

    public static Nodo Leer(string texto, LibroCalculo libro)
    {
        var t = texto.TrimStart();

        if (t.StartsWith('='))
        {
            t = t[1..];
        }

        var lector = new LectorFormula(t, libro);
        var n = lector.Comparacion();
        lector.Espacios();

        if (lector._i < lector._s.Length)
        {
            throw new FormulaInvalida($"sobra «{lector._s[lector._i..]}»");
        }

        return n;
    }

    private char Car => _i < _s.Length ? _s[_i] : '\0';

    private char Sig(int k = 1) => _i + k < _s.Length ? _s[_i + k] : '\0';

    private void Espacios()
    {
        while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\n' || _s[_i] == '\r' || _s[_i] == '\t'))
        {
            _i++;
        }
    }

    private Nodo Comparacion()
    {
        var a = Concatenar();

        while (true)
        {
            Espacios();
            string? op = null;

            if (Car == '<' && Sig() == '=')
            {
                op = "<=";
            }
            else if (Car == '>' && Sig() == '=')
            {
                op = ">=";
            }
            else if (Car == '<' && Sig() == '>')
            {
                op = "<>";
            }
            else if (Car is '=' or '<' or '>')
            {
                op = Car.ToString();
            }

            if (op is null)
            {
                return a;
            }

            _i += op.Length;
            a = new NBinario(op, a, Concatenar());
        }
    }

    private Nodo Concatenar()
    {
        var a = Suma();

        while (true)
        {
            Espacios();

            if (Car != '&')
            {
                return a;
            }

            _i++;
            a = new NBinario("&", a, Suma());
        }
    }

    private Nodo Suma()
    {
        var a = Producto();

        while (true)
        {
            Espacios();

            if (Car is not ('+' or '-'))
            {
                return a;
            }

            var op = Car.ToString();
            _i++;
            a = new NBinario(op, a, Producto());
        }
    }

    private Nodo Producto()
    {
        var a = Potencia();

        while (true)
        {
            Espacios();

            if (Car is not ('*' or '/'))
            {
                return a;
            }

            var op = Car.ToString();
            _i++;
            a = new NBinario(op, a, Potencia());
        }
    }

    private Nodo Potencia()
    {
        var a = Porcentaje();

        while (true)
        {
            Espacios();

            if (Car != '^')
            {
                return a;
            }

            _i++;
            a = new NBinario("^", a, Porcentaje());
        }
    }

    private Nodo Porcentaje()
    {
        var a = Unario();

        while (true)
        {
            Espacios();

            if (Car != '%')
            {
                return a;
            }

            _i++;
            a = new NUnario('%', a);
        }
    }

    // En Excel el signo de un numero va antes que la potencia y el porcentaje: -2^2 = 4.
    private Nodo Unario()
    {
        Espacios();

        if (Car == '-')
        {
            _i++;
            return new NUnario('-', Unario());
        }

        if (Car == '+')
        {
            _i++;
            return Unario();
        }

        return Entre();
    }

    private Nodo Entre()
    {
        var a = Primario();

        while (true)
        {
            Espacios();

            if (Car != ':')
            {
                return a;
            }

            _i++;
            var b = Primario();

            // «Hoja!A1:B5» llega como dos referencias: se juntan en una (la segunda es de la
            // misma hoja que la primera).
            if (a is NReferencia ra && b is NReferencia rb && (rb.Hoja is null || ReferenceEquals(rb.Hoja, ra.Hoja)))
            {
                a = new NReferencia(ra.Hoja, ra.F1, ra.C1, rb.F2, rb.C2, ra.AF1, ra.AC1, rb.AF2, rb.AC2);
            }
            else
            {
                a = new NEntre(a, b);
            }
        }
    }

    private Nodo Primario()
    {
        Espacios();
        var c = Car;

        if (c == '\0')
        {
            throw new FormulaInvalida("termina antes de tiempo");
        }

        if (c == '(')
        {
            _i++;
            var n = Comparacion();
            Espacios();
            Esperar(')');
            return n;
        }

        if (c == '"')
        {
            return new NConstante(Texto());
        }

        if (c == '{')
        {
            return new NMatriz(MatrizConstante());
        }

        if (c == '#')
        {
            return new NConstante(ErrorLiteral());
        }

        if (char.IsDigit(c) || (c == '.' && char.IsDigit(Sig())))
        {
            // «4:8»: renglones completos.
            if (FilasCompletas(null) is { } filas)
            {
                return filas;
            }

            return new NConstante(Numero());
        }

        if (c == '\'')
        {
            var nombre = Comillas();
            Esperar('!');
            return EnHoja(nombre);
        }

        if (c == '[')
        {
            // Libro externo sin comillas: [1]HOJA!A1
            var j = _s.IndexOf(']', _i);

            if (j < 0)
            {
                throw new FormulaInvalida("libro externo sin «]»");
            }

            var libro = _s[_i..(j + 1)];
            _i = j + 1;

            if (Car == '!')
            {
                // «[0]!Nombre»: un nombre del libro (0 = este libro). «[1]!Nombre» seria un nombre de otro
                // libro, que CadLink no tiene: la celda conserva lo que guardo Excel.
                _i++;
                var nombre = Identificador();

                if (libro != "[0]")
                {
                    throw new FormulaInvalida("nombre de otro libro (" + libro + "!" + nombre + ")");
                }

                return new NNombre(nombre, null, delLibro: true);
            }

            var hoja = Identificador();
            Esperar('!');
            return EnHoja(libro + hoja);
        }

        if (char.IsLetter(c) || c is '_' or '$' or '\\')
        {
            var inicio = _i;
            var id = Identificador();

            if (Car == '(')
            {
                return Llamada(id);
            }

            if (Car == '!')
            {
                _i++;
                return EnHoja(id);
            }

            var mayus = id.ToUpperInvariant();

            if (mayus is "TRUE" or "FALSE")
            {
                return new NConstante(mayus == "TRUE");
            }

            if (CeldaDe(id) is { } celda)
            {
                return celda;
            }

            // «A:C»: columnas completas.
            _i = inicio;

            if (ColumnasCompletas(null) is { } columnas)
            {
                return columnas;
            }

            _i = inicio + id.Length;
            return new NNombre(id, null);
        }

        throw new FormulaInvalida($"no se entiende «{c}»");
    }

    private void Esperar(char c)
    {
        Espacios();

        if (Car != c)
        {
            throw new FormulaInvalida($"falta «{c}»");
        }

        _i++;
    }

    private string Identificador()
    {
        var inicio = _i;

        while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] is '_' or '.' or '$' or '\\' or '?'))
        {
            _i++;
        }

        if (_i == inicio)
        {
            throw new FormulaInvalida("falta un nombre");
        }

        return _s[inicio.._i];
    }

    private string Texto()
    {
        _i++;
        var sb = new StringBuilder();

        while (true)
        {
            if (_i >= _s.Length)
            {
                throw new FormulaInvalida("texto sin cerrar");
            }

            if (_s[_i] == '"')
            {
                if (Sig() == '"')
                {
                    sb.Append('"');
                    _i += 2;
                    continue;
                }

                _i++;
                return sb.ToString();
            }

            sb.Append(_s[_i++]);
        }
    }

    private string Comillas()
    {
        _i++;
        var sb = new StringBuilder();

        while (true)
        {
            if (_i >= _s.Length)
            {
                throw new FormulaInvalida("nombre de hoja sin cerrar");
            }

            if (_s[_i] == '\'')
            {
                if (Sig() == '\'')
                {
                    sb.Append('\'');
                    _i += 2;
                    continue;
                }

                _i++;
                return sb.ToString();
            }

            sb.Append(_s[_i++]);
        }
    }

    private static readonly string[] ErroresTexto = { "#DIV/0!", "#VALUE!", "#REF!", "#NAME?", "#NUM!", "#N/A", "#NULL!", "#GETTING_DATA", "#SPILL!", "#CALC!" };

    private ErrorExcel ErrorLiteral()
    {
        foreach (var e in ErroresTexto)
        {
            if (string.Compare(_s, _i, e, 0, e.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                _i += e.Length;
                return ErroresExcel.De(e) ?? new ErrorExcel(e);
            }
        }

        throw new FormulaInvalida("error que no se conoce");
    }

    private double Numero()
    {
        var inicio = _i;

        while (char.IsDigit(Car))
        {
            _i++;
        }

        if (Car == '.')
        {
            _i++;

            while (char.IsDigit(Car))
            {
                _i++;
            }
        }

        if (Car is 'e' or 'E' && (char.IsDigit(Sig()) || (Sig() is '+' or '-' && char.IsDigit(Sig(2)))))
        {
            _i += 2;

            while (char.IsDigit(Car))
            {
                _i++;
            }
        }

        return double.Parse(_s[inicio.._i], NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private Matriz MatrizConstante()
    {
        _i++;
        var filas = new List<List<object?>> { new() };

        while (true)
        {
            Espacios();
            var c = Car;
            object? v;

            if (c == '"')
            {
                v = Texto();
            }
            else if (c == '#')
            {
                v = ErrorLiteral();
            }
            else if (c is '-' or '+' || char.IsDigit(c) || c == '.')
            {
                var signo = 1.0;

                if (c is '-' or '+')
                {
                    signo = c == '-' ? -1 : 1;
                    _i++;
                }

                v = signo * Numero();
            }
            else
            {
                var id = Identificador().ToUpperInvariant();
                v = id switch
                {
                    "TRUE" => true,
                    "FALSE" => false,
                    _ => throw new FormulaInvalida("matriz con un dato que no es constante"),
                };
            }

            filas[^1].Add(v);
            Espacios();

            if (Car == ',')
            {
                _i++;
            }
            else if (Car == ';')
            {
                _i++;
                filas.Add(new List<object?>());
            }
            else if (Car == '}')
            {
                _i++;
                break;
            }
            else
            {
                throw new FormulaInvalida("matriz mal escrita");
            }
        }

        var n = filas.Max(f => f.Count);
        var m = new object?[filas.Count, n];

        for (var i = 0; i < filas.Count; i++)
        {
            for (var j = 0; j < n; j++)
            {
                m[i, j] = j < filas[i].Count ? filas[i][j] : ErroresExcel.NA;
            }
        }

        return new Matriz(m);
    }

    private Nodo Llamada(string nombre)
    {
        _i++; // (
        var n = nombre.ToUpperInvariant();

        foreach (var prefijo in new[] { "_XLFN._XLWS.", "_XLFN.", "_XLWS.", "_XLL." })
        {
            if (n.StartsWith(prefijo, StringComparison.Ordinal))
            {
                n = n[prefijo.Length..];
            }
        }

        var args = new List<Nodo>();
        Espacios();

        if (Car == ')')
        {
            _i++;
        }
        else
        {
            while (true)
            {
                Espacios();

                if (Car is ',' or ')')
                {
                    args.Add(NFalta.Uno);
                }
                else
                {
                    args.Add(Comparacion());
                }

                Espacios();

                if (Car == ',')
                {
                    _i++;
                    continue;
                }

                if (Car == ')')
                {
                    _i++;
                    break;
                }

                throw new FormulaInvalida($"falta «)» en {n}");
            }
        }

        var f = FuncionesExcel.Buscar(n);

        if (f is null)
        {
            _libro.AnotarNoSoportada(n);
        }

        return new NFuncion(n, f, args.ToArray());
    }

    /// <summary>Lo que va despues de «Hoja!»: una celda, un rango, columnas, renglones o un nombre local.</summary>
    private Nodo EnHoja(string nombreHoja)
    {
        var hoja = _libro.HojaDeFormula(nombreHoja);

        if (Car == '#')
        {
            return new NConstante(ErrorLiteral());
        }

        if (hoja is null)
        {
            // Una hoja que ya no existe: Excel la muestra como #REF!.
            _libro.AnotarNoSoportada("hoja «" + nombreHoja + "»");
            SaltarReferencia();
            return new NConstante(ErroresExcel.Ref);
        }

        if (char.IsDigit(Car) || (Car == '$' && char.IsDigit(Sig())))
        {
            return FilasCompletas(hoja) ?? throw new FormulaInvalida("renglones mal escritos");
        }

        var inicio = _i;
        var id = Identificador();

        if (CeldaDe(id, hoja) is { } celda)
        {
            return celda;
        }

        _i = inicio;

        if (ColumnasCompletas(hoja) is { } columnas)
        {
            return columnas;
        }

        _i = inicio + id.Length;
        return new NNombre(id, hoja);
    }

    private void SaltarReferencia()
    {
        while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] is '$' or ':' or '_' or '.'))
        {
            _i++;
        }
    }

    /// <summary>«A1», «$A$1», «AB12»: una celda; si no lo es, null.</summary>
    private static NReferencia? CeldaDe(string id, HojaCalculo? hoja = null)
    {
        var k = 0;
        var ac = false;
        var af = false;

        if (k < id.Length && id[k] == '$')
        {
            ac = true;
            k++;
        }

        var c0 = k;

        while (k < id.Length && k - c0 < 4 && char.IsAsciiLetter(id[k]))
        {
            k++;
        }

        var letras = k - c0;

        if (letras is < 1 or > 3)
        {
            return null;
        }

        if (k < id.Length && id[k] == '$')
        {
            af = true;
            k++;
        }

        var f0 = k;

        while (k < id.Length && char.IsAsciiDigit(id[k]))
        {
            k++;
        }

        if (k == f0 || k != id.Length || !int.TryParse(id[f0..k], NumberStyles.None, CultureInfo.InvariantCulture, out var fila))
        {
            return null;
        }

        var col = 0;

        for (var j = c0; j < c0 + letras; j++)
        {
            col = (col * 26) + (char.ToUpperInvariant(id[j]) - 'A' + 1);
        }

        if (fila is < 1 or > NReferencia.MaxFila || col > NReferencia.MaxColumna)
        {
            return null;
        }

        return new NReferencia(hoja, fila, col, fila, col, af, ac, af, ac);
    }

    private NReferencia? ColumnasCompletas(HojaCalculo? hoja)
    {
        var inicio = _i;

        if (Columna(out var c1, out var a1) && Car == ':')
        {
            _i++;

            if (Columna(out var c2, out var a2) && !char.IsLetterOrDigit(Car) && Car != '(')
            {
                return new NReferencia(hoja, 1, c1, NReferencia.MaxFila, c2, true, a1, true, a2);
            }
        }

        _i = inicio;
        return null;
    }

    private bool Columna(out int col, out bool abs)
    {
        col = 0;
        abs = false;

        if (Car == '$')
        {
            abs = true;
            _i++;
        }

        var n = 0;

        while (char.IsAsciiLetter(Car) && n < 4)
        {
            col = (col * 26) + (char.ToUpperInvariant(Car) - 'A' + 1);
            _i++;
            n++;
        }

        return n is >= 1 and <= 3 && !char.IsDigit(Car) && col <= NReferencia.MaxColumna;
    }

    private NReferencia? FilasCompletas(HojaCalculo? hoja)
    {
        var inicio = _i;

        if (Fila(out var f1, out var a1) && Car == ':')
        {
            _i++;

            if (Fila(out var f2, out var a2) && !char.IsLetterOrDigit(Car) && Car != '.')
            {
                return new NReferencia(hoja, f1, 1, f2, NReferencia.MaxColumna, a1, true, a2, true);
            }
        }

        _i = inicio;
        return null;
    }

    private bool Fila(out int fila, out bool abs)
    {
        fila = 0;
        abs = false;

        if (Car == '$')
        {
            abs = true;
            _i++;
        }

        var inicio = _i;

        while (char.IsAsciiDigit(Car))
        {
            _i++;
        }

        return _i > inicio && int.TryParse(_s[inicio.._i], NumberStyles.None, CultureInfo.InvariantCulture, out fila)
                           && fila is >= 1 and <= NReferencia.MaxFila;
    }

    private static readonly System.Text.RegularExpressions.Regex ColumnasOFilas = new(
        @"(?<![A-Za-z0-9_.$\\])\$?[A-Za-z]{1,3}:\$?[A-Za-z]{1,3}(?![A-Za-z0-9_(])|(?<![A-Za-z0-9_.$\\])\$?\d+:\$?\d+(?![\d.])",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// La forma de la formula sin la posicion de la celda (sus referencias relativas como
    /// desplazamientos, al estilo R1C1): dos celdas con la misma forma (una formula copiada
    /// hacia abajo) comparten el mismo arbol. Asi un libro con medio millon de formulas
    /// copiadas (la revision de muros) se lee una sola vez por forma. Null si la formula trae
    /// columnas o renglones completos (A:C, 4:8): esas no se comparten.
    /// </summary>
    public static string? Forma(string texto, int fila, int columna)
    {
        if (texto.Contains(':') && ColumnasOFilas.IsMatch(System.Text.RegularExpressions.Regex.Replace(texto, "\"[^\"]*\"", "\"\"")))
        {
            return null;
        }

        var sb = new StringBuilder(texto.Length + 16);
        var i = 0;

        while (i < texto.Length)
        {
            var c = texto[i];

            if (c == '"')
            {
                var j = i + 1;

                while (j < texto.Length)
                {
                    if (texto[j] == '"')
                    {
                        if (j + 1 < texto.Length && texto[j + 1] == '"')
                        {
                            j += 2;
                            continue;
                        }

                        break;
                    }

                    j++;
                }

                sb.Append(texto, i, Math.Min(j + 1, texto.Length) - i);
                i = j + 1;
                continue;
            }

            if (c == '\'')
            {
                var j = i + 1;

                while (j < texto.Length)
                {
                    if (texto[j] == '\'')
                    {
                        if (j + 1 < texto.Length && texto[j + 1] == '\'')
                        {
                            j += 2;
                            continue;
                        }

                        break;
                    }

                    j++;
                }

                sb.Append(texto, i, Math.Min(j + 1, texto.Length) - i);
                i = j + 1;
                continue;
            }

            var antes = i == 0 ? '\0' : texto[i - 1];

            if ((c == '$' || char.IsAsciiLetter(c)) && !(char.IsLetterOrDigit(antes) || antes is '_' or '.' or '$' or '\\'))
            {
                // ¿Una celda? $?LETRAS$?DIGITOS y despues algo que no sigue un nombre.
                var k = i;
                var ac = false;

                if (texto[k] == '$')
                {
                    ac = true;
                    k++;
                }

                var l0 = k;

                while (k < texto.Length && char.IsAsciiLetter(texto[k]) && k - l0 < 4)
                {
                    k++;
                }

                var letras = k - l0;
                var af = false;

                if (k < texto.Length && texto[k] == '$')
                {
                    af = true;
                    k++;
                }

                var d0 = k;

                while (k < texto.Length && char.IsAsciiDigit(texto[k]))
                {
                    k++;
                }

                var siguiente = k < texto.Length ? texto[k] : '\0';

                if (letras is >= 1 and <= 3 && k > d0 && !(char.IsLetterOrDigit(siguiente) || siguiente is '_' or '.' or '(' or '!' or '$')
                    && int.TryParse(texto.AsSpan(d0, k - d0), NumberStyles.None, CultureInfo.InvariantCulture, out var f))
                {
                    var col = 0;

                    for (var j = l0; j < l0 + letras; j++)
                    {
                        col = (col * 26) + (char.ToUpperInvariant(texto[j]) - 'A' + 1);
                    }

                    sb.Append('R').Append(af ? f.ToString(CultureInfo.InvariantCulture) : "[" + (f - fila).ToString(CultureInfo.InvariantCulture) + "]")
                      .Append('C').Append(ac ? col.ToString(CultureInfo.InvariantCulture) : "[" + (col - columna).ToString(CultureInfo.InvariantCulture) + "]");
                    i = k;
                    continue;
                }

                // Un nombre o una funcion: se copia entero.
                var n = i;

                while (n < texto.Length && (char.IsLetterOrDigit(texto[n]) || texto[n] is '_' or '.' or '$' or '\\'))
                {
                    n++;
                }

                sb.Append(texto, i, n - i);
                i = n;
                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }
}
