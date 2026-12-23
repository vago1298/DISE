using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA APP DE UNA HOJA DE CALCULO, EN HTML (LA PINTA EL WEBVIEW2 DE CADLINK)
//
//  Como la interfaz de MDOC Viento: a la izquierda las hojas del libro (cada una un modulo),
//  y en medio los apartados como tarjetas con sus renglones: nombre, dato (caja o lista) o
//  resultado, unidad, la revision en verde (CUMPLE) o rojo (NO CUMPLE) y la referencia; y
//  arriba de cada tarjeta, los botones de macro que la hoja tiene en ese apartado.
//
//  Escribir un dato manda {f, c, v} a CadLink (el mismo mensaje que la vista de hoja);
//  CadLink calcula y llama a cadlink({...}) con los textos nuevos, sin volver a cargar la
//  pagina (no se pierde lo que se esta escribiendo ni el lugar). Elegir otra hoja manda
//  {hoja}; pulsar un boton de macro manda {macro, texto}, como en la vista de hoja.
// ============================================================================

public static class GeneradorApp
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Id(int f, int c) => "v" + f.ToString(Inv) + "_" + c.ToString(Inv);

    /// <summary>La pagina de la app. «hojas»: las hojas del libro que se pueden elegir.</summary>
    public static string Html(AppDeHoja app, string titulo, IReadOnlyList<string> hojas, bool oscuro, string? aviso = null)
    {
        var sb = new StringBuilder(64 * 1024);
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(H(titulo)).Append("</title><style>")
          .Append(Css(oscuro)).Append("</style></head><body>");

        sb.Append("<header><div class=\"marca\">").Append(H(titulo)).Append("</div><div class=\"sub\">")
          .Append("Escribe los datos: CadLink calcula al momento, sin Excel. «Exportar a Excel» entrega tu libro con su formato.")
          .Append("</div></header><div class=\"cuerpo\"><nav>");

        foreach (var h in hojas)
        {
            sb.Append("<button class=\"hoja").Append(h == app.Hoja ? " activa" : string.Empty).Append("\" data-hoja=\"").Append(H(h)).Append("\">")
              .Append(H(h)).Append("</button>");
        }

        sb.Append("</nav><main>");

        if (aviso is not null)
        {
            sb.Append("<div class=\"aviso\">").Append(H(aviso)).Append("</div>");
        }

        sb.Append("<h1>").Append(H(app.Hoja)).Append("</h1>");

        if (app.Celdas.Any())
        {
            sb.Append("<p class=\"resumen\">").Append(app.Datos.ToString(Inv)).Append(" datos · ")
              .Append(app.Resultados.ToString(Inv)).Append(" resultados</p>");
        }
        else if (app.Botones.Any())
        {
            sb.Append("<p class=\"resumen\">Esta hoja la llenan sus macros: usa sus botones.</p>");
        }
        else
        {
            sb.Append("<p class=\"resumen\">Esta hoja no tiene datos ni resultados (es de texto o la llenan las macros).</p>");
        }

        foreach (var b in app.Bloques)
        {
            sb.Append("<section class=\"tarjeta\">");

            if (b.Titulo is not null)
            {
                sb.Append("<h2>").Append(H(b.Titulo)).Append("</h2>");
            }

            if (b.Botones.Count > 0)
            {
                sb.Append("<div class=\"acciones\">");

                foreach (var m in b.Botones)
                {
                    var texto = string.IsNullOrWhiteSpace(m.Texto) ? m.Nombre : m.Texto;
                    sb.Append("<button class=\"macro\" data-m=\"").Append(H(m.Nombre)).Append("\" title=\"Macro «").Append(H(m.Nombre))
                      .Append("»: la corre Excel, como en la hoja\">▶ ").Append(H(texto)).Append("</button>");
                }

                sb.Append("</div>");
            }

            foreach (var p in b.Partes)
            {
                switch (p)
                {
                    case RenglonApp r:
                        Renglon(sb, r);
                        break;
                    case TablaApp t:
                        Tabla(sb, t);
                        break;
                    case string nota:
                        sb.Append("<p class=\"nota-larga\">").Append(H(nota)).Append("</p>");
                        break;
                }
            }

            sb.Append("</section>");
        }

        sb.Append("</main></div>").Append(Script).Append("</body></html>");
        return sb.ToString();
    }

    private static void Renglon(StringBuilder sb, RenglonApp r)
    {
        // Sin nombre y con un solo resultado de texto (la conclusion de la hoja: «No se requiere
        // incrementar...»): a todo lo ancho.
        if (r.Etiqueta.Length == 0 && r.Valores is [{ EsDato: false } unico] && r.Unidad is null && unico.Texto.Count(char.IsLetter) > 12)
        {
            sb.Append("<div class=\"renglon solo\"><span id=\"").Append(Id(unico.Fila, unico.Columna)).Append("\" class=\"resultado conclusion")
              .Append(unico.Estado.Length > 0 ? " " + unico.Estado : string.Empty).Append("\">").Append(H(unico.Texto)).Append("</span></div>");
            return;
        }

        // Un nombre con un texto fijo («Comb.: ENVOL X DIN (Min)», lo que escribio una macro).
        if (r.Valores.Count == 0)
        {
            sb.Append("<div class=\"renglon\"><div class=\"etiqueta\">").Append(H(r.Etiqueta)).Append("</div><div class=\"valores\"><span class=\"fijo\">")
              .Append(H(r.Nota)).Append("</span></div></div>");
            return;
        }

        var revision = r.Valores.Count > 1 && !r.Valores[^1].EsDato && r.Valores[^1].Estado.Length > 0;
        sb.Append("<div class=\"renglon\"><div class=\"etiqueta\">").Append(H(r.Etiqueta)).Append("</div><div class=\"valores\">");

        for (var i = 0; i < r.Valores.Count; i++)
        {
            var c = r.Valores[i];

            // Los textos que van antes de este valor («B menor =»).
            if (r.Entre is not null && i > 0)
            {
                foreach (var (_, t) in r.Entre.Where(e => e.Key > r.Valores[i - 1].Columna && e.Key < c.Columna))
                {
                    sb.Append("<span class=\"entre\">").Append(H(t)).Append("</span>");
                }
            }

            // La ultima, si es la revision (CUMPLE / NO CUMPLE), va como etiqueta de color.
            if (revision && i == r.Valores.Count - 1)
            {
                continue;
            }

            Campo(sb, c, enTabla: false);
        }

        if (r.Unidad is not null)
        {
            sb.Append("<span class=\"unidad\">").Append(H(r.Unidad)).Append("</span>");
        }

        if (revision)
        {
            var c = r.Valores[^1];
            sb.Append("<span id=\"").Append(Id(c.Fila, c.Columna)).Append("\" class=\"insignia ").Append(c.Estado).Append("\">").Append(H(c.Texto)).Append("</span>");
        }

        sb.Append("</div>");

        if (r.Nota is not null)
        {
            sb.Append("<div class=\"nota\">").Append(H(r.Nota)).Append("</div>");
        }

        sb.Append("</div>");
    }

    private static void Campo(StringBuilder sb, CampoApp c, bool enTabla)
    {
        if (c.EsDato)
        {
            if (c.Opciones is { Count: > 0 } ops)
            {
                sb.Append("<select class=\"dato").Append(enTabla ? " chico" : string.Empty).Append("\" id=\"").Append(Id(c.Fila, c.Columna))
                  .Append("\" data-f=\"").Append(c.Fila.ToString(Inv)).Append("\" data-c=\"").Append(c.Columna.ToString(Inv)).Append("\">");

                // Un valor que no esta en la lista (o vacio) tambien se ve, para no cambiarlo sin querer.
                foreach (var o in ops.Contains(c.Crudo) ? ops : ops.Prepend(c.Crudo))
                {
                    sb.Append("<option").Append(o == c.Crudo ? " selected" : string.Empty).Append('>').Append(H(o)).Append("</option>");
                }

                sb.Append("</select>");
                return;
            }

            sb.Append("<input class=\"dato").Append(enTabla ? " chico" : string.Empty).Append("\" id=\"").Append(Id(c.Fila, c.Columna))
              .Append("\" data-f=\"").Append(c.Fila.ToString(Inv)).Append("\" data-c=\"").Append(c.Columna.ToString(Inv))
              .Append("\" value=\"").Append(H(c.Crudo)).Append("\" title=\"").Append(H(c.Texto)).Append("\" spellcheck=\"false\">");
            return;
        }

        sb.Append("<span class=\"resultado").Append(c.Estado.Length > 0 ? " " + c.Estado : string.Empty).Append("\" id=\"")
          .Append(Id(c.Fila, c.Columna)).Append("\">").Append(H(c.Texto)).Append("</span>");
    }

    private static void Tabla(StringBuilder sb, TablaApp t)
    {
        sb.Append("<div class=\"tabla\"><table>");

        if (t.Encabezados.Count > 0)
        {
            sb.Append("<thead><tr>");

            foreach (var e in t.Encabezados)
            {
                sb.Append("<th>").Append(string.Join("<br>", e.Split('\n').Select(H))).Append("</th>");
            }

            sb.Append("</tr></thead>");
        }

        sb.Append("<tbody>");

        foreach (var fila in t.Filas)
        {
            sb.Append("<tr>");

            foreach (var x in fila)
            {
                switch (x)
                {
                    case CampoApp c:
                        sb.Append("<td>");
                        Campo(sb, c, enTabla: true);
                        break;
                    case string texto:
                        // Un texto de la tabla (el nivel, el muro).
                        sb.Append("<td class=\"rotulo\">").Append(H(texto));
                        break;
                    default:
                        sb.Append("<td>");
                        break;
                }

                sb.Append("</td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</tbody></table>");

        if (t.Omitidas > 0)
        {
            sb.Append("<p class=\"nota\">… y ").Append(t.Omitidas.ToString(Inv)).Append(" renglones más: se ven completos con «Ver como hoja».</p>");
        }

        sb.Append("</div>");
    }

    /// <summary>
    /// Los textos de los campos, para cadlink({...}): «v12_3» → {t, v, e, d}. Con «anteriores»
    /// (lo que ya tiene la pagina) van solo los que cambiaron, y «anteriores» queda al dia: en
    /// una hoja con miles de valores (los muros) cada dato manda unos cuantos, no todos.
    /// </summary>
    public static string Valores(AppDeHoja app, Dictionary<string, string>? anteriores = null)
    {
        var res = new Dictionary<string, object>();

        foreach (var c in app.Celdas)
        {
            var id = Id(c.Fila, c.Columna);

            if (anteriores is not null)
            {
                var huella = c.Texto + "\u0001" + c.Crudo + "\u0001" + c.Estado;

                if (anteriores.TryGetValue(id, out var ya) && ya == huella)
                {
                    continue;
                }

                anteriores[id] = huella;
            }

            res[id] = new { t = c.Texto, v = c.Crudo, e = c.Estado, d = c.EsDato };
        }

        return JsonSerializer.Serialize(res);
    }

    private const string Script = @"<script>
(function(){
  function enviar(o){ if(window.chrome && chrome.webview) chrome.webview.postMessage(o); }
  document.querySelectorAll('button.hoja').forEach(function(b){ b.onclick=function(){ enviar({hoja:b.dataset.hoja}); }; });
  document.querySelectorAll('button.macro').forEach(function(b){ b.onclick=function(){ enviar({macro:b.dataset.m, texto:b.textContent.replace(/^▶\s*/,'')}); }; });
  document.querySelectorAll('.dato').forEach(function(x){
    var antes=x.value;
    function mandar(){ if(x.value!==antes){ antes=x.value; x.classList.add('calculando'); enviar({f:+x.dataset.f,c:+x.dataset.c,v:x.value}); } }
    if(x.tagName==='SELECT'){ x.onchange=mandar; }
    else { x.onchange=mandar; x.onkeydown=function(e){ if(e.key==='Enter'){ mandar(); e.preventDefault(); } if(e.key==='Escape'){ x.value=antes; x.blur(); } }; }
  });
  // CadLink manda los valores nuevos despues de calcular.
  window.cadlink=function(v){
    Object.keys(v).forEach(function(id){
      var el=document.getElementById(id); if(!el) return; var n=v[id];
      if(el.classList.contains('dato')){ el.classList.remove('calculando'); if(document.activeElement!==el){ el.value=n.v; } el.title=n.t; return; }
      if(el.textContent!==n.t){ el.textContent=n.t; el.classList.add('cambio'); setTimeout(function(){ el.classList.remove('cambio'); },900); }
      el.classList.remove('cumple','no-cumple'); if(n.e) el.classList.add(n.e);
    });
    document.querySelectorAll('.dato.calculando').forEach(function(x){ x.classList.remove('calculando'); });
  };
})();
</script>";

    private static string Css(bool oscuro)
    {
        var fondo = oscuro ? "#1e1f22" : "#f3f5f8";
        var tarjeta = oscuro ? "#2b2d31" : "#ffffff";
        var texto = oscuro ? "#e6e6e6" : "#1d2733";
        var tenue = oscuro ? "#9aa0a6" : "#5f6b7a";
        var borde = oscuro ? "#3c3f44" : "#dde3ea";
        var caja = oscuro ? "#1f2125" : "#fffbe6";
        return $@"
*{{box-sizing:border-box;}}
html,body{{margin:0;background:{fondo};color:{texto};font-family:Segoe UI,Arial,sans-serif;font-size:13px;}}
header{{background:#1f4e79;color:#fff;padding:10px 18px;}}
header .marca{{font-size:16px;font-weight:600;}}
header .sub{{font-size:12px;opacity:.85;margin-top:2px;}}
.cuerpo{{display:flex;align-items:flex-start;}}
nav{{width:210px;flex:none;padding:10px 8px;position:sticky;top:0;max-height:100vh;overflow:auto;}}
nav .hoja{{display:block;width:100%;text-align:left;border:0;background:transparent;color:{texto};padding:7px 10px;border-radius:6px;cursor:pointer;font:inherit;margin-bottom:2px;}}
nav .hoja:hover{{background:{borde};}}
nav .hoja.activa{{background:#1f4e79;color:#fff;font-weight:600;}}
main{{flex:1;min-width:0;padding:12px 18px 40px 6px;max-width:1100px;}}
h1{{font-size:18px;margin:4px 0 2px 0;}}
.resumen{{color:{tenue};margin:0 0 10px 0;}}
.aviso{{background:#fff3cd;color:#664d03;border:1px solid #ffe69c;border-radius:6px;padding:8px 10px;margin-bottom:10px;}}
.tarjeta{{background:{tarjeta};border:1px solid {borde};border-radius:8px;padding:10px 14px;margin-bottom:12px;box-shadow:0 1px 2px rgba(0,0,0,.06);}}
.tarjeta h2{{font-size:13.5px;color:#1f4e79;margin:2px 0 8px 0;text-transform:none;}}
.acciones{{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 8px 0;}}
.macro{{font:inherit;font-size:12px;padding:5px 10px;border:1px solid #1f4e79;border-radius:5px;background:{tarjeta};color:#1f4e79;cursor:pointer;}}
.macro:hover{{background:#1f4e79;color:#fff;}}
.renglon{{display:grid;grid-template-columns:minmax(220px,42%) 1fr;gap:2px 12px;padding:5px 0;border-top:1px solid {borde};align-items:center;}}
.renglon.solo{{display:block;}}
.tarjeta h2+.renglon,.acciones+.renglon{{border-top:0;}}
.etiqueta{{color:{texto};}}
.valores{{display:flex;align-items:center;gap:8px;flex-wrap:wrap;}}
.entre{{color:{tenue};}}
.fijo{{color:{texto};}}
.nota{{grid-column:2;color:{tenue};font-size:11.5px;}}
.nota-larga{{color:{tenue};font-size:12px;margin:6px 0;}}
.dato{{font:inherit;padding:4px 7px;border:1px solid #c5ccd6;border-radius:5px;background:{caja};color:{texto};min-width:110px;}}
.dato.chico{{min-width:60px;width:80px;padding:2px 4px;}}
select.dato.chico{{width:auto;}}
.dato:focus{{outline:2px solid #2f80ed;border-color:#2f80ed;}}
.dato.calculando{{background:#e8f0fe;}}
.resultado{{font-weight:600;font-variant-numeric:tabular-nums;}}
.resultado.conclusion{{font-weight:600;display:block;padding:4px 0;}}
.resultado.cambio{{background:#fff3b0;border-radius:3px;}}
.unidad{{color:{tenue};}}
.insignia{{font-weight:700;font-size:11.5px;padding:2px 8px;border-radius:10px;background:{borde};}}
.cumple{{color:#1e7e34;}}
.no-cumple{{color:#c62828;}}
.insignia.cumple{{background:#e3f4e8;}}
.insignia.no-cumple{{background:#fde8e8;}}
.tabla{{overflow:auto;max-height:520px;margin:6px 0;}}
.tabla table{{border-collapse:collapse;font-size:12px;}}
.tabla th{{position:sticky;top:0;background:#1f4e79;color:#fff;font-weight:600;padding:4px 6px;text-align:center;vertical-align:bottom;white-space:nowrap;}}
.tabla td{{border-bottom:1px solid {borde};padding:2px 6px;text-align:right;white-space:nowrap;}}
.tabla td.rotulo{{text-align:left;color:{texto};}}
";
    }
}
