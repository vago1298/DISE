using System.Globalization;
using System.Text.RegularExpressions;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LOS OBJETOS QUE VE UNA MACRO
//
//  Todo objeto (los de Excel que arma ExcelVba: Range, Worksheet, Font...; Collection,
//  Scripting.Dictionary, VBScript.RegExp, Err) se maneja igual: se le pide un miembro por su
//  nombre con sus argumentos (Leer) o se le asigna (Escribir). El miembro "" es el que VBA
//  usa por omision: Range.Value, Collection.Item, Dictionary.Item.
// ============================================================================

/// <summary>Un objeto de una macro.</summary>
public interface IObjetoVba
{
    /// <summary>Lo que da TypeName: «Range», «Worksheet», «Collection», «Dictionary».</summary>
    string Tipo { get; }

    /// <summary>Tiene un miembro por omision que se lee sin argumentos (Range.Value): en una cuenta vale ese valor.</summary>
    bool TienePorOmision { get; }

    /// <summary>Lee una propiedad o corre un metodo. «miembro» vacio = el miembro por omision.</summary>
    object? Leer(string miembro, ArgsVba args);

    /// <summary>Asigna una propiedad («miembro» vacio = la de por omision).</summary>
    void Escribir(string miembro, ArgsVba args, object? valor);

    /// <summary>Si conoce ese miembro (para resolver los nombres sueltos en el modulo de una hoja).</summary>
    bool Tiene(string miembro);

    /// <summary>Para «Is»: dos objetos que son el mismo (la misma hoja aunque se pidiera dos veces).</summary>
    bool EsElMismo(IObjetoVba otro);
}

/// <summary>Un objeto que se recorre con For Each.</summary>
public interface IRecorribleVba
{
    IEnumerable<object?> Elementos();
}

/// <summary>
/// Los argumentos de una llamada: por posicion y por nombre («Destination:=...»). Si el argumento
/// era una variable, trae la variable (Refs), para que la API de ETABS pueda escribir en ella
/// sus resultados ByRef, como en VBA.
/// </summary>
public sealed class ArgsVba
{
    public static readonly ArgsVba Ninguno = new(Array.Empty<object?>(), Array.Empty<string?>(), null);

    private readonly object?[] _valores;
    private readonly string?[] _nombres;

    public ArgsVba(object?[] valores, string?[] nombres, Variable?[]? refs)
    {
        _valores = valores;
        _nombres = nombres;
        Refs = refs;
        Posicionales = 0;

        while (Posicionales < nombres.Length && nombres[Posicionales] is null)
        {
            Posicionales++;
        }
    }

    public static ArgsVba De(params object?[] valores) => new(valores, new string?[valores.Length], null);

    public int Count => _valores.Length;

    /// <summary>Cuantos van por posicion (antes del primero con nombre).</summary>
    public int Posicionales { get; }

    public Variable?[]? Refs { get; }

    public object? this[int i] => i < _valores.Length ? _valores[i] : Ausente.Valor;

    public string? NombreDe(int i) => i < _nombres.Length ? _nombres[i] : null;

    /// <summary>El argumento por su nombre o, si no lo trae con nombre, por su posicion; Ausente si no esta.</summary>
    public object? Arg(int posicion, string nombre)
    {
        for (var i = 0; i < _nombres.Length; i++)
        {
            if (_nombres[i] is { } n && string.Equals(n, nombre, StringComparison.OrdinalIgnoreCase))
            {
                return _valores[i];
            }
        }

        return posicion < Posicionales ? _valores[posicion] : Ausente.Valor;
    }

    public bool Hay(int posicion, string nombre) => Arg(posicion, nombre) is not Ausente;

    public IEnumerable<object?> Todos() => _valores;
}

/// <summary>Lo comun de los objetos: errores de VBA y los argumentos convertidos.</summary>
/// <summary>
/// Un objeto cuyas propiedades reciben el objeto mismo en una asignacion sin Set (como las de Excel por COM): la
/// serie de una grafica guarda el rango de «.Values = ws.Range("B2:B9")», no sus valores.
/// </summary>
public interface IRecibeObjetos
{
}

public abstract class ObjetoVba : IObjetoVba
{
    public abstract string Tipo { get; }

    public virtual bool TienePorOmision => false;

    public abstract object? Leer(string miembro, ArgsVba args);

    public virtual void Escribir(string miembro, ArgsVba args, object? valor)
    {
        // Una propiedad que es un objeto («ws.Cells(1, 2) = 5»): se asigna su miembro por omision.
        var o = Leer(miembro, args);

        if (o is IObjetoVba obj && !ReferenceEquals(obj, this))
        {
            obj.Escribir(string.Empty, ArgsVba.Ninguno, valor);
            return;
        }

        throw NoAdmite(miembro);
    }

    public virtual bool Tiene(string miembro) => false;

    public virtual bool EsElMismo(IObjetoVba otro) => ReferenceEquals(this, otro);

    protected static ErrorVba NoAdmite(string miembro) =>
        new(438, $"El objeto no admite esta propiedad o método ({miembro})");

    protected static string Texto(ArgsVba a, int i, string nombre, string siFalta = "")
    {
        var v = a.Arg(i, nombre);
        return v is Ausente ? siFalta : Vba.ACadena(v);
    }

    protected static double Doble(ArgsVba a, int i, string nombre, double siFalta = 0)
    {
        var v = a.Arg(i, nombre);
        return v is Ausente ? siFalta : Vba.ADouble(v);
    }

    protected static int Entero(ArgsVba a, int i, string nombre, int siFalta = 0)
    {
        var v = a.Arg(i, nombre);
        return v is Ausente ? siFalta : Vba.ALong(v);
    }

    protected static bool Booleano(ArgsVba a, int i, string nombre, bool siFalta = false)
    {
        var v = a.Arg(i, nombre);
        return v is Ausente ? siFalta : Vba.ABooleano(v);
    }

    public override string ToString() => Tipo;
}

// ---------------------------------------------------------------- Collection

public sealed class ColeccionVba : ObjetoVba, IRecorribleVba
{
    private readonly List<(string? Clave, object? Valor)> _elementos = new();

    public override string Tipo => "Collection";

    public int Count => _elementos.Count;

    public IEnumerable<object?> Elementos() => _elementos.Select(e => e.Valor).ToList();

    public override bool Tiene(string miembro) => miembro.ToLowerInvariant() is "add" or "count" or "item" or "remove";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "add":
            {
                var valor = args.Arg(0, "Item");
                var clave = args.Arg(1, "Key");
                string? k = clave is Ausente ? null : Vba.ACadena(clave);

                if (k is not null && Buscar(k) >= 0)
                {
                    throw new ErrorVba(457);
                }

                var antes = args.Arg(2, "Before");
                var despues = args.Arg(3, "After");

                if (antes is not Ausente)
                {
                    _elementos.Insert(Indice(antes), (k, valor));
                }
                else if (despues is not Ausente)
                {
                    _elementos.Insert(Indice(despues) + 1, (k, valor));
                }
                else
                {
                    _elementos.Add((k, valor));
                }

                return null;
            }

            case "count":
                return _elementos.Count;

            case "remove":
                _elementos.RemoveAt(Indice(args[0]));
                return null;

            case "":
            case "item":
                return _elementos[Indice(args[0])].Valor;

            default:
                throw NoAdmite(miembro);
        }
    }

    private int Buscar(string clave) => _elementos.FindIndex(e => e.Clave is not null && string.Equals(e.Clave, clave, StringComparison.OrdinalIgnoreCase));

    private int Indice(object? i)
    {
        i = Vba.Simple(i);

        if (i is string s)
        {
            var k = Buscar(s);
            return k >= 0 ? k : throw new ErrorVba(5);
        }

        var n = Vba.ALong(i);
        return n >= 1 && n <= _elementos.Count ? n - 1 : throw new ErrorVba(9);
    }
}

// ---------------------------------------------------------------- Scripting.Dictionary

public sealed class DiccionarioVba : ObjetoVba, IRecorribleVba
{
    private readonly Dictionary<object, (object? Clave, object? Valor)> _datos = new(new ComparadorDeClaves(false));
    private readonly List<object> _orden = new();
    private bool _sinMayusculas;

    public override string Tipo => "Dictionary";

    public IEnumerable<object?> Elementos() => _orden.Select(k => _datos[k].Clave).ToList();

    public override bool Tiene(string miembro) =>
        miembro.ToLowerInvariant() is "add" or "count" or "item" or "remove" or "removeall" or "exists" or "keys" or "items" or "comparemode" or "key";

    /// <summary>Una clave lista para el diccionario: los numeros valen por su valor (1 y 1# son la misma).</summary>
    private object Normal(object? clave)
    {
        clave = clave is IObjetoVba o && o.TienePorOmision ? Vba.Simple(clave) : clave;

        return clave switch
        {
            null => string.Empty,
            string s => _sinMayusculas ? s.ToUpperInvariant() : s,
            short or int or long or float or double or decimal or byte => Convert.ToDouble(clave, CultureInfo.InvariantCulture),
            bool b => b ? -1.0 : 0.0,
            ObjetoExterno x => x.Real,
            _ => clave,
        };
    }

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "add":
            {
                var k = Normal(args.Arg(0, "Key"));

                if (_datos.ContainsKey(k))
                {
                    throw new ErrorVba(457);
                }

                _datos[k] = (args.Arg(0, "Key"), args.Arg(1, "Item"));
                _orden.Add(k);
                return null;
            }

            case "exists":
                return _datos.ContainsKey(Normal(args[0]));

            case "count":
                return _datos.Count;

            case "":
            case "item":
            {
                var k = Normal(args[0]);

                if (_datos.TryGetValue(k, out var e))
                {
                    return e.Valor;
                }

                // Como Scripting.Dictionary: pedir una clave que no esta la agrega vacia.
                _datos[k] = (args[0], null);
                _orden.Add(k);
                return null;
            }

            case "keys":
                return ArregloVba.DeLista(_orden.Select(k => _datos[k].Clave).ToList());

            case "items":
                return ArregloVba.DeLista(_orden.Select(k => _datos[k].Valor).ToList());

            case "remove":
            {
                var k = Normal(args[0]);

                if (!_datos.Remove(k))
                {
                    throw new ErrorVba(32811, "El elemento no se puede quitar: no está en el diccionario");
                }

                _orden.Remove(k);
                return null;
            }

            case "removeall":
                _datos.Clear();
                _orden.Clear();
                return null;

            case "comparemode":
                return _sinMayusculas ? 1 : 0;

            default:
                throw NoAdmite(miembro);
        }
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "item":
            {
                var k = Normal(args[0]);

                if (!_datos.ContainsKey(k))
                {
                    _orden.Add(k);
                }

                _datos[k] = (args[0], valor);
                return;
            }

            case "comparemode":
                if (_datos.Count > 0)
                {
                    throw new ErrorVba(5);
                }

                _sinMayusculas = Vba.ALong(valor) == 1;
                return;

            case "key":
            {
                var viejo = Normal(args[0]);

                if (!_datos.TryGetValue(viejo, out var e))
                {
                    throw new ErrorVba(32811);
                }

                var nuevo = Normal(valor);
                _datos.Remove(viejo);
                _datos[nuevo] = (valor, e.Valor);
                _orden[_orden.IndexOf(viejo)] = nuevo;
                return;
            }
        }

        throw NoAdmite(miembro);
    }

    private sealed class ComparadorDeClaves : IEqualityComparer<object>
    {
        private readonly bool _sinMayusculas;

        public ComparadorDeClaves(bool sinMayusculas) => _sinMayusculas = sinMayusculas;

        public new bool Equals(object? x, object? y)
        {
            if (x is string a && y is string b)
            {
                return _sinMayusculas ? string.Equals(a, b, StringComparison.OrdinalIgnoreCase) : string.Equals(a, b, StringComparison.Ordinal);
            }

            if (x is double d1 && y is double d2)
            {
                return d1 == d2;
            }

            return ReferenceEquals(x, y) || (x is not null && x.Equals(y));
        }

        public int GetHashCode(object o) => o switch
        {
            string s => _sinMayusculas ? StringComparer.OrdinalIgnoreCase.GetHashCode(s) : s.GetHashCode(StringComparison.Ordinal),
            _ => o.GetHashCode(),
        };
    }
}

// ---------------------------------------------------------------- VBScript.RegExp

public sealed class ExpresionRegularVba : ObjetoVba
{
    private string _patron = string.Empty;
    private bool _global;
    private bool _sinMayusculas;
    private bool _multilinea;

    public override string Tipo => "IRegExp2";

    private Regex Rx()
    {
        var o = RegexOptions.CultureInvariant;

        if (_sinMayusculas)
        {
            o |= RegexOptions.IgnoreCase;
        }

        if (_multilinea)
        {
            o |= RegexOptions.Multiline;
        }

        try
        {
            return new Regex(_patron, o, TimeSpan.FromSeconds(5));
        }
        catch (ArgumentException)
        {
            throw new ErrorVba(5017, "Error de sintaxis en la expresión regular");
        }
    }

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "pattern":
                return _patron;
            case "global":
                return _global;
            case "ignorecase":
                return _sinMayusculas;
            case "multiline":
                return _multilinea;
            case "test":
                return Rx().IsMatch(Vba.ACadena(args[0]));
            case "replace":
            {
                var rx = Rx();
                var reemplazo = Vba.ACadena(args[1]);
                return _global ? rx.Replace(Vba.ACadena(args[0]), reemplazo) : rx.Replace(Vba.ACadena(args[0]), reemplazo, 1);
            }

            case "execute":
            {
                var ms = Rx().Matches(Vba.ACadena(args[0])).Cast<Match>().ToList();

                if (!_global && ms.Count > 1)
                {
                    ms = ms.Take(1).ToList();
                }

                return new ListaVba("IMatchCollection2", ms.Select(m => (object?)new CoincidenciaVba(m)).ToList());
            }

            default:
                throw NoAdmite(miembro);
        }
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "pattern":
                _patron = Vba.ACadena(valor);
                return;
            case "global":
                _global = Vba.ABooleano(valor);
                return;
            case "ignorecase":
                _sinMayusculas = Vba.ABooleano(valor);
                return;
            case "multiline":
                _multilinea = Vba.ABooleano(valor);
                return;
        }

        throw NoAdmite(miembro);
    }
}

/// <summary>Una coleccion de solo lectura (Matches, SubMatches): Count, Item(i) desde 0, For Each.</summary>
public sealed class ListaVba : ObjetoVba, IRecorribleVba
{
    private readonly string _tipo;
    private readonly List<object?> _elementos;

    public ListaVba(string tipo, List<object?> elementos)
    {
        _tipo = tipo;
        _elementos = elementos;
    }

    public override string Tipo => _tipo;

    public IEnumerable<object?> Elementos() => _elementos;

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return _elementos.Count;
            case "":
            case "item":
            {
                var i = Vba.ALong(args[0]);
                return i >= 0 && i < _elementos.Count ? _elementos[i] : throw new ErrorVba(5);
            }

            default:
                throw NoAdmite(miembro);
        }
    }
}

public sealed class CoincidenciaVba : ObjetoVba
{
    private readonly Match _m;

    public CoincidenciaVba(Match m) => _m = m;

    public override string Tipo => "IMatch2";

    public override bool TienePorOmision => true;

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "" or "value" => _m.Value,
        "firstindex" => _m.Index,
        "length" => _m.Length,
        // «m.SubMatches(0)» es el primer grupo (Item 0 de la coleccion), como en VBScript: PerfilIMCA5 de
        // Conexiones de Acero lo pide asi. Sin el indice, la coleccion.
        "submatches" => args.Count > 0 ? SubMatches().Leer("", args) : SubMatches(),
        _ => throw NoAdmite(miembro),
    };

    private ListaVba SubMatches() => new("ISubMatches", _m.Groups.Cast<Group>().Skip(1).Select(g => g.Success ? (object?)g.Value : null).ToList());
}

// ---------------------------------------------------------------- WScript.Shell

/// <summary>WScript.Shell: las macros solo le piden la carpeta del escritorio (SpecialFolders("Desktop")).</summary>
public sealed class ShellVba : ObjetoVba
{
    public override string Tipo => "IWshShell3";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "specialfolders":
            {
                var cual = Vba.ACadena(args[0]).ToLowerInvariant();
                var carpeta = cual switch
                {
                    "desktop" => Environment.SpecialFolder.DesktopDirectory,
                    "mydocuments" => Environment.SpecialFolder.MyDocuments,
                    "appdata" => Environment.SpecialFolder.ApplicationData,
                    "templates" => Environment.SpecialFolder.Templates,
                    _ => Environment.SpecialFolder.UserProfile,
                };
                return Environment.GetFolderPath(carpeta, Environment.SpecialFolderOption.DoNotVerify);
            }

            case "expandenvironmentstrings":
                return Environment.ExpandEnvironmentVariables(Vba.ACadena(args[0]));

            default:
                throw new NoSoportadoEnCadLink($"WScript.Shell.{miembro}");
        }
    }
}

// ---------------------------------------------------------------- Err

/// <summary>El objeto Err: el ultimo error (Number, Description, Source), Raise y Clear.</summary>
public sealed class ErrVba : ObjetoVba
{
    public int Numero { get; private set; }

    public string Descripcion { get; private set; } = string.Empty;

    public string Fuente { get; private set; } = string.Empty;

    public override string Tipo => "ErrObject";

    public override bool TienePorOmision => true;

    public void Poner(ErrorVba e)
    {
        Numero = e.Numero;
        Descripcion = e.Message;
        Fuente = e.Fuente;
    }

    public void Limpiar()
    {
        Numero = 0;
        Descripcion = string.Empty;
        Fuente = string.Empty;
    }

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "number":
                return Numero;
            case "description":
                return Descripcion;
            case "source":
                return Fuente;
            case "helpfile":
                return string.Empty;
            case "helpcontext":
            case "lastdllerror":
                return 0;
            case "clear":
                Limpiar();
                return null;
            case "raise":
            {
                var n = Vba.ALong(args.Arg(0, "Number"));
                var fuente = args.Arg(1, "Source");
                var desc = args.Arg(2, "Description");
                throw new ErrorVba(n, desc is Ausente ? null : Vba.ACadena(desc), fuente is Ausente ? null : Vba.ACadena(fuente));
            }

            default:
                throw NoAdmite(miembro);
        }
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "number":
                Numero = Vba.ALong(valor);

                if (Descripcion.Length == 0 && Numero != 0)
                {
                    Descripcion = ErrorVba.Descripcion(Numero);
                }

                return;
            case "description":
                Descripcion = Vba.ACadena(valor);
                return;
            case "source":
                Fuente = Vba.ACadena(valor);
                return;
        }

        throw NoAdmite(miembro);
    }
}

/// <summary>Un objeto que acepta cualquier propiedad y la recuerda (PageSetup, ActiveWindow): lo que hace no cambia el calculo.</summary>
public sealed class BolsaVba : ObjetoVba
{
    private readonly string _tipo;
    private readonly Dictionary<string, object?> _valores = new(StringComparer.OrdinalIgnoreCase);

    public BolsaVba(string tipo) => _tipo = tipo;

    public override string Tipo => _tipo;

    public override bool Tiene(string miembro) => true;

    public override object? Leer(string miembro, ArgsVba args) =>
        _valores.TryGetValue(miembro, out var v) ? v : null;

    public override void Escribir(string miembro, ArgsVba args, object? valor) => _valores[miembro] = valor;
}
