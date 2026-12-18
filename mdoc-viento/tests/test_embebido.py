"""Modo embebido (dentro de CadLink): avisa el puerto, escribe en la carpeta de la memoria,
la carpeta se cambia con /api/carpeta y el proceso termina al cerrar la entrada estándar."""
import json
import os
import subprocess
import sys
import urllib.request

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def _post(puerto, ruta, datos):
    req = urllib.request.Request(f"http://127.0.0.1:{puerto}{ruta}", data=json.dumps(datos).encode("utf-8"),
                                 headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=10) as r:
        return json.loads(r.read())


def test_embebido(tmp_path):
    entorno = dict(os.environ, MDOC_EMBEBIDO="1", MDOC_CARPETA=str(tmp_path / "viento"), PYTHONIOENCODING="utf-8")
    p = subprocess.Popen([sys.executable, "-u", os.path.join(RAIZ, "MDOC_Viento.pyw"), "--embebido"],
                         stdin=subprocess.PIPE, stdout=subprocess.PIPE, env=entorno, text=True)
    try:
        linea = p.stdout.readline().strip()
        assert linea.startswith("MDOC_PUERTO=")
        puerto = int(linea.split("=")[1])
        assert _post(puerto, "/api/info", {})["carpeta"] == str(tmp_path / "viento")
        r = _post(puerto, "/api/guardar", {"proyecto": {"caso": "edificio"}, "nombre": "nave"})
        assert os.path.dirname(r["ruta"]) == str(tmp_path / "viento")
        otra = tmp_path / "otra memoria" / "viento"
        assert _post(puerto, "/api/carpeta", {"carpeta": str(otra)})["carpeta"] == str(otra)
        assert os.path.isdir(otra)
    finally:
        p.stdin.close()
        p.wait(timeout=10)
    assert p.returncode == 0
