using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  RANGE
//
//  Un rango de celdas de una hoja (una o varias areas). Lo que las macros mas usan: Value,
//  Cells, Offset, Resize, End, Rows/Columns, Font, Interior, Borders, NumberFormat, alineacion,
//  combinar, alto y ancho, ocultar, ClearContents, Copy/PasteSpecial, Find, Sort y Validation.
//
//  Las reglas son las de Excel:
//    - Range.Value de una celda es su valor; de varias, un arreglo (1 To filas, 1 To columnas);
//      asignarle un arreglo lo reparte (un arreglo de una dimension es un renglon) y lo que
//      sobra del rango queda #N/A;
//    - asignar un texto es como escribirlo: «=A1*2» es formula, «5» es numero;
//    - Range("C2:C9").Formula = "=A2*B2" ajusta las referencias en cada renglon;
//    - End(xlUp) es Ctrl+Flecha: brinca huecos o llega al final del bloque;
//    - en rangos de renglones o columnas completas (Rows(5), Columns("A:C")) se trabaja con
//      las celdas que tienen algo y hasta donde llega lo usado de la hoja, no con un millon.
// ============================================================================

public enum ModoRango
{
    Celdas,
    Filas,
    Columnas,
}

public sealed partial class RangoVba : ObjetoVba, IRecorribleVba
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal RangoVba(HojaVba hoja, RangoCeldas area)
        : this(hoja, new[] { area })
    {
    }

    internal RangoVba(HojaVba hoja, RangoCeldas[] areas, ModoRango modo = ModoRango.Celdas)
    {
        Hoja = hoja;
        Areas = areas;
        Modo = modo;
    }

    internal HojaVba Hoja { get; }

    internal RangoCeldas[] Areas { get; }

    internal ModoRango Modo { get; }

    private ExcelVba X => Hoja.Excel;

    private RangoCeldas A => Areas[0];

    public override string Tipo => "Range";

    public override bool TienePorOmision => true;

    public override bool EsElMismo(IObjetoVba otro) => ReferenceEquals(this, otro);

    public override string ToString() => Hoja.Nombre + "!" + Direccion(false, false, false);

    internal RangoVba Celda(int fila, int columna) => new(Hoja, new RangoCeldas(A.Fila1 + fila - 1, A.Columna1 + columna - 1, A.Fila1 + fila - 1, A.Columna1 + columna - 1));

    private bool EsRenglonCompleto => A.Columna1 == 1 && A.Columna2 == ExcelVba.MaxColumnas;

    private bool EsColumnaCompleta => A.Fila1 == 1 && A.Fila2 == ExcelVba.MaxFilas;

    // ------------------------------------------------------------------ construir rangos

    /// <summary>«A1», «$A$1:B5», «A:C», «3:5», «A1,C3:D4», un nombre definido, «'Hoja'!A1».</summary>
    internal static RangoVba DeTexto(HojaVba hoja, ArgsVba args, RangoVba? relativoA)
    {
        var a0 = args.Arg(0, "Cell1");
        var a1 = args.Arg(1, "Cell2");

        if (a0 is RangoVba r0)
        {
            if (a1 is Ausente)
            {
                return r0;
            }

            var r1 = a1 as RangoVba ?? DeTexto(hoja, ArgsVba.De(a1), relativoA);
            var f1 = Math.Min(r0.A.Fila1, r1.A.Fila1);
            var c1 = Math.Min(r0.A.Columna1, r1.A.Columna1);
            var f2 = Math.Max(r0.A.Fila2, r1.A.Fila2);
            var c2 = Math.Max(r0.A.Columna2, r1.A.Columna2);
            return new RangoVba(r0.Hoja, new RangoCeldas(f1, c1, f2, c2));
        }

        var texto = Vba.ACadena(a0);

        if (a1 is not Ausente)
        {
            var r1 = a1 as RangoVba ?? DeTexto(hoja, ArgsVba.De(a1), relativoA);
            var r0b = DeTexto(hoja, ArgsVba.De(texto), relativoA);
            return DeTexto(hoja, ArgsVba.De(r0b, r1), relativoA);
        }

        var areas = new List<RangoCeldas>();
        HojaVba h = hoja;

        foreach (var parte0 in texto.Split(','))
        {
            var parte = parte0.Trim();
            var bang = parte.LastIndexOf('!');

            if (bang > 0)
            {
                var nombreHoja = parte[..bang].Trim('\'').Replace("''", "'");
                h = hoja.Excel.Hoja(nombreHoja) ?? throw new ErrorVba(1004, $"No existe la hoja «{nombreHoja}».");
                parte = parte[(bang + 1)..];
            }

            if (Direccion(parte) is { } rc)
            {
                if (relativoA is not null)
                {
                    rc = new RangoCeldas(rc.Fila1 + relativoA.A.Fila1 - 1, rc.Columna1 + relativoA.A.Columna1 - 1, rc.Fila2 + relativoA.A.Fila1 - 1, rc.Columna2 + relativoA.A.Columna1 - 1);
                }

                areas.Add(rc);
                continue;
            }

            // Un nombre definido.
            var formula = hoja.Excel.Calculo.FormulaDeNombre(parte, hoja.Excel.Calculo.Hoja(hoja.Nombre));

            if (formula is not null && DeReferencia(hoja.Excel, formula, hoja) is { } rn)
            {
                if (texto.Contains(','))
                {
                    areas.AddRange(rn.Areas);
                    h = rn.Hoja;
                    continue;
                }

                return rn;
            }

            throw new ErrorVba(1004, $"Error en el método Range: «{texto}»");
        }

        return new RangoVba(h, areas.ToArray());
    }

    /// <summary>Una direccion sin hoja: «A1», «$B$2:C10», «A:C», «5:9». Null si no lo es.</summary>
    internal static RangoCeldas? Direccion(string t)
    {
        t = t.Replace("$", string.Empty).Trim();
        var m = Regex.Match(t, "^([A-Za-z]{1,3})(\\d+)(?::([A-Za-z]{1,3})(\\d+))?$");

        if (m.Success)
        {
            var c1 = Columna(m.Groups[1].Value);
            var f1 = int.Parse(m.Groups[2].Value, Inv);
            var c2 = m.Groups[3].Success ? Columna(m.Groups[3].Value) : c1;
            var f2 = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, Inv) : f1;

            if (f1 < 1 || f2 < 1 || f1 > ExcelVba.MaxFilas || f2 > ExcelVba.MaxFilas || c1 > ExcelVba.MaxColumnas || c2 > ExcelVba.MaxColumnas)
            {
                return null;
            }

            return new RangoCeldas(Math.Min(f1, f2), Math.Min(c1, c2), Math.Max(f1, f2), Math.Max(c1, c2));
        }

        m = Regex.Match(t, "^([A-Za-z]{1,3}):([A-Za-z]{1,3})$");

        if (m.Success)
        {
            var c1 = Columna(m.Groups[1].Value);
            var c2 = Columna(m.Groups[2].Value);
            return new RangoCeldas(1, Math.Min(c1, c2), ExcelVba.MaxFilas, Math.Max(c1, c2));
        }

        m = Regex.Match(t, "^(\\d+):(\\d+)$");

        if (m.Success)
        {
            var f1 = int.Parse(m.Groups[1].Value, Inv);
            var f2 = int.Parse(m.Groups[2].Value, Inv);
            return new RangoCeldas(Math.Min(f1, f2), 1, Math.Max(f1, f2), ExcelVba.MaxColumnas);
        }

        return null;
    }

    private static int Columna(string letras)
    {
        var n = 0;

        foreach (var ch in letras.ToUpperInvariant())
        {
            n = (n * 26) + (ch - 'A' + 1);
        }

        return n;
    }

    /// <summary>El rango de una formula que es una referencia («'DATOS'!$C$5:$E$12»), o null.</summary>
    internal static RangoVba? DeReferencia(ExcelVba x, string formula, HojaVba? hojaPorOmision)
    {
        var t = formula.Trim().TrimStart('=');
        var bang = t.LastIndexOf('!');
        var h = hojaPorOmision;

        if (bang > 0)
        {
            var nombreHoja = t[..bang].Trim();

            if (nombreHoja.StartsWith('\'') && nombreHoja.EndsWith('\''))
            {
                nombreHoja = nombreHoja[1..^1].Replace("''", "'");
            }

            h = x.Hoja(nombreHoja);
            t = t[(bang + 1)..];
        }

        if (h is null)
        {
            return null;
        }

        var areas = new List<RangoCeldas>();

        foreach (var p in t.Split(','))
        {
            if (Direccion(p) is not { } rc)
            {
                return null;
            }

            areas.Add(rc);
        }

        return areas.Count == 0 ? null : new RangoVba(h, areas.ToArray());
    }

    internal static RangoVba Renglones(HojaVba hoja, object? arg)
    {
        arg = Vba.Simple(arg);

        if (arg is string s)
        {
            var t = s.Contains(':') ? s : s + ":" + s;
            return Direccion(t) is { } rc ? new RangoVba(hoja, new[] { rc }, ModoRango.Filas) : throw new ErrorVba(1004);
        }

        var n = Vba.ALong(arg);
        return n is >= 1 and <= ExcelVba.MaxFilas ? new RangoVba(hoja, new[] { new RangoCeldas(n, 1, n, ExcelVba.MaxColumnas) }, ModoRango.Filas) : throw new ErrorVba(1004);
    }

    internal static RangoVba ColumnasDe(HojaVba hoja, object? arg)
    {
        arg = Vba.Simple(arg);

        if (arg is string s)
        {
            var t = s.Contains(':') ? s : s + ":" + s;
            return Direccion(t) is { } rc ? new RangoVba(hoja, new[] { rc }, ModoRango.Columnas) : throw new ErrorVba(1004);
        }

        var n = Vba.ALong(arg);
        return n is >= 1 and <= ExcelVba.MaxColumnas ? new RangoVba(hoja, new[] { new RangoCeldas(1, n, ExcelVba.MaxFilas, n) }, ModoRango.Columnas) : throw new ErrorVba(1004);
    }

    /// <summary>UsedRange: desde A1 (o la primera celda usada) hasta la ultima con algo o con formato.</summary>
    internal static RangoVba Usado(HojaVba hoja)
    {
        var (f1, c1, f2, c2) = Limites(hoja);
        return new RangoVba(hoja, new RangoCeldas(f1, c1, f2, c2));
    }

    private static (int F1, int C1, int F2, int C2) Limites(HojaVba hoja)
    {
        int f1 = int.MaxValue, c1 = int.MaxValue, f2 = 0, c2 = 0;

        void Ver(int f, int c)
        {
            f1 = Math.Min(f1, f);
            c1 = Math.Min(c1, c);
            f2 = Math.Max(f2, f);
            c2 = Math.Max(c2, c);
        }

        foreach (var (f, c) in hoja.Excel.Calculo.CeldasConAlgo(hoja.Calculo))
        {
            Ver(f, c);
        }

        if (hoja.Formato is { } fm)
        {
            foreach (var (f, c) in fm.Celdas.Keys)
            {
                Ver(f, c);
            }
        }

        if (hoja.Excel.CambiosSiHay?.Hojas.TryGetValue(hoja.Nombre, out var ch) == true)
        {
            foreach (var (f, c) in ch.Estilos.Keys)
            {
                Ver(f, c);
            }
        }

        return f2 == 0 ? (1, 1, 1, 1) : (f1, c1, f2, c2);
    }

    // ------------------------------------------------------------------ celdas

    private long Total => Areas.Sum(a => (long)a.Filas * a.Columnas);

    /// <summary>
    /// Las celdas del rango, renglon por renglon. En un rango de renglones o columnas completos, solo
    /// hasta donde llega lo usado de la hoja (un millon de celdas vacias no sirven de nada).
    /// </summary>
    internal IEnumerable<(int Fila, int Columna)> Celdas()
    {
        (int F1, int C1, int F2, int C2)? usado = null;

        foreach (var a in Areas)
        {
            var area = a;

            if ((long)a.Filas * a.Columnas > 200_000)
            {
                usado ??= Limites(Hoja);
                var u = usado.Value;
                area = new RangoCeldas(a.Fila1, a.Columna1, Math.Min(a.Fila2, Math.Max(u.F2, a.Fila1)), Math.Min(a.Columna2, Math.Max(u.C2, a.Columna1)));

                if ((long)area.Filas * area.Columnas > 4_000_000)
                {
                    throw new ErrorVba(7);
                }
            }

            for (var f = area.Fila1; f <= area.Fila2; f++)
            {
                for (var c = area.Columna1; c <= area.Columna2; c++)
                {
                    yield return (f, c);
                }
            }
        }
    }

    public IEnumerable<object?> Elementos()
    {
        switch (Modo)
        {
            case ModoRango.Filas:
                foreach (var a in Areas)
                {
                    var hasta = EsColumnaCompleta ? Math.Min(a.Fila2, Limites(Hoja).F2) : a.Fila2;

                    for (var f = a.Fila1; f <= hasta; f++)
                    {
                        yield return new RangoVba(Hoja, new RangoCeldas(f, a.Columna1, f, a.Columna2));
                    }
                }

                break;
            case ModoRango.Columnas:
                foreach (var a in Areas)
                {
                    var hasta = EsRenglonCompleto ? Math.Min(a.Columna2, Limites(Hoja).C2) : a.Columna2;

                    for (var c = a.Columna1; c <= hasta; c++)
                    {
                        yield return new RangoVba(Hoja, new RangoCeldas(a.Fila1, c, a.Fila2, c));
                    }
                }

                break;
            default:
                foreach (var (f, c) in Celdas().ToList())
                {
                    yield return new RangoVba(Hoja, new RangoCeldas(f, c, f, c));
                }

                break;
        }
    }

    // ------------------------------------------------------------------ valores

    internal object? ValorDe(int f, int c) => X.Calculo.ValorDirecto(Hoja.Calculo, f, c);

    private bool TieneAlgo(int f, int c) => X.Calculo.TieneAlgo(Hoja.Calculo, f, c);

    /// <summary>Value: el valor de la celda, o un arreglo (1 To filas, 1 To columnas).</summary>
    internal object? Valor()
    {
        if (A.Fila1 == A.Fila2 && A.Columna1 == A.Columna2)
        {
            return ValorDe(A.Fila1, A.Columna1);
        }

        var area = A;

        if ((long)area.Filas * area.Columnas > 200_000)
        {
            var u = Limites(Hoja);
            area = new RangoCeldas(area.Fila1, area.Columna1, Math.Min(area.Fila2, Math.Max(u.F2, area.Fila1)), Math.Min(area.Columna2, Math.Max(u.C2, area.Columna1)));
        }

        var r = ArregloVba.Tabla(area.Filas, area.Columnas);

        for (var i = 0; i < area.Filas; i++)
        {
            for (var j = 0; j < area.Columnas; j++)
            {
                r.Datos[i + (j * area.Filas)] = ValorDe(area.Fila1 + i, area.Columna1 + j);
            }
        }

        return r;
    }

    /// <summary>Asignar Value (o Formula): un valor para todas, o un arreglo repartido.</summary>
    internal void PonerValores(object? valor, bool comoFormula)
    {
        valor = valor is RangoVba otro ? otro.Valor() : Vba.Simple(valor);

        if (valor is ArregloVba a && a.Dimensiones is 1 or 2)
        {
            var area = A;

            for (var i = 0; i < area.Filas; i++)
            {
                for (var j = 0; j < area.Columnas; j++)
                {
                    object? v;

                    if (a.Dimensiones == 2)
                    {
                        v = i < a.Largo[0] && j < a.Largo[1] ? a.Datos[i + (j * a.Largo[0])] : ErroresExcel.NA;
                    }
                    else
                    {
                        v = j < a.Largo[0] ? a.Datos[j] : ErroresExcel.NA;
                    }

                    PonerEnCelda(area.Fila1 + i, area.Columna1 + j, v, 0, 0);
                }
            }
        }
        else
        {
            if (valor is ArregloVba)
            {
                throw new ErrorVba(13);
            }

            foreach (var (f, c) in Celdas().ToList())
            {
                // Una formula escrita en varias celdas se ajusta en cada una, como al copiarla.
                PonerEnCelda(f, c, valor, f - A.Fila1, c - A.Columna1);
            }
        }

        X.Cambio(this);
    }

    /// <summary>Una celda como si se escribiera en ella: «=...» formula, «5» numero, «'5» texto.</summary>
    private void PonerEnCelda(int f, int c, object? v, int df, int dc)
    {
        v = Vba.Simple(v);
        var hc = Hoja.Calculo;

        switch (v)
        {
            case null or Nulo or Ausente:
                X.Calculo.PonerDesdeMacro(hc, f, c, null);
                return;
            case string s:
            {
                if (s.Length > 1 && s[0] == '=' && FormatoDe(f, c) != "@")
                {
                    var formula = LibroCalculo.Desplazar(s[1..], df, dc);

                    if (X.Calculo.PonerFormulaDesdeMacro(hc, f, c, formula) is { } error)
                    {
                        throw new ErrorVba(1004, "La fórmula no se entiende: " + error);
                    }

                    return;
                }

                if (s.StartsWith('\''))
                {
                    X.Calculo.PonerDesdeMacro(hc, f, c, s[1..]);
                    return;
                }

                if (s.Length > 0 && FormatoDe(f, c) != "@")
                {
                    if (LibroCalculo.NumeroEscrito(s.Trim()) is { } n && !s.Trim().StartsWith('+'))
                    {
                        X.Calculo.PonerDesdeMacro(hc, f, c, n);
                        return;
                    }

                    if (s.Trim().Equals("VERDADERO", StringComparison.OrdinalIgnoreCase) || s.Trim().Equals("FALSO", StringComparison.OrdinalIgnoreCase))
                    {
                        X.Calculo.PonerDesdeMacro(hc, f, c, s.Trim().Equals("VERDADERO", StringComparison.OrdinalIgnoreCase));
                        return;
                    }
                }

                X.Calculo.PonerDesdeMacro(hc, f, c, s.Length == 0 ? null : s);
                return;
            }

            case bool b:
                X.Calculo.PonerDesdeMacro(hc, f, c, b);
                return;
            case DateTime t:
                X.Calculo.PonerDesdeMacro(hc, f, c, t.ToOADate());
                return;
            case ErrorExcel e:
                X.Calculo.PonerDesdeMacro(hc, f, c, e);
                return;
            default:
                if (Vba.EsNumero(v))
                {
                    var d = Vba.ADouble(v);
                    X.Calculo.PonerDesdeMacro(hc, f, c, d);
                    return;
                }

                throw new ErrorVba(13);
        }
    }

    private string Formula(int f, int c)
    {
        if (X.Calculo.TextoDeFormula(Hoja.Calculo, f, c) is { } t)
        {
            return t;
        }

        var v = ValorDe(f, c);
        return v switch
        {
            null => string.Empty,
            double d => Vba.Numero(d),
            bool b => b ? "VERDADERO" : "FALSO",
            ErrorExcel e => e.Texto,
            _ => Vba.ACadena(v),
        };
    }

    private string TextoVisible(int f, int c)
    {
        var v = ValorDe(f, c);

        return v switch
        {
            null => string.Empty,
            double d => FormatoNumero.Formatear(d, FormatoDe(f, c)).Texto,
            bool b => b ? "VERDADERO" : "FALSO",
            ErrorExcel e => e.Texto,
            string s => s,
            _ => Vba.ACadena(v),
        };
    }

    // ------------------------------------------------------------------ formato

    private int IndiceDeEstilo(int f, int c)
    {
        if (X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.Estilos.TryGetValue((f, c), out var e))
        {
            return e;
        }

        return Hoja.Formato?.EstiloEn(f, c) ?? 0;
    }

    internal EstiloCelda EstiloDe(int f, int c)
    {
        var i = IndiceDeEstilo(f, c);
        return X.CambiosSiHay is { } cf ? cf.Estilos.Estilo(i) : X.Formato.Estilos.Estilo(i);
    }

    private string FormatoDe(int f, int c) => EstiloDe(f, c).FormatoNumero;

    private EstiloCelda Primero => EstiloDe(A.Fila1, A.Columna1);

    /// <summary>Aplica un cambio de estilo a todas las celdas del rango.</summary>
    internal void Estilizar(CambioDeEstilo cambio) => Estilizar(_ => cambio);

    internal void Estilizar(Func<(int Fila, int Columna), CambioDeEstilo?> cambioDe) =>
        EstilizarVarios(p => cambioDe(p) is { } c ? new[] { c } : Array.Empty<CambioDeEstilo>());

    /// <summary>Varios cambios por celda (los bordes de sus cuatro lados), uno tras otro.</summary>
    internal void EstilizarVarios(Func<(int Fila, int Columna), IEnumerable<CambioDeEstilo>> cambiosDe)
    {
        var cf = X.Cambios;
        var ch = cf.Hoja(Hoja.Nombre);

        foreach (var celda in Celdas().ToList())
        {
            var indice = IndiceDeEstilo(celda.Fila, celda.Columna);
            var cambio = false;

            foreach (var c in cambiosDe(celda))
            {
                indice = cf.Estilos.Derivar(indice, c);
                cambio = true;
            }

            if (cambio)
            {
                ch.Estilos[celda] = indice;
            }
        }

        X.Calculo.HayCambiosDeMacro();
    }

    internal static string Rgb(object? color)
    {
        var n = Vba.ALong(color) & 0xFFFFFF;
        return (n & 0xFF).ToString("X2", Inv) + ((n >> 8) & 0xFF).ToString("X2", Inv) + ((n >> 16) & 0xFF).ToString("X2", Inv);
    }

    internal static int ColorVba(string? rrggbb)
    {
        if (rrggbb is null || rrggbb.Length < 6)
        {
            return 0;
        }

        var hex = rrggbb[^6..];

        if (!int.TryParse(hex, NumberStyles.HexNumber, Inv, out var n))
        {
            return 0;
        }

        return ((n >> 16) & 0xFF) + (((n >> 8) & 0xFF) << 8) + ((n & 0xFF) << 16);
    }

    private static readonly string[] Paleta =
    {
        "000000", "FFFFFF", "FF0000", "00FF00", "0000FF", "FFFF00", "FF00FF", "00FFFF", "800000", "008000", "000080", "808000", "800080", "008080",
        "C0C0C0", "808080", "9999FF", "993366", "FFFFCC", "CCFFFF", "660066", "FF8080", "0066CC", "CCCCFF", "000080", "FF00FF", "FFFF00", "00FFFF",
        "800080", "800000", "008080", "0000FF", "00CCFF", "CCFFFF", "CCFFCC", "FFFF99", "99CCFF", "FF99CC", "CC99FF", "FFCC99", "3366FF", "33CCCC",
        "99CC00", "FFCC00", "FF9900", "FF6600", "666699", "969696", "003366", "339966", "003300", "333300", "993300", "993366", "333399", "333333",
    };

    internal static string? ColorDeIndice(object? indice)
    {
        var i = Vba.ALong(indice);
        return i is >= 1 and <= 56 ? Paleta[i - 1] : null;
    }

    internal static int IndiceDeColor(string? rrggbb)
    {
        if (rrggbb is null)
        {
            return -4142;
        }

        var k = Array.IndexOf(Paleta, rrggbb.ToUpperInvariant());
        return k >= 0 ? k + 1 : 1;
    }

    // ------------------------------------------------------------------ renglones y columnas

    private CambiosDeHoja CambiosDeHoja => X.Cambios.Hoja(Hoja.Nombre);

    private bool FilaOculta(int f) =>
        X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.FilasOcultas.TryGetValue(f, out var o) ? o : Hoja.Formato?.FilasOcultas.Contains(f) == true;

    private bool ColumnaOculta(int c) =>
        X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.ColumnasOcultas.TryGetValue(c, out var o) ? o : Hoja.Formato?.ColumnasOcultas.Contains(c) == true;

    /// <summary>El ancho de la columna en puntos (0 si esta oculta), como lo cuenta Range.Left.</summary>
    internal double AnchoDeColumnaEnPuntos(int c) => ColumnaOculta(c) ? 0 : Math.Round(AnchoGuardado(c) * 5.25, 2);

    /// <summary>El alto del renglon en puntos (0 si esta oculto), como lo cuenta Range.Top.</summary>
    internal double AltoEnPuntos(int f) => AltoDe(f);

    private double AltoDe(int f)
    {
        if (FilaOculta(f))
        {
            return 0;
        }

        if (X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.Altos.TryGetValue(f, out var a))
        {
            return a ?? Hoja.Formato?.AltoPorOmision ?? 15;
        }

        return Hoja.Formato?.AltoFila(f) ?? 15;
    }

    /// <summary>El ancho como lo guarda Excel (caracteres + el relleno de la celda).</summary>
    private double AnchoGuardado(int c)
    {
        if (X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.Anchos.TryGetValue(c, out var a))
        {
            return a;
        }

        return Hoja.Formato?.AnchoColumna(c) ?? 9.140625;
    }

    private static double Caracteres(double guardado) => Math.Max(0, Math.Round(((guardado * 7) - 5) / 7, 2));

    private static double Guardado(double caracteres) => caracteres <= 0 ? 0 : Math.Truncate(((caracteres * 7) + 5) / 7 * 256) / 256;

    private IEnumerable<int> FilasDelRango()
    {
        var hasta = EsColumnaCompleta ? Math.Max(Limites(Hoja).F2, A.Fila1) : A.Fila2;

        foreach (var a in Areas)
        {
            for (var f = a.Fila1; f <= Math.Min(a.Fila2, Math.Max(hasta, a.Fila1)); f++)
            {
                yield return f;
            }
        }
    }

    private IEnumerable<int> ColumnasDelRango()
    {
        var hasta = EsRenglonCompleto ? Math.Max(Limites(Hoja).C2, A.Columna1) : A.Columna2;

        foreach (var a in Areas)
        {
            for (var c = a.Columna1; c <= Math.Min(a.Columna2, Math.Max(hasta, a.Columna1)); c++)
            {
                yield return c;
            }
        }
    }

    // ------------------------------------------------------------------ combinadas

    private List<RangoCeldas> Combinadas() =>
        X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var ch) == true && ch.Combinadas is { } l ? l : Hoja.Formato?.Combinadas ?? new List<RangoCeldas>();

    private List<RangoCeldas> CombinadasParaCambiar()
    {
        var ch = CambiosDeHoja;
        ch.Combinadas ??= new List<RangoCeldas>(Hoja.Formato?.Combinadas ?? new List<RangoCeldas>());
        X.Calculo.HayCambiosDeMacro();
        return ch.Combinadas;
    }

    private void Combinar(bool porRenglon)
    {
        var lista = CombinadasParaCambiar();

        foreach (var a in Areas)
        {
            var partes = porRenglon ? Enumerable.Range(a.Fila1, a.Filas).Select(f => new RangoCeldas(f, a.Columna1, f, a.Columna2)) : new[] { a };

            foreach (var p in partes)
            {
                if (p.Filas == 1 && p.Columnas == 1)
                {
                    continue;
                }

                lista.RemoveAll(x => x.Toca(p));
                lista.Add(p);

                // Como Excel: solo se queda el valor de la primera celda.
                for (var f = p.Fila1; f <= p.Fila2; f++)
                {
                    for (var c = p.Columna1; c <= p.Columna2; c++)
                    {
                        if ((f != p.Fila1 || c != p.Columna1) && TieneAlgo(f, c))
                        {
                            X.Calculo.PonerDesdeMacro(Hoja.Calculo, f, c, null);
                        }
                    }
                }
            }
        }
    }

    private void Descombinar()
    {
        var lista = CombinadasParaCambiar();

        foreach (var a in Areas)
        {
            lista.RemoveAll(x => x.Toca(a));
        }
    }

    // ------------------------------------------------------------------ miembros

    public override bool Tiene(string miembro) => true;

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
                return args.Count == 0 ? Valor() : Leer("Item", args);
            case "value":
            case "value2":
                return Valor();
            case "item":
            {
                if (args.Count >= 2 && args[1] is not Ausente)
                {
                    var f = Vba.ALong(args[0]);
                    var c = Vba.Simple(args[1]) is string letras ? Columna(letras) : Vba.ALong(args[1]);
                    return Celda(f, c);
                }

                var n = Vba.ALong(args[0]);

                switch (Modo)
                {
                    case ModoRango.Filas:
                        return new RangoVba(Hoja, new[] { new RangoCeldas(A.Fila1 + n - 1, A.Columna1, A.Fila1 + n - 1, A.Columna2) }, ModoRango.Filas);
                    case ModoRango.Columnas:
                        return new RangoVba(Hoja, new[] { new RangoCeldas(A.Fila1, A.Columna1 + n - 1, A.Fila2, A.Columna1 + n - 1) }, ModoRango.Columnas);
                    default:
                    {
                        var ancho = A.Columnas;
                        var fila = (n - 1) / ancho;
                        var col = (n - 1) % ancho;
                        return Celda(fila + 1, col + 1);
                    }
                }
            }

            case "cells":
                return args.Count == 0 ? new RangoVba(Hoja, Areas) : Leer("Item", args);
            case "range":
                return DeTexto(Hoja, args, this);
            case "offset":
            {
                var df = Entero(args, 0, "RowOffset");
                var dc = Entero(args, 1, "ColumnOffset");
                var nuevas = Areas.Select(a => new RangoCeldas(a.Fila1 + df, a.Columna1 + dc, a.Fila2 + df, a.Columna2 + dc)).ToArray();

                if (nuevas.Any(a => a.Fila1 < 1 || a.Columna1 < 1 || a.Fila2 > ExcelVba.MaxFilas || a.Columna2 > ExcelVba.MaxColumnas))
                {
                    throw new ErrorVba(1004, "Error definido por la aplicación o el objeto (Offset fuera de la hoja)");
                }

                return new RangoVba(Hoja, nuevas, Modo);
            }

            case "resize":
            {
                var filas = args.Hay(0, "RowSize") ? Entero(args, 0, "RowSize") : A.Filas;
                var cols = args.Hay(1, "ColumnSize") ? Entero(args, 1, "ColumnSize") : A.Columnas;

                if (filas < 1 || cols < 1)
                {
                    throw new ErrorVba(1004);
                }

                return new RangoVba(Hoja, new RangoCeldas(A.Fila1, A.Columna1, Math.Min(A.Fila1 + filas - 1, ExcelVba.MaxFilas), Math.Min(A.Columna1 + cols - 1, ExcelVba.MaxColumnas)));
            }

            case "rows":
                if (args.Count == 0)
                {
                    return new RangoVba(Hoja, Areas, ModoRango.Filas);
                }

                if (Vba.Simple(args[0]) is string sf && sf.Contains(':'))
                {
                    var p = sf.Split(':');
                    var a1 = int.Parse(p[0], Inv);
                    var a2 = int.Parse(p[1], Inv);
                    return new RangoVba(Hoja, new[] { new RangoCeldas(A.Fila1 + a1 - 1, A.Columna1, A.Fila1 + a2 - 1, A.Columna2) }, ModoRango.Filas);
                }

                return new RangoVba(Hoja, Areas, ModoRango.Filas).Leer("Item", args);
            case "columns":
                if (args.Count == 0)
                {
                    return new RangoVba(Hoja, Areas, ModoRango.Columnas);
                }

                return new RangoVba(Hoja, Areas, ModoRango.Columnas).Leer("Item", args.Count > 0 && Vba.Simple(args[0]) is string sc && Direccion(sc + "1") is { } dc0 ? ArgsVba.De(dc0.Columna1) : args);
            case "entirerow":
                return new RangoVba(Hoja, Areas.Select(a => new RangoCeldas(a.Fila1, 1, a.Fila2, ExcelVba.MaxColumnas)).ToArray(), ModoRango.Filas);
            case "entirecolumn":
                return new RangoVba(Hoja, Areas.Select(a => new RangoCeldas(1, a.Columna1, ExcelVba.MaxFilas, a.Columna2)).ToArray(), ModoRango.Columnas);
            case "row":
                return A.Fila1;
            case "column":
                return A.Columna1;
            case "count":
            case "countlarge":
            {
                var n = Modo switch
                {
                    ModoRango.Filas => Areas.Sum(a => (long)a.Filas),
                    ModoRango.Columnas => Areas.Sum(a => (long)a.Columnas),
                    _ => Total,
                };
                return n <= int.MaxValue ? (int)n : (object)(double)n;
            }

            case "address":
            case "addresslocal":
                return Direccion(Booleano(args, 0, "RowAbsolute", true), Booleano(args, 1, "ColumnAbsolute", true), Booleano(args, 3, "External"));
            case "end":
                return Fin(Entero(args, 0, "Direction"));
            case "currentregion":
                return RegionActual();
            case "worksheet":
            case "parent":
                return Hoja;
            case "application":
                return X;
            case "areas":
                return new ListaVba("Areas", Areas.Select(a => (object?)new RangoVba(Hoja, a)).ToList()) is var l && args.Count > 0 ? new RangoVba(Hoja, Areas[Vba.ALong(args[0]) - 1]) : l;
            case "formula":
            case "formulalocal":
            {
                if (A.Fila1 == A.Fila2 && A.Columna1 == A.Columna2)
                {
                    return Formula(A.Fila1, A.Columna1);
                }

                var r = ArregloVba.Tabla(A.Filas, A.Columnas);

                for (var i = 0; i < A.Filas; i++)
                {
                    for (var j = 0; j < A.Columnas; j++)
                    {
                        r.Datos[i + (j * A.Filas)] = Formula(A.Fila1 + i, A.Columna1 + j);
                    }
                }

                return r;
            }

            case "hasformula":
                return X.Calculo.TieneFormula(Hoja.Calculo, A.Fila1, A.Columna1);
            case "text":
                return TextoVisible(A.Fila1, A.Columna1);
            case "numberformat":
            case "numberformatlocal":
                return Primero.FormatoNumero;
            case "font":
                return new FuenteVba(this);
            case "interior":
                return new InteriorVba(this);
            case "borders":
                return args.Count == 0 ? new BordesVba(this, null) : new BordesVba(this, Vba.ALong(args[0]));
            case "horizontalalignment":
                return Primero.Horizontal switch
                {
                    "left" => -4131,
                    "center" => -4108,
                    "right" => -4152,
                    "justify" => -4130,
                    "centerContinuous" => 7,
                    "distributed" => -4117,
                    "fill" => 5,
                    _ => 1,
                };
            case "verticalalignment":
                return Primero.VerticalCelda switch
                {
                    "top" => -4160,
                    "center" => -4108,
                    "justify" => -4130,
                    "distributed" => -4117,
                    _ => -4107,
                };
            case "wraptext":
                return Primero.Ajustar;
            case "indentlevel":
                return Primero.Sangria;
            case "orientation":
                return Primero.Rotacion;
            case "shrinktofit":
            case "locked":
                return miembro.Equals("locked", StringComparison.OrdinalIgnoreCase);
            case "formulahidden":
                return false;
            case "style":
                return "Normal";
            case "columnwidth":
                return Caracteres(AnchoGuardado(A.Columna1));
            case "rowheight":
                return AltoDe(A.Fila1);
            case "height":
                return Enumerable.Range(A.Fila1, Math.Min(A.Filas, 5000)).Sum(AltoDe);
            case "width":
                return Enumerable.Range(A.Columna1, Math.Min(A.Columnas, 500)).Sum(c => ColumnaOculta(c) ? 0 : Math.Round(AnchoGuardado(c) * 5.25, 2));
            case "top":
                return Enumerable.Range(1, Math.Max(0, A.Fila1 - 1)).Sum(AltoDe);
            case "left":
                return Enumerable.Range(1, Math.Max(0, A.Columna1 - 1)).Sum(c => ColumnaOculta(c) ? 0 : Math.Round(AnchoGuardado(c) * 5.25, 2));
            case "hidden":
                if (EsRenglonCompleto || Modo == ModoRango.Filas)
                {
                    return FilaOculta(A.Fila1);
                }

                if (EsColumnaCompleta || Modo == ModoRango.Columnas)
                {
                    return ColumnaOculta(A.Columna1);
                }

                throw new ErrorVba(1004, "No se puede obtener la propiedad Hidden de la clase Range");
            case "mergecells":
                return Combinadas().Any(m => m.Toca(A));
            case "mergearea":
            {
                var m = Combinadas().FirstOrDefault(x => x.Contiene(A.Fila1, A.Columna1));
                return m.Filas > 0 && m.Contiene(A.Fila1, A.Columna1) ? new RangoVba(Hoja, m) : Celda(1, 1);
            }

            case "merge":
                Combinar(Booleano(args, 0, "Across"));
                return null;
            case "unmerge":
                Descombinar();
                return null;
            case "clearcontents":
                Vaciar();
                return null;
            case "clear":
                Vaciar();
                Estilizar(new CambioDeEstilo("limpiar", null));
                Descombinar();
                return null;
            case "clearformats":
                Estilizar(new CambioDeEstilo("limpiar", null));
                Descombinar();
                return null;
            case "clearcomments":
            case "clearnotes":
            case "clearhyperlinks":
            case "show":
            case "calculate":
                if (miembro.Equals("calculate", StringComparison.OrdinalIgnoreCase))
                {
                    X.Calculo.Calcular();
                }

                return null;
            case "select":
            case "activate":
                X.HojaActiva = Hoja;
                X.Seleccion = this;
                return null;
            case "copy":
            {
                var destino = args.Arg(0, "Destination");

                if (destino is RangoVba d)
                {
                    CopiarA(d, true, true);
                    return null;
                }

                X.Portapapeles = this;
                return null;
            }

            case "pastespecial":
            {
                var p = X.Portapapeles ?? throw new ErrorVba(1004, "No hay nada copiado para pegar.");
                var tipo = args.Hay(0, "Paste") ? Entero(args, 0, "Paste") : -4104;

                if (args.Hay(1, "Operation") && Entero(args, 1, "Operation") != -4142 || Booleano(args, 3, "Transpose"))
                {
                    throw new NoSoportadoEnCadLink("PasteSpecial con operación o transpuesto");
                }

                switch (tipo)
                {
                    case -4163:
                    case 12:
                        p.CopiarA(this, true, false, soloValores: true);
                        break;
                    case -4122:
                        p.CopiarA(this, false, true);
                        break;
                    case 8:
                        p.CopiarAnchos(this);
                        break;
                    default:
                        p.CopiarA(this, true, true);
                        break;
                }

                return null;
            }

            case "autofit":
                Ajustar();
                return null;
            case "find":
                return Buscar(args, false);
            case "findnext":
                return Buscar(args.Count > 0 ? ArgsVba.De(_ultimaBusqueda.Que, args[0]) : ArgsVba.De(_ultimaBusqueda.Que), true);
            case "sort":
                Ordenar(args);
                return null;
            case "validation":
                return new ValidacionVba(this);
            case "specialcells":
                return Especiales(Entero(args, 0, "Type"));
            case "borderaround":
            {
                var b = new BordesVba(this, null);
                b.Alrededor(args);
                return null;
            }

            case "filldown":
                Rellenar(true);
                return null;
            case "fillright":
                Rellenar(false);
                return null;
            case "insert":
                return InsertarOBorrar(args, insertar: true);
            case "delete":
                return InsertarOBorrar(args, insertar: false);
            case "cut":
            case "insertindent":
                throw new NoSoportadoEnCadLink($"cortar celdas (Range.{miembro})");
            case "formatconditions":
                return args.Count == 0 ? new FormatosCondicionalesVba(this) : new FormatosCondicionalesVba(this).Leer(string.Empty, args);
            case "copypicture":
            {
                // La «imagen» del rango para pegarla en el Word de CadLink (WordDeCadLink.cs): sus valores de ahora y lo
                // que la macro oculto; el formato lo pone la tabla de la memoria (TablaDeHoja) con el de la hoja.
                var valores = new Dictionary<(int Fila, int Columna), object?>();

                for (var f = A.Fila1; f <= Math.Min(A.Fila2, A.Fila1 + 2000); f++)
                {
                    for (var c = A.Columna1; c <= Math.Min(A.Columna2, A.Columna1 + 200); c++)
                    {
                        if (X.Calculo.Existe(Hoja.Calculo, f, c))
                        {
                            valores[(f, c)] = X.Calculo.ValorDirecto(Hoja.Calculo, f, c);
                        }
                    }
                }

                var ocultas = X.CambiosSiHay?.Hojas.TryGetValue(Hoja.Nombre, out var chc) == true
                    ? chc.FilasOcultas.Where(kv => kv.Value).Select(kv => kv.Key).ToList()
                    : new List<int>();
                X.Captura = new CapturaDeRango(Hoja.NombreDelFormato ?? Hoja.Nombre, A, valores, ocultas);
                return true;
            }

            case "chart":
            case "comment":
            case "addcomment":
            case "hyperlinks":
            case "characters":
            case "autofilter":
            case "advancedfilter":
            case "removeduplicates":
            case "texttocolumns":
            case "formular1c1":
            case "precedents":
            case "dependents":
                throw new NoSoportadoEnCadLink("Range." + miembro);
            case "next":
                return Celda(1, 2);
            case "previous":
                return A.Columna1 > 1 ? new RangoVba(Hoja, new RangoCeldas(A.Fila1, A.Columna1 - 1, A.Fila1, A.Columna1 - 1)) : throw new ErrorVba(1004);
        }

        throw new NoSoportadoEnCadLink("Range." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
                if (args.Count > 0)
                {
                    ((RangoVba)Leer("Item", args)!).PonerValores(valor, false);
                    return;
                }

                PonerValores(valor, false);
                return;
            case "value":
            case "value2":
                PonerValores(valor, false);
                return;
            case "formula":
            case "formulalocal":
                PonerValores(valor, true);
                return;
            case "item":
                ((RangoVba)Leer("Item", args)!).PonerValores(valor, false);
                return;
            case "numberformat":
            case "numberformatlocal":
                Estilizar(new CambioDeEstilo("formato", Vba.ACadena(valor)));
                return;
            case "horizontalalignment":
                Estilizar(new CambioDeEstilo("horizontal", Vba.ALong(valor) switch
                {
                    -4131 => "left",
                    -4108 => "center",
                    -4152 => "right",
                    -4130 => "justify",
                    7 => "centerContinuous",
                    -4117 => "distributed",
                    5 => "fill",
                    _ => "general",
                }));
                return;
            case "verticalalignment":
                Estilizar(new CambioDeEstilo("vertical", Vba.ALong(valor) switch
                {
                    -4160 => "top",
                    -4108 => "center",
                    -4130 => "justify",
                    -4117 => "distributed",
                    _ => "bottom",
                }));
                return;
            case "wraptext":
                Estilizar(new CambioDeEstilo("ajustar", Vba.ABooleano(valor) ? "1" : null));
                return;
            case "indentlevel":
                Estilizar(new CambioDeEstilo("sangria", Vba.ALong(valor).ToString(Inv)));
                return;
            case "orientation":
            {
                var o = Vba.ALong(valor);
                var rot = o switch { -4171 => 90, -4170 => 180, -4166 => 255, -4128 => 0, _ => o < 0 ? 90 - o : o };
                Estilizar(new CambioDeEstilo("rotacion", rot.ToString(Inv)));
                return;
            }

            case "columnwidth":
            {
                var ch = CambiosDeHoja;
                var w = Guardado(Vba.ADouble(valor));

                foreach (var c in ColumnasDelRango().Distinct())
                {
                    ch.Anchos[c] = w;
                }

                X.Calculo.HayCambiosDeMacro();
                return;
            }

            case "rowheight":
            {
                var ch = CambiosDeHoja;
                var h = Math.Round(Vba.ADouble(valor), 2);

                foreach (var f in FilasDelRango().Distinct())
                {
                    ch.Altos[f] = h;
                }

                X.Calculo.HayCambiosDeMacro();
                return;
            }

            case "hidden":
            {
                var oculta = Vba.ABooleano(valor);
                var ch = CambiosDeHoja;

                if (EsRenglonCompleto || Modo == ModoRango.Filas)
                {
                    foreach (var a in Areas)
                    {
                        for (var f = a.Fila1; f <= a.Fila2 && f <= ExcelVba.MaxFilas; f++)
                        {
                            ch.FilasOcultas[f] = oculta;
                        }
                    }
                }
                else if (EsColumnaCompleta || Modo == ModoRango.Columnas)
                {
                    foreach (var a in Areas)
                    {
                        for (var c = a.Columna1; c <= a.Columna2; c++)
                        {
                            ch.ColumnasOcultas[c] = oculta;
                        }
                    }
                }
                else
                {
                    throw new ErrorVba(1004, "No se puede establecer la propiedad Hidden de la clase Range");
                }

                X.Calculo.HayCambiosDeMacro();
                return;
            }

            case "mergecells":
                if (Vba.ABooleano(valor))
                {
                    Combinar(false);
                }
                else
                {
                    Descombinar();
                }

                return;
            case "locked":
            case "formulahidden":
            case "shrinktofit":
                return;
            case "style":
                if (Vba.ACadena(valor).Equals("Normal", StringComparison.OrdinalIgnoreCase))
                {
                    Estilizar(new CambioDeEstilo("limpiar", null));
                    return;
                }

                throw new NoSoportadoEnCadLink("Range.Style = " + Vba.ACadena(valor));
        }

        base.Escribir(miembro, args, valor);
    }

    // ------------------------------------------------------------------ acciones

    private void Vaciar()
    {
        var hc = Hoja.Calculo;
        var lista = Areas.Any(a => (long)a.Filas * a.Columnas > 200_000)
            ? X.Calculo.CeldasConAlgo(hc).Where(p => Areas.Any(a => a.Contiene(p.Fila, p.Columna))).ToList()
            : Celdas().Where(p => TieneAlgo(p.Fila, p.Columna)).ToList();

        foreach (var (f, c) in lista)
        {
            X.Calculo.PonerDesdeMacro(hc, f, c, null);
        }

        X.Cambio(this);
    }

    /// <summary>«A1», «$A$1:$B$5», con la hoja si es externa («'DATOS'!$A$1»).</summary>
    internal string Direccion(bool filaAbsoluta, bool columnaAbsoluta, bool conHoja)
    {
        string Celda(int f, int c) => (columnaAbsoluta ? "$" : string.Empty) + LibroConFormato.NombreColumna(c) + (filaAbsoluta ? "$" : string.Empty) + f.ToString(Inv);

        string Area(RangoCeldas a)
        {
            if (a.Columna1 == 1 && a.Columna2 == ExcelVba.MaxColumnas)
            {
                return (filaAbsoluta ? "$" : string.Empty) + a.Fila1.ToString(Inv) + ":" + (filaAbsoluta ? "$" : string.Empty) + a.Fila2.ToString(Inv);
            }

            if (a.Fila1 == 1 && a.Fila2 == ExcelVba.MaxFilas)
            {
                return (columnaAbsoluta ? "$" : string.Empty) + LibroConFormato.NombreColumna(a.Columna1) + ":" + (columnaAbsoluta ? "$" : string.Empty) + LibroConFormato.NombreColumna(a.Columna2);
            }

            return a.Fila1 == a.Fila2 && a.Columna1 == a.Columna2 ? Celda(a.Fila1, a.Columna1) : Celda(a.Fila1, a.Columna1) + ":" + Celda(a.Fila2, a.Columna2);
        }

        var texto = string.Join(",", Areas.Select(Area));
        return conHoja ? "'" + Hoja.Nombre.Replace("'", "''") + "'!" + texto : texto;
    }

    /// <summary>End: como Ctrl+Flecha desde la primera celda.</summary>
    private RangoVba Fin(int direccion)
    {
        var hc = Hoja.Calculo;
        var f = A.Fila1;
        var c = A.Columna1;
        var (df, dc) = direccion switch
        {
            -4162 => (-1, 0),
            -4121 => (1, 0),
            -4159 => (0, -1),
            -4161 => (0, 1),
            _ => throw new ErrorVba(5),
        };

        bool Lleno(int ff, int cc) => X.Calculo.TieneAlgo(hc, ff, cc);
        bool Dentro(int ff, int cc) => ff >= 1 && cc >= 1 && ff <= ExcelVba.MaxFilas && cc <= ExcelVba.MaxColumnas;

        // Mas alla de lo usado todo esta vacio: se salta directo.
        if (df < 0 && f > hc.MaxFila + 1)
        {
            f = hc.MaxFila + 1;
        }

        if (dc < 0 && c > hc.MaxColumna + 1)
        {
            c = hc.MaxColumna + 1;
        }

        if (!Dentro(f + df, c + dc))
        {
            return new RangoVba(Hoja, new RangoCeldas(f, c, f, c));
        }

        if (Lleno(f, c) && Lleno(f + df, c + dc))
        {
            // Hasta el final del bloque.
            while (Dentro(f + df, c + dc) && Lleno(f + df, c + dc))
            {
                f += df;
                c += dc;
            }
        }
        else
        {
            // Hasta la siguiente celda con algo (o la orilla de la hoja).
            f += df;
            c += dc;

            while (!Lleno(f, c))
            {
                if ((df > 0 && f > hc.MaxFila) || (dc > 0 && c > hc.MaxColumna))
                {
                    f = df > 0 ? ExcelVba.MaxFilas : f;
                    c = dc > 0 ? ExcelVba.MaxColumnas : c;
                    break;
                }

                if (!Dentro(f + df, c + dc))
                {
                    break;
                }

                f += df;
                c += dc;
            }
        }

        return new RangoVba(Hoja, new RangoCeldas(f, c, f, c));
    }

    private RangoVba RegionActual()
    {
        var hc = Hoja.Calculo;
        int f1 = A.Fila1, c1 = A.Columna1, f2 = A.Fila2, c2 = A.Columna2;
        bool Lleno(int ff, int cc) => ff >= 1 && cc >= 1 && X.Calculo.TieneAlgo(hc, ff, cc);
        var crecio = true;

        while (crecio)
        {
            crecio = false;

            for (var c = c1 - 1; c <= c2 + 1; c++)
            {
                if (Lleno(f1 - 1, c))
                {
                    f1--;
                    crecio = true;
                    break;
                }
            }

            for (var c = c1 - 1; c <= c2 + 1; c++)
            {
                if (Lleno(f2 + 1, c))
                {
                    f2++;
                    crecio = true;
                    break;
                }
            }

            for (var f = f1 - 1; f <= f2 + 1; f++)
            {
                if (Lleno(f, c1 - 1))
                {
                    c1--;
                    crecio = true;
                    break;
                }
            }

            for (var f = f1 - 1; f <= f2 + 1; f++)
            {
                if (Lleno(f, c2 + 1))
                {
                    c2++;
                    crecio = true;
                    break;
                }
            }

            if (f2 - f1 > 100_000 || c2 - c1 > 2000)
            {
                break;
            }
        }

        return new RangoVba(Hoja, new RangoCeldas(Math.Max(1, f1), Math.Max(1, c1), f2, c2));
    }

    /// <summary>Copia valores (las formulas ajustadas) y/o formato a otro rango (su primera celda).</summary>
    internal void CopiarA(RangoVba destino, bool valores, bool formatos, bool soloValores = false)
    {
        var o = A;
        var d0 = destino.A;
        var hc = Hoja.Calculo;
        var hd = destino.Hoja.Calculo;
        var df = d0.Fila1 - o.Fila1;
        var dc = d0.Columna1 - o.Columna1;
        var area = o;

        if ((long)o.Filas * o.Columnas > 200_000)
        {
            var u = Limites(Hoja);
            area = new RangoCeldas(o.Fila1, o.Columna1, Math.Min(o.Fila2, Math.Max(u.F2, o.Fila1)), Math.Min(o.Columna2, Math.Max(u.C2, o.Columna1)));
        }

        // Primero se lee todo (el destino puede encimarse con el origen).
        var celdas = new List<(int F, int C, string? Formula, object? Valor, int Estilo)>();

        for (var f = area.Fila1; f <= area.Fila2; f++)
        {
            for (var c = area.Columna1; c <= area.Columna2; c++)
            {
                var formula = soloValores ? null : X.Calculo.TextoDeFormula(hc, f, c);
                celdas.Add((f, c, formula, formula is null ? ValorDe(f, c) : null, IndiceDeEstilo(f, c)));
            }
        }

        var cf = formatos ? X.Cambios : null;
        var chd = cf?.Hoja(destino.Hoja.Nombre);

        foreach (var (f, c, formula, valor, estilo) in celdas)
        {
            var nf = f + df;
            var nc = c + dc;

            if (nf < 1 || nc < 1 || nf > ExcelVba.MaxFilas || nc > ExcelVba.MaxColumnas)
            {
                continue;
            }

            if (valores)
            {
                if (formula is not null)
                {
                    X.Calculo.PonerFormulaDesdeMacro(hd, nf, nc, LibroCalculo.Desplazar(formula[1..], df, dc));
                }
                else
                {
                    X.Calculo.PonerDesdeMacro(hd, nf, nc, valor);
                }
            }

            if (chd is not null)
            {
                chd.Estilos[(nf, nc)] = estilo;
            }
        }

        if (formatos)
        {
            // Las combinadas que caben en el origen tambien van.
            var dentro = Combinadas().Where(m => m.Fila1 >= area.Fila1 && m.Fila2 <= area.Fila2 && m.Columna1 >= area.Columna1 && m.Columna2 <= area.Columna2).ToList();

            if (dentro.Count > 0)
            {
                var lista = destino.CombinadasParaCambiar();

                foreach (var m in dentro)
                {
                    var nm = new RangoCeldas(m.Fila1 + df, m.Columna1 + dc, m.Fila2 + df, m.Columna2 + dc);
                    lista.RemoveAll(x => x.Toca(nm));
                    lista.Add(nm);
                }
            }

            // Copiar renglones completos copia tambien su alto.
            if (EsRenglonCompleto)
            {
                var ch = destino.CambiosDeHoja;

                for (var f = area.Fila1; f <= area.Fila2; f++)
                {
                    ch.Altos[f + df] = AltoDe(f) is var h && h > 0 ? h : null;
                }
            }

            X.Calculo.HayCambiosDeMacro();
        }

        X.Cambio(destino);
    }

    internal void CopiarAnchos(RangoVba destino)
    {
        var ch = destino.CambiosDeHoja;

        for (var c = A.Columna1; c <= Math.Min(A.Columna2, A.Columna1 + 500); c++)
        {
            ch.Anchos[destino.A.Columna1 + (c - A.Columna1)] = AnchoGuardado(c);
        }

        X.Calculo.HayCambiosDeMacro();
    }

    private void Rellenar(bool haciaAbajo)
    {
        if (haciaAbajo)
        {
            var origen = new RangoVba(Hoja, new RangoCeldas(A.Fila1, A.Columna1, A.Fila1, A.Columna2));

            for (var f = A.Fila1 + 1; f <= A.Fila2; f++)
            {
                origen.CopiarA(new RangoVba(Hoja, new RangoCeldas(f, A.Columna1, f, A.Columna1)), true, true);
            }
        }
        else
        {
            var origen = new RangoVba(Hoja, new RangoCeldas(A.Fila1, A.Columna1, A.Fila2, A.Columna1));

            for (var c = A.Columna1 + 1; c <= A.Columna2; c++)
            {
                origen.CopiarA(new RangoVba(Hoja, new RangoCeldas(A.Fila1, c, A.Fila1, c)), true, true);
            }
        }
    }

    /// <summary>AutoFit: columnas al texto mas largo (estimado); renglones al alto automatico.</summary>
    private void Ajustar()
    {
        var ch = CambiosDeHoja;

        if (Modo == ModoRango.Columnas || EsColumnaCompleta)
        {
            var u = Limites(Hoja);

            foreach (var c in ColumnasDelRango().Distinct())
            {
                var max = 0.0;

                for (var f = u.F1; f <= u.F2; f++)
                {
                    var t = TextoVisible(f, c);

                    if (t.Length == 0 || Combinadas().Any(m => m.Contiene(f, c) && m.Columnas > 1))
                    {
                        continue;
                    }

                    var e = EstiloDe(f, c);
                    max = Math.Max(max, t.Length * (e.TamanoPt / 11.0) * (e.Negrita ? 1.1 : 1.0));
                }

                if (max > 0)
                {
                    ch.Anchos[c] = Guardado(Math.Min(255, max + 0.6));
                }
            }
        }
        else
        {
            foreach (var f in FilasDelRango().Distinct())
            {
                ch.Altos[f] = null;
            }
        }

        X.Calculo.HayCambiosDeMacro();
    }

    private (object? Que, int LookIn, bool Entera, bool Mayusculas) _ultimaBusqueda;

    private object Buscar(ArgsVba args, bool siguiente)
    {
        var que = args.Arg(0, "What");

        if (que is Ausente)
        {
            throw new ErrorVba(1004);
        }

        var despues = args.Arg(1, "After") as RangoVba;
        var entera = args.Hay(3, "LookAt") ? Entero(args, 3, "LookAt") == 1 : siguiente && _ultimaBusqueda.Entera;
        var porColumnas = args.Hay(4, "SearchOrder") && Entero(args, 4, "SearchOrder") == 2;
        var haciaAtras = args.Hay(5, "SearchDirection") && Entero(args, 5, "SearchDirection") == 2;
        var mayusculas = Booleano(args, 6, "MatchCase");
        var enFormulas = args.Hay(2, "LookIn") && Entero(args, 2, "LookIn") == -4123;
        _ultimaBusqueda = (que, enFormulas ? -4123 : -4163, entera, mayusculas);
        var buscado = Vba.ACadena(Vba.Simple(que));
        var cmp = mayusculas ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var hc = Hoja.Calculo;

        var lista = Areas.Any(a => (long)a.Filas * a.Columnas > 200_000)
            ? X.Calculo.CeldasConAlgo(hc).Where(p => Areas.Any(a => a.Contiene(p.Fila, p.Columna))).ToList()
            : Celdas().Where(p => TieneAlgo(p.Fila, p.Columna)).ToList();

        lista = porColumnas ? lista.OrderBy(p => p.Columna).ThenBy(p => p.Fila).ToList() : lista.OrderBy(p => p.Fila).ThenBy(p => p.Columna).ToList();

        if (haciaAtras)
        {
            lista.Reverse();
        }

        // Se empieza despues de «After» (por omision, la primera celda del rango) y se da la vuelta.
        var inicio = despues is null ? (A.Fila1, A.Columna1) : (despues.A.Fila1, despues.A.Columna1);
        var k = lista.FindIndex(p => porColumnas
            ? (haciaAtras ? (p.Columna, p.Fila).CompareTo((inicio.Item2, inicio.Item1)) < 0 : (p.Columna, p.Fila).CompareTo((inicio.Item2, inicio.Item1)) > 0)
            : (haciaAtras ? (p.Fila, p.Columna).CompareTo(inicio) < 0 : (p.Fila, p.Columna).CompareTo(inicio) > 0));

        if (k < 0)
        {
            k = 0;
        }

        for (var n = 0; n < lista.Count; n++)
        {
            var (f, c) = lista[(k + n) % lista.Count];
            var texto = enFormulas ? Formula(f, c) : TextoParaBuscar(f, c);

            if (entera ? string.Equals(texto, buscado, cmp) : texto.Contains(buscado, cmp))
            {
                return new RangoVba(Hoja, new RangoCeldas(f, c, f, c));
            }
        }

        return Nada.Valor;
    }

    private string TextoParaBuscar(int f, int c)
    {
        var v = ValorDe(f, c);
        return v is double d ? FormatoNumero.Formatear(d, FormatoDe(f, c)).Texto : v is null ? string.Empty : v is ErrorExcel e ? e.Texto : Vba.ACadena(v);
    }

    /// <summary>Sort: los renglones del rango por una a tres columnas (valores y su formato).</summary>
    private void Ordenar(ArgsVba args)
    {
        var area = A;
        var encabezado = args.Hay(10, "Header") ? Entero(args, 10, "Header") : 2;
        var claves = new List<(int Columna, bool Desc)>();

        void Clave(int posK, string nombreK, int posO, string nombreO)
        {
            var k = args.Arg(posK, nombreK);

            if (k is Ausente || k is null)
            {
                return;
            }

            var col = k is RangoVba kr ? kr.A.Columna1 : k is string ks && Direccion(ks) is { } dk ? dk.Columna1 : area.Columna1 + Vba.ALong(k) - 1;
            var desc = args.Hay(posO, nombreO) && Entero(args, posO, nombreO) == 2;
            claves.Add((col, desc));
        }

        Clave(0, "Key1", 1, "Order1");
        Clave(3, "Key2", 5, "Order2");
        Clave(6, "Key3", 7, "Order3");

        if (claves.Count == 0)
        {
            throw new NoSoportadoEnCadLink("Range.Sort sin Key1");
        }

        var primera = area.Fila1;

        if (encabezado == 1 || (encabezado == 0 && ValorDe(area.Fila1, claves[0].Columna) is string && ValorDe(area.Fila1 + 1, claves[0].Columna) is double))
        {
            primera++;
        }

        var hc = Hoja.Calculo;

        for (var f = primera; f <= area.Fila2; f++)
        {
            for (var c = area.Columna1; c <= area.Columna2; c++)
            {
                if (X.Calculo.TieneFormula(hc, f, c))
                {
                    throw new NoSoportadoEnCadLink("ordenar renglones con fórmulas (Range.Sort)");
                }
            }
        }

        var filas = new List<(object?[] Valores, int[] Estilos)>();

        for (var f = primera; f <= area.Fila2; f++)
        {
            var vs = new object?[area.Columnas];
            var es = new int[area.Columnas];

            for (var c = area.Columna1; c <= area.Columna2; c++)
            {
                vs[c - area.Columna1] = ValorDe(f, c);
                es[c - area.Columna1] = IndiceDeEstilo(f, c);
            }

            filas.Add((vs, es));
        }

        int Comparar((object?[] Valores, int[] Estilos) x, (object?[] Valores, int[] Estilos) y)
        {
            foreach (var (col, desc) in claves)
            {
                var a = x.Valores[col - area.Columna1];
                var b = y.Valores[col - area.Columna1];

                // Los vacios siempre al final; numeros antes que textos.
                if (a is null || b is null)
                {
                    if (a is null && b is null)
                    {
                        continue;
                    }

                    return a is null ? 1 : -1;
                }

                int r = (a, b) switch
                {
                    (double p, double q) => p.CompareTo(q),
                    (double, _) => -1,
                    (_, double) => 1,
                    _ => string.Compare(Vba.ACadena(a), Vba.ACadena(b), CultureInfo.GetCultureInfo("es-MX"), CompareOptions.IgnoreCase),
                };

                if (r != 0)
                {
                    return desc ? -r : r;
                }
            }

            return 0;
        }

        var ordenadas = filas.Select((x, i) => (x, i)).OrderBy(t => t.x, Comparer<(object?[] Valores, int[] Estilos)>.Create(Comparar)).ThenBy(t => t.i).Select(t => t.x).ToList();
        var cf = X.Cambios;
        var ch = cf.Hoja(Hoja.Nombre);

        for (var i = 0; i < ordenadas.Count; i++)
        {
            var f = primera + i;

            for (var c = area.Columna1; c <= area.Columna2; c++)
            {
                X.Calculo.PonerDesdeMacro(hc, f, c, ordenadas[i].Valores[c - area.Columna1]);
                ch.Estilos[(f, c)] = ordenadas[i].Estilos[c - area.Columna1];
            }
        }

        X.Calculo.HayCambiosDeMacro();
        X.Cambio(this);
    }

    private object Especiales(int tipo)
    {
        var hc = Hoja.Calculo;

        switch (tipo)
        {
            case 11:
            {
                var (_, _, f2, c2) = Limites(Hoja);
                return new RangoVba(Hoja, new RangoCeldas(f2, c2, f2, c2));
            }

            case 12:
            {
                // Las celdas visibles: las areas por renglones no ocultos.
                var areas = new List<RangoCeldas>();
                var filas = FilasDelRango().Where(f => !FilaOculta(f)).ToList();
                var cols = ColumnasDelRango().ToList();

                if (filas.Count == 0 || cols.Count == 0)
                {
                    throw new ErrorVba(1004, "No se encontraron celdas.");
                }

                var inicio = filas[0];
                var previa = filas[0];

                foreach (var f in filas.Skip(1).Append(-1))
                {
                    if (f != previa + 1)
                    {
                        areas.Add(new RangoCeldas(inicio, cols.First(), previa, cols.Last()));
                        inicio = f;
                    }

                    previa = f;
                }

                return new RangoVba(Hoja, areas.ToArray());
            }

            case 2:
            case -4123:
            case 4:
            {
                var celdas = Celdas().Where(p => tipo switch
                {
                    2 => TieneAlgo(p.Fila, p.Columna) && !X.Calculo.TieneFormula(hc, p.Fila, p.Columna),
                    -4123 => X.Calculo.TieneFormula(hc, p.Fila, p.Columna),
                    _ => !TieneAlgo(p.Fila, p.Columna),
                }).Select(p => new RangoCeldas(p.Fila, p.Columna, p.Fila, p.Columna)).ToArray();

                return celdas.Length == 0 ? throw new ErrorVba(1004, "No se encontraron celdas.") : new RangoVba(Hoja, celdas);
            }
        }

        throw new NoSoportadoEnCadLink($"SpecialCells({tipo})");
    }

    // ------------------------------------------------------------------ para la fuente y el borde

    internal EstiloCelda EstiloPrimero => Primero;

    internal RangoCeldas Area => A;

    internal void Marcar() => X.Calculo.HayCambiosDeMacro();
}

// ---------------------------------------------------------------- Font, Interior, Borders

internal sealed class FuenteVba : ObjetoVba
{
    private readonly RangoVba _r;

    public FuenteVba(RangoVba r) => _r = r;

    public override string Tipo => "Font";

    public override object? Leer(string miembro, ArgsVba args)
    {
        var e = _r.EstiloPrimero;

        return miembro.ToLowerInvariant() switch
        {
            "bold" => e.Negrita,
            "italic" => e.Cursiva,
            "underline" => e.Subrayado ? 2 : -4142,
            "strikethrough" => e.Tachado,
            "color" => RangoVba.ColorVba(e.ColorTexto),
            "colorindex" => RangoVba.IndiceDeColor(e.ColorTexto),
            "size" => e.TamanoPt,
            "name" => e.Fuente,
            "fontstyle" => (e.Negrita, e.Cursiva) switch { (true, true) => "Negrita Cursiva", (true, false) => "Negrita", (false, true) => "Cursiva", _ => "Normal" },
            "superscript" => e.Vertical == "superscript",
            "subscript" => e.Vertical == "subscript",
            "themecolor" or "tintandshade" => 0,
            _ => throw new NoSoportadoEnCadLink("Font." + miembro),
        };
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        var cambio = miembro.ToLowerInvariant() switch
        {
            "bold" => new CambioDeEstilo("negrita", Vba.ABooleano(valor) ? "1" : null),
            "italic" => new CambioDeEstilo("cursiva", Vba.ABooleano(valor) ? "1" : null),
            "strikethrough" => new CambioDeEstilo("tachado", Vba.ABooleano(valor) ? "1" : null),
            "underline" => new CambioDeEstilo("subrayado", Vba.Simple(valor) is bool b ? (b ? "single" : null) : Vba.ALong(valor) switch { 2 => "single", -4119 => "double", 4 => "singleAccounting", 5 => "doubleAccounting", _ => null }),
            "color" => new CambioDeEstilo("colorFuente", RangoVba.Rgb(valor)),
            "colorindex" => new CambioDeEstilo("colorFuente", RangoVba.ColorDeIndice(valor)),
            "size" => new CambioDeEstilo("tamano", Vba.ADouble(valor).ToString("R", CultureInfo.InvariantCulture)),
            "name" => new CambioDeEstilo("fuente", Vba.ACadena(valor)),
            "fontstyle" => new CambioDeEstilo("negrita", Vba.ACadena(valor).Contains("Negrita", StringComparison.OrdinalIgnoreCase) || Vba.ACadena(valor).Contains("Bold", StringComparison.OrdinalIgnoreCase) ? "1" : null),
            "themecolor" or "tintandshade" => (CambioDeEstilo?)null,
            _ => throw new NoSoportadoEnCadLink("Font." + miembro + " ="),
        };

        if (cambio is { } c)
        {
            _r.Estilizar(c);
        }
    }
}

internal sealed class InteriorVba : ObjetoVba
{
    private readonly RangoVba _r;

    public InteriorVba(RangoVba r) => _r = r;

    public override string Tipo => "Interior";

    public override object? Leer(string miembro, ArgsVba args)
    {
        var e = _r.EstiloPrimero;

        return miembro.ToLowerInvariant() switch
        {
            "color" => e.Relleno is null ? 16777215 : RangoVba.ColorVba(e.Relleno),
            "colorindex" => e.Relleno is null ? -4142 : RangoVba.IndiceDeColor(e.Relleno),
            "pattern" => e.Relleno is null ? -4142 : 1,
            "patterncolorindex" => -4105,
            "themecolor" or "tintandshade" or "patterntintandshade" => 0,
            _ => throw new NoSoportadoEnCadLink("Interior." + miembro),
        };
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "color":
                _r.Estilizar(new CambioDeEstilo("relleno", RangoVba.Rgb(valor)));
                return;
            case "colorindex":
                _r.Estilizar(new CambioDeEstilo("relleno", Vba.ALong(valor) is -4142 or 0 ? null : RangoVba.ColorDeIndice(valor)));
                return;
            case "pattern":
                if (Vba.ALong(valor) == -4142)
                {
                    _r.Estilizar(new CambioDeEstilo("relleno", null));
                }

                return;
            case "patterncolorindex":
            case "patterncolor":
            case "themecolor":
            case "tintandshade":
            case "patterntintandshade":
                return;
        }

        throw new NoSoportadoEnCadLink("Interior." + miembro + " =");
    }
}

/// <summary>Borders (todas las orillas de cada celda) o Borders(xlEdgeTop...) (una orilla del rango).</summary>
internal sealed class BordesVba : ObjetoVba, IRecorribleVba
{
    private readonly RangoVba _r;
    private readonly int? _indice;

    public BordesVba(RangoVba r, int? indice)
    {
        _r = r;
        _indice = indice;
    }

    public override string Tipo => _indice is null ? "Borders" : "Border";

    public IEnumerable<object?> Elementos() => new[] { 7, 8, 9, 10 }.Select(i => (object?)new BordesVba(_r, i));

    /// <summary>Que lado de que celda toca este borde.</summary>
    private IEnumerable<string> Lados((int Fila, int Columna) p)
    {
        var a = _r.Area;

        switch (_indice)
        {
            case null:
                yield return "left";
                yield return "right";
                yield return "top";
                yield return "bottom";
                break;
            case 7:
                if (p.Columna == a.Columna1)
                {
                    yield return "left";
                }

                break;
            case 8:
                if (p.Fila == a.Fila1)
                {
                    yield return "top";
                }

                break;
            case 9:
                if (p.Fila == a.Fila2)
                {
                    yield return "bottom";
                }

                break;
            case 10:
                if (p.Columna == a.Columna2)
                {
                    yield return "right";
                }

                break;
            case 11:
                if (p.Columna < a.Columna2)
                {
                    yield return "right";
                }

                if (p.Columna > a.Columna1)
                {
                    yield return "left";
                }

                break;
            case 12:
                if (p.Fila < a.Fila2)
                {
                    yield return "bottom";
                }

                if (p.Fila > a.Fila1)
                {
                    yield return "top";
                }

                break;
        }
    }

    private BordeExcel LadoDe(EstiloCelda e) => _indice switch
    {
        7 => e.Izquierdo,
        8 => e.Arriba,
        9 => e.Abajo,
        10 => e.Derecho,
        12 => e.Abajo,
        _ => e.Derecho.Hay ? e.Derecho : e.Izquierdo,
    };

    public override object? Leer(string miembro, ArgsVba args)
    {
        if (_indice is null && miembro.Length == 0 || miembro.Equals("Item", StringComparison.OrdinalIgnoreCase))
        {
            return new BordesVba(_r, Vba.ALong(args[0]));
        }

        var lado = LadoDe(_r.EstiloPrimero);

        return miembro.ToLowerInvariant() switch
        {
            "linestyle" => lado.Hay ? TipoDeLinea(lado.Estilo) : -4142,
            "weight" => Grosor(lado.Estilo),
            "color" => RangoVba.ColorVba(lado.Color),
            "colorindex" => lado.Hay ? RangoVba.IndiceDeColor(lado.Color) : -4142,
            "count" => 4,
            "themecolor" or "tintandshade" => 0,
            _ => throw new NoSoportadoEnCadLink("Border." + miembro),
        };
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        if (_indice is 5 or 6)
        {
            // Las diagonales no se usan en las memorias.
            return;
        }

        var que = miembro.ToLowerInvariant();

        if (que is "themecolor" or "tintandshade")
        {
            return;
        }

        if (que is not ("linestyle" or "weight" or "color" or "colorindex"))
        {
            throw new NoSoportadoEnCadLink("Border." + miembro + " =");
        }

        _r.EstilizarVarios(p =>
        {
            var e = _r.EstiloDe(p.Fila, p.Columna);
            var cambios = new List<CambioDeEstilo>();

            foreach (var lado in Lados(p))
            {
                var actual = lado switch { "left" => e.Izquierdo, "right" => e.Derecho, "top" => e.Arriba, _ => e.Abajo };
                var linea = actual.Hay ? TipoDeLinea(actual.Estilo) : 1;
                var grosor = actual.Hay ? Grosor(actual.Estilo) : 2;
                string? color = null;

                switch (que)
                {
                    case "linestyle":
                        linea = Vba.ALong(valor);
                        break;
                    case "weight":
                        grosor = Vba.ALong(valor);
                        break;
                    case "color":
                        color = RangoVba.Rgb(valor);
                        break;
                    case "colorindex":
                        color = RangoVba.ColorDeIndice(valor);
                        break;
                }

                cambios.Add(new CambioDeEstilo("borde:" + lado, Estilo(linea, grosor) + "|" + (color ?? string.Empty)));
            }

            return cambios;
        });
    }

    /// <summary>BorderAround: las cuatro orillas del rango.</summary>
    public void Alrededor(ArgsVba args)
    {
        foreach (var i in new[] { 7, 8, 9, 10 })
        {
            var b = new BordesVba(_r, i);

            if (args.Hay(0, "LineStyle"))
            {
                b.Escribir("LineStyle", ArgsVba.Ninguno, args.Arg(0, "LineStyle"));
            }

            b.Escribir("Weight", ArgsVba.Ninguno, args.Hay(1, "Weight") ? args.Arg(1, "Weight") : 2);

            if (args.Hay(4, "Color"))
            {
                b.Escribir("Color", ArgsVba.Ninguno, args.Arg(4, "Color"));
            }
            else if (args.Hay(2, "ColorIndex") && Vba.ALong(args.Arg(2, "ColorIndex")) > 0)
            {
                b.Escribir("ColorIndex", ArgsVba.Ninguno, args.Arg(2, "ColorIndex"));
            }
        }
    }

    private static int TipoDeLinea(string estilo) => estilo switch
    {
        "dashed" or "mediumDashed" => -4115,
        "dotted" => -4118,
        "double" => -4119,
        "dashDot" or "mediumDashDot" => 4,
        "dashDotDot" or "mediumDashDotDot" => 5,
        "slantDashDot" => 13,
        "" or "none" => -4142,
        _ => 1,
    };

    private static int Grosor(string estilo) => estilo switch
    {
        "hair" => 1,
        "medium" or "mediumDashed" or "mediumDashDot" or "mediumDashDotDot" or "slantDashDot" => -4138,
        "thick" or "double" => 4,
        _ => 2,
    };

    private static string Estilo(int linea, int grosor)
    {
        var medio = grosor is -4138 or 4;

        return linea switch
        {
            -4142 or 0 => string.Empty,
            -4115 => medio ? "mediumDashed" : "dashed",
            -4118 => "dotted",
            -4119 => "double",
            4 => medio ? "mediumDashDot" : "dashDot",
            5 => medio ? "mediumDashDotDot" : "dashDotDot",
            13 => "slantDashDot",
            _ => grosor switch
            {
                1 => "hair",
                -4138 => "medium",
                4 => "thick",
                _ => "thin",
            },
        };
    }
}

// ---------------------------------------------------------------- Validation

internal sealed class ValidacionVba : ObjetoVba
{
    private readonly RangoVba _r;

    public ValidacionVba(RangoVba r) => _r = r;

    public override string Tipo => "Validation";

    private ExcelVba X => _r.Hoja.Excel;

    private List<ValidacionDeHoja> Lista()
    {
        var ch = X.Cambios.Hoja(_r.Hoja.Nombre);
        ch.Validaciones ??= ValidacionDeHoja.Leer(X.XmlDeHoja(_r.Hoja.Nombre));
        X.Calculo.HayCambiosDeMacro();
        return ch.Validaciones;
    }

    private ValidacionDeHoja? LaDelRango() =>
        (X.CambiosSiHay?.Hojas.TryGetValue(_r.Hoja.Nombre, out var ch) == true && ch.Validaciones is { } l ? l : ValidacionDeHoja.Leer(X.XmlDeHoja(_r.Hoja.Nombre)))
        .LastOrDefault(v => v.Rangos.Any(x => x.Contiene(_r.Area.Fila1, _r.Area.Columna1)));

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "delete":
            {
                var lista = Lista();

                foreach (var v in lista)
                {
                    v.Rangos.RemoveAll(x => _r.Areas.Any(a => a.Toca(x)));
                }

                lista.RemoveAll(v => v.Rangos.Count == 0);
                _r.Hoja.Calculo.Listas.RemoveAll(x => _r.Areas.Any(a => a.Toca(x.Rango)));
                return null;
            }

            case "add":
            {
                var tipo = Entero(args, 0, "Type", 0);
                var v = new ValidacionDeHoja { Rangos = _r.Areas.ToList() };
                var nombreTipo = tipo switch { 1 => "whole", 2 => "decimal", 3 => "list", 4 => "date", 5 => "time", 6 => "textLength", 7 => "custom", _ => null };

                if (nombreTipo is not null)
                {
                    v.Atributos["type"] = nombreTipo;
                }

                var alerta = Entero(args, 1, "AlertStyle", 1);

                if (alerta == 2)
                {
                    v.Atributos["errorStyle"] = "warning";
                }
                else if (alerta == 3)
                {
                    v.Atributos["errorStyle"] = "information";
                }

                var op = Entero(args, 2, "Operator", 1);

                if (nombreTipo is not (null or "list" or "custom") && op != 1)
                {
                    v.Atributos["operator"] = op switch { 2 => "notBetween", 3 => "equal", 4 => "notEqual", 5 => "greaterThan", 6 => "lessThan", 7 => "greaterThanOrEqual", 8 => "lessThanOrEqual", _ => "between" };
                }

                v.Atributos["allowBlank"] = "1";
                v.Atributos["showInputMessage"] = "1";
                v.Atributos["showErrorMessage"] = "1";
                v.Formula1 = Formula(args.Arg(3, "Formula1"), nombreTipo == "list");
                v.Formula2 = Formula(args.Arg(4, "Formula2"), false);
                Lista().Add(v);

                if (nombreTipo == "list" && v.Formula1 is { } f1)
                {
                    foreach (var a in _r.Areas)
                    {
                        _r.Hoja.Calculo.Listas.Add((a, f1));
                    }
                }

                return null;
            }

            case "modify":
                Leer("Delete", ArgsVba.Ninguno);
                return Leer("Add", args);
            case "type":
                return LaDelRango()?.Atributos.GetValueOrDefault("type") switch
                {
                    "whole" => 1,
                    "decimal" => 2,
                    "list" => 3,
                    "date" => 4,
                    "time" => 5,
                    "textLength" => 6,
                    "custom" => 7,
                    null when LaDelRango() is null => throw new ErrorVba(1004),
                    _ => 0,
                };
            case "formula1":
                return LaDelRango()?.Formula1 is { } f ? (f.StartsWith('"') ? f.Trim('"') : "=" + f) : throw new ErrorVba(1004);
            case "formula2":
                return LaDelRango()?.Formula2 is { } f2 ? "=" + f2 : throw new ErrorVba(1004);
            case "value":
                return true;
            case "incelldropdown":
                return LaDelRango()?.Atributos.GetValueOrDefault("showDropDown") != "1";
            case "ignoreblank":
                return LaDelRango()?.Atributos.GetValueOrDefault("allowBlank") == "1";
            case "showinput":
                return LaDelRango()?.Atributos.GetValueOrDefault("showInputMessage") == "1";
            case "showerror":
                return LaDelRango()?.Atributos.GetValueOrDefault("showErrorMessage") == "1";
            case "inputtitle":
                return LaDelRango()?.Atributos.GetValueOrDefault("promptTitle") ?? string.Empty;
            case "inputmessage":
                return LaDelRango()?.Atributos.GetValueOrDefault("prompt") ?? string.Empty;
            case "errortitle":
                return LaDelRango()?.Atributos.GetValueOrDefault("errorTitle") ?? string.Empty;
            case "errormessage":
                return LaDelRango()?.Atributos.GetValueOrDefault("error") ?? string.Empty;
        }

        throw new NoSoportadoEnCadLink("Validation." + miembro);
    }

    private static string? Formula(object? v, bool esLista)
    {
        if (v is Ausente || v is null)
        {
            return null;
        }

        if (v is RangoVba r)
        {
            return r.Direccion(true, true, true);
        }

        var s = Vba.ACadena(v);

        if (s.StartsWith('='))
        {
            return s[1..];
        }

        // Una lista escrita («Si,No») va entre comillas; un numero va tal cual.
        return esLista ? "\"" + s + "\"" : s;
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        var lista = Lista();
        var v = lista.LastOrDefault(x => x.Rangos.Any(r => r.Contiene(_r.Area.Fila1, _r.Area.Columna1)));

        if (v is null)
        {
            // Sin Add antes: Excel da error (y las macros lo atienden con On Error Resume Next).
            throw new ErrorVba(1004);
        }

        var b = Vba.Simple(valor) is bool bb ? bb : (bool?)null;

        switch (miembro.ToLowerInvariant())
        {
            case "incelldropdown":
                if (b == false)
                {
                    v.Atributos["showDropDown"] = "1";
                }
                else
                {
                    v.Atributos.Remove("showDropDown");
                }

                return;
            case "ignoreblank":
                v.Atributos["allowBlank"] = b == true ? "1" : "0";
                return;
            case "showinput":
                v.Atributos["showInputMessage"] = b == true ? "1" : "0";
                return;
            case "showerror":
                v.Atributos["showErrorMessage"] = b == true ? "1" : "0";
                return;
            case "inputtitle":
                v.Atributos["promptTitle"] = Vba.ACadena(valor);
                return;
            case "inputmessage":
                v.Atributos["prompt"] = Vba.ACadena(valor);
                return;
            case "errortitle":
                v.Atributos["errorTitle"] = Vba.ACadena(valor);
                return;
            case "errormessage":
                v.Atributos["error"] = Vba.ACadena(valor);
                return;
            case "imemode":
                return;
        }

        throw new NoSoportadoEnCadLink("Validation." + miembro + " =");
    }
}
