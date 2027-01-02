"""Diagramas de presiones como primitivas vectoriales independientes del dispositivo.

Las primitivas se dibujan en un lienzo de ANCHO × ALTO unidades (y hacia abajo) y se
convierten a Tk Canvas (GUI), SVG (reporte HTML) o PDF.
Primitivas:
  ('linea', x1, y1, x2, y2, color, grosor)
  ('poligono', [(x, y), ...], relleno, contorno)
  ('flecha', x1, y1, x2, y2, color)          punta en (x2, y2)
  ('texto', x, y, texto, tamaño, color, ancla)  ancla: 'c', 'w', 'e'
"""
import math

from ..unidades import Unidades

ANCHO, ALTO = 1000, 560
AZUL, ROJO, GRIS, NEGRO = "#1f6feb", "#d1242f", "#8c959f", "#24292f"


def _col(p):
    return ROJO if p < 0 else AZUL


def _u(resultado=None):
    return getattr(resultado, "unidades", None) or Unidades.de_dict()


def _flechas_normales(prims, x1, y1, x2, y2, p, escala, n_flechas=4, lado=1, u=None):
    """Flechas perpendiculares al segmento; p > 0 empuja hacia la superficie."""
    dx, dy = x2 - x1, y2 - y1
    L = math.hypot(dx, dy) or 1
    nx, ny = dy / L * lado, -dx / L * lado          # normal exterior (contorno en sentido horario, y hacia abajo)
    largo = max(12, abs(p) * escala)
    for k in range(n_flechas):
        t = (k + 0.5) / n_flechas
        px, py = x1 + dx * t, y1 + dy * t
        ox, oy = px + nx * largo, py + ny * largo
        if p >= 0:
            prims.append(("flecha", ox, oy, px, py, _col(p)))
        else:
            prims.append(("flecha", px, py, ox, oy, _col(p)))
    xm, ym = (x1 + x2) / 2 + nx * (largo + 16), (y1 + y2) / 2 + ny * (largo + 16)
    prims.append(("texto", xm, ym, (u or Unidades.de_dict()).numero("P", p), 11, _col(p), "c"))


def _cota_zona(prims, xa, xb, y, u0, u1, texto=None, color=NEGRO, alterna=None):
    """Cota horizontal de una zona: extremos con marcas, longitud y rango «u0 – u1 m» desde barlovento.
    Si el texto no cabe, se escalona arriba/abajo (alterna = [contador])."""
    if xb - xa < 2:
        return
    prims.append(("linea", xa, y, xb, y, color, 1))
    for x in (xa, xb):
        prims.append(("linea", x, y - 5, x, y + 5, color, 1))
    t = texto or f"{u1 - u0:.2f} m"
    cabe = len(t) * 5.6 < xb - xa
    if cabe or alterna is None:
        prims.append(("texto", (xa + xb) / 2, y - 8, t, 10, color, "c"))
    else:
        alterna[0] += 1
        dy = -8 if alterna[0] % 2 else 11
        prims.append(("texto", (xa + xb) / 2, y + dy, t, 10, color, "c"))
    if xb - xa > 70 and cabe:
        prims.append(("texto", (xa + xb) / 2, y + 10, f"{u0:.2f} – {u1:.2f} m", 9, GRIS, "c"))


def _viento(prims, x, y, izquierda=True):
    s = 1 if izquierda else -1
    for k in range(3):
        yy = y + k * 18
        prims.append(("flecha", x - s * 60, yy, x, yy, GRIS))
    prims.append(("texto", x - s * 30, y - 16, "Viento", 12, GRIS, "c"))


def edificio(dib, th, u):
    prims = []
    d = dib["dirs"][th]
    normal = th in (0, 180)
    ha, hc = dib["ha"], dib["hc"]
    largo_dib = dib["ancho"] if normal else dib["largo"]
    escala_geo = min(600 / largo_dib, 260 / max(hc, 1))
    x0, yb = 220, 300 + hc * escala_geo / 2
    vals = [abs(v) for v in (d["MB"], d["MS"]) if v is not None] + [abs(v) for z in d["techo"] for v in z[3:5]]
    esc = 70 / max(max(vals), 1)
    X = lambda u: x0 + u * escala_geo
    Y = lambda z: yb - z * escala_geo
    prims.append(("linea", x0 - 120, yb, X(largo_dib) + 120, yb, NEGRO, 2))
    # perfil
    if normal:
        a = dib["ancho"]
        if dib["techo"] == "dos_aguas" or dib["techo"] == "cuatro_aguas":
            perfil = [(0, ha), (a / 2, hc), (a, ha)]
        elif dib["techo"] == "un_agua":
            perfil = [(0, ha), (a, hc)] if dib.get("lado_alto", "x1") == "x1" else [(0, hc), (a, ha)]
        else:
            perfil = [(0, ha), (a, ha)]
        if th == 180:
            perfil = [(a - u, z) for u, z in reversed(perfil)]
    else:
        hm = (ha + hc) / 2
        perfil = [(0, hm), (largo_dib, hm)]
    forma_a = bool(dib.get("forma_a"))
    z_base = ha if forma_a else 0.0          # cabaña tipo A: la envolvente arranca en el piso elevado
    puntos = [(X(0), Y(z_base))] + [(X(u), Y(z)) for u, z in perfil] + [(X(largo_dib), Y(z_base))]
    prims.append(("poligono", puntos, "#eef2f7", NEGRO))
    if forma_a and ha > 0:
        # piso y pilotes
        prims.append(("linea", X(0) - 6, Y(ha), X(largo_dib) + 6, Y(ha), "#8a6236", 4))
        npil = 3 if normal else max(2, len(dib.get("ejes_y") or [0, 1]))
        for i in range(npil):
            xp = X(largo_dib * i / (npil - 1))
            prims.append(("linea", xp, Y(0), xp, Y(ha), "#8d6e63", 4))
        prims.append(("texto", X(largo_dib) + 10, Y(ha / 2), f"pilotes, piso a {ha:.2f} m", 10, GRIS, "w"))
    # muros (la cabaña tipo A no tiene muros en los costados: sólo testeros, que se ven con θ = 90°)
    if not (forma_a and normal):
        for xa, za, xb, zb, pv in ((X(0), Y(z_base), X(0), Y(perfil[0][1]), d["MB"]),
                                   (X(largo_dib), Y(perfil[-1][1]), X(largo_dib), Y(z_base), d["MS"])):
            if pv is None:                       # testero abierto: sin superficie
                prims.append(("texto", xa + (-8 if xa == X(0) else 8), (za + zb) / 2, "abierto", 10, GRIS,
                              "e" if xa == X(0) else "w"))
                continue
            _flechas_normales(prims, xa, za, xb, zb, pv, esc, 4, lado=1, u=u)
    # cubierta: zonas sobre el perfil
    for nombre, u0, u1, p1, p2 in d["techo"]:
        if u0 is None:
            continue
        for (ua, za), (ub, zb) in zip(perfil, perfil[1:]):
            lo, hi = max(u0, ua), min(u1, ub)
            if hi - lo > 1e-6:
                zf = lambda u: za + (zb - za) * (u - ua) / (ub - ua)
                _flechas_normales(prims, X(lo), Y(zf(lo)), X(hi), Y(zf(hi)), p1, esc,
                                  max(1, int((hi - lo) * escala_geo / 45)), lado=1, u=u)
    # longitud de cada zona de presión (horizontal, desde la arista de barlovento)
    yc = yb + 30
    prims.append(("texto", X(0) - 12, yc, "Cubierta:", 10, NEGRO, "e"))
    alt = [0]
    for nombre, u0, u1, p1, p2 in d["techo"]:
        if u0 is None:
            continue
        _cota_zona(prims, X(u0), X(u1), yc, u0, u1, f"{u1 - u0:.2f} m · {u.numero('P', p1)}", _col(p1), alt)
    ml = d.get("ML") or []
    if forma_a and not normal:
        ml = []                                  # cabaña tipo A: no hay muros en los costados
    if ml:
        yl = yb + 72
        prims.append(("texto", X(0) - 12, yl, "Testeros:" if forma_a else "Muros laterales:", 10, NEGRO, "e"))
        alt = [0]
        for a_, b_, p in ml:
            _cota_zona(prims, X(a_), X(b_), yl, a_, b_, f"{b_ - a_:.2f} m · {u.numero('P', p)}", _col(p), alt)
    # alturas de los muros de barlovento y sotavento
    for xm, zt_, s in (() if forma_a and normal else ((X(0), perfil[0][1], 1), (X(largo_dib), perfil[-1][1], -1))):
        xx = xm + s * 10                               # dentro de la nave, junto al muro
        prims.append(("linea", xx, Y(0), xx, Y(zt_), GRIS, 1))
        for zz in (0, zt_):
            prims.append(("linea", xx - 4, Y(zz), xx + 4, Y(zz), GRIS, 1))
        prims.append(("texto", xx + s * 5, Y(zt_ / 2), f"h = {zt_:.2f} m", 10, NEGRO, "w" if s > 0 else "e"))
    _viento(prims, x0 - 100, Y(ha / 2) - 18)
    prims.append(("texto", ANCHO / 2, 30, f"θ = {th}°  –  presiones de diseño ({u.P}), techo caso 1, Cpi = {d['cpi']:+.2f}",
                  14, NEGRO, "c"))
    prims.append(("texto", ANCHO / 2, 535, "Azul: empuje (hacia la superficie)   Rojo: succión", 11, GRIS, "c"))
    return prims


def arco(dib, th, u):
    prims = []
    d = dib["dirs"][th]
    D, h, rc = dib["d"], dib["h"], dib["rc"]
    largo_dib = D if th in (0, 180) else dib["b"]
    esc_geo = min(600 / largo_dib, 260 / (h + rc))
    x0, yb = 220, 300 + (h + rc) * esc_geo / 2
    X = lambda u: x0 + u * esc_geo
    Y = lambda z: yb - z * esc_geo
    R = ((D / 2) ** 2 + rc ** 2) / (2 * rc)
    zc = h + rc - R

    def z(u):
        return zc + math.sqrt(max(R * R - (u - D / 2) ** 2, 0)) if th in (0, 180) else h + rc / 2

    n = 40
    pts = [(X(0), Y(0))] + [(X(largo_dib * k / n), Y(z(largo_dib * k / n))) for k in range(n + 1)] + [(X(largo_dib), Y(0))]
    prims.append(("linea", x0 - 120, yb, X(largo_dib) + 120, yb, NEGRO, 2))
    prims.append(("poligono", pts, "#eef2f7", NEGRO))
    vals = [abs(v) for zz in d["techo"] for v in zz[3:5]] + [1]
    esc = 70 / max(vals)
    for nombre, u0, u1, p1, p2 in d["techo"]:
        m = max(2, int((u1 - u0) / largo_dib * 12))
        for k in range(m):
            ua, ub = u0 + (u1 - u0) * k / m, u0 + (u1 - u0) * (k + 1) / m
            _flechas_normales(prims, X(ua), Y(z(ua)), X(ub), Y(z(ub)), p1, esc, 1, lado=1, u=u)
        prims.append(("texto", X((u0 + u1) / 2), Y(0) + 18, nombre.split(" (")[0], 11, GRIS, "c"))
        _cota_zona(prims, X(u0), X(u1), Y(0) + 48, u0, u1, f"{u1 - u0:.2f} m · {u.numero('P', p1)}", _col(p1), [0])
    _viento(prims, x0 - 100, Y(max(h, rc) / 2) - 18)
    prims.append(("texto", ANCHO / 2, 30, f"θ = {th}° – presiones de diseño en la cubierta ({u.P}), caso 1", 14, NEGRO, "c"))
    return prims


def dinamico(dib, th, u):
    prims = []
    F = dib["dirs"][th]["F"]
    z = [zz for zz, _ in F]
    H = max(z) or 1
    esc_z = 420 / H
    x0, yb = 420, 490
    prims.append(("linea", 200, yb, 800, yb, NEGRO, 2))
    prims.append(("poligono", [(x0, yb), (x0, yb - H * esc_z), (x0 + 120, yb - H * esc_z), (x0 + 120, yb)], "#eef2f7", NEGRO))
    fmax = max(abs(f) for _, f in F) or 1
    paso = max(1, len(F) // 20)
    for i, (zz, f) in enumerate(F):
        if i % paso and i != len(F) - 1:
            continue
        L = 180 * abs(f) / fmax
        prims.append(("flecha", x0 - L, yb - zz * esc_z, x0, yb - zz * esc_z, AZUL))
        prims.append(("texto", x0 - L - 8, yb - zz * esc_z, u.texto("F", f), 9, AZUL, "e"))
    prims.append(("texto", ANCHO / 2, 30, f"θ = {th}° – fuerzas netas por nivel (FRR = {dib['dirs'][th]['FRR']:.3f})",
                  14, NEGRO, "c"))
    return prims


def silo(dib, th=0, u=None):
    prims = []
    cx, cy, R = 500, 290, 150
    prims.append(("poligono", [(cx + R * math.cos(math.radians(a)), cy + R * math.sin(math.radians(a))) for a in range(0, 360, 5)],
                  "#eef2f7", NEGRO))
    for beta, c in dib["cpe"]:
        a = math.radians(180 - beta)
        r = R + c * 80
        prims.append(("linea", cx + R * math.cos(a), cy - R * math.sin(a), cx + r * math.cos(a), cy - r * math.sin(a),
                      _col(-c if c < 0 else c), 2))
    _viento(prims, cx - R - 90, cy - 18)
    prims.append(("texto", ANCHO / 2, 30, "Distribución de Cpe alrededor del silo (rojo: succión, azul: empuje)", 14, NEGRO, "c"))
    return prims


def _titulo(prims, t):
    prims.append(("texto", ANCHO / 2, 30, t, 14, NEGRO, "c"))
    prims.append(("texto", ANCHO / 2, 540, "Azul: empuje (hacia la superficie)   Rojo: succión", 11, GRIS, "c"))


def _rect(prims, x0, y0, x1, y1, relleno, contorno=NEGRO):
    prims.append(("poligono", [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], relleno, contorno))


def _tinte(p, pmax):
    """Color de relleno proporcional a la presión (azul empuje, rojo succión)."""
    t = min(abs(p) / pmax, 1.0) if pmax else 0.0
    if p >= 0:
        r, g, b = 235 - 160 * t, 242 - 110 * t, 255
    else:
        r, g, b = 255, 235 - 160 * t, 235 - 170 * t
    return f"#{int(r):02x}{int(g):02x}{int(b):02x}"


def aislado(dib, th, u):
    """Techo aislado: corte con la presión neta de cada zona y planta con las zonas KL (Tabla 3.15)."""
    prims = []
    z = dib["dirs"][th]
    d = dib["d"] if th in (0, 180) else dib["b"]
    b = dib["b"] if th in (0, 180) else dib["d"]
    g = math.radians(dib["gamma"]) if th in (0, 180) else 0.0
    esc = min(380 / d, 160 / max(dib["h"] + d * math.tan(g) / 2, 1))
    x0, yb = 80, 300
    X = lambda t: x0 + t * d * esc
    tipo = dib["techo"]
    if tipo == "un_agua":
        # Fig 3.12(a): con θ = 0° el viento llega por el borde alto; con θ = 180° por el bajo
        zf = lambda t: dib["h"] + (t - 0.5) * d * math.tan(g) * (-1 if th != 180 else 1)
    elif tipo == "dos_aguas":
        zf = lambda t: dib["h"] + (0.5 - abs(t - 0.5)) * d * math.tan(g) - d * math.tan(g) / 4
    else:
        zf = lambda t: dib["h"] - (0.5 - abs(t - 0.5)) * d * math.tan(g) + d * math.tan(g) / 4
    Y = lambda zz: yb - zz * esc
    prims.append(("linea", x0 - 40, yb, X(1) + 40, yb, NEGRO, 2))
    for t in (0.04, 0.96):
        prims.append(("linea", X(t), yb, X(t), Y(zf(t)), NEGRO, 3))
    pts = [(X(k / 20), Y(zf(k / 20))) for k in range(21)]
    for a, c in zip(pts, pts[1:]):
        prims.append(("linea", a[0], a[1], c[0], c[1], NEGRO, 3))
    vals = [abs(v) for zz in z["zonas"] for v in zz[2:4]] + [1]
    escp = 60 / max(vals)
    for t0, t1, p1, p2 in z["zonas"]:
        n = max(1, int((t1 - t0) * 8))
        for k in range(n):
            ta, tb = t0 + (t1 - t0) * k / n, t0 + (t1 - t0) * (k + 1) / n
            # pn positiva hacia abajo (empuja la cara superior): flecha desde arriba
            _flechas_normales(prims, X(ta), Y(zf(ta)), X(tb), Y(zf(tb)), p1, escp, 1, lado=1, u=u)
        prims.append(("texto", X((t0 + t1) / 2), yb + 18, f"{t0 * d:.1f}–{t1 * d:.1f} m ({(t1 - t0) * d:.2f} m)", 10, GRIS, "c"))
    _viento(prims, x0 - 20, Y(dib["h"]) - 18)
    # planta con zonas KL
    px0, py0 = 600, 120
    e2 = min(330 / max(d, b), 330 / max(d, b))
    W_, H_ = d * e2, b * e2
    _rect(prims, px0, py0, px0 + W_, py0 + H_, "#eef2f7")
    a1 = dib["a1"] * e2
    if tipo != "invertido":
        _rect(prims, px0, py0, px0 + W_, py0 + a1, "#fde2c8", GRIS)
        _rect(prims, px0, py0 + H_ - a1, px0 + W_, py0 + H_, "#fde2c8", GRIS)
        _rect(prims, px0, py0, px0 + a1, py0 + H_, "#fde2c8", GRIS)
        _rect(prims, px0 + W_ - a1, py0, px0 + W_, py0 + H_, "#fde2c8", GRIS)
        _rect(prims, px0, py0, px0 + W_, py0 + a1 / 2, "#f9c08f", GRIS)
        _rect(prims, px0, py0 + H_ - a1 / 2, px0 + W_, py0 + H_, "#f9c08f", GRIS)
    if dib["gamma"] < 10:
        _rect(prims, px0, py0, px0 + a1 / 2, py0 + a1 / 2, "#e8795d", GRIS)
    prims.append(("texto", px0 + W_ / 2, py0 - 14, "Planta – zonas KL (Tabla 3.15)", 12, NEGRO, "c"))
    prims.append(("texto", px0 + W_ / 2, py0 + H_ + 16, f"a1 = {dib['a1']:.2f} m; KL = 1.5 (< a1), 2.0 (< a1/2), "
                  "3.0 esquina", 10, GRIS, "c"))
    _titulo(prims, f"θ = {th}° – presión neta pn ({u.P}), caso 1 – techo aislado {tipo.replace('_', ' ')}")
    return prims


def voladizo(dib, th, u):
    prims = []
    Lv, h, b = dib["Lv"], dib["h"], dib["b"]
    casos = dib["dirs"][0]["casos"]
    esc = min(300 / Lv, 220 / h)
    x0, yb = 120, 420
    X = lambda x: x0 + 30 + x * esc
    Y = lambda z: yb - z * esc
    prims.append(("linea", x0 - 40, yb, X(Lv) + 60, yb, NEGRO, 2))
    _rect(prims, x0, Y(h + 1.0), x0 + 30, yb, "#d9dee5")
    prims.append(("linea", x0 + 30, Y(h), X(Lv), Y(h), NEGRO, 4))
    p1, p2 = casos["interior"][0]
    vals = [abs(v) for zona in casos.values() for c in zona for v in c] + [1]
    escp = 70 / max(vals)
    n = 4
    for k in range(n):
        t = (k + 0.5) / n          # fracción desde el borde libre hacia el apoyo
        p = p1 + (p2 - p1) * t     # pv1 en el borde libre, pv2 en el apoyo (variación lineal)
        _flechas_normales(prims, X(Lv * (1 - (k + 1) / n)), Y(h), X(Lv * (1 - k / n)), Y(h), p, escp, 1, lado=1, u=u)
    prims.append(("texto", X(Lv), Y(h) + 18, "borde libre: pv1", 10, GRIS, "c"))
    prims.append(("texto", X(0) + 20, Y(h) + 18, "apoyo: pv2", 10, GRIS, "c"))
    _viento(prims, X(Lv) + 140, Y(h) - 18, izquierda=False)
    # planta
    px0, py0 = 560, 110
    e2 = min(380 / b, 300 / Lv)
    _rect(prims, px0, py0, px0 + b * e2, py0 + Lv * e2, "#dbe8ff")
    _rect(prims, px0, py0, px0 + Lv / 3 * e2, py0 + Lv * e2, "#ffd9cf", GRIS)
    _rect(prims, px0 + (b - Lv / 3) * e2, py0, px0 + b * e2, py0 + Lv * e2, "#ffd9cf", GRIS)
    prims.append(("linea", px0, py0 + Lv * e2, px0 + b * e2, py0 + Lv * e2, NEGRO, 5))
    prims.append(("texto", px0 + b * e2 / 2, py0 + Lv * e2 + 18, "muro (apoyo)", 10, GRIS, "c"))
    prims.append(("texto", px0 + b * e2 / 2, py0 - 14, "Planta – zonas de la Tabla 3.17", 12, NEGRO, "c"))
    yy = py0 + Lv * e2 + 48
    for zona, color in (("extrema", "#ffd9cf"), ("interior", "#dbe8ff")):
        _rect(prims, px0, yy - 7, px0 + 14, yy + 7, color, GRIS)
        prims.append(("texto", px0 + 22, yy, f"Zona {zona}" + (f" (ancho Lv/3 = {Lv / 3:.2f} m)" if zona == "extrema"
                                                                  else ""), 10, NEGRO, "w"))
        for k, (a, c) in enumerate(casos[zona], 1):
            yy += 16
            prims.append(("texto", px0 + 22, yy, f"caso {k}: pv1 = {u.texto('P', a)}, pv2 = {u.texto('P', c)}", 10,
                          GRIS, "w"))
        yy += 24
    _titulo(prims, f"Techo en voladizo – θ = 0°, presiones ({u.P}), zona interior caso 1")
    return prims


def letrero(dib, th, u):
    prims = []
    H, h, b = dib["H"], dib["h"], dib["b"]
    z = dib["dirs"][th]
    esc = min(760 / b, 380 / H)
    x0, yb = (ANCHO - b * esc) / 2, 470
    X = lambda x: x0 + x * esc
    Y = lambda zz: yb - zz * esc
    prims.append(("linea", 60, yb, ANCHO - 60, yb, NEGRO, 2))
    if not dib.get("muro"):
        for t in (0.25, 0.75):
            prims.append(("linea", X(b * t), yb, X(b * t), Y(H - h), NEGRO, 4))
    pmax = max([abs(p) for _, _, p in z["zonas"]] + [1])
    for x0_, x1_, p in z["zonas"]:
        _rect(prims, X(x0_), Y(H), X(x1_), Y(H - h), _tinte(p, pmax), GRIS)
        prims.append(("texto", X((x0_ + x1_) / 2), Y(H - h / 2), ("±" if th == 90 else "") + u.numero("P", p),
                      12, NEGRO, "c"))
        prims.append(("texto", X((x0_ + x1_) / 2), Y(H) - 12, f"{x0_:.1f}–{x1_:.1f} m", 10, GRIS, "c"))
    prims.append(("poligono", [(X(0), Y(H)), (X(b), Y(H)), (X(b), Y(H - h)), (X(0), Y(H - h))], "none", NEGRO))
    if z.get("e") is not None:
        xr = b / 2 + z["e"]
        prims.append(("flecha", X(xr), Y(H) - 26, X(xr), Y(H - h / 2) - 8, AZUL))
        prims.append(("texto", X(xr), Y(H) - 34, f"resultante (e = {z['e']:.2f} m)", 10, AZUL, "c"))
    lado = {0: "viento normal a la cara", 45: "viento a 45°, borde libre de barlovento a la izquierda",
            90: "viento paralelo a la cara, borde de barlovento a la izquierda"}[th]
    _titulo(prims, f"θ = {th}° – {lado} – pn ({u.P})")
    return prims


def multiples(dib, th, u):
    prims = []
    n, d, ha, hc = dib["n"], dib["d"], dib["ha"], dib["hc"]
    zonas = dib["dirs"][th]["zonas"]
    L = n * d
    esc = min(760 / L, 260 / hc)
    x0, yb = (ANCHO - L * esc) / 2, 420
    X = lambda x: x0 + x * esc
    Y = lambda z: yb - z * esc
    prims.append(("linea", 40, yb, ANCHO - 40, yb, NEGRO, 2))
    perfil = [(0, 0), (0, ha)]
    for k in range(n):
        perfil += [(k * d + d / 2, hc), ((k + 1) * d, ha)]
    perfil.append((L, 0))
    prims.append(("poligono", [(X(a), Y(c)) for a, c in perfil], "#eef2f7", NEGRO))
    vals = [abs(v) for v in zonas.values()] + [1]
    e = 60 / max(vals)
    _flechas_normales(prims, X(0), Y(0), X(0), Y(ha), zonas["a"], e, 3, lado=1, u=u)
    _flechas_normales(prims, X(L), Y(ha), X(L), Y(0), zonas["s"], e, 3, lado=1, u=u)
    for k in range(n):
        izq = ((k * d, ha), (k * d + d / 2, hc))
        der = ((k * d + d / 2, hc), ((k + 1) * d, ha))
        li, ld = ("c", "g") if k == 0 else ("m", "m")
        for (pa, pb), letra in ((izq, li), (der, ld)):
            _flechas_normales(prims, X(pa[0]), Y(pa[1]), X(pb[0]), Y(pb[1]), zonas[letra], e, 2, lado=1, u=u)
            prims.append(("texto", X((pa[0] + pb[0]) / 2), Y((pa[1] + pb[1]) / 2) + 16, letra, 12, GRIS, "c"))
    prims.append(("texto", X(0) - 14, Y(ha / 2), "a", 12, GRIS, "c"))
    prims.append(("texto", X(L) + 14, Y(ha / 2), "s", 12, GRIS, "c"))
    _viento(prims, X(0) - 40, Y(ha / 2) - 18)
    _titulo(prims, f"θ = {th}° – claros múltiples (Fig 3.9" + (", letras invertidas en forma simétrica" if th == 180 else "")
            + f"), presiones ({u.P}) con el primer valor de Cpi")
    return prims


def sierra(dib, th, u):
    prims = []
    n, d, ha, hc = dib["n"], dib["d"], dib["ha"], dib["hc"]
    zonas = dib["dirs"][th]["zonas"]
    L = n * d
    esc = min(760 / L, 260 / hc)
    x0, yb = (ANCHO - L * esc) / 2, 420
    X = lambda x: x0 + (x if th == 0 else L - x) * esc
    Y = lambda z: yb - z * esc
    prims.append(("linea", 40, yb, ANCHO - 40, yb, NEGRO, 2))
    perfil = [(0, 0), (0, ha)]
    for k in range(n):
        perfil += [(k * d + d, hc), (k * d + d, ha)]
    perfil.append((L, 0))
    prims.append(("poligono", [(X(a), Y(c)) for a, c in perfil], "#eef2f7", NEGRO))
    vals = [abs(v) for v in zonas.values()] + [1]
    e = 55 / max(vals)
    lado = 1 if th == 0 else -1
    letras = []
    for k in range(n):
        if k == 0:
            letras.append(("c", "g"))
        elif k == 1:
            letras.append(("j", "m" if n > 3 else "x"))
        elif k == n - 1:
            letras.append(("x", "y"))
        else:
            letras.append(("m", "n"))
    for k in range(n):
        inc = ((k * d, ha), (k * d + d, hc))
        ver = ((k * d + d, hc), (k * d + d, ha))
        li, lv = letras[k]
        for (pa, pb), letra in ((inc, li), (ver, lv)):
            _flechas_normales(prims, X(pa[0]), Y(pa[1]), X(pb[0]), Y(pb[1]), zonas[letra], e, 2, lado=lado, u=u)
            prims.append(("texto", X((pa[0] + pb[0]) / 2), Y((pa[1] + pb[1]) / 2) + 16, letra, 12, GRIS, "c"))
    _flechas_normales(prims, X(0), Y(0), X(0), Y(ha), zonas["a"], e, 3, lado=lado, u=u)
    _flechas_normales(prims, X(L), Y(ha), X(L), Y(0), zonas["s"], e, 3, lado=lado, u=u)
    _viento(prims, min(X(0), X(L)) - 40, Y(ha / 2) - 18)
    _titulo(prims, f"θ = {th}° – techo dentado en sierra (Fig 3.10), presiones ({u.P}), caso 1")
    return prims


FUNCIONES = {"edificio": edificio, "arco": arco, "dinamico": dinamico, "aislado": aislado, "voladizo": voladizo,
             "letrero": letrero, "multiples": multiples, "sierra": sierra}


def generar(resultado, th=None, u=None):
    u = u or _u(resultado)
    dib = resultado.dibujo or {}
    t = dib.get("tipo")
    if t in FUNCIONES and dib.get("dirs"):
        dirs = list(dib["dirs"])
        th = th if th in dib["dirs"] else dirs[0]
        return FUNCIONES[t](dib, th, u)
    if t == "silo":
        return silo(dib, u=u)
    return [("texto", ANCHO / 2, ALTO / 2, "Consulte la figura correspondiente del manual para la ubicación de las zonas.",
             14, GRIS, "c")]


def direcciones(resultado):
    dib = resultado.dibujo or {}
    return list(dib.get("dirs", {}).keys())


def a_svg(prims, ancho=ANCHO, alto=ALTO):
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ancho} {alto}" width="100%" '
           f'style="max-width:{ancho}px;background:#fff">',
           '<defs><marker id="pa" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto">'
           '<path d="M0,0 L8,4 L0,8 z" fill="context-stroke"/></marker></defs>']
    from xml.sax.saxutils import escape
    for p in prims:
        if p[0] == "linea":
            out.append(f'<line x1="{p[1]:.1f}" y1="{p[2]:.1f}" x2="{p[3]:.1f}" y2="{p[4]:.1f}" stroke="{p[5]}" stroke-width="{p[6]}"/>')
        elif p[0] == "poligono":
            pts = " ".join(f"{x:.1f},{y:.1f}" for x, y in p[1])
            out.append(f'<polygon points="{pts}" fill="{p[2]}" stroke="{p[3]}" stroke-width="1.5"/>')
        elif p[0] == "flecha":
            out.append(f'<line x1="{p[1]:.1f}" y1="{p[2]:.1f}" x2="{p[3]:.1f}" y2="{p[4]:.1f}" stroke="{p[5]}" '
                       f'stroke-width="1.6" marker-end="url(#pa)"/>')
        elif p[0] == "texto":
            anc = {"c": "middle", "w": "start", "e": "end"}[p[6]]
            out.append(f'<text x="{p[1]:.1f}" y="{p[2]:.1f}" font-size="{p[4]}" fill="{p[5]}" text-anchor="{anc}" '
                       f'dominant-baseline="middle" font-family="Segoe UI, Arial">{escape(p[3])}</text>')
    out.append("</svg>")
    return "\n".join(out)
