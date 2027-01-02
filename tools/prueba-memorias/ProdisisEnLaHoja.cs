using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [29] «CALCULAR CON PRODISIS» EN LA VISTA DE ESPECTRO (ER) (RespuestaEnRocaDeHoja con PRODISIS incluido)
//
//  Lo que pidio el usuario en la ronda 15: «ya no quiero nada de CadLink Admin ni contraseña…, ya lo debe traer mi
//  programa de una vez incluido», «haz que de verdad funcione», y que la vista no tenga el cortante basal. Con los
//  datos de PRODISIS que van dentro de CadLink.Memorias (Sismo/Prodisis), sobre una copia del libro de sismo:
//
//  1. La revision del sitio (RevisarSitio): vacio, mal escrito, sin signo, fuera de rango, fuera de la malla; el «−»
//     de imprenta y la coma decimal valen.
//  2. El dato «Calcular con PRODISIS» del renglon 0 (columna 8, «longitud;latitud»): con un sitio malo no cambia
//     nada; con el de Oaxaca escribe V8 = 220.59, Q11 = 345.21, c = 614.91, v = 23, d = 44, el sitio y el origen.
//     La vista y la memoria dicen «a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon …, lat …»; escribir a
//     mano la a0r o el sitio la vuelve a «capturados por el usuario». Guardado y vuelto a abrir sigue; la plantilla
//     no cambia (SHA-256) ni tiene datos de CadLink. Capturar a mano lo mismo da el mismo espectro.
//  3. La pagina: el mapa se ve, no hay cortante basal ni nada de contraseña ni de complementos; el estado lleva el
//     boton y la malla. Con ConProdisis = false (el «ponlo a capturar a mano»), ni el boton ni el dato.
//  4. De punta a punta con node (js/sitio.js): se escriben la longitud y la latitud en la pagina, se marca el punto,
//     se pulsa «Calcular con PRODISIS», lo que manda la pagina se escribe en la copia como lo haria la ventana
//     (LibroCalculo.Escribir), y la pagina que sale despues dice lo calculado, el sitio y su zona en el mapa.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaProdisisEnLaHoja
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";
    private const string Titulo = "1. ANALISIS SISMICO DINAMICO";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static AppDeHoja App(LibroCalculo calc, LibroConFormato formato, string hoja) => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, null);

    private static string Pagina(LibroCalculo calc, LibroConFormato formato, bool oscuro = false) =>
        GeneradorApp.Html(App(calc, formato, Er), Titulo, new[] { Er, Epr }, oscuro);

    private static object? Valor(LibroCalculo calc, string hoja, string celda)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Valor(hoja, f, c);
    }

    private static bool Escribir(LibroCalculo calc, string hoja, string celda, string valor)
    {
        LibroConFormato.Referencia(celda, out var f, out var c);
        return calc.Escribir(hoja, f, c, valor, out _);
    }

    /// <summary>La columna del renglon 0 de «Calcular con PRODISIS».</summary>
    private static int ColumnaCalcular => DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoCalcular)!.Columna;

    /// <summary>Los casos de la revision del sitio: (longitud, latitud, lo que debe decir el error; null si esta bien).</summary>
    private static readonly (string Lon, string Lat, string? Dice)[] Casos =
    {
        ("-96.7242", "17.0646", null),
        ("−96.7242", "17,0646", null),
        (" -96.7242 ", " 17.0646 ", null),
        ("", "17.0646", "Escribe la longitud y la latitud del sitio"),
        ("-96.7242", "  ", "Escribe la longitud y la latitud del sitio"),
        ("96° 43'", "17", "no es un número"),
        ("-96.7242", "diecisiete", "La latitud «diecisiete» no es un número"),
        ("96.7242", "17.0646", "¿Es −96.7242?"),
        ("-200", "17", "La longitud va de −180 a 180"),
        ("-60", "17", "fuera de la malla de PRODISIS"),
        ("-96.7", "40", "fuera de la malla de PRODISIS"),
        ("-85.75", "20", "fuera de la malla de PRODISIS"),
        ("-118", "14", null),
    };

    public static void Todo(string hojas, string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var antes = RespuestaEnRocaDeHoja.ConProdisis;

        try
        {
            Correr(hojas, salida, arnes);
        }
        finally
        {
            RespuestaEnRocaDeHoja.ConProdisis = antes;
        }
    }

    private static void Correr(string hojas, string salida, string arnes)
    {
        var plantilla = Path.Combine(hojas, LibroSismo);
        var hashAntes = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var copia = Path.Combine(salida, "copia", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(copia)!);
        File.Copy(plantilla, copia);

        Check("[29] CadLink trae PRODISIS (RespuestaEnRocaDeHoja.ConProdisisIncluido = true) y la malla es la de PRODISIS 4 (lon −118 a −85.75, lat 14 a 36.25)",
            RespuestaEnRocaDeHoja.ConProdisisIncluido && RespuestaEnRocaDeHoja.ConProdisis
            && CadLink.Memorias.Sismo.Prodisis.Malla == (-118.0, -85.75, 14.0, 36.25), CadLink.Memorias.Sismo.Prodisis.Malla.ToString());

        // ---------------------------------------------------------------- 1. la revision del sitio
        var malos = new List<string>();

        foreach (var (lon, lat, dice) in Casos)
        {
            var e = RespuestaEnRocaDeHoja.RevisarSitio(lon, lat, out _, out _);

            if (dice is null ? e is not null : e?.Contains(dice, StringComparison.Ordinal) != true)
            {
                malos.Add($"«{lon}», «{lat}»: {e ?? "bien"}");
            }
        }

        RespuestaEnRocaDeHoja.RevisarSitio("−96.7242", "17,0646", out var x0, out var y0);
        Check("la revisión del sitio: vacío, mal escrito, sin signo («¿Es −96.7242?»), fuera de rango y fuera de la malla dan su aviso; el «−» de imprenta, la coma decimal y los espacios valen",
            malos.Count == 0 && x0 == -96.7242 && y0 == 17.0646, string.Join(" | ", malos));

        // ---------------------------------------------------------------- 2. el dato «Calcular con PRODISIS»
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var html0 = Pagina(calc, formato);
        var v0 = calc.Version;
        var sinSigno = !calc.Escribir(Er, 0, ColumnaCalcular, "96.7242;17.0646", out var eSigno);
        var fuera = !calc.Escribir(Er, 0, ColumnaCalcular, "-60;17", out var eFuera);
        var vacio = !calc.Escribir(Er, 0, ColumnaCalcular, "", out var eVacio);
        Check("con un sitio malo (sin signo, fuera de la malla, vacío) no se escribe nada: el libro no cambia y el error dice qué corregir",
            sinSigno && fuera && vacio && calc.Version == v0 && Valor(calc, Er, "V8") is 217.43 && calc.Datos().Count == 0
            && eSigno!.Contains("¿Es −96.7242?", StringComparison.Ordinal) && eFuera!.Contains("fuera de la malla", StringComparison.Ordinal)
            && eVacio!.Contains("Escribe la longitud", StringComparison.Ordinal),
            $"{eSigno} | {eFuera} | {eVacio}");

        var reloj = Stopwatch.StartNew();
        var bien = calc.Escribir(Er, 0, ColumnaCalcular, "−96.7242;17,0646", out var eBien);
        var ms = reloj.ElapsedMilliseconds;
        double? N(string celda) => Valor(calc, Er, celda) as double?;
        Check($"«Calcular con PRODISIS» con lon −96.7242, lat 17.0646 escribe en la copia: V8 = 220.59 (a0r), Q11 = 345.21 (Tr), y en los datos de CadLink c = 614.91, v = 23, d = 44, el sitio y el origen ({ms} ms, con la lectura de los datos)",
            bien && N("V8") == 220.59 && N("Q11") == 345.21 && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoV) == "23" && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoD) == "44"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoLongitud) == "-96.7242" && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoLatitud) == "17.0646"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) == RespuestaEnRocaDeHoja.OrigenProdisis && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoCalcular) is null
            && calc.HayCambios,
            eBien + " " + string.Join(", ", calc.Datos().Select(d => d.Nombre + "=" + d.Valor)) + $" V8={N("V8")} Q11={N("Q11")}");

        var r1 = App(calc, formato, Er).Sismo?.RespuestaEnRoca;
        var nota = "a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon −96.7242, lat 17.0646";
        Check("«Calcular con PRODISIS» escribe también la zona: C5 = D, la de la a0r por la tabla 1.3 (la plantilla trae C); la de EPR la sigue",
            Valor(calc, Er, "C5") is "D" && Valor(calc, Epr, "C5") is "D", $"{Valor(calc, Er, "C5")} {Valor(calc, Epr, "C5")}");
        Check("y FSit y FRes son los de PRODISIS sin escoger nada: R16 = 1 y S16 = c/a0r = 614.91/220.59 (encima de sus fórmulas)",
            N("R16") == 1.0 && N("S16") == 614.91 / 220.59 && calc.Forzada(Er, 16, 19) is not null, $"{N("R16")} {N("S16")}");
        Check("la vista: zona D por la a0r (tabla 1.3) y la de la hoja también (ya no hay que «Usar D»), FRes 2.788 de CadLink, el sitio y la nota «" + nota + ".»",
            r1 is { ZonaPorA0r: "D", ZonaHoja: "D", Puestos: true, Longitud: -96.7242, Latitud: 17.0646, Origen: RespuestaEnRocaDeHoja.OrigenProdisis, ConProdisis: true, Calculo.Zona: "D" }
            && Math.Abs(r1.Calculo.FRes - 2.7876) < 1e-4 && r1.NotaDeLaVista == nota + ".", r1?.NotaDeLaVista ?? "null");
        var memoria = RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, Er);
        Check("la nota de la memoria (2.3.2): «" + nota + ": a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.21 años, v máx = 23.0 cm/s, d máx = 44.0 cm.» y que FRes y FSit son los de PRODISIS",
            memoria == nota + ": a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.21 años, v máx = 23.0 cm/s, d máx = 44.0 cm."
            + " FRes y FSit del espectro son los de PRODISIS (terreno tipo I: FRes = c/a0r = 614.91/220.59 = 2.788; FSit = 1).", memoria ?? "null");

        // ---------------------------------------------------------------- 3. la pagina
        var htmlEpr = GeneradorApp.Html(App(calc, formato, Epr), Titulo, new[] { Er, Epr }, false);
        bool Sin(string html, params string[] que) => que.All(q => !html.Contains(q, StringComparison.OrdinalIgnoreCase));
        Check("la página de ER: el mapa se ve (sin «hidden»), «Calcular con PRODISIS» en el estado con la malla; sin el recuadro del cortante basal; nada de contraseñas ni de complementos",
            html0.Contains("<div class=\"sz-mapa-caja\">", StringComparison.Ordinal) && html0.Contains("\"pp\":{\"b\":\"Calcular con PRODISIS\",\"f\":0,\"c\":8,\"malla\":[-118,-85.75,14,36.25]}", StringComparison.Ordinal)
            && Sin(html0, "sz-cortante", "sz-cort", "pintarCortante", "V0 actuante", "\"co\":[", "password", "contraseña", "contrasena", "complemento", "\"ub\"", "ubicacion:")
            && Sin(htmlEpr, "sz-cortante", "V0 actuante", "password", "contraseña"));
        Check("EPR lleva la respuesta en roca del periodo de retorno (sin FRes ni FSit), con el sitio de ER y «Calcular con PRODISIS»",
            App(calc, formato, Epr).Sismo?.RespuestaEnRoca is { DelPeriodo: true, Calculo: null, Longitud: -96.7242, Latitud: 17.0646, ConProdisis: true, Origen: null }
            && htmlEpr.Contains("\"ep\":true", StringComparison.Ordinal) && htmlEpr.Contains("\"pp\":{\"b\":\"Calcular con PRODISIS\"", StringComparison.Ordinal));
        Epr16(plantilla, salida);
        CuadroDeEr17(plantilla, salida);

        calc.Guardar(copia);
        var reabierto = LibroCalculo.Abrir(copia);
        Check("guardado y vuelto a abrir: V8, Q11, la c, la v, la d, el sitio y el origen siguen en la copia",
            Valor(reabierto, Er, "V8") is 220.59 && Valor(reabierto, Er, "Q11") is 345.21 && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoLongitud) == "-96.7242" && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) == RespuestaEnRocaDeHoja.OrigenProdisis);
        var deLaPlantilla = LibroCalculo.Abrir(plantilla);
        Check("la plantilla sigue igual: V8 = 217.43, sin datos de CadLink, el mismo archivo byte por byte (SHA-256)",
            Valor(deLaPlantilla, Er, "V8") is 217.43 && deLaPlantilla.Datos().Count == 0 && Hash(plantilla) == hashAntes, hashAntes[..12] + " → " + Hash(plantilla)[..12]);
        Check("desde la página no se puede escribir el origen (renglón 0, columna 7)",
            !reabierto.Escribir(Er, 0, 7, "otro origen", out _) && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) == RespuestaEnRocaDeHoja.OrigenProdisis);

        var conLon = LibroCalculo.Abrir(copia);
        conLon.Escribir(Er, 0, 5, "-97.5", out _);
        Check("escribir a mano la longitud quita el origen (el sitio ya no es con el que se calculó)", conLon.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) is null);
        Escribir(reabierto, Er, "V8", "221");
        Check("escribir a mano la a0r quita el origen: la nota de la vista y la de la memoria vuelven a «capturados por el usuario»",
            reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) is null
            && RespuestaEnRocaDeHoja.NotaDeLaMemoria(reabierto, Er)?.StartsWith(RespuestaEnRocaDeHoja.Nota + ": a0r = 221.00", StringComparison.Ordinal) == true
            && App(reabierto, LibroConFormato.Abrir(copia), Er).Sismo?.RespuestaEnRoca?.NotaDeLaVista == RespuestaEnRocaDeHoja.Nota + ".",
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(reabierto, Er) ?? "null");

        // Capturar a mano lo que muestra PRODISIS da el mismo espectro.
        var manual = Path.Combine(salida, "manual", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(manual)!);
        File.Copy(plantilla, manual);
        var aMano = LibroCalculo.Abrir(manual);
        var escrito = Escribir(aMano, Er, "V8", "220.59") && Escribir(aMano, Er, "Q11", "345.21")
                      && aMano.Escribir(Er, 0, 1, "614.91", out _) && aMano.Escribir(Er, 0, 2, "23", out _) && aMano.Escribir(Er, 0, 3, "44", out _);
        var otro = LibroCalculo.Abrir(Path.Combine(salida, "copia", LibroSismo));
        var soloLaZona = !Iguales(otro, aMano, out var dif0) && dif0.Contains("!C5: D / C", StringComparison.Ordinal);
        var conZona = Escribir(aMano, Er, "C5", "D");
        var iguales1 = Iguales(otro, aMano, out var dif1);
        Check("capturar a mano lo que muestra PRODISIS (220.59, 614.91, 345.21, 23, 44) y escoger la zona D en la leyenda da las mismas celdas en ER y EPR que «Calcular con PRODISIS» (que pone la zona solo); sin la zona, C5 es lo distinto",
            escrito && soloLaZona && conZona && iguales1, escrito ? dif0 + " · " + dif1 : "no se escribió");
        Check("y FSit y FRes son los de PRODISIS en las dos (FSit 1, FRes 2.788 en R16 y S16): el mismo espectro",
            Valor(otro, Er, "S16") is double s16 && Math.Abs(s16 - 2.7876) < 1e-4 && Valor(aMano, Er, "S16") is double s16m && s16m == s16);

        // Con otra c capturada antes: calcular con PRODISIS vuelve a poner FSit y FRes con la c y la a0r nuevas.
        var antesDe = Path.Combine(salida, "como", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(antesDe)!);
        File.Copy(plantilla, antesDe);
        var como = LibroCalculo.Abrir(antesDe);
        como.Escribir(Er, 0, 1, "500", out _);
        var conLaDeAntes = Valor(como, Er, "S16") is double s16a && Math.Abs(s16a - 500 / 217.43) < 1e-9;
        como.Escribir(Er, 0, ColumnaCalcular, "-96.7242;17.0646", out _);
        Check("con otra c capturada antes (S16 = 500/217.43), «Calcular con PRODISIS» vuelve a poner FRes con la c y la a0r de PRODISIS (S16 = 614.91/220.59 = 2.7876)",
            conLaDeAntes && Valor(como, Er, "S16") is double s16b && Math.Abs(s16b - (614.91 / 220.59)) < 1e-9, Valor(como, Er, "S16")?.ToString() ?? "null");

        // La zona que puso «Calcular con PRODISIS» se puede cambiar a mano (la leyenda); calcular otra vez la vuelve a poner.
        Escribir(como, Er, "C5", "C");
        var aMano2 = Valor(como, Er, "C5") is "C" && como.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) == RespuestaEnRocaDeHoja.OrigenProdisis;
        como.Escribir(Er, 0, ColumnaCalcular, "-99.1332;19.4326", out _);
        var cdmx = Valor(como, Er, "V8") is double a0cdmx ? FactoresDeSitioMdoc.Zona(a0cdmx) : "?";
        Check("la zona se cambia a mano después (C5 = C, sin quitar el origen de PRODISIS) y otro «Calcular con PRODISIS» (Ciudad de México) escribe la de su a0r",
            aMano2 && Valor(como, Er, "C5") is string z5 && z5 == cdmx, $"{Valor(como, Er, "C5")} / {cdmx}");

        // ---------------------------------------------------------------- 3b. «ponlo a capturar a mano»
        RespuestaEnRocaDeHoja.ConProdisis = false;
        var cm = LibroCalculo.Abrir(plantilla);
        var htmlManual = GeneradorApp.Html(App(cm, LibroConFormato.Abrir(plantilla), Er), Titulo, new[] { Er, Epr }, false);
        var vm = cm.Version;
        var rechazado = !cm.Escribir(Er, 0, ColumnaCalcular, "-96.7242;17.0646", out var eManual);
        Check("con ConProdisis = false (el «ponlo a capturar a mano»): sin «Calcular con PRODISIS» en la página (\"pp\":null), el dato del renglón 0 se rechaza y no cambia nada; la captura de la ronda 11 sigue",
            !htmlManual.Contains("\"b\":\"Calcular con PRODISIS\"", StringComparison.Ordinal) && htmlManual.Contains("\"pp\":null", StringComparison.Ordinal)
            && rechazado && cm.Version == vm && eManual!.Contains("no trae PRODISIS", StringComparison.Ordinal)
            && App(cm, LibroConFormato.Abrir(plantilla), Er).Sismo?.RespuestaEnRoca is { ConProdisis: false }, eManual ?? string.Empty);
        RespuestaEnRocaDeHoja.ConProdisis = true;

        // ---------------------------------------------------------------- 4. de punta a punta, con node
        ElScript(arnes, salida, html0, plantilla, htmlManual);
        Check("[29] la plantilla del libro de sismo es la misma byte por byte (SHA-256 antes y después)", Hash(plantilla) == hashAntes);
    }

    /// <summary>
    /// «prodisis15-demo [CARPETA]» (Program.cs): las paginas de ER para verlas en el navegador: sin calcular, calculado (claro y oscuro) y
    /// «capturar a mano».
    /// </summary>
    public static int Demo(string hojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var copia = Path.Combine(carpeta, LibroSismo);
        File.Copy(Path.Combine(hojas, LibroSismo), copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        void Escribe(string nombre, string html) => File.WriteAllText(Path.Combine(carpeta, nombre), html, new UTF8Encoding(false));
        Escribe("antes-claro.html", Pagina(calc, formato));
        calc.Escribir(Er, 0, ColumnaCalcular, "-96.7242;17.0646", out _);
        Escribe("despues-claro.html", Pagina(calc, formato));
        Escribe("despues-oscuro.html", Pagina(calc, formato, true));
        var antes = RespuestaEnRocaDeHoja.ConProdisis;
        RespuestaEnRocaDeHoja.ConProdisis = false;

        try
        {
            var m = LibroCalculo.Abrir(Path.Combine(hojas, LibroSismo));
            Escribe("manual-claro.html", Pagina(m, LibroConFormato.Abrir(Path.Combine(hojas, LibroSismo))));
        }
        finally
        {
            RespuestaEnRocaDeHoja.ConProdisis = antes;
        }

        Console.WriteLine("Páginas en " + carpeta);
        return 0;
    }

    /// <summary>Todas las celdas con valor de ER y EPR iguales en los dos calculos (a 1e-9).</summary>
    private static bool Iguales(LibroCalculo a, LibroCalculo b, out string diferencias)
    {
        var dif = new List<string>();
        var n = 0;

        foreach (var hoja in new[] { Er, Epr })
        {
            var rango = new RangoCeldas(1, 1, 560, 60);
            var va = a.Valores(hoja, rango);
            var vb = b.Valores(hoja, rango);

            foreach (var (k, x) in va)
            {
                n++;
                var y = vb.GetValueOrDefault(k);
                var igual = x is double dx && y is double dy ? Math.Abs(dx - dy) <= 1e-9 * Math.Max(1, Math.Abs(dx)) : Equals(x, y);

                if (!igual)
                {
                    dif.Add($"{hoja}!{LibroConFormato.NombreColumna(k.Columna)}{k.Fila}: {x} / {y}");
                }
            }

            if (va.Count != vb.Count)
            {
                dif.Add($"{hoja}: {va.Count} / {vb.Count} celdas");
            }
        }

        diferencias = $"{n} celdas; " + string.Join("; ", dif.Take(6));
        return dif.Count == 0 && n > 1000;
    }

    // ------------------------------------------------------------------ 4. el script, con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(d, "node")).FirstOrDefault(File.Exists);
    }

    private static JsonElement? Correr(string node, string arnes, params string[] argumentos)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);

        foreach (var a in argumentos)
        {
            inicio.ArgumentList.Add(a);
        }

        using var proceso = Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        try
        {
            return JsonDocument.Parse(salida.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check("node: el script de la página corre (js/sitio.js " + argumentos[0] + ")", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    private static void ElScript(string arnes, string salida, string html0, string plantilla, string htmlManual)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var dir = Path.Combine(salida, "node");
        Directory.CreateDirectory(dir);
        var p0 = Path.Combine(dir, "antes.html");
        var pm = Path.Combine(dir, "manual.html");
        var casos = Path.Combine(dir, "casos.json");
        File.WriteAllText(p0, html0, new UTF8Encoding(false));
        File.WriteAllText(pm, htmlManual, new UTF8Encoding(false));
        File.WriteAllText(casos, JsonSerializer.Serialize(Casos.Select(c => new[] { c.Lon, c.Lat }).ToArray()), new UTF8Encoding(false));

        // La pagina sin calcular: escribir, revisar, pulsar.
        if (Correr(node, arnes, "antes", p0, casos) is not { } r)
        {
            return;
        }

        string S(JsonElement e, string k) => e.TryGetProperty(k, out var x) ? x.ValueKind == JsonValueKind.String ? x.GetString() ?? string.Empty : x.GetRawText() : string.Empty;
        Check("node: la página de ER corre sin errores; el mapa se ve; sin cortante basal ni campo de contraseña; longitud, latitud y «Calcular con PRODISIS»",
            S(r, "errores") == "[]" && S(r, "mapaVisible") == "true" && S(r, "cortante") == "false" && S(r, "contrasena") == "0"
            && S(r, "campos") == "[\"sz-si-lon\",\"sz-si-lat\"]" && S(r, "boton") == "Calcular con PRODISIS",
            S(r, "errores") + " " + S(r, "campos") + " " + S(r, "boton"));
        Check("node: al escribir la longitud y la latitud se marca el punto, el mapa se acerca y abajo del mapa dice «El sitio: Oaxaca · pulsa «Calcular con PRODISIS» para su a0r y su zona»",
            S(r, "marca") == "true" && S(r, "acercado") == "true" && S(r, "sitio") == "El sitio: Oaxaca · pulsa «Calcular con PRODISIS» para su a0r y su zona", S(r, "sitio"));

        // Los mismos avisos en la pagina y en CadLink.
        var js = r.GetProperty("casos").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList();
        var cs = Casos.Select(c => RespuestaEnRocaDeHoja.RevisarSitio(c.Lon, c.Lat, out _, out _)).ToList();
        var distintos = Enumerable.Range(0, Casos.Length).Where(i => js.ElementAtOrDefault(i) != cs[i]).Select(i => $"«{Casos[i].Lon}», «{Casos[i].Lat}»: {js.ElementAtOrDefault(i)} / {cs[i]}").ToList();
        Check($"node: la página revisa el sitio con los mismos avisos que CadLink (RevisarSitio) en los {Casos.Length} casos", distintos.Count == 0 && js.Count == Casos.Length, string.Join(" | ", distintos));
        Check("node: con la longitud sin signo, vacía, mal escrita o fuera de la malla, la página lo dice abajo del botón y no manda nada",
            S(r, "avisos") == JsonSerializer.Serialize(new[] { "¿Es −96.7242?", "Escribe la longitud", "no es un número", "fuera de la malla" }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
            && S(r, "mandadosConError") == "0", S(r, "avisosTexto"));
        Check("node: «Calcular con PRODISIS» manda un solo dato de CadLink {f: 0, c: 8, v: \"-96.7242;17.0646\"}; mientras calcula dice «Calculando…» y no manda dos veces; Enter también calcula",
            S(r, "mandado") == "[{\"f\":0,\"c\":8,\"v\":\"-96.7242;17.0646\"}]" && S(r, "calculando") == "Calculando…" && S(r, "alRepetir") == "1"
            && S(r, "conEnter") == "[{\"f\":0,\"c\":8,\"v\":\"−96.7242;17,0646\"}]", S(r, "mandado") + " " + S(r, "calculando") + " " + S(r, "conEnter"));
        Check("node: sin respuesta, la página sigue esperando a los 5 s (PRODISIS tarda la primera vez) y a los 90 s se libera y dice que CadLink no contestó",
            S(r, "aLos5") == "Calculando…" && S(r, "liberado") == RespuestaEnRocaDeHoja.Boton && S(r, "sinRespuesta").Contains("CadLink no contestó", StringComparison.Ordinal),
            S(r, "aLos5") + " | " + S(r, "liberado") + " | " + S(r, "sinRespuesta"));
        Check("node: si CadLink contesta que no pudo (libro abierto en Excel, error), la página lo dice abajo del botón y lo libera",
            S(r, "conError") == "{\"boton\":\"Calcular con PRODISIS\",\"msg\":\"El libro está abierto en Excel: ciérralo.\"}", S(r, "conError"));
        Check("node: «O por municipio», como PRODISIS: 32 estados; sin estado no hay municipios; Oaxaca trae los 587 de la lista de PRODISIS; Oaxaca De Juárez pone lon −96.7242, lat 17.0646, lo marca en el mapa y el botón lo manda",
            r.TryGetProperty("municipio", out var mu) && mu.GetProperty("hay").GetBoolean() && mu.GetProperty("estados").GetInt32() == 32
            && mu.GetProperty("sinEstado").GetBoolean() && mu.GetProperty("oaxaca").GetInt32() == 587
            && mu.GetProperty("lon").GetString() == "-96.7242" && mu.GetProperty("lat").GetString() == "17.0646" && mu.GetProperty("marca").GetBoolean()
            && mu.GetProperty("mandado").GetRawText() == "[{\"f\":0,\"c\":8,\"v\":\"-96.7242;17.0646\"}]", S(r, "municipio"));
        Check("los municipios de PRODISIS (Sismo/Municipios): 32 estados, 2 463 municipios, todos dentro de la malla; Oaxaca De Juárez en −96.7242, 17.0646",
            CadLink.Memorias.Sismo.Municipios.Estados.Count == 32 && CadLink.Memorias.Sismo.Municipios.Estados.Sum(e => e.Municipios.Count) == 2463
            && CadLink.Memorias.Sismo.Municipios.Estados.SelectMany(e => e.Municipios).All(m => RespuestaEnRocaDeHoja.RevisarSitio(m.Lon.ToString("R", Inv), m.Lat.ToString("R", Inv), out _, out _) is null)
            && CadLink.Memorias.Sismo.Municipios.Coordenadas("Oaxaca", "oaxaca de juárez") == (-96.7242, 17.0646));
        Check("node: pulsar un punto del mapa toma su longitud y su latitud (no escribe la zona de la figura)",
            S(r, "pulsado") == "{\"lon\":\"-97.000\",\"lat\":\"18.000\",\"mandados\":0}", S(r, "pulsado"));

        // Lo que mando la pagina, escrito en otra copia como lo haria la ventana (MainWindow.Hojas.cs: {f, c, v} → LibroCalculo.Escribir).
        var m = r.GetProperty("mandadoBien");
        var otra = Path.Combine(salida, "punta", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(otra)!);
        File.Copy(plantilla, otra, true);
        var calc = LibroCalculo.Abrir(otra);
        var ok = calc.Escribir(Er, m.GetProperty("f").GetInt32(), m.GetProperty("c").GetInt32(), m.GetProperty("v").GetString() ?? string.Empty, out var error);
        calc.Guardar(otra);
        var guardado = LibroCalculo.Abrir(otra);
        Check("de punta a punta: lo que mandó la página, escrito en una copia y guardado, deja V8 = 220.59, Q11 = 345.21, c = 614.91, v = 23 y d = 44 (redondeados como la pantalla de PRODISIS)",
            ok && Valor(guardado, Er, "V8") is 220.59 && Valor(guardado, Er, "Q11") is 345.21 && guardado.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && guardado.Dato(Er, RespuestaEnRocaDeHoja.DatoV) == "23" && guardado.Dato(Er, RespuestaEnRocaDeHoja.DatoD) == "44", error ?? string.Empty);

        // La pagina despues: la que CadLink vuelve a mandar (cadlink({sismo})) y la que se abre de nuevo.
        var formato = LibroConFormato.Abrir(otra);
        var valores = Path.Combine(dir, "valores.json");
        File.WriteAllText(valores, GeneradorApp.Valores(App(guardado, formato, Er)), new UTF8Encoding(false));
        var p1 = Path.Combine(dir, "despues.html");
        File.WriteAllText(p1, Pagina(guardado, formato), new UTF8Encoding(false));

        if (Correr(node, arnes, "despues", p0, valores, p1) is not { } d)
        {
            return;
        }

        const string Calculado = "Calculado con PRODISIS 4 en lon −96.7242, lat 17.0646: a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.21 años, v máx = 23 cm/s, d máx = 44 cm (zona D por la a0r).";
        Check("node: con lo que manda CadLink después de calcular: el mensaje en verde «" + Calculado + "», las cajas con 220.59, 614.91, 345.21, 23 y 44, y la nota de PRODISIS",
            S(d, "errores") == "[]" && S(d, "bien") == Calculado && S(d, "cajas") == "[\"-96.7242\",\"17.0646\",\"220.59\",\"614.91\",\"345.21\",\"23\",\"44\"]"
            && S(d, "nota") == "a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon −96.7242, lat 17.0646.",
            S(d, "errores") + " " + S(d, "bien") + " " + S(d, "cajas") + " " + S(d, "nota"));
        Check("node: abajo del mapa «El sitio: Oaxaca, zona D (tabla 1.3 con a0r = 220.59 cm/s² de PRODISIS)», sin aviso ni «Usar D» (CadLink ya escribió D en C5), y la ficha dice que coincide",
            S(d, "sitio") == "El sitio: Oaxaca, zona D (tabla 1.3 con a0r = 220.59 cm/s² de PRODISIS)" && S(d, "usar") == "[]"
            && S(d, "ficha") == "Con a0r = 220.59 cm/s² la tabla 1.3 da la zona D: coincide con la de la hoja.", S(d, "sitio") + " " + S(d, "usar") + " " + S(d, "ficha"));
        Check("node: la página que se abre de nuevo (ya calculada) marca el sitio guardado en el mapa y lo acerca, sin escribir nada",
            S(d, "reabierta") == "{\"marca\":true,\"acercado\":true,\"lon\":\"-96.7242\",\"mandados\":0}", S(d, "reabierta"));

        // «Capturar a mano»: sin boton; la longitud se guarda sola en su dato.
        if (Correr(node, arnes, "manual", pm) is { } a)
        {
            Check("node: con ConProdisis = false, sin «Calcular con PRODISIS»: el texto de la ronda 11 («Corre tu PRODISIS…»), y la longitud y la latitud se guardan cada una en su dato (renglón 0, columnas 5 y 6) y se marcan en el mapa",
                S(a, "errores") == "[]" && S(a, "boton") == "false" && S(a, "texto").StartsWith("Corre tu PRODISIS", StringComparison.Ordinal)
                && S(a, "mandado") == "[{\"f\":0,\"c\":5,\"v\":\"-96.7242\"},{\"f\":0,\"c\":6,\"v\":\"17.0646\"}]" && S(a, "marca") == "true",
                S(a, "errores") + " " + S(a, "texto") + " " + S(a, "mandado"));
        }
    }

    // ---------------------------------------------------------------- ronda 17: el cuadro «Respuesta en roca» de ER, como el de PRODISIS
    //
    // «pon el cuadro de prodisis en cadlink en ese espacio en blanco..., donde me permita elegir el TR para el EPR y esa hoja en automatico
    // se actualice con el valor que le agregue».
    private static void CuadroDeEr17(string plantilla, string salida)
    {
        var ruta = Path.Combine(salida, "cuadro", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.Copy(plantilla, ruta);
        var calc = LibroCalculo.Abrir(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        var col = DatosDeHoja.DeNombre(RespuestaEnRocaDeHoja.DatoCalcularEpr)!.Columna;

        var sinSitio = !calc.Escribir(Er, 0, col, "100", out var e0);
        calc.Escribir(Er, 0, ColumnaCalcular, "-96.7242;17.0646", out _);
        var malTr = !calc.Escribir(Er, 0, col, "cien", out var e1);
        var bien = calc.Escribir(Er, 0, col, "100", out var e2);
        double? N(string h, string celda) => Valor(calc, h, celda) as double?;
        Check("[29] el cuadro de ER: sin sitio o con un Tr que no es número no escribe; con el sitio de Oaxaca y Tr = 100 escribe en EPR Q11 = 100, V8 = 128.58, c = 353.17, v = 14, d = 23 (ER sigue con 220.59)",
            sinSitio && e0!.Contains("Calcular con PRODISIS", StringComparison.Ordinal) && malTr && e1!.Contains("no es un número", StringComparison.Ordinal)
            && bien && N(Epr, "Q11") == 100 && N(Epr, "V8") == 128.58 && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoC) == "353.17"
            && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoV) == "14" && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoD) == "23" && N(Er, "V8") == 220.59
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoCalcularEpr) is null,
            $"{e0} | {e1} | {e2} | EPR Q11={N(Epr, "Q11")} V8={N(Epr, "V8")}");

        var r = App(calc, formato, Er).Sismo?.RespuestaEnRoca;
        Check("el cuadro de ER lee la hoja EPR: a0r 128.58, c 353.17, Tr 100, v 14, d 23, de PRODISIS",
            r?.Periodo is { A0r: 128.58, C: 353.17, Tr: 100, V: 14, D: 23, DeProdisis: true } p && p.Hoja == Epr, r?.Periodo?.ToString() ?? "null");
        var html = Pagina(calc, formato);
        Check("la página de ER lleva el cuadro junto al mapa (sz-rr) y su estado (rp) manda el Tr al dato 9",
            html.Contains("<div class=\"sz-rr\" id=\"sz-rr\"></div>", StringComparison.Ordinal)
            && html.Contains("\"rp\":{\"h\":\"ESPECTRO (EPR) MOC 2015\",\"a0r\":128.58,\"c\":353.17,\"tr\":100,\"v\":14,\"d\":23,\"dePr\":true,\"f\":0,\"col\":9}", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(salida, "cuadro.html"), html);
    }

    // ---------------------------------------------------------------- ronda 16: EPR con PRODISIS y su a0 = C7 * R16
    //
    // «si tambien lo debe calcular epr, que sean con 2 decimales», y «el excel de analisis dinamico en el EPR esta mal una formula»
    // (la a0 de EPR, C8, es =C7*R16: la a0r por FSit).
    private static void Epr16(string plantilla, string salida)
    {
        using (var zip = System.IO.Compression.ZipFile.OpenRead(plantilla))
        {
            var hoja6 = new StreamReader(zip.GetEntry("xl/worksheets/sheet6.xml")!.Open()).ReadToEnd();
            Check("[29] el libro de sismo: la a0 de EPR (C8) es =C7*R16 (la a0r por FSit), como la corrigió el usuario",
                hoja6.Contains("<c r=\"C8\" s=\"44\"><f>C7*R16</f>", StringComparison.Ordinal) && !hoja6.Contains("IF(AK8=&quot;A&quot;,R16*V8", StringComparison.Ordinal)
                && !hoja6.Contains("IF(AK8=\"A\",R16*V8", StringComparison.Ordinal));
        }

        // El sitio del usuario (su captura de la ronda 16), comparado con replica_prodisis (prodisis_a0r.py: referencia y periodo_fijo).
        var op = CadLink.Memorias.Sismo.Prodisis.Referencia(-96.939, 16.917);
        var fijo = CadLink.Memorias.Sismo.Prodisis.PeriodoDeRetornoFijo(-96.939, 16.917, 150);
        Check("PRODISIS en lon −96.939, lat 16.917 como replica_prodisis: Tr óptimo 310.44 → a0r 268.87, c 686.88, v 28, d 51, zona D; Tr = 150 → a0r 194.20, c 495.51",
            op is { Zona: "D" } && Math.Round(op.Tr, 2) == 310.44 && Math.Round(op.A0r, 2) == 268.87 && Math.Round(op.C, 2) == 686.88
            && Math.Round(op.VelocidadMaxima) == 28 && Math.Round(op.DesplazamientoMaximo) == 51
            && fijo is not null && Math.Round(fijo.A0r, 2) == 194.20 && Math.Round(fijo.C, 2) == 495.51,
            $"{op?.Tr} {op?.A0r} {op?.C} {op?.VelocidadMaxima} {op?.DesplazamientoMaximo} | {fijo?.A0r} {fijo?.C}");

        var ruta = Path.Combine(salida, "epr", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.Copy(plantilla, ruta);
        var calc = LibroCalculo.Abrir(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        double? N(string celda) => Valor(calc, Epr, celda) as double?;

        // Sin Tr no calcula; con un sitio malo tampoco.
        var conTr = Valor(calc, Epr, "Q11");
        Escribir(calc, Epr, "Q11", "");
        var sinTr = !calc.Escribir(Epr, 0, ColumnaCalcular, "-96.7242;17.0646", out var eSinTr);
        Escribir(calc, Epr, "Q11", "100");
        var malo = !calc.Escribir(Epr, 0, ColumnaCalcular, "96.7242;17.0646", out var eMalo);
        Check("EPR: sin la Tr de la hoja (Q11) o con un sitio malo no calcula y dice qué falta",
            sinTr && eSinTr!.Contains("periodo de retorno Tr", StringComparison.Ordinal) && malo && eMalo!.Contains("¿Es −96.7242?", StringComparison.Ordinal)
            && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoOrigen) is null, $"{conTr} | {eSinTr} | {eMalo}");

        var bien = calc.Escribir(Epr, 0, ColumnaCalcular, "-96.7242;17.0646", out var e);
        Check("EPR: «Calcular con PRODISIS» con Tr = 100 años en Oaxaca escribe V8 = 128.58 (a0r) y c = 353.17, v = 14, d = 23; la Tr (Q11) se queda en 100",
            bien && N("V8") == 128.58 && N("Q11") == 100 && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoC) == "353.17"
            && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoV) == "14" && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoD) == "23"
            && calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoOrigen) == RespuestaEnRocaDeHoja.OrigenProdisisPeriodo && Valor(calc, Er, "V8") is 217.43,
            e + " " + string.Join(", ", calc.Datos().Select(d => d.Hoja + ":" + d.Nombre + "=" + d.Valor)) + $" V8={N("V8")} Q11={N("Q11")}");
        Check("EPR: la a0 de la hoja (C8) es C7 × R16 con la a0r nueva", N("C8") is { } c8 && N("C7") is { } c7 && N("R16") is { } r16
            && Math.Abs(c8 - (c7 * r16)) < 1e-9 && c7 == 128.58, $"C7={N("C7")} R16={N("R16")} C8={N("C8")}");

        var nota = RespuestaEnRocaDeHoja.OrigenProdisisPeriodo + " para lon −96.7242, lat 17.0646";
        var memoria = RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, Epr);
        var vista = App(calc, formato, Epr).Sismo?.RespuestaEnRoca;
        Check("EPR: la nota de la memoria y la de la vista dicen que salen de PRODISIS para el Tr de la hoja (c y Tr con dos decimales)",
            memoria == nota + ": a0r = 128.58 cm/s², c = 353.17 cm/s², Tr = 100.00 años, v máx = 14.0 cm/s, d máx = 23.0 cm."
            && vista is { DelPeriodo: true, NotaDeLaVista: var nv } && nv == nota + ".", memoria + " | " + vista?.NotaDeLaVista);

        Escribir(calc, Epr, "Q11", "150");
        Check("EPR: cambiar a mano la Tr quita el origen (la a0r ya no es la de esa Tr) y la nota vuelve a «capturada por el usuario»",
            calc.Dato(Epr, RespuestaEnRocaDeHoja.DatoOrigen) is null
            && RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, Epr)?.StartsWith(RespuestaEnRocaDeHoja.NotaPeriodo + ": a0r = 128.58", StringComparison.Ordinal) == true,
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, Epr) ?? "null");
    }
}
