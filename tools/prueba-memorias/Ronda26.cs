using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Vista3D;

namespace CadLink.Pruebas;

// ============================================================================
//  [41] RONDA 26
//
//  1. Las vistas de 2.1.1 sin fondo (sin cielo ni piso), con la sombra del edificio y recortadas a el.
//  2. Los modos y los desplazamientos con la malla de ETABS: la estructura pintada con su malla y sus contornos (ImagenRgb en el EMF y en
//     el SVG), con «Líneas» y con «Extruido»; la malla de un cuadrilatero, de un triangulo y de un poligono en L.
//  3. Dos figuras del modelo por hoja: el alto de cada figura en el Word y en la vista previa, sin saltos entre ellas.
//  4. 2.1.2: los estados de carga y las combinaciones guardados (modelo\cargas.json) como las tablas de ETABS de la memoria modelo.
//  5. El indice y el indice de figuras con la barra azul (en el encabezado de su apartado en el Word, en cada hoja de la vista previa) y
//     la letra del indice de figuras de la memoria modelo (Calibri de 10 pt, en mayusculas).
//  6. DATOS y MASA PARTICIPATIVA del libro de sismo: fuera de las listas de CadLink, igual en Excel, y la memoria como antes.
//
//  Nada depende de la fecha de hoy.
// ============================================================================

/// <summary>Lo que dibuja una escena, con lo que va dentro de sus imagenes (ImagenRgb.Origen) en su lugar (ronda 26).</summary>
internal static class EscenaPlana
{
    public static List<Primitiva> Planas(this Escena2D e)
    {
        var res = new List<Primitiva>(e.Primitivas.Count);

        foreach (var p in e.Primitivas)
        {
            if (p is ImagenRgb im)
            {
                res.AddRange(im.Origen);
            }
            else
            {
                res.Add(p);
            }
        }

        return res;
    }
}

internal static class PruebaRonda26
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var plantilla = Path.Combine(carpetaHojas, "1. ANALISIS SISMICO DINAMICO.xlsm");
        var antes = File.ReadAllBytes(plantilla);
        SinFondo();
        LaMalla();
        Malla(carpetaHojas, Path.Combine(salida, "malla"));
        DosPorHojaEnLaMemoria(carpetaHojas, Path.Combine(salida, "dos"));
        Cargas(Path.Combine(salida, "cargas"));
        ElIndice(Path.Combine(salida, "indice"));
        HojasSoloEnExcel(carpetaHojas);
        Check("[41] la plantilla del libro de sismo no cambió (byte a byte)", File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(antes));
    }

    // ------------------------------------------------------------------------------------ 1. sin fondo

    private static void SinFondo()
    {
        var casa = PruebaVistas25.CasaDeEjemplo();
        var vistas = VistasDelModelo.Todas.ToDictionary(v => v, v => VistasDelModelo.Pintar(casa, v));
        int Cuenta(VistasDelModelo.VistaPintada p, Func<(byte R, byte G, byte B), bool> es)
        {
            var n = 0;

            for (var y = 0; y < p.Alto; y += 2)
            {
                for (var x = 0; x < p.Ancho; x += 2)
                {
                    n += es(p.Pixel(x, y)) ? 1 : 0;
                }
            }

            return n;
        }

        // El cielo de la ronda 25 era (0.74, 0.84, 0.95) a (0.93, 0.95, 0.97): azul claro; el piso, gris tibio (0.86, 0.85, 0.82).
        var cielo = vistas.Values.Sum(p => Cuenta(p, c => c.B >= 200 && c.B - c.R >= 12 && c.R >= 170));
        var todos = vistas.Values.Sum(p => (p.Ancho / 2) * (p.Alto / 2));
        Check("[41.1] sin fondo: nada del cielo azulado (a lo más algún reflejo del acero) y el blanco del papel alrededor (las cuatro esquinas de cada vista)",
            cielo < todos / 5000 && vistas.Values.All(p => new[] { p.Pixel(0, 0), p.Pixel(p.Ancho - 1, 0), p.Pixel(0, p.Alto - 1), p.Pixel(p.Ancho - 1, p.Alto - 1) }
                .All(c => c is { R: >= 250, G: >= 250, B: >= 250 })), $"{cielo} pixeles de cielo");
        Check("[41.1] la sombra del edificio sobre el papel: grises neutros (sin el piso gris tibio)",
            vistas.Where(v => v.Key != VistaDelRender.Azotea).All(v => Cuenta(v.Value, c => c.R == c.G && c.G == c.B && c.R is >= 170 and <= 235) > 500));

        // Recortada: lo que no es blanco llega a unos pixeles de cada orilla (el margen del recorte, 2.5 % del lado mayor).
        foreach (var (v, p) in vistas)
        {
            int x0 = p.Ancho, y0 = p.Alto, x1 = 0, y1 = 0;

            for (var y = 0; y < p.Alto; y++)
            {
                for (var x = 0; x < p.Ancho; x++)
                {
                    var c = p.Pixel(x, y);

                    if (c.R < VistasDelModelo.CasiBlanco || c.G < VistasDelModelo.CasiBlanco || c.B < VistasDelModelo.CasiBlanco)
                    {
                        (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
                    }
                }
            }

            var m = (int)Math.Ceiling(VistasDelModelo.MargenDelRecorte * Math.Max(x1 - x0 + 1, y1 - y0 + 1)) + 2;
            Check($"[41.1] {VistasDelModelo.Nombre(v)}: recortada al edificio y su sombra con su margen ({p.Ancho} × {p.Alto} px de 2400 × 1860)",
                x0 <= m && y0 <= m && p.Ancho - 1 - x1 <= m && p.Alto - 1 - y1 <= m && p.Ancho * p.Alto < 2400 * 1860, $"{x0} {y0} {p.Ancho - 1 - x1} {p.Alto - 1 - y1} (margen {m})");
        }

        // El edificio llena la imagen (antes iba con 6 % de margen, el cielo y el piso): en la hoja, del alto en que caben dos con su pie.
        var f = vistas[VistaDelRender.Frontal];
        var ancho = f.AnchoEnLaMemoria(VistasDelModelo.Pie(VistaDelRender.Frontal));
        Check("[41.1] más grande en la hoja: el edificio llena la imagen, que va del alto en que caben dos con su pie (o del ancho útil)",
            ancho <= DosPorHoja.AnchoUtilPt + 0.01
            && (Math.Abs((ancho * f.Alto / f.Ancho) - DosPorHoja.AltoMaximoPt(VistasDelModelo.Pie(VistaDelRender.Frontal))) < 0.3 || Math.Abs(ancho - DosPorHoja.AnchoUtilPt) < 0.01),
            ancho.ToString("0.0", Inv));
    }

    // ------------------------------------------------------------------------------------ 2. la malla

    private static void LaMalla()
    {
        // Un muro de 4 × 3 (unidades) que mide 80 × 60 px en el dibujo: cuadritos de unos 11 px, el valor interpolado de sus nudos.
        var muro = new[] { (0.0, 0.0, 0.0), (4.0, 0.0, 0.0), (4.0, 0.0, 3.0), (0.0, 0.0, 3.0) };
        double Largo((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
            20 * Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)) + ((a.Z - b.Z) * (a.Z - b.Z)));
        var celdas = MallaDeAreas.Celdas(muro, new[] { 0.0, 0.0, 1.0, 1.0 }, Largo);
        Check("[41.2] un muro se parte en su malla (8 × 6 cuadritos de 10 px para 80 × 60 px), con el valor de cada vértice interpolado (0 abajo, 1 arriba)",
            celdas.Count == 8 * 6 && celdas.All(c => c.V.Length == 4 && c.V.Zip(c.T).All(z => Math.Abs(z.Second - (z.First.Z / 3)) < 1e-9)), celdas.Count.ToString(Inv));

        var tri = MallaDeAreas.Celdas(new[] { (0.0, 0.0, 0.0), (3.0, 0.0, 0.0), (0.0, 3.0, 0.0) }, new[] { 0.0, 1.0, 0.0 }, Largo);
        var k = MallaDeAreas.Pedazos(20 * Math.Sqrt(18), MallaDeAreas.PasoPx);
        Check($"[41.2] un triángulo en k² triangulitos (por su lado mayor, 85 px: k = {k}), que suman su área", tri.Count == k * k && k == 8
            && Math.Abs(tri.Sum(c => Area(c.V)) - 4.5) < 1e-6);

        // Una losa en L (6 vertices): la rejilla recortada con ella cubre su area y los valores quedan entre los de sus nudos.
        var ele = new[] { (0.0, 0.0, 3.0), (6.0, 0.0, 3.0), (6.0, 2.0, 3.0), (2.0, 2.0, 3.0), (2.0, 5.0, 3.0), (0.0, 5.0, 3.0) };
        var t = new[] { 0.0, 0.6, 0.7, 0.4, 1.0, 0.8 };
        var l = MallaDeAreas.Celdas(ele, t, Largo);
        Check("[41.2] una losa en L: la rejilla recortada cubre su área (18 m²), sin salirse, y el color de cada vértice entre el menor y el mayor de sus nudos",
            l.Count > 20 && Math.Abs(l.Sum(c => Area(c.V)) - 18) < 1e-6 && l.All(c => c.T.All(x => x >= -1e-9 && x <= 1 + 1e-9))
            && l.All(c => c.V.All(p => Math.Abs(p.Z - 3) < 1e-9)), $"{l.Count} celdas, {l.Sum(c => Area(c.V)):0.###} m²");
        Check("[41.2] a lo más MaxPorLado cuadritos por lado (un muro enorme no hace millones)",
            MallaDeAreas.Celdas(muro, new[] { 0.0, 0.0, 1.0, 1.0 }, (a, b) => 1000 * Largo(a, b)).Count == MallaDeAreas.MaxPorLado * MallaDeAreas.MaxPorLado);
    }

    private static double Area(IReadOnlyList<(double X, double Y, double Z)> v)
    {
        var (nx, ny, nz) = (0.0, 0.0, 0.0);

        for (var i = 0; i < v.Count; i++)
        {
            var (a, b) = (v[i], v[(i + 1) % v.Count]);
            nx += (a.Y * b.Z) - (a.Z * b.Y);
            ny += (a.Z * b.X) - (a.X * b.Z);
            nz += (a.X * b.Y) - (a.Y * b.X);
        }

        return Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz)) / 2;
    }

    private static List<BloqueDibujo> DelModelo(MemoriaArmada doc) => doc.Cuerpo.OfType<BloqueDibujo>()
        .Where(b => b.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal) || b.Figura.Huella.StartsWith("desplazamientos", StringComparison.Ordinal)).ToList();

    private static void Malla(string carpetaHojas, string carpeta)
    {
        var (p, _, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);

        foreach (var estilo in new[] { EstiloDeVista3D.Lineas, EstiloDeVista3D.Extruido })
        {
            p.Figuras3D = estilo;
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var doc = new ArmadorMemoria(carpeta).Armar(p);
            var seg = reloj.Elapsed.TotalSeconds;
            var figs = DelModelo(doc);
            var imagenes = figs.Select(f => f.Figura.Escenas[0].Primitivas.OfType<ImagenRgb>().ToList()).ToList();
            Check($"[41.2] {estilo}: los 3 modos y los 4 desplazamientos con la estructura pintada con su malla (una ImagenRgb «malla» en el lugar de los polígonos)",
                figs.Count == 7 && imagenes.All(l => l.Count == 1 && l[0].Capa == "malla" && l[0].Origen.Count > 100)
                && figs.All(f => !f.Figura.Escenas[0].Primitivas.Any(x => x.Capa is "muro" or "losa" or "barra" or "sin-deformar" or "area-extruida" or "barra-extruida"))
                && figs.All(f => f.Figura.Escenas[0].Primitivas.OfType<Texto>().Any(x => x.Capa == "titulo"))
                && figs.All(f => f.Figura.Escenas[0].Primitivas.Any(x => x.Capa == "leyenda")), $"{figs.Count} figuras");
            Check($"[41.2] {estilo}: en unos segundos las siete ({seg:0.0} s) y cada imagen a 2 pixeles por px del lienzo", seg < 60
                && imagenes.All(l => l.Count == 1 && Math.Abs(l[0].AnchoPx / l[0].Ancho - RasterDeLaMalla.Resolucion) < 0.02));

            // El contorno suave (muchos tonos de la escala), el papel blanco alrededor y lineas oscuras (la malla y las orillas).
            var im = imagenes[0][0];
            var colores = new HashSet<int>();
            var (blancos, oscuros) = (0, 0);

            for (var k = 0; k < im.AnchoPx * im.AltoPx; k++)
            {
                var (r, g, b) = (im.Rgb[k * 3], im.Rgb[(k * 3) + 1], im.Rgb[(k * 3) + 2]);
                colores.Add((r << 16) | (g << 8) | b);
                blancos += r == 255 && g == 255 && b == 255 ? 1 : 0;
                oscuros += r + g + b < 200 ? 1 : 0;
            }

            var n = im.AnchoPx * im.AltoPx;
            Check($"[41.2] {estilo}: el contorno suave de ETABS (más de 800 tonos), el fondo blanco y las líneas oscuras de la malla y de las orillas",
                colores.Count > 800 && blancos > n / 5 && oscuros > n / 2000, $"{colores.Count} tonos, {100.0 * blancos / n:0}% blanco, {100.0 * oscuros / n:0.0}% oscuro");

            var svg = SvgDeEscena.Escribir(figs[0].Figura.Escenas[0]);
            var emf = LectorEmf.Leer(DibujosDeLaMemoria.Emf(figs[0], DibujosDeLaMemoria.Disposicion(figs[0].Figura, 504)));
            Check($"[41.2] {estilo}: en la vista previa un <image> PNG dentro del SVG; en el Word un EMF con su STRETCHDIBITS de 24 bits que LectorEmf lee completo",
                svg.Contains("<image class=\"malla\"", StringComparison.Ordinal) && svg.Contains("data:image/png;base64,", StringComparison.Ordinal)
                && emf.Bien && emf.Dibujos.Count(d => d.Tipo == "imagen") == 1 && emf.Dibujos.Any(d => d.Tipo == "texto"), string.Join("; ", emf.Problemas.Take(3)));
            Check($"[41.2] {estilo}: el EMF no pesa de más (menos de 3 MB cada figura)", emf.Bytes < 3_000_000, (emf.Bytes / 1024).ToString(Inv) + " KB");
        }

        p.Figuras3D = null;
    }

    // ------------------------------------------------------------------------------------ 3. dos por hoja

    private static void DosPorHojaEnLaMemoria(string carpetaHojas, string carpeta)
    {
        var (p, _, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        VistasEnLaMemoria.Agregar(p, carpeta, PruebaVistas25.CasaDeEjemplo());
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var docx = Path.Combine(carpeta, "dos.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Parte(docx, "word/document.xml");
        var figuras = doc.Figuras.Where(f => f is BloqueImagen bi && DosPorHoja.EsDelModelo(bi.Ruta) || f is BloqueDibujo { Figura.DosPorHoja: true }).ToList();
        var extents = Regex.Matches(w, "<w:p><w:pPr><w:keepNext/><w:spacing w:before=\"240\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing><wp:inline[^>]*><wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>(?:(?!</w:p>).)*?name=\"Figura ([0-9.]+)\"", RegexOptions.Singleline)
            .ToDictionary(m => m.Groups[3].Value, m => (long.Parse(m.Groups[1].Value, Inv) / 12700.0, long.Parse(m.Groups[2].Value, Inv) / 12700.0));
        var malas = figuras.Where(f => !extents.TryGetValue(f.Numero, out var e) || e.Item2 > DosPorHoja.AltoMaximoPt(f.Pie) + 0.5 || e.Item1 > DosPorHoja.AnchoUtilPt + 0.5).ToList();
        Check("[41.3] en el Word, cada figura del modelo (2.1.1, 2.2.1, 2.3.3, 2.3.6 y 2.3.7) del alto en que caben dos con su pie en una hoja, pegada a su pie (keepNext)",
            figuras.Count == 4 + 4 + 3 + 4 && malas.Count == 0, string.Join(" | ", malas.Select(f => f.Numero + " " + (extents.TryGetValue(f.Numero, out var e) ? $"{e.Item1:0}×{e.Item2:0}" : "sin figura"))));
        Check("[41.3] … y dos de ellas con sus pies caben en el alto del cuerpo (590 pt)", figuras.All(f =>
            2 * (DosPorHoja.AltoMaximoPt(f.Pie) + DosPorHoja.FijoPorFiguraPt + (DosPorHoja.Renglones(f.Pie) * DosPorHoja.RenglonDelPiePt)) <= ArmadorMemoria.AltoUtilPt));

        // Entre las cuatro vistas de 2.1.1 (y entre las de 2.2.1) no hay saltos de hoja: van seguidas, dos por hoja.
        int Lugar(string numero) => w.IndexOf("name=\"Figura " + numero + "\"", StringComparison.Ordinal);
        bool Seguidas(IEnumerable<BloqueFigura> l)
        {
            var lugares = l.Select(f => Lugar(f.Numero)).ToList();
            return lugares.All(x => x > 0) && lugares.Zip(lugares.Skip(1)).All(z =>
            {
                var tramo = w[z.First..z.Second];
                return !tramo.Contains("w:type=\"page\"", StringComparison.Ordinal) && !tramo.Contains("<w:pageBreakBefore/>", StringComparison.Ordinal) && !tramo.Contains("<w:sectPr", StringComparison.Ordinal);
            });
        }

        var de211 = figuras.Take(4).ToList();
        Check("[41.3] las figuras de 2.1.1, de 2.2.1, de los modos y de cada estado de desplazamientos van seguidas, sin saltos de hoja entre ellas",
            Seguidas(de211) && Seguidas(figuras.Skip(4).Take(4)) && Seguidas(figuras.Where(f => f is BloqueDibujo d && d.Figura.Huella.StartsWith("modos-3d|", StringComparison.Ordinal))));
        PruebaVistas25.RevisarSaltos(w, "[41.3] el Word con las figuras dos por hoja");

        // La vista previa: el mismo ancho (2.1.1 y 2.2.1 por su AnchoPt; los dibujos por su disposicion).
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        var dibujo = figuras.OfType<BloqueDibujo>().First();
        var d0 = DibujosDeLaMemoria.Disposicion(dibujo.Figura, GeneradorWord.AnchoUtilPt());
        Check("[41.3] en la vista previa cada figura mide lo mismo que en el Word",
            figuras.OfType<BloqueImagen>().All(b => extents.TryGetValue(b.Numero, out var e) && html.Contains($"style=\"width:{Math.Min(b.AnchoPt ?? 0, 504).ToString("0.##", Inv)}pt\"", StringComparison.Ordinal)
                                                  && Math.Abs(e.Item1 - (b.AnchoPt ?? 0)) < 0.6)
            && Math.Abs(d0.AltoPt - extents[dibujo.Numero].Item2) < 0.6 && html.Contains("height:" + Math.Round(d0.AltoPt, 2).ToString("0.##", Inv) + "pt", StringComparison.Ordinal),
            $"{d0.AnchoPt:0.#} × {d0.AltoPt:0.#}");
    }

    // ------------------------------------------------------------------------------------ 4. 2.1.2

    internal static CargasDelModelo CargasDeEjemplo() => CargasDelModelo.De("ETABS", @"C:\Modelos\Casa.EDB", "2025-01-01 00:00",
        new[] { ("Dead", 1, (double?)1.0), ("PERMANENTE", 2, (double?)0.0), ("Live", 3, (double?)0.0), ("VIVAINST", 3, (double?)0.0), ("SX", 5, (double?)0.0) },
        new[] { ("Dead", 1, 0), ("Modal", 3, 1), ("SX_DIN", 4, 0), ("SY_DIN", 4, 0) },
        new[]
        {
            ("1.3 CM + 1.5 CVMAX", 0, (IEnumerable<(string, double)>)new[] { ("Dead", 1.3), ("PERMANENTE", 1.3), ("Live", 1.5) }),
            ("30%SX + 100%SY + TY", 0, new[] { ("1.1 CM + 1.1 CVINST", 1.0), ("SX_DIN", 0.3), ("SY_DIN", 1.0) }),
            ("ENVOLX", 1, new[] { ("ASX", 1.0), ("BSX", 1.0) }),
        });

    private static void Cargas(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var c = CargasDeEjemplo();
        Check("[41.4] los tipos con el nombre de las tablas de ETABS (Dead, Superimposed Dead, Seismic; Linear Static, Modal - Eigen, Response Spectrum; Linear Add, Envelope)",
            c.Patrones.Select(x => x.Tipo).SequenceEqual(new[] { "Dead", "Superimposed Dead", "Live", "Live", "Seismic" })
            && c.Casos.Select(x => x.Tipo).SequenceEqual(new[] { "Linear Static", "Modal - Eigen", "Response Spectrum", "Response Spectrum" })
            && c.Combinaciones.Select(x => x.Tipo).SequenceEqual(new[] { "Linear Add", "Linear Add", "Envelope" }));
        c.Guardar(carpeta);
        var leida = CargasDelModelo.Leer(carpeta)!;
        Check("[41.4] se guarda en modelo\\cargas.json y se lee igual (ida y vuelta); una versión más nueva da InvalidDataException",
            File.Exists(Path.Combine(carpeta, "modelo", "cargas.json")) && leida.Json() == c.Json() && leida.Huella == c.Huella
            && Lanza(() => CargasDelModelo.DeJson("{\"version\": 99}")) && CargasDelModelo.Leer(Path.Combine(carpeta, "no-hay")) is null);

        var tablas = EstadosDeCargaEnLaMemoria.Tablas(c);
        Check("[41.4] ronda 27: una sola tabla, como la memoria modelo: «TABLE:  Load Combination Definitions» con Name y Load Name (sin patrones, casos, SF ni Type)",
            tablas.Count == 1 && tablas[0].Titulo == "TABLE:  Load Combination Definitions" && tablas[0].Columnas.SequenceEqual(new[] { "Name", "Load Name" })
            && tablas[0].AnchosPt.SequenceEqual(new[] { 231.0, 126.0 }) && !tablas[0].EspacioAntes);
        Check("[41.4] un renglón por término de cada combinación, con el nombre repetido (como en la memoria modelo)",
            tablas[0].Filas.Count == 8 && tablas[0].Filas[0].SequenceEqual(new[] { "1.3 CM + 1.5 CVMAX", "Dead" })
            && tablas[0].Filas[4].SequenceEqual(new[] { "30%SX + 100%SY + TY", "SX_DIN" }) && tablas[0].Filas[6].SequenceEqual(new[] { "ENVOLX", "ASX" })
            && tablas[0].Filas.All(f => f.Count == 2));

        // En la memoria: 2.1.2 con sus tablas; el Word con el formato de la exportacion de ETABS y la vista previa igual.
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CARGAS" });
        var sinCargas = new ArmadorMemoria(Path.Combine(carpeta, "vacia")).Armar(p);
        Check("[41.4] sin leer el modelo, 2.1.2 sale como antes (sin tablas ni avisos nuevos)",
            !sinCargas.Cuerpo.OfType<BloqueTablaDelModelo>().Any() && !sinCargas.Avisos.Any(a => a.StartsWith("2.1.2 ", StringComparison.Ordinal)));
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var i212 = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.1.2" });
        var i22 = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.2" });
        Check("[41.4] con cargas.json, la tabla en 2.1.2 (entre su título y 2.2) y ninguna más en la memoria", i212 > 0 && i22 > i212
            && doc.Cuerpo.GetRange(i212, i22 - i212).OfType<BloqueTablaDelModelo>().Count() == 1 && doc.Cuerpo.OfType<BloqueTablaDelModelo>().Count() == 1);
        var docx = Path.Combine(carpeta, "cargas.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Parte(docx, "word/document.xml");
        var inicio = w.IndexOf("TABLE:  Load Combination Definitions", StringComparison.Ordinal);
        var tbls = Regex.Matches(w, "<w:tbl><w:tblPr><w:tblW[^>]*/><w:jc w:val=\"center\"/>.*?</w:tbl>", RegexOptions.Singleline).Select(m => m.Value).Where(x => x.Contains("TABLE:  ", StringComparison.Ordinal)).ToList();
        Check("[41.4] en el Word: una tabla de Word (no imagen), centrada, con el título en turquesa (33CCCC) de todo el ancho y los encabezados en amarillo (FFFF00), en negritas",
            inicio > 0 && tbls.Count == 1 && !w.Contains("Load Pattern Definitions", StringComparison.Ordinal) && !w.Contains("Load Case Definitions", StringComparison.Ordinal)
            && tbls.All(x => x.Contains("<w:gridSpan w:val=\"2\"/>", StringComparison.Ordinal) && x.Contains("w:fill=\"33CCCC\"", StringComparison.Ordinal)
                             && Regex.Matches(x, "w:fill=\"FFFF00\"").Count == 4 && x.Contains("<w:b/>", StringComparison.Ordinal)));
        var t0 = tbls.Count > 0 ? tbls[0] : string.Empty;
        var textos = Regex.Matches(t0, "<w:t xml:space=\"preserve\">([^<]*)</w:t>").Select(m => m.Groups[1].Value).ToList();
        Check("[41.4] … la estructura de la memoria modelo: dos columnas de 231 y 126 pt (4620 y 2520 twips), el título, Name y Load Name centrados, el renglón de unidades vacío y luego Name | Load Name por término",
            t0.Contains("<w:tblGrid><w:gridCol w:w=\"4620\"/><w:gridCol w:w=\"2520\"/></w:tblGrid>", StringComparison.Ordinal)
            && textos.Take(3).SequenceEqual(new[] { "TABLE:  Load Combination Definitions", "Name", "Load Name" })
            && textos.Skip(3).Take(4).SequenceEqual(new[] { "1.3 CM + 1.5 CVMAX", "Dead", "1.3 CM + 1.5 CVMAX", "PERMANENTE" })
            && textos.Count == 3 + (8 * 2) && !textos.Contains("Linear Add") && !textos.Contains("1.3"));
        Check("[41.4] … los tres renglones de arriba se repiten en cada hoja (tblHeader) y ningún renglón se parte (cantSplit); Aptos Narrow de 14 pt (los 11 pt de Excel como se ven en la hoja), renglones de 18.65 pt y la rejilla gris clara",
            tbls.All(x => Regex.Matches(x, "<w:tblHeader/>").Count == 3 && Regex.Matches(x, "<w:cantSplit/>").Count == Regex.Matches(x, "<w:tr>").Count
                          && Regex.Matches(x, "<w:trHeight w:val=\"373\" w:hRule=\"atLeast\"/>").Count == Regex.Matches(x, "<w:tr>").Count
                          && x.Contains("w:ascii=\"Aptos Narrow\"", StringComparison.Ordinal) && x.Contains("<w:sz w:val=\"28\"/>", StringComparison.Ordinal)
                          && x.Contains("w:color=\"E0E0E0\"", StringComparison.Ordinal)));
        Check("[41.4] … con cada término (30%SX + 100%SY + TY · SX_DIN, ENVOLX · BSX)",
            t0.Contains(">30%SX + 100%SY + TY<", StringComparison.Ordinal) && t0.Contains(">BSX<", StringComparison.Ordinal) && Regex.Matches(t0, "<w:tr>").Count == 3 + 8);
        PruebaVistas25.RevisarSaltos(w, "[41.4] el Word con 2.1.2");
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        Check("[41.4] en la vista previa las mismas tablas, con sus tres renglones de arriba en su thead (la paginación los repite al partirla)",
            Regex.Matches(html, "<table class=\"csi\"").Count == 1 && Regex.Matches(html, "<thead><tr class=\"csi-tit\"><td colspan=\"2\">TABLE:  Load Combination Definitions").Count == 1
            && html.Contains("<col style=\"width:231pt\"><col style=\"width:126pt\">", StringComparison.Ordinal) && !html.Contains("Load Pattern Definitions", StringComparison.Ordinal)
            && html.Contains("table.csi tr.csi-enc td{background:#FFFF00", StringComparison.Ordinal) && html.Contains("copia.appendChild(t.tHead.cloneNode(true))", StringComparison.Ordinal));

        // «Agregar vistas del modelo» con las cargas: las guarda y crea 2.1.2 si alguien la quito.
        var q = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CARGAS 2" });
        q.Secciones.RemoveAll(s => s.Plantilla == EstadosDeCargaEnLaMemoria.Seccion);
        var dir = Path.Combine(carpeta, "boton");
        var r = VistasEnLaMemoria.Agregar(q, dir, PruebaVistas25.CasaDeEjemplo(), null, CargasDeEjemplo());
        var numeros = EditorMemoria.NumerarVisibles(q);
        var s212 = q.Secciones.FirstOrDefault(s => s.Plantilla == EstadosDeCargaEnLaMemoria.Seccion);
        Check("[41.4] «Agregar vistas del modelo» guarda las cargas junto al modelo, vuelve a crear 2.1.2 en su lugar y lo dice",
            File.Exists(CargasDelModelo.Ruta(dir)) && s212 is not null && numeros.TryGetValue(s212, out var n212) && n212 == "2.1.2"
            && numeros.First(x => x.Key.Plantilla == "datos-salida").Value == "2.2" && r.Cargas is not null
            && VistasEnLaMemoria.Mensaje(PruebaVistas25.CasaDeEjemplo(), r).Contains("en 2.1.2, 5 patrones de carga, 4 casos y 3 combinaciones", StringComparison.Ordinal),
            VistasEnLaMemoria.Mensaje(PruebaVistas25.CasaDeEjemplo(), r));
    }

    private static bool Lanza(Action a)
    {
        try
        {
            a();
            return false;
        }
        catch (InvalidDataException)
        {
            return true;
        }
    }

    // ------------------------------------------------------------------------------------ 5. el indice

    private static void ElIndice(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "INDICE" });
        VistasEnLaMemoria.Agregar(p, carpeta, PruebaVistas25.CasaDeEjemplo());
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var docx = Path.Combine(carpeta, "indice.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Parte(docx, "word/document.xml");

        // El apartado del indice (el segundo sectPr) y su encabezado.
        var sects = Regex.Matches(w, "<w:sectPr[^>]*>.*?</w:sectPr>", RegexOptions.Singleline).Select(m => m.Value).ToList();
        var rid = Regex.Match(sects.Count > 1 ? sects[1] : string.Empty, "headerReference w:type=\"default\" r:id=\"([^\"]+)\"").Groups[1].Value;
        var rels = Parte(docx, "word/_rels/document.xml.rels");
        var destino = Regex.Match(rels, "Id=\"" + Regex.Escape(rid) + "\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
        destino = destino.Length > 0 ? destino : Regex.Match(rels, "Target=\"([^\"]+)\"[^>]*Id=\"" + Regex.Escape(rid) + "\"").Groups[1].Value;
        var enc = destino.Length > 0 ? Parte(docx, "word/" + destino) : string.Empty;
        var indice = w.IndexOf("TOC \\o", StringComparison.Ordinal);
        var figuras = w.IndexOf("TOC \\h \\z \\c", StringComparison.Ordinal);
        Check("[41.5] en el Word, el índice y el índice de figuras van en su apartado, cuyo encabezado trae la barra azul de la memoria modelo (0070C0, borde 000099, 31.3 × 581.5 pt): se repite en cada hoja",
            rid.Length > 0 && Regex.IsMatch(enc, "<wp:extent cx=\"397510\" cy=\"7385050\" ?/>") && enc.Contains("0070C0", StringComparison.Ordinal)
            && enc.Contains("000099", StringComparison.Ordinal) && enc.Contains("wrapSquare", StringComparison.Ordinal)
            && indice > 0 && figuras > indice && w.IndexOf(sects[1], StringComparison.Ordinal) > figuras, $"{rid} → {destino}");

        // La letra del indice de figuras: la del estilo «Tabla de ilustraciones» de la memoria modelo (Calibri del tema, 10 pt, mayusculas),
        // sin letra propia en los renglones guardados.
        var estilos = Parte(docx, "word/styles.xml");
        var tabla = Regex.Match(estilos, "<w:style [^>]*w:styleId=\"Tabladeilustraciones\".*?</w:style>", RegexOptions.Singleline).Value;
        var renglones = Regex.Matches(w, "<w:p><w:pPr><w:pStyle w:val=\"Tabladeilustraciones\"/></w:pPr>(?:(?!</w:p>).)*</w:p>", RegexOptions.Singleline).Select(m => m.Value).ToList();
        Check("[41.5] el índice de figuras con la letra y el tamaño de la memoria modelo: «Tabla de ilustraciones» (Calibri del tema, 10 pt, en mayúsculas), sin otra letra en sus renglones",
            tabla.Contains("w:asciiTheme=\"minorHAnsi\"", StringComparison.Ordinal) && tabla.Contains("<w:sz w:val=\"20\"/>", StringComparison.Ordinal) && tabla.Contains("<w:caps/>", StringComparison.Ordinal)
            && renglones.Count == doc.Figuras.Count && renglones.All(x => !x.Contains("<w:rFonts", StringComparison.Ordinal) && !x.Contains("<w:sz ", StringComparison.Ordinal))
            && renglones[0].Contains("Fig. 2.1 Vista frontal de la edificación en 3D", StringComparison.Ordinal), renglones.Count.ToString(Inv));

        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        Check("[41.5] en la vista previa, las dos hojas del índice llevan la barra azul a la izquierda (en su clase «indice», que la paginación copia a cada hoja) y el texto a su derecha",
            Regex.Matches(html, "<div class=\"pagina indice\">").Count == 2 && html.Contains(".indice .contenido::before{content:'';position:absolute;", StringComparison.Ordinal)
            && html.Contains("background:#0070C0;border:2.25pt solid #000099", StringComparison.Ordinal) && html.Contains("height:min(581.5pt", StringComparison.Ordinal)
            && html.Contains(".indice .contenido{position:relative;padding-left:45pt;}", StringComparison.Ordinal));
        Check("[41.5] … y el índice de figuras con la letra del Word (Calibri de 10 pt, en mayúsculas, sin negritas ni puntos)",
            html.Contains(".tocfig{font-family:Calibri,Carlito,", StringComparison.Ordinal) && Regex.IsMatch(html, @"\.tocfig\{[^}]*font-size:10pt;[^}]*text-transform:uppercase"));
    }

    // ------------------------------------------------------------------------------------ 6. DATOS y MASA PARTICIPATIVA

    private static void HojasSoloEnExcel(string carpetaHojas)
    {
        var sismo = CatalogoMemoria.Hojas.First(h => h.Archivo == "1. ANALISIS SISMICO DINAMICO.xlsm");
        var otra = CatalogoMemoria.Hojas.First(h => h.Clave == "modos");
        Check("[41.6] CadLink no muestra DATOS ni MASA PARTICIPATIVA del libro de sismo (con o sin espacios, en mayúsculas o no); las demás sí, y en otros libros nada cambia",
            CatalogoMemoria.OcultaEnCadLink(sismo, "DATOS") && CatalogoMemoria.OcultaEnCadLink(sismo, "masa participativa ")
            && !CatalogoMemoria.OcultaEnCadLink(sismo, "CORTANTE BASAL X") && !CatalogoMemoria.OcultaEnCadLink(sismo, "ESPECTRO (ER) MOC 2015")
            && !CatalogoMemoria.OcultaEnCadLink(otra, "DATOS") && !CatalogoMemoria.OcultaEnCadLink(null, "DATOS"));

        var libro = CadLink.Memorias.Excel.LibroConFormato.Abrir(Path.Combine(carpetaHojas, sismo.Archivo));
        Check("[41.6] en Excel las dos siguen visibles (la plantilla no cambió) y siguen calculando con el libro",
            libro.Hojas.Any(h => h.Nombre == "DATOS" && !h.Oculta) && libro.Hojas.Any(h => h.Nombre == "MASA PARTICIPATIVA" && !h.Oculta)
            && CadLink.Memorias.Excel.EspectrosDelLibro.TieneEspectros(libro));
        var propuestas = CatalogoMemoria.HojasPropuestas(sismo, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
        Check("[41.6] la memoria como antes: el libro de sismo no pone DATOS ni MASA PARTICIPATIVA en ella",
            !propuestas.Any(h => CatalogoMemoria.OcultaEnCadLink(sismo, h)) && (sismo.Adicionales ?? Array.Empty<(string, string)>()).All(a => !CatalogoMemoria.OcultaEnCadLink(sismo, a.Hoja.Split('|')[0])),
            string.Join(", ", propuestas));
    }

    // ------------------------------------------------------------------------------------ ayudantes

    private static string Parte(string docx, string nombre)
    {
        using var z = ZipFile.OpenRead(docx);

        if (z.GetEntry(nombre) is not { } e)
        {
            return string.Empty;
        }

        using var r = new StreamReader(e.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>«dotnet run -- r26-demo [CARPETA]»: las vistas, las figuras con su malla y 2.1.2, para mirarlas.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var casa = PruebaVistas25.CasaDeEjemplo();

        foreach (var v in VistasDelModelo.Todas)
        {
            File.WriteAllBytes(Path.Combine(carpeta, "r26-" + VistasDelModelo.Nombre(v) + ".png"), VistasDelModelo.Pintar(casa, v).Png());
        }

        var dir = Path.Combine(carpeta, "memoria");
        var (p, _, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, dir, conModos: true);
        VistasEnLaMemoria.Agregar(p, dir, casa, null, CargasDeEjemplo());

        foreach (var estilo in new[] { EstiloDeVista3D.Lineas, EstiloDeVista3D.Extruido })
        {
            p.Figuras3D = estilo;
            var n = 0;

            foreach (var f in DelModelo(new ArmadorMemoria(dir).Armar(p)))
            {
                File.WriteAllText(Path.Combine(carpeta, $"r26-{estilo}-{++n}.svg"), SvgDeEscena.Escribir(f.Figura.Escenas[0]));
            }
        }

        p.Figuras3D = null;
        var doc = new ArmadorMemoria(dir).Armar(p);
        File.WriteAllText(Path.Combine(carpeta, "r26-memoria.html"), GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()), new UTF8Encoding(false));
        GeneradorWord.Escribir(doc, Path.Combine(carpeta, "r26-memoria.docx"));
        Console.WriteLine("Escrito en " + carpeta);
        return 0;
    }
}
