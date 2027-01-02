using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Diseno.Concreto.Losas;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Macros;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL APARTADO DE LOS TABLEROS LEIDOS DE ETABS O SAP2000 EN LA VISTA DE LA HOJA (RONDA 27)
//
//  Arriba de la hoja LOSA EN DOS DIRECCIONES (y de la RESUMEN de la losa nervada), en su propio apartado:
//    - lo leído (de qué programa, modelo y cuándo) y los botones «Leer de ETABS» y «Leer de SAP2000» (clase «macro»: los
//      corre CadLink con CadLinkLosas.bas, con el modo ETABS 21 / ETABS 22+ de la App);
//    - 1. QUÉ TABLEROS: todos, los de un piso o los que se marquen (en la tabla o pulsando la planta); juntar los iguales y
//      partir las áreas grandes por sus trabes y muros;
//    - 2. LAS CARGAS: cada patrón con lo que es (CM, CV máx, CV media, CV instantánea, peso propio o nada), cada Shell Uniform
//      Load Set de ETABS con su contenido y si va por sus patrones o por un sistema del análisis de cargas de la memoria
//      (SistemasDeCargas, con el contrato de sus nombres), y el papel de cada propiedad de área (maciza, nervada o no);
//    - 3. LOS PARÁMETROS de todos los tableros (f'c, fy, recubrimiento, varillas, apoyos, caso I o II, αfm, γ, grupo y el
//      espesor; en la nervada, columnas, nervaduras, zona maciza, casetón y varillas);
//    - LA PLANTA de cada piso con los tableros numerados y pintados por su estado;
//    - LA TABLA: un renglón por tablero (D/C, estado, armado) y, al abrirlo, sus revisiones, sus avisos y lo que se le puede
//      cambiar solo a él (espesor, cargas, f'c, recubrimiento y cada borde).
//  Ronda 28: en «3. Parámetros», «Comparar con los momentos del modelo» (la combinación CADLINK_LOSAS de la macro; por omisión sí) y
//  «Correr el análisis» si el modelo no tiene resultados (por omisión no: correrlo bloquea el modelo); arriba, cuántas losas no se
//  diseñaron (escaleras, losacero) y por qué, y qué pasó con los momentos del modelo; en la planta, las escaleras rayadas; al abrir un
//  renglón, la comparación de momentos (tabla 3.4.2.1 | modelo | diseño).
//  Todo lo cambiado va en un solo dato de CadLink (AjustesDeLosas, renglón 0, columna 16): la página lo manda y CadLink vuelve a
//  diseñar todos los tableros y rehace la página. Los renglones abiertos se recuerdan (localStorage).
// ============================================================================

internal static class LosasHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string N(double v, string f = "0.##") => (Math.Abs(v) < 1e-12 ? 0 : v).ToString(f, Inv);

    private static string N(double? v, string f = "0.##") => v is double d ? N(d, f) : string.Empty;

    public static string Css(bool oscuro)
    {
        var borde = oscuro ? "#3a3f47" : "#d5d9df";
        var fondo = oscuro ? "#23272e" : "#f7f8fa";
        return ".ls{font-size:13px}.ls .ls-cabeza{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:0 0 8px}.ls .ls-estado{flex:1 1 360px;margin:0}"
               + ".ls .ls-aviso{border-left:3px solid #c48c0a;padding:4px 8px;margin:4px 0;background:" + (oscuro ? "#3a3220" : "#fff7e0") + "}"
               + ".ls details.ls-sec{border:1px solid " + borde + ";border-radius:6px;margin:6px 0;padding:4px 8px;background:" + fondo + "}"
               + ".ls details.ls-sec>summary{cursor:pointer;font-weight:600;padding:3px 0}"
               + ".ls .ls-rejilla{display:grid;grid-template-columns:repeat(auto-fill,minmax(210px,1fr));gap:6px 14px;margin:6px 0}"
               + ".ls .ls-rejilla label{display:flex;justify-content:space-between;gap:6px;align-items:center}.ls input.ls-n{width:72px}.ls input.ls-l{width:96px}"
               + ".ls table{border-collapse:collapse;width:100%;margin:6px 0}.ls th,.ls td{border:1px solid " + borde + ";padding:3px 5px;vertical-align:top}"
               + ".ls th{background:" + (oscuro ? "#2c3139" : "#e6e9ee") + ";font-weight:600;text-align:left}"
               + ".ls tr.ls-no td.ls-est{color:#c62828;font-weight:700}.ls tr.ls-si td.ls-est{color:#2e7d32;font-weight:700}.ls tr.ls-fl td.ls-est{color:#c48c0a;font-weight:700}"
               + ".ls tr.ls-fuera{opacity:.55}.ls tr.ls-det{display:none}.ls tr.ls-det.abierto{display:table-row}.ls button.ls-abrir{min-width:24px}"
               + ".ls .ls-plantas{display:flex;flex-wrap:wrap;gap:10px}.ls .ls-planta{border:1px solid " + borde + ";border-radius:6px;padding:4px;background:" + (oscuro ? "#1d2026" : "#fff") + "}"
               + ".ls .ls-planta svg rect.t{cursor:pointer}.ls .ls-planta svg text{pointer-events:none;font-family:Segoe UI,Arial,sans-serif}"
               + ".ls .ls-nota{color:" + (oscuro ? "#9aa3ad" : "#5b6470") + ";margin:4px 0}.ls ul.ls-rev{margin:2px 0 4px 16px;padding:0}.ls ul.ls-rev li.no{color:#c62828}";
    }

    /// <summary>El apartado completo.</summary>
    public static string Bloque(LosasApp app)
    {
        var sb = new StringBuilder(64 * 1024);
        sb.Append("<div class=\"ls\" id=\"ls\">");
        sb.Append("<input type=\"hidden\" class=\"dato\" id=\"ls-ajustes\" data-f=\"0\" data-c=\"").Append(AjustesDeLosas.Columna.ToString(Inv)).Append("\" value=\"")
          .Append(H(app.AjustesJson)).Append("\">");
        Cabeza(sb, app);

        if (app.Leidas is not null)
        {
            Seleccion(sb, app);
            Cargas(sb, app);
            Parametros(sb, app);
            Plantas(sb, app);
            Tabla(sb, app);
        }

        sb.Append("</div>");
        return sb.ToString();
    }

    private static void Cabeza(StringBuilder sb, LosasApp app)
    {
        var l = app.Leidas;
        var sistema = app.Nervada ? "losa nervada o reticular" : "losa maciza";
        sb.Append("<div class=\"ls-cabeza\"><p class=\"ls-estado\">");

        if (l is null)
        {
            sb.Append(H($"Diseña de una vez los tableros de {sistema} de tu modelo: abre el modelo en ETABS o en SAP2000 y pulsa un botón. CadLink lee las losas con su piso, "
                        + "su espesor, sus cargas (los patrones y, en ETABS, los Shell Uniform Load Sets) y las trabes y muros que las apoyan; tú escoges los tableros y cambias lo que haga falta. "
                        + "La hoja de abajo sigue siendo la de un tablero (con su hoja FLECHAS)."));
        }
        else
        {
            var elegidos = app.Elegidos.ToList();
            var no = elegidos.Count(t => !t.Cumple);
            sb.Append(H($"Leído de {l.ProgramaYVersion}" + (l.ArchivoCorto.Length > 0 ? $" («{l.ArchivoCorto}»)" : string.Empty) + (l.Leido.Length > 0 ? " el " + l.Leido.Replace('T', ' ') : string.Empty)
                        + $": {app.Tableros.Count} tableros de {sistema} en {app.Pisos.Count} {(app.Pisos.Count == 1 ? "piso" : "pisos")}; se diseñan {elegidos.Count}: "
                        + $"{elegidos.Count - no} cumplen y {no} no cumplen" + (app.Excluidas.Count > 0 ? $"; {app.Excluidas.Count} {(app.Excluidas.Count == 1 ? "losa no se diseña" : "losas no se diseñan")} (escaleras o losacero: ver abajo)" : string.Empty) + (elegidos.Any(t => t.RequiereFlecha) ? $"; {elegidos.Count(t => t.RequiereFlecha)} piden revisar la flecha" + (app.Nervada ? " (espesor menor que el de la tabla 6.7.3.1.1)" : " (hoja FLECHAS)") : string.Empty) + "."));
        }

        sb.Append("</p>");

        foreach (var (macro, programa) in new[] { (MacrosDeCadLink.LeerLosasEtabs, "ETABS"), (MacrosDeCadLink.LeerLosasSap2000, "SAP2000") })
        {
            sb.Append("<button type=\"button\" class=\"macro ls-leer\" data-m=\"").Append(H(macro)).Append("\" title=\"")
              .Append(H($"Lee de {programa} (el modelo abierto) las losas, sus propiedades, sus cargas y sus apoyos; lo guarda en tu copia del libro, no en la hoja. Usa el modo de conexión de la barra de arriba (ETABS 21 / ETABS 22+)."))
              .Append("\">▶ ").Append(l is null ? "Leer de " : "Volver a leer de ").Append(programa).Append("</button>");
        }

        sb.Append("</div>");

        foreach (var a in app.Avisos)
        {
            sb.Append("<p class=\"ls-aviso\">").Append(H(a)).Append("</p>");
        }
    }

    private static void Seleccion(StringBuilder sb, LosasApp app)
    {
        var a = app.Ajustes;
        sb.Append("<details class=\"ls-sec\" open><summary>1. Qué tableros se diseñan</summary><div class=\"ls-rejilla\">");
        sb.Append("<label>Tableros <select data-ls=\"modo\">");

        foreach (var (v, t) in new[] { ("todos", "todos"), ("piso", "los de un piso"), ("lista", "los que marque") })
        {
            sb.Append("<option value=\"").Append(v).Append('"').Append(a.Seleccion.Modo == v ? " selected" : string.Empty).Append('>').Append(H(t)).Append("</option>");
        }

        sb.Append("</select></label><label>Piso <select data-ls=\"piso\">");

        foreach (var p in app.Pisos)
        {
            sb.Append("<option").Append(p == a.Seleccion.Piso ? " selected" : string.Empty).Append('>').Append(H(p)).Append("</option>");
        }

        sb.Append("</select></label>");
        sb.Append("<label>Juntar los iguales <input type=\"checkbox\" data-ls=\"agrupar\"").Append(a.Agrupar ? " checked" : string.Empty).Append("></label>");
        sb.Append("<label title=\"Un área que cubre varios tableros se parte por las trabes y los muros que la cruzan de lado a lado\">Partir por trabes y muros <input type=\"checkbox\" data-ls=\"partir\"")
          .Append(a.Partir ? " checked" : string.Empty).Append("></label>");
        sb.Append("</div><p class=\"ls-nota\">Marca o desmarca tableros en la tabla o pulsándolos en la planta: la selección pasa a «los que marque».</p></details>");
    }

    private static void Cargas(StringBuilder sb, LosasApp app)
    {
        sb.Append("<details class=\"ls-sec\"><summary>2. Cargas: patrones, Shell Uniform Load Sets y análisis de cargas</summary>");
        sb.Append("<p class=\"ls-nota\">Cargas sin factorizar, kg/m². El peso propio no se suma: CadLink lo calcula con h·γ (el multiplicador de peso propio de ETABS no es una carga de la losa). ")
          .Append("Combinación de diseño 1.3 CM + 1.5 CV máx (grupo B) o 1.5 CM + 1.7 CV máx (grupo A), NTC-Criterios.</p>");

        var patrones = app.Mapeo.Where(m => m.Clave.StartsWith("patron:", StringComparison.Ordinal)).ToList();

        if (patrones.Count > 0)
        {
            sb.Append("<table><tr><th>Patrón</th><th>Qué es en el modelo</th><th>Cuenta como</th></tr>");

            foreach (var m in patrones)
            {
                sb.Append("<tr><td>").Append(H(m.Nombre)).Append("</td><td>").Append(H(m.Descripcion)).Append("</td><td><select data-map=\"").Append(H(m.Clave)).Append("\">");

                foreach (var (c, t) in LosasEnLaVista.CategoriasDeCarga)
                {
                    sb.Append("<option value=\"").Append(c).Append('"').Append(m.Escogido == c ? " selected" : string.Empty).Append('>').Append(H(t + (c == m.PorOmision ? " *" : string.Empty))).Append("</option>");
                }

                sb.Append("</select></td></tr>");
            }

            sb.Append("</table>");
        }

        var sets = app.Mapeo.Where(m => m.Clave.StartsWith("set:", StringComparison.Ordinal)).ToList();

        if (sets.Count > 0)
        {
            sb.Append("<table><tr><th>Shell Uniform Load Set</th><th>Lo que trae en ETABS</th><th>Se toma</th></tr>");

            foreach (var m in sets)
            {
                sb.Append("<tr><td>").Append(H(m.Nombre)).Append("</td><td>").Append(H(m.Descripcion)).Append("</td><td><select data-map=\"").Append(H(m.Clave)).Append("\">")
                  .Append("<option value=\"\"").Append(m.Escogido.Length == 0 ? " selected" : string.Empty).Append(">por sus patrones</option>");

                foreach (var s in app.Sistemas)
                {
                    var v = "sistema:" + s.Nombre;
                    sb.Append("<option value=\"").Append(H(v)).Append('"').Append(m.Escogido == v ? " selected" : string.Empty).Append('>')
                      .Append(H($"sistema {s.Nombre} (CM {N(s.CM, "0")}, CV {N(s.CVMax, "0")})" + (v == m.PorOmision ? " *" : string.Empty))).Append("</option>");
                }

                sb.Append("</select></td></tr>");
            }

            sb.Append("</table>");
        }

        sb.Append("<p class=\"ls-nota\">");

        if (app.Sistemas.Count > 0)
        {
            sb.Append(H("Análisis de cargas de la memoria: " + string.Join("; ", app.Sistemas.Select(s => $"{s.Nombre} ({s.Libro}): CM {N(s.CM, "0")}, CV máx {N(s.CVMax, "0")}, CV media {N(s.CVMed, "0")}, CV inst. {N(s.CVInst, "0")}")) + ". "));
        }

        sb.Append(H("Un libro de análisis de cargas de la memoria que dé los nombres CM_<SISTEMA>, CVMAX_<SISTEMA>, CVMED_<SISTEMA> y CVINST_<SISTEMA> (kg/m²) aparece aquí para tomar sus valores; "
                    + "si el Shell Uniform Load Set se llama como el sistema, se propone solo. * = lo que propone CadLink.")).Append("</p>");

        // Las propiedades de área con su papel.
        sb.Append("<table><tr><th>Propiedad de área</th><th>Tipo en el modelo</th><th>Espesor (cm)</th><th>Se diseña como</th></tr>");

        foreach (var p in app.Propiedades)
        {
            sb.Append("<tr><td>").Append(H(p.Nombre)).Append("</td><td>").Append(H(p.Tipo)).Append("</td><td>").Append(N(p.EspesorCm, "0.#")).Append("</td><td><select data-map=\"")
              .Append(H("prop:" + p.Nombre)).Append("\">");

            foreach (var (v, t) in new[] { (LosasEnLaVista.PapelMaciza, "losa maciza"), (LosasEnLaVista.PapelNervada, "losa nervada"), (LosasEnLaVista.PapelNinguno, "no se diseña aquí") })
            {
                sb.Append("<option value=\"").Append(v).Append('"').Append(p.Papel == v ? " selected" : string.Empty).Append('>').Append(H(t)).Append("</option>");
            }

            sb.Append("</select></td></tr>");
        }

        sb.Append("</table></details>");
    }

    private static void Campo(StringBuilder sb, string etiqueta, string clave, double? valor, string placeholder, string atributo = "data-lg", string? extra = null)
    {
        sb.Append("<label>").Append(H(etiqueta)).Append(" <input class=\"ls-n\" data-tipo=\"n\" ").Append(atributo).Append("=\"").Append(clave).Append('"').Append(extra ?? string.Empty)
          .Append(" value=\"").Append(N(valor)).Append("\" placeholder=\"").Append(H(placeholder)).Append("\"></label>");
    }

    private static void Parametros(StringBuilder sb, LosasApp app)
    {
        var g = app.Ajustes.Lote;
        sb.Append("<details class=\"ls-sec\"><summary>3. Parámetros de todos los tableros</summary><div class=\"ls-rejilla\">");
        Campo(sb, "f'c (kg/cm²)", "fc", g.Fc, "del modelo o 250");
        Campo(sb, "fy (kg/cm²)", "fy", g.Fy, "4200");
        Campo(sb, "Recubrimiento libre (cm)", "rec", g.Recubrimiento, "2");
        Campo(sb, "Espesor para todos (cm)", "h", g.Espesor, "el del modelo");
        Campo(sb, "γ del concreto (kg/m³)", "gamma", g.PesoDelConcreto, "2400");
        sb.Append("<label>Grupo (NTC-Criterios) <select data-lg=\"grupo\"><option value=\"\">B (1.3 / 1.5)</option><option value=\"A\"")
          .Append(string.Equals(g.Grupo, "A", StringComparison.OrdinalIgnoreCase) ? " selected" : string.Empty).Append(">A (1.5 / 1.7)</option></select></label>");

        if (!app.Nervada)
        {
            sb.Append("<label>Varillas (#) <input class=\"ls-l\" data-tipo=\"lista\" data-lg=\"var\" value=\"").Append(H(string.Join(" ", g.Varillas ?? new List<double>())))
              .Append("\" placeholder=\"3 4 5\"></label>");
            Campo(sb, "Ancho de apoyos (cm)", "b", g.AnchoDeApoyos, "15");
            sb.Append("<label>Colado con sus apoyos <select data-lg=\"mono\" data-tipo=\"b\"><option value=\"\">monolítico (caso I)</option><option value=\"false\"")
              .Append(g.Monolitico == false ? " selected" : string.Empty).Append(">no monolítico (caso II)</option></select></label>");
            Campo(sb, "αfm (tabla 6.7.3.1.2)", "afm", g.AlfaFm, "2.5");
        }
        else
        {
            Campo(sb, "Columna c1 (cm)", "c1", g.C1, "40");
            Campo(sb, "Columna c2 (cm)", "c2", g.C2, "40");
            sb.Append("<label>Vigas de borde <select data-lg=\"vigas\" data-tipo=\"b\"><option value=\"\">no</option><option value=\"true\"")
              .Append(g.VigasDeBorde == true ? " selected" : string.Empty).Append(">sí (αf ≥ 0.8)</option></select></label>");
            Campo(sb, "Nervadura de eje (cm)", "bwEje", g.AnchoNervaduraEje, "25");
            Campo(sb, "Nervadura adyacente (cm)", "bwAdy", g.AnchoNervaduraAdyacente, "20");
            Campo(sb, "Zona maciza desde el paño (cm)", "e", g.ZonaMaciza, "2.5h");
            Campo(sb, "Casetón perdido (kg/m²)", "wcas", g.PesoCaseton, "0");
            Campo(sb, "Malla del firme (cm²/m)", "malla", g.MallaDelFirme, "1.23");
            Campo(sb, "Varilla inferior X (#)", "vix", g.VarillaInferiorX, "5");
            Campo(sb, "Varilla inferior Y (#)", "viy", g.VarillaInferiorY, "5");
            Campo(sb, "Varilla superior X (#)", "vsx", g.VarillaSuperiorX, "5");
            Campo(sb, "Varilla superior Y (#)", "vsy", g.VarillaSuperiorY, "5");
            Campo(sb, "Varillas por nervadura", "n", g.VarillasPorNervadura, "las necesarias");
        }

        if (!app.Nervada)
        {
            var a = app.Ajustes;
            sb.Append("<label title=\"Con la combinación CADLINK_LOSAS (1.3 CM + 1.5 CV máx, grupo B; 1.5 CM + 1.7 CV máx, grupo A) que la lectura arma en el modelo: en cada lugar se diseña con el mayor de los coeficientes y el modelo\">Comparar con los momentos del modelo <input type=\"checkbox\" data-ls=\"modelo\"")
              .Append(a.MomentosDelModelo ? " checked" : string.Empty).Append("></label>");
            sb.Append("<label title=\"Solo si el modelo no tiene resultados. Correr el análisis cambia el modelo (lo bloquea) y puede tardar; por omisión no se corre: CadLink avisa y usa solo los coeficientes\">Correr el análisis en ETABS / SAP2000 al leer <input type=\"checkbox\" data-ls=\"correr\"")
              .Append(a.CorrerAnalisis ? " checked" : string.Empty).Append("></label>");
        }

        sb.Append("</div><p class=\"ls-nota\">Vacío = lo del modelo o lo de siempre. Lo de un tablero se cambia al abrir su renglón.")
          .Append(app.Nervada ? string.Empty : " Los momentos del modelo se leen al pulsar «Leer de ETABS / SAP2000»: si cambias qué es CM o CV o el grupo, vuelve a leer para rehacer la combinación.")
          .Append("</p></details>");
    }

    private static void Plantas(StringBuilder sb, LosasApp app)
    {
        sb.Append("<div class=\"ls-plantas\">");

        foreach (var piso in app.Pisos)
        {
            var ts = app.Tableros.Where(t => t.Planta.Piso == piso).ToList();

            if (ts.Count == 0)
            {
                continue;
            }

            var fuera = app.Excluidas.Where(x => x.Piso == piso).ToList();
            var (x0, y0, x1, y1) = (Math.Min(ts.Min(t => t.Planta.X0), fuera.Select(x => x.X0).DefaultIfEmpty(double.MaxValue).Min()),
                Math.Min(ts.Min(t => t.Planta.Y0), fuera.Select(x => x.Y0).DefaultIfEmpty(double.MaxValue).Min()),
                Math.Max(ts.Max(t => t.Planta.X1), fuera.Select(x => x.X1).DefaultIfEmpty(double.MinValue).Max()),
                Math.Max(ts.Max(t => t.Planta.Y1), fuera.Select(x => x.Y1).DefaultIfEmpty(double.MinValue).Max()));
            var k = Math.Min(420 / Math.Max(x1 - x0, 0.1), 300 / Math.Max(y1 - y0, 0.1));
            var w = ((x1 - x0) * k) + 20;
            var h = ((y1 - y0) * k) + 20;
            sb.Append("<div class=\"ls-planta\"><div><b>").Append(H(piso)).Append("</b></div><svg width=\"").Append(N(w, "0")).Append("\" height=\"").Append(N(h, "0")).Append("\" viewBox=\"0 0 ")
              .Append(N(w, "0")).Append(' ').Append(N(h, "0")).Append("\">");

            // Ronda 28: las que no se diseñan (escaleras, losacero), en gris rayado.
            foreach (var x in fuera)
            {
                var (rx, ry) = (10 + ((x.X0 - x0) * k), 10 + ((y1 - x.Y1) * k));
                sb.Append("<rect class=\"fuera\" x=\"").Append(N(rx, "0.#")).Append("\" y=\"").Append(N(ry, "0.#")).Append("\" width=\"").Append(N((x.X1 - x.X0) * k, "0.#"))
                  .Append("\" height=\"").Append(N((x.Y1 - x.Y0) * k, "0.#")).Append("\" fill=\"#eceef0\" stroke=\"#969aa0\" stroke-dasharray=\"4 3\"><title>")
                  .Append(H($"Área {x.Area} ({x.Propiedad}): no se diseña, {x.Motivo}")).Append("</title></rect>")
                  .Append("<text x=\"").Append(N(rx + ((x.X1 - x.X0) * k / 2), "0.#")).Append("\" y=\"").Append(N(ry + ((x.Y1 - x.Y0) * k / 2) + 4, "0.#"))
                  .Append("\" text-anchor=\"middle\" font-size=\"9\" fill=\"#6b7078\">").Append(x.Motivo.StartsWith("losacero", StringComparison.Ordinal) ? "LOSACERO" : "ESCALERA").Append("</text>");
            }

            foreach (var t in ts)
            {
                var (rel, bor) = DibujoDeLosas.Colores(t);
                var p = t.Planta;
                var (rx, ry) = (10 + ((p.X0 - x0) * k), 10 + ((y1 - p.Y1) * k));
                sb.Append("<rect class=\"t\" data-k=\"").Append(H(t.Clave)).Append("\" x=\"").Append(N(rx, "0.#")).Append("\" y=\"").Append(N(ry, "0.#")).Append("\" width=\"")
                  .Append(N(p.LadoX * k, "0.#")).Append("\" height=\"").Append(N(p.LadoY * k, "0.#")).Append("\" fill=\"").Append(rel.Hex).Append("\" stroke=\"").Append(bor.Hex)
                  .Append("\" stroke-width=\"1.2\"><title>").Append(H($"{t.Nombre} · {p.LadoX:0.00} × {p.LadoY:0.00} m · {t.Estado} · D/C {t.DemandaCapacidad:0.00}")).Append("</title></rect>");
                sb.Append("<text x=\"").Append(N(rx + (p.LadoX * k / 2), "0.#")).Append("\" y=\"").Append(N(ry + (p.LadoY * k / 2) + 4, "0.#"))
                  .Append("\" text-anchor=\"middle\" font-size=\"").Append(N(Math.Clamp(Math.Min(p.LadoX, p.LadoY) * k / 3.5, 8, 14), "0")).Append("\" fill=\"").Append(bor.Hex).Append("\">")
                  .Append(H(t.Nombre)).Append("</text>");
            }

            sb.Append("</svg></div>");
        }

        sb.Append("</div>");
    }

    private static void Tabla(StringBuilder sb, LosasApp app)
    {
        if (app.Tableros.Count == 0)
        {
            return;
        }

        sb.Append("<table class=\"ls-tabla\"><tr><th></th><th>Diseñar</th><th>Tablero</th><th>Piso / área</th><th>").Append(app.Nervada ? "l1 × l2 (m)" : "a1 × a2 (m)")
          .Append("</th><th>h (cm)</th><th>Bordes</th><th>CM / CV máx (kg/m²)</th><th>Armado</th><th>D/C</th><th>Estado</th><th>Grupo</th></tr>");

        foreach (var t in app.Tableros)
        {
            var clase = !t.Elegido ? "ls-fuera" : !t.Cumple ? "ls-no" : t.RequiereFlecha ? "ls-fl" : "ls-si";
            var p = t.Planta;
            var (a1, a2) = t.Maciza is { } m ? (m.Tablero.ClaroCorto / 100, m.Tablero.ClaroLargo / 100) : t.DatosNervada is { } d ? (d.L1, d.L2) : (p.LadoX, p.LadoY);
            var bordes = string.Join(" ", Enum.GetValues<LadoEnPlanta>().Select(l => (l switch { LadoEnPlanta.Sur => "S", LadoEnPlanta.Norte => "N", LadoEnPlanta.Oeste => "O", _ => "E" })
                                                                                  + (t.Bordes[l].Discontinuo ? "·d" : "·c") + (t.Bordes[l].DelModelo ? string.Empty : "*")));
            sb.Append("<tr class=\"").Append(clase).Append("\"><td><button type=\"button\" class=\"ls-abrir\" data-abre=\"").Append(H(t.Clave)).Append("\" title=\"Ver las revisiones y cambiar este tablero\">+</button></td>")
              .Append("<td><input type=\"checkbox\" data-lst=\"").Append(H(t.Clave)).Append('"').Append(t.Elegido ? " checked" : string.Empty).Append("></td>")
              .Append("<td><b>").Append(H(t.Nombre)).Append("</b></td><td>").Append(H(p.Piso + " / " + string.Join(", ", p.Areas))).Append("</td><td>")
              .Append(N(a1, "0.00")).Append(" × ").Append(N(a2, "0.00")).Append("</td><td>").Append(N(t.Espesor, "0.#")).Append("</td><td title=\"c continuo, d discontinuo; * cambiado\">")
              .Append(H(bordes)).Append("</td><td>").Append(N(t.Cargas.CM, "0")).Append(" / ").Append(N(t.Cargas.CVMax, "0")).Append("</td><td>").Append(H(t.Armado)).Append("</td><td>")
              .Append(N(Math.Min(t.DemandaCapacidad, 99), "0.00")).Append("</td><td class=\"ls-est\">").Append(H(t.Estado + (t.RequiereFlecha ? "; revisar flecha" : string.Empty)))
              .Append("</td><td>").Append(H(t.Grupo + (t.Grupo.Length > 0 && !t.Tipico ? " (igual)" : string.Empty))).Append("</td></tr>");

            // El detalle: lo que se le puede cambiar, las revisiones y los avisos.
            var aj = app.Ajustes.Tableros.TryGetValue(t.Clave, out var x) ? x : new ParametrosDeLaVista();
            sb.Append("<tr class=\"ls-det\" data-det=\"").Append(H(t.Clave)).Append("\"><td></td><td colspan=\"11\"><div class=\"ls-rejilla\">");
            var attr = " data-lt=\"" + H(t.Clave) + "\"";
            Campo(sb, "Espesor (cm)", "h", aj.Espesor, N(t.Espesor, "0.#"), "data-k", attr);
            Campo(sb, "CM (kg/m²)", "cm", aj.CargaMuerta, N(t.Cargas.CM, "0.#"), "data-k", attr);
            Campo(sb, "CV máx (kg/m²)", "cv", aj.CargaViva, N(t.Cargas.CVMax, "0.#"), "data-k", attr);
            Campo(sb, "CV media (kg/m²)", "cvm", aj.CargaVivaMedia, N(t.Cargas.CVMed, "0.#"), "data-k", attr);
            Campo(sb, "f'c (kg/cm²)", "fc", aj.Fc, "del lote", "data-k", attr);
            Campo(sb, "Recubrimiento (cm)", "rec", aj.Recubrimiento, "del lote", "data-k", attr);

            foreach (var lado in Enum.GetValues<LadoEnPlanta>())
            {
                var actual = aj.Bordes is { } bb && bb.TryGetValue(lado.ToString(), out var v) ? v : string.Empty;
                var geo = t.Bordes[lado];
                sb.Append("<label>Borde ").Append(H(GeometriaDeTableros.Nombre(lado))).Append(" <select data-lb=\"").Append(H(t.Clave)).Append("\" data-lado=\"").Append(lado).Append("\">")
                  .Append("<option value=\"\"").Append(actual.Length == 0 ? " selected" : string.Empty).Append(">del modelo (").Append(geo.DelModelo ? (geo.Discontinuo ? "discontinuo" : "continuo") : "—").Append(")</option>")
                  .Append("<option value=\"c\"").Append(actual == "c" ? " selected" : string.Empty).Append(">continuo</option>")
                  .Append("<option value=\"d\"").Append(actual == "d" ? " selected" : string.Empty).Append(">discontinuo</option></select></label>");
            }

            sb.Append("</div>");

            if (t.Cargas.Detalle.Count > 0)
            {
                sb.Append("<p class=\"ls-nota\">Cargas: ").Append(H(string.Join("; ", t.Cargas.Detalle))).Append(".</p>");
            }

            foreach (var a in t.Avisos)
            {
                sb.Append("<p class=\"ls-aviso\">").Append(H(a)).Append("</p>");
            }

            // Ronda 28: la comparación de momentos.
            if (t.Comparacion.Count > 0)
            {
                var prog = app.Leidas?.Programa ?? "modelo";
                sb.Append("<table class=\"ls-comp\"><tr><th>Momento (kg·m/m)</th><th>Tabla 3.4.2.1</th><th>").Append(H(prog)).Append("</th><th>Diseño (el mayor)</th></tr>");

                foreach (var c in t.Comparacion)
                {
                    sb.Append("<tr><td>").Append(H(c.Lugar)).Append("</td><td>").Append(N(c.Tabla, "0")).Append("</td><td>").Append(c.Modelo is double mv ? N(mv, "0") : "—")
                      .Append("</td><td>").Append(c.GobiernaElModelo ? "<b>" : string.Empty).Append(N(c.Diseno, "0")).Append(c.GobiernaElModelo ? " (" + H(prog) + ")</b>" : string.Empty).Append("</td></tr>");
                }

                sb.Append("</table>");
            }

            sb.Append("<ul class=\"ls-rev\">");

            if (t.Maciza is { } mz)
            {
                foreach (var r in mz.Resultado.Revisiones)
                {
                    var flecha = r.Concepto.StartsWith("Flecha", StringComparison.Ordinal);
                    sb.Append("<li").Append(r.Cumple || flecha ? string.Empty : " class=\"no\"").Append('>').Append(H(r.Concepto + " (" + r.Clausula + "): D/C " + N(Math.Min(r.Indice, 99), "0.00")
                        + (flecha ? " — informativa: la flecha se revisa en la hoja FLECHAS" : r.Cumple ? " CUMPLE" : " NO CUMPLE") + (r.Nota.Length > 0 ? " · " + r.Nota : string.Empty))).Append("</li>");
                }

                foreach (var a in mz.Resultado.Avisos)
                {
                    sb.Append("<li>").Append(H(a)).Append("</li>");
                }
            }
            else if (t.Nervada is { } nv)
            {
                foreach (var r in nv.Revisiones)
                {
                    sb.Append("<li").Append(r.Cumple || r.Revisar ? string.Empty : " class=\"no\"").Append('>').Append(H($"{r.Hoja}: {r.Concepto} ({r.Referencia}): D/C {N(Math.Min(r.DC, 99), "0.00")} {r.Estado}")).Append("</li>");
                }
            }

            sb.Append("</ul></td></tr>");
        }

        sb.Append("</table>");
    }

    /// <summary>El script del apartado (va después del de la página: usa el manejador de los datos).</summary>
    public const string Script = @"<script>
(function(){
  var inp=document.getElementById('ls-ajustes'); if(!inp) return;
  var A; try{ A=JSON.parse(inp.value||'{}')||{}; }catch(e){ A={}; }
  A.g=A.g||{}; A.sel=A.sel||{modo:'todos'}; A.map=A.map||{}; A.t=A.t||{};
  function mandar(){ inp.value=JSON.stringify(A); if(inp.onchange) inp.onchange(); }
  function num(v){ v=String(v==null?'':v).replace(',','.').trim(); if(v==='') return null; var n=parseFloat(v); return isFinite(n)?n:null; }
  function valor(x){
    var t=x.dataset.tipo;
    if(x.type==='checkbox') return x.checked;
    if(t==='n') return num(x.value);
    if(t==='b') return x.value===''?null:(x.value==='true');
    if(t==='lista'){ var l=x.value.split(/[\s,;#]+/).map(num).filter(function(n){ return n!==null; }); return l.length?l:null; }
    return x.value===''?null:x.value;
  }
  document.querySelectorAll('#ls [data-lg]').forEach(function(x){ x.addEventListener('change',function(){ var v=valor(x); if(v===null) delete A.g[x.dataset.lg]; else A.g[x.dataset.lg]=v; mandar(); }); });
  document.querySelectorAll('#ls [data-ls]').forEach(function(x){ x.addEventListener('change',function(){
    var k=x.dataset.ls; if(k==='agrupar'||k==='partir'||k==='modelo'||k==='correr') A[k]=x.checked; else A.sel[k]=x.value; mandar(); }); });
  document.querySelectorAll('#ls [data-map]').forEach(function(x){ x.addEventListener('change',function(){ A.map[x.dataset.map]=x.value; mandar(); }); });
  function deT(k){ return A.t[k]=A.t[k]||{}; }
  function limpiar(k){ var o=A.t[k]; if(!o) return; if(o.bordes&&Object.keys(o.bordes).length===0) delete o.bordes; if(Object.keys(o).length===0) delete A.t[k]; }
  document.querySelectorAll('#ls [data-lt]').forEach(function(x){ x.addEventListener('change',function(){ var k=x.dataset.lt, o=deT(k), v=valor(x); if(v===null) delete o[x.dataset.k]; else o[x.dataset.k]=v; limpiar(k); mandar(); }); });
  document.querySelectorAll('#ls [data-lb]').forEach(function(x){ x.addEventListener('change',function(){ var k=x.dataset.lb, o=deT(k); o.bordes=o.bordes||{}; if(x.value==='') delete o.bordes[x.dataset.lado]; else o.bordes[x.dataset.lado]=x.value; limpiar(k); mandar(); }); });
  // Marcar tableros: la seleccion pasa a la lista de los marcados.
  function marcados(){ var l=[]; document.querySelectorAll('#ls [data-lst]').forEach(function(c){ if(c.checked) l.push(c.dataset.lst); }); return l; }
  document.querySelectorAll('#ls [data-lst]').forEach(function(x){ x.addEventListener('change',function(){ A.sel.modo='lista'; A.sel.ids=marcados(); mandar(); }); });
  document.querySelectorAll('#ls .ls-planta rect.t').forEach(function(r){ r.addEventListener('click',function(){
    var c=document.querySelector('#ls [data-lst=""'+CSS.escape(r.dataset.k)+'""]'); if(!c) return; c.checked=!c.checked; A.sel.modo='lista'; A.sel.ids=marcados(); mandar(); }); });
  // Los renglones abiertos se recuerdan al rehacer la pagina.
  var LL='cadlink-losas-abiertos', ab={}; try{ ab=JSON.parse(localStorage.getItem(LL)||'{}')||{}; }catch(e){ ab={}; }
  function abrir(k,si){ var d=document.querySelector('#ls tr[data-det=""'+CSS.escape(k)+'""]'), b=document.querySelector('#ls [data-abre=""'+CSS.escape(k)+'""]'); if(!d) return;
    d.classList.toggle('abierto',si); if(b) b.textContent=si?'−':'+'; }
  Object.keys(ab).forEach(function(k){ abrir(k,true); });
  document.querySelectorAll('#ls [data-abre]').forEach(function(b){ b.addEventListener('click',function(){ var k=b.dataset.abre, si=!ab[k]; if(si) ab[k]=1; else delete ab[k];
    try{ localStorage.setItem(LL,JSON.stringify(ab)); }catch(e){} abrir(k,si); }); });
})();
</script>";
}
