using System.Globalization;
using System.Runtime.CompilerServices;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LA RESPUESTA EN ROCA DE PRODISIS EN ESPECTRO (ER) MOC 2015: LO QUE CAPTURA EL USUARIO Y FRES Y FSIT
//
//  «El excel no lo toques para nada, lo que cambia es en cadlink, tambien que calcule fres y fsit como
//  prodisis» (el usuario, ronda 11).
//
//  Lo que se captura (en la vista de la hoja, recuadro del sitio; Salida/SismoHtml): lo que PRODISIS da en
//  «Respuesta en roca». La a0r y la Tr tienen celda en la hoja (V8 y Q11) y se escriben ahi; la c, la
//  velocidad maxima y el desplazamiento maximo no tienen, y CadLink los guarda en la copia de trabajo del
//  usuario, en su parte propia del libro (LibroCalculo.Datos.cs), nunca en la plantilla.
//
//  Lo que calcula CadLink (FactoresDeSitioMdoc): la zona, FSit, FRes, a0 y c como PRODISIS. La vista los
//  pone junto a lo que tiene la hoja (C5, R16, S16, C8, C9) con la diferencia.
//
//  «FRes y FSit: como PRODISIS / como la tabla de la hoja». La hoja toma FSit (R16) y FRes (S16) de su tabla
//  (AK46:AO58) por zona y terreno; en terreno I su FRes es un numero fijo. C8 y C9 hacen con ellos lo mismo
//  que PRODISIS (a0r limitada · FSit con los limites del terreno, por FRes con los suyos, por FIE), asi que
//  basta poner en R16 y S16 los de PRODISIS para que el espectro, los cortantes, la memoria y los espectros
//  que van a ETABS salgan con ellos. Se ponen con el mecanismo de las formulas forzadas (el valor encima de la
//  formula, la formula guardada en la parte de CadLink: LibroCalculo.Forzar.cs) y «como la tabla» los quita
//  (vuelve la formula). Mientras va «como PRODISIS», escribir otra a0r, otra c o cambiar el terreno los vuelve
//  a poner; escribir a mano en R16 o S16 (o «↺ automático») deja «como la tabla».
//
//  Por omision va «como la tabla de la hoja»: es lo que hace el libro de la empresa, y sin la c de PRODISIS no
//  hay FRes de PRODISIS. Con la c capturada la vista ofrece «como PRODISIS»; lo escoge el usuario.
//
//  Las celdas se reconocen por sus rotulos («Zona Sísmica:», «Tipo de suelo:», «a0r:» con un numero escrito a
//  su derecha, «Fsit:» y «Fres:» con su formula abajo, «a0:», «C:», «FIE:», «Tr:»), no por su direccion: una
//  copia del libro o una columna movida sale igual. Solo la hoja donde se escoge el terreno (ER) es «del
//  sitio»; en EPR el terreno es una referencia a ER y su FRes de terreno I tambien sale de ER, asi que ahi no se
//  pone nada (su a0r es la del periodo de retorno y se sigue capturando en su V8).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Donde estan, en una hoja de espectro del MDOC, las celdas del sitio (ver el encabezado del archivo).</summary>
/// <param name="EsDelSitio">Se escoge ahi el terreno (ER): FSit y FRes se pueden poner como PRODISIS.</param>
public sealed record CeldasDelSitio(string Hoja, bool EsDelSitio, (int Fila, int Columna) Zona, (int Fila, int Columna) Terreno,
    (int Fila, int Columna) A0r, (int Fila, int Columna) FSit, (int Fila, int Columna) FRes,
    (int Fila, int Columna)? Fie, (int Fila, int Columna)? A0, (int Fila, int Columna)? C, (int Fila, int Columna)? Tr);

/// <summary>La respuesta en roca de una hoja de espectro para la vista: lo capturado, lo que calcula CadLink y lo que tiene la hoja.</summary>
public sealed class RespuestaEnRocaApp
{
    public CeldasDelSitio Celdas { get; init; } = null!;

    public double? A0r { get; init; }

    public double? C { get; init; }

    public double? Tr { get; init; }

    public double? V { get; init; }

    public double? D { get; init; }

    public string Terreno { get; init; } = string.Empty;

    public double? Fie { get; init; }

    /// <summary>Lo que calcula CadLink como PRODISIS, o null si falta la c, la a0r o el terreno.</summary>
    public FactoresDeSitio? Calculo { get; init; }

    public string? ZonaHoja { get; init; }

    public double? FSitHoja { get; init; }

    public double? FResHoja { get; init; }

    public double? A0Hoja { get; init; }

    public double? CHoja { get; init; }

    /// <summary>«como PRODISIS» escogido (DatoModo).</summary>
    public bool ComoProdisis { get; init; }

    /// <summary>R16 y S16 tienen ahora los de PRODISIS (puestos por CadLink y al dia).</summary>
    public bool Puestos { get; init; }

    /// <summary>Lo que falta para calcular como PRODISIS, o null.</summary>
    public string? Falta { get; init; }
}

public static class RespuestaEnRocaDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los nombres de los datos de CadLink de la hoja (LibroCalculo.Datos.cs).</summary>
    public const string DatoC = "prodisis.c";

    public const string DatoV = "prodisis.v";

    public const string DatoD = "prodisis.d";

    public const string DatoModo = "fres-fsit";

    public const string ModoProdisis = "prodisis";

    public const string ModoTabla = "tabla";

    /// <summary>La nota de la vista y de la memoria (el usuario captura lo de su PRODISIS; CadLink no trae sus datos).</summary>
    public const string Nota = "a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario";

    /// <summary>Lo que dice la marca de FSit y FRes puestos por CadLink en la vista de la hoja.</summary>
    public const string Origen = "como PRODISIS";

    // ---------------------------------------------------------------- las celdas

    private sealed record Hallado(int Version, CeldasDelSitio? Celdas);

    private static readonly ConditionalWeakTable<LibroCalculo, Dictionary<string, Hallado>> Hallados = new();

    /// <summary>Las celdas del sitio de la hoja, o null si no es una hoja de espectro del MDOC (se busca una vez por version del calculo).</summary>
    public static CeldasDelSitio? Celdas(LibroCalculo calc, string hoja)
    {
        var porHoja = Hallados.GetOrCreateValue(calc);

        lock (porHoja)
        {
            if (porHoja.TryGetValue(hoja, out var h) && h.Version == calc.Version)
            {
                return h.Celdas;
            }
        }

        var celdas = calc.Hoja(hoja) is { } hc ? Buscar(hc) : null;

        lock (porHoja)
        {
            porHoja[hoja] = new Hallado(calc.Version, celdas);
        }

        return celdas;
    }

    private static CeldasDelSitio? Buscar(HojaCalculo h)
    {
        // Los rotulos: textos escritos (no formulas) en lo de arriba de la hoja.
        var rotulos = new List<(int Fila, int Columna, string Texto, string Crudo)>();
        var encabezado = int.MaxValue;

        foreach (var (k, cel) in h.Celdas)
        {
            var (f, c) = HojaCalculo.DeClave(k);

            if (f > 40 || c > 40 || cel.Formula || cel.Valor is not string s || s.Trim().Length == 0)
            {
                continue;
            }

            var n = SismoDeHoja.Normal(s);

            if (n == "te (s)")
            {
                encabezado = Math.Min(encabezado, f);
            }

            rotulos.Add((f, c, n, s.Trim()));
        }

        if (encabezado == int.MaxValue)
        {
            return null;
        }

        rotulos = rotulos.Where(r => r.Fila < encabezado).OrderBy(r => r.Fila).ThenBy(r => r.Columna).ToList();

        bool Hay(int f, int c) => h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var x)
                                  && (x.Formula || x.DelLibro is not null || (x.Valor is not null && !(x.Valor is string s && (s.Trim().Length == 0 || s.Trim() == "="))));

        (int, int)? ADerecha((int Fila, int Columna, string Texto, string Crudo) r, int max)
        {
            for (var c = r.Columna + 1; c <= r.Columna + max; c++)
            {
                if (Hay(r.Fila, c))
                {
                    return (r.Fila, c);
                }
            }

            return null;
        }

        // Los de una o dos letras («a0:», «C:») llevan sus dos puntos: una «A» o una «B» suelta de la hoja no es rotulo.
        IEnumerable<(int Fila, int Columna, string Texto, string Crudo)> Con(string texto) =>
            rotulos.Where(r => r.Texto == texto && (texto.Length > 2 || r.Crudo.EndsWith(':')));

        (int, int)? Primero(string texto, int max) => Con(texto).Select(r => ADerecha(r, max)).FirstOrDefault(x => x is not null);

        (int, int)? Abajo(string texto) => Con(texto).Where(r => Hay(r.Fila + 1, r.Columna)).Select(r => ((int, int)?)(r.Fila + 1, r.Columna)).FirstOrDefault();

        var zona = Primero("zona sismica", 4);
        var terreno = Primero("tipo de suelo", 4) ?? Primero("tipo de terreno", 4);
        var fsit = Abajo("fsit");
        var fres = Abajo("fres");

        // La a0r que se escribe: junto a un rotulo «a0r», un numero escrito (en ER, V8; la de C7 es la formula que la limita).
        (int, int)? a0r = null;

        foreach (var r in Con("a0r"))
        {
            if (ADerecha(r, 3) is { } d && h.Celdas.TryGetValue(HojaCalculo.Clave(d.Item1, d.Item2), out var x) && !x.Formula && x.Valor is double)
            {
                a0r = d;
                break;
            }
        }

        if (zona is not { } z || terreno is not { } t || fsit is not { } fs || fres is not { } fr || a0r is not { } a)
        {
            return null;
        }

        var delSitio = h.Celdas.TryGetValue(HojaCalculo.Clave(t.Item1, t.Item2), out var ct) && !ct.Formula;
        return new CeldasDelSitio(h.Nombre, delSitio, z, t, a, fs, fr, Primero("fie", 4), Primero("a0", 4), Primero("c", 4), Primero("tr", 3));
    }

    // ---------------------------------------------------------------- lo que pone CadLink en la hoja

    /// <summary>¿Va «como PRODISIS»?</summary>
    public static bool ComoProdisis(LibroCalculo calc, string hoja) => calc.Dato(hoja, DatoModo) == ModoProdisis;

    /// <summary>
    /// Despues de escribir (LibroCalculo.Escribir): si se cambio lo que mueve FSit y FRes (la a0r, el terreno, la c o el
    /// control) se vuelven a poner o se quitan; si se escribio a mano en R16 o S16, el control pasa a «como la tabla».
    /// </summary>
    internal static void DespuesDeEscribir(LibroCalculo calc, string hoja, int fila, int columna)
    {
        if (Celdas(calc, hoja) is not { EsDelSitio: true } s)
        {
            return;
        }

        var aqui = (fila, columna);

        if (fila == LibroCalculo.FilaDeDatos)
        {
            var dato = DatosDeHoja.DeColumna(columna)?.Nombre;

            if (dato == DatoModo)
            {
                if (ComoProdisis(calc, hoja))
                {
                    Poner(calc, s);
                }
                else
                {
                    Quitar(calc, s);
                }
            }
            else if (dato == DatoC && ComoProdisis(calc, hoja))
            {
                Poner(calc, s);
            }

            return;
        }

        if (!ComoProdisis(calc, hoja))
        {
            return;
        }

        if (aqui == s.A0r || aqui == s.Terreno)
        {
            Poner(calc, s);
        }
        else if (aqui == s.FSit || aqui == s.FRes)
        {
            // El usuario tomo la celda: lo suyo se queda y la otra vuelve a la tabla.
            calc.PonerDato(hoja, DatoModo, ModoTabla);
            var otra = aqui == s.FSit ? s.FRes : s.FSit;
            calc.AutomaticoDesdeCadLink(hoja, otra.Fila, otra.Columna);
        }
    }

    /// <summary>FSit y FRes de PRODISIS en sus celdas, o (si falta la c, la a0r o el terreno) la tabla de la hoja.</summary>
    private static void Poner(LibroCalculo calc, CeldasDelSitio s)
    {
        if (Calcular(calc, s) is not { } f)
        {
            Quitar(calc, s);
            return;
        }

        calc.ForzarDesdeCadLink(s.Hoja, s.FSit.Fila, s.FSit.Columna, f.FSit);
        calc.ForzarDesdeCadLink(s.Hoja, s.FRes.Fila, s.FRes.Columna, f.FRes);
    }

    private static void Quitar(LibroCalculo calc, CeldasDelSitio s)
    {
        calc.AutomaticoDesdeCadLink(s.Hoja, s.FSit.Fila, s.FSit.Columna);
        calc.AutomaticoDesdeCadLink(s.Hoja, s.FRes.Fila, s.FRes.Columna);
    }

    /// <summary>El calculo como PRODISIS con lo escrito en la hoja (a0r, terreno, FIE) y la c capturada, o null si falta algo.</summary>
    public static FactoresDeSitio? Calcular(LibroCalculo calc, CeldasDelSitio s) =>
        Numero(Escrito(calc, s.Hoja, s.A0r)) is { } a0r && calc.DatoNumero(s.Hoja, DatoC) is { } c
        && FactoresDeSitioMdoc.Terreno(Escrito(calc, s.Hoja, s.Terreno) as string) is { } t
            ? FactoresDeSitioMdoc.Calcular(a0r, c, t)
            : null;

    /// <summary>
    /// «como PRODISIS» para la marca de la vista: la celda es FSit o FRes de la hoja del sitio, va como PRODISIS y CadLink la
    /// puso. Null en las demas.
    /// </summary>
    public static string? OrigenDe(LibroCalculo calc, string hoja, int fila, int columna)
    {
        if (calc.Forzada(hoja, fila, columna) is null || !ComoProdisis(calc, hoja) || Celdas(calc, hoja) is not { EsDelSitio: true } s)
        {
            return null;
        }

        return (fila, columna) == s.FSit || (fila, columna) == s.FRes ? Origen : null;
    }

    // ---------------------------------------------------------------- la vista

    /// <summary>
    /// Lo de la respuesta en roca para la vista de la hoja, o null si no es la hoja del sitio. «valor»: lo que muestra la hoja en
    /// una celda (lo que calcula CadLink, o lo de Excel si el libro esta abierto ahi).
    /// </summary>
    public static RespuestaEnRocaApp? Leer(LibroCalculo calc, string hoja, Func<int, int, object?> valor)
    {
        if (Celdas(calc, hoja) is not { EsDelSitio: true } s)
        {
            return null;
        }

        double? Num((int Fila, int Columna)? c) => c is { } x ? Numero(valor(x.Fila, x.Columna)) : null;

        var a0r = Num(s.A0r);
        var c = calc.DatoNumero(hoja, DatoC);
        var terreno = valor(s.Terreno.Fila, s.Terreno.Columna) is { } tv ? Convert.ToString(tv, Inv)?.Trim() ?? string.Empty : string.Empty;
        var t = FactoresDeSitioMdoc.Terreno(terreno);
        var fie = Num(s.Fie);
        var calculo = a0r is { } a && c is { } cc && t is { } tt ? FactoresDeSitioMdoc.Calcular(a, cc, tt, fie is > 0 ? fie.Value : 1.0) : null;
        var falta = c is null ? "Captura la c de PRODISIS para calcular FRes y FSit como PRODISIS."
            : a0r is not > 0 ? "Falta la a0r de PRODISIS (escríbela en la celda " + Nombre(s.A0r) + ")."
            : t is null ? "El tipo de terreno no es I, II ni III."
            : null;
        var como = ComoProdisis(calc, hoja);
        var fsitHoja = Num(s.FSit);
        var fresHoja = Num(s.FRes);
        var puestos = como && calculo is not null
                      && calc.Forzada(hoja, s.FSit.Fila, s.FSit.Columna) is not null && calc.Forzada(hoja, s.FRes.Fila, s.FRes.Columna) is not null
                      && fsitHoja is { } fh && Math.Abs(fh - calculo.FSit) < 1e-9 && fresHoja is { } rh && Math.Abs(rh - calculo.FRes) < 1e-9;

        return new RespuestaEnRocaApp
        {
            Celdas = s,
            A0r = a0r,
            C = c,
            Tr = Num(s.Tr),
            V = calc.DatoNumero(hoja, DatoV),
            D = calc.DatoNumero(hoja, DatoD),
            Terreno = terreno,
            Fie = fie,
            Calculo = calculo,
            ZonaHoja = valor(s.Zona.Fila, s.Zona.Columna) is { } z ? Convert.ToString(z, Inv)?.Trim() : null,
            FSitHoja = fsitHoja,
            FResHoja = fresHoja,
            A0Hoja = Num(s.A0),
            CHoja = Num(s.C),
            ComoProdisis = como,
            Puestos = puestos,
            Falta = falta,
        };
    }

    // ---------------------------------------------------------------- la memoria

    /// <summary>
    /// La nota de la memoria para una hoja de espectro: de donde salen la a0r y la c (las captura el usuario de su PRODISIS) y,
    /// si se usaron, que FRes y FSit son los de PRODISIS. Null si la hoja no es de espectro del MDOC o no tiene a0r.
    /// </summary>
    public static string? NotaDeLaMemoria(LibroCalculo calc, string hoja)
    {
        if (Celdas(calc, hoja) is not { } s || Numero(Escrito(calc, hoja, s.A0r)) is not { } a0r)
        {
            return null;
        }

        var tr = s.Tr is { } ctr ? Numero(Escrito(calc, hoja, ctr)) : null;
        var c = s.EsDelSitio ? calc.DatoNumero(hoja, DatoC) : null;
        var v = s.EsDelSitio ? calc.DatoNumero(hoja, DatoV) : null;
        var d = s.EsDelSitio ? calc.DatoNumero(hoja, DatoD) : null;
        var otros = (tr is { } t ? $", Tr = {N(t, 1)} años" : string.Empty) + (v is { } vv ? $", v máx = {N(vv, 1)} cm/s" : string.Empty)
                    + (d is { } dd ? $", d máx = {N(dd, 1)} cm" : string.Empty);

        if (c is not { } cc)
        {
            return s.EsDelSitio
                ? $"a0r obtenida con PRODISIS (INEEL/CFE), capturada por el usuario: a0r = {N(a0r, 2)} cm/s²{otros}."
                : $"a0r obtenida con PRODISIS (INEEL/CFE) para el periodo de retorno de esta hoja, capturada por el usuario: a0r = {N(a0r, 2)} cm/s²{otros}.";
        }

        var texto = $"{Nota}: a0r = {N(a0r, 2)} cm/s², c = {N(cc, 2)} cm/s²{otros}.";

        // FRes y FSit de PRODISIS: solo si se usaron (van «como PRODISIS» y estan puestos en la hoja, al dia).
        if (ComoProdisis(calc, hoja) && Calcular(calc, s) is { } f
            && calc.Forzada(hoja, s.FSit.Fila, s.FSit.Columna) is not null && calc.Forzada(hoja, s.FRes.Fila, s.FRes.Columna) is not null
            && Numero(Escrito(calc, hoja, s.FSit)) is { } fs && Math.Abs(fs - f.FSit) < 1e-9
            && Numero(Escrito(calc, hoja, s.FRes)) is { } fr && Math.Abs(fr - f.FRes) < 1e-9)
        {
            texto += f.Terreno == 1
                ? $" FRes y FSit del espectro son los de PRODISIS (terreno tipo I: FRes = c/a0r = {N(f.CEd, 2)}/{N(f.A0rEd, 2)} = {N(f.FRes, 3)}; FSit = 1)."
                : $" FRes y FSit del espectro son los de PRODISIS (terreno tipo {f.TerrenoRomano}, zona {f.Zona} por la a0r: FSit = {N(f.FSit, 3)}, " +
                  $"tabla 1.9; FRes = {N(f.FRes, 3)}, tabla 1.10).";
        }

        return texto;
    }

    // ---------------------------------------------------------------- herramientas

    /// <summary>Lo escrito en una celda (no calculado): el valor si no es formula (o si es una formula forzada), o null.</summary>
    private static object? Escrito(LibroCalculo calc, string hoja, (int Fila, int Columna) c) =>
        calc.Hoja(hoja) is { } h && h.Celdas.TryGetValue(HojaCalculo.Clave(c.Fila, c.Columna), out var cel) && !cel.Formula ? cel.Valor : null;

    private static double? Numero(object? v) => v switch
    {
        double d when double.IsFinite(d) => d,
        string s when LibroCalculo.NumeroEscrito(s.Trim()) is { } n && double.IsFinite(n) => n,
        _ => null,
    };

    private static string Nombre((int Fila, int Columna) c) => LibroConFormato.NombreColumna(c.Columna) + c.Fila.ToString(Inv);

    private static string N(double v, int decimales) => FactoresDeSitioMdoc.N(v, decimales);
}
