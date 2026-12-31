using System.Globalization;
using System.Runtime.CompilerServices;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Sismo;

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
//  FRES Y FSIT SIEMPRE COMO PRODISIS (ronda 18: «el fsit y fres en cadlink siempre lo obtenga como prodisis, en excel
//  dejalo como esta»). La hoja toma FSit (R16) y FRes (S16) de su tabla (AK46:AO58) por zona y terreno; en terreno I su
//  FRes es un numero fijo. C8 y C9 hacen con ellos lo mismo que PRODISIS (a0r limitada · FSit con los limites del
//  terreno, por FRes con los suyos, por FIE), asi que basta poner en R16 y S16 los de PRODISIS para que el espectro, los
//  cortantes, la memoria y los espectros que van a ETABS salgan con ellos. Se ponen con el mecanismo de las formulas
//  forzadas (el valor encima de la formula, la formula guardada en la parte de CadLink: LibroCalculo.Forzar.cs) en la
//  copia de trabajo: la plantilla y sus formulas no cambian, y en Excel la copia muestra los mismos valores.
//
//  Ya no hay control «como PRODISIS / como la tabla de la hoja» (era DatoModo, que se lee y se ignora en las copias
//  viejas): siempre que haya a0r, c y terreno van los de PRODISIS; sin la c (o sin a0r, o con otro terreno) la hoja usa
//  su tabla. Escribir otra a0r, otra c o cambiar el terreno los vuelve a poner; al abrir una copia con la c ya
//  capturada se ponen (AlLeer), y lo que se escriba en R16 o S16 se reemplaza por los de PRODISIS. En la vista R16 y S16
//  son resultados (no cajas para escribir), con el formato de la hoja.
//
//  Las celdas se reconocen por sus rotulos («Zona Sísmica:», «Tipo de suelo:», «a0r:» con un numero escrito a
//  su derecha, «Fsit:» y «Fres:» con su formula abajo, «a0:», «C:», «FIE:», «Tr:»), no por su direccion: una
//  copia del libro o una columna movida sale igual. Solo la hoja donde se escoge el terreno (ER) es «del
//  sitio»; en EPR el terreno es una referencia a ER y su FRes de terreno I tambien sale de ER, asi que ahi no se
//  pone nada (su a0r es la del periodo de retorno y se sigue capturando en su V8). Ojo: R16 y S16 de EPR no son los de
//  ER; son su propia tabla, con la zona y el terreno de ER y su a0r (y en terreno I, los numeros fijos de la tabla de ER).
//
//  LA ZONA (ronda 18: «debe ser automatico cuando se ingrese el lugar o coordenadas»): «Calcular con PRODISIS» en ER
//  escribe tambien en la celda de la zona (C5) la que le toca a la a0r por la tabla 1.3 del MDOC. Se puede cambiar a
//  mano despues (la leyenda del mapa); se vuelve a escribir al calcular otra vez.
//
//  CON PRODISIS INCLUIDO (ConProdisisIncluido = true, lo que pidio el usuario en la ronda 15: «ya lo debe traer
//  mi programa de una vez incluido», «ahorita quiero que sea directamente con PRODISIS para checar errores»): la
//  vista lleva la longitud y la latitud del sitio y «Calcular con PRODISIS». El boton manda un solo dato de
//  CadLink (DatoCalcular, «longitud;latitud»); CalcularConProdisis revisa el sitio, calcula con Sismo/Prodisis
//  (los datos de PRODISIS 4 van dentro de CadLink: sin instalar nada, sin red y sin contraseña) y escribe en los
//  mismos lugares que lo capturado a mano (V8, Q11, la c, la v y la d), mas el sitio y de donde salio
//  (DatoOrigen), que va en la vista y en la memoria en lugar de «capturados por el usuario». Escribir despues a
//  mano la a0r, la Tr, la c, la v, la d, la longitud o la latitud quita ese origen: ya no son los de PRODISIS.
//
//  EN EPR (ronda 16: «si tambien lo debe calcular epr»): la misma caja, sin FRes ni FSit (en EPR salen de ER). Con la
//  longitud y la latitud (las de ER si EPR no tiene las suyas) y la Tr de su Q11, «Calcular con PRODISIS» da la respuesta en roca
//  para ese periodo de retorno (Prodisis.PeriodoDeRetornoFijo) y escribe su a0r en V8 y la c, la v y la d en los datos de CadLink.
//  La Tr no se toca: es la que escoge el usuario. Cambiar a mano la Tr, la a0r o el sitio quita el origen.
//
//  «Ponlo a capturar a mano» (cuando lo diga el usuario): ConProdisisIncluido = false. Entonces la vista no
//  lleva el boton, el renglon 0 no acepta DatoCalcular y el recuadro queda como en la ronda 11 (se captura lo
//  que da PRODISIS), con la longitud y la latitud solo para marcar el sitio en el mapa. Los datos de PRODISIS
//  se pueden quitar ademas del .csproj (Sismo/prodisis-peligro.bin); con false nadie los lee.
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

    /// <summary>FSit y FRes van como PRODISIS: siempre en la hoja del sitio (ER); en EPR no (salen de su tabla).</summary>
    public bool ComoProdisis { get; init; }

    /// <summary>R16 y S16 tienen ahora los de PRODISIS (puestos por CadLink y al dia).</summary>
    public bool Puestos { get; init; }

    /// <summary>Lo que falta para calcular como PRODISIS, o null.</summary>
    public string? Falta { get; init; }

    /// <summary>El sitio (datos de CadLink): con PRODISIS, con el que se calculo; a mano, el que se marca en el mapa. O null.</summary>
    public double? Longitud { get; init; }

    public double? Latitud { get; init; }

    /// <summary>De donde salieron los valores de ahora (OrigenProdisis si los calculo CadLink con PRODISIS), o null (los capturo el usuario).</summary>
    public string? Origen { get; init; }

    /// <summary>La nota de la vista: de donde salieron la a0r y la c (con PRODISIS, con el sitio).</summary>
    public string NotaDeLaVista { get; init; } = RespuestaEnRocaDeHoja.Nota;

    /// <summary>Si CadLink trae PRODISIS (RespuestaEnRocaDeHoja.ConProdisis): la vista lleva «Calcular con PRODISIS».</summary>
    public bool ConProdisis { get; init; }

    /// <summary>La zona que le toca a la a0r de la hoja por la tabla 1.3 del MDOC (con o sin la c), o null sin a0r.</summary>
    public string? ZonaPorA0r { get; init; }

    /// <summary>Es la hoja del periodo de retorno (EPR): sin FRes ni FSit (salen de ER); la Tr la escoge el usuario.</summary>
    public bool DelPeriodo { get; init; }

    /// <summary>En ER con PRODISIS: lo que tiene la hoja EPR del mismo libro (el cuadro «Respuesta en roca» como el de PRODISIS), o null.</summary>
    public PeriodoDeRetornoApp? Periodo { get; init; }
}

/// <summary>El espectro para periodo de retorno (la hoja EPR) visto desde ER: su a0r (V8), su c, v y d, y su Tr (Q11).</summary>
public sealed record PeriodoDeRetornoApp(string Hoja, double? A0r, double? C, double? Tr, double? V, double? D, bool DeProdisis);

public static class RespuestaEnRocaDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los nombres de los datos de CadLink de la hoja (LibroCalculo.Datos.cs).</summary>
    public const string DatoC = "prodisis.c";

    public const string DatoV = "prodisis.v";

    public const string DatoD = "prodisis.d";

    /// <summary>
    /// El control de antes («como PRODISIS / como la tabla de la hoja», hasta la ronda 17). Ya no se escribe: si una copia vieja lo
    /// trae, se lee y no cuenta (FSit y FRes van siempre como PRODISIS); al ponerlos se quita.
    /// </summary>
    public const string DatoModo = "fres-fsit";

    /// <summary>El sitio (con su signo) y de donde salieron los valores (OrigenProdisis, o nada si los capturo el usuario).</summary>
    public const string DatoLongitud = "sitio.lon";

    public const string DatoLatitud = "sitio.lat";

    public const string DatoOrigen = "prodisis.origen";

    /// <summary>Lo que manda «Calcular» del cuadro de ER para el periodo de retorno (el Tr): no se guarda (CalcularEprDesdeEr).</summary>
    public const string DatoCalcularEpr = "prodisis.calcular-epr";

    /// <summary>Lo que manda «Calcular con PRODISIS» («longitud;latitud»): no se guarda (CalcularConProdisis).</summary>
    public const string DatoCalcular = "prodisis.calcular";

    // ---------------------------------------------------------------- EL INTERRUPTOR

    /// <summary>
    /// true: CadLink trae PRODISIS 4 (Sismo/Prodisis) y la vista de ESPECTRO (ER) lleva la longitud, la latitud y «Calcular con PRODISIS».
    /// false («ponlo a capturar a mano»): el recuadro queda solo de captura, como en la ronda 11, y el boton no sale.
    /// Es lo unico que hay que cambiar (ver el encabezado del archivo).
    /// </summary>
    public const bool ConProdisisIncluido = true;

    /// <summary>Lo que usa CadLink: ConProdisisIncluido. Solo las pruebas lo cambian (para revisar tambien el modo de captura).</summary>
    public static bool ConProdisis { get; set; } = ConProdisisIncluido;

    /// <summary>Lo que se guarda en DatoOrigen cuando los valores los calculo CadLink con PRODISIS.</summary>
    public const string OrigenProdisis = "a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE)";

    /// <summary>Lo mismo en EPR: la Tr no la calcula PRODISIS, es la de la hoja.</summary>
    public const string OrigenProdisisPeriodo = "a0r y c calculados con PRODISIS 4 (INEEL/CFE) para el periodo de retorno de esta hoja";

    /// <summary>¿Los valores de la hoja los calculo CadLink con PRODISIS (en ER o en EPR)?</summary>
    public static bool EsDeProdisis(string? origen) => origen is OrigenProdisis or OrigenProdisisPeriodo;

    /// <summary>Lo que dice el boton.</summary>
    public const string Boton = "Calcular con PRODISIS";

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

    /// <summary>¿Van FSit y FRes «como PRODISIS»? Siempre en la hoja del sitio (ER); en las demas no se ponen.</summary>
    public static bool ComoProdisis(LibroCalculo calc, string hoja) => Celdas(calc, hoja) is { EsDelSitio: true };

    /// <summary>
    /// Despues de escribir (LibroCalculo.Escribir): si se cambio lo que mueve FSit y FRes (la a0r, el terreno o la c) se vuelven a
    /// poner (o, si ya falta algo, vuelve la tabla); lo escrito a mano en R16 o S16 se reemplaza por los de PRODISIS.
    /// </summary>
    internal static void DespuesDeEscribir(LibroCalculo calc, string hoja, int fila, int columna)
    {
        if (Celdas(calc, hoja) is not { } s)
        {
            return;
        }

        var aqui = (fila, columna);

        // Lo escrito a mano en la a0r, la Tr, la c, la v, la d o el sitio ya no es lo que calculo CadLink con PRODISIS (CalcularConProdisis
        // pone el origen al final, despues de escribir todo).
        var dato = fila == LibroCalculo.FilaDeDatos ? DatosDeHoja.DeColumna(columna)?.Nombre : null;

        if (aqui == s.A0r || aqui == s.Tr || dato is DatoC or DatoV or DatoD or DatoLongitud or DatoLatitud)
        {
            calc.PonerDato(hoja, DatoOrigen, null);
        }

        // EPR: FSit y FRes salen de su tabla (con la zona y el terreno de ER).
        if (!s.EsDelSitio)
        {
            return;
        }

        if (dato == DatoC || aqui == s.A0r || aqui == s.Terreno || aqui == s.FSit || aqui == s.FRes)
        {
            Poner(calc, s);
        }
    }

    /// <summary>
    /// Al leer una copia (LibroCalculo.Leer): en la hoja del sitio con la c ya capturada, FSit y FRes como PRODISIS. Una copia de antes
    /// de la ronda 18 que iba «como la tabla de la hoja» queda asi como PRODISIS; una que ya los tiene no cambia (ni queda por guardar).
    /// Solo se buscan las celdas del sitio en las hojas que tienen la c: los demas libros no pagan nada.
    /// </summary>
    internal static void AlLeer(LibroCalculo calc)
    {
        foreach (var hoja in calc.Datos().Where(d => d.Nombre == DatoC).Select(d => d.Hoja).Distinct().ToList())
        {
            if (Celdas(calc, hoja) is { EsDelSitio: true } s)
            {
                Poner(calc, s);
            }
        }
    }

    /// <summary>
    /// FSit y FRes de PRODISIS en sus celdas, o (si falta la c, la a0r o el terreno) la tabla de la hoja. El control de antes (DatoModo),
    /// si la copia lo trae, se quita: ya no dice nada.
    /// </summary>
    private static void Poner(LibroCalculo calc, CeldasDelSitio s)
    {
        if (calc.Dato(s.Hoja, DatoModo) is not null)
        {
            calc.PonerDato(s.Hoja, DatoModo, null);
        }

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

    // ---------------------------------------------------------------- el tipo de terreno como lo pide la hoja (ronda 19)

    /// <summary>
    /// Lo que se escribe en la celda del terreno de la hoja del sitio (ER, C6), como lo pide la hoja: «I», «II» o «III» (la opcion de su
    /// lista). Ronda 19 («le pongo 2 y no se mueve»): la hoja compara el texto tal cual (C6="II", CONCAT(C5,C6) para la tabla de Ta, Tb, FSit
    /// y FRes), asi que «2» (que se guardaba como numero), «Tipo II» o «II » la dejaban en #N/A o con los limites de otro terreno, mientras
    /// CadLink leia el terreno con FactoresDeSitioMdoc.Terreno (que si entiende «2» y «Tipo II»). Ahora se escribe la opcion de la lista; lo
    /// que no es I, II ni III no se escribe (como la validacion de datos de Excel). Las demas celdas: el texto sin cambiar (null en error).
    /// </summary>
    public static string? TerrenoComoLaHoja(LibroCalculo calc, string hoja, int fila, int columna, string texto, out string? error)
    {
        error = null;

        if (fila == LibroCalculo.FilaDeDatos || Celdas(calc, hoja) is not { EsDelSitio: true } s || (fila, columna) != s.Terreno)
        {
            return texto;
        }

        var t = (texto ?? string.Empty).Trim();

        if (t.Length == 0 || t.StartsWith('='))
        {
            return texto;
        }

        if (FactoresDeSitioMdoc.Terreno(t) is not { } n)
        {
            error = $"El tipo de terreno es I, II o III (tabla 1.9 del MDOC); «{t}» no es uno de ellos.";
            return null;
        }

        // La opcion de la lista de la celda que es ese terreno (asi la escribe Excel); si la lista no lo trae, el romano.
        return calc.Opciones(hoja, fila, columna)?.Select(o => o.Trim()).FirstOrDefault(o => FactoresDeSitioMdoc.Terreno(o) == n)
               ?? FactoresDeSitioMdoc.Romano(n);
    }

    /// <summary>
    /// Con el libro abierto en Excel (lo escribe Excel, no CadLink: MainWindow.EscribirConExcel): si lo que se escribe es el terreno o la
    /// a0r de la hoja del sitio y FSit y FRes van como PRODISIS (forzados en R16 y S16), lo que hay que escribir ademas en esas dos celdas
    /// para que Excel no se quede con los del terreno de antes (en la copia son numeros, no formulas). Vacio si no hace falta.
    /// </summary>
    public static IReadOnlyList<(int Fila, int Columna, string Valor)> TambienEnExcel(LibroCalculo calc, string hoja, int fila, int columna, string texto)
    {
        if (fila == LibroCalculo.FilaDeDatos || Celdas(calc, hoja) is not { EsDelSitio: true } s
            || ((fila, columna) != s.Terreno && (fila, columna) != s.A0r))
        {
            return Array.Empty<(int, int, string)>();
        }

        var a0r = (fila, columna) == s.A0r ? Numero(texto) : Numero(Escrito(calc, hoja, s.A0r));
        var terreno = (fila, columna) == s.Terreno ? FactoresDeSitioMdoc.Terreno(texto) : FactoresDeSitioMdoc.Terreno(Escrito(calc, hoja, s.Terreno) as string);

        if (a0r is not { } a || calc.DatoNumero(hoja, DatoC) is not { } c || terreno is not { } t || FactoresDeSitioMdoc.Calcular(a, c, t) is not { } f)
        {
            return Array.Empty<(int, int, string)>();
        }

        return new[]
        {
            (s.FSit.Fila, s.FSit.Columna, f.FSit.ToString("R", Inv)),
            (s.FRes.Fila, s.FRes.Columna, f.FRes.ToString("R", Inv)),
        };
    }

    /// <summary>El calculo como PRODISIS con lo escrito en la hoja (a0r, terreno, FIE) y la c capturada, o null si falta algo.</summary>
    public static FactoresDeSitio? Calcular(LibroCalculo calc, CeldasDelSitio s) =>
        Numero(Escrito(calc, s.Hoja, s.A0r)) is { } a0r && calc.DatoNumero(s.Hoja, DatoC) is { } c
        && FactoresDeSitioMdoc.Terreno(Escrito(calc, s.Hoja, s.Terreno) as string) is { } t
            ? FactoresDeSitioMdoc.Calcular(a0r, c, t)
            : null;

    /// <summary>
    /// «como PRODISIS» si la celda es FSit o FRes de la hoja del sitio y CadLink la puso (la vista la muestra como resultado, no como
    /// caja para escribir: AppDeHoja). Null en las demas.
    /// </summary>
    public static string? OrigenDe(LibroCalculo calc, string hoja, int fila, int columna)
    {
        if (calc.Forzada(hoja, fila, columna) is null || Celdas(calc, hoja) is not { EsDelSitio: true } s)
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
        if (Celdas(calc, hoja) is not { } s)
        {
            return null;
        }

        if (!s.EsDelSitio)
        {
            return ConProdisis ? LeerDelPeriodo(calc, hoja, s, valor) : null;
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
        var origen = calc.Dato(hoja, DatoOrigen);
        var lon = calc.Dato(hoja, DatoLongitud) is { } lo ? LibroCalculo.NumeroConSigno(lo) : null;
        var lat = calc.Dato(hoja, DatoLatitud) is { } la ? LibroCalculo.NumeroConSigno(la) : null;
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
            Longitud = lon,
            Latitud = lat,
            Origen = origen,
            NotaDeLaVista = (origen ?? Nota) + DelSitio(origen, lon, lat) + ".",
            ConProdisis = ConProdisis,
            ZonaPorA0r = a0r is > 0 ? FactoresDeSitioMdoc.Zona(a0r.Value) : null,
            Periodo = ConProdisis ? PeriodoDe(calc, hoja) : null,
        };
    }

    /// <summary>EPR con PRODISIS: la a0r, la Tr, la c, la v y la d, y el sitio (el suyo, o el de ER si no tiene).</summary>
    private static RespuestaEnRocaApp LeerDelPeriodo(LibroCalculo calc, string hoja, CeldasDelSitio s, Func<int, int, object?> valor)
    {
        double? Num((int Fila, int Columna)? c) => c is { } x ? Numero(valor(x.Fila, x.Columna)) : null;
        var (lon, lat) = SitioDe(calc, hoja);
        var origen = calc.Dato(hoja, DatoOrigen);

        return new RespuestaEnRocaApp
        {
            Celdas = s,
            A0r = Num(s.A0r),
            C = calc.DatoNumero(hoja, DatoC),
            Tr = Num(s.Tr),
            V = calc.DatoNumero(hoja, DatoV),
            D = calc.DatoNumero(hoja, DatoD),
            ZonaHoja = valor(s.Zona.Fila, s.Zona.Columna) is { } z ? Convert.ToString(z, Inv)?.Trim() : null,
            A0Hoja = Num(s.A0),
            CHoja = Num(s.C),
            Falta = s.Tr is null || Num(s.Tr) is not > 0 ? "Falta el periodo de retorno Tr de la hoja." : null,
            Longitud = lon,
            Latitud = lat,
            Origen = origen,
            NotaDeLaVista = (origen ?? NotaPeriodo) + DelSitio(origen, lon, lat) + ".",
            ConProdisis = true,
            DelPeriodo = true,
        };
    }

    /// <summary>La hoja EPR del libro (la de espectro del MDOC que no es la del sitio y tiene Tr), o null.</summary>
    public static CeldasDelSitio? HojaDelPeriodo(LibroCalculo calc, string hojaEr) =>
        calc.Hojas.Select(h => h.Nombre).Where(n => n != hojaEr).Select(n => Celdas(calc, n)).FirstOrDefault(c => c is { EsDelSitio: false, Tr: not null });

    private static PeriodoDeRetornoApp? PeriodoDe(LibroCalculo calc, string hojaEr)
    {
        if (HojaDelPeriodo(calc, hojaEr) is not { } p)
        {
            return null;
        }

        double? Num((int Fila, int Columna)? c) => c is { } x ? Numero(calc.Valor(p.Hoja, x.Fila, x.Columna)) : null;
        return new PeriodoDeRetornoApp(p.Hoja, Num(p.A0r), calc.DatoNumero(p.Hoja, DatoC), Num(p.Tr), calc.DatoNumero(p.Hoja, DatoV),
            calc.DatoNumero(p.Hoja, DatoD), EsDeProdisis(calc.Dato(p.Hoja, DatoOrigen)));
    }

    /// <summary>
    /// «Calcular» del cuadro «Respuesta en roca» de ER (como el de PRODISIS, «Espectro de respuesta para Periodo de Retorno»): con el sitio
    /// de ER y el Tr que se escribe, escribe en la hoja EPR su Tr (Q11) y, con PRODISIS para ese Tr, su a0r (V8), c, v y d. False con el error.
    /// </summary>
    public static bool CalcularEprDesdeEr(LibroCalculo calc, string hojaEr, string texto, out string? error)
    {
        if (!ConProdisis)
        {
            error = "Esta versión de CadLink no trae PRODISIS: captura a mano lo que da en «Respuesta en roca».";
            return false;
        }

        if (Celdas(calc, hojaEr) is not { EsDelSitio: true })
        {
            error = $"«{hojaEr}» no es la hoja donde se escoge el sitio (ESPECTRO (ER)).";
            return false;
        }

        if (LibroCalculo.NumeroEscrito((texto ?? string.Empty).Trim().Replace(',', '.')) is not { } tr || !double.IsFinite(tr) || tr <= 0)
        {
            error = $"El periodo de retorno «{texto}» no es un número mayor que cero (en años, por ejemplo 100).";
            return false;
        }

        var (lon, lat) = SitioDe(calc, hojaEr);

        if (lon is not { } x || lat is not { } y)
        {
            error = "Primero calcula el sitio con «Calcular con PRODISIS» (la longitud y la latitud de ER).";
            return false;
        }

        if (HojaDelPeriodo(calc, hojaEr) is not { Tr: { } celTr } p)
        {
            error = "El libro no tiene la hoja del espectro para periodo de retorno (ESPECTRO (EPR)).";
            return false;
        }

        var sitio = x.ToString("R", Inv) + ";" + y.ToString("R", Inv);

        if (RevisarSitio(x.ToString("R", Inv), y.ToString("R", Inv), out _, out _) is { } mal)
        {
            error = mal;
            return false;
        }

        if (!calc.Escribir(p.Hoja, celTr.Fila, celTr.Columna, Math.Round(tr, 2).ToString("0.##", Inv), out error))
        {
            error ??= $"No se pudo escribir el Tr en {p.Hoja}.";
            return false;
        }

        return CalcularConProdisis(calc, p.Hoja, sitio, out error);
    }

    /// <summary>La nota de EPR cuando la a0r la captura el usuario.</summary>
    public const string NotaPeriodo = "a0r obtenida con PRODISIS (INEEL/CFE) para el periodo de retorno de esta hoja, capturada por el usuario";

    /// <summary>
    /// El sitio de una hoja: el suyo (datos de CadLink) o, si no tiene (EPR), el de la hoja donde se escoge el sitio (ER) del mismo libro.
    /// </summary>
    public static (double? Lon, double? Lat) SitioDe(LibroCalculo calc, string hoja)
    {
        static double? Leer(LibroCalculo c, string h, string dato) => c.Dato(h, dato) is { } t ? LibroCalculo.NumeroConSigno(t) : null;

        if (Leer(calc, hoja, DatoLongitud) is { } lon && Leer(calc, hoja, DatoLatitud) is { } lat)
        {
            return (lon, lat);
        }

        foreach (var h in calc.Hojas)
        {
            if (h.Nombre != hoja && Celdas(calc, h.Nombre) is { EsDelSitio: true }
                && Leer(calc, h.Nombre, DatoLongitud) is { } x && Leer(calc, h.Nombre, DatoLatitud) is { } y)
            {
                return (x, y);
            }
        }

        return (Leer(calc, hoja, DatoLongitud), Leer(calc, hoja, DatoLatitud));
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
        var c = calc.DatoNumero(hoja, DatoC);
        var v = calc.DatoNumero(hoja, DatoV);
        var d = calc.DatoNumero(hoja, DatoD);
        var otros = (tr is { } t ? $", Tr = {N(t, 2)} años" : string.Empty) + (v is { } vv ? $", v máx = {N(vv, 1)} cm/s" : string.Empty)
                    + (d is { } dd ? $", d máx = {N(dd, 1)} cm" : string.Empty);

        if (c is not { } cc)
        {
            return s.EsDelSitio
                ? $"a0r obtenida con PRODISIS (INEEL/CFE), capturada por el usuario: a0r = {N(a0r, 2)} cm/s²{otros}."
                : $"a0r obtenida con PRODISIS (INEEL/CFE) para el periodo de retorno de esta hoja, capturada por el usuario: a0r = {N(a0r, 2)} cm/s²{otros}.";
        }

        // Calculados por CadLink con PRODISIS: de donde y para que sitio; si no, los capturo el usuario.
        var origen = calc.Dato(hoja, DatoOrigen);
        var sitio = DelSitio(origen, calc.Dato(hoja, DatoLongitud) is { } lon ? LibroCalculo.NumeroConSigno(lon) : null,
            calc.Dato(hoja, DatoLatitud) is { } lat ? LibroCalculo.NumeroConSigno(lat) : null);
        var texto = $"{origen ?? (s.EsDelSitio ? Nota : NotaPeriodo)}{sitio}: a0r = {N(a0r, 2)} cm/s², c = {N(cc, 2)} cm/s²{otros}.";

        // FRes y FSit de PRODISIS: solo si se usaron (van «como PRODISIS» y estan puestos en la hoja, al dia).
        if (s.EsDelSitio && ComoProdisis(calc, hoja) && Calcular(calc, s) is { } f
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

    // ---------------------------------------------------------------- «Calcular con PRODISIS»

    /// <summary>« para lon −96.7242, lat 17.0646» si los valores son de PRODISIS y el sitio esta guardado; si no, nada.</summary>
    private static string DelSitio(string? origen, double? lon, double? lat) =>
        origen is not null && lon is { } x && lat is { } y ? $" para lon {Coordenada(x)}, lat {Coordenada(y)}" : string.Empty;

    /// <summary>
    /// Revisa la longitud y la latitud como las escribe el usuario: el «−» de imprenta y la coma decimal valen; la longitud va con su signo
    /// (al oeste, negativa); el sitio tiene que caer en la malla de PRODISIS. Null si estan bien (y las da), o lo que hay que corregir.
    /// </summary>
    public static string? RevisarSitio(string? longitud, string? latitud, out double lon, out double lat)
    {
        lon = 0;
        lat = 0;
        var tlo = (longitud ?? string.Empty).Trim();
        var tla = (latitud ?? string.Empty).Trim();

        if (tlo.Length == 0 || tla.Length == 0)
        {
            return "Escribe la longitud y la latitud del sitio en grados con decimales (por ejemplo, longitud −96.7242 y latitud 17.0646).";
        }

        if (LibroCalculo.NumeroConSigno(tlo) is not { } x)
        {
            return $"La longitud «{tlo}» no es un número: escríbela en grados con decimales, con su signo (por ejemplo, −96.7242).";
        }

        if (LibroCalculo.NumeroConSigno(tla) is not { } y)
        {
            return $"La latitud «{tla}» no es un número: escríbela en grados con decimales (por ejemplo, 17.0646).";
        }

        if (x < -180 || x > 180 || y < -90 || y > 90)
        {
            return "La longitud va de −180 a 180 y la latitud de −90 a 90 grados (en grados con decimales, no en grados y minutos).";
        }

        // En Mexico la longitud es oeste: negativa. Sin el signo, el sitio cae en Asia.
        if (x > 0)
        {
            return $"La longitud va con su signo: al oeste es negativa (en México, de −118 a −86). ¿Es {Coordenada(-x)}?";
        }

        var m = Prodisis.Malla;

        if (x < m.LonMin || x >= m.LonMax || y < m.LatMin || y >= m.LatMax)
        {
            return $"El sitio (lon {Coordenada(x)}, lat {Coordenada(y)}) queda fuera de la malla de PRODISIS (longitud de {Coordenada(m.LonMin)} a " +
                   $"{Coordenada(m.LonMax)} y latitud de {Coordenada(m.LatMin)} a {Coordenada(m.LatMax)}): revisa las coordenadas.";
        }

        lon = x;
        lat = y;
        return null;
    }

    /// <summary>
    /// «Calcular con PRODISIS» (el renglon 0, DatoCalcular, con «longitud;latitud»): revisa el sitio, calcula la respuesta en roca con
    /// Sismo/Prodisis y la escribe en la hoja del sitio en los mismos lugares que lo capturado a mano: el sitio, la c, la v y la d (datos de
    /// CadLink), la Tr (Q11) y la a0r (V8), en ER tambien la zona (C5) que le toca a esa a0r por la tabla 1.3, y al final el origen
    /// (OrigenProdisis). Se escriben como los muestra PRODISIS en «Respuesta en
    /// roca» (a0r, c y Tr con dos decimales; v y d en enteros), asi que capturar a mano lo que muestra PRODISIS da el mismo espectro. False con
    /// el error (y el libro sin cambiar si el error es del sitio).
    /// </summary>
    public static bool CalcularConProdisis(LibroCalculo calc, string hoja, string texto, out string? error)
    {
        if (!ConProdisis)
        {
            error = "Esta versión de CadLink no trae PRODISIS: captura a mano lo que da en «Respuesta en roca».";
            return false;
        }

        if (Celdas(calc, hoja) is not { } s)
        {
            error = $"«{hoja}» no es una hoja de espectro del MDOC (ESPECTRO (ER) o (EPR)).";
            return false;
        }

        var partes = (texto ?? string.Empty).Split(';');

        if ((error = RevisarSitio(partes[0], partes.Length > 1 ? partes[1] : null, out var lon, out var lat)) is not null)
        {
            return false;
        }

        double? trHoja = null;

        if (!s.EsDelSitio)
        {
            // EPR: con la Tr que escogio el usuario en la hoja.
            trHoja = s.Tr is { } ctr ? Numero(Escrito(calc, hoja, ctr)) : null;

            if (trHoja is not > 0)
            {
                error = "Escribe primero el periodo de retorno Tr de la hoja" + (s.Tr is { } c0 ? $" (celda {Nombre(c0)})" : string.Empty) + ".";
                return false;
            }
        }

        if ((trHoja is { } trh ? Prodisis.PeriodoDeRetornoFijo(lon, lat, trh) : Prodisis.Referencia(lon, lat)) is not { } r)
        {
            error = $"PRODISIS no da respuesta en lon {Coordenada(lon)}, lat {Coordenada(lat)} (fuera de su malla): revisa las coordenadas.";
            return false;
        }

        int Col(string nombre) => DatosDeHoja.DeNombre(nombre)!.Columna;
        var escrituras = new List<(int Fila, int Columna, string Valor)>
        {
            (LibroCalculo.FilaDeDatos, Col(DatoLongitud), lon.ToString("R", Inv)),
            (LibroCalculo.FilaDeDatos, Col(DatoLatitud), lat.ToString("R", Inv)),
            (LibroCalculo.FilaDeDatos, Col(DatoC), Math.Round(r.C, 2).ToString("0.##", Inv)),
            (LibroCalculo.FilaDeDatos, Col(DatoV), Entero(r.VelocidadMaxima)),
            (LibroCalculo.FilaDeDatos, Col(DatoD), Entero(r.DesplazamientoMaximo)),
        };

        if (s.EsDelSitio && s.Tr is { } tr)
        {
            escrituras.Add((tr.Fila, tr.Columna, Math.Round(r.Tr, 2).ToString("0.##", Inv)));
        }

        var a0r = Math.Round(r.A0r, 2);
        escrituras.Add((s.A0r.Fila, s.A0r.Columna, a0r.ToString("0.##", Inv)));

        // En ER, la zona sale sola de la a0r (tabla 1.3 del MDOC): ya no hay que escogerla ni pulsar «Usar …». Se escribe como en la
        // leyenda del mapa (la celda es un dato con su lista); a mano se puede cambiar despues. En EPR la zona es la de ER.
        if (s.EsDelSitio && !calc.EsFormula(hoja, s.Zona.Fila, s.Zona.Columna))
        {
            escrituras.Add((s.Zona.Fila, s.Zona.Columna, FactoresDeSitioMdoc.Zona(a0r)));
        }

        foreach (var (f, c, v) in escrituras)
        {
            if (!calc.Escribir(hoja, f, c, v, out error))
            {
                error ??= $"No se pudo escribir {DatosDeHoja.NombreDeCelda(f, c)}.";
                return false;
            }
        }

        calc.PonerDato(hoja, DatoOrigen, s.EsDelSitio ? OrigenProdisis : OrigenProdisisPeriodo);
        error = null;
        return true;
    }

    /// <summary>v y d como los muestra PRODISIS (en enteros); menos de 0.5, con dos decimales (si da cero: vacio, que quita el dato).</summary>
    private static string Entero(double v) =>
        Math.Round(v, 0) >= 1 ? Math.Round(v, 0).ToString("0", Inv) : v.ToString("0.##", Inv) is var t && t != "0" && v > 0 ? t : string.Empty;

    /// <summary>Una longitud o latitud con su signo (−96.7242).</summary>
    public static string Coordenada(double v) => (v < 0 ? "−" : string.Empty) + Math.Abs(v).ToString("0.0###", Inv);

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
