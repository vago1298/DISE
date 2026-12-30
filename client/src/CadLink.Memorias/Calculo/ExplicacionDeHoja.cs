using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  «¿DE DONDE SALE?»: LO QUE LA HOJA COMO APP EXPLICA DE CADA RESULTADO
//
//  Para que la hoja se entienda sin abrir Excel, la app dice de cada resultado de donde sale, que
//  datos lo mueven y cuanto le falta a cada revision para no cumplir. Todo sale de las formulas del
//  libro, ya leidas por el calculo de CadLink (LibroCalculo), sin nada escrito para un libro:
//
//    - LA FORMULA EN PALABRAS. Cada referencia se cambia por el nombre corto de su renglon («B» de
//      «Ancho de la base (desplante), B»; «q» de «Presion de diseño, q = (Pu + FC·W)/B»), sea una
//      celda o un nombre definido que apunta a una celda (los libros NTC 2023 usan nombres como
//      cp_B). Una celda que no esta en la app (otra hoja, una columna oculta) va como «Hoja!C5».
//      Las funciones van con su nombre de Excel en español (SI, MAX, RAIZ, BUSCARV...), las de la
//      barra de formulas del Excel del usuario, y los signos como se escriben a mano: «·», «−»,
//      «≤», «≥», «≠» y «²». Una formula larga se parte: los argumentos de una funcion, uno abajo
//      del otro; una suma larga, un renglon por sumando. La pagina pone los valores de ahora en
//      los huecos (la plantilla es la misma con nombres o con valores).
//    - LO QUE MUEVE CADA DATO. Por cada celda de la app, las celdas de la app de las que depende
//      directamente o a traves de celdas que no estan en la app (las de otras hojas, las ocultas):
//      la pagina sigue esa red hacia adelante (que mueve un dato) o hacia atras (de que datos
//      depende un resultado). Una funcion que elige su rango al calcular (DESREF, INDIRECTO) cuenta
//      solo lo que se le escribe.
//    - LA D/C DE CADA REVISION. De la formula de la celda que dice CUMPLE o NO CUMPLE: la
//      comparacion que la decide («SI(q ≤ r; "CUMPLE"; "NO CUMPLE")» da q/r; «a ≥ b» da b/a; con Y,
//      la mayor; con O, la menor), con los valores de ahora. La que no compara numeros no lleva D/C.
//
//  Lo que no cambia con los datos (nombres, plantillas, la red) va con la pagina; los valores de las
//  celdas que no estan en la app y las D/C, con cada calculo (GeneradorApp.Valores). Con el libro
//  abierto en el Excel del usuario (ahi calcula Excel) no se dan valores de otras celdas ni D/C: los
//  de CadLink podrian no ser los de Excel.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>
/// Como se llama una celda de la app en la explicacion: el nombre corto, su simbolo («B», «q», «D/C»), el
/// nombre completo de su renglon, su unidad y el apartado (indice en AppDeHoja.Bloques).
/// </summary>
public sealed record NombreDeCelda(string Corto, string Nombre, string? Unidad, int Bloque)
{
    /// <summary>En una tabla, el nombre del renglon («M-1»), que va al final del nombre («L (m) · M-1»); null en los demas.</summary>
    public string? Renglon { get; init; }
}

/// <summary>
/// La formula de una celda en palabras. «Piezas»: texto (string) y huecos (int, el indice en
/// «Referencias»), con los saltos de renglon y la sangria de una formula larga. «Referencias»: el id
/// de la pagina de cada celda que usa («v18_3» de la app, «ax4» de otra hoja), con «@fila» si es de
/// otro renglon de una tabla.
/// </summary>
public sealed record FormulaEnPalabras(IReadOnlyList<object> Piezas, IReadOnlyList<string> Referencias)
{
    /// <summary>La formula como se lee con los nombres cortos (para las pruebas y los avisos).</summary>
    public string Texto(Func<string, string> nombre) =>
        string.Concat(Piezas.Select(p => p is int k ? nombre(Referencias[k]) : (string)p));
}

/// <summary>Una celda que usa una formula y que no esta en la app: su id en la pagina («ax4») y como se dice («DATOS!C5»).</summary>
public sealed record CeldaAuxiliar(string Id, string Hoja, int Fila, int Columna, string Direccion);

/// <summary>
/// Una revision de la hoja: la celda que dice CUMPLE / NO CUMPLE (o PASA, OK...), de que habla, su
/// apartado y si es un resumen de otras (el «Estado global» que cuenta las demas: no se cuenta dos veces).
/// </summary>
public sealed record RevisionDeHoja(string Id, string Etiqueta, int Bloque, bool Resumen);

public sealed class ExplicacionDeHoja
{
    /// <summary>La explicacion de una hoja sin celdas: la pagina no muestra nada nuevo.</summary>
    public static readonly ExplicacionDeHoja Vacia = new();

    private ExplicacionDeHoja()
    {
    }

    /// <summary>Por id de la pagina («v18_3»): como se llama cada celda de la app que sale en alguna explicacion.</summary>
    public IReadOnlyDictionary<string, NombreDeCelda> Nombres { get; private init; } = new Dictionary<string, NombreDeCelda>();

    /// <summary>Por id: la formula en palabras de cada celda de la app que tiene formula.</summary>
    public IReadOnlyDictionary<string, FormulaEnPalabras> Formulas { get; private init; } = new Dictionary<string, FormulaEnPalabras>();

    /// <summary>
    /// Las celdas forzadas a mano (LibroCalculo.Forzar.cs): la formula del libro que tenian, en palabras (para «escrito a
    /// mano; la fórmula era …»). No entran a la red: la celda ya no depende de lo que usaba la formula.
    /// </summary>
    public IReadOnlyDictionary<string, FormulaEnPalabras> Forzadas { get; private init; } = new Dictionary<string, FormulaEnPalabras>();

    /// <summary>Por id («ax4»): las celdas fuera de la app que usan las formulas de la app.</summary>
    public IReadOnlyDictionary<string, CeldaAuxiliar> Auxiliares { get; private init; } = new Dictionary<string, CeldaAuxiliar>();

    /// <summary>
    /// Por id: las celdas de la app de las que depende cada una, directo o a traves de celdas que no
    /// estan en la app. Lo indirecto entre celdas de la app lo sigue la pagina.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Precedentes { get; private init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Las revisiones de la hoja, en el orden de la pagina.</summary>
    public IReadOnlyList<RevisionDeHoja> Revisiones { get; private init; } = Array.Empty<RevisionDeHoja>();

    /// <summary>Lo que muestra ahora cada celda auxiliar (null: no se sabe, con el libro abierto en Excel).</summary>
    public IReadOnlyDictionary<string, string?> ValoresAuxiliares { get; private init; } = new Dictionary<string, string?>();

    /// <summary>La D/C de ahora de cada revision que compara numeros (por id).</summary>
    public IReadOnlyDictionary<string, double> Relaciones { get; private init; } = new Dictionary<string, double>();

    /// <summary>Cuanto tardo (para las pruebas de los libros grandes).</summary>
    public double Milisegundos { get; private init; }

    /// <summary>El id de una celda de la app en la pagina (el mismo de GeneradorApp).</summary>
    public static string Id(int fila, int columna) =>
        "v" + fila.ToString(CultureInfo.InvariantCulture) + "_" + columna.ToString(CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ armar

    /// <summary>
    /// La explicacion de la hoja con lo que tiene ahora el calculo. «bloques»: los de la app (sus
    /// celdas son las que se explican); «enVivo»: el libro esta abierto en el Excel del usuario (ahi
    /// calcula Excel): sin valores de otras celdas ni D/C.
    /// </summary>
    internal static ExplicacionDeHoja Leer(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf, IReadOnlyList<BloqueApp> bloques, bool enVivo)
    {
        if (calc.Hoja(hf.Nombre) is not { } hoja)
        {
            return Vacia;
        }

        var reloj = Stopwatch.StartNew();
        var celdas = CeldasDeLaApp(bloques);

        if (celdas.Count == 0)
        {
            return Vacia;
        }

        // Lo que no cambia con los datos se guarda por libro y hoja: al escribir un dato solo se vuelven
        // a sacar los valores de las celdas auxiliares y las D/C. Se saca otra vez si cambian las celdas
        // de la app (otra forma de la hoja, una formula escrita en un dato) o las formulas del libro (una macro).
        var llave = Llave(celdas);
        var huella = calc.HuellaDeFormulas();
        var guardados = Guardados.GetOrCreateValue(calc);
        Guardado? g;

        lock (guardados)
        {
            guardados.TryGetValue(hoja.Nombre, out g);
        }

        var vigente = g is not null && g.Llave == llave && ReferenceEquals(g.DeFormulas.Usadas, huella.Usadas) && g.DeFormulas.Nombres == huella.Nombres;
        var analisis = new Analisis(calc, formato, hoja, celdas, vigente ? new Dictionary<HojaCalculo, HashSet<HojaCalculo>>() : calc.HojasQueUsa());
        var (estatico, dinamico) = calc.EnPilaGrande(() =>
        {
            var e = vigente ? g!.Estatico : analisis.Estatico();
            return (e, analisis.Dinamico(e, enVivo));
        });

        if (!vigente)
        {
            lock (guardados)
            {
                guardados[hoja.Nombre] = new Guardado(llave, huella, estatico);
            }
        }

        return new ExplicacionDeHoja
        {
            Nombres = estatico.Nombres,
            Formulas = estatico.Formulas,
            Forzadas = estatico.Forzadas,
            Auxiliares = estatico.Auxiliares,
            Precedentes = estatico.Precedentes,
            Revisiones = estatico.Revisiones,
            ValoresAuxiliares = dinamico.Valores,
            Relaciones = dinamico.Relaciones,
            Milisegundos = reloj.Elapsed.TotalMilliseconds,
        };
    }

    private sealed record Guardado(ulong Llave, (object Usadas, int Nombres) DeFormulas, Estatico Estatico);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LibroCalculo, Dictionary<string, Guardado>> Guardados = new();

    /// <summary>La huella de las celdas de la app: donde esta cada una, si es dato, la formula que se escribio en ella y los nombres de los renglones.</summary>
    private static ulong Llave(Dictionary<(int Fila, int Columna), CeldaDeLaApp> celdas)
    {
        var h = 14695981039346656037UL;

        void Mezclar(ulong x)
        {
            h ^= x;
            h *= 1099511628211UL;
        }

        void Texto(string? t)
        {
            foreach (var ch in t ?? string.Empty)
            {
                Mezclar(ch);
            }

            Mezclar(0xFFFF);
        }

        foreach (var ((f, c), x) in celdas.OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
        {
            Mezclar(((ulong)(uint)f << 20) ^ (uint)c ^ (x.Campo.EsDato ? 1UL << 62 : 0));
            Mezclar((ulong)x.Bloque);

            if (x.Campo.EsDato && x.Campo.Crudo.StartsWith('='))
            {
                Texto(x.Campo.Crudo);
            }

            if (x.Renglon is { } r && x.Indice == 0)
            {
                Texto(r.Etiqueta);
                Texto(r.Unidad);
            }
        }

        return h;
    }

    /// <summary>Donde esta una celda de la app: su campo, su apartado y, si es de una tabla, la tabla, el renglon y la columna.</summary>
    private sealed record CeldaDeLaApp(CampoApp Campo, int Bloque, RenglonApp? Renglon, int Indice, TablaApp? Tabla, int FilaTabla, int ColumnaTabla);

    private static Dictionary<(int Fila, int Columna), CeldaDeLaApp> CeldasDeLaApp(IReadOnlyList<BloqueApp> bloques)
    {
        var res = new Dictionary<(int Fila, int Columna), CeldaDeLaApp>();

        for (var k = 0; k < bloques.Count; k++)
        {
            foreach (var p in bloques[k].Partes)
            {
                switch (p)
                {
                    case RenglonApp r:
                        for (var i = 0; i < r.Valores.Count; i++)
                        {
                            res.TryAdd((r.Valores[i].Fila, r.Valores[i].Columna), new CeldaDeLaApp(r.Valores[i], k, r, i, null, 0, 0));
                        }

                        break;
                    case TablaApp t:
                        // Las listas del encabezado de varios renglones (la varilla del refuerzo distribuido de
                        // MC-PB): cada una con el nombre de su columna, como un renglon («BARRA HORIZ., #»).
                        foreach (var c in t.Controles)
                        {
                            var unidad = t.Niveles!.UnidadDeLista.GetValueOrDefault(c.Columna);
                            res.TryAdd((c.Fila, c.Columna), new CeldaDeLaApp(c, k, new RenglonApp(c.Fila, t.NombreDeColumna(c.Columna), new[] { c }, unidad, null), 0, null, 0, 0));
                        }

                        for (var i = 0; i < t.Filas.Count; i++)
                        {
                            for (var j = 0; j < t.Filas[i].Count; j++)
                            {
                                if (t.Filas[i][j] is CampoApp c)
                                {
                                    res.TryAdd((c.Fila, c.Columna), new CeldaDeLaApp(c, k, null, 0, t, i, j));
                                }
                            }
                        }

                        // La revision a la derecha de una tabla con texto a la izquierda (la condicion de IRREGULARIDADES
                        // y sus pisos): como un renglon con el principio del texto de la condicion.
                        if (t.Veredicto is { } v)
                        {
                            var nombre = t.Lateral is { Length: > 70 } l ? l[..70].TrimEnd() + "…" : t.Lateral ?? string.Empty;
                            res.TryAdd((v.Fila, v.Columna), new CeldaDeLaApp(v, k, new RenglonApp(v.Fila, nombre, new[] { v }, null, null), 0, null, 0, 0));
                        }

                        break;
                }
            }
        }

        return res;
    }

    // ------------------------------------------------------------------ los nombres de las celdas

    private static readonly Regex PalabraLarga = new(@"\p{Ll}{6,}", RegexOptions.CultureInvariant);
    private static readonly Regex SignoDeCuenta = new(@"[+·*−^]|\s-\s|\(-\)|[≤≥<>]", RegexOptions.CultureInvariant);
    private static readonly Regex PrefijoDeRevision = new(@"^\s*revisi[oó]n\s*:\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PrefijoDelTexto = new(@"^\s*([^\d=]{1,12}?)\s*=\s*[-−+]?\.?\d", RegexOptions.CultureInvariant);

    // Los demas patrones, ya leidos: con Regex.Replace(texto, patron) .NET guarda solo 15 en su cache y la app usa mas (en
    // una hoja de miles de celdas, leer el patron cada vez era casi todo el tiempo).
    private static readonly Regex IgualAlFinal = new(@"\s*[=:]\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex UnidadEntreParentesis = new(@"^(.*?)\s*\(([^()]{1,10})\)\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex Espacios = new(@"\s+", RegexOptions.CultureInvariant);
    private static readonly Regex SaltoDeRenglon = new(@"\s*\n\s*", RegexOptions.CultureInvariant);
    private static readonly Regex NombreDeHojaSinComillas = new(@"^[\p{L}_][\p{L}\p{N}_.]*$", RegexOptions.CultureInvariant);

    /// <summary>
    /// El simbolo corto de un renglon y su nombre completo: «Ancho de la corona, t» → «t»; «Carga
    /// ultima, Pu = FCM·(CM + dala) + FCV·CV» → «Pu»; «n = Es/Ec» → «n»; «Ec» → «Ec». Sin simbolo,
    /// el principio del nombre («Peso de la dala» de «Peso de la dala, 2.4·bd·hd»), hasta 40 letras.
    /// </summary>
    public static (string Simbolo, string Nombre) SimboloDe(string etiqueta)
    {
        var e = IgualAlFinal.Replace(etiqueta, string.Empty).Trim();

        if (e.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var sinRevision = PrefijoDeRevision.Replace(e, string.Empty);
        var coma = UltimaComaAfuera(sinRevision);

        if (coma > 0)
        {
            var cola = sinRevision[(coma + 1)..].Trim();
            var igual = cola.IndexOf('=');
            var s = (igual > 0 ? cola[..igual] : cola).Trim();

            if (EsSimbolo(s))
            {
                return (s, e);
            }

            // Sin simbolo: el nombre hasta su formula («Vuelo de la cara inclinada = (B − t)/2, o ...»).
            var cabeza = sinRevision[..coma];
            var hasta = cabeza.IndexOf(" = ", StringComparison.Ordinal);
            return (Corto(hasta > 0 ? cabeza[..hasta] : cabeza), e);
        }

        var k = sinRevision.IndexOf(" = ", StringComparison.Ordinal);

        if (k > 0 && EsSimbolo(sinRevision[..k].Trim()))
        {
            return (sinRevision[..k].Trim(), e);
        }

        if (sinRevision.Length <= 16)
        {
            return (sinRevision, e);
        }

        var cortes = new[] { sinRevision.IndexOf(" = ", StringComparison.Ordinal), sinRevision.IndexOf(": ", StringComparison.Ordinal) }.Where(x => x > 0).ToList();
        return (Corto(cortes.Count > 0 ? sinRevision[..cortes.Min()] : sinRevision), e);
    }

    /// <summary>Un simbolo: corto, empieza con letra, sin palabras largas en minusculas ni signos de cuenta («Pu», «γm», «f'c», «As mín», «c/d»).</summary>
    private static bool EsSimbolo(string s) =>
        s.Length is > 0 and <= 14 && s.Count(ch => ch == ' ') <= 1 && char.IsLetter(s[0])
        && !PalabraLarga.IsMatch(s) && !SignoDeCuenta.IsMatch(s);

    private static string Corto(string s)
    {
        s = s.Trim();
        return s.Length <= 40 ? s : s[..38].TrimEnd() + "…";
    }

    /// <summary>La ultima coma seguida de espacio que no esta entre parentesis (no la de «1,250»), o −1.</summary>
    private static int UltimaComaAfuera(string s)
    {
        var nivel = 0;
        var res = -1;

        for (var i = 0; i < s.Length; i++)
        {
            switch (s[i])
            {
                case '(':
                case '[':
                    nivel++;
                    break;
                case ')':
                case ']':
                    nivel = Math.Max(0, nivel - 1);
                    break;
                case ',' when nivel == 0 && i + 1 < s.Length && s[i + 1] == ' ':
                    res = i;
                    break;
            }
        }

        return res;
    }

    /// <summary>La unidad de un encabezado de tabla («L (m)» → «L» y «m»).</summary>
    private static (string Simbolo, string? Unidad) DeEncabezado(string encabezado)
    {
        var ultima = IgualAlFinal.Replace(encabezado.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Length > 0) ?? string.Empty, string.Empty).Trim();
        var m = UnidadEntreParentesis.Match(ultima);
        return m.Success && m.Groups[1].Value.Length > 0 ? (m.Groups[1].Value, m.Groups[2].Value) : (ultima, null);
    }

    // ------------------------------------------------------------------ las funciones en español

    /// <summary>El nombre de cada funcion en el Excel en español (el de la barra de formulas del usuario).</summary>
    private static readonly Dictionary<string, string> EnEspanol = new(StringComparer.Ordinal)
    {
        ["ABS"] = "ABS", ["ACOS"] = "ACOS", ["AND"] = "Y", ["ASIN"] = "ASENO", ["ATAN"] = "ATAN", ["ATAN2"] = "ATAN2",
        ["AVERAGE"] = "PROMEDIO", ["AVERAGEIF"] = "PROMEDIO.SI", ["AVERAGEIFS"] = "PROMEDIO.SI.CONJUNTO",
        ["CEILING"] = "MULTIPLO.SUPERIOR", ["CEILING.MATH"] = "MULTIPLO.SUPERIOR.MAT", ["CEILING.PRECISE"] = "MULTIPLO.SUPERIOR.EXACTO",
        ["CHAR"] = "CARACTER", ["CHOOSE"] = "ELEGIR", ["CLEAN"] = "LIMPIAR", ["CODE"] = "CODIGO", ["COLUMN"] = "COLUMNA", ["COLUMNS"] = "COLUMNAS",
        ["CONCAT"] = "CONCAT", ["CONCATENATE"] = "CONCATENAR", ["COS"] = "COS", ["COSH"] = "COSH", ["COUNT"] = "CONTAR", ["COUNTA"] = "CONTARA",
        ["COUNTBLANK"] = "CONTAR.BLANCO", ["COUNTIF"] = "CONTAR.SI", ["COUNTIFS"] = "CONTAR.SI.CONJUNTO", ["DATE"] = "FECHA", ["DAY"] = "DIA",
        ["DEGREES"] = "GRADOS", ["EVEN"] = "REDONDEA.PAR", ["EXACT"] = "IGUAL", ["EXP"] = "EXP", ["FACT"] = "FACT", ["FALSE"] = "FALSO",
        ["FIND"] = "ENCONTRAR", ["FIXED"] = "DECIMAL", ["FLOOR"] = "MULTIPLO.INFERIOR", ["FLOOR.MATH"] = "MULTIPLO.INFERIOR.MAT",
        ["FLOOR.PRECISE"] = "MULTIPLO.INFERIOR.EXACTO", ["HLOOKUP"] = "BUSCARH", ["IF"] = "SI", ["IFERROR"] = "SI.ERROR", ["IFNA"] = "SI.ND",
        ["IFS"] = "SI.CONJUNTO", ["INDEX"] = "INDICE", ["INDIRECT"] = "INDIRECTO", ["INT"] = "ENTERO", ["ISBLANK"] = "ESBLANCO", ["ISERR"] = "ESERR",
        ["ISERROR"] = "ESERROR", ["ISEVEN"] = "ES.PAR", ["ISLOGICAL"] = "ESLOGICO", ["ISNA"] = "ESNOD", ["ISNONTEXT"] = "ESNOTEXTO",
        ["ISNUMBER"] = "ESNUMERO", ["ISO.CEILING"] = "MULTIPLO.SUPERIOR.ISO", ["ISODD"] = "ES.IMPAR", ["ISTEXT"] = "ESTEXTO",
        ["LARGE"] = "K.ESIMO.MAYOR", ["LEFT"] = "IZQUIERDA", ["LEN"] = "LARGO", ["LN"] = "LN", ["LOG"] = "LOG", ["LOG10"] = "LOG10",
        ["LOOKUP"] = "BUSCAR", ["LOWER"] = "MINUSC", ["MATCH"] = "COINCIDIR", ["MAX"] = "MAX", ["MAXIFS"] = "MAX.SI.CONJUNTO",
        ["MEDIAN"] = "MEDIANA", ["MID"] = "EXTRAE", ["MIN"] = "MIN", ["MINIFS"] = "MIN.SI.CONJUNTO", ["MOD"] = "RESIDUO", ["MONTH"] = "MES",
        ["MROUND"] = "REDOND.MULT", ["N"] = "N", ["NA"] = "NOD", ["NOT"] = "NO", ["NOW"] = "AHORA", ["NUMBERVALUE"] = "VALOR.NUMERO",
        ["ODD"] = "REDONDEA.IMPAR", ["OFFSET"] = "DESREF", ["OR"] = "O", ["PI"] = "PI", ["POWER"] = "POTENCIA", ["PRODUCT"] = "PRODUCTO",
        ["PROPER"] = "NOMPROPIO", ["QUOTIENT"] = "COCIENTE", ["RADIANS"] = "RADIANES", ["REPLACE"] = "REEMPLAZAR", ["REPT"] = "REPETIR",
        ["RIGHT"] = "DERECHA", ["ROUND"] = "REDONDEAR", ["ROUNDDOWN"] = "REDONDEAR.MENOS", ["ROUNDUP"] = "REDONDEAR.MAS", ["ROW"] = "FILA",
        ["ROWS"] = "FILAS", ["SEARCH"] = "HALLAR", ["SIGN"] = "SIGNO", ["SIN"] = "SENO", ["SINH"] = "SENOH", ["SMALL"] = "K.ESIMO.MENOR",
        ["SQRT"] = "RAIZ", ["SUBSTITUTE"] = "SUSTITUIR", ["SUM"] = "SUMA", ["SUMIF"] = "SUMAR.SI", ["SUMIFS"] = "SUMAR.SI.CONJUNTO",
        ["SUMPRODUCT"] = "SUMAPRODUCTO", ["SUMSQ"] = "SUMA.CUADRADOS", ["SWITCH"] = "CAMBIAR", ["T"] = "T", ["TAN"] = "TAN", ["TANH"] = "TANH",
        ["TEXT"] = "TEXTO", ["TEXTJOIN"] = "UNIRCADENAS", ["TODAY"] = "HOY", ["TRIM"] = "ESPACIOS", ["TRUE"] = "VERDADERO", ["TRUNC"] = "TRUNCAR",
        ["UPPER"] = "MAYUSC", ["VALUE"] = "VALOR", ["VLOOKUP"] = "BUSCARV", ["XOR"] = "XO", ["YEAR"] = "AÑO",
    };

    /// <summary>El nombre en español de una funcion de Excel (la que no esta en la tabla, como la escribio Excel).</summary>
    public static string FuncionEnEspanol(string nombre) => EnEspanol.TryGetValue(nombre, out var es) ? es : nombre;

    /// <summary>Los errores como los muestra el Excel en español.</summary>
    private static string ErrorEnEspanol(string texto) => texto switch
    {
        "#DIV/0!" => "#¡DIV/0!",
        "#VALUE!" => "#¡VALOR!",
        "#REF!" => "#¡REF!",
        "#NAME?" => "#¿NOMBRE?",
        "#NUM!" => "#¡NUM!",
        "#NULL!" => "#¡NULO!",
        _ => texto,
    };

    // ------------------------------------------------------------------ el analisis

    /// <summary>Lo de una hoja que no cambia con los datos (se guarda por libro y hoja: ver Leer).</summary>
    private sealed record Estatico(
        Dictionary<string, NombreDeCelda> Nombres,
        Dictionary<string, FormulaEnPalabras> Formulas,
        Dictionary<string, CeldaAuxiliar> Auxiliares,
        Dictionary<string, IReadOnlyList<string>> Precedentes,
        List<RevisionDeHoja> Revisiones,
        Dictionary<string, FormulaEnPalabras> Forzadas);

    /// <summary>Todo lo de una hoja, en el hilo de pila grande del calculo.</summary>
    private sealed class Analisis
    {
        // Lo que mide un renglon de la formula antes de partirla.
        private const int Ancho = 70;

        private readonly LibroCalculo _calc;
        private readonly LibroConFormato _formato;
        private readonly HojaCalculo _hoja;
        private readonly Dictionary<(int Fila, int Columna), CeldaDeLaApp> _celdas;

        // Las celdas de la app numeradas (para la red) y sus ids.
        private readonly Dictionary<(int Fila, int Columna), int> _indice = new();
        private readonly List<(int Fila, int Columna)> _porIndice = new();

        // Lo que ya se recorrio: la frontera de cada celda con formula fuera de la app, de cada nombre y de
        // cada rango grande (null: ninguna celda de la app), en juegos de bits de «_palabras» palabras.
        private readonly int _palabras;
        private readonly Dictionary<long, ulong[]?> _fronteras = new();
        private readonly HashSet<long> _recorriendo = new();
        private readonly Dictionary<string, ulong[]?> _fronterasDeNombre = new(StringComparer.Ordinal);
        private readonly Dictionary<(int Hoja, int F1, int C1, int F2, int C2), ulong[]?> _fronterasDeRango = new();
        private readonly Dictionary<HojaCalculo, long[]> _clavesConFormula = new();

        // Las hojas desde las que se puede volver a la de la app por sus formulas.
        private readonly HashSet<HojaCalculo> _llegan = new();

        // Las celdas auxiliares (fuera de la app) que usan las formulas, por hoja y celda.
        private readonly Dictionary<(HojaCalculo Hoja, int Fila, int Columna), CeldaAuxiliar> _auxiliares = new();

        public Analisis(LibroCalculo calc, LibroConFormato formato, HojaCalculo hoja, Dictionary<(int Fila, int Columna), CeldaDeLaApp> celdas,
            IReadOnlyDictionary<HojaCalculo, HashSet<HojaCalculo>> hojasQueUsa)
        {
            _calc = calc;
            _formato = formato;
            _hoja = hoja;
            _celdas = celdas;

            foreach (var k in celdas.Keys.OrderBy(k => k.Fila).ThenBy(k => k.Columna))
            {
                _indice[k] = _porIndice.Count;
                _porIndice.Add(k);
            }

            _palabras = Math.Max(1, (_porIndice.Count + 63) / 64);

            // Las hojas que llegan a la de la app: de la app hacia atras por «que hoja usa a cual».
            var pendientes = new Queue<HojaCalculo>();
            pendientes.Enqueue(hoja);

            while (pendientes.Count > 0)
            {
                var h = pendientes.Dequeue();

                foreach (var (otra, usa) in hojasQueUsa)
                {
                    if (!ReferenceEquals(otra, hoja) && usa.Contains(h) && _llegan.Add(otra))
                    {
                        pendientes.Enqueue(otra);
                    }
                }
            }
        }

        private static long Llave(HojaCalculo h, long clave) => ((long)(h.Indice + 1) << 40) | clave;

        /// <summary>Lo que no cambia con los datos: nombres, formulas en palabras, la red y cuales son las revisiones.</summary>
        public Estatico Estatico()
        {
            var nombres = new Dictionary<string, NombreDeCelda>(StringComparer.Ordinal);
            var formulas = new Dictionary<string, FormulaEnPalabras>(StringComparer.Ordinal);
            var precedentes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            var usados = new HashSet<(int Fila, int Columna)>();
            var arboles = new Dictionary<(int Fila, int Columna), Nodo>();

            var forzadas = new Dictionary<string, FormulaEnPalabras>(StringComparer.Ordinal);

            foreach (var pos in _porIndice)
            {
                var celda = _celdas[pos];

                if (_calc.FormulaDeCelda(_hoja, pos.Fila, pos.Columna) is not { } fc)
                {
                    // Forzada a mano: la formula del libro que tenia, solo para decirla.
                    if (_calc.FormulaForzadaDeCelda(_hoja, pos.Fila, pos.Columna) is { } ff)
                    {
                        try
                        {
                            var f = EnPalabras(ff.Arbol, ff.Contexto, celda);
                            forzadas[Id(pos.Fila, pos.Columna)] = f;
                            usados.Add(pos);

                            foreach (var r in f.Referencias)
                            {
                                if (IdACelda(r) is { } q)
                                {
                                    usados.Add(q);
                                }
                            }
                        }
                        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or InvalidCastException)
                        {
                            // Como en los resultados: una formula rara no impide lo demas.
                        }
                    }

                    continue;
                }

                arboles[pos] = fc.Arbol;
                var id = Id(pos.Fila, pos.Columna);

                try
                {
                    var f = EnPalabras(fc.Arbol, fc.Contexto, celda);
                    formulas[id] = f;

                    foreach (var r in f.Referencias)
                    {
                        if (IdACelda(r) is { } q)
                        {
                            usados.Add(q);
                        }
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or InvalidCastException)
                {
                    // Una formula rara no impide lo demas: ese resultado no se explica.
                }

                var frontera = new Juego(_palabras);
                Recorrer(fc.Arbol, fc.Contexto, frontera);
                var propio = _indice[pos];
                var lista = new List<string>();

                foreach (var x in frontera.Indices())
                {
                    if (x != propio && x < _porIndice.Count)
                    {
                        lista.Add(Id(_porIndice[x].Fila, _porIndice[x].Columna));
                        usados.Add(_porIndice[x]);
                    }
                }

                if (lista.Count > 0)
                {
                    precedentes[id] = lista;
                }

                usados.Add(pos);
            }

            // Los nombres: de las celdas que salen en alguna explicacion o en la red.
            foreach (var pos in _porIndice)
            {
                if (usados.Contains(pos))
                {
                    nombres[Id(pos.Fila, pos.Columna)] = NombreDe(_celdas[pos]);
                }
            }

            // Las revisiones: lo que dice CUMPLE / NO CUMPLE ahora, o lo que puede decirlo (su formula lo escribe).
            var esRevision = new HashSet<string>(StringComparer.Ordinal);

            foreach (var pos in _porIndice)
            {
                var c = _celdas[pos];

                if (!c.Campo.EsDato && (c.Campo.Estado.Length > 0 || (arboles.TryGetValue(pos, out var a) && DiceEstado(a))))
                {
                    esRevision.Add(Id(pos.Fila, pos.Columna));
                }
            }

            var revisiones = new List<RevisionDeHoja>();

            foreach (var pos in _porIndice)
            {
                var id = Id(pos.Fila, pos.Columna);

                if (esRevision.Contains(id))
                {
                    // Un resumen: su formula cuenta dos o mas revisiones de la app (el estado global).
                    var resumen = precedentes.TryGetValue(id, out var pr) && pr.Count(esRevision.Contains) >= 2;
                    revisiones.Add(new RevisionDeHoja(id, EtiquetaDeRevision(_celdas[pos]), _celdas[pos].Bloque, resumen));
                }
            }

            return new Estatico(nombres, formulas, _auxiliares.Values.ToDictionary(x => x.Id, StringComparer.Ordinal), precedentes, revisiones, forzadas);
        }

        /// <summary>Lo que cambia con cada calculo: los valores de las celdas auxiliares y la D/C de cada revision.</summary>
        public (Dictionary<string, string?> Valores, Dictionary<string, double> Relaciones) Dinamico(Estatico e, bool enVivo)
        {
            var valores = new Dictionary<string, string?>(StringComparer.Ordinal);
            var relaciones = new Dictionary<string, double>(StringComparer.Ordinal);

            foreach (var x in e.Auxiliares.Values)
            {
                valores[x.Id] = enVivo ? null : TextoDe(x);
            }

            if (enVivo)
            {
                return (valores, relaciones);
            }

            foreach (var r in e.Revisiones)
            {
                if (!r.Resumen && IdACelda(r.Id) is { } pos && _calc.FormulaDeCelda(_hoja, pos.Fila, pos.Columna) is { } fc
                    && Relacion(fc.Arbol, fc.Contexto) is { } dc)
                {
                    relaciones[r.Id] = Redondo(dc);
                }
            }

            return (valores, relaciones);
        }

        /// <summary>
        /// La D/C con 4 decimales; exactamente 1 solo si lo es (un minimo que se cumple justo, como
        /// f'c = 250 contra 250: la pagina no lo cuenta para la que gobierna), y si no, 0.9999 o 1.0001.
        /// </summary>
        private static double Redondo(double dc)
        {
            var r = Math.Round(dc, 4);
            return r == 1 && Math.Abs(dc - 1) > 1e-9 ? (dc < 1 ? 0.9999 : 1.0001) : r;
        }

        private static (int Fila, int Columna)? IdACelda(string id)
        {
            // «v12_3» o «v12_3@M-1»: renglon y columna de la app; «ax4» no es de la app.
            if (id.Length < 4 || id[0] != 'v')
            {
                return null;
            }

            var guion = id.IndexOf('_');
            var fin = id.IndexOf('@');
            fin = fin < 0 ? id.Length : fin;

            return guion > 1 && int.TryParse(id.AsSpan(1, guion - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var f)
                   && int.TryParse(id.AsSpan(guion + 1, fin - guion - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var c)
                ? (f, c)
                : null;
        }

        /// <summary>Lo que muestra ahora una celda auxiliar, con su formato de numero.</summary>
        public string TextoDe(CeldaAuxiliar x)
        {
            var h = x.Hoja == _hoja.Nombre ? _hoja : _calc.Hoja(x.Hoja);

            if (h is null)
            {
                return string.Empty;
            }

            var v = _calc.ValorCelda(h, x.Fila, x.Columna);
            var hf = _formato.Hoja(h.Nombre);
            var estilo = _formato.Estilos.Estilo(hf?.EstiloEn(x.Fila, x.Columna) ?? 0);
            return Espacios.Replace(TablaDeHoja.Texto(v, estilo, _formato.Fecha1904).Texto, " ").Trim();
        }

        // ---------------------------------------------------------- nombres

        private readonly Dictionary<(int Fila, int Columna), NombreDeCelda> _nombres = new();

        private NombreDeCelda NombreDe(CeldaDeLaApp c)
        {
            var pos = (c.Campo.Fila, c.Campo.Columna);

            if (!_nombres.TryGetValue(pos, out var n))
            {
                n = NombreNuevo(c);
                _nombres[pos] = n;
            }

            return n;
        }

        private NombreDeCelda NombreNuevo(CeldaDeLaApp c)
        {
            if (c.Renglon is { } r)
            {
                var etiqueta = r.Etiqueta;

                // Un valor despues del primero con su texto delante («B mayor =»): ese es su nombre.
                if (c.Indice > 0 && r.Entre is { } entre)
                {
                    var antes = r.Valores[c.Indice - 1].Columna;
                    var texto = entre.Where(e => e.Key > antes && e.Key < c.Campo.Columna).Select(e => e.Value).LastOrDefault();

                    if (texto is not null)
                    {
                        etiqueta = texto;
                    }
                }

                var (simbolo, nombre) = SimboloDe(etiqueta);

                // «D/C = 0.63» (el formato de numero dice como se llama).
                if (PrefijoDelTexto.Match(c.Campo.Texto) is { Success: true } m && EsSimbolo(m.Groups[1].Value.Trim()))
                {
                    simbolo = m.Groups[1].Value.Trim();
                }

                if (simbolo.Length == 0)
                {
                    simbolo = nombre.Length > 0 ? Corto(nombre) : LibroConFormato.NombreColumna(c.Campo.Columna) + c.Campo.Fila.ToString(CultureInfo.InvariantCulture);
                }

                var unidad = c.Indice == r.Valores.Count - 1 || r.Valores.Count == 1 ? r.Unidad : null;
                return new NombreDeCelda(simbolo, nombre.Length > 0 ? nombre : simbolo, unidad, c.Bloque);
            }

            var t = c.Tabla!;
            var encabezado = c.ColumnaTabla < t.Encabezados.Count ? t.Encabezados[c.ColumnaTabla] : string.Empty;
            var (s, u) = DeEncabezado(encabezado);

            if (s.Length == 0)
            {
                s = LibroConFormato.NombreColumna(c.Campo.Columna);
            }

            var fila = RotuloDeFila(t, c.FilaTabla, c.Campo);
            var completo = SaltoDeRenglon.Replace(encabezado, " ").Trim();
            return new NombreDeCelda(s, (completo.Length > 0 ? completo : s) + (fila.Length > 0 ? " · " + fila : string.Empty), u, c.Bloque)
            {
                Renglon = fila.Length > 0 ? fila : null,
            };
        }

        /// <summary>
        /// El nombre de un renglon de tabla: su primer texto («M-1», «Story5»); si no tiene, el primer
        /// valor de texto que no es una revision (el muro que escribio una formula, la varilla elegida).
        /// Se saca una vez por renglon («sin»: la celda que se nombra no se nombra a si misma).
        /// </summary>
        private string RotuloDeFila(TablaApp t, int i, CampoApp? sin = null)
        {
            if (!_rotulos.TryGetValue(t, out var rotulos))
            {
                rotulos = new (string, CampoApp?)?[t.Filas.Count];
                _rotulos[t] = rotulos;
            }

            if (rotulos[i] is not { } r)
            {
                r = Rotulo(t.Filas[i]);
                rotulos[i] = r;
            }

            if (!ReferenceEquals(r.Campo, sin) || sin is null)
            {
                return r.Texto;
            }

            // La celda que se nombra es la que da el nombre: el siguiente.
            return Rotulo(t.Filas[i], sin).Texto;
        }

        private readonly Dictionary<TablaApp, (string Texto, CampoApp? Campo)?[]> _rotulos = new(ReferenceEqualityComparer.Instance);

        private static (string Texto, CampoApp? Campo) Rotulo(IReadOnlyList<object?> fila, CampoApp? sin = null)
        {
            if (fila.OfType<string>().FirstOrDefault(s => s.Trim().Length > 0) is { } texto)
            {
                return (texto.Trim(), null);
            }

            foreach (var x in fila)
            {
                if (x is CampoApp c && !ReferenceEquals(c, sin) && c.Estado.Length == 0 && c.Texto.Length is > 0 and <= 24
                    && c.Texto.Any(char.IsLetter) && ConvExcel.TextoANumero(c.Texto) is null && AppDeHoja.EstadoDe(c.Texto).Length == 0)
                {
                    return (c.Texto, c);
                }
            }

            return (string.Empty, null);
        }

        private string EtiquetaDeRevision(CeldaDeLaApp c)
        {
            if (c.Renglon is { } r)
            {
                var e = IgualAlFinal.Replace(PrefijoDeRevision.Replace(r.Etiqueta, string.Empty), string.Empty).Trim();
                return e.Length > 0 ? e : c.Campo.Texto;
            }

            var t = c.Tabla!;
            var encabezado = c.ColumnaTabla < t.Encabezados.Count ? SaltoDeRenglon.Replace(t.Encabezados[c.ColumnaTabla], " ").Trim() : string.Empty;
            var fila = RotuloDeFila(t, c.FilaTabla, c.Campo);
            var que = encabezado.Length > 0 ? encabezado : "Revisión";
            return fila.Length > 0 ? que + " · " + fila : que;
        }

        // ---------------------------------------------------------- la formula en palabras

        private sealed class Salida
        {
            public readonly List<object> Piezas = new();
            public readonly List<string> Referencias = new();
            public readonly List<int> Anchos = new();
            public int Columna;

            /// <summary>Solo cuenta hasta que columna llega (para saber si cabe en un renglon, sin escribir nada).</summary>
            public bool SoloMedir;

            public void Texto(string s)
            {
                if (s.Length == 0)
                {
                    return;
                }

                if (SoloMedir)
                {
                    var k = s.LastIndexOf('\n');
                    Columna = k >= 0 ? s.Length - k - 1 : Columna + s.Length;
                    return;
                }

                if (Piezas.Count > 0 && Piezas[^1] is string antes)
                {
                    Piezas[^1] = antes + s;
                }
                else
                {
                    Piezas.Add(s);
                }

                var n = s.LastIndexOf('\n');
                Columna = n >= 0 ? s.Length - n - 1 : Columna + s.Length;
            }

            public void Hueco(string id, int ancho)
            {
                if (SoloMedir)
                {
                    Columna += ancho;
                    return;
                }

                var k = Referencias.IndexOf(id);

                if (k < 0)
                {
                    k = Referencias.Count;
                    Referencias.Add(id);
                    Anchos.Add(ancho);
                }

                Piezas.Add(k);
                Columna += ancho;
            }
        }

        private FormulaEnPalabras EnPalabras(Nodo arbol, Contexto c, CeldaDeLaApp celda)
        {
            var s = new Salida();
            Poner(s, arbol, c, celda, 0, false);
            return new FormulaEnPalabras(s.Piezas, s.Referencias);
        }

        // La precedencia de cada operador (como Excel): comparacion < & < + − < · / < ^ < % < − de un numero.
        private static int Precedencia(Nodo n) => n switch
        {
            NBinario b => b.Op switch
            {
                "=" or "<>" or "<" or ">" or "<=" or ">=" => 1,
                "&" => 2,
                "+" or "-" => 3,
                "*" or "/" => 4,
                "^" => 5,
                _ => 1,
            },
            NUnario { Op: '%' } => 6,
            NUnario => 7,
            _ => 9,
        };

        private static bool Parentesis(Nodo n, int padre, bool derecha, string? opPadre)
        {
            var p = Precedencia(n);

            if (p < padre)
            {
                return true;
            }

            // Lo que se eleva va siempre entre parentesis si es otra cuenta o lleva signo: «(−2)²», «(a^b)^c».
            if (opPadre == "^" && (n is NUnario or NBinario))
            {
                return true;
            }

            return p == padre && derecha && opPadre is "-" or "/" or "=" or "<>" or "<" or ">" or "<=" or ">=";
        }

        private static string Operador(string op) => op switch
        {
            "+" => " + ",
            "-" => " − ",
            "*" => " · ",
            "/" => " / ",
            "^" => "^",
            "&" => " & ",
            "=" => " = ",
            "<>" => " ≠ ",
            "<" => " < ",
            ">" => " > ",
            "<=" => " ≤ ",
            ">=" => " ≥ ",
            _ => " " + op + " ",
        };

        private readonly Salida _medidor = new() { SoloMedir = true };

        /// <summary>La columna en que acaba un nodo escrito en un renglon desde «desde».</summary>
        private int Medir(Nodo n, Contexto c, CeldaDeLaApp celda, int padre, bool derecha, string? opPadre, int desde)
        {
            _medidor.Columna = desde;
            Plano(_medidor, n, c, celda, padre, derecha, opPadre);
            return _medidor.Columna;
        }

        /// <summary>Escribe un nodo: en un renglon si cabe, y si no, partido (funciones y cadenas de sumas o productos).</summary>
        private void Poner(Salida s, Nodo n, Contexto c, CeldaDeLaApp celda, int padre, bool derecha, string? opPadre = null)
        {
            // En un renglon si cabe (la columna en que acaba, contando donde empieza).
            if (!SePuedePartir(n) || Medir(n, c, celda, padre, derecha, opPadre, s.Columna) <= Ancho)
            {
                Plano(s, n, c, celda, padre, derecha, opPadre);
                return;
            }

            var paren = Parentesis(n, padre, derecha, opPadre);

            if (paren)
            {
                s.Texto("(");
            }

            switch (n)
            {
                case NFuncion f:
                    s.Texto(FuncionEnEspanol(f.Nombre) + "(");
                    var sangria = s.Columna;

                    for (var i = 0; i < f.Args.Length; i++)
                    {
                        if (i > 0)
                        {
                            s.Texto(",\n" + new string(' ', sangria));
                        }

                        Poner(s, f.Args[i], c, celda, 0, false);
                    }

                    s.Texto(")");
                    break;
                case NBinario b:
                    // Una cadena larga (a + b − c, a · b / c): los operandos seguidos mientras quepan, y
                    // el que ya no cabe empieza renglon con su signo, a la altura del primero.
                    var p = Precedencia(b);
                    var (operandos, ops) = Aplanar(b);
                    var margen = s.Columna;
                    Poner(s, operandos[0], c, celda, p, false, ops[0]);

                    for (var i = 1; i < operandos.Count; i++)
                    {
                        var op = Operador(ops[i - 1]);

                        if (Medir(operandos[i], c, celda, p, true, ops[i - 1], s.Columna + op.Length) <= Ancho)
                        {
                            s.Texto(op);
                        }
                        else
                        {
                            s.Texto("\n" + new string(' ', margen) + op.TrimStart());
                        }

                        Poner(s, operandos[i], c, celda, p, true, ops[i - 1]);
                    }

                    break;
            }

            if (paren)
            {
                s.Texto(")");
            }
        }

        private static bool SePuedePartir(Nodo n) => n switch
        {
            NFuncion f => f.Args.Length >= 1,
            NBinario b => b.Op != "^",
            _ => false,
        };

        /// <summary>«a + b − c + d»: los operandos y los operadores de la misma precedencia, de izquierda a derecha.</summary>
        private static (List<Nodo> Operandos, List<string> Ops) Aplanar(NBinario b)
        {
            var p = Precedencia(b);
            var operandos = new List<Nodo>();
            var ops = new List<string>();

            void Ir(Nodo n)
            {
                if (n is NBinario x && Precedencia(x) == p && p is 2 or 3 or 4)
                {
                    Ir(x.A);
                    ops.Add(x.Op);

                    // El de la derecha con la misma precedencia (a − (b − c)) no se aplana: lleva sus parentesis.
                    operandos.Add(x.B);
                    return;
                }

                operandos.Add(n);
            }

            if (p is 2 or 3 or 4)
            {
                Ir(b.A);
                ops.Add(b.Op);
                operandos.Add(b.B);
            }
            else
            {
                operandos.Add(b.A);
                ops.Add(b.Op);
                operandos.Add(b.B);
            }

            return (operandos, ops);
        }

        /// <summary>Un nodo en un solo renglon.</summary>
        private void Plano(Salida s, Nodo n, Contexto c, CeldaDeLaApp celda, int padre, bool derecha, string? opPadre)
        {
            var paren = n is NBinario or NUnario && Parentesis(n, padre, derecha, opPadre);

            if (paren)
            {
                s.Texto("(");
            }

            switch (n)
            {
                case NConstante k:
                    s.Texto(Constante(k.V));
                    break;
                case NFalta:
                    break;
                case NMatriz m:
                    var filas = new List<string>();

                    for (var i = 0; i < m.M.Filas; i++)
                    {
                        filas.Add(string.Join(", ", Enumerable.Range(0, m.M.Columnas).Select(j => Constante(m.M.V[i, j]))));
                    }

                    s.Texto("{" + string.Join("; ", filas) + "}");
                    break;
                case NReferencia r:
                    Referencia(s, r.Evaluar(_calc, c), c, celda);
                    break;
                case NNombre nn:
                    var arbol = _calc.ArbolDeNombre(nn.Nombre, nn.Hoja ?? c.Hoja);

                    if (arbol is NReferencia rn && rn.Evaluar(_calc, new Contexto(c.Hoja, c.Fila, c.Columna, 0, 0, false)) is Rango { EsCelda: true } celdaNombre)
                    {
                        Referencia(s, celdaNombre, c, celda);
                    }
                    else
                    {
                        s.Texto(nn.Nombre);
                    }

                    break;
                case NFuncion f:
                    s.Texto(FuncionEnEspanol(f.Nombre) + "(");

                    for (var i = 0; i < f.Args.Length; i++)
                    {
                        if (i > 0)
                        {
                            s.Texto(", ");
                        }

                        Plano(s, f.Args[i], c, celda, 0, false, null);
                    }

                    s.Texto(")");
                    break;
                case NUnario u when u.Op == '%':
                    Plano(s, u.A, c, celda, 6, false, null);
                    s.Texto("%");
                    break;
                case NUnario u:
                    s.Texto(u.Op == '-' ? "−" : string.Empty);
                    Plano(s, u.A, c, celda, 7, false, null);
                    break;
                case NBinario b when b.Op == "^" && b.B is NConstante { V: double e } && (e == 2 || e == 3):
                    Plano(s, b.A, c, celda, 5, false, "^");
                    s.Texto(e == 2 ? "²" : "³");
                    break;
                case NBinario b:
                    var p = Precedencia(b);
                    Plano(s, b.A, c, celda, p, false, b.Op);
                    s.Texto(Operador(b.Op));
                    Plano(s, b.B, c, celda, p, true, b.Op);
                    break;
                case NEntre e2:
                    Plano(s, e2.A, c, celda, 9, false, null);
                    s.Texto(":");
                    Plano(s, e2.B, c, celda, 9, false, null);
                    break;
            }

            if (paren)
            {
                s.Texto(")");
            }
        }

        private static string Constante(object? v) => v switch
        {
            double d => d < 0 ? "−" + ConvExcel.NumeroATexto(-d) : ConvExcel.NumeroATexto(d),
            string t => "\"" + t + "\"",
            bool b => b ? "VERDADERO" : "FALSO",
            ErrorExcel e => ErrorEnEspanol(e.Texto),
            null => string.Empty,
            _ => ConvExcel.Texto(v),
        };

        /// <summary>Una referencia ya resuelta: un hueco si es una celda (de la app o auxiliar), su direccion si es un rango.</summary>
        private void Referencia(Salida s, object? resuelta, Contexto c, CeldaDeLaApp celda)
        {
            switch (resuelta)
            {
                case Rango { EsCelda: true } r when ReferenceEquals(r.Hoja, _hoja) && _celdas.TryGetValue((r.F1, r.C1), out var q):
                {
                    var id = Id(r.F1, r.C1);
                    var nombre = NombreDe(q);

                    // De otro renglon de la misma tabla, o de una tabla: con el nombre de su renglon.
                    if (q.Tabla is { } t && !(ReferenceEquals(celda.Tabla, t) && celda.FilaTabla == q.FilaTabla) && RotuloDeFila(t, q.FilaTabla, q.Campo) is { Length: > 0 } fila)
                    {
                        id += "@" + fila;
                    }

                    s.Hueco(id, Math.Max(nombre.Corto.Length, 4) + (id.Contains('@') ? 4 : 0));
                    break;
                }

                case Rango { EsCelda: true } r when !r.Hoja.Externa:
                {
                    var x = Auxiliar(r.Hoja, r.F1, r.C1);
                    s.Hueco(x.Id, Math.Max(x.Direccion.Length, 4));
                    break;
                }

                case Rango r:
                    s.Texto(Direccion(r.Hoja, r.F1, r.C1, r.F2, r.C2));
                    break;
                case ErrorExcel e:
                    s.Texto(ErrorEnEspanol(e.Texto));
                    break;
                default:
                    s.Texto("?");
                    break;
            }
        }

        private CeldaAuxiliar Auxiliar(HojaCalculo h, int f, int c)
        {
            if (!_auxiliares.TryGetValue((h, f, c), out var x))
            {
                x = new CeldaAuxiliar("ax" + _auxiliares.Count.ToString(CultureInfo.InvariantCulture), h.Nombre, f, c, Direccion(h, f, c, f, c));
                _auxiliares[(h, f, c)] = x;
            }

            return x;
        }

        /// <summary>«C5», «C5:C9» en la hoja de la app; «DATOS!C5» o «'HOJA 2'!A1:B5» en otra; «A:A» y «3:5» completas.</summary>
        private string Direccion(HojaCalculo h, int f1, int c1, int f2, int c2)
        {
            string Celda(int f, int c) => LibroConFormato.NombreColumna(c) + f.ToString(CultureInfo.InvariantCulture);
            string texto;

            if (f1 == 1 && f2 >= NReferencia.MaxFila)
            {
                texto = LibroConFormato.NombreColumna(c1) + ":" + LibroConFormato.NombreColumna(c2);
            }
            else if (c1 == 1 && c2 >= NReferencia.MaxColumna)
            {
                texto = f1.ToString(CultureInfo.InvariantCulture) + ":" + f2.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                texto = f1 == f2 && c1 == c2 ? Celda(f1, c1) : Celda(f1, c1) + ":" + Celda(f2, c2);
            }

            if (ReferenceEquals(h, _hoja))
            {
                return texto;
            }

            var nombre = NombreDeHojaSinComillas.IsMatch(h.Nombre) ? h.Nombre : "'" + h.Nombre.Replace("'", "''") + "'";
            return nombre + "!" + texto;
        }

        // ---------------------------------------------------------- la red: de que celdas de la app depende cada una

        /// <summary>
        /// Un juego de celdas de la app (un bit por celda) que se comparte mientras no cambie: la
        /// frontera de una celda que solo usa otra es la misma de aquella, sin copiarla. En una cadena
        /// de miles de celdas (los muros) asi casi no se copia nada.
        /// </summary>
        private sealed class Juego
        {
            private readonly int _palabras;
            private bool _propio;

            public Juego(int palabras) => _palabras = palabras;

            public ulong[]? Bits { get; private set; }

            public void Agregar(ulong[]? otro)
            {
                if (otro is null || ReferenceEquals(otro, Bits))
                {
                    return;
                }

                if (Bits is null)
                {
                    Bits = otro;
                    return;
                }

                Propio();

                for (var i = 0; i < _palabras; i++)
                {
                    Bits![i] |= otro[i];
                }
            }

            public void Agregar(int indice)
            {
                if (Bits is not null && (Bits[indice >> 6] & (1UL << (indice & 63))) != 0)
                {
                    return;
                }

                Propio();
                Bits![indice >> 6] |= 1UL << (indice & 63);
            }

            private void Propio()
            {
                if (_propio)
                {
                    return;
                }

                Bits = Bits is null ? new ulong[_palabras] : (ulong[])Bits.Clone();
                _propio = true;
            }

            public IEnumerable<int> Indices()
            {
                if (Bits is null)
                {
                    yield break;
                }

                for (var i = 0; i < Bits.Length; i++)
                {
                    var w = Bits[i];

                    while (w != 0)
                    {
                        var b = System.Numerics.BitOperations.TrailingZeroCount(w);
                        yield return (i << 6) + b;
                        w &= w - 1;
                    }
                }
            }
        }

        /// <summary>Junta en «acum» las celdas de la app de las que depende un nodo (las de fuera de la app se atraviesan).</summary>
        private void Recorrer(Nodo? n, in Contexto c, Juego acum)
        {
            switch (n)
            {
                case NReferencia r:
                    if (r.Evaluar(_calc, c) is Rango rg)
                    {
                        AgregarRango(rg, acum);
                    }

                    break;
                case NNombre nn:
                    acum.Agregar(FronteraDeNombre(nn, c));
                    break;
                case NFuncion fn:
                    foreach (var a in fn.Args)
                    {
                        Recorrer(a, c, acum);
                    }

                    break;
                case NBinario b:
                    Recorrer(b.A, c, acum);
                    Recorrer(b.B, c, acum);
                    break;
                case NUnario u:
                    Recorrer(u.A, c, acum);
                    break;
                case NEntre e:
                    Recorrer(e.A, c, acum);
                    Recorrer(e.B, c, acum);
                    break;
            }
        }

        private ulong[]? FronteraDeNombre(NNombre nn, in Contexto c)
        {
            var hoja = nn.Hoja ?? c.Hoja;
            var llave = hoja.Indice.ToString(CultureInfo.InvariantCulture) + "|" + nn.Nombre + "|" + c.Hoja.Indice.ToString(CultureInfo.InvariantCulture);

            if (_fronterasDeNombre.TryGetValue(llave, out var ya))
            {
                return ya;
            }

            // Mientras se recorre (un nombre que se usa a si mismo) no da nada.
            _fronterasDeNombre[llave] = null;
            var acum = new Juego(_palabras);

            if (_calc.ArbolDeNombre(nn.Nombre, hoja) is { } arbol)
            {
                Recorrer(arbol, new Contexto(c.Hoja, c.Fila, c.Columna, 0, 0, false), acum);
            }

            _fronterasDeNombre[llave] = acum.Bits;
            return acum.Bits;
        }

        /// <summary>Desde esa hoja se puede volver a la de la app (si no, nada de ella depende de la app y no se recorre).</summary>
        private bool Llega(HojaCalculo h) => ReferenceEquals(h, _hoja) || _llegan.Contains(h);

        private void AgregarRango(Rango rg, Juego acum)
        {
            var h = rg.Hoja;

            if (h.Externa || !Llega(h))
            {
                return;
            }

            var area = (long)(rg.F2 - rg.F1 + 1) * (rg.C2 - rg.C1 + 1);

            if (area <= 64)
            {
                for (var f = rg.F1; f <= rg.F2; f++)
                {
                    for (var col = rg.C1; col <= rg.C2; col++)
                    {
                        AgregarCelda(h, f, col, acum);
                    }
                }

                return;
            }

            var llave = (h.Indice, rg.F1, rg.C1, rg.F2, rg.C2);

            if (!_fronterasDeRango.TryGetValue(llave, out var ya))
            {
                // Mientras se recorre no da nada (un rango que se usa a si mismo, como una suma acumulada).
                _fronterasDeRango[llave] = null;
                var dentro = new Juego(_palabras);

                // Las celdas de la app que caen en el rango, y las celdas con formula del rango (se atraviesan).
                if (ReferenceEquals(h, _hoja))
                {
                    foreach (var (pos, i) in _indice)
                    {
                        if (pos.Fila >= rg.F1 && pos.Fila <= rg.F2 && pos.Columna >= rg.C1 && pos.Columna <= rg.C2)
                        {
                            dentro.Agregar(i);
                        }
                    }
                }

                var claves = ClavesConFormula(h);
                var desde = Array.BinarySearch(claves, HojaCalculo.Clave(rg.F1, 0));
                desde = desde < 0 ? ~desde : desde;
                var hasta = HojaCalculo.Clave(Math.Min(rg.F2, 1 << 20), 0x7FFF);

                for (var i = desde; i < claves.Length && claves[i] <= hasta; i++)
                {
                    var (f, col) = HojaCalculo.DeClave(claves[i]);

                    if (col >= rg.C1 && col <= rg.C2)
                    {
                        AgregarCelda(h, f, col, dentro);
                    }
                }

                ya = dentro.Bits;
                _fronterasDeRango[llave] = ya;
            }

            acum.Agregar(ya);
        }

        private long[] ClavesConFormula(HojaCalculo h)
        {
            if (!_clavesConFormula.TryGetValue(h, out var claves))
            {
                claves = h.Celdas.Where(kv => kv.Value.Formula).Select(kv => kv.Key).ToArray();
                Array.Sort(claves);
                _clavesConFormula[h] = claves;
            }

            return claves;
        }

        private void AgregarCelda(HojaCalculo h, int f, int c, Juego acum)
        {
            if (ReferenceEquals(h, _hoja) && _indice.TryGetValue((f, c), out var i))
            {
                acum.Agregar(i);
                return;
            }

            if (!Llega(h))
            {
                return;
            }

            var clave = HojaCalculo.Clave(f, c);

            if (!h.Celdas.TryGetValue(clave, out var cel) || !cel.Formula)
            {
                return;
            }

            var llave = Llave(h, clave);

            if (_fronteras.TryGetValue(llave, out var ya))
            {
                acum.Agregar(ya);
                return;
            }

            if (!_recorriendo.Add(llave))
            {
                // Una referencia circular: lo de la vuelta ya se esta juntando.
                return;
            }

            var propia = new Juego(_palabras);

            if (_calc.FormulaDeCelda(h, f, c) is { } fc)
            {
                Recorrer(fc.Arbol, fc.Contexto, propia);
            }

            _recorriendo.Remove(llave);
            _fronteras[llave] = propia.Bits;
            acum.Agregar(propia.Bits);
        }

        // ---------------------------------------------------------- las revisiones y su D/C

        /// <summary>
        /// La formula puede dar un texto de revision (CUMPLE, NO CUMPLE, PASA, OK...): como resultado,
        /// en una rama de SI o en lo que elige ELEGIR o SI.ERROR; no el criterio de un CONTAR.SI.
        /// </summary>
        private static bool DiceEstado(Nodo n) => n switch
        {
            NConstante { V: string s } => AppDeHoja.EstadoDe(s).Length > 0,
            NFuncion { Nombre: "IF" } f => f.Args.Skip(1).Any(DiceEstado),
            NFuncion { Nombre: "IFERROR" or "IFNA" } f => f.Args.Any(DiceEstado),
            NFuncion { Nombre: "CHOOSE" } f => f.Args.Skip(1).Any(DiceEstado),
            NFuncion { Nombre: "IFS" } f => f.Args.Where((_, i) => i % 2 == 1).Any(DiceEstado),
            NBinario { Op: "&" } b => DiceEstado(b.A) || DiceEstado(b.B),
            _ => false,
        };

        /// <summary>El estado que da una rama de un SI: el de su primer texto («"NO CUMPLE (" & ...» es no cumple), o vacio.</summary>
        private static string EstadoDeRama(Nodo n) => n switch
        {
            NConstante { V: string s } => AppDeHoja.EstadoDe(s),
            NBinario { Op: "&" } b => EstadoDeRama(b.A) is { Length: > 0 } e ? e : EstadoDeRama(b.B),
            _ => string.Empty,
        };

        /// <summary>
        /// La D/C de una revision: la comparacion del SI que elige entre su texto de «cumple» y el de
        /// «no cumple», con los valores de ahora. En un SI dentro de otro se sigue la rama de ahora.
        /// </summary>
        private double? Relacion(Nodo n, Contexto c)
        {
            if (n is not NFuncion { Nombre: "IF" } f || f.Args.Length < 2)
            {
                return null;
            }

            var si = f.Args[1];
            var no = f.Args.Length > 2 ? f.Args[2] : null;
            var eSi = EstadoDeRama(si);
            var eNo = no is null ? string.Empty : EstadoDeRama(no);

            // La condicion de ahora: decide la rama.
            var cond = ConvExcel.Logico(_calc.EvaluarParte(f.Args[0], c));

            if (cond is not bool ahora)
            {
                return null;
            }

            var activa = ahora ? si : no;
            var estado = ahora ? eSi : eNo;
            var otro = ahora ? eNo : eSi;

            if (estado.Length > 0 && estado != otro)
            {
                // Esta condicion decide: «pasa» es la condicion (o su contrario) que lleva a «cumple».
                var pasaSiEsVerdadera = ahora == (estado == "cumple");
                return DeCondicion(f.Args[0], c, pasaSiEsVerdadera);
            }

            return activa is null ? null : Relacion(activa, c);
        }

        /// <summary>
        /// La D/C de una condicion. «pasa»: la condicion verdadera es la que cumple. «a ≤ b» da a/b y
        /// «a ≥ b» da b/a (con a ≥ 0 y b > 0); con Y, la mayor; con O, la menor; NO la voltea.
        /// </summary>
        private double? DeCondicion(Nodo n, Contexto c, bool pasa)
        {
            switch (n)
            {
                case NBinario { Op: "<=" or "<" or ">=" or ">" } b:
                {
                    if (Numero(_calc.EvaluarParte(b.A, c)) is not { } a || Numero(_calc.EvaluarParte(b.B, c)) is not { } d)
                    {
                        return null;
                    }

                    // «a ≤ b» que pasa, o «a > b» que no pasa: a/b. Al reves: b/a.
                    var menor = b.Op is "<=" or "<";
                    var (demanda, capacidad) = menor == pasa ? (a, d) : (d, a);
                    return demanda >= 0 && capacidad > 0 && !double.IsInfinity(demanda) ? demanda / capacidad : null;
                }

                case NFuncion { Nombre: "AND" or "OR" } f:
                {
                    var todas = f.Args.Select(x => DeCondicion(x, c, pasa)).Where(x => x is not null).Select(x => x!.Value).ToList();

                    if (todas.Count == 0)
                    {
                        return null;
                    }

                    // Pasa con Y (o no pasa con O): todas tienen que cumplir, manda la mayor.
                    return (f.Nombre == "AND") == pasa ? todas.Max() : todas.Min();
                }

                case NFuncion { Nombre: "NOT", Args.Length: 1 } f:
                    return DeCondicion(f.Args[0], c, !pasa);
                default:
                    return null;
            }
        }

        private static double? Numero(object? v) => v switch
        {
            double d when !double.IsNaN(d) && !double.IsInfinity(d) => d,
            bool => null,
            string s => ConvExcel.TextoANumero(s),
            _ => null,
        };
    }
}
