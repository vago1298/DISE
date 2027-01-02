using System.Globalization;
using System.Text;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  «LÍNEAS / EXTRUIDO» EN LAS VISTAS 3D DE LOS MODOS Y DE LOS DESPLAZAMIENTOS (RONDA 23): EL SCRIPT DE LOS SOLIDOS
//
//  «me gustaria que pusieras una opcion para que tanto los modos de vibrar como los desplazamientos por sismo se vean extruidos o asi
//  como lo tienes». Las dos vistas (ModosHtml y DesplazamientosHtml) llevan el par de botones «Líneas» y «Extruido». Con «Extruido»
//  cada barra es un prisma con su seccion y cada muro y losa una placa con su espesor: la misma regla de Salida/SolidosDelModelo.cs
//  (la de la memoria), aqui en el script de la pagina (window.CadLinkSolidos), en el mismo lienzo 2D.
//
//  PARA QUE NO SE TRABE AL ANIMAR:
//    - la geometria se arma una vez: cada vertice es un nudo mas un desplazamiento fijo (el de su seccion), asi que la deformada
//      solo mueve los nudos, que la pagina ya proyecta en cada cuadro; el vertice en pantalla es el de su nudo mas el de su
//      desplazamiento, que se proyecta solo cuando cambia la vista (girar, acercar, otro tamaño);
//    - con la vista tambien se deciden, una vez, que caras se ven (las que dan la espalda al ojo no se pintan: la mitad), la luz
//      de cada una y el orden del pintor (el de la estructura sin deformar: la deformada es chica junto al modelo y el orden no
//      cambia mientras se mueve, no parpadea), y los colores van en una tabla de textos ya hechos (24 tonos por 12 luces);
//    - en un modelo grande (mas de 6 000 caras a la vista) mientras anima no se pintan los bordes y las caras seguidas (en el orden del
//      pintor) del mismo color van en un solo relleno; con mas de 20 000, tampoco las caras chicas (las puntas de las barras y las
//      orillas de las placas); en pausa, todo, cara por cara con su borde.
//
//  LO ESCOGIDO se recuerda dos veces: en esta computadora (localStorage, para las dos vistas y los libros que no lo dicen) y en la
//  copia del libro, como dato de CadLink de la hoja (renglon 0, columna 15: EstiloDeVista3D), que es lo que sigue la memoria. Por
//  omision, «Líneas», como antes.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class SolidosHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>La llave de localStorage con lo ultimo escogido en esta computadora.</summary>
    public const string Llave = "cadlink.vista3d.estilo";

    private static string N(float v) => (Math.Abs(v) < 1e-9 ? 0 : Math.Round(v, 4)).ToString("0.####", Inv);

    /// <summary>
    /// Las medidas de las barras y de las areas para el script: «b» cuatro por barra (peralte y ancho en las unidades del modelo, angulo y
    /// forma), «a» el espesor de cada area, «t» de donde salen (para la vista) y «l» si hay algo leido.
    /// </summary>
    public static string Datos(SeccionesAlineadas s, SeccionesDelModelo? leidas)
    {
        var sb = new StringBuilder(32 + (s.Barras.Length * 6) + (s.Areas.Length * 6));
        sb.Append("{\"b\":[");

        for (var i = 0; i < s.Barras.Length; i++)
        {
            sb.Append(i > 0 ? "," : string.Empty).Append(N(s.Barras[i]));
        }

        sb.Append("],\"a\":[");

        for (var i = 0; i < s.Areas.Length; i++)
        {
            sb.Append(i > 0 ? "," : string.Empty).Append(N(s.Areas[i]));
        }

        sb.Append("],\"t\":").Append(System.Text.Json.JsonSerializer.Serialize(s.Texto(leidas))).Append(",\"l\":")
          .Append(s.BarrasLeidas + s.AreasLeidas > 0 ? "true" : "false").Append('}');
        return sb.ToString();
    }

    /// <summary>Lo escogido para la pagina: «"extruido"», «"lineas"» o null (entonces, lo de esta computadora).</summary>
    public static string Escogido(string? estilo) => estilo is null ? "null" : "\"" + (estilo == EstiloDeVista3D.Extruido ? EstiloDeVista3D.Extruido : EstiloDeVista3D.Lineas) + "\"";

    /// <summary>El par de botones «Líneas» y «Extruido» (el script los prende y apaga), con la clase de la vista («mv» o «dz»).</summary>
    public static string Botones(string clase, string? id = null) =>
        "<span class=\"" + clase + "-estilo\" role=\"group\" aria-label=\"Cómo se dibuja el modelo\"" + (id is null ? string.Empty : " id=\"" + id + "\"") + ">"
        + "<button type=\"button\" class=\"" + clase + "-b " + clase + "-est\" data-estilo=\"lineas\" aria-pressed=\"true\" title=\"Barras como líneas y muros y losas translúcidos (como siempre)\">Líneas</button>"
        + "<button type=\"button\" class=\"" + clase + "-b " + clase + "-est\" data-estilo=\"extruido\" aria-pressed=\"false\" title=\"Cada barra con su sección y cada muro y losa con su espesor, sombreados\">Extruido</button></span>";

    /// <summary>Lo de los botones en los dos temas (la vista los pinta con sus propias clases .mv-b / .dz-b).</summary>
    public static string Css(string clase, bool oscuro)
    {
        var marca = oscuro ? "#5b86c4" : "#1c3557";
        return $".{clase}-estilo{{display:inline-flex;gap:0;}}.{clase}-estilo .{clase}-est{{border-radius:0;margin:0;}}"
               + $".{clase}-estilo .{clase}-est:first-child{{border-radius:5px 0 0 5px;}}.{clase}-estilo .{clase}-est:last-child{{border-radius:0 5px 5px 0;border-left:0;}}"
               + $".{clase}-estilo .{clase}-est[aria-pressed=true]{{background:{marca};border-color:{marca};color:#fff;}}";
    }

    /// <summary>El script de los solidos: va antes del de la vista que lo usa (window.CadLinkSolidos).</summary>
    public const string Script = @"<script>
(function(){
  if(window.CadLinkSolidos) return;
  // ---- Los solidos de «Extruido» (SolidosHtml), con la regla de Salida/SolidosDelModelo.cs.
  function cruz(a,b){ return [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; }
  // Los ejes locales 2 y 3 de una barra (de ETABS y SAP2000), girados su angulo.
  function ejes(dx,dy,dz,ang){
    var l=Math.sqrt(dx*dx+dy*dy+dz*dz), a=[dx/l,dy/l,dz/l], l2;
    if(Math.abs(a[2])>=0.999) l2=[1,0,0]; else { var p=[-a[2]*a[0],-a[2]*a[1],1-a[2]*a[2]], n=Math.sqrt(p[0]*p[0]+p[1]*p[1]+p[2]*p[2]); l2=[p[0]/n,p[1]/n,p[2]/n]; }
    var l3=cruz(a,l2), r=ang*Math.PI/180, c=Math.cos(r), s=Math.sin(r);
    return [[c*l2[0]+s*l3[0],c*l2[1]+s*l3[1],c*l2[2]+s*l3[2]],[-s*l2[0]+c*l3[0],-s*l2[1]+c*l3[1],-s*l2[2]+c*l3[2]]];
  }
  // La seccion en el plano 2-3, antihoraria: rectangular, circular (octagono) o I.
  function perfil(f,pe,an){
    var d=pe/2, b=an/2, p, k;
    if(f===2){ p=[]; for(k=0;k<8;k++) p.push([d*Math.cos((k+0.5)*Math.PI/4),d*Math.sin((k+0.5)*Math.PI/4)]); }
    else if(f===3){ var tf=Math.max(0.07*pe,0.004), tw=Math.min(Math.max(0.6*tf,0.05*an),an/3)/2;
      p=[[-d,-b],[-d+tf,-b],[-d+tf,-tw],[d-tf,-tw],[d-tf,-b],[d,-b],[d,b],[d-tf,b],[d-tf,tw],[-d+tf,tw],[-d+tf,b],[-d,b]]; }
    else p=[[-d,-b],[d,-b],[d,b],[-d,b]];
    var ar=0; for(k=0;k<p.length;k++){ var q=p[(k+1)%p.length]; ar+=p[k][0]*q[1]-q[0]*p[k][1]; }
    if(ar<0) p.reverse();
    return p;
  }
  // La geometria, una vez: cada vertice es un nudo (vn) mas un desplazamiento fijo (vo); cada cara sus vertices, su normal hacia afuera y si es de un area.
  function armar(X,B,A,S,T){
    var vn=[], vo=[], caras=[], nB=B.length/2, b, p, q;
    function vert(n,x,y,z){ vn.push(n); vo.push(x,y,z); return vn.length-1; }
    for(b=0;b<nB;b++){
      var i=B[2*b], j=B[2*b+1], dx=X[3*j]-X[3*i], dy=X[3*j+1]-X[3*i+1], dz=X[3*j+2]-X[3*i+2], L=Math.sqrt(dx*dx+dy*dy+dz*dz);
      if(L<1e-6||4*b+3>=S.length) continue;
      var pe=S[4*b], an=S[4*b+1], e=ejes(dx,dy,dz,S[4*b+2]), l2=e[0], l3=e[1], pf=perfil(S[4*b+3]|0,pe,an), baja=Math.abs(dz)/L<=0.05?-pe/2:0, vi=[], vj=[];
      for(p=0;p<pf.length;p++){ var u=pf[p][0]+baja, v=pf[p][1], ox=u*l2[0]+v*l3[0], oy=u*l2[1]+v*l3[1], oz=u*l2[2]+v*l3[2]; vi.push(vert(i,ox,oy,oz)); vj.push(vert(j,ox,oy,oz)); }
      for(p=0;p<pf.length;p++){ q=(p+1)%pf.length; var du=pf[q][0]-pf[p][0], dv=pf[q][1]-pf[p][1], ln=Math.sqrt(du*du+dv*dv); if(ln<1e-12) continue;
        var nu=dv/ln, nv=-du/ln; caras.push({v:[vi[p],vi[q],vj[q],vj[p]],n:[nu*l2[0]+nv*l3[0],nu*l2[1]+nv*l3[1],nu*l2[2]+nv*l3[2]],a:false}); }
      caras.push({v:vi.slice().reverse(),n:[-dx/L,-dy/L,-dz/L],a:false,ch:true}); caras.push({v:vj.slice(),n:[dx/L,dy/L,dz/L],a:false,ch:true});
    }
    for(var k=0;k<A.length;k++){
      var vs=A[k].v; if(vs.length<3) continue;
      var nx=0, ny=0, nz=0;
      for(p=0;p<vs.length;p++){ var c=vs[p], d=vs[(p+1)%vs.length]; nx+=(X[3*c+1]-X[3*d+1])*(X[3*c+2]+X[3*d+2]); ny+=(X[3*c+2]-X[3*d+2])*(X[3*c]+X[3*d]); nz+=(X[3*c]-X[3*d])*(X[3*c+1]+X[3*d+1]); }
      var ln2=Math.sqrt(nx*nx+ny*ny+nz*nz); if(ln2<1e-12) continue;
      nx/=ln2; ny/=ln2; nz/=ln2;
      var orden=vs;
      if(!A[k].m&&nz<0){ orden=vs.slice().reverse(); nx=-nx; ny=-ny; nz=-nz; }
      var t=k<T.length&&T[k]>0?T[k]:(A[k].m?0.2:0.12), arr=A[k].m?t/2:0, aba=A[k].m?-t/2:-t, sup=[], inf=[];
      for(p=0;p<orden.length;p++){ sup.push(vert(orden[p],arr*nx,arr*ny,arr*nz)); inf.push(vert(orden[p],aba*nx,aba*ny,aba*nz)); }
      caras.push({v:sup,n:[nx,ny,nz],a:true}); caras.push({v:inf.slice().reverse(),n:[-nx,-ny,-nz],a:true});
      for(p=0;p<orden.length;p++){ q=(p+1)%orden.length;
        var cr=cruz([X[3*orden[q]]-X[3*orden[p]],X[3*orden[q]+1]-X[3*orden[p]+1],X[3*orden[q]+2]-X[3*orden[p]+2]],[nx,ny,nz]), lc=Math.sqrt(cr[0]*cr[0]+cr[1]*cr[1]+cr[2]*cr[2]);
        if(lc<1e-12) continue; caras.push({v:[sup[p],inf[p],inf[q],sup[q]],n:[cr[0]/lc,cr[1]/lc,cr[2]/lc],a:true,ch:true}); }
    }
    return {vn:vn,vo:vo,caras:caras,X:X};
  }
  var SOMBRAS=12;
  // Lo de una vista (un lienzo): sus vertices en pantalla, las caras que se ven, su luz, su orden y sus colores.
  function Solidos(g,colorDe,tonos){
    var nV=g.vn.length, C=g.caras, nC=C.length, X=g.X, vn=g.vn, vo=g.vo;
    var px=new Float64Array(nV), py=new Float64Array(nV), luzDe=new Int8Array(nC), tono=new Int16Array(nC), prof=new Float64Array(nC), vis=[], cache={}, llave=null, T=tonos||24;
    function color(t,s,borde){ var k=(t*SOMBRAS+s)*2+(borde?1:0), c=cache[k]; if(c) return c;
      var rgb=colorDe(t/(T-1)), f=(0.4+0.6*s/(SOMBRAS-1))*(borde?0.72:1);
      c='rgb('+Math.round(rgb[0]*f)+','+Math.round(rgb[1]*f)+','+Math.round(rgb[2]*f)+')'; cache[k]=c; return c; }
    return {
      caras:nC,
      visibles:function(){ return vis.length; },
      // Con otra vista (cam: los ejes de la camara; k: px por unidad): los vertices en pantalla, que caras se ven, su luz y el pintor.
      vista:function(cam,k){
        var ll=[cam.rx,cam.ry,cam.ux,cam.uy,cam.uz,k].join(','); if(ll===llave) return; llave=ll;
        for(var v=0;v<nV;v++){ var ox=vo[3*v], oy=vo[3*v+1], oz=vo[3*v+2]; px[v]=k*(ox*cam.rx+oy*cam.ry); py[v]=-k*(ox*cam.ux+oy*cam.uy+oz*cam.uz); }
        var lx=-0.35*cam.rx+0.55*cam.ux+0.76*cam.ex, ly=-0.35*cam.ry+0.55*cam.uy+0.76*cam.ey, lz=0.55*cam.uz+0.76*cam.ez, l=Math.sqrt(lx*lx+ly*ly+lz*lz);
        lx/=l; ly/=l; lz/=l; vis=[];
        for(var c=0;c<nC;c++){ var n=C[c].n; if(n[0]*cam.ex+n[1]*cam.ey+n[2]*cam.ez<=1e-9) continue;
          var d=Math.max(0,n[0]*lx+n[1]*ly+n[2]*lz); luzDe[c]=Math.round(d*(SOMBRAS-1));
          var vs=C[c].v, p=0; for(var j=0;j<vs.length;j++){ var w=vs[j], nn=vn[w]; p-=(X[3*nn]+vo[3*w])*cam.ex+(X[3*nn+1]+vo[3*w+1])*cam.ey+(X[3*nn+2]+vo[3*w+2])*cam.ez; }
          prof[c]=p/vs.length; vis.push(c); }
        vis.sort(function(a,b){ return prof[b]-prof[a]||a-b; });
      },
      // El color de cada cara: el |u| / |u|max promedio de sus nudos (mag, de 0 a 1), en T tonos.
      colores:function(mag){ for(var c=0;c<nC;c++){ var vs=C[c].v, s=0; for(var j=0;j<vs.length;j++) s+=mag[vn[vs[j]]]; var t=s/vs.length; tono[c]=Math.round((t<0?0:t>1?1:t)*(T-1)); } },
      // Pinta las caras que se ven, de la mas lejana a la mas cercana; sx, sy: los nudos de la deformada en pantalla.
      // «rapido» (un modelo grande mientras anima): sin bordes y, en el orden del pintor, las caras seguidas del mismo color en un solo
      // relleno; en pausa, cara por cara con su borde.
      dibujar:function(ctx,sx,sy,conBorde,rapido){
        ctx.lineJoin='round'; ctx.lineWidth=0.6;
        if(rapido){
          // Con mas de 20 000 caras a la vista tampoco van las chicas: las puntas de las barras y las orillas de las placas.
          var antes=-1, muchas=vis.length>20000;
          for(var o2=0;o2<vis.length;o2++){ var c2=vis[o2]; if(muchas&&C[c2].ch) continue; var key=tono[c2]*SOMBRAS+luzDe[c2], vs2=C[c2].v, w2=vs2[0];
            if(key!==antes){ if(antes>=0) ctx.fill(); ctx.beginPath(); ctx.fillStyle=color(tono[c2],luzDe[c2],false); antes=key; }
            ctx.moveTo(sx[vn[w2]]+px[w2],sy[vn[w2]]+py[w2]);
            for(var j2=1;j2<vs2.length;j2++){ w2=vs2[j2]; ctx.lineTo(sx[vn[w2]]+px[w2],sy[vn[w2]]+py[w2]); }
            ctx.closePath(); }
          if(antes>=0) ctx.fill();
          return;
        }
        for(var o=0;o<vis.length;o++){ var c=vis[o], vs=C[c].v, w=vs[0];
          ctx.beginPath(); ctx.moveTo(sx[vn[w]]+px[w],sy[vn[w]]+py[w]);
          for(var j=1;j<vs.length;j++){ w=vs[j]; ctx.lineTo(sx[vn[w]]+px[w],sy[vn[w]]+py[w]); }
          ctx.closePath(); ctx.fillStyle=color(tono[c],luzDe[c],false); ctx.fill();
          if(conBorde){ ctx.strokeStyle=color(tono[c],luzDe[c],true); ctx.stroke(); } }
      }
    };
  }
  // La escala de colores chica (de 0 a 1), en (x, y), para la vista que no trae la suya.
  function leyenda(ctx,colorDe,x,y,alto,texto,colorTexto){
    for(var t=0;t<24;t++){ var c=colorDe(1-(t+0.5)/24); ctx.fillStyle='rgb('+c[0]+','+c[1]+','+c[2]+')'; ctx.fillRect(x,y+alto*t/24,10,alto/24+0.6); }
    ctx.font='10px Segoe UI, Arial, sans-serif'; ctx.fillStyle=colorTexto; ctx.textAlign='left'; ctx.textBaseline='middle';
    ctx.fillText(texto,x-2,y-10); ctx.fillText('máx.',x+14,y+4); ctx.fillText('0',x+14,y+alto-4);
  }
  // Lo escogido: el del libro si lo dice; si no, el de esta computadora; si no, lineas.
  function escogido(delLibro){ if(delLibro==='extruido'||delLibro==='lineas') return delLibro; try{ var v=window.localStorage&&localStorage.getItem('" + Llave + @"'); if(v==='extruido'||v==='lineas') return v; }catch(e){} return 'lineas'; }
  // Recordarlo aqui y en la copia del libro (dato de CadLink de la hoja: renglon 0, columna 15).
  function recordar(v){ try{ if(window.localStorage) localStorage.setItem('" + Llave + @"',v); }catch(e){} if(window.chrome&&chrome.webview) chrome.webview.postMessage({f:0,c:15,v:v}); }
  // Los botones «Líneas» y «Extruido»: cual esta oprimido.
  function marcar(botones,v){ for(var i=0;i<botones.length;i++){ var b=botones[i]; if(b.setAttribute) b.setAttribute('aria-pressed',b.dataset.estilo===v?'true':'false'); } }
  window.CadLinkSolidos={armar:armar,Solidos:Solidos,perfil:perfil,ejes:ejes,leyenda:leyenda,escogido:escogido,recordar:recordar,marcar:marcar};
})();
</script>";
}
