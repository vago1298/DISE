"""Estructura de acero de la nave (construcción cerrada) para la vista 3D y los planos 2D.

Tipos de marco (como en eGsteel3D):
  laminado     marco rígido de perfil laminado (columnas y vigas W)
  triangular   armadura triangular: cuerda superior con la pendiente y cuerda inferior horizontal
  paralelas    armadura de cuerdas paralelas (peralte constante)
Opciones: columna central (automática en naves anchas), montantes en cada larguero, diagonales
estándar o invertidas, tensores de largueros, tornapuntas, contraventeos, vigas perimetrales,
zapatas, aberturas (portones, ventanas, celosías, vanos, puertas) y muro de block.

La cubierta y los muros (lámina) están en el plano de la envolvente; los largueros quedan
debajo de la lámina y los marcos debajo de los largueros. Los perfiles son los elegidos en
«Perfiles» (catálogo de viento/perfiles.py); el programa no los dimensiona.
"""
import math

from . import perfiles as PF
from .largueros_muro import niveles, _extension

COLORES_ABERTURA = {"porton": "#8b95a1", "ventana": "#a8d8f5", "celosia": "#86c08a", "vano": "#2b2f36",
                    "puerta": "#8d6e63", "dominante": "#f59e0b"}
NOMBRES_ABERTURA = {"porton": "Portón de cortina", "ventana": "Ventana", "celosia": "Celosía", "vano": "Vano libre",
                    "puerta": "Puerta", "dominante": "Abertura dominante"}


def _n(v):
    m = math.sqrt(sum(c * c for c in v)) or 1.0
    return [c / m for c in v]


def _perp_xz(a, b):
    t = _n([b[0] - a[0], b[1] - a[1], b[2] - a[2]])
    k = t[2]
    return _n([-k * t[0], -k * t[1], 1 - k * t[2]])


def opciones(dib):
    est = dict(dib.get("estructura") or {})
    est.setdefault("tipo_marco", "laminado")
    est.setdefault("peralte_apoyo", 0.40)
    est.setdefault("diagonales", "estandar")
    est.setdefault("montantes_en_largueros", True)
    est.setdefault("columna_central", "auto")
    est.setdefault("claro_col_central", 30.0)
    est.setdefault("tensores", 1)
    est.setdefault("tornapuntas", True)
    est.setdefault("clips", True)
    est.setdefault("zapatas", True)
    est.setdefault("piso", False)
    est.setdefault("altura_block", 0.0)
    est.setdefault("aberturas", [])
    est.setdefault("perfiles", {})
    return est


def tipo_efectivo(dib, est=None):
    est = est or opciones(dib)
    t, techo = est["tipo_marco"], dib.get("techo")
    if techo == "cuatro_aguas":
        return "laminado"
    if techo == "plano" and t == "triangular":
        return "paralelas"
    return t if t in ("laminado", "triangular", "paralelas") else "laminado"


def lleva_columna_central(dib, est=None):
    est = est or opciones(dib)
    m = est["columna_central"]
    return m == "si" or (m == "auto" and dib["ancho"] >= float(est.get("claro_col_central") or 30.0))


def _aberturas(dib, est):
    """[(muro, s0, s1, z0, z1, tipo, nombre)] de las aberturas capturadas y la abertura dominante."""
    out = []
    a, L, ha = dib["ancho"], dib["largo"], dib["ha"]
    longitud = {"x0": L, "x1": L, "y0": a, "y1": a}
    for ab in est.get("aberturas") or []:
        muro = ab.get("muro", "y0")
        if muro not in longitud:
            continue
        n = max(1, int(ab.get("n") or 1))
        an, al = float(ab.get("ancho") or 0), float(ab.get("alto") or 0)
        if an <= 0 or al <= 0:
            continue
        sep = float(ab.get("sep") or 0) or an * 1.5
        s = float(ab.get("x") or 0)
        z0 = float(ab.get("z0") or 0)
        for k in range(n):
            c = s + k * sep
            s0, s1 = max(0.0, c - an / 2), min(longitud[muro], c + an / 2)
            if s1 - s0 > 0.05:
                out.append((muro, s0, s1, z0, z0 + al, ab.get("tipo", "porton"), NOMBRES_ABERTURA.get(ab.get("tipo"), "")))
    d = dib.get("abertura")
    if d and d.get("muro") in longitud:
        an = float(d.get("ancho") or 0) or min(4.0, longitud[d["muro"]] / 3)
        al = float(d.get("alto") or 0) or min(4.0, ha * 0.75)
        c = float(d.get("posicion") or 0)
        out.append((d["muro"], max(0.0, c - an / 2), min(longitud[d["muro"]], c + an / 2), 0.0, al, "dominante",
                    f"Abertura dominante (r = {d.get('r', 0):g})"))
    return out


def _restar(s0, s1, huecos):
    """Tramos de [s0, s1] fuera de los huecos [(h0, h1)]."""
    tramos = [(s0, s1)]
    for h0, h1 in sorted(huecos):
        nuevo = []
        for a, b in tramos:
            if h1 <= a or h0 >= b:
                nuevo.append((a, b))
                continue
            if h0 > a:
                nuevo.append((a, h0))
            if h1 < b:
                nuevo.append((h1, b))
        tramos = nuevo
    return [(a, b) for a, b in tramos if b - a > 0.15]


def _punto_muro(muro, s, z, a, L, off=0.0):
    return {"x0": [-off, s, z], "x1": [a + off, s, z], "y0": [s, -off, z], "y1": [s, L + off, z]}[muro]


def extras(dib, e, zt):
    """Aberturas, muro de block, piso y cotas (para cualquier tipo de techo)."""
    est = opciones(dib)
    a, L, ha, hc = dib["ancho"], dib["largo"], dib["ha"], dib["hc"]
    ab = _aberturas(dib, est)
    for muro, s0, s1, z0, z1, tipo, nombre in ab:
        P = lambda s, z: _punto_muro(muro, s, z, a, L, 0.03)
        col = COLORES_ABERTURA.get(tipo, "#8b95a1")
        e.cara([P(s0, z0), P(s1, z0), P(s1, z1), P(s0, z1)], nombre, ctx=True, rgb=col)
        borde = "#334155" if tipo != "dominante" else "#c2410c"
        for (sa, za), (sb, zb) in (((s0, z0), (s1, z0)), ((s1, z0), (s1, z1)), ((s1, z1), (s0, z1)), ((s0, z1), (s0, z0))):
            e.lineas.append([P(sa, za), P(sb, zb), borde])
        if tipo in ("porton", "dominante", "celosia"):
            paso = 0.15 if tipo == "celosia" else 0.12
            z = z0 + paso
            while z < z1 - 1e-6:
                e.lineas.append([P(s0, z), P(s1, z), "#5b6470" if tipo != "celosia" else "#2f6b34"])
                z += paso
        elif tipo == "ventana":
            e.lineas.append([P((s0 + s1) / 2, z0), P((s0 + s1) / 2, z1), "#334155"])
            e.lineas.append([P(s0, (z0 + z1) / 2), P(s1, (z0 + z1) / 2), "#334155"])
        elif tipo == "puerta":
            e.lineas.append([P(s0 + (s1 - s0) * 0.8, z0 + (z1 - z0) * 0.45), P(s0 + (s1 - s0) * 0.88, z0 + (z1 - z0) * 0.45),
                             "#e5e7eb"])
    hb = float(est.get("altura_block") or 0)
    if hb > 0:
        for muro, Lm in (("x0", L), ("x1", L), ("y0", a), ("y1", a)):
            huecos = [(s0, s1) for m, s0, s1, z0, z1, *_ in ab if m == muro and z0 < hb]
            P = lambda s, z, muro=muro: _punto_muro(muro, s, z, a, L, 0.012)
            z, fila = 0.2, 0
            while z <= hb + 1e-6:
                for s0, s1 in _restar(0.0, Lm, huecos):
                    e.lineas.append([P(s0, z), P(s1, z), "#6b7280"])
                    s = s0 + (0.4 if fila % 2 else 0.8)
                    while s < s1 - 1e-6:
                        e.lineas.append([P(s, z - 0.2), P(s, z), "#9ca3af"])
                        s += 0.8
                z += 0.2
                fila += 1
            for s0, s1 in _restar(0.0, Lm, huecos):
                e.lineas.append([P(s0, hb), P(s1, hb), "#374151"])
    if est.get("piso"):
        e.cara([[0, 0, 0.002], [a, 0, 0.002], [a, L, 0.002], [0, L, 0.002]], "Piso de concreto", ctx=True, rgb="#cfcac0")
    # cotas (como eGsteel3D: A claro, B longitud, C crujía, D altura, E pendiente…)
    off = max(1.0, 0.06 * max(a, L))
    ys = dib.get("ejes_y") or [0.0, L]
    e.cotas.append({"a": [0, 0, 0], "b": [a, 0, 0], "o": [0, -off, 0], "t": f"A. claro {a:.2f} m"})
    e.cotas.append({"a": [a, 0, 0], "b": [a, L, 0], "o": [off, 0, 0], "t": f"B. longitud {L:.2f} m"})
    if len(ys) >= 2:
        e.cotas.append({"a": [0, ys[0], 0], "b": [0, ys[1], 0], "o": [-off * 0.6, 0, 0],
                        "t": f"C. crujía {ys[1] - ys[0]:.2f} m"})
    e.cotas.append({"a": [0, 0, 0], "b": [0, 0, zt(0.0, 0.0)], "o": [-off * 0.6, -off * 0.6, 0],
                    "t": f"D. altura {zt(0.0, 0.0):.2f} m"})
    techo = dib.get("techo")
    if hc > ha + 1e-6:
        xc = a / 2 if techo != "un_agua" else (a if dib.get("lado_alto", "x1") == "x1" else 0.0)
        e.cotas.append({"a": [xc, 0, 0], "b": [xc, 0, hc], "o": [0, -off * 0.6, 0], "t": f"H. cumbrera {hc:.2f} m"})
        run = a / 2 if techo in ("dos_aguas", "cuatro_aguas") else a
        pend = (hc - ha) / run * 100
        xm = run / 2 if techo != "un_agua" or dib.get("lado_alto", "x1") == "x1" else a - run / 2
        e.cotas.append({"p": [xm, -0.2, zt(xm, 0.0) + 0.3], "t": f"E. pendiente {pend:.1f} % ({math.degrees(math.atan(pend / 100)):.1f}°)"})
    vistos, cuenta = set(), {}
    for muro, s0, s1, z0, z1, tipo, nombre in ab:
        k = (muro, tipo, round(s1 - s0, 2), round(z1 - z0, 2))
        cuenta[k] = cuenta.get(k, 0) + 1
    for muro, s0, s1, z0, z1, tipo, nombre in ab:
        clave = (muro, tipo, round(s1 - s0, 2), round(z1 - z0, 2))
        if clave in vistos:
            continue                               # una etiqueta por tipo de abertura en cada muro
        vistos.add(clave)
        P = lambda s, z, muro=muro: _punto_muro(muro, s, z, a, L, 0.05)
        n_ = cuenta[clave]
        e.cotas.append({"p": P((s0 + s1) / 2, z1 + 0.25),
                        "t": f"{n_} × " * (n_ > 1) + f"{nombre} {s1 - s0:.2f}×{z1 - z0:.2f} m", "c": "#475569"})
    return ab


def nave(dib, e, zt):
    """Estructura de acero de la nave a un agua, dos aguas o techo plano. Devuelve los datos del plano."""
    est = opciones(dib)
    a, L, ha, hc, techo = dib["ancho"], dib["largo"], dib["ha"], dib["hc"], dib["techo"]
    tipo = tipo_efectivo(dib, est)
    perf = est["perfiles"]
    # peralte automático de columnas: marco rígido ≈ claro/45; con armadura la columna trabaja menos (≈ claro/90)
    d_auto = dib.get("col_d") or (min(max(0.30, round(a / 45, 2)), 1.0) if tipo == "laminado"
                                  else min(max(0.25, round(a / 90, 2)), 0.45))
    dv_auto = min(max(0.30, round(a / 55, 2)), 0.9)

    def P_(grupo, d=0.3):
        return PF.elegir(perf, grupo, d)
    s_col, s_cc, s_vig = P_("columna", d_auto), P_("columna_central", d_auto), P_("viga", dv_auto)
    s_cs, s_ci, s_mo, s_di = P_("cuerda_sup"), P_("cuerda_inf"), P_("montante"), P_("diagonal")
    s_lc, s_lm, s_ct = P_("larguero_cub"), P_("larguero_muro"), P_("columna_testero")
    s_vp, s_cv, s_te, s_tp = P_("viga_perimetral", dv_auto), P_("contraventeo"), P_("tensor"), P_("tornapunta")
    D = lambda s: s[2]["d"] / 1000
    B = lambda s: PF.ancho_total(s[0], s[2])
    barra = lambda pa, pb, t, s, dv, sentido=1.0, gr=None: e.barra_s(pa, pb, t, s[0], s[1], s[2], dv, sentido, gr)

    g = D(s_lm)                                      # los largueros de muro quedan dentro de la lámina
    dcol, bcol = D(s_col), B(s_col)
    x0c, x1c = g + dcol / 2, a - g - dcol / 2
    d_lc = D(s_lc)
    dos = techo == "dos_aguas"
    lado = dib.get("lado_alto", "x1")
    run = a / 2 if dos else a
    gam = math.atan((hc - ha) / run) if hc > ha and techo != "plano" else 0.0
    cg = math.cos(gam)
    # para las armaduras la cuerda va «acostada»: el peralte del perfil va a lo ancho de la armadura (eje y)
    # y el patín da la altura de la cuerda
    d_sup = D(s_vig) if tipo == "laminado" else B(s_cs)
    h_ci = B(s_ci)
    z_s = lambda x: zt(x) - d_lc - d_sup / (2 * cg)          # eje de la cuerda superior o de la viga
    p0 = float(est.get("peralte_apoyo") or 0.4)
    xe0, xe1 = x0c + dcol / 2, x1c - dcol / 2        # extremos de la armadura (caras de las columnas)
    if tipo == "triangular":
        z_ref = min(z_s(xe0), z_s(xe1)) - p0
        z_i = lambda x: z_ref
    else:
        z_i = lambda x: z_s(x) - p0
    ys_m = list(dib.get("ejes_y") or [L * i / max(1, round(L / 7.5)) for i in range(int(max(1, round(L / 7.5))) + 1)])
    xs_t = list(dib.get("ejes_x") or [])
    ty, tx = dib.get("trib_y") or [], dib.get("trib_x") or []
    col_carga = dib.get("carga_muros") == "columnas"
    yy = lambda y: min(max(y, g + bcol / 2), L - g - bcol / 2)
    central = lleva_columna_central(dib, est) and techo in ("dos_aguas", "plano", "un_agua")

    # ------------------------------------------------------------ largueros de cubierta (posiciones)
    caras = ((0.0, a / 2), (a / 2, a)) if dos else ((0.0, a),)
    sep_l = dib.get("sep_largueros") or 1.5
    largueros = []                                   # (x, trib sobre la pendiente, xs para la normal, normal)
    for x0, x1 in caras:
        Ls = (x1 - x0) / cg
        n = max(1, int(math.ceil(Ls / sep_l - 1e-9)))
        sube = (dos and x1 <= a / 2 + 1e-9) or (not dos and (lado == "x1" or techo == "plano"))
        for i in range(n + 1):
            t = Ls * i / n
            if dos:
                x = x0 + t * cg if sube else x1 - t * cg
            else:
                x = t * cg if lado == "x1" or techo == "plano" else a - t * cg
            trib = Ls / n * (0.5 if i in (0, n) else 1.0)
            if dos:
                nrm = [-math.sin(gam), 0.0, cg] if x < a / 2 - 1e-6 or (abs(x - a / 2) < 1e-6 and x0 < a / 2 - 1e-6) \
                    else [math.sin(gam), 0.0, cg]
            elif techo == "plano":
                nrm = [0.0, 0.0, 1.0]
            else:
                nrm = [-math.sin(gam), 0.0, cg] if lado == "x1" else [math.sin(gam), 0.0, cg]
            xs = x - 1e-6 if (dos and x0 < a / 2 - 1e-6) else x + 1e-6
            largueros.append((x, trib, xs, nrm))
    xs_larg = sorted({round(x, 4) for x, *_ in largueros})

    # ------------------------------------------------------------ nudos de la armadura
    if tipo != "laminado":
        if est.get("montantes_en_largueros", True):
            base = [x for x in xs_larg if xe0 + 0.15 < x < xe1 - 0.15]
        else:
            m = max(2, int(round((xe1 - xe0) / 1.0)))
            base = [xe0 + (xe1 - xe0) * i / m for i in range(1, m)]
        extra = [a / 2] if dos or central else []
        nodos = sorted({round(x, 4) for x in [xe0, xe1] + base + extra})
        limpio = []
        for x in nodos:
            if limpio and x - limpio[-1] < 0.15 and x not in (xe1, round(a / 2, 4)):
                continue
            limpio.append(x)
        nodos = limpio
    else:
        nodos = [x0c, a / 2, x1c] if dos else [x0c, x1c]

    def miembros_armadura():
        """[(tipo, (x, z), (x, z))] en el plano del marco."""
        out = []
        for xa, xb in zip(nodos, nodos[1:]):
            out.append(("Cuerda superior", (xa, z_s(xa)), (xb, z_s(xb))))
            out.append(("Cuerda inferior", (xa, z_i(xa)), (xb, z_i(xb))))
        for x in nodos:
            if z_s(x) - z_i(x) > 0.05:
                out.append(("Montante", (x, z_i(x)), (x, z_s(x))))
        inv = est.get("diagonales") == "invertidas"
        for xa, xb in zip(nodos, nodos[1:]):
            hacia_centro = (xb <= a / 2 + 1e-6) if dos else True
            sube = hacia_centro != inv
            if sube:
                out.append(("Diagonal", (xa, z_s(xa)), (xb, z_i(xb))))
            else:
                out.append(("Diagonal", (xa, z_i(xa)), (xb, z_s(xb))))
        return [m for m in out if math.dist(m[1], m[2]) > 0.03]

    marco_2d = miembros_armadura() if tipo != "laminado" else \
        [("Viga de marco", (xa, z_s(xa)), (xb, z_s(xb))) for xa, xb in zip(nodos, nodos[1:])]
    s_de = {"Cuerda superior": s_cs, "Cuerda inferior": s_ci, "Montante": s_mo, "Diagonal": s_di, "Viga de marco": s_vig}
    sent = {"Cuerda superior": 1.0, "Cuerda inferior": -1.0, "Montante": 1.0, "Diagonal": 1.0, "Viga de marco": 1.0}

    # ------------------------------------------------------------ marcos
    zapata = []
    for k, y0 in enumerate(ys_m):
        y = yy(y0)
        extremo = k in (0, len(ys_m) - 1)
        for xw, xc, nx in ((0.0, x0c, -1.0), (a, x1c, 1.0)):
            ztop = z_s(xc) + d_sup / (2 * cg)
            b_ = barra([xc, y, 0], [xc, y, ztop], "Columna", s_col, [1, 0, 0], gr="columna")
            if col_carga and k < len(ty):
                b_["col"] = [[[nx, 0.0, 0.0], round(ty[k], 4)]]
                if extremo and tx:
                    j = 0 if xw == 0 else len(tx) - 1
                    if (xw == 0 and xs_t and xs_t[0] <= 1e-6) or (xw == a and xs_t and xs_t[-1] >= a - 1e-6):
                        b_["col"].append([[0.0, -1.0 if k == 0 else 1.0, 0.0], round(tx[j], 4)])
            e.conexion("base", [xc, y, 0.0], d=dcol, bf=bcol, eje="x", marco=k + 1, sec=b_["k"], perfil=s_col[1])
            zapata.append((xc, y, dcol, bcol, 1.0))
        for nombre, pa, pb in marco_2d:
            s = s_de[nombre]
            A, Bp = [pa[0], y, pa[1]], [pb[0], y, pb[1]]
            if tipo == "laminado":
                barra(A, Bp, "Viga de marco", s, _perp_xz(A, Bp), gr="viga")
            else:
                barra(A, Bp, nombre, s, [0, 1, 0], sent[nombre], gr={"Cuerda superior": "cuerda_sup",
                      "Cuerda inferior": "cuerda_inf", "Montante": "montante", "Diagonal": "diagonal"}[nombre])
        if central and not (extremo and any(abs(x - a / 2) < 0.5 for x in xs_t)):
            ztc = z_i(a / 2) - h_ci / 2 if tipo != "laminado" else z_s(a / 2) - D(s_vig) / 2
            b_ = barra([a / 2, y, 0], [a / 2, y, ztc], "Columna central", s_cc, [1, 0, 0], gr="columna_central")
            e.conexion("base_central", [a / 2, y, 0.0], d=D(s_cc), bf=B(s_cc), eje="x", marco=k + 1, sec=b_["k"],
                       perfil=s_cc[1])
            zapata.append((a / 2, y, D(s_cc), B(s_cc), 1.3))
        if tipo == "laminado":
            e.conexion("rodilla", [x0c, y, z_s(x0c)], d=dcol, bf=bcol, dv=D(s_vig), pend=math.degrees(gam), lado=1,
                       marco=k + 1, sec_col=f"{s_col[0]}|{s_col[1]}|+1", sec_vig=f"{s_vig[0]}|{s_vig[1]}|+1",
                       perfil=s_col[1], perfil_viga=s_vig[1])
            e.conexion("rodilla", [x1c, y, z_s(x1c)], d=dcol, bf=bcol, dv=D(s_vig), pend=math.degrees(gam), lado=-1,
                       marco=k + 1)
            if dos and hc > ha:
                e.conexion("cumbrera", [a / 2, y, z_s(a / 2)], dv=D(s_vig), bf=B(s_vig), pend=math.degrees(gam),
                           marco=k + 1, sec_vig=f"{s_vig[0]}|{s_vig[1]}|+1", perfil_viga=s_vig[1])
    # ------------------------------------------------------------ columnas de testero
    dct, bct = D(s_ct), B(s_ct)
    for yw, ny in ((0.0, -1.0), (L, 1.0)):
        yc = g + dct / 2 if yw == 0 else L - g - dct / 2
        for j, x in enumerate(xs_t):
            if x <= x0c + dcol or x >= x1c - dcol:
                continue
            # el poste del testero sube hasta la viga o la cuerda superior del marco de extremo
            ztop = z_s(x) - d_sup / 2
            b_ = barra([x, yc, 0], [x, yc, ztop], "Columna de testero", s_ct, [0, 1, 0], gr="columna_testero")
            if col_carga and j < len(tx):
                b_["col"] = [[[0.0, ny, 0.0], round(tx[j], 4)]]
            zapata.append((x, yc, bct, dct, 0.8))
    # ------------------------------------------------------------ vigas perimetrales
    if dib.get("vigas_perimetrales") == "principales":
        dvp = D(s_vp)
        for xc in (x0c, x1c):
            z = z_s(xc) + d_sup / (2 * cg) - dvp / 2
            barra([xc, yy(0), z], [xc, yy(L), z], "Viga perimetral", s_vp, [0, 0, 1], gr="viga_perimetral")
    # ------------------------------------------------------------ largueros de cubierta
    cub_carga = dib.get("carga_cubierta") == "largueros" or bool(dib.get("cubierta_lineal"))
    sentido_lc = {}
    for x, trib, xs, nrm in largueros:
        # sentido: labios hacia arriba de la pendiente (u = normal × eje del larguero)
        uvec = [-nrm[2], 0.0, nrm[0]]
        arriba = [1.0, 0.0, 0.0] if (dos and x < a / 2) or (not dos and lado == "x1") else [-1.0, 0.0, 0.0]
        s_ = 1.0 if uvec[0] * arriba[0] > 0 else -1.0
        sentido_lc[round(x, 4)] = s_
        z = zt(x) - d_lc / 2
        pa = [x, 0.0, z]
        pb = [x, L, z]
        b_ = barra(pa, pb, "Larguero de cubierta", s_lc, nrm, s_, gr="larguero_cub")
        if cub_carga:
            b_["trib"] = round(trib, 4)
            b_["xs"] = xs
    # clips de los largueros sobre cada marco
    if est.get("clips", True):
        s_clip = ("L", "LI 76x6", PF.CATALOGO["L"]["LI 76x6"])
        for k, y0 in enumerate(ys_m):
            y = yy(y0)
            for x, trib, xs, nrm in largueros:
                if not (x0c - 0.05 <= x <= x1c + 0.05):
                    continue
                z = zt(x) - d_lc - 0.038
                barra([x, y - 0.05, z], [x, y + 0.05, z], "Clip de larguero", s_clip, nrm, 1.0)
    # tensores de largueros (barra redonda a media altura del larguero)
    nt = int(est.get("tensores") or 0)
    if nt > 0 and len(largueros) > 1:
        for y0, y1 in zip(ys_m, ys_m[1:]):
            for j in range(1, nt + 1):
                yt = y0 + (y1 - y0) * j / (nt + 1)
                for x0, x1 in caras:
                    xx = sorted(x for x, *_ in largueros if x0 - 1e-6 <= x <= x1 + 1e-6)
                    if len(xx) < 2:
                        continue
                    pa = [xx[0], yt, zt(xx[0]) - d_lc / 2]
                    pb = [xx[-1], yt, zt(xx[-1]) - d_lc / 2]
                    barra(pa, pb, "Tensor", s_te, [0, 0, 1], gr="tensor")
    # tornapuntas (armaduras): del larguero a la cuerda inferior, cada segundo larguero
    if tipo != "laminado" and est.get("tornapuntas", True):
        for k, y0 in enumerate(ys_m[1:-1], 1):
            y = yy(y0)
            for i, x in enumerate(sorted(x for x, *_ in largueros if xe0 + 0.3 < x < xe1 - 0.3)):
                if i % 2:
                    continue
                zp = zt(x) - d_lc * 0.8
                zb = z_i(x)
                h = zp - zb
                if h < 0.25:
                    continue
                dy = min(h, 0.45 * min(y0 - ys_m[k - 1], ys_m[k + 1] - y0))
                for sgn in (-1, 1):
                    barra([x, y + sgn * dy, zp], [x, y, zb], "Tornapunta", s_tp, [1, 0, 0], gr="tornapunta")
    # ------------------------------------------------------------ largueros de muro
    lm = dib.get("largueros_muro")
    ab = _aberturas(dib, est)
    sep_m = lm["sep"] if lm else (est.get("sep_largueros_muro") or min(1.8, ha / 3 if ha > 0 else 1.5))
    muros = [("x0", (g / 2, 0.0), (g / 2, L), (-1.0, 0.0, 0.0), lambda s: zt(0.0, s), L),
             ("x1", (a - g / 2, 0.0), (a - g / 2, L), (1.0, 0.0, 0.0), lambda s: zt(a, s), L),
             ("y0", (0.0, g / 2), (a, g / 2), (0.0, -1.0, 0.0), lambda s: zt(s, 0.0), a),
             ("y1", (0.0, L - g / 2), (a, L - g / 2), (0.0, 1.0, 0.0), lambda s: zt(s, L), a)]
    niveles_muro = []
    for muro, p0_, p1_, nrm, H, Lm in muros:
        Hmax = max(H(Lm * j / 100) for j in range(101))
        for z, lo, hi in niveles(Hmax, sep_m):
            ext = _extension(H, Lm, z)
            if not ext:
                continue
            huecos = [(s0, s1) for m, s0, s1, z0, z1, *_ in ab if m == muro and z0 - 0.1 <= z <= z1 + 0.1]
            for s0, s1 in _restar(ext[0], ext[1], huecos):
                ux, uy = (p1_[0] - p0_[0]) / Lm, (p1_[1] - p0_[1]) / Lm
                pa = [p0_[0] + ux * s0, p0_[1] + uy * s0, z]
                pb = [p0_[0] + ux * s1, p0_[1] + uy * s1, z]
                b_ = barra(pa, pb, "Larguero de muro", s_lm, [-nrm[0], -nrm[1], 0.0], 1.0, gr="larguero_muro")
                if lm or dib.get("muros_lineal"):     # con columnas también se muestra w en los largueros de muro
                    b_["girt"] = [[list(nrm), round(hi - lo, 4)]]
            if muro == "x0":
                niveles_muro.append(z)
    # ------------------------------------------------------------ contraventeos
    if len(ys_m) > 2:
        for y0, y1 in ((ys_m[0], ys_m[1]), (ys_m[-2], ys_m[-1])):
            ya, yb = yy(y0), yy(y1)
            for xc in (x0c, x1c):
                zc = z_s(xc)
                barra([xc, ya, 0.15], [xc, yb, zc], "Contraventeo", s_cv, [1, 0, 0], gr="contraventeo")
                barra([xc, yb, 0.15], [xc, ya, zc], "Contraventeo", s_cv, [1, 0, 0], gr="contraventeo")
            quiebre = [x0c, a / 2, x1c] if dos else [x0c, x1c]
            for xa, xb in zip(quiebre, quiebre[1:]):
                barra([xa, ya, z_s(xa)], [xb, yb, z_s(xb)], "Contraventeo", s_cv, [0, 0, 1], gr="contraventeo")
                barra([xa, yb, z_s(xa)], [xb, ya, z_s(xb)], "Contraventeo", s_cv, [0, 0, 1], gr="contraventeo")
    # ------------------------------------------------------------ zapatas
    if est.get("zapatas", True):
        for x, y, d_, b_w, f in zapata:
            dado = max(d_, b_w) + 0.25
            e.solido([x, y, -0.45], [x, y, 0.0], "Dado", dado, dado)
            e.solido([x, y, -0.75], [x, y, -0.45], "Zapata", 1.2 * f, 1.2 * f)
    # ------------------------------------------------------------ conexiones para los detalles
    k_ = lambda s, sentido=1.0: f"{s[0]}|{s[1]}|{sentido:+.0f}"
    for s, sentido in ((s_cs, 1.0), (s_ci, -1.0), (s_mo, 1.0), (s_di, 1.0), (s_lc, 1.0), (s_lc, -1.0), (s_te, 1.0),
                       (s_tp, 1.0), (s_lm, 1.0), (s_cv, 1.0), (s_col, 1.0), (s_vig, 1.0)):
        kk = k_(s, sentido)
        if kk not in e.secciones:
            e.secciones[kk] = PF.seccion(s[0], s[2], sentido)
    yd = yy(ys_m[1] if len(ys_m) > 2 else ys_m[0])
    comunes = {"lc": k_(s_lc), "d_lc": d_lc, "b_lc": s_lc[2]["b"] / 1000, "perfil_lc": PF.nombre_completo(*s_lc[:2]),
               "pend": math.degrees(gam)}
    if tipo != "laminado":
        e.conexion("armadura_columna", [x0c, yd, z_s(x0c)], d=dcol, bf=bcol, peralte=z_s(x0c) - z_i(x0c),
                   col=k_(s_col), cs=k_(s_cs), ci=k_(s_ci, -1.0), mo=k_(s_mo), di=k_(s_di),
                   b_cs=s_cs[2]["b"] / 1000, d_cs=s_cs[2]["d"] / 1000, b_ci=s_ci[2]["b"] / 1000, d_ci=s_ci[2]["d"] / 1000,
                   d_mo=s_mo[2]["d"] / 1000, b_mo=s_mo[2]["b"] / 1000,
                   perfil=s_col[1], perfil_cs=PF.nombre_completo(*s_cs[:2]), perfil_ci=PF.nombre_completo(*s_ci[:2]),
                   perfil_mo=PF.nombre_completo(*s_mo[:2]), perfil_di=PF.nombre_completo(*s_di[:2]), **comunes)
        xm = nodos[len(nodos) // 3] if len(nodos) > 3 else nodos[0]
        e.conexion("nudo_armadura", [xm, yd, z_i(xm)], cs=k_(s_cs), ci=k_(s_ci, -1.0), mo=k_(s_mo), di=k_(s_di),
                   b_ci=s_ci[2]["b"] / 1000, d_ci=s_ci[2]["d"] / 1000, d_mo=s_mo[2]["d"] / 1000, b_mo=s_mo[2]["b"] / 1000,
                   perfil_ci=PF.nombre_completo(*s_ci[:2]), perfil_mo=PF.nombre_completo(*s_mo[:2]),
                   perfil_di=PF.nombre_completo(*s_di[:2]), pend=math.degrees(gam))
        if est.get("tornapuntas", True):
            e.conexion("tornapunta", [xm, yd, z_i(xm)], ci=k_(s_ci, -1.0), tp=k_(s_tp), cs=k_(s_cs),
                       b_cs=s_cs[2]["b"] / 1000, d_cs=s_cs[2]["d"] / 1000, b_ci=s_ci[2]["b"] / 1000,
                       d_ci=s_ci[2]["d"] / 1000, peralte=z_s(xm) - z_i(xm), perfil_tp=PF.nombre_completo(*s_tp[:2]),
                       perfil_ci=PF.nombre_completo(*s_ci[:2]), perfil_cs=PF.nombre_completo(*s_cs[:2]), **comunes)
    e.conexion("clip", [a / 4, yd, zt(a / 4)], apoyo=k_(s_cs) if tipo != "laminado" else k_(s_vig),
               d_apoyo=(s_cs[2]["b"] / 1000 if tipo != "laminado" else D(s_vig)),
               b_apoyo=(s_cs[2]["d"] / 1000 if tipo != "laminado" else B(s_vig)),
               perfil_apoyo=PF.nombre_completo(*(s_cs if tipo != "laminado" else s_vig)[:2]),
               lc_inv=k_(s_lc, -1.0), **comunes)
    if nt > 0:
        e.conexion("tensor", [a / 4, yd, zt(a / 4)], te=k_(s_te), d_te=D(s_te), perfil_te=PF.nombre_completo(*s_te[:2]),
                   **comunes)
    e.conexion("larguero_muro", [x0c, yd, min(ha * 0.5, 3.0)], lm=k_(s_lm), d_lm=D(s_lm), b_lm=s_lm[2]["b"] / 1000,
               col=k_(s_col), d=dcol, bf=bcol, perfil=s_col[1], perfil_lm=PF.nombre_completo(*s_lm[:2]))
    if len(ys_m) > 2:
        e.conexion("contraventeo", [x0c, yy(ys_m[0]), 0.15], cv=k_(s_cv), d_cv=D(s_cv), col=k_(s_col), d=dcol, bf=bcol,
                   perfil=s_col[1], perfil_cv=PF.nombre_completo(*s_cv[:2]))
    # ------------------------------------------------------------ datos para los planos
    usados = {g for g, *_ in PF.GRUPOS}
    if tipo == "laminado":
        usados -= {"cuerda_sup", "cuerda_inf", "montante", "diagonal", "tornapunta"}
    else:
        usados -= {"viga"}
        if not est.get("tornapuntas", True):
            usados.discard("tornapunta")
    if not central:
        usados.discard("columna_central")
    if dib.get("vigas_perimetrales") != "principales":
        usados.discard("viga_perimetral")
    if not nt:
        usados.discard("tensor")
    if not [x for x in xs_t if x0c + dcol < x < x1c - dcol]:
        usados.discard("columna_testero")
    nombres = {grp: PF.nombre_completo(*PF.elegir(perf, grp, {"columna": d_auto, "columna_central": d_auto,
                                                              "viga": dv_auto, "viga_perimetral": dv_auto}.get(grp, 0.3))[:2])
               for grp, *_ in PF.GRUPOS if grp in usados}
    return {"a": a, "L": L, "ha": ha, "hc": hc, "techo": techo, "lado_alto": lado, "tipo": tipo, "peralte": p0,
            "ys": ys_m, "xs_t": xs_t, "x_col": [x0c, x1c], "central": central, "nodos": nodos,
            "marco": [[n, list(pa), list(pb)] for n, pa, pb in marco_2d],
            "z_sup": [[x, z_s(x)] for x in nodos], "z_inf": [[x, z_i(x)] for x in nodos],
            "largueros": xs_larg, "tensores": nt, "contraventeo": len(ys_m) > 2, "niveles_muro": niveles_muro,
            "aberturas": [list(x) for x in ab], "perfiles": nombres, "pendiente": math.tan(gam) * 100,
            "vigas_perimetrales": dib.get("vigas_perimetrales") == "principales", "sep_largueros": sep_l,
            "tornapuntas": tipo != "laminado" and bool(est.get("tornapuntas", True)),
            "altura_block": float(est.get("altura_block") or 0)}
