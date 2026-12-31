using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Vista3D;

namespace CadLink.Pruebas;

// ============================================================================
//  [30] EL VISOR 3D DEL MODELO CON EL MOTOR DE STRUCTURAL DESIGN (three.js)
//
//  Un modelo chico hecho a mano —cuatro columnas (una girada, una en L, una al reves), un tubo, cuatro
//  trabes colgadas de la losa (punto de insercion arriba al centro), una diagonal en I, un muro sin
//  espesor, una losa y dos piezas que no se pueden dibujar— y lo que se revisa:
//
//    1. LA ESCENA (EscenaVista3D.Json): las piezas que se dibujan, la tabla de secciones sin
//       repetidas, el triedro de cada barra (el de la planta en las columnas, la Y hacia arriba en las
//       trabes, siempre ortonormal y con U × V = eje), el punto de insercion, los respaldos de las
//       medidas que faltan y los textos escapados para ir dentro de un <script>.
//    2. LA PAGINA (PaginaVista3D.Html): three.js r169, sus OrbitControls y el script del visor dentro,
//       sin nada que cierre un <script> antes de tiempo, la licencia de three.js y el estado inicial.
//    3. CON NODE (js/vista3d.js): el script de la pagina arma la escena con three.js de verdad (sin
//       WebGL), los botones de las vistas, los filtros, el corte de los dos lados, pulsar una pieza y
//       el tema oscuro.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaVista3D
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    /// <summary>El contorno de una L de 40 x 40 con alas de 15, como lo da SeccionEnPlanta (pares X, Y).</summary>
    private static readonly double[] ContornoL = { -0.2, -0.2, 0.2, -0.2, 0.2, -0.05, -0.05, -0.05, -0.05, 0.2, -0.2, 0.2 };

    /// <summary>Una I de 20 x 40 (patín de 1.5 cm, alma de 1 cm).</summary>
    private static readonly double[] ContornoI =
    {
        -0.1, -0.2, 0.1, -0.2, 0.1, -0.185, 0.005, -0.185, 0.005, 0.185, 0.1, 0.185,
        0.1, 0.2, -0.1, 0.2, -0.1, 0.185, -0.005, 0.185, -0.005, -0.185, -0.1, -0.185,
    };

    private static double[] Rect(double b, double h) => new[] { -b / 2, -h / 2, b / 2, -h / 2, b / 2, h / 2, -b / 2, h / 2 };

    /// <summary>El modelo de la prueba: claros de 6 m en X y 5 m en Y, un piso de 3 m.</summary>
    public static List<Pieza3D> Modelo()
    {
        Pieza3D Columna(string id, double x, double y, double b, double h, double angulo = 0, double[]? contorno = null) => new()
        {
            Tipo = TipoPieza3D.Columna, Id = id, Nivel = "PISO 1", Seccion = $"C{b * 100:0}x{h * 100:0}", Dimensiones = $"{h * 100:0} x {b * 100:0} cm",
            X1 = x, Y1 = y, Z1 = 0, X2 = x, Y2 = y, Z2 = 3, Ancho = b, Peralte = h, AnguloGrados = angulo, Contorno = contorno ?? Rect(b, h),
        };

        Pieza3D Trabe(string id, double x1, double y1, double x2, double y2) => new()
        {
            Tipo = TipoPieza3D.Trabe, Id = id, Nivel = "PISO 1", Seccion = "T30x60", Dimensiones = "60 x 30 cm",
            X1 = x1, Y1 = y1, Z1 = 3, X2 = x2, Y2 = y2, Z2 = 3, Ancho = 0.3, Peralte = 0.6, Contorno = Rect(0.3, 0.6),
            MovidoZI = -0.3, MovidoZJ = -0.3,
        };

        var piezas = new List<Pieza3D>
        {
            Columna("C1", 0, 0, 0.4, 0.6),
            Columna("C2", 6, 0, 0.4, 0.6, angulo: 90),
            Columna("C3", 0, 5, 0.4, 0.4, contorno: ContornoL),

            // Al reves (de arriba hacia abajo): el triedro tiene que salir igual que el de C1.
            new()
            {
                Tipo = TipoPieza3D.Columna, Id = "C4", Nivel = "PISO 1", Seccion = "C40x60", X1 = 6, Y1 = 5, Z1 = 3, X2 = 6, Y2 = 5, Z2 = 0,
                Ancho = 0.4, Peralte = 0.6, Contorno = Rect(0.4, 0.6),
            },
            new()
            {
                Tipo = TipoPieza3D.Columna, Id = "TU1", Nivel = "PISO 1", Seccion = "OC300", Forma = "TUBO", X1 = 3, Y1 = 2.5, Z1 = 0, X2 = 3, Y2 = 2.5, Z2 = 3,
                Ancho = 0.3, Peralte = 0.3, Redonda = true, RadioInterior = 0.13,
            },
            Trabe("B1", 0, 0, 6, 0),
            Trabe("B2", 0, 5, 6, 5),
            Trabe("B3", 0, 0, 0, 5),
            Trabe("B4", 6, 0, 6, 5),
            new()
            {
                Tipo = TipoPieza3D.Diagonal, Id = "D1", Nivel = "PISO 1", Seccion = "IR 406x39", Forma = "I", X1 = 0, Y1 = 0, Z1 = 0, X2 = 6, Y2 = 0, Z2 = 3,
                Ancho = 0.2, Peralte = 0.4, Contorno = ContornoI,
            },

            // Sin medidas: 12 x 12 cm, como la vista extruida.
            new() { Tipo = TipoPieza3D.Diagonal, Id = "D2", X1 = 0, Y1 = 5, Z1 = 0, X2 = 6, Y2 = 5, Z2 = 3 },

            // El nombre con «</script>»: tiene que llegar escapado.
            new() { Tipo = TipoPieza3D.Trabe, Id = "B</script>9", X1 = 0, Y1 = 2.5, Z1 = 3, X2 = 6, Y2 = 2.5, Z2 = 3, Ancho = 0.25, Peralte = 0.5, Contorno = Rect(0.25, 0.5) },

            // Las que no se pueden dibujar: una barra de largo cero y un area de dos vertices.
            new() { Tipo = TipoPieza3D.Trabe, Id = "CERO", X1 = 1, Y1 = 1, Z1 = 3, X2 = 1, Y2 = 1, Z2 = 3, Ancho = 0.3, Peralte = 0.6 },
        };

        var muro = new Pieza3D { Tipo = TipoPieza3D.Muro, Id = "M1", Nivel = "PISO 1", Seccion = "MURO" };
        muro.Vertices3D.AddRange(new[] { (0.0, 5.0, 0.0), (6.0, 5.0, 0.0), (6.0, 5.0, 3.0), (0.0, 5.0, 3.0) });
        piezas.Add(muro);

        var losa = new Pieza3D { Tipo = TipoPieza3D.Losa, Id = "L1", Nivel = "PISO 1", Seccion = "LOSA12", Ancho = 0.12 };
        losa.Vertices3D.AddRange(new[] { (0.0, 0.0, 3.0), (6.0, 0.0, 3.0), (6.0, 5.0, 3.0), (0.0, 5.0, 3.0) });
        piezas.Add(losa);

        var mala = new Pieza3D { Tipo = TipoPieza3D.Losa, Id = "MALA" };
        mala.Vertices3D.AddRange(new[] { (0.0, 0.0, 3.0), (6.0, 0.0, 3.0) });
        piezas.Add(mala);
        return piezas;
    }

    public static void Todo(string salida, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        var piezas = Modelo();
        var json = EscenaVista3D.Json(piezas);
        var raiz = JsonDocument.Parse(json).RootElement;
        var els = raiz.GetProperty("elementos").EnumerateArray().ToList();
        var porId = els.ToDictionary(e => e.GetProperty("id").GetString()!, e => e);
        double[] Arr(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        bool Cerca(double[] a, params double[] b) => a.Length == b.Length && a.Zip(b).All(t => Math.Abs(t.First - t.Second) < 1e-4);

        // ---------------------------------------------------------------- 1. la escena
        Check("[30] la escena: las 14 piezas buenas (C1–C4, TU1, B1–B4, B9, D1, D2, M1, L1) y fuera la barra de largo cero y el área de dos vértices",
            els.Count == 14 && !porId.ContainsKey("CERO") && !porId.ContainsKey("MALA"), string.Join(", ", porId.Keys));

        var secciones = raiz.GetProperty("secciones").EnumerateArray().ToList();
        Check("la escena: cada sección va una sola vez (C1, C2 y C4 comparten la de 40 x 60; las cuatro trabes, la de 30 x 60)",
            porId["C1"].GetProperty("k").GetInt32() == porId["C2"].GetProperty("k").GetInt32()
            && porId["C1"].GetProperty("k").GetInt32() == porId["C4"].GetProperty("k").GetInt32()
            && new[] { "B1", "B2", "B3", "B4" }.Select(i => porId[i].GetProperty("k").GetInt32()).Distinct().Count() == 1
            && secciones.Count == 7, $"{secciones.Count} secciones");

        Check("la columna: X del contorno sobre la X global y su Y sobre la Y (la sección como en la planta y en AutoCAD)",
            Cerca(Arr(porId["C1"], "u"), 1, 0, 0) && Cerca(Arr(porId["C1"], "v"), 0, 1, 0), json[..Math.Min(300, json.Length)]);
        Check("la columna girada 90°: la X del contorno va sobre la Y global (SeccionEnPlanta.Colocar: x → (cos, sen))",
            Cerca(Arr(porId["C2"], "u"), 0, 1, 0) && Cerca(Arr(porId["C2"], "v"), -1, 0, 0));
        Check("la columna que el modelo trae de arriba hacia abajo se recorre de abajo hacia arriba, con el mismo triedro (una L no sale volteada)",
            Cerca(Arr(porId["C4"], "p"), 6, 5, 0, 6, 5, 3) && Cerca(Arr(porId["C4"], "u"), 1, 0, 0));
        Check("la trabe en X: el ancho en Y y el peralte hacia arriba; en Y: el ancho en −X y el peralte hacia arriba",
            Cerca(Arr(porId["B1"], "u"), 0, 1, 0) && Cerca(Arr(porId["B1"], "v"), 0, 0, 1)
            && Cerca(Arr(porId["B3"], "u"), -1, 0, 0) && Cerca(Arr(porId["B3"], "v"), 0, 0, 1));
        Check("la trabe cuelga de la losa: su eje va a la Z más el movimiento del punto de inserción (3 − 0.30 = 2.70)",
            Cerca(Arr(porId["B1"], "p"), 0, 0, 2.7, 6, 0, 2.7));

        var malos = new List<string>();

        foreach (var e in els.Where(e => e.TryGetProperty("u", out _)))
        {
            var p = Arr(e, "p");
            var (u, v) = (Arr(e, "u"), Arr(e, "v"));
            var w = new[] { p[3] - p[0], p[4] - p[1], p[5] - p[2] };
            var lw = Math.Sqrt(w.Sum(x => x * x));
            w = w.Select(x => x / lw).ToArray();
            var cruz = new[] { (u[1] * v[2]) - (u[2] * v[1]), (u[2] * v[0]) - (u[0] * v[2]), (u[0] * v[1]) - (u[1] * v[0]) };
            var punto = (u[0] * v[0]) + (u[1] * v[1]) + (u[2] * v[2]);

            if (!Cerca(cruz.Select(x => Math.Round(x, 3)).ToArray(), w.Select(x => Math.Round(x, 3)).ToArray()) || Math.Abs(punto) > 1e-3)
            {
                malos.Add(e.GetProperty("id").GetString()!);
            }
        }

        Check("cada barra: U y V perpendiculares y U × V = su eje (la sección no sale espejada)", malos.Count == 0, string.Join(", ", malos));

        var d2 = secciones[porId["D2"].GetProperty("k").GetInt32()];
        var tubo = secciones[porId["TU1"].GetProperty("k").GetInt32()];
        var ele = secciones[porId["C3"].GetProperty("k").GetInt32()];
        Check("la barra sin medidas sale de 12 x 12 cm; el tubo con sus dos radios (15 y 13 cm); la L con su contorno de seis vértices",
            Cerca(Arr(d2, "c"), -0.06, -0.06, 0.06, -0.06, 0.06, 0.06, -0.06, 0.06)
            && tubo.GetProperty("r").GetDouble() == 0.15 && tubo.GetProperty("ri").GetDouble() == 0.13
            && Arr(ele, "c").Length == 12);
        Check("el muro sin espesor sale de 15 cm y la losa con los 12 del modelo; los dos con su normal unitaria",
            porId["M1"].GetProperty("e").GetDouble() == 0.15 && porId["L1"].GetProperty("e").GetDouble() == 0.12
            && Math.Abs(Math.Abs(Arr(porId["M1"], "nr")[1]) - 1) < 1e-4 && Math.Abs(Math.Abs(Arr(porId["L1"], "nr")[2]) - 1) < 1e-4);
        Check("los textos van escapados: un nombre con «</script>» no cierra el script de la página",
            !json.Contains("</", StringComparison.Ordinal) && porId.ContainsKey("B</script>9"));
        Check("los respaldos son los de las vistas viejas: 15 cm el muro, 10 cm la losa, 12 cm la barra",
            EscenaVista3D.EspesorDePanel(new Pieza3D { Tipo = TipoPieza3D.Losa }) == 0.10
            && EscenaVista3D.EspesorDePanel(new Pieza3D { Tipo = TipoPieza3D.Muro }) == 0.15
            && EscenaVista3D.MedidaPorOmision == 0.12);

        var estado = new EstadoVista3D { Oscuro = true, VerLosas = false, CorteEje = "2", CorteEnX = true, CorteOrdenada = 6, CorteHaciaMas = false };
        var ej = JsonDocument.Parse(EscenaVista3D.EstadoJson(estado)).RootElement;
        Check("el estado: tema, filtros y corte (sin corte, «corte»: null)",
            ej.GetProperty("tema").GetString() == "oscuro" && !ej.GetProperty("filtros").GetProperty("losa").GetBoolean()
            && ej.GetProperty("corte").GetProperty("eje").GetString() == "2" && ej.GetProperty("corte").GetProperty("o").GetDouble() == 6
            && !ej.GetProperty("corte").GetProperty("haciaMas").GetBoolean()
            && JsonDocument.Parse(EscenaVista3D.EstadoJson(new EstadoVista3D())).RootElement.GetProperty("corte").ValueKind == JsonValueKind.Null);

        // ---------------------------------------------------------------- 2. la pagina
        var claro = PaginaVista3D.Html(json, new EstadoVista3D());
        var oscuro = PaginaVista3D.Html(json, new EstadoVista3D { Oscuro = true });
        var three = PaginaVista3D.Recurso("three.module.min.js");
        var orbit = PaginaVista3D.Recurso("OrbitControls.js");
        var aperturas = System.Text.RegularExpressions.Regex.Matches(claro, "<script\\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count;
        var cierres = System.Text.RegularExpressions.Regex.Matches(claro, "</script", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count;
        Check("la página lleva dentro three.js r169 y sus OrbitControls, sin «</script» ni «<!--» que corten su script",
            three.Contains("const t=\"169\"", StringComparison.Ordinal) && orbit.Contains("from 'three'", StringComparison.Ordinal)
            && PaginaVista3D.Crudo(three) == three && PaginaVista3D.Crudo(orbit) == orbit
            && claro.Contains(three, StringComparison.Ordinal) && claro.Contains(orbit, StringComparison.Ordinal)
            && aperturas == 5 && cierres == 5, $"{aperturas} <script, {cierres} </script");
        Check("la página dice la licencia MIT de three.js y a STRUCTURAL DESIGN",
            claro.Contains("Copyright © 2010-2024 three.js authors", StringComparison.Ordinal)
            && claro.Contains("STRUCTURAL DESIGN", StringComparison.Ordinal));
        Check("la página abre con el tema pedido (la clase del body y el estado), y sin pedir nada a la red",
            claro.Contains("<body class=\"claro\">", StringComparison.Ordinal) && oscuro.Contains("<body class=\"oscuro\">", StringComparison.Ordinal)
            && oscuro.Contains("\"tema\":\"oscuro\"", StringComparison.Ordinal)
            && !System.Text.RegularExpressions.Regex.IsMatch(claro, "(src|href)=\"https?:"));
        Check("PaginaVista3D.Crudo escapa «</script» y «<!--» (por si una versión nueva de three.js los trae en una cadena)",
            PaginaVista3D.Crudo("a='</script>'; b='<!--';") == "a='<\\/script>'; b='<\\!--';");

        var pagina = Path.Combine(salida, "vista3d-claro.html");
        File.WriteAllText(pagina, claro, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(salida, "vista3d-oscuro.html"), oscuro, new UTF8Encoding(false));

        // ---------------------------------------------------------------- 3. con node
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("  (sin node: no se probó el script de la página)");
            return;
        }

        var psi = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var a in new[] { arnes, pagina, Path.Combine(salida, "modulos") })
        {
            psi.ArgumentList.Add(a);
        }

        using var proc = Process.Start(psi)!;
        var errores = proc.StandardError.ReadToEndAsync();
        var texto = proc.StandardOutput.ReadToEnd();
        proc.WaitForExit(120000);
        JsonElement r;

        try
        {
            r = JsonDocument.Parse(texto).RootElement;
        }
        catch (JsonException)
        {
            Check("node: el script del visor corre", false, (texto + errores.Result).Trim());
            return;
        }

        var errs = r.GetProperty("errores");
        Check("node: el script del visor carga three.js r169 con sus propias URL (OrbitControls importa de la de three.js) y arma la escena sin errores",
            errs.GetArrayLength() == 0 && r.GetProperty("versionThree").GetString() == "169" && r.GetProperty("orbitImportaDeThree").GetBoolean(),
            errs.ToString() + errores.Result);

        if (errs.GetArrayLength() > 0)
        {
            return;
        }

        var ini = r.GetProperty("inicio");
        var enviados = r.GetProperty("enviados").EnumerateArray().Select(x => x.GetProperty("tipo").GetString()).ToList();
        Check("node: todas las piezas de la escena son mallas (14) y la página avisa a CadLink que está lista",
            ini.GetProperty("piezas").GetInt32() == 14 && ini.GetProperty("visibles").GetArrayLength() == 14 && enviados.SequenceEqual(new[] { "lista" }),
            ini.GetProperty("porTipo").ToString() + " · " + string.Join(",", enviados));

        double[] Caja(JsonElement res, string id) => res.GetProperty("cajasPorPieza").GetProperty(id).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        bool CercaDe(double[] a, double tol, params double[] b) => a.Zip(b).All(t => Math.Abs(t.First - t.Second) < tol);
        Check("node: la columna de 40 x 60 mide 0.40 en X y 0.60 en Y; girada 90°, 0.60 en X y 0.40 en Y",
            CercaDe(Caja(ini, "C1"), 1e-3, -0.2, -0.3, 0, 0.2, 0.3, 3) && CercaDe(Caja(ini, "C2"), 1e-3, 5.7, -0.2, 0, 6.3, 0.2, 3),
            string.Join(" ", Caja(ini, "C2")));
        Check("node: la trabe cuelga de la losa: su cara de arriba a 3.00 m y la de abajo a 2.40 (top center, como ETABS)",
            CercaDe(Caja(ini, "B1"), 1e-3, 0, -0.15, 2.4, 6, 0.15, 3.0), string.Join(" ", Caja(ini, "B1")));
        Check("node: el tubo es redondo (30 cm de diámetro) y la losa de 12 cm va medio espesor a cada lado de su plano",
            CercaDe(Caja(ini, "TU1"), 2e-3, 2.85, 2.35, 0, 3.15, 2.65, 3) && CercaDe(Caja(ini, "L1"), 1e-3, 0, 0, 2.94, 6, 5, 3.06));
        Check("node: la L ocupa su cuadro de 40 x 40 y no un rectángulo de otra medida",
            CercaDe(Caja(ini, "C3"), 1e-3, -0.2, 4.8, 0, 0.2, 5.2, 3));

        double[] Dir(string k) => r.GetProperty(k).GetProperty("direccion").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var etabs = new[] { Math.Cos(35 * Math.PI / 180) * Math.Cos(225 * Math.PI / 180), Math.Cos(35 * Math.PI / 180) * Math.Sin(225 * Math.PI / 180), Math.Sin(35 * Math.PI / 180) };
        Check("node: abre como «Set 3D View» de ETABS (planta 225°, elevación 35°), con el suelo grillado, en el tema claro de STRUCTURAL DESIGN y dibujando",
            CercaDe(Dir("inicio"), 1e-3, etabs) && ini.GetProperty("suelo").GetBoolean() && ini.GetProperty("fondo").GetInt32() == 0xffffff
            && ini.GetProperty("colores").GetProperty("columna").GetInt32() == 0x9aa4b2 && r.GetProperty("dibujosAlAbrir").GetInt32() > 0,
            string.Join(" ", Dir("inicio")));
        Check("node: Planta (XY) mira desde arriba, Frente (XZ) desde −Y, Lado (YZ) desde +X e Isométrica vuelve a la de ETABS",
            CercaDe(Dir("planta"), 1e-2, 0, 0, 1) && CercaDe(Dir("frente"), 1e-3, 0, -1, 0) && CercaDe(Dir("lado"), 1e-3, 1, 0, 0) && CercaDe(Dir("iso"), 1e-3, etabs),
            string.Join(" ", Dir("planta")) + " | " + string.Join(" ", Dir("frente")) + " | " + string.Join(" ", Dir("lado")));
        var objetivo = r.GetProperty("iso").GetProperty("objetivo").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        Check("node: encuadrar centra el modelo (el objetivo es el centro de la caja) y lo hace caber",
            CercaDe(objetivo, 0.1, 3.05, 2.5, 1.53) && r.GetProperty("iso").GetProperty("altoVisible").GetDouble() > 7.8, string.Join(" ", objetivo));
        Check("node: el cubo de vistas lleva sus caras en español (PLANTA, FRENTE, DERECHA…) y la brújula",
            r.GetProperty("textosDelCubo").EnumerateArray().Select(x => x.GetString()).ToHashSet().IsSupersetOf(new[] { "PLANTA", "FRENTE", "DERECHA", "IZQUIERDA", "ATRÁS", "ABAJO" }));

        Check("node: con solo las columnas, pulsar en la planta sobre C4 la elige y dice sus datos; pulsar en el vacío no elige nada",
            r.GetProperty("soloColumnas").GetProperty("visibles").GetArrayLength() == 5 && r.GetProperty("pulsada").GetString() == "C4"
            && r.GetProperty("info").GetString()!.Contains("Columna  C4", StringComparison.Ordinal) && r.GetProperty("info").GetString()!.Contains("Largo: 3.00 m", StringComparison.Ordinal)
            && r.GetProperty("infoVisible").GetBoolean() && r.GetProperty("pulsadaEnElVacio").ValueKind == JsonValueKind.Null,
            r.GetProperty("pulsada").ToString() + " · " + r.GetProperty("info"));

        List<string> Ids(string k) => r.GetProperty(k).GetProperty("visibles").EnumerateArray().Select(x => x.GetString()!).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Check("node: el filtro de losas quita la losa y nada más", Ids("sinLosas").Count == 13 && !Ids("sinLosas").Contains("L1"));

        var mas = new[] { "B1", "B2", "B4", "B</script>9", "C2", "C4", "D1", "D2", "L1", "M1" }.OrderBy(x => x, StringComparer.Ordinal).ToList();
        Check("node: el corte por el eje 2 (X = 6) hacia las X mayores deja lo que toca la rebanada (las reglas de VistaModelo.EnElCorte)",
            Ids("corteMas").SequenceEqual(mas), string.Join(", ", Ids("corteMas")));
        Check("node: y se mira desde el lado vacío (desde −X), con el marco del corte y lo dice la leyenda",
            CercaDe(Dir("corteMas"), 1e-3, -1, 0, 0) && r.GetProperty("corteMas").GetProperty("marcoCorte").GetBoolean()
            && r.GetProperty("corteMas").GetProperty("leyenda").GetString()!.Contains("corte por el eje 2 (X = 6.000 m, rebanada de 60 cm)", StringComparison.Ordinal),
            string.Join(" ", Dir("corteMas")) + " · " + r.GetProperty("corteMas").GetProperty("leyenda"));
        Check("node: hacia las X menores entra todo (lo cortado y lo de detrás) y se mira desde +X",
            Ids("corteMenos").Count == 14 && CercaDe(Dir("corteMenos"), 1e-3, 1, 0, 0), string.Join(" ", Dir("corteMenos")));
        Check("node: el corte por un eje en Y (Y = 2.5) deja las barras que lo cruzan y lo de las Y mayores, y se mira de frente (desde −Y)",
            Ids("corteY").SequenceEqual(new[] { "B2", "B3", "B4", "B</script>9", "C3", "C4", "D2", "L1", "M1", "TU1" }.OrderBy(x => x, StringComparer.Ordinal))
            && CercaDe(Dir("corteY"), 1e-3, 0, -1, 0), string.Join(", ", Ids("corteY")));
        Check("node: un corte que no toca nada lo dice en la leyenda",
            Ids("corteVacio").Count == 0 && r.GetProperty("corteVacio").GetProperty("leyenda").GetString()!.Contains("no toca ningún elemento", StringComparison.Ordinal));

        var osc = r.GetProperty("oscuro");
        Check("node: el tema oscuro de STRUCTURAL DESIGN (fondo #15191e, columnas #647082), sin corte vuelve el modelo entero",
            osc.GetProperty("fondo").GetInt32() == 0x15191e && osc.GetProperty("colores").GetProperty("columna").GetInt32() == 0x647082
            && osc.GetProperty("visibles").GetArrayLength() == 14 && !osc.GetProperty("marcoCorte").GetBoolean() && r.GetProperty("claseDelBody").GetString() == "oscuro");
        Check("node: la regla del corte: la rebanada, lo de detrás de un lado y del otro, y sin corte todo",
            r.GetProperty("regla").EnumerateArray().Select(x => x.GetBoolean()).SequenceEqual(new[] { true, true, true, false, true, true }),
            r.GetProperty("regla").ToString());
    }

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(d => new[] { Path.Combine(d, "node"), Path.Combine(d, "node.exe") }).FirstOrDefault(File.Exists);
    }
}
