using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [13] LOS APARTADOS DE LAS HOJAS DE CÁLCULO
//
//  El panel de la izquierda de la pestaña «Hojas de cálculo» (CadLink.Memorias/Proyecto/Apartados.cs):
//  que cada libro del catálogo esté en un solo lugar (el de acero, en un elemento por hoja), que cada
//  hoja nombrada exista en su libro, que los pendientes no tengan libro, cómo entra un libro nuevo por
//  su nombre, a qué capítulo de la memoria va y que el catálogo de la memoria no cambió. Con los
//  libros de Plantillas/Hojas tal cual; los libros nuevos son copias con otro nombre en una carpeta
//  de la salida.
//
//  «dotnet run -- apartados» corre solo esta sección; «dotnet run -- apartados-demo [CARPETA]»
//  escribe la maqueta del panel (HTML) en los dos temas, con los colores de Tema.cs.
// ============================================================================

internal static class PruebaApartados
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    /// <summary>Las hojas de un libro de la carpeta, como las da la ventana (o null si no está).</summary>
    private static Func<HojaCatalogo, IReadOnlyList<(string Nombre, bool Oculta)>?> HojasDe(string carpeta)
    {
        var leidos = new Dictionary<string, IReadOnlyList<(string, bool)>?>(StringComparer.OrdinalIgnoreCase);
        return h =>
        {
            var ruta = Path.Combine(carpeta, h.Archivo);

            if (!leidos.TryGetValue(ruta, out var l))
            {
                leidos[ruta] = l = File.Exists(ruta) ? LibroConFormato.Abrir(ruta).Hojas.Select(x => (x.Nombre, x.Oculta)).ToList() : null;
            }

            return l;
        };
    }

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        var archivos = Directory.GetFiles(carpetaHojas).Select(Path.GetFileName).OfType<string>().ToList();
        var panel = ApartadosDeHojas.Armar(archivos);
        var hojasDe = HojasDe(carpetaHojas);

        // ---- Los apartados, en el orden que pidió el usuario
        Check("los apartados son ANÁLISIS DE LA ESTRUCTURA, SISTEMA DE PISO, MUROS ESTRUCTURALES, CONCRETO, ACERO, CIMENTACIÓN (y OTROS LIBROS, vacío)",
            panel.Apartados.Select(a => a.Titulo).SequenceEqual(new[]
            {
                "ANÁLISIS DE LA ESTRUCTURA", "SISTEMA DE PISO", "MUROS ESTRUCTURALES", "CONCRETO", "ACERO", "CIMENTACIÓN", "OTROS LIBROS",
            }) && panel.Apartados[^1].Elementos.Count == 0,
            string.Join(", ", panel.Apartados.Select(a => a.Titulo)));
        Check("hoy todos los libros de Plantillas/Hojas están en el catálogo: ninguno entra como libro nuevo",
            panel.LibrosNuevos.Count == 0, string.Join(", ", panel.LibrosNuevos.Select(l => l.Archivo)));

        string Claves(string apartado) => string.Join(" ", panel.Apartados.First(a => a.Clave == apartado).Elementos.Select(e => e.Clave));
        // Ronda 28: «en el análisis de cargas solo debe ser una sección, no dos»: el de antes ya no sale en el panel.
        Check("análisis: cargas (solo el de las NTC 2023: ronda 28, el de antes ya no sale), viento (MDOC), sismo dinámico del MDOC CFE 2015 y el de las NTC 2023 (el mismo libro, separados) y modos de vibrar",
            Claves("analisis") == "cargas viento regularidad " + ApartadosDeHojas.ClaveSismoNtc + " modos", Claves("analisis"));
        // Ronda 27: la losa maciza de la empresa ya no va en el panel (queda la de dos direcciones, la más completa); sigue en el catálogo.
        Check("sistema de piso: las dos losas macizas (una y dos direcciones), la losa nervada en el lugar de la aligerada, los pendientes (vigueta y bovedilla, losacero) y la losa de escalera",
            Claves("piso") == "losa-una-direccion losa-dos-direcciones losa-nervada pendiente:vigueta-bovedilla pendiente:losacero escalera",
            Claves("piso"));
        Check("muros estructurales: muros de carga (Rev. Muros, mampostería y concreto), muros de concreto armado, cadenas y castillos",
            Claves("muros") == "muros muros-concreto cadenas", Claves("muros"));
        Check("concreto: trabes, trabes dúctiles, columnas; pendientes muros de contención y ménsulas (sin contratrabes)",
            Claves("concreto") == "trabes trabes-ductiles columnas-concreto pendiente:muros-contencion pendiente:mensulas", Claves("concreto"));
        Check("acero: vigas, vigas HSS (su libro), columnas (pendiente), placa base, contraventeos y la subpágina de conexiones",
            Claves("acero") == "acero:vigas viga-hss pendiente:columnas-acero acero:placa-base acero:contraventeos acero:conexiones", Claves("acero"));
        // Los dos libros que subió el usuario en la ronda 7, cada uno con sus hojas por omisión en su libro.
        var nervada = panel.Buscar("losa-nervada");
        var hss = panel.Buscar("viga-hss");
        var hojasNervada = hojasDe(CatalogoMemoria.Buscar("losa-nervada")!)?.Select(h => h.Nombre).ToList() ?? new List<string>();
        var hojasHss = hojasDe(CatalogoMemoria.Buscar("viga-hss")!)?.Select(h => h.Nombre).ToList() ?? new List<string>();
        Check("la losa nervada llena el lugar de la losa aligerada, con su título y sus cinco hojas para la memoria (DATOS a RESUMEN, sin TABLAS)",
            nervada is { Titulo: "Losa aligerada (nervada en dos direcciones)", EsLibroNuevo: false, Entrada.Capitulo: "piso" }
            && nervada.Entrada!.HojasPorOmision!.SequenceEqual(new[] { "DATOS", "GEOMETRIA", "FLEXION", "CORTANTE", "RESUMEN" })
            && nervada.Entrada.HojasPorOmision!.All(hojasNervada.Contains) && hojasNervada.Contains("TABLAS")
            && CatalogoMemoria.HojasPropuestas(nervada.Entrada, hojasNervada.Select(h => (h, false)).ToList()).SequenceEqual(nervada.Entrada.HojasPorOmision!),
            string.Join(", ", hojasNervada));
        Check("la viga HSS va junto a las vigas de acero, al capítulo 4, con su hoja VIGA OR (PORTADA, ETABS, ACEROS e IMCA5 son de consulta)",
            hss is { Titulo: "Vigas de acero HSS (OR)", Entrada.Capitulo: "elementos" } && hss.Entrada!.HojasPorOmision!.SequenceEqual(new[] { "VIGA OR" })
            && hojasHss.SequenceEqual(new[] { "PORTADA", "VIGA OR", "ETABS", "ACEROS", "IMCA5" })
            && hojasHss.Where(h => h != "VIGA OR").All(CatalogoMemoria.EsAuxiliar),
            string.Join(", ", hojasHss));
        Check("cimentación: zapata corrida, aislada y combinada, cimiento de piedra, losa de cimentación; pendiente pilas y pilotes",
            Claves("cimentacion") == "zapata-corrida zapata-aislada zapata-combinada cimiento-piedra losa-cimentacion pendiente:pilas-pilotes",
            Claves("cimentacion"));

        // ---- Cada libro del catálogo en un solo lugar
        var porClave = panel.Elementos.Where(e => e.Entrada is not null).GroupBy(e => e.Entrada!.Clave).ToDictionary(g => g.Key, g => g.Count());
        var faltan = CatalogoMemoria.Hojas.Where(h => !porClave.ContainsKey(h.Clave) && !CatalogoMemoria.FueraDelPanel.Contains(h.Clave)).Select(h => h.Clave).ToList();
        Check($"los {CatalogoMemoria.Hojas.Count - CatalogoMemoria.FueraDelPanel.Count} libros del catálogo que van en el panel tienen su lugar en algún apartado", faltan.Count == 0, string.Join(", ", faltan));
        Check("ronda 27: la losa maciza de la empresa no sale en el panel pero sigue en el catálogo (las memorias que la traen la abren)",
            CatalogoMemoria.FueraDelPanel.SetEquals(new[] { "losa-maciza" }) && !porClave.ContainsKey("losa-maciza") && CatalogoMemoria.Buscar("losa-maciza") is not null);
        var repetidos = porClave.Where(kv => kv.Value > 1 && kv.Key != "acero" && kv.Key != "regularidad" && kv.Key != "cargas").Select(kv => kv.Key).ToList();
        Check("cada uno en un solo lugar; el de acero en varios (una hoja por elemento), el de sismo en dos (MOC 2015 y NTC 2023) y el de cargas en uno (ronda 28: el de antes ya no sale en el panel)",
            repetidos.Count == 0 && porClave.GetValueOrDefault("acero") == 11 && porClave.GetValueOrDefault("regularidad") == 2 && porClave.GetValueOrDefault("cargas") == 1,
            $"repetidos: {string.Join(", ", repetidos)}; acero en {porClave.GetValueOrDefault("acero")}; sismo en {porClave.GetValueOrDefault("regularidad")}; cargas en {porClave.GetValueOrDefault("cargas")}");
        Check("los elementos de acero llevan sus hojas (van a la primera); los demás, las del libro (el de sismo, las de su tramo)",
            panel.Elementos.Where(e => e.Entrada?.Clave == "acero").All(e => e.Hojas is { Count: > 0 })
            && panel.Elementos.Where(e => e.Entrada is { } x && x.Clave != "acero").All(e => e.Hojas is null)
            && panel.Elementos.Where(e => e.Tramo is not null).Select(e => e.Clave).SequenceEqual(new[] { "regularidad", ApartadosDeHojas.ClaveSismoNtc }));
        Check("las claves de los elementos no se repiten",
            panel.Elementos.Select(e => e.Clave).Distinct(StringComparer.Ordinal).Count() == panel.Elementos.Count());

        // ---- La subpágina de conexiones
        var con = panel.Subpagina(ApartadosDeHojas.Conexiones)!;
        Check("conexiones es una subpágina de acero, con «◄ Acero» para regresar, y sus grupos a momento, a cortante y placas gusset",
            con.Apartado == "acero" && con.Regreso == "◄ Acero"
            && con.Grupos.Select(g => g.Titulo).SequenceEqual(new[] { "A MOMENTO", "A CORTANTE", "PLACAS GUSSET DE CONTRAVENTEOS" }),
            string.Join(", ", con.Grupos.Select(g => g.Titulo)));
        string HojasDelGrupo(int i) => string.Join(", ", con.Grupos[i].Elementos.SelectMany(e => e.Hojas!).Select(h => h.Nombre));
        Check("a momento: unión viga-columna, RBS, placa de extremo, patines soldados, diafragmas y viga-viga soldada",
            HojasDelGrupo(0) == "UNION VIGA-COLUMNA, CONEXION RBS, CONEXION PLACA EXTREMO, CONEXION PATINES SOLDADOS, CONEXION DIAFRAGMAS, MOMENTO VIGA-VIGA SOLDADA",
            HojasDelGrupo(0));
        Check("a cortante: la conexión de placa simple; placas gusset: las cuatro hojas",
            HojasDelGrupo(1) == "CONEXION CORTANTE" && HojasDelGrupo(2) == "PLACA GUSSET, PLACA GUSSET 1, PLACA GUSSET 2, PLACA GUSSET 3",
            HojasDelGrupo(1) + " · " + HojasDelGrupo(2));

        // ---- Cada hoja nombrada existe en su libro, y todas las del libro de acero se alcanzan
        var acero = LibroConFormato.Abrir(Path.Combine(carpetaHojas, "Conexiones de Acero.xlsm"));
        var nombradas = panel.Elementos.Where(e => e.Hojas is not null).SelectMany(e => e.Hojas!.Select(h => (e.Clave, h.Nombre))).ToList();
        var noExisten = nombradas.Where(n => !acero.Hojas.Any(h => string.Equals(h.Nombre.Trim(), n.Nombre, StringComparison.OrdinalIgnoreCase)))
            .Select(n => $"{n.Clave}: {n.Nombre}").ToList();
        Check($"las {nombradas.Count} hojas nombradas existen en «Conexiones de Acero.xlsm»", noExisten.Count == 0, string.Join("; ", noExisten));
        var aMano = new[] { "RESUMEN", "ETABS", "ACEROS", "IMCA5", "PORTADA" };
        var sinElemento = acero.Hojas.Select(h => h.Nombre.Trim())
            .Where(h => !aMano.Contains(h) && !nombradas.Any(n => string.Equals(n.Nombre, h, StringComparison.OrdinalIgnoreCase))).ToList();
        Check("todas las hojas del libro de acero están en algún elemento, salvo RESUMEN, ETABS, ACEROS, IMCA5 y PORTADA (en el selector de hojas)",
            sinElemento.Count == 0, string.Join(", ", sinElemento));
        Check("y ninguna sale en dos elementos", nombradas.Select(n => n.Nombre).Distinct().Count() == nombradas.Count);
        var sinArchivo = panel.Elementos.Where(e => e.Entrada is { Archivo.Length: > 0 } x && !File.Exists(Path.Combine(carpetaHojas, x.Archivo)))
            .Select(e => e.Entrada!.Archivo).Distinct().ToList();
        Check("el libro de cada elemento está en Plantillas/Hojas (el viento es MDOC Viento, sin libro)",
            sinArchivo.Count == 0 && panel.Buscar(CatalogoMemoria.ClaveViento)?.Entrada?.Archivo == string.Empty, string.Join(", ", sinArchivo));

        // ---- Los pendientes no tienen libro
        var pendientes = panel.Elementos.Where(e => e.Pendiente is not null).ToList();
        Check("los 6 pendientes: vigueta y bovedilla, losacero, muros de contención, ménsulas, columnas de acero, pilas y pilotes (la losa aligerada ya tiene su libro)",
            pendientes.Select(p => p.Titulo).SequenceEqual(new[]
            {
                "Vigueta y bovedilla", "Losacero", "Muros de contención", "Ménsulas de trabes", "Columnas de acero", "Pilas y pilotes",
            }), string.Join(", ", pendientes.Select(p => p.Titulo)));
        Check("ningún pendiente tiene libro, y ningún libro de Plantillas/Hojas cae en uno",
            pendientes.All(p => p.Entrada is null && p.Hojas is null)
            && archivos.All(a => ApartadosDeHojas.Lugar(a).Pendiente is null),
            string.Join(", ", archivos.Where(a => ApartadosDeHojas.Lugar(a).Pendiente is not null)));

        // ---- La detección de libros nuevos, con nombres de ejemplo
        var ejemplos = new (string Archivo, string Apartado, string? Pendiente)[]
        {
            ("LOSACERO - NTC 2023.xlsx", "piso", "pendiente:losacero"),
            // La losa aligerada ya tiene su libro (la nervada): otra va a sistema de piso, al final.
            ("Losa Aligerada.xlsm", "piso", null),
            ("LOSA NERVADA 2023.xlsx", "piso", null),
            ("VIGUETA_Y_BOVEDILLA.xlsx", "piso", "pendiente:vigueta-bovedilla"),
            ("MUROS DE CONTENCIÓN.xlsm", "concreto", "pendiente:muros-contencion"),
            ("MÉNSULAS.xlsx", "concreto", "pendiente:mensulas"),
            ("COLUMNAS DE ACERO.xlsx", "acero", "pendiente:columnas-acero"),
            ("PILAS Y PILOTES - NTC 2023.xlsx", "cimentacion", "pendiente:pilas-pilotes"),
            ("PILOTES.xlsm", "cimentacion", "pendiente:pilas-pilotes"),
            ("ZAPATA DE COLINDANCIA.xlsx", "cimentacion", null),
            ("LOSA DE CIMENTACION 2.xlsx", "cimentacion", null),
            ("CONTRATRABES.xlsx", "cimentacion", null),
            ("VIGAS DE ACERO.xlsx", "acero", null),
            ("ARMADURAS.xlsm", "acero", null),
            ("MUROS DE CONCRETO 2.xlsx", "muros", null),
            ("LOSA RETICULAR CASETONES.xlsx", "piso", null),
            ("TRABE DE LIGA.xlsx", "concreto", null),
            ("ESPECTRO NTC.xlsx", "analisis", null),
            ("PILASTRAS.xlsx", ApartadosDeHojas.Otros, null),
            ("Libro1.xlsx", ApartadosDeHojas.Otros, null),
        };
        var malos = ejemplos.Select(x => (x, l: ApartadosDeHojas.Lugar(x.Archivo))).Where(t => t.l.Apartado != t.x.Apartado || t.l.Pendiente != t.x.Pendiente)
            .Select(t => $"{t.x.Archivo} → {t.l.Apartado}/{t.l.Pendiente ?? "-"} (se esperaba {t.x.Apartado}/{t.x.Pendiente ?? "-"})").ToList();
        Check($"un libro nuevo va al lugar que dice su nombre ({ejemplos.Length} nombres de ejemplo: el pendiente si lo llena, «MUROS DE CONTENCIÓN» a concreto, «LOSA DE CIMENTACION» a cimentación, «VIGAS DE ACERO» a acero, «PILASTRAS» no es pila)",
            malos.Count == 0, string.Join("; ", malos));
        Check("no cuentan los temporales de Excel (~$...) ni lo que no es .xlsx o .xlsm",
            !ApartadosDeHojas.EsLibroDeExcel("~$LOSACERO.xlsx") && !ApartadosDeHojas.EsLibroDeExcel("notas.txt") && !ApartadosDeHojas.EsLibroDeExcel("LOSA.xls")
            && ApartadosDeHojas.EsLibroDeExcel("LOSACERO.XLSM"));

        var conNuevos = ApartadosDeHojas.Armar(archivos.Concat(new[]
        {
            "LOSACERO 1.xlsx", "LOSACERO 2.xlsx", "~$LOSACERO 1.xlsx", "PILAS Y PILOTES.xlsm", "ZAPATA DE COLINDANCIA.xlsx", "Libro1.xlsx", "notas.txt",
            "zapata_corrida_ntc2023.XLSM",
        }));
        var piso = conNuevos.Apartados.First(a => a.Clave == "piso").Elementos;
        var i1 = piso.ToList().FindIndex(e => e.Clave == "libro:LOSACERO 1.xlsx");
        Check("el libro nuevo toma el lugar de su pendiente, con su nombre; un segundo del mismo pendiente va justo después",
            i1 == 4 && piso[i1].Titulo == "Losacero" && piso[i1 + 1].Clave == "libro:LOSACERO 2.xlsx" && piso[i1 + 1].Titulo == "LOSACERO 2"
            && piso.All(e => e.Clave != "pendiente:losacero") && piso[i1].EsLibroNuevo,
            string.Join(" ", piso.Select(e => e.Clave)));
        var cim = conNuevos.Apartados.First(a => a.Clave == "cimentacion").Elementos;
        var otros = conNuevos.Apartados.First(a => a.Clave == ApartadosDeHojas.Otros).Elementos;
        Check("los que no llenan un pendiente van al final de su apartado, y los que no dicen nada a «Otros libros»",
            cim[^1].Clave == "libro:ZAPATA DE COLINDANCIA.xlsx" && cim.Any(e => e.Clave == "libro:PILAS Y PILOTES.xlsm" && e.Titulo == "Pilas y pilotes")
            && otros.Count == 1 && otros[0].Clave == "libro:Libro1.xlsx" && otros[0].Titulo == "Libro1",
            string.Join(" ", cim.Select(e => e.Clave)) + " | " + string.Join(" ", otros.Select(e => e.Clave)));
        Check("un nombre del catálogo con otras mayúsculas no es libro nuevo, y los temporales y los .txt no entran",
            conNuevos.LibrosNuevos.Count == 5 && conNuevos.LibrosNuevos.All(l => l.Archivo is not ("zapata_corrida_ntc2023.XLSM" or "~$LOSACERO 1.xlsx" or "notas.txt")),
            string.Join(", ", conNuevos.LibrosNuevos.Select(l => l.Archivo)));

        // ---- Las entradas al vuelo: clave y capítulo de la memoria
        var capitulos = new (string Archivo, string Capitulo)[]
        {
            ("LOSACERO 1.xlsx", "piso"), ("PILAS Y PILOTES.xlsm", "cimentacion"), ("ZAPATA DE COLINDANCIA.xlsx", "cimentacion"), ("Libro1.xlsx", "elementos"),
        };
        Check("la entrada de un libro nuevo se hace al vuelo: clave «libro:<archivo>», título del pendiente y capítulo según el apartado (piso → piso, cimentación → cimentacion, otros → elementos)",
            capitulos.All(c => conNuevos.LibrosNuevos.First(l => l.Archivo == c.Archivo).Entrada is { } e
                               && e.Clave == "libro:" + c.Archivo && e.Archivo == c.Archivo && e.Capitulo == c.Capitulo)
            && conNuevos.Entrada("libro:LOSACERO 1.xlsx")?.Titulo == "DISEÑO DE LOSACERO"
            && conNuevos.Entrada("libro:Libro1.xlsx")?.Titulo == "LIBRO1"
            && CatalogoMemoria.Buscar("libro:LOSACERO 1.xlsx") is null,
            string.Join(", ", conNuevos.LibrosNuevos.Select(l => $"{l.Archivo}: {l.Entrada.Clave} cap. {l.Entrada.Capitulo}")));
        var masNuevos = ApartadosDeHojas.Armar(new[] { "MUROS DE BLOCK.xlsx", "MENSULAS.xlsx", "CONEXIONES A MOMENTO 2.xlsm", "ANALISIS DE VIENTO.xlsx" });
        string Cap(string archivo) => masNuevos.LibrosNuevos.FirstOrDefault(l => l.Archivo == archivo) is { } l ? $"{l.Apartado}/{l.Entrada.Capitulo}" : "?";
        Check("muros, concreto y acero van al capítulo 4 («elementos»); análisis al 2 («analisis»)",
            Cap("MUROS DE BLOCK.xlsx") == "muros/elementos" && Cap("MENSULAS.xlsx") == "concreto/elementos"
            && Cap("CONEXIONES A MOMENTO 2.xlsm") == "acero/elementos" && Cap("ANALISIS DE VIENTO.xlsx") == "analisis/analisis",
            string.Join(", ", masNuevos.LibrosNuevos.Select(l => $"{l.Archivo}: {l.Apartado} → {l.Entrada.Capitulo}")));

        // ---- Una memoria con un libro nuevo: al final de su capítulo, sin mover lo que ya estaba
        MemoriaConLibroNuevo(carpetaHojas, salida);

        // ---- Los renglones que pinta la ventana
        Renglones(panel, carpetaHojas, hojasDe);

        // ---- El catálogo de la memoria no cambió
        Check("el catálogo de la memoria no cambió: sus 6 capítulos, en su orden",
            string.Join(" ", CatalogoMemoria.Capitulos.Select(c => $"{c.Orden}:{c.Clave}")) == "1:consideraciones 2:analisis 3:piso 4:elementos 5:cimentacion 6:especificaciones");
        Check("y sus 22 libros (con la losa nervada y la viga HSS de la ronda 7), con su clave, su archivo y su capítulo, en su orden",
            string.Join(" ", CatalogoMemoria.Hojas.Select(h => $"{h.Clave}@{h.Capitulo}")) ==
            "cargas@consideraciones viento@analisis regularidad@analisis modos@analisis losa-maciza@piso escalera@piso losa-una-direccion@piso "
            + "losa-dos-direcciones@piso losa-nervada@piso muros@elementos muros-concreto@elementos trabes@elementos trabes-ductiles@elementos columnas-concreto@elementos "
            + "cadenas@elementos acero@elementos viga-hss@elementos losa-cimentacion@cimentacion zapata-corrida@cimentacion zapata-aislada@cimentacion "
            + "zapata-combinada@cimentacion cimiento-piedra@cimentacion",
            string.Join(" ", CatalogoMemoria.Hojas.Select(h => $"{h.Clave}@{h.Capitulo}")));

        // ---- Nunca «placa» para un muro
        var textos = panel.Apartados.Where(a => a.Clave != "acero").SelectMany(a => a.Elementos.Select(e => (a.Clave, e.Titulo + " " + e.Descripcion)))
            .Concat(panel.Apartados.Select(a => (a.Clave, a.Titulo + " " + a.Descripcion)).Where(t => t.Clave != "acero")).ToList();
        Check("fuera de acero ningún texto del panel dice «placa» (los muros son muros)",
            textos.All(t => !t.Item2.Contains("placa", StringComparison.OrdinalIgnoreCase)),
            string.Join("; ", textos.Where(t => t.Item2.Contains("placa", StringComparison.OrdinalIgnoreCase)).Select(t => t.Item2)));
    }

    private static void MemoriaConLibroNuevo(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "Apartados con un libro nuevo");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        // La carpeta Plantillas/Hojas de la prueba: la de siempre más un libro nuevo (una copia de
        // la losa en una dirección con el nombre que tendría el de losacero).
        var plantillas = Path.Combine(carpeta, "Plantillas", "Hojas");
        Directory.CreateDirectory(plantillas);

        foreach (var f in Directory.GetFiles(carpetaHojas))
        {
            File.Copy(f, Path.Combine(plantillas, Path.GetFileName(f)));
        }

        const string Nuevo = "LOSACERO - NTC 2023.xlsx";
        File.Copy(Path.Combine(carpetaHojas, "LOSA EN UNA DIRECCION - NTC 2023.xlsx"), Path.Combine(plantillas, Nuevo));
        var panel = ApartadosDeHojas.Armar(Directory.GetFiles(plantillas));
        var entrada = panel.Entrada(ApartadosDeHojas.PrefijoLibro + Nuevo);
        Check("el libro nuevo de la carpeta entra solo en el lugar de «Losacero»",
            entrada is not null && panel.Buscar(entrada.Clave)?.Titulo == "Losacero" && panel.Buscar("pendiente:losacero") is null);

        if (entrada is null)
        {
            return;
        }

        // Una memoria con libros de los tres capítulos, como la haría el usuario.
        var memoria = Path.Combine(carpeta, "Memoria");
        Directory.CreateDirectory(memoria);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CASA CON LOSACERO" });

        SeccionMemoria Agregar(HojaCatalogo e)
        {
            // El mismo camino que «Copia nueva» de la pestaña (NuevaCopia → AgregarLibro).
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(plantillas, e.Archivo), memoria);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(memoria, rel));
            return EditorMemoria.AgregarHoja(p, e, rel, CatalogoMemoria.HojasPropuestas(e, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), e.Titulo, e.Capitulo);
        }

        foreach (var clave in new[] { "losa-maciza", "losa-una-direccion", "trabes", "zapata-aislada" })
        {
            Agregar(CatalogoMemoria.Buscar(clave)!);
        }

        var antes = p.Secciones.Select(s => s.Id).ToList();
        var nueva = Agregar(entrada);
        var otra = Agregar(entrada);
        var numeros = EditorMemoria.NumerarVisibles(p);
        var piso = p.Secciones.Where(s => numeros.ContainsKey(s) && numeros[s].StartsWith("3.", StringComparison.Ordinal)).Select(s => $"{numeros[s]} {s.Titulo}").ToList();
        Check("en la memoria va al final de su capítulo (3. Sistema de piso), con el título del pendiente; una segunda copia, justo después",
            numeros.GetValueOrDefault(nueva) == "3.3" && numeros.GetValueOrDefault(otra) == "3.4" && nueva.Titulo == "DISEÑO DE LOSACERO"
            && nueva.Plantilla == "libro:" + Nuevo && nueva.Fuente!.Hojas.Count > 0,
            string.Join(" · ", piso));
        Check("lo que ya estaba no se movió ni cambió de número",
            p.Secciones.Select(s => s.Id).Where(id => id != nueva.Id && id != otra.Id).SequenceEqual(antes)
            && numeros.Where(kv => kv.Key.Plantilla is "trabes" or "zapata-aislada").Select(kv => kv.Value).OrderBy(x => x).SequenceEqual(new[] { "4.1", "5.1" }));

        var estado = new EstadoDeLaMemoria(p);
        var renglones = panel.Renglones(new EstadoDelPanel { Abiertos = { "piso" } }, estado, HojasDe(plantillas));
        Check("y en el panel sale en verde, «en la memoria», con sus hojas (las cuatro visibles, que son las que se proponen sin catálogo)",
            renglones.FirstOrDefault(r => r.Clave == entrada.Clave) is { EnMemoria: true, Tipo: TipoDeRenglon.Elemento } r && r.Detalle.EndsWith("en la memoria", StringComparison.Ordinal)
            && r.Hojas.Count == 4 && r.Hojas.All(h => h.EnMemoria),
            string.Join(" | ", renglones.Where(x => x.Clave == entrada.Clave).Select(x => $"{x.Detalle} [{string.Join(", ", x.Hojas.Select(h => h.Nombre + (h.EnMemoria ? "*" : "")))}]")));

        // Se calcula y se ve como app como cualquier otro.
        var ruta = ArchivoMemoria.Absoluta(memoria, nueva.Fuente!.Archivo);
        var calc = LibroCalculo.Abrir(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        var hoja = fmt.Hojas.First(h => !h.Oculta).Nombre;
        var app = AppDeHoja.Armar(calc, fmt, hoja, Path.GetFileName(ruta), BotonesMacro.Leer(ruta).GetValueOrDefault(hoja));
        Check("se abre y se calcula como los demás: su primera hoja como app, con sus datos y resultados",
            app.Datos > 10 && app.Resultados > 10 && GeneradorApp.Html(app, entrada.Titulo, new[] { hoja }, false).Contains("<h1>", StringComparison.Ordinal),
            $"{app.Datos} datos, {app.Resultados} resultados");
    }

    private static void Renglones(PanelDeHojas panel, string carpetaHojas, Func<HojaCatalogo, IReadOnlyList<(string Nombre, bool Oculta)>?> hojasDe)
    {
        var estado = new EstadoDelPanel();
        var cerrados = panel.Renglones(estado, EstadoDeLaMemoria.SinMemoria, hojasDe);
        Check("con todo cerrado se ven los seis apartados, sin «Otros libros» (está vacío), cada uno con su cuenta",
            cerrados.Count == 6 && cerrados.All(r => r.Tipo == TipoDeRenglon.Apartado && !r.Abierto)
            && cerrados[4].Detalle == "12 cálculos · 1 pendiente" && cerrados[1].Detalle == "4 cálculos · 2 pendientes",
            string.Join(" | ", cerrados.Select(r => $"{r.Titulo}: {r.Detalle}")));

        // Una memoria con el libro de acero (sus hojas por omisión y la placa base) y la losa maciza.
        var p = EditorMemoria.Nueva();
        var aceroE = CatalogoMemoria.Buscar("acero")!;
        EditorMemoria.AgregarHoja(p, aceroE, "hojas/Conexiones de Acero.xlsm", aceroE.HojasPorOmision!);
        EditorMemoria.AgregarHoja(p, CatalogoMemoria.Buscar("losa-maciza")!, "hojas/LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", new[] { "RESUMEN" });
        var memoria = new EstadoDeLaMemoria(p);

        estado.Alternar("acero");
        estado.Elegido = "acero:placa-base";
        var conAcero = panel.Renglones(estado, memoria, hojasDe);
        var deAcero = conAcero.SkipWhile(r => r.Clave != "acero").Skip(1).TakeWhile(r => r.Tipo != TipoDeRenglon.Apartado).ToList();
        Check("al abrir ACERO salen sus seis elementos debajo de su encabezado, y los demás apartados siguen cerrados",
            deAcero.Select(r => r.Tipo).SequenceEqual(new[]
            {
                TipoDeRenglon.Elemento, TipoDeRenglon.Elemento, TipoDeRenglon.Pendiente, TipoDeRenglon.Elemento, TipoDeRenglon.Elemento, TipoDeRenglon.Subpagina,
            })
            && conAcero.Count == 12 && conAcero.Single(r => r.Clave == "acero").Abierto,
            string.Join(" | ", conAcero.Select(r => $"{r.Tipo}:{r.Titulo}")));
        var vigas = deAcero[0];
        Check("vigas: sus cuatro hojas como botones, en verde la que está en la memoria (REVISION DE VIGAS), y el elemento en verde",
            vigas.Hojas.Select(h => h.Nombre).SequenceEqual(new[] { "REVISION DE VIGAS", "VIGAS SECUNDARIAS", "VIBRACIONES", "ATIESADORES" })
            && vigas.Hojas.Count(h => h.EnMemoria) == 1 && vigas.Hojas[0].EnMemoria && vigas.EnMemoria && vigas.VerHojas
            && vigas.Hojas.All(h => h.Ayuda is { Length: > 10 }),
            string.Join(", ", vigas.Hojas.Select(h => h.Nombre + (h.EnMemoria ? "*" : ""))));
        var hojasHssPanel = string.Join(", ", deAcero[1].Hojas.Select(h => h.Nombre));
        Check("las vigas HSS: su libro entero, con sus cinco hojas visibles, sin estar en la memoria",
            deAcero[1] is { Clave: "viga-hss", EnMemoria: false, Elegido: false, VerHojas: true } && deAcero[1].Hojas.Count == 5
            && deAcero[1].Ayuda.Contains("Libro: VIGA HSS - NTC 2023.xlsm", StringComparison.Ordinal),
            deAcero[1].Detalle + " · " + hojasHssPanel);
        Check("placa base: en verde (la llena el libro en 4.5) y marcada como elegida; contraventeos no",
            deAcero[3] is { EnMemoria: true, Elegido: true, VerHojas: true } && deAcero[4] is { EnMemoria: false, Elegido: false }
            && deAcero[4].Hojas.Count == 6,
            $"{deAcero[3].Detalle} · {deAcero[4].Detalle}");
        Check("el encabezado de ACERO dice cuántos de sus cálculos están en la memoria",
            conAcero.Single(r => r.Clave == "acero").Detalle == "12 cálculos · 1 pendiente · 2 en la memoria" && conAcero.Single(r => r.Clave == "acero").EnMemoria,
            conAcero.Single(r => r.Clave == "acero").Detalle);
        Check("el pendiente de columnas de acero dice que falta su libro",
            deAcero[2] is { Tipo: TipoDeRenglon.Pendiente, Elemento.Pendiente: not null } pend && pend.Detalle == ApartadosDeHojas.TextoPendiente
            && pend.Ayuda.Contains("«COLUMNA y ACERO»", StringComparison.Ordinal),
            deAcero[2].Ayuda);

        estado.Pagina = ApartadosDeHojas.Conexiones;
        estado.Elegido = "acero:gusset";
        var sub = panel.Renglones(estado, memoria, hojasDe);
        Check("la subpágina de conexiones: «◄ Acero», su título, y sus grupos con sus conexiones",
            sub.Select(r => r.Tipo).SequenceEqual(new[] { TipoDeRenglon.Regreso, TipoDeRenglon.Pagina, TipoDeRenglon.Grupo }
                .Concat(Enumerable.Repeat(TipoDeRenglon.Elemento, 6)).Append(TipoDeRenglon.Grupo).Append(TipoDeRenglon.Elemento)
                .Append(TipoDeRenglon.Grupo).Append(TipoDeRenglon.Elemento))
            && sub[0].Titulo == "◄ Acero" && sub[0].Clave == "acero" && sub[1].Titulo == "CONEXIONES",
            string.Join(" | ", sub.Select(r => $"{r.Tipo}:{r.Titulo}")));
        var gusset = sub[^1];
        Check("la placa gusset trae sus cuatro hojas con el nombre exacto del libro («PLACA GUSSET » lleva un espacio al final)",
            gusset.Elegido && gusset.Hojas.Count == 4 && gusset.Hojas[0].Nombre == "PLACA GUSSET " && gusset.VerHojas,
            string.Join(", ", gusset.Hojas.Select(h => "«" + h.Nombre + "»")));
        Check("una conexión de una sola hoja no lleva botones (se elige y ya)",
            sub[3] is { Tipo: TipoDeRenglon.Elemento, VerHojas: false } && sub[3].Hojas.Count == 1);

        estado.Pagina = null;
        estado.Abiertos.Clear();
        estado.Alternar("muros");
        estado.Alternar("analisis");
        var mur = panel.Renglones(estado, memoria, hojasDe);
        var rev = mur.Single(r => r.Tipo == TipoDeRenglon.Elemento && r.Clave == "muros");
        var revLibro = LibroConFormato.Abrir(Path.Combine(carpetaHojas, "Rev. Muros.Mampo.xlsm"));
        Check("un libro entero (Rev. Muros) lleva las hojas visibles del libro, como antes",
            rev.Hojas.Select(h => h.Nombre).SequenceEqual(revLibro.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre)) && !rev.EnMemoria,
            $"{rev.Hojas.Count} hojas");
        Check("el viento no lleva hojas (lleva a su pestaña) y dice a qué capítulo va",
            mur.Single(r => r.Clave == CatalogoMemoria.ClaveViento) is { Hojas.Count: 0, VerHojas: false } v && v.Ayuda.Contains("capítulo 2", StringComparison.Ordinal),
            mur.Single(r => r.Clave == CatalogoMemoria.ClaveViento).Ayuda);
        Check("las cargas se eligen en análisis pero van al capítulo 1 de la memoria, como siempre",
            mur.Single(r => r.Clave == "cargas").Ayuda.Contains("capítulo 1. CONSIDERACIONES DE PROYECTO", StringComparison.Ordinal));

        // Dónde está lo que se edita desde la memoria («Editar en CadLink»).
        Check("«Editar en CadLink» encuentra el elemento de una hoja: CONEXION RBS en la subpágina, PLACA BASE en acero, RESUMEN en vigas (el primero del libro)",
            panel.ElementoDe("acero", "CONEXION RBS")?.Clave == "acero:rbs"
            && panel.DondeEsta(panel.ElementoDe("acero", "CONEXION RBS")!) == ("acero", ApartadosDeHojas.Conexiones)
            && panel.ElementoDe("acero", "PLACA BASE")?.Clave == "acero:placa-base"
            && panel.ElementoDe("acero", "RESUMEN")?.Clave == "acero:vigas"
            && panel.ElementoDe("trabes", "TRABE")?.Clave == "trabes" && panel.DondeEsta(panel.ElementoDe("trabes", null)!) == ("concreto", null)
            && panel.ElementoDe("propio", "X") is null);

        // ---- El sismo del MDOC CFE 2015 y el de las NTC 2023: el mismo libro, separados en dos (ronda 18, «las de la NTC empiezan
        // desde ESPECTRO 2023»).
        var entradaSismo = CatalogoMemoria.Buscar("regularidad")!;
        var hojasSismo = hojasDe(entradaSismo)!;
        var visiblesSismo = hojasSismo.Where(h => !h.Oculta).Select(h => h.Nombre.Trim()).ToList();
        var moc = mur.Single(r => r.Clave == "regularidad");
        var ntc = mur.Single(r => r.Clave == ApartadosDeHojas.ClaveSismoNtc);
        var corte = visiblesSismo.IndexOf(CatalogoMemoria.HojaNtc2023);
        Check("sismo: «Sismo dinámico (MDOC CFE 2015)» lleva de IRREGULARIDADES a DESPLAZAMIENTOS HORIZONTALES y «Sismo dinámico (NTC 2023)» de ESPECTRO NTC 2023 a TIPOS DE ESTRUCTURA",
            corte > 0 && moc.Titulo == "Sismo dinámico (MDOC CFE 2015)" && ntc.Titulo == "Sismo dinámico (NTC 2023)"
            && moc.Hojas.Select(h => h.Nombre.Trim()).SequenceEqual(visiblesSismo.Take(corte))
            && ntc.Hojas.Select(h => h.Nombre.Trim()).SequenceEqual(visiblesSismo.Skip(corte))
            && moc.Hojas[0].Nombre == "IRREGULARIDADES" && moc.Hojas[^1].Nombre == "DESPLAZAMIENTOS HORIZONTALES"
            && ntc.Hojas[0].Nombre == "ESPECTRO NTC 2023" && ntc.Hojas[^1].Nombre == "TIPOS DE ESTRUCTURA",
            "MOC: " + string.Join(", ", moc.Hojas.Select(h => h.Nombre)) + " | NTC: " + string.Join(", ", ntc.Hojas.Select(h => h.Nombre)));
        Check("sismo: los dos son el mismo libro del catálogo (la misma copia y el mismo capítulo); el de las NTC abre en ESPECTRO NTC 2023, el del MDOC en la de siempre",
            ReferenceEquals(moc.Elemento!.Entrada, ntc.Elemento!.Entrada) && ntc.Elemento.PrimeraHoja == CatalogoMemoria.HojaNtc2023 && moc.Elemento.PrimeraHoja is null);

        var pSismo = EditorMemoria.Nueva();
        EditorMemoria.AgregarHoja(pSismo, entradaSismo, "hojas/" + entradaSismo.Archivo, entradaSismo.HojasPorOmision!);
        var conSismo = panel.Renglones(estado, new EstadoDeLaMemoria(pSismo), hojasDe);
        Check("sismo en la memoria (sus hojas son del MDOC): el del MDOC CFE 2015 sale «en la memoria», el de las NTC 2023 no",
            conSismo.Single(r => r.Clave == "regularidad").EnMemoria && !conSismo.Single(r => r.Clave == ApartadosDeHojas.ClaveSismoNtc).EnMemoria);
        var nombresSismo = hojasSismo.Select(h => h.Nombre).ToList();
        Check("sismo: una hoja de las NTC 2023 marca su elemento (VO MIN, SEGUNDO ORDEN), una del MDOC el otro (CORTANTE BASAL X); sin las hojas del libro, el del MDOC",
            panel.ElementoDe("regularidad", "VO MIN", nombresSismo)?.Clave == ApartadosDeHojas.ClaveSismoNtc
            && panel.ElementoDe("regularidad", "SEGUNDO ORDEN", nombresSismo)?.Clave == ApartadosDeHojas.ClaveSismoNtc
            && panel.ElementoDe("regularidad", "CORTANTE BASAL X", nombresSismo)?.Clave == "regularidad"
            && panel.ElementoDe("regularidad", "VO MIN")?.Clave == "regularidad");
        var grupos = CatalogoMemoria.HojasPorTramo(entradaSismo, visiblesSismo);
        Check("sismo: CatalogoMemoria.HojasPorTramo da los dos tramos (MOC 2015 y NTC 2023) con todas las hojas, en orden; un libro sin tramos, uno solo",
            grupos.Count == 2 && grupos[0].Tramo?.Titulo == CatalogoMemoria.TramoMoc2015 && grupos[1].Tramo?.Titulo == CatalogoMemoria.TramoNtc2023
            && grupos.SelectMany(g => g.Hojas).SequenceEqual(visiblesSismo)
            && CatalogoMemoria.HojasPorTramo(CatalogoMemoria.Buscar("trabes"), visiblesSismo) is [{ Tramo: null } solo] && solo.Hojas.Count == visiblesSismo.Count
            && CatalogoMemoria.TramoDe(entradaSismo, visiblesSismo, "CÁLCULO DE TORSIÓN")?.Titulo == CatalogoMemoria.TramoNtc2023);
    }

    // ======================================================================
    //  LA MAQUETA DEL PANEL («apartados-demo»)
    //
    //  El panel pintado en HTML con los mismos renglones que pinta la ventana y los colores de
    //  Tema.cs (se leen del archivo, así que la maqueta tiene los de verdad), junto a la página de
    //  la hoja elegida como app (GeneradorApp), para ver que la ventana y la página llevan los mismos
    //  colores. Es una maqueta: la ventana real es WPF (MainWindow.xaml) y aquí no se puede abrir.
    // ======================================================================

    public static int Demo(string carpetaHojas, string temaCs, string salida)
    {
        Directory.CreateDirectory(salida);
        var paletas = Paletas(File.ReadAllText(temaCs));
        var panel = ApartadosDeHojas.Armar(Directory.GetFiles(carpetaHojas).Append("LOSACERO - NTC 2023.xlsx"));
        var hojasDe = HojasDe(carpetaHojas);

        // La memoria de la maqueta: el libro de acero (con la placa base) y la losa maciza.
        var p = EditorMemoria.Nueva();
        var aceroE = CatalogoMemoria.Buscar("acero")!;
        EditorMemoria.AgregarHoja(p, aceroE, "hojas/Conexiones de Acero.xlsm", aceroE.HojasPorOmision!);
        EditorMemoria.AgregarHoja(p, CatalogoMemoria.Buscar("losa-maciza")!, "hojas/LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm", new[] { "RESUMEN" });
        var memoria = new EstadoDeLaMemoria(p);

        // La página de la hoja elegida, como la arma CadLink.
        var acero = Path.Combine(carpetaHojas, "Conexiones de Acero.xlsm");
        var calc = LibroCalculo.Abrir(acero);
        var fmt = LibroConFormato.Abrir(acero);
        var botones = BotonesMacro.Leer(acero);
        var visibles = fmt.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();

        string Pagina(string hoja, bool oscuro)
        {
            var nombre = $"app-{(oscuro ? "oscuro" : "claro")}-{Regex.Replace(hoja.Trim(), "[^A-Za-z0-9]+", "-")}.html";
            var app = AppDeHoja.Armar(calc, fmt, hoja, "Conexiones de Acero.xlsm", botones.GetValueOrDefault(hoja));
            File.WriteAllText(Path.Combine(salida, nombre), GeneradorApp.Html(app, aceroE.Titulo, visibles.Contains(hoja) ? visibles : visibles.Append(hoja).ToList(), oscuro),
                new UTF8Encoding(false));
            return nombre;
        }

        var estados = new (string Nombre, Action<EstadoDelPanel> Poner, string? Hoja, string Combo, string Estado)[]
        {
            ("acero", e => { e.Abiertos.Add("acero"); e.Elegido = "acero:placa-base"; }, "PLACA BASE", "PLACA BASE",
                "ACERO abierto y «Placa base» elegida: abre el libro de acero en su hoja. En verde, lo que está en la memoria abierta."),
            ("conexiones", e => { e.Abiertos.Add("acero"); e.Pagina = ApartadosDeHojas.Conexiones; e.Elegido = "acero:rbs"; }, "CONEXION RBS", "CONEXION RBS  (oculta)",
                "La subpágina de Conexiones (el renglón de arriba regresa a Acero): «Viga de sección reducida (RBS)» elegida; su hoja está oculta en el libro y se abre igual."),
            ("piso", e => { e.Abiertos.Add("piso"); e.Abiertos.Add("muros"); e.Elegido = "libro:LOSACERO - NTC 2023.xlsx"; }, null, "LOSACERO",
                "SISTEMA DE PISO y MUROS ESTRUCTURALES abiertos: los pendientes, y un libro nuevo de ejemplo («LOSACERO - NTC 2023.xlsx») en el lugar de «Losacero»."),
        };

        foreach (var oscuro in new[] { false, true })
        {
            foreach (var (nombre, poner, hoja, combo, texto) in estados)
            {
                var estado = new EstadoDelPanel();
                poner(estado);
                var renglones = panel.Renglones(estado, memoria, hojasDe);
                var html = Maqueta(renglones, paletas[oscuro ? "Noche" : "Claro"], oscuro, hoja is null ? null : Pagina(hoja, oscuro), combo, texto);
                var destino = Path.Combine(salida, $"apartados-{nombre}-{(oscuro ? "oscuro" : "claro")}.html");
                File.WriteAllText(destino, html, new UTF8Encoding(false));
                Console.WriteLine($"{destino}: {renglones.Count} renglones");
            }
        }

        return 0;
    }

    /// <summary>Las dos paletas de Tema.cs («Claro» y «Noche»), leídas del archivo.</summary>
    public static Dictionary<string, Dictionary<string, string>> Paletas(string temaCs)
    {
        var res = new Dictionary<string, Dictionary<string, string>>();

        foreach (var nombre in new[] { "Claro", "Noche" })
        {
            var m = Regex.Match(temaCs, nombre + @" = new\(\)\s*\{(.*?)\n    \};", RegexOptions.Singleline);
            res[nombre] = Regex.Matches(m.Groups[1].Value, @"\[""(\w+)""\] = ""#([0-9A-Fa-f]{8})""")
                .ToDictionary(x => x.Groups[1].Value, x => "#" + x.Groups[2].Value[2..].ToLowerInvariant());
        }

        return res;
    }

    private static string H(string s) => WebUtility.HtmlEncode(s);

    /// <summary>
    /// Las flechas ►, ▼ y ◄ dibujadas (el navegador de las capturas no trae una letra con esos
    /// caracteres; en la ventana los dibuja Segoe UI).
    /// </summary>
    private static string Flecha(char c, string color, double tam = 8)
    {
        var puntos = c switch
        {
            '▼' => "0,1 8,1 4,7",
            '◄' => "7,0 7,8 1,4",
            _ => "1,0 1,8 7,4",
        };
        return $"<svg width=\"{tam.ToString(CultureInfo.InvariantCulture)}\" height=\"{tam.ToString(CultureInfo.InvariantCulture)}\" viewBox=\"0 0 8 8\" " +
               $"style=\"vertical-align:0;margin-right:4px\"><polygon points=\"{puntos}\" fill=\"{color}\"/></svg>";
    }

    /// <summary>
    /// Una ventana de maqueta: la barra de arriba y las pestañas, el panel a la izquierda (con los
    /// renglones como los pinta la plantilla de MainWindow.xaml) y la hoja a la derecha.
    /// </summary>
    private static string Maqueta(IReadOnlyList<RenglonDeHojas> renglones, IReadOnlyDictionary<string, string> c, bool oscuro, string? pagina, string combo, string estado)
    {
        string B(string brocha) => c.TryGetValue(brocha, out var v) ? v : "#ff00ff";
        const string Verde = "rgba(156,214,143,0.44)";   // EntradaHojaVista.VerdeMemoria (#709CD68F)
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>Maqueta del panel de hojas de cálculo</title><style>");
        sb.Append($@"
*{{box-sizing:border-box;}}
body{{margin:0;background:{B("WindowBrush")};color:{B("TextBrush")};font:12.5px 'Segoe UI Variable Text','Segoe UI',Arial,sans-serif;}}
.barra{{background:{B("TabStripBrush")};border-bottom:1px solid {B("BorderBrush")};padding:4px 8px;display:flex;align-items:center;gap:2px;}}
.barra span{{padding:5px 10px;border-radius:4px;}}
.barra .sep{{width:1px;height:18px;background:{B("BorderBrush")};margin:0 7px;padding:0;}}
.barra .tenue{{color:{B("MutedTextBrush")};font-size:11.5px;margin-left:12px;}}
.tira{{background:{B("TabStripBrush")};padding:7px 10px 0 10px;margin:6px 8px 0 8px;display:flex;flex-wrap:wrap;gap:3px;}}
.tab{{background:{B("TabInactiveBrush")};border:1px solid {B("BorderBrush")};border-bottom:0;border-radius:7px 7px 0 0;padding:5px 13px;font-size:11.5px;}}
.tab.activa{{background:{B("SurfaceBrush")};color:{B("BrandDarkBrush")};font-weight:600;box-shadow:inset 0 3px 0 {B("BrandBrush")};}}
.hoja{{background:{B("SurfaceBrush")};border-top:1px solid {B("BorderBrush")};margin:0 8px;padding:8px 10px 6px 10px;display:flex;gap:8px;height:900px;}}
.izq{{width:300px;flex:none;display:flex;flex-direction:column;}}
.titulo{{font-size:14px;font-weight:600;color:{B("BrandDarkBrush")};margin:0 0 1px 0;}}
.sub{{font-size:11.5px;color:{B("MutedTextBrush")};margin:0 0 6px 0;}}
.panel{{flex:1;border:1px solid {B("BorderBrush")};background:{B("SurfaceBrush")};border-radius:4px;padding:3px;overflow:auto;}}
.r{{position:relative;border-radius:4px;padding:5px 7px 5px 9px;margin:1px 0;cursor:pointer;}}
.r:hover{{background:{B("TabHoverBrush")};}}
.r.elemento,.r.pendiente,.r.subpagina{{margin-left:8px;}}
.r.elegido{{background:{B("SelectionBrush")};}}
.r.memoria{{background:{Verde};}}
.r.elegido::before{{content:'';position:absolute;left:0;top:3px;bottom:3px;width:3px;border-radius:2px;background:{B("BrandBrush")};}}
.r .t{{font-weight:600;}}
.r .d{{font-size:11px;color:{B("MutedTextBrush")};}}
.r.memoria .d{{color:{B("TextBrush")};}}
.r.apartado{{background:{B("TabInactiveBrush")};margin-top:4px;}}
.r.apartado .t{{color:{B("BrandDarkBrush")};font-weight:700;}}
.r.apartado .m{{display:inline-block;width:14px;}}
.r.apartado .d{{margin-left:14px;}}
.r.pendiente .t{{color:{B("MutedTextBrush")};}}
.r.pendiente{{border:1px dashed {B("BorderBrush")};}}
.r.subpagina .f{{float:right;color:{B("BrandDarkBrush")};font-weight:600;}}
.r.regreso .t{{color:{B("BrandDarkBrush")};}}
.pagina{{padding:6px 7px 2px 9px;}}
.pagina .t{{font-size:13px;font-weight:700;color:{B("BrandDarkBrush")};}}
.pagina .d{{font-size:11px;color:{B("MutedTextBrush")};}}
.grupo{{font-size:10.5px;font-weight:700;color:{B("MutedTextBrush")};padding:8px 9px 2px 9px;letter-spacing:.3px;}}
.hojas{{display:flex;flex-wrap:wrap;gap:4px;margin-top:3px;}}
.hojas span{{font-size:11px;border:1px solid {B("BorderBrush")};border-radius:3px;padding:0 6px;color:{B("TextBrush")};background:transparent;}}
.hojas span.memoria{{background:{Verde};}}
.der{{flex:1;display:flex;flex-direction:column;min-width:0;}}
.tarjeta{{background:{B("CardBrush")};border:1px solid {B("BorderBrush")};border-radius:8px;padding:5px 9px;margin-bottom:6px;}}
.botones{{display:flex;flex-wrap:wrap;gap:6px;align-items:center;}}
.bp{{background:{B("BrandBrush")};color:#fff;border-radius:6px;padding:7px 14px;font-weight:600;}}
.bs{{background:{B("SurfaceBrush")};color:{B("BrandDarkBrush")};border:1px solid {B("BorderBrush")};border-radius:6px;padding:6px 13px;font-weight:600;}}
.combo{{border:1px solid {B("BorderBrush")};background:{B("SurfaceBrush")};padding:4px 8px;width:230px;}}
.estado{{font-size:11.5px;color:{B("MutedTextBrush")};margin-top:4px;}}
.vista{{flex:1;border:1px solid {B("BorderBrush")};background:{B("SurfaceBrush")};}}
.vista iframe{{width:100%;height:100%;border:0;display:block;}}
.vista .nada{{padding:20px;color:{B("MutedTextBrush")};}}
.nota{{font-size:11px;color:{B("MutedTextBrush")};margin:6px 8px;}}
.pie{{background:{B("TabStripBrush")};border-top:1px solid {B("BorderBrush")};padding:4px 10px;font-size:11.5px;color:{B("MutedTextBrush")};}}
");
        sb.Append("</style></head><body>");
        sb.Append("<div class=\"barra\"><span>Archivo</span><span>Dibujar</span><span>ETABS / SAP2000</span><span>Ayuda</span><span class=\"sep\"></span>")
          .Append("<span>Guardar</span><span class=\"sep\"></span><span>Deshacer</span><span class=\"sep\"></span><span>Revisar datos</span><span class=\"sep\"></span>")
          .Append("<span>Estilo de dibujo</span><span>").Append(oscuro ? "Tema claro" : "Tema oscuro").Append("</span><span class=\"tenue\">Casa Ramos.clk</span></div>");
        sb.Append("<div class=\"tira\">");

        foreach (var t in new[] { "Memorias de cálculo", "Hojas de cálculo", "Viento (CFE 2020)", "Proyecto", "Secciones Concreto", "Losas", "Secciones Acero", "Zapatas Corridas", "Zapatas Aisladas", "Muros de Contencion", "Placa Base" })
        {
            sb.Append("<span class=\"tab").Append(t == "Hojas de cálculo" ? " activa" : string.Empty).Append("\">").Append(H(t)).Append("</span>");
        }

        sb.Append("</div><div class=\"hoja\"><div class=\"izq\"><div class=\"titulo\">Hojas de cálculo</div>")
          .Append("<div class=\"sub\">Elige un cálculo de su apartado. Lo que escribas en la hoja se calcula al momento. Con una memoria abierta, la hoja entra sola en su capítulo.</div><div class=\"panel\">");

        foreach (var r in renglones)
        {
            var clase = r.Tipo switch
            {
                TipoDeRenglon.Apartado => "apartado",
                TipoDeRenglon.Elemento => "elemento",
                TipoDeRenglon.Pendiente => "pendiente",
                TipoDeRenglon.Subpagina => "subpagina",
                TipoDeRenglon.Regreso => "regreso",
                _ => string.Empty,
            };

            if (r.Tipo == TipoDeRenglon.Pagina)
            {
                sb.Append("<div class=\"pagina\" title=\"").Append(H(r.Ayuda)).Append("\"><div class=\"t\">").Append(H(r.Titulo)).Append("</div><div class=\"d\">")
                  .Append(H(r.Detalle)).Append("</div></div>");
                continue;
            }

            if (r.Tipo == TipoDeRenglon.Grupo)
            {
                sb.Append("<div class=\"grupo\">").Append(H(r.Titulo)).Append("</div>");
                continue;
            }

            sb.Append("<div class=\"r ").Append(clase).Append(r.EnMemoria && r.Tipo != TipoDeRenglon.Apartado ? " memoria" : string.Empty)
              .Append(r.Elegido ? " elegido" : string.Empty).Append("\" title=\"").Append(H(r.Ayuda)).Append("\">");

            if (r.Tipo == TipoDeRenglon.Apartado)
            {
                sb.Append("<span class=\"m\">").Append(Flecha(r.Abierto ? '▼' : '►', B("MutedTextBrush"), 7)).Append("</span>");
            }

            if (r.Tipo == TipoDeRenglon.Subpagina)
            {
                sb.Append("<span class=\"f\">").Append(Flecha('►', B("BrandDarkBrush"), 9)).Append("</span>");
            }

            sb.Append("<span class=\"t\">").Append(r.Titulo.StartsWith('◄')
                ? Flecha('◄', B("BrandDarkBrush"), 9) + H(r.Titulo.TrimStart('◄', ' '))
                : H(r.Titulo)).Append("</span>");

            if (r.Detalle.Length > 0)
            {
                sb.Append("<div class=\"d\">").Append(H(r.Detalle)).Append("</div>");
            }

            if (r.VerHojas)
            {
                sb.Append("<div class=\"hojas\">");

                foreach (var h in r.Hojas)
                {
                    sb.Append("<span").Append(h.EnMemoria ? " class=\"memoria\"" : string.Empty).Append(" title=\"").Append(H(h.Ayuda ?? "Pulsa para ver esta hoja.")).Append("\">")
                      .Append(H(h.Nombre)).Append("</span>");
                }

                sb.Append("</div>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div></div><div class=\"der\"><div class=\"tarjeta\"><div class=\"botones\"><span class=\"bp\">Calcular aquí (Excel)</span><span class=\"bs\">Ver como hoja</span>")
          .Append("<span class=\"bs\">Copia nueva</span><span class=\"bs\">Exportar a Excel...</span><span>Hoja</span><span class=\"combo\">")
          .Append(H(combo)).Append(" ▾</span></div><div class=\"estado\">").Append(H(estado)).Append("</div></div><div class=\"vista\">");
        sb.Append(pagina is null
            ? "<div class=\"nada\">Aquí va la hoja elegida, como app (la del libro nuevo se ve igual que las demás).</div>"
            : $"<iframe src=\"{H(pagina)}\"></iframe>");
        sb.Append("</div></div></div>");
        sb.Append("<div class=\"pie\">Maqueta del panel de la pestaña «Hojas de cálculo» con los renglones de CadLink.Memorias y los colores de Tema.cs (tema ")
          .Append(oscuro ? "oscuro" : "claro").Append("). La ventana real es WPF.</div>");
        sb.Append("</body></html>");
        return sb.ToString();
    }
}
