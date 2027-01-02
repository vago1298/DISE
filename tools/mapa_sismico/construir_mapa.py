#!/usr/bin/env python3
"""Arma el recurso del mapa de México con las zonas sísmicas que CadLink pinta en la vista de la hoja de
espectro de «1. ANALISIS SISMICO DINAMICO.xlsm» (client/src/CadLink.Memorias/Sismo/mapa-zonas-sismicas.json).

    python3 tools/mapa_sismico/construir_mapa.py ESTADOS.geojson FIGURA SALIDA.json

FIGURA es el PDF del MDOC («MEMORIAS-DE-CALCULO/MDOC CFE 2015.pdf»: se toma de ahi la imagen de la figura 1.2, la
unica de 823 × 496 px) o esa imagen ya sacada, en PNG.

Escrito desde cero para CadLink. Solo la biblioteca estándar de Python.

DE DÓNDE SALEN LOS DATOS
  * Los estados: Natural Earth, «Admin 1 – States, Provinces», escala 1:10 m
    (ne_10m_admin_1_states_provinces.geojson del repositorio nvkelso/natural-earth-vector, commit
    ca96624a56bd078437bca8184e78163e5039ad19). Dominio público («Made with Natural Earth»). Se toman los 32 de
    México (adm0_a3 = MEX); el Arrecife Alacranes, que Natural Earth trae aparte (MX-X01~), va con Yucatán.
  * Las zonas A, B, C y D: la figura 1.2 «Regionalización sísmica de la República Mexicana» del MDOC CFE 2015
    (Capítulo C.1.3 Diseño por sismo, inciso 3.1.3.5, página 25 del PDF), la imagen de 823 × 496 px que trae el
    PDF. No hay datos abiertos de esas zonas que se puedan bajar (la capa «Regionalización sísmica (CFE, 2015)»
    del Atlas Nacional de Riesgos de CENAPRED no respondió), así que se DIGITALIZAN de la figura:
      1. La figura está en coordenadas geográficas sin proyectar (un grado de longitud mide lo mismo que uno de
         latitud). Su posición se ajustó a los estados de Natural Earth maximizando la coincidencia de las dos
         siluetas del país (IoU 0.974): x = 26.938·lon + 3156.54, y = 884.34 − 26.930·lat (en píxeles).
      2. Cada píxel se clasifica por su color (los cuatro de la figura: A verde, B amarillo, C naranja, D rojo).
         Las rayas negras (límites de estado), las letras y el mar toman la zona del píxel clasificado más
         cercano, hasta 12 px (unos 45 km); más lejos (las islas del Pacífico, que la figura no pinta) no hay zona.
      3. Se trazan los contornos de «zona B o mayor», «C o mayor» y «D», se simplifican (Douglas-Peucker,
         1.2 px) y se pasan a grados. La página los pinta uno sobre otro, recortados al contorno de los estados.
    Son, por eso, ZONAS APROXIMADAS, DE REFERENCIA (la figura es de baja resolución: 1 px ≈ 4 km). La zona que
    vale es la de la tabla 1.3 del MDOC con la a0r de PRODISIS del sitio, y es la que se escribe en la hoja.

FORMATO (JSON; las coordenadas en centésimas de grado, enteros, «x0,y0,x1,y1,…»)
  {"fuente": …, "marco": [lonMin, latMin, lonMax, latMax],
   "estados": [{"c": "OAX", "n": "Oaxaca", "z": {"C": 0.31, "D": 0.69}, "p": [[anillo, …], …]}, …],
   "zonas": {"B": [anillo, …], "C": […], "D": […]},   (regiones «zona ≥ B», «≥ C», «≥ D», par-impar)
   "cubre": [anillo, …]}                                (donde la figura da zona: «zona ≥ A»)
"""
import json
import math
import re
import struct
import sys
import zlib
from collections import deque

AX, BX, AY, BY = 26.938046535253772, 3156.5360859243347, 26.92958336338446, 884.3359918647241
COLORES = {'A': (179, 255, 64), 'B': (255, 255, 64), 'C': (255, 140, 64), 'D': (255, 64, 64)}
ORDEN = 'ABCD'
DISTANCIA_MAX = 12
TOL_PX = 1.2
TOL_ESTADO = 0.01           # grados
AREA_MIN = 0.004            # grados²: islas más chicas no van (unos 45 km²)
CLAVES = {'MX-AGU': 'AGS', 'MX-BCN': 'BC', 'MX-BCS': 'BCS', 'MX-CAM': 'CAMP', 'MX-CHP': 'CHIS', 'MX-CHH': 'CHIH',
          'MX-COA': 'COAH', 'MX-COL': 'COL', 'MX-DIF': 'CDMX', 'MX-DUR': 'DGO', 'MX-GUA': 'GTO', 'MX-GRO': 'GRO',
          'MX-HID': 'HGO', 'MX-JAL': 'JAL', 'MX-MEX': 'MEX', 'MX-MIC': 'MICH', 'MX-MOR': 'MOR', 'MX-NAY': 'NAY',
          'MX-NLE': 'NL', 'MX-OAX': 'OAX', 'MX-PUE': 'PUE', 'MX-QUE': 'QRO', 'MX-ROO': 'QROO', 'MX-SLP': 'SLP',
          'MX-SIN': 'SIN', 'MX-SON': 'SON', 'MX-TAB': 'TAB', 'MX-TAM': 'TAMPS', 'MX-TLA': 'TLAX', 'MX-VER': 'VER',
          'MX-YUC': 'YUC', 'MX-ZAC': 'ZAC'}
NOMBRES = {'MX-DIF': 'Ciudad de México', 'MX-MEX': 'Estado de México', 'MX-COA': 'Coahuila',
           'MX-VER': 'Veracruz', 'MX-MIC': 'Michoacán'}


def leer_png(ruta):
    d = open(ruta, 'rb').read()
    i, idat = 8, b''
    while i < len(d):
        n, = struct.unpack('>I', d[i:i + 4])
        t, c = d[i + 4:i + 8], d[i + 8:i + 8 + n]
        i += 12 + n
        if t == b'IHDR':
            w, h, _, ct = struct.unpack('>IIBB', c[:10])
        elif t == b'IDAT':
            idat += c
    raw = zlib.decompress(idat)
    bpp = 3 if ct == 2 else 4
    st = w * bpp
    out, prev, p = bytearray(), bytearray(st), 0
    for _ in range(h):
        f = raw[p]
        ln = bytearray(raw[p + 1:p + 1 + st])
        p += 1 + st
        for x in range(st):
            a = ln[x - bpp] if x >= bpp else 0
            b = prev[x]
            c = prev[x - bpp] if x >= bpp else 0
            if f == 1:
                ln[x] = (ln[x] + a) & 255
            elif f == 2:
                ln[x] = (ln[x] + b) & 255
            elif f == 3:
                ln[x] = (ln[x] + (a + b) // 2) & 255
            elif f == 4:
                pp = a + b - c
                pa, pb, pc = abs(pp - a), abs(pp - b), abs(pp - c)
                ln[x] = (ln[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        out += bytes(ln) if bpp == 3 else b''.join(bytes(ln[k:k + 3]) for k in range(0, st, 4))
        prev = ln
    return w, h, bytes(out)


def figura_del_pdf(ruta):
    """La imagen de la figura 1.2 dentro del PDF del MDOC: RGB de 8 bits, 823 × 496, FlateDecode (con sus flujos de objetos)."""
    d = open(ruta, 'rb').read()
    objs = {}
    for m in re.finditer(rb'(\d+)\s+0\s+obj\b', d):
        fin = d.find(b'endobj', m.end())
        objs.setdefault(int(m.group(1)), d[m.end():fin])

    def flujo(c):
        k = c.find(b'stream')
        s = k + 6
        s += 2 if c[s:s + 2] == b'\r\n' else 1
        return zlib.decompressobj().decompress(c[s:c.rfind(b'endstream')])

    for c in list(objs.values()):
        if b'/ObjStm' in c[:400]:
            s = flujo(c)
            n = int(re.search(rb'/N (\d+)', c).group(1))
            primero = int(re.search(rb'/First (\d+)', c).group(1))
            h = s[:primero].split()
            for i in range(n):
                fin = int(h[2 * i + 3]) if i + 1 < n else len(s) - primero
                objs.setdefault(int(h[2 * i]), s[primero + int(h[2 * i + 1]):primero + fin])
    for c in objs.values():
        dic = c[:c.find(b'stream')] if b'stream' in c else b''
        if re.search(rb'/Subtype\s*/Image', dic) and re.search(rb'/Width 823\b', dic) and re.search(rb'/Height 496\b', dic):
            return 823, 496, flujo(c)
    raise SystemExit('No se encontro la figura 1.2 (823 x 496) en ' + ruta)


def dp(pts, tol):
    if len(pts) < 3:
        return pts
    keep = [False] * len(pts)
    keep[0] = keep[-1] = True
    pila = [(0, len(pts) - 1)]
    while pila:
        a, b = pila.pop()
        ax, ay = pts[a]
        bx, by = pts[b]
        dx, dy = bx - ax, by - ay
        L = math.hypot(dx, dy)
        mi, md = -1, tol
        for i in range(a + 1, b):
            x, y = pts[i]
            d = abs(dy * (x - ax) - dx * (y - ay)) / L if L > 0 else math.hypot(x - ax, y - ay)
            if d > md:
                md, mi = d, i
        if mi >= 0:
            keep[mi] = True
            pila += [(a, mi), (mi, b)]
    return [p for p, k in zip(pts, keep) if k]


def dp_cerrado(anillo, tol):
    """Douglas-Peucker de un anillo cerrado (sin repetir el primero): se parte en el punto más lejano del primero."""
    if len(anillo) < 4:
        return anillo
    x0, y0 = anillo[0]
    k = max(range(len(anillo)), key=lambda i: (anillo[i][0] - x0) ** 2 + (anillo[i][1] - y0) ** 2)
    a = dp(anillo[:k + 1], tol)
    b = dp(anillo[k:] + [anillo[0]], tol)
    return a[:-1] + b[:-1]


def area(anillo):
    s = 0.0
    for i in range(len(anillo)):
        x1, y1 = anillo[i]
        x2, y2 = anillo[(i + 1) % len(anillo)]
        s += x1 * y2 - x2 * y1
    return s / 2


def clasificar(w, h, rgb):
    zona = [-1] * (w * h)
    for i in range(w * h):
        r, g, b = rgb[3 * i:3 * i + 3]
        mejor, dmin = -1, 40 ** 2
        for k, z in enumerate(ORDEN):
            cr, cg, cb = COLORES[z]
            d = (r - cr) ** 2 + (g - cg) ** 2 + (b - cb) ** 2
            if d < dmin:
                mejor, dmin = k, d
        zona[i] = mejor
    # lo no clasificado toma la zona del clasificado más cercano (BFS), hasta DISTANCIA_MAX
    dist = [0 if z >= 0 else -1 for z in zona]
    cola = deque(i for i in range(w * h) if zona[i] >= 0)
    while cola:
        i = cola.popleft()
        if dist[i] >= DISTANCIA_MAX:
            continue
        x, y = i % w, i // w
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h:
                j = ny * w + nx
                if dist[j] < 0:
                    dist[j] = dist[i] + 1
                    zona[j] = zona[i]
                    cola.append(j)
    return zona


def contornos(w, h, dentro):
    """Anillos (esquinas de píxel) del conjunto de píxeles «dentro(x, y)», con el borde a la derecha."""
    sig = {}
    for y in range(h):
        for x in range(w):
            if not dentro(x, y):
                continue
            # lados del píxel que dan afuera, en sentido horario en la imagen (y hacia abajo)
            if y == 0 or not dentro(x, y - 1):
                sig.setdefault((x, y), []).append((x + 1, y))
            if x == w - 1 or not dentro(x + 1, y):
                sig.setdefault((x + 1, y), []).append((x + 1, y + 1))
            if y == h - 1 or not dentro(x, y + 1):
                sig.setdefault((x + 1, y + 1), []).append((x, y + 1))
            if x == 0 or not dentro(x - 1, y):
                sig.setdefault((x, y + 1), []).append((x, y))
    anillos = []
    while sig:
        ini = next(iter(sig))
        anillo, p, dir_prev = [ini], ini, None
        while True:
            opciones = sig[p]
            if len(opciones) > 1 and dir_prev is not None:
                # en un punto de silla se dobla a la derecha (los dos píxeles en diagonal quedan separados)
                def giro(q):
                    dx, dy = q[0] - p[0], q[1] - p[1]
                    return (dir_prev[0] * dy - dir_prev[1] * dx)
                opciones.sort(key=giro, reverse=True)
            q = opciones.pop(0)
            if not opciones:
                del sig[p]
            dir_prev = (q[0] - p[0], q[1] - p[1])
            p = q
            if p == ini:
                break
            anillo.append(p)
        # se quitan los puntos en medio de un tramo recto
        limpio = []
        n = len(anillo)
        for i in range(n):
            a, b, c = anillo[i - 1], anillo[i], anillo[(i + 1) % n]
            if (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0]) != 0:
                limpio.append(b)
        anillos.append(limpio)
    return anillos


def a_grados(x, y):
    return ((x - BX) / AX, (BY - y) / AY)


def codificar(anillo):
    plano = []
    for lon, lat in anillo:
        plano += [int(round(lon * 100)), int(round(lat * 100))]
    return plano


def raster(anillos, w, h):
    """Píxeles (x, y) con el centro dentro de los anillos (en píxeles), regla par-impar."""
    aristas = []
    for r in anillos:
        for i in range(len(r)):
            (x1, y1), (x2, y2) = r[i], r[(i + 1) % len(r)]
            if y1 != y2:
                aristas.append((x1, y1, x2, y2))
    out = []
    for y in range(h):
        yc = y + 0.5
        xs = sorted(x1 + (yc - y1) * (x2 - x1) / (y2 - y1) for x1, y1, x2, y2 in aristas if (y1 <= yc) != (y2 <= yc))
        for i in range(0, len(xs) - 1, 2):
            for x in range(max(0, math.ceil(xs[i] - 0.5)), min(w - 1, math.floor(xs[i + 1] - 0.5)) + 1):
                out.append((x, y))
    return out


def main():
    geo, figura, salida = sys.argv[1:4]
    w, h, rgb = figura_del_pdf(figura) if figura.lower().endswith('.pdf') else leer_png(figura)
    zona = clasificar(w, h, rgb)

    regiones = {}
    for k, z in enumerate(ORDEN):
        anillos = contornos(w, h, lambda x, y, k=k: zona[y * w + x] >= k)
        simples = [dp_cerrado(r, TOL_PX) for r in anillos]
        simples = [r for r in simples if len(r) >= 3 and abs(area(r)) >= 4]
        regiones[z] = [codificar([a_grados(x, y) for x, y in r]) for r in simples]

    datos = json.load(open(geo, encoding='utf-8'))
    estados = {}
    for f in datos['features']:
        p = f['properties']
        if p.get('adm0_a3') != 'MEX':
            continue
        iso = p['iso_3166_2']
        if iso == 'MX-X01~':
            iso = 'MX-YUC'
        g = f['geometry']
        polys = g['coordinates'] if g['type'] == 'MultiPolygon' else [g['coordinates']]
        e = estados.setdefault(iso, {'c': CLAVES[iso], 'n': NOMBRES.get(iso, p.get('name_es') or p['name']), 'polys': []})
        e['polys'] += polys

    lista = []
    for iso in sorted(estados, key=lambda k: estados[k]['n']):
        e = estados[iso]
        p_out, cuenta = [], [0] * 4
        for poly in e['polys']:
            anillos = [dp_cerrado(r[:-1] if r[0] == r[-1] else r, TOL_ESTADO) for r in poly]
            if abs(area(anillos[0])) < AREA_MIN:
                continue
            anillos = [anillos[0]] + [r for r in anillos[1:] if abs(area(r)) >= AREA_MIN]
            p_out.append([codificar(r) for r in anillos])
            px = [[(AX * lon + BX, BY - AY * lat) for lon, lat in r] for r in poly]
            for x, y in raster(px, w, h):
                if zona[y * w + x] >= 0:
                    cuenta[zona[y * w + x]] += 1
        total = sum(cuenta)
        z = {ORDEN[k]: round(c / total, 3) for k, c in enumerate(cuenta) if total and c / total >= 0.005}
        lista.append({'c': e['c'], 'n': e['n'], 'z': z, 'p': p_out})

    todos = [(lon, lat) for e in estados.values() for poly in e['polys'] for r in poly for lon, lat in r]
    marco = [math.floor(min(p[0] for p in todos) * 10) / 10, math.floor(min(p[1] for p in todos) * 10) / 10,
             math.ceil(max(p[0] for p in todos) * 10) / 10, math.ceil(max(p[1] for p in todos) * 10) / 10]
    salida_json = {
        'fuente': {
            'estados': 'Natural Earth, Admin 1 – States, Provinces 1:10m (dominio público, naturalearthdata.com)',
            'zonas': 'Digitalizadas de la figura 1.2 «Regionalización sísmica de la República Mexicana» del MDOC CFE '
                     '2015 (Diseño por sismo, 3.1.3.5); zonas aproximadas, de referencia',
            'tabla': 'MDOC CFE 2015, tabla 1.3: D a0r ≥ 200; C 100 ≤ a0r < 200; B 50 ≤ a0r < 100; A a0r < 50 (cm/s²)'},
        'marco': marco,
        'estados': lista,
        'zonas': {z: regiones[z] for z in 'BCD'},
        'cubre': regiones['A'],
    }
    with open(salida, 'w', encoding='utf-8') as f:
        json.dump(salida_json, f, ensure_ascii=False, separators=(',', ':'))
    print(salida, len(json.dumps(salida_json, ensure_ascii=False, separators=(',', ':')).encode('utf-8')), 'bytes;',
          sum(len(r) // 2 for e in lista for p in e['p'] for r in p), 'puntos de estados;',
          {z: sum(len(r) // 2 for r in regiones[z]) for z in ORDEN}, 'puntos de zonas')


if __name__ == '__main__':
    main()
