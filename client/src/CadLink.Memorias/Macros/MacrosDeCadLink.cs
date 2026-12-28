using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS MACROS QUE CADLINK LE AGREGA A UN LIBRO (SOLO EN MEMORIA)
//
//  Hay botones que no son del libro sino de CadLink: hacen, con las macros y las hojas del libro,
//  lo que el libro no trae. En la hoja ETABS de TRABES DE CONCRETO son «LEER DE ETABS TODAS LAS
//  TRABES DE CONCRETO» (los frames del modelo con «TRABE DE CONCRETO» en las notas de su seccion)
//  y «CALCULAR TODAS LAS TRABES» (cada renglon por la hoja TRABE, con su resumen al lado).
//
//  Su codigo es VBA, como el de los demas botones: un modulo escrito para CadLink
//  (CadLinkTrabes.bas, recurso del ensamblado) que se suma a los modulos del libro cuando se leen
//  sus macros (MacrosDelLibro), y sus botones a los del libro cuando se leen sus botones
//  (BotonesMacro). Asi se reusa todo lo que CadLink ya hace con una macro: ETABS por su API, los
//  cuadros, «Detener macro», guardar el libro y poner al dia la vista. Lo que no se hace nunca es
//  escribirlo en el archivo: el libro guardado lleva su xl/vbaProject.bin byte por byte (las macros
//  de la empresa intactas) y en Excel salen solo sus botones de siempre. Por eso FuentesDelLibro
//  (lo que hay en el archivo) no lo trae, y «volcar» tampoco.
//
//  El libro se reconoce por su proyecto de VBA y no por el nombre del archivo, porque el usuario lo
//  copia como «TRABES (2).xlsm»: el modulo ModTrabesETABS con las dos funciones que usa
//  CadLinkTrabes (Conectar y LeerFrame) y las hojas TRABE y ETABS. Un libro al que le falte algo de
//  eso no recibe los botones: mejor no ofrecerlos que ofrecerlos y que fallen.
// ============================================================================

public static class MacrosDeCadLink
{
    /// <summary>El modulo de CadLink para el libro de trabes.</summary>
    public const string ModuloTrabes = "CadLinkTrabes";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO».</summary>
    public const string LeerTodas = ModuloTrabes + ".LeerTodasLasTrabesDeConcreto";

    /// <summary>La macro de «CALCULAR TODAS LAS TRABES».</summary>
    public const string CalcularTodas = ModuloTrabes + ".CalcularTodasLasTrabes";

    /// <summary>La hoja donde van los dos botones.</summary>
    public const string HojaDeLosBotones = "ETABS";

    private const string Recurso = "CadLink.Memorias.Macros.CadLinkTrabes.bas";

    private static readonly Lazy<string> Codigo = new(() =>
    {
        using var s = typeof(MacrosDeCadLink).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("Falta el recurso " + Recurso + " en CadLink.Memorias.");
        using var r = new StreamReader(s, System.Text.Encoding.UTF8);
        return r.ReadToEnd();
    });

    /// <summary>
    /// Si el libro es el de TRABES DE CONCRETO, por su proyecto de VBA: el modulo ModTrabesETABS con
    /// Conectar y LeerFrame, y las hojas TRABE y ETABS.
    /// </summary>
    public static bool EsLibroDeTrabes(FuentesDelLibro fuentes)
    {
        if (!TieneHoja(fuentes, "TRABE") || !TieneHoja(fuentes, "ETABS"))
        {
            return false;
        }

        var mod = fuentes.Modulos.FirstOrDefault(m => !m.EsDocumento && string.Equals(m.Nombre, "ModTrabesETABS", StringComparison.OrdinalIgnoreCase));
        return mod is not null && Declara(mod.Codigo, "Conectar") && Declara(mod.Codigo, "LeerFrame");
    }

    /// <summary>
    /// Los modulos que CadLink le agrega a este libro (vacio si no es uno que conozca). No van si el
    /// libro ya trae un modulo con ese nombre: dos con el mismo nombre se taparian.
    /// </summary>
    public static IReadOnlyList<ModuloFuente> Modulos(FuentesDelLibro fuentes)
    {
        if (!EsLibroDeTrabes(fuentes) || fuentes.Modulos.Any(m => string.Equals(m.Nombre, ModuloTrabes, StringComparison.OrdinalIgnoreCase)))
        {
            return Array.Empty<ModuloFuente>();
        }

        return new[] { new ModuloFuente(ModuloTrabes, Codigo.Value, false) };
    }

    /// <summary>
    /// Los botones de CadLink de la hoja ETABS, junto a los que ya tiene: a la derecha del ultimo y a
    /// su altura (sin botones, en J3, donde empiezan los del libro). Vacio si el libro no es el de
    /// trabes.
    /// </summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        if (Modulos(fuentes).Count == 0)
        {
            return Array.Empty<BotonMacro>();
        }

        var ultimo = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).OrderBy(b => b.Columna2).ThenBy(b => b.DesplX2).LastOrDefault();
        var (c, f1, y1, f2, y2) = ultimo is null ? (10, 3, 1.5, 5, 7.5) : (ultimo.Columna2 + 1, ultimo.Fila1, ultimo.DesplY1, ultimo.Fila2, ultimo.DesplY2);

        // Cuatro columnas cada uno, con el mismo aire de 7.5 pt (10 px) que dejan entre si los del libro.
        return new[]
        {
            new BotonMacro("LEER DE ETABS TODAS LAS TRABES DE CONCRETO", LeerTodas, c, 7.5, f1, y1, c + 4, 0, f2, y2, null, null),
            new BotonMacro("CALCULAR TODAS LAS TRABES", CalcularTodas, c + 4, 7.5, f1, y1, c + 8, 0, f2, y2, null, null),
        };
    }

    /// <summary>
    /// La macro de un boton es de CadLink (no esta en el libro, y Excel no la tiene): «CadLinkTrabes.X»,
    /// tambien con el «[0]!» o el nombre del libro delante.
    /// </summary>
    public static bool EsDeCadLink(string macro)
    {
        var r = macro.Trim();
        var bang = r.LastIndexOf('!');

        if (bang >= 0)
        {
            r = r[(bang + 1)..];
        }

        r = r.Trim('\'', ' ');
        return r.StartsWith(ModuloTrabes + ".", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TieneHoja(FuentesDelLibro f, string hoja) => f.Hojas.Any(h => string.Equals(h.Trim(), hoja, StringComparison.OrdinalIgnoreCase));

    /// <summary>Si el codigo declara una funcion o un procedimiento con ese nombre.</summary>
    private static bool Declara(string codigo, string nombre) =>
        Regex.IsMatch(codigo, @"^[ \t]*(?:(?:Public|Private|Friend)[ \t]+)?(?:Static[ \t]+)?(?:Function|Sub)[ \t]+" + Regex.Escape(nombre) + @"[ \t]*\(",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
}
