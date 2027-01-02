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
//
//  EL DIAGRAMA DE INTERACCION 3D (las hojas con el bloque CadLink_3D, FiguraDeHoja) va en su
//  apartado con sus botones (FiguraInteraccionHtml): cada boton manda {f, c, v} a una celda de la
//  vista de la hoja, como cualquier dato, y el dibujo nuevo llega en cadlink({f3d: {h}}).
//
//  EL TEMA. Los dibujos del diagrama salen del motor ya pintados con la paleta del tema (la de
//  STRUCTURAL DESIGN, clara u oscura), y la ventana le dice el tema a Html pero no a Valores. Html
//  lo recuerda: es el de la pagina que esta a la vista, y Valores pinta con el. La huella del
//  dibujo lleva el tema; al cambiar el tema la ventana vuelve a escribir la pagina (su firma lleva
//  el tema), y el primer Valores, que corre antes que Html, todavia recuerda el anterior: el dibujo
//  se manda una vez de mas con el dato siguiente, igual al que ya tiene la pagina. Las graficas
//  llevan sus dos colores (el claro y, si el libro lo da en CadLink_Colores, el oscuro) y la pagina
//  elige con el tema que sabe.
//
//  LOS MODOS DE VIBRAR (el libro de modos: ModosDeHoja) van animados en su apartado (ModosHtml), con
//  sus datos en window.__modos y su script despues del de la pagina. Los botones de ModDibujo del
//  libro van dentro de la animacion, con sus mandos, y no arriba de la tarjeta con la clase «macro»:
//  el script de la pagina no los manda a la ventana, y mueven la animacion en la pagina. El modo, el
//  factor y la velocidad de la hoja van en Valores ({modos: {m, f, v}}) cuando cambian. Las paginas
//  sin modos quedan como antes, byte por byte.
//
//  LAS HOJAS DE ESPECTRO DEL LIBRO DE SISMO (SismoDeHoja) llevan el recuadro del analisis sismico
//  (SismoHtml: el mapa de las zonas, la ficha, la curva y el cortante basal), con su estado en
//  window.__sismo y en Valores ({sismo: ...}) cuando cambia, y su script despues del de la pagina.
//
//  LAS TABLAS DE DESPLAZAMIENTOS HORIZONTALES DEL LIBRO DE SISMO (DesplazamientosEnLaVista, ronda 22) llevan cada una su modelo 3D
//  a un lado, deformado por su caso con lo leido de ETABS o SAP2000 (DesplazamientosHtml), y arriba el recuadro de la lectura.
//
//  LO INTERACTIVO (InteractivaHtml, con lo de ExplicacionDeHoja): la barra de estado, el panel de
//  «¿de donde sale?», el indice de los apartados bajo la hoja elegida (cada tarjeta lleva su id, «a3»),
//  la D/C de cada revision y el croquis a un lado de sus datos. Sus datos van en window.__explica y su
//  script en el mismo <script> que el de la pagina, despues de el; con cada calculo, Valores manda
//  ademas la D/C de las revisiones («r») y lo que muestran las celdas que no estan en la app («ax4»).
//  A la ventana no se le manda nada nuevo.
// ============================================================================

public static class GeneradorApp
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // El tema de la ultima pagina escrita: el de la que esta a la vista (ver arriba).
    private static volatile bool _oscuroDeLaPagina;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Id(int f, int c) => "v" + f.ToString(Inv) + "_" + c.ToString(Inv);

    /// <summary>La pagina de la app. «hojas»: las hojas del libro que se pueden elegir.</summary>
    /// <param name="motivoExcel">Por cada macro de un boton: null si la corre CadLink; si no, lo que CadLink todavia no hace de ella (el boton no se manda a Excel).</param>
    public static string Html(AppDeHoja app, string titulo, IReadOnlyList<string> hojas, bool oscuro, string? aviso = null, Func<string, string?>? motivoExcel = null,
        Proyecto.HojaCatalogo? entrada = null)
    {
        _oscuroDeLaPagina = oscuro;
        var sb = new StringBuilder(64 * 1024);
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(H(titulo)).Append("</title><style>")
          .Append(Css(oscuro)).Append(InteractivaHtml.Css(oscuro));

        // Lo de los dibujos solo en las paginas que los traen: las demas quedan como antes.
        if (app.Dibujos.Any())
        {
            sb.Append(CssDibujos(oscuro));
        }

        // Igual lo de los modos de vibrar.
        var modos = app.Modos;

        if (modos is not null)
        {
            sb.Append(ModosHtml.Css(oscuro));
        }

        // Y lo de los dibujos de las capas del libro de cargas (ronda 27).
        if (app.Capas.Any())
        {
            sb.Append(CssCapas);
        }

        // Y lo del refuerzo del muro (RefuerzoHtml).
        if (app.Refuerzo is not null)
        {
            sb.Append(RefuerzoHtml.Css(oscuro));
        }

        // Y lo del analisis sismico (SismoHtml).
        var sismo = app.Sismo;

        if (sismo is not null)
        {
            sb.Append(SismoHtml.Css(oscuro));
        }

        // Y lo de las tablas de DESPLAZAMIENTOS HORIZONTALES con su 3D (DesplazamientosHtml, ronda 22).
        var despl = app.Desplazamientos;

        if (despl is not null)
        {
            sb.Append(DesplazamientosHtml.Css(oscuro));
        }

        // Y lo de los tableros leidos de ETABS o SAP2000 (LosasHtml, ronda 27).
        var losas = app.Losas;

        if (losas is not null)
        {
            sb.Append(LosasHtml.Css(oscuro));
        }

        sb.Append("</style></head><body>");

        sb.Append("<header><div class=\"marca\">").Append(H(titulo)).Append("</div><div class=\"sub\">")
          .Append("Escribe los datos: CadLink calcula al momento, sin Excel. «Exportar a Excel» entrega tu libro con su formato.")
          .Append("</div></header><div class=\"cuerpo\"><nav>");

        // Un libro con tramos (el de sismo: MOC 2015 y NTC 2023, CatalogoMemoria.HojasPorTramo): cada tramo con su titulo en la lista.
        foreach (var (tramo, delTramo) in Proyecto.CatalogoMemoria.HojasPorTramo(entrada, hojas))
        {
            if (tramo is not null && delTramo.Count > 0)
            {
                sb.Append("<div class=\"tramo\">").Append(H(tramo.Titulo)).Append("</div>");
            }

            foreach (var h in delTramo)
            {
                sb.Append("<button class=\"hoja").Append(h == app.Hoja ? " activa" : string.Empty).Append("\" data-hoja=\"").Append(H(h)).Append("\">")
                  .Append(H(h)).Append("</button>");

                // Bajo la hoja elegida, el indice de sus apartados (InteractivaHtml).
                if (h == app.Hoja)
                {
                    InteractivaHtml.Indice(sb, app);
                }
            }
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
              .Append(app.Resultados.ToString(Inv)).Append(" resultados · pulsa un resultado para ver de dónde sale</p>");

            // La barra de estado (fija arriba) y el panel de «¿de donde sale?» (InteractivaHtml).
            InteractivaHtml.Barra(sb);
        }
        else if (app.Botones.Any())
        {
            sb.Append("<p class=\"resumen\">Esta hoja la llenan sus macros: usa sus botones.</p>");
        }
        else
        {
            sb.Append("<p class=\"resumen\">Esta hoja no tiene datos ni resultados (es de texto o la llenan las macros).</p>");
        }

        // En la hoja de los modos, los botones de ModDibujo van dentro de la animacion, con sus mandos
        // (ModosHtml): ahi la mueven, sin ir a la ventana ni a Excel. Los demas, como siempre.
        var deLaAnimacion = modos is null ? new List<BotonMacro>() : app.Botones.Where(m => ModosHtml.Accion(m.Macro) is not null).ToList();

        // Las tablas de la pagina, en orden: las listas de un encabezado repetido llevan el numero de su tabla en su id.
        var tablas = 0;

        for (var k = 0; k < app.Bloques.Count; k++)
        {
            var b = app.Bloques[k];
            sb.Append("<section class=\"tarjeta\" id=\"").Append(InteractivaHtml.IdDeApartado(k)).Append("\">");

            if (b.Titulo is not null)
            {
                sb.Append("<h2>").Append(H(b.Titulo)).Append("</h2>");
            }

            var botones = deLaAnimacion.Count == 0 ? b.Botones : b.Botones.Where(m => !deLaAnimacion.Contains(m)).ToList();

            if (botones.Count > 0)
            {
                sb.Append("<div class=\"acciones\">");

                foreach (var m in botones)
                {
                    var texto = string.IsNullOrWhiteSpace(m.Texto) ? m.Nombre : m.Texto;
                    var motivo = motivoExcel is null ? "no se revisó" : motivoExcel(m.Macro);
                    var quien = motivo is null
                        ? "la corre CadLink, sin abrir Excel (ETABS y SAP2000 por su API)"
                        : "CadLink todavía no la corre completa: " + motivo + " (no se manda a Excel)";
                    sb.Append("<button class=\"macro\" data-m=\"").Append(H(m.Nombre)).Append("\" title=\"Macro «").Append(H(m.Nombre))
                      .Append("»: ").Append(H(quien)).Append("\">▶ ").Append(H(texto)).Append("</button>");
                }

                sb.Append("</div>");
            }

            // Un croquis que acompaña a sus datos (InteractivaHtml.AlLado): a un lado, a la vista mientras se
            // recorre el apartado, si el ancho lo permite; si no, arriba de los datos.
            var alLado = InteractivaHtml.AlLado(b);

            if (alLado.Count > 0)
            {
                sb.Append("<div class=\"lado-a-lado\"><div class=\"lado-datos\">");
            }

            foreach (var p in b.Partes)
            {
                if (alLado.Count > 0 && p is DibujoApp enLado && alLado.Contains(enLado))
                {
                    continue;
                }

                // El recuadro del refuerzo del muro (RefuerzoHtml): uno por pagina, en el apartado de su ancla.
                if (p is RefuerzoMuroApp recuadro)
                {
                    sb.Append(RefuerzoHtml.Bloque(recuadro));
                    continue;
                }

                switch (p)
                {
                    case RenglonApp r:
                        Renglon(sb, r);
                        break;
                    case TablaApp t when despl?.RolDe(t) is { } rol:
                        // Cada una de las cuatro tablas de DESPLAZAMIENTOS HORIZONTALES a la izquierda y su modelo 3D a la derecha.
                        sb.Append(DesplazamientosHtml.Antes(rol));
                        Tabla(sb, t, ++tablas);
                        sb.Append(DesplazamientosHtml.Despues(despl, rol));
                        break;
                    case TablaApp t:
                        Tabla(sb, t, ++tablas);
                        break;
                    case DesplazamientosApp dz:
                        sb.Append(DesplazamientosHtml.Cabeza(dz));
                        break;
                    case LosasApp la:
                        sb.Append(LosasHtml.Bloque(la));
                        break;
                    case GraficaApp g:
                        sb.Append("<div class=\"grafica\" id=\"g").Append(g.Indice.ToString(Inv)).Append("\"></div>");
                        break;
                    case DibujoApp d:
                        Dibujo(sb, d);
                        break;
                    case CapasApp capas:
                        // El corte de las capas del sistema (CargasNtc2023.Dibujo), sobre papel blanco como los dibujos.
                        sb.Append("<div class=\"capas\" id=\"capas-").Append(H(capas.Clave)).Append("\">")
                          .Append(CadLink.Diseno.Graficos.SvgDeEscena.Escribir(capas.Escena).Trim().Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal)
                              .Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal)).Append("</div>");
                        break;
                    case FiguraInteraccionApp f:
                        sb.Append("<div class=\"figura3d\" id=\"").Append(FiguraInteraccionHtml.Id).Append("\">")
                          .Append(FiguraInteraccionHtml.Contenido(f, oscuro)).Append("</div>");
                        break;
                    case ModosApp mv:
                        sb.Append("<div class=\"modos\" id=\"").Append(ModosHtml.Id).Append("\">").Append(ModosHtml.Contenido(mv, deLaAnimacion)).Append("</div>");
                        break;
                    case SismoApp sz:
                        sb.Append(SismoHtml.Bloque(sz));
                        break;
                    case GraficaDelSismoApp:
                        // La grafica del espectro del recuadro, abajo de los coeficientes para el analisis estatico (ronda 18).
                        sb.Append(SismoHtml.Grafica(true));
                        break;
                    case string nota:
                        sb.Append("<p class=\"nota-larga\">").Append(H(nota)).Append("</p>");
                        break;
                }
            }

            if (alLado.Count > 0)
            {
                sb.Append("</div><div class=\"lado-dibujo\">");

                foreach (var d in alLado)
                {
                    Dibujo(sb, d);
                }

                sb.Append("</div></div>");
            }

            sb.Append("</section>");
        }

        // Las graficas: su definicion y sus valores; el script las dibuja (y las vuelve a dibujar
        // cuando CadLink manda valores nuevos).
        sb.Append("</main></div><script>window.__graficas=").Append(JsonSerializer.Serialize(
            app.Graficas.ToDictionary(g => "g" + g.Indice.ToString(Inv), g => (object)new { d = Definicion(g.Definicion), s = Series(g) })))
          .Append(";window.__oscuro=").Append(oscuro ? "true" : "false").Append(';');

        // Los del analisis sismico (el estado, el mapa y los colores del tema), igual (antes que los de «¿de donde sale?»).
        if (sismo is not null)
        {
            sb.Append("window.__sismo=").Append(SismoHtml.Datos(app, sismo, oscuro).Replace("</", "<\\/", StringComparison.Ordinal)).Append(';');
        }

        // Lo de «¿de donde sale?», la red de los datos y las revisiones (InteractivaHtml).
        if (app.Celdas.Any())
        {
            sb.Append("window.__explica=").Append(InteractivaHtml.Datos(app)).Append(';');
        }

        // Los datos de los modos van con los de las graficas, y su script despues del de la pagina.
        if (modos is not null)
        {
            sb.Append("window.__modos=").Append(ModosHtml.Datos(modos, oscuro)).Append(';');
        }

        // El script de la pagina y, en el mismo <script>, el de InteractivaHtml (despues: usa window.cadlink).
        const string cierre = "</script>";
        sb.Append("</script>").Append(Script, 0, Script.Length - cierre.Length).Append(InteractivaHtml.Script).Append(cierre);

        if (modos is not null)
        {
            // Ronda 23: el de los solidos de «Extruido» (SolidosHtml) va antes del de los modos, que lo usa.
            sb.Append(SolidosHtml.Script).Append(ModosHtml.Script);
        }

        if (app.Refuerzo is not null)
        {
            sb.Append(RefuerzoHtml.Script);
        }

        if (sismo is not null)
        {
            sb.Append(SismoHtml.Script);
        }

        // Los datos de los cuatro lienzos (solo con algo leido de ETABS o SAP2000) y su script, despues del de la pagina.
        if (despl is not null && DesplazamientosHtml.Datos(despl, oscuro) is { } datosDz)
        {
            sb.Append("<script>window.__despl=").Append(datosDz).Append(";</script>").Append(SolidosHtml.Script).Append(DesplazamientosHtml.Script);
        }

        // El de los tableros leidos de ETABS o SAP2000, despues del de la pagina (usa el manejador de los datos).
        if (losas is not null)
        {
            sb.Append(LosasHtml.Script);
        }

        sb.Append("</body></html>");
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
        sb.Append(r.Total ? "<div class=\"renglon total\"><div class=\"etiqueta\">" : "<div class=\"renglon\"><div class=\"etiqueta\">").Append(H(r.Etiqueta))
          .Append("</div><div class=\"valores\">");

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

    /// <summary>El corte de las capas de un sistema del libro de cargas: a su tamaño sin pasar del ancho de la tarjeta, sobre papel blanco.</summary>
    private const string CssCapas =
        ".capas{margin:4px 0 12px;padding:8px 10px;background:#fff;border:1px solid #d6dde6;border-radius:8px;overflow-x:auto}" +
        ".capas svg{display:block;max-width:100%;height:auto}" +
        // Los totales de la tarjeta (RenglonApp.Total): la franja azul de la izquierda y el relleno del libro (DDEBF7), tambien en oscuro.
        ".renglon.total{background:rgba(91,155,213,.16);border-left:4px solid #2E75B6;border-radius:4px;padding-left:8px}" +
        ".renglon.total .etiqueta{font-weight:700}.renglon.total .resultado{font-weight:700;font-size:1.06em}";

    /// <summary>
    /// Un dibujo de la hoja (DibujosDeHoja): su SVG en la pagina, a su tamaño (4/3 de punto por
    /// pixel, como Excel al 100 %) sin pasar del ancho de la tarjeta, sobre papel blanco tambien en el
    /// tema oscuro (el dibujo es papel, como en STRUCTURAL DESIGN y en el resto de CadLink). Cada texto
    /// ligado lleva su id (dl12): cadlink({...}) lo cambia como a una celda.
    /// </summary>
    private static void Dibujo(StringBuilder sb, DibujoApp d)
    {
        var textos = d.Figura.Ligados.Select((l, i) => (l, i)).ToDictionary(x => x.l.Indice, x => x.i < d.Textos.Count ? d.Textos[x.i] : x.l.Guardado);
        sb.Append("<div class=\"dibujo\" id=\"d").Append(d.Figura.Indice.ToString(Inv)).Append("\">")
          .Append(d.Figura.Svg(l => "<span class=\"dl\" id=\"" + DibujoApp.Id(l) + "\">" + H(textos.GetValueOrDefault(l.Indice, l.Guardado)) + "</span>"))
          .Append("</div>");
    }

    /// <param name="espejo">
    /// En la lista de un encabezado repetido (EJE Y con el de EJE X): lo que se le agrega a su id («_t2»). La
    /// celda es la misma: manda el mismo {f, c, v} y la pagina la pone al dia junto con la primera (data-espejo).
    /// </param>
    private static void Campo(StringBuilder sb, CampoApp c, bool enTabla, string? espejo = null)
    {
        var id = Id(c.Fila, c.Columna) + espejo;
        var deEspejo = espejo is null ? string.Empty : "\" data-espejo=\"" + Id(c.Fila, c.Columna);

        if (c.EsDato)
        {
            // Una formula del libro que se puede forzar: la caja con su valor, la marca «automático» (o «a mano») y
            // «↺ automático», que manda otra vez la formula del libro (data-auto) como cualquier dato.
            var auto = c.FormulaDelLibro is { } fl ? "\" data-auto=\"" + H(fl) : string.Empty;

            if (auto.Length > 0)
            {
                sb.Append("<span class=\"forzable").Append(c.Forzada ? " forzada" : string.Empty).Append("\" id=\"z").Append(id).Append("\">");
            }

            if (c.Opciones is { Count: > 0 } ops)
            {
                sb.Append("<select class=\"dato").Append(enTabla ? " chico" : string.Empty).Append("\" id=\"").Append(id)
                  .Append("\" data-f=\"").Append(c.Fila.ToString(Inv)).Append("\" data-c=\"").Append(c.Columna.ToString(Inv)).Append(deEspejo).Append(auto).Append("\">");

                // Un valor que no esta en la lista (o vacio) tambien se ve, para no cambiarlo sin querer.
                foreach (var o in ops.Contains(c.Crudo) ? ops : ops.Prepend(c.Crudo))
                {
                    sb.Append("<option").Append(o == c.Crudo ? " selected" : string.Empty).Append('>').Append(H(o)).Append("</option>");
                }

                sb.Append("</select>");
            }
            else
            {
                sb.Append("<input class=\"dato").Append(enTabla ? " chico" : string.Empty).Append("\" id=\"").Append(id)
                  .Append("\" data-f=\"").Append(c.Fila.ToString(Inv)).Append("\" data-c=\"").Append(c.Columna.ToString(Inv)).Append(deEspejo).Append(auto)
                  .Append("\" value=\"").Append(H(c.Crudo)).Append("\" title=\"").Append(H(c.Texto)).Append("\" spellcheck=\"false\">");
            }

            if (auto.Length > 0)
            {
                sb.Append("<button type=\"button\" class=\"fz-marca\" data-i=\"").Append(id).Append("\" title=\"").Append(H(TituloDeForzable(c))).Append("\">")
                  .Append(H(MarcaDeForzable(c))).Append("</button><button type=\"button\" class=\"fz-volver\" data-i=\"").Append(id)
                  .Append("\" title=\"Vuelve a poner la fórmula del libro: ").Append(H(c.FormulaDelLibro!)).Append("\">↺ automático</button></span>");
            }

            return;
        }

        // Un resultado que pone CadLink (FSit y FRes de ESPECTRO (ER) como PRODISIS): «¿de donde sale?» lo dice (data-origen).
        sb.Append("<span class=\"resultado").Append(c.Estado.Length > 0 ? " " + c.Estado : string.Empty).Append("\" id=\"")
          .Append(id).Append(deEspejo).Append(c.Origen is { } og ? "\" data-origen=\"" + H(og) : string.Empty).Append("\">").Append(H(c.Texto)).Append("</span>");
    }

    /// <summary>Lo que dice la marca junto a la caja: «automático», o «a mano · automático daría 2».</summary>
    public static string MarcaDeForzable(CampoApp c) =>
        !c.Forzada ? "automático" : (c.Origen ?? "a mano") + (c.Daria is { Length: > 0 } d ? " · automático daría " + d : string.Empty);

    private static string TituloDeForzable(CampoApp c) => c.Forzada && c.Origen is { } origen
        ? "Lo puso CadLink (" + origen + ") encima de la fórmula del libro (" + c.FormulaDelLibro + "). «↺ automático» la vuelve a poner y deja FRes y FSit como la tabla de la hoja."
        : c.Forzada
        ? "Escrito a mano encima de la fórmula del libro (" + c.FormulaDelLibro + "). «↺ automático» la vuelve a poner. Pulsa para ver de dónde salía."
        : "Lo calcula la fórmula del libro (" + c.FormulaDelLibro + "). Escribe un valor en la caja para forzarlo, como en Excel. Pulsa para ver de dónde sale.";

    private static void Tabla(StringBuilder sb, TablaApp t, int numero)
    {
        if (t.Lateral is not null)
        {
            TablaConLateral(sb, t);
            return;
        }

        sb.Append(t.Niveles is null ? "<div class=\"tabla\"><table>" : "<div class=\"tabla\"><table class=\"niveles\">");

        if (t.Niveles is { } niveles)
        {
            Niveles(sb, t, niveles, numero);
        }
        else if (t.Encabezados.Count > 0)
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
                        // Un texto de la tabla (el nivel, el muro). Uno largo (la referencia de una
                        // revisión en un RESUMEN) se parte en renglones: así la D/C y el estado no se
                        // van a la derecha, fuera de la vista.
                        sb.Append(texto.Length > 40 ? "<td class=\"rotulo largo\">" : "<td class=\"rotulo\">").Append(H(texto));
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

        // Las notas de las columnas (de donde sale cada una, el inciso de la norma), abajo de la primera
        // tabla que trae el encabezado; en el encabezado van en el globo de cada columna.
        if (t.Niveles is { Ayudas.Count: > 0 } n && !t.EncabezadoRepetido && t.Columnas.Any(n.Ayudas.ContainsKey))
        {
            var con = t.Columnas.Where(n.Ayudas.ContainsKey).ToList();
            sb.Append("<details class=\"ayudas-col\"><summary>Notas de las columnas (").Append(con.Count.ToString(Inv)).Append(")</summary><dl>");

            foreach (var col in con)
            {
                var nombre = t.NombreDeColumna(col);
                sb.Append("<dt>").Append(H(nombre.Length > 0 ? nombre : LibroConFormato.NombreColumna(col))).Append("</dt><dd>").Append(H(n.Ayudas[col])).Append("</dd>");
            }

            sb.Append("</dl></details>");
        }
    }

    /// <summary>
    /// Una tabla con texto a la izquierda (AppDeHoja: TablaApp.Lateral), como en la hoja: el texto (la condicion de
    /// IRREGULARIDADES) a la izquierda, a lo alto del encabezado y de todos los renglones (los pisos); la revision
    /// (TablaApp.Veredicto) a la derecha, a lo alto tambien; y adentro las celdas combinadas con lo que abarcan.
    /// </summary>
    private static void TablaConLateral(StringBuilder sb, TablaApp t)
    {
        var cols = t.Columnas;
        var abarca = t.Abarca ?? new Dictionary<(int Fila, int Columna), (int Renglones, int Columnas)>();
        var conEncabezado = t.Encabezados.Count > 0;
        var total = t.Filas.Count + (conEncabezado ? 1 : 0);
        var tapadas = new HashSet<(int Renglon, int Columna)>();

        // El renglon de la hoja de cada renglon de la tabla (para lo que abarcan sus celdas combinadas).
        var filaDe = new int[total];

        for (var r = 0; r < total; r++)
        {
            var datos = conEncabezado ? r - 1 : r;
            filaDe[r] = r == 0 && conEncabezado ? t.Fila1
                : t.Filas[datos].OfType<CampoApp>().Select(c => c.Fila).DefaultIfEmpty(t.Fila1 + r).First();
        }

        sb.Append("<div class=\"tabla con-lateral\"><table><tbody>");

        for (var r = 0; r < total; r++)
        {
            sb.Append("<tr>");

            if (r == 0)
            {
                sb.Append("<td class=\"lateral\" rowspan=\"").Append(Math.Max(1, total).ToString(Inv)).Append("\">").Append(H(t.Lateral!)).Append("</td>");
            }

            for (var j = 0; j < cols.Count; j++)
            {
                if (tapadas.Contains((r, j)))
                {
                    continue;
                }

                var extra = string.Empty;

                if (abarca.TryGetValue((filaDe[r], cols[j]), out var ab))
                {
                    for (var dr = 0; dr < ab.Renglones; dr++)
                    {
                        for (var dc = 0; dc < ab.Columnas; dc++)
                        {
                            if (dr > 0 || dc > 0)
                            {
                                tapadas.Add((r + dr, j + dc));
                            }
                        }
                    }

                    extra = (ab.Renglones > 1 ? " rowspan=\"" + ab.Renglones.ToString(Inv) + "\"" : string.Empty)
                            + (ab.Columnas > 1 ? " colspan=\"" + ab.Columnas.ToString(Inv) + "\"" : string.Empty);
                }

                if (r == 0 && conEncabezado)
                {
                    sb.Append("<th").Append(extra).Append('>').Append(H(t.Encabezados[j])).Append("</th>");
                    continue;
                }

                switch (t.Filas[conEncabezado ? r - 1 : r][j])
                {
                    case CampoApp c:
                        sb.Append("<td").Append(extra).Append('>');
                        Campo(sb, c, enTabla: true);
                        break;
                    case string texto:
                        sb.Append("<td class=\"rotulo\"").Append(extra).Append('>').Append(H(texto));
                        break;
                    default:
                        sb.Append("<td").Append(extra).Append('>');
                        break;
                }

                sb.Append("</td>");
            }

            if (r == 0 && t.Veredicto is { } v)
            {
                sb.Append("<td class=\"veredicto\" rowspan=\"").Append(Math.Max(1, total).ToString(Inv)).Append("\"><span id=\"").Append(Id(v.Fila, v.Columna))
                  .Append("\" class=\"insignia ").Append(v.Estado).Append("\">").Append(H(v.Texto)).Append("</span></td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</tbody></table></div>");
    }

    /// <summary>
    /// El encabezado de varios renglones (AppDeHoja: TablaApp.Niveles), como en la hoja: arriba, las listas
    /// de cada columna (la varilla del refuerzo distribuido de MC-PB, con su unidad), cada una sobre su
    /// columna; luego los niveles, con cada grupo combinado sobre las columnas que abarca y cada nombre
    /// sobre su simbolo. Un hueco bajo un nombre de una sola columna lo abarca ese nombre (como su celda
    /// combinada en la hoja). La nota de cada columna va en el globo de su encabezado (title). El
    /// encabezado se queda fijo arriba al bajar por la tabla, y la primera columna (el muro) a la
    /// izquierda al recorrerla de lado.
    /// </summary>
    private static void Niveles(StringBuilder sb, TablaApp t, EncabezadoDeTabla n, int numero)
    {
        var cols = t.Columnas;
        var dueno = new CeldaDeEncabezado?[n.Altura, cols.Count];

        foreach (var x in n.Celdas.OrderBy(x => x.Nivel).ThenBy(x => x.Columna1))
        {
            for (var i = 0; i < cols.Count; i++)
            {
                if (cols[i] < x.Columna1 || cols[i] > x.Columna2)
                {
                    continue;
                }

                for (var k = x.Nivel; k < Math.Min(n.Altura, x.Nivel + x.Alto); k++)
                {
                    dueno[k, i] ??= x;
                }
            }
        }

        // Un hueco abajo de un nombre que es solo de su columna: lo abarca el nombre.
        static bool DeUnaColumna(CeldaDeEncabezado?[,] d, int k, int i, int ancho) =>
            d[k, i] is { } x && (i == 0 || !ReferenceEquals(d[k, i - 1], x)) && (i == ancho - 1 || !ReferenceEquals(d[k, i + 1], x));

        for (var k = 1; k < n.Altura; k++)
        {
            for (var i = 0; i < cols.Count; i++)
            {
                if (dueno[k, i] is null && DeUnaColumna(dueno, k - 1, i, cols.Count))
                {
                    dueno[k, i] = dueno[k - 1, i];
                }
            }
        }

        sb.Append("<thead>");

        // Las listas de cada columna, arriba del encabezado.
        if (cols.Any(n.Controles.ContainsKey))
        {
            sb.Append("<tr class=\"controles\">");

            for (var i = 0; i < cols.Count; i++)
            {
                if (!n.Controles.TryGetValue(cols[i], out var controles))
                {
                    sb.Append(i == 0 ? "<th class=\"primera\"></th>" : "<th></th>");
                    continue;
                }

                var nombre = t.NombreDeColumna(cols[i]);
                sb.Append("<th class=\"control").Append(i == 0 ? " primera" : string.Empty).Append("\" title=\"")
                  .Append(H((nombre.Length > 0 ? nombre + ": " : string.Empty) + "vale para toda la columna"
                            + (t.EncabezadoRepetido ? " (es la misma de la tabla de arriba)" : string.Empty))).Append("\">");

                foreach (var c in controles)
                {
                    Campo(sb, c, enTabla: true, t.EncabezadoRepetido ? "_t" + numero.ToString(Inv) : null);
                }

                if (n.UnidadDeLista.TryGetValue(cols[i], out var u))
                {
                    sb.Append("<span class=\"unidad\">").Append(H(u)).Append("</span>");
                }

                sb.Append("</th>");
            }

            sb.Append("</tr>");
        }

        for (var k = 0; k < n.Altura; k++)
        {
            sb.Append("<tr>");

            for (var i = 0; i < cols.Count; i++)
            {
                var x = dueno[k, i];

                if (x is null)
                {
                    sb.Append(i == 0 ? "<th class=\"primera\"></th>" : "<th></th>");
                    continue;
                }

                // Ya la puso la celda de arriba o la de la izquierda.
                if ((k > 0 && ReferenceEquals(dueno[k - 1, i], x)) || (i > 0 && ReferenceEquals(dueno[k, i - 1], x)))
                {
                    continue;
                }

                var ancho = 1;

                while (i + ancho < cols.Count && ReferenceEquals(dueno[k, i + ancho], x))
                {
                    ancho++;
                }

                var alto = 1;

                while (k + alto < n.Altura && ReferenceEquals(dueno[k + alto, i], x))
                {
                    alto++;
                }

                // La nota de la columna, en el globo del encabezado que llega hasta abajo y es solo suyo.
                var ayuda = ancho == 1 && k + alto == n.Altura && n.Ayudas.TryGetValue(cols[i], out var a) ? a : null;
                var clases = (ancho > 1 ? "grupo" : string.Empty) + (i == 0 ? " primera" : string.Empty) + (ayuda is null ? string.Empty : " con-ayuda");
                sb.Append("<th");

                if (clases.Trim().Length > 0)
                {
                    sb.Append(" class=\"").Append(clases.Trim()).Append('"');
                }

                if (ancho > 1)
                {
                    sb.Append(" colspan=\"").Append(ancho.ToString(Inv)).Append('"');
                }

                if (alto > 1)
                {
                    sb.Append(" rowspan=\"").Append(alto.ToString(Inv)).Append('"');
                }

                if (ayuda is not null)
                {
                    sb.Append(" title=\"").Append(H(ayuda)).Append('"');
                }

                sb.Append('>').Append(H(x.Texto)).Append("</th>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</thead>");
    }

    /// <summary>
    /// Los textos de los campos, para cadlink({...}): «v12_3» → {t, v, e, d}. Con «anteriores»
    /// (lo que ya tiene la pagina) van solo los que cambiaron, y «anteriores» queda al dia: en
    /// una hoja con miles de valores (los muros) cada dato manda unos cuantos, no todos.
    /// </summary>
    public static string Valores(AppDeHoja app, Dictionary<string, string>? anteriores = null)
    {
        var res = new Dictionary<string, object>();

        // Las revisiones llevan su D/C («r», null si ahora no tiene): la barra cambia aunque el texto no.
        var conRelacion = InteractivaHtml.ConRelacion(app);

        foreach (var c in app.Celdas)
        {
            var id = Id(c.Fila, c.Columna);
            var esRevision = conRelacion.Contains(id);
            var dc = esRevision ? InteractivaHtml.Relacion(app, id) : null;

            if (anteriores is not null)
            {
                var huella = c.Texto + "\u0001" + c.Crudo + "\u0001" + c.Estado
                             + (esRevision ? "\u0001" + (dc?.ToString("R", Inv) ?? "-") : string.Empty)
                             + (c.FormulaDelLibro is null ? string.Empty : "\u0001" + (c.Forzada ? "z" : "a") + c.Daria);

                if (anteriores.TryGetValue(id, out var ya) && ya == huella)
                {
                    continue;
                }

                anteriores[id] = huella;
            }

            // Las formulas que se pueden forzar dicen si estan forzadas («z») y lo que daria la formula («za»).
            res[id] = c.FormulaDelLibro is not null
                ? new { t = c.Texto, v = c.Crudo, e = c.Estado, d = c.EsDato, z = c.Forzada ? 1 : 0, za = MarcaDeForzable(c) }
                : esRevision
                    ? new { t = c.Texto, v = c.Crudo, e = c.Estado, d = c.EsDato, r = dc }
                    : new { t = c.Texto, v = c.Crudo, e = c.Estado, d = c.EsDato };
        }

        // Lo que muestran las celdas que usan las formulas y no estan en la app (para «¿de donde sale?»).
        foreach (var (id, t) in app.Explicacion.ValoresAuxiliares)
        {
            if (anteriores is not null)
            {
                var huella = t ?? "\u0002";

                if (anteriores.TryGetValue(id, out var ya) && ya == huella)
                {
                    continue;
                }

                anteriores[id] = huella;
            }

            res[id] = new { t };
        }

        // Los textos ligados de los dibujos (la cota que dice «S1 = 6.5 cm»): como una celda de
        // resultado, por el id de cada uno; el script de la pagina los cambia igual.
        foreach (var d in app.Dibujos)
        {
            for (var i = 0; i < d.Figura.Ligados.Count && i < d.Textos.Count; i++)
            {
                var id = DibujoApp.Id(d.Figura.Ligados[i]);
                var t = d.Textos[i];

                if (anteriores is not null)
                {
                    if (anteriores.TryGetValue(id, out var ya) && ya == t)
                    {
                        continue;
                    }

                    anteriores[id] = t;
                }

                res[id] = new { t, v = string.Empty, e = string.Empty, d = false };
            }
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

        // El diagrama 3D, si cambio su huella (la seccion, las demandas, la vista o el tema): va
        // completo, con sus botones, y la pagina lo reemplaza. El tema es el de la ultima pagina
        // escrita (ver el encabezado).
        if (app.Figura is { } figura)
        {
            var oscuro = _oscuroDeLaPagina;
            var huella = FiguraInteraccionHtml.Huella(figura, oscuro);

            if (anteriores is null || !anteriores.TryGetValue(FiguraInteraccionHtml.Id, out var ya) || ya != huella)
            {
                if (anteriores is not null)
                {
                    anteriores[FiguraInteraccionHtml.Id] = huella;
                }

                res[FiguraInteraccionHtml.Id] = new { h = FiguraInteraccionHtml.Contenido(figura, oscuro) };
            }
        }

        // El refuerzo del muro, si cambio su huella: va completo y la pagina lo reemplaza (RefuerzoHtml).
        if (app.Refuerzo is { } refuerzo)
        {
            RefuerzoHtml.Valores(refuerzo, res, anteriores);
        }

        // El recuadro del analisis sismico: su estado completo, si cambio (SismoHtml).
        if (app.Sismo is { } sismo)
        {
            SismoHtml.Valores(app, sismo, res, anteriores);
        }

        // Los modos de vibrar: el modelo va con la pagina (su huella esta en la firma); aqui solo el
        // modo, el factor y la velocidad de la hoja, cuando cambian (la pagina cambia lo que cambio).
        if (app.Modos is { } modos)
        {
            var huella = modos.Configuracion;

            if (anteriores is null || !anteriores.TryGetValue(ModosHtml.Clave, out var ya) || ya != huella)
            {
                if (anteriores is not null)
                {
                    anteriores[ModosHtml.Clave] = huella;
                }

                res[ModosHtml.Clave] = new { m = modos.Modo, f = modos.Factor, v = modos.Velocidad };
            }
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

    /// <summary>
    /// Las series con sus valores de ahora (redondeados a 6 cifras: la grafica no ve mas). «l»: lleva
    /// linea; «k»: donde empieza cada tramo de la linea (los puntos que no son numero la cortan);
    /// «mc», «mb», «ms», «sy»: relleno, borde, tamaño (pt) y figura del marcador; «c2» y «mc2»: los
    /// colores del tema oscuro (CadLink_Colores del libro), o null si son los mismos.
    /// </summary>
    private static List<object> Series(GraficaApp g) => g.Series.Select(s => (object)new
    {
        n = s.Nombre,
        c = "#" + s.Color,
        w = Math.Round(s.AnchoPt, 2),
        m = s.Marcadores,
        x = s.X.Select(v => Redondo(v)).ToArray(),
        y = s.Y.Select(v => Redondo(v)).ToArray(),
        cat = s.Categorias,
        l = s.Linea,
        k = s.Cortes.Count > 0 ? s.Cortes : null,
        mc = s.ColorMarcador is { } mc ? "#" + mc : null,
        mb = s.BordeMarcador is { } mb ? "#" + mb : null,
        ms = s.TamanoMarcador,
        sy = s.Simbolo,
        c2 = s.ColorOscuro is { } c2 ? "#" + c2 : null,
        mc2 = s.ColorMarcadorOscuro is { } m2 ? "#" + m2 : null,
    }).ToList();

    private static double Redondo(double v) =>
        v == 0 || double.IsNaN(v) || double.IsInfinity(v) ? 0 : double.Parse(v.ToString("G6", Inv), Inv);

    private const string Script = @"<script>
(function(){
  function enviar(o){ if(window.chrome && chrome.webview) chrome.webview.postMessage(o); }
  document.querySelectorAll('button.hoja').forEach(function(b){ b.onclick=function(){ enviar({hoja:b.dataset.hoja}); }; });
  document.querySelectorAll('button.macro').forEach(function(b){ b.onclick=function(){ enviar({macro:b.dataset.m, texto:b.textContent.replace(/^▶\s*/,'')}); }; });
  // Lo ultimo que se mando o que llego de CadLink (_antes): solo se manda lo que cambia.
  document.querySelectorAll('.dato').forEach(function(x){
    x._antes=x.value;
    function mandar(){ if(x.value!==x._antes){ x._antes=x.value; x.classList.add('calculando'); enviar({f:+x.dataset.f,c:+x.dataset.c,v:x.value}); } }
    if(x.tagName==='SELECT'){ x.onchange=mandar; }
    else { x.onchange=mandar; x.onkeydown=function(e){ if(e.key==='Enter'){ mandar(); e.preventDefault(); } if(e.key==='Escape'){ x.value=x._antes; x.blur(); } }; }
  });
  // ↺ automatico: manda otra vez la formula del libro (data-auto) como el dato de la caja; CadLink la vuelve a poner.
  if(document.addEventListener) document.addEventListener('click',function(e){ var b=e.target&&e.target.closest?e.target.closest('.fz-volver'):null; if(!b) return;
    var x=document.getElementById(b.dataset.i); if(!x||!x.dataset.auto) return; x.classList.add('calculando'); x._antes=x.dataset.auto; enviar({f:+x.dataset.f,c:+x.dataset.c,v:x.dataset.auto}); });
  // Las listas de un encabezado repetido (EJE Y con el de EJE X) son espejo de las de la primera tabla: la misma celda.
  var ESP={};
  document.querySelectorAll('[data-espejo]').forEach(function(x){ (ESP[x.dataset.espejo]=ESP[x.dataset.espejo]||[]).push(x); });
  function alDia(el,n,cambian){
    // Lo que manda CadLink se pone tambien en la caja con el foco si no tiene nada escrito sin mandar, y siempre en una lista (no se
    // escribe a medias; Chromium la deja con el foco al escoger y antes se quedaba con lo de antes: ronda 21).
    if(el.classList.contains('dato')){ el.classList.remove('calculando'); if(el.tagName==='SELECT'||document.activeElement!==el||el.value===el._antes){ if(el.value!==n.v) el.value=n.v; el._antes=n.v; } el.title=n.t;
      if(n.z!==undefined){ var w=document.getElementById('z'+el.id), m=w&&w.querySelector('.fz-marca'); if(w){ w.classList.toggle('forzada',!!n.z); } if(m) m.textContent=n.za; }
      return; }
    if(el.textContent!==n.t){ el.textContent=n.t; el.classList.add('cambio'); cambian.push(el); }
    el.classList.remove('cumple','no-cumple'); if(n.e) el.classList.add(n.e);
  }
  // ---- Las graficas (como las define el libro), en SVG.
  var GR=window.__graficas||{}, OSC=!!window.__oscuro;
  function esc(t){ return String(t).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/""/g,'&quot;'); }
  // El color de la serie y el de su marcador con el tema de la pagina (el oscuro, si el libro lo da).
  function colS(s){ return OSC&&s.c2?s.c2:s.c; }
  function colM(s){ return OSC&&s.mc2?s.mc2:(s.mc||colS(s)); }
  // Un marcador como el de Excel: su figura, su tamaño (pt a px: 4/3, la mitad es el radio), su relleno y su borde.
  function marca(sy,x,y,ms,c,b){
    var r=Math.max(2,(ms||5)*2/3), bo=b?' stroke=""'+b+'"" stroke-width=""0.75""':'';
    if(sy==='square') return '<rect x=""'+(x-r).toFixed(1)+'"" y=""'+(y-r).toFixed(1)+'"" width=""'+(2*r).toFixed(1)+'"" height=""'+(2*r).toFixed(1)+'"" fill=""'+c+'""'+bo+'/>';
    if(sy==='diamond'||sy==='triangle'){ var q=r*1.3, p=sy==='diamond'?[x,y-q,x+q,y,x,y+q,x-q,y]:[x,y-q,x+q,y+q*0.8,x-q,y+q*0.8];
      return '<polygon points=""'+p.map(function(v){ return v.toFixed(1); }).join(' ')+'"" fill=""'+c+'""'+bo+'/>'; }
    return '<circle cx=""'+x.toFixed(1)+'"" cy=""'+y.toFixed(1)+'"" r=""'+r.toFixed(1)+'"" fill=""'+c+'""'+bo+'/>';
  }
  // La muestra de la leyenda: una raya, o un punto en las series de solo puntos.
  function muestra(s){ return s.l===false?'<i class=""pto'+(s.sy&&s.sy!=='circle'?' cuadro':'')+'"" style=""background:'+colM(s)+'""></i>':'<i style=""background:'+colS(s)+'""></i>'; }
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
      var cs=colS(s);
      if(d.tipo==='barras'){ var n=ss.length, bw=pw/Math.max(1,(ex.max-ex.min))*0.8/n;
        s.x.forEach(function(xv,i){ var x0=X(xv)-bw*n/2+bw*k, y0=Y(Math.max(0,s.y[i])), y1=Y(Math.min(0,s.y[i]));
          o+='<rect x=""'+x0.toFixed(1)+'"" y=""'+y0.toFixed(1)+'"" width=""'+Math.max(1,bw-1).toFixed(1)+'"" height=""'+Math.max(0.5,y1-y0).toFixed(1)+'"" fill=""'+cs+'""/>'; }); return; }
      // Por tramos: los puntos que no son numero (#N/A, vacios) cortan la linea (s.k: donde empieza cada tramo).
      var y0=Y(Math.max(ey.min,0)).toFixed(1), ini=0;
      (s.k||[]).concat([s.x.length]).forEach(function(fin){
        if(fin<=ini) return;
        var pts=''; for(var i=ini;i<fin;i++) pts+=(i>ini?' ':'')+X(s.x[i]).toFixed(1)+','+Y(s.y[i]).toFixed(1);
        if(d.tipo==='area') o+='<polygon fill=""'+cs+'"" fill-opacity=""0.35"" points=""'+X(s.x[ini]).toFixed(1)+','+y0+' '+pts+' '+X(s.x[fin-1]).toFixed(1)+','+y0+'""/>';
        if(s.l!==false && fin-ini>1) o+='<polyline fill=""none"" stroke=""'+cs+'"" stroke-width=""'+Math.max(1,s.w*1.1).toFixed(2)+'"" stroke-linejoin=""round"" points=""'+pts+'""/>';
        ini=fin;
      });
      // Los marcadores: en las de solo puntos siempre; en las de linea, si no son demasiados.
      if(s.m && (s.l===false || s.x.length<=80)){ var cm=colM(s); s.x.forEach(function(xv,i){ o+=marca(s.sy,X(xv),Y(s.y[i]),s.ms,cm,s.mb); }); }
    });
    o+='</g><line class=""cursor"" x1=""0"" x2=""0"" y1=""'+mt+'"" y2=""'+(mt+ph)+'"" style=""display:none""/>';
    if(d.x.t) o+='<text class=""titulo-eje"" x=""'+(ml+pw/2)+'"" y=""'+(H-8)+'"" text-anchor=""middle"">'+esc(d.x.t)+'</text>';
    if(d.y.t) o+='<text class=""titulo-eje"" transform=""translate(14,'+(mt+ph/2)+') rotate(-90)"" text-anchor=""middle"">'+esc(d.y.t)+'</text>';
    o+='</svg>';
    var ley=d.leyenda?'<div class=""leyenda"">'+ss.map(function(s){ return '<span>'+muestra(s)+esc(s.n)+'</span>'; }).join('')+'</div>':'';
    el.innerHTML=(d.titulo?'<div class=""titulo-grafica"">'+esc(d.titulo)+'</div>':'')+ley+'<div class=""lienzo"">'+o+'<div class=""punto""></div></div>';
    // Al pasar el raton: los valores de cada serie en ese punto.
    var svg=el.querySelector('svg'), cur=el.querySelector('.cursor'), pt=el.querySelector('.punto');
    svg.onmousemove=function(ev){ var r=svg.getBoundingClientRect(), mx=(ev.clientX-r.left)*W/r.width; if(mx<ml||mx>ml+pw){ cur.style.display='none'; pt.style.display='none'; return; }
      var xv=ex.min+(mx-ml)/pw*(ex.max-ex.min), lin=[], xm=null;
      ss.forEach(function(s){ var b=0, mejor=Infinity; for(var i=0;i<s.x.length;i++){ var dd=Math.abs(s.x[i]-xv); if(dd<mejor){ mejor=dd; b=i; } }
        if(xm===null) xm=s.x[b]; lin.push(muestra(s)+esc(s.n)+': <b>'+(+s.y[b].toPrecision(4))+'</b>'); });
      cur.setAttribute('x1',X(xm)); cur.setAttribute('x2',X(xm)); cur.style.display='';
      pt.innerHTML='<div>'+(cat?esc((ss[0].cat||[])[Math.round(xm)-1]||''):(d.x.t?esc(d.x.t)+' = ':'')+(+xm.toPrecision(4)))+'</div>'+lin.join('<br>');
      pt.style.display='block'; pt.style.left=Math.min(r.width-180,Math.max(0,(ev.clientX-r.left)+14))+'px'; pt.style.top='8px'; };
    svg.onmouseleave=function(){ cur.style.display='none'; pt.style.display='none'; };
  }
  Object.keys(GR).forEach(dibujar);
  var tr=null; window.addEventListener('resize',function(){ clearTimeout(tr); tr=setTimeout(function(){ Object.keys(GR).forEach(dibujar); },150); });

  // ---- El diagrama de interaccion 3D (CadLink_3D). Cada boton lleva la celda de la vista de la
  // hoja y el valor que escribe en ella, y lo manda con {f, c, v} como cualquier dato; CadLink
  // calcula y manda el dibujo nuevo en cadlink({f3d: {h}}). Uno a la vez: el que se pulsa mientras
  // llega el dibujo se pulsa luego sobre el dibujo nuevo (asi «Vista inicial» manda sus dos celdas,
  // una tras otra), con una pausa para que CadLink termine de pintar el anterior. Si el dibujo no
  // llega (CadLink estaba ocupado), se manda otra vez y luego se deja.
  var F3=document.getElementById('f3d'), f3Espera=null, f3Luego=null, f3Otra=false;
  function f3Libre(){ clearTimeout(f3Espera); f3Espera=null; if(F3) F3.classList.remove('calculando'); }
  function f3Mandar(m){
    enviar(m); F3.classList.add('calculando'); clearTimeout(f3Espera);
    f3Espera=setTimeout(function(){ if(f3Otra){ f3Otra=false; f3Mandar(m); return; } f3Libre(); f3Luego=null; },2500);
  }
  function f3Pulsar(b){
    if(f3Espera){ f3Luego=b.dataset.a; return; }
    f3Luego=b.dataset.sigue?b.dataset.a:null; f3Otra=true;
    f3Mandar({f:+b.dataset.f,c:+b.dataset.c,v:b.dataset.v});
  }
  function f3Nuevo(h){
    if(!F3) return;
    F3.innerHTML=h; f3Libre();
    var a=f3Luego; f3Luego=null;
    if(a) setTimeout(function(){ var b=F3.querySelector('button.b3d[data-a=""'+a+'""]'); if(b&&!b.disabled&&b.dataset.f) f3Pulsar(b); },80);
  }
  if(F3) F3.addEventListener('click',function(e){ var b=e.target&&e.target.closest?e.target.closest('button.b3d'):null; if(b&&!b.disabled&&b.dataset.f) f3Pulsar(b); });

  // CadLink manda los valores nuevos despues de calcular.
  window.cadlink=function(v){
    var cambian=[];
    Object.keys(v).forEach(function(id){
      if(id==='f3d'){ f3Nuevo(v[id].h); return; }
      if(GR[id]){ GR[id].s=v[id].s; dibujar(id); return; }
      var el=document.getElementById(id); if(!el) return; var n=v[id];
      alDia(el,n,cambian);
      if(ESP[id]) ESP[id].forEach(function(x){ alDia(x,n,cambian); });
    });
    // Un solo reloj para todas las que cambiaron (no uno por celda).
    if(cambian.length) setTimeout(function(){ cambian.forEach(function(el){ el.classList.remove('cambio'); }); },900);
    document.querySelectorAll('.dato.calculando').forEach(function(x){ x.classList.remove('calculando'); });
  };
})();
</script>";

    /// <summary>
    /// Los dibujos de la hoja: papel blanco en los dos temas (el dibujo es papel, con los colores con
    /// que se imprime), con el borde del tema; a su tamaño, sin pasar del ancho de la tarjeta (el SVG
    /// lleva su viewBox: se achica entero). Un texto ligado que cambia parpadea en amarillo, como los
    /// resultados. El croquis que acompaña a sus datos (InteractivaHtml.AlLado) va a un lado, fijo a la
    /// vista mientras se recorre su apartado, con la ventana de 1180 px para arriba (hasta la mitad de
    /// la tarjeta); en una mas angosta, arriba de los datos.
    /// </summary>
    private static string CssDibujos(bool oscuro)
    {
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        return $@"
.dibujo{{width:fit-content;max-width:100%;margin:8px 0 12px 0;padding:6px;background:#ffffff;border:1px solid {borde};border-radius:6px;overflow:hidden;}}
.dibujo svg{{display:block;max-width:100%;height:auto;}}
.dibujo .dl{{border-radius:2px;transition:background .3s;}}
.dibujo .dl.cambio{{background:rgba(255,213,79,.75);}}
.lado-a-lado{{display:flex;flex-direction:column;}}
.lado-dibujo{{order:-1;}}
@media (min-width:1180px){{
.lado-a-lado{{flex-direction:row;align-items:flex-start;gap:18px;}}
.lado-datos{{flex:1 1 0;min-width:0;}}
.lado-dibujo{{order:0;flex:0 1 auto;max-width:52%;min-width:300px;position:sticky;top:76px;max-height:calc(100vh - 92px);overflow:auto;}}
.lado-dibujo .dibujo{{margin-top:0;}}
}}
";
    }

    /// <summary>
    /// Los colores de la pagina, los de STRUCTURAL DESIGN (desktop_app/src/index.css) en su tema
    /// claro o en el oscuro: la barra de titulo (--sb-titlebar), el acento (--sb-brand) en los
    /// titulos de las tarjetas, la hoja elegida y los botones, el fondo de la ventana (--sb-app),
    /// las tarjetas, cajas y graficas (--sb-bg), los bordes, el texto y el texto tenue. CUMPLE y
    /// NO CUMPLE siguen en verde y rojo, como en las hojas de la empresa, con el verde y el rojo
    /// de los puntos del diagrama 3D de STRUCTURAL DESIGN (2E9D4A y --sb-fail).
    /// </summary>
    private static string Css(bool oscuro)
    {
        var fondo = oscuro ? "#1b1f24" : "#f9f9f9";          // --sb-app
        var tarjeta = oscuro ? "#15191e" : "#ffffff";        // --sb-bg
        var panel = oscuro ? "#1c2128" : "#fbfbfb";          // --sb-panel
        var cromo = oscuro ? "#232930" : "#f3f3f3";          // --sb-chrome
        var texto = oscuro ? "#e3e7ec" : "#1f2328";          // --sb-text
        var tenue = oscuro ? "#98a2ae" : "#6b7280";          // --sb-text-dim
        var borde = oscuro ? "#343b45" : "#dcdfe3";          // --sb-border
        var bordeFuerte = oscuro ? "#4a5360" : "#c3c8cf";    // --sb-border-strong
        var encima = oscuro ? "#2c333c" : "#e8ebef";         // --sb-hover-ui
        var marca = oscuro ? "#5b86c4" : "#1c3557";          // --sb-brand
        var barra = oscuro ? "#142640" : "#1c3557";          // --sb-titlebar (texto blanco, el tenue --sb-titlebar-dim)
        var verde = "#2e9d4a";                               // los puntos que cumplen del diagrama 3D
        var rojo = "#dc2626";                                // --sb-fail
        var fondoVerde = oscuro ? "rgba(46,157,74,.18)" : "rgba(46,157,74,.12)";
        var fondoRojo = oscuro ? "rgba(220,38,38,.22)" : "rgba(220,38,38,.12)";
        var cambio = oscuro ? "rgba(91,134,196,.35)" : "rgba(28,53,87,.12)";
        var aviso = oscuro ? "background:#3a300f;color:#ffe69c;border:1px solid #6b5a1e;" : "background:#fff3cd;color:#664d03;border:1px solid #ffe69c;";

        // El diagrama 3D, con la paleta de STRUCTURAL DESIGN (index.css, la de ContornoDelDiagrama):
        // fondo, texto, tenue, rejilla y el gris pizarra de la superficie de diseño, claro u oscuro.
        var sdFondo = tarjeta;
        var sdTenue = tenue;
        var sdRejilla = borde;
        var sdPhi = oscuro ? "#cbd5e1" : "#334155";          // --sb-phi
        var avisoFig = aviso;
        return $@"
*{{box-sizing:border-box;}}
html,body{{margin:0;background:{fondo};color:{texto};font-family:Segoe UI,Arial,sans-serif;font-size:13px;}}
header{{background:{barra};color:#fff;padding:10px 18px;}}
header .marca{{font-size:16px;font-weight:600;}}
header .sub{{font-size:12px;color:#a9bad3;margin-top:2px;}}
.cuerpo{{display:flex;align-items:flex-start;}}
nav{{width:210px;flex:none;padding:10px 8px;position:sticky;top:0;max-height:100vh;overflow:auto;}}
nav .hoja{{display:block;width:100%;text-align:left;border:0;background:transparent;color:{texto};padding:7px 10px;border-radius:6px;cursor:pointer;font:inherit;margin-bottom:2px;}}
nav .hoja:hover{{background:{encima};}}
nav .hoja.activa{{background:{marca};color:#fff;font-weight:600;}}
nav .tramo{{font-size:11px;font-weight:700;letter-spacing:.04em;color:{marca};opacity:.85;padding:8px 10px 3px 10px;border-bottom:1px solid {encima};margin:4px 0 3px 0;}}
main{{flex:1;min-width:0;padding:12px 18px 40px 6px;max-width:1100px;}}
h1{{font-size:18px;margin:4px 0 2px 0;}}
.resumen{{color:{tenue};margin:0 0 10px 0;}}
.aviso{{{aviso}border-radius:6px;padding:8px 10px;margin-bottom:10px;}}
.tarjeta{{background:{tarjeta};border:1px solid {borde};border-radius:8px;padding:10px 14px;margin-bottom:12px;box-shadow:0 1px 2px rgba(0,0,0,.06);}}
.tarjeta h2{{font-size:13.5px;color:{marca};margin:2px 0 8px 0;text-transform:none;}}
.acciones{{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 8px 0;}}
.macro{{font:inherit;font-size:12px;padding:5px 10px;border:1px solid {marca};border-radius:5px;background:{tarjeta};color:{marca};cursor:pointer;}}
.macro:hover{{background:{marca};color:#fff;}}
.renglon{{display:grid;grid-template-columns:minmax(220px,42%) 1fr;gap:2px 12px;padding:5px 0;border-top:1px solid {borde};align-items:center;}}
.renglon.solo{{display:block;}}
.tarjeta h2+.renglon,.acciones+.renglon{{border-top:0;}}
.etiqueta{{color:{texto};}}
.valores{{display:flex;align-items:center;gap:8px;flex-wrap:wrap;}}
.entre{{color:{tenue};}}
.fijo{{color:{texto};}}
.nota{{grid-column:2;color:{tenue};font-size:11.5px;}}
.nota-larga{{color:{tenue};font-size:12px;margin:6px 0;}}
.dato{{font:inherit;padding:4px 7px;border:1px solid {bordeFuerte};border-radius:5px;background:{tarjeta};color:{texto};min-width:110px;}}
.dato.chico{{min-width:60px;width:80px;padding:2px 4px;}}
select.dato.chico{{width:auto;}}
.dato:focus{{outline:none;border-color:{marca};box-shadow:0 0 0 1px {marca};}}
.dato.calculando{{background:{encima};}}
.forzable{{display:inline-flex;align-items:center;gap:5px;flex-wrap:wrap;}}
.forzable:not(.forzada) .dato{{font-style:italic;color:{tenue};border-style:dashed;}}
.forzable.forzada .dato{{border-color:#c98a00;box-shadow:inset 3px 0 0 #c98a00;}}
.fz-marca{{font:inherit;font-size:11px;padding:1px 7px;border:1px solid {borde};border-radius:9px;background:{cromo};color:{tenue};cursor:pointer;}}
.forzable.forzada .fz-marca{{color:#c98a00;border-color:#c98a00;background:transparent;}}
.fz-volver{{display:none;font:inherit;font-size:11px;padding:1px 8px;border:1px solid {marca};border-radius:9px;background:{tarjeta};color:{marca};cursor:pointer;}}
.fz-volver:hover{{background:{marca};color:#fff;}}
.forzable.forzada .fz-volver{{display:inline-block;}}
.resultado{{font-weight:600;font-variant-numeric:tabular-nums;}}
.resultado.conclusion{{font-weight:600;display:block;padding:4px 0;}}
.resultado.cambio{{background:{cambio};border-radius:3px;}}
.unidad{{color:{tenue};}}
.insignia{{font-weight:700;font-size:11.5px;padding:2px 8px;border-radius:10px;background:{borde};}}
.cumple{{color:{verde};}}
.no-cumple{{color:{rojo};}}
.insignia.cumple{{background:{fondoVerde};}}
.insignia.no-cumple{{background:{fondoRojo};}}
.tabla{{overflow:auto;max-height:520px;margin:6px 0;}}
.grafica{{margin:8px 0 12px 0;}}
.grafica .titulo-grafica{{font-weight:600;text-align:center;margin-bottom:4px;}}
.grafica .leyenda{{display:flex;flex-wrap:wrap;gap:4px 16px;justify-content:center;font-size:12px;margin-bottom:4px;}}
.grafica .leyenda i,.grafica .punto i{{display:inline-block;width:18px;height:3px;margin:0 6px 3px 0;vertical-align:middle;}}
.grafica .leyenda i.pto,.grafica .punto i.pto{{width:8px;height:8px;border-radius:50%;margin:0 6px 1px 0;}}
.grafica .leyenda i.pto.cuadro,.grafica .punto i.pto.cuadro{{border-radius:1px;}}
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
.figura3d{{margin:8px 0 12px 0;}}
.figura3d.calculando .f3d-lienzos{{opacity:.7;}}
.f3d-cabeza{{margin:0 0 6px 0;}}
.f3d-titulo{{font-weight:600;}}
.f3d-sub{{color:{tenue};margin-left:8px;font-size:12px;}}
.f3d-lienzos{{display:flex;flex-wrap:wrap;gap:8px;}}
.f3d-lienzo{{border:1px solid {sdRejilla};border-radius:6px;overflow:hidden;background:{sdFondo};min-width:0;}}
.f3d-3d{{flex:1.25 1 360px;}}
.f3d-cont{{flex:1 1 280px;}}
.f3d-lienzo svg{{display:block;width:100%;height:auto;}}
.f3d-mandos{{display:flex;flex-wrap:wrap;gap:6px 18px;align-items:center;margin:8px 0 2px 0;}}
.f3d-grupo{{display:flex;flex-wrap:wrap;gap:4px;align-items:center;}}
.f3d-rot{{color:{sdTenue};margin-right:2px;}}
.b3d{{font:inherit;font-size:12px;min-width:30px;padding:3px 8px;border:1px solid {sdPhi};border-radius:5px;background:{sdFondo};color:{sdPhi};cursor:pointer;}}
.b3d:hover:not(:disabled){{background:{sdPhi};color:{sdFondo};}}
.b3d:disabled{{opacity:.4;cursor:default;}}
.b3d .f3d-flecha{{display:inline-block;vertical-align:-1px;}}
.f3d-num{{color:{sdTenue};font-variant-numeric:tabular-nums;margin-left:4px;}}
.f3d-dem{{font-weight:600;}}
.f3d-dem.cumple{{color:{verde};}}
.f3d-dem.no-cumple{{color:{rojo};}}
.f3d-resumen{{margin:6px 0 0 0;padding-left:18px;color:{sdTenue};font-size:12px;}}
.f3d-nota{{color:{sdTenue};font-size:11.5px;margin:4px 0 0 0;}}
.f3d-aviso{{{avisoFig}border-radius:6px;padding:8px 10px;}}
.tabla table{{border-collapse:collapse;font-size:12px;}}
.tabla th{{position:sticky;top:0;background:{cromo};color:{texto};font-weight:600;padding:4px 6px;text-align:center;vertical-align:bottom;white-space:nowrap;border-bottom:1px solid {bordeFuerte};}}
.tabla tr:nth-child(even) td{{background:{panel};}}
.tabla td{{border-bottom:1px solid {borde};padding:2px 6px;text-align:right;white-space:nowrap;}}
.tabla td.rotulo{{text-align:left;color:{texto};}}
.tabla td.largo{{white-space:normal;min-width:12em;}}
.tabla.con-lateral{{max-height:none;}}
.tabla.con-lateral table{{width:100%;}}
.tabla.con-lateral th{{position:static;white-space:normal;vertical-align:bottom;}}
.tabla.con-lateral td.lateral{{white-space:normal;text-align:left;vertical-align:top;width:44%;min-width:15em;line-height:1.4;font-size:12.5px;color:{texto};background:{tarjeta};border-right:1px solid {borde};padding:6px 10px 6px 2px;}}
.tabla.con-lateral td.veredicto{{width:8.5em;text-align:center;vertical-align:middle;background:{tarjeta};border-left:1px solid {borde};padding:4px 8px;}}
.tabla table.niveles{{border-collapse:separate;border-spacing:0;}}
.tabla table.niveles thead{{position:sticky;top:0;z-index:3;}}
.tabla table.niveles thead th{{position:static;white-space:normal;min-width:3.4em;max-width:11em;vertical-align:middle;line-height:1.25;
  border-bottom:1px solid {bordeFuerte};border-right:1px solid {borde};}}
.tabla table.niveles thead tr:last-child th{{vertical-align:bottom;}}
.tabla table.niveles thead th.grupo{{color:{marca};max-width:none;letter-spacing:.02em;}}
.tabla table.niveles thead th.con-ayuda{{cursor:help;text-decoration:underline dotted {tenue};text-underline-offset:3px;}}
.tabla table.niveles thead tr.controles th{{background:{tarjeta};border-bottom:1px solid {borde};border-right:0;padding:2px 3px 4px 3px;vertical-align:bottom;font-weight:400;}}
.tabla table.niveles thead tr.controles th.control{{background:{fondoVerde};border-radius:5px 5px 0 0;}}
.tabla table.niveles thead tr.controles .unidad{{display:block;font-size:11px;}}
.tabla table.niveles thead tr.controles .resultado{{display:block;font-size:11.5px;}}
.tabla table.niveles td{{border-right:1px solid {borde};}}
.tabla table.niveles .primera,.tabla table.niveles tbody td:first-child{{position:sticky;left:0;z-index:1;}}
.tabla table.niveles tbody td:first-child{{background:{tarjeta};}}
.tabla table.niveles tbody tr:nth-child(even) td:first-child{{background:{panel};}}
.tabla table.niveles thead th.primera{{z-index:4;background:{cromo};}}
.tabla table.niveles thead tr.controles th.primera{{background:{tarjeta};}}
.ayudas-col{{margin:0 0 10px 0;font-size:12px;color:{tenue};}}
.ayudas-col summary{{cursor:pointer;color:{marca};}}
.ayudas-col dl{{display:grid;grid-template-columns:minmax(9em,max-content) 1fr;gap:3px 12px;margin:6px 0 0 0;}}
.ayudas-col dt{{color:{texto};font-weight:600;}}
.ayudas-col dd{{margin:0;}}
";
    }
}
