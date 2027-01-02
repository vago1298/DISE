"""Planos 2D de la nave (planta de cubierta, marco tipo, elevación lateral y testero) en SVG y DXF.

Se dibujan con los mismos datos de la estructura de la vista 3D (viento/estructura.py):
ejes, marcos, columnas, columna central, armaduras, largueros, tensores, contraventeos,
largueros de muro, aberturas y el cuadro de perfiles. Las cotas están en metros.
"""
import math

ROJO, VERDE, AZUL, NEGRO, NARANJA, GRIS, AMARILLO = "#c62828", "#15803d", "#1d4ed8", "#111827", "#c2410c", "#6b7280", "#ca8a04"


class Dibujo:
    def __init__(self, titulo):
        self.titulo = titulo
        self.ents = []          # ("L", x1, y1, x2, y2, color, ancho, guion) | ("T", x, y, txt, alto, color, ang, ancla)
        #                         | ("C", x, y, r, color) | ("P", [(x, y)...], color, relleno)

    def linea(self, x1, y1, x2, y2, color=NEGRO, ancho=1.0, guion=None):
        self.ents.append(("L", x1, y1, x2, y2, color, ancho, guion))

    def texto(self, x, y, t, alto=0.25, color=NEGRO, ang=0.0, ancla="middle"):
        self.ents.append(("T", x, y, t, alto, color, ang, ancla))

    def circulo(self, x, y, r, color=NEGRO):
        self.ents.append(("C", x, y, r, color))

    def poli(self, pts, color=NEGRO, relleno=None):
        self.ents.append(("P", [tuple(p) for p in pts], color, relleno))

    def rect(self, x0, y0, x1, y1, color=NEGRO, relleno=None):
        self.poli([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], color, relleno)

    def cota(self, x1, y1, x2, y2, off, texto=None, alto=0.22, color=ROJO):
        """Cota alineada entre (x1, y1) y (x2, y2) desplazada `off` a la izquierda del sentido 1→2."""
        L = math.hypot(x2 - x1, y2 - y1)
        if L < 1e-6:
            return
        ux, uy = (x2 - x1) / L, (y2 - y1) / L
        nx, ny = -uy, ux
        a = (x1 + nx * off, y1 + ny * off)
        b = (x2 + nx * off, y2 + ny * off)
        s = 1 if off >= 0 else -1
        self.linea(x1, y1, a[0] + nx * 0.12 * s, a[1] + ny * 0.12 * s, color, 0.5)
        self.linea(x2, y2, b[0] + nx * 0.12 * s, b[1] + ny * 0.12 * s, color, 0.5)
        self.linea(a[0], a[1], b[0], b[1], color, 0.7)
        for p in (a, b):
            self.linea(p[0] - (ux + nx) * 0.08, p[1] - (uy + ny) * 0.08, p[0] + (ux + nx) * 0.08, p[1] + (uy + ny) * 0.08,
                       color, 0.9)
        ang = math.degrees(math.atan2(uy, ux))
        if ang > 90 or ang < -90:
            ang -= 180 if ang > 0 else -180
        self.texto((a[0] + b[0]) / 2 + nx * 0.18 * s, (a[1] + b[1]) / 2 + ny * 0.18 * s,
                   texto if texto is not None else f"{L:.2f} m", alto, color, ang)

    def caja(self):
        xs, ys = [], []
        for e in self.ents:
            if e[0] == "L":
                xs += [e[1], e[3]]
                ys += [e[2], e[4]]
            elif e[0] == "T":
                xs += [e[1] - len(e[3]) * e[4] * 0.3, e[1] + len(e[3]) * e[4] * 0.3]
                ys += [e[2] - e[4], e[2] + e[4]]
            elif e[0] == "C":
                xs += [e[1] - e[3], e[1] + e[3]]
                ys += [e[2] - e[3], e[2] + e[3]]
            else:
                xs += [p[0] for p in e[1]]
                ys += [p[1] for p in e[1]]
        return (min(xs), min(ys), max(xs), max(ys)) if xs else (0, 0, 1, 1)

    # ------------------------------------------------------------ salida
    def svg(self, ancho_px=1100):
        x0, y0, x1, y1 = self.caja()
        m = 0.6
        x0, y0, x1, y1 = x0 - m, y0 - m, x1 + m, y1 + m
        k = ancho_px / max(x1 - x0, 1e-6)
        alto_px = (y1 - y0) * k
        X = lambda x: (x - x0) * k
        Y = lambda y: (y1 - y) * k
        out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ancho_px:.0f} {alto_px:.0f}" '
               f'class="plano" font-family="Segoe UI, Arial, sans-serif">',
               '<rect width="100%" height="100%" fill="#ffffff"/>']
        grid = 1.0 if max(x1 - x0, y1 - y0) < 60 else 5.0
        gx = math.floor(x0 / grid) * grid
        while gx <= x1:
            out.append(f'<line x1="{X(gx):.1f}" y1="0" x2="{X(gx):.1f}" y2="{alto_px:.0f}" stroke="#eef2f6" stroke-width="1"/>')
            gx += grid
        gy = math.floor(y0 / grid) * grid
        while gy <= y1:
            out.append(f'<line x1="0" y1="{Y(gy):.1f}" x2="{ancho_px:.0f}" y2="{Y(gy):.1f}" stroke="#eef2f6" stroke-width="1"/>')
            gy += grid
        for e in self.ents:
            if e[0] == "P":
                pts = " ".join(f"{X(p[0]):.1f},{Y(p[1]):.1f}" for p in e[1])
                out.append(f'<polygon points="{pts}" fill="{e[3] or "none"}" stroke="{e[2]}" stroke-width="1"/>')
        for e in self.ents:
            if e[0] == "L":
                g = f' stroke-dasharray="{e[7]}"' if e[7] else ""
                out.append(f'<line x1="{X(e[1]):.1f}" y1="{Y(e[2]):.1f}" x2="{X(e[3]):.1f}" y2="{Y(e[4]):.1f}" '
                           f'stroke="{e[5]}" stroke-width="{e[6]:.2f}"{g}/>')
            elif e[0] == "C":
                out.append(f'<circle cx="{X(e[1]):.1f}" cy="{Y(e[2]):.1f}" r="{e[3] * k:.1f}" fill="#fff" stroke="{e[4]}" '
                           f'stroke-width="1"/>')
        for e in self.ents:
            if e[0] == "T":
                fs = max(8.0, e[4] * k)
                t = str(e[3]).replace("&", "&amp;").replace("<", "&lt;")
                out.append(f'<text x="{X(e[1]):.1f}" y="{Y(e[2]):.1f}" font-size="{fs:.1f}" fill="{e[5]}" '
                           f'text-anchor="{e[7]}" dominant-baseline="middle" '
                           f'transform="rotate({-e[6]:.1f} {X(e[1]):.1f} {Y(e[2]):.1f})">{t}</text>')
        out.append("</svg>")
        return "".join(out)

    def dxf_entidades(self, dx=0.0, dy=0.0, capa="PLANO"):
        aci = {ROJO: 1, AMARILLO: 2, VERDE: 3, AZUL: 5, NEGRO: 7, NARANJA: 30, GRIS: 8}
        out = []
        for e in self.ents:
            if e[0] == "L":
                out += ["0", "LINE", "8", capa, "62", str(aci.get(e[5], 7)), "10", f"{e[1] + dx:.4f}", "20",
                        f"{e[2] + dy:.4f}", "30", "0", "11", f"{e[3] + dx:.4f}", "21", f"{e[4] + dy:.4f}", "31", "0"]
            elif e[0] == "T":
                al = {"start": 0, "middle": 1, "end": 2}[e[7]]
                out += ["0", "TEXT", "8", capa, "62", str(aci.get(e[5], 7)), "10", f"{e[1] + dx:.4f}", "20",
                        f"{e[2] + dy:.4f}", "30", "0", "40", f"{e[4]:.3f}", "1", str(e[3]), "50", f"{e[6]:.2f}",
                        "72", str(al), "73", "2", "11", f"{e[1] + dx:.4f}", "21", f"{e[2] + dy:.4f}", "31", "0"]
            elif e[0] == "C":
                out += ["0", "CIRCLE", "8", capa, "62", str(aci.get(e[4], 7)), "10", f"{e[1] + dx:.4f}", "20",
                        f"{e[2] + dy:.4f}", "30", "0", "40", f"{e[3]:.4f}"]
            elif e[0] == "P":
                pts = e[1] + [e[1][0]]
                for p, q in zip(pts, pts[1:]):
                    out += ["0", "LINE", "8", capa, "62", str(aci.get(e[2], 7)), "10", f"{p[0] + dx:.4f}", "20",
                            f"{p[1] + dy:.4f}", "30", "0", "11", f"{q[0] + dx:.4f}", "21", f"{q[1] + dy:.4f}", "31", "0"]
        return out


def dxf(dibujos):
    """DXF R12 (ASCII) con los dibujos uno debajo de otro, cada uno en su capa."""
    ent, y = [], 0.0
    capas = []
    for d in dibujos:
        x0, y0, x1, y1 = d.caja()
        capa = "".join(c if c.isalnum() else "_" for c in d.titulo.upper())[:30]
        capas.append(capa)
        ent += d.dxf_entidades(-x0, y - y1, capa)
        ent += ["0", "TEXT", "8", capa, "10", "0", "20", f"{y + 1.0:.3f}", "30", "0", "40", "0.5", "1", d.titulo]
        y -= (y1 - y0) + 4.0
    tabla = ["0", "SECTION", "2", "TABLES", "0", "TABLE", "2", "LAYER", "70", str(len(capas))]
    for c in capas:
        tabla += ["0", "LAYER", "2", c, "70", "0", "62", "7", "6", "CONTINUOUS"]
    tabla += ["0", "ENDTAB", "0", "ENDSEC"]
    cab = ["0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1009", "9", "$INSUNITS", "70", "6", "0", "ENDSEC"]
    return "\n".join(cab + tabla + ["0", "SECTION", "2", "ENTITIES"] + ent + ["0", "ENDSEC", "0", "EOF"]) + "\n"


# ======================================================================= geometría auxiliar
def _zt(p):
    a, ha, hc, techo, lado = p["a"], p["ha"], p["hc"], p["techo"], p.get("lado_alto", "x1")

    def zt(x):
        if techo == "plano":
            return ha
        if techo == "un_agua":
            t = x / a if lado == "x1" else 1 - x / a
            return ha + (hc - ha) * t
        return ha + (hc - ha) * (1 - abs(x - a / 2) / (a / 2))
    return zt


def _letras(n):
    return [chr(ord("A") + i) if i < 26 else f"A{i - 25}" for i in range(n)]


def _burbuja(d, x, y, t, r=0.35):
    d.circulo(x, y, r, NEGRO)
    d.texto(x, y, t, r * 0.9, NEGRO)


# ======================================================================= dibujos
def planta(p):
    """Planta de cubierta: horizontal = longitud (ejes 1, 2, 3…), vertical = claro (ejes A, B, C)."""
    d = Dibujo("Planta de cubierta")
    a, L, ys = p["a"], p["L"], p["ys"]
    d.rect(0, 0, L, a, GRIS, "#f5fbf6")
    # largueros
    for x in p["largueros"]:
        d.linea(0, x, L, x, VERDE, 1.6)
    # tensores
    nt = p.get("tensores", 0)
    if nt and p["largueros"]:
        xmin, xmax = min(p["largueros"]), max(p["largueros"])
        for y0, y1 in zip(ys, ys[1:]):
            for j in range(1, nt + 1):
                yt = y0 + (y1 - y0) * j / (nt + 1)
                d.linea(yt, xmin, yt, xmax, AMARILLO, 0.9, "4 3")
    # contraventeo de cubierta
    if p.get("contraventeo") and len(ys) > 2:
        quiebre = [p["x_col"][0], a / 2, p["x_col"][1]] if p["techo"] == "dos_aguas" else p["x_col"]
        for y0, y1 in ((ys[0], ys[1]), (ys[-2], ys[-1])):
            for xa, xb in zip(quiebre, quiebre[1:]):
                d.linea(y0, xa, y1, xb, NARANJA, 0.9)
                d.linea(y1, xa, y0, xb, NARANJA, 0.9)
    # marcos y columnas
    for y in ys:
        d.linea(y, 0, y, a, ROJO, 3.0)
        for x in p["x_col"]:
            d.rect(y - 0.12, x - 0.15, y + 0.12, x + 0.15, ROJO, ROJO)
        if p.get("central"):
            d.rect(y - 0.12, a / 2 - 0.15, y + 0.12, a / 2 + 0.15, ROJO, ROJO)
    for x in p["xs_t"]:
        if 0.5 < x < a - 0.5:
            for y in (0.1, L - 0.1):
                d.rect(y - 0.1, x - 0.1, y + 0.1, x + 0.1, ROJO, "#fff")
    if p["techo"] == "dos_aguas":
        d.linea(0, a / 2, L, a / 2, NEGRO, 1.2, "8 4")
        d.texto(L / 2, a / 2 + 0.3, "cumbrera", 0.25, GRIS)
    if p.get("vigas_perimetrales"):
        for x in p["x_col"]:
            d.linea(0, x, L, x, "#7f1d1d", 2.4)
    # ejes, burbujas y cotas
    for i, y in enumerate(ys, 1):
        d.linea(y, a + 0.3, y, a + 1.4, GRIS, 0.6, "6 3")
        _burbuja(d, y, a + 1.8, str(i))
    for y0, y1 in zip(ys, ys[1:]):
        d.cota(y0, a, y1, a, 0.9)
    d.cota(0, a, L, a, 2.6, f"{L:.2f} m")
    filas = [0.0, a / 2, a] if p["techo"] == "dos_aguas" else [0.0, a]
    for j, (x, t) in enumerate(zip(filas, _letras(len(filas)))):
        d.linea(-1.4, x, -0.3, x, GRIS, 0.6, "6 3")
        _burbuja(d, -1.8, x, t)
    lg = sorted(p["largueros"])
    for xa, xb in zip(lg, lg[1:]):
        d.cota(L, xb, L, xa, 0.9, f"{xb - xa:.2f}", 0.18)
    d.cota(L, a, L, 0, 2.4, f"{a:.2f} m")
    d.texto(L / 2, -1.0, "PLANTA DE CUBIERTA – marcos (rojo), largueros (verde), tensores (amarillo), contraventeo (naranja)",
            0.3, NEGRO)
    return d


def marco(p):
    """Elevación del marco tipo con las cotas de la armadura o de la viga."""
    d = Dibujo("Marco tipo")
    a, ha, hc = p["a"], p["ha"], p["hc"]
    zt = _zt(p)
    x0c, x1c = p["x_col"]
    zs = dict((round(x, 4), z) for x, z in p["z_sup"])
    # lámina y perfil de la cubierta
    xs = [0.0, a / 2, a] if p["techo"] == "dos_aguas" else [0.0, a]
    for xa, xb in zip(xs, xs[1:]):
        d.linea(xa, zt(xa), xb, zt(xb), GRIS, 0.8, "5 3")
    # columnas
    for x in (x0c, x1c):
        ztop = zs.get(round(x, 4), zt(x))
        d.linea(x - 0.12, 0, x - 0.12, ztop, ROJO, 1.6)
        d.linea(x + 0.12, 0, x + 0.12, ztop, ROJO, 1.6)
        d.linea(x - 0.25, 0, x + 0.25, 0, NEGRO, 2)
    if p.get("central"):
        zc = [z for x, z in p["z_inf"] if abs(x - a / 2) < 1e-3]
        top = zc[0] if zc and p["tipo"] != "laminado" else zt(a / 2) - 0.5
        d.linea(a / 2, 0, a / 2, top, ROJO, 2.2)
        d.texto(a / 2 + 0.3, top / 2, "columna central", 0.22, ROJO, 90)
    colores = {"Cuerda superior": ROJO, "Cuerda inferior": ROJO, "Montante": NEGRO, "Diagonal": AZUL, "Viga de marco": ROJO}
    nm = nd = 0
    mitad = []
    for n, pa, pb in p["marco"]:
        d.linea(pa[0], pa[1], pb[0], pb[1], colores.get(n, NEGRO), 2.2 if "Cuerda" in n or "Viga" in n else 1.4)
        if n == "Montante" and pa[0] <= a / 2 + 1e-6:
            nm += 1
            mitad.append(pa[0])
            if abs(pb[1] - pa[1]) > 0.3:
                d.texto(pa[0] - 0.1, (pa[1] + pb[1]) / 2, f"M{nm} {abs(pb[1] - pa[1]):.2f}", 0.11, NEGRO, 90)
        elif n == "Diagonal" and min(pa[0], pb[0]) <= a / 2 + 1e-6:
            nd += 1
            xm, zm = (pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2
            d.texto(xm, zm - 0.12, f"D{nd} {math.dist(pa, pb):.2f}", 0.09, AZUL,
                    math.degrees(math.atan2(pb[1] - pa[1], pb[0] - pa[0])))
    # largueros (marcas C sobre la cuerda)
    for x in p["largueros"]:
        z = zt(x)
        d.rect(x - 0.06, z - 0.15, x + 0.06, z, VERDE, "#dcfce7")
    # largueros de muro
    for z in p.get("niveles_muro", []):
        d.rect(-0.16, z - 0.07, 0.0, z + 0.07, VERDE, "#dcfce7")
        d.rect(a, z - 0.07, a + 0.16, z + 0.07, VERDE, "#dcfce7")
    # cotas
    d.cota(0, 0, a, 0, -1.2, f"{a:.2f} m")
    d.cota(a, 0, a, ha, -1.2, f"{ha:.2f} m")
    if hc > ha:
        xc = a / 2 if p["techo"] == "dos_aguas" else (a if p.get("lado_alto", "x1") == "x1" else 0.0)
        d.cota(xc, 0, xc, hc, 0.9 if xc < a / 2 + 1 else -0.9, f"{hc:.2f} m")
        xm = a / 4 if p["techo"] == "dos_aguas" else a / 2
        d.texto(xm, zt(xm) + 1.9, f"pendiente {p['pendiente']:.1f} %", 0.25, ROJO,
                math.degrees(math.atan(p["pendiente"] / 100)) * (1 if p["techo"] == "dos_aguas" or p.get("lado_alto") == "x1"
                                                                 else -1))
    if p["tipo"] != "laminado" and p["z_inf"]:
        xa, zi = p["z_inf"][0]
        d.cota(xa, zi, xa, zs.get(round(xa, 4), zi), 0.5, f"{zs.get(round(xa, 4), zi) - zi:.2f} m", 0.18)
        nodos = [x for x, _ in p["z_inf"] if x <= a / 2 + 1e-6] if p["techo"] == "dos_aguas" else [x for x, _ in p["z_inf"]]
        zmin = min(z for _, z in p["z_inf"])
        for xa, xb in zip(nodos, nodos[1:]):
            d.cota(xa, zmin, xb, zmin, -0.45, f"{xb - xa:.2f}", 0.13)
    lg = sorted(x for x in p["largueros"] if x <= a / 2 + 1e-6) if p["techo"] == "dos_aguas" else sorted(p["largueros"])
    for xa, xb in zip(lg, lg[1:]):
        d.cota(xa, zt(xa), xb, zt(xb), 0.8, f"{math.hypot(xb - xa, zt(xb) - zt(xa)):.2f}", 0.12)
    nombre = {"laminado": "MARCO RÍGIDO DE PERFIL LAMINADO", "triangular": "ARMADURA TRIANGULAR",
              "paralelas": "ARMADURA DE CUERDAS PARALELAS"}[p["tipo"]]
    d.texto(a / 2, -2.4, f"MARCO TIPO – {nombre}", 0.32, NEGRO)
    return d


def lateral(p):
    """Elevación del muro longitudinal x = 0 (columnas, largueros de muro, contraventeo y aberturas)."""
    d = Dibujo("Elevación lateral")
    L, ys = p["L"], p["ys"]
    zt = _zt(p)
    h = zt(0.0)
    d.rect(0, 0, L, h, GRIS, "#f8fafc")
    huecos = [(s0, s1, z0, z1, n) for m, s0, s1, z0, z1, t, n in p.get("aberturas", []) if m == "x0"]
    for s0, s1, z0, z1, n in huecos:
        d.rect(s0, z0, s1, z1, NARANJA, "#fff7ed")
        d.linea(s0, z0, s1, z1, NARANJA, 0.6)
        d.linea(s0, z1, s1, z0, NARANJA, 0.6)
        d.texto((s0 + s1) / 2, z1 + 0.25, f"{n} {s1 - s0:.2f}×{z1 - z0:.2f}", 0.18, NARANJA)
    hb = p.get("altura_block", 0)
    if hb > 0:
        d.linea(0, hb, L, hb, GRIS, 1.2)
        d.texto(0.8, hb / 2, f"muro de block h = {hb:.2f} m", 0.2, GRIS, 0, "start")
    for z in p.get("niveles_muro", []):
        tramos = [(0.0, L)]
        for s0, s1, z0, z1, _ in huecos:
            if z0 - 0.1 <= z <= z1 + 0.1:
                nuevo = []
                for a_, b_ in tramos:
                    if s1 <= a_ or s0 >= b_:
                        nuevo.append((a_, b_))
                    else:
                        if s0 > a_:
                            nuevo.append((a_, s0))
                        if s1 < b_:
                            nuevo.append((s1, b_))
                tramos = nuevo
        for a_, b_ in tramos:
            d.linea(a_, z, b_, z, VERDE, 1.6)
    for y in ys:
        d.linea(y, 0, y, h, ROJO, 3.0)
    if p.get("contraventeo") and len(ys) > 2:
        for y0, y1 in ((ys[0], ys[1]), (ys[-2], ys[-1])):
            d.linea(y0, 0.15, y1, h, NARANJA, 0.9)
            d.linea(y1, 0.15, y0, h, NARANJA, 0.9)
    for i, y in enumerate(ys, 1):
        _burbuja(d, y, h + 1.6, str(i))
        d.linea(y, h + 0.1, y, h + 1.25, GRIS, 0.6, "6 3")
    for y0, y1 in zip(ys, ys[1:]):
        d.cota(y0, 0, y1, 0, -0.8)
    d.cota(0, 0, L, 0, -2.0, f"{L:.2f} m")
    niv = [0.0] + list(p.get("niveles_muro", [])) + [h]
    for za, zb in zip(niv, niv[1:]):
        d.cota(L, za, L, zb, -0.8, f"{zb - za:.2f}", 0.16)
    d.texto(L / 2, -3.0, "ELEVACIÓN LATERAL (muro x = 0) – columnas (rojo), largueros de muro (verde), contraventeo (naranja)",
            0.3, NEGRO)
    return d


def testero(p):
    """Elevación del testero y = 0."""
    d = Dibujo("Testero")
    a = p["a"]
    zt = _zt(p)
    xs = [0.0, a / 2, a] if p["techo"] == "dos_aguas" else [0.0, a]
    contorno = [(0, 0), (a, 0)] + [(x, zt(x)) for x in reversed(xs)]
    d.poli(contorno, GRIS, "#f8fafc")
    huecos = [(s0, s1, z0, z1, n) for m, s0, s1, z0, z1, t, n in p.get("aberturas", []) if m == "y0"]
    for s0, s1, z0, z1, n in huecos:
        d.rect(s0, z0, s1, z1, NARANJA, "#fff7ed")
        d.linea(s0, z0, s1, z1, NARANJA, 0.6)
        d.linea(s0, z1, s1, z0, NARANJA, 0.6)
        d.texto((s0 + s1) / 2, z1 + 0.25, f"{n} {s1 - s0:.2f}×{z1 - z0:.2f}", 0.18, NARANJA)
    sep = None
    niv = p.get("niveles_muro", [])
    if len(niv) >= 2:
        sep = niv[1] - niv[0]
    elif niv:
        sep = niv[0]
    if sep:
        z = sep
        while z < max(zt(x) for x in xs) - 1e-6:
            ext = [x for x in [a * i / 200 for i in range(201)] if zt(x) > z]
            if ext:
                tramos = [(min(ext), max(ext))]
                for s0, s1, z0, z1, _ in huecos:
                    if z0 - 0.1 <= z <= z1 + 0.1:
                        nuevo = []
                        for a_, b_ in tramos:
                            if s1 <= a_ or s0 >= b_:
                                nuevo.append((a_, b_))
                            else:
                                if s0 > a_:
                                    nuevo.append((a_, s0))
                                if s1 < b_:
                                    nuevo.append((s1, b_))
                        tramos = nuevo
                for a_, b_ in tramos:
                    d.linea(a_, z, b_, z, VERDE, 1.6)
            z += sep
    for x in list(p["x_col"]) + [x for x in p["xs_t"] if 0.5 < x < a - 0.5]:
        d.linea(x, 0, x, zt(x), ROJO, 2.6)
    if p.get("central") and not any(abs(x - a / 2) < 0.5 for x in p["xs_t"]):
        d.linea(a / 2, 0, a / 2, zt(a / 2), ROJO, 2.6)
    cols = sorted(set([0.0, a] + [x for x in p["xs_t"] if 0.5 < x < a - 0.5]))
    for xa, xb in zip(cols, cols[1:]):
        d.cota(xa, 0, xb, 0, -0.8)
    d.cota(0, 0, a, 0, -2.0, f"{a:.2f} m")
    d.texto(a / 2, -3.0, "ELEVACIÓN DEL TESTERO (y = 0)", 0.3, NEGRO)
    return d


def cuadro_perfiles(p):
    return [[g, n] for g, n in (p.get("perfiles") or {}).items()]


def todos(p):
    dib = [planta(p), marco(p), lateral(p), testero(p)]
    return dib


def svg_todos(p):
    nombres = ["planta", "marco", "lateral", "testero"]
    return {n: d.svg() for n, d in zip(nombres, todos(p))}
