using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL ARMADO DE LA TRABE COMO FIGURA DE LA MEMORIA
//
//  Cada hoja TRABE que sale en la memoria (la reconoce TrabeDeHoja por sus rotulos: tambien sus copias) lleva,
//  despues de sus calculos, una figura numerada con el dibujo de su armado: el alzado entre paños arriba y los
//  tres cortes (A-A, B-B, C-C) lado a lado abajo, las mismas escenas que la vista de la hoja
//  (DibujoDeRefuerzo.LaminaDeTrabe), dibujadas al ancho de la memoria. En SVG en la vista previa y en EMF en
//  el Word (EmfDeEscena), como el diagrama de interaccion (DiagramaEnLaMemoria): lo que se ve en la vista
//  previa es lo que sale en el Word.
//
//  LA DISPOSICION. El alzado de 700 px y los cortes de (700 − 2 × 12)/3 px; en los 504 pt de la hoja carta
//  quedan a 0.72 pt por px: la letra de las cotas (10.5 px) sale de 7.6 pt. Con su pie, la figura cabe a lo
//  alto de la hoja (ArmadorMemoria.AltoUtilPt): si no, se achica.
//
//  LOS VALORES son los de la memoria: los del libro guardado y, si esta abierto en Excel, los datos que Excel
//  tiene en pantalla (se escriben en un calculo aparte del libro; el archivo no se toca), como el diagrama.
//  Se enciende y se apaga con la misma opcion que el diagrama, FuenteExcel.Diagramas (encendida por omision).
//
//  Escrito para CadLink sobre DiagramaEnLaMemoria; el dibujo es el de DibujoDeRefuerzo.Trabe (adaptado de
//  STRUCTURAL DESIGN).
// ============================================================================

/// <summary>El armado de la trabe de una hoja TRABE como figura numerada despues de sus calculos (TrabeEnLaMemoria).</summary>
public sealed record BloqueDibujoDeTrabe(TrabeDeConcreto Trabe, string Numero, string Pie, string Libro, string Hoja) : BloqueFigura(Numero, Pie);

/// <summary>Donde va cada dibujo de la figura de la trabe (px del lienzo) y cuantos puntos mide cada px.</summary>
public sealed record DisposicionDeTrabe(double PtPorPx, double AnchoPx, double AltoPx, IReadOnlyList<EscenaEnLienzo> Escenas)
{
    public double AnchoPt => AnchoPx * PtPorPx;

    public double AltoPt => AltoPx * PtPorPx;
}

/// <summary>La figura del armado de la trabe: su disposicion, su HTML (vista previa) y su EMF (Word).</summary>
public static class TrabeEnLaMemoria
{
    /// <summary>El ancho del alzado en la figura, px.</summary>
    public const double AnchoPx = 700;

    /// <summary>Entre el alzado y los cortes, px.</summary>
    public const double Separacion = 10;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los dibujos de la trabe acomodados en una hoja de <paramref name="anchoUtilPt"/> de ancho util.</summary>
    public static DisposicionDeTrabe Disposicion(TrabeDeConcreto t, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(t);
        var ancho = double.IsFinite(anchoUtilPt) && anchoUtilPt > 0 ? anchoUtilPt : EscalaTabla.AnchoUtilCartaPt;
        var anchoCorte = (AnchoPx - (2 * DibujoDeRefuerzo.EntreCortes)) / 3;
        var lamina = DibujoDeRefuerzo.LaminaDeTrabe(t, AnchoPx, anchoCorte);
        var alzado = lamina.Dibujos[0].Escena;
        var escenas = new List<EscenaEnLienzo> { new(alzado, 0, 0) };
        var y = alzado.Alto + Separacion;
        var altoCortes = 0.0;

        for (var i = 1; i < lamina.Dibujos.Count; i++)
        {
            var e = lamina.Dibujos[i].Escena;
            escenas.Add(new EscenaEnLienzo(e, (i - 1) * (anchoCorte + DibujoDeRefuerzo.EntreCortes), y));
            altoCortes = Math.Max(altoCortes, e.Alto);
        }

        var alto = Math.Ceiling(y + altoCortes);
        var k = ancho / AnchoPx;
        var maximo = ArmadorMemoria.AltoUtilPt - DiagramaEnLaMemoria.AltoDelPiePt;
        return new DisposicionDeTrabe(alto * k > maximo ? maximo / alto : k, AnchoPx, alto, escenas);
    }

    /// <summary>
    /// «Armado de la trabe de 25 × 50 cm, L = 8.00 m entre ejes (Piso Story1 · BEAM 1): alzado y cortes».
    /// </summary>
    public static string Pie(TrabeDeConcreto t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var donde = t.Ubicacion.Trim();
        return $"Armado de la trabe de {Cm(t.B)} × {Cm(t.H)} cm, L = {(t.L / 100).ToString("0.00", Inv)} m entre ejes" +
               (donde.Length > 0 ? $" ({donde})" : string.Empty) + ": alzado y cortes";
    }

    // ---------------------------------------------------------------- la vista previa (HTML)

    /// <summary>La figura para la vista previa: los SVG en su lugar (los mismos que en el Word) y el pie, con el id «f-4.1».</summary>
    public static string Html(BloqueDibujoDeTrabe b, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(b);
        var d = Disposicion(b.Trabe, anchoUtilPt);
        var sb = new StringBuilder(256 * 1024);
        sb.Append("<figure id=\"f-").Append(H(b.Numero)).Append("\" class=\"trabe\">")
          .Append("<div style=\"position:relative;margin:0 auto;width:").Append(Pt(d.AnchoPt)).Append(";height:").Append(Pt(d.AltoPt)).Append("\">");

        for (var i = 0; i < d.Escenas.Count; i++)
        {
            Lienzo(sb, d.Escenas[i], d.PtPorPx, i == 0 ? "Alzado de la trabe" : $"Corte {(char)('A' + i - 1)}-{(char)('A' + i - 1)} de la trabe");
        }

        return sb.Append("</div><figcaption>Fig. ").Append(H(b.Numero)).Append(' ').Append(H(b.Pie)).Append("</figcaption></figure>").ToString();
    }

    private static void Lienzo(StringBuilder sb, EscenaEnLienzo e, double k, string nombre)
    {
        var svg = SvgDeEscena.Escribir(e.Escena);
        var cabeza = "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(nombre) + "\" width=\"100%\" height=\"100%\"";
        svg = CabezaDelSvg.Replace(svg, _ => cabeza, 1)
            .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
            .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);
        sb.Append("<div style=\"position:absolute;left:").Append(Pt(e.X * k)).Append(";top:").Append(Pt(e.Y * k))
          .Append(";width:").Append(Pt(e.Escena.Ancho * k)).Append(";height:").Append(Pt(e.Escena.Alto * k)).Append("\">")
          .Append(svg.TrimEnd()).Append("</div>");
    }

    private static readonly Regex CabezaDelSvg = new("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"[^\"]*\" height=\"[^\"]*\"", RegexOptions.CultureInvariant);

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Pt(double v) => Math.Round(v, 2).ToString("0.##", Inv) + "pt";

    private static string Cm(double v) => Math.Round(v, 1).ToString("0.#", Inv);

    // ---------------------------------------------------------------- el Word (EMF)

    /// <summary>El EMF de la figura (las mismas escenas que la vista previa) y lo que mide en el papel, pt.</summary>
    public static (byte[] Emf, double AnchoPt, double AltoPt) Emf(BloqueDibujoDeTrabe b, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(b);
        var d = Disposicion(b.Trabe, anchoUtilPt);
        return (EmfDeEscena.Escribir(d.Escenas, d.AnchoPx, d.AltoPx, d.AnchoPt, $"Fig. {b.Numero} {b.Pie}"), d.AnchoPt, d.AltoPt);
    }
}

public sealed partial class ArmadorMemoria
{
    /// <summary>
    /// Despues de los calculos de la entrada <paramref name="i"/> de la seccion: si es la ultima de una hoja TRABE (por
    /// sus rotulos), la figura de su armado, numerada. Con «Diagramas» apagado, nada.
    /// </summary>
    private void TrabeDespues(MemoriaArmada doc, string ruta, LibroConFormato libro, IReadOnlyList<HojaIncluida> hojas, int i, FuenteExcel f,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, string numero, string titulo, Func<string> siguienteFigura)
    {
        if (!f.Diagramas || i < 0 || i >= hojas.Count || hojas[i].Grafico is { Length: > 0 } || libro.Hoja(hojas[i].Nombre) is not { } hoja)
        {
            return;
        }

        // Si la hoja sale en varios rangos, la figura va despues del ultimo.
        for (var j = i + 1; j < hojas.Count; j++)
        {
            if (hojas[j].Grafico is not { Length: > 0 } && ReferenceEquals(libro.Hoja(hojas[j].Nombre), hoja))
            {
                return;
            }
        }

        if (!TrabeDeHoja.EsTrabe(hoja))
        {
            return;
        }

        var parte = Trabe(ruta, libro, hoja, vivos, out var error);

        if (parte?.Trabe is not { } trabe)
        {
            Avisar(doc, $"{numero} {titulo}: el armado de la trabe de la hoja «{hoja.Nombre}» no sale" + (error is null ? "." : $": {error}"));
            return;
        }

        foreach (var nota in parte.Notas)
        {
            Avisar(doc, $"{numero} {titulo}: armado de la trabe («{hoja.Nombre}»): {nota}");
        }

        var bloque = new BloqueDibujoDeTrabe(trabe, siguienteFigura(), TrabeEnLaMemoria.Pie(trabe), Path.GetFileName(ruta), hoja.Nombre);
        doc.Cuerpo.Add(bloque);
        doc.Figuras.Add(bloque);
    }

    /// <summary>La trabe de la hoja con los valores de la memoria (el libro guardado y, si esta abierto, los datos de Excel).</summary>
    private RefuerzoMuroApp? Trabe(string ruta, LibroConFormato libro, HojaConFormato hoja,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, out string? error)
    {
        error = null;
        var cual = Clave(ruta) + "|" + hoja.Nombre;
        var enVivo = DatosEnVivo(ruta, vivos);
        string firma;

        try
        {
            var fi = new FileInfo(ruta);
            firma = fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + fi.Length.ToString(CultureInfo.InvariantCulture) + "|" + Huella(enVivo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return null;
        }

        lock (_candado)
        {
            if (_trabesPartes.TryGetValue(cual, out var ya) && ya.Firma == firma)
            {
                return ya.Parte;
            }
        }

        LibroCalculo calc;

        try
        {
            calc = LibroCalculo.Abrir(ruta);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException or InvalidOperationException)
        {
            error = $"no se pudo leer «{Path.GetFileName(ruta)}» ({ex.Message}).";
            return null;
        }

        foreach (var ((h, fl, c), v) in enVivo)
        {
            if (v is ErrorExcel || calc.Hoja(h) is null || calc.EsFormula(h, fl, c) || LibroCalculo.Iguales(calc.Valor(h, fl, c), v))
            {
                continue;
            }

            calc.Escribir(h, fl, c, ComoSeEscribe(v), out _);
        }

        var parte = TrabeDeHoja.Leer(calc, hoja, vivos: null);

        lock (_candado)
        {
            _trabesPartes[cual] = (firma, parte);
        }

        return parte;
    }

    /// <summary>Las trabes ya leidas, por libro y hoja: su firma (archivo y valores de Excel) y lo leido.</summary>
    private readonly Dictionary<string, (string Firma, RefuerzoMuroApp? Parte)> _trabesPartes = new(StringComparer.Ordinal);
}
