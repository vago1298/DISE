using CadLink.Memorias.Macros;

namespace CadLink.Pruebas;

// ============================================================================
//  [7] LAS MACROS CORREN EN CADLINK
//
//  Se leen las macros de cada libro de la empresa (sin Excel) y se comprueba que el Analizador
//  entiende todos sus modulos, que cada GoTo tiene su etiqueta a la vista y que el Interprete
//  corre VBA como Excel. Luego se corren macros de verdad de los libros sobre copias.
// ============================================================================

internal static class PruebaMacros
{
    public static void Todo(string carpetaHojas, Action<string, bool, string> check)
    {
        LeerTodas(carpetaHojas, check);
        ComoVba(check);
        ExcelEnCadLink(carpetaHojas, check);
        Botones(carpetaHojas, check);
        PruebaQuitarBlancos.Todo(carpetaHojas, check);
    }

    /// <summary>
    /// Lo que una macro escribe en el libro (valores, formulas, formato, combinadas, anchos,
    /// renglones ocultos, listas, nombres) queda en el archivo como lo dejaria Excel.
    /// </summary>
    private static void ExcelEnCadLink(string carpetaHojas, Action<string, bool, string> check3)
    {
        void check(string que, bool ok, string detalle = "") => check3(que, ok, detalle);

        var dir = Path.Combine(Path.GetTempPath(), "prueba-macros");
        Directory.CreateDirectory(dir);
        var copia = Path.Combine(dir, "excel-en-cadlink.xlsm");
        File.Copy(Path.Combine(carpetaHojas, "6. Cadenas y Castillos.xlsm"), copia, overwrite: true);
        var calc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
        var fmt = CadLink.Memorias.Excel.LibroConFormato.Abrir(copia);
        var hoja = fmt.Hojas[0].Nombre;
        var host = new AnfitrionDePrueba();
        var mod = Analizador.Leer("PruebaExcel", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "macros", "PruebaExcel.bas")), false);
        var resultados = new Dictionary<string, string>();
        string? falla = null;

        var hilo = new Thread(() =>
        {
            try
            {
                var excel = new ExcelVba(calc, fmt, ProyectoVba.Leer(copia), copia, host, hoja);
                var it = new Interprete(new[] { mod }, host) { Excel = excel, ObjetoDelModulo = excel.ObjetoDelModulo };
                excel.Interprete = it;

                foreach (var f in new[] { "Escribir", "Formato", "Nombres", "Buscar" })
                {
                    resultados[f] = Vba.ACadena(it.Correr(f));
                }
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 256 * 1024 * 1024);
        hilo.Start();
        hilo.Join();

        if (falla is not null)
        {
            check("Excel en CadLink: las macros de prueba corren", false, falla + " · " + string.Join(" / ", host.Bitacora.TakeLast(3)));
            return;
        }

        void Igual(string f, string esperado) =>
            check($"Excel en CadLink: {f} → {resultados[f]}", resultados[f] == esperado, "se esperaba " + esperado);

        Igual("Escribir", "10|=Z3+1|007|Double|2|10|7");
        Igual("Formato", "Verdadero|65280|10.000|$Z$10:$AB$10|20|Verdadero|-4138");
        Igual("Nombres", "10|15");
        Igual("Buscar", "Z4");

        var vba0 = LeerParteMacro(copia);
        calc.Guardar(copia);
        var c2 = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
        var f2 = CadLink.Memorias.Excel.LibroConFormato.Abrir(copia);
        var h2 = f2.Hoja(hoja)!;
        var e1 = f2.Estilos.Estilo(h2.EstiloEn(1, 26));
        var e3 = f2.Estilos.Estilo(h2.EstiloEn(3, 26));
        check("guardado: los valores y fórmulas de la macro quedan en el libro (Z2 = Z1*2 → 10; AA3 = Z3+1)",
            Equals(c2.Valor(hoja, 2, 26), 10.0) && c2.FormulaEscrita(hoja, 2, 26) is null && c2.EsFormula(hoja, 3, 27) && Equals(c2.Valor(hoja, 4, 26), "007"));
        check($"guardado: negrita, color de letra y de relleno, bordes y formato de número (Z1: {e1.Negrita}, {e1.ColorTexto}, {e1.Relleno}, {e1.Izquierdo.Estilo}, {e1.FormatoNumero})",
            e1.Negrita && e1.ColorTexto == "FF0000" && e1.Relleno == "00FF00" && e1.Izquierdo.Estilo == "thin" && e1.FormatoNumero == "0.000" && e1.Horizontal == "center");
        check($"guardado: el borde inferior grueso de Z3 ({e3.Abajo.Estilo})", e3.Abajo.Estilo == "medium");
        check("guardado: Z10:AB10 combinadas, columna Z de 20, renglón 30 oculto, renglón 31 de 40 pt",
            h2.Combinadas.Contains(new CadLink.Memorias.Excel.RangoCeldas(10, 26, 10, 28)) && Math.Abs(h2.AnchoColumna(26) - 20.7109375) < 1e-6
            && h2.FilasOcultas.Contains(30) && Math.Abs(h2.AltoFila(31) - 40) < 1e-9,
            $"combinadas {h2.Combinadas.Count}, ancho {h2.AnchoColumna(26)}, oculta {h2.FilasOcultas.Contains(30)}, alto {h2.AltoFila(31)}");
        var opciones = c2.Opciones(hoja, 1, 29);
        check($"guardado: la lista de AC1 (Validation.Add) da {string.Join("/", opciones ?? Array.Empty<string>())}", opciones is { Count: 2 } && opciones[0] == "SI");
        check("guardado: el nombre que agregó la macro (Names.Add) está en el libro", c2.NombresDefinidosParaPrueba().Any(n => n.Nombre == "prueba_macro"));
        check("guardado: las macros y botones del libro quedan intactos (vbaProject.bin igual)", vba0.SequenceEqual(LeerParteMacro(copia)));
    }

    private static byte[] LeerParteMacro(string ruta)
    {
        using var z = System.IO.Compression.ZipFile.OpenRead(ruta);
        using var s = z.GetEntry("xl/vbaProject.bin")!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Cada boton que CadLink corre, en una copia y sin ETABS: donde termina cada uno.</summary>
    public static int CorrerTodos(string carpetaHojas, string? filtro = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "prueba-macros", "todos");
        Directory.CreateDirectory(dir);
        var raros = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas, "*.xlsm").OrderBy(f => f).Where(f => filtro is null || Path.GetFileName(f).Contains(filtro, StringComparison.OrdinalIgnoreCase)))
        {
            var botones = CadLink.Memorias.Excel.BotonesMacro.Leer(ruta);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (hoja, lista) in botones)
            {
                foreach (var b in lista)
                {
                    if (!vistos.Add(b.Macro))
                    {
                        continue;
                    }

                    var copia = Path.Combine(dir, Path.GetFileName(ruta));
                    File.Copy(ruta, copia, overwrite: true);
                    var macros = MacrosDelLibro.Leer(copia);

                    if (macros.Revisar(b.Macro) is { } motivo)
                    {
                        continue;
                    }

                    var calc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
                    var fmt = CadLink.Memorias.Excel.LibroConFormato.Abrir(copia);
                    var host = new AnfitrionDePrueba { Boton = 7 };
                    host.Respuestas.Enqueue(null);
                    var r = macros.Correr(b.Macro, calc, fmt, copia, host, hoja);
                    var ultimo = host.Mensajes.Count > 0 ? host.Mensajes[^1].Replace("\r\n", " / ").Replace("\n", " / ") : string.Empty;

                    if (r.Estado != EstadoMacro.Terminada)
                    {
                        raros++;
                    }

                    Console.WriteLine($"{r.Estado,-11} {Path.GetFileNameWithoutExtension(ruta)[..Math.Min(18, Path.GetFileNameWithoutExtension(ruta).Length)],-18} {b.Nombre,-40} {r.Pasos,7} instr · {(r.Mensaje ?? ultimo).Replace("\n", " ")[..Math.Min(150, (r.Mensaje ?? ultimo).Length)]} {r.Donde}");

                    foreach (var aviso in host.Bitacora.Where(x => x.StartsWith("(aviso)", StringComparison.Ordinal)).Take(3))
                    {
                        Console.WriteLine("            " + aviso);
                    }
                }
            }
        }

        return raros;
    }

    /// <summary>Corre una macro en una copia del libro y cuenta que paso (para revisar a mano).</summary>
    public static int CorrerUna(string libro, string macro, string? hoja, string[] respuestas)
    {
        var dir = Path.Combine(Path.GetTempPath(), "prueba-macros");
        Directory.CreateDirectory(dir);
        var copia = Path.Combine(dir, Path.GetFileName(libro));
        File.Copy(libro, copia, overwrite: true);
        var calc = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
        var fmt = CadLink.Memorias.Excel.LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Console.WriteLine("revisar: " + (macros.Revisar(macro) ?? "se puede en CadLink"));
        var host = new AnfitrionDePrueba();

        foreach (var r in respuestas)
        {
            host.Respuestas.Enqueue(r);
        }

        var res = macros.Correr(macro, calc, fmt, copia, host, hoja);
        Console.WriteLine($"resultado: {res.Estado} · {res.Mensaje} · en {res.Donde} · {res.Tiempo.TotalSeconds:0.00} s · {res.Pasos} instrucciones");

        foreach (var m in host.Mensajes)
        {
            Console.WriteLine("  cuadro: " + m.Replace("\r\n", " / ").Replace("\n", " / "));
        }

        foreach (var b in host.Bitacora.Take(40))
        {
            Console.WriteLine("  bitácora: " + b);
        }

        if (calc.HayCambios)
        {
            calc.Guardar(copia);
            var otra = CadLink.Memorias.Calculo.LibroCalculo.Abrir(copia);
            var otroFmt = CadLink.Memorias.Excel.LibroConFormato.Abrir(copia);
            Console.WriteLine($"guardado y vuelto a leer: {otra.Formulas} fórmulas, {otroFmt.Hojas.Count} hojas → {copia}");
        }

        return res.Estado == EstadoMacro.Terminada ? 0 : 1;
    }

    /// <summary>Cada boton de los libros: si CadLink corre su macro, o que le falta (ningun boton se manda a Excel).</summary>
    private static void Botones(string carpetaHojas, Action<string, bool, string> check)
    {
        var total = 0;
        var enCadLink = 0;

        foreach (var ruta in Directory.GetFiles(carpetaHojas, "*.xlsm").OrderBy(f => f))
        {
            var macros = MacrosDelLibro.Leer(ruta);
            var botones = CadLink.Memorias.Excel.BotonesMacro.Leer(ruta);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (hoja, lista) in botones)
            {
                foreach (var b in lista)
                {
                    if (!vistos.Add(b.Macro))
                    {
                        continue;
                    }

                    total++;
                    var motivo = macros.Revisar(b.Macro);

                    if (motivo is null)
                    {
                        enCadLink++;
                    }

                    Console.WriteLine($"     {(motivo is null ? "CadLink" : "falta  ")} {Path.GetFileNameWithoutExtension(ruta)[..Math.Min(22, Path.GetFileNameWithoutExtension(ruta).Length)],-22} {b.Macro,-48} {motivo}");
                }
            }
        }

        check($"botones de los libros que CadLink corre sin Excel: {enCadLink} de {total}", enCadLink > 0, string.Empty);
    }

    /// <summary>Lo que hace el anfitrion en las pruebas: anota los cuadros y contesta los InputBox con lo que se le dio.</summary>
    internal sealed class AnfitrionDePrueba : IAnfitrionVba
    {
        public List<string> Mensajes { get; } = new();

        public List<string> Bitacora { get; } = new();

        public Queue<string?> Respuestas { get; } = new();

        public int Boton { get; set; } = 6;

        public Func<string, ObjetoExterno?>? Crea { get; set; }

        public Func<string?, string?, ObjetoExterno?>? Obtiene { get; set; }

        public int Mensaje(string texto, int botones, string titulo)
        {
            Mensajes.Add(texto);
            return (botones & 7) switch { 0 => 1, 1 => 1, 3 or 4 => Boton, _ => 1 };
        }

        public string? Pedir(string texto, string titulo, string porOmision)
        {
            Mensajes.Add("? " + texto);
            return Respuestas.Count > 0 ? Respuestas.Dequeue() : porOmision;
        }

        public void Estado(string? texto) => Bitacora.Add("estado: " + texto);

        public void Anotar(string linea) => Bitacora.Add(linea);

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => Crea?.Invoke(clase);

        public ObjetoExterno? Obtener(string? ruta, string? clase) => Obtiene?.Invoke(ruta, clase);

        public Type? Tipo(string nombre) => null;

        public IEnumerable<Type> QuienDeclara(string miembro) => Array.Empty<Type>();
    }


    /// <summary>Que el interprete corre VBA como VBA (los resultados son los de Excel).</summary>
    private static void ComoVba(Action<string, bool, string> check)
    {
        var ruta = Path.Combine(AppContext.BaseDirectory, "macros", "Prueba.bas");
        var mod = Analizador.Leer("Prueba", File.ReadAllText(ruta), false);
        var host = new AnfitrionDePrueba();
        var it = new Interprete(new[] { mod }, host);

        void Igual(string que, string macro, string esperado)
        {
            object? r;

            try
            {
                r = it.Correr(macro);
            }
            catch (Exception e)
            {
                check(que, false, e.GetType().Name + ": " + e.Message + " en " + it.Donde);
                return;
            }

            var t = Vba.ACadena(r);
            check($"{que}: {t}", t == esperado, "se esperaba " + esperado + (host.Bitacora.Count > 0 ? " · " + string.Join(" / ", host.Bitacora.TakeLast(3)) : string.Empty));
        }

        Igual("VBA: ByRef, parentesis y argumentos con nombre", "PruebaByRef", "16,5");
        Igual("VBA: arreglos, ReDim Preserve, 2 dimensiones, Split", "PruebaArreglos", "1.5;3;4.5;0;9;|2|7|2");
        Igual("VBA: On Error Resume Next, Err, On Error GoTo y Resume", "PruebaErrores", "11:13:1234=mio");
        Igual("VBA: GoTo como continue, Exit Do", "PruebaSaltos", "135xx");
        Igual("VBA: Type del usuario (copia al asignar, With, arreglo adentro)", "PruebaTipos", "1.5/9/42/3/P");
        Igual("VBA: Scripting.Dictionary y Collection", "PruebaObjetos", "b=12;a=1;2dosuno|2|Dictionary|Falso");
        Igual("VBA: textos, Format, Val, Round bancario, \\ y Mod, Like, Join", "PruebaTextos",
            "HOLA|Mundo|6|H0la Mund0|1,234.50|25.6%|12.5|24|2|31|si|x+y+z|Verdadero|17");
        Igual("VBA: conversiones (Long, Integer), ^, Variant, True, And, CStr(True), recursion", "PruebaNumeros", "4|2|1024|8|0|1|Verdadero|3628800|42");

        foreach (var (v, esperado, macro) in new (object, string, string)[]
                 {
                     (2, "uno-dos", "PruebaSelect"), (4, "tres-cinco", "PruebaSelect"), (500, "grande", "PruebaSelect"), (50, "otro", "PruebaSelect"),
                     ("c", "letra", "PruebaSelectTexto"), ("NO", "respuesta", "PruebaSelectTexto"), ("z", "otro", "PruebaSelectTexto"),
                 })
        {
            var r = Vba.ACadena(it.Correr(macro, v));
            check($"VBA: Select Case {v} → {r}", r == esperado, "se esperaba " + esperado);
        }

        it.Correr("Contar");
        it.Correr("Contar");
        check("VBA: las variables del módulo duran de una macro a otra (como en Excel)", Vba.ALong(it.Correr("Contador")) == 2, string.Empty);
    }

    /// <summary>Las macros de todos los libros: se leen todas y se dice cuantas y cuales no.</summary>
    public static void LeerTodas(string carpetaHojas, Action<string, bool, string> check)
    {
        var modulos = 0;
        var renglones = 0;
        var procs = 0;
        var fallas = new List<string>();
        var saltos = new List<string>();

        foreach (var ruta in Directory.GetFiles(carpetaHojas, "*.xlsm").OrderBy(f => f))
        {
            var fuentes = ProyectoVba.Leer(ruta);

            foreach (var m in fuentes.Modulos)
            {
                modulos++;
                renglones += m.Codigo.Split('\n').Length;

                try
                {
                    var mod = Analizador.Leer(m.Nombre, m.Codigo, m.EsDocumento);
                    procs += mod.Procedimientos.Count;

                    foreach (var p in mod.Procedimientos.Values)
                    {
                        RevisarSaltos(p, saltos);
                    }
                }
                catch (ErrorDeSintaxis e)
                {
                    fallas.Add($"{Path.GetFileName(ruta)} / {m.Nombre}: {e.Message}");
                }
            }
        }

        foreach (var f in fallas.Take(30))
        {
            Console.WriteLine("     " + f);
        }

        foreach (var s in saltos.Take(30))
        {
            Console.WriteLine("     salto: " + s);
        }

        check($"las macros de los libros se leen sin Excel: {modulos} módulos, {renglones} renglones, {procs} procedimientos", fallas.Count == 0 && modulos > 150,
            fallas.Count + " módulos no se entienden");
        check("cada GoTo / On Error GoTo / Resume tiene su etiqueta en su bloque o en uno que lo contiene", saltos.Count == 0, saltos.Count + " saltos sin etiqueta a la vista");
    }

    /// <summary>Que cada salto llegue a una etiqueta del bloque donde esta o de uno que lo contiene.</summary>
    private static void RevisarSaltos(Procedimiento p, List<string> saltos)
    {
        void Bloque(List<Instr> b, List<List<Instr>> pila)
        {
            pila.Add(b);

            foreach (var i in b)
            {
                string? etiqueta = i switch
                {
                    SIrA g => g.Etiqueta,
                    SEnError { Modo: ModoEnError.IrAEtiqueta } e => e.Etiqueta,
                    SReanudar { Etiqueta: { } r } => r,
                    _ => null,
                };

                // On Error GoTo: el manejador se busca desde el bloque donde paso el error, que
                // puede ser cualquiera: basta que este en el cuerpo del procedimiento.
                var dondeBuscar = i is SEnError ? new List<List<Instr>> { p.Cuerpo } : pila;

                if (etiqueta is not null && !dondeBuscar.Any(bl => bl.OfType<SEtiqueta>().Any(e => string.Equals(e.Nombre, etiqueta, StringComparison.OrdinalIgnoreCase))))
                {
                    saltos.Add($"{p}: «{etiqueta}» (renglón {i.Renglon})");
                }

                switch (i)
                {
                    case SSi s:
                        foreach (var (_, c) in s.Ramas)
                        {
                            Bloque(c, pila);
                        }

                        if (s.Sino is not null)
                        {
                            Bloque(s.Sino, pila);
                        }

                        break;
                    case SSeleccionar s:
                        foreach (var (_, c) in s.Casos)
                        {
                            Bloque(c, pila);
                        }

                        if (s.Sino is not null)
                        {
                            Bloque(s.Sino, pila);
                        }

                        break;
                    case SPara s:
                        Bloque(s.Cuerpo, pila);
                        break;
                    case SParaCada s:
                        Bloque(s.Cuerpo, pila);
                        break;
                    case SHacer s:
                        Bloque(s.Cuerpo, pila);
                        break;
                    case SCon s:
                        Bloque(s.Cuerpo, pila);
                        break;
                }
            }

            pila.RemoveAt(pila.Count - 1);
        }

        Bloque(p.Cuerpo, new List<List<Instr>>());
    }
}
