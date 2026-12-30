using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [22] LA MEMORIA LLEVA SOLO LO DEL MODELO, LAS LOSAS JUNTAS, LOS CROQUIS SIN NUMERO Y LAS CAPTURAS
//       COMO IMAGEN
//
//  1. La regla de los datos de ejemplo (Proyecto/DatosDeEjemplo.cs): cada libro de Plantillas/Hojas,
//     recien copiado, es el ejemplo; volver a guardarlo con otros resultados, renglones ocultos u otro
//     formato sigue siendo el ejemplo; un dato escrito, una formula forzada, lo que deja una macro en una
//     hoja de datos o lo que Excel tiene en pantalla sin guardar ya no lo son.
//  2. Una memoria con libros de ejemplo y llenos: los de ejemplo no salen (ni sus tablas, ni su titulo, ni
//     su numero), queda el aviso donde irian (no en el Word), la numeracion corre sin huecos, y una seccion
//     de ejemplo con texto o «aparece siempre» sale con su texto y el aviso, sin calculos.
//  3. «Si junta las losas aunque sean del mismo libro»: dos copias de LOSA MACIZA son una sola 3.1, con
//     el nombre de sus tableros como subtitulo; dos de LOSA EN UNA DIRECCION, la 3.2; las figuras siguen
//     la numeracion del capitulo 3. Los subtitulos de los cinco libros de losas.
//  4. Los croquis van sin numero y fuera del indice de figuras, aunque la seccion tenga figuras.
//  5. «CAPTURAS DE HOJAS A WORD» como imagen: las rutinas de M9_Capturas_Word de Rev. Muros.Mampo (las de
//     la macro, tal cual) con dos rangos de TRABE: el .docx lleva un EMF por captura (que lee LectorEmf,
//     con los textos de la hoja), ninguna tabla, al ancho que le pone la macro y una por pagina.
// ============================================================================

internal static class PruebaMemoriaDelModelo
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        LaRegla(carpetaHojas, Limpia(Path.Combine(salida, "regla")));
        LaMemoria(carpetaHojas, Limpia(Path.Combine(salida, "Memoria con libros de ejemplo")));
        LasLosas(carpetaHojas, Limpia(Path.Combine(salida, "Dos losas del mismo libro")));
        LosCroquis(carpetaHojas, Limpia(Path.Combine(salida, "Croquis sin número")));
        LasCapturas(carpetaHojas, Limpia(Path.Combine(salida, "capturas")));
    }

    private static string Limpia(string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    // ------------------------------------------------------------------------------------ 1. la regla

    private static void LaRegla(string carpetaHojas, string carpeta)
    {
        var entradas = CatalogoMemoria.Hojas.Where(e => e.Archivo.Length > 0).ToList();
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var malas = new List<string>();

        foreach (var e in entradas)
        {
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, e.Archivo), carpeta);

            if (DatosDeEjemplo.Diferencia(ArchivoMemoria.Absoluta(carpeta, rel), Path.Combine(carpetaHojas, e.Archivo)) is { } d)
            {
                malas.Add($"{e.Archivo}: {d}");
            }
        }

        Check($"cada uno de los {entradas.Count} libros del catálogo, recién copiado, tiene los datos de ejemplo de su plantilla ({reloj.ElapsedMilliseconds} ms)",
            malas.Count == 0, string.Join(" | ", malas));

        var plantilla = Path.Combine(carpetaHojas, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm");
        string Copia(string nombre)
        {
            var ruta = Path.Combine(carpeta, nombre);
            File.Copy(plantilla, ruta, overwrite: true);
            return ruta;
        }

        // Otros resultados (el valor guardado de una formula), un renglon oculto y otro alto: no son datos.
        var resultados = Copia("resultados.xlsm");
        var parte = ParteDeLaHoja(resultados, "TRABE");
        CambiarParte(resultados, parte, xml =>
        {
            var formula = Regex.Match(xml, "<c r=\"([A-Z]+\\d+)\"[^>]*><f>[^<]*</f><v>([^<]*)</v>");
            xml = xml.Remove(formula.Groups[2].Index, formula.Groups[2].Length).Insert(formula.Groups[2].Index, "12345.678");
            return Regex.Replace(xml, "<row r=\"40\"", "<row r=\"40\" hidden=\"1\" customHeight=\"1\" ht=\"40\"", RegexOptions.None, TimeSpan.FromSeconds(5));
        });
        Check("con otros resultados guardados y un renglón oculto (como lo deja Excel al recalcular y guardar, o una macro que oculta renglones) sigue siendo el ejemplo",
            new FileInfo(resultados).Length != new FileInfo(plantilla).Length || !File.ReadAllBytes(resultados).SequenceEqual(File.ReadAllBytes(plantilla))
            ? DatosDeEjemplo.EsElEjemplo(resultados, plantilla) : false, DatosDeEjemplo.Diferencia(resultados, plantilla) ?? string.Empty);

        // Un dato escrito en CadLink (como al llenar la hoja).
        var dato = Copia("dato.xlsm");
        Escribir(dato, "TRABE", (6, 6, "T-1"));
        var dif = DatosDeEjemplo.Diferencia(dato, plantilla) ?? string.Empty;
        Check($"un dato escrito ya no es el ejemplo, y dice dónde: {dif}", dif.StartsWith("TRABE!F6: «T-1» (en la plantilla, «Envolvente: C25", StringComparison.Ordinal));

        // Escribir y regresar el dato: lo mismo que la plantilla otra vez.
        Escribir(dato, "TRABE", (6, 6, LibroConFormato.Abrir(plantilla).Hoja("TRABE")!.Celdas[(6, 6)].Valor!.ToString()!));
        Check("regresar el dato a lo de la plantilla vuelve a ser el ejemplo (el archivo ya no es el mismo, lo escrito sí)",
            DatosDeEjemplo.EsElEjemplo(dato, plantilla) && !File.ReadAllBytes(dato).SequenceEqual(File.ReadAllBytes(plantilla)), DatosDeEjemplo.Diferencia(dato, plantilla) ?? string.Empty);

        // Una celda con formula que se forzo a mano (un numero en su lugar, como la deja Excel al escribir sobre ella).
        var forzada = Copia("forzada.xlsm");
        var celda = string.Empty;
        CambiarParte(forzada, ParteDeLaHoja(forzada, "TRABE"), xml =>
        {
            var m = Regex.Match(xml, "<c r=\"([A-Z]+\\d+)\"( s=\"\\d+\")?><f>[^<]*</f><v>[^<]*</v></c>");
            celda = m.Groups[1].Value;
            return xml.Remove(m.Index, m.Length).Insert(m.Index, $"<c r=\"{celda}\"{m.Groups[2].Value}><v>7</v></c>");
        });
        var dif2 = DatosDeEjemplo.Diferencia(forzada, plantilla) ?? string.Empty;
        Check($"una fórmula forzada a mano ya no es el ejemplo: {dif2}", celda.Length > 0 && dif2 == $"TRABE!{celda}: «7» (en la plantilla, fórmula)");

        // Algo escrito donde la plantilla no tiene nada.
        var nueva = Copia("nueva.xlsm");
        Escribir(nueva, "TRABE", (300, 30, "nota"));
        Check("algo escrito donde la plantilla no tiene nada tampoco", (DatosDeEjemplo.Diferencia(nueva, plantilla) ?? string.Empty).Contains("«nota» (en la plantilla, vacía)", StringComparison.Ordinal),
            DatosDeEjemplo.Diferencia(nueva, plantilla) ?? string.Empty);

        // Un libro que llena una macro: MODOS DE VIBRACION guarda en _DATOS lo que lee de ETABS.
        var modosPlantilla = Path.Combine(carpetaHojas, "MODOS DE VIBRACION.xlsm");
        var modos = Path.Combine(carpeta, "modos.xlsm");
        File.Copy(modosPlantilla, modos, overwrite: true);
        var antes = DatosDeEjemplo.EsElEjemplo(modos, modosPlantilla);
        Escribir(modos, "_DATOS", (5, 5, "17.35"));
        Check("un libro que llena una macro (MODOS DE VIBRACION: lo que lee de ETABS en la hoja _DATOS) deja de ser el ejemplo en cuanto la macro escribe",
            antes && DatosDeEjemplo.Diferencia(modos, modosPlantilla) is { } dm && dm.StartsWith("_DATOS!E5", StringComparison.Ordinal), DatosDeEjemplo.Diferencia(modos, modosPlantilla) ?? string.Empty);

        Check("sin la plantilla no se puede saber: el libro sale",
            !DatosDeEjemplo.EsElEjemplo(dato, Path.Combine(carpeta, "no-existe.xlsm")));

        // De que plantilla salio cada libro.
        string? De(string? clave, string archivo) => DatosDeEjemplo.PlantillaDe(new SeccionMemoria { Plantilla = clave, Fuente = new FuenteExcel { Archivo = archivo } }, carpetaHojas);
        Check("la plantilla de cada sección: la del catálogo por su clave (las copias de los botones, «… - T25X50.xlsm»), la que se llama como el libro sin su « (2)» (el espectro del libro de sismo) y ninguna para un libro propio",
            Path.GetFileName(De("trabes", "hojas\\TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T25X50.xlsm")) == "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"
            && Path.GetFileName(De("espectro", "hojas\\1. ANALISIS SISMICO DINAMICO (2).xlsm")) == "1. ANALISIS SISMICO DINAMICO.xlsm"
            && De(null, "hojas\\MI LIBRO.xlsx") is null && De("trabes", string.Empty) is null);

        // El libro mas grande (Rev. Muros, 14 MB y un millon de formulas) con un dato cambiado en DATOS.
        var murosPlantilla = Path.Combine(carpetaHojas, "Rev. Muros.Mampo.xlsm");
        var muros = Path.Combine(carpeta, "muros.xlsm");
        File.Copy(murosPlantilla, muros, overwrite: true);
        CambiarParte(muros, ParteDeLaHoja(muros, "DATOS"), xml =>
        {
            var m = Regex.Match(xml, "<c r=\"([A-Z]+\\d+)\"( s=\"\\d+\")?><v>([0-9.]+)</v></c>");
            return xml.Remove(m.Groups[3].Index, m.Groups[3].Length).Insert(m.Groups[3].Index, "987.5");
        });
        reloj.Restart();
        var difMuros = DatosDeEjemplo.Diferencia(muros, murosPlantilla);
        var primera = reloj.ElapsedMilliseconds;
        reloj.Restart();
        File.Copy(muros, muros + ".2.xlsm", overwrite: true);
        _ = DatosDeEjemplo.Diferencia(muros + ".2.xlsm", murosPlantilla);
        Check($"Rev. Muros con un dato cambiado: «{difMuros}» ({primera} ms la primera vez, con la plantilla; {reloj.ElapsedMilliseconds} ms otra copia: la plantilla ya está leída)",
            difMuros?.StartsWith("DATOS!", StringComparison.Ordinal) == true && difMuros.Contains("«987.5»", StringComparison.Ordinal));

        // Rapidez: la segunda vez se responde de lo guardado.
        reloj.Restart();

        for (var k = 0; k < 200; k++)
        {
            _ = DatosDeEjemplo.EsElEjemplo(dato, plantilla);
        }

        Check($"preguntarlo otra vez sin que cambie el archivo es inmediato (200 veces: {reloj.ElapsedMilliseconds} ms)", reloj.ElapsedMilliseconds < 500);
    }

    // ------------------------------------------------------------------------------------ 2. la memoria

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CASA CON TRABES DE EJEMPLO" });
        var sismo = Agregar(p, carpetaHojas, carpeta, "regularidad");
        var t1 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var t2 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var t3 = Agregar(p, carpetaHojas, carpeta, "trabes");
        var muro = Agregar(p, carpetaHojas, carpeta, "muros-concreto");
        var col = Agregar(p, carpetaHojas, carpeta, "columnas-concreto");
        var zap = Agregar(p, carpetaHojas, carpeta, "zapata-aislada");

        // Se llenan la segunda trabe y la zapata; a la tercera trabe la nombro el boton (sigue de ejemplo); las columnas
        // traen un texto (salen con el, sin sus calculos).
        Escribir(ArchivoMemoria.Absoluta(carpeta, t2.Fuente!.Archivo), "TRABE", (6, 6, "T-2"));
        Escribir(ArchivoMemoria.Absoluta(carpeta, zap.Fuente!.Archivo), "ZAPATA AISLADA", (16, 3, "Z-7"));
        t3.Subtitulo = "Trabe del eje C";
        col.Texto = "Las columnas se revisaron con las combinaciones de la tabla de ETABS.";

        var sinRegla = new ArmadorMemoria(carpeta);
        var antes = EditorMemoria.NumerarVisibles(p);
        var armador = new ArmadorMemoria(carpeta) { CarpetaPlantillas = carpetaHojas };
        var numeros = armador.Numeros(p);
        Check("sin la carpeta de las plantillas todo sale como antes: 4.1 muros, 4.2 las tres trabes, 4.3 columnas",
            antes[muro] == "4.1" && antes[t1] == "4.2" && antes[t3] == "4.2" && antes[col] == "4.3" && sinRegla.Numeros(p)[muro] == "4.1");
        Check("con ella, lo de ejemplo no ocupa número: 4.1 la trabe T-2, 4.2 las columnas (traen texto), 5.1 la zapata; los muros y las trabes 1 y 3 no salen",
            numeros.GetValueOrDefault(t2) == "4.1" && numeros.GetValueOrDefault(col) == "4.2" && numeros.GetValueOrDefault(zap) == "5.1"
            && !numeros.ContainsKey(muro) && !numeros.ContainsKey(t1) && !numeros.ContainsKey(t3),
            string.Join(", ", numeros.Where(x => x.Key.Fuente is not null).Select(x => x.Value + " " + x.Key.Titulo)));
        Check("EsDeEjemplo dice cuáles (para la lista de la ventana y el editor)",
            armador.EsDeEjemplo(t1) && !armador.EsDeEjemplo(t2) && armador.EsDeEjemplo(t3) && armador.EsDeEjemplo(muro) && armador.EsDeEjemplo(col)
            && !armador.EsDeEjemplo(zap) && armador.EsDeEjemplo(sismo) && !sinRegla.EsDeEjemplo(t1));

        var doc = armador.Armar(p);
        string Archivo(SeccionMemoria s) => Path.GetFileName(ArchivoMemoria.Absoluta(carpeta, s.Fuente!.Archivo));
        var deEjemplo = new[] { t1, t3, muro, col, sismo }.Select(Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var libros = doc.Cuerpo.OfType<BloqueTabla>().Select(b => b.Libro).Distinct().ToList();
        Check("ninguna tabla de un libro de ejemplo en la memoria; sí las de la trabe T-2 y la zapata",
            !libros.Any(deEjemplo.Contains) && libros.Contains(Archivo(t2)) && libros.Contains(Archivo(zap)),
            string.Join(", ", libros));
        var indice = doc.Indice.Select(t => t.Completo).ToList();
        Check("en el índice: 4.1 TRABES, 4.2 COLUMNAS y 5.1 ZAPATAS, sin muros ni 4.3",
            indice.Contains("4.1 DISEÑO DE TRABES DE CONCRETO") && indice.Contains("4.2 DISEÑO DE COLUMNAS DE CONCRETO") && indice.Contains("5.1 DISEÑO DE ZAPATAS AISLADAS")
            && !indice.Any(t => t.Contains("MUROS DE CONCRETO", StringComparison.Ordinal) || t.StartsWith("4.3", StringComparison.Ordinal)),
            string.Join(" | ", indice.Where(t => t.StartsWith('4') || t.StartsWith('5'))));
        Check("con una sola trabe que sale, la 4.1 va sin subtítulo de copia", !doc.Cuerpo.OfType<BloqueCopia>().Any());

        var avisos = doc.Cuerpo.OfType<BloqueAviso>().Select(a => a.Texto).ToList();
        string Aviso(string nombre) => nombre + ": " + ArmadorMemoria.TextoDeEjemplo;
        var esperados = new[]
        {
            Aviso("Capítulo 4 · DISEÑO DE MUROS DE CONCRETO ARMADO"),
            Aviso("4.1 DISEÑO DE TRABES DE CONCRETO · Trabe 1"),
            Aviso("4.1 DISEÑO DE TRABES DE CONCRETO · Trabe del eje C"),
            Aviso("4.2 DISEÑO DE COLUMNAS DE CONCRETO"),
        };
        Check("el aviso de cada sección de ejemplo, con el número de la sección donde iría su copia («4.1 … · Trabe 1») o su capítulo",
            esperados.All(avisos.Contains), string.Join(" | ", avisos.Where(a => a.Contains("ejemplo", StringComparison.Ordinal)).Take(8)));
        int En(Func<Bloque, bool> que) => doc.Cuerpo.FindIndex(b => que(b));
        var i41 = En(b => b is BloqueTitulo { Numero: "4.1" });
        var i42 = En(b => b is BloqueTitulo { Numero: "4.2" });
        Check("cada aviso va donde iría la sección: los muros y la trabe 1 antes de la 4.1, la trabe del eje C después de la T-2, el de las columnas bajo su título y su texto",
            En(b => b is BloqueAviso a && a.Texto == esperados[0]) < i41 && En(b => b is BloqueAviso a && a.Texto == esperados[1]) < i41
            && En(b => b is BloqueAviso a && a.Texto == esperados[2]) is var i3 && i3 > i41 && i3 < i42
            && doc.Cuerpo[i42 + 1] is BloqueParrafo { Texto: var tx } && tx == col.Texto && doc.Cuerpo[i42 + 2] is BloqueAviso a4 && a4.Texto == esperados[3]);
        var i231 = En(b => b is BloqueTitulo { Numero: "2.3.1" } t && t.Texto == "CONDICIONES DE REGULARIDAD");
        Check("los lugares de la memoria modelo que llena el libro de sismo de ejemplo siguen («aparece siempre»), sin sus tablas y con el aviso",
            i231 > 0 && doc.Cuerpo[i231 + 1] is BloqueAviso { Texto: var ts } && ts.StartsWith("2.3.1 CONDICIONES DE REGULARIDAD: tiene los datos de ejemplo", StringComparison.Ordinal)
            && !doc.Cuerpo.OfType<BloqueImagenCalculo>().Any());
        Check("los avisos también quedan en la lista de avisos (el cuadro del PDF los dice)", esperados.All(doc.Avisos.Contains));

        // La vista previa los dice; el Word no.
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        File.WriteAllText(Path.Combine(carpeta, "vista.html"), html, Encoding.UTF8);
        Check("en la vista previa, el aviso de cada una", esperados.All(e => html.Contains("<div class=\"aviso\">⚠ " + e + "</div>", StringComparison.Ordinal)));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = WebUtility.HtmlDecode(Documento(docx));
        Check("en el Word no hay avisos ni títulos de lo que no sale, y la 4.1 es la de trabes",
            !w.Contains("datos de ejemplo", StringComparison.Ordinal) && !w.Contains("DISEÑO DE MUROS DE CONCRETO ARMADO", StringComparison.Ordinal)
            && Regex.IsMatch(w, "<w:t[^>]*>4\\.1 DISEÑO DE TRABES DE CONCRETO</w:t>"));

        // Lo que se le pide a Excel en vivo sigue incluyendo los de ejemplo (para ver si ya se escribio algo); las imagenes, no.
        Check("los rangos que se leen de Excel en vivo incluyen los libros de ejemplo; las imágenes de Excel, solo los que salen",
            armador.Pedidos(p).Any(x => Path.GetFileName(x.Ruta) == Archivo(muro))
            && !armador.PedidosDeImagen(p).Any(x => deEjemplo.Contains(Path.GetFileName(x.Ruta)))
            && armador.PedidosDeImagen(p).Any(x => Path.GetFileName(x.Ruta) == Archivo(t2)));

        // El libro de muros abierto en Excel, con un dato escrito que no se ha guardado: ya sale.
        var rutaMuro = ArchivoMemoria.Absoluta(carpeta, muro.Fuente!.Archivo);
        var hojaMuro = armador.Libro(rutaMuro, out _)!.Hoja("MURO")!;
        var caja = TablaDeHoja.Cajas(armador.Libro(rutaMuro, out _)!, hojaMuro, null).First();
        var (fd, cd) = hojaMuro.Celdas.Where(x => !x.Value.EsFormula && x.Value.Valor is double && x.Key.Fila >= caja.Fila1 && x.Key.Fila <= caja.Fila2
                                                 && x.Key.Columna >= caja.Columna1 && x.Key.Columna <= caja.Columna2)
            .Select(x => x.Key).OrderBy(x => x.Fila).First();
        var vivos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(rutaMuro, "MURO", caja)] = new Dictionary<(int, int), object?> { [(fd, cd)] = (double)hojaMuro.Celdas[(fd, cd)].Valor! + 5 },
        };
        var conExcel = armador.Armar(p, vivos);
        Check("con el libro de muros abierto en Excel y un dato escrito sin guardar, los muros ya salen (4.1) y sin su aviso",
            conExcel.Indice.Any(t => t.Completo == "4.1 DISEÑO DE MUROS DE CONCRETO ARMADO") && !conExcel.Avisos.Contains(esperados[0]));
        var mismos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(rutaMuro, "MURO", caja)] = new Dictionary<(int, int), object?> { [(fd, cd)] = hojaMuro.Celdas[(fd, cd)].Valor },
        };
        Check("con Excel abierto pero los mismos datos, siguen fuera", !armador.Armar(p, mismos).Indice.Any(t => t.Completo.Contains("MUROS DE CONCRETO", StringComparison.Ordinal)));

        // Llenar la primera trabe en CadLink: entra como copia de la 4.1, con su subtitulo.
        Escribir(ArchivoMemoria.Absoluta(carpeta, t1.Fuente!.Archivo), "TRABE", (6, 6, "T-1"));
        var lleno = armador.Armar(p);
        var copias = lleno.Cuerpo.OfType<BloqueCopia>().Select(c => c.Texto).ToList();
        Check("al llenar la trabe 1 entra en la 4.1 con su subtítulo, junto a la T-2; la del eje C sigue fuera con su aviso",
            copias.SequenceEqual(new[] { "Trabe T-1 (25 × 50 cm)", "Trabe T-2 (25 × 50 cm)" }) && armador.Numeros(p)[t1] == "4.1"
            && lleno.Avisos.Contains(Aviso("4.1 DISEÑO DE TRABES DE CONCRETO · Trabe del eje C")), string.Join(" | ", copias));
    }

    // ------------------------------------------------------------------------------------ 3. las losas

    private static void LasLosas(string carpetaHojas, string carpeta)
    {
        // Lo que dice cada libro de losas de ejemplo (sus plantillas).
        string? Nombre(string clave, IReadOnlyList<string>? hojas = null) =>
            CopiasDeUnLibro.Nombre(clave, LibroConFormato.Abrir(Path.Combine(carpetaHojas, CatalogoMemoria.Buscar(clave)!.Archivo)), hojas);
        var nombres = new[]
        {
            ("losa-maciza", Nombre("losa-maciza"), "TABLERO 1 PB, TABLERO 2 PB, AZOTEA CON TINACO, …"),
            ("losa-maciza (una hoja)", Nombre("losa-maciza", new[] { "L. AZOTEA CUBO DE ESC." }), "AZOTEA CUBO DE ESCALERAS"),
            ("escalera", Nombre("escalera"), "Escalera de rampa (7 peraltes de 18.0 cm) y dentada (8 peraltes de 17.5 cm)"),
            ("escalera (rampa)", Nombre("escalera", new[] { "ESCALERA RAMPA" }), "Escalera de rampa (7 peraltes de 18.0 cm)"),
            ("losa-una-direccion", Nombre("losa-una-direccion"), "Losa h = 12 cm · 3 claros (3.00, 3.20, 3.00 m)"),
            ("losa-dos-direcciones", Nombre("losa-dos-direcciones"), "Tablero 5.00 × 6.00 m entre ejes · h = 13 cm"),
            ("losa-nervada", Nombre("losa-nervada"), "Losa de entrepiso N1"),
        };
        Check("el subtítulo de cada libro de losas sale de su hoja: los tableros de LOSA MACIZA (los de la copia), la escalera de rampa o dentada con sus peraltes, el espesor y los claros de la losa en una dirección, el tablero en dos direcciones y la losa nervada (DATOS «Elemento / nivel»)",
            nombres.All(x => x.Item2 == x.Item3), string.Join(" | ", nombres.Where(x => x.Item2 != x.Item3).Select(x => $"{x.Item1}: «{x.Item2}»")));

        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "DOS LOSAS" });
        var l1 = Agregar(p, carpetaHojas, carpeta, "losa-maciza");
        var u1 = Agregar(p, carpetaHojas, carpeta, "losa-una-direccion");
        var l2 = Agregar(p, carpetaHojas, carpeta, "losa-maciza");
        var u2 = Agregar(p, carpetaHojas, carpeta, "losa-una-direccion");
        l2.Fuente!.Hojas = new List<HojaIncluida> { new() { Nombre = "L. AZOTEA CON TINACO" } };
        Escribir(ArchivoMemoria.Absoluta(carpeta, l1.Fuente!.Archivo), "L. ENTREPISO (TABLERO 1 PB)", (7, 3, "TABLERO 1 N1"));
        Escribir(ArchivoMemoria.Absoluta(carpeta, l2.Fuente.Archivo), "L. AZOTEA CON TINACO", (7, 3, "AZOTEA EJE 3"));
        Escribir(ArchivoMemoria.Absoluta(carpeta, u1.Fuente!.Archivo), "LOSA EN UNA DIRECCION", (28, 3, "2.5"));
        Escribir(ArchivoMemoria.Absoluta(carpeta, u2.Fuente!.Archivo), "LOSA EN UNA DIRECCION", (27, 3, "15"));

        // Una figura en cada losa maciza.
        Directory.CreateDirectory(Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes));

        foreach (var (s, n) in new[] { (l1, "planta N1"), (l2, "azotea") })
        {
            var png = Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes, n + ".png");
            File.WriteAllBytes(png, Png1x1());
            s.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(carpeta, png), Pie = "TABLEROS DE " + n.ToUpperInvariant() });
        }

        var armador = new ArmadorMemoria(carpeta) { CarpetaPlantillas = carpetaHojas };
        var numeros = armador.Numeros(p);
        Check("dos copias de LOSA MACIZA son una sola 3.1 y dos de LOSA EN UNA DIRECCIÓN la 3.2 (antes, 3.1 a 3.4)",
            numeros[l1] == "3.1" && numeros[l2] == "3.1" && numeros[u1] == "3.2" && numeros[u2] == "3.2" && EditorMemoria.NumerarVisibles(p)[u2] == "3.2",
            string.Join(", ", new[] { l1, l2, u1, u2 }.Select(s => numeros.GetValueOrDefault(s, "?"))));
        Check("en la lista también: «Agregar hoja» pone cada copia junto a las de su libro",
            p.Secciones.IndexOf(l2) == p.Secciones.IndexOf(l1) + 1 && p.Secciones.IndexOf(u2) == p.Secciones.IndexOf(u1) + 1);

        var doc = armador.Armar(p);
        var indice = doc.Indice.Select(t => t.Completo).ToList();
        Check("en el índice, cada libro de losas una vez y nada de 3.3",
            indice.Count(t => t == "3.1 DISEÑO DE LOSA MACIZA DE CONCRETO") == 1 && indice.Count(t => t == "3.2 DISEÑO DE LOSA MACIZA EN UNA DIRECCIÓN") == 1
            && !indice.Any(t => t.StartsWith("3.3", StringComparison.Ordinal)), string.Join(" | ", indice.Where(t => t.StartsWith('3'))));
        var cap3 = doc.Cuerpo.OfType<BloqueTitulo>().First(t => t.Nivel == 1 && t.Numero == "3");
        Check("la portada del capítulo 3 lista 3.1 y 3.2 una vez",
            cap3.Contenido.Select(c => c.Texto).SequenceEqual(new[] { "3.1 DISEÑO DE LOSA MACIZA DE CONCRETO", "3.2 DISEÑO DE LOSA MACIZA EN UNA DIRECCIÓN" }),
            string.Join(" | ", cap3.Contenido.Select(c => c.Texto)));
        var subtitulos = doc.Cuerpo.OfType<BloqueCopia>().Select(c => c.Texto).ToList();
        var esperados = new[]
        {
            "TABLERO 1 N1, TABLERO 2 PB, AZOTEA CON TINACO, …", "AZOTEA EJE 3",
            "Losa h = 12 cm · 3 claros (3.00, 3.20, 3.00 m)", "Losa h = 15 cm · 3 claros (3.00, 3.20, 3.00 m)",
        };
        Check("cada copia con su subtítulo: los tableros de cada losa maciza (de las hojas de la copia) y el espesor y los claros de cada losa en una dirección",
            subtitulos.SequenceEqual(esperados), string.Join(" | ", subtitulos));
        var figuras = doc.Figuras.Select(f => f.Numero + " " + f.Pie).ToList();
        Check("las figuras de las dos losas siguen la numeración del capítulo 3 (3.1 y 3.2), cada una bajo su copia",
            figuras.SequenceEqual(new[] { "3.1 TABLEROS DE PLANTA N1", "3.2 TABLEROS DE AZOTEA" })
            && doc.Cuerpo.IndexOf(doc.Figuras[1]) > doc.Cuerpo.FindIndex(b => b is BloqueCopia { Texto: "AZOTEA EJE 3" }), string.Join(", ", figuras));
        Check("la segunda losa maciza solo lleva su hoja (la azotea con tinaco)",
            doc.Cuerpo.SkipWhile(b => b is not BloqueCopia { Texto: "AZOTEA EJE 3" }).Skip(1).TakeWhile(b => b is not BloqueCopia && b is not BloqueTitulo)
                .OfType<BloqueTabla>().All(t => t.Tabla.Hoja == "L. AZOTEA CON TINACO"));

        var docx = Path.Combine(carpeta, "losas.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = WebUtility.HtmlDecode(Documento(docx));
        Check("en el Word, el título 3.1 sale una vez como título y una en el índice, y ninguna 3.3",
            Regex.Matches(w, "<w:t[^>]*>3\\.1 DISEÑO DE LOSA MACIZA DE CONCRETO</w:t>").Count == 2 && !Regex.IsMatch(w, "<w:t[^>]*>3\\.3 "));
    }

    // ------------------------------------------------------------------------------------ 4. los croquis

    private static void LosCroquis(string carpetaHojas, string carpeta)
    {
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CROQUIS" });
        var acero = Agregar(p, carpetaHojas, carpeta, "acero");
        acero.Fuente!.Hojas = new List<HojaIncluida> { new() { Nombre = "CONEXION CORTANTE" } };
        Directory.CreateDirectory(Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes));
        var png = Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes, "conexion.png");
        File.WriteAllBytes(png, Png1x1());
        acero.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(carpeta, png), Pie = "CONEXIÓN EN ETABS" });
        var col = Agregar(p, carpetaHojas, carpeta, "columnas-concreto");
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var croquis = doc.Cuerpo.OfType<BloqueCroquis>().ToList();
        var figuras = doc.Figuras.Select(f => f.Numero).ToList();
        Check($"los {croquis.Count} croquis de CONEXION CORTANTE no son figuras: el índice de figuras lleva la foto y el diagrama de la columna, numerados 4.1, 4.2… sin huecos",
            croquis.Count > 0 && figuras.Count >= 2 && figuras.Select((n, k) => n == $"4.{k + 1}").All(x => x)
            && doc.Figuras.All(f => f is not null && doc.Cuerpo.Contains(f)), string.Join(", ", figuras));
        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        Check("en la vista previa cada croquis va sin pie ni número",
            Regex.Matches(html, "<div class=\"croquis\"").Count == croquis.Count
            && Regex.Matches(html, "<div class=\"croquis\"[^>]*>.*?</div>\\s*(?!<p class=\"pie)", RegexOptions.Singleline).Count == croquis.Count);
        var docx = Path.Combine(carpeta, "croquis.docx");
        GeneradorWord.Escribir(doc, docx);
        var w = Documento(docx);
        Check($"en el Word: un campo SEQ Fig por figura ({Regex.Matches(w, "SEQ Fig").Count}), ninguno para los croquis, y los croquis fuera del índice de figuras",
            Regex.Matches(w, "SEQ Fig").Count == figuras.Count && Regex.Matches(w, "name=\"croquis.emf\"").Count == croquis.Count
            && !Regex.IsMatch(w, "Croquis[^<]*</w:t>"));
    }

    // ------------------------------------------------------------------------------------ 5. las capturas

    private static void LasCapturas(string carpetaHojas, string carpeta)
    {
        var copia = Path.Combine(carpeta, "TRABES.xlsm");
        File.Copy(Path.Combine(carpetaHojas, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"), copia, overwrite: true);

        // Las rutinas de la macro de Rev. Muros, tal cual (PonerTitulo, NuevoParrafo, PegarRango, AjustarUltimaImagen), con
        // lo que hace Capturas_a_Word antes de pegar: Word en vertical con margenes de 2.54 cm y su titulo.
        var m9 = ProyectoVba.Leer(Path.Combine(carpetaHojas, "Rev. Muros.Mampo.xlsm")).Modulos.First(m => m.Nombre == "M9_Capturas_Word").Codigo;
        var docx = Path.Combine(carpeta, "Capturas de prueba.docx");
        var codigo = m9 + "\n" + $$"""
            Function Probar() As String
                Dim wd As Object, doc As Object, anchoMax As Double, altoMax As Double, n As Long
                Set wd = CreateObject("Word.Application")
                Set doc = wd.Documents.Add
                With doc.PageSetup
                    .Orientation = wdOrientPortrait
                    .TopMargin = wd.CentimetersToPoints(MARGEN_CM)
                    .BottomMargin = wd.CentimetersToPoints(MARGEN_CM)
                    .LeftMargin = wd.CentimetersToPoints(MARGEN_CM)
                    .RightMargin = wd.CentimetersToPoints(MARGEN_CM)
                End With
                anchoMax = doc.PageSetup.PageWidth - doc.PageSetup.LeftMargin - doc.PageSetup.RightMargin
                altoMax = doc.PageSetup.PageHeight - doc.PageSetup.TopMargin - doc.PageSetup.BottomMargin - 40
                PonerTitulo doc, "CAPTURAS DE PRUEBA", wdStyleHeading1, False
                PonerTitulo doc, "TRABE - GEOMETRÍA", wdStyleHeading2, False
                NuevoParrafo doc
                If PegarRango(Worksheets("TRABE").Range("B2:R40"), doc) Then AjustarUltimaImagen doc, anchoMax, altoMax: n = n + 1
                PonerTitulo doc, "TRABE - FLEXIÓN", wdStyleHeading2, True
                NuevoParrafo doc
                If PegarRango(Worksheets("TRABE").Range("B41:R90"), doc) Then AjustarUltimaImagen doc, anchoMax, altoMax: n = n + 1
                Probar = n & "|" & doc.InlineShapes(1).Width & "|" & doc.InlineShapes(2).Width
                doc.SaveAs2 "{{docx.Replace("\"", "\"\"")}}"
            End Function
            """;
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var host = new PruebaMacros.AnfitrionDePrueba();
        var mod = Analizador.Leer("M9_Prueba", codigo, false);
        string? resultado = null;
        string? falla = null;
        var hilo = new Thread(() =>
        {
            try
            {
                var excel = new ExcelVba(calc, fmt, ProyectoVba.Leer(copia), copia, host, "TRABE");
                var it = new Interprete(new[] { mod }, host) { Excel = excel, ObjetoDelModulo = excel.ObjetoDelModulo };
                excel.Interprete = it;
                resultado = Vba.ACadena(it.Correr("Probar"));
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 256 * 1024 * 1024);
        hilo.Start();
        hilo.Join();
        Check($"las rutinas de M9_Capturas_Word corren en CadLink y guardan el .docx ({resultado})", falla is null && resultado?.StartsWith("2|", StringComparison.Ordinal) == true && File.Exists(docx),
            falla ?? string.Join(" / ", host.Bitacora.TakeLast(3)));

        if (!File.Exists(docx))
        {
            return;
        }

        var emfs = Emfs(docx);
        var leidos = emfs.Select(e => LectorEmf.Leer(e.Datos)).ToList();
        var w = Documento(docx);
        Check("el .docx lleva un EMF por captura y ninguna tabla",
            emfs.Count == 2 && !w.Contains("<w:tbl>", StringComparison.Ordinal) && Regex.Matches(w, "name=\"hoja.emf\"").Count == 2, $"{emfs.Count} EMF");
        var textos = leidos.Select(l => string.Join(" ", l.Dibujos.Where(d => d.Cadena is not null).Select(d => d.Cadena))).ToList();
        Check("cada EMF se lee completo (estructura, objetos, letras Arial) y lleva los textos de su rango de la hoja",
            leidos.All(l => l.Bien && l.Registros > 100) && textos[0].Contains("Trabe =", StringComparison.Ordinal) && textos[0].Contains("CARACTERISTICAS DE LOS MATERIALES", StringComparison.Ordinal)
            && textos[0].Contains("250", StringComparison.Ordinal) && !textos[1].Contains("CARACTERISTICAS DE LOS MATERIALES", StringComparison.Ordinal) && textos[1].Length > 50,
            string.Join(" | ", leidos.SelectMany(l => l.Problemas).Take(4)) + " · " + (textos.Count > 0 ? textos[0][..Math.Min(200, textos[0].Length)] : string.Empty));
        Check("los rellenos y los bordes de la hoja van como trazos y polígonos del EMF",
            leidos.All(l => l.Tipos.GetValueOrDefault("POLYLINE16") >= 10 && l.Tipos.GetValueOrDefault("POLYGON16") >= 10 && l.Tipos.GetValueOrDefault("CREATEBRUSHINDIRECT") >= 5),
            string.Join(" | ", leidos.Select(l => string.Join(",", l.Tipos.Select(t => t.Key + ":" + t.Value)))));

        // El tamaño: el que le puso AjustarUltimaImagen (al ancho y al alto de la pagina, hasta 1.6 veces), sin pasar del ancho util.
        var anchos = resultado!.Split('|').Skip(1).Select(x => double.Parse(x, System.Globalization.CultureInfo.CurrentCulture)).ToList();
        var extents = Regex.Matches(w, "<wp:extent cx=\"(\\d+)\" cy=\"(\\d+)\"/>").Select(m => (long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value))).ToList();
        var util = GeneradorWord.AnchoUtilPt();
        Check($"cada imagen mide en el Word lo que le puso la macro ({string.Join(" y ", anchos.Select(a => a.ToString("0.0")))} pt; el ancho útil es {util:0.0} pt), centrada y con su proporción",
            extents.Count == 2 && anchos.Count == 2 && extents.Zip(anchos).All(x => Math.Abs(x.First.Item1 / 12700.0 - Math.Min(x.Second, util)) < 0.5)
            && Regex.Matches(w, "<w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>").Count == 2,
            string.Join(", ", extents.Select(e => $"{e.Item1 / 12700.0:0.0} × {e.Item2 / 12700.0:0.0}")));
        Check("una captura por página: el título de la segunda empieza en hoja nueva, y los títulos van como en la macro",
            Regex.IsMatch(w, "<w:br w:type=\"page\"/>.{0,400}TRABE - FLEXIÓN", RegexOptions.Singleline) && w.Contains("CAPTURAS DE PRUEBA", StringComparison.Ordinal)
            && w.IndexOf("TRABE - GEOMETRÍA", StringComparison.Ordinal) < w.IndexOf("hoja.emf", StringComparison.Ordinal));

        // La vista previa de la misma escena: el SVG (para verla).
        // (con los resultados que calcula CadLink, como en la memoria: la plantilla no los trae guardados)
        var conResultados = new ArmadorMemoria(carpeta).Libro(copia, out _)!;
        var tabla = TablaDeHoja.Extraer(conResultados, conResultados.Hoja("TRABE")!, new RangoCeldas(2, 2, 40, 18), null);
        var svg = HojaComoImagen.Svg(tabla);
        File.WriteAllText(Path.Combine(carpeta, "captura.svg"), svg, Encoding.UTF8);
        File.WriteAllText(Path.Combine(carpeta, "captura.html"), "<!doctype html><meta charset=\"utf-8\"><body style=\"margin:20px;background:#ddd\"><div style=\"background:#fff;width:"
            + (tabla.AnchoTotalPt * 1.6).ToString(System.Globalization.CultureInfo.InvariantCulture) + "pt\">" + Regex.Replace(svg, "width=\"[^\"]*\" height=\"[^\"]*\"", "width=\"100%\"", RegexOptions.None, TimeSpan.FromSeconds(1)) + "</div></body>", Encoding.UTF8);
        Check("la misma escena sale como SVG (la vista previa)", svg.Contains("Trabe =", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------------------------ ayudas

    private static SeccionMemoria Agregar(ProyectoMemoria p, string carpetaHojas, string carpeta, string clave)
    {
        var entrada = CatalogoMemoria.Buscar(clave)!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        return EditorMemoria.AgregarHoja(p, entrada, rel, CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()),
            entrada.Titulo, entrada.Capitulo);
    }

    /// <summary>Escribe datos en un libro con el motor de CadLink y lo guarda (como al editarlo en CadLink).</summary>
    private static void Escribir(string ruta, string hoja, params (int Fila, int Columna, string Texto)[] datos)
    {
        var calc = LibroCalculo.Abrir(ruta);

        foreach (var (f, c, t) in datos)
        {
            calc.Escribir(hoja, f, c, t, out var error);

            if (error is not null)
            {
                throw new InvalidOperationException(error);
            }
        }

        calc.Guardar(ruta);
    }

    /// <summary>La parte del zip de una hoja («xl/worksheets/sheet1.xml»).</summary>
    private static string ParteDeLaHoja(string ruta, string hoja)
    {
        using var z = ZipFile.OpenRead(ruta);
        string Leer(string n)
        {
            using var r = new StreamReader(z.GetEntry(n)!.Open());
            return r.ReadToEnd();
        }

        var id = Regex.Match(Leer("xl/workbook.xml"), "<sheet [^>]*name=\"" + Regex.Escape(hoja) + "\"[^>]*r:id=\"([^\"]+)\"").Groups[1].Value;
        var destino = Regex.Match(Leer("xl/_rels/workbook.xml.rels"), "<Relationship [^>]*Id=\"" + id + "\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;

        if (destino.Length == 0)
        {
            destino = Regex.Match(Leer("xl/_rels/workbook.xml.rels"), "<Relationship [^>]*Target=\"([^\"]+)\"[^>]*Id=\"" + id + "\"").Groups[1].Value;
        }

        return destino.StartsWith('/') ? destino.TrimStart('/') : "xl/" + destino;
    }

    private static void CambiarParte(string ruta, string parte, Func<string, string> cambio)
    {
        using var z = ZipFile.Open(ruta, ZipArchiveMode.Update);
        var e = z.GetEntry(parte)!;
        string xml;

        using (var r = new StreamReader(e.Open()))
        {
            xml = r.ReadToEnd();
        }

        e.Delete();
        using var w = new StreamWriter(z.CreateEntry(parte).Open(), new UTF8Encoding(false));
        w.Write(cambio(xml));
    }

    private static string Documento(string docx)
    {
        using var z = ZipFile.OpenRead(docx);
        using var r = new StreamReader(z.GetEntry("word/document.xml")!.Open(), Encoding.UTF8);
        return r.ReadToEnd();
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

    private static byte[] Png1x1() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");
}
