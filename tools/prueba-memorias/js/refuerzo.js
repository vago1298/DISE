// ============================================================================
//  EL SCRIPT DEL RECUADRO «REFUERZO DEL MURO», PROBADO CON NODE (SECCION [14] DE tools/prueba-memorias)
//
//  La pagina la pinta el WebView2 de CadLink, que aqui no hay. Este arnes lee la pagina que escribe
//  GeneradorApp.Html para una hoja con el recuadro (Rev. Muros DATOS), corre sus scripts con un DOM de
//  mentira (solo lo que tocan: getElementById, el escucha de clics del documento, los botones de la
//  opcion, los dibujos y una celda) y con relojes de mentira, y hace lo que haria el usuario y CadLink:
//
//    - CadLink manda cadlink({refuerzo: {h}, vF_C: {...}}): el recuadro cambia y la celda tambien (la
//      funcion de la pagina recibe lo demas);
//    - pulsar el boton de otra opcion manda {f, c, v} una vez (no otra mientras CadLink calcula), el de la
//      opcion que ya esta no manda nada, y si CadLink no contesta el recuadro se libera a los 4 s;
//    - pulsar un dibujo lo ve a todo lo ancho, y otra vez lo regresa;
//    - sin el script del recuadro (solo el de la pagina), cadlink({refuerzo: ...}) no borra el recuadro.
//
//      node refuerzo.js PAGINA.html
//
//  Con «--interactiva» la pagina corre entera (sus tres scripts: el de la pagina con el de lo
//  interactivo, InteractivaHtml, y el del recuadro) en el DOM con arbol de dom.js, y se ve que los dos
//  conviven (al final de este archivo, conLoInteractivo):
//
//      node refuerzo.js --interactiva PAGINA.html [VALORES.json]
//
//  Escribe en la salida un JSON con lo que paso; la prueba de C# lo revisa.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');

if (process.argv[2] === '--interactiva') {
  conLoInteractivo(process.argv[3], process.argv.slice(4));
  process.exit(0);
}

const pagina = fs.readFileSync(process.argv[2], 'utf8');

// ---- Los relojes: setTimeout no espera; avanzar(ms) corre lo que toca, en orden.
let ahora = 0;
let siguiente = 1;
const relojes = new Map();
const ponerReloj = (fn, ms) => { const id = siguiente++; relojes.set(id, { t: ahora + (ms || 0), fn }); return id; };
const quitarReloj = (id) => relojes.delete(id);
function avanzar(ms) {
  const fin = ahora + ms;
  for (;;) {
    let proximo = null;
    for (const [id, x] of relojes) if (x.t <= fin && (!proximo || x.t < proximo[1].t)) proximo = [id, x];
    if (!proximo) break;
    relojes.delete(proximo[0]);
    ahora = proximo[1].t;
    proximo[1].fn();
  }
  ahora = fin;
}

// ---- El DOM de mentira: cada elemento con su padre, sus clases y closest() por etiqueta y clases.
class Clases {
  constructor(el) { this.el = el; }
  get lista() { return new Set((this.el.className || '').split(/\s+/).filter(Boolean)); }
  add(c) { const s = this.lista; s.add(c); this.el.className = [...s].join(' '); }
  remove(...cs) { const s = this.lista; cs.forEach((c) => s.delete(c)); this.el.className = [...s].join(' '); }
  toggle(c) { if (this.contains(c)) { this.remove(c); return false; } this.add(c); return true; }
  contains(c) { return this.lista.has(c); }
}

function atributos(texto) {
  const a = {};
  texto.replace(/([\w-]+)(?:="([^"]*)")?/g, (m, k, v) => { a[k] = v === undefined ? '' : v; return m; });
  return a;
}

class Elemento {
  constructor(etiqueta, a = {}, padre = null) {
    this.tagName = etiqueta.toUpperCase();
    this.className = a.class || '';
    this.id = a.id || '';
    this.dataset = {};
    for (const k of Object.keys(a)) if (k.startsWith('data-')) this.dataset[k.slice(5)] = a[k].replace(/&amp;/g, '&');
    this.classList = new Clases(this);
    this.parentNode = padre;
    this.innerHTML = '';
    this.textContent = a.texto || '';
    this.value = '';
    this.title = '';
    this.style = {};
  }

  // «button.rm-opcion», «.rm-papel», «.rm-dibujo»: la etiqueta (si va) y las clases.
  coincide(sel) {
    const m = /^(\w*)((?:\.[\w-]+)*)$/.exec(sel);
    if (!m) return false;
    if (m[1] && m[1].toUpperCase() !== this.tagName) return false;
    return m[2].split('.').filter(Boolean).every((c) => this.classList.contains(c));
  }

  closest(sel) {
    for (let e = this; e; e = e.parentNode) if (e.coincide && e.coincide(sel)) return e;
    return null;
  }
}

function contexto(conRecuadro) {
  const porId = new Map();
  const escuchas = { click: [] };
  const enviados = [];
  // El recuadro, con lo que trae: los botones de la opcion y el primer dibujo.
  const rmu = new Elemento('div', { class: 'refuerzo', id: 'rmu' });
  rmu.innerHTML = '(recuadro de la pagina)';
  porId.set('rmu', rmu);
  const grupo = new Elemento('span', { class: 'rm-opciones' }, rmu);
  const botones = [];
  pagina.replace(/<button ([^>]*class="rm-opcion[^"]*"[^>]*)>([^<]*)<\/button>/g, (m, at, texto) => {
    botones.push(new Elemento('button', Object.assign(atributos(at), { texto }), grupo));
    return m;
  });
  const dibujo = new Elemento('figure', { class: 'rm-dibujo' }, rmu);
  const papel = new Elemento('div', { class: 'rm-papel' }, dibujo);
  const trazo = new Elemento('line', {}, papel);
  // Una celda de resultado de la pagina (la primera que traiga), para ver que la funcion de la pagina sigue.
  const celda = /<span (?:class="[^"]*" id="(v\d+_\d+)"|id="(v\d+_\d+)" class="[^"]*")>([^<]*)<\/span>/.exec(pagina);
  const idCelda = celda ? celda[1] || celda[2] : null;
  if (idCelda) porId.set(idCelda, new Elemento('span', { id: idCelda, texto: celda[3] }));
  const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
  const ventana = { chrome, addEventListener() {}, devicePixelRatio: 1 };
  const documento = {
    getElementById: (id) => porId.get(id) || null,
    querySelectorAll: () => [],
    querySelector: () => null,
    addEventListener: (tipo, fn) => { (escuchas[tipo] = escuchas[tipo] || []).push(fn); },
    activeElement: null,
  };
  const ctx = vm.createContext({ window: ventana, document: documento, chrome, setTimeout: ponerReloj, clearTimeout: quitarReloj, console });
  const errores = [];
  const scripts = [...pagina.matchAll(/<script>([\s\S]*?)<\/script>/g)].map((x) => x[1]);
  // Sin el recuadro: solo los scripts que no son el suyo.
  const correr = conRecuadro ? scripts : scripts.filter((s) => !s.includes('__refuerzo'));
  for (const s of correr) {
    try { vm.runInContext(s, ctx); } catch (e) { errores.push('al cargar: ' + e.message); }
  }
  const clic = (el) => escuchas.click.forEach((fn) => fn({ target: el }));
  const recibir = (v) => { try { ventana.cadlink(v); } catch (e) { errores.push('cadlink: ' + e.message); } };
  return { rmu, botones, dibujo, trazo, idCelda, porId, enviados, errores, clic, recibir, scripts: scripts.length, conScript: scripts.filter((s) => s.includes('__refuerzo')).length };
}

const r = {};
const c = contexto(true);
r.scripts = c.scripts;
r.scriptsDelRecuadro = c.conScript;
r.botones = c.botones.map((b) => ({ f: b.dataset.f, c: b.dataset.c, v: b.dataset.v, activa: b.classList.contains('activa'), texto: b.textContent }));

// CadLink manda el recuadro nuevo y una celda: los dos cambian.
const celdaAntes = c.idCelda ? c.porId.get(c.idCelda).textContent : null;
const valores = { refuerzo: { h: '<p>recuadro nuevo</p>' } };
if (c.idCelda) valores[c.idCelda] = { t: 'texto nuevo', v: '', e: '', d: false };
c.recibir(valores);
r.recuadroNuevo = c.rmu.innerHTML === '<p>recuadro nuevo</p>';
r.celda = { hay: !!c.idCelda, antes: celdaAntes, despues: c.idCelda ? c.porId.get(c.idCelda).textContent : null };

// La opcion que ya esta no manda nada; otra manda {f, c, v} una vez, y no otra mientras CadLink calcula.
const activa = c.botones.find((b) => b.classList.contains('activa'));
const otras = c.botones.filter((b) => !b.classList.contains('activa'));
if (activa) c.clic(activa);
r.laQueYaEsta = c.enviados.length;
if (otras[0]) c.clic(otras[0]);
r.otra = c.enviados.slice();
r.calculando = c.rmu.classList.contains('calculando');
if (otras[1]) c.clic(otras[1]);
r.mientrasCalcula = c.enviados.length;
// CadLink contesta (cualquier valor): el recuadro se libera y se puede pulsar otra.
c.recibir({});
r.liberadoAlContestar = !c.rmu.classList.contains('calculando');
if (otras[1]) c.clic(otras[1]);
r.segunda = c.enviados.slice(1);
// Si no contesta, a los 4 s se libera.
avanzar(3900);
r.aLos39 = c.rmu.classList.contains('calculando');
avanzar(200);
r.aLos41 = c.rmu.classList.contains('calculando');

// Pulsar un dibujo (sobre lo que tiene adentro) lo ve a todo lo ancho; otra vez lo regresa.
c.clic(c.trazo);
r.grande = c.dibujo.classList.contains('grande');
c.clic(c.trazo);
r.regresa = !c.dibujo.classList.contains('grande');
r.errores = c.errores;

// Sin el script del recuadro: la funcion de la pagina no conoce «refuerzo» y no toca el recuadro.
const s = contexto(false);
s.recibir({ refuerzo: { h: '<p>otro</p>' } });
r.sinScript = { recuadro: s.rmu.innerHTML, errores: s.errores };

process.stdout.write(JSON.stringify(r));

// ---- El recuadro junto con lo interactivo de la hoja (InteractivaHtml), en el DOM con arbol de dom.js:
// la pagina entera con sus tres scripts. Se ve que lo interactivo esta (la barra de estado, el indice,
// las barras D/C, «¿de donde sale?»), que el recuadro no lo estorba (pulsar sus botones o sus dibujos no
// cierra el panel) y que al llegar el calculo cada uno pone lo suyo: el recuadro nuevo y los valores.
function conLoInteractivo(rutaPagina, rutasValores) {
  const { crear, despachar } = require('./dom.js');
  const html = fs.readFileSync(rutaPagina, 'utf8');
  const valores = rutasValores.map((x) => JSON.parse(fs.readFileSync(x, 'utf8')));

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
  const r = { errores: [] };
  const scripts = documento.querySelectorAll('script').map((s) => s.textContent);
  r.scripts = scripts.length;
  for (const s of scripts) {
    try { vm.runInContext(s, ctx); } catch (e) { r.errores.push('al cargar: ' + e.message); }
  }
  // Lo que hace el navegador al terminar de cargar.
  (ventana.escuchas.load || []).forEach((fn) => { try { fn({ type: 'load' }); } catch (e) { r.errores.push('load: ' + e.message); } });

  const $ = (id) => documento.getElementById(id);
  const texto = (el) => (el ? el.textContent.replace(/\s+/g, ' ').trim() : null);
  const clic = (el) => { if (el) despachar(el, { type: 'click', bubbles: true }); return !!el; };
  const ia = ventana.__interactiva;
  r.hayInteractiva = !!ia;
  r.envuelta = !!(ventana.cadlink && ventana.cadlink.__refuerzo);

  const rmu = $('rmu');
  const tarjeta = rmu ? rmu.closest('section.tarjeta') : null;
  r.recuadro = {
    hay: !!rmu,
    apartado: tarjeta ? tarjeta.id : null,
    dibujos: rmu ? rmu.querySelectorAll('svg').length : 0,
    botones: rmu ? rmu.querySelectorAll('button.rm-opcion').length : 0,
    enLadoALado: !!(rmu && rmu.closest('.lado-a-lado')),
    texto: rmu ? texto(rmu).slice(0, 160) : null,
  };
  const estado = $('estado');
  r.alCargar = {
    estadoVisible: !!estado && !estado.hidden,
    veredicto: texto($('eh-ir')),
    estadoTexto: texto($('eh-texto')),
    indice: documento.querySelectorAll('.ap').map((a) => [a.getAttribute('data-a'), texto(a)]),
    barras: documento.querySelectorAll('.dc-barra').filter((b) => b.id).length,
    explicables: documento.querySelectorAll('.exp').length,
  };
  if (!ia || !rmu) { r.errInteractiva = (ventana.__errInteractiva || []).slice(); process.stdout.write(JSON.stringify(r)); return; }

  // «¿De donde sale?» con un resultado del apartado del recuadro (o el primero de la pagina).
  const resultado = (tarjeta ? tarjeta.querySelectorAll('.resultado.exp') : [])[0] || documento.querySelectorAll('.resultado.exp')[0] || null;
  r.resultado = resultado ? resultado.id : null;
  r.resultadoEnElApartado = !!resultado && resultado.closest('section.tarjeta') === tarjeta;
  clic(resultado);
  const panel = $('explica');
  r.panel = { visible: !!panel && !panel.hidden, abierto: ia.abierto(), titulo: texto($('ex-titulo')), formulas: panel ? panel.querySelectorAll('.ex-pre').length : 0 };

  // Un boton de la opcion (en DATOS): manda {f, c, v} una vez y el panel sigue abierto.
  const otra = rmu.querySelectorAll('button.rm-opcion').find((b) => !b.classList.contains('activa'));
  clic(otra);
  r.opcion = { pulsada: otra ? otra.getAttribute('data-v') : null, enviados: enviados.slice(), calculando: rmu.classList.contains('calculando'), panelSigue: ia.abierto() === r.resultado };

  // Un dibujo: se ve a todo lo ancho, y otra vez regresa; el panel sigue abierto.
  const papel = rmu.querySelector('.rm-papel');
  const figura = papel ? papel.closest('.rm-dibujo') : null;
  clic(papel ? papel.querySelector('svg') || papel : null);
  r.dibujo = { grande: !!figura && figura.classList.contains('grande') };
  clic(papel ? papel.querySelector('svg') || papel : null);
  r.dibujo.regresa = !!figura && !figura.classList.contains('grande');
  r.dibujo.panelSigue = ia.abierto() === r.resultado;

  // El calculo de CadLink con un dato que mueve el dibujo: el recuadro nuevo (lo que mando Valores) y lo
  // demas para lo de siempre y lo interactivo.
  const v = valores[0] || {};
  const esperado = v.refuerzo ? v.refuerzo.h : null;
  const antes = texto(rmu);
  try { ventana.cadlink(v); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  const rmu2 = $('rmu');
  const muestra = documento.createElement('div');
  if (esperado !== null) muestra.innerHTML = esperado;
  r.alCalcular = {
    mandoRecuadro: esperado !== null,
    cambio: texto(rmu2) !== antes,
    comoLoMando: esperado !== null && texto(rmu2) === texto(muestra),
    dibujos: rmu2 ? rmu2.querySelectorAll('svg').length : 0,
    calculando: !!rmu2 && rmu2.classList.contains('calculando'),
    panelSigue: ia.abierto() === r.resultado,
    estadoTexto: texto($('eh-texto')),
    destellan: documento.querySelectorAll('.destello').length,
    mismaTarjeta: !!rmu2 && rmu2.closest('section.tarjeta') === tarjeta,
  };
  correrHasta(5000);

  // Escape cierra el panel, como siempre.
  despachar(documento.body, { type: 'keydown', key: 'Escape', bubbles: true });
  r.cerrado = !!panel && panel.hidden;
  r.enviados = enviados;
  r.errInteractiva = (ventana.__errInteractiva || []).slice();
  process.stdout.write(JSON.stringify(r));
}
