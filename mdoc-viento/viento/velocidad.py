"""Velocidad básica de diseño y presión dinámica de base (incisos 2 y 3.2).

VD = FT · Frz · VR                         (ec. 2.1)
Frz = c                si z <= 10 m        (ec. 2.3)
    = c (z/10)^α       si 10 < z < δ       (ec. 2.4)
    = c (δ/10)^α       si z >= δ           (ec. 2.5)
G  = 0.392 Ω / (273 + τ)                   (ec. 3.2)
qz = 0.047 G VD²  [Pa]  = 0.0048 G VD² [kg/m²]   (ec. 3.1)
"""
from dataclasses import dataclass, field
from . import tablas
from .util import interp
from .unidades import P

PERIODO_RETORNO = {"A": 200, "B": 50, "C": 10}   # inciso 2.2.1
Q_GRUPO = {"A": 15, "B": 5}                       # inciso 2.2.2 (grupo C: T = 10 años)


@dataclass
class Topografia:
    """Factor de topografía local FT (Tabla 2.3 y ecs. 2.6 a 2.8)."""
    tipo: str = "normal"          # 'protegido' | 'normal' | 'expuesto'
    Ht: float = 0.0               # altura del promontorio o terraplén, m
    Lu: float = 1.0               # distancia horizontal de Ht/2 a la cresta, m
    Xt: float = 0.0               # distancia horizontal estructura-cresta, m
    sotavento_terraplen: bool = False   # L2 = 10 L1 para terraplenes en sotavento
    zona_separacion: bool = False       # caso c) dentro de la zona de separación Ls = Ht/4
    FT_manual: float = None       # si se da, se usa directamente

    def FT(self, zt):
        if self.FT_manual:
            return self.FT_manual
        if self.tipo == "protegido":
            return tablas.FT_PROTEGIDO
        if self.tipo == "normal":
            return tablas.FT_NORMAL
        rel = self.Ht / (2.0 * self.Lu) if self.Lu > 0 else 0.0
        L1 = max(0.36 * self.Lu, 0.4 * self.Ht)
        L2 = (10.0 if self.sotavento_terraplen else 4.0) * L1
        fx = max(0.0, 1.0 - abs(self.Xt) / L2) if L2 > 0 else 0.0
        if rel < 0.05:
            return 1.0                                           # ec. 2.6
        if rel > 0.45 and self.zona_separacion:
            return 1.0 + 0.71 * fx                               # ec. 2.8
        return 1.0 + self.Ht / (3.5 * (zt + L1)) * fx            # ec. 2.7

    def descripcion(self, zt):
        if self.FT_manual:
            return f"FT = {self.FT_manual:.3f} (dato del usuario)"
        if self.tipo in ("protegido", "normal"):
            return f"Sitio {self.tipo}: FT = {self.FT(zt):.2f} (Tabla 2.3)"
        return (f"Sitio expuesto: Ht = {self.Ht} m, Lu = {self.Lu} m, Xt = {self.Xt} m → "
                f"FT = {self.FT(zt):.3f} (ecs. 2.6 a 2.8)")


@dataclass
class Sitio:
    VR: float                     # velocidad regional, km/h
    categoria: int = 2            # categoría de terreno 1..4 (Tabla 2.1)
    altitud: float = 0.0          # msnm
    temperatura: float = 15.0     # °C, media anual de las mínimas diarias
    topografia: Topografia = field(default_factory=Topografia)
    grupo: str = "B"
    ciudad: str = ""
    redondear_G: bool = True      # los ejemplos del manual usan G con 2 decimales
    VR_recubrimientos: float = None   # VR para periodo de retorno fijo (inciso Kra)
    criterio: str = "fijo"        # 'fijo' (periodo de retorno, 2.2.1) | 'optimo' (VRO con Q, 2.2.2)
    # Cambio gradual de rugosidad (Comentarios 2.3.1): tramos viento arriba desde la
    # estructura [{"categoria": c, "longitud": L}, ...]; el último se extiende sin límite.
    rugosidad: list = None
    h_ref: float = None           # altura de referencia h̄ para Dp = máx(500, 40h̄); la fija el caso

    # ---------------------------------------------------------------- factores
    def c_alfa_delta(self):
        return tablas.TABLA_2_2[self.categoria]

    @staticmethod
    def Frz_categoria(cat, z):
        c, alfa, delta = tablas.TABLA_2_2[cat]
        if z <= 10.0:
            return c
        if z < delta:
            return c * (z / 10.0) ** alfa
        return c * (delta / 10.0) ** alfa

    def Frz(self, z):
        if self.rugosidad:
            return self.Frzc(z)[0]
        return self.Frz_categoria(self.categoria, z)

    def Frzc(self, z):
        """Factor de exposición corregido por cambio de rugosidad (ec. 2.15).

        xj = 20z (ec. 2.14) es la distancia de retraso junto a la estructura; el promedio
        se hace sobre la distancia promedio Dp = máx(500 m, 40h̄) que sigue viento arriba.
        Devuelve (Frzc, [(categoría, longitud dentro de Dp, Frz_j)], xj, Dp).
        """
        tramos = [(int(t["categoria"]), float(t.get("longitud") or 0.0)) for t in self.rugosidad]
        h = self.h_ref if self.h_ref else z
        Dp = max(500.0, 40.0 * h)
        xj = 20.0 * max(z, 0.0)
        ini, fin = xj, xj + Dp
        pos, partes = 0.0, []
        for k, (cat, L) in enumerate(tramos):
            a, b = pos, (pos + L if k < len(tramos) - 1 and L > 0 else float("inf"))
            lo, hi = max(a, ini), min(b, fin)
            if hi > lo:
                partes.append((cat, hi - lo, self.Frz_categoria(cat, z)))
            pos = b
            if pos >= fin:
                break
        if not partes:
            return self.Frz_categoria(tramos[-1][0], z), [], xj, Dp
        return sum(L * f for _, L, f in partes) / Dp, partes, xj, Dp

    def Frz_media(self, z):
        """F'rz = 0.702·b̄·(z/10)^α' (ec. 4.2), con zmin de la Tabla 4.2."""
        bb, alfa_p = tablas.TABLA_4_1[self.categoria]
        zmin = tablas.TABLA_4_2[self.categoria][3]
        return 0.702 * bb * (max(z, zmin) / 10.0) ** alfa_p

    def VD_media(self, z, VR=None):
        """V'D = FT·F'rz·VR/3.6 en m/s (inciso 4.2)."""
        return self.FT(z) * self.Frz_media(z) * (VR or self.VR) / 3.6

    def densidad_aire(self):
        """ρ ≈ 1.225·G/G0 kg/m³ con G0 = G al nivel del mar y 15 °C."""
        g0 = 0.392 * 760.0 / 288.0
        return 1.225 * (0.392 * self.presion_barometrica() / (273.0 + self.temperatura)) / g0

    def FT(self, z):
        return self.topografia.FT(z)

    def VD(self, z, VR=None):
        return self.FT(z) * self.Frz(z) * (VR or self.VR)

    def presion_barometrica(self):
        return interp(self.altitud, tablas.TABLA_3_1)

    def G(self):
        g = 0.392 * self.presion_barometrica() / (273.0 + self.temperatura)
        return round(g, 2) if self.redondear_G else g

    def qz(self, z, VR=None):
        """Presión dinámica de base en Pa a la altura z."""
        return 0.047 * self.G() * self.VD(z, VR) ** 2

    def qz_recubrimientos(self, z):
        return self.qz(z, self.VR_recubrimientos or self.VR)

    def pasos(self, z):
        """Memoria de cálculo para la altura z (lista de (texto, referencia))."""
        c, alfa, delta = self.c_alfa_delta()
        frz = self.Frz(z)
        if self.rugosidad:
            fc, partes, xj, Dp = self.Frzc(z)
            tfrz = (f"Frz corregido por cambio de rugosidad: xj = 20z = {xj:.0f} m, Dp = máx(500, 40h̄) = {Dp:.0f} m → "
                    "Frzc = Σ(Frz,j·xt,j)/Dp = (" +
                    " + ".join(f"{f:.3f}·{L:.0f}" for _, L, f in partes) + f")/{Dp:.0f} = {fc:.3f}  (categorías " +
                    ", ".join(str(cat) for cat, _, _ in partes) + ")")
        elif z <= 10:
            tfrz = f"Frz = c = {c:.3f}  (z = {z:.2f} m ≤ 10 m)"
        elif z < delta:
            tfrz = f"Frz = c (z/10)^α = {c:.3f}({z:.2f}/10)^{alfa:.3f} = {frz:.3f}"
        else:
            tfrz = f"Frz = c (δ/10)^α = {c:.3f}({delta:.0f}/10)^{alfa:.3f} = {frz:.3f}"
        om = self.presion_barometrica()
        g = self.G()
        vd = self.VD(z)
        q = self.qz(z)
        return [
            ((f"Grupo {self.grupo}: criterio de diseño óptimo con Q = {Q_GRUPO[self.grupo]} (estructura principal)"
              if self.criterio == "optimo" and self.grupo in Q_GRUPO else
              f"Grupo {self.grupo}: periodo de retorno T = {PERIODO_RETORNO.get(self.grupo, '—')} años"),
             "Inciso 2.2.2" if self.criterio == "optimo" else "Inciso 2.2.1"),
            ((f"Velocidad regional óptima VR = VRO = {self.VR:.2f} km/h (Q = {Q_GRUPO.get(self.grupo, '—')})"
              if self.criterio == "optimo" and self.grupo in Q_GRUPO else
              f"Velocidad regional VR = {self.VR:.2f} km/h") + (f" ({self.ciudad})" if self.ciudad else ""),
             "Inciso 2.2.2, Tabla C.2" if self.criterio == "optimo" else "Apéndice 4C, Tabla C.1"),
            (f"Categoría de terreno {self.categoria}: c = {c:.3f}, α = {alfa:.3f}, δ = {delta:.0f} m", "Tabla 2.2"),
            (tfrz, "Comentarios 2.3.1, ecs. 2.14 y 2.15" if self.rugosidad else "Ecs. 2.3 a 2.5"),
            (self.topografia.descripcion(z), "Inciso 2.4, Tabla 2.3"),
            (f"VD = FT·Frz·VR = {self.FT(z):.3f}·{frz:.3f}·{self.VR:.2f} = {vd:.2f} km/h", "Ec. 2.1"),
            (f"Altitud {self.altitud:.0f} msnm → Ω = {om:.2f} mm Hg; τ = {self.temperatura:.1f} °C", "Tabla 3.1"),
            (f"G = 0.392Ω/(273+τ) = {g:.4g}", "Ec. 3.2"),
            (f"qz = 0.047·G·VD² = {P(q)}", "Ec. 3.1"),
        ]
