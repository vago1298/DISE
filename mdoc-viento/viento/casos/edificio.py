"""Construcciones de planta rectangular cerrada (inciso 3.5.1 y 3.5.2).

Techo plano, a un agua, a dos aguas o a cuatro aguas. Se calculan:
  * presiones para la estructura principal por zonas (KL = Kra = 1),
  * presiones por marco y por columna de muro testero (como las Tablas E.6.1 a E.6.5),
  * presiones locales para elementos secundarios (largueros, montantes) y
    recubrimientos/anclajes (KL de la Tabla 3.6, Kra = 1.5),
  * patrones de carga para exportar a SAP2000/ETABS.

Sistema de coordenadas del edificio:
  x: perpendicular a la cumbrera (0 … ancho = claro)
  y: paralelo a la cumbrera (0 … largo)
  z: vertical, desde el desplante
θ = 0° viento en +x, 180° en −x, 90° en +y, 270° en −y.
"""
import math
from dataclasses import dataclass, field
from typing import Dict, List, Optional

from .. import coeficientes as C
from ..resultado import Resultado, Tabla, PatronCarga
from ..util import promedio_por_tramos, ejes
from .. import largueros_muro as LM
from ..unidades import P, W, UP, UW
from ..velocidad import Sitio

TECHOS = {
    "plano": "Techo plano (γ = 0°)",
    "un_agua": "Techo a un agua",
    "dos_aguas": "Techo a dos aguas",
    "cuatro_aguas": "Techo a cuatro aguas",
}

DIRECCIONES = {
    0: ((1.0, 0.0, 0.0), "θ = 0°: viento normal a la cumbrera, en +x"),
    180: ((-1.0, 0.0, 0.0), "θ = 180°: viento normal a la cumbrera, en −x"),
    90: ((0.0, 1.0, 0.0), "θ = 90°: viento paralelo a la cumbrera, en +y"),
    270: ((0.0, -1.0, 0.0), "θ = 270°: viento paralelo a la cumbrera, en −y"),
}

MUROS = {
    "x0": "Muro longitudinal x = 0",
    "x1": "Muro longitudinal x = ancho",
    "y0": "Muro testero y = 0",
    "y1": "Muro testero y = largo",
}


@dataclass
class Abertura:
    """Abertura dominante para la Tabla 3.8(b)."""
    muro: str            # 'x0', 'x1', 'y0', 'y1' o 'techo'
    posicion: float      # coordenada del centro de la abertura a lo largo del muro, m
    r: float             # relación área dominante / (otras aberturas + permeabilidad)
    ancho: float = 0.0   # ancho y alto de la abertura (sólo para dibujarla en la vista 3D), m
    alto: float = 0.0


@dataclass
class EdificioCerrado:
    sitio: Sitio
    ancho: float                 # claro perpendicular a la cumbrera, m
    largo: float                 # longitud paralela a la cumbrera, m
    h_alero: float               # altura de muros (alero), m
    h_cumbrera: float = None     # altura de cumbrera, m
    techo: str = "dos_aguas"
    lado_alto: str = "x1"        # techo a un agua: lado alto 'x0' o 'x1'
    hp: float = 0.0              # altura del parapeto, m
    direcciones: List[int] = field(default_factory=lambda: [0, 90, 180, 270])
    # presión interior
    cpi_caso: str = "4"          # Tabla 3.8(a)
    abertura: Optional[Abertura] = None
    cpi_manual: Optional[Dict[int, List[float]]] = None
    # áreas tributarias (m²)
    A_ppal_muro: float = 0.0     # estructura principal en muros laterales
    A_ppal_techo: float = 0.0    # estructura principal en cubierta
    A_sec_muro: float = 0.0      # largueros / montantes de muro
    A_sec_techo: float = 0.0     # largueros / viguetas de cubierta
    A_recub: float = 1.0         # recubrimientos y anclajes
    # marcos y columnas de testeros (opcional)
    sep_marcos: float = 0.0
    sep_col_testero: float = 0.0
    # cubierta: presión de área (kgf/m²) o carga lineal directa en los largueros (kgf/m)
    carga_cubierta: str = "presion"     # 'presion' | 'largueros'
    sep_largueros: float = 1.5           # separación de largueros de cubierta medida sobre la pendiente, m
    vigas_perimetrales: str = "marco"    # 'marco' | 'principales' (vigas principales en el perímetro y largueros encima)
    # muros: presión de área (kgf/m²) o carga lineal en las columnas (kgf/m)
    carga_muros: str = "presion"         # 'presion' | 'columnas' | 'largueros' | 'columnas_largueros'
    n_largueros_muro: int = 0            # largueros de muro entre la base y el alero (0 = usar la separación)
    sep_largueros_muro: float = 1.5      # separación vertical de largueros de muro, m
    n_col_largo: int = 0                 # número de columnas en cada muro longitudinal (eje y), con esquinas
    n_col_testero: int = 0               # número de columnas en cada testero (eje x), con esquinas
    crujias_y: int = 0                   # número de crujías a lo largo de Y (entre marcos); columnas = crujías + 1
    crujias_x: int = 0                   # número de crujías en los testeros, a lo largo de X
    ejes_col_largo: List[float] = None   # posiciones y de columnas en muros longitudinales (vacío = separación de marcos)
    ejes_col_testero: List[float] = None  # posiciones x de columnas en testeros (vacío = separación de columnas)
    col_d: float = 0.0                   # peralte de las columnas (vista 3D), m; 0 = automático
    col_bf: float = 0.0                  # ancho de patín de las columnas, m; 0 = automático
    # muros que reciben viento (los demás tienen vecinos pegados: Cpe exterior = 0, sólo actúa Cpi)
    muros_viento: List[str] = field(default_factory=lambda: ["x0", "x1", "y0", "y1"])
    # estructura para la vista 3D y los planos (no cambia las cargas de viento)
    tipo_marco: str = "laminado"         # 'laminado' | 'triangular' | 'paralelas'
    peralte_apoyo: float = 0.40          # peralte de la armadura en el apoyo (entre ejes de cuerdas), m
    diagonales: str = "estandar"         # 'estandar' | 'invertidas'
    montantes_en_largueros: bool = True
    columna_central: str = "auto"        # 'auto' | 'si' | 'no'
    claro_col_central: float = 30.0      # claro a partir del cual se pone la columna central (modo auto), m
    tensores: int = 1                    # líneas de tensores de largueros por crujía
    tornapuntas: bool = True
    zapatas: bool = True
    piso: bool = False
    altura_block: float = 0.0            # muro de block en la parte baja de los muros, m
    aberturas: List[dict] = None         # portones, ventanas, celosías, vanos y puertas (vista 3D y planos)
    perfiles: Dict[str, dict] = None     # {grupo: {"serie", "perfil"}}
    titulo: str = "Construcción cerrada de planta rectangular"

    # ------------------------------------------------------------ geometría
    def __post_init__(self):
        if self.h_cumbrera is None or self.techo == "plano":
            self.h_cumbrera = self.h_alero if self.techo == "plano" else (self.h_cumbrera or self.h_alero)

    @property
    def gamma(self):
        dh = self.h_cumbrera - self.h_alero
        if self.techo == "plano" or dh <= 0:
            return 0.0
        run = self.ancho if self.techo == "un_agua" else self.ancho / 2.0
        return math.degrees(math.atan(dh / run))

    @property
    def hbar(self):
        """Altura de referencia h̄ (altura promedio de la cubierta)."""
        if self.techo == "plano":
            return self.h_alero
        return (self.h_alero + self.h_cumbrera) / 2.0

    def z_techo(self, x, y=None):
        ha, hc, a = self.h_alero, self.h_cumbrera, self.ancho
        if self.techo == "plano":
            return ha
        if self.techo == "un_agua":
            t = x / a if self.lado_alto == "x1" else 1 - x / a
            return ha + (hc - ha) * t
        zx = ha + (hc - ha) * (1 - abs(x - a / 2) / (a / 2))
        if self.techo == "cuatro_aguas" and y is not None:
            zy = ha + (hc - ha) * min(1.0, min(y, self.largo - y) / (a / 2))
            return min(zx, zy)
        return zx

    def caras_techo(self):
        """Caras de la cubierta: (nombre, normal exterior)."""
        g = math.radians(self.gamma)
        s, c = math.sin(g), math.cos(g)
        if self.techo == "plano" or self.gamma == 0:
            return [("Cubierta", (0.0, 0.0, 1.0))]
        if self.techo == "un_agua":
            sx = -s if self.lado_alto == "x1" else s
            return [("Cubierta a un agua", (sx, 0.0, c))]
        caras = [("Faldón x < ancho/2", (-s, 0.0, c)), ("Faldón x > ancho/2", (s, 0.0, c))]
        if self.techo == "cuatro_aguas":
            caras += [("Faldón testero y = 0", (0.0, -s, c)), ("Faldón testero y = largo", (0.0, s, c))]
        return caras

    def dims(self, th):
        """(b, d) para la dirección θ: b perpendicular al viento, d paralela."""
        return (self.largo, self.ancho) if th in (0, 180) else (self.ancho, self.largo)

    def u(self, th, p):
        """Distancia horizontal desde la arista de barlovento en la dirección θ."""
        x, y = p[0], p[1]
        return {0: x, 180: self.ancho - x, 90: y, 270: self.largo - y}[th]

    # ------------------------------------------------------------ muros con viento / con vecinos
    @staticmethod
    def muro_de(n):
        """Muro ('x0', 'x1', 'y0', 'y1') de una normal horizontal; None para la cubierta."""
        nx, ny, nz = n
        if abs(nz) > 0.35:
            return None
        if abs(nx) >= abs(ny):
            return "x0" if nx < 0 else "x1"
        return "y0" if ny < 0 else "y1"

    def expuesto(self, muro):
        return muro is None or self.muros_viento is None or muro in self.muros_viento

    def muros_con_vecino(self):
        return [m for m in ("x0", "x1", "y0", "y1") if not self.expuesto(m)]

    def muro_rol(self, th, rol):
        """Muros con el papel 'MB', 'MS' o 'ML' en la dirección θ."""
        normales = {"x0": (-1, 0, 0), "x1": (1, 0, 0), "y0": (0, -1, 0), "y1": (0, 1, 0)}
        return [m for m, n in normales.items() if self._cara(n, DIRECCIONES[th][0]) == rol]

    def _vecino_txt(self, th, rol):
        """Texto de los muros con vecino que tienen el papel dado (o '')."""
        m = [x for x in self.muro_rol(th, rol) if not self.expuesto(x)]
        return ", ".join(MUROS[x] for x in m)

    # ------------------------------------------------------------ clasificación
    @staticmethod
    def _cara(normal, w):
        nx, ny, nz = normal
        if nz > 0.35:
            nh = math.hypot(nx, ny)
            if nh < 1e-6:
                return "CH"            # cubierta horizontal
            s = (nx * w[0] + ny * w[1]) / nh
            if s < -0.3:
                return "CB"
            if s > 0.3:
                return "CS"
            return "CT"
        if nz < -0.35:
            return None
        nh = math.hypot(nx, ny) or 1.0
        s = (nx * w[0] + ny * w[1]) / nh
        if s < -0.5:
            return "MB"
        if s > 0.5:
            return "MS"
        return "ML"

    def _cpe_techo(self, th, u, cara):
        b, d = self.dims(th)
        hd = self.hbar / d
        normal = th in (0, 180)
        if self.gamma < 10 or cara == "CH":
            return C.cpe_cubierta_horizontal(u, self.hbar, hd)
        if self.techo in ("un_agua", "dos_aguas"):
            if not normal:
                return C.cpe_cubierta_horizontal(u, self.hbar, hd)
            if cara == "CB":
                return C.cpe_cubierta_barlovento(hd, self.gamma)
            v = C.cpe_cubierta_sotavento(hd, self.gamma, b / d)
            return v, v
        # cuatro aguas
        if cara == "CB":
            return C.cpe_cubierta_barlovento(hd, self.gamma)
        v = C.cpe_cubierta_sotavento(hd, self.gamma, b / d)
        return v, v

    def cpe_sotavento(self, th):
        b, d = self.dims(th)
        return C.cpe_sotavento(th in (0, 180), d / b, self.gamma, self.techo)

    # ------------------------------------------------------------ presión interior
    def _superficie_muro(self, muro, th):
        w = DIRECCIONES[th][0]
        normales = {"x0": (-1, 0, 0), "x1": (1, 0, 0), "y0": (0, -1, 0), "y1": (0, 1, 0)}
        if muro == "techo":
            return "TECHO"
        return self._cara(normales[muro], w)

    def cpi(self, th):
        """Lista de valores de Cpi a revisar para la dirección θ."""
        if self.cpi_manual and th in self.cpi_manual:
            return list(self.cpi_manual[th])
        if self.abertura:
            ab = self.abertura
            sup = self._superficie_muro(ab.muro, th)
            if sup == "MB":
                cpe = C.cpe_barlovento()
            elif sup == "MS":
                cpe = self.cpe_sotavento(th)
            elif sup == "ML":
                # posición de la abertura medida desde la arista de barlovento
                if ab.muro in ("y0", "y1"):
                    u = ab.posicion if th == 0 else self.ancho - ab.posicion
                else:
                    u = ab.posicion if th == 90 else self.largo - ab.posicion
                cpe = C.cpe_lateral(u, self.hbar)
            else:
                cpe = self._cpe_techo(th, ab.posicion, "CH")[0]
            return C.cpi_abertura_dominante(sup if sup in ("MB", "MS", "ML") else "TECHO", ab.r, cpe)
        return C.cpi_permeables(self.cpi_caso)

    def descripcion_cpi(self, th):
        if self.cpi_manual and th in self.cpi_manual:
            return "Cpi definido por el usuario"
        if self.abertura:
            sup = self._superficie_muro(self.abertura.muro, th)
            nombre = {"MB": "barlovento", "MS": "sotavento", "ML": "muro lateral", "TECHO": "techo"}[sup or "TECHO"]
            return (f"Abertura dominante en {MUROS.get(self.abertura.muro, 'techo')} ({nombre}), "
                    f"r = {self.abertura.r:g} → Tabla 3.8(b)")
        return f"Tabla 3.8(a), caso {self.cpi_caso}: {C.CASOS_3_8A[self.cpi_caso][0]}"

    # ------------------------------------------------------------ presiones
    def qh(self):
        return self.sitio.qz(self.hbar)

    def presion_principal(self, th, caso_techo, cpi, A_muro=None, A_techo=None):
        """Función presion(p, n) para exportar (Kra = KL = 1). Por defecto usa las áreas de la
        estructura principal; con A_muro/A_techo se obtiene la de elementos secundarios (largueros)."""
        w = DIRECCIONES[th][0]
        qh = self.qh()
        pi = cpi * qh
        ka_ml = C.KA(self.A_ppal_muro if A_muro is None else A_muro)
        ka_t = C.KA(self.A_ppal_techo if A_techo is None else A_techo)
        cms = self.cpe_sotavento(th)

        def presion(p, n):
            cara = self._cara(n, w)
            if cara is None:
                return None
            if cara in ("MB", "MS", "ML") and not self.expuesto(self.muro_de(n)):
                return -pi                       # muro con vecino: sólo presión interior
            u = self.u(th, p)
            if cara == "MB":
                return C.cpe_barlovento() * self.sitio.qz(max(p[2], 0.0)) - pi
            if cara == "MS":
                return cms * qh - pi
            if cara == "ML":
                return C.cpe_lateral(u, self.hbar) * ka_ml * qh - pi
            c1, c2 = self._cpe_techo(th, u, cara)
            return (c1 if caso_techo == 1 else c2) * ka_t * qh - pi
        return presion

    # ------------------------------------------------------------ tablas
    def _zonas_techo(self, th):
        """[(cara, u0, u1, c1, c2)] para la estructura principal."""
        b, d = self.dims(th)
        hd = self.hbar / d
        w = DIRECCIONES[th][0]
        out = []
        horizontal = self.gamma < 10 or self.techo == "plano"
        normal = th in (0, 180)
        if horizontal or (self.techo in ("un_agua", "dos_aguas") and not normal):
            for a, bb, c1, c2 in C.tramos_cubierta_horizontal(d, self.hbar, hd):
                out.append(("Cubierta (Tabla 3.4(b))", a, bb, c1, c2))
            return out
        for nombre, n in self.caras_techo():
            cara = self._cara(n, w)
            c1, c2 = self._cpe_techo(th, 0.0, cara)
            if self.techo == "dos_aguas":
                u0, u1 = (0.0, d / 2) if cara == "CB" else (d / 2, d)
            elif self.techo == "un_agua":
                u0, u1 = 0.0, d
            else:
                u0, u1 = None, None
            tabla = "3.4(a)" if cara == "CB" else "3.4(c)"
            etiqueta = {"CB": "barlovento", "CS": "sotavento", "CT": "transversal (CT)"}[cara]
            out.append((f"{nombre} – {etiqueta} (Tabla {tabla})", u0, u1, c1, c2))
        return out

    def _cols_cpi(self, cpis, lineal=False):
        if lineal:
            return [f"pz Cpi={c:+.2f} {UP} → w {UW}" for c in cpis]
        return [f"pz Cpi={c:+.2f} {UP}" for c in cpis]

    @staticmethod
    def _pz_txt(p):
        return P(p)

    @staticmethod
    def _pw(p, bt):
        return f"{P(p)} → {W(p * bt)}"

    def _tabla_principal(self, th):
        b, d = self.dims(th)
        cpis = self.cpi(th)
        qh = self.qh()
        ka_ml, ka_t = C.KA(self.A_ppal_muro), C.KA(self.A_ppal_techo)
        filas = []
        # barlovento
        H = self.h_cumbrera
        niveles = [min(10.0, H)]
        z = 10.0
        while H > 10.0 and z < H:
            z = min(z + 3.0, H)
            niveles.append(z)
        for z in niveles:
            q = self.sitio.qz(z)
            pe = 0.8 * q
            filas.append(["Muro de barlovento", f"z ≤ {z:.2f} m" if z <= 10 else f"z = {z:.2f} m", 0.80, 1.00,
                          P(q)] + [self._pz_txt(pe - c * qh) for c in cpis])
        cms = self.cpe_sotavento(th)
        filas.append(["Muro de sotavento", "toda la superficie", round(cms, 3), 1.00, P(qh)] +
                     [self._pz_txt(cms * qh - c * qh) for c in cpis])
        for a, bb, cpe in C.tramos_lateral(d, self.hbar):
            filas.append(["Muros laterales", f"{a:.2f} – {bb:.2f} m", cpe, round(ka_ml, 3), P(qh)] +
                         [self._pz_txt(cpe * ka_ml * qh - c * qh) for c in cpis])
        for m in self.muros_con_vecino():
            filas.append([f"{MUROS[m]} – con vecino, sin viento", "toda la superficie", 0.0, 1.00, P(qh)] +
                         [self._pz_txt(-c * qh) for c in cpis])
        for nombre, a, bb, c1, c2 in self._zonas_techo(th):
            zona = f"{a:.2f} – {bb:.2f} m" if a is not None else "toda la cara"
            for k, cpe in enumerate((c1, c2) if abs(c1 - c2) > 1e-9 else (c1,), start=1):
                filas.append([nombre + (f" caso {k}" if abs(c1 - c2) > 1e-9 else ""), zona, round(cpe, 3), round(ka_t, 3),
                              P(qh)] + [self._pz_txt(cpe * ka_t * qh - c * qh) for c in cpis])
        return Tabla(
            titulo=f"Estructura principal – {DIRECCIONES[th][1]}",
            columnas=["Superficie", "Zona (desde barlovento)", "Cpe", "KA", f"qz {UP}"] + self._cols_cpi(cpis),
            filas=filas, grupo="Estructura principal",
            nota=(f"pz = Cpe·KA·KL·Kra·qz − Cpi·Kra·qz(h̄), KL = Kra = 1. KA muros laterales con A = "
                  f"{self.A_ppal_muro:g} m², cubierta con A = {self.A_ppal_techo:g} m². {self.descripcion_cpi(th)}."
                  + (" Muros con vecino (Cpe = 0, sólo Cpi): " + ", ".join(MUROS[m] for m in self.muros_con_vecino())
                     + "; los renglones de barlovento, sotavento o laterales no se aplican a esos muros."
                     if self.muros_con_vecino() else "")))

    def _tabla_local(self, th, tipo):
        """Elementos secundarios ('secundario') o recubrimientos/anclajes ('recubrimiento')."""
        b, d = self.dims(th)
        H_D = self.hbar / min(self.ancho, self.largo)
        a_0 = C.a0(b, d, self.hbar)
        cpis = self.cpi(th)
        if tipo == "recubrimiento":
            kra = 1.5
            q = self.sitio.qz_recubrimientos(self.hbar)
            q_mb = self.sitio.qz_recubrimientos(self.h_cumbrera)
            A_m = A_t = self.A_recub
            titulo = "Recubrimientos y anclajes"
        else:
            kra = 1.0
            q = self.qh()
            q_mb = self.sitio.qz(self.h_cumbrera)
            A_m, A_t = self.A_sec_muro, self.A_sec_techo
            titulo = "Elementos secundarios (largueros, montantes, viguetas)"
        ka_m, ka_t = C.KA(A_m), C.KA(A_t)
        kr = C.Kr_parapeto(self.hp, self.hbar, min(self.ancho, self.largo)) if self.gamma < 10 else 1.0
        lin = tipo == "secundario" and self.carga_cubierta == "largueros" and self.sep_largueros > 0
        filas = []

        def fila(sup, zona, ref, cpe, ka, kl, Af, area, qq):
            kl_ef = C.limitar_KL(kl, cpe)
            pe = cpe * ka * kl_ef * kra * qq
            nota = ""
            if kl > 1 and Af is not None and area > Af:
                nota = f"KL sólo sobre {Af:.2f} m²; resto KL = 1"
            if kl_ef < kl:
                nota = (nota + "; " if nota else "") + "KL·Cpe limitado a −3.0"
            filas.append([sup, zona, ref, round(cpe, 3), round(ka, 3), round(kl_ef, 3),
                          f"{Af:.2f}" if Af else "—"] +
                         [(self._pw(pe - c * kra * q, self.sep_largueros) if lin and not sup.startswith("Muro")
                           else self._pz_txt(pe - c * kra * q)) for c in cpis] + [nota])

        # muro de barlovento
        fila("Muro de barlovento", "toda la superficie", "—", 0.8, 1.0, 1.0, None, A_m, q_mb)
        fila("Muro de barlovento", "toda la superficie", "MBA1", 0.8, 1.0, 1.5, 0.25 * a_0 ** 2, A_m, q_mb)
        # sotavento
        fila("Muro de sotavento", "toda la superficie", "—", self.cpe_sotavento(th), 1.0, 1.0, None, A_m, q)
        # laterales
        zonas = C.zonas_KL("ML", a_0, H_D, self.gamma)
        cortes = sorted({0.0, d} | {z["ancho"] for z in zonas if z["ancho"]} |
                        {a for a, _, _ in C.tramos_lateral(d, self.hbar)} | {bb for _, bb, _ in C.tramos_lateral(d, self.hbar)})
        cortes = [c for c in cortes if c <= d]
        for a, bb in zip(cortes, cortes[1:]):
            cpe = C.cpe_lateral((a + bb) / 2, self.hbar)
            zona = f"{a:.2f} – {bb:.2f} m"
            fila("Muros laterales", zona, "—", cpe, ka_m, 1.0, None, A_m, q)
            for z in zonas:
                dentro = z["ancho"] is None and a >= a_0 - 1e-9 or (z["ancho"] and bb <= z["ancho"] + 1e-9)
                if dentro and cpe < 0:
                    fila("Muros laterales", zona, z["ref"], cpe, ka_m, z["KL"], z["Af"], A_m, q)
        # cubierta
        normal = th in (0, 180)
        horizontal = self.gamma < 10 or self.techo == "plano" or (self.techo in ("un_agua", "dos_aguas") and not normal)
        zt = self._zonas_techo(th)
        zonas_cb = C.zonas_KL("CB", a_0, H_D, self.gamma)
        for z in zonas_cb:
            if kr < 1.0 and z["KL"] > 1.0:
                z["KL"] = max(1.0, z["KL"] * kr)
                z["ref"] += f" (Kr={kr:.2f})"
        if horizontal:
            cortes = sorted({0.0, d, 0.5 * a_0, a_0} | {a for _, a, _, _, _ in zt} | {bb for _, _, bb, _, _ in zt})
            cortes = [c for c in cortes if c <= d + 1e-9]
            esquina = [z for z in zonas_cb if z.get("esquina")]
            if esquina:
                c1, c2 = C.cpe_cubierta_horizontal(0.0, self.hbar, self.hbar / d)
                for k, cpe in enumerate((c1, c2), 1):
                    fila("Cubierta", f"esquina {a_0:.2f}×{a_0:.2f} m", "—", cpe, ka_t, 1.0, None, A_t, q)
                    if cpe < 0:
                        fila("Cubierta", f"esquina {a_0:.2f}×{a_0:.2f} m", "CBC1", cpe, ka_t, 3.0, esquina[0]["Af"], A_t, q)
            for a, bb in zip(cortes, cortes[1:]):
                c1, c2 = C.cpe_cubierta_horizontal((a + bb) / 2, self.hbar, self.hbar / d)
                zona = f"{a:.2f} – {bb:.2f} m"
                for cpe in sorted({round(c1, 4), round(c2, 4)}):
                    fila("Cubierta", zona, "—", cpe, ka_t, 1.0, None, A_t, q)
                    for z in zonas_cb:
                        if not z.get("esquina") and bb <= z["ancho"] + 1e-9 and cpe < 0:
                            fila("Cubierta", zona, z["ref"], cpe, ka_t, z["KL"], z["Af"], A_t, q)
        else:
            for nombre, a, bb, c1, c2 in zt:
                cara = "CB" if "barlovento" in nombre else "CS"
                for cpe in sorted({round(c1, 4), round(c2, 4)}):
                    fila(nombre, "toda la cara", "—", cpe, ka_t, 1.0, None, A_t, q)
                    if cpe < 0:
                        if cara == "CB":
                            for z in zonas_cb:
                                fila(nombre, f"franja de {z['ancho']:.2f} m en el alero", z["ref"], cpe, ka_t,
                                     z["KL"], z["Af"], A_t, q)
                        elif self.techo == "dos_aguas":
                            for z in C.zonas_KL("CS", a_0, H_D, self.gamma, cumbrera=True):
                                fila(nombre, f"franja de {z['ancho']:.2f} m junto a la cumbrera", z["ref"], cpe,
                                     ka_t, z["KL"], z["Af"], A_t, q)
        return Tabla(
            titulo=f"{titulo} – {DIRECCIONES[th][1]}",
            columnas=["Superficie", "Zona", "Ref. Tabla 3.6", "Cpe", "KA", "KL", "Af máx m²"] +
                     ([f"pz Cpi={c:+.2f} {UP} (cubierta → w {UW})" for c in cpis] if lin else self._cols_cpi(cpis))
                     + ["Nota"],
            filas=filas, grupo=titulo,
            nota=(f"a0 = mín(0.2b, 0.2d, h̄) = {a_0:.2f} m; Kra = {kra:.2f}; qz = {P(q)}; "
                  f"áreas: muros {A_m:g} m², cubierta {A_t:g} m². pz = Cpe·KA·KL·Kra·qz − Cpi·Kra·qz. "
                  f"Se revisa también KL = 1 (inciso 3.5.1.1)."
                  + (f" En la cubierta, w = pz × s con s = {self.sep_largueros:g} m (separación de largueros)." if lin
                     else "")))

    def _tabla_marcos(self, th):
        """Presiones y cargas lineales por marco (marcos perpendiculares a la cumbrera)."""
        qh = self.qh()
        cpis = self.cpi(th)
        g = math.radians(self.gamma)
        largo_faldon = (self.ancho / (2.0 if self.techo in ("dos_aguas", "cuatro_aguas") else 1.0)) / math.cos(g)
        filas = []
        for i, (y, y0, y1) in enumerate(self.ejes_y()):
            bt = y1 - y0
            etq_m = f"Marco {i + 1} (y = {y:.2f})" + (" – orilla, ½ ancho" if min(abs(y - y0), abs(y - y1)) < 1e-6 else "")
            A_m, A_t = bt * self.h_alero, bt * largo_faldon
            ka_m, ka_t = C.KA(A_m), C.KA(A_t)
            if th in (90, 270):
                uu0, uu1 = (y0, y1) if th == 90 else (self.largo - y1, self.largo - y0)
                cml = promedio_por_tramos(uu0, uu1, C.tramos_lateral(self.largo, self.hbar))
                tr = C.tramos_cubierta_horizontal(self.largo, self.hbar, self.hbar / self.largo)
                if self.techo == "cuatro_aguas" and self.gamma >= 10:
                    tr = None
                vec = self.muros_con_vecino()
                lados = [("Muros laterales", True)] if not ({"x0", "x1"} & set(vec)) else \
                    [(f"Columna {'x = 0' if m == 'x0' else 'x = claro'} (lateral" + (")" if self.expuesto(m) else
                      ", vecino, sin viento)"), self.expuesto(m)) for m in ("x0", "x1")]
                for nom, e in lados:
                    cc = cml if e else 0.0
                    filas.append([etq_m, nom, f"{bt:.2f}", f"{A_m:.2f}",
                                  round(cc, 3), round(ka_m if e else 1.0, 3)] +
                                 [self._pw(cc * (ka_m if e else 1.0) * qh - c * qh, bt) for c in cpis])
                if tr:
                    for k in (1, 2):
                        ct = promedio_por_tramos(uu0, uu1, [(a, b, c1 if k == 1 else c2) for a, b, c1, c2 in tr])
                        filas.append([etq_m, f"Cubierta caso {k}", f"{bt:.2f}", f"{A_t:.2f}",
                                      round(ct, 3), round(ka_t, 3)] +
                                     [self._pw(ct * ka_t * qh - c * qh, bt)
                                      for c in cpis])
            else:
                cms = self.cpe_sotavento(th)
                emb = self.expuesto(self.muro_rol(th, "MB")[0])
                ems = self.expuesto(self.muro_rol(th, "MS")[0])
                pmb = [(0.8 * self.sitio.qz(self.h_alero) if emb else 0.0) - c * qh for c in cpis]
                filas.append([etq_m, "Columna barlovento" + ("" if emb else " (vecino, sin viento)"),
                              f"{bt:.2f}", f"{A_m:.2f}", 0.80 if emb else 0.0, 1.0] + [self._pw(p, bt) for p in pmb])
                cs_ = cms if ems else 0.0
                filas.append([etq_m, "Columna sotavento" + ("" if ems else " (vecino, sin viento)"),
                              f"{bt:.2f}", f"{A_m:.2f}", round(cs_, 3), 1.0] +
                             [self._pw(cs_ * qh - c * qh, bt) for c in cpis])
                for nombre, a, bb, c1, c2 in self._zonas_techo(th):
                    for k, ct in enumerate((c1, c2), 1):
                        zona = f"{nombre}, {a:.2f}–{bb:.2f} m caso {k}" if a is not None else f"{nombre} caso {k}"
                        filas.append([etq_m, zona, f"{bt:.2f}", f"{A_t:.2f}",
                                      round(ct, 3), round(ka_t, 3)] +
                                     [self._pw(ct * ka_t * qh - c * qh, bt)
                                      for c in cpis])
        return Tabla(
            titulo=f"Presiones por marco – {DIRECCIONES[th][1]}",
            columnas=["Marco", "Elemento", "Ancho trib. m", "A trib. m²", "Cpe ponderado", "KA"] + self._cols_cpi(cpis, lineal=True),
            filas=filas, grupo="Estructura principal",
            nota=("Cpe ponderado por longitud dentro del ancho tributario de cada marco (como en las Tablas "
                  "E.6.4 y E.6.5 del manual). La carga lineal sobre la columna o viga del marco es pz × ancho "
                  "tributario (positiva hacia la superficie)."))

    def _tabla_testeros(self, th):
        """Columnas de los muros testeros (y = 0 y y = largo)."""
        qh = self.qh()
        cpis = self.cpi(th)
        filas = []
        for i, (x, x0, x1) in enumerate(self.ejes_x()):
            bt = x1 - x0
            # área tributaria con la altura variable del testero (integración por trapecios)
            pts = [x0 + (x1 - x0) * k / 20 for k in range(21)]
            A = sum((self.z_techo(pts[k]) + self.z_techo(pts[k + 1])) / 2 * (pts[k + 1] - pts[k]) for k in range(20))
            if th in (0, 180):
                uu0, uu1 = (x0, x1) if th == 0 else (self.ancho - x1, self.ancho - x0)
                cpe = promedio_por_tramos(uu0, uu1, C.tramos_lateral(self.ancho, self.hbar))
                ka = C.KA(A)
                sup = "lateral"
            else:
                cpe, ka, sup = None, 1.0, "barlovento/sotavento"
            if cpe is not None:
                if {"y0", "y1"} & set(self.muros_con_vecino()):
                    for m in ("y0", "y1"):
                        e = self.expuesto(m)
                        cc, kk = (cpe, ka) if e else (0.0, 1.0)
                        filas.append([f"Eje {i + 1} (x = {x:.2f})", f"lateral, {MUROS[m]}" + ("" if e else " (vecino)"),
                                      f"{bt:.2f}", f"{A:.2f}", round(cc, 3), round(kk, 3)] +
                                     [self._pz_txt(cc * kk * qh - c * qh) for c in cpis])
                else:
                    filas.append([f"Eje {i + 1} (x = {x:.2f})", sup, f"{bt:.2f}", f"{A:.2f}", round(cpe, 3), round(ka, 3)] +
                                 [self._pz_txt(cpe * ka * qh - c * qh) for c in cpis])
            else:
                cms = self.cpe_sotavento(th)
                emb = self.expuesto(self.muro_rol(th, "MB")[0])
                ems = self.expuesto(self.muro_rol(th, "MS")[0])
                filas.append([f"Eje {i + 1} (x = {x:.2f})", "testero de barlovento" + ("" if emb else " (vecino)"),
                              f"{bt:.2f}", f"{A:.2f}", 0.8 if emb else 0.0, 1.0] +
                             [self._pz_txt((0.8 * self.sitio.qz(self.h_cumbrera) if emb else 0.0) - c * qh) for c in cpis])
                cs_ = cms if ems else 0.0
                filas.append([f"Eje {i + 1} (x = {x:.2f})", "testero de sotavento" + ("" if ems else " (vecino)"),
                              f"{bt:.2f}", f"{A:.2f}", round(cs_, 3), 1.0] + [self._pz_txt(cs_ * qh - c * qh) for c in cpis])
        return Tabla(
            titulo=f"Columnas de muros testeros – {DIRECCIONES[th][1]}",
            columnas=["Eje", "Superficie", "Ancho trib. m", "A trib. m²", "Cpe ponderado", "KA"] + self._cols_cpi(cpis),
            filas=filas, grupo="Estructura principal",
            nota="Área tributaria con la altura variable del testero (Fig E.6.3). Cpe ponderado como en la Tabla E.6.1.")

    # ------------------------------------------------------------ columnas y largueros de muros
    @property
    def cubierta_lineal(self):
        """Largueros de cubierta con carga lineal: pedidos directamente o al pedir columnas/largueros de muro
        (así toda la estructura sale en kgf/m y no queda una parte en kgf/m²)."""
        return self.carga_cubierta == "largueros" or self.carga_muros != "presion"

    @property
    def muros_columnas(self):
        return self.carga_muros in ("columnas", "columnas_largueros")

    @property
    def muros_largueros(self):
        return self.carga_muros in ("largueros", "columnas_largueros")

    def sep_vertical_largueros(self):
        return LM.separacion(self.h_alero, self.n_largueros_muro, self.sep_largueros_muro)

    def _tabla_largueros_muro(self, th):
        def tipico(e, defecto):
            """Claro típico del larguero = ancho de crujía más frecuente (mediana)."""
            pos = [p for p, _, _ in e]
            anchos = sorted(b - a for a, b in zip(pos, pos[1:]))
            return anchos[len(anchos) // 2] if anchos else defecto
        span_y, span_x = tipico(self.ejes_y(), self.largo), tipico(self.ejes_x(), self.ancho)
        vec = lambda m: None if self.expuesto(m) else (0.0, self.qh(), "con vecino, sin viento")
        muros = [("A", MUROS["x0"], (-1.0, 0.0, 0.0), self.largo, lambda y: self.z_techo(0.0, y), span_y, "y", vec("x0")),
                 ("B", MUROS["x1"], (1.0, 0.0, 0.0), self.largo, lambda y: self.z_techo(self.ancho, y), span_y, "y", vec("x1")),
                 ("T", MUROS["y0"], (0.0, -1.0, 0.0), self.ancho, lambda x: self.z_techo(x, 0.0), span_x, "x", vec("y0")),
                 ("U", MUROS["y1"], (0.0, 1.0, 0.0), self.ancho, lambda x: self.z_techo(x, self.largo), span_x, "x", vec("y1"))]
        b, d = self.dims(th)
        return LM.tabla(th, DIRECCIONES[th][1], muros, self.cpi(th), self.qh(), self.sitio.qz, self.cpe_sotavento(th),
                        d, self.hbar, self.sep_vertical_largueros(), self.A_sec_muro, DIRECCIONES[th][0],
                        a_0=C.a0(b, d, self.hbar), H_D=self.hbar / min(self.ancho, self.largo))

    def ejes_y(self):
        """Ejes de columnas de los muros longitudinales (x = 0 y x = claro) = ejes de marcos."""
        return ejes(self.largo, self.sep_marcos or 7.5, self.ejes_col_largo, self.crujias_y + 1 if self.crujias_y else self.n_col_largo)

    def ejes_x(self):
        """Ejes de columnas de los muros testeros (y = 0 y y = largo)."""
        return ejes(self.ancho, self.sep_col_testero or 6.0, self.ejes_col_testero, self.crujias_x + 1 if self.crujias_x else self.n_col_testero)

    def A_columna_tipica(self):
        ys = self.ejes_y()
        if len(ys) < 3:
            return (ys[0][2] - ys[0][1]) * self.h_alero if ys else 0.0
        anchos = sorted(b - a for _, a, b in ys)
        return anchos[len(anchos) // 2] * self.h_alero

    def columnas(self):
        """[(id, muro, normal, posición, (inicio, fin) del ancho trib., altura)] de las columnas de los muros."""
        out = []
        for muro, xw, nx in (("x0", 0.0, -1.0), ("x1", self.ancho, 1.0)):
            for i, (y, y0, y1) in enumerate(self.ejes_y(), 1):
                out.append((f"{'A' if muro == 'x0' else 'B'}{i}", MUROS[muro], (nx, 0.0, 0.0), y, (y0, y1),
                            self.z_techo(xw, y)))
        for muro, yw, ny in (("y0", 0.0, -1.0), ("y1", self.largo, 1.0)):
            for i, (x, x0, x1) in enumerate(self.ejes_x(), 1):
                out.append((f"{'T' if muro == 'y0' else 'U'}{i}", MUROS[muro], (0.0, ny, 0.0), x, (x0, x1),
                            self.z_techo(x, yw)))
        return out

    def _tabla_columnas(self, th):
        """Carga lineal w = pz × ancho tributario en cada columna de muro (estructura principal)."""
        qh = self.qh()
        cpis = self.cpi(th)
        w = DIRECCIONES[th][0]
        b, d = self.dims(th)
        cms = self.cpe_sotavento(th)
        filas = []
        for cid, muro, n, pos, (a0, a1), h in self.columnas():
            bt = a1 - a0
            if n[0]:
                A = bt * self.h_alero if self.techo != "un_agua" else bt * h
            else:
                k = 20
                pts = [a0 + (a1 - a0) * j / k for j in range(k + 1)]
                A = sum((self.z_techo(pts[j]) + self.z_techo(pts[j + 1])) / 2 * (pts[j + 1] - pts[j]) for j in range(k))
            cara = self._cara(n, w)
            if not self.expuesto(self.muro_de(n)):
                cpe, ka, sup, zona = 0.0, 1.0, "con vecino, sin viento", "sólo Cpi"
                vals = [-c * qh for c in cpis]
            elif cara == "MB":
                cpe, ka, sup = 0.8, 1.0, "barlovento"
                vals = [0.8 * self.sitio.qz(h) - c * qh for c in cpis]
                zona = f"z = {h:.2f} m (máx.)" if h > 10 else "z ≤ 10 m"
            elif cara == "MS":
                cpe, ka, sup = cms, 1.0, "sotavento"
                vals = [cms * qh - c * qh for c in cpis]
                zona = "toda la altura"
            else:
                L = self.largo if n[0] else self.ancho
                if n[0]:
                    u0, u1 = (a0, a1) if th == 90 else (L - a1, L - a0)
                else:
                    u0, u1 = (a0, a1) if th == 0 else (L - a1, L - a0)
                cpe = promedio_por_tramos(u0, u1, C.tramos_lateral(d, self.hbar))
                ka = C.KA(A)
                sup = "lateral"
                vals = [cpe * ka * qh - c * qh for c in cpis]
                zona = f"{u0:.2f} – {u1:.2f} m desde barlovento"
            filas.append([cid, muro, f"{pos:.2f}", f"{h:.2f}", f"{bt:.2f}", f"{A:.2f}", sup, zona, round(cpe, 3),
                          round(ka, 3)] + [self._pw(v, bt) for v in vals] +
                         ["orilla: ½ ancho tributario" if min(abs(pos - a0), abs(pos - a1)) < 1e-6 else "intermedia"])
        return Tabla(
            titulo=f"Cargas en columnas de muros – {DIRECCIONES[th][1]}",
            columnas=["Columna", "Muro", "Posición m", "Altura m", "Ancho trib. m", "A trib. m²", "Superficie", "Zona",
                      "Cpe", "KA"] + self._cols_cpi(cpis, lineal=True) + ["Ubicación"],
            filas=filas, grupo="Columnas de muros",
            nota=("w = pz × ancho tributario, perpendicular al muro y positiva hacia la superficie. Columnas A y B en los "
                  "muros longitudinales x = 0 y x = claro (ejes de marcos); T y U en los testeros y = 0 y y = largo. "
                  "Las columnas de esquina reciben la carga de los dos muros. En barlovento pz varía con qz(z): se "
                  "reporta el valor en la parte superior (la exportación a SAP2000/ETABS aplica la variación con la "
                  "altura). En muros laterales, Cpe ponderado en el ancho tributario y KA con el área tributaria de "
                  "cada columna."))

    # ------------------------------------------------------------ largueros de cubierta
    def A_area_larguero(self):
        """Área tributaria de un larguero de cubierta para KA (Tabla 3.5)."""
        if self.A_sec_techo > 0:
            return self.A_sec_techo
        if self.sep_largueros > 0 and (self.sep_marcos > 0 or self.n_col_largo >= 2 or self.crujias_y or
                                       self.ejes_col_largo):
            return self.sep_largueros * (self.A_columna_tipica() / self.h_alero)
        return 0.0

    def largueros(self):
        """[(nombre de la cara, normal, t, x, ancho tributario)] de los largueros de cubierta.

        t es la distancia sobre la pendiente desde el alero (o desde x = 0 en techo plano);
        el ancho tributario se mide sobre la pendiente. En techo a dos aguas cada faldón
        lleva su propio larguero de alero y de cumbrera."""
        g = math.radians(self.gamma)
        caras = self.caras_techo()
        if self.techo == "cuatro_aguas":
            caras = caras[:2]
        out = []
        dos = len(caras) == 2
        for k, (nombre, n) in enumerate(caras):
            run = self.ancho / 2 if dos else self.ancho
            Ls = run / math.cos(g)
            m = max(1, int(math.ceil(Ls / self.sep_largueros - 1e-9)))
            for i in range(m + 1):
                t = Ls * i / m
                trib = Ls / m * (0.5 if i in (0, m) else 1.0)
                if dos:
                    x = t * math.cos(g) if k == 0 else self.ancho - t * math.cos(g)
                elif self.techo == "un_agua" and self.lado_alto == "x0":
                    x = self.ancho - t * math.cos(g)
                else:
                    x = t * math.cos(g)
                out.append((nombre, n, t, x, trib))
        return out

    def _tabla_largueros(self, th):
        """Carga lineal w = pz × ancho tributario en cada larguero de cubierta (elementos secundarios)."""
        qh = self.qh()
        cpis = self.cpi(th)
        w = DIRECCIONES[th][0]
        A = self.A_area_larguero()
        ka = C.KA(A)
        horizontal = self.gamma < 10 or self.techo == "plano"
        filas = []
        dos_casos = False
        datos = []
        for i, (nombre, n, t, x, trib) in enumerate(self.largueros(), 1):
            cara = self._cara(n, w)
            if th in (90, 270) and (horizontal or self.techo in ("un_agua", "dos_aguas")):
                tramos = [(a, b, c1, c2) for a, b, c1, c2 in
                          C.tramos_cubierta_horizontal(self.largo, self.hbar, self.hbar / self.largo)]
                for a, b, c1, c2 in tramos:
                    y0, y1 = (a, b) if th == 90 else (self.largo - b, self.largo - a)
                    datos.append((i, nombre, x, trib, f"y = {y0:.2f} – {y1:.2f} m", c1, c2))
            else:
                c1, c2 = self._cpe_techo(th, self.u(th, (x, 0.0, 0.0)), cara)
                datos.append((i, nombre, x, trib, "toda la longitud", c1, c2))
        dos_casos = any(abs(c1 - c2) > 1e-9 for *_, c1, c2 in datos)
        tmax = max((d_[3] for d_ in datos), default=0.0)
        for i, nombre, x, trib, tramo, c1, c2 in datos:
            for k, cpe in enumerate((c1, c2) if dos_casos else (c1,), 1):
                filas.append([f"L{i}", nombre, f"{x:.2f}", f"{trib:.3f}", tramo,
                              (f"caso {k}" if dos_casos else "—"), round(cpe, 3), round(ka, 3)] +
                             [self._pw(cpe * ka * qh - c * qh, trib) for c in cpis] +
                             ["orilla: ½ ancho tributario" if trib < 0.75 * tmax else "intermedio"])
        return Tabla(
            titulo=f"Cargas en largueros de cubierta – {DIRECCIONES[th][1]}",
            columnas=["Larguero", "Cara", "x m", "Ancho trib. m", "Tramo", "Caso techo", "Cpe", "KA"] +
                     self._cols_cpi(cpis, lineal=True) + ["Ubicación"],
            filas=filas, grupo="Largueros de cubierta",
            nota=(f"Separación de largueros s = {self.sep_largueros:g} m sobre la pendiente; w = pz × ancho tributario "
                  f"(perpendicular a la cubierta, positiva hacia la superficie). KA con A = {A:g} m² "
                  "(A trib. de largueros o s × separación de marcos). "
                  + ("Vigas perimetrales principales: los largueros del alero se apoyan sobre ellas; la viga perimetral "
                     "no recibe viento directo, recibe las reacciones de los largueros. " if self.vigas_perimetrales ==
                     "principales" else "")
                  + "KL = Kra = 1; para los largueros dentro de las "
                  "franjas de borde (a0) revise también la tabla de elementos secundarios con KL. "
                  + ("Techo a cuatro aguas: se muestran los faldones principales." if self.techo == "cuatro_aguas"
                     else "")))

    # ------------------------------------------------------------ cálculo
    def calcular(self) -> Resultado:
        s = self.sitio
        r = Resultado(caso="edificio", titulo=f"{self.titulo} – {TECHOS[self.techo]}")
        r.datos = [
            ("Claro (perpendicular a la cumbrera)", f"{self.ancho:.2f} m", ""),
            ("Largo (paralelo a la cumbrera)", f"{self.largo:.2f} m", ""),
            ("Altura de muros (alero)", f"{self.h_alero:.2f} m", ""),
            ("Altura de cumbrera", f"{self.h_cumbrera:.2f} m", ""),
            ("Inclinación del techo γ", f"{self.gamma:.2f}°", ""),
            ("Altura de referencia h̄", f"{self.hbar:.2f} m", "Fig 3.2"),
            ("Parapeto hp", f"{self.hp:.2f} m", "Tabla 3.7"),
        ]
        r.pasos = s.pasos(self.hbar)
        lam = self.h_cumbrera / min(self.ancho, self.largo)
        r.pasos.append((f"Relación de esbeltez λ = H/D = {self.h_cumbrera:.2f}/{min(self.ancho, self.largo):.2f} = "
                        f"{lam:.2f} {'≤' if lam <= 5 else '>'} 5", "Inciso 3.1"))
        if lam > 5:
            r.advertencias.append("λ > 5: la estructura es Tipo 2; use el análisis dinámico (inciso 4).")
        if self.h_cumbrera > 15 and self.hbar > 0:
            r.advertencias.append("Verifique que el periodo fundamental sea ≤ 1 s para usar el análisis estático.")
        if self.muros_columnas:
            for nombre, lista in (("muros longitudinales", self.ejes_col_largo), ("testeros", self.ejes_col_testero)):
                if lista and len(lista) == 1:
                    r.advertencias.append(f"Posiciones de ejes en {nombre}: sólo se capturó un valor ({lista[0]:g}); "
                                          "se tomó como ancho de crujía. Para posiciones escribe todas, p. ej. 0, 10, 20.")
            if not self.ejes_col_largo and not self.sep_marcos and not self.n_col_largo and not self.crujias_y:
                r.advertencias.append("Muros longitudinales: no se capturó el número de crujías, su ancho ni las "
                                      "posiciones de los ejes; se supusieron crujías de 7.5 m.")
            if not self.ejes_col_testero and not self.sep_col_testero and not self.n_col_testero and not self.crujias_x:
                r.advertencias.append("Testeros: no se capturó el número de crujías, su ancho ni las posiciones de los "
                                      "ejes; se supusieron crujías de 6 m.")
        if self.muros_columnas:
            ey, ex = self.ejes_y(), self.ejes_x()
            r.datos.append(("Crujías en Y (muros longitudinales)", f"{len(ey) - 1} crujías, {len(ey)} ejes de columnas en "
                            "y = " + ", ".join(f"{p:g}" for p, _, _ in ey) + " m", "x = 0 y x = claro"))
            r.datos.append(("Crujías en X (testeros)", f"{len(ex) - 1} crujías, {len(ex)} ejes de columnas en x = " +
                            ", ".join(f"{p:g}" for p, _, _ in ex) + " m", "y = 0 y y = largo"))
        if self.muros_con_vecino():
            r.datos.append(("Muros con vecino (sin viento)", ", ".join(MUROS[m] for m in self.muros_con_vecino()),
                            "Cpe = 0, sólo Cpi"))
            r.advertencias.append("Muros con vecino: " + ", ".join(MUROS[m] for m in self.muros_con_vecino()) +
                                  ". Se tomó Cpe = 0 en esos muros (sólo actúa la presión interior). El manual no "
                                  "reduce el viento por construcciones vecinas: úselo sólo si el vecino está pegado y "
                                  "es permanente; si puede demolerse, deje el muro con viento.")
            if len(self.muros_con_vecino()) == 4:
                r.advertencias.append("Los cuatro muros tienen vecino: sólo la cubierta recibe viento.")
        if self.muros_largueros:
            sv = self.sep_vertical_largueros()
            nv = LM.niveles(self.h_alero, sv)
            r.datos.append(("Largueros de muro", f"{len(nv)} hasta el alero, separación {sv:.3f} m, z = " +
                            ", ".join(f"{z:.2f}" for z, _, _ in nv) + " m", "más los del testero bajo la cubierta"))
            if not self.n_largueros_muro and not self.sep_largueros_muro:
                r.advertencias.append("Largueros de muro: no se capturó su número ni su separación; se supuso 1.5 m.")
        r.qz_ref = self.qh()
        r.pasos.append((f"qz(h̄ = {self.hbar:.2f} m) = {P(self.qh())}", "Ec. 3.1"))
        dib = {"tipo": "edificio", "ancho": self.ancho, "largo": self.largo, "ha": self.h_alero,
               "hc": self.h_cumbrera, "techo": self.techo, "lado_alto": self.lado_alto, "dirs": {},
               "sep_marcos": self.sep_marcos, "sep_col_testero": self.sep_col_testero, "hp": self.hp,
               "sep_largueros": self.sep_largueros, "carga_cubierta": self.carga_cubierta, "cubierta_lineal": self.cubierta_lineal,
               "carga_muros": "columnas" if self.muros_columnas else "presion",
               "muros_lineal": self.carga_muros != "presion", "vigas_perimetrales": self.vigas_perimetrales,
               "largueros_muro": {"sep": self.sep_vertical_largueros()} if self.muros_largueros else None, "ejes_y": [p for p, _, _ in self.ejes_y()],
               "ejes_x": [p for p, _, _ in self.ejes_x()],
               "trib_y": [b - a for _, a, b in self.ejes_y()], "trib_x": [b - a for _, a, b in self.ejes_x()],
               "col_d": self.col_d, "col_bf": self.col_bf,
               "abertura": ({"muro": self.abertura.muro, "posicion": self.abertura.posicion, "r": self.abertura.r,
                             "ancho": self.abertura.ancho, "alto": self.abertura.alto} if self.abertura else None),
               "estructura": {"tipo_marco": self.tipo_marco, "peralte_apoyo": self.peralte_apoyo,
                              "diagonales": self.diagonales, "montantes_en_largueros": self.montantes_en_largueros,
                              "columna_central": self.columna_central, "claro_col_central": self.claro_col_central,
                              "tensores": self.tensores, "tornapuntas": self.tornapuntas, "zapatas": self.zapatas,
                              "piso": self.piso, "altura_block": self.altura_block,
                              "aberturas": list(self.aberturas or []), "perfiles": dict(self.perfiles or {}),
                              "sep_largueros_muro": self.sep_vertical_largueros()}}
        for th in self.direcciones:
            cpis = self.cpi(th)
            r.pasos.append((f"{DIRECCIONES[th][1]}: {self.descripcion_cpi(th)} → Cpi = " +
                            ", ".join(f"{c:+.2f}" for c in cpis), "Inciso 3.5.1.2"))
            r.tablas.append(self._tabla_principal(th))
            if self.sep_marcos > 0 or self.n_col_largo >= 2 or self.crujias_y or \
                    (self.ejes_col_largo and len(self.ejes_col_largo) >= 2):
                r.tablas.append(self._tabla_marcos(th))
            if (self.sep_col_testero > 0 or self.n_col_testero >= 2 or self.crujias_x or
                    (self.ejes_col_testero and len(self.ejes_col_testero) >= 2)) and th in (0, 180):
                r.tablas.append(self._tabla_testeros(th))
            if self.A_sec_muro > 0 or self.A_sec_techo > 0:
                r.tablas.append(self._tabla_local(th, "secundario"))
            if self.cubierta_lineal and self.sep_largueros > 0:
                r.tablas.append(self._tabla_largueros(th))
            if self.muros_columnas:
                r.tablas.append(self._tabla_columnas(th))
            if self.muros_largueros:
                r.tablas.append(self._tabla_largueros_muro(th))
            if self.A_recub > 0:
                r.tablas.append(self._tabla_local(th, "recubrimiento"))
            dos_casos = any(abs(c1 - c2) > 1e-9 for _, _, _, c1, c2 in self._zonas_techo(th))
            casos = (1, 2) if dos_casos else (1,)
            for k in casos:
                for j, c in enumerate(cpis, 1):
                    r.patrones.append(PatronCarga(
                        nombre=f"W{th}_T{k}_I{j}",
                        descripcion=f"{DIRECCIONES[th][1]}; techo caso {k}; Cpi = {c:+.2f}",
                        direccion=DIRECCIONES[th][0],
                        presion=self.presion_principal(th, k, c),
                        presion_largueros=self.presion_principal(th, k, c, self.A_sec_muro, self.A_area_larguero()),
                        presion_columnas=self.presion_principal(th, k, c, self.A_columna_tipica(), self.A_ppal_techo)))
            # datos de diagrama (primer Cpi)
            c0 = cpis[0]
            qh = self.qh()
            b, d = self.dims(th)
            dib["dirs"][th] = {
                "MB": (0.8 * self.sitio.qz(self.h_alero) if self.expuesto(self.muro_rol(th, "MB")[0]) else 0.0) - c0 * qh,
                "MS": (self.cpe_sotavento(th) if self.expuesto(self.muro_rol(th, "MS")[0]) else 0.0) * qh - c0 * qh,
                "ML": [(a, bb, cpe * C.KA(self.A_ppal_muro) * qh - c0 * qh) for a, bb, cpe in C.tramos_lateral(d, self.hbar)],
                "techo": [(n, a, bb, c1 * C.KA(self.A_ppal_techo) * qh - c0 * qh, c2 * C.KA(self.A_ppal_techo) * qh - c0 * qh)
                          for n, a, bb, c1, c2 in self._zonas_techo(th)],
                "d": d, "b": b, "cpi": c0,
            }
        r.dibujo = dib
        return r
