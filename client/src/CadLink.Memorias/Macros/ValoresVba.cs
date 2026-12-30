using System.Globalization;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LOS VALORES DE VBA
//
//  Un Variant de VBA es aqui un object de C#:
//    null            Empty (la variable sin valor)
//    Nada.Valor      Nothing (la referencia a objeto vacia)
//    Nulo.Valor      Null
//    Ausente.Valor   el argumento Optional que no se paso (IsMissing)
//    short/int/long/float/double/decimal/byte/bool/DateTime/string   Integer/Long/LongLong/
//                    Single/Double/Currency/Byte/Boolean/Date/String
//    ErrorExcel      un error de celda (#N/A, #DIV/0!) o CVErr
//    ArregloVba      un arreglo (con sus limites, como «Dim a(1 To 5, 0 To 2)»)
//    RegistroVba     una variable de un Type del usuario
//    IObjetoVba      un objeto: Range, Worksheet, Collection, Dictionary...
//    ObjetoExterno   un objeto de otro programa (la API de ETABS o SAP2000)
//
//  Las reglas son las de VBA (con la configuracion de Mexico, punto decimal): «/» siempre da
//  Double, «\» y Mod redondean antes (redondeo bancario, como CLng), «+» entre textos los
//  pega, Empty vale 0 o "" segun con que se compare, True vale -1, And/Or entre numeros son
//  de bits, CStr(True) es «Verdadero» (el Office de la empresa esta en español).
// ============================================================================

public sealed class Nada
{
    public static readonly Nada Valor = new();

    private Nada()
    {
    }

    public override string ToString() => "Nothing";
}

public sealed class Nulo
{
    public static readonly Nulo Valor = new();

    private Nulo()
    {
    }

    public override string ToString() => "Null";
}

public sealed class Ausente
{
    public static readonly Ausente Valor = new();

    private Ausente()
    {
    }

    public override string ToString() => "Missing";
}

/// <summary>Un error de VBA en tiempo de ejecucion (Err.Number, Err.Description): lo atienden On Error de las macros.</summary>
public sealed class ErrorVba : Exception
{
    public ErrorVba(int numero, string? descripcion = null, string? fuente = null)
        : base(string.IsNullOrEmpty(descripcion) ? Descripcion(numero) : descripcion)
    {
        Numero = numero;
        Fuente = fuente ?? "VBAProject";
    }

    public int Numero { get; }

    public string Fuente { get; }

    /// <summary>El renglon y procedimiento donde paso (para el mensaje final), lo pone el Interprete.</summary>
    public string? Donde { get; set; }

    /// <summary>Los textos de Office en español.</summary>
    public static string Descripcion(int n) => n switch
    {
        3 => "Return sin GoSub",
        5 => "Argumento o llamada a procedimiento no válida",
        6 => "Desbordamiento",
        7 => "Memoria insuficiente",
        9 => "Subíndice fuera del intervalo",
        10 => "Esta matriz está fija o temporalmente bloqueada",
        11 => "División por cero",
        13 => "No coinciden los tipos",
        20 => "Resume sin error",
        28 => "Espacio de pila insuficiente",
        35 => "No se ha definido Sub o Function",
        52 => "Nombre o número de archivo incorrecto",
        53 => "No se ha encontrado el archivo",
        55 => "El archivo ya está abierto",
        57 => "Error de E/S de dispositivo",
        62 => "La entrada pasó del final del archivo",
        70 => "Permiso denegado",
        75 => "Error de acceso a la ruta o el archivo",
        76 => "No se ha encontrado la ruta de acceso",
        91 => "Variable de objeto o bloque With no establecido",
        92 => "Bucle For no inicializado",
        93 => "Cadena de modelo no válida",
        94 => "Uso no válido de Null",
        424 => "Se requiere un objeto",
        429 => "El componente ActiveX no puede crear el objeto",
        438 => "El objeto no admite esta propiedad o método",
        440 => "Error de automatización",
        448 => "No se encontró el argumento con nombre",
        449 => "Argumento no opcional",
        450 => "Número de argumentos incorrecto o asignación de propiedad no válida",
        451 => "El procedimiento Property Let no está definido y el procedimiento Property Get no devolvió un objeto",
        457 => "Esta clave ya está asociada a un elemento de esta colección",
        1004 => "Error definido por la aplicación o el objeto",
        _ => "Error definido por la aplicación o el objeto",
    };
}

/// <summary>
/// Algo que CadLink todavia no sabe hacer sin Excel (una grafica, una forma, Word). NO lo atiende
/// On Error de la macro (si lo hiciera, «On Error Resume Next» se saltaria la grafica y la macro
/// terminaria «bien» sin hacerla): la macro se detiene y ese boton se corre con Excel.
/// </summary>
public sealed class NoSoportadoEnCadLink : Exception
{
    public NoSoportadoEnCadLink(string que) : base(que)
    {
    }
}

/// <summary>La instruccion End: termina la macro.</summary>
public sealed class FinDeMacro : Exception
{
    public FinDeMacro() : base("End")
    {
    }
}

/// <summary>
/// Un manejador de errores que vuelve una y otra vez al mismo error (On Error GoTo ... Resume que
/// regresa a la instruccion que falla). En Excel la macro se quedaria ahi para siempre; CadLink la
/// detiene y dice cual error se repetia.
/// </summary>
public sealed class ErrorQueSeRepite : Exception
{
    public ErrorQueSeRepite(ErrorVba e, string donde)
        : base($"El error {e.Numero} ({e.Message}) se repitió {Veces} veces en {donde}: el manejador de errores de la macro vuelve al mismo punto. Se detuvo para no quedarse ahí.") =>
        Error = e;

    public const int Veces = 50;

    public ErrorVba Error { get; }
}

/// <summary>El usuario detuvo la macro (con «Detener macro» o porque no quiso seguir esperando a ETABS).</summary>
public sealed class MacroDetenida : Exception
{
    /// <summary>Lo que dice cuando no hay mas que decir.</summary>
    public const string PorOmision = "La macro se detuvo.";

    public MacroDetenida() : base(PorOmision)
    {
    }

    /// <summary>Con el porque (EsperaDeOtroPrograma: CadLink dejo de esperar a ETABS).</summary>
    public MacroDetenida(string porque) : base(porque)
    {
    }
}

public enum TipoVba
{
    Variant,
    Integer,
    Long,
    LongLong,
    Single,
    Double,
    Currency,
    Date,
    String,
    Boolean,
    Byte,
    Object,
    Registro,
}

/// <summary>Una variable: su valor y su tipo declarado (al asignarle, el valor se convierte a ese tipo, como en VBA).</summary>
public sealed class Variable
{
    public object? Valor;
    public TipoVba Tipo;

    /// <summary>La clase declarada de un objeto («Range», «ETABSv1.cSapModel») o el Type de un registro.</summary>
    public string? Clase;

    public bool EsArreglo;

    /// <summary>«Dim a(1 To 5)»: no se puede ReDim.</summary>
    public bool Fijo;

    /// <summary>«As New Collection»: se crea al usarse.</summary>
    public bool ConNew;

    public Variable()
    {
    }

    public Variable(object? valor) => Valor = valor;

    public override string ToString() => $"{Tipo} {Valor}";
}

/// <summary>Un arreglo de VBA: N dimensiones con su limite inferior; el primer indice es el que corre mas rapido (como VBA).</summary>
public sealed class ArregloVba
{
    public ArregloVba(int[] inferior, int[] largo, TipoVba tipo, string? clase, Func<object?>? inicial)
    {
        Inferior = inferior;
        Largo = largo;
        Tipo = tipo;
        Clase = clase;
        // Sin dimensiones: el arreglo dinamico que todavia no tiene ReDim (UBound da error 9).
        var n = largo.Length == 0 ? 0L : 1L;

        foreach (var l in largo)
        {
            n *= Math.Max(l, 0);
        }

        if (n > 50_000_000)
        {
            throw new ErrorVba(7);
        }

        Datos = new object?[n];

        if (inicial is not null)
        {
            for (var i = 0; i < Datos.Length; i++)
            {
                Datos[i] = inicial();
            }
        }
    }

    public object?[] Datos;
    public int[] Inferior;
    public int[] Largo;
    public TipoVba Tipo;
    public string? Clase;

    public int Dimensiones => Largo.Length;

    public int Superior(int d) => Inferior[d] + Largo[d] - 1;

    public int Posicion(IReadOnlyList<int> indices)
    {
        if (indices.Count != Largo.Length)
        {
            throw new ErrorVba(9);
        }

        var pos = 0;
        var paso = 1;

        for (var d = 0; d < Largo.Length; d++)
        {
            var k = indices[d] - Inferior[d];

            if (k < 0 || k >= Largo[d])
            {
                throw new ErrorVba(9);
            }

            pos += k * paso;
            paso *= Largo[d];
        }

        return pos;
    }

    public object? this[params int[] indices]
    {
        get => Datos[Posicion(indices)];
        set => Datos[Posicion(indices)] = value;
    }

    /// <summary>Un arreglo de una dimension con estos elementos (Array(), Split, lo que devuelve ETABS).</summary>
    public static ArregloVba DeLista(IReadOnlyList<object?> elementos, int inferior = 0, TipoVba tipo = TipoVba.Variant)
    {
        var a = new ArregloVba(new[] { inferior }, new[] { elementos.Count }, tipo, null, null);

        for (var i = 0; i < elementos.Count; i++)
        {
            a.Datos[i] = elementos[i];
        }

        return a;
    }

    /// <summary>Una tabla (filas x columnas) con limites 1, como Range.Value.</summary>
    public static ArregloVba Tabla(int filas, int columnas)
    {
        return new ArregloVba(new[] { 1, 1 }, new[] { filas, columnas }, TipoVba.Variant, null, null);
    }

    /// <summary>Copia (en VBA, asignar un arreglo lo copia; los registros de adentro tambien).</summary>
    public ArregloVba Copia()
    {
        ContadoresDeMacro.Contar("arreglos copiados");
        ContadoresDeMacro.Contar("elementos de arreglo copiados", Datos.Length);
        var c = (ArregloVba)MemberwiseClone();
        c.Inferior = (int[])Inferior.Clone();
        c.Largo = (int[])Largo.Clone();
        c.Datos = new object?[Datos.Length];

        for (var i = 0; i < Datos.Length; i++)
        {
            c.Datos[i] = Vba.CopiaDeValor(Datos[i]);
        }

        return c;
    }
}

/// <summary>Una variable de un Type del usuario (sus campos por nombre).</summary>
public sealed class RegistroVba
{
    public RegistroVba(TipoDefinido tipo, Dictionary<string, int> indices, object?[] campos, TipoVba[] tipos, string?[] clases)
    {
        Tipo = tipo;
        Indices = indices;
        Valores = campos;
        TiposDeCampo = tipos;
        ClasesDeCampo = clases;
    }

    public TipoDefinido Tipo { get; }

    public Dictionary<string, int> Indices { get; }

    public object?[] Valores;

    public TipoVba[] TiposDeCampo { get; }

    public string?[] ClasesDeCampo { get; }

    public RegistroVba Copia()
    {
        var c = new RegistroVba(Tipo, Indices, new object?[Valores.Length], TiposDeCampo, ClasesDeCampo);

        for (var i = 0; i < Valores.Length; i++)
        {
            c.Valores[i] = Vba.CopiaDeValor(Valores[i]);
        }

        return c;
    }
}

// ---------------------------------------------------------------- conversiones y operaciones

public static class Vba
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>La copia que hace VBA al asignar: los arreglos y registros se copian; los objetos no.</summary>
    public static object? CopiaDeValor(object? v) => v switch
    {
        ArregloVba a => a.Copia(),
        RegistroVba r => r.Copia(),
        _ => v,
    };

    /// <summary>
    /// El valor «simple» de algo: un objeto con miembro por omision da ese miembro (una celda da
    /// su Value), como cuando VBA usa un Range en una cuenta.
    /// </summary>
    public static object? Simple(object? v)
    {
        for (var i = 0; i < 4 && v is IObjetoVba o && o.TienePorOmision; i++)
        {
            v = o.Leer(string.Empty, ArgsVba.Ninguno);
        }

        return v;
    }

    public static bool EsObjeto(object? v) => v is IObjetoVba or ObjetoExterno or Nada;

    public static bool EsNumero(object? v) => v is short or int or long or float or double or decimal or byte or bool;

    public static bool EsEntero(object? v) => v is short or int or long or byte or bool;

    public static string NombreDeTipo(object? v) => Simple0(v) switch
    {
        null => "Empty",
        Nulo => "Null",
        Nada => "Nothing",
        Ausente => "Error",
        short => "Integer",
        int => "Long",
        long => "LongLong",
        float => "Single",
        double => "Double",
        decimal => "Currency",
        byte => "Byte",
        bool => "Boolean",
        DateTime => "Date",
        string => "String",
        ErrorExcel => "Error",
        ArregloVba a => TipoDeArreglo(a) + "()",
        RegistroVba r => r.Tipo.Nombre,
        IObjetoVba o => o.Tipo,
        ObjetoExterno x => x.NombreDeTipo,
        _ => "Object",
    };

    private static object? Simple0(object? v) => v;

    private static string TipoDeArreglo(ArregloVba a) => a.Tipo switch
    {
        TipoVba.Variant => "Variant",
        TipoVba.Registro => a.Clase ?? "Object",
        TipoVba.Object => a.Clase ?? "Object",
        _ => a.Tipo.ToString(),
    };

    public static int TipoVar(object? v) => v switch
    {
        null => 0,
        Nulo => 1,
        short => 2,
        int => 3,
        float => 4,
        double => 5,
        decimal => 6,
        DateTime => 7,
        string => 8,
        IObjetoVba or ObjetoExterno or Nada => 9,
        ErrorExcel or Ausente => 10,
        bool => 11,
        byte => 17,
        long => 20,
        ArregloVba a => 8192 + (a.Tipo switch { TipoVba.Integer => 2, TipoVba.Long => 3, TipoVba.Single => 4, TipoVba.Double => 5, TipoVba.String => 8, TipoVba.Boolean => 11, _ => 12 }),
        _ => 9,
    };

    // ------------------------------------------------------------------ a numero

    public static double ADouble(object? v)
    {
        v = Simple(v);

        switch (v)
        {
            case null:
                return 0;
            case double d:
                return d;
            case int i:
                return i;
            case short s:
                return s;
            case long l:
                return l;
            case float f:
                return f;
            case decimal m:
                return (double)m;
            case byte b:
                return b;
            case bool b:
                return b ? -1 : 0;
            case DateTime t:
                return t.ToOADate();
            case string s:
                if (NumeroDeTexto(s) is { } n)
                {
                    return n;
                }

                throw new ErrorVba(13);
            case Nulo:
                throw new ErrorVba(94);
            default:
                throw new ErrorVba(13);
        }
    }

    /// <summary>Un texto como numero (como CDbl en Mexico: punto decimal, coma de miles, «1e3», «&H1F», «$», «%» no).</summary>
    public static double? NumeroDeTexto(string s)
    {
        var t = s.Trim();

        if (t.Length == 0)
        {
            return null;
        }

        if (t.StartsWith("&H", StringComparison.OrdinalIgnoreCase) && long.TryParse(t[2..], NumberStyles.HexNumber, Inv, out var h))
        {
            return h;
        }

        if (double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, Inv, out var d))
        {
            return d;
        }

        if (t.StartsWith('$') && double.TryParse(t[1..], NumberStyles.Float | NumberStyles.AllowThousands, Inv, out d))
        {
            return d;
        }

        if (t.Equals("Verdadero", StringComparison.OrdinalIgnoreCase) || t.Equals("True", StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        if (t.Equals("Falso", StringComparison.OrdinalIgnoreCase) || t.Equals("False", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        return null;
    }

    /// <summary>Redondeo de VBA (CLng, CInt, \, Mod): al par en los medios.</summary>
    public static long Redondear(double d)
    {
        if (double.IsNaN(d) || d > long.MaxValue || d < long.MinValue)
        {
            throw new ErrorVba(6);
        }

        return (long)Math.Round(d, MidpointRounding.ToEven);
    }

    public static int ALong(object? v)
    {
        v = Simple(v);

        switch (v)
        {
            case int i:
                return i;
            case short s:
                return s;
            case byte b:
                return b;
            case bool b:
                return b ? -1 : 0;
            case null:
                return 0;
        }

        var r = Redondear(ADouble(v));

        if (r is > int.MaxValue or < int.MinValue)
        {
            throw new ErrorVba(6);
        }

        return (int)r;
    }

    public static short AInteger(object? v)
    {
        var r = ALong(v);

        if (r is > short.MaxValue or < short.MinValue)
        {
            throw new ErrorVba(6);
        }

        return (short)r;
    }

    public static bool ABooleano(object? v)
    {
        v = Simple(v);

        return v switch
        {
            null => false,
            bool b => b,
            string s when s.Trim().Equals("True", StringComparison.OrdinalIgnoreCase) || s.Trim().Equals("Verdadero", StringComparison.OrdinalIgnoreCase) => true,
            string s when s.Trim().Equals("False", StringComparison.OrdinalIgnoreCase) || s.Trim().Equals("Falso", StringComparison.OrdinalIgnoreCase) => false,
            Nulo => throw new ErrorVba(94),
            _ => ADouble(v) != 0,
        };
    }

    public static DateTime AFecha(object? v)
    {
        v = Simple(v);

        switch (v)
        {
            case DateTime t:
                return t;
            case string s:
                if (DateTime.TryParse(s, CultureInfo.GetCultureInfo("es-MX"), DateTimeStyles.AllowWhiteSpaces, out var f)
                    || DateTime.TryParse(s, Inv, DateTimeStyles.AllowWhiteSpaces, out f))
                {
                    return f;
                }

                if (NumeroDeTexto(s) is { } n)
                {
                    return DateTime.FromOADate(n);
                }

                throw new ErrorVba(13);
            default:
                return DateTime.FromOADate(ADouble(v));
        }
    }

    // ------------------------------------------------------------------ a texto

    public static string ACadena(object? v)
    {
        v = Simple(v);

        return v switch
        {
            null => string.Empty,
            string s => s,
            bool b => b ? "Verdadero" : "Falso",
            double d => Numero(d),
            float f => Numero(double.Parse(f.ToString("R", Inv), Inv), 7),
            int i => i.ToString(Inv),
            short s => s.ToString(Inv),
            long l => l.ToString(Inv),
            byte b => b.ToString(Inv),
            decimal m => m.ToString("0.####", Inv),
            DateTime t => Fecha(t),
            ErrorExcel e => "Error " + NumeroDeError(e).ToString(Inv),
            Nulo => throw new ErrorVba(94),
            Nada => throw new ErrorVba(91),
            ArregloVba => throw new ErrorVba(13),
            IObjetoVba or ObjetoExterno => throw new ErrorVba(13),
            _ => v.ToString() ?? string.Empty,
        };
    }

    /// <summary>Un numero como lo escribe VBA: hasta 15 cifras, «1E-07» para los muy chicos.</summary>
    public static string Numero(double d, int cifras = 15)
    {
        if (d == 0)
        {
            return "0";
        }

        if (double.IsNaN(d) || double.IsInfinity(d))
        {
            throw new ErrorVba(6);
        }

        var s = d.ToString("G" + cifras.ToString(Inv), Inv);

        // .NET escribe «1E-07» y «1E+20» como VBA; solo falta quitar el «0» de «0.5»? no: VBA escribe «0.5».
        if (s.Contains("E", StringComparison.Ordinal))
        {
            var partes = s.Split('E');
            var exp = int.Parse(partes[1], Inv);
            s = partes[0] + "E" + (exp < 0 ? "-" : "+") + Math.Abs(exp).ToString("00", Inv);
        }

        return s;
    }

    public static string Fecha(DateTime t)
    {
        if (t.TimeOfDay == TimeSpan.Zero)
        {
            return t.ToString("dd/MM/yyyy", Inv);
        }

        var hora = t.ToString("hh:mm:ss", Inv) + (t.Hour < 12 ? " a. m." : " p. m.");
        return t.Date == new DateTime(1899, 12, 30) ? hora : t.ToString("dd/MM/yyyy", Inv) + " " + hora;
    }

    public static int NumeroDeError(ErrorExcel e) => e.Texto switch
    {
        "#NULL!" => 2000,
        "#DIV/0!" => 2007,
        "#VALUE!" => 2015,
        "#REF!" => 2023,
        "#NAME?" => 2029,
        "#NUM!" => 2036,
        "#N/A" => 2042,
        _ => 2015,
    };

    public static ErrorExcel ErrorDeNumero(int n) => n switch
    {
        2000 => new ErrorExcel("#NULL!"),
        2007 => new ErrorExcel("#DIV/0!"),
        2015 => new ErrorExcel("#VALUE!"),
        2023 => new ErrorExcel("#REF!"),
        2029 => new ErrorExcel("#NAME?"),
        2036 => new ErrorExcel("#NUM!"),
        2042 => new ErrorExcel("#N/A"),
        _ => new ErrorExcel("#VALUE!"),
    };

    // ------------------------------------------------------------------ a un tipo declarado

    /// <summary>El valor que toma una variable de ese tipo al asignarle v (Dim n As Long: n = 2.5 da 2).</summary>
    public static object? Convertir(object? v, TipoVba tipo)
    {
        switch (tipo)
        {
            case TipoVba.Variant:
                return v is Ausente ? v : CopiaDeValor(v);
            case TipoVba.Integer:
                return AInteger(v);
            case TipoVba.Long:
                return ALong(v);
            case TipoVba.LongLong:
                return Simple(v) is long l ? l : Redondear(ADouble(v));
            case TipoVba.Single:
                return (float)ADouble(v);
            case TipoVba.Double:
                return ADouble(v);
            case TipoVba.Currency:
                return Math.Round((decimal)ADouble(v), 4, MidpointRounding.ToEven);
            case TipoVba.Date:
                return AFecha(v);
            case TipoVba.String:
                return Simple(v) is Nulo ? throw new ErrorVba(94) : ACadena(v);
            case TipoVba.Boolean:
                return ABooleano(v);
            case TipoVba.Byte:
            {
                var b = ALong(v);
                return b is < 0 or > 255 ? throw new ErrorVba(6) : (byte)b;
            }

            case TipoVba.Object:
                return v;
            case TipoVba.Registro:
                return CopiaDeValor(v);
            default:
                return v;
        }
    }

    /// <summary>El valor de una variable recien declarada.</summary>
    public static object? Inicial(TipoVba tipo) => tipo switch
    {
        TipoVba.Integer => (short)0,
        TipoVba.Long => 0,
        TipoVba.LongLong => 0L,
        TipoVba.Single => 0f,
        TipoVba.Double => 0.0,
        TipoVba.Currency => 0m,
        TipoVba.Date => new DateTime(1899, 12, 30),
        TipoVba.String => string.Empty,
        TipoVba.Boolean => false,
        TipoVba.Byte => (byte)0,
        TipoVba.Object => Nada.Valor,
        _ => null,
    };

    /// <summary>El tipo de VBA de un nombre de tipo («Long», «String», «Range» = Object).</summary>
    public static TipoVba TipoDeNombre(string? nombre, Func<string, bool>? esRegistro = null)
    {
        if (nombre is null)
        {
            return TipoVba.Variant;
        }

        switch (nombre.ToLowerInvariant())
        {
            case "variant":
                return TipoVba.Variant;
            case "integer":
                return TipoVba.Integer;
            case "long":
            case "longptr":
                return TipoVba.Long;
            case "longlong":
                return TipoVba.LongLong;
            case "single":
                return TipoVba.Single;
            case "double":
                return TipoVba.Double;
            case "currency":
            case "decimal":
                return TipoVba.Currency;
            case "date":
                return TipoVba.Date;
            case "string":
                return TipoVba.String;
            case "boolean":
                return TipoVba.Boolean;
            case "byte":
                return TipoVba.Byte;
        }

        return esRegistro?.Invoke(nombre) == true ? TipoVba.Registro : TipoVba.Object;
    }

    // ------------------------------------------------------------------ operaciones

    public static object? Operar(Operador op, object? a, object? b, bool compararTexto)
    {
        // Lo que mas hacen las macros (cuentas y comparaciones entre numeros, o entre textos) va directo: da lo mismo que el camino
        // de abajo, sin sus veinte preguntas por el tipo (un ciclo de PierSortKey o de la envolvente de las trabes las hace millones
        // de veces).
        if (a is double or int && b is double or int && Rapido(op, a, b) is { } r)
        {
            return r;
        }

        if (a is string ta && b is string tb)
        {
            switch (op)
            {
                case Operador.Concatenar:
                case Operador.Mas:
                    return ta + tb;
                case Operador.Igual:
                    return CompararTextos(ta, tb, compararTexto) == 0;
                case Operador.Distinto:
                    return CompararTextos(ta, tb, compararTexto) != 0;
                case Operador.Menor:
                    return CompararTextos(ta, tb, compararTexto) < 0;
                case Operador.Mayor:
                    return CompararTextos(ta, tb, compararTexto) > 0;
                case Operador.MenorIgual:
                    return CompararTextos(ta, tb, compararTexto) <= 0;
                case Operador.MayorIgual:
                    return CompararTextos(ta, tb, compararTexto) >= 0;
            }
        }

        switch (op)
        {
            case Operador.Concatenar:
            {
                a = Simple(a);
                b = Simple(b);

                if (a is Nulo && b is Nulo)
                {
                    return Nulo.Valor;
                }

                return (a is Nulo ? string.Empty : ACadena(a)) + (b is Nulo ? string.Empty : ACadena(b));
            }

            case Operador.Igual:
            case Operador.Distinto:
            case Operador.Menor:
            case Operador.Mayor:
            case Operador.MenorIgual:
            case Operador.MayorIgual:
            {
                var c = Comparar(a, b, compararTexto);

                if (c is null)
                {
                    return Nulo.Valor;
                }

                return op switch
                {
                    Operador.Igual => c == 0,
                    Operador.Distinto => c != 0,
                    Operador.Menor => c < 0,
                    Operador.Mayor => c > 0,
                    Operador.MenorIgual => c <= 0,
                    _ => c >= 0,
                };
            }

            case Operador.Is:
                return MismoObjeto(a, b);

            case Operador.Like:
            {
                a = Simple(a);
                b = Simple(b);

                if (a is Nulo || b is Nulo)
                {
                    return Nulo.Valor;
                }

                return Parecido(ACadena(a), ACadena(b), compararTexto);
            }

            case Operador.And:
            case Operador.Or:
            case Operador.Xor:
            case Operador.Eqv:
            case Operador.Imp:
                return Logica(op, Simple(a), Simple(b));
        }

        return Aritmetica(op, Simple(a), Simple(b));
    }

    private static bool MismoObjeto(object? a, object? b)
    {
        if (a is null)
        {
            a = Nada.Valor;
        }

        if (b is null)
        {
            b = Nada.Valor;
        }

        if (a is ObjetoExterno xa && b is ObjetoExterno xb)
        {
            return ReferenceEquals(xa.Real, xb.Real);
        }

        if (a is IObjetoVba oa && b is IObjetoVba ob)
        {
            return oa.EsElMismo(ob);
        }

        return ReferenceEquals(a, b);
    }

    private static object? Logica(Operador op, object? a, object? b)
    {
        if (a is Nulo || b is Nulo)
        {
            // Null And False = False; Null Or True = True; si no, Null.
            if (op == Operador.And && (a is bool { } x && !x || b is bool { } y && !y))
            {
                return false;
            }

            if (op == Operador.Or && (a is bool { } x2 && x2 || b is bool { } y2 && y2))
            {
                return true;
            }

            return Nulo.Valor;
        }

        if ((a is bool || a is null) && (b is bool || b is null) && !(a is null && b is null))
        {
            var p = a is true;
            var q = b is true;

            return op switch
            {
                Operador.And => p && q,
                Operador.Or => p || q,
                Operador.Xor => p ^ q,
                Operador.Eqv => p == q,
                _ => !p || q,
            };
        }

        var m = (long)ALong(a);
        var n = (long)ALong(b);
        var r = op switch
        {
            Operador.And => m & n,
            Operador.Or => m | n,
            Operador.Xor => m ^ n,
            Operador.Eqv => ~(m ^ n),
            _ => ~m | n,
        };

        return (int)r;
    }

    public static object? No(object? a)
    {
        a = Simple(a);

        return a switch
        {
            Nulo => Nulo.Valor,
            bool b => !b,
            null => -1,
            _ => ~ALong(a),
        };
    }

    public static object? Negar(object? a)
    {
        a = Simple(a);

        return a switch
        {
            null => 0,
            Nulo => Nulo.Valor,
            int i when i != int.MinValue => -i,
            short s => (int)-s,
            long l => -l,
            double d => -d,
            float f => -f,
            decimal m => -m,
            byte b => -(int)b,
            bool b => b ? 1 : 0,
            DateTime t => DateTime.FromOADate(-t.ToOADate()),
            _ => -ADouble(a),
        };
    }

    private static object? Aritmetica(Operador op, object? a, object? b)
    {
        if (a is Nulo || b is Nulo)
        {
            return Nulo.Valor;
        }

        // «+» entre dos textos los pega (y texto + Empty da el texto).
        if (op == Operador.Mas && (a is string || a is null) && (b is string || b is null) && (a is string || b is string))
        {
            return (a as string ?? string.Empty) + (b as string ?? string.Empty);
        }

        if (a is ErrorExcel || b is ErrorExcel || a is ArregloVba || b is ArregloVba || EsObjeto(a) || EsObjeto(b))
        {
            throw new ErrorVba(13);
        }

        // Fechas: fecha ± numero es fecha; fecha - fecha es numero.
        if (a is DateTime || b is DateTime)
        {
            var x = ADouble(a);
            var y = ADouble(b);

            return op switch
            {
                Operador.Mas => DateTime.FromOADate(x + y),
                Operador.Menos when a is DateTime && b is DateTime => x - y,
                Operador.Menos => DateTime.FromOADate(x - y),
                _ => AritmeticaDoble(op, x, y),
            };
        }

        if (op is Operador.EntreEntero or Operador.Mod)
        {
            var m = Redondear(ADouble(a));
            var n = Redondear(ADouble(b));

            if (n == 0)
            {
                throw new ErrorVba(11);
            }

            var r = op == Operador.EntreEntero ? m / n : m % n;
            return r is >= int.MinValue and <= int.MaxValue ? (int)r : r;
        }

        if (op is Operador.Mas or Operador.Menos or Operador.Por && EsEntero(Numerico(a)) && EsEntero(Numerico(b)))
        {
            var m = (long)ADouble(a);
            var n = (long)ADouble(b);

            try
            {
                var r = op switch
                {
                    Operador.Mas => checked(m + n),
                    Operador.Menos => checked(m - n),
                    _ => checked(m * n),
                };

                return r is >= int.MinValue and <= int.MaxValue ? (int)r : (double)r;
            }
            catch (OverflowException)
            {
                // VBA daria «Desbordamiento»; aqui se sigue en Double, que es lo que el codigo quiere.
            }
        }

        if (a is decimal || b is decimal)
        {
            if (op is Operador.Mas or Operador.Menos or Operador.Por)
            {
                var m = (decimal)ADouble(a);
                var n = (decimal)ADouble(b);
                return op switch
                {
                    Operador.Mas => m + n,
                    Operador.Menos => m - n,
                    _ => m * n,
                };
            }
        }

        return AritmeticaDoble(op, ADouble(a), ADouble(b));
    }

    /// <summary>
    /// Dos numeros (Double o Long) con + − × / ^ o una comparacion, como Aritmetica y Comparar: dos Long suman, restan y
    /// multiplican en Long (Double si no cabe); lo demas en Double. Null si es otra cosa (\, Mod, And…): va por el camino largo.
    /// </summary>
    private static object? Rapido(Operador op, object a, object b)
    {
        switch (op)
        {
            case Operador.Mas or Operador.Menos or Operador.Por when a is int m && b is int n:
            {
                long r = op switch
                {
                    Operador.Mas => (long)m + n,
                    Operador.Menos => (long)m - n,
                    _ => (long)m * n,
                };

                return r is >= int.MinValue and <= int.MaxValue ? (int)r : (double)r;
            }

            case Operador.Mas or Operador.Menos or Operador.Por or Operador.Entre or Operador.Potencia:
                return AritmeticaDoble(op, a is int da ? da : (double)a, b is int db ? db : (double)b);
            case Operador.Igual or Operador.Distinto or Operador.Menor or Operador.Mayor or Operador.MenorIgual or Operador.MayorIgual:
            {
                var c = (a is int ca ? ca : (double)a).CompareTo(b is int cb ? cb : (double)b);
                return op switch
                {
                    Operador.Igual => c == 0,
                    Operador.Distinto => c != 0,
                    Operador.Menor => c < 0,
                    Operador.Mayor => c > 0,
                    Operador.MenorIgual => c <= 0,
                    _ => c >= 0,
                };
            }

            default:
                return null;
        }
    }

    /// <summary>Un texto con numero en una cuenta vale como Double («"5" + 1» es 6).</summary>
    private static object? Numerico(object? v) => v is string ? 0.5 : v ?? 0;

    private static object AritmeticaDoble(Operador op, double x, double y)
    {
        switch (op)
        {
            case Operador.Mas:
                return x + y;
            case Operador.Menos:
                return x - y;
            case Operador.Por:
                return x * y;
            case Operador.Entre:
                if (y == 0)
                {
                    throw new ErrorVba(x == 0 ? 6 : 11);
                }

                return x / y;
            case Operador.Potencia:
            {
                var r = Math.Pow(x, y);

                if (double.IsNaN(r) || double.IsInfinity(r))
                {
                    throw new ErrorVba(5);
                }

                return r;
            }

            default:
                throw new ErrorVba(13);
        }
    }

    /// <summary>
    /// Compara como VBA: numeros con numeros, textos con textos (binario, o sin mayusculas con
    /// Option Compare Text), Empty vale 0 o "". Un numero y un texto: si el texto es numero se
    /// comparan como numeros; si no, el numero va antes. Null: no hay resultado.
    /// </summary>
    public static int? Comparar(object? a, object? b, bool compararTexto)
    {
        a = Simple(a);
        b = Simple(b);

        if (a is Nulo || b is Nulo)
        {
            return null;
        }

        if (a is ErrorExcel || b is ErrorExcel)
        {
            if (a is ErrorExcel ea && b is ErrorExcel eb)
            {
                return string.CompareOrdinal(ea.Texto, eb.Texto);
            }

            throw new ErrorVba(13);
        }

        if (a is null && b is null)
        {
            return 0;
        }

        if (a is string sa && (b is string || b is null))
        {
            return CompararTextos(sa, b as string ?? string.Empty, compararTexto);
        }

        if (b is string sb && a is null)
        {
            return CompararTextos(string.Empty, sb, compararTexto);
        }

        if (a is string s1)
        {
            if (NumeroDeTexto(s1) is { } n1)
            {
                return n1.CompareTo(ADouble(b));
            }

            return 1;
        }

        if (b is string s2)
        {
            if (NumeroDeTexto(s2) is { } n2)
            {
                return ADouble(a).CompareTo(n2);
            }

            return -1;
        }

        if (EsObjeto(a) || EsObjeto(b) || a is ArregloVba || b is ArregloVba)
        {
            throw new ErrorVba(13);
        }

        return ADouble(a).CompareTo(ADouble(b));
    }

    public static int CompararTextos(string a, string b, bool sinMayusculas)
    {
        var c = sinMayusculas
            ? string.Compare(a, b, CultureInfo.GetCultureInfo("es-MX"), CompareOptions.IgnoreCase)
            : string.CompareOrdinal(a, b);
        return Math.Sign(c);
    }

    public static bool Iguales(object? a, object? b, bool compararTexto) => Comparar(a, b, compararTexto) == 0;

    /// <summary>El operador Like: * ? # [abc] [!abc] [a-z].</summary>
    public static bool Parecido(string texto, string patron, bool sinMayusculas)
    {
        var sb = new StringBuilder("^");

        for (var i = 0; i < patron.Length; i++)
        {
            var c = patron[i];

            switch (c)
            {
                case '*':
                    sb.Append(".*");
                    break;
                case '?':
                    sb.Append('.');
                    break;
                case '#':
                    sb.Append("[0-9]");
                    break;
                case '[':
                {
                    var fin = patron.IndexOf(']', i + 1);

                    if (fin < 0)
                    {
                        throw new ErrorVba(93);
                    }

                    var dentro = patron[(i + 1)..fin];
                    sb.Append('[');

                    if (dentro.StartsWith('!'))
                    {
                        sb.Append('^');
                        dentro = dentro[1..];
                    }

                    sb.Append(dentro.Replace("\\", "\\\\").Replace("^", "\\^").Replace("[", "\\["));
                    sb.Append(']');
                    i = fin;
                    break;
                }

                default:
                    sb.Append(System.Text.RegularExpressions.Regex.Escape(c.ToString()));
                    break;
            }
        }

        sb.Append('$');
        var opciones = System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant;

        if (sinMayusculas)
        {
            opciones |= System.Text.RegularExpressions.RegexOptions.IgnoreCase;
        }

        return System.Text.RegularExpressions.Regex.IsMatch(texto, sb.ToString(), opciones);
    }
}
