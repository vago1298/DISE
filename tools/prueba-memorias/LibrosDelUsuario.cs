using System.Globalization;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [16] LA LOSA NERVADA Y LA VIGA HSS QUE SUBIÓ EL USUARIO, Y EL #2 EN LAS TRABES (RONDA 7)
//
//  «Sube el excel de losa nervada a la app, ya está en mi repositorio» y la viga HSS («en acero mete todo
//  de acero»): los dos libros tal cual en Plantillas/Hojas, como los demás.
//    - La vista como app: el RESUMEN de la losa en una sola tabla aunque una referencia sea larga, con la
//      D/C y el estado a la vista; los textos que escribe el usuario («Proyecto =», «Identificación =»)
//      como datos; las fórmulas de la columna E («teq·γc», «IMCA5») como notas y no como unidades; los
//      dibujos; el botón de la macro de ETABS de la viga.
//    - Una tabla que sigue por un texto largo no esconde renglones: el RESUMEN del libro de acero, con sus
//      cientos de revisiones, las deja todas a la vista.
//    - La memoria: sus hojas por omisión, sin errores de Excel ni avisos.
//    - El #2 en las trabes: TRABES DE CONCRETO no lo ofrece (su tabla AN7:AN14 empieza en el #2.5, también
//      para el estribo), y «CALCULAR TODAS LAS TRABES» (CadLinkTrabes.bas) no escribe varillas: calcula con
//      las de la hoja TRABE.
// ============================================================================

internal static class PruebaLibrosDelUsuario
{
    private const string Nervada = "LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx";
    private const string Hss = "VIGA HSS - NTC 2023.xlsm";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        LaLosaNervada(carpetaHojas);
        LaVigaHss(carpetaHojas);
        ElResumenDeAcero(carpetaHojas);
        LaMemoria(carpetaHojas, salida);
        ElNumero2EnTrabes(carpetaHojas);
    }

    private static AppDeHoja App(string carpeta, string libro, string hoja)
    {
        var ruta = Path.Combine(carpeta, libro);
        return AppDeHoja.Armar(LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), hoja, libro, BotonesMacro.Leer(ruta).GetValueOrDefault(hoja));
    }

    private static IEnumerable<RenglonApp> Renglones(AppDeHoja app) => app.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>();

    private static RenglonApp? Renglon(AppDeHoja app, string etiqueta) => Renglones(app).FirstOrDefault(r => r.Etiqueta == etiqueta);

    private static void LaLosaNervada(string carpeta)
    {
        var resumen = App(carpeta, Nervada, "RESUMEN");
        var tablas = resumen.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        var estados = tablas.SelectMany(t => t.Filas).Select(f => f.LastOrDefault() is CampoApp c ? c.Texto : string.Empty).ToList();
        Check($"losa nervada, RESUMEN: una sola tabla con sus 30 revisiones aunque haya referencias largas (6.7.8.1.3 «interpretado como en ACI 318…») ({tablas.Count} tablas)",
            tablas.Count == 1 && tablas[0].Filas.Count == 30 && tablas[0].Omitidas == 0 && tablas[0].Encabezados.SequenceEqual(new[] { "Hoja", "Revisión", "Referencia NTC", "D/C", "Estado" }),
            string.Join(" | ", tablas.Select(t => $"{t.Filas.Count} renglones")));
        Check("y con su estado: 12 NO CUMPLE, 17 CUMPLE y 1 REVISAR, como lo cuenta la hoja",
            estados.Count(e => e == "NO CUMPLE") == 12 && estados.Count(e => e == "CUMPLE") == 17 && estados.Count(e => e == "REVISAR") == 1,
            string.Join(", ", estados.GroupBy(e => e).Select(g => $"{g.Key}: {g.Count()}")));
        var html = GeneradorApp.Html(resumen, "LOSA NERVADA", new[] { "RESUMEN" }, false);
        Check("en la página, la referencia larga se parte en renglones (td «largo») y la D/C y el estado no se van a la derecha",
            html.Contains("<td class=\"rotulo largo\">6.7.3.1.1. Para la secci", StringComparison.Ordinal)
            && html.Contains(".tabla td.largo{white-space:normal;", StringComparison.Ordinal));

        var datos = App(carpeta, Nervada, "DATOS");
        Check("losa nervada, DATOS: «Proyecto», «Elemento / nivel» y «Elaboró / fecha» son datos (texto con el color de los datos junto a su nombre con «=»)",
            new[] { "Proyecto", "Elemento / nivel", "Elaboró / fecha" }.All(e => Renglon(datos, e) is { Valores: [{ EsDato: true }] })
            && Renglon(datos, "Proyecto")!.Valores[0].Crudo == "Proyecto" && Renglon(datos, "Elemento / nivel")!.Valores[0].Crudo == "Losa de entrepiso N1",
            string.Join(" | ", new[] { "Proyecto", "Elemento / nivel", "Elaboró / fecha" }.Select(e => $"{e}: {Renglon(datos, e)?.Valores.FirstOrDefault()?.EsDato}")));
        Check("y la leyenda de arriba («Dato de entrada»), con ese mismo color, sigue siendo texto",
            !Renglones(datos).Any(r => r.Valores.Any(v => v.EsDato && v.Crudo == "Dato de entrada")));

        var geometria = App(carpeta, Nervada, "GEOMETRIA");
        var pp = Renglon(geometria, "Peso propio de la losa nervada, pp");
        Check("losa nervada, GEOMETRIA: la fórmula de la columna E (teq·γc) va como nota y no como unidad; la unidad sale del formato (kg/m²)",
            pp is { Unidad: null, Nota: "teq·γc" } && pp.Valores[0].Texto.EndsWith("kg/m²", StringComparison.Ordinal),
            $"unidad «{pp?.Unidad}», nota «{pp?.Nota}», valor «{pp?.Valores.FirstOrDefault()?.Texto}»");
        var unidades = new[] { "GEOMETRIA", "FLEXION", "CORTANTE" }.SelectMany(h => Renglones(App(carpeta, Nervada, h)))
            .Select(r => r.Unidad).OfType<string>().Distinct().OrderBy(u => u, StringComparer.Ordinal).ToList();
        var lista = string.Join(", ", unidades);
        Check($"y en sus tres hojas de cálculo las unidades son unidades ({lista})",
            unidades.All(u => u is "m" or "cm" or "kg/m²" or "kg" or "kg·m" or "kg/cm²"), lista);
        var dibujos = new[] { "GEOMETRIA", "FLEXION", "CORTANTE" }.Select(h => App(carpeta, Nervada, h).Dibujos.Count()).ToList();
        var cuantos = string.Join(", ", dibujos);
        Check($"los dibujos de GEOMETRIA, FLEXION y CORTANTE salen en la vista ({cuantos})", dibujos.All(n => n > 0));
    }

    private static void LaVigaHss(string carpeta)
    {
        var viga = App(carpeta, Hss, "VIGA OR");
        Check("viga HSS, VIGA OR: lleva el botón de su macro de ETABS, «LEER VIGAS DE ETABS (LO MÁS CRÍTICO)»",
            viga.Bloques.SelectMany(b => b.Botones).Any(b => b.Texto == "LEER VIGAS DE ETABS (LO MÁS CRÍTICO)" && b.Macro.EndsWith("LeerVigasOR_ETABS", StringComparison.Ordinal)));
        var a = Renglon(viga, "Área, A");
        Check("«IMCA5» (de dónde sale el valor) es nota y no unidad; el área, en cm²",
            a is { Unidad: null, Nota: "IMCA5" } && a.Valores[0].Texto.EndsWith("cm²", StringComparison.Ordinal), $"«{a?.Unidad}» · «{a?.Nota}»");
        Check("«Identificación =» es un dato (la escribe el usuario o la macro de ETABS)",
            Renglon(viga, "Identificación") is { Valores: [{ EsDato: true, Crudo: "B20/Story4 (ETABS 17)" }] });
        Check("y la hoja calcula sus revisiones (el ejemplo del libro: 8 CUMPLE y 3 N/A)",
            Renglones(viga).SelectMany(r => r.Valores).Count(v => v.Texto == "CUMPLE") == 8
            && Renglones(viga).SelectMany(r => r.Valores).Count(v => v.Texto == "N/A") == 3,
            string.Join(", ", Renglones(viga).SelectMany(r => r.Valores).Where(v => v.Estado.Length > 0 || v.Texto == "N/A").GroupBy(v => v.Texto).Select(g => $"{g.Key}: {g.Count()}")));
    }

    private static void ElResumenDeAcero(string carpeta)
    {
        // El RESUMEN del libro de acero tiene cientos de revisiones con referencias largas: la tabla sigue hasta lo
        // que se ve (300) y lo demás va en renglones, todo a la vista.
        var app = App(carpeta, "Conexiones de Acero.xlsm", "RESUMEN");
        var tablas = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        var enTabla = tablas.Sum(t => t.Filas.Count);
        var sueltos = tablas.Count == 1 ? Renglones(app).Count(r => r.Fila > tablas[0].Fila2) : -1;
        var ruta = Path.Combine(carpeta, "Conexiones de Acero.xlsm");
        var calc = LibroCalculo.Abrir(ruta);
        var revisiones = Enumerable.Range(6, 1000).TakeWhile(f => calc.Valor("RESUMEN", f, 1) is string { Length: > 0 }).Count();
        Check($"acero, RESUMEN: ninguna revisión se esconde: {enTabla} en la tabla y {sueltos} en renglones de las {revisiones} de la hoja",
            tablas.All(t => t.Omitidas == 0) && enTabla <= AppDeHoja.MaximoFilasDeTabla && enTabla + sueltos == revisiones && revisiones > 300,
            $"{tablas.Count} tablas, omitidas {tablas.Sum(t => t.Omitidas)}");
    }

    private static void LaMemoria(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "Edificio con losa nervada");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO CON LOSA NERVADA" });

        foreach (var clave in new[] { "losa-nervada", "viga-hss" })
        {
            var e = CatalogoMemoria.Buscar(clave)!;
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
            EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(e, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()));
        }

        var numeros = EditorMemoria.NumerarVisibles(p);
        var titulos = EditorMemoria.Visibles(p).Select(s => $"{numeros[s]} {s.Titulo}").ToList();
        Check("en la memoria: 3.1 DISEÑO DE LOSA NERVADA EN DOS DIRECCIONES y 4.1 DISEÑO DE VIGAS DE ACERO HSS",
            titulos.Contains("3.1 DISEÑO DE LOSA NERVADA EN DOS DIRECCIONES") && titulos.Contains("4.1 DISEÑO DE VIGAS DE ACERO HSS"),
            string.Join(" · ", titulos.Where(t => t.StartsWith("3.", StringComparison.Ordinal) || t.StartsWith("4.", StringComparison.Ordinal))));
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var tablas = doc.Cuerpo.OfType<BloqueTabla>().ToList();
        var hojas = tablas.Select(t => t.Tabla.Hoja).Distinct().ToList();
        var errores = tablas.SelectMany(t => t.Tabla.Filas).SelectMany(f => f.Celdas).Where(c => c is not null && c.Texto.StartsWith('#') && c.Texto.EndsWith('!'))
            .Select(c => c!.Texto).Distinct().ToList();
        var nombres = string.Join(", ", hojas);
        Check($"salen sus hojas por omisión ({nombres}), sin errores de Excel y sin avisos",
            hojas.SequenceEqual(new[] { "DATOS", "GEOMETRIA", "FLEXION", "CORTANTE", "RESUMEN", "VIGA OR" }) && errores.Count == 0 && doc.Avisos.Count == 0,
            string.Join(" | ", errores.Concat(doc.Avisos)));
        var docx = Path.Combine(salida, "memoria-losa-nervada.docx");
        GeneradorWord.Escribir(doc, docx);
        Check($"y el Word se escribe ({new FileInfo(docx).Length / 1024} KB) con la vista previa", new FileInfo(docx).Length > 10_000 && GeneradorHtml.Escribir(doc).Contains("LOSA NERVADA", StringComparison.Ordinal));
    }

    private static void ElNumero2EnTrabes(string carpeta)
    {
        // TRABES DE CONCRETO: las varillas longitudinales (corridas, bastones y piel) y el estribo se eligen de AN7:AN14.
        var ruta = Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm");
        var calc = LibroCalculo.Abrir(ruta);
        var celdas = new[] { "B66", "B67", "B70", "B71", "B77", "B81", "B85", "F99", "F50" };
        var listas = celdas.Select(c =>
        {
            LibroConFormato.Referencia(c, out var f, out var col);
            return (c, Lista: calc.Opciones("TRABE", f, col));
        }).ToList();
        Check("TRABES DE CONCRETO: sus varillas longitudinales y su estribo se eligen de AN7:AN14, del #2.5 al #12: el #2 no se ofrece (no cambió nada)",
            listas.All(x => x.Lista is { } o && o.SequenceEqual(new[] { "2.5", "3", "4", "5", "6", "8", "10", "12" })),
            string.Join(" · ", listas.Select(x => $"{x.c}: {(x.Lista is null ? "sin lista" : string.Join(",", x.Lista))}")));

        // «CALCULAR TODAS LAS TRABES» no escoge varillas: solo llena de cada trabe los datos de la columna F (de «Trabe =» a
        // «Vu der =») y la envolvente de AU:AV, y lee el armado que da la hoja.
        var raiz = new DirectoryInfo(carpeta);

        while (raiz is not null && !Directory.Exists(Path.Combine(raiz.FullName, "client", "src", "CadLink.Memorias")))
        {
            raiz = raiz.Parent;
        }

        // Los botones de diseñar (desde «DISEÑAR (UN LIBRO POR TRABE)») sí escriben el armado, con varillas del #4 al #8 y estribos
        // del #3 al #5 de esa misma tabla (tools/prueba-macros-etabs/DisenoDeTrabes.cs): el #2 tampoco.
        var bas = File.ReadAllText(Path.Combine(raiz!.FullName, "client", "src", "CadLink.Memorias", "Macros", "CadLinkTrabes.bas"));
        var diseno = bas.IndexOf("'========================================================================== DISEÑAR", StringComparison.Ordinal);
        bas = diseno > 0 ? bas[..diseno] : bas;
        Check("CadLinkTrabes.bas (LEER y CALCULAR) no escribe ninguna varilla en TRABE: no nombra las celdas B66…B85, F50 ni F99, y sus entradas son las diez de siempre",
            celdas.All(c => !bas.Contains("\"" + c + "\"", StringComparison.Ordinal))
            && bas.Contains("etiquetas = Array(\"Trabe =\", \"Ubicación =\", \"b =\", \"h =\", \"L =\", \"Mu(-) izq =\", \"Mu(+) =\", \"Mu(-) der =\", \"Vu izq =\", \"Vu der =\")", StringComparison.Ordinal));
    }
}
