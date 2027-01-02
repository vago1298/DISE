namespace CadLink.Memorias.Macros;

// ============================================================================
//  EL ARBOL DE UNA MACRO
//
//  Lo que sale de leer un modulo de VBA (Analizador): sus variables, constantes, tipos y
//  procedimientos, y en cada procedimiento sus instrucciones y expresiones. El Interprete
//  recorre este arbol para correr la macro dentro de CadLink, sin Excel.
//
//  Es el VBA que usan los libros de la empresa (199 modulos, unas 23,700 lineas): Sub y
//  Function, Dim/ReDim/Const, Type, If/Select/For/For Each/Do/While/With, GoTo y etiquetas,
//  On Error (GoTo, Resume Next), Resume, Exit, Erase y los archivos de texto (Open/Print/Close).
//  No hay clases, ni Property, ni Declare: si un libro nuevo los trae, el Analizador lo dice
//  y ese boton se sigue corriendo con Excel.
// ============================================================================

/// <summary>Una expresion: un valor, un nombre, una llamada, una operacion.</summary>
public abstract class Expr
{
    public int Renglon;
}

/// <summary>Un valor escrito en el codigo: numero, texto, fecha, True/False, Nothing, Empty, Null.</summary>
public sealed class ELiteral : Expr
{
    public object? Valor;
}

/// <summary>Un nombre suelto: variable, constante, procedimiento, hoja, o algo de Excel/VBA (Range, Len).</summary>
public sealed class ENombre : Expr
{
    public string Nombre = string.Empty;

    /// <summary>A que se refiere el nombre (lo resuelve el Interprete la primera vez; no cambia).</summary>
    internal object? Enlace;
}

/// <summary>«Objeto.Nombre». Objeto null: «.Nombre» dentro de un With.</summary>
public sealed class EMiembro : Expr
{
    public Expr? Objeto;
    public string Nombre = string.Empty;
}

/// <summary>«Algo(argumentos)»: llamada a funcion, elemento de un arreglo o miembro por omision.</summary>
public sealed class EIndice : Expr
{
    public Expr Objeto = null!;
    public List<ArgDeLlamada> Args = new();
}

/// <summary>«-x», «Not x».</summary>
public sealed class EUnaria : Expr
{
    public Operador Op;
    public Expr A = null!;
}

/// <summary>«a + b», «a And b», «a Is b», «a Like b»...</summary>
public sealed class EBinaria : Expr
{
    public Operador Op;
    public Expr A = null!;
    public Expr B = null!;
}

/// <summary>«New Collection», «New ETABSv1.Helper».</summary>
public sealed class ENuevo : Expr
{
    public string Clase = string.Empty;
}

/// <summary>«TypeOf x Is Range».</summary>
public sealed class ETipoDe : Expr
{
    public Expr A = null!;
    public string Tipo = string.Empty;
}

/// <summary>«(x)»: se recuerda porque, como argumento, el parentesis obliga a pasar el valor (no la variable).</summary>
public sealed class EParentesis : Expr
{
    public Expr A = null!;
}

/// <summary>Un argumento: su expresion (null si se omitio: «f(1, , 3)») y su nombre si va «Nombre:=valor».</summary>
public sealed record ArgDeLlamada(Expr? Valor, string? Nombre);

public enum Operador
{
    Mas,
    Menos,
    Por,
    Entre,
    EntreEntero,
    Mod,
    Potencia,
    Concatenar,
    Igual,
    Distinto,
    Menor,
    Mayor,
    MenorIgual,
    MayorIgual,
    Like,
    Is,
    And,
    Or,
    Xor,
    Eqv,
    Imp,
    Not,
    Negativo,
}

// ---------------------------------------------------------------- instrucciones

public abstract class Instr
{
    public int Renglon;
}

/// <summary>Una variable declarada (Dim, Private, Public, Static, campo de un Type).</summary>
public sealed class Declaracion
{
    public string Nombre = string.Empty;

    /// <summary>El tipo como esta escrito (Long, String, Range, ETABSv1.cSapModel, Scripting.Dictionary...). Null = Variant.</summary>
    public string? Tipo;

    public bool EsArreglo;

    /// <summary>Las dimensiones de un arreglo fijo («Dim a(1 To 3, 5)»); vacio en «Dim a()».</summary>
    public List<Dimension> Dimensiones = new();

    /// <summary>«As New Collection»: el objeto se crea al usarlo por primera vez.</summary>
    public bool ConNew;

    public bool Publica;

    public int Renglon;
}

public sealed record Dimension(Expr? Desde, Expr Hasta);

public sealed class SDeclarar : Instr
{
    public List<Declaracion> Variables = new();
}

public sealed class SConstante : Instr
{
    public List<(string Nombre, string? Tipo, Expr Valor)> Constantes = new();
}

public sealed class SRedim : Instr
{
    public bool ConservarDatos;
    public List<(Expr Destino, List<Dimension> Dimensiones, string? Tipo)> Arreglos = new();
}

/// <summary>«x = valor» o «Set x = objeto».</summary>
public sealed class SAsignar : Instr
{
    public Expr Destino = null!;
    public Expr Valor = null!;
    public bool EsSet;
}

/// <summary>Una llamada como instruccion: «MsgBox "x", vbInformation», «Call Foo(1)», «ws.Range("A1").ClearContents».</summary>
public sealed class SLlamar : Instr
{
    public Expr Objetivo = null!;
    public List<ArgDeLlamada> Args = new();
}

public sealed class SSi : Instr
{
    public List<(Expr Condicion, List<Instr> Cuerpo)> Ramas = new();
    public List<Instr>? Sino;
}

public enum TipoClausula
{
    Igual,
    Intervalo,
    Comparacion,
}

/// <summary>Una clausula de Case: «5», «1 To 9», «Is >= 3».</summary>
public sealed record Clausula(TipoClausula Tipo, Expr A, Expr? B, Operador Op);

public sealed class SSeleccionar : Instr
{
    public Expr Valor = null!;
    public List<(List<Clausula> Clausulas, List<Instr> Cuerpo)> Casos = new();
    public List<Instr>? Sino;
}

public sealed class SPara : Instr
{
    public Expr Variable = null!;
    public Expr Desde = null!;
    public Expr Hasta = null!;
    public Expr? Paso;
    public List<Instr> Cuerpo = new();
}

public sealed class SParaCada : Instr
{
    public Expr Variable = null!;
    public Expr Coleccion = null!;
    public List<Instr> Cuerpo = new();
}

/// <summary>Do [While|Until c] ... Loop [While|Until c]; y While ... Wend.</summary>
public sealed class SHacer : Instr
{
    public Expr? CondicionAntes;
    public bool AntesEsHasta;
    public Expr? CondicionDespues;
    public bool DespuesEsHasta;
    public List<Instr> Cuerpo = new();
}

public sealed class SCon : Instr
{
    public Expr Objeto = null!;
    public List<Instr> Cuerpo = new();
}

/// <summary>Exit Sub / Function / For / Do / Property.</summary>
public sealed class SSalir : Instr
{
    public string Que = string.Empty;
}

public sealed class SIrA : Instr
{
    public string Etiqueta = string.Empty;
}

public sealed class SEtiqueta : Instr
{
    public string Nombre = string.Empty;
}

public enum ModoEnError
{
    /// <summary>On Error GoTo 0: los errores vuelven a detener la macro (o suben al que llamo).</summary>
    Ninguno,

    /// <summary>On Error Resume Next: se anota el error y se sigue con la instruccion siguiente.</summary>
    SiguienteInstruccion,

    /// <summary>On Error GoTo Etiqueta.</summary>
    IrAEtiqueta,

    /// <summary>On Error GoTo -1: se olvida el error que se estaba atendiendo.</summary>
    Reiniciar,
}

public sealed class SEnError : Instr
{
    public ModoEnError Modo;
    public string? Etiqueta;
}

/// <summary>Resume / Resume Next / Resume Etiqueta.</summary>
public sealed class SReanudar : Instr
{
    public bool Siguiente;
    public string? Etiqueta;
}

public sealed class SBorrarArreglos : Instr
{
    public List<Expr> Arreglos = new();
}

/// <summary>«Open ruta For Output As #n».</summary>
public sealed class SAbrirArchivo : Instr
{
    public Expr Ruta = null!;
    public string Modo = "Output";
    public Expr Numero = null!;
}

/// <summary>«Print #n, a; b» (Separadores: «;» pega, «,» salta a la siguiente zona; el ultimo decide si hay salto de renglon).</summary>
public sealed class SImprimirArchivo : Instr
{
    public Expr Numero = null!;
    public List<Expr> Partes = new();
    public List<char> Separadores = new();
}

public sealed class SCerrarArchivo : Instr
{
    public List<Expr> Numeros = new();
}

/// <summary>«Debug.Print ...»: va a la bitacora de la macro.</summary>
public sealed class SDepurar : Instr
{
    public List<Expr> Partes = new();
}

/// <summary>«End» solo: termina la macro.</summary>
public sealed class STerminar : Instr
{
}

// ---------------------------------------------------------------- el modulo

public sealed record Parametro(string Nombre, bool PorValor, bool Opcional, Expr? PorOmision, string? Tipo, bool EsArreglo, bool ParamArray);

public sealed class Procedimiento
{
    public string Nombre = string.Empty;
    public bool EsFuncion;
    public bool Publico = true;
    public List<Parametro> Parametros = new();
    public string? TipoRetorno;
    public bool RetornaArreglo;
    public List<Instr> Cuerpo = new();
    public ModuloVba Modulo = null!;
    public int Renglon;

    /// <summary>Los nombres propios del procedimiento (parametros, Dim, Const), con su lugar en el marco. Lo llena el Interprete.</summary>
    internal Dictionary<string, int>? Lugares;

    internal int CuantosLugares;

    public override string ToString() => Modulo.Nombre + "." + Nombre;
}

/// <summary>Un «Type ... End Type».</summary>
public sealed class TipoDefinido
{
    public string Nombre = string.Empty;
    public List<Declaracion> CamposDelTipo = new();
}

public sealed class ModuloVba
{
    public string Nombre = string.Empty;

    /// <summary>Modulo de una hoja (Hoja1) o del libro (ThisWorkbook): sus Range/Cells sueltos son de esa hoja.</summary>
    public bool EsDocumento;

    /// <summary>
    /// Un modulo que CadLink le agrega al libro en memoria (MacrosDeCadLink), no uno del libro: puede
    /// juntar los cuadros de las macros del libro que llama (Interprete.Juntar).
    /// </summary>
    public bool DeCadLink;

    public bool Explicito;

    /// <summary>Option Base 1.</summary>
    public bool BaseUno;

    /// <summary>Option Compare Text: los textos se comparan sin mayusculas.</summary>
    public bool CompararTexto;

    public List<Declaracion> Variables = new();
    public List<(string Nombre, string? Tipo, Expr Valor, bool Publica)> Constantes = new();
    public Dictionary<string, TipoDefinido> Tipos = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Procedimiento> Procedimientos = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Lo que el Analizador no sabe correr (Declare, clases): esos botones siguen con Excel.</summary>
    public List<string> NoSoportado = new();

    public override string ToString() => Nombre;
}
