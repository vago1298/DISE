using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Complementos;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [29] EL PUNTO DE CARGA DE COMPLEMENTOS: LA RESPUESTA EN ROCA POR UBICACION (Complementos/)
//
//  Con el complemento falso de complemento-falso/ (no trae datos de nadie: da siempre los mismos numeros), en una
//  carpeta de complementos temporal a la que apunta CADLINK_ADMIN:
//
//  1. Sin carpeta (sin la variable, o con una carpeta que no existe) no hay complemento, la vista no lo trae y el
//     estado de la pagina tampoco; con la carpeta pero sin nada que cumpla el contrato (un .dll que no es de .NET,
//     uno de .NET sin la clase), tampoco, y no truena.
//  2. Con el complemento: su nombre y su nota; el estado de la pagina lo trae (sin contraseña); sin contraseña,
//     con la mala («Contraseña incorrecta», el libro no cambia) y con la buena; la segunda vez ya no la pide; la
//     longitud sin signo y un sitio fuera de su malla dan su aviso.
//  3. Lo que escribe en la copia de trabajo: V8 = 220.59, Q11 = 345.21, la c, la v y la d (los datos de CadLink),
//     el sitio y el origen; guardado y vuelto a abrir siguen; la plantilla no cambia (byte por byte) ni tiene
//     datos de CadLink. La nota de la vista y de la memoria es la del complemento, con el sitio; escribir a mano
//     la a0r la vuelve a la del usuario.
//  4. Capturar a mano lo que muestra PRODISIS (220.59, 614.91, 345.21) da el mismo espectro que el complemento:
//     todas las celdas de ER y EPR iguales, «como la tabla» y «como PRODISIS».
//  5. Cerrar: el complemento suelta sus datos (lo anota) y ya no se muestra.
//  6. El script de la pagina con node (js/complemento.js).
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaComplemento
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Er = "ESPECTRO (ER) MOC 2015";
    private const string Epr = "ESPECTRO (EPR) MOC 2015 ";
    private const string Buena = "clave de prueba";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static AppDeHoja App(LibroCalculo calc, LibroConFormato formato, string hoja) => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, null);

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

    /// <summary>El .dll del complemento falso (lo compila Prueba.csproj), o null.</summary>
    private static string? Falso(string raiz) =>
        Directory.Exists(Path.Combine(raiz, "tools", "prueba-memorias", "complemento-falso", "bin"))
            ? Directory.GetFiles(Path.Combine(raiz, "tools", "prueba-memorias", "complemento-falso", "bin"), "ComplementoFalso.dll", SearchOption.AllDirectories)
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;

    private static string[] Registro(string carpeta) =>
        File.Exists(Path.Combine(carpeta, "registro-de-prueba.txt"))
            ? File.ReadAllLines(Path.Combine(carpeta, "registro-de-prueba.txt")).Where(x => x.Length > 0).ToArray()
            : Array.Empty<string>();

    public static void Todo(string raiz, string hojas, string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var antes = Environment.GetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno);

        try
        {
            Correr(raiz, hojas, salida, arnes);
        }
        finally
        {
            Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, antes);
            SesionDeUbicacion.BuscarOtraVez();
        }
    }

    private static void Correr(string raiz, string hojas, string salida, string arnes)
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

        // ---------------------------------------------------------------- 1. sin carpeta, o sin nada que sirva
        Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, null);
        SesionDeUbicacion.BuscarOtraVez();
        var sinVariable = OperatingSystem.IsWindows() || ComplementoDeUbicacion.CarpetaDelEquipo() is null;
        Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, Path.Combine(salida, "no-existe"));
        SesionDeUbicacion.BuscarOtraVez();
        var calc = LibroCalculo.Abrir(copia);
        var formato = LibroConFormato.Abrir(copia);
        var er0 = App(calc, formato, Er);
        var html0 = GeneradorApp.Html(er0, "1. ANALISIS SISMICO DINAMICO", new[] { Er, Epr }, false);
        Check("[29] sin carpeta de complementos (sin CADLINK_ADMIN en Linux, o con una carpeta que no existe) no hay complemento, ni en la vista ni en el estado de la página",
            sinVariable && ComplementoDeUbicacion.CarpetaDelEquipo() is null && SesionDeUbicacion.Actual is null && SesionDeUbicacion.Estado(Er) is null
            && er0.Sismo?.RespuestaEnRoca is { Ubicacion: null } && html0.Contains("\"ub\":null", StringComparison.Ordinal),
            $"{sinVariable} {SesionDeUbicacion.Actual?.Nombre}");

        var admin = Path.Combine(salida, "admin");
        var basura = Path.Combine(admin, "a-otros");
        Directory.CreateDirectory(basura);
        File.WriteAllBytes(Path.Combine(basura, "no-es-de-net.dll"), Encoding.ASCII.GetBytes("MZ esto no es un ensamblado"));
        File.Copy(typeof(LibroCalculo).Assembly.Location, Path.Combine(basura, "sin-la-clase.dll"));
        Directory.CreateDirectory(Path.Combine(admin, "vacia"));
        Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, admin);
        SesionDeUbicacion.BuscarOtraVez();
        Check("con la carpeta pero sin un complemento que cumpla el contrato (un .dll que no es de .NET, uno sin la clase CadLinkComplemento, una carpeta vacía): nada, sin errores; lo saltado se dice en Problemas",
            ComplementoDeUbicacion.CarpetaDelEquipo() == Path.GetFullPath(admin) && SesionDeUbicacion.Actual is null && SesionDeUbicacion.Estado(Er) is null
            && SesionDeUbicacion.Problemas.Any(p => p.StartsWith("no-es-de-net.dll", StringComparison.Ordinal)),
            string.Join(" | ", SesionDeUbicacion.Problemas));

        if (Falso(raiz) is not { } falso)
        {
            Check("el complemento falso está compilado (complemento-falso/bin)", false, "no se encontró ComplementoFalso.dll");
            return;
        }

        var sub = Path.Combine(admin, "complemento");
        Directory.CreateDirectory(sub);
        File.Copy(falso, Path.Combine(sub, "ComplementoFalso.dll"));
        SesionDeUbicacion.BuscarOtraVez();

        // ---------------------------------------------------------------- 2. con el complemento
        var c = SesionDeUbicacion.Actual;
        Check("con el complemento falso en una subcarpeta: se carga por su contrato (sin referencias a CadLink), con su nombre y su nota, sin abrir",
            c is { Nombre: "Complemento de prueba", Nota: "Calculado en este equipo con el complemento de prueba", Abierto: false }
            && c.Archivo.EndsWith("ComplementoFalso.dll", StringComparison.Ordinal) && c.Carpeta == Path.GetFullPath(admin),
            c is null ? string.Join(" | ", SesionDeUbicacion.Problemas) : c.Archivo);
        Check("el .dll del complemento no queda tomado (se lee a memoria): se puede reemplazar con CadLink abierto",
            Probar(() => File.Copy(falso, Path.Combine(sub, "ComplementoFalso.dll"), true)));

        var er1 = App(calc, formato, Er);
        var html1 = GeneradorApp.Html(er1, "1. ANALISIS SISMICO DINAMICO", new[] { Er, Epr }, false);
        Check("la vista de ER lo trae (nombre, sin abrir, sin mensaje) y el estado de la página también (con el texto del botón y sin contraseña); EPR no",
            er1.Sismo?.RespuestaEnRoca?.Ubicacion is { Nombre: "Complemento de prueba", Abierto: false, Mensaje: null }
            && html1.Contains("\"ub\":{\"n\":\"Complemento de prueba\",\"b\":\"Calcular con Complemento de prueba\",\"ab\":false", StringComparison.Ordinal)
            && App(calc, formato, Epr).Sismo is { RespuestaEnRoca: null });

        var v0 = calc.Version;
        var sinClave = SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", null);
        Check("sin contraseña (la primera vez) la pide y no abre", sinClave is { Respuesta: null } && sinClave.Error!.Contains("Escribe la contraseña", StringComparison.Ordinal)
            && !c!.Abierto && Registro(admin).Length == 0, sinClave.Error ?? string.Empty);
        var mala = SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", "otra");
        var erMala = App(calc, formato, Er).Sismo?.RespuestaEnRoca;
        Check("con la contraseña mala: «Contraseña incorrecta» (el error del complemento), sin abrir; el libro no cambia; la vista lo dice",
            mala is { Respuesta: null, Error: "Contraseña incorrecta" } && !c!.Abierto && calc.Version == v0 && Valor(calc, Er, "V8") is 217.43
            && erMala?.Ubicacion is { Mensaje: "Contraseña incorrecta", Bien: false, Abierto: false } && Registro(admin).SequenceEqual(new[] { "abrir mal" }),
            mala.Error + " " + string.Join(",", Registro(admin)));
        var sinSigno = SesionDeUbicacion.CalcularSitio(Er, "96.7242", "17.0646", Buena);
        Check("la longitud sin su signo: dice que al oeste es negativa y propone −96.7242 (no abre ni escribe)",
            sinSigno is { Respuesta: null } && sinSigno.Error!.Contains("¿Es −96.7242?", StringComparison.Ordinal) && !c!.Abierto, sinSigno.Error ?? string.Empty);
        Check("lo que no es número: pide grados con decimales", SesionDeUbicacion.CalcularSitio(Er, "96° 43'", "17", Buena).Error?.Contains("grados con decimales", StringComparison.Ordinal) == true);
        var buena = SesionDeUbicacion.CalcularSitio(Er, "−96.7242", "17,0646", Buena);
        Check("con la contraseña buena (y el menos de imprenta, la coma decimal): abre y da la respuesta del sitio sin tocar el libro",
            buena is { Error: null, Respuesta: { } rb, Longitud: -96.7242, Latitud: 17.0646 } && Math.Abs(rb.A0r - 220.5875) < 1e-4 && c!.Abierto && calc.Version == v0
            && Registro(admin).SequenceEqual(new[] { "abrir mal", "abrir bien", "respuesta" }), buena.Error + " " + string.Join(",", Registro(admin)));
        var otra = SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", null);
        Check("la segunda vez en la sesión ya no pide la contraseña (no vuelve a abrir)",
            otra.Respuesta is not null && Registro(admin).Count(x => x.StartsWith("abrir", StringComparison.Ordinal)) == 2);
        var fuera = SesionDeUbicacion.CalcularSitio(Er, "-60", "17", null);
        Check("un sitio donde el complemento no tiene datos: lo dice (fuera de su malla o sin signo)",
            fuera.Respuesta is null && fuera.Error!.Contains("no tiene datos para ese sitio", StringComparison.Ordinal), fuera.Error ?? string.Empty);
        Check("el resultado no lleva la contraseña (ni el mensaje que ve la página)",
            !JsonSerializer.Serialize(buena).Contains(Buena, StringComparison.Ordinal) && !html1.Contains(Buena, StringComparison.Ordinal));

        // ---------------------------------------------------------------- 3. lo que escribe en la copia
        var error = SesionDeUbicacion.Poner(calc, Er, buena);
        double? N(string celda) => Valor(calc, Er, celda) as double?;
        Check("Poner escribe en la copia: V8 = 220.59 (a0r), Q11 = 345.21 (Tr), y en los datos de CadLink c = 614.91, v = 23, d = 44, el sitio y el origen (la nota del complemento)",
            error is null && N("V8") == 220.59 && N("Q11") == 345.21 && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoV) == "23" && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoD) == "44"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoLongitud) == "-96.7242" && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoLatitud) == "17.0646"
            && calc.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) == "Calculado en este equipo con el complemento de prueba" && calc.HayCambios,
            error + " " + string.Join(", ", calc.Datos().Select(d => d.Nombre + "=" + d.Valor)) + $" V8={N("V8")} Q11={N("Q11")}");
        var r3 = App(calc, formato, Er).Sismo?.RespuestaEnRoca;
        var estado3 = GeneradorApp.Valores(App(calc, formato, Er));
        Check("la vista: zona D por la a0r, FRes 2.788 de CadLink, el sitio en las cajas, el mensaje «Calculado con…» y la nota del complemento",
            r3 is { Calculo.Zona: "D", Longitud: -96.7242, Latitud: 17.0646, Origen: "Calculado en este equipo con el complemento de prueba" }
            && Math.Abs(r3.Calculo.FRes - 2.7876) < 1e-4 && r3.Ubicacion is { Abierto: true, Bien: true } u3
            && u3.Mensaje!.StartsWith("Calculado con Complemento de prueba en longitud −96.7242°, latitud 17.0646°: a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.21 años, v máx = 23 cm/s, d máx = 44 cm (zona D", StringComparison.Ordinal)
            && estado3.Contains("\"nota\":\"Calculado en este equipo con el complemento de prueba.\"", StringComparison.Ordinal),
            r3?.Ubicacion?.Mensaje ?? "null");
        var nota = RespuestaEnRocaDeHoja.NotaDeLaMemoria(calc, Er);
        Check("la nota de la memoria es la del complemento, con el sitio (no «capturados por el usuario»)",
            nota == "Calculado en este equipo con el complemento de prueba (longitud −96.7242°, latitud 17.0646°): a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.21 años, v máx = 23.0 cm/s, d máx = 44.0 cm."
            || (nota?.StartsWith("Calculado en este equipo con el complemento de prueba (longitud −96.7242°, latitud 17.0646°): a0r = 220.59 cm/s², c = 614.91 cm/s²", StringComparison.Ordinal) == true
                && !nota.Contains("capturados por el usuario", StringComparison.Ordinal)), nota ?? "null");

        calc.Guardar(copia);
        var reabierto = LibroCalculo.Abrir(copia);
        Check("guardado y vuelto a abrir: V8, Q11, la c, la v, la d, el sitio y el origen siguen en la copia",
            Valor(reabierto, Er, "V8") is 220.59 && Valor(reabierto, Er, "Q11") is 345.21 && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoC) == "614.91"
            && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoLongitud) == "-96.7242" && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) is { Length: > 0 });
        var deLaPlantilla = LibroCalculo.Abrir(plantilla);
        Check("la plantilla sigue igual: V8 = 217.43, sin datos de CadLink, el mismo archivo byte por byte (SHA-256)",
            Valor(deLaPlantilla, Er, "V8") is 217.43 && deLaPlantilla.Datos().Count == 0 && Hash(plantilla) == hashAntes, hashAntes[..12] + " → " + Hash(plantilla)[..12]);
        var origenNo = !reabierto.Escribir(Er, 0, 7, "otro origen", out _);
        var lonSi = reabierto.Escribir(Er, 0, 5, "−97.5", out _) && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoLongitud) == "-97.5";
        var rangoNo = !reabierto.Escribir(Er, 0, 5, "-200", out var eRango);
        Check("desde la página no se puede escribir el origen (renglón 0, columna 7); la longitud sí, con su signo y su rango",
            origenNo && lonSi && rangoNo && eRango?.Contains("de -180 a 180", StringComparison.Ordinal) == true
            && reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) is { Length: > 0 }, eRango ?? string.Empty);
        Escribir(reabierto, Er, "V8", "221");
        Check("escribir a mano la a0r quita el origen: la nota vuelve a «capturados por el usuario»",
            reabierto.Dato(Er, RespuestaEnRocaDeHoja.DatoOrigen) is null
            && RespuestaEnRocaDeHoja.NotaDeLaMemoria(reabierto, Er)?.StartsWith(RespuestaEnRocaDeHoja.Nota + ": a0r = 221.00", StringComparison.Ordinal) == true,
            RespuestaEnRocaDeHoja.NotaDeLaMemoria(reabierto, Er) ?? "null");

        // ---------------------------------------------------------------- 4. lo mismo capturado a mano
        var manual = Path.Combine(salida, "manual", LibroSismo);
        Directory.CreateDirectory(Path.GetDirectoryName(manual)!);
        File.Copy(plantilla, manual);
        var aMano = LibroCalculo.Abrir(manual);
        var escrito = Escribir(aMano, Er, "V8", "220.59") && Escribir(aMano, Er, "Q11", "345.21")
                      && aMano.Escribir(Er, 0, 1, "614.91", out _) && aMano.Escribir(Er, 0, 2, "23", out _) && aMano.Escribir(Er, 0, 3, "44", out _);
        var iguales1 = Iguales(calc, aMano, out var dif1);
        Check("modo usuario: capturar a mano lo que muestra PRODISIS (220.59, 614.91, 345.21, 23, 44) da las mismas celdas en ER y EPR que el complemento, «como la tabla»",
            escrito && iguales1, escrito ? dif1 : "no se escribió");
        calc.Escribir(Er, 0, 4, RespuestaEnRocaDeHoja.ModoProdisis, out _);
        aMano.Escribir(Er, 0, 4, RespuestaEnRocaDeHoja.ModoProdisis, out _);
        Check("y «como PRODISIS» (FSit 1, FRes 2.788 en R16 y S16): las mismas celdas, el mismo espectro",
            Iguales(calc, aMano, out var dif2) && Valor(calc, Er, "S16") is double s16 && Math.Abs(s16 - 2.7876) < 1e-4, dif2);

        // ---------------------------------------------------------------- 6. el script (antes de cerrar: la pagina con el complemento sin abrir)
        ElScript(arnes, html0, html1, estado3);

        // ---------------------------------------------------------------- 5. cerrar
        SesionDeUbicacion.Cerrar();
        Check("al cerrar CadLink: el complemento suelta sus datos (Cerrar, lo anota) y ya no se muestra ni se vuelve a buscar",
            c!.Cerrado && !c.Abierto && Registro(admin).LastOrDefault() == "cerrar" && SesionDeUbicacion.Actual is null && SesionDeUbicacion.Estado(Er) is null
            && SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", Buena).Respuesta is null,
            string.Join(",", Registro(admin)));
        Check("cerrar otra vez no hace nada (no lo anota dos veces)", Probar(SesionDeUbicacion.Cerrar) && Registro(admin).Count(x => x == "cerrar") == 1);
        Check("[29] la plantilla del libro de sismo es la misma byte por byte (SHA-256 antes y después)", Hash(plantilla) == hashAntes);
    }

    /// <summary>
    /// «ubicacion LON LAT [CARPETA]» (Program.cs): de punta a punta con el complemento de CADLINK_ADMIN, como lo haria la ventana: la vista de
    /// ER lo ofrece, «Calcular con …» con la contraseña (un renglon de la entrada), lo escrito en una copia del libro de sismo, guardada y
    /// vuelta a abrir, y el cierre. Escribe un JSON con lo que quedo; sale 0 si se pudo.
    /// </summary>
    public static int PuntaAPunta(string hojas, string lon, string lat, string salida)
    {
        var plantilla = Path.Combine(hojas, LibroSismo);
        var hash = Hash(plantilla);
        Directory.CreateDirectory(salida);
        var copia = Path.Combine(salida, LibroSismo);
        File.Copy(plantilla, copia, true);
        SesionDeUbicacion.BuscarOtraVez();

        if (SesionDeUbicacion.Actual is not { } c)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { error = "sin complemento en " + (ComplementoDeUbicacion.CarpetaDelEquipo() ?? "(sin carpeta)"), problemas = SesionDeUbicacion.Problemas }));
            return 2;
        }

        var calc = LibroCalculo.Abrir(copia);
        var vista = App(calc, LibroConFormato.Abrir(copia), Er).Sismo?.RespuestaEnRoca?.Ubicacion;
        var contrasena = Console.In.ReadLine() ?? string.Empty;
        var r = SesionDeUbicacion.CalcularSitio(Er, lon, lat, contrasena);
        contrasena = string.Empty;
        var error = r.Error ?? SesionDeUbicacion.Poner(calc, Er, r);
        string? leido = null;
        object? a0r = null, tr = null;

        if (error is null)
        {
            calc.Guardar(copia);
            var otra = LibroCalculo.Abrir(copia);
            a0r = Valor(otra, Er, "V8");
            tr = Valor(otra, Er, "Q11");
            leido = string.Join(", ", otra.Datos().Select(d => d.Nombre + " = " + d.Valor));
        }

        var abierto = c.Abierto;
        SesionDeUbicacion.Cerrar();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            boton = vista is null ? null : "Calcular con " + vista.Nombre,
            error,
            V8 = a0r,
            Q11 = tr,
            datos = leido,
            mensaje = r.Respuesta is null ? null : SesionDeUbicacion.Texto(r),
            nota = error is null ? RespuestaEnRocaDeHoja.NotaDeLaMemoria(LibroCalculo.Abrir(copia), Er) : null,
            abierto,
            cerrado = c.Cerrado,
            plantillaIgual = Hash(plantilla) == hash,
            copia,
        }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return error is null && Hash(plantilla) == hash ? 0 : 1;
    }

    /// <summary>
    /// «complemento-demo [CARPETA]» (Program.cs): las paginas de ER con el complemento falso para verlas: sin abrir (claro), con la contraseña
    /// mala (oscuro) y ya calculado (claro y oscuro), sobre una copia de la plantilla.
    /// </summary>
    public static int Demo(string raiz, string hojas, string carpeta)
    {
        var antes = Environment.GetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno);

        try
        {
            Directory.CreateDirectory(carpeta);
            var admin = Path.Combine(carpeta, "admin");
            var sub = Path.Combine(admin, "complemento");
            Directory.CreateDirectory(sub);
            File.Copy(Falso(raiz) ?? throw new FileNotFoundException("Compila la prueba: falta ComplementoFalso.dll"), Path.Combine(sub, "ComplementoFalso.dll"), true);
            Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, admin);
            SesionDeUbicacion.BuscarOtraVez();
            var copia = Path.Combine(carpeta, LibroSismo);
            File.Copy(Path.Combine(hojas, LibroSismo), copia, true);
            var calc = LibroCalculo.Abrir(copia);
            var formato = LibroConFormato.Abrir(copia);

            void Pagina(string nombre, bool oscuro)
            {
                var html = GeneradorApp.Html(App(calc, formato, Er), "1. ANALISIS SISMICO DINAMICO", new[] { Er, Epr }, oscuro);
                File.WriteAllText(Path.Combine(carpeta, nombre), html, new UTF8Encoding(false));
            }

            Pagina("antes-claro.html", false);
            SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", "otra");
            Pagina("mala-oscuro.html", true);
            var r = SesionDeUbicacion.CalcularSitio(Er, "-96.7242", "17.0646", Buena);
            SesionDeUbicacion.Poner(calc, Er, r);
            Pagina("despues-claro.html", false);
            Pagina("despues-oscuro.html", true);
            Console.WriteLine("Páginas en " + carpeta);
            return 0;
        }
        finally
        {
            SesionDeUbicacion.Cerrar();
            Environment.SetEnvironmentVariable(ComplementoDeUbicacion.VariableDeEntorno, antes);
            SesionDeUbicacion.BuscarOtraVez();
        }
    }

    private static bool Probar(Action a)
    {
        try
        {
            a();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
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

    // ------------------------------------------------------------------ 6. el script, con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(d, "node")).FirstOrDefault(File.Exists);
    }

    private static void ElScript(string arnes, string sinComplemento, string conComplemento, string abierto)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script del complemento no se prueba aquí)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias-complemento");
        Directory.CreateDirectory(dir);
        var p0 = Path.Combine(dir, "sin.html");
        var p1 = Path.Combine(dir, "con.html");
        var va = Path.Combine(dir, "abierto.json");
        File.WriteAllText(p0, sinComplemento, new UTF8Encoding(false));
        File.WriteAllText(p1, conComplemento, new UTF8Encoding(false));
        File.WriteAllText(va, abierto, new UTF8Encoding(false));
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(p0);
        inicio.ArgumentList.Add(p1);
        inicio.ArgumentList.Add(va);
        using var proceso = Process.Start(inicio)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();

        if (!proceso.WaitForExit(120_000))
        {
            proceso.Kill(true);
        }

        JsonElement r;

        try
        {
            r = JsonDocument.Parse(salida.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            Check("node: el script del complemento corre", false, (salida.Result + " " + errores.Result).Trim());
            return;
        }

        string S(string k) => r.TryGetProperty(k, out var x) ? x.ValueKind == JsonValueKind.String ? x.GetString() ?? string.Empty : x.GetRawText() : string.Empty;
        Check("node: sin complemento, el recuadro de la respuesta en roca no trae nada de él (ni campos de sitio, ni contraseña, ni botón)",
            S("errores") == "[]" && S("sinCaja") == "true" && S("sinUb") == "true" && S("sinBoton") == "true", S("errores") + " " + S("sinCaja") + " " + S("sinUb"));
        Check("node: con el complemento, longitud, latitud, contraseña (campo de contraseña, sin autocompletar) y el botón «Calcular con Complemento de prueba»",
            S("campos") == "[\"sz-ub-lon\",\"sz-ub-lat\",\"sz-ub-pw\"]" && S("tipo") == "password" && S("autocompletar") == "off"
            && S("boton") == "Calcular con Complemento de prueba", S("campos") + " " + S("tipo") + " " + S("boton"));
        Check("node: el botón manda {ubicacion: {lon, lat, contrasena}} una vez a CadLink; el campo de la contraseña se vacía y la lista de la página la guarda oculta",
            S("mandado") == "[{\"ubicacion\":{\"lon\":\"-96.7242\",\"lat\":\"17.0646\",\"contrasena\":\"clave de prueba\"}}]"
            && S("pwDespues") == string.Empty && S("listaDeLaPagina") == "[{\"ubicacion\":{\"lon\":\"-96.7242\",\"lat\":\"17.0646\",\"contrasena\":\"(oculta)\"}}]"
            && !S("paginaTraeLaClave").Contains("true", StringComparison.Ordinal),
            S("mandado") + " " + S("pwDespues") + " " + S("listaDeLaPagina") + " " + S("paginaTraeLaClave"));
        Check("node: mientras calcula, el botón dice «Calculando…» y no se puede volver a pulsar (no manda dos veces)",
            S("calculando") == "Calculando…" && S("deshabilitado") == "true" && S("mandadosAlRepetir") == "1", S("calculando") + " " + S("mandadosAlRepetir"));
        Check("node: con el estado que manda CadLink (abierto, «Calculado con…»): ya no hay campo de contraseña, el mensaje en verde, el sitio en sus cajas, la a0r 220.59, la nota del complemento",
            S("trasPw") == "false" && S("trasBien").StartsWith("Calculado con Complemento de prueba", StringComparison.Ordinal) && S("trasLon") == "-96.7242"
            && S("trasA0r") == "220.59" && S("trasNota") == "Calculado en este equipo con el complemento de prueba." && S("trasBoton") == "Calcular con Complemento de prueba",
            S("trasPw") + " " + S("trasBien") + " " + S("trasLon") + " " + S("trasA0r") + " " + S("trasNota"));
        Check("node: Enter en la latitud también calcula (sin contraseña: ya está abierto)",
            S("conEnter") == "[{\"ubicacion\":{\"lon\":\"-96.7242\",\"lat\":\"17.0646\"}}]", S("conEnter"));
    }
}
