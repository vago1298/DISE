using System.Text.RegularExpressions;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LOS CUADROS QUE CADLINK CONTESTA SOLO
//
//  Algunas macros de los libros preguntan algo que en Excel tiene sentido y en CadLink no. La
//  primera: «OBTENCIÓN DE IRREGULARIDADES» (Crear_Y_Llenar_Desde_ETABS) del libro de sismo pregunta
//  antes de rehacer la tabla («SE REEMPLAZA el rango B:I de la tabla… No se puede deshacer con
//  Ctrl+Z. ¿Continuar?»). En Excel es así: la macro borra lo capturado y Ctrl+Z no lo regresa. En
//  CadLink el botón ya corre sobre una copia que se guarda al terminar, la macro deja su respaldo en
//  la hoja oculta IRREG_RESPALDO de todos modos, y el usuario lo pidió: «ese aviso de cadlink al
//  ejecutar la macro quítalo, solo déjalo en Excel».
//
//  Así que la macro del libro no cambia (en Excel el cuadro sigue saliendo) y CadLink, al llegar a
//  ese MsgBox, sigue como si se hubiera contestado lo que dice la lista. Cada renglón dice:
//    - el libro, reconocido por sus macros y sus hojas (no por el nombre del archivo: el usuario lo
//      copia por obra con otro nombre);
//    - el módulo donde está el MsgBox y la macro del botón que lo hace salir;
//    - el principio del texto del cuadro (los saltos de renglón y los espacios repetidos cuentan como
//      un espacio) y sus botones (vbYesNo…): si la macro cambia su pregunta, el cuadro vuelve a salir;
//    - la respuesta (vbYes = 6, vbNo = 7, vbOK = 1…) y por qué.
//  Los demás cuadros salen como siempre. Lo que CadLink contestó queda en la bitácora de la macro.
//
//  Para agregar otro: un renglón más en Lista (y su prueba en tools/prueba-macros-etabs, Pisos.cs).
// ============================================================================

/// <summary>Un cuadro de una macro de un libro que CadLink contesta solo (ver el encabezado de RespuestasDeCadLink.cs).</summary>
/// <param name="Libro">Cómo se llama el libro, para la bitácora y la documentación.</param>
/// <param name="EsElLibro">Si el libro es ese, por su proyecto de VBA y sus hojas.</param>
/// <param name="Modulo">El módulo del libro donde está el MsgBox.</param>
/// <param name="Macro">La macro del botón que lo hace salir (la que se pidió correr, sin su módulo).</param>
/// <param name="Principio">El principio del texto del cuadro, con los saltos de renglón como un espacio.</param>
/// <param name="Botones">Los botones del cuadro (los tres bits de abajo del segundo argumento: 4 = vbYesNo).</param>
/// <param name="Respuesta">Lo que «contesta» CadLink (6 = vbYes).</param>
/// <param name="Porque">Por qué, en una frase (va a la bitácora).</param>
public sealed record RespuestaDeCadLink(string Libro, Func<FuentesDelLibro, bool> EsElLibro, string Modulo, string Macro, string Principio,
    int Botones, int Respuesta, string Porque)
{
    /// <summary>Si el cuadro que va a mostrar la macro es este.</summary>
    public bool EsEste(string modulo, string? macroDelBoton, string texto, int botones) =>
        (botones & 7) == Botones
        && string.Equals(modulo, Modulo, StringComparison.OrdinalIgnoreCase)
        && string.Equals(RespuestasDeCadLink.SinModulo(macroDelBoton), Macro, StringComparison.OrdinalIgnoreCase)
        && RespuestasDeCadLink.Normal(texto).StartsWith(RespuestasDeCadLink.Normal(Principio), StringComparison.Ordinal);
}

public static class RespuestasDeCadLink
{
    private const int VbYesNo = 4;
    private const int VbYes = 6;

    /// <summary>La lista. Para agregar otro cuadro, un renglón más (con su prueba).</summary>
    public static IReadOnlyList<RespuestaDeCadLink> Lista { get; } = new[]
    {
        new RespuestaDeCadLink(
            "1. ANALISIS SISMICO DINAMICO",
            EsLibroDeSismo,
            "Irregularidades",
            "Crear_Y_Llenar_Desde_ETABS",
            "Hoja \"IRREGULARIDADES\". SE REEMPLAZA el rango B:I de la tabla.",
            VbYesNo,
            VbYes,
            "«OBTENCIÓN DE IRREGULARIDADES» rehace la tabla sin preguntar en CadLink; la macro deja su respaldo en la hoja oculta IRREG_RESPALDO (en Excel el cuadro sigue saliendo)"),
    };

    /// <summary>Los de la lista que tocan a este libro (los reconoce una vez, al leer sus macros).</summary>
    public static IReadOnlyList<RespuestaDeCadLink> QueTocanA(FuentesDelLibro fuentes) => Lista.Where(r => r.EsElLibro(fuentes)).ToList();

    /// <summary>
    /// El libro de sismo (1. ANALISIS SISMICO DINAMICO), por su proyecto de VBA: la hoja IRREGULARIDADES y el módulo
    /// Irregularidades con las dos macros de sus botones y la que pregunta antes de rehacer la tabla (ConfirmarSobrescritura).
    /// </summary>
    public static bool EsLibroDeSismo(FuentesDelLibro fuentes)
    {
        if (!fuentes.Hojas.Any(h => string.Equals(h.Trim(), "IRREGULARIDADES", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var mod = fuentes.Modulos.FirstOrDefault(m => !m.EsDocumento && string.Equals(m.Nombre, "Irregularidades", StringComparison.OrdinalIgnoreCase));
        return mod is not null
               && new[] { "Crear_Y_Llenar_Desde_ETABS", "Actualizar_Valores_ETABS", "ConfirmarSobrescritura" }.All(p =>
                   Regex.IsMatch(mod.Codigo, @"^[ \t]*(?:(?:Public|Private)[ \t]+)?(?:Sub|Function)[ \t]+" + p + @"\b",
                       RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant));
    }

    /// <summary>«[0]!Modulo.Macro», «Modulo.Macro» o «Macro» → «Macro».</summary>
    internal static string? SinModulo(string? macro) => macro is null ? null : macro[(Math.Max(macro.LastIndexOf('!'), macro.LastIndexOf('.')) + 1)..].Trim();

    /// <summary>El texto con los saltos de renglón, tabuladores y espacios seguidos como un solo espacio.</summary>
    internal static string Normal(string texto) => Regex.Replace(texto, @"\s+", " ").Trim();
}
