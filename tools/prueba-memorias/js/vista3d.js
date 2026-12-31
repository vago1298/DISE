// ============================================================================
//  EL VISOR 3D DEL MODELO, PROBADO CON NODE (SECCION [30] DE tools/prueba-memorias)
//
//    node vista3d.js PAGINA.html CARPETA_TEMPORAL
//
//  Carga la pagina que escribe PaginaVista3D.Html en el DOM de dom.js y corre su script con three.js
//  DE VERDAD (el que va dentro de la pagina): el script convierte los dos modulos en URL con su
//  propia funcion (urlsDelMotor, aqui con archivos en lugar de URL blob:) y se importan. Lo unico de
//  mentira es el WebGLRenderer (node no tiene WebGL): three arma la escena, la camara, los controles
//  y el rayo para pulsar sin dibujar un solo pixel.
//
//  Luego hace lo que haria CadLink: los botones de las vistas, los filtros, el corte por un eje (de
//  los dos lados), pulsar una pieza y el tema oscuro. Escribe un JSON con lo que paso; la prueba de
//  C# (Vista3DDelModelo.cs) lo revisa.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const path = require('path');
const url = require('url');
const { crear } = require('./dom.js');

async function principal() {
  const [pagina, carpeta] = process.argv.slice(2);
  const html = fs.readFileSync(pagina, 'utf8');
  const r = { errores: [], enviados: [] };
  let sig = 0;
  const cuadros = [];
  const { ventana, documento } = crear(html, { setTimeout: (fn) => { fn(); return ++sig; }, clearTimeout: () => {} });

  // Lo que el DOM de las pruebas no trae y la pagina usa: el alto, el lienzo 2D, getRootNode
  // (OrbitControls) y la captura del puntero.
  const proto = Object.getPrototypeOf(documento.createElement('div'));
  Object.defineProperty(proto, 'clientHeight', { get() { return 430; }, configurable: true });
  proto.getRootNode = function () { return documento; };
  proto.setPointerCapture = function () {};
  proto.releasePointerCapture = function () {};
  const trazos = [];
  proto.getContext = function (tipo) {
    if (tipo !== '2d') return null;
    const g = { trazos };
    ['setTransform', 'clearRect', 'beginPath', 'arc', 'fill', 'moveTo', 'lineTo', 'stroke', 'closePath', 'fillRect'].forEach((f) => { g[f] = () => {}; });
    g.fillText = (t) => trazos.push(t);
    g.measureText = (t) => ({ width: String(t).length * 15 });
    return g;
  };

  class RendererFalso {
    constructor(o) { this.domElement = (o && o.canvas) || documento.createElement('canvas'); this.dibujos = 0; }
    setPixelRatio() {}
    setSize(w, h) { this.tam = [w, h]; }
    render() { this.dibujos += 1; RendererFalso.total += 1; }
    dispose() {}
  }
  RendererFalso.total = 0;

  let darMotor;
  ventana.cadlinkMotor = new Promise((res) => { darMotor = res; });
  ventana.chrome = { webview: { postMessage: (o) => r.enviados.push(JSON.parse(JSON.stringify(o))) } };
  Object.assign(globalThis, {
    window: ventana, document: documento,
    requestAnimationFrame: (fn) => { cuadros.push(fn); return cuadros.length; },
  });
  ventana.devicePixelRatio = 1;

  // El script del visor, en este mismo contexto (three.js trabaja con los arreglos de aqui).
  const script = documento.getElementById('vista3d-js');
  try {
    (0, eval)(script.textContent);
  } catch (e) {
    r.errores.push('al cargar: ' + e.message);
  }

  const V = ventana.Vista3D;
  r.hayApi = !!V;
  const textoThree = documento.getElementById('motor-three').textContent;
  const textoOrbit = documento.getElementById('motor-orbit').textContent;
  r.versionThree = (textoThree.match(/const t="(\d+)"/) || [])[1] || null;
  fs.mkdirSync(carpeta, { recursive: true });
  let n = 0;
  const aArchivo = (t) => { const f = path.join(carpeta, 'modulo' + (++n) + '.mjs'); fs.writeFileSync(f, t); return url.pathToFileURL(f).href; };
  const [uThree, uOrbit] = V.urlsDelMotor(textoThree, textoOrbit, aArchivo);
  r.orbitImportaDeThree = fs.readFileSync(url.fileURLToPath(uOrbit), 'utf8').includes("from '" + uThree + "'");
  const THREE = await import(uThree);
  const { OrbitControls } = await import(uOrbit);
  darMotor({ THREE: Object.assign({}, THREE, { WebGLRenderer: RendererFalso }), OrbitControls });

  let vista;
  try {
    vista = await V.listo;
  } catch (e) {
    r.errores.push('al armar: ' + (e && e.stack ? e.stack : e));
    console.log(JSON.stringify(r));
    return;
  }

  const ronda = (k) => { for (let i = 0; i < (k || 6); i++) { const fs2 = cuadros.splice(0); fs2.forEach((f) => f()); } };
  ronda();
  vista.asentar();
  r.inicio = vista.resumen();
  r.dibujosAlAbrir = RendererFalso.total;
  r.textosDelCubo = trazos.filter((t) => t.length > 1);

  const vistaDe = (nombre) => { vista.preset(nombre); vista.asentar(); ronda(); return vista.resumen(); };
  r.planta = vistaDe('PLANTA');
  r.frente = vistaDe('FRENTE');
  r.lado = vistaDe('LADO');
  r.iso = vistaDe('ISO');

  // Pulsar una columna desde la planta, con solo las columnas a la vista (las losas la taparian)
  vista.aplicar({ tema: 'claro', filtros: { columna: true, trabe: false, diagonal: false, muro: false, losa: false }, corte: null });
  vistaDe('PLANTA');
  r.soloColumnas = vista.resumen();
  const [x, y] = vista.ndc(6, 5, 1.5);
  r.pulsada = vista.elegirEn(x, y);
  r.info = documento.getElementById('info').textContent;
  r.infoVisible = !documento.getElementById('info').hidden;
  r.pulsadaEnElVacio = vista.elegirEn(0.98, -0.98);

  // Los filtros: sin losas
  vista.aplicar({ tema: 'claro', filtros: { columna: true, trabe: true, diagonal: true, muro: true, losa: false }, corte: null });
  r.sinLosas = vista.resumen();

  // El corte por el eje 2 (X = 6), de los dos lados
  const todo = { columna: true, trabe: true, diagonal: true, muro: true, losa: true };
  vista.aplicar({ tema: 'claro', filtros: todo, corte: { eje: '2', enX: true, o: 6, espesor: 0.6, haciaMas: true } });
  vista.asentar(); ronda();
  r.corteMas = vista.resumen();
  vista.aplicar({ tema: 'claro', filtros: todo, corte: { eje: '2', enX: true, o: 6, espesor: 0.6, haciaMas: false } });
  vista.asentar(); ronda();
  r.corteMenos = vista.resumen();
  vista.aplicar({ tema: 'claro', filtros: todo, corte: { eje: 'B', enX: false, o: 2.5, espesor: 0.6, haciaMas: true } });
  vista.asentar(); ronda();
  r.corteY = vista.resumen();
  vista.aplicar({ tema: 'claro', filtros: todo, corte: { eje: 'B', enX: false, o: 30, espesor: 0.6, haciaMas: true } });
  r.corteVacio = vista.resumen();

  // El tema oscuro y el regreso al modelo entero
  vista.aplicar({ tema: 'oscuro', filtros: todo, corte: null });
  vista.asentar(); ronda();
  r.oscuro = vista.resumen();
  r.claseDelBody = documento.body.className;

  // Las funciones sueltas: la regla del corte (la de VistaModelo.EnElCorte)
  const c = { enX: true, o: 6, espesor: 0.6, haciaMas: true };
  r.regla = [
    V.enElCorte([0, 6, 0, 0], c), V.enElCorte([5.8, 5.8, 0, 5], c), V.enElCorte([7, 9, 0, 5], c), V.enElCorte([0, 5, 0, 5], c),
    V.enElCorte([0, 5, 0, 5], Object.assign({}, c, { haciaMas: false })), V.enElCorte([0, 5, 0, 5], null),
  ];
  console.log(JSON.stringify(r));
}

principal().catch((e) => { console.log(JSON.stringify({ errores: ['fatal: ' + (e && e.stack ? e.stack : e)] })); });
