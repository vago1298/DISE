using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  VISTA PREVIA EN HTML
//
//  Pinta el MemoriaArmada como hojas carta con los estilos de la memoria modelo (Arial 12,
//  titulos azul marino en mayusculas) y las tablas de Excel con su formato. Se muestra en el
//  WebView2 de la pestaña «Memorias de cálculo» y se regenera cada vez que cambia algo.
//
//  Las tablas se escalan igual que en el Word (EscalaTabla.Factor), para que lo que se ve aqui sea
//  lo que sale alla.
// ============================================================================

public static class EscalaTabla
{
    /// <summary>Ancho util de una hoja carta con los margenes de la plantilla (1077 twips por lado).</summary>
    public const double AnchoUtilCartaPt = (12240 - (2 * 1077)) / 20.0;

    /// <summary>Lo que se encoge una tabla para caber en el ancho de la pagina (nunca se agranda).</summary>
    public static double Factor(TablaMemoria t, double anchoUtilPt) =>
        t.AnchoTotalPt <= 0 ? 1 : Math.Min(1, anchoUtilPt / t.AnchoTotalPt);

    /// <summary>El tamaño de letra escalado, sin bajar de 4.5 pt (abajo de eso no se lee impreso).</summary>
    public static double Letra(double tamano, double factor) => Math.Max(4.5, Math.Round(tamano * factor * 2, MidpointRounding.AwayFromZero) / 2);
}

public static class GeneradorHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// «encabezados»: el encabezado y el pie del formato para la portada, el indice y el cuerpo
    /// (EncabezadoFormato.Leer con 0, 1 y 2). Null = hojas sin encabezado.
    /// </summary>
    public static string Escribir(MemoriaArmada doc, double anchoUtilPt = EscalaTabla.AnchoUtilCartaPt, bool oscuro = false,
        IReadOnlyList<EncabezadoFormato?>? encabezados = null)
    {
        var sb = new StringBuilder(64 * 1024);
        var d = doc.Datos;
        EncabezadoFormato? Enc(int i) => encabezados is null || encabezados.Count == 0 ? null : encabezados[Math.Min(i, encabezados.Count - 1)];
        var encPortada = Enc(0);
        var encIndice = Enc(1);
        var encCuerpo = Enc(2);

        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>")
          .Append(H(string.IsNullOrWhiteSpace(d.Proyecto) ? "Memoria de cálculo" : d.Proyecto))
          .Append("</title><style>")
          .Append(Css(anchoUtilPt, oscuro))
          .Append("</style></head><body>");

        // ---- portada
        Abrir(sb, encPortada, d, "portada");
        sb.Append("<p class=\"tit-portada\">MEMORIA DE CÁLCULO</p>");
        sb.Append("<p class=\"proy-portada\">").Append(H(Vacio(d.Proyecto, "(nombre del proyecto)"))).Append("</p>");
        Info(sb, "PROYECTO", d.Proyecto);
        Info(sb, "UBICACIÓN", d.Ubicacion);
        Info(sb, "PROPIETARIO", d.Propietario);
        Info(sb, "CALCULÓ", d.Calculo);
        Info(sb, "FECHA", d.Fecha);

        if (doc.ImagenPortada is { } imgPortada)
        {
            // Dentro del HTML (data URI): asi se ve aunque la vista previa no pueda leer la carpeta.
            string src;

            try
            {
                var ext = Path.GetExtension(imgPortada).TrimStart('.').ToLowerInvariant();
                src = $"data:image/{(ext is "jpg" or "jpeg" ? "jpeg" : ext)};base64,{Convert.ToBase64String(File.ReadAllBytes(imgPortada))}";
            }
            catch (IOException)
            {
                src = new Uri(imgPortada).AbsoluteUri;
            }

            sb.Append("<img class=\"img-portada\" src=\"").Append(H(src)).Append("\" alt=\"\">");
        }
        else
        {
            // Sin imagen, se marca su lugar: en la memoria modelo es el modelo 3D de ETABS.
            sb.Append("<div class=\"sin-portada\">Imagen de la portada<br><small>Datos del proyecto → Portada → Elegir...</small></div>");
        }

        Cerrar(sb, encPortada, d);

        // ---- indice
        // Ronda 26: las hojas del indice llevan la barra azul a la izquierda, como en la memoria modelo (en el Word va en el encabezado
        // de ese apartado: se repite en cada hoja). Aqui va en la clase «indice» de la hoja (CSS), que la paginacion copia a cada hoja.
        Abrir(sb, encIndice, d, "indice");
        // Como la tabla de contenido de la memoria: «CONTENIDO» con el estilo del Titulo 1; los
        // capitulos en guinda, grandes, con su pagina a la derecha; las secciones con puntos
        // hasta la pagina; las subsecciones mas chicas. Las paginas las pone la paginacion de
        // la vista previa (el script del final), contadas desde el cuerpo, como en Word.
        sb.Append("<p class=\"tit-indice\">Contenido</p>");

        foreach (var t in doc.Indice)
        {
            sb.Append("<p class=\"toc").Append(t.Nivel.ToString(Inv)).Append("\"><a href=\"#s-").Append(H(t.Id)).Append("\">")
              .Append("<span class=\"t\">").Append(H(t.Completo)).Append("</span><span class=\"lider\"></span>")
              .Append("<span class=\"pg\" data-para=\"s-").Append(H(t.Id)).Append("\"></span></a></p>");
        }

        // El indice de figuras en hoja aparte, como en la memoria.
        Cerrar(sb, encIndice, d);
        Abrir(sb, encIndice, d, "indice");
        sb.Append("<p class=\"tit-figuras\">ÍNDICE DE FIGURAS</p>");

        if (doc.Figuras.Count == 0)
        {
            sb.Append("<p class=\"sin-figuras\">Todavía no hay figuras. Pega una captura (Ctrl+V) en una sección y aparece aquí con su página.</p>");
        }
        else
        {

            foreach (var f in doc.Figuras)
            {
                sb.Append("<p class=\"tocfig\"><a href=\"#f-").Append(H(f.Numero)).Append("\"><span class=\"t\">Fig. ").Append(H(f.Numero)).Append(' ')
                  .Append(H(f.Pie)).Append("</span><span class=\"lider\"></span><span class=\"pg\" data-para=\"f-").Append(H(f.Numero))
                  .Append("\"></span></a></p>");
            }
        }

        Cerrar(sb, encIndice, d);

        // ---- cuerpo (la misma paginacion que el Word: ver GeneradorWord.Cuerpo y DisenoMemoria)
        var abierta = false;
        var hojaNueva = true;

        void Nueva(string? clase = "cuerpo")
        {
            if (abierta)
            {
                Cerrar(sb, encCuerpo, d);
            }

            Abrir(sb, encCuerpo, d, clase);
            abierta = true;
            hojaNueva = true;
        }

        void Barra(Barra b) => sb.Append("<div class=\"barra\" style=\"margin-left:").Append(Pt(DisenoMemoria.Pt(b.X)))
            .Append(";margin-top:").Append(Pt(DisenoMemoria.Pt(b.Y))).Append("\"></div>");

        string Titulo(BloqueTitulo t, int nivel, string clase) =>
            $"<h{nivel} id=\"s-{H(t.Id)}\" class=\"{clase}\">{H(t.Completo)}</h{nivel}>";

        var cuerpo = doc.Cuerpo;

        for (var i = 0; i < cuerpo.Count; i++)
        {
            // Una copia del libro dentro de la seccion: su subtitulo, sin numero; la segunda y las que siguen,
            // en hoja nueva (como en el Word).
            if (cuerpo[i] is BloqueCopia copia)
            {
                if (copia.SaltoAntes && !hojaNueva)
                {
                    Nueva();
                }

                sb.Append("<p class=\"copia\" id=\"s-").Append(H(copia.Id)).Append("\">").Append(H(copia.Texto)).Append("</p>");
                hojaNueva = false;
                continue;
            }

            // Un dibujo de CadLink (el refuerzo del muro) o un croquis de la hoja: la misma escena que el EMF del Word.
            if (cuerpo[i] is BloqueDibujo dibujo)
            {
                // Ronda 28: las plantas y los tableros de las losas empiezan hoja (de dos en dos).
                if (dibujo.Figura.HojaNueva && !hojaNueva)
                {
                    Nueva();
                }

                sb.Append(DibujosDeLaMemoria.Html(dibujo, anchoUtilPt));
                hojaNueva = false;
                continue;
            }

            if (cuerpo[i] is BloqueCroquis croquis)
            {
                sb.Append(CroquisHtml(croquis, anchoUtilPt));
                hojaNueva = false;
                continue;
            }

            // Un pedazo de hoja como imagen de CadLink: la misma escena que el EMF del Word, como SVG.
            if (cuerpo[i] is BloqueHojaComoImagen comoImagen)
            {
                var (w, h) = HojaComoImagen.Tamano(comoImagen.Tabla, comoImagen.AnchoPt, anchoUtilPt, AltoHojaComoImagenPt);
                var svg = System.Text.RegularExpressions.Regex.Replace(HojaComoImagen.Svg(comoImagen.Tabla),
                    "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"[^\"]*\" height=\"[^\"]*\"",
                    "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(comoImagen.Tabla.Hoja) + "\" width=\"100%\" height=\"100%\"");
                sb.Append("<div class=\"croquis\" style=\"width:").Append(Pt(w)).Append(";height:").Append(Pt(h)).Append("\">").Append(svg.TrimEnd()).Append("</div>");
                hojaNueva = false;
                continue;
            }

            switch (cuerpo[i])
            {
                case BloqueTitulo { Nivel: 1 } t:
                {
                    Nueva("cuerpo capitulo");
                    sb.Append("<div class=\"lateral\"></div>");

                    // En una sola hoja, como el Word (ronda 23): con una lista larga, menos renglones en blanco y la letra mas chica.
                    var acomodo = DisenoMemoria.AcomodarPortada(t.Completo, t.Contenido.Select(c => (c.Nivel, c.Texto)).ToList(), anchoUtilPt, ArmadorMemoria.AltoUtilPt);
                    var h1 = Titulo(t, 1, "cap");
                    sb.Append(acomodo.Blancos == DisenoMemoria.BlancosCapitulo
                        ? h1
                        : h1.Replace("class=\"cap\"", "class=\"cap\" style=\"margin-top:" + Pt((acomodo.Blancos * 13.8) + 12) + "\"", StringComparison.Ordinal));
                    var seccion = 0;

                    foreach (var (nivel, texto, clave) in t.Contenido)
                    {
                        var r = DisenoMemoria.Renglon(clave, nivel, nivel <= 2 ? seccion++ : seccion);
                        var jc = r.Jc == "both" ? "justify" : r.Jc;
                        sb.Append("<p class=\"lista-cap\" style=\"text-align:").Append(jc)
                          .Append(";margin-left:").Append(Pt(DisenoMemoria.TextoJuntoALaBarraPt + DisenoMemoria.PtTw(r.Izquierda - r.Colgante)))
                          .Append(";margin-right:").Append(Pt(DisenoMemoria.PtTw(r.Derecha)))
                          .Append(";text-indent:").Append(Pt(DisenoMemoria.PtTw(r.PrimeraLinea - r.Colgante)))
                          .Append(";font-size:").Append(Pt(acomodo.MediosPuntos(nivel) / 2.0)).Append("\">").Append(H(texto)).Append(".</p>");
                    }

                    hojaNueva = false;
                    abierta = true;
                    Nueva();
                    break;
                }
                case BloqueTitulo t:
                {
                    BloqueTitulo? padre = null;
                    var hija = t;

                    if (t.Nivel == 2 && i + 1 < cuerpo.Count && cuerpo[i + 1] is BloqueTitulo { Nivel: 3, PegadoAlPadre: true } h3)
                    {
                        padre = t;
                        hija = h3;
                        i++;
                    }

                    var barras = DisenoMemoria.Barras(hija.Nivel, padre is not null);

                    if (!hojaNueva)
                    {
                        Nueva();
                    }

                    sb.Append("<div class=\"hoja-titulo\">");
                    Barra(barras[0]);

                    if (padre is not null)
                    {
                        sb.Append(Titulo(padre, 2, "arriba")
                            .Replace("class=\"arriba\"", $"class=\"arriba\" style=\"text-indent:{Pt(DisenoMemoria.PtTw(DisenoMemoria.SeccionPegadaPrimeraLinea))}\""));
                    }
                    else if (hija.Nivel <= 2)
                    {
                        sb.Append("<p class=\"rotulo\" style=\"margin-left:").Append(Pt(DisenoMemoria.PtTw(DisenoMemoria.RotuloIzquierda - DisenoMemoria.RotuloColgante)))
                          .Append("\">").Append(H(hija.Rotulo)).Append("</p>");
                    }
                    else
                    {
                        sb.Append("<p class=\"rotulo\" style=\"text-indent:").Append(Pt(DisenoMemoria.PtTw(DisenoMemoria.SeccionArribaPrimeraLinea)))
                          .Append("\">").Append(H(hija.Rotulo)).Append("</p>");
                    }

                    Barra(barras[1]);
                    sb.Append(Titulo(hija, hija.Nivel, "centro"));
                    Barra(barras[2]);
                    sb.Append("</div>");
                    hojaNueva = false;
                    Nueva();
                    break;
                }
                case BloqueParrafo p:
                    switch (p.Tipo)
                    {
                        case TipoParrafo.SaltoDePagina:
                            Nueva();
                            continue;
                        case TipoParrafo.Vacio:
                            sb.Append("<p class=\"vacio\">&nbsp;</p>");
                            break;
                        case TipoParrafo.SubtituloEnHojaNueva:
                            if (!hojaNueva)
                            {
                                Nueva();
                            }

                            sb.Append("<p class=\"sub\">").Append(H(p.Texto)).Append("</p>");
                            break;
                        default:
                            var clase = p.Tipo switch
                            {
                                TipoParrafo.Subtitulo => "sub",
                                TipoParrafo.Vineta => "vin",
                                TipoParrafo.Sangria => "sang",
                                TipoParrafo.Centrado => "cen",
                                TipoParrafo.Derecha => "der",
                                _ => "par",
                            };
                            sb.Append("<p class=\"").Append(clase).Append("\">").Append(H(p.Texto)).Append("</p>");
                            break;
                    }

                    hojaNueva = false;
                    break;
                case BloqueImagen im:
                    // Un EMF no lo dibuja el navegador: va su SVG hermano (las figuras de 2.2.1, ronda 25), si lo tiene.
                    var rutaHtml = im.Ruta.EndsWith(".emf", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.ChangeExtension(im.Ruta, ".svg"))
                        ? Path.ChangeExtension(im.Ruta, ".svg")
                        : im.Ruta;
                    // Ronda 26: las del modelo, con menos margen (dos por hoja, como en el Word: DosPorHoja).
                    sb.Append("<figure id=\"f-").Append(H(im.Numero)).Append(DosPorHoja.EsDelModelo(im.Ruta) ? "\" class=\"modelo" : string.Empty).Append("\"><img src=\"").Append(H(new Uri(rutaHtml).AbsoluteUri)).Append('"')
                      .Append(im.AnchoPt is > 0 and var anchoIm ? " style=\"width:" + Pt(Math.Min(anchoIm, anchoUtilPt)) + "\"" : string.Empty).Append(" alt=\"\">")
                      .Append("<figcaption>Fig. ").Append(H(im.Numero)).Append(' ').Append(H(im.Pie)).Append("</figcaption></figure>");
                    hojaNueva = false;
                    break;
                case BloqueDiagrama dg:
                    // El diagrama de interaccion 3D de la hoja: los dos SVG del motor, como en el Word.
                    sb.Append(DiagramaEnLaMemoria.Html(dg, anchoUtilPt));
                    hojaNueva = false;
                    break;
                case BloqueDibujoDeTrabe:
                    // El armado de la trabe de la hoja TRABE: sus SVG, como en el Word (TrabeEnLaMemoria).
                    sb.Append(TrabeEnLaMemoria.Html((BloqueDibujoDeTrabe)cuerpo[i], anchoUtilPt));
                    hojaNueva = false;
                    break;
                case BloqueTabla bt:
                    if (bt.SaltoAntes && !hojaNueva)
                    {
                        Nueva();
                    }
                    Tabla(sb, bt.Tabla, anchoUtilPt);
                    hojaNueva = false;
                    break;
                case BloqueImagenCalculo ic:
                    if (ic.SaltoAntes && !hojaNueva)
                    {
                        Nueva();
                    }

                    // La parte de un pedazo con celdas en blanco: a la misma escala que lo demas, desde su orilla.
                    sb.Append("<img class=\"calc\" src=\"").Append(H(new Uri(ic.Ruta).AbsoluteUri)).Append("\" style=\"width:")
                      .Append(ic.Fraccion is > 0 and < 0.999
                          ? Pt(anchoUtilPt * ic.Fraccion) + ";margin:6pt 0 6pt " + Pt(anchoUtilPt * ic.Margen)
                          : Pt(anchoUtilPt)).Append("\" alt=\"\">");
                    hojaNueva = false;
                    break;
                case BloqueTablaDelModelo tm:
                    // Ronda 26: una tabla de ETABS de 2.1.2, como en el Word.
                    sb.Append(EstadosDeCargaEnLaMemoria.Html(tm, anchoUtilPt));
                    hojaNueva = false;
                    break;
                case BloqueAviso a:
                    sb.Append("<div class=\"aviso\">⚠ ").Append(H(a.Texto)).Append("</div>");
                    break;
            }
        }

        if (!abierta)
        {
            Abrir(sb, encCuerpo, d, "cuerpo");
        }

        Cerrar(sb, encCuerpo, d);
        sb.Append(Paginacion);
        sb.Append(IndicadorDeHoja);
        sb.Append("</body></html>");
        return sb.ToString();
    }

    /// <summary>Lo mas alto que va un pedazo de hoja como imagen en la vista previa (el alto util de la hoja menos su titulo), pt.</summary>
    private const double AltoHojaComoImagenPt = 600;

    /// <summary>Un croquis de la hoja a su tamaño (como Excel al 100 %), sin pasar del ancho de la hoja; centrado.</summary>
    private static string CroquisHtml(BloqueCroquis cq, double anchoUtilPt)
    {
        var k = CroquisEnLaMemoria.PtPorPx(cq, anchoUtilPt);
        var svg = CadLink.Diseno.Graficos.SvgDeEscena.Escribir(cq.Escena);
        svg = System.Text.RegularExpressions.Regex.Replace(svg, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"[^\"]*\" height=\"[^\"]*\"",
            "<svg xmlns=\"http://www.w3.org/2000/svg\" role=\"img\" aria-label=\"" + H(cq.Nombre) + "\" width=\"100%\" height=\"100%\"")
            .Replace(" id=\"fondo\"", string.Empty, StringComparison.Ordinal).Replace(" id=\"primitivas\"", string.Empty, StringComparison.Ordinal);
        // Ronda 28: la grafica del espectro y el mapa se van juntos a la hoja siguiente si no caben (p.junto, como keepNext en el Word).
        return "<div class=\"croquis" + (cq.JuntoAlSiguiente ? " junto" : string.Empty) + "\" style=\"width:" + Pt(cq.Escena.Ancho * k) + ";height:" + Pt(cq.Escena.Alto * k) + "\">" + svg.TrimEnd() + "</div>";
    }

    /// <summary>
    /// Reparte el contenido en hojas carta de verdad, como Word: lo que no cabe en una hoja pasa a
    /// la siguiente (con su encabezado y pie), y una tabla larga se parte por renglones. Luego
    /// numera las hojas del cuerpo desde 1 (igual que el apartado 3 del Word, que reinicia la
    /// numeracion) y pone en el indice la pagina de cada titulo y figura.
    /// </summary>
    private const string Paginacion = @"<script>
(function(){
  function cabe(c){ return c.scrollHeight <= c.clientHeight + 1; }
  function nueva(pag){ const n=pag.cloneNode(true); n.querySelector('.contenido').innerHTML=''; n.removeAttribute('id');
    n.querySelectorAll('[id]').forEach(e=>e.removeAttribute('id')); pag.after(n); return n; }
  function partirTabla(t, destino, c){
    const filas=[...t.rows]; if(filas.length<2) return false;
    const copia=t.cloneNode(false); const cg=t.querySelector('colgroup'); if(cg) copia.appendChild(cg.cloneNode(true));
    destino.prepend(copia);
    if(t.tHead && t.tBodies.length){
      // Una tabla con encabezados (2.1.2, ronda 26): se repiten arriba en la hoja siguiente, como tblHeader en el Word.
      copia.style.marginTop='0';
      copia.appendChild(t.tHead.cloneNode(true)); const cu=document.createElement('tbody'); copia.appendChild(cu); const b=t.tBodies[0];
      if(b.rows.length<2) { copia.remove(); return false; }
      while(!cabe(c) && b.rows.length>1){ cu.insertBefore(b.rows[b.rows.length-1], cu.firstElementChild); }
      return true;
    }
    while(!cabe(c) && t.rows.length>1){ copia.insertBefore(t.rows[t.rows.length-1], copia.querySelector('tr')); }
    if(t.rows.length===0) t.remove();
    return true;
  }
  let i=0, paginas=document.querySelectorAll('.pagina');
  for(let guard=0; guard<5000; guard++){
    paginas=[...document.querySelectorAll('.pagina')];
    if(i>=paginas.length) break;
    const pag=paginas[i], c=pag.querySelector('.contenido');
    if(!c || cabe(c) || pag.classList.contains('portada') || pag.classList.contains('capitulo')){ i++; continue; }
    const sig=nueva(pag), d=sig.querySelector('.contenido');
    let movidos=0;
    while(!cabe(c) && c.lastElementChild){
      const ult=c.lastElementChild;
      if(ult.tagName==='TABLE' && ult.tHead && c.children.length>1 && ult.tBodies.length && ult.tBodies[0].rows.length>1){
        // Una tabla con encabezados que empieza a media hoja: se parte aqui (como en el Word), sin dejar la hoja en blanco abajo.
        const antes=ult.tBodies[0].rows.length;
        if(partirTabla(ult,d,c) && ult.tBodies[0].rows.length<antes && cabe(c)){ movidos++; break; }
      }
      // Ronda 28: una tabla sola en la hoja con su pie arriba (p.junto): se parte aqui, con el pie y sus primeros renglones en esta hoja.
      if(c.children.length===2 && ult.tagName==='TABLE' && ult.previousElementSibling && ult.previousElementSibling.classList.contains('junto')){
        if(partirTabla(ult,d,c)){ movidos++; break; }
      }
      if(c.children.length===1){
        if(ult.tagName==='TABLE' && partirTabla(ult,d,c)){ movidos++; break; }
        if(ult.tagName==='IMG' || ult.tagName==='FIGURE'){ const im=ult.tagName==='IMG'?ult:ult.querySelector('img'); if(im){ im.style.maxHeight=(c.clientHeight-30)+'px'; im.style.width='auto'; im.style.maxWidth='100%'; } break; }
        break;
      }
      d.prepend(ult); movidos++;
    }
    // Ronda 28: el pie de una tabla (p.junto) no se queda solo al pie de la hoja: se va con su tabla.
    while(movidos>0 && c.children.length>1 && c.lastElementChild && c.lastElementChild.classList.contains('junto')){ d.prepend(c.lastElementChild); }
    if(movidos===0 && !d.children.length) sig.remove();
    i++;
  }
  // Numeros de pagina: el cuerpo empieza en 1 (como el apartado 3 del Word); portada e indice sin numero.
  let n=0; const pagDe={};
  document.querySelectorAll('.pagina').forEach(p=>{
    if(!p.classList.contains('cuerpo')) return;
    n++; const np=p.querySelector('.num-pag'); if(np) np.textContent=n;
    p.querySelectorAll('[id]').forEach(e=>{ if(!(e.id in pagDe)) pagDe[e.id]=n; });
  });
  document.querySelectorAll('.pg[data-para]').forEach(s=>{ const v=pagDe[s.dataset.para]; s.textContent=v===undefined?'':v; });
})();
</script>";

    /// <summary>
    /// Ronda 28: «haz que CadLink me muestre hasta abajo cuántas hojas se llevan en total y en qué hoja estoy». Despues de la
    /// paginacion (que ya dejo las hojas como en Word), un letrero fijo abajo a la derecha dice «Hoja 12 de 63» y, en las hojas del
    /// cuerpo, el numero que lleva su pie («pág. 9»: el cuerpo se numera desde 1, como en el Word); en la portada y el indice lo
    /// dice. La hoja en que se esta es la que mas se ve en la ventana; se vuelve a medir al desplazarse o cambiar el tamaño, una
    /// vez por cuadro (requestAnimationFrame). Cada vez que cambia, se le avisa a CadLink con {pagina, total, numero, tipo} (la barra
    /// de abajo de la vista previa lo repite). Al imprimir no sale. El total es el de las hojas de la vista previa, que se reparten
    /// con las mismas reglas que el Word.
    /// </summary>
    public const string IdDelIndicador = "indicador-hoja";

    /// <summary>
    /// Lo que la barra de abajo de la vista previa dice con el aviso de la pagina ({pagina, total, numero, tipo} de IndicadorDeHoja):
    /// «Hoja 12 de 63 · pág. 9», «Hoja 1 de 63 · portada». Null si el mensaje no es ese (la vista de la memoria no manda otros).
    /// </summary>
    public static string? TextoDeLaHoja(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var j = System.Text.Json.JsonDocument.Parse(json);
            var r = j.RootElement;

            if (r.ValueKind != System.Text.Json.JsonValueKind.Object
                || !r.TryGetProperty("pagina", out var p) || p.ValueKind != System.Text.Json.JsonValueKind.Number || !p.TryGetInt32(out var pagina)
                || !r.TryGetProperty("total", out var t) || t.ValueKind != System.Text.Json.JsonValueKind.Number || !t.TryGetInt32(out var total)
                || pagina < 1 || total < pagina)
            {
                return null;
            }

            var numero = r.TryGetProperty("numero", out var n) && n.ValueKind == System.Text.Json.JsonValueKind.String ? (n.GetString() ?? string.Empty).Trim() : string.Empty;
            var tipo = r.TryGetProperty("tipo", out var ti) && ti.ValueKind == System.Text.Json.JsonValueKind.String ? ti.GetString() : null;
            var extra = tipo switch
            {
                "portada" => " · portada",
                "indice" => " · índice",
                _ => numero.Length > 0 ? " · pág. " + numero : string.Empty,
            };
            return "Hoja " + pagina.ToString(Inv) + " de " + total.ToString(Inv) + extra;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private const string IndicadorDeHoja = @"<script>
(function(){
  var paginas=[].slice.call(document.querySelectorAll('.pagina')), total=paginas.length;
  if(!total) return;
  var ind=document.createElement('div'); ind.id='indicador-hoja'; ind.className='indicador-hoja';
  var hoja=document.createElement('span'); hoja.className='ih-hoja'; ind.appendChild(hoja);
  var extra=document.createElement('span'); extra.className='ih-extra'; ind.appendChild(extra);
  document.body.appendChild(ind);
  var enviado='', pendiente=false;
  function alto(){ return window.innerHeight || (document.documentElement && document.documentElement.clientHeight) || 0; }
  function masVisible(){
    var h=alto(), mejor=0, mas=-1;
    for(var i=0;i<total;i++){
      var r=paginas[i].getBoundingClientRect();
      if(r.top>=h && mas>0) break;
      var v=Math.min(r.bottom,h)-Math.max(r.top,0);
      if(v>mas){ mas=v; mejor=i; }
    }
    return mejor;
  }
  function medir(){
    pendiente=false;
    var i=masVisible(), p=paginas[i], np=p.querySelector('.num-pag'), num=np?String(np.textContent||'').trim():'';
    var tipo=p.classList.contains('portada')?'portada':p.classList.contains('indice')?'indice':p.classList.contains('capitulo')?'capitulo':'cuerpo';
    hoja.textContent='Hoja '+(i+1)+' de '+total;
    extra.textContent=tipo==='portada'?' · portada':tipo==='indice'?' · índice':num?' · pág. '+num:'';
    ind.title='Hoja '+(i+1)+' de '+total+' de la vista previa'+(num?' (en su pie dice '+num+')':'');
    var clave=(i+1)+'/'+total+'/'+num;
    if(clave!==enviado){ enviado=clave; if(window.chrome && window.chrome.webview) window.chrome.webview.postMessage({pagina:i+1,total:total,numero:num,tipo:tipo}); }
  }
  function programar(){ if(pendiente) return; pendiente=true; (window.requestAnimationFrame||function(f){ return setTimeout(f,16); })(medir); }
  window.addEventListener('scroll',programar,{passive:true});
  window.addEventListener('resize',programar);
  window.__indicadorDeHoja=medir;
  medir();
})();
</script>";

    /// <summary>Abre una hoja carta: el encabezado de la empresa y el cuerpo.</summary>
    private static void Abrir(StringBuilder sb, EncabezadoFormato? enc, Proyecto.DatosMemoria datos, string? clase)
    {
        sb.Append("<div class=\"pagina").Append(clase is null ? string.Empty : " " + clase).Append("\">");

        if (enc is not null)
        {
            // Como en el Word: el logo arriba a la izquierda; «REALIZA:» y la empresa arriba a la
            // derecha; abajo, a la misma altura, el nombre (a 2 in del margen) y la direccion; y
            // la raya de 6.25 in pegada al margen derecho.
            // La raya va debajo del logo, sin cortarlo (en el Word el logo queda arriba de ella).
            sb.Append(enc.Proyecto is null ? "<div class=\"enc\">" : "<div class=\"enc con-proy\">");

            if (enc.Logo is { } logo)
            {
                sb.Append("<img class=\"logo\" src=\"").Append(logo).Append("\" alt=\"\">");
            }

            // Los textos son los de la memoria (otro ingeniero puede cambiarlos); el formato de
            // cada renglon, el del Word de la empresa.
            var arriba = enc.Derecha.Take(2).Select((l, i) => i == 1 ? l with { Texto = Proyecto.RotulosEmpresa.Empresa(datos) } : l).ToList();
            var estiloDir = enc.Derecha.Skip(2).FirstOrDefault() ?? new LineaEncabezado(string.Empty, 8, false, "595959");
            var direccion = Proyecto.RotulosEmpresa.Direccion(datos).Select(t => estiloDir with { Texto = t }).ToList();
            var estiloNom = enc.Izquierda.FirstOrDefault() ?? new LineaEncabezado(string.Empty, 8, false, "595959");
            var nombre = new[] { Proyecto.RotulosEmpresa.Ingeniero(datos), Proyecto.RotulosEmpresa.Profesion(datos) }
                .Select(t => estiloNom with { Texto = t }).ToList();
            sb.Append("<div class=\"enc-arriba\">");

            foreach (var l in arriba)
            {
                Linea(sb, l, "enc-l");
            }

            sb.Append("</div><div class=\"enc-abajo\"><div class=\"enc-nombre\">");

            foreach (var l in nombre)
            {
                Linea(sb, l, "enc-l");
            }

            sb.Append("</div><div class=\"enc-dir\">");

            foreach (var l in direccion)
            {
                Linea(sb, l, "enc-l");
            }

            sb.Append("</div></div><div class=\"enc-raya\"></div>");

            if (enc.Proyecto is { } pr)
            {
                // Como en la memoria modelo: «PROYECTO: NOMBRE» todo en negritas. Si la memoria
                // aun no tiene nombre se avisa donde va (en el Word queda vacio).
                var nombreProyecto = string.IsNullOrWhiteSpace(datos.Proyecto) ? "(escribe el nombre en «Datos del proyecto»)" : datos.Proyecto.Trim();
                Linea(sb, pr with { Texto = "PROYECTO: " + nombreProyecto, Negrita = true }, "enc-proy");
            }

            sb.Append("</div>");
        }

        sb.Append("<div class=\"contenido\">");
    }

    /// <summary>Cierra la hoja: el pie de la empresa.</summary>
    private static void Cerrar(StringBuilder sb, EncabezadoFormato? enc, Proyecto.DatosMemoria datos)
    {
        sb.Append("</div>");

        if (enc is not null && (enc.PieIzquierda is not null || enc.PieDerecha is not null))
        {
            sb.Append("<div class=\"pie\"><div class=\"pie-raya\"></div><div class=\"pie-textos\">");
            LineaEncabezado Cambiar(LineaEncabezado l) =>
                Proyecto.RotulosEmpresa.Reemplazo(l.Texto, datos) is { } n ? l with { Texto = string.Join(" ", n) } : l;

            Linea(sb, Cambiar(enc.PieIzquierda ?? new LineaEncabezado(string.Empty, 11, false, "595959")), "pie-l");
            Linea(sb, Cambiar(enc.PieDerecha ?? new LineaEncabezado(string.Empty, 11, false, "595959")), "pie-l");
            sb.Append("</div><div class=\"num-pag\"></div></div>");
        }

        sb.Append("</div>");
    }

    private static void Linea(StringBuilder sb, LineaEncabezado l, string clase)
    {
        sb.Append("<div class=\"").Append(clase).Append("\" style=\"font-size:").Append(Pt(l.TamanoPt)).Append(";color:#").Append(l.Color)
          .Append(l.Negrita ? ";font-weight:bold" : string.Empty).Append("\">").Append(H(l.Texto)).Append("</div>");
    }

    /// <summary>
    /// Una hoja de calculo sola, a su tamaño real (sin encoger), para la pestaña «Hojas de
    /// cálculo»: es lo que se ve mientras se calcula en Excel, con los valores en vivo.
    /// </summary>
    /// <remarks>
    /// «dibujos»: las imagenes y formas de Excel de la hoja con la imagen que les toca (data URI
    /// o ruta); se ponen donde estan en la hoja, encima de las celdas y debajo de los botones,
    /// sin tapar los clics (se puede escribir en la celda de abajo).
    /// </remarks>
    public static string Hoja(TablaMemoria? tabla, string titulo, string? aviso, bool oscuro, bool editable = false,
        IReadOnlyList<Excel.BotonMacro>? botones = null, IReadOnlyList<(Excel.ImagenDeHoja Dibujo, string Src)>? dibujos = null)
    {
        var sb = new StringBuilder(64 * 1024);
        var fondo = oscuro ? "#1e1f22" : "#e9ebee";
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(H(titulo)).Append("</title><style>")
          .Append("html,body{margin:0;background:").Append(fondo).Append(";}")
          .Append("body{padding:14px;font-family:Segoe UI,Arial,sans-serif;}")
          .Append(".hoja{background:#fff;display:inline-block;padding:12px;box-shadow:0 1px 4px rgba(0,0,0,.35);}")
          .Append(".aviso{background:#fff4ce;border:1px solid #e0b100;color:#5c4400;padding:6px 8px;margin:0 0 10px 0;font-size:12px;}")
          .Append("table.xl{border-collapse:collapse;table-layout:fixed;}")
          .Append("table.xl td{overflow:hidden;white-space:nowrap;padding:0 1.5pt;line-height:1.15;}")
          .Append("td.ed{cursor:text;}td.ed:hover{outline:1px solid #4a90e2;outline-offset:-1px;}")
          .Append("td.ed:focus{outline:2px solid #1a73e8;outline-offset:-2px;background:#fff !important;white-space:pre;}")
          .Append("td.calc{animation:calc 1s;}@keyframes calc{from{background:#fff3b0;}}")
          .Append(".lienzo{position:relative;display:inline-block;}")
          .Append("button.macro{position:absolute;box-sizing:border-box;font:8.5pt 'Segoe UI',Arial,sans-serif;white-space:normal;line-height:1.1;")
          .Append("padding:1px 3px;border:1px solid #8a8a8a;border-radius:2px;background:linear-gradient(#fdfdfd,#e1e1e1);color:#000;cursor:pointer;overflow:hidden;}")
          .Append("button.macro:hover{border-color:#1a73e8;background:linear-gradient(#eef5ff,#cfe2ff);}")
          .Append("button.macro:active{background:#bcd4f6;}")
          .Append("img.dib{position:absolute;pointer-events:none;}")
          .Append("</style></head><body>");

        if (!string.IsNullOrEmpty(aviso))
        {
            sb.Append("<div class=\"aviso\">").Append(H(aviso)).Append("</div>");
        }

        sb.Append("<div class=\"hoja\">");

        if (tabla is null || tabla.Filas.Count == 0)
        {
            sb.Append("<p>La hoja está vacía.</p>");
        }
        else
        {
            sb.Append("<div class=\"lienzo\">");
            Tabla(sb, tabla, double.MaxValue, editable);

            // Las imagenes y dibujos de Excel, donde estan en la hoja.
            foreach (var (d, src) in dibujos ?? Array.Empty<(Excel.ImagenDeHoja, string)>())
            {
                var x1 = tabla.X(d.Columna1, d.DesplX1);
                var y1 = tabla.Y(d.Fila1, d.DesplY1);
                var x2 = tabla.X(d.Columna2, d.DesplX2);
                var y2 = tabla.Y(d.Fila2, d.DesplY2);

                if (x2 - x1 < 2 || y2 - y1 < 2 || string.IsNullOrEmpty(src))
                {
                    continue;
                }

                sb.Append("<img class=\"dib\" alt=\"").Append(H(d.Nombre)).Append("\" src=\"").Append(H(src))
                  .Append("\" style=\"left:").Append(Pt(x1)).Append(";top:").Append(Pt(y1)).Append(";width:").Append(Pt(x2 - x1))
                  .Append(";height:").Append(Pt(y2 - y1)).Append("\">");
            }

            // Los botones de macro, donde estan en la hoja. Al pulsarlos, CadLink corre la macro en Excel.
            foreach (var b in botones ?? Array.Empty<Excel.BotonMacro>())
            {
                var x1 = tabla.X(b.Columna1, b.DesplX1);
                var y1 = tabla.Y(b.Fila1, b.DesplY1);
                var x2 = tabla.X(b.Columna2, b.DesplX2);
                var y2 = tabla.Y(b.Fila2, b.DesplY2);

                if (x2 - x1 < 4 || y2 - y1 < 4)
                {
                    continue;
                }

                sb.Append("<button class=\"macro\" data-m=\"").Append(H(b.Nombre)).Append("\" title=\"Macro: ").Append(H(b.Nombre))
                  .Append("\" style=\"left:").Append(Pt(x1)).Append(";top:").Append(Pt(y1)).Append(";width:").Append(Pt(x2 - x1))
                  .Append(";height:").Append(Pt(y2 - y1));

                if (b.Relleno is { Length: 6 } r)
                {
                    sb.Append(";background:#").Append(r);
                }

                if (b.ColorTexto is { Length: 6 } c)
                {
                    sb.Append(";color:#").Append(c);
                }

                sb.Append("\">").Append(H(b.Texto)).Append("</button>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div>");

        if (editable)
        {
            // Enter o salir de la celda manda el dato a CadLink; Esc lo deshace; las flechas y Tab
            // pasan a la celda de datos siguiente. CadLink lo escribe en Excel, Excel recalcula y
            // la hoja se vuelve a pintar.
            sb.Append(@"<script>
(function(){
  const eds=[...document.querySelectorAll('td.ed')];
  let antes='';
  function mandar(td){ const v=td.innerText.replace(/\n/g,'');
    if(v!==antes && window.chrome && chrome.webview) chrome.webview.postMessage({f:+td.dataset.f,c:+td.dataset.c,v:v}); antes=v; }
  function ir(td,d){ const i=eds.indexOf(td)+d; if(i>=0&&i<eds.length){ eds[i].focus(); } }
  eds.forEach(td=>{
    td.addEventListener('focus',()=>{ antes=td.innerText; const r=document.createRange(); r.selectNodeContents(td); const s=getSelection(); s.removeAllRanges(); s.addRange(r); });
    td.addEventListener('blur',()=>mandar(td));
    td.addEventListener('keydown',e=>{
      if(e.key==='Enter'){ e.preventDefault(); mandar(td); ir(td,e.shiftKey?-1:1); }
      else if(e.key==='Tab'){ e.preventDefault(); mandar(td); ir(td,e.shiftKey?-1:1); }
      else if(e.key==='Escape'){ td.innerText=antes; td.blur(); }
    });
  });
  const foco=sessionStorage.getItem('foco'); if(foco){ const t=document.querySelector('td.ed[data-f=""'+foco.split(',')[0]+'""][data-c=""'+foco.split(',')[1]+'""]'); if(t) t.focus(); }
  document.querySelectorAll('button.macro').forEach(b=>b.addEventListener('click',()=>{
    if(window.chrome && chrome.webview) chrome.webview.postMessage({macro:b.dataset.m, texto:b.innerText}); }));
  document.addEventListener('focusin',e=>{ if(e.target.dataset&&e.target.dataset.f) sessionStorage.setItem('foco',e.target.dataset.f+','+e.target.dataset.c); });
})();
</script>");
        }

        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static string Vacio(string s, string reemplazo) => string.IsNullOrWhiteSpace(s) ? reemplazo : s;

    private static void Info(StringBuilder sb, string etiqueta, string valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        sb.Append("<p class=\"info\">").Append(H(etiqueta)).Append(": ").Append(H(valor)).Append("</p>");
    }

    public static void Tabla(StringBuilder sb, TablaMemoria t, double anchoUtilPt, bool editable = false)
    {
        var k = EscalaTabla.Factor(t, anchoUtilPt);

        sb.Append("<table class=\"xl\" style=\"width:").Append(Pt(t.AnchoTotalPt * k)).Append("\"><colgroup>");

        foreach (var a in t.AnchosPt)
        {
            sb.Append("<col style=\"width:").Append(Pt(a * k)).Append("\">");
        }

        sb.Append("</colgroup>");

        foreach (var fila in t.Filas)
        {
            sb.Append("<tr style=\"height:").Append(Pt(fila.AltoPt * k)).Append("\">");

            foreach (var c in fila.Celdas)
            {
                if (c is null)
                {
                    continue;
                }

                var e = c.Estilo;
                sb.Append("<td");

                if (c.ColSpan > 1)
                {
                    sb.Append(" colspan=\"").Append(c.ColSpan.ToString(Inv)).Append('"');
                }

                if (c.RowSpan > 1)
                {
                    sb.Append(" rowspan=\"").Append(c.RowSpan.ToString(Inv)).Append('"');
                }

                if (editable && !c.EsFormula)
                {
                    // Los datos (lo que no es formula) se escriben aqui; los resultados los calcula Excel.
                    sb.Append(" class=\"ed\" contenteditable=\"true\" data-f=\"").Append(c.Fila.ToString(Inv))
                      .Append("\" data-c=\"").Append(c.Columna.ToString(Inv)).Append('"');
                }
                else if (editable)
                {
                    sb.Append(" class=\"fx\" title=\"Fórmula: la calcula Excel\"");
                }

                sb.Append(" style=\"");
                sb.Append("font-family:'").Append(H(e.Fuente.Replace("'", string.Empty))).Append("',Arial,sans-serif;");
                sb.Append("font-size:").Append(Pt(EscalaTabla.Letra(e.TamanoPt, k))).Append(';');

                if (e.Negrita)
                {
                    sb.Append("font-weight:bold;");
                }

                if (e.Cursiva)
                {
                    sb.Append("font-style:italic;");
                }

                if (e.Subrayado || e.Tachado)
                {
                    sb.Append("text-decoration:").Append(e.Subrayado ? "underline " : string.Empty).Append(e.Tachado ? "line-through" : string.Empty).Append(';');
                }

                var color = c.ColorFormato ?? e.ColorTexto;

                if (color != "000000")
                {
                    sb.Append("color:#").Append(color).Append(';');
                }

                if (e.Relleno is { } r)
                {
                    sb.Append("background:#").Append(r).Append(';');
                }

                sb.Append("text-align:").Append(c.Alineacion).Append(';');
                sb.Append("vertical-align:").Append(e.VerticalCelda switch { "top" => "top", "center" => "middle", _ => "bottom" }).Append(';');

                if (e.Ajustar)
                {
                    sb.Append("white-space:pre-wrap;");
                }

                if (e.Sangria > 0)
                {
                    sb.Append("padding-left:").Append(Pt((e.Sangria * 7) * k)).Append(';');
                }

                Borde(sb, "left", e.Izquierdo, k);
                Borde(sb, "top", e.Arriba, k);
                Borde(sb, "right", c.Derecho, k);
                Borde(sb, "bottom", c.Abajo, k);
                sb.Append("\">");

                var texto = H(c.Texto).Replace("\n", "<br>");

                if (e.Vertical == "superscript")
                {
                    texto = "<sup>" + texto + "</sup>";
                }
                else if (e.Vertical == "subscript")
                {
                    texto = "<sub>" + texto + "</sub>";
                }

                sb.Append(texto).Append("</td>");
            }

            sb.Append("</tr>");
        }

        sb.Append("</table>");

        if (t.Recortada)
        {
            sb.Append("<div class=\"aviso\">La hoja sigue: se muestran los primeros ").Append(TablaDeHoja.MaximoFilas.ToString(Inv))
              .Append(" renglones.</div>");
        }
    }

    private static void Borde(StringBuilder sb, string lado, BordeExcel b, double k)
    {
        if (!b.Hay)
        {
            return;
        }

        var estilo = b.Estilo switch
        {
            "double" => "double",
            "dotted" or "hair" => "dotted",
            "dashed" or "mediumDashed" or "dashDot" or "dashDotDot" or "mediumDashDot" or "mediumDashDotDot" or "slantDashDot" => "dashed",
            _ => "solid",
        };

        var grueso = b.Estilo == "double" ? 2.0 : Math.Max(0.5, b.GruesoPt * Math.Max(k, 0.6));
        sb.Append("border-").Append(lado).Append(':').Append(Pt(grueso)).Append(' ').Append(estilo).Append(" #").Append(b.Color).Append(';');
    }

    private static string Pt(double v) => v.ToString("0.##", Inv) + "pt";

    private static string H(string s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string Css(double anchoUtilPt, bool oscuro)
    {
        var fondo = oscuro ? "#1e1f22" : "#e9ebee";
        var pagina = 612; // carta: 8.5 in = 612 pt
        var margen = (pagina - anchoUtilPt) / 2;

        return $@"
html,body{{margin:0;background:{fondo};}}
body{{padding:18px 0;font-family:Arial,Helvetica,sans-serif;font-size:12pt;color:#000;}}
.pagina{{background:#fff;width:{Pt(anchoUtilPt)};height:{Pt(792 - 28 - 22)};margin:0 auto 18px auto;padding:28pt {Pt(margen)} 22pt {Pt(margen)};box-shadow:0 1px 4px rgba(0,0,0,.35);display:flex;flex-direction:column;overflow:hidden;}}
@page{{size:8.5in 11in;margin:0;}}
@media print{{html,body{{background:#fff;padding:0;}}.pagina{{margin:0;box-shadow:none;height:{Pt(792 - 28 - 22 - 1)};}}.pagina+.pagina{{break-before:page;}}.aviso{{display:none;}}.enc,.pie{{opacity:1;}}.indicador-hoja{{display:none;}}}}
.indicador-hoja{{position:fixed;right:14px;bottom:12px;z-index:50;background:rgba(32,33,36,.86);color:#fff;font:12px 'Segoe UI',Arial,sans-serif;padding:4px 11px;border-radius:12px;box-shadow:0 1px 4px rgba(0,0,0,.35);pointer-events:none;white-space:nowrap;}}
.indicador-hoja .ih-hoja{{font-weight:600;}}
.indicador-hoja .ih-extra{{opacity:.8;}}
.contenido{{flex:1;min-height:0;padding-top:18pt;overflow:hidden;}}
.num-pag{{text-align:right;color:#8C8C8C;font-size:12pt;font-family:Arial,Helvetica,sans-serif;height:14pt;margin:2pt 4pt 0 0;}}
.enc{{position:relative;font-family:Arial,Helvetica,sans-serif;line-height:1.15;opacity:.5;min-height:92pt;}}
.logo{{position:absolute;left:0;top:0;width:97pt;height:77pt;}}
.enc-arriba{{text-align:right;}}
.enc-abajo{{display:flex;justify-content:space-between;margin-top:12pt;}}
.enc-nombre{{margin-left:153pt;width:126pt;text-align:center;}}
.enc-dir{{text-align:right;}}
.enc-raya{{position:absolute;left:54pt;right:0;top:86pt;border-top:1pt solid #000;}}
.enc-proy{{position:absolute;left:0;right:0;top:88pt;text-align:center;}}
.enc.con-proy{{min-height:110pt;}}
.enc.con-proy .enc-raya{{left:36pt;right:18pt;top:104pt;}}
.enc-proy{{text-align:center;}}
.pie{{font-family:Arial,Helvetica,sans-serif;margin-top:12pt;opacity:.5;}}
.pie-raya{{border-top:0.75pt solid #000;margin:0 18pt 4pt 18pt;}}
.pie-textos{{display:flex;justify-content:space-between;}}
.portada .contenido{{padding-top:20pt;}}
.tit-portada{{text-align:center;font-weight:bold;font-size:36pt;margin:0;}}
.proy-portada{{text-align:center;font-weight:bold;font-size:18pt;margin:0 0 24pt 0;}}
.img-portada{{display:block;margin:12pt auto 0 auto;max-width:323pt;max-height:337pt;}}
.sin-portada{{width:323pt;height:300pt;margin:16pt auto 0 auto;border:1.5pt dashed #b9c3d6;color:#8a94a6;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;font-family:Segoe UI,Arial,sans-serif;font-size:13pt;}}
.capitulo .contenido{{position:relative;}}
.lateral{{position:absolute;left:0;top:{Pt(DisenoMemoria.Pt(DisenoMemoria.LateralY) + 18)};width:{Pt(DisenoMemoria.Pt(DisenoMemoria.LateralAncho))};height:{Pt(DisenoMemoria.Pt(DisenoMemoria.LateralAlto))};background:#{DisenoMemoria.LateralRelleno};border:2.25pt solid #{DisenoMemoria.LateralBorde};box-sizing:border-box;}}
h1.cap{{margin:{Pt(DisenoMemoria.BlancosCapitulo * 13.8 + 12)} 0 14pt {Pt(DisenoMemoria.TextoJuntoALaBarraPt)};text-indent:{Pt(DisenoMemoria.PtTw(DisenoMemoria.CapituloPrimeraLinea))};}}
.lista-cap{{margin-top:0;margin-bottom:0;color:#002060;font-weight:bold;line-height:1.15;}}
.contenido:has(> .hoja-titulo){{display:flex;flex-direction:column;justify-content:center;padding-bottom:60pt;}}
.barra{{width:{Pt(DisenoMemoria.Pt(DisenoMemoria.BarraAncho))};height:{Pt(DisenoMemoria.Pt(DisenoMemoria.BarraAlto))};background:#{DisenoMemoria.BarraColor};margin-bottom:14pt;}}
.rotulo{{font-weight:bold;color:#002060;font-size:20pt;margin:0 0 4pt 0;}}
h2.arriba{{text-align:left;margin:0 0 4pt 0;}}
h2.centro,h3.centro{{text-align:center;margin:0 0 4pt 0;}}
h3.centro{{color:#002060;}}
.sang{{margin:0 0 4pt {Pt(DisenoMemoria.PtTw(DisenoMemoria.SangriaIzquierda))};}}
.der{{text-align:right;font-weight:bold;margin:0 0 4pt 0;}}
.vacio{{margin:0;line-height:1.15;}}
.info{{text-align:center;font-weight:bold;margin:3pt 68pt;line-height:1.4;}}
.tit-indice{{color:#002060;font-size:22pt;font-weight:bold;text-transform:uppercase;margin:0 0 4pt 0;}}
.toc1,.toc2,.toc3,.tocfig{{color:#800000;font-weight:bold;text-transform:uppercase;margin:0;}}
.toc1{{font-size:16pt;margin-top:10pt;}}
.toc2{{font-size:13pt;margin-top:6pt;line-height:1.5;}}
.toc3{{font-size:11pt;margin-left:12pt;}}
.tocfig{{font-family:Calibri,Carlito,'Segoe UI',Arial,sans-serif;font-size:10pt;font-weight:normal;color:#000;text-transform:uppercase;margin:0;line-height:1.22;}}
.indice .contenido{{position:relative;padding-left:{Pt(DisenoMemoria.IndiceTextoPt)};}}
.indice .contenido::before{{content:'';position:absolute;left:{Pt(DisenoMemoria.Pt(DisenoMemoria.IndiceLateralX))};top:0;width:{Pt(DisenoMemoria.Pt(DisenoMemoria.LateralAncho))};height:min({Pt(DisenoMemoria.Pt(DisenoMemoria.IndiceLateralAlto))},calc(100% - 4pt));background:#{DisenoMemoria.LateralRelleno};border:2.25pt solid #{DisenoMemoria.LateralBorde};box-sizing:border-box;}}
.tocfig .lider{{border-bottom:none;}}
.tocfig .t{{display:block;padding-left:24pt;text-indent:-24pt;}}
.tit-figuras{{color:#002060;font-size:20pt;font-weight:bold;margin:0 0 8pt 0;}}
.sin-figuras{{color:#8a8a8a;font-style:italic;font-size:11pt;}}
.toc1 a,.toc2 a,.toc3 a,.tocfig a{{color:inherit;text-decoration:none;display:flex;align-items:baseline;}}
.toc1 a:hover .t,.toc2 a:hover .t,.toc3 a:hover .t,.tocfig a:hover .t{{text-decoration:underline;}}
.lider{{flex:1;margin:0 3pt;border-bottom:1.5pt dotted #800000;min-width:6pt;}}
.toc1 .lider{{border-bottom:none;}}
.pg{{min-width:14pt;text-align:right;}}
.nota-indice{{color:#888;font-size:9pt;font-style:italic;margin-top:24pt;}}
h1{{color:#002060;font-size:22pt;text-transform:uppercase;margin:12pt 0 6pt 0;}}
h2{{color:#002060;font-size:20pt;text-transform:uppercase;margin:12pt 0 6pt 0;line-height:1.5;}}
h3{{color:#1F3763;font-size:16pt;margin:12pt 0 4pt 0;line-height:1.5;}}
.par{{text-align:justify;margin:0 0 8pt {Pt(DisenoMemoria.PtTw(DisenoMemoria.TextoIzquierda))};}}
.sub{{font-weight:bold;margin:12pt 0 6pt 0;}}
.copia{{font-weight:bold;color:#002060;font-size:13pt;margin:0 0 8pt 0;padding-bottom:2pt;border-bottom:1pt solid #002060;}}
.vin{{text-align:justify;margin:0 0 4pt 57pt;text-indent:-18pt;}}
.vin::before{{content:'•';display:inline-block;width:18pt;}}
.cen{{text-align:center;margin:0 0 6pt 0;}}
figure{{margin:12pt 0;text-align:center;}}
figure.modelo{{margin:6pt 0;}}
img.calc{{display:block;margin:6pt auto;}}
figure img{{max-width:100%;max-height:640pt;}}
figcaption{{font-style:italic;margin-top:4pt;}}
p.pie-tabla{{font-style:italic;text-align:center;margin:10pt 0 3pt 0;}}
.croquis{{margin:6pt auto;}}
.nota-dibujo{{font-size:8pt;text-align:left;margin:2pt 0 0 0;line-height:1.2;}}
.origen{{font-size:8pt;color:#8a8a8a;margin:10pt 0 2pt 0;font-family:Segoe UI,Arial,sans-serif;}}
.salto{{border-top:2px dashed #b9c3d6;margin:18pt 0 8pt 0;}}
.aviso{{background:#fff4ce;border:1px solid #e0b100;color:#5c4400;padding:6pt 8pt;margin:8pt 0;font-size:10pt;font-family:Segoe UI,Arial,sans-serif;}}
{EstadosDeCargaEnLaMemoria.Css}
table.xl{{border-collapse:collapse;table-layout:fixed;margin:0 auto 6pt auto;}}
table.xl td{{overflow:hidden;white-space:nowrap;padding:0 1.5pt;line-height:1.15;}}
";
    }
}
