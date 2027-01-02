using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [42] RONDA 27: EL ANÁLISIS DE CARGAS HECHO DESDE CERO (EL LIBRO «2. ANALISIS DE CARGAS - NTC 2023.xlsx»)
//
//  1. El libro: un .xlsx sin macros, con sus seis hojas, que el motor de CadLink calcula completo.
//  2. Las cuentas, a mano: la carga muerta de cada sistema (capas + equipo + 5.1.2), sin el peso propio, la carga viva del
//     destino, wu, los muros y los equipos.
//  3. Los nombres para otros programas (CM_ENTREPISO...) en RESUMEN, y su lista en la misma hoja.
//  4. Con otros datos: el espesor, el destino, el tinaco, un material que no esta y el valor de diseño MÍNIMO.
//  5. TUS MATERIALES en el libro nuevo (BaseDeMateriales con MAT_TUYOS): se ponen, mandan y se leen.
//  6. La vista de la hoja: una tarjeta por sistema con su corte de capas (CapasApp) y su tabla con la lista de materiales.
//  7. El catalogo: el libro nuevo es el de 1.3; el de antes sigue (sus hojas de siempre, su elemento, no es «libro nuevo»).
//  8. La memoria: por sistema su subtitulo, su corte (figura numerada) y su tabla; los equipos y el resumen; Word y vista previa.
//  9. Una memoria con el libro de antes sale como antes (sus hojas como tablas).
// ============================================================================

internal static class PruebaCargas27
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static bool Cerca(double a, double b, double tol = 0.005) => Math.Abs(a - b) <= tol;

    private static double N(LibroCalculo c, string nombre)
    {
        var r = c.RangoDelNombre(nombre);
        return r is { } x && c.Valor(x.Hoja, x.Rango.Fila1, x.Rango.Columna1) is double d ? d : double.NaN;
    }

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var plantilla = Path.Combine(carpetaHojas, CargasNtc2023.Archivo);
        var anterior = Path.Combine(carpetaHojas, CatalogoMemoria.CargasAnterior.Archivo);
        var bytesNuevo = File.ReadAllBytes(plantilla);
        var bytesAnterior = File.ReadAllBytes(anterior);

        ElLibro(plantilla);
        LasCuentas(plantilla);
        LosNombres(plantilla);
        OtrosDatos(plantilla);
        TusMateriales(plantilla, Path.Combine(salida, "materiales"));
        LaVista(plantilla);
        ElCatalogo(carpetaHojas, anterior);
        LaMemoria(carpetaHojas, Path.Combine(salida, "memoria"));
        LaMemoriaDeAntes(carpetaHojas, Path.Combine(salida, "antes"));
        Check("[42] las plantillas de cargas (la nueva y la de antes) no cambiaron (byte a byte)",
            File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(bytesNuevo) && File.ReadAllBytes(anterior).AsSpan().SequenceEqual(bytesAnterior));
    }

    // ------------------------------------------------------------------------------------ 1

    private static void ElLibro(string plantilla)
    {
        using (var z = ZipFile.OpenRead(plantilla))
        {
            Check("[42.1] «2. ANALISIS DE CARGAS - NTC 2023.xlsx» es un .xlsx sin macros (sin xl/vbaProject.bin)",
                Path.GetExtension(plantilla) == ".xlsx" && z.GetEntry("xl/vbaProject.bin") is null && z.GetEntry("xl/workbook.xml") is not null);
        }

        var calc = LibroCalculo.Abrir(plantilla);
        Check("[42.1] el motor de CadLink lo calcula completo (sin funciones que no conozca ni fórmulas que no entienda)",
            calc.CalculaTodo && calc.NoSoportadas.Count == 0 && calc.Invalidas.Count == 0, string.Join(", ", calc.NoSoportadas.Concat(calc.Invalidas)));
        var cmp = calc.CompararConExcel(20);
        Check("[42.1] lo guardado en el libro es lo que calcula CadLink (tools/recalcular-libro)", cmp.Diferentes.Count == 0 && cmp.Iguales > 900,
            $"{cmp.Iguales} iguales, {cmp.Diferentes.Count} distintos");
        var fmt = LibroConFormato.Abrir(plantilla);
        Check("[42.1] sus hojas, en orden: DATOS, LOSAS, MUROS, EQUIPOS, RESUMEN y MATERIALES, todas a la vista",
            fmt.Hojas.Select(h => h.Nombre).SequenceEqual(new[] { "DATOS", "LOSAS", "MUROS", "EQUIPOS", "RESUMEN", "MATERIALES" }) && fmt.Hojas.All(h => !h.Oculta)
            && CargasNtc2023.EsLibro(fmt) && CargasNtc2023.EsLibro(calc));
        Check("[42.1] sin columnas ocultas ni celdas de ayuda: ninguna hoja oculta columnas",
            fmt.Hojas.All(h => fmt.Hoja(h.Nombre)!.ColumnasOcultas.Count == 0));
        var losas = fmt.Hojas.First(h => h.Nombre == "LOSAS");
        Check("[42.1] LOSAS: un área de impresión por sistema (cinco, una hoja cada una); MUROS, dos",
            losas.AreaDeImpresion.Count == 5 && fmt.Hojas.First(h => h.Nombre == "MUROS").AreaDeImpresion.Count == 2, $"{losas.AreaDeImpresion.Count}");
    }

    // ------------------------------------------------------------------------------------ 2

    private static void LasCuentas(string plantilla)
    {
        var c = LibroCalculo.Abrir(plantilla);
        c.Recalcular();

        // Entrepiso: loseta 0.02 × 2 600 = 52; mortero 0.02 × 2 200 = 44; losa 0.10 × 2 400 = 240; yeso 0.02 × 1 800 = 36;
        // instalaciones 20; plafón 20; 5.1.2: 20 + 20.
        Check("[42.2] entrepiso: CM = 52 + 44 + 240 + 36 + 20 + 20 + 40 = 452 kg/m²; sin el peso propio 452 − 240 = 212",
            Cerca(N(c, "CM_ENTREPISO"), 452) && Cerca(N(c, "PP_ENTREPISO"), 240) && Cerca(N(c, "CMSP_ENTREPISO"), 212), $"{N(c, "CM_ENTREPISO")}");
        Check("[42.2] entrepiso (habitación): Wm = 190, Wa = 100, W = 80; wu = 1.3 × 452 + 1.5 × 190 = 872.6 kg/m²",
            Cerca(N(c, "CVMAX_ENTREPISO"), 190) && Cerca(N(c, "CVINST_ENTREPISO"), 100) && Cerca(N(c, "CVMED_ENTREPISO"), 80) && Cerca(N(c, "WU_ENTREPISO"), 872.6),
            $"{N(c, "WU_ENTREPISO")}");
        Check("[42.2] baños: 52 + 36 + 110 + 180 + 240 + 20 + 20 + 40 = 698; escalera: 52 + 27 + 204 + 240 + 27 + 15 + 40 = 605 (Wm = 350)",
            Cerca(N(c, "CM_BANOS"), 698) && Cerca(N(c, "CM_ESCALERA"), 605) && Cerca(N(c, "CVMAX_ESCALERA"), 350), $"{N(c, "CM_BANOS")} {N(c, "CM_ESCALERA")}");
        var tinaco = 2 * 1125 / 9.76;
        Check("[42.2] azotea: 6.25 + 84 + 240 + 36 + 20 + 20 + 40 = 446.25 (Wm = 100, Wa = 70); con tinaco: 344.25 + 2 × 1 125 / 9.76 + 40 = 614.78",
            Cerca(N(c, "CM_AZOTEA"), 446.25) && Cerca(N(c, "CVMAX_AZOTEA"), 100) && Cerca(N(c, "CVINST_AZOTEA"), 70)
            && Cerca(N(c, "CM_AZOTEA_TINACO"), 344.25 + tinaco + 40, 1e-6), $"{N(c, "CM_AZOTEA_TINACO")}");
        Check("[42.2] muro de tabique: 27 + 0.14 × 1 500 + 27 = 264 kg/m², por 2.50 m = 660 kg/m; de block: 27 + 120 + 27 = 174 kg/m², 435 kg/m",
            Cerca(N(c, "PESO_MURO1"), 264) && Cerca(N(c, "CARGA_MURO1"), 660) && Cerca(N(c, "PESO_MURO2"), 174) && Cerca(N(c, "CARGA_MURO2"), 435));
        Check("[42.2] equipos: 2 tinacos de 1 125 kg = 2 250 kg sobre 9.76 m² = 230.53 kg/m²; el calentador, 200 kg en 6.45 m² = 31.01 kg/m²",
            Cerca(N(c, "P_EQUIPO1"), 2250) && Cerca(N(c, "W_EQUIPO1"), tinaco, 1e-6) && Cerca(N(c, "W_EQUIPO2"), 200 / 6.45, 1e-6));
    }

    // ------------------------------------------------------------------------------------ 3

    /// <summary>Los nombres que leen los otros programas (el diseño de la losa de la ronda 27 los usa).</summary>
    internal static IEnumerable<string> NombresPublicos() =>
        CargasNtc2023.ClavesDeLosas.SelectMany(k => CargasNtc2023.NombresDeLosas.Select(n => n.Prefijo + "_" + k))
            .Concat(CargasNtc2023.ClavesDeMuros.SelectMany(k => new[] { "PESO_" + k, "ALTURA_" + k, "CARGA_" + k }))
            .Concat(CargasNtc2023.ClavesDeEquipos.SelectMany(k => new[] { "P_" + k, "W_" + k }));

    private static void LosNombres(string plantilla)
    {
        var c = LibroCalculo.Abrir(plantilla);
        var nombres = NombresPublicos().ToList();
        var faltan = nombres.Where(n => c.RangoDelNombre(n) is not { Hoja: "RESUMEN" } r || r.Rango.Filas != 1 || r.Rango.Columnas != 1).ToList();
        Check($"[42.3] los {nombres.Count} nombres para otros programas (CM_ENTREPISO, CVMAX_AZOTEA, CARGA_MURO1, W_EQUIPO1…) son una celda de RESUMEN",
            nombres.Count == 49 && faltan.Count == 0, string.Join(", ", faltan));
        var textos = new HashSet<string>(StringComparer.Ordinal);
        for (var f = 1; f <= 120; f++)
        {
            for (var col = 2; col <= 10; col++)
            {
                if (c.Valor("RESUMEN", f, col) is string t)
                {
                    textos.Add(t);
                }
            }
        }

        Check("[42.3] RESUMEN trae la lista de esos nombres con lo que es cada uno (el comentario del libro para quien lo lea)",
            nombres.All(textos.Contains) && textos.Any(t => t.Contains("'2. ANALISIS DE CARGAS - NTC 2023.xlsx'!CM_ENTREPISO", StringComparison.Ordinal)));
        Check("[42.3] NOMBRE_ENTREPISO da el nombre que escribió el usuario («Entrepiso»)",
            c.RangoDelNombre("NOMBRE_ENTREPISO") is { } r && Equals(c.Valor(r.Hoja, r.Rango.Fila1, r.Rango.Columna1), "Entrepiso"));
    }

    // ------------------------------------------------------------------------------------ 4

    private static (string Hoja, int Fila, int Col) Celda(LibroCalculo c, string nombre, int df = 0, int dc = 0)
    {
        var r = c.RangoDelNombre(nombre)!.Value;
        return (r.Hoja, r.Rango.Fila1 + df, r.Rango.Columna1 + dc);
    }

    private static void OtrosDatos(string plantilla)
    {
        var c = LibroCalculo.Abrir(plantilla);

        // La losa (tercera capa del entrepiso) de 12 cm: 48 kg/m² mas de CM, igual sin el peso propio.
        var losa = Celda(c, "CAPAS_ENTREPISO", 2, 1);
        c.Escribir(losa.Hoja, losa.Fila, losa.Col, "0.12", out _);
        Check("[42.4] la losa de 12 cm: CM = 452 + 48 = 500 y la carga sin el peso propio sigue en 212", Cerca(N(c, "CM_ENTREPISO"), 500) && Cerca(N(c, "CMSP_ENTREPISO"), 212),
            $"{N(c, "CM_ENTREPISO")}");

        var dest = Celda(c, "DESTINO_ENTREPISO");
        c.Escribir(dest.Hoja, dest.Fila, dest.Col, "Oficinas, despachos y laboratorios", out _);
        Check("[42.4] destino oficinas: Wm = 250, Wa = 180, W = 100", Cerca(N(c, "CVMAX_ENTREPISO"), 250) && Cerca(N(c, "CVINST_ENTREPISO"), 180) && Cerca(N(c, "CVMED_ENTREPISO"), 100));

        var eq = Celda(c, "EQUIPO_AZOTEA_TINACO", 0, 1);
        c.Escribir(eq.Hoja, eq.Fila, eq.Col, "NINGUNO", out _);
        Check("[42.4] la azotea sin el tinaco: 344.25 + 40 = 384.25", Cerca(N(c, "CM_AZOTEA_TINACO"), 384.25), $"{N(c, "CM_AZOTEA_TINACO")}");

        var otra = Celda(c, "CAPAS_BANOS", 7, 0);
        c.Escribir(otra.Hoja, otra.Fila, otra.Col, "Material que no existe", out _);
        var nota = c.Valor(otra.Hoja, otra.Fila, 7);
        Check("[42.4] un material que no está en MATERIALES pesa 0 y la capa lo dice («No está en MATERIALES»)",
            Cerca(N(c, "CM_BANOS"), 698) && nota is string t && t.StartsWith("No está en MATERIALES", StringComparison.Ordinal), $"{nota}");

        // Basalto (NTC, 2.35 a 2.6 t/m³) en el entrepiso: con MÍNIMO pesa 2 350 kg/m³.
        var cap = Celda(c, "CAPAS_ENTREPISO", 6, 0);
        c.Escribir(cap.Hoja, cap.Fila, cap.Col, "Basalto", out _);
        c.Escribir(cap.Hoja, cap.Fila, cap.Col + 1, "0.05", out _);
        var maximo = N(c, "CM_ENTREPISO");
        var valor = Celda(c, "MAT_VALOR");
        c.Escribir(valor.Hoja, valor.Fila, valor.Col, "MÍNIMO", out _);
        Check("[42.4] una piedra de la NTC (Basalto, 5 cm): con el MÁXIMO pesa 130 kg/m² y con el MÍNIMO 117.5",
            Cerca(maximo, 500 + 130) && Cerca(N(c, "CM_ENTREPISO"), 500 + 117.5), $"{maximo} → {N(c, "CM_ENTREPISO")}");
    }

    // ------------------------------------------------------------------------------------ 5

    private static void TusMateriales(string plantilla, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var copia = Path.Combine(carpeta, "cargas.xlsx");
        File.Copy(plantilla, copia, true);
        var libro = LibroCalculo.Abrir(copia);
        var tuyos = BaseDeMateriales.RenglonesTuyos(libro);
        Check("[42.5] el libro nuevo tiene base de materiales: 40 renglones de TUS MATERIALES (MAT_TUYOS) al final de MATERIALES y las 195 de la NTC",
            BaseDeMateriales.EsLibroDeCargas(libro) && BaseDeMateriales.HojaDe(libro) == "MATERIALES" && tuyos.Count == 40 && tuyos.All(t => t.Material is null)
            && BaseDeMateriales.DeLaNorma(libro).Count == 195 && BaseDeMateriales.TieneBase(LibroConFormato.Abrir(copia)), $"{tuyos.Count} {BaseDeMateriales.DeLaNorma(libro).Count}");

        var ruta = Path.Combine(carpeta, "materiales-cargas.json");
        var archivo = ArchivoDeMateriales.Leer(ruta);
        archivo.Poner(new MaterialDeBase("Aplanado de yeso", "t/m³", 1.5, 1.5, Nota: "El de la obra"));
        archivo.Poner(new MaterialDeBase("Corcho aglomerado", "t/m³", 0.2, 0.3));
        var u = BaseDeMateriales.Unir(libro, archivo);
        Check("[42.5] tus materiales de tu base entran a TUS MATERIALES y la barra lo dice",
            u.AlLibro.SequenceEqual(new[] { "Aplanado de yeso", "Corcho aglomerado" }) && BaseDeMateriales.Tuyos(libro).Count == 2 && u.FormulasAlDia == 0
            && u.Texto().Contains("en TUS MATERIALES", StringComparison.Ordinal), u.Texto());
        Check("[42.5] … y mandan sobre el catálogo: el aplanado de yeso del entrepiso pesa 0.02 × 1 500 = 30 (452 − 36 + 30 = 446)",
            Cerca(N(libro, "CM_ENTREPISO"), 446), $"{N(libro, "CM_ENTREPISO")}");
        var opciones = libro.Opciones("LOSAS", Celda(libro, "CAPAS_ENTREPISO").Fila, 2) ?? Array.Empty<string>();
        Check("[42.5] la lista de cada capa trae el catálogo, la NTC y los tuyos (sin vacíos)",
            opciones.Contains("Loseta") && opciones.Contains("Basalto") && opciones.Contains("Corcho aglomerado") && opciones.All(o => o.Length > 0), $"{opciones.Count}");
        libro.Guardar(copia);
        var otraVez = LibroCalculo.Abrir(copia);
        Check("[42.5] guardado, el libro los conserva", BaseDeMateriales.Tuyos(otraVez).Select(m => m.Nombre).SequenceEqual(new[] { "Aplanado de yeso", "Corcho aglomerado" }));
    }

    // ------------------------------------------------------------------------------------ 6

    private static void LaVista(string plantilla)
    {
        var calc = LibroCalculo.Abrir(plantilla);
        var fmt = LibroConFormato.Abrir(plantilla);
        var app = AppDeHoja.Armar(calc, fmt, "LOSAS", Path.GetFileName(plantilla));
        var titulos = app.Bloques.Select(b => b.Titulo ?? string.Empty).Where(t => Regex.IsMatch(t, @"^\d\. ")).ToList();
        Check("[42.6] LOSAS como app: una tarjeta por sistema (1. LOSA DE ENTREPISO … 5. LOSA DE AZOTEA CON TINACO)",
            titulos.SequenceEqual(new[] { "1. LOSA DE ENTREPISO", "2. LOSA DE BAÑOS DE ENTREPISO", "3. RAMPA DE ESCALERA", "4. LOSA DE AZOTEA", "5. LOSA DE AZOTEA CON TINACO" }),
            string.Join(" | ", app.Bloques.Select(b => b.Titulo)));
        var bloques = app.Bloques.Where(b => titulos.Contains(b.Titulo ?? string.Empty)).ToList();
        Check("[42.6] … cada una con el corte de sus capas antes de su tabla de capas (Material, Espesor, Peso vol., Carga, Peso propio)",
            bloques.Count == 5 && bloques.All(b => b.Partes.FindIndex(p => p is CapasApp) >= 0 && b.Partes.FindIndex(p => p is CapasApp) < b.Partes.FindIndex(p => p is TablaApp))
            && app.Capas.Count() == 5);
        var tabla = bloques[0].Partes.OfType<TablaApp>().First();
        var material = tabla.Filas[0].OfType<CampoApp>().FirstOrDefault();
        Check("[42.6] … el material de cada capa es una lista (catálogo y NTC) y el espesor un dato",
            material is { EsDato: true, Opciones: { } op } && op.Contains("Loseta") && op.Contains("Basalto")
            && tabla.Filas[0].OfType<CampoApp>().Count(x => x.EsDato) >= 2, $"{material?.Texto}");
        Check("[42.6] … y la carga muerta y la viva como resultados: CM = 452.00 kg/m²",
            bloques[0].Partes.OfType<RenglonApp>().Any(r => r.Etiqueta.StartsWith("CARGA MUERTA, CM", StringComparison.Ordinal) && r.Valores.Any(v => v.Texto.StartsWith("452", StringComparison.Ordinal))),
            string.Join(" | ", bloques[0].Partes.OfType<RenglonApp>().Select(r => r.Etiqueta + " " + string.Join(",", r.Valores.Select(v => v.Texto)))));
        var html = GeneradorApp.Html(app, "Análisis de cargas", new[] { "DATOS", "LOSAS" }, false);
        Check("[42.6] la página: cinco cortes SVG (class=\"capas\") con sus rótulos, sin ids repetidos",
            Regex.Matches(html, "<div class=\"capas\" id=\"capas-").Count == 5 && html.Contains("Loseta · 2.0 cm × 2,600 kg/m³ = 52.00 kg/m²", StringComparison.Ordinal)
            && !html.Contains("id=\"fondo\"", StringComparison.Ordinal) && html.Contains(".capas{", StringComparison.Ordinal));
        var firma = app.Firma;
        var losa = Celda(calc, "CAPAS_ENTREPISO", 2, 1);
        calc.Escribir(losa.Hoja, losa.Fila, losa.Col, "0.12", out _);
        var otra = AppDeHoja.Armar(calc, fmt, "LOSAS", Path.GetFileName(plantilla));
        Check("[42.6] otro espesor cambia el corte y la firma de la página (se vuelve a pintar)", otra.Firma != firma && otra.Capas.First().Huella != app.Capas.First().Huella);
        var muros = AppDeHoja.Armar(calc, fmt, "MUROS", Path.GetFileName(plantilla));
        Check("[42.6] MUROS: dos tarjetas con su corte (el muro de lado, con su altura)", muros.Capas.Count() == 2
            && GeneradorApp.Html(muros, "Análisis de cargas", new[] { "MUROS" }, false).Contains("h = 2.50 m", StringComparison.Ordinal));
        Check("[42.6] las demás hojas no llevan cortes", !AppDeHoja.Armar(calc, fmt, "RESUMEN", "x").Capas.Any() && !AppDeHoja.Armar(calc, fmt, "DATOS", "x").Capas.Any());
    }

    // ------------------------------------------------------------------------------------ 7

    private static void ElCatalogo(string carpetaHojas, string anterior)
    {
        var e = CatalogoMemoria.Buscar("cargas")!;
        Check("[42.7] el libro de 1.3 ANÁLISIS DE CARGAS es el nuevo, con LOSAS, MUROS, EQUIPOS y RESUMEN en la memoria",
            e.Archivo == CargasNtc2023.Archivo && e.HojasPorOmision!.SequenceEqual(new[] { "LOSAS", "MUROS", "EQUIPOS", "RESUMEN" }) && e.Capitulo == "consideraciones"
            && CatalogoMemoria.Hojas.Count(h => h.Clave == "cargas") == 1);
        var viejo = LibroConFormato.Abrir(anterior);
        var propuestas = CatalogoMemoria.HojasPropuestas(e, viejo.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
        Check("[42.7] el de antes sigue en Plantillas/Hojas (CargasAnterior) y, en una memoria que lo trae, con sus hojas de siempre",
            File.Exists(anterior) && CatalogoMemoria.CargasAnterior.Archivo == "2. ANALISIS DE CARGAS.xlsm"
            && propuestas.SequenceEqual(new[] { "CARGAS", "ANALISIS", "MATERIALES", "CARGAS VIVAS" }), string.Join(", ", propuestas));
        var panel = ApartadosDeHojas.Armar(Directory.GetFiles(carpetaHojas));
        Check("[42.7] en «Hojas de cálculo», apartado Análisis: el nuevo y el de antes («cargas:anterior»), y ninguno es «libro nuevo»",
            panel.Buscar("cargas")?.Entrada?.Archivo == CargasNtc2023.Archivo && panel.Buscar(ApartadosDeHojas.ClaveCargasAnterior)?.Entrada == CatalogoMemoria.CargasAnterior
            && panel.LibrosNuevos.All(l => l.Entrada.Archivo != CargasNtc2023.Archivo && l.Entrada.Archivo != CatalogoMemoria.CargasAnterior.Archivo));
    }

    // ------------------------------------------------------------------------------------ 8

    internal static (ProyectoMemoria P, string Libro) Memoria(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CASA CARGAS 27" });
        var e = CatalogoMemoria.Buscar("cargas")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        var s = EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(e, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), e.Titulo, e.Capitulo);
        s.Fuente!.UsarDatosDeEjemplo = true;
        return (p, ArchivoMemoria.Absoluta(carpeta, rel));
    }

    private static List<Bloque> DeLaSeccion(MemoriaArmada doc, string numero)
    {
        var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo t && t.Numero == numero);
        var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
        return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
    }

    private static IEnumerable<string> Textos(TablaMemoria t) => t.Filas.SelectMany(f => f.Celdas).OfType<CeldaTabla>().Select(c => c.Texto);

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        var (p, _) = Memoria(carpetaHojas, carpeta);
        var s = p.Secciones.First(x => x.Plantilla == "cargas");
        var numero = EditorMemoria.NumerarVisibles(p)[s];
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var b = DeLaSeccion(doc, numero);
        var subtitulos = b.OfType<BloqueParrafo>().Where(x => x.Tipo == TipoParrafo.Subtitulo).Select(x => x.Texto).ToList();
        Check($"[42.8] {numero} ANÁLISIS DE CARGAS: un subtítulo por sistema que el proyecto tiene (los 5 de piso y el muro de tabique; el de block dice NO), los equipos y el RESUMEN",
            subtitulos.SequenceEqual(new[]
            {
                "Análisis de cargas: Entrepiso", "Análisis de cargas: Baños de entrepiso", "Análisis de cargas: Escaleras", "Análisis de cargas: Azotea",
                "Análisis de cargas: Azotea con tinaco", "Análisis de cargas: Muro de tabique de 14 cm", "Tinacos y equipos", "RESUMEN",
            }), string.Join(" | ", subtitulos));
        var figuras = b.OfType<BloqueDibujo>().ToList();
        Check("[42.8] … cada sistema con el corte de sus capas: seis figuras numeradas del capítulo 1, en el índice de figuras",
            figuras.Count == 6 && figuras.All(f => f.Numero.StartsWith("1.", StringComparison.Ordinal) && doc.Figuras.Contains(f))
            && figuras[0].Pie == "Entrepiso: capas de la losa y sus cargas" && figuras[5].Pie == "Muro de tabique de 14 cm: capas del muro y su carga",
            string.Join(" | ", figuras.Select(f => f.Numero + " " + f.Pie)));
        var tablas = b.OfType<BloqueTabla>().Select(x => x.Tabla).ToList();
        var entrepiso = tablas.FirstOrDefault();
        var t0 = entrepiso is null ? new List<string>() : Textos(entrepiso).ToList();
        Check("[42.8] … y su tabla sin renglones vacíos: Material | Espesor | Peso vol. | Carga, las 6 capas, Σ, 5.1.2, CM = 452.00, la carga viva y wu = 872.60",
            tablas.Count == 6 + 1 + 2 && entrepiso is not null && t0.Take(4).SequenceEqual(new[] { "Material", "Espesor (m)", "Peso vol. (kg/m³)", "Carga (kg/m²)" })
            && t0.Contains("Losa de concreto (peso propio)") && t0.Contains("CARGA MUERTA, CM") && t0.Contains("452.00") && t0.Contains("212.00")
            && t0.Contains("Carga viva máxima, Wm") && t0.Contains("190.00") && t0.Contains("872.60")
            && t0.Any(x => x == "Carga muerta adicional: losa colada en el lugar (NTC-CyA 2023, 5.1.2)")
            && entrepiso.Filas.All(f => f.Celdas.OfType<CeldaTabla>().Any(c => c.Texto.Length > 0)), string.Join(" | ", t0));
        var resumen = tablas[^2];
        Check("[42.8] el RESUMEN: los cinco sistemas de piso con CM, CM sin peso propio (ETABS), Wm, Wa, W y wu, y los muros con su carga lineal",
            Textos(resumen).Take(7).SequenceEqual(new[] { "Sistema", "CM", "CM sin peso propio (ETABS)", "Wm (máxima)", "Wa (instantánea)", "W (media)", "wu (diseño)" })
            && resumen.Filas.Count == 6 && Textos(resumen).Contains("Azotea con tinaco") && Textos(resumen).Contains("614.78")
            && Textos(tablas[^1]).Contains("660.00") && !Textos(tablas[^1]).Contains("Muro de block de 15 cm"));
        Check("[42.8] la tabla del tinaco dice de dónde sale (2 × 1 125 kg / 9.76 m² = 230.53 kg/m²)",
            Textos(tablas[6]).Contains("Tinaco de 1 100 L (lleno)") && Textos(tablas[6]).Contains("2,250") && Textos(tablas[6]).Contains("230.53")
            && !Textos(tablas[6]).Any(x => x.Contains("Tanque de gas", StringComparison.Ordinal)));
        Check("[42.8] sin avisos de la sección (ni fórmulas sin resultado)", !doc.Avisos.Any(a => a.StartsWith(numero + " ", StringComparison.Ordinal)),
            string.Join(" | ", doc.Avisos));

        var docx = Path.Combine(carpeta, "cargas.docx");
        GeneradorWord.Escribir(doc, docx);
        string w;

        using (var z = ZipFile.OpenRead(docx))
        {
            using var sr = new StreamReader(z.GetEntry("word/document.xml")!.Open());
            w = sr.ReadToEnd();
            Check("[42.8] en el Word: las seis figuras como EMF y las tablas como tablas de Word (Arial, el total en azul sobre DDEBF7)",
                z.Entries.Count(x => x.FullName.StartsWith("word/media/", StringComparison.Ordinal) && x.FullName.EndsWith(".emf", StringComparison.Ordinal)) >= 6
                && w.Contains("Análisis de cargas: Entrepiso", StringComparison.Ordinal) && w.Contains("CARGA MUERTA, CM", StringComparison.Ordinal)
                && w.Contains("w:fill=\"DDEBF7\"", StringComparison.Ordinal) && w.Contains("w:color w:val=\"1F4E79\"", StringComparison.Ordinal));
        }

        PruebaVistas25.RevisarSaltos(w, "[42.8] el Word de 1.3");
        var html = GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados());
        Check("[42.8] en la vista previa: los cortes como SVG con su pie y las mismas tablas",
            Regex.Matches(html, "class=\"dibujo-cadlink\"").Count >= 6 && html.Contains("Entrepiso: capas de la losa y sus cargas", StringComparison.Ordinal)
            && html.Contains("Loseta · 2.0 cm × 2,600 kg/m³ = 52.00 kg/m²", StringComparison.Ordinal) && html.Contains("CARGA MUERTA, CM", StringComparison.Ordinal));
        Check("[42.8] en Windows no se le piden a Excel imágenes de esas hojas (las pinta CadLink)",
            new ArmadorMemoria(carpeta).PedidosDeImagen(p).All(x => !CargasEnLaMemoria.LaPintaCadLink(x.Hoja)));
    }

    // ------------------------------------------------------------------------------------ 9

    private static void LaMemoriaDeAntes(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CARGAS DE ANTES" });
        var e = CatalogoMemoria.CargasAnterior;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        var s = EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(CatalogoMemoria.Buscar("cargas"), libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), e.Titulo, e.Capitulo);
        s.Fuente!.UsarDatosDeEjemplo = true;
        s.Fuente.ComoImagen = false;
        var numero = EditorMemoria.NumerarVisibles(p)[s];
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var b = DeLaSeccion(doc, numero);
        Check($"[42.9] una memoria con el libro de antes: {numero} en su lugar, con sus hojas de siempre como tablas (sin cortes de CadLink)",
            s.Plantilla == "cargas" && s.Fuente.Hojas.Select(h => h.Nombre).SequenceEqual(new[] { "CARGAS", "ANALISIS", "MATERIALES", "CARGAS VIVAS" })
            && b.OfType<BloqueTabla>().Count() >= 4 && !b.OfType<BloqueDibujo>().Any() && b.OfType<BloqueTabla>().Any(t => t.Tabla.Hoja == "ANALISIS"),
            string.Join(" | ", b.Select(x => x.GetType().Name)));
    }

    // ------------------------------------------------------------------------------------ la demo

    /// <summary>«dotnet run -- cargas27-demo [carpeta]»: la vista de LOSAS y MUROS, los cortes y la memoria (HTML y Word) para verlos.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var plantilla = Path.Combine(carpetaHojas, CargasNtc2023.Archivo);
        var calc = LibroCalculo.Abrir(plantilla);
        var fmt = LibroConFormato.Abrir(plantilla);
        var hojas = fmt.Hojas.Select(h => h.Nombre).ToList();

        foreach (var hoja in new[] { "LOSAS", "MUROS", "RESUMEN", "DATOS" })
        {
            var app = AppDeHoja.Armar(calc, fmt, hoja, Path.GetFileName(plantilla));
            File.WriteAllText(Path.Combine(carpeta, $"cargas27-app-{hoja.ToLowerInvariant()}.html"), GeneradorApp.Html(app, "2. ANALISIS DE CARGAS - NTC 2023", hojas, false),
                new UTF8Encoding(false));
        }

        foreach (var s in CargasNtc2023.Leer(calc)!.Sistemas)
        {
            File.WriteAllText(Path.Combine(carpeta, $"cargas27-corte-{s.Clave.ToLowerInvariant()}.svg"), SvgDeEscena.Escribir(CargasNtc2023.Dibujo(s)));
        }

        var dir = Path.Combine(carpeta, "memoria");
        var (p, _) = Memoria(carpetaHojas, dir);
        var doc = new ArmadorMemoria(dir).Armar(p);
        File.WriteAllText(Path.Combine(carpeta, "cargas27-memoria.html"), GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()),
            new UTF8Encoding(false));
        GeneradorWord.Escribir(doc, Path.Combine(carpeta, "cargas27-memoria.docx"));
        Console.WriteLine("Escrito en " + carpeta);
        return 0;
    }
}
