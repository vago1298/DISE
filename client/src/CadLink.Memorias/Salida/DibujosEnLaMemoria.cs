using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LOS DIBUJOS QUE HACE CADLINK DE LOS DATOS DE UNA HOJA, COMO FIGURAS DE LA MEMORIA
//
//  La vista de la hoja lleva dibujos que no estan en el libro: los arma CadLink con los datos (el
//  refuerzo del muro, la trabe con su armado...). El usuario pidio que la memoria tambien los lleve:
//  «en la memoria de calculo igual agrega imagenes de los Excel para rellenar». Aqui va la forma
//  general de que un dibujo de CadLink entre a la memoria, para que cada dibujo nuevo solo diga que
//  dibuja:
//
//    1. Un IDibujoDeLaMemoria dice, sin leer la hoja ni calcular, si una hoja puede llevar su dibujo
//       (PuedeLlevar) y, con la hoja calculada (HojaParaDibujar: el libro con lo que Excel tenga en
//       pantalla, como el diagrama 3D), sus figuras (Figuras): cada una, una o varias escenas 2D del
//       motor (Escena2D, en px) con su pie y, si se quiere, notas debajo.
//    2. Se registra en DibujosDeLaMemoria.Registrados (una linea).
//    3. La memoria pone cada figura numerada en su capitulo despues de los calculos de esa hoja (de su
//       ultima entrada, si sale en varios rangos), con su pie en el indice de figuras: en la vista
//       previa como SVG (SvgDeEscena) y en el Word como un EMF (EmfDeEscena), las escenas acomodadas
//       en renglones al ancho de la hoja (Disposicion). Se dibuja una vez por libro, hoja y valores.
//    4. La casilla de la seccion «Con sus dibujos de CadLink» (FuenteExcel.Diagramas, la misma del
//       diagrama 3D) los quita.
//
//  El primero es el refuerzo del muro (RefuerzoEnLaMemoria): una figura por lamina, despues de DATOS,
//  de cada hoja CS de Rev. Muros y de MURO de MUROS DE CONCRETO ARMADO. El mapa de las zonas sismicas
//  (MapaSismicoEnLaMemoria) va despues de la hoja de espectro y de su grafica, como croquis sin numero
//  (FiguraDeCadLink.Croquis). Los modos 1, 2 y 3 deformados en 3D (ModosEnLaMemoria) van debajo de la tabla de modos
//  de 2.3.3, como figuras numeradas; los desplazamientos de servicio y de colapso (DesplazamientosEnLaMemoria), con la
//  geometria de ese mismo modelo, debajo de sus tablas en 2.3.6 y 2.3.7.
// ============================================================================

/// <summary>Una figura que dibuja CadLink: sus escenas (en el orden en que se acomodan), su pie y lo que la define.</summary>
/// <param name="Pie">El pie, sin «Fig. 4.2».</param>
/// <param name="Escenas">Los dibujos, en px; se acomodan en renglones al ancho de la hoja.</param>
/// <param name="Huella">Lo que cambia el dibujo (para no rehacer el HTML).</param>
public sealed record FiguraDeCadLink(string Pie, IReadOnlyList<Escena2D> Escenas, string Huella)
{
    /// <summary>Las notas que van debajo del pie (las de la norma, con su CUMPLE / NO CUMPLE).</summary>
    public IReadOnlyList<string> Notas { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Va como croquis, sin numero ni pie y fuera del indice de figuras (BloqueCroquis, una escena tras otra), como los croquis
    /// de las hojas: el mapa de las zonas sismicas. False = figura numerada.
    /// </summary>
    public bool Croquis { get; init; }

    /// <summary>Una figura del modelo (los modos y los desplazamientos, ronda 26): va del alto en que caben dos con su pie en una hoja (DosPorHoja).</summary>
    public bool DosPorHoja { get; init; }

    /// <summary>
    /// Lo mas alto que va, pt, o null (el de siempre). Ronda 27: el corte de las capas de un sistema del analisis de cargas, para que
    /// su subtitulo, el corte con su pie y su tabla quepan juntos en una hoja.
    /// </summary>
    public double? AltoMaximoPt { get; init; }

    /// <summary>
    /// Ronda 28: va numerada y en el indice de figuras (lo de siempre). False: su pie va sin numero ni campo SEQ, asi que no entra al
    /// indice ni gasta numero («en el índice, las figuras de los tableros no las pongas»).
    /// </summary>
    public bool EnElIndice { get; init; } = true;

    /// <summary>
    /// Ronda 28: una tabla de la memoria (una tabla de Word, no una imagen) que va en lugar de las escenas: el pie va arriba de ella y se
    /// queda con ella (keepNext). Las notas van debajo de la tabla.
    /// </summary>
    public Excel.TablaMemoria? Tabla { get; init; }

    /// <summary>
    /// Ronda 28: empieza hoja (pageBreakBefore en el Word, hoja nueva en la vista previa) si no va ya al principio de una: las plantas y los
    /// tableros de las losas, para que cada par (PISO 1 y PISO 2) quede en su hoja.
    /// </summary>
    public bool HojaNueva { get; init; }
}

/// <summary>Una hoja de la memoria, calculada, para que un dibujo de CadLink la lea.</summary>
public sealed class HojaParaDibujar
{
    internal HojaParaDibujar(string ruta, LibroConFormato libro, HojaConFormato hoja, LibroCalculo calculo)
    {
        Ruta = ruta;
        Libro = libro;
        Hoja = hoja;
        Calculo = calculo;
    }

    /// <summary>El libro en la carpeta de la memoria.</summary>
    public string Ruta { get; }

    /// <summary>El libro con su formato (nombres, estilos, dibujos).</summary>
    public LibroConFormato Libro { get; }

    public HojaConFormato Hoja { get; }

    /// <summary>El calculo del libro, con los datos que Excel tiene en pantalla si esta abierto (el archivo no se toca).</summary>
    public LibroCalculo Calculo { get; }

    /// <summary>
    /// Los rangos de la hoja que lleva la seccion (sus entradas: «B1:J35» los desplazamientos de servicio), o null si va toda la
    /// hoja. Un dibujo que depende de la parte de la hoja (los desplazamientos de servicio o de colapso) dibuja solo esa.
    /// </summary>
    public IReadOnlyList<RangoCeldas>? Rangos { get; init; }

    /// <summary>Los demas libros de la memoria (rutas completas, en el orden de las secciones): el de los modos da el modelo a los desplazamientos.</summary>
    public IReadOnlyList<string> OtrosLibros { get; init; } = Array.Empty<string>();

    /// <summary>Ronda 25: «Figuras 3D» de la memoria (ProyectoMemoria.Figuras3D: «lineas», «extruido» o null = lo de la hoja).</summary>
    public string? Estilo3D { get; init; }

    /// <summary>Abre un libro de la memoria con la cache del armador (o null: se abre aparte).</summary>
    internal Func<string, LibroConFormato?>? AbrirLibro { get; init; }
}

/// <summary>Un dibujo de CadLink que puede ir en la memoria (ver el encabezado del archivo).</summary>
public interface IDibujoDeLaMemoria
{
    /// <summary>Para los avisos: «el refuerzo del muro».</summary>
    string Nombre { get; }

    /// <summary>¿La hoja (por su nombre) puede llevar este dibujo? Sin leerla ni calcular: por los nombres del libro o los de sus hojas.</summary>
    bool PuedeLlevar(LibroConFormato libro, string hoja);

    /// <summary>Las figuras de la hoja (ninguna si no lleva). Lo que no se puede dibujar va en «avisos».</summary>
    IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos);
}

/// <summary>Una figura de CadLink en la memoria, numerada, despues de los calculos de su hoja.</summary>
public sealed record BloqueDibujo(FiguraDeCadLink Figura, string Numero, string Pie, string Libro, string Hoja) : BloqueFigura(Numero, Pie);

/// <summary>Donde va cada escena de una figura: su esquina en px, y la escala del lienzo en el papel.</summary>
public sealed record DisposicionDeFigura(double PtPorPx, double AnchoPx, double AltoPx, IReadOnlyList<(double X, double Y)> Lugares)
{
    public double AnchoPt => AnchoPx * PtPorPx;

    public double AltoPt => AltoPx * PtPorPx;
}

public static class DibujosDeLaMemoria
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Los dibujos de CadLink que van en la memoria. Uno nuevo se agrega aqui.</summary>
    public static readonly IReadOnlyList<IDibujoDeLaMemoria> Registrados = new IDibujoDeLaMemoria[]
    {
        new RefuerzoEnLaMemoria(),
        new MapaSismicoEnLaMemoria(),
        new ModosEnLaMemoria(),
        new DesplazamientosEnLaMemoria(),
        // Ronda 27: la planta, los tableros y los resultados de las losas leidas de ETABS o SAP2000.
        new LosasEnLaMemoria(),
    };

    /// <summary>Lo que va entre dos escenas, px.</summary>
    public const double Separacion = 12;

    /// <summary>La escala de la pantalla: 96 px por pulgada, 0.75 pt por px. Mas grande no se hace.</summary>
    public const double PtPorPxMaximo = 0.75;

    /// <summary>Lo que cabe a lo alto con su pie y sus notas, pt.</summary>
    public const double AltoMaximoPt = 520;

    /// <summary>¿El libro lleva algun dibujo de CadLink en alguna hoja? (para mostrar la casilla).</summary>
    public static bool AlgunoEn(LibroConFormato libro)
    {
        ArgumentNullException.ThrowIfNull(libro);
        return libro.Hojas.Any(h => Registrados.Any(d => d.PuedeLlevar(libro, h.Nombre)));
    }

    /// <summary>
    /// Las escenas en renglones, de izquierda a derecha, cada renglon centrado, al ancho de la hoja: a 0.75 pt por px
    /// si caben, o mas chicas para que quepan a lo ancho y a lo alto.
    /// </summary>
    public static DisposicionDeFigura Disposicion(FiguraDeCadLink f, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(f);
        var anchoPx = anchoUtilPt / PtPorPxMaximo;
        var renglones = new List<List<int>>();
        var ancho = 0.0;

        for (var i = 0; i < f.Escenas.Count; i++)
        {
            var e = f.Escenas[i];

            if (renglones.Count == 0 || ancho + Separacion + e.Ancho > anchoPx)
            {
                renglones.Add(new List<int> { i });
                ancho = e.Ancho;
            }
            else
            {
                renglones[^1].Add(i);
                ancho += Separacion + e.Ancho;
            }
        }

        var lugares = new (double X, double Y)[f.Escenas.Count];
        var anchoLienzo = renglones.Select(r => r.Sum(i => f.Escenas[i].Ancho) + Separacion * (r.Count - 1)).DefaultIfEmpty(1).Max();
        var y = 0.0;

        foreach (var r in renglones)
        {
            var w = r.Sum(i => f.Escenas[i].Ancho) + Separacion * (r.Count - 1);
            var x = (anchoLienzo - w) / 2;
            var alto = r.Max(i => f.Escenas[i].Alto);

            foreach (var i in r)
            {
                lugares[i] = (x, y + ((alto - f.Escenas[i].Alto) / 2));
                x += f.Escenas[i].Ancho + Separacion;
            }

            y += alto + Separacion;
        }

        var altoLienzo = Math.Max(1, y - Separacion);
        anchoLienzo = Math.Max(1, anchoLienzo);
        var altoMaximo = f.DosPorHoja ? Math.Min(AltoMaximoPt, Salida.DosPorHoja.AltoMaximoPt(f.Pie, anchoUtilPt: anchoUtilPt, notas: f.Notas)) : AltoMaximoPt;

        if (f.AltoMaximoPt is > 0 and var propio)
        {
            altoMaximo = Math.Min(altoMaximo, propio);
        }
        var k = Math.Min(PtPorPxMaximo, Math.Min(anchoUtilPt / anchoLienzo, altoMaximo / altoLienzo));
        return new DisposicionDeFigura(k, anchoLienzo, altoLienzo, lugares);
    }

    // ---------------------------------------------------------------- la vista previa

    private static readonly object Candado = new();
    private static readonly LinkedList<(string Clave, string Html)> Hechas = new();

    /// <summary>La figura para la vista previa: sus SVG en su lugar, el pie «Fig. 4.2 …» (id «f-4.2») y sus notas.</summary>
    public static string Html(BloqueDibujo b, double anchoUtilPt)
    {
        ArgumentNullException.ThrowIfNull(b);
        var d = Disposicion(b.Figura, anchoUtilPt);
        var clave = b.Figura.Huella + "|" + b.Numero + "|" + b.Pie + "|" + d.PtPorPx.ToString("R", Inv);

        lock (Candado)
        {
            if (Hechas.FirstOrDefault(x => x.Clave == clave) is { Html: { } ya })
            {
                return ya;
            }
        }

        var sb = new StringBuilder(256 * 1024);

        // Ronda 28: una tabla (de la memoria, no un dibujo): su pie arriba; la tabla la pone el armador enseguida (BloqueTabla).
        if (b.Figura.Escenas.Count == 0)
        {
            return "<p class=\"pie-tabla junto\"" + (b.Numero.Length > 0 ? " id=\"f-" + H(b.Numero) + "\"" : string.Empty) + ">" + (b.Numero.Length > 0 ? "Fig. " + H(b.Numero) + " " : string.Empty) + H(b.Pie) + "</p>";
        }

        sb.Append("<figure").Append(b.Numero.Length > 0 ? " id=\"f-" + H(b.Numero) + "\"" : string.Empty).Append(b.Figura.DosPorHoja ? " class=\"dibujo-cadlink modelo\">" : " class=\"dibujo-cadlink\">")
          .Append("<div style=\"position:relative;margin:0 auto;width:").Append(Pt(d.AnchoPt)).Append(";height:").Append(Pt(d.AltoPt)).Append("\">");

        for (var i = 0; i < b.Figura.Escenas.Count; i++)
        {
            var e = b.Figura.Escenas[i];
            var (x, y) = d.Lugares[i];
            var svg = Cabeza.Replace(SvgDeEscena.Escribir(e), _ => "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(b.Pie) + "\" width=\"100%\" height=\"100%\"", 1)
                .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
                .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);
            sb.Append("<div style=\"position:absolute;left:").Append(Pt(x * d.PtPorPx)).Append(";top:").Append(Pt(y * d.PtPorPx))
              .Append(";width:").Append(Pt(e.Ancho * d.PtPorPx)).Append(";height:").Append(Pt(e.Alto * d.PtPorPx)).Append("\">")
              .Append(svg.TrimEnd()).Append("</div>");
        }

        sb.Append("</div><figcaption>").Append(b.Numero.Length > 0 ? "Fig. " + H(b.Numero) + " " : string.Empty).Append(H(b.Pie)).Append("</figcaption>");

        foreach (var n in b.Figura.Notas)
        {
            sb.Append("<p class=\"nota-dibujo\">").Append(H(n)).Append("</p>");
        }

        sb.Append("</figure>");
        var html = sb.ToString();

        lock (Candado)
        {
            Hechas.AddFirst((clave, html));

            while (Hechas.Count > 12)
            {
                Hechas.RemoveLast();
            }
        }

        return html;
    }

    private static readonly Regex Cabeza = new("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"[^\"]*\" height=\"[^\"]*\"", RegexOptions.CultureInvariant);

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Pt(double v) => Math.Round(v, 2).ToString("0.##", Inv) + "pt";

    // ---------------------------------------------------------------- el Word

    /// <summary>El EMF de la figura, con las mismas escenas en el mismo lugar que la vista previa; mide d.AnchoPt × d.AltoPt.</summary>
    public static byte[] Emf(BloqueDibujo b, DisposicionDeFigura d)
    {
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(d);
        var escenas = b.Figura.Escenas.Select((e, i) => new EscenaEnLienzo(e, d.Lugares[i].X, d.Lugares[i].Y)).ToList();
        return EmfDeEscena.Escribir(escenas, d.AnchoPx, d.AltoPx, d.AnchoPt, $"Fig. {b.Numero} {b.Pie}");
    }
}

/// <summary>
/// El refuerzo del muro (RefuerzoDeHoja, DibujoDeRefuerzo) como figuras de la memoria: una por lamina (las varillas en
/// las juntas, la malla electrosoldada o el muro de concreto armado), con las notas de la norma debajo.
/// </summary>
internal sealed class RefuerzoEnLaMemoria : IDibujoDeLaMemoria
{
    public string Nombre => "el dibujo del refuerzo del muro";

    public bool PuedeLlevar(LibroConFormato libro, string hoja)
    {
        // Muro de concreto armado: la hoja de los nombres mc_* (MURO).
        if (libro.Nombres.TryGetValue("mc_Lw", out var lw) && string.Equals(lw.Hoja, hoja, StringComparison.OrdinalIgnoreCase)
            && libro.Nombres.ContainsKey("mc_bx"))
        {
            return true;
        }

        // Rev. Muros: DATOS y las hojas CS (cortante sismico), en un libro con DATOS.
        var n = RefuerzoDeHoja.Normal(hoja);
        return libro.Hojas.Any(h => RefuerzoDeHoja.Normal(h.Nombre) == "DATOS") && (n == "DATOS" || n.StartsWith("CS", StringComparison.Ordinal));
    }

    public IReadOnlyList<FiguraDeCadLink> Figuras(HojaParaDibujar hoja, List<string> avisos)
    {
        var parte = RefuerzoDeHoja.Leer(hoja.Calculo, hoja.Libro, hoja.Hoja, vivos: null);

        if (parte is null)
        {
            return Array.Empty<FiguraDeCadLink>();
        }

        if (parte.Aviso is { } aviso)
        {
            avisos.Add(aviso);
            return Array.Empty<FiguraDeCadLink>();
        }

        var res = new List<FiguraDeCadLink>();

        foreach (var l in DibujoDeRefuerzo.Laminas(parte))
        {
            var pie = string.IsNullOrWhiteSpace(parte.Subtitulo) ? l.Titulo : $"{l.Titulo}: {Minuscula(parte.Subtitulo)}";
            var notas = l.Notas.Select(n => n.Estado switch
            {
                "cumple" => n.Texto + " CUMPLE.",
                "no-cumple" => n.Texto + " NO CUMPLE.",
                _ => n.Texto,
            }).ToList();
            res.Add(new FiguraDeCadLink(pie, l.Dibujos.Select(x => x.Escena).ToList(), parte.Huella + "|" + l.Clave) { Notas = notas });
        }

        return res;
    }

    private static string Minuscula(string s) => s.Length > 1 && char.IsUpper(s[0]) && !char.IsUpper(s[1]) ? char.ToLowerInvariant(s[0]) + s[1..] : s;
}
