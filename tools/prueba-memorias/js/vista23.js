// ============================================================================
//  «LÍNEAS / EXTRUIDO» EN LAS VISTAS 3D DE LOS MODOS Y DE LOS DESPLAZAMIENTOS, PROBADO CON NODE (SECCION [37] DE tools/prueba-memorias)
//
//    node vista23.js --modos PAGINA.html [guardado]     la hoja MODOS (ModosHtml)
//    node vista23.js --despl PAGINA.html [guardado]     DESPLAZAMIENTOS HORIZONTALES (DesplazamientosHtml)
//
//  «guardado»: lo que ya tiene localStorage de esta computadora («lineas» o «extruido»), o nada. Carga la pagina en el DOM de dom.js
//  con un lienzo de mentira (cuenta rellenos, trazos y colores), relojes de mentira y requestAnimationFrame a mano; dibuja en
//  «Líneas», pulsa «Extruido», anima, pausa, gira y vuelve a «Líneas». Escribe un JSON con lo que paso; lo revisa VistaExtruida.cs.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');
const { crear } = require('./dom.js');

const [, , modo, paginaHtml, guardado] = process.argv;
const html = fs.readFileSync(paginaHtml, 'utf8');
const pendientes = [];
const reloj = { setTimeout: (fn, ms) => { pendientes.push({ fn, ms }); return pendientes.length; }, clearTimeout: () => {} };
const { ventana, documento } = crear(html, reloj);
const enviados = [];
ventana.chrome = { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } };
ventana.devicePixelRatio = 1;
ventana.innerHeight = 900;
const almacen = {};
if (guardado) almacen['cadlink.vista3d.estilo'] = guardado;
const localStorage = { getItem: (k) => (k in almacen ? almacen[k] : null), setItem: (k, v) => { almacen[k] = String(v); } };
ventana.localStorage = localStorage;
const proto = Object.getPrototypeOf(documento.createElement('div'));
Object.defineProperty(proto, 'clientWidth', { get() { return 560; }, configurable: true });
proto.setPointerCapture = function () {};
proto.getContext = function (tipo) {
  if (tipo !== '2d') return null;
  const g = { rellenos: 0, trazos: 0, colores: new Set() };
  ['setTransform', 'beginPath', 'arc', 'closePath', 'strokeRect', 'fillText', 'moveTo', 'lineTo'].forEach((f) => { g[f] = () => {}; });
  g.clearRect = () => { g.rellenos = 0; g.trazos = 0; g.colores = new Set(); };
  g.fillRect = () => {};
  g.fill = () => { g.rellenos++; if (typeof g.fillStyle === 'string') g.colores.add(g.fillStyle); };
  g.stroke = () => { g.trazos++; };
  this._g = g;
  return g;
};
let t = 0;
const cuadros = [];
const raf = (fn) => { cuadros.push(fn); return cuadros.length; };
ventana.requestAnimationFrame = raf;
ventana.performance = { now: () => t };
const ctx = vm.createContext({ window: ventana, document: documento, chrome: ventana.chrome, console, setTimeout: reloj.setTimeout, clearTimeout: reloj.clearTimeout,
  requestAnimationFrame: raf, performance: ventana.performance, localStorage, sessionStorage: ventana.sessionStorage });
const r = { errores: [] };
for (const s of documento.querySelectorAll('script').map((x) => x.textContent)) {
  try { vm.runInContext(s, ctx); } catch (e) { r.errores.push('al cargar: ' + e.message); }
}
function correr(ms) { for (let k = 0; k < ms / 16; k++) { t += 16; const l = cuadros.splice(0); l.forEach((f) => { try { f(t); } catch (e) { r.errores.push('cuadro: ' + e.message); } }); } }
const lienzo = documento.querySelector(modo === '--modos' ? '#mv-lienzo' : '.dz-3d canvas');
const foto = () => { const g = lienzo && lienzo._g; return g ? { rellenos: g.rellenos, trazos: g.trazos, colores: g.colores.size } : null; };
const botones = documento.querySelectorAll('[data-estilo]');
r.botones = botones.map((b) => ({ estilo: b.dataset.estilo, oprimido: b.getAttribute('aria-pressed') }));
const V = modo === '--modos' ? { uno: ventana.__mv } : ventana.__dz;
const una = V[Object.keys(V)[0]];
correr(48);
r.alAbrir = Object.assign(una.estado(), { dibujo: foto() });
const nota = documento.getElementById(modo === '--modos' ? 'mv-secciones' : 'dz-secciones');
r.notaAlAbrir = nota ? !!nota.hidden : null;
// Pulsar «Extruido».
const ext = botones.find((b) => b.dataset.estilo === 'extruido');
if (ext) ext.onclick();
correr(48);
r.extruido = Object.assign(una.estado(), { dibujo: foto(), notaOculta: nota ? !!nota.hidden : null, texto: nota ? nota.textContent : '' });
r.oprimidos = botones.map((b) => b.dataset.estilo + ':' + b.getAttribute('aria-pressed'));
r.todas = Object.keys(V).map((k) => V[k].estado().estilo);
// Anima un segundo (la fase avanza, se pinta cada cuadro con solidos).
const c0 = una.estado().cuadros;
correr(1000);
r.animando = { cuadros: una.estado().cuadros - c0, dibujo: foto(), estilo: una.estado().estilo };
// Pausa en un instante: el mismo dibujo dos veces seguidas (el orden del pintor no cambia con la fase).
una.fase(1.2);
const a = foto();
una.fase(1.2);
r.pausa = { a, b: foto() };
// Vuelta a «Líneas».
const lin = botones.find((b) => b.dataset.estilo === 'lineas');
if (lin) lin.onclick();
correr(48);
r.lineas = Object.assign(una.estado(), { dibujo: foto() });
r.guardado = almacen['cadlink.vista3d.estilo'] || null;
r.enviados = enviados;
console.log(JSON.stringify(r));
