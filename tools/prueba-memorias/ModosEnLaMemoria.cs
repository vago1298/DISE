using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [31] LOS MODOS 1, 2 Y 3 DEFORMADOS EN 3D EN LA MEMORIA (2.3.3, DEBAJO DE LA TABLA DE MODOS)
//
//  1. Con el libro de Plantillas/Hojas tal cual (el modelo de ETABS que trae en _DATOS: 457 nudos, 30 modos,
//     12 con desplazamientos): en 2.3.3, despues de la tabla, tres figuras numeradas (Modo 1, 2 y 3) con su
//     periodo y su direccion de la tabla, en el indice de figuras, como SVG en la vista previa y como EMF en el
//     Word (LectorEmf los lee); el numero de figura sigue al de las demas.
//  2. Un edificio de prueba (3 × 2 claros, 3 pisos, losas, los modos X, Y y torsion de PruebaModos.Edificio):
//     los pies, la escala de la deformada (el nudo que mas se mueve a 10 % de la altura), los colores (la base
//     azul, lo de arriba rojo), la triada y la leyenda; sin las masas en la tabla, la direccion sale de la forma.
//  3. Sin modelo en _DATOS (N_NUDOS = 0) no sale ninguna figura y un aviso dice por que; sin la casilla
//     «Con sus dibujos de CadLink», tampoco.
//
//  «dotnet run -- modos3d» corre solo esta seccion; «modos3d-demo [CARPETA]» escribe los SVG, la vista previa y
//  el Word del libro de la plantilla y del edificio de prueba para verlos.
// ============================================================================

internal static class PruebaModosEnLaMemoria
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
        LaPlantilla(carpetaHojas, Path.Combine(salida, "plantilla"));
        ElEdificio(carpetaHojas, Path.Combine(salida, "edificio"));
        SinModelo(carpetaHojas, Path.Combine(salida, "sin-modelo"));
    }

    // ------------------------------------------------------------------------------------ armar

    /// <summary>Una memoria con el libro de los modos (2.3.3) y, antes, el de sismo (2.3.2, que pone sus figuras... ninguna numerada).</summary>
    private static (ProyectoMemoria P, SeccionMemoria S, string Ruta) Memoria(string carpetaHojas, string carpeta, bool conOtraFigura = false)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "MODOS" });

        if (conOtraFigura)
        {
            // Una figura numerada antes de 2.3.3 (la del modelo en 2.2.1, una imagen), para ver que los modos siguen su numero.
            var img = Path.Combine(carpeta, "modelo.png");
            File.WriteAllBytes(img, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            var m3d = p.Secciones.First(x => x.Plantilla == "modelo-3d");
            m3d.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(carpeta, img), Pie = "MODELO 3D EN ETABS" });
        }

        var entrada = CatalogoMemoria.Buscar("modos")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            entrada.Titulo, entrada.Capitulo);
        var s = p.Secciones.First(x => x.Plantilla == "modos");
        return (p, s, ArchivoMemoria.Absoluta(carpeta, rel));
    }

    /// <summary>Lo que va en 2.3.3, del titulo al siguiente titulo.</summary>
    private static List<Bloque> De233(MemoriaArmada doc)
    {
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo { Numero: "2.3.3" });
        var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
    }

    private static string Lista(IEnumerable<Bloque> b) =>
        string.Join(" | ", b.Select(x => x.GetType().Name + (x is BloqueDibujo d ? " " + d.Numero + " " + d.Pie : x is BloqueTabla t ? " " + t.Tabla.Hoja : string.Empty)));

    // ------------------------------------------------------------------------------------ 1. la plantilla

    private static void LaPlantilla(string carpetaHojas, string carpeta)
    {
        var (p, _, _) = Memoria(carpetaHojas, carpeta, conOtraFigura: true);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var b = De233(doc);
        var ultimaTabla = b.FindLastIndex(x => x is BloqueTabla);
        var dibujos = b.OfType<BloqueDibujo>().ToList();
        Check("2.3.3 con el libro de la plantilla: la tabla de modos y, después de su última parte, las figuras de los modos 1, 2 y 3, y nada más",
            ultimaTabla >= 0 && b.Count == ultimaTabla + 4 && b.Skip(ultimaTabla + 1).All(x => x is BloqueDibujo { Hoja: "MODOS" }) && dibujos.Count == 3
            && b.Take(ultimaTabla + 1).All(x => x is not BloqueFigura), Lista(b));

        if (dibujos.Count != 3)
        {
            return;
        }

        Check("los pies dicen el modo, el periodo y la dirección de TBL_MODOS (modo 1 en Y, 2 en X, 3 torsión, con su masa)",
            dibujos[0].Pie == "Modo 1: T = 0.310 s, dirección predominante: traslación en Y (UY = 74.7 %)"
            && dibujos[1].Pie.StartsWith("Modo 2: T = 0.309 s, dirección predominante: traslación en X (UX = 77.", StringComparison.Ordinal)
            && dibujos[2].Pie == "Modo 3: T = 0.260 s, dirección predominante: torsión alrededor de Z (RZ = 75.8 %)",
            string.Join(" | ", dibujos.Select(d => d.Pie)));

        // La numeracion: la imagen del modelo (2.2.1) es la figura 1 del capitulo 2; los modos, las que siguen.
        var numeros = doc.Figuras.Select(f => f.Numero).ToList();
        var idx = doc.Figuras.FindIndex(f => ReferenceEquals(f, dibujos[0]));
        Check("son figuras numeradas, en el índice de figuras, seguidas y después de la del modelo 3D (2.1, 2.2, 2.3)",
            doc.Figuras.Count == 4 && idx == 1 && ReferenceEquals(doc.Figuras[2], dibujos[1]) && ReferenceEquals(doc.Figuras[3], dibujos[2])
            && numeros.SequenceEqual(new[] { "2.1", "2.2", "2.3", "2.4" }), string.Join(", ", numeros));
        Check("sin avisos de los modos", !doc.Avisos.Any(a => a.Contains("modos", StringComparison.OrdinalIgnoreCase) && a.Contains("2.3.3", StringComparison.Ordinal)),
            string.Join(" | ", doc.Avisos));

        // La escena: los colores de la escala, la triada, la leyenda, las areas translucidas con profundidad, las barras encima.
        var e = dibujos[0].Figura.Escenas[0];
        LaEscena(e, "plantilla");

        // La vista previa: tres SVG en su figura, «Fig. 2.2 Modo 1…», en orden despues de la tabla, y el indice de figuras.
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html, Encoding.UTF8);
        var posiciones = dibujos.Select(d => html.IndexOf("<figure id=\"f-" + d.Numero + "\" class=\"dibujo-cadlink", StringComparison.Ordinal)).ToList();
        var iTabla = html.LastIndexOf("RESULTADOS DEL ANÁLISIS MODAL", StringComparison.Ordinal);
        var i234 = html.IndexOf("REVISIÓN CORTANTE BASAL", Math.Max(0, posiciones[0]), StringComparison.Ordinal);
        Check("en la vista previa: las tres figuras como SVG con su pie «Fig. 2.2 Modo 1: …», en orden, después de la tabla",
            posiciones.All(x => x > 0) && posiciones[0] < posiciones[1] && posiciones[1] < posiciones[2] && iTabla > 0 && iTabla < posiciones[0]
            && dibujos.All(d => html.Contains("<figcaption>Fig. " + d.Numero + " " + d.Pie + "</figcaption>", StringComparison.Ordinal))
            && html.Contains("<polygon", StringComparison.Ordinal) && (i234 < 0 || i234 > posiciones[2]), string.Join(" ", posiciones) + " tabla " + iTabla);
        Check("y en el índice de figuras de la vista previa", dibujos.All(d => html.Contains(d.Pie, StringComparison.Ordinal)
            && html.IndexOf(d.Pie, StringComparison.Ordinal) < posiciones[0]));

        // El Word: tres EMF con su pie «Fig. 2.2 …» (SEQ), que LectorEmf lee, al ancho de la hoja.
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        var lectores = Emfs(docx).Select(x => LectorEmf.Leer(x.Datos)).Where(x => x.Dibujos.Any(d => d.Tipo == "texto" && (d.Cadena ?? "").StartsWith("Modo ", StringComparison.Ordinal))).ToList();
        // Ronda 26: la estructura va como la imagen de su malla (EMR_STRETCHDIBITS); la escala, la triada y los textos, como vector.
        Check("en el Word: tres EMF de los modos, que LectorEmf lee completos, con su título «Modo 1  ·  T = 0.310 s …», la imagen de la malla y la escala de colores",
            lectores.Count == 3 && lectores.All(x => x.Bien) && lectores.All(x => x.Dibujos.Count(d => d.Tipo == "imagen") == 1 && x.Dibujos.Count(d => d.Tipo == "poligono") >= 30)
            && Enumerable.Range(1, 3).All(k => lectores.Any(x => x.Dibujos.Any(d => d.Tipo == "texto" && (d.Cadena ?? "").StartsWith($"Modo {k}  ·  T = ", StringComparison.Ordinal)))),
            string.Join("; ", lectores.SelectMany(x => x.Problemas).Take(4)) + " · " + lectores.Count);
        var marco = lectores.FirstOrDefault()?.Marco;
        // Ronda 26: del alto en que caben dos figuras con su pie en una hoja (DosPorHoja), sin pasar del ancho util.
        Check("cada EMF mide lo que deja dos figuras con su pie en una hoja, sin pasar del ancho útil (504 pt = 177.9 mm)",
            marco is { } mc && (mc.R - mc.L) / 100.0 <= (GeneradorWord.AnchoUtilPt() / 72 * 25.4) + 0.6
            && (mc.B - mc.T) / 100.0 <= (DosPorHoja.AltoMaximoPt(dibujos[0].Pie) / 72 * 25.4) + 0.6 && (mc.B - mc.T) / 100.0 > 150 / 72.0 * 25.4, $"{marco}");
        var dPies = dibujos.Select(d => w.IndexOf(d.Pie, StringComparison.Ordinal)).ToList();
        Check("en el Word, los pies con su número de figura (SEQ Fig) en orden, y en la tabla de figuras",
            w.Contains("SEQ Fig", StringComparison.Ordinal) && dPies.All(x => x > 0) && dPies.SequenceEqual(dPies.OrderBy(x => x)), string.Join(" ", dPies));

        // Rehacer sin cambios: las mismas escenas, sin dibujarlas otra vez.
        var otra = De233(armador.Armar(p)).OfType<BloqueDibujo>().ToList();
        Check("rehacer la memoria sin cambios da las mismas figuras sin dibujarlas otra vez",
            otra.Count == 3 && otra.Zip(dibujos).All(z => ReferenceEquals(z.First.Figura, z.Second.Figura)));
    }

    /// <summary>Lo que lleva cada escena de un modo.</summary>
    private static void LaEscena(Escena2D e, string cual)
    {
        var barras = e.Planas().OfType<Linea>().Where(l => l.Capa == "barra").ToList();
        var sin = e.Planas().Where(x => x.Capa == "sin-deformar").ToList();
        var areas = e.Planas().OfType<Poligono>().Where(x => x.Capa is "losa" or "muro").ToList();
        var azul = ModosEnTresD.ColorDe(0);
        var rojo = ModosEnTresD.ColorDe(1);
        Check($"{cual}: la estructura sin deformar en gris claro y delgada, debajo de la deformada",
            sin.Count > 0 && sin.All(x => x is Linea { Grosor: < 1, Color: { R: > 170, G: > 170, B: > 170 } } or Polilinea { Grosor: < 1, Color: { R: > 170, G: > 170, B: > 170 } })
            && e.Planas().FindLastIndex(x => x.Capa == "sin-deformar") < e.Planas().FindIndex(x => x.Capa is "barra" or "losa" or "muro"));
        Check($"{cual}: las barras gruesas con los colores de la escala, de azul (lo que no se mueve) a rojo (lo que más)",
            barras.Count > 0 && barras.All(l => l.Grosor >= 2) && barras.Any(l => Cerca(l.Color, azul, 40)) && barras.Any(l => Cerca(l.Color, rojo, 40)));
        Check($"{cual}: las áreas translúcidas, del color de su |u|, ordenadas de la más lejana a la más cercana, debajo de las barras",
            areas.Count == 0 || (areas.All(a => a.Relleno.A is > 60 and < 160 && a.Profundidad is not null)
                                 && areas.Zip(areas.Skip(1)).All(z => z.First.Profundidad >= z.Second.Profundidad)
                                 && e.Planas().FindLastIndex(x => x.Capa is "losa" or "muro") < e.Planas().FindIndex(x => x.Capa == "barra")));
        var textos = e.Planas().OfType<Texto>().Select(t => t.Cadena).ToList();
        var ejes = e.Planas().OfType<Texto>().Where(t => t.Capa == "ejes").ToList();
        Check($"{cual}: la triada X, Y, Z en rojo, verde y azul, y la leyenda de colores (|u| / |u|máx, de 0 a 1)",
            ejes.Select(t => t.Cadena).SequenceEqual(new[] { "X", "Y", "Z" }) && ejes[0].Color.R > 180 && ejes[1].Color.G > 120 && ejes[2].Color.B > 180
            && textos.Contains("|u| / |u|máx") && textos.Contains("1.0  máx.") && textos.Contains("0  fijo")
            && e.Planas().OfType<Poligono>().Count(x => x.Capa == "leyenda") >= 30, string.Join(" | ", textos));
        Check($"{cual}: todo cabe en el lienzo ({e.Ancho} × {e.Alto} px)",
            e.Planas().All(x => Puntos(x).All(q => q.X >= -0.5 && q.Y >= -0.5 && q.X <= e.Ancho + 0.5 && q.Y <= e.Alto + 0.5)));
    }

    private static IEnumerable<Punto2D> Puntos(Primitiva p) => p switch
    {
        Linea l => new[] { l.A, l.B },
        Polilinea q => q.Puntos,
        Poligono g => g.Puntos,
        Circulo c => new[] { c.Centro },
        Texto t => new[] { t.Posicion },
        _ => Array.Empty<Punto2D>(),
    };

    private static bool Cerca(Color32 a, Color32 b, int tol) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= tol;

    // ------------------------------------------------------------------------------------ 2. el edificio de prueba

    private static PruebaModos.Edificio EscribirEdificio(string ruta, bool conMasas)
    {
        var e = PruebaModos.Edificio.Generar(3, 2, 3, 6, 5, 3.2, 3, muros: false);
        var l = PruebaModos.Abrir(ruta);
        PruebaModos.EscribirModelo(l, e);
        PruebaModos.EscribirTabla(l, 3);

        if (!conMasas)
        {
            for (var k = 1; k <= 3; k++)
            {
                for (var c = 6; c <= 8; c++)
                {
                    PruebaModos.Escribir(l, PruebaModos.Hoja, 29 + k, c, string.Empty);
                }
            }
        }

        l.Calc.Guardar(ruta);
        return e;
    }

    private static void ElEdificio(string carpetaHojas, string carpeta)
    {
        var (p, _, ruta) = Memoria(carpetaHojas, carpeta);
        var e = EscribirEdificio(ruta, conMasas: true);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var b = De233(doc);
        var dibujos = b.OfType<BloqueDibujo>().ToList();
        Check("el edificio de prueba (3 × 2 claros, 3 pisos, 3 modos): tres figuras después de la tabla, numeradas 2.1 a 2.3",
            dibujos.Count == 3 && b.FindLastIndex(x => x is BloqueTabla) < b.IndexOf(dibujos[0]) && dibujos.Select(d => d.Numero).SequenceEqual(new[] { "2.1", "2.2", "2.3" }),
            Lista(b));

        if (dibujos.Count != 3)
        {
            return;
        }

        Check("sus pies: modo 1 traslación en X, modo 2 en Y y modo 3 torsión, con el periodo y la masa de la tabla",
            dibujos[0].Pie == "Modo 1: T = 0.900 s, dirección predominante: traslación en X (UX = 75.0 %)"
            && dibujos[1].Pie == "Modo 2: T = 0.855 s, dirección predominante: traslación en Y (UY = 73.5 %)"
            && dibujos[2].Pie == "Modo 3: T = 0.720 s, dirección predominante: torsión alrededor de Z (RZ = 72.0 %)",
            string.Join(" | ", dibujos.Select(d => d.Pie)));

        foreach (var (d, k) in dibujos.Select((d, k) => (d, k + 1)))
        {
            LaEscena(d.Figura.Escenas[0], $"edificio, modo {k}");
        }

        // La escala: en la vista de ETABS (azimut 225°) X va en pantalla a (cos 45°, sen 45°·sen 35°) por unidad; con el
        // modo 1 (todo en +X, el piso de arriba el que mas) la deformada sale a la derecha 0.10·H·cos 45°·K, con K la escala.
        var e1 = dibujos[0].Figura.Escenas[0];
        var sin = e1.Planas().Where(x => x.Capa == "sin-deformar").SelectMany(Puntos).ToList();
        var def = e1.Planas().Where(x => x.Capa is "barra" or "losa").SelectMany(Puntos).ToList();
        var a = 225 * Math.PI / 180;
        var anchoModelo = e.Nudos.Max(n => (n.X * -Math.Sin(a)) + (n.Y * Math.Cos(a))) - e.Nudos.Min(n => (n.X * -Math.Sin(a)) + (n.Y * Math.Cos(a)));
        var k0 = (sin.Max(q => q.X) - sin.Min(q => q.X)) / anchoModelo;
        var altura = e.Nudos.Max(n => n.Z);
        // Un edificio bajo y ancho (H = 9.6 m, planta de 18 × 10 m): manda el 6 % del lado mayor de la planta (1.08 m > 0.96 m).
        var amp = Math.Max(ModosEnTresD.Amplificacion * altura, ModosEnTresD.AmplificacionEnPlanta * Math.Max(e.Nudos.Max(n => n.X), e.Nudos.Max(n => n.Y)));
        var esperado = amp * Math.Cos(Math.PI / 4) * k0;
        var corrimiento = def.Max(q => q.X) - sin.Max(q => q.X);
        Check($"la deformada del modo 1 va escalada: el nudo que más se mueve, a 6 % del lado mayor de la planta, que es más que el 10 % de la altura ({esperado:0.0} px a la derecha en la vista; sale {corrimiento:0.0} px)",
            Math.Abs(corrimiento - esperado) < 0.03 * esperado + 0.5);
        // Ronda 23: «ese texto que subrayé quítalo en todas las capturas»: sin los renglones grises de la vista y de la amplificación.
        Check("ronda 23: la figura del modo sin los renglones grises («Vista 3D como la de ETABS…», «Deformada amplificada…»); el título sigue",
            !e1.Planas().OfType<Texto>().Any(t => t.Capa == "subtitulo" || t.Cadena.StartsWith("Vista 3D", StringComparison.Ordinal) || t.Cadena.StartsWith("Deformada amplificada", StringComparison.Ordinal))
            && e1.Planas().OfType<Texto>().Any(t => t.Capa == "titulo" && t.Cadena.StartsWith("Modo 1", StringComparison.Ordinal)),
            string.Join(" | ", e1.Planas().OfType<Texto>().Select(t => t.Cadena).Take(4)));

        // Los colores: las barras de la base (que no se mueven) azules y las del piso de arriba rojas.
        var barras = e1.Planas().OfType<Linea>().Where(l => l.Capa == "barra").ToList();
        var abajo = barras.Where(l => Math.Max(l.A.Y, l.B.Y) >= barras.Max(x => Math.Max(x.A.Y, x.B.Y)) - 3).ToList();
        Check("las barras de abajo (la base, fija) son azules y lo más rojo está arriba",
            abajo.Count > 0 && abajo.All(l => l.Color.B > l.Color.R)
            && barras.Where(l => Cerca(l.Color, ModosEnTresD.ColorDe(1), 30)).Average(l => l.A.Y) < barras.Where(l => l.Color.B > l.Color.R).Average(l => l.A.Y) - 50,
            $"{abajo.Count} de abajo");

        // La torsion: las esquinas se mueven mas que el centro (rojas), el centro poco (azul).
        var e3 = dibujos[2].Figura.Escenas[0];
        var losas3 = e3.Planas().OfType<Poligono>().Where(x => x.Capa == "losa").ToList();
        Check("en la torsión, las losas de las esquinas de arriba más rojas que las del centro",
            losas3.Count == 3 * 3 * 2 && losas3.Max(x => x.Relleno.R) > 180 && losas3.Min(x => x.Relleno.R) < losas3.Max(x => x.Relleno.R) - 60);

        // Sin las masas en la tabla: la direccion sale de la forma del modo.
        EscribirEdificio(ruta, conMasas: false);
        var sinMasas = De233(armador.Armar(p)).OfType<BloqueDibujo>().Select(d => d.Pie).ToList();
        Check("sin UX, UY ni RZ en la tabla, la dirección sale de la forma del modo: X, Y y torsión, y lo dice",
            sinMasas.Count == 3 && sinMasas[0] == "Modo 1: T = 0.900 s, dirección predominante: traslación en X (según la forma del modo)"
            && sinMasas[1].EndsWith("traslación en Y (según la forma del modo)", StringComparison.Ordinal)
            && sinMasas[2].EndsWith("torsión alrededor de Z (según la forma del modo)", StringComparison.Ordinal), string.Join(" | ", sinMasas));
    }

    // ------------------------------------------------------------------------------------ 3. sin modelo

    private static void SinModelo(string carpetaHojas, string carpeta)
    {
        var (p, s, ruta) = Memoria(carpetaHojas, carpeta);
        var armador = new ArmadorMemoria(carpeta);
        Check("con modelo, la casilla «Con sus dibujos de CadLink» se ofrece para el libro de los modos", ArmadorMemoria.TieneFiguras(LibroConFormato.Abrir(ruta)));
        s.Fuente!.Diagramas = false;
        var sinCasilla = De233(armador.Armar(p));
        Check("con la casilla apagada, 2.3.3 lleva la tabla y ninguna figura de los modos",
            sinCasilla.OfType<BloqueTabla>().Any() && !sinCasilla.OfType<BloqueDibujo>().Any(), Lista(sinCasilla));
        s.Fuente.Diagramas = true;

        var l = PruebaModos.Abrir(ruta);
        PruebaModos.Escribir(l, PruebaModos.HojaDatos, 9, 149, "0");
        l.Calc.Guardar(ruta);
        var doc = armador.Armar(p);
        var b = De233(doc);
        Check("sin modelo guardado (N_NUDOS = 0): la tabla sigue, ninguna figura de los modos, y un aviso dice por qué",
            b.OfType<BloqueTabla>().Any() && !b.OfType<BloqueDibujo>().Any() && doc.Figuras.Count == 0
            && doc.Avisos.Any(a => a.Contains("los modos 1, 2 y 3 deformados no se dibujan", StringComparison.Ordinal)
                                   && a.Contains("Extraer Modos", StringComparison.Ordinal)),
            Lista(b) + " · " + string.Join(" | ", doc.Avisos));
    }

    // ------------------------------------------------------------------------------------ lo de siempre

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

    /// <summary>«dotnet run -- modos3d-demo [CARPETA]»: los SVG de cada modo, la vista previa y el Word, de la plantilla y del edificio.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        foreach (var cual in new[] { "plantilla", "edificio" })
        {
            var dir = Path.Combine(carpeta, cual);
            var (p, _, ruta) = Memoria(carpetaHojas, dir);

            if (cual == "edificio")
            {
                EscribirEdificio(ruta, conMasas: true);
            }

            var doc = new ArmadorMemoria(dir).Armar(p);
            var n = 0;

            foreach (var d in De233(doc).OfType<BloqueDibujo>())
            {
                File.WriteAllText(Path.Combine(carpeta, $"{cual}-modo{++n}.svg"), SvgDeEscena.Escribir(d.Figura.Escenas[0]));
                var emf = DibujosDeLaMemoria.Emf(d, DibujosDeLaMemoria.Disposicion(d.Figura, GeneradorWord.AnchoUtilPt()));
                File.WriteAllBytes(Path.Combine(carpeta, $"{cual}-modo{n}.emf"), emf);
                File.WriteAllText(Path.Combine(carpeta, $"{cual}-modo{n}-emf.svg"), EmfComoSvg(LectorEmf.Leer(emf)));
            }

            foreach (var a in doc.Avisos)
            {
                Console.WriteLine("  aviso: " + a);
            }

            File.WriteAllText(Path.Combine(carpeta, $"vista-{cual}.html"), GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()), Encoding.UTF8);
            GeneradorWord.Escribir(doc, Path.Combine(carpeta, $"memoria-{cual}.docx"));
        }

        Console.WriteLine($"Escrito en {carpeta}");
        return 0;
    }

    /// <summary>Lo que pinta el EMF (leido con LectorEmf), como SVG: para ver como queda en el Word, ya sin transparencias.</summary>
    private static string EmfComoSvg(LectorEmf emf)
    {
        static string C(uint? c) => c is { } v ? $"#{v & 0xFF:X2}{(v >> 8) & 0xFF:X2}{(v >> 16) & 0xFF:X2}" : "none";
        var (l, t, r, b) = emf.Marco;
        var sb = new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{l} {t} {r - l} {b - t}\" font-family=\"Arial\">");

        foreach (var d in emf.Dibujos)
        {
            var pts = string.Join(" ", d.Puntos.Select(p => p.X.ToString(Inv) + "," + p.Y.ToString(Inv)));
            var g = Math.Max(1, d.Grosor).ToString(Inv);

            switch (d.Tipo)
            {
                case "rectangulo":
                    sb.Append($"<rect x=\"{d.Puntos[0].X}\" y=\"{d.Puntos[0].Y}\" width=\"{d.Puntos[1].X - d.Puntos[0].X}\" height=\"{d.Puntos[1].Y - d.Puntos[0].Y}\" fill=\"{C(d.Relleno)}\"/>");
                    break;
                case "poligono":
                    sb.Append($"<polygon points=\"{pts}\" fill=\"{C(d.Relleno)}\" stroke=\"{C(d.Pluma)}\" stroke-width=\"{g}\"/>");
                    break;
                case "polilinea":
                case "punteada":
                    sb.Append($"<polyline points=\"{pts}\" fill=\"none\" stroke=\"{C(d.Pluma)}\" stroke-width=\"{g}\" stroke-linecap=\"round\"/>");
                    break;
                case "elipse":
                    var (x0, y0, x1, y1) = (d.Puntos[0].X, d.Puntos[0].Y, d.Puntos[1].X, d.Puntos[1].Y);
                    sb.Append($"<ellipse cx=\"{(x0 + x1) / 2}\" cy=\"{(y0 + y1) / 2}\" rx=\"{(x1 - x0) / 2}\" ry=\"{(y1 - y0) / 2}\" fill=\"{C(d.Relleno)}\" stroke=\"{C(d.Pluma)}\" stroke-width=\"{g}\"/>");
                    break;
                case "texto":
                    var ancla = (d.Alineacion & 6) == 6 ? "middle" : (d.Alineacion & 2) == 2 ? "end" : "start";
                    sb.Append($"<text x=\"{d.Puntos[0].X}\" y=\"{d.Puntos[0].Y}\" font-size=\"{Math.Abs(d.Alto)}\" font-weight=\"{(d.Peso >= 700 ? "bold" : "normal")}\" "
                              + $"text-anchor=\"{ancla}\" fill=\"{C(d.ColorTexto)}\">{WebUtility.HtmlEncode(d.Cadena)}</text>");
                    break;
            }
        }

        return sb.Append("</svg>").ToString();
    }
}
