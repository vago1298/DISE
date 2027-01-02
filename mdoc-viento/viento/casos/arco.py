"""Construcciones cerradas con cubierta de arco circular (inciso 3.5.4, Tabla 3.11).

Coordenadas: x a lo largo del claro d (0…d), y a lo largo de la cumbrera (0…b), z vertical.
θ = 0° viento normal a la cumbrera (+x); 90° paralelo a la cumbrera (+y).
"""
import math
from dataclasses import dataclass, field
from typing import Dict, List, Optional

from .. import coeficientes as C
from .. import tablas
from ..resultado import Resultado, Tabla, PatronCarga
from ..util import interp, ejes, promedio_por_tramos
from .. import largueros_muro as LM
from ..unidades import P, W, UP, UW
from ..velocidad import Sitio

DIRS = {0: ((1.0, 0.0, 0.0), "θ = 0°: viento normal a la cumbrera"),
        180: ((-1.0, 0.0, 0.0), "θ = 180°: viento normal a la cumbrera"),
        90: ((0.0, 1.0, 0.0), "θ = 90°: viento paralelo a la cumbrera"),
        270: ((0.0, -1.0, 0.0), "θ = 270°: viento paralelo a la cumbrera")}


def cpe_tabla_3_11(rc_d, h_rc):
    """Tabla 3.11: devuelve {'B': (c1, c2), 'C': (c1,), 'S': (c1, c2)} sin el factor (b/d)^0.25."""
    h_rc = min(h_rc, 2.0)
    claves = sorted(tablas.TABLA_3_11)
    rc_d = min(max(rc_d, claves[0]), claves[-1])

    def val(zona):
        return interp(rc_d, [(k, tablas.TABLA_3_11[k][zona][0] + tablas.TABLA_3_11[k][zona][1] * h_rc) for k in claves])
    return {"B": (val("B"), 0.0), "C": (val("C"),), "S": (val("S"), 0.0)}


@dataclass
class NaveArco:
    sitio: Sitio
    d: float                    # claro del arco, m
    b: float                    # longitud de la nave (paralela a la cumbrera), m
    h: float                    # altura de muros hasta el arranque del arco, m
    rc: float                   # flecha del arco (altura de la cumbrera sobre el arranque), m
    direcciones: List[int] = field(default_factory=lambda: [0, 90, 180, 270])
    cpi_manual: Dict[int, List[float]] = None
    cpi_caso: str = "4"
    linternilla: bool = False   # nota 7 de la Tabla 3.11
    A_ppal_muro: float = 0.0
    A_ppal_techo: float = 0.0
    A_recub: float = 1.0
    # cubierta: presión de área o carga lineal en largueros; muros: presión de área o carga en columnas
    carga_cubierta: str = "presion"     # 'presion' | 'largueros'
    sep_largueros: float = 1.5           # separación de largueros medida sobre el arco, m
    A_larguero: float = 0.0              # área tributaria de un larguero para KA (0 = separación × separación de arcos)
    vigas_perimetrales: str = "marco"    # 'marco' | 'principales' (vigas principales en el perímetro y largueros encima)
    carga_muros: str = "presion"         # 'presion' | 'columnas' | 'largueros' | 'columnas_largueros'
    n_largueros_muro: int = 0            # largueros de muro entre la base y el arranque h (0 = usar la separación)
    sep_largueros_muro: float = 1.5      # separación vertical de largueros de muro, m
    sep_arcos: float = 6.0               # separación de arcos (= columnas de los muros longitudinales), m
    sep_col_testero: float = 4.0         # separación de columnas en los testeros, m
    n_col_largo: int = 0                 # número de columnas en cada muro longitudinal (eje y), con esquinas
    n_col_testero: int = 0               # número de columnas en cada testero (eje x), con esquinas
    crujias_y: int = 0                   # número de crujías a lo largo de Y (entre marcos); columnas = crujías + 1
    crujias_x: int = 0                   # número de crujías en los testeros, a lo largo de X
    ejes_col_largo: List[float] = None
    ejes_col_testero: List[float] = None
    col_d: float = 0.0
    col_bf: float = 0.0
    # muros que reciben viento (los demás tienen vecinos pegados: Cpe exterior = 0, sólo actúa Cpi)
    muros_viento: List[str] = field(default_factory=lambda: ["x0", "x1", "y0", "y1"])
    titulo: str = "Nave con cubierta de arco circular"

    @property
    def hbar(self):
        return self.h + self.rc / 2.0          # Fig 3.11

    @property
    def gamma_secante(self):
        return math.degrees(math.atan(self.rc / (self.d / 2.0)))

    @property
    def factor_bd(self):
        return max(1.0, (self.b / self.d) ** 0.25)

    def radio(self):
        return ((self.d / 2) ** 2 + self.rc ** 2) / (2 * self.rc)

    def z_arco(self, x):
        R = self.radio()
        zc = self.h + self.rc - R
        return zc + math.sqrt(max(R * R - (x - self.d / 2) ** 2, 0.0))

    def cpi(self, th):
        if self.cpi_manual and th in self.cpi_manual:
            return list(self.cpi_manual[th])
        return C.cpi_permeables(self.cpi_caso)

    def dims(self, th):
        return (self.b, self.d) if th in (0, 180) else (self.d, self.b)

    def zonas_techo(self, th):
        """[(zona, u0, u1, (cpe casos))] con el factor (b/d)^0.25 incluido."""
        bb, dd = self.dims(th)
        if th in (90, 270) or self.rc / self.d < 0.09:
            hd = self.hbar / dd
            return [("Cubierta Tabla 3.4(b)", a, c, (c1, c2))
                    for a, c, c1, c2 in C.tramos_cubierta_horizontal(dd, self.hbar, hd)]
        t = cpe_tabla_3_11(self.rc / self.d, self.hbar / self.rc)
        f = self.factor_bd
        cc = t["C"][0] + (0.3 if self.linternilla else 0.0)
        return [("Barlovento (B)", 0.0, self.d / 4, tuple(v * f for v in t["B"])),
                ("Central (C)", self.d / 4, 3 * self.d / 4, (cc * f,)),
                ("Sotavento (S)", 3 * self.d / 4, self.d, tuple(v * f for v in t["S"]))]

    def cpe_sotavento(self, th):
        bb, dd = self.dims(th)
        return C.cpe_sotavento(th in (0, 180), dd / bb, self.gamma_secante, "arco")

    NOMBRES_MUROS = {"x0": "Muro x = 0", "x1": "Muro x = d", "y0": "Testero y = 0", "y1": "Testero y = b"}

    @staticmethod
    def muro_de(n):
        if abs(n[0]) >= abs(n[1]):
            return "x0" if n[0] < 0 else "x1"
        return "y0" if n[1] < 0 else "y1"

    def expuesto(self, muro):
        return self.muros_viento is None or muro in self.muros_viento

    def muros_con_vecino(self):
        return [m for m in ("x0", "x1", "y0", "y1") if not self.expuesto(m)]

    def _u(self, th, p):
        return {0: p[0], 180: self.d - p[0], 90: p[1], 270: self.b - p[1]}[th]

    def presion_principal(self, th, caso, cpi, A_muro=None, A_techo=None):
        w = DIRS[th][0]
        q = self.sitio.qz(self.hbar)
        ka_m = C.KA(self.A_ppal_muro if A_muro is None else A_muro)
        ka_t = C.KA(self.A_ppal_techo if A_techo is None else A_techo)
        zonas = self.zonas_techo(th)
        cms = self.cpe_sotavento(th)

        def presion(p, n):
            u = self._u(th, p)
            nh = math.hypot(n[0], n[1]) or 1.0
            s = (n[0] * w[0] + n[1] * w[1]) / nh
            if n[2] < -0.35:
                return None
            es_testero = abs(n[1]) > 0.9 and abs(n[2]) < 0.2
            es_techo = (not es_testero) and (n[2] > 0.35 or p[2] > self.h + 1e-3)
            if es_techo:
                for _, a, bb, cs in zonas:
                    if a - 1e-9 <= u <= bb + 1e-9:
                        c = cs[min(caso, len(cs)) - 1]
                        return c * ka_t * q - cpi * q
                return None
            if not self.expuesto(self.muro_de(n)):
                return -cpi * q                  # muro con vecino: sólo presión interior
            if s < -0.5:
                return 0.8 * self.sitio.qz(max(p[2], 0.0)) - cpi * q
            if s > 0.5:
                return cms * q - cpi * q
            return C.cpe_lateral(u, self.hbar) * ka_m * q - cpi * q
        return presion

    # ------------------------------------------------------------ largueros y columnas
    def _cols(self, cpis):
        return [f"pz Cpi={c:+.2f} {UP} → w {UW}" for c in cpis]

    @staticmethod
    def _pw(p, bt):
        return f"{P(p)} → {W(p * bt)}"

    def A_area_larguero(self):
        if self.A_larguero > 0:
            return self.A_larguero
        return self.sep_largueros * self.sep_arcos if self.sep_arcos > 0 else 0.0

    def ejes_y(self):
        return ejes(self.b, self.sep_arcos or 6.0, self.ejes_col_largo, self.crujias_y + 1 if self.crujias_y else self.n_col_largo)

    def ejes_x(self):
        return ejes(self.d, self.sep_col_testero or 4.0, self.ejes_col_testero, self.crujias_x + 1 if self.crujias_x else self.n_col_testero)

    def A_columna_tipica(self):
        ys = self.ejes_y()
        if not ys or self.h <= 0:
            return 0.0
        anchos = sorted(b - a for _, a, b in ys)
        return anchos[len(anchos) // 2] * self.h

    def largueros(self):
        """[(x, z, normal, ancho tributario sobre el arco)] repartidos a separación ≤ s sobre el arco."""
        R = self.radio()
        zc = self.h + self.rc - R
        phi = math.asin(min(1.0, (self.d / 2) / R))
        S = 2 * R * phi
        m = max(1, int(math.ceil(S / self.sep_largueros - 1e-9)))
        out = []
        for i in range(m + 1):
            a = -phi + 2 * phi * i / m
            out.append((self.d / 2 + R * math.sin(a), zc + R * math.cos(a), (math.sin(a), 0.0, math.cos(a)),
                        S / m * (0.5 if i in (0, m) else 1.0)))
        return out

    def _tabla_largueros(self, th):
        q = self.sitio.qz(self.hbar)
        cpis = self.cpi(th)
        A = self.A_area_larguero()
        ka = C.KA(A)
        zonas = self.zonas_techo(th)
        filas = []
        tmax = max((t_ for *_, t_ in self.largueros()), default=0.0)
        for i, (x, z, n, trib) in enumerate(self.largueros(), 1):
            if th in (90, 270):
                piezas = [(nombre, (f"y = {a:.2f} – {c_:.2f} m" if th == 90 else
                                    f"y = {self.b - c_:.2f} – {self.b - a:.2f} m"), cs) for nombre, a, c_, cs in zonas]
            else:
                u = x if th == 0 else self.d - x
                piezas = [(nombre, "toda la longitud", cs) for nombre, a, c_, cs in zonas
                          if a - 1e-9 <= u <= c_ + 1e-9][:1]
            for nombre, tramo, cs in piezas:
                for k, cpe in enumerate(cs, 1):
                    filas.append([f"L{i}", f"{x:.2f}", f"{z:.2f}", f"{trib:.3f}", nombre.replace("Cubierta ", ""), tramo,
                                  f"caso {k}" if len(cs) > 1 else "—", round(cpe, 3), round(ka, 3)] +
                                 [self._pw(cpe * ka * q - c * q, trib) for c in cpis] +
                                 ["orilla: ½ ancho tributario" if trib < 0.75 * tmax else "intermedio"])
        return Tabla(f"Cargas en largueros de cubierta – {DIRS[th][1]}",
                     ["Larguero", "x m", "z m", "Ancho trib. m", "Zona", "Tramo", "Caso", "Cpe", "KA"] + self._cols(cpis) + ["Ubicación"],
                     filas, grupo="Largueros de cubierta",
                     nota=(f"Largueros a separación ≤ {self.sep_largueros:g} m medida sobre el arco; w = pz × ancho "
                           f"tributario, perpendicular a la cubierta. Cpe de la Tabla 3.11 con (b/d)^0.25 = "
                           f"{self.factor_bd:.3f}; KA con A = {A:g} m². Zonas B, C y S de la Fig 3.11."))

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
        return LM.separacion(self.h if self.h > 0 else self.h + self.rc, self.n_largueros_muro, self.sep_largueros_muro)

    def _tabla_largueros_muro(self, th):
        def tipico(e, defecto):
            pos = [p for p, _, _ in e]
            anchos = sorted(b - a for a, b in zip(pos, pos[1:]))
            return anchos[len(anchos) // 2] if anchos else defecto
        zf = lambda x: self.z_arco(min(max(x, 1e-6), self.d - 1e-6))
        span_y, span_x = tipico(self.ejes_y(), self.b), tipico(self.ejes_x(), self.d)
        vec = lambda m: None if self.expuesto(m) else (0.0, self.sitio.qz(self.hbar), "con vecino, sin viento")
        muros = []
        if self.h > 0:
            muros += [("A", "Muro x = 0", (-1.0, 0.0, 0.0), self.b, lambda y: self.h, span_y, "y", vec("x0")),
                      ("B", "Muro x = d", (1.0, 0.0, 0.0), self.b, lambda y: self.h, span_y, "y", vec("x1"))]
        muros += [("T", "Testero y = 0", (0.0, -1.0, 0.0), self.d, zf, span_x, "x", vec("y0")),
                  ("U", "Testero y = b", (0.0, 1.0, 0.0), self.d, zf, span_x, "x", vec("y1"))]
        bb, dd = self.dims(th)
        return LM.tabla(th, DIRS[th][1], muros, self.cpi(th), self.sitio.qz(self.hbar), self.sitio.qz,
                        self.cpe_sotavento(th), dd, self.hbar, self.sep_vertical_largueros(), 0.0, DIRS[th][0],
                        a_0=C.a0(bb, dd, self.hbar), H_D=self.hbar / min(self.d, self.b))

    def columnas(self):
        out = []
        if self.h > 0:
            for muro, nx in (("Muro x = 0", -1.0), ("Muro x = d", 1.0)):
                for i, (y, y0, y1) in enumerate(self.ejes_y(), 1):
                    out.append((f"{'A' if nx < 0 else 'B'}{i}", muro, (nx, 0.0, 0.0), y, (y0, y1), self.h))
        for muro, ny in (("Testero y = 0", -1.0), ("Testero y = b", 1.0)):
            for i, (x, x0, x1) in enumerate(self.ejes_x(), 1):
                zt = self.z_arco(min(max(x, 1e-6), self.d - 1e-6))
                if zt > 0.05:
                    out.append((f"{'T' if ny < 0 else 'U'}{i}", muro, (0.0, ny, 0.0), x, (x0, x1), zt))
        return out

    def _tabla_columnas(self, th):
        s = self.sitio
        q = s.qz(self.hbar)
        cpis = self.cpi(th)
        w = DIRS[th][0]
        bb, dd = self.dims(th)
        cms = self.cpe_sotavento(th)
        filas = []
        for cid, muro, n, pos, (a0, a1), h in self.columnas():
            bt = a1 - a0
            if n[0]:
                A = bt * h
            else:
                k = 20
                pts = [a0 + (a1 - a0) * j / k for j in range(k + 1)]
                zf = lambda x: self.z_arco(min(max(x, 1e-6), self.d - 1e-6))
                A = sum((zf(pts[j]) + zf(pts[j + 1])) / 2 * (pts[j + 1] - pts[j]) for j in range(k))
            sp = n[0] * w[0] + n[1] * w[1]
            if not self.expuesto(self.muro_de(n)):
                cpe, ka, sup, zona = 0.0, 1.0, "con vecino, sin viento", "sólo Cpi"
                vals = [-c * q for c in cpis]
            elif sp < -0.5:
                cpe, ka, sup, zona = 0.8, 1.0, "barlovento", f"z = {h:.2f} m (máx.)" if h > 10 else "z ≤ 10 m"
                vals = [0.8 * s.qz(h) - c * q for c in cpis]
            elif sp > 0.5:
                cpe, ka, sup, zona = cms, 1.0, "sotavento", "toda la altura"
                vals = [cms * q - c * q for c in cpis]
            else:
                L = self.b if n[0] else self.d
                if n[0]:
                    u0, u1 = (a0, a1) if th == 90 else (L - a1, L - a0)
                else:
                    u0, u1 = (a0, a1) if th == 0 else (L - a1, L - a0)
                cpe = promedio_por_tramos(u0, u1, C.tramos_lateral(dd, self.hbar))
                ka, sup, zona = C.KA(A), "lateral", f"{u0:.2f} – {u1:.2f} m desde barlovento"
                vals = [cpe * ka * q - c * q for c in cpis]
            filas.append([cid, muro, f"{pos:.2f}", f"{h:.2f}", f"{bt:.2f}", f"{A:.2f}", sup, zona, round(cpe, 3),
                          round(ka, 3)] + [self._pw(v, bt) for v in vals] +
                         ["orilla: ½ ancho tributario" if min(abs(pos - a0), abs(pos - a1)) < 1e-6 else "intermedia"])
        return Tabla(f"Cargas en columnas de muros – {DIRS[th][1]}",
                     ["Columna", "Muro", "Posición m", "Altura m", "Ancho trib. m", "A trib. m²", "Superficie", "Zona",
                      "Cpe", "KA"] + self._cols(cpis) + ["Ubicación"], filas, grupo="Columnas de muros",
                     nota=("w = pz × ancho tributario, perpendicular al muro. Columnas A y B en los muros longitudinales "
                           "(sólo si h > 0), T y U en los testeros (altura hasta el arco). Barlovento: pz en la parte "
                           "superior; muros laterales con Cpe ponderado y KA del área tributaria de cada columna."))

    def calcular(self):
        s = self.sitio
        r = Resultado(caso="arco", titulo=self.titulo)
        q = s.qz(self.hbar)
        r.qz_ref = q
        r.datos = [("Claro d", f"{self.d:.2f} m", ""), ("Longitud b", f"{self.b:.2f} m", ""),
                   ("Altura de muros h", f"{self.h:.2f} m", ""), ("Flecha rc", f"{self.rc:.2f} m", ""),
                   ("h̄ = h + rc/2", f"{self.hbar:.2f} m", "Fig 3.11"),
                   ("rc/d", f"{self.rc / self.d:.3f}", "Tabla 3.11"),
                   ("h̄/rc", f"{self.hbar / self.rc:.3f}", "Tabla 3.11, nota 4"),
                   ("Factor (b/d)^0.25", f"{self.factor_bd:.3f}", "Inciso 3.5.4"),
                   ("γ de la secante (para muros)", f"{self.gamma_secante:.2f}°", "Inciso 3.5.4")]
        r.pasos = s.pasos(self.hbar)
        if self.muros_con_vecino():
            txt = ", ".join(self.NOMBRES_MUROS[m] for m in self.muros_con_vecino())
            r.datos.append(("Muros con vecino (sin viento)", txt, "Cpe = 0, sólo Cpi"))
            r.advertencias.append(f"Muros con vecino: {txt}. Se tomó Cpe = 0 en esos muros (sólo actúa la presión "
                                  "interior) en columnas, largueros de muro y exportación. El manual no reduce el viento "
                                  "por construcciones vecinas: úselo sólo si el vecino está pegado y es permanente.")
        if self.muros_largueros:
            sv = self.sep_vertical_largueros()
            r.datos.append(("Largueros de muro", f"separación vertical {sv:.3f} m (z = {sv:.2f}, {2 * sv:.2f}, …)",
                            "muros hasta h y testeros hasta el arco"))
        if self.rc / self.d < 0.09:
            r.advertencias.append("rc/d < 0.09: se usa la Tabla 3.4(b) (nota 5 de la Tabla 3.11).")
        if self.rc / self.d > 0.5:
            r.advertencias.append("rc/d > 0.5 está fuera de la Tabla 3.11; se usó rc/d = 0.5.")
        ka_m, ka_t = C.KA(self.A_ppal_muro), C.KA(self.A_ppal_techo)
        dib = {"tipo": "arco", "d": self.d, "b": self.b, "h": self.h, "rc": self.rc, "dirs": {},
               "carga_cubierta": self.carga_cubierta, "cubierta_lineal": self.cubierta_lineal, "sep_largueros": self.sep_largueros,
               "carga_muros": "columnas" if self.muros_columnas else "presion",
               "muros_lineal": self.carga_muros != "presion", "vigas_perimetrales": self.vigas_perimetrales,
               "largueros_muro": {"sep": self.sep_vertical_largueros()} if self.muros_largueros else None, "ejes_y": [p for p, _, _ in self.ejes_y()],
               "ejes_x": [p for p, _, _ in self.ejes_x()], "trib_y": [b - a for _, a, b in self.ejes_y()],
               "trib_x": [b - a for _, a, b in self.ejes_x()], "col_d": self.col_d, "col_bf": self.col_bf}
        for th in self.direcciones:
            cpis = self.cpi(th)
            cols = [f"pz Cpi={c:+.2f} {UP}" for c in cpis]
            filas = []
            bb, dd = self.dims(th)
            filas.append(["Muro de barlovento", "toda la superficie", 0.80, 1.0, 1.0] +
                         [_t(0.8 * s.qz(self.h if self.h > 0 else self.hbar) - c * q) for c in cpis])
            cms = self.cpe_sotavento(th)
            filas.append(["Muro de sotavento", "toda la superficie", round(cms, 3), 1.0, 1.0] +
                         [_t(cms * q - c * q) for c in cpis])
            for a, c_, cpe in C.tramos_lateral(dd, self.hbar):
                filas.append(["Muros laterales", f"{a:.2f} – {c_:.2f} m", cpe, round(ka_m, 3), 1.0] +
                             [_t(cpe * ka_m * q - c * q) for c in cpis])
            for m in self.muros_con_vecino():
                filas.append([f"{self.NOMBRES_MUROS[m]} – con vecino, sin viento", "toda la superficie", 0.0, 1.0, 1.0] +
                             [_t(-c * q) for c in cpis])
            for nombre, a, c_, cs in self.zonas_techo(th):
                for k, cpe in enumerate(cs, 1):
                    filas.append([f"Cubierta {nombre}" + (f" caso {k}" if len(cs) > 1 else ""), f"{a:.2f} – {c_:.2f} m",
                                  round(cpe, 3), round(ka_t, 3), 1.0] + [_t(cpe * ka_t * q - c * q) for c in cpis])
            r.tablas.append(Tabla(f"Estructura principal – {DIRS[th][1]}",
                                  ["Superficie", "Zona", "Cpe", "KA", "KL"] + cols, filas,
                                  nota=(f"Cpe de cubierta incluye (b/d)^0.25 = {self.factor_bd:.3f}. qz(h̄) = {P(q)}. "
                                        "Muros según inciso 3.5.1.1 con γ de la secante del arco."),
                                  grupo="Estructura principal"))
            # recubrimientos (KL como techo plano, Kra = 1.5)
            if self.A_recub > 0:
                a_0 = C.a0(bb, dd, self.hbar)
                qr = s.qz_recubrimientos(self.hbar)
                ka = C.KA(self.A_recub)
                fr = []
                for nombre, a, c_, cs in self.zonas_techo(th):
                    for cpe in cs:
                        kls = [(1.0, "—")]
                        if cpe < 0 and a < 1e-9:
                            kls += [(1.5, "CBA1"), (2.0, "CBA2"), (3.0, "CBC1")]
                        for kl, ref in kls:
                            kl2 = C.limitar_KL(kl, cpe)
                            fr.append([f"Cubierta {nombre}", f"{a:.2f} – {c_:.2f} m", ref, round(cpe, 3), round(ka, 3),
                                       round(kl2, 2)] + [_t(cpe * ka * kl2 * 1.5 * qr - c * 1.5 * qr) for c in cpis])
                r.tablas.append(Tabla(f"Recubrimientos y anclajes – {DIRS[th][1]}",
                                      ["Superficie", "Zona", "Ref.", "Cpe", "KA", "KL"] + cols, fr,
                                      nota=(f"KL de la Tabla 3.6 considerando las áreas de afectación de un techo plano "
                                            f"(a0 = {a_0:.2f} m). Kra = 1.5."), grupo="Recubrimientos y anclajes"))
            for k in (1, 2):
                for j, c in enumerate(cpis, 1):
                    r.patrones.append(PatronCarga(f"W{th}_T{k}_I{j}", f"{DIRS[th][1]}; caso {k}; Cpi = {c:+.2f}",
                                                  DIRS[th][0], self.presion_principal(th, k, c),
                                                  presion_largueros=self.presion_principal(th, k, c, None,
                                                                                           self.A_area_larguero()),
                                                  presion_columnas=self.presion_principal(th, k, c,
                                                                                          self.A_columna_tipica())))
            if self.cubierta_lineal and self.sep_largueros > 0:
                r.tablas.append(self._tabla_largueros(th))
            if self.muros_columnas:
                r.tablas.append(self._tabla_columnas(th))
            if self.muros_largueros:
                r.tablas.append(self._tabla_largueros_muro(th))
            c0 = cpis[0]
            dib["dirs"][th] = {"techo": [(n, a, c_, cs[0] * ka_t * q - c0 * q, cs[-1] * ka_t * q - c0 * q)
                                         for n, a, c_, cs in self.zonas_techo(th)],
                               "MB": 0.8 * q - c0 * q, "MS": cms * q - c0 * q, "d": dd, "cpi": c0}
        r.dibujo = dib
        return r


def _t(p):
    return P(p)
