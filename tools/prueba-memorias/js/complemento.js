// ============================================================================
//  EL COMPLEMENTO DE UBICACION EN LA VISTA DE ESPECTRO (ER), PROBADO CON NODE (SECCION [29] DE tools/prueba-memorias)
//
//  Carga las paginas de ESPECTRO (ER) que escribe GeneradorApp.Html y corre sus scripts en el DOM de dom.js, como
//  js/prodisis.js:
//
//    - sin complemento (E.pr.ub = null): nada de el en el recuadro de la respuesta en roca;
//    - con el complemento sin abrir: longitud, latitud, contraseña y «Calcular con <Nombre>»; pulsar manda
//      {ubicacion: {lon, lat, contrasena}} una sola vez, vacia el campo de la contraseña y la lista de lo enviado
//      de la pagina (S.enviados) la guarda oculta; mientras calcula, «Calculando…»;
//    - con el estado que manda CadLink (abierto, «Calculado con…»): sin campo de contraseña, el mensaje y la nota;
//      Enter en la latitud calcula otra vez (sin contraseña).
//
//      node complemento.js SIN.html CON.html VALORES_ABIERTO.json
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
const r = { errores: [] };

// Sin complemento.
const P0 = cargar(process.argv[2]);
r.errores.push(...P0.errores);
const caja0 = P0.documento.getElementById('sz-prodisis');
r.sinCaja = !!caja0;
r.sinUb = !P0.documento.getElementById('sz-ub') && !P0.documento.getElementById('sz-ub-pw');
r.sinBoton = !P0.documento.getElementById('sz-ub-ir');

// Con el complemento, sin abrir.
const P = cargar(process.argv[3]);
r.errores.push(...P.errores);
const { ventana: w, documento: d, enviados } = P;
const $ = (id) => d.getElementById(id);
r.campos = ['sz-ub-lon', 'sz-ub-lat', 'sz-ub-pw'].filter((id) => !!$(id));
r.tipo = $('sz-ub-pw') ? $('sz-ub-pw').getAttribute('type') : null;
r.autocompletar = $('sz-ub-pw') ? $('sz-ub-pw').getAttribute('autocomplete') : null;
r.boton = $('sz-ub-ir') ? $('sz-ub-ir').textContent : null;
if ($('sz-ub-lon')) { $('sz-ub-lon').value = '-96.7242'; despachar($('sz-ub-lon'), { type: 'input', bubbles: true }); }
if ($('sz-ub-lat')) { $('sz-ub-lat').value = '17.0646'; despachar($('sz-ub-lat'), { type: 'input', bubbles: true }); }
if ($('sz-ub-pw')) $('sz-ub-pw').value = 'clave de prueba';
enviados.length = 0;
const lista = (w.__sismo && w.__sismo.enviados) || [];
lista.length = 0;
const pw = $('sz-ub-pw');
clic($('sz-ub-ir'));
r.mandado = enviados.slice();
r.pwDespues = pw ? pw.value : null;
r.listaDeLaPagina = JSON.parse(JSON.stringify(lista));
r.paginaTraeLaClave = d.querySelectorAll('input').map((x) => x.value === 'clave de prueba');
r.calculando = $('sz-ub-ir') ? $('sz-ub-ir').textContent : null;
r.deshabilitado = $('sz-ub-ir') ? $('sz-ub-ir').hasAttribute('disabled') : null;
clic($('sz-ub-ir'));
r.mandadosAlRepetir = enviados.length;

// CadLink contesta: abierto y «Calculado con…».
const valores = JSON.parse(fs.readFileSync(process.argv[4], 'utf8'));
try { w.cadlink(valores); } catch (e) { r.errores.push('cadlink: ' + e.message); }
r.trasPw = !!$('sz-ub-pw');
r.trasBien = $('sz-ub-msg') ? $('sz-ub-msg').textContent : null;
r.trasLon = $('sz-ub-lon') ? $('sz-ub-lon').value : null;
r.trasA0r = $('sz-a0r') ? $('sz-a0r').value : null;
const notas = $('sz-prodisis') ? $('sz-prodisis').querySelectorAll('.sz-nota') : [];
r.trasNota = notas.length ? notas[0].textContent : null;
r.trasBoton = $('sz-ub-ir') ? $('sz-ub-ir').textContent : null;
enviados.length = 0;
if ($('sz-ub-lat')) despachar($('sz-ub-lat'), { type: 'keydown', key: 'Enter', bubbles: true });
r.conEnter = enviados.slice();

process.stdout.write(JSON.stringify(r));
