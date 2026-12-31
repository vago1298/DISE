// ============================================================================
//  EL SCRIPT DEL RECUADRO DEL ANALISIS SISMICO, PROBADO CON NODE (SECCION [24] DE tools/prueba-memorias)
//
//  La pagina la pinta el WebView2 de CadLink, que aqui no hay. Este arnes lee las paginas que escribe
//  GeneradorApp.Html para ESPECTRO (ER) y (EPR) y corre todos sus scripts (el de la pagina, el de lo
//  interactivo y el del recuadro, SismoHtml) en el DOM con arbol de dom.js, con relojes de mentira, y hace
//  lo que haria el usuario y CadLink:
//
//    - el mapa: sus estados, sus zonas y el contorno de la de la hoja; la zona y el estado de un punto; el
//      globo con el raton encima; pulsar un punto (en ER toma su longitud y su latitud para «Calcular con PRODISIS»);
//    - CadLink manda el estado nuevo (zona D) con cadlink({sismo, ...}): la leyenda, los colores y la curva
//      cambian, y lo demas sigue a la funcion de la pagina (la celda C5 tambien cambia);
//    - la leyenda, la a0r y el terreno escriben su celda; el cursor de la grafica lee la tabla; el rango;
//      el «¿de donde sale?»; sin los pasos (ronda 18) y con la grafica abajo de los coeficientes; acercar y regresar;
//    - en EPR la zona no se escribe (se escoge en ER).
//
//      node sismo.js ER.html VALORES_CON_D.json EPR.html
//
//  Escribe en la salida un JSON con lo que paso; la prueba de C# lo revisa.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');
const { crear, despachar } = require('./dom.js');

function cargar(ruta) {
  const html = fs.readFileSync(ruta, 'utf8');
  let reloj0 = 0;
  let sig = 1;
  const pendientes = new Map();
  const reloj = {
    setTimeout: (fn, ms) => { const id = sig++; pendientes.set(id, { t: reloj0 + (ms || 0), fn }); return id; },
    clearTimeout: (id) => pendientes.delete(id),
  };
  const correrHasta = (ms) => {
    const fin = reloj0 + ms;
    for (;;) {
      let p = null;
      for (const [id, x] of pendientes) if (x.t <= fin && (!p || x.t < p[1].t)) p = [id, x];
      if (!p) break;
      pendientes.delete(p[0]);
      reloj0 = p[1].t;
      p[1].fn();
    }
    reloj0 = fin;
  };
  const { ventana, documento } = crear(html, reloj);
  const enviados = [];
  const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
  ventana.chrome = chrome;
  const ctx = vm.createContext({
    window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
    sessionStorage: ventana.sessionStorage,
  });
  const errores = [];
  for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
    try { vm.runInContext(s, ctx); } catch (e) { errores.push('al cargar: ' + e.message); }
  }
  (ventana.escuchas.load || []).forEach((fn) => { try { fn({ type: 'load' }); } catch (e) { errores.push('load: ' + e.message); } });
  return { ventana, documento, enviados, errores, correrHasta };
}

const clic = (el) => { if (el) despachar(el, { type: 'click', bubbles: true }); return !!el; };
const r = {};
const P = cargar(process.argv[2]);
const { ventana: w, documento: d, enviados } = P;
const $ = (id) => d.getElementById(id);
const S = w.__sismo;
r.errores = P.errores.slice();
r.api = !!(S && S.api);
r.envuelta = !!(w.cadlink && w.cadlink.__sismo);

if (r.api) {
  const api = S.api;
  const svg = $('sz-svg');
  r.estados = svg ? svg.querySelectorAll('.sz-edo').length : 0;
  r.zonas = svg ? svg.querySelectorAll('.sz-z').length : 0;
  r.lineas = $('sz-lineas') ? $('sz-lineas').querySelectorAll('path').length : 0;
  const oprimida = () => { const b = d.querySelectorAll('button.sz-zona').find((x) => x.getAttribute('aria-pressed') === 'true'); return b ? b.getAttribute('data-z') : null; };
  const color = (z) => { const p = svg.querySelectorAll('.sz-z').find((x) => x.getAttribute('data-z') === z); return p ? p.getAttribute('fill') : null; };
  const curva = () => { const p = $('sz-grafica').querySelectorAll('path').find((x) => x.getAttribute('data-s') === 'sa'); return p ? p.getAttribute('d') : ''; };
  r.leyenda = oprimida();
  r.colorC = color('C');
  r.colorD = color('D');
  r.acapulco = api.zonaEn(-99.88, 16.85);
  r.edoAcapulco = api.estadoEn(-99.88, 16.85);
  r.monterrey = api.zonaEn(-100.31, 25.67);
  r.mar = api.zonaEn(-105.0, 15.0);
  const desc = api.describir(-99.88, 16.85);
  r.globo = desc ? desc.texto : null;

  // Pulsar Acapulco: con PRODISIS incluido (ronda 15) toma su longitud y su latitud para «Calcular con PRODISIS» y no escribe la
  // zona (sale de la a0r); pulsar otro punto lo cambia. El punto queda marcado.
  enviados.length = 0;
  api.pulsar(-99.88, 16.85);
  r.alPulsarSitio = [$('sz-si-lon') ? $('sz-si-lon').value : null, $('sz-si-lat') ? $('sz-si-lat').value : null];
  api.pulsar(-100.31, 25.67);
  r.alPulsar = enviados.slice();
  r.alPulsarOtro = [$('sz-si-lon') ? $('sz-si-lon').value : null, $('sz-si-lat') ? $('sz-si-lat').value : null];
  r.calculando = $('sismo').classList.contains('calculando');
  r.marca = $('sz-marca').querySelectorAll('circle').length === 1;

  // CadLink contesta con los valores de la hoja con D.
  const antes = curva();
  const valores = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'));
  try { w.cadlink(valores); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  const celda = $('v5_3');
  r.trasD = {
    leyenda: oprimida(), colorD: color('D'), curvaCambio: curva() !== antes && curva().length > 100,
    calculando: $('sismo').classList.contains('calculando'), celda: celda ? celda.value : null,
  };

  // La leyenda, la a0r y el terreno.
  enviados.length = 0;
  clic(d.querySelectorAll('button.sz-zona').find((x) => x.getAttribute('data-z') === 'B'));
  r.leyendaB = enviados.slice();
  P.correrHasta(5000);
  enviados.length = 0;
  const a = $('sz-a0r');
  if (a) { a.value = '150'; despachar(a, { type: 'keydown', key: 'Enter', bubbles: true }); }
  r.a0r = enviados.slice();
  P.correrHasta(5000);
  enviados.length = 0;
  clic(d.querySelectorAll('button.sz-terreno').find((x) => x.getAttribute('data-v') === 'II'));
  r.terreno = enviados.slice();
  P.correrHasta(5000);

  // La grafica: el cursor, las marcas y el rango.
  r.cursor = api.cursor(0.85);
  const g = $('sz-grafica');
  r.tt = g.querySelectorAll('line.tt').length;
  r.periodos = g.querySelectorAll('g.sz-per').length;
  clic(g.querySelectorAll('button.sz-rango').find((x) => +x.getAttribute('data-r') === 10));
  r.rango10 = g.querySelectorAll('button.sz-rango').some((x) => +x.getAttribute('data-r') === 10 && x.getAttribute('aria-pressed') === 'true')
    && (g.querySelectorAll('text.num').some((t) => t.textContent === '10'));

  // Desde la ronda 10 la ficha solo trae el sitio (zona, a0r, tabla 1.3, terreno): los demas parametros salen en la hoja,
  // cada uno en su renglon (FormularioDeEspectro), y la ficha lo dice; sin los «?» de antes.
  r.dd = $('sz-ficha').querySelectorAll('button.sz-q').length === 0 && /van abajo, cada uno en su apartado/.test($('sz-ficha').textContent) ? 'sin-grupos' : 'no';
  r.formula = true;

  // Los pasos ya no van (ronda 18: el menu de la izquierda ya lleva las hojas); la grafica va fuera del recuadro, abajo de los
  // coeficientes para el analisis estatico, y la pinta el mismo script.
  r.sinPasos = !$('sz-pasos') && !d.querySelectorAll('.sz-paso').length;
  const gr = $('sz-grafica');
  r.graficaAparte = !!gr && !!gr.closest('.sz-aparte') && !gr.closest('#sismo') && !!gr.closest('section')
    && gr.closest('section').querySelectorAll('.renglon').length >= 2 && gr.querySelectorAll('svg').length === 1;

  // Acercar, alejar y regresar.
  const v0 = api.vista().w;
  clic(d.querySelectorAll('.sz-zoom button').find((x) => x.getAttribute('data-zoom') === 'mas'));
  const v1 = api.vista().w;
  clic(d.querySelectorAll('.sz-zoom button').find((x) => x.getAttribute('data-zoom') === 'todo'));
  const v2 = api.vista().w;
  r.zoom = v1 < v0 && Math.abs(v2 - v0) < 1e-6 ? 'acerca-regresa' : `${v0} ${v1} ${v2}`;
}

// EPR: la zona se escoge en ER.
const E = cargar(process.argv[4]);
r.epr = { errores: E.errores.slice() };
if (E.ventana.__sismo && E.ventana.__sismo.api) {
  E.ventana.__sismo.api.pulsar(-99.88, 16.85);
  r.epr.alPulsar = E.enviados.slice();
  const av = E.documento.getElementById('sz-ficha').querySelectorAll('.sz-aviso');
  r.epr.aviso = av.map((x) => x.textContent).join(' ');
  // Con PRODISIS el punto pulsado da la longitud y la latitud de EPR (la zona sigue saliendo de ER).
  const lo = E.documento.getElementById('sz-si-lon'), la = E.documento.getElementById('sz-si-lat');
  r.epr.sitio = lo && la ? lo.value + ';' + la.value : '';
  E.enviados.length = 0;
  clic(E.documento.getElementById('sz-ficha').querySelector('button.sz-ir'));
  r.epr.ir = E.enviados.slice();
} else {
  r.epr.errores.push('sin el recuadro');
}

process.stdout.write(JSON.stringify(r));
