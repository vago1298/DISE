using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Pruebas;

// ============================================================================
//  PRUEBA DE LAS MEMORIAS DE CALCULO
//
//  1. Formatos de numero de Excel.
//  2. Cada libro de la empresa se lee con formato y sus hojas salen como tablas.
//  3. Una memoria completa: capitulos, una hoja de cada libro, una figura; se arma, se escribe
//     el HTML y el Word, y el .docx se revisa por dentro (XML bien formado, relaciones que
//     existen, tipos de contenido, campos, marcadores, estilos de la plantilla).
//  4. Guardar y abrir el proyecto; numeracion; mover secciones; exportar a Excel.
// ============================================================================

internal static class Program
{
    private static readonly List<string> Fallos = new();
    private static int _bien;

    private static byte[] LeerParte(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var e = z.GetEntry(parte)!.Open();
        using var ms = new MemoryStream();
        e.CopyTo(ms);
        return ms.ToArray();
    }

    static void Check(string que, bool ok, string detalle = "")
    {
        if (ok)
        {
            _bien++;
            Console.WriteLine("  OK    " + que);
        }
        else
        {
            Fallos.Add(que + (detalle.Length > 0 ? " — " + detalle : string.Empty));
            Console.WriteLine("  FALLA " + que + (detalle.Length > 0 ? " — " + detalle : string.Empty));
        }
    }

    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);

        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "client", "src", "CadLink.Memorias")))
        {
            d = d.Parent;
        }

        return d?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }

    private const string Titulo28 = "[28] FRes y FSit siempre como PRODISIS con la respuesta en roca (el cálculo, la vista de ESPECTRO (ER), la copia, las copias de antes y la memoria)";

    private const string Titulo27 = "[27] La respuesta en roca de PRODISIS 4 incluida en CadLink (a0r, c, Tr óptimo, v y d máximos, zona y el espectro de un periodo de retorno fijo)";

    private const string Titulo29 = "[29] «Calcular con PRODISIS» en la vista de ESPECTRO (ER): el sitio, sus avisos, V8, Q11, c, v y d en la copia, la nota, el mapa, sin cortante basal ni contraseña, y «capturar a mano»";

    private const string Titulo31 = "[31] Ronda 19 del sismo: FSit y FRes de EPR con su tabla, el tipo de terreno de ER (botones, lista, «2» → «II», con Excel) y el botón «Espectro para ETABS y para la revisión del cortante basal: ER / EPR»";

    private const string Titulo30 = "[30] La vista 3D del modelo con el motor de STRUCTURAL DESIGN (three.js): la escena, la página y su script con node";

    private const string Titulo33 = "[33] Ronda 21: los cálculos de Excel nítidos en el Word (EMF revisado, PNG a 400 ppp con sus ppp, sin comprimir) y las hojas de título a media hoja (tabla flotante centrada)";

    private const string Titulo32 = "[32] Los modos 1, 2 y 3 deformados en 3D en 2.3.3, debajo de la tabla de modos (figuras numeradas, SVG y EMF)";

    private const string Titulo35 = "[35] Ronda 22: los desplazamientos de ETABS o SAP2000 en 3D junto a cada una de las cuatro tablas de DESPLAZAMIENTOS HORIZONTALES (guardados en la parte de CadLink de la copia), su foto en 2.3.6 y 2.3.7, y el modelo de los modos que llena su lienzo";
    private const string Titulo36 = "[36] Ronda 23: la memoria en Word sin las notas de las figuras de CadLink, el sitio en el mapa sísmico, los espectros hasta 3 s, la portada del capítulo en una hoja, sin hojas en blanco entre hojas de cálculo y la fórmula de Mo una sola vez";
    private const string Titulo37 = "[37] Ronda 23: «Se deben incrementar las fuerzas y desplazamientos» en CORTANTE BASAL X/Y: el motor contra lo que guardó Excel, el mínimo del 70 % de 3.3.6.3 con la ordenada elástica, y el recuadro con el inciso, los números y el factor";
    private const string Titulo39 = "[39] Ronda 23: «Líneas / Extruido» en la vista 3D de los modos y de DESPLAZAMIENTOS HORIZONTALES (las secciones leídas o por tipo, sólidos sombreados, lo escogido en la copia) y sus figuras de la memoria";
    private const string Titulo38 = "[38] Ronda 23: los nombres del libro escritos «[0]!ACERO» y «BASEDATOS!CONCRETO» (ESPECTRO NTC 2023 sin el aviso amarillo) y las plantillas que siguen calculando todo";
    private const string Titulo40 = "[40] Ronda 25: las vistas del modelo en 2.1.1 y 2.2.1 («Agregar vistas del modelo»), «Figuras 3D: Líneas / Extruido» de la memoria, la torsión sin la fórmula redibujada y sin hojas en blanco";
    private const string Titulo42 = "[42] Ronda 27: los tableros de losa maciza y de losa nervada leídos de ETABS o SAP2000, diseñados de una vez, en la vista y en la memoria (planta, tableros y resultados), el análisis de cargas de la memoria y una sola losa en dos direcciones en el panel";
    private const string Titulo44 = "[44] Ronda 28: las losas leídas de ETABS o SAP2000 sin las escaleras (ESCALERA en el nombre o en las notas de su propiedad) ni la losacero, los momentos del modelo comparados con los coeficientes (se diseña con el mayor) y en la memoria la planta de cada piso, el más crítico de cada piso fuera del índice, dos por hoja, y las tablas de Word";
    private const string Titulo43 = "[43] Ronda 27: el análisis de cargas hecho desde cero («2. ANALISIS DE CARGAS - NTC 2023.xlsx»): el libro, sus cuentas, sus nombres para otros programas, TUS MATERIALES, la vista con el corte de las capas, el catálogo y 1.3 en la memoria";
    private const string Titulo45 = "[45] Ronda 28: «Hoja 12 de 63» abajo de la vista previa, los paneles de los lados que se ajustan (y se recuerdan) y una sola sección de análisis de cargas";

    private const string Titulo41 = "[41] Ronda 26: 2.1.1 sin fondo, la malla de ETABS en los modos y los desplazamientos, dos figuras por hoja, 2.1.2 con los estados de carga y las combinaciones, la barra azul del índice y DATOS y MASA PARTICIPATIVA solo en Excel";
    private const string Titulo34 = "[34] Cómo se mueve el edificio: los desplazamientos de servicio y de colapso en 3D en 2.3.6 y 2.3.7, debajo de sus tablas (figuras numeradas, SVG y EMF), y el cortante basal del recuadro contra sus tres mínimos";

    private const string Titulo26 = "[26] La gráfica del espectro y el mapa sísmico en 2.3.2 (sin Excel, SVG y EMF), y «Usar estos datos en la memoria»";

    private static int Main(string[] args)
    {
        var raiz = Raiz();
        var plantillas = Path.Combine(raiz, "client", "src", "CadLink.App", "Plantillas");
        var plantillaWord = Path.Combine(raiz, "client", "src", "CadLink.Memorias", "Formato", "formato-memoria.docx");

        if (args.Length >= 2 && args[0] == "plantilla")
        {
            GeneradorWord.LimpiarPlantilla(args[1], plantillaWord);
            Console.WriteLine($"Plantilla escrita en {plantillaWord} ({new FileInfo(plantillaWord).Length / 1024} KB)");
            return 0;
        }

        // «dotnet run -- paginas»: como sale cada hoja de la empresa en la memoria (pedazos,
        // escala al ancho de la hoja y alto de cada pagina), para revisar a ojo.
        if (args.Length >= 1 && args[0] == "paginas")
        {
            Paginas(Path.Combine(plantillas, "Hojas"));
            return 0;
        }

        // «dotnet run -- tiempo LIBRO HOJA_DATO HOJA_VISTA»: cuanto tarda CadLink en un libro grande
        // (leer, un dato, la hoja a la vista, guardar).
        if (args.Length >= 4 && args[0] == "tiempo")
        {
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var copiaT = Path.Combine(Path.GetTempPath(), "tiempo-" + Path.GetFileName(args[1]));
            File.Copy(args[1], copiaT, overwrite: true);
            var lt = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copiaT);
            Console.WriteLine($"leer {reloj.Elapsed.TotalSeconds:0.00} s · {lt.Formulas} fórmulas");
            var ft = LibroConFormato.Abrir(copiaT);
            var dato = ft.Hoja(args[2])!.Celdas.First(kv => !kv.Value.EsFormula && kv.Value.Valor is double d && d != 0);
            reloj.Restart();
            var vista0 = lt.Valores(args[3], new RangoCeldas(1, 1, 600, 80));
            Console.WriteLine($"hoja a la vista (primera vez) {reloj.Elapsed.TotalSeconds:0.00} s · {vista0.Count} celdas");
            reloj.Restart();
            lt.Escribir(args[2], dato.Key.Fila, dato.Key.Columna, ((double)dato.Value.Valor! * 1.2).ToString("R", System.Globalization.CultureInfo.InvariantCulture), out _);
            var vista = lt.Valores(args[3], new RangoCeldas(1, 1, 600, 80));
            Console.WriteLine($"dato {args[2]}!{LibroConFormato.NombreColumna(dato.Key.Columna)}{dato.Key.Fila} y hoja a la vista recalculada {reloj.Elapsed.TotalSeconds:0.00} s · {vista.Count} celdas");
            reloj.Restart();
            lt.Guardar(copiaT);
            Console.WriteLine($"guardar {reloj.Elapsed.TotalSeconds:0.00} s · {new FileInfo(copiaT).Length / 1024} KB");
            return 0;
        }

        // «dotnet run -- tiempos [LIBRO [HOJA]] [--n 10] [--sin-guardar] [--salida archivo.md]»: lo que tarda
        // cada paso al escribir un dato en la hoja como app, como lo hace la ventana (Tiempos.cs).
        if (args.Length >= 1 && args[0] == "tiempos")
        {
            return PruebaTiempos.Medir(Path.Combine(plantillas, "Hojas"), args);
        }

        // «dotnet run -- incremental [N] [LIBRO]»: solo la seccion [17], con N datos al azar por libro (12 si no se dice).
        if (args.Length >= 1 && args[0] == "incremental")
        {
            Console.WriteLine("[17] Al escribir un dato solo se recalcula lo que depende de él, y da lo mismo");
            PruebaIncremental.Todo(Path.Combine(plantillas, "Hojas"), Check, args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 12,
                args.Length > 2 ? args[2] : null);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- volcar LIBRO CARPETA»: escribe el codigo de cada modulo (para compararlo).
        if (args.Length >= 3 && args[0] == "volcar")
        {
            Directory.CreateDirectory(args[2]);

            foreach (var m in CadLink.Memorias.Macros.ProyectoVba.Leer(args[1]).Modulos)
            {
                File.WriteAllText(Path.Combine(args[2], m.Nombre + ".bas"), m.Codigo, new UTF8Encoding(false));
            }

            return 0;
        }

        // «dotnet run -- correr LIBRO MACRO [HOJA] [respuestas...]»: corre una macro en una copia
        // del libro (sin Excel) y dice que paso; guarda la copia y la vuelve a leer.
        if (args.Length >= 3 && args[0] == "correr")
        {
            return PruebaMacros.CorrerUna(args[1], args[2], args.Length > 3 ? args[3] : null, args.Skip(4).ToArray());
        }

        // «dotnet run -- todos»: corre en copias cada boton que CadLink puede correr, sin ETABS, y
        // dice donde termina cada uno (para encontrar lo que le falta al interprete).
        if (args.Length >= 1 && args[0] == "todos")
        {
            return PruebaMacros.CorrerTodos(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : null);
        }

        // «dotnet run -- macros»: solo la prueba de las macros (seccion 7).
        if (args.Length >= 1 && args[0] == "macros")
        {
            Console.WriteLine("[7] Las macros corren en CadLink (sin Excel)");
            PruebaMacros.Todo(Path.Combine(plantillas, "Hojas"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- figura»: solo la prueba del diagrama 3D en la vista de la hoja (seccion 9).
        if (args.Length >= 1 && args[0] == "figura")
        {
            Console.WriteLine("[9] El diagrama de interacción 3D en la vista de la hoja (CadLink_3D)");
            PruebaFigura3D.Todo(Path.Combine(raiz, "tools", "prueba-memorias", "datos"), Path.Combine(plantillas, "Hojas"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- diagrama»: solo la prueba del diagrama 3D en la memoria (seccion 11).
        if (args.Length >= 1 && args[0] == "diagrama")
        {
            Console.WriteLine("[11] El diagrama de interacción 3D en la memoria (vista previa y Word)");
            PruebaFiguraEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-diagrama"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- modos»: solo la prueba de los modos de vibrar animados (seccion 12); «modos-demo
        // [CARPETA]» escribe sus paginas de ejemplo para verlas en el navegador.
        if (args.Length >= 1 && args[0] == "modos")
        {
            Console.WriteLine("[12] Los modos de vibrar animados en la vista de la hoja");
            PruebaModos.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- interactiva»: solo la prueba de lo interactivo de la hoja (seccion 15).
        if (args.Length >= 1 && args[0] == "interactiva")
        {
            Console.WriteLine("[15] La hoja como app, más interactiva («¿De dónde sale?», lo que mueve cada dato, la D/C)");
            PruebaInteractiva.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- forzables»: cuantas formulas deja forzar la regla, libro por libro (FormulasForzadas.cs).
        if (args.Length >= 1 && args[0] == "forzables")
        {
            return PruebaForzar.Inventario(Path.Combine(plantillas, "Hojas"));
        }

        // «dotnet run -- forzar»: solo la seccion [23] (escribir a mano sobre las formulas que el libro presenta como dato).
        if (args.Length >= 1 && args[0] == "forzar")
        {
            Console.WriteLine("[23] Escribir a mano sobre las fórmulas que el libro presenta como dato (y volver a automático)");
            PruebaForzar.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-forzar"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- usuario»: solo la seccion [16] (la losa nervada, la viga HSS y el #2 en las trabes).
        if (args.Length >= 1 && args[0] == "usuario")
        {
            Console.WriteLine("[16] La losa nervada y la viga HSS que subió el usuario, y el #2 en las trabes");
            PruebaLibrosDelUsuario.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-usuario"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- materiales»: solo la base de materiales del libro de cargas (seccion 18).
        if (args.Length >= 1 && args[0] == "materiales")
        {
            Console.WriteLine("[18] La base de materiales del libro de cargas (NTC-CyA 2023, tablas 1.A y 1.B, y los tuyos)");
            PruebaBaseDeMateriales.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "datos", "materiales-ntc-cya.csv"),
                Path.Combine(Path.GetTempPath(), "prueba-memorias-materiales"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- juntas»: solo la seccion [19] (una seccion por libro en la memoria, lo que no aplica y los dibujos).
        if (args.Length >= 1 && args[0] == "juntas")
        {
            Console.WriteLine("[19] La memoria: una sola sección por libro, lo que no aplica no sale, y los dibujos");
            PruebaMemoriaJunta.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-juntas"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "modos-demo")
        {
            return PruebaModos.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos-demo"));
        }

        // «dotnet run -- apartados»: solo la seccion [13]; «apartados-demo [CARPETA]»: la maqueta del panel.
        if (args.Length >= 1 && args[0] == "apartados")
        {
            Console.WriteLine("[13] Los apartados de las hojas de cálculo");
            var salidaApartados = Path.Combine(Path.GetTempPath(), "prueba-memorias-apartados");
            Directory.CreateDirectory(salidaApartados);
            PruebaApartados.Todo(Path.Combine(plantillas, "Hojas"), salidaApartados, Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "apartados-demo")
        {
            return PruebaApartados.Demo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "client", "src", "CadLink.App", "Tema.cs"),
                args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "apartados-demo"));
        }


        if (args.Length >= 1 && args[0] == "fres-demo")
        {
            return PruebaFactoresDeSitio.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "fres-demo"));
        }

        // «dotnet run -- fres»: solo la seccion [28] (FRes y FSit como PRODISIS: el calculo, la vista, el control, la copia y la memoria).
        if (args.Length >= 1 && args[0] == "fres")
        {
            Console.WriteLine(Titulo28);
            PruebaFactoresDeSitio.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-fres"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js", "prodisis.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- prodisis»: solo la seccion [27] (la respuesta en roca de PRODISIS 4, Sismo/Prodisis.cs).
        if (args.Length >= 1 && args[0] == "prodisis")
        {
            Console.WriteLine(Titulo27);
            PruebaProdisis.Todo(Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- sitio»: solo la seccion [29] («Calcular con PRODISIS» en la vista de ESPECTRO (ER));
        // «prodisis15-demo [CARPETA]» escribe las paginas de ER (sin calcular, calculada en los dos temas, a mano) para verlas.
        if (args.Length >= 1 && args[0] == "sitio")
        {
            Console.WriteLine(Titulo29);
            PruebaProdisisEnLaHoja.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-sitio"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js", "sitio.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- sismo19»: solo la seccion [31] (ronda 19 del sismo: EPR, el terreno y el espectro para ETABS y el cortante basal).
        if (args.Length >= 1 && args[0] == "sismo19")
        {
            Console.WriteLine(Titulo31);
            PruebaSismoRonda19.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-sismo19"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js", "sismo19.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- vista3d [CARPETA]»: solo la seccion [30] (la vista 3D del modelo); deja las paginas
        // vista3d-claro.html y vista3d-oscuro.html en CARPETA para abrirlas en un navegador.
        if (args.Length >= 1 && args[0] == "vista3d")
        {
            Console.WriteLine(Titulo30);
            PruebaVista3D.Todo(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias-vista3d"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js", "vista3d.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- imagenes21»: solo la seccion [33] (imagenes de Excel nitidas en el Word y hojas de titulo a media hoja).
        if (args.Length >= 1 && args[0] == "imagenes21")
        {
            Console.WriteLine(Titulo33);
            PruebaImagenesNitidas.Todo(Path.Combine(Path.GetTempPath(), "prueba-memorias-imagenes21"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- modos3d»: solo la seccion [32] (los modos 1, 2 y 3 deformados en 2.3.3); «modos3d-demo [CARPETA]» escribe
        // los SVG y los EMF de cada modo, la vista previa y el Word, de la plantilla y de un edificio de prueba.
        if (args.Length >= 1 && args[0] == "modos3d")
        {
            Console.WriteLine(Titulo32);
            PruebaModosEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-modos3d"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- desplazamientos»: solo la seccion [33] (los desplazamientos de servicio y de colapso en 3D en 2.3.6 y 2.3.7);
        // «desplazamientos-demo [CARPETA]» escribe sus SVG y EMF, la vista previa y el Word.
        if (args.Length >= 1 && args[0] == "desplazamientos")
        {
            Console.WriteLine(Titulo34);
            PruebaDesplazamientosEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-desplazamientos"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- despl22»: solo la seccion [35] (los desplazamientos de ETABS en 3D junto a cada tabla, su foto en la memoria y el
        // encuadre de los modos); «despl22-demo [CARPETA]» escribe las paginas y los SVG para verlos.
        if (args.Length >= 1 && args[0] == "despl22")
        {
            Console.WriteLine(Titulo35);
            PruebaDesplazamientosEnLaVista.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-despl22"),
                Path.Combine(raiz, "tools", "prueba-memorias", "js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- losas27»: solo la seccion [42]; «losas27-demo [CARPETA]» escribe la vista, la memoria y las figuras para mirarlas.
        if (args.Length >= 1 && args[0] == "losas27")
        {
            Console.WriteLine(Titulo42);
            PruebaLosas27.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-losas27"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- losas28»: solo la seccion [44]; «losas28-demo [CARPETA]» escribe la memoria y las figuras para mirarlas.
        if (args.Length >= 1 && args[0] == "losas28")
        {
            Console.WriteLine(Titulo44);
            PruebaLosas28.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-losas28"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "losas28-demo")
        {
            return PruebaLosas28.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "losas28-demo"));
        }

        if (args.Length >= 1 && args[0] == "losas27-demo")
        {
            return PruebaLosas27.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "losas27-demo"));
        }

        // «dotnet run -- ronda26»: solo la seccion [41]; «r26-demo [CARPETA]» escribe las vistas, las figuras y la memoria para mirarlas.
        if (args.Length >= 1 && args[0] == "ronda26")
        {
            Console.WriteLine(Titulo41);
            PruebaRonda26.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-ronda26"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "ui28-mapa")
        {
            return PruebaUi28.DemoDelMapa(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "ui28-mapa"));
        }

        // «dotnet run -- ui28»: solo la seccion [45] (ronda 28: la hoja en que se esta, los paneles que se ajustan, una sola seccion de cargas).
        if (args.Length >= 1 && args[0] == "ui28")
        {
            Console.WriteLine(Titulo45);
            PruebaUi28.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-ui28"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- cargas27»: solo la seccion [43] (ronda 27: el analisis de cargas nuevo).
        if (args.Length >= 1 && args[0] == "cargas27")
        {
            Console.WriteLine(Titulo43);
            PruebaCargas27.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-cargas27"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "cargas27-demo")
        {
            return PruebaCargas27.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "cargas27-demo"));
        }

        if (args.Length >= 1 && args[0] == "r26-demo")
        {
            return PruebaRonda26.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "r26-demo"));
        }

        // «dotnet run -- vistas25»: solo la seccion [40] (ronda 25: las vistas del modelo, «Figuras 3D», la torsion sin formula ni hojas en blanco).
        if (args.Length >= 1 && args[0] == "vistas25")
        {
            Console.WriteLine(Titulo40);
            PruebaVistas25.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-vistas25"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "vistas25-demo")
        {
            return PruebaVistas25.Demo(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "vistas25-demo"));
        }

        // «dotnet run -- vista23»: solo la seccion [39] («Líneas / Extruido»); «vista23-demo [CARPETA]» escribe las paginas y los SVG.
        if (args.Length >= 1 && args[0] == "vista23")
        {
            Console.WriteLine(Titulo39);
            PruebaVistaExtruida.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-vista23"), Path.Combine(raiz, "tools", "prueba-memorias", "js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "vista23-demo")
        {
            return PruebaVistaExtruida.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "vista23-demo"));
        }

        // «dotnet run -- nombres23»: solo la seccion [38] (los nombres «[0]!Nombre» y «Hoja!Nombre»).
        if (args.Length >= 1 && args[0] == "nombres23")
        {
            Console.WriteLine(Titulo38);
            PruebaNombresDelLibro.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-nombres23"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- cortante23»: solo la seccion [36] (el cortante basal de la ronda 23).
        if (args.Length >= 1 && args[0] == "cortante23")
        {
            Console.WriteLine(Titulo37);
            PruebaCortanteBasalRonda23.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-cortante23"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "despl22-demo")
        {
            return PruebaDesplazamientosEnLaVista.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "despl22-demo"));
        }

        if (args.Length >= 1 && args[0] == "desplazamientos-demo")
        {
            return PruebaDesplazamientosEnLaMemoria.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "desplazamientos-demo"));
        }

        if (args.Length >= 1 && args[0] == "modos3d-demo")
        {
            return PruebaModosEnLaMemoria.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "modos3d-demo"));
        }

        if (args.Length >= 1 && args[0] == "prodisis15-demo")
        {
            return PruebaProdisisEnLaHoja.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "prodisis15-demo"));
        }

        // «dotnet run -- espectro»: solo la seccion [26] (la grafica del espectro y el mapa sismico en 2.3.2, y «usar estos datos»).
        // «espectro-demo [CARPETA]» escribe la vista previa y el Word de 2.3.2 con ER y con EPR para verlos.
        if (args.Length >= 1 && args[0] == "espectro")
        {
            Console.WriteLine(Titulo26);
            PruebaEspectroEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-espectro"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "espectro-demo")
        {
            return PruebaEspectroEnLaMemoria.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "espectro-demo"));
        }

        // «dotnet run -- sismo»: solo la seccion [24] (el analisis sismico en la vista de la hoja de espectro);
        // «sismo-demo [CARPETA]» escribe las paginas de ER y EPR en los dos temas para verlas en el navegador.
        if (args.Length >= 1 && args[0] == "sismo")
        {
            Console.WriteLine("[24] El análisis sísmico en la vista de la hoja de espectro (el mapa de las zonas, la ficha, la curva y el cortante basal)");
            PruebaSismo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "sismo.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "sismo-demo")
        {
            return PruebaSismo.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "sismo-demo"));
        }

        // «dotnet run -- refuerzo»: solo la prueba del refuerzo del muro en la vista de la hoja (seccion 14);
        // «refuerzo-demo [CARPETA]» escribe sus paginas de ejemplo para verlas en el navegador.
        if (args.Length >= 1 && args[0] == "refuerzo")
        {
            Console.WriteLine("[14] El refuerzo del muro en la vista de la hoja (varillas en las juntas, malla electrosoldada y muro de concreto armado)");
            PruebaRefuerzo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "refuerzo.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "refuerzo-demo")
        {
            return PruebaRefuerzo.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "refuerzo-demo"));
        }

        // «dotnet run -- trabe»: solo la prueba del armado de la trabe (seccion 20); «trabe-demo [CARPETA]» escribe sus paginas de ejemplo.
        if (args.Length >= 1 && args[0] == "trabe")
        {
            Console.WriteLine("[20] El armado de la trabe (hoja TRABE): alzado y cortes en la vista de la hoja y en la memoria");
            PruebaTrabe.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-trabe"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "trabe-demo")
        {
            return PruebaTrabe.Demo(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "prueba-memorias", "trabe-demo"));
        }

        // «dotnet run -- dibujos [libro [hoja]]»: los dibujos de cada hoja como los dibuja CadLink (sin
        // Excel): cuantas formas hay y cuantas salen, cuanto tarda la primera vez y cuanto pesa el SVG;
        // escribe cada figura como .svg en la salida (prueba-memorias/dibujos) para verla.
        if (args.Length >= 1 && args[0] == "dibujos")
        {
            return PruebaDibujos.Medir(args.Length > 1 ? args[1] : Path.Combine(plantillas, "Hojas"), args.Length > 2 ? args[2] : null);
        }

        // «dotnet run -- dibujos-seccion»: solo la seccion [10].
        if (args.Length >= 1 && args[0] == "dibujos-seccion")
        {
            Console.WriteLine("[10] Los dibujos de las hojas, dibujados por CadLink (sin Excel)");
            PruebaDibujos.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- emf DOCX CARPETA»: cada EMF de un Word como SVG (LectorEmf), para verlo en el navegador.
        if (args.Length >= 3 && args[0] == "emf")
        {
            Directory.CreateDirectory(args[2]);
            using var z = System.IO.Compression.ZipFile.OpenRead(args[1]);

            foreach (var e in z.Entries.Where(x => x.FullName.EndsWith(".emf", StringComparison.OrdinalIgnoreCase)))
            {
                using var ms = new MemoryStream();
                using (var st = e.Open())
                {
                    st.CopyTo(ms);
                }

                File.WriteAllText(Path.Combine(args[2], Path.GetFileNameWithoutExtension(e.Name) + ".svg"), LectorEmf.Leer(ms.ToArray()).Svg());
                Console.WriteLine(e.FullName);
            }

            return 0;
        }

        // «dotnet run -- modelo»: solo la seccion [22] (MemoriaDelModelo.cs).
        if (args.Length >= 1 && args[0] == "modelo")
        {
            Console.WriteLine("[22] La memoria solo con lo del modelo (sin libros de ejemplo), las losas juntas, los croquis sin número y las capturas como imagen");
            PruebaMemoriaDelModelo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(Path.GetTempPath(), "prueba-memorias-modelo"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- app [libro [hoja [oscuro]]]»: como sale cada hoja como app (para revisar a ojo;
        // con «oscuro», con el tema oscuro).
        // «dotnet run -- encabezados»: solo la seccion [21] (EncabezadosDeTabla.cs).
        if (args.Length >= 1 && args[0] == "encabezados")
        {
            Console.WriteLine("[21] Los encabezados de varios renglones de las tablas");
            PruebaEncabezados.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }

        // «dotnet run -- vista [archivo]»: como queda cada hoja de cada libro en la vista como app, en texto
        // (para comparar con diff antes y despues de un cambio a AppDeHoja: EncabezadosDeTabla.cs).
        if (args.Length >= 1 && args[0] == "vista")
        {
            PruebaEncabezados.Volcar(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "vista-de-las-hojas.txt"));
            return 0;
        }

        // «dotnet run -- sismo10»: solo la seccion [25] (la vista del libro de sismo: el espectro en apartados, las imagenes, IRREGULARIDADES).
        if (args.Length >= 1 && args[0] == "sismo10")
        {
            Console.WriteLine("[25] La vista del libro de sismo: los datos del espectro en sus apartados, sin las imágenes de la norma, e IRREGULARIDADES con cada condición a lo alto de sus pisos");
            PruebaSismo10.Todo(Path.Combine(plantillas, "Hojas"), Check);
            Console.WriteLine(Fallos.Count == 0 ? $" TODAS LAS COMPROBACIONES PASARON ({_bien})" : $" FALLARON {Fallos.Count}:\n" + string.Join("\n", Fallos.Select(f => "  - " + f)));
            return Fallos.Count == 0 ? 0 : 1;
        }


        // «dotnet run -- vista-completa [archivo]»: como «vista», con los textos entre los valores, las tablas con
        // texto a la izquierda y los dibujos de cada figura (SismoEnLaHoja10.Volcar.cs, seccion [25]).
        if (args.Length >= 1 && args[0] == "vista-completa")
        {
            PruebaSismo10.Volcar(Path.Combine(plantillas, "Hojas"), args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "vista-completa.txt"));
            return 0;
        }

        if (args.Length >= 1 && args[0] == "app")
        {
            var temaOscuro = args.Length > 3 && args[3] == "oscuro";
            var libros = args.Length > 1 ? new List<string> { args[1] } : Directory.GetFiles(Path.Combine(plantillas, "Hojas")).OrderBy(x => x).ToList();
            var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "apps");
            Directory.CreateDirectory(dir);

            foreach (var ruta in libros)
            {
                var calc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(ruta);
                var fmt = LibroConFormato.Abrir(ruta);
                var visibles = fmt.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();
                var botonesLibro = BotonesMacro.Leer(ruta);
                Console.WriteLine($"== {Path.GetFileName(ruta)}");

                foreach (var nombreHoja in args.Length > 2 ? new List<string> { args[2] } : visibles)
                {
                    botonesLibro.TryGetValue(nombreHoja, out var botonesHoja);
                    var app = CadLink.Memorias.Calculo.AppDeHoja.Armar(calc, fmt, nombreHoja, Path.GetFileName(ruta), botonesHoja);
                    var renglones = app.Bloques.SelectMany(b => b.Partes).OfType<CadLink.Memorias.Calculo.RenglonApp>().ToList();
                    var tablas = app.Bloques.SelectMany(b => b.Partes).OfType<CadLink.Memorias.Calculo.TablaApp>().ToList();
                    Console.WriteLine($"   [{nombreHoja}] apartados {app.Bloques.Count} · renglones {renglones.Count} · tablas {tablas.Count} ({tablas.Sum(t => t.Filas.Count)} filas) · datos {app.Datos} · resultados {app.Resultados}");
                    File.WriteAllText(Path.Combine(dir, string.Concat((Path.GetFileNameWithoutExtension(ruta) + " - " + nombreHoja).Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)) + ".html"),
                        CadLink.Memorias.Salida.GeneradorApp.Html(app, Path.GetFileNameWithoutExtension(ruta), visibles, temaOscuro), Encoding.UTF8);

                    if (args.Length > 2)
                    {
                        foreach (var b in app.Bloques)
                        {
                            Console.WriteLine("     # " + b.Titulo + (b.Panel > 0 ? "  (panel derecho)" : "") + (b.Botones.Count > 0 ? "  [botones: " + string.Join(", ", b.Botones.Select(x => x.Texto)) + "]" : ""));

                            // Del diagrama 3D, cada demanda con su D/C (la de la hoja, si la da) y la del motor.
                            foreach (var f in b.Partes.OfType<CadLink.Memorias.Calculo.FiguraInteraccionApp>().Where(x => x.Diagrama is not null))
                            {
                                foreach (var x in f.Diagrama!.Demandas)
                                {
                                    Console.WriteLine($"       · {x.Etiqueta} · motor {f.Diagrama.Superficie.RelacionRadial(x.Demanda.Pu, x.Demanda.Mux, x.Demanda.Muy, f.Diagrama.Tipo):0.000}");
                                }
                            }

                            foreach (var p in b.Partes.Take(40))
                            {
                                Console.WriteLine("       " + (p switch
                                {
                                    CadLink.Memorias.Calculo.RenglonApp r => $"{r.Fila}: «{r.Etiqueta}» = " + string.Join(" | ", r.Valores.Select(c => (c.EsDato ? "[" + c.Crudo + (c.Opciones is null ? "" : $" ▾{c.Opciones.Count}") + "]" : c.Texto) + (c.Estado.Length > 0 ? "(" + c.Estado + ")" : ""))) + (r.Unidad is null ? "" : " " + r.Unidad) + (r.Nota is null ? "" : "  ~ " + r.Nota) + (r.Entre is null ? "" : "  {entre: " + string.Join(" / ", r.Entre.Values) + "}"),
                                    CadLink.Memorias.Calculo.TablaApp t => $"TABLA {t.Filas.Count} filas × {t.Columnas.Count} col · enc: {string.Join(" | ", t.Encabezados).Replace("\n", " / ")}"
                                        + string.Concat(t.Filas.Take(6).Select(fl => "\n         · " + string.Join(" | ", fl.Select(x => x switch
                                        {
                                            CadLink.Memorias.Calculo.CampoApp { EsDato: true } c => "[" + c.Crudo + (c.Opciones is null ? "" : "▾") + "]",
                                            CadLink.Memorias.Calculo.CampoApp c => c.Texto,
                                            string s => "'" + s + "'",
                                            _ => "",
                                        })))),
                                    string s => "nota: " + s,
                                    CadLink.Memorias.Calculo.GraficaApp g => $"GRAFICA «{g.Definicion.Titulo}» ({g.Definicion.Tipo}) · " + string.Join(" | ", g.Series.Select(x => $"{x.Nombre} #{x.Color} {x.X.Count} pts")),
                                    CadLink.Memorias.Calculo.FiguraInteraccionApp f => $"DIAGRAMA 3D «{f.Titulo}» (ancla fila {f.Fila}) · "
                                        + (f.Diagrama is { } d ? $"{d.Demandas.Count} demandas · vista {f.Azimut}°/{f.Elevacion}° · D/C de la hoja {f.RelacionesDeLaHoja}" : "AVISO: " + f.Aviso),
                                    CadLink.Memorias.Calculo.ModosApp m => $"MODOS DE VIBRAR (ancla fila {m.Fila}) · " + (m.Datos is null ? "AVISO: " + m.Aviso
                                        : $"{m.Nudos} nudos · {m.Barras} barras · {m.Muros} muros · {m.Losas} losas · {m.ModosAnimados} de {m.Modos.Count} modos · modo {m.Modo} · λ {m.Factor} · {m.Velocidad} cuadros/s · {m.Datos.Length / 1024} KB"),
                                    CadLink.Memorias.Calculo.RefuerzoMuroApp rf => $"REFUERZO DEL MURO (ancla fila {rf.Fila}) · {rf.Subtitulo} · láminas: "
                                        + string.Join(", ", CadLink.Memorias.Salida.DibujoDeRefuerzo.Laminas(rf).Select(x => x.Clave + " " + x.Dibujos.Count))
                                        + (rf.Notas.Count > 0 ? " · notas: " + string.Join(" | ", rf.Notas) : string.Empty) + (rf.Aviso is null ? string.Empty : " · AVISO: " + rf.Aviso),
                                    _ => "?",
                                }).TrimEnd());
                            }
                        }
                    }
                }
            }

            return 0;
        }

        // «dotnet run -- calculo [libros]»: CadLink recalcula cada libro y se compara con lo que
        // guardo Excel (sin libros: los de la empresa).
        if (args.Length >= 1 && args[0] == "calculo")
        {
            var libros = args.Length > 1 ? args.Skip(1).ToList() : Directory.GetFiles(Path.Combine(plantillas, "Hojas")).OrderBy(x => x).ToList();

            foreach (var ruta in libros)
            {
                var reloj = System.Diagnostics.Stopwatch.StartNew();
                var lc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(ruta);
                var tLeer = reloj.Elapsed.TotalSeconds;
                var cmp = lc.CompararConExcel(40);
                Console.WriteLine($"== {Path.GetFileName(ruta)}: {cmp.Formulas} fórmulas · iguales {cmp.Iguales} ({cmp.Porcentaje:0.000} %) · sin resultado de Excel {cmp.SinResultadoDeExcel} · " +
                                  $"leer {tLeer:0.0} s · calcular {reloj.Elapsed.TotalSeconds - tLeer:0.0} s" +
                                  (lc.NoSoportadas.Count > 0 ? " · NO SOPORTADAS: " + string.Join(", ", lc.NoSoportadas) : string.Empty));

                foreach (var inv in lc.Invalidas.Take(5))
                {
                    Console.WriteLine("   no se entiende: " + inv);
                }

                foreach (var d in cmp.Diferentes)
                {
                    string V(object? v) => v switch
                    {
                        null => "(vacío)",
                        string s => "\"" + s + "\"",
                        double x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                        _ => v.ToString() ?? string.Empty,
                    };
                    Console.WriteLine($"   {d.Hoja}!{d.Celda}: Excel {V(d.Excel)} · CadLink {V(d.CadLink)} · ={(d.Formula.Length > 140 ? d.Formula[..140] + "…" : d.Formula)}");
                }
            }

            return 0;
        }

        var salida = Path.Combine(Path.GetTempPath(), "prueba-memorias");

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);

        Console.WriteLine("[1] Formatos de numero");
        Formatos();

        Console.WriteLine();
        Console.WriteLine("[2] Libros de la empresa");
        Libros(Path.Combine(plantillas, "Hojas"));

        Console.WriteLine();
        Console.WriteLine("[3] Memoria completa");
        Memoria(Path.Combine(plantillas, "Hojas"), salida);
        MemoriaConLibrosNuevos(Path.Combine(plantillas, "Hojas"), salida);

        Console.WriteLine();
        Console.WriteLine("[4] Proyecto");
        Proyecto(salida);

        Console.WriteLine();
        Console.WriteLine("[5] Cálculo en CadLink (sin Excel)");
        CalculoEnCadLink(Path.Combine(plantillas, "Hojas"), salida);

        Console.WriteLine();
        Console.WriteLine("[6] Las hojas como app (como MDOC Viento)");
        HojasComoApp(Path.Combine(plantillas, "Hojas"));

        Console.WriteLine();
        Console.WriteLine("[7] Las macros corren en CadLink (sin Excel)");
        PruebaMacros.Todo(Path.Combine(plantillas, "Hojas"), Check);

        Console.WriteLine();
        Console.WriteLine("[8] Los libros con las NTC 2023");
        PruebaNtc2023.Todo(Path.Combine(plantillas, "Hojas"), Check);

        Console.WriteLine();
        Console.WriteLine("[9] El diagrama de interacción 3D en la vista de la hoja (CadLink_3D)");
        PruebaFigura3D.Todo(Path.Combine(raiz, "tools", "prueba-memorias", "datos"), Path.Combine(plantillas, "Hojas"), Check);

        Console.WriteLine();
        Console.WriteLine("[10] Los dibujos de las hojas, dibujados por CadLink (sin Excel)");
        PruebaDibujos.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[11] El diagrama de interacción 3D en la memoria (vista previa y Word)");
        PruebaFiguraEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), salida, Check);

        Console.WriteLine();
        Console.WriteLine("[12] Los modos de vibrar animados en la vista de la hoja");
        PruebaModos.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[13] Los apartados de las hojas de cálculo");
        PruebaApartados.Todo(Path.Combine(plantillas, "Hojas"), salida, Check);

        Console.WriteLine();
        Console.WriteLine("[14] El refuerzo del muro en la vista de la hoja (varillas en las juntas, malla electrosoldada y muro de concreto armado)");
        PruebaRefuerzo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "refuerzo.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[15] La hoja como app, más interactiva («¿De dónde sale?», lo que mueve cada dato, la D/C)");
        PruebaInteractiva.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[16] La losa nervada y la viga HSS que subió el usuario, y el #2 en las trabes");
        PruebaLibrosDelUsuario.Todo(Path.Combine(plantillas, "Hojas"), salida, Check);

        Console.WriteLine();
        Console.WriteLine("[17] Al escribir un dato solo se recalcula lo que depende de él, y da lo mismo");
        PruebaIncremental.Todo(Path.Combine(plantillas, "Hojas"), Check);

        Console.WriteLine();
        Console.WriteLine("[18] La base de materiales del libro de cargas (NTC-CyA 2023, tablas 1.A y 1.B, y los tuyos)");
        PruebaBaseDeMateriales.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "datos", "materiales-ntc-cya.csv"),
            Path.Combine(salida, "materiales"), Check);

        Console.WriteLine();
        Console.WriteLine("[19] La memoria: una sola sección por libro, lo que no aplica no sale, y los dibujos");
        PruebaMemoriaJunta.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "juntas"), Check);

        Console.WriteLine();
        Console.WriteLine("[20] El armado de la trabe (hoja TRABE): alzado y cortes en la vista de la hoja y en la memoria");
        PruebaTrabe.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "trabe"), Check);

        Console.WriteLine();
        Console.WriteLine("[21] Los encabezados de varios renglones de las tablas (MC-PB de Rev. Muros: grupos, nombres, símbolos y las listas de la varilla arriba de su columna)");
        PruebaEncabezados.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[22] La memoria solo con lo del modelo (sin libros de ejemplo), las losas juntas, los croquis sin número y las capturas como imagen");
        PruebaMemoriaDelModelo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "modelo"), Check);

        Console.WriteLine();
        Console.WriteLine("[23] Escribir a mano sobre las fórmulas que el libro presenta como dato (y volver a automático)");
        PruebaForzar.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "forzar"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "pagina.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[24] El análisis sísmico en la vista de la hoja de espectro (el mapa de las zonas, la ficha, la curva y el cortante basal)");
        PruebaSismo.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "sismo.js"), Check);

        Console.WriteLine();
        Console.WriteLine("[25] La vista del libro de sismo: los datos del espectro en sus apartados, sin las imágenes de la norma, e IRREGULARIDADES con cada condición a lo alto de sus pisos");
        PruebaSismo10.Todo(Path.Combine(plantillas, "Hojas"), Check);


        Console.WriteLine();
        Console.WriteLine(Titulo26);
        PruebaEspectroEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "espectro"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo27);
        PruebaProdisis.Todo(Check);

        Console.WriteLine();
        Console.WriteLine(Titulo28);
        PruebaFactoresDeSitio.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "fres"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "prodisis.js"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo29);
        PruebaProdisisEnLaHoja.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "sitio"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "sitio.js"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo30);
        PruebaVista3D.Todo(Path.Combine(salida, "vista3d"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "vista3d.js"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo31);
        PruebaSismoRonda19.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "sismo19"), Path.Combine(raiz, "tools", "prueba-memorias", "js", "sismo19.js"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo32);
        PruebaModosEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "modos3d"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo33);
        PruebaImagenesNitidas.Todo(Path.Combine(salida, "imagenes21"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo34);
        PruebaDesplazamientosEnLaMemoria.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "desplazamientos"), Check);
        Console.WriteLine(Titulo35);
        PruebaDesplazamientosEnLaVista.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "despl22"), Path.Combine(raiz, "tools", "prueba-memorias", "js"), Check);
        Console.WriteLine(Titulo37);
        PruebaCortanteBasalRonda23.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "cortante23"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo36);
        PruebaWord23.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "word23"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo38);
        PruebaNombresDelLibro.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "nombres23"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo39);
        PruebaVistaExtruida.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "vista23"), Path.Combine(raiz, "tools", "prueba-memorias", "js"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo40);
        PruebaVistas25.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "vistas25"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo41);
        PruebaRonda26.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "ronda26"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo42);
        PruebaLosas27.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "losas27"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo43);
        PruebaCargas27.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "cargas27"), Check);

        Console.WriteLine();
        Console.WriteLine(Titulo45);
        PruebaLosas28.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "losas28"), Check);
        PruebaUi28.Todo(Path.Combine(plantillas, "Hojas"), Path.Combine(salida, "ui28"), Check);

        Console.WriteLine();
        Console.WriteLine(new string('=', 60));

        if (Fallos.Count == 0)
        {
            Console.WriteLine($" TODAS LAS COMPROBACIONES PASARON ({_bien})");
            Console.WriteLine($" Salida en {salida}");
            return 0;
        }

        Console.WriteLine($" FALLARON {Fallos.Count}:");

        foreach (var f in Fallos)
        {
            Console.WriteLine("  - " + f);
        }

        return 1;
    }

    // ------------------------------------------------------------------ 5

    private static void CalculoEnCadLink(string carpetaHojas, string salida)
    {
        // Cada libro de la empresa, recalculado por CadLink desde cero, contra lo que guardo
        // Excel. Los que pidieron recalcular al abrir (los armo un programa: TRABES trae los
        // resultados vacios, SISMO trae los de antes de corregir sus formulas) no se comparan.
        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx") || f.EndsWith(".xlsm")).OrderBy(f => f))
        {
            var nombre = Path.GetFileName(ruta);
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var lc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(ruta);
            var cmp = lc.CompararConExcel(5);
            // Los que se corrigieron con las NTC 2023 (tools/ntc2023_*.py) piden recalcular al abrir, pero
            // sus resultados quedaron guardados con el motor de CadLink (tools/recalcular-libro): los que
            // no cambiaron siguen siendo los de Excel, así que la comparación sigue diciendo algo.
            // Los nuevos («... - NTC 2023.xlsx», tools/hojas_ntc) se escriben sin resultados y los guarda tools/recalcular-libro.
            var comparable = !LibroConFormato.Abrir(ruta).RecalcularAlAbrir || nombre.Contains("Muros") || nombre.Contains("ZAPATA") || nombre.Contains("Cadenas")
                             || nombre.StartsWith("LOSA", StringComparison.Ordinal) || nombre.EndsWith(" - NTC 2023.xlsx", StringComparison.Ordinal);
            Console.WriteLine($"        {nombre}: {cmp.Formulas} fórmulas · {cmp.Porcentaje:0.###} % iguales a Excel · {reloj.Elapsed.TotalSeconds:0.0} s"
                              + (comparable ? string.Empty : " (pide recalcular al abrir: no se compara)"));
            Check($"CadLink calcula todas las fórmulas de «{nombre}» (no le falta ninguna función)", lc.CalculaTodo,
                string.Join(", ", lc.NoSoportadas.Concat(lc.Invalidas.Take(3))));

            if (comparable)
            {
                Check($"CadLink da lo mismo que Excel en «{nombre}»", cmp.Diferentes.Count == 0,
                    string.Join(" | ", cmp.Diferentes.Select(d => $"{d.Hoja}!{d.Celda}: Excel {d.Excel} · CadLink {d.CadLink}")));
            }
        }

        // Escribir un dato: lo que depende de el cambia al momento; al guardar, el archivo
        // conserva su formato y sus macros y Excel/la memoria leen los valores nuevos.
        var origen = Path.Combine(carpetaHojas, "LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm");
        var copia = Path.Combine(salida, "losa calculada en cadlink.xlsm");
        File.Copy(origen, copia, overwrite: true);
        var libro = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        string? hojaDato = null;
        int filaDato = 0, colDato = 0;
        double datoViejo = 0;
        Dictionary<(int Fila, int Columna), object?>? antes = null;
        Dictionary<(int Fila, int Columna), object?>? despues = null;

        // El primer dato numerico (sin formula) que mueve resultados de su hoja.
        foreach (var info in formato.Hojas.Where(h => !h.Oculta))
        {
            var hf = formato.Hoja(info.Nombre)!;
            libro.Recalcular();
            var base0 = libro.ValoresDeFormulas(info.Nombre);

            foreach (var ((f, c), cel) in hf.Celdas.OrderBy(x => x.Key.Fila).ThenBy(x => x.Key.Columna))
            {
                if (cel.EsFormula || cel.Valor is not double d || d == 0)
                {
                    continue;
                }

                libro.Escribir(info.Nombre, f, c, (d * 1.1).ToString("R", System.Globalization.CultureInfo.InvariantCulture), out _);
                libro.Recalcular();
                var nuevo = libro.ValoresDeFormulas(info.Nombre);
                var cambian = nuevo.Count(kv => !CadLink.Memorias.Calculo.LibroCalculo.Iguales(kv.Value, base0.GetValueOrDefault(kv.Key)));

                if (cambian >= 3)
                {
                    (hojaDato, filaDato, colDato, datoViejo, antes, despues) = (info.Nombre, f, c, d, base0, nuevo);
                    break;
                }

                // No movio nada: se deja como estaba.
                libro.Escribir(info.Nombre, f, c, d.ToString("R", System.Globalization.CultureInfo.InvariantCulture), out _);
            }

            if (hojaDato is not null)
            {
                break;
            }
        }

        var celdaDato = hojaDato is null ? "?" : $"{hojaDato}!{LibroConFormato.NombreColumna(colDato)}{filaDato}";
        var cuantas = antes is null || despues is null ? 0 : despues.Count(kv => !CadLink.Memorias.Calculo.LibroCalculo.Iguales(kv.Value, antes.GetValueOrDefault(kv.Key)));
        Console.WriteLine($"        losa maciza: {celdaDato} {datoViejo} → {datoViejo * 1.1:0.###} mueve {cuantas} resultados de su hoja");
        Check("escribir un dato en CadLink recalcula al momento lo que depende de él", hojaDato is not null && cuantas >= 3, celdaDato);

        // Un texto en una celda vacia (celda nueva en el archivo, con el estilo de su columna).
        var hojaTexto = formato.Hojas.First(h => !h.Oculta).Nombre;
        var filaTexto = formato.Hoja(hojaTexto)!.Celdas.Keys.Max(k => k.Fila) + 3;
        libro.Escribir(hojaTexto, filaTexto, 2, "NOTA DE PRUEBA & <CADLINK>", out _);
        var vbaAntes = LeerParte(copia, "xl/vbaProject.bin");
        var estilosAntes = LeerParte(copia, "xl/styles.xml");
        libro.Guardar(copia);

        var leido = LibroConFormato.Abrir(copia);
        var hojaLeida = hojaDato is null ? null : leido.Hoja(hojaDato);
        var celdaNueva = hojaLeida?.Celdas.GetValueOrDefault((filaDato, colDato));
        var celdaVieja = formato.Hoja(hojaDato ?? hojaTexto)!.Celdas.GetValueOrDefault((filaDato, colDato));
        var resultadosLeidos = despues?.Where(kv => kv.Value is double).Take(400)
            .All(kv => CadLink.Memorias.Calculo.LibroCalculo.Iguales(hojaLeida?.Celdas.GetValueOrDefault(kv.Key).Valor, kv.Value)) ?? false;
        var texto = leido.Hoja(hojaTexto)!.Celdas.GetValueOrDefault((filaTexto, 2)).Valor as string;
        var wb = Encoding.UTF8.GetString(LeerParte(copia, "xl/workbook.xml"));
        Check("al guardar: el dato y los resultados nuevos quedan en el archivo (la memoria y Excel los leen)",
            celdaNueva?.Valor is double dn && Math.Abs(dn - (datoViejo * 1.1)) < 1e-9 && resultadosLeidos && texto == "NOTA DE PRUEBA & <CADLINK>",
            $"{celdaNueva?.Valor} · {texto}");
        Check("al guardar: el libro conserva su formato y sus macros (mismo estilo de la celda, mismos estilos y VBA)",
            celdaNueva?.Estilo == celdaVieja.Estilo && vbaAntes.SequenceEqual(LeerParte(copia, "xl/vbaProject.bin"))
            && estilosAntes.SequenceEqual(LeerParte(copia, "xl/styles.xml")) && wb.Contains("fullCalcOnLoad=\"1\""));
        var otraVez = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia).CompararConExcel(3);
        Check("el libro guardado por CadLink trae resultados que CadLink vuelve a dar iguales (nada a medias)",
            otraVez.Diferentes.Count == 0 && otraVez.Formulas == libro.Formulas,
            string.Join(" | ", otraVez.Diferentes.Select(d => $"{d.Hoja}!{d.Celda}: {d.Excel} / {d.CadLink}")));

        // Regresar el dato: los resultados son otra vez los de Excel.
        if (hojaDato is not null)
        {
            var deVuelta = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
            deVuelta.Escribir(hojaDato, filaDato, colDato, datoViejo.ToString("R", System.Globalization.CultureInfo.InvariantCulture), out _);
            deVuelta.Recalcular();
            var vuelta = deVuelta.ValoresDeFormulas(hojaDato);
            Check("regresar el dato regresa los resultados de Excel",
                antes!.All(kv => CadLink.Memorias.Calculo.LibroCalculo.Iguales(vuelta.GetValueOrDefault(kv.Key), kv.Value)));
        }

        // Una formula sobre una celda del libro no se escribe encima.
        var conFormula = formato.Hoja(hojaTexto)!.Celdas.First(kv => kv.Value.EsFormula).Key;
        Check("no se escribe encima de una fórmula del libro",
            !CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia).Escribir(hojaTexto, conFormula.Fila, conFormula.Columna, "5", out var errFormula) && errFormula is not null);

        // El de sismo: 27 hojas, formulas compartidas y de matriz, botones y macros. El
        // amortiguamiento del espectro (un dato) mueve todo el espectro y el cortante basal.
        var sisOrigen = Path.Combine(carpetaHojas, "1. ANALISIS SISMICO DINAMICO.xlsm");
        var sisCopia = Path.Combine(salida, "sismo calculado en cadlink.xlsm");
        File.Copy(sisOrigen, sisCopia, overwrite: true);
        var sisLibro = CadLink.Memorias.Calculo.LibroCalculo.Abrir(sisCopia);
        var hojaEr = LibroConFormato.Abrir(sisCopia).Hoja("ESPECTRO (ER) MOC 2015")!;
        sisLibro.Recalcular();
        var espAntes = sisLibro.ValoresDeFormulas("ESPECTRO (ER) MOC 2015");
        (int F, int C, object? Antes, string Nuevo)? datoSis = null;
        var cambiaEsp = 0;

        // Un dato del encabezado del espectro (zona, suelo, Q...) que mueva el espectro.
        foreach (var ((f, c), cel) in hojaEr.Celdas.Where(kv => kv.Key.Fila is >= 4 and <= 16 && !kv.Value.EsFormula && kv.Value.Valor is not null)
                     .OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
        {
            var nuevo = cel.Valor switch
            {
                double d => (d * 1.5).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                "I" => "II",
                "II" => "III",
                "A" => "B",
                "B" => "C",
                "C" => "D",
                "No" => "Si",
                _ => null,
            };

            if (nuevo is null || !sisLibro.Escribir("ESPECTRO (ER) MOC 2015", f, c, nuevo, out _))
            {
                continue;
            }

            sisLibro.Recalcular();
            var ahora = sisLibro.ValoresDeFormulas("ESPECTRO (ER) MOC 2015");
            cambiaEsp = ahora.Count(kv => !CadLink.Memorias.Calculo.LibroCalculo.Iguales(kv.Value, espAntes.GetValueOrDefault(kv.Key)));

            if (cambiaEsp > 100)
            {
                datoSis = (f, c, cel.Valor, nuevo);
                break;
            }

            sisLibro.Escribir("ESPECTRO (ER) MOC 2015", f, c, cel.Valor is double dv ? dv.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : (string)cel.Valor!, out _);
        }

        var botonesAntes = BotonesMacro.Leer(sisCopia).Values.Sum(x => x.Count);
        var vbaSis = LeerParte(sisCopia, "xl/vbaProject.bin");
        sisLibro.Guardar(sisCopia);
        var sisReleido = CadLink.Memorias.Calculo.LibroCalculo.Abrir(sisCopia).CompararConExcel(3);
        var sisFormato = LibroConFormato.Abrir(sisCopia);
        var celdaSis = datoSis is { } ds ? $"{LibroConFormato.NombreColumna(ds.C)}{ds.F} {ds.Antes} → {ds.Nuevo}" : "?";
        Console.WriteLine($"        sismo: ESPECTRO (ER)!{celdaSis} mueve {cambiaEsp} resultados del espectro; releído {sisReleido.Porcentaje:0.###} % igual");
        Check("SISMO calculado en CadLink: un dato mueve el espectro y al guardar el libro queda completo (botones, macros, valores)",
            datoSis is { } d2 && sisReleido.Diferentes.Count == 0
            && BotonesMacro.Leer(sisCopia).Values.Sum(x => x.Count) == botonesAntes && vbaSis.SequenceEqual(LeerParte(sisCopia, "xl/vbaProject.bin"))
            && Convert.ToString(sisFormato.Hoja("ESPECTRO (ER) MOC 2015")!.Celdas[(d2.F, d2.C)].Valor, System.Globalization.CultureInfo.InvariantCulture)
               == (CadLink.Memorias.Calculo.LibroCalculo.Abrir(sisCopia).Valor("ESPECTRO (ER) MOC 2015", d2.F, d2.C) is double dd
                   ? dd.ToString(System.Globalization.CultureInfo.InvariantCulture) : d2.Nuevo),
            celdaSis + " · " + string.Join(" | ", sisReleido.Diferentes.Select(d => $"{d.Hoja}!{d.Celda}")));

        // TRABES no trae los resultados de Excel: la memoria los toma de CadLink.
        var trabes = new ArmadorMemoria(salida).Libro(Path.Combine(carpetaHojas, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"), out _)!;
        var hojaTrabe = trabes.Hoja("TRABE")!;
        var sinResultado = hojaTrabe.Celdas.Values.Count(c => c.EsFormula && c.Valor is null or string { Length: 0 });
        var conResultado = hojaTrabe.Celdas.Values.Count(c => c.EsFormula && c.Valor is double);
        Check("un libro sin resultados guardados sale en la memoria con los que calcula CadLink", conResultado > 200,
            $"{conResultado} con número, {sinResultado} vacíos");
    }

    // ------------------------------------------------------------------ 6

    private static void HojasComoApp(string carpetaHojas)
    {
        (CadLink.Memorias.Calculo.LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones) Abrir(string archivo)
        {
            var ruta = Path.Combine(carpetaHojas, archivo);
            return (CadLink.Memorias.Calculo.LibroCalculo.Abrir(ruta), LibroConFormato.Abrir(ruta), BotonesMacro.Leer(ruta));
        }

        CadLink.Memorias.Calculo.AppDeHoja App((CadLink.Memorias.Calculo.LibroCalculo Calc, LibroConFormato Formato, Dictionary<string, List<BotonMacro>> Botones) l, string hoja) =>
            CadLink.Memorias.Calculo.AppDeHoja.Armar(l.Calc, l.Formato, hoja, "prueba", l.Botones.GetValueOrDefault(hoja));

        static List<CadLink.Memorias.Calculo.RenglonApp> Renglones(CadLink.Memorias.Calculo.AppDeHoja a) =>
            a.Bloques.SelectMany(b => b.Partes).OfType<CadLink.Memorias.Calculo.RenglonApp>().ToList();

        static List<CadLink.Memorias.Calculo.TablaApp> Tablas(CadLink.Memorias.Calculo.AppDeHoja a) =>
            a.Bloques.SelectMany(b => b.Partes).OfType<CadLink.Memorias.Calculo.TablaApp>().ToList();

        // La losa maciza: datos, listas, resultados, unidades, revisiones y sus botones.
        var losa = Abrir("LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm");
        const string tablero = "L. ENTREPISO (TABLERO 1 PB)";
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var app = App(losa, tablero);
        var tiempo = reloj.Elapsed.TotalMilliseconds;
        var rs = Renglones(app);
        CadLink.Memorias.Calculo.RenglonApp? R(int fila) => rs.FirstOrDefault(r => r.Fila == fila);
        Console.WriteLine($"        losa maciza: {app.Bloques.Count} apartados, {rs.Count} renglones, {app.Datos} datos, {app.Resultados} resultados ({tiempo:0} ms)");
        Check("LOSA como app: sus apartados con titulo (1. DATOS GENERALES...)", app.Bloques.Any(b => b.Titulo == "1. DATOS GENERALES Y MATERIALES"));
        Check("LOSA como app: «Claro corto, a1» es un dato (3.7) y el tipo de tablero un resultado",
            R(12) is { Etiqueta: "Claro corto, a1", Valores: [{ EsDato: true, Crudo: "3.7" }] } && R(9) is { Valores: [{ EsDato: false, Texto: "3" }] },
            $"{R(12)?.Etiqueta} {R(12)?.Valores.FirstOrDefault()?.Crudo} · {R(9)?.Valores.FirstOrDefault()?.Texto}");
        Check("LOSA como app: las listas de la hoja salen como listas (7 tipos de tablero, 5 f'c)",
            R(8)?.Valores[0].Opciones?.Count == 7 && R(20)?.Valores[0].Opciones?.Count == 5,
            $"{R(8)?.Valores[0].Opciones?.Count} · {R(20)?.Valores[0].Opciones?.Count}");
        Check("LOSA como app: la revision sale en verde o rojo (renglon 15 CUMPLE, renglon 41 NO CUMPLE)",
            R(15)?.Valores[^1].Estado == "cumple" && R(41)?.Valores[^1].Estado == "no-cumple",
            $"{R(15)?.Valores[^1].Texto} · {R(41)?.Valores[^1].Texto}");
        Check("LOSA como app: un numero con el color de los datos es dato aunque no lo use una formula, con la unidad de su formato (W = 80 kg/m²)",
            R(58) is { Etiqueta: "Carga viva media, W", Unidad: "kg/m²", Valores: [{ EsDato: true, Crudo: "80" }] },
            $"{R(58)?.Etiqueta} · {R(58)?.Valores.FirstOrDefault()?.Crudo} · {R(58)?.Unidad}");
        Check("LOSA como app: el FR (una formula de puro numero) es un valor, no texto", R(26) is { Valores: [{ EsDato: false, Texto: "0.90" }] },
            R(26)?.Valores.FirstOrDefault()?.Texto ?? R(26)?.Nota ?? "-");
        Check("LOSA como app: los botones de ETABS quedan en el apartado de las deflexiones",
            app.Bloques.FirstOrDefault(b => b.Botones.Any(x => x.Nombre == "LeerDeflexionesETABS"))?.Titulo?.StartsWith("7. DEFLEXIONES", StringComparison.Ordinal) == true);
        Check("LOSA como app: se arma rapido (menos de 3 s)", tiempo < 3000, $"{tiempo:0} ms");

        // Escribir en la app: el resultado cambia y lo escrito sigue siendo dato (tambien una formula).
        var c12 = R(12)!.Valores[0];
        var antes = R(14)?.Valores[0].Texto;
        losa.Calc.Escribir(tablero, c12.Fila, c12.Columna, "=3.7+0.15", out _);
        var otra = App(losa, tablero);
        var r12 = Renglones(otra).FirstOrDefault(r => r.Fila == 12);
        var despues = Renglones(otra).FirstOrDefault(r => r.Fila == 14)?.Valores[0].Texto;
        Check("LOSA como app: una formula escrita en un dato se calcula y sigue editable («=3.7+0.15»)",
            r12 is { Valores: [{ EsDato: true, Crudo: "=3.7+0.15" }] } && antes != despues
            && losa.Calc.Clase(tablero, c12.Fila, c12.Columna) == CadLink.Memorias.Calculo.ClaseDeCelda.Escrita,
            $"{r12?.Valores.FirstOrDefault()?.Crudo} · m {antes} → {despues}");
        var valoresAntes = new Dictionary<string, string>();
        CadLink.Memorias.Salida.GeneradorApp.Valores(app, valoresAntes);
        var cambios = System.Text.Json.JsonDocument.Parse(CadLink.Memorias.Salida.GeneradorApp.Valores(otra, valoresAntes)).RootElement;
        var ninguno = CadLink.Memorias.Salida.GeneradorApp.Valores(otra, valoresAntes);
        Check("LOSA como app: a la pagina solo van los valores que cambiaron",
            cambios.EnumerateObject().Count() > 0 && cambios.EnumerateObject().Count() < otra.Celdas.Count()
            && cambios.TryGetProperty($"v{c12.Fila}_{c12.Columna}", out _) && ninguno == "{}",
            $"{cambios.EnumerateObject().Count()} cambios · después {ninguno}");

        var html = CadLink.Memorias.Salida.GeneradorApp.Html(app, "LOSA", losa.Formato.Hojas.Select(h => h.Nombre).ToList(), oscuro: false);
        Check("LOSA como app: la pagina trae cajas y listas que mandan el dato a CadLink, y los botones de macro",
            html.Contains($"data-f=\"{c12.Fila}\" data-c=\"{c12.Columna}\"") && html.Contains("<select class=\"dato\"")
            && html.Contains("chrome.webview.postMessage") && html.Contains("class=\"macro\" data-m=\"LeerDeflexionesETABS\"")
            && html.Contains("window.cadlink="));

        // Los colores de la pagina, los de STRUCTURAL DESIGN (index.css) en sus dos temas: barra de titulo,
        // acento, fondo de la ventana, tarjetas y texto; CUMPLE y NO CUMPLE en el verde y el rojo de su diagrama 3D.
        var htmlOscuro = CadLink.Memorias.Salida.GeneradorApp.Html(app, "LOSA", losa.Formato.Hojas.Select(h => h.Nombre).ToList(), oscuro: true);
        static bool Lleva(string h, params string[] css) => css.All(x => h.Contains(x, StringComparison.Ordinal));
        Check("LOSA como app, tema claro: la paleta clara de STRUCTURAL DESIGN (--sb-titlebar, --sb-brand, --sb-app, --sb-bg, --sb-text)",
            Lleva(html, "header{background:#1c3557;", "nav .hoja.activa{background:#1c3557;", "html,body{margin:0;background:#f9f9f9;color:#1f2328;",
                ".tarjeta{background:#ffffff;", ".tarjeta h2{font-size:13.5px;color:#1c3557;", ".cumple{color:#2e9d4a;}", ".no-cumple{color:#dc2626;}"));
        Check("LOSA como app, tema oscuro: la paleta oscura de STRUCTURAL DESIGN (#142640, #5b86c4, #1b1f24, #15191e, #e3e7ec)",
            Lleva(htmlOscuro, "header{background:#142640;", "nav .hoja.activa{background:#5b86c4;", "html,body{margin:0;background:#1b1f24;color:#e3e7ec;",
                ".tarjeta{background:#15191e;", ".tarjeta h2{font-size:13.5px;color:#5b86c4;", ".cumple{color:#2e9d4a;}", ".no-cumple{color:#dc2626;}"));
        // Los dibujos de la hoja (seccion [10]) llevan los colores del libro, que son los del papel (el
        // croquis de la losa escribe sus cotas en 1F4E79): lo que se revisa aqui es la paleta de la pagina.
        static string SinDibujos(string h) => System.Text.RegularExpressions.Regex.Replace(h, "<div class=\"dibujo\" id=\"d\\d+\"><svg .*?</svg></div>", string.Empty,
            System.Text.RegularExpressions.RegexOptions.Singleline);
        Check("LOSA como app: ya no queda el azul de antes (#1f4e79) en ninguno de los dos temas",
            !SinDibujos(html).Contains("#1f4e79", StringComparison.OrdinalIgnoreCase) && !SinDibujos(htmlOscuro).Contains("#1f4e79", StringComparison.OrdinalIgnoreCase));

        // Cortante basal: las fracciones de Excel (nombre arriba, denominador abajo) en un renglon.
        var sismo = Abrir("1. ANALISIS SISMICO DINAMICO.xlsm");
        var cortante = App(sismo, "CORTANTE BASAL X");
        var rc = Renglones(cortante);
        Check("CORTANTE como app: las fracciones se leen en un renglon («V0/WT») y no salen como titulos",
            rc.Any(r => r.Etiqueta == "V0/WT") && rc.Any(r => r.Etiqueta.EndsWith("/(Q'(Te0X,Q)R (Te0X,R0)ρ)", StringComparison.Ordinal))
            && !cortante.Bloques.Any(b => b.Titulo is "WT" or "Q'(Te0X,Q)R (Te0X,R0)ρ"),
            string.Join(" | ", rc.Where(r => r.Etiqueta.Contains('/')).Select(r => r.Etiqueta)));
        Check("CORTANTE como app: los botones de ETABS y SAP van en los datos de la dirección X",
            cortante.Bloques.FirstOrDefault(b => b.Titulo == "DATOS DIRECCIÓN X")?.Botones.Count == 2);
        Check("CORTANTE como app: los textos de varios renglones se leen en uno", rc.All(r => !r.Etiqueta.Contains('\n') && r.Nota?.Contains('\n') != true));
        Check("CORTANTE como app: la unidad de su celda junto al valor (cortante basal minimo en t)",
            rc.FirstOrDefault(r => r.Fila == 71)?.Unidad == "t", rc.FirstOrDefault(r => r.Fila == 71)?.Unidad ?? "-");

        // Los espectros a ETABS y SAP2000 desde el libro: macro nueva (modulo CadLinkEspectros) y
        // su boton en DATOS, junto al de GENERAR TXT ESPECTROS (que queda igual).
        var rutaSismo = Path.Combine(carpetaHojas, "1. ANALISIS SISMICO DINAMICO.xlsm");
        var botonesDatos = sismo.Botones.GetValueOrDefault("DATOS") ?? new List<BotonMacro>();
        Check("SISMO: en DATOS, junto a GENERAR TXT ESPECTROS, el boton que manda los espectros a ETABS y SAP2000 (modulo CadLinkEspectros)",
            botonesDatos.Any(b => b.Nombre == "ExportarRangosATXT") && botonesDatos.Any(b => b.Nombre == "Mandar_Espectros_ETABS_SAP")
            && Encoding.Latin1.GetString(LeerParte(rutaSismo, "xl/vbaProject.bin")).Contains("Module=CadLinkEspectros"),
            string.Join(", ", botonesDatos.Select(b => b.Nombre)));
        Check("SISMO como app: el boton de los espectros sale en la hoja DATOS",
            App(sismo, "DATOS").Botones.Any(b => b.Nombre == "Mandar_Espectros_ETABS_SAP"));

        // Las graficas del espectro, en vivo: definidas como en el libro y con los valores que
        // calcula CadLink; al cambiar un dato (la zona sismica) la grafica cambia. La primera grafica del
        // libro (Sa, servicio, X y Y) ya no va en la app: la dibuja el recuadro del analisis sismico con
        // los mismos 1 001 renglones de la tabla (seccion [24]); la de ER contra EPR sigue como grafica.
        var er = App(sismo, "ESPECTRO (ER) MOC 2015");
        var grER = er.Graficas.ToList();
        var g0 = grER.FirstOrDefault();
        var curvaEr = er.Sismo?.Curva;
        Check("ESPECTRO (ER) como app: la gráfica de ER contra EPR, con las series y el eje de Excel (Te hasta 6 s); Sa, servicio, X y Y los dibuja el recuadro del análisis sísmico (1 001 renglones)",
            grER.Count == 1 && g0 is { Definicion: { Tipo: "dispersion", Titulo: "ESPECTRO DE DISEÑO SÍSMICO", EjeX.Maximo: 6 } }
            && g0.Series.Select(s => s.Nombre).SequenceEqual(new[] { "ESPECTRO REGIONAL ER", "ESPECTRO REGIONAL EPR" })
            && g0.Series.All(s => s.X.Count >= 1000 && s.Color.Length == 6 && System.Text.RegularExpressions.Regex.IsMatch(s.Color, "^[0-9A-F]{6}$"))
            && curvaEr is not null && curvaEr.T.Count == 1001 && new[] { "sa (g)", "sa servicio (g)", "ax (g)", "ay (g)" }.All(k => curvaEr.Series[k].Count == 1001),
            string.Join(" / ", grER.Select(g => $"{g.Definicion.Titulo}: " + string.Join(", ", g.Series.Select(s => $"{s.Nombre} {s.X.Count} #{s.Color}")))));
        Check("ESPECTRO (ER) como app: la grafica va en «Parámetros sísmicos», antes de la tabla del espectro (no al final de 300 renglones)",
            er.Bloques.FirstOrDefault(b => b.Partes.Contains(g0!)) is { Titulo: "Parámetros sísmicos del MOC 2015" } bloqueG
            && bloqueG.Partes.IndexOf(g0!) < bloqueG.Partes.FindIndex(p => p is CadLink.Memorias.Calculo.TablaApp { Filas.Count: > 100 }));
        var htmlEr = CadLink.Memorias.Salida.GeneradorApp.Html(er, "SISMO", new[] { "ESPECTRO (ER) MOC 2015" }, oscuro: false);
        var idG = "g" + (g0?.Indice ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Check("ESPECTRO (ER) como app: la pagina trae las graficas y su script (se dibujan y se redibujan en vivo)",
            htmlEr.Contains("<div class=\"grafica\" id=\"" + idG + "\"></div>") && htmlEr.Contains("window.__graficas=") && htmlEr.Contains("function dibujar(id)")
            && htmlEr.Contains("if(GR[id]){ GR[id].s=v[id].s; dibujar(id); return; }"));

        var zona = Renglones(er).Select(r => r.Valores.FirstOrDefault(v => v.Opciones?.Contains("D") == true && v.Crudo != "D")).FirstOrDefault(v => v is not null);
        var valoresEr = new Dictionary<string, string>();
        CadLink.Memorias.Salida.GeneradorApp.Valores(er, valoresEr);
        var antesSa = g0!.Series[0].Y.Max();

        if (zona is not null)
        {
            sismo.Calc.Escribir("ESPECTRO (ER) MOC 2015", zona.Fila, zona.Columna, "D", out _);
        }

        var er2 = App(sismo, "ESPECTRO (ER) MOC 2015");
        var despuesSa = er2.Graficas.First().Series[0].Y.Max();
        var cambiosEr = System.Text.Json.JsonDocument.Parse(CadLink.Memorias.Salida.GeneradorApp.Valores(er2, valoresEr)).RootElement;
        Check("ESPECTRO (ER) como app: al cambiar la zona sísmica la gráfica cambia, y a la página van sus series nuevas (y el estado del recuadro)",
            zona is not null && Math.Abs(despuesSa - antesSa) > 1e-6 && cambiosEr.TryGetProperty(idG, out var g0Nueva)
            && g0Nueva.GetProperty("s").GetArrayLength() == 2 && cambiosEr.TryGetProperty("sismo", out _) && er2.Firma == er.Firma,
            $"zona {zona?.Crudo} → D · Sa máx {antesSa:0.###} → {despuesSa:0.###}");

        if (zona is not null)
        {
            sismo.Calc.Escribir("ESPECTRO (ER) MOC 2015", zona.Fila, zona.Columna, zona.Crudo, out _);
        }

        var torsion = App(sismo, "MOMENTOS TORSIONANTES DINAMICO");
        Check("MOMENTOS TORSIONANTES como app: «Story | Bx | By» es una tabla con su encabezado",
            Tablas(torsion).Any(t => t.Encabezados.SequenceEqual(new[] { "Story", "Bx", "By" }) && t.Filas.Count == 5),
            string.Join(" / ", Tablas(torsion).Select(t => string.Join("|", t.Encabezados))));

        // TRABES: dos paneles lado a lado y unidades escritas con formula («="t·m"»).
        var trabes = Abrir("TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm");
        var trabe = App(trabes, "TRABE");
        Check("TRABES como app: el panel derecho (revisiones) se lee aparte, despues del izquierdo",
            trabe.Bloques.Any(b => b is { Panel: 1, Titulo: "REVISION POR FLEXION" }) && trabe.Bloques.First().Panel == 0);
        Check("TRABES como app: las unidades escritas con formula son unidades («t·m»), no resultados",
            Renglones(trabe).FirstOrDefault(r => r.Fila == 37) is { Unidad: "t·m", Valores: [{ EsDato: true }] },
            Renglones(trabe).FirstOrDefault(r => r.Fila == 37)?.Unidad ?? "-");
        Check("TRABES: la unidad «t·m» es una formula sin referencias (Clase = Constante)",
            trabes.Calc.Clase("TRABE", 37, 12) == CadLink.Memorias.Calculo.ClaseDeCelda.Constante);

        // CADENAS: la tabla de castillos completa, con los que aun no tienen todos sus datos.
        var cadenas = Abrir("6. Cadenas y Castillos.xlsm");
        var cyc = App(cadenas, "Cadenas y Castillos");
        var tablaK = Tablas(cyc).FirstOrDefault(t => t.Encabezados.Count > 0 && t.Encabezados[0] == "ID");
        Check("CADENAS como app: las dos tablas de castillos con su encabezado y todos sus renglones (los K sin medidas tambien)",
            Tablas(cyc).Count == 2 && tablaK is { Filas.Count: 20 } && Tablas(cyc).All(t => t.Filas.Count == 20)
            && Tablas(cyc)[1].Filas.Any(f => f.OfType<CadLink.Memorias.Calculo.CampoApp>().Any(c => c.Texto == "K-7")),
            string.Join(" / ", Tablas(cyc).Select(t => $"{t.Filas.Count} · {t.Encabezados.FirstOrDefault()}")));
        Check("CADENAS como app: sus botones (agregar y quitar renglones) estan en la app",
            cyc.Botones.Select(b => b.Nombre).Intersect(new[] { "AgregarK", "AgregarCC", "AgregarCD", "AgregarCI", "QuitarRenglonesEnBlanco" }).Count() == 5);

        // MUROS: tablas por eje con el encabezado de dos renglones (nombre y unidad), repetido en EJE Y.
        var muros = Abrir("Rev. Muros.Mampo.xlsm");
        var mpb = App(muros, "MPB");
        var tm = Tablas(mpb);
        Check("MUROS como app: EJE X y EJE Y con su encabezado de dos renglones («MURO / ID»)",
            mpb.Bloques.Any(b => b.Titulo == "EJE X") && tm.Count == 2 && tm.All(t => t.Encabezados.FirstOrDefault() == "MURO\nID"),
            string.Join(" / ", tm.Select(t => t.Encabezados.FirstOrDefault())));
        reloj.Restart();
        var elem = App(muros, "ELEM. MECA.");
        Console.WriteLine($"        muros, ELEM. MECA.: {elem.Datos} datos en {reloj.Elapsed.TotalMilliseconds:0} ms");
        Check("MUROS como app: la hoja mas grande (ELEM. MECA.) se arma en menos de 5 s y sus tablas se recortan a 300 renglones",
            reloj.Elapsed.TotalSeconds < 5 && Tablas(elem).All(t => t.Filas.Count <= CadLink.Memorias.Calculo.AppDeHoja.MaximoFilasDeTabla),
            $"{reloj.Elapsed.TotalMilliseconds:0} ms");
        Check("MUROS como app: el PANEL de macros trae sus 16 botones y el de CadLink, «LEER TODO DE ETABS»",
            App(muros, "PANEL").Botones.Count() == 17 && App(muros, "PANEL").Botones.Count(b => CadLink.Memorias.Macros.MacrosDeCadLink.EsDeCadLink(b.Macro)) == 1,
            App(muros, "PANEL").Botones.Count().ToString());

        // Todas las hojas visibles de todos los libros se arman sin error.
        var hojas = 0;
        var fallas = new List<string>();

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx") || f.EndsWith(".xlsm")).OrderBy(f => f))
        {
            var l = Abrir(Path.GetFileName(ruta));

            foreach (var h in l.Formato.Hojas.Where(h => !h.Oculta))
            {
                try
                {
                    var a = App(l, h.Nombre);
                    _ = CadLink.Memorias.Salida.GeneradorApp.Html(a, "x", new[] { h.Nombre }, oscuro: true);
                    System.Text.Json.JsonDocument.Parse(CadLink.Memorias.Salida.GeneradorApp.Valores(a)).Dispose();
                    hojas++;
                }
                catch (Exception ex)
                {
                    fallas.Add($"{Path.GetFileName(ruta)}!{h.Nombre}: {ex.Message}");
                }
            }
        }

        Check($"todas las hojas visibles de los 11 libros se ven como app ({hojas})", fallas.Count == 0 && hojas > 80, string.Join(" | ", fallas.Take(3)));
    }

    // ------------------------------------------------------------------ 1

    private static void Formatos()
    {
        void F(double v, string formato, string esperado)
        {
            var (t, _) = FormatoNumero.Formatear(v, formato);
            Check($"{v} con «{formato}» = «{esperado}»", t == esperado, $"salió «{t}»");
        }

        F(0.123456, "0.00", "0.12");
        F(1234.5, "#,##0.00", "1,234.50");
        F(-1234.5, "#,##0.00", "-1,234.50");
        F(0.256, "0%", "26%");
        F(0.25, "0.0%", "25.0%");
        F(12.5, "0.00 \"cm²\"", "12.50 cm²");
        F(-3, "0.00;[Red]-0.00", "-3.00");
        F(-3, "0.00;(0.00)", "(3.00)");
        F(0, "0.00;-0.00;\"-\"", "-");
        F(125000, "0.00E+00", "1.25E+05");
        F(0.000125, "0.00E+00", "1.25E-04");
        F(5, "0.##", "5");
        F(5.25, "0.##", "5.25");
        F(1 / 3.0, "General", "0.333333333");
        F(14, "General", "14");
        F(2400, "#,##0", "2,400");
        F(1500, "#,##0.0,", "1.5");
        F(4200, "\"fy = \"#,##0\" kg/cm²\"", "fy = 4,200 kg/cm²");
        F(150, "[>=100]\"ALTO\";[<100]\"BAJO\"", "ALTO");
        F(45000, "dd/mm/yyyy", "15/03/2023");
        F(0.004999, "0.000", "0.005");
        F(-0.0001, "0.00", "0.00");

        var (rojo, color) = FormatoNumero.Formatear(-2, "0;[Red]-0");
        Check("[Red] da el color del texto", color == "FF0000" && rojo == "-2", $"{rojo} {color}");
        Check("texto con «@»", FormatoNumero.FormatearTexto("CUMPLE", "\"→ \"@") == "→ CUMPLE");
        Check("tinte de Excel: blanco -0.15 = D9D9D9", EstilosExcel.Tenir("FFFFFF", -0.1499984740745262) == "D9D9D9",
            EstilosExcel.Tenir("FFFFFF", -0.1499984740745262));
        // Una columna normal (8.43 caracteres en pantalla) se guarda como width = 9.140625: 64 px = 48 pt.
        Check("ancho de columna normal = 64 px = 48 pt", Math.Abs(TablaDeHoja.AnchoEnPuntos(9.140625) - 48) < 0.01,
            TablaDeHoja.AnchoEnPuntos(9.140625).ToString());
    }

    // ------------------------------------------------------------------ 2

    private static void Paginas(string carpeta)
    {
        foreach (var entrada in CatalogoMemoria.Hojas.Where(h => h.Archivo.Length > 0))
        {
            var libro = LibroConFormato.Abrir(Path.Combine(carpeta, entrada.Archivo));
            var hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList())
                .Select(h => new HojaIncluida { Nombre = h })
                .Concat((entrada.Adicionales ?? Array.Empty<(string, string)>()).Select(a => EditorMemoria.HojaDeCatalogo(a.Hoja)));
            Console.WriteLine($"== {entrada.Archivo}");

            foreach (var h in hojas)
            {
                if (libro.Hoja(h.Nombre) is not { } hoja)
                {
                    continue;
                }

                if (h.Grafico is not null)
                {
                    Console.WriteLine($"   {h.Nombre.Trim()} #{h.Grafico}: {hoja.Dibujos.FirstOrDefault(d => d.Nombre == h.Grafico)?.Celdas.ToString() ?? "NO ESTÁ"}");
                    continue;
                }

                foreach (var pz in TablaDeHoja.Piezas(libro, hoja, h.Rango, null, EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt,
                             false, CatalogoMemoria.FinDeHoja(entrada.Archivo, hoja.Nombre)))
                {
                    var ancho = Enumerable.Range(pz.Rango.Columna1, pz.Rango.Columnas).Where(c => !hoja.ColumnasOcultas.Contains(c) && !pz.ColumnasFuera.Contains(c))
                        .Sum(c => TablaDeHoja.AnchoEnPuntos(hoja.AnchoColumna(c)));
                    var alto = Enumerable.Range(pz.Rango.Fila1, pz.Rango.Filas).Where(f => !hoja.FilasOcultas.Contains(f) && !pz.FilasFuera.Contains(f)).Sum(hoja.AltoFila);
                    var k = EscalaTabla.AnchoUtilCartaPt / ancho;
                    var altoPagina = alto * k;
                    var final = altoPagina > ArmadorMemoria.AltoUtilPt ? k * ArmadorMemoria.AltoUtilPt / altoPagina : k;
                    Console.WriteLine($"   {h.Nombre.Trim(),-34} {pz.Rango,-12} ancho {ancho,5:0} pt  escala {final:0.00}  alto en la hoja {Math.Min(altoPagina, ArmadorMemoria.AltoUtilPt),4:0} pt"
                                      + (altoPagina > ArmadorMemoria.AltoUtilPt ? $" (se achica al {100 * ArmadorMemoria.AltoUtilPt / altoPagina:0} %)" : string.Empty));
                }
            }
        }
    }

    private static void Libros(string carpeta)
    {
        var archivos = Directory.GetFiles(carpeta).Where(f => f.EndsWith(".xlsx") || f.EndsWith(".xlsm")).OrderBy(f => f).ToList();
        // Los de la empresa y los nuevos adaptados de STRUCTURAL DESIGN («... - NTC 2023.xlsx», tools/hojas_ntc).
        var nuevos = archivos.Count(EsLibroNuevo);
        // Ronda 27: y el de cargas de las NTC 2023 (el de 1.3; el de antes sigue entre los de la empresa).
        var cargas = archivos.Count(a => Path.GetFileName(a) == CadLink.Memorias.Calculo.CargasNtc2023.Archivo);
        Check("hay los 13 libros de la empresa (con la losa nervada y la viga HSS que subió el usuario en la ronda 7) y el de cargas de las NTC 2023",
            archivos.Count - nuevos - cargas == 13 && cargas == 1, (archivos.Count - nuevos).ToString());
        Check("y los 8 nuevos de las NTC 2023 (los adaptados de STRUCTURAL DESIGN y la losa en dos direcciones)", nuevos == 8, nuevos.ToString());

        foreach (var entrada in CatalogoMemoria.Hojas.Where(h => h.Archivo.Length > 0))
        {
            var ruta = Path.Combine(carpeta, entrada.Archivo);
            Check($"el catálogo encuentra «{entrada.Archivo}»", File.Exists(ruta));
        }

        foreach (var ruta in archivos)
        {
            var nombre = Path.GetFileName(ruta);
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var libro = LibroConFormato.Abrir(ruta);
            var entrada = CatalogoMemoria.Hojas.FirstOrDefault(h => h.Archivo == nombre);
            var propuestas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
            Check($"{nombre}: propone hojas ({string.Join(", ", propuestas)})", propuestas.Count > 0);

            var celdas = 0;
            var tablas = 0;
            var conEstilo = 0;

            foreach (var h in propuestas)
            {
                var hoja = libro.Hoja(h)!;

                foreach (var r in TablaDeHoja.Rangos(libro, hoja, null))
                {
                    var t = TablaDeHoja.Extraer(libro, hoja, r);
                    tablas++;
                    celdas += t.Filas.Sum(f => f.Celdas.Count(c => c is not null && c.Texto.Length > 0));
                    conEstilo += t.Filas.Sum(f => f.Celdas.Count(c => c is not null && (c.Estilo.Relleno is not null || c.Estilo.Negrita || c.Estilo.Abajo.Hay)));
                }
            }

            Check($"{nombre}: {tablas} tablas, {celdas} celdas con texto, {conEstilo} con formato ({reloj.ElapsedMilliseconds} ms)",
                tablas > 0 && celdas > 10 && conEstilo > 0);
        }

        // Los botones de macro de cada libro, con su macro y su lugar.
        var totalBotones = 0;

        foreach (var ruta in archivos)
        {
            var bs = BotonesMacro.Leer(ruta);
            var n = bs.Values.Sum(l => l.Count);
            totalBotones += n;
            Console.WriteLine($"        {Path.GetFileName(ruta)}: {n} botones " +
                              string.Join(" ", bs.Select(kv => $"[{kv.Key}: {string.Join(", ", kv.Value.Take(3).Select(b => b.Nombre))}{(kv.Value.Count > 3 ? "…" : "")}]")));
        }

        var bCargas = BotonesMacro.Leer(Path.Combine(carpeta, "2. ANALISIS DE CARGAS.xlsm"));
        Check("ANÁLISIS DE CARGAS: sus 5 botones de formulario con su macro y texto",
            bCargas.TryGetValue("CARGAS", out var lc) && lc.Count == 5 && lc.Any(b => b.Nombre == "SincronizarETABS" && b.Texto.StartsWith("SINCRONIZAR")));
        var bMuros = BotonesMacro.Leer(Path.Combine(carpeta, "Rev. Muros.Mampo.xlsm"));
        Check("MUROS: las formas con macro del PANEL", bMuros.TryGetValue("PANEL", out var lm) && lm.Count >= 12
            && lm.Any(b => b.Nombre == "Capturas_a_Word" && b.Texto.Contains("CAPTURAS")));
        var bModos = BotonesMacro.Leer(Path.Combine(carpeta, "MODOS DE VIBRACION.xlsm"));
        Check("MODOS: Conectar ETABS y Extraer modos, cada uno en su celda",
            bModos.TryGetValue("MODOS", out var lmo) && lmo.First(b => b.Nombre == "Boton_ConectarETABS") is { Columna1: 5, Fila1: 22 });
        Check($"todos los libros con macros traen sus botones ({totalBotones})", totalBotones >= 40);

        // Y se dibujan en la vista de la hoja, en su lugar, sobre las celdas.
        var libroC = LibroConFormato.Abrir(Path.Combine(carpeta, "2. ANALISIS DE CARGAS.xlsm"));
        var hojaC = libroC.Hoja("CARGAS")!;
        var tablaC = TablaDeHoja.Extraer(libroC, hojaC, TablaDeHoja.Rangos(libroC, hojaC, null)[0]);
        var htmlC = GeneradorHtml.Hoja(tablaC, "cargas", null, false, editable: true, botones: lc);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "prueba-memorias", "hoja-botones.html"), htmlC, Encoding.UTF8);
        Check("la vista de la hoja dibuja sus botones y manda la macro al pulsarlos",
            System.Text.RegularExpressions.Regex.Matches(htmlC, "<button class=\"macro\"").Count == 5
            && htmlC.Contains("data-m=\"SincronizarETABS\"") && htmlC.Contains("postMessage({macro:"));

        // Cadenas y castillos: corregido contra la NTC-Mampostería 2023 y con sus secciones.
        var rutaCC = Path.Combine(carpeta, "6. Cadenas y Castillos.xlsm");
        var libroCC = LibroConFormato.Abrir(rutaCC);
        var hojaCC = libroCC.Hoja("Cadenas y Castillos")!;
        string T(string refe) { LibroConFormato.Referencia(refe, out var f, out var c); return hojaCC.Celdas.TryGetValue((f, c), out var x) ? Convert.ToString(x.Valor, System.Globalization.CultureInfo.InvariantCulture) ?? "" : ""; }
        // Formato vertical: dos tablas que caben a lo ancho de la hoja de la memoria (504 pt).
        var infoCC = libroCC.Info("Cadenas y Castillos")!;
        var anchoCC = infoCC.AreaDeImpresion.Count == 0 ? 0 : Enumerable.Range(infoCC.AreaDeImpresion[0].Columna1, infoCC.AreaDeImpresion[0].Columnas)
            .Sum(c => TablaDeHoja.AnchoEnPuntos(hojaCC.AnchoColumna(c)));
        var altoCC = infoCC.AreaDeImpresion.Count == 0 ? 0 : Enumerable.Range(infoCC.AreaDeImpresion[0].Fila1, infoCC.AreaDeImpresion[0].Filas)
            .Sum(f => hojaCC.AltoFila(f));
        Check("CADENAS: formato vertical, dos áreas de impresión que caben en la hoja al 100 %",
            infoCC.AreaDeImpresion.Count == 2 && anchoCC is > 400 and <= 504 && altoCC is > 300 and < 615, $"{infoCC.AreaDeImpresion.Count} áreas, {anchoCC:0} x {altoCC:0} pt");
        Check("CADENAS: trae la revisión de la NTC-Mampostería 2023 (dimensiones, 4 varillas, f'c, extremos)",
            T("L37").Contains("6.2.1.1") && T("N14").Contains("4 varillas") && T("N37").Contains("200") && T("H37").Contains("hc/2"));
        Check("CADENAS: todos sus renglones con ID y medidas tienen resultado y cumplen",
            Enumerable.Range(15, 20).Where(f => T($"B{f}").Length > 0 && T($"C{f}").Length > 0)
                .All(f => T($"M{f}") == "CUMPLE" && T($"N{f}") == "CUMPLE"
                          && new[] { "J", "L", "N" }.All(c => T($"{c}{f + 23}") == "CUMPLE")));
        Check("CADENAS: la tabla 2 repite el ID y s en extremos = hc/2 (K-1 de 15 cm: 7.5)", T("B38") == "K-1" && T("H38") == "7.5", T("B38") + " " + T("H38"));
        Check("CADENAS: sin #REF! ni vínculos a otra PC", !hojaCC.Celdas.Values.Any(c => c.Valor is ErrorExcel)
            && !System.IO.Compression.ZipFile.OpenRead(rutaCC).Entries.Any(e => e.FullName.Contains("externalLink")));
        Check("CADENAS: el #2.5 es de 5/16\"", T("P16") == "2.5" && T("R16") == "0.3125", T("R16"));
        var seccionesCC = SeccionesDelLibro.Leer(libroCC);
        Console.WriteLine("        secciones: " + string.Join(", ", seccionesCC.Select(x => $"{x.Id} {x.T}x{x.H} {x.N1}{SeccionesDelLibro.Diametro(x.Diam1)} E{SeccionesDelLibro.Diametro(x.Estribo)}@{SeccionesDelLibro.Separacion(x)}")));
        Check("CADENAS: se leen sus secciones visibles con su ID, medidas, armado y estribos",
            seccionesCC.Count >= 7 && seccionesCC[0] is { Id: "K-1", T: 15, H: 15, N1: 5, Diam1: 3, Estribo: 2 }
            && SeccionesDelLibro.Separacion(seccionesCC[0]) == "7.5-20-7.5"
            && seccionesCC.Any(x => x.Id == "CC-1") && seccionesCC.Any(x => x.Id == "CI-1")
            && !seccionesCC.Any(x => x.Id == "K-7") && SeccionesDelLibro.ElementoDe("CC-1") == "CADENA DE CERRAMIENTO");

        var ocultasCC = infoCC.AreaDeImpresion.SelectMany(r => SeccionesDelLibro.FilasSinDatos(hojaCC, r)).ToList();
        var tablaCC = TablaDeHoja.Extraer(libroCC, hojaCC, infoCC.AreaDeImpresion[0], null, SeccionesDelLibro.FilasSinDatos(hojaCC, infoCC.AreaDeImpresion[0]));
        Console.WriteLine("        renglones que no salen: " + string.Join(",", ocultasCC));
        Check("CADENAS: en la memoria no salen los renglones sin datos (K-7 a K-11 y los vacíos), en las dos tablas",
            ocultasCC.Contains(21) && ocultasCC.Contains(25) && ocultasCC.Contains(30) && ocultasCC.Contains(44) && ocultasCC.Contains(57)
            && !ocultasCC.Contains(15) && !ocultasCC.Contains(26) && !ocultasCC.Contains(38) && !ocultasCC.Contains(49)
            && ocultasCC.Count == 2 * 10 && !tablaCC.FilasExcel.Contains(21) && tablaCC.FilasExcel.Contains(29)
            && !seccionesCC.Any(x => x.Id is "K-8" or "K-9" or "K-10" or "K-11"));
        var trabesH = LibroConFormato.Abrir(Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"));
        Check("CADENAS: las demás hojas no pierden renglones",
            trabesH.Hojas.All(i => trabesH.Hoja(i.Nombre) is not { } hh || TablaDeHoja.Rangos(trabesH, hh, null).All(r => SeccionesDelLibro.FilasSinDatos(hh, r).Count == 0)));

        // Los dibujos de Excel en la vista de la hoja: las formulas y el croquis de cadenas.
        var dibCC = ImagenesDeHoja.Leer(rutaCC).GetValueOrDefault("Cadenas y Castillos") ?? new List<ImagenDeHoja>();
        Console.WriteLine("        dibujos: " + string.Join(", ", dibCC.Select(d => $"{d.Nombre} ({d.Columna1},{d.Fila1})-({d.Columna2},{d.Fila2}){(d.EsForma ? " forma" : " imagen")}")));
        var tablaVista = TablaDeHoja.Extraer(libroCC, hojaCC, TablaDeHoja.Rangos(libroCC, hojaCC, null)[0]);
        var htmlDib = GeneradorHtml.Hoja(tablaVista, "cadenas", null, false, editable: true,
            dibujos: dibCC.Select(d => (d, "data:image/png;base64,AAAA")).ToList());
        Check("la vista de la hoja pone los dibujos de Excel donde están (fórmulas y croquis de cadenas)",
            dibCC.Count == 3 && dibCC.All(d => d.EsForma) && dibCC.Any(d => d.Nombre == "Group 35")
            && System.Text.RegularExpressions.Regex.Matches(htmlDib, "<img class=\"dib\"").Count == 3 && htmlDib.Contains("pointer-events:none"));
        var rutaModos = Path.Combine(carpeta, "MODOS DE VIBRACION.xlsm");
        var dibModos = ImagenesDeHoja.Leer(rutaModos).Values.SelectMany(x => x).ToList();
        Check("las gráficas de Excel también van en la vista (MODOS DE VIBRACION: GRAF_MODO, la dibuja Excel)",
            dibModos.Any(d => d.Nombre == "GRAF_MODO" && d.EsForma),
            string.Join(", ", dibModos.Select(d => d.Nombre + ":" + (d.Tipo ?? "forma"))));

        // Botones para agregar K, CC, CD, CI y quitar renglones en blanco: macros del libro (.xlsm),
        // fuera de lo que se imprime; la vista de CadLink los muestra con todo lo que se imprime.
        var botonesCC = BotonesMacro.Leer(rutaCC).GetValueOrDefault("Cadenas y Castillos") ?? new List<BotonMacro>();
        var vistaCC = TablaDeHoja.RangoDeVista(libroCC, hojaCC, botonesCC);
        using (var zcc = System.IO.Compression.ZipFile.OpenRead(rutaCC))
        {
            var tipos = new StreamReader(zcc.GetEntry("[Content_Types].xml")!.Open()).ReadToEnd();
            Check("CADENAS: botones Agregar K, CC, CD, CI y Quitar renglones en blanco, con sus macros en el libro",
                botonesCC.Select(b => b.Nombre).OrderBy(x => x).SequenceEqual(new[] { "AgregarCC", "AgregarCD", "AgregarCI", "AgregarK", "QuitarRenglonesEnBlanco" })
                && botonesCC.All(b => b.Columna1 >= 16) && zcc.GetEntry("xl/vbaProject.bin") is { Length: > 1000 }
                && tipos.Contains("macroEnabled.main+xml"), string.Join(", ", botonesCC.Select(b => b.Texto)));
        }
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "prueba-memorias", "hoja-cadenas.html"),
            GeneradorHtml.Hoja(TablaDeHoja.Extraer(libroCC, hojaCC, vistaCC ?? default), "cadenas", null, false, editable: true, botones: botonesCC), Encoding.UTF8);
        Check("CADENAS: la vista de la hoja muestra las dos tablas, los botones y la tabla de varillas",
            vistaCC is { Fila1: 2, Columna1: 2, Columna2: 21 } v && v.Fila2 >= 57, vistaCC?.ToString() ?? "");

        // MUROS: cada tabla en bloques que caben a lo ancho de la hoja, con la columna del muro y
        // los encabezados repetidos; sin los muros que no existen; MC solo con los de concreto.
        var rutaMuros = Path.Combine(carpeta, "Rev. Muros.Mampo.xlsm");
        var muros = LibroConFormato.Abrir(rutaMuros);
        var infoCS = muros.Info("CS-PB")!;
        Check("MUROS: CS-PB en 3 bloques con la columna A y los renglones 4 a 8 repetidos",
            infoCS.AreaDeImpresion.Count == 3 && infoCS.ColumnasDeTitulo == (1, 1) && infoCS.FilasDeTitulo == (4, 8));
        var htmlMuros = new StringBuilder();
        var anchosMuros = new List<string>();
        var todoCabe = true;
        foreach (var nombre in new[] { "MPB", "CV-PB", "CS-PB", "FC-PB", "MC-PB", "AP-PB", "ENTREPISO", "RESUMEN" })
        {
            var hm = muros.Hoja(nombre)!;
            foreach (var pz in TablaDeHoja.Piezas(muros, hm, null, null, EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt))
            {
                var t = TablaDeHoja.Extraer(muros, hm, pz.Rango, null, pz.FilasFuera.ToList(), pz.ColumnasFuera.ToList());
                anchosMuros.Add($"{nombre} {pz.Rango} {t.AnchoTotalPt:0}pt {t.Filas.Count}r");
                todoCabe &= t.AnchoTotalPt <= EscalaTabla.AnchoUtilCartaPt * 1.06 && t.ColumnasExcel[0] == 1;
                htmlMuros.Append("<h3>").Append(nombre).Append(' ').Append(pz.Rango).Append("</h3>")
                    .Append(GeneradorHtml.Hoja(t, nombre, null, false));
            }
        }
        Console.WriteLine("        " + string.Join("\n        ", anchosMuros));
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "prueba-memorias", "muros-piezas.html"), htmlMuros.ToString(), Encoding.UTF8);
        Check("MUROS: todos los bloques caben a lo ancho de la hoja carta y empiezan con la columna del muro", todoCabe);
        var hojaCSm = muros.Hoja("CS-PB")!;
        var piezasCS = TablaDeHoja.Piezas(muros, hojaCSm, null, null, EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt);
        string Tm(HojaConFormato h, int f, int c) => h.Celdas.TryGetValue((f, c), out var x) ? Convert.ToString(x.Valor, System.Globalization.CultureInfo.InvariantCulture) ?? "" : "";
        Check("MUROS: en la memoria no salen los renglones de muros que no existen",
            piezasCS.All(pz => Enumerable.Range(pz.Rango.Fila1, pz.Rango.Filas)
                .Where(f => !pz.FilasFuera.Contains(f) && !hojaCSm.FilasOcultas.Contains(f) && f >= 10 && f != 211)
                .All(f => Tm(hojaCSm, f, 1).Length > 0)) && piezasCS[0].FilasFuera.Count > 100);
        var hojaMC = muros.Hoja("MC-PB")!;
        var piezasMC = TablaDeHoja.Piezas(muros, hojaMC, null, null, EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt);
        Check("MUROS: muros de concreto hasta DECISIÓN (BF), solo con los muros de concreto",
            piezasMC.Count >= 3 && piezasMC.Max(x => x.Rango.Columna2) == 58 && piezasMC.All(x => x.Rango.Fila2 <= 411)
            && piezasMC.All(pz => Enumerable.Range(pz.Rango.Fila1, pz.Rango.Filas)
                .Where(f => !pz.FilasFuera.Contains(f) && !hojaMC.FilasOcultas.Contains(f) && f >= 10 && f != 211)
                .All(f => Tm(hojaMC, f, 5) == "CONCRETO")),
            string.Join(" ", piezasMC.Select(x => x.Rango)));
        var chicas = TablaDeHoja.Piezas(muros, hojaCSm, null, null, EscalaTabla.AnchoUtilCartaPt, 200);
        Check("MUROS: una tabla más alta que la hoja se parte y cada pedazo lleva los encabezados",
            chicas.Count > piezasCS.Count && chicas.All(pz => Enumerable.Range(4, 5).All(f => pz.Rango.Contiene(f, 1) && !pz.FilasFuera.Contains(f))),
            $"{piezasCS.Count} pedazos a 590 pt, {chicas.Count} a 200 pt: " + string.Join(" ", chicas.Take(12).Select(x => x.Rango + "-" + x.FilasFuera.Count)));
        var datosM = muros.Hoja("DATOS")!;
        Check("MUROS: DATOS E69 elige el refuerzo horizontal que sale (malla / varillas en juntas / ambos)",
            Tm(datosM, 69, 5) == "MALLA ELECTROSOLDADA" && datosM.Celdas[(70, 5)].EsFormula);
        Check("MUROS: NO CONFINADO con f = 1 y sin refuerzo horizontal («NO APLICA») en cortante",
            System.Text.RegularExpressions.Regex.IsMatch(Encoding.UTF8.GetString(LeerParte(rutaMuros, "xl/worksheets/sheet26.xml")),
                "\\$E10=&quot;NO CONFINADO&quot;\\),1,|\\$E10=\"NO CONFINADO\"\\),1,")
            && Encoding.UTF8.GetString(LeerParte(rutaMuros, "xl/worksheets/sheet26.xml")).Contains("NO APLICA"));
        Check("MUROS: la macro que acomoda la memoria va en el libro",
            Encoding.Latin1.GetString(LeerParte(rutaMuros, "xl/vbaProject.bin")).Contains("Module=CadLinkMemoria"));

        // SISMO MDOC 2015: espectros a ETABS/SAP, correcciones y la hoja de tipos de estructura.
        var rutaSis = Path.Combine(carpeta, "1. ANALISIS SISMICO DINAMICO.xlsm");
        var sis = LibroConFormato.Abrir(rutaSis);
        var espectros = EspectrosDelLibro.Leer(sis);
        Console.WriteLine("        espectros: " + string.Join(", ", espectros.Select(e => $"{e.Nombre} {e.Periodos.Length} pts T máx {e.Periodos[^1]:0.##} Sa(0) {e.Ordenadas[0]:0.####}")));
        Check("SISMO: trae los tres espectros (SX, SY, SERVICIO) con sus 1001 puntos de 0 a 10 s",
            EspectrosDelLibro.TieneEspectros(sis) && espectros.Count == 3 && espectros.All(e => e.Periodos.Length == 1001 && Math.Abs(e.Periodos[^1] - 10) < 0.01));
        var txtSx = EspectrosDelLibro.Texto(espectros.First(e => e.Archivo == "SX"));
        Check("SISMO: el archivo de texto va como el de la macro (periodo, tabulador, ordenada)",
            txtSx.StartsWith("0\t") && txtSx.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length == 1001);
        string Fs(string hoja, string celdaRef)
        {
            using var z = ZipFile.OpenRead(rutaSis);
            var wbx = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open()).ReadToEnd();
            var relx = new StreamReader(z.GetEntry("xl/_rels/workbook.xml.rels")!.Open()).ReadToEnd();
            var rid = System.Text.RegularExpressions.Regex.Match(wbx, "<sheet name=\"" + System.Text.RegularExpressions.Regex.Escape(hoja) + "\"[^>]*r:id=\"([^\"]+)\"").Groups[1].Value;
            var dest = System.Text.RegularExpressions.Regex.Match(relx, "Id=\"" + rid + "\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
            var hx = new StreamReader(z.GetEntry("xl/" + dest)!.Open()).ReadToEnd();
            return System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(hx, "<c r=\"" + celdaRef + "\"[^>]*><f>(.*?)</f>").Groups[1].Value);
        }
        Check("SISMO: Fsit zona B terreno III con 0.3 (tabla 1.9) y FIE de la tabla 1.4",
            Fs("ESPECTRO (ER) MOC 2015", "AN52").Contains("3-0.3*") && Fs("ESPECTRO (ER) MOC 2015", "C11").Contains("1.75"));
        Check("SISMO: α y el tope de ρ salen de IRREGULARIDADES",
            Fs("ESPECTRO (ER) MOC 2015", "Q10").Contains("Factor correctivo") && Fs("ESPECTRO (ER) MOC 2015", "Q8").Contains("$AK$12"));
        Check("SISMO: cortante basal mínimo con la ordenada elástica y Q'(Te0), R(Te0)",
            Fs("CORTANTE BASAL X", "C57").Contains(",15)") && Fs("CORTANTE BASAL X", "C45").Contains(",6)") && Fs("CORTANTE BASAL Y", "C45").Contains(",7)")
            && Fs("CORTANTE BASAL X", "C69").Contains("!P19"));
        Check("SISMO: hoja TIPOS DE ESTRUCTURA con las secciones 3.3 a 3.15",
            sis.Hoja("TIPOS DE ESTRUCTURA") is { } hojaTipos && Enumerable.Range(3, 13).All(k => hojaTipos.Celdas.Values.Any(c => c.Valor is string t && t.StartsWith($"3.{k} "))));
        var botonesSis = BotonesMacro.Leer(rutaSis).Values.SelectMany(x => x).Select(b => b.Nombre).ToList();
        Check("SISMO: ningún botón llama a una macro que no existe o ambigua",
            !botonesSis.Contains("Importar_ETABS_Todo") && botonesSis.Contains("Módulo1.Macro1") && !botonesSis.Contains("Macro1"),
            string.Join(", ", botonesSis.Distinct()));

        // Al agregar el libro de sismo, sus hojas llenan 2.3.1 a 2.3.7 como en la memoria modelo.
        var memSis = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "PRUEBA" });
        var entradaSis = CatalogoMemoria.Buscar("regularidad")!;
        EditorMemoria.AgregarHoja(memSis, entradaSis, "hojas/1. ANALISIS SISMICO DINAMICO.xlsm",
            CatalogoMemoria.HojasPropuestas(entradaSis, sis.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), entradaSis.Titulo, entradaSis.Capitulo);
        string HojasDeM(ProyectoMemoria m, string lugar) => string.Join("+", m.Secciones.First(x => x.Plantilla == lugar).Fuente?.Hojas
            .Select(h => h.Nombre.Trim() + (h.Grafico is null ? "" : "#" + h.Grafico) + (h.Rango is null ? "" : "|" + h.Rango)) ?? Array.Empty<string>());
        string HojasDe(string lugar) => HojasDeM(memSis, lugar);
        Console.WriteLine("        2.3: " + string.Join("  ", new[] { "regularidad", "espectro", "modos", "cortante-basal", "torsion", "desplazamientos-els", "desplazamientos-colapso" }.Select(l => l + "=" + HojasDe(l))));
        Check("SISMO: en Word va como el modelo, cada hoja en su subsección 2.3.1 a 2.3.7",
            HojasDe("regularidad") == "IRREGULARIDADES"
            && HojasDe("espectro") == "ESPECTRO (ER) MOC 2015+ESPECTRO (ER) MOC 2015#Gráfico 2+ESPECTRO (EPR) MOC 2015+ESPECTRO (EPR) MOC 2015#Gráfico 1"
            && HojasDe("modos") == ""
            && HojasDe("cortante-basal") == "CORTANTE BASAL X+CORTANTE BASAL Y" && HojasDe("torsion") == "MOMENTOS TORSIONANTES DINAMICO"
            && HojasDe("desplazamientos-els") == "DESPLAZAMIENTOS HORIZONTALES|B1:J35"
            && HojasDe("desplazamientos-colapso") == "DESPLAZAMIENTOS HORIZONTALES|B36:K69"
            && memSis.Secciones.First(x => x.Plantilla == "regularidad").Titulo == "CONDICIONES DE REGULARIDAD"
            && !memSis.Secciones.Any(x => x.Titulo.Contains("MDOC CFE 2015")));

        // Lo que mide un pedazo puesto al ancho de la hoja carta, y si cabe en una pagina.
        double AltoAlAncho(HojaConFormato h, PiezaDeHoja pz)
        {
            var ancho = Enumerable.Range(pz.Rango.Columna1, pz.Rango.Columnas).Where(c => !h.ColumnasOcultas.Contains(c) && !pz.ColumnasFuera.Contains(c))
                .Sum(c => TablaDeHoja.AnchoEnPuntos(h.AnchoColumna(c)));
            var alto = Enumerable.Range(pz.Rango.Fila1, pz.Rango.Filas).Where(f => !h.FilasOcultas.Contains(f) && !pz.FilasFuera.Contains(f)).Sum(h.AltoFila);
            return alto * EscalaTabla.AnchoUtilCartaPt / ancho;
        }
        bool CabeEnPagina(HojaConFormato h, PiezaDeHoja pz) => AltoAlAncho(h, pz) <= ArmadorMemoria.AltoUtilPt * TablaDeHoja.Holgura + 0.5;
        bool CortaCombinada(HojaConFormato h, PiezaDeHoja pz) => h.Combinadas.Any(cb => cb.Fila2 > cb.Fila1 && cb.Fila1 < pz.Rango.Fila1
            && pz.Rango.Fila1 <= cb.Fila2 && cb.Columna2 >= pz.Rango.Columna1 && cb.Columna1 <= pz.Rango.Columna2);
        string Medidas(HojaConFormato h, IEnumerable<PiezaDeHoja> pzs) => string.Join(" ", pzs.Select(x => $"{x.Rango} {AltoAlAncho(h, x):0}pt"));
        List<PiezaDeHoja> PiezasDe(LibroConFormato l, string hoja, string? rango = null, bool soloConValores = false, string? fin = null) =>
            TablaDeHoja.Piezas(l, l.Hoja(hoja)!, rango, null, EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt, soloConValores, fin);

        var hojaEsp = sis.Hoja("ESPECTRO (ER) MOC 2015")!;
        var hojaIrr = sis.Hoja("IRREGULARIDADES")!;
        var piezasEsp = PiezasDe(sis, "ESPECTRO (ER) MOC 2015");
        var finIrr = CatalogoMemoria.FinDeHoja(Path.GetFileName(rutaSis), "IRREGULARIDADES");
        var piezasIrr = PiezasDe(sis, "IRREGULARIDADES", fin: finIrr);
        var filaTrazabilidad = Enumerable.Range(1, 200).FirstOrDefault(f => Tm(hojaIrr, f, 2) == "TRAZABILIDAD DE LOS DATOS");
        Check("SISMO: el espectro sale con su tabla hasta 5 s, al ancho de la hoja, en páginas con el encabezado repetido y sin el área de las gráficas",
            piezasEsp.Count >= 3 && piezasEsp[0].Rango.Fila1 == 1 && piezasEsp[^1].Rango.Fila2 == 519
            && piezasEsp.Skip(1).All(x => x.Rango.Fila1 == 18 && !x.FilasFuera.Contains(18))
            && piezasEsp.All(x => x.Rango.Columna1 == 1 && x.Rango.Columna2 == 20 && CabeEnPagina(hojaEsp, x)),
            Medidas(hojaEsp, piezasEsp));
        Check("SISMO: IRREGULARIDADES hasta CUMPLE (sin los datos auxiliares ni la trazabilidad), en 2 o 3 páginas al ancho de la hoja, cortada entre una condición y otra",
            finIrr == "TRAZABILIDAD DE LOS DATOS" && filaTrazabilidad > 50
            && piezasIrr.Count is >= 2 and <= 3 && piezasIrr.All(x => CabeEnPagina(hojaIrr, x) && !CortaCombinada(hojaIrr, x) && x.Rango.Columna2 == 7)
            && piezasIrr[0].Rango.Fila1 == 1 && piezasIrr[^1].Rango.Fila2 < filaTrazabilidad
            && Tm(hojaIrr, piezasIrr[^1].Rango.Fila2, 2).StartsWith("Factor correctivo")
            && piezasIrr.Zip(piezasIrr.Skip(1)).All(par => par.Second.Rango.Fila1 == par.First.Rango.Fila2 + 1),
            Medidas(hojaIrr, piezasIrr) + $" · trazabilidad en {filaTrazabilidad}");

        // Del espectro sale solo la primera grafica: ER «Gráfico 2» (no «Gráfico 12», ER contra
        // EPR) y EPR «Gráfico 1»; la captura azul de PRODISIS («Imagen 10») no.
        var dibEr = hojaEsp.Dibujos;
        var dibEpr = sis.Hoja("ESPECTRO (EPR) MOC 2015 ")!.Dibujos;
        Check("SISMO: del espectro va solo la primera gráfica (ER «Gráfico 2», EPR «Gráfico 1»), sin la de ER contra EPR ni la captura de PRODISIS",
            dibEr.Any(d => d.EsGrafica && d.Nombre == "Gráfico 2" && d.Celdas.Columna1 == 21) && dibEr.Any(d => d.EsGrafica && d.Nombre == "Gráfico 12")
            && dibEpr.Any(d => d.EsGrafica && d.Nombre == "Gráfico 1") && dibEr.Any(d => !d.EsGrafica && d.Nombre == "Imagen 10")
            && memSis.Secciones.First(x => x.Plantilla == "espectro").Fuente!.Hojas.Where(h => h.Grafico is not null).Select(h => h.Grafico!)
                .SequenceEqual(new[] { "Gráfico 2", "Gráfico 1" }),
            string.Join(", ", dibEr.Select(d => $"{d.Nombre} {d.Celdas}")));

        Check("SISMO: sale el espectro elegido en CORTANTE BASAL X (M8 = ER o EPR)",
            ArmadorMemoria.Cumple(sis, "'CORTANTE BASAL X'!M8=ER") && !ArmadorMemoria.Cumple(sis, "'CORTANTE BASAL X'!M8=EPR"));
        var hojaCb = sis.Hoja("CORTANTE BASAL X")!;
        var hojaTor = sis.Hoja("MOMENTOS TORSIONANTES DINAMICO")!;
        var piezasCb = PiezasDe(sis, "CORTANTE BASAL X");
        var piezasTor = PiezasDe(sis, "MOMENTOS TORSIONANTES DINAMICO");
        var grafCb = hojaCb.Dibujos.First(d => d.EsGrafica);
        Check("SISMO: cortante basal hasta la columna I, una página hasta donde acaba la gráfica y lo demás en otra",
            piezasCb.Count == 2 && piezasCb.All(x => x.Rango.Columna2 == 9 && CabeEnPagina(hojaCb, x)) && piezasCb[0].Rango.Fila1 == 1
            && piezasCb[0].Rango.Fila2 == grafCb.Celdas.Fila2 && piezasCb[1].Rango.Fila1 == grafCb.Celdas.Fila2 + 1,
            Medidas(hojaCb, piezasCb) + $" · gráfica {grafCb.Celdas}");
        var formulaMo = hojaTor.Dibujos.FirstOrDefault(d => d.Nombre == "CuadroTexto 3");
        Check("SISMO: momentos torsionantes con toda la hoja, en las páginas que hagan falta, cortada entre un apartado y otro (con la fórmula de Mo)",
            piezasTor.Count == 2 && piezasTor[0].Rango.Fila1 == 1 && Tm(hojaTor, piezasTor[1].Rango.Fila1, 1).StartsWith("EXCENTRICIDAD ACCIDENTAL NEGATIVA")
            && formulaMo is not null && piezasTor[^1].Rango.Fila2 >= formulaMo.Celdas.Fila2
            && piezasTor.All(x => x.Rango.Columna2 == 12 && CabeEnPagina(hojaTor, x)),
            Medidas(hojaTor, piezasTor) + $" · fórmula {formulaMo?.Celdas}");
        var hojaDes = sis.Hoja("DESPLAZAMIENTOS HORIZONTALES")!;
        var desEls = PiezasDe(sis, "DESPLAZAMIENTOS HORIZONTALES", "B1:J35");
        var desCol = PiezasDe(sis, "DESPLAZAMIENTOS HORIZONTALES", "B36:K69");
        Check("SISMO: desplazamientos solo con sus tablas de derivas (hasta «¿CUMPLE?»), una página cada una",
            desEls.Count == 1 && desCol.Count == 1 && Tm(hojaDes, 7, 10) == "¿CUMPLE?" && Tm(hojaDes, 42, 11) == "¿CUMPLE?"
            && CabeEnPagina(hojaDes, desEls[0]) && CabeEnPagina(hojaDes, desCol[0]),
            Medidas(hojaDes, desEls.Concat(desCol)));

        // Un libro de sismo copiado a una memoria con una version anterior (areas viejas): en la
        // memoria sale con las de ahora; un area que puso el usuario se respeta.
        var sisViejo = LibroConFormato.Abrir(rutaSis);
        RangoCeldas Rg(string t) => RangoCeldas.TryParse(t, out var r) ? r : default;
        sisViejo.CambiarAreaDeImpresion("ESPECTRO (ER) MOC 2015", new[] { Rg("A1:T519"), Rg("U14:AH70") }, (18, 18));
        sisViejo.CambiarAreaDeImpresion("CORTANTE BASAL X", new[] { Rg("A1:I80") }, null);
        sisViejo.CambiarAreaDeImpresion("MOMENTOS TORSIONANTES DINAMICO", new[] { Rg("A61:L88") }, null);
        sisViejo.CambiarAreaDeImpresion("IRREGULARIDADES", new[] { Rg("B1:I120") }, null);
        sisViejo.CambiarAreaDeImpresion("CORTANTE BASAL Y", new[] { Rg("A1:I60") }, null);
        var espViejo = PiezasDe(sisViejo, "ESPECTRO (ER) MOC 2015");
        var espViejoSinGraficas = PiezasDe(sisViejo, "ESPECTRO (ER) MOC 2015", null, soloConValores: true);
        var cbViejo = PiezasDe(sisViejo, "CORTANTE BASAL X");
        CatalogoMemoria.PonerAreasNuevas(sisViejo, "1. ANALISIS SISMICO DINAMICO (2).xlsm");
        string Areas(LibroConFormato l, string h) => string.Join(",", l.Info(h)!.AreaDeImpresion);
        Check("un libro de sismo copiado antes sale con las áreas de ahora (sin la captura de PRODISIS, momentos completos); un área puesta por el usuario se respeta",
            Areas(sisViejo, "ESPECTRO (ER) MOC 2015") == "A1:T519" && sisViejo.Info("ESPECTRO (ER) MOC 2015")!.FilasDeTitulo == (18, 18)
            && Areas(sisViejo, "CORTANTE BASAL X") == "A1:I42,A43:I80" && Areas(sisViejo, "MOMENTOS TORSIONANTES DINAMICO") == "A1:L89"
            && Areas(sisViejo, "IRREGULARIDADES") == "B1:G120" && Areas(sisViejo, "CORTANTE BASAL Y") == "A1:I60",
            $"{Areas(sisViejo, "ESPECTRO (ER) MOC 2015")} · {Areas(sisViejo, "CORTANTE BASAL X")} · {Areas(sisViejo, "MOMENTOS TORSIONANTES DINAMICO")}");
        Check("con el área vieja del cortante (A1:I80) también se corta donde acaba la gráfica; con las gráficas aparte, el área de solo gráficas no sale",
            cbViejo.Select(x => x.Rango.ToString()).SequenceEqual(piezasCb.Select(x => x.Rango.ToString()))
            && espViejo.Any(x => x.Rango.Columna1 == 21) && !espViejoSinGraficas.Any(x => x.Rango.Columna1 == 21),
            string.Join(" ", cbViejo.Select(x => x.Rango)) + " · " + string.Join(" ", espViejo.Where(x => x.Rango.Columna1 > 1).Select(x => x.Rango)));

        // Una memoria hecha antes: sin la grafica del espectro y con los desplazamientos hasta la O.
        var memVieja = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "VIEJA" });
        EditorMemoria.AgregarHoja(memVieja, entradaSis, "hojas/1. ANALISIS SISMICO DINAMICO.xlsm",
            CatalogoMemoria.HojasPropuestas(entradaSis, sis.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()), entradaSis.Titulo, entradaSis.Capitulo);
        foreach (var sv in memVieja.Secciones.Where(x => x.Fuente is not null))
        {
            sv.Fuente!.Hojas.RemoveAll(h => h.Grafico is not null);
            sv.Fuente.Hojas.ForEach(h => h.Rango = h.Rango switch { "B1:J35" => "A1:O35", "B36:K69" => "A36:O97", var r => r });
        }
        var hojasViejas = HojasDeM(memVieja, "espectro") + " " + HojasDeM(memVieja, "desplazamientos-els");
        var cambio1 = EditorMemoria.ActualizarDelCatalogo(memVieja);
        var cambio2 = EditorMemoria.ActualizarDelCatalogo(memVieja);
        memVieja.Secciones.First(x => x.Plantilla == "desplazamientos-colapso").Fuente!.Hojas[0].Rango = "B36:K50";
        var cambio3 = EditorMemoria.ActualizarDelCatalogo(memVieja);
        Check("una memoria hecha antes se pone al día al abrirla (la gráfica del espectro tras su tabla, desplazamientos sin la columna O), una sola vez y sin tocar lo del usuario",
            cambio1 && !cambio2 && !cambio3 && HojasDeM(memVieja, "espectro") == HojasDe("espectro")
            && HojasDeM(memVieja, "desplazamientos-els") == HojasDe("desplazamientos-els")
            && HojasDeM(memVieja, "desplazamientos-colapso") == "DESPLAZAMIENTOS HORIZONTALES|B36:K50",
            hojasViejas + " → " + HojasDeM(memVieja, "espectro"));

        Check("las imágenes ocultan por bloques seguidos (una llamada a Excel por bloque, no por renglón)",
            PedidoDeImagen.Bloques(new[] { 5, 6, 7, 9, 10, 20 }).SequenceEqual(new[] { (5, 7), (9, 10), (20, 20) }));

        // Modos: en la memoria solo la tabla de resultados (antes toda la hoja, A1:O192).
        var modos = LibroConFormato.Abrir(rutaModos);
        var infoModos = modos.Info("MODOS")!;
        var hojaModos = modos.Hoja("MODOS")!;
        var piezasModos = PiezasDe(modos, "MODOS");
        Check("MODOS: en la memoria solo la tabla de resultados, al ancho de la hoja y partida en páginas con su encabezado en cada una",
            infoModos.AreaDeImpresion.Count == 1 && infoModos.AreaDeImpresion[0].ToString() == "C25:N129" && infoModos.FilasDeTitulo == (28, 29)
            && Tm(hojaModos, 25, 3) == "RESULTADOS DEL ANÁLISIS MODAL" && Tm(hojaModos, 28, 4) == "Modo"
            && piezasModos.Count >= 2 && piezasModos[0].Rango.Fila1 == 25 && piezasModos[^1].Rango.Fila2 <= 129
            && piezasModos.Skip(1).All(x => x.Rango.Fila1 == 28 && !x.FilasFuera.Contains(28))
            && piezasModos.All(x => x.Rango.Columna1 == 3 && x.Rango.Columna2 == 14 && CabeEnPagina(hojaModos, x)),
            Medidas(hojaModos, piezasModos));
        var modosViejo = LibroConFormato.Abrir(rutaModos);
        modosViejo.CambiarAreaDeImpresion("MODOS", new[] { Rg("A1:O192") }, null);
        CatalogoMemoria.PonerAreasNuevas(modosViejo, "MODOS DE VIBRACION.xlsm");
        Check("MODOS: un libro copiado antes (toda la hoja) sale solo con la tabla",
            Areas(modosViejo, "MODOS") == "C25:N129" && modosViejo.Info("MODOS")!.FilasDeTitulo == (28, 29));

        // Trabes: las dos hojas estan marcadas «visible» explicitamente.
        var trabes = LibroConFormato.Abrir(Path.Combine(carpeta, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"));
        Check("TRABE no se toma por oculta", trabes.Info("TRABE") is { Oculta: false });
    }

    // ------------------------------------------------------------------ 3

    private static void Memoria(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "Casa de prueba");
        Directory.CreateDirectory(carpeta);

        var p = EditorMemoria.Nueva(new DatosMemoria
        {
            Proyecto = "CASA HABITACIÓN DE PRUEBA",
            Ubicacion = "OAXACA DE JUÁREZ, OAXACA",
            Propietario = "C. PROPIETARIO & ASOCIADOS <S.A.>",
            Calculo = "ING. ROLANDO ORTIZ RAMOS",
            Cedula = "1718634",
            Ciudad = "Oaxaca de Juárez, Oax.",
            Solicitante = "la Arq. Amelia García López",
        });

        // La memoria modelo de la empresa con sus 13 libros (los nuevos de las NTC 2023 van aparte, en
        // MemoriaConLibrosNuevos: aqui se revisa la numeracion de la memoria modelo, 4.4 viga de acero...).
        foreach (var entrada in LibrosDeLaEmpresa())
        {
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
            var hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
            EditorMemoria.AgregarHoja(p, entrada, rel, hojas.Take(2));
        }

        Check("las hojas se copian a la carpeta «hojas»",
            Directory.GetFiles(Path.Combine(carpeta, ArchivoMemoria.CarpetaHojas)).Length == 13);

        var rel2 = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"), carpeta);
        Check("una segunda copia no pisa la primera", rel2.EndsWith("(2).xlsm"), rel2);
        File.Delete(ArchivoMemoria.Absoluta(carpeta, rel2));

        // Una figura en las plantas arquitectonicas.
        Directory.CreateDirectory(Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes));
        var png = Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes, "planta baja.png");
        File.WriteAllBytes(png, Png(400, 250));
        var plantas = p.Secciones.First(s => s.Titulo == "PLANTAS ARQUITECTÓNICAS");
        plantas.Imagenes.Add(new ImagenMemoria { Archivo = ArchivoMemoria.Relativa(carpeta, png), Pie = "PLANTA ARQUITECTÓNICA BAJA" });
        var modelo = Path.Combine(carpeta, ArchivoMemoria.CarpetaImagenes, "modelo 3d.png");
        var real = Path.Combine(Path.GetTempPath(), "portada.png");
        File.WriteAllBytes(modelo, File.Exists(real) ? File.ReadAllBytes(real) : Png(330, 344));
        p.Datos.ImagenPortada = ArchivoMemoria.Relativa(carpeta, modelo);

        // Una seccion que apunta a un libro que no existe da aviso, no error.
        EditorMemoria.Insertar(p, "elementos", new SeccionMemoria
        {
            Titulo = "SECCIÓN CON LIBRO FALTANTE",
            Fuente = new FuenteExcel { Archivo = @"hojas\no existe.xlsx", Hojas = { new HojaIncluida { Nombre = "X" } } },
        });

        var numeros = EditorMemoria.NumerarVisibles(p);
        var titulos = EditorMemoria.Visibles(p).Select(s => $"{numeros[s]} {s.Titulo}").ToList();
        Console.WriteLine("        " + string.Join("\n        ", titulos));

        Check("1. CONSIDERACIONES DE PROYECTO", titulos[0] == "1 CONSIDERACIONES DE PROYECTO");
        Check("el análisis de cargas llena su lugar 1.3", titulos.Contains("1.3 ANÁLISIS DE CARGAS"));
        Check("lo común (1.1 a 2.2.1) sale siempre", new[] { "1.2 PLANTAS ARQUITECTÓNICAS", "2.1 DATOS DE ENTRADA", "2.1.1 RENDERIZADO Y MODELO EN 3D",
            "2.1.2 ESTADOS DE CARGA Y COMBINACIONES", "2.2 DATOS DE SALIDA", "2.2.1 IDENTIFICACIÓN DE ELEMENTOS" }.All(titulos.Contains));
        var armado0 = new ArmadorMemoria(carpeta).Armar(p);
        Check("2.1 va arriba de 2.1.1 en la misma hoja, y 2.1.2 en hoja propia, como la memoria modelo",
            armado0.Cuerpo.OfType<BloqueTitulo>().FirstOrDefault(t => t.Numero == "2.1.1") is { PegadoAlPadre: true }
            && armado0.Cuerpo.OfType<BloqueTitulo>().FirstOrDefault(t => t.Numero == "2.1.2") is { PegadoAlPadre: false, Rotulo: "2.1 DATOS DE ENTRADA" });
        Check("los modos llenan su lugar dentro del análisis sísmico (2.3.3)",
            titulos.Contains("2.3 ANÁLISIS SÍSMICO DINÁMICO MODAL-ESPECTRAL") && titulos.Contains("2.3.3 MODOS DE VIBRAR DE LA ESTRUCTURA"));
        Check("la memoria nueva ya no trae lugares sobrantes (viento, placa base, contratrabes)",
            !titulos.Any(t => t.Contains("VIENTO")
                              || t.Contains("CONTRATRABES")));
        Check("las losas abren el capítulo 3", titulos.Contains("3 SISTEMA DE PISO") && titulos.Contains("3.1 DISEÑO DE LOSA MACIZA DE CONCRETO"));
        Check("el libro de acero lleva su viga y su placa base",
            titulos.Contains("4.4 DISEÑO DE VIGA DE ACERO")
            && p.Secciones.First(x => x.Plantilla == "acero").Fuente!.Hojas.Any(h => h.Nombre == "PLACA BASE"));
        Check("el análisis sísmico sale completo y las portadas 3, 4 y 5 salen siempre",
            new[] { "2.3.4 REVISIÓN CORTANTE BASAL", "2.3.7 DESPLAZAMIENTOS (PREVENCIÓN COLAPSO)" }.All(titulos.Contains)
            && EditorMemoria.Nueva().Secciones.Where(x => x.Plantilla is "cap:piso" or "cap:elementos" or "cap:cimentacion").All(x => x.Siempre));
        Check("la zapata corrida es la 5.2", titulos.Contains("5.2 DISEÑO DE ZAPATA CORRIDA"));
        Check("especificaciones al final", titulos[^1] == "6 ESPECIFICACIONES");

        // «Nunca»: una seccion no sale y las demas se recorren.
        var cortante = p.Secciones.First(s => s.Plantilla == "cortante-basal");
        cortante.Incluir = false;
        var sinCortante = EditorMemoria.NumerarVisibles(p);
        Check("«Sale: Nunca» quita la sección y las demás se recorren (torsión pasa a 2.3.4)",
            !sinCortante.ContainsKey(cortante) && sinCortante[p.Secciones.First(x => x.Plantilla == "torsion")] == "2.3.4");
        cortante.Incluir = true;

        // Una segunda trabe va justo despues de la primera, en su misma seccion (4.2): ya no es una 4.3 (ver [19]).
        var otraTrabe = EditorMemoria.AgregarHoja(p, CatalogoMemoria.Buscar("trabes"), @"hojas\TRABES (2).xlsm", new[] { "TRABE" }, "DISEÑO DE TRABES DE CONCRETO (EJE B)");
        var nt = EditorMemoria.NumerarVisibles(p);
        Check("una segunda trabe queda junto a la primera, en su misma sección (4.2)",
            nt[otraTrabe] == "4.2" && p.Secciones.IndexOf(otraTrabe) == p.Secciones.FindIndex(x => x.Plantilla == "trabes") + 1, nt[otraTrabe]);
        p.Secciones.Remove(otraTrabe);

        var armador = new ArmadorMemoria(carpeta);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var doc = armador.Armar(p);
        var primera = reloj.ElapsedMilliseconds;
        reloj.Restart();
        doc = armador.Armar(p);
        var segunda = reloj.ElapsedMilliseconds;
        Check($"armar la memoria ({primera} ms; con la caché {segunda} ms)", segunda < primera || segunda < 300);

        var tablas = doc.Cuerpo.OfType<BloqueTabla>().ToList();
        Check($"salen {tablas.Count} tablas de Excel", tablas.Count >= 9);
        Check("el libro faltante da un aviso", doc.Avisos.Any(a => a.Contains("no existe.xlsx")), string.Join(" | ", doc.Avisos));
        Check("al agregar una hoja no se pone texto: solo los cálculos",
            p.Secciones.Where(x => x.Fuente is not null && x.Plantilla is not null).All(x => x.Texto.Length == 0));
        // Ronda 26: las hojas del indice llevan la clase «indice» (su barra azul).
        Check("el índice de figuras va en su propia hoja, como en la memoria",
            System.Text.RegularExpressions.Regex.IsMatch(GeneradorHtml.Escribir(doc), "</div>\\s*<div class=\"pagina(?: indice)?\">.{0,4000}class=\"tit-figuras\">ÍNDICE DE FIGURAS", System.Text.RegularExpressions.RegexOptions.Singleline));
        Check("la vista previa no lleva el renglón con el nombre del Excel", !GeneradorHtml.Escribir(doc).Contains("class=\"origen\""));
        var vieja = ArchivoMemoria.Copiar(p);
        var zc = vieja.Secciones.First(x => x.Plantilla == "zapata-corrida");
        zc.Texto = CatalogoMemoria.Buscar("zapata-corrida")!.Texto;
        Check("en una memoria anterior se quita el texto que se ponía solo",
            EditorMemoria.QuitarTextosAutomaticos(vieja) && zc.Texto.Length == 0);
        Check("un libro sin resultados guardados (TRABES) sale completo: los calcula CadLink (ya no pide abrirlo en Excel)",
            !doc.Avisos.Any(a => a.Contains("TRABE") && a.Contains("sin resultado")), string.Join(" | ", doc.Avisos));
        Check("los campos se sustituyen en la introducción",
            doc.Cuerpo.OfType<BloqueParrafo>().Any(b => b.Texto.Contains("PROYECTO DE CASA HABITACIÓN DE PRUEBA LOCALIZADO EN OAXACA DE JUÁREZ")));
        // Ademas de la imagen, la hoja TRABE lleva el armado de su trabe como figura de su capitulo (seccion [20]), y la hoja MODOS
        // los modos 1, 2 y 3 deformados en 3D en 2.3.3 (seccion [31]).
        // Y la hoja DESPLAZAMIENTOS HORIZONTALES, como se mueve el edificio en servicio y en colapso, X y Y (seccion [33]).
        Check("la figura se numera 1.1 (y los modos 1, 2 y 3 y los desplazamientos en el capítulo 2 y el armado de la trabe en el suyo)",
            doc.Figuras.OfType<BloqueImagen>().Count() == 1 && doc.Figuras[0].Numero == "1.1"
            && doc.Figuras.OfType<BloqueDibujo>().Select(f => f.Numero).SequenceEqual(new[] { "2.1", "2.2", "2.3", "2.4", "2.5", "2.6", "2.7" })
            && doc.Figuras.OfType<BloqueDibujo>().Skip(3).All(f => f.Hoja == "DESPLAZAMIENTOS HORIZONTALES")
            && doc.Figuras.OfType<BloqueDibujoDeTrabe>().Count() == 1 && doc.Figuras.Count == 9 && doc.Figuras[8].Numero.StartsWith("4.", StringComparison.Ordinal),
            string.Join(", ", doc.Figuras.Select(f => f.Numero)));

        // Valores en vivo: lo que Excel tiene en pantalla gana sobre lo guardado.
        var pedido = armador.Pedidos(p).First(x => x.Ruta.Contains("TRABES"));
        var vivo = new Dictionary<(int, int), object?> { [(pedido.Rango.Fila1, pedido.Rango.Columna1)] = "VALOR EN VIVO 123" };
        var vivos = new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>
        {
            [ArmadorMemoria.ClaveVivo(pedido.Ruta, pedido.Hoja, pedido.Rango)] = vivo,
        };
        var docVivo = armador.Armar(p, vivos);
        Check("un valor en vivo sale en la tabla",
            docVivo.Cuerpo.OfType<BloqueTabla>().Any(t => t.Tabla.Filas.Any(f => f.Celdas.Any(c => c?.Texto == "VALOR EN VIVO 123"))));

        // HTML
        var encabezados = GeneradorWord.Encabezados();
        Check("el encabezado de la empresa se lee del formato (logo, GRUPO INTEGRAL, ROLANDO ORTIZ RAMOS, TEL, CED. PROF.)",
            encabezados.Count == 3 && encabezados[0] is { Logo: not null } e0
            && e0.Derecha.Any(l => l.Texto.Contains("GRUPO INTEGRAL DE PROYECTOS Y CONSTRUCCIONES") && l.Color == "32339A" && l.Negrita)
            && e0.Derecha.Any(l => l.Texto.Contains("C.P. 68030"))
            && e0.Izquierda.Any(l => l.Texto == "ROLANDO ORTIZ RAMOS") && e0.Izquierda.Any(l => l.Texto == "INGENIERO CIVIL")
            && e0.PieIzquierda?.Texto == "TEL  951 508 1309" && e0.PieDerecha?.Texto == "CED. PROF. 1718634",
            encabezados[0] is { } x ? $"izq: {string.Join(" | ", x.Izquierda.Select(l => l.Texto))}; der: {string.Join(" | ", x.Derecha.Select(l => l.Texto))}; pie: {x.PieIzquierda?.Texto} / {x.PieDerecha?.Texto}" : "nulo");
        Check("la portada no lleva el renglón PROYECTO del encabezado y el cuerpo sí",
            encabezados[0]?.Proyecto is null && encabezados[2]?.Proyecto is not null);
        var html = GeneradorHtml.Escribir(doc, encabezados: encabezados);
        File.WriteAllText(Path.Combine(salida, "vista.html"), html, Encoding.UTF8);
        Check($"vista previa HTML ({html.Length / 1024} KB)", html.Contains("<table class=\"xl\"") && html.Contains("MEMORIA DE CÁLCULO"));
        Check("el HTML escapa los datos", html.Contains("C. PROPIETARIO &amp; ASOCIADOS &lt;S.A.&gt;"));
        Check("la vista lleva barras rojas y la barra azul del capítulo", html.Contains("class=\"barra\"") && html.Contains("class=\"lateral\""));
        Check("cada hoja de la vista lleva encabezado y pie", System.Text.RegularExpressions.Regex.Matches(html, "class=\"enc[ \"]").Count
                                                         == System.Text.RegularExpressions.Regex.Matches(html, "class=\"pie\"").Count
                                                         && html.Contains("class=\"enc-proy\""));
        Check("vista previa: «PROYECTO: nombre» del encabezado en negritas",
            System.Text.RegularExpressions.Regex.IsMatch(System.Net.WebUtility.HtmlDecode(html), "class=\"enc-proy\" style=\"[^\"]*font-weight:bold[^\"]*\">PROYECTO: CASA HABITACIÓN DE PRUEBA<"));
        var sinNombre = ArchivoMemoria.Copiar(p);
        sinNombre.Datos.Proyecto = string.Empty;
        var htmlSinNombre = GeneradorHtml.Escribir(new ArmadorMemoria(carpeta).Armar(sinNombre), encabezados: encabezados);
        Check("el PDF se llama «MEMORIA DE CÁLCULO NOMBRE DEL PROYECTO.pdf», todo en mayúsculas",
            ArchivoMemoria.NombrePdf(new DatosMemoria { Proyecto = "Casa Habitación Thania Ramos" }, "x") == "MEMORIA DE CÁLCULO CASA HABITACIÓN THANIA RAMOS.pdf"
            && ArchivoMemoria.NombrePdf(new DatosMemoria { Proyecto = " Bodega: norte/sur  1 * 2. " }, "x") == "MEMORIA DE CÁLCULO BODEGA NORTE SUR 1 2.pdf"
            && ArchivoMemoria.NombrePdf(new DatosMemoria(), "Casa de prueba") == "MEMORIA DE CÁLCULO CASA DE PRUEBA.pdf",
            ArchivoMemoria.NombrePdf(new DatosMemoria { Proyecto = " Bodega: norte/sur  1 * 2. " }, "x"));
        Check("la vista previa se imprime a PDF en hojas carta, una página por hoja, sin los avisos y con el encabezado sin atenuar",
            html.Contains("@page{size:8.5in 11in;margin:0;}") && html.Contains(".pagina+.pagina{break-before:page;}") && html.Contains(".aviso{display:none;}")
            && html.Contains(".enc,.pie{opacity:1;}"));
        Check("vista previa sin nombre de proyecto: dice dónde escribirlo",
            System.Net.WebUtility.HtmlDecode(htmlSinNombre).Contains("PROYECTO: (escribe el nombre en «Datos del proyecto»)"));

        // Editar en CadLink: los datos se marcan editables con su celda de Excel; las formulas no.
        var tablaTrabe = tablas.First(t => t.Libro.Contains("TRABES")).Tabla;
        var editable = GeneradorHtml.Hoja(tablaTrabe, "trabe", null, oscuro: false, editable: true);
        File.WriteAllText(Path.Combine(salida, "hoja-editable.html"), editable, Encoding.UTF8);
        var datoF = tablaTrabe.Filas.SelectMany(f => f.Celdas).First(c => c is { EsFormula: false, Texto.Length: > 0 })!;
        Check("la hoja editable marca los datos con su celda y las fórmulas aparte",
            editable.Contains($"class=\"ed\" contenteditable=\"true\" data-f=\"{datoF.Fila}\" data-c=\"{datoF.Columna}\"")
            && editable.Contains("class=\"fx\"") && editable.Contains("chrome.webview.postMessage"));

        // Como imagen de Excel: con la imagen, sale la imagen; sin ella, la tabla.
        var pedImg = armador.PedidosDeImagen(p).First(x => x.Ruta.Contains("TRABES"));
        var pngCalc = Path.Combine(salida, "calc-trabe.png");
        File.WriteAllBytes(pngCalc, Png(600, 900));
        var docImg = armador.Armar(p, null, new Dictionary<string, string> { [pedImg.Clave] = pngCalc });
        Check("con imagen de Excel la sección lleva la imagen en lugar de la tabla",
            docImg.Cuerpo.OfType<BloqueImagenCalculo>().Count() == 1
            && docImg.Cuerpo.OfType<BloqueTabla>().Count() == doc.Cuerpo.OfType<BloqueTabla>().Count() - 1);
        var rutaImg = Path.Combine(salida, "memoria-imagenes.docx");
        GeneradorWord.Escribir(docImg, rutaImg);
        using (var z = ZipFile.OpenRead(rutaImg))
        using (var r = new StreamReader(z.GetEntry("word/document.xml")!.Open()))
        {
            var xi = r.ReadToEnd();
            Check("el Word pega la imagen del cálculo centrada", xi.Contains("name=\"calculo\"") && z.Entries.Count(e => e.FullName.StartsWith("word/media/clk")) >= 2);

            // 600 x 900 px: al ancho de la hoja mediria 756 pt de alto; se achica a los 590 pt
            // con que se parten las hojas, menos 14 pt (ronda 23: con su espacio y el parrafo que sigue,
            // que no se vaya solo a otra hoja y la deje en blanco), para que quepa bajo el titulo de su seccion.
            var iCalc = xi.IndexOf("name=\"calculo\"", StringComparison.Ordinal);
            var mExt = System.Text.RegularExpressions.Regex.Match(xi[xi.LastIndexOf("<wp:extent ", iCalc, StringComparison.Ordinal)..], "cx=\"(\\d+)\" cy=\"(\\d+)\"");
            var cyCalc = long.Parse(mExt.Groups[2].Value) / 12700.0;
            Check("una imagen de cálculo más alta que la hoja se achica a 576 pt (590 menos 14: cabe bajo el título de su sección y no deja hoja en blanco)",
                Math.Abs(cyCalc - (ArmadorMemoria.AltoUtilPt - GeneradorWord.HolguraDeImagenPt)) < 1, $"{cyCalc:0.#} pt");
            // Los EMF que lleva son los de los croquis de las hojas (ver [19]), el del armado de la trabe (seccion [20]) y los de
            // los modos en 3D (seccion [31]), no los de los calculos.
            Check("sin su dibujo vectorial (EMF) el Word lleva el PNG, como antes",
                z.Entries.Any(e => e.FullName.StartsWith("word/media/clk") && e.FullName.EndsWith(".png"))
                && z.Entries.Count(e => e.FullName.EndsWith(".emf")) == System.Text.RegularExpressions.Regex.Matches(xi, "name=\"croquis.emf\"").Count + docImg.Cuerpo.OfType<BloqueDibujoDeTrabe>().Count()
                   + docImg.Cuerpo.OfType<BloqueDibujo>().Count());
        }

        // Con el dibujo vectorial de Excel junto al PNG («huella.emf»), el Word lleva el EMF: se
        // ve nitido con cualquier zoom. Las medidas en la hoja salen del PNG (las mismas de antes).
        var emfCalc = Path.ChangeExtension(pngCalc, ".emf");
        File.WriteAllBytes(emfCalc, EmfDePrueba(15240, 22860));
        Check("ImagenVectorial: reconoce el EMF y lee lo que mide en el papel",
            ImagenVectorial.Hermana(pngCalc) == emfCalc && ImagenVectorial.Medidas(File.ReadAllBytes(emfCalc)) == (15240, 22860)
            && !ImagenVectorial.EsEmf(Png(10, 10)));
        var rutaVect = Path.Combine(salida, "memoria-imagenes-vectoriales.docx");
        GeneradorWord.Escribir(docImg, rutaVect);
        using (var z = ZipFile.OpenRead(rutaVect))
        {
            string Texto(string parte)
            {
                using var r = new StreamReader(z.GetEntry(parte)!.Open());
                return r.ReadToEnd();
            }

            var xv = Texto("word/document.xml");
            var iv = xv.IndexOf("name=\"calculo\"", StringComparison.Ordinal);
            var ext = System.Text.RegularExpressions.Regex.Match(xv[xv.LastIndexOf("<wp:extent ", iv, StringComparison.Ordinal)..], "cx=\"(\\d+)\" cy=\"(\\d+)\"");
            Check("con su EMF, el Word lleva el dibujo vectorial (y su tipo en [Content_Types].xml) en lugar del PNG",
                z.Entries.Any(e => e.FullName.StartsWith("word/media/clk") && e.FullName.EndsWith(".emf"))
                && Texto("[Content_Types].xml").Contains("Extension=\"emf\" ContentType=\"image/x-emf\""));
            Check("y del mismo tamaño en la hoja que el PNG", Math.Abs(long.Parse(ext.Groups[2].Value) / 12700.0 - (ArmadorMemoria.AltoUtilPt - GeneradorWord.HolguraDeImagenPt)) < 1,
                ext.Value);
        }

        File.Delete(emfCalc);

        // El espectro: la tabla y, aparte, solo su primera grafica, que ahora dibuja CadLink (seccion [26]): ya no se le pide a
        // Excel, y sale igual con las imagenes de Excel que sin ellas, sin aviso.
        var pedGraf = armador.PedidosDeImagen(p).Where(x => x.Grafico is not null).ToList();
        var docGraf = armador.Armar(p, null, new Dictionary<string, string>());
        Check("del espectro elegido (ER) sale en 2.3.2 solo su primera gráfica, dibujada por CadLink (no se le pide a Excel)",
            pedGraf.Count == 0 && docGraf.Cuerpo.OfType<BloqueCroquis>().Count(b => b.Hoja == "ESPECTRO (ER) MOC 2015" && b.Nombre == "Gráfico 2") == 1
            && !docGraf.Cuerpo.OfType<BloqueCroquis>().Any(b => b.Nombre is "Gráfico 12" or "Gráfico 1"),
            string.Join(", ", pedGraf.Select(x => x.Hoja + "#" + x.Grafico)));
        Check("sin Excel la gráfica sale igual y ya no avisa que sale cuando haya Excel",
            !doc.Avisos.Any(a => a.Contains("«Gráfico 2»")) && doc.Cuerpo.OfType<BloqueCroquis>().Any(b => b.Nombre == "Gráfico 2"));

        // La pestaña «Hojas de cálculo» pinta una hoja sola a tamaño real.
        var unaTabla = tablas.First().Tabla;
        var hojaHtml = GeneradorHtml.Hoja(unaTabla, "prueba", "aviso <x>", oscuro: false);
        File.WriteAllText(Path.Combine(salida, "hoja.html"), hojaHtml, Encoding.UTF8);
        Check("la vista de una hoja sola sale a tamaño real y con su aviso",
            hojaHtml.Contains("<table class=\"xl\"") && hojaHtml.Contains("aviso &lt;x&gt;")
            && hojaHtml.Contains($"width:{unaTabla.AnchoTotalPt.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}pt"));

        // WORD con la plantilla de la empresa y con la basica.
        Check("el formato de la empresa va dentro de CadLink (recurso incrustado)", GeneradorWord.HayFormatoEmpresa);

        // Otro ingeniero: el encabezado y el pie cambian en el Word y en la vista previa.
        var otro = ArchivoMemoria.Copiar(p);
        otro.Datos.Ingeniero = "JUAN PÉREZ LÓPEZ";
        otro.Datos.Profesion = "INGENIERO ESTRUCTURISTA";
        otro.Datos.Empresa = "PÉREZ INGENIERÍA";
        otro.Datos.Direccion = "AV. JUÁREZ 100\nCENTRO";
        otro.Datos.Telefono = "555 000 1111";
        otro.Datos.Cedula = "9999999";
        var docOtro = new ArmadorMemoria(carpeta).Armar(otro);
        var rutaOtro = Path.Combine(salida, "memoria-otro-ingeniero.docx");
        GeneradorWord.Escribir(docOtro, rutaOtro);
        using (var z = ZipFile.OpenRead(rutaOtro))
        {
            string Leer(string n) { using var r = new StreamReader(z.GetEntry(n)!.Open()); return r.ReadToEnd(); }
            var encs = string.Concat(z.Entries.Where(e => e.FullName.StartsWith("word/header") && e.FullName.EndsWith(".xml")).Select(e => Leer(e.FullName)));
            var pies = string.Concat(z.Entries.Where(e => e.FullName.StartsWith("word/footer") && e.FullName.EndsWith(".xml")).Select(e => Leer(e.FullName)));
            Check("otro ingeniero: el encabezado del Word lleva su nombre, profesión, empresa y dirección",
                encs.Contains("JUAN PÉREZ LÓPEZ") && encs.Contains("INGENIERO ESTRUCTURISTA") && encs.Contains("PÉREZ INGENIERÍA")
                && encs.Contains("AV. JUÁREZ 100") && !encs.Contains("ROLANDO ORTIZ RAMOS") && !encs.Contains("GRUPO INTEGRAL"));
            Check("otro ingeniero: el pie del Word lleva su teléfono y cédula",
                pies.Contains("555 000 1111") && pies.Contains("CED. PROF. 9999999") && !pies.Contains("1718634"));
            Check("el encabezado del cuerpo lleva el nombre del proyecto", encs.Contains("CASA HABITACIÓN DE PRUEBA"));

            // «PROYECTO: » fuera del campo y el nombre como resultado de REF NOM, en negritas y
            // una sola vez (antes se juntaba todo fuera del campo y Word lo repetia).
            var renglonProyecto = System.Text.RegularExpressions.Regex.Matches(encs, "<w:p\\b(?:(?!</w:p>).)*PROYECTO:(?:(?!</w:p>).)*</w:p>",
                System.Text.RegularExpressions.RegexOptions.Singleline).Select(m => m.Value).ToList();
            bool NombreEnCampo(string pxml)
            {
                var sep = pxml.IndexOf("w:fldCharType=\"separate\"", StringComparison.Ordinal);
                var fin = pxml.IndexOf("w:fldCharType=\"end\"", StringComparison.Ordinal);
                var antes = sep < 0 ? pxml : pxml[..sep];
                var resultado = sep < 0 || fin < sep ? string.Empty : pxml[sep..fin];
                var runNombre = System.Text.RegularExpressions.Regex.Match(resultado, "<w:r\\b[^>]*>(?:(?!</w:r>).)*CASA HABITACIÓN DE PRUEBA(?:(?!</w:r>).)*</w:r>",
                    System.Text.RegularExpressions.RegexOptions.Singleline).Value;
                return pxml.Contains("REF NOM") && !antes.Contains("CASA HABITACIÓN DE PRUEBA") && runNombre.Contains("<w:b")
                       && System.Text.RegularExpressions.Regex.Matches(pxml, "CASA HABITACIÓN DE PRUEBA").Count == 1 && !pxml.Contains("THANIA");
            }
            Check("encabezado del Word: «PROYECTO:» y el nombre del proyecto en negritas dentro de su campo, una sola vez",
                renglonProyecto.Count >= 1 && renglonProyecto.All(NombreEnCampo), string.Join(" ‖ ", renglonProyecto.Select(x => x.Length.ToString())));
            var d0 = Leer("word/document.xml");
            Check("las hojas de título van a media hoja en Word (apartado propio y su tabla flotante centrada a lo alto y a lo ancho de los márgenes)",
                d0.Contains("w:vertAnchor=\"margin\" w:horzAnchor=\"margin\" w:tblpXSpec=\"center\" w:tblpYSpec=\"center\"")
                && !d0.Contains($"w:line=\"{DisenoMemoria.EspacioHojaTitulo}\" w:lineRule=\"exact\""));
        }

        var htmlOtro = GeneradorHtml.Escribir(docOtro, encabezados: GeneradorWord.Encabezados());
        Check("otro ingeniero: la vista previa lleva sus datos", htmlOtro.Contains("JUAN P") && htmlOtro.Contains("555 000 1111") && !htmlOtro.Contains("ROLANDO ORTIZ RAMOS</div>"));

        // Lo que pregunta el Word: con datos sale el dato, sin datos sale su nombre entre parentesis.
        var conDatos = ArchivoMemoria.Copiar(p);
        conDatos.Datos.AreaConstruccion = "245.76";
        conDatos.Datos.CapacidadSuelo = "6.00";
        var txt = string.Join("\n", new ArmadorMemoria(carpeta).Armar(conDatos).Cuerpo.OfType<BloqueParrafo>().Select(b => b.Texto));
        Check("los datos de la obra se llenan en la introducción", txt.Contains("245.76 m²") && txt.Contains("Capacidad de carga 6.00 ton/m²") && txt.Contains("“Grupo B”"));
        Check("un dato vacío sale con su nombre entre paréntesis", txt.Contains("(altura del edificio) m"));
        var docx = Path.Combine(salida, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        RevisarDocx(docx, doc, conPlantilla: true);

        var basico = Path.Combine(salida, "memoria-basica.docx");
        GeneradorWord.Escribir(doc, basico, formatoBasico: true);
        RevisarDocx(basico, doc, conPlantilla: false);

        ArchivoMemoria.Guardar(p, Path.Combine(carpeta, "Casa de prueba" + ArchivoMemoria.Extension));

        // Exportar a Excel = copiar los libros tal cual.
        var (copiados, faltantes) = ExportadorExcel.Copiar(p, carpeta, Path.Combine(salida, "exportado"));
        Check($"exportar a Excel copia los {copiados.Count} libros", copiados.Count == 13 && copiados.All(File.Exists));
        Check("y avisa el que falta", faltantes.Count == 1);
        var original = new FileInfo(Path.Combine(carpetaHojas, "Rev. Muros.Mampo.xlsm")).Length;
        var copia = new FileInfo(copiados.First(c => c.Contains("Muros"))).Length;
        Check("la copia es idéntica (con macros)", original == copia);
    }

    /// <summary>
    /// Los libros nuevos adaptados de STRUCTURAL DESIGN con las NTC 2023 (tools/hojas_ntc). La losa nervada
    /// también termina en « - NTC 2023.xlsx», pero es un libro del usuario, guardado por Excel: va con los
    /// de la empresa.
    /// </summary>
    /// <summary>
    /// Las entradas de los 13 libros de la empresa, como en la memoria modelo: sin los nuevos de las NTC 2023 y, en el lugar de cargas, el
    /// libro de la empresa (CargasAnterior; ronda 27: el de 1.3 es ahora el de las NTC 2023, con su prueba [42]).
    /// </summary>
    internal static IEnumerable<HojaCatalogo> LibrosDeLaEmpresa() =>
        CatalogoMemoria.Hojas.Where(h => h.Archivo.Length > 0 && !EsLibroNuevo(h.Archivo))
            .Select(h => h.Archivo == CadLink.Memorias.Calculo.CargasNtc2023.Archivo ? CatalogoMemoria.CargasAnterior : h);

    internal static bool EsLibroNuevo(string archivo) =>
        Path.GetFileName(archivo).EndsWith(" - NTC 2023.xlsx", StringComparison.Ordinal)
        && Path.GetFileName(archivo) != "LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx"
        // El de cargas de la ronda 27 tambien: lo escribe tools/hojas_ntc, pero es el de 1.3, con su propia prueba ([42]).
        && Path.GetFileName(archivo) != CadLink.Memorias.Calculo.CargasNtc2023.Archivo;

    /// <summary>
    /// Los 8 libros nuevos en una memoria: cada uno va al final de su capitulo (sus claves no tienen
    /// lugar en la memoria modelo), sus hojas por omision salen como tablas con lo que calcula CadLink
    /// (el libro se escribe sin resultados y los guarda tools/recalcular-libro), sin errores de Excel,
    /// sin las celdas de la vista 3D (van fuera del area de impresion) y el Word se escribe.
    /// </summary>
    private static void MemoriaConLibrosNuevos(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "Casa con los libros nuevos");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE PRUEBA", Ubicacion = "OAXACA DE JUÁREZ, OAXACA" });
        var nuevos = CatalogoMemoria.Hojas.Where(h => EsLibroNuevo(h.Archivo)).ToList();
        Check("el catálogo tiene los 8 libros nuevos (losas en una y en dos direcciones, muros de concreto armado, trabes dúctiles, columnas, zapata aislada, zapata combinada, cimiento de piedra)",
            nuevos.Select(h => h.Clave).OrderBy(c => c, StringComparer.Ordinal).SequenceEqual(new[]
            {
                "cimiento-piedra", "columnas-concreto", "losa-dos-direcciones", "losa-una-direccion", "muros-concreto", "trabes-ductiles", "zapata-aislada",
                "zapata-combinada",
            }), string.Join(", ", nuevos.Select(h => h.Clave)));
        Check("sus claves no se repiten con las de la empresa (muros es el de mampostería)",
            CatalogoMemoria.Hojas.Select(h => h.Clave).Distinct().Count() == CatalogoMemoria.Hojas.Count);
        Check("ninguno dice «placa» por un muro", nuevos.All(h => !(h.Titulo + h.Descripcion + h.Texto).Contains("placa", StringComparison.OrdinalIgnoreCase)));

        var secciones = new Dictionary<string, SeccionMemoria>();

        foreach (var entrada in nuevos)
        {
            var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
            var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
            var hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
            Check($"{entrada.Archivo}: propone sus hojas por omisión ({string.Join(", ", hojas)})",
                hojas.Count > 0 && (entrada.HojasPorOmision is null || hojas.SequenceEqual(entrada.HojasPorOmision)) && hojas.All(h => !CatalogoMemoria.EsAuxiliar(h)));
            secciones[entrada.Clave] = EditorMemoria.AgregarHoja(p, entrada, rel, hojas);
        }

        Check("los 8 libros se copian a la carpeta «hojas»", Directory.GetFiles(Path.Combine(carpeta, ArchivoMemoria.CarpetaHojas)).Length == 8);

        var numeros = EditorMemoria.NumerarVisibles(p);
        string Num(string clave) => numeros.GetValueOrDefault(secciones[clave]) ?? "?";
        var orden = string.Join(" ", new[]
        {
            "losa-una-direccion", "losa-dos-direcciones", "muros-concreto", "trabes-ductiles", "columnas-concreto", "zapata-aislada", "zapata-combinada", "cimiento-piedra",
        }.Select(Num));
        Check("cada uno al final de su capítulo: losas 3.1 y 3.2; muros, trabes y columnas 4.1 a 4.3; zapatas y cimiento 5.1 a 5.3",
            orden == "3.1 3.2 4.1 4.2 4.3 5.1 5.2 5.3", orden);

        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var tablas = doc.Cuerpo.OfType<BloqueTabla>().ToList();

        foreach (var entrada in nuevos)
        {
            var suyas = tablas.Where(t => t.Libro.Contains(Path.GetFileNameWithoutExtension(entrada.Archivo), StringComparison.Ordinal)).ToList();
            var textos = suyas.SelectMany(t => t.Tabla.Filas).SelectMany(f => f.Celdas).Where(c => c is not null).Select(c => c!.Texto).ToList();
            var errores = textos.Where(t => t.StartsWith('#') && t.EndsWith('!') || t is "#¡VALOR!" or "#¡DIV/0!" or "#¿NOMBRE?" or "#¡REF!" or "#¡NUM!" or "#VALUE!" or "#DIV/0!" or "#NAME?" or "#REF!" or "#NUM!").Distinct().ToList();
            Check($"{entrada.Archivo}: sale en la memoria ({suyas.Count} tablas, {textos.Count(t => t.Length > 0)} celdas con texto) con lo que calcula CadLink",
                suyas.Count >= (entrada.HojasPorOmision?.Count ?? 1) && textos.Any(t => t == "CUMPLE" || t == "NO CUMPLE"), $"{suyas.Count} tablas");
            Check($"{entrada.Archivo}: sin errores de Excel en la memoria", errores.Count == 0, string.Join(", ", errores));
            Check($"{entrada.Archivo}: sin las celdas de la vista 3D de CadLink (fuera del área de impresión)",
                !textos.Any(t => t.StartsWith("Vista 3D (CadLink)", StringComparison.Ordinal)));
        }

        Check("los libros nuevos no piden abrirse en Excel (sus resultados van guardados)",
            !doc.Avisos.Any(a => nuevos.Any(n => a.Contains(Path.GetFileNameWithoutExtension(n.Archivo), StringComparison.Ordinal))),
            string.Join(" | ", doc.Avisos));

        // El Word: se abre, cada parte XML se lee y lleva los títulos de sus secciones y sus tablas.
        var docx = Path.Combine(salida, "memoria-libros-nuevos.docx");
        GeneradorWord.Escribir(doc, docx);
        using var zip = ZipFile.OpenRead(docx);
        var malas = new List<string>();

        foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".xml") || e.FullName.EndsWith(".rels")))
        {
            try
            {
                using var s = e.Open();
                _ = System.Xml.Linq.XDocument.Load(s);
            }
            catch (System.Xml.XmlException ex)
            {
                malas.Add($"{e.FullName}: {ex.Message}");
            }
        }

        string documento;

        using (var r = new StreamReader(zip.GetEntry("word/document.xml")!.Open()))
        {
            documento = r.ReadToEnd();
        }

        Check($"memoria-libros-nuevos.docx: se abre y su XML se lee ({new FileInfo(docx).Length / 1024} KB)", malas.Count == 0, string.Join(" | ", malas));
        Check($"memoria-libros-nuevos.docx: lleva los títulos de las {nuevos.Count} secciones y sus tablas",
            nuevos.All(h => documento.Contains(System.Security.SecurityElement.Escape(h.Titulo), StringComparison.Ordinal))
            && System.Text.RegularExpressions.Regex.Matches(documento, "<w:tbl>").Count >= tablas.Count,
            $"{System.Text.RegularExpressions.Regex.Matches(documento, "<w:tbl>").Count} tablas en el Word, {tablas.Count} en la memoria");
    }

    private static void RevisarDocx(string ruta, MemoriaArmada doc, bool conPlantilla)
    {
        var nombre = Path.GetFileName(ruta);
        using var zip = ZipFile.OpenRead(ruta);
        var partes = zip.Entries.ToDictionary(e => e.FullName, e => e);
        Check($"{nombre}: se abre como ZIP ({new FileInfo(ruta).Length / 1024} KB)", partes.Count > 4);

        var malos = new List<string>();

        foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".xml") || e.FullName.EndsWith(".rels")))
        {
            try
            {
                using var s = e.Open();
                XDocument.Load(s);
            }
            catch (Exception ex)
            {
                malos.Add($"{e.FullName}: {ex.Message}");
            }
        }

        Check($"{nombre}: todo el XML está bien formado", malos.Count == 0, string.Join("; ", malos));

        // Cada relacion interna apunta a una parte que existe.
        XNamespace pr = "http://schemas.openxmlformats.org/package/2006/relationships";
        var rotas = new List<string>();

        foreach (var e in zip.Entries.Where(e => e.FullName.EndsWith(".rels")))
        {
            using var s = e.Open();
            var d = XDocument.Load(s);
            var origen = e.FullName.Replace("_rels/", string.Empty)[..^5];
            var carpeta = origen.Contains('/') ? origen[..origen.LastIndexOf('/')] : string.Empty;

            foreach (var r in d.Root!.Elements(pr + "Relationship"))
            {
                if ((string?)r.Attribute("TargetMode") == "External")
                {
                    continue;
                }

                var t = (string)r.Attribute("Target")!;
                var full = t.StartsWith('/') ? t.TrimStart('/') : Normalizar(carpeta.Length > 0 ? carpeta + "/" + t : t);

                if (!partes.ContainsKey(full))
                {
                    rotas.Add($"{e.FullName} → {full}");
                }
            }
        }

        Check($"{nombre}: ninguna relación rota", rotas.Count == 0, string.Join("; ", rotas));

        // Tipos de contenido para todas las partes.
        XNamespace ct = "http://schemas.openxmlformats.org/package/2006/content-types";
        XDocument tipos;

        using (var s = partes["[Content_Types].xml"].Open())
        {
            tipos = XDocument.Load(s);
        }

        var exts = tipos.Root!.Elements(ct + "Default").Select(x => ((string)x.Attribute("Extension")!).ToLowerInvariant()).ToHashSet();
        var overs = tipos.Root.Elements(ct + "Override").Select(x => ((string)x.Attribute("PartName")!).TrimStart('/')).ToHashSet();
        var sinTipo = partes.Keys.Where(k => k != "[Content_Types].xml" && !overs.Contains(k) && !exts.Contains(Path.GetExtension(k).TrimStart('.').ToLowerInvariant())).ToList();
        Check($"{nombre}: todas las partes tienen tipo", sinTipo.Count == 0, string.Join(", ", sinTipo));
        var sobran = overs.Where(o => !partes.ContainsKey(o)).ToList();
        Check($"{nombre}: no sobran Override", sobran.Count == 0, string.Join(", ", sobran));

        string documento;

        using (var s = partes["word/document.xml"].Open())
        using (var lr = new StreamReader(s))
        {
            documento = lr.ReadToEnd();
        }

        Check($"{nombre}: lleva el índice como campo TOC", documento.Contains("TOC \\o \"1-3\""));
        Check($"{nombre}: lleva el marcador NOM del encabezado", documento.Contains("w:name=\"NOM\""));
        // Las hojas de titulo van en una tabla flotante centrada cada una (ronda 21): esas no son de Excel.
        Check($"{nombre}: lleva tablas de Excel", System.Text.RegularExpressions.Regex.Matches(documento, "<w:tbl>").Count
            - System.Text.RegularExpressions.Regex.Matches(documento, "w:tblpYSpec=\"center\"").Count == doc.Cuerpo.OfType<BloqueTabla>().Count(t => t.Tabla.Filas.Count > 0));
        Check($"{nombre}: lleva la figura con SEQ", documento.Contains("SEQ Fig") && partes.Keys.Any(k => k.StartsWith("word/media/clk")));
        Check($"{nombre}: los avisos no salen en el Word", !documento.Contains("no existe.xlsx"));
        Check($"{nombre}: el texto se escapa", documento.Contains("C. PROPIETARIO &amp; ASOCIADOS &lt;S.A.&gt;"));

        // El orden de los hijos de tcPr (lo que mas facil rompe un .docx).
        var orden = new[] { "tcW", "gridSpan", "vMerge", "tcBorders", "shd", "vAlign" };
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var d2 = XDocument.Parse(documento);
        var desorden = d2.Descendants(w + "tcPr").Count(tc =>
        {
            var idx = tc.Elements().Select(e => Array.IndexOf(orden, e.Name.LocalName)).ToList();
            return idx.Any(i => i < 0) || !idx.SequenceEqual(idx.OrderBy(i => i));
        });
        Check($"{nombre}: tcPr en el orden del esquema", desorden == 0, desorden.ToString());

        // Cada renglon de cada tabla suma el mismo numero de columnas de la cuadricula.
        var mal = 0;

        foreach (var tbl in d2.Descendants(w + "tbl"))
        {
            var cols = tbl.Element(w + "tblGrid")!.Elements(w + "gridCol").Count();

            foreach (var tr in tbl.Elements(w + "tr"))
            {
                var suma = tr.Elements(w + "tc").Sum(tc => (int?)tc.Element(w + "tcPr")?.Element(w + "gridSpan")?.Attribute(w + "val") ?? 1);

                if (suma != cols)
                {
                    mal++;
                }
            }
        }

        Check($"{nombre}: todos los renglones cubren la cuadrícula", mal == 0, $"{mal} renglones");

        // Cada celda lleva al menos un parrafo (si no, Word dice que el archivo esta dañado).
        var sinP = d2.Descendants(w + "tc").Count(tc => tc.Element(w + "p") is null);
        Check($"{nombre}: toda celda tiene párrafo", sinP == 0, sinP.ToString());

        var secciones = d2.Descendants(w + "sectPr").Count();
        // Portada, indice y cuerpo; dentro del cuerpo, cada hoja de titulo es un apartado propio
        // (centrado a media hoja) y lo que le sigue, otro.
        var centradas = d2.Descendants(w + "tblpPr").Count(tp => (string?)tp.Attribute(w + "tblpYSpec") == "center");
        Check($"{nombre}: portada, índice y cuerpo en apartados ({secciones}, {centradas} hojas de título)",
            secciones >= 3 && (secciones == 3 || centradas > 0));

        string settings;

        using (var s = partes["word/settings.xml"].Open())
        using (var lr = new StreamReader(s))
        {
            settings = lr.ReadToEnd();
        }

        Check($"{nombre}: los campos se actualizan al abrir", settings.Contains("updateFields"));

        Check($"{nombre}: la portada lleva la imagen del modelo detrás del texto", documento.Contains("behindDoc=\"1\"") && documento.Contains("name=\"Portada\""));
        Check($"{nombre}: la hoja de título de la sección lleva el rótulo de su capítulo", documento.Contains(">1.CONSIDERACIONES DE PROYECTO<"));
        Check($"{nombre}: la portada del capítulo lista sus secciones", documento.Contains(">1.1 INTRODUCCIÓN.<"));
        Check($"{nombre}: la portada del capítulo lleva la barra azul", documento.Contains("val=\"0070C0\"") && documento.Contains("val=\"000099\""));
        var barras = System.Text.RegularExpressions.Regex.Matches(documento, "srgbClr val=\"FF0000\"").Count;
        var hojasTitulo = doc.Cuerpo.OfType<BloqueTitulo>().Count(t => t.Nivel >= 2 && !(t.Nivel == 2 && doc.Cuerpo.SkipWhile(x => x != t).Skip(1).FirstOrDefault() is BloqueTitulo { PegadoAlPadre: true }));
        Check($"{nombre}: tres barras rojas por hoja de título ({barras} barras, {hojasTitulo} hojas)", barras == 3 * hojasTitulo);
        Check($"{nombre}: la sección sin contenido va arriba de su primera subsección (2.3 + 2.3.1)",
            System.Text.RegularExpressions.Regex.IsMatch(documento, ">2\\.3 ANÁLISIS SÍSMICO DINÁMICO MODAL-ESPECTRAL<.{0,4000}>2\\.3\\.1 CONDICIONES DE REGULARIDAD<", System.Text.RegularExpressions.RegexOptions.Singleline));
        Check($"{nombre}: la introducción trae su hoja de presentación (salto de página tras la fecha)",
            System.Text.RegularExpressions.Regex.IsMatch(documento, "(ENERO|FEBRERO|MARZO|ABRIL|MAYO|JUNIO|JULIO|AGOSTO|SEPTIEMBRE|OCTUBRE|NOVIEMBRE|DICIEMBRE) \\d{4}</w:t></w:r></w:p><w:p><w:r><w:br w:type=\"page\"/>"));

        // Los apartados como en la memoria: el indice y el cuerpo reinician la numeracion en 1,
        // y solo el pie del cuerpo lleva el numero de pagina.
        var sects = System.Text.RegularExpressions.Regex.Matches(documento, "<w:sectPr\\b.*?</w:sectPr>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Select(m => m.Value).ToList();
        Check($"{nombre}: el cuerpo empieza en la página 1 (apartado 3) y sigue la numeración en los demás",
            sects.Count >= 3 && sects[2].Contains("w:pgNumType w:start=\"1\"") && sects.Skip(3).All(x => !x.Contains("pgNumType"))
            && (!sects[2].Contains("w:headerReference") || sects.Skip(2).All(x => x.Contains("w:headerReference") && x.Contains("w:footerReference"))));
        Check($"{nombre}: la lista del capítulo va alineada (secciones a 1134, subsecciones a 1701)",
            documento.Contains("<w:ind w:left=\"1134\"/><w:jc w:val=\"left\"/>") && documento.Contains("<w:ind w:left=\"1701\" w:firstLine=\"189\"/><w:jc w:val=\"both\"/>"));

        if (conPlantilla)
        {
            var pie3 = z0(ruta, sects[2]);
            Check($"{nombre}: el pie del cuerpo trae el número de página", pie3.Contains("PAGE"));
            Check($"{nombre}: «Contenido» con el estilo del Título 1, como la memoria", documento.Contains("<w:rStyle w:val=\"Ttulo1Car\"/></w:rPr><w:t>Contenido</w:t>"));
            Check($"{nombre}: usa el estilo Fuerte de la memoria modelo en los rótulos", documento.Contains("w:val=\"Fuerte\""));
            Check($"{nombre}: conserva los encabezados de la plantilla", partes.Keys.Count(k => k.StartsWith("word/header")) >= 1
                                                                       && documento.Contains("headerReference"));
            Check($"{nombre}: usa el estilo Título 1 de la plantilla", documento.Contains("w:val=\"Ttulo1\""));
            // Lo de CadLink (clk…: las imagenes de las secciones y los EMF de los croquis) no cuenta: solo lo de la plantilla.
            Check($"{nombre}: no arrastra las fotos de la memoria modelo", partes.Keys.Count(k => k.StartsWith("word/media/") && !k.StartsWith("word/media/clk")) < 12,
                string.Join(", ", partes.Keys.Where(k => k.StartsWith("word/media/"))));
        }
    }

    /// <summary>El pie (footer) al que apunta un sectPr.</summary>
    private static string z0(string docx, string sect)
    {
        var id = System.Text.RegularExpressions.Regex.Match(sect, "footerReference w:type=\"default\" r:id=\"(\\w+)\"").Groups[1].Value;
        using var z = ZipFile.OpenRead(docx);
        string Leer(string n) { using var r = new StreamReader(z.GetEntry(n)!.Open()); return r.ReadToEnd(); }
        var t = System.Text.RegularExpressions.Regex.Match(Leer("word/_rels/document.xml.rels"), $"Id=\"{id}\"[^>]*Target=\"([^\"]+)\"").Groups[1].Value;
        return t.Length == 0 ? string.Empty : Leer("word/" + t);
    }

    private static string Normalizar(string ruta)
    {
        var pila = new List<string>();

        foreach (var p in ruta.Split('/'))
        {
            if (p == "..")
            {
                if (pila.Count > 0)
                {
                    pila.RemoveAt(pila.Count - 1);
                }
            }
            else if (p.Length > 0 && p != ".")
            {
                pila.Add(p);
            }
        }

        return string.Join("/", pila);
    }

    // ------------------------------------------------------------------ 4

    private static void Proyecto(string salida)
    {
        var carpeta = Path.Combine(salida, "Casa de prueba");
        var ruta = Path.Combine(carpeta, "Casa de prueba" + ArchivoMemoria.Extension);
        var p = ArchivoMemoria.Leer(ruta);
        Check("el proyecto se vuelve a abrir", p.Datos.Proyecto == "CASA HABITACIÓN DE PRUEBA" && p.Secciones.Count > 10);
        Check("los acentos se guardan legibles", File.ReadAllText(ruta).Contains("ANÁLISIS DE CARGAS"));
        Check("las rutas de los libros son relativas", p.Secciones.Where(s => s.Fuente is not null).All(s => !Path.IsPathRooted(s.Fuente!.Archivo)));

        // Mover: la zapata corrida sube antes de la losa de cimentacion.
        var zapata = p.Secciones.First(s => s.Plantilla == "zapata-corrida");
        var antes = p.Secciones.IndexOf(zapata);
        Check("subir una sección", EditorMemoria.Mover(p, zapata, -1) && p.Secciones.IndexOf(zapata) == antes - 1);
        var num = EditorMemoria.NumerarVisibles(p);
        Check("y se renumera: zapata 5.1", num[zapata] == "5.1");
        Check("la primera de un capítulo sube y pasa al capítulo anterior", EditorMemoria.Mover(p, zapata, -1)
            && EditorMemoria.NumerarVisibles(p)[zapata].StartsWith("4."));
        Check("y baja de regreso como primera del capítulo siguiente", EditorMemoria.Mover(p, zapata, +1)
            && EditorMemoria.NumerarVisibles(p)[zapata] == "5.1");

        // Mover un capitulo entero lleva sus secciones.
        var cim = p.Secciones.First(s => s.Plantilla == "cap:cimentacion");
        var hijos = EditorMemoria.Bloque(p, p.Secciones.IndexOf(cim)).Count;
        EditorMemoria.Mover(p, cim, -1);
        Check("un capítulo se mueve con sus secciones", EditorMemoria.Bloque(p, p.Secciones.IndexOf(cim)).Count == hijos
                                                       && p.Secciones[p.Secciones.IndexOf(cim) + 1] == zapata);

        // Quitar de la memoria (Incluir = false) no deja huecos en la numeracion.
        var cargas = p.Secciones.First(s => s.Plantilla == "cargas");
        cargas.Incluir = false;
        num = EditorMemoria.NumerarVisibles(p);
        Check("excluir una sección renumera las demás", !num.ContainsKey(cargas));

        // Capitulos a mano: el numero sale de donde se ponen, y aparecen en el indice.
        var m = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "PRUEBA" });
        var cap1 = m.Secciones.First(x => x.Plantilla == "cap:consideraciones");
        var propio = EditorMemoria.AgregarTitulo(m, cap1, 1, "ESTUDIO DE MECÁNICA DE SUELOS")!;
        var nm = EditorMemoria.NumerarVisibles(m);
        Check("un capítulo agregado después del 1 es el 2 y los demás se recorren",
            nm[propio] == "2" && nm[m.Secciones.First(x => x.Plantilla == "cap:analisis")] == "3", nm[propio]);
        var sec = EditorMemoria.AgregarTitulo(m, propio, 2, "SONDEOS")!;
        var sub = EditorMemoria.AgregarTitulo(m, sec, 3, "SONDEO 1")!;
        var sec2 = EditorMemoria.AgregarTitulo(m, sub, 2, "RESULTADOS")!;
        nm = EditorMemoria.NumerarVisibles(m);
        Check("sus secciones y subsecciones se numeran solas (2.1, 2.1.1, 2.2)",
            nm[sec] == "2.1" && nm[sub] == "2.1.1" && nm[sec2] == "2.2", $"{nm[sec]} {nm[sub]} {nm[sec2]}");
        Check("una subsección sin sección elegida no se agrega", EditorMemoria.AgregarTitulo(m, propio, 3, "X") is null);
        var alFinal = EditorMemoria.AgregarTitulo(m, m.Secciones.Last(), 1, "ANEXOS")!;
        Check("un capítulo agregado al final es el último", EditorMemoria.NumerarVisibles(m)[alFinal] == "8");
        EditorMemoria.Mover(m, propio, -1);
        nm = EditorMemoria.NumerarVisibles(m);
        Check("un capítulo se mueve con sus secciones y todo se renumera",
            nm[propio] == "1" && nm[sec] == "1.1" && nm[m.Secciones.First(x => x.Plantilla == "introduccion")] == "2.1");
        var armado = new ArmadorMemoria(salida).Armar(m);
        Check("los capítulos propios salen en el índice con sus secciones",
            armado.Indice.Any(t => t.Completo == "1. ESTUDIO DE MECÁNICA DE SUELOS") && armado.Indice.Any(t => t.Completo == "1.1.1 SONDEO 1")
            && armado.Indice.Any(t => t.Completo == "8. ANEXOS"));
        Check("y su portada lista sus secciones",
            armado.Cuerpo.OfType<BloqueTitulo>().First(t => t.Texto == "ESTUDIO DE MECÁNICA DE SUELOS").Contenido.Select(c => c.Texto)
                .SequenceEqual(new[] { "1.1 SONDEOS", "1.1.1 SONDEO 1", "1.2 RESULTADOS" }));
        var rutaPropio = Path.Combine(salida, "capitulos-propios.docx");
        GeneradorWord.Escribir(armado, rutaPropio);
        using (var z = ZipFile.OpenRead(rutaPropio))
        using (var r = new StreamReader(z.GetEntry("word/document.xml")!.Open()))
        {
            var x = r.ReadToEnd();
            Check("el Word trae los capítulos propios con su número y estilo de título",
                x.Contains(">1. ESTUDIO DE MECÁNICA DE SUELOS<") && x.Contains(">1.1.1 SONDEO 1<") && x.Contains(">8. ANEXOS<"));
        }

        // Un capitulo vacio no sale.
        var q = EditorMemoria.Nueva();
        Check("la portada de sistema de piso sale aunque esté vacía", EditorMemoria.Visibles(q).Any(s => s.Plantilla == "cap:piso"));
        var piso = q.Secciones.First(s => s.Plantilla == "cap:piso");
        piso.Titulo = "SISTEMA DE CUBIERTA";
        var hojaLosa = EditorMemoria.AgregarHoja(q, CatalogoMemoria.Buscar("losa-maciza"), @"hojas\x.xlsm", new[] { "RESUMEN" });
        Check("con otro nombre, la losa sigue entrando en ese capítulo (3.1)", EditorMemoria.NumerarVisibles(q)[hojaLosa] == "3.1"
            && EditorMemoria.Visibles(q).Any(s => s.Titulo == "SISTEMA DE CUBIERTA"));

        // Una memoria de antes: sus lugares vacios se quitan; lo que tiene algo se queda.
        var vieja2 = EditorMemoria.Nueva();
        EditorMemoria.Insertar(vieja2, "piso", new SeccionMemoria { Titulo = "DISEÑO DE LOSA MACIZA DE CONCRETO", Plantilla = "losa-maciza" });
        EditorMemoria.Insertar(vieja2, "elementos", new SeccionMemoria { Titulo = "DISEÑO DE CADENAS Y CASTILLOS", Plantilla = "cadenas", Texto = "algo" });
        Check("en una memoria de vieja2 se quitan los lugares vacíos y se quedan los que tienen algo",
            EditorMemoria.QuitarLugaresVacios(vieja2) && !vieja2.Secciones.Any(s => s.Plantilla == "losa-maciza")
            && vieja2.Secciones.Any(s => s.Plantilla == "cadenas"));

        // Version futura: mensaje claro.
        var futura = Path.Combine(salida, "futura" + ArchivoMemoria.Extension);
        File.WriteAllText(futura, "{\"Version\": 99}");

        try
        {
            ArchivoMemoria.Leer(futura);
            Check("una memoria de una versión más nueva se rechaza", false);
        }
        catch (InvalidDataException ex)
        {
            Check("una memoria de una versión más nueva se rechaza", ex.Message.Contains("versión") || ex.Message.Contains("version"));
        }
    }

    // ------------------------------------------------------------------ utilidades

    /// <summary>Un PNG de prueba (degradado) con las medidas pedidas.</summary>
    /// <summary>
    /// Un EMF minimo y valido: el encabezado (EMR_HEADER, 108 bytes, con su firma « EMF» y lo
    /// que mide en el papel en centesimas de mm) y el registro de fin (EMR_EOF).
    /// </summary>
    private static byte[] EmfDePrueba(int anchoCentMm, int altoCentMm)
    {
        var b = new byte[108 + 20];
        void Ent(int i, int v) => BitConverter.GetBytes(v).CopyTo(b, i);
        Ent(0, 1);                       // EMR_HEADER
        Ent(4, 108);                     // tamaño del encabezado
        Ent(16, 576); Ent(20, 864);      // Bounds (pixeles)
        Ent(32, anchoCentMm); Ent(36, altoCentMm); // Frame: derecha y abajo (izquierda y arriba en 0)
        Ent(40, 0x464D4520);             // « EMF»
        Ent(44, 0x00010000);             // version
        Ent(48, b.Length);               // tamaño del archivo
        Ent(52, 2);                      // registros
        Ent(56, 1);                      // objetos (handles)
        Ent(72, 1920); Ent(76, 1080);    // dispositivo en pixeles
        Ent(80, 508); Ent(84, 286);      // dispositivo en mm
        Ent(108, 14);                    // EMR_EOF
        Ent(112, 20);
        Ent(124, 20);
        return b;
    }

    private static byte[] Png(int ancho, int alto)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        void Trozo(string tipo, byte[] datos)
        {
            var largo = BitConverter.GetBytes(datos.Length);
            Array.Reverse(largo);
            ms.Write(largo);
            var t = Encoding.ASCII.GetBytes(tipo);
            ms.Write(t);
            ms.Write(datos);
            var crc = Crc(t.Concat(datos).ToArray());
            var c = BitConverter.GetBytes(crc);
            Array.Reverse(c);
            ms.Write(c);
        }

        var ihdr = new byte[13];
        Enumerable.Reverse(BitConverter.GetBytes(ancho)).ToArray().CopyTo(ihdr, 0);
        Enumerable.Reverse(BitConverter.GetBytes(alto)).ToArray().CopyTo(ihdr, 4);
        ihdr[8] = 8;
        ihdr[9] = 2;
        Trozo("IHDR", ihdr);

        var crudo = new MemoryStream();

        for (var y = 0; y < alto; y++)
        {
            crudo.WriteByte(0);

            for (var x = 0; x < ancho; x++)
            {
                crudo.WriteByte((byte)(x * 255 / ancho));
                crudo.WriteByte((byte)(y * 255 / alto));
                crudo.WriteByte(160);
            }
        }

        using var comp = new MemoryStream();

        using (var z = new ZLibStream(comp, CompressionLevel.Optimal, true))
        {
            crudo.Position = 0;
            crudo.CopyTo(z);
        }

        Trozo("IDAT", comp.ToArray());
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
}
