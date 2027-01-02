"""Otros casos del análisis estático (incisos 3.5.3 a 3.5.9).

* Techos a dos aguas en claros múltiples (Tabla 3.9)
* Techos dentados en sierra (Tabla 3.10)
* Techos aislados a un agua, a dos aguas e invertidos (Tablas 3.12 a 3.15)
* Techos en voladizo (Tabla 3.17)
* Letreros y muros aislados (Tablas 3.18)
* Silos y tanques cilíndricos (inciso 3.5.9, Tabla 3.19)
"""
import math
from dataclasses import dataclass, field
from typing import List

from .. import coeficientes as C
from .. import tablas
from ..resultado import Resultado, Tabla, PatronCarga
from ..util import interp, ejes
from .. import largueros_muro as LM
from ..unidades import P, F, W, UP, UF, UW
from ..velocidad import Sitio


def _t(p):
    return P(p)


def _cols(cpis):
    return [f"pz Cpi={c:+.2f} {UP}" for c in cpis]


def _largueros_muros(obj, muros, titulo_dir):
    """Largueros de los muros largos a y s (Cpe fijo de la Tabla 3.9 / 3.10)."""
    ys = ejes(obj.largo, obj.sep_columnas or 7.5, obj.ejes_col_largo, obj.crujias_y + 1 if obj.crujias_y else 0)
    pos = [p for p, _, _ in ys]
    anchos = sorted(b - a for a, b in zip(pos, pos[1:]))
    span = anchos[len(anchos) // 2] if anchos else obj.largo
    sv = LM.separacion(obj.h_alero, obj.n_largueros_muro, obj.sep_largueros_muro)
    m = [(pref, desc, (-1.0, 0.0, 0.0), obj.largo, lambda y: obj.h_alero, span, "y", (cpe, qq))
         for pref, desc, cpe, qq in muros]
    return LM.tabla(0, titulo_dir, m, obj.cpi, obj.sitio.qz(obj.hbar), obj.sitio.qz, 0.0, 1.0, obj.hbar, sv)


def _tabla_columnas_muros(obj, muros, titulo):
    """Carga lineal w = pz × ancho de crujía en las columnas de los muros largos (barlovento a y sotavento s).

    muros: [(prefijo, descripción, Cpe, qz para Cpe)]; la presión interior usa qz(h̄)."""
    q = obj.sitio.qz(obj.hbar)
    ys = ejes(obj.largo, obj.sep_columnas or 7.5, obj.ejes_col_largo, obj.crujias_y + 1 if obj.crujias_y else 0)
    filas = []
    for pref, desc, cpe, qq in muros:
        for i, (y, y0, y1) in enumerate(ys, 1):
            bt = y1 - y0
            filas.append([f"{pref}{i}", desc, f"{y:.2f}", f"{obj.h_alero:.2f}", f"{bt:.2f}", f"{bt * obj.h_alero:.2f}",
                          cpe] + [f"{P(cpe * qq - c * q)} → {W((cpe * qq - c * q) * bt)}" for c in obj.cpi] +
                         ["orilla: ½ ancho tributario" if min(abs(y - y0), abs(y - y1)) < 1e-6 else "intermedia"])
    return Tabla(titulo, ["Columna", "Muro", "Posición y m", "Altura m", "Ancho trib. m", "A trib. m²", "Cpe"]
                 + [f"pz Cpi={c:+.2f} {UP} → w {UW}" for c in obj.cpi] + ["Ubicación"], filas, grupo="Columnas de muros",
                 nota=(f"{len(ys) - 1} crujías, {len(ys)} columnas por muro. w = pz × ancho tributario, perpendicular "
                       "al muro y positiva hacia la superficie. Para θ = 180° se intercambian barlovento y sotavento. "
                       "Las columnas de los testeros se calculan como muros laterales del inciso 3.5.1 "
                       "(caso «Construcción cerrada»)."))


# ======================================================================= claros múltiples
@dataclass
class ClarosMultiples:
    sitio: Sitio
    n_claros: int
    claro: float            # d de cada claro, m
    largo: float            # b, m
    h_alero: float
    h_cumbrera: float
    cpi: List[float] = field(default_factory=lambda: [-0.2, 0.0])
    A_techo: float = 0.0
    carga_muros: str = "presion"     # 'presion' | 'columnas' | 'largueros' | 'columnas_largueros'
    n_largueros_muro: int = 0        # largueros de muro entre la base y el alero
    sep_largueros_muro: float = 1.5
    crujias_y: int = 0               # crujías a lo largo de la longitud b; columnas por muro = crujías + 1
    sep_columnas: float = 0.0        # ancho de crujía si no se da el número (0 = 7.5 m)
    ejes_col_largo: List[float] = None
    titulo: str = "Techos a dos aguas en claros múltiples"

    @property
    def gamma(self):
        return math.degrees(math.atan((self.h_cumbrera - self.h_alero) / (self.claro / 2)))

    @property
    def hbar(self):
        return (self.h_alero + self.h_cumbrera) / 2

    def coeficientes(self):
        g = self.gamma
        hd = self.hbar / self.claro
        if g >= 10:
            c = C.cpe_cubierta_barlovento(hd, g)
            gg = C.cpe_cubierta_sotavento(hd, g, self.largo / self.claro)
            g_ = (gg, gg)
            m = tablas.TABLA_3_9["m_ge10"]
        else:
            c = C.cpe_cubierta_horizontal(0.0, self.hbar, hd)
            g_ = C.cpe_cubierta_horizontal(self.claro * 0.75, self.hbar, hd)
            m = tablas.TABLA_3_9["m_lt10"]
        return [("a", "Muro de barlovento", (tablas.TABLA_3_9["a"],)),
                ("c", "Faldón de barlovento del primer claro (Tabla 3.4)", c),
                ("g", "Faldón de sotavento del primer claro (Tabla 3.4)", g_),
                ("m", "Faldones de los demás claros", m),
                ("s", "Muro de sotavento", (tablas.TABLA_3_9["s"],))]

    def calcular(self):
        s = self.sitio
        q = s.qz(self.hbar)
        ka = C.KA(self.A_techo)
        r = Resultado("claros_multiples", self.titulo, qz_ref=q)
        r.datos = [("Número de claros", str(self.n_claros), ""), ("Claro d", f"{self.claro:.2f} m", "Fig 3.9"),
                   ("Longitud b", f"{self.largo:.2f} m", ""), ("γ", f"{self.gamma:.2f}°", ""),
                   ("h̄", f"{self.hbar:.2f} m", "")]
        r.pasos = s.pasos(self.hbar)
        if self.gamma >= 60:
            r.advertencias.append("γ ≥ 60°: fuera del alcance del inciso 3.5.3.")
        filas = []
        for letra, desc, cs in self.coeficientes():
            for k, cpe in enumerate(sorted(set(round(x, 4) for x in cs)), 1):
                kk = 1.0 if letra in ("a", "s") else ka
                qq = s.qz(self.h_cumbrera) if letra == "a" else q
                filas.append([letra, desc, round(cpe, 3), round(kk, 3)] + [_t(cpe * kk * qq - c * q) for c in self.cpi])
        r.tablas.append(Tabla("Coeficientes y presiones – θ = 0° y 180° (normal a las cumbreras)",
                              ["Superficie", "Descripción", "Cpe", "KA"] + _cols(self.cpi), filas,
                              nota=("Para θ = 180° la posición de las letras se invierte en forma simétrica (Fig 3.9). "
                                    "Los muros laterales y la dirección paralela a las cumbreras se tratan como en el "
                                    "inciso 3.5.1. Las presiones usan qz(h̄) excepto en el muro de barlovento."),
                              grupo="Estructura principal"))
        ta, ts = tablas.TABLA_3_9["a"], tablas.TABLA_3_9["s"]
        muros_as = [("A", "Muro de barlovento (a)", ta, s.qz(self.h_cumbrera)), ("B", "Muro de sotavento (s)", ts, q)]
        if self.carga_muros in ("columnas", "columnas_largueros"):
            r.tablas.append(_tabla_columnas_muros(self, muros_as, "Cargas en columnas de muros – θ = 0° y 180°"))
        if self.carga_muros in ("largueros", "columnas_largueros"):
            r.tablas.append(_largueros_muros(self, muros_as, "θ = 0° y 180°"))
        zonas = {l: cs[0] * (1.0 if l in "as" else ka) * (s.qz(self.h_cumbrera) if l == "a" else q) - self.cpi[0] * q
                 for l, _, cs in self.coeficientes()}
        r.dibujo = {"tipo": "multiples", "n": self.n_claros, "d": self.claro, "ha": self.h_alero, "hc": self.h_cumbrera,
                    "largo": self.largo, "zonas": [(l, v) for l, v in zonas.items()],
                    "dirs": {0: {"zonas": zonas, "cpi": self.cpi[0]}, 180: {"zonas": zonas, "cpi": self.cpi[0]}}}
        return r


# ======================================================================= dientes de sierra
@dataclass
class DientesSierra:
    sitio: Sitio
    n_claros: int
    claro: float
    largo: float
    h_alero: float
    h_cumbrera: float
    cpi: List[float] = field(default_factory=lambda: [-0.2, 0.0])
    A_techo: float = 0.0
    carga_muros: str = "presion"     # 'presion' | 'columnas' | 'largueros' | 'columnas_largueros'
    n_largueros_muro: int = 0
    sep_largueros_muro: float = 1.5
    crujias_y: int = 0
    sep_columnas: float = 0.0
    ejes_col_largo: List[float] = None
    titulo: str = "Techos dentados en sierra"

    @property
    def hbar(self):
        return (self.h_alero + self.h_cumbrera) / 2

    def calcular(self):
        s = self.sitio
        q = s.qz(self.hbar)
        ka = C.KA(self.A_techo)
        r = Resultado("sierra", self.titulo, qz_ref=q)
        r.datos = [("Número de claros", str(self.n_claros), ""), ("Claro", f"{self.claro:.2f} m", ""),
                   ("h̄", f"{self.hbar:.2f} m", "")]
        r.pasos = s.pasos(self.hbar)
        if self.n_claros < 3:
            r.advertencias.append("La Tabla 3.10 supone al menos tres claros (primero, intermedios y último).")
        desc = {"a": "Muro de barlovento", "c": "Primer claro, cara c", "g": "Primer claro, cara g",
                "j": "Segundo claro, cara j", "m": "Claros intermedios, cara m", "n": "Claros intermedios, cara n",
                "x": "Último claro, cara x", "y": "Último claro, cara y", "s": "Muro de sotavento"}
        for th in (0, 180):
            filas = []
            for letra in "acgjmnxys":
                c1, c2 = tablas.TABLA_3_10[th][letra]
                for k, cpe in enumerate(sorted({c1, c2}), 1):
                    kk = 1.0 if letra in ("a", "s") else ka
                    filas.append([letra, desc[letra], cpe, round(kk, 3)] + [_t(cpe * kk * q - c * q) for c in self.cpi])
            r.tablas.append(Tabla(f"Coeficientes y presiones – θ = {th}°",
                                  ["Superficie", "Descripción", "Cpe", "KA"] + _cols(self.cpi), filas,
                                  nota="Ubicación de las letras según la Fig 3.10 del manual. Se revisan ambos casos.",
                                  grupo="Estructura principal"))
        for th in (0, 180):
            ta, ts = tablas.TABLA_3_10[th]["a"][0], tablas.TABLA_3_10[th]["s"][0]
            muros_as = [("A", f"Muro a ({'barlovento' if th == 0 else 'sotavento'})", ta, q),
                        ("B", f"Muro s ({'sotavento' if th == 0 else 'barlovento'})", ts, q)]
            if self.carga_muros in ("columnas", "columnas_largueros"):
                r.tablas.append(_tabla_columnas_muros(self, muros_as, f"Cargas en columnas de muros – θ = {th}°"))
            if self.carga_muros in ("largueros", "columnas_largueros"):
                r.tablas.append(_largueros_muros(self, muros_as, f"θ = {th}°"))
        r.dibujo = {"tipo": "sierra", "n": self.n_claros, "d": self.claro, "ha": self.h_alero, "hc": self.h_cumbrera,
                    "largo": self.largo,
                    "dirs": {th: {"zonas": {l: (tablas.TABLA_3_10[th][l][0] * (1.0 if l in "as" else ka) * q
                                                - self.cpi[0] * q) for l in "acgjmnxys"}, "cpi": self.cpi[0]}
                             for th in (0, 180)}}
        return r


# ======================================================================= techos aislados
def _interp_casos(gamma, tabla, estado):
    """Interpola por γ una tabla {γ: {'libre': [(Cpb,Cps)...], 'obstruido': [...]}}."""
    angs = sorted(tabla)
    g = min(max(gamma, angs[0]), angs[-1])
    for a0, a1 in zip(angs, angs[1:]):
        if a0 <= g <= a1:
            l0, l1 = tabla[a0][estado], tabla[a1][estado]
            n = max(len(l0), len(l1))
            out = []
            for k in range(n):
                p0, p1 = l0[min(k, len(l0) - 1)], l1[min(k, len(l1) - 1)]
                t = (g - a0) / (a1 - a0) if a1 > a0 else 0
                out.append((p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t))
            return out
    return list(tabla[angs[0]][estado])


@dataclass
class TechoAislado:
    sitio: Sitio
    tipo: str = "un_agua"           # 'un_agua' | 'dos_aguas' | 'invertido'
    gamma: float = 10.0
    h: float = 5.0                  # altura promedio del techo h̄, m
    d: float = 10.0                 # dimensión en la dirección del viento θ = 0°, m
    b: float = 20.0                 # dimensión perpendicular, m
    estado: str = "libre"           # 'libre' | 'obstruido' (≥ 75 % obstruido debajo)
    A_recub: float = 1.0
    carga_cubierta: str = "presion"  # 'presion' | 'largueros'
    sep_largueros: float = 1.5       # separación de largueros sobre la pendiente, m
    titulo: str = "Techo aislado"

    def coef(self, th):
        """Lista de casos [(Cpb, Cps)] o zonas 3.12(b) [(u0, u1, (c1, c2))]."""
        d = self.d if th in (0, 180) else self.b
        hd = self.h / d
        if th in (90, 270) or (hd < 0.25 and (self.tipo != "un_agua" or self.gamma <= 5)):
            g0 = tablas.TABLA_3_12A[0][0][self.estado]
            cpb = (g0[0][0], g0[-1][0])
            cps = (g0[0][1], g0[-1][1])
            mas = tablas.TABLA_3_12B_MAS_2H[self.estado]
            h = self.h
            return "zonas", [(0.0, min(h, d), cpb), (min(h, d), min(2 * h, d), cps), (min(2 * h, d), d, mas)]
        if self.tipo == "un_agua":
            return "mitades", _interp_casos(self.gamma, tablas.TABLA_3_12A[0 if th == 0 else 180], self.estado)
        tabla = tablas.TABLA_3_13 if self.tipo == "dos_aguas" else tablas.TABLA_3_14
        return "mitades", _interp_casos(self.gamma, tabla, self.estado)

    def calcular(self):
        s = self.sitio
        q = s.qz(self.h)
        r = Resultado("techo_aislado", f"{self.titulo} ({self.tipo.replace('_', ' ')}, {self.estado})", qz_ref=q)
        r.datos = [("Tipo", self.tipo.replace("_", " "), ""), ("γ", f"{self.gamma:.1f}°", ""),
                   ("h̄", f"{self.h:.2f} m", ""), ("d × b", f"{self.d:.2f} × {self.b:.2f} m", ""),
                   ("Condición debajo", self.estado, "Tabla 3.17 nota 4: obstruido ≥ 75 %")]
        r.pasos = s.pasos(self.h)
        r.pasos.append(("pn = Cpn·KA·KL·qz con KA = 1.0", "Ec. 3.7"))
        hd = self.h / self.d
        if not 0.05 <= hd <= 1.0:
            r.advertencias.append(f"h̄/d = {hd:.2f} fuera del intervalo 0.05–1.0 de las Tablas 3.12 a 3.14.")
        if self.tipo == "dos_aguas" and self.gamma < 15:
            r.advertencias.append("La Tabla 3.13 inicia en γ = 15°; se usaron los valores de 15°.")
        if self.tipo == "invertido" and self.gamma < 7.5:
            r.advertencias.append("La Tabla 3.14 inicia en γ = 7.5°; se usaron los valores de 7.5°.")
        dirs_dib = {}
        for th in (0, 90, 180, 270):
            modo, datos = self.coef(th)
            if modo == "mitades":
                dirs_dib[th] = {"modo": modo, "zonas": [(0.0, 0.5, datos[0][0] * q, datos[-1][0] * q),
                                                        (0.5, 1.0, datos[0][1] * q, datos[-1][1] * q)]}
            else:
                dd = self.d if th in (0, 180) else self.b
                dirs_dib[th] = {"modo": modo, "zonas": [(u0 / dd, u1 / dd, cs[0] * q, cs[-1] * q)
                                                        for u0, u1, cs in datos if u1 > u0]}
            filas = []
            if modo == "mitades":
                for k, (cb, cs) in enumerate(datos, 1):
                    filas.append([f"Caso {k}", "Mitad de barlovento", round(cb, 3), _t(cb * q)])
                    filas.append([f"Caso {k}", "Mitad de sotavento", round(cs, 3), _t(cs * q)])
                tit = f"θ = {th}°"
                nota = "Tabla 3.12(a)" if self.tipo == "un_agua" else ("Tabla 3.13" if self.tipo == "dos_aguas" else "Tabla 3.14")
            else:
                for u0, u1, cs in datos:
                    for k, c in enumerate(cs, 1):
                        filas.append([f"Caso {k}", f"{u0:.2f} – {u1:.2f} m desde barlovento", c, _t(c * q)])
                tit = f"θ = {th}°"
                nota = "Tabla 3.12(b): 0–1h̄ Cpb, 1h̄–2h̄ Cps de la Tabla 3.12(a) con γ = 0°; > 2h̄ valores propios."
            r.tablas.append(Tabla(f"Presión neta – {tit}", ["Caso", "Zona", "Cpn", f"pn {UP}"], filas,
                                  nota=nota + " pn positiva actúa hacia la superficie superior (hacia abajo).",
                                  grupo="Estructura principal"))
            w = {0: (1.0, 0.0, 0.0), 180: (-1.0, 0.0, 0.0), 90: (0.0, 1.0, 0.0), 270: (0.0, -1.0, 0.0)}[th]
            for k in range(len(datos) if modo == "mitades" else 2):
                r.patrones.append(PatronCarga(f"WA{th}_C{k + 1}", f"Techo aislado θ = {th}°, caso {k + 1}", w,
                                              presion=self._presion(th, modo, datos, k, q), normal_ref="arriba"))
            if self.carga_cubierta == "largueros" and self.sep_largueros > 0:
                r.tablas.append(self._tabla_largueros(th, modo, datos, q))
        # KL Tabla 3.15
        a1 = 0.2 * min(self.b, self.d)
        filas = [["Caso 1", f"< {a1:.2f} m del borde" + (" y de la cumbrera" if self.gamma >= 10 else ""),
                  f"≤ {a1 ** 2:.2f}", 1.5],
                 ["Caso 2", f"< {0.5 * a1:.2f} m del borde", f"≤ {0.25 * a1 ** 2:.2f}", 2.0]]
        if self.gamma < 10:
            filas.append(["Caso 3", f"< {0.5 * a1:.2f} m de la esquina de barlovento", f"≤ {0.25 * a1 ** 2:.2f}", 3.0])
        if self.tipo == "invertido":
            filas = filas[2:]
        r.tablas.append(Tabla("Factor de presión local KL para recubrimientos (Tabla 3.15)",
                              ["Caso", "Zona", "Área m²", "KL"], filas,
                              nota=f"a1 = 0.2 × menor dimensión en planta = {a1:.2f} m. Los casos 1 y 2 no aplican a techos invertidos.",
                              grupo="Recubrimientos y anclajes"))
        r.dibujo = {"tipo": "aislado", "techo": self.tipo, "gamma": self.gamma, "d": self.d, "b": self.b, "h": self.h,
                    "a1": a1, "estado": self.estado, "dirs": dirs_dib,
                    "carga_cubierta": self.carga_cubierta, "sep_largueros": self.sep_largueros}
        return r

    def largueros(self):
        """[(cara, x, ancho tributario sobre la pendiente)] (Fig 3.12: x = 0 en el borde de barlovento para θ = 0°)."""
        g = math.radians(self.gamma)
        caras = [("Faldón único", 0.0, self.d)] if self.tipo == "un_agua" else \
            [("Faldón x < d/2", 0.0, self.d / 2), ("Faldón x > d/2", self.d / 2, self.d)]
        out = []
        for nombre, x0, x1 in caras:
            Ls = (x1 - x0) / math.cos(g)
            m = max(1, int(math.ceil(Ls / self.sep_largueros - 1e-9)))
            for i in range(m + 1):
                out.append((nombre, x0 + (x1 - x0) * i / m, Ls / m * (0.5 if i in (0, m) else 1.0)))
        return out

    def _tabla_largueros(self, th, modo, datos, q):
        filas = []
        L = self.d if th in (0, 180) else self.b
        for i, (cara, x, trib) in enumerate(self.largueros(), 1):
            if th in (90, 270):
                piezas = []
                for u0, u1, cs in (datos if modo == "zonas" else []):
                    y0, y1 = (u0, u1) if th == 90 else (L - u1, L - u0)
                    piezas.append((f"y = {y0:.2f} – {y1:.2f} m", [c for c in cs]))
            else:
                u = x if th == 0 else self.d - x
                if modo == "mitades":
                    piezas = [("toda la longitud", [cb if u < L / 2 - 1e-9 else cs_ for cb, cs_ in datos])]
                else:
                    piezas = [("toda la longitud", list(cs)) for u0, u1, cs in datos if u0 - 1e-9 <= u <= u1 + 1e-9][:1]
            for tramo, cs in piezas:
                for k, c in enumerate(cs, 1):
                    filas.append([f"L{i}", cara, f"{x:.2f}", f"{trib:.3f}", tramo, f"caso {k}", round(c, 3),
                                  f"{P(c * q)} → {W(c * q * trib)}"])
        return Tabla(f"Cargas en largueros – θ = {th}°",
                     ["Larguero", "Cara", "x m", "Ancho trib. m", "Tramo", "Caso", "Cpn", f"pn {UP} → w {UW}"], filas,
                     grupo="Largueros de cubierta",
                     nota=(f"Separación de largueros ≤ {self.sep_largueros:g} m sobre la pendiente; w = pn × ancho "
                           "tributario. pn positiva hacia abajo (empuja la cara superior), negativa hacia arriba. "
                           "x medido desde el borde de barlovento para θ = 0° (Fig 3.12)."))

    def _presion(self, th, modo, datos, k, q):
        d, b = self.d, self.b
        L = d if th in (0, 180) else b

        def presion(p, n):
            # distancia desde el borde de barlovento en la dirección θ
            u = {0: p[0], 180: d - p[0], 90: p[1], 270: b - p[1]}[th]
            if modo == "mitades":
                cb, cs = datos[min(k, len(datos) - 1)]
                return (cb if u < L / 2 else cs) * q
            for u0, u1, cs in datos:
                if u0 - 1e-9 <= u <= u1 + 1e-9:
                    return cs[min(k, len(cs) - 1)] * q
            return None
        return presion


# ======================================================================= voladizos
@dataclass
class TechoVoladizo:
    sitio: Sitio
    h: float                 # altura h̄, m
    Lv: float                # longitud del voladizo, m
    b: float                 # ancho a lo largo del muro, m
    titulo: str = "Techo o toldo en voladizo"

    def calcular(self):
        s = self.sitio
        q = s.qz(self.h)
        r = Resultado("voladizo", self.titulo, qz_ref=q)
        r.datos = [("h̄", f"{self.h:.2f} m", ""), ("Lv", f"{self.Lv:.2f} m", "Fig 3.15"),
                   ("b", f"{self.b:.2f} m", ""), ("h̄/Lv", f"{self.h / self.Lv:.2f}", "Tabla 3.17")]
        r.pasos = s.pasos(self.h)
        clave = "<=1.4" if self.h / self.Lv <= 1.4 else ">1.4"
        filas = []
        for zona in ("interior", "extrema"):
            for k, (c1, c2) in enumerate(tablas.TABLA_3_17[zona][clave], 1):
                filas.append([zona.capitalize(), f"Caso {k}", c1, c2, _t(c1 * q), _t(c2 * q)])
        r.tablas.append(Tabla("Presión neta en el voladizo – θ = 0° (Tabla 3.17)",
                              ["Zona", "Caso", "Cpv1", "Cpv2", f"pv1 {UP}", f"pv2 {UP}"], filas,
                              nota=(f"pv1 en el borde libre y pv2 en el apoyo (Fig 3.15), variación lineal. Zonas extremas "
                                    f"de ancho Lv/3 = {self.Lv / 3:.2f} m en cada extremo. Para θ = 180° use la Tabla 3.12(a) "
                                    "y para θ = 90° la Tabla 3.12(b), condición obstruido y γ = 0°."),
                              grupo="Estructura principal"))
        for k in (0, 1):
            r.patrones.append(PatronCarga(f"WV0_C{k + 1}", f"Voladizo θ = 0° caso {k + 1}", (1.0, 0.0, 0.0),
                                          presion=self._presion(k, q, clave), normal_ref="arriba"))
        r.dibujo = {"tipo": "voladizo", "Lv": self.Lv, "h": self.h, "b": self.b,
                    "dirs": {0: {"casos": {zona: [(c1 * q, c2 * q) for c1, c2 in tablas.TABLA_3_17[zona][clave]]
                                           for zona in ("interior", "extrema")}}}}
        return r

    def _presion(self, k, q, clave):
        Lv, b = self.Lv, self.b

        def presion(p, n):
            # x: distancia desde el borde libre (0) hacia el apoyo (Lv); y a lo largo del muro
            x, y = p[0], p[1]
            zona = "extrema" if (y < Lv / 3 or y > b - Lv / 3) else "interior"
            c1, c2 = tablas.TABLA_3_17[zona][clave][k]
            t = min(max(x / Lv, 0.0), 1.0)
            return (c1 + (c2 - c1) * t) * q
        return presion


# ======================================================================= letreros
def cpn_letrero_0(b_h, h_H):
    """Tabla 3.18(a), θ = 0°."""
    if h_H < 0.2:
        return 1.40 + 0.30 * math.log10(b_h)
    if b_h > 5:
        return 1.70 - 0.50 * h_H
    b_h = max(b_h, 0.5)
    return 1.30 + 0.50 * (0.30 + math.log10(b_h)) * (0.80 - h_H)


@dataclass
class Letrero:
    sitio: Sitio
    H: float                 # altura total (borde superior), m
    h: float                 # altura del letrero (o del muro), m
    b: float                 # ancho, m
    phi: float = 1.0         # relación de solidez
    k_theta: float = 0.0     # rigidez a torsión del letrero, N·m² (0 = no revisar divergencia torsional)
    hd: float = 0.0          # espesor de la placa del letrero, m (Fig B.2)
    titulo: str = "Letrero o muro aislado"

    @property
    def es_muro(self):
        return self.h / self.H > 0.7

    def calcular(self):
        s = self.sitio
        q = s.qz(self.H)
        KP = 1.0 - (1.0 - self.phi) ** 2
        b_h, h_H = self.b / self.h, self.h / self.H
        tipo = "muro aislado" if self.es_muro else "letrero"
        r = Resultado("letrero", f"{self.titulo} ({tipo})", qz_ref=q)
        r.datos = [("H", f"{self.H:.2f} m", "Fig 3.16"), ("h", f"{self.h:.2f} m", ""), ("b", f"{self.b:.2f} m", ""),
                   ("b/h", f"{b_h:.2f}", ""), ("h/H", f"{h_H:.2f}", ""), ("φ", f"{self.phi:.2f}", ""),
                   ("KP = 1 − (1 − φ)²", f"{KP:.3f}", "Ec. 3.11")]
        r.pasos = s.pasos(self.H)
        r.pasos.append((f"pn = Cpn·KP·qz(H), qz(H) = {P(q)}", "Ec. 3.11"))
        if b_h < 0.5:
            r.advertencias.append("b/h < 0.5: fuera de la Tabla 3.18(a); se usó b/h = 0.5.")
        A = self.b * self.h
        zc = self.H - self.h / 2
        filas = []
        c0 = cpn_letrero_0(b_h, h_H)
        filas.append(["θ = 0°", "toda la superficie", round(c0, 3), "0", _t(c0 * KP * q), F(c0 * KP * q * A)])
        if b_h <= 5:
            filas.append(["θ = 45°", "toda la superficie", round(c0, 3), f"{0.2 * self.b:.2f}", _t(c0 * KP * q),
                          F(c0 * KP * q * A)])
        else:
            clave = "muro" if self.es_muro else "letrero"
            ref = self.H if self.es_muro else self.h
            x0 = 0.0
            for lim, c in tablas.TABLA_3_18C[clave]:
                x1 = self.b if lim is None else min(lim * ref, self.b)
                if x1 > x0:
                    filas.append(["θ = 45°", f"{x0:.2f} – {x1:.2f} m del borde libre de barlovento", c, "—",
                                  _t(c * KP * q), F(c * KP * q * (x1 - x0) * self.h)])
                x0 = x1
            filas.append(["θ = 45°", "esquina de barlovento (si se extiende más de 1h)",
                          tablas.TABLA_3_18C_ESQUINA[clave], "—", _t(tablas.TABLA_3_18C_ESQUINA[clave] * KP * q), "—"])
        clave = "muro" if self.es_muro else "letrero"
        ref = self.H if self.es_muro else self.h
        x0 = 0.0
        for lim, c in tablas.TABLA_3_18D[clave]:
            x1 = self.b if lim is None else min(lim * ref, self.b)
            if x1 > x0:
                filas.append(["θ = 90°", f"{x0:.2f} – {x1:.2f} m del borde de barlovento", f"±{c}", "—",
                              "±" + _t(c * KP * q), "±" + F(c * KP * q * (x1 - x0) * self.h)])
            x0 = x1
        r.tablas.append(Tabla("Presión neta y fuerza resultante", ["Dirección", "Zona", "Cpn", "e (m)", f"pn {UP}",
                                                                   f"Fuerza {UF}"], filas,
                              nota=(f"La resultante actúa normal a la superficie, a la altura H − h/2 = {zc:.2f} m "
                                    f"(muros: H/2) y con la excentricidad e indicada (Tabla 3.18)."),
                              grupo="Estructura principal"))
        if self.k_theta > 0:
            dd = self.b
            rel = min(self.hd / dd, 0.25) if dd > 0 else 0.0
            dcm = -6.3 * rel ** 2 - 0.38 * rel + 1.6
            Vdiv = math.sqrt(2 * self.k_theta / (tablas.RHO_AIRE * dd ** 2 * dcm))
            zs = max(self.H - self.h / 2, 0.0)
            VDz = s.VD_media(zs)
            ok = Vdiv > 2 * VDz
            r.pasos.append((f"Divergencia torsional: hd/d = {self.hd:.3f}/{dd:.2f} = {rel:.4f}; dcM/dθ = "
                            f"−6.3(hd/d)² − 0.38(hd/d) + 1.6 = {dcm:.3f}; Vdiv = [2kθ/(ρd²·dcM/dθ)]^½ = {Vdiv:.2f} m/s "
                            f"{'>' if ok else '≤'} 2V'D(zs = {zs:.2f} m) = {2 * VDz:.2f} m/s → "
                            f"{'CUMPLE' if ok else 'NO CUMPLE'}", "Apéndice 4B.1.4, ecs. B.7 y B.8"))
            if self.hd / dd >= 0.25:
                r.advertencias.append("hd/d ≥ 0.25: la placa no es susceptible a divergencia torsional ni aleteo "
                                      "(inciso 4B.1.4); el valor se muestra como referencia.")
            elif not ok:
                r.advertencias.append("Vdiv ≤ 2V'D(zs): riesgo de divergencia torsional; se requieren pruebas en túnel "
                                      "de viento o aumentar la rigidez a torsión (inciso 4B.1.4.1).")
        r.patrones.append(PatronCarga("WL0", "Letrero θ = 0°", (1.0, 0.0, 0.0),
                                      presion=lambda p, n, v=c0 * KP * q: v, normal_ref="viento"))
        z45 = []
        if b_h > 5:
            x0 = 0.0
            for lim, c in tablas.TABLA_3_18C[clave]:
                x1 = self.b if lim is None else min(lim * ref, self.b)
                if x1 > x0:
                    z45.append((x0, x1, c * KP * q))
                x0 = x1
        else:
            z45 = [(0.0, self.b, c0 * KP * q)]
        z90 = []
        x0 = 0.0
        for lim, c in tablas.TABLA_3_18D[clave]:
            x1 = self.b if lim is None else min(lim * ref, self.b)
            if x1 > x0:
                z90.append((x0, x1, c * KP * q))
            x0 = x1
        r.dibujo = {"tipo": "letrero", "H": self.H, "h": self.h, "b": self.b, "muro": self.es_muro,
                    "dirs": {0: {"zonas": [(0.0, self.b, c0 * KP * q)], "e": None},
                             45: {"zonas": z45, "e": 0.2 * self.b if b_h <= 5 else None},
                             90: {"zonas": z90, "e": None}}}
        return r


# ======================================================================= silos y tanques
def cpc(beta_deg):
    b = math.radians(beta_deg)
    return (-0.5 + 0.4 * math.cos(b) + 0.8 * math.cos(2 * b) + 0.3 * math.cos(3 * b)
            - 0.1 * math.cos(4 * b) - 0.05 * math.cos(5 * b))


def ks(cpc_val, he_b):
    if cpc_val >= -0.15:
        return 1.0
    return 1.0 - 0.55 * (cpc_val + 0.15) * math.log10(he_b)


@dataclass
class Silo:
    sitio: Sitio
    b: float                 # diámetro, m
    he: float                # altura del muro cilíndrico, m
    h_techo: float = 0.0     # altura adicional del techo, m
    con_techo: bool = True
    elevacion: float = 0.0   # altura libre bajo el tanque (tanques elevados), m
    gamma: float = 0.0       # inclinación del techo, grados (0 a 30)
    titulo: str = "Silo o tanque cilíndrico"

    @property
    def h(self):
        return self.elevacion + self.he + (self.h_techo if self.con_techo else 0.0)

    def cpe(self, beta):
        c = cpc(beta)
        return ks(c, self.he / self.b) * c

    def calcular(self):
        s = self.sitio
        q = s.qz(self.h)
        he_b = self.he / self.b
        r = Resultado("silo", self.titulo, qz_ref=q)
        r.datos = [("Diámetro b", f"{self.b:.2f} m", ""), ("Altura del muro he", f"{self.he:.2f} m", ""),
                   ("Altura total h", f"{self.h:.2f} m", ""), ("he/b", f"{he_b:.2f}", "0.25 ≤ he/b ≤ 4")]
        r.pasos = s.pasos(self.h)
        if not 0.25 <= he_b <= 4:
            r.advertencias.append("he/b fuera del intervalo 0.25–4 del inciso 3.5.9.")
        cpi = -0.9 - 0.35 * math.log10(he_b) if not self.con_techo else 0.0
        filas = []
        for beta in range(0, 181, 15):
            c = cpc(beta)
            k = ks(c, he_b)
            filas.append([beta, round(c, 3), round(k, 3), round(k * c, 3), _t(k * c * q), _t(k * c * q - cpi * q)])
        r.tablas.append(Tabla("Presión exterior en el muro cilíndrico", ["β (°)", "Cpc", "Ks", "Cpe = Ks·Cpc", f"pe {UP}",
                                                                       f"pz con Cpi={cpi:+.2f} {UP}"], filas,
                              nota=("β se mide desde la generatriz de barlovento. KA = KL = 1 para los muros. Los valores se "
                                    "calculan con qz(h); en la exportación el muro usa qz(z) (inciso 3.5.9). "
                                    "Cpc = −0.5 + 0.4cosβ + 0.8cos2β + 0.3cos3β − 0.1cos4β − 0.05cos5β."),
                              grupo="Estructura principal"))
        la = self.ancho_zona_A()
        filas = [[f"Zona A: franja de {la:.2f} m desde el borde de barlovento", tablas.TABLA_3_19["A"],
                  _t(tablas.TABLA_3_19["A"] * q)],
                 ["Zona B: resto del techo", tablas.TABLA_3_19["B"], _t(tablas.TABLA_3_19["B"] * q)]]
        if self.elevacion > 0:
            f = 1.0 if self.elevacion >= self.he / 3 else self.elevacion / (self.he / 3)
            for c in tablas.SILO_INFERIOR:
                filas.append(["Superficie inferior (tanque elevado)", round(c * f, 3), _t(c * f * q)])
        if self.con_techo:
            r.tablas.append(Tabla("Techo (0° ≤ γ ≤ 30°) y fondo", ["Zona", "Cpe", f"pe {UP}"], filas,
                                  grupo="Estructura principal"))
        Fa = 0.63 * self.b * self.he * q
        r.pasos.append((f"Fuerza de arrastre total Fa = 0.63·b·he·qz(h) = {F(Fa)}", "Inciso 3.5.9"))
        if not self.con_techo:
            r.pasos.append((f"Sin techo: Cpi = −0.9 − 0.35 log10(he/b) = {cpi:.3f}", "Inciso 3.5.9"))
        r.patrones.append(PatronCarga("WS0", "Silo θ = 0°", (1.0, 0.0, 0.0), presion=self._presion(q, cpi),
                                      normal_ref="radial"))
        r.dibujo = {"tipo": "silo", "cpe": [(bta, self.cpe(bta)) for bta in range(0, 361, 5)], "b": self.b, "he": self.he,
                    "h_techo": self.h_techo if self.con_techo else 0.0, "con_techo": self.con_techo,
                    "elevacion": self.elevacion}
        return r

    def ancho_zona_A(self):
        """Fig 3.18(b): l = 0.25 he si γ < 10°; 0.6 b si 10° ≤ γ ≤ 30°."""
        return 0.25 * self.he if self.gamma < 10 else 0.6 * self.b

    def _presion(self, q, cpi):
        la = self.ancho_zona_A()
        R = self.b / 2

        def presion(p, n):
            # p en coordenadas relativas al eje del silo; viento en +x
            if n[2] < -0.5:
                return None
            if n[2] > 0.5:
                # techo: zona A en la mitad de barlovento, zona B en la de sotavento (envolvente simple)
                zona = "A" if p[0] + R < la else "B"
                return tablas.TABLA_3_19[zona] * q - cpi * q
            beta = math.degrees(math.atan2(abs(p[1]), -p[0]))
            return self.cpe(beta) * self.sitio.qz(max(p[2], 0.0)) - cpi * q
        return presion
