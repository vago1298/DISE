using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

internal static partial class PruebaForzar
{
    private const string LibroTrabes = "TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm";
    private const string LibroAcero = "Conexiones de Acero.xlsm";
    private const string Trabe = "TRABE";
    private const string Vigas = "REVISION DE VIGAS";

    private const string FormulaG77 = "=IF($F$59>$J$66,ROUNDUP(($F$59-$J$66)/VLOOKUP($B$77,$AN$7:$AP$14,2,FALSE),0),0)";
    private const string FormulaF98 = "=IF($F$26>90,\"SI\",\"NO\")";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);

        try
        {
            LaRegla(carpetaHojas);
            EnTrabe(carpetaHojas, salida, arnes);
            EnConexiones(carpetaHojas, salida);
            LasMacros(carpetaHojas, salida);
            EnLaMemoria(carpetaHojas, salida);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or KeyNotFoundException or NullReferenceException)
        {
            Check("[23] corre sin excepción", false, ex.GetType().Name + ": " + ex.Message + " " + ex.StackTrace?.Split('\n').FirstOrDefault());
        }
    }

    // ------------------------------------------------------------------ la regla

    private static void LaRegla(string carpetaHojas)
    {
        var porLibro = new Dictionary<string, int>(StringComparer.Ordinal);
        var trabe = new List<string>();

        foreach (var ruta in Directory.GetFiles(carpetaHojas).Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var formato = LibroConFormato.Abrir(ruta);
            var n = 0;

            foreach (var h in formato.Hojas.Where(h => !h.Oculta))
            {
                var celdas = CeldasForzables.De(calc, formato, h.Nombre);
                n += celdas.Count;

                if (Path.GetFileName(ruta) == LibroTrabes && h.Nombre == Trabe)
                {
                    trabe.AddRange(celdas.Select(c => Dir(c.Fila, c.Columna)));
                }
            }

            if (n > 0)
            {
                porLibro[Path.GetFileName(ruta)] = n;
            }
        }

        Check("la regla, en TRABE: se pueden forzar G77, G81, G85 (cantidad de bastones) y F98 («Colocar» de la piel), y nada más",
            string.Join(",", trabe.OrderBy(x => x, StringComparer.Ordinal)) == "F98,G77,G81,G85", string.Join(",", trabe));
        Check("la regla, en los 21 libros: 25 fórmulas con el color de los datos (TRABES 4, Conexiones de Acero 20, VIGA HSS 1); ninguna en los demás (ni las 733 grises de resultados de CS-PB de Rev. Muros)",
            porLibro.Count == 3 && porLibro.GetValueOrDefault(LibroTrabes) == 4 && porLibro.GetValueOrDefault(LibroAcero) == 20 && porLibro.GetValueOrDefault("VIGA HSS - NTC 2023.xlsm") == 1,
            string.Join(" · ", porLibro.Select(kv => kv.Key + " " + kv.Value)));
    }

    // ------------------------------------------------------------------ TRABE

    private static void EnTrabe(string carpetaHojas, string salida, string arnes)
    {
        var plantilla = Path.Combine(carpetaHojas, LibroTrabes);
        var copia = Path.Combine(salida, "trabes.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var botones = BotonesMacro.Leer(copia);
        AppDeHoja App() => AppDeHoja.Armar(calc, formato, Trabe, "trabes.xlsm", botones.GetValueOrDefault(Trabe));

        // Como lo ve la vista de la hoja: dato, con su valor calculado y la marca «automático».
        var app0 = App();
        var g77 = Campo(app0, 77, 7);
        var f98 = Campo(app0, 98, 6);
        Check($"G77 se ve como dato con su valor calculado ({g77?.Texto}) y su fórmula del libro, sin forzar",
            g77 is { EsDato: true, Forzada: false } && g77.FormulaDelLibro == FormulaG77 && g77.Texto == Texto(calc, 77, 7), g77?.ToString() ?? "no está");
        Check($"F98 («Colocar» de la piel) también, con su lista SI / NO y su valor ({f98?.Texto})",
            f98 is { EsDato: true, Forzada: false } && f98.FormulaDelLibro == FormulaF98 && f98.Opciones is { } op && op.Contains("SI") && op.Contains("NO"), f98?.ToString() ?? "no está");
        var html0 = System.Net.WebUtility.HtmlDecode(GeneradorApp.Html(app0, "TRABES", new[] { Trabe }, oscuro: false));
        Check("la página: G77 con su marca «automático» y «↺ automático» (que manda la fórmula del libro: data-auto)",
            Regex.IsMatch(html0, "<span class=\"forzable\" id=\"zv77_7\"><input class=\"dato[^\"]*\" id=\"v77_7\"[^>]*data-auto=\"=IF\\(\\$F\\$59>\\$J\\$66,") && html0.Contains("class=\"fz-marca\" data-i=\"v77_7\"")
            && html0.Contains(">automático</button><button type=\"button\" class=\"fz-volver\" data-i=\"v77_7\""));

        // Sin la app armada con ese calculo (otro libro abierto, una copia): la misma regla, leyendo el formato del archivo.
        var otro = LibroCalculo.Abrir(plantilla);
        var sinApp = otro.Escribir(Trabe, 85, 7, "6", out _) && otro.Forzada(Trabe, 85, 7) is not null && !otro.Escribir(Trabe, 94, 6, "1", out _);
        Check("sin armar la vista con ese cálculo (otro libro abierto) también se fuerza G85, con la misma regla, y F94 no", sinApp);

        // Las formulas de resultados no se dejan.
        var nF90 = calc.FormulaDelLibro(Trabe, 90, 6);
        var noF90 = !calc.Escribir(Trabe, 90, 6, "5", out var error90);
        var noF59 = !calc.Escribir(Trabe, 59, 6, "1", out _);
        Check($"una fórmula de resultado no se deja (F90 «s libre», F59): «{error90}», y siguen con su fórmula",
            noF90 && noF59 && error90 == "Esa celda tiene una fórmula del libro: se calcula sola." && calc.EsFormula(Trabe, 90, 6) && calc.EsFormula(Trabe, 59, 6) && nF90 is null);

        // Forzar los cuatro, como el usuario: cada dato con su app (como la ventana).
        var antes = Todo(calc);
        var forzados = new Dictionary<(int, int), object> { [(77, 7)] = 1.0, [(81, 7)] = 2.0, [(85, 7)] = 4.0, [(98, 6)] = "SI" };
        var ok = true;

        foreach (var ((f, c), v) in forzados)
        {
            ok &= calc.Escribir(Trabe, f, c, v is double d ? d.ToString(System.Globalization.CultureInfo.InvariantCulture) : (string)v, out _);
            App();
        }

        var completo = ComoExcel(plantilla, Path.Combine(salida, "trabes-como-excel.xlsm"), Trabe, forzados);
        var (iguales, distintas) = Comparar(calc, completo);
        var cambian = Distintas(antes, Todo(calc));
        Check($"forzar G77 = 1, G81 = 2, G85 = 4 y F98 = SI: todas las celdas del libro dan lo mismo que en Excel (el libro con esos valores en lugar de las fórmulas, recalculado entero): {iguales} iguales; cambiaron {cambian.Count}, entre ellas F90, F92 y F94 (s libre) y la piel",
            ok && distintas.Count == 0 && cambian.Contains("TRABE!F90") && cambian.Contains("TRABE!F92") && cambian.Contains("TRABE!F94") && iguales > 1000,
            string.Join(", ", distintas.Take(8)) + " · cambian: " + string.Join(",", cambian.Take(12)));

        // Otra vez en una celda ya forzada: solo se recalcula lo que depende (el recalculo incremental), y da lo mismo.
        calc.Escribir(Trabe, 77, 7, "5", out _);
        var incremental = calc.InvalidadasConElUltimoDato;
        forzados[(77, 7)] = 5.0;
        var (iguales5, distintas5) = Comparar(calc, ComoExcel(plantilla, Path.Combine(salida, "trabes-como-excel-5.xlsm"), Trabe, forzados));
        Check($"G77 = 5 encima de lo forzado: se recalcula solo lo que depende ({incremental} fórmulas) y todo sigue igual que el recálculo completo ({iguales5} iguales)",
            incremental > 0 && distintas5.Count == 0, string.Join(", ", distintas5.Take(8)));

        var app1 = App();
        var g77f = Campo(app1, 77, 7);
        var daria = calc.ValorDeLaFormulaDelLibro(Trabe, 77, 7);
        Check($"la vista: G77 forzada, con 5 y «{(g77f is null ? "" : GeneradorApp.MarcaDeForzable(g77f))}» (lo que daría la fórmula del libro: {daria})",
            g77f is { EsDato: true, Forzada: true, Crudo: "5" } && g77f.FormulaDelLibro == FormulaG77 && daria is double && g77f.Daria == Texto(calc, 77, 7, daria));
        Check("«¿De dónde sale?» de G77 forzada: la fórmula que era (en palabras), fuera de la red (ya no depende de lo que usaba); F90 sigue dependiendo de G77",
            app1.Explicacion.Forzadas.ContainsKey("v77_7") && !app1.Explicacion.Formulas.ContainsKey("v77_7") && !app1.Explicacion.Precedentes.ContainsKey("v77_7")
            && app1.Explicacion.Precedentes.TryGetValue("v90_6", out var p90) && p90.Contains("v77_7")
            && app0.Explicacion.Formulas.ContainsKey("v77_7") && app0.Explicacion.Precedentes.ContainsKey("v77_7"));
        var v77 = JsonDocument.Parse(GeneradorApp.Valores(app1)).RootElement.GetProperty("v77_7");
        Check($"cadlink({{…}}) dice que G77 está forzada (z: 1) y lo que daría («{v77.GetProperty("za").GetString()}»); y la firma cambia (la ventana vuelve a escribir la página: su «¿de dónde sale?» es otro)",
            v77.GetProperty("v").GetString() == "5" && v77.GetProperty("z").GetInt32() == 1 && v77.GetProperty("za").GetString() == "a mano · automático daría " + g77f?.Daria
            && app1.Firma != app0.Firma && app1.Firma.Replace("|fz:77.7,81.7,85.7,98.6", string.Empty) == app0.Firma);

        // Guardar: la celda lleva el valor (como Excel); la formula va en la parte de CadLink.
        var vba0 = Hash(plantilla, "xl/vbaProject.bin");
        calc.Guardar(copia);
        var partes = Partes(copia);
        var item = partes.Keys.FirstOrDefault(k => Regex.IsMatch(k, @"^customXml/item\d+\.xml$") && partes[k].Contains(LibroCalculo.UrnDeForzadas));
        var hoja = HojaXml(copia, Trabe);
        Check("al guardar: G77, G81, G85 y F98 llevan el valor escrito y no su fórmula, como si se hubiera escrito en Excel",
            Regex.IsMatch(hoja, "<c r=\"G77\"[^>]*><v>5</v></c>") && Regex.IsMatch(hoja, "<c r=\"G81\"[^>]*><v>2</v></c>") && Regex.IsMatch(hoja, "<c r=\"F98\"[^>]*t=\"inlineStr\"><is><t[^>]*>SI</t></is></c>")
            && !Regex.IsMatch(hoja, "<c r=\"G85\"[^>]*>(?:(?!</c>).)*<f"), Regex.Match(hoja, "<c r=\"G77\".*?</c>").Value);
        Check("… y las fórmulas, en la parte de CadLink (customXml, con su itemProps, su relación desde el libro y su tipo), que Excel guarda sin mostrarla",
            item is not null && Regex.Matches(partes[item], "<celda hoja=\"TRABE\" ref=\"(G77|G81|G85|F98)\">").Count == 4 && partes[item].Contains("ref=\"F98\">IF($F$26&gt;90,\"SI\",\"NO\")</celda>")
            && partes.ContainsKey(item.Replace("item", "itemProps")) && partes.ContainsKey(item.Replace("customXml/", "customXml/_rels/") + ".rels")
            && partes["xl/_rels/workbook.xml.rels"].Contains("relationships/customXml\" Target=\"../" + item + "\"")
            && partes["[Content_Types].xml"].Contains("PartName=\"/" + item.Replace("item", "itemProps") + "\" ContentType=\"application/vnd.openxmlformats-officedocument.customXmlProperties+xml\""),
            item ?? "sin parte");
        Check("las macros del libro guardado, intactas (vbaProject.bin igual al de la plantilla)", Hash(copia, "xl/vbaProject.bin") == vba0);

        // Volver a abrir: lo forzado sigue forzado y su formula se recupera.
        var c2 = LibroCalculo.Abrir(copia);
        var f2 = LibroConFormato.Abrir(copia);
        var app2 = AppDeHoja.Armar(c2, f2, Trabe, "trabes.xlsm", botones.GetValueOrDefault(Trabe));
        var (iguales2, distintas2) = Comparar(c2, calc);
        Check($"al volver a abrir: G77, G81, G85 y F98 siguen forzadas, con su fórmula del libro, y todo da lo mismo ({iguales2} celdas)",
            c2.Forzada(Trabe, 77, 7) == FormulaG77 && c2.Forzada(Trabe, 98, 6) == FormulaF98 && c2.CeldasForzadas().Count == 4 && distintas2.Count == 0
            && Campo(app2, 85, 7) is { Forzada: true, Crudo: "4" } && Campo(app2, 98, 6) is { Forzada: true, Crudo: "SI" },
            string.Join(", ", distintas2.Take(6)));

        // El script de la pagina: escribir, ver de donde sale, «↺ automático».
        ElScript(arnes, salida, plantilla);

        // ↺ automatico en G77 (lo que manda la pagina: la formula del libro, como un dato).
        var vuelve = c2.Escribir(Trabe, 77, 7, FormulaG77, out _);
        AppDeHoja.Armar(c2, f2, Trabe, "trabes.xlsm");
        forzados.Remove((77, 7));
        var (iguales3, distintas3) = Comparar(c2, ComoExcel(plantilla, Path.Combine(salida, "trabes-como-excel-3.xlsm"), Trabe, forzados));
        Check($"↺ automático en G77: vuelve la fórmula del libro (no como fórmula escrita) y todo da lo mismo que en Excel con las otras tres forzadas ({iguales3} iguales)",
            vuelve && c2.EsFormula(Trabe, 77, 7) && c2.Clase(Trabe, 77, 7) == ClaseDeCelda.Resultado && c2.Forzada(Trabe, 77, 7) is null && c2.FormulaEscrita(Trabe, 77, 7) is null
            && distintas3.Count == 0, string.Join(", ", distintas3.Take(6)));
        c2.Guardar(copia);
        partes = Partes(copia);
        item = partes.Keys.FirstOrDefault(k => Regex.IsMatch(k, @"^customXml/item\d+\.xml$") && partes[k].Contains(LibroCalculo.UrnDeForzadas));
        hoja = HojaXml(copia, Trabe);
        Check("guardado otra vez: G77 lleva su fórmula en el archivo; la parte de CadLink, solo las otras tres",
            Regex.IsMatch(hoja, "<c r=\"G77\"[^>]*><f>IF\\(\\$F\\$59&gt;\\$J\\$66,ROUNDUP") && item is not null && Regex.Matches(partes[item], "<celda ").Count == 3 && !partes[item].Contains("ref=\"G77\""));

        // Las demas a automatico: el libro vuelve a dar lo de la plantilla y la parte se va con todo lo suyo.
        var c3 = LibroCalculo.Abrir(copia);
        var f3 = LibroConFormato.Abrir(copia);
        AppDeHoja.Armar(c3, f3, Trabe, "trabes.xlsm");
        var todas = c3.Escribir(Trabe, 81, 7, "=" + c3.Forzada(Trabe, 81, 7)![1..], out _) & c3.Escribir(Trabe, 85, 7, c3.Forzada(Trabe, 85, 7)!, out _)
                    & c3.Escribir(Trabe, 98, 6, "= if($F$26 > 90, \"SI\", \"NO\")", out _);
        var original = LibroCalculo.Abrir(plantilla);
        original.Recalcular();
        var (iguales4, distintas4) = Comparar(c3, original);
        c3.Guardar(copia);
        partes = Partes(copia);
        Check($"las cuatro en automático (también escribiendo la fórmula a mano, con espacios y en minúsculas): todo da lo de la plantilla ({iguales4} celdas)",
            todas && distintas4.Count == 0 && c3.CeldasForzadas().Count == 0, string.Join(", ", distintas4.Take(6)));
        Check("… y al guardar la parte de CadLink se quita (con su itemProps, sus relaciones, la del libro y su tipo)",
            !partes.Keys.Any(k => k.StartsWith("customXml/", StringComparison.OrdinalIgnoreCase)) && !partes["xl/_rels/workbook.xml.rels"].Contains("customXml")
            && !partes["[Content_Types].xml"].Contains("customXml"), string.Join(",", partes.Keys.Where(k => k.Contains("custom"))));

        // Exportar a Excel: el libro como Excel lo dejaria (el valor en la celda) y la formula se recupera en CadLink.
        var c4 = LibroCalculo.Abrir(copia);
        AppDeHoja.Armar(c4, LibroConFormato.Abrir(copia), Trabe, "trabes.xlsm");
        c4.Escribir(Trabe, 81, 7, "1", out _);
        c4.Guardar(copia);
        var exportados = Path.Combine(salida, "exportados");
        var memoria = Path.Combine(salida, "memoria-export");
        Directory.CreateDirectory(Path.Combine(memoria, ArchivoMemoria.CarpetaHojas));
        File.Copy(copia, Path.Combine(memoria, ArchivoMemoria.CarpetaHojas, "trabes.xlsm"), overwrite: true);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "PRUEBA" });
        EditorMemoria.AgregarHoja(p, CatalogoMemoria.Buscar("trabes")!, ArchivoMemoria.CarpetaHojas + "/trabes.xlsm", new[] { Trabe });
        var (copiados, _) = ExportadorExcel.Copiar(p, memoria, exportados);
        var exportado = copiados.FirstOrDefault() ?? string.Empty;
        var c5 = File.Exists(exportado) ? LibroCalculo.Abrir(exportado) : null;
        Check("«Exportar a Excel»: el libro lleva G81 = 1 sin fórmula (como Excel) y, abierto otra vez en CadLink, la fórmula de G81 se recupera",
            c5 is not null && Regex.IsMatch(HojaXml(exportado, Trabe), "<c r=\"G81\"[^>]*><v>1</v></c>") && c5.Forzada(Trabe, 81, 7)?.StartsWith("=IF($F$61>$J$70", StringComparison.Ordinal) == true
            && Hash(exportado, "xl/vbaProject.bin") == vba0);

        // Si en Excel se vuelve a escribir una formula en la celda, lo guardado de esa celda ya no aplica.
        var editado = Path.Combine(salida, "trabes-editado-en-excel.xlsm");
        ConCelda(copia, editado, Trabe, "G81", "<c r=\"G81\"><f>1+1</f><v>2</v></c>");
        var c6 = LibroCalculo.Abrir(editado);
        Check("si en Excel se escribe otra fórmula en G81, al abrir en CadLink ya no está forzada (la parte de CadLink no la pisa)",
            c6.EsFormula(Trabe, 81, 7) && c6.Forzada(Trabe, 81, 7) is null && Equals(c6.Valor(Trabe, 81, 7), 2.0));
    }

    /// <summary>El script de la pagina con node: escribir en G77, ver que quedo forzada, de donde sale y ↺ automatico.</summary>
    private static void ElScript(string arnes, string salida, string plantilla)
    {
        var node = Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } nv && File.Exists(nv) ? nv
            : (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(d => new[] { Path.Combine(d, "node"), Path.Combine(d, "node.exe") }).FirstOrDefault(File.Exists);

        if (node is null || !File.Exists(arnes))
        {
            Console.WriteLine("  (sin node: no se probó el script de la página)");
            return;
        }

        var dir = Path.Combine(salida, "pagina");
        Directory.CreateDirectory(dir);
        var calc = LibroCalculo.Abrir(plantilla);
        var formato = LibroConFormato.Abrir(plantilla);
        var app = AppDeHoja.Armar(calc, formato, Trabe, "trabes.xlsm");
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app, anteriores);
        File.WriteAllText(Path.Combine(dir, "pagina.html"), GeneradorApp.Html(app, "TRABES", new[] { Trabe }, oscuro: false), new UTF8Encoding(false));
        calc.Escribir(Trabe, 77, 7, "1", out _);
        var forzada = AppDeHoja.Armar(calc, formato, Trabe, "trabes.xlsm");
        File.WriteAllText(Path.Combine(dir, "forzada.json"), GeneradorApp.Valores(forzada, anteriores), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "pagina-forzada.html"), GeneradorApp.Html(forzada, "TRABES", new[] { Trabe }, oscuro: false), new UTF8Encoding(false));
        GeneradorApp.Valores(forzada, anteriores = new Dictionary<string, string>());
        calc.Escribir(Trabe, 77, 7, FormulaG77, out _);
        File.WriteAllText(Path.Combine(dir, "automatica.json"), GeneradorApp.Valores(AppDeHoja.Armar(calc, formato, Trabe, "trabes.xlsm"), anteriores), new UTF8Encoding(false));

        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var a in new[] { arnes, "--forzar", Path.Combine(dir, "pagina.html"), "v77_7", "1", Path.Combine(dir, "forzada.json"), Path.Combine(dir, "pagina-forzada.html"), Path.Combine(dir, "automatica.json") })
        {
            inicio.ArgumentList.Add(a);
        }

        using var proceso = Process.Start(inicio)!;
        var sale = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();
        proceso.WaitForExit(120_000);
        JsonElement r;

        try
        {
            r = JsonDocument.Parse(sale.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check("node, TRABE: el script de la página corre", false, (errores.Result + sale.Result).Trim());
            return;
        }

        string S(JsonElement e, string p) => e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString()! : string.Empty;
        bool B(JsonElement e, string p) => e.TryGetProperty(p, out var x) && x.ValueKind == JsonValueKind.True;
        var sinErrores = r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("errInteractiva").GetArrayLength() == 0;
        var alAbrir = r.GetProperty("alAbrir");
        Check("node, TRABE: al abrir, G77 dice «automático» y lleva la fórmula del libro para «↺ automático»; sin errores",
            sinErrores && !B(alAbrir, "forzada") && S(alAbrir, "marca") == "automático" && S(r.GetProperty("hay"), "auto") == FormulaG77 && B(r.GetProperty("hay"), "volver"),
            r.GetProperty("errores") + " " + r.GetProperty("errInteractiva"));
        var panelAuto = S(r, "panelAuto");
        Check("node, TRABE: pulsar «automático» abre «¿De dónde sale?» con la fórmula del libro y dice que se puede forzar",
            panelAuto.Contains("Automático: lo calcula la fórmula del libro", StringComparison.Ordinal) && panelAuto.Contains("REDONDEAR.MAS", StringComparison.Ordinal), panelAuto);
        var envio = r.GetProperty("alEscribir");
        Check("node, TRABE: escribir 1 en G77 manda {f: 77, c: 7, v: «1»}, como cualquier dato",
            envio.GetArrayLength() == 1 && envio[0].GetProperty("f").GetInt32() == 77 && envio[0].GetProperty("c").GetInt32() == 7 && S(envio[0], "v") == "1");
        var forzadaJs = r.GetProperty("forzada");
        var panelForzada = S(r, "panelForzada");
        Check($"node, TRABE: lo de CadLink la marca forzada («{S(forzadaJs, "marca")}»), también en la página vuelta a escribir",
            B(forzadaJs, "forzada") && S(forzadaJs, "marca") == "a mano · automático daría 3" && B(r.GetProperty("reescrita"), "forzada") && S(r.GetProperty("reescrita"), "marca") == S(forzadaJs, "marca"));
        Check("node, TRABE: «¿De dónde sale?» de la forzada dice «escrito a mano; la fórmula era …» en palabras y en Excel, lo que daría, «↺ automático», y ya no «lo que usa» ni de qué datos depende",
            panelForzada.Contains("Escrito a mano: Cantidad = 1", StringComparison.Ordinal) && panelForzada.Contains("La fórmula era", StringComparison.Ordinal)
            && panelForzada.Contains("REDONDEAR.MAS", StringComparison.Ordinal) && panelForzada.Contains(FormulaG77, StringComparison.Ordinal)
            && panelForzada.Contains("con los datos de ahora daría 3", StringComparison.Ordinal) && B(r, "botonEnPanel")
            && !panelForzada.Contains("Lo que usa", StringComparison.Ordinal) && !panelForzada.Contains("Depende de", StringComparison.Ordinal), panelForzada);
        var vuelta = r.GetProperty("alVolver");
        Check("node, TRABE: «↺ automático» manda la fórmula del libro como dato, y con lo de CadLink la marca dice otra vez «automático»",
            vuelta.GetArrayLength() == 1 && S(vuelta[0], "v") == FormulaG77 && !B(r.GetProperty("automatica"), "forzada") && S(r.GetProperty("automatica"), "marca") == "automático",
            vuelta.ToString());
    }

    // ------------------------------------------------------------------ Conexiones de Acero

    private static void EnConexiones(string carpetaHojas, string salida)
    {
        var plantilla = Path.Combine(carpetaHojas, LibroAcero);
        var copia = Path.Combine(salida, "conexiones.xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var app = AppDeHoja.Armar(calc, formato, Vigas, "conexiones.xlsm");
        var c68 = Campo(app, 68, 3);
        Check($"Conexiones de Acero, REVISION DE VIGAS: MA (C68 = 0.75·C9, «Por omisión: viga simplemente apoyada…») se ve como dato forzable ({c68?.Texto})",
            c68 is { EsDato: true, Forzada: false, FormulaDelLibro: "=0.75*C9" });
        var noC10 = !calc.Escribir(Vigas, 103, 3, "1", out _) && calc.EsFormula(Vigas, 103, 3);
        var antes = Todo(calc);
        var ok = calc.Escribir(Vigas, 68, 3, "250000", out _);
        AppDeHoja.Armar(calc, formato, Vigas, "conexiones.xlsm");
        var (iguales, distintas) = Comparar(calc, ComoExcel(plantilla, Path.Combine(salida, "conexiones-como-excel.xlsm"), Vigas, new Dictionary<(int, int), object> { [(68, 3)] = 250000.0 }));
        var cambian = Distintas(antes, Todo(calc));
        Check($"C68 = 250 000: da lo mismo que en Excel con el valor escrito ({iguales} celdas) y cambian {cambian.Count} (Cb y lo que sigue); una fórmula de resultado (C103) no se deja",
            ok && noC10 && distintas.Count == 0 && cambian.Count >= 2, string.Join(", ", distintas.Take(6)));
        calc.Guardar(copia);
        var c2 = LibroCalculo.Abrir(copia);
        var vuelve = c2.Escribir(Vigas, 68, 3, c2.Forzada(Vigas, 68, 3) ?? "?", out _);
        var original = LibroCalculo.Abrir(plantilla);
        original.Recalcular();
        var (iguales2, distintas2) = Comparar(c2, original);
        Check($"guardado y vuelto a abrir, ↺ automático en C68: todo da lo de la plantilla ({iguales2} celdas)",
            vuelve && distintas2.Count == 0 && c2.EsFormula(Vigas, 68, 3), string.Join(", ", distintas2.Take(6)));
    }

    // ------------------------------------------------------------------ las macros

    private static void LasMacros(string carpetaHojas, string salida)
    {
        var copia = Path.Combine(salida, "trabes-macros.xlsm");
        File.Copy(Path.Combine(carpetaHojas, LibroTrabes), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        AppDeHoja.Armar(calc, formato, Trabe, "trabes.xlsm");
        calc.Escribir(Trabe, 77, 7, "1", out _);

        // Lo que hace DISEÑAR TODAS LAS TRABES con las cantidades (CadLinkTrabes.bas: UnDiseno y DevolverElArmado): lee lo
        // que hay, pone la formula para diseñar, y al terminar regresa lo de antes. Ademas, una macro que escribe un valor
        // encima de una formula que se puede forzar (G81).
        const string codigo = """
            Function Ciclo() As String
                Dim w As Object, antes As Variant, f As Boolean, dise As Variant
                Set w = ThisWorkbook.Worksheets("TRABE")
                f = w.Range("G77").HasFormula
                antes = w.Range("G77").Value
                If Not w.Range("G77").HasFormula Then w.Range("G77").Formula = "=IF($F$59>$J$66,ROUNDUP(($F$59-$J$66)/VLOOKUP($B$77,$AN$7:$AP$14,2,FALSE),0),0)"
                dise = w.Range("G77").Value
                Ciclo = antes & "|" & f & "|" & w.Range("G77").HasFormula & "|" & dise
                w.Range("G77").Value = antes
            End Function
            Sub Encima()
                ThisWorkbook.Worksheets("TRABE").Range("G81").Value = 7
            End Sub
            """;
        var mod = Analizador.Leer("PruebaForzar", codigo, false);
        var host = new PruebaMacros.AnfitrionDePrueba();
        string? ciclo = null, falla = null;
        double? diseno = null;
        var hilo = new Thread(() =>
        {
            try
            {
                var excel = new ExcelVba(calc, formato, ProyectoVba.Leer(copia), copia, host, Trabe);
                var it = new Interprete(new[] { mod }, host) { Excel = excel, ObjetoDelModulo = excel.ObjetoDelModulo };
                excel.Interprete = it;
                ciclo = Vba.ACadena(it.Correr("Ciclo"));
                it.Correr("Encima");
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 256 * 1024 * 1024);
        hilo.Start();
        hilo.Join();

        var automatico = LibroCalculo.Abrir(Path.Combine(carpetaHojas, LibroTrabes));
        diseno = automatico.Valor(Trabe, 77, 7) as double?;
        Check($"una macro ve lo forzado como Excel (G77: valor 1, sin fórmula), pone la fórmula para diseñar ({ciclo}) y al regresar el valor G77 sigue forzada con su fórmula guardada",
            falla is null && ciclo == "1|Falso|Verdadero|" + diseno?.ToString(System.Globalization.CultureInfo.InvariantCulture) && Equals(calc.Valor(Trabe, 77, 7), 1.0) && calc.Forzada(Trabe, 77, 7) == FormulaG77,
            falla ?? ciclo ?? string.Empty);
        Check("una macro que escribe un valor encima de una fórmula que se puede forzar (G81) la deja forzada, con su fórmula para «↺ automático»",
            Equals(calc.Valor(Trabe, 81, 7), 7.0) && calc.Forzada(Trabe, 81, 7)?.StartsWith("=IF($F$61>$J$70", StringComparison.Ordinal) == true);

        // CadLinkTrabes.bas: lo que hace con lo forzado, dicho en su comentario (y en la documentacion).
        var bas = File.ReadAllText(Path.Combine(Raiz(), "client", "src", "CadLink.Memorias", "Macros", "CadLinkTrabes.bas"));
        Check("CadLinkTrabes.bas dice qué hace con lo forzado: DISEÑAR pone las fórmulas de los bastones y regresa lo que había; CALCULAR TODAS no toca el armado",
            bas.Contains("lo forzado", StringComparison.Ordinal) && bas.Contains("If Not wt.Range(\"G77\").HasFormula Then wt.Range(\"G77\").Formula = F_G77", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ la memoria

    private static void EnLaMemoria(string carpetaHojas, string salida)
    {
        var carpeta = Path.Combine(salida, "memoria");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "EDIFICIO DE PRUEBA" });
        var entrada = CatalogoMemoria.Buscar("trabes")!;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(carpetaHojas, entrada.Archivo), carpeta);
        var ruta = ArchivoMemoria.Absoluta(carpeta, rel);
        var calc = LibroCalculo.Abrir(ruta);
        AppDeHoja.Armar(calc, LibroConFormato.Abrir(ruta), Trabe, "trabes.xlsm");
        calc.Escribir(Trabe, 77, 7, "5", out _);
        calc.Escribir(Trabe, 98, 6, "SI", out _);
        calc.Guardar(ruta);
        var libro = LibroConFormato.Abrir(ruta);
        var hojas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList()).ToList();
        EditorMemoria.AgregarHoja(p, entrada, rel, hojas);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var trabe = doc.Cuerpo.OfType<BloqueDibujoDeTrabe>().FirstOrDefault()?.Trabe;
        var tabla = doc.Cuerpo.OfType<BloqueTabla>().FirstOrDefault(b => b.Tabla.Hoja == Trabe && b.Tabla.FilasExcel.Contains(77));
        Check($"la memoria toma lo forzado: la hoja TRABE con G77 = 5 y la figura del armado con 5 bastones superiores izquierdos ({trabe?.BastonSupIzq?.Rotulo}) y la piel colocada ({trabe?.PielPorCara} por cara)",
            trabe?.BastonSupIzq?.Cantidad == 5 && trabe.PielPorCara > 0 && tabla is not null && Equals(libro.Hoja(Trabe)!.Celdas[(77, 7)].Valor, 5.0) && !libro.Hoja(Trabe)!.Celdas[(77, 7)].EsFormula);
    }

    // ------------------------------------------------------------------ ayudas

    private static string Dir(int f, int c) => LibroConFormato.NombreColumna(c) + f.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static CampoApp? Campo(AppDeHoja app, int f, int c) => app.Celdas.FirstOrDefault(x => x.Fila == f && x.Columna == c);

    /// <summary>Como lo muestra la hoja (con el formato de numero de la celda).</summary>
    private static string Texto(LibroCalculo calc, int f, int c, object? v = null)
    {
        var formato = LibroConFormato.Abrir(Path.Combine(Raiz(), "client", "src", "CadLink.App", "Plantillas", "Hojas", LibroTrabes));
        var hf = formato.Hoja(Trabe)!;
        var t = TablaDeHoja.Texto(v ?? calc.Valor(Trabe, f, c), formato.Estilos.Estilo(hf.EstiloEn(f, c)), formato.Fecha1904).Texto;
        return Regex.Replace(t, @"\s+", " ").Trim();
    }

    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);

        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "client", "src", "CadLink.Memorias")))
        {
            d = d.Parent;
        }

        return d!.FullName;
    }

    /// <summary>Todas las celdas de todas las hojas («HOJA!A1» → valor), calculadas.</summary>
    private static Dictionary<string, object?> Todo(LibroCalculo calc)
    {
        var res = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var h in calc.Hojas.Where(h => !h.Externa))
        {
            foreach (var ((f, c), v) in calc.Valores(h.Nombre, new RangoCeldas(1, 1, 1048576, 16384)))
            {
                res[h.Nombre + "!" + Dir(f, c)] = v;
            }
        }

        return res;
    }

    private static List<string> Distintas(Dictionary<string, object?> a, Dictionary<string, object?> b) =>
        a.Keys.Union(b.Keys).Where(k => !LibroCalculo.Iguales(a.GetValueOrDefault(k), b.GetValueOrDefault(k))).OrderBy(k => k, StringComparer.Ordinal).ToList();

    private static (int Iguales, List<string> Distintas) Comparar(LibroCalculo a, LibroCalculo b)
    {
        var ta = Todo(a);
        var tb = Todo(b);
        var distintas = Distintas(ta, tb).Select(k => $"{k}: {ta.GetValueOrDefault(k)} ≠ {tb.GetValueOrDefault(k)}").ToList();
        return (ta.Keys.Union(tb.Keys).Count() - distintas.Count, distintas);
    }

    /// <summary>
    /// El libro como lo dejaria Excel con esos valores escritos encima de sus formulas (se cambian las celdas en el XML de
    /// la hoja, sin CadLink), recalculado entero desde cero.
    /// </summary>
    private static LibroCalculo ComoExcel(string plantilla, string destino, string hoja, Dictionary<(int, int), object> valores)
    {
        File.Copy(plantilla, destino, overwrite: true);
        var xml = HojaXml(destino, hoja);

        foreach (var ((f, c), v) in valores)
        {
            var r = Dir(f, c);
            var vieja = Regex.Match(xml, "<c r=\"" + r + "\"[^>]*?(?:/>|>.*?</c>)", RegexOptions.Singleline);
            var s = Regex.Match(vieja.Value, "\\ss=\"(\\d+)\"").Groups[1].Value;
            var nueva = v is double d
                ? $"<c r=\"{r}\" s=\"{s}\"><v>{d.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}</v></c>"
                : $"<c r=\"{r}\" s=\"{s}\" t=\"inlineStr\"><is><t>{v}</t></is></c>";
            xml = xml[..vieja.Index] + nueva + xml[(vieja.Index + vieja.Length)..];
        }

        using (var z = ZipFile.Open(destino, ZipArchiveMode.Update))
        {
            var e = z.GetEntry(ParteDeHoja(z, hoja))!;
            e.Delete();
            using var s = z.CreateEntry(e.FullName).Open();
            var b = Encoding.UTF8.GetBytes(xml);
            s.Write(b, 0, b.Length);
        }

        var calc = LibroCalculo.Abrir(destino);
        calc.SoloLoQueDepende = false;
        calc.Recalcular();
        return calc;
    }

    private static void ConCelda(string origen, string destino, string hoja, string celda, string nueva)
    {
        File.Copy(origen, destino, overwrite: true);
        var xml = HojaXml(destino, hoja);
        xml = Regex.Replace(xml, "<c r=\"" + celda + "\"[^>]*?(?:/>|>.*?</c>)", nueva, RegexOptions.Singleline);

        using var z = ZipFile.Open(destino, ZipArchiveMode.Update);
        var e = z.GetEntry(ParteDeHoja(z, hoja))!;
        e.Delete();
        using var s = z.CreateEntry(e.FullName).Open();
        var b = Encoding.UTF8.GetBytes(xml);
        s.Write(b, 0, b.Length);
    }

    private static string ParteDeHoja(ZipArchive z, string hoja)
    {
        string Leer(string n)
        {
            using var r = new StreamReader(z.GetEntry(n)!.Open());
            return r.ReadToEnd();
        }

        static string? Atributo(string etiqueta, string nombre) =>
            Regex.Match(etiqueta, "\\s" + Regex.Escape(nombre) + "=\"([^\"]*)\"") is { Success: true } m ? m.Groups[1].Value : null;

        var sheet = Regex.Matches(Leer("xl/workbook.xml"), "<sheet\\b[^>]*>").First(m => Atributo(m.Value, "name") == hoja).Value;
        var rid = Atributo(sheet, "r:id");
        var destino = Atributo(Regex.Matches(Leer("xl/_rels/workbook.xml.rels"), "<Relationship\\b[^>]*>").First(m => Atributo(m.Value, "Id") == rid).Value, "Target")!;
        return destino.StartsWith('/') ? destino[1..] : "xl/" + destino;
    }

    private static string HojaXml(string ruta, string hoja)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var r = new StreamReader(z.GetEntry(ParteDeHoja(z, hoja))!.Open());
        return r.ReadToEnd();
    }

    private static Dictionary<string, string> Partes(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        var res = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var e in z.Entries.Where(e => e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || e.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
        {
            using var r = new StreamReader(e.Open());
            res[e.FullName] = r.ReadToEnd();
        }

        return res;
    }

    private static string Hash(string ruta, string parte)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(parte)!.Open();
        return Convert.ToHexString(SHA256.HashData(s));
    }
}
