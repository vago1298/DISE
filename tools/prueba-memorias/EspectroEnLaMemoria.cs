using System.IO.Compression;
using System.Net;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [26] LA GRAFICA DEL ESPECTRO Y EL MAPA SISMICO EN 2.3.2, Y «USAR ESTOS DATOS EN LA MEMORIA»
//
//  1. 2.3.2 con ER (la plantilla) y con EPR (CORTANTE BASAL X!M8 = EPR): la tabla hasta 3 s (ronda 23; antes 5 s) y, justo
//     debajo, la grafica del espectro que toca dibujada por CadLink sin Excel (sus cuatro series con sus
//     colores, sus titulos y ejes, los valores de la hoja), y despues el mapa de las zonas como croquis sin
//     numero, con la zona de la hoja resaltada, la leyenda y la nota. En la vista previa como SVG y en el
//     Word como EMF (LectorEmf los lee). Con Excel abierto, la grafica dice lo de Excel en pantalla; ya no se
//     le pide a Excel su imagen. Sin la casilla de los dibujos, la grafica sigue y el mapa no.
//  2. El mapa: las zonas recortadas al pais (para el EMF, que no recorta), contra la prueba de punto en
//     poligono del recurso; el recorte de poligonos (Greiner–Hormann) y de lineas.
//  3. La casilla «Usar estos datos en la memoria» (FuenteExcel.UsarDatosDeEjemplo): una seccion de ejemplo
//     sale con ella; sin ella, no; se guarda y se abre; una memoria de antes la trae apagada.
// ============================================================================

internal static class PruebaEspectroEnLaMemoria
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private const string Er = "ESPECTRO (ER) MOC 2015";

    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        ElEspectro(carpetaHojas, Path.Combine(salida, "espectro"));
        ElMapa();
        LaCasilla(carpetaHojas, Path.Combine(salida, "casilla"));
    }

    // ------------------------------------------------------------------------------------ 1. 2.3.2

    private static (ProyectoMemoria P, SeccionMemoria S, string Ruta) Memoria(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "SISMO" });
        var entrada = CatalogoMemoria.Buscar("regularidad")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        var s = EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            entrada.Titulo, entrada.Capitulo);
        var espectro = p.Secciones.First(x => x.Plantilla == "espectro");
        return (p, espectro, ArchivoMemoria.Absoluta(carpeta, rel));
    }

    /// <summary>
    /// Lo que va en 2.3.2, del titulo al siguiente titulo, sin la nota de la a0r de PRODISIS que va al final desde la ronda 11
    /// (RespuestaEnRocaDeHoja; la revisa la seccion [28]).
    /// </summary>
    private static List<Bloque> De232(MemoriaArmada doc)
    {
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.2" });
        var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1)
            .Where(b => b is not BloqueParrafo { Texto: var t } || !t.Contains("con PRODISIS (INEEL/CFE)", StringComparison.Ordinal)).ToList();
    }

    private static void ElEspectro(string carpetaHojas, string carpeta)
    {
        var (p, sec, ruta) = Memoria(carpetaHojas, carpeta);
        var armador = new ArmadorMemoria(carpeta);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var doc = armador.Armar(p);
        var primera = reloj.ElapsedMilliseconds;
        var b = De232(doc);
        Check("2.3.2 con ER (M8 = ER): la tabla de ER hasta 3 s (renglón 319, ronda 23) y justo debajo la gráfica «Gráfico 2» y el mapa, sin Excel y sin el aviso de antes",
            b.Count >= 3 && b[^3] is BloqueTabla { Tabla: { Hoja: Er } t } && t.FilasExcel.Last() == 319
            && b[^2] is BloqueCroquis { Nombre: "Gráfico 2", Hoja: Er } && b[^1] is BloqueCroquis { Nombre: MapaSismico.Titulo, Hoja: Er }
            && b.OfType<BloqueTabla>().All(x => x.Tabla.Hoja == Er)
            && !doc.Avisos.Any(a => a.Contains("cuando CadLink tenga Excel", StringComparison.Ordinal)),
            string.Join(" | ", b.Select(x => x.GetType().Name + (x is BloqueCroquis c ? " " + c.Nombre : string.Empty))));
        // Las unicas figuras numeradas del libro son las de como se mueve el edificio, en 2.3.6 y 2.3.7 (seccion [33]).
        Check("ninguno de los dos es figura numerada (no van en el índice de figuras)",
            doc.Figuras.All(f => f is BloqueDibujo { Hoja: "DESPLAZAMIENTOS HORIZONTALES" }) && !b.OfType<BloqueFigura>().Any());

        // Ronda 28: «haz que todo eso entre en una sola hoja, haz más pequeño las dos cosas para que entre el texto debajo del mapa de México».
        var iM = doc.Cuerpo.FindIndex(x => x is BloqueCroquis { Nombre: MapaSismico.Titulo, Hoja: Er });
        var (cg, cm) = (iM > 0 ? doc.Cuerpo[iM - 1] as BloqueCroquis : null, iM >= 0 ? doc.Cuerpo[iM] as BloqueCroquis : null);
        var notaMapa = iM >= 0 && iM + 1 < doc.Cuerpo.Count ? doc.Cuerpo[iM + 1] as BloqueParrafo : null;
        double AltoCroquis(BloqueCroquis c) => c.Escena.Alto * CroquisEnLaMemoria.PtPorPx(c, DosPorHoja.AnchoUtilPt);
        var juntos = cg is null || cm is null ? double.NaN
            : AltoCroquis(cg) + AltoCroquis(cm) + 20 + (notaMapa is null ? 0 : ArmadorMemoria.AltoDelTexto(notaMapa.Texto));
        Check("ronda 28: la gráfica del espectro, el mapa y el texto de debajo del mapa caben en una hoja (la gráfica y el mapa más chicos) y se quedan juntos",
            cg is { Nombre: "Gráfico 2", JuntoAlSiguiente: true } && cm is not null && (notaMapa is null || cm.JuntoAlSiguiente)
            && juntos <= ArmadorMemoria.AltoUtilPt - ArmadorMemoria.HolguraDelEspectroPt + 0.5,
            $"{juntos:0.0} pt de {ArmadorMemoria.AltoUtilPt - ArmadorMemoria.HolguraDelEspectroPt:0} · nota: {notaMapa?.Texto ?? "ninguna"}");

        // Los valores con que se arma la memoria: los del libro (o los que calcula CadLink, si el libro pide recalcular al abrir).
        var libro = armador.Libro(ruta, out _)!;
        var hoja = libro.Hoja(Er)!;
        object? V(string h, int f, int c) => libro.Hoja(h)!.Celdas.TryGetValue((f, c), out var cel) ? cel.Valor : null;
        var grafica = ((BloqueCroquis)b[^2]).Escena;
        LaGrafica(grafica, hoja, V, "ER");

        // La vista previa y el Word.
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "vista-er.html"), html, Encoding.UTF8);
        var iTabla = html.LastIndexOf("A18:T319", StringComparison.Ordinal);
        var iGrafica = html.IndexOf("aria-label=\"Gráfico 2\"", StringComparison.Ordinal);
        var iMapa = html.IndexOf("aria-label=\"" + MapaSismico.Titulo + "\"", StringComparison.Ordinal);
        Check("en la vista previa: la gráfica y el mapa como SVG, en ese orden, sin «Fig.»",
            iGrafica > 0 && iMapa > iGrafica && html.IndexOf("Fig. 2.", Math.Max(0, iGrafica), StringComparison.Ordinal) is var iFig && (iFig < 0 || iFig > iMapa)
            && html.Contains("ESPECTRO DE DISEÑO SÍSMICO</text>", StringComparison.Ordinal), $"{iTabla} {iGrafica} {iMapa}");
        var docx = Path.Combine(carpeta, "memoria-er.docx");
        GeneradorWord.Escribir(doc, docx);
        var emfs = Emfs(docx);
        var w = Documento(docx);
        var dGrafica = w.IndexOf("descr=\"" + Er + ": Gráfico 2\"", StringComparison.Ordinal);
        var dMapa = w.IndexOf("descr=\"" + Er + ": " + MapaSismico.Titulo + "\"", StringComparison.Ordinal);
        Check("en el Word: la gráfica y el mapa como EMF en línea (croquis, sin pie ni SEQ Fig), después de la tabla",
            dGrafica > 0 && dMapa > dGrafica && w.IndexOf("SEQ Fig", dGrafica, StringComparison.Ordinal) is var dFig && (dFig < 0 || dFig > dMapa), $"{dGrafica} {dMapa}");
        var lectores = emfs.Select(e => (e.Nombre, Emf: LectorEmf.Leer(e.Datos))).ToList();
        var emfGrafica = lectores.FirstOrDefault(x => x.Emf.Dibujos.Any(d => d.Tipo == "texto" && d.Cadena == "ESPECTRO DE DISEÑO SÍSMICO")).Emf;
        var emfMapa = lectores.FirstOrDefault(x => x.Emf.Dibujos.Any(d => d.Tipo == "texto" && d.Cadena == MapaSismico.Titulo)).Emf;
        Check("LectorEmf lee los dos EMF completos y sin problemas",
            emfGrafica is { Bien: true } && emfMapa is { Bien: true }, string.Join("; ", lectores.SelectMany(x => x.Emf.Problemas).Take(4)));

        if (emfGrafica is not null)
        {
            uint Ref(string hex) => (uint)(Convert.ToInt32(hex[..2], 16) | (Convert.ToInt32(hex.Substring(2, 2), 16) << 8) | (Convert.ToInt32(hex.Substring(4, 2), 16) << 16));
            var colores = new[] { "47D45A", "104862", "A6CAEC", "0F9ED5" };
            var lineas = emfGrafica.Dibujos.Where(d => d.Tipo == "polilinea" && d.Puntos.Count > 100).ToList();
            var textos = emfGrafica.Dibujos.Where(d => d.Tipo == "texto").Select(d => d.Cadena).ToList();
            var tituloX = "PERÍODO TE (S)";
            var completo = colores.All(c => lineas.Any(l => l.Pluma == Ref(c))) && textos.Contains("ESPECTRO REGIONAL") && textos.Contains("ESPECTRO DE SERVICIO")
                && textos.Contains("ESPECTRO DE DISEÑO X") && textos.Contains("ESPECTRO DE DISEÑO Y") && textos.Contains(tituloX)
                && textos.Contains("ORDENADA ESPECTRAL A/G") && textos.Contains("6") && textos.Contains("0.60")
                && emfGrafica.Dibujos.Any(d => d.Tipo == "punteada") && emfGrafica.Dibujos.Where(d => d.Tipo == "texto").All(d => d.Letra == "Arial");
            Check("el EMF de la gráfica: las cuatro curvas (más de 100 puntos) con los colores de la serie, la leyenda, los títulos de los ejes, los números y la rejilla punteada",
                completo, lineas.Count + " curvas; " + string.Join(" | ", textos.Take(12)));
            var marco = emfGrafica.Marco;
            // Ronda 28: a lo más el ancho útil; más chica si hace falta para que la gráfica, el mapa y su texto quepan en una hoja.
            var anchoGrafica = cg is null ? GeneradorWord.AnchoUtilPt() : cg.Escena.Ancho * CroquisEnLaMemoria.PtPorPx(cg, GeneradorWord.AnchoUtilPt());
            Check("el EMF de la gráfica mide lo que va en la hoja (el ancho útil, 504 pt = 177.9 mm, o menos para que quepa con el mapa y su texto)",
                Math.Abs(((marco.R - marco.L) / 100.0) - (anchoGrafica / 72 * 25.4)) < 0.6 && anchoGrafica <= GeneradorWord.AnchoUtilPt() + 0.01, $"{marco} · {anchoGrafica:0.0} pt");
        }

        if (emfMapa is not null)
        {
            var c = SismoHtml.Colores(false);
            uint Hex(string h) => (uint)(Convert.ToInt32(h.Substring(1, 2), 16) | (Convert.ToInt32(h.Substring(3, 2), 16) << 8) | (Convert.ToInt32(h.Substring(5, 2), 16) << 16));
            var rellenos = emfMapa.Dibujos.Where(d => d.Tipo == "poligono").Select(d => d.Relleno).ToList();
            var textos = emfMapa.Dibujos.Where(d => d.Tipo == "texto").Select(d => d.Cadena ?? string.Empty).ToList();
            Check("el EMF del mapa: la zona de la hoja (C) con su color, las demás tenues (sin su color pleno), los estados y la leyenda con «C · Alta (la de la hoja)»",
                rellenos.Contains(Hex(c["C"])) && rellenos.Contains(Hex(c["Dt"])) && rellenos.Contains(Hex(c["Bt"])) && rellenos.Contains(Hex(c["At"]))
                && !rellenos.Contains(Hex(c["D"])) && rellenos.Count(x => x == Hex(c["C"])) > 10
                && textos.Contains("C · Alta (la de la hoja)") && textos.Contains("D · Muy alta") && textos.Contains("a0r ≥ 200 cm/s²")
                && emfMapa.Dibujos.Count(d => d.Tipo == "polilinea") >= 50, string.Join(" | ", textos.Take(10)));
            var nota = string.Join(" ", textos.SkipWhile(t => !t.StartsWith("Zonas aproximadas", StringComparison.Ordinal)));
            Check("la nota del mapa: «Zonas aproximadas, de referencia; la zona que vale es la de la hoja: zona C (celda C5)» y la fuente",
                nota.StartsWith(MapaSismico.Nota + ": zona C (celda C5).", StringComparison.Ordinal) && nota.Contains("Natural Earth", StringComparison.Ordinal), nota);
        }

        // Rehacer sin cambios no vuelve a dibujar (la escena es la misma).
        reloj.Restart();
        var otra = De232(armador.Armar(p));
        Check($"rehacer la memoria sin cambios da la misma gráfica sin dibujarla otra vez ({primera} ms la primera vez, {reloj.ElapsedMilliseconds} ms después)",
            otra.Count == b.Count && ReferenceEquals(((BloqueCroquis)otra[^2]).Escena, grafica));

        // Con Excel abierto: la grafica dice lo que Excel tiene en pantalla (Pedidos trae sus series hasta 10 s).
        var pedidos = armador.Pedidos(p).Where(x => x.Hoja == Er).Select(x => x.Rango.ToString()).ToList();
        Check("Pedidos lleva las celdas de las series de la gráfica (B19:B1019, P19:P1019 … S19:S1019), además de la tabla",
            new[] { "B19:B1019", "P19:P1019", "Q19:Q1019", "R19:R1019", "S19:S1019" }.All(pedidos.Contains), string.Join(", ", pedidos));
        Check("y ya no se le pide a Excel la imagen de la gráfica", !armador.PedidosDeImagen(p).Any(x => x.Grafico is not null));
        var vivos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(ruta, Er, new RangoCeldas(19, 16, 1019, 16))] =
                Enumerable.Range(19, 1001).ToDictionary(f => (f, 16), f => (object?)(V(Er, f, 16) is double d ? d * 2 : null)),
        };
        var conExcel = De232(armador.Armar(p, vivos));
        static double Tope(Escena2D e) => e.Primitivas.OfType<Texto>().Where(t => t.Capa == "numeros" && t.Vertical == AlineacionVertical.Centro)
            .Max(t => double.Parse(t.Cadena, System.Globalization.CultureInfo.InvariantCulture));
        var topeAntes = Tope(grafica);
        var topeExcel = conExcel.OfType<BloqueCroquis>().FirstOrDefault(x => x.Nombre == "Gráfico 2")?.Escena is { } ge ? Tope(ge) : double.NaN;
        Check("con Excel abierto y Sa al doble en pantalla, la gráfica dice lo de Excel (el eje Y llega al doble), no lo guardado",
            Math.Abs(topeExcel - (2 * topeAntes)) < 0.11, $"{topeAntes} → {topeExcel}");

        // Sin la casilla de los dibujos de CadLink: la grafica (es de la hoja) sigue; el mapa no.
        sec.Fuente!.Diagramas = false;
        var sinDibujos = De232(armador.Armar(p));
        Check("con «Con sus dibujos de CadLink» apagada, la gráfica sigue y el mapa no",
            sinDibujos.OfType<BloqueCroquis>().Select(x => x.Nombre).SequenceEqual(new[] { "Gráfico 2" }));
        sec.Fuente.Diagramas = true;

        // EPR, con la zona D en ER.
        Escribir(ruta, ("CORTANTE BASAL X", 8, 13, "EPR"), (Er, 5, 3, "D"));
        var docEpr = armador.Armar(p);
        var be = De232(docEpr);
        Check("2.3.2 con EPR (M8 = EPR): la tabla de EPR hasta 3 s y justo debajo su gráfica «Gráfico 1» y el mapa; nada de ER",
            be.Count >= 3 && be[^3] is BloqueTabla { Tabla: { Hoja: Epr } te } && te.FilasExcel.Last() == 319
            && be[^2] is BloqueCroquis { Nombre: "Gráfico 1", Hoja: Epr } && be[^1] is BloqueCroquis { Nombre: MapaSismico.Titulo, Hoja: Epr }
            && be.OfType<BloqueTabla>().All(x => x.Tabla.Hoja == Epr) && !be.OfType<BloqueCroquis>().Any(x => x.Hoja == Er),
            string.Join(" | ", be.Select(x => x.GetType().Name + (x is BloqueCroquis c ? " " + c.Hoja + " " + c.Nombre : x is BloqueTabla bt ? " " + bt.Tabla.Hoja : string.Empty))));

        if (be.Count >= 2 && be[^2] is BloqueCroquis ge2)
        {
            var libroEpr = LibroConFormato.Abrir(ruta);
            LaGrafica(ge2.Escena, libroEpr.Hoja(Epr)!, (h, f, c) => libroEpr.Hoja(h)!.Celdas.TryGetValue((f, c), out var cel) ? cel.Valor : null, "EPR");
        }

        if (be.Count >= 1 && be[^1] is BloqueCroquis mapaEpr)
        {
            var tx = mapaEpr.Escena.Primitivas.OfType<Texto>().Select(x => x.Cadena).ToList();
            var nota = string.Join(" ", tx.SkipWhile(x => !x.StartsWith("Zonas aproximadas", StringComparison.Ordinal)));
            Check("en EPR el mapa resalta la zona de ER (D) y dice que se escoge en ER",
                tx.Contains("D · Muy alta (la de la hoja)") && nota.Contains("zona D (se escoge en «ESPECTRO (ER) MOC 2015»)", StringComparison.Ordinal), nota);
        }

        var docxEpr = Path.Combine(carpeta, "memoria-epr.docx");
        GeneradorWord.Escribir(docEpr, docxEpr);
        Check("el Word de EPR lleva su gráfica y su mapa como EMF que LectorEmf lee",
            Documento(docxEpr).Contains("descr=\"" + Epr + ": Gráfico 1\"", StringComparison.Ordinal)
            && Emfs(docxEpr).Select(e => LectorEmf.Leer(e.Datos)).Count(x => x.Bien && x.Dibujos.Any(d => d.Tipo == "texto" && (d.Cadena == "ESPECTRO DE DISEÑO SÍSMICO" || d.Cadena == MapaSismico.Titulo))) == 2);
        File.WriteAllText(Path.Combine(carpeta, "vista-epr.html"),
            GeneradorHtml.Escribir(docEpr, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()), Encoding.UTF8);
    }

    /// <summary>La grafica dibujada contra la hoja: sus series, sus titulos, los ejes y los puntos de la tabla.</summary>
    private static void LaGrafica(Escena2D e, HojaConFormato hoja, Func<string, int, int, object?> valor, string cual)
    {
        var g = hoja.Graficas.First(x => x.Series.Count == 4);
        var textos = e.Primitivas.OfType<Texto>().Select(t => t.Cadena).ToList();
        Check($"{cual}: la gráfica lleva el título, la leyenda con sus cuatro series y los títulos de los ejes del libro",
            textos.Contains("ESPECTRO DE DISEÑO SÍSMICO") && g.Series.All(s => textos.Contains(s.Nombre))
            && textos.Contains("PERÍODO TE (S)") && textos.Contains("ORDENADA ESPECTRAL A/G"), string.Join(", ", textos));
        var numerosX = e.Primitivas.OfType<Texto>().Where(t => t.Capa == "numeros" && t.Vertical == AlineacionVertical.Arriba).Select(t => t.Cadena).ToList();
        Check($"{cual}: el eje X va de 0 a 6 s (el máximo del libro), de 1 en 1; el Y con dos decimales (0.00)",
            numerosX.SequenceEqual(new[] { "0", "1", "2", "3", "4", "5", "6" })
            && e.Primitivas.OfType<Texto>().Where(t => t.Capa == "numeros" && t.Vertical == AlineacionVertical.Centro).All(t => t.Cadena.Length >= 4 && t.Cadena[^3] == '.'),
            string.Join(" ", numerosX));

        // La escala: dos marcas del eje X y dos del Y dan la transformacion; cada punto de la tabla hasta 6 s cae en su curva.
        var mx = e.Primitivas.OfType<Texto>().Where(t => t.Capa == "numeros" && t.Vertical == AlineacionVertical.Arriba).ToList();
        var my = e.Primitivas.OfType<Texto>().Where(t => t.Capa == "numeros" && t.Vertical == AlineacionVertical.Centro).ToList();
        var x0 = mx[0].Posicion.X;
        var kx = (mx[^1].Posicion.X - x0) / 6;
        var y0 = my[0].Posicion.Y;
        var vy0 = double.Parse(my[0].Cadena, System.Globalization.CultureInfo.InvariantCulture);
        var ky = (my[^1].Posicion.Y - y0) / (double.Parse(my[^1].Cadena, System.Globalization.CultureInfo.InvariantCulture) - vy0);
        var peor = 0.0;
        var puntos = 0;
        var arriba = e.Primitivas.OfType<Linea>().Where(l => l.Capa == "ejes").Min(l => Math.Min(l.A.Y, l.B.Y));

        foreach (var s in g.Series)
        {
            var curva = Curva(e, s.Color);
            var colY = GraficasDeHoja.Referencia(s.RefY, hoja.Nombre)!.Value.Rango.Columna1;

            for (var f = 19; f <= 1019; f += 7)
            {
                if (valor(hoja.Nombre, f, 2) is not double t || t > 6 || valor(hoja.Nombre, f, colY) is not double v)
                {
                    continue;
                }

                var px = x0 + (t * kx);
                var py = y0 + ((v - vy0) * ky);
                peor = Math.Max(peor, curva.Count == 0 ? 999 : curva.Min(q => Math.Abs(q.X - px) + Math.Abs(q.Y - py)));
                puntos++;
            }

            Check($"{cual}: «{s.Nombre}» no pasa de 6 s ni sale del área de la gráfica",
                curva.Count > 0 && curva.All(q => q.X <= mx[^1].Posicion.X + 0.01 && q.X >= x0 - 0.01 && q.Y >= arriba - 0.01));
        }

        Check($"{cual}: los {puntos} renglones revisados de la tabla (Te ≤ 6 s) caen sobre su curva (a menos de 0.05 px)", puntos > 300 && peor < 0.05, $"{peor:0.000} px");
    }

    /// <summary>Los puntos de las polilineas de una serie (por su color).</summary>
    private static List<Punto2D> Curva(Escena2D e, string color) =>
        e.Primitivas.OfType<Polilinea>().Where(q => q.Capa == "serie" && q.Color.Equals(Color32.DeHex(color))).SelectMany(q => q.Puntos).ToList();

    // ------------------------------------------------------------------------------------ 2. el mapa

    private static void ElMapa()
    {
        // El recorte de poligonos: dos cuadrados encimados, uno dentro del otro, separados, y uno en forma de U.
        static double Area(IReadOnlyList<(double X, double Y)> r)
        {
            var a = 0.0;

            for (var i = 0; i < r.Count; i++)
            {
                var (x1, y1) = r[i];
                var (x2, y2) = r[(i + 1) % r.Count];
                a += (x1 * y2) - (x2 * y1);
            }

            return Math.Abs(a / 2);
        }

        List<(double X, double Y)> Cuadro(double x, double y, double l) => new() { (x, y), (x + l, y), (x + l, y + l), (x, y + l) };
        var u = new List<(double X, double Y)> { (0, 0), (3, 0), (3, 3), (2, 3), (2, 1), (1, 1), (1, 3), (0, 3) };
        var casos = new[]
        {
            ("encimados", Recorte.Interseccion(Cuadro(0, 0, 2), Cuadro(1, 1, 2)), 1, 1.0),
            ("uno dentro del otro", Recorte.Interseccion(Cuadro(1, 1, 1), Cuadro(0, 0, 4)), 1, 1.0),
            ("separados", Recorte.Interseccion(Cuadro(0, 0, 1), Cuadro(5, 5, 1)), 0, 0.0),
            ("la U cortada por una franja: dos pedazos", Recorte.Interseccion(u, new List<(double, double)> { (-1, 2), (4, 2), (4, 2.5), (-1, 2.5) }), 2, 1.0),
            ("vértices sobre las orillas del otro (se mueve y se vuelve a intentar)", Recorte.Interseccion(Cuadro(0, 0, 2), Cuadro(0, 1, 2)), 1, 2.0),
        };
        Check("el recorte de polígonos (Greiner–Hormann): encimados, uno dentro del otro, separados, una U en dos pedazos y vértices sobre orillas",
            casos.All(c => c.Item2.Count == c.Item3 && Math.Abs(c.Item2.Sum(Area) - c.Item4) < 1e-4),
            string.Join("; ", casos.Select(c => $"{c.Item1}: {c.Item2.Count} pedazos, {c.Item2.Sum(Area):0.####}")));
        var tramos = GraficaEnLaMemoria.RecortarAlRectangulo(new[] { new Punto2D(-1, 1), new Punto2D(1, 1), new Punto2D(3, 1), new Punto2D(3, 5), new Punto2D(1, 1.5) }, 0, 0, 2, 2);
        Check("el recorte de líneas al área de la gráfica: entra, sale y vuelve a entrar en dos pedazos con sus puntos en la orilla",
            tramos.Count == 2 && tramos[0][0] == new Punto2D(0, 1) && tramos[0][^1] == new Punto2D(2, 1) && tramos[1][^1] == new Punto2D(1, 1.5),
            string.Join(" / ", tramos.Select(t => string.Join(" ", t))));

        // Las zonas recortadas al pais, contra la prueba de punto en poligono de los anillos del recurso (como la pagina).
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var g = MapaSismico.LeerGeometria();
        var ms = reloj.ElapsedMilliseconds;
        var estados = g.Estados.SelectMany(x => x).ToList();
        bool EnPais(double x, double y) => estados.Any(r => Recorte.Dentro(r, x, y));
        bool EnRegion(string z, double x, double y) => g.Regiones[z].Any(r => Recorte.Dentro(r, x, y));

        using var d = System.Text.Json.JsonDocument.Parse(SismoHtml.Mapa);
        var raiz = d.RootElement;
        var marco = raiz.GetProperty("marco").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var kx = Math.Cos(23.5 * Math.PI / 180);
        List<(double X, double Y)> Anillo(System.Text.Json.JsonElement a)
        {
            var v = a.EnumerateArray().Select(x => x.GetDouble()).ToArray();
            return Enumerable.Range(0, v.Length / 2).Select(i => ((v[2 * i] - Math.Round(marco[0] * 100)) * kx, Math.Round(marco[3] * 100) - v[(2 * i) + 1])).ToList();
        }

        var crudas = new Dictionary<string, List<List<(double X, double Y)>>> { ["A"] = raiz.GetProperty("cubre").EnumerateArray().Select(Anillo).ToList() };

        foreach (var z in new[] { "B", "C", "D" })
        {
            crudas[z] = raiz.GetProperty("zonas").GetProperty(z).EnumerateArray().Select(Anillo).ToList();
        }

        bool EnCruda(string z, double x, double y)
        {
            var dentro = false;

            foreach (var r in crudas[z])
            {
                if (Recorte.Dentro(r, x, y))
                {
                    dentro = !dentro;
                }
            }

            return dentro;
        }

        var total = 0;
        var iguales = 0;
        var fueraDelPais = 0;
        var crudasFuera = 0;

        for (var x = 3.0; x < g.Ancho; x += 23)
        {
            for (var y = 3.0; y < g.Alto; y += 23)
            {
                var pais = EnPais(x, y);

                foreach (var z in new[] { "A", "B", "C", "D" })
                {
                    var recortada = EnRegion(z, x, y);
                    var cruda = EnCruda(z, x, y);
                    total++;
                    iguales += recortada == (cruda && pais) ? 1 : 0;
                    fueraDelPais += recortada && !pais ? 1 : 0;
                    crudasFuera += cruda && !pais ? 1 : 0;
                }
            }
        }

        Check($"las zonas recortadas al país: en una rejilla de {total} puntos-zona, el {100.0 * iguales / total:0.00} % dice lo mismo que «zona del recurso y dentro del país»; ninguno cae en el mar (el recurso sin recortar pone {crudasFuera} en el mar) ({ms} ms la primera vez)",
            iguales >= total * 0.995 && fueraDelPais <= total * 0.001 && crudasFuera > 100);
        double AreaZ(string z) => g.Regiones[z].Sum(Area);
        var areaPais = estados.Sum(Area);
        Check($"las áreas: A (lo que cubre la figura) es el {100 * AreaZ("A") / areaPais:0.0} % del país, y D < C < B < A",
            AreaZ("A") > areaPais * 0.97 && AreaZ("A") <= areaPais * 1.001 && AreaZ("D") < AreaZ("C") && AreaZ("C") < AreaZ("B") && AreaZ("B") < AreaZ("A"));

        // Las ciudades de la seccion [24], en su zona: punto en las regiones recortadas.
        (double X, double Y) Pt(double lon, double lat) => ((lon * 100 - Math.Round(marco[0] * 100)) * kx, Math.Round(marco[3] * 100) - (lat * 100));
        string Zona(double lon, double lat)
        {
            var (x, y) = Pt(lon, lat);
            return new[] { "D", "C", "B", "A" }.FirstOrDefault(z => EnRegion(z, x, y)) ?? "";
        }

        var ciudades = new[] { ("Acapulco", -99.88, 16.86, "D"), ("Colima", -103.72, 19.24, "D"), ("CDMX", -99.13, 19.43, "C"), ("Querétaro", -100.39, 20.59, "B"), ("Monterrey", -100.31, 25.67, "A"), ("Mérida", -89.62, 20.97, "A"), ("Oaxaca", -96.7242, 17.0646, "D") };
        Check("las ciudades caen en su zona de la figura 1.2 en las regiones recortadas (Acapulco y Colima D, CDMX C, Querétaro B, Monterrey y Mérida A, Oaxaca D)",
            ciudades.All(c => Zona(c.Item2, c.Item3) == c.Item4), string.Join(", ", ciudades.Select(c => c.Item1 + " " + Zona(c.Item2, c.Item3))));

        // La escena: sin zona (la hoja dice otra cosa), todas con su color.
        var sin = MapaSismico.Escena(string.Empty, null);
        var c = SismoHtml.Colores(false);
        Check("sin zona en la hoja, el mapa sale con las cuatro zonas en su color, sin contorno ni «la de la hoja»",
            new[] { "A", "B", "C", "D" }.All(z => sin.Primitivas.OfType<Poligono>().Any(p => p.Relleno.Equals(Color32.DeHex(c[z].TrimStart('#')))))
            && !sin.Primitivas.Any(p => p.Capa == "contorno") && !sin.Primitivas.OfType<Texto>().Any(t => t.Cadena.Contains("la de la hoja)", StringComparison.Ordinal)));
        var conD = MapaSismico.Escena("D", "celda C5");
        Check("con la zona D: su contorno (la orilla de su región dentro del país) y todo el mapa cabe en su lienzo, al ancho de la hoja",
            conD.Primitivas.Any(p => p.Capa == "contorno") && conD.Ancho == 672
            && conD.Primitivas.OfType<Poligono>().SelectMany(p => p.Puntos).All(q => q.X >= 0 && q.X <= conD.Ancho && q.Y >= 0 && q.Y <= conD.Alto)
            && conD.Primitivas.OfType<Texto>().All(t => t.Posicion.Y < conD.Alto));
    }

    // ------------------------------------------------------------------------------------ 3. la casilla

    private static void LaCasilla(string carpetaHojas, string carpeta)
    {
        var (p, sec, _) = Memoria(carpetaHojas, carpeta);
        var trabes = CatalogoMemoria.Buscar("trabes")!;
        EditorMemoria.AgregarHoja(p, trabes, ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, trabes.Archivo), carpeta),
            CatalogoMemoria.HojasPropuestas(trabes, LibroConFormato.Abrir(Path.Combine(carpetaHojas, trabes.Archivo)).Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            trabes.Titulo, trabes.Capitulo);
        var trabe = p.Secciones.Last(x => x.Plantilla == "trabes");
        var armador = new ArmadorMemoria(carpeta) { CarpetaPlantillas = carpetaHojas };
        var sinCasilla = armador.Armar(p);
        Check("sin la casilla, el espectro y la trabe de ejemplo no salen (2.3.2 solo con el aviso; sin 4.1)",
            armador.EsDeEjemplo(sec) && armador.TieneDatosDeEjemplo(sec) && !De232(sinCasilla).OfType<BloqueTabla>().Any()
            && !De232(sinCasilla).OfType<BloqueCroquis>().Any() && !armador.Numeros(p).ContainsKey(trabe));

        sec.Fuente!.UsarDatosDeEjemplo = true;
        var conCasilla = armador.Armar(p);
        var b = De232(conCasilla);
        Check("con «Usar estos datos en la memoria» en el espectro, 2.3.2 sale con su tabla, su gráfica y el mapa, sin aviso; la trabe (sin la casilla) sigue fuera",
            !armador.EsDeEjemplo(sec) && armador.TieneDatosDeEjemplo(sec) && b.OfType<BloqueTabla>().Any() && b.OfType<BloqueCroquis>().Count() == 2
            && !b.OfType<BloqueAviso>().Any() && !armador.Numeros(p).ContainsKey(trabe));
        Check("con la casilla, Excel también da sus imágenes (PedidosDeImagen) de esa sección",
            armador.PedidosDeImagen(p).Any(x => x.Hoja == Er));

        trabe.Fuente!.UsarDatosDeEjemplo = true;
        Check("en la trabe, la casilla la hace la 4.1", armador.Numeros(p).GetValueOrDefault(trabe) == "4.1");

        // Se guarda y se abre.
        var archivo = Path.Combine(carpeta, "sismo" + ArchivoMemoria.Extension);
        ArchivoMemoria.Guardar(p, archivo);
        var json = File.ReadAllText(archivo);
        var leida = ArchivoMemoria.Leer(archivo);
        Check("la casilla se guarda en el archivo de la memoria («UsarDatosDeEjemplo»: true) y se abre igual",
            json.Contains("\"UsarDatosDeEjemplo\": true", StringComparison.Ordinal)
            && leida.Secciones.First(x => x.Plantilla == "espectro").Fuente!.UsarDatosDeEjemplo
            && leida.Secciones.First(x => x.Plantilla == "trabes").Fuente!.UsarDatosDeEjemplo
            && leida.Secciones.Where(x => x.Fuente is not null && x.Plantilla is not ("espectro" or "trabes")).All(x => !x.Fuente!.UsarDatosDeEjemplo));

        // Una memoria de antes (sin la propiedad): apagada, y la seccion de ejemplo no sale.
        var vieja = System.Text.RegularExpressions.Regex.Replace(json, ",?\\s*\"UsarDatosDeEjemplo\": (true|false)", string.Empty);
        File.WriteAllText(archivo, vieja);
        var deAntes = ArchivoMemoria.Leer(archivo);
        var armadorViejo = new ArmadorMemoria(carpeta) { CarpetaPlantillas = carpetaHojas };
        var sv = deAntes.Secciones.First(x => x.Plantilla == "espectro");
        Check("una memoria hecha antes (sin «UsarDatosDeEjemplo») se abre con la casilla apagada: lo de ejemplo sigue fuera",
            !vieja.Contains("UsarDatosDeEjemplo", StringComparison.Ordinal) && deAntes.Secciones.Where(x => x.Fuente is not null).All(x => !x.Fuente!.UsarDatosDeEjemplo)
            && armadorViejo.EsDeEjemplo(sv) && !De232(armadorViejo.Armar(deAntes)).OfType<BloqueTabla>().Any());

        // Sin la carpeta de las plantillas no se revisa nada: la casilla no cambia nada.
        var sinRegla = new ArmadorMemoria(carpeta);
        Check("sin la carpeta de las plantillas, TieneDatosDeEjemplo es false (la ventana no muestra la casilla) y todo sale como antes",
            !sinRegla.TieneDatosDeEjemplo(sv) && !sinRegla.EsDeEjemplo(sv));
    }

    // ------------------------------------------------------------------------------------ lo de siempre

    private static void Escribir(string ruta, params (string Hoja, int Fila, int Columna, string Texto)[] datos)
    {
        var calc = LibroCalculo.Abrir(ruta);

        foreach (var (h, f, c, t) in datos)
        {
            calc.Escribir(h, f, c, t, out var error);

            if (error is not null)
            {
                throw new InvalidOperationException(error);
            }
        }

        calc.Guardar(ruta);
    }

    private static string Documento(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        using var r = new StreamReader(z.GetEntry("word/document.xml")!.Open(), Encoding.UTF8);
        return WebUtility.HtmlDecode(r.ReadToEnd());
    }

    private static List<(string Nombre, byte[] Datos)> Emfs(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        return z.Entries.Where(e => e.FullName.StartsWith("word/media/", StringComparison.Ordinal) && e.FullName.EndsWith(".emf", StringComparison.Ordinal))
            .Select(e =>
            {
                using var ms = new MemoryStream();
                using (var st = e.Open())
                {
                    st.CopyTo(ms);
                }

                return (e.FullName, ms.ToArray());
            }).ToList();
    }

    // ------------------------------------------------------------------------------------ para verlo

    /// <summary>«dotnet run -- espectro-demo [CARPETA]»: la vista previa y el Word de 2.3.2 con ER y con EPR, y cada croquis como SVG.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        var (p, _, ruta) = Memoria(carpetaHojas, carpeta);
        var armador = new ArmadorMemoria(carpeta);

        foreach (var cual in new[] { "er", "epr" })
        {
            if (cual == "epr")
            {
                Escribir(ruta, ("CORTANTE BASAL X", 8, 13, "EPR"));
            }

            var doc = armador.Armar(p);
            var n = 0;

            foreach (var cq in De232(doc).OfType<BloqueCroquis>())
            {
                File.WriteAllText(Path.Combine(carpeta, $"{cual}-croquis{++n}.svg"), SvgDeEscena.Escribir(cq.Escena));
            }

            File.WriteAllText(Path.Combine(carpeta, $"vista-{cual}.html"), GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()), Encoding.UTF8);
            GeneradorWord.Escribir(doc, Path.Combine(carpeta, $"memoria-{cual}.docx"));
        }

        Console.WriteLine($"Escrito en {carpeta}");
        return 0;
    }
}
