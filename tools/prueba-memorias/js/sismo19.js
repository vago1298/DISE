// ============================================================================
//  RONDA 19 DEL SISMO EN LA PAGINA DE ESPECTRO (ER), PROBADO CON NODE (SECCION [31] DE tools/prueba-memorias)
//
//    node sismo19.js TERRENO.html TERRENO.json ESPECTRO.html ESPECTRO.json EPR.html
//
//  TERRENO.html: la pagina de ER con PRODISIS de Oaxaca (terreno I); TERRENO.json: lo que le manda CadLink despues de escribir C6 = II.
//  Se pulsa II en la ficha (manda {f: 6, c: 3, v: "II"} y queda pulsado al momento), III mientras espera (no manda y lo dice), se aplica
//  la respuesta (II pulsado, la lista en II, FSit nuevo); en otra pagina, la lista de «Sitio y suelo» (III) y un error de CadLink.
//  ESPECTRO.html y .json: el boton de arriba «Espectro para ETABS y para la revisión del cortante basal» (ER → EPR) y su respuesta;
//  EPR.html: el mismo boton en EPR. Escribe un JSON con lo que paso; lo revisa SismoRonda19.cs.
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
  const $ = (id) => documento.getElementById(id);
  return { ventana, documento, enviados, errores, correrHasta, $ };
}

const clic = (el) => { if (el) despachar(el, { type: 'click', bubbles: true }); return !!el; };
const r = { errores: [] };
const [, , terrenoHtml, terrenoJson, espectroHtml, espectroJson, eprHtml] = process.argv;

const chips = (P) => P.documento.querySelectorAll('button.sz-terreno').map((b) => b.getAttribute('data-v') + ':' + b.getAttribute('aria-pressed')).join(',');
const chip = (P, v) => P.documento.querySelectorAll('button.sz-terreno').find((b) => b.getAttribute('data-v') === v);
const ecs = (P) => P.documento.querySelectorAll('button.sz-ec').map((b) => b.getAttribute('data-v') + ':' + b.getAttribute('aria-pressed')).join(',');
const ec = (P, v) => P.documento.querySelectorAll('button.sz-ec').find((b) => b.getAttribute('data-v') === v);
const texto = (P, sel) => { const x = P.documento.querySelectorAll(sel)[0]; return x ? x.textContent : ''; };
const aplicar = (P, ruta) => { try { P.ventana.cadlink(JSON.parse(fs.readFileSync(ruta, 'utf8'))); } catch (e) { r.errores.push('cadlink: ' + e.message); } };

// ---------------------------------------------------------------- el terreno
{
  const P = cargar(terrenoHtml);
  r.errores.push(...P.errores);
  r.chipsAntes = chips(P);
  clic(chip(P, 'II'));
  r.chip = P.enviados.slice();
  r.chipsAlPulsar = chips(P);
  P.enviados.length = 0;
  clic(chip(P, 'III'));
  r.ocupado = P.enviados.slice();
  r.avisoOcupado = texto(P, '#sz-ficha .sz-aviso');
  aplicar(P, terrenoJson);
  r.chipsDespues = chips(P);
  r.listaDespues = P.$('v6_3') ? P.$('v6_3').value : null;
  r.r16Despues = P.$('v16_18') ? P.$('v16_18').textContent : null;
}
{
  const Q = cargar(terrenoHtml);
  r.errores.push(...Q.errores);
  const s = Q.$('v6_3');
  if (s) { s.value = 'III'; despachar(s, { type: 'change', bubbles: true }); }
  r.lista = Q.enviados.slice();
}
{
  const R = cargar(terrenoHtml);
  r.errores.push(...R.errores);
  clic(chip(R, 'II'));
  R.ventana.__sismo.api.respuesta({ ok: false, error: 'El tipo de terreno es I, II o III (tabla 1.9 del MDOC).', prodisis: false, ec: false });
  r.errorTerreno = texto(R, '#sz-ficha .sz-aviso');
  r.chipsError = chips(R);
}

// ---------------------------------------------------------------- el espectro para ETABS y el cortante basal
{
  const P = cargar(espectroHtml);
  r.errores.push(...P.errores);
  r.ecTexto = texto(P, '#sz-espectro .sz-ec-t');
  r.ecAntes = ecs(P);
  const primero = P.documento.querySelectorAll('#sismo > div')[0];
  r.ecPrimero = !!primero && primero.getAttribute('id') === 'sz-espectro';
  clic(ec(P, 'EPR'));
  r.ec = P.enviados.slice();
  r.ecAlPulsar = ecs(P);
  aplicar(P, espectroJson);
  r.ecDespues = ecs(P);
  r.ecNota = texto(P, '#sz-espectro .sz-ec-n');
  P.enviados.length = 0;
  clic(ec(P, 'EPR'));
  r.ecIgual = P.enviados.slice();
  clic(ec(P, 'ER'));
  P.ventana.__sismo.api.respuesta({ ok: false, error: 'Este libro no tiene la celda «¿ESPECTRO?» de CORTANTE BASAL X.', prodisis: false, ec: true });
  r.ecError = texto(P, '#sz-espectro .sz-aviso');
  r.ecTrasError = ecs(P);
}
{
  const E = cargar(eprHtml);
  r.errores.push(...E.errores);
  r.eprAntes = ecs(E);
  clic(ec(E, 'EPR'));
  r.eprEc = E.enviados.slice();
}

process.stdout.write(JSON.stringify(r));
