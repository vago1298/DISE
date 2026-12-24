"use strict";
/* MDOC Viento 2020 – interfaz */
const $ = (s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const E = (tag, attrs = {}, ...hijos) => {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (k === "class") el.className = v;
    else if (k === "html") el.innerHTML = v;
    else if (k.startsWith("on")) el.addEventListener(k.slice(2), v);
    else if (v !== undefined && v !== null && v !== false) el.setAttribute(k, v === true ? "" : v);
  }
  for (const h of hijos.flat()) if (h !== null && h !== undefined) el.append(h.nodeType ? h : document.createTextNode(h));
  return el;
};

const S = { forms: null, ciudades: [], ejemplos: {}, caso: "edificio", sitio: {}, datos: {}, res: null, sucio: true,
            programa: "SAP2000", grupoActivo: null, dirActiva: null, info: null, modelo: null, modeloSucio: true,
            unidades: cargarUnidades(), v3d: null };
function cargarUnidades() {
  try { const u = JSON.parse(localStorage.getItem("mdoc_unidades") || "null"); if (u && u.sistema) return u; } catch (e) { /* */ }
  return { sistema: "kgf" };
}

async function api(ruta, datos) {
  const op = datos === undefined ? {} : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(datos) };
  const r = await fetch(ruta, op);
  const j = await r.json();
  if (!r.ok) throw new Error(j.error || r.statusText);
  return j;
}
function aviso(texto, tipo = "") {
  const m = E("div", { class: "msg " + tipo }, texto);
  $("#toast").append(m);
  setTimeout(() => m.remove(), tipo === "error" ? 9000 : 4200);
}
function cargando(si) { $("#cargando").hidden = !si; }

/* ------------------------------------------------------------ iconos */
const ICONOS = {
  casa: '<path d="M20 80V45l40-22 40 22v35z" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/><path d="M100 45l40 12v23h-40" fill="#cfe2fb" stroke="#1f4e79" stroke-width="3"/><path d="M60 23l40 12 40 22" fill="none" stroke="#1f4e79" stroke-width="3"/>',
  cabana_a: '<path d="M80 8L38 80h84z" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/><path d="M80 8l42 72 18-6L98 4z" fill="#cfe2fb" stroke="#1f4e79" stroke-width="3"/><path d="M80 36v44M62 60h36" stroke="#9cc3f5" stroke-width="2"/><path d="M30 80h100M44 80v8M80 80v8M116 80v8" stroke="#8a6236" stroke-width="3"/>',
  arco: '<path d="M20 80V60a50 40 0 0 1 120 0v20z" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/><path d="M40 80V62a30 26 0 0 1 80 0" fill="none" stroke="#9cc3f5" stroke-width="2"/>',
  multiple: '<path d="M10 80V50l25-18 25 18 25-18 25 18 25-18 25 18v30z" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/>',
  sierra: '<path d="M10 80V55l35-25v25l35-25v25l35-25v25l35-25v50z" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/>',
  aislado: '<path d="M20 40l120-10v8L20 48z" fill="#cfe2fb" stroke="#1f4e79" stroke-width="3"/><path d="M35 46v34M125 36v44" stroke="#1f4e79" stroke-width="4"/>',
  voladizo: '<path d="M30 20v60" stroke="#1f4e79" stroke-width="8"/><path d="M34 34h90v7H34z" fill="#cfe2fb" stroke="#1f4e79" stroke-width="3"/>',
  letrero: '<rect x="35" y="16" width="90" height="40" rx="3" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/><path d="M60 56v26M100 56v26" stroke="#1f4e79" stroke-width="5"/>',
  silo: '<ellipse cx="80" cy="22" rx="32" ry="8" fill="#cfe2fb" stroke="#1f4e79" stroke-width="3"/><path d="M48 22v56a32 8 0 0 0 64 0V22" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/>',
  torre: '<rect x="62" y="8" width="36" height="74" fill="#e7f1ff" stroke="#1f4e79" stroke-width="3"/><path d="M62 20h36M62 32h36M62 44h36M62 56h36M62 68h36" stroke="#9cc3f5" stroke-width="2"/>',
};
const svgIcono = n => `<svg viewBox="0 0 160 90">${ICONOS[n] || ""}</svg>`;

function croquis(caso) {
  const flecha = (x1, y1, x2, y2, t, tx, ty) => `<line x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" stroke="#2f81f7" stroke-width="3" marker-end="url(#f)"/><text x="${tx}" y="${ty}" font-size="13" fill="#2f81f7">${t}</text>`;
  const defs = '<defs><marker id="f" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0,0L8,4L0,8z" fill="#2f81f7"/></marker></defs>';
  if (caso === "edificio" || caso === "cabana_a" || caso === "arco" || caso === "claros_multiples" || caso === "sierra") {
    return `<svg viewBox="0 0 420 300">${defs}
      <rect x="110" y="70" width="200" height="150" fill="#eef4fb" stroke="#1f4e79" stroke-width="2"/>
      <line x1="210" y1="70" x2="210" y2="220" stroke="#1f4e79" stroke-dasharray="6 4"/>
      <text x="216" y="88" font-size="12" fill="#1f4e79">cumbrera</text>
      <line x1="110" y1="245" x2="310" y2="245" stroke="#5b6675"/><text x="180" y="262" font-size="12" fill="#5b6675">claro (x)</text>
      <line x1="330" y1="70" x2="330" y2="220" stroke="#5b6675"/><text x="336" y="150" font-size="12" fill="#5b6675">largo (y)</text>
      ${flecha(30, 145, 100, 145, "θ = 0°", 30, 135)} ${flecha(390, 165, 320, 165, "180°", 360, 185)}
      ${flecha(260, 295, 260, 230, "θ = 90°", 270, 290)} ${flecha(240, 10, 240, 62, "270°", 248, 22)}
      <circle cx="110" cy="220" r="4" fill="#cf222e"/><text x="62" y="236" font-size="12" fill="#cf222e">origen (0,0)</text></svg>`;
  }
  if (caso === "techo_aislado") {
    const t = S.datos.tipo || "un_agua";
    const techo = { un_agua: '<path d="M120 70 L300 110" stroke="#1f4e79" stroke-width="6"/><path d="M140 74v146M280 106v114" stroke="#1f4e79" stroke-width="5"/>',
      dos_aguas: '<path d="M120 110 L210 70 L300 110" fill="none" stroke="#1f4e79" stroke-width="6"/><path d="M140 101v119M280 101v119" stroke="#1f4e79" stroke-width="5"/>',
      invertido: '<path d="M120 70 L210 110 L300 70" fill="none" stroke="#1f4e79" stroke-width="6"/><path d="M210 110v110" stroke="#1f4e79" stroke-width="6"/>' }[t];
    return `<svg viewBox="0 0 420 300">${defs}<line x1="90" y1="222" x2="330" y2="222" stroke="#5b6675" stroke-width="2"/>${techo}
      <line x1="120" y1="40" x2="300" y2="40" stroke="#5b6675"/><text x="200" y="34" font-size="12" fill="#5b6675">d</text>
      ${flecha(20, 100, 100, 100, "θ = 0°", 22, 90)} ${flecha(400, 160, 320, 160, "180°", 352, 150)}
      <text x="140" y="262" font-size="12" fill="#5b6675">θ = 90° y 270°: viento paralelo a la cumbrera (Tabla 3.12(b))</text>
      <circle cx="120" cy="222" r="4" fill="#cf222e"/><text x="70" y="240" font-size="12" fill="#cf222e">origen x = 0</text></svg>`;
  }
  if (caso === "dinamico") {
    return `<svg viewBox="0 0 420 300">${defs}<rect x="150" y="80" width="140" height="120" fill="#eef4fb" stroke="#1f4e79" stroke-width="2"/>
      <text x="190" y="225" font-size="12" fill="#5b6675">ancho x</text><text x="296" y="145" font-size="12" fill="#5b6675">ancho y</text>
      ${flecha(60, 140, 140, 140, "θ = 0° (+x)", 40, 128)} ${flecha(220, 290, 220, 210, "θ = 90° (+y)", 230, 284)}</svg>`;
  }
  return `<svg viewBox="0 0 420 200">${svgIcono(S.forms.casos[caso].icono).replace(/<\/?svg[^>]*>/g, "")}
    ${flecha(10, 150, 90, 150, "viento θ = 0° (+x)", 10, 140)}</svg>`;
}

/* ------------------------------------------------------------ formularios */
function valoresIniciales(campos) {
  const v = {};
  for (const c of campos) if (c.id) v[c.id] = JSON.parse(JSON.stringify(c.def ?? null));
  return v;
}
function listaATexto(a) {
  if (!Array.isArray(a)) return "";
  const out = [];
  for (let i = 0; i < a.length;) {
    let j = i; while (j < a.length && a[j] === a[i]) j++;
    out.push(j - i > 2 ? `${j - i}x${a[i]}` : Array(j - i).fill(a[i]).join(", "));
    i = j;
  }
  return out.join(", ");
}
function textoALista(t) {
  const out = [];
  for (const tok of t.split(/[,;\s]+/).filter(Boolean)) {
    const m = tok.match(/^(\d+)\s*[x×*]\s*(-?[\d.]+)$/i);
    if (m) for (let k = 0; k < +m[1]; k++) out.push(+m[2]);
    else if (!isNaN(+tok)) out.push(+tok);
  }
  return out;
}

function campoUI(c, estado, alCambiar) {
  if (c.grupo) return E("div", { class: "grupo-form" + (c.destacado ? " destacado" : "") }, c.grupo);
  if (c.tipo === "mapa_isotacas") return mapaIsotacas(estado);
  if (c.tipo === "tabla") return tablaUI(c, estado, alCambiar);
  if (c.tipo === "crujias_ed") { const d = E("div", { class: "campo ancho ed-crujias" }); d._c = c; d._st = estado; d._cb = alCambiar;
    setTimeout(() => pintarEditorCrujias(d)); return d; }
  if (c.tipo === "perfiles") return perfilesUI(c, estado, alCambiar);
  if (c.tipo === "figura") return E("figure", { class: "figura-manual figura-campo", title: "Clic para ampliar", onclick: () => ampliar(c.src, c.et) },
    E("img", { src: c.src, alt: c.et }), E("figcaption", {}, c.et));
  if (c.tipo === "resumen_columnas") { const d = E("div", { class: "resumen-col", id: "resumenColumnas" }); setTimeout(actualizarResumenColumnas); return d; }
  const lab = E("span", {}, c.et, c.ref ? E("small", { class: "ref" }, c.ref) : null);
  const set = v => { estado[c.id] = v; alCambiar(c.id); };
  const v = estado[c.id];
  let ctrl;
  switch (c.tipo) {
    case "num": case "int": {
      const inp = E("input", { type: "number", step: c.tipo === "int" ? "1" : "any", value: v ?? "", "data-campo": c.id,
        oninput: e => set(e.target.value === "" ? (c.opcional ? null : 0) : +e.target.value) });
      ctrl = c.u ? E("div", { class: "unidad" }, inp, E("em", {}, c.u)) : inp; break;
    }
    case "sel":
      ctrl = E("select", { onchange: e => set(isNaN(+e.target.value) || typeof c.op[0][0] === "string" ? e.target.value : +e.target.value) },
        c.op.map(([val, t]) => E("option", { value: val, selected: String(val) === String(v) }, t))); break;
    case "bool":
      ctrl = E("label", { class: "switch" }, E("input", { type: "checkbox", checked: !!v, onchange: e => set(e.target.checked) }), E("i"));
      break;
    case "dirs":
      ctrl = E("div", { class: "chips" }, [0, 90, 180, 270].map(d => E("span", {
        class: "chip" + ((v || []).includes(d) ? " on" : ""),
        onclick: e => { const a = new Set(estado[c.id] || []); a.has(d) ? a.delete(d) : a.add(d);
          e.target.classList.toggle("on"); set([...a].sort((x, y) => x - y)); } }, `${d}°`))); break;
    case "chips":
      ctrl = E("div", { class: "chips" }, c.op.map(([val, t]) => E("span", {
        class: "chip" + ((v || []).includes(val) ? " on" : ""), title: "Clic para marcar o desmarcar",
        onclick: e => { const a = new Set(estado[c.id] || []); a.has(val) ? a.delete(val) : a.add(val);
          e.target.classList.toggle("on"); set(c.op.map(o => o[0]).filter(x => a.has(x))); } }, t))); break;
    case "lista":
      ctrl = E("input", { value: listaATexto(v), placeholder: c.ph || "", title: "Valores separados por coma; use 10x3 para repetir",
        onchange: e => { const l = textoALista(e.target.value); e.target.value = listaATexto(l); set(l); } }); break;
    case "zeta": {
      const otro = E("input", { type: "number", step: "any", value: v, oninput: e => set(+e.target.value) });
      const sel = E("select", { onchange: e => { otro.value = e.target.value; set(+e.target.value); } },
        E("option", { value: v }, "Valor propio"), c.op.map(([val, t]) => E("option", { value: val }, t)));
      return E("div", { class: "campo" }, lab, E("div", { class: "form" }, sel, otro));
    }
    case "ciudad": {
      ctrl = selectorCiudad(v, nombre => { estado[c.id] = nombre; aplicarCiudad(); alCambiar(c.id, true); });
      return E("div", { class: "campo" }, lab, ctrl);
    }
    case "cpi": return cpiUI(c, estado, alCambiar);
    case "opciones":
      return E("div", { class: "campo ancho" }, lab, E("div", { class: "opciones" }, c.op.map(([val, t, img, ref]) =>
        E("button", { type: "button", class: "opcion" + (String(val) === String(v) ? " sel" : ""), title: t,
          onclick: e => { e.preventDefault(); estado[c.id] = val; alCambiar(c.id, true); } },
          img ? E("img", { src: img, alt: t }) : null, E("b", {}, t), ref ? E("small", {}, ref) : null))));
    default: ctrl = E("input", { value: v ?? "", placeholder: c.ph || "", oninput: e => set(e.target.value) });
  }
  return E("label", { class: "campo" }, lab, ctrl);
}

/* Selector de ciudad: lista completa de la Tabla C.1 (176 ciudades) con búsqueda sin acentos.
   Al abrirlo muestra todas las ciudades aunque ya haya una elegida. */
const sinAcentos = t => t.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();
function selectorCiudad(valor, alElegir) {
  const caja = E("div", { class: "sel-ciudad" });
  const inp = E("input", { value: valor || "", placeholder: `Busca entre ${S.ciudades.length} ciudades…`, autocomplete: "off" });
  const flecha = E("button", { class: "flecha-ciudad", type: "button", title: "Ver todas las ciudades", html: '<svg viewBox="0 0 12 12" width="12" height="12"><path d="M2 4l4 4 4-4" fill="none" stroke="#334155" stroke-width="1.8"/></svg>' });
  const lista = E("div", { class: "lista-ciudades", hidden: true });
  let activo = -1, visibles = [];
  const pintar = filtro => {
    const f = sinAcentos(filtro || "");
    visibles = S.ciudades.filter(x => !f || sinAcentos(x.ciudad).includes(f));
    lista.innerHTML = "";
    lista.append(E("div", { class: "cuenta" }, f ? `${visibles.length} de ${S.ciudades.length} ciudades` : `${S.ciudades.length} ciudades (Apéndice 4C)`));
    visibles.forEach((x, i) => lista.append(E("div", { class: "opc" + (x.ciudad === inp.value ? " sel" : "") + (i === activo ? " act" : ""),
      onmousedown: e => { e.preventDefault(); elegir(x.ciudad); } },
      E("span", {}, x.ciudad), E("small", {}, `T50 ${x.T50} km/h · ${x.altitud} msnm`))));
    if (!visibles.length) lista.append(E("div", { class: "vacia" }, "Sin coincidencias"));
  };
  const abrir = todas => { activo = -1; pintar(todas ? "" : inp.value); lista.hidden = false;
    const s = lista.querySelector(".sel"); if (s) s.scrollIntoView({ block: "center" }); };
  const cerrar = () => { lista.hidden = true; };
  const elegir = nombre => { inp.value = nombre; cerrar(); alElegir(nombre); };
  inp.addEventListener("focus", () => { inp.select(); abrir(true); });
  inp.addEventListener("input", () => abrir(false));
  inp.addEventListener("blur", () => setTimeout(cerrar, 120));
  inp.addEventListener("keydown", e => {
    if (lista.hidden && (e.key === "ArrowDown" || e.key === "Enter")) { abrir(true); return; }
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault(); activo = Math.max(0, Math.min(visibles.length - 1, activo + (e.key === "ArrowDown" ? 1 : -1)));
      pintar(inp.value === valor ? "" : inp.value); const a = lista.querySelector(".act"); if (a) a.scrollIntoView({ block: "nearest" });
    } else if (e.key === "Enter") { e.preventDefault(); const x = visibles[activo >= 0 ? activo : 0]; if (x) elegir(x.ciudad); }
    else if (e.key === "Escape") cerrar();
  });
  flecha.addEventListener("mousedown", e => { e.preventDefault(); if (lista.hidden) { inp.focus(); abrir(true); } else cerrar(); });
  caja.append(inp, flecha, lista);
  return caja;
}

/* Editor de anchos de crujía: una casilla por crujía (iguales por omisión; cámbialas si no son iguales) */
function longitudCrujias(c, st) {
  if (c.L === "largo" && S.caso === "claros_multiples" || c.L === "largo" && S.caso === "sierra") return +st.largo || 0;
  return +st[c.L] || 0;
}
function pintarEditorCrujias(d) {
  const c = d._c, st = d._st; if (!c || !document.body.contains(d)) return;
  const n = Math.max(0, Math.round(+st[c.n] || 0)), L = longitudCrujias(c, st);
  let a = Array.isArray(st[c.id]) ? st[c.id] : [];
  if (a.length && a.length !== n) { st[c.id] = a = []; }
  const f = x => (+x).toLocaleString("es-MX", { maximumFractionDigits: 3 });
  const suma = () => { const v = a.length ? a.reduce((s2, x) => s2 + (+x || 0), 0) : L; return v; };
  const pie = () => { const sm = suma(), ok = Math.abs(sm - L) < 0.005;
    return `Suma = <b>${f(sm)} m</b> de ${f(L)} m${ok ? " ✓" : ` <span class="mal">— ${sm < L ? "faltan" : "sobran"} ${f(Math.abs(L - sm))} m</span>`}${a.length ? "" : " (todas iguales)"}`; };
  if (d.contains(document.activeElement)) { const p = d.querySelector(".suma-cruj"); if (p) p.innerHTML = pie(); return; }
  d.innerHTML = "";
  d.append(E("span", {}, c.et, E("small", { class: "ref" }, "las de orilla tienen la mitad del ancho tributario")));
  if (n < 1) { d.append(E("div", { class: "nota" }, `Captura el número de crujías en ${c.eje} para editar el ancho de cada una.`)); return; }
  const fila = E("div", { class: "fila-cruj" });
  for (let i = 0; i < n; i++) {
    fila.append(E("label", { class: "cruj" }, E("small", {}, c.eje === "Y" ? `ejes ${i + 1}–${i + 2}` : `ejes ${String.fromCharCode(65 + i)}–${String.fromCharCode(66 + i)}`),
      E("input", { type: "number", step: "any", min: "0", value: +(a.length ? a[i] : L / n).toFixed(3), "data-i": i,
        oninput: () => {
          a = [...fila.querySelectorAll("input")].map(x => +x.value || 0); st[c.id] = a;
          if (c.borra && Array.isArray(st[c.borra]) && st[c.borra].length) st[c.borra] = [];
          d.querySelector(".suma-cruj").innerHTML = pie(); d._cb(c.id);
        } })));
  }
  d.append(fila, E("div", { class: "pie-cruj" }, E("span", { class: "suma-cruj", html: pie() }),
    E("button", { class: "sec mini", onclick: e => { e.preventDefault(); st[c.id] = []; pintarEditorCrujias(d); d._cb(c.id); } }, "Igualar"),
    E("button", { class: "sec mini", title: "Ajusta la última crujía para que la suma sea la longitud", onclick: e => { e.preventDefault();
      if (!a.length) return; const r = L - a.slice(0, -1).reduce((s2, x) => s2 + x, 0); if (r > 0) { a[a.length - 1] = +r.toFixed(3); st[c.id] = a; pintarEditorCrujias(d); d._cb(c.id); } } }, "Ajustar la última")));
}
/* Mapa de isotacas según el grupo (periodo de retorno) y el criterio (fijo u óptimo) */
function mapaIsotacas(estado) {
  const g = estado.grupo || "B", opt = estado.criterio === "optimo" && g !== "C";
  const m = opt ? (g === "A" ? ["Q15", "Fig 2.4 Mapa de isotacas, velocidades regionales óptimas con Q = 15 (grupo A)"]
    : ["Q5", "Fig 2.5 Mapa de isotacas, velocidades regionales óptimas con Q = 5 (grupo B)"])
    : { A: ["T200", "Fig 2.1 Mapa de isotacas, periodo de retorno de 200 años (grupo A)"],
        B: ["T50", "Fig 2.2 Mapa de isotacas, periodo de retorno de 50 años (grupo B)"],
        C: ["T10", "Fig 2.3 Mapa de isotacas, periodo de retorno de 10 años (grupo C)"] }[g];
  const src = `figuras/isotacas_${m[0]}.jpg`;
  const vr = estado.VR ? ` · VR capturada = ${estado.VR} km/h` : "";
  return E("figure", { class: "figura-manual figura-campo mapa-iso", title: "Clic para ampliar", onclick: () => ampliar(src, m[1]) },
    E("img", { src, alt: m[1] }), E("figcaption", {}, m[1] + vr,
      E("small", {}, " – Manual CFE 2020. "), E("a", { href: "#", onclick: e => { e.preventDefault(); e.stopPropagation();
        ampliar("figuras/isotacas_tornados.jpg", "Fig 2.6 Mapa de isotacas de velocidades regionales por tornados (periodo de retorno de 10 000 000 años)"); } },
      "Ver mapa de tornados")));
}
/* Tabla editable (aberturas): renglones con columnas num / int / sel */
function tablaUI(c, estado, alCambiar) {
  const filas = estado[c.id] = Array.isArray(estado[c.id]) ? estado[c.id] : [];
  const caja = E("div", { class: "campo ancho tabla-campo" }, E("span", {}, c.et, c.ref ? E("small", { class: "ref" }, c.ref) : null));
  const t = E("table", { class: "tabla-ed" });
  t.append(E("tr", {}, c.cols.map(k => E("th", {}, k.et)), E("th", {})));
  filas.forEach((f, i) => {
    t.append(E("tr", {}, c.cols.map(k => {
      const v = f[k.id] ?? k.def;
      if (k.tipo === "sel") return E("td", {}, E("select", { onchange: e => { f[k.id] = e.target.value; alCambiar(c.id); } },
        k.op.map(([val, tx]) => E("option", { value: val, selected: String(val) === String(v) }, tx))));
      return E("td", {}, E("input", { type: "number", step: k.tipo === "int" ? "1" : "any", value: v,
        oninput: e => { f[k.id] = +e.target.value; alCambiar(c.id); } }));
    }), E("td", {}, E("button", { class: "sec mini", title: "Quitar", onclick: e => { e.preventDefault(); filas.splice(i, 1); alCambiar(c.id, true); } }, "✕"))));
  });
  caja.append(t, E("button", { class: "sec mini", onclick: e => { e.preventDefault();
    const n = {}; for (const k of c.cols) n[k.id] = k.def; filas.push(n); alCambiar(c.id, true); } }, "+ Agregar abertura"));
  return caja;
}
/* Perfiles por elemento: serie (CF, 2CF, U, W, L, 2L, OR, RD) y perfil del catálogo */
const ICONOS_SERIE = {
  CF: '<path d="M14 3H4v14h10M14 3v3M14 17v-3" />', "2CF_C": '<path d="M9 3H2v14h7M9 3v3M9 17v-3M11 3h7v14h-7M11 3v3M11 17v-3"/>',
  "2CF_E": '<path d="M9 3H3v14h6M11 3h6M11 17h6M9 3v14M11 3v14"/>', U: '<path d="M15 3H4v14h11"/>',
  W: '<path d="M3 3h14M3 17h14M10 3v14"/>', L: '<path d="M5 3v14h11"/>', "2L": '<path d="M9 3v14H2M11 3v14h7"/>',
  OR: '<rect x="4" y="3" width="12" height="14"/>', RD: '<circle cx="10" cy="10" r="6"/>' };
function perfilesUI(c, estado, alCambiar) {
  const P = S.forms.perfiles, v = estado[c.id] = (estado[c.id] && typeof estado[c.id] === "object") ? estado[c.id] : {};
  const caja = E("div", { class: "campo ancho perfiles-campo" }, E("span", {}, c.et, c.ref ? E("small", { class: "ref" }, c.ref) : null));
  const t = E("table", { class: "tabla-ed" });
  t.append(E("tr", {}, E("th", {}, "Elemento"), E("th", {}, "Serie"), E("th", {}, "Perfil")));
  for (const [g, nombre, sDef, pDef] of P.grupos) {
    const cur = v[g] || { serie: sDef, perfil: pDef };
    const ico = E("span", { class: "ico-serie", html: `<svg viewBox="0 0 20 20" width="20" height="20" fill="none" stroke="#c2410c" stroke-width="2">${ICONOS_SERIE[cur.serie] || ""}</svg>` });
    const selP = E("select", { onchange: e => { v[g] = { serie: cur.serie, perfil: e.target.value }; alCambiar(c.id); } },
      (cur.serie === "W" ? [["auto", "auto (según el claro)"]] : []).concat((P.perfiles[cur.serie] || []).map(n => [n, n]))
        .map(([val, tx]) => E("option", { value: val, selected: val === cur.perfil }, tx)));
    const selS = E("select", { onchange: e => { const s2 = e.target.value; v[g] = { serie: s2, perfil: s2 === "W" ? "auto" : (P.perfiles[s2] || [""])[0] };
      alCambiar(c.id, true); } }, P.series.map(([k, tx]) => E("option", { value: k, selected: k === cur.serie }, tx)));
    t.append(E("tr", {}, E("td", {}, nombre), E("td", {}, E("div", { class: "serie" }, ico, selS)), E("td", {}, selP)));
  }
  caja.append(t);
  return caja;
}
/* Casos de la Tabla 3.8(a) explicados con un dibujo en planta: muros con huecos (p), viento desde la izquierda.
   b = barlovento (izq.), s = sotavento (der.), n / u = laterales (arriba / abajo); signo = sentido de la Cpi */
const CPI_CASOS = {
  "1a": { p: "b", sg: "+", t: "Sólo el muro de barlovento tiene huecos", cpi: "Cpi = Cpe de barlovento (aprox. +0.8)",
    x: "El aire entra por el lado donde pega el viento y no tiene por dónde salir. El interior se infla y empuja hacia afuera." },
  "1b": { p: "s", sg: "−", t: "Sólo un muro que no es de barlovento tiene huecos", cpi: "Cpi = −0.30",
    x: "Los huecos están atrás o en un costado. El viento que pasa por afuera succiona el aire de adentro." },
  "2a": { p: "bu", sg: "±", t: "Dos o tres muros con huecos parecidos, uno es el de barlovento", cpi: "Cpi = −0.10 y +0.20 (se revisan las dos)",
    x: "Entra aire por barlovento y sale por otro muro. Puede quedar un poco inflado o un poco succionado." },
  "2b": { p: "sn", sg: "−", t: "Dos o tres muros con huecos, ninguno es el de barlovento", cpi: "Cpi = −0.30",
    x: "Todos los huecos quedan del lado donde el viento succiona. El interior se succiona." },
  "3": { p: "bsnu", sg: "±", t: "Los cuatro muros con huecos parecidos", cpi: "Cpi = −0.30 y 0.00",
    x: "Por ejemplo, celosías o ventilas en todo el perímetro. El aire cruza la construcción." },
  "4": { p: "", sg: "±", t: "Todo cerrado y sellado", cpi: "Cpi = −0.20 y 0.00",
    x: "Ventanas fijas o que cierran bien y puertas cerradas. Es lo común en casas y oficinas." },
};
function svgCpi(d) {
  const x0 = 46, y0 = 16, x1 = 150, y1 = 88, cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
  const muro = (k, xa, ya, xb, yb) => {
    const abierto = d.abert ? k === "b" : (d.p || "").includes(k);
    if (d.abert && k === "b") {   // abertura grande en el centro del muro de barlovento
      const m1 = ya + (yb - ya) * 0.3, m2 = ya + (yb - ya) * 0.7;
      return `<line x1="${xa}" y1="${ya}" x2="${xb}" y2="${m1}" stroke="#1f2937" stroke-width="5"/><line x1="${xa}" y1="${m2}" x2="${xb}" y2="${yb}" stroke="#1f2937" stroke-width="5"/>
        <text x="${xa + 5}" y="${cy + 3}" font-size="8" fill="#c2410c">portón</text>`;
    }
    return abierto ? `<line x1="${xa}" y1="${ya}" x2="${xb}" y2="${yb}" stroke="#2f81f7" stroke-width="4" stroke-dasharray="7 5"/>`
      : `<line x1="${xa}" y1="${ya}" x2="${xb}" y2="${yb}" stroke="#1f2937" stroke-width="5"/>`;
  };
  const fl = (xa, ya, xb, yb, col) => `<line x1="${xa}" y1="${ya}" x2="${xb}" y2="${yb}" stroke="${col}" stroke-width="2.2" marker-end="url(#cpf)"/>`;
  const sg = d.abert ? "+" : d.sg;
  // flechas interiores: hacia afuera (+, se infla) o hacia adentro (−, succión)
  let inter = "";
  const dirs = [[1, 0], [-1, 0], [0, 1], [0, -1]];
  for (const [ux, uy] of dirs) {
    const a = [cx + ux * 10, cy + uy * 8], b = [cx + ux * 30, cy + uy * 20];
    if (sg === "+") inter += fl(a[0], a[1], b[0], b[1], "#0b4fb3");
    else if (sg === "−") inter += fl(b[0], b[1], a[0], a[1], "#b3131f");
    else inter += `<line x1="${a[0]}" y1="${a[1]}" x2="${b[0]}" y2="${b[1]}" stroke="#94a3b8" stroke-width="2" stroke-dasharray="3 3"/>`;
  }
  const marca = { "+": ["+", "#0b4fb3", "se infla"], "−": ["−", "#b3131f", "succión"], "±": ["±", "#5b6675", "poca presión"] }[sg];
  return `<svg viewBox="0 0 170 104" class="svg-cpi"><defs><marker id="cpf" markerWidth="6" markerHeight="6" refX="5" refY="3" orient="auto"><path d="M0,0L6,3L0,6z" fill="context-stroke"/></marker></defs>
    <rect x="${x0}" y="${y0}" width="${x1 - x0}" height="${y1 - y0}" fill="#eef4fb"/>
    ${fl(4, cy - 14, 34, cy - 14, "#16a34a")}${fl(4, cy, 34, cy, "#16a34a")}${fl(4, cy + 14, 34, cy + 14, "#16a34a")}
    <text x="4" y="${cy - 22}" font-size="8" fill="#15803d">viento</text>
    ${muro("b", x0, y0, x0, y1)}${muro("s", x1, y0, x1, y1)}${muro("n", x0, y0, x1, y0)}${muro("u", x0, y1, x1, y1)}
    ${inter}<circle cx="${cx}" cy="${cy}" r="8" fill="#fff" stroke="${marca[1]}"/><text x="${cx}" y="${cy + 4}" font-size="12" font-weight="700" text-anchor="middle" fill="${marca[1]}">${marca[0]}</text>
    <text x="${x0}" y="101" font-size="7.5" fill="#5b6675">barlovento</text><text x="${x1}" y="101" font-size="7.5" fill="#5b6675" text-anchor="end">sotavento</text>
    <text x="${cx}" y="11" font-size="7.5" fill="#5b6675" text-anchor="middle">planta · ${marca[2]}</text></svg>`;
}

function cpiUI(c, estado, alCambiar) {
  const v = estado[c.id] || { modo: "permeables", caso: "4" };
  estado[c.id] = v;
  const caja = E("div", { class: "cpi-caja" });
  const modos = [["permeables", "Permeabilidad (Tabla 3.8a)"], ...(c.sin_abertura ? [] : [["abertura", "Abertura dominante (3.8b)"]]), ["manual", "Valores propios"]];
  const seg = E("div", { class: "segmentado" }, modos.map(([m, t]) => E("button", { class: v.modo === m ? "activo" : "",
    onclick: e => { e.preventDefault(); v.modo = m; alCambiar(c.id, true); } }, t)));
  caja.append(E("div", { class: "campo ancho" }, E("span", {}, E("b", {}, c.et), E("small", { class: "ref" }, "Inciso 3.5.1.2")), seg));
  const ayuda = {
    permeables: "Los huecos están repartidos: ventanas que abren, rejillas, celosías, juntas o puertas que no sellan. " +
      "Elige el dibujo que se parece a tu construcción. Los muros con línea punteada tienen huecos y los de línea gruesa están cerrados. " +
      "El programa usa el mismo caso en todas las direcciones. Si el caso cambia según de dónde venga el viento, usa «Valores propios».",
    abertura: "Hay un hueco mucho más grande que todos los demás: un portón o cortina abierta, un vano sin puerta o un cristal que se puede romper en un huracán.",
    manual: "Escribe tú la Cpi de cada dirección. Úsalo si la tienes de un estudio o de otra norma, o si el caso de la Tabla 3.8(a) cambia con la dirección del viento.",
  };
  caja.append(E("div", { class: "cpi-intro" },
    E("p", {}, E("b", {}, "¿Qué es la Cpi? "), "Es la presión del aire dentro de la construcción. Depende de por dónde entra o sale el aire. " +
      "Si es positiva, el interior se «infla» y empuja muros y techo hacia afuera. Si es negativa, el interior «chupa» y los jala hacia adentro. " +
      "Se suma a la presión de afuera."), E("p", { class: "ref" }, ayuda[v.modo])));
  if (v.modo === "permeables") {
    caja.append(E("div", { class: "cpi-ops" }, c.casos.map(([k]) => {
      const d = CPI_CASOS[k]; if (!d) return null;
      return E("button", { type: "button", class: "cpi-op" + (k === v.caso ? " sel" : ""),
        onclick: e => { e.preventDefault(); v.caso = k; alCambiar(c.id, true); } },
        E("div", { html: svgCpi(d) }), E("b", {}, `${k}) ${d.t}`), E("small", {}, d.x), E("span", { class: "cpi-val" }, d.cpi));
    })));
  } else if (v.modo === "abertura") {
    v.muro ??= "y0"; v.posicion ??= 0; v.r ??= 6;
    caja.append(E("div", { class: "cpi-abertura" }, E("div", { html: svgCpi({ abert: true }) }),
      E("div", {}, E("p", {}, E("b", {}, "r"), " = área de la abertura grande ÷ (suma de las demás aberturas y rendijas). " +
        "Ejemplo: un portón de 20 m² en una nave con 2 m² de ventilas da r = 10."),
        E("table", { class: "tabla-ed" }, E("tr", {}, E("th", {}, "r"), E("th", {}, "Abertura en barlovento"), E("th", {}, "En sotavento, lateral o techo")),
          ...[["0.5 o menos", "−0.30 y 0.00", "−0.30 y 0.00"], ["1", "−0.10 y +0.20", "−0.30 y 0.00"], ["2", "0.70 × Cpe", "Cpe"],
            ["3", "0.85 × Cpe", "Cpe"], ["6 o más", "Cpe", "Cpe"]].map(f => E("tr", {}, ...f.map(x => E("td", {}, x))))),
        E("p", { class: "ref" }, "Cpe es la presión de afuera en el lugar de la abertura. Por ejemplo, +0.8 en el muro de barlovento: el interior se infla tanto como el exterior empuja. " +
          "Si no sabes las áreas, usa r = 6, que es el valor más desfavorable."))));
    caja.append(
      E("label", { class: "campo" }, E("span", {}, "Muro con la abertura"), E("select", { onchange: e => { v.muro = e.target.value; alCambiar(c.id); } },
        [["x0", "Longitudinal x = 0"], ["x1", "Longitudinal x = claro"], ["y0", "Testero y = 0"], ["y1", "Testero y = largo"], ["techo", "Techo"]]
          .map(([k, t]) => E("option", { value: k, selected: k === v.muro }, t)))),
      E("label", { class: "campo" }, E("span", {}, "Posición del centro de la abertura a lo largo del muro (m)"),
        E("input", { type: "number", step: "any", value: v.posicion, oninput: e => { v.posicion = +e.target.value; alCambiar(c.id); } })),
      E("label", { class: "campo" }, E("span", {}, "r = área dominante / (otras aberturas + permeabilidad)"),
        E("input", { type: "number", step: "any", value: v.r, oninput: e => { v.r = +e.target.value; alCambiar(c.id); } })),
      E("label", { class: "campo" }, E("span", {}, "Ancho de la abertura (para dibujarla en el 3D; 0 = 4 m)"),
        E("input", { type: "number", step: "any", value: v.ancho ?? 0, oninput: e => { v.ancho = +e.target.value; alCambiar(c.id); } })),
      E("label", { class: "campo" }, E("span", {}, "Alto de la abertura (0 = 3/4 de la altura del muro)"),
        E("input", { type: "number", step: "any", value: v.alto ?? 0, oninput: e => { v.alto = +e.target.value; alCambiar(c.id); } })));
  } else {
    v.manual ??= { 0: [-0.2, 0.0], 90: [-0.2, 0.0] };
    const dirs = (estado.direcciones || [0, 90]);
    for (const d of dirs) {
      v.manual[d] ??= [-0.2, 0.0];
      caja.append(E("label", { class: "campo" }, E("span", {}, `Cpi para θ = ${d}°`),
        E("input", { value: (v.manual[d] || []).join(", "), onchange: e => { v.manual[d] = textoALista(e.target.value); alCambiar(c.id); } })));
    }
  }
  return caja;
}

function render(form, campos, estado, alRedibujar) {
  form.innerHTML = "";
  const visible = c => !c.si || String(estado[c.si[0]]) === String(c.si[1]);
  for (const c of campos) if (visible(c)) form.append(campoUI(c, estado, (id, redibujar) => {
    marcarSucio();
    if ((id === "grupo" || id === "criterio") && estado.ciudad !== undefined && estado.ciudad) { aplicarCiudad(); return; }
    // capturar crujías o ejes de columnas activa la carga lineal en columnas (kgf/m)
    const crujia = ["crujias_y", "crujias_x", "ejes_col_largo", "ejes_col_testero", "anchos_crujias_y", "anchos_crujias_x"].includes(id);
    const larg = ["n_largueros_muro", "sep_largueros_muro"].includes(id);
    const cm = estado.carga_muros;
    const nuevo = crujia ? { presion: "columnas", largueros: "columnas_largueros" }[cm]
      : larg ? { presion: "largueros", columnas: "columnas_largueros" }[cm] : null;
    if (nuevo && campos.some(x => x.id === "carga_muros") && (Array.isArray(estado[id]) ? estado[id].length : +estado[id] > 0)) {
      estado.carga_muros = nuevo;
      aviso({ columnas: "Cargas de muros: w (kgf/m) en cada columna = pz × ancho de crujía",
        largueros: "Cargas de muros: w (kgf/m) en cada larguero de muro = pz × separación de largueros",
        columnas_largueros: "Cargas de muros: w (kgf/m) en columnas y en largueros de muro" }[nuevo]);
      alRedibujar();
      const inp = form.querySelector(`[data-campo="${id}"]`);
      if (inp) { inp.focus(); try { const n = inp.value.length; inp.type = "text"; inp.setSelectionRange(n, n); inp.type = "number"; } catch (e) { /* sin cursor */ } }
      return;
    }
    const dep = campos.some(x => x.si && x.si[0] === id) || redibujar || id === "direcciones" ||
      ((id === "grupo" || id === "criterio") && campos.some(x => x.tipo === "mapa_isotacas"));
    if (dep) alRedibujar();
  }));
}

function renderSitio() {
  render($("#formSitio"), S.forms.sitio, S.sitio, renderSitio); refSitio();
  const figs = [];
  if (S.sitio.rugosidad) figs.push(["figuras/fig2_8_rugosidad.jpg", "Fig 2.8 Cambio en la categoría del terreno (Comentarios 2.3.1)"]);
  if (S.sitio.topo_tipo === "expuesto") figs.push(["figuras/fig2_7_topografia.jpg", "Fig 2.7 Promontorios y terraplenes (factor de topografía)"]);
  if (!figs.length) figs.push(["figuras/fig2_8_rugosidad.jpg", "Fig 2.8 Cambio de rugosidad: captúralo en «Cambio de rugosidad viento arriba»"]);
  pintarFiguras($("#figurasSitio"), figs);
}
function renderCaso() {
  const f = S.forms.casos[S.caso];
  $("#tituloEstructura").textContent = f.nombre;
  $("#descEstructura").textContent = f.desc;
  render($("#formCaso"), f.campos, S.datos, renderCaso);
  $("#croquis").innerHTML = croquis(S.caso);
  $("#notaCaso").innerHTML = notasCaso(S.caso);
  pintarFiguras($("#figurasCaso"), figurasCaso());
}
function figurasCaso() {
  const f = S.forms.casos[S.caso];
  if (S.caso === "techo_aislado") {
    const op = f.campos.find(c => c.id === "tipo").op.find(o => o[0] === S.datos.tipo);
    if (op) return [[op[2], `Fig 3.12 ${op[1]} (${op[3]})`], ...(f.figuras || [])];
  }
  return f.figuras || [];
}
function pintarFiguras(cont, figs) {
  if (!cont) return;
  cont.innerHTML = "";
  for (const [src, t] of figs) cont.append(E("figure", { class: "figura-manual", title: "Clic para ampliar", onclick: () => ampliar(src, t) },
    E("img", { src, alt: t, loading: "lazy" }), E("figcaption", {}, t, E("small", {}, " – Manual CFE 2020"))));
}
function ampliar(src, t) {
  const caja = E("div", { class: "visor-figura", onclick: () => caja.remove() },
    E("div", { class: "marco" }, E("img", { src, alt: t }), E("p", {}, t, E("small", {}, "  (clic para cerrar)"))));
  document.body.append(caja);
}
function notasCaso(c) {
  const n = {
    edificio: "Cubierta y muros: elige «Carga lineal directa en los largueros / en las columnas» para obtener w (kgf/m) en cada larguero y en cada columna con su ancho tributario. Captura tus crujías y tus largueros de muro en el recuadro azul «Crujías, columnas y largueros de muro». Con aberturas dominantes, el programa calcula Cpi para cada dirección con la Tabla 3.8(b). Las áreas tributarias definen KA (Tabla 3.5); con 0 m² se usa KA = 1.",
    arco: "Largueros a separación medida sobre el arco; columnas en muros longitudinales (si h > 0) y en testeros. h̄ = h + rc/2 (Fig 3.11). Los Cpe de la cubierta se multiplican por (b/d)^0.25 ≥ 1.",
    dinamico: "Las fuerzas por nivel usan Aexp = ancho expuesto × altura tributaria. La fuerza neta suma barlovento y sotavento.",
    silo: "β se mide desde la generatriz de barlovento. Para exportar, el eje del silo se toma en el centro del modelo.",
  };
  return n[c] || "Consulte la figura correspondiente del manual para la ubicación de las zonas.";
}
function refSitio() {
  const c = S.ciudades.find(x => x.ciudad === S.sitio.ciudad);
  const filas = c ? [["VR T = 10 años", c.T10 + " km/h"], ["VR T = 50 años", c.T50 + " km/h"], ["VR T = 200 años", c.T200 + " km/h"],
    ["VR Q = 5 (óptimo)", c.Q5 + " km/h"], ["VR Q = 15 (óptimo)", c.Q15 + " km/h"], ["Altitud", c.altitud + " msnm"], ["Temperatura", c.temperatura + " °C"]] : [];
  $("#refSitio").innerHTML = c ? `<b>${c.ciudad}</b><table>${filas.map(f => `<tr><td>${f[0]}</td><td><b>${f[1]}</b></td></tr>`).join("")}</table>
    ${c.nota ? `<p class="aviso">Altitud corregida a ${c.altitud} msnm: ${esc(c.nota)}.</p>` : ""}
    <p class="nota">Valores del Apéndice 4C (Tablas C.1, C.2 y C.3). Con el criterio óptimo se usa Q = 15 (grupo A) o Q = 5 (grupo B) para la estructura principal y el periodo de retorno fijo para recubrimientos.</p>`
    : `<p class="nota">Elige una ciudad para llenar VR, altitud y temperatura, o captura los valores directamente.</p>`;
}
function aplicarCiudad() {
  const c = S.ciudades.find(x => x.ciudad === S.sitio.ciudad);
  if (!c) return;
  const g = S.sitio.grupo || "B";
  const T = { A: c.T200, B: c.T50, C: c.T10 }[g];
  const optimo = S.sitio.criterio === "optimo" && g !== "C";
  const VR = optimo ? (g === "A" ? c.Q15 : c.Q5) : T;
  Object.assign(S.sitio, { VR, altitud: c.altitud, temperatura: c.temperatura, VR_recubrimientos: optimo ? T : null });
  renderSitio();
  aviso(optimo ? `VR = VRO = ${VR} km/h (Q = ${g === "A" ? 15 : 5}); recubrimientos con T fijo: ${T} km/h`
    : `VR = ${T} km/h (${S.sitio.ciudad}, grupo ${g})`);
}

/* ------------------------------------------------------------ casos */
function renderTarjetas() {
  const cont = $("#tarjetasCasos"); cont.innerHTML = "";
  for (const [k, f] of Object.entries(S.forms.casos)) {
    cont.append(E("div", { class: "caso" + (k === S.caso ? " sel" : ""), onclick: () => elegirCaso(k) ,
      html: `${svgIcono(f.icono)}<b>${f.nombre}</b><small>${f.desc}</small>` }));
  }
}
function elegirCaso(k, conservar) {
  if (k !== S.caso || !conservar) { S.caso = k; if (!conservar) S.datos = valoresIniciales(S.forms.casos[k].campos); }
  renderTarjetas(); renderCaso(); marcarSucio(); ir("sitio");
}

/* ------------------------------------------------------------ navegación */
function ir(v) {
  $$(".vista").forEach(s => s.classList.toggle("visible", s.id === "vista-" + v));
  $$("#nav button").forEach(b => b.classList.toggle("activo", b.dataset.vista === v));
  if ((v === "resultados" || v === "diagramas" || v === "sap" || v === "reporte" || v === "vista3d") && S.sucio) calcular(true);
  else if (v === "vista3d") cargar3D();
  if (v === "planos") cargarPlanos();
  if (v === "canalones") renderCanal();
}
/* ------------------------------------------------------------ planos 2D */
async function cargarPlanos() {
  const cont = $("#contPlano");
  if (S.caso !== "edificio") { cont.innerHTML = '<div class="vacio">Los planos se generan para «Construcción cerrada» (naves a una o dos aguas y techo plano).</div>'; $("#cuadroPerfiles").innerHTML = ""; return; }
  if (S.planos && !S.planosSucio) { pintarPlano(); return; }
  try {
    cargando(true);
    S.planos = await api("/api/planos", { proyecto: proyecto() }); S.planosSucio = false;
    if (S.planos.vacio) { cont.innerHTML = '<div class="vacio">Este caso no tiene planos.</div>'; return; }
    pintarPlano();
  } catch (e) { aviso(e.message, "error"); } finally { cargando(false); }
}
function pintarPlano() {
  const P = S.planos, nombres = [["planta", "Planta de cubierta"], ["marco", "Marco tipo"], ["lateral", "Elevación lateral"], ["testero", "Testero"]];
  S.planoActivo = S.planoActivo || "planta"; S.zoomPlano = S.zoomPlano || 1;
  const pt = $("#pestanasPlanos"); pt.innerHTML = "";
  for (const [k, t] of nombres) pt.append(E("button", { class: k === S.planoActivo ? "activo" : "", onclick: () => { S.planoActivo = k; pintarPlano(); } }, t));
  const cont = $("#contPlano"); cont.innerHTML = P[S.planoActivo] || "";
  const svg = cont.querySelector("svg"); if (svg) svg.style.width = (100 * S.zoomPlano) + "%";
  const nom = Object.fromEntries((S.forms.perfiles.grupos || []).map(g => [g[0], g[1]]));
  $("#cuadroPerfiles").innerHTML = `<table class="tabla-ed cuadro"><tr><th>Elemento</th><th>Perfil</th></tr>${(P.perfiles || []).map(([g, n]) => `<tr><td>${nom[g] || g}</td><td><b>${n}</b></td></tr>`).join("")}</table>`;
}
/* ------------------------------------------------------------ canalones */
function renderCanal() {
  if (!S.canal) S.canal = valoresIniciales(S.forms.canalones);
  render($("#formCanal"), S.forms.canalones, S.canal, renderCanal);
}
function canalDesdeCaso() {
  const d = S.datos, c = S.canal;
  if (S.caso === "edificio") Object.assign(c, { techo: d.techo === "cuatro_aguas" ? "dos_aguas" : d.techo, ancho: +d.ancho, largo: +d.largo,
    h_alero: +d.h_alero, n_claros: 1, sep_max: +d.sep_marcos || 0 });
  else if (S.caso === "claros_multiples") Object.assign(c, { techo: "dos_aguas", ancho: +d.claro, largo: +d.largo, h_alero: +d.h_alero, n_claros: +d.n_claros });
  else if (S.caso === "arco") Object.assign(c, { techo: "dos_aguas", ancho: +d.d, largo: +d.b, h_alero: +d.h || 0.5, n_claros: 1, sep_max: +d.sep_arcos || 0 });
  else { aviso("Captura las medidas: este tipo de estructura no tiene canalones definidos."); return; }
  renderCanal(); aviso("Medidas tomadas de la estructura", "ok");
}
async function calcularCanal() {
  try {
    cargando(true);
    const r = await api("/api/canalones", { datos: S.canal });
    const tabla = (cols, filas) => `<table class="tabla-ed"><tr>${cols.map(c => `<th>${c}</th>`).join("")}</tr>${filas.map(f => `<tr>${f.map(v => `<td class="${v === "NO" ? "mal" : v === "Sí" ? "bien" : ""}">${v}</td>`).join("")}</tr>`).join("")}</table>`;
    $("#resCanal").className = "";
    $("#resCanal").innerHTML = `<div class="${r.ok ? "ok" : "aviso"}">${r.ok ? "Los canalones y los bajantes tienen capacidad suficiente." : "Algún canalón o bajante NO tiene capacidad: aumenta la sección, la pendiente, el diámetro o el número de bajantes."}</div>
      ${tabla(["Dato", "Valor"], r.datos)}<h3>Revisión por canalón</h3>${tabla(r.columnas, r.filas)}
      <h3>Lista de materiales</h3>${tabla(["Concepto", "Cantidad", "Unidad"], r.materiales)}<p class="nota">${r.nota}</p>`;
    $("#dibCanal").innerHTML = r.planta + r.seccion;
  } catch (e) { aviso(e.message, "error"); } finally { cargando(false); }
}
/* Reparto de columnas (misma regla que viento/util.py: posiciones > número > separación) */
function ejesJS(L, sep, lista, n) {
  if (lista && lista.length >= 2) return [...new Set(lista.map(p => Math.min(Math.max(+p, 0), L)))].sort((a, b) => a - b);
  if (n >= 2) return Array.from({ length: n }, (_, i) => L * i / (n - 1));
  if (lista && lista.length === 1 && +lista[0] > 0) return ejesJS(L, +lista[0]);
  if (sep > 0) { const m = Math.max(1, Math.round(L / sep)); return Array.from({ length: m + 1 }, (_, i) => L * i / m); }
  return [];
}
function actualizarResumenColumnas() {
  const caja = document.getElementById("resumenColumnas");
  if (!caja) return;
  const d = S.datos, arco = S.caso === "arco", naves = S.caso === "claros_multiples" || S.caso === "sierra";
  const Ly = +(arco ? d.b : d.largo) || 0, Lx = naves ? (+d.n_claros || 1) * (+d.claro || 0) : +(arco ? d.d : d.ancho) || 0;
  const deAnchos = (an, L) => { if (!Array.isArray(an) || !an.some(x => +x > 0)) return null;
    const p = [0]; for (const w of an) if (+w > 0) p.push(p[p.length - 1] + +w); if (p[p.length - 1] < L - 1e-6) p.push(L); return p.map(x => Math.min(x, L)); };
  const ey = ejesJS(Ly, +(arco ? d.sep_arcos : naves ? d.sep_columnas : d.sep_marcos) || (arco ? 6 : 7.5), deAnchos(d.anchos_crujias_y, Ly) || d.ejes_col_largo, +d.crujias_y ? +d.crujias_y + 1 : 0);
  const ex = naves ? [0, Lx] : ejesJS(Lx, +d.sep_col_testero || (arco ? 4 : 6), deAnchos(d.anchos_crujias_x, Lx) || d.ejes_col_testero, +d.crujias_x ? +d.crujias_x + 1 : 0);
  const f = v => (+v).toLocaleString("es-MX", { maximumFractionDigits: 2 });
  // largueros de muro (misma regla que viento/largueros_muro.py)
  const hm = arco ? (+d.h > 0 ? +d.h : (+d.h || 0) + (+d.rc || 0)) : +d.h_alero || 0;
  const sv = +d.n_largueros_muro > 0 && hm > 0 ? hm / (+d.n_largueros_muro + 1) : (+d.sep_largueros_muro || 1.5);
  const niv = []; for (let i = 1; sv > 0 && sv * i < hm - 1e-6 && i < 200; i++) niv.push(sv * i);
  const anchos = e => { const w = e.slice(1).map((v, i) => f(v - e[i])); return new Set(w).size > 1 ? w.join(", ") : (w[0] || ""); };
  const orillas = e => e.length > 1 ? ` · columnas de orilla con ½ ancho tributario: ${f((e[1] - e[0]) / 2)} y ${f((e[e.length - 1] - e[e.length - 2]) / 2)} m` : "";
  const W = 300, H = 170, k = Math.min((W - 60) / Math.max(Lx, 1), (H - 50) / Math.max(Ly, 1));
  const X = x => 30 + x * k, Y = y => H - 25 - y * k;
  let svg = `<svg viewBox="0 0 ${W} ${H}" class="planta-col"><rect x="${X(0)}" y="${Y(Ly)}" width="${Lx * k}" height="${Ly * k}" fill="#eef4fb" stroke="#1f4e79"/>`;
  const pts = new Set();
  for (const y of ey) { pts.add(`${X(0)},${Y(y)}`); pts.add(`${X(Lx)},${Y(y)}`); }
  for (const x of ex) { pts.add(`${X(x)},${Y(0)}`); pts.add(`${X(x)},${Y(Ly)}`); }
  for (const y of ey) svg += `<line x1="${X(0)}" y1="${Y(y)}" x2="${X(Lx)}" y2="${Y(y)}" stroke="#9cc3f5" stroke-dasharray="3 3"/>`;
  if (!naves && Array.isArray(d.muros_viento)) {
    const L = { x0: [X(0), Y(0), X(0), Y(Ly)], x1: [X(Lx), Y(0), X(Lx), Y(Ly)], y0: [X(0), Y(0), X(Lx), Y(0)], y1: [X(0), Y(Ly), X(Lx), Y(Ly)] };
    for (const [m, [a1, b1, a2, b2]] of Object.entries(L)) if (!d.muros_viento.includes(m)) {
      svg += `<line x1="${a1}" y1="${b1}" x2="${a2}" y2="${b2}" stroke="#9aa5b1" stroke-width="7" stroke-dasharray="4 3"/>`;
      svg += `<text x="${(a1 + a2) / 2 + (m === "x1" ? 14 : m === "x0" ? -14 : 0)}" y="${(b1 + b2) / 2 + (m === "y0" ? 13 : m === "y1" ? -6 : 4)}" font-size="10" text-anchor="middle" fill="#5b6675">vecino</text>`;
    }
  }
  for (const p of pts) { const [a, b] = p.split(","); svg += `<rect x="${+a - 3.5}" y="${+b - 3.5}" width="7" height="7" fill="#1f6feb"/>`; }
  svg += `<text x="${X(0)}" y="${H - 6}" font-size="11" text-anchor="start" fill="#5b6675">X = ${f(Lx)} m · ${ex.length - 1} crujías</text>
    <text x="12" y="${Y(Ly / 2)}" font-size="11" text-anchor="middle" fill="#5b6675" transform="rotate(-90 12 ${Y(Ly / 2)})">Y = ${f(Ly)} m · ${ey.length - 1} crujías</text></svg>`;
  const aviso1 = [["muros longitudinales", d.ejes_col_largo], ["testeros", d.ejes_col_testero]].filter(([, l]) => l && l.length === 1)
    .map(([n, l]) => `<div class="aviso">En posiciones de ${n} escribiste un solo valor (${f(l[0])}); se toma como ancho de crujía. Para crujías desiguales escribe todos los ejes: 0, 10, 20…</div>`).join("");
  caja.innerHTML = `${aviso1}<b>Así quedan tus crujías y columnas</b>${svg}
    <div><b>En Y (muros longitudinales):</b> ${ey.length - 1} crujías de ${anchos(ey)} m → ${ey.length} ejes de columnas en y = ${ey.map(f).join(", ")} m<span class="orilla">${orillas(ey)}</span></div>
    ${naves ? `<div class="nota">Columnas en los dos muros largos (a y s de la figura). Los testeros se revisan como en «Construcción cerrada».</div>`
    : `<div><b>En X (testeros):</b> ${ex.length - 1} crujías de ${anchos(ex)} m → ${ex.length} ejes de columnas en x = ${ex.map(f).join(", ")} m<span class="orilla">${orillas(ex)}</span></div>
    <div class="nota">Total ${pts.size} columnas en el perímetro (las de esquina cuentan en ambos muros).</div>`}
    <div><b>Largueros de muro:</b> ${niv.length} por muro hasta ${f(hm)} m, separación ${f(sv)} m → z = ${niv.map(f).join(", ")} m${naves ? "" : " (en los testeros siguen hasta la cubierta)"}</div>
    ${!naves && Array.isArray(d.muros_viento) && d.muros_viento.length < 4 ? `<div><b>Muros con vecino (sin viento, Cpe = 0):</b> ${["x0", "x1", "y0", "y1"].filter(m => !d.muros_viento.includes(m)).map(m => ({ x0: "x = 0", x1: arco ? "x = d" : "x = claro", y0: "testero y = 0", y1: arco ? "testero y = b" : "testero y = largo" })[m]).join(", ")} (en gris en el plano)</div>` : ""}
    ${d.carga_muros && d.carga_muros !== "presion"
      ? `<div class="ok">Resultados → ${[/columnas/.test(d.carga_muros) ? "«Columnas de muros»" : "", /largueros/.test(d.carga_muros) ? "«Largueros de muro»" : ""].filter(Boolean).join(" y ")}: w en kgf/m (o en las unidades elegidas arriba).</div>`
      : `<div class="aviso">Ahora los muros salen como presión (kgf/m²). Para w en kgf/m elige arriba columnas o largueros, o captura el número de crujías o de largueros.</div>`}`;
}
function marcarSucio() { setTimeout(() => { actualizarResumenColumnas(); $$(".ed-crujias").forEach(pintarEditorCrujias); }); S.sucio = true; S.modeloSucio = true; S.planosSucio = true; $("#estadoLateral").textContent = "Datos modificados – sin calcular"; }

function proyecto() { return { formato: "mdoc-viento-1", nombre: $("#nombreProyecto").value, caso: S.caso, sitio: S.sitio, datos: S.datos }; }
function cargarProyecto(p) {
  S.caso = p.caso;
  S.sitio = Object.assign(valoresIniciales(S.forms.sitio), p.sitio);
  S.datos = Object.assign(valoresIniciales(S.forms.casos[p.caso].campos), p.datos);
  if (p.nombre) $("#nombreProyecto").value = p.nombre;
  renderTarjetas(); renderSitio(); renderCaso(); marcarSucio();
}

/* ------------------------------------------------------------ cálculo */
async function calcular(silencioso) {
  cargando(true);
  try {
    S.res = await api("/api/calcular", { proyecto: proyecto(), unidades: S.unidades });
    S.sucio = false;
    $("#estadoLateral").textContent = "Calculado ✓ " + new Date().toLocaleTimeString();
    renderResultados(); renderDiagramas(); renderPatrones(); renderGruposReporte();
    if ($("#vista-vista3d").classList.contains("visible")) cargar3D();
    if (!silencioso) { aviso("Cálculo terminado", "ok"); ir("resultados"); }
  } catch (e) { aviso(e.message, "error"); }
  finally { cargando(false); }
}

const fmt = (x, d = 2) => (+x).toLocaleString("es-MX", { minimumFractionDigits: d, maximumFractionDigits: d });
function renderResultados() {
  const r = S.res;
  $("#sinResultados").hidden = true; $("#contResultados").hidden = false;
  $("#advertencias").innerHTML = r.advertencias.map(a => `<div class="aviso">⚠ ${a}</div>`).join("");
  const kp = [["Presión dinámica de base qz(h̄)", r.qz_txt, r.qz_si]];
  for (const p of r.pasos) {
    const m = p[0].match(/^VD = .* = ([\d.]+) km\/h/); if (m) kp.unshift(["Velocidad de diseño VD", m[1] + " km/h", p[1]]);
    const f = p[0].match(/^FRR = .* = ([\d.]+)/); if (f) kp.push(["Factor de respuesta de ráfaga", f[1], p[1]]);
    const g = p[0].match(/^G = .* = ([\d.]+)/); if (g) kp.push(["Factor G", g[1], p[1]]);
  }
  $("#kpis").innerHTML = kp.slice(0, 6).map(k => `<div class="kpi"><small>${k[0]}</small><b>${k[1]}</b><em>${k[2]}</em></div>`).join("");
  $("#tablaPasos").innerHTML = r.pasos.map(p => `<tr><td>${esc(p[0])}</td><td>${esc(p[1])}</td></tr>`).join("");
  const grupos = [...new Set(r.tablas.map(t => t.grupo || "Resultados"))];
  if (!grupos.includes(S.grupoActivo)) S.grupoActivo = grupos[0];
  $("#pestanasGrupos").innerHTML = "";
  for (const g of grupos) $("#pestanasGrupos").append(E("button", { class: g === S.grupoActivo ? "activo" : "",
    onclick: () => { S.grupoActivo = g; renderResultados(); } }, g));
  const cont = $("#tablasResultados"); cont.innerHTML = "";
  for (const t of r.tablas.filter(t => (t.grupo || "Resultados") === S.grupoActivo)) {
    const tabla = E("table", {}, E("tr", {}, t.columnas.map(c => E("th", {}, c))),
      t.filas.map(f => E("tr", {}, f.map(v => { const s = String(v); return E("td", { class: /^-\d/.test(s) ? "neg" : "" }, s); }))));
    cont.append(E("div", { class: "tarjeta" }, E("h2", {}, t.titulo), E("div", { class: "tabla-res" }, tabla),
      t.nota ? E("p", { class: "nota" }, t.nota) : null));
  }
}
const esc = s => String(s).replace(/[&<>]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;" }[c]));

function renderDiagramas() {
  const dirs = Object.keys(S.res.svgs);
  if (!dirs.includes(S.dirActiva)) S.dirActiva = dirs[0];
  $("#pestanasDir").innerHTML = "";
  if (dirs.length > 1 || dirs[0] !== "None")
    for (const d of dirs) $("#pestanasDir").append(E("button", { class: d === S.dirActiva ? "activo" : "",
      onclick: () => { S.dirActiva = d; renderDiagramas(); } }, d === "None" ? "Diagrama" : `θ = ${d}°`));
  $("#lienzo").innerHTML = S.res.svgs[S.dirActiva] || '<div class="vacio">Sin diagrama para este caso.</div>';
}
function renderPatrones() {
  const l = $("#listaPatrones"); l.innerHTML = "";
  if (!S.res.patrones.length) { l.innerHTML = '<div class="vacio">Este caso no genera patrones exportables.</div>'; return; }
  for (const p of S.res.patrones) l.append(E("label", {}, E("input", { type: "checkbox", checked: true, value: p.nombre }),
    E("b", {}, etiquetaPatron(p)), E("span", { class: "nota" }, p.descripcion)));
  const din = S.res.patrones.some(p => p.dinamico);
  $("#sapMuros").disabled = $("#sapCubierta").disabled = din;
  if (!din) {
    $("#sapMuros").value = /columnas/.test(S.datos.carga_muros || "") && (S.caso === "edificio" || S.caso === "arco") ? "columnas" : "areas";
    $("#sapCubierta").value = S.datos.carga_cubierta === "largueros" ? "largueros" : "areas";
  }
  if (din) $("#logSap").textContent = "Análisis dinámico: las fuerzas Feq de cada nivel se reparten entre los nudos de ese nivel.";
}
function renderGruposReporte() {
  const g = [...new Set(S.res.tablas.map(t => t.grupo))];
  $("#gruposReporte").innerHTML = "";
  for (const x of g) $("#gruposReporte").append(E("span", { class: "chip on", onclick: e => e.target.classList.toggle("on") }, x));
}

/* ------------------------------------------------------------ acciones */
async function generarReporte(formato) {
  if (S.sucio) await calcular(true);
  cargando(true);
  try {
    const grupos = $$("#gruposReporte .chip.on").map(c => c.textContent);
    const meta = { proyecto: $("#metaProyecto").value || $("#nombreProyecto").value, ubicacion: $("#metaUbicacion").value, autor: $("#metaAutor").value };
    const r = await api("/api/reporte", { proyecto: proyecto(), formato, meta, grupos, unidades: S.unidades });
    $("#rutaReporte").innerHTML = `Guardado en <b>${esc(r.ruta)}</b> · <a href="${r.url}">descargar</a>`;
    aviso("Reporte generado: " + r.ruta, "ok");
  } catch (e) { aviso(e.message, "error"); } finally { cargando(false); }
}
const modoSap = () => `${$("#sapMuros").value}+${$("#sapCubierta").value}`;
async function enviarSap() {
  if (S.sucio) await calcular(true);
  const patrones = $$("#listaPatrones input:checked").map(i => i.value);
  if (!patrones.length) return aviso("Selecciona al menos un patrón", "error");
  cargando(true);
  $("#logSap").textContent = `Conectando con ${S.programa}…`;
  try {
    const r = await api("/api/sap", { proyecto: proyecto(), programa: S.programa, eje_x: $("#sapEje").value,
      modo: modoSap(), prefijo: $("#sapPrefijo").value, patrones, combinaciones: opcionesCombos(),
      seleccion: $("#sapSeleccion").checked, locales: $("#sapLocales").checked, nombres: $("#sapNombres").value, uniforme: $("#sapUniforme").value });
    $("#logSap").textContent = `✓ ${r.patrones.length} patrones creados, ${r.asignaciones} asignaciones.\n\n` + r.resumen.join("\n");
    aviso(`Cargas enviadas a ${S.programa}`, "ok");
  } catch (e) { $("#logSap").textContent = "✗ " + e.message; aviso(e.message, "error"); }
  finally { cargando(false); }
}

// nombre del patrón igual que en SAP2000/ETABS (V00-CUB1, V90-CUB1-CPI-0.10…) o el interno si se eligió W0_T1_I1
function etiquetaPatron(p) {
  const sel = document.getElementById("sapNombres");
  return sel && sel.value === "w" ? p.nombre : (p.etiqueta || p.nombre);
}
function opcionesCombos() {
  if (!$("#cbCrear").checked) return null;
  return { grupo: $("#cbGrupo").value, estilo: $("#cbEstilo").value, reemplazar: $("#cbReemplazar").checked, solo_faltantes: $("#cbFaltantes").checked, servicio: $("#cbServicio").checked,
    muertas: $("#cbMuertas").value.trim(), viva_max: $("#cbVm").value.trim(), viva_inst: $("#cbVi").value.trim() };
}

/* ------------------------------------------------------------ servicio */
function filaEntrepiso(e = { nombre: "", altura: 3, desp: 0, fragiles: false }) {
  return E("tr", {}, E("td", {}, E("input", { value: e.nombre, "data-k": "nombre" })), E("td", {}, E("input", { type: "number", step: "any", value: e.altura, "data-k": "altura" })),
    E("td", {}, E("input", { type: "number", step: "any", value: e.desp, "data-k": "desp" })),
    E("td", {}, E("input", { type: "checkbox", checked: e.fragiles, "data-k": "fragiles" })),
    E("td", {}, E("button", { onclick: ev => ev.target.closest("tr").remove() }, "✕")));
}
function agregarDir(nombre = "X") {
  const tb = E("tbody", {}, filaEntrepiso({ nombre: "Entrepiso 1", altura: 3, desp: 0, fragiles: false }));
  const caja = E("div", { class: "tarjeta serv" },
    E("div", { class: "campo" }, E("span", {}, E("b", {}, "Dirección")), E("input", { value: nombre, class: "dirNombre" })),
    E("table", {}, E("tr", {}, ["Entrepiso", "Altura (m)", "Desplazamiento relativo (mm)", "No estructurales frágiles", ""].map(t => E("th", {}, t))), tb),
    E("button", { class: "sec", onclick: () => tb.append(filaEntrepiso({ nombre: `Entrepiso ${tb.rows.length + 1}`, altura: 3, desp: 0 })) }, "+ Entrepiso"),
    E("div", { class: "campo" }, E("span", {}, "Altura total H (m)"), E("input", { type: "number", step: "any", class: "H" })),
    E("div", { class: "campo" }, E("span", {}, "Desplazamiento en la azotea (mm)"), E("input", { type: "number", step: "any", class: "azotea" })));
  $("#dirsServicio").append(caja);
}
async function revisarServicio() {
  const direcciones = $$("#dirsServicio .serv").map(c => ({
    nombre: $(".dirNombre", c).value, H: $(".H", c).value, azotea: $(".azotea", c).value,
    entrepisos: $$("tbody tr", c).map(tr => Object.fromEntries($$("input", tr).map(i => [i.dataset.k, i.type === "checkbox" ? i.checked : i.value])))
  }));
  try {
    const r = await api("/api/servicio", { direcciones });
    $("#resServicio").innerHTML = r.map(d => `<div class="tarjeta"><h2>${esc(d.titulo)}</h2>${d.tablas.map(t => `<h3>${esc(t.titulo)}</h3>
      <div class="tabla-res"><table><tr>${t.columnas.map(c => `<th>${esc(c)}</th>`).join("")}</tr>
      ${t.filas.map(f => `<tr>${f.map(v => `<td class="${v === "CUMPLE" ? "cumple" : v === "NO CUMPLE" ? "nocumple" : ""}">${esc(v)}</td>`).join("")}</tr>`).join("")}</table></div>`).join("")}</div>`).join("");
  } catch (e) { aviso(e.message, "error"); }
}

/* ------------------------------------------------------------ unidades */
function unidadesActuales() {
  const U = S.info.unidades, base = U.sistemas[S.unidades.sistema] || U.sistemas[U.por_defecto];
  const u = { P: base.P, W: base.W, F: base.F, M: base.M, secundaria: "" };
  if (S.unidades.sistema === "personal") for (const k of ["P", "W", "F", "M", "secundaria"]) if (S.unidades[k] !== undefined) u[k] = S.unidades[k];
  return u;
}
function renderUnidades() {
  const U = S.info.unidades, sel = $("#selUnidades");
  sel.innerHTML = "";
  for (const [k, v] of Object.entries(U.sistemas)) sel.append(E("option", { value: k, selected: k === S.unidades.sistema }, v.nombre));
  sel.append(E("option", { value: "personal", selected: S.unidades.sistema === "personal" }, "Personalizadas…"));
  const u = unidadesActuales();
  const cont = $("#panelUnidades"); cont.innerHTML = "";
  const nombres = { P: "Presiones", W: "Cargas lineales (por marco)", F: "Fuerzas", M: "Momentos" };
  for (const k of ["P", "W", "F", "M"]) cont.append(E("label", { class: "campo" }, E("span", {}, nombres[k]),
    E("select", { onchange: e => { S.unidades = Object.assign(unidadesActuales(), { sistema: "personal", [k]: e.target.value }); cambiarUnidades(); } },
      U[k].map(n => E("option", { value: n, selected: n === u[k] }, n)))));
  cont.append(E("label", { class: "campo" }, E("span", {}, "Presión también en (entre paréntesis)"),
    E("select", { onchange: e => { S.unidades = Object.assign(unidadesActuales(), { sistema: "personal", secundaria: e.target.value }); cambiarUnidades(); } },
      E("option", { value: "" }, "— ninguna —"), U.P.map(n => E("option", { value: n, selected: n === u.secundaria }, n)))));
  $("#chipUnidades").textContent = `${u.P}${u.secundaria ? " (" + u.secundaria + ")" : ""} · ${u.W} · ${u.F}`;
}
function cambiarUnidades() {
  localStorage.setItem("mdoc_unidades", JSON.stringify(S.unidades));
  renderUnidades();
  if (S.res) { S.sucio = true; calcular(true); }
  actualizarUnidad3D();
}
function actualizarUnidad3D() {
  if (!S.v3d || !S.info) return;
  const U = S.info.unidades, u = unidadesActuales();
  S.v3d.setUnidad({ f: U.factores.P[u.P], nombre: u.P, nd: U.decimales.P[u.P], ff: U.factores.F[u.F], nf: u.F,
    fw: U.factores.W[u.W], nw: u.W });
  leyenda3D();
}

/* ------------------------------------------------------------ vista 3D */
async function cargar3D() {
  if (!S.v3d) {
    S.v3d = new Vista3D($("#lienzo3d"), $("#capa3d"));
    if (!S.v3d.ok) { $("#sin3d").hidden = false; $("#sin3d").textContent = "Este equipo no tiene WebGL; actualiza el controlador de video o usa Edge/Chrome recientes."; return; }
    actualizarUnidad3D();
  }
  if (!S.modeloSucio && S.modelo) { S.v3d.dibujar(); return; }
  cargando(true);
  try {
    S.modelo = await api("/api/modelo3d", { proyecto: proyecto() });
    S.modeloSucio = false;
    if (S.modelo.vacio) { $("#sin3d").hidden = false; return; }
    $("#sin3d").hidden = true;
    S.v3d.setModelo(S.modelo);
    const sel = $("#sel3dPatron"); sel.innerHTML = "";
    for (const p of S.modelo.patrones) sel.append(E("option", { value: p.nombre, selected: p.nombre === S.v3d.patron }, `${etiquetaPatron(p)} – ${p.descripcion}`));
    const dt = $("#det3d"); dt.innerHTML = "";
    const nom = { base: "Placa base y anclas", base_central: "Base de la columna central", rodilla: "Rodilla (columna–viga)",
      cumbrera: "Cumbrera (empalme)", armadura_columna: "Armadura a columna", nudo_armadura: "Nudo de armadura",
      clip: "Larguero CF, clip y lámina", tornapunta: "Tornapunta del larguero", tensor: "Tensores de largueros",
      larguero_muro: "Larguero de muro a columna", contraventeo: "Contraventeo", empotre: "Empotre del voladizo" };
    dt.append(E("button", { class: "activo", onclick: e => detalle3D(null, e.target) }, "Modelo completo"));
    for (const t of S.v3d.tiposConexion()) dt.append(E("button", { onclick: e => detalle3D(t, e.target) }, nom[t] || t));
    leyenda3D();
  } catch (e) { aviso(e.message, "error"); } finally { cargando(false); }
}
function detalle3D(t, boton) {
  $$("#det3d button").forEach(b => b.classList.toggle("activo", b === boton));
  S.v3d.verDetalle(t); tablaLin3D();
  $("#leyenda3d").hidden = !!t;
  $("#notaDetalle").hidden = !t;
}
/* Tabla fija con la carga lineal de cada larguero, larguero de muro y columna del patrón elegido */
function tablaLin3D() {
  const v = S.v3d, caja = $("#tarjetaLin3d");
  const filas = v && !v.detalle && v.tablaLin;
  caja.hidden = !(filas && filas.length);
  if (caja.hidden) return;
  const f2 = x => (+x).toLocaleString("es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const [a0, a1] = v.modelo.caja, X = a1[0], Yl = a1[1];
  const muro = (p, q) => {                       // muro según la dirección de la barra (q) o la posición (columnas)
    const alY = q ? Math.abs(q[1] - p[1]) > Math.abs(q[0] - p[0]) : null;
    if (alY !== false && Math.abs(p[0] - a0[0]) < 0.6) return "x = 0";
    if (alY !== false && Math.abs(p[0] - X) < 0.6) return "x = claro";
    if (alY !== true && Math.abs(p[1] - a0[1]) < 0.6) return "testero y = 0";
    if (alY !== true && Math.abs(p[1] - Yl) < 0.6) return "testero y = largo";
    return "";
  };
  const grupos = { cub: new Map(), muro: new Map(), col: new Map() };
  for (const { b, lo, hi, tr: trF } of filas) {
    let g, k, pos;
    if (b.t === "Larguero de cubierta") { g = "cub"; k = b.a[0].toFixed(2); pos = `x = ${f2(b.a[0])} m, z = ${f2((b.a[2] + b.b[2]) / 2)} m`; }
    else if (b.t === "Larguero de muro") { const mm = muro(b.a, b.b); g = "muro"; k = mm + "|" + b.a[2].toFixed(2); pos = `${mm}, z = ${f2(b.a[2])} m`; }
    else { g = "col"; k = b.a[0].toFixed(2) + "|" + b.a[1].toFixed(2) + "|" + lo.toFixed(3); pos = `${b.t.replace("Columna", "Col.")} (x = ${f2(b.a[0])}, y = ${f2(b.a[1])}) ${muro(b.a)}`; }
    const tr = trF ?? b.trib ?? null;
    const r = grupos[g].get(k) || { pos, lo, hi, n: 0, tr };
    r.lo = Math.min(r.lo, lo); r.hi = Math.max(r.hi, hi); r.n++; grupos[g].set(k, r);
  }
  const celda = r => { const c = r.hi >= 0 && r.lo >= 0 ? "#0b4fb3" : r.hi <= 0 ? "#b3131f" : "#5b6675";
    const txt = Math.abs(r.hi - r.lo) < 0.01 ? v.fmtW(r.lo) : `${v.fmtW(r.lo).replace(/ [^ ]+$/, "")} … ${v.fmtW(r.hi)}`;
    return `<td style="color:${c};font-weight:600">${txt}</td>`; };
  const tabla = (titulo, pref, m, orden) => {
    if (!m.size) return "";
    const rs = [...m.values()]; if (orden) rs.sort(orden);
    const ancho = r => r.tr == null ? "" : `${f2(r.tr)} m`;
    return `<div><h3>${titulo} (${rs.length})</h3><table class="tabla-ed"><tr><th></th><th>Posición</th><th>Ancho trib.</th><th>w</th></tr>${rs.map((r, i) => `<tr><td>${pref}${i + 1}</td><td>${r.pos}</td><td>${ancho(r)}</td>${celda(r)}</tr>`).join("")}</table></div>`;
  };
  $("#tablaLin3d").innerHTML = tabla("Largueros de cubierta", "LC", grupos.cub, (p, q) => parseFloat(p.pos.slice(4)) - parseFloat(q.pos.slice(4)))
    + tabla("Largueros de muro", "LM", grupos.muro, (p, q) => p.pos.localeCompare(q.pos, "es", { numeric: true }))
    + tabla("Columnas", "C", grupos.col);
}
function leyenda3D() {
  const v = S.v3d; if (!v || !v.modelo) return;
  setTimeout(tablaLin3D);
  const L = $("#leyenda3d");
  const pres = v.patron && v.modelo.presiones[v.patron];
  const lin = v.op.largueros && v.patron && v.modelo.lineales && v.modelo.lineales[v.patron];
  $("#chkLargueros").hidden = !(v.modelo.lineales && Object.keys(v.modelo.lineales).length);
  $("#chkValoresLin").hidden = !v.modelo.lineal_cubierta;
  if (!pres) { L.innerHTML = v.patron && v.modelo.fuerzas[v.patron] ? "<b>Fuerzas por nivel</b><br><span class='nota'>Flechas proporcionales a la fuerza Feq de cada nivel.</span>" : ""; return; }
  const m = v.pmax || 1, pasos = [-1, -0.6, -0.2, 0.2, 0.6, 1];
  const conPresion = pres.some(x => x !== null);
  L.innerHTML = `${conPresion ? `<b>Presión neta pz</b><div class="barra-color"></div>
    <div class="escala">${pasos.map(t => `<span>${v.fmtP(t * m).replace(/ [^ ]+$/, "")}</span>`).join("")}</div>
    <small>${v.u.nombre} · rojo succión, azul empuje · mín ${v.fmtP(v.pmin)} · máx ${v.fmtP(v.pmaxv)}</small>` : ""}
    ${lin ? `<div class="lin3d"><b>${v.modelo.lineal_cubierta && v.modelo.lineal_muros ? "Largueros de cubierta y elementos de muro" : v.modelo.lineal_muros ? "Columnas / largueros de muro" : "Largueros de cubierta"}: w = pz × ancho tributario</b><small>${v.u.nw} · mín ${v.fmtW(v.wmin)} · máx ${v.fmtW(v.wmax)}</small></div>` : ""}
    ${(v.modelo.superficies_sin_presion || []).length ? `<small class="nota">Sin color de presión (gris): ${v.modelo.superficies_sin_presion.map(x => x === "cubierta" ? "cubierta" : "muros").join(" y ")}, porque esa carga va como w en las barras.</small>` : ""}`;
}

/* ------------------------------------------------------------ inicio */
async function iniciar() {
  [S.forms, S.ciudades, S.ejemplos, S.info] = await Promise.all([api("/api/formularios"), api("/api/ciudades"), api("/api/ejemplos"), api("/api/info")]);
  renderUnidades();
  $("#selUnidades").onchange = e => { S.unidades = e.target.value === "personal" ? Object.assign(unidadesActuales(), { sistema: "personal" }) : { sistema: e.target.value }; cambiarUnidades(); };
  $("#chipUnidades").onclick = () => { $("#panelUnidades").hidden = !$("#panelUnidades").hidden; };
  document.addEventListener("click", e => { if (!e.target.closest(".unidades-barra")) $("#panelUnidades").hidden = true; });
  $("#sel3dPatron").onchange = e => { S.v3d.setPatron(e.target.value); leyenda3D(); };
  $$("#opc3d input").forEach(i => i.onchange = () => { S.v3d.setOpciones({ [i.dataset.o]: i.checked }); leyenda3D(); });
  $$("#vistas3d button").forEach(b => b.onclick = () => S.v3d && S.v3d.vista(b.dataset.v));
  $("#btn3dPng").onclick = () => { if (!S.v3d) return; const a = E("a", { href: S.v3d.cv.toDataURL("image/png"), download: ($("#nombreProyecto").value || "modelo") + "_3D.png" }); document.body.append(a); a.click(); a.remove(); };
  S.sitio = valoresIniciales(S.forms.sitio);
  S.datos = valoresIniciales(S.forms.casos[S.caso].campos);
  for (const k of Object.keys(S.ejemplos)) $("#selEjemplo").append(E("option", { value: k }, k));
  renderTarjetas(); renderSitio(); renderCaso();
  $$("#nav button").forEach(b => b.onclick = () => ir(b.dataset.vista));
  $("#btnCanal").onclick = calcularCanal;
  $("#btnCanalCaso").onclick = canalDesdeCaso;
  $("#btnZoomMas").onclick = () => { S.zoomPlano = Math.min(4, (S.zoomPlano || 1) * 1.25); if (S.planos) pintarPlano(); };
  $("#btnZoomMenos").onclick = () => { S.zoomPlano = Math.max(0.5, (S.zoomPlano || 1) / 1.25); if (S.planos) pintarPlano(); };
  $("#btnSvg").onclick = () => { if (!S.planos) return; const blob = new Blob([S.planos[S.planoActivo]], { type: "image/svg+xml" });
    const a = E("a", { href: URL.createObjectURL(blob), download: ($("#nombreProyecto").value || "nave") + "_" + S.planoActivo + ".svg" }); document.body.append(a); a.click(); a.remove(); };
  $("#btnDxf").onclick = async () => { try { cargando(true); const r = await api("/api/planos", { proyecto: proyecto(), dxf: true, nombre: ($("#nombreProyecto").value || "Planos_nave") + "_planos" });
    aviso("DXF guardado en: " + r.ruta, "ok"); if (r.url) { const a = E("a", { href: r.url }); document.body.append(a); a.click(); a.remove(); } } catch (e) { aviso(e.message, "error"); } finally { cargando(false); } };
  $("#btnCalcular").onclick = () => calcular();
  $("#btnNuevo").onclick = () => { if (confirm("¿Descartar el proyecto actual?")) { S.sitio = valoresIniciales(S.forms.sitio); elegirCaso(S.caso);
    S.ruta = null; $("#nombreProyecto").value = "Proyecto sin nombre"; $("#nombreProyecto").title = "Nombre del proyecto"; ir("inicio"); } };
  $("#selEjemplo").onchange = e => { if (!e.target.value) return; const p = S.ejemplos[e.target.value];
    cargarProyecto({ ...p, nombre: e.target.value }); S.ruta = null; e.target.value = ""; calcular(); };
  // Guardar: sobrescribe el archivo actual (o «nombre».mdocv.json en Documentos\MDOC Viento 2020); Guardar como: elige nombre y carpeta
  const nombreActual = () => { const n = $("#nombreProyecto").value.trim(); return n && n !== "Proyecto sin nombre" ? n : ""; };
  const fijarArchivo = (ruta, nombre) => { S.ruta = ruta; if (nombre && !nombreActual()) $("#nombreProyecto").value = nombre;
    $("#nombreProyecto").title = ruta ? "Archivo: " + ruta : "Nombre del proyecto"; };
  async function guardarEn(ruta) {
    try { const r = await api("/api/guardar", { proyecto: proyecto(), ruta, nombre: nombreActual() || "proyecto" });
      fijarArchivo(r.ruta, r.nombre); S.guardado = JSON.stringify(proyecto()); aviso("Guardado: " + r.ruta, "ok"); }
    catch (e) { aviso("No se pudo guardar: " + e.message, "error"); }
  }
  async function guardarComo() {
    try {
      const r = await api("/api/dialogo_guardar", { ruta: S.ruta, nombre: nombreActual() || "proyecto" });
      if (r.cancelado) return;
      if (r.ruta) { if (!nombreActual() || S.ruta) $("#nombreProyecto").value = r.nombre; await guardarEn(r.ruta); return; }
      // sin ventana de Windows: se pide el nombre y se guarda en Documentos\MDOC Viento 2020 (mismo nombre = se sobrescribe)
      const n = prompt("Nombre del archivo (se guarda en Documentos\\MDOC Viento 2020; si ya existe se sobrescribe):", nombreActual() || "proyecto");
      if (!n) return;
      $("#nombreProyecto").value = n.replace(/\.mdocv\.json$/i, ""); S.ruta = null; await guardarEn(null);
    } catch (e) { aviso(e.message, "error"); }
  }
  // si cambiaste el nombre del proyecto, «Guardar» usa ese nombre en la misma carpeta; con el mismo nombre sobrescribe
  const rutaConNombre = (ruta, nombre) => { const i = Math.max(ruta.lastIndexOf("\\"), ruta.lastIndexOf("/"));
    const base = ruta.slice(i + 1).replace(/\.mdocv\.json$/i, "");
    return !nombre || base === nombre ? ruta : ruta.slice(0, i + 1) + nombre.replace(/[^\w \-.()áéíóúÁÉÍÓÚñÑüÜ]/g, "_") + ".mdocv.json"; };
  $("#btnGuardar").onclick = () => (S.ruta ? guardarEn(rutaConNombre(S.ruta, nombreActual())) : (nombreActual() ? guardarEn(null) : guardarComo()));
  $("#btnGuardarComo").onclick = guardarComo;
  document.addEventListener("keydown", e => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "s") { e.preventDefault(); (e.shiftKey ? guardarComo : $("#btnGuardar").onclick)(); }
  });
  $("#btnAbrir").onclick = async () => {
    try {
      const r = await api("/api/dialogo_abrir", { ruta: S.ruta });
      if (r.cancelado) return;
      if (r.proyecto) { cargarProyecto(r.proyecto); fijarArchivo(r.ruta, r.nombre); if (!r.proyecto.nombre) $("#nombreProyecto").value = r.nombre;
        aviso("Proyecto abierto: " + r.ruta, "ok"); ir("estructura"); return; }
    } catch (e) { aviso(e.message, "error"); return; }
    $("#archivoAbrir").click();                     // sin ventana de Windows: selector del navegador
  };
  $("#archivoAbrir").onchange = async e => {
    const f = e.target.files[0]; if (!f) return;
    try { const p = JSON.parse(await f.text()); cargarProyecto(p); S.ruta = null;
      if (!p.nombre) $("#nombreProyecto").value = f.name.replace(/(\.mdocv)?\.json$/i, "");
      aviso("Proyecto abierto. «Guardar» lo guarda en Documentos\\MDOC Viento 2020 con su nombre", "ok"); ir("estructura"); }
    catch (er) { aviso("Archivo inválido: " + er.message, "error"); }
    e.target.value = "";
  };
  $$("#vista-reporte [data-formato]").forEach(b => b.onclick = () => generarReporte(b.dataset.formato));
  // logo del encabezado del PDF
  const pintarLogo = r => { const v = $("#logoVista"); v.innerHTML = "";
    v.append(r && r.imagen ? E("img", { src: r.imagen, alt: "Logo" }) : E("span", { class: "nota" }, "Sin logo")); };
  const logo = async (datos, msg) => { try { const r = await api("/api/logo", datos); pintarLogo(r); if (msg) aviso(msg, "ok"); }
    catch (e) { aviso(e.message, "error"); } };
  logo({ accion: "ver" });
  $("#logoGP").onclick = () => logo({ accion: "gp" }, "Se usará el logo GP en el PDF");
  $("#logoQuitar").onclick = () => logo({ accion: "ninguno" }, "El PDF saldrá sin logo");
  $("#logoArchivo").onchange = e => {
    const f = e.target.files[0]; if (!f) return;
    const lec = new FileReader();
    lec.onload = () => {
      // se reduce a un máximo de 1200 px y se pasa a JPG con fondo blanco para que el PDF lo lea siempre
      const im = new Image();
      im.onload = () => { const k = Math.min(1, 1200 / Math.max(im.width, im.height));
        const c = E("canvas"); c.width = Math.round(im.width * k); c.height = Math.round(im.height * k);
        const g = c.getContext("2d"); g.fillStyle = "#fff"; g.fillRect(0, 0, c.width, c.height); g.drawImage(im, 0, 0, c.width, c.height);
        logo({ accion: "guardar", imagen: c.toDataURL("image/jpeg", 0.92) }, "Logo guardado: saldrá en el encabezado del PDF"); };
      im.src = lec.result; };
    lec.readAsDataURL(f); e.target.value = "";
  };
  $$("#segPrograma button").forEach(b => b.onclick = () => {
    $$("#segPrograma button").forEach(x => x.classList.toggle("activo", x === b)); S.programa = b.dataset.v;
    $("#btnSap").textContent = `⇪ Enviar cargas a ${S.programa}`; });
  $("#btnSap").onclick = enviarSap;
  $("#sapNombres").onchange = () => { if (S.res) renderPatrones(); const sel = $("#sel3dPatron");
    if (S.modelo && S.modelo.patrones) [...sel.options].forEach(op => { const p = S.modelo.patrones.find(q => q.nombre === op.value);
      if (p) op.textContent = `${etiquetaPatron(p)} – ${p.descripcion}`; }); };
  $("#btnScript").onclick = async () => { try { const r = await api("/api/script", { proyecto: proyecto(), programa: S.programa,
    eje_x: $("#sapEje").value, modo: modoSap(), combinaciones: opcionesCombos(),
    seleccion: $("#sapSeleccion").checked, locales: $("#sapLocales").checked, nombres: $("#sapNombres").value, uniforme: $("#sapUniforme").value }); $("#logSap").textContent = "Script guardado en:\n" + r.ruta + "\n\nEjecútalo con SAP2000/ETABS abierto:  python \"" + r.ruta + "\""; }
    catch (e) { aviso(e.message, "error"); } };
  $("#btnAgregarDir").onclick = () => agregarDir("Y");
  $("#btnServicio").onclick = revisarServicio;
  agregarDir("X");
  const info = S.info;
  $("#versionLateral").textContent = `CFE 2020 · v${info.version}`;
  $("#infoVersion").textContent = `Versión ${info.version}. Los reportes se guardan en: ${info.carpeta}`;
  setInterval(() => api("/api/ping").catch(() => {}), 5000);
}
iniciar().catch(e => aviso("Error al iniciar: " + e.message, "error"));
