// ============================================================================
//  LOS DATOS QUE SALEN DOS VECES EN ESPECTRO (ER) Y (EPR) SIGUEN IGUALES, PROBADO CON NODE (SECCION [31.4] DE tools/prueba-memorias)
//
//    node sismo21.js PAGINA.html PASOS.json
//
//  PAGINA.html: la pagina como la escribe CadLink. PASOS.json: [{a, id, v, p}]: lo que hace el usuario (a: «chip» un boton del tipo de
//  terreno de la ficha, «zona» uno de la leyenda del mapa, «lista» escoger en una lista de los apartados, «caja» escribir en una caja y
//  Enter, «mapa» pulsar una zona en el mapa, que no toma el foco) y p, el archivo con lo que CadLink le contesta a la pagina abierta (GeneradorApp.Valores, como PintarAppAsync con la misma
//  firma). Como en el navegador: lo que se pulsa o se escoge toma el foco y se queda con el; una lista a la que se le pone un valor que
//  no es de sus opciones queda en blanco (Chromium). Escribe un JSON con lo que se mando y lo que se ve en cada lugar despues de cada
//  respuesta; lo revisa SismoSincronia.cs.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');
const { crear, despachar } = require('./dom.js');

const [, , paginaHtml, pasosJson] = process.argv;
const html = fs.readFileSync(paginaHtml, 'utf8');
const pendientes = [];
const reloj = { setTimeout: (fn, ms) => { pendientes.push({ fn, ms }); return pendientes.length; }, clearTimeout: () => {} };
const { ventana, documento } = crear(html, reloj);
const enviados = [];
const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
ventana.chrome = chrome;
const ctx = vm.createContext({ window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout, sessionStorage: ventana.sessionStorage });
const r = { errores: [], pasos: [] };
for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
  try { vm.runInContext(s, ctx); } catch (e) { r.errores.push('al cargar: ' + e.message); }
}
(ventana.escuchas.load || []).forEach((fn) => { try { fn({ type: 'load' }); } catch (e) { r.errores.push('load: ' + e.message); } });
const $ = (id) => documento.getElementById(id);

// El valor de una lista como en Chromium: el de una de sus opciones, o '' si se le puso uno que no tiene.
function valor(el) {
  if (!el) return null;
  if (el.localName !== 'select') return el.value;
  const ops = el.querySelectorAll('option').map((o) => o.getAttribute('value') ?? o.textContent);
  return ops.includes(el.value) ? el.value : '';
}
const pulsado = (sel) => documento.querySelectorAll(sel).filter((b) => b.getAttribute('aria-pressed') === 'true').map((b) => b.getAttribute('data-v') || b.getAttribute('data-z')).join(',');
const texto = (el) => (el ? el.textContent.replace(/\s+/g, ' ').trim() : '');

function estado() {
  const ficha = $('sz-ficha');
  const zonaFicha = ficha ? ficha.querySelectorAll('.sz-p b')[0] : null;
  const rr = $('sz-rr');
  const celdas = {};
  documento.querySelectorAll('.dato').forEach((x) => { celdas[x.getAttribute('id')] = valor(x); });
  return {
    chips: pulsado('button.sz-terreno'),
    leyenda: pulsado('button.sz-zona'),
    zonaFicha: texto(zonaFicha),
    a0rFicha: $('sz-a0r') ? $('sz-a0r').value : texto(ficha ? ficha.querySelectorAll('.sz-p b')[1] : null),
    rr: texto(rr),
    rrTr: $('sz-rr-tr') ? $('sz-rr-tr').value : null,
    celdas,
    foco: documento.activeElement ? documento.activeElement.getAttribute('id') || documento.activeElement.className : null,
  };
}

r.inicio = estado();
for (const paso of JSON.parse(fs.readFileSync(pasosJson, 'utf8'))) {
  enviados.length = 0;
  try {
    if (paso.a === 'chip' || paso.a === 'zona') {
      const b = documento.querySelectorAll(paso.a === 'chip' ? 'button.sz-terreno' : 'button.sz-zona').find((x) => (x.getAttribute('data-v') || x.getAttribute('data-z')) === paso.v);
      if (!b) throw new Error('no está el botón ' + paso.v);
      b.focus();
      despachar(b, { type: 'click', bubbles: true });
    } else if (paso.a === 'mapa') {
      // Un punto del mapa (SVG): no toma el foco; lo que tenia el foco (la lista que se acaba de escoger) se queda con el.
      if (!ventana.__sismo.api.elegirZona(paso.v)) throw new Error('el mapa no mandó la zona ' + paso.v);
    } else {
      const x = $(paso.id);
      if (!x) throw new Error('no está ' + paso.id);
      x.focus();
      x.value = paso.v;
      if (paso.a === 'lista') despachar(x, { type: 'change', bubbles: true });
      else despachar(x, { type: 'keydown', key: 'Enter', bubbles: true, preventDefault() {} });
    }
  } catch (e) { r.errores.push(paso.a + ' ' + paso.v + ': ' + e.message); }
  const mando = enviados.slice();
  // «tarde»: CadLink contesta despues de los 4 s que espera el recuadro (la primera vez hace la copia del libro).
  if (paso.tarde) { const ya = pendientes.splice(0); ya.forEach((x) => { try { x.fn(); } catch (e) { r.errores.push('reloj: ' + e.message); } }); }
  const alPulsar = estado();
  try { ventana.cadlink(JSON.parse(fs.readFileSync(paso.p, 'utf8'))); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  r.pasos.push({ a: paso.a, v: paso.v, mando, alPulsar, despues: estado() });
}

process.stdout.write(JSON.stringify(r));
