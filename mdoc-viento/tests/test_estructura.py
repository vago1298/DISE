"""Estructura 3D de la nave, perfiles, planos 2D (SVG/DXF), canalones y formularios nuevos."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

import pytest                                                        # noqa: E402
from viento import modelo3d, perfiles, planos                        # noqa: E402
from viento.canalones import Canalones                               # noqa: E402
from viento.proyecto import cargar_proyecto                          # noqa: E402

BASE = {"ancho": 36, "largo": 48, "h_alero": 6, "h_cumbrera": 8.4, "techo": "dos_aguas", "sep_marcos": 8,
        "sep_col_testero": 6, "direcciones": [0]}


def _modelo(**d):
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150}, "datos": dict(BASE, **d)}).calcular()
    return r, modelo3d.generar(r)


@pytest.mark.parametrize("tipo", ["laminado", "triangular", "paralelas"])
@pytest.mark.parametrize("techo", ["dos_aguas", "un_agua", "plano"])
def test_tipos_de_marco(tipo, techo):
    _, m = _modelo(tipo_marco=tipo, techo=techo, h_cumbrera=6 if techo == "plano" else 8.4)
    tipos = {b["t"] for b in m["barras"]}
    assert {"Columna", "Larguero de cubierta", "Larguero de muro"} <= tipos
    if tipo == "laminado":
        assert "Viga de marco" in tipos and "Diagonal" not in tipos
    else:
        assert {"Cuerda superior", "Cuerda inferior", "Montante", "Diagonal"} <= tipos
    # todas las barras con sección real tienen su contorno
    assert all(b["k"] in m["secciones"] for b in m["barras"] if "k" in b)
    assert m["plano"]["tipo"] == ("paralelas" if techo == "plano" and tipo == "triangular" else tipo)


def test_columna_central_automatica():
    _, m = _modelo(tipo_marco="triangular")
    assert m["plano"]["central"] and any(b["t"] == "Columna central" for b in m["barras"])
    _, m = _modelo(tipo_marco="triangular", ancho=20)
    assert not m["plano"]["central"]
    _, m = _modelo(ancho=20, columna_central="si")
    assert any(b["t"] == "Columna central" for b in m["barras"])
    assert any(c["t"] == "base_central" for c in m["conexiones"])


def test_armadura_triangular_geometria():
    """Cuerda inferior horizontal, peralte en el apoyo = peralte_apoyo y montantes bajo los largueros."""
    _, m = _modelo(tipo_marco="triangular", peralte_apoyo=0.5)
    p = m["plano"]
    zi = {round(z, 6) for _, z in p["z_inf"]}
    assert len(zi) == 1
    x0, zs0 = p["z_sup"][0]
    assert zs0 - p["z_inf"][0][1] == pytest.approx(0.5, abs=1e-6)
    mont = [x for n, a, b in p["marco"] if n == "Montante" for x in (a[0],)]
    lg = set(round(x, 3) for x in p["largueros"])
    assert sum(round(x, 3) in lg for x in mont) >= len(mont) - 3


def test_perfiles_cf_y_2cf():
    _, m = _modelo(perfiles={"larguero_cub": {"serie": "2CF_C", "perfil": "CF 8x2.5 cal 12"},
                             "cuerda_sup": {"serie": "2CF_E", "perfil": "CF 6x2 cal 14"}}, tipo_marco="paralelas")
    lc = [b for b in m["barras"] if b["t"] == "Larguero de cubierta"]
    assert lc and lc[0]["pf"] == "2 CF 8x2.5 cal 12" and len(m["secciones"][lc[0]["k"]]) == 10   # 2 C con labios
    s = perfiles.seccion("CF", perfiles.CATALOGO["CF"]["CF 6x2 cal 14"])
    us = [p[0] for c in s for p in c]
    vs = [p[1] for c in s for p in c]
    assert max(vs) - min(vs) == pytest.approx(0.152) and max(us) - min(us) == pytest.approx(0.051)
    assert perfiles.elegir({}, "columna", 0.403)[1] == "W 410x53"


def test_aberturas_cotas_y_largueros_de_muro():
    _, m = _modelo(aberturas=[{"tipo": "porton", "muro": "y0", "x": 18, "ancho": 6, "alto": 5, "z0": 0, "n": 1, "sep": 0},
                              {"tipo": "ventana", "muro": "x0", "x": 4, "ancho": 3, "alto": 1.2, "z0": 3.6, "n": 6,
                               "sep": 8}], altura_block=1.2, abertura={"muro": "x1", "posicion": 20, "r": 3,
                                                                     "ancho": 5, "alto": 4})
    grupos = [c["g"] for c in m["caras"] if c.get("rgb")]
    assert grupos.count("Ventana") == 6 and "Portón de cortina" in grupos
    assert any(g.startswith("Abertura dominante") for g in grupos)
    assert any(c.get("t", "").startswith("A. claro 36.00") for c in m["cotas"])
    assert any(c.get("t", "").startswith("B. longitud 48.00") for c in m["cotas"])
    assert any("pendiente" in c.get("t", "") for c in m["cotas"])
    # los largueros del testero se interrumpen en el portón (x = 15 a 21 m, z ≤ 5 m)
    lm = [b for b in m["barras"] if b["t"] == "Larguero de muro" and b["a"][1] < 0.5 and b["a"][2] < 5]
    assert lm and not any(min(b["a"][0], b["b"][0]) < 18 < max(b["a"][0], b["b"][0]) for b in lm)
    assert len(m["lineas"]) > 100                          # juntas del block y persianas


def test_conexiones_detalladas():
    _, m = _modelo(tipo_marco="triangular")
    t = {c["t"] for c in m["conexiones"]}
    assert {"base", "base_central", "armadura_columna", "nudo_armadura", "clip", "tornapunta", "tensor",
            "larguero_muro", "contraventeo"} <= t
    c = next(c for c in m["conexiones"] if c["t"] == "clip")
    assert c["lc"] in m["secciones"] and c["apoyo"] in m["secciones"]


def test_planos_svg_y_dxf(tmp_path):
    _, m = _modelo(tipo_marco="triangular", aberturas=[{"tipo": "porton", "muro": "x0", "x": 12, "ancho": 5, "alto": 4.5,
                                                         "z0": 0, "n": 1, "sep": 0}])
    s = planos.svg_todos(m["plano"])
    assert set(s) == {"planta", "marco", "lateral", "testero"}
    assert all(v.startswith("<svg") and v.endswith("</svg>") for v in s.values())
    assert "48.00 m" in s["planta"] and "36.00 m" in s["marco"] and "Portón" in s["lateral"]
    d = planos.dxf(planos.todos(m["plano"]))
    assert d.startswith("0\nSECTION") and d.rstrip().endswith("EOF") and "LINE" in d and "TEXT" in d
    cuadro = dict(planos.cuadro_perfiles(m["plano"]))
    assert "cuerda_sup" in cuadro and "viga" not in cuadro


def test_canalones_ejemplo():
    """Nave de 12 × 27 m a dos aguas, i = 150 mm/h, bajantes Ø 75 mm cada 4.5 m (como el ejemplo de eGsteel3D)."""
    r = Canalones(ancho=12, largo=27, intensidad=150, diametro=75, sep_max=4.5).calcular()
    assert r["ok"] and r["n_bajantes"] == 14
    q = float(r["filas"][0][3])
    assert q == pytest.approx(0.95 * 150 * 6 * 27 / 3600, abs=0.01)
    mat = {m[0].split(" (")[0].split(" Ø")[0]: m[1] for m in r["materiales"]}
    assert mat["Tapas de extremo"] == 4 and mat["Codo PVC 90°"] == 28 and mat["Empalmes / traslapes de lámina"] == 16
    r = Canalones(ancho=30, largo=80, intensidad=250, b=0.10, h=0.08, diametro=75).calcular()
    assert r["n_bajantes"] > 4
    assert r["planta"].startswith("<svg") and r["seccion"].startswith("<svg")


def test_formularios_y_servidor():
    from app import servidor
    f = servidor.api("/api/formularios", {})
    ids = {c.get("id") for c in f["casos"]["edificio"]["campos"]}
    assert {"tipo_marco", "columna_central", "aberturas", "perfiles", "tensores", "altura_block"} <= ids
    assert any(c.get("tipo") == "mapa_isotacas" for c in f["sitio"])
    ui = servidor.motor_a_ui({"caso": "edificio", "sitio": {"VR": 150, "categoria": 2},
                              "datos": dict(BASE, tipo_marco="paralelas",
                                            aberturas=[{"tipo": "ventana", "muro": "x0", "x": 4, "ancho": 3, "alto": 1,
                                                        "z0": 3, "n": "2", "sep": 8}],
                                            perfiles={"columna": {"serie": "W", "perfil": "W 310x38.7"}})})
    p = servidor.api("/api/planos", {"proyecto": ui})
    assert "marco" in p and ["columna", "W 310x38.7"] in p["perfiles"]
    c = servidor.api("/api/canalones", {"datos": {"ancho": 12, "largo": 27, "diametro": 75, "techo": "dos_aguas"}})
    assert c["n_bajantes"] >= 2
    for k in ("T10", "T50", "T200", "Q5", "Q15", "tornados"):
        assert os.path.isfile(os.path.join(servidor.WEB, "figuras", f"isotacas_{k}.jpg"))


def test_diagrama_longitudes():
    from viento.reportes import diagramas
    r, _ = _modelo()
    svg = diagramas.a_svg(diagramas.generar(r, 0))
    assert "Cubierta:" in svg and "Muros laterales:" in svg and "h = 6.00 m" in svg and "7.20 m" in svg


def test_columnas_tambien_largueros_lineales():
    """Al pedir columnas en kgf/m, los largueros de cubierta y de muro también salen en kgf/m (no en kgf/m²)."""
    r, m = _modelo(carga_muros="columnas", crujias_y=6, crujias_x=6)
    assert any(t.titulo.startswith("Cargas en largueros de cubierta") for t in r.tablas)
    assert any(t.titulo.startswith("Cargas en columnas de muros") for t in r.tablas)
    tipos = {m["barras"][i]["t"] for i, *_ in next(iter(m["lineales"].values()))}
    assert {"Larguero de cubierta", "Larguero de muro", "Columna"} <= tipos
    assert set(m["superficies_sin_presion"]) == {"cubierta", "muros"}
    pres = next(iter(m["presiones"].values()))
    assert all(pres[i] is None for i, c in enumerate(m["caras"]) if c["g"] == "Cubierta")


def test_crujias_desiguales_y_orillas():
    """Anchos de crujía 8, 12, 12, 8 m → ejes 0, 8, 20, 32, 40; las columnas de orilla llevan la mitad del ancho."""
    from viento.proyecto import ejes_de_anchos
    assert ejes_de_anchos([8, 12, 12], 40) == [0, 8, 20, 32, 40]
    assert ejes_de_anchos([30, 20], 40) == [0, 30, 40]
    r = cargar_proyecto({"caso": "edificio", "sitio": {"VR": 150},
                         "datos": dict(BASE, largo=40, carga_muros="columnas", crujias_y=4, anchos_crujias_y=[8, 12, 12, 8],
                                       crujias_x=3, anchos_crujias_x=[10, 16, 10])}).calcular()
    t = next(t for t in r.tablas if t.titulo.startswith("Cargas en columnas de muros"))
    A = [f for f in t.filas if f[0].startswith("A")]
    assert [float(f[2]) for f in A] == [0, 8, 20, 32, 40] and [float(f[4]) for f in A] == [4, 10, 12, 10, 4]
    assert A[0][-1].startswith("orilla") and A[1][-1] == "intermedia"
    T = [f for f in t.filas if f[0].startswith("T")]
    assert [float(f[2]) for f in T] == [0, 10, 26, 36]
    lc = next(t for t in r.tablas if t.titulo.startswith("Cargas en largueros de cubierta"))
    assert lc.filas[0][-1].startswith("orilla")
    from app import servidor
    ui = {"caso": "edificio", "sitio": {"VR": 150, "categoria": 2}, "datos": {"ancho": 36, "largo": 40, "h_alero": 6,
          "h_cumbrera": 8, "crujias_y": 4, "anchos_crujias_y": [8, 12, 12, 8], "carga_muros": "columnas"}}
    assert servidor.ui_a_motor(ui)["datos"]["anchos_crujias_y"] == [8, 12, 12, 8]


def test_cabana_tipo_a():
    """Cabaña A: sin muros longitudinales, faldón de barlovento con 0.8 sen γ, envolvente triangular en 3D
    y fuerzas en la base iguales a la integral de las presiones."""
    import math
    r = cargar_proyecto({"caso": "cabana_a", "sitio": {"VR": 150},
                         "datos": {"ancho": 6, "largo": 8, "altura": 8, "h_piso": 0.6, "crujias_y": 4}}).calcular()
    t0 = next(t for t in r.tablas if t.titulo.startswith("Estructura principal – θ = 0°"))
    assert not any(str(f[0]).startswith(("Muro de barlovento", "Muro de sotavento")) for f in t0.filas)
    g = math.degrees(math.atan(8 / 3))
    cb2 = next(f for f in t0.filas if "barlovento" in f[0] and "caso 2" in f[0])
    assert abs(cb2[2] - round(0.8 * math.sin(math.radians(g)), 3)) < 2e-3
    base = next(t for t in r.tablas if t.titulo.startswith("Fuerzas de viento en la base"))
    assert len(base.filas) == len(r.patrones)
    m = modelo3d.generar(r)
    assert m["info"]["tipo"] == "cabana_a"
    assert not any(c["g"].startswith("Muro") for c in m["caras"])
    assert any(b["t"] == "Pilote" for b in m["barras"])
    # cortante en x con θ = 0°: barlovento empuja, sotavento succiona → Fx > 0
    from viento.casos.cabana_a import CabanaA
    assert isinstance(cargar_proyecto({"caso": "cabana_a", "sitio": {"VR": 150}, "datos": {}}), CabanaA)
    assert float(base.filas[0][1].split(":")[1].rstrip("⟧")) > 0


def test_cabana_a_testeros_abiertos():
    """Testeros abiertos: sin carga en el triángulo abierto y Cpi de la Tabla 3.8."""
    base = {"ancho": 6, "largo": 8, "altura": 8, "h_piso": 0.6, "crujias_y": 4}
    c = cargar_proyecto({"caso": "cabana_a", "sitio": {"VR": 150}, "datos": dict(base, testeros_abiertos="ambos")})
    assert c.cpi(0) == [-0.30] and c.cpi(90) == [-0.10, 0.20]
    r = c.calcular()
    m = modelo3d.generar(r)
    assert not any(g["g"].startswith("Testero") for g in m["caras"])
    t90 = next(t for t in r.tablas if t.titulo.startswith("Estructura principal – θ = 90°"))
    assert not any("Testero" in str(f[0]) for f in t90.filas)
    c1 = cargar_proyecto({"caso": "cabana_a", "sitio": {"VR": 150}, "datos": dict(base, testeros_abiertos="y0")})
    assert abs(max(c1.cpi(90)) - 0.8) < 1e-9          # abertura en barlovento, r ≥ 6: Cpi = Cpe = 0.8
