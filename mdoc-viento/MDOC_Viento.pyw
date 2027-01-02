"""MDOC Viento 2020 – lanzador de la aplicación de escritorio.

Doble clic en este archivo (Windows) o ejecute:  python MDOC_Viento.pyw
Abre la interfaz en una ventana propia de Microsoft Edge o Google Chrome (modo
aplicación, sin barra de direcciones). No requiere internet.
"""
import os
import shutil
import subprocess
import sys
import time
import webbrowser

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)

from app import servidor  # noqa: E402

CANDIDATOS = [
    os.path.expandvars(r"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"),
    os.path.expandvars(r"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe"),
    os.path.expandvars(r"%ProgramFiles%\Google\Chrome\Application\chrome.exe"),
    os.path.expandvars(r"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe"),
    os.path.expandvars(r"%LocalAppData%\Google\Chrome\Application\chrome.exe"),
    "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
]


def navegador():
    for c in CANDIDATOS:
        if c and os.path.isfile(c):
            return c
    for n in ("msedge", "google-chrome", "chromium", "chromium-browser", "chrome"):
        p = shutil.which(n)
        if p:
            return p
    return None


def acceso_directo(forzar=False):
    """Crea (una sola vez) el acceso directo «MDOC Viento 2020» en el escritorio de Windows,
    con el icono del programa. Devuelve la ruta del acceso directo o None."""
    if not sys.platform.startswith("win"):
        return None
    escritorio = os.path.join(os.path.expanduser("~"), "Desktop")
    if not os.path.isdir(escritorio):
        escritorio = os.path.join(os.environ.get("USERPROFILE", os.path.expanduser("~")), "OneDrive", "Desktop")
    lnk = os.path.join(escritorio, "MDOC Viento 2020.lnk")
    if os.path.exists(lnk) and not forzar:
        return lnk
    pyw = os.path.join(os.path.dirname(sys.executable), "pythonw.exe")
    if not os.path.isfile(pyw):
        pyw = sys.executable
    ps = ("$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{lnk}');$s.TargetPath='{exe}';"
          "$s.Arguments='\"{script}\"';$s.WorkingDirectory='{dir}';$s.IconLocation='{ico},0';"
          "$s.Description='MDOC Viento 2020 – cargas de viento CFE';$s.Save()").format(
        lnk=lnk.replace("'", "''"), exe=pyw.replace("'", "''"),
        script=os.path.join(AQUI, "MDOC_Viento.pyw").replace("'", "''"), dir=AQUI.replace("'", "''"),
        ico=os.path.join(AQUI, "icono.ico").replace("'", "''"))
    try:
        subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", ps],
                       creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), timeout=30, check=False)
    except Exception:
        return None
    return lnk if os.path.exists(lnk) else None


def embebido():
    """Modo para correr DENTRO de CadLink: sin navegador propio, sin acceso directo y sin el
    apagado por falta de señales de vida. CadLink lee el puerto de la primera línea
    («MDOC_PUERTO=12345») y muestra la interfaz en su pestaña «Viento». El proceso termina
    cuando CadLink cierra la entrada estándar (o se cierra él)."""
    import threading
    srv = servidor.iniciar(0)
    print(f"MDOC_PUERTO={srv.server_address[1]}", flush=True)

    def vigilar():
        try:
            sys.stdin.read()          # vuelve cuando CadLink cierra la tubería o se muere
        except Exception:
            pass
        os._exit(0)

    threading.Thread(target=vigilar, daemon=True).start()
    threading.Event().wait()


def main():
    if "--embebido" in sys.argv:
        embebido()
        return
    if "--acceso-directo" in sys.argv:
        print(acceso_directo(forzar=True) or "No se pudo crear el acceso directo")
        return
    try:
        acceso_directo()
    except Exception:
        pass
    if sys.platform.startswith("win"):
        try:   # icono propio en la barra de tareas (agrupa la ventana con el acceso directo)
            import ctypes
            ctypes.windll.shell32.SetCurrentProcessExplicitAppUserModelID("CFE.MDOCViento2020")
        except Exception:
            pass
    srv = servidor.iniciar(0)
    url = f"http://127.0.0.1:{srv.server_address[1]}/"
    perfil = os.path.join(os.path.expanduser("~"), ".mdoc_viento_perfil")
    exe = navegador()
    if exe:
        subprocess.Popen([exe, f"--app={url}", f"--user-data-dir={perfil}", "--window-size=1400,900",
                          "--no-first-run", "--no-default-browser-check"])
    else:
        webbrowser.open(url)
    print(f"MDOC Viento 2020 en {url}  (cierre la ventana para salir)")
    # El servidor termina 3 min después de que la ventana deja de enviar señales de vida
    # (los navegadores espacian los temporizadores de ventanas minimizadas).
    servidor.ULTIMO_PING[0] = time.time() + 60
    try:
        while time.time() - servidor.ULTIMO_PING[0] < 180:
            time.sleep(2)
    except KeyboardInterrupt:
        pass
    srv.shutdown()


if __name__ == "__main__":
    main()
