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
//  [24] EL ANALISIS SISMICO EN LA VISTA DE LA HOJA DE ESPECTRO (SismoDeHoja + SismoHtml)
//
//  Con «1. ANALISIS SISMICO DINAMICO.xlsm» (que no se cambia: su SHA-256 antes y despues):
//    - el recuadro sale en ESPECTRO (ER) y (EPR), en el apartado de la zona, y en ninguna otra hoja de
//      ningun libro;
//    - lo que lee es lo de la hoja: la zona, el terreno, la a0r de PRODISIS (V8), los parametros (celda por
//      celda), la curva (los 1 001 renglones de la tabla, contra las celdas), los periodos del modelo, el
//      cortante basal y los pasos; la grafica del libro con esas mismas series no va (la de ER contra EPR si);
//    - el mapa (el recurso): los 32 estados, cada uno con su zona, las zonas que cubren el pais sin huecos,
//      lugares conocidos en su zona (los de la figura 1.2), de donde sale y lo que pesa;
//    - la pagina en los dos temas y Valores (solo cuando cambia; al escribir la zona o la a0r, el estado
//      nuevo);
//    - con node (js/sismo.js): la pagina carga, pulsar el mapa o la leyenda manda {f: 5, c: 3, v}, la a0r
//      manda V8, la curva se mueve con el estado que manda CadLink, el cursor lee la tabla, los pasos abren
//      su hoja y en EPR el mapa no escribe (la zona se escoge en ER).
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaSismo
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string HojaER = "ESPECTRO (ER) MOC 2015";
    private const string HojaEPR = "ESPECTRO (EPR) MOC 2015 ";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    private static string Hash(string ruta) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ruta)));

    private static double? Num(object? v) => v is double d && double.IsFinite(d) ? d : null;

    private static bool Igual(double? a, double? b, double tol = 1e-9) =>
        a is { } x && b is { } y && Math.Abs(x - y) <= tol * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y)));

    public static void Todo(string hojas, string arnes, Action<string, bool, string> check)
    {
        _check = check;
        var ruta = Path.Combine(hojas, LibroSismo);
        var antes = Hash(ruta);
        var calc = LibroCalculo.Abrir(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        var botones = BotonesMacro.Leer(ruta);
        AppDeHoja App(string hoja) => AppDeHoja.Armar(calc, formato, hoja, LibroSismo, botones.GetValueOrDefault(hoja));

        // ------------------------------------------------------------------ ER: lo que lee
        var reloj = Stopwatch.StartNew();
        var er = App(HojaER);
        var tArmar = reloj.Elapsed.TotalMilliseconds;
        var s = er.Sismo;
        Check("ER: la hoja de espectro lleva el recuadro del análisis sísmico", s is not null);

        if (s is null)
        {
            return;
        }

        var bloque = er.Bloques.FirstOrDefault(b => b.Partes.Contains(s));
        // Desde la ronda 10 los renglones de la zona y los demas datos van en sus apartados, justo abajo (FormularioDeEspectro, [25]); desde
        // la ronda 18 primero los coeficientes para el analisis estatico, con la grafica del espectro abajo, y el recuadro sin titulo.
        var despues = bloque is null ? new List<BloqueApp>() : er.Bloques.SkipWhile(b => !ReferenceEquals(b, bloque)).Skip(1).Take(2).ToList();
        Check("ER: el recuadro va al principio de su apartado, sin el título de la hoja («VALORES QUE MODIFICAN EL ESPECTRO»); abajo los coeficientes para el análisis estático con la gráfica del espectro, y luego «Sitio y suelo» con la zona (C5)",
            bloque is { Titulo: null } && bloque.Partes[0] == s && s.GraficaAparte
            && despues is [{ Titulo: "Coeficientes para el análisis estático" } coef, { Titulo: "Sitio y suelo" } sitio]
            && coef.Partes.Count == 3 && coef.Partes.Take(2).All(p => p is RenglonApp) && coef.Partes[2] is GraficaDelSismoApp
            && sitio.Partes.OfType<RenglonApp>().Any(r => r.Fila == 5),
            string.Join(" | ", er.Bloques.Select(b => (b.Titulo ?? "(sin título)") + ": " + string.Join(",", b.Partes.Select(p => p.GetType().Name)))));
        Check("ER: ningún apartado lleva el título «VALORES QUE MODIFICAN EL ESPECTRO» (ni el índice de la página)",
            !er.Bloques.Any(b => (b.Titulo ?? "").Contains("VALORES QUE MODIFICAN", StringComparison.Ordinal))
            && !GeneradorApp.Html(er, "x", new[] { HojaER }, false).Contains("VALORES QUE MODIFICAN", StringComparison.Ordinal));
        var zonaBien = s is { Zona: "C", ZonaEditable: true, Fila: 5, Columna: 3, HojaDeLaZona: null } && string.Join("/", s.OpcionesDeZona) == "A/B/C/D";
        Check("ER: la zona es la de C5 («C»), se escribe aquí (5, 3) con A, B, C y D", zonaBien, s.Zona + " " + string.Join("/", s.OpcionesDeZona));
        var terrenoBien = s is { Terreno: "I", FilaTerreno: 6, ColumnaTerreno: 3, TerrenoEditable: true } && string.Join("/", s.OpcionesDeTerreno) == "I/II/III";
        Check("ER: el terreno es el de C6 («I», con I, II y III) y se escribe aquí", terrenoBien, s.Terreno + " " + string.Join("/", s.OpcionesDeTerreno));
        Check("ER: la a0r de PRODISIS es la de V8 (217.43 cm/s², fuera del área de impresión) y se escribe ahí; la tabla 1.3 le da la zona D",
            s is { FilaA0r: 8, ColumnaA0r: 22, ZonaPorA0r: "D" } && Igual(s.A0r, Num(calc.Valor(HojaER, 8, 22))) && Igual(s.A0r, 217.43),
            $"{s.A0r} en {s.FilaA0r},{s.ColumnaA0r} → {s.ZonaPorA0r}");
        Check("La tabla 1.3 del MDOC: 49.9 → A, 50 → B, 99.9 → B, 100 → C, 199.9 → C, 200 → D",
            SismoDeHoja.ZonaPorA0r(49.9) == "A" && SismoDeHoja.ZonaPorA0r(50) == "B" && SismoDeHoja.ZonaPorA0r(99.9) == "B"
            && SismoDeHoja.ZonaPorA0r(100) == "C" && SismoDeHoja.ZonaPorA0r(199.9) == "C" && SismoDeHoja.ZonaPorA0r(200) == "D");

        // Los parametros, celda por celda (la prueba los busca por su direccion; CadLink, por sus rotulos).
        var esperados = new (string Clave, int F, int C)[]
        {
            ("a0r", 7, 3), ("a0", 8, 3), ("c", 9, 3), ("ts", 10, 3), ("fie", 11, 3), ("cey", 12, 3), ("cex", 12, 17),
            ("ta", 16, 2), ("tb", 16, 3), ("tc", 16, 13), ("k", 16, 16), ("r", 16, 17), ("fsit", 16, 18), ("fres", 16, 19),
            ("amort", 4, 17), ("qx", 5, 17), ("qy", 6, 17), ("ro", 7, 17), ("rhox", 8, 17), ("rhoy", 9, 17), ("alfa", 10, 17), ("tr", 11, 17),
        };
        var malos = esperados.Where(e => s.Parametros.FirstOrDefault(p => p.Clave == e.Clave) is not { } p || p.Fila != e.F || p.Columna != e.C
                                         || !Igual(p.Valor, Num(calc.Valor(HojaER, e.F, e.C)))).Select(e => e.Clave).ToList();
        Check($"ER: los {esperados.Length} parámetros de la ficha son los de su celda (a0 C8, c C9, Ta B16, Tb C16, Tc M16, k, r, Fsit, Fres, Q, Ro, ρ, α, el coeficiente estático...)",
            malos.Count == 0 && s.Parametros.Count == esperados.Length, string.Join(", ", malos) + $" · {s.Parametros.Count} parámetros");
        Check("ER: cada parámetro dice de dónde sale", s.Parametros.All(p => p.DeDonde.Length > 20));
        Check("ER: Ta, Tb y Tc de la hoja (0.1, 0.6 y 2.0 s, tabla 1.12, zona C terreno I)",
            Igual(s.Parametro("ta"), 0.1) && Igual(s.Parametro("tb"), 0.6) && Igual(s.Parametro("tc"), 2.0));

        // La curva contra la tabla de la hoja (renglon 19 en adelante): B, P, Q, R, S y G, H, K.
        var cu = s.Curva;
        var columnas = new (string Serie, int Col)[] { ("sa (g)", 16), ("sa servicio (g)", 17), ("ax (g)", 18), ("ay (g)", 19), ("q' x", 7), ("q' y", 8), ("r", 11) };
        var difieren = 0;

        for (var i = 0; i < cu.T.Count; i++)
        {
            if (!Igual(cu.T[i], Num(calc.Valor(HojaER, 19 + i, 2))))
            {
                difieren++;
            }

            foreach (var (serie, col) in columnas)
            {
                if (!cu.Series.TryGetValue(serie, out var l) || !Igual(l[i], Num(calc.Valor(HojaER, 19 + i, col))))
                {
                    difieren++;
                }
            }
        }

        Check("ER: la curva tiene los 1 001 renglones de la tabla (T de 0 a 10 s, renglones 19 a 1019)",
            cu.PrimeraFila == 19 && cu.T.Count == 1001 && Igual(cu.T[0], 0) && Igual(cu.T[^1], 10, 1e-6), $"{cu.PrimeraFila} · {cu.T.Count} · {cu.T.LastOrDefault()}");
        Check("ER: cada T, Sa, servicio, ax, ay, Q'x, Q'y y R de la curva es el de su celda de la tabla (8 008 valores)", difieren == 0, difieren + " diferentes");
        Check("ER: el mayor ax de la curva es el coeficiente para el análisis estático en X de la hoja (Q12)",
            Igual(cu.Series["ax (g)"].Max(), s.Parametro("cex")) && Igual(cu.Series["ay (g)"].Max(), s.Parametro("cey")));

        // La tabla que se ve en la app (los primeros 300 renglones): los mismos periodos que la curva.
        var tabla = er.Bloques.SelectMany(b => b.Partes).OfType<TablaApp>().FirstOrDefault(t => t.Encabezados.Contains("Sa (g)"));
        Check("ER: la tabla del espectro sigue en la app, con los periodos de la curva",
            tabla is not null && tabla.Filas.Count > 0 && tabla.Filas.Take(10).Select((f, i) => f.OfType<CampoApp>().FirstOrDefault() is { } c
                && double.TryParse(c.Crudo.Length > 0 ? c.Crudo : c.Texto, NumberStyles.Float, Inv, out var t) && Igual(t, cu.T[i], 1e-6)).All(x => x));

        // La grafica: la del libro con Sa, servicio, ax y ay de la hoja no va (la dibuja el recuadro); la de ER contra EPR si.
        Check("ER: la gráfica del libro con Sa, servicio, ax y ay no va en la app (la dibuja el recuadro); la de ER contra EPR sigue",
            er.Graficas.Count() == 1 && er.Graficas.Single().Series.Count == 2 && er.Graficas.Single().Series.Any(x => x.Nombre.Contains("EPR", StringComparison.Ordinal)),
            string.Join(" | ", er.Graficas.Select(g => g.Definicion.Titulo + ": " + string.Join(", ", g.Series.Select(x => x.Nombre)))));

        // Los periodos del modelo y el cortante basal (CORTANTE BASAL X y Y).
        Check("ER: los periodos del modelo son Te0X y Te0Y de CORTANTE BASAL X y Y (C12)",
            s.Periodos.Count == 2 && s.Periodos[0] is { Nombre: "Te0X", Hoja: "CORTANTE BASAL X", Fila: 12, Columna: 3 }
            && s.Periodos[1] is { Nombre: "Te0Y", Hoja: "CORTANTE BASAL Y", Fila: 12, Columna: 3 }
            && Igual(s.Periodos[0].Valor, Num(calc.Valor("CORTANTE BASAL X", 12, 3))) && Igual(s.Periodos[1].Valor, Num(calc.Valor("CORTANTE BASAL Y", 12, 3))),
            string.Join(", ", s.Periodos.Select(p => $"{p.Nombre} {p.Valor} {p.Hoja}")));

        foreach (var c in s.Cortantes)
        {
            var h = c.Hoja;
            var v0 = Num(calc.Valor(h, 7, 3));
            var w = Num(calc.Valor(h, 4, 3));
            var g62 = Num(calc.Valor(h, 62, 7));
            var f71 = Num(calc.Valor(h, 71, 6));
            var f74 = Num(calc.Valor(h, 74, 6));
            // La revision de la hoja: N79 en X, O79 en Y (la misma formula, una columna despues).
            var n79 = (calc.Valor(h, 79, 14) ?? calc.Valor(h, 79, 15)) as string;
            var cortanteBien = Igual(c.Actuante, v0) && Igual(c.Peso, w) && c.Minimos.Count == 3 && Igual(c.Minimos[0].Valor, g62 * w)
                && Igual(c.Minimos[1].Valor, f71) && Igual(c.Minimos[2].Valor, f74) && c.Estado == n79?.Trim().ToUpperInvariant()
                && c.Conclusiones.Count >= 1 && c.Seccion is { Length: > 5 };
            var queCortante = h + ": V0 (C7), WT (C4), los mínimos 0.7·a(Te0)·WT/(Q’·R·ρ) (G62·C4), F71 y F74, y el CUMPLE de N79 (O79 en Y) son los de la hoja";
            Check(queCortante, cortanteBien, c.Actuante + " " + c.Peso + " " + string.Join("/", c.Minimos.Select(m => m.Valor.ToString("0.###", Inv))) + " " + c.Estado + " " + n79);
            Check($"{h}: D/C = el mayor mínimo / V0 ({c.Relacion:0.000}), y cumple si es menor que 1, como dice la hoja",
                c.Relacion is { } r && Igual(r, Math.Max(g62!.Value * w!.Value, Math.Max(f71!.Value, f74!.Value)) / v0!.Value) && (r <= 1) == (c.Estado == "CUMPLE"));
        }

        Check("ER: el cortante basal de X y de Y, y el espectro que usa (ER, de CORTANTE BASAL X!M8)",
            s.Cortantes.Select(c => c.Direccion).SequenceEqual(new[] { "X", "Y" }) && s.EspectroDelCortante == (calc.Valor("CORTANTE BASAL X", 8, 13) as string));

        // Los pasos: las hojas visibles del libro en el orden del analisis.
        var nombres = s.Pasos.Select(p => p.Nombre).ToList();
        var visibles = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToHashSet();
        Check("ER: los pasos del análisis van en orden (tipo de estructura → espectro → irregularidades → cortante basal → torsión → desplazamientos → segundo orden)",
            nombres.SequenceEqual(new[] { "Tipo de estructura", "Espectro", "Irregularidades", "Cortante basal", "Torsión", "Desplazamientos", "Segundo orden" }),
            string.Join(" → ", nombres));
        Check("ER: cada paso lleva hojas visibles del libro (Espectro: ER y EPR; Cortante basal: X y Y)",
            s.Pasos.All(p => p.Hojas.Count > 0 && p.Hojas.All(h => visibles.Contains(h.Hoja)))
            && s.Pasos.Single(p => p.Nombre == "Espectro").Hojas.Select(h => h.Hoja).SequenceEqual(new[] { HojaER, HojaEPR })
            && s.Pasos.Single(p => p.Nombre == "Cortante basal").Hojas.Select(h => h.Hoja).SequenceEqual(new[] { "CORTANTE BASAL X", "CORTANTE BASAL Y" }));
        Check("ER: en el paso del cortante basal cuenta la revisión de cada hoja (N79, fuera del área de impresión), y «No Aplica» no cuenta como que no cumple",
            s.Pasos.Single(p => p.Nombre == "Cortante basal").Hojas.All(h => h.Cumplen + h.NoCumplen == 1)
            && s.Pasos.Single(p => p.Nombre == "Irregularidades").Hojas.Single(h => h.Hoja == "CONDICIONES DE IRREGULARIDAD").NoCumplen == 0);
        Check($"ER: la hoja se arma en menos de 3 s con el recuadro ({tArmar:0} ms; el recuadro {er.Tiempos.FirstOrDefault(t => t.Paso == "sismo").Milisegundos:0} ms)",
            tArmar < 3000 && er.Tiempos.Any(t => t.Paso == "sismo"));
        Check("ER: la firma dice que lleva el recuadro", er.Firma.EndsWith("|sismo", StringComparison.Ordinal));

        // ------------------------------------------------------------------ EPR
        var epr = App(HojaEPR);
        var se = epr.Sismo;
        Check("EPR: lleva el recuadro; su zona es la de ER (C5 es «='ESPECTRO (ER) MOC 2015'!C5»): no se escribe aquí y dice dónde se escoge",
            se is { Zona: "C", ZonaEditable: false, HojaDeLaZona: HojaER }, $"{se?.Zona} {se?.ZonaEditable} «{se?.HojaDeLaZona}»");
        Check("EPR: su a0r es la de su V8 (190.25 cm/s²) y se escribe ahí; su terreno sale de ER (no se escribe aquí, con I, II y III); la tabla 1.3 no se revisa aquí (va con la a0r de ER)",
            se is { FilaA0r: 8, ColumnaA0r: 22, TerrenoEditable: false, Terreno: "I", ZonaPorA0r: null } && Igual(se.A0r, Num(calc.Valor(HojaEPR, 8, 22))) && Igual(se.A0r, 190.25)
            && string.Join("/", se.OpcionesDeTerreno) == "I/II/III", se is null ? "" : se.Terreno + " " + string.Join("/", se.OpcionesDeTerreno) + " " + se.ZonaPorA0r);
        Check("EPR: su curva es la de su tabla y su gráfica de 4 series no va en la app",
            se is not null && se.Curva.T.Count == 1001 && Igual(se.Curva.Series["sa (g)"][100], Num(calc.Valor(HojaEPR, 119, 16))) && !epr.Graficas.Any());

        // ------------------------------------------------------------------ ninguna otra hoja de ningun libro
        var conRecuadro = new List<string>();
        var revisadas = 0;

        foreach (var libro in Directory.GetFiles(hojas).OrderBy(x => x, StringComparer.Ordinal))
        {
            var esSismo = Path.GetFileName(libro) == LibroSismo;
            var lc = esSismo ? calc : LibroCalculo.Abrir(libro);
            var lf = esSismo ? formato : LibroConFormato.Abrir(libro);
            var paginas = 0;

            foreach (var h in lf.Hojas.Where(x => !x.Oculta))
            {
                if (esSismo && (h.Nombre == HojaER || h.Nombre == HojaEPR))
                {
                    continue;
                }

                revisadas++;
                var a = AppDeHoja.Armar(lc, lf, h.Nombre, Path.GetFileName(libro));

                if (a.Sismo is not null || a.Firma.Contains("|sismo", StringComparison.Ordinal) || GeneradorApp.Valores(a).Contains("\"sismo\"", StringComparison.Ordinal))
                {
                    conRecuadro.Add(Path.GetFileName(libro) + " · " + h.Nombre);
                }

                // La pagina de las primeras hojas de cada libro (y todas las del de sismo): sin nada del recuadro.
                if (esSismo || paginas++ < 2)
                {
                    var html = GeneradorApp.Html(a, "x", new[] { h.Nombre }, false);

                    if (html.Contains("id=\"sismo\"", StringComparison.Ordinal) || html.Contains("window.__sismo", StringComparison.Ordinal) || html.Contains(".sz-mapa", StringComparison.Ordinal))
                    {
                        conRecuadro.Add(Path.GetFileName(libro) + " · " + h.Nombre + " (página)");
                    }
                }
            }
        }

        Check($"El recuadro no sale en ninguna otra hoja ({revisadas} hojas visibles de los libros, con ESPECTRO NTC 2023 y las demás del libro de sismo)",
            conRecuadro.Count == 0 && revisadas > 60, string.Join("; ", conRecuadro));

        // ------------------------------------------------------------------ el mapa
        Mapa();

        // ------------------------------------------------------------------ la pagina y Valores
        var claro = GeneradorApp.Html(er, "1. ANALISIS SISMICO DINAMICO", new[] { HojaER, HojaEPR }, false);
        var oscuro = GeneradorApp.Html(er, "1. ANALISIS SISMICO DINAMICO", new[] { HojaER, HojaEPR }, true);
        int Veces(string t, string que) { var n = 0; for (var i = t.IndexOf(que, StringComparison.Ordinal); i >= 0; i = t.IndexOf(que, i + que.Length, StringComparison.Ordinal)) n++; return n; }
        Check("Página: el recuadro, sus datos (window.__sismo) y su script, una vez cada uno; dice que las zonas son aproximadas y de dónde salen",
            Veces(claro, "id=\"sismo\"") == 1 && Veces(claro, "window.__sismo=") == 1 && Veces(claro, "window.__sismo, raiz") == 1
            && claro.Contains("Zonas aproximadas, de referencia: la zona que vale es la que se escribe en la hoja", StringComparison.Ordinal)
            && claro.Contains("Natural Earth (dominio público)", StringComparison.Ordinal) && claro.Contains("figura 1.2 del MDOC CFE 2015", StringComparison.Ordinal));
        // Ronda 18: en la lista de hojas de la pagina, las del MDOC CFE 2015 y las de las NTC 2023 van separadas, cada grupo con su titulo.
        var todas = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();
        var conTramos = GeneradorApp.Html(er, "1. ANALISIS SISMICO DINAMICO", todas, false, entrada: CadLink.Memorias.Proyecto.CatalogoMemoria.Buscar("regularidad"));
        var nav = conTramos[conTramos.IndexOf("<nav>", StringComparison.Ordinal)..conTramos.IndexOf("</nav>", StringComparison.Ordinal)];
        int En(string que) => nav.IndexOf(que, StringComparison.Ordinal);
        Check("Página: la lista de hojas separa el MDOC CFE 2015 (IRREGULARIDADES … DESPLAZAMIENTOS HORIZONTALES) de las NTC 2023 (desde ESPECTRO NTC 2023), con sus títulos; sin la entrada, sin títulos",
            En("<div class=\"tramo\">MOC 2015</div>") is >= 0 and var t1 && t1 < En("data-hoja=\"IRREGULARIDADES\"")
            && En("<div class=\"tramo\">NTC 2023</div>") is var t2 && t2 > En("data-hoja=\"DESPLAZAMIENTOS HORIZONTALES\"") && t2 < En("data-hoja=\"ESPECTRO NTC 2023\"")
            && Veces(nav, "class=\"hoja") == todas.Count && !claro.Contains("<div class=\"tramo\">", StringComparison.Ordinal));
        Check("Página: sin la tira de los pasos del análisis (sz-pasos) y sin su estado («pa»); la gráfica del espectro una vez, fuera del recuadro",
            !claro.Contains("sz-pasos", StringComparison.Ordinal) && !claro.Contains("\"pa\":[", StringComparison.Ordinal)
            && Veces(claro, "id=\"sz-grafica\"") == 1 && claro.Contains("<div class=\"sismo sz-aparte\"><div class=\"sz-grafica\"", StringComparison.Ordinal)
            && claro.IndexOf("id=\"v12_17\"", StringComparison.Ordinal) < claro.IndexOf("id=\"sz-grafica\"", StringComparison.Ordinal)
            && claro.IndexOf("id=\"sz-prodisis\"", StringComparison.Ordinal) < claro.IndexOf("id=\"v12_17\"", StringComparison.Ordinal));
        var ids = System.Text.RegularExpressions.Regex.Matches(claro, "id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Check("Página: sin ids repetidos", ids.Count == ids.Distinct().Count(), string.Join(", ", ids.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).Take(5)));
        Check("Página: el tema claro y el oscuro llevan sus colores (fondo del recuadro y de las zonas)",
            claro.Contains("\"A\":\"#9ccc5a\"", StringComparison.Ordinal) && claro.Contains(".sismo{border:1px solid #dcdfe3", StringComparison.Ordinal)
            && oscuro.Contains("\"A\":\"#6f9f3c\"", StringComparison.Ordinal) && oscuro.Contains(".sismo{border:1px solid #343b45", StringComparison.Ordinal)
            && SismoHtml.Colores(false).Keys.SequenceEqual(SismoHtml.Colores(true).Keys));
        Check("Página: los colores de las zonas se distinguen en los dos temas (contraste de cada zona con el fondo y entre zonas vecinas)",
            new[] { false, true }.All(t => Contrastan(SismoHtml.Colores(t), t ? "#15191e" : "#ffffff")));
        Check($"Página: pesa menos de 2.5 MB con el mapa ({claro.Length / 1024} KB; los datos del recuadro, {SismoHtml.Datos(er, s, false).Length / 1024} KB)",
            claro.Length < 2_500_000 && SismoHtml.Datos(er, s, false).Length < 300_000);

        var anteriores = new Dictionary<string, string>();
        var v1 = GeneradorApp.Valores(er, anteriores);
        var v2 = GeneradorApp.Valores(er, anteriores);
        Check("Valores: la primera vez mandan el estado del recuadro; sin cambios, ya no",
            v1.Contains("\"sismo\":{", StringComparison.Ordinal) && !v2.Contains("\"sismo\"", StringComparison.Ordinal));

        // Escribir la zona D en C5 (lo que manda pulsar el mapa) y la a0r en V8: el estado nuevo.
        var vD = string.Empty;
        var vA0r = string.Empty;
        AppDeHoja? conD = null;

        try
        {
            Escribir(calc, HojaER, 5, 3, "D");
            conD = App(HojaER);
            vD = GeneradorApp.Valores(conD, anteriores);
            using var j = JsonDocument.Parse(vD);
            var e = j.RootElement.GetProperty("sismo");
            var fresD = Num(calc.Valor(HojaER, 16, 19));
            Check("Con C5 = D: Valores manda el estado con la zona D, la a0r que coincide con la tabla 1.3 y el Fres de la hoja (tabla 1.10, zona D)",
                e.GetProperty("z").GetString() == "D" && e.GetProperty("zt").GetString() == "D"
                && conD.Sismo!.Parametros.Single(p => p.Clave == "fres").Valor is { } fr && Igual(fr, fresD) && Igual(fr, 2.79),
                $"z={e.GetProperty("z")} Fres={fresD}");
            var sa0 = conD.Sismo!.Curva.Series["sa (g)"][50];
            Check("Con C5 = D: la curva se mueve (Sa en la meseta cambia con c) y sigue siendo la de la tabla",
                sa0 is { } a && !Igual(a, s.Curva.Series["sa (g)"][50]) && Igual(a, Num(calc.Valor(HojaER, 69, 16))),
                $"{s.Curva.Series["sa (g)"][50]} → {sa0}");
            Check("Con C5 = D: la firma es la misma (la página no se rehace: solo cambian los valores)", conD.Firma == er.Firma);

            Escribir(calc, HojaER, 8, 22, "80");
            var conA0r = App(HojaER);
            vA0r = GeneradorApp.Valores(conA0r, anteriores);
            Check("Con V8 = 80: la a0r de la ficha es 80, la tabla 1.3 da B (no la D de la hoja) y a0 cambia como dice la hoja",
                conA0r.Sismo is { A0r: 80, ZonaPorA0r: "B" } && Igual(conA0r.Sismo.Parametro("a0"), Num(calc.Valor(HojaER, 8, 3)))
                && vA0r.Contains("\"zt\":\"B\"", StringComparison.Ordinal));
        }
        finally
        {
            Escribir(calc, HojaER, 5, 3, "C");
            Escribir(calc, HojaER, 8, 22, "217.43");
        }

        Check("Al dejar C5 = C y V8 = 217.43 el recuadro vuelve a lo de antes",
            App(HojaER).Sismo is { Zona: "C", ZonaPorA0r: "D" } z && Igual(z.Curva.Series["sa (g)"][50], s.Curva.Series["sa (g)"][50]));

        // ------------------------------------------------------------------ con node
        ElScript(arnes, claro, vD, GeneradorApp.Html(epr, "1. ANALISIS SISMICO DINAMICO", new[] { HojaER, HojaEPR }, false), conD?.Sismo ?? s);

        Check("El libro de sismo es el mismo archivo, byte por byte (SHA-256 antes y después)", Hash(ruta) == antes, antes);
    }

    private static void Escribir(LibroCalculo calc, string hoja, int f, int c, string v)
    {
        if (!calc.Escribir(hoja, f, c, v, out var error))
        {
            throw new InvalidOperationException($"no se pudo escribir {hoja}!{LibroConFormato.NombreColumna(c)}{f}: {error}");
        }
    }

    // ---------------------------------------------------------------- el mapa

    private static double[] Anillo(JsonElement r) => r.EnumerateArray().Select(v => v.GetDouble()).ToArray();

    private static List<double[]> Anillos(JsonElement rs) => rs.EnumerateArray().Select(Anillo).ToList();

    private static bool EnAnillo(double x, double y, double[] p)
    {
        var d = false;

        for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
        {
            if ((p[i + 1] > y) != (p[j + 1] > y) && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
            {
                d = !d;
            }
        }

        return d;
    }

    private static bool EnAnillos(double x, double y, List<double[]> anillos) => anillos.Count(r => EnAnillo(x, y, r)) % 2 == 1;

    private static void Mapa()
    {
        var texto = SismoHtml.Mapa;
        using var j = JsonDocument.Parse(texto);
        var m = j.RootElement;
        var estados = m.GetProperty("estados").EnumerateArray().ToList();
        Check($"Mapa: el recurso pesa {Encoding.UTF8.GetByteCount(texto) / 1024} KB (menos de 300 KB) y dice de dónde salen los estados, las zonas y la tabla 1.3",
            Encoding.UTF8.GetByteCount(texto) < 300_000
            && m.GetProperty("fuente").GetProperty("estados").GetString()!.Contains("Natural Earth", StringComparison.Ordinal)
            && m.GetProperty("fuente").GetProperty("zonas").GetString()!.Contains("figura 1.2", StringComparison.Ordinal)
            && m.GetProperty("fuente").GetProperty("zonas").GetString()!.Contains("aproximadas", StringComparison.Ordinal));
        Check("Mapa: los 32 estados, con su nombre y su clave sin repetir, cada uno con su contorno",
            estados.Count == 32 && estados.Select(e => e.GetProperty("c").GetString()).Distinct().Count() == 32
            && estados.All(e => e.GetProperty("p").GetArrayLength() > 0 && e.GetProperty("n").GetString()!.Length > 3)
            && estados.Any(e => e.GetProperty("n").GetString() == "Oaxaca") && estados.Any(e => e.GetProperty("n").GetString() == "Ciudad de México"));
        var sinZona = estados.Where(e => e.GetProperty("z").EnumerateObject().Sum(p => p.Value.GetDouble()) < 0.98
                                         || e.GetProperty("z").EnumerateObject().Any(p => p.Name is not ("A" or "B" or "C" or "D"))).Select(e => e.GetProperty("n").GetString()).ToList();
        Check("Mapa: cada estado tiene su zona (o sus zonas, con qué parte del estado), y entre todas suman su territorio", sinZona.Count == 0, string.Join(", ", sinZona));

        // Los poligonos de cada estado (el primero de cada uno es su contorno; los que no son el mayor, islas).
        var poligonos = estados.SelectMany(e =>
        {
            var ps = e.GetProperty("p").EnumerateArray().Select(Anillos).ToList();
            var mayor = ps.MaxBy(p => p[0].Length)!;
            return ps.Select(p => (Anillos: p, Isla: !ReferenceEquals(p, mayor), Caja: Caja(p[0])));
        }).ToList();
        var cubre = Anillos(m.GetProperty("cubre"));
        var zonas = new[] { "B", "C", "D" }.ToDictionary(z => z, z => Anillos(m.GetProperty("zonas").GetProperty(z)));

        // Una rejilla de 0.2° sobre el pais: la que cae dentro de un estado tiene zona, salvo en las islas que la figura no pinta.
        var marco = m.GetProperty("marco").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        int dentro = 0, cubiertos = 0, enTierra = 0;
        var huecos = new List<string>();

        for (var lat = marco[1]; lat <= marco[3]; lat += 0.2)
        {
            for (var lon = marco[0]; lon <= marco[2]; lon += 0.2)
            {
                var (x, y) = (lon * 100, lat * 100);
                var donde = poligonos.FirstOrDefault(p => x >= p.Caja.X1 && x <= p.Caja.X2 && y >= p.Caja.Y1 && y <= p.Caja.Y2 && EnAnillos(x, y, p.Anillos));

                if (donde.Anillos is null)
                {
                    continue;
                }

                dentro++;

                if (EnAnillos(x, y, cubre))
                {
                    cubiertos++;
                }
                else if (!donde.Isla)
                {
                    enTierra++;
                    huecos.Add($"{lat:0.0},{lon:0.0}");
                }
            }
        }

        Check($"Mapa: las zonas cubren el país sin huecos ({cubiertos} de {dentro} puntos de una rejilla de 0.2° dentro de los estados; sin zona, solo islas que la figura no pinta)",
            dentro > 3000 && enTierra == 0 && cubiertos >= dentro * 0.995, string.Join("; ", huecos.Take(10)));

        // Lugares conocidos en la zona que les da la figura 1.2 (el color del pixel de la figura en ese lugar).
        string Zona(double lon, double lat)
        {
            foreach (var z in new[] { "D", "C", "B" })
            {
                if (EnAnillos(lon * 100, lat * 100, zonas[z]))
                {
                    return z;
                }
            }

            return EnAnillos(lon * 100, lat * 100, cubre) ? "A" : "";
        }

        var lugares = new (string Nombre, double Lon, double Lat, string Zona)[]
        {
            ("Acapulco", -99.88, 16.85, "D"), ("Colima", -103.72, 19.24, "D"), ("Oaxaca", -96.72, 17.06, "D"), ("Ciudad de México", -99.13, 19.43, "C"),
            ("Puebla", -98.2, 19.04, "C"), ("Guadalajara", -103.35, 20.67, "C"), ("Tuxtla Gutiérrez", -93.12, 16.75, "C"), ("Querétaro", -100.39, 20.59, "B"),
            ("Chihuahua", -106.07, 28.63, "B"), ("Villahermosa", -92.93, 17.99, "B"), ("Monterrey", -100.31, 25.67, "A"), ("Mérida", -89.62, 20.97, "A"),
            ("Zacatecas", -102.58, 22.77, "A"),
        };
        var mal = lugares.Where(l => Zona(l.Lon, l.Lat) != l.Zona).Select(l => $"{l.Nombre}: {Zona(l.Lon, l.Lat)} (figura {l.Zona})").ToList();
        Check($"Mapa: {lugares.Length} lugares conocidos caen en la zona de la figura 1.2 (Acapulco y Colima D, CDMX C, Querétaro B, Monterrey y Mérida A...)", mal.Count == 0, string.Join("; ", mal));
    }

    private static (double X1, double Y1, double X2, double Y2) Caja(double[] r)
    {
        double x1 = double.MaxValue, y1 = double.MaxValue, x2 = double.MinValue, y2 = double.MinValue;

        for (var i = 0; i < r.Length; i += 2)
        {
            x1 = Math.Min(x1, r[i]);
            x2 = Math.Max(x2, r[i]);
            y1 = Math.Min(y1, r[i + 1]);
            y2 = Math.Max(y2, r[i + 1]);
        }

        return (x1, y1, x2, y2);
    }

    /// <summary>Cada zona contra el fondo y las vecinas entre si (en su color, el que se ve cuando es la de la hoja, y en el tenue).</summary>
    private static bool Contrastan(IReadOnlyDictionary<string, string> c, string fondo)
    {
        static (double R, double G, double B) Rgb(string h) => (Convert.ToInt32(h[1..3], 16) / 255.0, Convert.ToInt32(h[3..5], 16) / 255.0, Convert.ToInt32(h[5..7], 16) / 255.0);
        static double Dist(string a, string b) { var (r1, g1, b1) = Rgb(a); var (r2, g2, b2) = Rgb(b); return Math.Sqrt(Math.Pow(r1 - r2, 2) + Math.Pow(g1 - g2, 2) + Math.Pow(b1 - b2, 2)); }
        var zonas = new[] { "A", "B", "C", "D" };
        return zonas.All(z => Dist(c[z], fondo) > 0.25 && Dist(c[z], c[z + "t"]) > 0.15)
               && zonas.Zip(zonas.Skip(1)).All(p => Dist(c[p.First], c[p.Second]) > 0.15 && Dist(c[p.First + "t"], c[p.Second + "t"]) > 0.05);
    }

    // ---------------------------------------------------------------- el script, con node

    private static string? Node()
    {
        if (Environment.GetEnvironmentVariable("NODE") is { Length: > 0 } n && File.Exists(n))
        {
            return n;
        }

        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var nombre in new[] { "node", "node.exe" })
            {
                var p = Path.Combine(d, nombre);

                if (File.Exists(p))
                {
                    return p;
                }
            }
        }

        return null;
    }

    private static void ElScript(string arnes, string paginaER, string valoresConD, string paginaEPR, SismoApp s)
    {
        if (Node() is not { } node || !File.Exists(arnes))
        {
            Console.WriteLine("        (sin node en el PATH: el script del recuadro no se prueba aquí)");
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), "prueba-memorias-sismo");
        Directory.CreateDirectory(dir);
        var er = Path.Combine(dir, "er.html");
        var epr = Path.Combine(dir, "epr.html");
        var vd = Path.Combine(dir, "valores-d.json");
        File.WriteAllText(er, paginaER, new UTF8Encoding(false));
        File.WriteAllText(epr, paginaEPR, new UTF8Encoding(false));
        File.WriteAllText(vd, valoresConD, new UTF8Encoding(false));
        var inicio = new ProcessStartInfo(node) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        inicio.ArgumentList.Add(arnes);
        inicio.ArgumentList.Add(er);
        inicio.ArgumentList.Add(vd);
        inicio.ArgumentList.Add(epr);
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
            Check("node: el script del recuadro corre", false, (salida.Result + " " + errores.Result).Trim());
            return;
        }

        string Envios(JsonElement e) => e.GetRawText();
        Check("node: la página de ER carga sus scripts sin errores, con el recuadro y window.cadlink envuelto por el suyo",
            r.GetProperty("errores").GetArrayLength() == 0 && r.GetProperty("api").GetBoolean() && r.GetProperty("envuelta").GetBoolean(), r.GetProperty("errores").GetRawText());
        Check("node: el mapa tiene los 32 estados, las 4 zonas, el contorno de la de la hoja (C) y su leyenda con C oprimida",
            r.GetProperty("estados").GetInt32() == 32 && r.GetProperty("zonas").GetInt32() == 4 && r.GetProperty("lineas").GetInt32() == 2
            && r.GetProperty("leyenda").GetString() == "C" && r.GetProperty("colorC").GetString() == SismoHtml.Colores(false)["C"]
            && r.GetProperty("colorD").GetString() == SismoHtml.Colores(false)["Dt"], r.GetRawText().Length > 600 ? r.GetRawText()[..600] : r.GetRawText());
        Check("node: la zona y el estado de un punto (Acapulco: Guerrero, D; Monterrey: Nuevo León, A; el mar: nada)",
            r.GetProperty("acapulco").GetString() == "D" && r.GetProperty("edoAcapulco").GetString() == "Guerrero" && r.GetProperty("monterrey").GetString() == "A"
            && r.GetProperty("mar").ValueKind == JsonValueKind.Null, $"{r.GetProperty("acapulco")} {r.GetProperty("edoAcapulco")} {r.GetProperty("monterrey")} {r.GetProperty("mar")}");
        Check("node: con el ratón encima dice el estado y su zona («Guerrero · zona D (Muy alta)», y qué parte del estado es de cada zona)",
            r.GetProperty("globo").GetString()!.StartsWith("Guerrero · zona D (Muy alta)", StringComparison.Ordinal) && r.GetProperty("globo").GetString()!.Contains("D 74 %", StringComparison.Ordinal),
            r.GetProperty("globo").GetString() ?? "");
        // Ronda 15: con PRODISIS incluido, pulsar el mapa de ER toma el sitio para «Calcular con PRODISIS» (la zona sale de la a0r, tabla 1.3)
        // en lugar de escribir en C5 la zona aproximada de la figura; la zona se sigue escribiendo con la leyenda (abajo) y con «Usar …».
        Check("node: pulsar Acapulco en el mapa de ER toma su longitud y su latitud (−99.880, 16.850) para «Calcular con PRODISIS», sin escribir la zona; otro punto las cambia; el punto queda marcado",
            Envios(r.GetProperty("alPulsar")) == "[]" && r.GetProperty("alPulsarSitio").GetRawText() == "[\"-99.880\",\"16.850\"]"
            && r.GetProperty("alPulsarOtro").GetRawText() == "[\"-100.310\",\"25.670\"]" && !r.GetProperty("calculando").GetBoolean() && r.GetProperty("marca").GetBoolean(),
            Envios(r.GetProperty("alPulsar")) + " " + r.GetProperty("alPulsarSitio").GetRawText() + " " + r.GetProperty("alPulsarOtro").GetRawText());
        Check("node: con el estado que manda CadLink (zona D), la leyenda, el color y el contorno pasan a D, la curva Sa se mueve y el recuadro se libera; la celda de la página también cambia",
            r.GetProperty("trasD").GetProperty("leyenda").GetString() == "D" && r.GetProperty("trasD").GetProperty("colorD").GetString() == SismoHtml.Colores(false)["D"]
            && r.GetProperty("trasD").GetProperty("curvaCambio").GetBoolean() && !r.GetProperty("trasD").GetProperty("calculando").GetBoolean()
            && r.GetProperty("trasD").GetProperty("celda").GetString() == "D", r.GetProperty("trasD").GetRawText());
        Check("node: pulsar la zona B de la leyenda manda C5 = B; la a0r de la ficha manda V8 ({f: 8, c: 22}); el terreno II manda C6",
            Envios(r.GetProperty("leyendaB")) == "[{\"f\":5,\"c\":3,\"v\":\"B\"}]" && Envios(r.GetProperty("a0r")) == "[{\"f\":8,\"c\":22,\"v\":\"150\"}]"
            && Envios(r.GetProperty("terreno")) == "[{\"f\":6,\"c\":3,\"v\":\"II\"}]", $"{Envios(r.GetProperty("leyendaB"))} {Envios(r.GetProperty("a0r"))} {Envios(r.GetProperty("terreno"))}");

        var i085 = s.Curva.T.Select((t, i) => (t, i)).MinBy(x => Math.Abs(x.t - 0.85)).i;
        var saEsperado = s.Curva.Series["sa (g)"][i085]!.Value.ToString("F3", Inv);
        Check($"node: el cursor en T = 0.85 s lee el renglón {s.Curva.PrimeraFila + i085} de la tabla con la zona D que mandó CadLink (Sa = {saEsperado} g, ax, ay, Q', R)",
            r.GetProperty("cursor").GetString()!.Contains("T = 0.85 s", StringComparison.Ordinal) && r.GetProperty("cursor").GetString()!.Contains("Sa = " + saEsperado + " g", StringComparison.Ordinal)
            && r.GetProperty("cursor").GetString()!.Contains("renglón " + (s.Curva.PrimeraFila + i085).ToString(Inv), StringComparison.Ordinal), r.GetProperty("cursor").GetString() ?? "");
        Check("node: la gráfica marca Ta, Tb y Tc y los periodos Te0X y Te0Y sobre su curva; el rango 0–10 s la extiende",
            r.GetProperty("tt").GetInt32() == 3 && r.GetProperty("periodos").GetInt32() == 2 && r.GetProperty("rango10").GetBoolean(), r.GetProperty("tt") + " " + r.GetProperty("periodos"));
        // Desde la ronda 10 los parametros salen en la hoja con su nota y su «¿de dónde sale?» (FormularioDeEspectro, [25]): la ficha ya no los repite.
        Check("node: la ficha trae solo el sitio, sin los grupos de parámetros (salen abajo, en la hoja) y lo dice",
            r.GetProperty("dd").GetString() == "sin-grupos" && r.GetProperty("formula").GetBoolean(), r.GetProperty("dd").GetString() ?? "");
        Check("node: sin la tira de los pasos (1 Tipo de estructura … 7 Segundo orden: el menú de la izquierda ya lleva las hojas); la gráfica, fuera del recuadro, en el apartado de los coeficientes y dibujada por el mismo script",
            r.GetProperty("sinPasos").GetBoolean() && r.GetProperty("graficaAparte").GetBoolean());
        Check("node: acercar, alejar y «País» cambian la vista del mapa y la regresan",
            r.GetProperty("zoom").GetString() == "acerca-regresa");
        Check("node: en EPR la página carga, pulsar el mapa no escribe nada (con PRODISIS toma la longitud y la latitud; a mano dice que la zona se escoge en ESPECTRO (ER)); su botón lleva a esa hoja",
            r.GetProperty("epr").GetProperty("errores").GetArrayLength() == 0 && Envios(r.GetProperty("epr").GetProperty("alPulsar")) == "[]"
            && (RespuestaEnRocaDeHoja.ConProdisis ? r.GetProperty("epr").GetProperty("sitio").GetString() == "-99.880;16.850"
                : r.GetProperty("epr").GetProperty("aviso").GetString()!.Contains(HojaER, StringComparison.Ordinal))
            && Envios(r.GetProperty("epr").GetProperty("ir")) == "[{\"hoja\":\"" + HojaER + "\"}]", r.GetProperty("epr").GetRawText());
    }

    // ---------------------------------------------------------------- las paginas de ejemplo (para verlas en el navegador)

    public static int Demo(string hojas, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var ruta = Path.Combine(hojas, LibroSismo);
        var calc = LibroCalculo.Abrir(ruta);
        var formato = LibroConFormato.Abrir(ruta);
        var visibles = formato.Hojas.Where(h => !h.Oculta).Select(h => h.Nombre).ToList();

        foreach (var hoja in new[] { HojaER, HojaEPR })
        {
            var app = AppDeHoja.Armar(calc, formato, hoja, LibroSismo);

            foreach (var oscuro in new[] { false, true })
            {
                var nombre = (hoja.Contains("EPR", StringComparison.Ordinal) ? "epr" : "er") + (oscuro ? "-oscuro" : "-claro") + ".html";
                File.WriteAllText(Path.Combine(carpeta, nombre), GeneradorApp.Html(app, "1. ANALISIS SISMICO DINAMICO", visibles, oscuro,
                    entrada: CadLink.Memorias.Proyecto.CatalogoMemoria.Buscar("regularidad")), new UTF8Encoding(false));
                Console.WriteLine(Path.Combine(carpeta, nombre));
            }
        }

        return 0;
    }
}
