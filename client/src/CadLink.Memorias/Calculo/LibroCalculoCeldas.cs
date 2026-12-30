using System.Globalization;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  INSERTAR Y BORRAR CELDAS O RENGLONES DESDE UNA MACRO (Range.Insert / Range.Delete), COMO EXCEL
//
//  Lo usan los botones de Cadenas y Castillos («Agregar K», «Quitar renglones en blanco»): insertan y
//  borran el renglon de una tabla (columnas A a L) con Shift:=xlDown / xlUp, y antes por eso se corrian
//  con Excel escondido. Aqui se hace lo que hace Excel con las celdas, las formulas y los nombres:
//    - las celdas de la franja (las columnas del rango, de su renglon para abajo; o los renglones, de su
//      columna a la derecha) se recorren; las que se borran se van;
//    - las referencias que apuntan a celdas que se recorren se recorren con ellas, en todas las hojas y
//      en los nombres del libro: B7 → B8 al insertar arriba de B7; un rango que cruza el lugar donde se
//      inserta crece (B5:B9 → B5:B10) y uno del que se borran renglones se achica (B5:B9 → B5:B8); lo
//      que apunta a una celda borrada da #¡REF!; las referencias que solo tocan parte de la franja (otras
//      columnas) no cambian;
//    - las listas de las celdas (validaciones) de la hoja se recorren igual.
//  El formato de las celdas, las combinadas, las validaciones y el formato condicional los recorre
//  RangoVba (que los tiene), y las areas de impresion y los dibujos (con renglones o columnas enteros)
//  EscritorLibro al guardar (Corrimientos).
// ============================================================================

/// <summary>
/// Un corrimiento de celdas: «Vertical» (las celdas se mueven hacia abajo o arriba) o no (a la derecha o
/// izquierda); desde el renglon (o columna) «Desde»; «Cuantos» > 0 inserta, &lt; 0 borra; la franja va de
/// «Banda1» a «Banda2» (las columnas, si es vertical; los renglones, si no).
/// </summary>
internal readonly record struct Corrimiento(string Hoja, bool Vertical, int Desde, int Cuantos, int Banda1, int Banda2)
{
    /// <summary>Renglones o columnas enteros (mueve tambien altos, anchos y dibujos).</summary>
    public bool Entero => Banda1 <= 1 && Banda2 >= (Vertical ? 16384 : 1048576);

    /// <summary>Lo que queda de un renglon (o columna) «x» de la franja; null si se borro.</summary>
    public int? Mover(int x)
    {
        if (x < Desde)
        {
            return x;
        }

        if (Cuantos > 0)
        {
            return x + Cuantos;
        }

        var hasta = Desde - Cuantos - 1;
        return x <= hasta ? null : x + Cuantos;
    }

    /// <summary>Un tramo [a, b] de la franja: el tramo nuevo (crece si se inserta adentro, se achica si se borra), o null si se borro todo.</summary>
    public (int A, int B)? MoverTramo(int a, int b)
    {
        if (Cuantos > 0)
        {
            return (a >= Desde ? a + Cuantos : a, b >= Desde ? b + Cuantos : b);
        }

        var hasta = Desde - Cuantos - 1;
        var na = a < Desde ? a : a > hasta ? a + Cuantos : Desde;
        var nb = b < Desde ? b : b > hasta ? b + Cuantos : Desde - 1;
        return nb < na ? null : (na, nb);
    }

    /// <summary>Si el tramo perpendicular [p1, p2] esta todo dentro de la franja.</summary>
    public bool EnLaBanda(int p1, int p2) => p1 >= Banda1 && p2 <= Banda2;
}

public sealed partial class LibroCalculo
{
    private static readonly CultureInfo InvC = CultureInfo.InvariantCulture;

    private readonly List<Corrimiento> _corrimientos = new();

    /// <summary>Los corrimientos de celdas que hizo una macro desde que se guardo (para las areas de impresion y los dibujos).</summary>
    internal IReadOnlyList<Corrimiento> Corrimientos => _corrimientos;

    /// <summary>Range.Insert / Range.Delete (y EntireRow, EntireColumn): recorre celdas, formulas, nombres y listas, como Excel.</summary>
    internal void Recorrer(HojaCalculo h, Corrimiento op)
    {
        // Cada formula con su propio texto: la primera celda de una compartida puede moverse y las copias no.
        foreach (var hoja in _hojas)
        {
            foreach (var c in hoja.Celdas.Values.Where(c => c.Formula && c.Texto is not null).ToList())
            {
                SoltarCopias(hoja, c);
            }
        }

        // Las celdas de la franja: de la ultima a la primera (al insertar) o de la primera a la ultima (al borrar).
        var mover = h.Celdas.Where(kv =>
            {
                var (f, c) = HojaCalculo.DeClave(kv.Key);
                return op.Vertical ? c >= op.Banda1 && c <= op.Banda2 && f >= op.Desde : f >= op.Banda1 && f <= op.Banda2 && c >= op.Desde;
            })
            .ToList();

        foreach (var (k, _) in mover)
        {
            h.Celdas.Remove(k);
        }

        foreach (var (k, cel) in mover)
        {
            var (f, c) = HojaCalculo.DeClave(k);
            var nuevo = op.Mover(op.Vertical ? f : c);

            if (nuevo is not { } n)
            {
                continue;
            }

            var (nf, nc) = op.Vertical ? (n, c) : (f, n);

            if (nf < 1 || nc < 1 || nf > NReferencia.MaxFila || nc > NReferencia.MaxColumna)
            {
                continue;
            }

            cel.Editada = true;
            h.Celdas[HojaCalculo.Clave(nf, nc)] = cel;
        }

        // Donde ya no quedo nada (lo que estaba se movio o se borro) va una celda vacia: asi el archivo tambien la vacia.
        foreach (var (k, _) in mover)
        {
            if (!h.Celdas.ContainsKey(k))
            {
                h.Celdas[k] = new Celda { Editada = true };
            }
        }

        if (op.Vertical)
        {
            h.MaxFila = Math.Max(h.MaxFila, h.MaxFila + Math.Max(0, op.Cuantos));
        }
        else
        {
            h.MaxColumna = Math.Max(h.MaxColumna, h.MaxColumna + Math.Max(0, op.Cuantos));
        }

        // Las formulas de todas las hojas y los nombres del libro.
        foreach (var hoja in _hojas)
        {
            foreach (var cel in hoja.Celdas.Values)
            {
                if (cel.Formula && cel.Texto is { } t)
                {
                    var n = AjustarReferencias(t, hoja.Nombre, op);

                    if (n != t)
                    {
                        cel.Texto = n;
                        cel.Editada = true;
                    }
                }

                // La formula del libro de una celda forzada (LibroCalculo.Forzar.cs) se mueve igual.
                if (cel.DelLibro is { } d)
                {
                    cel.DelLibro = AjustarReferencias(d, hoja.Nombre, op);
                }
            }
        }

        // Las que se pueden forzar las vuelve a marcar la app de la hoja (CeldasForzables); las forzadas van con su celda.
        h.Forzables = h.Celdas.Where(kv => kv.Value.DelLibro is not null).Select(kv => kv.Key).ToHashSet();

        foreach (var k in _nombres.Keys.ToList())
        {
            _nombres[k] = AjustarReferencias(_nombres[k], null, op);
        }

        foreach (var k in _nombresSinMayusculas.Keys.ToList())
        {
            _nombresSinMayusculas[k] = AjustarReferencias(_nombresSinMayusculas[k], null, op);
        }

        foreach (var k in _nombresLocales.Keys.ToList())
        {
            _nombresLocales[k] = AjustarReferencias(_nombresLocales[k], _hojas.FirstOrDefault(x => x.Indice == k.Hoja)?.Nombre, op);
        }

        foreach (var k in _nombresLocalesSinMayusculas.Keys.ToList())
        {
            _nombresLocalesSinMayusculas[k] = AjustarReferencias(_nombresLocalesSinMayusculas[k], _hojas.FirstOrDefault(x => x.Indice == k.Hoja)?.Nombre, op);
        }

        for (var i = 0; i < _nombresDeMacro.Count; i++)
        {
            var (n, hj, f) = _nombresDeMacro[i];
            _nombresDeMacro[i] = (n, hj, AjustarReferencias(f, hj is { } ix ? _hojas.FirstOrDefault(x => x.Indice == ix)?.Nombre : null, op));
        }

        // Las listas de las celdas de la hoja.
        for (var i = h.Listas.Count - 1; i >= 0; i--)
        {
            var (r, f) = h.Listas[i];

            if (MoverRango(r, op) is { } nr)
            {
                h.Listas[i] = (nr, AjustarReferencias(f, h.Nombre, op));
            }
            else
            {
                h.Listas.RemoveAt(i);
            }
        }

        _corrimientos.Add(op);
        h.Hijas = null;
        Releer();
        TodoCambia();
        _cambiosSinGuardar = true;
    }

    /// <summary>El rango despues del corrimiento: igual si no esta todo en la franja; null si se borro entero.</summary>
    internal static RangoCeldas? MoverRango(RangoCeldas r, Corrimiento op)
    {
        if (op.Vertical)
        {
            if (!op.EnLaBanda(r.Columna1, r.Columna2))
            {
                return r;
            }

            return op.MoverTramo(r.Fila1, r.Fila2) is { } t ? new RangoCeldas(t.A, r.Columna1, t.B, r.Columna2) : null;
        }

        if (!op.EnLaBanda(r.Fila1, r.Fila2))
        {
            return r;
        }

        return op.MoverTramo(r.Columna1, r.Columna2) is { } u ? new RangoCeldas(r.Fila1, u.A, r.Fila2, u.B) : null;
    }

    // Una referencia (con su hoja, si la lleva): celda o rango A1, columnas enteras (B:D) o renglones enteros (5:9).
    // Los textos entre comillas y los demas nombres (funciones, nombres definidos) se saltan.
    private static readonly Regex RefConHoja = new(
        "\"(?:[^\"]|\"\")*\"" +
        "|(?:(?<hoja>'(?:[^']|'')+'|[\\p{L}_][\\p{L}\\p{N}_.]*)!)?(?<![\\p{L}\\p{N}_.$\\]])" +
        "(?:(?<c1>\\$?[A-Za-z]{1,3}\\$?\\d+)(?::(?<c2>\\$?[A-Za-z]{1,3}\\$?\\d+))?(?![\\p{L}\\p{N}_(!.$])" +
        "|(?<k1>\\$?[A-Za-z]{1,3}):(?<k2>\\$?[A-Za-z]{1,3})(?![\\p{L}\\p{N}_(!])" +
        "|(?<r1>\\$?\\d+):(?<r2>\\$?\\d+)(?![\\p{L}\\p{N}_.(]))" +
        "|[\\p{L}_\\\\][\\p{L}\\p{N}_.]*",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// La formula con sus referencias recorridas (como Excel al insertar o borrar celdas). «hojaFormula»: la hoja
    /// de la formula (sus referencias sin hoja son de ella); null en un nombre del libro (todas llevan su hoja).
    /// </summary>
    internal static string AjustarReferencias(string formula, string? hojaFormula, Corrimiento op)
    {
        if (formula.IndexOfAny(new[] { ':', '$', '!' }) < 0 && !Regex.IsMatch(formula, "[A-Za-z]{1,3}\\d"))
        {
            return formula;
        }

        return RefConHoja.Replace(formula, m =>
        {
            if (!m.Groups["c1"].Success && !m.Groups["k1"].Success && !m.Groups["r1"].Success)
            {
                return m.Value;
            }

            string? hoja = hojaFormula;

            if (m.Groups["hoja"].Success)
            {
                var t = m.Groups["hoja"].Value;
                hoja = t.StartsWith('\'') ? t[1..^1].Replace("''", "'") : t;
            }

            if (hoja is null || !string.Equals(hoja.Trim(), op.Hoja.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return m.Value;
            }

            var prefijo = m.Groups["hoja"].Success ? m.Groups["hoja"].Value + "!" : string.Empty;

            if (m.Groups["c1"].Success)
            {
                LeerCelda(m.Groups["c1"].Value, out var ac1, out var col1, out var af1, out var fil1);
                int col2 = col1, fil2 = fil1;
                bool ac2 = ac1, af2 = af1;
                var rango = m.Groups["c2"].Success;

                if (rango)
                {
                    LeerCelda(m.Groups["c2"].Value, out ac2, out col2, out af2, out fil2);
                }

                var r = new RangoCeldas(Math.Min(fil1, fil2), Math.Min(col1, col2), Math.Max(fil1, fil2), Math.Max(col1, col2));

                if (MoverRango(r, op) is not { } nr)
                {
                    return prefijo + "#REF!";
                }

                if (!rango)
                {
                    return prefijo + Celda(ac1, nr.Columna1, af1, nr.Fila1);
                }

                return prefijo + Celda(ac1, nr.Columna1, af1, nr.Fila1) + ":" + Celda(ac2, nr.Columna2, af2, nr.Fila2);
            }

            if (m.Groups["k1"].Success)
            {
                // Columnas enteras: solo cambian si se insertan o borran columnas enteras.
                if (op.Vertical || !op.Entero)
                {
                    return m.Value;
                }

                var a1 = m.Groups["k1"].Value.StartsWith('$');
                var a2 = m.Groups["k2"].Value.StartsWith('$');
                int k1;
                int k2;
                LibroConFormato.Referencia(m.Groups["k1"].Value.TrimStart('$') + "1", out _, out k1);
                LibroConFormato.Referencia(m.Groups["k2"].Value.TrimStart('$') + "1", out _, out k2);

                return op.MoverTramo(Math.Min(k1, k2), Math.Max(k1, k2)) is { } t
                    ? prefijo + (a1 ? "$" : string.Empty) + LibroConFormato.NombreColumna(t.A) + ":" + (a2 ? "$" : string.Empty) + LibroConFormato.NombreColumna(t.B)
                    : prefijo + "#REF!";
            }

            // Renglones enteros: solo con renglones enteros.
            if (!op.Vertical || !op.Entero)
            {
                return m.Value;
            }

            var b1 = m.Groups["r1"].Value.StartsWith('$');
            var b2 = m.Groups["r2"].Value.StartsWith('$');
            var f1 = int.Parse(m.Groups["r1"].Value.TrimStart('$'), InvC);
            var f2 = int.Parse(m.Groups["r2"].Value.TrimStart('$'), InvC);

            return op.MoverTramo(Math.Min(f1, f2), Math.Max(f1, f2)) is { } u
                ? prefijo + (b1 ? "$" : string.Empty) + u.A.ToString(InvC) + ":" + (b2 ? "$" : string.Empty) + u.B.ToString(InvC)
                : prefijo + "#REF!";
        });
    }

    private static void LeerCelda(string t, out bool absC, out int col, out bool absF, out int fil)
    {
        var m = Regex.Match(t, "^(\\$?)([A-Za-z]{1,3})(\\$?)(\\d+)$");
        absC = m.Groups[1].Value.Length > 0;
        absF = m.Groups[3].Value.Length > 0;
        LibroConFormato.Referencia(m.Groups[2].Value + "1", out _, out col);
        fil = int.Parse(m.Groups[4].Value, InvC);
    }

    private static string Celda(bool absC, int col, bool absF, int fil) =>
        (absC ? "$" : string.Empty) + LibroConFormato.NombreColumna(col) + (absF ? "$" : string.Empty) + fil.ToString(InvC);

    /// <summary>Despues de guardar: los corrimientos ya estan en el archivo.</summary>
    internal void CorrimientosGuardados() => _corrimientos.Clear();
}
