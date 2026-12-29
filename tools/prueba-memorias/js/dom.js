// ============================================================================
//  UN DOM CHICO CON ARBOL, PARA PROBAR CON NODE LO INTERACTIVO DE LA PAGINA (SECCION [13])
//
//  El de pagina.js solo conoce las cajas de los datos, el recuadro del diagrama y las graficas. Lo
//  interactivo de la hoja (InteractivaHtml: «¿de donde sale?», el foco en un dato, la barra de estado,
//  el indice) busca elementos por clase, sube por sus padres, escribe innerHTML, mueve el foco y se
//  desplaza: aqui la pagina se lee entera a un arbol (elementos, atributos, textos) y se le da lo que
//  ese script usa: getElementById, querySelector(All) con selectores sencillos (etiqueta, #id, .clase,
//  [atributo] y [atributo="valor"], descendiente con espacio y hijo con >), closest, matches,
//  classList, dataset, textContent, innerHTML, eventos que suben hasta el documento (con los on…
//  del elemento), focus y blur con focusin y focusout, scrollIntoView (anota a donde) y una caja de
//  cada elemento por su orden en la pagina (para lo que se ve al desplazarse).
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';

const VACIOS = new Set(['area', 'base', 'br', 'col', 'embed', 'hr', 'img', 'input', 'link', 'meta', 'param', 'source', 'track', 'wbr']);
const CRUDOS = new Set(['script', 'style']);

function decodificar(t) {
  return t.replace(/&(#x[0-9a-fA-F]+|#\d+|amp|lt|gt|quot|apos|nbsp);/g, (m, e) => {
    if (e[0] === '#') return String.fromCodePoint(e[1] === 'x' ? parseInt(e.slice(2), 16) : parseInt(e.slice(1), 10));
    return { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: '\u00a0' }[e];
  });
}

class Clases {
  constructor(el) { this.el = el; }
  lista() { return (this.el.getAttribute('class') || '').split(/\s+/).filter(Boolean); }
  poner(l) { this.el.setAttribute('class', l.join(' ')); }
  add(...cs) { const l = this.lista(); cs.forEach((c) => { if (!l.includes(c)) l.push(c); }); this.poner(l); }
  remove(...cs) { this.poner(this.lista().filter((c) => !cs.includes(c))); }
  contains(c) { return this.lista().includes(c); }
  toggle(c, si) { const hay = this.contains(c); const quiere = si === undefined ? !hay : !!si; if (quiere) this.add(c); else this.remove(c); return quiere; }
}

class Texto {
  constructor(t, doc) { this.nodeType = 3; this.data = t; this.parentNode = null; this.ownerDocument = doc; }
  get textContent() { return this.data; }
  set textContent(t) { this.data = String(t); }
}

class Elemento {
  constructor(etiqueta, doc) {
    this.nodeType = 1;
    this.tagName = etiqueta.toUpperCase();
    this.localName = etiqueta.toLowerCase();
    this.atributos = new Map();
    this.childNodes = [];
    this.parentNode = null;
    this.ownerDocument = doc;
    this.classList = new Clases(this);
    this.style = {};
    this.escuchas = {};
    this._valor = null;
    const el = this;
    this.dataset = new Proxy({}, {
      get(_, k) { return typeof k === 'string' ? el.getAttribute('data-' + k.replace(/[A-Z]/g, (c) => '-' + c.toLowerCase())) ?? undefined : undefined; },
      set(_, k, v) { el.setAttribute('data-' + k.replace(/[A-Z]/g, (c) => '-' + c.toLowerCase()), String(v)); return true; },
      deleteProperty(_, k) { el.removeAttribute('data-' + k.replace(/[A-Z]/g, (c) => '-' + c.toLowerCase())); return true; },
      has(_, k) { return el.hasAttribute('data-' + String(k).replace(/[A-Z]/g, (c) => '-' + c.toLowerCase())); },
    });
  }

  getAttribute(n) { return this.atributos.has(n) ? this.atributos.get(n) : null; }
  setAttribute(n, v) { this.atributos.set(n, String(v)); if (n === 'id') this.ownerDocument._ids = null; }
  removeAttribute(n) { this.atributos.delete(n); if (n === 'id') this.ownerDocument._ids = null; }
  hasAttribute(n) { return this.atributos.has(n); }

  get id() { return this.getAttribute('id') || ''; }
  set id(v) { this.setAttribute('id', v); }
  get className() { return this.getAttribute('class') || ''; }
  set className(v) { this.setAttribute('class', v); }
  get title() { return this.getAttribute('title') || ''; }
  set title(v) { this.setAttribute('title', v); }
  get hidden() { return this.hasAttribute('hidden'); }
  set hidden(v) { if (v) this.setAttribute('hidden', ''); else this.removeAttribute('hidden'); }
  get disabled() { return this.hasAttribute('disabled'); }
  set disabled(v) { if (v) this.setAttribute('disabled', ''); else this.removeAttribute('disabled'); }

  get value() {
    if (this._valor !== null) return this._valor;
    if (this.localName === 'select') {
      const ops = this.querySelectorAll('option');
      const sel = ops.find((o) => o.hasAttribute('selected')) || ops[0];
      return sel ? (sel.getAttribute('value') ?? sel.textContent) : '';
    }
    return this.getAttribute('value') || '';
  }
  set value(v) { this._valor = String(v); }

  get children() { return this.childNodes.filter((n) => n.nodeType === 1); }
  get firstChild() { return this.childNodes[0] || null; }
  get nextSibling() { const p = this.parentNode; if (!p) return null; const i = p.childNodes.indexOf(this); return p.childNodes[i + 1] || null; }
  get offsetWidth() { return 0; }
  get clientWidth() { return 760; }

  get textContent() { return this.childNodes.map((n) => n.textContent).join(''); }
  set textContent(t) { this.quitarHijos(); if (String(t).length) this.agregar(new Texto(String(t), this.ownerDocument)); }
  get innerText() { return this.textContent; }
  get innerHTML() { return this._html ?? this.childNodes.map(serializar).join(''); }
  set innerHTML(h) { this.quitarHijos(); leer(String(h), this, this.ownerDocument); this._html = undefined; }

  quitarHijos() { this.childNodes.forEach((n) => { n.parentNode = null; }); this.childNodes = []; this.ownerDocument._ids = null; }
  agregar(n) { if (n.parentNode) n.parentNode.removeChild(n); n.parentNode = this; this.childNodes.push(n); this.ownerDocument._ids = null; return n; }
  appendChild(n) { return this.agregar(n); }
  insertBefore(n, ref) {
    if (!ref) return this.agregar(n);
    if (n.parentNode) n.parentNode.removeChild(n);
    const i = this.childNodes.indexOf(ref);
    n.parentNode = this;
    this.childNodes.splice(i < 0 ? this.childNodes.length : i, 0, n);
    this.ownerDocument._ids = null;
    return n;
  }
  removeChild(n) { const i = this.childNodes.indexOf(n); if (i >= 0) this.childNodes.splice(i, 1); n.parentNode = null; this.ownerDocument._ids = null; return n; }

  *descendientes() { for (const n of this.childNodes) if (n.nodeType === 1) { yield n; yield* n.descendientes(); } }
  querySelectorAll(sel) { const s = compilar(sel); const res = []; for (const e of this.descendientes()) if (s(e)) res.push(e); return res; }
  querySelector(sel) { const s = compilar(sel); for (const e of this.descendientes()) if (s(e)) return e; return null; }
  matches(sel) { return compilar(sel)(this); }
  closest(sel) { const s = compilar(sel); for (let e = this; e && e.nodeType === 1; e = e.parentNode) if (s(e)) return e; return null; }

  addEventListener(tipo, fn) { (this.escuchas[tipo] = this.escuchas[tipo] || []).push(fn); }
  removeEventListener(tipo, fn) { this.escuchas[tipo] = (this.escuchas[tipo] || []).filter((f) => f !== fn); }
  dispatchEvent(ev) { return despachar(this, ev); }
  click() { despachar(this, { type: 'click', bubbles: true }); }
  focus() { this.ownerDocument.enfocar(this); }
  blur() { if (this.ownerDocument.activeElement === this) this.ownerDocument.enfocar(null); }
  scrollIntoView(op) { this.ownerDocument.desplazarA(this, op); }

  // La caja por el orden en la pagina: cada elemento, 20 px mas abajo que el anterior.
  getBoundingClientRect() {
    const y = this.ownerDocument.orden(this) * 20 - this.ownerDocument.ventana.scrollY;
    return { left: 0, top: y, right: 760, bottom: y + 18, width: 760, height: 18 };
  }
}

function serializar(n) {
  if (n.nodeType === 3) return n.data.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const at = [...n.atributos].map(([k, v]) => ' ' + k + '="' + String(v).replace(/&/g, '&amp;').replace(/"/g, '&quot;') + '"').join('');
  if (VACIOS.has(n.localName)) return '<' + n.localName + at + '>';
  return '<' + n.localName + at + '>' + n.childNodes.map(serializar).join('') + '</' + n.localName + '>';
}

// ---- Leer el HTML a un arbol (lo que escribe GeneradorApp y lo que el script mete con innerHTML).
function leer(html, raiz, doc) {
  const pila = [raiz];
  const re = /<!--[\s\S]*?-->|<!DOCTYPE[^>]*>|<\/([a-zA-Z][\w:-]*)\s*>|<([a-zA-Z][\w:-]*)((?:\s+[^\s=>\/]+(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s>]+))?)*)\s*(\/?)>|([^<]+|<)/g;
  let m;
  while ((m = re.exec(html))) {
    const arriba = pila[pila.length - 1];
    if (m[1]) {
      const n = m[1].toLowerCase();
      for (let i = pila.length - 1; i > 0; i--) if (pila[i].localName === n) { pila.length = i; break; }
      continue;
    }
    if (m[2]) {
      const e = new Elemento(m[2], doc);
      (m[3] || '').replace(/([^\s=]+)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+)))?/g, (x, k, a, b, c) => {
        e.atributos.set(k, decodificar(a ?? b ?? c ?? ''));
        return x;
      });
      arriba.agregar(e);
      const n = e.localName;
      if (CRUDOS.has(n) && !m[4]) {
        const fin = html.toLowerCase().indexOf('</' + n, re.lastIndex);
        const hasta = fin < 0 ? html.length : fin;
        e.agregar(new Texto(html.slice(re.lastIndex, hasta), doc));
        re.lastIndex = hasta;
        continue;
      }
      if (!VACIOS.has(n) && !m[4]) pila.push(e);
      continue;
    }
    if (m[5]) arriba.agregar(new Texto(decodificar(m[5]), doc));
  }
}

// ---- Selectores sencillos: «a.b#c[d="e"] > f g», y varios separados por coma.
function compilar(sel) {
  const partes = sel.split(',').map((s) => s.trim()).filter(Boolean).map(compilarUno);
  return (e) => partes.some((p) => p(e));
}

function compilarUno(sel) {
  const pasos = [];
  const re = /\s*(>)?\s*([^\s>]+)/g;
  let m;
  while ((m = re.exec(sel))) pasos.push({ hijo: !!m[1], prueba: compuesto(m[2]) });
  return (e) => {
    const ir = (el, k) => {
      if (!pasos[k].prueba(el)) return false;
      if (k === 0) return true;
      if (pasos[k].hijo) { const p = el.parentNode; return !!p && p.nodeType === 1 && ir(p, k - 1); }
      for (let p = el.parentNode; p && p.nodeType === 1; p = p.parentNode) if (ir(p, k - 1)) return true;
      return false;
    };
    return ir(e, pasos.length - 1);
  };
}

function compuesto(s) {
  const pruebas = [];
  const re = /([a-zA-Z][\w-]*)|#([\w-]+)|\.([\w-]+)|\[([\w-]+)(?:(\^?=)"([^"]*)")?\]|(\*)/g;
  let m;
  while ((m = re.exec(s))) {
    if (m[1]) { const t = m[1].toLowerCase(); pruebas.push((e) => e.localName === t); }
    else if (m[2]) { const id = m[2]; pruebas.push((e) => e.getAttribute('id') === id); }
    else if (m[3]) { const c = m[3]; pruebas.push((e) => e.classList.contains(c)); }
    else if (m[4]) {
      const k = m[4]; const op = m[5]; const v = m[6];
      pruebas.push((e) => e.hasAttribute(k) && (!op || (op === '=' ? e.getAttribute(k) === v : e.getAttribute(k).startsWith(v))));
    }
  }
  return (e) => e.nodeType === 1 && pruebas.every((p) => p(e));
}

// ---- Eventos: suben por los padres hasta el documento (y la ventana); los on… del elemento tambien.
function despachar(destino, ev) {
  const e = Object.assign({ bubbles: false, defaultPrevented: false }, ev);
  e.target = destino;
  e.preventDefault = () => { e.defaultPrevented = true; };
  e.stopPropagation = () => { e.parar = true; };
  const camino = [];
  for (let n = destino; n; n = n.parentNode) camino.push(n);
  const doc = destino.ownerDocument || destino;
  if (!camino.includes(doc)) camino.push(doc);
  camino.push(doc.ventana);
  for (const n of camino) {
    e.currentTarget = n;
    (n.escuchas && n.escuchas[e.type] || []).slice().forEach((fn) => fn.call(n, e));
    if (n === destino && typeof n['on' + e.type] === 'function') n['on' + e.type](e);
    if (!e.bubbles || e.parar) break;
  }
  return !e.defaultPrevented;
}

class Documento {
  constructor(html, ventana) {
    this.nodeType = 9;
    this.ventana = ventana;
    this.escuchas = {};
    this.activeElement = null;
    this.desplazamientos = [];
    this.raiz = new Elemento('html', this);
    this.raiz.parentNode = this;
    const cuerpo = html.replace(/^[\s\S]*?<html[^>]*>/i, '').replace(/<\/html>\s*$/i, '');
    leer(cuerpo, this.raiz, this);
    this.documentElement = this.raiz;
    this.body = this.raiz.querySelector('body') || this.raiz;
    this.head = this.raiz.querySelector('head') || this.raiz;
    this._ids = null;
  }

  get textContent() { return this.raiz.textContent; }
  ids() {
    if (!this._ids) { this._ids = new Map(); for (const e of this.raiz.descendientes()) { const id = e.getAttribute('id'); if (id && !this._ids.has(id)) this._ids.set(id, e); } }
    return this._ids;
  }
  getElementById(id) { const e = this.ids().get(id); return e && conectado(e, this) ? e : null; }
  querySelector(s) { return this.raiz.matches(s) ? this.raiz : this.raiz.querySelector(s); }
  querySelectorAll(s) { return this.raiz.querySelectorAll(s); }
  createElement(t) { return new Elemento(t, this); }
  createTextNode(t) { return new Texto(t, this); }
  addEventListener(tipo, fn) { (this.escuchas[tipo] = this.escuchas[tipo] || []).push(fn); }
  removeEventListener(tipo, fn) { this.escuchas[tipo] = (this.escuchas[tipo] || []).filter((f) => f !== fn); }

  // El orden de un elemento en la pagina (para su caja).
  orden(el) {
    if (!this._orden || this._ordenVersion !== this._ids) {
      this._orden = new Map(); let k = 0;
      for (const e of this.raiz.descendientes()) this._orden.set(e, k++);
      this._ordenVersion = this.ids();
    }
    return this._orden.get(el) ?? 0;
  }

  enfocar(el) {
    const antes = this.activeElement;
    if (antes === el) return;
    if (antes) { this.activeElement = null; despachar(antes, { type: 'blur' }); despachar(antes, { type: 'focusout', bubbles: true }); }
    this.activeElement = el;
    if (el) { despachar(el, { type: 'focus' }); despachar(el, { type: 'focusin', bubbles: true }); }
  }

  desplazarA(el, op) {
    const arriba = this.orden(el) * 20;
    this.desplazamientos.push({ id: el.getAttribute('id') || '', clase: el.getAttribute('class') || '', bloque: op && op.block || '' });
    this.ventana.scrollTo(0, Math.max(0, arriba - 96));
  }
}

function conectado(e, doc) {
  for (let n = e; n; n = n.parentNode) if (n === doc) return true;
  return false;
}

/** La ventana y el documento de una pagina; «reloj» da setTimeout y clearTimeout. */
function crear(html, reloj) {
  const almacen = new Map();
  const ventana = {
    scrollY: 0,
    scrollX: 0,
    escuchas: {},
    addEventListener(tipo, fn) { (this.escuchas[tipo] = this.escuchas[tipo] || []).push(fn); },
    removeEventListener(tipo, fn) { this.escuchas[tipo] = (this.escuchas[tipo] || []).filter((f) => f !== fn); },
    scrollTo(x, y) { this.scrollX = x || 0; this.scrollY = y || 0; (this.escuchas.scroll || []).forEach((fn) => fn({ type: 'scroll' })); },
    sessionStorage: {
      getItem: (k) => (almacen.has(k) ? almacen.get(k) : null),
      setItem: (k, v) => almacen.set(k, String(v)),
      removeItem: (k) => almacen.delete(k),
      clear: () => almacen.clear(),
    },
    devicePixelRatio: 1,
    setTimeout: reloj.setTimeout,
    clearTimeout: reloj.clearTimeout,
  };
  const documento = new Documento(html, ventana);
  ventana.document = documento;
  return { ventana, documento };
}

module.exports = { crear, despachar };
