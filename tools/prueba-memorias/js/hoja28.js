// ============================================================================
//  «HOJA 12 DE 63» EN LA VISTA PREVIA DE LA MEMORIA, PROBADO CON NODE (SECCION [44] DE tools/prueba-memorias)
//
//    node hoja28.js MEMORIA.html
//
//  Toma de la vista previa que escribio GeneradorHtml el script del letrero (el que crea «indicador-hoja») y lo corre sobre
//  una memoria de mentira ya paginada: la portada, el indice y 10 hojas del cuerpo con su numero en el pie, de 1000 px de alto
//  con 24 px entre ellas, en una ventana de 900 px. Se desplaza a mano (scrollY y el evento «scroll»), con requestAnimationFrame
//  a mano (para ver que junta los eventos), y anota el letrero y lo que le manda a CadLink. Escribe un JSON; lo revisa Ui28.cs.
//
//  Escrito desde cero para CadLink.
// ============================================================================
'use strict';
const fs = require('fs');
const vm = require('vm');

const [, , paginaHtml] = process.argv;
const html = fs.readFileSync(paginaHtml, 'utf8');
const scripts = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map((m) => m[1]);
const codigo = scripts.find((s) => s.includes('indicador-hoja'));
const res = { scripts: scripts.length, tieneScript: !!codigo, errores: [], pasos: [] };

if (!codigo) {
  console.log(JSON.stringify(res));
  process.exit(0);
}

const ALTO = 1000, AIRE = 24, ARRIBA = 18;

class El {
  constructor(tag) { this.tagName = tag.toUpperCase(); this.children = []; this.clases = new Set(); this.textContent = ''; this.id = ''; this.title = ''; this.top = 0; this.alto = 0; }
  set className(v) { this.clases = new Set(String(v).split(/\s+/).filter(Boolean)); }
  get className() { return [...this.clases].join(' '); }
  get classList() { const c = this.clases; return { contains: (x) => c.has(x), add: (x) => c.add(x) }; }
  appendChild(e) { this.children.push(e); e.parentNode = this; return e; }
  querySelector(sel) {
    if (sel[0] !== '.') return null;
    const k = sel.slice(1);
    const buscar = (e) => { for (const h of e.children) { if (h.clases.has(k)) return h; const x = buscar(h); if (x) return x; } return null; };
    return buscar(this);
  }
  getBoundingClientRect() { const t = this.top - ventana.scrollY; return { top: t, bottom: t + this.alto, height: this.alto }; }
}

const body = new El('body');
const paginas = [];
function pagina(clase, num) {
  const p = new El('div'); p.className = 'pagina ' + clase; p.top = ARRIBA + paginas.length * (ALTO + AIRE); p.alto = ALTO;
  const pie = new El('div'); pie.className = 'pie';
  const np = new El('div'); np.className = 'num-pag'; np.textContent = num;
  pie.appendChild(np); p.appendChild(pie); body.appendChild(p); paginas.push(p);
}
pagina('portada', '');
pagina('indice', '');
for (let i = 1; i <= 10; i++) pagina('cuerpo', String(i));

const escuchas = {};
const cuadros = [];
const enviados = [];
const ventana = {
  innerHeight: 900, scrollY: 0,
  addEventListener: (t, f) => { (escuchas[t] = escuchas[t] || []).push(f); },
  requestAnimationFrame: (f) => { cuadros.push(f); return cuadros.length; },
  chrome: { webview: { postMessage: (o) => enviados.push(JSON.parse(JSON.stringify(o))) } },
};
const documento = {
  body,
  documentElement: { clientHeight: 900 },
  createElement: (t) => new El(t),
  querySelectorAll: (sel) => (sel === '.pagina' ? paginas.slice() : []),
};

function letrero() {
  const ind = body.children.find((e) => e.id === 'indicador-hoja');
  return ind ? ind.children.map((c) => c.textContent).join('') : null;
}
function correrCuadros() { const n = cuadros.length; cuadros.splice(0).forEach((f) => f(0)); return n; }
function disparar(t) { (escuchas[t] || []).forEach((f) => f({})); }
function paso(que) { res.pasos.push({ que, letrero: letrero(), enviados: enviados.length, ultimo: enviados[enviados.length - 1] || null, scrollY: ventana.scrollY }); }

try {
  vm.runInNewContext(codigo, { window: ventana, document: documento, setTimeout: (f) => cuadros.push(f), console, String, Math });
  const ind = body.children.find((e) => e.id === 'indicador-hoja');
  res.clase = ind ? ind.className : null;
  res.titulo = ind ? ind.title : null;
  res.escuchas = Object.keys(escuchas).sort();
  paso('al abrir');

  // A media hoja 3 (la primera del cuerpo): se ve 700 px de ella y 200 de la 4.
  ventana.scrollY = ARRIBA + 2 * (ALTO + AIRE) + 300;
  for (let i = 0; i < 5; i++) disparar('scroll');
  res.cuadrosPorCincoEventos = cuadros.length;
  correrCuadros();
  paso('hoja 3');

  // Un poco mas abajo, en la misma hoja: no se manda nada nuevo.
  ventana.scrollY += 50; disparar('scroll'); correrCuadros();
  paso('misma hoja');

  // Cuando se ve mas la siguiente: la 4.
  ventana.scrollY = ARRIBA + 3 * (ALTO + AIRE) - 200; disparar('scroll'); correrCuadros();
  paso('hoja 4');

  // El indice.
  ventana.scrollY = ARRIBA + 1 * (ALTO + AIRE) + 100; disparar('scroll'); correrCuadros();
  paso('indice');

  // Hasta abajo.
  ventana.scrollY = ARRIBA + 11 * (ALTO + AIRE) + ALTO - 900; disparar('scroll'); correrCuadros();
  paso('hasta abajo');

  // La ventana mas alta (resize): se vuelve a medir.
  ventana.innerHeight = 3000; ventana.scrollY = ARRIBA + 5 * (ALTO + AIRE) - 10; disparar('resize'); correrCuadros();
  paso('resize');

  // Sin CadLink (la pagina abierta en un navegador): el letrero sigue, sin errores.
  ventana.chrome = undefined; ventana.innerHeight = 900; ventana.scrollY = 0; disparar('scroll'); correrCuadros();
  paso('sin CadLink');
} catch (e) {
  res.errores.push(String(e && e.stack || e));
}

console.log(JSON.stringify(res));
