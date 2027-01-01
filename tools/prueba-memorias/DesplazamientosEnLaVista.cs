using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  [35] RONDA 22: LOS DESPLAZAMIENTOS DE ETABS O SAP2000 EN 3D JUNTO A CADA TABLA DE DESPLAZAMIENTOS HORIZONTALES, SU FOTO EN LA
//  MEMORIA Y EL ENCUADRE DE LOS MODOS
//
//  1. Lo leido (DesplazamientosDeEtabs, aqui armado con un edificio de prueba de 5 pisos y los desplazamientos de las tablas de la
//     hoja, nudo por nudo, con algo de torsion) va en la parte de CadLink de la copia (customXml, urn:cadlink:desplazamientos-etabs:1):
//     se vuelve a leer igual, se quita con todo lo suyo, las hojas no cambian y la plantilla tampoco (SHA-256). Un dato roto no cuenta.
//  2. La vista de la hoja sin leer: arriba el recuadro con los nombres de los cuatro casos y los botones; cada tabla con su aviso y los
//     botones a un lado (el par tabla–3D), y ningun lienzo. Con lo leido: cuatro lienzos, cada uno a la derecha de SU tabla (servicio X,
//     servicio Y, colapso X, colapso Y), en los dos temas, con la firma que cambia; el modelo que cambio despues lo dice.
//  3. El script con node (js/despl22.js): los cuatro animan solos, pausar, la deformada maxima, otra amplificacion, la planta, una
//     ventana angosta; el dibujo llena su lienzo (y cabe) al abrir y despues de cada cosa. Los modos (ModosHtml) tambien llenan el suyo.
//  4. La memoria: en 2.3.6 y 2.3.7, con lo leido, la foto de la vista (los desplazamientos de cada nudo, el pie con la fuente «leídos
//     de ETABS»); sin lo leido, las de la ronda 21 (la hoja como diafragma rigido sobre el modelo de los modos).
//
//  «dotnet run -- despl22» corre solo esta seccion; «despl22-demo [CARPETA]» escribe las paginas y los SVG para verlos.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaDesplazamientosEnLaVista
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string Hoja = "DESPLAZAMIENTOS HORIZONTALES";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly string[] Roles = { "servicio-x", "servicio-y", "colapso-x", "colapso-y" };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    // ------------------------------------------------------------------------------------ lo leido, de prueba

    /// <summary>
    /// Lo que leeria el boton de un edificio de 4 × 3 claros y 5 pisos (15 m): cada nudo se mueve lo que dice la tabla de la hoja a su
    /// altura (∆real, interpolado), un poco mas en la orilla (torsion) y un 8 % en la otra direccion.
    /// </summary>
    internal static DesplazamientosDeEtabs Leido(LibroCalculo calc, string archivo = "", string firma = "")
    {
        var tablas = DesplazamientosDeHoja.Leer(calc, Hoja);
        var e = PruebaModos.Edificio.Generar(4, 3, 5, 6, 5, 3, 0, muros: true);
        var xyz = e.Nudos.SelectMany(n => new[] { (float)n.X, (float)n.Y, (float)n.Z }).ToArray();
        var casos = new List<CasoDeDesplazamientos>();

        foreach (var rol in Roles)
        {
            var r = DesplazamientosDeEtabs.Roles.First(x => x.Rol == rol);
            var t = tablas.First(x => x.Estado == r.Estado && x.Direccion == r.Direccion);
            var z = new List<double> { 0 };
            var u = new List<double> { 0 };

            foreach (var en in t.Entrepisos)
            {
                z.Add(z[^1] + en.Altura);
                u.Add(en.Desplazamiento);
            }

            var v = new float[e.Nudos.Count * 4];

            for (var i = 0; i < e.Nudos.Count; i++)
            {
                var (x, y, zz) = e.Nudos[i];
                var h = DesplazamientosEnTresD.Interpolar(z.ToArray(), u.ToArray(), zz * 15.2 / 15);
                var principal = h * (1 + (0.15 * (r.Direccion == "X" ? (y - 7.5) / 7.5 : (x - 12) / 12)));
                v[(4 * i) + (r.Direccion == "X" ? 0 : 1)] = (float)principal;
                v[(4 * i) + (r.Direccion == "X" ? 1 : 0)] = (float)(0.08 * h);
                v[(4 * i) + 2] = (float)(-0.02 * h);
                v[(4 * i) + 3] = (float)(1e-5 * h);
            }

            casos.Add(new CasoDeDesplazamientos(rol, r.PorOmision, r.PorOmision, r.Estado == "servicio", true, e.Nudos.Count, v));
        }

        return new DesplazamientosDeEtabs
        {
            Hoja = Hoja,
            Programa = "ETABS",
            Version = "22.1.0",
            Archivo = archivo,
            FirmaArchivo = firma,
            Leido = "2026-01-05T10:30:00",
            Unidades = "kgf-cm",
            Nombres = e.Nudos.Select((_, i) => (i + 1).ToString(Inv)).ToArray(),
            Xyz = xyz,
            Barras = e.Barras.SelectMany(b => new[] { b.A, b.B }).ToArray(),
            Areas = e.Areas.SelectMany(a => new[] { a.Muro ? 1 : 0, a.V.Length }.Concat(a.V)).ToArray(),
            Casos = casos,
        };
    }

    private static List<string> Partes(string ruta)
    {
        using var z = ZipFile.OpenRead(ruta);
        return z.Entries.Select(x => x.FullName).ToList();
    }

    private static byte[] Parte(string ruta, string nombre)
    {
        using var z = ZipFile.OpenRead(ruta);
        using var s = z.GetEntry(nombre)!.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static string Pagina(string ruta, bool oscuro = false)
    {
        var calc = LibroCalculo.Abrir(ruta);
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(ruta), Hoja, Path.GetFileName(ruta));
        return GeneradorApp.Html(app, "1. ANALISIS SISMICO DINAMICO", new[] { Hoja }, oscuro);
    }

    // ------------------------------------------------------------------------------------ la prueba

    public static void Todo(string carpetaHojas, string salida, string js, Action<string, bool, string> check)
    {
        _check = check;
        var plantilla = Path.Combine(carpetaHojas, LibroSismo);
        var hash = Hash(plantilla);

        if (Directory.Exists(salida))
        {
            Directory.Delete(salida, true);
        }

        Directory.CreateDirectory(salida);
        var copia = ElArchivo(plantilla, salida);
        LaVista(plantilla, copia, salida, js);
        LosModos(carpetaHojas, salida, js);
        LaMemoria(carpetaHojas, Path.Combine(salida, "memoria"));
        Check("la plantilla del libro de sismo no cambió (SHA-256)", Hash(plantilla) == hash);
    }

    // ------------------------------------------------------------------------------------ 1. el archivo

    private static string ElArchivo(string plantilla, string salida)
    {
        var sin = Path.Combine(salida, "sin-leer.xlsm");
        File.Copy(plantilla, sin, true);
        LibroCalculo.Abrir(sin).Guardar(sin);

        var copia = Path.Combine(salida, "leido.xlsm");
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        var d = Leido(calc);
        calc.PonerDesplazamientosLeidos(d);
        calc.Guardar(copia);
        var otra = LibroCalculo.Abrir(copia);
        var vuelta = otra.DesplazamientosLeidos(Hoja);
        Check($"lo leído se guarda en la copia y se vuelve a leer igual ({d.Nudos} nudos, {d.NumeroDeBarras} barras, {d.NumeroDeAreas} áreas, 4 casos)",
            vuelta is not null && vuelta.Huella == d.Huella && vuelta.Casos.Count == 4 && vuelta.Programa == "ETABS" && vuelta.Version == "22.1.0"
            && vuelta.Xyz.SequenceEqual(d.Xyz) && vuelta.Casos[2].U.SequenceEqual(d.Casos[2].U), vuelta?.Huella + " " + d.Huella);

        var partes = Partes(copia).Except(Partes(sin)).ToList();
        var item = partes.FirstOrDefault(p => p.StartsWith("customXml/item", StringComparison.Ordinal) && !p.Contains("Props", StringComparison.Ordinal));
        var xml = item is null ? string.Empty : Encoding.UTF8.GetString(Parte(copia, item));
        Check($"en una parte de CadLink (customXml, con su itemProps y su relación: {string.Join(", ", partes)}), con el urn y compacta ({xml.Length / 1024} KB)",
            partes.Count == 3 && xml.Contains(DesplazamientosDeEtabs.Urn, StringComparison.Ordinal) && xml.Length < 60_000
            && Encoding.UTF8.GetString(Parte(copia, "xl/_rels/workbook.xml.rels")).Contains("../" + item, StringComparison.Ordinal)
            && Encoding.UTF8.GetString(Parte(copia, "[Content_Types].xml")).Contains("/customXml/itemProps", StringComparison.Ordinal));
        Check("las hojas son las de la copia guardada sin leer (nada en una celda) y el proyecto de VBA el de la plantilla",
            Partes(sin).Where(p => p.StartsWith("xl/worksheets/", StringComparison.Ordinal)).All(p => Parte(sin, p).SequenceEqual(Parte(copia, p)))
            && Parte(plantilla, "xl/vbaProject.bin").SequenceEqual(Parte(copia, "xl/vbaProject.bin")));

        // Un dato roto (otro largo de los desplazamientos) no se toma: el caso no cuenta.
        var raro = System.Text.RegularExpressions.Regex.Replace(xml, "(<caso rol=\"servicio-x\"[^>]*>)[^<]*", "$1AAAA");
        Check("una parte con un caso de otro largo lo deja fuera (los demás se leen); una que no es XML de CadLink no cuenta",
            DesplazamientosDeEtabs.DeXml(XmlDocumentoDe.Cargar(raro)) is { Casos.Count: 3 } && DesplazamientosDeEtabs.DeXml(XmlDocumentoDe.Cargar("<otra xmlns=\"urn:x\"/>")) is null);

        // Quitarlo: la parte se va con todo lo suyo.
        var quitada = Path.Combine(salida, "quitada.xlsm");
        File.Copy(copia, quitada, true);
        var cq = LibroCalculo.Abrir(quitada);
        cq.PonerDesplazamientosLeidos(null);
        cq.Guardar(quitada);
        Check("sin nada leído, la parte se quita con su itemProps y su relación", Partes(quitada).Except(Partes(sin)).Count() == 0
            && !Encoding.UTF8.GetString(Parte(quitada, "xl/_rels/workbook.xml.rels")).Contains(item ?? "?", StringComparison.Ordinal), string.Join(", ", Partes(quitada).Except(Partes(sin))));

        // Los nombres de los casos: datos de CadLink de la hoja (renglon 0, columnas 11 a 14), texto libre.
        var cn = LibroCalculo.Abrir(copia);
        var ok = cn.Escribir(Hoja, LibroCalculo.FilaDeDatos, 11, "  SERV_X  ", out var error);
        cn.Guardar(copia);
        Check("el nombre de un caso escrito en la vista se guarda como dato de CadLink (sin espacios de más) y no en una celda",
            ok && LibroCalculo.Abrir(copia).Dato(Hoja, DesplazamientosDeEtabs.Roles[0].Dato) == "SERV_X" && DatosDeHoja.DeColumna(11)?.Texto == true, error ?? string.Empty);
        cn = LibroCalculo.Abrir(copia);
        cn.Escribir(Hoja, LibroCalculo.FilaDeDatos, 11, string.Empty, out _);
        cn.Guardar(copia);

        // Los nombres: variantes.
        var rx = DesplazamientosDeEtabs.Roles[0];
        var rc = DesplazamientosDeEtabs.Roles[2];
        Check("los nombres se buscan sin mayúsculas, espacios ni guiones, y con sus variantes (SERVICIO_X, SERVX, SX DIN, SISMO X DIN), primero en las combinaciones",
            DesplazamientosDeEtabs.Buscar("SERVICIO X", rx, new[] { "Dead" }, new[] { "servicio_x" }) == ("servicio_x", true)
            && DesplazamientosDeEtabs.Buscar("SERVICIO X", rx, new[] { "SERVX" }, Array.Empty<string>()) == ("SERVX", false)
            && DesplazamientosDeEtabs.Buscar("SX_DIN", rc, new[] { "SISMO X DIN" }, Array.Empty<string>()) == ("SISMO X DIN", false)
            && DesplazamientosDeEtabs.Buscar("SX_DIN", rc, new[] { "SY_DIN" }, Array.Empty<string>()) is null
            && DesplazamientosDeEtabs.Buscar("MI CASO", rc, new[] { "SX_DIN", "mi-caso" }, Array.Empty<string>()) == ("mi-caso", false)
            && DesplazamientosDeEtabs.Buscar("MI CASO", rc, new[] { "SX_DIN" }, Array.Empty<string>()) is null);
        return copia;
    }

    /// <summary>Un XmlDocument de un texto (para las pruebas de la parte rota).</summary>
    private static class XmlDocumentoDe
    {
        public static System.Xml.XmlDocument Cargar(string t)
        {
            var d = new System.Xml.XmlDocument();
            d.LoadXml(t);
            return d;
        }
    }

    // ------------------------------------------------------------------------------------ 2 y 3. la vista

    private static void LaVista(string plantilla, string copia, string salida, string js)
    {
        var sinLeer = Path.Combine(salida, "vista-sin-leer.xlsm");
        File.Copy(plantilla, sinLeer, true);
        var html0 = Pagina(sinLeer);
        File.WriteAllText(Path.Combine(salida, "vista-sin-leer.html"), html0, new UTF8Encoding(false));
        var pares0 = Pares(html0);
        Check("sin leer: cada una de las cuatro tablas en su par, con el aviso y los botones de ETABS y SAP2000 a su lado, y ningún lienzo",
            pares0.Select(p => p.Rol).SequenceEqual(Roles) && pares0.All(p => p.Tabla && !p.Lienzo && p.Botones == 2)
            && !html0.Contains("window.__despl", StringComparison.Ordinal), string.Join(" | ", pares0));
        Check("arriba de la primera tabla, el recuadro: «todavía no se leen», los cuatro nombres (vacíos, con SERVICIO X… de muestra) y los dos botones",
            html0.IndexOf("id=\"dz-cabecera\"", StringComparison.Ordinal) is var ic && ic > 0 && ic < html0.IndexOf("id=\"dz-par-servicio-x\"", StringComparison.Ordinal)
            && WebUtility.HtmlDecode(html0).Contains("Todavía no se leen", StringComparison.Ordinal) && Roles.Select((_, i) => "id=\"v0_" + (11 + i) + "\"").All(html0.Contains)
            && html0.Contains("placeholder=\"SX_DIN\"", StringComparison.Ordinal)
            && html0.Contains("data-m=\"" + CadLink.Memorias.Macros.MacrosDeCadLink.LeerDesplazamientosEtabs + "\"", StringComparison.Ordinal));

        var html = Pagina(copia);
        var oscuro = Pagina(copia, oscuro: true);
        var texto = WebUtility.HtmlDecode(html);
        File.WriteAllText(Path.Combine(salida, "vista-leido.html"), html, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(salida, "vista-leido-oscuro.html"), oscuro, new UTF8Encoding(false));
        var pares = Pares(html);
        Check("con lo leído: cuatro lienzos, cada uno a la derecha de SU tabla (servicio X, servicio Y, colapso X, colapso Y), sin aviso de «todavía»",
            pares.Select(p => p.Rol).SequenceEqual(Roles) && pares.All(p => p.Tabla && p.Lienzo && p.DespuesDeLaTabla && p.Botones == 0)
            && html.Contains("window.__despl=", StringComparison.Ordinal) && texto.Contains("Leídos de ETABS 22.1.0", StringComparison.Ordinal), string.Join(" | ", pares));
        Check("el título de cada 3D dice su caso y su máximo; el de colapso, por Q (× Q = 4)",
            texto.Contains("Servicio · dirección X", StringComparison.Ordinal) && texto.Contains("«SX_DIN» de ETABS · máx.", StringComparison.Ordinal)
            && texto.Contains("× Q = 4", StringComparison.Ordinal));
        Check("en el tema oscuro, los colores del tema oscuro (el fondo #15191e)", oscuro.Contains("\"fondo\":\"#15191e\"", StringComparison.Ordinal)
            && html.Contains("\"fondo\":\"#ffffff\"", StringComparison.Ordinal));
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var a1 = AppDeHoja.Armar(calc, fmt, Hoja, "x");
        var sinL = AppDeHoja.Armar(LibroCalculo.Abrir(sinLeer), LibroConFormato.Abrir(sinLeer), Hoja, "x");
        Check("la firma de la página cambia al leer (se rehace entera) y las demás hojas no llevan nada de esto",
            a1.Firma != sinL.Firma && a1.Desplazamientos is not null
            && AppDeHoja.Armar(calc, fmt, "CORTANTE BASAL X", "x").Desplazamientos is null);

        // El modelo cambio despues de leer.
        var modelo = Path.Combine(salida, "Edificio.EDB");
        File.WriteAllText(modelo, "modelo");
        File.SetLastWriteTimeUtc(modelo, new DateTime(2026, 1, 5, 10, 0, 0, DateTimeKind.Utc));
        var firma = DesplazamientosDeEtabs.Firma(new FileInfo(modelo));
        var cv = LibroCalculo.Abrir(copia);
        cv.PonerDesplazamientosLeidos(Leido(cv, modelo, firma));
        Check("con el archivo del modelo igual que al leer, no hay aviso", cv.DesplazamientosLeidos(Hoja)!.Viejo() is null);
        File.WriteAllText(modelo, "modelo cambiado");
        File.SetLastWriteTimeUtc(modelo, new DateTime(2026, 1, 6, 9, 0, 0, DateTimeKind.Utc));
        var av = AppDeHoja.Armar(cv, LibroConFormato.Abrir(copia), Hoja, "x");
        var hv = WebUtility.HtmlDecode(GeneradorApp.Html(av, "x", new[] { Hoja }, false));
        Check("si el modelo cambió después de leer, la vista lo dice («cambió desde que se leyeron»)", hv.Contains("id=\"dz-viejo\"", StringComparison.Ordinal)
            && hv.Contains("cambió desde que se leyeron los desplazamientos", StringComparison.Ordinal));

        // El script, con node.
        if (Node() is not { } node)
        {
            Console.WriteLine("        (sin node en el PATH: el script de la página no se prueba aquí)");
            return;
        }

        var arnes = Path.Combine(js, "despl22.js");
        var pv = Path.Combine(salida, "vista-leido.html");

        if (Correr(node, arnes, "--vacia", Path.Combine(salida, "vista-sin-leer.html")) is { } v)
        {
            var env = v.GetProperty("enviados").ToString();
            Check("node, sin leer: ningún lienzo; los 10 botones de leer (2 arriba y 2 por tabla) mandan su macro a la ventana, y el nombre escrito manda {f:0, c:11}",
                v.GetProperty("errores").GetArrayLength() == 0 && v.GetProperty("vistas").GetArrayLength() == 0 && v.GetProperty("botonesLeer").GetInt32() == 10
                && env.Contains("\"macro\":\"CadLinkDesplazamientos.LeerDesplazamientosDeEtabs\"", StringComparison.Ordinal)
                && env.Contains("\"macro\":\"CadLinkDesplazamientos.LeerDesplazamientosDeSap2000\"", StringComparison.Ordinal)
                && env.Contains("{\"f\":0,\"c\":11,\"v\":\"SERV_X\"}", StringComparison.Ordinal), v.ToString());
        }

        if (Correr(node, arnes, "--despl", pv) is not { } r)
        {
            return;
        }

        bool Llena(JsonElement l, double minimo = 0.8) => l.GetProperty("cabe").GetBoolean() && Math.Max(l.GetProperty("fx").GetDouble(), l.GetProperty("fy").GetDouble()) >= minimo;
        var abre = r.GetProperty("alAbrir");
        Check("node: los scripts cargan sin errores y hay cuatro vistas, una por lienzo", r.GetProperty("errores").GetArrayLength() == 0
            && r.GetProperty("vistas").EnumerateArray().Select(x => x.GetString()).SequenceEqual(Roles) && r.GetProperty("lienzos").GetInt32() == 4, r.GetProperty("errores").ToString());
        Check("node: al abrir, cada una en la vista 3D de ETABS (225°, 35°), animando, y su dibujo llena el lienzo (≥ 80 % del ancho o del alto) y cabe entero",
            Roles.All(k => abre.GetProperty(k) is var e && e.GetProperty("az").GetDouble() == 225 && e.GetProperty("el").GetDouble() == 35 && e.GetProperty("jugando").GetBoolean()
                           && Llena(e.GetProperty("llena"))), abre.ToString());
        var c0 = r.GetProperty("primerCuadro");
        Check("node: el cuadro traza la estructura sin deformar, las 80 áreas rellenas y las barras en varios tonos de la escala",
            c0.GetProperty("rellenos").GetInt32() == 80 && c0.GetProperty("trazos").GetInt32() > 100 && c0.GetProperty("colores").GetInt32() >= 4, c0.ToString());
        Check("node: en un segundo las cuatro animan (la fase avanza, unos 60 cuadros cada una)",
            r.GetProperty("unSegundo").EnumerateArray().All(x => x.GetProperty("avanzo").GetBoolean() && x.GetProperty("cuadros").GetInt32() >= 50), r.GetProperty("unSegundo").ToString());
        var pausa = r.GetProperty("pausa");
        Check("node: «Pausar» detiene la de servicio X (la fase se queda y el botón dice «Animar»)", !pausa.GetProperty("jugando").GetBoolean()
            && pausa.GetProperty("faseQuieta").GetBoolean() && pausa.GetProperty("texto").GetString() == "Animar", pausa.ToString());
        var q = r.GetProperty("quieta");
        var fct = r.GetProperty("factor");
        Check("node: «Deformada máxima» la deja quieta en su máximo; con la mitad de amplificación se mueve la mitad en pantalla (vuelve a encuadrar) y sigue llenando el lienzo",
            q.GetProperty("quieta").GetBoolean() && q.GetProperty("movidoPx").GetDouble() > 10 && Math.Abs(fct.GetProperty("despues").GetDouble() - (fct.GetProperty("antes").GetDouble() / 2)) < 0.2
            && fct.GetProperty("movidoPx").GetDouble() < 0.75 * q.GetProperty("movidoPx").GetDouble() && Llena(fct.GetProperty("llena")), q + " " + fct);
        Check("node: la planta (elevación 90°) también llena y cabe", r.GetProperty("planta").GetProperty("el").GetDouble() == 90 && Llena(r.GetProperty("planta").GetProperty("llena")),
            r.GetProperty("planta").ToString());
        var ang = r.GetProperty("angosta");
        Check("node: con la ventana más angosta (380 px) se vuelven a medir y a encuadrar: caben y llenan",
            Roles.All(k => Llena(ang.GetProperty(k)) && ang.GetProperty(k).GetProperty("ancho").GetDouble() < 400), ang.ToString());
    }

    private sealed record Par(string Rol, bool Tabla, bool Lienzo, bool DespuesDeLaTabla, int Botones)
    {
        public override string ToString() => $"{Rol}: tabla {Tabla}, lienzo {Lienzo}, después {DespuesDeLaTabla}, botones {Botones}";
    }

    /// <summary>Los pares tabla–3D de la pagina, en orden: si traen la tabla, el lienzo (despues de la tabla) y cuantos botones de leer.</summary>
    private static List<Par> Pares(string html)
    {
        var res = new List<Par>();
        var i = 0;

        while ((i = html.IndexOf("<div class=\"dz-par\" id=\"dz-par-", i, StringComparison.Ordinal)) >= 0)
        {
            var rol = html.Substring(i + 31, html.IndexOf('"', i + 31) - (i + 31));
            var fin = html.IndexOf("<div class=\"dz-par\"", i + 10, StringComparison.Ordinal);
            var trozo = html[i..(fin < 0 ? Math.Min(html.Length, i + 200_000) : fin)];
            var tabla = trozo.IndexOf("<table", StringComparison.Ordinal);
            var lienzo = trozo.IndexOf("<canvas id=\"dz-lienzo-" + rol + "\"", StringComparison.Ordinal);
            var botones = System.Text.RegularExpressions.Regex.Matches(trozo, "class=\"macro dz-leer\"").Count;
            res.Add(new Par(rol, tabla > 0, lienzo > 0, lienzo > tabla && tabla > 0, botones));
            i += 10;
        }

        return res;
    }

    // ------------------------------------------------------------------------------------ los modos

    private static void LosModos(string carpetaHojas, string salida, string js)
    {
        if (Node() is not { } node)
        {
            return;
        }

        var ruta = Path.Combine(salida, "MODOS DE VIBRACION.xlsm");
        File.Copy(Path.Combine(carpetaHojas, "MODOS DE VIBRACION.xlsm"), ruta, true);
        var calc = LibroCalculo.Abrir(ruta);
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(ruta), "MODOS", "MODOS DE VIBRACION.xlsm", BotonesMacro.Leer(ruta).GetValueOrDefault("MODOS"));
        var pagina = Path.Combine(salida, "modos.html");
        File.WriteAllText(pagina, GeneradorApp.Html(app, "MODOS", new[] { "MODOS" }, false), new UTF8Encoding(false));

        if (Correr(node, Path.Combine(js, "despl22.js"), "--modos", pagina) is not { } r)
        {
            return;
        }

        bool Llena(JsonElement e) => e.GetProperty("llena") is var l && l.GetProperty("cabe").GetBoolean()
                                     && Math.Max(l.GetProperty("fx").GetDouble(), l.GetProperty("fy").GetDouble()) >= 0.8;
        var a = r.GetProperty("alAbrir");
        Check("node, modos: al abrir, el modelo llena el lienzo (≥ 80 % del ancho o del alto, antes quedaba chico en medio) y cabe; el alto es el que pide el modelo",
            r.GetProperty("errores").GetArrayLength() == 0 && Llena(a) && a.GetProperty("alto").GetDouble() >= 300 && a.GetProperty("alto").GetDouble() <= 620, a.ToString());
        Check("node, modos: con otro modo se vuelve a encuadrar (llena y cabe)", Llena(r.GetProperty("otroModo")), r.GetProperty("otroModo").ToString());
        Check("node, modos: con el lienzo más angosto (700 px) se vuelve a medir y a encuadrar", Llena(r.GetProperty("angosta"))
            && r.GetProperty("angosta").GetProperty("ancho").GetDouble() == 700, r.GetProperty("angosta").ToString());
    }

    // ------------------------------------------------------------------------------------ 4. la memoria

    private static void LaMemoria(string carpetaHojas, string carpeta)
    {
        var (p, sismo, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, carpeta, conModos: true);
        var antes = new ArmadorMemoria(carpeta).Armar(p);
        var f0 = Figuras(antes);
        Check("sin leer de ETABS, 2.3.6 y 2.3.7 llevan las figuras de la ronda 21 (la hoja como diafragma rígido sobre el modelo de los modos)",
            f0.Count == 4 && f0.All(f => f.Figura.Notas[0].StartsWith("Dibujo de CadLink, no captura de ETABS", StringComparison.Ordinal) && !f.Pie.Contains("leídos de", StringComparison.Ordinal)),
            string.Join(" | ", f0.Select(f => f.Pie)));

        var calc = LibroCalculo.Abrir(sismo);
        var d = Leido(calc);
        calc.PonerDesplazamientosLeidos(d);
        calc.Guardar(sismo);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var f1 = Figuras(doc);
        Check("con lo leído: las cuatro figuras son la foto de la vista 3D con los desplazamientos de cada nudo, y su pie dice la fuente («…; desplazamientos del caso SX_DIN leídos de ETABS»)",
            f1.Count == 4 && f1.Select(f => f.Pie).Zip(new[] { "SERVICIO X", "SERVICIO Y", "SX_DIN", "SY_DIN" }).All(z => z.First.EndsWith($"; desplazamientos del caso {z.Second} leídos de ETABS", StringComparison.Ordinal))
            && f1.All(f => f.Figura.Huella.StartsWith("desplazamientos-leidos|" + d.Huella, StringComparison.Ordinal) && f.Figura.Notas[0].StartsWith("Foto de la vista 3D de CadLink", StringComparison.Ordinal)),
            string.Join(" | ", f1.Select(f => f.Pie)));
        Check("los pies siguen con la distorsión, el entrepiso, el límite y el desplazamiento máximo de las tablas de la hoja (como antes)",
            f1.Zip(f0).All(z => z.First.Pie.StartsWith(z.Second.Pie, StringComparison.Ordinal)), f1[0].Pie);
        Check("la nota dice el programa, la versión y que en colapso va por Q, como la hoja",
            f1[0].Figura.Notas[0].Contains("ETABS 22.1.0", StringComparison.Ordinal) && f1[2].Figura.Notas[0].Contains("por Q = 4", StringComparison.Ordinal), f1[2].Figura.Notas[0]);

        // La escena: el mismo edificio de 5 pisos, la base quieta y los tonos de la escala (los mismos de la vista).
        var e = f1[0].Figura.Escenas[0];
        var barras = e.Primitivas.OfType<Linea>().Where(l => l.Capa == "barra").ToList();
        var colores = barras.Select(l => l.Color).Distinct().Count();
        Check($"la escena: las {d.NumeroDeBarras} barras deformadas en tramos de colores ({colores} tonos), las áreas y la escala en mm",
            barras.Count == d.NumeroDeBarras * 4 && colores > 8 && e.Primitivas.OfType<Poligono>().Count(x => x.Capa is "losa" or "muro") == d.NumeroDeAreas
            && e.Primitivas.OfType<Texto>().Any(t => t.Capa == "leyenda" && t.Cadena.StartsWith("(mm", StringComparison.Ordinal)));

        var html = WebUtility.HtmlDecode(GeneradorHtml.Escribir(doc, GeneradorWord.AnchoUtilPt(), encabezados: GeneradorWord.Encabezados()));
        Check("en la vista previa, las cuatro como SVG con su pie", f1.All(f => html.Contains("<figcaption>Fig. " + f.Numero + " " + f.Pie + "</figcaption>", StringComparison.Ordinal)));
        var docx = Path.Combine(carpeta, "memoria.docx");
        GeneradorWord.Escribir(doc, docx);
        Check("y en el Word (el documento se escribe)", File.Exists(docx) && new FileInfo(docx).Length > 10_000);
    }

    private static List<BloqueDibujo> Figuras(MemoriaArmada doc)
    {
        List<Bloque> De(string clave)
        {
            var i = doc.Cuerpo.FindIndex(b => b is BloqueTitulo t && t.Clave == clave);
            var j = i < 0 ? -1 : doc.Cuerpo.FindIndex(i + 1, b => b is BloqueTitulo);
            return i < 0 ? new List<Bloque>() : doc.Cuerpo.GetRange(i + 1, (j < 0 ? doc.Cuerpo.Count : j) - i - 1);
        }

        return De("desplazamientos-els").Concat(De("desplazamientos-colapso")).OfType<BloqueDibujo>().ToList();
    }

    // ------------------------------------------------------------------------------------ node

    private static string? Node()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var nombre in new[] { "node", "node.exe" })
            {
                if (File.Exists(Path.Combine(dir, nombre)))
                {
                    return Path.Combine(dir, nombre);
                }
            }
        }

        return null;
    }

    private static JsonElement? Correr(string node, string arnes, string modo, string pagina)
    {
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(modo);
        inicio.ArgumentList.Add(pagina);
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
            Check($"node: el arnés corre ({modo} {Path.GetFileName(pagina)})", false, (salida.Result + " " + errores.Result).Trim());
            return null;
        }
    }

    // ------------------------------------------------------------------------------------ para verlo

    /// <summary>«dotnet run -- despl22-demo [CARPETA]»: las paginas de la hoja (sin leer y leido, los dos temas) y los SVG de la memoria.</summary>
    public static int Demo(string carpetaHojas, string carpeta)
    {
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, true);
        }

        Directory.CreateDirectory(carpeta);
        var plantilla = Path.Combine(carpetaHojas, LibroSismo);
        var sin = Path.Combine(carpeta, "sin-leer.xlsm");
        File.Copy(plantilla, sin, true);
        File.WriteAllText(Path.Combine(carpeta, "vista-sin-leer.html"), Pagina(sin), new UTF8Encoding(false));
        var copia = Path.Combine(carpeta, "leido.xlsm");
        File.Copy(plantilla, copia, true);
        var calc = LibroCalculo.Abrir(copia);
        calc.PonerDesplazamientosLeidos(Leido(calc));
        calc.Guardar(copia);
        File.WriteAllText(Path.Combine(carpeta, "vista-leido.html"), Pagina(copia), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(carpeta, "vista-leido-oscuro.html"), Pagina(copia, true), new UTF8Encoding(false));

        var dir = Path.Combine(carpeta, "memoria");
        var (p, sismo, _) = PruebaDesplazamientosEnLaMemoria.Memoria(carpetaHojas, dir, conModos: true);
        var cs = LibroCalculo.Abrir(sismo);
        cs.PonerDesplazamientosLeidos(Leido(cs));
        cs.Guardar(sismo);
        var doc = new ArmadorMemoria(dir).Armar(p);
        var n = 0;

        foreach (var d in Figuras(doc))
        {
            File.WriteAllText(Path.Combine(carpeta, $"memoria-{++n}.svg"), SvgDeEscena.Escribir(d.Figura.Escenas[0]));
            Console.WriteLine($"  Fig. {d.Numero}: {d.Pie}");
        }

        Console.WriteLine($"Escrito en {carpeta}");
        return 0;
    }
}
