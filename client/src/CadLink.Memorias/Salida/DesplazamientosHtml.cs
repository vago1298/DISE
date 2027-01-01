using System.Globalization;
using System.Net;
using System.Text;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Macros;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  DESPLAZAMIENTOS HORIZONTALES: CADA TABLA CON SU MODELO 3D A UN LADO, ANIMADO COMO LOS MODOS (RONDA 22)
//
//  «que se ponga ahi alado de cada tabla para cada caso de los 4 diferentes». En la app de la hoja (GeneradorApp), cada una de las
//  cuatro tablas (servicio X y Y, colapso X y Y) va a la izquierda y a su derecha un lienzo con el modelo deformado por su caso, con lo
//  que leyo de ETABS o de SAP2000 el boton de CadLink (Calculo/DesplazamientosEnLaVista, DesplazamientosDeEtabs). En una ventana
//  angosta (cuando la tabla y el 3D no caben lado a lado) el 3D va debajo de su tabla. Arriba de la primera tabla, el recuadro de la lectura: que se leyo, de que
//  programa, version y modelo, cuando, si el modelo cambio despues, los nombres de los cuatro casos (se escriben ahi; vacio = el de
//  siempre) y los botones «Leer desplazamientos de ETABS» y «… de SAP2000» (los corre CadLink, con el modo ETABS 21 / ETABS 22+ de la
//  App, como cualquier boton: la clase «macro»). Antes de leer, cada lienzo es un aviso con los mismos botones.
//
//  EL DIBUJO es el de los modos (ModosHtml): la misma vista ortografica (la 3D de ETABS, planta 225°, elevacion 35°; planta y
//  elevaciones fijas; arrastrar gira, la rueda acerca, doble clic encuadra), la estructura sin deformar en gris tenue y la deformada
//  encima, en los colores de STRUCTURAL DESIGN del tema; aqui la deformada va de azul (no se mueve) a rojo (el desplazamiento mayor del
//  estado), con su escala en mm a la derecha, los mismos de la figura de la memoria (ModosEnTresD.ColorDe). Se anima de 0 al maximo
//  ((1 − cos fase)/2: la envolvente de un espectro no tiene signo, asi que no oscila de lado a lado como un modo) o se deja quieta en
//  el maximo. La amplificacion, la de la memoria: el nudo que mas se mueve del estado a 10 % de la altura (o 6 % del lado mayor de la
//  planta), la misma en X y en Y; se cambia en la caja «× N» (mm dibujados por mm). En colapso, los desplazamientos van por la Q de
//  la tabla, como la hoja (Өdiseño = Өreal·Q). La figura de 2.3.6 y 2.3.7 de la memoria es la «foto» de esto (DesplazamientosEnTresD).
//
//  EL ENCUADRE, el de los modos arreglado: la caja en pantalla del modelo y su deformada llena el lienzo (con lugar para la escala),
//  al abrir, al cambiar el ancho (ResizeObserver) y con otra amplificacion o vista fija; el alto es el que pide el modelo a ese ancho.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class DesplazamientosHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string N(double v, string f = "0.###") => (Math.Abs(v) < 1e-12 ? 0 : v).ToString(f, Inv);

    /// <summary>Los dos botones de leer (clase «macro»: la pagina los manda a la ventana, que los corre con CadLink).</summary>
    private static void Botones(StringBuilder sb, bool otraVez)
    {
        foreach (var (macro, programa) in new[] { (MacrosDeCadLink.LeerDesplazamientosEtabs, "ETABS"), (MacrosDeCadLink.LeerDesplazamientosSap2000, "SAP2000") })
        {
            sb.Append("<button type=\"button\" class=\"macro dz-leer\" data-m=\"").Append(H(macro)).Append("\" title=\"")
              .Append(H($"Lee de {programa} (el modelo abierto y analizado) la geometría y los desplazamientos de los nudos de los cuatro casos; los guarda en tu copia del libro, no en la hoja. Usa el modo de conexión de la barra de arriba (ETABS 21 / ETABS 22+)."))
              .Append("\">▶ ").Append(otraVez ? "Volver a leer de " : "Leer desplazamientos de ").Append(programa).Append("</button>");
        }
    }

    /// <summary>El recuadro de la lectura, arriba de la primera tabla.</summary>
    public static string Cabeza(DesplazamientosApp d)
    {
        var sb = new StringBuilder(4096);
        var l = d.Leidos;
        sb.Append("<div class=\"dz-cabecera\" id=\"dz-cabecera\"><div class=\"dz-titulo\">Cómo se mueve el edificio: los desplazamientos de ETABS o SAP2000 en 3D</div>");

        if (l is null)
        {
            sb.Append("<p class=\"dz-estado\" id=\"dz-estado\">Todavía no se leen los desplazamientos de los nudos. Abre el modelo analizado en ETABS o en SAP2000 y pulsa un botón: ")
              .Append("cada tabla tendrá a su lado el modelo deformado por su caso, y la memoria (2.3.6 y 2.3.7) su foto.</p>");
        }
        else
        {
            var cuando = l.Leido.Replace('T', ' ');
            var estado = $"Leídos de {l.ProgramaYVersion}"
                + (l.ArchivoCorto.Length > 0 ? $" del modelo «{l.ArchivoCorto}»" : string.Empty) + (cuando.Length > 0 ? $" el {cuando}" : string.Empty)
                + $": {l.Nudos.ToString("#,0", Inv)} nudos, {l.NumeroDeBarras.ToString("#,0", Inv)} barras y {l.NumeroDeAreas.ToString("#,0", Inv)} áreas; "
                + string.Join(", ", l.Casos.Select(c => $"{c.DelRol!.EnFrase} «{c.Nombre}»")) + ". Coordenadas en m y desplazamientos en mm"
                + (!string.IsNullOrEmpty(l.Unidades) ? $" ({l.Programa} se quedó con sus unidades, {l.Unidades})." : ".");
            sb.Append("<p class=\"dz-estado\" id=\"dz-estado\">").Append(H(estado))
              .Append("</p>");
        }

        if (d.Viejo is { } viejo)
        {
            sb.Append("<div class=\"dz-aviso\" id=\"dz-viejo\">").Append(H(viejo)).Append("</div>");
        }

        // Los nombres de los casos: datos de CadLink de la hoja (renglon 0, columnas 11 a 14); vacio = el de siempre.
        sb.Append("<div class=\"dz-casos\">");

        for (var i = 0; i < DesplazamientosDeEtabs.Roles.Count; i++)
        {
            var r = DesplazamientosDeEtabs.Roles[i];
            var escrito = i < d.Escritos.Count ? d.Escritos[i] : string.Empty;
            sb.Append("<label class=\"dz-caso\" title=\"").Append(H($"El nombre del caso o combinación de {r.EnFrase} en tu modelo. Vacío = «{r.PorOmision}»; también se reconocen sus variantes (SERVICIO_X, SERVX, SX DIN…) sin mayúsculas ni espacios."))
              .Append("\"><span class=\"dz-rot\">").Append(H(r.Texto)).Append("</span><input type=\"text\" class=\"dato dz-nombre\" id=\"v0_").Append((11 + i).ToString(Inv))
              .Append("\" data-f=\"0\" data-c=\"").Append((11 + i).ToString(Inv)).Append("\" value=\"").Append(H(escrito)).Append("\" placeholder=\"").Append(H(r.PorOmision))
              .Append("\" aria-label=\"").Append(H("Caso de " + r.EnFrase)).Append("\"></label>");
        }

        sb.Append("</div><div class=\"dz-acciones\">");
        Botones(sb, l is not null);

        // Ronda 23: con «Extruido», de donde salen las secciones (se leen con los desplazamientos).
        if (l is not null)
        {
            var m = DesplazamientosEnTresD.ModeloDe(l);
            var texto = SeccionesDelModelo.Alinear(d.Secciones, m.Xyz, m.Barras, m.Areas).Texto(d.Secciones)
                .Replace("lee las secciones de ETABS o SAP2000", "vuelve a leer los desplazamientos (también leen las secciones)", StringComparison.Ordinal);
            sb.Append("</div><p class=\"dz-nota\" id=\"dz-secciones\" hidden>").Append(H(texto)).Append("</p><div>");
        }

        sb.Append("</div><p class=\"dz-nota\">").Append(H("De cada caso se toma, nudo por nudo, el desplazamiento de mayor magnitud (un espectro de respuesta da la envolvente). "
            + "Lo leído va en tu copia del libro, en la parte de CadLink (Excel la conserva y no la muestra): la plantilla y las hojas no cambian.")).Append("</p></div>");
        return sb.ToString();
    }

    /// <summary>Lo que abre el par tabla–3D (antes de la tabla).</summary>
    public static string Antes(string rol) => "<div class=\"dz-par\" id=\"dz-par-" + rol + "\"><div class=\"dz-izq\">";

    /// <summary>Lo que cierra la tabla y pone su 3D a la derecha (o el aviso con los botones).</summary>
    public static string Despues(DesplazamientosApp d, string rol)
    {
        var r = DesplazamientosDeEtabs.Roles.First(x => x.Rol == rol);
        var t = d.Tabla(rol);
        var c = d.Leidos?.Caso(rol);
        var sb = new StringBuilder(2048);
        sb.Append("</div><div class=\"dz-3d\" id=\"dz-").Append(rol).Append('"').Append(c is null ? string.Empty : " data-rol=\"" + rol + "\"").Append('>');
        sb.Append("<div class=\"dz-cabeza\"><span class=\"dz-titulo3d\">").Append(H((r.Estado == "colapso" ? "Colapso" : "Servicio") + " · dirección " + r.Direccion)).Append("</span>");

        if (c is null || d.Leidos is not { } l)
        {
            sb.Append("<span class=\"dz-sub\">caso «").Append(H(d.Buscado(r))).Append("»</span></div><div class=\"dz-vacio\">");
            sb.Append("<p>").Append(H(d.Leidos is null
                ? $"Aquí se verá cómo se mueve el modelo con «{d.Buscado(r)}», animado como los modos de vibrar. Todavía no se leen los desplazamientos de los nudos:"
                : $"En la última lectura no estaba «{d.Buscado(r)}» en el modelo (o no trajo resultados): escribe arriba su nombre y vuelve a leer.")).Append("</p>");
            Botones(sb, d.Leidos is not null);
            sb.Append("</div></div></div>");
            return sb.ToString();
        }

        var q = t is { EsColapso: true } ? t.Factor : 1;
        var (mm, _) = c.Mayor;
        sb.Append("<span class=\"dz-sub\">").Append(H($"«{c.Nombre}» de {l.Programa} · máx. {N(mm * q, "0.##")} mm" + (q != 1 ? $" (× Q = {N(q, "0.##")})" : string.Empty)))
          .Append("</span></div>");
        sb.Append("<div class=\"dz-lienzo\"><canvas id=\"dz-lienzo-").Append(rol).Append("\" role=\"img\" aria-label=\"")
          .Append(H($"Deformada de {r.EnFrase} (caso {c.Nombre}) sobre la estructura sin deformar")).Append("\"></canvas></div>");
        sb.Append("<div class=\"dz-mandos\"><button type=\"button\" class=\"dz-b dz-principal dz-jugando\" data-dz=\"animar\" aria-pressed=\"true\" title=\"Anima de 0 al desplazamiento máximo, o pausa\">Pausar</button>")
          .Append("<button type=\"button\" class=\"dz-b\" data-dz=\"quieta\" title=\"La deformada quieta, en su máximo (la de la memoria)\">Deformada máxima</button>")
          .Append("<label class=\"dz-campo\" title=\"Cuántos mm del dibujo por mm de desplazamiento (al abrir, el de la memoria: el nudo que más se mueve a 10 % de la altura)\"><span class=\"dz-rot\">× </span><input type=\"number\" class=\"dz-caja\" data-dz=\"factor\" min=\"1\" step=\"any\" aria-label=\"Amplificación de la deformada\"></label>")
          .Append("<span class=\"dz-sep\"></span>")
          .Append("<button type=\"button\" class=\"dz-b\" data-dz=\"3d\" title=\"La vista 3D de ETABS (planta 225°, elevación 35°)\">3D</button>")
          .Append("<button type=\"button\" class=\"dz-b\" data-dz=\"planta\" title=\"Desde arriba\">Planta</button>")
          .Append("<button type=\"button\" class=\"dz-b\" data-dz=\"elevx\" title=\"De frente, desde −Y\">Elev. X</button>")
          .Append("<button type=\"button\" class=\"dz-b\" data-dz=\"elevy\" title=\"De lado, desde +X\">Elev. Y</button>")
          .Append("<span class=\"dz-sep\"></span>").Append(SolidosHtml.Botones("dz")).Append("</div>");

        // La tabla contra lo leido: si el mayor ∆real de la tabla no se parece al mayor desplazamiento leido en su direccion, se dice.
        var mayor = c.MayorEnSuDireccion;
        var tabla = t is null || t.Entrepisos.Count == 0 ? 0 : t.Entrepisos.Max(e => Math.Abs(e.Desplazamiento));

        if (tabla > 0 && mayor > 0 && Math.Abs(mayor - tabla) > 0.15 * Math.Max(mayor, tabla))
        {
            sb.Append("<p class=\"dz-aviso dz-difiere\">").Append(H($"El ∆real mayor de la tabla ({N(tabla, "0.##")} mm) no se parece al desplazamiento mayor en {r.Direccion} leído de {l.Programa} "
                + $"({N(mayor, "0.##")} mm): la tabla o lo leído es de otro análisis (vuelve a pulsar «ETABS_Actualizar_Todo» o a leer).")).Append("</p>");
        }

        var nota = (c.EsCombinacion ? "Combinación" : "Caso") + (c.EsEnvolvente ? " con envolvente: el máximo de cada nudo" : string.Empty)
                   + $", {c.ConResultado.ToString("#,0", Inv)} nudos con resultado. Arrastra para girar, acerca con la rueda, doble clic encuadra.";
        sb.Append("<p class=\"dz-nota\">").Append(H(nota)).Append("</p>");
        sb.Append("</div></div>");
        return sb.ToString();
    }

    /// <summary>
    /// Los datos del script (window.__despl): «m» el modelo (nudos en m, barras y areas), «c» de cada papel sus desplazamientos (mm, por Q en
    /// colapso), el maximo del estado y la amplificacion de la memoria (mm del dibujo por mm), «p» los colores del tema y la escala, «v»
    /// la vista inicial. Null si no hay nada leido (no hay lienzos).
    /// </summary>
    public static string? Datos(DesplazamientosApp d, bool oscuro)
    {
        if (d.Leidos is not { } l || l.Casos.Count == 0)
        {
            return null;
        }

        var m = DesplazamientosEnTresD.ModeloDe(l);
        var amp = DesplazamientosEnTresD.Amplitud(m);
        var formas = DesplazamientosEnTresD.Formas(l, d.Tablas);
        var sb = new StringBuilder(64 + (l.Nudos * 30 * (1 + l.Casos.Count)));
        sb.Append("{\"m\":{\"n\":[");

        for (var i = 0; i < l.Xyz.Length; i++)
        {
            sb.Append(i > 0 ? "," : string.Empty).Append(N(l.Xyz[i], "0.####"));
        }

        sb.Append("],\"b\":[").Append(string.Join(",", l.Barras.Select(x => x.ToString(Inv)))).Append("],\"a\":[").Append(string.Join(",", l.Areas.Select(x => x.ToString(Inv))))
          .Append("],\"h\":").Append(N(m.Altura, "0.####")).Append("},\"c\":{");
        var primero = true;

        foreach (var c in l.Casos)
        {
            var (_, umax, q) = formas[c.Rol];
            sb.Append(primero ? string.Empty : ",").Append('"').Append(c.Rol).Append("\":{\"u\":[");
            primero = false;

            for (var i = 0; i < l.Nudos; i++)
            {
                sb.Append(i > 0 ? "," : string.Empty).Append(N(c.U[4 * i] * q, "0.####")).Append(',').Append(N(c.U[(4 * i) + 1] * q, "0.####")).Append(',')
                  .Append(N(c.U[(4 * i) + 2] * q, "0.####"));
            }

            sb.Append("],\"max\":").Append(N(umax, "0.####")).Append(",\"f\":").Append(N(umax > 0 ? amp * 1000 / umax : 1, "0.#")).Append(",\"q\":").Append(N(q, "0.###"))
              .Append(",\"col\":").Append(c.DelRol!.Estado == "colapso" ? "true" : "false").Append('}');
        }

        // Ronda 23, lo de «Extruido»: las medidas de cada barra y area (SolidosHtml.Datos) y lo escogido en el libro.
        sb.Append("},\"s\":").Append(SolidosHtml.Datos(SeccionesDelModelo.Alinear(d.Secciones, m.Xyz, m.Barras, m.Areas), d.Secciones))
          .Append(",\"es\":").Append(SolidosHtml.Escogido(d.Estilo));
        sb.Append(",\"p\":").Append(ModosHtml.Paleta(oscuro)).Append(",\"e\":[")
          .Append(string.Join(",", ModosEnTresD.Paradas.Select(x => "[" + N(x.T) + "," + x.C.R.ToString(Inv) + "," + x.C.G.ToString(Inv) + "," + x.C.B.ToString(Inv) + "]")))
          .Append("],\"v\":{\"az\":").Append(N(ModosHtml.AzimutInicial)).Append(",\"el\":").Append(N(ModosHtml.ElevacionInicial)).Append("}}");
        return sb.ToString();
    }

    /// <summary>Lo de la pagina, con la paleta de STRUCTURAL DESIGN del tema (los pares de ModosHtml.Css).</summary>
    public static string Css(bool oscuro)
    {
        var tarjeta = oscuro ? "#15191e" : "#ffffff";
        var panel = oscuro ? "#1b2027" : "#f6f7f9";
        var borde = oscuro ? "#343b45" : "#dcdfe3";
        var bordeFuerte = oscuro ? "#4a5360" : "#c3c8cf";
        var texto = oscuro ? "#e3e7ec" : "#1f2328";
        var tenue = oscuro ? "#98a2ae" : "#6b7280";
        var marca = oscuro ? "#5b86c4" : "#1c3557";
        var phi = oscuro ? "#cbd5e1" : "#334155";
        var aviso = oscuro ? "background:#3a300f;color:#ffe69c;border:1px solid #6b5a1e;" : "background:#fff3cd;color:#664d03;border:1px solid #ffe69c;";
        return $@"
.dz-cabecera{{border:1px solid {borde};border-radius:6px;background:{panel};padding:8px 12px;margin:6px 0 10px 0;}}
.dz-titulo{{font-weight:600;color:{texto};}}
.dz-estado{{margin:4px 0;color:{texto};font-size:12.5px;}}
.dz-casos{{display:flex;flex-wrap:wrap;gap:6px 14px;margin:6px 0;}}
.dz-caso{{display:flex;align-items:center;gap:6px;font-size:12px;}}
.dz-rot{{color:{tenue};}}
.dz-nombre{{width:130px;}}
.dz-acciones{{display:flex;flex-wrap:wrap;gap:6px;margin:6px 0 2px 0;}}
.dz-nota{{color:{tenue};font-size:11.5px;margin:4px 0 0 0;}}
.dz-aviso{{{aviso}border-radius:6px;padding:6px 10px;margin:6px 0;font-size:12px;}}
.dz-par{{display:flex;flex-wrap:wrap;gap:14px;align-items:flex-start;margin:4px 0 14px 0;}}
.dz-izq{{flex:0 0 auto;max-width:100%;min-width:0;}}
.dz-3d{{flex:1 1 280px;min-width:260px;border:1px solid {borde};border-radius:6px;background:{tarjeta};padding:6px 8px;}}
.dz-cabeza{{display:flex;flex-wrap:wrap;gap:2px 8px;align-items:baseline;margin:0 0 4px 0;}}
.dz-titulo3d{{font-weight:600;color:{texto};font-size:12.5px;}}
.dz-sub{{color:{tenue};font-size:11.5px;}}
.dz-lienzo{{position:relative;border:1px solid {borde};border-radius:5px;overflow:hidden;background:{tarjeta};}}
.dz-lienzo canvas{{display:block;width:100%;touch-action:none;cursor:grab;}}
.dz-lienzo canvas.dz-arrastre{{cursor:grabbing;}}
.dz-mandos{{display:flex;flex-wrap:wrap;gap:5px 6px;align-items:center;margin:6px 0 0 0;}}
.dz-campo{{display:flex;align-items:center;gap:3px;}}
.dz-caja{{font:inherit;font-size:12px;width:70px;padding:2px 5px;border:1px solid {bordeFuerte};border-radius:5px;background:{tarjeta};color:{texto};}}
.dz-sep{{flex:0 0 6px;}}
.dz-b{{font:inherit;font-size:12px;padding:2px 8px;border:1px solid {phi};border-radius:5px;background:{tarjeta};color:{phi};cursor:pointer;}}
.dz-b:hover{{background:{phi};color:{tarjeta};}}
.dz-b.dz-principal{{border-color:{marca};color:{marca};}}
.dz-b.dz-principal.dz-jugando{{background:{marca};color:#fff;}}
.dz-vacio{{border:1px dashed {bordeFuerte};border-radius:5px;padding:14px 12px;min-height:160px;color:{tenue};font-size:12.5px;display:flex;flex-direction:column;gap:8px;justify-content:center;}}
.dz-vacio p{{margin:0;}}
.dz-vacio .macro{{align-self:flex-start;}}
@media (max-width:760px){{.dz-par{{flex-direction:column;align-items:stretch;}}.dz-3d{{min-width:0;}}}}
" + SolidosHtml.Css("dz", oscuro) + "\n";
    }

    /// <summary>El script de los cuatro lienzos: va despues del de la pagina, solo si hay algo leido.</summary>
    public const string Script = @"<script>
(function(){
  // ---- Los desplazamientos de ETABS o SAP2000 en 3D junto a cada tabla (DesplazamientosHtml): la estructura sin deformar en gris
  // tenue y la deformada de su caso encima, de azul a rojo, de 0 al maximo; con la vista y el encuadre de los modos (ModosHtml).
  var Z=window.__despl; if(!Z||!Z.m) return;
  var M=Z.m, P=Z.p, X=M.n, nN=X.length/3, B=M.b, nB=B.length/2, A=[], i, d;
  for(i=0;i<M.a.length;){ var nv=M.a[i+1]; A.push({m:M.a[i]===1, v:M.a.slice(i+2,i+2+nv)}); i+=2+nv; }
  var nA=A.length, MARGEN=16, LEYENDA=70, PASO=0.25, VEL=25, GPX=0.4;
  var lo=[Infinity,Infinity,Infinity], hi=[-Infinity,-Infinity,-Infinity], c0=[0,0,0];
  for(i=0;i<nN;i++) for(d=0;d<3;d++){ var x=X[3*i+d]; if(x<lo[d]) lo[d]=x; if(x>hi[d]) hi[d]=x; }
  for(d=0;d<3;d++) c0[d]=nN?(lo[d]+hi[d])/2:0;
  var radio=Math.max(hi[0]-lo[0],hi[1]-lo[1],hi[2]-lo[2])/2||1;
  var usados=[], marca=new Uint8Array(nN);
  for(i=0;i<B.length;i++) marca[B[i]]=1;
  A.forEach(function(a){ for(var j=0;j<a.v.length;j++) marca[a.v[j]]=1; });
  for(i=0;i<nN;i++) if(marca[i]) usados.push(i);
  if(!usados.length) for(i=0;i<nN;i++) usados.push(i);
  function reloj(){ return window.performance&&performance.now?performance.now():Date.now(); }
  var pedirCuadro=window.requestAnimationFrame?function(f){ return window.requestAnimationFrame(f); }:function(f){ return setTimeout(function(){ f(reloj()); },16); };
  function limita(v,a,b){ return v<a?a:v>b?b:v; }
  // La escala de colores de la memoria (ModosEnTresD.ColorDe), en 24 tonos.
  var TONOS=24, tonos=[];
  function colorDe(t){ t=limita(t,0,1); var E=Z.e; for(var k=1;k<E.length;k++){ if(t<=E[k][0]){ var f=(t-E[k-1][0])/(E[k][0]-E[k-1][0]); return [Math.round(E[k-1][1]+(E[k][1]-E[k-1][1])*f),Math.round(E[k-1][2]+(E[k][2]-E[k-1][2])*f),Math.round(E[k-1][3]+(E[k][3]-E[k-1][3])*f)]; } } return [E[E.length-1][1],E[E.length-1][2],E[E.length-1][3]]; }
  for(i=0;i<TONOS;i++){ var cc=colorDe(i/(TONOS-1)); tonos.push('rgb('+cc[0]+','+cc[1]+','+cc[2]+')'); }
  function tono(t){ return Math.round(limita(t,0,1)*(TONOS-1)); }
  function rgba(t,a){ var cc=colorDe(t); return 'rgba('+cc[0]+','+cc[1]+','+cc[2]+','+a+')'; }
  // «Líneas / Extruido» (ronda 23, SolidosHtml): la geometria de los solidos se arma una vez para los cuatro lienzos, cada uno con su vista.
  var CS=window.CadLinkSolidos, estilo=CS?CS.escogido(Z.es):'lineas', GEO=null, vistas={};
  function geo(){ if(!GEO&&CS&&Z.s) GEO=CS.armar(X,B,A,Z.s.b,Z.s.a); return GEO; }

  function Vista(caja,rol,C){
    var lienzo=caja.querySelector('canvas'), ctx=lienzo&&lienzo.getContext?lienzo.getContext('2d'):null;
    var botones=caja.querySelectorAll('[data-dz]'), cajaF=null, btAnimar=null;
    for(var b0=0;b0<botones.length;b0++){ if(botones[b0].dataset.dz==='factor') cajaF=botones[b0]; if(botones[b0].dataset.dz==='animar') btAnimar=botones[b0]; }
    var U=C.u, mag=new Float64Array(nN);
    for(var q=0;q<nN;q++) mag[q]=C.max>0?Math.sqrt(U[3*q]*U[3*q]+U[3*q+1]*U[3*q+1])/C.max:0;
    var E={az:Z.v.az,el:Z.v.el,f:C.f,fase:Math.PI,jugando:true,quieta:false,zoom:1,dx:0,dy:0};
    var W=480,H=340,dpr=1,k0=1,k=1,ox=0,oy=0,CX=0,CY=0,cam=null,porEncuadrar=true,cuadros=0,visible=true,pedido=0,ultimo=null;
    var sx0=new Float64Array(nN), sy0=new Float64Array(nN), sx=new Float64Array(nN), sy=new Float64Array(nN), pz=new Float64Array(nN);
    var SOL=null;
    function extruido(){ if(estilo!=='extruido') return false; if(!SOL&&geo()){ SOL=CS.Solidos(GEO,colorDe,TONOS); SOL.colores(mag); } return !!SOL; }
    function ejesDe(az,el){ var a=az*Math.PI/180, e=el*Math.PI/180, sa=Math.sin(a), ca=Math.cos(a), se=Math.sin(e), ce=Math.cos(e); return {rx:-sa,ry:ca,ux:-se*ca,uy:-se*sa,uz:ce,ex:ce*ca,ey:ce*sa,ez:se}; }
    // La caja en pantalla (sin escala) del modelo y de su deformada maxima con la amplificacion f.
    function cajaEnPantalla(cm,f){
      var x0=Infinity,x1=-Infinity,y0=Infinity,y1=-Infinity, a=f/1000;
      for(var t=0;t<usados.length;t++){ var n=usados[t];
        for(var s=0;s<2;s++){ var x=X[3*n]-c0[0]+(s?a*U[3*n]:0), y=X[3*n+1]-c0[1]+(s?a*U[3*n+1]:0), z=X[3*n+2]-c0[2]+(s?a*U[3*n+2]:0);
          var px=x*cm.rx+y*cm.ry, py=-(x*cm.ux+y*cm.uy+z*cm.uz); if(px<x0) x0=px; if(px>x1) x1=px; if(py<y0) y0=py; if(py>y1) y1=py; } }
      if(!(x1>=x0)){ x0=y0=-radio; x1=y1=radio; }
      return {x0:x0,x1:x1,y0:y0,y1:y1,w:x1-x0,h:y1-y0};
    }
    function medir(){
      if(!lienzo) return;
      W=Math.max(260,(lienzo.parentNode&&lienzo.parentNode.clientWidth)||lienzo.clientWidth||480);
      var c=cajaEnPantalla(ejesDe(Z.v.az,Z.v.el),E.f);
      H=Math.round(limita((W-2*MARGEN-LEYENDA)*(c.h/(c.w||1))+2*MARGEN,240,400));
      dpr=window.devicePixelRatio||1; lienzo.width=Math.round(W*dpr); lienzo.height=Math.round(H*dpr); if(lienzo.style) lienzo.style.height=H+'px';
      porEncuadrar=true;
    }
    function encuadrar(){
      var c=cajaEnPantalla(cam,E.f);
      k0=Math.min((W-2*MARGEN-LEYENDA)/(c.w||1),(H-2*MARGEN)/(c.h||1));
      if(!(k0>0&&isFinite(k0))){ k0=(Math.min(W,H)/2-MARGEN)/radio; CX=CY=0; return; }
      CX=(c.x0+c.x1)/2; CY=(c.y0+c.y1)/2;
    }
    function camara(){ cam=ejesDe(E.az,E.el); if(porEncuadrar){ encuadrar(); porEncuadrar=false; } k=k0*E.zoom; ox=(W-LEYENDA)/2+E.dx-k*CX; oy=H/2+E.dy-k*CY; }
    function s(){ return E.quieta?1:(1-Math.cos(E.fase))/2; }
    function dibujar(){
      if(!ctx) return;
      camara();
      var a=E.f/1000*s(), j, v;
      for(var n=0;n<nN;n++){
        var x=X[3*n]-c0[0], y=X[3*n+1]-c0[1], z=X[3*n+2]-c0[2];
        sx0[n]=ox+k*(x*cam.rx+y*cam.ry); sy0[n]=oy-k*(x*cam.ux+y*cam.uy+z*cam.uz);
        x+=a*U[3*n]; y+=a*U[3*n+1]; z+=a*U[3*n+2];
        sx[n]=ox+k*(x*cam.rx+y*cam.ry); sy[n]=oy-k*(x*cam.ux+y*cam.uy+z*cam.uz); pz[n]=-(x*cam.ex+y*cam.ey+z*cam.ez);
      }
      ctx.setTransform(dpr,0,0,dpr,0,0); ctx.clearRect(0,0,W,H); ctx.fillStyle=P.fondo; ctx.fillRect(0,0,W,H);
      ctx.lineJoin='round'; ctx.lineCap='round';
      // La estructura sin deformar, en gris tenue: un solo trazo.
      ctx.beginPath();
      for(var b=0;b<nB;b++){ ctx.moveTo(sx0[B[2*b]],sy0[B[2*b]]); ctx.lineTo(sx0[B[2*b+1]],sy0[B[2*b+1]]); }
      for(var r=0;r<nA;r++){ v=A[r].v; ctx.moveTo(sx0[v[0]],sy0[v[0]]); for(j=1;j<v.length;j++) ctx.lineTo(sx0[v[j]],sy0[v[j]]); ctx.lineTo(sx0[v[0]],sy0[v[0]]); }
      ctx.strokeStyle=P.original; ctx.lineWidth=1; ctx.stroke();
      // Con «Extruido», los solidos sombreados del color de su desplazamiento (sin bordes mientras anima un modelo grande).
      if(extruido()){ SOL.vista(cam,k); var grande=E.jugando&&SOL.visibles()>6000; SOL.dibujar(ctx,sx,sy,!grande,grande); leyenda(); ejes(); cuadros++; return; }
      // Las areas de la deformada, de la mas lejana a la mas cercana, del color de su desplazamiento.
      var orden=[]; for(r=0;r<nA;r++){ v=A[r].v; var p=0, t=0; for(j=0;j<v.length;j++){ p+=pz[v[j]]; t+=mag[v[j]]; } orden.push([p/v.length,r,t/v.length]); }
      orden.sort(function(p1,p2){ return p2[0]-p1[0]||p1[1]-p2[1]; });
      for(var o=0;o<orden.length;o++){ var ar=A[orden[o][1]]; v=ar.v; ctx.beginPath(); ctx.moveTo(sx[v[0]],sy[v[0]]); for(j=1;j<v.length;j++) ctx.lineTo(sx[v[j]],sy[v[j]]); ctx.closePath();
        ctx.fillStyle=rgba(orden[o][2],ar.m?0.55:0.35); ctx.fill(); ctx.strokeStyle=rgba(orden[o][2],0.8); ctx.lineWidth=0.7; ctx.stroke(); }
      // Las barras de la deformada, encima, un trazo por tono.
      var porTono=[]; for(j=0;j<TONOS;j++) porTono.push([]);
      for(b=0;b<nB;b++){ porTono[tono((mag[B[2*b]]+mag[B[2*b+1]])/2)].push(b); }
      ctx.lineWidth=1.8;
      for(j=0;j<TONOS;j++){ var l=porTono[j]; if(!l.length) continue; ctx.beginPath(); for(var m=0;m<l.length;m++){ var bb=l[m]; ctx.moveTo(sx[B[2*bb]],sy[B[2*bb]]); ctx.lineTo(sx[B[2*bb+1]],sy[B[2*bb+1]]); } ctx.strokeStyle=tonos[j]; ctx.stroke(); }
      leyenda(); ejes(); cuadros++;
    }
    // La escala de colores, a la derecha, en mm (de 0 al maximo del estado).
    function leyenda(){
      var x=W-LEYENDA+12, y0=MARGEN+26, alto=Math.max(60,Math.min(150,H-2*MARGEN-60)), an=11;
      ctx.font='bold 11px Segoe UI, Arial, sans-serif'; ctx.textAlign='left'; ctx.textBaseline='alphabetic'; ctx.fillStyle=P.texto;
      ctx.fillText(C.col?'mm ×Q':'mm',x-2,y0-12);
      for(var t=0;t<30;t++){ ctx.fillStyle=rgba(1-(t+0.5)/30,1); ctx.fillRect(x,y0+alto*t/30,an,alto/30+0.6); }
      ctx.strokeStyle=P.tenue; ctx.lineWidth=0.75; ctx.strokeRect(x,y0,an,alto);
      ctx.font='10px Segoe UI, Arial, sans-serif'; ctx.textBaseline='middle'; ctx.fillStyle=P.texto;
      [1,0.5,0].forEach(function(f){ var y=y0+alto*(1-f), val=C.max*f; ctx.fillText(val>=100?val.toFixed(0):val.toFixed(val>=10?1:2),x+an+4,y); });
      ctx.fillStyle=P.tenue; ctx.textBaseline='alphabetic'; ctx.fillText('× '+(E.f>=10?Math.round(E.f):E.f.toFixed(1)),x-2,y0+alto+18);
    }
    function ejes(){
      var x0=28, y0=H-24, L=20, ej=[[1,0,0,P.x,'X'],[0,1,0,P.y,'Y'],[0,0,1,P.z,'Z']];
      ctx.font='bold 10px Segoe UI, Arial, sans-serif'; ctx.textAlign='center'; ctx.textBaseline='middle';
      for(var t=0;t<3;t++){ var u=ej[t], dx=u[0]*cam.rx+u[1]*cam.ry, dy=-(u[0]*cam.ux+u[1]*cam.uy+u[2]*cam.uz), l=Math.sqrt(dx*dx+dy*dy);
        ctx.strokeStyle=u[3]; ctx.fillStyle=u[3]; ctx.lineWidth=1.5;
        if(l<0.12){ ctx.beginPath(); ctx.arc(x0,y0,3,0,2*Math.PI); ctx.stroke(); ctx.fillText(u[4],x0+8,y0-8); continue; }
        ctx.beginPath(); ctx.moveTo(x0,y0); ctx.lineTo(x0+dx*L,y0+dy*L); ctx.stroke(); ctx.fillText(u[4],x0+dx*(L+9),y0+dy*(L+9)); }
    }
    function cuadro(t){
      pedido=0;
      if(E.jugando&&visible){ if(ultimo!==null) E.fase=(E.fase+PASO*VEL*limita((t-ultimo)/1000,0,0.25))%(2*Math.PI); ultimo=t; }
      dibujar();
      if(E.jugando&&visible) pedido=pedirCuadro(cuadro); else ultimo=null;
    }
    function pedir(){ if(!pedido) pedido=pedirCuadro(cuadro); }
    function jugar(si){ E.jugando=!!si; if(si) E.quieta=false; ultimo=null;
      if(btAnimar){ btAnimar.textContent=E.jugando?'Pausar':'Animar'; if(E.jugando) btAnimar.classList.add('dz-jugando'); else btAnimar.classList.remove('dz-jugando'); if(btAnimar.setAttribute) btAnimar.setAttribute('aria-pressed',E.jugando?'true':'false'); }
      pedir(); }
    function fija(az,el){ E.az=az; E.el=el; E.zoom=1; E.dx=0; E.dy=0; porEncuadrar=true; pedir(); }
    function factor(f){ if(f>0&&isFinite(f)&&f!==E.f){ E.f=f; porEncuadrar=true; } if(cajaF&&document.activeElement!==cajaF) cajaF.value=String(E.f>=10?Math.round(E.f):Math.round(E.f*10)/10); pedir(); }
    var acc={ animar:function(){ jugar(!E.jugando); }, quieta:function(){ E.quieta=true; jugar(false); E.quieta=true; pedir(); },
      '3d':function(){ fija(Z.v.az,Z.v.el); }, planta:function(){ fija(270,90); }, elevx:function(){ fija(270,0); }, elevy:function(){ fija(0,0); } };
    for(var b1=0;b1<botones.length;b1++) (function(bt){ if(bt.dataset.dz==='factor') return; bt.onclick=function(){ var f=acc[bt.dataset.dz]; if(f) f(); }; })(botones[b1]);
    if(cajaF){ cajaF.value=String(E.f>=10?Math.round(E.f):Math.round(E.f*10)/10); cajaF.onchange=function(){ factor(parseFloat(String(cajaF.value).replace(',','.'))); }; }
    var arr=null;
    if(lienzo&&lienzo.addEventListener){
      lienzo.addEventListener('pointerdown',function(ev){ arr={x:ev.clientX,y:ev.clientY,mover:ev.button!==0||ev.shiftKey}; if(lienzo.setPointerCapture) try{ lienzo.setPointerCapture(ev.pointerId); }catch(e){} lienzo.classList.add('dz-arrastre'); if(ev.preventDefault) ev.preventDefault(); });
      lienzo.addEventListener('pointermove',function(ev){ if(!arr) return; var dx=ev.clientX-arr.x, dy=ev.clientY-arr.y; arr.x=ev.clientX; arr.y=ev.clientY;
        if(arr.mover){ E.dx+=dx; E.dy+=dy; } else { E.az=((E.az-GPX*dx)%360+360)%360; E.el=limita(E.el+GPX*dy,-90,90); } pedir(); });
      var fin=function(){ arr=null; lienzo.classList.remove('dz-arrastre'); };
      lienzo.addEventListener('pointerup',fin); lienzo.addEventListener('pointercancel',fin);
      lienzo.addEventListener('contextmenu',function(ev){ if(ev.preventDefault) ev.preventDefault(); });
      lienzo.addEventListener('dblclick',function(){ E.zoom=1; E.dx=0; E.dy=0; porEncuadrar=true; pedir(); });
      lienzo.addEventListener('wheel',function(ev){ if(ev.preventDefault) ev.preventDefault();
        var rc=lienzo.getBoundingClientRect?lienzo.getBoundingClientRect():{left:0,top:0}, cx=ev.clientX-rc.left, cy=ev.clientY-rc.top, o0=(W-LEYENDA)/2;
        var z=limita(E.zoom*Math.exp(-(ev.deltaY||0)*0.0015),0.3,12), f=z/E.zoom; E.dx=(cx-o0)-f*(cx-o0-E.dx); E.dy=(cy-H/2)-f*(cy-H/2-E.dy); E.zoom=z; pedir(); },{passive:false});
    }
    // Solo se anima el que esta a la vista (con cuatro lienzos de un modelo grande, los de fuera no gastan).
    if(window.IntersectionObserver&&lienzo){ try{ new IntersectionObserver(function(es){ var antes=visible; visible=es[es.length-1].isIntersecting; if(visible&&!antes) pedir(); }).observe(lienzo); }catch(e){} }
    var anchoVisto=0, tm=null;
    function otroTam(){ clearTimeout(tm); tm=setTimeout(function(){ var w=lienzo&&lienzo.parentNode?lienzo.parentNode.clientWidth:0; if(w&&w===anchoVisto) return; anchoVisto=w; medir(); pedir(); },120); }
    window.addEventListener('resize',otroTam);
    if(window.ResizeObserver&&lienzo&&lienzo.parentNode){ try{ new ResizeObserver(otroTam).observe(lienzo.parentNode); }catch(e){} }
    medir(); anchoVisto=lienzo&&lienzo.parentNode?lienzo.parentNode.clientWidth:0; jugar(true);
    return {
      rol:rol,
      estado:function(){ return {az:E.az,el:E.el,f:E.f,fase:E.fase,jugando:E.jugando,quieta:E.quieta,zoom:E.zoom,cuadros:cuadros,ancho:W,alto:H,max:C.max,
        estilo:estilo,caras:SOL?SOL.caras:0,visibles:SOL&&estilo==='extruido'?SOL.visibles():0}; },
      pedir:function(){ pedir(); },
      fase:function(f){ E.fase=f; jugar(false); dibujar(); },
      ocupa:function(){ dibujar(); var x0=Infinity,x1=-Infinity,y0=Infinity,y1=-Infinity; for(var t=0;t<usados.length;t++){ var n=usados[t]; x0=Math.min(x0,sx0[n],sx[n]); x1=Math.max(x1,sx0[n],sx[n]); y0=Math.min(y0,sy0[n],sy[n]); y1=Math.max(y1,sy0[n],sy[n]); } return {x0:x0,x1:x1,y0:y0,y1:y1,ancho:W,alto:H,leyenda:LEYENDA}; },
      puntos:function(){ return {sx0:Array.prototype.slice.call(sx0),sx:Array.prototype.slice.call(sx),sy0:Array.prototype.slice.call(sy0),sy:Array.prototype.slice.call(sy)}; },
      redimensionar:function(){ medir(); dibujar(); }
    };
  }
  var cajas=document.querySelectorAll('.dz-3d[data-rol]');
  for(var v0=0;v0<cajas.length;v0++){ var rol=cajas[v0].dataset.rol; if(Z.c[rol]) vistas[rol]=Vista(cajas[v0],rol,Z.c[rol]); }
  // «Líneas» o «Extruido», el mismo en los cuatro: se recuerda en esta computadora y en la copia del libro (la memoria lo sigue).
  var btEstilo=document.querySelectorAll('.dz-3d [data-estilo]'), notaSec=document.getElementById('dz-secciones');
  function ponerEstilo(v,guardar){
    estilo=v==='extruido'?'extruido':'lineas';
    if(CS) CS.marcar(btEstilo,estilo);
    if(notaSec) notaSec.hidden=estilo!=='extruido';
    if(guardar&&CS) CS.recordar(estilo);
    Object.keys(vistas).forEach(function(r){ vistas[r].pedir(); });
  }
  for(var e0=0;e0<btEstilo.length;e0++) (function(bt){ bt.onclick=function(){ ponerEstilo(bt.dataset.estilo,true); }; })(btEstilo[e0]);
  ponerEstilo(estilo,false);
  window.__dzEstilo=function(v){ ponerEstilo(v,true); };
  // Para las pruebas (tools/prueba-memorias/js/despl22.js).
  window.__dz=vistas;
})();
</script>";
}
