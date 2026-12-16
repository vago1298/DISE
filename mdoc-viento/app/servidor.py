"""Servidor local de la interfaz (solo escucha en 127.0.0.1).

La interfaz es una aplicación HTML/JS que se abre en una ventana propia (Edge o Chrome
en modo aplicación). Toda la lógica de cálculo, reportes y exportación a SAP2000/ETABS
se ejecuta en Python en este proceso.
"""
import json
import mimetypes
import os
import sys
import threading
import time
import traceback
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

BASE = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(BASE)
if RAIZ not in sys.path:
    sys.path.insert(0, RAIZ)

from viento import ciudades, tablas, csi, modelo3d, unidades, perfiles, planos, __version__   # noqa: E402
from viento.canalones import Canalones                           # noqa: E402
from viento.proyecto import CASOS, EJEMPLOS, cargar_proyecto     # noqa: E402
from viento.reportes import reporte, xlsx, diagramas             # noqa: E402
from viento.deformaciones import RevisionServicio, Entrepiso     # noqa: E402
from app.formularios import CASOS as FORMS, SITIO, CANALONES    # noqa: E402

WEB = os.path.join(BASE, "web")
ULTIMO_PING = [time.time()]


EXT = ".mdocv.json"
_DIALOGO = threading.Lock()


def _archivo_proyecto(nombre):
    n = "".join(c if c.isalnum() or c in " -_.()" else "_" for c in (nombre or "proyecto")).strip(" .") or "proyecto"
    return n if n.lower().endswith(EXT) else n + EXT


def _con_extension(ruta):
    r = ruta
    if r.lower().endswith(".json") and not r.lower().endswith(EXT):
        r = r[:-5]
    return r if r.lower().endswith(EXT) else r + EXT


def _base(ruta):
    b = os.path.basename(ruta)
    return b[:-len(EXT)] if b.lower().endswith(EXT) else os.path.splitext(b)[0]


def _dialogo(tipo, ruta_inicial):
    """Ventana de Windows para «Guardar como» o «Abrir» (tkinter de la biblioteca estándar).
    Devuelve {"ruta"}, {"cancelado": True} o {"sin_dialogo": True} si no hay tkinter."""
    try:
        import tkinter
        from tkinter import filedialog
    except Exception:
        return {"sin_dialogo": True}
    with _DIALOGO:
        try:
            raiz = tkinter.Tk()
        except Exception:
            return {"sin_dialogo": True}
        try:
            raiz.withdraw()
            raiz.attributes("-topmost", True)
            tipos = [("Proyecto MDOC Viento", "*.mdocv.json"), ("JSON", "*.json"), ("Todos", "*.*")]
            carpeta = os.path.dirname(ruta_inicial) if os.path.isdir(os.path.dirname(ruta_inicial)) else carpeta_salida()
            if tipo == "guardar":
                r = filedialog.asksaveasfilename(parent=raiz, title="Guardar proyecto como", initialdir=carpeta,
                                                 initialfile=os.path.basename(ruta_inicial), defaultextension=EXT,
                                                 filetypes=tipos, confirmoverwrite=True)
            else:
                r = filedialog.askopenfilename(parent=raiz, title="Abrir proyecto", initialdir=carpeta, filetypes=tipos)
        finally:
            raiz.destroy()
    return {"ruta": os.path.normpath(r)} if r else {"cancelado": True}


LOGO_GP = os.path.join(BASE, "web", "figuras", "logo_gp.png")


def _config():
    try:
        with open(os.path.join(carpeta_config(), "config.json"), encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        return {}


def _guardar_config(c):
    with open(os.path.join(carpeta_config(), "config.json"), "w", encoding="utf-8") as f:
        json.dump(c, f, ensure_ascii=False, indent=2)


def ruta_logo():
    """Logo del encabezado del PDF: el que cargó el usuario, el de GP (por omisión) o ninguno."""
    modo = _config().get("logo", "gp")
    if modo == "ninguno":
        return None
    if modo == "propio":
        for ext in ("png", "jpg"):
            r = os.path.join(carpeta_config(), f"logo.{ext}")
            if os.path.isfile(r):
                return r
    return LOGO_GP if os.path.isfile(LOGO_GP) else None


def _carpeta_documentos():
    doc = os.path.join(os.path.expanduser("~"), "Documents")
    base = doc if os.path.isdir(doc) else os.path.expanduser("~")
    ruta = os.path.join(base, "MDOC Viento 2020")
    os.makedirs(ruta, exist_ok=True)
    return ruta


# Dentro de CadLink (modo embebido) los reportes y proyectos van a la carpeta «viento» de la
# memoria de cálculo abierta: CadLink la pasa en MDOC_CARPETA y la cambia en caliente con
# /api/carpeta. Así el reporte .xlsx entra solo a la memoria.
EMBEBIDO = os.environ.get("MDOC_EMBEBIDO") == "1"
_CARPETA = [os.environ.get("MDOC_CARPETA") or None]


def carpeta_salida():
    ruta = _CARPETA[0] or _carpeta_documentos()
    os.makedirs(ruta, exist_ok=True)
    return ruta


def carpeta_config():
    """El logo y config.json no cambian de proyecto a proyecto: se quedan en Documentos."""
    return _carpeta_documentos() if _CARPETA[0] else carpeta_salida()


# ----------------------------------------------------------------- conversión UI ↔ motor
def ui_a_motor(p):
    """Convierte el proyecto de la interfaz al formato de viento.proyecto."""
    s = dict(p["sitio"])
    topo = {"tipo": s.pop("topo_tipo", "normal"), "Ht": float(s.pop("topo_Ht", 0) or 0),
            "Lu": float(s.pop("topo_Lu", 1) or 1), "Xt": float(s.pop("topo_Xt", 0) or 0),
            "sotavento_terraplen": bool(s.pop("topo_sot", False)), "zona_separacion": bool(s.pop("topo_sep", False))}
    sitio = {"VR": float(s["VR"]), "categoria": int(s["categoria"]), "altitud": float(s.get("altitud", 0) or 0),
             "temperatura": float(s.get("temperatura", 15) or 0), "grupo": s.get("grupo", "B"),
             "ciudad": s.get("ciudad", "") or "", "redondear_G": bool(s.get("redondear_G", True)), "topografia": topo,
             "criterio": s.get("criterio", "fijo") or "fijo"}
    rug = texto_a_rugosidad(s.get("rugosidad", ""))
    if rug:
        sitio["rugosidad"] = rug
    if s.get("VR_recubrimientos") not in (None, "", 0):
        sitio["VR_recubrimientos"] = float(s["VR_recubrimientos"])
    caso = p["caso"]
    datos = {}
    campos = {c["id"]: c for c in FORMS[caso]["campos"] if "id" in c}
    for k, v in p.get("datos", {}).items():
        c = campos.get(k)
        if c is None:
            continue
        t = c["tipo"]
        if t == "cpi":
            modo = v.get("modo", "permeables")
            if modo == "permeables":
                datos["cpi_caso"] = v.get("caso", "4")
            elif modo == "abertura":
                datos["abertura"] = {"muro": v.get("muro", "y0"), "posicion": float(v.get("posicion", 0)),
                                     "r": float(v.get("r", 6)), "ancho": float(v.get("ancho") or 0),
                                     "alto": float(v.get("alto") or 0)}
            else:
                datos["cpi_manual"] = {int(th): [float(x) for x in vals] for th, vals in v.get("manual", {}).items()}
        elif t in ("num", "zeta"):
            datos[k] = float(v or 0)
        elif t == "int":
            datos[k] = int(v)
        elif t == "bool":
            datos[k] = bool(v)
        elif t == "dirs":
            datos[k] = [int(x) for x in v]
        elif t == "tabla":
            filas = []
            for fila in v or []:
                f = {}
                for col in c["cols"]:
                    x = fila.get(col["id"], col.get("def"))
                    f[col["id"]] = (float(x or 0) if col["tipo"] == "num" else int(float(x or 0)) if col["tipo"] == "int"
                                    else x)
                filas.append(f)
            datos[k] = filas
        elif t == "perfiles":
            datos[k] = {g: {"serie": str(p.get("serie", "")), "perfil": str(p.get("perfil", ""))}
                        for g, p in (v or {}).items() if isinstance(p, dict)}
        elif t == "chips":
            datos[k] = [str(x) for x in (v or [])]
        elif t == "crujias_ed":
            datos[k] = [float(x) for x in (v or []) if x not in (None, "")]
        elif t == "lista":
            datos[k] = [float(x) for x in v]
        else:
            datos[k] = v
    return {"caso": caso, "sitio": sitio, "datos": datos}


def texto_a_rugosidad(t):
    """'3:500, 4:2000, 2' → [{'categoria': 3, 'longitud': 500}, …]; el último tramo sin longitud es ilimitado."""
    if isinstance(t, list):
        return t
    out = []
    for tok in str(t or "").replace(";", ",").split(","):
        tok = tok.strip()
        if not tok:
            continue
        cat, _, L = tok.partition(":")
        cat = int(float(cat))
        if cat not in (1, 2, 3, 4):
            raise ValueError(f"Categoría de terreno inválida en «{tok}» (use 1 a 4)")
        out.append({"categoria": cat, "longitud": float(L) if L.strip() else 0.0})
    return out


def rugosidad_a_texto(r):
    return ", ".join(f"{t['categoria']}:{t['longitud']:g}" if t.get("longitud") else f"{t['categoria']}" for t in (r or []))


def motor_a_ui(p):
    s = dict(p["sitio"])
    s["rugosidad"] = rugosidad_a_texto(s.get("rugosidad"))
    topo = s.pop("topografia", {}) or {}
    s.update({"topo_tipo": topo.get("tipo", "normal"), "topo_Ht": topo.get("Ht", 0), "topo_Lu": topo.get("Lu", 1),
              "topo_Xt": topo.get("Xt", 0), "topo_sot": topo.get("sotavento_terraplen", False),
              "topo_sep": topo.get("zona_separacion", False)})
    datos = dict(p["datos"])
    caso = p["caso"]
    if caso in ("edificio", "arco"):
        if datos.get("abertura"):
            datos["cpi"] = dict(modo="abertura", **datos.pop("abertura"))
        elif datos.get("cpi_manual"):
            datos["cpi"] = {"modo": "manual", "manual": datos.pop("cpi_manual")}
        else:
            datos["cpi"] = {"modo": "permeables", "caso": datos.pop("cpi_caso", "4")}
    return {"formato": "mdoc-viento-1", "caso": caso, "sitio": s, "datos": datos}


def resultado_json(r, u=None):
    from viento.combinaciones import nombres_patrones
    _et = nombres_patrones([(p.nombre, p.descripcion) for p in r.patrones])
    u = u or unidades.Unidades.de_dict()
    rf = unidades.formatear_resultado(r, u)
    dirs = diagramas.direcciones(rf)
    svgs = {}
    for th in (dirs or [None]):
        try:
            svgs[str(th)] = diagramas.a_svg(diagramas.generar(rf, th))
        except Exception:  # pragma: no cover
            traceback.print_exc()
            svgs[str(th)] = ""
    return {"titulo": rf.titulo, "datos": rf.datos, "pasos": rf.pasos, "advertencias": rf.advertencias,
            "tablas": [{"titulo": t.titulo, "columnas": t.columnas, "filas": t.filas, "nota": t.nota, "grupo": t.grupo}
                       for t in rf.tablas],
            "patrones": [{"nombre": p.nombre, "descripcion": p.descripcion, "dinamico": bool(p.fuerzas_nivel),
                          "etiqueta": _et.get(p.nombre, p.nombre)} for p in r.patrones],
            "svgs": svgs, "qz": r.qz_ref, "qz_txt": u.texto("P", r.qz_ref),
            "qz_si": f"{r.qz_ref:,.2f} Pa".replace(",", " "), "unidades": u.como_dict(),
            "factores": {k: u.factor(k) for k in ("P", "W", "F", "M")}}


def _unidades(datos):
    return unidades.Unidades.de_dict(datos.get("unidades"))


def abrir_archivo(ruta):
    try:
        if sys.platform.startswith("win"):
            os.startfile(ruta)  # noqa
        elif sys.platform == "darwin":
            os.system(f'open "{ruta}"')
        else:
            os.system(f'xdg-open "{ruta}" >/dev/null 2>&1 &')
    except Exception:
        pass


def _nombre_archivo(meta, ext):
    base = (meta or {}).get("proyecto") or "Memoria_viento"
    base = "".join(c if c.isalnum() or c in " -_" else "_" for c in base).strip() or "Memoria_viento"
    return os.path.join(carpeta_salida(), f"{base}.{ext}")


# ----------------------------------------------------------------- API
def api(ruta, datos):
    if ruta == "/api/info":
        return {"version": __version__, "carpeta": carpeta_salida(), "windows": sys.platform.startswith("win"),
                "unidades": {"sistemas": unidades.SISTEMAS, "por_defecto": unidades.POR_DEFECTO,
                             "P": list(unidades.PRESION), "W": list(unidades.LINEAL), "F": list(unidades.FUERZA),
                             "M": list(unidades.MOMENTO),
                             "factores": {k: {n: v[0] for n, v in t.items()} for k, t in unidades.TABLAS.items()},
                             "decimales": {k: {n: v[1] for n, v in t.items()} for k, t in unidades.TABLAS.items()}}}
    if ruta == "/api/formularios":
        return {"sitio": SITIO, "casos": FORMS, "perfiles": perfiles.opciones(), "canalones": CANALONES}
    if ruta == "/api/ciudades":
        return ciudades.todas()
    if ruta == "/api/ejemplos":
        return {k: motor_a_ui(v) for k, v in EJEMPLOS.items()}
    if ruta == "/api/ping":
        ULTIMO_PING[0] = time.time()
        return {"ok": True}
    if ruta == "/api/carpeta":
        # CadLink cambia la carpeta de salida al abrir otra memoria («» = Documentos).
        if "carpeta" in datos:
            nueva = (datos.get("carpeta") or "").strip()
            _CARPETA[0] = os.path.abspath(nueva) if nueva else None
        return {"carpeta": carpeta_salida()}
    if ruta == "/api/calcular":
        r = cargar_proyecto(ui_a_motor(datos["proyecto"])).calcular()
        return resultado_json(r, _unidades(datos))
    if ruta == "/api/modelo3d":
        r = cargar_proyecto(ui_a_motor(datos["proyecto"])).calcular()
        return modelo3d.generar(r) or {"vacio": True}
    if ruta == "/api/planos":
        r = cargar_proyecto(ui_a_motor(datos["proyecto"])).calcular()
        m = modelo3d.generar(r) or {}
        p = m.get("plano")
        if not p:
            return {"vacio": True}
        out = planos.svg_todos(p)
        out["perfiles"] = planos.cuadro_perfiles(p)
        if datos.get("dxf"):
            nombre = (datos.get("nombre") or "Planos_nave").strip() or "Planos_nave"
            nombre = "".join(c if c.isalnum() or c in " -_" else "_" for c in nombre)
            ruta_arch = os.path.join(carpeta_salida(), f"{nombre}.dxf")
            with open(ruta_arch, "w", encoding="utf-8") as f:
                f.write(planos.dxf(planos.todos(p)))
            out["ruta"] = ruta_arch
            out["url"] = "/descarga?f=" + os.path.basename(ruta_arch)
        return out
    if ruta == "/api/canalones":
        campos = {c["id"]: c for c in CANALONES if "id" in c}
        d = {}
        for k, v in (datos.get("datos") or {}).items():
            c = campos.get(k)
            if not c:
                continue
            d[k] = int(float(v or 0)) if c["tipo"] == "int" else v if c["tipo"] == "sel" and isinstance(v, str) \
                else float(v or 0)
        return Canalones(**d).calcular()
    if ruta == "/api/logo":
        import base64
        acc = datos.get("accion", "ver")
        c = _config()
        if acc == "guardar":
            cab, _, b64 = (datos.get("imagen") or "").partition(",")
            raw = base64.b64decode(b64)
            ext = "png" if raw[:8] == b"\x89PNG\r\n\x1a\n" else "jpg" if raw[:2] == b"\xff\xd8" else None
            if not ext:
                raise ValueError("El logo debe ser una imagen PNG o JPG.")
            for e in ("png", "jpg"):
                try:
                    os.remove(os.path.join(carpeta_config(), f"logo.{e}"))
                except OSError:
                    pass
            with open(os.path.join(carpeta_config(), f"logo.{ext}"), "wb") as f:
                f.write(raw)
            from viento.reportes.pdf import leer_imagen
            if not leer_imagen(os.path.join(carpeta_config(), f"logo.{ext}")):
                raise ValueError("No se pudo leer la imagen (usa PNG de 8 bits sin entrelazar o JPG).")
            c["logo"] = "propio"
        elif acc in ("gp", "ninguno"):
            c["logo"] = acc
        if acc != "ver":
            _guardar_config(c)
        r = ruta_logo()
        img = None
        if r:
            import base64 as b
            img = ("data:image/" + ("png" if r.endswith(".png") else "jpeg") + ";base64," +
                   b.b64encode(open(r, "rb").read()).decode())
        return {"modo": c.get("logo", "gp"), "imagen": img}
    if ruta == "/api/reporte":
        obj = cargar_proyecto(ui_a_motor(datos["proyecto"]))
        r = obj.calcular()
        fmt = datos.get("formato", "pdf")
        meta = dict(datos.get("meta", {}))
        meta["logo"] = ruta_logo()
        ruta_arch = _nombre_archivo(meta, {"pdf": "pdf", "html": "html", "xlsx": "xlsx", "json": "json"}[fmt])
        u = _unidades(datos)
        if fmt == "pdf":
            reporte.pdf(r, ruta_arch, meta, set(datos["grupos"]) if datos.get("grupos") else None, unidades=u, obj=obj)
        elif fmt == "html":
            reporte.html_(r, ruta_arch, meta, unidades=u)
        elif fmt == "xlsx":
            xlsx.exportar_resultado(ruta_arch, r, unidades=u)
        # Dentro de CadLink el reporte no se abre solo: entra a la memoria de cálculo.
        if datos.get("abrir", not EMBEBIDO):
            abrir_archivo(ruta_arch)
        return {"ruta": ruta_arch, "url": "/descarga?f=" + os.path.basename(ruta_arch)}
    if ruta == "/api/guardar":
        # con «ruta» se sobrescribe ese archivo; sin ella, «nombre».mdocv.json en Documentos\MDOC Viento 2020
        # (el mismo nombre siempre sobrescribe el mismo archivo: no se crean copias «(1)», «(2)»…)
        ruta_arch = datos.get("ruta") or os.path.join(carpeta_salida(), _archivo_proyecto(datos.get("nombre")))
        ruta_arch = _con_extension(ruta_arch)
        os.makedirs(os.path.dirname(ruta_arch) or ".", exist_ok=True)
        tmp = ruta_arch + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(datos["proyecto"], f, ensure_ascii=False, indent=2)
        os.replace(tmp, ruta_arch)                 # escritura completa o nada (no deja el archivo a medias)
        return {"ruta": ruta_arch, "nombre": _base(ruta_arch)}
    if ruta == "/api/dialogo_guardar":
        r = _dialogo("guardar", datos.get("ruta") or os.path.join(carpeta_salida(), _archivo_proyecto(datos.get("nombre"))))
        return r if not r.get("ruta") else {"ruta": _con_extension(r["ruta"]), "nombre": _base(_con_extension(r["ruta"]))}
    if ruta == "/api/dialogo_abrir":
        r = _dialogo("abrir", datos.get("ruta") or os.path.join(carpeta_salida(), "x"))
        if not r.get("ruta"):
            return r
        with open(r["ruta"], encoding="utf-8") as f:
            return {"ruta": r["ruta"], "nombre": _base(r["ruta"]), "proyecto": json.load(f)}
    if ruta == "/api/sap":
        r = cargar_proyecto(ui_a_motor(datos["proyecto"])).calcular()
        modelo = csi.conectar(datos.get("programa", "SAP2000"))
        transf = csi.Transformacion(datos.get("eje_x", "X"), None)
        inf = csi.exportar(modelo, r, transf, modo=datos.get("modo", "areas"), prefijo=datos.get("prefijo", ""),
                           patrones=datos.get("patrones") or None, combinaciones=datos.get("combinaciones"),
                           seleccion=bool(datos.get("seleccion")), locales=bool(datos.get("locales", True)),
                           nombres=datos.get("nombres", "usuario"), uniforme=datos.get("uniforme", "maxima"))
        return {"resumen": inf.resumen, "asignaciones": inf.asignaciones, "omitidos": inf.omitidos,
                "patrones": inf.patrones}
    if ruta == "/api/script":
        motor = ui_a_motor(datos["proyecto"])
        prog = datos.get("programa", "SAP2000")
        ruta_arch = os.path.join(carpeta_salida(), f"enviar_cargas_{prog}.py")
        csi.escribir_script(ruta_arch, json.dumps(motor, ensure_ascii=False), prog, datos.get("eje_x", "X"),
                            datos.get("modo", "areas"), RAIZ, datos.get("combinaciones"),
                            bool(datos.get("seleccion")), bool(datos.get("locales", True)),
                            datos.get("nombres", "usuario"), datos.get("uniforme", "maxima"))
        return {"ruta": ruta_arch}
    if ruta == "/api/servicio":
        resultados = []
        for d in datos["direcciones"]:
            rev = RevisionServicio(d["nombre"], [Entrepiso(e["nombre"], float(e["altura"]), float(e["desp"]),
                                                           bool(e.get("fragiles"))) for e in d["entrepisos"]],
                                   float(d.get("H") or 0), float(d.get("azotea") or 0))
            rr = rev.calcular()
            resultados.append({"titulo": rr.titulo, "tablas": [{"titulo": t.titulo, "columnas": t.columnas,
                                                                "filas": t.filas} for t in rr.tablas]})
        return resultados
    raise KeyError(ruta)


class Manejador(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _enviar(self, codigo, cuerpo, tipo="application/json; charset=utf-8", extra=None):
        if isinstance(cuerpo, (dict, list)):
            cuerpo = json.dumps(cuerpo, ensure_ascii=False).encode("utf-8")
        elif isinstance(cuerpo, str):
            cuerpo = cuerpo.encode("utf-8")
        self.send_response(codigo)
        self.send_header("Content-Type", tipo)
        self.send_header("Content-Length", str(len(cuerpo)))
        self.send_header("Cache-Control", "no-store")
        for k, v in (extra or {}).items():
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(cuerpo)

    def do_GET(self):
        u = urlparse(self.path)
        if u.path.startswith("/api/"):
            return self._api(u.path, {})
        if u.path == "/descarga":
            nombre = os.path.basename(parse_qs(u.query).get("f", [""])[0])
            ruta = os.path.join(carpeta_salida(), nombre)
            if not os.path.isfile(ruta):
                return self._enviar(404, {"error": "no existe"})
            tipo = mimetypes.guess_type(ruta)[0] or "application/octet-stream"
            with open(ruta, "rb") as f:
                return self._enviar(200, f.read(), tipo, {"Content-Disposition": f'attachment; filename="{nombre}"'})
        ruta = u.path.lstrip("/") or "index.html"
        archivo = os.path.normpath(os.path.join(WEB, ruta))
        if not archivo.startswith(WEB) or not os.path.isfile(archivo):
            return self._enviar(404, {"error": "no encontrado"})
        tipo = mimetypes.guess_type(archivo)[0] or "application/octet-stream"
        if tipo.startswith("text/") or tipo.endswith("javascript"):
            tipo += "; charset=utf-8"
        with open(archivo, "rb") as f:
            self._enviar(200, f.read(), tipo)

    def do_POST(self):
        n = int(self.headers.get("Content-Length", 0) or 0)
        try:
            datos = json.loads(self.rfile.read(n) or b"{}")
        except Exception:
            return self._enviar(400, {"error": "JSON inválido"})
        self._api(urlparse(self.path).path, datos)

    def _api(self, ruta, datos):
        if self.headers.get("Host", "").split(":")[0] not in ("127.0.0.1", "localhost"):
            return self._enviar(403, {"error": "acceso denegado"})
        try:
            self._enviar(200, api(ruta, datos))
        except KeyError as e:
            self._enviar(404, {"error": f"Ruta desconocida: {e}"})
        except (csi.ErrorCSI, ValueError) as e:
            self._enviar(500, {"error": str(e)})
        except Exception as e:
            self._enviar(500, {"error": f"{type(e).__name__}: {e}", "detalle": traceback.format_exc()})


def iniciar(puerto=0):
    srv = ThreadingHTTPServer(("127.0.0.1", puerto), Manejador)
    hilo = threading.Thread(target=srv.serve_forever, daemon=True)
    hilo.start()
    return srv
