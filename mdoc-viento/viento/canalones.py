"""Cálculo de canalones y bajantes pluviales de la cubierta.

Gasto de diseño (método racional):  Q = C · i · A / 3600     [L/s, i en mm/h, A en m²]
Capacidad del canalón (Manning, sección rectangular con tirante y = h − bordo libre):
    Q = (1/n) · A · R^(2/3) · S^(1/2)
Capacidad del bajante: la menor de
    * la boca de entrada como vertedor  Q = 1.7 · (π D) · y^1.5
    * la boca de entrada como orificio  Q = 0.6 · (π D²/4) · √(2 g y)
    * la columna vertical (Wyly–Eaton, llenado r = 1/3)  Q[gpm] = 27.8 · r^(5/3) · D[in]^(8/3)
Los bajantes se reparten a lo largo del canalón (en los extremos y a la separación máxima). El
canalón entre dos bajantes conduce la mitad del gasto del tramo hacia cada uno.

Es una estimación de anteproyecto: confirma la intensidad de lluvia de tu sitio (CONAGUA, curvas
i-d-T, duración ≈ 5 min, T = 5 a 10 años) y revisa con la norma o reglamento local.
"""
import math
from dataclasses import dataclass


@dataclass
class Canalones:
    ancho: float = 20.0               # claro de la nave, m
    largo: float = 40.0               # longitud del canalón, m
    techo: str = "dos_aguas"          # 'dos_aguas' | 'un_agua' | 'plano'
    n_claros: int = 1                 # naves a dos aguas contiguas (canalones de valle entre naves)
    h_alero: float = 6.0              # altura del canalón sobre el piso (longitud del bajante), m
    intensidad: float = 150.0         # intensidad de lluvia de diseño, mm/h
    C: float = 0.95                   # coeficiente de escurrimiento (lámina)
    b: float = 0.20                   # ancho del canalón, m
    h: float = 0.20                   # altura del canalón, m
    bordo_libre: float = 0.03         # m
    pendiente: float = 0.005          # pendiente longitudinal del canalón (0.5 %)
    n_manning: float = 0.012          # lámina galvanizada
    diametro: float = 100.0           # diámetro del bajante, mm
    sep_max: float = 0.0              # separación máxima entre bajantes (0 = sólo por capacidad), m
    altura_adicional: float = 0.5     # tubo adicional por bajante (codos, conexión al registro), m
    largo_lamina: float = 3.05        # largo de cada tramo de lámina del canalón, m
    sep_soportes: float = 1.0         # separación de soportes de fijación, m

    def canalones(self):
        """[(nombre, longitud, área tributaria horizontal)]."""
        a, L = self.ancho, self.largo
        if self.techo == "un_agua":
            return [("Canalón del alero bajo", L, a * L)]
        if self.techo == "plano":
            return [("Canalón x = 0", L, a / 2 * L), ("Canalón x = claro", L, a / 2 * L)]
        n = max(1, int(self.n_claros))
        out = [("Canalón exterior x = 0", L, a / 2 * L), (f"Canalón exterior x = {n * a:g} m", L, a / 2 * L)]
        for k in range(1, n):
            out.append((f"Canalón de valle x = {k * a:g} m", L, a * L))
        return out

    def capacidad_canalon(self):
        y = max(self.h - self.bordo_libre, 0.005)
        A = self.b * y
        R = A / (self.b + 2 * y)
        return 1000 * (1 / self.n_manning) * A * R ** (2 / 3) * math.sqrt(max(self.pendiente, 1e-5)), y

    def capacidad_bajante(self):
        y = max(self.h - self.bordo_libre, 0.005)
        D = self.diametro / 1000
        q_v = 1000 * 1.7 * math.pi * D * y ** 1.5
        q_o = 1000 * 0.6 * math.pi * D ** 2 / 4 * math.sqrt(2 * 9.81 * y)
        q_c = 0.06309 * 27.8 * (1 / 3) ** (5 / 3) * (self.diametro / 25.4) ** (8 / 3)
        return min(q_v, q_o, q_c), {"vertedor": q_v, "orificio": q_o, "columna": q_c}

    def calcular(self):
        qc, y = self.capacidad_canalon()
        qb, det = self.capacidad_bajante()
        filas, bajantes = [], []
        n_tot = 0
        L_tot = 0.0
        ok = True
        for nombre, L, A in self.canalones():
            Q = self.C * self.intensidad * A / 3600
            n_cap = max(1, int(math.ceil(Q / qb - 1e-9)) + (1 if Q > qb else 0))
            n_sep = int(math.ceil(L / self.sep_max - 1e-9)) + 1 if self.sep_max > 0 else 1
            n_can = int(math.ceil(Q / (2 * qc) - 1e-9)) + 1 if Q > qc else 1     # el canalón conduce Q/(2(n−1))
            n = max(n_cap, n_sep, n_can, 1)
            if n == 1:
                q_tramo, q_baj, pos = Q, Q, [L]
            else:
                s = L / (n - 1)
                q_tramo, q_baj, pos = Q / (2 * (n - 1)), Q / (n - 1), [s * i for i in range(n)]
            c1, c2 = q_tramo <= qc + 1e-9, q_baj <= qb + 1e-9
            ok = ok and c1 and c2
            filas.append([nombre, f"{L:.2f}", f"{A:.1f}", f"{Q:.2f}", n, f"{(L / (n - 1) if n > 1 else L):.2f}",
                          f"{q_tramo:.2f}", f"{qc:.2f}", "Sí" if c1 else "NO", f"{q_baj:.2f}", f"{qb:.2f}",
                          "Sí" if c2 else "NO"])
            bajantes.append((nombre, pos))
            n_tot += n
            L_tot += L
        desarrollo = self.b + 2 * self.h + 2 * 0.025 + 0.05
        H = self.h_alero + self.altura_adicional
        n_canalones = len(filas)
        materiales = [
            ["Lámina para canalón (desarrollo " + f"{desarrollo:.2f} m)", round(desarrollo * L_tot * 1.05, 2), "m²"],
            ["Soportes de fijación", sum(int(math.ceil(L / self.sep_soportes)) + 1 for _, L, _ in self.canalones()), "pza"],
            ["Empalmes / traslapes de lámina", sum(max(0, int(math.ceil(L / self.largo_lamina)) - 1)
                                                   for _, L, _ in self.canalones()), "pza"],
            ["Tapas de extremo", 2 * n_canalones, "pza"],
            [f"Tubo bajante de PVC Ø {self.diametro:g} mm", round(n_tot * H, 2), "m"],
            [f"Codo PVC 90° Ø {self.diametro:g} mm", 2 * n_tot, "pza"],
            [f"Abrazaderas para tubo Ø {self.diametro:g} mm", n_tot * (int(math.ceil(H / 1.5)) + 0), "pza"],
            [f"Coladera de cúpula Ø {self.diametro:g} mm", n_tot, "pza"],
            ["Sellador de poliuretano (1 pza / 6 m)", int(math.ceil(L_tot / 6)), "pza"],
        ]
        return {
            "ok": ok,
            "datos": [["Intensidad de lluvia i", f"{self.intensidad:g} mm/h"], ["Coeficiente de escurrimiento C", f"{self.C:g}"],
                      ["Canalón b × h", f"{self.b * 100:.1f} × {self.h * 100:.1f} cm"],
                      ["Tirante útil y = h − bordo libre", f"{y * 100:.1f} cm"],
                      ["Pendiente del canalón", f"{self.pendiente * 100:.2f} %"], ["n de Manning", f"{self.n_manning:g}"],
                      ["Bajante", f"Ø {self.diametro:g} mm"],
                      ["Capacidad del bajante (mín. de vertedor, orificio y columna)",
                       f"{qb:.2f} L/s (vertedor {det['vertedor']:.2f}, orificio {det['orificio']:.2f}, "
                       f"columna {det['columna']:.2f})"],
                      ["Capacidad del canalón (Manning)", f"{qc:.2f} L/s"]],
            "columnas": ["Canalón", "Longitud m", "Área trib. m²", "Q de diseño L/s", "Bajantes", "Separación m",
                         "Q en el canalón L/s", "Capacidad canalón L/s", "¿Cumple?", "Q por bajante L/s",
                         "Capacidad bajante L/s", "¿Cumple?"],
            "filas": filas, "materiales": materiales, "bajantes": bajantes, "n_bajantes": n_tot,
            "planta": self.svg_planta(bajantes), "seccion": self.svg_seccion(),
            "nota": ("Q = C·i·A/3600 (método racional). Canalón con Manning y tirante y = h − bordo libre; bajante con la "
                     "menor capacidad entre la boca como vertedor (Q = 1.7·πD·y^1.5), como orificio (Q = 0.6·A·√(2gy)) y "
                     "la columna vertical (Wyly–Eaton, r = 1/3). Estimación de anteproyecto: confirma i con las curvas "
                     "i-d-T de CONAGUA para tu sitio y revisa con el reglamento local."),
        }

    # ------------------------------------------------------------ dibujos
    def svg_planta(self, bajantes):
        from .planos import Dibujo, NARANJA, NEGRO, GRIS
        d = Dibujo("Canalones")
        n = max(1, int(self.n_claros)) if self.techo == "dos_aguas" else 1
        a, L = self.ancho * n, self.largo
        d.rect(0, 0, a, L, GRIS, "#f8fafc")
        for k in range(1, int(L / 0.9)):
            d.linea(0, k * 0.9, a, k * 0.9, "#cbd5e1", 0.6)
        lineas = []
        if self.techo == "un_agua":
            lineas = [0.0]
        elif self.techo == "plano":
            lineas = [0.0, a]
        else:
            lineas = [i * self.ancho for i in range(n + 1)]
            for i in range(n):
                xc = (i + 0.5) * self.ancho
                d.linea(xc, 0, xc, L, NEGRO, 1.0)
                for xx, s in ((xc - self.ancho * 0.2, -1), (xc + self.ancho * 0.2, 1)):
                    d.linea(xx - s * 0.6, L / 2, xx + s * 0.6, L / 2, NEGRO, 1.6)
                    d.linea(xx + s * 0.6, L / 2, xx + s * 0.3, L / 2 + 0.3, NEGRO, 1.6)
                    d.linea(xx + s * 0.6, L / 2, xx + s * 0.3, L / 2 - 0.3, NEGRO, 1.6)
        for (nombre, pos), x in zip(bajantes, lineas):
            d.linea(x, 0, x, L, NARANJA, 3.0)
            for y in pos:
                d.circulo(x, y, 0.22, NARANJA)
        d.cota(0, L, a, L, 0.8, f"{a:.2f} m")
        d.cota(a, L, a, 0, 0.8, f"{L:.2f} m")
        if bajantes and len(bajantes[0][1]) > 1:
            p = bajantes[0][1]
            d.cota(lineas[0], p[0], lineas[0], p[1], 0.8 if lineas[0] == 0 else -0.8, f"{p[1] - p[0]:.2f} m")
        tot = sum(len(p) for _, p in bajantes)
        d.texto(a / 2, -0.8, f"Bajantes Ø {self.diametro:g} mm: {tot} piezas", 0.35, NARANJA)
        return d.svg(700)

    def svg_seccion(self):
        from .planos import Dibujo, NARANJA, NEGRO, ROJO, AZUL, VERDE
        d = Dibujo("Sección del canalón")
        b, h = self.b, self.h
        k = 4.0                      # escala de la sección del canalón respecto a la nave (para que se vea)
        B, Hh = b * k, h * k
        # columna y armadura esquemática
        d.rect(-0.25, -3.0, 0.0, 0.0, ROJO, "#fde2e2")
        d.linea(0.0, 0.1, 3.0, 0.1 + 3.0 * 0.12, ROJO, 2.0)
        d.linea(0.0, -0.35, 3.0, -0.35, ROJO, 2.0)
        for x in (0.6, 1.5, 2.4):
            d.linea(x, -0.35, x, 0.1 + x * 0.12, NEGRO, 1.2)
        d.linea(0.0, 0.1, 0.6, -0.35, AZUL, 1.2)
        d.linea(0.6, 0.1 + 0.6 * 0.12, 1.5, -0.35, AZUL, 1.2)
        d.linea(-0.1, 0.35, 3.3, 0.35 + 3.4 * 0.12, NEGRO, 1.4)
        for x in (0.7, 1.9, 3.0):
            d.rect(x - 0.05, 0.12 + x * 0.12, x + 0.05, 0.3 + x * 0.12, VERDE, "#dcfce7")
        # canalón (escala ×4) junto al alero
        x0 = -0.3 - B
        d.poli([(x0, 0.35 - Hh), (x0 + B, 0.35 - Hh), (x0 + B, 0.35), (x0 + B + 0.1, 0.4), (x0 + B + 0.1, 0.35),
                (x0 + B, 0.35)], NARANJA, None)
        d.linea(x0, 0.35 - Hh, x0, 0.35, NARANJA, 2.4)
        d.linea(x0, 0.35 - Hh, x0 + B, 0.35 - Hh, NARANJA, 2.4)
        d.linea(x0 + B, 0.35 - Hh, x0 + B, 0.35, NARANJA, 2.4)
        y = (h - self.bordo_libre) * k
        d.linea(x0 + 0.05, 0.35 - Hh + y, x0 + B - 0.05, 0.35 - Hh + y, "#0ea5e9", 1.2, "4 2")
        d.rect(x0 + B / 2 - 0.12, -3.0, x0 + B / 2 + 0.12, 0.35 - Hh, NARANJA, "#ffedd5")
        d.cota(x0, 0.35, x0 + B, 0.35, 0.35, f"{b * 100:.0f} cm", 0.18)
        d.cota(x0, 0.35 - Hh, x0, 0.35, 0.35, f"{h * 100:.0f} cm", 0.18)
        d.texto(x0 + B / 2 - 0.5, -1.5, f"Bajante Ø {self.diametro:g} mm", 0.2, NARANJA, 90)
        d.texto(x0 - 0.2, 0.9, f"Canalón {b * 100:.0f} × {h * 100:.0f} cm (dibujo ×{k:g})", 0.2, NARANJA, 0, "start")
        d.texto(1.6, -0.8, "armadura y largueros (esquemático)", 0.17, NEGRO)
        return d.svg(520)
