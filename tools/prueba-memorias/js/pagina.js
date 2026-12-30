// ============================================================================
//  EL SCRIPT DE LA VISTA DE LA HOJA, PROBADO CON NODE (SECCION [9] DE tools/prueba-memorias)
//
//  La pagina la pinta el WebView2 de CadLink, que aqui no hay. Este arnes lee la pagina que escribe
//  GeneradorApp.Html, corre sus dos scripts con un DOM de mentira (solo lo que el script toca:
//  getElementById, las cajas de los datos, el recuadro del diagrama y sus botones, las graficas) y
//  con relojes de mentira, y hace lo que haria el usuario: escribir un dato, pulsar los botones del
//  diagrama (tambien mientras llega el dibujo), y recibir de CadLink los valores nuevos
//  (window.cadlink con los JSON de GeneradorApp.Valores que se le pasan). Escribe en la salida un
//  JSON con lo que paso; la prueba de C# lo revisa.
//
//      node pagina.js PAGINA.html VALORES1.json [VALORES2.json ...]
//
//  Con «--ligados» primero (seccion [10]), la pagina es la de una hoja con dibujos: se cargan sus
//  scripts, se le pasan los valores con cadlink() y se dice que quedo en cada texto ligado de los
//  dibujos (los <span class="dl" id="dl12"> dentro del SVG) y si parpadeo:
//
//      node pagina.js --ligados PAGINA.html VALORES1.json
//
//  Con «--modos» primero (seccion [12]), la pagina es la de la hoja de los modos de vibrar: el
//  lienzo es de mentira (cuenta lo que se traza en cada cuadro), requestAnimationFrame va con el
//  reloj de mentira, y se hace lo que haria el usuario: dejarla animar, pausar y seguir, girar con
//  las flechas y con el raton, acercar con la rueda, cambiar de modo, el factor y la velocidad,
//  pulsar los botones del libro (que no deben mandar nada a la ventana) y recibir de CadLink otros
//  parametros de la hoja; en planta se mide si cada modo se traslada o gira:
//
//      node pagina.js --modos PAGINA.html
//
//  Con «--modos-lento», los cuadros llegan cada 100 ms (una maquina que no alcanza a pintar): se dice
//  si la pagina deja de rellenar muros y losas mientras anima (solo en un modelo de miles de
//  elementos) y si en pausa los rellena.
//
//      node pagina.js --modos-lento PAGINA.html
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');

// «--interactiva» (seccion [13]): lo interactivo de la hoja (InteractivaHtml) con el DOM con arbol de
// dom.js; se corre aparte, al final de este archivo (escenarioInteractivo), y no toca lo de arriba.
//
//      node pagina.js --interactiva PAGINA.html VALORES1.json [VALORES2.json]
if (process.argv[2] === '--interactiva') {
  escenarioInteractivo(process.argv[3], process.argv.slice(4));
  process.exit(0);
}

// «--encabezados» (seccion [19]): las listas del encabezado de varios renglones de una tabla (MC-PB de Rev.
// Muros) con el DOM con arbol de dom.js: cambiar la del espejo (EJE Y) y la de la primera tabla, y recibir
// de CadLink el valor nuevo; se corre aparte, al final de este archivo (escenarioEncabezados).
//
//      node pagina.js --encabezados PAGINA.html ID_LISTA ID_ESPEJO VALOR
if (process.argv[2] === '--encabezados') {
  escenarioEncabezados(process.argv[3], process.argv[4], process.argv[5], process.argv[6]);
  process.exit(0);
}

// «--forzar» (seccion [23]): una formula del libro que se puede forzar (la cantidad de bastones de TRABE) con el DOM con
// arbol de dom.js: escribir un valor, recibir de CadLink que quedo forzada, ver de donde sale, «↺ automático» y recibir
// que volvio la formula; se corre aparte, al final de este archivo (escenarioForzar).
//
//      node pagina.js --forzar PAGINA.html ID VALOR VALORES_FORZADA.json PAGINA_FORZADA.html VALORES_AUTOMATICA.json
if (process.argv[2] === '--forzar') {
  escenarioForzar(process.argv[3], process.argv[4], process.argv[5], process.argv[6], process.argv[7], process.argv[8]);
  process.exit(0);
}

const conLigados = process.argv[2] === '--ligados';
const conModos = process.argv[2] === '--modos';
// «--modos-lento»: la misma pagina con cuadros que llegan cada 100 ms (una maquina que no alcanza).
const conModosLento = process.argv[2] === '--modos-lento';
const [rutaPagina, ...rutasValores] = process.argv.slice(conLigados || conModos || conModosLento ? 3 : 2);
const pagina = fs.readFileSync(rutaPagina, 'utf8');
const valores = rutasValores.map((r) => JSON.parse(fs.readFileSync(r, 'utf8')));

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

// ---- El DOM de mentira.
class Clases {
  constructor(el) { this.el = el; }
  get lista() { return new Set((this.el.className || '').split(/\s+/).filter(Boolean)); }
  add(c) { const s = this.lista; s.add(c); this.el.className = [...s].join(' '); }
  remove(...cs) { const s = this.lista; cs.forEach((c) => s.delete(c)); this.el.className = [...s].join(' '); }
  contains(c) { return this.lista.has(c); }
}

function atributos(texto) {
  const a = {};
  texto.replace(/([\w-]+)(?:="([^"]*)")?/g, (m, k, v) => { a[k] = v === undefined ? '' : v; return m; });
  return a;
}

class Elemento {
  constructor(etiqueta, a = {}) {
    this.tagName = etiqueta.toUpperCase();
    this.className = a.class || '';
    this.id = a.id || '';
    this.dataset = {};
    for (const k of Object.keys(a)) if (k.startsWith('data-')) this.dataset[k.slice(5).replace(/-(\w)/g, (m, c) => c.toUpperCase())] = a[k];
    this.disabled = 'disabled' in a;
    this.value = a.value || '';
    this.title = a.title || '';
    this.textContent = a.texto || '';
    this.style = {};
    this.hijos = [];
    this.html = '';
    this.escuchas = {};
    this.classList = new Clases(this);
    this.clientWidth = 760;
  }

  get innerHTML() { return this.html; }

  // Del HTML nuevo solo hacen falta los botones del diagrama (el recuadro los busca por su accion).
  set innerHTML(h) {
    this.html = h;
    this.hijos = [];
    h.replace(/<button ([^>]*)>/g, (m, at) => {
      const a = atributos(at);
      if ((a.class || '').split(' ').includes('b3d')) this.hijos.push(new Elemento('button', a));
      return m;
    });
  }

  addEventListener(tipo, fn) { (this.escuchas[tipo] = this.escuchas[tipo] || []).push(fn); }

  // Lo que haria el navegador al pasar un evento: los escuchas y el on… del elemento.
  disparar(tipo, ev = {}) {
    const e = Object.assign({ target: this, preventDefault() {} }, ev);
    (this.escuchas[tipo] || []).forEach((fn) => fn(e));
    if (typeof this['on' + tipo] === 'function') this['on' + tipo](e);
  }

  querySelector(sel) {
    const m = /^button\.b3d\[data-a="(\w+)"\]$/.exec(sel);
    // Lo demas que se pide (el svg, el cursor y el cuadro de una grafica) se contesta con un elemento suelto.
    return m ? this.hijos.find((b) => b.dataset.a === m[1]) || null : new Elemento('div');
  }

  querySelectorAll() { return []; }

  closest(sel) { return sel === 'button.b3d' && this.tagName === 'BUTTON' && this.classList.contains('b3d') ? this : null; }

  setAttribute() {}

  getBoundingClientRect() { return { left: 0, top: 0, width: 760, height: 400 }; }
}

const porId = new Map();
const datos = [];

pagina.replace(/<(input|select) class="(dato[^"]*)" id="(v\d+_\d+)" data-f="(\d+)" data-c="(\d+)"(?: value="([^"]*)")?/g, (m, et, cl, id, f, c, v) => {
  const e = new Elemento(et, { class: cl, id, 'data-f': f, 'data-c': c, value: v || '' });
  porId.set(id, e);
  datos.push(e);
  return m;
});
pagina.replace(/<span (?:class="([^"]*)" id="(v\d+_\d+)"|id="(v\d+_\d+)" class="([^"]*)")>([^<]*)<\/span>/g, (m, c1, i1, i2, c2, t) => {
  porId.set(i1 || i2, new Elemento('span', { class: c1 || c2, id: i1 || i2, texto: t }));
  return m;
});
pagina.replace(/<div class="grafica" id="(g\d+)"><\/div>/g, (m, id) => { porId.set(id, new Elemento('div', { class: 'grafica', id })); return m; });

// Lo de la animacion de los modos: cada elemento con id «mv…» (el recuadro, el lienzo, la lista, las
// cajas, los textos y los botones) y los botones de accion (los del libro y los de la pagina).
const acciones = [];
let trazos = null;
pagina.replace(/<(\w+)((?:\s+[\w-]+(?:="[^"]*")?)*)\s*>/g, (m, et, at) => {
  const a = atributos(at);
  const esAccion = et === 'button' && (a.class || '').split(' ').includes('mv-accion');
  if (!esAccion && !/^mv(-|$)/.test(a.id || '')) return m;
  const e = new Elemento(et, a);
  if (et === 'canvas') {
    e.parentNode = { clientWidth: 1000 };
    e.getBoundingClientRect = () => ({ left: 0, top: 0, width: 1000, height: 600 });
    e.setPointerCapture = () => {};
    trazos = { cuadros: 0, nan: 0, actual: null };
    const ctx = {
      setTransform() {}, fillRect() {}, beginPath() {}, closePath() {}, arc() {}, fillText() {},
      clearRect() { trazos.cuadros++; trazos.actual = { lineas: 0, trazos: 0, rellenos: 0, colores: {} }; },
      moveTo(x, y) { if (!Number.isFinite(x) || !Number.isFinite(y)) trazos.nan++; },
      lineTo(x, y) { if (!Number.isFinite(x) || !Number.isFinite(y)) trazos.nan++; trazos.actual.lineas++; },
      stroke() { trazos.actual.trazos++; },
      fill() { trazos.actual.rellenos++; trazos.actual.colores[this.fillStyle] = (trazos.actual.colores[this.fillStyle] || 0) + 1; },
    };
    e.getContext = () => ctx;
  }
  if (et === 'select') e.value = (/<option value="([^"]*)"[^>]*selected/.exec(pagina.slice(pagina.indexOf(m))) || [])[1] || '';
  if (e.id) porId.set(e.id, e);
  if (esAccion) acciones.push(e);
  return m;
});

// Los textos ligados de los dibujos (dentro del SVG de cada figura).
const ligados = [];
pagina.replace(/<span class="dl" id="(dl\d+)">([^<]*)<\/span>/g, (m, id, t) => {
  const e = new Elemento('span', { class: 'dl', id, texto: t });
  porId.set(id, e);
  ligados.push(e);
  return m;
});

// El recuadro del diagrama: lo que hay entre su <div> y el </div> que le cierra.
const inicio = pagina.indexOf('<div class="figura3d" id="f3d">');
if (inicio >= 0) {
  const desde = inicio + '<div class="figura3d" id="f3d">'.length;
  let nivel = 1;
  let i = desde;
  const re = /<div\b|<\/div>/g;
  re.lastIndex = desde;
  let m;
  while (nivel > 0 && (m = re.exec(pagina))) { nivel += m[0] === '</div>' ? -1 : 1; i = m.index; }
  const f3 = new Elemento('div', { class: 'figura3d', id: 'f3d' });
  f3.innerHTML = pagina.slice(desde, i);
  porId.set('f3d', f3);
}

const enviados = [];
const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
// requestAnimationFrame con el reloj de mentira: un cuadro cada 16 ms (o cada pasoRaf ms).
let pasoRaf = 16;
const performance = { now: () => ahora };
const ventana = { chrome, addEventListener() {}, performance, devicePixelRatio: 1, requestAnimationFrame: (fn) => ponerReloj(() => fn(ahora), pasoRaf) };
const documento = {
  getElementById: (id) => porId.get(id) || null,
  querySelectorAll: (sel) => (sel === '.dato' ? datos : sel === '.dato.calculando' ? datos.filter((d) => d.classList.contains('calculando'))
    : sel === 'button.mv-accion' ? acciones : []),
  activeElement: null,
};
const contexto = vm.createContext({ window: ventana, document: documento, chrome, setTimeout: ponerReloj, clearTimeout: quitarReloj, console, performance });

const scripts = [...pagina.matchAll(/<script>([\s\S]*?)<\/script>/g)].map((x) => x[1]);
const r = { scripts: scripts.length, errores: [] };

try {
  for (const s of scripts) vm.runInContext(s, contexto);
} catch (e) {
  r.errores.push('al cargar: ' + e.message);
}

if (conLigados) {
  // Lo que traia cada texto ligado, lo que queda despues de cadlink() y si parpadeo (la clase «cambio»).
  r.antes = Object.fromEntries(ligados.map((e) => [e.id, e.textContent]));
  try { ventana.cadlink(valores[0] || {}); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  r.despues = Object.fromEntries(ligados.map((e) => [e.id, e.textContent]));
  r.parpadean = ligados.filter((e) => e.classList.contains('cambio')).map((e) => e.id);
  avanzar(1000);
  r.yaNoParpadean = ligados.every((e) => !e.classList.contains('cambio'));
  r.enviados = enviados.length;
  process.stdout.write(JSON.stringify(r));
} else if (conModos) {
  escenarioDeLosModos();
} else if (conModosLento) {
  escenarioLento();
} else {
  escenarioDelDiagrama();
}

function escenarioDeLosModos() {
  const mv = ventana.__mv;
  const $ = (id) => porId.get(id);
  const est = () => (mv ? mv.estado() : {});
  const accion = (a, delLibro) => acciones.find((b) => b.dataset.mv === a && !!b.dataset.m === delLibro);
  const pulsar = (b) => { if (b) b.disparar('click'); return !!b; };
  const recibir = (v) => { try { ventana.cadlink(v); } catch (e) { r.errores.push('cadlink: ' + e.message); } };
  const cerca = (a, b, tol = 1e-9) => Math.abs(a - b) <= tol;
  r.hay = !!mv && !!trazos;
  if (!r.hay) { process.stdout.write(JSON.stringify(r)); return; }

  // Al abrir: el primer cuadro se pinta y la animacion corre sola con el modo de la hoja.
  avanzar(20);
  const e0 = est();
  r.alAbrir = { modo: e0.modo, factor: e0.factor, vel: e0.vel, az: e0.az, el: e0.el, jugando: e0.jugando, ancho: e0.ancho, alto: e0.alto,
    lienzo: [$('mv-lienzo').width, $('mv-lienzo').height], cuadros: trazos.cuadros, info: $('mv-info').textContent };
  r.primerCuadro = trazos.actual ? Object.assign({}, trazos.actual) : null;
  const f0 = est().fase;
  avanzar(1000);
  const e1 = est();
  // En un segundo la fase avanza 0.25 rad por cuadro de la macro: 0.25 × 30 = 7.5 rad (modulo 2π).
  r.animando = { cuadros: trazos.cuadros, avance: ((e1.fase - f0) % (2 * Math.PI) + 2 * Math.PI) % (2 * Math.PI), esperado: (7.5 - f0 + 4 * Math.PI) % (2 * Math.PI) };

  // Animar / Pausar (el del libro, que esta en los mandos): detiene, nada mas se pinta; otra vez, sigue.
  const bAnimar = accion('animar', true) || accion('animar', false);
  pulsar(bAnimar);
  const c1 = trazos.cuadros, fp = est().fase;
  avanzar(1000);
  r.pausa = { jugando: est().jugando, cuadrosDespues: trazos.cuadros - c1, faseQuieta: cerca(est().fase, fp), relojes: relojes.size, oprimido: bAnimar.classList.contains('mv-jugando') };
  pulsar(bAnimar);
  avanzar(500);
  r.sigue = { jugando: est().jugando, faseCambia: !cerca(est().fase, fp), oprimido: bAnimar.classList.contains('mv-jugando') };

  // Girar con las flechas (las del libro): el azimut y la elevacion cambian y la vista tambien.
  pulsar(accion('dibujar', true));
  avanzar(20);
  const p0 = mv.puntos();
  pulsar(accion('izq', true)); avanzar(20);
  const p1 = mv.puntos();
  r.izq = { az: est().az, cambia: p0.sx0.some((x, i) => !cerca(x, p1.sx0[i], 1e-6)), texto: $('mv-vista').textContent };
  pulsar(accion('der', true)); pulsar(accion('der', true)); avanzar(20);
  r.der = est().az;
  pulsar(accion('sube', true)); avanzar(20);
  r.sube = est().el;
  for (let i = 0; i < 8; i++) pulsar(accion('baja', true));
  avanzar(20);
  r.baja = est().el;

  // El raton: arrastrar 50 px a la derecha y 20 hacia abajo gira −20° y sube 8°; la rueda acerca.
  pulsar($('mv-3d')); avanzar(20);
  const lz = $('mv-lienzo');
  lz.disparar('pointerdown', { clientX: 100, clientY: 100, button: 0 });
  lz.disparar('pointermove', { clientX: 150, clientY: 120 });
  lz.disparar('pointerup', {});
  avanzar(20);
  r.arrastre = { az: est().az, el: est().el };
  lz.disparar('wheel', { clientX: 500, clientY: 300, deltaY: -240 });
  avanzar(20);
  r.rueda = est().zoom;
  lz.disparar('dblclick', {}); avanzar(20);
  r.dobleClic = est().zoom;

  // Cambiar de modo (en pausa, en su amplitud mayor): la deformada cambia y la sin deformar no.
  pulsar(accion('dibujar', true)); avanzar(20);
  const q2 = mv.puntos();
  const sel = $('mv-modo');
  sel.value = '3'; sel.disparar('change'); avanzar(20);
  const q3 = mv.puntos();
  r.otroModo = { modo: est().modo, deformadaCambia: q2.sx.some((x, i) => !cerca(x, q3.sx[i], 1e-6)), sinDeformarIgual: q2.sx0.every((x, i) => cerca(x, q3.sx0[i], 1e-9)),
    info: $('mv-info').textContent, fase: est().fase };

  // En planta y en su amplitud mayor: cuanto se traslada cada modo en X y en Y, y cuanto gira (de −1 a 1).
  pulsar($('mv-planta')); avanzar(20);
  const medir = (m) => {
    sel.value = String(m); sel.disparar('change'); mv.fase(Math.PI / 2);
    const p = mv.puntos(), n = p.sx.length;
    let cx = 0, cy = 0; for (let i = 0; i < n; i++) { cx += p.sx0[i]; cy += p.sy0[i]; } cx /= n; cy /= n;
    let tx = 0, ty = 0, giro = 0, norma = 0, mx = 0;
    for (let i = 0; i < n; i++) {
      const dx = p.sx[i] - p.sx0[i], dy = -(p.sy[i] - p.sy0[i]), rx = p.sx0[i] - cx, ry = -(p.sy0[i] - cy);
      tx += Math.abs(dx); ty += Math.abs(dy); giro += rx * dy - ry * dx; norma += Math.hypot(rx, ry) * Math.hypot(dx, dy); mx = Math.max(mx, Math.hypot(dx, dy));
    }
    return { tx, ty, giro: norma > 0 ? giro / norma : 0, mayorPx: mx };
  };
  r.planta = { az: est().az, el: est().el, m1: medir(1), m2: medir(2), m3: medir(3) };

  // El factor: el doble de λ, el doble de deformada (en pantalla, la misma escala porque se encuadra otra vez).
  const cajaF = $('mv-factor');
  cajaF.value = '0.2'; cajaF.disparar('input'); mv.fase(Math.PI / 2);
  r.factor = { factor: est().factor, escala: $('mv-escala').textContent };
  cajaF.value = '0.1'; cajaF.disparar('input');
  const cajaV = $('mv-vel');
  cajaV.value = '10'; cajaV.disparar('input');
  r.velocidad = { vel: est().vel, texto: $('mv-vel-n').textContent };

  // Los parametros de la hoja que llegan de CadLink: cambia solo lo que cambio en la hoja.
  pulsar(accion('reiniciar', true)); avanzar(20);
  r.reiniciar = { modo: est().modo, factor: est().factor, vel: est().vel, az: est().az, el: est().el, zoom: est().zoom, jugando: est().jugando };
  recibir({ modos: { m: 1, f: 0.2, v: 30 } }); avanzar(20);
  r.hoja1 = { modo: est().modo, factor: est().factor, vel: est().vel };
  sel.value = '3'; sel.disparar('change');
  recibir({ modos: { m: 1, f: 0.2, v: 12 }, v999_9: { t: 'x', v: '', e: '', d: false } }); avanzar(20);
  r.hoja2 = { modo: est().modo, factor: est().factor, vel: est().vel };

  // Muchos cuadros mas: nada se pinta en NaN y nada se manda a la ventana (ni los botones del libro).
  if (!est().jugando) pulsar(accion('animar', true));
  avanzar(2000);
  r.final = { nan: trazos.nan, cuadros: trazos.cuadros, ultimo: trazos.actual, ligero: est().ligero, ms: est().ms };
  r.botonesDelLibro = acciones.filter((b) => b.dataset.m).map((b) => b.dataset.mv + ':' + b.dataset.m);
  r.enviados = enviados.length;
  process.stdout.write(JSON.stringify(r));
}

// Los cuadros llegan cada 100 ms durante 12 s: un modelo grande deja de rellenar mientras anima (y lo
// dice), uno chico no; en pausa, los dos rellenan.
function escenarioLento() {
  const mv = ventana.__mv;
  r.hay = !!mv && !!trazos;
  if (!r.hay) { process.stdout.write(JSON.stringify(r)); return; }
  avanzar(20);
  pasoRaf = 100;
  avanzar(12000);
  r.ligero = mv.estado().ligero;
  r.estado = porId.get('mv-estado').textContent;
  r.rellenosAnimando = trazos.actual.rellenos;
  const b = acciones.find((x) => x.dataset.mv === 'animar');
  if (b) b.disparar('click');
  avanzar(300);
  r.jugando = mv.estado().jugando;
  r.rellenosEnPausa = trazos.actual.rellenos;
  r.nan = trazos.nan;
  process.stdout.write(JSON.stringify(r));
}

function escenarioDelDiagrama() {
const F3 = porId.get('f3d');
const graficas = () => [...porId].filter(([id]) => /^g\d+$/.test(id)).map(([, e]) => e.innerHTML);
const cuenta = (h, re) => (h.match(re) || []).length;
const pulsar = (a) => {
  const b = F3 && F3.hijos.find((x) => x.dataset.a === a);
  if (b) (F3.escuchas.click || []).forEach((fn) => fn({ target: b }));
  return !!b;
};
const recibir = (v) => { try { ventana.cadlink(v); } catch (e) { r.errores.push('cadlink: ' + e.message); } };

// Las graficas de la pagina, dibujadas al cargar.
const g0 = graficas()[0] || '';
r.graficaAlCargar = { svg: g0.includes('<svg'), lineas: cuenta(g0, /<polyline/g), marcasRojas: cuenta(g0, /<circle[^>]*fill="#DC2626"[^>]*stroke="#111111"/g) };

// Un dato: la caja manda {f, c, v} con el mismo enviar.
const caja = datos.find((d) => d.tagName === 'INPUT');
caja.value = '45';
caja.onchange();
r.dato = enviados.shift() || null;

// Un boton del diagrama: manda la celda de la vista y espera el dibujo; el que se pulsa mientras tanto se guarda.
r.hayRecuadro = !!F3;
pulsar('der');
r.der = enviados.shift() || null;
r.ocupado = !!F3 && F3.classList.contains('calculando');
pulsar('izq');
r.mientrasLlega = enviados.length;

// CadLink manda los valores nuevos: una celda, la grafica y el diagrama, juntos.
const celdas = Object.keys(valores[0]).filter((k) => /^v\d+_\d+$/.test(k) && porId.has(k) && porId.get(k).tagName === 'SPAN');
recibir(valores[0]);
r.celdaAlDia = celdas.length > 0 && celdas.every((k) => porId.get(k).textContent === valores[0][k].t);
r.dibujoNuevo = !!F3 && F3.innerHTML === valores[0].f3d.h;
r.libre = !!F3 && !F3.classList.contains('calculando');
r.antesDeLaPausa = enviados.length;
avanzar(100);
r.elGuardado = enviados.shift() || null;
const g1 = graficas()[0] || '';
r.graficaNueva = { lineas: cuenta(g1, /<polyline/g), marcasRojas: cuenta(g1, /<circle[^>]*fill="#DC2626"/g) };

// La vista inicial con las dos celdas cambiadas: la primera, y la otra sobre el dibujo nuevo.
recibir(valores[1]);
avanzar(100);
enviados.length = 0;
pulsar('inicio');
r.inicio1 = enviados.shift() || null;
recibir(valores[2]);
r.inicioAntesDeLaPausa = enviados.length;
avanzar(100);
r.inicio2 = enviados.shift() || null;

// Si el dibujo no llega: se manda otra vez a los 2.5 s y luego se deja.
recibir(valores[1]);
avanzar(100);
enviados.length = 0;
pulsar('der');
const primero = enviados.shift() || null;
recibir({ v20_3: { t: 'x', v: '', e: '', d: false } });
r.otraCosaNoLibera = !!F3 && F3.classList.contains('calculando');
avanzar(2600);
r.reenviado = JSON.stringify(enviados.shift() || null) === JSON.stringify(primero);
avanzar(2600);
r.sinMas = enviados.length === 0 && !!F3 && !F3.classList.contains('calculando');

process.stdout.write(JSON.stringify(r));
}

// ---- Lo interactivo de la hoja (seccion [13]): «¿de donde sale?», el foco en un dato, el destello y
// el «antes», la barra de estado, la lista de revisiones, el indice y lo que se ve al desplazarse. La
// pagina y los valores los escribe la prueba de C#; «CONFIG.json» (junto a la pagina, «pagina.json»)
// dice que celdas usar: {resultado, dato, valor, noDepende}. Escribe en la salida lo que paso.
function escenarioInteractivo(rutaPagina, rutasValores) {
  const { crear, despachar } = require('./dom.js');
  const html = fs.readFileSync(rutaPagina, 'utf8');
  const valores = rutasValores.map((r) => JSON.parse(fs.readFileSync(r, 'utf8')));
  const cfg = JSON.parse(fs.readFileSync(rutaPagina.replace(/\.html$/, '.json'), 'utf8'));

  // Los relojes de mentira: avanzar(ms) corre lo que toca, en orden.
  let ahora = 0;
  let sig = 1;
  const relojes = new Map();
  const reloj = {
    setTimeout: (fn, ms) => { const id = sig++; relojes.set(id, { t: ahora + (ms || 0), fn }); return id; },
    clearTimeout: (id) => relojes.delete(id),
  };
  const avanzar = (ms) => {
    const fin = ahora + ms;
    for (;;) {
      let p = null;
      for (const [id, x] of relojes) if (x.t <= fin && (!p || x.t < p[1].t)) p = [id, x];
      if (!p) break;
      relojes.delete(p[0]);
      ahora = p[1].t;
      p[1].fn();
    }
    ahora = fin;
  };

  const { ventana, documento } = crear(html, reloj);
  const enviados = [];
  const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
  ventana.chrome = chrome;
  const contexto = vm.createContext({
    window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
    sessionStorage: ventana.sessionStorage,
  });
  const r = { errores: [] };
  const scripts = documento.querySelectorAll('script').map((s) => s.textContent);
  r.scripts = scripts.length;

  for (const s of scripts) {
    try { vm.runInContext(s, contexto); } catch (e) { r.errores.push('al cargar: ' + e.message); }
  }

  const $ = (id) => documento.getElementById(id);
  const texto = (id) => ($(id) ? $(id).textContent.replace(/\s+/g, ' ').trim() : null);
  const clic = (el) => { if (el) despachar(el, { type: 'click', bubbles: true }); return !!el; };
  const ultimoDesplazamiento = () => documento.desplazamientos[documento.desplazamientos.length - 1] || null;
  const errInt = () => (ventana.__errInteractiva || []).slice();
  const conClase = (c) => documento.querySelectorAll('.' + c).map((e) => e.id || e.className);
  const ia = ventana.__interactiva;
  r.hay = !!ia;
  if (!r.hay) { r.errInteractiva = errInt(); process.stdout.write(JSON.stringify(r)); return; }

  // Al cargar: la barra de estado, el indice, las barras D/C y el renglon que gobierna.
  const estado = $('estado');
  r.alCargar = {
    estadoVisible: !!estado && !estado.hidden,
    estadoClase: estado ? estado.className : null,
    veredicto: texto('eh-ir'),
    estadoTexto: texto('eh-texto'),
    indice: documento.querySelectorAll('.ap').map((a) => [a.getAttribute('data-a'), a.textContent.replace(/\s+/g, ' ').trim(), a.classList.contains('activa')]),
    barras: documento.querySelectorAll('.dc-barra').filter((b) => b.id).map((b) => {
      const rel = b.querySelector('.dc-relleno');
      return [b.id, rel ? rel.className.replace('dc-relleno ', '') : null, rel ? rel.getAttribute('style') : null, b.className];
    }),
    gobierna: texto('gobierna'),
    conExplicacion: documento.querySelectorAll('.exp').length,
  };

  // Pulsar un resultado: el panel con la formula en palabras, con los valores, la nota y lo que usa.
  clic($(cfg.resultado));
  const panel = $('explica');
  r.panel = {
    visible: !!panel && !panel.hidden,
    abierto: ia.abierto(),
    titulo: texto('ex-titulo'),
    formula: (panel ? panel.querySelectorAll('.ex-pre') : []).map((p) => p.textContent),
    texto: texto('ex-cuerpo'),
    refs: (panel ? panel.querySelectorAll('.ex-formula .ex-ref') : []).map((b) => b.textContent),
    seleccionado: $(cfg.resultado) ? $(cfg.resultado).classList.contains('ex-sel') : false,
    usados: conClase('ex-usa'),
  };

  // «ir al dato»: se desplaza al dato, lo resalta y le pone el foco; con el foco, lo que mueve.
  const botonDato = panel ? panel.querySelectorAll('.ex-ir').find((b) => b.textContent === 'ir al dato' && ventana.__explica.c[+b.getAttribute('data-i')] === cfg.dato) : null;
  r.irAlDato = { hayBoton: !!botonDato };
  clic(botonDato);
  avanzar(10);
  const fila = $(cfg.dato) ? $(cfg.dato).closest('.renglon') || $(cfg.dato).closest('tr') : null;
  r.irAlDato.desplazado = ultimoDesplazamiento();
  r.irAlDato.foco = documento.activeElement ? documento.activeElement.id : null;
  r.irAlDato.senalado = !!fila && fila.classList.contains('senalado');
  r.irAlDato.mueve = texto('eh-mueve');
  r.irAlDato.afectados = documento.querySelectorAll('.afectado').filter((e) => /^v\d+_\d+$/.test(e.id)).map((e) => e.id);
  r.irAlDato.noDependeMarcado = $(cfg.noDepende) ? $(cfg.noDepende).classList.contains('afectado') : null;
  r.irAlDato.apartadosMarcados = documento.querySelectorAll('.ap.ap-afectado').map((a) => a.getAttribute('data-a'));
  r.irAlDato.dependientes = ia.dependientes(cfg.dato);
  avanzar(2000);
  r.irAlDato.senaladoDespues = !!fila && fila.classList.contains('senalado');

  // Escribir el dato: la caja manda {f, c, v} (lo de siempre) y CadLink contesta con cadlink().
  const caja = $(cfg.dato);
  if (caja) { caja.value = cfg.valor; despachar(caja, { type: 'change', bubbles: true }); }
  r.mandado = enviados.slice();
  const antesDelCambio = texto(cfg.resultado);
  try { ventana.cadlink(valores[0] || {}); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  const res = $(cfg.resultado);
  r.cambio = {
    antes: antesDelCambio,
    despues: texto(cfg.resultado),
    destella: !!res && res.classList.contains('destello'),
    cambiado: !!res && res.classList.contains('cambiado'),
    titulo: res ? res.getAttribute('title') : null,
    destellan: conClase('destello').length,
    panelFormula: (panel ? panel.querySelectorAll('.ex-pre') : []).map((p) => p.textContent),
    panelTexto: texto('ex-cuerpo'),
    estadoTexto: texto('eh-texto'),
    sigueAfectado: !!res && res.classList.contains('afectado'),
  };
  avanzar(1600);
  r.cambio.yaNoDestella = !!res && !res.classList.contains('destello');
  r.cambio.sigueCambiado = !!res && res.classList.contains('cambiado');

  // Quitar el foco: ya no se marca nada.
  if (caja) caja.blur();
  r.sinFoco = { afectados: documento.querySelectorAll('.afectado').length, mueveOculto: !!$('eh-mueve') && $('eh-mueve').hidden };

  // La barra de estado: pulsarla lleva a la primera que no cumple (o a la que gobierna).
  documento.desplazamientos.length = 0;
  clic($('eh-ir'));
  r.barra = { desplazado: ultimoDesplazamiento() };
  const s = ia.estado();
  r.barra.malas = s.malas.map((x) => ventana.__explica.c[x[0]]);
  r.barra.gobierna = s.gob ? ventana.__explica.c[s.gob[0]] : null;
  r.barra.total = s.total;

  // La lista de revisiones: se abre, y pulsar una lleva a su renglon.
  clic($('eh-lista-b'));
  const items = documento.querySelectorAll('.eh-item');
  r.lista = { visible: !!$('eh-lista') && !$('eh-lista').hidden, items: items.map((b) => [ventana.__explica.c[+b.getAttribute('data-i')], b.textContent.replace(/\s+/g, ' ').trim()]) };
  documento.desplazamientos.length = 0;
  clic(items[items.length - 1]);
  r.lista.desplazado = ultimoDesplazamiento();
  r.lista.cerrada = !!$('eh-lista') && $('eh-lista').hidden;

  // El indice: pulsar un apartado lleva a el; al desplazarse se resalta el que se esta viendo. La barra
  // de estado es «sticky» (se queda arriba): su caja, la de arriba de la ventana.
  if ($('estado')) $('estado').getBoundingClientRect = () => ({ left: 0, top: 0, right: 760, bottom: 46, width: 760, height: 46 });
  const entradas = documento.querySelectorAll('.ap');
  documento.desplazamientos.length = 0;
  const entrada = entradas[Math.min(2, entradas.length - 1)];
  clic(entrada);
  r.indice = { pulsado: entrada ? entrada.getAttribute('data-a') : null, desplazado: ultimoDesplazamiento() };
  avanzar(200);
  r.indice.activo = (documento.querySelector('.ap.activa') || { getAttribute: () => null }).getAttribute('data-a');
  ventana.scrollTo(0, 0);
  avanzar(200);
  r.indice.activoArriba = (documento.querySelector('.ap.activa') || { getAttribute: () => null }).getAttribute('data-a');

  // Escape cierra el panel; otro cadlink() (el dato de vuelta) quita lo «cambiado» de antes.
  despachar(documento.body, { type: 'keydown', key: 'Escape', bubbles: true });
  r.cerrado = !!panel && panel.hidden;
  try { if (valores[1]) ventana.cadlink(valores[1]); } catch (e) { r.errores.push('cadlink 2: ' + e.message); }
  r.vuelta = { texto: texto(cfg.resultado), cambiados: conClase('cambiado').length, titulo: res ? res.getAttribute('title') : null };
  r.enviados = enviados;
  r.errInteractiva = errInt();
  process.stdout.write(JSON.stringify(r));
}

function escenarioEncabezados(rutaPagina, idLista, idEspejo, valor) {
  const { crear, despachar } = require('./dom.js');
  const html = fs.readFileSync(rutaPagina, 'utf8');
  const relojes = [];
  const reloj = { setTimeout: (fn) => { relojes.push(fn); return relojes.length; }, clearTimeout: () => {} };
  const { ventana, documento } = crear(html, reloj);
  const enviados = [];
  const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
  ventana.chrome = chrome;
  const contexto = vm.createContext({
    window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
    sessionStorage: ventana.sessionStorage,
  });
  const r = { errores: [] };

  for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
    try { vm.runInContext(s, contexto); } catch (e) { r.errores.push('al cargar: ' + e.message); }
  }

  const $ = (id) => documento.getElementById(id);
  const lista = $(idLista);
  const espejo = $(idEspejo);
  // Donde esta cada lista: el renglon de las listas de su encabezado y su lugar (columna) en ese renglon.
  const lugar = (el) => {
    if (!el) return null;
    const th = el.closest('th');
    const tr = th ? th.parentNode : null;
    return { th: th ? th.className : null, tr: tr ? tr.className : null, columna: tr ? tr.children.indexOf(th) : -1, title: th ? th.title : null };
  };
  r.hay = { lista: !!lista, espejo: !!espejo, lugarLista: lugar(lista), lugarEspejo: lugar(espejo) };
  r.ayudas = documento.querySelectorAll('th.con-ayuda').length;
  r.notas = documento.querySelectorAll('.ayudas-col dt').length;

  // 1) Cambiar la del espejo: manda la celda de la hoja, la misma que la de la primera tabla.
  if (espejo) { espejo.value = valor; despachar(espejo, { type: 'change' }); }
  r.trasEspejo = enviados.slice();

  // 2) CadLink calcula y manda el valor nuevo de la celda: se ponen al dia las dos.
  const antes = lista ? lista.value : null;
  try {
    ventana.cadlink({ [idLista]: { t: valor, v: valor, e: '', d: true } });
  } catch (e) { r.errores.push('cadlink: ' + e.message); }
  r.alDia = { lista: lista ? lista.value : null, espejo: espejo ? espejo.value : null, antes, calculando: espejo ? espejo.classList.contains('calculando') : null };

  // 3) Volver al valor de antes en la de la primera tabla: se manda (ya sabe que la celda cambio).
  if (lista) { lista.value = antes; despachar(lista, { type: 'change' }); }
  r.enviados = enviados;
  r.errInteractiva = (ventana.__errInteractiva || []).slice();
  process.stdout.write(JSON.stringify(r));
}

function escenarioForzar(rutaPagina, id, valor, rutaForzada, rutaPaginaForzada, rutaAutomatica) {
  const { crear, despachar } = require('./dom.js');
  const r = { errores: [], errInteractiva: [] };
  const enviados = [];

  // Una pagina en su DOM de mentira, con sus scripts corridos.
  function cargar(ruta) {
    const relojes = [];
    const reloj = { setTimeout: (fn) => { relojes.push(fn); return relojes.length; }, clearTimeout: () => {} };
    const { ventana, documento } = crear(fs.readFileSync(ruta, 'utf8'), reloj);
    const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
    ventana.chrome = chrome;
    const contexto = vm.createContext({
      window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
      sessionStorage: ventana.sessionStorage,
    });
    for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
      try { vm.runInContext(s, contexto); } catch (e) { r.errores.push('al cargar: ' + e.message); }
    }
    const $ = (x) => documento.getElementById(x);
    const p = { ventana, documento, $, caja: $(id), envoltura: $('z' + id) };
    p.marca = p.envoltura ? p.envoltura.querySelector('.fz-marca') : null;
    p.volver = p.envoltura ? p.envoltura.querySelector('.fz-volver') : null;
    p.estado = () => ({ forzada: p.envoltura ? p.envoltura.classList.contains('forzada') : null, marca: p.marca ? p.marca.textContent : null, valor: p.caja ? p.caja.value : null });
    p.panel = () => (p.$('ex-cuerpo') ? p.$('ex-cuerpo').textContent : null);
    p.cadlink = (ruta2) => { try { ventana.cadlink(JSON.parse(fs.readFileSync(ruta2, 'utf8'))); } catch (e) { r.errores.push('cadlink: ' + e.message); } };
    p.fin = () => { r.errInteractiva.push(...(ventana.__errInteractiva || [])); };
    return p;
  }

  // 1) La pagina en automatico: la marca, «¿De dónde sale?» con la formula del libro, y escribir el valor.
  const a = cargar(rutaPagina);
  r.hay = { caja: !!a.caja, envoltura: !!a.envoltura, auto: a.caja ? a.caja.dataset.auto : null, volver: !!a.volver };
  r.alAbrir = a.estado();
  if (a.marca) despachar(a.marca, { type: 'click', bubbles: true });
  r.panelAuto = a.panel();
  if (a.caja) { a.caja.value = valor; despachar(a.caja, { type: 'change', bubbles: true }); }
  r.alEscribir = enviados.slice();

  // 2) CadLink calcula y dice que quedo forzada (en la misma pagina, antes de reescribirla).
  a.cadlink(rutaForzada);
  r.forzada = a.estado();
  a.fin();

  // 3) Como cambio la firma, CadLink escribe la pagina otra vez: «¿De dónde sale?» dice la formula que era.
  const b = cargar(rutaPaginaForzada);
  r.reescrita = b.estado();
  if (b.marca) despachar(b.marca, { type: 'click', bubbles: true });
  r.panelForzada = b.panel();
  r.botonEnPanel = !!(b.$('ex-cuerpo') && b.$('ex-cuerpo').querySelector('.fz-volver'));

  // 4) «↺ automático»: manda la formula del libro; y CadLink la pone otra vez.
  const n0 = enviados.length;
  if (b.volver) despachar(b.volver, { type: 'click', bubbles: true });
  r.alVolver = enviados.slice(n0);
  b.cadlink(rutaAutomatica);
  r.automatica = b.estado();
  b.fin();
  process.stdout.write(JSON.stringify(r));
}
