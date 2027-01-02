"""Combinaciones de carga para SAP2000/ETABS con un modelo simulado (sin Windows)."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from viento import combinaciones as CB, csi  # noqa: E402


class _LP:
    def __init__(self, d): self.d = d
    def GetNameList(self, n, l): return [len(self.d), list(self.d), 0]
    def GetLoadType(self, n, t): return [self.d[n], 0]


class _RC:
    def __init__(self): self.c = {}
    def GetNameList(self, n, l): return [len(self.c), list(self.c), 0]
    def GetTypeOAPI(self, n, t): return [self.c[n][0], 0]
    def GetCaseList(self, n, k, t, c, sf):
        f = self.c[n][1]
        return [len(f), [x[0] for x in f], [x[1] for x in f], [x[2] for x in f], 0]
    def Add(self, n, t): self.c[n] = [t, []]; return 0
    def Delete(self, n): self.c.pop(n); return 0
    def SetCaseList(self, n, t, c, sf): self.c[n][1].append((t, c, sf)); return [t, 0]


class _M:
    def __init__(self, pats):
        self.LoadPatterns, self.RespCombo = _LP(pats), _RC()


def test_crea_las_que_faltan():
    m = _M({"DEAD": 1, "PERMANENTE": 2, "VIVA MAX": 3, "VIVA INST": 3, "W0_T1_I1": 6, "W180_T1_I1": 6})
    # el usuario ya tiene la gravitacional y la de viento a 0°
    m.RespCombo.c["1.3 CM + 1.5 CVM"] = [0, [(0, "DEAD", 1.3), (0, "PERMANENTE", 1.3), (0, "VIVA MAX", 1.5)]]
    m.RespCombo.c["V00 FALLA"] = [0, [(0, "DEAD", 1.1), (0, "PERMANENTE", 1.1), (0, "VIVA INST", 1.1), (0, "W0_T1_I1", 1.1)]]
    txt = csi.crear_combinaciones(m, ["W0_T1_I1", "W180_T1_I1"], {"grupo": "B", "estilo": "formula"})
    c = m.RespCombo.c
    assert "1.1 CM + 1.1 CVI + 1.1 W180_T1_I1" in c and "0.9 CM + 1.1 W180_T1_I1" in c
    assert sorted(c["1.1 CM + 1.1 CVI + 1.1 W180_T1_I1"][1]) == sorted(
        [(0, "DEAD", 1.1), (0, "PERMANENTE", 1.1), (0, "VIVA INST", 1.1), (0, "W180_T1_I1", 1.1)])
    assert not any("W0_T1_I1" in n for n in c if n != "V00 FALLA" and not n.startswith("ENV"))   # no duplica 0°
    assert c["ENV DISEÑO"][0] == CB.ENVOLVENTE and (1, "V00 FALLA", 1.0) in c["ENV DISEÑO"][1]
    assert "CM + CVI + W180_T1_I1 (servicio)" in c and (1, "CM + CVI + W180_T1_I1 (servicio)", 1.0) in c["ENV SERVICIO"][1]
    assert any("VIVA MAX" in t for t in txt)


def test_modelo_vacio_y_grupo_a():
    p = CB.planear(["W0_T1_I1", "W90_T2_I2"], {"CM": 1, "CVM": 3, "CVI": 3}, {}, grupo="A", estilo="formula")
    n = [x[0] for x in p.crear]
    assert "1.5 CM + 1.7 CVM" in n and "0.9 CM + 1.1 W90_T2_I2" in n and "ENV DISEÑO" in n
    assert p.viva_max == "CVM" and p.viva_inst == "CVI" and p.muertas == ["CM"]


def test_nombres_como_los_del_usuario():
    vs = [f"W{t}_T{k}_I{j}" for t in (0, 90, 180, 270) for k in (1, 2) for j in (1, 2)]
    desc = {w: f"...; Cpi = {'-0.20' if w.endswith('I1') else '+0.00'}" for w in vs}
    p = CB.planear(vs, {"DEAD": 1, "PERMANENTE": 2, "VIVA MAX": 3, "VIVA INST": 3}, {}, descripciones=desc)
    n = {x[0] for x in p.crear}
    for esp in ("V00 FALLA CASO 1 CPI -0.20", "V180 FALLA CASO 2 CPI +0.00", "ESTABILIDAD V270 CASO 1 CPI -0.20",
                "SERVICIO V90 CASO 2 CPI +0.00", "1.3 CM + 1.5 CVM", "SERVICIO GRAVEDAD", "ENV DISEÑO"):
        assert esp in n, esp
    assert len([x for x in n if "FALLA" in x]) == 16
    # un solo Cpi y un solo caso: sin sufijos; y no se pisa una combinación tuya con el mismo nombre
    p2 = CB.planear(["W0_T1_I1"], {"DEAD": 1}, {"V00 FALLA": (0, [(0, "V00", 1.1)])})
    assert "V00 FALLA MDOC" in {x[0] for x in p2.crear}


def test_renombra_las_de_formula():
    m = _M({"DEAD": 1, "VIVA MAX": 3, "VIVA INST": 3, "W0_T1_I1": 6, "W0_T2_I1": 6})
    csi.crear_combinaciones(m, ["W0_T1_I1", "W0_T2_I1"], {"estilo": "formula"})
    assert "0.9 CM + 1.1 W0_T1_I1" in m.RespCombo.c
    csi.crear_combinaciones(m, ["W0_T1_I1", "W0_T2_I1"], {})          # ahora con los nombres del usuario
    c = m.RespCombo.c
    assert "0.9 CM + 1.1 W0_T1_I1" not in c and "ESTABILIDAD V00 CASO 1" in c and "V00 FALLA CASO 2" in c
    assert "1.3 CM + 1.5 CVM" in c and (1, "V00 FALLA CASO 1", 1.0) in c["ENV DISEÑO"][1]


def test_crea_el_caso_si_falta_y_comprueba():
    """Si ETABS no tiene el caso de carga del viento, SetCaseList lo rechaza: se crea el caso y se vuelve a agregar."""
    m = _M({"Dead": 1, "PERMANENTE": 2, "VIVA MAX": 3, "VIVA INST": 3, "V270-CUB2-CPI+0.20": 6})
    casos = {"Dead", "PERMANENTE", "VIVA MAX", "VIVA INST"}

    class _LC:
        def GetNameList(self, n, l): return [len(casos), sorted(casos), 0]
    lc = _LC()
    lc.StaticLinear = type("S", (), {"SetCase": lambda self, n: casos.add(n) or 0,
                                      "SetLoads": lambda self, *a: 0})()
    m.LoadCases = lc
    orig = m.RespCombo.SetCaseList

    def set_case(n, t, c, sf):
        if t == 0 and c not in casos:
            return [t, 1]                              # como ETABS: error si el caso no existe
        return orig(n, t, c, sf)
    m.RespCombo.SetCaseList = set_case
    txt = csi.crear_combinaciones(m, ["V270-CUB2-CPI+0.20"], {})
    c = m.RespCombo.c
    nombre = next(n for n in c if n.startswith("ESTABILIDAD"))
    assert (0, "V270-CUB2-CPI+0.20", 1.1) in c[nombre][1]
    assert not any("incompletas" in t for t in txt)


def test_repara_combinaciones_sin_viento():
    """Una combinación del programa que quedó sin viento se completa (no se crea otra «MDOC»)."""
    m = _M({"Dead": 1, "PERMANENTE": 2, "VIVA INST": 3, "V270-CUB2": 6})
    m.RespCombo.c["ESTABILIDAD V270"] = [0, [(0, "Dead", 0.9), (0, "PERMANENTE", 0.9)]]
    m.RespCombo.c["V270 FALLA"] = [0, [(0, "Dead", 1.1), (0, "PERMANENTE", 1.1), (0, "VIVA INST", 1.1), (0, "V270-CUB2", 1.1)]]
    csi.crear_combinaciones(m, ["V270-CUB2"], {}, originales={"V270-CUB2": "W270_T2_I1"})
    c = m.RespCombo.c
    assert "ESTABILIDAD V270 MDOC" not in c
    assert (0, "V270-CUB2", 1.1) in c["ESTABILIDAD V270"][1]


def test_etiquetas_en_la_vista_3d():
    """La vista 3D y la lista del paso 9 muestran los mismos nombres que se crean en SAP2000/ETABS."""
    from viento.proyecto import cargar_proyecto
    from viento import modelo3d
    from app import servidor
    r = cargar_proyecto({"caso": "cabana_a", "sitio": {"VR": 150}, "datos": {"testeros_abiertos": "ambos"}}).calcular()
    et = [p["etiqueta"] for p in modelo3d.generar(r)["patrones"]]
    assert et[:3] == ["V00-CUB1", "V00-CUB2", "V90-CUB1-CPI-0.10"]
    assert [p["etiqueta"] for p in servidor.resultado_json(r)["patrones"]] == et


def test_mismo_formato_en_todos_los_casos():
    pats = [("WA0_C1", "Techo aislado θ = 0°, caso 1"), ("WA0_C2", "caso 2"), ("WA90_C1", ""),
            ("WL0", ""), ("WS90", ""), ("WD270", ""), ("WV90", "Vórtices")]
    n = CB.nombres_patrones(pats)
    assert n["WA0_C1"] == "V00-CUB1" and n["WA90_C1"] == "V90"
    assert CB.nombres_patrones([("WV0_C1", ""), ("WV0_C2", "")]) == {"WV0_C1": "V00-CUB1", "WV0_C2": "V00-CUB2"}
    assert n["WL0"] == "V00-WL0" or n["WL0"].startswith("V00")
    assert n["WS90"].startswith("V90") and n["WD270"] == "V270" and n["WV90"] == "V90-VORT"
    f, e, s = CB.nombres_usuario("V00-CUB2", ["V00-CUB1", "V00-CUB2"], originales={"V00-CUB1": "WA0_C1", "V00-CUB2": "WA0_C2"})
    assert (f, e, s) == ("V00 FALLA CASO 2", "ESTABILIDAD V00 CASO 2", "SERVICIO V00 CASO 2")
