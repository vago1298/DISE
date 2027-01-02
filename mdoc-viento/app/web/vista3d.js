"use strict";
/* MDOC Viento 2020 – vista 3D (WebGL sin bibliotecas externas)
 *
 * Dibuja la envolvente coloreada con la presión del patrón elegido, la estructura de acero
 * esquemática, flechas de presión y los detalles 3D de conexiones típicas.
 * Coordenadas del caso: x, y en planta y z vertical (m).
 */
(function () {
  /* ------------------------------------------------------------ álgebra */
  const V = {
    sub: (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]],
    add: (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]],
    mul: (a, s) => [a[0] * s, a[1] * s, a[2] * s],
    dot: (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2],
    cross: (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]],
    len: a => Math.hypot(a[0], a[1], a[2]),
    norm: a => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; },
  };
  function perspectiva(fov, asp, n, f) {
    const t = 1 / Math.tan(fov / 2), nf = 1 / (n - f);
    return [t / asp, 0, 0, 0, 0, t, 0, 0, 0, 0, (f + n) * nf, -1, 0, 0, 2 * f * n * nf, 0];
  }
  function mirar(ojo, obj, arriba) {
    const z = V.norm(V.sub(ojo, obj)), x = V.norm(V.cross(arriba, z)), y = V.cross(z, x);
    return [x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0,
      -V.dot(x, ojo), -V.dot(y, ojo), -V.dot(z, ojo), 1];
  }
  function mult(a, b) {
    const o = new Array(16);
    for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) {
      let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + j] * b[i * 4 + k]; o[i * 4 + j] = s;
    }
    return o;
  }
  function proyectar(m, p, w, h) {
    const x = m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12];
    const y = m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13];
    const ww = m[3] * p[0] + m[7] * p[1] + m[11] * p[2] + m[15];
    if (ww <= 0) return null;
    return [(x / ww * 0.5 + 0.5) * w, (1 - (y / ww * 0.5 + 0.5)) * h];
  }
  function invertir(m) {
    const inv = new Array(16);
    inv[0] = m[5] * m[10] * m[15] - m[5] * m[11] * m[14] - m[9] * m[6] * m[15] + m[9] * m[7] * m[14] + m[13] * m[6] * m[11] - m[13] * m[7] * m[10];
    inv[4] = -m[4] * m[10] * m[15] + m[4] * m[11] * m[14] + m[8] * m[6] * m[15] - m[8] * m[7] * m[14] - m[12] * m[6] * m[11] + m[12] * m[7] * m[10];
    inv[8] = m[4] * m[9] * m[15] - m[4] * m[11] * m[13] - m[8] * m[5] * m[15] + m[8] * m[7] * m[13] + m[12] * m[5] * m[11] - m[12] * m[7] * m[9];
    inv[12] = -m[4] * m[9] * m[14] + m[4] * m[10] * m[13] + m[8] * m[5] * m[14] - m[8] * m[6] * m[13] - m[12] * m[5] * m[10] + m[12] * m[6] * m[9];
    inv[1] = -m[1] * m[10] * m[15] + m[1] * m[11] * m[14] + m[9] * m[2] * m[15] - m[9] * m[3] * m[14] - m[13] * m[2] * m[11] + m[13] * m[3] * m[10];
    inv[5] = m[0] * m[10] * m[15] - m[0] * m[11] * m[14] - m[8] * m[2] * m[15] + m[8] * m[3] * m[14] + m[12] * m[2] * m[11] - m[12] * m[3] * m[10];
    inv[9] = -m[0] * m[9] * m[15] + m[0] * m[11] * m[13] + m[8] * m[1] * m[15] - m[8] * m[3] * m[13] - m[12] * m[1] * m[11] + m[12] * m[3] * m[9];
    inv[13] = m[0] * m[9] * m[14] - m[0] * m[10] * m[13] - m[8] * m[1] * m[14] + m[8] * m[2] * m[13] + m[12] * m[1] * m[10] - m[12] * m[2] * m[9];
    inv[2] = m[1] * m[6] * m[15] - m[1] * m[7] * m[14] - m[5] * m[2] * m[15] + m[5] * m[3] * m[14] + m[13] * m[2] * m[7] - m[13] * m[3] * m[6];
    inv[6] = -m[0] * m[6] * m[15] + m[0] * m[7] * m[14] + m[4] * m[2] * m[15] - m[4] * m[3] * m[14] - m[12] * m[2] * m[7] + m[12] * m[3] * m[6];
    inv[10] = m[0] * m[5] * m[15] - m[0] * m[7] * m[13] - m[4] * m[1] * m[15] + m[4] * m[3] * m[13] + m[12] * m[1] * m[7] - m[12] * m[3] * m[5];
    inv[14] = -m[0] * m[5] * m[14] + m[0] * m[6] * m[13] + m[4] * m[1] * m[14] - m[4] * m[2] * m[13] - m[12] * m[1] * m[6] + m[12] * m[2] * m[5];
    inv[3] = -m[1] * m[6] * m[11] + m[1] * m[7] * m[10] + m[5] * m[2] * m[11] - m[5] * m[3] * m[10] - m[9] * m[2] * m[7] + m[9] * m[3] * m[6];
    inv[7] = m[0] * m[6] * m[11] - m[0] * m[7] * m[10] - m[4] * m[2] * m[11] + m[4] * m[3] * m[10] + m[8] * m[2] * m[7] - m[8] * m[3] * m[6];
    inv[11] = -m[0] * m[5] * m[11] + m[0] * m[7] * m[9] + m[4] * m[1] * m[11] - m[4] * m[3] * m[9] - m[8] * m[1] * m[7] + m[8] * m[3] * m[5];
    inv[15] = m[0] * m[5] * m[10] - m[0] * m[6] * m[9] - m[4] * m[1] * m[10] + m[4] * m[2] * m[9] + m[8] * m[1] * m[6] - m[8] * m[2] * m[5];
    let det = m[0] * inv[0] + m[1] * inv[4] + m[2] * inv[8] + m[3] * inv[12];
    det = 1 / (det || 1);
    return inv.map(v => v * det);
  }

  /* ------------------------------------------------------------ colores */
  const hex = h => [parseInt(h.slice(1, 3), 16) / 255, parseInt(h.slice(3, 5), 16) / 255, parseInt(h.slice(5, 7), 16) / 255];
  const PALETA_NEG = ["#fff1e6", "#ffd2b3", "#ffa07a", "#f0643c", "#d1242f", "#8f0e1d"].map(hex);   // succión
  const PALETA_POS = ["#eef5ff", "#c4dcff", "#8dbbff", "#4c93f5", "#1f6feb", "#0b3d91"].map(hex);   // empuje
  function colorPresion(p, pmax) {
    if (p === null || p === undefined) return [0.82, 0.84, 0.87];
    const t = Math.min(Math.abs(p) / (pmax || 1), 1) * (PALETA_POS.length - 1);
    const pal = p >= 0 ? PALETA_POS : PALETA_NEG;
    const i = Math.min(Math.floor(t), pal.length - 2), f = t - i;
    return [0, 1, 2].map(k => pal[i][k] + (pal[i + 1][k] - pal[i][k]) * f);
  }
  const COLOR_TIPO = {
    "Columna": hex("#c0392b"), "Columna central": hex("#c0392b"), "Viga de marco": hex("#d64541"), "Arco": hex("#d64541"),
    "Viga": hex("#d64541"), "Cuerda superior": hex("#d64541"), "Cuerda inferior": hex("#d64541"), "Montante": hex("#1f2937"),
    "Diagonal": hex("#1d4ed8"), "Viga perimetral": hex("#8b1e1e"), "Columna de testero": hex("#b03a2e"),
    "Larguero de cubierta": hex("#15803d"), "Larguero de muro": hex("#1e6b3a"), "Larguero": hex("#15803d"),
    "Contraviento": hex("#ca8a04"), "Contraventeo": hex("#ca8a04"), "Tensor": hex("#d9b04a"), "Tornapunta": hex("#475569"),
    "Clip de larguero": hex("#9aa3ad"), "Dado": hex("#bdb7ab"), "Zapata": hex("#d4cfc4"),
    "Pilote": hex("#8d6e63"), "Viga de piso": hex("#8a6236"), "Tirante (tapanco)": hex("#d64541"),
    "Poste": hex("#c0392b"), "Viga en voladizo": hex("#d64541"),
    "placa": hex("#7d8b99"), "perno": hex("#b0b8c1"), "tuerca": hex("#8a939c"), "grout": hex("#b9b2a6"), "concreto": hex("#cfcac0"),
    "soldadura": hex("#e1a83b"),
  };

  /* ------------------------------------------------------------ mallas */
  class Malla {
    constructor() { this.p = []; this.n = []; this.c = []; this.l = []; this.lc = []; this.tri = []; }
    triangulo(a, b, c, col, alpha = 1, ref = null) {
      const n = V.norm(V.cross(V.sub(b, a), V.sub(c, a)));
      for (const v of [a, b, c]) { this.p.push(...v); this.n.push(...n); this.c.push(col[0], col[1], col[2], alpha); }
      if (ref !== null) this.tri.push([a, b, c, ref]);
    }
    poligono(v, col, alpha = 1, ref = null) {
      for (let i = 1; i < v.length - 1; i++) this.triangulo(v[0], v[i], v[i + 1], col, alpha, ref);
    }
    linea(a, b, col, alpha = 1) { this.l.push(...a, ...b); this.lc.push(...col, alpha, ...col, alpha); }
    /* prisma a partir de un contorno 2D (en el plano u-v) extruido a lo largo de t */
    prisma(o, t, u, v, contorno, L, col) {
      const P = (q, s) => V.add(V.add(V.add(o, V.mul(u, q[0])), V.mul(v, q[1])), V.mul(t, s));
      const n = contorno.length;
      for (let i = 0; i < n; i++) {
        const a = contorno[i], b = contorno[(i + 1) % n];
        this.poligono([P(a, 0), P(b, 0), P(b, L), P(a, L)], col);
      }
      this.poligono(contorno.map(q => P(q, L)), col);
      this.poligono(contorno.slice().reverse().map(q => P(q, 0)), col);
    }
    caja(o, t, u, v, L, a, b, col, du = 0, dv = 0) {
      this.prisma(o, t, u, v, [[du - a / 2, dv - b / 2], [du + a / 2, dv - b / 2], [du + a / 2, dv + b / 2], [du - a / 2, dv + b / 2]], L, col);
    }
    cilindro(o, t, r, L, col, seg = 12) {
      const u = V.norm(Math.abs(t[2]) < 0.9 ? V.cross(t, [0, 0, 1]) : V.cross(t, [1, 0, 0])), v = V.cross(t, u);
      const c = [];
      for (let i = 0; i < seg; i++) { const a = 2 * Math.PI * i / seg; c.push([r * Math.cos(a), r * Math.sin(a)]); }
      this.prisma(o, t, u, v, c, L, col);
    }
    hexagono(o, t, r, L, col) { this.cilindro(o, t, r, L, col, 6); }
    cono(base, punta, r, col, seg = 8) {
      const t = V.norm(V.sub(punta, base));
      const u = V.norm(Math.abs(t[2]) < 0.9 ? V.cross(t, [0, 0, 1]) : V.cross(t, [1, 0, 0])), v = V.cross(t, u);
      for (let i = 0; i < seg; i++) {
        const a0 = 2 * Math.PI * i / seg, a1 = 2 * Math.PI * (i + 1) / seg;
        const p0 = V.add(base, V.add(V.mul(u, r * Math.cos(a0)), V.mul(v, r * Math.sin(a0))));
        const p1 = V.add(base, V.add(V.mul(u, r * Math.cos(a1)), V.mul(v, r * Math.sin(a1))));
        this.triangulo(p0, p1, punta, col);
        this.triangulo(p1, p0, base, col);
      }
    }
    flecha(a, b, col, r) {
      const d = V.sub(b, a), L = V.len(d);
      if (L < 1e-6) return;
      const t = V.norm(d), cab = Math.min(L * 0.35, r * 6);
      const c = V.sub(b, V.mul(t, cab));
      this.cilindro(a, t, r * 0.45, L - cab, col, 6);
      this.cono(c, b, r * 1.6, col, 8);
    }
    /* barra con la sección real (contornos convexos en u-v, v = dirección del peralte) */
    seccion(a, b, dv, contornos, col) {
      const d0 = V.sub(b, a), L = V.len(d0);
      if (L < 1e-6) return;
      const t = V.norm(d0);
      let v = V.sub(dv, V.mul(t, V.dot(dv, t)));
      if (V.len(v) < 1e-6) v = Math.abs(t[2]) < 0.9 ? [0, 0, 1] : [1, 0, 0];
      v = V.norm(v);
      const u = V.cross(v, t);
      for (const c of contornos) this.prisma(a, t, u, v, c, L, col);
    }
    /* perfil estructural: I, C, R (redondo), B (cajón) */
    perfil(a, b, s, dv, forma, col) {
      const d0 = V.sub(b, a), L = V.len(d0);
      if (L < 1e-6) return;
      const t = V.norm(d0);
      let v = V.sub(dv, V.mul(t, V.dot(dv, t)));
      if (V.len(v) < 1e-6) v = Math.abs(t[2]) < 0.9 ? [0, 0, 1] : [1, 0, 0];
      v = V.norm(v);
      const u = V.cross(v, t);          // ancho del patín
      const [d, bf] = s;
      if (forma === "R") { this.cilindro(a, t, d / 2, L, col, 6); return; }
      if (forma === "B") { this.caja(a, t, u, v, L, bf, d, col); return; }
      const tf = Math.max(d * 0.07, 0.008), tw = Math.max(d * 0.045, 0.006);
      if (forma === "C") {
        this.caja(a, t, u, v, L, tw, d, col, -bf / 2 + tw / 2, 0);
        this.caja(a, t, u, v, L, bf, tf, col, 0, d / 2 - tf / 2);
        this.caja(a, t, u, v, L, bf, tf, col, 0, -d / 2 + tf / 2);
        return;
      }
      this.caja(a, t, u, v, L, tw, d - 2 * tf, col);
      this.caja(a, t, u, v, L, bf, tf, col, 0, d / 2 - tf / 2);
      this.caja(a, t, u, v, L, bf, tf, col, 0, -d / 2 + tf / 2);
    }
  }

  /* ------------------------------------------------------------ WebGL */
  const VS = `attribute vec3 p; attribute vec3 n; attribute vec4 c; uniform mat4 M; uniform vec3 L; varying vec4 vc; varying float vl;
    void main(){ gl_Position = M * vec4(p,1.0); float d = abs(dot(normalize(n), L)); vl = 0.42 + 0.58*d; vc = c; }`;
  const FS = `precision mediump float; varying vec4 vc; varying float vl; void main(){ gl_FragColor = vec4(vc.rgb*vl, vc.a); }`;
  const VSL = `attribute vec3 p; attribute vec4 c; uniform mat4 M; varying vec4 vc; void main(){ gl_Position = M*vec4(p,1.0); vc=c; }`;
  const FSL = `precision mediump float; varying vec4 vc; void main(){ gl_FragColor = vc; }`;

  function programa(gl, vs, fs) {
    const sh = (t, s) => { const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); return o; };
    const p = gl.createProgram();
    gl.attachShader(p, sh(gl.VERTEX_SHADER, vs)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, fs)); gl.linkProgram(p);
    return p;
  }
  function buffer(gl, datos) {
    const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(datos), gl.STATIC_DRAW); return b;
  }

  class Vista3D {
    constructor(canvas, capa, info) {
      this.cv = canvas; this.capa = capa; this.info = info;
      this.gl = canvas.getContext("webgl", { antialias: true, preserveDrawingBuffer: true }) ||
        canvas.getContext("experimental-webgl", { antialias: true, preserveDrawingBuffer: true });
      this.ok = !!this.gl;
      this.op = { envolvente: true, transparente: false, estructura: true, flechas: true, malla: true, etiquetas: true, largueros: true, cotas: true, valoresLin: true };
      this.u = { f: 1, nombre: "Pa", nd: 2, ff: 1, nf: "N", fw: 1, nw: "N/m" };
      this.cam = { yaw: -2.25, pitch: 0.45, dist: 50, obj: [0, 0, 0] };
      this.modelo = null; this.patron = null; this.detalle = null;
      if (!this.ok) return;
      const gl = this.gl;
      this.pr = programa(gl, VS, FS); this.prl = programa(gl, VSL, FSL);
      gl.enable(gl.DEPTH_TEST); gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
      this._eventos();
      new ResizeObserver(() => this.dibujar()).observe(canvas);
    }

    /* ---------------------------------------------------------- datos */
    setModelo(m) {
      this.modelo = m; this.detalle = null; this.cam.yaw = -2.25; this.cam.pitch = 0.45;
      if (!m) return;
      if (!m.patrones.some(p => p.nombre === this.patron)) this.patron = m.patrones.length ? m.patrones[0].nombre : null;
      this.encuadrar();
      this.construir();
    }
    setPatron(n) { this.patron = n; this.construir(); }
    setOpciones(o) { Object.assign(this.op, o); this.construir(); }
    setUnidad(u) { this.u = u; this.construir(); }
    encuadrar() {
      const [a, b] = this.detalle ? this.detalle.caja : this.modelo.caja;
      this.cam.obj = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2];
      this.cam.dist = Math.max(V.len(V.sub(b, a)) * 1.25, 1);
    }
    vista(n) {
      const v = { iso: [-2.25, 0.45], planta: [-Math.PI / 2, 1.55], frente: [-Math.PI / 2, 0.02], lateral: [Math.PI, 0.02], iso2: [-0.85, 0.45] }[n];
      if (v) { [this.cam.yaw, this.cam.pitch] = v; this.encuadrar(); this.dibujar(); }
    }

    escala() { return this.modelo ? V.len(V.sub(this.modelo.caja[1], this.modelo.caja[0])) : 10; }

    construir() {
      if (!this.ok || !this.modelo) return;
      const m = this.modelo, mal = new Malla(), etq = [];
      this.etq = etq; this._visibles = null;        // las etiquetas visibles se fijan en el primer dibujo
      // triángulos que tapan los textos: la envolvente opaca (no en modo transparente ni en el detalle)
      this._oclu = [];
      if (!this.detalle && this.op.envolvente && !this.op.transparente)
        for (const c of m.caras) for (let k = 1; k + 1 < c.v.length; k++)
          this._oclu.push([c.v[0], V.sub(c.v[k], c.v[0]), V.sub(c.v[k + 1], c.v[0])]);
      if (this.detalle) { this._construirDetalle(mal, etq); this._subir(mal); this.dibujar(); return; }
      const pres = (this.patron && m.presiones[this.patron]) || null;
      const fuerzas = (this.patron && m.fuerzas[this.patron]) || null;
      const vals = pres ? pres.filter(v => v !== null) : [];
      const pmax = vals.length ? Math.max(...vals.map(Math.abs)) : 0;
      this.pmax = pmax; this.pmin = vals.length ? Math.min(...vals) : 0; this.pmaxv = vals.length ? Math.max(...vals) : 0;
      const E = this.escala();
      // envolvente
      if (this.op.envolvente) {
        const alpha = this.op.transparente ? 0.38 : 1;
        m.caras.forEach((c, i) => {
          const p = pres ? pres[i] : null;
          const col = c.rgb ? hex(c.rgb) : c.ctx ? [0.75, 0.76, 0.78] : colorPresion(p, pmax);
          mal.poligono(c.v, col, alpha, i);
          if (this.op.malla) for (let k = 0; k < c.v.length; k++) mal.linea(c.v[k], c.v[(k + 1) % c.v.length], [0.2, 0.25, 0.3], 0.18);
        });
      }
      // estructura
      if (this.op.estructura) {
        const sec = m.secciones || {};
        for (const b of m.barras) {
          const col = COLOR_TIPO[b.t] || COLOR_TIPO.Columna;
          if (b.k && sec[b.k]) mal.seccion(b.a, b.b, b.dv, sec[b.k], col);
          else mal.perfil(b.a, b.b, b.s, b.dv, b.f, col);
        }
        for (const c of m.conexiones) {
          if (c.t === "base") mal.caja(c.p, [0, 0, 1], [1, 0, 0], [0, 1, 0], 0.03, (c.d || 0.3) + 0.2, (c.bf || 0.2) + 0.2, COLOR_TIPO.placa);
        }
      }
      // líneas de dibujo (block, persianas, ventanas)
      if (this.op.envolvente) for (const [p1, p2, c] of m.lineas || []) mal.linea(p1, p2, hex(c), 0.85);
      // cotas
      if (this.op.cotas) for (const q of m.cotas || []) {
        const rojo = hex(q.c || "#c62828");
        if (q.a) {
          const A = V.add(q.a, q.o), B2 = V.add(q.b, q.o), ext = V.mul(V.norm(q.o), E * 0.008);
          mal.linea(q.a, V.add(A, ext), rojo, 0.7); mal.linea(q.b, V.add(B2, ext), rojo, 0.7);
          mal.linea(A, B2, rojo, 1);
          const dd = V.norm(V.sub(B2, A)), tk = V.mul(V.norm(V.add(dd, V.norm(q.o))), E * 0.006);
          for (const P0 of [A, B2]) mal.linea(V.sub(P0, tk), V.add(P0, tk), rojo, 1);
          etq.push({ p: V.mul(V.add(A, B2), 0.5), t: q.t, c: q.c || "#c62828", b: true, s: 11 });
        } else etq.push({ p: q.p, t: q.t, c: q.c || "#c62828", b: true, s: 11 });
      }
      const lin = this.op.largueros && this.patron && m.lineales && m.lineales[this.patron];
      // flechas de presión
      if (this.op.flechas && pres) {
        const paso = Math.max(1, Math.ceil(m.caras.length / 260));
        const Lmax = E * 0.07, r = E * 0.0022;
        m.caras.forEach((c, i) => {
          const p = pres[i];
          if (p === null || c.ctx || c.rgb || i % paso) return;
          if (lin && ((m.lineal_cubierta && c.g === "Cubierta") || (m.lineal_muros && c.g !== "Cubierta"))) return;
          const cen = c.v.reduce((s, q) => V.add(s, q), [0, 0, 0]).map(x => x / c.v.length);
          let n = V.norm(V.cross(V.sub(c.v[1], c.v[0]), V.sub(c.v[2], c.v[0])));
          // normal exterior respecto al centro de la caja (cerradas) o hacia arriba (techos aislados)
          const ref = V.sub(cen, this.cam.obj0 || this._centro());
          if (V.dot(n, ref) < 0 && !["aislado", "voladizo"].includes(m.info.tipo)) n = V.mul(n, -1);
          if (["aislado", "voladizo"].includes(m.info.tipo) && n[2] < 0) n = V.mul(n, -1);
          if (m.info.tipo === "letrero") { const w = m.direcciones[this.patron] || [1, 0, 0]; if (V.dot(n, w) > 0) n = V.mul(n, -1); }
          const L = Math.max(Lmax * Math.abs(p) / (pmax || 1), Lmax * 0.12);
          const col = p >= 0 ? hex("#0b4fb3") : hex("#b3131f");
          if (p >= 0) mal.flecha(V.add(cen, V.mul(n, L)), V.add(cen, V.mul(n, E * 0.002)), col, r);
          else mal.flecha(V.add(cen, V.mul(n, E * 0.002)), V.add(cen, V.mul(n, L)), col, r);
        });
      }
      // carga lineal en largueros (w = pz × ancho tributario)
      this.tablaLin = null; this._tmaxCub = null;
      if (lin) {
        const todos = lin.flatMap(r => r[1]).filter(v => v !== null);
        const wmax = Math.max(...todos.map(Math.abs), 1e-9);
        this.wmin = Math.min(...todos); this.wmax = Math.max(...todos);
        const Lmax = E * 0.06, r = E * 0.0016;
        let imin = null, imax = null, nl = 0;
        // ancho tributario de cada fila: en columnas de esquina hay una fila por muro, cada una con su ancho
        const tribDe = (b, n) => {
          if (b.trib !== undefined) return +b.trib;
          const lst = b.col || b.girt; if (!lst) return null;
          const c = lst.find(([nn]) => V.dot(nn, n) > 0.9) || lst[0];
          return +c[1];
        };
        const colTrib = {};
        for (const [ib, , n] of lin) { const b = m.barras[ib]; if (!b.col) continue;
          const k = n.map(Math.round).join(); colTrib[k] = Math.max(colTrib[k] || 0, tribDe(b, n)); }
        lin.forEach(([ib, ws, n]) => {
          const b = m.barras[ib], ns = ws.length;
          ws.forEach((w, k) => {
            if (w === null) return;
            const t0 = k / ns, t1 = (k + 1) / ns, tm = (t0 + t1) / 2;
            const P = t => [0, 1, 2].map(j => b.a[j] + (b.b[j] - b.a[j]) * t);
            const L = Math.max(Lmax * Math.abs(w) / wmax, Lmax * 0.1);
            const col = w >= 0 ? hex("#0b4fb3") : hex("#b3131f");
            const base = V.add(P(tm), V.mul(n, b.s[0] * 0.6));
            if (w >= 0) mal.flecha(V.add(base, V.mul(n, L)), base, col, r); else mal.flecha(base, V.add(base, V.mul(n, L)), col, r);
            mal.linea(V.add(V.add(P(t0), V.mul(n, b.s[0] * 0.6)), V.mul(n, L)), V.add(V.add(P(t1), V.mul(n, b.s[0] * 0.6)), V.mul(n, L)), col, 0.9);
            if (imin === null || w < imin[0]) imin = [w, V.add(base, V.mul(n, L))];
            if (imax === null || w > imax[0]) imax = [w, V.add(base, V.mul(n, L))];
          });
          // valor de w en cada larguero de cubierta (rango si cambia a lo largo del larguero)
          if (this.op.valoresLin && b.trib !== undefined) {
            const vs = ws.filter(v => v !== null);
            if (!vs.length) return;
            const lo = Math.min(...vs), hi = Math.max(...vs);
            const kx = ws.reduce((a, v, k) => (v !== null && Math.abs(v) > Math.abs(ws[a] ?? 0) ? k : a), 0);
            const w = ws[kx], t = [0.5, 0.3, 0.7, 0.15, 0.85][nl++ % 5];   // escalonadas a lo largo del larguero
            const p = [0, 1, 2].map(j => b.a[j] + (b.b[j] - b.a[j]) * t);
            const L = Math.max(Lmax * Math.abs(w) / wmax, Lmax * 0.1);
            const txt = Math.abs(hi - lo) < 0.005 * Math.max(Math.abs(hi), 1e-9) || Math.abs(hi - lo) < 1e-6
              ? this.fmtW(w) : `${this.fmtW(lo).replace(/ [^ ]+$/, "")} … ${this.fmtW(hi)}`;
            etq.push({ p: V.add(V.add(p, V.mul(n, b.s[0] * 0.6)), V.mul(n, L * 1.15)), t: txt, c: w >= 0 ? "#0b4fb3" : "#b3131f", s: 10, ev: true });
          }
          // valor de w en cada columna (las de orilla, con medio ancho tributario, van primero para que siempre se vean)
          if (this.op.valoresLin && b.col) {
            const vs = ws.filter(v => v !== null);
            if (!vs.length) return;
            const w = vs.reduce((a, v) => (Math.abs(v) > Math.abs(a) ? v : a), vs[0]);
            const L = Math.max(Lmax * Math.abs(w) / wmax, Lmax * 0.1);
            const p = [0, 1, 2].map(j => b.a[j] + (b.b[j] - b.a[j]) * 0.55);
            const tr = tribDe(b, n), tmx = colTrib[n.map(Math.round).join()] || tr;
            etq.push({ p: V.add(V.add(p, V.mul(n, b.s[0] * 0.6)), V.mul(n, L * 1.15)), t: this.fmtW(w), c: w >= 0 ? "#0b4fb3" : "#b3131f",
              s: 10, ev: true, pri: tr < 0.75 * tmx ? 2 : 1 });
          }
        });
        this.tablaLin = lin.map(([ib, ws, n]) => { const b = m.barras[ib], v = ws.filter(x => x !== null);
          return v.length ? { b, lo: Math.min(...v), hi: Math.max(...v), tr: tribDe(b, n) } : null; }).filter(Boolean);
        if (this.op.etiquetas) for (const q of [imin, imax]) if (q)
          etq.push({ p: q[1], t: "w = " + this.fmtW(q[0]), c: q[0] >= 0 ? "#0b4fb3" : "#b3131f", b: true });
      }
      // fuerzas por nivel (análisis dinámico)
      if (fuerzas) {
        const fm = Math.max(...fuerzas.map(f => Math.hypot(f[1], f[2]))) || 1;
        const w = V.norm([fuerzas[fuerzas.length - 1][1], fuerzas[fuerzas.length - 1][2], 0]);
        const [a, b] = m.caja, c0 = this._centro();
        const paso = Math.max(1, Math.ceil(fuerzas.length / 24));
        const ext = Math.abs(w[0]) > 0.5 ? (b[0] - a[0]) / 2 : (b[1] - a[1]) / 2;
        fuerzas.forEach((f, i) => {
          if (i % paso && i !== fuerzas.length - 1) return;
          const F = Math.hypot(f[1], f[2]); if (F < 1e-6) return;
          const L = E * 0.25 * F / fm;
          const fin = [c0[0] - w[0] * ext, c0[1] - w[1] * ext, f[0]];
          mal.flecha(V.sub(fin, V.mul(w, L)), fin, hex("#1f6feb"), E * 0.003);
          if (i === fuerzas.length - 1 || i % (paso * 4) === 0) etq.push({ p: V.sub(fin, V.mul(w, L)), t: this.fmtF(F), c: "#0b4fb3" });
        });
      }
      // dirección del viento
      const w = (this.patron && m.direcciones[this.patron]) || [1, 0, 0];
      const [a, b] = m.caja, c0 = this._centro();
      const wn = V.norm([w[0], w[1], 0]);
      const ext = Math.abs(wn[0]) * (b[0] - a[0]) / 2 + Math.abs(wn[1]) * (b[1] - a[1]) / 2;
      const Lw = E * 0.16, zw = a[2] + (b[2] - a[2]) * 0.6;
      const ini = [c0[0] - wn[0] * (ext + E * 0.06 + Lw), c0[1] - wn[1] * (ext + E * 0.06 + Lw), zw];
      const lat = [-wn[1], wn[0], 0];
      for (const dl of [-0.06, 0, 0.06]) {
        const o = V.add(ini, V.mul(lat, dl * E));
        mal.flecha(o, V.add(o, V.mul(wn, Lw)), hex("#16a34a"), E * 0.004);
      }
      etq.push({ p: V.add(ini, [0, 0, E * 0.05]), t: "VIENTO", c: "#15803d", b: true, s: 14 });
      // ejes y suelo
      const s = E * 0.08;
      mal.flecha(a, V.add(a, [s, 0, 0]), hex("#d1242f"), E * 0.0025); etq.push({ p: V.add(a, [s * 1.15, 0, 0]), t: "x", c: "#d1242f" });
      mal.flecha(a, V.add(a, [0, s, 0]), hex("#1a7f37"), E * 0.0025); etq.push({ p: V.add(a, [0, s * 1.15, 0]), t: "y", c: "#1a7f37" });
      mal.flecha(a, V.add(a, [0, 0, s]), hex("#1f6feb"), E * 0.0025); etq.push({ p: V.add(a, [0, 0, s * 1.15]), t: "z", c: "#1f6feb" });
      const g = E * 0.25;
      const suelo = [[a[0] - g, a[1] - g, a[2] - 0.01], [b[0] + g, a[1] - g, a[2] - 0.01], [b[0] + g, b[1] + g, a[2] - 0.01], [a[0] - g, b[1] + g, a[2] - 0.01]];
      mal.poligono(suelo, [0.93, 0.95, 0.97], 1);
      const nl = 10;
      for (let i = 0; i <= nl; i++) {
        const t = i / nl;
        mal.linea(V.add(suelo[0], V.mul(V.sub(suelo[1], suelo[0]), t)), V.add(suelo[3], V.mul(V.sub(suelo[2], suelo[3]), t)), [0.6, 0.65, 0.7], 0.35);
        mal.linea(V.add(suelo[0], V.mul(V.sub(suelo[3], suelo[0]), t)), V.add(suelo[1], V.mul(V.sub(suelo[2], suelo[1]), t)), [0.6, 0.65, 0.7], 0.35);
      }
      // valores extremos
      if (pres && this.op.etiquetas) {
        let imax = -1, imin = -1;
        pres.forEach((v, i) => { if (v === null) return; if (imax < 0 || v > pres[imax]) imax = i; if (imin < 0 || v < pres[imin]) imin = i; });
        for (const i of [imax, imin]) if (i >= 0) {
          const c = m.caras[i], cen = c.v.reduce((s2, q) => V.add(s2, q), [0, 0, 0]).map(x => x / c.v.length);
          etq.push({ p: cen, t: (i === imax ? "máx " : "mín ") + this.fmtP(pres[i]), c: pres[i] >= 0 ? "#0b4fb3" : "#b3131f", b: true });
        }
      }
      this._subir(mal);
      this.dibujar();
    }
    _oculto(p) {
      // rayo del ojo al punto contra los triángulos de la envolvente (Möller–Trumbore)
      const T = this._oclu; if (!T || !T.length || !this.ojo) return false;
      const o = this.ojo, d0 = V.sub(p, o), dist = V.len(d0); if (dist < 1e-9) return false;
      const d = V.mul(d0, 1 / dist), lim = dist - this.escala() * 0.012;
      if (lim <= 0) return false;
      for (const [a, e1, e2] of T) {
        const h = V.cross(d, e2), det = V.dot(e1, h);
        if (Math.abs(det) < 1e-12) continue;
        const inv = 1 / det, s = V.sub(o, a), u = V.dot(s, h) * inv;
        if (u < 0 || u > 1) continue;
        const qv = V.cross(s, e1), v = V.dot(d, qv) * inv;
        if (v < 0 || u + v > 1) continue;
        const t = V.dot(e2, qv) * inv;
        if (t > 1e-6 && t < lim) return true;
      }
      return false;
    }
    _centro() { const [a, b] = this.modelo.caja; return [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2]; }
    fmtP(p) { return (p * this.u.f).toLocaleString("es-MX", { minimumFractionDigits: this.u.nd, maximumFractionDigits: this.u.nd }) + " " + this.u.nombre; }
    fmtW(w) { return (w * this.u.fw).toLocaleString("es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + " " + this.u.nw; }
    fmtF(F) { return (F * this.u.ff).toLocaleString("es-MX", { maximumFractionDigits: 1 }) + " " + this.u.nf; }

    _subir(mal) {
      const gl = this.gl;
      for (const k of ["bp", "bn", "bc", "bl", "blc"]) if (this[k]) gl.deleteBuffer(this[k]);
      this.bp = buffer(gl, mal.p); this.bn = buffer(gl, mal.n); this.bc = buffer(gl, mal.c);
      this.bl = buffer(gl, mal.l); this.blc = buffer(gl, mal.lc);
      this.nt = mal.p.length / 3; this.nl = mal.l.length / 3;
      this.tri = mal.tri;
      // transparencia por vértice (los tramos translúcidos se dibujan al final sin escribir profundidad)
      this.alfa = mal.c.filter((v, i) => i % 4 === 3).map(v => v < 1);
    }

    matriz() {
      const w = this.cv.clientWidth || 800, h = this.cv.clientHeight || 500;
      const c = this.cam, cp = Math.cos(c.pitch);
      const ojo = [c.obj[0] + c.dist * cp * Math.cos(c.yaw), c.obj[1] + c.dist * cp * Math.sin(c.yaw), c.obj[2] + c.dist * Math.sin(c.pitch)];
      const P = perspectiva(0.75, w / h, c.dist * 0.01, c.dist * 20);
      const Vw = mirar(ojo, c.obj, [0, 0, 1]);
      this.ojo = ojo;
      return mult(P, Vw);
    }

    dibujar() {
      if (!this.ok || !this.modelo) return;
      const gl = this.gl, cv = this.cv, dpr = window.devicePixelRatio || 1;
      const w = cv.clientWidth, h = cv.clientHeight;
      if (!w || !h) return;
      if (cv.width !== Math.round(w * dpr) || cv.height !== Math.round(h * dpr)) { cv.width = Math.round(w * dpr); cv.height = Math.round(h * dpr); }
      gl.viewport(0, 0, cv.width, cv.height);
      gl.clearColor(0.975, 0.98, 0.99, 1); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
      const M = this.matriz(); this.M = M;
      const L = V.norm(V.add(V.sub(this.ojo, this.cam.obj), [0, 0, this.cam.dist * 0.6]));
      // triángulos
      gl.useProgram(this.pr);
      const ap = gl.getAttribLocation(this.pr, "p"), an = gl.getAttribLocation(this.pr, "n"), ac = gl.getAttribLocation(this.pr, "c");
      gl.uniformMatrix4fv(gl.getUniformLocation(this.pr, "M"), false, new Float32Array(M));
      gl.uniform3fv(gl.getUniformLocation(this.pr, "L"), new Float32Array(L));
      gl.bindBuffer(gl.ARRAY_BUFFER, this.bp); gl.enableVertexAttribArray(ap); gl.vertexAttribPointer(ap, 3, gl.FLOAT, false, 0, 0);
      gl.bindBuffer(gl.ARRAY_BUFFER, this.bn); gl.enableVertexAttribArray(an); gl.vertexAttribPointer(an, 3, gl.FLOAT, false, 0, 0);
      gl.bindBuffer(gl.ARRAY_BUFFER, this.bc); gl.enableVertexAttribArray(ac); gl.vertexAttribPointer(ac, 4, gl.FLOAT, false, 0, 0);
      gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(1, 1);
      if (this.op.transparente && !this.detalle) {
        // primero lo opaco (estructura, suelo) y luego la envolvente translúcida
        gl.depthMask(true);
        this._porAlfa(false);
        gl.depthMask(false);
        this._porAlfa(true);
        gl.depthMask(true);
      } else {
        gl.drawArrays(gl.TRIANGLES, 0, this.nt);
      }
      gl.disable(gl.POLYGON_OFFSET_FILL);
      // líneas
      if (this.nl) {
        gl.useProgram(this.prl);
        const lp = gl.getAttribLocation(this.prl, "p"), lc = gl.getAttribLocation(this.prl, "c");
        gl.uniformMatrix4fv(gl.getUniformLocation(this.prl, "M"), false, new Float32Array(M));
        gl.bindBuffer(gl.ARRAY_BUFFER, this.bl); gl.enableVertexAttribArray(lp); gl.vertexAttribPointer(lp, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ARRAY_BUFFER, this.blc); gl.enableVertexAttribArray(lc); gl.vertexAttribPointer(lc, 4, gl.FLOAT, false, 0, 0);
        gl.drawArrays(gl.LINES, 0, this.nl);
      }
      this._capa();
    }
    _porAlfa(trans) {
      // dibuja tramos contiguos de triángulos con la misma transparencia
      const gl = this.gl, a = this.alfa;
      let i = 0;
      while (i < a.length) {
        let j = i; while (j < a.length && a[j] === a[i]) j++;
        if (a[i] === trans) gl.drawArrays(gl.TRIANGLES, i, j - i);
        i = j;
      }
    }
    _capa() {
      const c = this.capa, dpr = window.devicePixelRatio || 1, w = this.cv.clientWidth, h = this.cv.clientHeight;
      c.width = Math.round(w * dpr); c.height = Math.round(h * dpr);
      const g = c.getContext("2d"); g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, w, h);
      g.font = "12px Segoe UI, Arial"; g.textBaseline = "middle";
      const ocupado = [], ocupadoAtras = [], fijar = !this._visibles;
      if (fijar) this._visibles = new Set();
      // orden: textos generales, columnas de orilla, demás columnas, largueros
      const rango = e => (e.ev ? 3 - (e.pri || 0) : 0);
      for (const e of (this.etq || []).slice().sort((a, b) => rango(a) - rango(b))) {
        const q = proyectar(this.M, e.p, w, h); if (!q) continue;
        // el texto que queda detrás de un muro o de la cubierta no se dibuja (no traspasa la envolvente)
        const oc = this._oculto(e.p);
        if (oc && !(fijar && e.ev)) continue;
        g.font = (e.b ? "600 " : "") + (e.s || 12) + "px Segoe UI, Arial";
        const tw = g.measureText(e.t).width;
        const caja = [q[0] - 3, q[1] - 9, q[0] + tw + 3, q[1] + 9];
        // las etiquetas de los largueros se eligen una sola vez (sin encimarse) y ya no aparecen ni desaparecen al girar
        if (e.ev) {
          if (fijar) {
            const lst = oc ? ocupadoAtras : ocupado;
            if (lst.some(o => caja[0] < o[2] && caja[2] > o[0] && caja[1] < o[3] && caja[3] > o[1])) continue;
            this._visibles.add(e);
            if (oc) { ocupadoAtras.push(caja); continue; }
          } else if (!this._visibles.has(e)) continue;
        }
        ocupado.push(caja);
        g.fillStyle = "rgba(255,255,255,.85)"; g.fillRect(q[0] - 3, q[1] - 9, tw + 6, 18);
        g.fillStyle = e.c || "#1c2430"; g.fillText(e.t, q[0], q[1]);
        if (e.linea) { const q2 = proyectar(this.M, e.linea, w, h); if (q2) { g.strokeStyle = e.c || "#1c2430"; g.beginPath(); g.moveTo(q[0], q[1]); g.lineTo(q2[0], q2[1]); g.stroke(); } }
      }
      if (this.hover) {
        g.font = "600 12px Segoe UI, Arial";
        const tw = g.measureText(this.hover.t).width;
        g.fillStyle = "rgba(15,27,45,.92)"; g.fillRect(this.hover.x + 12, this.hover.y - 30, tw + 14, 24);
        g.fillStyle = "#fff"; g.fillText(this.hover.t, this.hover.x + 19, this.hover.y - 18);
      }
    }

    /* ---------------------------------------------------------- interacción */
    _eventos() {
      const cv = this.cv; let arr = null;
      cv.addEventListener("contextmenu", e => e.preventDefault());
      cv.addEventListener("pointerdown", e => { arr = { x: e.clientX, y: e.clientY, b: e.button, s: e.shiftKey }; cv.setPointerCapture(e.pointerId); });
      cv.addEventListener("pointerup", () => { arr = null; });
      cv.addEventListener("pointermove", e => {
        if (!arr) { this._hover(e); return; }
        const dx = e.clientX - arr.x, dy = e.clientY - arr.y; arr.x = e.clientX; arr.y = e.clientY;
        if (arr.b === 2 || arr.b === 1 || arr.s) {
          const c = this.cam, k = c.dist * 0.0016;
          const der = [-Math.sin(c.yaw), Math.cos(c.yaw), 0];
          const arriba = [-Math.cos(c.yaw) * Math.sin(c.pitch), -Math.sin(c.yaw) * Math.sin(c.pitch), Math.cos(c.pitch)];
          c.obj = V.add(c.obj, V.add(V.mul(der, -dx * k), V.mul(arriba, dy * k)));
        } else {
          this.cam.yaw -= dx * 0.008; this.cam.pitch = Math.max(-1.5, Math.min(1.55, this.cam.pitch + dy * 0.008));
        }
        this.dibujar();
      });
      cv.addEventListener("wheel", e => { e.preventDefault(); this.cam.dist *= Math.exp(e.deltaY * 0.0012); this.dibujar(); }, { passive: false });
      cv.addEventListener("dblclick", () => { this.encuadrar(); this.dibujar(); });
    }
    _hover(e) {
      if (!this.M || this.detalle || !this.tri) return;
      const r = this.cv.getBoundingClientRect(), x = e.clientX - r.left, y = e.clientY - r.top;
      const w = this.cv.clientWidth, h = this.cv.clientHeight;
      const inv = invertir(this.M);
      const des = (sx, sy, sz) => {
        const X = sx / w * 2 - 1, Y = 1 - sy / h * 2;
        const v = [inv[0] * X + inv[4] * Y + inv[8] * sz + inv[12], inv[1] * X + inv[5] * Y + inv[9] * sz + inv[13],
          inv[2] * X + inv[6] * Y + inv[10] * sz + inv[14]];
        const ww = inv[3] * X + inv[7] * Y + inv[11] * sz + inv[15];
        return V.mul(v, 1 / ww);
      };
      const o = des(x, y, -1), d = V.norm(V.sub(des(x, y, 1), o));
      let mejor = null, tmin = Infinity;
      for (const [a, b, c, ref] of this.tri) {
        const e1 = V.sub(b, a), e2 = V.sub(c, a), pv = V.cross(d, e2), det = V.dot(e1, pv);
        if (Math.abs(det) < 1e-12) continue;
        const iv = 1 / det, tv = V.sub(o, a), u = V.dot(tv, pv) * iv; if (u < 0 || u > 1) continue;
        const qv = V.cross(tv, e1), v = V.dot(d, qv) * iv; if (v < 0 || u + v > 1) continue;
        const t = V.dot(e2, qv) * iv; if (t > 0 && t < tmin) { tmin = t; mejor = ref; }
      }
      const pres = this.patron && this.modelo.presiones[this.patron];
      if (mejor !== null) {
        const c = this.modelo.caras[mejor], p = pres ? pres[mejor] : null;
        this.hover = { x, y, t: `${c.g}${c.z && c.z.length <= 3 ? " (" + c.z + ")" : ""}: ${p === null || p === undefined ? "sin carga" : this.fmtP(p)}` };
      } else this.hover = null;
      this._capa();
    }

    /* ---------------------------------------------------------- detalles de conexión */
    tiposConexion() {
      const t = new Set((this.modelo && this.modelo.conexiones || []).map(c => c.t));
      return ["base", "base_central", "rodilla", "cumbrera", "armadura_columna", "nudo_armadura", "clip", "tornapunta",
        "tensor", "larguero_muro", "contraventeo", "empotre"].filter(x => t.has(x));
    }
    verDetalle(tipo) {
      if (!tipo) { this.detalle = null; this.encuadrar(); this.construir(); return; }
      const c = this.modelo.conexiones.find(x => x.t === tipo);
      if (!c) return;
      this.detalle = { tipo, c, caja: [[-1, -1, -1], [1, 1, 1]] };
      this.cam.yaw = { rodilla: -1.25, cumbrera: -1.3, base: -0.8, base_central: -0.8, empotre: -1.0, armadura_columna: -1.15,
        nudo_armadura: -1.2, clip: -0.75, tornapunta: -0.55, tensor: -0.9, larguero_muro: -2.2, contraventeo: -0.6 }[tipo] ?? -1.0;
      this.cam.pitch = { base: 0.45, base_central: 0.45, clip: 0.32, tornapunta: 0.3, tensor: 0.55, larguero_muro: 0.3 }[tipo] ?? 0.25;
      this.construir();
      this.encuadrar(); this.cam.dist *= { clip: 0.6, tensor: 0.7, larguero_muro: 0.7 }[tipo] || 0.85; this.dibujar();
    }
    _construirDetalle(mal, etq) {
      const { tipo, c } = this.detalle;
      const col = hex("#6f8296"), pl = hex("#9aa8b6"), pe = COLOR_TIPO.perno, tu = COLOR_TIPO.tuerca;
      const d = c.d || c.dv || 0.4, bf = c.bf || 0.2, tf = Math.max(d * 0.07, 0.008), tw = Math.max(d * 0.045, 0.006);
      const X = [1, 0, 0], Y = [0, 1, 0], Z = [0, 0, 1];
      const Ls = tipo === "base" ? Math.max(0.9, 1.3 * d) : Math.max(1.3, 3.0 * Math.max(d, c.dv || d));
      const rb = Math.min(Math.max(d * 0.024, 0.011), 0.022), rn = rb * 1.9, hn = rb * 1.4;
      const nota = (p, t, linea) => etq.push({ p, t, c: "#b91c1c", linea });
      const SEC = (this.modelo && this.modelo.secciones) || {};
      const ext = (a, b, dv, k, cl, alt) => { if (k && SEC[k]) mal.seccion(a, b, dv, SEC[k], cl); else mal.perfil(a, b, alt || [0.15, 0.05], dv, "C", cl); };
      const tornillo = (p, dir, L, r = 0.0064) => {
        const t = V.norm(dir), o = V.sub(p, V.mul(t, L / 2));
        mal.cilindro(o, t, r, L, pe, 10);
        mal.hexagono(V.sub(o, V.mul(t, r * 1.1)), t, r * 1.9, r * 1.1, tu);
        mal.hexagono(V.add(o, V.mul(t, L)), t, r * 1.9, r * 1.1, tu);
        mal.cilindro(V.add(o, V.mul(t, L - 0.002)), t, r * 2.4, 0.002, pl, 12);
      };
      const placa = (centro, t, u, v, esp, a_, b_, cl) => mal.caja(V.sub(centro, V.mul(t, esp / 2)), t, u, v, esp, a_, b_, cl || pl);
      const CT = COLOR_TIPO;
      /* larguero CF sobre un apoyo con clip de ángulo y 2 + 2 tornillos; tope = punto de la cara superior del apoyo */
      const largueroConClip = (tope, n, k, dl, bl, largo = 1.3, pijas = true) => {
        const u = V.cross(n, Y);                                     // dirección de los patines del larguero
        const eje = V.add(tope, V.mul(n, dl / 2));
        ext(V.sub(eje, V.mul(Y, largo / 2)), V.add(eje, V.mul(Y, largo / 2)), n, k, CT["Larguero de cubierta"], [dl, bl]);
        const cara = V.add(eje, V.mul(u, -bl / 2));                  // cara exterior del alma
        const pv = V.add(cara, V.mul(n, -dl / 2 + 0.05));
        placa(V.add(pv, V.mul(u, -0.003)), V.mul(u, -1), Y, n, 0.006, 0.10, 0.09, pl);   // ala vertical (al alma)
        const ph = V.add(V.add(tope, V.mul(u, -bl / 2 - 0.038)), V.mul(n, 0.003));
        placa(ph, n, u, Y, 0.006, 0.076, 0.10, pl);                                       // ala horizontal (al apoyo)
        for (const yy of [-0.028, 0.028]) {
          tornillo(V.add(V.add(cara, V.mul(n, -dl / 2 + 0.05)), V.mul(Y, yy)), u, 0.05);
          tornillo(V.add(V.add(tope, V.mul(u, -bl / 2 - 0.045)), V.mul(Y, yy)), n, 0.05);
        }
        if (pijas) {                                                 // lámina trapezoidal con pijas autotaladrantes
          const top = V.add(eje, V.mul(n, dl / 2 + 0.001)), tL = V.norm(V.cross(Y, n)), hr = 0.032, paso = 0.2;
          for (let yy = 0.08; yy < largo / 2 - 0.2; yy += paso) {
            const prf = [[yy, 0], [yy + 0.06, 0], [yy + 0.085, hr], [yy + 0.165, hr], [yy + 0.19, 0], [yy + paso, 0]];
            for (let i = 0; i < prf.length - 1; i++) {
              const [y1, z1] = prf[i], [y2, z2] = prf[i + 1];
              const A = V.add(V.add(top, V.mul(Y, y1)), V.mul(n, z1)), Bq = V.add(V.add(top, V.mul(Y, y2)), V.mul(n, z2));
              const w = 0.32, o1 = V.mul(tL, -w), o2 = V.mul(tL, w);
              mal.poligono([V.add(A, o1), V.add(Bq, o1), V.add(Bq, o2), V.add(A, o2)], hex("#b8c2cc"), 1);
              mal.poligono([V.add(A, o2), V.add(Bq, o2), V.add(Bq, o1), V.add(A, o1)], hex("#b8c2cc"), 1);
            }
            mal.cilindro(V.add(V.add(top, V.mul(Y, yy + 0.03)), V.mul(n, -0.03)), n, 0.0035, 0.05, pe, 8);
            mal.hexagono(V.add(V.add(top, V.mul(Y, yy + 0.03)), V.mul(n, 0.002)), n, 0.008, 0.006, tu);
          }
        }
        return { eje, u, cara };
      };
      if (tipo === "base" || tipo === "base_central") {
        const tp = Math.max(0.025, d * 0.06), Bp = d + 0.20, Cp = bf + 0.20;
        mal.caja([0, 0, -0.55], Z, X, Y, 0.55, Bp + 0.5, Cp + 0.5, COLOR_TIPO.concreto);           // dado
        mal.caja([0, 0, 0], Z, X, Y, 0.035, Bp + 0.04, Cp + 0.04, COLOR_TIPO.grout);              // mortero
        mal.caja([0, 0, 0.035], Z, X, Y, tp, Bp, Cp, pl);                                           // placa base
        ext([0, 0, 0.035 + tp], [0, 0, Ls], X, c.sec, CT.Columna, [d, bf]);                         // columna
        const zb = 0.035 + tp, ext = Math.min(0.09, (Bp - d) / 2 - 0.005);
        for (const sx of [-1, 1]) {                                                                 // atiesadores (cartabones)
          mal.prisma([0, -0.006, zb], Y, X, Z, [[sx * d / 2, 0], [sx * (d / 2 + ext), 0], [sx * (d / 2 + ext), 0.03], [sx * d / 2, 0.22]], 0.012, pl);
        }
        const ex = Bp / 2 - 0.05, ey = Cp / 2 - 0.05;
        for (const [sx, sy] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) {
          const p = [sx * ex, sy * ey, -0.5];
          mal.cilindro(p, Z, rb * 1.2, 0.5 + 0.035 + tp + 0.09, pe);                                // ancla
          mal.hexagono([sx * ex, sy * ey, 0.035 + tp + 0.008], Z, rn * 1.2, hn * 1.2, tu);                       // tuerca
          mal.caja([sx * ex, sy * ey, 0.035 + tp], Z, X, Y, 0.008, rn * 3, rn * 3, pl);        // rondana
        }
        nota([0, 0, Ls * 1.05], (tipo === "base_central" ? "Columna central " : "Columna ") + (c.perfil || "(perfil I)"), [0, 0, Ls * 0.85]);
        nota([Bp / 2 + 0.25, 0, 0.06], "Placa base", [Bp / 2, 0, 0.05]);
        nota([ex + 0.25, ey + 0.2, 0.25], "Anclas con tuerca y rondana", [ex, ey, 0.1]);
        nota([-Bp / 2 - 0.3, 0, -0.3], "Dado de concreto", [-Bp / 2 - 0.2, 0, -0.3]);
        nota([0, -Cp / 2 - 0.25, 0.25], "Atiesadores", [-d / 2 - 0.04, 0, 0.15]);
        nota([0, Cp / 2 + 0.3, 0.02], "Mortero de nivelación", [0, Cp / 2, 0.02]);
      } else if (tipo === "rodilla") {
        const g = (c.pend || 0) * Math.PI / 180, s = c.lado || 1, dv = c.dv || d;
        const zc = 0;                                           // tope de la columna en z = 0 (local)
        mal.perfil([0, 0, -Ls], [0, 0, zc + dv * 0.2], [d, bf], X, "I", col);
        const t = V.norm([Math.cos(g), 0, Math.sin(g)]), n = [-Math.sin(g), 0, Math.cos(g)];
        const x0 = d / 2 + 0.025;
        const o = [x0, 0, zc + dv * 0.2 - dv / 2];
        mal.perfil(o, V.add(o, V.mul(t, Ls)), [dv, bf], n, "I", hex("#7a8da2"));
        // cartela (acartelamiento) bajo la viga
        const hc = dv * 0.9, Lc = dv * 2.2;
        const p0 = V.add(o, V.mul(n, -dv / 2)), p1 = V.add(p0, V.mul(t, Lc)), p2 = [x0, 0, p0[2] - hc];
        const ztop = o[2] + dv / 2 + 0.05, zbot = p2[2] - 0.05;
        mal.caja([x0 - 0.025, 0, zbot], X, Y, Z, 0.025, bf + 0.04, ztop - zbot, pl, 0, (ztop - zbot) / 2); // placa de extremo
        mal.prisma([0, -tw / 2, 0], Y, X, Z, [[p0[0], p0[2]], [p1[0], p1[2]], [p2[0], p2[2]]], tw, pl);
        const ta = V.norm(V.sub(p2, p1)), va = V.norm(V.cross(ta, Y));
        mal.prisma(p1, ta, Y, va, [[-bf / 2, -0.006], [bf / 2, -0.006], [bf / 2, 0.006], [-bf / 2, 0.006]], V.len(V.sub(p2, p1)), pl);
        // atiesadores de la columna a la altura de los patines de la viga
        for (const zz of [o[2] + dv / 2, p2[2]]) mal.caja([0, 0, zz - 0.006], Z, X, Y, 0.012, d - 2 * tf, bf - 0.01, pl);
        // tornillos
        for (const zz of [o[2] + dv * 0.38, o[2] + dv * 0.18, o[2] - dv * 0.05, o[2] - dv * 0.3, p2[2] + 0.06]) for (const yy of [-bf / 2 + 0.045, bf / 2 - 0.045]) {
          mal.cilindro([x0 - 0.06, yy, zz], X, rb, 0.13, pe, 10);
          mal.hexagono([x0 + 0.002, yy, zz], X, rn, hn, tu);
          mal.hexagono([x0 - 0.06, yy, zz], X, rn, hn, tu);
        }
        nota([-d - 0.3, 0, -Ls * 0.85], "Columna", [0, 0, -Ls * 0.8]);
        nota(V.add(o, V.add(V.mul(t, Ls * 0.7), [0, 0, dv * 0.9])), "Viga de marco", V.add(o, V.mul(t, Ls * 0.65)));
        nota([x0 + 0.2, bf, o[2] + dv * 0.9], "Placa de extremo atornillada", [x0, bf / 2, o[2] + dv * 0.6]);
        nota([p1[0] + 0.15, 0, p2[2] - 0.15], "Cartela", [(p1[0] + p2[0]) / 2, 0, (p1[2] + p2[2]) / 2]);
        nota([-0.55, 0, o[2] + dv / 2], "Atiesadores", [0, 0, o[2] + dv / 2]);
        nota([x0 + 0.2, -bf - 0.15, o[2] - dv * 0.2], "Tornillos de alta resistencia", [x0, -bf / 2 + 0.045, o[2] - dv * 0.05]);
        if (s < 0) { /* el detalle es simétrico */ }
      } else if (tipo === "cumbrera") {
        const g = (c.pend || 10) * Math.PI / 180, dv = c.dv || 0.4;
        const hv = dv / Math.cos(g);
        for (const s of [-1, 1]) {
          const t = V.norm([s * Math.cos(g), 0, -Math.sin(g)]);
          const nn = V.norm(V.sub([0, 0, 1], V.mul(t, V.dot([0, 0, 1], t))));
          const o = [s * 0.014, 0, -hv / 2];
          mal.perfil(o, V.add(o, V.mul(t, Ls)), [dv, bf], nn, "I", hex("#7a8da2"));
          mal.caja([s * 0.007 - 0.007, 0, -hv - 0.06], X, Y, Z, 0.014, bf + 0.03, hv + 0.11, pl, 0, (hv + 0.11) / 2);
        }
        for (const zz of [-0.12 * hv, -0.32 * hv, -0.55 * hv, -0.78 * hv, -0.95 * hv]) for (const yy of [-bf / 2 + 0.04, bf / 2 - 0.04]) {
          mal.cilindro([-0.045, yy, zz], X, rb, 0.09, pe, 10);
          mal.hexagono([0.016, yy, zz], X, rn, hn, tu); mal.hexagono([-0.016 - hn, yy, zz], X, rn, hn, tu);
        }
        nota([-1.0, 0, 0.5], "Viga de marco", [-0.9, 0, -0.1]);
        nota([0.35, bf, 0.4], "Placas de extremo (empalme de cumbrera)", [0, bf / 2, -0.1 * hv]);
        nota([0.4, -bf - 0.1, -hv - 0.2], "Tornillos", [0.02, -bf / 2 + 0.04, -0.78 * hv]);
      } else if (tipo === "clip") {
        const g = (c.pend || 0) * Math.PI / 180, t = [Math.cos(g), 0, Math.sin(g)], n = [-Math.sin(g), 0, Math.cos(g)];
        const W = (c.apoyo || "").startsWith("W|"), ha = c.d_apoyo || 0.05;
        ext(V.mul(t, -0.9), V.mul(t, 0.9), W ? n : Y, c.apoyo, W ? CT["Viga de marco"] : CT["Cuerda superior"], [ha, c.b_apoyo || 0.15]);
        const r = largueroConClip(V.mul(n, ha / 2), n, c.lc, c.d_lc || 0.15, c.b_lc || 0.05);
        nota(V.add(r.eje, [0, 0.75, 0.15]), "Larguero " + (c.perfil_lc || ""), V.add(r.eje, [0, 0.5, 0]));
        nota(V.add(r.cara, [-0.35, -0.2, 0.25]), "Clip LI 76×6 × 100 mm", V.add(r.cara, [-0.01, 0, -0.02]));
        nota(V.add(r.cara, [-0.4, 0.3, -0.05]), "2 tornillos Ø 1/2\" ASTM A307 al alma del larguero", V.add(r.cara, [-0.01, 0.03, -0.05]));
        nota(V.add(V.mul(t, -0.55), [0, -0.3, -0.12]), "2 tornillos Ø 1/2\" al apoyo", V.add(V.mul(n, ha / 2), V.mul(r.u, -(c.b_lc || 0.05) / 2 - 0.045)));
        nota(V.add(V.mul(t, 0.7), [0, 0.1, -0.2]), (W ? "Viga " : "Cuerda superior ") + (c.perfil_apoyo || ""), V.mul(t, 0.6));
        nota(V.add(r.eje, [0.35, -0.55, 0.2]), "Lámina trapezoidal con pijas autotaladrantes", V.add(r.eje, [0, -0.4, 0.09]));
      } else if (tipo === "armadura_columna") {
        const g = (c.pend || 0) * Math.PI / 180, ts = [Math.cos(g), 0, Math.sin(g)], ns = [-Math.sin(g), 0, Math.cos(g)];
        const p = Math.max(c.peralte || 0.4, 0.15), hcs = c.b_cs || 0.05, hci = c.b_ci || 0.05, bc = c.d_cs || 0.15;
        const ztop = hcs / 2 + 0.01, x0 = d / 2;
        ext([0, 0, -1.6], [0, 0, ztop], X, c.col, CT.Columna, [d, bf]);                        // columna
        placa([0, 0, ztop + 0.005], Z, X, Y, 0.01, d + 0.04, bf + 0.04);                       // placa de tapa
        const Lc = 1.9;
        ext([x0, 0, 0], V.add([x0, 0, 0], V.mul(ts, Lc)), Y, c.cs, CT["Cuerda superior"], [bc, hcs]);
        const ti = [1, 0, 0];
        ext([x0, 0, -p], V.add([x0, 0, -p], V.mul(ti, Lc)), Y, c.ci, CT["Cuerda inferior"], [c.d_ci || 0.15, hci]);
        const zs = x => Math.tan(g) * (x - x0);
        const xm = [x0 + 0.06, x0 + 0.85, x0 + 1.65];
        for (const x of xm) ext([x, 0, -p + hci / 2], [x, 0, zs(x) - hcs / 2], Y, c.mo, CT.Montante, [c.d_mo || 0.1, c.b_mo || 0.05]);
        ext([xm[0], 0, zs(xm[0]) - hcs / 2], [xm[1], 0, -p + hci / 2], Y, c.di, CT.Diagonal, [c.d_mo || 0.1, c.b_mo || 0.05]);
        ext([xm[1], 0, zs(xm[1]) - hcs / 2], [xm[2], 0, -p + hci / 2], Y, c.di, CT.Diagonal, [c.d_mo || 0.1, c.b_mo || 0.05]);
        for (const zz of [0, -p]) {                                                             // atiesadores 8 mm
          for (const sy of [-1, 1]) placa([0, sy * (bf / 4 + 0.002), zz], Z, X, Y, 0.008, d - 0.02, bf / 2 - 0.01);
          placa([x0 + 0.004, 0, zz], X, Y, Z, 0.008, bc + 0.06, Math.max(hcs, hci) + 0.12);    // placa de conexión
          for (const yy of [-bc / 3, bc / 3]) for (const dz of [-0.035, 0.035]) tornillo([x0 + 0.012, yy, zz + dz], X, 0.06);
        }
        largueroConClip(V.add([x0 + 0.45, 0, zs(x0 + 0.45)], V.mul(ns, hcs / 2)), ns, c.lc, c.d_lc || 0.15, c.b_lc || 0.05, 1.0, false);
        nota([-0.5, 0, -1.2], "Columna " + (c.perfil || ""), [0, 0, -1.1]);
        nota([-0.6, 0.3, 0.05], "Atiesadores 8 mm", [0, bf / 4, 0]);
        nota([x0 + 1.4, 0, zs(x0 + 1.4) + 0.35], "Cuerda superior " + (c.perfil_cs || ""), V.add([x0 + 1.4, 0, 0], [0, 0, zs(x0 + 1.4)]));
        nota([x0 + 1.5, 0, -p - 0.3], "Cuerda inferior " + (c.perfil_ci || ""), [x0 + 1.5, 0, -p]);
        nota([x0 + 0.85, 0.3, -p * 0.4], "Montante " + (c.perfil_mo || ""), [xm[1], 0, -p * 0.5]);
        nota([x0 + 1.25, -0.3, -p * 0.7], "Diagonal " + (c.perfil_di || ""), [(xm[1] + xm[2]) / 2, 0, -p * 0.5]);
        nota([x0 + 0.2, -0.45, -p - 0.15], "Placa de conexión 8 mm con tornillos Ø 1/2\"", [x0, -bc / 3, -p]);
      } else if (tipo === "nudo_armadura") {
        const hci = c.b_ci || 0.05, bc = c.d_ci || 0.15, h = 0.8, dm = c.d_mo || 0.1, bm = c.b_mo || 0.05;
        ext([-0.9, 0, 0], [0.9, 0, 0], Y, c.ci, CT["Cuerda inferior"], [bc, hci]);
        ext([0, 0, hci / 2], [0, 0, h], Y, c.mo, CT.Montante, [dm, bm]);
        ext([0.02, 0, hci / 2], [0.75, 0, h], Y, c.di, CT.Diagonal, [dm, bm]);
        ext([-0.02, 0, hci / 2], [-0.75, 0, h], Y, c.di, CT.Diagonal, [dm, bm]);
        mal.prisma([0, -0.004, 0], Y, X, Z, [[-0.22, hci / 2], [0.22, hci / 2], [0.3, 0.22], [-0.3, 0.22]], 0.008, pl);   // cartabón
        for (const [x, z] of [[0, 0.12], [0.11, 0.13], [-0.11, 0.13], [0.16, 0.08], [-0.16, 0.08]]) tornillo([x, 0, z], Y, Math.min(dm, 0.12));
        nota([0.9, 0, -0.25], "Cuerda inferior " + (c.perfil_ci || ""), [0.7, 0, 0]);
        nota([0, 0.35, h + 0.1], "Montante " + (c.perfil_mo || ""), [0, 0, h * 0.8]);
        nota([0.75, -0.3, h * 0.7], "Diagonales " + (c.perfil_di || ""), [0.55, 0, h * 0.72]);
        nota([-0.75, -0.4, 0.1], "Cartabón (gusset) 8 mm con tornillos Ø 1/2\" o soldadura", [-0.2, 0, 0.12]);
      } else if (tipo === "tornapunta") {
        const p = Math.max(c.peralte || 0.6, 0.3), hci = c.b_ci || 0.05, hcs = c.b_cs || 0.05, dl = c.d_lc || 0.15;
        ext([-1.3, 0, 0], [1.3, 0, 0], Y, c.ci, CT["Cuerda inferior"], [c.d_ci || 0.15, hci]);
        ext([-1.3, 0, p], [1.3, 0, p], Y, c.cs, CT["Cuerda superior"], [c.d_cs || 0.15, hcs]);
        for (const x of [-1.2, 1.2]) ext([x, 0, hci / 2], [x, 0, p - hcs / 2], Y, c.mo, CT.Montante, [0.1, 0.05]);
        const r = largueroConClip([0, 0, p + hcs / 2], Z, c.lc, dl, c.b_lc || 0.05, 2 * (p + 0.4), false);
        const zl = p + hcs / 2 + 0.03;
        for (const sy of [-1, 1]) {
          const A = [0, sy * (p + hcs / 2 - hci / 2 + 0.03), zl], Bq = [0, sy * 0.04, hci / 2 + 0.02];
          ext(A, Bq, X, c.tp, CT.Tornapunta, [0.038, 0.038]);
          tornillo(V.add(A, [0, 0, 0.01]), X, 0.06);
          tornillo(V.add(Bq, [0, sy * 0.03, 0.03]), X, 0.06);
        }
        placa([0, 0, hci / 2 + 0.06], X, Y, Z, 0.008, 0.16, 0.12);                               // placa de conexión
        nota([0.2, p + 0.45, p + 0.35], "Larguero " + (c.perfil_lc || ""), [0, 0.5, p + hcs / 2 + dl / 2]);
        nota([0.35, -0.55, p * 0.45], "Tornapunta " + (c.perfil_tp || "") + " (ambos lados), 45°", [0, -p * 0.45, p * 0.5]);
        nota([0.3, 0.55, p * 0.1], "Placa de conexión 8 mm soldada a la cuerda inferior", [0, 0.05, hci / 2 + 0.06]);
        nota([-0.35, -p - 0.4, zl + 0.15], "2 tornillos Ø 1/2\" en el alma del larguero", [0, -p, zl]);
        nota([-0.8, 0, -0.25], "Cuerda inferior " + (c.perfil_ci || ""), [-0.6, 0, 0]);
        nota([-0.8, 0, p + 0.25], "Cuerda superior " + (c.perfil_cs || ""), [-0.6, 0, p]);
      } else if (tipo === "tensor") {
        const g = (c.pend || 0) * Math.PI / 180, t = [Math.cos(g), 0, Math.sin(g)], n = [-Math.sin(g), 0, Math.cos(g)];
        const dl = c.d_lc || 0.15, bl = c.b_lc || 0.05, s = 1.0, rt = (c.d_te || 0.0095) / 2;
        const caras = [];
        for (const k of [0, 1]) {
          const base = V.mul(t, k * s);
          ext(V.add(base, [0, -0.6, 0]), V.add(base, [0, 0.6, 0]), n, c.lc, CT["Larguero de cubierta"], [dl, bl]);
          caras.push(base);
        }
        const A = V.add(V.mul(t, -0.25), V.mul(n, 0)), Bq = V.add(V.mul(t, s + 0.25), V.mul(n, 0));
        mal.cilindro(A, t, rt, s + 0.5, CT.Tensor, 12);
        for (const base of caras) for (const sg of [-1, 1]) {
          const q = V.add(base, V.mul(t, sg * (bl / 2 + 0.006)));
          mal.hexagono(q, V.mul(t, sg), rt * 2.4, rt * 1.6, tu);
          mal.cilindro(V.sub(q, V.mul(t, sg * 0.003)), V.mul(t, sg), rt * 3, 0.003, pl, 12);
        }
        nota(V.add(V.mul(t, s / 2), [0, 0.15, 0.25]), "Tensor " + (c.perfil_te || "") + " a media altura del alma", V.mul(t, s / 2));
        nota(V.add(V.mul(t, -0.2), [0, -0.45, 0.2]), "Tuerca y rondana en cada larguero", V.mul(t, -(bl / 2 + 0.006)));
        nota([0, 0.75, 0.25], "Largueros " + (c.perfil_lc || ""), [0, 0.5, 0]);
      } else if (tipo === "larguero_muro") {
        const dl = c.d_lm || 0.15, bl = c.b_lm || 0.05;
        ext([0, 0, -1.0], [0, 0, 1.0], X, c.col, CT.Columna, [d, bf]);
        const xo = -d / 2;                                                                     // patín exterior
        ext([xo - dl / 2, -0.8, 0], [xo - dl / 2, 0.8, 0], [-1, 0, 0], c.lm, CT["Larguero de muro"], [dl, bl]);
        placa([xo - 0.003, 0, bl / 2 + 0.045], [-1, 0, 0], Y, Z, 0.006, 0.10, 0.09);
        placa([xo - 0.04, 0, bl / 2 + 0.003], Z, X, Y, 0.006, 0.076, 0.10);
        for (const yy of [-0.03, 0.03]) { tornillo([xo - 0.003, yy, bl / 2 + 0.06], X, 0.05); tornillo([xo - 0.045, yy, bl / 2], Z, 0.05); }
        nota([xo - 0.4, 0.6, 0.3], "Larguero de muro " + (c.perfil_lm || ""), [xo - dl / 2, 0.5, 0]);
        nota([xo + 0.3, -0.5, 0.35], "Clip LI 76×6 con 2 + 2 tornillos Ø 1/2\"", [xo - 0.02, 0, bl / 2 + 0.05]);
        nota([0.35, 0, -0.9], "Columna " + (c.perfil || ""), [0, 0, -0.8]);
      } else if (tipo === "contraventeo") {
        const rt = (c.d_cv || 0.016) / 2;
        ext([0, 0, 0], [0, 0, 1.6], X, c.col, CT.Columna, [d, bf]);
        mal.caja([0, 0, -0.03], Z, X, Y, 0.03, d + 0.2, bf + 0.2, pl);
        mal.prisma([0, -0.005, 0], Y, X, Z, [[d / 2, 0.05], [d / 2 + 0.25, 0.05], [d / 2, 0.35]], 0.01, pl);   // placa
        const dir = V.norm([1, 0, 1]);
        const P0 = [d / 2 + 0.09, 0, 0.16];
        mal.cilindro(P0, dir, rt, 1.4, CT.Contraventeo, 12);
        mal.hexagono(V.sub(P0, V.mul(dir, 0.012)), dir, rt * 2.4, rt * 1.6, tu);
        mal.cilindro(V.sub(P0, V.mul(dir, 0.016)), dir, rt * 3.2, 0.004, pl, 12);
        nota([d / 2 + 0.9, 0, 1.2], "Contraventeo " + (c.perfil_cv || ""), V.add(P0, V.mul(dir, 0.9)));
        nota([d / 2 + 0.5, -0.4, 0.05], "Placa de conexión soldada a la columna", [d / 2 + 0.1, 0, 0.1]);
        nota([d / 2 + 0.3, 0.45, 0.4], "Tuerca y rondana biselada", P0);
        nota([-0.4, 0, 1.4], "Columna " + (c.perfil || ""), [0, 0, 1.3]);
      } else if (tipo === "empotre") {
        mal.caja([0.15, 0, -0.8], X, Y, Z, 0.3, 1.6, 2.0, COLOR_TIPO.concreto, 0, 0.8);
        mal.caja([0, 0, -0.25], X, Y, Z, 0.02, 0.25, 0.5, pl, 0, 0.25);
        mal.perfil([-0.0, 0, 0], [-1.3, 0, 0], [d, bf], Z, "I", hex("#7a8da2"));
        for (const zz of [0.17, -0.17]) for (const yy of [-0.08, 0.08]) { mal.cilindro([-0.05, yy, zz], X, 0.01, 0.35, pe, 10); mal.hexagono([-0.02, yy, zz], X, 0.019, 0.014, tu); }
        nota([-1.0, 0, 0.35], "Viga en voladizo", [-0.9, 0, 0.1]);
        nota([0.2, 0.5, 0.5], "Placa con anclas al muro", [0, 0.1, 0.2]);
      }
      // encuadre según la geometría del detalle
      const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
      for (let i = 0; i < mal.p.length; i += 3) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], mal.p[i + k]); hi[k] = Math.max(hi[k], mal.p[i + k]); }
      this.detalle.caja = [lo, hi];
      if (c.d || c.dv) etq.push({ p: [lo[0], hi[1], lo[2]], t: "Perfiles esquemáticos: " + (c.d ? `columna ${(c.d * 100).toFixed(0)} cm` : "") + (c.d && c.dv ? ", " : "") + (c.dv ? `viga ${(c.dv * 100).toFixed(0)} cm` : "") + " de peralte", c: "#5b6675" });
    }
  }
  window.Vista3D = Vista3D;
})();
