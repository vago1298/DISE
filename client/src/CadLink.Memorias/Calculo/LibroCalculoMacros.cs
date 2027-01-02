using System.Globalization;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LO QUE UNA MACRO HACE CON LAS CELDAS
//
//  Una macro escribe como Excel: un valor encima de una formula la reemplaza (Escribir, el de la
//  app, no lo deja: ahi una formula del libro se calcula sola), un texto que empieza con «=» es
//  una formula, «5» es un numero, y una formula escrita en un rango de varias celdas
//  («Range("C2:C9").Formula = "=A2*B2"») se ajusta en cada renglon, como al copiarla.
//
//  Si se escribe encima de la primera celda de una formula compartida (Excel guarda una sola
//  vez la formula que se copio hacia abajo, en la primera celda), las copias se quedan sin su
//  formula: antes de escribir, cada copia recibe su propia formula (la primera desplazada), y
//  asi el archivo tambien queda bien.
//
//  El interprete de macros corre en un hilo con pila grande (como EnPila), por eso aqui se
//  calcula directo.
// ============================================================================

public sealed partial class LibroCalculo
{
    private static readonly Regex Referencias = new(
        "\"(?:[^\"]|\"\")*\"" +
        "|'(?:[^']|'')*'" +
        "|(?<![\\w.$])(?<ca>\\$?)(?<c1>[A-Za-z]{1,3}):(?<cb>\\$?)(?<c2>[A-Za-z]{1,3})(?![\\w(!])" +
        "|(?<![\\w.$])(?<fa>\\$?)(?<f1>\\d+):(?<fb>\\$?)(?<f2>\\d+)(?![\\w.(])" +
        "|(?<![\\w.$])(?<ac>\\$?)(?<col>[A-Za-z]{1,3})(?<af>\\$?)(?<fil>\\d+)(?![\\w(!.$])" +
        "|[A-Za-z_\\\\][\\w.]*",
        RegexOptions.CultureInvariant);

    private readonly List<(string Nombre, int? Hoja, string Formula)> _nombresDeMacro = new();

    /// <summary>
    /// Application.Calculation = xlCalculationManual: las formulas no se recalculan hasta Calculate. Al volver
    /// a automatico todo se vuelve a calcular cuando se pida, como en Excel: en manual una formula pudo
    /// quedarse con un resultado viejo y las que la leyeron con el suyo (y lo que lee cada una ya no basta
    /// para saber cual cambia con el dato siguiente).
    /// </summary>
    internal bool Manual
    {
        get => _manual;
        set
        {
            if (_manual && !value)
            {
                TodoCambia();
            }

            _manual = value;
        }
    }

    private bool _manual;

    /// <summary>La version del ultimo Calculate: con el calculo en manual, lo calculado antes se vuelve a calcular.</summary>
    private int _calculoManual;

    /// <summary>El formato que pusieron las macros y que todavia no se guarda (lo escribe EscritorLibro).</summary>
    internal CambiosDeFormato? FormatoPendiente { get; set; }

    /// <summary>Calculate / CalculateFull: todo se vuelve a calcular cuando se lea (tambien en manual).</summary>
    internal void Calcular()
    {
        TodoCambia();
        _calculoManual = _generacion;
    }

    /// <summary>Los nombres que definio una macro (Names.Add), para guardarlos en el libro.</summary>
    internal IReadOnlyList<(string Nombre, int? Hoja, string Formula)> NombresDeMacro => _nombresDeMacro;

    /// <summary>El valor de la celda, calculado (sin hilo aparte: el interprete ya corre con pila grande).</summary>
    internal object? ValorDirecto(HojaCalculo h, int f, int c) => ValorCelda(h, f, c);

    internal bool TieneFormula(HojaCalculo h, int f, int c) =>
        h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) && cel.Formula;

    internal bool Existe(HojaCalculo h, int f, int c) => h.Celdas.ContainsKey(HojaCalculo.Clave(f, c));

    /// <summary>La celda tiene algo (un valor o una formula, aunque de ""): lo que Excel no cuenta como vacia.</summary>
    internal bool TieneAlgo(HojaCalculo h, int f, int c) =>
        h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) && (cel.Formula || cel.Valor is not null);

    /// <summary>Las celdas con algo (valor o formula) de una hoja.</summary>
    internal IEnumerable<(int Fila, int Columna)> CeldasConAlgo(HojaCalculo h) =>
        h.Celdas.Where(kv => kv.Value.Formula || kv.Value.Valor is not null).Select(kv => HojaCalculo.DeClave(kv.Key));

    /// <summary>La formula de la celda como la ve Range.Formula («=A1*2»), o null si no tiene.</summary>
    internal string? TextoDeFormula(HojaCalculo h, int f, int c)
    {
        if (!h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) || !cel.Formula)
        {
            return null;
        }

        if (cel.Texto is { } t)
        {
            return "=" + t;
        }

        return cel.Maestra?.Texto is { } mt ? "=" + Desplazar(mt, cel.MF, cel.MC) : null;
    }

    /// <summary>Escribe un valor (null = vacia), aunque la celda tuviera formula.</summary>
    internal void PonerDesdeMacro(HojaCalculo h, int f, int c, object? valor)
    {
        Macros.ContadoresDeMacro.Contar("celdas escritas por la macro");
        Macros.ProgresoDeMacro.Celda();
        var k = HojaCalculo.Clave(f, c);
        h.Celdas.TryGetValue(k, out var vieja);

        if (vieja is null && valor is null)
        {
            return;
        }

        if (vieja is { Formula: false, Matricial: false } && !EsMaestra(h, vieja) && Iguales(vieja.Valor, valor) && (vieja.Valor is null) == (valor is null))
        {
            return;
        }

        // Encima de una formula del libro que se puede forzar (o ya forzada), la formula se guarda como al
        // escribir a mano (LibroCalculo.Forzar.cs): asi se puede volver a «automatico».
        var delLibro = vieja?.DelLibro
                       ?? (vieja is { Formula: true } && (!vieja.Editada || vieja.Automatica) && SePuedeForzar(h, k, vieja) ? TextoDeFormula(h, f, c)?[1..] : null);
        SoltarCopias(h, vieja);
        var cel = new Celda { Valor = valor, Guardado = vieja?.Guardado, Editada = true, DelLibro = delLibro };
        h.Celdas[k] = cel;
        h.MaxFila = Math.Max(h.MaxFila, f);
        h.MaxColumna = Math.Max(h.MaxColumna, c);

        if (vieja?.Formula == true)
        {
            // Si se guardo la formula, lo que usa sigue contando como dato (CeldasUsadas): basta otra huella.
            if (delLibro is not null)
            {
                FormulasCambiaron();
            }
            else
            {
                _usadas = null;
            }
        }

        TodoCambia();
        _cambiosSinGuardar = true;
    }

    /// <summary>Escribe una formula («=...» sin el igual). Devuelve el error si no se entiende.</summary>
    internal string? PonerFormulaDesdeMacro(HojaCalculo h, int f, int c, string formula)
    {
        try
        {
            LectorFormula.Leer(formula, this);
        }
        catch (FormulaInvalida ex)
        {
            return ex.Message;
        }

        var k = HojaCalculo.Clave(f, c);
        h.Celdas.TryGetValue(k, out var vieja);

        // La formula del libro de una celda forzada la deja otra vez en «automatico»; otra formula la deja
        // forzada (con la del libro guardada). La misma formula del libro que ya tenia (DevolverElArmado de
        // CadLinkTrabes.bas) sigue siendo del libro, no una escrita.
        var delLibro = vieja?.DelLibro;
        var automatica = delLibro is not null
            ? EsLaFormula("=" + formula, delLibro)
            : vieja is { Formula: true } && (!vieja.Editada || vieja.Automatica) && TextoDeFormula(h, f, c) is { } antes && EsLaFormula("=" + formula, antes[1..]);
        SoltarCopias(h, vieja);
        h.Celdas[k] = new Celda
        {
            Formula = true, Texto = formula, Generacion = -1, Guardado = vieja?.Guardado, Editada = true, Valor = vieja?.Valor,
            DelLibro = automatica ? null : delLibro, Automatica = automatica,
        };
        h.MaxFila = Math.Max(h.MaxFila, f);
        h.MaxColumna = Math.Max(h.MaxColumna, c);
        _usadas = null;
        TodoCambia();
        _cambiosSinGuardar = true;
        return null;
    }

    private bool EsMaestra(HojaCalculo h, Celda cel) => cel.Formula && cel.Texto is not null && Copias(h).ContainsKey(cel);

    private static Dictionary<Celda, List<long>> Copias(HojaCalculo h)
    {
        if (h.Hijas is { } ya)
        {
            return ya;
        }

        var d = new Dictionary<Celda, List<long>>(ReferenceEqualityComparer.Instance);

        foreach (var (k, cel) in h.Celdas)
        {
            if (cel.Maestra is { } m)
            {
                if (!d.TryGetValue(m, out var l))
                {
                    d[m] = l = new List<long>();
                }

                l.Add(k);
            }
        }

        h.Hijas = d;
        return d;
    }

    /// <summary>Antes de escribir encima de la primera celda de una formula compartida: cada copia con su formula.</summary>
    private void SoltarCopias(HojaCalculo h, Celda? cel)
    {
        if (cel is null || !cel.Formula || cel.Texto is null || !Copias(h).Remove(cel, out var hijas))
        {
            return;
        }

        foreach (var k in hijas)
        {
            if (h.Celdas.TryGetValue(k, out var hija) && ReferenceEquals(hija.Maestra, cel))
            {
                hija.Texto = Desplazar(cel.Texto, hija.MF, hija.MC);
                hija.Maestra = null;
                hija.Arbol = null;
                hija.Preparada = false;
                hija.Fija = false;
                hija.Editada = true;
                hija.Generacion = -1;
            }
        }
    }

    /// <summary>Calcula una formula escrita (Application.Evaluate, WorksheetFunction) como si estuviera en esa celda.</summary>
    internal object? EvaluarFormula(string formula, HojaCalculo h, int f = 1, int c = 1)
    {
        var t = formula.Trim();

        if (t.StartsWith('='))
        {
            t = t[1..];
        }

        Nodo arbol;

        try
        {
            arbol = LectorFormula.Leer(t, this);
        }
        catch (FormulaInvalida)
        {
            return ErroresExcel.Nombre;
        }

        var ctx = new Contexto(h, f, c, 0, 0, true);
        var v = arbol.Evaluar(this, ctx);

        return v switch
        {
            Rango r when r.F1 == r.F2 && r.C1 == r.C2 => ValorCelda(r.Hoja, r.F1, r.C1),
            Rango r => AMatriz(r),
            _ => v,
        };
    }

    /// <summary>La formula de un nombre definido (el de la hoja primero), o null.</summary>
    internal string? FormulaDeNombre(string nombre, HojaCalculo? hoja)
    {
        if (hoja is not null && _nombresLocales.TryGetValue((hoja.Indice, nombre), out var l))
        {
            return l;
        }

        if (hoja is not null && _nombresLocalesSinMayusculas.TryGetValue((hoja.Indice, nombre.ToUpperInvariant()), out l))
        {
            return l;
        }

        return _nombres.TryGetValue(nombre, out var g) ? g : _nombresSinMayusculas.TryGetValue(nombre, out g) ? g : null;
    }

    /// <summary>Todos los nombres definidos: (nombre, hoja si es local, formula).</summary>
    internal IEnumerable<(string Nombre, int? Hoja, string Formula)> NombresDefinidos()
    {
        foreach (var (n, f) in _nombres)
        {
            yield return (n, null, f);
        }

        foreach (var ((h, n), f) in _nombresLocales)
        {
            yield return (n, h, f);
        }
    }

    /// <summary>Los nombres definidos (para las pruebas).</summary>
    public IReadOnlyList<(string Nombre, int? Hoja, string Formula)> NombresDefinidosParaPrueba() => NombresDefinidos().ToList();

    /// <summary>Names.Add: un nombre nuevo (o cambia el que ya estaba).</summary>
    internal void DefinirNombre(string nombre, string formula, int? hojaLocal)
    {
        var t = formula.Trim();

        if (t.StartsWith('='))
        {
            t = t[1..];
        }

        if (hojaLocal is { } ix)
        {
            _nombresLocales[(ix, nombre)] = t;
            _nombresLocalesSinMayusculas[(ix, nombre.ToUpperInvariant())] = t;
        }
        else
        {
            _nombres[nombre] = t;
            _nombresSinMayusculas[nombre] = t;
        }

        _arbolesNombre.Clear();
        _nombresDeMacro.RemoveAll(x => string.Equals(x.Nombre, nombre, StringComparison.OrdinalIgnoreCase) && x.Hoja == hojaLocal);
        _nombresDeMacro.Add((nombre, hojaLocal, t));
        TodoCambia();
        _cambiosSinGuardar = true;
    }

    /// <summary>Que lo que cambio una macro fuera del valor de las celdas (formato, nombres) tambien se guarde.</summary>
    internal void HayCambiosDeMacro() => _cambiosSinGuardar = true;

    /// <summary>
    /// La formula como quedaria copiada «df» renglones y «dc» columnas mas alla: las referencias
    /// relativas se mueven, las de «$» se quedan (como al copiar una celda en Excel).
    /// </summary>
    public static string Desplazar(string formula, int df, int dc)
    {
        if (df == 0 && dc == 0)
        {
            return formula;
        }

        return Referencias.Replace(formula, m =>
        {
            if (m.Groups["col"].Success)
            {
                var col = LibroConFormato.Referencia(m.Groups["col"].Value + "1", out _, out var cc) ? cc : 0;
                var fil = int.Parse(m.Groups["fil"].Value, CultureInfo.InvariantCulture);
                var absC = m.Groups["ac"].Value.Length > 0;
                var absF = m.Groups["af"].Value.Length > 0;
                var nc = absC ? col : col + dc;
                var nf = absF ? fil : fil + df;

                if (nc < 1 || nf < 1 || nc > 16384 || nf > 1048576)
                {
                    return "#REF!";
                }

                return (absC ? "$" : string.Empty) + LibroConFormato.NombreColumna(nc) + (absF ? "$" : string.Empty) + nf.ToString(CultureInfo.InvariantCulture);
            }

            if (m.Groups["c1"].Success)
            {
                string Col(string a, string letras)
                {
                    var n = LibroConFormato.Referencia(letras + "1", out _, out var cc) ? cc : 0;
                    var abs = a.Length > 0;
                    var nn = abs ? n : n + dc;
                    return nn < 1 ? "#REF!" : (abs ? "$" : string.Empty) + LibroConFormato.NombreColumna(nn);
                }

                return Col(m.Groups["ca"].Value, m.Groups["c1"].Value) + ":" + Col(m.Groups["cb"].Value, m.Groups["c2"].Value);
            }

            if (m.Groups["f1"].Success)
            {
                string Fil(string a, string digitos)
                {
                    var n = int.Parse(digitos, CultureInfo.InvariantCulture);
                    var abs = a.Length > 0;
                    var nn = abs ? n : n + df;
                    return nn < 1 ? "#REF!" : (abs ? "$" : string.Empty) + nn.ToString(CultureInfo.InvariantCulture);
                }

                return Fil(m.Groups["fa"].Value, m.Groups["f1"].Value) + ":" + Fil(m.Groups["fb"].Value, m.Groups["f2"].Value);
            }

            return m.Value;
        });
    }
}
