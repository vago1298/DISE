using System.Globalization;
using System.Text;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;

// ============================================================================
//  CUANTOS PISOS LEEN Y ENSEÑAN LAS MACROS (ronda 10)
//
//  El usuario: «no sé por qué las macros de todo no leen que tengo 7 stories en ETABS, siempre me da 5 stories;
//  compón de que sea para n stories». Las macros leen todos los pisos (GetStories y las tablas de ETABS) y los
//  escriben todos; lo que pasaba es que las tablas del libro de sismo venían del ejemplo de 5 niveles con los
//  renglones de los de arriba OCULTOS (MOMENTOS TORSIONANTES DINAMICO, DESPLAZAMIENTOS HORIZONTALES, CÁLCULO DE
//  TORSIÓN), y CÁLCULO DE TORSIÓN no tomaba la cortante de los niveles 7 a 10. tools/sismo_pisos.py lo arregla en el
//  libro (las macros muestran los renglones de los niveles del modelo, hasta lo que tiene cada tabla, y avisan si
//  hay más).
//
//  Aquí, con modelos de 3, 7, 10 y 15 pisos, todos los botones del libro de sismo, como el usuario que sigue
//  adelante, y lo que queda en cada hoja: cuántos niveles escribió cada macro y cuántos renglones se ven. Y que el
//  cuadro «Confirmar» de «OBTENCIÓN DE IRREGULARIDADES» ya no sale en CadLink (RespuestasDeCadLink) y la macro
//  guarda su respaldo igual.
//
//  dotnet run --no-build -- pisos-volcar [N...]: lo mismo, pero vuelca las hojas a $TMPDIR/prueba-macros-etabs/pisos/
//  sismo-N.txt (para ver qué escribió cada macro).
// ============================================================================

internal static class PruebaPisos
{
    internal const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";

    private const string Mtd = "MOMENTOS TORSIONANTES DINAMICO";
    private const string Cdt = "CÁLCULO DE TORSIÓN";
    private const string Desp = "DESPLAZAMIENTOS HORIZONTALES";

    private static readonly string[] HojasGrandes = { "ESPECTRO (ER) MOC 2015", "ESPECTRO (EPR) MOC 2015 ", "DATOS", "Tablas", "BASEDATOS", "ESPECTRO NTC 2023" };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    /// <summary>Lo que dejó una corrida de todos los botones: los cuadros de cada botón y el libro guardado.</summary>
    private sealed record Corrida(string Copia, Dictionary<string, List<string>> Cuadros, List<string> Bitacora, List<string> Fallas);

    private static Corrida CorrerTodos(string hojas, string dir, int n)
    {
        var copia = Path.Combine(dir, $"sismo-{n}.xlsm");
        File.Copy(Path.Combine(hojas, LibroSismo), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Inventario.ModeloDePrueba(n);
        var cuadros = new Dictionary<string, List<string>>();
        var bitacora = new List<string>();
        var fallas = new List<string>();

        foreach (var (hoja, lista) in BotonesMacro.Leer(copia).OrderBy(kv => fmt.Hojas.ToList().FindIndex(h => h.Nombre == kv.Key)))
        {
            foreach (var b in lista.OrderBy(b => b.Fila1).ThenBy(b => b.Columna1))
            {
                var host = new Anfitrion();
                var r = macros.Correr(b.Nombre, calc, fmt, copia, host, hoja, (b.Fila1, b.Columna1));
                cuadros[$"{hoja} · {b.Texto.Replace('\n', ' ').Trim()}"] = host.Mensajes.Select(m => m.Replace("\r\n", " / ").Replace('\n', ' ')).ToList();
                bitacora.AddRange(host.Bitacora);

                if (r.Estado != EstadoMacro.Terminada)
                {
                    fallas.Add($"{hoja} · {b.Nombre}: {r.Estado} {r.Mensaje} {r.Donde}");
                }
            }
        }

        calc.Guardar(copia);
        return new Corrida(copia, cuadros, bitacora, fallas);
    }

    public static int Volcar(string hojas, string salida, IEnumerable<int> pisos)
    {
        var dir = Path.Combine(salida, "pisos");
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify));

        foreach (var n in pisos)
        {
            var c = CorrerTodos(hojas, dir, n);
            var sb = new StringBuilder();

            foreach (var (boton, textos) in c.Cuadros)
            {
                var linea = $"{boton}: {string.Join(" | ", textos)}";
                Console.WriteLine("  " + (linea.Length > 400 ? linea[..400] + "…" : linea));
                sb.AppendLine("## " + linea);
            }

            var leido = LibroCalculo.Abrir(c.Copia);
            var fmt = LibroConFormato.Abrir(c.Copia);

            foreach (var h in leido.Hojas.Where(h => !HojasGrandes.Contains(h.Nombre)))
            {
                sb.AppendLine("==== " + h.Nombre + " · ocultos: " + string.Join(",", fmt.Hoja(h.Nombre)?.FilasOcultas.OrderBy(x => x) ?? Enumerable.Empty<int>()));

                foreach (var ((f, col), v) in leido.Valores(h.Nombre, new RangoCeldas(1, 1, 400, 40)).OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna))
                {
                    var t = v is double d ? d.ToString("0.####", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

                    if (t.Length > 0)
                    {
                        sb.Append(LibroConFormato.NombreColumna(col)).Append(f).Append('=').Append(t.Length > 80 ? t[..80] : t).Append('\n');
                    }
                }
            }

            File.WriteAllText(Path.Combine(dir, $"sismo-{n}.txt"), sb.ToString());
            Console.WriteLine($"[pisos] {n} pisos: {Path.Combine(dir, $"sismo-{n}.txt")}");
        }

        return 0;
    }

    /// <summary>La prueba: los botones del libro de sismo con 3, 7, 10 y 15 pisos (y la tabla del reporte en la consola).</summary>
    public static void Todo(string hojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        var dir = Path.Combine(salida, "pisos");
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify));
        var tabla = new List<string> { "| Pisos del modelo | IRREGULARIDADES | STORY SHEARS | CENTER OF MASS | MOMENTOS TORS. DIN. (se ven) | CÁLCULO DE TORSIÓN (se ven, N =) | DESPLAZAMIENTOS (se ven) |" };

        foreach (var n in new[] { 3, 7, 10, 15 })
        {
            Console.WriteLine($"[{LibroSismo}] todos los botones con un modelo de {n} pisos");
            var c = CorrerTodos(hojas, dir, n);
            var calc = LibroCalculo.Abrir(c.Copia);
            var fmt = LibroConFormato.Abrir(c.Copia);
            string V(string hoja, int f, int col) => calc.Valor(hoja, f, col) is { } v ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;
            double D(string hoja, int f, int col) => calc.Valor(hoja, f, col) is double d ? d : 0;
            HashSet<int> Ocultos(string hoja) => fmt.Hoja(hoja)?.FilasOcultas ?? new HashSet<int>();
            var hasta10 = Math.Min(n, 10);
            var hasta12 = Math.Min(n, 12);
            Check($"{n} pisos: los 18 botones terminan", c.Fallas.Count == 0, string.Join(" | ", c.Fallas));

            // IRREGULARIDADES: la macro rehace la tabla con los niveles del modelo, sin preguntar en CadLink.
            var obtencion = c.Cuadros.GetValueOrDefault("IRREGULARIDADES · OBTENCIÓN DE IRREGULARIDADES") ?? new List<string>();
            var irr = Enumerable.Range(9, n).Select(f => V("IRREGULARIDADES", f, 3)).ToList();
            var primero = obtencion.LastOrDefault()?.Split('/')[0].Trim();
            var niveles = string.Join(", ", irr);
            Check($"{n} pisos: «OBTENCIÓN DE IRREGULARIDADES» (el botón ya se llama así) rehace la tabla con {n} niveles: «{primero}»; condición 4: {niveles}",
                obtencion.Any(m => m.StartsWith($"Tabla construida y rellenada con {n} niveles.", StringComparison.Ordinal))
                && irr.SequenceEqual(Enumerable.Range(1, n).Reverse().Select(i => i.ToString(CultureInfo.InvariantCulture))) && V("IRREGULARIDADES", 9 + n, 3) != "0",
                string.Join(" | ", obtencion));
            Check($"{n} pisos: en CadLink no sale el cuadro «SE REEMPLAZA el rango B:I…» (lo contesta CadLink con Sí, y queda en la bitácora) y la macro deja su respaldo en IRREG_RESPALDO",
                obtencion.All(m => !m.Contains("SE REEMPLAZA", StringComparison.Ordinal))
                && c.Bitacora.Any(b => b.Contains("contestado por CadLink (Sí)", StringComparison.Ordinal) && b.Contains("SE REEMPLAZA el rango B:I", StringComparison.Ordinal))
                && V("IRREG_RESPALDO", 1, 2) == "CONDICIONES DE REGULARIDAD", string.Join(" | ", obtencion));

            // STORY SHEARS y CENTER OF MASS: los escriben las macros, todos.
            Check($"{n} pisos: «FUERZA CORTANTE» escribe los {n} en STORY SHEARS (B2 = {V("STORY SHEARS", 2, 2)}, Story1 a Story{n})",
                V("STORY SHEARS", 2, 2) == n.ToString(CultureInfo.InvariantCulture)
                && Enumerable.Range(1, n).All(i => V("STORY SHEARS", 2 + i, 1) == "Story" + i.ToString(CultureInfo.InvariantCulture)));
            var cm = Enumerable.Range(2, n + 2).Count(f => V("CENTER OF MASS AND RIGIDITY", f, 1).StartsWith("Story", StringComparison.Ordinal));
            Check($"{n} pisos: «CENTRO DE MASAS Y RIGIDECES» escribe los {n} en CENTER OF MASS AND RIGIDITY ({cm})", cm == n);

            // MOMENTOS TORSIONANTES DINAMICO: seis bloques de 10 (del nivel 10 al 1); se ven los del modelo.
            var bloques = new[] { 7, 22, 36, 50, 65, 79 };
            var vistos = bloques.Select(b => Enumerable.Range(0, 10).Count(i => !Ocultos(Mtd).Contains(b + i))).ToList();
            var cortantes = Enumerable.Range(0, 10).Count(i => D(Mtd, 31 - i, 3) > 0);
            Check($"{n} pisos: {Mtd}: se ven {string.Join("/", vistos.Distinct())} renglones por bloque (los niveles 1 a {hasta10}) y {cortantes} niveles tienen su cortante",
                vistos.All(v => v == hasta10) && cortantes == hasta10
                && bloques.All(b => Enumerable.Range(0, 10).All(i => Ocultos(Mtd).Contains(b + i) == (10 - i > hasta10))));

            // CÁLCULO DE TORSIÓN: dos bloques de 10; se ven los del modelo, con su cortante, y N = los niveles.
            var cdtVistos = new[] { 6, 19 }.Select(b => Enumerable.Range(0, 10).Count(i => !Ocultos(Cdt).Contains(b + i))).ToList();
            var cdtX = Enumerable.Range(0, 10).Count(i => D(Cdt, 15 - i, 6) > 0);
            var cdtY = Enumerable.Range(0, 10).Count(i => D(Cdt, 28 - i, 15) > 0);
            Check($"{n} pisos: {Cdt}: N = {V(Cdt, 3, 2)}, se ven {string.Join("/", cdtVistos.Distinct())} renglones por bloque y {cdtX} (X) y {cdtY} (Y) niveles tienen su cortante",
                V(Cdt, 3, 2) == n.ToString(CultureInfo.InvariantCulture) && cdtVistos.All(v => v == hasta10) && cdtX == hasta10 && cdtY == hasta10
                && Enumerable.Range(0, 10).All(i => (D(Cdt, 15 - i, 6) - D(Mtd, 31 - i, 3)) is > -1e-9 and < 1e-9));

            // DESPLAZAMIENTOS HORIZONTALES: cuatro tablas de 12 entrepisos; se ven los del modelo; los encabezados se quedan.
            var desp = new[] { 8, 23, 43, 57 }.Select(b => Enumerable.Range(0, 12).Count(i => !Ocultos(Desp).Contains(b + i))).ToList();
            var alturas = new[] { 8, 23, 43, 57 }.Select(b => Enumerable.Range(0, 12).Count(i => D(Desp, b + i, 4) > 0)).ToList();
            var cuadroDesp = string.Join(" ", c.Cuadros.GetValueOrDefault($"{Desp} · DISTORSIONES SERVICIO Y COLAPSO ETABS") ?? new List<string>());
            Check($"{n} pisos: {Desp}: se ven {string.Join("/", desp.Distinct())} renglones por tabla con {string.Join("/", alturas.Distinct())} alturas, y los encabezados siguen (C22 «{V(Desp, 22, 3)}», C56 «{V(Desp, 56, 3)}»)",
                desp.All(v => v == hasta12) && alturas.All(v => v == hasta12) && V(Desp, 22, 3) == "ENTREPISO" && V(Desp, 42, 3) == "ENTREPISO" && V(Desp, 56, 3) == "ENTREPISO"
                && V(Desp, 22, 4) == "ALTURA (m)" && V(Desp, 56, 4) == "ALTURA (m)" && cuadroDesp.Contains($"{hasta12} niveles.", StringComparison.Ordinal)
                && cuadroDesp.Contains("AVISO: el modelo tiene", StringComparison.Ordinal) == (n > 12), cuadroDesp);

            var cuadroCortante = string.Join(" ", c.Cuadros.GetValueOrDefault($"{Mtd} · FUERZA CORTANTE ETABS") ?? new List<string>());
            Check($"{n} pisos: «FUERZA CORTANTE» avisa {(n > 10 ? "que las tablas tienen 10 renglones" : "nada de más")}",
                cuadroCortante.Contains("AVISO: el modelo tiene", StringComparison.Ordinal) == (n > 10), cuadroCortante);
            tabla.Add($"| {n} | {irr.Count(x => x.Length > 0)} | {V("STORY SHEARS", 2, 2)} | {cm} | {vistos[0]} | {cdtVistos[0]}, N = {V(Cdt, 3, 2)} | {desp[0]} |");
        }

        Console.WriteLine(string.Join("\n", tabla));
        File.WriteAllLines(Path.Combine(dir, "tabla.md"), tabla);
    }
}
