using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  EL FORMATO CONDICIONAL QUE PONE UNA MACRO
//
//  Las macros del libro de sismo (las irregularidades, DERIVAS) pintan el veredicto con formato
//  condicional: «CUMPLE» en verde, «NO CUMPLE» en rojo, «Pendiente» en amarillo (FormatConditions.Add
//  con xlCellValue o xlTextString). Antes eso mandaba el boton a Excel; ahora CadLink lo anota aqui y lo
//  guarda en el libro como Excel (<conditionalFormatting> en la hoja y un <dxf> en styles.xml), asi que
//  al exportar y al abrirlo en Excel se ve igual.
//
//  Como Excel:
//    - Range.FormatConditions son las reglas que tocan el rango, en orden de prioridad;
//    - .Add agrega una regla al final (la de menor prioridad) y la devuelve;
//    - .Delete quita el formato condicional de las celdas del rango (una regla que cubria mas celdas se
//      queda en las demas);
//    - las reglas que ya traia la hoja se conservan tal cual (su XML, su dxf), solo con su prioridad.
// ============================================================================

/// <summary>Una regla de formato condicional de una hoja (un &lt;cfRule&gt; con las celdas a las que se aplica).</summary>
internal sealed class ReglaCondicional
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public List<RangoCeldas> Rangos { get; set; } = new();

    /// <summary>El &lt;cfRule&gt; como lo traia la hoja (sin priority), o null en una regla de la macro.</summary>
    public string? XmlDeLaHoja { get; set; }

    /// <summary>cellIs, containsText, notContainsText, beginsWith, endsWith o expression.</summary>
    public string Tipo { get; set; } = "cellIs";

    /// <summary>El operador de cellIs (equal, between...) o el de los textos (containsText...).</summary>
    public string? Operador { get; set; }

    public List<string> Formulas { get; } = new();

    /// <summary>El texto de las reglas de texto (String:= de xlTextString).</summary>
    public string? Texto { get; set; }

    public bool PararSiCumple { get; set; }

    /// <summary>El formato de la regla: lo que se le pone con .Font y .Interior.</summary>
    public string? ColorFuente { get; set; }

    public bool? Negrita { get; set; }

    public bool? Cursiva { get; set; }

    public string? Relleno { get; set; }

    /// <summary>El dxf de styles.xml que le toco al guardar (o el que traia).</summary>
    public int? Dxf { get; set; }

    /// <summary>Se le cambio el formato: al guardar lleva un dxf nuevo.</summary>
    public bool FormatoCambio { get; set; }

    public ReglaCondicional Copia()
    {
        var r = new ReglaCondicional
        {
            Rangos = Rangos.ToList(),
            XmlDeLaHoja = XmlDeLaHoja,
            Tipo = Tipo,
            Operador = Operador,
            Texto = Texto,
            PararSiCumple = PararSiCumple,
            ColorFuente = ColorFuente,
            Negrita = Negrita,
            Cursiva = Cursiva,
            Relleno = Relleno,
            Dxf = Dxf,
            FormatoCambio = FormatoCambio,
        };
        r.Formulas.AddRange(Formulas);
        return r;
    }

    /// <summary>Las reglas de la hoja, leidas de su XML (en orden de prioridad).</summary>
    public static List<ReglaCondicional> Leer(string xmlHoja)
    {
        var res = new List<(int Prioridad, int Orden, ReglaCondicional Regla)>();
        var orden = 0;

        foreach (Match b in Regex.Matches(xmlHoja, "<conditionalFormatting\\b([^>]*)>(.*?)</conditionalFormatting>", RegexOptions.Singleline))
        {
            var sqref = LibroCalculo.Atributo(b.Groups[1].Value, "sqref") ?? string.Empty;
            var rangos = sqref.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => RangoCeldas.TryParse(t, out var r) ? r : (RangoCeldas?)null).OfType<RangoCeldas>().ToList();

            foreach (Match m in Regex.Matches(b.Groups[2].Value, "<cfRule\\b[^>]*?(?:/>|>.*?</cfRule>)", RegexOptions.Singleline))
            {
                var etiqueta = Regex.Match(m.Value, "^<cfRule\\b[^>]*>").Value;
                var prioridad = int.TryParse(LibroCalculo.Atributo(etiqueta, "priority"), NumberStyles.Integer, Inv, out var p) ? p : int.MaxValue;
                var regla = new ReglaCondicional
                {
                    Rangos = rangos.ToList(),
                    XmlDeLaHoja = Regex.Replace(m.Value, "^(<cfRule\\b[^>]*?)\\s+priority=\"[^\"]*\"", "$1"),
                    Tipo = LibroCalculo.Atributo(etiqueta, "type") ?? "cellIs",
                    Operador = LibroCalculo.Atributo(etiqueta, "operator"),
                    Texto = LibroCalculo.Atributo(etiqueta, "text") is { } tx ? System.Net.WebUtility.HtmlDecode(tx) : null,
                    Dxf = int.TryParse(LibroCalculo.Atributo(etiqueta, "dxfId"), NumberStyles.Integer, Inv, out var d) ? d : null,
                    PararSiCumple = LibroCalculo.Atributo(etiqueta, "stopIfTrue") == "1",
                };

                foreach (Match f in Regex.Matches(m.Value, "<formula>(.*?)</formula>", RegexOptions.Singleline))
                {
                    regla.Formulas.Add(System.Net.WebUtility.HtmlDecode(f.Groups[1].Value));
                }

                res.Add((prioridad, orden++, regla));
            }
        }

        return res.OrderBy(x => x.Prioridad).ThenBy(x => x.Orden).Select(x => x.Regla).ToList();
    }

    /// <summary>Los &lt;conditionalFormatting&gt; de la hoja: uno por regla, con su prioridad (1 = la primera).</summary>
    public static string Xml(IReadOnlyList<ReglaCondicional> reglas, EstilosDelLibro estilos)
    {
        var sb = new StringBuilder();
        var prioridad = 1;

        foreach (var r in reglas)
        {
            if (r.Rangos.Count == 0)
            {
                continue;
            }

            sb.Append("<conditionalFormatting sqref=\"").Append(string.Join(" ", r.Rangos.Select(Sqref))).Append("\">");
            sb.Append(r.Regla(prioridad++, estilos));
            sb.Append("</conditionalFormatting>");
        }

        return sb.ToString();
    }

    /// <summary>«B5» para una celda, «B5:I9» para un rango (como lo escribe Excel en sqref).</summary>
    private static string Sqref(RangoCeldas r) => r.Filas == 1 && r.Columnas == 1 ? LibroConFormato.NombreColumna(r.Columna1) + r.Fila1.ToString(Inv) : r.ToString();

    private string Regla(int prioridad, EstilosDelLibro estilos)
    {
        if (XmlDeLaHoja is not null && !FormatoCambio)
        {
            return Regex.Replace(XmlDeLaHoja, "^<cfRule\\b", "<cfRule priority=\"" + prioridad.ToString(Inv) + "\"");
        }

        if (FormatoCambio || Dxf is null)
        {
            Dxf = estilos.AgregarDxf(ColorFuente, Negrita, Cursiva, Relleno);
            FormatoCambio = false;
        }

        if (XmlDeLaHoja is not null)
        {
            // Una regla de la hoja a la que la macro le cambio el formato: la misma, con el dxf nuevo.
            var t = Regex.Replace(XmlDeLaHoja, "\\s+dxfId=\"[^\"]*\"", string.Empty);
            return Regex.Replace(t, "^<cfRule\\b", "<cfRule dxfId=\"" + Dxf.Value.ToString(Inv) + "\" priority=\"" + prioridad.ToString(Inv) + "\"");
        }

        var sb = new StringBuilder("<cfRule type=\"").Append(Tipo).Append("\" dxfId=\"").Append(Dxf.Value.ToString(Inv)).Append("\" priority=\"").Append(prioridad.ToString(Inv)).Append('"');

        if (PararSiCumple)
        {
            sb.Append(" stopIfTrue=\"1\"");
        }

        if (Operador is not null)
        {
            sb.Append(" operator=\"").Append(Operador).Append('"');
        }

        if (Texto is not null)
        {
            sb.Append(" text=\"").Append(SecurityElement.Escape(Texto)).Append('"');
        }

        sb.Append('>');

        foreach (var f in FormulasParaGuardar())
        {
            sb.Append("<formula>").Append(SecurityElement.Escape(f)).Append("</formula>");
        }

        return sb.Append("</cfRule>").ToString();
    }

    /// <summary>Las de una regla de texto las arma Excel con la primera celda del rango: NOT(ISERROR(SEARCH("No cumple",B5))).</summary>
    private IEnumerable<string> FormulasParaGuardar()
    {
        if (Texto is null || Rangos.Count == 0)
        {
            return Formulas;
        }

        var celda = LibroConFormato.NombreColumna(Rangos[0].Columna1) + Rangos[0].Fila1.ToString(Inv);
        var t = "\"" + Texto.Replace("\"", "\"\"") + "\"";

        return new[]
        {
            Tipo switch
            {
                "notContainsText" => $"ISERROR(SEARCH({t},{celda}))",
                "beginsWith" => $"LEFT({celda},LEN({t}))={t}",
                "endsWith" => $"RIGHT({celda},LEN({t}))={t}",
                _ => $"NOT(ISERROR(SEARCH({t},{celda})))",
            },
        };
    }

    /// <summary>Lo que queda de «r» sin las celdas de «quitar» (hasta cuatro rectangulos).</summary>
    public static IEnumerable<RangoCeldas> Restar(RangoCeldas r, RangoCeldas quitar)
    {
        if (!r.Toca(quitar))
        {
            yield return r;
            yield break;
        }

        if (quitar.Fila1 > r.Fila1)
        {
            yield return new RangoCeldas(r.Fila1, r.Columna1, quitar.Fila1 - 1, r.Columna2);
        }

        if (quitar.Fila2 < r.Fila2)
        {
            yield return new RangoCeldas(quitar.Fila2 + 1, r.Columna1, r.Fila2, r.Columna2);
        }

        var f1 = Math.Max(r.Fila1, quitar.Fila1);
        var f2 = Math.Min(r.Fila2, quitar.Fila2);

        if (quitar.Columna1 > r.Columna1)
        {
            yield return new RangoCeldas(f1, r.Columna1, f2, quitar.Columna1 - 1);
        }

        if (quitar.Columna2 < r.Columna2)
        {
            yield return new RangoCeldas(f1, quitar.Columna2 + 1, f2, r.Columna2);
        }
    }
}
