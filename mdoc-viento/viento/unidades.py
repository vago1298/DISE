"""Unidades de salida seleccionables.

El motor calcula siempre en SI (Pa, N/m, N, N·m). Las tablas y textos del resultado
llevan las cantidades con marcas que se sustituyen al presentar el resultado en la
unidad elegida por el usuario:

    ⟦P:1131.8900⟧   presión en Pa
    ⟦W:9055.5100⟧   carga lineal en N/m
    ⟦F:82968.8300⟧  fuerza en N
    ⟦M:1.5e9⟧       momento en N·m
    ⟦u:P⟧           nombre de la unidad de presión (para encabezados)

Las conversiones a kgf usan la misma relación que el manual
(qz = 0.047·G·VD² Pa = 0.0048·G·VD² kg/m², es decir 1 Pa = 0.0048/0.047 kgf/m²),
para que las presiones coincidan con las de los ejemplos del manual. Las cargas
lineales, fuerzas y momentos en kgf usan el mismo factor para que p × ancho = w.
"""
import copy
import re
from dataclasses import dataclass

KGF = 0.0048 / 0.047          # kgf por N (relación del manual, g ≈ 9.79 m/s²)

# nombre: (factor desde SI, decimales)
PRESION = {
    "kgf/m²": (KGF, 2),
    "Pa": (1.0, 2),
    "kPa": (1e-3, 3),
    "kgf/cm²": (KGF * 1e-4, 5),
    "tf/m²": (KGF * 1e-3, 4),
    "psf": (0.020885434, 2),
}
LINEAL = {
    "kgf/m": (KGF, 2),
    "N/m": (1.0, 2),
    "kN/m": (1e-3, 3),
    "tf/m": (KGF * 1e-3, 4),
    "lb/ft": (0.068521766, 2),
}
FUERZA = {
    "kgf": (KGF, 2),
    "N": (1.0, 2),
    "kN": (1e-3, 2),
    "tf": (KGF * 1e-3, 3),
    "kip": (0.00022480894, 3),
}
MOMENTO = {
    "kgf·m": (KGF, 2),
    "N·m": (1.0, 2),
    "kN·m": (1e-3, 2),
    "tf·m": (KGF * 1e-3, 3),
    "kip·ft": (0.00073756215, 3),
}
TABLAS = {"P": PRESION, "W": LINEAL, "F": FUERZA, "M": MOMENTO}

SISTEMAS = {
    "kgf": {"nombre": "Técnico kgf (kgf/m², kgf/m, kgf)", "P": "kgf/m²", "W": "kgf/m", "F": "kgf", "M": "kgf·m"},
    "tf": {"nombre": "Técnico tf (tf/m², tf/m, tf)", "P": "tf/m²", "W": "tf/m", "F": "tf", "M": "tf·m"},
    "kgfcm": {"nombre": "kgf/cm² (presiones), kgf/m, kgf", "P": "kgf/cm²", "W": "kgf/m", "F": "kgf", "M": "kgf·m"},
    "SI": {"nombre": "SI (Pa, N/m, N)", "P": "Pa", "W": "N/m", "F": "N", "M": "N·m"},
    "kN": {"nombre": "SI kN (kPa, kN/m, kN)", "P": "kPa", "W": "kN/m", "F": "kN", "M": "kN·m"},
    "ingles": {"nombre": "Inglés (psf, lb/ft, kip)", "P": "psf", "W": "lb/ft", "F": "kip", "M": "kip·ft"},
}
POR_DEFECTO = "kgf"

_MARCA = re.compile(r"⟦([PWFMu]):([^⟧]*)⟧")


@dataclass
class Unidades:
    P: str = "kgf/m²"
    W: str = "kgf/m"
    F: str = "kgf"
    M: str = "kgf·m"
    secundaria: str = ""         # unidad de presión adicional entre paréntesis ('' = ninguna)

    @classmethod
    def de_dict(cls, d=None):
        d = dict(d or {})
        base = SISTEMAS.get(d.get("sistema") or POR_DEFECTO, SISTEMAS[POR_DEFECTO])
        u = cls(P=base["P"], W=base["W"], F=base["F"], M=base["M"])
        for k in ("P", "W", "F", "M"):
            if d.get(k) in TABLAS[k]:
                setattr(u, k, d[k])
        if d.get("secundaria") in PRESION and d.get("secundaria") != u.P:
            u.secundaria = d["secundaria"]
        return u

    def como_dict(self):
        return {"P": self.P, "W": self.W, "F": self.F, "M": self.M, "secundaria": self.secundaria}

    # ------------------------------------------------------------ conversión
    def factor(self, tipo):
        return TABLAS[tipo][getattr(self, tipo)][0]

    def valor(self, tipo, si):
        return si * self.factor(tipo)

    def numero(self, tipo, si, nd=None, unidad=None):
        nombre = unidad or getattr(self, tipo)
        f, d = TABLAS[tipo][nombre]
        return _fmt(si * f, d if nd is None else nd)

    def texto(self, tipo, si, unidad=True):
        """Valor formateado; con unidad (textos) o sin ella (celdas de tabla)."""
        s = self.numero(tipo, si)
        if tipo == "P" and self.secundaria:
            s += f" ({self.numero('P', si, unidad=self.secundaria)}{' ' + self.secundaria if unidad else ''})"
            return s if not unidad else s.replace(" (", f" {self.P} (", 1)
        return f"{s} {getattr(self, tipo)}" if unidad else s

    def nombre(self, tipo):
        n = getattr(self, tipo)
        if tipo == "P" and self.secundaria:
            return f"{n} ({self.secundaria})"
        return n

    # ------------------------------------------------------------ sustitución de marcas
    def celda(self, v):
        if not isinstance(v, str) or "⟦" not in v:
            return v
        return _MARCA.sub(lambda m: self.nombre(m.group(2)) if m.group(1) == "u"
                          else self.texto(m.group(1), float(m.group(2)), unidad=False), v)

    def celda_numero(self, v):
        """Si la celda es una sola cantidad, devuelve el número convertido (para Excel)."""
        if isinstance(v, str):
            m = _MARCA.fullmatch(v.strip())
            if m and m.group(1) != "u" and not self.secundaria:
                tipo = m.group(1)
                f, d = TABLAS[tipo][getattr(self, tipo)]
                return round(float(m.group(2)) * f, d + 2)
        return self.celda(v)

    def txt(self, v):
        if not isinstance(v, str) or "⟦" not in v:
            return v
        return _MARCA.sub(lambda m: self.nombre(m.group(2)) if m.group(1) == "u"
                          else self.texto(m.group(1), float(m.group(2)), unidad=True), v)


def _fmt(x, nd):
    if abs(x) < 0.5 * 10 ** (-nd):
        x = 0.0
    return f"{x:,.{nd}f}".replace(",", " ")


# ---------------------------------------------------------------- marcas (las usa el motor)
def P(pa):
    return f"⟦P:{pa:.6f}⟧"


def W(n_m):
    return f"⟦W:{n_m:.6f}⟧"


def F(n):
    return f"⟦F:{n:.6f}⟧"


def M(nm):
    return f"⟦M:{nm:.6f}⟧"


UP, UW, UF, UM = "⟦u:P⟧", "⟦u:W⟧", "⟦u:F⟧", "⟦u:M⟧"


def formatear_resultado(r, u: Unidades):
    """Copia del resultado con todas las marcas convertidas a la unidad elegida."""
    rf = copy.copy(r)
    rf.titulo = u.txt(r.titulo)
    rf.datos = [(u.txt(a), u.txt(b), c) for a, b, c in r.datos]
    rf.pasos = [(u.txt(a), b) for a, b in r.pasos]
    rf.advertencias = [u.txt(a) for a in r.advertencias]
    rf.tablas = []
    for t in r.tablas:
        tt = copy.copy(t)
        tt.titulo = u.txt(t.titulo)
        tt.columnas = [u.celda(c) for c in t.columnas]
        tt.filas = [[u.celda(v) for v in f] for f in t.filas]
        tt.nota = u.txt(t.nota)
        tt.filas_num = [[u.celda_numero(v) for v in f] for f in t.filas]
        rf.tablas.append(tt)
    rf.unidades = u
    return rf


def limpiar(texto):
    """Texto en SI (Pa, N/m, N) sin marcas; útil para depurar y para pruebas."""
    return Unidades.de_dict({"sistema": "SI"}).txt(texto)
