using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [33] COMO SE MUEVE EL EDIFICIO: LOS DESPLAZAMIENTOS DE SERVICIO Y DE COLAPSO EN 3D (2.3.6 Y 2.3.7)
//
//  1. La hoja DESPLAZAMIENTOS HORIZONTALES del libro de sismo se lee por su contenido: cuatro tablas (servicio X y Y, colapso X y
//     Y), cinco entrepisos con altura cada una, el limite de la hoja y, en colapso, Q = 4 de J40 y Өdiseño = Өreal·Q.
//  2. Con los libros de la plantilla (sismo con «Usar estos datos» y MODOS DE VIBRACION con su modelo de ETABS): en 2.3.6, despues
//     de la tabla de servicio, dos figuras (X y Y); en 2.3.7, despues de la de colapso, otras dos; numeradas despues de los modos,
//     con el pie que dice la distorsion que gobierna, su entrepiso, el limite y el desplazamiento maximo, como la hoja; en la vista
//     previa como SVG y en el Word como EMF.
//  3. Un edificio de prueba (3 × 2 claros, 3 pisos) con desplazamientos escritos en la copia: la deformada se corre lo que toca
//     (el nivel de arriba a 10 % de la altura en la vista), la base no se mueve, un entrepiso que pasa del limite sale en rojo y el
//     pie dice NO CUMPLE.
//  4. Sin el libro de los modos: una caja con la planta de IRREGULARIDADES (y la nota lo dice); sin la planta tampoco, ningun
//     dibujo y un aviso; con la casilla «Con sus dibujos de CadLink» apagada, nada.
//
//  La plantilla no cambia (SHA-256). «dotnet run -- desplazamientos» corre solo esta seccion; «desplazamientos-demo [CARPETA]»
//  escribe los SVG, la vista previa y el Word para verlos.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaDesplazamientosEnLaMemoria
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Hoja = "DESPLAZAMIENTOS HORIZONTALES";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        var plantilla = Path.Combine(carpetaHojas, LibroSismo);
        var hash = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        LaHoja(plantilla, salida);
        LaPlantilla(carpetaHojas, Path.Combine(salida, "plantilla"));
        ElEdificio(carpetaHojas, Path.Combine(salida, "edificio"));
        SinModelo(carpetaHojas, Path.Combine(salida, "sin-modelo"));
        ElCortante(plantilla, salida);
        Check("la plantilla del libro de sismo no cambió (SHA-256)", Hash(plantilla) == hash);
    }

    // ------------------------------------------------------------------------------------ armar

    /// <summary>Una memoria con el libro de sismo (sus datos de ejemplo, «Usar estos datos») y, si se pide, el de los modos.</summary>
    internal static (ProyectoMemoria P, string Sismo, string? Modos) Memoria(string carpetaHojas, string carpeta, bool conModos)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "DESPLAZAMIENTOS" });
        string? modos = null;

        if (conModos)
        {
            var em = CatalogoMemoria.Buscar("modos")!;
            var rm = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, em.Archivo), carpeta);
            var lm = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rm));
            EditorMemoria.AgregarHoja(p, em, rm, CatalogoMemoria.HojasPropuestas(em, lm.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), em.Titulo, em.Capitulo);
            modos = ArchivoMemoria.Absoluta(carpeta, rm);
        }

        var es = CatalogoMemoria.Buscar("regularidad")!;
        var rs = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, es.Archivo), carpeta);
        var ls = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rs));
        EditorMemoria.AgregarHoja(p, es, rs, CatalogoMemoria.HojasPropuestas(es, ls.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), es.Titulo, es.Capitulo);

        foreach (var s in p.Secciones.Where(x => x.Fuente?.Archivo == rs))
        {
            s.Fuente!.UsarDatosDeEjemplo = true;
        }

        return (p, ArchivoMemoria.Absoluta(carpeta, rs), modos);
    }

    /// <summary>Lo que va en la seccion de esa clave, del titulo al siguiente titulo.</summary>
    private static List<Bloque> De(MemoriaArmada doc, string clave)
    {
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo t && t.Clave == clave);
        var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
    }

    private static string Lista(IEnumerable<Bloque> b) =>
        string.Join(" | ", b.Select(x => x.GetType().Name + (x is BloqueDibujo d ? " " + d.Numero + " " + d.Pie : x is BloqueTabla t ? " " + t.Tabla.Hoja : string.Empty)));

    private static string Recortar(double d)
    {
        var s = d.ToString(Math.Abs(d) < 0.01 ? "0.000000" : "0.0000", Inv);
        return s.Contains('.', StringComparison.Ordinal) ? s.TrimEnd('0').TrimEnd('.') : s;
    }

    // ------------------------------------------------------------------------------------ 1. la hoja

    private static void LaHoja(string plantilla, string salida)
    {
        var copia = Path.Combine(salida, "hoja.xlsm");
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var t = DesplazamientosDeHoja.Leer(calc, Hoja);
        Check("la hoja DESPLAZAMIENTOS HORIZONTALES trae cuatro tablas: servicio X y Y, colapso X y Y (por su contenido)",
            t.Select(x => x.Estado + " " + x.Direccion).SequenceEqual(new[] { "servicio X", "servicio Y", "colapso X", "colapso Y" })
            && t.Select(x => x.Fila).SequenceEqual(new[] { 7, 22, 42, 56 }), string.Join(", ", t.Select(x => $"{x.Estado} {x.Direccion} {x.Fila}")));

        if (t.Count != 4)
        {
            return;
        }

        Check("cada una con los cinco entrepisos que tienen altura (Base - PB … 3er Niv - 4to Niv, 15.2 m), sin los renglones vacíos",
            t.All(x => x.Entrepisos.Count == 5 && Math.Abs(x.Entrepisos.Sum(e => e.Altura) - 15.2) < 1e-9)
            && t[0].Entrepisos[0].Nombre == "Base - PB" && t[0].Entrepisos[0].Nivel == "PB" && t[0].Entrepisos[^1].Nivel == "4to Niv",
            string.Join(" | ", t[0].Entrepisos.Select(e => $"{e.Nombre} {e.Altura}")));
        Check("servicio: el límite de M5 (0.002), Өreal de la hoja y factor 1; la mayor en X es la de PB - 1er Niv (0.000286)",
            t[0].Factor == 1 && t[1].Factor == 1 && t[0].Entrepisos.All(e => e.Limite == 0.002) && t[0].Gobierna!.Nombre == "PB - 1er Niv"
            && Math.Abs(t[0].Gobierna!.Distorsion - 0.000286) < 1e-12 && t[0].Cumple,
            $"{t[0].Gobierna?.Nombre} {t[0].Gobierna?.Distorsion}");
        Check("colapso: Q = 4 de J40 (el del sistema estructural), Өdiseño = Өreal·Q y el límite de la tabla 3.5 (0.02)",
            t[2].Factor == 4 && t[2].CeldaFactor == Hoja + "!J40" && t[3].Factor == 4 && Math.Abs(t[2].Entrepisos[1].Distorsion - 0.002772) < 1e-12
            && t[2].Entrepisos.All(e => e.Limite == 0.02) && Math.Abs(t[2].DesplazamientoDeDiseno(t[2].Entrepisos[^1]) - (4 * 8.61457)) < 1e-3,
            $"{t[2].Factor} {t[2].CeldaFactor} {t[2].Entrepisos[1].Distorsion}");
        var soloServicio = DesplazamientosDeHoja.Leer(calc, Hoja, new[] { new RangoCeldas(1, 2, 35, 10) });
        Check("con el rango de 2.3.6 (B1:J35) solo salen las de servicio",
            soloServicio.Select(x => x.Estado + " " + x.Direccion).SequenceEqual(new[] { "servicio X", "servicio Y" }));
        Check("una hoja sin esas tablas no da ninguna", DesplazamientosDeHoja.Leer(calc, "CORTANTE BASAL X").Count == 0);
    }

    // ------------------------------------------------------------------------------------ 2. la plantilla

    private static void LaPlantilla(string carpetaHojas, string carpeta)
    {
        var (p, sismo, _) = Memoria(carpetaHojas, carpeta, conModos: true);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var els = De(doc, "desplazamientos-els");
        var col = De(doc, "desplazamientos-colapso");
        var dEls = els.OfType<BloqueDibujo>().ToList();
        var dCol = col.OfType<BloqueDibujo>().ToList();
        Check("2.3.6 (ELS): la tabla de servicio y, después de su última parte, las figuras de servicio en X y en Y, y nada más",
            els.FindLastIndex(x => x is BloqueTabla or BloqueImagenCalculo) is var ue && ue >= 0 && dEls.Count == 2 && els.Count == ue + 3
            && els.Skip(ue + 1).All(x => x is BloqueDibujo { Hoja: Hoja }), Lista(els));
        Check("2.3.7 (colapso): la tabla de colapso y, después, las figuras de colapso en X y en Y, y nada más",
            col.FindLastIndex(x => x is BloqueTabla or BloqueImagenCalculo) is var uc && uc >= 0 && dCol.Count == 2 && col.Count == uc + 3
            && col.Skip(uc + 1).All(x => x is BloqueDibujo { Hoja: Hoja }), Lista(col));

        if (dEls.Count != 2 || dCol.Count != 2)
        {
            return;
        }

        var t = DesplazamientosDeHoja.Leer(LibroCalculo.Abrir(sismo), Hoja);
        var y = t[1];
        var gy = y.Gobierna!;
        var my = y.Entrepisos.MaxBy(e => e.Desplazamiento)!;
        Check("los pies de servicio con los valores de la hoja: distorsión máxima, su entrepiso, el límite y el desplazamiento máximo",
            dEls[0].Pie == "Desplazamientos de servicio en X: distorsión máxima 0.000286 en el entrepiso PB - 1er Niv (límite 0.002); desplazamiento máximo 3.56 mm en 4to Niv"
            && dEls[1].Pie == $"Desplazamientos de servicio en Y: distorsión máxima {Recortar(gy.Distorsion)} en el entrepiso {gy.Nombre} (límite 0.002); "
                              + $"desplazamiento máximo {my.Desplazamiento.ToString("0.00", Inv)} mm en {my.Nivel}",
            dEls[0].Pie + " || " + dEls[1].Pie);
        Check("los pies de colapso: la distorsión de diseño (Q·Өreal, Q = 4), el límite de la tabla 3.5 y el desplazamiento de diseño (∆real × Q)",
            dCol[0].Pie == "Desplazamientos para seguridad contra colapso en X: distorsión de diseño máxima 0.002772 (Q = 4) en el entrepiso PB - 1er Niv (límite 0.02); "
                           + $"desplazamiento máximo de diseño {(4 * 8.61457).ToString("0.00", Inv)} mm en 4to Niv"
            && dCol[1].Pie.StartsWith("Desplazamientos para seguridad contra colapso en Y: distorsión de diseño máxima 0.002836 (Q = 4) en el entrepiso PB - 1er Niv (límite 0.02)",
                StringComparison.Ordinal), dCol[0].Pie + " || " + dCol[1].Pie);
        // Ronda 23: «ese texto que subrayé quítalo en todas las capturas»: sin la nota «Dibujo de CadLink, no captura de ETABS…» debajo.
        Check("ronda 23: ninguna figura lleva nota debajo del pie (ni «Dibujo de CadLink, no captura de ETABS…»)",
            dEls.Concat(dCol).All(d => d.Figura.Notas.Count == 0), string.Join(" | ", dEls.Concat(dCol).SelectMany(d => d.Figura.Notas)));

        // La numeracion: los modos de 2.3.3 son 2.1 a 2.3; los desplazamientos siguen (2.4 a 2.7), en el orden del documento.
        var numeros = doc.Figuras.Select(f => f.Numero).ToList();
        Check("numeradas en el capítulo 2 después de los modos (2.1 a 2.3): servicio 2.4 y 2.5, colapso 2.6 y 2.7, en el índice de figuras",
            numeros.SequenceEqual(new[] { "2.1", "2.2", "2.3", "2.4", "2.5", "2.6", "2.7" })
            && dEls.Concat(dCol).Select(d => d.Numero).SequenceEqual(new[] { "2.4", "2.5", "2.6", "2.7" })
            && dEls.Concat(dCol).All(d => doc.Figuras.Contains(d)), string.Join(", ", numeros));
        Check("sin avisos de los desplazamientos", !doc.Avisos.Any(a => a.Contains("se mueve el edificio", StringComparison.Ordinal)), string.Join(" | ", doc.Avisos));

        foreach (var d in dEls.Concat(dCol))
        {
            LaEscena(d, d.Numero);
        }

        // La vista previa: los SVG con «Fig. 2.4 …» despues de la tabla de su seccion y antes del titulo que sigue; el indice de figuras.
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html, Encoding.UTF8);
        var pos = dEls.Concat(dCol).Select(d => html.IndexOf("<figure id=\"f-" + d.Numero + "\" class=\"dibujo-cadlink", StringComparison.Ordinal)).ToList();
        var tColapso = html.IndexOf("DESPLAZAMIENTOS (PREVENCIÓN COLAPSO)", pos[0] < 0 ? 0 : pos[0], StringComparison.Ordinal);
        Check("en la vista previa: las cuatro figuras como SVG, en orden, servicio antes del título de colapso y colapso después, con su pie",
            pos.All(x => x > 0) && pos.Zip(pos.Skip(1)).All(z => z.First < z.Second) && tColapso > pos[1] && tColapso < pos[2]
            && dEls.Concat(dCol).All(d => html.Contains("<figcaption>Fig. " + d.Numero + " " + d.Pie + "</figcaption>", StringComparison.Ordinal)),
            string.Join(" ", pos) + " colapso " + tColapso);

        // El Word: cuatro EMF de los desplazamientos que LectorEmf lee, con su titulo, al ancho de la hoja; los pies con SEQ Fig.
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        var lectores = Emfs(docx).Select(x => LectorEmf.Leer(x.Datos))
            .Where(x => x.Dibujos.Any(d => d.Tipo == "texto" && ((d.Cadena ?? "").StartsWith("Límite de servicio", StringComparison.Ordinal)
                                                                || (d.Cadena ?? "").StartsWith("Seguridad contra colapso", StringComparison.Ordinal)))).ToList();
        Check("en el Word: cuatro EMF de los desplazamientos, que LectorEmf lee completos, con su título, la imagen de la malla (ronda 26) y el perfil",
            lectores.Count == 4 && lectores.All(x => x.Bien && x.Dibujos.Count(d => d.Tipo == "imagen") == 1 && x.Dibujos.Count(d => d.Tipo == "polilinea") >= 5),
            string.Join("; ", lectores.SelectMany(x => x.Problemas).Take(4)) + " · " + lectores.Count);
        var dPies = dEls.Concat(dCol).Select(d => w.IndexOf(d.Pie, StringComparison.Ordinal)).ToList();
        Check("en el Word, sus pies en orden con SEQ Fig", w.Contains("SEQ Fig", StringComparison.Ordinal) && dPies.All(x => x > 0) && dPies.SequenceEqual(dPies.OrderBy(x => x)),
            string.Join(" ", dPies));

        var otra = armador.Armar(p);
        Check("rehacer la memoria sin cambios da las mismas figuras sin dibujarlas otra vez",
            De(otra, "desplazamientos-els").OfType<BloqueDibujo>().Zip(dEls).All(z => ReferenceEquals(z.First.Figura, z.Second.Figura))
            && De(otra, "desplazamientos-colapso").OfType<BloqueDibujo>().Count() == 2);

        var s = p.Secciones.First(x => x.Plantilla == "desplazamientos-els");
        s.Fuente!.Diagramas = false;
        Check("con la casilla «Con sus dibujos de CadLink» apagada en 2.3.6, 2.3.6 sale sin figuras y 2.3.7 con las suyas",
            !De(armador.Armar(p), "desplazamientos-els").OfType<BloqueDibujo>().Any() && De(armador.Armar(p), "desplazamientos-colapso").OfType<BloqueDibujo>().Count() == 2);
        s.Fuente.Diagramas = true;
    }

    /// <summary>Lo que lleva cada escena: el titulo, la estructura sin deformar debajo, la deformada en colores, la escala en mm, la triada y el perfil.</summary>
    private static void LaEscena(BloqueDibujo d, string cual)
    {
        var e = d.Figura.Escenas[0];
        var textos = e.Planas().OfType<Texto>().Select(t => t.Cadena).ToList();
        var barras = e.Planas().OfType<Linea>().Where(l => l.Capa == "barra").ToList();
        Check($"{cual}: el título del estado y la dirección y CUMPLE en verde",
            textos.Any(t => t.StartsWith(d.Pie.Contains("colapso", StringComparison.Ordinal) ? "Seguridad contra colapso (3.3.7.2)  ·  dirección " : "Límite de servicio (3.3.7.1)  ·  dirección ",
                StringComparison.Ordinal))
            && e.Planas().OfType<Texto>().Any(t => t.Cadena == "CUMPLE" && t.Color.G > t.Color.R),
            string.Join(" | ", textos.Take(4)));
        // Ronda 23: sin el renglon gris que explicaba la vista («Vista 3D como en ETABS (planta 225°, elevación 35°), deformada × 239; en gris, sin deformar.»).
        Check($"{cual}: ronda 23: sin el renglón gris de la vista y la amplificación; el renglón de la distorsión máxima sigue",
            !textos.Any(t => t.StartsWith("Vista 3D", StringComparison.Ordinal) || t.Contains("deformada × ", StringComparison.Ordinal))
            && textos.Any(t => t.StartsWith("Distorsión", StringComparison.Ordinal)), string.Join(" | ", textos.Take(4)));
        Check($"{cual}: la estructura sin deformar en gris debajo, las barras de la deformada de azul (la base) a naranja o rojo (arriba)",
            e.Planas().FindLastIndex(x => x.Capa == "sin-deformar") < e.Planas().FindIndex(x => x.Capa is "barra" or "losa" or "muro")
            && barras.Any(l => Cerca(l.Color, ModosEnTresD.ColorDe(0), 40)) && barras.Any(l => l.Color.R > 200 && l.Color.B < 80 && l.Color.G < 170));
        Check($"{cual}: la escala en mm (de 0 al máximo), la tríada X, Y, Z y el perfil de distorsiones con el límite a trazos",
            textos.Any(x => x.StartsWith("(mm", StringComparison.Ordinal)) && textos.Contains("0.00") && e.Planas().OfType<Texto>().Where(t => t.Capa == "ejes").Select(t => t.Cadena).SequenceEqual(new[] { "X", "Y", "Z" })
            && e.Planas().OfType<Linea>().Any(l => l.Capa == "limite" && l.Punteada) && e.Planas().OfType<Linea>().Count(l => l.Capa == "distorsion") >= 5
            && textos.Contains("Base") && textos.Contains("4to Niv"));
        Check($"{cual}: todo cabe en el lienzo", e.Planas().All(x => Puntos(x).All(q => q.X >= -0.5 && q.Y >= -0.5 && q.X <= e.Ancho + 0.5 && q.Y <= e.Alto + 0.5)));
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

    // ------------------------------------------------------------------------------------ 3. el edificio de prueba

    private static void Escribir(LibroCalculo l, string celda, string v)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);

        if (!l.Escribir(Hoja, f, c, v, out var error))
        {
            throw new InvalidOperationException($"{celda}: {error}");
        }
    }

    /// <summary>
    /// Tres entrepisos de 3.2 m (los del edificio de prueba) en las cuatro tablas, los demas sin altura: en servicio X el segundo pasa
    /// del limite (0.0025 > 0.002).
    /// </summary>
    internal static void EscribirDesplazamientos(string ruta)
    {
        var l = LibroCalculo.Abrir(ruta);
        var (u, d) = (new[] { 4.0, 12.0, 16.0 }, new[] { 4.0 / 3200, 8.0 / 3200, 4.0 / 3200 });

        foreach (var fila in new[] { 8, 23, 43, 57 })
        {
            for (var k = 0; k < 5; k++)
            {
                var r = (fila + k).ToString(Inv);
                var factor = fila is 8 or 43 ? 1.0 : 0.6;
                Escribir(l, "D" + r, k < 3 ? "3.2" : string.Empty);
                Escribir(l, "G" + r, k < 3 ? (u[k] * factor).ToString("R", Inv) : string.Empty);
                Escribir(l, "H" + r, k < 3 ? (d[k] * factor).ToString("R", Inv) : string.Empty);
            }
        }

        l.Guardar(ruta);
    }

    private static void ElEdificio(string carpetaHojas, string carpeta)
    {
        var (p, sismo, modos) = Memoria(carpetaHojas, carpeta, conModos: true);
        var l = PruebaModos.Abrir(modos!);
        var e = PruebaModos.Edificio.Generar(3, 2, 3, 6, 5, 3.2, 3, muros: false);
        PruebaModos.EscribirModelo(l, e);
        PruebaModos.EscribirTabla(l, 3);
        l.Calc.Guardar(modos!);
        EscribirDesplazamientos(sismo);

        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var dEls = De(doc, "desplazamientos-els").OfType<BloqueDibujo>().ToList();
        var dCol = De(doc, "desplazamientos-colapso").OfType<BloqueDibujo>().ToList();
        Check("el edificio de prueba (3 pisos de 3.2 m): dos figuras en 2.3.6 y dos en 2.3.7", dEls.Count == 2 && dCol.Count == 2,
            Lista(De(doc, "desplazamientos-els")));

        if (dEls.Count != 2 || dCol.Count != 2)
        {
            return;
        }

        Check("servicio en X: la distorsión del segundo entrepiso (0.0025) pasa del límite: el pie dice NO CUMPLE y el tramo sale en rojo",
            dEls[0].Pie == "Desplazamientos de servicio en X: distorsión máxima 0.0025 en el entrepiso PB - 1er Niv (límite 0.002); NO CUMPLE en 1 entrepiso; "
                           + "desplazamiento máximo 16.00 mm en 2do Niv"
            && dEls[0].Figura.Escenas[0].Planas().OfType<Linea>().Any(x => x.Capa == "distorsion" && x.Color.R > 180 && x.Color.G < 80)
            && dEls[0].Figura.Escenas[0].Planas().OfType<Texto>().Any(t => t.Cadena == "NO CUMPLE" && t.Color.R > 180), dEls[0].Pie);
        Check("colapso en X: Q = 4, distorsión de diseño 0.01 (límite 0.02) y desplazamiento de diseño 64 mm",
            dCol[0].Pie == "Desplazamientos para seguridad contra colapso en X: distorsión de diseño máxima 0.01 (Q = 4) en el entrepiso PB - 1er Niv (límite 0.02); "
                           + "desplazamiento máximo de diseño 64.00 mm en 2do Niv", dCol[0].Pie);

        // El corrimiento: en la vista de ETABS (225°) una traslacion en X va a la derecha cos 45° por unidad. El nivel de arriba
        // (16 mm, el que mas se mueve del estado) se dibuja a la amplificacion de los modos: max(10 % de H, 6 % del lado mayor de la planta).
        var esc = dEls[0].Figura.Escenas[0];
        var sin = esc.Planas().Where(x => x.Capa == "sin-deformar").SelectMany(Puntos).ToList();
        var def = esc.Planas().Where(x => x.Capa is "barra" or "losa").SelectMany(Puntos).ToList();
        var a = 225 * Math.PI / 180;
        var ancho = e.Nudos.Max(n => (n.X * -Math.Sin(a)) + (n.Y * Math.Cos(a))) - e.Nudos.Min(n => (n.X * -Math.Sin(a)) + (n.Y * Math.Cos(a)));
        var k0 = (sin.Max(q => q.X) - sin.Min(q => q.X)) / ancho;
        var amp = Math.Max(ModosEnTresD.Amplificacion * e.Nudos.Max(n => n.Z), ModosEnTresD.AmplificacionEnPlanta * Math.Max(e.Nudos.Max(n => n.X), e.Nudos.Max(n => n.Y)));
        var esperado = amp * Math.Cos(Math.PI / 4) * k0;
        var corrimiento = def.Max(q => q.X) - sin.Max(q => q.X);
        Check($"la deformada de servicio en X se corre lo que toca: el nivel de arriba a la amplificación de los modos ({esperado:0.0} px; sale {corrimiento:0.0} px)",
            Math.Abs(corrimiento - esperado) < (0.03 * esperado) + 0.5, $"{corrimiento} {esperado}");
        var defY = dEls[1].Figura.Escenas[0].Planas().Where(x => x.Capa is "barra" or "losa").SelectMany(Puntos).ToList();
        var sinY = dEls[1].Figura.Escenas[0].Planas().Where(x => x.Capa == "sin-deformar").SelectMany(Puntos).ToList();
        Check("en Y (60 % de lo de X, la misma amplificación del estado) la deformada va a la izquierda y menos",
            sinY.Min(q => q.X) - defY.Min(q => q.X) is var cy && Math.Abs(cy - (0.6 * esperado)) < (0.05 * esperado) + 0.5, $"{sinY.Min(q => q.X) - defY.Min(q => q.X):0.0}");
        var barras = esc.Planas().OfType<Linea>().Where(x => x.Capa == "barra").ToList();
        var abajo = barras.Where(x => Math.Max(x.A.Y, x.B.Y) >= barras.Max(z => Math.Max(z.A.Y, z.B.Y)) - 3).ToList();
        Check("la base no se mueve (azul) y lo más rojo está arriba",
            abajo.Count > 0 && abajo.All(x => x.Color.B > x.Color.R)
            && barras.Where(x => Cerca(x.Color, ModosEnTresD.ColorDe(1), 30)).Average(x => x.A.Y) < barras.Where(x => x.Color.B > x.Color.R).Average(x => x.A.Y) - 40);
        var interp = DesplazamientosEnTresD.Interpolar(new[] { 0, 3.2, 6.4, 9.6 }, new[] { 0, 4.0, 12, 16 }, 4.8);
        Check("entre niveles se interpola por la elevación (a 4.8 m, 8 mm) y arriba del último se queda el suyo",
            Math.Abs(interp - 8) < 1e-12 && DesplazamientosEnTresD.Interpolar(new[] { 0, 3.2 }, new[] { 0, 4.0 }, 5) == 4);
    }

    // ------------------------------------------------------------------------------------ 4. sin modelo

    private static void SinModelo(string carpetaHojas, string carpeta)
    {
        var (p, sismo, _) = Memoria(carpetaHojas, carpeta, conModos: false);
        var armador = new ArmadorMemoria(carpeta);
        var doc = armador.Armar(p);
        var d = De(doc, "desplazamientos-els").OfType<BloqueDibujo>().Concat(De(doc, "desplazamientos-colapso").OfType<BloqueDibujo>()).ToList();
        // Ronda 23: sin nota debajo de la figura; que es una caja lo dice un aviso de la vista previa.
        Check("sin el libro de los modos: las cuatro figuras con una caja de 2 × 2 claros con la planta de IRREGULARIDADES (21.9 × 16.57 m), sin nota; un aviso lo dice",
            d.Count == 4 && d.All(x => x.Figura.Notas.Count == 0)
            && doc.Avisos.Any(a => a.Contains("una caja de 2 × 2 claros con la planta de IRREGULARIDADES (L = 21.9 m en X, A = 16.57 m en Y", StringComparison.Ordinal))
            && d[0].Figura.Escenas[0].Planas().OfType<Poligono>().Count(x => x.Capa == "losa") == 5 * 4, string.Join(" | ", doc.Avisos));

        var l = LibroCalculo.Abrir(sismo);
        l.Escribir("IRREGULARIDADES", 6, 4, string.Empty, out _);
        l.Escribir("IRREGULARIDADES", 7, 4, string.Empty, out _);
        l.Escribir("IRREGULARIDADES", 5, 4, string.Empty, out _);
        l.Guardar(sismo);
        var doc2 = armador.Armar(p);
        Check("sin modelo ni planta: ninguna figura de los desplazamientos y un aviso dice por qué",
            !De(doc2, "desplazamientos-els").OfType<BloqueDibujo>().Any() && !De(doc2, "desplazamientos-colapso").OfType<BloqueDibujo>().Any()
            && doc2.Avisos.Any(a => a.Contains("no se dibuja cómo se mueve el edificio", StringComparison.Ordinal) && a.Contains("Extraer Modos", StringComparison.Ordinal)),
            string.Join(" | ", doc2.Avisos));
    }

    // ------------------------------------------------------------------------------------ 5. el cortante basal en el recuadro

    /// <summary>
    /// La auditoria del cortante basal (ronda 21): N79 de la hoja solo compara VOX con los minimos de a(0); con VOX = 120 t (menos que
    /// 0.7·a(Te0)·WT/(Q'Rρ) = 149 t) la hoja dice CUMPLE en N79 y «Se deben incrementar…» en A65. El recuadro de CadLink (los pasos del
    /// analisis) ya no lo cuenta como cumple.
    /// </summary>
    private static void ElCortante(string plantilla, string salida)
    {
        var copia = Path.Combine(salida, "cortante.xlsm");
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var er = formato.Hoja("ESPECTRO (ER) MOC 2015")!;
        var antes = SismoDeHoja.Leer(calc, formato, er, null)!.Cortantes.First(c => c.Direccion == "X");
        Check("con los datos de la plantilla el cortante en X cumple (215.3 t contra 149.3 t y 71.3 t)",
            antes.Estado == "CUMPLE" && antes.Relacion is < 1 && antes.Minimos.Count == 3, $"{antes.Estado} {antes.Relacion}");
        calc.Escribir("BASE REACTION ETABS", 2, 4, "120", out _);
        var x = SismoDeHoja.Leer(calc, formato, er, null)!.Cortantes.First(c => c.Direccion == "X");
        LibroConFormato.Referencia("N79", out var f, out var c);
        Check("con VOX = 120 t: N79 de la hoja sigue diciendo CUMPLE, pero CadLink dice NO CUMPLE (no llega a 0.7·a(Te0)·WT/(Q'Rρ)) y explica el factor",
            calc.Valor("CORTANTE BASAL X", f, c) as string == "CUMPLE" && x.Estado == "NO CUMPLE" && x.Relacion is > 1.2 and < 1.3
            && x.Conclusiones.Any(t => t.StartsWith("MDOC 2015, 3.3.6.3 (p. 88) en X: V0/WT = 120.00 t / 964.42 t = 0.1244, menor que 0.7·a(Te0,β)/[Q′(Te0)·R(Te0)·ρ] = 0.1548", StringComparison.Ordinal)
                                       && t.Contains("por 1.244", StringComparison.Ordinal)), $"{x.Estado} {x.Relacion} | " + string.Join(" | ", x.Conclusiones));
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

    /// <summary>«dotnet run -- desplazamientos-demo [CARPETA]»: los SVG de cada figura, la vista previa y el Word, de la plantilla, del edificio y sin modelo.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        foreach (var cual in new[] { "plantilla", "edificio", "caja" })
        {
            var dir = Path.Combine(carpeta, cual);
            var (p, sismo, modos) = Memoria(carpetaHojas, dir, conModos: cual != "caja");

            if (cual == "edificio")
            {
                var l = PruebaModos.Abrir(modos!);
                PruebaModos.EscribirModelo(l, PruebaModos.Edificio.Generar(3, 2, 3, 6, 5, 3.2, 3, muros: false));
                PruebaModos.EscribirTabla(l, 3);
                l.Calc.Guardar(modos!);
                EscribirDesplazamientos(sismo);
            }

            var doc = new ArmadorMemoria(dir).Armar(p);
            var n = 0;

            foreach (var d in De(doc, "desplazamientos-els").OfType<BloqueDibujo>().Concat(De(doc, "desplazamientos-colapso").OfType<BloqueDibujo>()))
            {
                File.WriteAllText(Path.Combine(carpeta, $"{cual}-{++n}.svg"), SvgDeEscena.Escribir(d.Figura.Escenas[0]));
                File.WriteAllBytes(Path.Combine(carpeta, $"{cual}-{n}.emf"), DibujosDeLaMemoria.Emf(d, DibujosDeLaMemoria.Disposicion(d.Figura, GeneradorWord.AnchoUtilPt())));
                Console.WriteLine($"  {cual} Fig. {d.Numero}: {d.Pie}");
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
}
