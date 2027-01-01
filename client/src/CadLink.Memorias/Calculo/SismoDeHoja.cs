using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL ANALISIS SISMICO EN LA VISTA DE LA HOJA DE ESPECTRO (MDOC CFE 2015)
//
//  En «1. ANALISIS SISMICO DINAMICO.xlsm» las hojas ESPECTRO (ER) MOC 2015 y ESPECTRO (EPR) MOC 2015
//  arman el espectro de diseño con la zona sismica (C5), el terreno (C6), la a0r de PRODISIS (V8, fuera
//  del area de impresion), Ts, el tipo de estructura y Q, Ro, ρ y α; la tabla del renglon 19 en adelante
//  da Sa, ax y ay para cada periodo. En la vista como app esas hojas llevan arriba, en el apartado de la
//  zona, un recuadro (Salida/SismoHtml) con:
//
//    - el mapa de Mexico con las zonas A, B, C y D (Sismo/mapa-zonas-sismicas.json): la de C5
//      resaltada; pulsar una zona la escribe en C5, como escribir la celda;
//    - la a0r de PRODISIS (que en la app no se veia) y la zona que le toca por la tabla 1.3;
//    - los parametros que salen de la hoja (a0, c, Ta, Tb, Tc, k, r, Fsit, Fres, Q, Ro, ρ, α, el
//      coeficiente para el analisis estatico), cada uno con su «¿de donde sale?»;
//    - la grafica del espectro (Sa, servicio, ax, ay contra T) con Ta, Tb y Tc y los periodos del
//      modelo (Te0X y Te0Y de CORTANTE BASAL X y Y) sobre la curva; reemplaza en la app a la grafica
//      del libro que dibuja esas mismas series (en Excel y en la memoria sigue la del libro);
//    - el cortante basal de X y Y contra sus minimos, con su D/C;
//    - los pasos del analisis (las hojas del libro, en orden) con cuantas revisiones cumplen.
//
//  TODO SALE DE LA HOJA: CadLink no calcula el MDOC por su cuenta, lee lo que calcula el libro (con
//  el motor de formulas de CadLink, o lo de Excel si el libro esta abierto ahi). La unica cuenta
//  propia es la tabla 1.3 (que zona le toca a la a0r), para avisar si no coincide con la de C5.
//
//  LA HOJA SE RECONOCE POR SU CONTENIDO (el rotulo «Zona Sísmica» con A, B, C o D a su derecha y una
//  tabla con «Te (s)» y «Sa (g)»), no por su nombre: una copia del libro o una hoja renombrada salen
//  igual; ninguna otra hoja de los libros de la empresa tiene eso.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un valor de la hoja que se muestra en la ficha del recuadro, con de donde sale.</summary>
public sealed record ParametroSismo(string Clave, string Nombre, double? Valor, string Texto, string? Unidad,
    string Hoja, int Fila, int Columna, string DeDonde);

/// <summary>Un periodo del modelo (Te0X, Te0Y) para ponerlo sobre la curva.</summary>
public sealed record PeriodoSismo(string Nombre, string Direccion, double Valor, string Hoja, int Fila, int Columna);

/// <summary>Un minimo del cortante basal (en t) como lo calcula la hoja.</summary>
public sealed record MinimoDeCortante(string Nombre, double Valor, string Celda);

/// <summary>La revision del cortante basal de una direccion (hojas CORTANTE BASAL X y Y).</summary>
public sealed record CortanteSismo(string Direccion, string Hoja, double? Actuante, string? CeldaActuante, double? Peso,
    IReadOnlyList<MinimoDeCortante> Minimos, string? Estado, IReadOnlyList<string> Conclusiones, string? Seccion)
{
    /// <summary>El mayor minimo entre el cortante actuante (D/C), o null si falta algo.</summary>
    public double? Relacion => Actuante is > 0 && Minimos.Count > 0 ? Minimos.Max(m => m.Valor) / Actuante.Value : null;
}

/// <summary>Una hoja de un paso del analisis con lo que dicen sus revisiones.</summary>
public sealed record HojaDePaso(string Hoja, int Cumplen, int NoCumplen, int Pendientes, int Errores);

/// <summary>Un paso del analisis (espectro, irregularidades, cortante basal...) y sus hojas.</summary>
public sealed record PasoSismo(string Nombre, IReadOnlyList<HojaDePaso> Hojas);

/// <summary>La curva del espectro, tal como la tabla de la hoja (renglon por renglon).</summary>
public sealed class CurvaSismo
{
    public int PrimeraFila { get; init; }

    public IReadOnlyList<double> T { get; init; } = Array.Empty<double>();

    /// <summary>Por columna de la tabla («Sa (g)», «Sa Servicio (g)», «ax (g)», «ay (g)», «Q' x», «Q' y», «R»): un valor por renglon (null si no es numero).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<double?>> Series { get; init; } = new Dictionary<string, IReadOnlyList<double?>>();

    /// <summary>La columna de cada serie (para comparar con la tabla).</summary>
    public IReadOnlyDictionary<string, int> Columnas { get; init; } = new Dictionary<string, int>();
}

/// <summary>El recuadro del analisis sismico de una hoja de espectro.</summary>
public sealed class SismoApp
{
    /// <summary>La celda de la zona (C5): el recuadro va al principio del apartado donde cae.</summary>
    public int Fila { get; init; }

    public int Columna { get; init; }

    public string Hoja { get; init; } = string.Empty;

    /// <summary>La zona de C5 (A, B, C o D), y si se puede escribir aqui o donde se escoge (EPR la toma de ER).</summary>
    public string Zona { get; init; } = string.Empty;

    public bool ZonaEditable { get; init; }

    public string? HojaDeLaZona { get; init; }

    public IReadOnlyList<string> OpcionesDeZona { get; init; } = new[] { "A", "B", "C", "D" };

    /// <summary>El terreno (C6) y su celda.</summary>
    public string Terreno { get; init; } = string.Empty;

    public int FilaTerreno { get; init; }

    public int ColumnaTerreno { get; init; }

    public bool TerrenoEditable { get; init; }

    public IReadOnlyList<string> OpcionesDeTerreno { get; init; } = Array.Empty<string>();

    /// <summary>La a0r de PRODISIS (la celda que se escribe: V8) y la que usa la hoja (C7, limitada a 32-490).</summary>
    public double? A0r { get; init; }

    public int? FilaA0r { get; init; }

    public int? ColumnaA0r { get; init; }

    /// <summary>La zona que le toca a la a0r por la tabla 1.3 del MDOC, o null sin a0r.</summary>
    public string? ZonaPorA0r { get; init; }

    public IReadOnlyList<ParametroSismo> Parametros { get; init; } = Array.Empty<ParametroSismo>();

    public CurvaSismo Curva { get; init; } = new();

    public IReadOnlyList<PeriodoSismo> Periodos { get; init; } = Array.Empty<PeriodoSismo>();

    public IReadOnlyList<CortanteSismo> Cortantes { get; init; } = Array.Empty<CortanteSismo>();

    /// <summary>Que espectro usa el cortante basal («ER» o «EPR»: CORTANTE BASAL X, ¿ESPECTRO?).</summary>
    public string? EspectroDelCortante { get; init; }

    /// <summary>
    /// La celda que escoge el espectro para ETABS y para la revision del cortante basal ('CORTANTE BASAL X'!M8) con lo que tiene: el boton
    /// de arriba del recuadro (ronda 19, EspectroDelCortante). Null si el libro no la tiene.
    /// </summary>
    public EspectroDelCortanteApp? Espectro { get; init; }

    public IReadOnlyList<PasoSismo> Pasos { get; init; } = Array.Empty<PasoSismo>();

    public IReadOnlyList<string> Notas { get; init; } = Array.Empty<string>();

    /// <summary>
    /// La respuesta en roca de PRODISIS (lo que captura el usuario) con FRes y FSit como PRODISIS junto a lo de la hoja
    /// (RespuestaEnRocaDeHoja), o null si no es la hoja donde se escoge el sitio (EPR).
    /// </summary>
    public RespuestaEnRocaApp? RespuestaEnRoca { get; init; }

    /// <summary>Las columnas de la tabla que dibuja el recuadro: la grafica del libro hecha solo con ellas no va en la app.</summary>
    internal HashSet<int> ColumnasDibujadas { get; init; } = new();

    public double? Parametro(string clave) => Parametros.FirstOrDefault(p => p.Clave == clave)?.Valor;

    /// <summary>
    /// La grafica del espectro va fuera del recuadro, abajo de los coeficientes para el analisis estatico (GraficaDelSismoApp; la pone
    /// FormularioDeEspectro). False: dentro del recuadro, al final, como antes.
    /// </summary>
    public bool GraficaAparte { get; internal set; }
}

/// <summary>
/// El lugar de la grafica del espectro del recuadro sismico cuando va aparte (ronda 18: justo abajo de los coeficientes para el analisis
/// estatico). La dibuja el script del recuadro (SismoHtml) con el mismo estado.
/// </summary>
public sealed record GraficaDelSismoApp(SismoApp Sismo);

public static class SismoDeHoja
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Cuantos renglones de la tabla del espectro se leen como mucho (el libro trae 1 001: 0 a 10 s).</summary>
    public const int RenglonesMaximos = 2000;

    // «ConProdisis»: el modo de la respuesta en roca (RespuestaEnRocaDeHoja.ConProdisis): con PRODISIS o solo captura. CadLink no lo
    // cambia (es una constante); las pruebas si, y el recuadro guardado no debe ser el del otro modo.
    private sealed record Guardado(int Version, string Hoja, LibroConFormato Formato, SismoApp? App, bool ConProdisis);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LibroCalculo, Guardado> Guardados = new();

    /// <summary>
    /// La tabla 1.3 del MDOC CFE 2015 (3.1.3.5): la zona por la aceleracion maxima en roca a0r (cm/s²) del
    /// nivel de referencia ER, la de PRODISIS.
    /// </summary>
    public static string ZonaPorA0r(double a0r) => a0r >= 200 ? "D" : a0r >= 100 ? "C" : a0r >= 50 ? "B" : "A";

    /// <summary>
    /// El recuadro de la hoja, o null si la hoja no es una de espectro del MDOC. Nunca lanza: lo que no se
    /// entiende se dice en las notas.
    /// </summary>
    public static SismoApp? Leer(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        var version = calc.Version;
        var conProdisis = RespuestaEnRocaDeHoja.ConProdisis;

        if (vivos is null && Guardados.TryGetValue(calc, out var g) && g.Version == version && g.Hoja == hf.Nombre && ReferenceEquals(g.Formato, formato)
            && g.ConProdisis == conProdisis)
        {
            return g.App;
        }

        SismoApp? app;

        try
        {
            app = calc.EnPilaGrande(() => LeerDeLaHoja(calc, formato, hf.Nombre, vivos));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or ArithmeticException or FormatException
                                       or IndexOutOfRangeException or KeyNotFoundException or InvalidCastException)
        {
            app = null;
        }

        if (vivos is null)
        {
            Guardados.AddOrUpdate(calc, new Guardado(version, hf.Nombre, formato, app, conProdisis));
        }

        return app;
    }

    /// <summary>
    /// Si la grafica del libro es la que dibuja el recuadro (todas sus series son columnas de la tabla del
    /// espectro de esta hoja: Sa, servicio, ax, ay): en la app no va. Las que comparan con otra hoja (ER
    /// contra EPR) siguen.
    /// </summary>
    public static bool Reemplaza(SismoApp sismo, GraficaExcel g)
    {
        if (g.Series.Count == 0 || sismo.ColumnasDibujadas.Count == 0)
        {
            return false;
        }

        foreach (var s in g.Series)
        {
            if (GraficasDeHoja.Referencia(s.RefY, sismo.Hoja) is not { } r || !MismaHoja(r.Hoja, sismo.Hoja)
                || r.Rango.Columna1 != r.Rango.Columna2 || !sismo.ColumnasDibujadas.Contains(r.Rango.Columna1)
                || r.Rango.Fila1 < sismo.Curva.PrimeraFila - 1)
            {
                return false;
            }
        }

        return true;
    }

    // ---------------------------------------------------------------- leer la hoja

    private static SismoApp? LeerDeLaHoja(LibroCalculo calc, LibroConFormato formato, string hoja,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        // Lo de arriba de la hoja (los rotulos y sus valores) hasta la columna Z: la a0r de PRODISIS esta en V8; las
        // tablas auxiliares de AK en adelante (con sus «A», «B», «C» sueltas) no se leen.
        var arriba = Leer(calc, hoja, new RangoCeldas(1, 1, 40, 26), vivos);
        var zona = Rotulo(arriba, t => t.StartsWith("zona sismica", StringComparison.Ordinal), 40);

        if (zona is null || ADerecha(arriba, zona.Value, 4) is not { } celdaZona
            || Texto(arriba, celdaZona) is not { } valorZona || !Regex.IsMatch(valorZona.Trim(), "^[ABCD]$"))
        {
            return null;
        }

        // La tabla del espectro: el renglon con «Te (s)» y «Sa (g)».
        var encabezado = -1;
        var columnas = new Dictionary<string, int>();

        for (var f = 1; f <= 40 && encabezado < 0; f++)
        {
            var enEste = new Dictionary<string, int>();

            foreach (var ((ff, c), v) in arriba)
            {
                if (ff == f && v is string s)
                {
                    enEste.TryAdd(Normal(s), c);
                }
            }

            if (enEste.ContainsKey("te (s)") && enEste.ContainsKey("sa (g)"))
            {
                encabezado = f;
                columnas = enEste;
            }
        }

        if (encabezado < 0)
        {
            return null;
        }

        var notas = new List<string>();

        if (vivos is not null)
        {
            notas.Add("El libro está abierto en Excel: lo de esta hoja es lo de Excel; lo de las otras hojas (los periodos, el cortante basal y los pasos), lo último que guardó.");
        }

        // Los parametros: el rotulo y la celda de su valor (a la derecha, o abajo en el renglon de Ta, Tb...).
        var parametros = new List<ParametroSismo>();

        void AgregarParametro(string clave, string nombre, Func<string, bool> rotulo, bool abajo, string? unidad, string deDonde, int decimales)
        {
            // El primer rotulo con un numero en su lugar (a la derecha o abajo): «Ts:» de los datos del suelo
            // (T5) tiene un texto a su derecha y no es el Ts de la hoja (C10). Los de una letra («a:», «C:»,
            // «k:», «r:») llevan sus dos puntos: la «A» o la «B» sueltas de la hoja no son rotulos.
            foreach (var r in Rotulos(arriba, rotulo, encabezado - 1))
            {
                if (Normal((string)arriba[r]!).Length <= 2 && !((string)arriba[r]!).Trim().EndsWith(':'))
                {
                    continue;
                }

                var celda = abajo ? ((int Fila, int Columna)?)(r.Fila + 1, r.Columna) : ADerecha(arriba, r, 5);

                if (celda is not { } c || !arriba.TryGetValue(c, out var v) || v is not (double or ErrorExcel))
                {
                    continue;
                }

                var valor = v is double d && double.IsFinite(d) ? d : (double?)null;
                var texto = valor is { } x ? Numero(x, decimales) : ((ErrorExcel)v).Texto;
                parametros.Add(new ParametroSismo(clave, nombre, valor, texto, unidad, hoja, c.Fila, c.Columna, deDonde));
                return;
            }
        }

        AgregarParametro("a0r", "a0r", t => t == "a0r" , false, "cm/s²",
            "La aceleración máxima en roca del sitio, de PRODISIS (nivel de referencia ER), que se escribe en la celda de PRODISIS; la hoja la limita a 32-490 cm/s².", 2);
        AgregarParametro("a0", "a0", t => t == "a0", false, "cm/s²",
            "Fsit · a0r con los límites de la tabla 1.11 del MDOC (según el terreno), por el factor de importancia FIE.", 2);
        AgregarParametro("c", "c", t => t == "c", false, "cm/s²",
            "Fres · Fsit · a0r con los límites de la tabla 1.11, por FIE: la meseta del espectro elástico.", 2);
        AgregarParametro("fie", "FIE", t => t == "fie", false, null,
            "Factor de importancia estructural (tabla 1.4): A+ 1.75; A1 y A2 1.5; B1 y B2 1.0, por el tipo de estructura.", 2);
        AgregarParametro("ts", "Ts", t => t == "ts", false, "s", "Periodo dominante del terreno (dato de la hoja).", 2);
        AgregarParametro("ta", "Ta", t => t == "ta (s)", true, "s", "Tabla 1.12 del MDOC, por la zona y el terreno: inicio de la meseta.", 2);
        AgregarParametro("tb", "Tb", t => t == "tb (s)", true, "s", "Tabla 1.12, por la zona y el terreno: fin de la meseta.", 2);
        AgregarParametro("tc", "Tc", t => t == "tc (s)", true, "s", "Tabla 1.12, por la zona y el terreno: inicio de la rama en que los desplazamientos tienden a los del terreno.", 2);
        AgregarParametro("k", "k", t => t == "k", true, null, "Tabla 1.12: controla la caída del espectro después de Tc.", 2);
        AgregarParametro("r", "r", t => t == "r", true, null, "Tabla 1.12: exponente de la rama descendente entre Tb y Tc.", 3);
        AgregarParametro("fsit", "Fsit", t => t == "fsit", true, null, "Factor de sitio, tabla 1.9: por la zona, el terreno y la a0r.", 3);
        AgregarParametro("fres", "Fres", t => t == "fres", true, null, "Factor de respuesta, tabla 1.10: por la zona, el terreno y la a0r (en terreno I, de PRODISIS).", 3);
        AgregarParametro("qx", "Q x", t => t == "qx", false, null, "Factor de comportamiento sísmico en X (de TIPOS DE ESTRUCTURA si se aplica; si no, el de la hoja).", 2);
        AgregarParametro("qy", "Q y", t => t == "qy", false, null, "Factor de comportamiento sísmico en Y.", 2);
        AgregarParametro("ro", "Ro", t => t == "ro", false, null, "Sobrerresistencia índice (de TIPOS DE ESTRUCTURA si se aplica).", 2);
        AgregarParametro("rhox", "ρ x", t => t == "ρx", false, null, "Factor de redundancia en X (3.3.1.4): por las crujías, sin pasar de lo que permite IRREGULARIDADES.", 2);
        AgregarParametro("rhoy", "ρ y", t => t == "ρy", false, null, "Factor de redundancia en Y (3.3.1.4).", 2);
        AgregarParametro("alfa", "α", t => t == "a", false, null, "Factor correctivo por irregularidad (3.3.2.4, tabla 3.2), de IRREGULARIDADES.", 2);
        AgregarParametro("amort", "ζe", t => t == "amortiguamiento", false, null, "Amortiguamiento estructural (5 % salvo que TIPOS DE ESTRUCTURA diga otro).", 3);
        AgregarParametro("tr", "Tr", t => t == "tr", false, "años", "Periodo de retorno del espectro.", 1);
        AgregarParametro("cex", "Coef. estático X", t => t.StartsWith("coeficiente para analisis estatico (x)", StringComparison.Ordinal), false, null,
            "El mayor ax (g) de la tabla del espectro: el coeficiente sísmico para el análisis estático en X.", 3);
        AgregarParametro("cey", "Coef. estático Y", t => t.StartsWith("coeficiente para analisis estatico (y)", StringComparison.Ordinal), false, null,
            "El mayor ay (g) de la tabla del espectro: el coeficiente sísmico para el análisis estático en Y.", 3);

        // La a0r que se escribe: la que esta junto a un rotulo «a0r» y es un numero escrito (no formula).
        int? filaA0r = null, colA0r = null;
        double? a0r = null;

        foreach (var ((f, c), v) in arriba.OrderBy(x => x.Key.Fila).ThenBy(x => x.Key.Columna))
        {
            if (v is string s && Normal(s) == "a0r" && ADerecha(arriba, (f, c), 3) is { } d
                && arriba.TryGetValue(d, out var x) && x is double n && calc.Clase(hoja, d.Fila, d.Columna) is ClaseDeCelda.Valor or ClaseDeCelda.Escrita
                && !calc.EsFormula(hoja, d.Fila, d.Columna))
            {
                (filaA0r, colA0r, a0r) = (d.Fila, d.Columna, n);
                break;
            }
        }

        a0r ??= parametros.FirstOrDefault(p => p.Clave == "a0r")?.Valor;

        // La zona: aqui se escribe, o (EPR) es una referencia a la de otra hoja.
        var zonaEditable = !calc.EsFormula(hoja, celdaZona.Fila, celdaZona.Columna) || calc.Clase(hoja, celdaZona.Fila, celdaZona.Columna) == ClaseDeCelda.Escrita;
        var hojaDeLaZona = zonaEditable ? null : HojaReferida(calc, hoja, celdaZona.Fila, celdaZona.Columna);
        var opcionesZona = calc.Opciones(hoja, celdaZona.Fila, celdaZona.Columna)?.Where(o => Regex.IsMatch(o.Trim(), "^[ABCD]$")).Select(o => o.Trim()).ToList();

        if (opcionesZona is null || opcionesZona.Count == 0)
        {
            opcionesZona = new List<string> { "A", "B", "C", "D" };
        }

        var terreno = Rotulo(arriba, t => t == "tipo de suelo" || t == "tipo de terreno", encabezado - 1) is { } rt ? ADerecha(arriba, rt, 4) : null;
        var terrenoTexto = terreno is { } ct ? Texto(arriba, ct)?.Trim() ?? string.Empty : string.Empty;
        var terrenoEditable = terreno is { } ce && (!calc.EsFormula(hoja, ce.Fila, ce.Columna) || calc.Clase(hoja, ce.Fila, ce.Columna) == ClaseDeCelda.Escrita);
        // Las opciones de su lista, si la lista es la del terreno (con el de la hoja): en EPR la celda es una
        // referencia a la de ER y la lista que trae encima es la del tipo de estructura.
        var opcionesTerreno = terreno is { } co ? calc.Opciones(hoja, co.Fila, co.Columna)?.Select(o => o.Trim()).Where(o => o.Length > 0).ToList() : null;

        if (opcionesTerreno is not null && !opcionesTerreno.Contains(terrenoTexto, StringComparer.OrdinalIgnoreCase))
        {
            opcionesTerreno = null;
        }

        // La curva: la tabla del renglon siguiente al encabezado, hasta el primer periodo que no es numero.
        var curva = LeerCurva(calc, hoja, vivos, encabezado, columnas, notas);

        // Los periodos del modelo, el cortante basal y los pasos, de las otras hojas del libro.
        var periodos = new List<PeriodoSismo>();
        var cortantes = new List<CortanteSismo>();
        string? espectroDelCortante = null;

        foreach (var h in formato.Hojas.Where(x => !x.Oculta))
        {
            var n = Normal(h.Nombre);

            if (!n.StartsWith("cortante basal", StringComparison.Ordinal))
            {
                continue;
            }

            var dir = n.EndsWith(" y", StringComparison.Ordinal) ? "Y" : n.EndsWith(" x", StringComparison.Ordinal) ? "X" : string.Empty;
            var v = Leer(calc, h.Nombre, new RangoCeldas(1, 1, 120, 30), h.Nombre == hoja ? vivos : null);

            if (Rotulo(v, t => Regex.IsMatch(t, "^te0[xy]$"), 120) is { } rp && ADerecha(v, rp, 4) is { } cp && v.TryGetValue(cp, out var tp) && tp is double te && te > 0)
            {
                var d0 = dir.Length > 0 ? dir : Normal((string)v[rp]!).EndsWith('y') ? "Y" : "X";
                periodos.Add(new PeriodoSismo("Te0" + d0, d0, te, h.Nombre, cp.Fila, cp.Columna));
            }

            if (espectroDelCortante is null && Rotulo(v, t => t.Contains("espectro?", StringComparison.Ordinal), 40) is { } re
                && ADerecha(v, re, 3) is { } cr && Texto(v, cr) is { } esp && esp.Trim().Length > 0)
            {
                espectroDelCortante = esp.Trim();
            }

            cortantes.Add(LeerCortante(v, dir, h.Nombre));
        }

        var app = new SismoApp
        {
            Fila = celdaZona.Fila,
            Columna = celdaZona.Columna,
            Hoja = hoja,
            Zona = valorZona.Trim(),
            ZonaEditable = zonaEditable,
            HojaDeLaZona = hojaDeLaZona,
            OpcionesDeZona = opcionesZona,
            Terreno = terrenoTexto,
            FilaTerreno = terreno?.Fila ?? 0,
            ColumnaTerreno = terreno?.Columna ?? 0,
            TerrenoEditable = terrenoEditable,
            OpcionesDeTerreno = opcionesTerreno is { Count: > 0 } ? opcionesTerreno : new List<string> { "I", "II", "III" },
            A0r = a0r,
            FilaA0r = filaA0r,
            ColumnaA0r = colA0r,
            // La tabla 1.3 va con la a0r del nivel de referencia ER: en la hoja donde se escoge la zona (en EPR la a0r
            // es la del periodo de retorno y la zona sale de ER).
            ZonaPorA0r = a0r is { } a && zonaEditable ? ZonaPorA0r(a) : null,
            Parametros = parametros,
            Curva = curva,
            Periodos = periodos.OrderBy(p => p.Direccion, StringComparer.Ordinal).ToList(),
            Cortantes = cortantes.OrderBy(c => c.Direccion, StringComparer.Ordinal).ToList(),
            EspectroDelCortante = espectroDelCortante,
            Espectro = Calculo.EspectroDelCortante.Leer(calc),
            Pasos = ConElCortante(LeerPasos(calc, formato, hoja, vivos), cortantes),
            Notas = notas,
            RespuestaEnRoca = RespuestaEnRocaDeHoja.Leer(calc, hoja, (f, c) => arriba.TryGetValue((f, c), out var x) ? x : null),
            ColumnasDibujadas = curva.Columnas.Where(kv => kv.Key is "sa (g)" or "sa servicio (g)" or "ax (g)" or "ay (g)").Select(kv => kv.Value).ToHashSet(),
        };
        return app;
    }

    private static CurvaSismo LeerCurva(LibroCalculo calc, string hoja, IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos,
        int encabezado, Dictionary<string, int> columnas, List<string> notas)
    {
        var claves = new[] { "te (s)", "sa (g)", "sa servicio (g)", "ax (g)", "ay (g)", "q' x", "q' y", "r", "sa (cm/s²)" };
        var usadas = claves.Where(columnas.ContainsKey).ToDictionary(k => k, k => columnas[k]);
        var c1 = usadas.Values.Min();
        var c2 = usadas.Values.Max();
        var desde = encabezado + 1;
        var datos = Leer(calc, hoja, new RangoCeldas(desde, c1, desde + RenglonesMaximos - 1, c2), null);

        // Con el libro abierto en Excel: lo de Excel, hasta donde llega (el area de impresion).
        var hasta = desde + RenglonesMaximos - 1;

        if (vivos is not null)
        {
            var ultimo = vivos.Keys.Where(k => k.Columna == usadas["te (s)"] && k.Fila >= desde).Select(k => k.Fila).DefaultIfEmpty(desde - 1).Max();

            if (ultimo < hasta)
            {
                hasta = ultimo;
            }

            foreach (var (k, v) in vivos)
            {
                if (k.Fila >= desde && k.Fila <= hasta && k.Columna >= c1 && k.Columna <= c2)
                {
                    datos[k] = v;
                }
            }
        }

        var t = new List<double>();
        var series = usadas.Keys.Where(k => k != "te (s)").ToDictionary(k => k, _ => new List<double?>());

        for (var f = desde; f <= hasta; f++)
        {
            if (!datos.TryGetValue((f, usadas["te (s)"]), out var tv) || tv is not double tt || !double.IsFinite(tt))
            {
                break;
            }

            t.Add(tt);

            foreach (var (k, lista) in series)
            {
                lista.Add(datos.TryGetValue((f, usadas[k]), out var x) && x is double d && double.IsFinite(d) ? d : null);
            }
        }

        if (t.Count == 0)
        {
            notas.Add("La tabla del espectro no tiene periodos: no hay curva.");
        }

        return new CurvaSismo
        {
            PrimeraFila = desde,
            T = t,
            Series = series.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<double?>)kv.Value),
            Columnas = usadas,
        };
    }

    /// <summary>
    /// El cortante basal de una direccion, con lo que la hoja compara: el actuante (VOX o VOY) contra
    /// 0.7·a(Te0)·WT/(Q'·R·ρ) y contra los minimos en t que da la hoja («[Cortante basal mínimo]»).
    /// </summary>
    private static CortanteSismo LeerCortante(Dictionary<(int Fila, int Columna), object?> v, string dir, string hoja)
    {
        double? Num((int Fila, int Columna)? c) => c is { } x && v.TryGetValue(x, out var o) && o is double d && double.IsFinite(d) ? d : null;

        var rActuante = Rotulo(v, t => t is "vox" or "voy", 40);
        var cActuante = rActuante is { } ra ? ADerecha(v, ra, 4) : null;
        var actuante = Num(cActuante);
        var peso = Rotulo(v, t => t == "wt", 40) is { } rw ? Num(ADerecha(v, rw, 4)) : null;
        var minimos = new List<MinimoDeCortante>();

        // 0.7·a(Te0,β)/(Q'R ρ): la relacion de la hoja, por WT.
        if (Rotulo(v, t => t.StartsWith("0.7a(te0", StringComparison.Ordinal), 120) is { } r7 && ADerecha(v, r7, 6) is { } c7 && Num(c7) is { } rel && peso is { } w)
        {
            minimos.Add(new MinimoDeCortante("0.7·a(Te0)·WT / (Q'·R·ρ)", rel * w, Celda(hoja, c7) + " × WT"));
        }

        // Los minimos en t: el numero a la izquierda de «[Cortante basal mínimo]».
        foreach (var ((f, c), o) in v.OrderBy(x => x.Key.Fila))
        {
            if (o is string s && Normal(s) == "[cortante basal minimo]")
            {
                for (var k = c - 1; k >= Math.Max(1, c - 4); k--)
                {
                    if (v.TryGetValue((f, k), out var x) && x is double d && double.IsFinite(d))
                    {
                        minimos.Add(new MinimoDeCortante(minimos.Count(m => m.Nombre.StartsWith("a(0)", StringComparison.Ordinal)) == 0
                            ? "a(0)·WT / (Q'(0)·R(0)·ρ)" : "a(0)·Acd(0)·WT / (Q'(0)·R(0)·ρ)", d, Celda(hoja, (f, k))));
                        break;
                    }
                }
            }
        }

        string? estado = null;
        var conclusiones = new List<string>();

        foreach (var ((f, c), o) in v.OrderBy(x => x.Key.Fila).ThenBy(x => x.Key.Columna))
        {
            if (o is not string s)
            {
                continue;
            }

            var t = s.Trim();

            if (f > 50 && (t.Equals("CUMPLE", StringComparison.OrdinalIgnoreCase) || t.Equals("NO CUMPLE", StringComparison.OrdinalIgnoreCase)))
            {
                estado = t.ToUpperInvariant();
            }
            else if (t.StartsWith("No se requiere", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Se deben", StringComparison.OrdinalIgnoreCase))
            {
                if (!conclusiones.Contains(t))
                {
                    conclusiones.Add(t);
                }
            }
        }

        // La hoja hace las dos revisiones del MDOC 2015: la del 70 % (3.3.6.3, p. 88: G59 contra G62, texto en A65 y factor en D67) y la del
        // minimo absoluto con a(0) (recomendaciones de 3.3.6.3, p. 89: N79/O79). Su «CUMPLE» final es solo la segunda. Las dos piden lo
        // mismo si no se cumplen: escalar las fuerzas y los desplazamientos del analisis dinamico. Aqui el estado cuenta las dos, y la
        // conclusion dice cual no llega, con sus numeros y el inciso (ronda 23: sin alarmas, es un escalado que pide la norma).
        if (estado == "CUMPLE" && actuante is > 0 && minimos.Where(m => m.Valor > actuante.Value * (1 + 1e-9)).ToList() is { Count: > 0 } faltan)
        {
            estado = "NO CUMPLE";
            var m0 = faltan.MaxBy(m => m.Valor)!;
            conclusiones.Add(ConclusionDelEscalado(dir, actuante.Value, peso, m0, minimos));
        }

        var seccion = Rotulo(v, t => t.StartsWith("seccion ", StringComparison.Ordinal), 6) is { } rs ? (v[rs] as string)?.Trim() : null;
        return new CortanteSismo(dir, hoja, actuante, cActuante is { } ca ? Celda(hoja, ca) : null, peso, minimos, estado, conclusiones, seccion);
    }

    /// <summary>
    /// Lo que dice CadLink cuando el cortante dinamico no llega a un minimo que la revision final de la hoja (N79/O79) no ve: cual es
    /// (con su celda y su inciso), los numeros, el factor de escala y lo que si cumple. Tambien el caso tipico de que salga esto
    /// sin que el modelo haya cambiado: el espectro cambio despues de correr ETABS y V0 es de otro espectro.
    /// </summary>
    internal static string ConclusionDelEscalado(string dir, double actuante, double? peso, MinimoDeCortante gobierna, IReadOnlyList<MinimoDeCortante> minimos)
    {
        var en = dir.Length > 0 ? " en " + dir : string.Empty;
        var factor = Numero(gobierna.Valor / actuante, 3);
        var setenta = gobierna.Nombre.StartsWith("0.7", StringComparison.Ordinal);
        var texto = setenta && peso is > 0 && gobierna.Celda.EndsWith(" × WT", StringComparison.Ordinal)
            ? $"MDOC 2015, 3.3.6.3 (p. 88){en}: V0/WT = {Numero(actuante, 2)} t / {Numero(peso.Value, 2)} t = {Numero(actuante / peso.Value, 4)}, "
              + $"menor que 0.7·a(Te0,β)/[Q′(Te0)·R(Te0)·ρ] = {Numero(gobierna.Valor / peso.Value, 4)} ({gobierna.Celda[..^5]}); "
              + $"el mínimo es {Numero(gobierna.Valor, 2)} t."
            : $"MDOC 2015, recomendaciones de 3.3.6.3 (p. 89){en}: V0 = {Numero(actuante, 2)} t es menor que el mínimo "
              + $"{gobierna.Nombre} = {Numero(gobierna.Valor, 2)} t ({gobierna.Celda}).";
        texto += $" Lo que pide el inciso es multiplicar las fuerzas y los desplazamientos del análisis dinámico{en} por {factor}; no es una falla del modelo.";

        var otros = minimos.Where(m => !ReferenceEquals(m, gobierna) && m.Valor <= actuante * (1 + 1e-9)).ToList();

        if (setenta && otros.Count > 0)
        {
            texto += $" El «CUMPLE» de la hoja es el del mínimo con a(0) ({Numero(otros.Max(m => m.Valor), 2)} t), que sí se cumple.";
        }

        return texto + " Si cambiaste el espectro (sitio, zona, terreno, ρ o α) después de correr ETABS, vuelve a mandarlo, correr y leer BASE REACTION: "
                     + "V0 tiene que ser del mismo espectro con que se calcula el mínimo.";
    }

    /// <summary>Los pasos del analisis, en el orden en que se hacen, con las hojas visibles del libro de cada uno.</summary>
    private static readonly (string Nombre, string[] Empiezan)[] OrdenDePasos =
    {
        ("Tipo de estructura", new[] { "tipos de estructura" }),
        ("Espectro", new[] { "espectro (er)", "espectro (epr)" }),
        ("Irregularidades", new[] { "irregularidades", "condiciones de irregularidad" }),
        ("Cortante basal", new[] { "cortante basal" }),
        ("Torsión", new[] { "momentos torsionantes", "calculo de torsion" }),
        ("Desplazamientos", new[] { "desplazamientos horizontales" }),
        ("Segundo orden", new[] { "segundo orden" }),
    };

    /// <summary>
    /// En las hojas del cortante basal la revision («CUMPLE» de N79) queda fuera del area de impresion: su
    /// estado es el de la revision que lee el recuadro.
    /// </summary>
    private static IReadOnlyList<PasoSismo> ConElCortante(IReadOnlyList<PasoSismo> pasos, List<CortanteSismo> cortantes) =>
        pasos.Select(p => new PasoSismo(p.Nombre, p.Hojas.Select(h => cortantes.FirstOrDefault(c => c.Hoja == h.Hoja) is { Estado: { } e }
            ? h with { Cumplen = h.Cumplen + (e == "CUMPLE" ? 1 : 0), NoCumplen = h.NoCumplen + (e == "NO CUMPLE" ? 1 : 0) }
            : h).ToList())).ToList();

    private static IReadOnlyList<PasoSismo> LeerPasos(LibroCalculo calc, LibroConFormato formato, string hoja,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        var pasos = new List<PasoSismo>();
        var visibles = formato.Hojas.Where(h => !h.Oculta).ToList();

        foreach (var (nombre, empiezan) in OrdenDePasos)
        {
            var hojas = new List<HojaDePaso>();

            foreach (var e in empiezan)
            {
                foreach (var h in visibles.Where(x => Normal(x.Nombre).StartsWith(e, StringComparison.Ordinal)))
                {
                    if (hojas.Any(x => x.Hoja == h.Nombre))
                    {
                        continue;
                    }

                    if (formato.Hoja(h.Nombre) is not { } hf)
                    {
                        continue;
                    }

                    var area = TablaDeHoja.RangoDeVista(formato, hf) ?? new RangoCeldas(1, 1, 120, 30);
                    var valores = h.Nombre == hoja && vivos is not null ? vivos : Leer(calc, h.Nombre, area, null);
                    int si = 0, no = 0, pendientes = 0, errores = 0;

                    foreach (var (k, v) in valores)
                    {
                        if (!area.Contiene(k.Fila, k.Columna) || hf.FilasOcultas.Contains(k.Fila) || hf.ColumnasOcultas.Contains(k.Columna))
                        {
                            continue;
                        }

                        if (v is ErrorExcel)
                        {
                            errores++;
                        }
                        else if (v is string s && s.Trim().Length is > 0 and < 40 && Normal(s) != "no aplica")
                        {
                            // «No Aplica» (CONDICIONES DE IRREGULARIDAD: la condicion no se da) no es una revision que no cumple.
                            var estado = AppDeHoja.EstadoDe(s);

                            if (estado == "cumple")
                            {
                                si++;
                            }
                            else if (estado == "no-cumple")
                            {
                                no++;
                            }
                            else if (Normal(s) is "pendiente" or "no, revisar")
                            {
                                pendientes++;
                            }
                        }
                    }

                    hojas.Add(new HojaDePaso(h.Nombre, si, no, pendientes, errores));
                }
            }

            if (hojas.Count > 0)
            {
                pasos.Add(new PasoSismo(nombre, hojas));
            }
        }

        return pasos;
    }

    // ---------------------------------------------------------------- herramientas

    private static Dictionary<(int Fila, int Columna), object?> Leer(LibroCalculo calc, string hoja, RangoCeldas rango,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        // Las celdas que hay en el rango, con el calculo de CadLink. Todo el recuadro se lee en un solo hilo con
        // pila grande (SismoDeHoja.Leer lo corre en LibroCalculo.EnPilaGrande): calc.Valor y calc.Valores abren un hilo por
        // llamada, y con cada dato eso se notaba.
        var v = new Dictionary<(int Fila, int Columna), object?>();

        if (calc.Hoja(hoja) is { } h)
        {
            foreach (var k in h.Celdas.Keys.ToList())
            {
                var (f, c) = HojaCalculo.DeClave(k);

                if (rango.Contiene(f, c) && calc.ValorCelda(h, f, c) is { } x)
                {
                    v[(f, c)] = x;
                }
            }
        }

        if (vivos is not null)
        {
            foreach (var (k, x) in vivos)
            {
                if (rango.Contiene(k.Fila, k.Columna))
                {
                    v[k] = x;
                }
            }
        }

        return v;
    }

    /// <summary>La primera celda (por renglon y columna) hasta «hastaFila» cuyo texto, normalizado, cumple.</summary>
    private static (int Fila, int Columna)? Rotulo(Dictionary<(int Fila, int Columna), object?> v, Func<string, bool> prueba, int hastaFila)
    {
        foreach (var k in Rotulos(v, prueba, hastaFila))
        {
            return k;
        }

        return null;
    }

    /// <summary>Las celdas (por renglon y columna) hasta «hastaFila» cuyo texto, normalizado, cumple.</summary>
    private static IEnumerable<(int Fila, int Columna)> Rotulos(Dictionary<(int Fila, int Columna), object?> v, Func<string, bool> prueba, int hastaFila)
    {
        foreach (var (k, x) in v.OrderBy(x => x.Key.Fila).ThenBy(x => x.Key.Columna).ToList())
        {
            if (k.Fila <= hastaFila && x is string s && prueba(Normal(s)))
            {
                yield return k;
            }
        }
    }

    /// <summary>La primera celda con algo a la derecha del rotulo (sin el «=» de las hojas de la empresa), hasta «max» columnas.</summary>
    private static (int Fila, int Columna)? ADerecha(Dictionary<(int Fila, int Columna), object?> v, (int Fila, int Columna) r, int max)
    {
        for (var c = r.Columna + 1; c <= r.Columna + max; c++)
        {
            if (v.TryGetValue((r.Fila, c), out var x) && x is not null && !(x is string s && (s.Trim().Length == 0 || s.Trim() == "=")))
            {
                return (r.Fila, c);
            }
        }

        return null;
    }

    private static string? Texto(Dictionary<(int Fila, int Columna), object?> v, (int Fila, int Columna) c) =>
        v.TryGetValue(c, out var x) ? x switch
        {
            null => null,
            string s => s,
            double d => d.ToString("R", Inv),
            ErrorExcel e => e.Texto,
            _ => Convert.ToString(x, Inv),
        } : null;

    /// <summary>La hoja a la que apunta una formula que es solo una referencia («='ESPECTRO (ER) MOC 2015'!C5»), o null.</summary>
    internal static string? HojaReferida(LibroCalculo calc, string hoja, int f, int c)
    {
        if (calc.Hoja(hoja) is not { } h || !h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) || cel.Texto is not { } t)
        {
            return null;
        }

        var m = Regex.Match(t.Trim().TrimStart('='), @"^(?:'((?:[^']|'')+)'|([^'!]+))!\$?[A-Za-z]{1,3}\$?\d+$");
        return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value.Replace("''", "'") : m.Groups[2].Value) : null;
    }

    private static bool MismaHoja(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Celda(string hoja, (int Fila, int Columna) c) => hoja + "!" + LibroConFormato.NombreColumna(c.Columna) + c.Fila.ToString(Inv);

    /// <summary>Sin acentos, en minusculas, sin espacios de mas y sin los dos puntos del final: «Zona Sísmica:» → «zona sismica».</summary>
    internal static string Normal(string s)
    {
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);

        foreach (var ch in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim().TrimEnd(':').Trim();
    }

    internal static string Numero(double v, int decimales) => v.ToString("F" + decimales.ToString(Inv), Inv);
}
