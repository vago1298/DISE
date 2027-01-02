"""Catálogo esquemático de perfiles para la vista 3D, los detalles y los planos.

Las dimensiones son las nominales de catálogos comunes en México (montén/CF, U enriquecido,
canales U dobladas, W laminados, ángulos LI, OR y barras redondas). Sirven para dibujar la
forma real de cada perfil; el programa NO dimensiona los elementos.

Series:
  CF      montén (canal C con labios atiesadores), sencillo
  2CF_C   dos montenes en cajón (labio contra labio)
  2CF_E   dos montenes espalda con espalda (sección I)
  U       canal U doblada sin labios
  W       perfil laminado W (IR)
  L       ángulo de lados iguales (LI)
  2L      dos ángulos espalda con espalda (separados 10 mm)
  OR      tubo rectangular o cuadrado (cajón)
  RD      barra redonda (tensores y contraventeos)
Las secciones se describen en coordenadas locales (u, v) en metros: v en la dirección del
peralte y u en la del ancho del patín; cada sección es una lista de contornos convexos.
"""
import math

# clave: (serie base, nombre, d, b, labio, t) en mm (para W: d, bf, tf, tw)
_CF = [
    ("CF 4x2 cal 14", 102, 51, 15.9, 1.90), ("CF 4x2 cal 12", 102, 51, 15.9, 2.66),
    ("CF 5x2 cal 14", 127, 51, 15.9, 1.90), ("CF 5x2 cal 12", 127, 51, 15.9, 2.66),
    ("CF 6x2 cal 14", 152, 51, 15.9, 1.90), ("CF 6x2 cal 12", 152, 51, 15.9, 2.66),
    ("CF 6x2 cal 10", 152, 51, 15.9, 3.42), ("CF 7x2.5 cal 12", 178, 64, 19.0, 2.66),
    ("CF 8x2.5 cal 14", 203, 64, 19.0, 1.90), ("CF 8x2.5 cal 12", 203, 64, 19.0, 2.66),
    ("CF 8x2.5 cal 10", 203, 64, 19.0, 3.42), ("CF 9x2.5 cal 12", 229, 64, 19.0, 2.66),
    ("CF 10x2.5 cal 12", 254, 64, 19.0, 2.66), ("CF 10x2.5 cal 10", 254, 64, 19.0, 3.42),
    ("CF 12x3 cal 12", 305, 76, 19.0, 2.66), ("CF 12x3 cal 10", 305, 76, 19.0, 3.42),
    ("EU 127x50x17x3", 127, 50, 17.0, 3.0), ("EU 150x60x20x3", 150, 60, 20.0, 3.0),
    ("EU 200x75x20x3", 200, 75, 20.0, 3.0), ("EU 250x75x25x3", 250, 75, 25.0, 3.0),
]
_U = [("U 76x38x3", 76, 38, 3.0), ("U 100x50x2.65", 100, 50, 2.65), ("U 100x50x3", 100, 50, 3.0),
      ("U 150x50x3", 150, 50, 3.0), ("U 150x50x4", 150, 50, 4.0), ("U 200x50x3", 200, 50, 3.0),
      ("U 200x75x4", 200, 75, 4.0), ("U 250x75x4", 250, 75, 4.0)]
_W = [("W 150x13.5", 150, 100, 5.5, 4.3), ("W 150x22.5", 152, 152, 6.6, 5.8), ("W 200x15", 200, 100, 5.2, 4.3),
      ("W 200x22.5", 206, 102, 8.0, 6.2), ("W 200x31.3", 210, 134, 10.2, 6.4), ("W 250x32.7", 258, 146, 9.1, 6.1),
      ("W 250x44.8", 266, 148, 13.0, 7.6), ("W 310x38.7", 310, 165, 9.7, 5.8), ("W 310x52", 317, 167, 13.2, 7.6),
      ("W 360x44.8", 352, 171, 9.8, 6.9), ("W 360x57.8", 358, 172, 13.1, 7.9), ("W 410x53", 403, 177, 10.9, 7.5),
      ("W 410x67", 410, 179, 14.4, 8.8), ("W 460x60", 455, 153, 13.3, 8.0), ("W 460x74", 457, 190, 14.5, 9.0),
      ("W 530x74", 529, 166, 13.6, 9.7), ("W 530x92", 533, 209, 15.6, 10.2), ("W 610x101", 603, 228, 14.9, 10.5),
      ("W 610x125", 612, 229, 19.6, 11.9), ("W 690x140", 684, 254, 18.9, 12.4), ("W 760x173", 762, 267, 21.6, 14.4)]
_L = [("LI 38x3", 38, 3.2), ("LI 51x5", 51, 4.8), ("LI 64x6", 64, 6.4), ("LI 76x6", 76, 6.4), ("LI 102x10", 102, 9.5)]
_OR = [("OR 51x51x3.2", 51, 51, 3.2), ("OR 76x76x3.2", 76, 76, 3.2), ("OR 102x102x4.8", 102, 102, 4.8),
       ("OR 152x102x4.8", 152, 102, 4.8), ("OR 152x152x6.4", 152, 152, 6.4), ("OR 203x203x6.4", 203, 203, 6.4)]
_RD = [("RD 9.5 (3/8\")", 9.5), ("RD 12.7 (1/2\")", 12.7), ("RD 15.9 (5/8\")", 15.9), ("RD 19 (3/4\")", 19.0),
       ("RD 25.4 (1\")", 25.4)]

SERIES = {
    "CF": "Montén CF (canal C con labios)",
    "2CF_C": "2 CF en cajón (labio contra labio)",
    "2CF_E": "2 CF espalda con espalda (sección I)",
    "U": "Canal U doblada",
    "W": "Laminado W (IR)",
    "L": "Ángulo LI",
    "2L": "Dos ángulos espalda con espalda",
    "OR": "Tubo OR (cajón)",
    "RD": "Barra redonda",
}

CATALOGO = {
    "CF": {n: {"d": d, "b": b, "c": c, "t": t} for n, d, b, c, t in _CF},
    "U": {n: {"d": d, "b": b, "t": t} for n, d, b, t in _U},
    "W": {n: {"d": d, "b": bf, "tf": tf, "tw": tw} for n, d, bf, tf, tw in _W},
    "L": {n: {"d": a, "b": a, "t": t} for n, a, t in _L},
    "OR": {n: {"d": d, "b": b, "t": t} for n, d, b, t in _OR},
    "RD": {n: {"d": d, "b": d} for n, d in _RD},
}
CATALOGO["2CF_C"] = CATALOGO["2CF_E"] = CATALOGO["CF"]
CATALOGO["2L"] = CATALOGO["L"]

GRUPOS = [
    ("columna", "Columnas de marco", "W", "auto"),
    ("columna_central", "Columna central", "W", "auto"),
    ("viga", "Vigas de marco (marco laminado)", "W", "auto"),
    ("cuerda_sup", "Cuerda superior (armadura)", "U", "U 150x50x3"),
    ("cuerda_inf", "Cuerda inferior (armadura)", "U", "U 150x50x3"),
    ("montante", "Montantes (armadura)", "U", "U 100x50x2.65"),
    ("diagonal", "Diagonales (armadura)", "U", "U 100x50x2.65"),
    ("larguero_cub", "Largueros de cubierta", "CF", "CF 6x2 cal 14"),
    ("larguero_muro", "Largueros de muro", "CF", "CF 6x2 cal 14"),
    ("columna_testero", "Columnas de testero", "W", "W 150x13.5"),
    ("viga_perimetral", "Vigas perimetrales", "W", "auto"),
    ("contraventeo", "Contraventeos", "RD", "RD 15.9 (5/8\")"),
    ("tensor", "Tensores de largueros", "RD", "RD 9.5 (3/8\")"),
    ("tornapunta", "Tornapuntas", "L", "LI 38x3"),
]
DEFECTO = {g: {"serie": s, "perfil": p} for g, _, s, p in GRUPOS}


def opciones():
    """Series y perfiles para la interfaz."""
    return {"series": [[k, v] for k, v in SERIES.items()],
            "perfiles": {s: list(CATALOGO[s]) for s in SERIES},
            "grupos": [[g, n, s, p] for g, n, s, p in GRUPOS]}


def _w_auto(d_m):
    """W de catálogo con el peralte más cercano a d_m (m)."""
    return min(CATALOGO["W"], key=lambda n: abs(CATALOGO["W"][n]["d"] / 1000 - d_m))


def elegir(perfiles, grupo, d_auto=0.3):
    """(serie, nombre, dims) del grupo, con 'auto' resuelto para W."""
    p = dict(DEFECTO.get(grupo, {"serie": "W", "perfil": "auto"}))
    p.update((perfiles or {}).get(grupo) or {})
    serie = p.get("serie") if p.get("serie") in SERIES else DEFECTO.get(grupo, {}).get("serie", "W")
    nombre = p.get("perfil") or "auto"
    cat = CATALOGO[serie]
    if nombre not in cat:
        nombre = _w_auto(d_auto) if serie == "W" else next(iter(cat))
    return serie, nombre, cat[nombre]


def nombre_completo(serie, nombre):
    return {"2CF_C": "2 ", "2CF_E": "2 ", "2L": "2 "}.get(serie, "") + nombre + \
        {"2CF_C": " en cajón", "2CF_E": " espalda con espalda", "2L": " (espalda con espalda)"}.get(serie, "")


def _rect(u0, v0, u1, v1):
    return [[round(u0, 5), round(v0, 5)], [round(u1, 5), round(v0, 5)], [round(u1, 5), round(v1, 5)],
            [round(u0, 5), round(v1, 5)]]


def _c(d, b, c, t, sentido=1.0, du=0.0):
    """Canal C (con labios c) con el alma en u = du y los patines hacia +u·sentido."""
    s = sentido
    u_al = (du, du + s * t)
    out = [_rect(min(u_al), -d / 2, max(u_al), d / 2)]
    u_p = (du, du + s * b)
    out.append(_rect(min(u_p), d / 2 - t, max(u_p), d / 2))
    out.append(_rect(min(u_p), -d / 2, max(u_p), -d / 2 + t))
    if c > 0:
        u_l = (du + s * (b - t), du + s * b)
        out.append(_rect(min(u_l), d / 2 - c, max(u_l), d / 2 - t))
        out.append(_rect(min(u_l), -d / 2 + t, max(u_l), -d / 2 + c))
    return out


def seccion(serie, dims, sentido=1.0):
    """Contornos convexos de la sección (m) centrados en el eje de la barra."""
    mm = 0.001
    d = dims["d"] * mm
    b = dims["b"] * mm
    if serie == "RD":
        r = d / 2
        return [[[round(r * math.cos(2 * math.pi * k / 10), 5), round(r * math.sin(2 * math.pi * k / 10), 5)]
                 for k in range(10)]]
    if serie == "W":
        tf, tw = dims["tf"] * mm, dims["tw"] * mm
        return [_rect(-tw / 2, -d / 2 + tf, tw / 2, d / 2 - tf), _rect(-b / 2, d / 2 - tf, b / 2, d / 2),
                _rect(-b / 2, -d / 2, b / 2, -d / 2 + tf)]
    t = dims["t"] * mm
    if serie == "CF":
        return _c(d, b, dims["c"] * mm, t, sentido, -b / 2 * sentido)
    if serie == "U":
        return _c(d, b, 0.0, t, sentido, -b / 2 * sentido)
    if serie == "2CF_C":            # cajón: dos C con los labios encontrados
        c = dims["c"] * mm
        return _c(d, b, c, t, 1.0, -b) + _c(d, b, c, t, -1.0, b)
    if serie == "2CF_E":            # espalda con espalda: almas juntas
        c = dims["c"] * mm
        return _c(d, b, c, t, 1.0, 0.0) + _c(d, b, c, t, -1.0, 0.0)
    if serie == "L":
        return [_rect(-b / 2, -d / 2, -b / 2 + t, d / 2), _rect(-b / 2 + t, -d / 2, b / 2, -d / 2 + t)]
    if serie == "2L":
        g = 0.005
        return [_rect(g, -d / 2, g + t, d / 2), _rect(g + t, -d / 2, g + b, -d / 2 + t),
                _rect(-g - t, -d / 2, -g, d / 2), _rect(-g - b, -d / 2, -g - t, -d / 2 + t)]
    if serie == "OR":
        return [_rect(-b / 2, d / 2 - t, b / 2, d / 2), _rect(-b / 2, -d / 2, b / 2, -d / 2 + t),
                _rect(-b / 2, -d / 2 + t, -b / 2 + t, d / 2 - t), _rect(b / 2 - t, -d / 2 + t, b / 2, d / 2 - t)]
    return [_rect(-b / 2, -d / 2, b / 2, d / 2)]


def ancho_total(serie, dims):
    """Ancho exterior de la sección (m)."""
    b = dims["b"] / 1000
    return 2 * b if serie in ("2CF_C", "2CF_E") else 2 * b + 0.01 if serie == "2L" else b
