"""Pruebas de los demás casos, reportes y servidor."""
import json
import math
import os
import sys
import tempfile
import zipfile

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from viento.velocidad import Sitio, Topografia                       # noqa: E402
from viento.casos import otros                                        # noqa: E402
from viento.casos.edificio import EdificioCerrado                    # noqa: E402
from viento import coeficientes as C                                  # noqa: E402
from viento.proyecto import EJEMPLOS, cargar_proyecto                 # noqa: E402
from viento.reportes import reporte, xlsx                             # noqa: E402

S = Sitio(VR=150, categoria=2, altitud=0, temperatura=15)


def test_frz_y_topografia():
    s = Sitio(VR=100, categoria=3)
    assert s.Frz(5) == pytest.approx(0.832)
    assert s.Frz(183) == pytest.approx(0.832 * 18.3 ** 0.14)          # p. 264
    assert s.Frz(500) == pytest.approx(0.832 * 41 ** 0.14)
    t = Topografia("expuesto", Ht=50, Lu=100, Xt=0)                     # Ht/2Lu = 0.25 → ec. 2.7
    L1 = max(0.36 * 100, 0.4 * 50)
    assert t.FT(10) == pytest.approx(1 + 50 / (3.5 * (10 + L1)))
    assert Topografia("expuesto", Ht=5, Lu=100).FT(10) == 1.0            # ec. 2.6
    assert Topografia("protegido").FT(10) == 0.9


def test_tabla_34():
    assert C.cpe_cubierta_horizontal(0.2, 1.0, 0.3) == (-0.9, -0.4)
    assert C.cpe_cubierta_horizontal(5.0, 1.0, 1.2) == (-0.7, -0.3)
    c1, c2 = C.cpe_cubierta_barlovento(0.25, 30)
    assert (c1, c2) == (pytest.approx(-0.2), pytest.approx(0.4))
    assert C.cpe_cubierta_barlovento(0.25, 60)[1] == pytest.approx(0.8 * math.sin(math.radians(60)))
    assert C.cpe_cubierta_sotavento(0.25, 30, 5) == pytest.approx(-0.72)


def test_cpi_tabla_38b():
    assert C.cpi_abertura_dominante("MB", 6, 0.8) == [pytest.approx(0.8)]
    assert C.cpi_abertura_dominante("MB", 0.3, 0.8) == [-0.3, 0.0]
    assert sorted(C.cpi_abertura_dominante("MB", 2.5, 0.8)) == [pytest.approx(0.56), pytest.approx(0.68)]


@pytest.mark.parametrize("techo", ["plano", "un_agua", "dos_aguas", "cuatro_aguas"])
@pytest.mark.parametrize("hc", [6.0, 9.0, 14.0])
def test_edificio_todos_los_techos(techo, hc):
    e = EdificioCerrado(S, ancho=20, largo=30, h_alero=6, h_cumbrera=hc, techo=techo, direcciones=[0, 90, 180, 270],
                        A_ppal_muro=30, A_ppal_techo=60, A_sec_muro=6, A_sec_techo=6, A_recub=1, sep_marcos=5,
                        sep_col_testero=5)
    r = e.calcular()
    assert r.tablas and r.patrones
    for p in r.patrones:
        for n in [(-1, 0, 0), (1, 0, 0), (0, -1, 0), (0, 1, 0), (0, 0, 1)]:
            v = p.presion((10, 15, 6), n)
            assert v is None or math.isfinite(v)


def test_tejado_un_agua_lados():
    a = EdificioCerrado(S, ancho=20, largo=30, h_alero=6, h_cumbrera=13, techo="un_agua", lado_alto="x1",
                        direcciones=[0, 180]).calcular()
    t0 = a.tabla("Estructura principal – θ = 0°: viento normal a la cumbrera, en +x")
    t180 = a.tabla("Estructura principal – θ = 180°: viento normal a la cumbrera, en −x")
    assert "barlovento" in " ".join(f[0] for f in t0.filas if f[0].startswith("Cubierta"))
    assert "sotavento" in " ".join(f[0] for f in t180.filas if f[0].startswith("Cubierta"))


def test_letrero():
    c = otros.cpn_letrero_0(2.5, 0.33)
    assert c == pytest.approx(1.30 + 0.50 * (0.30 + math.log10(2.5)) * (0.80 - 0.33))
    r = otros.Letrero(S, H=12, h=4, b=30, phi=0.8).calcular()
    assert any("θ = 45°" in f[0] for f in r.tablas[0].filas)
    assert r.datos[-1][1] == f"{1 - 0.2 ** 2:.3f}"


def test_silo():
    assert otros.cpc(0) == pytest.approx(0.85)
    s = otros.Silo(S, b=10, he=20)
    assert s.cpe(90) < 0
    r = s.calcular()
    assert len(r.tablas[0].filas) == 13


def test_techo_aislado_y_voladizo():
    r = otros.TechoAislado(S, tipo="un_agua", gamma=15, h=5, d=10, b=20).calcular()
    assert r.tablas[0].filas[0][2] == pytest.approx(-1.0)          # Tabla 3.12(a), θ=0, γ=15°, caso 1 Cpb
    r2 = otros.TechoAislado(S, tipo="dos_aguas", gamma=22.5, h=6, d=12, b=20, estado="obstruido").calcular()
    assert r2.tablas[0].filas[0][2] == pytest.approx(-0.9)
    r3 = otros.TechoVoladizo(S, h=4, Lv=3, b=12).calcular()
    assert r3.tablas[0].filas[0][2] == -1.8                         # h/Lv = 1.33 ≤ 1.4, zona interior caso 1


def test_claros_y_sierra():
    r = otros.ClarosMultiples(S, n_claros=3, claro=15, largo=40, h_alero=6, h_cumbrera=8).calcular()
    assert r.tablas[0].filas[0][2] == 0.7
    r = otros.DientesSierra(S, n_claros=4, claro=10, largo=40, h_alero=6, h_cumbrera=9).calcular()
    assert len(r.tablas) == 2


def test_reportes_y_excel():
    with tempfile.TemporaryDirectory() as d:
        for i, p in enumerate(EJEMPLOS.values()):
            r = cargar_proyecto(json.loads(json.dumps(p))).calcular()
            f = os.path.join(d, f"r{i}.pdf")
            reporte.pdf(r, f, {"proyecto": "Prueba"})
            data = open(f, "rb").read()
            assert data.startswith(b"%PDF-1.4") and data.rstrip().endswith(b"%%EOF")
            # tabla xref coherente
            xref = int(data[data.rindex(b"startxref") + 9:].split()[0])
            assert data[xref:xref + 4] == b"xref"
            reporte.html_(r, os.path.join(d, f"r{i}.html"))
            x = os.path.join(d, f"r{i}.xlsx")
            xlsx.exportar_resultado(x, r)
            with zipfile.ZipFile(x) as z:
                assert "xl/workbook.xml" in z.namelist()


def test_servidor_conversion():
    from app import servidor
    for p in EJEMPLOS.values():
        ui = servidor.motor_a_ui(json.loads(json.dumps(p)))
        motor = servidor.ui_a_motor(ui)
        assert cargar_proyecto(motor).calcular().tablas


def test_memoria_pdf_todos_los_casos(tmp_path):
    """La memoria con figuras explicadas se genera para todos los tipos de construcción."""
    from app import servidor as S
    from viento.reportes import reporte as R
    forms = S.api('/api/formularios', {})
    sit = {c['id']: c.get('def') for c in forms['sitio'] if 'id' in c}
    for caso, f in forms['casos'].items():
        dd = {c['id']: c.get('def') for c in f['campos'] if 'id' in c}
        obj = cargar_proyecto(S.ui_a_motor({"caso": caso, "sitio": sit, "datos": dd}))
        ruta = tmp_path / f"{caso}.pdf"
        R.pdf(obj.calcular(), str(ruta), {"proyecto": "Prueba"}, obj=obj)
        datos = ruta.read_bytes()
        assert datos.startswith(b"%PDF") and b"\xa7TOT\xa7" not in datos and len(datos) > 20000
