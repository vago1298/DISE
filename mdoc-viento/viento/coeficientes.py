"""Coeficientes de presión de construcciones cerradas (inciso 3.5.1).

Todas las funciones citan la tabla del manual de donde provienen.
"""
import math
from . import tablas
from .util import interp


# ------------------------------------------------------------------ muros
def cpe_barlovento():
    """Tabla 3.2: muro de barlovento, cualquier θ y γ."""
    return tablas.CPE_MB


def _cpe_ms_gamma(gamma, d_b):
    """Tabla 3.2, renglones por inclinación (10° ≤ γ): 1-2 aguas θ=0° y 4 aguas."""
    v15 = tablas.CPE_MS_4AGUAS_15
    v20 = tablas.CPE_MS_4AGUAS_20
    v25 = interp(d_b, tablas.CPE_MS_4AGUAS_25_DB)
    return interp(gamma, [(15.0, v15), (20.0, v20), (25.0, v25)])


def cpe_sotavento(theta_normal, d_b, gamma, techo):
    """Tabla 3.2: muro de sotavento.

    theta_normal: True si el viento es normal a la cumbrera (θ = 0° o 180°).
    techo: 'plano', 'un_agua', 'dos_aguas', 'cuatro_aguas', 'arco'.
    """
    tabla_db = interp(d_b, tablas.CPE_MS_DB)
    if techo == "cuatro_aguas":
        if gamma < 10.0:
            return tabla_db
        return _cpe_ms_gamma(gamma, d_b)
    if theta_normal and gamma >= 10.0:
        return _cpe_ms_gamma(gamma, d_b)
    return tabla_db


def cpe_lateral(x, h):
    """Tabla 3.3: muro lateral, x medida desde la arista de barlovento."""
    if h <= 0:
        return -0.65
    r = x / h
    for lim, c in tablas.CPE_ML:
        if lim is None or r < lim:
            return c
    return tablas.CPE_ML[-1][1]


def tramos_lateral(longitud, h):
    """Tramos (x0, x1, Cpe) de la Tabla 3.3 sobre un muro de longitud dada."""
    lims = [0.0, h, 2 * h, 3 * h, longitud]
    vals = [-0.65, -0.50, -0.30, -0.20]
    out = []
    for i, v in enumerate(vals):
        a, b = lims[i], min(lims[i + 1], longitud)
        if i == 3:
            b = longitud
        if b > a:
            out.append((a, b, v))
    return out


# ------------------------------------------------------------------ techos
def _sen(g):
    return 0.8 * math.sin(math.radians(g))


def _tabla_34a_hd(hd_key, gamma):
    fila = tablas.TABLA_3_4A[hd_key]
    angs = sorted(fila)
    vals1, vals2 = [], []
    for a in angs:
        c1, c2 = fila[a]
        c2 = _sen(max(a, gamma) if a == 45 else a) if c2 == "sen" else c2
        vals1.append((a, c1))
        vals2.append((a, c2))
    if gamma >= 45:
        return 0.0, _sen(gamma)
    return interp(gamma, vals1), interp(gamma, vals2)


def cpe_cubierta_barlovento(h_d, gamma):
    """Tabla 3.4(a): cubierta de barlovento, γ ≥ 10°. Devuelve (caso 1, caso 2)."""
    keys = sorted(tablas.TABLA_3_4A)
    pts1 = [(k, _tabla_34a_hd(k, gamma)[0]) for k in keys]
    pts2 = [(k, _tabla_34a_hd(k, gamma)[1]) for k in keys]
    return interp(h_d, pts1), interp(h_d, pts2)


def _tabla_34c_hd(hd_key, gamma, b_d):
    fila = tablas.TABLA_3_4C[hd_key]
    if b_d <= 3:
        v25 = -0.60
    elif b_d >= 8:
        v25 = -0.90
    else:
        v25 = -0.06 * (7 + b_d)
    pts = [(a, (v25 if v == "bd" else v)) for a, v in sorted(fila.items())]
    return interp(gamma, pts)


def cpe_cubierta_sotavento(h_d, gamma, b_d):
    """Tabla 3.4(c): cubierta de sotavento γ ≥ 10° y CT de techos a cuatro aguas."""
    keys = sorted(tablas.TABLA_3_4C)
    return interp(h_d, [(k, _tabla_34c_hd(k, gamma, b_d)) for k in keys])


def _tabla_34b_fila(fila, r):
    for lim, c1, c2 in fila:
        if lim is None or r < lim:
            return c1, c2
    return fila[-1][1], fila[-1][2]


def cpe_cubierta_horizontal(x, h, h_d):
    """Tabla 3.4(b): CB y CS para γ < 10° y CT de techos a una o dos aguas.

    x: distancia horizontal desde la arista superior del muro de barlovento.
    Para 0.5 < h/d < 1.0 se interpola linealmente entre los renglones.
    Devuelve (caso 1, caso 2).
    """
    r = x / h if h > 0 else 0.0
    a = _tabla_34b_fila(tablas.TABLA_3_4B[0.5], r)
    b = _tabla_34b_fila(tablas.TABLA_3_4B[1.0], r)
    if h_d <= 0.5:
        return a
    if h_d >= 1.0:
        return b
    t = (h_d - 0.5) / 0.5
    return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t


def tramos_cubierta_horizontal(longitud, h, h_d):
    """Tramos (x0, x1, Cpe1, Cpe2) de la Tabla 3.4(b) sobre una longitud."""
    cortes = sorted({0.0, longitud} | {k * h for k in (0.5, 1, 2, 3) if 0 < k * h < longitud})
    out = []
    for a, b in zip(cortes, cortes[1:]):
        c1, c2 = cpe_cubierta_horizontal((a + b) / 2, h, h_d)
        if out and abs(out[-1][2] - c1) < 1e-9 and abs(out[-1][3] - c2) < 1e-9:
            out[-1] = (out[-1][0], b, c1, c2)
        else:
            out.append((a, b, c1, c2))
    return out


# ------------------------------------------------------------------ factores
def KA(area, aplica=True):
    """Tabla 3.5: factor de reducción por tamaño de área (interpolación lineal)."""
    if not aplica or area is None or area <= 0:
        return 1.0
    return interp(area, tablas.TABLA_3_5)


def a0(b, d, h):
    """Fig 3.4: a0 = mín(0.2b, 0.2d, h̄)."""
    return min(0.2 * b, 0.2 * d, h)


def limitar_KL(KL, cpe):
    """Inciso 3.5.1.1: el producto KL·Cpe no debe ser menor que -3.0."""
    if cpe < 0 and KL * cpe < tablas.KL_CPE_MIN:
        return tablas.KL_CPE_MIN / cpe
    return KL


def Kr_parapeto(hp, h, D):
    """Tabla 3.7: factor de reducción por parapetos (techos con γ < 10°)."""
    if hp <= 0:
        return 1.0
    if h <= 25:
        return interp(hp / h, tablas.TABLA_3_7_BAJOS)
    return interp(hp / D, tablas.TABLA_3_7_ALTOS)


def zonas_KL(superficie, a_0, h_D, gamma, cumbrera=False):
    """Zonas de presión local (Tabla 3.6 y Fig 3.4) para una superficie.

    superficie: 'MB', 'ML', 'CB' (cubierta, borde de barlovento), 'CS' (cubierta junto
    a la cumbrera del lado de sotavento).
    Devuelve lista de dicts {ref, KL, ancho (franja medida desde el borde), Af, esquina}.
    """
    z = []
    if superficie == "MB":
        z.append(dict(ref="MBA1", KL=1.5, ancho=None, Af=0.25 * a_0 ** 2, signo="+"))
    elif superficie == "ML":
        if h_D <= 1.0:
            z.append(dict(ref="MLA1", KL=1.5, ancho=a_0, Af=a_0 ** 2, signo="-"))
            z.append(dict(ref="MLA2", KL=2.0, ancho=0.5 * a_0, Af=0.25 * a_0 ** 2, signo="-"))
        else:
            z.append(dict(ref="MLA3", KL=1.5, ancho=None, Af=0.25 * a_0 ** 2, signo="-"))
            z.append(dict(ref="MLA4", KL=2.0, ancho=a_0, Af=a_0 ** 2, signo="-"))
            z.append(dict(ref="MLA5", KL=3.0, ancho=0.5 * a_0, Af=0.25 * a_0 ** 2, signo="-"))
    elif superficie == "CB":
        z.append(dict(ref="CBA1", KL=1.5, ancho=a_0, Af=a_0 ** 2, signo="-"))
        z.append(dict(ref="CBA2", KL=2.0, ancho=0.5 * a_0, Af=0.25 * a_0 ** 2, signo="-"))
        if gamma < 10:
            z.append(dict(ref="CBC1", KL=3.0, ancho=a_0, Af=0.25 * a_0 ** 2, signo="-", esquina=True))
    elif superficie == "CS" and gamma >= 10 and cumbrera:
        z.append(dict(ref="CSA3", KL=1.5, ancho=a_0, Af=a_0 ** 2, signo="-"))
        z.append(dict(ref="CSA4", KL=2.0, ancho=0.5 * a_0, Af=0.25 * a_0 ** 2, signo="-"))
    return z


# ------------------------------------------------------------------ presión interior
CASOS_3_8A = tablas.TABLA_3_8A


def cpi_permeables(caso):
    """Tabla 3.8(a). Devuelve la lista de valores de Cpi a revisar."""
    desc, vals = tablas.TABLA_3_8A[caso]
    return [tablas.CPE_MB if v == "Cpe_MB" else v for v in vals]


def cpi_abertura_dominante(superficie, r, cpe_local):
    """Tabla 3.8(b): Cpi con abertura dominante.

    superficie: 'MB', 'MS', 'ML' o 'TECHO' (respecto a la dirección del viento analizada).
    r: área de aberturas dominantes / (suma de otras aberturas + permeabilidad).
    cpe_local: Cpe exterior en la posición de la abertura.
    Para r entre renglones se devuelven los valores de ambos renglones (envolvente).
    """
    fila = tablas.TABLA_3_8B[superficie]
    claves = sorted(fila)

    def valores(k):
        v = fila[k]
        if isinstance(v, tuple):
            return list(v)
        return [v * cpe_local]

    if r <= claves[0]:
        return valores(claves[0])
    if r >= claves[-1]:
        return valores(claves[-1])
    for k0, k1 in zip(claves, claves[1:]):
        if abs(r - k1) < 1e-9:
            return valores(k1)
        if k0 < r < k1:
            return sorted(set(valores(k0) + valores(k1)))
    return valores(claves[-1])
