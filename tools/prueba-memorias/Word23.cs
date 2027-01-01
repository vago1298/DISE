using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [36] RONDA 23: LA MEMORIA EN WORD (Y EN LA VISTA PREVIA)
//
//  1. Sin las notas «Dibujo de CadLink, no captura de ETABS…» debajo de las figuras de CadLink (modos y
//     desplazamientos) ni los renglones grises de la vista y la amplificacion; el pie numerado sigue.
//  2. El mapa sismico con el marcador del sitio guardado en la copia (punto, anillo, halo, rotulo y su renglon
//     en la leyenda); sin sitio, sin marcador.
//  3. Las tablas de los espectros hasta Te = 3 s (por su valor), como tabla y como imagen de Excel.
//  4. La portada del capitulo en una sola hoja en el Word (el capitulo 2 y uno de 25 secciones).
//  5. Sin hojas en blanco entre una hoja de calculo y otra (2.3.4): la hoja nueva va en el parrafo (pageBreakBefore),
//     ninguna imagen llena la hoja hasta el ultimo punto y el cambio de apartado es un parrafo minimo.
//  6. La formula de Mo de MOMENTOS TORSIONANTES DINAMICO no sale dos veces (en la imagen de Excel y como croquis).
//
//  Nada depende de la fecha de hoy.
// ============================================================================

internal static class PruebaWord23
{
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";
    private const string Torsion = "MOMENTOS TORSIONANTES DINAMICO";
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

        // Una memoria con el libro de sismo y el de los modos (la de las secciones [33] y [35]).
        var carpeta = Path.Combine(salida, "sismo");
        var (p, sismo, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html, Encoding.UTF8);

        SinNotas(doc, w, html);
        ElSitio(armador, p, sismo, carpeta);
        HastaTresSegundos(armador, p, doc, sismo, html);
        LaPortada(doc, w, salida);
        SinHojasEnBlanco(armador, p, sismo, carpeta);
        LaFormulaDeMo(armador, p, carpeta);
        Check("[36] la plantilla del libro de sismo no cambió (byte a byte)", File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(antes));
    }

    // ------------------------------------------------------------------------------------ 1. sin notas

    private static void SinNotas(MemoriaArmada doc, string w, string html)
    {
        var dibujos = doc.Cuerpo.OfType<BloqueDibujo>().ToList();
        var modos = dibujos.Where(d => d.Hoja == "MODOS").ToList();
        var despl = dibujos.Where(d => d.Hoja == "DESPLAZAMIENTOS HORIZONTALES").ToList();
        Check("[36.1] la memoria lleva las figuras de los modos (3) y de los desplazamientos (4), sin notas debajo",
            modos.Count == 3 && despl.Count == 4 && dibujos.All(d => d.Figura.Notas.Count == 0),
            string.Join(" | ", dibujos.Select(d => $"{d.Numero} {d.Hoja} ({d.Figura.Notas.Count} notas)")));
        string[] prohibidos = { "Dibujo de CadLink", "no captura de ETABS", "Foto de la vista 3D", "diafragma rígido", "Vista 3D como", "Deformada amplificada", "deformada × " };
        var textos = modos.Concat(despl).SelectMany(d => d.Figura.Escenas).SelectMany(e => e.Primitivas.OfType<Texto>()).Select(t => t.Cadena).ToList();
        Check("[36.1] ni en el Word, ni en la vista previa, ni dentro de los dibujos: «Dibujo de CadLink…», «Vista 3D como en ETABS…», «deformada × …»",
            prohibidos.All(x => !w.Contains(x, StringComparison.Ordinal) && !html.Contains(x, StringComparison.Ordinal) && !textos.Any(t => t.Contains(x, StringComparison.Ordinal)))
            && !html.Contains("class=\"nota-dibujo\"", StringComparison.Ordinal),
            string.Join(" | ", prohibidos.Where(x => w.Contains(x, StringComparison.Ordinal) || html.Contains(x, StringComparison.Ordinal) || textos.Any(t => t.Contains(x, StringComparison.Ordinal)))));
        Check("[36.1] el pie numerado sigue: «Fig. 2.4 Desplazamientos de servicio en X: …» en la vista previa y el campo SEQ Fig en el Word",
            html.Contains("Fig. 2.4 Desplazamientos de servicio en X: distorsión máxima", StringComparison.Ordinal)
            && w.Contains("Desplazamientos de servicio en X: distorsión máxima", StringComparison.Ordinal) && w.Contains("SEQ Fig", StringComparison.Ordinal));
        Check("[36.1] los títulos, la escala, CUMPLE y la tríada siguen dentro de los dibujos",
            despl.All(d => d.Figura.Escenas[0].Primitivas.OfType<Texto>().Any(t => t.Capa == "titulo") && d.Figura.Escenas[0].Primitivas.OfType<Texto>().Any(t => t.Capa == "revision"))
            && modos.All(d => d.Figura.Escenas[0].Primitivas.OfType<Texto>().Any(t => t.Capa == "titulo") && d.Figura.Escenas[0].Primitivas.OfType<Texto>().Any(t => t.Capa == "ejes")));
    }

    // ------------------------------------------------------------------------------------ 2. el sitio en el mapa

    private static void ElSitio(ArmadorMemoria armador, ProyectoMemoria p, string sismo, string carpeta)
    {
        // El mapa solo, con el sitio de Oaxaca (el municipio de PRODISIS) y con uno que no es municipio.
        var (lon, lat) = (-96.7242, 17.0646);
        var e = MapaSismico.Escena("C", "celda C5", (lon, lat));
        var sitio = e.Primitivas.Where(x => x.Capa == "sitio").ToList();
        var punto = MapaSismico.EnElLienzo(lon, lat);
        var circulos = sitio.OfType<Circulo>().Where(c => Math.Abs(c.Centro.X - punto.X) < 1e-9 && Math.Abs(c.Centro.Y - punto.Y) < 1e-9).ToList();
        var textos = e.Primitivas.OfType<Texto>().Select(t => t.Cadena).ToList();
        Check("[36.2] el marcador: halo blanco, anillo y punto negros, centrados en la longitud y la latitud del sitio, dentro del lienzo",
            circulos.Count == 3 && sitio.OfType<Circulo>().Count() == 6
            && circulos[0].Relleno is { R: 255, G: 255, B: 255 } && circulos[1].Borde is { R: < 40, G: < 40, B: < 60 } && circulos[2].Relleno is { R: < 40, G: < 40, B: < 60 }
            && punto.X > 0 && punto.X < e.Ancho && punto.Y > 0 && punto.Y < e.Alto,
            $"{circulos.Count} círculos, punto {punto.X:0.0},{punto.Y:0.0} en {e.Ancho}×{e.Alto}");

        // El punto cae en el estado de Oaxaca del mapa (la misma proyeccion que la pagina).
        var g = MapaSismico.LeerGeometria();
        var (mx, my) = g.Proyectar(lon, lat);
        using (var d = System.Text.Json.JsonDocument.Parse(SismoHtml.Mapa))
        {
            var estado = d.RootElement.GetProperty("estados").EnumerateArray().Select((x, i) => (Nombre: x.GetProperty("n").GetString(), I: i))
                .FirstOrDefault(x => g.Estados[x.I].Any(r => Recorte.Dentro(r, mx, my))).Nombre;
            Check("[36.2] el sitio (lon −96.7242, lat 17.0646) cae en Oaxaca en el mapa", estado == "Oaxaca", estado ?? "(ninguno)");
        }

        // Contraste: el negro del marcador contra el color de cada zona (y el halo blanco alrededor).
        var col = SismoHtml.Colores(oscuro: false);
        double Luz(Color32 c) => (0.2126 * Lin(c.R)) + (0.7152 * Lin(c.G)) + (0.0722 * Lin(c.B));
        static double Lin(byte v) => v / 255.0 <= 0.03928 ? v / 255.0 / 12.92 : Math.Pow(((v / 255.0) + 0.055) / 1.055, 2.4);
        var negro = circulos[2].Relleno;
        var contrastes = new[] { "A", "B", "C", "D" }.Select(z => (Luz(Color32.DeHex(col[z].TrimStart('#'))) + 0.05) / (Luz(negro) + 0.05)).ToList();
        Check("[36.2] el punto negro contrasta con las cuatro zonas (contraste ≥ 3:1 contra cada una)", contrastes.All(c => c >= 3),
            string.Join(" ", contrastes.Select(c => c.ToString("0.0", Inv))));
        Check("[36.2] el rótulo dice el municipio de PRODISIS («Oaxaca De Juárez, Oaxaca») y la leyenda «Sitio del proyecto» con sus coordenadas",
            textos.Contains("Oaxaca De Juárez, Oaxaca") && textos.Contains(MapaSismico.LeyendaSitio) && textos.Contains("lon −96.7242, lat 17.0646"),
            string.Join(" | ", textos.Where(t => t.Contains("Oaxaca") || t.Contains("lon"))));
        var otro = MapaSismico.Escena("C", null, (-99.5, 19.0)).Primitivas.OfType<Texto>().Select(t => t.Cadena).ToList();
        Check("[36.2] un sitio que no es municipio de PRODISIS: «Sitio: lon −99.5000, lat 19.0000»", otro.Contains("Sitio: lon −99.5000, lat 19.0000"),
            string.Join(" | ", otro.Where(t => t.Contains("lon"))));
        var sin = MapaSismico.Escena("C", "celda C5");
        Check("[36.2] sin sitio, el mapa no lleva marcador ni su renglón en la leyenda",
            !sin.Primitivas.Any(x => x.Capa == "sitio") && !sin.Primitivas.OfType<Texto>().Any(t => t.Cadena == MapaSismico.LeyendaSitio));
        Check("[36.2] el marcador y su rótulo caben en el lienzo", e.Primitivas.OfType<Texto>().Where(t => t.Capa == "sitio")
            .All(t => t.Posicion.X >= 0 && t.Posicion.X + EmfDeEscena.AnchoEnArial(t.Cadena, t.Tamano, true) <= e.Ancho && t.Posicion.Y <= e.Alto));

        // En la memoria: sin sitio guardado, sin marcador; con el sitio en los datos de CadLink de ER, en la vista previa y en el Word.
        BloqueCroquis? Mapa(MemoriaArmada m) => m.Cuerpo.OfType<BloqueCroquis>().FirstOrDefault(b => b.Nombre == MapaSismico.Titulo);
        Check("[36.2] la memoria sin sitio guardado: el mapa sin marcador", Mapa(armador.Armar(p)) is { } m0 && !m0.Escena.Primitivas.Any(x => x.Capa == "sitio"));
        PonerSitio(sismo, "-96.7242", "17.0646");
        var doc = armador.Armar(p);
        var mapa = Mapa(doc);
        Check("[36.2] con el sitio en la copia (sitio.lon y sitio.lat de ER): el mapa de 2.3.2 lo marca con su rótulo",
            mapa is not null && mapa.Escena.Primitivas.OfType<Circulo>().Count(x => x.Capa == "sitio") == 6
            && mapa.Escena.Primitivas.OfType<Texto>().Any(t => t.Cadena == "Oaxaca De Juárez, Oaxaca"),
            mapa is null ? "sin mapa" : string.Join(" | ", mapa.Escena.Primitivas.OfType<Texto>().Select(t => t.Cadena).Take(8)));
        var docx = Path.Combine(carpeta, "memoria-sitio.docx");
        GeneradorWord.Escribir(doc, docx);
        var emf = Emfs(docx).Select(x => LectorEmf.Leer(x.Datos)).FirstOrDefault(x => x.Dibujos.Any(d => d.Tipo == "texto" && d.Cadena == MapaSismico.Titulo));
        var vista = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        Check("[36.2] en el Word (EMF que LectorEmf lee) y en la vista previa, el rótulo y «Sitio del proyecto»",
            emf is { Bien: true } && emf.Dibujos.Any(d => d.Tipo == "texto" && d.Cadena == "Oaxaca De Juárez, Oaxaca") && emf.Dibujos.Any(d => d.Tipo == "texto" && d.Cadena == MapaSismico.LeyendaSitio)
            && vista.Contains(">Oaxaca De Juárez, Oaxaca<", StringComparison.Ordinal) && vista.Contains(">" + MapaSismico.LeyendaSitio + "<", StringComparison.Ordinal),
            emf is null ? "sin EMF del mapa" : string.Join("; ", emf.Problemas.Take(3)));

        // Fuera del mapa: sin marcador y un aviso (solo en la vista previa).
        PonerSitio(sismo, "-60", "17");
        var fuera = armador.Armar(p);
        Check("[36.2] un sitio fuera del mapa: sin marcador y con un aviso", Mapa(fuera) is { } mf && !mf.Escena.Primitivas.Any(x => x.Capa == "sitio")
            && fuera.Avisos.Any(a => a.Contains("queda fuera del mapa", StringComparison.Ordinal)), string.Join(" | ", fuera.Avisos.Where(a => a.Contains("mapa"))));
        PonerSitio(sismo, string.Empty, string.Empty);
    }

    private static void PonerSitio(string ruta, string lon, string lat)
    {
        var calc = LibroCalculo.Abrir(ruta);
        calc.Escribir(Er, LibroCalculo.FilaDeDatos, DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoLongitud)!.Columna, lon, out _);
        calc.Escribir(Er, LibroCalculo.FilaDeDatos, DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoLatitud)!.Columna, lat, out _);
        calc.Guardar(ruta);
    }

    // ------------------------------------------------------------------------------------ 3. hasta 3 s

    private static void HastaTresSegundos(ArmadorMemoria armador, ProyectoMemoria p, MemoriaArmada doc, string sismo, string html)
    {
        var libro = LibroConFormato.Abrir(sismo);
        var hoja = libro.Hoja(Er)!;

        // El renglon de Te = 3 s, por su valor (columna de «Te (s)»), y el siguiente.
        var (fe, ce) = hoja.Celdas.Where(kv => kv.Value.Valor is string s && s.Trim() == "Te (s)").Select(kv => kv.Key).First();
        double? Te(int f) => hoja.Celdas.TryGetValue((f, ce), out var c) && c.Valor is double d ? d : null;
        var tres = Enumerable.Range(fe + 1, 600).First(f => Te(f) is { } t && Math.Abs(t - 3) < 1e-6);
        var tablas = doc.Cuerpo.OfType<BloqueTabla>().Where(b => b.Tabla.Hoja == Er).ToList();
        var ultima = tablas.Count == 0 ? 0 : tablas.Max(t => t.Tabla.FilasExcel.Max());
        Check($"[36.3] la tabla del espectro en la memoria llega hasta Te = 3.00 s (renglón {tres}) y ni uno más",
            tablas.Count > 0 && ultima == tres && Te(tres + 1) > 3 && tablas.SelectMany(t => t.Tabla.FilasExcel).Where(f => f > fe).All(f => Te(f) is null or <= 3 + 1e-6),
            $"última {ultima}, Te {Te(ultima)}");
        Check("[36.3] la vista previa: la columna Te llega a 3.00 y no sigue (ni 3.01 ni 4.99)",
            html.Contains(">3.00<", StringComparison.Ordinal) && !html.Contains(">3.01<", StringComparison.Ordinal) && !html.Contains(">4.99<", StringComparison.Ordinal));
        Check("[36.3] la gráfica del espectro sigue (Gráfico 2, dibujada con toda su serie)", doc.Cuerpo.OfType<BloqueCroquis>().Any(b => b.Hoja == Er && b.Nombre == "Gráfico 2"));

        // Como imagen de Excel: los pedazos que se le piden a Excel tampoco pasan de 3 s.
        var pedidos = armador.PedidosDeImagen(p).Where(x => x.Hoja == Er).ToList();
        Check("[36.3] como imagen de Excel: los pedazos del espectro que se piden acaban en el renglón de 3 s",
            pedidos.Count > 0 && pedidos.Max(x => x.Pieza.Rango.Fila2) == tres, string.Join(" ", pedidos.Select(x => x.Pieza.Rango.ToString())));
        Check("[36.3] el corte está en el catálogo, por el valor de Te, en ER y EPR (también para «… (2).xlsm»)",
            CatalogoMemoria.CorteDeTabla("1. ANALISIS SISMICO DINAMICO (2).xlsm", Er) == ("Te (s)", 3.0)
            && CatalogoMemoria.CorteDeTabla("1. ANALISIS SISMICO DINAMICO.xlsm", Epr) == ("Te (s)", 3.0)
            && CatalogoMemoria.CorteDeTabla("1. ANALISIS SISMICO DINAMICO.xlsm", "CORTANTE BASAL X") is null);

        // Por el valor y no por el renglon: con un paso de 0.02 s la tabla acaba en otro renglon.
        var piezas = TablaDeHoja.Piezas(libro, hoja, null, c => Enumerable.Range(c.Fila1, c.Filas).Where(f => f > fe && Te(f) is not null)
                .ToDictionary(f => (f, ce), f => (object?)(Te(f)! * 2)), EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt, false, null, null, ("Te (s)", 3.0));
        var fin = piezas.Max(x => x.Rango.Fila2);
        Check("[36.3] con otro paso (Te × 2) el corte cae donde Te = 3 s (el renglón de Te = 1.5 s de la hoja)",
            Te(fin) is { } t15 && Math.Abs(t15 - 1.5) < 1e-6, $"acaba en {fin} (Te {Te(fin)})");
    }

    // ------------------------------------------------------------------------------------ 4. la portada del capitulo

    private static void LaPortada(MemoriaArmada doc, string w, string salida)
    {
        var cap2 = doc.Cuerpo.OfType<BloqueTitulo>().First(t => t.Nivel == 1 && t.Numero == "2");
        var a = GeneradorWord.PortadaDeCapitulo(cap2);
        var alto = ArmadorMemoria.AltoUtilPt;
        Check($"[36.4] capítulo 2 ({cap2.Contenido.Count} renglones, 2.1 a 2.3.7): cabe en una hoja con sus 8 renglones en blanco y su letra de 18 y 16 pt ({a.AltoPt:0} de {a.DisponiblePt:0} pt)",
            cap2.Contenido.Count >= 13 && a.Cabe && a.Blancos == DisenoMemoria.BlancosCapitulo && a.MediosPuntosSeccion == 36 && a.MediosPuntosSubseccion == 32 && a.DisponiblePt <= alto,
            $"{a.Blancos} blancos, {a.MediosPuntosSeccion}/{a.MediosPuntosSubseccion}, {a.AltoPt:0.0}/{a.DisponiblePt:0.0}");

        // Lo de antes: cada parrafo con los 8 pt de despues del formato (docDefaults) no cabia.
        var parrafos = 1 + a.Blancos + 1 + 1 + cap2.Contenido.Count + a.Renglones.Sum() - cap2.Contenido.Count;
        Check($"[36.4] con los 8 pt de después de cada párrafo (como antes) no cabía ({a.AltoPt + (8 * parrafos):0} pt > {alto:0} pt)", a.AltoPt + (8 * parrafos) > alto);

        var portada = Portadas(w).ElementAtOrDefault(1) ?? string.Empty;
        RevisarPortada(portada, cap2, a, "capítulo 2");

        // Un capitulo de 25 secciones con nombres largos: se acomoda (menos blancos, letra mas chica) y sigue en una hoja.
        var contenido = new List<(int, string, string?)>();

        for (var i = 1; i <= 5; i++)
        {
            contenido.Add((2, $"7.{i} SECCIÓN DE PRUEBA NÚMERO {i} CON UN NOMBRE LARGO", null));

            for (var j = 1; j <= 4; j++)
            {
                contenido.Add((3, $"7.{i}.{j} SUBSECCIÓN DE PRUEBA CON UN NOMBRE BASTANTE LARGO PARA QUE SE PARTA", null));
            }
        }

        var largo = new BloqueTitulo(1, "7", "CAPÍTULO CON MUCHAS SECCIONES", "cap-largo") { Contenido = contenido };
        var al = GeneradorWord.PortadaDeCapitulo(largo);
        var antes = DisenoMemoria.MedirPortada(largo.Completo, contenido.Select(c => (c.Item1, c.Item2)).ToList(), GeneradorWord.AnchoUtilPt(), al.DisponiblePt,
            DisenoMemoria.BlancosCapitulo, 36, 32);
        Check($"[36.4] un capítulo de 25 secciones: con la letra de siempre no cabe ({antes.AltoPt:0} pt); se acomoda y cabe ({al.AltoPt:0} de {al.DisponiblePt:0} pt)",
            !antes.Cabe && al.Cabe && (al.Blancos < DisenoMemoria.BlancosCapitulo || al.MediosPuntosSeccion < 36) && al.AltoPt <= alto - DisenoMemoria.HolguraPortadaPt,
            $"{al.Blancos} blancos, {al.MediosPuntosSeccion}/{al.MediosPuntosSubseccion}");

        // Una estimacion independiente (cada renglon a lo ancho que hay, con 8 % mas de ancho por letra): tambien cabe.
        var textoPt = GeneradorWord.AnchoUtilPt() - DisenoMemoria.TextoJuntoALaBarraPt - 85;
        var estimado = (14 * (2 + al.Blancos + 1)) + 12 + 26 + contenido.Sum(c =>
        {
            var pt = al.MediosPuntos(c.Item1) / 2.0;
            var ancho = EmfDeEscena.AnchoEnArial(c.Item2 + ".", pt, true) * 1.08;
            return Math.Ceiling(ancho / textoPt) * pt * 1.15;
        });
        Check($"[36.4] estimado a mano (renglones por su ancho × 1.15 de su letra): {estimado:0} pt ≤ {alto:0} pt", estimado <= alto);

        var mem = new MemoriaArmada { SoloCuerpo = true };
        mem.Cuerpo.Add(largo);
        mem.Cuerpo.Add(new BloqueParrafo("Lo que sigue.", TipoParrafo.Normal));
        var docx = Path.Combine(salida, "capitulo-largo.docx");
        GeneradorWord.Escribir(mem, docx);
        var wl = Documento(docx);
        RevisarPortada(Portadas(wl).FirstOrDefault() ?? string.Empty, largo, al, "capítulo de 25 secciones");
        var tamanos = Regex.Matches(Portadas(wl).FirstOrDefault() ?? string.Empty, "<w:color w:val=\"002060\"/><w:sz w:val=\"(\\d+)\"/>").Select(m => int.Parse(m.Groups[1].Value, Inv)).Distinct().ToList();
        Check("[36.4] en su Word la lista va con la letra acomodada", tamanos.Count > 0 && tamanos.All(x => x == al.MediosPuntosSeccion || x == al.MediosPuntosSubseccion) && tamanos.Max() < 36,
            string.Join(",", tamanos));
        var vista = GeneradorHtml.Escribir(mem, GeneradorWord.AnchoUtilPt());
        Check("[36.4] la vista previa acomoda igual (la misma letra y menos blancos arriba del título)",
            vista.Contains("font-size:" + (al.MediosPuntosSubseccion / 2.0).ToString("0.##", Inv) + "pt", StringComparison.Ordinal)
            && (al.Blancos == DisenoMemoria.BlancosCapitulo || vista.Contains("class=\"cap\" style=\"margin-top:", StringComparison.Ordinal)));
    }

    /// <summary>Las portadas de capitulo del Word: del parrafo de la barra azul al del salto de pagina que la cierra.</summary>
    private static List<string> Portadas(string w)
    {
        var res = new List<string>();

        foreach (Match m in Regex.Matches(w, "<a:srgbClr val=\"" + DisenoMemoria.LateralRelleno + "\"/>"))
        {
            var ini = w.LastIndexOf("<w:p>", m.Index, StringComparison.Ordinal);
            // Acaba en el parrafo del salto de pagina o, si sigue una hoja de titulo, en el del cambio de apartado (CerrarApartado quita el salto).
            var salto = w.IndexOf("<w:br w:type=\"page\"/>", m.Index, StringComparison.Ordinal);
            var apartado = w.IndexOf("<w:sectPr", m.Index, StringComparison.Ordinal);
            var fin = new[] { salto, apartado }.Where(x => x > 0).DefaultIfEmpty(-1).Min();
            fin = fin < 0 ? -1 : w.LastIndexOf("<w:p>", fin, StringComparison.Ordinal);

            if (ini >= 0 && fin > ini)
            {
                res.Add(w[ini..fin]);
            }
        }

        return res;
    }

    private static void RevisarPortada(string portada, BloqueTitulo t, DisenoMemoria.PortadaAcomodada a, string cual)
    {
        var parrafos = Regex.Matches(portada, "<w:p>").Count;
        var pegados = Regex.Matches(portada, "<w:p><w:pPr>(<w:pStyle w:val=\"[^\"]+\"/>)?<w:keepNext/><w:keepLines/>").Count;
        Check($"[36.4] Word, {cual}: todos sus párrafos pegados al siguiente (keepNext, keepLines), sin saltos adentro, con sus {t.Contenido.Count} renglones",
            portada.Length > 0 && parrafos == 1 + a.Blancos + 1 + 1 + t.Contenido.Count && pegados == parrafos
            && !portada.Contains("<w:br", StringComparison.Ordinal) && Regex.Matches(portada, "<w:pageBreakBefore/>").Count <= 1
            && t.Contenido.All(c => portada.Contains(">" + WebUtility.HtmlEncode(c.Texto).Replace("&#243;", "ó") + ".<", StringComparison.Ordinal) || portada.Contains(c.Texto + ".", StringComparison.Ordinal)),
            $"{parrafos} párrafos, {pegados} pegados");
        Check($"[36.4] Word, {cual}: sin espacio después de cada renglón (el del formato es de 8 pt) y a interlineado sencillo",
            Regex.Matches(portada, "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/>").Count == parrafos - 1);
        var barra = Regex.Match(portada, "<wp:extent cx=\"" + DisenoMemoria.LateralAncho + "\" cy=\"(\\d+)\"/>");
        Check($"[36.4] Word, {cual}: la barra azul mide lo de la memoria modelo y cabe en la hoja",
            barra.Success && long.Parse(barra.Groups[1].Value, Inv) == DisenoMemoria.LateralAlto
            && DisenoMemoria.Pt(DisenoMemoria.LateralY + DisenoMemoria.LateralAlto) < ArmadorMemoria.AltoUtilPt);
    }

    // ------------------------------------------------------------------------------------ 5. sin hojas en blanco

    private static void SinHojasEnBlanco(ArmadorMemoria armador, ProyectoMemoria p, string sismo, string carpeta)
    {
        // Las imagenes de Excel de cada pedazo, con su proporcion (un PNG blanco del ancho y el alto del pedazo).
        var imagenes = new Dictionary<string, string>();
        var libros = new Dictionary<string, LibroConFormato>(StringComparer.OrdinalIgnoreCase);
        var dir = Path.Combine(carpeta, "imagenes");
        Directory.CreateDirectory(dir);

        foreach (var pd in armador.PedidosDeImagen(p).Where(x => x.Grafico is null))
        {
            if (!libros.TryGetValue(pd.Ruta, out var libro))
            {
                libros[pd.Ruta] = libro = LibroConFormato.Abrir(pd.Ruta);
            }

            var h = libro.Hoja(pd.Hoja)!;
            var r = pd.Pieza.Rango;
            var ancho = Enumerable.Range(r.Columna1, r.Columnas).Where(c => !h.ColumnasOcultas.Contains(c) && !pd.Pieza.ColumnasFuera.Contains(c))
                .Sum(c => TablaDeHoja.AnchoEnPuntos(h.AnchoColumna(c)));
            var alto = Enumerable.Range(r.Fila1, r.Filas).Where(f => !h.FilasOcultas.Contains(f) && !pd.Pieza.FilasFuera.Contains(f)).Sum(h.AltoFila);
            var png = Path.Combine(dir, $"p{imagenes.Count}.png");
            File.WriteAllBytes(png, Png(200, Math.Max(1, (int)Math.Round(200 * alto / Math.Max(1, ancho)))));
            imagenes[pd.Clave] = png;
        }

        var doc = armador.Armar(p, imagenes: imagenes);
        var cortante = doc.Cuerpo.OfType<BloqueImagenCalculo>().Where(b => b.Hoja.StartsWith("CORTANTE BASAL", StringComparison.Ordinal)).ToList();
        Check("[36.5] 2.3.4 como imagen de Excel: CORTANTE BASAL X y Y, dos pedazos cada una", cortante.Count == 4, string.Join(" | ", cortante.Select(c => c.Hoja + " " + c.Rango)));
        var docx = Path.Combine(carpeta, "memoria-imagenes.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        var util = ArmadorMemoria.AltoUtilPt;

        // Ninguna imagen llena la hoja hasta el ultimo punto: cabe con su espacio y un parrafo minimo debajo.
        var altos = Regex.Matches(w, "<wp:inline [^>]*><wp:extent cx=\"\\d+\" cy=\"(\\d+)\"/>").Select(m => long.Parse(m.Groups[1].Value, Inv) / 12700.0).ToList();
        Check($"[36.5] cada imagen en línea, con sus 6 pt de espacio y un renglón mínimo debajo, cabe en la hoja ({altos.Max():0.0} pt, la mayor; caben {util:0} pt)",
            altos.Count > 0 && altos.All(x => x + 6 + 1 <= util - 6), $"{altos.Count} imágenes");

        // Nada de un parrafo con un salto de pagina suelto despues de una imagen o una tabla (el que dejaba la hoja en blanco).
        var trasImagen = Regex.Matches(w, "</w:drawing></w:r></w:p><w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>").Count;
        var trasTabla = Regex.Matches(w, "</w:tbl><w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>").Count;
        Check("[36.5] ni un salto de página suelto después de una imagen o de una tabla", trasImagen == 0 && trasTabla == 0, $"{trasImagen} tras imagen, {trasTabla} tras tabla");

        // Dos saltos seguidos (un salto y luego un parrafo que empieza hoja, o un cambio de apartado) tampoco.
        var dobles = Regex.Matches(w, "<w:br w:type=\"page\"/></w:r></w:p><w:p><w:pPr>(<w:keepNext/><w:keepLines/>)?<w:pageBreakBefore/>").Count
                     + Regex.Matches(w, "<w:br w:type=\"page\"/></w:r></w:p><w:p><w:pPr>[^<]*(<w:spacing[^>]*/>)?(<w:rPr>.*?</w:rPr>)?<w:sectPr").Count;
        Check("[36.5] nunca dos saltos de página seguidos", dobles == 0, dobles.ToString(Inv));

        // En 2.3.4: los pedazos que empiezan hoja lo dicen en su propio parrafo (pageBreakBefore), y entre ellos no hay saltos sueltos.
        var i0 = w.IndexOf("descr=\"CORTANTE BASAL X\"", StringComparison.Ordinal);
        var nombres = Regex.Matches(w, "<w:p><w:pPr>(<w:pageBreakBefore/>)?<w:spacing w:before=\"60\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing><wp:inline [^>]*><wp:extent [^>]*/><wp:effectExtent [^>]*/><wp:docPr id=\"\\d+\" name=\"(CORTANTE BASAL [XY])\"/>")
            .Select(m => (Salto: m.Groups[1].Success, Hoja: m.Groups[2].Value, m.Index)).ToList();
        var tramo = nombres.Count == 4 ? w[nombres[0].Index..(nombres[3].Index + 10)] : string.Empty;
        Check("[36.5] 2.3.4: el primer pedazo pegado a su título y los otros tres empiezan hoja en su propio párrafo; sin saltos sueltos entre ellos",
            nombres.Count == 4 && !nombres[0].Salto && nombres.Skip(1).All(x => x.Salto) && !tramo.Contains("<w:br w:type=\"page\"/>", StringComparison.Ordinal),
            string.Join(" | ", nombres.Select(x => $"{x.Hoja} {x.Salto}")) + $" (i0 {i0})");

        // El cambio de apartado antes de la hoja de titulo que sigue (2.3.5) es un parrafo minimo, que no se va solo a otra hoja.
        var cambios = Regex.Matches(w, "<w:p><w:pPr>(<w:spacing[^>]*/>)?(<w:rPr>.*?</w:rPr>)?<w:sectPr").Select(m => m.Groups[1].Value).ToList();
        Check("[36.5] cada cambio de apartado del cuerpo es un párrafo de 1 pt (no uno de 12 pt que caiga solo en otra hoja)",
            cambios.Count > 3 && cambios.Skip(2).All(x => x.Contains("w:line=\"20\" w:lineRule=\"exact\"", StringComparison.Ordinal)),
            string.Join(" | ", cambios.Select(x => x.Length == 0 ? "(sin spacing)" : x)));

        // Como tablas de Word: el salto antes de una tabla tambien va como «empezar en hoja nueva».
        var wt = Documento(Path.Combine(carpeta, "memoria.docx"));
        Check("[36.5] como tablas: antes de cada pedazo que empieza hoja, un párrafo mínimo con pageBreakBefore; ningún salto suelto entre tablas",
            Regex.Matches(wt, "<w:p><w:pPr><w:pageBreakBefore/>" + Regex.Escape(GeneradorWord.ParrafoMinimo) + "</w:pPr></w:p><w:tbl>").Count >= 6
            && !wt.Contains("</w:tbl><w:p><w:r><w:br w:type=\"page\"/></w:r></w:p><w:tbl>", StringComparison.Ordinal));
        Check("[36.5] la vista previa no cambia: los mismos pedazos, y los que empiezan hoja la empiezan",
            doc.Cuerpo.OfType<BloqueImagenCalculo>().Count(b => b.SaltoAntes) >= 6);
    }

    /// <summary>Un PNG blanco de ese tamaño (escala de grises, 8 bits).</summary>
    private static byte[] Png(int ancho, int alto)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

        void Trozo(string tipo, byte[] datos)
        {
            var t = Encoding.ASCII.GetBytes(tipo);
            ms.Write(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(datos.Length)));
            ms.Write(t);
            ms.Write(datos);
            var crc = Crc(t.Concat(datos).ToArray());
            ms.Write(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(crc)));
        }

        var ihdr = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), ancho);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), alto);
        ihdr[8] = 8;
        Trozo("IHDR", ihdr);
        using var crudo = new MemoryStream();

        using (var z = new ZLibStream(crudo, CompressionLevel.Fastest, leaveOpen: true))
        {
            var renglon = new byte[ancho + 1];
            Array.Fill(renglon, (byte)255);
            renglon[0] = 0;

            for (var y = 0; y < alto; y++)
            {
                z.Write(renglon);
            }
        }

        Trozo("IDAT", crudo.ToArray());
        Trozo("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static uint Crc(byte[] datos)
    {
        var c = 0xFFFFFFFFu;

        foreach (var b in datos)
        {
            c ^= b;

            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
        }

        return c ^ 0xFFFFFFFFu;
    }

    // ------------------------------------------------------------------------------------ 6. la formula de Mo

    private static void LaFormulaDeMo(ArmadorMemoria armador, ProyectoMemoria p, string carpeta)
    {
        var entrada = p.Secciones.Where(s => s.Fuente is not null).SelectMany(s => s.Fuente!.Hojas.Select(h => (s, h))).First(x => x.h.Nombre == Torsion);
        var (seccion, hoja) = entrada;
        var formula = "CuadroTexto 3";

        List<Bloque> De235(MemoriaArmada m)
        {
            var i = m.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.5" });
            var j = m.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
            return m.Cuerpo.GetRange(i + 1, j - i - 1);
        }

        Dictionary<string, string> Imagenes()
        {
            var res = new Dictionary<string, string>();
            var png = Path.Combine(carpeta, "mo.png");
            File.WriteAllBytes(png, Png(200, 240));

            foreach (var pd in armador.PedidosDeImagen(p))
            {
                res[pd.Clave] = png;
            }

            return res;
        }

        var viejo = hoja.Rango;

        try
        {
            // El area de impresion acaba un renglon antes que el cuadro de texto de la formula (A87:H89): Excel la copia en la imagen.
            hoja.Rango = "A1:L88";
            var conImagen = De235(armador.Armar(p, imagenes: Imagenes()));
            Check("[36.6] 2.3.5 como imagen de Excel, con la hoja hasta el renglón 88: la fórmula de Mo (A87:H89) no sale otra vez como croquis",
                conImagen.OfType<BloqueImagenCalculo>().Count() == 2 && !conImagen.OfType<BloqueCroquis>().Any(b => b.Nombre == formula),
                string.Join(" | ", conImagen.Select(b => b.GetType().Name + (b is BloqueCroquis c ? " " + c.Nombre : b is BloqueImagenCalculo ic ? " " + ic.Rango : string.Empty))));
            var docx = Path.Combine(carpeta, "memoria-mo.docx");
            var m = armador.Armar(p, imagenes: Imagenes());
            GeneradorWord.Escribir(m, docx);
            Check("[36.6] en su Word tampoco va el croquis de la fórmula", !Documento(docx).Contains("descr=\"" + Torsion + ": " + formula + "\"", StringComparison.Ordinal)
                && !Documento(docx).Contains(formula, StringComparison.Ordinal));
        }
        finally
        {
            hoja.Rango = viejo;
        }

        var toda = De235(armador.Armar(p, imagenes: Imagenes()));
        Check("[36.6] con toda la hoja (A1:L89) como imagen: tampoco", toda.OfType<BloqueImagenCalculo>().Count() == 2 && !toda.OfType<BloqueCroquis>().Any());
        var tabla = De235(armador.Armar(p));
        // Ronda 25 («también te dije que eliminaras esa fórmula que pones tú»): como tabla de Word tampoco la redibuja CadLink.
        Check("[36.6] como tabla de Word (Excel no copió nada), la fórmula tampoco sale como croquis (ronda 25)",
            tabla.OfType<BloqueTabla>().Count() == 2 && !tabla.OfType<BloqueCroquis>().Any(b => b.Nombre == formula));

        // La regla, sola: la mitad de sus renglones o mas en el pedazo y sus columnas dentro.
        PiezaDeHoja Pz(string r) => new(Rango(r), Rango(r), new SortedSet<int>(), new SortedSet<int>());
        Check("[36.6] ¿lo copió Excel?: A87:H89 en A47:L88 sí; en A1:L46 no; uno a un lado (M87:P89) no; uno que apenas entra (A88:H93 en A47:L88) no",
            ArmadorMemoria.LoCopioExcel(Rango("A87:H89"), Pz("A47:L88")) && !ArmadorMemoria.LoCopioExcel(Rango("A87:H89"), Pz("A1:L46"))
            && !ArmadorMemoria.LoCopioExcel(Rango("M87:P89"), Pz("A47:L88")) && !ArmadorMemoria.LoCopioExcel(Rango("A88:H93"), Pz("A47:L88")));
        _ = seccion;
    }

    private static RangoCeldas Rango(string r) => RangoCeldas.TryParse(r, out var x) ? x : throw new ArgumentException(r);

    // ------------------------------------------------------------------------------------ el docx

    private static string Documento(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        using var r = new StreamReader(z.GetEntry("word/document.xml")!.Open());
        return r.ReadToEnd();
    }

    private static List<(string Nombre, byte[] Datos)> Emfs(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        var res = new List<(string, byte[])>();

        foreach (var e in z.Entries.Where(x => x.FullName.EndsWith(".emf", StringComparison.OrdinalIgnoreCase)))
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            res.Add((e.FullName, ms.ToArray()));
        }

        return res;
    }
}
