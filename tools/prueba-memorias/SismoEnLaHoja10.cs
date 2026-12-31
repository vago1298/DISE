using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [25] LA VISTA DEL LIBRO DE SISMO: LOS DATOS DEL ESPECTRO EN SUS APARTADOS, SIN LAS IMAGENES DE LA NORMA,
//       E IRREGULARIDADES CON CADA CONDICION A LO ALTO DE SUS PISOS
//
//  Con «1. ANALISIS SISMICO DINAMICO.xlsm» (que no se cambia: su SHA-256 antes y despues):
//    - ESPECTRO (ER) y (EPR): cada dato en su renglon, con su nombre, su unidad y su apartado
//      (FormularioDeEspectro), en el orden en que se usan; la a0r de PRODISIS, la Tr y las crujias (fuera del
//      area de impresion) se escriben; las crujias mueven ρx y ρy (con el recalculo); en EPR lo que sale de ER
//      lo dice;
//    - las imagenes de tablas y textos de la norma (ImagenesDeLaApp) no salen en la app; la captura de PRODISIS
//      si, sola y en «Sitio y suelo»; la lista corresponde al libro (cada forma existe y es la imagen que dice);
//      en Excel y en la memoria siguen (DibujosDeHoja da las mismas figuras);
//    - IRREGULARIDADES: el texto de una celda combinada sale una vez (aunque una macro lo haya escrito en todo
//      el rango); cada condicion por nivel es una tabla con el texto a la izquierda, a lo alto de sus pisos, y
//      la revision a la derecha; con libros armados aqui de 1, 3, 5, 7, 12 y 15 pisos;
//    - las demas hojas de todos los libros: las tablas con texto a la izquierda solo en IRREGULARIDADES, los
//      apartados del formulario solo en las hojas de espectro, ninguna celda tapada por una combinada;
//    - las fracciones como Excel («# ?/?» → «1/2»);
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static partial class PruebaSismo10
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string HojaER = "ESPECTRO (ER) MOC 2015";
    private const string HojaEPR = "ESPECTRO (EPR) MOC 2015 ";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static IEnumerable<object> Partes(AppDeHoja app) => app.Bloques.SelectMany(b => b.Partes);

    private static (BloqueApp Bloque, RenglonApp Renglon)? Renglon(AppDeHoja app, int fila, int columna)
    {
        foreach (var b in app.Bloques)
        {
            foreach (var r in b.Partes.OfType<RenglonApp>())
            {
                if (r.Valores.Any(v => v.Fila == fila && v.Columna == columna))
                {
                    return (b, r);
                }
            }
        }

        return null;
    }

    public static void Todo(string hojas, Action<string, bool, string> check)
    {
        _check = check;
        var ruta = Path.Combine(hojas, LibroSismo);
        var antes = Hash(ruta);
        var calc = LibroCalculo.Abrir(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        var botones = BotonesMacro.Leer(ruta);
        AppDeHoja App(string hoja) => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, botones.GetValueOrDefault(hoja));

        Espectro(App(HojaER), App(HojaEPR));
        Crujias(calc, App);
        Sobrantes(calc, App);
        Imagenes(ruta, formato, App);
        Irregularidades(calc, formato, App);
        PisosSimulados();
        DemasHojas(hojas);
        Fracciones();

        Check("[25] el libro de sismo es el mismo byte por byte (SHA-256 antes y después)", Hash(ruta) == antes, antes[..12] + " → " + Hash(ruta)[..12]);
    }

    // ------------------------------------------------------------------ ESPECTRO (ER) y (EPR)

    // (apartado, celda, lo que dice el nombre, unidad o null): en el orden de la pagina.
    private static readonly (string Apartado, string Celda, string Nombre, string? Unidad)[] EsperadoER =
    {
        ("Sitio y suelo", "C5", "Zona Sísmica", null),
        ("Sitio y suelo", "V8", "Aceleración máxima en roca de PRODISIS, a0r", "cm/s²"),
        ("Sitio y suelo", "Q11", "Periodo de retorno de PRODISIS, Tr", "años"),
        ("Sitio y suelo", "C7", "Aceleración máxima en roca que usa la hoja, a0r", null),
        ("Sitio y suelo", "T4", "Datos del suelo", null),
        ("Sitio y suelo", "R6", "Velocidad de ondas de cortante del depósito, Vs", "m/s"),
        ("Sitio y suelo", "S6", "Espesor del depósito, Hs", "m"),
        ("Sitio y suelo", "T6", "Periodo del depósito (4·Hs/Vs), Ts", "s"),
        ("Sitio y suelo", "R7", "Tipo de terreno por Vs y Hs", null),
        ("Sitio y suelo", "C6", "Tipo de suelo", null),
        ("Sitio y suelo", "C10", "Periodo dominante del terreno, Ts", "s"),
        ("Tipo de estructura y comportamiento", "C4", "Tipo de Estructura", null),
        ("Tipo de estructura y comportamiento", "C11", "Factor de importancia estructural, FIE", null),
        ("Tipo de estructura y comportamiento", "Q4", "Amortiguamiento", null),
        ("Tipo de estructura y comportamiento", "Q5", "Factor de comportamiento sísmico en X, QX", null),
        ("Tipo de estructura y comportamiento", "Q6", "Factor de comportamiento sísmico en Y, QY", null),
        ("Tipo de estructura y comportamiento", "Q7", "Sobrerresistencia índice, Ro", null),
        ("Tipo de estructura y comportamiento", "Q10", "Factor correctivo por irregularidad (α), a", null),
        ("Factor por redundancia ρ (3.3.1.4)", "V9", "Crujias X", null),
        ("Factor por redundancia ρ (3.3.1.4)", "V10", "Crujias Y", null),
        ("Factor por redundancia ρ (3.3.1.4)", "AK12", "ρ máx (3.3.1.4)", null),
        ("Factor por redundancia ρ (3.3.1.4)", "Q8", "Factor por redundancia en X, ρx", null),
        ("Factor por redundancia ρ (3.3.1.4)", "Q9", "Factor por redundancia en Y, ρy", null),
        ("Parámetros del espectro", "C8", "Aceleración máxima del terreno, a0", null),
        ("Parámetros del espectro", "C9", "Ordenada de la meseta del espectro, C", null),
        ("Parámetros del espectro", "S8", "¿Se aplica el factor Acd?, ACD", null),
        ("Coeficientes para el análisis estático", "Q12", "Coeficiente para análisis estático (X)", null),
        ("Coeficientes para el análisis estático", "C12", "Coeficiente para análisis estático (Y)", null),
    };

    private static (int Fila, int Columna) Ref(string a1)
    {
        var m = Regex.Match(a1, @"^([A-Z]+)(\d+)$");
        var c = m.Groups[1].Value.Aggregate(0, (n, ch) => n * 26 + ch - 'A' + 1);
        return (int.Parse(m.Groups[2].Value, Inv), c);
    }

    private static void Espectro(AppDeHoja er, AppDeHoja epr)
    {
        // Ronda 18: los coeficientes para el analisis estatico primero, justo arriba de la grafica del espectro (que va en su apartado).
        var apartados = new[] { "Coeficientes para el análisis estático", "Sitio y suelo", "Tipo de estructura y comportamiento", "Factor por redundancia ρ (3.3.1.4)", "Parámetros del espectro" };
        var titulos = er.Bloques.Select(b => b.Titulo ?? string.Empty).ToList();
        var k = er.Bloques.ToList().FindIndex(b => b.Partes.OfType<SismoApp>().Any());
        Check("ER: después del recuadro sísmico van los cinco apartados de los datos: los coeficientes (con la gráfica) y luego en el orden en que se usan",
            k >= 0 && titulos.Skip(k + 1).Take(5).SequenceEqual(apartados), string.Join(" | ", titulos));
        Check("ER: el apartado del recuadro (sin su título «VALORES QUE MODIFICAN EL ESPECTRO» desde la ronda 18) ya no lleva los renglones pegados de antes (solo el recuadro)",
            k >= 0 && er.Bloques[k].Partes.All(p => p is SismoApp), string.Join(", ", er.Bloques[Math.Max(0, k)].Partes.Select(p => p.GetType().Name)));

        var orden = new List<string>();
        var mal = new List<string>();

        foreach (var (ap, celda, nombre, unidad) in EsperadoER)
        {
            var (f, c) = Ref(celda);

            if (Renglon(er, f, c) is not { } x)
            {
                mal.Add(celda + ": no está");
                continue;
            }

            orden.Add(celda);

            if (x.Bloque.Titulo != ap || x.Renglon.Etiqueta != nombre || x.Renglon.Valores.Count != 1 || (unidad is not null && x.Renglon.Unidad != unidad))
            {
                mal.Add($"{celda}: «{x.Renglon.Etiqueta}» en «{x.Bloque.Titulo}» con {x.Renglon.Valores.Count} valores, unidad {x.Renglon.Unidad}");
            }
        }

        Check($"ER: los {EsperadoER.Length} datos de la hoja, cada uno en su renglón (un valor), con su nombre completo, su unidad y su apartado",
            mal.Count == 0, string.Join("; ", mal));
        var enLaPagina = er.Bloques.SelectMany(b => b.Partes.OfType<RenglonApp>()).SelectMany(r => r.Valores)
            .Select(v => LibroConFormato.NombreColumna(v.Columna) + v.Fila.ToString(Inv)).Where(orden.Contains).ToList();
        // Los coeficientes van primero (ronda 18: justo arriba de la grafica); los demas, en el orden de la lista.
        var enOrden = EsperadoER.Where(e => e.Apartado == apartados[0]).Concat(EsperadoER.Where(e => e.Apartado != apartados[0])).Select(e => e.Celda);
        Check("ER: y en el orden de la lista (coeficientes; zona, a0r de PRODISIS, Tr, a0r de la hoja, datos del suelo, tipo de terreno, Ts; tipo de estructura... ρ; a0, c)",
            enLaPagina.SequenceEqual(enOrden), string.Join(",", enLaPagina));
        Check("ER: cada renglón del formulario lleva su nota (de dónde sale o qué es), salvo Vs, Hs y el periodo del depósito",
            EsperadoER.Where(e => e.Celda is not ("R6" or "S6" or "T6")).All(e => Renglon(er, Ref(e.Celda).Fila, Ref(e.Celda).Columna)?.Renglon.Nota is { Length: > 10 }));

        // Los que se escriben (los de la lista de la hoja, la a0r de PRODISIS, la Tr y las crujias) y los que no.
        bool EsDato(AppDeHoja app, string celda) => Renglon(app, Ref(celda).Fila, Ref(celda).Columna)?.Renglon.Valores[0].EsDato == true;
        var datos = new[] { "C4", "C5", "C6", "C10", "T4", "R6", "S6", "S8", "V8", "Q11", "V9", "V10" };
        Check("ER: se escriben la zona, el terreno, el tipo de estructura, Ts, los datos del suelo, ACD, la a0r de PRODISIS (V8), la Tr (Q11) y las crujías (V9 y V10)",
            datos.All(d => EsDato(er, d)), string.Join(",", datos.Where(d => !EsDato(er, d))));
        Check("ER: los resultados (a0r de la hoja, a0, c, Q, Ro, ρ, α, ρ máx, coeficientes) no se escriben",
            EsperadoER.Select(e => e.Celda).Except(datos).All(d => !EsDato(er, d)));
        Check("ER: el texto del renglón de la zona ya no lleva los rótulos de la derecha («Vs: · Hs: · Ts:»)",
            Partes(er).OfType<RenglonApp>().All(r => r.Nota?.Contains("Vs: · Hs:", StringComparison.Ordinal) != true && r.Entre is null));

        // EPR: lo mismo que sale de ER lo dice; no hay crujias (su ρ sale de ER).
        var titulosEpr = epr.Bloques.Select(b => b.Titulo ?? string.Empty).ToList();
        Check("EPR: los mismos cinco apartados", apartados.All(titulosEpr.Contains), string.Join(" | ", titulosEpr));
        Check("EPR: sin crujías ni ρ máx (no están en la hoja: su ρ sale de ER)", Renglon(epr, 9, 22) is null && Renglon(epr, 12, 37) is null);
        Check("EPR: ρx y la zona dicen que salen de ESPECTRO (ER) MOC 2015 (se cambian ahí)",
            Renglon(epr, 8, 17)?.Renglon.Nota?.StartsWith("Sale de «ESPECTRO (ER) MOC 2015»", StringComparison.Ordinal) == true
            && Renglon(epr, 5, 3)?.Renglon.Nota?.StartsWith("Sale de «ESPECTRO (ER) MOC 2015»", StringComparison.Ordinal) == true);
        Check("EPR: su a0r de PRODISIS (V8 = 190.25) y su Tr (Q11 = 200) se escriben",
            Renglon(epr, 8, 22)?.Renglon.Valores[0] is { EsDato: true, Crudo: "190.25" } && Renglon(epr, 11, 17)?.Renglon.Valores[0] is { EsDato: true, Crudo: "200" });

        // La ficha del recuadro ya no repite los parametros que ahora salen en la hoja.
        var html = GeneradorApp.Html(er, "sismo", new[] { HojaER }, false);
        Check("ER: la ficha del recuadro sísmico ya no pinta los grupos de parámetros (salen abajo, en la hoja); su estado sigue con los 22 para la gráfica",
            !html.Contains("grupo('Comportamiento'", StringComparison.Ordinal) && !html.Contains("sz-q", StringComparison.Ordinal) && er.Sismo?.Parametros.Count == 22,
            $"{er.Sismo?.Parametros.Count} parámetros");
        Check("ER: la página lleva cada dato con su id (V8, V9, V10 y AK12, fuera del área de impresión, también)",
            new[] { "v8_22", "v9_22", "v10_22", "v12_37" }.All(id => html.Contains("id=\"" + id + "\"", StringComparison.Ordinal)),
            string.Join(",", new[] { "v8_22", "v9_22", "v10_22", "v12_37" }.Where(id => !html.Contains("id=\"" + id + "\"", StringComparison.Ordinal))));
    }

    /// <summary>
    /// Ronda 18: lo que quedaba de la hoja sin ser nada no sale. El «Tipo de suelo» sin valor (su lista vacia) sale en su renglon del
    /// formulario, con su lista, y no suelto con sus cajas vacias abajo de la grafica; B17 (la caja vacia bajo Ta en «Parámetros sísmicos
    /// del MOC 2015», que solo nombra la formula de A20) no sale.
    /// </summary>
    private static void Sobrantes(LibroCalculo calc, Func<string, AppDeHoja> app)
    {
        static bool Vacia(object? x) => x is null || x is CampoApp { EsDato: true, Texto: "" };
        var er = app(HojaER);
        var tabla = er.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault(t => t.Encabezados.Contains("Ta (s):"));
        Check("«Parámetros sísmicos del MOC 2015»: un solo renglón (Ta, Tb, Tc, k, r, Fsit, Fres), sin la caja vacía de B17 debajo de Ta",
            tabla is { Filas.Count: 1 } && !er.Celdas.Any(c => c.Fila == 17 && c.Columna == 2) && !tabla.Filas.Any(f => f.All(Vacia)),
            tabla is null ? "sin la tabla" : tabla.Filas.Count + " renglones");

        calc.Escribir(HojaER, 6, 3, "", out _);
        var sinSuelo = app(HojaER);
        var conRotulo = sinSuelo.Bloques.SelectMany(b => b.Partes.OfType<RenglonApp>().Select(r => (b.Titulo, r)))
            .Where(x => x.r.Etiqueta.Contains("Tipo de suelo", StringComparison.OrdinalIgnoreCase)).ToList();
        Check("sin tipo de suelo (C6 vacío): un solo renglón «Tipo de suelo», el del formulario (en «Sitio y suelo», con su lista vacía), y ningún renglón de cajas vacías",
            conRotulo is [{ Titulo: "Sitio y suelo", r: { Fila: 6 } suelo }] && suelo.Valores is [{ Columna: 3, EsDato: true, Opciones.Count: 3 }]
            && !sinSuelo.Bloques.SelectMany(b => b.Partes.OfType<RenglonApp>()).Any(r => r.Valores.Count > 0 && r.Valores.All(v => Vacia(v)) && r != suelo),
            string.Join(" | ", conRotulo.Select(x => $"{x.Titulo}: {x.r.Etiqueta} ({x.r.Valores.Count})")));
        calc.Escribir(HojaER, 6, 3, "I", out _);
    }

    private static void Crujias(LibroCalculo calc, Func<string, AppDeHoja> app)
    {
        string Valor(AppDeHoja a, int f, int c) => Renglon(a, f, c)?.Renglon.Valores[0].Texto ?? "?";
        var antes = app(HojaER);
        var (rx, ry) = (Valor(antes, 8, 17), Valor(antes, 9, 17));
        calc.Escribir(HojaER, 9, 22, "1", out _);
        calc.Escribir(HojaER, 10, 22, "1", out _);
        var una = app(HojaER);
        Check("las crujías mueven ρ: con una crujía en X y en Y (V9 = V10 = 1), ρx y ρy pasan de 1 a 0.8 (3.3.1.4), con el recálculo",
            rx == "1" && ry == "1" && Valor(una, 8, 17) == "0.8" && Valor(una, 9, 17) == "0.8", $"{rx}/{ry} → {Valor(una, 8, 17)}/{Valor(una, 9, 17)}");
        Check("y la firma de la página es la misma (solo cambian los valores: GeneradorApp.Valores los manda)",
            una.Firma == antes.Firma && GeneradorApp.Valores(una).Contains("v8_17", StringComparison.Ordinal));
        calc.Escribir(HojaER, 9, 22, "3", out _);
        var tres = app(HojaER);
        Check("con tres crujías en X, ρx queda en el máximo que deja IRREGULARIDADES (ρ máx = 1: las condiciones 10 u 11 no cumplen)",
            Valor(tres, 8, 17) == Valor(tres, 12, 37) && Valor(tres, 12, 37) == "1", $"ρx {Valor(tres, 8, 17)}, máx {Valor(tres, 12, 37)}");
        calc.Escribir(HojaER, 9, 22, "2", out _);
        calc.Escribir(HojaER, 10, 22, "4", out _);
        Check("y de regreso a 2 y 4, ρx y ρy vuelven a 1", Valor(app(HojaER), 8, 17) == "1" && Valor(app(HojaER), 9, 17) == "1");
    }

    // ------------------------------------------------------------------ las imagenes

    /// <summary>Por hoja: el nombre de cada forma de su dibujo y el archivo de su imagen (xl/media), leidos del libro.</summary>
    private static Dictionary<string, Dictionary<string, string?>> FormasDelLibro(string ruta)
    {
        XNamespace x = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace p = "http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var zip = ZipFile.OpenRead(ruta);
        XDocument Xml(string parte) => XDocument.Load(zip.GetEntry(parte)!.Open());
        Dictionary<string, string> Rels(string parte)
        {
            var rel = Path.GetDirectoryName(parte)!.Replace('\\', '/') + "/_rels/" + Path.GetFileName(parte) + ".rels";
            return zip.GetEntry(rel) is null ? new() : Xml(rel).Root!.Elements(p + "Relationship").ToDictionary(e => (string)e.Attribute("Id")!, e => (string)e.Attribute("Target")!);
        }

        var res = new Dictionary<string, Dictionary<string, string?>>(StringComparer.Ordinal);
        var libro = Rels("xl/workbook.xml");

        foreach (var hoja in Xml("xl/workbook.xml").Root!.Element(s + "sheets")!.Elements(s + "sheet"))
        {
            var parte = "xl/" + libro[(string)hoja.Attribute(r + "id")!];
            var formas = new Dictionary<string, string?>(StringComparer.Ordinal);

            foreach (var t in Rels(parte).Values.Where(v => v.Contains("drawings/", StringComparison.Ordinal)))
            {
                var dib = "xl/drawings/" + Path.GetFileName(t);
                var rd = Rels(dib);

                foreach (var ancla in Xml(dib).Root!.Elements())
                {
                    var arriba = ancla.Elements().FirstOrDefault(e => e.Name.LocalName is "pic" or "sp" or "grpSp" or "graphicFrame" or "cxnSp");
                    var nombre = (string?)arriba?.Descendants().FirstOrDefault(e => e.Name.LocalName == "cNvPr")?.Attribute("name");
                    var blip = (string?)arriba?.Descendants(a + "blip").FirstOrDefault()?.Attribute(r + "embed");

                    if (nombre is not null)
                    {
                        formas[nombre] = blip is not null && rd.TryGetValue(blip, out var m) ? Path.GetFileName(m) : null;
                    }
                }
            }

            res[(string)hoja.Attribute("name")!] = formas;
        }

        return res;
    }

    private static IEnumerable<string> NombresEnLaApp(AppDeHoja app) => app.Dibujos.SelectMany(d => d.Figura.Dibujos).Select(d => d.Nombre);

    private static void Imagenes(string ruta, LibroConFormato formato, Func<string, AppDeHoja> app)
    {
        var formas = FormasDelLibro(ruta);
        var lista = ImagenesDeLaApp.Todas.Where(x => LibroSismo.StartsWith(x.Libro, StringComparison.Ordinal)).ToList();
        var faltan = lista.Where(x => !formas.Any(h => h.Key.Trim() == x.Hoja && h.Value.TryGetValue(x.Nombre, out var m) && m == x.Medio)).ToList();
        Check($"la lista de imágenes que no salen corresponde al libro: las {lista.Count} formas existen en su hoja con ese nombre y son la imagen que dice (xl/media)",
            faltan.Count == 0, string.Join("; ", faltan.Select(x => x.Hoja + " · " + x.Nombre)));

        var er = app(HojaER);
        // Ronda 15: tampoco la captura de PRODISIS (Imagen 10), que antes salia sola en «Sitio y suelo». El usuario: «lo que no debe
        // estar es la captura de pantalla de PRODISIS que viene del Excel»; la respuesta en roca la calcula CadLink con PRODISIS.
        Check("ER: ninguna de sus 8 imágenes sale en la vista, tampoco la captura de PRODISIS del Excel (Imagen 10)",
            !er.Dibujos.Any(), string.Join(", ", NombresEnLaApp(er)));
        Check("ER: sin la captura, no queda ninguna tarjeta vacía (ni la del título ni «Sitio y suelo»)",
            er.Bloques.All(b => b.Partes.Count > 0 || b.Botones.Count > 0) && er.Bloques.Any(b => b.Titulo == "Sitio y suelo"));
        Check("ER: sin la imagen chica del mapa de México (Imagen 3); el mapa interactivo del recuadro sigue", !NombresEnLaApp(er).Contains("Imagen 3") && er.Sismo is not null);
        var epr = app(HojaEPR);
        Check("EPR: ninguna de sus 7 imágenes (textos y tablas de la norma y el mapa chico)", !epr.Dibujos.Any(), string.Join(", ", NombresEnLaApp(epr)));

        var mt = app("MOMENTOS TORSIONANTES DINAMICO");
        Check("MOMENTOS TORSIONANTES: sin la diapositiva con el texto de la norma (Imagen 4); la ecuación de Mo sigue",
            !NombresEnLaApp(mt).Contains("Imagen 4") && NombresEnLaApp(mt).Contains("CuadroTexto 3"), string.Join(", ", NombresEnLaApp(mt)));
        var ci = app("CONDICIONES DE IRREGULARIDAD");
        Check("CONDICIONES DE IRREGULARIDAD: sin las 10 tablas de la NTC 2023 (la página pasa de unos 2 MB a menos de 200 KB)",
            !ci.Dibujos.Any() && GeneradorApp.Html(ci, "sismo", new[] { ci.Hoja }, false).Length < 200_000, string.Join(", ", NombresEnLaApp(ci)));
        var ct = app("CÁLCULO DE TORSIÓN");
        Check("CÁLCULO DE TORSIÓN: sin la diapositiva (Imagen 1); las 4 capturas de ETABS siguen",
            !NombresEnLaApp(ct).Contains("Imagen 1") && new[] { "Imagen 2", "Imagen 4", "Imagen 5", "Imagen 6" }.All(NombresEnLaApp(ct).Contains), string.Join(", ", NombresEnLaApp(ct)));
        Check("SEGUNDO ORDEN y ESPECTRO NTC 2023 siguen con sus imágenes (una captura de ETABS; los valores del sitio)",
            NombresEnLaApp(app("SEGUNDO ORDEN")).Contains("Imagen 1") && NombresEnLaApp(app("ESPECTRO NTC 2023")).Count() == 2);

        // En Excel y en la memoria no cambia nada: el dibujo de la hoja (el que usan la vista como hoja y la memoria) las trae todas.
        var todas = DibujosDeHoja.Leer(formato, HojaER).Figuras.SelectMany(f => f.Dibujos).Select(d => d.Nombre).ToList();
        Check("en la memoria y en la vista como hoja siguen todas: el dibujo de ER (DibujosDeHoja) trae sus 8 imágenes",
            new[] { "Imagen 3", "Grupo 5", "Imagen 6", "Imagen 8", "Imagen 9", "Imagen 11", "Imagen 7", "Imagen 10" }.All(todas.Contains), string.Join(", ", todas));
        Check("la lista reconoce la copia del proyecto («1. ANALISIS SISMICO DINAMICO (2).xlsm») y el nombre de EPR con su espacio al final",
            ImagenesDeLaApp.NoSale("1. ANALISIS SISMICO DINAMICO (2).xlsm", HojaEPR, "Imagen 9") && !ImagenesDeLaApp.NoSale("Otro libro.xlsm", HojaER, "Imagen 9"));
    }

    // ------------------------------------------------------------------ IRREGULARIDADES

    private static void Irregularidades(LibroCalculo calc, LibroConFormato formato, Func<string, AppDeHoja> app)
    {
        // Lo que deja una macro que escribe en todo el rango combinado B2:G2 (el interprete pone el texto en cada celda).
        const string Capitulo = "CAPITULO 3.3.2 MDOC CFE 2015";

        for (var c = 3; c <= 7; c++)
        {
            calc.Escribir("IRREGULARIDADES", 2, c, Capitulo, out _);
        }

        calc.Escribir("IRREGULARIDADES", 3, 4, "No", out _);
        var irr = app("IRREGULARIDADES");
        var html = GeneradorApp.Html(irr, "sismo", new[] { "IRREGULARIDADES" }, false);
        Check("IRREGULARIDADES: «CAPITULO 3.3.2 MDOC CFE 2015» sale una vez aunque esté escrito en todo B2:G2 (las celdas tapadas por la combinada no salen)",
            irr.Bloques.Count(b => b.Titulo == Capitulo) == 1 && !Partes(irr).OfType<string>().Any(s => s.Contains(Capitulo, StringComparison.Ordinal))
            && !Partes(irr).OfType<RenglonApp>().Any(r => r.Etiqueta.Contains(Capitulo, StringComparison.Ordinal) || r.Valores.Any(v => v.Texto == Capitulo)),
            string.Join(" | ", irr.Bloques.Select(b => b.Titulo)));
        Check("y la condición 1 lleva una sola lista (C3), no las cuatro de C3:F3", Renglon(irr, 3, 3)?.Renglon.Valores.Count(v => v.EsDato) == 1);

        var tablas = Partes(irr).OfType<TablaApp>().Where(t => t.Lateral is not null).ToList();
        var porNivel = tablas.Where(t => t.Encabezados.Count > 0).ToList();
        Check("las seis condiciones que se capturan por nivel (4, 6, 7, 8, 10 y 11) son tablas con el texto de la condición a la izquierda",
            porNivel.Select(t => t.Lateral![..t.Lateral!.IndexOf('.')]).SequenceEqual(new[] { "4", "6", "7", "8", "10", "11" }),
            string.Join(",", porNivel.Select(t => Regex.Match(t.Lateral!, @"^\d+").Value)));
        var c4 = porNivel.FirstOrDefault();
        Check("la condición 4: su texto completo a la izquierda, el encabezado de la hoja, los 5 pisos con su nombre («Nivel 5» … «Nivel 1»), y su revisión (G8) a la derecha",
            c4 is { Veredicto: { Fila: 8, Columna: 7, Texto: "NO CUMPLE" } }
            && c4.Lateral!.StartsWith("4.- En planta no se tienen entrantes ni salientes", StringComparison.Ordinal) && c4.Lateral.EndsWith("la entrante o saliente que gobierna.", StringComparison.Ordinal)
            && c4.Encabezados.SequenceEqual(new[] { "Nivel", "Entrante o saliente (m)", "Dim. paralela de la planta (m)", "Verificación" })
            && c4.Filas.Select(f => f[0] as string).SequenceEqual(new[] { "Nivel 5", "Nivel 4", "Nivel 3", "Nivel 2", "Nivel 1" })
            && c4.Filas.All(f => f[1] is CampoApp { EsDato: true } && f[3] is CampoApp { EsDato: false }),
            c4 is null ? "sin tabla" : string.Join(" | ", c4.Encabezados));
        Check("ninguna condición deja la columna de la izquierda vacía: cada piso de cada tabla lleva su nombre",
            porNivel.All(t => t.Filas.All(f => f[0] is string s && s.StartsWith("Nivel ", StringComparison.Ordinal))));
        var c2 = tablas.FirstOrDefault(t => t.Lateral!.StartsWith("2.-", StringComparison.Ordinal));
        Check("la condición 2 (H y B menor): el texto a la izquierda de sus dos renglones, «H (m)» y «B menor (m)», la relación H/B combinada en los dos (como E4:F5) y CUMPLE a la derecha",
            c2 is { Veredicto.Texto: "CUMPLE" } && c2.Filas.Select(f => f[0] as string).SequenceEqual(new[] { "H (m)", "B menor (m)" })
            && c2.Abarca is { } ab && ab.TryGetValue((4, 5), out var e4) && e4 == (2, 1));
        Check("las revisiones de las condiciones (los veredictos) cuentan como celdas de la app y en «¿de dónde sale?»",
            tablas.All(t => t.Veredicto is { } v && irr.Celdas.Contains(v)) && irr.Explicacion is not null);
        Check("la página: el texto de la condición 4 abarca su encabezado y sus 5 pisos (rowspan 6) y su revisión también",
            html.Contains("<td class=\"lateral\" rowspan=\"6\">4.- En planta", StringComparison.Ordinal)
            && Regex.IsMatch(html, "<td class=\"veredicto\" rowspan=\"6\"><span id=\"v8_7\" class=\"insignia no-cumple\">NO CUMPLE</span>"));
        Check("los botones (IRREGULARIDADES y ACTUALIZAR VALORES…) y la clasificación (3.3.2.2 a 3.3.2.4) siguen en sus apartados",
            irr.Botones.Count() == 2 && irr.Bloques.Any(b => b.Titulo?.StartsWith("CLASIFICACIÓN", StringComparison.Ordinal) == true && b.Partes.OfType<RenglonApp>().Count() == 6));

        foreach (var c in Enumerable.Range(3, 5))
        {
            calc.Escribir("IRREGULARIDADES", 2, c, string.Empty, out _);
        }

        calc.Escribir("IRREGULARIDADES", 3, 4, string.Empty, out _);
    }

    /// <summary>
    /// Un libro como IRREGULARIDADES con «pisos» renglones de pisos llenos (como los deja la macro de libros10 para n
    /// stories): la condicion 4 (B3 combinada hasta el ultimo piso) y la 7 (pesos), con sus formulas.
    /// </summary>
    private static string LibroDePisos(int pisos)
    {
        string Txt(string celda, string t) => $"<c r=\"{celda}\" t=\"inlineStr\"><is><t>{WebUtility.HtmlEncode(t)}</t></is></c>";
        string Num(string celda, double v) => $"<c r=\"{celda}\"><v>{v.ToString("R", Inv)}</v></c>";
        string For(string celda, string f) => $"<c r=\"{celda}\" t=\"str\"><f>{WebUtility.HtmlEncode(f)}</f></c>";
        var filas = new SortedDictionary<int, StringBuilder>();
        StringBuilder F(int n) => filas.TryGetValue(n, out var sb) ? sb : filas[n] = new StringBuilder();
        var combinadas = new List<string> { "B1:G1", "B2:G2" };

        F(1).Append(Txt("B1", "CONDICIONES DE REGULARIDAD"));
        F(2).Append(Txt("B2", "CAPITULO 3.3.2 MDOC CFE 2015"));

        // La condicion 4, del renglon 3 al 3 + pisos.
        var u4 = 3 + pisos;
        F(3).Append(Txt("B3", "4.- En planta no se tienen entrantes ni salientes cuya dimensión exceda 20% de la dimensión de la planta."))
            .Append(Txt("C3", "Nivel")).Append(Txt("D3", "Entrante o saliente (m)")).Append(Txt("E3", "Dim. paralela de la planta (m)")).Append(Txt("F3", "Verificación"))
            .Append(For("G3", $"IF(COUNTIF(F4:F{u4},\"*No cumple*\")>0,\"NO CUMPLE\",\"CUMPLE\")"));
        combinadas.Add($"B3:B{u4}");
        combinadas.Add($"G3:G{u4}");

        for (var i = 1; i <= pisos; i++)
        {
            var f = 3 + i;
            F(f).Append(Num("C" + f, pisos - i + 1)).Append(Num("D" + f, i == 1 ? 6 : 2)).Append(Num("E" + f, 20))
                .Append(For("F" + f, $"IF(D{f}/E{f}<=0.2,\"Cumple\",\"No cumple\")"));
        }

        // La condicion 7, dos renglones abajo.
        var p7 = u4 + 2;
        var u7 = p7 + pisos;
        F(p7).Append(Txt("B" + p7, "7.- El peso de cada nivel no es mayor que 110% ni menor que 70% del correspondiente al piso inmediato inferior."))
             .Append(Txt("C" + p7, "Nivel")).Append(Txt("D" + p7, "Peso (T)")).Append(Txt("E" + p7, "Verificación"))
             .Append(For("G" + p7, $"IF(COUNTIF(E{p7 + 1}:E{u7},\"No cumple*\")>0,\"NO CUMPLE\",\"CUMPLE\")"));
        combinadas.Add($"B{p7}:B{u7}");
        combinadas.Add($"G{p7}:G{u7}");

        for (var i = 1; i <= pisos; i++)
        {
            var f = p7 + i;
            F(f).Append(Num("C" + f, pisos - i + 1)).Append(Num("D" + f, 100 + i));
            F(f).Append(i == pisos ? For("E" + f, $"IF(D{f}=\"\",\"Pendiente\",\"Sin nivel inferior\")")
                : For("E" + f, $"IF(D{f}/D{f + 1}>1.1,\"No cumple (peso alto)\",\"Cumple\")"));
        }

        var hoja = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">")
            .Append("<sheetFormatPr defaultRowHeight=\"15\"/><cols><col min=\"2\" max=\"2\" width=\"58\" customWidth=\"1\"/><col min=\"3\" max=\"7\" width=\"18\" customWidth=\"1\"/></cols><sheetData>");

        foreach (var (n, sb) in filas)
        {
            hoja.Append("<row r=\"").Append(n.ToString(Inv)).Append("\">").Append(sb).Append("</row>");
        }

        hoja.Append("</sheetData><mergeCells count=\"").Append(combinadas.Count.ToString(Inv)).Append("\">")
            .Append(string.Concat(combinadas.Select(c => "<mergeCell ref=\"" + c + "\"/>"))).Append("</mergeCells></worksheet>");

        var partes = new Dictionary<string, string>
        {
            ["[Content_Types].xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                                      + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                                      + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
                                      + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
                                      + "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>",
            ["_rels/.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                              + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>",
            ["xl/workbook.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
                                  + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"IRREGULARIDADES\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>",
            ["xl/_rels/workbook.xml.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                                             + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                                             + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>",
            ["xl/styles.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
                                + "<fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>"
                                + "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>"
                                + "<cellXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/></cellXfs></styleSheet>",
            ["xl/worksheets/sheet1.xml"] = hoja.ToString(),
        };

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "sismo10");
        Directory.CreateDirectory(dir);
        var ruta = Path.Combine(dir, $"irregularidades-{pisos}-pisos.xlsx");

        using (var fs = new FileStream(ruta, FileMode.Create, FileAccess.Write))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var (nombre, xml) in partes)
            {
                using var s = zip.CreateEntry(nombre).Open();
                var b = new UTF8Encoding(false).GetBytes(xml);
                s.Write(b, 0, b.Length);
            }
        }

        return ruta;
    }

    private static void PisosSimulados()
    {
        foreach (var n in new[] { 1, 3, 5, 7, 12, 15 })
        {
            var ruta = LibroDePisos(n);
            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var app = AppDeHoja.Armar(calc, fmt, "IRREGULARIDADES", Path.GetFileName(ruta));
            var tablas = Partes(app).OfType<TablaApp>().Where(t => t.Lateral is not null).ToList();
            var nombres = Enumerable.Range(1, n).Reverse().Select(i => "Nivel " + i.ToString(Inv)).ToList();
            var html = GeneradorApp.Html(app, "pisos", new[] { "IRREGULARIDADES" }, false);
            Check($"con {n} piso{(n == 1 ? "" : "s")}: las condiciones 4 y 7 son tablas con su texto a la izquierda, a lo alto de sus {n} pisos (rowspan {n + 1}), cada piso con su nombre",
                tablas.Count == 2 && tablas.All(t => t.Filas.Count == n && t.Filas.Select(f => f[0] as string).SequenceEqual(nombres) && t.Veredicto is not null)
                && Regex.Matches(html, $"<td class=\"lateral\" rowspan=\"{n + 1}\">").Count == 2 && Regex.Matches(html, $"<td class=\"veredicto\" rowspan=\"{n + 1}\">").Count == 2,
                string.Join(" / ", tablas.Select(t => t.Filas.Count + " pisos")));
            Check($"con {n} piso{(n == 1 ? "" : "s")}: la revisión de la condición 4 (el piso de arriba con 6/20 = 30 % no cumple) y lo que sigue abajo no se pega a la tabla",
                tablas.FirstOrDefault()?.Veredicto?.Texto == "NO CUMPLE" && tablas.FirstOrDefault()?.Filas.Count == n && app.Bloques.Count(b => b.Titulo == "CAPITULO 3.3.2 MDOC CFE 2015") == 1 && !Partes(app).OfType<string>().Any(),
                string.Join(" | ", Partes(app).Select(p => p.GetType().Name)) + " · " + tablas.FirstOrDefault()?.Veredicto?.Texto);

            if (n == 7)
            {
                calc.Escribir("IRREGULARIDADES", 4, 4, "1", out _);
                var otra = AppDeHoja.Armar(calc, fmt, "IRREGULARIDADES", Path.GetFileName(ruta));
                var v = Partes(otra).OfType<TablaApp>().First(t => t.Lateral is not null).Veredicto;
                Check("con 7 pisos: al escribir 1 m en el piso de arriba la condición 4 pasa a CUMPLE, con la misma firma (solo cambian los valores)",
                    v?.Texto == "CUMPLE" && v.Estado == "cumple" && otra.Firma == app.Firma && GeneradorApp.Valores(otra).Contains("v3_7", StringComparison.Ordinal));
            }
        }
    }

    // ------------------------------------------------------------------ las demas hojas

    private static void DemasHojas(string carpeta)
    {
        var conLateral = new List<string>();
        var conFormulario = new List<string>();
        var tapadas = new List<string>();
        var hojas = 0;

        foreach (var ruta in Directory.GetFiles(carpeta).OrderBy(x => x, StringComparer.Ordinal))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var botones = BotonesMacro.Leer(ruta);

            foreach (var h in fmt.Hojas.Where(h => !h.Oculta))
            {
                hojas++;
                var app = AppDeHoja.Armar(calc, fmt, h.Nombre, Path.GetFileName(ruta), botones.GetValueOrDefault(h.Nombre));
                var nombre = Path.GetFileNameWithoutExtension(ruta) + " · " + h.Nombre.Trim();

                if (Partes(app).OfType<TablaApp>().Any(t => t.Lateral is not null))
                {
                    conLateral.Add(nombre);
                }

                if (app.Bloques.Any(b => b.Titulo == ImagenesDeLaApp.ApartadoDelSitio))
                {
                    conFormulario.Add(nombre);
                }

                var hf = fmt.Hoja(h.Nombre)!;

                foreach (var c in app.Celdas)
                {
                    if (hf.Combinadas.Any(r => r.Contiene(c.Fila, c.Columna) && (r.Fila1 != c.Fila || r.Columna1 != c.Columna)))
                    {
                        tapadas.Add(nombre + "!" + LibroConFormato.NombreColumna(c.Columna) + c.Fila.ToString(Inv));
                    }
                }
            }
        }

        Check($"en las {hojas} hojas visibles de los libros, las tablas con texto a la izquierda solo salen en IRREGULARIDADES",
            conLateral.SequenceEqual(new[] { "1. ANALISIS SISMICO DINAMICO · IRREGULARIDADES" }), string.Join("; ", conLateral));
        Check("y los apartados del formulario del espectro solo en ESPECTRO (ER) y (EPR)",
            conFormulario.SequenceEqual(new[] { "1. ANALISIS SISMICO DINAMICO · ESPECTRO (ER) MOC 2015", "1. ANALISIS SISMICO DINAMICO · ESPECTRO (EPR) MOC 2015" }),
            string.Join("; ", conFormulario));
        Check("ninguna hoja lleva un dato o resultado de una celda tapada por una combinada (antes: D3:F3, D14:F14, D33:F33 de IRREGULARIDADES y G40:H40 de DESPLAZAMIENTOS)",
            tapadas.Count == 0, string.Join(", ", tapadas.Take(10)));
    }

    private static void Fracciones()
    {
        var casos = new[] { (0.5, "# ?/?", "1/2"), (0.3125, "# ??/16", "5/16"), (1.375, "# ?/?", "1 3/8"), (0.875, "# ??/??", "7/8"), (2.0, "# ?/?", "2") };
        var mal = casos.Where(c => FormatoNumero.Formatear(c.Item1, c.Item2).Texto != c.Item3)
            .Select(c => $"{c.Item1} «{c.Item2}» → «{FormatoNumero.Formatear(c.Item1, c.Item2).Texto}»").ToList();
        Check("las fracciones como Excel: «# ?/?» da 1/2 y 1 3/8, «# ??/16» da 5/16 (el r del espectro y los gruesos en pulgadas de Conexiones de Acero; antes «.5 ??»)",
            mal.Count == 0, string.Join("; ", mal));
    }
}
