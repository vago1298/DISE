using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS MACROS QUE CADLINK LE AGREGA A UN LIBRO (SOLO EN MEMORIA)
//
//  Hay botones que no son del libro sino de CadLink: hacen, con las macros y las hojas del libro,
//  lo que el libro no trae:
//    - en la hoja ETABS de TRABES DE CONCRETO, «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» (los
//      frames del modelo con «TRABE DE CONCRETO» en las notas de su seccion) y «CALCULAR TODAS LAS
//      TRABES» (cada renglon por la hoja TRABE, con su resumen al lado): CadLinkTrabes.bas;
//    - en la hoja MODOS de MODOS DE VIBRACION, «Conectar SAP2000» y «Extraer modos de SAP2000»: lo
//      mismo que «Conectar ETABS» y «Extraer modos» del libro, con el modelo abierto en SAP2000, y la
//      hoja MODOS y _DATOS quedan con la misma forma que deja la extraccion de ETABS: CadLinkModos.bas.
//
//  Su codigo es VBA, como el de los demas botones: un modulo escrito para CadLink (recurso del
//  ensamblado) que se suma a los modulos del libro cuando se leen sus macros (MacrosDelLibro), y sus
//  botones a los del libro cuando se leen sus botones (BotonesMacro). Asi se reusa todo lo que
//  CadLink ya hace con una macro: ETABS y SAP2000 por su API, los cuadros, «Detener macro», guardar
//  el libro y poner al dia la vista. Lo que no se hace nunca es escribirlo en el archivo: el libro
//  guardado lleva su xl/vbaProject.bin byte por byte (las macros de la empresa intactas) y en Excel
//  salen solo sus botones de siempre. Por eso FuentesDelLibro (lo que hay en el archivo) no lo trae,
//  y «volcar» tampoco.
//
//  El libro se reconoce por su proyecto de VBA y no por el nombre del archivo, porque el usuario lo
//  copia como «TRABES (2).xlsm»: los procedimientos del libro que usa cada modulo de CadLink y sus
//  hojas. Un libro al que le falte algo de eso no recibe los botones: mejor no ofrecerlos que
//  ofrecerlos y que fallen.
// ============================================================================

public static class MacrosDeCadLink
{
    /// <summary>El modulo de CadLink para el libro de trabes.</summary>
    public const string ModuloTrabes = "CadLinkTrabes";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO».</summary>
    public const string LeerTodas = ModuloTrabes + ".LeerTodasLasTrabesDeConcreto";

    /// <summary>La macro de «CALCULAR TODAS LAS TRABES».</summary>
    public const string CalcularTodas = ModuloTrabes + ".CalcularTodasLasTrabes";

    /// <summary>La hoja donde van los dos botones del libro de trabes.</summary>
    public const string HojaDeLosBotones = "ETABS";

    /// <summary>El modulo de CadLink para el libro de modos de vibrar.</summary>
    public const string ModuloModos = "CadLinkModos";

    /// <summary>La macro de «Conectar SAP2000».</summary>
    public const string ConectarSap2000 = ModuloModos + ".ConectarSap2000";

    /// <summary>La macro de «Extraer modos de SAP2000».</summary>
    public const string ExtraerModosSap2000 = ModuloModos + ".ExtraerModosDeSap2000";

    /// <summary>La hoja donde van los dos botones del libro de modos.</summary>
    public const string HojaDeModos = "MODOS";

    /// <summary>
    /// Las hojas que llevan botones de CadLink y la otra hoja que tiene que tener el libro para que
    /// valga la pena leer su proyecto de VBA (BotonesMacro: en los demas libros no se lee).
    /// </summary>
    public static IReadOnlyList<(string Hoja, string Otra)> HojasConBotones { get; } = new[] { (HojaDeLosBotones, "TRABE"), (HojaDeModos, "_DATOS") };

    private const string RecursoTrabes = "CadLink.Memorias.Macros.CadLinkTrabes.bas";

    private const string RecursoModos = "CadLink.Memorias.Macros.CadLinkModos.bas";

    private static readonly Lazy<string> CodigoTrabes = new(() => Recurso(RecursoTrabes));

    private static readonly Lazy<string> CodigoModos = new(() => Recurso(RecursoModos));

    /// <summary>
    /// Lo que CadLinkModos usa del libro de modos, todo lo de «Conectar ETABS» y «Extraer modos»
    /// salvo la conexion: si falta alguno, el libro no es ese (o es otra version) y no hay botones.
    /// </summary>
    private static readonly string[] DelLibroDeModos =
    {
        "ExtraerModos", "GuardarModelo", "VolcarModos", "DetectarFundamentales", "AjustarFilasModos", "EscribirDiagnostico",
        "InvalidarDibujo", "AjustarValidacionModo", "CargarCasosDeCarga", "EscribirEstado", "LeerCasoModal",
    };

    private static string Recurso(string nombre)
    {
        using var s = typeof(MacrosDeCadLink).Assembly.GetManifestResourceStream(nombre)
                      ?? throw new InvalidOperationException("Falta el recurso " + nombre + " en CadLink.Memorias.");
        using var r = new StreamReader(s, System.Text.Encoding.UTF8);
        return r.ReadToEnd();
    }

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
    /// Si el libro es el de MODOS DE VIBRACION, por su proyecto de VBA: las hojas MODOS y _DATOS, el
    /// tipo Modo y los procedimientos de «Conectar ETABS» y «Extraer modos» que usa CadLinkModos, en
    /// cualquiera de sus modulos.
    /// </summary>
    public static bool EsLibroDeModos(FuentesDelLibro fuentes)
    {
        if (!TieneHoja(fuentes, HojaDeModos) || !TieneHoja(fuentes, "_DATOS"))
        {
            return false;
        }

        var codigo = fuentes.Modulos.Where(m => !m.EsDocumento).Select(m => m.Codigo).ToList();
        return DelLibroDeModos.All(p => codigo.Any(c => DeclaraPublico(c, p)))
               && codigo.Any(c => Regex.IsMatch(c, @"^[ \t]*(?:Public[ \t]+)?Type[ \t]+Modo\b", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant));
    }

    /// <summary>
    /// Los modulos que CadLink le agrega a este libro (vacio si no es uno que conozca). No van si el
    /// libro ya trae un modulo con ese nombre: dos con el mismo nombre se taparian.
    /// </summary>
    public static IReadOnlyList<ModuloFuente> Modulos(FuentesDelLibro fuentes)
    {
        var lista = new List<ModuloFuente>();

        if (EsLibroDeTrabes(fuentes) && !TieneModulo(fuentes, ModuloTrabes))
        {
            lista.Add(new ModuloFuente(ModuloTrabes, CodigoTrabes.Value, false));
        }

        if (EsLibroDeModos(fuentes) && !TieneModulo(fuentes, ModuloModos))
        {
            lista.Add(new ModuloFuente(ModuloModos, CodigoModos.Value, false));
        }

        return lista;
    }

    /// <summary>Los botones de CadLink de una hoja del libro, junto a los que ya tiene (vacio si no le toca ninguno).</summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, string hoja, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        if (string.Equals(hoja.Trim(), HojaDeLosBotones, StringComparison.OrdinalIgnoreCase))
        {
            return Botones(fuentes, yaEnLaHoja);
        }

        return string.Equals(hoja.Trim(), HojaDeModos, StringComparison.OrdinalIgnoreCase) ? BotonesDeModos(fuentes, yaEnLaHoja) : Array.Empty<BotonMacro>();
    }

    /// <summary>
    /// Los botones de CadLink de la hoja ETABS, junto a los que ya tiene: a la derecha del ultimo y a
    /// su altura (sin botones, en J3, donde empiezan los del libro). Vacio si el libro no es el de
    /// trabes.
    /// </summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        if (!EsLibroDeTrabes(fuentes) || TieneModulo(fuentes, ModuloTrabes))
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
    /// Los botones de SAP2000 de la hoja MODOS: a la altura de «Conectar ETABS» y «Extraer modos» del
    /// libro (renglones 22 y 23) y a su derecha, desde P, la primera columna fuera del marco de la hoja
    /// (C a N, con O de borde): dentro del marco no caben y taparían el borde. Vacio si el libro no
    /// es el de modos.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeModos(FuentesDelLibro fuentes, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        if (!EsLibroDeModos(fuentes) || TieneModulo(fuentes, ModuloModos))
        {
            return Array.Empty<BotonMacro>();
        }

        var deEtabs = (yaEnLaHoja ?? Array.Empty<BotonMacro>()).FirstOrDefault(b => string.Equals(b.Nombre, "Boton_ExtraerModos", StringComparison.OrdinalIgnoreCase));
        var (c, f1, y1, f2, y2) = deEtabs is null
            ? (16, 22, 0.75, 23, 12.75)
            : (Math.Max(16, deEtabs.Columna2 + 1), deEtabs.Fila1, deEtabs.DesplY1, deEtabs.Fila2, deEtabs.DesplY2);

        return new[]
        {
            new BotonMacro("Conectar SAP2000", ConectarSap2000, c, 7.5, f1, y1, c + 4, 0, f2, y2, null, null),
            new BotonMacro("Extraer modos de SAP2000", ExtraerModosSap2000, c + 4, 7.5, f1, y1, c + 8, 0, f2, y2, null, null),
        };
    }

    /// <summary>
    /// La macro de un boton es de CadLink (no esta en el libro, y Excel no la tiene): «CadLinkTrabes.X»
    /// o «CadLinkModos.X», tambien con el «[0]!» o el nombre del libro delante.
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
        return r.StartsWith(ModuloTrabes + ".", StringComparison.OrdinalIgnoreCase) || r.StartsWith(ModuloModos + ".", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TieneHoja(FuentesDelLibro f, string hoja) => f.Hojas.Any(h => string.Equals(h.Trim(), hoja, StringComparison.OrdinalIgnoreCase));

    private static bool TieneModulo(FuentesDelLibro f, string modulo) => f.Modulos.Any(m => string.Equals(m.Nombre, modulo, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Si el codigo declara una funcion o un procedimiento publico con ese nombre (sin Private: en
    /// un modulo normal, sin nada es publico). Un modulo de CadLink solo puede llamar a esos.
    /// </summary>
    private static bool DeclaraPublico(string codigo, string nombre) =>
        Regex.IsMatch(codigo, @"^[ \t]*(?:Public[ \t]+)?(?:Static[ \t]+)?(?:Function|Sub)[ \t]+" + Regex.Escape(nombre) + @"[ \t]*\(",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>Si el codigo declara una funcion o un procedimiento con ese nombre.</summary>
    private static bool Declara(string codigo, string nombre) =>
        Regex.IsMatch(codigo, @"^[ \t]*(?:(?:Public|Private|Friend)[ \t]+)?(?:Static[ \t]+)?(?:Function|Sub)[ \t]+" + Regex.Escape(nombre) + @"[ \t]*\(",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
}
