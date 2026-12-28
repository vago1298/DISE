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
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');

const conLigados = process.argv[2] === '--ligados';
const [rutaPagina, ...rutasValores] = process.argv.slice(conLigados ? 3 : 2);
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
const ventana = { chrome, addEventListener() {} };
const documento = {
  getElementById: (id) => porId.get(id) || null,
  querySelectorAll: (sel) => (sel === '.dato' ? datos : sel === '.dato.calculando' ? datos.filter((d) => d.classList.contains('calculando')) : []),
  activeElement: null,
};
const contexto = vm.createContext({ window: ventana, document: documento, chrome, setTimeout: ponerReloj, clearTimeout: quitarReloj, console });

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
} else {
  escenarioDelDiagrama();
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
