using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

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
    /// <param name="motivoExcel">Por cada macro de un boton: null si la corre CadLink; si no, por que la corre Excel.</param>
    public static string Html(AppDeHoja app, string titulo, IReadOnlyList<string> hojas, bool oscuro, string? aviso = null, Func<string, string?>? motivoExcel = null)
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
                    var motivo = motivoExcel is null ? "no se revisó" : motivoExcel(m.Macro);
                    var quien = motivo is null
                        ? "la corre CadLink, sin abrir Excel (ETABS y SAP2000 por su API)"
                        : "la corre Excel porque " + motivo;
                    sb.Append("<button class=\"macro\" data-m=\"").Append(H(m.Nombre)).Append("\" title=\"Macro «").Append(H(m.Nombre))
                      .Append("»: ").Append(H(quien)).Append("\">▶ ").Append(H(texto)).Append("</button>");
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
                    case GraficaApp g:
                        sb.Append("<div class=\"grafica\" id=\"g").Append(g.Indice.ToString(Inv)).Append("\"></div>");
                        break;
                    case string nota:
                        sb.Append("<p class=\"nota-larga\">").Append(H(nota)).Append("</p>");
                        break;
                }
            }

            sb.Append("</section>");
        }

        // Las graficas: su definicion y sus valores; el script las dibuja (y las vuelve a dibujar
        // cuando CadLink manda valores nuevos).
        sb.Append("</main></div><script>window.__graficas=").Append(JsonSerializer.Serialize(
            app.Graficas.ToDictionary(g => "g" + g.Indice.ToString(Inv), g => (object)new { d = Definicion(g.Definicion), s = Series(g) })))
          .Append(";</script>").Append(Script).Append("</body></html>");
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

        // Las graficas cuyas series cambiaron: van completas (la pagina las vuelve a dibujar).
        foreach (var g in app.Graficas)
        {
            var id = "g" + g.Indice.ToString(Inv);
            var series = Series(g);

            if (anteriores is not null)
            {
                var huella = JsonSerializer.Serialize(series);

                if (anteriores.TryGetValue(id, out var ya) && ya == huella)
                {
                    continue;
                }

                anteriores[id] = huella;
            }

            res[id] = new { s = series };
        }

        return JsonSerializer.Serialize(res);
    }

    /// <summary>Lo que no cambia de una grafica: tipo, titulo, ejes y leyenda.</summary>
    private static object Definicion(GraficaExcel d)
    {
        static object Eje(EjeDeGrafica e) => new
        {
            t = e.Titulo,
            min = e.Minimo,
            max = e.Maximo,
            log = e.Logaritmico,
            fmt = e.Formato,
            oculto = e.Oculto,
        };

        return new { tipo = d.Tipo, titulo = d.Titulo, x = Eje(d.EjeX), y = Eje(d.EjeY), leyenda = d.Leyenda };
    }

    /// <summary>Las series con sus valores de ahora (redondeados a 6 cifras: la grafica no ve mas).</summary>
    private static List<object> Series(GraficaApp g) => g.Series.Select(s => (object)new
    {
        n = s.Nombre,
        c = "#" + s.Color,
        w = Math.Round(s.AnchoPt, 2),
        m = s.Marcadores,
        x = s.X.Select(v => Redondo(v)).ToArray(),
        y = s.Y.Select(v => Redondo(v)).ToArray(),
        cat = s.Categorias,
    }).ToList();

    private static double Redondo(double v) =>
        v == 0 || double.IsNaN(v) || double.IsInfinity(v) ? 0 : double.Parse(v.ToString("G6", Inv), Inv);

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
  // ---- Las graficas (como las define el libro), en SVG.
  var GR=window.__graficas||{};
  function esc(t){ return String(t).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/""/g,'&quot;'); }
  function minmax(a){ var lo=Infinity,hi=-Infinity; for(var i=0;i<a.length;i++){ var v=a[i]; if(v<lo) lo=v; if(v>hi) hi=v; } return [lo,hi]; }
  // Una escala con pasos redondos (1, 2 o 5 por potencia de 10); respeta el minimo y el maximo del libro.
  function escala(def,lo,hi,cero){
    var min=(def&&def.min!=null)?def.min:(cero&&lo>=0?0:lo), max=(def&&def.max!=null)?def.max:hi;
    if(!(max>min)){ var r0=Math.abs(max)||1; min=min-r0/2; max=max+r0/2; }
    var r=max-min, p=Math.pow(10,Math.floor(Math.log(r/6)/Math.LN10)), e=r/6/p, paso=(e<1.5?1:e<3?2:e<7?5:10)*p;
    if(!(def&&def.min!=null)) min=Math.floor(min/paso+1e-9)*paso;
    if(!(def&&def.max!=null)) max=Math.ceil(max/paso-1e-9)*paso;
    var t=[]; for(var x=Math.ceil(min/paso-1e-9)*paso;x<=max+paso*1e-6;x+=paso) t.push(+x.toFixed(12));
    return {min:min,max:max,ticks:t,paso:paso};
  }
  function numero(v,fmt,paso){
    if(fmt){ var m=/0\.(0+)/.exec(fmt); var pc=fmt.indexOf('%')>=0; var dec=m?m[1].length:0; return pc?(v*100).toFixed(dec)+'%':v.toFixed(dec); }
    var dec=Math.max(0,Math.min(6,-Math.floor(Math.log(paso)/Math.LN10+1e-9))); return v.toFixed(dec);
  }
  function dibujar(id){
    var g=GR[id], el=document.getElementById(id); if(!g||!el) return;
    var d=g.d, ss=g.s, cat=d.tipo!=='dispersion';
    var W=Math.max(320,el.clientWidth||760), H=Math.round(Math.min(430,Math.max(260,W*0.52)));
    var ml=d.y.t?70:56, mr=20, mt=12, mb=d.x.t?52:34;
    var xs=[], ys=[]; ss.forEach(function(s){ xs=xs.concat(s.x); ys=ys.concat(s.y); });
    var rx=minmax(xs), ry=minmax(ys);
    var ex=cat?{min:0.5,max:rx[1]+0.5,ticks:[],paso:1}:escala(d.x,rx[0],rx[1],true), ey=escala(d.y,ry[0],ry[1],true);
    var pw=W-ml-mr, ph=H-mt-mb;
    function X(v){ return ml+(v-ex.min)/(ex.max-ex.min)*pw; } function Y(v){ return mt+ph-(v-ey.min)/(ey.max-ey.min)*ph; }
    var o='<svg viewBox=""0 0 '+W+' '+H+'"" width=""'+W+'"" height=""'+H+'"">';
    o+='<rect class=""fondo"" x=""'+ml+'"" y=""'+mt+'"" width=""'+pw+'"" height=""'+ph+'""/>';
    ey.ticks.forEach(function(t){ var y=Y(t).toFixed(1); o+='<line class=""rejilla"" x1=""'+ml+'"" x2=""'+(ml+pw)+'"" y1=""'+y+'"" y2=""'+y+'""/>'+
      '<text class=""num"" x=""'+(ml-6)+'"" y=""'+y+'"" text-anchor=""end"" dominant-baseline=""middle"">'+numero(t,d.y.fmt,ey.paso)+'</text>'; });
    if(cat){ var c0=ss[0].cat||[], cada=Math.max(1,Math.ceil(c0.length/12));
      c0.forEach(function(c,i){ if(i%cada) return; o+='<text class=""num"" x=""'+X(i+1).toFixed(1)+'"" y=""'+(mt+ph+16)+'"" text-anchor=""middle"">'+esc(c)+'</text>'; }); }
    else ex.ticks.forEach(function(t){ var x=X(t).toFixed(1); o+='<line class=""rejilla v"" y1=""'+mt+'"" y2=""'+(mt+ph)+'"" x1=""'+x+'"" x2=""'+x+'""/>'+
      '<text class=""num"" x=""'+x+'"" y=""'+(mt+ph+16)+'"" text-anchor=""middle"">'+numero(t,d.x.fmt,ex.paso)+'</text>'; });
    o+='<line class=""eje"" x1=""'+ml+'"" x2=""'+(ml+pw)+'"" y1=""'+(mt+ph)+'"" y2=""'+(mt+ph)+'""/><line class=""eje"" x1=""'+ml+'"" x2=""'+ml+'"" y1=""'+mt+'"" y2=""'+(mt+ph)+'""/>';
    o+='<clipPath id=""r'+id+'""><rect x=""'+ml+'"" y=""'+mt+'"" width=""'+pw+'"" height=""'+ph+'""/></clipPath><g clip-path=""url(#r'+id+')"">';
    ss.forEach(function(s,k){
      if(d.tipo==='barras'){ var n=ss.length, bw=pw/Math.max(1,(ex.max-ex.min))*0.8/n;
        s.x.forEach(function(xv,i){ var x0=X(xv)-bw*n/2+bw*k, y0=Y(Math.max(0,s.y[i])), y1=Y(Math.min(0,s.y[i]));
          o+='<rect x=""'+x0.toFixed(1)+'"" y=""'+y0.toFixed(1)+'"" width=""'+Math.max(1,bw-1).toFixed(1)+'"" height=""'+Math.max(0.5,y1-y0).toFixed(1)+'"" fill=""'+s.c+'""/>'; }); return; }
      var pts=s.x.map(function(xv,i){ return X(xv).toFixed(1)+','+Y(s.y[i]).toFixed(1); }).join(' ');
      if(d.tipo==='area') o+='<polygon fill=""'+s.c+'"" fill-opacity=""0.35"" points=""'+X(s.x[0]).toFixed(1)+','+Y(Math.max(ey.min,0)).toFixed(1)+' '+pts+' '+X(s.x[s.x.length-1]).toFixed(1)+','+Y(Math.max(ey.min,0)).toFixed(1)+'""/>';
      o+='<polyline fill=""none"" stroke=""'+s.c+'"" stroke-width=""'+Math.max(1,s.w*1.1).toFixed(2)+'"" stroke-linejoin=""round"" points=""'+pts+'""/>';
      if(s.m && s.x.length<=80) s.x.forEach(function(xv,i){ o+='<circle cx=""'+X(xv).toFixed(1)+'"" cy=""'+Y(s.y[i]).toFixed(1)+'"" r=""3"" fill=""'+s.c+'""/>'; });
    });
    o+='</g><line class=""cursor"" x1=""0"" x2=""0"" y1=""'+mt+'"" y2=""'+(mt+ph)+'"" style=""display:none""/>';
    if(d.x.t) o+='<text class=""titulo-eje"" x=""'+(ml+pw/2)+'"" y=""'+(H-8)+'"" text-anchor=""middle"">'+esc(d.x.t)+'</text>';
    if(d.y.t) o+='<text class=""titulo-eje"" transform=""translate(14,'+(mt+ph/2)+') rotate(-90)"" text-anchor=""middle"">'+esc(d.y.t)+'</text>';
    o+='</svg>';
    var ley=d.leyenda?'<div class=""leyenda"">'+ss.map(function(s){ return '<span><i style=""background:'+s.c+'""></i>'+esc(s.n)+'</span>'; }).join('')+'</div>':'';
    el.innerHTML=(d.titulo?'<div class=""titulo-grafica"">'+esc(d.titulo)+'</div>':'')+ley+'<div class=""lienzo"">'+o+'<div class=""punto""></div></div>';
    // Al pasar el raton: los valores de cada serie en ese punto.
    var svg=el.querySelector('svg'), cur=el.querySelector('.cursor'), pt=el.querySelector('.punto');
    svg.onmousemove=function(ev){ var r=svg.getBoundingClientRect(), mx=(ev.clientX-r.left)*W/r.width; if(mx<ml||mx>ml+pw){ cur.style.display='none'; pt.style.display='none'; return; }
      var xv=ex.min+(mx-ml)/pw*(ex.max-ex.min), lin=[], xm=null;
      ss.forEach(function(s){ var b=0, mejor=Infinity; for(var i=0;i<s.x.length;i++){ var dd=Math.abs(s.x[i]-xv); if(dd<mejor){ mejor=dd; b=i; } }
        if(xm===null) xm=s.x[b]; lin.push('<i style=""background:'+s.c+'""></i>'+esc(s.n)+': <b>'+(+s.y[b].toPrecision(4))+'</b>'); });
      cur.setAttribute('x1',X(xm)); cur.setAttribute('x2',X(xm)); cur.style.display='';
      pt.innerHTML='<div>'+(cat?esc((ss[0].cat||[])[Math.round(xm)-1]||''):(d.x.t?esc(d.x.t)+' = ':'')+(+xm.toPrecision(4)))+'</div>'+lin.join('<br>');
      pt.style.display='block'; pt.style.left=Math.min(r.width-180,Math.max(0,(ev.clientX-r.left)+14))+'px'; pt.style.top='8px'; };
    svg.onmouseleave=function(){ cur.style.display='none'; pt.style.display='none'; };
  }
  Object.keys(GR).forEach(dibujar);
  var tr=null; window.addEventListener('resize',function(){ clearTimeout(tr); tr=setTimeout(function(){ Object.keys(GR).forEach(dibujar); },150); });

  // CadLink manda los valores nuevos despues de calcular.
  window.cadlink=function(v){
    Object.keys(v).forEach(function(id){
      if(GR[id]){ GR[id].s=v[id].s; dibujar(id); return; }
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
.grafica{{margin:8px 0 12px 0;}}
.grafica .titulo-grafica{{font-weight:600;text-align:center;margin-bottom:4px;}}
.grafica .leyenda{{display:flex;flex-wrap:wrap;gap:4px 16px;justify-content:center;font-size:12px;margin-bottom:4px;}}
.grafica .leyenda i,.grafica .punto i{{display:inline-block;width:18px;height:3px;margin:0 6px 3px 0;vertical-align:middle;}}
.grafica .lienzo{{position:relative;}}
.grafica svg{{display:block;width:100%;height:auto;}}
.grafica .fondo{{fill:{tarjeta};}}
.grafica .rejilla{{stroke:{borde};stroke-width:1;}}
.grafica .eje{{stroke:{tenue};stroke-width:1;}}
.grafica .cursor{{stroke:{tenue};stroke-width:1;stroke-dasharray:3 3;}}
.grafica .num{{fill:{tenue};font-size:11px;}}
.grafica .titulo-eje{{fill:{texto};font-size:12px;}}
.grafica .punto{{display:none;position:absolute;background:{tarjeta};border:1px solid {borde};border-radius:6px;padding:6px 8px;font-size:12px;
  box-shadow:0 2px 6px rgba(0,0,0,.15);pointer-events:none;min-width:150px;}}
.tabla table{{border-collapse:collapse;font-size:12px;}}
.tabla th{{position:sticky;top:0;background:#1f4e79;color:#fff;font-weight:600;padding:4px 6px;text-align:center;vertical-align:bottom;white-space:nowrap;}}
.tabla td{{border-bottom:1px solid {borde};padding:2px 6px;text-align:right;white-space:nowrap;}}
.tabla td.rotulo{{text-align:left;color:{texto};}}
";
    }
}
