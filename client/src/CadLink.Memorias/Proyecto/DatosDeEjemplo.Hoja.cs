using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  ¿ESTE LIBRO TODAVÍA TIENE EL EJEMPLO DE SU HOJA DE LA EMPRESA?
//
//  Las hojas de la empresa (Plantillas/Hojas) traen un ejemplo lleno: la de trabes, una trabe de 25 × 50 con
//  sus momentos de una obra pasada («Trabe = Envolvente: C25, C26, …»). La copia de trabajo de un libro es esa
//  hoja byte por byte hasta que alguien escribe en ella, así que «es el ejemplo» quiere decir: sus datos son
//  los de su hoja de la empresa. Se compara celda por celda:
//    - donde la hoja de la empresa tiene un dato (o nada), el libro tiene el mismo dato (los números, con la
//      precisión de LibroCalculo.Iguales; los textos, sin los espacios de las orillas);
//    - donde la hoja de la empresa tiene una fórmula, el libro tiene la misma fórmula (un número escrito
//      encima, «escriba un número para forzarla», ya es un dato del ingeniero).
//  Los resultados de las fórmulas no cuentan: cambian con cualquier dato y ya está visto el dato.
//
//  Con «celdas» se mira solo una parte de la hoja: lo que dice cuál es el elemento. Los botones de trabes
//  (CadLinkTrabes.bas, por CreateObject("CadLink.Copias").Diferencia) miran las celdas que escribe un diseño
//  (el nombre, la ubicación, b, h, L, los momentos y cortantes con sus combinaciones, la envolvente a
//  décimos y el armado): si el ingeniero solo cambió f'c, los apoyos o Tu, la hoja sigue teniendo la trabe
//  de ejemplo, y el diseño se queda con lo que cambió. Sin «celdas», la hoja entera.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Si un libro todavía tiene los datos de ejemplo de su hoja de la empresa (Plantillas/Hojas).</summary>
public static partial class DatosDeEjemplo
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// El libro tiene, en esa hoja (en esas celdas, o en toda), los mismos datos que su hoja de la empresa: todavía es el
    /// ejemplo. Si alguno de los dos no tiene esa hoja, no se sabe: false.
    /// </summary>
    public static bool EsElEjemplo(LibroCalculo libro, LibroCalculo plantilla, string hoja, IEnumerable<RangoCeldas>? celdas = null) =>
        Diferencia(libro, plantilla, hoja, celdas) is null;

    /// <summary>Lo mismo, con los archivos y las celdas escritas como «F6, F7, AU7:AV17» (null o vacío: la hoja entera).</summary>
    public static bool EsElEjemplo(string libro, string plantilla, string hoja, string? celdas = null) =>
        EsElEjemplo(LibroCalculo.Abrir(libro), LibroCalculo.Abrir(plantilla), hoja, Celdas(celdas));

    /// <summary>
    /// La primera celda en que el libro no es el ejemplo, dicha para el ingeniero («TRABE!F25 = 30 (la hoja de la empresa:
    /// 25)»), o null si es el ejemplo. Las celdas se recorren por renglón y columna, para que la que se diga sea siempre la misma.
    /// </summary>
    public static string? Diferencia(LibroCalculo libro, LibroCalculo plantilla, string hoja, IEnumerable<RangoCeldas>? celdas = null)
    {
        if (libro.Hoja(hoja) is not { } hl)
        {
            return $"el libro no tiene la hoja {hoja}";
        }

        if (plantilla.Hoja(hoja) is not { } hp)
        {
            return $"la hoja de la empresa no tiene la hoja {hoja}";
        }

        IEnumerable<(int Fila, int Columna)> donde = celdas is null
            ? hl.Celdas.Keys.Concat(hp.Celdas.Keys).Distinct().Select(HojaCalculo.DeClave)
            : celdas.SelectMany(Recorrer).Distinct();

        foreach (var (f, c) in donde.OrderBy(x => x.Fila).ThenBy(x => x.Columna))
        {
            if (DiferenciaEn(libro, hl, plantilla, hp, f, c) is { } d)
            {
                return $"{hoja}!{LibroConFormato.NombreColumna(c)}{f} {d}";
            }
        }

        return null;
    }

    /// <summary>«F6, F7, AU7:AV17» → los rangos; lo que no se entiende se salta. Null o vacío: null (la hoja entera).</summary>
    public static IReadOnlyList<RangoCeldas>? Celdas(string? lista)
    {
        if (string.IsNullOrWhiteSpace(lista))
        {
            return null;
        }

        var res = new List<RangoCeldas>();

        foreach (var parte in lista.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = parte.Replace("$", string.Empty, StringComparison.Ordinal).Split(':');

            if (p.Length is 1 or 2 && LibroConFormato.Referencia(p[0], out var f1, out var c1) && f1 > 0 && c1 > 0)
            {
                if (p.Length == 1)
                {
                    res.Add(new RangoCeldas(f1, c1, f1, c1));
                }
                else if (LibroConFormato.Referencia(p[1], out var f2, out var c2) && f2 > 0 && c2 > 0)
                {
                    res.Add(new RangoCeldas(Math.Min(f1, f2), Math.Min(c1, c2), Math.Max(f1, f2), Math.Max(c1, c2)));
                }
            }
        }

        return res;
    }

    private static IEnumerable<(int Fila, int Columna)> Recorrer(RangoCeldas r)
    {
        for (var f = r.Fila1; f <= r.Fila2; f++)
        {
            for (var c = r.Columna1; c <= r.Columna2; c++)
            {
                yield return (f, c);
            }
        }
    }

    /// <summary>Lo que tiene de distinto esa celda («= 30 (la hoja de la empresa: 25)»), o null si es la misma.</summary>
    private static string? DiferenciaEn(LibroCalculo libro, HojaCalculo hl, LibroCalculo plantilla, HojaCalculo hp, int f, int c)
    {
        var k = HojaCalculo.Clave(f, c);
        hl.Celdas.TryGetValue(k, out var l);
        hp.Celdas.TryGetValue(k, out var p);

        if (p?.Formula == true)
        {
            if (l?.Formula != true)
            {
                return $"= {Dicho(l?.Valor)}, escrito encima de la fórmula de la hoja de la empresa";
            }

            var fl = libro.TextoDeFormula(hl, f, c);
            var fp = plantilla.TextoDeFormula(hp, f, c);
            return fl is not null && fp is not null && !string.Equals(Normal(fl), Normal(fp), StringComparison.OrdinalIgnoreCase)
                ? $"tiene la fórmula {fl} (la hoja de la empresa: {fp})"
                : null;
        }

        if (l?.Formula == true)
        {
            return $"tiene la fórmula {libro.TextoDeFormula(hl, f, c)} (la hoja de la empresa: {Dicho(p?.Valor)})";
        }

        var vl = l?.Valor is string sl ? sl.Trim() : l?.Valor;
        var vp = p?.Valor is string sp ? sp.Trim() : p?.Valor;
        return LibroCalculo.Iguales(vl, vp) ? null : $"= {Dicho(vl)} (la hoja de la empresa: {Dicho(vp)})";
    }

    private static string Normal(string formula) => formula.TrimStart('=').Replace(" ", string.Empty, StringComparison.Ordinal);

    private static string Dicho(object? v)
    {
        var t = v switch
        {
            null => "vacía",
            string { Length: 0 } => "vacía",
            double d => d.ToString("0.###", Inv),
            string s => "«" + s + "»",
            _ => Convert.ToString(v, Inv) ?? string.Empty,
        };

        return t.Length > 60 ? t[..57] + "…»" : t;
    }
}
