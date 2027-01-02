using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  LOS ENCABEZADOS DE VARIOS RENGLONES DE LAS TABLAS EN LA VISTA COMO APP (SECCION [19])
//
//  El usuario (ronda 8): «en la pestaña de muros de concreto pon de nombre los encabezados bien, y las
//  varillas que se puedan cambiar arriba del encabezado y no en la posición en la que las tienes». La hoja
//  MC-PB de Rev. Muros trae un encabezado de cuatro renglones (grupos combinados, nombres, símbolos con su
//  unidad y notas) con las listas de la varilla del refuerzo distribuido (V8, AC8) en el de las notas. Se
//  revisa que la vista como app lo lea como en la hoja (AppDeHoja: TablaApp.Niveles), que cada lista quede
//  arriba de su columna y mande la misma celda, que cada muro tenga cada valor en su columna, que las hojas
//  parecidas (CS, FC, CV de cada nivel, MATERIALES; CONDICIONES DE IRREGULARIDAD del sísmico) tambien lo
//  traigan y las demas no, y, con node (js/pagina.js --encabezados), la lista del espejo (EJE Y).
//
//  «dotnet run -- encabezados»: solo esta seccion.
//  «dotnet run -- vista [archivo]»: como queda cada hoja de cada libro en la vista como app (los
//  apartados, sus renglones, sus tablas con su encabezado y sus notas), en texto, para comparar antes y
//  despues de un cambio a AppDeHoja con diff.
// ============================================================================

internal static class PruebaEncabezados
{
    private const string Libro = "Rev. Muros.Mampo.xlsm";

    // Las hojas que traen un encabezado de varios renglones (las demas siguen con el de uno o dos renglones).
    private static readonly string[] ConNiveles =
    {
        "1. ANALISIS SISMICO DINAMICO.xlsm · CONDICIONES DE IRREGULARIDAD",
        "Rev. Muros.Mampo.xlsm · MATERIALES",
        "Rev. Muros.Mampo.xlsm · CV-PB", "Rev. Muros.Mampo.xlsm · CV-1N", "Rev. Muros.Mampo.xlsm · CV-2N",
        "Rev. Muros.Mampo.xlsm · CS-PB", "Rev. Muros.Mampo.xlsm · CS-1N", "Rev. Muros.Mampo.xlsm · CS-2N",
        "Rev. Muros.Mampo.xlsm · FC-PB", "Rev. Muros.Mampo.xlsm · FC-1N", "Rev. Muros.Mampo.xlsm · FC-2N",
        "Rev. Muros.Mampo.xlsm · MC-PB",
    };

    public static void Todo(string carpetaHojas, string arnes, Action<string, bool, string> check)
    {
        var ruta = Path.Combine(carpetaHojas, Libro);
        var calc = LibroCalculo.Abrir(ruta);
        var fmt = LibroConFormato.Abrir(ruta);
        var botones = BotonesMacro.Leer(ruta);
        AppDeHoja App(string hoja) => AppDeHoja.Armar(calc, fmt, hoja, Libro, botones.GetValueOrDefault(hoja));
        string Col(int c) => LibroConFormato.NombreColumna(c);
        static int Num(string c) => c.Aggregate(0, (n, ch) => (n * 26) + (ch - 'A' + 1));

        // ---- MC-PB: el encabezado como en la hoja.
        var mc = App("MC-PB");
        var tablas = mc.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
        var x = tablas.FirstOrDefault();
        var n = x?.Niveles;
        check("MC-PB: dos tablas (EJE X y EJE Y) con el encabezado de varios renglones de la hoja (renglones 4 a 8: grupos, nombres, símbolos; las notas en la ayuda)",
            tablas.Count == 2 && n is { Altura: 3, Fila1: 4, Fila2: 8 } && tablas[1].Niveles is not null && tablas[1].EncabezadoRepetido && !x!.EncabezadoRepetido,
            string.Join(" / ", tablas.Select(t => $"{t.Niveles?.Altura} niveles R{t.Niveles?.Fila1}-{t.Niveles?.Fila2} repetido {t.EncabezadoRepetido}")));

        if (x is null || n is null)
        {
            return;
        }

        // Cuantas columnas de la tabla abarca cada grupo (las ocultas de la hoja no cuentan).
        int Abarca(CeldaDeEncabezado c) => x.Columnas.Count(k => k >= c.Columna1 && k <= c.Columna2);
        var grupos = n.Celdas.Where(c => c.Nivel == 0).ToDictionary(c => c.Texto, c => (Abarca(c), c.Alto));
        var esperados = new Dictionary<string, (int, int)>
        {
            ["MURO"] = (1, 2), ["GEOMETRÍA"] = (2, 1), ["CARGA AXIAL"] = (4, 1), ["CORTANTE Y REFUERZO DISTRIBUIDO"] = (14, 1),
            ["FLEXIÓN"] = (4, 1), ["CABEZAL DE EXTREMO"] = (6, 1), ["DECISIÓN"] = (1, 2),
        };
        check("MC-PB: los grupos de arriba y cuántas columnas abarca cada uno (MURO 1 y baja dos niveles, GEOMETRÍA 2, CARGA AXIAL 4, CORTANTE Y REFUERZO DISTRIBUIDO 14, FLEXIÓN 4, CABEZAL DE EXTREMO 6, DECISIÓN 1)",
            grupos.Count == esperados.Count && esperados.All(e => grupos.TryGetValue(e.Key, out var g) && g == e.Value),
            string.Join(" | ", grupos.Select(g => $"{g.Key} {g.Value.Item1}×{g.Value.Item2}")));

        string Enc(string col) => x.Columnas.ToList().IndexOf(Num(col)) is var i and >= 0 && i < x.Encabezados.Count ? x.Encabezados[i].Replace("\n", " / ") : "(no está)";
        check("MC-PB: el encabezado de cada columna es su grupo, su nombre y su símbolo con la unidad (L (cm), Pu (kg), BARRA HORIZ. / # ▼, Mu (kg·cm))",
            Enc("A") == "MURO / ID" && Enc("B") == "GEOMETRÍA / LONG. / L (cm)" && Enc("L") == "CARGA AXIAL / ÚLTIMA / Pu (kg)"
            && Enc("V") == "CORTANTE Y REFUERZO DISTRIBUIDO / BARRA HORIZ. / # ▼" && Enc("AC") == "CORTANTE Y REFUERZO DISTRIBUIDO / BARRA VERT. / # ▼"
            && Enc("AM") == "FLEXIÓN / ÚLTIMO / Mu (kg·cm)" && Enc("AX") == "CABEZAL DE EXTREMO / VARILLA / # ▼" && Enc("BF") == "DECISIÓN"
            && x.Encabezados.Count == x.Columnas.Count,
            string.Join(" | ", new[] { "A", "B", "L", "V", "AC", "AM", "AX", "BF" }.Select(c => c + ": " + Enc(c))));

        // Las listas de la varilla: en su columna, la celda de la hoja de siempre (V8 y AC8), una sola vez en la app.
        var v8 = n.Controles.GetValueOrDefault(Num("V"))?.SingleOrDefault();
        var ac8 = n.Controles.GetValueOrDefault(Num("AC"))?.SingleOrDefault();
        check("MC-PB: las listas de la varilla del refuerzo distribuido son las celdas V8 y AC8, cada una en su columna (BARRA HORIZ. y BARRA VERT.), con la lista de varillas",
            n.Controles.Count == 2 && v8 is { Fila: 8, EsDato: true, Opciones.Count: > 1 } && ac8 is { Fila: 8, EsDato: true } && v8.Opciones!.Contains("#3")
            && x.Columnas.Contains(Num("V")) && x.Columnas.Contains(Num("AC")),
            string.Join(" | ", n.Controles.Select(kv => Col(kv.Key) + " " + string.Join("+", kv.Value.Select(c => Col(c.Columna) + c.Fila + "[" + c.Crudo + "]")))));
        check("MC-PB: cada lista entra una sola vez en las celdas de la app (la de EJE Y es espejo): 12 datos como antes, y ya no hay notas sueltas con los encabezados ni un renglón 8",
            mc.Celdas.Count(c => c.Fila == 8 && c.Columna == Num("V")) == 1 && tablas[1].Controles.Count() == 0 && mc.Datos == 12
            && !mc.Bloques.SelectMany(b => b.Partes).OfType<string>().Any(s => s.StartsWith("MURO · GEOMETRÍA", StringComparison.Ordinal) || s.StartsWith("ID · L (cm)", StringComparison.Ordinal))
            && !mc.Bloques.SelectMany(b => b.Partes).OfType<RenglonApp>().Any(r => r.Fila == 8),
            $"datos {mc.Datos} · V8 {mc.Celdas.Count(c => c.Fila == 8 && c.Columna == Num("V"))}");
        check("MC-PB: las notas del renglón 8 son la ayuda de su columna (W: «n·ab/(pt req·t) ≤ 6.5.7.2.1…», P: «ec. 6.5.5.2.1 · FR=0.65 (3.8)»)",
            n.Ayudas.GetValueOrDefault(Num("W"))?.StartsWith("n·ab/(pt req·t) ≤ 6.5.7.2.1", StringComparison.Ordinal) == true
            && n.Ayudas.GetValueOrDefault(Num("P")) == "ec. 6.5.5.2.1 · FR=0.65 (3.8)" && !n.Ayudas.ContainsKey(Num("V")),
            string.Join(" | ", n.Ayudas.Take(6).Select(kv => Col(kv.Key) + " " + kv.Value)));

        // El renglon de cada muro: cada valor en la columna de su encabezado.
        var m5x = x.Filas.FirstOrDefault(f => f.Count > 0 && f[0] is CampoApp { Texto: "M5X" });
        bool EnSuColumna(IReadOnlyList<object?> fila, TablaApp t) =>
            fila.Count == t.Columnas.Count && fila.Select((v, i) => v is not CampoApp c || c.Columna == t.Columnas[i]).All(b => b);
        CampoApp? En(IReadOnlyList<object?> f, string col) => f[x.Columnas.ToList().IndexOf(Num(col))] as CampoApp;
        check("MC-PB: el renglón de cada muro trae cada valor en la columna de su encabezado (M5X: L = 190.5 en «L (cm)», la varilla del cabezal en «VARILLA / # ▼» como lista)",
            m5x is not null && tablas.All(t => t.Filas.All(f => EnSuColumna(f, t)))
            && En(m5x, "B")?.Texto == "190.5" && En(m5x, "AX") is { EsDato: true, Opciones: not null } && En(m5x, "BF")?.Texto == "PASA",
            m5x is null ? "sin M5X" : $"B {En(m5x, "B")?.Texto} · AX {En(m5x, "AX")?.Crudo} · BF {En(m5x, "BF")?.Texto}");

        // «¿De donde sale?»: la lista se llama como su columna, y las revisiones dicen de cual se trata.
        var nombre = mc.Explicacion.Nombres.GetValueOrDefault("v8_22");
        var revision = mc.Explicacion.Nombres.GetValueOrDefault("v14_37");
        check("MC-PB: «¿De dónde sale?» llama a la lista V8 por su columna («BARRA HORIZ.», símbolo #) y a la revisión de cortante «CORTANTE Y REFUERZO DISTRIBUIDO REV. · M5X»",
            nombre is not null && nombre.Nombre.Contains("BARRA HORIZ.", StringComparison.Ordinal) && revision is not null
            && revision.Nombre.StartsWith("CORTANTE Y REFUERZO DISTRIBUIDO REV.", StringComparison.Ordinal) && revision.Nombre.EndsWith("M5X", StringComparison.Ordinal),
            $"{nombre?.Corto} / {nombre?.Nombre} · {revision?.Nombre}");

        // ---- La pagina: las listas arriba de su columna, los grupos combinados, el espejo, la ayuda.
        static string H(string t) => System.Net.WebUtility.HtmlEncode(t);
        var html = GeneradorApp.Html(mc, "Rev. Muros.Mampo", new[] { "MC-PB" }, oscuro: false);
        var oscuro = GeneradorApp.Html(mc, "Rev. Muros.Mampo", new[] { "MC-PB" }, oscuro: true);
        var controles = Regex.Match(html, "<tr class=\"controles\">(.*?)</tr>").Groups[1].Value;
        var ths = Regex.Matches(controles, "<th[ >].*?</th>").Select(m => m.Value).ToList();
        var lugarV = ths.FindIndex(t => t.Contains("id=\"v8_22\"", StringComparison.Ordinal));
        var lugarAc = ths.FindIndex(t => t.Contains("id=\"v8_29\"", StringComparison.Ordinal));
        check("página MC-PB: las listas van en el primer renglón del encabezado, cada una sobre su columna (V y AC), como <select> que manda la celda (data-f 8)",
            ths.Count == x.Columnas.Count && lugarV == x.Columnas.ToList().IndexOf(Num("V")) && lugarAc == x.Columnas.ToList().IndexOf(Num("AC"))
            && Regex.IsMatch(controles, "<select class=\"dato chico\" id=\"v8_22\" data-f=\"8\" data-c=\"22\">")
            && html.IndexOf("<tr class=\"controles\">", StringComparison.Ordinal) < html.IndexOf(">" + H("GEOMETRÍA") + "</th>", StringComparison.Ordinal),
            $"{ths.Count} th de {x.Columnas.Count} · V en {lugarV} · AC en {lugarAc}");
        check("página MC-PB: los grupos combinados sobre sus columnas (colspan 14 «CORTANTE Y REFUERZO DISTRIBUIDO», 2 «GEOMETRÍA») y «MURO» sobre dos niveles (rowspan 2)",
            html.Contains("<th class=\"grupo\" colspan=\"14\">CORTANTE Y REFUERZO DISTRIBUIDO</th>", StringComparison.Ordinal)
            && html.Contains("<th class=\"grupo\" colspan=\"2\">" + H("GEOMETRÍA") + "</th>", StringComparison.Ordinal)
            && html.Contains("<th class=\"primera\" rowspan=\"2\">MURO</th>", StringComparison.Ordinal)
            && Regex.Matches(html, "<table class=\"niveles\">").Count == 2, string.Empty);
        check("página MC-PB: en EJE Y la lista es espejo de la de EJE X (otro id, la misma celda), la nota de cada columna en su globo y abajo de la primera tabla",
            html.Contains("id=\"v8_22_t2\" data-f=\"8\" data-c=\"22\" data-espejo=\"v8_22\"", StringComparison.Ordinal)
            && Regex.Matches(html, "id=\"v8_22\"").Count == 1
            && html.Contains("class=\"con-ayuda\" title=\"" + H("n·ab/(pt req·t) ≤ 6.5.7.2.1"), StringComparison.Ordinal)
            && Regex.Matches(html, "<details class=\"ayudas-col\">").Count == 1, string.Empty);
        check("página MC-PB: el encabezado se queda fijo (thead sticky) y la primera columna también, en claro y en oscuro",
            html.Contains(".tabla table.niveles thead{position:sticky;top:0;", StringComparison.Ordinal)
            && oscuro.Contains(".tabla table.niveles thead{position:sticky;top:0;", StringComparison.Ordinal)
            && html.Contains(".tabla table.niveles .primera,.tabla table.niveles tbody td:first-child{position:sticky;left:0;", StringComparison.Ordinal),
            string.Empty);
        var valores = GeneradorApp.Valores(mc);
        check("valores de MC-PB: la lista V8 va con los demás (cadlink la pone al día) una sola vez",
            Regex.Matches(valores, "\"v8_22\":").Count == 1 && Regex.Matches(valores, "\"v8_29\":").Count == 1, string.Empty);

        // ---- CS-PB: la malla (con su area, que es resultado), las caras y la fluencia arriba de su columna, con su unidad.
        var cs = App("CS-PB");
        var tcs = cs.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault(t => t.Niveles is not null);
        var ncs = tcs?.Niveles;
        check("CS-PB: la malla (AM7, con su área AM8), las caras (AN7, «caras») y la fluencia (AP7, «kg/cm²») van arriba de su columna, y el refuerzo del muro sigue",
            ncs is not null && ncs.Controles.GetValueOrDefault(Num("AM"))?.Select(c => c.Fila).SequenceEqual(new[] { 7, 8 }) == true
            && ncs.Controles.GetValueOrDefault(Num("AN"))?.Single().Opciones is not null && ncs.UnidadDeLista.GetValueOrDefault(Num("AN")) == "caras"
            && ncs.UnidadDeLista.GetValueOrDefault(Num("AP")) == "kg/cm²" && cs.Refuerzo is not null && ncs.Altura == 3,
            ncs is null ? "sin encabezado" : string.Join(" | ", ncs.Controles.Select(kv => Col(kv.Key) + " " + string.Join("+", kv.Value.Select(c => Col(c.Columna) + c.Fila)) + " " + ncs.UnidadDeLista.GetValueOrDefault(kv.Key))));

        // ---- FC-PB y CV-PB: nombres arriba de los simbolos, las notas como ayuda.
        foreach (var (hoja, col, esperado) in new[] { ("FC-PB", "G", "PERALTE CASTILLO / EXTREMO / hc (cm)"), ("CV-PB", "J", "RESIST. COMPRESIÓN MAMPOSTERÍA / f'm (kg/cm²)") })
        {
            var app = App(hoja);
            var ts = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();
            var t0 = ts.FirstOrDefault();
            var e = t0 is null ? "(sin tabla)" : t0.Encabezados[t0.Columnas.ToList().IndexOf(Num(col))].Replace("\n", " / ");
            check($"{hoja}: las dos tablas con su encabezado de varios renglones; la columna {col} se llama «{esperado}» y su nota va en la ayuda, no en el encabezado",
                ts.Count == 2 && ts.All(t => t.Niveles is not null) && e == esperado && t0!.Niveles!.Ayudas.ContainsKey(Num(col)), e);
        }

        // ---- Todas las hojas: solo las que traen un encabezado de varios renglones cambian.
        var con = new List<string>();
        var fallas = new List<string>();

        foreach (var r in Directory.GetFiles(carpetaHojas).OrderBy(z => z, StringComparer.Ordinal))
        {
            var c2 = LibroCalculo.Abrir(r);
            var f2 = LibroConFormato.Abrir(r);
            var b2 = BotonesMacro.Leer(r);

            foreach (var h in f2.Hojas.Where(h => !h.Oculta))
            {
                var app = AppDeHoja.Armar(c2, f2, h.Nombre, Path.GetFileName(r), b2.GetValueOrDefault(h.Nombre));
                var ts = app.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().ToList();

                if (ts.Any(t => t.Niveles is not null))
                {
                    con.Add(Path.GetFileName(r) + " · " + h.Nombre);
                }

                // Cada valor de un renglon de tabla en la columna de su encabezado, y las listas en columnas de la tabla.
                foreach (var t in ts)
                {
                    if (t.Encabezados.Count > 0 && t.Encabezados.Count != t.Columnas.Count
                        || t.Filas.Any(f => f.Count != t.Columnas.Count || f.Select((v, i) => v is not CampoApp cc || cc.Columna == t.Columnas[i]).Any(b => !b))
                        || t.Controles.Any(cc => !t.Columnas.Contains(cc.Columna)))
                    {
                        fallas.Add(h.Nombre);
                    }
                }

                // Las celdas de la app, una vez cada una (la lista de un encabezado repetido no entra dos veces).
                if (app.Celdas.GroupBy(cc => (cc.Fila, cc.Columna)).Any(g => g.Count() > 1))
                {
                    fallas.Add(h.Nombre + " (celda repetida)");
                }
            }
        }

        check("todas las hojas de todos los libros: traen el encabezado de varios renglones solo las que lo tienen en la hoja (CONDICIONES DE IRREGULARIDAD; MATERIALES, CV, CS, FC y MC de Rev. Muros)",
            con.SequenceEqual(ConNiveles), string.Join(" | ", con));
        check("todas las hojas de todos los libros: cada valor de tabla en la columna de su encabezado, las listas en columnas de su tabla y ninguna celda dos veces",
            fallas.Count == 0, string.Join(", ", fallas.Distinct().Take(10)));

        // ---- Con node: la lista del espejo manda la misma celda y las dos quedan al dia.
        Node(arnes, html, check);
    }

    private static void Node(string arnes, string html, Action<string, bool, string> check)
    {
        var node = Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } nv && File.Exists(nv) ? nv
            : (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(d => new[] { Path.Combine(d, "node"), Path.Combine(d, "node.exe") }).FirstOrDefault(File.Exists);

        if (node is null || !File.Exists(arnes))
        {
            Console.WriteLine("  (sin node: no se probó el script de la página)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias", "encabezados");
        Directory.CreateDirectory(dir);
        var pagina = Path.Combine(dir, "mc-pb.html");
        File.WriteAllText(pagina, html, new UTF8Encoding(false));
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        foreach (var a in new[] { arnes, "--encabezados", pagina, "v8_22", "v8_22_t2", "#4" })
        {
            inicio.ArgumentList.Add(a);
        }

        using var p = Process.Start(inicio)!;
        var salida = p.StandardOutput.ReadToEndAsync();
        var errores = p.StandardError.ReadToEndAsync();

        if (!p.WaitForExit(120_000))
        {
            p.Kill(true);
        }

        JsonElement r;

        try
        {
            r = JsonDocument.Parse(salida.Result).RootElement.Clone();
        }
        catch (JsonException)
        {
            check("node, MC-PB: el script de la página corre", false, (errores.Result + salida.Result).Trim());
            return;
        }

        var hay = r.GetProperty("hay");
        check("node, MC-PB: la lista V8 está en el renglón de las listas del encabezado, en la columna de BARRA HORIZ., y su espejo en el de EJE Y; las columnas traen su ayuda",
            hay.GetProperty("lista").GetBoolean() && hay.GetProperty("espejo").GetBoolean()
            && hay.GetProperty("lugarLista").GetProperty("tr").GetString() == "controles" && hay.GetProperty("lugarLista").GetProperty("th").GetString() == "control"
            && hay.GetProperty("lugarLista").GetProperty("columna").GetInt32() == 8 && hay.GetProperty("lugarEspejo").GetProperty("columna").GetInt32() == 8
            && r.GetProperty("ayudas").GetInt32() > 20 && r.GetProperty("notas").GetInt32() > 20,
            hay.ToString());
        var tras = r.GetProperty("trasEspejo");
        var al = r.GetProperty("alDia");
        var env = r.GetProperty("enviados");
        check("node, MC-PB: cambiar la del espejo manda la celda V8 ({f: 8, c: 22, v: «#4»}), lo de CadLink pone al día las dos, y volver a «#3» en la primera también se manda",
            tras.GetArrayLength() == 1 && tras[0].GetProperty("f").GetInt32() == 8 && tras[0].GetProperty("c").GetInt32() == 22 && tras[0].GetProperty("v").GetString() == "#4"
            && al.GetProperty("lista").GetString() == "#4" && al.GetProperty("espejo").GetString() == "#4" && !al.GetProperty("calculando").GetBoolean()
            && env.GetArrayLength() == 2 && env[1].GetProperty("v").GetString() == "#3"
            && r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("errInteractiva").GetArrayLength() == 0,
            r.ToString());
    }

    public static void Volcar(string carpetaHojas, string salida)
    {
        var sb = new StringBuilder();

        foreach (var ruta in Directory.GetFiles(carpetaHojas).OrderBy(x => x, StringComparer.Ordinal))
        {
            var calc = LibroCalculo.Abrir(ruta);
            var fmt = LibroConFormato.Abrir(ruta);
            var botones = BotonesMacro.Leer(ruta);
            sb.Append("== ").AppendLine(Path.GetFileName(ruta));

            foreach (var hoja in fmt.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre))
            {
                botones.TryGetValue(hoja, out var bh);
                var app = AppDeHoja.Armar(calc, fmt, hoja, Path.GetFileName(ruta), bh);
                sb.Append("  [").Append(hoja).Append("] datos ").Append(app.Datos).Append(" · resultados ").Append(app.Resultados).AppendLine();

                foreach (var b in app.Bloques)
                {
                    sb.Append("    # ").Append(b.Titulo).AppendLine(b.Panel > 0 ? " (panel derecho)" : string.Empty);

                    foreach (var p in b.Partes)
                    {
                        sb.Append("      ").AppendLine(p switch
                        {
                            RenglonApp r => $"R{r.Fila} «{r.Etiqueta}» = " + string.Join(" | ", r.Valores.Select(Campo)) + (r.Unidad is null ? string.Empty : " " + r.Unidad)
                                            + (r.Nota is null ? string.Empty : " ~ " + Corto(r.Nota, 120)),
                            TablaApp t => Tabla(t),
                            string s => "nota: " + Corto(s, 160),
                            _ => p.GetType().Name,
                        });
                    }
                }
            }
        }

        File.WriteAllText(salida, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"Vista de todas las hojas en {salida}");
    }

    private static string Corto(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    private static string Campo(CampoApp c) =>
        LibroConFormato.NombreColumna(c.Columna) + c.Fila + (c.EsDato ? "[" + c.Crudo + (c.Opciones is null ? string.Empty : "▾") + "]" : "=" + Corto(c.Texto, 30));

    private static string Tabla(TablaApp t)
    {
        var sb = new StringBuilder();
        sb.Append($"TABLA R{t.Fila1}-{t.Fila2} · {t.Filas.Count} filas × {t.Columnas.Count} col ({string.Join(",", t.Columnas.Select(LibroConFormato.NombreColumna))})");
        sb.Append("\n        enc: ").Append(string.Join(" | ", t.Encabezados).Replace("\n", " / "));
        sb.Append(Extra(t));

        foreach (var f in t.Filas.Take(3))
        {
            sb.Append("\n        · ").Append(string.Join(" | ", f.Select(x => x switch
            {
                CampoApp c => Campo(c),
                string s => "'" + Corto(s, 30) + "'",
                _ => string.Empty,
            })));
        }

        return sb.ToString();
    }

    // El encabezado de varios renglones: cada nivel con sus celdas (texto y columnas de la hoja), las listas y las notas.
    private static string Extra(TablaApp t)
    {
        if (t.Niveles is not { } n)
        {
            return string.Empty;
        }

        string Col(int c) => LibroConFormato.NombreColumna(c);
        var sb = new StringBuilder();
        sb.Append($"\n        niveles R{n.Fila1}-{n.Fila2}{(t.EncabezadoRepetido ? " (el de la tabla anterior)" : string.Empty)}:");

        for (var k = 0; k < n.Altura; k++)
        {
            sb.Append($"\n          {k}: ").Append(string.Join(" | ", n.Celdas.Where(x => x.Nivel == k)
                .Select(x => Corto(x.Texto, 26) + " " + Col(x.Columna1) + (x.Columna2 > x.Columna1 ? ":" + Col(x.Columna2) : string.Empty) + (x.Alto > 1 ? "↓" + x.Alto : string.Empty))));
        }

        if (n.Controles.Count > 0)
        {
            sb.Append("\n          listas: ").Append(string.Join(" | ", n.Controles.Select(kv => Col(kv.Key) + " " + string.Join(" + ", kv.Value.Select(Campo))
                + (n.UnidadDeLista.TryGetValue(kv.Key, out var u) ? " " + u : string.Empty))));
        }

        if (n.Ayudas.Count > 0)
        {
            sb.Append("\n          ayudas: ").Append(string.Join(" | ", n.Ayudas.Select(kv => Col(kv.Key) + " " + Corto(kv.Value, 30))));
        }

        return sb.ToString();
    }
}
