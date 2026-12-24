"""Logo de la empresa en el PDF: el GP por omisión, uno propio (PNG o JPG) o ninguno."""
import base64
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from app import servidor  # noqa: E402
from viento.reportes.pdf import leer_imagen  # noqa: E402


def test_logo_y_pdf(tmp_path, monkeypatch):
    monkeypatch.setattr(servidor, "carpeta_salida", lambda: str(tmp_path))
    assert servidor.api("/api/logo", {"accion": "ver"})["imagen"].startswith("data:image/png")      # GP por omisión
    png = open(servidor.LOGO_GP, "rb").read()
    r = servidor.api("/api/logo", {"accion": "guardar", "imagen": "data:image/png;base64," + base64.b64encode(png).decode()})
    assert r["modo"] == "propio" and servidor.ruta_logo().endswith("logo.png")
    assert leer_imagen(servidor.ruta_logo())[1:3] == (1024, 730)
    forms = servidor.api("/api/formularios", {})
    sit = {c["id"]: c.get("def") for c in forms["sitio"] if "id" in c}
    dd = {c["id"]: c.get("def") for c in forms["casos"]["edificio"]["campos"] if "id" in c}
    p = {"caso": "edificio", "sitio": sit, "datos": dd}
    out = servidor.api("/api/reporte", {"proyecto": p, "formato": "pdf", "abrir": False, "meta": {"proyecto": "Logo"}})
    d = open(out["ruta"], "rb").read()
    assert b"/Subtype /Image /Width 1024 /Height 730" in d and b"/FlateDecode" in d
    servidor.api("/api/logo", {"accion": "ninguno"})
    assert servidor.ruta_logo() is None
