using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [42] RONDA 27: LOS TABLEROS LEIDOS DE ETABS O SAP2000, DISEÑADOS DE UNA VEZ, EN LA VISTA Y EN LA MEMORIA
//
//  Con un modelo de prueba (como lo guarda «Leer de ETABS»: LosasDelModelo, en la parte de CadLink de la copia): PISO 1 con
//  25 losas de 5 × 4 m («si agarro 25 tableros, esos 25 me los diseña»), el Shell Uniform Load Set ENTREPISO y trabes; PISO 2
//  con una losa de 10 × 8 m dibujada de un trazo sobre dos trabes (se parte en 4) y el conjunto AZOTEA.
//    1. La vista de LOSA EN DOS DIRECCIONES: el apartado arriba, los botones, los 29 tableros con su estado, la planta, los
//       ajustes (qué tableros, un tablero con otro espesor, un borde cambiado) y lo que no cambia (las demás hojas, FLECHAS).
//    2. El análisis de cargas de la memoria (el contrato CM_<SISTEMA>, CVMAX_<SISTEMA>...): un libro con esos nombres en la carpeta
//       de la copia y el conjunto que se llama igual lo toma.
//    3. La memoria: la planta de cada piso, los tableros tipo y la tabla de resultados después de la hoja (las figuras del
//       tamaño de dos por hoja), en la vista previa y en el Word; sin leer de ETABS, nada.
//    4. La losa nervada: su vista (RESUMEN) y su corte en la memoria.
//    5. El panel: la losa maciza de la empresa ya no sale (queda la de dos direcciones); una memoria vieja con ella la abre.
//  Las plantillas no cambian. Nada depende de la fecha.
// ============================================================================

internal static class PruebaLosas27
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Libro = "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx";
    private const string LibroNervada = "LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check("[42] " + que, ok, detalle);

    /// <summary>El modelo de prueba (ver el encabezado), en m y kgf/m², como lo deja CadLink.Losas.</summary>
    internal static LosasDelModelo Modelo()
    {
        var areas = new List<AreaLeida>();
        var apoyos = new List<ApoyoLeido>();

        for (var j = 0; j < 5; j++)
        {
            for (var i = 0; i < 5; i++)
            {
                var (x0, y0) = (5.0 * i, 4.0 * j);
                areas.Add(new AreaLeida((areas.Count + 1).ToString(Inv), "F" + (areas.Count + 1), "PISO 1", "LOSA12",
                    new[] { x0, x0 + 5, x0 + 5, x0 }, new[] { y0, y0, y0 + 4, y0 + 4 }, new[] { 3.0, 3, 3, 3 }));
            }
        }

        areas.Add(new AreaLeida("26", "F26", "PISO 2", "LOSA12", new[] { 0.0, 10, 10, 0 }, new[] { 0.0, 0, 8, 8 }, new[] { 6.0, 6, 6, 6 }));
        apoyos.Add(new ApoyoLeido(string.Empty, 5, 0, 5, 8, 6));
        apoyos.Add(new ApoyoLeido(string.Empty, 0, 4, 10, 4, 6));

        for (var i = 0; i <= 5; i++)
        {
            apoyos.Add(new ApoyoLeido(string.Empty, 5 * i, 0, 5 * i, 20, 3));
        }

        return new LosasDelModelo
        {
            Programa = "ETABS", Version = "22.1.0", Archivo = @"C:\Modelos\Edificio de losas.EDB", Leido = "2025-01-01T00:00:00", Hoja = LosasEnLaVista.HojaDosDirecciones,
            Pisos = new() { new PisoLeido("PISO 1", 3), new PisoLeido("PISO 2", 6) },
            Areas = areas,
            Propiedades = new() { new PropiedadLeida("LOSA12", "losa", 0.12, "C250", 250) },
            Patrones = new() { new PatronLeido("Dead", 1, 1), new PatronLeido("SCM", 2, 0), new PatronLeido("CV", 3, 0), new PatronLeido("CVMED", 3, 0), new PatronLeido("SX", 5, 0) },
            Cargas = areas.Where(a => a.Piso == "PISO 1").Select(a => new CargaLeida(a.Nombre, "CVMED", 80)).ToList(),
            Conjuntos = new() { new ConjuntoLeido("ENTREPISO", "SCM", 160), new ConjuntoLeido("ENTREPISO", "CV", 190), new ConjuntoLeido("AZOTEA", "SCM", 250), new ConjuntoLeido("AZOTEA", "CV", 100) },
            Asignados = areas.ToDictionary(a => a.Nombre, a => a.Piso == "PISO 1" ? "ENTREPISO" : "AZOTEA", StringComparer.Ordinal),
            Apoyos = apoyos,
        };
    }

    /// <summary>Un modelo de losa nervada: 3 × 3 tableros de 8 × 8 m (NERV35).</summary>
    internal static LosasDelModelo ModeloNervado()
    {
        var areas = new List<AreaLeida>();

        for (var j = 0; j < 3; j++)
        {
            for (var i = 0; i < 3; i++)
            {
                var (x0, y0) = (8.0 * i, 8.0 * j);
                areas.Add(new AreaLeida((areas.Count + 1).ToString(Inv), "N" + (areas.Count + 1), "NIVEL 1", "NERV35",
                    new[] { x0, x0 + 8, x0 + 8, x0 }, new[] { y0, y0, y0 + 8, y0 + 8 }, new[] { 4.0, 4, 4, 4 }));
            }
        }

        return new LosasDelModelo
        {
            Programa = "ETABS", Version = "22.1.0", Archivo = @"C:\Modelos\Reticular.EDB", Leido = "2025-01-01T00:00:00", Hoja = LosasEnLaVista.HojaNervada,
            Pisos = new() { new PisoLeido("NIVEL 1", 4) },
            Areas = areas,
            Propiedades = new() { new PropiedadLeida("NERV35", "reticular", 0.35, "C250", 250, 0.35, 0.06, 0.15, 0.15, 0.75, 0.75) },
            Patrones = new() { new PatronLeido("Dead", 1, 1), new PatronLeido("CM", 2, 0), new PatronLeido("CV", 3, 0) },
            Cargas = areas.SelectMany(a => new[] { new CargaLeida(a.Nombre, "CM", 300), new CargaLeida(a.Nombre, "CV", 250) }).ToList(),
        };
    }

    /// <summary>Una copia del libro con lo leído y, si se dan, los ajustes (el dato del renglón 0, como lo manda la página).</summary>
    internal static (string Ruta, LibroCalculo Calc) Copia(string carpetaHojas, string carpeta, string nombre, LosasDelModelo? modelo, string? ajustes = null, string libro = Libro)
    {
        Directory.CreateDirectory(carpeta);
        var ruta = Path.Combine(carpeta, nombre);
        File.Copy(Path.Combine(carpetaHojas, libro), ruta, overwrite: true);
        var calc = LibroCalculo.Abrir(ruta);
        calc.PonerLosas(modelo);

        if (ajustes is not null)
        {
            var hoja = LosasEnLaVista.HojaDelLibro(calc.Hojas.Select(h => h.Nombre).ToList())!;
            calc.Escribir(hoja, LibroCalculo.FilaDeDatos, AjustesDeLosas.Columna, ajustes, out var error);

            if (error is not null)
            {
                throw new InvalidOperationException(error);
            }
        }

        calc.Guardar(ruta);
        return (ruta, LibroCalculo.Abrir(ruta));
    }

    private static AppDeHoja App(LibroCalculo calc, string ruta, string hoja) => AppDeHoja.Armar(calc, LibroConFormato.Abrir(ruta), hoja, Path.GetFileName(ruta));

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var plantillas = new[] { Libro, LibroNervada, "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm" }.ToDictionary(f => f, f => File.ReadAllBytes(Path.Combine(carpetaHojas, f)));
        LaVista(carpetaHojas, Path.Combine(salida, "vista"));
        ElAnalisisDeCargas(carpetaHojas, Path.Combine(salida, "cargas"));
        LaMemoria(carpetaHojas, Path.Combine(salida, "memoria"));
        LaNervada(carpetaHojas, Path.Combine(salida, "nervada"));
        ElPanel(carpetaHojas, Path.Combine(salida, "panel"));
        Check("las plantillas de las losas no cambiaron (byte a byte)", plantillas.All(kv => File.ReadAllBytes(Path.Combine(carpetaHojas, kv.Key)).AsSpan().SequenceEqual(kv.Value)));
    }

    // ------------------------------------------------------------------------------------ 1. la vista

    private static void LaVista(string carpetaHojas, string carpeta)
    {
        var (r0, c0) = Copia(carpetaHojas, carpeta, "sin-leer.xlsx", null);
        var a0 = App(c0, r0, LosasEnLaVista.HojaDosDirecciones);
        var h0 = GeneradorApp.Html(a0, "Losa", new[] { LosasEnLaVista.HojaDosDirecciones, "FLECHAS" }, false);
        Check("sin leer: el apartado va arriba de la hoja, con «Leer de ETABS» y «Leer de SAP2000» (los corre CadLink) y sin tabla",
            a0.Bloques[0].Partes.OfType<LosasApp>().Any() && a0.Losas?.Leidas is null
            && h0.Contains("data-m=\"CadLinkLosas.LeerLosasDeEtabs\"", StringComparison.Ordinal) && h0.Contains("data-m=\"CadLinkLosas.LeerLosasDeSap2000\"", StringComparison.Ordinal)
            && !h0.Contains("ls-tabla", StringComparison.Ordinal));
        Check("la hoja FLECHAS no lleva el apartado", App(c0, r0, "FLECHAS").Losas is null);
        var antesFlechas = string.Join("|", App(c0, r0, "FLECHAS").Celdas.Select(c => c.Fila + "." + c.Columna + "=" + c.Texto));

        var (r, c) = Copia(carpetaHojas, carpeta, "leido.xlsx", Modelo());
        var a = App(c, r, LosasEnLaVista.HojaDosDirecciones);
        var l = a.Losas!;
        var html = GeneradorApp.Html(a, "Losa", new[] { LosasEnLaVista.HojaDosDirecciones, "FLECHAS" }, false);
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html);
        Check("leído de ETABS: 29 tableros (los 25 de PISO 1 y la losa de PISO 2 partida en 4 por sus trabes), todos escogidos",
            l.Tableros.Count == 29 && l.Elegidos.Count() == 29 && l.Tableros.Count(t => t.Planta.Piso == "PISO 2") == 4, string.Join(", ", l.Tableros.Select(t => t.Clave)));
        Check("la página: un renglón por tablero con su casilla, la planta de cada piso con cada tablero y el dato de los ajustes (renglón 0, columna 16)",
            Regex.Matches(html, "<input type=\"checkbox\" data-lst=\"").Count == 29 && Regex.Matches(html, "<rect class=\"t\" data-k=").Count == 29 && html.Contains("data-f=\"0\" data-c=\"16\"", StringComparison.Ordinal)
            && html.Contains("ls-plantas", StringComparison.Ordinal));
        Check("los tableros de PISO 1: CM 160 y CV 190 del conjunto ENTREPISO, CV media 80", l.Tableros.Where(t => t.Planta.Piso == "PISO 1").All(t => t.Cargas is { CM: 160, CVMax: 190, CVMed: 80 }));
        var centro = l.Tableros.First(t => t.Clave == "PISO 1/13");
        Check("el del centro es interior (los cuatro bordes continuos); el de la esquina suroeste, de esquina",
            centro.Bordes.Values.All(b => !b.Discontinuo) && l.Tableros.First(t => t.Clave == "PISO 1/1").Bordes.Count(b => b.Value.Discontinuo) == 2);
        Check("los iguales se juntan: 9 tipos en PISO 1 (interiores, 4 de borde y 4 de esquina)",
            l.Tableros.Where(t => t.Planta.Piso == "PISO 1").Select(t => t.Grupo).Distinct().Count() == 9, string.Join(", ", l.Tableros.Select(t => t.Nombre + ":" + t.Grupo)));
        // h mín de la tabla 6.7.3.1.2 con Ln = 500 − 15 = 485 cm y β = 485/385: 485·1.1/(36 + 9·1.26) = 11.3 cm, así que h = 12 cm exime
        // de calcular la flecha; con h = 11 (un ajuste del tablero) ya no, y lo dice sin contarlo como NO CUMPLE.
        var h12 = l.Tableros.First(t => t.Clave == "PISO 1/13").Maciza!;
        Check("h mín = 11.3 cm (tabla 6.7.3.1.2): con h = 12 no hay que revisar la flecha", h12.Resultado.EspesorMinimo is > 11.2 and < 11.4 && !h12.RequiereFlecha,
            h12.Resultado.EspesorMinimo?.ToString("0.000", Inv) ?? "-");
        var (r11, c11) = Copia(carpetaHojas, carpeta, "h11.xlsx", Modelo(), "{\"t\":{\"PISO 1/13\":{\"h\":11}}}");
        var h11 = App(c11, r11, LosasEnLaVista.HojaDosDirecciones).Losas!.Tableros.First(t => t.Clave == "PISO 1/13");
        Check("con h = 11 cm < h mín pide revisar la flecha en la hoja FLECHAS y la flecha no entra en su estado",
            h11.RequiereFlecha && h11.Maciza!.Revisiones.All(x => !x.Concepto.StartsWith("Flecha", StringComparison.Ordinal))
            && h11.Maciza.Resultado.Revisiones.Any(x => x.Concepto.StartsWith("Flecha", StringComparison.Ordinal)));
        Check("la hoja FLECHAS no cambió con lo leído (los mismos valores)", string.Join("|", App(c, r, "FLECHAS").Celdas.Select(x => x.Fila + "." + x.Columna + "=" + x.Texto)) == antesFlechas);
        Check("la firma de la página cambia con lo leído (se rehace)", a.Firma != a0.Firma);

        // Los ajustes: solo los de PISO 2; uno de ellos con h = 15 y su borde sur (discontinuo) continuo; f'c 300 para todos.
        var t2 = l.Tableros.First(t => t.Planta.Piso == "PISO 2" && t.Planta.X0 < 0.01 && t.Planta.Y0 < 0.01).Clave;
        var ajustes = "{\"g\":{\"fc\":300},\"sel\":{\"modo\":\"piso\",\"piso\":\"PISO 2\"},\"t\":{\"" + t2 + "\":{\"h\":15,\"bordes\":{\"Sur\":\"c\"}}}}";
        var (r2, c2) = Copia(carpetaHojas, carpeta, "ajustes.xlsx", Modelo(), ajustes);
        var b = App(c2, r2, LosasEnLaVista.HojaDosDirecciones);
        var lb = b.Losas!;
        var tb = lb.Tableros.First(t => t.Clave == t2);
        Check("«los de un piso»: se diseñan los 4 de PISO 2 (los demás quedan en la tabla, sin escoger)", lb.Elegidos.Count() == 4 && lb.Tableros.Count == 29);
        Check("el tablero cambiado: h = 15 cm, f'c = 300 del lote y su borde sur continuo (cambiado, no del modelo)",
            tb.Maciza!.Tablero.Espesor == 15 && tb.Maciza.Tablero.Concreto.Fc == 300 && !tb.Bordes[LadoEnPlanta.Sur].Discontinuo && !tb.Bordes[LadoEnPlanta.Sur].DelModelo);
        Check("la firma cambia con los ajustes", b.Firma != a.Firma);
        Check("un JSON dañado no se guarda (se quedan los ajustes de antes) y lo dice",
            !c2.Escribir(LosasEnLaVista.HojaDosDirecciones, LibroCalculo.FilaDeDatos, AjustesDeLosas.Columna, "{no es json", out var err) && err is not null
            && c2.Dato(LosasEnLaVista.HojaDosDirecciones, AjustesDeLosas.Dato) == ajustes);
        Check("los ajustes se guardan en la copia y se leen igual", LibroCalculo.Abrir(r2).Dato(LosasEnLaVista.HojaDosDirecciones, AjustesDeLosas.Dato) == ajustes);

        // Otro libro (la losa en una dirección) no lleva nada.
        var otra = Path.Combine(carpeta, "una.xlsx");
        File.Copy(Path.Combine(carpetaHojas, "LOSA EN UNA DIRECCION - NTC 2023.xlsx"), otra, true);
        var co = LibroCalculo.Abrir(otra);
        Check("la losa en una dirección no lleva el apartado", App(co, otra, co.Hojas[0].Nombre).Losas is null);
    }

    // ------------------------------------------------------------------------------------ 2. el análisis de cargas

    /// <summary>Un libro mínimo con los nombres del contrato (ver SistemasDeCargas): CM_ENTREPISO = 180, CVMAX_ENTREPISO = 250...</summary>
    internal static void LibroDeCargas(string ruta)
    {
        using var fs = File.Create(ruta);
        using var z = new ZipArchive(fs, ZipArchiveMode.Create);

        void Parte(string nombre, string xml)
        {
            using var w = new StreamWriter(z.CreateEntry(nombre).Open(), new UTF8Encoding(false));
            w.Write(xml);
        }

        Parte("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
        Parte("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
        Parte("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
        Parte("xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"SISTEMAS DE PISO\" sheetId=\"1\" r:id=\"rId1\"/></sheets><definedNames>"
            + "<definedName name=\"CM_ENTREPISO\">'SISTEMAS DE PISO'!$C$2</definedName><definedName name=\"CVMAX_ENTREPISO\">'SISTEMAS DE PISO'!$C$3</definedName>"
            + "<definedName name=\"CVMED_ENTREPISO\">'SISTEMAS DE PISO'!$C$4</definedName><definedName name=\"CVINST_ENTREPISO\">'SISTEMAS DE PISO'!$C$5</definedName>"
            + "<definedName name=\"CM_AZOTEA\">'SISTEMAS DE PISO'!$D$2</definedName><definedName name=\"CVMAX_AZOTEA\">'SISTEMAS DE PISO'!$D$3</definedName>"
            + "<definedName name=\"OTRO\">'SISTEMAS DE PISO'!$A$1</definedName></definedNames></workbook>");
        Parte("xl/worksheets/sheet1.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
            + "<row r=\"2\"><c r=\"C2\"><f>100+80</f><v>180</v></c><c r=\"D2\"><v>330</v></c></row><row r=\"3\"><c r=\"C3\"><v>250</v></c><c r=\"D3\"><v>100</v></c></row>"
            + "<row r=\"4\"><c r=\"C4\"><v>100</v></c></row><row r=\"5\"><c r=\"C5\"><v>180</v></c></row></sheetData></worksheet>");
    }

    private static void ElAnalisisDeCargas(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        LibroDeCargas(Path.Combine(carpeta, "ANALISIS DE CARGAS NUEVO.xlsx"));
        var s = SistemasDeCargas.DelLibro(Path.Combine(carpeta, "ANALISIS DE CARGAS NUEVO.xlsx"));
        Check("el libro de análisis de cargas da sus sistemas por los nombres CM_, CVMAX_, CVMED_ y CVINST_ (con el valor guardado de cada celda)",
            s.Count == 2 && s[0] is { Nombre: "AZOTEA", CM: 330, CVMax: 100, CVMed: null } && s[1] is { Nombre: "ENTREPISO", CM: 180, CVMax: 250, CVMed: 100, CVInst: 180 },
            string.Join(" | ", s));
        var (r, c) = Copia(carpetaHojas, carpeta, "losa.xlsx", Modelo());
        var l = LosasEnLaVista.Leer(c, LosasEnLaVista.HojaDosDirecciones)!;
        Check("en la carpeta de la copia, los conjuntos ENTREPISO y AZOTEA de ETABS toman solos su sistema (se llaman igual)",
            l.Sistemas.Count == 2 && l.Mapeo.First(m => m.Clave == "set:ENTREPISO").Escogido == "sistema:ENTREPISO"
            && l.Tableros.First(t => t.Planta.Piso == "PISO 1").Cargas is { CM: 180, CVMax: 250 } && l.Tableros.First(t => t.Planta.Piso == "PISO 2").Cargas is { CM: 330, CVMax: 100 });
        var (r2, c2) = Copia(carpetaHojas, carpeta, "losa-patrones.xlsx", Modelo(), "{\"map\":{\"set:ENTREPISO\":\"\"}}");
        var l2 = LosasEnLaVista.Leer(c2, LosasEnLaVista.HojaDosDirecciones)!;
        Check("y si el usuario escoge «por sus patrones», van los de ETABS (CM 160, CV 190)", l2.Tableros.First(t => t.Planta.Piso == "PISO 1").Cargas is { CM: 160, CVMax: 190 });
        var plantilla = LosasEnLaVista.Leer(LibroCalculo.Abrir(Path.Combine(carpetaHojas, Libro)), LosasEnLaVista.HojaDosDirecciones)!;
        Check("la carpeta de las plantillas no cuenta (sus libros traen datos de ejemplo)", plantilla.Sistemas.Count == 0);
    }

    // ------------------------------------------------------------------------------------ 3. la memoria

    private static (ProyectoMemoria P, string Ruta) Memoria(string carpetaHojas, string carpeta, LosasDelModelo? modelo, string clave = "losa-dos-direcciones", string? ajustes = null)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE LOSAS" });
        var e = CatalogoMemoria.Buscar(clave)!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
        var ruta = ArchivoMemoria.Absoluta(carpeta, rel);
        var calc = LibroCalculo.Abrir(ruta);
        calc.PonerLosas(modelo);

        if (ajustes is not null)
        {
            calc.Escribir(LosasEnLaVista.HojaDelLibro(calc.Hojas.Select(h => h.Nombre).ToList())!, LibroCalculo.FilaDeDatos, AjustesDeLosas.Columna, ajustes, out _);
        }

        calc.Guardar(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(e, fmt.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), e.Titulo, e.Capitulo);
        return (p, ruta);
    }

    private static List<BloqueDibujo> DeLosas(MemoriaArmada doc) => doc.Cuerpo.OfType<BloqueDibujo>().Where(b => b.Figura.Huella.Contains("|planta|", StringComparison.Ordinal)
        || b.Figura.Huella.Contains("|tablero|", StringComparison.Ordinal) || b.Figura.Huella.Contains("|tabla|", StringComparison.Ordinal) || b.Figura.Huella.Contains("|nervada|", StringComparison.Ordinal)).ToList();

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        var (p0, _) = Memoria(carpetaHojas, Path.Combine(carpeta, "sin"), null);
        var d0 = new ArmadorMemoria(Path.Combine(carpeta, "sin")).Armar(p0);
        Check("sin leer de ETABS, la hoja va como siempre y sin las figuras de los tableros", DeLosas(d0).Count == 0);

        var (p, ruta) = Memoria(carpetaHojas, carpeta, Modelo());
        Check("la copia con losas leídas ya no cuenta como «datos de ejemplo» (sale en la memoria)",
            !DatosDeEjemplo.EsElEjemplo(ruta, Path.Combine(carpetaHojas, Libro)));
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var f = DeLosas(doc);
        var plantas = f.Where(x => x.Figura.Huella.Contains("|planta|", StringComparison.Ordinal)).ToList();
        var tableros = f.Where(x => x.Figura.Huella.Contains("|tablero|", StringComparison.Ordinal)).ToList();
        var tablas = f.Where(x => x.Figura.Huella.Contains("|tabla|", StringComparison.Ordinal)).ToList();
        Check("la planta de PISO 1 y la de PISO 2, numeradas, en el capítulo 3",
            plantas.Count == 2 && plantas[0].Pie.StartsWith("Planta de PISO 1", StringComparison.Ordinal) && plantas.All(x => x.Numero.StartsWith("3.", StringComparison.Ordinal)),
            string.Join(" | ", f.Select(x => x.Numero + " " + x.Pie)));
        // Ronda 28: un tablero por piso (el más crítico), sin número (fuera del índice), y el resumen como tabla de Word.
        Check("un dibujo por piso (el tablero más crítico de PISO 1 y el de PISO 2), sin número ni lugar en el índice",
            tableros.Count == 2 && tableros.All(x => x.Numero.Length == 0 && !doc.Figuras.Contains(x)) && tableros[0].Pie.Contains("el más crítico de PISO 1", StringComparison.Ordinal),
            string.Join(" | ", tableros.Select(x => x.Pie)));
        Check("la tabla de resultados: una tabla de Word con los 29 tableros (y su encabezado), con sus notas",
            tablas.Count == 1 && tablas[0].Figura.Tabla?.Filas.Count == 30 && tablas[0].Figura.Notas.Count >= 2 && tablas[0].Figura.Escenas.Count == 0);
        Check("la planta y los tableros del tamaño de dos por hoja; la tabla a todo lo ancho",
            plantas.Concat(tableros).All(x => x.Figura.DosPorHoja) && !tablas[0].Figura.DosPorHoja);
        var i = doc.Cuerpo.FindIndex(b => b is BloqueDibujo bd && bd == plantas[0]);
        Check("van después de los cálculos de la hoja", i > 0 && doc.Cuerpo.Take(i).Any(b => b is BloqueTabla or BloqueImagen or BloqueCroquis or BloqueImagenCalculo));

        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "memoria.html"), GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        Check("en la vista previa: las figuras con su pie (los tableros, sin «Fig.»)",
            f.All(x => html.Contains((x.Numero.Length > 0 ? "Fig. " + x.Numero + " " : ">") + x.Pie, StringComparison.Ordinal)));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        using var z = ZipFile.OpenRead(docx);
        var w = new StreamReader(z.GetEntry("word/document.xml")!.Open()).ReadToEnd();
        var extents = Regex.Matches(w, "<wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>(?:(?!</w:p>).)*?name=\"Figura ([0-9.]+)\"", RegexOptions.Singleline)
            .ToDictionary(m => m.Groups[3].Value, m => (long.Parse(m.Groups[1].Value, Inv) / 12700.0, long.Parse(m.Groups[2].Value, Inv) / 12700.0));
        var malas = plantas.Where(x => !extents.TryGetValue(x.Numero, out var e) || e.Item2 > DosPorHoja.AltoMaximoPt(x.Pie) + 0.5 || e.Item1 > DosPorHoja.AnchoUtilPt + 0.5).ToList();
        var sinNumero = Regex.Matches(w, "<wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>(?:(?!</w:p>).)*?name=\"Figura sin número", RegexOptions.Singleline).Select(m => long.Parse(m.Groups[2].Value, Inv) / 12700.0).ToList();
        Check("en el Word: cada planta como imagen numerada y los tableros sin número, todos del alto en que caben dos por hoja (con su pie y su texto)",
            plantas.All(x => extents.ContainsKey(x.Numero)) && malas.Count == 0 && sinNumero.Count == 2
            && sinNumero.Zip(tableros).All(x => x.First <= DosPorHoja.AltoMaximoPt(x.Second.Pie, notas: x.Second.Figura.Notas) + 0.5),
            string.Join(" | ", malas.Select(x => x.Numero + (extents.TryGetValue(x.Numero, out var e) ? $" {e.Item1:0}×{e.Item2:0}" : " sin"))) + " · " + string.Join(", ", sinNumero.Select(v => v.ToString("0", Inv))));

        // Las escenas para mirarlas (la demo las pasa a PNG).
        foreach (var x in f.Where(x => x.Figura.Escenas.Count > 0).Take(4))
        {
            File.WriteAllText(Path.Combine(carpeta, "figura-" + (x.Numero.Length > 0 ? x.Numero : "tablero-" + x.Figura.Huella.Split('|')[^1].Replace('/', '_')) + ".svg"), SvgDeEscena.Escribir(x.Figura.Escenas[0]));
        }

        var dib = tableros[0].Figura.Escenas[0];
        var textos = dib.Primitivas.OfType<Texto>().Select(t => t.Cadena).ToList();
        Check("el dibujo del tablero acota a1 y a2, dice los momentos de cada borde y el armado, y achura los bordes continuos",
            textos.Any(t => t.StartsWith("a2 = ", StringComparison.Ordinal)) && textos.Any(t => t.StartsWith("a1 = ", StringComparison.Ordinal))
            && textos.Count(t => t.Contains("M− = ", StringComparison.Ordinal)) == 4 && textos.Any(t => t.StartsWith("M+ corto", StringComparison.Ordinal))
            && dib.Primitivas.Any(pr => pr.Capa == "achurado") && dib.Primitivas.Any(pr => pr.Capa == "franjas"));
        var planta = plantas[0].Figura.Escenas[0];
        Check("la planta numera los 25 tableros de PISO 1 y pinta cada uno por su estado, con leyenda, cotas y apoyos",
            Enumerable.Range(1, 25).All(n => planta.Primitivas.OfType<Texto>().Any(t => t.Cadena == "T-" + n)) && planta.Primitivas.Count(pr => pr.Capa == "tableros") == 25
            && planta.Primitivas.Any(pr => pr.Capa == "leyenda") && planta.Primitivas.Any(pr => pr.Capa == "cotas") && planta.Primitivas.Any(pr => pr.Capa == "apoyos"));
    }

    // ------------------------------------------------------------------------------------ 4. la nervada

    private static void LaNervada(string carpetaHojas, string carpeta)
    {
        var (r, c) = Copia(carpetaHojas, carpeta, "nervada.xlsx", ModeloNervado(), libro: LibroNervada);
        var a = App(c, r, LosasEnLaVista.HojaNervada);
        var l = a.Losas;
        var html = GeneradorApp.Html(a, "Nervada", new[] { "RESUMEN" }, false);
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html);
        Check("la nervada: el apartado en RESUMEN con los 9 tableros reticulares de 8 × 8 m",
            l is { Nervada: true } && l.Tableros.Count == 9 && l.Tableros.All(t => t.DatosNervada is { L1: 8, L2: 8, Peralte: 35, Separacion: 75 }));
        var centro = l!.Tableros.First(t => t.Clave == "NIVEL 1/5");
        Check("el del centro es interior y el de la esquina, de esquina (con 3 claros continuos en cada dirección)",
            centro.DatosNervada!.Tipo == TipoDeTableroNervado.Interior && l.Tableros.First(t => t.Clave == "NIVEL 1/1").DatosNervada!.Tipo == TipoDeTableroNervado.DeEsquina
            && centro.DatosNervada.ClarosContinuos == 3);
        Check("las nervaduras de flexión de todos cumplen con las varillas que propone CadLink",
            l.Tableros.All(t => t.Nervada!.Revisiones.Where(x => x.Hoja == "FLEXION" && x.Concepto.StartsWith("Nervadura", StringComparison.Ordinal)).All(x => x.Cumple)),
            string.Join("; ", l.Tableros.SelectMany(t => t.Nervada!.Revisiones.Where(x => !x.Cumple).Select(x => t.Nombre + " " + x.Concepto))));
        Check("DATOS, GEOMETRIA y las demás hojas no llevan el apartado", App(c, r, "DATOS").Losas is null && App(c, r, "GEOMETRIA").Losas is null);

        var (p, _) = Memoria(carpetaHojas, Path.Combine(carpeta, "memoria"), ModeloNervado(), "losa-nervada");
        var doc = new ArmadorMemoria(Path.Combine(carpeta, "memoria")).Armar(p);
        var f = DeLosas(doc);
        Check("en la memoria: la planta, el corte de la nervadura de cada tipo y la tabla de resultados",
            f.Count(x => x.Figura.Huella.Contains("|planta|", StringComparison.Ordinal)) == 1 && f.Any(x => x.Figura.Huella.Contains("|nervada|", StringComparison.Ordinal))
            && f.Count(x => x.Figura.Huella.Contains("|tabla|", StringComparison.Ordinal)) == 1, string.Join(" | ", f.Select(x => x.Pie)));

        foreach (var x in f.Where(x => x.Figura.Huella.Contains("|nervada|", StringComparison.Ordinal)).Take(1))
        {
            File.WriteAllText(Path.Combine(carpeta, "corte.svg"), SvgDeEscena.Escribir(x.Figura.Escenas[0]));
            var textos = x.Figura.Escenas[0].Primitivas.OfType<Texto>().Select(t => t.Cadena).ToList();
            Check("el corte acota h, t, bw y s y dice las varillas por nervadura",
                textos.Any(t => t.StartsWith("h = 35", StringComparison.Ordinal)) && textos.Any(t => t.StartsWith("s = 75", StringComparison.Ordinal))
                && textos.Any(t => t.StartsWith("bw = 15", StringComparison.Ordinal)) && textos.Any(t => t.StartsWith("X: sup.", StringComparison.Ordinal)));
        }
    }

    // ------------------------------------------------------------------------------------ 5. el panel

    private static void ElPanel(string carpetaHojas, string carpeta)
    {
        var panel = ApartadosDeHojas.Armar(Directory.GetFiles(carpetaHojas));
        var piso = panel.Apartados.First(x => x.Clave == "piso").Elementos;
        Check("en «Sistema de piso» ya no sale la losa maciza de la empresa; queda una «Losa maciza en dos direcciones» y la nervada, las dos con «lee de ETABS»",
            piso.All(e => e.Clave != "losa-maciza") && piso.Count(e => e.Titulo == "Losa maciza en dos direcciones") == 1
            && piso.First(e => e.Clave == "losa-dos-direcciones").Descripcion.Contains("ETABS", StringComparison.Ordinal)
            && piso.First(e => e.Clave == "losa-nervada").Descripcion.Contains("ETABS", StringComparison.Ordinal));
        Check("y su libro no entra como «libro nuevo» (sigue en el catálogo)", panel.LibrosNuevos.Count == 0 && CatalogoMemoria.Buscar("losa-maciza") is not null);

        // Una memoria vieja con la losa maciza de la empresa: se arma como siempre.
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "MEMORIA VIEJA" });
        var e = CatalogoMemoria.Buscar("losa-maciza")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
        var s = EditorMemoria.AgregarHoja(p, e, rel, new[] { "RESUMEN" }, e.Titulo, e.Capitulo);
        s.Fuente!.UsarDatosDeEjemplo = true;
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        Check("una memoria que ya traía la losa maciza de la empresa la sigue armando (su RESUMEN en el capítulo 3)",
            doc.Cuerpo.OfType<BloqueTitulo>().Any(t => t.Texto.Contains("LOSA MACIZA DE CONCRETO", StringComparison.Ordinal))
            && doc.Cuerpo.Any(b => b is BloqueTabla or BloqueImagen or BloqueImagenCalculo), string.Join(" | ", doc.Cuerpo.OfType<BloqueTitulo>().Select(t => t.Texto)));
    }

    /// <summary>«dotnet run -- losas27-demo CARPETA»: la vista, la memoria y las figuras para mirarlas.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        Todo(carpetaHojas, carpeta, (q, ok, d) => Console.WriteLine((ok ? "  OK    " : "  FALLA ") + q + (ok || d.Length == 0 ? string.Empty : "  -> " + d)));
        Console.WriteLine(" Salida en " + carpeta);
        return 0;
    }
}
