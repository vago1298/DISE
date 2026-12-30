// ============================================================================
//  LA RESPUESTA EN ROCA DE PRODISIS EN LA VISTA DE ESPECTRO (ER), PROBADA CON NODE (SECCION [28] DE tools/prueba-memorias)
//
//  Carga la pagina de ESPECTRO (ER) que escribe GeneradorApp.Html y corre sus scripts en el DOM de dom.js, como
//  js/sismo.js, y hace lo que haria el usuario:
//
//    - el recuadro «Respuesta en roca de PRODISIS 4» con sus cajas (a0r, c, Tr, v, d), la tabla CadLink / la hoja /
//      diferencia y el control «FRes y FSit: como PRODISIS / como la tabla de la hoja»;
//    - escribir la c manda {f: 0, c: 1, v} (un dato de CadLink, sin celda); la a0r manda V8 ({f: 8, c: 22});
//    - el «?» de FRes abre su «¿de dónde sale?» y lo cierra;
//    - con el estado que manda CadLink (con la c capturada y «como PRODISIS»), el control queda en «como PRODISIS» y
//      el aviso dice que FSit y FRes estan puestos;
//    - «como la tabla de la hoja» manda {f: 0, c: 4, v: "tabla"}.
//
//      node prodisis.js ER.html VALORES_CON_PRODISIS.json
//
//  Escribe un JSON con lo que paso; la prueba de C# lo revisa.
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
r.errores = P.errores.slice();
const caja = $('sz-prodisis');
r.caja = !!caja;

if (caja) {
  r.titulo = (caja.querySelectorAll('h4')[0] || { textContent: '' }).textContent;
  r.cajas = ['sz-a0r', 'sz-pr-c', 'sz-pr-tr', 'sz-pr-v', 'sz-pr-d'].filter((id) => !!$(id));
  r.filas = caja.querySelectorAll('tr').filter((x) => x.getAttribute('data-k')).map((x) => x.getAttribute('data-k'));
  const boton = (m) => caja.querySelectorAll('button.sz-m').find((x) => x.getAttribute('data-m') === m);
  r.prodisisDeshabilitado = boton('prodisis') ? boton('prodisis').hasAttribute('disabled') : null;
  r.tablaOprimida = boton('tabla') ? boton('tabla').getAttribute('aria-pressed') : null;
  r.falta = caja.querySelectorAll('.sz-aviso').map((x) => x.textContent).join(' ');
  r.nota = (caja.querySelectorAll('.sz-nota')[0] || { textContent: '' }).textContent;
  r.fichaA0r = $('sz-ficha') ? $('sz-ficha').querySelectorAll('input').length : -1;

  // La c: un dato de CadLink (renglon 0, columna 1).
  enviados.length = 0;
  const c = $('sz-pr-c');
  if (c) { c.value = '614.91'; despachar(c, { type: 'keydown', key: 'Enter', bubbles: true }); }
  r.alEscribirC = enviados.slice();
  P.correrHasta(5000);

  // La a0r: su celda V8.
  enviados.length = 0;
  const a = $('sz-a0r');
  if (a) { a.value = '220.59'; despachar(a, { type: 'keydown', key: 'Enter', bubbles: true }); }
  r.alEscribirA0r = enviados.slice();
  P.correrHasta(5000);

  // CadLink contesta: la c capturada y «como PRODISIS».
  const valores = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'));
  try { w.cadlink(valores); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  const caja2 = $('sz-prodisis');
  const boton2 = (m) => caja2.querySelectorAll('button.sz-m').find((x) => x.getAttribute('data-m') === m);
  r.trasCadLink = {
    prodisis: boton2('prodisis') ? boton2('prodisis').getAttribute('aria-pressed') : null,
    bien: caja2.querySelectorAll('.sz-bien').map((x) => x.textContent).join(' '),
    c: $('sz-pr-c') ? $('sz-pr-c').value : null,
    celdas: caja2.querySelectorAll('td').map((x) => x.textContent),
  };

  // El «?» de FRes.
  clic(caja2.querySelectorAll('button.sz-dds').find((x) => x.getAttribute('data-k') === 'fres'));
  r.abierto = $('sz-prodisis').querySelectorAll('tr.sz-ddt').map((x) => x.textContent).join(' ');
  clic($('sz-prodisis').querySelectorAll('button.sz-dds').find((x) => x.getAttribute('data-k') === 'fres'));
  r.cerrado = $('sz-prodisis').querySelectorAll('tr.sz-ddt').length;

  // «como la tabla de la hoja».
  enviados.length = 0;
  clic($('sz-prodisis').querySelectorAll('button.sz-m').find((x) => x.getAttribute('data-m') === 'tabla'));
  r.alTabla = enviados.slice();
}

process.stdout.write(JSON.stringify(r));
