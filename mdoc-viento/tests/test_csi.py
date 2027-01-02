"""Pruebas de la exportación a SAP2000/ETABS con un modelo simulado (sin SAP2000).

El objeto FakeSapModel imita las funciones de la OAPI de CSI que usa el programa y
registra las cargas asignadas, con la misma convención de salida que comtypes
(parámetros de salida en una lista y el código de retorno al final).
"""
import math
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from viento import csi                                     # noqa: E402
from viento.velocidad import Sitio                          # noqa: E402
from viento.casos.edificio import EdificioCerrado, Abertura  # noqa: E402
from viento.dinamico import EdificioDinamico                # noqa: E402


class _Obj:
    pass


def _exp(*a, **k):
    """Exportar con los nombres internos (W0_T1_I1…) para comparar con los patrones del resultado."""
    return csi.exportar(*a, **{"nombres": "w", **k})


class FakeSapModel:
    def __init__(self):
        self.puntos = {}
        self.areas = {}
        self.barras = {}
        self.patrones = []
        self.cargas_area = []
        self.cargas_barra = []
        self.cargas_nudo = []
        self.unidades = None
        m = self
        self.PointObj = _Obj()
        self.PointObj.GetCoordCartesian = lambda n, x, y, z: [*m.puntos[n], 0]
        self.PointObj.GetNameList = lambda n, l: [len(m.puntos), list(m.puntos), 0]
        self.PointObj.SetLoadForce = lambda n, pat, val, rep, cs, it: m.cargas_nudo.append((n, pat, list(val))) or 0
        self.AreaObj = _Obj()
        self.AreaObj.GetNameList = lambda n, l: [len(m.areas), list(m.areas), 0]
        self.AreaObj.GetPoints = lambda n, k, l: [len(m.areas[n]), list(m.areas[n]), 0]
        self.AreaObj.SetLoadUniform = lambda n, pat, v, d, rep, cs, it: m.cargas_area.append((n, pat, v, d, rep)) or 0
        self.FrameObj = _Obj()
        self.FrameObj.GetNameList = lambda n, l: [len(m.barras), list(m.barras), 0]
        self.FrameObj.GetPoints = lambda n, a, b: [m.barras[n][0], m.barras[n][1], 0]
        self.FrameObj.SetLoadDistributed = (lambda n, pat, t, d, d1, d2, v1, v2, cs, rel, rep, it:
                                            m.cargas_barra.append((n, pat, d, d1, d2, v1, v2, rep)) or 0)
        self.LoadPatterns = _Obj()
        self.LoadPatterns.Add = lambda n, t, sw, add: m.patrones.append((n, t)) or [0]
        self.View = _Obj()
        self.View.RefreshView = lambda a, b: 0

    def SetPresentUnits(self, u):
        self.unidades = u

    def GetModelIsLocked(self):
        return False

    # ------------------------------------------------ geometría auxiliar
    def punto(self, x, y, z):
        for k, v in self.puntos.items():
            if max(abs(v[0] - x), abs(v[1] - y), abs(v[2] - z)) < 1e-6:
                return k
        k = str(len(self.puntos) + 1)
        self.puntos[k] = (x, y, z)
        return k

    def area(self, nombre, pts):
        self.areas[nombre] = [self.punto(*p) for p in pts]

    def barra(self, nombre, a, b):
        self.barras[nombre] = (self.punto(*a), self.punto(*b))


def nave(m, ox=100.0, oy=50.0, ancho=60.0, largo=80.0, ha=6.0, hc=9.0, eje="X"):
    """Nave a dos aguas: claro sobre el eje global `eje`, cumbrera sobre el otro eje."""
    def P(x, y, z):            # coordenadas del caso -> globales
        return (ox + x, oy + y, z) if eje == "X" else (ox + y, oy + x, z)
    a, L = ancho, largo
    m.area("MX0", [P(0, 0, 0), P(0, L, 0), P(0, L, ha), P(0, 0, ha)])
    m.area("MX1", [P(a, 0, 0), P(a, 0, ha), P(a, L, ha), P(a, L, 0)])
    m.area("TY0", [P(0, 0, 0), P(0, 0, ha), P(a / 2, 0, hc), P(a, 0, ha), P(a, 0, 0)])
    m.area("TY1", [P(0, L, 0), P(a, L, 0), P(a, L, ha), P(a / 2, L, hc), P(0, L, ha)])
    m.area("C1", [P(0, 0, ha), P(0, L, ha), P(a / 2, L, hc), P(a / 2, 0, hc)])
    m.area("C2", [P(a / 2, 0, hc), P(a / 2, L, hc), P(a, L, ha), P(a, 0, ha)])
    return P


@pytest.fixture
def resultado6():
    s = Sitio(VR=181.17, categoria=3, altitud=10, temperatura=8.2)
    e = EdificioCerrado(s, ancho=60, largo=80, h_alero=6, h_cumbrera=9, techo="dos_aguas",
                        abertura=Abertura("y0", 30, 100), A_ppal_muro=0, A_ppal_techo=241.2, direcciones=[0, 90])
    return e, e.calcular()


def _fuerza_area(m, area, patron):
    return {d: v for n, p, v, d, rep in m.cargas_area if n == area and p == patron}


def test_areas_eje_X(resultado6):
    e, r = resultado6
    m = FakeSapModel()
    nave(m)
    inf = _exp(m, r, csi.Transformacion("X", None), modo="areas")
    assert m.unidades == csi.N_M_C
    assert [p for p, t in m.patrones] == [p.nombre for p in r.patrones]
    assert all(t == csi.WIND for p, t in m.patrones)
    q = e.qh()
    # W0: viento en +X global. Muro de barlovento (x = 0): pz = 0.8q + 0.2q = q, empuje en +X
    f = _fuerza_area(m, "MX0", "W0_T1_I1")
    assert f[4] == pytest.approx(q, rel=1e-6)
    # sotavento (x = 60): pz = (-0.5 + 0.2) q, succión → fuerza también en +X
    assert _fuerza_area(m, "MX1", "W0_T1_I1")[4] == pytest.approx(0.3 * q, rel=1e-6)
    # techo de barlovento, centroide a 15 m: caso 1 → Cpe -0.3 (2h̄ a 3h̄) × KA 0.8, succión (hacia arriba)
    c1 = _fuerza_area(m, "C1", "W0_T1_I1")
    assert c1[6] > 0
    # resultante del patrón W0: Fx > 0
    assert inf.fuerzas["W0_T1_I1"][0] > 0
    # la primera componente reemplaza (Replace=True) y las demás se suman
    reps = [rep for n, p, v, d, rep in m.cargas_area if n == "C1" and p == "W0_T1_I1"]
    assert reps[0] is True and all(x is False for x in reps[1:])


def test_areas_eje_Y_equivalente(resultado6):
    """El mismo edificio girado 90° (claro sobre Y global) debe dar las mismas fuerzas permutadas."""
    _, r = resultado6
    m1, m2 = FakeSapModel(), FakeSapModel()
    nave(m1, eje="X")
    nave(m2, eje="Y")
    i1 = _exp(m1, r, csi.Transformacion("X", None))
    i2 = _exp(m2, r, csi.Transformacion("Y", None))
    for k in i1.fuerzas:
        fx1, fy1, fz1 = i1.fuerzas[k]
        fx2, fy2, fz2 = i2.fuerzas[k]
        assert fx1 == pytest.approx(fy2, rel=1e-6, abs=1e-3)
        assert fy1 == pytest.approx(fx2, rel=1e-6, abs=1e-3)
        assert fz1 == pytest.approx(fz2, rel=1e-6, abs=1e-3)


def test_resultante_W90(resultado6):
    """θ = 90°: Cpi = +0.8; muro testero de barlovento sin presión neta (0.8 − 0.8 = 0)."""
    e, r = resultado6
    m = FakeSapModel()
    nave(m)
    _exp(m, r, csi.Transformacion("X", None), patrones=["W90_T1_I1"])
    assert not _fuerza_area(m, "TY0", "W90_T1_I1")          # pz = 0 → sin asignación
    sot = _fuerza_area(m, "TY1", "W90_T1_I1")
    assert sot[5] == pytest.approx((0.8 - e.cpe_sotavento(90)) * e.qh(), rel=1e-6)


def test_marcos(resultado6):
    e, r = resultado6
    m = FakeSapModel()
    for i, y in enumerate([0.0, 8.0, 16.0]):
        m.barra(f"C{i}a", (0, y, 0), (0, y, 6))
        m.barra(f"C{i}b", (60, y, 0), (60, y, 6))
        m.barra(f"V{i}a", (0, y, 6), (30, y, 9))
        m.barra(f"V{i}b", (30, y, 9), (60, y, 6))
    _exp(m, r, csi.Transformacion("X", None), modo="marcos", patrones=["W0_T1_I1"])
    q = e.qh()
    # columna de barlovento del marco central (ancho tributario 8 m): w = q × 8 en +X
    cargas = [c for c in m.cargas_barra if c[0] == "C1a"]
    assert cargas and all(c[2] == 4 for c in cargas)
    assert cargas[0][5] == pytest.approx(q * 8, rel=1e-6)
    # marco extremo: ancho tributario 4 m
    assert [c for c in m.cargas_barra if c[0] == "C0a"][0][5] == pytest.approx(q * 4, rel=1e-6)
    # vigas de cubierta reciben carga
    assert any(c[0] == "V1a" for c in m.cargas_barra)


def test_dinamico_nudos():
    s = Sitio(VR=164.2, categoria=3, altitud=12, temperatura=9.2)
    e = EdificioDinamico(s, H=9, ancho_x=10, ancho_y=10, alturas_entrepiso=[3, 3, 3], n1_x=0.8, n1_y=0.8,
                         direcciones=[0])
    r = e.calcular()
    m = FakeSapModel()
    for z in (0, 3, 6, 9):
        for x, y in ((0, 0), (10, 0), (0, 10), (10, 10)):
            m.punto(x, y, z)
    inf = _exp(m, r, csi.Transformacion("X", None))
    total = sum(c[2][0] for c in m.cargas_nudo)
    esperado = sum(F for _, F in r.dibujo["dirs"][0]["F"])
    assert total == pytest.approx(esperado, rel=1e-9)
    assert inf.fuerzas["WD0"][0] == pytest.approx(esperado)


def test_largueros(resultado6):
    """Cubierta como carga lineal en los largueros; muros como presión de área."""
    s = Sitio(VR=181.17, categoria=3, altitud=10, temperatura=8.2)
    e = EdificioCerrado(s, ancho=60, largo=80, h_alero=6, h_cumbrera=9, techo="dos_aguas",
                        abertura=Abertura("y0", 30, 100), A_ppal_muro=48, A_ppal_techo=241.2, A_sec_techo=12.1,
                        direcciones=[0], carga_cubierta="largueros", sep_largueros=1.5)
    r = e.calcular()
    m = FakeSapModel()
    nave(m, ox=0.0, oy=0.0)
    g = math.atan(3 / 30)
    xs = [30 * i / 20 for i in range(21)]                       # 21 largueros por faldón
    for i, x in enumerate(xs):
        z = 6 + x * math.tan(g)
        m.barra(f"L{i}", (x, 0, z), (x, 80, z))
    _exp(m, r, csi.Transformacion("X", None), modo="largueros", patrones=["W0_T1_I1"])
    # la cubierta no se carga como área; los muros sí
    assert not _fuerza_area(m, "C1", "W0_T1_I1") and _fuerza_area(m, "MX0", "W0_T1_I1")
    # larguero intermedio del faldón de barlovento: w = pz(largueros) × separación sobre la pendiente
    sep = 1.5 / math.cos(g)
    n = (-math.sin(g), 0.0, math.cos(g))
    pz = r.patrones[0].presion_largueros((15.0, 40.0, 7.5), n)
    wz = [c for c in m.cargas_barra if c[0] == "L10" and c[2] == 6]
    assert wz and wz[0][5] == pytest.approx(-pz * sep * n[2], rel=1e-3)
    t = [t for t in r.tablas if t.titulo.startswith("Cargas en largueros")]
    assert t and len({f[0] for f in t[0].filas}) == 44       # 22 por faldón (s ≤ 1.5 m sobre la pendiente)


def test_columnas_mas_largueros():
    """Muros → columnas (w = pz × ancho trib.) y cubierta → largueros; ninguna área recibe carga."""
    s = Sitio(VR=181.17, categoria=3, altitud=10, temperatura=8.2)
    e = EdificioCerrado(s, ancho=60, largo=80, h_alero=6, h_cumbrera=9, techo="dos_aguas", direcciones=[0],
                        carga_muros="columnas", carga_cubierta="largueros", sep_marcos=8, A_ppal_muro=48)
    r = e.calcular()
    m = FakeSapModel()
    nave(m, ox=0.0, oy=0.0)
    for i, y in enumerate([0.0, 8.0, 16.0]):
        m.barra(f"C{i}a", (0, y, 0), (0, y, 6))
        m.barra(f"C{i}b", (60, y, 0), (60, y, 6))
    for i, x in enumerate([0.0, 15.0, 30.0]):
        m.barra(f"L{i}", (x, 0, 6 + x * 0.1), (x, 16, 6 + x * 0.1))
    _exp(m, r, csi.Transformacion("X", None), modo="columnas+largueros", patrones=["W0_T1_I1"])
    assert not m.cargas_area
    q = e.qh()
    c = [c for c in m.cargas_barra if c[0] == "C1a"]
    assert c and c[0][5] == pytest.approx((0.8 * q + 0.2 * q) * 8, rel=1e-6)       # barlovento, Cpi = −0.2
    assert any(c[0] == "L1" for c in m.cargas_barra)
    assert csi.modos("columnas+areas") == ("columnas", "areas") and csi.modos("marcos") == ("columnas", "vigas")


def test_largueros_arco():
    from viento.casos.arco import NaveArco
    s = Sitio(VR=126.8, categoria=2, altitud=5, temperatura=13.7)
    a = NaveArco(s, d=16, b=24, h=0, rc=8, direcciones=[0], carga_cubierta="largueros", sep_largueros=1.5)
    r = a.calcular()
    m = FakeSapModel()
    lar = a.largueros()
    for i, (x, z, n, trib) in enumerate(lar):
        m.barra(f"L{i}", (x, 0, z), (x, 24, z))
    m.punto(0, 0, 0)
    _exp(m, r, csi.Transformacion("X", None), modo="areas+largueros", patrones=[r.patrones[0].nombre])
    k = len(lar) // 2
    carga = [c for c in m.cargas_barra if c[0] == f"L{k}" and c[2] == 6]
    x, z, n, trib = lar[k]
    pz = r.patrones[0].presion_largueros((x, 12.0, z), n)
    assert carga and carga[0][5] == pytest.approx(-pz * trib * n[2], rel=2e-3)


def test_vigas_perimetrales_principales():
    """Vigas principales en el perímetro con largueros encima: la viga perimetral no recibe carga directa."""
    s = Sitio(VR=181.17, categoria=3, altitud=10, temperatura=8.2)
    e = EdificioCerrado(s, ancho=60, largo=80, h_alero=6, h_cumbrera=9, techo="dos_aguas", direcciones=[0],
                        carga_cubierta="largueros", sep_largueros=1.5, vigas_perimetrales="principales")
    r = e.calcular()
    m = FakeSapModel()
    nave(m, ox=0.0, oy=0.0)
    g = math.atan(3 / 30)
    for i, x in enumerate([30 * i / 20 for i in range(21)]):
        z = 6 + x * math.tan(g)
        m.barra(f"L{i}", (x, 0, z + 0.4), (x, 80, z + 0.4))     # largueros sobre las vigas
    m.barra("VP0", (0, 0, 6), (0, 80, 6))                       # viga perimetral del alero
    _exp(m, r, csi.Transformacion("X", None), modo="largueros", patrones=["W0_T1_I1"])
    assert not [c for c in m.cargas_barra if c[0] == "VP0"]
    assert [c for c in m.cargas_barra if c[0] == "L0"]
    from viento import modelo3d
    mod = modelo3d.generar(r)
    assert any(b["t"] == "Viga perimetral" for b in mod["barras"])
    assert "cubierta" in mod["superficies_sin_presion"]
    pres = list(mod["presiones"].values())[0]
    assert all(pres[i] is None for i, c in enumerate(mod["caras"]) if c["g"] == "Cubierta")
    assert any(pres[i] is not None for i, c in enumerate(mod["caras"]) if c["g"].startswith("Muro"))


def _con_ejes(m, seleccion=None):
    """Agrega al modelo simulado los ejes locales (eje 3 = normal por el orden de los nudos, como en CSI) y la selección."""
    def matriz(nombre, val, glob):
        pts = [m.puntos[p] for p in m.areas[nombre]]
        c, n, A = csi.poligono(pts)
        e1 = csi._unit(csi._resta(pts[1], pts[0]))
        e2 = csi._cruz(n, e1)
        return [[e1[0], e2[0], n[0], e1[1], e2[1], n[1], e1[2], e2[2], n[2]], 0]
    m.AreaObj.GetTransformationMatrix = matriz
    sel = seleccion or []
    m.SelectObj = _Obj()
    m.SelectObj.GetSelected = lambda n, t, nm: [len(sel), [5] * len(sel), list(sel), 0]


def test_areas_en_ejes_locales(resultado6):
    """Con ejes locales cada área recibe una sola presión en su eje 3, con el signo corregido; la fuerza es la misma."""
    e, r = resultado6
    mg, ml = FakeSapModel(), FakeSapModel()
    nave(mg), nave(ml)
    _con_ejes(ml)
    ig = _exp(mg, r, csi.Transformacion("X", None), modo="areas", locales=False)
    il = _exp(ml, r, csi.Transformacion("X", None), modo="areas", locales=True)
    pat = r.patrones[0].nombre
    assert all(d == 3 for n, p, v, d, rep in ml.cargas_area)
    for area in ("MX0", "MX1", "C1"):
        g = _fuerza_area(mg, area, pat)
        loc = _fuerza_area(ml, area, pat)[3]
        pts = [ml.puntos[p] for p in ml.areas[area]]
        n = csi.poligono(pts)[1]
        assert abs(loc - sum(g.get(4 + i, 0.0) * n[i] for i in range(3))) < 1e-6
    assert ig.fuerzas[pat] == pytest.approx(il.fuerzas[pat])
    assert any("hacia adentro" in t for t in il.resumen)


def test_solo_seleccionados(resultado6):
    e, r = resultado6
    m = FakeSapModel()
    nave(m)
    _con_ejes(m, ["C1", "MX0"])
    _exp(m, r, csi.Transformacion("X", None), modo="areas", seleccion=True)
    assert {n for n, *_ in m.cargas_area} == {"C1", "MX0"}
    m2 = FakeSapModel()
    nave(m2)
    _con_ejes(m2, [])
    with pytest.raises(csi.ErrorCSI):
        _exp(m2, r, csi.Transformacion("X", None), modo="areas", seleccion=True)


def test_barras_en_ejes_locales(resultado6):
    """Barras: toda la carga en el eje local 2 (sin descomponer), con el signo según el sentido del eje."""
    e, r = resultado6
    def modelo():
        m = FakeSapModel()
        for i, y in enumerate((50.0, 90.0, 130.0)):
            m.barra(f"CA{i}", (100.0, y, 0.0), (100.0, y, 6.0))
            m.barra(f"CB{i}", (160.0, y, 0.0), (160.0, y, 6.0))
        return m
    mg, ml = modelo(), modelo()
    # columnas verticales: eje 1 = +Z, eje 2 = +X (perpendicular a los muros x = 0 y x = claro), eje 3 = +Y
    ml.FrameObj.GetTransformationMatrix = lambda n, v, g: [[0.0, 1.0, 0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0], 0]
    ig = _exp(mg, r, csi.Transformacion("X", None), modo="marcos", locales=False)
    il = _exp(ml, r, csi.Transformacion("X", None), modo="marcos", locales=True)
    assert ml.cargas_barra and all(d in (2, 3) for n, p, d, *_ in ml.cargas_barra)
    # las columnas intermedias sólo llevan eje 2; las de esquina, la del testero en el eje 3
    assert all(d == 2 for n, p, d, *_ in ml.cargas_barra if n in ("CA1", "CB1"))
    pat = r.patrones[0].nombre
    gx = {(n, d1): v1 for n, p, d, d1, d2, v1, v2, rep in mg.cargas_barra if p == pat and d == 4}
    lx = {(n, d1): v1 for n, p, d, d1, d2, v1, v2, rep in ml.cargas_barra if p == pat and d == 2}
    assert gx and all(abs(lx[k] - v) < 1e-6 for k, v in gx.items())      # mismo valor y signo que la componente X
    assert ig.fuerzas[pat] == pytest.approx(il.fuerzas[pat])
    assert not any("más de 10°" in t for t in il.resumen)


def test_nombres_de_patrones_y_carga_uniforme(resultado6):
    """Patrones con el formato del usuario y una sola carga uniforme (0 a 1) por barra."""
    from viento import combinaciones as CB
    e, r = resultado6
    nom = CB.nombres_patrones([(p.nombre, p.descripcion) for p in r.patrones])
    assert set(nom.values()) >= {"V00-CUB1", "V00-CUB2"} or any(v.startswith("V00") for v in nom.values())
    assert all(v.startswith(("V00", "V90")) for v in nom.values()) and len(set(nom.values())) == len(nom)
    m = FakeSapModel()
    for i, y in enumerate((50.0, 90.0, 130.0)):
        m.barra(f"CA{i}", (100.0, y, 0.0), (100.0, y, 6.0))
        m.barra(f"CB{i}", (160.0, y, 0.0), (160.0, y, 6.0))
    m.LoadPatterns.GetNameList = lambda n, l: [len(m.patrones), [p for p, t in m.patrones], 0]
    csi.exportar(m, r, csi.Transformacion("X", None), modo="marcos")
    assert [p for p, t in m.patrones] == [nom[p.nombre] for p in r.patrones]
    # una sola carga por barra, patrón y dirección, de 0 a 1
    vistos = {}
    for n, p, d, d1, d2, v1, v2, rep in m.cargas_barra:
        assert (d1, d2) == (0.0, 1.0) and v1 == v2
        vistos[(n, p, d)] = vistos.get((n, p, d), 0) + 1
    assert set(vistos.values()) == {1}
