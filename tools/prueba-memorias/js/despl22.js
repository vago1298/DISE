// ============================================================================
//  LOS CUATRO LIENZOS DE DESPLAZAMIENTOS HORIZONTALES Y EL ENCUADRE DE LOS MODOS, PROBADOS CON NODE (SECCION [35] DE tools/prueba-memorias)
//
//    node despl22.js --despl PAGINA.html     la hoja DESPLAZAMIENTOS HORIZONTALES con lo leido de ETABS (DesplazamientosHtml)
//    node despl22.js --modos PAGINA.html     la hoja MODOS (ModosHtml): que el modelo llene el lienzo
//
//  Carga la pagina en el DOM de dom.js y corre sus scripts con un lienzo de mentira (guarda los puntos que traza), relojes de mentira
//  y requestAnimationFrame a mano (16 ms por cuadro). Hace lo que haria el usuario: dejarla animar un segundo, pausar, la deformada
//  maxima, otra amplificacion, la planta, y hacer la ventana mas angosta (el lienzo se vuelve a medir y a encuadrar). Escribe un JSON
//  con lo que paso; lo revisa DesplazamientosEnLaVista.cs.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');
const { crear } = require('./dom.js');

const [, , modo, paginaHtml] = process.argv;
const html = fs.readFileSync(paginaHtml, 'utf8');
const pendientes = [];
const reloj = { setTimeout: (fn, ms) => { pendientes.push({ fn, ms }); return pendientes.length; }, clearTimeout: () => {} };
const { ventana, documento } = crear(html, reloj);
const enviados = [];
const chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
ventana.chrome = chrome;
ventana.devicePixelRatio = 1;
ventana.innerHeight = 900;
let ANCHO = 560;
const proto = Object.getPrototypeOf(documento.createElement('div'));
Object.defineProperty(proto, 'clientWidth', { get() { return ANCHO; }, configurable: true });
proto.setPointerCapture = function () {};

// El lienzo de mentira: cuenta lo que se traza y la caja de los puntos de cada cuadro.
proto.getContext = function (tipo) {
  if (tipo !== '2d') return null;
  const g = { trazos: 0, rellenos: 0, puntos: 0, colores: new Set() };
  ['setTransform', 'beginPath', 'arc', 'closePath', 'strokeRect', 'fillText'].forEach((f) => { g[f] = () => {}; });
  g.clearRect = () => { g.trazos = 0; g.rellenos = 0; g.puntos = 0; };
  g.fillRect = () => {};
  g.moveTo = g.lineTo = () => { g.puntos++; };
  g.stroke = () => { g.trazos++; if (typeof g.strokeStyle === 'string' && g.strokeStyle.startsWith('rgb(')) g.colores.add(g.strokeStyle); };
  g.fill = () => { g.rellenos++; };
  this._g = g;
  return g;
};

let t = 0;
const cuadros = [];
const raf = (fn) => { cuadros.push(fn); return cuadros.length; };
const ctx = vm.createContext({ window: ventana, document: documento, chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
  requestAnimationFrame: raf, performance: { now: () => t }, sessionStorage: ventana.sessionStorage });
ventana.requestAnimationFrame = raf;
ventana.performance = { now: () => t };
const r = { errores: [], scripts: 0 };
for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
  r.scripts++;
  try { vm.runInContext(s, ctx); } catch (e) { r.errores.push('al cargar: ' + e.message); }
}
function correr(ms) { for (let k = 0; k < ms / 16; k++) { t += 16; const l = cuadros.splice(0); l.forEach((f) => { try { f(t); } catch (e) { r.errores.push('cuadro: ' + e.message); } }); } }
function relojes() { const l = pendientes.splice(0); l.forEach((p) => { try { p.fn(); } catch (e) { r.errores.push('reloj: ' + e.message); } }); }
function redimensionar(ancho) { ANCHO = ancho; (ventana.escuchas && ventana.escuchas.resize || []).forEach((fn) => fn({ type: 'resize' })); relojes(); correr(32); }
// Cuanto llena el dibujo su lienzo: la fraccion del ancho util (sin la escala) y del alto, y si cabe entero.
function llena(o) {
  const util = o.ancho - (o.leyenda || 0);
  return { fx: (o.x1 - o.x0) / util, fy: (o.y1 - o.y0) / o.alto, cabe: o.x0 >= 0 && o.y0 >= 0 && o.x1 <= util + 0.5 && o.y1 <= o.alto + 0.5, x0: o.x0, x1: o.x1, y0: o.y0, y1: o.y1, ancho: o.ancho, alto: o.alto };
}

if (modo === '--despl') {
  const V = ventana.__dz || {};
  r.vistas = Object.keys(V);
  r.lienzos = documento.querySelectorAll('.dz-3d canvas').length;
  correr(32);
  r.alAbrir = {};
  r.vistas.forEach((k) => { r.alAbrir[k] = Object.assign(V[k].estado(), { llena: llena(V[k].ocupa()) }); });
  const lienzo = documento.getElementById('dz-lienzo-servicio-x');
  const g = lienzo && lienzo._g;
  r.primerCuadro = g ? { trazos: g.trazos, rellenos: g.rellenos, puntos: g.puntos, colores: g.colores.size } : null;
  const f0 = r.vistas.map((k) => V[k].estado().fase);
  const c0 = r.vistas.map((k) => V[k].estado().cuadros);
  correr(1000);
  r.unSegundo = r.vistas.map((k, i) => ({ rol: k, avanzo: V[k].estado().fase !== f0[i], cuadros: V[k].estado().cuadros - c0[i] }));
  // Pausar el de servicio X: la fase se queda y no se pinta mas.
  const caja = documento.getElementById('dz-servicio-x');
  const boton = (dz) => caja.querySelectorAll('[data-dz]').find((b) => b.dataset.dz === dz);
  boton('animar').onclick();
  correr(32);
  const fp = V['servicio-x'].estado();
  correr(500);
  r.pausa = { jugando: fp.jugando, faseQuieta: V['servicio-x'].estado().fase === fp.fase, texto: boton('animar').textContent, pendientes: cuadros.length };
  boton('quieta').onclick();
  correr(32);
  r.quieta = V['servicio-x'].estado();
  const pts = V['servicio-x'].puntos();
  // En la deformada maxima, la azotea se corrio (X en pantalla) y la base no.
  let movido = 0, baseQuieta = true;
  for (let i = 0; i < pts.sx.length; i++) { const d = Math.hypot(pts.sx[i] - pts.sx0[i], pts.sy[i] - pts.sy0[i]); movido = Math.max(movido, d); }
  r.quieta.movidoPx = movido;
  // Otra amplificacion (la mitad): se dibuja la mitad de lejos y se vuelve a encuadrar.
  const fAntes = V['servicio-x'].estado().f;
  const cf = boton('factor');
  cf.value = String(fAntes / 2); cf.onchange();
  correr(32);
  const pts2 = V['servicio-x'].puntos();
  let movido2 = 0;
  for (let i = 0; i < pts2.sx.length; i++) movido2 = Math.max(movido2, Math.hypot(pts2.sx[i] - pts2.sx0[i], pts2.sy[i] - pts2.sy0[i]));
  r.factor = { antes: fAntes, despues: V['servicio-x'].estado().f, movidoPx: movido2, llena: llena(V['servicio-x'].ocupa()) };
  boton('planta').onclick(); correr(32);
  r.planta = { el: V['servicio-x'].estado().el, llena: llena(V['servicio-x'].ocupa()) };
  // La ventana mas angosta: se vuelve a medir y a encuadrar.
  redimensionar(380);
  r.angosta = {};
  r.vistas.forEach((k) => { r.angosta[k] = llena(V[k].ocupa()); });
  // Los botones de leer (clase macro) mandan la macro a la ventana.
  const leer = documento.querySelectorAll('button.dz-leer');
  r.botonesLeer = leer.length;
  if (leer.length) leer[0].onclick();
  r.enviados = enviados;
} else if (modo === '--vacia') {
  r.vistas = Object.keys(ventana.__dz || {});
  const leer = documento.querySelectorAll('button.dz-leer');
  r.botonesLeer = leer.length;
  leer.forEach((b) => b.onclick());
  // Escribir el nombre de un caso: manda el dato de CadLink (renglon 0, columna 11).
  const caja = documento.getElementById('v0_11');
  if (caja) { caja.value = 'SERV_X'; caja.onchange(); }
  r.enviados = enviados;
} else if (modo === '--modos') {
  const M = ventana.__mv;
  correr(32);
  r.alAbrir = Object.assign(M.estado(), { llena: llena(M.ocupa()) });
  const sel = documento.getElementById('mv-modo');
  if (sel) { const ops = sel.querySelectorAll('option').filter((o) => !o.hasAttribute('disabled')); sel.value = ops[ops.length - 1].getAttribute('value'); sel.onchange(); }
  correr(32);
  r.otroModo = Object.assign(M.estado(), { llena: llena(M.ocupa()) });
  redimensionar(700);
  r.angosta = Object.assign(M.estado(), { llena: llena(M.ocupa()) });
}
console.log(JSON.stringify(r));
