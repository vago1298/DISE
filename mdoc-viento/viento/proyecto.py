"""Proyectos: conversión entre diccionarios (JSON) y objetos de cálculo.

Un proyecto es un dict con las claves:
  'caso'  : nombre del caso (ver CASOS)
  'sitio' : datos del sitio (VR, categoría, altitud, temperatura, topografía…)
  'datos' : parámetros del caso
"""
import json

from .velocidad import Sitio, Topografia
from .casos.edificio import EdificioCerrado, Abertura
from .casos.arco import NaveArco
from .casos.cabana_a import CabanaA
from .casos.otros import ClarosMultiples, DientesSierra, TechoAislado, TechoVoladizo, Letrero, Silo
from .dinamico import EdificioDinamico

CASOS = {
    "edificio": ("Construcción cerrada (techo plano, 1, 2 o 4 aguas)", EdificioCerrado),
    "arco": ("Nave con cubierta de arco circular", NaveArco),
    "cabana_a": ("Cabaña tipo A (techo hasta el piso, piso sobre pilotes)", CabanaA),
    "claros_multiples": ("Techos a dos aguas en claros múltiples", ClarosMultiples),
    "sierra": ("Techos dentados en sierra", DientesSierra),
    "techo_aislado": ("Techo aislado (1 agua, 2 aguas, invertido)", TechoAislado),
    "voladizo": ("Techo o toldo en voladizo", TechoVoladizo),
    "letrero": ("Letrero o muro aislado", Letrero),
    "silo": ("Silo o tanque cilíndrico", Silo),
    "dinamico": ("Edificio alto – análisis dinámico", EdificioDinamico),
}


def construir_sitio(d):
    topo = Topografia(**d.get("topografia", {}))
    campos = {k: v for k, v in d.items() if k != "topografia"}
    return Sitio(topografia=topo, **campos)


def ejes_de_anchos(anchos, L):
    """[0, a1, a1 + a2, …] recortado a L; si la suma es menor que L, el último eje se pone en L."""
    pos = [0.0]
    for w in anchos:
        if float(w) > 0:
            pos.append(pos[-1] + float(w))
    if L > 0 and pos[-1] < L - 1e-6:
        pos.append(L)
    return [min(x, L) if L > 0 else x for x in pos]


def cargar_proyecto(p):
    if isinstance(p, str):
        p = json.loads(p)
    sitio = construir_sitio(p["sitio"])
    cls = CASOS[p["caso"]][1]
    datos = dict(p.get("datos", {}))
    # anchos de crujía (desiguales) → posiciones de los ejes de columnas
    largos = {"edificio": ("largo", "ancho"), "arco": ("b", "d"), "claros_multiples": ("largo", None),
              "sierra": ("largo", None), "cabana_a": ("largo", None)}.get(p["caso"], (None, None))
    for ka, ke, kl in (("anchos_crujias_y", "ejes_col_largo", largos[0]), ("anchos_crujias_x", "ejes_col_testero", largos[1])):
        an = datos.pop(ka, None)
        if an and kl and any(float(x) > 0 for x in an):
            datos[ke] = ejes_de_anchos(an, float(datos.get(kl) or 0))
    if p["caso"] in ("edificio", "cabana_a") and datos.get("abertura"):
        datos["abertura"] = Abertura(**datos["abertura"])
    for k in ("cpi_manual",):
        if datos.get(k):
            datos[k] = {int(a): list(b) for a, b in datos[k].items()}
    obj = cls(sitio=sitio, **datos)
    # altura de referencia para la distancia promedio Dp del cambio de rugosidad (Comentarios 2.3.1)
    for attr in ("hbar", "H", "h"):
        v = getattr(obj, attr, None)
        if isinstance(v, (int, float)) and v > 0:
            sitio.h_ref = float(v)
            break
    return obj


def guardar(p, ruta):
    with open(ruta, "w", encoding="utf-8") as f:
        json.dump(p, f, ensure_ascii=False, indent=2)


def leer(ruta):
    with open(ruta, encoding="utf-8") as f:
        return json.load(f)


# ------------------------------------------------------------------ ejemplos del manual
EJEMPLOS = {
    "Ejemplo 6 – Nave industrial a dos aguas (San José del Cabo)": {
        "caso": "edificio",
        "sitio": {"VR": 181.17, "categoria": 3, "altitud": 10, "temperatura": 8.2, "grupo": "B",
                  "ciudad": "San José del Cabo. B. C. S.", "topografia": {"tipo": "normal"}},
        "datos": {"ancho": 60, "largo": 80, "h_alero": 6, "h_cumbrera": 9, "techo": "dos_aguas",
                  "direcciones": [0, 90, 180, 270],
                  "abertura": {"muro": "y0", "posicion": 30, "r": 100},
                  "A_ppal_muro": 48, "A_ppal_techo": 241.2, "A_sec_muro": 12, "A_sec_techo": 12.1,
                  "A_recub": 1.86, "sep_marcos": 8, "sep_col_testero": 6},
    },
    "Ejemplo 7 – Nave con cubierta cilíndrica (Campeche)": {
        "caso": "arco",
        "sitio": {"VR": 126.8, "categoria": 2, "altitud": 5, "temperatura": 13.7, "grupo": "B",
                  "ciudad": "Campeche, Camp.", "topografia": {"tipo": "normal"}},
        "datos": {"d": 16, "b": 24, "h": 0, "rc": 8, "direcciones": [0, 90, 180, 270],
                  "cpi_manual": {"0": [-0.5], "90": [0.8]}, "A_ppal_muro": 84.53, "A_ppal_techo": 200,
                  "A_recub": 0.93},
    },
    "Ejemplo 5 – Edificio de 61 niveles (Mérida)": {
        "caso": "dinamico",
        "sitio": {"VR": 164.2, "categoria": 3, "altitud": 12, "temperatura": 9.2, "grupo": "B",
                  "ciudad": "Mérida, Yuc.", "topografia": {"tipo": "normal"}},
        "datos": {"H": 183, "ancho_x": 30, "ancho_y": 46, "alturas_entrepiso": [3.0] * 61,
                  "n1_x": 0.25, "n1_y": 0.25, "zeta": 0.008, "cpi": [-0.2, 0.0], "direcciones": [0, 90, 180, 270],
                  "densidad": 160.0, "lambda_m": 0.6, "uso": "oficinas", "VR_servicio": 123.1},
    },
}
