using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL REFUERZO DEL MURO EN LA VISTA DE LA HOJA (HTML)
//
//  El recuadro «Refuerzo del muro» va en el apartado de su ancla (RefuerzoDeHoja): su titulo, una
//  lamina por refuerzo (los dibujos de DibujoDeRefuerzo, en SVG con SvgDeEscena, cada uno sobre papel
//  blanco tambien con la app en oscuro: el dibujo es papel, como en STRUCTURAL DESIGN), las notas de la
//  norma con su CUMPLE / NO CUMPLE, la leyenda de colores y lo que no se pudo leer. Al pulsar un dibujo
//  se ve a todo lo ancho (y al pulsarlo otra vez, vuelve).
//
//  CAMBIA AL ESCRIBIR. El dibujo no va en la firma de la app (solo el renglon de su ancla y, en DATOS,
//  la opcion de E69): cuando su huella cambia (otra malla, otra separacion, otro castillo...), Valores
//  manda {refuerzo: {h}} con lo de adentro del recuadro y la pagina lo pone en el (id «rmu»), sin volver
//  a cargar. El script de este archivo va despues del de la pagina y envuelve su window.cadlink:
//  atiende «refuerzo» y le pasa lo demas, asi que el de la pagina no cambia. La clave no es el id de
//  nada en la pagina: si la envoltura faltara, el de la pagina la ignora y el recuadro se queda como
//  estaba (no se borra).
//
//  LA OPCION, CON BOTONES. La vista de la hoja muestra el renglon de E69 como nota (tiene varios textos),
//  sin su lista. En DATOS el recuadro lleva un boton por cada opcion de la lista del libro: manda
//  {f, c, v} como cualquier dato (CadLink escribe E69, corre el Worksheet_Change de DATOS como Excel y
//  rehace la pagina, porque la opcion va en la firma). En las hojas CS solo se dice que se elige en DATOS.
//
//  El marco y los textos fuera del papel llevan la paleta de STRUCTURAL DESIGN del tema de la app
//  (index.css), como el resto de la pagina.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class RefuerzoHtml
{
    /// <summary>El id del recuadro en la pagina.</summary>
    public const string Id = "rmu";

    /// <summary>La clave del recuadro en GeneradorApp.Valores (y en sus «anteriores»): no es el id de nada en la pagina.</summary>
    public const string Clave = "refuerzo";

    private static readonly object Candado = new();

    // Lo ultimo que se escribio, por su huella: la pagina y el primer Valores de la ventana piden el mismo.
    private static (string Huella, string Html)? _ultimo;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>El recuadro completo, para la pagina.</summary>
    public static string Bloque(RefuerzoMuroApp parte) =>
        "<div class=\"refuerzo\" id=\"" + Id + "\">" + Contenido(parte) + "</div>";

    /// <summary>
    /// Agrega a los valores de la pagina el recuadro, si cambio su huella (o siempre, sin <paramref name="anteriores"/>).
    /// </summary>
    public static void Valores(RefuerzoMuroApp parte, IDictionary<string, object> res, Dictionary<string, string>? anteriores)
    {
        if (anteriores is not null)
        {
            if (anteriores.TryGetValue(Clave, out var ya) && ya == parte.Huella)
            {
                return;
            }

            anteriores[Clave] = parte.Huella;
        }

        res[Clave] = new { h = Contenido(parte) };
    }

    /// <summary>Lo de adentro del recuadro: el titulo, las laminas, la leyenda y las notas.</summary>
    public static string Contenido(RefuerzoMuroApp parte)
    {
        lock (Candado)
        {
            if (_ultimo is { } u && u.Huella == parte.Huella)
            {
                return u.Html;
            }
        }

        string html;

        try
        {
            html = Escribir(parte);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException or IndexOutOfRangeException or NullReferenceException)
        {
            // Un dibujo que no se pudo armar no tumba la pagina: se dice.
            html = Cabeza(parte) + "<div class=\"rm-aviso\">No se pudo dibujar " + (parte.Trabe is null ? "el refuerzo del muro" : "el armado de la trabe") + ": "
                   + H(ex.Message) + "</div>";
        }

        lock (Candado)
        {
            _ultimo = (parte.Huella, html);
        }

        return html;
    }

    private static string Cabeza(RefuerzoMuroApp parte) =>
        "<div class=\"rm-cabeza\"><span class=\"rm-titulo\">" + H(parte.Titulo) + "</span><span class=\"rm-sub\">" + H(parte.Subtitulo) + "</span></div>"
        + Opciones(parte);

    /// <summary>
    /// En DATOS, un boton por cada opcion de E69 (los textos de la lista del libro), el de la opcion que esta oprimido.
    /// Cada uno escribe la celda con {f, c, v}, como una caja de datos.
    /// </summary>
    private static string Opciones(RefuerzoMuroApp parte)
    {
        if (parte.CeldaOpcionEnLaHoja is not { } celda || parte.OpcionesDeLaCelda.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder("<div class=\"rm-eleccion\"><span class=\"rm-eleccion-rotulo\">Refuerzo horizontal que se dibuja (")
            .Append(H(parte.CeldaDeLaOpcion)).Append("):</span><span class=\"rm-opciones\" role=\"group\" aria-label=\"Refuerzo horizontal (")
            .Append(H(parte.CeldaDeLaOpcion)).Append(")\">");

        foreach (var texto in parte.OpcionesDeLaCelda)
        {
            var activa = DeLaOpcion(texto) == parte.Opcion;
            sb.Append("<button type=\"button\" class=\"rm-opcion").Append(activa ? " activa" : string.Empty).Append("\" aria-pressed=\"")
              .Append(activa ? "true" : "false").Append("\" data-f=\"").Append(celda.Fila.ToString(CultureInfo.InvariantCulture))
              .Append("\" data-c=\"").Append(celda.Columna.ToString(CultureInfo.InvariantCulture)).Append("\" data-v=\"").Append(H(texto)).Append("\">")
              .Append(H(Capital(texto.Trim()))).Append("</button>");
        }

        return sb.Append("</span></div>").ToString();
    }

    /// <summary>La opcion de un texto de la lista (como RefuerzoDeHoja: lo que no es varillas ni ambos es malla).</summary>
    private static RefuerzoHorizontalDeMuro DeLaOpcion(string texto) => RefuerzoDeHoja.Normal(texto) switch
    {
        var n when n.StartsWith("VARILLAS", StringComparison.Ordinal) => RefuerzoHorizontalDeMuro.VarillasEnJuntas,
        "AMBOS" => RefuerzoHorizontalDeMuro.Ambos,
        _ => RefuerzoHorizontalDeMuro.Malla,
    };

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();

    private static string Escribir(RefuerzoMuroApp parte)
    {
        var sb = new StringBuilder(256 * 1024);
        sb.Append(Cabeza(parte));

        if (parte.Aviso is { } aviso)
        {
            sb.Append("<div class=\"rm-aviso\">").Append(H(aviso)).Append("</div>");
        }

        foreach (var lamina in DibujoDeRefuerzo.Laminas(parte))
        {
            sb.Append("<section class=\"rm-lamina\" data-clave=\"").Append(H(lamina.Clave)).Append("\"><div class=\"rm-lamina-titulo\">")
              .Append(H(lamina.Titulo)).Append("</div><div class=\"rm-dibujos\">");

            foreach (var d in lamina.Dibujos)
            {
                sb.Append("<figure class=\"rm-dibujo\"><div class=\"rm-papel\" title=\"Pulsa para verlo a todo lo ancho\">")
                  .Append(EnLinea(SvgDeEscena.Escribir(d.Escena), d.Descripcion))
                  .Append("</div><figcaption>").Append(H(d.Titulo)).Append("</figcaption></figure>");
            }

            sb.Append("</div><ul class=\"rm-notas\">");

            foreach (var n in lamina.Notas)
            {
                sb.Append("<li>");

                if (n.Estado.Length > 0)
                {
                    sb.Append("<span class=\"insignia ").Append(n.Estado).Append("\">").Append(n.Estado == "cumple" ? "CUMPLE" : "NO CUMPLE").Append("</span> ");
                }

                sb.Append(H(n.Texto)).Append("</li>");
            }

            sb.Append("</ul></section>");
        }

        Leyenda(sb, parte);

        if (parte.MurosQueLoNecesitan is { } muros)
        {
            sb.Append("<p class=\"rm-nota\">")
              .Append(H(muros.Count == 0
                  ? $"Ninguno de los {parte.MurosDelNivel} muros de este nivel necesita refuerzo horizontal (sin refuerzo, Vu no pasa de VmR)."
                  : $"Lo necesitan {muros.Count} de los {parte.MurosDelNivel} muros de este nivel (sin refuerzo, Vu > VmR: «DECISIÓN SIN REFUERZO» = NO PASA): "
                    + string.Join(", ", muros.Take(60)) + (muros.Count > 60 ? $" y {muros.Count - 60} más." : ".")))
              .Append("</p>");
        }

        foreach (var nota in parte.Notas)
        {
            sb.Append("<p class=\"rm-nota rm-lectura\">").Append(H(nota)).Append("</p>");
        }

        if (parte.Trabe is { } trabe)
        {
            sb.Append("<p class=\"rm-nota\">").Append(H(NotaDeLaTrabe(trabe))).Append("</p>");
            return sb.ToString();
        }

        sb.Append("<p class=\"rm-nota\">").Append(H(parte.Mamposteria is { } m
            ? $"Cotas en cm. Muro típico: las medidas por omisión de DATOS (espesor, castillos) y el refuerzo de {(m.HojaDelRefuerzo.Length > 0 ? m.HojaDelRefuerzo : "la hoja CS")} " +
              $"(renglones 7 y 8), que es el de todos los muros del nivel; el largo es el mayor que permite la norma entre castillos. Cambia al escribir un dato; " +
              (parte.CeldaOpcionEnLaHoja is null
                  ? $"el refuerzo que se dibuja se elige en {parte.CeldaDeLaOpcion}."
                  : $"el refuerzo que se dibuja se elige con los botones de arriba (escriben en {parte.CeldaDeLaOpcion} una opción de su lista).")
            : "Cotas en cm. Con las varillas de la hoja (_ARMADO) y el arreglo de estribos y grapas que revisa; cambia al escribir un dato.")).Append("</p>");
        return sb.ToString();
    }

    /// <summary>Lo que dice el pie del recuadro de la trabe: de donde sale lo dibujado.</summary>
    private static string NotaDeLaTrabe(TrabeDeConcreto t) =>
        "Cotas en cm. Con los datos de la hoja: GEOMETRÍA, el estribo, las corridas, los bastones con sus longitudes desde el paño " +
        "(BASTONES: CORTES Y LONGITUDES), la separación final de los estribos y la piel" + (t.PielPorCara > 0 ? string.Empty : " (no lleva)") +
        ". Cambia al escribir un dato.";

    /// <summary>La leyenda de los colores del dibujo, sobre el mismo papel.</summary>
    private static void Leyenda(StringBuilder sb, RefuerzoMuroApp parte)
    {
        var piezas = new List<(string Color, string Texto, bool Relleno)>();

        if (parte.Trabe is { } trabe)
        {
            // Los colores del detallado de vigas de STRUCTURAL DESIGN (PaletaDeTrabe).
            piezas.Add(("#dcdee1", "Concreto", true));
            piezas.Add(("#a3181f", "Corridas (en los cortes, anillos)", false));
            piezas.Add(("#1f5fa8", "Bastones (en los cortes, rellenos)", false));
            piezas.Add(("#9aa2ad", "Estribos en el alzado" + (trabe.PielPorCara > 0 ? " y piel" : string.Empty), false));
            piezas.Add(("#3d5ba9", "Estribo en los cortes", false));

            if (trabe.Ramas > 2)
            {
                piezas.Add(("#ce5812", "Grapas", false));
            }

            piezas.Add(("#29a9d6", "Cortes A, B y C", false));
        }
        else
        {
            if (parte.Mamposteria is not null)
            {
                piezas.Add(("#dcdee1", "Concreto (castillos y dalas)", true));
                piezas.Add(("#f6d3b0", "Mampostería", true));

                if (parte.Opcion != RefuerzoHorizontalDeMuro.VarillasEnJuntas)
                {
                    piezas.Add(("#ebebe8", "Aplanado de mortero", true));
                }
            }
            else
            {
                piezas.Add(("#dcdee1", "Concreto", true));
            }

            piezas.Add(("#a3181f", "Varillas longitudinales (alzado)", false));
            piezas.Add(("#111111", "Varillas cortadas (sección)", false));
            piezas.Add(("#3d5ba9", "Estribos", false));
            piezas.Add(("#4c8630", parte.Mamposteria is not null ? "Refuerzo horizontal: varillas en las juntas o malla" : "Refuerzo horizontal del alma", false));

            if (parte.Concreto is { } c && (c.GrapasEspesor + c.GrapasLargo > 0 || c.GrapasAlma))
            {
                piezas.Add(("#ce5812", "Grapas", false));
            }
        }

        sb.Append("<div class=\"rm-leyenda\">");

        foreach (var (color, texto, relleno) in piezas)
        {
            sb.Append("<span><i class=\"").Append(relleno ? "rm-relleno" : "rm-linea").Append("\" style=\"background:").Append(color).Append("\"></i>")
              .Append(H(texto)).Append("</span>");
        }

        sb.Append("</div>");
    }

    /// <summary>
    /// El SVG del dibujo dentro de la pagina: con su nombre para los lectores de pantalla y sin los id de SvgDeEscena
    /// («fondo», «primitivas»), que se repetirian con varios dibujos en la misma pagina.
    /// </summary>
    private static string EnLinea(string svg, string nombre) =>
        svg.Replace("<svg xmlns=\"http://www.w3.org/2000/svg\"", "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(nombre) + "\"",
                StringComparison.Ordinal)
           .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
           .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);

    /// <summary>
    /// Lo del recuadro, con la paleta de STRUCTURAL DESIGN (index.css) del tema de la app: el marco de cada lamina en el
    /// panel, el titulo en el acento; los dibujos y la leyenda, sobre papel blanco en los dos temas.
    /// </summary>
    public static string Css(bool oscuro)
    {
        var panel = oscuro ? "#1c2128" : "#fbfbfb";          // --sb-panel
        var texto = oscuro ? "#e3e7ec" : "#1f2328";          // --sb-text
        var tenue = oscuro ? "#98a2ae" : "#6b7280";          // --sb-text-dim
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        var marca = oscuro ? "#5b86c4" : "#1c3557";          // --sb-brand
        var tarjeta = oscuro ? "#15191e" : "#ffffff";        // --sb-bg
        var encima = oscuro ? "#2c333c" : "#e8ebef";         // --sb-hover-ui
        var bordeFuerte = oscuro ? "#4a5360" : "#c3c8cf";    // --sb-border-strong
        var aviso = oscuro ? "background:#3a300f;color:#ffe69c;border:1px solid #6b5a1e;" : "background:#fff3cd;color:#664d03;border:1px solid #ffe69c;";
        return $@"
.refuerzo{{margin:8px 0 12px 0;}}
.rm-cabeza{{margin:0 0 6px 0;}}
.rm-titulo{{font-weight:600;color:{texto};}}
.rm-sub{{color:{tenue};margin-left:8px;font-size:12px;}}
.rm-eleccion{{display:flex;flex-wrap:wrap;align-items:center;gap:4px 8px;margin:2px 0 6px 0;}}
.rm-eleccion-rotulo{{color:{tenue};font-size:12px;}}
.rm-opciones{{display:inline-flex;border:1px solid {bordeFuerte};border-radius:6px;overflow:hidden;}}
.rm-opcion{{font:inherit;font-size:12px;line-height:1.3;padding:4px 11px;margin:0;border:0;border-right:1px solid {borde};border-radius:0;background:{tarjeta};color:{texto};cursor:pointer;}}
.rm-opcion:last-child{{border-right:0;}}
.rm-opcion:hover{{background:{encima};}}
.rm-opcion.activa{{background:{marca};color:#ffffff;cursor:default;}}
.refuerzo.calculando .rm-opciones{{opacity:.55;pointer-events:none;}}
.rm-lamina{{background:{panel};border:1px solid {borde};border-radius:8px;padding:8px 10px;margin:8px 0;}}
.rm-lamina-titulo{{font-weight:600;color:{marca};margin:0 0 6px 0;}}
.rm-dibujos{{display:flex;flex-wrap:wrap;gap:10px;align-items:flex-start;}}
.rm-dibujo{{margin:0;max-width:100%;min-width:0;}}
.rm-dibujo.grande{{flex-basis:100%;}}
.rm-papel{{background:#ffffff;border:1px solid {borde};border-radius:6px;padding:4px;overflow:hidden;cursor:zoom-in;}}
.rm-dibujo.grande .rm-papel{{cursor:zoom-out;}}
.rm-papel svg{{display:block;max-width:100%;height:auto;}}
.rm-dibujo.grande .rm-papel svg{{width:100%;}}
.rm-dibujo figcaption{{color:{tenue};font-size:11.5px;margin:3px 0 0 2px;}}
.rm-notas{{margin:8px 0 2px 0;padding-left:18px;font-size:12px;color:{texto};}}
.rm-notas li{{margin:2px 0;}}
.rm-notas .insignia{{font-size:10.5px;padding:1px 6px;}}
.rm-leyenda{{display:flex;flex-wrap:wrap;gap:4px 16px;background:#ffffff;color:#1f2328;border:1px solid {borde};border-radius:6px;padding:5px 9px;font-size:11.5px;margin:8px 0 4px 0;}}
.rm-leyenda i{{display:inline-block;vertical-align:middle;margin:0 6px 2px 0;}}
.rm-leyenda i.rm-linea{{width:18px;height:3px;}}
.rm-leyenda i.rm-relleno{{width:14px;height:10px;border:1px solid #9aa2ad;}}
.rm-nota{{color:{tenue};font-size:11.5px;margin:4px 0 0 0;}}
.rm-aviso{{{aviso}border-radius:6px;padding:8px 10px;margin:4px 0;}}
";
    }

    /// <summary>
    /// El script del recuadro (va despues del de la pagina): envuelve window.cadlink para atender {refuerzo: {h}} y pasa
    /// lo demas a la de la pagina; los botones de la opcion escriben su celda; y un dibujo pulsado se ve a todo lo ancho.
    /// </summary>
    public const string Script = @"<script>
(function(){
  // Mientras CadLink calcula lo que mando un boton de la opcion (o 4 s, si no contesta: estaba ocupado).
  var espera = null;
  function libre(){ clearTimeout(espera); espera = null; var el = document.getElementById('rmu'); if (el) el.classList.remove('calculando'); }
  // CadLink manda el recuadro nuevo en cadlink({refuerzo: {h}}): se pone en el recuadro y lo demas sigue a la funcion de la pagina.
  function poner(){
    var previa = window.cadlink;
    if (previa && previa.__refuerzo) return;
    var nueva = function(v){
      if (v && v.refuerzo){ var el = document.getElementById('rmu'); if (el) el.innerHTML = v.refuerzo.h; delete v.refuerzo; }
      libre();
      return previa ? previa.apply(this, arguments) : undefined;
    };
    nueva.__refuerzo = true;
    window.cadlink = nueva;
  }
  poner();
  window.addEventListener('load', poner);
  document.addEventListener('click', function(e){
    var t = e.target && e.target.closest ? e.target : null;
    if (!t) return;
    // Un boton de la opcion (en DATOS): escribe la celda como cualquier dato; CadLink calcula y rehace la pagina.
    var b = t.closest('button.rm-opcion');
    if (b){
      if (b.classList.contains('activa') || espera) return;
      if (window.chrome && chrome.webview) chrome.webview.postMessage({f:+b.dataset.f, c:+b.dataset.c, v:b.dataset.v});
      var el = document.getElementById('rmu'); if (el) el.classList.add('calculando');
      espera = setTimeout(libre, 4000);
      return;
    }
    // Pulsar un dibujo lo ve a todo lo ancho; pulsarlo otra vez lo regresa.
    var p = t.closest('.rm-papel');
    var f = p ? p.closest('.rm-dibujo') : null;
    if (f) f.classList.toggle('grande');
  });
})();
</script>";
}
