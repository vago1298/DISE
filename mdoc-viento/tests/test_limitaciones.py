"""Pruebas de las funciones agregadas en la versión 1.1:
cambio de rugosidad, criterio óptimo, vórtices, galopeo, aceleraciones, unidades,
correcciones de ciudades, diagramas de zonas y modelo 3D."""
import os
import re
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from viento import ciudades, modelo3d                                    # noqa: E402
from viento.proyecto import EJEMPLOS, cargar_proyecto                     # noqa: E402
from viento.unidades import Unidades, formatear_resultado, limpiar        # noqa: E402
from viento.velocidad import Sitio                                        # noqa: E402
from viento.reportes import diagramas                                     # noqa: E402

EJ5 = "Ejemplo 5 – Edificio de 61 niveles (Mérida)"
EJ6 = "Ejemplo 6 – Nave industrial a dos aguas (San José del Cabo)"


def _num(t):
    return float(re.search(r"-?\d+\.\d+", limpiar(str(t)).replace(" ", "")).group(0))


# ------------------------------------------------------------------ cambio de rugosidad
def test_ejemplo2_factor_exposicion_corregido():
    """Ejemplo de aplicación 2, pp. 211-212: Frzc(20 m) = 0.78."""
    s = Sitio(VR=150, categoria=3, h_ref=20,
              rugosidad=[{"categoria": 3, "longitud": 500}, {"categoria": 4, "longitud": 2000}, {"categoria": 2}])
    fc, partes, xj, Dp = s.Frzc(20)
    assert xj == pytest.approx(400) and Dp == pytest.approx(800)
    assert [(c, round(L)) for c, L, _ in partes] == [(3, 100), (4, 700)]
    assert fc == pytest.approx(0.78, abs=0.005)
    assert s.Frz(20) == pytest.approx(fc)


def test_rugosidad_homogenea_no_cambia():
    s = Sitio(VR=150, categoria=3, h_ref=20, rugosidad=[{"categoria": 3}])
    assert s.Frz(20) == pytest.approx(Sitio(VR=150, categoria=3).Frz(20))


# ------------------------------------------------------------------ criterio óptimo
def test_criterio_optimo_en_memoria():
    s = Sitio(VR=274, grupo="B", criterio="optimo", ciudad="Manzanillo, Col.")
    textos = " ".join(t for t, _ in s.pasos(10))
    assert "Q = 5" in textos and "óptima" in textos


# ------------------------------------------------------------------ vórtices y aceleraciones (ejemplo 5)
@pytest.fixture(scope="module")
def ej5():
    e = cargar_proyecto(EJEMPLOS[EJ5])
    return e, e.calcular()


def test_ej5_vortices(ej5):
    """pp. 320-321: V'D = 45.61 m/s; Vcrit = 95.83 (θ = 0°) y 62.50 m/s (θ = 90°); se desprecian."""
    e, r = ej5
    v0, v90 = e.vortices(0), e.vortices(90)
    assert v0["VDH"] == pytest.approx(45.61, abs=0.02)
    assert v0["Vcrit"] == pytest.approx(95.83, abs=0.01)
    assert v90["Vcrit"] == pytest.approx(62.50, abs=0.01)
    assert v0["despreciable"] and v90["despreciable"]
    assert not any("vórtices" in t.titulo.lower() for t in r.tablas)


def test_ej5_aceleracion(ej5):
    """Tabla E.5.19, pp. 324-326: Ẍmáx(H) = 0.1651 m/s² = 16.83 mili-g > 11.53 mili-g (oficinas)."""
    e, r = ej5
    t = r.tabla("Aceleración y desplazamiento máximos en la dirección del viento – θ = 0°")
    f3 = [f for f in t.filas if f[0] == "3.00"][0]
    assert f3[1] == pytest.approx(0.0849, abs=1e-4)
    assert f3[2] == pytest.approx(0.0042, abs=1e-4)
    fH = t.filas[-1]
    assert fH[3] == pytest.approx(0.1651, rel=0.005)
    assert fH[4] == pytest.approx(16.83, rel=0.005)
    assert "11.53 mili-g" in t.nota and "NO CUMPLE" in t.nota
    sv = e.servicio(0, -0.5)
    assert sv["R"] == pytest.approx(0.717, abs=0.002)
    assert sv["Kb"] == pytest.approx(1.350, abs=0.001)
    assert sv["kp"] == pytest.approx(3.355, abs=0.001)


def test_ej5_galopeo(ej5):
    e, _ = ej5
    g = e.galopeo(90, e.vortices(90)["Vcrit"])
    assert g["aG"] == pytest.approx(1.7 + 0.3 * (46 / 30 - 1.5) / 0.5, abs=1e-6)     # Tabla B.1, d/b = 1.53
    assert g["VCG"] > 1.25 * g["VDH"]


def test_vortices_significativos_generan_fuerzas():
    p = {"caso": "dinamico", "sitio": {"VR": 200, "categoria": 1},
         "datos": {"H": 120, "ancho_x": 12, "ancho_y": 12, "alturas_entrepiso": [3.0] * 40, "n1_x": 0.25,
                   "n1_y": 0.25, "zeta": 0.01, "densidad": 150, "VR_servicio": 140}}
    e = cargar_proyecto(p)
    r = e.calcular()
    assert not e.vortices(0)["despreciable"]
    t = [t for t in r.tablas if "vórtices" in t.titulo.lower()]
    assert t and any(pp.nombre == "WV0" for pp in r.patrones)
    assert e.vortices(0)["Y"] > 0


# ------------------------------------------------------------------ unidades
def test_unidades_kgf_coinciden_con_el_manual():
    u = Unidades.de_dict()
    assert (u.P, u.W, u.F) == ("kgf/m²", "kgf/m", "kgf")
    assert u.numero("P", 1131.94) == "115.60"            # Tabla E.6.1: 1131.94 Pa (115.60 kg/m²)
    assert float(u.numero("P", 2393.66)) == pytest.approx(244.47, abs=0.02)   # Tabla E.5.13
    assert Unidades.de_dict({"sistema": "personal", "P": "kgf/cm²"}).numero("P", 1131.94) == "0.01156"
    assert Unidades.de_dict({"sistema": "SI"}).texto("P", 1131.94) == "1 131.94 Pa"


def test_resultado_formateado_sin_marcas():
    r = cargar_proyecto(EJEMPLOS[EJ6]).calcular()
    for sis in ("kgf", "SI", "kN", "tf", "ingles", "kgfcm"):
        rf = formatear_resultado(r, Unidades.de_dict({"sistema": sis}))
        todo = str([rf.pasos, rf.datos, rf.advertencias]) + str([(t.titulo, t.columnas, t.filas, t.nota) for t in rf.tablas])
        assert "⟦" not in todo
    rf = formatear_resultado(r, Unidades.de_dict())
    t = rf.tabla("Estructura principal – θ = 0°: viento normal a la cumbrera, en +x")
    assert "kgf/m²" in " ".join(t.columnas)
    assert t.filas[0][-1] == "115.60"
    m = rf.tabla("Presiones por marco – θ = 0°: viento normal a la cumbrera, en +x")
    assert "kgf/m" in m.columnas[-1] and "→" in m.filas[0][-1]


# ------------------------------------------------------------------ ciudades
def test_correcciones_de_ciudades():
    assert ciudades.buscar("Metepec, Edo. Méx.")["Q15"] == pytest.approx(152.99)
    m = ciudades.buscar("Manzanillo, Col.")
    assert m["altitud"] < 50 and m["altitud_manual"] == 2244 and m["nota"]
    assert ciudades.buscar("Villahermosa, Tab.")["altitud"] < 50
    assert ciudades.buscar("Mérida, Yuc.")["nota"] == ""
    for c in ciudades.todas():
        assert c["Q15"] >= c["Q5"], c["ciudad"]


# ------------------------------------------------------------------ diagramas y 3D
def test_diagramas_de_zonas():
    for caso, datos in (("techo_aislado", {}), ("voladizo", {"h": 4, "Lv": 3, "b": 12}),
                        ("letrero", {"H": 12, "h": 4, "b": 30}),
                        ("claros_multiples", {"n_claros": 3, "claro": 15, "largo": 40, "h_alero": 6, "h_cumbrera": 8}),
                        ("sierra", {"n_claros": 4, "claro": 10, "largo": 40, "h_alero": 6, "h_cumbrera": 9})):
        r = cargar_proyecto({"caso": caso, "sitio": {"VR": 150}, "datos": datos}).calcular()
        dirs = diagramas.direcciones(r)
        assert dirs, caso
        for th in dirs:
            prims = diagramas.generar(r, th)
            assert len(prims) > 5 and diagramas.a_svg(prims).startswith("<svg")


def test_modelo3d_usa_las_mismas_presiones_que_la_exportacion():
    r = cargar_proyecto(EJEMPLOS[EJ6]).calcular()
    m = modelo3d.generar(r)
    assert len(m["caras"]) > 100 and len(m["barras"]) > 50
    assert {c["t"] for c in m["conexiones"]} >= {"base", "rodilla", "cumbrera"}
    p = [v for v in m["presiones"]["W0_T1_I1"] if v is not None]
    assert max(p) == pytest.approx(1131.94, abs=1.0)            # muro de barlovento, Tabla E.6.1
    assert len(m["presiones"]) == len(r.patrones)


def test_letrero_divergencia_torsional():
    r = cargar_proyecto({"caso": "letrero", "sitio": {"VR": 150},
                         "datos": {"H": 12, "h": 4, "b": 10, "k_theta": 5e5, "hd": 0.3}}).calcular()
    assert any("Divergencia torsional" in t for t, _ in r.pasos)


# ------------------------------------------------------------------ versión 1.2
def test_cuatro_direcciones_por_defecto():
    for nombre in (EJ6, EJ5, "Ejemplo 7 – Nave con cubierta cilíndrica (Campeche)"):
        r = cargar_proyecto(EJEMPLOS[nombre]).calcular()
        assert diagramas.direcciones(r) == [0, 90, 180, 270]
        for th in (0, 90, 180, 270):
            assert len(diagramas.generar(r, th)) > 5
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150}, "datos": {"ancho": 20, "largo": 40, "h_alero": 6}}).calcular()
    assert {p.direccion for p in r.patrones} == {(1.0, 0.0, 0.0), (-1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, -1.0, 0.0)}


def test_techo_aislado_tres_tipos_y_cuatro_direcciones():
    for tipo in ("un_agua", "dos_aguas", "invertido"):
        r = cargar_proyecto({"caso": "techo_aislado", "sitio": {"VR": 150},
                             "datos": {"tipo": tipo, "gamma": 15, "h": 5, "d": 10, "b": 20}}).calcular()
        assert diagramas.direcciones(r) == [0, 90, 180, 270]
        assert {p.nombre[:-3] for p in r.patrones} == {"WA0", "WA90", "WA180", "WA270"}
        m = modelo3d.generar(r)
        assert set(m["presiones"]) == {p.nombre for p in r.patrones}
    # Fig 3.12(a): con θ = 0° el viento llega por el borde alto (x = 0)
    caras = modelo3d.generar(cargar_proyecto({"caso": "techo_aislado", "sitio": {"VR": 150},
                                              "datos": {"tipo": "un_agua", "gamma": 15, "h": 5, "d": 10,
                                                        "b": 20}}).calcular())["caras"]
    z0 = max(p[2] for c in caras for p in c["v"] if p[0] < 0.01)
    z1 = max(p[2] for c in caras for p in c["v"] if p[0] > 9.99)
    assert z0 > z1


def test_claros_multiples_180_invierte_letras():
    r = cargar_proyecto({"caso": "claros_multiples", "sitio": {"VR": 150},
                         "datos": {"n_claros": 3, "claro": 15, "largo": 40, "h_alero": 6, "h_cumbrera": 8}}).calcular()
    m = modelo3d.generar(r)
    i = next(k for k, c in enumerate(m["caras"]) if c["g"] == "Muro x = 0")
    zon = r.dibujo["dirs"][0]["zonas"]
    assert m["presiones"]["Z0"][i] == pytest.approx(zon["a"], abs=0.01)
    assert m["presiones"]["Z180"][i] == pytest.approx(zon["s"], abs=0.01)


def test_lista_completa_de_ciudades():
    nombres = [c["ciudad"] for c in ciudades.todas()]
    assert len(nombres) == len(set(nombres)) == 176
    for n in ("Cd. Guzmán, Jal.", "Hidalgo del Parral, Chih.", "Tuxtla Gutiérrez, Chis.", "Los Reyes Acaquilpan, Edo. Méx.",
              "Soto la Marina, Tamps.", "Zapopan, Jal.", "Acapulco, Gro."):
        assert n in nombres, n


# ------------------------------------------------------------------ versión 1.4: columnas y largueros en arco/aislado
def test_columnas_edificio_ejemplo6():
    p = dict(EJEMPLOS[EJ6])
    p["datos"] = dict(p["datos"], carga_muros="columnas")
    r = cargar_proyecto(p).calcular()
    t = r.tabla("Cargas en columnas de muros – θ = 90°: viento paralelo a la cumbrera, en +y")
    a2 = next(f for f in t.filas if f[0] == "A2")
    assert a2[8] == pytest.approx(-0.566, abs=0.001) and a2[9] == pytest.approx(0.869, abs=0.001)   # Tabla E.6.4
    w = _num(limpiar(a2[10]).split("→")[1])
    assert w == pytest.approx(_num(a2[10]) * 8, rel=1e-4)                                         # w = pz × 8 m
    assert {f[0][0] for f in t.filas} == {"A", "B", "T", "U"}
    m = modelo3d.generar(r)
    assert m["lineal_muros"] and len(m["lineales"]["W0_T1_I1"]) >= 44


def test_columnas_posiciones_propias():
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": {"ancho": 20, "largo": 30, "h_alero": 6, "h_cumbrera": 8, "direcciones": [0],
                                   "carga_muros": "columnas", "ejes_col_largo": [0, 7, 15, 30]}}).calcular()
    t = r.tablas[[x.titulo for x in r.tablas].index("Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera, en +x")]
    anchos = [float(f[4]) for f in t.filas if f[0].startswith("A")]
    assert anchos == [3.5, 7.5, 11.5, 7.5]


def test_largueros_y_columnas_arco_y_aislado():
    p = dict(EJEMPLOS["Ejemplo 7 – Nave con cubierta cilíndrica (Campeche)"])
    p["datos"] = dict(p["datos"], carga_cubierta="largueros", carga_muros="columnas", sep_largueros=1.5)
    r = cargar_proyecto(p).calcular()
    titulos = [t.titulo for t in r.tablas]
    assert "Cargas en largueros de cubierta – θ = 0°: viento normal a la cumbrera" in titulos
    assert "Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera" in titulos
    m = modelo3d.generar(r)
    assert m["lineal_cubierta"] and m["lineal_muros"]
    for tipo in ("un_agua", "dos_aguas", "invertido"):
        r = cargar_proyecto({"caso": "techo_aislado", "sitio": {"VR": 150},
                             "datos": {"tipo": tipo, "gamma": 15, "h": 5, "d": 10, "b": 20,
                                       "carga_cubierta": "largueros"}}).calcular()
        t = [t for t in r.tablas if t.titulo.startswith("Cargas en largueros")]
        assert len(t) == 4
        m = modelo3d.generar(r)
        L = m["lineales"]["WA0_C1"]
        f0 = t[0].filas[0]
        assert L[0][1][0] == pytest.approx(_num(f0[7]) * float(f0[3]), rel=2e-3)


def test_numero_de_columnas():
    """5 columnas por muro longitudinal (Y) y 3 por testero (X), contando esquinas."""
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": {"ancho": 20, "largo": 40, "h_alero": 6, "h_cumbrera": 8, "direcciones": [0],
                                   "carga_muros": "columnas", "n_col_largo": 5, "n_col_testero": 3}}).calcular()
    t = r.tabla("Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera, en +x")
    a = [float(f[2]) for f in t.filas if f[0].startswith("A")]
    tt = [float(f[2]) for f in t.filas if f[0].startswith("T")]
    assert a == [0, 10, 20, 30, 40] and tt == [0, 10, 20]
    assert not r.advertencias or all("columnas a cada" not in x for x in r.advertencias)
    # un solo valor en «posiciones» se toma como separación y se avisa
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": {"ancho": 20, "largo": 40, "h_alero": 6, "direcciones": [0],
                                   "carga_muros": "columnas", "ejes_col_largo": [10]}}).calcular()
    assert any("un valor" in x for x in r.advertencias)


def test_crujias():
    """5 crujías en Y y 3 crujías en X → 6 y 4 ejes de columnas."""
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": {"ancho": 30, "largo": 50, "h_alero": 6, "h_cumbrera": 8, "direcciones": [0],
                                   "carga_muros": "columnas", "crujias_y": 5, "crujias_x": 3}}).calcular()
    t = r.tabla("Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera, en +x")
    assert [float(f[2]) for f in t.filas if f[0].startswith("A")] == [0, 10, 20, 30, 40, 50]
    assert [float(f[2]) for f in t.filas if f[0].startswith("T")] == [0, 10, 20, 30]
    assert any("5 crujías" in str(v) for _, v, _ in r.datos)
    assert any(t.titulo.startswith("Presiones por marco") for t in r.tablas)


def test_crujias_naves_y_formulario():
    """Claros múltiples y dientes de sierra: w (kgf/m) en columnas; los campos de crujías siempre visibles."""
    from app.formularios import CASOS
    for caso in ("edificio", "arco", "claros_multiples", "sierra"):
        cs = {c.get("id"): c for c in CASOS[caso]["campos"]}
        for k in ("carga_muros", "crujias_y", "ejes_col_largo"):
            assert "si" not in cs[k], (caso, k)
        ids = [c.get("id") or c.get("grupo") or c.get("tipo") for c in CASOS[caso]["campos"]]
        g = next(i for i, x in enumerate(ids) if str(x).startswith("Crujías,"))
        assert g < ids.index("direcciones" if "direcciones" in ids else "cpi"), caso   # arriba del formulario
        assert not any(c.get("si") for c in CASOS[caso]["campos"][g:g + 12] if c.get("id") in ("col_d", "col_bf"))
    for caso, d in (("claros_multiples", {"n_claros": 3, "claro": 15}), ("sierra", {"n_claros": 4, "claro": 10})):
        d.update(largo=40, h_alero=6, h_cumbrera=9, carga_muros="columnas", crujias_y=5)
        r = cargar_proyecto({"caso": caso, "sitio": {"VR": 150}, "datos": d}).calcular()
        t = [t for t in r.tablas if t.titulo.startswith("Cargas en columnas de muros")][0]
        assert [float(f[2]) for f in t.filas if f[0].startswith("A")] == [0, 8, 16, 24, 32, 40]
        assert [float(f[4]) for f in t.filas if f[0].startswith("B")] == [4, 8, 8, 8, 8, 4]


def test_largueros_de_muro():
    """3 largueros en un muro de 6 m → s = 1.5 m, z = 1.5, 3, 4.5; w = pz × 1.5 m; el testero sigue hasta la cubierta."""
    from viento import largueros_muro as LM
    assert LM.separacion(6, 3) == 1.5 and LM.separacion(6, 0, 2.0) == 2.0
    assert [z for z, _, _ in LM.niveles(6, 1.5)] == [1.5, 3.0, 4.5]
    assert [round(b - a, 3) for _, a, b in LM.niveles(6, 2.5)] == [2.5, 1.75]     # z = 2.5, 5.0
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": {"ancho": 30, "largo": 50, "h_alero": 6, "h_cumbrera": 8, "direcciones": [0],
                                   "carga_muros": "columnas_largueros", "crujias_y": 5, "n_largueros_muro": 3}}).calcular()
    assert r.tabla("Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera, en +x")
    t = r.tabla("Cargas en largueros de muro – θ = 0°: viento normal a la cumbrera, en +x")
    A = [f for f in t.filas if f[0].startswith("A") and f[10] == "—"]
    assert [f[2] for f in A] == ["1.50", "3.00", "4.50"] and all(f[3] == "1.500" for f in A)
    p = float(A[0][12].split("⟦P:")[1].split("⟧")[0]); w = float(A[0][12].split("⟦W:")[1].split("⟧")[0])
    assert abs(w - 1.5 * p) < 1e-6
    assert max(float(f[2]) for f in t.filas if f[0].startswith("T")) > 6      # testero bajo la cubierta
    for caso, d in (("arco", {"d": 16, "b": 24, "h": 3, "rc": 8}),
                    ("claros_multiples", {"n_claros": 3, "claro": 15, "largo": 40, "h_alero": 6, "h_cumbrera": 8}),
                    ("sierra", {"n_claros": 4, "claro": 10, "largo": 40, "h_alero": 6, "h_cumbrera": 9})):
        r = cargar_proyecto({"caso": caso, "sitio": {"VR": 150}, "datos": dict(d, carga_muros="largueros")}).calcular()
        assert any(t.titulo.startswith("Cargas en largueros de muro") and t.filas for t in r.tablas), caso

    # KL de la Tabla 3.6: MBA1 en barlovento y MLA2/MLA1 junto a la esquina de barlovento del testero
    mb = [f for f in t.filas if f[0] == "A1" and f[10] == "MBA1"][0]
    assert mb[11] == 1.5 and "KL sólo" in mb[-1]
    t1 = {f[10]: f for f in t.filas if f[0] == "T1"}
    assert t1["MLA2"][11] == 2.0 and t1["MLA1"][11] == 1.5 and t1["MLA2"][7].startswith("0.00 – 3.00")


def test_muros_con_vecino():
    """Muros con vecino pegado: Cpe = 0 (sólo Cpi) en tablas, columnas, largueros y exportación."""
    base = {"ancho": 30, "largo": 50, "h_alero": 6, "h_cumbrera": 8, "direcciones": [0], "carga_muros": "columnas_largueros",
            "crujias_y": 5, "crujias_x": 3, "n_largueros_muro": 3, "cpi_caso": "4"}
    obj = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150}, "datos": dict(base, muros_viento=["x0", "y0"])})
    r = obj.calcular()
    assert any("vecino" in a for a in r.advertencias)
    col = r.tabla("Cargas en columnas de muros – θ = 0°: viento normal a la cumbrera, en +x")
    b = [f for f in col.filas if f[0].startswith("B")]
    assert b and all(f[6] == "con vecino, sin viento" and f[8] == 0.0 for f in b)
    a = [f for f in col.filas if f[0].startswith("A")]
    assert all(f[6] == "barlovento" for f in a)
    lg = r.tabla("Cargas en largueros de muro – θ = 0°: viento normal a la cumbrera, en +x")
    assert all(f[8] == 0.0 for f in lg.filas if f[0].startswith(("B", "U")))
    pres = obj.presion_principal(0, 1, -0.2)
    assert abs(pres((30, 10, 3), (1, 0, 0)) - 0.2 * obj.qh()) < 1e-9           # sotavento con vecino: −Cpi·qh
    assert abs(pres((0, 10, 3), (-1, 0, 0)) - (0.8 * obj.sitio.qz(3) + 0.2 * obj.qh())) < 1e-9
    arco = cargar_proyecto({"caso": "arco", "sitio": {"VR": 150},
                            "datos": {"d": 16, "b": 24, "h": 3, "rc": 8, "carga_muros": "columnas", "muros_viento": ["x0"]}})
    ra = arco.calcular()
    assert any(f[6] == "con vecino, sin viento" for t in ra.tablas if t.titulo.startswith("Cargas en columnas")
               for f in t.filas)
