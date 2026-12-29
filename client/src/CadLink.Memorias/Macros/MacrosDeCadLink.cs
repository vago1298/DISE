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
//      hoja MODOS y _DATOS quedan con la misma forma que deja la extraccion de ETABS: CadLinkModos.bas;
//    - en la hoja ETABS de MUROS DE CONCRETO ARMADO - NTC 2023, «LEER DE ETABS TODOS LOS MUROS DE
//      CONCRETO» (los piers cuyas areas tienen una seccion de muro con «MURO DE CONCRETO» en sus
//      notas, uno por piso, con sus fuerzas) y «CALCULAR TODOS LOS MUROS» (cada renglon por MURO y
//      COMBINACIONES): CadLinkMuros.bas, con lo que comparten los libros que leen de ETABS y calculan
//      varios elementos en CadLinkEtabs.bas. Ese libro es un .xlsx: no tiene proyecto de VBA y sus
//      unicas macros son estas.
//
//  Su codigo es VBA, como el de los demas botones: un modulo escrito para CadLink (recurso del
//  ensamblado) que se suma a los modulos del libro cuando se leen sus macros (MacrosDelLibro), y sus
//  botones a los del libro cuando se leen sus botones (BotonesMacro). Asi se reusa todo lo que
//  CadLink ya hace con una macro: ETABS y SAP2000 por su API, los cuadros, «Detener macro», guardar
//  el libro y poner al dia la vista. Lo que no se hace nunca es escribirlo en el archivo: el libro
//  guardado lleva su xl/vbaProject.bin byte por byte (las macros de la empresa intactas), un .xlsx
//  sigue sin macros, y en Excel salen solo sus botones de siempre. Por eso FuentesDelLibro (lo que hay
//  en el archivo) no lo trae, y «volcar» tampoco.
//
//  El libro se reconoce por lo que el modulo usa de el y no por el nombre del archivo, porque el
//  usuario lo copia como «TRABES (2).xlsm»: los procedimientos del libro y sus hojas; en un .xlsx, sus
//  hojas y sus nombres definidos. Un libro al que le falte algo de eso no recibe los botones: mejor no
//  ofrecerlos que ofrecerlos y que fallen.
//
//  PARA AGREGAR OTRO LIBRO (COLUMNAS DE CONCRETO - NTC 2023, ZAPATA AISLADA - NTC 2023...): su modulo
//  (Macros/CadLinkXxx.bas, recurso en CadLink.Memorias.csproj; con CadLinkEtabs.bas si lee de ETABS),
//  un renglon en Libros (su modulo, la hoja de los botones y otra hoja del libro, como se reconoce,
//  los modulos que lleva y sus botones) y sus constantes publicas para las pruebas. Lo demas (sumarlo
//  a las macros, los botones en la app y en la vista como hoja, EsDeCadLink en la App) ya sale de aqui.
// ============================================================================

public static class MacrosDeCadLink
{
    /// <summary>El modulo de CadLink para el libro de trabes.</summary>
    public const string ModuloTrabes = "CadLinkTrabes";

    /// <summary>La macro de «LEER DE ETABS TODAS LAS TRABES DE CONCRETO».</summary>
    public const string LeerTodas = ModuloTrabes + ".LeerTodasLasTrabesDeConcreto";

    /// <summary>La macro de «CALCULAR TODAS LAS TRABES».</summary>
    public const string CalcularTodas = ModuloTrabes + ".CalcularTodasLasTrabes";

    /// <summary>La hoja donde van los dos botones del libro de trabes (y los del libro de muros).</summary>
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
    /// Lo que comparten los modulos de CadLink que leen de ETABS y calculan varios elementos con las
    /// hojas del libro (CadLinkEtabs.bas): la conexion, las unidades, las notas de las secciones, las
    /// combinaciones y guardar y devolver las celdas de entrada. No tiene botones.
    /// </summary>
    public const string ModuloEtabs = "CadLinkEtabs";

    /// <summary>El modulo de CadLink para el libro MUROS DE CONCRETO ARMADO - NTC 2023.</summary>
    public const string ModuloMuros = "CadLinkMuros";

    /// <summary>La macro de «LEER DE ETABS TODOS LOS MUROS DE CONCRETO».</summary>
    public const string LeerMuros = ModuloMuros + ".LeerTodosLosMurosDeConcreto";

    /// <summary>La macro de «CALCULAR TODOS LOS MUROS».</summary>
    public const string CalcularMuros = ModuloMuros + ".CalcularTodosLosMuros";

    /// <summary>
    /// Las hojas que llevan botones de CadLink y la otra hoja que tiene que tener el libro para que
    /// valga la pena leer su proyecto de VBA (BotonesMacro: en los demas libros no se lee).
    /// </summary>
    public static IReadOnlyList<(string Hoja, string Otra)> HojasConBotones => Libros.Select(l => (l.Hoja, l.Otra)).Distinct().ToList();

    private const string Recurso = "CadLink.Memorias.Macros.";

    private static readonly Dictionary<string, Lazy<string>> Codigos = new[] { ModuloTrabes, ModuloModos, ModuloEtabs, ModuloMuros }
        .ToDictionary(m => m, m => new Lazy<string>(() => Leer(Recurso + m + ".bas")), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Un libro al que CadLink le agrega botones: el modulo de sus macros, la hoja donde van y otra hoja
    /// que tiene el libro, como se reconoce, los modulos que se le agregan (en orden) y sus botones,
    /// junto a los que ya tiene la hoja.
    /// </summary>
    private sealed record LibroDeCadLink(
        string Modulo,
        string Hoja,
        string Otra,
        Func<FuentesDelLibro, bool> EsElLibro,
        IReadOnlyList<string> Modulos,
        Func<IReadOnlyList<BotonMacro>?, IReadOnlyList<BotonMacro>> Botones);

    private static IReadOnlyList<LibroDeCadLink> Libros => _libros ??= new[]
    {
        new LibroDeCadLink(ModuloTrabes, HojaDeLosBotones, "TRABE", EsLibroDeTrabes, new[] { ModuloTrabes }, BotonesDeTrabes),
        new LibroDeCadLink(ModuloModos, HojaDeModos, "_DATOS", EsLibroDeModos, new[] { ModuloModos }, BotonesDeModos),
        new LibroDeCadLink(ModuloMuros, HojaDeLosBotones, "MURO", EsLibroDeMuros, new[] { ModuloEtabs, ModuloMuros }, BotonesDeMuros),
    };

    private static IReadOnlyList<LibroDeCadLink>? _libros;

    /// <summary>
    /// Lo que CadLinkModos usa del libro de modos, todo lo de «Conectar ETABS» y «Extraer modos»
    /// salvo la conexion: si falta alguno, el libro no es ese (o es otra version) y no hay botones.
    /// </summary>
    private static readonly string[] DelLibroDeModos =
    {
        "ExtraerModos", "GuardarModelo", "VolcarModos", "DetectarFundamentales", "AjustarFilasModos", "EscribirDiagnostico",
        "InvalidarDibujo", "AjustarValidacionModo", "CargarCasosDeCarga", "EscribirEstado", "LeerCasoModal",
    };

    /// <summary>Las hojas del libro de muros que usa CadLinkMuros.</summary>
    private static readonly string[] HojasDeMuros = { "MURO", "COMBINACIONES", "ETABS", "_FUERZAS" };

    /// <summary>
    /// Los nombres definidos del libro de muros que usa CadLinkMuros: los datos de MURO que escribe cada
    /// renglon, las columnas de COMBINACIONES, los resultados que lee y lo de la hoja ETABS.
    /// </summary>
    private static readonly string[] NombresDeMuros =
    {
        "mc_Lw", "mc_t", "mc_H", "mc_Hm", "mc_fc", "mc_Nu", "mc_kn", "mc_ks", "mc_kp", "mc_kv", "mc_kvs", "mc_km3", "mc_km2",
        "mc_estado", "mc_dcmax", "mc_dccomb", "mc_dvmax", "mc_dvcomb", "mc_reqp", "mc_reqn", "mc_metodo", "mc_etcomb", "mc_etsis",
    };

    private static string Leer(string nombre)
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
    /// Si el libro es el de MUROS DE CONCRETO ARMADO - NTC 2023: no tiene macros, asi que se reconoce
    /// por sus hojas (MURO, COMBINACIONES, ETABS y _FUERZAS) y por los nombres definidos que usa
    /// CadLinkMuros (los datos de MURO, las columnas de COMBINACIONES, los resultados y la hoja ETABS).
    /// </summary>
    public static bool EsLibroDeMuros(FuentesDelLibro fuentes) =>
        HojasDeMuros.All(h => TieneHoja(fuentes, h)) && NombresDeMuros.All(fuentes.Nombres.Contains);

    /// <summary>
    /// Los modulos que CadLink le agrega a este libro (vacio si no es uno que conozca). No van si el
    /// libro ya trae un modulo con ese nombre: dos con el mismo nombre se taparian.
    /// </summary>
    public static IReadOnlyList<ModuloFuente> Modulos(FuentesDelLibro fuentes)
    {
        var lista = new List<ModuloFuente>();

        foreach (var l in Libros)
        {
            if (TieneModulo(fuentes, l.Modulo) || !l.EsElLibro(fuentes))
            {
                continue;
            }

            foreach (var m in l.Modulos)
            {
                if (!TieneModulo(fuentes, m) && lista.All(x => !string.Equals(x.Nombre, m, StringComparison.OrdinalIgnoreCase)))
                {
                    lista.Add(new ModuloFuente(m, Codigos[m].Value, false));
                }
            }
        }

        return lista;
    }

    /// <summary>
    /// Si CadLink le agrega modulos a este libro: un .xlsx sin proyecto de VBA solo tiene macros si es
    /// uno de esos (la App lee sus macros solo entonces).
    /// </summary>
    public static bool AgregaModulos(Stream libro) => Modulos(ProyectoVba.Leer(libro)).Count > 0;

    /// <summary>Los botones de CadLink de una hoja del libro, junto a los que ya tiene (vacio si no le toca ninguno).</summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, string hoja, IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
        var lista = new List<BotonMacro>();

        foreach (var l in Libros)
        {
            if (string.Equals(hoja.Trim(), l.Hoja, StringComparison.OrdinalIgnoreCase) && !TieneModulo(fuentes, l.Modulo) && l.EsElLibro(fuentes))
            {
                lista.AddRange(l.Botones(yaEnLaHoja));
            }
        }

        return lista;
    }

    /// <summary>
    /// Los botones de CadLink de la hoja ETABS, junto a los que ya tiene: los del libro de trabes o los
    /// del de muros. Vacio si el libro no es ninguno de los dos.
    /// </summary>
    public static IReadOnlyList<BotonMacro> Botones(FuentesDelLibro fuentes, IReadOnlyList<BotonMacro>? yaEnLaHoja) =>
        Botones(fuentes, HojaDeLosBotones, yaEnLaHoja);

    /// <summary>
    /// Los botones de la hoja ETABS de trabes: a la derecha del ultimo del libro y a su altura (sin
    /// botones, en J3, donde empiezan los del libro).
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeTrabes(IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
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
    /// (C a N, con O de borde): dentro del marco no caben y taparían el borde.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeModos(IReadOnlyList<BotonMacro>? yaEnLaHoja)
    {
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
    /// Los botones de la hoja ETABS de muros: junto a lo que se lee de ETABS (las combinaciones, B5:J10),
    /// a la derecha, de K5 a M7 y de N5 a Q7 (la hoja no tiene botones del libro). El aire de 7.5 pt es
    /// el de los botones de trabes.
    /// </summary>
    private static IReadOnlyList<BotonMacro> BotonesDeMuros(IReadOnlyList<BotonMacro>? yaEnLaHoja) => new[]
    {
        new BotonMacro("LEER DE ETABS TODOS LOS MUROS DE CONCRETO", LeerMuros, 11, 7.5, 5, 1.5, 14, 0, 8, 0, null, null),
        new BotonMacro("CALCULAR TODOS LOS MUROS", CalcularMuros, 14, 7.5, 5, 1.5, 18, 0, 8, 0, null, null),
    };

    /// <summary>
    /// La macro de un boton es de CadLink (no esta en el libro, y Excel no la tiene): «CadLinkTrabes.X»,
    /// «CadLinkModos.X», «CadLinkMuros.X»..., tambien con el «[0]!» o el nombre del libro delante.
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
        return Codigos.Keys.Any(m => r.StartsWith(m + ".", StringComparison.OrdinalIgnoreCase));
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
