"""Genera el instalador de un solo archivo «MDOC_Viento_2020_Instalador_<versión>.bat».

    python instalador/construir_instalador.py [carpeta_de_salida]

El .bat contiene: un encabezado de cmd (solo ASCII) que abre PowerShell, el script de instalación
(plantilla_instalador.ps1) y, al final, el programa comprimido en ZIP codificado en base64.
No hace falta nada más para construirlo: solo la biblioteca estándar de Python.
"""
import base64
import io
import os
import re
import sys
import zipfile

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(AQUI)
OMITIR_DIRS = {"__pycache__", ".pytest_cache", ".ruff_cache", "tests", "instalador", ".git"}
OMITIR_ARCH = {"Crear_acceso_directo.bat"}     # el instalador ya crea los accesos directos

ENCABEZADO = (
    "<# : batch portion\r\n"
    "@echo off\r\n"
    "setlocal\r\n"
    "title Instalador de MDOC Viento 2020\r\n"
    "set \"MDOC_INST=%~f0\"\r\n"
    "powershell -NoProfile -ExecutionPolicy Bypass -Command \"$t=[IO.File]::ReadAllText($env:MDOC_INST);"
    "$i=$t.IndexOf('#__FIN_'+'SCRIPT__');Invoke-Expression $t.Substring(0,$i)\"\r\n"
    "if errorlevel 1 pause\r\n"
    "exit /b\r\n"
    "#>\r\n"
)


def version():
    txt = open(os.path.join(RAIZ, "viento", "__init__.py"), encoding="utf-8").read()
    return re.search(r'__version__\s*=\s*"([^"]+)"', txt).group(1)


def zip_programa():
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for r, ds, fs in os.walk(RAIZ):
            ds[:] = sorted(d for d in ds if d not in OMITIR_DIRS)
            for f in sorted(fs):
                if f in OMITIR_ARCH or f.endswith((".pyc", ".log")):
                    continue
                p = os.path.join(r, f)
                z.write(p, os.path.relpath(p, RAIZ).replace(os.sep, "/"))
        # desinstalador con BOM para que PowerShell 5.1 lea bien los acentos
        des = open(os.path.join(AQUI, "Desinstalar.ps1"), encoding="utf-8-sig").read()
        z.writestr("Desinstalar.ps1", ("\ufeff" + des.replace("\r\n", "\n").replace("\n", "\r\n")).encode("utf-8"))
    return buf.getvalue()


def construir(salida):
    v = version()
    ps = open(os.path.join(AQUI, "plantilla_instalador.ps1"), encoding="utf-8-sig").read().replace("{{VERSION}}", v)
    ps = ps.replace("\r\n", "\n").replace("\n", "\r\n")
    b64 = base64.b64encode(zip_programa()).decode("ascii")
    lineas = "\r\n".join(b64[i:i + 76] for i in range(0, len(b64), 76))
    texto = ENCABEZADO + ps + "\r\n#__FIN_SCRIPT__\r\n#__DATOS_ZIP__\r\n" + lineas + "\r\n"
    os.makedirs(salida, exist_ok=True)
    ruta = os.path.join(salida, f"MDOC_Viento_2020_Instalador_{v}.bat")
    with open(ruta, "wb") as f:
        f.write(texto.encode("utf-8"))          # sin BOM: cmd necesita que la primera línea sea ASCII
    return ruta


if __name__ == "__main__":
    print(construir(sys.argv[1] if len(sys.argv) > 1 else os.path.join(RAIZ, "dist")))
