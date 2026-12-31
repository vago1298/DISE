using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [31.4] LO QUE SALE DOS VECES EN ESPECTRO (ER) Y (EPR) SE QUEDA IGUAL EN LOS DOS LUGARES
//
//  «corrige que para que cualquiera de los dos que presione el otro se actualice en automático» (el usuario, ronda 21): el tipo de
//  terreno esta en los botones I, II, III de la ficha «Sitio» y en la lista «Tipo de suelo» de «Sitio y suelo»; la zona, en la leyenda
//  del mapa, en la ficha y en la lista «Zona sísmica»; la a0r y la Tr de PRODISIS, en el cuadro «Respuesta en roca» y en sus cajas de
//  «Sitio y suelo». Sobre una copia del libro de sismo, como la ventana de CadLink: la pagina se escribe una vez (GeneradorApp.Html) y
//  despues de cada dato escrito (LibroCalculo.Escribir, lo que hace MainWindow con el {f, c, v} de la pagina) se arma la app otra vez
//  y, con la misma firma, a la pagina solo le llega GeneradorApp.Valores con lo que ya tiene (MainWindow.PintarAppAsync). Con node
//  (js/sismo21.js) se pulsa o se escoge en un lugar y, con la respuesta, se revisa el otro.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaSismoSincronia
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";
    private const string Titulo = "1. ANALISIS SISMICO DINAMICO";
    private const string Oaxaca = "-96.7242;17.0646";

    /// <summary>Lo que hace el usuario en la pagina (a: chip, zona, lista o caja), lo que debe mandar y lo que se escribe en el libro.</summary>
    private sealed record Paso(string A, string? Id, string V, string Hoja, int Fila, int Columna, bool Tarde = false);

    public static void Todo(string plantilla, string salida, string arnes, Action<string, bool, string> check)
    {
        var copia = Path.Combine(salida, "sincronia", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(copia)!);
        File.Copy(plantilla, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        calc.Escribir(Er, 0, DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoCalcular)!.Columna, Oaxaca, out _);

        // ER: el terreno en los dos sentidos, la zona en los dos sentidos, la a0r y la Tr de PRODISIS escritas en «Sitio y suelo».
        var er = Correr(calc, formato, Er, salida, "er", arnes, check, new[]
        {
            new Paso("chip", null, "II", Er, 6, 3),
            new Paso("lista", "v6_3", "III", Er, 6, 3),
            new Paso("chip", null, "I", Er, 6, 3),
            new Paso("lista", "v6_3", "II", Er, 6, 3),
            new Paso("zona", null, "C", Er, 5, 3),
            new Paso("lista", "v5_3", "B", Er, 5, 3),
            new Paso("zona", null, "D", Er, 5, 3),
            new Paso("lista", "v5_3", "B", Er, 5, 3),
            new Paso("mapa", null, "C", Er, 5, 3),
            new Paso("lista", "v6_3", "I", Er, 6, 3),
            new Paso("mapa", null, "D", Er, 5, 3),
            new Paso("caja", "v8_22", "300", Er, 8, 22),
            new Paso("caja", "v11_17", "500", Er, 11, 17),
        });

        if (er is { } r)
        {
            var p = r.GetProperty("pasos");
            string E(int i, string k) => p[i].GetProperty("despues").GetProperty(k).ToString();
            string C(int i, string id) => p[i].GetProperty("despues").GetProperty("celdas").TryGetProperty(id, out var x) ? x.ToString() : "(no está)";
            string M(int i) => p[i].GetProperty("mando").GetRawText();
            string Ver(int i) => p[i].GetProperty("despues").GetRawText();

            check("[31.4] node: la página de ER corre sin errores (pulsar, escoger y escribir, y las respuestas de CadLink)", r.GetProperty("errores").GetArrayLength() == 0, r.GetProperty("errores").GetRawText());
            check("[31.4] terreno, botón → lista: pulsar II en la ficha «Sitio» manda {f: 6, c: 3, v: \"II\"}; con la respuesta, la lista «Tipo de suelo» de «Sitio y suelo» dice II (y II queda pulsado)",
                M(0) == "[{\"f\":6,\"c\":3,\"v\":\"II\"}]" && C(0, "v6_3") == "II" && E(0, "chips") == "II", M(0) + " " + Ver(0));
            check("[31.4] terreno, lista → botón: escoger III en «Tipo de suelo» manda {f: 6, c: 3, v: \"III\"}; con la respuesta, III pulsado en la ficha y la lista en III",
                M(1) == "[{\"f\":6,\"c\":3,\"v\":\"III\"}]" && E(1, "chips") == "III" && C(1, "v6_3") == "III", M(1) + " " + Ver(1));
            check("[31.4] terreno, otra vuelta con la lista todavía con el foco: pulsar I pone la lista en I; escoger II pone el botón II",
                C(2, "v6_3") == "I" && E(2, "chips") == "I" && C(3, "v6_3") == "II" && E(3, "chips") == "II", Ver(2) + " " + Ver(3));
            check("[31.4] zona, leyenda → lista: pulsar C en la leyenda del mapa manda {f: 5, c: 3, v: \"C\"}; con la respuesta, la lista «Zona sísmica» dice C, la ficha C y C pulsada",
                M(4) == "[{\"f\":5,\"c\":3,\"v\":\"C\"}]" && C(4, "v5_3") == "C" && E(4, "zonaFicha") == "C" && E(4, "leyenda") == "C", M(4) + " " + Ver(4));
            check("[31.4] zona, lista → leyenda y ficha: escoger B en «Zona sísmica» pone B en la leyenda y en la ficha; pulsar D en la leyenda pone la lista en D",
                E(5, "leyenda") == "B" && E(5, "zonaFicha") == "B" && C(5, "v5_3") == "B" && C(6, "v5_3") == "D" && E(6, "leyenda") == "D", Ver(5) + " " + Ver(6));
            check("[31.4] zona desde el mapa con la lista «Zona sísmica» todavía con el foco (el mapa no lo toma): pulsar C en el mapa pone la lista en C, no se queda en la B que se escogió antes",
                M(8) == "[{\"f\":5,\"c\":3,\"v\":\"C\"}]" && C(8, "v5_3") == "C" && E(8, "leyenda") == "C" && E(8, "zonaFicha") == "C", M(8) + " " + Ver(8));
            check("[31.4] y con el foco en la lista del terreno: pulsar D en el mapa pone la zona en D y el terreno sigue en I en la lista y en la ficha",
                C(10, "v5_3") == "D" && E(10, "leyenda") == "D" && C(10, "v6_3") == "I" && E(10, "chips") == "I", Ver(10));
            string A(int i, string k) => p[i].GetProperty("alPulsar").GetProperty(k).ToString();
            string AC(int i, string id) => p[i].GetProperty("alPulsar").GetProperty("celdas").TryGetProperty(id, out var x) ? x.ToString() : "(no está)";
            check("[31.4] al momento, sin esperar a CadLink: pulsar II pone la lista en II; escoger III en la lista pulsa III; pulsar C en la leyenda pone la lista en C; escoger B en la lista pone B en la leyenda y en la ficha",
                AC(0, "v6_3") == "II" && A(1, "chips") == "III" && AC(4, "v5_3") == "C" && A(5, "leyenda") == "B" && A(5, "zonaFicha") == "B",
                $"{AC(0, "v6_3")} {A(1, "chips")} {AC(4, "v5_3")} {A(5, "leyenda")} {A(5, "zonaFicha")}");
            check("[31.4] a0r: escribir 300 en su caja de «Sitio y suelo» (V8) la pone en «Respuesta en roca» (a0r = 300.00) y en la ficha",
                C(11, "v8_22") == "300" && E(11, "rr").Contains("300.00", StringComparison.Ordinal) && E(11, "a0rFicha").Contains("300", StringComparison.Ordinal), Ver(11));
            check("[31.4] Tr: escribir 500 en su caja de «Sitio y suelo» (Q11) la pone en «Respuesta en roca» (Tr = 500.00)",
                C(12, "v11_17") == "500" && E(12, "rr").Contains("500.00", StringComparison.Ordinal), Ver(12));
        }

        // Sin PRODISIS (la plantilla como viene): la a0r tambien esta en la ficha (su caja) y en «Sitio y suelo».
        var copiaSin = Path.Combine(salida, "sincronia-sin", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(copiaSin)!);
        File.Copy(plantilla, copiaSin, overwrite: true);
        var sin = Correr(LibroCalculo.Abrir(copiaSin), LibroConFormato.Abrir(copiaSin), Er, salida, "sin", arnes, check, new[]
        {
            new Paso("chip", null, "II", Er, 6, 3, Tarde: true),
            new Paso("lista", "v6_3", "III", Er, 6, 3),
            new Paso("caja", "sz-a0r", "300", Er, 8, 22),
            new Paso("caja", "v8_22", "250", Er, 8, 22),
        });
        if (sin is { } t)
        {
            var p = t.GetProperty("pasos");
            JsonElement D(int i, string k) => p[i].GetProperty(k);
            string C(int i, string k, string id) => D(i, k).GetProperty("celdas").TryGetProperty(id, out var x) ? x.ToString() : "(no está)";
            check("[31.4] node: la página de ER sin PRODISIS corre sin errores", t.GetProperty("errores").GetArrayLength() == 0, t.GetProperty("errores").GetRawText());
            check("[31.4] sin PRODISIS, CadLink contesta después de los 4 s que espera el recuadro: mientras, el botón y la lista dicen lo mismo (los dos vuelven a I); con la respuesta, los dos en II",
                D(0, "alPulsar").GetProperty("chips").GetString() == C(0, "alPulsar", "v6_3") && D(0, "despues").GetProperty("chips").GetString() == "II" && C(0, "despues", "v6_3") == "II",
                D(0, "alPulsar").GetRawText() + " " + D(0, "despues").GetRawText());
            check("[31.4] sin PRODISIS la a0r está en la ficha (su caja) y en «Sitio y suelo»: escribir 300 en la ficha la pone abajo al momento y con la respuesta; escribir 250 abajo la pone en la ficha",
                C(2, "alPulsar", "v8_22") == "300" && C(2, "despues", "v8_22") == "300" && D(3, "despues").GetProperty("a0rFicha").GetString() == "250",
                D(2, "alPulsar").GetRawText() + " " + D(3, "despues").GetRawText());
        }

        // EPR: su Tr en el cuadro «Respuesta en roca» y en «Sitio y suelo»; la zona y el terreno los toma de ER (ahi no se escogen).
        var epr = Correr(calc, formato, Epr, salida, "epr", arnes, check, new[]
        {
            new Paso("caja", "v11_17", "250", Epr, 11, 17),
        });

        if (epr is { } q)
        {
            var p = q.GetProperty("pasos");
            var d = p[0].GetProperty("despues");
            check("[31.4] node: la página de EPR corre sin errores", q.GetProperty("errores").GetArrayLength() == 0, q.GetProperty("errores").GetRawText());
            check("[31.4] EPR: escribir 250 en la Tr de «Sitio y suelo» la pone en «Respuesta en roca» (Tr = 250.00)",
                d.GetProperty("celdas").GetProperty("v11_17").GetString() == "250" && d.GetProperty("rr").GetString()!.Contains("250.00", StringComparison.Ordinal), d.GetRawText());
        }
    }

    /// <summary>La pagina, los pasos con lo que CadLink le manda despues de cada uno, y node. Null si no hay node o no corrio.</summary>
    private static JsonElement? Correr(LibroCalculo calc, LibroConFormato formato, string hoja, string salida, string nombre, string arnes,
        Action<string, bool, string> check, IReadOnlyList<Paso> pasos)
    {
        AppDeHoja App() => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, null);

        // Como PintarAppAsync la primera vez: los valores que ya tiene la pagina y la pagina.
        var app0 = App();
        var anteriores = new Dictionary<string, string>();
        GeneradorApp.Valores(app0, anteriores);
        var pagina = Escribe(salida, nombre + ".html", GeneradorApp.Html(app0, Titulo, new[] { Er, Epr }, false));
        var lista = new List<object>();
        var malos = new List<string>();

        for (var i = 0; i < pasos.Count; i++)
        {
            var s = pasos[i];

            if (!calc.Escribir(s.Hoja, s.Fila, s.Columna, s.V, out var error))
            {
                malos.Add($"{s.A} {s.V}: {error}");
            }

            var app = App();

            if (app.Firma != app0.Firma)
            {
                malos.Add($"{s.A} {s.V}: otra firma (CadLink escribiría la página entera)");
            }

            var valores = Escribe(salida, $"{nombre}-{i}.json", GeneradorApp.Valores(app, anteriores));
            lista.Add(new { a = s.A, id = s.Id, v = s.V, p = valores, tarde = s.Tarde });
        }

        check($"[31.4] {hoja.Trim()}: cada dato se escribe en la copia y la app sigue con la misma firma (a la página abierta solo le llegan los valores, como en CadLink)",
            malos.Count == 0, string.Join(" | ", malos));

        var guion = Path.Combine(Path.GetDirectoryName(arnes)!, "sismo21.js");

        if (Node() is not { } node || !File.Exists(guion))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return null;
        }

        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(guion);
        inicio.ArgumentList.Add(pagina);
        inicio.ArgumentList.Add(Escribe(salida, nombre + "-pasos.json", JsonSerializer.Serialize(lista)));
        using var proceso = Process.Start(inicio)!;
        var sale = proceso.StandardOutput.ReadToEndAsync();
        var err = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        try
        {
            var r = JsonDocument.Parse(sale.Result).RootElement.Clone();
            File.WriteAllText(Path.Combine(salida, nombre + "-node.json"), r.GetRawText());
            return r;
        }
        catch (JsonException)
        {
            check($"[31.4] node: el script de la página de {hoja.Trim()} corre (js/sismo21.js)", false, (sale.Result + " " + err.Result).Trim());
            return null;
        }
    }

    private static string Escribe(string salida, string nombre, string texto)
    {
        var ruta = Path.Combine(salida, nombre);
        File.WriteAllText(ruta, texto, new UTF8Encoding(false));
        return ruta;
    }

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(d, "node")).FirstOrDefault(File.Exists);
    }
}
