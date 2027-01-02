using System.Globalization;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS FUNCIONES DE EXCEL QUE CALCULA CADLINK
//
//  Las que usan las hojas de la empresa (IF, VLOOKUP, INDEX, MATCH, TEXT, FLOOR, ROUNDUP,
//  SUMIFS...) y las comunes de cualquier hoja de ingenieria, con las reglas de Excel:
//    - en un rango (A1:A10) SUM, MAX, MIN y AVERAGE solo cuentan los numeros; escritos
//      directo en la formula tambien cuentan VERDADERO y los textos que son numero;
//    - ROUND, ROUNDUP, FLOOR, MROUND y TEXT redondean con los decimales que se ven (en Excel
//      ROUND(2.675,2) da 2.68 aunque en binario sea 2.67499...);
//    - VLOOKUP y MATCH aproximados buscan en lo ordenado (busqueda binaria), y los exactos
//      aceptan comodines (* ?) en los textos;
//    - los criterios de COUNTIF, SUMIF y SUMIFS: «>=5», «<>», «SI», «*viga*».
//  Una funcion que no esta aqui deja la formula con el resultado que guardo Excel.
// ============================================================================

internal static class FuncionesExcel
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly Dictionary<string, Funcion> Tabla = Crear();

    public static Funcion? Buscar(string nombre) => Tabla.TryGetValue(nombre, out var f) ? f : null;

    public static IReadOnlyCollection<string> Conocidas => Tabla.Keys;

    // ------------------------------------------------------------------ argumentos

    private static bool Hay(Nodo[] a, int i) => i < a.Length && a[i] is not NFalta;

    private static object? Crudo(LibroCalculo l, Nodo[] a, int i, in Contexto c) => i < a.Length ? a[i].Evaluar(l, c) : null;

    /// <summary>El argumento como valor (un rango se vuelve su celda del mismo renglon, o matriz en una formula de matriz).</summary>
    private static object? Arg(LibroCalculo l, Nodo[] a, int i, in Contexto c) => i < a.Length ? l.Escalar(a[i].Evaluar(l, c), c) : null;

    /// <summary>El argumento como un solo valor (de una matriz, el primero).</summary>
    private static object? Uno(LibroCalculo l, Nodo[] a, int i, in Contexto c)
    {
        var v = Arg(l, a, i, c);
        return v is Matriz m ? (m.Filas > 0 && m.Columnas > 0 ? m.V[0, 0] : ErroresExcel.Valor) : v;
    }

    private static object Num(LibroCalculo l, Nodo[] a, int i, in Contexto c) => ConvExcel.Numero(Uno(l, a, i, c));

    private static object Num(LibroCalculo l, Nodo[] a, int i, in Contexto c, double siFalta) => Hay(a, i) ? Num(l, a, i, c) : siFalta;

    private static object? Txt(LibroCalculo l, Nodo[] a, int i, in Contexto c)
    {
        var v = Uno(l, a, i, c);
        return v is ErrorExcel e ? e : ConvExcel.Texto(v);
    }

    /// <summary>Una funcion de un numero.</summary>
    private static Funcion F1(Func<double, object> f) => (l, a, c) =>
    {
        if (a.Length < 1)
        {
            return ErroresExcel.Valor;
        }

        var v = Arg(l, a, 0, c);

        if (v is Matriz m)
        {
            return OperarExcel.Elemento(m, x => ConvExcel.Numero(x) is double d ? f(d) : ConvExcel.Numero(x));
        }

        return ConvExcel.Numero(v) is double n ? f(n) : ConvExcel.Numero(v);
    };

    /// <summary>Una funcion de dos numeros.</summary>
    private static Funcion F2(Func<double, double, object> f, double? segundoPorOmision = null) => (l, a, c) =>
    {
        if (a.Length < 1 || (a.Length < 2 && segundoPorOmision is null))
        {
            return ErroresExcel.Valor;
        }

        var x = Num(l, a, 0, c);

        if (x is ErrorExcel e1)
        {
            return e1;
        }

        var y = Hay(a, 1) ? Num(l, a, 1, c) : segundoPorOmision ?? 0.0;

        if (y is ErrorExcel e2)
        {
            return e2;
        }

        var r = f((double)x, (double)y);
        return r is double d && (double.IsNaN(d) || double.IsInfinity(d)) ? ErroresExcel.Num : r;
    };

    private static object Valido(double d) => double.IsNaN(d) || double.IsInfinity(d) ? ErroresExcel.Num : d;

    /// <summary>
    /// Los numeros de los argumentos como los cuentan SUM, MAX, MIN y AVERAGE: de un rango o
    /// matriz solo los numeros; escritos directo, tambien VERDADERO/FALSO y textos que son numero.
    /// </summary>
    private static ErrorExcel? Numeros(LibroCalculo l, Nodo[] a, in Contexto c, List<double> res)
    {
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] is NFalta)
            {
                res.Add(0);
                continue;
            }

            var v = a[i].Evaluar(l, c);

            if (v is Rango r)
            {
                foreach (var x in l.ValoresDe(r))
                {
                    if (x is double d)
                    {
                        res.Add(d);
                    }
                    else if (x is ErrorExcel e)
                    {
                        return e;
                    }
                }
            }
            else if (v is Matriz m)
            {
                foreach (var x in m.V)
                {
                    var y = x is Rango rr ? l.ValorCelda(rr.Hoja, rr.F1, rr.C1) : x;

                    if (y is double d)
                    {
                        res.Add(d);
                    }
                    else if (y is ErrorExcel e)
                    {
                        return e;
                    }
                }
            }
            else
            {
                switch (v)
                {
                    case double d:
                        res.Add(d);
                        break;
                    case bool b:
                        res.Add(b ? 1 : 0);
                        break;
                    case ErrorExcel e:
                        return e;
                    case string s:
                        if (ConvExcel.TextoANumero(s) is not { } n)
                        {
                            return ErroresExcel.Valor;
                        }

                        res.Add(n);
                        break;
                    case null:
                        res.Add(0);
                        break;
                }
            }
        }

        return null;
    }

    /// <summary>Todos los valores de los argumentos (rangos y matrices abiertos), para AND, OR, CONCAT, COUNTA.</summary>
    private static IEnumerable<(object? Valor, bool Directo)> Todos(LibroCalculo l, Nodo[] a, Contexto c, bool vaciosDeRango = false)
    {
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] is NFalta)
            {
                yield return (null, true);
                continue;
            }

            var v = a[i].Evaluar(l, c);

            if (v is Rango r)
            {
                if (vaciosDeRango)
                {
                    var (f2, c2) = l.Limite(r);

                    for (var f = r.F1; f <= f2; f++)
                    {
                        for (var k = r.C1; k <= c2; k++)
                        {
                            yield return (l.ValorCelda(r.Hoja, f, k), false);
                        }
                    }
                }
                else
                {
                    foreach (var x in l.ValoresDe(r))
                    {
                        yield return (x, false);
                    }
                }
            }
            else if (v is Matriz m)
            {
                foreach (var x in m.V)
                {
                    yield return (x is Rango rr ? l.ValorCelda(rr.Hoja, rr.F1, rr.C1) : x, false);
                }
            }
            else
            {
                yield return (v, true);
            }
        }
    }

    // ------------------------------------------------------------------ redondeos con decimales

    private static object Redondeo(double x, double digitos, int modo)
    {
        // modo: 0 = ROUND (mitad hacia afuera), 1 = ROUNDUP (hacia afuera), 2 = ROUNDDOWN (hacia el cero)
        var n = (int)Math.Truncate(digitos);

        try
        {
            var d = (decimal)x;
            decimal r;

            if (n >= 0)
            {
                n = Math.Min(n, 20);
                var f = Potencia(n);
                r = modo switch
                {
                    0 => Math.Round(d, Math.Min(n, 28), MidpointRounding.AwayFromZero),
                    1 => Math.Sign(d) * Math.Ceiling(Math.Abs(d) * f) / f,
                    _ => Math.Truncate(d * f) / f,
                };
            }
            else
            {
                var f = Potencia(Math.Min(-n, 27));
                r = modo switch
                {
                    0 => Math.Round(d / f, MidpointRounding.AwayFromZero) * f,
                    1 => Math.Sign(d) * Math.Ceiling(Math.Abs(d) / f) * f,
                    _ => Math.Truncate(d / f) * f,
                };
            }

            return (double)r;
        }
        catch (OverflowException)
        {
            return x;
        }
    }

    private static decimal Potencia(int n)
    {
        var r = 1m;

        for (var i = 0; i < n; i++)
        {
            r *= 10;
        }

        return r;
    }

    /// <summary>Multiplo de «paso» hacia abajo (FLOOR) o hacia arriba (CEILING), con la regla de signos de Excel.</summary>
    private static object Multiplo(double x, double paso, bool arriba)
    {
        if (x == 0)
        {
            return 0.0;
        }

        if (paso == 0)
        {
            return arriba ? 0.0 : ErroresExcel.Div0;
        }

        if (x > 0 && paso < 0)
        {
            return ErroresExcel.Num;
        }

        try
        {
            var q = (decimal)x / (decimal)paso;
            var k = arriba ? Math.Ceiling(q) : Math.Floor(q);
            return (double)(k * (decimal)paso);
        }
        catch (OverflowException)
        {
            var q = x / paso;
            return (arriba ? Math.Ceiling(q) : Math.Floor(q)) * paso;
        }
    }

    // ------------------------------------------------------------------ busquedas

    private static bool MismoTipo(object? a, object? b) => (a, b) switch
    {
        (double, double) or (string, string) or (bool, bool) => true,
        _ => false,
    };

    /// <summary>
    /// Como comparan VLOOKUP y MATCH: los numeros tal cual, sin las 15 cifras del «=» (por eso
    /// en Excel una busqueda exacta de 0.3 no encuentra 0.1+0.2); los textos sin mayusculas.
    /// </summary>
    private static int CompararBusqueda(object? v, object? x) => (v, x) switch
    {
        (double a, double b) => a.CompareTo(b),
        _ => ConvExcel.Comparar(v, x),
    };

    /// <summary>Igualdad de una busqueda exacta: mismo tipo; los textos sin mayusculas y con comodines.</summary>
    private static bool Exacto(object? v, object? x, bool comodines)
    {
        if (x is string sx)
        {
            if (v is not string sv)
            {
                return false;
            }

            return comodines && ComodinExcel.Tiene(sx) ? ComodinExcel.Coincide(sv, sx) : string.Equals(sv, sx, StringComparison.OrdinalIgnoreCase);
        }

        return MismoTipo(v, x) && CompararBusqueda(v, x) == 0;
    }

    /// <summary>
    /// La busqueda binaria de Excel (VLOOKUP aproximado, MATCH 1 y -1): el ultimo lugar con un
    /// valor menor o igual (o mayor o igual, si es descendente). Los vacios y los de otro tipo se
    /// saltan.
    /// </summary>
    private static int Ordenado(Func<int, object?> en, int n, object? x, bool descendente)
    {
        int lo = 0, hi = n - 1, res = -1;

        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            var m = mid;

            while (m >= lo && !MismoTipo(en(m), x))
            {
                m--;
            }

            if (m < lo)
            {
                // De lo a mid no hay nada comparable: se busca a la derecha.
                lo = mid + 1;
                continue;
            }

            var cmp = CompararBusqueda(en(m), x);

            if (descendente ? cmp >= 0 : cmp <= 0)
            {
                res = m;
                lo = mid + 1;
            }
            else
            {
                hi = m - 1;
            }
        }

        return res;
    }

    /// <summary>Un rango o matriz para buscar: cuantos renglones y columnas y el valor de cada lugar.</summary>
    private static (int Filas, int Columnas, Func<int, int, object?> En)? Tabla2D(LibroCalculo l, object? v, bool recortar = true)
    {
        switch (v)
        {
            case Rango r:
                var (f2, c2) = recortar ? l.Limite(r) : (r.F2, r.C2);
                return (f2 - r.F1 + 1, r.Columnas, (i, j) => l.ValorCelda(r.Hoja, r.F1 + i, r.C1 + j));
            case Matriz m:
                return (m.Filas, m.Columnas, (i, j) => i < m.Filas && j < m.Columnas ? m.V[i, j] : null);
            case ErrorExcel:
                return null;
            default:
                return (1, 1, (_, _) => v);
        }
    }

    private static object? Vlookup(LibroCalculo l, Nodo[] a, in Contexto c, bool horizontal)
    {
        if (a.Length < 3)
        {
            return ErroresExcel.Valor;
        }

        var x = Uno(l, a, 0, c);

        if (x is ErrorExcel ex)
        {
            return ex;
        }

        var tabla = Crudo(l, a, 1, c);

        if (tabla is ErrorExcel et)
        {
            return et;
        }

        if (Tabla2D(l, tabla) is not { } t)
        {
            return ErroresExcel.Valor;
        }

        var nk = ConvExcel.Entero(Uno(l, a, 2, c));

        if (nk is ErrorExcel ek)
        {
            return ek;
        }

        var k = (int)(double)nk;
        var aproximado = true;

        if (Hay(a, 3))
        {
            var lg = ConvExcel.Logico(Uno(l, a, 3, c));

            if (lg is ErrorExcel el)
            {
                return el;
            }

            aproximado = (bool)lg;
        }

        var n = horizontal ? t.Columnas : t.Filas;
        var ancho = horizontal ? t.Filas : t.Columnas;

        if (k < 1)
        {
            return ErroresExcel.Valor;
        }

        if (tabla is Rango rt && k > (horizontal ? rt.Filas : rt.Columnas))
        {
            return ErroresExcel.Ref;
        }

        if (tabla is Matriz && k > ancho)
        {
            return ErroresExcel.Ref;
        }

        object? Clave(int i) => horizontal ? t.En(0, i) : t.En(i, 0);
        int lugar;

        if (!aproximado)
        {
            lugar = -1;

            for (var i = 0; i < n; i++)
            {
                if (Exacto(Clave(i), x, comodines: true))
                {
                    lugar = i;
                    break;
                }
            }
        }
        else
        {
            lugar = Ordenado(Clave, n, x, descendente: false);
        }

        if (lugar < 0)
        {
            return ErroresExcel.NA;
        }

        var res = horizontal ? (tabla is Rango r1 ? l.ValorCelda(r1.Hoja, r1.F1 + k - 1, r1.C1 + lugar) : t.En(k - 1, lugar))
            : (tabla is Rango r2 ? l.ValorCelda(r2.Hoja, r2.F1 + lugar, r2.C1 + k - 1) : t.En(lugar, k - 1));
        return res ?? 0.0;
    }

    private static object? Match(LibroCalculo l, Nodo[] a, in Contexto c)
    {
        if (a.Length < 2)
        {
            return ErroresExcel.Valor;
        }

        var x = Uno(l, a, 0, c);

        if (x is ErrorExcel ex)
        {
            return ex;
        }

        var arr = Crudo(l, a, 1, c);

        if (arr is ErrorExcel ea)
        {
            return ea;
        }

        var tipo = 1.0;

        if (Hay(a, 2))
        {
            var nt = Num(l, a, 2, c);

            if (nt is ErrorExcel et)
            {
                return et;
            }

            tipo = (double)nt;
        }

        if (Tabla2D(l, arr) is not { } t)
        {
            return ErroresExcel.NA;
        }

        var horizontal = t.Filas == 1 && !(arr is Rango rr && rr.Filas > 1);

        if (t.Filas > 1 && t.Columnas > 1)
        {
            return ErroresExcel.NA;
        }

        var n = horizontal ? t.Columnas : t.Filas;
        object? En(int i) => horizontal ? t.En(0, i) : t.En(i, 0);
        int lugar;

        if (tipo == 0)
        {
            lugar = -1;

            for (var i = 0; i < n; i++)
            {
                if (Exacto(En(i), x, comodines: true))
                {
                    lugar = i;
                    break;
                }
            }
        }
        else
        {
            lugar = Ordenado(En, n, x, descendente: tipo < 0);
        }

        return lugar < 0 ? ErroresExcel.NA : lugar + 1.0;
    }

    private static object? Index(LibroCalculo l, Nodo[] a, in Contexto c)
    {
        if (a.Length < 1)
        {
            return ErroresExcel.Valor;
        }

        var arr = Crudo(l, a, 0, c);

        if (arr is ErrorExcel ea)
        {
            return ea;
        }

        var nf = Hay(a, 1) ? ConvExcel.Entero(Uno(l, a, 1, c)) : 0.0;

        if (nf is ErrorExcel ef)
        {
            return ef;
        }

        var nc = Hay(a, 2) ? ConvExcel.Entero(Uno(l, a, 2, c)) : (object)0.0;

        if (nc is ErrorExcel ec)
        {
            return ec;
        }

        var fi = (int)(double)nf;
        var co = (int)(double)nc;

        if (fi < 0 || co < 0)
        {
            return ErroresExcel.Valor;
        }

        switch (arr)
        {
            case Rango r:
            {
                // Un rango de un solo renglon: el primer numero es la columna.
                if (a.Length < 3 && r.Filas == 1)
                {
                    co = fi;
                    fi = 1;
                }
                else if (a.Length < 3 && r.Columnas > 1 && r.Filas > 1)
                {
                    co = 0;
                }

                if (fi > r.Filas || co > r.Columnas)
                {
                    return ErroresExcel.Ref;
                }

                if (fi == 0 && co == 0)
                {
                    return r;
                }

                if (fi == 0)
                {
                    return new Rango(r.Hoja, r.F1, r.C1 + co - 1, r.F2, r.C1 + co - 1);
                }

                if (co == 0)
                {
                    return r.Columnas == 1
                        ? new Rango(r.Hoja, r.F1 + fi - 1, r.C1, r.F1 + fi - 1, r.C1)
                        : new Rango(r.Hoja, r.F1 + fi - 1, r.C1, r.F1 + fi - 1, r.C2);
                }

                return new Rango(r.Hoja, r.F1 + fi - 1, r.C1 + co - 1, r.F1 + fi - 1, r.C1 + co - 1);
            }

            case Matriz m:
            {
                if (a.Length < 3 && m.Filas == 1)
                {
                    co = fi;
                    fi = 1;
                }
                else if (a.Length < 3 && m.Columnas == 1)
                {
                    co = 1;
                }

                if (fi == 0)
                {
                    fi = 1;
                }

                if (co == 0)
                {
                    co = 1;
                }

                return fi <= m.Filas && co <= m.Columnas ? m.V[fi - 1, co - 1] : ErroresExcel.Ref;
            }

            default:
                return (fi is 0 or 1) && (co is 0 or 1) ? arr : ErroresExcel.Ref;
        }
    }

    // ------------------------------------------------------------------ criterios

    /// <summary>Lo que cumple un criterio de COUNTIF/SUMIF: «5», «>=5», «<>», «SI», «*viga*».</summary>
    private static Func<object?, bool> Criterio(object? crit)
    {
        switch (crit)
        {
            case double d:
                return v => (v is double x && ConvExcel.CompararNumeros(x, d) == 0) || (v is string s && ConvExcel.TextoANumero(s) is { } n && ConvExcel.CompararNumeros(n, d) == 0);
            case bool b:
                return v => v is bool x && x == b;
            case ErrorExcel e:
                return v => v is ErrorExcel x && x.Texto == e.Texto;
            case null:
                return v => v is null || v is string { Length: 0 };
        }

        var t = ConvExcel.Texto(crit);
        var op = "=";

        foreach (var o in new[] { "<=", ">=", "<>", "<", ">", "=" })
        {
            if (t.StartsWith(o, StringComparison.Ordinal))
            {
                op = o;
                t = t[o.Length..];
                break;
            }
        }

        if (t.Length == 0)
        {
            return op switch
            {
                "=" => v => v is null || v is string { Length: 0 },
                "<>" => v => !(v is null || v is string { Length: 0 }),
                _ => _ => false,
            };
        }

        if (ConvExcel.TextoANumero(t) is { } num)
        {
            return op switch
            {
                "=" => v => (v is double x && ConvExcel.CompararNumeros(x, num) == 0) || (v is string s && ConvExcel.TextoANumero(s) is { } n && ConvExcel.CompararNumeros(n, num) == 0),
                "<>" => v => !((v is double x && ConvExcel.CompararNumeros(x, num) == 0) || (v is string s && ConvExcel.TextoANumero(s) is { } n && ConvExcel.CompararNumeros(n, num) == 0)),
                "<" => v => v is double x && ConvExcel.CompararNumeros(x, num) < 0,
                ">" => v => v is double x && ConvExcel.CompararNumeros(x, num) > 0,
                "<=" => v => v is double x && ConvExcel.CompararNumeros(x, num) <= 0,
                _ => v => v is double x && ConvExcel.CompararNumeros(x, num) >= 0,
            };
        }

        var mayus = t.ToUpperInvariant();

        if (mayus is "TRUE" or "FALSE" or "VERDADERO" or "FALSO")
        {
            var b = mayus is "TRUE" or "VERDADERO";
            return op == "<>" ? v => !(v is bool x && x == b) : v => v is bool x && x == b;
        }

        var comodin = ComodinExcel.Tiene(t);
        bool Igual(object? v) => v is string s && (comodin ? ComodinExcel.Coincide(s, t) : string.Equals(s, t, StringComparison.OrdinalIgnoreCase));

        return op switch
        {
            "=" => Igual,
            "<>" => v => !Igual(v),
            "<" => v => v is string s && ConvExcel.CompararTextos(s, t) < 0,
            ">" => v => v is string s && ConvExcel.CompararTextos(s, t) > 0,
            "<=" => v => v is string s && ConvExcel.CompararTextos(s, t) <= 0,
            _ => v => v is string s && ConvExcel.CompararTextos(s, t) >= 0,
        };
    }

    /// <summary>Los lugares (renglon, columna desde 0) de un rango que cumplen todos los criterios.</summary>
    private static IEnumerable<(int I, int J)> QueCumplen(LibroCalculo l, IReadOnlyList<(object? Rango, Func<object?, bool> Cumple)> criterios, int filas, int columnas)
    {
        var tablas = criterios.Select(x => (T: Tabla2D(l, x.Rango, recortar: false), x.Cumple)).ToList();

        for (var i = 0; i < filas; i++)
        {
            for (var j = 0; j < columnas; j++)
            {
                var ok = true;

                foreach (var (t, cumple) in tablas)
                {
                    if (t is not { } tt || !cumple(i < tt.Filas && j < tt.Columnas ? tt.En(i, j) : null))
                    {
                        ok = false;
                        break;
                    }
                }

                if (ok)
                {
                    yield return (i, j);
                }
            }
        }
    }

    /// <summary>Renglones y columnas a recorrer: lo del rango que tiene datos.</summary>
    private static (int Filas, int Columnas) Tamano(LibroCalculo l, object? v) => v switch
    {
        Rango r => (l.Limite(r).F2 - r.F1 + 1, r.Columnas),
        Matriz m => (m.Filas, m.Columnas),
        _ => (1, 1),
    };

    private static object? Countif(LibroCalculo l, Nodo[] a, in Contexto c)
    {
        if (a.Length < 2)
        {
            return ErroresExcel.Valor;
        }

        var rango = Crudo(l, a, 0, c);

        if (rango is ErrorExcel e)
        {
            return e;
        }

        var cumple = Criterio(Uno(l, a, 1, c));

        if (rango is Rango r)
        {
            var cuenta = 0.0;
            var llenas = 0L;

            foreach (var v in l.ValoresDe(r))
            {
                llenas++;

                if (cumple(v))
                {
                    cuenta++;
                }
            }

            // Los vacios tambien cuentan si el criterio los acepta («»).
            if (cumple(null))
            {
                cuenta += ((long)r.Filas * r.Columnas) - llenas;
            }

            return cuenta;
        }

        var (filas, cols) = Tamano(l, rango);
        return (double)QueCumplen(l, new[] { (rango, cumple) }, filas, cols).Count();
    }

    /// <summary>SUMIFS, COUNTIFS, AVERAGEIFS, MAXIFS, MINIFS y SUMIF/AVERAGEIF: sobre los lugares que cumplen.</summary>
    private static object? ConCriterios(LibroCalculo l, Nodo[] a, in Contexto c, bool sumaPrimero, bool soloUno, string que)
    {
        object? suma = null;
        var criterios = new List<(object? Rango, Func<object?, bool> Cumple)>();

        if (soloUno)
        {
            // SUMIF(rango, criterio, [rango_suma]) / AVERAGEIF
            if (a.Length < 2)
            {
                return ErroresExcel.Valor;
            }

            var r0 = Crudo(l, a, 0, c);

            if (r0 is ErrorExcel e0)
            {
                return e0;
            }

            criterios.Add((r0, Criterio(Uno(l, a, 1, c))));
            suma = Hay(a, 2) ? Crudo(l, a, 2, c) : r0;

            // El rango de suma toma el tamaño del de criterios, desde su esquina.
            if (suma is Rango rs && r0 is Rango rc)
            {
                suma = new Rango(rs.Hoja, rs.F1, rs.C1, rs.F1 + rc.Filas - 1, rs.C1 + rc.Columnas - 1);
            }
        }
        else
        {
            var i0 = 0;

            if (sumaPrimero)
            {
                suma = Crudo(l, a, 0, c);
                i0 = 1;
            }

            for (var i = i0; i + 1 < a.Length; i += 2)
            {
                var r = Crudo(l, a, i, c);

                if (r is ErrorExcel e)
                {
                    return e;
                }

                criterios.Add((r, Criterio(Uno(l, a, i + 1, c))));
            }

            if (criterios.Count == 0)
            {
                return ErroresExcel.Valor;
            }

            suma ??= criterios[0].Rango;
        }

        if (suma is ErrorExcel es)
        {
            return es;
        }

        var (filas, cols) = Tamano(l, criterios[0].Rango);

        // Si algun criterio acepta vacios hay que recorrer todo el rango, no solo lo que tiene datos.
        if (criterios.Any(x => x.Cumple(null)) && criterios[0].Rango is Rango rTodo)
        {
            filas = rTodo.Filas;
            cols = rTodo.Columnas;
        }

        var t = Tabla2D(l, suma, recortar: false);
        var n = 0;
        var total = 0.0;
        double? max = null;
        double? min = null;

        foreach (var (i, j) in QueCumplen(l, criterios, filas, cols))
        {
            n++;

            if (t is { } tt && i < tt.Filas && j < tt.Columnas)
            {
                var v = tt.En(i, j);

                if (v is ErrorExcel ev && que != "COUNT")
                {
                    return ev;
                }

                if (v is double d)
                {
                    total += d;
                    max = max is null ? d : Math.Max(max.Value, d);
                    min = min is null ? d : Math.Min(min.Value, d);
                }
            }
        }

        return que switch
        {
            "COUNT" => (double)n,
            "AVERAGE" => n == 0 ? ErroresExcel.Div0 : total / n,
            "MAX" => max ?? 0.0,
            "MIN" => min ?? 0.0,
            _ => total,
        };
    }

    // ------------------------------------------------------------------ textos

    private static object? Texto(LibroCalculo l, Nodo[] a, in Contexto c)
    {
        if (a.Length < 2)
        {
            return ErroresExcel.Valor;
        }

        var v = Uno(l, a, 0, c);

        if (v is ErrorExcel e)
        {
            return e;
        }

        var f = Txt(l, a, 1, c);

        if (f is ErrorExcel ef)
        {
            return ef;
        }

        var formato = (string)f!;

        if (v is string s)
        {
            if (ConvExcel.TextoANumero(s) is { } n)
            {
                v = n;
            }
            else
            {
                return formato.Contains('@') ? formato.Replace("@", s) : s;
            }
        }

        if (v is bool b)
        {
            return b ? "VERDADERO" : "FALSO";
        }

        return FormatearComoExcel(ConvExcel.Numero(v) is double d ? d : 0, formato);
    }

    /// <summary>TEXT(x, formato): redondea con los decimales que se ven (como Excel) y aplica el formato.</summary>
    internal static string FormatearComoExcel(double x, string formato)
    {
        var seccion = formato.Split(';')[0];

        if (seccion.Contains("?/", StringComparison.Ordinal) || seccion.Contains("#/", StringComparison.Ordinal) || System.Text.RegularExpressions.Regex.IsMatch(seccion, @"\?\s*/|/\s*\?"))
        {
            return Fraccion(x, seccion);
        }

        // Los decimales que se ven: los 0 y # despues del punto (sin lo que va entre comillas).
        var limpio = System.Text.RegularExpressions.Regex.Replace(seccion, "\"[^\"]*\"|\\\\.|\\[[^\\]]*\\]", string.Empty);
        var punto = limpio.IndexOf('.');
        var decimales = 0;

        if (punto >= 0)
        {
            for (var i = punto + 1; i < limpio.Length && limpio[i] is '0' or '#' or '?'; i++)
            {
                decimales++;
            }
        }

        var porciento = limpio.Contains('%');
        var cientifico = limpio.Contains('E') || limpio.Contains('e');

        if (!cientifico && !limpio.Equals("General", StringComparison.OrdinalIgnoreCase))
        {
            var y = porciento ? x * 100 : x;

            if (Redondeo(y, decimales, 0) is double r)
            {
                x = porciento ? r / 100 : r;
            }
        }

        return FormatoNumero.Formatear(x, formato).Texto;
    }

    /// <summary>«# ??/??»: el entero y la fraccion mas cercana con ese tamaño de denominador.</summary>
    private static string Fraccion(double x, string seccion)
    {
        var barra = seccion.IndexOf('/');
        var den = seccion[(barra + 1)..].TrimEnd().Count(ch => ch is '?' or '#' or '0');
        var fijo = System.Text.RegularExpressions.Regex.Match(seccion[(barra + 1)..], @"\d+");
        var maxDen = den <= 0 ? 9 : (int)Math.Pow(10, Math.Min(den, 4)) - 1;
        var signo = x < 0 ? "-" : string.Empty;
        var a = Math.Abs(x);
        var conEntero = seccion[..barra].Trim().Contains(' ');
        var entero = conEntero ? Math.Floor(a) : 0;
        var resto = a - entero;
        int mejorN = 0, mejorD = 1;

        if (fijo.Success && int.TryParse(fijo.Value, NumberStyles.Integer, Inv, out var dFijo) && dFijo > 0)
        {
            mejorD = dFijo;
            mejorN = (int)Math.Round(resto * dFijo, MidpointRounding.AwayFromZero);
        }
        else
        {
            var mejorError = double.MaxValue;

            for (var d = 1; d <= maxDen; d++)
            {
                var n = (int)Math.Round(resto * d, MidpointRounding.AwayFromZero);
                var err = Math.Abs(resto - ((double)n / d));

                if (err < mejorError - 1e-12)
                {
                    mejorError = err;
                    mejorN = n;
                    mejorD = d;
                }
            }
        }

        if (mejorN == mejorD)
        {
            entero += 1;
            mejorN = 0;
        }

        var partes = new List<string>();

        if (entero > 0 || (mejorN == 0 && !conEntero))
        {
            partes.Add(entero.ToString(Inv));
        }

        if (mejorN > 0)
        {
            partes.Add($"{mejorN.ToString(Inv)}/{mejorD.ToString(Inv)}");
        }

        if (partes.Count == 0)
        {
            partes.Add("0");
        }

        return signo + string.Join(" ", partes);
    }

    private static object? Fixed(LibroCalculo l, Nodo[] a, in Contexto c)
    {
        var x = Num(l, a, 0, c);

        if (x is ErrorExcel e)
        {
            return e;
        }

        var nd = Num(l, a, 1, c, 2);

        if (nd is ErrorExcel ed)
        {
            return ed;
        }

        var sinComas = false;

        if (Hay(a, 2))
        {
            var lg = ConvExcel.Logico(Uno(l, a, 2, c));

            if (lg is ErrorExcel el)
            {
                return el;
            }

            sinComas = (bool)lg;
        }

        var d = (int)Math.Truncate((double)nd);
        var r = Redondeo((double)x, d, 0) is double rr ? rr : (double)x;
        var dec = Math.Max(0, Math.Min(d, 127));
        return r.ToString((sinComas ? "F" : "N") + dec.ToString(Inv), Inv);
    }

    private static string Recortar(string s)
    {
        var sb = new StringBuilder(s.Length);
        var espacio = false;

        foreach (var ch in s.Trim(' '))
        {
            if (ch == ' ')
            {
                if (!espacio)
                {
                    sb.Append(' ');
                }

                espacio = true;
            }
            else
            {
                sb.Append(ch);
                espacio = false;
            }
        }

        return sb.ToString();
    }

    private static object? Buscar(LibroCalculo l, Nodo[] a, in Contexto c, bool sinMayusculas)
    {
        var qq = Txt(l, a, 0, c);

        if (qq is ErrorExcel e1)
        {
            return e1;
        }

        var dd = Txt(l, a, 1, c);

        if (dd is ErrorExcel e2)
        {
            return e2;
        }

        var ni = Num(l, a, 2, c, 1);

        if (ni is ErrorExcel e3)
        {
            return e3;
        }

        var que = (string)qq!;
        var donde = (string)dd!;
        var inicio = (int)Math.Truncate((double)ni);

        if (inicio < 1 || inicio > donde.Length + 1)
        {
            return ErroresExcel.Valor;
        }

        if (que.Length == 0)
        {
            return (double)inicio;
        }

        if (sinMayusculas && ComodinExcel.Tiene(que))
        {
            // SEARCH con comodines: la primera posicion desde la que coincide.
            var patron = ComodinExcel.Expresion(que).ToString();
            var sinAnclas = patron.Substring(1, patron.Length - 2);
            var m = System.Text.RegularExpressions.Regex.Match(donde[(inicio - 1)..], sinAnclas,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
            return m.Success ? (double)(m.Index + inicio) : ErroresExcel.Valor;
        }

        var k = donde.IndexOf(que, inicio - 1, sinMayusculas ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        return k < 0 ? ErroresExcel.Valor : k + 1.0;
    }

    private static double SerialDe(DateTime d) => (d - new DateTime(1899, 12, 30)).TotalDays;

    private static DateTime FechaDe(double serial) => new DateTime(1899, 12, 30).AddDays(Math.Floor(serial));

    // ------------------------------------------------------------------ la tabla

    private static Dictionary<string, Funcion> Crear()
    {
        var t = new Dictionary<string, Funcion>(StringComparer.OrdinalIgnoreCase);

        // --- logicas
        t["IF"] = (l, a, c) =>
        {
            if (a.Length < 1)
            {
                return ErroresExcel.Valor;
            }

            var cond = Arg(l, a, 0, c);

            if (cond is Matriz mc)
            {
                // Formula de matriz: elemento por elemento.
                var si = Hay(a, 1) ? l.Escalar(Crudo(l, a, 1, c), c) : (a.Length > 1 ? 0.0 : true);
                var no = Hay(a, 2) ? l.Escalar(Crudo(l, a, 2, c), c) : (a.Length > 2 ? 0.0 : false);
                return OperarExcel.Matrices(mc, OperarExcel.Matrices(si, no, (x, y) => new object?[] { x, y }), (cc, par) =>
                {
                    var p = (object?[])par!;
                    var lg = ConvExcel.Logico(cc);
                    return lg is ErrorExcel e ? e : (bool)lg ? p[0] : p[1];
                });
            }

            var b = ConvExcel.Logico(cond);

            if (b is ErrorExcel eb)
            {
                return eb;
            }

            if ((bool)b)
            {
                return a.Length < 2 ? true : a[1] is NFalta ? 0.0 : a[1].Evaluar(l, c);
            }

            return a.Length < 3 ? false : a[2] is NFalta ? 0.0 : a[2].Evaluar(l, c);
        };
        t["IFS"] = (l, a, c) =>
        {
            for (var i = 0; i + 1 < a.Length; i += 2)
            {
                var b = ConvExcel.Logico(Uno(l, a, i, c));

                if (b is ErrorExcel e)
                {
                    return e;
                }

                if ((bool)b)
                {
                    return a[i + 1] is NFalta ? 0.0 : a[i + 1].Evaluar(l, c);
                }
            }

            return ErroresExcel.NA;
        };
        t["IFERROR"] = (l, a, c) =>
        {
            var v = Arg(l, a, 0, c);

            if (v is Matriz m)
            {
                var alt = Hay(a, 1) ? Uno(l, a, 1, c) : 0.0;
                return OperarExcel.Elemento(m, x => x is ErrorExcel ? alt : x);
            }

            return v is ErrorExcel ? (Hay(a, 1) ? a[1].Evaluar(l, c) : 0.0) : v;
        };
        t["IFNA"] = (l, a, c) =>
        {
            var v = Uno(l, a, 0, c);
            return v is ErrorExcel { Texto: "#N/A" } ? (Hay(a, 1) ? a[1].Evaluar(l, c) : 0.0) : v;
        };
        Funcion yo(bool y) => (l, a, c) =>
        {
            bool? acc = null;

            foreach (var (v, directo) in Todos(l, a, c))
            {
                bool? b = v switch
                {
                    bool x => x,
                    double d => d != 0,
                    string s when directo => ConvExcel.Logico(s) is bool bb ? bb : null,
                    _ => null,
                };

                if (v is ErrorExcel e)
                {
                    return e;
                }

                if (v is string && directo && b is null)
                {
                    return ErroresExcel.Valor;
                }

                if (b is { } bv)
                {
                    acc = acc is null ? bv : y ? acc.Value && bv : acc.Value || bv;
                }
            }

            return acc is null ? ErroresExcel.Valor : acc.Value;
        };
        t["AND"] = yo(true);
        t["OR"] = yo(false);
        t["XOR"] = (l, a, c) =>
        {
            var n = 0;

            foreach (var (v, _) in Todos(l, a, c))
            {
                if (v is ErrorExcel e)
                {
                    return e;
                }

                if (v is bool b ? b : v is double d && d != 0)
                {
                    n++;
                }
            }

            return n % 2 == 1;
        };
        t["NOT"] = (l, a, c) =>
        {
            var b = ConvExcel.Logico(Uno(l, a, 0, c));
            return b is ErrorExcel e ? e : !(bool)b;
        };
        t["TRUE"] = (_, _, _) => true;
        t["FALSE"] = (_, _, _) => false;
        t["SWITCH"] = (l, a, c) =>
        {
            var v = Uno(l, a, 0, c);

            if (v is ErrorExcel e)
            {
                return e;
            }

            var i = 1;

            for (; i + 1 < a.Length; i += 2)
            {
                var w = Uno(l, a, i, c);

                if (w is ErrorExcel ew)
                {
                    return ew;
                }

                if (ConvExcel.Comparar(v, w) == 0 && MismoTipo(v ?? 0.0, w ?? 0.0))
                {
                    return a[i + 1].Evaluar(l, c);
                }
            }

            return i < a.Length ? a[i].Evaluar(l, c) : ErroresExcel.NA;
        };

        // --- informacion
        t["ISNUMBER"] = (l, a, c) => Uno(l, a, 0, c) is double;
        t["ISTEXT"] = (l, a, c) => Uno(l, a, 0, c) is string;
        t["ISNONTEXT"] = (l, a, c) => Uno(l, a, 0, c) is not string;
        t["ISLOGICAL"] = (l, a, c) => Uno(l, a, 0, c) is bool;
        t["ISBLANK"] = (l, a, c) => Uno(l, a, 0, c) is null;
        t["ISERROR"] = (l, a, c) => Uno(l, a, 0, c) is ErrorExcel;
        t["ISERR"] = (l, a, c) => Uno(l, a, 0, c) is ErrorExcel e && e.Texto != "#N/A";
        t["ISNA"] = (l, a, c) => Uno(l, a, 0, c) is ErrorExcel { Texto: "#N/A" };
        t["ISEVEN"] = F1(d => Math.Truncate(d) % 2 == 0);
        t["ISODD"] = F1(d => Math.Abs(Math.Truncate(d) % 2) == 1);
        t["NA"] = (_, _, _) => ErroresExcel.NA;
        t["N"] = (l, a, c) =>
        {
            var v = Crudo(l, a, 0, c);

            if (v is Rango r)
            {
                v = l.ValorCelda(r.Hoja, r.F1, r.C1);
            }
            else if (v is Matriz m)
            {
                v = m.V[0, 0];
            }

            return v switch
            {
                double d => d,
                bool b => b ? 1.0 : 0.0,
                ErrorExcel e => e,
                _ => 0.0,
            };
        };

        // --- matematicas
        t["ABS"] = F1(d => Math.Abs(d));
        t["SQRT"] = F1(d => d < 0 ? ErroresExcel.Num : Math.Sqrt(d));
        t["PI"] = (_, _, _) => Math.PI;
        t["RADIANS"] = F1(d => d * Math.PI / 180);
        t["DEGREES"] = F1(d => d * 180 / Math.PI);
        t["SIN"] = F1(d => Math.Sin(d));
        t["COS"] = F1(d => Math.Cos(d));
        t["TAN"] = F1(d => Math.Tan(d));
        t["ASIN"] = F1(d => Math.Abs(d) > 1 ? ErroresExcel.Num : Math.Asin(d));
        t["ACOS"] = F1(d => Math.Abs(d) > 1 ? ErroresExcel.Num : Math.Acos(d));
        t["ATAN"] = F1(d => Math.Atan(d));
        t["ATAN2"] = F2((x, y) => x == 0 && y == 0 ? ErroresExcel.Div0 : Math.Atan2(y, x));
        t["SINH"] = F1(d => Valido(Math.Sinh(d)));
        t["COSH"] = F1(d => Valido(Math.Cosh(d)));
        t["TANH"] = F1(d => Math.Tanh(d));
        t["EXP"] = F1(d => Valido(Math.Exp(d)));
        t["LN"] = F1(d => d <= 0 ? ErroresExcel.Num : Math.Log(d));
        t["LOG10"] = F1(d => d <= 0 ? ErroresExcel.Num : Math.Log10(d));
        t["LOG"] = F2((x, b) => x <= 0 || b <= 0 || b == 1 ? (b == 1 ? ErroresExcel.Div0 : ErroresExcel.Num) : Math.Log(x) / Math.Log(b), 10);
        t["POWER"] = F2((x, y) => OperarExcel.Binario("^", x, y)!);
        t["INT"] = F1(d => Math.Floor(d));
        t["TRUNC"] = F2((x, n) => Redondeo(x, n, 2), 0);
        t["SIGN"] = F1(d => (double)Math.Sign(d));
        t["MOD"] = F2((n, d) => d == 0 ? ErroresExcel.Div0 : Valido(n - (d * Math.Floor(n / d))));
        t["QUOTIENT"] = F2((n, d) => d == 0 ? ErroresExcel.Div0 : Math.Truncate(n / d));
        t["ROUND"] = F2((x, n) => Redondeo(x, n, 0));
        t["ROUNDUP"] = F2((x, n) => Redondeo(x, n, 1));
        t["ROUNDDOWN"] = F2((x, n) => Redondeo(x, n, 2));
        t["FLOOR"] = F2((x, p) => Multiplo(x, p, arriba: false));
        t["CEILING"] = F2((x, p) => Multiplo(x, p, arriba: true));
        t["FLOOR.MATH"] = F2((x, p) => Multiplo(x, p == 0 ? 0 : x < 0 ? -Math.Abs(p) : Math.Abs(p), arriba: false), 1);
        t["CEILING.MATH"] = F2((x, p) => Multiplo(x, p == 0 ? 0 : x < 0 ? -Math.Abs(p) : Math.Abs(p), arriba: true), 1);
        t["FLOOR.PRECISE"] = t["FLOOR.MATH"];
        t["CEILING.PRECISE"] = t["CEILING.MATH"];
        t["ISO.CEILING"] = t["CEILING.MATH"];
        t["MROUND"] = F2((x, m) =>
        {
            if (m == 0)
            {
                return 0.0;
            }

            if (x != 0 && Math.Sign(x) != Math.Sign(m))
            {
                return ErroresExcel.Num;
            }

            try
            {
                return (double)(Math.Round((decimal)x / (decimal)m, MidpointRounding.AwayFromZero) * (decimal)m);
            }
            catch (OverflowException)
            {
                return Math.Round(x / m, MidpointRounding.AwayFromZero) * m;
            }
        });
        t["EVEN"] = F1(d => Math.Sign(d) * Math.Ceiling(Math.Abs(d) / 2) * 2);
        t["ODD"] = F1(d =>
        {
            var r = Math.Ceiling(Math.Abs(d));
            r = r % 2 == 0 ? r + 1 : r;
            return (d < 0 ? -1 : 1) * (r == 0 ? 1 : r);
        });
        t["FACT"] = F1(d =>
        {
            if (d < 0)
            {
                return ErroresExcel.Num;
            }

            var r = 1.0;

            for (var i = 2; i <= (int)Math.Truncate(d); i++)
            {
                r *= i;
            }

            return Valido(r);
        });

        Funcion agregado(Func<List<double>, object> f) => (l, a, c) =>
        {
            var lista = new List<double>();
            return Numeros(l, a, c, lista) is { } e ? e : f(lista);
        };
        t["SUM"] = agregado(x => x.Sum());
        t["PRODUCT"] = agregado(x => x.Count == 0 ? 0.0 : Valido(x.Aggregate(1.0, (p, y) => p * y)));
        t["SUMSQ"] = agregado(x => x.Sum(y => y * y));
        t["AVERAGE"] = agregado(x => x.Count == 0 ? ErroresExcel.Div0 : x.Average());
        t["MAX"] = agregado(x => x.Count == 0 ? 0.0 : x.Max());
        t["MIN"] = agregado(x => x.Count == 0 ? 0.0 : x.Min());
        t["MEDIAN"] = agregado(x =>
        {
            if (x.Count == 0)
            {
                return ErroresExcel.Num;
            }

            x.Sort();
            return x.Count % 2 == 1 ? x[x.Count / 2] : (x[(x.Count / 2) - 1] + x[x.Count / 2]) / 2;
        });
        t["COUNT"] = (l, a, c) =>
        {
            var n = 0.0;

            foreach (var (v, directo) in Todos(l, a, c))
            {
                if (v is double || (directo && (v is bool || (v is string s && ConvExcel.TextoANumero(s) is not null))))
                {
                    n++;
                }
            }

            return n;
        };
        t["COUNTA"] = (l, a, c) => (double)Todos(l, a, c).Count(x => x.Valor is not null);
        t["COUNTBLANK"] = (l, a, c) =>
        {
            var v = Crudo(l, a, 0, c);

            if (v is not Rango r)
            {
                return ErroresExcel.Valor;
            }

            var llenas = l.ValoresDe(r).Count(x => x is not string { Length: 0 });
            return ((double)r.Filas * r.Columnas) - llenas;
        };
        t["COUNTIF"] = (l, a, c) => Countif(l, a, c);
        t["COUNTIFS"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: false, soloUno: false, "COUNT");
        t["SUMIF"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: false, soloUno: true, "SUM");
        t["SUMIFS"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: true, soloUno: false, "SUM");
        t["AVERAGEIF"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: false, soloUno: true, "AVERAGE");
        t["AVERAGEIFS"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: true, soloUno: false, "AVERAGE");
        t["MAXIFS"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: true, soloUno: false, "MAX");
        t["MINIFS"] = (l, a, c) => ConCriterios(l, a, c, sumaPrimero: true, soloUno: false, "MIN");
        t["SUMPRODUCT"] = (l, a, c) =>
        {
            Matriz? acc = null;

            // Como en Excel, los argumentos de SUMPRODUCT se calculan como matrices aunque la
            // formula no sea de matriz: SUMPRODUCT((A1:A9>1)*ABS(B1:B9-2)) opera elemento por
            // elemento. Con el contexto de la celda, un rango dentro de una operacion se volvia la
            // celda de su mismo renglon (o #¡VALOR!) y la formula daba otra cosa que en Excel. Un
            // rango solo, como argumento, no cambia: llega como rango y se lee completo.
            var matricial = new Contexto(c.Hoja, c.Fila, c.Columna, c.DF, c.DC, true);

            for (var i = 0; i < a.Length; i++)
            {
                var v = a[i].Evaluar(l, matricial);

                if (v is ErrorExcel e)
                {
                    return e;
                }

                var m = v switch
                {
                    Rango r => l.AMatrizCompleta(r),
                    Matriz mm => mm,
                    _ => new Matriz(new[,] { { v } }),
                };

                if (acc is not null && (acc.Filas != m.Filas || acc.Columnas != m.Columnas))
                {
                    return ErroresExcel.Valor;
                }

                acc = acc is null
                    ? OperarExcel.Elemento(m, x => x is double d ? d : x is ErrorExcel ee ? ee : 0.0)
                    : (Matriz)OperarExcel.Matrices(acc, m, (x, y) => x is ErrorExcel ex ? ex : y is ErrorExcel ey ? ey : (double)x! * (y is double d ? d : 0.0))!;
            }

            if (acc is null)
            {
                return ErroresExcel.Valor;
            }

            var s = 0.0;

            foreach (var x in acc.V)
            {
                if (x is ErrorExcel e)
                {
                    return e;
                }

                s += x is double d ? d : 0;
            }

            return s;
        };
        Funcion kesimo(bool grande) => (l, a, c) =>
        {
            var lista = new List<double>();
            var v = Crudo(l, a, 0, c);

            if (v is Rango r)
            {
                foreach (var x in l.ValoresDe(r))
                {
                    if (x is ErrorExcel e)
                    {
                        return e;
                    }

                    if (x is double d)
                    {
                        lista.Add(d);
                    }
                }
            }
            else if (v is Matriz m)
            {
                lista.AddRange(m.V.Cast<object?>().OfType<double>());
            }
            else if (ConvExcel.Numero(v) is double d)
            {
                lista.Add(d);
            }

            var nk = Num(l, a, 1, c);

            if (nk is ErrorExcel ek)
            {
                return ek;
            }

            var k = (int)Math.Ceiling((double)nk);

            if (k < 1 || k > lista.Count)
            {
                return ErroresExcel.Num;
            }

            lista.Sort();
            return grande ? lista[^k] : lista[k - 1];
        };
        t["LARGE"] = kesimo(true);
        t["SMALL"] = kesimo(false);

        // --- busqueda y referencia
        t["VLOOKUP"] = (l, a, c) => Vlookup(l, a, c, horizontal: false);
        t["HLOOKUP"] = (l, a, c) => Vlookup(l, a, c, horizontal: true);
        t["MATCH"] = (l, a, c) => Match(l, a, c);
        t["INDEX"] = (l, a, c) => Index(l, a, c);
        t["CHOOSE"] = (l, a, c) =>
        {
            var n = ConvExcel.Entero(Uno(l, a, 0, c));

            if (n is ErrorExcel e)
            {
                return e;
            }

            var i = (int)(double)n;
            return i >= 1 && i < a.Length ? (a[i] is NFalta ? 0.0 : a[i].Evaluar(l, c)) : ErroresExcel.Valor;
        };
        t["LOOKUP"] = (l, a, c) =>
        {
            var x = Uno(l, a, 0, c);

            if (x is ErrorExcel ex)
            {
                return ex;
            }

            var busca = Crudo(l, a, 1, c);

            if (Tabla2D(l, busca) is not { } t1)
            {
                return ErroresExcel.NA;
            }

            var horizontal = t1.Filas == 1 && t1.Columnas > 1;
            var n = horizontal ? t1.Columnas : t1.Filas;
            var lugar = Ordenado(i => horizontal ? t1.En(0, i) : t1.En(i, 0), n, x, descendente: false);

            if (lugar < 0)
            {
                return ErroresExcel.NA;
            }

            if (!Hay(a, 2))
            {
                return horizontal ? t1.En(t1.Filas - 1, lugar) : t1.En(lugar, t1.Columnas - 1);
            }

            if (Tabla2D(l, Crudo(l, a, 2, c), recortar: false) is not { } t2)
            {
                return ErroresExcel.NA;
            }

            return t2.Filas == 1 ? t2.En(0, lugar) : t2.En(lugar, 0);
        };
        t["ROW"] = (l, a, c) => a.Length == 0 || a[0] is NFalta ? (double)c.Fila : Crudo(l, a, 0, c) is Rango r ? (double)r.F1 : ErroresExcel.Valor;
        t["COLUMN"] = (l, a, c) => a.Length == 0 || a[0] is NFalta ? (double)c.Columna : Crudo(l, a, 0, c) is Rango r ? (double)r.C1 : ErroresExcel.Valor;
        t["ROWS"] = (l, a, c) => Crudo(l, a, 0, c) switch
        {
            Rango r => (double)r.Filas,
            Matriz m => (double)m.Filas,
            ErrorExcel e => e,
            _ => 1.0,
        };
        t["COLUMNS"] = (l, a, c) => Crudo(l, a, 0, c) switch
        {
            Rango r => (double)r.Columnas,
            Matriz m => (double)m.Columnas,
            ErrorExcel e => e,
            _ => 1.0,
        };
        t["OFFSET"] = (l, a, c) =>
        {
            if (Crudo(l, a, 0, c) is not Rango r)
            {
                return ErroresExcel.Valor;
            }

            var df = Num(l, a, 1, c, 0);
            var dc = Num(l, a, 2, c, 0);

            if (df is ErrorExcel e1)
            {
                return e1;
            }

            if (dc is ErrorExcel e2)
            {
                return e2;
            }

            var alto = Num(l, a, 3, c, r.Filas);
            var ancho = Num(l, a, 4, c, r.Columnas);

            if (alto is ErrorExcel e3)
            {
                return e3;
            }

            if (ancho is ErrorExcel e4)
            {
                return e4;
            }

            var f1 = r.F1 + (int)Math.Truncate((double)df);
            var c1 = r.C1 + (int)Math.Truncate((double)dc);
            var al = (int)Math.Truncate((double)alto);
            var an = (int)Math.Truncate((double)ancho);

            if (f1 < 1 || c1 < 1 || al < 1 || an < 1)
            {
                return ErroresExcel.Ref;
            }

            return new Rango(r.Hoja, f1, c1, f1 + al - 1, c1 + an - 1);
        };
        t["INDIRECT"] = (l, a, c) =>
        {
            var tx = Txt(l, a, 0, c);

            if (tx is ErrorExcel e)
            {
                return e;
            }

            try
            {
                var n = LectorFormula.Leer((string)tx!, l);
                var v = n.Evaluar(l, new Contexto(c.Hoja, c.Fila, c.Columna, 0, 0, c.Matricial));
                return v is Rango ? v : ErroresExcel.Ref;
            }
            catch (FormulaInvalida)
            {
                return ErroresExcel.Ref;
            }
        };

        // --- textos
        t["LEN"] = (l, a, c) => Txt(l, a, 0, c) is var v && v is string s ? (double)s.Length : v;
        t["LEFT"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var n = Num(l, a, 1, c, 1);

            if (s is ErrorExcel e)
            {
                return e;
            }

            if (n is ErrorExcel en)
            {
                return en;
            }

            var k = (int)Math.Truncate((double)n);
            return k < 0 ? ErroresExcel.Valor : ((string)s!)[..Math.Min(k, ((string)s!).Length)];
        };
        t["RIGHT"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var n = Num(l, a, 1, c, 1);

            if (s is ErrorExcel e)
            {
                return e;
            }

            if (n is ErrorExcel en)
            {
                return en;
            }

            var k = (int)Math.Truncate((double)n);
            var str = (string)s!;
            return k < 0 ? ErroresExcel.Valor : str[Math.Max(0, str.Length - k)..];
        };
        t["MID"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var i = Num(l, a, 1, c);
            var n = Num(l, a, 2, c);

            if (s is ErrorExcel e)
            {
                return e;
            }

            if (i is ErrorExcel ei)
            {
                return ei;
            }

            if (n is ErrorExcel en)
            {
                return en;
            }

            var str = (string)s!;
            var ini = (int)Math.Truncate((double)i);
            var k = (int)Math.Truncate((double)n);

            if (ini < 1 || k < 0)
            {
                return ErroresExcel.Valor;
            }

            return ini > str.Length ? string.Empty : str.Substring(ini - 1, Math.Min(k, str.Length - ini + 1));
        };
        t["TRIM"] = (l, a, c) => Txt(l, a, 0, c) is string s ? Recortar(s) : Txt(l, a, 0, c);
        t["UPPER"] = (l, a, c) => Txt(l, a, 0, c) is string s ? s.ToUpperInvariant() : Txt(l, a, 0, c);
        t["LOWER"] = (l, a, c) => Txt(l, a, 0, c) is string s ? s.ToLowerInvariant() : Txt(l, a, 0, c);
        t["PROPER"] = (l, a, c) => Txt(l, a, 0, c) is string s ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()) : Txt(l, a, 0, c);
        t["SUBSTITUTE"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var viejo = Txt(l, a, 1, c);
            var nuevo = Txt(l, a, 2, c);

            if (s is ErrorExcel e1)
            {
                return e1;
            }

            if (viejo is ErrorExcel e2)
            {
                return e2;
            }

            if (nuevo is ErrorExcel e3)
            {
                return e3;
            }

            var str = (string)s!;
            var v = (string)viejo!;

            if (v.Length == 0)
            {
                return str;
            }

            if (!Hay(a, 3))
            {
                return str.Replace(v, (string)nuevo!, StringComparison.Ordinal);
            }

            var ni = Num(l, a, 3, c);

            if (ni is ErrorExcel e4)
            {
                return e4;
            }

            var cual = (int)Math.Truncate((double)ni);

            if (cual < 1)
            {
                return ErroresExcel.Valor;
            }

            var pos = -1;

            for (var k = 0; k < cual; k++)
            {
                pos = str.IndexOf(v, pos + 1, StringComparison.Ordinal);

                if (pos < 0)
                {
                    return str;
                }
            }

            return str[..pos] + (string)nuevo! + str[(pos + v.Length)..];
        };
        t["REPLACE"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var i = Num(l, a, 1, c);
            var n = Num(l, a, 2, c);
            var nuevo = Txt(l, a, 3, c);

            if (s is ErrorExcel e1)
            {
                return e1;
            }

            if (i is ErrorExcel e2)
            {
                return e2;
            }

            if (n is ErrorExcel e3)
            {
                return e3;
            }

            if (nuevo is ErrorExcel e4)
            {
                return e4;
            }

            var str = (string)s!;
            var ini = Math.Max(1, (int)(double)i) - 1;
            var k = Math.Max(0, (int)(double)n);
            ini = Math.Min(ini, str.Length);
            k = Math.Min(k, str.Length - ini);
            return str[..ini] + (string)nuevo! + str[(ini + k)..];
        };
        t["SEARCH"] = (l, a, c) => Buscar(l, a, c, sinMayusculas: true);
        t["FIND"] = (l, a, c) => Buscar(l, a, c, sinMayusculas: false);
        t["VALUE"] = (l, a, c) =>
        {
            var v = Uno(l, a, 0, c);
            return v switch
            {
                double d => d,
                null => 0.0,
                string s => ConvExcel.TextoANumero(s) is { } n ? n : ErroresExcel.Valor,
                ErrorExcel e => e,
                _ => ErroresExcel.Valor,
            };
        };
        t["NUMBERVALUE"] = t["VALUE"];
        t["CONCAT"] = (l, a, c) =>
        {
            var sb = new StringBuilder();

            foreach (var (v, _) in Todos(l, a, c, vaciosDeRango: true))
            {
                if (v is ErrorExcel e)
                {
                    return e;
                }

                sb.Append(ConvExcel.Texto(v));
            }

            return sb.ToString();
        };
        t["CONCATENATE"] = (l, a, c) =>
        {
            var sb = new StringBuilder();

            for (var i = 0; i < a.Length; i++)
            {
                var v = Uno(l, a, i, c);

                if (v is ErrorExcel e)
                {
                    return e;
                }

                sb.Append(ConvExcel.Texto(v));
            }

            return sb.ToString();
        };
        t["TEXTJOIN"] = (l, a, c) =>
        {
            var sep = Txt(l, a, 0, c);

            if (sep is ErrorExcel e0)
            {
                return e0;
            }

            var ignorar = ConvExcel.Logico(Uno(l, a, 1, c));

            if (ignorar is ErrorExcel e1)
            {
                return e1;
            }

            var partes = new List<string>();

            foreach (var (v, _) in Todos(l, a.Skip(2).ToArray(), c, vaciosDeRango: true))
            {
                if (v is ErrorExcel e)
                {
                    return e;
                }

                var s = ConvExcel.Texto(v);

                if (!(bool)ignorar || s.Length > 0)
                {
                    partes.Add(s);
                }
            }

            return string.Join((string)sep!, partes);
        };
        t["TEXT"] = (l, a, c) => Texto(l, a, c);
        t["FIXED"] = (l, a, c) => Fixed(l, a, c);
        t["REPT"] = (l, a, c) =>
        {
            var s = Txt(l, a, 0, c);
            var n = Num(l, a, 1, c);

            if (s is ErrorExcel e)
            {
                return e;
            }

            if (n is ErrorExcel en)
            {
                return en;
            }

            var k = (int)Math.Truncate((double)n);
            return k < 0 ? ErroresExcel.Valor : string.Concat(Enumerable.Repeat((string)s!, k));
        };
        t["EXACT"] = (l, a, c) =>
        {
            var x = Txt(l, a, 0, c);
            var y = Txt(l, a, 1, c);
            return x is ErrorExcel e ? e : y is ErrorExcel e2 ? e2 : string.Equals((string)x!, (string)y!, StringComparison.Ordinal);
        };
        t["CHAR"] = F1(d => d < 1 || d > 255 ? ErroresExcel.Valor : Encoding.Latin1.GetString(new[] { (byte)d }));
        t["CODE"] = (l, a, c) => Txt(l, a, 0, c) is string { Length: > 0 } s ? (double)Encoding.Latin1.GetBytes(s[..1])[0] : ErroresExcel.Valor;
        t["CLEAN"] = (l, a, c) => Txt(l, a, 0, c) is string s ? new string(s.Where(ch => ch >= 32).ToArray()) : Txt(l, a, 0, c);
        t["T"] = (l, a, c) => Uno(l, a, 0, c) is string s ? s : string.Empty;

        // --- fechas
        // Cambian sin que cambie ningun dato: la formula se vuelve a calcular con cualquier dato (LibroCalculo.Volatil).
        t["TODAY"] = (l, _, _) =>
        {
            l.Volatil();
            return Math.Floor(SerialDe(DateTime.Today));
        };
        t["NOW"] = (l, _, _) =>
        {
            l.Volatil();
            return SerialDe(DateTime.Now);
        };
        t["DATE"] = (l, a, c) =>
        {
            var y = Num(l, a, 0, c);
            var m = Num(l, a, 1, c);
            var d = Num(l, a, 2, c);

            if (y is ErrorExcel e1)
            {
                return e1;
            }

            if (m is ErrorExcel e2)
            {
                return e2;
            }

            if (d is ErrorExcel e3)
            {
                return e3;
            }

            var anio = (int)(double)y;
            anio = anio < 1900 ? anio + 1900 : anio;
            var f = new DateTime(anio, 1, 1).AddMonths((int)(double)m - 1).AddDays((int)(double)d - 1);
            return Math.Floor(SerialDe(f));
        };
        t["YEAR"] = F1(d => (double)FechaDe(d).Year);
        t["MONTH"] = F1(d => (double)FechaDe(d).Month);
        t["DAY"] = F1(d => (double)FechaDe(d).Day);

        return t;
    }
}
