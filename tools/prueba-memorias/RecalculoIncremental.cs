using System.Globalization;
using System.IO.Compression;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [17] AL ESCRIBIR UN DATO SOLO SE RECALCULA LO QUE DEPENDE DE EL, Y DA LO MISMO
//
//  Cada libro de Plantillas/Hojas se abre dos veces: uno calcula como ahora (solo lo que depende del
//  dato que se escribio, LibroCalculo.SoloLoQueDepende) y el otro como antes (cada dato vuelve a
//  calcular todo, y despues de cada dato se recalcula el libro entero). Se escriben los mismos datos al
//  azar (numeros dentro de su rango, opciones de sus listas, alguno vacio) en los datos de la app de sus
//  hojas visibles; despues de cada uno se arma la app de esa hoja (como la ventana: asi quedan formulas
//  al dia de antes) y se comparan todas las celdas de todas las hojas, tambien las ocultas. Luego se
//  guardan los dos y se comparan los archivos, y la pagina que arma el camino rapido (los valores que se
//  le mandan dato tras dato) contra la del calculo de antes (la misma historia: los mismos datos y las
//  mismas apps armadas) y contra la que se arma de cero (otro libro abierto, los mismos datos escritos).
//
//  La de cero se compara en sus valores y su firma, no letra por letra: «¿de donde sale?» guarda por
//  libro lo que no cambia con los datos (ExplicacionDeHoja) y unos pocos nombres cortos salen de textos
//  que si cambian (TRABE: «req. 3»); armada de cero los toma de ahora. Eso no depende de como se calcula.
// ============================================================================

internal static class PruebaIncremental
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly RangoCeldas TodaLaHoja = new(1, 1, 1048576, 16384);

    /// <summary>Un dato de la app: hoja, celda, el valor de ahora y sus opciones.</summary>
    private sealed record Dato(string Hoja, int Fila, int Columna, string Crudo, IReadOnlyList<string>? Opciones);

    public static void Todo(string carpetaHojas, Action<string, bool, string> check, int ediciones = 12, string? soloLibro = null)
    {
        var salida = Path.Combine(Path.GetTempPath(), "prueba-memorias", "incremental");
        Directory.CreateDirectory(salida);
        var libros = Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            .Where(f => soloLibro is null || Path.GetFileName(f).Contains(soloLibro, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => new FileInfo(f).Length).ToList();
        var totalDatos = 0;
        var totalCeldas = 0L;
        var ahorro = new List<string>();

        foreach (var ruta in libros)
        {
            var nombre = Path.GetFileName(ruta);
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var copiaA = Path.Combine(salida, "rapido - " + nombre);
            var copiaB = Path.Combine(salida, "completo - " + nombre);
            File.Copy(ruta, copiaA, overwrite: true);
            File.Copy(ruta, copiaB, overwrite: true);
            var a = LibroCalculo.Abrir(copiaA);
            var b = LibroCalculo.Abrir(copiaB);
            b.SoloLoQueDepende = false;
            var formato = LibroConFormato.Abrir(copiaA);
            var formatoB = LibroConFormato.Abrir(copiaB);
            var visibles = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();

            // Los datos de la app de cada hoja visible (armarla deja formulas al dia, como en la ventana).
            var datos = new List<Dato>();

            foreach (var hoja in visibles)
            {
                var app = AppDeHoja.Armar(a, formato, hoja, nombre);
                datos.AddRange(app.Celdas.Where(c => c.EsDato && !c.Crudo.StartsWith('=') && (c.Opciones is { Count: >= 2 } || double.TryParse(c.Crudo, NumberStyles.Float, Inv, out _)))
                    .Select(c => new Dato(hoja, c.Fila, c.Columna, c.Crudo, c.Opciones)));
            }

            if (datos.Count == 0)
            {
                Console.WriteLine($"        {nombre}: sin datos que escribir");
                continue;
            }

            // Las dos maneras dan lo mismo al abrir (antes de escribir nada).
            var (iguales0, distintas0, ejemplo0) = Comparar(a, b);
            var azar = new Random(nombre.Aggregate(17, (h, ch) => h * 31 + ch));
            var malos = new List<string>();
            var celdas = (long)iguales0;
            var invalidadas = new List<int>();

            if (distintas0 > 0)
            {
                malos.Add($"al abrir: {distintas0} distintas ({ejemplo0})");
            }

            // El camino rapido de la pagina: la hoja del primer dato, sus valores mandados dato tras dato.
            var hojaPagina = datos[0].Hoja;
            var pagina = new Dictionary<string, string>();
            var paginaB = new Dictionary<string, string>();
            GeneradorApp.Valores(AppDeHoja.Armar(a, formato, hojaPagina, nombre), pagina);

            foreach (var hoja in visibles)
            {
                AppDeHoja.Armar(b, formatoB, hoja, nombre);
            }

            GeneradorApp.Valores(AppDeHoja.Armar(b, formatoB, hojaPagina, nombre), paginaB);
            var escritos = new List<(string Hoja, int Fila, int Columna, string Valor)>();

            for (var i = 0; i < ediciones; i++)
            {
                var d = datos[azar.Next(datos.Count)];
                var valor = Otro(d, azar);
                a.Escribir(d.Hoja, d.Fila, d.Columna, valor, out _);
                b.Escribir(d.Hoja, d.Fila, d.Columna, valor, out _);
                escritos.Add((d.Hoja, d.Fila, d.Columna, valor));
                invalidadas.Add(a.InvalidadasConElUltimoDato);

                // Como la ventana: la app de la hoja del dato (lo de las demas hojas queda a medias). Lo mismo con
                // el de antes, para que su «¿de donde sale?» tenga la misma historia.
                AppDeHoja.Armar(a, formato, d.Hoja, nombre);
                GeneradorApp.Valores(AppDeHoja.Armar(a, formato, hojaPagina, nombre), pagina);
                AppDeHoja.Armar(b, formatoB, d.Hoja, nombre);
                GeneradorApp.Valores(AppDeHoja.Armar(b, formatoB, hojaPagina, nombre), paginaB);

                // El de antes, entero; el rapido da lo que se le pide (lo que no se pidio al armar se calcula ahora).
                b.Recalcular();
                var (ig, dist, ej) = Comparar(a, b);
                celdas += ig;

                if (dist > 0 && malos.Count < 5)
                {
                    malos.Add($"dato {i + 1} ({d.Hoja}!{LibroConFormato.NombreColumna(d.Columna)}{d.Fila} = «{valor}»): {dist} distintas ({ej})");
                }
            }

            totalDatos += ediciones;
            totalCeldas += celdas;
            check($"«{nombre}»: con {ediciones} datos al azar, recalcular solo lo que depende de cada uno da lo mismo que recalcular el libro entero, celda por celda en sus {a.Hojas.Count} hojas (también las ocultas)",
                malos.Count == 0, string.Join(" | ", malos));

            // Guardar: lo que falta se calcula al guardar y los dos archivos quedan iguales.
            a.Guardar(copiaA);
            b.Guardar(copiaB);
            var distintasArchivo = PartesDistintas(copiaA, copiaB);
            check($"«{nombre}»: guardado por el camino rápido, el archivo tiene lo mismo que guardado recalculando todo (cada hoja del archivo igual)",
                distintasArchivo.Count == 0, string.Join(", ", distintasArchivo.Take(5)));

            // La pagina: lo que tiene despues de todos los valores mandados es lo que tendria con el calculo de
            // antes (letra por letra, tambien la pagina entera) y lo que tendria armada de cero (sus valores).
            var appRapida = AppDeHoja.Armar(a, formato, hojaPagina, nombre);
            var appAntes = AppDeHoja.Armar(b, formatoB, hojaPagina, nombre);
            var htmlRapido = GeneradorApp.Html(appRapida, nombre, visibles, false);
            var htmlAntes = GeneradorApp.Html(appAntes, nombre, visibles, false);
            var distintosAntes = paginaB.Where(kv => !pagina.TryGetValue(kv.Key, out var x) || x != kv.Value).Select(kv => kv.Key)
                .Concat(pagina.Keys.Where(k => !paginaB.ContainsKey(k))).ToList();

            if (distintosAntes.Count > 0 || htmlRapido != htmlAntes)
            {
                File.WriteAllText(Path.Combine(salida, nombre + " - rapida.html"), htmlRapido);
                File.WriteAllText(Path.Combine(salida, nombre + " - antes.html"), htmlAntes);
            }

            check($"«{nombre}» · {hojaPagina}: la página por el camino rápido (los valores que cambiaron, dato tras dato) y la página entera salen iguales que con el cálculo de antes",
                distintosAntes.Count == 0 && htmlRapido == htmlAntes && appRapida.Firma == appAntes.Firma,
                $"valores distintos {distintosAntes.Count} ({string.Join(", ", distintosAntes.Take(4))})" + (htmlRapido == htmlAntes ? string.Empty : " · la página entera no es la misma"));

            var deCero = LibroCalculo.Abrir(ruta);

            foreach (var (h, f, c, v) in escritos)
            {
                deCero.Escribir(h, f, c, v, out _);
            }

            var appCero = AppDeHoja.Armar(deCero, LibroConFormato.Abrir(ruta), hojaPagina, nombre);
            var paginaCero = new Dictionary<string, string>();
            GeneradorApp.Valores(appCero, paginaCero);
            var celdasCero = appCero.Celdas.Select(c => ExplicacionDeHoja.Id(c.Fila, c.Columna)).ToHashSet();
            // Lo que muestra cada celda (texto, dato y estado); la D/C que va detras depende de que celdas cuenta
            // «¿de donde sale?» como revision (ver arriba).
            static string Visible(string huella) => string.Join("\u0001", huella.Split('\u0001').Take(3));
            var distintosCero = paginaCero.Where(kv => celdasCero.Contains(kv.Key) && (!pagina.TryGetValue(kv.Key, out var x) || Visible(x) != Visible(kv.Value)))
                .Select(kv => kv.Key).ToList();
            check($"«{nombre}» · {hojaPagina}: y con lo mismo que armada de cero (otro libro abierto, los mismos datos): cada dato y resultado, y la firma",
                distintosCero.Count == 0 && appRapida.Firma == appCero.Firma,
                $"distintos {distintosCero.Count} ({string.Join(", ", distintosCero.Take(4).Select(k => k + ": «" + pagina.GetValueOrDefault(k) + "» / «" + paginaCero[k] + "»"))})"
                + (appRapida.Firma == appCero.Firma ? string.Empty : " · la firma no es la misma"));

            var sinTodas = invalidadas.Where(x => x >= 0).ToList();
            ahorro.Add($"{nombre}: {a.Formulas:N0} fórmulas; con cada dato dejaron de estar al día {(sinTodas.Count == 0 ? "todas" : $"{sinTodas.Min():N0} a {sinTodas.Max():N0}")}" +
                       (sinTodas.Count < invalidadas.Count ? $" ({invalidadas.Count - sinTodas.Count} datos fuera de lo que ocupaba la hoja: todas)" : string.Empty) +
                       $" · {reloj.Elapsed.TotalSeconds:0.0} s");
        }

        foreach (var x in ahorro)
        {
            Console.WriteLine("        " + x);
        }

        check($"en total: {totalDatos} datos al azar en {libros.Count} libros, {totalCeldas:N0} celdas comparadas", totalDatos > 0, string.Empty);

        if (soloLibro is null || "2. ANALISIS DE CARGAS.xlsm".Contains(soloLibro, StringComparison.OrdinalIgnoreCase))
        {
            GuardarConElFiltroDeCargas(carpetaHojas, salida, check);
        }
    }

    /// <summary>
    /// El filtro de CARGAS (su Worksheet_Change corre AplicarFiltro, que hace «wa.Rows.Hidden = False» y oculta
    /// los usos sin marcar): al guardar ya no se escribe un renglon por cada uno de los 1 048 576 de ANALISIS, lo
    /// que oculta y lo que vuelve a mostrar llega al archivo, y lo que no cambio se copia tal cual (las macros).
    /// </summary>
    private static void GuardarConElFiltroDeCargas(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        var origen = Path.Combine(carpetaHojas, "2. ANALISIS DE CARGAS.xlsm");
        var copia = Path.Combine(salida, "filtro de cargas.xlsm");
        File.Copy(origen, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        CadLink.Memorias.Macros.MacrosDelLibro macros;

        using (var fs = File.OpenRead(copia))
        {
            macros = CadLink.Memorias.Macros.MacrosDelLibro.Leer(fs);
        }

        var codigo = macros.Fuentes.HojaPorCodigo.First(kv => kv.Value == "CARGAS").Key;
        var anfitrion = new PruebaMacros.AnfitrionDePrueba { Boton = 7 };

        (int Renglones, bool Oculto10, bool Oculto9) Guardar(string mostrar)
        {
            calc.Escribir("CARGAS", 4, 4, mostrar, out _);
            macros.Evento(codigo, "Worksheet_Change", calc, formato, copia, anfitrion, "CARGAS", new RangoCeldas(4, 4, 4, 4));
            calc.Guardar(copia);
            formato = LibroConFormato.Abrir(copia);
            using var z = ZipFile.OpenRead(copia);
            using var r = new StreamReader(z.GetEntry("xl/worksheets/sheet2.xml")!.Open());
            var renglones = System.Text.RegularExpressions.Regex.Matches(r.ReadToEnd(), "<row\\b").Count;
            var cargas = formato.Hoja("CARGAS")!;
            return (renglones, cargas.FilasOcultas.Contains(10), cargas.FilasOcultas.Contains(9));
        }

        var marcados = Guardar("SOLO MARCADOS");
        var todos = Guardar("TODOS");
        check("CARGAS: con el filtro, ANALISIS se guarda con sus renglones (no un millón vacío), «Entrepiso» (sin marcar) queda oculto y luego vuelve a verse con «TODOS»",
            marcados.Renglones < 5000 && todos.Renglones < 5000 && marcados.Oculto10 && !marcados.Oculto9 && !todos.Oculto10,
            $"renglones {marcados.Renglones} y {todos.Renglones} · oculto el 10: {marcados.Oculto10} y {todos.Oculto10} · el 9: {marcados.Oculto9}");

        // Lo que no cambio va tal cual, comprimido como venia: las macros, los dibujos, las hojas sin valores nuevos.
        using var za = ZipFile.OpenRead(origen);
        using var zb = ZipFile.OpenRead(copia);
        var iguales = za.Entries.Where(e => !e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) && e.FullName is not ("xl/workbook.xml" or "xl/calcChain.xml"))
            .Select(e => (e, zb.GetEntry(e.FullName))).ToList();
        check("al guardar, cada parte que no cambia (las macros entre ellas) queda igual: mismo tamaño comprimido y mismo CRC",
            iguales.Count > 10 && iguales.All(x => x.Item2 is { } b && b.CompressedLength == x.e.CompressedLength && b.Crc32 == x.e.Crc32),
            string.Join(", ", iguales.Where(x => x.Item2 is not { } b || b.CompressedLength != x.e.CompressedLength || b.Crc32 != x.e.Crc32).Select(x => x.e.FullName).Take(4)));
    }

    /// <summary>Otro valor para un dato: una opcion de su lista, un numero dentro de su rango o (a veces) vacio.</summary>
    private static string Otro(Dato d, Random azar)
    {
        if (azar.Next(20) == 0)
        {
            return string.Empty;
        }

        if (d.Opciones is { Count: >= 2 } op)
        {
            return op[azar.Next(op.Count)];
        }

        var x = double.Parse(d.Crudo, NumberStyles.Float, Inv);

        if (x == Math.Floor(x) && Math.Abs(x) < 100)
        {
            return Math.Max(x >= 0 ? 0 : x - 3, x + azar.Next(-1, 3)).ToString(Inv);
        }

        return Math.Round(x * (0.5 + azar.NextDouble()), 4).ToString("R", Inv);
    }

    /// <summary>Todas las celdas de todas las hojas de los dos calculos: cuantas iguales, cuantas distintas y la primera distinta.</summary>
    private static (int Iguales, int Distintas, string Ejemplo) Comparar(LibroCalculo a, LibroCalculo b)
    {
        var iguales = 0;
        var distintas = 0;
        var ejemplo = string.Empty;

        foreach (var h in a.Hojas)
        {
            var va = a.Valores(h.Nombre, TodaLaHoja);
            var vb = b.Valores(h.Nombre, TodaLaHoja);

            foreach (var k in va.Keys.Union(vb.Keys))
            {
                va.TryGetValue(k, out var x);
                vb.TryGetValue(k, out var y);

                if (LibroCalculo.Iguales(x, y))
                {
                    iguales++;
                    continue;
                }

                distintas++;

                if (ejemplo.Length == 0)
                {
                    ejemplo = $"{h.Nombre}!{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}: {x ?? "(vacía)"} contra {y ?? "(vacía)"}";
                }
            }
        }

        return (iguales, distintas, ejemplo);
    }

    /// <summary>Las partes de los dos archivos que no tienen lo mismo (las hojas, sin comprimir).</summary>
    private static List<string> PartesDistintas(string x, string y)
    {
        using var za = ZipFile.OpenRead(x);
        using var zb = ZipFile.OpenRead(y);
        var res = new List<string>();

        byte[] Leer(ZipArchiveEntry e)
        {
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        var nombres = za.Entries.Select(e => e.FullName).Union(zb.Entries.Select(e => e.FullName)).ToList();

        foreach (var n in nombres)
        {
            var ea = za.GetEntry(n);
            var eb = zb.GetEntry(n);

            if (ea is null || eb is null || !Leer(ea).AsSpan().SequenceEqual(Leer(eb)))
            {
                res.Add(n);
            }
        }

        return res;
    }
}
