"""Guardar sobrescribe el mismo archivo (no crea copias) y «Guardar como» usa la ruta elegida."""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from app import servidor  # noqa: E402


def test_mismo_nombre_sobrescribe(tmp_path, monkeypatch):
    monkeypatch.setattr(servidor, "carpeta_salida", lambda: str(tmp_path))
    p = {"formato": "mdoc-viento-1", "caso": "edificio", "sitio": {}, "datos": {"ancho": 10}}
    r1 = servidor.api("/api/guardar", {"proyecto": p, "nombre": "Nave Toluca"})
    p["datos"]["ancho"] = 20
    r2 = servidor.api("/api/guardar", {"proyecto": p, "nombre": "Nave Toluca"})
    assert r1["ruta"] == r2["ruta"] and os.listdir(tmp_path) == ["Nave Toluca.mdocv.json"]
    assert json.load(open(r2["ruta"], encoding="utf-8"))["datos"]["ancho"] == 20
    # con ruta (Guardar como / archivo abierto): se sobrescribe ese archivo y se agrega la extensión
    otra = tmp_path / "sub" / "cabana.json"
    r3 = servidor.api("/api/guardar", {"proyecto": p, "ruta": str(otra)})
    assert r3["ruta"].endswith(os.path.join("sub", "cabana.mdocv.json")) and r3["nombre"] == "cabana"
    servidor.api("/api/guardar", {"proyecto": p, "ruta": r3["ruta"]})
    assert os.listdir(tmp_path / "sub") == ["cabana.mdocv.json"]


def test_dialogo_sin_pantalla():
    r = servidor._dialogo("guardar", "/tmp/x.mdocv.json") if not os.environ.get("DISPLAY") else {"sin_dialogo": True}
    assert r.get("sin_dialogo") or r.get("cancelado") or r.get("ruta")
