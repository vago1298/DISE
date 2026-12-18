"""Validación contra los ejemplos de aplicación del MDOC CFE Viento 2020 (Ayudas de diseño).

Los valores esperados se transcribieron del manual (página indicada en cada prueba).
Las diferencias provienen del redondeo intermedio que hace el manual.
"""
import os
import re
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from viento.velocidad import Sitio                       # noqa: E402
from viento.casos.edificio import EdificioCerrado, Abertura  # noqa: E402
from viento.casos.arco import NaveArco                   # noqa: E402
from viento.dinamico import EdificioDinamico, factor_respuesta_rafaga  # noqa: E402
from viento import coeficientes as C                     # noqa: E402


def num(txt):
    """Primer número de un texto tipo '1 131.94 (115.60) → 9 055.51 N/m'."""
    m = re.search(r"-?[\d ]+\.\d+", str(txt).replace("\u202f", " "))
    return float(m.group(0).replace(" ", ""))


def cerca(a, b, rel=0.005, abs_=0.6):
    return abs(a - b) <= max(abs(b) * rel, abs_)


# ============================================================ Ejemplo 6
@pytest.fixture(scope="module")
def ej6():
    s = Sitio(VR=181.17, categoria=3, altitud=10, temperatura=8.2)
    e = EdificioCerrado(s, ancho=60, largo=80, h_alero=6, h_cumbrera=9, techo="dos_aguas",
                        abertura=Abertura("y0", 30, 100), A_ppal_muro=48, A_ppal_techo=241.2,
                        A_sec_muro=12, A_sec_techo=12.1, A_recub=1.86, sep_marcos=8, sep_col_testero=6,
                        direcciones=[0, 90])
    return e, e.calcular()


def test_ej6_presion_dinamica(ej6):
    e, r = ej6
    assert e.sitio.presion_barometrica() == pytest.approx(759.20, abs=0.01)   # p. 337
    assert e.sitio.G() == pytest.approx(1.06)
    assert cerca(e.sitio.VD(7.5), 150.73)
    assert cerca(r.qz_ref, 1131.89)


def test_ej6_cpi(ej6):
    e, _ = ej6
    assert e.cpi(0) == [pytest.approx(-0.20)]      # p. 337, abertura en muro lateral a 30 m
    assert e.cpi(90) == [pytest.approx(0.80)]      # p. 338, abertura en barlovento


def test_ej6_tabla_E61_muro_A(ej6):
    """Tabla E.6.1, p. 339 y Fig E.6.4(a), p. 342 (columnas de los muros testeros)."""
    _, r = ej6
    t = r.tabla("Columnas de muros testeros – θ = 0°: viento normal a la cumbrera, en +x")
    # ejes E, F, G con las áreas del muro B (sin puerta), Fig E.6.4(a) "p izquierda"
    esperado = {0: -468.15, 1: -384.90, 2: -269.39, 3: -69.38, 4: 5.83, 5: 31.02, 6: 30.34, 7: 29.20, 8: 28.07,
                9: 26.94, 10: 12.68}
    for i, v in esperado.items():
        assert cerca(num(t.filas[i][6]), v, abs_=1.0), (i, t.filas[i])


def test_ej6_cubierta_theta0(ej6):
    """Tabla E.6.3, p. 341."""
    _, r = ej6
    t = r.tabla("Estructura principal – θ = 0°: viento normal a la cumbrera, en +x")
    techo = [num(f[5]) for f in t.filas if f[0].startswith("Cubierta")]
    esperado = [-588.58, -135.82, -226.38, 226.38, -45.27, 316.93, 45.28, 407.48]
    for a, b in zip(techo, esperado):
        assert cerca(a, b)
    muros = {f[0]: num(f[5]) for f in t.filas}
    assert cerca(muros["Muro de barlovento"], 1131.89)     # p. 338
    assert cerca(muros["Muro de sotavento"], -339.57)


def test_ej6_marcos_theta90(ej6):
    """Tablas E.6.4 y E.6.5, pp. 344-345, y muros A/B p. 341."""
    e, r = ej6
    assert e.cpe_sotavento(90) == pytest.approx(-0.4333, abs=1e-3)
    t = r.tabla("Presiones por marco – θ = 90°: viento paralelo a la cumbrera, en +y")
    muros = [num(f[6]) for f in t.filas if f[1] == "Muros laterales"]
    esperado_m = [-1572.82, -1462.23, -1274.36, -1132.72] + [-1102.23] * 6 + [-1110.83]
    for a, b in zip(muros, esperado_m):
        assert cerca(a, b)
    c1 = [num(f[6]) for f in t.filas if f[1] == "Cubierta caso 1"]
    c2 = [num(f[6]) for f in t.filas if f[1] == "Cubierta caso 2"]
    for a, b in zip(c1, [-1720.47, -1516.73, -1245.08, -1114.68, -1086.61]):
        assert cerca(a, b)
    for a, b in zip(c2, [-1267.71, -1063.97, -848.46, -752.48, -724.41]):
        assert cerca(a, b)


def _filas(r, titulo):
    return [(f[0], f[1], f[2], f[5], num(f[7])) for f in r.tabla(titulo).filas]


def test_ej6_largueros(ej6):
    """Largueros de muros, pp. 348-350."""
    _, r = ej6
    f = _filas(r, "Elementos secundarios (largueros, montantes, viguetas) – θ = 0°: viento normal a la cumbrera, en +x")
    d = {(a, b, ref): p for a, b, ref, kl, p in f}
    assert cerca(d[("Muro de barlovento", "toda la superficie", "MBA1")], 1584.65)
    assert cerca(d[("Muros laterales", "0.00 – 3.75 m", "—")], -499.78)
    assert cerca(d[("Muros laterales", "0.00 – 3.75 m", "MLA1")], -862.87)
    assert cerca(d[("Muros laterales", "0.00 – 3.75 m", "MLA2")], -1225.95)


def test_ej6_recubrimientos(ej6):
    """Tablas E.6.9 y E.6.10, pp. 366-367 (Kra = 1.5 también en la presión interior)."""
    _, r = ej6
    f = _filas(r, "Recubrimientos y anclajes – θ = 0°: viento normal a la cumbrera, en +x")
    lat = {(b, ref): p for a, b, ref, kl, p in f if a == "Muros laterales"}
    assert cerca(lat[("0.00 – 3.75 m", "—")], -764.02)
    assert cerca(lat[("0.00 – 3.75 m", "MLA1")], -1315.82)
    assert cerca(lat[("0.00 – 3.75 m", "MLA2")], -1867.62)
    assert cerca(lat[("7.50 – 15.00 m", "—")], -509.35)
    assert cerca(lat[("15.00 – 22.50 m", "—")], -169.78)
    techo = [(b, ref, p) for a, b, ref, kl, p in f if a == "Cubierta"]
    esq = [p for b, ref, p in techo if ref == "CBC1"]
    assert cerca(min(esq), -4244.58)
    assert cerca(max(esq), -1697.83)
    franja = [(ref, p) for b, ref, p in techo if b == "0.00 – 3.75 m"]
    assert cerca(min(v for ref, v in franja if ref == "CBA2"), -2716.53)
    assert cerca(min(v for ref, v in franja if ref == "CBA1"), -1952.51)
    assert cerca(min(v for ref, v in franja if ref == "—"), -1188.48)


# ============================================================ Ejemplo 7
@pytest.fixture(scope="module")
def ej7():
    s = Sitio(VR=126.8, categoria=2, altitud=5, temperatura=13.7)
    e = NaveArco(s, d=16, b=24, h=0, rc=8, cpi_manual={0: [-0.5], 90: [0.8]}, A_ppal_muro=84.53, A_ppal_techo=200)
    return e, e.calcular()


def test_ej7(ej7):
    e, r = ej7
    assert cerca(r.qz_ref, 785.90, rel=0.002)               # p. 377
    assert e.hbar == pytest.approx(4.0)
    assert e.factor_bd == pytest.approx(1.11, abs=0.005)    # p. 379
    t = r.tablas[0]
    fil = {(f[0], f[1]): num(f[5]) for f in t.filas}
    # Tabla E.7.1 (p. 379). El manual redondea (b/d)^0.25 = 1.11; tolerancia 2 % de qz
    tol = 0.02 * 785.9
    assert abs(fil[("Cubierta Barlovento (B) caso 1", "0.00 – 4.00 m")] - 602.31) < tol
    assert abs(fil[("Cubierta Barlovento (B) caso 2", "0.00 – 4.00 m")] - 392.95) < tol
    assert abs(fil[("Cubierta Central (C)", "4.00 – 12.00 m")] - (-60.67)) < tol
    assert abs(fil[("Cubierta Sotavento (S) caso 1", "12.00 – 16.00 m")] - 253.37) < tol
    # Tabla E.7.2 (p. 380): muro lateral A con KA = 0.82
    lat = [num(f[5]) for f in t.filas if f[0] == "Muros laterales"]
    for a, b in zip(lat, [-26.25, 70.48, 199.47, 263.96]):
        assert cerca(a, b, abs_=0.5)


# ============================================================ Ejemplo 5
@pytest.fixture(scope="module")
def ej5():
    s = Sitio(VR=164.2, categoria=3, altitud=12, temperatura=9.2)
    e = EdificioDinamico(s, H=183, ancho_x=30, ancho_y=46, alturas_entrepiso=[3.0] * 61, n1_x=0.25, n1_y=0.25,
                         zeta=0.008, cpi=[-0.2, 0.0], direcciones=[0])
    return e, e.calcular()


def test_ej5_frr(ej5):
    e, _ = ej5
    f = factor_respuesta_rafaga(e.sitio, 183, 46, 0.25, 0.008)
    assert f.zs == pytest.approx(109.8)                      # pp. 265-268
    assert f.Frz_p == pytest.approx(0.908, abs=0.001)
    assert f.Iv == pytest.approx(0.159, abs=0.001)
    assert f.Lzs == pytest.approx(208.094, abs=0.01)
    assert f.B2 == pytest.approx(0.511, abs=0.001)
    assert f.Rh == pytest.approx(0.177, abs=0.001)
    assert f.Rb == pytest.approx(0.500, abs=0.001)
    assert f.SL == pytest.approx(0.107, abs=0.001)
    assert f.R2 == pytest.approx(0.930, abs=0.006)
    assert f.nu == pytest.approx(0.201, abs=0.001)
    assert f.kp == pytest.approx(3.290, abs=0.002)
    assert f.FRR == pytest.approx(2.256, abs=0.002)


def test_ej5_fuerzas(ej5):
    e, r = ej5
    assert cerca(e.sitio.qz(183), 2079.00, rel=0.002)          # p. 264
    assert cerca(e.sitio.qz(5), 920.98, rel=0.001)              # Tabla E.5.1
    t = r.tablas[0]
    f0, fH = t.filas[0], t.filas[-1]
    assert cerca(num(f0[3]), 82968.83, rel=0.002)               # Tabla E.5.1, z = 0
    assert cerca(num(f0[5]), 54278.63, rel=0.002)
    assert cerca(num(fH[3]), 151217.59, rel=0.002)              # z = 183 m
    assert cerca(num(fH[5]), 122527.39, rel=0.002)
    assert cerca(num(f0[4]), -47889.42, rel=0.002)              # muro de sotavento, p. 272
    assert cerca(num(f0[6]), -76579.62, rel=0.002)


# ============================================================ tablas
def test_tabla_35_KA():
    assert C.KA(24) == pytest.approx(0.907, abs=0.001)       # p. 344
    assert C.KA(48) == pytest.approx(0.869, abs=0.001)
    assert C.KA(241.2) == pytest.approx(0.80)
    assert C.KA(12) == pytest.approx(0.987, abs=0.001)       # p. 349


def test_tabla_32_sotavento():
    assert C.cpe_sotavento(True, 0.75, 5.71, "dos_aguas") == pytest.approx(-0.5)
    assert C.cpe_sotavento(False, 80 / 60, 5.71, "dos_aguas") == pytest.approx(-0.4333, abs=1e-4)
    assert C.cpe_sotavento(True, 0.2, 30, "dos_aguas") == pytest.approx(-0.625)


def test_limite_KL():
    assert C.limitar_KL(3.0, -1.3) * -1.3 == pytest.approx(-3.0)
