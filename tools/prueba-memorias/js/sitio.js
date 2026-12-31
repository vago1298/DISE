// ============================================================================
//  «CALCULAR CON PRODISIS» EN LA VISTA DE ESPECTRO (ER), PROBADO CON NODE (SECCION [29] DE tools/prueba-memorias)
//
//  Carga las paginas de ESPECTRO (ER) que escribe GeneradorApp.Html y corre sus scripts en el DOM de dom.js, como
//  js/prodisis.js, y hace lo que haria el usuario:
//
//    node sitio.js antes ER.html CASOS.json
//      el mapa se ve, sin cortante basal ni contraseña; escribir la longitud y la latitud marca el punto y acerca el
//      mapa; los avisos de la pagina (sin signo, vacia, mal escrita, fuera de la malla) sin mandar nada; la revision
//      de los CASOS (para compararla con la de CadLink); pulsar «Calcular con PRODISIS» manda un solo dato
//      {f: 0, c: 8, v: "lon;lat"} (y no dos veces); Enter tambien; pulsar el mapa toma el punto.
//    node sitio.js despues ER.html VALORES.json ER_CALCULADA.html
//      con lo que manda CadLink despues de calcular: el mensaje, las cajas, la nota, «El sitio» abajo del mapa (con la
//      zona D ya en la hoja: sin «Usar D», ronda 18) y la ficha que dice que coincide; la pagina que se abre ya calculada
//      marca el sitio sin escribir nada.
//    node sitio.js manual ER_MANUAL.html
//      con ConProdisis = false: sin boton; la longitud y la latitud se guardan cada una en su dato.
//
//  Escribe un JSON con lo que paso; la prueba de C# (ProdisisEnLaHoja.cs) lo revisa.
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
  // El ancho del mapa entero (como el script: el marco en centesimas de grado por cos 23.5°).
  const marco = ventana.__sismo && ventana.__sismo.m ? ventana.__sismo.m.marco : [0, 0, 1, 1];
  const anchoDelPais = (marco[2] - marco[0]) * 100 * Math.cos(23.5 * Math.PI / 180);
  const acercado = () => { try { return ventana.__sismo.api.vista().w < anchoDelPais * 0.9; } catch (e) { return false; } };
  const marcado = () => ($('sz-marca') ? $('sz-marca').innerHTML.indexOf('<circle') >= 0 : false);
  return { ventana, documento, enviados, errores, correrHasta, $, acercado, marcado };
}

const clic = (el) => { if (el) despachar(el, { type: 'click', bubbles: true }); return !!el; };
const escribirEn = (P, id, valor) => { const a = P.$(id); if (!a) return false; a.value = valor; despachar(a, { type: 'input', bubbles: true }); return true; };
const r = { errores: [] };
const modo = process.argv[2];

if (modo === 'antes') {
  const P = cargar(process.argv[3]);
  const { documento: d, enviados, $ } = P;
  r.errores.push(...P.errores);
  const caja = d.querySelectorAll('.sz-mapa-caja')[0];
  r.mapaVisible = !!caja && !caja.hasAttribute('hidden');
  r.cortante = !!$('sz-cortante') || d.querySelectorAll('.sz-cort').length > 0;
  r.contrasena = d.querySelectorAll('input').filter((x) => x.getAttribute('type') === 'password').length;
  r.campos = ['sz-si-lon', 'sz-si-lat', 'sz-ub-pw', 'sz-ub-lon'].filter((id) => !!$(id));
  r.boton = $('sz-si-ir') ? $('sz-si-ir').textContent : null;

  // Escribir el sitio: se marca y se acerca.
  r.acercadoAntes = P.acercado();
  escribirEn(P, 'sz-si-lon', '-96.7242');
  escribirEn(P, 'sz-si-lat', '17.0646');
  P.correrHasta(1000);
  r.marca = P.marcado();
  r.acercado = !r.acercadoAntes && P.acercado();
  r.sitio = $('sz-sitio-txt') ? $('sz-sitio-txt').textContent : null;
  r.ficha = $('sz-ficha') ? $('sz-ficha').querySelectorAll('.sz-bien, .sz-aviso').map((x) => x.textContent).join(' | ') : null;

  // La revision de la pagina con los casos de la prueba de C#.
  const casos = JSON.parse(fs.readFileSync(process.argv[4], 'utf8'));
  r.casos = casos.map((c) => P.ventana.__sismo.api.revisarSitio(c[0], c[1]));

  // Los avisos: no se manda nada.
  enviados.length = 0;
  const malos = [['96.7242', '17.0646', '¿Es −96.7242?'], ['', '17.0646', 'Escribe la longitud'], ["96° 43'", '17', 'no es un número'], ['-60', '17', 'fuera de la malla']];
  const textos = [];
  r.avisos = malos.map((m) => {
    escribirEn(P, 'sz-si-lon', m[0]);
    escribirEn(P, 'sz-si-lat', m[1]);
    clic($('sz-si-ir'));
    const t = $('sz-si-msg') ? $('sz-si-msg').textContent : '';
    textos.push(t);
    return t.indexOf(m[2]) >= 0 ? m[2] : t;
  });
  r.avisosTexto = textos.join(' | ');
  r.mandadosConError = enviados.length;

  // El bueno: un solo dato.
  escribirEn(P, 'sz-si-lon', '-96.7242');
  escribirEn(P, 'sz-si-lat', '17.0646');
  r.avisoBorrado = !$('sz-si-msg');
  enviados.length = 0;
  clic($('sz-si-ir'));
  r.mandado = enviados.slice();
  r.mandadoBien = enviados[0] || null;
  r.calculando = $('sz-si-ir') ? $('sz-si-ir').textContent : null;
  clic($('sz-si-ir'));
  r.alRepetir = enviados.length;

  // CadLink no contesto (aqui no hay CadLink): a los 4 s todavia espera (PRODISIS tarda la primera vez); a los 90 s se libera y lo dice.
  P.correrHasta(5000);
  r.aLos5 = $('sz-si-ir') ? $('sz-si-ir').textContent : null;
  P.correrHasta(86000);
  r.liberado = $('sz-si-ir') ? $('sz-si-ir').textContent : null;
  r.sinRespuesta = $('sz-si-msg') ? $('sz-si-msg').textContent : null;
  enviados.length = 0;
  $('sz-si-lon').value = '−96.7242';
  $('sz-si-lat').value = '17,0646';
  despachar($('sz-si-lat'), { type: 'keydown', key: 'Enter', bubbles: true });
  r.conEnter = enviados.slice();

  // CadLink contesta que no pudo (MainWindow.Hojas.cs, AvisarALaPagina): el porque sale abajo del boton.
  P.ventana.__sismo.api.respuesta({ ok: false, error: 'El libro está abierto en Excel: ciérralo.', prodisis: true });
  r.conError = { boton: $('sz-si-ir') ? $('sz-si-ir').textContent : null, msg: $('sz-si-msg') ? $('sz-si-msg').textContent : null };
  P.correrHasta(91000);

  // Pulsar el mapa toma el punto (y no escribe la zona).
  enviados.length = 0;
  const p = P.ventana.__sismo.api.pulsar(-97, 18);
  r.pulsado = { lon: $('sz-si-lon') ? $('sz-si-lon').value : null, lat: $('sz-si-lat') ? $('sz-si-lat').value : null, mandados: enviados.length };
  r.pulsadoDa = p;

  // Por municipio, como PRODISIS: el estado llena los municipios; el municipio pone sus coordenadas; el boton las manda.
  const se = $('sz-mu-e'), sm = $('sz-mu-m');
  r.municipio = { hay: !!se && !!sm, estados: se ? se.querySelectorAll('option').length - 1 : 0, sinEstado: sm ? sm.disabled : null };
  if (se && sm) {
    const oax = se.querySelectorAll('option').find((o) => o.textContent === 'Oaxaca');
    se.value = oax ? oax.getAttribute('value') : '-1';
    despachar(se, { type: 'change', bubbles: true });
    const sm2 = $('sz-mu-m');
    const ops = sm2.querySelectorAll('option');
    r.municipio.oaxaca = ops.length - 1;
    const odj = ops.find((o) => o.textContent === 'Oaxaca De Juárez');
    sm2.value = odj ? odj.getAttribute('value') : '-1';
    despachar(sm2, { type: 'change', bubbles: true });
    r.municipio.lon = $('sz-si-lon').value;
    r.municipio.lat = $('sz-si-lat').value;
    r.municipio.marca = P.marcado();
    enviados.length = 0;
    clic($('sz-si-ir'));
    r.municipio.mandado = enviados.slice();
  }
} else if (modo === 'despues') {
  const P = cargar(process.argv[3]);
  const { enviados, $ } = P;
  r.errores.push(...P.errores);
  escribirEn(P, 'sz-si-lon', '-96.7242');
  escribirEn(P, 'sz-si-lat', '17.0646');
  clic($('sz-si-ir'));
  const valores = JSON.parse(fs.readFileSync(process.argv[4], 'utf8'));
  try { P.ventana.cadlink(valores); } catch (e) { r.errores.push('cadlink: ' + e.message); }
  r.bien = $('sz-si-msg') ? $('sz-si-msg').textContent : null;
  r.claseDelMensaje = $('sz-si-msg') ? $('sz-si-msg').getAttribute('class') : null;
  r.cajas = ['sz-si-lon', 'sz-si-lat', 'sz-a0r', 'sz-pr-c', 'sz-pr-tr', 'sz-pr-v', 'sz-pr-d'].map((id) => ($(id) ? $(id).value : null));
  const notas = $('sz-prodisis') ? $('sz-prodisis').querySelectorAll('.sz-nota') : [];
  r.nota = notas.length ? notas[0].textContent : null;
  r.boton = $('sz-si-ir') ? $('sz-si-ir').textContent : null;
  r.sitio = $('sz-sitio-txt') ? $('sz-sitio-txt').textContent : null;
  r.ficha = $('sz-ficha') ? $('sz-ficha').querySelectorAll('.sz-bien, .sz-aviso').map((x) => x.textContent).join(' | ') : null;
  enviados.length = 0;
  clic($('sz-sitio-txt') ? $('sz-sitio-txt').querySelectorAll('button')[0] : null);
  r.usar = enviados.slice();

  // La pagina que se abre ya calculada.
  const Q = cargar(process.argv[5]);
  r.errores.push(...Q.errores);
  Q.correrHasta(1000);
  r.reabierta = { marca: Q.marcado(), acercado: Q.acercado(), lon: Q.$('sz-si-lon') ? Q.$('sz-si-lon').value : null, mandados: Q.enviados.length };
} else if (modo === 'manual') {
  const P = cargar(process.argv[3]);
  const { enviados, $ } = P;
  r.errores.push(...P.errores);
  r.boton = !!$('sz-si-ir');
  const cl = $('sz-prodisis') ? $('sz-prodisis').querySelectorAll('.sz-cl') : [];
  r.texto = cl.length ? cl[0].textContent : null;
  enviados.length = 0;
  escribirEn(P, 'sz-si-lon', '-96.7242');
  despachar($('sz-si-lon'), { type: 'keydown', key: 'Enter', bubbles: true });
  P.correrHasta(5000);
  escribirEn(P, 'sz-si-lat', '17.0646');
  despachar($('sz-si-lat'), { type: 'keydown', key: 'Enter', bubbles: true });
  r.mandado = enviados.slice();
  r.marca = P.marcado();
}

process.stdout.write(JSON.stringify(r));
