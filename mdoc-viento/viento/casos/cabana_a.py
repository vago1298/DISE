"""Cabaña tipo «A» (A-frame): techo a dos aguas muy inclinado que llega hasta el piso.

Se analiza como una construcción cerrada a dos aguas (inciso 3.5.1) cuyos muros longitudinales no
existen: los faldones hacen de muros y de cubierta, y los testeros son triángulos. Con γ ≥ 45° el
faldón de barlovento toma Cpe = 0.8 sen γ (Tabla 3.4(a)).

El piso puede ir elevado sobre pilotes: las alturas z se miden desde el terreno, así que el arranque
de los faldones queda en z = h_piso y la cumbrera en z = h_piso + altura. El manual no da coeficientes
para el viento que pasa bajo el piso; el programa lo indica como advertencia y calcula las fuerzas de
viento que llegan a la base (cortante, levantamiento y volteo) y su reparto en los pilotes.
"""
import math

from ..resultado import Tabla
from ..unidades import F, M, UF, UM
from .edificio import EdificioCerrado, DIRECCIONES


class CabanaA(EdificioCerrado):
    """Cabaña tipo A: base `ancho` (eje x), profundidad `largo` (eje y, paralela a la cumbrera)."""

    def __init__(self, sitio, ancho=6.0, largo=8.0, altura=8.0, h_piso=0.6, pilotes_x=3, terraza=2.0,
                 h_tapanco=3.0, largo_tapanco=0.0, parteluces=3, testeros_abiertos="ninguno", **kw):
        for k in ("techo", "h_alero", "h_cumbrera", "carga_muros", "muros_viento", "hp", "lado_alto"):
            kw.pop(k, None)
        super().__init__(sitio=sitio, ancho=float(ancho), largo=float(largo), h_alero=float(h_piso),
                         h_cumbrera=float(h_piso) + float(altura), techo="dos_aguas", **kw)
        # testeros abiertos: sin superficie que reciba viento; la presión interior la fija la abertura
        self.testeros_abiertos = testeros_abiertos if testeros_abiertos in ("ninguno", "y0", "y1", "ambos") else "ninguno"
        if self.testeros_abiertos == "ambos":
            # dos muros opuestos igualmente abiertos, Tabla 3.8(a): con viento sobre un testero abierto (barlovento
            # permeable) caso 2a → −0.10 y +0.20; con viento sobre los faldones (barlovento impermeable) caso 2b → −0.30
            self.abertura = None
            self.cpi_manual = {0: [-0.30], 180: [-0.30], 90: [-0.10, 0.20], 270: [-0.10, 0.20]}
        elif self.testeros_abiertos in ("y0", "y1"):
            # un testero abierto y lo demás cerrado: abertura dominante con r ≥ 6, Tabla 3.8(b) → Cpi = Cpe en la abertura
            from .edificio import Abertura
            self.cpi_manual = None
            self.abertura = Abertura(muro=self.testeros_abiertos, posicion=float(ancho) / 2, r=6.0)
        self.altura, self.h_piso = float(altura), float(h_piso)
        self.pilotes_x = max(2, int(pilotes_x or 2))
        self.terraza, self.h_tapanco = float(terraza or 0), float(h_tapanco or 0)
        self.largo_tapanco, self.parteluces = float(largo_tapanco or 0), int(parteluces or 0)
        self.titulo = "Cabaña tipo A"

    # los faldones son muy inclinados (γ hasta ≈ 80°): toda cara con componente hacia arriba es cubierta
    @staticmethod
    def _cara(normal, w):
        nx, ny, nz = normal
        if nz > 0.02:
            nh = math.hypot(nx, ny)
            if nh < 1e-6:
                return "CH"
            s = (nx * w[0] + ny * w[1]) / nh
            return "CB" if s < -0.3 else "CS" if s > 0.3 else "CT"
        if nz < -0.35:
            return None
        nh = math.hypot(nx, ny) or 1.0
        s = (nx * w[0] + ny * w[1]) / nh
        return "MB" if s < -0.5 else "MS" if s > 0.5 else "ML"

    def abiertos(self):
        return {"ninguno": set(), "y0": {"y0"}, "y1": {"y1"}, "ambos": {"y0", "y1"}}[self.testeros_abiertos]

    def presion_principal(self, th, caso_techo, cpi, A_muro=None, A_techo=None):
        """Como la construcción cerrada, pero un testero abierto no tiene superficie: no recibe carga."""
        f = super().presion_principal(th, caso_techo, cpi, A_muro, A_techo)
        ab = self.abiertos()
        if not ab:
            return f

        def presion(p, n):
            if abs(n[2]) < 0.35 and abs(n[1]) > 0.7 and ("y0" if n[1] < 0 else "y1") in ab:
                return None
            return f(p, n)
        return presion

    def descripcion_cpi(self, th):
        if self.testeros_abiertos == "ambos":
            return ("Los dos testeros abiertos (muros opuestos igualmente permeables): " +
                    ("viento sobre un testero abierto, Tabla 3.8(a) caso 2a" if th in (90, 270)
                     else "viento sobre los faldones (barlovento impermeable), Tabla 3.8(a) caso 2b"))
        if self.testeros_abiertos in ("y0", "y1"):
            return (f"Testero {'y = 0' if self.testeros_abiertos == 'y0' else 'y = largo'} abierto, lo demás cerrado: "
                    "abertura dominante r ≥ 6 → Cpi = Cpe en la abertura, Tabla 3.8(b)")
        return super().descripcion_cpi(th)

    # ------------------------------------------------------------ geometría de la envolvente
    def superficies(self, n=16):
        """Triángulos de la envolvente [(p1, p2, p3)] con la normal exterior por la regla de la mano derecha."""
        a, L, z0, zc = self.ancho, self.largo, self.h_piso, self.h_cumbrera
        tri = []

        def cuad(p00, p10, p01, p11, nu, nv):
            P = lambda u, v: [p00[i] * (1 - u) * (1 - v) + p10[i] * u * (1 - v) + p01[i] * (1 - u) * v + p11[i] * u * v
                              for i in range(3)]
            for i in range(nu):
                for j in range(nv):
                    u0, u1, v0, v1 = i / nu, (i + 1) / nu, j / nv, (j + 1) / nv
                    tri.append((P(u0, v0), P(u1, v0), P(u1, v1)))
                    tri.append((P(u0, v0), P(u1, v1), P(u0, v1)))
        # faldón x < a/2 (normal hacia −x, +z) y faldón x > a/2
        cuad([0, L, z0], [0, 0, z0], [a / 2, L, zc], [a / 2, 0, zc], n, n)
        cuad([a, 0, z0], [a, L, z0], [a / 2, 0, zc], [a / 2, L, zc], n, n)

        def triangulo(A, B, C):
            for i in range(n):
                for j in range(n - i):
                    P = lambda s, t: [A[k] + (B[k] - A[k]) * s / n + (C[k] - A[k]) * t / n for k in range(3)]
                    tri.append((P(i, j), P(i + 1, j), P(i, j + 1)))
                    if j < n - i - 1:
                        tri.append((P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)))
        triangulo([0, 0, z0], [a, 0, z0], [a / 2, 0, zc])          # testero y = 0 (normal −y)
        triangulo([a, L, z0], [0, L, z0], [a / 2, L, zc])          # testero y = largo (normal +y)
        return tri

    def pilotes(self):
        xs = [self.ancho * i / (self.pilotes_x - 1) for i in range(self.pilotes_x)]
        ys = [y for y, _, _ in self.ejes_y()]
        return [(x, y) for y in ys for x in xs]

    def fuerzas_base(self, f):
        """Resultante del viento sobre la envolvente (N) y su momento respecto al centro de la base en el
        terreno (N·m). f(p, n) = presión neta, positiva hacia la superficie."""
        c = (self.ancho / 2, self.largo / 2, 0.0)
        Fx = Fy = Fz = Mx = My = 0.0
        for p1, p2, p3 in self.superficies():
            u = [p2[i] - p1[i] for i in range(3)]
            v = [p3[i] - p1[i] for i in range(3)]
            nx, ny, nz = u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]
            dA = 0.5 * math.sqrt(nx * nx + ny * ny + nz * nz)
            if dA <= 0:
                continue
            n = (nx / (2 * dA), ny / (2 * dA), nz / (2 * dA))
            cen = [(p1[i] + p2[i] + p3[i]) / 3 for i in range(3)]
            p = f(cen, n)
            if p is None:
                continue
            fx, fy, fz = -p * dA * n[0], -p * dA * n[1], -p * dA * n[2]
            rx, ry, rz = cen[0] - c[0], cen[1] - c[1], cen[2] - c[2]
            Fx, Fy, Fz = Fx + fx, Fy + fy, Fz + fz
            Mx += ry * fz - rz * fy
            My += rz * fx - rx * fz
        return Fx, Fy, Fz, Mx, My

    def reacciones_pilotes(self, Fx, Fy, Fz, Mx, My):
        """Reparto rígido: cortante igual en todos y axial lineal con la distancia al centro.
        Devuelve (cortante por pilote, compresión máxima, tensión máxima) en N; tensión positiva."""
        pts = self.pilotes()
        n = len(pts)
        xc, yc = self.ancho / 2, self.largo / 2
        sx = sum((x - xc) ** 2 for x, _ in pts) or 1.0
        sy = sum((y - yc) ** 2 for _, y in pts) or 1.0
        R = [-Fz / n - Mx * (y - yc) / sy + My * (x - xc) / sx for x, y in pts]   # reacción vertical (+ compresión)
        return math.hypot(Fx, Fy) / n, max(max(R), 0.0), max(-min(R), 0.0)

    # ------------------------------------------------------------ cálculo
    def calcular(self):
        r = super().calcular()
        r.caso = "cabana_a"
        r.titulo = f"Cabaña tipo A – base {self.ancho:g} m, profundidad {self.largo:g} m, altura {self.altura:g} m"
        r.datos[0] = ("Base del triángulo (eje x)", f"{self.ancho:.2f} m", "")
        r.datos[1] = ("Profundidad (paralela a la cumbrera, eje y)", f"{self.largo:.2f} m", "")
        r.datos[2] = ("Altura del piso sobre el terreno (pilotes)", f"{self.h_piso:.2f} m", "arranque de los faldones")
        r.datos[3] = ("Altura de la cumbrera sobre el terreno", f"{self.h_cumbrera:.2f} m",
                      f"{self.altura:.2f} m sobre el piso")
        r.datos = [d for d in r.datos if not d[0].startswith("Parapeto")]
        r.datos.append(("Pilotes", f"{self.pilotes_x} por eje × {len(self.ejes_y())} ejes = {len(self.pilotes())}",
                        "reparto rígido de la carga de viento"))
        if self.gamma >= 45:
            r.pasos.append((f"γ = {self.gamma:.1f}° ≥ 45°: faldón de barlovento Cpe = 0.8 sen γ = "
                            f"{0.8 * math.sin(math.radians(self.gamma)):.3f} (caso 2); caso 1 Cpe = 0", "Tabla 3.4(a)"))
        # la cabaña no tiene muros longitudinales: los faldones llegan al piso
        for t in r.tablas:
            th = next((k for k in DIRECCIONES if DIRECCIONES[k][1] in t.titulo), None)
            if th is None:
                continue
            normal = th in (0, 180)
            if t.titulo.startswith(("Estructura principal", "Recubrimientos", "Elementos secundarios")):
                quita = ("Muro de barlovento", "Muro de sotavento") if normal else ("Muros laterales",)
                t.filas = [f for f in t.filas if not str(f[0]).startswith(quita)]
                ab = self.abiertos()
                cerr = [m for m in ("y0", "y1") if m not in ab]
                nom = {"y0": "y = 0", "y1": "y = largo"}
                if normal:
                    if not cerr:
                        t.filas = [f for f in t.filas if not str(f[0]).startswith("Muros laterales")]
                    txt = "Testeros (triangulares)" if len(cerr) == 2 else f"Testero {nom[cerr[0]]} (triangular)" if cerr else ""
                    for f in t.filas:
                        f[0] = str(f[0]).replace("Muros laterales", txt)
                else:
                    mb, ms = ("y0", "y1") if th == 90 else ("y1", "y0")
                    t.filas = [f for f in t.filas if not (
                        (str(f[0]).startswith("Muro de barlovento") and mb in ab) or
                        (str(f[0]).startswith("Muro de sotavento") and ms in ab))]
                    for f in t.filas:
                        f[0] = str(f[0]).replace("Muro de barlovento", f"Testero de barlovento {nom[mb]} (triangular)") \
                            .replace("Muro de sotavento", f"Testero de sotavento {nom[ms]} (triangular)")
            elif t.titulo.startswith("Presiones por marco"):
                t.filas = [f for f in t.filas if not str(f[1]).startswith(("Columna", "Muros laterales"))]
                t.nota = (t.nota or "") + " En la cabaña tipo A cada marco es el par de vigas inclinadas (la «A»); " \
                                          "no hay columnas en los costados."
        # fuerzas en la base y en los pilotes
        filas = []
        for pat in r.patrones:
            Fx, Fy, Fz, Mx, My = self.fuerzas_base(pat.presion)
            V, C_, T_ = self.reacciones_pilotes(Fx, Fy, Fz, Mx, My)
            lim = lambda v: 0.0 if abs(v) < 1e-6 else v
            filas.append([pat.nombre, F(lim(Fx)), F(lim(Fy)), F(lim(Fz)), M(math.hypot(Mx, My)), F(V), F(C_), F(T_)])
        r.tablas.append(Tabla(
            titulo="Fuerzas de viento en la base y en los pilotes",
            columnas=["Patrón", f"Fx {UF}", f"Fy {UF}", f"Fz (levantamiento +) {UF}", f"Momento de volteo {UM}",
                      f"Cortante por pilote {UF}", f"Compresión máx. {UF}", f"Tensión máx. {UF}"],
            filas=filas, grupo="Estructura principal",
            nota=("Resultante de las presiones de la estructura principal sobre los dos faldones y los dos testeros; "
                  "momento respecto al centro de la base a nivel del terreno. Reparto en los pilotes como cabezal "
                  "rígido: cortante igual en todos y carga axial lineal con la distancia al centro. Sólo viento: "
                  "réstale el peso propio (0.9 CM) para revisar la tensión (levantamiento) en los pilotes y sus anclajes.")))
        if self.testeros_abiertos == "ninguno":
            r.advertencias.append(
                "Cabaña tipo A: se analizó como construcción cerrada a dos aguas sin muros longitudinales (los faldones "
                "llegan al piso). Los testeros de cristal se tratan como muros cerrados; si el cristal o las puertas "
                "pueden quedar abiertos o romperse (zona de huracán), elige «Testeros abiertos».")
        else:
            ab = {"y0": "el testero y = 0", "y1": "el testero y = largo", "ambos": "los dos testeros"}[self.testeros_abiertos]
            r.advertencias.append(
                f"Cabaña tipo A con {ab} abierto(s): sólo los dos faldones reciben viento por fuera; el testero abierto "
                "no tiene superficie y no lleva carga. La presión interior se tomó de la abertura (se ignora la "
                "captura de «Presión interior»). Revisa también el caso con los testeros cerrados: las dos "
                "condiciones pueden gobernar elementos distintos.")
        r.datos.append(("Testeros abiertos", {"ninguno": "ninguno (cerrados con cristal)", "y0": "y = 0", "y1": "y = largo",
                                              "ambos": "los dos (sólo los faldones son muros)"}[self.testeros_abiertos],
                        "Tabla 3.8"))
        if self.h_piso > 0:
            r.advertencias.append(
                f"Piso elevado {self.h_piso:.2f} m sobre pilotes: el manual no da coeficientes para el viento que "
                "pasa bajo el piso. Revisa el arriostramiento de los pilotes con el cortante de la tabla de la base y "
                "el levantamiento del piso de la terraza con la presión de techos aislados si queda volado.")
        dib = r.dibujo
        ab = self.abiertos()
        for th, dd in dib.get("dirs", {}).items():
            if th in (90, 270):
                mb, ms = ("y0", "y1") if th == 90 else ("y1", "y0")
                if mb in ab:
                    dd["MB"] = None
                if ms in ab:
                    dd["MS"] = None
            elif len(ab) == 2:
                dd["ML"] = []
        dib.update({"forma_a": True, "testeros_abiertos": sorted(self.abiertos()), "h_piso": self.h_piso, "altura": self.altura, "terraza": self.terraza,
                    "h_tapanco": self.h_tapanco, "largo_tapanco": self.largo_tapanco, "parteluces": self.parteluces,
                    "pilotes": [list(p) for p in self.pilotes()], "carga_muros": "presion", "muros_lineal": False})
        return r
