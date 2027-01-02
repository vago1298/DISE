"""Modelo 3D para la vista tridimensional de la interfaz.

Genera, a partir de un Resultado:
  * la envolvente subdividida en caras (muros, cubiertas, letreros…), con la presión de
    cada patrón de carga evaluada en el centroide de cada cara con la misma función
    que usa la exportación a SAP2000/ETABS (por eso los colores del 3D son las cargas
    que se envían al modelo);
  * una estructura de acero esquemática (marcos, largueros, contraventeos, postes) y
    la ubicación de las conexiones típicas (placa base, rodilla, cumbrera) para la
    vista de detalle.

Coordenadas del caso (m): x, y en planta, z vertical. Las secciones de los perfiles
son ilustrativas: el diseño de los elementos y de las conexiones queda fuera del
alcance del manual de viento.
"""
import math

from .csi import poligono, orientar, _rel

MAX_DIV = 36


def _div(L, paso):
    return max(1, min(MAX_DIV, int(math.ceil(L / paso - 1e-9))))


def _lerp(a, b, t):
    return [a[i] + (b[i] - a[i]) * t for i in range(3)]


class Escena:
    def __init__(self):
        self.caras = []        # {"v": [[x,y,z]...], "g": grupo, "z": zona, "ctx": bool}
        self.barras = []
        self.conexiones = []
        self.flechas_extra = {}
        self.etiquetas = []
        self.secciones = {}    # clave → contornos convexos de la sección (m)
        self.lineas = []       # [a, b, "#rrggbb"] líneas de dibujo (block, persianas, ventanas)
        self.cotas = []        # {"a", "b", "o", "t"} cotas acotadas o {"p", "t"} etiquetas
        self.plano = None      # datos de la estructura para los planos 2D

    def barra_s(self, a, b, tipo, serie, nombre, dims, dvec, sentido=1.0, grupo=None):
        """Barra con la sección real del catálogo de perfiles (forma CF, 2CF, W, L, OR, RD…)."""
        from .perfiles import seccion, ancho_total
        k = f"{serie}|{nombre}|{sentido:+.0f}"
        if k not in self.secciones:
            self.secciones[k] = seccion(serie, dims, sentido)
        forma = {"W": "I", "RD": "R", "OR": "B"}.get(serie, "C")
        self.barra(a, b, tipo, dims["d"] / 1000, ancho_total(serie, dims), dvec, forma)
        self.barras[-1]["k"] = k
        self.barras[-1]["pf"] = nombre if serie not in ("2CF_C", "2CF_E", "2L") else "2 " + nombre
        if grupo:
            self.barras[-1]["gr"] = grupo
        return self.barras[-1]

    def solido(self, a, b, tipo, ancho, alto, dvec=(1.0, 0.0, 0.0)):
        """Prisma macizo (zapatas, dados, placas grandes)."""
        k = f"solido|{ancho:.3f}x{alto:.3f}"
        if k not in self.secciones:
            self.secciones[k] = [[[-ancho / 2, -alto / 2], [ancho / 2, -alto / 2], [ancho / 2, alto / 2],
                                  [-ancho / 2, alto / 2]]]
        self.barra(a, b, tipo, alto, ancho, list(dvec), "B")
        self.barras[-1]["k"] = k
        return self.barras[-1]

    # ------------------------------------------------------------ envolvente
    def cara(self, v, grupo, zona="", ctx=False, z2=None, rgb=None):
        c = {"v": [[round(c, 4) for c in p] for p in v], "g": grupo, "z": zona, "ctx": ctx}
        if z2 is not None:
            c["z2"] = z2           # zona para la dirección opuesta (θ = 180°) cuando las letras cambian de cara
        if rgb:
            c["rgb"] = rgb         # color propio (aberturas, piso): no se pinta con presión
        self.caras.append(c)

    def cuadricula(self, p00, p10, p01, p11, nu, nv, grupo, zona="", ctx=False, z2=None):
        """Cuadrilátero bilineal subdividido en nu × nv caras."""
        for i in range(nu):
            for j in range(nv):
                u0, u1, v0, v1 = i / nu, (i + 1) / nu, j / nv, (j + 1) / nv

                def P(u, v):
                    a = _lerp(p00, p10, u)
                    b = _lerp(p01, p11, u)
                    return _lerp(a, b, v)
                self.cara([P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1)], grupo, zona, ctx, z2)

    def muro(self, a, b, z_top, paso, grupo, zona="", z0=0.0, quiebres=(), z2=None):
        """Muro vertical entre los puntos de planta a y b, con borde superior z_top(t)."""
        L = math.dist(a[:2], b[:2])
        cortes = sorted({0.0, 1.0} | {t for t in quiebres if 0 < t < 1})
        for t0, t1 in zip(cortes, cortes[1:]):
            n = _div(L * (t1 - t0), paso)
            for i in range(n):
                ta, tb = t0 + (t1 - t0) * i / n, t0 + (t1 - t0) * (i + 1) / n
                pa = [a[0] + (b[0] - a[0]) * ta, a[1] + (b[1] - a[1]) * ta]
                pb = [a[0] + (b[0] - a[0]) * tb, a[1] + (b[1] - a[1]) * tb]
                za, zb = z_top(min(ta + 1e-7, 1.0)), z_top(max(tb - 1e-7, 0.0))
                nv = _div(max(za, zb) - z0, paso)
                self.cuadricula([pa[0], pa[1], z0], [pb[0], pb[1], z0], [pa[0], pa[1], za], [pb[0], pb[1], zb],
                                1, nv, grupo, zona, z2=z2)

    # ------------------------------------------------------------ estructura
    def barra(self, a, b, tipo, d, bf, dvec, forma="I"):
        self.barras.append({"a": [round(c, 4) for c in a], "b": [round(c, 4) for c in b], "t": tipo,
                            "s": [round(d, 3), round(bf, 3)], "dv": [round(c, 4) for c in dvec], "f": forma})

    def polilinea(self, pts, tipo, d, bf, dvec, forma="I"):
        for a, b in zip(pts, pts[1:]):
            self.barra(a, b, tipo, d, bf, dvec(a, b) if callable(dvec) else dvec, forma)

    def conexion(self, tipo, p, **datos):
        self.conexiones.append({"t": tipo, "p": [round(c, 4) for c in p], **datos})

    # ------------------------------------------------------------ salida
    def caja(self):
        pts = [p for c in self.caras for p in c["v"]] + [p for b in self.barras for p in (b["a"], b["b"])]
        if not pts:
            return [[0, 0, 0], [1, 1, 1]]
        return [[min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]]


def _perp_xz(a, b):
    """Dirección del peralte para una viga en un plano vertical: normal al eje, hacia arriba."""
    dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    L = math.sqrt(dx * dx + dy * dy + dz * dz) or 1.0
    t = (dx / L, dy / L, dz / L)
    up = (0.0, 0.0, 1.0)
    k = up[0] * t[0] + up[1] * t[1] + up[2] * t[2]
    v = (up[0] - k * t[0], up[1] - k * t[1], up[2] - k * t[2])
    m = math.sqrt(sum(c * c for c in v)) or 1.0
    return [c / m for c in v]


def _ejes(L, sep, defecto):
    s = sep if sep and sep > 0 else defecto
    n = max(1, int(round(L / s)))
    return [L * i / n for i in range(n + 1)]


# ======================================================================= construcciones cerradas
def _cabana_a(dib, e):
    """Cabaña tipo A: dos faldones hasta el piso, testeros triangulares, piso de madera sobre pilotes,
    terraza al frente (y < 0), tapanco opcional y marcos «A» con largueros."""
    a, L, hp, hc = dib["ancho"], dib["largo"], dib["ha"], dib["hc"]
    H = hc - hp
    paso = max(min(a, L, H) / 10, 0.5)
    g = math.atan2(H, a / 2)
    sg, cg = math.sin(g), math.cos(g)
    zt = lambda x, y=None: hp + H * (1 - abs(x - a / 2) / (a / 2))
    # faldones (cubierta) subdivididos a lo largo de y y sobre la pendiente
    Ls = math.hypot(a / 2, H)
    nu, nv = _div(L, paso), _div(Ls, paso)
    e.cuadricula([0, 0, hp], [0, L, hp], [a / 2, 0, hc], [a / 2, L, hc], nu, nv, "Cubierta")
    e.cuadricula([a, 0, hp], [a, L, hp], [a / 2, 0, hc], [a / 2, L, hc], nu, nv, "Cubierta")
    # testeros triangulares por franjas horizontales
    nz = _div(H, paso)
    abiertos = set(dib.get("testeros_abiertos") or [])
    for yw, grupo, m_ in ((0.0, "Testero y = 0", "y0"), (L, "Testero y = largo", "y1")):
        if m_ in abiertos:
            # testero abierto: sin superficie, sólo el contorno y la leyenda
            for p0, p1 in (([0, yw, hp], [a, yw, hp]), ([a, yw, hp], [a / 2, yw, hc]), ([a / 2, yw, hc], [0, yw, hp])):
                e.lineas.append([p0, p1, "#c2410c"])
            e.cotas.append({"p": [a / 2, yw, hp + H * 0.3], "t": "Testero abierto (sin carga)", "c": "#c2410c"})
            continue
        for k in range(nz):
            z0, z1 = hp + H * k / nz, hp + H * (k + 1) / nz
            h0, h1 = a / 2 * (1 - (z0 - hp) / H), a / 2 * (1 - (z1 - hp) / H)
            m = max(1, _div(2 * h0, paso))
            for i in range(m):
                t0, t1 = i / m, (i + 1) / m
                xb0, xb1 = a / 2 - h0 + 2 * h0 * t0, a / 2 - h0 + 2 * h0 * t1
                xt0, xt1 = a / 2 - h1 + 2 * h1 * t0, a / 2 - h1 + 2 * h1 * t1
                if h1 < 1e-9:
                    e.cara([[xb0, yw, z0], [xb1, yw, z0], [a / 2, yw, z1]], grupo)
                else:
                    e.cara([[xb0, yw, z0], [xb1, yw, z0], [xt1, yw, z1], [xt0, yw, z1]], grupo)
    # piso de la cabaña y terraza (madera), a la altura del piso
    ter = float(dib.get("terraza") or 0)
    madera = "#b98b57"
    e.cara([[-0.15, -0.15 if ter <= 0 else 0.0, hp - 0.01], [a + 0.15, -0.15 if ter <= 0 else 0.0, hp - 0.01],
            [a + 0.15, L + 0.15, hp - 0.01], [-0.15, L + 0.15, hp - 0.01]], "Piso de madera", ctx=True, rgb=madera)
    if ter > 0:
        e.cara([[-0.15, -ter, hp - 0.01], [a + 0.15, -ter, hp - 0.01], [a + 0.15, 0.0, hp - 0.01],
                [-0.15, 0.0, hp - 0.01]], "Terraza", ctx=True, rgb="#c99c66")
        for k in range(1, int(ter / 0.15)):
            yk = -k * 0.15
            e.lineas.append([[-0.15, yk, hp], [a + 0.15, yk, hp], "#8a6236"])
        # barandal de la terraza
        for p0, p1 in (([-0.15, -ter], [a + 0.15, -ter]), ([-0.15, -ter], [-0.15, 0.0]), ([a + 0.15, -ter], [a + 0.15, 0.0])):
            e.lineas.append([[p0[0], p0[1], hp + 0.95], [p1[0], p1[1], hp + 0.95], "#1f4e79"])
            n_ = max(2, int(math.dist(p0, p1) / 1.2) + 1)
            for i in range(n_):
                t = i / (n_ - 1)
                q = [p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t]
                e.lineas.append([[q[0], q[1], hp], [q[0], q[1], hp + 0.95], "#1f4e79"])
    # pilotes (y los de la terraza)
    pil = [tuple(p) for p in dib.get("pilotes") or []]
    if ter > 0 and pil:
        xs_p = sorted({round(x, 4) for x, _ in pil})
        pil += [(x, -ter + 0.15) for x in xs_p]
    dp = 0.25
    for x, y in pil:
        xx = min(max(x, dp / 2), a - dp / 2)
        e.barra([xx, y, 0.0], [xx, y, hp - 0.03], "Pilote", dp, dp, [1, 0, 0], "R")
        e.conexion("base", [xx, y, 0.0], d=dp, bf=dp)
    # vigas de piso sobre los pilotes (a lo largo de x en cada eje y)
    for y in sorted({y for _, y in pil}):
        e.barra([0.0, y, hp - 0.12], [a, y, hp - 0.12], "Viga de piso", 0.18, 0.09, [0, 0, 1], "B")
    # marcos «A» en cada eje y
    ys = list(dib.get("ejes_y") or [0.0, L])
    dr = 0.20                                    # peralte del par (viga inclinada)
    off = dr / 2 + 0.06
    izq = lambda f: [f * a / 2 + sg * off, 0, hp + f * H - cg * off]
    der = lambda f: [a - f * a / 2 - sg * off, 0, hp + f * H - cg * off]
    ht = float(dib.get("h_tapanco") or 0)
    lt = float(dib.get("largo_tapanco") or 0)
    for y0 in ys:
        y = min(max(y0, 0.06), L - 0.06)
        A0, A1 = izq(0.0), izq(1.0)
        B0, B1 = der(0.0), der(1.0)
        for P0, P1 in ((A0, A1), (B0, B1)):
            pa, pb = [P0[0], y, P0[2]], [P1[0], y, P1[2]]
            e.barra(pa, pb, "Viga de marco", dr, 0.10, _perp_xz(pa, pb), "B")
        if 0 < ht < H * 0.8:
            f = ht / H
            pa, pb = izq(f), der(f)
            e.barra([pa[0], y, pa[2]], [pb[0], y, pb[2]], "Tirante (tapanco)", 0.20, 0.08, [0, 0, 1], "B")
        e.conexion("cumbrera", [a / 2, y, hc - off], dv=dr, bf=0.10, pend=math.degrees(g))
    if 0 < ht < H * 0.8 and lt > 0:
        f = ht / H
        x0, x1 = izq(f)[0], der(f)[0]
        y0 = max(0.0, L - lt)
        e.cara([[x0, y0, hp + ht + 0.1], [x1, y0, hp + ht + 0.1], [x1, L, hp + ht + 0.1], [x0, L, hp + ht + 0.1]],
               "Tapanco", ctx=True, rgb=madera)
        e.lineas.append([[x0, y0, hp + ht + 1.0], [x1, y0, hp + ht + 1.0], "#1f4e79"])
    # largueros de cubierta sobre los marcos
    sep_l = dib.get("sep_largueros") or 1.0
    n = max(1, int(math.ceil(Ls / sep_l - 1e-9)))
    carga = dib.get("carga_cubierta") == "largueros" or bool(dib.get("cubierta_lineal"))
    dl = 0.10
    for lado in (-1, 1):
        nrm = [lado * sg, 0.0, cg]
        for i in range(n + 1):
            f = i / n
            x = f * a / 2 if lado < 0 else a - f * a / 2
            z = hp + f * H
            px, pz = x - nrm[0] * dl / 2, z - nrm[2] * dl / 2
            e.barra([px, 0.0, pz], [px, L, pz], "Larguero de cubierta", dl, 0.05, nrm, "C")
            b_ = e.barras[-1]
            if carga:
                b_["trib"] = round(Ls / n * (0.5 if i in (0, n) else 1.0), 4)
                b_["xs"] = x - 1e-6 if lado < 0 else x + 1e-6
    # parteluces y travesaño del cristal de los testeros
    npl = int(dib.get("parteluces") or 0)
    for yw in [y for y, m_ in ((-0.03, "y0"), (L + 0.03, "y1")) if m_ not in abiertos]:
        for i in range(1, npl + 1):
            x = a * i / (npl + 1)
            e.lineas.append([[x, yw, hp], [x, yw, zt(x)], "#334155"])
        if 0 < ht < H:
            hw = a / 2 * (1 - ht / H)
            e.lineas.append([[a / 2 - hw, yw, hp + ht], [a / 2 + hw, yw, hp + ht], "#334155"])
    # cotas
    o = max(0.8, 0.08 * max(a, L))
    e.cotas.append({"a": [0, 0, 0], "b": [a, 0, 0], "o": [0, -o - ter, 0], "t": f"A. base {a:.2f} m"})
    e.cotas.append({"a": [a, 0, 0], "b": [a, L, 0], "o": [o, 0, 0], "t": f"B. profundidad {L:.2f} m"})
    e.cotas.append({"a": [a / 2, L, hp], "b": [a / 2, L, hc], "o": [0, o, 0], "t": f"H. altura {H:.2f} m sobre el piso"})
    e.cotas.append({"a": [a, L, 0], "b": [a, L, hp], "o": [o * 0.6, o * 0.6, 0], "t": f"D. piso {hp:.2f} m"})
    e.cotas.append({"p": [a * 0.2, -0.2, hp + H * 0.45], "t": f"E. pendiente {math.degrees(g):.1f}°"})
    if ter > 0:
        e.cotas.append({"a": [-0.15, -ter, hp], "b": [-0.15, 0, hp], "o": [-o * 0.6, 0, 0], "t": f"Terraza {ter:.2f} m"})
    return {"tipo": "cabana_a", "ancho": a, "largo": L, "ha": hp, "hc": hc, "eje": [a / 2, L / 2, (hp + hc) / 2]}


def _edificio(dib, e):
    if dib.get("forma_a"):
        return _cabana_a(dib, e)
    a, L, ha, hc, techo = dib["ancho"], dib["largo"], dib["ha"], dib["hc"], dib["techo"]
    lado = dib.get("lado_alto", "x1")
    paso = max(min(a, L) / 14, 1.0)

    def zt(x, y=None):
        if techo == "plano":
            return ha
        if techo == "un_agua":
            t = x / a if lado == "x1" else 1 - x / a
            return ha + (hc - ha) * t
        zx = ha + (hc - ha) * (1 - abs(x - a / 2) / (a / 2))
        if techo == "cuatro_aguas" and y is not None:
            zy = ha + (hc - ha) * min(1.0, min(y, L - y) / (a / 2))
            return min(zx, zy)
        return zx

    # muros
    e.muro([0, 0], [0, L], lambda t: zt(0, t * L), paso, "Muro x = 0")
    e.muro([a, L], [a, 0], lambda t: zt(a, (1 - t) * L), paso, "Muro x = claro")
    e.muro([a, 0], [0, 0], lambda t: zt((1 - t) * a, 0.0), paso, "Testero y = 0", quiebres=(0.5,))
    e.muro([0, L], [a, L], lambda t: zt(t * a, L), paso, "Testero y = largo", quiebres=(0.5,))
    # cubierta (campo de alturas)
    xs = sorted({a * i / _div(a, paso) for i in range(_div(a, paso) + 1)} | ({a / 2} if techo != "un_agua" else set()))
    ny = _div(L, paso)
    ys = sorted({L * j / ny for j in range(ny + 1)} | ({min(a / 2, L / 2), max(L - a / 2, L / 2)}
                                                       if techo == "cuatro_aguas" else set()))
    for x0, x1 in zip(xs, xs[1:]):
        for y0, y1 in zip(ys, ys[1:]):
            p = [[x0, y0, zt(x0, y0)], [x1, y0, zt(x1, y0)], [x1, y1, zt(x1, y1)], [x0, y1, zt(x0, y1)]]
            if techo == "cuatro_aguas":
                e.cara([p[0], p[1], p[2]], "Cubierta")
                e.cara([p[0], p[2], p[3]], "Cubierta")
            else:
                e.cara(p, "Cubierta")
    if dib.get("hp", 0) > 0:
        hp = dib["hp"]
        for (p0, p1) in (([0, 0], [a, 0]), ([a, 0], [a, L]), ([a, L], [0, L]), ([0, L], [0, 0])):
            z0a, z0b = zt(p0[0], p0[1]), zt(p1[0], p1[1])
            e.cara([[p0[0], p0[1], z0a], [p1[0], p1[1], z0b], [p1[0], p1[1], z0b + hp], [p0[0], p0[1], z0a + hp]],
                   "Parapeto", ctx=True)

    # aberturas, block, piso y cotas; estructura con los perfiles elegidos (marco laminado o armadura)
    from . import estructura
    estructura.extras(dib, e, zt)
    if techo != "cuatro_aguas":
        e.plano = estructura.nave(dib, e, zt)
        return {"tipo": "nave", "ancho": a, "largo": L, "ha": ha, "hc": hc, "marco": e.plano["tipo"]}
    # techo a cuatro aguas: estructura esquemática de marcos laminados
    dcol = dib.get("col_d") or min(max(0.30, round(a / 45, 2)), 1.0)
    dvig = min(max(0.30, round(a / 55, 2)), 0.9)
    bf = dib.get("col_bf") or min(max(0.15, round(dcol * 0.45, 2)), 0.40)
    ys_m = dib.get("ejes_y") or _ejes(L, dib.get("sep_marcos"), 7.5)
    xs_t = dib.get("ejes_x") or _ejes(a, dib.get("sep_col_testero"), 6.0)
    ty, tx = dib.get("trib_y") or [], dib.get("trib_x") or []
    col = dib.get("carga_muros") == "columnas"
    quiebre = [0.0, a] if techo in ("plano", "un_agua") else [0.0, a / 2, a]
    for k, y in enumerate(ys_m):
        for xw, nx in ((0.0, -1.0), (a, 1.0)):
            e.barra([xw, y, 0], [xw, y, zt(xw, y)], "Columna", dcol, bf, [1, 0, 0])
            if col and k < len(ty):
                e.barras[-1]["col"] = [[[nx, 0.0, 0.0], round(ty[k], 4)]]
                # columnas de esquina: también reciben la carga del testero
                if (k == 0 or k == len(ys_m) - 1) and tx:
                    j = 0 if xw == 0 else len(tx) - 1
                    if (xw == 0 and xs_t[0] <= 1e-6) or (xw == a and xs_t[-1] >= a - 1e-6):
                        e.barras[-1]["col"].append([[0.0, -1.0 if k == 0 else 1.0, 0.0], round(tx[j], 4)])
        if techo == "cuatro_aguas":
            xs_r = sorted({0.0, a / 2, a} | {a * i / 8 for i in range(9)})
        else:
            xs_r = quiebre
        pts = [[x, y, zt(x, y)] for x in xs_r]
        e.polilinea(pts, "Viga de marco", dvig, bf, _perp_xz)
        for x in (0.0, a):
            e.conexion("base", [x, y, 0.0], d=dcol, bf=bf, eje="x", marco=k + 1)
        e.conexion("rodilla", [0.0, y, zt(0, y)], d=dcol, bf=bf, dv=dvig, pend=_pend(pts[0], pts[1]), lado=1,
                   marco=k + 1)
        e.conexion("rodilla", [a, y, zt(a, y)], d=dcol, bf=bf, dv=dvig, pend=_pend(pts[-1], pts[-2]), lado=-1,
                   marco=k + 1)
        if techo in ("dos_aguas", "cuatro_aguas") and zt(a / 2, y) > ha + 1e-6:
            e.conexion("cumbrera", [a / 2, y, zt(a / 2, y)], dv=dvig, bf=bf,
                       pend=math.degrees(math.atan((zt(a / 2, y) - zt(0, y)) / (a / 2))), marco=k + 1)
    # columnas de testero
    for y, ny in ((0.0, -1.0), (L, 1.0)):
        for j, x in enumerate(xs_t):
            if x <= 1e-6 or x >= a - 1e-6:
                continue                                  # las esquinas son columnas de marco
            e.barra([x, y, 0], [x, y, zt(x, y)], "Columna de testero", dib.get("col_d") or 0.25,
                    dib.get("col_bf") or 0.15, [0, 1, 0])
            if col and j < len(tx):
                e.barras[-1]["col"] = [[[0.0, ny, 0.0], round(tx[j], 4)]]
    # largueros de cubierta y de muro
    g = math.atan((hc - ha) / (a / 2 if techo != "un_agua" else a)) if hc > ha else 0.0
    sep_l = dib.get("sep_largueros") or 1.5
    for x0, x1 in ((0.0, a / 2), (a / 2, a)) if techo not in ("plano", "un_agua") else ((0.0, a),):
        Ls = (x1 - x0) / math.cos(g)
        n = max(2, int(math.ceil(Ls / sep_l - 1e-9))) if not dib.get("cubierta_lineal") else \
            max(1, int(math.ceil(Ls / sep_l - 1e-9)))
        for i in range(n + 1):
            x = x0 + (x1 - x0) * i / n
            trib = Ls / n * (0.5 if i in (0, n) else 1.0)
            y0, y1 = 0.0, L
            if techo == "cuatro_aguas":
                t = (zt(x) - ha) / (hc - ha) if hc > ha else 0
                y0, y1 = t * a / 2, L - t * a / 2
                if y1 - y0 < 0.1:
                    continue
            e.barra([x, y0, zt(x, y0) + dvig / 2], [x, y1, zt(x, y1) + dvig / 2], "Larguero de cubierta", 0.20, 0.07,
                    [0, 0, 1], "C")
            if techo != "cuatro_aguas":
                xc = x - 1e-6 if x1 <= a / 2 + 1e-9 and techo not in ("plano", "un_agua") else x + 1e-6
                e.barras[-1]["trib"] = round(trib, 4)
                e.barras[-1]["xs"] = xc          # abscisa para la normal (faldón al que pertenece)
    lm = dib.get("largueros_muro") or ({"sep": 1.5} if dib.get("muros_lineal") else None)
    if lm:
        _largueros_muro_3d(e, [((0.0, 0.0), (0.0, L), (-1.0, 0.0, 0.0), lambda s: zt(0.0, s)),
                               ((a, 0.0), (a, L), (1.0, 0.0, 0.0), lambda s: zt(a, s)),
                               ((0.0, 0.0), (a, 0.0), (0.0, -1.0, 0.0), lambda s: zt(s, 0.0)),
                               ((0.0, L), (a, L), (0.0, 1.0, 0.0), lambda s: zt(s, L))], lm["sep"])
    else:
        for zz in [ha * i / max(2, int(ha / 1.8)) for i in range(1, max(2, int(ha / 1.8)))]:
            for x in (0.0, a):
                e.barra([x, 0, zz], [x, L, zz], "Larguero de muro", 0.15, 0.06, [1 if x == 0 else -1, 0, 0], "C")
    if dib.get("vigas_perimetrales") == "principales":
        # vigas principales en el perímetro (aleros); los largueros de cubierta se apoyan encima
        for x in (0.0, a):
            e.barra([x, 0.0, zt(x, 0.0)], [x, L, zt(x, L)], "Viga perimetral", dvig, bf, [0, 0, 1])
    # contraventeos en el primer y último entreeje
    for y0, y1 in ((ys_m[0], ys_m[1]), (ys_m[-2], ys_m[-1])) if len(ys_m) > 2 else ():
        for x in (0.0, a):
            e.barra([x, y0, 0], [x, y1, zt(x, y1)], "Contraviento", 0.025, 0.025, [1, 0, 0], "R")
            e.barra([x, y1, 0], [x, y0, zt(x, y0)], "Contraviento", 0.025, 0.025, [1, 0, 0], "R")
        for xa, xb in zip(quiebre, quiebre[1:]):
            e.barra([xa, y0, zt(xa, y0)], [xb, y1, zt(xb, y1)], "Contraviento", 0.025, 0.025, [0, 0, 1], "R")
            e.barra([xa, y1, zt(xa, y1)], [xb, y0, zt(xb, y0)], "Contraviento", 0.025, 0.025, [0, 0, 1], "R")
    return {"tipo": "nave", "ancho": a, "largo": L, "ha": ha, "hc": hc}


def _largueros_muro_3d(e, muros, sep):
    """Largueros de muro con carga lineal: muros = [(p0, p1, normal, altura(s))], s a lo largo de p0 → p1."""
    from .largueros_muro import niveles, _extension
    for p0, p1, n, H in muros:
        L = math.dist(p0, p1)
        if L <= 0:
            continue
        Hmax = max(H(L * j / 100) for j in range(101))
        ux, uy = (p1[0] - p0[0]) / L, (p1[1] - p0[1]) / L
        for z, lo, hi in niveles(Hmax, sep):
            ext = _extension(H, L, z)
            if not ext:
                continue
            s0, s1 = ext
            e.barra([p0[0] + ux * s0, p0[1] + uy * s0, z], [p0[0] + ux * s1, p0[1] + uy * s1, z], "Larguero de muro",
                    0.15, 0.06, [-n[0], -n[1], 0.0], "C")
            e.barras[-1]["girt"] = [[list(n), round(hi - lo, 4)]]


def _pend(a, b):
    dx = math.hypot(b[0] - a[0], b[1] - a[1])
    return math.degrees(math.atan2(b[2] - a[2], dx)) if dx else 0.0


def _arco(dib, e):
    D, B, h, rc = dib["d"], dib["b"], dib["h"], dib["rc"]
    R = ((D / 2) ** 2 + rc ** 2) / (2 * rc)
    zc = h + rc - R
    zt = lambda x: zc + math.sqrt(max(R * R - (x - D / 2) ** 2, 0.0))
    paso = max(min(D, B) / 14, 0.8)
    nx = max(16, _div(D, paso))
    xs = [D * i / nx for i in range(nx + 1)]
    ny = _div(B, paso)
    if h > 0:
        e.muro([0, 0], [0, B], lambda t: h, paso, "Muro x = 0")
        e.muro([D, B], [D, 0], lambda t: h, paso, "Muro x = d")
    e.muro([D, 0], [0, 0], lambda t: zt((1 - t) * D), paso, "Testero y = 0", quiebres=[i / nx for i in range(1, nx)])
    e.muro([0, B], [D, B], lambda t: zt(t * D), paso, "Testero y = b", quiebres=[i / nx for i in range(1, nx)])
    for x0, x1 in zip(xs, xs[1:]):
        e.cuadricula([x0, 0, zt(x0)], [x1, 0, zt(x1)], [x0, B, zt(x0)], [x1, B, zt(x1)], 1, ny, "Cubierta")
    d = max(0.25, round(D / 45, 2))
    col = dib.get("carga_muros") == "columnas"
    ty, tx = dib.get("trib_y") or [], dib.get("trib_x") or []
    dc, bc = dib.get("col_d") or d, dib.get("col_bf") or 0.2
    for k, y in enumerate(dib.get("ejes_y") or _ejes(B, None, 6.0)):
        pts = [[x, y, zt(x)] for x in xs]
        if h > 0:
            for xw, nx in ((0.0, -1.0), (D, 1.0)):
                e.barra([xw, y, 0], [xw, y, h], "Columna", dc, bc, [1, 0, 0])
                if col and k < len(ty):
                    e.barras[-1]["col"] = [[[nx, 0.0, 0.0], round(ty[k], 4)]]
        e.polilinea(pts, "Arco", d, 0.2, _perp_xz)
        e.conexion("base", [0, y, 0], d=d, bf=0.2, eje="x", marco=k + 1)
        e.conexion("base", [D, y, 0], d=d, bf=0.2, eje="x", marco=k + 1)
    for y, ny in ((0.0, -1.0), (B, 1.0)):
        for j, x in enumerate(dib.get("ejes_x") or []):
            if x <= 1e-6 or x >= D - 1e-6:
                continue
            e.barra([x, y, 0], [x, y, zt(x)], "Columna de testero", dib.get("col_d") or 0.25, dib.get("col_bf") or 0.15,
                    [0, 1, 0])
            if col and j < len(tx):
                e.barras[-1]["col"] = [[[0.0, ny, 0.0], round(tx[j], 4)]]
    lm = dib.get("largueros_muro") or ({"sep": 1.5} if dib.get("muros_lineal") else None)
    if lm:
        muros = [((0.0, 0.0), (D, 0.0), (0.0, -1.0, 0.0), lambda s: zt(min(max(s, 1e-6), D - 1e-6))),
                 ((0.0, B), (D, B), (0.0, 1.0, 0.0), lambda s: zt(min(max(s, 1e-6), D - 1e-6)))]
        if h > 0:
            muros = [((0.0, 0.0), (0.0, B), (-1.0, 0.0, 0.0), lambda s: h),
                     ((D, 0.0), (D, B), (1.0, 0.0, 0.0), lambda s: h)] + muros
        _largueros_muro_3d(e, muros, lm["sep"])
    if dib.get("vigas_perimetrales") == "principales":
        for x in (0.0, D):
            e.barra([x, 0.0, zt(min(max(x, 1e-6), D - 1e-6))], [x, B, zt(min(max(x, 1e-6), D - 1e-6))],
                    "Viga perimetral", d, 0.2, [0, 0, 1])
    if dib.get("cubierta_lineal") or dib.get("carga_cubierta") == "largueros":
        phi = math.asin(min(1.0, (D / 2) / R))
        S = 2 * R * phi
        m = max(1, int(math.ceil(S / (dib.get("sep_largueros") or 1.5) - 1e-9)))
        for i in range(m + 1):
            an = -phi + 2 * phi * i / m
            n = [math.sin(an), 0.0, math.cos(an)]
            p = [D / 2 + (R + d / 2) * math.sin(an), 0.0, zc + (R + d / 2) * math.cos(an)]
            e.barra(p, [p[0], B, p[2]], "Larguero de cubierta", 0.15, 0.06, n, "C")
            e.barras[-1]["trib"] = round(S / m * (0.5 if i in (0, m) else 1.0), 4)
            e.barras[-1]["xs"] = D / 2 + R * math.sin(an)
    else:
        for x in xs[1:-1:2]:
            e.barra([x, 0, zt(x) + d / 2], [x, B, zt(x) + d / 2], "Larguero de cubierta", 0.15, 0.06, [0, 0, 1], "C")
    return {"tipo": "arco"}


def _multiples(dib, e, sierra=False):
    n, d, ha, hc, L = dib["n"], dib["d"], dib["ha"], dib["hc"], dib.get("largo", 40.0)
    W = n * d
    paso = max(min(W, L) / 16, 1.0)
    if sierra:
        def zt(x):
            k = min(int(x / d), n - 1)
            return ha + (hc - ha) * (x - k * d) / d
        qs = []
    else:
        def zt(x):
            k = min(int(x / d), n - 1)
            u = x - k * d
            return ha + (hc - ha) * (1 - abs(u - d / 2) / (d / 2))
        qs = [(k * d + d / 2) / W for k in range(n)] + [k * d / W for k in range(1, n)]
    e.muro([0, 0], [0, L], lambda t: ha, paso, "Muro x = 0", zona="a", z2=None if sierra else "s")
    e.muro([W, L], [W, 0], lambda t: ha, paso, "Muro x = ancho", zona="s", z2=None if sierra else "a")
    m = max(4, int(d / paso))
    ny = _div(L, paso)
    for k in range(n):
        if sierra:
            letras = _letras_sierra(n)[k]
            x0, x1 = k * d, (k + 1) * d
            for i in range(m):
                xa, xb = x0 + d * i / m, x0 + d * (i + 1) / m
                e.cuadricula([xa, 0, ha + (hc - ha) * (xa - x0) / d], [xb, 0, ha + (hc - ha) * (xb - x0) / d],
                             [xa, L, ha + (hc - ha) * (xa - x0) / d], [xb, L, ha + (hc - ha) * (xb - x0) / d],
                             1, ny, f"Cara {letras[0]}", zona=letras[0])
            e.cuadricula([x1, 0, ha], [x1, L, ha], [x1, 0, hc], [x1, L, hc], ny, 2, f"Cara {letras[1]}",
                         zona=letras[1])
        else:
            li, ld = ("c", "g") if k == 0 else ("m", "m")
            li2, ld2 = ("g", "c") if k == n - 1 else ("m", "m")       # θ = 180°: letras invertidas (Fig 3.9)
            x0, xm, x1 = k * d, k * d + d / 2, (k + 1) * d
            e.cuadricula([x0, 0, ha], [xm, 0, hc], [x0, L, ha], [xm, L, hc], max(2, m // 2), ny, f"Faldón claro {k + 1}",
                         zona=li, z2=li2)
            e.cuadricula([xm, 0, hc], [x1, 0, ha], [xm, L, hc], [x1, L, ha], max(2, m // 2), ny, f"Faldón claro {k + 1}",
                         zona=ld, z2=ld2)
    qs_all = sorted(set(qs) | {k / n for k in range(1, n)})
    e.muro([W, 0], [0, 0], lambda t: zt((1 - t) * W), paso, "Testero y = 0", zona="lat",
           quiebres=[1 - q for q in qs_all])
    e.muro([0, L], [W, L], lambda t: zt(t * W), paso, "Testero y = L", zona="lat", quiebres=qs_all)
    dd = max(0.3, round(d / 35, 2))
    for y in _ejes(L, None, 7.5):
        for k in range(n + 1):
            x = k * d
            ztop = ha if not sierra or k == 0 else hc
            if k == n:
                ztop = hc if sierra else ha
            e.barra([x, y, 0], [x, y, ztop], "Columna", dd, 0.2, [1, 0, 0])
            e.conexion("base", [x, y, 0], d=dd, bf=0.2, eje="x")
        for k in range(n):
            if sierra:
                e.barra([k * d, y, ha], [(k + 1) * d, y, hc], "Viga de marco", dd, 0.2, _perp_xz([k * d, y, ha],
                                                                                              [(k + 1) * d, y, hc]))
            else:
                a_, m_, b_ = [k * d, y, ha], [k * d + d / 2, y, hc], [(k + 1) * d, y, ha]
                e.polilinea([a_, m_, b_], "Viga de marco", dd, 0.2, _perp_xz)
                e.conexion("cumbrera", m_, dv=dd, bf=0.2, pend=math.degrees(math.atan((hc - ha) / (d / 2))))
    return {"tipo": "multiples"}


def _letras_sierra(n):
    out = []
    for k in range(n):
        if k == 0:
            out.append(("c", "g"))
        elif k == 1 and n > 2:
            out.append(("j", "m" if n > 3 else "x"))
        elif k == n - 1:
            out.append(("x", "y"))
        else:
            out.append(("m", "n"))
    return out


def _aislado(dib, e):
    d, b, h, g, tipo = dib["d"], dib["b"], dib["h"], math.radians(dib["gamma"]), dib["techo"]
    t = math.tan(g)
    if tipo == "un_agua":
        zt = lambda x: h - (x - d / 2) * t      # Fig 3.12(a): borde alto en x = 0 (barlovento para θ = 0°)
    elif tipo == "dos_aguas":
        zt = lambda x: h + (d / 4 - abs(x - d / 2)) * t
    else:
        zt = lambda x: h - (d / 4 - abs(x - d / 2)) * t
    paso = max(min(d, b) / 14, 0.5)
    nx = _div(d, paso)
    xs = sorted({d * i / nx for i in range(nx + 1)} | {d / 2})
    ny = _div(b, paso)
    for x0, x1 in zip(xs, xs[1:]):
        e.cuadricula([x0, 0, zt(x0)], [x1, 0, zt(x1)], [x0, b, zt(x0)], [x1, b, zt(x1)], 1, ny, "Cubierta")
    dc = max(0.25, round(d / 40, 2))
    pts_x = [0.08 * d, 0.92 * d] if tipo != "invertido" else [d / 2]
    for y in _ejes(b, None, 6.0):
        for x in pts_x:
            e.barra([x, y, 0], [x, y, zt(x) - dc / 2], "Columna", dc, 0.2, [1, 0, 0])
            e.conexion("base", [x, y, 0], d=dc, bf=0.2, eje="x")
        e.polilinea([[x, y, zt(x) - dc / 2] for x in ([0, d / 2, d] if tipo != "un_agua" else [0, d])],
                    "Viga", dc, 0.18, _perp_xz)
    if dib.get("carga_cubierta") == "largueros":
        sep = dib.get("sep_largueros") or 1.5
        caras = [(0.0, d)] if tipo == "un_agua" else [(0.0, d / 2), (d / 2, d)]
        for x0, x1 in caras:
            Ls = (x1 - x0) / math.cos(g)
            m = max(1, int(math.ceil(Ls / sep - 1e-9)))
            for i in range(m + 1):
                x = x0 + (x1 - x0) * i / m
                e.barra([x, 0, zt(x) - 0.08], [x, b, zt(x) - 0.08], "Larguero", 0.15, 0.06, [0, 0, 1], "C")
                e.barras[-1]["trib"] = round(Ls / m * (0.5 if i in (0, m) else 1.0), 4)
                e.barras[-1]["xs"] = x - 1e-6 if (x1 <= d / 2 + 1e-9 and tipo != "un_agua") else x + 1e-6
    else:
        for x in xs[::2]:
            e.barra([x, 0, zt(x) - 0.08], [x, b, zt(x) - 0.08], "Larguero", 0.15, 0.06, [0, 0, 1], "C")
    return {"tipo": "aislado"}


def _voladizo(dib, e):
    Lv, h, b = dib["Lv"], dib["h"], dib["b"]
    paso = max(min(Lv, b) / 10, 0.3)
    # x: distancia desde el borde libre (0) hacia el apoyo (Lv); el muro está en x = Lv
    e.cuadricula([0, 0, h], [Lv, 0, h], [0, b, h], [Lv, b, h], _div(Lv, paso), _div(b, paso), "Voladizo")
    hm = h + max(1.5, 0.3 * h)
    e.cara([[Lv, 0, 0], [Lv + 0.3, 0, 0], [Lv + 0.3, 0, hm], [Lv, 0, hm]], "Muro", ctx=True)
    e.cara([[Lv, b, 0], [Lv, 0, 0], [Lv, 0, hm], [Lv, b, hm]], "Muro", ctx=True)
    for y in _ejes(b, None, 3.0):
        e.barra([Lv, y, h - 0.1], [0, y, h - 0.1], "Viga en voladizo", 0.2, 0.1, [0, 0, 1])
        e.conexion("empotre", [Lv, y, h - 0.1], dv=0.2, bf=0.1)
    return {"tipo": "voladizo"}


def _letrero(dib, e):
    H, h, b = dib["H"], dib["h"], dib["b"]
    paso = max(min(b, h) / 10, 0.25)
    e.cuadricula([0, 0, H - h], [0, b, H - h], [0, 0, H], [0, b, H], _div(b, paso), _div(h, paso), "Letrero")
    if not dib.get("muro"):
        for y in (0.25 * b, 0.75 * b):
            e.barra([0.25, y, 0], [0.25, y, H], "Poste", max(0.3, round(H / 30, 2)), 0.25, [1, 0, 0])
            e.conexion("base", [0.25, y, 0], d=max(0.3, round(H / 30, 2)), bf=0.25, eje="x")
    return {"tipo": "letrero"}


def _silo(dib, e):
    b, he, ht, el = dib["b"], dib["he"], dib["h_techo"], dib["elevacion"]
    R = b / 2
    n = 36
    nz = max(4, _div(he, max(he / 12, 0.5)))
    z0 = el
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0 = [R + R * math.cos(a0 + math.pi), R + R * math.sin(a0 + math.pi)]
        p1 = [R + R * math.cos(a1 + math.pi), R + R * math.sin(a1 + math.pi)]
        e.cuadricula([p0[0], p0[1], z0], [p1[0], p1[1], z0], [p0[0], p0[1], z0 + he], [p1[0], p1[1], z0 + he],
                     1, nz, "Muro cilíndrico")
        if dib.get("con_techo"):
            for k in range(3):
                r0, r1 = R * (1 - k / 3), R * (1 - (k + 1) / 3)
                za, zb = z0 + he + ht * k / 3, z0 + he + ht * (k + 1) / 3
                q = lambda rr, aa, zz: [R + rr * math.cos(aa + math.pi), R + rr * math.sin(aa + math.pi), zz]
                if k < 2:
                    e.cara([q(r0, a0, za), q(r0, a1, za), q(r1, a1, zb), q(r1, a0, zb)], "Techo")
                else:
                    e.cara([q(r0, a0, za), q(r0, a1, za), [R, R, zb]], "Techo")
        if el > 0:
            e.cara([[R, R, z0], [p1[0], p1[1], z0], [p0[0], p0[1], z0]], "Fondo")
    if el > 0:
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            p = [R + 0.8 * R * math.cos(a), R + 0.8 * R * math.sin(a)]
            e.barra([p[0], p[1], 0], [p[0], p[1], el], "Columna", 0.4, 0.3, [math.cos(a), math.sin(a), 0])
            e.conexion("base", [p[0], p[1], 0], d=0.4, bf=0.3, eje="x")
    return {"tipo": "silo", "eje": [R, R, 0.0]}


def _dinamico(dib, e):
    ax, ay, z = dib["ancho_x"], dib["ancho_y"], dib["z"]
    circ = dib.get("seccion") == "circular"
    paso_h = max(ax, ay) / 8
    if circ:
        R = ax / 2
        n = 32
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p0 = [R + R * math.cos(a0 + math.pi), R + R * math.sin(a0 + math.pi)]
            p1 = [R + R * math.cos(a1 + math.pi), R + R * math.sin(a1 + math.pi)]
            for z0, z1 in zip(z, z[1:]):
                e.cara([[p0[0], p0[1], z0], [p1[0], p1[1], z0], [p1[0], p1[1], z1], [p0[0], p0[1], z1]], "Fachada")
        e.cara([[R + R * math.cos(2 * math.pi * i / n), R + R * math.sin(2 * math.pi * i / n), z[-1]] for i in range(n)],
               "Azotea")
        return {"tipo": "torre", "eje": [R, R, 0]}
    paso = max(z[-1] / 60, 3.0)
    zz = [z[0]]
    for v in z[1:]:
        if v - zz[-1] >= paso - 1e-9 or v == z[-1]:
            zz.append(v)
    for (a, b, nombre) in (([0, 0], [ax, 0], "Fachada y = 0"), ([ax, 0], [ax, ay], "Fachada x = ancho"),
                           ([ax, ay], [0, ay], "Fachada y = ancho"), ([0, ay], [0, 0], "Fachada x = 0")):
        L = math.dist(a, b)
        nu = _div(L, paso_h)
        for i in range(nu):
            pa = _lerp([a[0], a[1], 0], [b[0], b[1], 0], i / nu)
            pb = _lerp([a[0], a[1], 0], [b[0], b[1], 0], (i + 1) / nu)
            for z0, z1 in zip(zz, zz[1:]):
                e.cara([[pa[0], pa[1], z0], [pb[0], pb[1], z0], [pb[0], pb[1], z1], [pa[0], pa[1], z1]], nombre)
    e.cuadricula([0, 0, z[-1]], [ax, 0, z[-1]], [0, ay, z[-1]], [ax, ay, z[-1]], 4, 4, "Azotea")
    for x in _ejes(ax, None, 8.0):
        for y in _ejes(ay, None, 8.0):
            if 0 < x < ax and 0 < y < ay:
                continue
            e.barra([x, y, 0], [x, y, z[-1]], "Columna", 0.6, 0.6, [1, 0, 0], "B")
    return {"tipo": "torre"}


CONSTRUCTORES = {"edificio": _edificio, "arco": _arco, "multiples": lambda d, e: _multiples(d, e, False),
                 "sierra": lambda d, e: _multiples(d, e, True), "aislado": _aislado, "voladizo": _voladizo,
                 "letrero": _letrero, "silo": _silo, "dinamico": _dinamico}


# ======================================================================= presiones
def _presiones_patron(e, pat, eje):
    out = []
    for c in e.caras:
        if c["ctx"]:
            out.append(None)
            continue
        cen, n, A = poligono([tuple(p) for p in c["v"]])
        if A <= 0:
            out.append(None)
            continue
        n = orientar(n, cen, pat.normal_ref, pat.direccion, eje)
        try:
            p = pat.presion(_rel(cen, eje, pat.normal_ref), n)
        except Exception:
            p = None
        out.append(None if p is None else round(p, 2))
    return out


def _presiones_zonas(e, zonas, opuesta=False):
    out = []
    for c in e.caras:
        z = c.get("z2", c["z"]) if opuesta else c["z"]
        out.append(None if c["ctx"] or z not in zonas else round(zonas[z], 2))
    return out


def generar(resultado):
    dib = resultado.dibujo or {}
    t = dib.get("tipo")
    if t not in CONSTRUCTORES:
        return None
    e = Escena()
    info = CONSTRUCTORES[t](dib, e)
    caja = e.caja()
    centro = [(caja[0][i] + caja[1][i]) / 2 for i in range(3)]
    eje = info.get("eje", centro) if t in ("silo",) or info.get("tipo") == "cabana_a" else centro
    patrones, presiones, fuerzas, direcciones = [], {}, {}, {}
    for pat in resultado.patrones:
        if pat.fuerzas_nivel:
            fuerzas[pat.nombre] = [[round(z, 3), round(fx, 1), round(fy, 1)] for z, fx, fy in pat.fuerzas_nivel]
        elif pat.presion is not None:
            presiones[pat.nombre] = _presiones_patron(e, pat, eje)
        else:
            continue
        patrones.append({"nombre": pat.nombre, "descripcion": pat.descripcion})
        direcciones[pat.nombre] = list(pat.direccion)
    lineales = _cargas_lineales(e, resultado, dib)
    # con la carga en largueros / columnas, la superficie correspondiente no se pinta con presión
    oculta = set()
    if dib.get("carga_cubierta") == "largueros" or dib.get("cubierta_lineal"):
        oculta.add("cubierta")
    if dib.get("muros_lineal"):
        oculta.add("muros")
    if oculta:
        for i, c in enumerate(e.caras):
            g = str(c.get("g", ""))
            es = "cubierta" if g.startswith("Cubierta") else "muros" if g.startswith(("Muro", "Testero")) else None
            if es in oculta:
                for arr in presiones.values():
                    if i < len(arr):
                        arr[i] = None
    if t in ("multiples", "sierra"):
        for th, d in dib.get("dirs", {}).items():
            nombre = f"Z{th}"
            zonas = dict(d["zonas"])
            if t == "multiples":
                zonas["lat"] = None
            presiones[nombre] = _presiones_zonas(e, {k: v for k, v in zonas.items() if v is not None},
                                                 opuesta=(t == "multiples" and th == 180))
            patrones.append({"nombre": nombre, "descripcion": f"Zonas de presión θ = {th}° (caso 1)"})
            direcciones[nombre] = [1, 0, 0] if th == 0 else [-1, 0, 0]
    from .combinaciones import nombres_patrones
    et = nombres_patrones([(q["nombre"], q["descripcion"]) for q in patrones])
    for q in patrones:
        q["etiqueta"] = et.get(q["nombre"], q["nombre"])
    return {"caras": e.caras, "barras": e.barras, "conexiones": e.conexiones, "caja": caja, "info": info,
            "secciones": e.secciones, "lineas": e.lineas, "cotas": e.cotas, "plano": e.plano,
            "patrones": patrones, "presiones": presiones, "fuerzas": fuerzas, "direcciones": direcciones,
            "lineales": lineales, "lineal_cubierta": any("trib" in b for b in e.barras),
            "lineal_muros": any("col" in b or "girt" in b for b in e.barras),
            "superficies_sin_presion": sorted(oculta) if oculta else []}


def _cargas_lineales(e, resultado, dib, n_seg=8):
    """w (N/m) por patrón en largueros de cubierta y columnas de muros:
    {patrón: [[índice de barra, [w por tramo], normal]]}."""
    from .csi import _normal_cubierta, _promedio_trib
    out = {}
    cj = e.caja()
    lim = (cj[0][0], cj[1][0], cj[0][1], cj[1][1])
    lar = [(i, b) for i, b in enumerate(e.barras) if "trib" in b or "col" in b or "girt" in b]
    if not lar:
        return out
    for pat in resultado.patrones:
        if pat.presion is None or pat.fuerzas_nivel:
            continue
        filas = []
        for i, b in lar:
            if "trib" in b:
                cargas = [((_normal_cubierta(dib, b["xs"], None) or (0.0, 0.0, 1.0)), b["trib"],
                           pat.presion_largueros or pat.presion)]
            elif "girt" in b:
                cargas = [(tuple(n), t, pat.presion_largueros or pat.presion) for n, t in b["girt"]]
            else:
                cargas = [(tuple(n), t, pat.presion_columnas or pat.presion) for n, t in b["col"]]
            for n, trib, f in cargas:
                ws = []
                for k in range(n_seg):
                    t = (k + 0.5) / n_seg
                    p = [b["a"][j] + (b["b"][j] - b["a"][j]) * t for j in range(3)]
                    try:
                        pz = f(p, n) if "trib" in b or "girt" in b else _promedio_trib(f, p, n, trib, lim)
                    except Exception:
                        pz = None
                    ws.append(None if pz is None else round(pz * trib, 2))
                filas.append([i, ws, [round(c, 4) for c in n]])
        out[pat.nombre] = filas
    return out


def resultantes(resultado):
    """Por patrón: fuerza resultante del viento sobre la envolvente (N, coordenadas del caso) y las presiones
    netas máxima y mínima (Pa). {nombre: {"F": [Fx, Fy, Fz], "pmax", "pmin"}}. Para el reporte."""
    dib = resultado.dibujo or {}
    t = dib.get("tipo")
    out = {}
    for pat in resultado.patrones:
        if pat.fuerzas_nivel:
            out[pat.nombre] = {"F": [sum(f[1] for f in pat.fuerzas_nivel), sum(f[2] for f in pat.fuerzas_nivel), 0.0],
                               "pmax": None, "pmin": None}
    if t not in CONSTRUCTORES:
        return out
    e = Escena()
    info = CONSTRUCTORES[t](dib, e) or {}
    caja = e.caja()
    centro = [(caja[0][i] + caja[1][i]) / 2 for i in range(3)]
    eje = info.get("eje", centro) if t in ("silo",) or info.get("tipo") == "cabana_a" else centro
    caras = []
    for c in e.caras:
        if c["ctx"]:
            continue
        cen, n, A = poligono([tuple(p) for p in c["v"]])
        if A > 0:
            caras.append((cen, n, A))
    for pat in resultado.patrones:
        if pat.presion is None or pat.fuerzas_nivel:
            continue
        F, ps = [0.0, 0.0, 0.0], []
        for cen, n0, A in caras:
            n = orientar(n0, cen, pat.normal_ref, pat.direccion, eje)
            try:
                p = pat.presion(_rel(cen, eje, pat.normal_ref), n)
            except Exception:
                p = None
            if p is None:
                continue
            ps.append(p)
            for i in range(3):
                F[i] -= p * A * n[i]
        out[pat.nombre] = {"F": F, "pmax": max(ps) if ps else None, "pmin": min(ps) if ps else None}
    return out
