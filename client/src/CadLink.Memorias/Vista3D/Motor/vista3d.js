// ============================================================================
//  EL VISOR 3D DEL MODELO DE ETABS / SAP2000 (la pagina de PaginaVista3D, en el WebView2 de CadLink)
//
//  Adaptado de desktop_app/src/lib/escena3d.ts, components/views/Vista3D.tsx y
//  components/views/ViewCube.tsx de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT;
//  ver AGRADECIMIENTOS.md). De ahi salen: la camara ortografica con Z hacia arriba y la vista inicial
//  de «Set 3D View» de ETABS (planta 225°, elevacion 35°), el encuadre (encuadrar), el suelo grillado
//  (sueloGrillado), las paletas clara y oscura (PALETAS), la luz hemisferica con sol y relleno (LUZ y
//  crearVisor), las piezas extruidas con sus aristas a 25° (prismasPlanta), el dibujo bajo demanda y el
//  viaje de la camara (crearVisor) y el cubo de vistas con su brujula (ViewCube). Lo propio de CadLink:
//  la escena llega ya resuelta de C# (EscenaVista3D: el triedro de cada barra, su seccion real y el
//  punto de insercion), los filtros y el corte por un eje (las reglas de VistaModelo.EnElCorte), la
//  terna XYZ de la vista de siempre, y los datos de la pieza al pulsarla.
//
//  three.js r169 (licencia MIT) y sus OrbitControls vienen en la misma pagina como texto; aqui se
//  convierten en URL blob: y se importan (ver urlsDelMotor y PaginaVista3D.cs).
//
//  Lo que CadLink le pide a la pagina, con ExecuteScriptAsync:
//    vista.aplicar({tema, filtros, corte})   el tema, que piezas se ven y el corte por un eje
//    vista.preset('ISO' | 'FRENTE' | 'LADO' | 'PLANTA' | 'ENCUADRAR')
//  y la pagina le avisa con chrome.webview.postMessage: {tipo: 'lista'} al terminar de armarse, o
//  {tipo: 'sinWebGL'} si no pudo (CadLink vuelve entonces a las vistas pintadas en WPF).
// ============================================================================
(function () {
  'use strict';

  // ---------------------------------------------------------------- la apariencia (escena3d.ts)

  const PLANO_ETABS = (225 * Math.PI) / 180;
  const ELEVACION_ETABS = (35 * Math.PI) / 180;
  const APERTURA_ETABS = 60;
  const ALCANCE_ORTO = 3000;

  // Las de STRUCTURAL DESIGN (PALETAS de escena3d.ts). Las diagonales van con el color de las vigas
  // secundarias y los muros con el de las placas de concreto, que es lo que son.
  const PALETAS = {
    claro: {
      fondo: 0xffffff, columna: 0x9aa4b2, trabe: 0xc9cdd3, diagonal: 0xd3d6da, muro: 0x8e99a6, losa: 0xd8dce3,
      borde: 0x687280, bordeMuro: 0x5b6675, bordeLosa: 0x687280, corte: 0x38bdf8, activa: 0x0ea5e9,
      suelo: [0xdfe4ec, 0xb9c3d2], ejes: ['#c0392b', '#278a3e', '#2a62b8'], placa: 'rgba(255,255,255,0.23)',
    },
    oscuro: {
      fondo: 0x15191e, columna: 0x647082, trabe: 0x7c8491, diagonal: 0x6b7280, muro: 0x5f6b7c, losa: 0x4b5563,
      borde: 0x9aa4b2, bordeMuro: 0x8a94a3, bordeLosa: 0x9aa4b2, corte: 0x38bdf8, activa: 0x38bdf8,
      suelo: [0x2c333d, 0x3d4757], ejes: ['#f06a6e', '#4cc06a', '#7c9cf2'], placa: 'rgba(255,255,255,0.06)',
    },
  };

  const LUZ = { cielo: 0xffffff, suelo: 0xb0bac8, hemi: 1.35, sol: 0xffffff, iSol: 1.15, relleno: 0.55 };

  const TIPOS = ['losa', 'muro', 'trabe', 'diagonal', 'columna'];
  const NOMBRES = { columna: 'Columna', trabe: 'Trabe', diagonal: 'Diagonal', muro: 'Muro', losa: 'Losa' };

  // Lo que se empuja hacia atras cada tipo (polygonOffset): la losa mas, para que la trabe que la toca
  // por debajo y la columna que la atraviesa se vean enteras, sin parpadeo en la cara comun.
  const EMPUJE = { losa: 2.5, muro: 1.5, trabe: 1, diagonal: 1, columna: 0.5 };

  const texto = (id) => (document.getElementById(id) || { textContent: '' }).textContent;

  // ---------------------------------------------------------------- cargar three.js

  /**
   * Las URL de los dos modulos del motor: three.js tal cual y OrbitControls con su «from 'three'»
   * cambiado por la URL de three.js (un nombre pelado no se resuelve sin mapa de importacion).
   * `crearUrl(texto)` da la URL de un texto: URL blob: en la pagina, un archivo en las pruebas.
   */
  function urlsDelMotor(textoThree, textoOrbit, crearUrl) {
    const uThree = crearUrl(textoThree);
    const orbit = textoOrbit.replace(/from\s*(['"])three\1/g, () => "from '" + uThree + "'");
    if (orbit === textoOrbit) throw new Error('OrbitControls.js ya no importa de «three»: revisar la versión.');
    return [uThree, crearUrl(orbit)];
  }

  async function cargarMotor() {
    // Las pruebas con node dan el motor ya cargado (y un WebGLRenderer de mentira)
    if (window.cadlinkMotor) return window.cadlinkMotor;
    const url = (t) => URL.createObjectURL(new Blob([t], { type: 'text/javascript' }));
    const [uThree, uOrbit] = urlsDelMotor(texto('motor-three'), texto('motor-orbit'), url);
    const THREE = await import(uThree);
    const { OrbitControls } = await import(uOrbit);
    return { THREE, OrbitControls };
  }

  function avisarACadLink(m) {
    try {
      if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage(m);
    } catch (e) { /* fuera de CadLink no hay a quien avisar */ }
  }

  // ---------------------------------------------------------------- el corte (VistaModelo.EnElCorte)

  /**
   * ¿La pieza entra en el corte? La rebanada de `espesor` centrada en el eje, mas todo lo que queda
   * del lado que se mira: es un alzado, se ve lo cortado y lo que hay detras. Se mira la pieza
   * COMPLETA (sus extremos o sus vertices), no su centro: una trabe que cruza el eje entra.
   */
  function enElCorte(ext, corte) {
    if (!corte) return true;
    const medio = Math.max(corte.espesor || 0.6, 0.05) / 2;
    const [min, max] = corte.enX ? [ext[0], ext[1]] : [ext[2], ext[3]];
    if (max >= corte.o - medio && min <= corte.o + medio) return true;
    return corte.haciaMas ? min > corte.o + medio : max < corte.o - medio;
  }

  // ---------------------------------------------------------------- el visor

  function crearVista(THREE, OrbitControls, escena, estado) {
    const V3 = THREE.Vector3;
    const DIRECCION_ETABS = new V3(
      Math.cos(ELEVACION_ETABS) * Math.cos(PLANO_ETABS), Math.cos(ELEVACION_ETABS) * Math.sin(PLANO_ETABS), Math.sin(ELEVACION_ETABS));
    // OrbitControls no admite mirar justo por el eje Z: la planta va apenas inclinada, con el norte arriba
    const haciaZ = (d) => (d.x === 0 && d.y === 0 ? new V3(0, -0.002, Math.sign(d.z) || 1).normalize() : d.clone().normalize());
    const PRESETS = {
      ISO: () => DIRECCION_ETABS.clone(),
      FRENTE: () => new V3(0, -1, 0),
      LADO: () => new V3(1, 0, 0),
      PLANTA: () => haciaZ(new V3(0, 0, 1)),
    };

    let tema = estado && estado.tema === 'oscuro' ? 'oscuro' : 'claro';
    let pal = PALETAS[tema];
    let filtros = { columna: true, trabe: true, diagonal: true, muro: true, losa: true };
    let corte = null;
    let claveCorte = '';

    const el = document.getElementById('v3d');
    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(window.devicePixelRatio || 1);
    el.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const cielo = new THREE.HemisphereLight(LUZ.cielo, LUZ.suelo, LUZ.hemi);
    scene.add(cielo);
    const sol = new THREE.DirectionalLight(LUZ.sol, LUZ.iSol);
    sol.position.set(-24, -34, 46);
    scene.add(sol);
    const relleno = new THREE.DirectionalLight(0xffffff, LUZ.relleno);
    relleno.position.set(28, 26, 20);
    scene.add(relleno);

    const camera = new THREE.OrthographicCamera(-10, 10, 10, -10, -ALCANCE_ORTO, ALCANCE_ORTO);
    camera.up.set(0, 0, 1);
    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    // Como la vista de siempre de CadLink: el izquierdo gira, el derecho (y el central) mueven
    controls.mouseButtons = { LEFT: THREE.MOUSE.ROTATE, MIDDLE: THREE.MOUSE.PAN, RIGHT: THREE.MOUSE.PAN };
    controls.zoomToCursor = true;

    const ancho = () => Math.max(1, el.clientWidth || 1);
    const alto = () => Math.max(1, el.clientHeight || 1);

    // ------------------------------------------------------------ las piezas

    const piezas = [];   // { tipo, datos, ext: [xmin, xmax, ymin, ymax], pos, nor, aristas, caja }
    const formas = (escena.secciones || []).map((s) => {
      const forma = new THREE.Shape();
      if (s.r) {
        forma.absarc(0, 0, s.r, 0, Math.PI * 2, false);
        if (s.ri) { const h = new THREE.Path(); h.absarc(0, 0, s.ri, 0, Math.PI * 2, true); forma.holes.push(h); }
      } else {
        for (let i = 0; i + 1 < s.c.length; i += 2) (i ? forma.lineTo(s.c[i], s.c[i + 1]) : forma.moveTo(s.c[i], s.c[i + 1]));
        if (s.h && s.h.length >= 6) {
          const h = new THREE.Path();
          for (let i = 0; i + 1 < s.h.length; i += 2) (i ? h.lineTo(s.h[i], s.h[i + 1]) : h.moveTo(s.h[i], s.h[i + 1]));
          forma.holes.push(h);
        }
      }
      // La seccion extruida a un metro: cada barra la estira a su largo con su matriz
      const geo = new THREE.ExtrudeGeometry(forma, { depth: 1, bevelEnabled: false, curveSegments: 12 });
      return { geo, aristas: new THREE.EdgesGeometry(geo, 25) };
    });

    const m = new THREE.Matrix4();
    const guardar = (datos, tipo, geo, aristas, ext) => {
      const g = geo.index ? geo.toNonIndexed() : geo;
      g.computeBoundingBox();
      piezas.push({
        tipo, datos, ext,
        pos: g.attributes.position.array, nor: g.attributes.normal.array, aristas: aristas.attributes.position.array,
        caja: g.boundingBox.clone(),
      });
      geo.dispose(); g.dispose(); aristas.dispose();
    };

    (escena.elementos || []).forEach((d) => {
      if (!NOMBRES[d.t]) return;
      if (d.pol) {
        // Muro o losa: el poligono en su plano, extruido su espesor, medio a cada lado
        const v = [];
        for (let i = 0; i + 2 < d.pol.length; i += 3) v.push(new V3(d.pol[i], d.pol[i + 1], d.pol[i + 2]));
        if (v.length < 3) return;
        const n = new V3(d.nr[0], d.nr[1], d.nr[2]).normalize();
        let a = null;
        for (let i = 1; i < v.length && !a; i++) {
          const t = v[i].clone().sub(v[0]);
          t.addScaledVector(n, -t.dot(n));
          if (t.lengthSq() > 1e-10) a = t.normalize();
        }
        if (!a) return;
        const b = new V3().crossVectors(n, a);
        const forma = new THREE.Shape(v.map((p) => { const q = p.clone().sub(v[0]); return new THREE.Vector2(q.dot(a), q.dot(b)); }));
        const e = d.e > 0.001 ? d.e : 0.1;
        const geo = new THREE.ExtrudeGeometry(forma, { depth: e, bevelEnabled: false });
        const aristas = new THREE.EdgesGeometry(geo, 25);
        m.makeBasis(a, b, n).setPosition(v[0].clone().addScaledVector(n, -e / 2));
        geo.applyMatrix4(m); aristas.applyMatrix4(m);
        const xs = v.map((p) => p.x), ys = v.map((p) => p.y);
        guardar(d, d.t, geo, aristas, [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)]);
        return;
      }
      // Barra: su seccion, con X en u, Y en v y el largo en el eje (el triedro de EscenaVista3D)
      const f = formas[d.k];
      if (!f || !d.p) return;
      const p1 = new V3(d.p[0], d.p[1], d.p[2]), p2 = new V3(d.p[3], d.p[4], d.p[5]);
      const w = p2.clone().sub(p1);
      if (w.lengthSq() < 1e-12) return;
      m.makeBasis(new V3(...d.u), new V3(...d.v), w).setPosition(p1);
      const geo = f.geo.clone().applyMatrix4(m), aristas = f.aristas.clone().applyMatrix4(m);
      guardar(d, d.t, geo, aristas, [Math.min(p1.x, p2.x), Math.max(p1.x, p2.x), Math.min(p1.y, p2.y), Math.max(p1.y, p2.y)]);
    });
    formas.forEach((f) => { f.geo.dispose(); f.aristas.dispose(); });

    const cajaModelo = new THREE.Box3();
    piezas.forEach((p) => cajaModelo.union(p.caja));

    // ------------------------------------------------------------ las mallas, una por tipo

    const grupo = new THREE.Group();
    scene.add(grupo);
    const mallas = {};   // tipo -> { malla, lineas, rangos: [[inicio, pieza]] }
    let visibles = [];

    function fundir(lista, campo) {
      let n = 0;
      lista.forEach((p) => { n += p[campo].length; });
      const a = new Float32Array(n);
      let k = 0;
      lista.forEach((p) => { a.set(p[campo], k); k += p[campo].length; });
      return a;
    }

    function rehacer() {
      Object.values(mallas).forEach((x) => {
        grupo.remove(x.malla); grupo.remove(x.lineas);
        x.malla.geometry.dispose(); x.lineas.geometry.dispose(); x.malla.material.dispose(); x.lineas.material.dispose();
      });
      Object.keys(mallas).forEach((k) => delete mallas[k]);
      visibles = piezas.filter((p) => filtros[p.tipo] !== false && enElCorte(p.ext, corte));
      TIPOS.forEach((tipo) => {
        const lista = visibles.filter((p) => p.tipo === tipo);
        if (!lista.length) return;
        const geo = new THREE.BufferGeometry();
        geo.setAttribute('position', new THREE.BufferAttribute(fundir(lista, 'pos'), 3));
        geo.setAttribute('normal', new THREE.BufferAttribute(fundir(lista, 'nor'), 3));
        geo.computeBoundingSphere();
        const empuje = EMPUJE[tipo];
        const malla = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({
          color: pal[tipo], polygonOffset: true, polygonOffsetFactor: empuje, polygonOffsetUnits: empuje,
        }));
        const lgeo = new THREE.BufferGeometry();
        lgeo.setAttribute('position', new THREE.BufferAttribute(fundir(lista, 'aristas'), 3));
        const borde = tipo === 'muro' ? pal.bordeMuro : tipo === 'losa' ? pal.bordeLosa : pal.borde;
        const lineas = new THREE.LineSegments(lgeo, new THREE.LineBasicMaterial({ color: borde, transparent: true, opacity: 0.72 }));
        const rangos = [];
        let inicio = 0;
        lista.forEach((p) => { rangos.push([inicio, p]); inicio += p.pos.length / 3; });
        malla.userData.tipo = tipo;
        grupo.add(malla); grupo.add(lineas);
        mallas[tipo] = { malla, lineas, rangos };
      });
      quitarSeleccion();
      planoDelCorte();
      leyenda();
      invalidar();
    }

    // ------------------------------------------------------------ el suelo grillado (sueloGrillado)

    let suelo = null;
    function ponerSuelo() {
      if (suelo) { scene.remove(suelo); suelo.traverse((o) => { if (o.geometry) o.geometry.dispose(); if (o.material) o.material.dispose(); }); suelo = null; }
      if (cajaModelo.isEmpty()) return;
      const g = new THREE.Group();
      const tam = cajaModelo.getSize(new V3()), centro = cajaModelo.getCenter(new V3());
      const lado = Math.max(tam.x, tam.y, 10) * 3;
      const crudo = lado / 40, pot = Math.pow(10, Math.floor(Math.log10(crudo)));
      const paso = [1, 2, 5, 10].map((k) => k * pot).find((q) => q >= crudo) || crudo;
      const n = Math.ceil(lado / paso / 5) * 5, total = n * paso;
      [[n, pal.suelo[0], 0.7], [n / 5, pal.suelo[1], 0.8]].forEach(([div, color, op]) => {
        const grilla = new THREE.GridHelper(total, div, color, color);
        Object.assign(grilla.material, { transparent: true, opacity: op, depthWrite: false });
        grilla.rotation.x = Math.PI / 2;   // GridHelper va en XZ; el modelo tiene Z hacia arriba
        grilla.position.set(Math.round(centro.x / paso) * paso, Math.round(centro.y / paso) * paso, cajaModelo.min.z - 0.002);
        grilla.renderOrder = -1;
        g.add(grilla);
      });
      suelo = g;
      scene.add(g);
    }

    // ------------------------------------------------------------ el plano del corte

    let marcoCorte = null;
    function planoDelCorte() {
      if (marcoCorte) { scene.remove(marcoCorte); marcoCorte.geometry.dispose(); marcoCorte.material.dispose(); marcoCorte = null; }
      if (!corte || cajaModelo.isEmpty()) return;
      const c = cajaModelo, h = 0.5;
      const z0 = c.min.z - h, z1 = c.max.z + h;
      const pts = corte.enX
        ? [[corte.o, c.min.y - h, z0], [corte.o, c.max.y + h, z0], [corte.o, c.max.y + h, z1], [corte.o, c.min.y - h, z1]]
        : [[c.min.x - h, corte.o, z0], [c.max.x + h, corte.o, z0], [c.max.x + h, corte.o, z1], [c.min.x - h, corte.o, z1]];
      const geo = new THREE.BufferGeometry().setFromPoints(pts.map((p) => new V3(p[0], p[1], p[2])));
      marcoCorte = new THREE.LineLoop(geo, new THREE.LineBasicMaterial({ color: pal.corte, transparent: true, opacity: 0.9 }));
      scene.add(marcoCorte);
    }

    // ------------------------------------------------------------ la camara (encuadrar, viaje)

    function cajaVisible() {
      const b = new THREE.Box3();
      visibles.forEach((p) => b.union(p.caja));
      return b.isEmpty() ? cajaModelo.clone() : b;
    }

    function fijarAltoOrto(a, aspecto) {
      Object.assign(camera, { top: a / 2, bottom: -a / 2, left: (-a / 2) * aspecto, right: (a / 2) * aspecto, zoom: 1 });
      camera.updateProjectionMatrix();
    }

    /** Mira la caja entera desde `dir` (del objetivo a la camara), con el alto que la hace caber. */
    function encuadrar(caja, dir) {
      const b = caja.isEmpty() ? new THREE.Box3(new V3(-5, -5, 0), new V3(5, 5, 3)) : caja;
      const centro = b.getCenter(new V3()), radio = Math.max(0.5, b.getSize(new V3()).length() / 2);
      let aspecto = ancho() / alto();
      if (!(aspecto > 0.05 && Number.isFinite(aspecto))) aspecto = 1;
      const medio = THREE.MathUtils.degToRad(APERTURA_ETABS) / 2;
      const angulo = Math.min(medio, Math.atan(Math.tan(medio) * aspecto));
      const ACERCAR = 0.9;
      const dist = (radio / Math.sin(angulo)) * ACERCAR;
      fijarAltoOrto((2.1 * radio * ACERCAR) / Math.min(1, aspecto), aspecto);
      camera.position.copy(centro).addScaledVector(dir.clone().normalize(), dist);
      controls.target.copy(centro);
      camera.lookAt(centro);
      camera.updateProjectionMatrix();
      invalidar();
    }

    let viaje = null;
    const hasta = (d) => {
      const dist = camera.position.distanceTo(controls.target);
      camera.position.copy(controls.target).addScaledVector(d, dist);
      camera.lookAt(controls.target);
    };
    function ir(dir, ms) {
      const a = dir.clone().normalize();
      if (!ms) { viaje = null; hasta(a); invalidar(); return; }
      viaje = { de: camera.position.clone().sub(controls.target).normalize(), a, t0: performance.now(), ms };
      invalidar();
    }
    const direccion = () => {
      const d = camera.position.clone().sub(controls.target);
      return d.lengthSq() > 1e-12 ? d.normalize() : DIRECCION_ETABS.clone();
    };

    /** Encuadra lo que se ve y lleva la camara a `dir`: lo de la casa del cubo de STRUCTURAL DESIGN. */
    function irYEncuadrar(dir, ms) {
      encuadrar(cajaVisible(), direccion());
      ir(dir, ms);
    }

    function preset(nombre) {
      const n = String(nombre || '').toUpperCase();
      if (n === 'ENCUADRAR') { encuadrar(cajaVisible(), direccion()); return; }
      irYEncuadrar((PRESETS[n] || PRESETS.ISO)(), 350);
    }

    // ------------------------------------------------------------ el tamaño y el dibujo bajo demanda

    let pendientes = 3;
    function invalidar() { pendientes = Math.max(pendientes, 3); }

    function redimensionar() {
      const w = ancho(), h = alto();
      if (w < 2 || h < 2) return;
      renderer.setSize(w, h);
      const a = (camera.top - camera.bottom) / 2 || 10;
      camera.left = -a * (w / h); camera.right = a * (w / h);
      camera.updateProjectionMatrix();
      invalidar();
    }
    if (typeof ResizeObserver === 'function') new ResizeObserver(redimensionar).observe(el);
    else window.addEventListener('resize', redimensionar);

    controls.addEventListener('change', invalidar);
    ['pointerdown', 'pointermove', 'pointerup', 'wheel', 'keydown'].forEach((t) => el.addEventListener(t, invalidar, { passive: true }));

    const ultimaVista = new THREE.Matrix4(), ultimaProy = new THREE.Matrix4();
    let cuadros = 0;
    function cuadro() {
      if (viaje) {
        invalidar();
        const t = Math.min(1, (performance.now() - viaje.t0) / viaje.ms), s = t * t * (3 - 2 * t);
        const ang = viaje.de.angleTo(viaje.a);
        // Entre direcciones opuestas no hay camino unico: se rodea por el horizonte
        const paso = ang > 3.13 ? viaje.de.clone().applyAxisAngle(new V3(0, 0, 1), s * Math.PI)
          : viaje.de.clone().multiplyScalar(Math.sin((1 - s) * ang)).addScaledVector(viaje.a, Math.sin(s * ang)).divideScalar(Math.sin(ang) || 1);
        hasta(ang < 1e-4 ? viaje.a : paso.normalize());
        if (t >= 1) viaje = null;
      }
      if (controls.update()) invalidar();
      if (!camera.matrixWorld.equals(ultimaVista) || !camera.projectionMatrix.equals(ultimaProy)) invalidar();
      if (pendientes > 0) {
        pendientes -= 1;
        ultimaVista.copy(camera.matrixWorld);
        ultimaProy.copy(camera.projectionMatrix);
        renderer.render(scene, camera);
        cubo.dibujar();
        terna();
        cuadros += 1;
      }
    }
    const bucle = () => { cuadro(); requestAnimationFrame(bucle); };

    // ------------------------------------------------------------ la terna XYZ (la de VistaModelo)

    const lienzoTerna = document.getElementById('terna');
    function terna() {
      const ctx = lienzoTerna && lienzoTerna.getContext && lienzoTerna.getContext('2d');
      if (!ctx) return;
      const r = window.devicePixelRatio || 1, L = 32, o = 48;
      if (lienzoTerna.width !== 96 * r) { lienzoTerna.width = 96 * r; lienzoTerna.height = 96 * r; }
      ctx.setTransform(r, 0, 0, r, 0, 0);
      ctx.clearRect(0, 0, 96, 96);
      ctx.fillStyle = pal.placa;
      ctx.beginPath(); ctx.arc(o, o, 44, 0, Math.PI * 2); ctx.fill();
      const der = new V3().setFromMatrixColumn(camera.matrixWorld, 0), arr = new V3().setFromMatrixColumn(camera.matrixWorld, 1);
      [[new V3(1, 0, 0), 'X'], [new V3(0, 1, 0), 'Y'], [new V3(0, 0, 1), 'Z']].forEach(([eje, nombre], i) => {
        const x = o + eje.dot(der) * L, y = o - eje.dot(arr) * L;
        const color = pal.ejes[i];
        ctx.strokeStyle = color; ctx.fillStyle = color; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(o, o); ctx.lineTo(x, y); ctx.stroke();
        let lx = x - o, ly = y - o;
        const largo = Math.hypot(lx, ly);
        if (largo > 1e-6) {
          lx /= largo; ly /= largo;
          // La punta de flecha: dice el SENTIDO del eje
          ctx.beginPath(); ctx.moveTo(x, y);
          ctx.lineTo(x - lx * 7 - ly * 3, y - ly * 7 + lx * 3); ctx.lineTo(x - lx * 7 + ly * 3, y - ly * 7 - lx * 3);
          ctx.closePath(); ctx.fill();
        }
        ctx.font = 'bold 11px Segoe UI, Arial, sans-serif';
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillText(nombre, x + lx * 8, y + ly * 8);
      });
    }

    // ------------------------------------------------------------ el cubo de vistas (ViewCube.tsx)

    const cubo = crearCubo(THREE, document.getElementById('cubo'), {
      camara: () => camera, ir: (d) => { ir(haciaZ(d), 350); }, girar: (d) => ir(d, 0),
    });
    const casa = document.getElementById('casa');
    if (casa) casa.addEventListener('click', () => preset('ISO'));

    // ------------------------------------------------------------ pulsar una pieza

    const info = document.getElementById('info');
    const rayo = new THREE.Raycaster();
    let seleccion = null;

    function quitarSeleccion() {
      if (seleccion) { scene.remove(seleccion); seleccion.geometry.dispose(); seleccion.material.dispose(); seleccion = null; }
      if (info) info.hidden = true;
    }

    /** La pieza bajo un punto de la vista (coordenadas normalizadas, −1 a 1), con sus datos a la vista. */
    function elegirEn(x, y) {
      quitarSeleccion();
      rayo.setFromCamera(new THREE.Vector2(x, y), camera);
      const objetos = Object.values(mallas).map((q) => q.malla);
      const hit = rayo.intersectObjects(objetos, false)[0];
      if (!hit) { invalidar(); return null; }
      const { rangos } = mallas[hit.object.userData.tipo];
      const vertice = hit.faceIndex * 3;
      let lo = 0, hi = rangos.length - 1;
      while (lo < hi) { const mid = (lo + hi + 1) >> 1; if (rangos[mid][0] <= vertice) lo = mid; else hi = mid - 1; }
      const p = rangos[lo][1];
      const geo = new THREE.BufferGeometry();
      geo.setAttribute('position', new THREE.BufferAttribute(p.pos, 3));
      geo.setAttribute('normal', new THREE.BufferAttribute(p.nor, 3));
      seleccion = new THREE.Mesh(geo, new THREE.MeshLambertMaterial({ color: pal.activa, polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -1 }));
      scene.add(seleccion);
      if (info) { info.textContent = datosDe(p); info.hidden = false; }
      invalidar();
      return p.datos.id;
    }

    function datosDe(p) {
      const d = p.datos;
      const renglones = [NOMBRES[p.tipo] + '  ' + d.id];
      if (d.n) renglones.push('Nivel: ' + d.n);
      if (d.s) renglones.push('Sección: ' + d.s + (d.d ? '  ' + d.d : ''));
      if (d.p) {
        const L = Math.hypot(d.p[3] - d.p[0], d.p[4] - d.p[1], d.p[5] - d.p[2]);
        renglones.push('Largo: ' + L.toFixed(2) + ' m');
      } else if (d.e) {
        renglones.push('Espesor: ' + (d.e * 100).toFixed(0) + ' cm');
      }
      return renglones.join('\n');
    }

    let abajo = null;
    renderer.domElement.addEventListener('pointerdown', (e) => { abajo = { x: e.clientX, y: e.clientY, b: e.button }; });
    renderer.domElement.addEventListener('pointerup', (e) => {
      const a = abajo;
      abajo = null;
      if (!a || a.b !== 0 || Math.hypot(e.clientX - a.x, e.clientY - a.y) > 4) return;
      const r = renderer.domElement.getBoundingClientRect();
      elegirEn(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1);
    });
    renderer.domElement.addEventListener('contextmenu', (e) => e.preventDefault());

    // ------------------------------------------------------------ la leyenda

    const cajaLeyenda = document.getElementById('leyenda');
    function leyenda() {
      if (!cajaLeyenda) return;
      if (!piezas.length) {
        cajaLeyenda.textContent = (escena.elementos || []).length ? 'El modelo no trae elementos que mostrar.' : 'Lee el modelo de ETABS para verlo aquí.';
        return;
      }
      let t = visibles.length + ' elementos';
      if (corte) {
        t += '   ·   corte por el eje ' + corte.eje + ' (' + (corte.enX ? 'X' : 'Y') + ' = ' + corte.o.toFixed(3) + ' m, rebanada de '
          + Math.round((corte.espesor || 0.6) * 100) + ' cm)';
        if (!visibles.length) t += '   ·   el corte no toca ningún elemento: prueba con otro eje';
      }
      cajaLeyenda.textContent = t + '   ·   pulsa una pieza para ver sus datos';
    }

    // ------------------------------------------------------------ lo que pide CadLink

    function ponerTema(t) {
      tema = t === 'oscuro' ? 'oscuro' : 'claro';
      pal = PALETAS[tema];
      scene.background = new THREE.Color(pal.fondo);
      if (document.body) document.body.className = tema;
      ponerSuelo();
    }

    function aplicar(e) {
      const nuevo = e || {};
      const t = nuevo.tema === 'oscuro' ? 'oscuro' : 'claro';
      const cambioTema = t !== tema || !scene.background;
      if (cambioTema) ponerTema(t);
      if (nuevo.filtros) filtros = Object.assign({}, filtros, nuevo.filtros);
      corte = nuevo.corte && nuevo.corte.eje ? nuevo.corte : null;
      rehacer();
      // Al cambiar de corte (o de lado) se mira de frente a el, desde el lado que queda vacio: lo que
      // se corta queda al frente y lo de detras, detras. Es lo que hacia la vista de siempre.
      const clave = corte ? [corte.eje, corte.o, corte.enX, corte.haciaMas].join('|') : '';
      if (clave !== claveCorte) {
        const habia = claveCorte !== '';
        claveCorte = clave;
        if (corte) {
          const s = corte.haciaMas ? -1 : 1;
          irYEncuadrar(corte.enX ? new V3(s, 0, 0) : new V3(0, s, 0), 350);
        } else if (habia) {
          encuadrar(cajaVisible(), direccion());
        }
      }
    }

    function resumen() {
      const porTipo = {}, vertices = {};
      visibles.forEach((p) => { porTipo[p.tipo] = (porTipo[p.tipo] || 0) + 1; vertices[p.tipo] = (vertices[p.tipo] || 0) + p.pos.length / 3; });
      const c = cajaModelo.isEmpty() ? null : [cajaModelo.min.x, cajaModelo.min.y, cajaModelo.min.z, cajaModelo.max.x, cajaModelo.max.y, cajaModelo.max.z];
      const d = direccion();
      return {
        tema, piezas: piezas.length, visibles: visibles.map((p) => p.datos.id), porTipo, vertices, caja: c,
        fondo: scene.background ? scene.background.getHex() : null,
        colores: Object.fromEntries(Object.entries(mallas).map(([k, q]) => [k, q.malla.material.color.getHex()])),
        direccion: [d.x, d.y, d.z], objetivo: controls.target.toArray(), altoVisible: (camera.top - camera.bottom) / camera.zoom,
        suelo: !!suelo, marcoCorte: !!marcoCorte, cuadros, leyenda: cajaLeyenda ? cajaLeyenda.textContent : '',
        cajasPorPieza: Object.fromEntries(piezas.map((p) => [p.datos.id, [p.caja.min.x, p.caja.min.y, p.caja.min.z, p.caja.max.x, p.caja.max.y, p.caja.max.z]])),
      };
    }

    // ------------------------------------------------------------ arranque

    redimensionar();
    aplicar(estado);
    encuadrar(cajaVisible(), DIRECCION_ETABS);
    controls.update();
    bucle();

    return {
      aplicar, preset, elegirEn, resumen,
      /** Donde cae un punto del modelo en la vista (−1 a 1): para pulsar una pieza en las pruebas. */
      ndc(x, y, z) { camera.updateMatrixWorld(); const p = new V3(x, y, z).project(camera); return [p.x, p.y]; },
      /** Termina el viaje de la camara y dibuja: para las capturas y las pruebas. */
      asentar() { if (viaje) viaje.t0 = -1e9; for (let i = 0; i < 4; i++) { invalidar(); cuadro(); } },
    };
  }

  // ---------------------------------------------------------------- el cubo de vistas

  function crearCubo(THREE, canvas, mando) {
    const nulo = { dibujar() {} };
    if (!canvas) return nulo;
    const TAM = 118;
    const V3 = THREE.Vector3;
    let renderer;
    try {
      renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
    } catch (e) {
      canvas.hidden = true;
      return nulo;
    }
    renderer.setPixelRatio(window.devicePixelRatio || 1);
    renderer.setSize(TAM, TAM, false);
    const scene = new THREE.Scene();
    const camara = new THREE.OrthographicCamera(-1.32, 1.32, 1.32, -1.32, 0.1, 10);

    const textura = (t, color, px, fondo) => {
      const c = document.createElement('canvas');
      c.width = c.height = 128;
      const g = c.getContext && c.getContext('2d');
      if (g) {
        if (fondo) { g.fillStyle = fondo; g.fillRect(0, 0, 128, 128); }
        g.fillStyle = color;
        // La letra se achica hasta caber: «IZQUIERDA» no cabe al tamaño de «FRENTE»
        let tam = px;
        g.font = 'bold ' + tam + 'px Arial, sans-serif';
        while (tam > 12 && g.measureText && g.measureText(t).width > 116) { tam -= 1; g.font = 'bold ' + tam + 'px Arial, sans-serif'; }
        g.textAlign = 'center'; g.textBaseline = 'middle';
        g.fillText(t, 64, 66);
      }
      const tx = new THREE.CanvasTexture(c);
      tx.anisotropy = 4;
      return tx;
    };

    // Los nombres de las caras: los de los botones de CadLink (Frente XZ, Lado YZ, Planta XY)
    const CARAS = [
      { t: 'PLANTA', n: [0, 0, 1], arriba: [0, 1, 0], tono: 0xf2f4f7 },
      { t: 'ABAJO', n: [0, 0, -1], arriba: [0, -1, 0], tono: 0xb9bfc8 },
      { t: 'FRENTE', n: [0, -1, 0], arriba: [0, 0, 1], tono: 0xdde0e5 },
      { t: 'ATRÁS', n: [0, 1, 0], arriba: [0, 0, 1], tono: 0xd0d4da },
      { t: 'DERECHA', n: [1, 0, 0], arriba: [0, 0, 1], tono: 0xd5d9df },
      { t: 'IZQUIERDA', n: [-1, 0, 0], arriba: [0, 0, 1], tono: 0xe4e7eb },
    ];
    const caras = CARAS.map((c) => {
      const malla = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ color: c.tono, map: textura(c.t, '#4b5563', 30, '#ffffff') }));
      const n = new V3(...c.n);
      malla.position.copy(n).multiplyScalar(0.5);
      malla.up.set(...c.arriba);
      malla.lookAt(n);
      scene.add(malla);
      return malla;
    });
    scene.add(new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1.002, 1.002, 1.002)), new THREE.LineBasicMaterial({ color: 0x8a919c })));
    const anillo = new THREE.Mesh(new THREE.RingGeometry(0.92, 1.1, 64), new THREE.MeshBasicMaterial({ color: 0xb4bac3, transparent: true, opacity: 0.85, side: THREE.DoubleSide }));
    anillo.position.z = -0.5;
    scene.add(anillo);
    const letras = [['N', 0, 1], ['S', 0, -1], ['E', 1, 0], ['O', -1, 0]].map(([t, x, y]) => {
      const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: textura(t, '#4b5563', 86), transparent: true }));
      s.position.set(x * 1.01, y * 1.01, -0.5);
      s.scale.setScalar(0.34);
      s.userData.dir = new V3(x, y, 0);
      scene.add(s);
      return s;
    });
    const zona = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial({ color: 0x4a90e2, transparent: true, opacity: 0.55, depthWrite: false }));
    zona.visible = false;
    scene.add(zona);

    const rayo = new THREE.Raycaster(), puntero = new THREE.Vector2();
    const lanzar = (e) => {
      const r = canvas.getBoundingClientRect();
      puntero.set(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1);
      rayo.setFromCamera(puntero, camara);
    };
    /** Cara, arista o esquina bajo el puntero, como direccion de componentes −1, 0 o 1. */
    const zonaBajo = (e) => {
      lanzar(e);
      const hit = rayo.intersectObjects(caras, false)[0];
      if (!hit) return null;
      const p = hit.point, d = new V3();
      ['x', 'y', 'z'].forEach((k) => { d[k] = Math.abs(p[k]) >= 0.3 ? Math.sign(p[k]) : 0; });
      return d;
    };
    const resaltar = (d) => {
      zona.visible = !!d;
      if (d) {
        const tam = (v) => (v === 0 ? 0.6 : 0.2), medio = (v) => v * 0.4;
        const unaCara = Math.abs(d.x) + Math.abs(d.y) + Math.abs(d.z) === 1;
        zona.scale.set(unaCara && d.x ? 0.02 : tam(d.x), unaCara && d.y ? 0.02 : tam(d.y), unaCara && d.z ? 0.02 : tam(d.z));
        zona.position.set(unaCara ? d.x * 0.51 : medio(d.x) * 1.03, unaCara ? d.y * 0.51 : medio(d.y) * 1.03, unaCara ? d.z * 0.51 : medio(d.z) * 1.03);
      }
      dibujar();
    };

    let inicio = null;
    canvas.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      if (canvas.setPointerCapture) canvas.setPointerCapture(e.pointerId);
      inicio = { x: e.clientX, y: e.clientY, movio: false };
    });
    canvas.addEventListener('pointermove', (e) => {
      if (inicio) {
        const dx = e.clientX - inicio.x, dy = e.clientY - inicio.y;
        if (inicio.movio || Math.hypot(dx, dy) > 3) {
          inicio = { x: e.clientX, y: e.clientY, movio: true };
          zona.visible = false;
          // Arrastrar sobre el cubo gira la vista
          const a = new V3(0, 0, 1).applyQuaternion(mando.camara().quaternion);
          const s = new THREE.Spherical().setFromCartesianCoords(a.x, a.z, a.y);
          s.theta -= dx * 0.012;
          s.phi = Math.max(0.01, Math.min(Math.PI - 0.01, s.phi - dy * 0.012));
          const v = new V3().setFromSpherical(s);
          mando.girar(new V3(v.x, v.z, v.y));
        }
        return;
      }
      resaltar(zonaBajo(e));
    });
    canvas.addEventListener('pointerup', (e) => {
      const fue = inicio;
      inicio = null;
      if (!fue || fue.movio) return;
      lanzar(e);
      const letra = rayo.intersectObjects(letras, false)[0];
      if (letra) {
        // Una letra de la brujula: gira hacia ese lado y conserva la inclinacion
        const actual = new V3(0, 0, 1).applyQuaternion(mando.camara().quaternion);
        const d = letra.object.userData.dir.clone().multiplyScalar(Math.hypot(actual.x, actual.y) || 0.7);
        mando.ir(new V3(d.x, d.y, actual.z));
        return;
      }
      const d = zonaBajo(e);
      if (d) mando.ir(d);
    });
    canvas.addEventListener('pointerleave', () => { if (!inicio) resaltar(null); });

    function dibujar() {
      camara.quaternion.copy(mando.camara().quaternion);
      camara.position.set(0, 0, 4).applyQuaternion(camara.quaternion);
      renderer.render(scene, camara);
    }
    return { dibujar };
  }

  // ---------------------------------------------------------------- arranque de la pagina

  function mostrarAviso(t) {
    const a = document.getElementById('aviso');
    if (a) { a.textContent = t; a.hidden = false; }
  }

  async function arrancar() {
    try {
      const motor = await cargarMotor();
      const escena = JSON.parse(texto('escena') || '{}');
      const estado = JSON.parse(texto('estado') || '{}');
      window.vista = crearVista(motor.THREE, motor.OrbitControls, escena, estado);
      avisarACadLink({ tipo: 'lista' });
      return window.vista;
    } catch (e) {
      const m = String((e && e.message) || e);
      mostrarAviso('No se pudo abrir la vista 3D (' + m + '). CadLink vuelve a la vista de siempre.');
      avisarACadLink({ tipo: 'sinWebGL', mensaje: m });
      throw e;
    }
  }

  window.Vista3D = { urlsDelMotor, enElCorte, crearVista, PALETAS };
  window.Vista3D.listo = arrancar();
  // El error ya se mostro y se aviso: que no quede como promesa rechazada sin atender
  window.Vista3D.listo.catch(() => {});
})();
