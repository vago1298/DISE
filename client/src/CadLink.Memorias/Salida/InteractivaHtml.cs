using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LA HOJA COMO APP, MAS INTERACTIVA (lo que GeneradorApp agrega a la pagina)
//
//  Para que la hoja se entienda sin abrir Excel:
//    - «¿DE DONDE SALE?»: al pulsar un resultado o una revision se abre un panel con su formula en
//      palabras (los nombres cortos de los renglones), la misma con los valores de ahora, el
//      resultado con su unidad, la nota de la hoja (el inciso de la norma), lo que usa (cada dato
//      lleva al dato; cada resultado, a su propio «¿de donde sale?») y los datos de los que depende,
//      tambien de forma indirecta. Mientras esta abierto, al cambiar un dato se ve como cambia.
//    - LO QUE MUEVE CADA DATO: con el foco en un dato se marcan los resultados y las revisiones que
//      dependen de el (tambien de forma indirecta) y los apartados donde estan; la barra de arriba
//      dice cuantos. Al cambiarlo, lo que cambio destella y, con el raton encima, dice lo que valia.
//    - LA D/C DE CADA REVISION, con su barra: verde hasta 0.90, ambar de 0.90 a 1.00 y roja arriba
//      de 1.00 o si la hoja dice NO CUMPLE (la raya marca el 1.00). La de mayor D/C gobierna.
//    - LA BARRA DE ESTADO, fija arriba: CUMPLE o NO CUMPLE, cuantas revisiones no cumplen y la que
//      gobierna; pulsarla lleva a la primera que no cumple; «Revisiones» las lista todas.
//    - EL INDICE DE LOS APARTADOS, a la izquierda bajo la hoja elegida: cuantas revisiones cumplen y
//      cuantas no en cada uno, el apartado que se esta viendo resaltado y, con el foco en un dato,
//      los apartados que mueve.
//  Todo se arma en la pagina con lo que ya trae (window.__explica, de ExplicacionDeHoja) y con lo
//  que CadLink manda al calcular: ningun mensaje nuevo a la ventana. Los colores son los de STRUCTURAL
//  DESIGN (desktop_app/src/index.css) en los dos temas; el ambar es el de sus avisos (#d97706, y el
//  --sb-label-orange del tema oscuro).
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class InteractivaHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>El id de un apartado en la pagina (el k de AppDeHoja.Bloques).</summary>
    public static string IdDeApartado(int k) => "a" + k.ToString(Inv);

    /// <summary>Los apartados que van en el indice: los que tienen titulo.</summary>
    public static IEnumerable<(int Indice, string Titulo)> Apartados(AppDeHoja app) =>
        app.Bloques.Select((b, k) => (k, b.Titulo)).Where(x => !string.IsNullOrWhiteSpace(x.Titulo)).Select(x => (x.k, x.Titulo!));

    /// <summary>El indice de los apartados (va en la navegacion, bajo la hoja elegida).</summary>
    public static void Indice(StringBuilder sb, AppDeHoja app)
    {
        var apartados = Apartados(app).ToList();

        if (apartados.Count < 2)
        {
            return;
        }

        sb.Append("<div class=\"indice\" id=\"indice\">");

        foreach (var (k, t) in apartados)
        {
            var id = IdDeApartado(k);
            sb.Append("<button type=\"button\" class=\"ap\" data-a=\"").Append(id).Append("\" title=\"").Append(H(t)).Append("\"><span class=\"ap-t\">")
              .Append(H(t)).Append("</span><span class=\"ap-c\" id=\"c-").Append(id).Append("\"></span></button>");
        }

        sb.Append("</div>");
    }

    /// <summary>La barra de estado (fija arriba al bajar) y el panel de «¿de donde sale?»; los llena el script.</summary>
    public static void Barra(StringBuilder sb)
    {
        sb.Append("<div class=\"estado-hoja\" id=\"estado\" hidden><button type=\"button\" class=\"eh-ir\" id=\"eh-ir\"></button>")
          .Append("<span class=\"eh-texto\" id=\"eh-texto\"></span>")
          .Append("<button type=\"button\" class=\"eh-lista-b\" id=\"eh-lista-b\" aria-expanded=\"false\" title=\"Todas las revisiones, primero las que no cumplen y luego de mayor a menor D/C\">Revisiones</button>")
          .Append("<span class=\"eh-mueve\" id=\"eh-mueve\" hidden></span>")
          .Append("<div class=\"eh-lista\" id=\"eh-lista\" hidden></div></div>");
        sb.Append("<aside class=\"explica\" id=\"explica\" hidden><div class=\"ex-cabeza\"><button type=\"button\" class=\"ex-boton\" id=\"ex-atras\" title=\"Volver al resultado anterior\" hidden>‹</button>")
          .Append("<span class=\"ex-que\">¿De dónde sale?</span><span class=\"ex-titulo\" id=\"ex-titulo\"></span>")
          .Append("<button type=\"button\" class=\"ex-boton\" id=\"ex-cerrar\" title=\"Cerrar (Esc)\">×</button></div><div class=\"ex-cuerpo\" id=\"ex-cuerpo\"></div></aside>");
    }

    /// <summary>
    /// Lo que la pagina necesita para explicar (window.__explica), con las celdas por numero y los textos
    /// una sola vez para que pese poco (el diagrama de columnas tiene 4 000 resultados): «c» los ids;
    /// «ns» los textos; «n» [simbolo, nombre (−1: el simbolo), unidad, apartado, renglon de tabla], los
    /// textos por su numero en «ns»; «t» las plantillas (piezas de texto y huecos), una vez cada una;
    /// «f» [plantilla, referencias] (numero de celda, [numero, renglon de tabla] o id auxiliar); «gl»
    /// las listas de precedentes, una vez cada una, y «g» la de cada celda; «x» y «xv» las celdas
    /// auxiliares y lo que muestran; «r» las revisiones [celda, etiqueta, apartado, resumen, D/C]; «s»
    /// los apartados del indice; «h» la hoja.
    /// </summary>
    public static string Datos(AppDeHoja app)
    {
        var ex = app.Explicacion;
        var ids = new List<string>();
        var numero = new Dictionary<string, int>(StringComparer.Ordinal);

        int Num(string id)
        {
            if (!numero.TryGetValue(id, out var k))
            {
                k = ids.Count;
                ids.Add(id);
                numero[id] = k;
            }

            return k;
        }

        foreach (var id in ex.Nombres.Keys)
        {
            Num(id);
        }

        foreach (var r in ex.Revisiones)
        {
            Num(r.Id);
        }

        foreach (var (id, f) in ex.Formulas.Concat(ex.Forzadas))
        {
            Num(id);

            foreach (var r in f.Referencias)
            {
                if (!r.StartsWith("ax", StringComparison.Ordinal))
                {
                    Num(Base(r));
                }
            }
        }

        foreach (var (id, p) in ex.Precedentes)
        {
            Num(id);

            foreach (var x in p)
            {
                Num(x);
            }
        }

        var textos = new List<string>();
        var textoDe = new Dictionary<string, int>(StringComparer.Ordinal);

        int Tx(string? t)
        {
            if (t is null)
            {
                return -1;
            }

            if (!textoDe.TryGetValue(t, out var k))
            {
                k = textos.Count;
                textos.Add(t);
                textoDe[t] = k;
            }

            return k;
        }

        var plantillas = new List<IReadOnlyList<object>>();
        var plantillaDe = new Dictionary<string, int>(StringComparer.Ordinal);
        var formulas = new object?[ids.Count];
        var forzadas = new Dictionary<string, object>(StringComparer.Ordinal);

        foreach (var (id, f, esForzada) in ex.Formulas.Select(kv => (kv.Key, kv.Value, false)).Concat(ex.Forzadas.Select(kv => (kv.Key, kv.Value, true))))
        {
            var clave = JsonSerializer.Serialize(f.Piezas);

            if (!plantillaDe.TryGetValue(clave, out var t))
            {
                t = plantillas.Count;
                plantillas.Add(f.Piezas);
                plantillaDe[clave] = t;
            }

            var refs = f.Referencias.Select(r => r.StartsWith("ax", StringComparison.Ordinal)
                ? (object)r
                : r.IndexOf('@') is var a and > 0 ? new object[] { numero[r[..a]], Tx(r[(a + 1)..]) } : numero[r]).ToList();
            if (esForzada)
            {
                forzadas[numero[id].ToString(System.Globalization.CultureInfo.InvariantCulture)] = new object[] { t, refs };
            }
            else
            {
                formulas[numero[id]] = new object[] { t, refs };
            }
        }

        var listas = new List<int[]>();
        var listaDe = new Dictionary<string, int>(StringComparer.Ordinal);
        var precedentes = new int?[ids.Count];

        foreach (var (id, p) in ex.Precedentes)
        {
            var lista = p.Select(x => numero[x]).ToArray();
            var clave = string.Join(",", lista);

            if (!listaDe.TryGetValue(clave, out var k))
            {
                k = listas.Count;
                listas.Add(lista);
                listaDe[clave] = k;
            }

            precedentes[numero[id]] = k;
        }

        var nombres = ids.Select(id =>
        {
            if (!ex.Nombres.TryGetValue(id, out var n))
            {
                return null;
            }

            // En una tabla el nombre va sin su renglon (la pagina lo junta): el encabezado se repite en
            // todos los renglones y asi va una vez.
            var nombre = n.Renglon is { } fila && n.Nombre.EndsWith(" · " + fila, StringComparison.Ordinal) ? n.Nombre[..^(" · ".Length + fila.Length)] : n.Nombre;
            return new[] { Tx(n.Corto), nombre == n.Corto ? -1 : Tx(nombre), Tx(n.Unidad), n.Bloque, Tx(n.Renglon) };
        }).ToList();

        var datos = new Dictionary<string, object?>
        {
            ["h"] = app.Hoja,
            ["c"] = ids,
            ["ns"] = textos,
            ["n"] = nombres,
            ["t"] = plantillas,
            ["f"] = formulas,
            ["fz"] = forzadas,
            ["gl"] = listas,
            ["g"] = precedentes,
            ["x"] = ex.Auxiliares.ToDictionary(kv => kv.Key, kv => kv.Value.Direccion),
            ["xv"] = ex.ValoresAuxiliares,
            ["r"] = ex.Revisiones.Select(r => new object?[]
            {
                numero[r.Id], r.Etiqueta, r.Bloque, r.Resumen ? 1 : 0, ex.Relaciones.TryGetValue(r.Id, out var d) ? d : null,
            }).ToList(),
            ["s"] = Apartados(app).Select(a => new object[] { IdDeApartado(a.Indice), a.Titulo }).ToList(),
        };

        return JsonSerializer.Serialize(datos);
    }

    private static string Base(string id) => id.IndexOf('@') is var a and > 0 ? id[..a] : id;

    /// <summary>
    /// Los croquis de un apartado que van a un lado de sus datos: los dibujos de buen tamaño (de
    /// 140 × 90 pt para arriba: no una ecuacion ni un cuadro de texto) en un apartado con al menos tres
    /// renglones o tablas que acompañar. Mientras se recorre el apartado, el croquis se queda a la vista
    /// (GeneradorApp.CssDibujos); en una ventana angosta va arriba de los datos.
    /// </summary>
    public static IReadOnlyList<DibujoApp> AlLado(BloqueApp b)
    {
        if (b.Partes.Count(p => p is RenglonApp or TablaApp) < 3)
        {
            return Array.Empty<DibujoApp>();
        }

        return b.Partes.OfType<DibujoApp>().Where(d => d.Figura.Caja.Ancho >= 140 && d.Figura.Caja.Alto >= 90).ToList();
    }

    /// <summary>La D/C de una revision para cadlink() (con 4 decimales: 1 solo si es justo 1), o null si ahora no tiene.</summary>
    public static double? Relacion(AppDeHoja app, string id) =>
        app.Explicacion.Relaciones.TryGetValue(id, out var d) ? d : null;

    /// <summary>Las revisiones que llevan D/C en la pagina (las que no son resumen de otras).</summary>
    public static HashSet<string> ConRelacion(AppDeHoja app) =>
        app.Explicacion.Revisiones.Where(r => !r.Resumen).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Los colores, los de la pagina (GeneradorApp.Css, los de STRUCTURAL DESIGN). El verde y el rojo
    /// son los de CUMPLE y NO CUMPLE; el ambar, el de los avisos de STRUCTURAL DESIGN.
    /// </summary>
    public static string Css(bool oscuro)
    {
        var tarjeta = oscuro ? "#15191e" : "#ffffff";        // --sb-bg
        var panel = oscuro ? "#1c2128" : "#fbfbfb";          // --sb-panel
        var cromo = oscuro ? "#232930" : "#f3f3f3";          // --sb-chrome
        var texto = oscuro ? "#e3e7ec" : "#1f2328";          // --sb-text
        var tenue = oscuro ? "#98a2ae" : "#6b7280";          // --sb-text-dim
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        var bordeFuerte = oscuro ? "#4a5360" : "#c3c8cf";    // --sb-border-strong
        var encima = oscuro ? "#2c333c" : "#e8ebef";         // --sb-hover-ui
        var marca = oscuro ? "#5b86c4" : "#1c3557";          // --sb-brand
        var verde = "#2e9d4a";
        var ambar = oscuro ? "#f0a04b" : "#d97706";          // --sb-label-orange (oscuro) y el aviso de STRUCTURAL DESIGN
        var rojo = "#dc2626";                                // --sb-fail
        var fondoVerde = oscuro ? "rgba(46,157,74,.18)" : "rgba(46,157,74,.10)";
        var fondoRojo = oscuro ? "rgba(220,38,38,.22)" : "rgba(220,38,38,.09)";
        var afectado = oscuro ? "rgba(91,134,196,.22)" : "rgba(28,53,87,.08)";
        var senal = oscuro ? "rgba(240,160,75,.30)" : "rgba(217,119,6,.18)";
        var destello = oscuro ? "rgba(240,160,75,.55)" : "rgba(255,213,79,.85)";
        var sombra = oscuro ? "0 6px 24px rgba(0,0,0,.55)" : "0 6px 24px rgba(15,23,42,.18)";
        return $$"""

.estado-hoja{position:sticky;top:0;z-index:30;display:flex;flex-wrap:wrap;align-items:center;gap:6px 12px;margin:0 0 12px 0;padding:7px 12px;background:{{tarjeta}};border:1px solid {{borde}};border-left:4px solid {{verde}};border-radius:8px;box-shadow:0 2px 6px rgba(0,0,0,.08);}
.estado-hoja.eh-no-cumple{border-left-color:{{rojo}};}
.estado-hoja[hidden]{display:none;}
.eh-ir{font:inherit;font-weight:700;font-size:12.5px;padding:3px 10px;border-radius:12px;border:0;cursor:pointer;background:{{fondoVerde}};color:{{verde}};}
.eh-ir::before{content:"";display:inline-block;width:8px;height:8px;border-radius:50%;background:currentColor;margin:0 6px 1px 0;vertical-align:middle;}
.eh-ir[hidden]{display:none;}
.eh-no-cumple .eh-ir{background:{{fondoRojo}};color:{{rojo}};}
.eh-texto{color:{{texto}};display:flex;flex-wrap:wrap;align-items:center;gap:4px 6px;}
.eh-mueve{flex-basis:100%;color:{{marca}};font-weight:600;font-size:12px;}
.eh-mueve[hidden]{display:none;}
.eh-gob{font:inherit;color:{{marca}};background:none;border:0;padding:0;cursor:pointer;text-decoration:underline dotted;text-underline-offset:3px;text-align:left;}
.eh-lista-b{font:inherit;font-size:12px;margin-left:auto;padding:3px 9px;border:1px solid {{bordeFuerte}};border-radius:5px;background:{{tarjeta}};color:{{texto}};cursor:pointer;}
.eh-lista-b:hover{background:{{encima}};}
.eh-lista-b::after{content:"";display:inline-block;margin:0 0 2px 7px;border:4px solid transparent;border-top-color:currentColor;border-bottom-width:0;vertical-align:middle;}
.eh-lista-b[aria-expanded="true"]::after{border-top-width:0;border-bottom:4px solid currentColor;}
.eh-lista-b[hidden]{display:none;}
.eh-lista{flex-basis:100%;max-height:52vh;overflow:auto;border-top:1px solid {{borde}};padding-top:6px;}
.eh-lista[hidden]{display:none;}
.eh-item{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,.8fr) 150px;gap:10px;align-items:center;width:100%;font:inherit;text-align:left;background:none;border:0;border-bottom:1px solid {{borde}};padding:4px 2px;color:{{texto}};cursor:pointer;}
.eh-item:hover{background:{{encima}};}
.eh-item.mal .eh-i-t{color:{{rojo}};font-weight:600;}
.eh-i-s{color:{{tenue}};font-size:11.5px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
.eh-i-e{color:{{rojo}};font-size:11.5px;}
.eh-mas{color:{{tenue}};font-size:12px;padding:4px 2px;}
.dc-barra{display:inline-flex;align-items:center;gap:6px;cursor:pointer;vertical-align:middle;}
.dc-pista{position:relative;display:inline-block;width:110px;height:8px;border-radius:4px;background:{{encima}};overflow:hidden;vertical-align:middle;}
.dc-pista.chica{width:100%;height:3px;border-radius:2px;display:block;}
.dc-barra.en-tabla{display:block;margin-top:1px;}
.dc-relleno{position:absolute;left:0;top:0;bottom:0;border-radius:4px;transition:width .35s ease;}
.dc-uno{position:absolute;left:66.67%;top:-1px;bottom:-1px;width:1px;background:{{tenue}};}
.dc-verde{background:{{verde}};}
.dc-ambar{background:{{ambar}};}
.dc-rojo{background:{{rojo}};}
.dc-num{font-variant-numeric:tabular-nums;font-size:12px;color:{{texto}};min-width:34px;}
.indice{margin:6px 0 10px 8px;padding-left:6px;border-left:2px solid {{borde}};}
.ap{display:flex;gap:6px;align-items:flex-start;width:100%;text-align:left;border:0;background:transparent;color:{{tenue}};font:inherit;font-size:12px;padding:4px 6px;border-radius:5px;cursor:pointer;margin-bottom:1px;}
.ap:hover{background:{{encima}};color:{{texto}};}
.ap.activa{color:{{marca}};font-weight:600;background:{{afectado}};}
.ap.ap-afectado .ap-t::before{content:"";display:inline-block;width:7px;height:7px;border-radius:50%;background:{{marca}};margin:0 5px 1px 0;vertical-align:middle;}
.ap-t{flex:1;min-width:0;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;}
.ap-c{flex:none;display:flex;gap:4px;font-size:11px;font-weight:600;}
.ap-b,.ap-m{min-width:18px;padding:0 5px;border-radius:9px;text-align:center;line-height:16px;}
.ap-b{color:{{verde}};background:{{fondoVerde}};}
.ap-m{color:{{rojo}};background:{{fondoRojo}};}
.resultado.exp,.insignia.exp{cursor:pointer;}
.resultado.exp:hover,.insignia.exp:hover{text-decoration:underline dotted;text-underline-offset:3px;}
.afectado{background:{{afectado}};border-radius:3px;}
.renglon.afectado{box-shadow:-5px 0 0 0 {{marca}};}
tr.afectado td{background:{{afectado}} !important;}
.ex-sel{outline:2px solid {{marca}};outline-offset:2px;border-radius:3px;}
.ex-usa{outline:1px dashed {{marca}};outline-offset:2px;border-radius:3px;}
.senalado{animation:senal 1.8s ease-out;}
@keyframes senal{0%,40%{background:{{senal}};} 100%{background:transparent;} }
.destello{animation:destello 1.4s ease-out;}
@keyframes destello{0%{background:{{destello}};} 100%{background:transparent;} }
.cambiado{text-decoration:underline dotted {{tenue}};text-underline-offset:3px;cursor:help;}
.renglon.gobierna .eh-gob{font-weight:600;}
.explica{position:fixed;right:16px;bottom:16px;z-index:40;width:min(560px,calc(100vw - 260px));max-height:46vh;display:flex;flex-direction:column;background:{{tarjeta}};color:{{texto}};border:1px solid {{bordeFuerte}};border-top:3px solid {{marca}};border-radius:8px;box-shadow:{{sombra}};}
.explica[hidden]{display:none;}
.ex-cabeza{display:flex;align-items:center;gap:8px;padding:7px 10px;background:{{cromo}};border-bottom:1px solid {{borde}};border-radius:6px 6px 0 0;cursor:pointer;}
.explica.plegado .ex-cuerpo{display:none;}
.explica.plegado .ex-cabeza{border-bottom:0;border-radius:6px;}
.renglon,.tabla tr,.tarjeta{scroll-margin-top:96px;}
.ex-que{font-weight:700;color:{{marca}};flex:none;}
.ex-titulo{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}
.ex-boton{font:inherit;border:1px solid {{bordeFuerte}};background:{{tarjeta}};color:{{texto}};border-radius:5px;padding:1px 8px;cursor:pointer;}
.ex-boton:hover{background:{{encima}};}
.ex-boton[hidden]{display:none;}
.ex-cuerpo{overflow:auto;padding:10px 12px 12px 12px;}
.ex-formula{display:grid;grid-template-columns:auto minmax(0,1fr);gap:4px 8px;align-items:baseline;margin:0 0 8px 0;padding:8px 10px;background:{{panel}};border:1px solid {{borde}};border-radius:6px;}
.ex-lado{text-align:right;color:{{tenue}};white-space:nowrap;font-family:Consolas,"Cascadia Mono",monospace;font-size:12.5px;}
.ex-pre{margin:0;white-space:pre-wrap;word-break:break-word;font-family:Consolas,"Cascadia Mono",monospace;font-size:12.5px;line-height:1.55;color:{{texto}};}
.ex-valores{color:{{tenue}};}
.ex-res{font-weight:700;}
.ex-ref{font:inherit;padding:0 3px;margin:0;border:0;border-bottom:1px dotted {{marca}};background:{{afectado}};color:{{marca}};border-radius:3px;cursor:pointer;}
.ex-ref.dato-ref{border-bottom-style:solid;}
.ex-ref small{font-size:10.5px;color:{{tenue}};margin-left:1px;}
.ex-ref.ex-mas{font-size:11.5px;background:none;}
.ex-aux{font-family:Consolas,"Cascadia Mono",monospace;color:{{tenue}};}
.ex-rot{font-weight:600;color:{{marca}};margin:8px 0 4px 0;font-size:12px;}
.ex-nota{margin:4px 0;color:{{texto}};}
.ex-nota .ex-rot{margin:0 4px 0 0;}
.ex-antes{margin:2px 0 6px 0;color:{{tenue}};font-size:12px;}
.ex-tenue{color:{{tenue}};font-size:12px;}
.ex-usa-l{margin:0;padding-left:18px;}
.ex-usa-l li{margin:2px 0;}
.ex-ir{font:inherit;font-size:11.5px;padding:0 7px;border:1px solid {{marca}};border-radius:10px;background:{{tarjeta}};color:{{marca}};cursor:pointer;}
.ex-ir:hover{background:{{marca}};color:#fff;}
.ex-datos{display:flex;flex-wrap:wrap;gap:4px;}
.ex-chip{font-size:12px;}
@media (max-width:900px){.explica{left:8px;right:8px;width:auto;} }
""";
    }

    /// <summary>
    /// El script: va dentro del mismo &lt;script&gt; que el de la pagina, despues de el (que ya puso
    /// window.cadlink). Si la pagina no trae window.__explica, o el navegador no tiene lo que usa, no
    /// hace nada y la pagina sigue como antes.
    /// </summary>
    public const string Script = """

(function(){
  // ---- La hoja como app, mas interactiva (InteractivaHtml): ver el encabezado de InteractivaHtml.cs.
  var EX=window.__explica;
  if(!EX||!document.querySelector||!document.createElement||!document.addEventListener) return;
  var ERR=window.__errInteractiva=[];
  function seguro(f){ return function(){ try{ return f.apply(this,arguments); }catch(e){ ERR.push(String(e&&e.message||e)); } }; }
  var C=EX.c||[], NS=EX.ns||[], N=EX.n||[], T=EX.t||[], F=EX.f||[], FZ=EX.fz||{}, GL=EX.gl||[], G=EX.g||[], X=EX.x||{}, XV=EX.xv||{}, R=EX.r||[], SEC=EX.s||[];
  var DC={}, ES={}, porId={}, porApartado={};
  C.forEach(function(id,i){ porId[id]=i; });
  R.forEach(function(r){ if(r[4]!=null) DC[r[0]]=r[4]; ES[r[0]]=true; });
  SEC.forEach(function(x,k){ porApartado[x[0]]=k; });
  function $(id){ return document.getElementById(id); }
  function el(i){ return C[i]==null?null:$(C[i]); }
  function esc(t){ return String(t==null?'':t).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;'); }
  function S(k){ return k==null||k<0?null:NS[k]; }
  function sim(i){ return N[i]?S(N[i][0]):C[i]; }
  // El nombre completo: el del renglon, o en una tabla el encabezado y el nombre del renglon («L (m) · M-1»).
  function nombre(i){ if(!N[i]) return C[i]; var b=S(N[i][1])||sim(i), f=S(N[i][4]); return f?b+' · '+f:b; }
  function unidad(i){ return N[i]&&S(N[i][2])||''; }
  function bloque(i){ return N[i]?N[i][3]:-1; }
  function titulo(b){ var k=porApartado['a'+b]; return k==null?'':SEC[k][1]; }
  function esDato(i){ var e=el(i); return !!e&&(e.tagName==='INPUT'||e.tagName==='SELECT'); }
  function prec(i){ var k=G[i]; return k==null||!GL[k]?[]:GL[k]; }
  var DEP=null;
  function dependientes(i){
    if(!DEP){ DEP=C.map(function(){ return []; }); C.forEach(function(_,j){ prec(j).forEach(function(p){ if(DEP[p]) DEP[p].push(j); }); }); }
    return DEP[i]||[];
  }
  // Lo que se alcanza desde i por la red: hacia adelante (lo que mueve) o hacia atras (de que depende).
  function alcance(i,adelante){
    var vistos={}, pila=[i], res=[]; vistos[i]=true;
    while(pila.length){ var k=pila.pop(), sig=adelante?dependientes(k):prec(k);
      for(var a=0;a<sig.length;a++){ var x=sig[a]; if(!vistos[x]){ vistos[x]=true; res.push(x); pila.push(x); } } }
    return res;
  }
  // El valor que se ve de una celda: lo escrito en la caja del dato, o el texto del resultado sin su nombre («D/C = 0.63» → 0.63).
  function valor(i){
    var e=el(i); if(!e) return '?';
    var t=String((e.tagName==='INPUT'||e.tagName==='SELECT')?e.value:e.textContent).trim();
    var m=/^[^=\d]{1,14}=\s*([-−+]?[\d.,]+(?:[eE][-+]?\d+)?%?(?:\s*[^\d\s=]{1,8})?)$/.exec(t);
    return m?m[1]:t;
  }
  // En la formula con valores, el numero sin su unidad («6.167 t/m» → 6.167); un texto, entre comillas.
  var NUM=/^([-−+]?[\d.,]*\d(?:[eE][-+]?\d+)?(?:\s*%)?)(?:\s*[^\d\s"=]{1,8})?$/;
  function comoValor(t){
    t=String(t==null?'':t).trim();
    if(t==='') return '(vacío)';
    var m=NUM.exec(t);
    return m?m[1]:/^#/.test(t)?t:'"'+t+'"';
  }

  // ---- La D/C: verde hasta 0.90; ambar de 0.90 a 1.00 (queda poco margen); roja arriba de 1.00 o si la hoja dice que no cumple.
  // Justo 1 y cumple: un requisito que se cumple justo (f'c = 250 contra 250, toda la zapata en contacto), verde.
  function justo(d,e){ return d===1&&!!e&&e.classList.contains('cumple'); }
  function colorDc(d,e){
    if(e&&e.classList.contains('no-cumple')) return 'dc-rojo';
    if(justo(d,e)) return 'dc-verde';
    if(d>1) return e&&e.classList.contains('cumple')?'dc-ambar':'dc-rojo';
    return d>0.9?'dc-ambar':'dc-verde';
  }
  function barra(d,e,chica){
    var ancho=Math.max(2,Math.min(d,1.5)/1.5*100).toFixed(1);
    return '<span class="dc-pista'+(chica?' chica':'')+'"><i class="dc-relleno '+colorDc(d,e)+'" style="width:'+ancho+'%"></i><i class="dc-uno"></i></span>'+
      (chica?'':'<b class="dc-num">'+d.toFixed(2)+'</b>');
  }
  var TIT_DC='D/C: demanda entre capacidad. Verde hasta 0.90; ámbar de 0.90 a 1.00 (queda poco margen); rojo arriba de 1.00 o si la hoja dice que no cumple. La raya es el 1.00. Pulsa para ver de dónde sale.';
  function pintarBarras(){
    R.forEach(function(r){
      var i=r[0], e=el(i); if(!e||r[3]) return;
      var b=$('dc-'+C[i]), d=DC[i];
      if(d==null){ if(b&&b.parentNode) b.parentNode.removeChild(b); return; }
      if(!b){
        b=document.createElement('span'); b.id='dc-'+C[i]; b.setAttribute('data-i',String(i));
        var td=e.closest?e.closest('td'):null;
        b.className='dc-barra'+(td?' en-tabla':'');
        if(td) td.appendChild(b); else if(e.parentNode) e.parentNode.insertBefore(b,e.nextSibling);
      }
      b.title=TIT_DC+' Esta: '+d.toFixed(2)+'.';
      // Si el renglon ya dice su D/C («D/C = 0.63»), la barra va sin el numero.
      var enTabla=b.className.indexOf('en-tabla')>=0, fila=!enTabla&&e.closest?e.closest('.renglon'):null, dicho=false;
      if(fila&&fila.querySelectorAll){ var rs=fila.querySelectorAll('.resultado'); for(var q=0;q<rs.length;q++){ if(rs[q]!==e&&comoValor(rs[q].textContent.replace(/^[^=\d]{1,14}=\s*/,''))===d.toFixed(2)) dicho=true; } }
      b.innerHTML=enTabla?barra(d,e,true):dicho?barra(d,e,true).replace('dc-pista chica','dc-pista'):barra(d,e,false);
    });
  }

  // ---- El estado de la hoja: cuantas revisiones no cumplen y la que gobierna.
  function estado(){
    var s={total:0,malas:[],buenas:0,gob:null,porBloque:{}}, gobMala=null, gobBuena=null, gobJusta=null;
    R.forEach(function(r){
      if(r[3]) return; var e=el(r[0]); if(!e) return;
      var mal=e.classList.contains('no-cumple'), bien=e.classList.contains('cumple'); if(!mal&&!bien) return;
      s.total++; var pb=s.porBloque[r[2]]||(s.porBloque[r[2]]={b:0,m:0});
      if(mal){ s.malas.push(r); pb.m++; } else { s.buenas++; pb.b++; }
      var d=DC[r[0]];
      if(mal){ if(!gobMala||(d!=null&&(DC[gobMala[0]]==null||d>DC[gobMala[0]]))) gobMala=r; }
      else if(d!=null&&justo(d,e)){ if(!gobJusta) gobJusta=r; }
      else if(d!=null&&(!gobBuena||d>DC[gobBuena[0]])) gobBuena=r;
    });
    // Gobierna la que no cumple con mayor D/C; si todas cumplen, la de mayor D/C (un requisito que se
    // cumple justo, D/C = 1, solo si no hay otra).
    s.gob=gobMala||gobBuena||gobJusta;
    return s;
  }
  function etiquetaGob(r){
    var d=DC[r[0]], e=el(r[0]);
    return '<button type="button" class="eh-gob" data-i="'+r[0]+'" title="pulsa para ir a la revisión">'+esc(r[1])+'</button> '+
      (d!=null?barra(d,e,false):'<b class="eh-i-e">'+esc(e?e.textContent:'')+'</b>');
  }
  function pintarEstado(){
    var s=estado(), caja=$('estado'); if(!caja) return s;
    var mueve=$('eh-mueve'), ir=$('eh-ir'), tx=$('eh-texto'), lb=$('eh-lista-b');
    caja.hidden=!s.total&&(!mueve||mueve.hidden);
    var ok=!s.malas.length;
    caja.className='estado-hoja '+(s.total?(ok?'eh-cumple':'eh-no-cumple'):'eh-sin');
    if(ir){ ir.hidden=!s.total; ir.textContent=ok?'CUMPLE':'NO CUMPLE'; ir.title=ok?'pulsa para ir a la revisión que gobierna':'pulsa para ir a la primera revisión que no cumple'; }
    if(lb) lb.hidden=!s.total;
    if(tx){
      var h=!s.total?'':ok?(s.total===1?'La revisión cumple':'Las '+s.total+' revisiones cumplen'):(s.malas.length+' de '+s.total+(s.total===1?' revisión no cumple':' revisiones no cumplen'));
      if(s.gob) h+=' · gobierna '+etiquetaGob(s.gob);
      tx.innerHTML=h;
    }
    var lista=$('eh-lista');
    if(lista&&!lista.hidden) pintarLista();
    return s;
  }
  function pintarLista(){
    var lista=$('eh-lista'); if(!lista) return;
    var todas=R.filter(function(r){ if(r[3]) return false; var e=el(r[0]); return e&&(e.classList.contains('cumple')||e.classList.contains('no-cumple')); });
    todas.sort(function(a,b){ var ma=el(a[0]).classList.contains('no-cumple')?1:0, mb=el(b[0]).classList.contains('no-cumple')?1:0;
      if(ma!==mb) return mb-ma; return (DC[b[0]]==null?-1:DC[b[0]])-(DC[a[0]]==null?-1:DC[a[0]]); });
    var h='', max=80;
    todas.slice(0,max).forEach(function(r){ var e=el(r[0]), mal=e.classList.contains('no-cumple');
      h+='<button type="button" class="eh-item'+(mal?' mal':'')+'" data-i="'+r[0]+'"><span class="eh-i-t">'+esc(r[1])+'</span>'+
         '<span class="eh-i-s">'+esc(titulo(r[2]))+'</span>'+(DC[r[0]]!=null?'<span>'+barra(DC[r[0]],e,false)+'</span>':'<b class="eh-i-e">'+esc(e.textContent)+'</b>')+'</button>'; });
    if(todas.length>max) h+='<div class="eh-mas">… y '+(todas.length-max)+' más</div>';
    lista.innerHTML=h;
  }

  // ---- El indice: cuantas revisiones cumplen y cuantas no en cada apartado, y el que se esta viendo.
  function pintarIndice(s){
    SEC.forEach(function(x){
      var c=$('c-'+x[0]); if(!c) return; var pb=s.porBloque[+x[0].slice(1)];
      c.innerHTML=pb?((pb.b?'<span class="ap-b" title="'+pb.b+(pb.b===1?' revisión cumple':' revisiones cumplen')+'">'+pb.b+'</span>':'')+(pb.m?'<span class="ap-m" title="'+pb.m+(pb.m===1?' revisión no cumple':' revisiones no cumplen')+'">'+pb.m+'</span>':'')):'';
    });
  }
  var activo=null;
  function entrada(id){ return document.querySelector('.ap[data-a="'+id+'"]'); }
  function apartadoAlaVista(){
    // El que empieza arriba de la barra de estado (o de los 110 px a donde lo lleva el indice, por su scroll-margin).
    var mejor=null, tope=$('estado'), y0=Math.max((tope&&!tope.hidden&&tope.getBoundingClientRect?tope.getBoundingClientRect().bottom:0)+24,110);
    for(var k=0;k<SEC.length;k++){ var s=$(SEC[k][0]); if(!s||!s.getBoundingClientRect) continue; if(s.getBoundingClientRect().top<=y0) mejor=SEC[k][0]; else break; }
    if(!mejor&&SEC.length) mejor=SEC[0][0];
    if(mejor===activo) return activo;
    if(activo){ var a=entrada(activo); if(a) a.classList.remove('activa'); }
    activo=mejor;
    if(activo){ var b=entrada(activo); if(b) b.classList.add('activa'); }
    return activo;
  }

  // ---- En el bloque RESULTADO de la hoja, la revision que gobierna.
  function pintarGobierna(s){
    var g=$('gobierna');
    if(!g){
      if(!s.total) return;
      var tarjetas=document.querySelectorAll('section.tarjeta'), destino=null;
      for(var k=0;k<tarjetas.length;k++){ var h2=tarjetas[k].querySelector('h2'); if(h2&&/^\s*RESULTADOS?\b/i.test(h2.textContent)){ destino=tarjetas[k]; break; } }
      if(!destino) return;
      // Si la hoja ya dice cual gobierna (ZAPATA AISLADA), no se repite.
      var ya=destino.querySelectorAll('.etiqueta');
      for(var q=0;q<ya.length;q++){ if(/gobierna/i.test(ya[q].textContent)) return; }
      g=document.createElement('div'); g.id='gobierna'; g.className='renglon gobierna'; destino.appendChild(g);
    }
    g.innerHTML='<div class="etiqueta">Revisión que gobierna</div><div class="valores">'+(s.gob?etiquetaGob(s.gob):'<span class="fijo">—</span>')+'</div>'+
      (s.gob?'<div class="nota">'+esc(titulo(s.gob[2]))+(titulo(s.gob[2])?' · ':'')+(s.malas.length?'la que no cumple con mayor D/C':'la de mayor D/C')+'; pulsa para ir a ella</div>':'');
  }

  // ---- A una celda: se desplaza, la resalta un momento y, si es un dato, le pone el foco.
  function irA(i,foco){
    var e=el(i); if(!e) return;
    var fila=(e.closest&&(e.closest('.renglon')||e.closest('tr')))||e;
    // Arriba (bajo la barra de estado): el panel de abajo no la tapa.
    if(fila.scrollIntoView) fila.scrollIntoView({block:'start',behavior:'smooth'});
    fila.classList.remove('senalado'); void fila.offsetWidth; fila.classList.add('senalado');
    setTimeout(function(){ fila.classList.remove('senalado'); },1900);
    if(foco&&e.focus){ try{ e.focus({preventScroll:true}); }catch(x){ e.focus(); } }
  }

  // ---- «¿De donde sale?»: la formula en palabras, con los valores de ahora, la nota y lo que usa.
  var abierto=null, historia=[];
  // Una referencia de la formula: con su nombre corto (un boton que lleva a ella) o con su valor de ahora.
  function referencia(r,conValores){
    if(typeof r==='string'){
      var v=XV[r];
      return conValores?esc(v==null||v===''?X[r]:comoValor(v)):'<span class="ex-aux" title="'+esc(X[r]+(v!=null?' = '+v:''))+'">'+esc(X[r])+'</span>';
    }
    var i=Array.isArray(r)?r[0]:r, fila=Array.isArray(r)?S(r[1]):null;
    if(conValores) return esc(comoValor(valor(i)));
    return '<button type="button" class="ex-ref'+(esDato(i)?' dato-ref':'')+'" data-i="'+i+'" title="'+esc(nombre(i)+' = '+valor(i)+(unidad(i)&&valor(i).indexOf(unidad(i))<0?' '+unidad(i):''))+'">'+
      esc(sim(i))+(fila?'<small>['+esc(fila)+']</small>':'')+'</button>';
  }
  function pieza(p,refs,conValores){ return typeof p==='string'?esc(p):referencia(refs[p],conValores); }
  function conUnidad(i){ var v=valor(i), u=unidad(i); return u&&v.indexOf(u)<0?v+' '+u:v; }
  function marcar(i,si){
    var e=el(i); if(!e) return; e.classList[si?'add':'remove']('ex-sel');
    var f=F[i]; if(!f) return;
    f[1].forEach(function(r){ if(typeof r==='string') return; var x=el(Array.isArray(r)?r[0]:r); if(x) x.classList[si?'add':'remove']('ex-usa'); });
  }
  function guardar(i){ try{ if(window.sessionStorage){ if(i==null) sessionStorage.removeItem('cadlink-explica'); else sessionStorage.setItem('cadlink-explica',EX.h+'|'+C[i]); } }catch(x){} }
  // «refresco»: se vuelve a pintar con los valores nuevos (si estaba plegado, sigue plegado).
  function mostrar(i,apilar,refresco){
    var caja=$('explica'), cuerpo=$('ex-cuerpo'); if(!caja||!cuerpo||C[i]==null) return;
    if(abierto!=null){ marcar(abierto,false); if(apilar&&abierto!==i) historia.push(abierto); }
    abierto=i; marcar(i,true);
    var e=el(i), f=F[i], tit=$('ex-titulo'), atras=$('ex-atras');
    if(tit){ tit.textContent=nombre(i); tit.title=nombre(i); }
    if(atras) atras.hidden=!historia.length;
    var res=conUnidad(i), h='', fz=FZ[i], w=e&&e.dataset&&e.dataset.auto?$('z'+C[i]):null, forzada=!!w&&w.classList.contains('forzada');
    // Una formula del libro que se puede forzar: automatico (la formula, como un resultado) o escrita a mano (la que era).
    if(w&&forzada){
      f=null;
      var mz=w.querySelector('.fz-marca'), dar=mz?/daría (.*)$/.exec(mz.textContent):null;
      h+='<p class="ex-nota"><b>Escrito a mano</b>: '+esc(sim(i))+' = <b>'+esc(res)+'</b>, encima de la fórmula del libro. La fórmula era:</p>';
      if(fz&&T[fz[0]]) h+='<div class="ex-formula"><span class="ex-lado">'+esc(sim(i))+' =</span><pre class="ex-pre">'+T[fz[0]].map(function(p){ return pieza(p,fz[1],false); }).join('')+'</pre>'+
        (dar?'<span class="ex-lado">=</span><pre class="ex-pre ex-res">'+esc(dar[1])+'</pre>':'')+'</div>';
      h+='<p class="ex-nota"><span class="ex-tenue">'+esc(e.dataset.auto)+'</span>'+(dar?' · con los datos de ahora daría <b>'+esc(dar[1])+'</b>':'')+
        ' <button type="button" class="fz-volver" data-i="'+esc(C[i])+'" style="display:inline-block">↺ automático</button></p>';
    } else if(f&&T[f[0]]){
      var t=T[f[0]], refs=f[1];
      var nombres=t.map(function(p){ return pieza(p,refs,false); }).join(''), valores=t.map(function(p){ return pieza(p,refs,true); }).join('');
      h+='<div class="ex-formula"><span class="ex-lado">'+esc(sim(i))+' =</span><pre class="ex-pre">'+nombres+'</pre>';
      if(refs.length) h+='<span class="ex-lado">=</span><pre class="ex-pre ex-valores">'+valores+'</pre>';
      h+='<span class="ex-lado">=</span><pre class="ex-pre ex-res">'+esc(res)+'</pre></div>';
    } else if(e&&e.dataset&&e.dataset.origen){
      // FSit y FRes de ESPECTRO (ER): los pone CadLink como PRODISIS (RespuestaEnRocaDeHoja); la fórmula de la hoja queda en la plantilla.
      h+='<p class="ex-nota">'+esc(sim(i))+' = <b>'+esc(res)+'</b>, '+esc(e.dataset.origen)+': CadLink lo calcula con la a0r, la c y el tipo de terreno (arriba, en «Respuesta en roca de PRODISIS», está de dónde sale) y lo pone en tu copia del libro, encima de la fórmula de la tabla de la hoja; la plantilla no cambia.</p>';
    } else {
      h+='<p class="ex-nota">'+esc(sim(i))+' = <b>'+esc(res)+'</b>. Esta celda no tiene fórmula en la hoja: es un dato, un valor fijo o lo escribió una macro.</p>';
    }
    if(w&&!forzada) h+='<p class="ex-nota"><b>Automático</b>: lo calcula la fórmula del libro. Escribe un valor en la caja para forzarlo, como en Excel; «↺ automático» vuelve a poner la fórmula.</p>';
    if(e&&e.dataset&&e.dataset.antes!=null) h+='<p class="ex-antes">Antes del último dato: '+esc(e.dataset.antes)+'</p>';
    var fila=e&&e.closest?e.closest('.renglon'):null, nota=fila&&fila.querySelector?fila.querySelector('.nota'):null;
    if(nota&&nota.textContent) h+='<p class="ex-nota"><span class="ex-rot">Nota de la hoja:</span>'+esc(nota.textContent)+'</p>';
    if(ES[i]&&DC[i]!=null) h+='<p class="ex-nota"><span class="ex-rot">D/C:</span><span class="dc-barra">'+barra(DC[i],e,false)+'</span> <span class="ex-tenue">'+
      (justo(DC[i],e)?'justo 1: un requisito que se cumple justo (un mínimo o una condición); no cuenta para la que gobierna':'de la comparación que decide si cumple')+'</span></p>';
    if(f&&f[1].length){
      h+='<div class="ex-rot">Lo que usa</div><ul class="ex-usa-l">';
      var vistos={};
      f[1].forEach(function(r){
        if(typeof r==='string'){ if(vistos[r]) return; vistos[r]=1;
          h+='<li><span class="ex-aux">'+esc(X[r])+'</span> = '+(XV[r]==null?'<span class="ex-tenue">(con el libro abierto en Excel, CadLink no lo sabe)</span>':'<b>'+esc(XV[r])+'</b>')+
             ' <span class="ex-tenue">· no está en la app (otra hoja o una celda oculta)</span></li>'; return; }
        var k=Array.isArray(r)?r[0]:r; if(vistos['c'+k]) return; vistos['c'+k]=1;
        // El nombre completo, sin repetir el simbolo si el simbolo es su principio.
        var resto=nombre(k).indexOf(sim(k))===0?nombre(k).slice(sim(k).length).replace(/^[\s,:]+/,''):nombre(k);
        h+='<li>'+referencia(r,false)+(resto?' <span class="ex-tenue">'+esc(resto)+'</span>':'')+' = <b>'+esc(conUnidad(k))+'</b>'+
           (esDato(k)?' <button type="button" class="ex-ir" data-i="'+k+'">ir al dato</button>':(F[k]?' <button type="button" class="ex-ref ex-mas" data-i="'+k+'">¿de dónde sale?</button>':''))+'</li>';
      });
      h+='</ul>';
    }
    var datos=alcance(i,false).filter(esDato);
    if(datos.length){
      datos.sort(function(a,b){ return a-b; });
      h+='<div class="ex-rot">Depende de '+datos.length+(datos.length===1?' dato':' datos')+' de esta hoja (también de forma indirecta)</div><div class="ex-datos">'+
        datos.map(function(k){ return '<button type="button" class="ex-ir ex-chip" data-i="'+k+'" title="'+esc(nombre(k))+'">'+esc(sim(k))+' = '+esc(valor(k))+'</button>'; }).join('')+'</div>';
    }
    cuerpo.innerHTML=h; caja.hidden=false; if(!refresco) caja.classList.remove('plegado'); guardar(i);
  }
  function cerrar(){
    var caja=$('explica'); if(caja) caja.hidden=true;
    if(abierto!=null) marcar(abierto,false);
    abierto=null; historia=[]; guardar(null);
  }

  // ---- Lo que mueve un dato: con el foco en el, se marcan los resultados y las revisiones que dependen de el.
  // «ultimoDato»: el que se escribio y todavia no llega su calculo (para decir «cambió con…»).
  var marcados=[], ultimoDato=null;
  function limpiarMarcas(){
    marcados.forEach(function(x){ x.classList.remove('afectado'); });
    marcados=[];
    SEC.forEach(function(x){ var a=entrada(x[0]); if(a) a.classList.remove('ap-afectado'); });
    var m=$('eh-mueve'); if(m){ m.textContent=''; m.hidden=true; }
    pintarEstado();
  }
  function marcarDependientes(i){
    limpiarMarcas();
    var deps=alcance(i,true), n=0, revs=0, bloques={};
    deps.forEach(function(k){ var e=el(k); if(!e||esDato(k)) return; n++; e.classList.add('afectado'); marcados.push(e);
      var fila=e.closest?(e.closest('.renglon')||e.closest('tr')):null; if(fila&&marcados.indexOf(fila)<0){ fila.classList.add('afectado'); marcados.push(fila); }
      if(ES[k]&&!esResumen(k)) revs++; bloques[bloque(k)]=true; });
    Object.keys(bloques).forEach(function(b){ var a=entrada('a'+b); if(a) a.classList.add('ap-afectado'); });
    var m=$('eh-mueve');
    if(m){ m.hidden=false; m.textContent=n?('«'+sim(i)+'» mueve '+n+(n===1?' resultado':' resultados')+(revs?' y '+revs+(revs===1?' revisión':' revisiones'):'')+' de esta hoja: van marcados en azul, y sus apartados en el índice')
                                         :('Ningún resultado de esta hoja depende de «'+sim(i)+'»'); }
    pintarEstado();
  }
  var resumenes={}; R.forEach(function(r){ if(r[3]) resumenes[r[0]]=true; });
  function esResumen(k){ return !!resumenes[k]; }

  // ---- Lo que cambio con el ultimo dato: destella y, con el raton encima, dice lo que valia antes.
  var cambiados=[];
  function alCambiar(v,antes){
    var nuevos=[];
    Object.keys(v||{}).forEach(function(id){
      var n=v[id];
      if(X[id]!==undefined){ XV[id]=n&&n.t; return; }
      var i=porId[id];
      if(i!=null&&n&&Object.prototype.hasOwnProperty.call(n,'r')){ if(n.r==null) delete DC[i]; else DC[i]=n.r; }
      if(antes[id]!==undefined){ var e=$(id); if(e&&e.textContent!==antes[id]) nuevos.push([e,antes[id]]); }
    });
    if(nuevos.length){
      cambiados.forEach(function(x){ x.classList.remove('cambiado'); if(x.dataset) delete x.dataset.antes; if(x.removeAttribute) x.removeAttribute('title'); });
      cambiados=[];
      var por=ultimoDato!=null?' · cambió con «'+sim(ultimoDato)+'»':'';
      ultimoDato=null;
      nuevos.forEach(function(x){ var e=x[0]; e.classList.add('cambiado'); e.classList.remove('destello');
        if(e.dataset) e.dataset.antes=x[1]; e.title='antes: '+x[1]+por; cambiados.push(e); });
      // Un solo reflujo para que el destello vuelva a empezar en todas, y un solo reloj para quitarlo (con
      // uno por celda, las 1 800 del espectro tardaban 0.2 s en ponerse).
      void document.body.offsetWidth;
      var destellan=nuevos.map(function(x){ x[0].classList.add('destello'); return x[0]; });
      setTimeout(function(){ destellan.forEach(function(e){ e.classList.remove('destello'); }); },1500);
    }
    refrescar();
    if(abierto!=null) mostrar(abierto,false,true);
  }
  function refrescar(){ pintarBarras(); var s=pintarEstado(); pintarIndice(s); pintarGobierna(s); return s; }

  // ---- Los manejadores: uno para toda la pagina.
  document.addEventListener('click',seguro(function(ev){
    var t=ev.target; if(!t||!t.closest) return;
    var b, k;
    if((b=t.closest('#ex-cerrar'))){ cerrar(); return; }
    if((b=t.closest('.fz-marca'))){ k=porId[b.getAttribute('data-i')]; if(k!=null) mostrar(k,false); return; }
    if(!t.closest('button')&&(b=t.closest('.ex-cabeza'))){ var ex=$('explica'); if(ex) ex.classList.toggle('plegado'); return; }
    if((b=t.closest('#ex-atras'))){ if(historia.length) mostrar(historia.pop(),false); return; }
    if((b=t.closest('.ex-ir'))){ irA(+b.getAttribute('data-i'),true); return; }
    if((b=t.closest('.ex-ref'))){ k=+b.getAttribute('data-i'); if(esDato(k)) irA(k,true); else mostrar(k,true); return; }
    if((b=t.closest('.eh-gob'))||(b=t.closest('.eh-item'))){ irA(+b.getAttribute('data-i'),false); var l=$('eh-lista'); if(l&&b.classList.contains('eh-item')) l.hidden=true; return; }
    if((b=t.closest('#eh-ir'))){ var s=estado(), r=s.malas[0]||s.gob; if(r) irA(r[0],false); return; }
    if((b=t.closest('#eh-lista-b'))){ var lista=$('eh-lista'); if(lista){ lista.hidden=!lista.hidden; b.setAttribute('aria-expanded',lista.hidden?'false':'true'); if(!lista.hidden) pintarLista(); } return; }
    if((b=t.closest('.ap'))){ var sec=$(b.getAttribute('data-a')); if(sec&&sec.scrollIntoView) sec.scrollIntoView({block:'start',behavior:'smooth'}); return; }
    if((b=t.closest('.dc-barra'))&&b.getAttribute('data-i')!=null){ mostrar(+b.getAttribute('data-i'),false); return; }
    if((b=t.closest('.resultado'))||(b=t.closest('.insignia'))){ k=porId[b.id]; if(k!=null) mostrar(k,false); return; }
  }));
  document.addEventListener('focusin',seguro(function(ev){
    var t=ev.target; if(!t||!t.classList||!t.classList.contains('dato')) return;
    var i=porId[t.id];
    if(i!=null) marcarDependientes(i);
    else { limpiarMarcas(); var m=$('eh-mueve'); if(m){ m.hidden=false; m.textContent='Ningún resultado de esta hoja depende de este dato'; } pintarEstado(); }
  }));
  function escrito(ev){ var t=ev.target; if(t&&t.classList&&t.classList.contains('dato')&&porId[t.id]!=null) ultimoDato=porId[t.id]; }
  document.addEventListener('input',seguro(escrito));
  document.addEventListener('change',seguro(escrito));
  document.addEventListener('focusout',seguro(function(ev){ var t=ev.target; if(t&&t.classList&&t.classList.contains('dato')) limpiarMarcas(); }));
  document.addEventListener('keydown',seguro(function(ev){ if(ev.key==='Escape'&&abierto!=null&&!(ev.target&&ev.target.classList&&ev.target.classList.contains('dato'))) cerrar(); }));
  var esperaScroll=null;
  window.addEventListener('scroll',function(){ if(esperaScroll) return; esperaScroll=setTimeout(seguro(function(){ esperaScroll=null; apartadoAlaVista(); }),60); });

  // CadLink manda los valores nuevos: antes de pintarlos se guarda lo que se veia (para el destello y el «antes»).
  var anterior=window.cadlink;
  window.cadlink=function(v){
    var antes={};
    try{ Object.keys(v||{}).forEach(function(id){ var e=$(id); if(e&&e.classList&&!e.classList.contains('dato')&&porId[id]!=null) antes[id]=e.textContent; }); }catch(x){ ERR.push(String(x&&x.message||x)); }
    if(anterior) anterior(v);
    seguro(alCambiar)(v,antes);
  };

  // Para las pruebas (tools/prueba-memorias/js/pagina.js).
  window.__interactiva={ estado:estado, mostrar:function(id){ mostrar(porId[id],false); }, cerrar:cerrar, abierto:function(){ return abierto==null?null:C[abierto]; },
    dependientes:function(id){ return alcance(porId[id],true).map(function(k){ return C[k]; }); },
    precedentes:function(id){ return alcance(porId[id],false).map(function(k){ return C[k]; }); },
    dc:function(id){ return DC[porId[id]]; }, alaVista:apartadoAlaVista };

  seguro(function(){
    C.forEach(function(id,i){ if(F[i]){ var e=$(id); if(e&&e.classList&&!e.classList.contains('dato')) e.classList.add('exp'); } });
    refrescar(); apartadoAlaVista();
    var g=window.sessionStorage&&sessionStorage.getItem('cadlink-explica');
    if(g&&g.indexOf(EX.h+'|')===0&&porId[g.slice(EX.h.length+1)]!=null) mostrar(porId[g.slice(EX.h.length+1)],false);
  })();
})();
""";
}
