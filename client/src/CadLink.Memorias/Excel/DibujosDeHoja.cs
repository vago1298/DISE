using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CadLink.Memorias.Excel;

// ============================================================================
//  LOS DIBUJOS DE UNA HOJA, DIBUJADOS POR CADLINK (DRAWINGML A SVG, SIN EXCEL)
//
//  Los libros traen dibujos que no son celdas: croquis hechos con formas (la zapata con su
//  armado y sus cotas, el tablero de la losa, las conexiones de acero con sus tornillos),
//  cuadros de texto (algunos con ecuaciones de Office), textos ligados a una celda (la cota que
//  dice «S1 = 6.5 cm» sale de =C365) e imagenes pegadas. Hasta ahora solo las imagenes PNG se
//  veian sin Excel (ImagenesDeHoja); las formas las dibujaba Excel por COM
//  (ExcelMotor.ImagenesDeFormas), y la hoja como app no mostraba ninguna. Aqui CadLink las dibuja
//  el mismo, en SVG, leyendo el dibujo de la hoja (xl/drawings/drawingN.xml, sus relaciones y
//  xl/media) y el tema del libro (xl/theme/theme1.xml: colores, letras y gruesos de linea).
//
//  QUE SE DIBUJA. Se midio antes en los libros de Plantillas/Hojas: 7 003 formas de hoja (los 291
//  «RELL_» de MODOS DE VIBRACION son de la grafica, c:userShapes, y van con ella), 4 441 trazos
//  propios (custGeom) solo con moveTo/lnTo/close, rectangulos, elipses, rectangulos redondeados y
//  lineas, puntas triangulo y ovalo (casi todas «sm»), guiones, colores del tema con shade y alpha,
//  700 textos ligados, 144 grupos (con chOff/chExt), 40 imagenes PNG, 6 ecuaciones y casi nada de
//  giro. De ahi lo que se sabe hacer:
//    - las tres anclas (twoCellAnchor, oneCellAnchor y absoluteAnchor) con las anchuras de
//      columna y alturas de renglon de LibroConFormato (lo oculto mide 0), como Anclas;
//    - grupos anidados: los hijos viven en el espacio chOff/chExt del grupo y se llevan a su
//      off/ext; giro y espejo (rot, flipH, flipV) de formas y grupos;
//    - las figuras de Office que usan los libros (rect, roundRect, ellipse, line) y otras comunes
//      (conectores, triangulos, rombo, flechas de bloque, llaves, arco), y los trazos propios
//      (custGeom: moveTo, lnTo, cubicBezTo, quadBezTo, arcTo, close; cada path con su w/h y si se
//      rellena o se traza);
//    - relleno (solidFill, noFill, el del grupo; gradFill y pattFill con su color de en medio) y,
//      si la forma no trae el suyo, el de su estilo (xdr:style: fillRef y lnRef sobre el tema);
//    - linea: grueso, color y opacidad, guiones (prstDash: multiplos del grueso), uniones,
//      remates y puntas (headEnd al principio del trazo, tailEnd al final) con su tamaño;
//    - imagenes (xdr:pic) como data: dentro del SVG, con su recorte (srcRect);
//    - texto (DibujosDeHoja.Texto.cs): margenes, anclaje, ajuste, parrafos, letras, sub y
//      superindices, textos ligados y ecuaciones.
//  Lo que no: los botones de macro (cualquier forma del ancla con macro: son BotonesMacro), las
//  formas ocultas y los controles de formulario (ocultos tambien), las graficas (graphicFrame: en
//  la app ya salen en vivo, GraficaApp) y las imagenes que el navegador no muestra (EMF, WMF,
//  TIFF): se omiten y se dice en Avisos. Nada de esto truena: un ancla que no se entiende se deja
//  fuera con su aviso.
//
//  COORDENADAS. Todo se dibuja en puntos de la hoja, desde la esquina de A1: la caja del ancla
//  sale de la rejilla de la hoja y la forma de arriba (su off/ext) se lleva a esa caja; los hijos
//  con la matriz de cada grupo. Los puntos se transforman aqui (no con transform= del SVG) para
//  que los gruesos de linea, las puntas y los tamaños de letra queden absolutos, como en Office:
//  agrandar un grupo no engorda sus lineas. Asi un mismo dibujo sirve para las dos vistas: la app
//  junta los que se tocan en una figura (FiguraDeDibujos) y la vista como hoja pone cada ancla en
//  su lugar (ParaLaVista).
//
//  UNA VEZ POR HOJA. Conexiones de Acero trae 4 557 formas y la app se arma con cada dato: el SVG
//  de cada hoja se hace una vez y se guarda, por libro, hoja y la huella de lo que lo define (el
//  dibujo, sus relaciones, el tema, y las anchuras y alturas de la rejilla). Guardar el libro con
//  un dato nuevo no cambia la huella y no rehace nada; solo cambian los textos ligados, que no van
//  dentro: el SVG guardado son trozos con un hueco por texto ligado (TextoLigado), y quien lo pinta
//  pone en cada hueco el texto que muestra la celda en ese momento.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un rectangulo en la hoja, en puntos desde la esquina de A1.</summary>
public readonly record struct Caja(double X, double Y, double Ancho, double Alto)
{
    public double X2 => X + Ancho;

    public double Y2 => Y + Alto;

    public static Caja Entre(double x1, double y1, double x2, double y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));

    public Caja Union(Caja o) => Entre(Math.Min(X, o.X), Math.Min(Y, o.Y), Math.Max(X2, o.X2), Math.Max(Y2, o.Y2));

    public Caja Crecer(double m) => new(X - m, Y - m, Ancho + 2 * m, Alto + 2 * m);

    /// <summary>Se tocan o se enciman (con «tolerancia» puntos de holgura).</summary>
    public bool Toca(Caja o, double tolerancia = 0) =>
        o.X <= X2 + tolerancia && o.X2 >= X - tolerancia && o.Y <= Y2 + tolerancia && o.Y2 >= Y - tolerancia;
}

/// <summary>
/// Un texto de un dibujo ligado a una celda (textlink="$C$5", a:fld type="TxLink"): Excel muestra
/// el texto de la celda con su formato. «Indice»: su numero en la hoja (el id de la pagina);
/// «Guardado»: el texto que Excel guardo en el dibujo la ultima vez, para cuando no hay quien diga
/// el de ahora.
/// </summary>
public sealed record TextoLigado(int Indice, string Hoja, int Fila, int Columna, string Guardado);

/// <summary>Cuantas formas hay en el dibujo de una hoja y que paso con ellas.</summary>
/// <param name="Hay">Formas (sp, cxnSp, pic) en el dibujo, dentro de grupos tambien.</param>
/// <param name="Salen">Las que CadLink dibujo.</param>
/// <param name="Botones">Las de un ancla con macro (las dibuja BotonesMacro, como botones).</param>
/// <param name="Ocultas">Ocultas o controles de formulario (estos van ocultos en el dibujo).</param>
/// <param name="Graficas">Graficas (graphicFrame): la app las dibuja en vivo; no se cuentan en Hay.</param>
/// <param name="SinDibujar">Las que no se pudieron dibujar (EMF, WMF, una figura que no se conoce sin texto...).</param>
/// <param name="Vacias">Las que no tienen nada que se vea (sin relleno, sin linea y sin texto): en Excel tampoco se ven.</param>
public sealed record ConteoDeFormas(int Hay, int Salen, int Botones, int Ocultas, int Graficas, int SinDibujar, int Vacias = 0)
{
    public static readonly ConteoDeFormas Cero = new(0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Un dibujo de la hoja: un ancla (una forma, un grupo, una imagen o un cuadro de texto) ya en
/// SVG, en puntos de la hoja. Los trozos van con un hueco por texto ligado.
/// </summary>
public sealed class DibujoDeHoja
{
    internal DibujoDeHoja(string nombre, int orden, string clase, Caja caja, Caja tinta, int formas, bool soloMarcas,
        IReadOnlyList<string> trozos, IReadOnlyList<TextoLigado> ligados, IReadOnlyList<string> textos)
    {
        Nombre = nombre;
        Orden = orden;
        Clase = clase;
        Caja = caja;
        Tinta = tinta;
        Formas = formas;
        SoloMarcas = soloMarcas;
        Trozos = trozos;
        Ligados = ligados;
        Textos = textos;
    }

    /// <summary>El nombre de la forma de arriba del ancla («Corte zapata», «Imagen 4»), el que usa Excel.</summary>
    public string Nombre { get; }

    /// <summary>Su lugar en el dibujo de la hoja (el de abajo es 0): el orden en que se pintan.</summary>
    public int Orden { get; }

    /// <summary>«grupo», «forma», «texto», «linea» o «imagen».</summary>
    public string Clase { get; }

    /// <summary>La caja del ancla en la hoja.</summary>
    public Caja Caja { get; }

    /// <summary>Hasta donde llega lo dibujado: la caja con los gruesos, las puntas y lo que se sale de cada cuadro de texto.</summary>
    public Caja Tinta { get; }

    /// <summary>Cuantas formas se dibujaron (sin contar los grupos).</summary>
    public int Formas { get; }

    /// <summary>
    /// Solo marcos y lineas sueltas (una o dos formas sin texto, sin imagen y sin relleno de color):
    /// enmarcan o señalan celdas de la hoja.
    /// </summary>
    public bool SoloMarcas { get; }

    /// <summary>Los textos que se ven (los guardados, en los ligados), para revisar.</summary>
    public IReadOnlyList<string> Textos { get; }

    /// <summary>Los textos ligados, en el orden de sus huecos.</summary>
    public IReadOnlyList<TextoLigado> Ligados { get; }

    /// <summary>El SVG en trozos: Ligados.Count + 1, con un texto ligado entre cada dos.</summary>
    internal IReadOnlyList<string> Trozos { get; }

    /// <summary>El SVG de este dibujo (sin el elemento svg), con el texto de cada hueco.</summary>
    internal void Escribir(StringBuilder sb, Func<TextoLigado, string> ligado)
    {
        for (var i = 0; i < Trozos.Count; i++)
        {
            sb.Append(Trozos[i]);

            if (i < Ligados.Count)
            {
                sb.Append(ligado(Ligados[i]));
            }
        }
    }
}

/// <summary>
/// Los dibujos de la hoja que se tocan o se enciman (un croquis, sus cotas y sus textos): en la
/// app son una figura. «Caja»: lo que abarcan, con un margen; Fila1..Fila2 y Columna1..Columna2:
/// las celdas que tapan.
/// </summary>
public sealed class FiguraDeDibujos
{
    internal FiguraDeDibujos(int indice, IReadOnlyList<DibujoDeHoja> dibujos, Caja caja, RangoCeldas celdas, string huella)
    {
        Indice = indice;
        Dibujos = dibujos;
        Caja = caja;
        Celdas = celdas;
        Huella = huella;
        Ligados = dibujos.SelectMany(d => d.Ligados).ToList();
    }

    /// <summary>Su numero en la hoja, de arriba abajo.</summary>
    public int Indice { get; }

    public IReadOnlyList<DibujoDeHoja> Dibujos { get; }

    public Caja Caja { get; }

    public RangoCeldas Celdas { get; }

    /// <summary>La huella de la hoja de donde sale y su numero: cambia si cambian los dibujos.</summary>
    public string Huella { get; }

    public IReadOnlyList<TextoLigado> Ligados { get; }

    /// <summary>Solo marcos y lineas sueltas (ver DibujoDeHoja.SoloMarcas).</summary>
    public bool SoloMarcas => Dibujos.All(d => d.SoloMarcas);

    public int Formas => Dibujos.Sum(d => d.Formas);

    /// <summary>
    /// El SVG de la figura: en la pagina («documento» false: ancho y alto en pixeles, 4/3 de punto
    /// como Excel al 100 %) o como archivo para un img (true: en puntos). «ligado» da lo que va en
    /// el hueco de cada texto ligado, ya escapado.
    /// </summary>
    public string Svg(Func<TextoLigado, string> ligado, bool documento = false) =>
        DibujosDeHoja.Svg(Dibujos, Caja, ligado, documento);
}

/// <summary>Los dibujos de una hoja, ya en SVG: cada ancla, las figuras que forman, los avisos y la cuenta.</summary>
public sealed class DibujosDeUnaHoja
{
    internal DibujosDeUnaHoja(string hoja, string huella, IReadOnlyList<DibujoDeHoja> dibujos, IReadOnlyList<FiguraDeDibujos> figuras,
        IReadOnlyList<string> avisos, ConteoDeFormas conteo, double milisegundos)
    {
        Hoja = hoja;
        Huella = huella;
        Dibujos = dibujos;
        Figuras = figuras;
        Avisos = avisos;
        Conteo = conteo;
        Milisegundos = milisegundos;
    }

    public string Hoja { get; }

    /// <summary>Cambia si cambia lo que define el dibujo: el XML del dibujo, sus relaciones, el tema o la rejilla.</summary>
    public string Huella { get; }

    public IReadOnlyList<DibujoDeHoja> Dibujos { get; }

    public IReadOnlyList<FiguraDeDibujos> Figuras { get; }

    /// <summary>Lo que no se pudo dibujar y por que («La imagen «Imagen 3» es EMF…»).</summary>
    public IReadOnlyList<string> Avisos { get; }

    public ConteoDeFormas Conteo { get; }

    /// <summary>Lo que tardo en dibujarse la primera vez (las demas salen de lo guardado).</summary>
    public double Milisegundos { get; }

    /// <summary>Las figuras sin algunos dibujos (DibujosDeHoja.FigurasSin), por los nombres de los que se quitan.</summary>
    internal Dictionary<string, IReadOnlyList<FiguraDeDibujos>> SinAlgunos { get; } = new(StringComparer.Ordinal);

    internal static DibujosDeUnaHoja Vacio(string hoja) =>
        new(hoja, string.Empty, Array.Empty<DibujoDeHoja>(), Array.Empty<FiguraDeDibujos>(), Array.Empty<string>(), ConteoDeFormas.Cero, 0);
}

public static partial class DibujosDeHoja
{
    private static readonly XNamespace Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Pr = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly XNamespace A14 = "http://schemas.microsoft.com/office/drawing/2010/main";
    private static readonly XNamespace M = "http://schemas.openxmlformats.org/officeDocument/2006/math";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>EMU por punto.</summary>
    private const double Emu = 12700;

    /// <summary>Lo que se aparta la caja de una figura de lo dibujado, en puntos.</summary>
    private const double Margen = 3;

    // ------------------------------------------------------------------ lo guardado

    // Por libro, hoja y huella. Pocas hojas a la vez: la app muestra una y la vista otra; las
    // imagenes pesan (el libro de sismo trae 4 MB), asi que no se guardan mas de unas cuantas.
    private const int Guardadas = 24;
    private static readonly Dictionary<string, (DibujosDeUnaHoja Hoja, long Uso)> Cache = new(StringComparer.Ordinal);
    private static long _uso;

    /// <summary>
    /// Los dibujos de una hoja en SVG. La primera vez se dibujan; despues, mientras no cambie la
    /// huella (el dibujo, el tema o la rejilla), salen de lo guardado. Una hoja sin dibujos da una
    /// lista vacia.
    /// </summary>
    public static DibujosDeUnaHoja Leer(LibroConFormato libro, string hoja)
    {
        var hf = libro.Hoja(hoja);

        if (hf is null || libro.ParteDeHoja(hf.Nombre) is not { } parteHoja)
        {
            return DibujosDeUnaHoja.Vacio(hoja);
        }

        var partes = PartesDeDibujo(libro, parteHoja);

        if (partes.Count == 0)
        {
            return DibujosDeUnaHoja.Vacio(hf.Nombre);
        }

        var huella = Huella(libro, hf, partes);
        var clave = (libro.Ruta ?? string.Empty) + "\u0001" + hf.Nombre + "\u0001" + huella;

        lock (Cache)
        {
            if (Cache.TryGetValue(clave, out var ya))
            {
                Cache[clave] = (ya.Hoja, ++_uso);
                return ya.Hoja;
            }
        }

        var reloj = Stopwatch.StartNew();
        var res = Dibujar(libro, hf, partes, huella);
        res = new DibujosDeUnaHoja(res.Hoja, res.Huella, res.Dibujos, res.Figuras, res.Avisos, res.Conteo, reloj.Elapsed.TotalMilliseconds);

        lock (Cache)
        {
            Cache[clave] = (res, ++_uso);

            while (Cache.Count > Guardadas)
            {
                Cache.Remove(Cache.MinBy(kv => kv.Value.Uso).Key);
            }
        }

        return res;
    }

    /// <summary>Olvida lo guardado (para medir el tiempo de la primera vez).</summary>
    public static void Olvidar()
    {
        lock (Cache)
        {
            Cache.Clear();
        }
    }

    /// <summary>Los dibujos de la hoja (xl/drawings/drawingN.xml, por las relaciones de la hoja) con sus relaciones.</summary>
    private static List<(string Parte, byte[] Xml, byte[]? Rels)> PartesDeDibujo(LibroConFormato libro, string parteHoja)
    {
        var res = new List<(string, byte[], byte[]?)>();

        if (libro.Parte(RelsDe(parteHoja)) is not { } relsHoja || Xml(relsHoja)?.Root is not { } raiz)
        {
            return res;
        }

        foreach (var rel in raiz.Elements(Pr + "Relationship"))
        {
            if (!((string?)rel.Attribute("Type") ?? string.Empty).EndsWith("/drawing", StringComparison.Ordinal)
                || (string?)rel.Attribute("TargetMode") == "External" || (string?)rel.Attribute("Target") is not { } t)
            {
                continue;
            }

            var parte = LibroConFormato.ResolverParte(parteHoja, t);

            if (libro.Parte(parte) is { } xml)
            {
                res.Add((parte, xml, libro.Parte(RelsDe(parte))));
            }
        }

        return res;
    }

    /// <summary>
    /// La huella de lo que define el dibujo de la hoja: el XML del dibujo y sus relaciones, el tema,
    /// y la rejilla (anchuras, alturas y lo oculto: las anclas se ponen con ella).
    /// </summary>
    private static string Huella(LibroConFormato libro, HojaConFormato hf, List<(string Parte, byte[] Xml, byte[]? Rels)> partes)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        foreach (var (parte, xml, rels) in partes)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(parte));
            sha.AppendData(xml);

            if (rels is not null)
            {
                sha.AppendData(rels);
            }
        }

        if (libro.Parte(libro.RutaDelTema) is { } tema)
        {
            sha.AppendData(tema);
        }

        var sb = new StringBuilder();
        sb.Append(hf.AnchoPorOmision.ToString("R", Inv)).Append('|').Append(hf.AltoPorOmision.ToString("R", Inv)).Append('|');

        foreach (var (c, a) in hf.Anchos.OrderBy(kv => kv.Key))
        {
            sb.Append(c).Append(':').Append(a.ToString("R", Inv)).Append(',');
        }

        sb.Append('|').AppendJoin(',', hf.ColumnasOcultas.OrderBy(c => c)).Append('|');

        foreach (var (f, a) in hf.Altos.OrderBy(kv => kv.Key))
        {
            sb.Append(f).Append(':').Append(a.ToString("R", Inv)).Append(',');
        }

        sb.Append('|').AppendJoin(',', hf.FilasOcultas.OrderBy(f => f));
        sha.AppendData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(sha.GetHashAndReset())[..16];
    }

    // ------------------------------------------------------------------ las dos vistas

    /// <summary>
    /// Para la vista como hoja (sin Excel): cada ancla que CadLink dibujo, con su caja (lo dibujado
    /// y un margen, para que no se corten las puntas ni los gruesos) en celdas y desplazamientos,
    /// como ImagenesDeHoja, y su SVG como data:image/svg+xml;base64. «texto» da lo que muestra cada
    /// texto ligado; sin el, el de las celdas guardadas del libro (TextoDeCeldas).
    /// </summary>
    public static List<(ImagenDeHoja Dibujo, string Src)> ParaLaVista(LibroConFormato libro, string hoja, Func<TextoLigado, string?>? texto = null)
    {
        var res = new List<(ImagenDeHoja, string)>();
        var dibujos = Leer(libro, hoja);

        if (dibujos.Dibujos.Count == 0 || libro.Hoja(hoja) is not { } hf)
        {
            return res;
        }

        texto ??= TextoDeCeldas(libro);
        var rejilla = new Rejilla(hf);

        foreach (var d in dibujos.Dibujos)
        {
            var caja = d.Tinta.Union(d.Caja).Crecer(1);
            var (c1, x1) = rejilla.Columna(caja.X);
            var (f1, y1) = rejilla.Fila(caja.Y);
            var (c2, x2) = rejilla.Columna(caja.X2);
            var (f2, y2) = rejilla.Fila(caja.Y2);
            var svg = Svg(new[] { d }, caja, l => Escapar(texto(l) ?? l.Guardado), documento: true);
            res.Add((new ImagenDeHoja(d.Nombre, c1, x1, f1, y1, c2, x2, f2, y2, null, null),
                "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))));
        }

        return res;
    }

    /// <summary>
    /// Lo que muestra cada texto ligado segun las celdas del libro tal como se leyo (los valores
    /// guardados, o los que calculo CadLink si el libro los pidio): el texto de la celda con su
    /// formato de numero.
    /// </summary>
    public static Func<TextoLigado, string?> TextoDeCeldas(LibroConFormato libro) => l =>
    {
        if (libro.Hoja(l.Hoja) is not { } h)
        {
            return null;
        }

        h.Celdas.TryGetValue((l.Fila, l.Columna), out var c);
        return TablaDeHoja.Texto(c.Valor, libro.Estilos.Estilo(h.EstiloEn(l.Fila, l.Columna)), libro.Fecha1904).Texto;
    };

    /// <summary>El SVG de unos dibujos en una caja de la hoja (ver FiguraDeDibujos.Svg).</summary>
    internal static string Svg(IEnumerable<DibujoDeHoja> dibujos, Caja caja, Func<TextoLigado, string> ligado, bool documento)
    {
        var sb = new StringBuilder(16 * 1024);
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"").Append(N(caja.X)).Append(' ').Append(N(caja.Y)).Append(' ')
          .Append(N(caja.Ancho)).Append(' ').Append(N(caja.Alto)).Append('"');

        if (documento)
        {
            sb.Append(" width=\"").Append(N(caja.Ancho)).Append("pt\" height=\"").Append(N(caja.Alto)).Append("pt\" preserveAspectRatio=\"none\"");
        }
        else
        {
            sb.Append(" width=\"").Append(N(caja.Ancho * 4 / 3)).Append("\" height=\"").Append(N(caja.Alto * 4 / 3)).Append('"');
        }

        // Lo que heredan los textos (los cuadros llevan HTML en foreignObject): nada de la pagina.
        sb.Append(" style=\"overflow:hidden;color:#000;font-family:Arial,'Liberation Sans',Arimo,sans-serif;font-size:11px;font-weight:400;")
          .Append("font-style:normal;line-height:1.2;letter-spacing:normal;word-spacing:normal;text-transform:none;text-align:left;text-indent:0;white-space:normal\">");

        foreach (var d in dibujos)
        {
            d.Escribir(sb, ligado);
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ las figuras de la app

    /// <summary>
    /// Las figuras de la hoja sin unos dibujos (las imagenes de la norma que no salen en la app: Calculo/
    /// ImagenesDeLaApp): los que quedan se vuelven a juntar, asi lo que se tocaba con una imagen quitada ya no
    /// se encima con ella. Sin nada que quitar, las de siempre (con su huella).
    /// </summary>
    internal static IReadOnlyList<FiguraDeDibujos> FigurasSin(LibroConFormato libro, DibujosDeUnaHoja dibujos, Func<DibujoDeHoja, bool> fuera)
    {
        var quitados = dibujos.Dibujos.Where(fuera).Select(d => d.Nombre).ToList();

        if (quitados.Count == 0 || libro.Hoja(dibujos.Hoja) is not { } hf)
        {
            return dibujos.Figuras;
        }

        // Se guardan con los dibujos de la hoja (por lo que se quita): al escribir un dato salen de lo guardado, como las de siempre.
        var clave = string.Join("\u0001", quitados);

        lock (dibujos.SinAlgunos)
        {
            if (!dibujos.SinAlgunos.TryGetValue(clave, out var ya))
            {
                ya = Juntar(dibujos.Dibujos.Where(d => !fuera(d)).ToList(), new Rejilla(hf), dibujos.Huella + "-app");
                dibujos.SinAlgunos[clave] = ya;
            }

            return ya;
        }
    }

    /// <summary>
    /// Junta los dibujos que se tocan o se enciman (por su caja en la hoja, con medio punto de
    /// holgura) en figuras; cada figura abarca lo dibujado de todos. Van de arriba abajo.
    /// </summary>
    private static List<FiguraDeDibujos> Juntar(IReadOnlyList<DibujoDeHoja> dibujos, Rejilla rejilla, string huella)
    {
        var padre = Enumerable.Range(0, dibujos.Count).ToArray();

        int Raiz(int i)
        {
            while (padre[i] != i)
            {
                padre[i] = padre[padre[i]];
                i = padre[i];
            }

            return i;
        }

        for (var i = 0; i < dibujos.Count; i++)
        {
            for (var j = i + 1; j < dibujos.Count; j++)
            {
                if (dibujos[i].Caja.Toca(dibujos[j].Caja, 0.5))
                {
                    padre[Raiz(j)] = Raiz(i);
                }
            }
        }

        var grupos = Enumerable.Range(0, dibujos.Count).GroupBy(Raiz)
            .Select(g => g.Select(i => dibujos[i]).OrderBy(d => d.Orden).ToList())
            .Select(l => (Dibujos: l, Caja: l.Select(d => d.Tinta.Union(d.Caja)).Aggregate((x, y) => x.Union(y)).Crecer(Margen)))
            .OrderBy(g => g.Caja.Y).ThenBy(g => g.Caja.X)
            .ToList();

        var res = new List<FiguraDeDibujos>();

        foreach (var (lista, caja) in grupos)
        {
            var interior = caja.Crecer(-Margen);
            var (c1, _) = rejilla.Columna(interior.X);
            var (f1, _) = rejilla.Fila(interior.Y);
            var (c2, _) = rejilla.Columna(Math.Max(interior.X, interior.X2 - 0.5));
            var (f2, _) = rejilla.Fila(Math.Max(interior.Y, interior.Y2 - 0.5));
            res.Add(new FiguraDeDibujos(res.Count, lista, caja, new RangoCeldas(f1, c1, Math.Max(f1, f2), Math.Max(c1, c2)),
                huella + ":" + res.Count.ToString(Inv)));
        }

        return res;
    }

    // ------------------------------------------------------------------ la rejilla de la hoja

    /// <summary>Donde empieza cada columna y cada renglon de la hoja, en puntos (lo oculto mide 0).</summary>
    private sealed class Rejilla
    {
        private readonly HojaConFormato _hoja;
        private readonly List<double> _x = new() { 0 };
        private readonly List<double> _y = new() { 0 };

        public Rejilla(HojaConFormato hoja) => _hoja = hoja;

        public double Ancho(int c) => _hoja.ColumnasOcultas.Contains(c) ? 0 : TablaDeHoja.AnchoEnPuntos(_hoja.AnchoColumna(c));

        public double Alto(int f) => _hoja.FilasOcultas.Contains(f) ? 0 : _hoja.AltoFila(f);

        /// <summary>Donde empieza la columna (1 = A).</summary>
        public double X(int c)
        {
            c = Math.Clamp(c, 1, 16384);

            while (_x.Count < c)
            {
                _x.Add(_x[^1] + Ancho(_x.Count));
            }

            return _x[c - 1];
        }

        /// <summary>Donde empieza el renglon (1 = el primero).</summary>
        public double Y(int f)
        {
            f = Math.Clamp(f, 1, 1048576);

            while (_y.Count < f)
            {
                _y.Add(_y[^1] + Alto(_y.Count));
            }

            return _y[f - 1];
        }

        /// <summary>La columna donde cae «x» y lo que se mete en ella.</summary>
        public (int Columna, double Despl) Columna(double x)
        {
            var c = 1;

            while (c < 16384 && X(c + 1) <= x && Ancho(c) + X(c) <= x)
            {
                c++;
            }

            return (c, x - X(c));
        }

        /// <summary>El renglon donde cae «y» y lo que se mete en el.</summary>
        public (int Fila, double Despl) Fila(double y)
        {
            var f = 1;

            // A saltos primero: las hojas de muros llegan a miles de renglones.
            while (f + 64 < 1048576 && Y(f + 64) <= y)
            {
                f += 64;
            }

            while (f < 1048576 && Y(f + 1) <= y)
            {
                f++;
            }

            return (f, y - Y(f));
        }

        /// <summary>Un punto de un ancla (xdr:from / xdr:to): columna y renglon desde 0, desplazamientos en EMU.</summary>
        public (double X, double Y) Punto(XElement? e)
        {
            var c = Entero(e?.Element(Xdr + "col")?.Value) + 1;
            var f = Entero(e?.Element(Xdr + "row")?.Value) + 1;
            var dx = Numero(e?.Element(Xdr + "colOff")?.Value) / Emu;
            var dy = Numero(e?.Element(Xdr + "rowOff")?.Value) / Emu;

            // Un desplazamiento no pasa de su celda (Excel lo recorta asi en una columna angosta u oculta).
            return (X(c) + Math.Clamp(dx, 0, Ancho(c)), Y(f) + Math.Clamp(dy, 0, Alto(f)));
        }
    }

    // ------------------------------------------------------------------ dibujar una hoja

    /// <summary>Lo de una hoja mientras se dibuja.</summary>
    private sealed class Contexto
    {
        public required LibroConFormato Libro { get; init; }

        public required HojaConFormato Hoja { get; init; }

        public required TemaDelLibro TemaLibro { get; init; }

        public required Rejilla Rejilla { get; init; }

        public List<string> Avisos { get; } = new();

        /// <summary>La parte del dibujo que se esta leyendo y sus relaciones (rId → parte).</summary>
        public string Parte { get; set; } = string.Empty;

        public Dictionary<string, string> Relaciones { get; set; } = new(StringComparer.Ordinal);

        public Dictionary<string, byte[]?> Medios { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int Hay;
        public int Salen;
        public int Botones;
        public int Ocultas;
        public int Graficas;
        public int SinDibujar;
        public int Vacias;
        public int Ligados;
        public int Ids;

        public void Avisar(string aviso)
        {
            if (Avisos.Count < 200 && !Avisos.Contains(aviso))
            {
                Avisos.Add(aviso);
            }
        }
    }

    /// <summary>Lo que se va escribiendo de un ancla: el SVG en trozos, sus textos ligados y hasta donde llega.</summary>
    private sealed class Lienzo
    {
        public Lienzo(Contexto ctx) => Ctx = ctx;

        public Contexto Ctx { get; }

        public StringBuilder Sb { get; } = new();

        public List<string> Trozos { get; } = new();

        public List<TextoLigado> Ligados { get; } = new();

        public List<string> Textos { get; } = new();

        public double X1 = double.PositiveInfinity;
        public double Y1 = double.PositiveInfinity;
        public double X2 = double.NegativeInfinity;
        public double Y2 = double.NegativeInfinity;

        /// <summary>Formas dibujadas, y de ellas las que llevan algo (texto, imagen o relleno de color).</summary>
        public int Formas;
        public int ConContenido;

        /// <summary>La letra que mas usan los textos del ancla: va en su grupo y los textos no la repiten.</summary>
        public string Letra { get; set; } = string.Empty;

        public void Tinta(double x, double y, double m = 0)
        {
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y))
            {
                return;
            }

            X1 = Math.Min(X1, x - m);
            Y1 = Math.Min(Y1, y - m);
            X2 = Math.Max(X2, x + m);
            Y2 = Math.Max(Y2, y + m);
        }

        /// <summary>Un hueco para un texto ligado: lo de antes queda como un trozo.</summary>
        public void Hueco(TextoLigado l)
        {
            Trozos.Add(Sb.ToString());
            Sb.Clear();
            Ligados.Add(l);
        }

        public IReadOnlyList<string> Terminar()
        {
            Trozos.Add(Sb.ToString());
            Sb.Clear();
            return Trozos;
        }
    }

    private static DibujosDeUnaHoja Dibujar(LibroConFormato libro, HojaConFormato hf, List<(string Parte, byte[] Xml, byte[]? Rels)> partes, string huella)
    {
        var ctx = new Contexto
        {
            Libro = libro,
            Hoja = hf,
            TemaLibro = TemaDelLibro.Leer(libro),
            Rejilla = new Rejilla(hf),
        };
        var dibujos = new List<DibujoDeHoja>();

        foreach (var (parte, xml, rels) in partes)
        {
            if (Xml(xml)?.Root is not { } raiz)
            {
                ctx.Avisar($"El dibujo de la hoja ({parte}) no se pudo leer.");
                continue;
            }

            ctx.Parte = parte;
            ctx.Relaciones = new Dictionary<string, string>(StringComparer.Ordinal);

            if (rels is not null && Xml(rels)?.Root is { } rr)
            {
                foreach (var rel in rr.Elements(Pr + "Relationship"))
                {
                    if ((string?)rel.Attribute("Id") is { } id && (string?)rel.Attribute("Target") is { } t && (string?)rel.Attribute("TargetMode") != "External")
                    {
                        ctx.Relaciones[id] = LibroConFormato.ResolverParte(parte, t);
                    }
                }
            }

            foreach (var anc in Anclas(raiz))
            {
                if (Ancla(anc, dibujos.Count, ctx) is { } d)
                {
                    dibujos.Add(d);
                }
            }
        }

        var conteo = new ConteoDeFormas(ctx.Hay, ctx.Salen, ctx.Botones, ctx.Ocultas, ctx.Graficas, ctx.SinDibujar, ctx.Vacias);
        return new DibujosDeUnaHoja(hf.Nombre, huella, dibujos, Juntar(dibujos, ctx.Rejilla, huella), ctx.Avisos, conteo, 0);
    }

    /// <summary>Las anclas del dibujo, con las que vienen dentro de mc:AlternateContent (los controles de formulario).</summary>
    private static IEnumerable<XElement> Anclas(XElement raiz)
    {
        foreach (var e in raiz.Elements())
        {
            if (e.Name == Mc + "AlternateContent")
            {
                foreach (var x in Alterno(e)?.Elements() ?? Enumerable.Empty<XElement>())
                {
                    if (x.Name.LocalName is "twoCellAnchor" or "oneCellAnchor" or "absoluteAnchor")
                    {
                        yield return x;
                    }
                }
            }
            else if (e.Name.LocalName is "twoCellAnchor" or "oneCellAnchor" or "absoluteAnchor")
            {
                yield return e;
            }
        }
    }

    // Los espacios de nombres que CadLink entiende en un mc:Choice: el de Office 2010 (a14: las
    // ecuaciones y los controles). Con otro (graficas nuevas, segmentaciones) va el mc:Fallback.
    private static readonly HashSet<string> Entendidos = new(StringComparer.Ordinal) { A14.NamespaceName };

    /// <summary>La opcion de un mc:AlternateContent que se sabe leer: el Choice que pide solo lo que se entiende, o el Fallback.</summary>
    private static XElement? Alterno(XElement ac)
    {
        foreach (var ch in ac.Elements(Mc + "Choice"))
        {
            var pide = ((string?)ch.Attribute("Requires") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (pide.All(p => ch.GetNamespaceOfPrefix(p) is { } ns && Entendidos.Contains(ns.NamespaceName)))
            {
                return ch;
            }
        }

        return ac.Element(Mc + "Fallback");
    }

    private static bool EsForma(XElement e) => e.Name.LocalName is "sp" or "grpSp" or "pic" or "cxnSp" or "graphicFrame" or "contentPart";

    /// <summary>La forma de un ancla (o de una opcion de mc:AlternateContent).</summary>
    private static XElement? FormaDe(XElement contenedor)
    {
        foreach (var e in contenedor.Elements())
        {
            if (EsForma(e))
            {
                return e;
            }

            if (e.Name == Mc + "AlternateContent" && Alterno(e) is { } op && FormaDe(op) is { } f)
            {
                return f;
            }
        }

        return null;
    }

    /// <summary>El cNvPr de una forma (su nombre y si esta oculta).</summary>
    private static XElement? Nv(XElement forma) => forma.Elements().FirstOrDefault(x => x.Name.LocalName.StartsWith("nv", StringComparison.Ordinal))
        ?.Elements().FirstOrDefault(x => x.Name.LocalName == "cNvPr");

    private static bool Oculta(XElement forma) => (string?)Nv(forma)?.Attribute("hidden") is "1" or "true";

    /// <summary>Las formas sueltas (sin grupos) que hay dentro de una forma, para contarlas.</summary>
    private static int Hojas(XElement forma) => forma.Name.LocalName switch
    {
        "grpSp" => forma.Elements().Sum(x => x.Name == Mc + "AlternateContent" ? (Alterno(x) is { } op && FormaDe(op) is { } f ? Hojas(f) : 0)
            : EsForma(x) ? Hojas(x) : 0),
        "sp" or "pic" or "cxnSp" => 1,
        _ => 0,
    };

    /// <summary>Un ancla en SVG, o null si no se dibuja (boton de macro, oculta, grafica, nada que dibujar).</summary>
    private static DibujoDeHoja? Ancla(XElement anc, int orden, Contexto ctx)
    {
        if (FormaDe(anc) is not { } forma)
        {
            return null;
        }

        var hojas = Hojas(forma);

        if (forma.Name.LocalName == "graphicFrame")
        {
            ctx.Graficas++;
            return null;
        }

        ctx.Hay += hojas;

        // Un boton de macro (cualquier forma del ancla con macro, como lo lee BotonesMacro) y lo oculto no van.
        if (forma.DescendantsAndSelf().Any(e => e.Name.LocalName is "sp" or "pic" or "grpSp" or "cxnSp" && ((string?)e.Attribute("macro"))?.Length > 0))
        {
            ctx.Botones += hojas;
            return null;
        }

        if (Oculta(forma))
        {
            ctx.Ocultas += hojas;
            return null;
        }

        if (forma.Name.LocalName == "contentPart")
        {
            ctx.Avisar("Un dibujo a mano (tinta) no se dibuja.");
            return null;
        }

        var nombre = (string?)Nv(forma)?.Attribute("name") ?? string.Empty;
        Caja caja;

        switch (anc.Name.LocalName)
        {
            case "twoCellAnchor":
            {
                var (x1, y1) = ctx.Rejilla.Punto(anc.Element(Xdr + "from"));
                var (x2, y2) = ctx.Rejilla.Punto(anc.Element(Xdr + "to"));
                caja = Caja.Entre(x1, y1, Math.Max(x1, x2), Math.Max(y1, y2));
                break;
            }
            case "oneCellAnchor":
            {
                var (x1, y1) = ctx.Rejilla.Punto(anc.Element(Xdr + "from"));
                var ext = anc.Element(Xdr + "ext");
                caja = new Caja(x1, y1, Numero((string?)ext?.Attribute("cx")) / Emu, Numero((string?)ext?.Attribute("cy")) / Emu);
                break;
            }
            default:
            {
                var pos = anc.Element(Xdr + "pos");
                var ext = anc.Element(Xdr + "ext");
                caja = new Caja(Numero((string?)pos?.Attribute("x")) / Emu, Numero((string?)pos?.Attribute("y")) / Emu,
                    Numero((string?)ext?.Attribute("cx")) / Emu, Numero((string?)ext?.Attribute("cy")) / Emu);
                break;
            }
        }

        // La forma de arriba se lleva a la caja del ancla: su off/ext (en EMU, en el espacio del
        // ancla) a la caja en puntos. Si mide 0 en un sentido (una linea), sin escala en ese.
        var (ox, oy, ex, ey) = OffExt(Xfrm(forma));
        var sx = ex > 0.5 && caja.Ancho > 1e-6 ? caja.Ancho / ex : 1 / Emu;
        var sy = ey > 0.5 && caja.Alto > 1e-6 ? caja.Alto / ey : 1 / Emu;
        var colocar = Matriz.Traslado(caja.X, caja.Y).Por(Matriz.Escala(sx, sy)).Por(Matriz.Traslado(-ox, -oy));
        var lz = new Lienzo(ctx) { Letra = LetraPrincipal(forma, ctx.TemaLibro) };
        var antes = (ctx.Salen, ctx.SinDibujar, ctx.Vacias, ctx.Ocultas, ctx.Ligados, ctx.Ids);
        lz.Sb.Append("<g data-n=\"").Append(Escapar(nombre)).Append('"');

        if (lz.Letra.Length > 0)
        {
            lz.Sb.Append(" style=\"font-family:").Append(Escapar(Familia(lz.Letra))).Append('"');
        }

        lz.Sb.Append('>');

        try
        {
            Forma(forma, colocar, null, lz);
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentException or InvalidOperationException
                                          or IndexOutOfRangeException or NullReferenceException or XmlException)
        {
            // Un ancla que no se entiende se deja fuera; las demas siguen.
            (ctx.Salen, ctx.SinDibujar, ctx.Vacias, ctx.Ocultas, ctx.Ligados, ctx.Ids) = (antes.Salen, antes.SinDibujar + hojas, antes.Vacias, antes.Ocultas, antes.Ligados, antes.Ids);
            ctx.Avisar($"«{nombre}» no se pudo dibujar ({error.GetType().Name}: {error.Message}).");
            return null;
        }

        if (lz.Formas == 0)
        {
            // Nada que se vea (todas sus formas vacias u ocultas): no lleva ancla.
            ctx.Ligados -= lz.Ligados.Count;
            return null;
        }

        lz.Sb.Append("</g>");
        var trozos = lz.Terminar();
        var tinta = double.IsInfinity(lz.X1) ? caja : Caja.Entre(lz.X1, lz.Y1, lz.X2, lz.Y2);
        var clase = forma.Name.LocalName switch
        {
            "grpSp" => "grupo",
            "pic" => "imagen",
            "cxnSp" => "linea",
            _ => forma.Descendants(A + "t").Any() || forma.Descendants(M + "t").Any() ? "texto" : "forma",
        };
        return new DibujoDeHoja(nombre, orden, clase, caja, tinta, lz.Formas, lz.ConContenido == 0 && lz.Formas <= 2,
            trozos, lz.Ligados, lz.Textos);
    }

    // ------------------------------------------------------------------ formas y grupos

    private static XElement? Xfrm(XElement forma) => forma.Name.LocalName switch
    {
        "grpSp" => forma.Element(Xdr + "grpSpPr")?.Element(A + "xfrm"),
        "graphicFrame" => forma.Element(Xdr + "xfrm"),
        _ => forma.Element(Xdr + "spPr")?.Element(A + "xfrm"),
    };

    private static (double X, double Y, double Cx, double Cy) OffExt(XElement? xfrm)
    {
        var off = xfrm?.Element(A + "off");
        var ext = xfrm?.Element(A + "ext");
        return (Numero((string?)off?.Attribute("x")), Numero((string?)off?.Attribute("y")),
            Numero((string?)ext?.Attribute("cx")), Numero((string?)ext?.Attribute("cy")));
    }

    /// <summary>
    /// La matriz de una forma: su caja (0..cx, 0..cy) al espacio de su padre, con su giro y su
    /// espejo alrededor del centro.
    /// </summary>
    private static Matriz DeForma(XElement? xfrm, out double cx, out double cy, out double giro)
    {
        var (x, y, w, h) = OffExt(xfrm);
        cx = w;
        cy = h;
        giro = Numero((string?)xfrm?.Attribute("rot")) / 60000.0;
        var flipH = (string?)xfrm?.Attribute("flipH") is "1" or "true";
        var flipV = (string?)xfrm?.Attribute("flipV") is "1" or "true";
        var m = Matriz.Traslado(x, y);

        if (giro != 0 || flipH || flipV)
        {
            m = m.Por(Matriz.Traslado(w / 2, h / 2)).Por(Matriz.Giro(giro)).Por(Matriz.Escala(flipH ? -1 : 1, flipV ? -1 : 1))
                .Por(Matriz.Traslado(-w / 2, -h / 2));
        }

        return m;
    }

    /// <summary>Dibuja una forma (o un grupo, con todo lo de adentro) con la matriz de su padre.</summary>
    private static void Forma(XElement forma, Matriz padre, XElement? rellenoDelGrupo, Lienzo lz)
    {
        if (Oculta(forma))
        {
            lz.Ctx.Ocultas += Hojas(forma);
            return;
        }

        switch (forma.Name.LocalName)
        {
            case "grpSp":
            {
                var xfrm = Xfrm(forma);
                var m = padre.Por(DeForma(xfrm, out var cx, out var cy, out _));
                var chOff = xfrm?.Element(A + "chOff");
                var chExt = xfrm?.Element(A + "chExt");
                var chx = Numero((string?)chExt?.Attribute("cx"));
                var chy = Numero((string?)chExt?.Attribute("cy"));

                // Los hijos viven en el espacio chOff/chExt del grupo: se llevan a su caja.
                m = m.Por(Matriz.Escala(chx > 0 ? cx / chx : 1, chy > 0 ? cy / chy : 1))
                    .Por(Matriz.Traslado(-Numero((string?)chOff?.Attribute("x")), -Numero((string?)chOff?.Attribute("y"))));
                var spPr = forma.Element(Xdr + "grpSpPr");
                var relleno = spPr?.Elements().FirstOrDefault(e => e.Name.LocalName is "solidFill" or "noFill" or "gradFill" or "pattFill") ?? rellenoDelGrupo;

                foreach (var hijo in forma.Elements())
                {
                    if (EsForma(hijo))
                    {
                        Forma(hijo, m, relleno, lz);
                    }
                    else if (hijo.Name == Mc + "AlternateContent" && Alterno(hijo) is { } op && FormaDe(op) is { } f)
                    {
                        Forma(f, m, relleno, lz);
                    }
                }

                break;
            }
            case "sp":
            case "cxnSp":
                Sp(forma, padre, rellenoDelGrupo, lz);
                break;
            case "pic":
                Imagen(forma, padre, lz);
                break;
            case "graphicFrame":
                lz.Ctx.Graficas++;
                break;
        }
    }

    /// <summary>Una forma con su figura, su relleno, su linea y su texto.</summary>
    private static void Sp(XElement sp, Matriz padre, XElement? rellenoDelGrupo, Lienzo lz)
    {
        var ctx = lz.Ctx;
        var spPr = sp.Element(Xdr + "spPr");
        var m = padre.Por(DeForma(spPr?.Element(A + "xfrm"), out var cx, out var cy, out _));
        var estilo = sp.Element(Xdr + "style");
        var trazos = Figura(spPr, cx, cy, sp.Name.LocalName == "cxnSp", out var prst, out var textoEn);
        var relleno = Relleno(spPr, estilo, rellenoDelGrupo, ctx.TemaLibro);
        var linea = Linea(spPr, estilo, ctx.TemaLibro);
        var dibujo = false;

        if (trazos is null)
        {
            ctx.Avisar($"La figura «{prst}» de «{(string?)Nv(sp)?.Attribute("name")}» no se sabe dibujar: va solo su texto.");
        }
        else
        {
            dibujo = Trazar(trazos, m, relleno, linea, lz);
        }

        var texto = Texto(sp, m, cx, cy, textoEn, lz);

        if (!dibujo && !texto)
        {
            // Nada que se vea (un rectangulo sin relleno ni linea ni texto): tampoco se ve en Excel.
            if (trazos is null)
            {
                ctx.SinDibujar++;
            }
            else
            {
                ctx.Vacias++;
            }

            return;
        }

        ctx.Salen++;
        lz.Formas++;

        // Algo mas que un marco o una linea: un texto o un relleno que no es blanco.
        if (texto || (relleno is { } r && r.Alfa > 0.05 && r.Rgb != "FFFFFF" && trazos?.Any(t => t.Relleno) == true))
        {
            lz.ConContenido++;
        }
    }

    // ------------------------------------------------------------------ figuras

    /// <summary>Un trazo en la caja de la forma (EMU): movimientos, rectas, curvas y cierres.</summary>
    private sealed class Trazo
    {
        public List<char> Op { get; } = new();

        public List<double> P { get; } = new();

        public bool Relleno { get; set; } = true;

        public bool Linea { get; set; } = true;

        public bool Abierto => Op.Count > 0 && Op[^1] != 'Z';

        public void Mover(double x, double y)
        {
            Op.Add('M');
            P.Add(x);
            P.Add(y);
        }

        public void Recta(double x, double y)
        {
            Op.Add('L');
            P.Add(x);
            P.Add(y);
        }

        public void Curva(double x1, double y1, double x2, double y2, double x, double y)
        {
            Op.Add('C');
            P.AddRange(new[] { x1, y1, x2, y2, x, y });
        }

        /// <summary>Una curva cuadratica como cubica (desde el ultimo punto).</summary>
        public void Cuadratica(double qx, double qy, double x, double y)
        {
            var (x0, y0) = Ultimo();
            Curva(x0 + 2.0 / 3 * (qx - x0), y0 + 2.0 / 3 * (qy - y0), x + 2.0 / 3 * (qx - x), y + 2.0 / 3 * (qy - y), x, y);
        }

        public void Cerrar() => Op.Add('Z');

        public (double X, double Y) Ultimo() => P.Count >= 2 ? (P[^2], P[^1]) : (0, 0);

        /// <summary>
        /// Un arco de elipse con centro (cx, cy) y radios (rx, ry), de «t1» a «t2» (radianes, angulo
        /// parametrico), en curvas de a lo mas 90 grados.
        /// </summary>
        public void Arco(double cx, double cy, double rx, double ry, double t1, double t2)
        {
            var n = Math.Max(1, (int)Math.Ceiling(Math.Abs(t2 - t1) / (Math.PI / 2) - 1e-9));
            var paso = (t2 - t1) / n;
            var k = 4.0 / 3 * Math.Tan(paso / 4);

            for (var i = 0; i < n; i++)
            {
                var a = t1 + i * paso;
                var b = a + paso;
                var (ca, sa, cb, sb) = (Math.Cos(a), Math.Sin(a), Math.Cos(b), Math.Sin(b));
                Curva(cx + rx * (ca - k * sa), cy + ry * (sa + k * ca), cx + rx * (cb + k * sb), cy + ry * (sb - k * cb), cx + rx * cb, cy + ry * sb);
            }
        }
    }

    /// <summary>
    /// La figura de una forma en su caja (cx × cy EMU): la de Office (prstGeom) o la propia
    /// (custGeom). null si es una figura de Office que no se sabe dibujar. «textoEn»: donde va el
    /// texto dentro de la caja (el rectangulo de texto de la figura).
    /// </summary>
    private static List<Trazo>? Figura(XElement? spPr, double cx, double cy, bool conector, out string prst, out Caja textoEn)
    {
        textoEn = new Caja(0, 0, cx, cy);
        prst = "rect";

        if (spPr?.Element(A + "custGeom") is { } cust)
        {
            prst = "custGeom";
            return Propia(cust, cx, cy, ref textoEn);
        }

        var pg = spPr?.Element(A + "prstGeom");
        prst = (string?)pg?.Attribute("prst") ?? (conector ? "line" : "rect");
        var av = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var gd in pg?.Element(A + "avLst")?.Elements(A + "gd") ?? Enumerable.Empty<XElement>())
        {
            // «val 25000»: los ajustes de la figura.
            var f = ((string?)gd.Attribute("fmla") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if ((string?)gd.Attribute("name") is { } n && f.Length == 2 && f[0] == "val" && double.TryParse(f[1], NumberStyles.Float, Inv, out var v))
            {
                av[n] = v;
            }
        }

        return Preset(prst, cx, cy, av, ref textoEn);
    }

    private static List<Trazo>? Preset(string prst, double w, double h, Dictionary<string, double> av, ref Caja textoEn)
    {
        double Ajuste(string n, double porOmision) => av.TryGetValue(n, out var v) ? v : porOmision;
        var ss = Math.Min(w, h);
        var t = new Trazo();
        var res = new List<Trazo> { t };

        void Poligono(params double[] p)
        {
            t.Mover(p[0], p[1]);

            for (var i = 2; i + 1 < p.Length; i += 2)
            {
                t.Recta(p[i], p[i + 1]);
            }

            t.Cerrar();
        }

        void Abierta(params double[] p)
        {
            t.Relleno = false;
            t.Mover(p[0], p[1]);

            for (var i = 2; i + 1 < p.Length; i += 2)
            {
                t.Recta(p[i], p[i + 1]);
            }
        }

        switch (prst)
        {
            case "rect":
            case "flowChartProcess":
            case "snip1Rect" when !av.ContainsKey("adj"):
                Poligono(0, 0, w, 0, w, h, 0, h);
                break;
            case "roundRect":
            case "flowChartAlternateProcess":
            {
                var r = Math.Min(ss * Math.Clamp(Ajuste("adj", 16667), 0, 50000) / 100000, ss / 2);
                t.Mover(r, 0);
                t.Recta(w - r, 0);
                t.Arco(w - r, r, r, r, -Math.PI / 2, 0);
                t.Recta(w, h - r);
                t.Arco(w - r, h - r, r, r, 0, Math.PI / 2);
                t.Recta(r, h);
                t.Arco(r, h - r, r, r, Math.PI / 2, Math.PI);
                t.Recta(0, r);
                t.Arco(r, r, r, r, Math.PI, 1.5 * Math.PI);
                t.Cerrar();
                var d = r * 0.29289;
                textoEn = new Caja(d, d, Math.Max(0, w - 2 * d), Math.Max(0, h - 2 * d));
                break;
            }
            case "ellipse":
            case "flowChartConnector":
            {
                t.Mover(w, h / 2);
                t.Arco(w / 2, h / 2, w / 2, h / 2, 0, 2 * Math.PI);
                t.Cerrar();
                // El texto va en el rectangulo inscrito, como en Office.
                var (dx, dy) = (w * 0.14645, h * 0.14645);
                textoEn = new Caja(dx, dy, w - 2 * dx, h - 2 * dy);
                break;
            }
            case "line":
            case "straightConnector1":
                Abierta(0, 0, w, h);
                break;
            case "bentConnector2":
                Abierta(0, 0, w, 0, w, h);
                break;
            case "bentConnector3":
            {
                var x1 = w * Ajuste("adj1", 50000) / 100000;
                Abierta(0, 0, x1, 0, x1, h, w, h);
                break;
            }
            case "curvedConnector3":
            {
                var x1 = w * Ajuste("adj1", 50000) / 100000;
                t.Relleno = false;
                t.Mover(0, 0);
                t.Curva(x1 / 2, 0, x1, h / 4, x1, h / 2);
                t.Curva(x1, h * 3 / 4, (w + x1) / 2, h, w, h);
                break;
            }
            case "triangle":
                Poligono(w * Ajuste("adj", 50000) / 100000, 0, w, h, 0, h);
                textoEn = new Caja(w / 4, h / 2, w / 2, h / 2);
                break;
            case "rtTriangle":
                Poligono(0, 0, w, h, 0, h);
                textoEn = new Caja(w / 12, h * 7 / 12, w / 2, h * 5 / 12);
                break;
            case "diamond":
                Poligono(w / 2, 0, w, h / 2, w / 2, h, 0, h / 2);
                textoEn = new Caja(w / 4, h / 4, w / 2, h / 2);
                break;
            case "parallelogram":
            {
                var a = Math.Min(w, ss * Ajuste("adj", 25000) / 100000);
                Poligono(a, 0, w, 0, w - a, h, 0, h);
                break;
            }
            case "trapezoid":
            {
                var a = Math.Min(w / 2, ss * Ajuste("adj", 25000) / 100000);
                Poligono(0, h, a, 0, w - a, 0, w, h);
                break;
            }
            case "rightArrow":
            case "leftArrow":
            case "upArrow":
            case "downArrow":
            {
                // En su caja «a lo largo» (L) y «a lo ancho» (G): asta de adj1 del ancho, punta de adj2 del menor lado.
                var horizontal = prst is "rightArrow" or "leftArrow";
                var (largo, ancho) = horizontal ? (w, h) : (h, w);
                var asta = ancho * Math.Clamp(Ajuste("adj1", 50000), 0, 100000) / 200000;
                var punta = Math.Min(largo, ss * Ajuste("adj2", 50000) / 100000);
                var (mid, x1) = (ancho / 2, largo - punta);
                var pts = new[] { 0, mid - asta, x1, mid - asta, x1, 0, largo, mid, x1, ancho, x1, mid + asta, 0, mid + asta };

                for (var i = 0; i < pts.Length; i += 2)
                {
                    var (a, b) = (pts[i], pts[i + 1]);

                    if (prst is "leftArrow" or "upArrow")
                    {
                        a = largo - a;
                    }

                    (pts[i], pts[i + 1]) = horizontal ? (a, b) : (b, a);
                }

                Poligono(pts);
                break;
            }
            case "leftBracket":
            case "rightBracket":
            {
                var r = Math.Min(h / 2, ss * Ajuste("adj", 8333) / 100000);
                t.Relleno = false;
                t.Mover(w, 0);
                t.Cuadratica(0, 0, 0, r);
                t.Recta(0, h - r);
                t.Cuadratica(0, h, w, h);
                Espejo(res, prst == "rightBracket", w);
                break;
            }
            case "leftBrace":
            case "rightBrace":
            {
                var r = Math.Min(h / 4, ss * Ajuste("adj1", 8333) / 100000);
                var ym = h * Ajuste("adj2", 50000) / 100000;
                t.Relleno = false;
                t.Mover(w, 0);
                t.Cuadratica(w / 2, 0, w / 2, r);
                t.Recta(w / 2, ym - r);
                t.Cuadratica(w / 2, ym, 0, ym);
                t.Cuadratica(w / 2, ym, w / 2, ym + r);
                t.Recta(w / 2, h - r);
                t.Cuadratica(w / 2, h, w, h);
                Espejo(res, prst == "rightBrace", w);
                break;
            }
            case "arc":
            {
                var a1 = Ajuste("adj1", 16200000) / 60000.0 * Math.PI / 180;
                var a2 = Ajuste("adj2", 0) / 60000.0 * Math.PI / 180;
                var barrido = a2 - a1;

                while (barrido <= 0)
                {
                    barrido += 2 * Math.PI;
                }

                var (p1x, p1y) = PuntoDeElipse(w / 2, h / 2, a1);
                t.Relleno = false;
                t.Mover(w / 2 + p1x, h / 2 + p1y);
                t.Arco(w / 2, h / 2, w / 2, h / 2, Parametrico(w / 2, h / 2, a1), Parametrico(w / 2, h / 2, a1) + barrido);
                break;
            }
            default:
                return null;
        }

        return res;
    }

    /// <summary>La figura reflejada en la caja (la llave derecha es la izquierda al reves).</summary>
    private static void Espejo(List<Trazo> trazos, bool reflejar, double w)
    {
        if (!reflejar)
        {
            return;
        }

        foreach (var t in trazos)
        {
            for (var i = 0; i < t.P.Count; i += 2)
            {
                t.P[i] = w - t.P[i];
            }
        }
    }

    // El angulo de DrawingML en una elipse es el que se ve (del centro al punto); el de la curva
    // es el parametrico. En un circulo son el mismo.
    private static double Parametrico(double rx, double ry, double angulo) =>
        Math.Atan2(rx * Math.Sin(angulo), ry * Math.Cos(angulo));

    private static (double X, double Y) PuntoDeElipse(double rx, double ry, double angulo)
    {
        var t = Parametrico(rx, ry, angulo);
        return (rx * Math.Cos(t), ry * Math.Sin(t));
    }

    /// <summary>Los trazos propios (custGeom: a:pathLst), cada a:path en su espacio w × h llevado a la caja.</summary>
    private static List<Trazo> Propia(XElement cust, double cx, double cy, ref Caja textoEn)
    {
        var res = new List<Trazo>();

        foreach (var path in cust.Element(A + "pathLst")?.Elements(A + "path") ?? Enumerable.Empty<XElement>())
        {
            var pw = Numero((string?)path.Attribute("w"));
            var ph = Numero((string?)path.Attribute("h"));
            var (kx, ky) = (pw > 0 ? cx / pw : 1, ph > 0 ? cy / ph : 1);
            var (w, h) = (pw > 0 ? pw : cx, ph > 0 ? ph : cy);
            var t = new Trazo
            {
                Relleno = (string?)path.Attribute("fill") is not "none",
                Linea = (string?)path.Attribute("stroke") is not ("0" or "false"),
            };

            // Un punto: numeros, o los nombres de la caja que traen las figuras propias («r», «b», «hc»).
            double Valor(string? v, bool enX)
            {
                if (double.TryParse(v, NumberStyles.Float, Inv, out var n))
                {
                    return n;
                }

                return v switch
                {
                    "l" or "t" => 0,
                    "r" => w,
                    "b" => h,
                    "w" => enX ? w : h,
                    "h" => h,
                    "hc" or "wd2" => w / 2,
                    "vc" or "hd2" => h / 2,
                    "wd4" => w / 4,
                    "hd4" => h / 4,
                    "ss" => Math.Min(w, h),
                    "ls" => Math.Max(w, h),
                    _ => 0,
                };
            }

            (double X, double Y) Pt(XElement? p) => (Valor((string?)p?.Attribute("x"), true) * kx, Valor((string?)p?.Attribute("y"), false) * ky);

            foreach (var c in path.Elements())
            {
                switch (c.Name.LocalName)
                {
                    case "moveTo":
                    {
                        var (x, y) = Pt(c.Element(A + "pt"));
                        t.Mover(x, y);
                        break;
                    }
                    case "lnTo":
                    {
                        var (x, y) = Pt(c.Element(A + "pt"));
                        t.Recta(x, y);
                        break;
                    }
                    case "cubicBezTo":
                    {
                        var p = c.Elements(A + "pt").Select(Pt).ToList();

                        if (p.Count == 3)
                        {
                            t.Curva(p[0].X, p[0].Y, p[1].X, p[1].Y, p[2].X, p[2].Y);
                        }

                        break;
                    }
                    case "quadBezTo":
                    {
                        var p = c.Elements(A + "pt").Select(Pt).ToList();

                        if (p.Count == 2)
                        {
                            t.Cuadratica(p[0].X, p[0].Y, p[1].X, p[1].Y);
                        }

                        break;
                    }
                    case "arcTo":
                    {
                        // Desde el punto de ahora, sobre la elipse wR × hR, de stAng a stAng + swAng.
                        var rx = Valor((string?)c.Attribute("wR"), true) * kx;
                        var ry = Valor((string?)c.Attribute("hR"), false) * ky;
                        var st = Numero((string?)c.Attribute("stAng")) / 60000.0 * Math.PI / 180;
                        var sw = Numero((string?)c.Attribute("swAng")) / 60000.0 * Math.PI / 180;

                        if (rx <= 0 || ry <= 0)
                        {
                            break;
                        }

                        var (x0, y0) = t.Ultimo();
                        var t1 = Parametrico(rx, ry, st);
                        var t2 = Parametrico(rx, ry, st + sw);

                        // El parametrico de st + sw da la vuelta corta: se ajusta al sentido y tamaño del barrido.
                        while (sw > 0 && t2 < t1)
                        {
                            t2 += 2 * Math.PI;
                        }

                        while (sw < 0 && t2 > t1)
                        {
                            t2 -= 2 * Math.PI;
                        }

                        if (Math.Abs(sw) >= 2 * Math.PI - 1e-9)
                        {
                            t2 = t1 + Math.Sign(sw) * 2 * Math.PI;
                        }

                        t.Arco(x0 - rx * Math.Cos(t1), y0 - ry * Math.Sin(t1), rx, ry, t1, t2);
                        break;
                    }
                    case "close":
                        t.Cerrar();
                        break;
                }
            }

            if (t.Op.Count > 0)
            {
                res.Add(t);
            }
        }

        // El rectangulo del texto de la figura (a:rect l t r b, con los nombres de la caja).
        if (cust.Element(A + "rect") is { } rect)
        {
            double V(string n, double porOmision) => (string?)rect.Attribute(n) switch
            {
                null => porOmision,
                "l" or "t" => 0,
                "r" => cx,
                "b" => cy,
                "hc" => cx / 2,
                "vc" => cy / 2,
                { } s when double.TryParse(s, NumberStyles.Float, Inv, out var v) => v,
                _ => porOmision,
            };

            var (l, tt, r, b) = (V("l", 0), V("t", 0), V("r", cx), V("b", cy));

            if (r - l > 1 && b - tt > 1)
            {
                textoEn = new Caja(l, tt, r - l, b - tt);
            }
        }

        return res;
    }

    // ------------------------------------------------------------------ relleno y linea

    /// <summary>Una linea ya resuelta: color, grueso (pt), guiones, uniones, remates y puntas.</summary>
    private sealed record LineaDeForma(ColorOffice Color, double Grueso, string? Guiones, string Union, string Remate,
        Punta? Inicio, Punta? Fin);

    /// <summary>Una punta de linea: su figura y sus tamaños («sm», «med», «lg»).</summary>
    private sealed record Punta(string Tipo, string Ancho, string Largo);

    /// <summary>
    /// El relleno de la forma: el suyo (spPr), el de su grupo (grpFill), o el de su estilo
    /// (xdr:style/a:fillRef: 0 sin relleno; los demas, el color de la referencia). null sin relleno.
    /// </summary>
    private static ColorOffice? Relleno(XElement? spPr, XElement? estilo, XElement? rellenoDelGrupo, TemaDelLibro tema)
    {
        var propio = spPr?.Elements().FirstOrDefault(e => e.Name.Namespace == A
                                                          && e.Name.LocalName is "solidFill" or "noFill" or "gradFill" or "pattFill" or "grpFill" or "blipFill");
        var refRelleno = estilo?.Element(A + "fillRef");
        var ph = ColoresDeOffice.De(refRelleno, tema.Colores);

        if (propio?.Name.LocalName == "grpFill")
        {
            propio = rellenoDelGrupo;
        }

        if (propio is null)
        {
            return refRelleno is not null && Entero((string?)refRelleno.Attribute("idx")) > 0 ? ph : null;
        }

        return DeRelleno(propio, tema, ph);
    }

    /// <summary>Un relleno a un color: el solido tal cual; el degradado, su color de en medio; la trama, su color de frente.</summary>
    private static ColorOffice? DeRelleno(XElement relleno, TemaDelLibro tema, ColorOffice? ph) => relleno.Name.LocalName switch
    {
        "solidFill" => ColoresDeOffice.De(relleno, tema.Colores, ph),
        "gradFill" => relleno.Element(A + "gsLst")?.Elements(A + "gs").OrderBy(g => Numero((string?)g.Attribute("pos"))).ToList() is { Count: > 0 } gs
            ? ColoresDeOffice.De(gs[gs.Count / 2], tema.Colores, ph)
            : null,
        "pattFill" => ColoresDeOffice.De(relleno.Element(A + "fgClr"), tema.Colores, ph),
        _ => null,
    };

    /// <summary>
    /// La linea de la forma: la suya (spPr/a:ln) y lo que le falte, de su estilo (xdr:style/a:lnRef:
    /// el grueso del tema y el color de la referencia). null si no lleva linea.
    /// </summary>
    private static LineaDeForma? Linea(XElement? spPr, XElement? estilo, TemaDelLibro tema)
    {
        var ln = spPr?.Element(A + "ln");
        var refLinea = estilo?.Element(A + "lnRef");
        var idx = refLinea is null ? 0 : Entero((string?)refLinea.Attribute("idx"));
        var ph = ColoresDeOffice.De(refLinea, tema.Colores);
        var lnTema = idx > 0 ? tema.Linea(idx) : null;
        var fill = ln?.Elements().FirstOrDefault(e => e.Name.Namespace == A && e.Name.LocalName is "solidFill" or "noFill" or "gradFill" or "pattFill");
        ColorOffice? color;

        if (fill is not null)
        {
            color = fill.Name.LocalName == "noFill" ? null : DeRelleno(fill, tema, ph);
        }
        else
        {
            // Sin color propio, el de la referencia del estilo (sin estilo, la forma no lleva linea).
            color = idx > 0 ? ph : null;
        }

        if (color is not { } c)
        {
            return null;
        }

        var w = (string?)ln?.Attribute("w") is { } sw && double.TryParse(sw, NumberStyles.Float, Inv, out var ww)
            ? ww / Emu
            : lnTema?.Grueso ?? 0.75;
        var guion = (string?)ln?.Element(A + "prstDash")?.Attribute("val") ?? lnTema?.Guion ?? "solid";
        var union = ln?.Element(A + "round") is not null ? "round" : ln?.Element(A + "bevel") is not null ? "bevel" : ln?.Element(A + "miter") is not null ? "miter" : "round";
        var remate = (string?)ln?.Attribute("cap") switch { "rnd" => "round", "sq" => "square", _ => "butt" };

        // Nada se ve mas delgado que un pixel en la pantalla de Excel (0.75 pt al 100 %): los gruesos y
        // los guiones de las lineas mas finas se dibujan con ese.
        var grueso = Math.Max(w, 0.75);
        var guiones = ln?.Element(A + "custDash") is { } cd
            ? string.Join(' ', cd.Elements(A + "ds").SelectMany(ds => new[] { Numero((string?)ds.Attribute("d")), Numero((string?)ds.Attribute("sp")) })
                .Select(v => N(v / 100000 * grueso)))
            : Guiones(guion, grueso);
        return new LineaDeForma(c, grueso, guiones is { Length: > 0 } ? guiones : null, union, remate,
            PuntaDe(ln?.Element(A + "headEnd")), PuntaDe(ln?.Element(A + "tailEnd")));
    }

    private static Punta? PuntaDe(XElement? e) =>
        (string?)e?.Attribute("type") is { } t && t != "none" ? new Punta(t, (string?)e!.Attribute("w") ?? "med", (string?)e.Attribute("len") ?? "med") : null;

    /// <summary>
    /// Los guiones de Office como stroke-dasharray: multiplos del grueso de la linea, como los
    /// define la norma (dash = 4 de linea y 3 de espacio...).
    /// </summary>
    internal static string? Guiones(string guion, double grueso)
    {
        double[]? p = guion switch
        {
            "dot" => new[] { 1.0, 3 },
            "dash" => new[] { 4.0, 3 },
            "lgDash" => new[] { 8.0, 3 },
            "dashDot" => new[] { 4.0, 3, 1, 3 },
            "lgDashDot" => new[] { 8.0, 3, 1, 3 },
            "lgDashDotDot" => new[] { 8.0, 3, 1, 3, 1, 3 },
            "sysDash" => new[] { 3.0, 1 },
            "sysDot" => new[] { 1.0, 1 },
            "sysDashDot" => new[] { 3.0, 1, 1, 1 },
            "sysDashDotDot" => new[] { 3.0, 1, 1, 1, 1, 1 },
            _ => null,
        };

        return p is null ? null : string.Join(' ', p.Select(v => N(v * grueso)));
    }

    // ------------------------------------------------------------------ trazar

    /// <summary>Los trazos de una forma, transformados a la hoja, con su relleno, su linea y sus puntas. true si algo se ve.</summary>
    private static bool Trazar(List<Trazo> trazos, Matriz m, ColorOffice? relleno, LineaDeForma? linea, Lienzo lz)
    {
        var algo = false;
        var primero = trazos.FindIndex(t => t.Linea && t.Abierto);
        var ultimo = trazos.FindLastIndex(t => t.Linea && t.Abierto);

        for (var k = 0; k < trazos.Count; k++)
        {
            var t = trazos[k];
            var conRelleno = t.Relleno && t.Abierto is false && relleno is { Alfa: > 0 };
            var conLinea = t.Linea && linea is not null && linea.Color.Alfa > 0;

            if (!conRelleno && !conLinea)
            {
                continue;
            }

            // Los puntos en la hoja.
            var p = new double[t.P.Count];

            for (var i = 0; i < p.Length; i += 2)
            {
                (p[i], p[i + 1]) = m.Aplicar(t.P[i], t.P[i + 1]);
            }

            // Las puntas: al principio del primer trazo abierto y al final del ultimo.
            if (conLinea && linea!.Inicio is { } pi && k == primero && p.Length >= 4)
            {
                PonerPunta(pi, linea, p, true, lz);
            }

            if (conLinea && linea!.Fin is { } pf && k == ultimo && p.Length >= 4)
            {
                PonerPunta(pf, linea, p, false, lz);
            }

            var sb = lz.Sb;
            sb.Append("<path d=\"");
            var j = 0;

            foreach (var op in t.Op)
            {
                switch (op)
                {
                    case 'M':
                    case 'L':
                        sb.Append(op).Append(N(p[j])).Append(' ').Append(N(p[j + 1]));
                        lz.Tinta(p[j], p[j + 1], conLinea ? linea!.Grueso / 2 : 0);
                        j += 2;
                        break;
                    case 'C':
                        sb.Append('C');

                        for (var q = 0; q < 6; q += 2)
                        {
                            sb.Append(q > 0 ? " " : string.Empty).Append(N(p[j + q])).Append(' ').Append(N(p[j + q + 1]));
                            lz.Tinta(p[j + q], p[j + q + 1], conLinea ? linea!.Grueso / 2 : 0);
                        }

                        j += 6;
                        break;
                    case 'Z':
                        sb.Append('Z');
                        break;
                }
            }

            sb.Append('"');

            if (conRelleno)
            {
                sb.Append(" fill=\"#").Append(relleno!.Value.Rgb).Append('"');

                if (relleno.Value.Alfa < 0.999)
                {
                    sb.Append(" fill-opacity=\"").Append(N3(relleno.Value.Alfa)).Append('"');
                }

                if (t.Op.Count(o => o == 'M') > 1)
                {
                    sb.Append(" fill-rule=\"evenodd\"");
                }
            }
            else
            {
                sb.Append(" fill=\"none\"");
            }

            if (conLinea)
            {
                var l = linea!;
                sb.Append(" stroke=\"#").Append(l.Color.Rgb).Append("\" stroke-width=\"").Append(N(l.Grueso)).Append('"');

                if (l.Color.Alfa < 0.999)
                {
                    sb.Append(" stroke-opacity=\"").Append(N3(l.Color.Alfa)).Append('"');
                }

                if (l.Guiones is not null)
                {
                    sb.Append(" stroke-dasharray=\"").Append(l.Guiones).Append('"');
                }

                if (l.Union != "miter")
                {
                    sb.Append(" stroke-linejoin=\"").Append(l.Union).Append('"');
                }

                if (l.Remate != "butt")
                {
                    sb.Append(" stroke-linecap=\"").Append(l.Remate).Append('"');
                }
            }

            sb.Append("/>");
            algo = true;
        }

        return algo;
    }

    /// <summary>
    /// El tamaño de una punta, como lo dibuja Office: «sm», «med» y «lg» son 2, 3 y 5 veces el
    /// grueso de la linea (la flecha abierta, 2.5, 3.5 y 5.5), y en las lineas delgadas se cuenta
    /// como si midieran 0.7 mm: asi una cota de 0.75 pt lleva puntas que se ven.
    /// </summary>
    internal static (double Ancho, double Largo) TamanoDePunta(string tipo, string ancho, string largo, double grueso)
    {
        var abierta = tipo == "arrow";

        double Factor(string s) => s switch
        {
            "sm" => abierta ? 2.5 : 2,
            "lg" => abierta ? 5.5 : 5,
            _ => abierta ? 3.5 : 3,
        };

        var base_ = Math.Max(grueso, 0.7 / 25.4 * 72);
        return (Factor(ancho) * base_, Factor(largo) * base_);
    }

    /// <summary>
    /// Pone una punta en un extremo del trazo (ya en la hoja) y recorta la linea para que no asome
    /// por la punta. «alPrincipio»: headEnd (el primer punto); si no, tailEnd (el ultimo).
    /// </summary>
    private static void PonerPunta(Punta punta, LineaDeForma linea, double[] p, bool alPrincipio, Lienzo lz)
    {
        // El extremo y el punto de donde viene (el siguiente distinto, para no tomar uno repetido).
        var n = p.Length / 2;
        var e = alPrincipio ? 0 : n - 1;
        var paso = alPrincipio ? 1 : -1;
        var (x, y) = (p[2 * e], p[2 * e + 1]);
        var v = e + paso;

        while (v >= 0 && v < n && Math.Abs(p[2 * v] - x) < 1e-6 && Math.Abs(p[2 * v + 1] - y) < 1e-6)
        {
            v += paso;
        }

        if (v < 0 || v >= n)
        {
            return;
        }

        var (dx, dy) = (x - p[2 * v], y - p[2 * v + 1]);
        var largoTramo = Math.Sqrt(dx * dx + dy * dy);
        var (ux, uy) = (dx / largoTramo, dy / largoTramo);
        var (nx, ny) = (-uy, ux);
        var (an, la) = TamanoDePunta(punta.Tipo, punta.Ancho, punta.Largo, linea.Grueso);
        var color = linea.Color;
        var sb = lz.Sb;
        string Opac() => color.Alfa < 0.999 ? " fill-opacity=\"" + N3(color.Alfa) + "\"" : string.Empty;

        void Poligono(params (double X, double Y)[] q)
        {
            sb.Append("<path d=\"");

            for (var i = 0; i < q.Length; i++)
            {
                sb.Append(i == 0 ? 'M' : 'L').Append(N(q[i].X)).Append(' ').Append(N(q[i].Y));
                lz.Tinta(q[i].X, q[i].Y);
            }

            sb.Append("Z\" fill=\"#").Append(color.Rgb).Append('"').Append(Opac()).Append("/>");
        }

        var recorte = 0.0;

        switch (punta.Tipo)
        {
            case "oval":
            {
                // Centrada en el extremo.
                var (rx, ry) = (la / 2, an / 2);
                var giro = Math.Atan2(uy, ux) * 180 / Math.PI;
                sb.Append("<ellipse cx=\"").Append(N(x)).Append("\" cy=\"").Append(N(y)).Append("\" rx=\"").Append(N(rx)).Append("\" ry=\"").Append(N(ry)).Append('"');

                if (Math.Abs(giro) > 0.01)
                {
                    sb.Append(" transform=\"rotate(").Append(N(giro)).Append(' ').Append(N(x)).Append(' ').Append(N(y)).Append(")\"");
                }

                sb.Append(" fill=\"#").Append(color.Rgb).Append('"').Append(Opac()).Append("/>");
                lz.Tinta(x, y, Math.Max(rx, ry));
                break;
            }
            case "diamond":
                Poligono((x + ux * la / 2, y + uy * la / 2), (x + nx * an / 2, y + ny * an / 2), (x - ux * la / 2, y - uy * la / 2), (x - nx * an / 2, y - ny * an / 2));
                break;
            case "stealth":
            {
                var (bx, by) = (x - ux * la, y - uy * la);
                Poligono((x, y), (bx + nx * an / 2, by + ny * an / 2), (x - ux * la * 0.6, y - uy * la * 0.6), (bx - nx * an / 2, by - ny * an / 2));
                recorte = la * 0.6;
                break;
            }
            case "arrow":
            {
                // Abierta: dos rayas del grueso de la linea.
                var (bx, by) = (x - ux * la, y - uy * la);
                sb.Append("<path d=\"M").Append(N(bx + nx * an / 2)).Append(' ').Append(N(by + ny * an / 2)).Append('L').Append(N(x)).Append(' ').Append(N(y))
                  .Append('L').Append(N(bx - nx * an / 2)).Append(' ').Append(N(by - ny * an / 2)).Append("\" fill=\"none\" stroke=\"#").Append(color.Rgb)
                  .Append("\" stroke-width=\"").Append(N(linea.Grueso)).Append("\" stroke-linejoin=\"miter\"");

                if (color.Alfa < 0.999)
                {
                    sb.Append(" stroke-opacity=\"").Append(N3(color.Alfa)).Append('"');
                }

                sb.Append("/>");
                lz.Tinta(bx + nx * an / 2, by + ny * an / 2, linea.Grueso);
                lz.Tinta(bx - nx * an / 2, by - ny * an / 2, linea.Grueso);
                lz.Tinta(x, y, linea.Grueso);
                break;
            }
            default:
            {
                // triangle: la punta en el extremo y la base, centrada, un largo atras.
                var (bx, by) = (x - ux * la, y - uy * la);
                Poligono((x, y), (bx + nx * an / 2, by + ny * an / 2), (bx - nx * an / 2, by - ny * an / 2));
                recorte = la * 0.85;
                break;
            }
        }

        // La linea llega hasta dentro de la punta, no hasta su pico (si el tramo da para eso).
        if (recorte > 0 && largoTramo > recorte * 1.05)
        {
            p[2 * e] = x - ux * recorte;
            p[2 * e + 1] = y - uy * recorte;
        }
    }

    // ------------------------------------------------------------------ imagenes

    /// <summary>Una imagen (xdr:pic): su archivo como data:, en su caja, con su recorte (srcRect) y su borde.</summary>
    private static void Imagen(XElement pic, Matriz padre, Lienzo lz)
    {
        var ctx = lz.Ctx;
        var nombre = (string?)Nv(pic)?.Attribute("name") ?? "imagen";
        var spPr = pic.Element(Xdr + "spPr");
        var m = padre.Por(DeForma(spPr?.Element(A + "xfrm"), out var cx, out var cy, out _));
        var blipFill = pic.Element(Xdr + "blipFill");
        var rid = (string?)blipFill?.Element(A + "blip")?.Attribute(R + "embed");

        if (rid is null || !ctx.Relaciones.TryGetValue(rid, out var parte))
        {
            ctx.SinDibujar++;
            ctx.Avisar($"La imagen «{nombre}» no trae su archivo (está ligada fuera del libro).");
            return;
        }

        var tipo = Path.GetExtension(parte).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" or ".jpe" => "image/jpeg",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".svg" => "image/svg+xml",
            ".webp" => "image/webp",
            _ => null,
        };

        if (tipo is null)
        {
            ctx.SinDibujar++;
            ctx.Avisar($"La imagen «{nombre}» es {Path.GetExtension(parte).TrimStart('.').ToUpperInvariant()} y el navegador no la muestra: no se dibuja (en Excel sí se ve).");
            return;
        }

        if (!ctx.Medios.TryGetValue(parte, out var bytes))
        {
            bytes = ctx.Libro.LeerDelArchivo(parte);
            ctx.Medios[parte] = bytes;
        }

        if (bytes is null)
        {
            ctx.SinDibujar++;
            ctx.Avisar($"La imagen «{nombre}» no se pudo leer del libro ({parte}).");
            return;
        }

        // La caja en la hoja (las imagenes de los libros no van giradas; si lo estan, se giran entera).
        var (x0, y0) = m.Aplicar(0, 0);
        var (x1, y1) = m.Aplicar(cx, 0);
        var (x2, y2) = m.Aplicar(0, cy);
        var ancho = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        var alto = Math.Sqrt((x2 - x0) * (x2 - x0) + (y2 - y0) * (y2 - y0));
        var (mx, my) = m.Aplicar(cx / 2, cy / 2);
        var giro = Math.Atan2(y1 - y0, x1 - x0) * 180 / Math.PI;
        var caja = new Caja(mx - ancho / 2, my - alto / 2, ancho, alto);

        if (ancho < 0.1 || alto < 0.1)
        {
            return;
        }

        // srcRect: lo que se ve de la imagen (en milesimas de por ciento de cada lado; negativo es
        // margen). La imagen entera se agranda para que lo que se ve llene la caja, y se recorta.
        var src = blipFill?.Element(A + "srcRect");
        double Lado(string n) => Numero((string?)src?.Attribute(n)) / 100000;
        var (l, t, r, b) = (Lado("l"), Lado("t"), Lado("r"), Lado("b"));
        var fx = Math.Max(0.01, 1 - l - r);
        var fy = Math.Max(0.01, 1 - t - b);
        var (iw, ih) = (ancho / fx, alto / fy);
        var (ix, iy) = (caja.X - l * iw, caja.Y - t * ih);
        var recortar = l > 0 || t > 0 || r > 0 || b > 0;
        var sb = lz.Sb;
        sb.Append("<g");

        if (Math.Abs(giro) > 0.01)
        {
            sb.Append(" transform=\"rotate(").Append(N(giro)).Append(' ').Append(N(mx)).Append(' ').Append(N(my)).Append(")\"");
        }

        sb.Append('>');

        if (recortar)
        {
            var id = "dbjr" + (ctx.Ids++).ToString(Inv);
            sb.Append("<clipPath id=\"").Append(id).Append("\"><rect x=\"").Append(N(caja.X)).Append("\" y=\"").Append(N(caja.Y)).Append("\" width=\"")
              .Append(N(caja.Ancho)).Append("\" height=\"").Append(N(caja.Alto)).Append("\"/></clipPath><g clip-path=\"url(#").Append(id).Append(")\">");
        }

        sb.Append("<image x=\"").Append(N(ix)).Append("\" y=\"").Append(N(iy)).Append("\" width=\"").Append(N(iw)).Append("\" height=\"").Append(N(ih))
          .Append("\" preserveAspectRatio=\"none\" href=\"data:").Append(tipo).Append(";base64,").Append(Convert.ToBase64String(bytes)).Append("\"/>");

        if (recortar)
        {
            sb.Append("</g>");
        }

        // El borde de la imagen, si lo trae.
        if (Linea(spPr, pic.Element(Xdr + "style"), ctx.TemaLibro) is { } borde)
        {
            sb.Append("<rect x=\"").Append(N(caja.X)).Append("\" y=\"").Append(N(caja.Y)).Append("\" width=\"").Append(N(caja.Ancho)).Append("\" height=\"")
              .Append(N(caja.Alto)).Append("\" fill=\"none\" stroke=\"#").Append(borde.Color.Rgb).Append("\" stroke-width=\"").Append(N(borde.Grueso)).Append('"');

            if (borde.Guiones is not null)
            {
                sb.Append(" stroke-dasharray=\"").Append(borde.Guiones).Append('"');
            }

            sb.Append("/>");
        }

        sb.Append("</g>");
        lz.Tinta(caja.X, caja.Y);
        lz.Tinta(caja.X2, caja.Y2);
        ctx.Salen++;
        lz.Formas++;
        lz.ConContenido++;
    }

    // ------------------------------------------------------------------ el tema

    /// <summary>Lo del tema del libro que usan los dibujos: colores, letras y los gruesos de linea de los estilos.</summary>
    private sealed class TemaDelLibro
    {
        public IReadOnlyList<string> Colores { get; init; } = Array.Empty<string>();

        /// <summary>La letra del cuerpo (+mn-lt) y la de los titulos (+mj-lt).</summary>
        public string Menor { get; init; } = "Calibri";

        public string Mayor { get; init; } = "Cambria";

        private List<(double Grueso, string Guion)> Lineas { get; init; } = new();

        /// <summary>La linea idx (1, 2, 3...) de a:lnStyleLst; la ultima si pide una que no hay.</summary>
        public (double Grueso, string Guion)? Linea(int idx) =>
            Lineas.Count == 0 ? (new[] { 0.75, 1.5, 2.25 }[Math.Clamp(idx, 1, 3) - 1], "solid") : Lineas[Math.Clamp(idx, 1, Lineas.Count) - 1];

        public static TemaDelLibro Leer(LibroConFormato libro)
        {
            var colores = libro.Estilos.ColoresDelTema;
            var raiz = libro.Parte(libro.RutaDelTema) is { } b ? Xml(b)?.Root : null;
            var fuentes = raiz?.Descendants(A + "fontScheme").FirstOrDefault();
            var lineas = new List<(double, string)>();

            foreach (var ln in raiz?.Descendants(A + "lnStyleLst").FirstOrDefault()?.Elements(A + "ln") ?? Enumerable.Empty<XElement>())
            {
                lineas.Add((Numero((string?)ln.Attribute("w")) / Emu, (string?)ln.Element(A + "prstDash")?.Attribute("val") ?? "solid"));
            }

            return new TemaDelLibro
            {
                Colores = colores.Count >= 12 ? colores : new[] { "FFFFFF", "000000", "E7E6E6", "44546A", "4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47", "0563C1", "954F72" },
                Menor = (string?)fuentes?.Element(A + "minorFont")?.Element(A + "latin")?.Attribute("typeface") is { Length: > 0 } mn ? mn : "Calibri",
                Mayor = (string?)fuentes?.Element(A + "majorFont")?.Element(A + "latin")?.Attribute("typeface") is { Length: > 0 } mj ? mj : "Cambria",
                Lineas = lineas,
            };
        }
    }

    // ------------------------------------------------------------------ utilidades

    /// <summary>Una matriz afin como la de SVG: x' = A·x + C·y + E, y' = B·x + D·y + F.</summary>
    private readonly record struct Matriz(double A, double B, double C, double D, double E, double F)
    {
        public static Matriz Traslado(double x, double y) => new(1, 0, 0, 1, x, y);

        public static Matriz Escala(double sx, double sy) => new(sx, 0, 0, sy, 0, 0);

        public static Matriz Giro(double grados)
        {
            var r = grados * Math.PI / 180;
            var (c, s) = (Math.Cos(r), Math.Sin(r));
            return new Matriz(c, s, -s, c, 0, 0);
        }

        /// <summary>Esta despues de «o» (primero se aplica «o»).</summary>
        public Matriz Por(Matriz o) => new(A * o.A + C * o.B, B * o.A + D * o.B, A * o.C + C * o.D, B * o.C + D * o.D,
            A * o.E + C * o.F + E, B * o.E + D * o.F + F);

        public (double X, double Y) Aplicar(double x, double y) => (A * x + C * y + E, B * x + D * y + F);
    }

    private static XDocument? Xml(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            return XDocument.Load(ms);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static string RelsDe(string parte)
    {
        var i = parte.LastIndexOf('/');
        return $"{parte[..(i + 1)]}_rels/{parte[(i + 1)..]}.rels";
    }

    private static double Numero(string? s) => double.TryParse(s, NumberStyles.Float, Inv, out var v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : 0;

    private static int Entero(string? s) => int.TryParse(s, NumberStyles.Integer, Inv, out var v) ? v : 0;

    /// <summary>Un numero del SVG: a centesimas de punto, sin ceros de mas.</summary>
    internal static string N(double v)
    {
        var s = Math.Round(v, 2).ToString("0.##", Inv);
        return s == "-0" ? "0" : s;
    }

    private static string N3(double v) => Math.Round(v, 3).ToString("0.###", Inv);

    /// <summary>Texto para XML (el SVG va como archivo y dentro de la pagina): sin los caracteres que XML no admite.</summary>
    internal static string Escapar(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(s.Length + 8);

        foreach (var ch in s)
        {
            switch (ch)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '"':
                    sb.Append("&quot;");
                    break;
                default:
                    if (ch >= ' ' || ch is '\n' or '\t')
                    {
                        sb.Append(ch);
                    }

                    break;
            }
        }

        return sb.ToString();
    }
}
