"""Memoria de cálculo en PDF con formato de «aspectos estructurales, trayectoria de cargas y figuras explicadas».

Estructura (como el ejemplo que dio el usuario):
  encabezado con título, proyecto y una etiqueta con qh; cuatro tarjetas de resultados clave;
  1. parámetros del sitio y de la geometría (rejilla);  2. ecuaciones del MDOC con los valores en recuadros;
  3. figura W1 perfil de qz;  4. figura W2 presiones por dirección;  5. figura W3 planta y zonas;
  6. figura W4 fuerzas resultantes;  7. figura W5 trayectoria de cargas;  8. figura W6 combinaciones;
  9. resumen de patrones de carga;  10. tablas detalladas, figuras del manual y advertencias.
Cada figura lleva un recuadro «Explicación» con lo que significa para la estructura.
"""
import datetime
import math
import re

from . import diagramas, figuras
from .pdf import PDF, ancho_texto
from ..unidades import _MARCA

AZUL = "#1f6f9f"
OSCURO = "#0f1b2d"
ROJO = "#c62828"
AZUL_P = "#0b57b3"
VERDE = "#15803d"
GRIS = "#5b6675"
BORDE = "#d6dde6"
RESULTADO = re.compile(r"^[+\-−]?\d[\d .]*(?:[,/][ +\-−]*\d[\d .]*)*(?:\s*[A-Za-zñ°²³/·]+){0,2}$")


def _mayus(t):
    """Mayúsculas sin tocar las letras griegas ni los símbolos (θ, h̄, γ…)."""
    return "".join(c if c in "θγαδλσφρεηΔ" else c.upper() for c in t)


# ======================================================================= utilidades
def _valores(tabla, tipo):
    """Valores SI de las marcas ⟦P:…⟧ o ⟦W:…⟧ de una tabla sin formatear."""
    out = []
    for f in tabla.filas:
        for v in f:
            if isinstance(v, str):
                out += [float(m.group(2)) for m in _MARCA.finditer(v) if m.group(1) == tipo]
    return out


def _tablas(r, *prefijos):
    return [t for t in r.tablas if t.titulo.startswith(prefijos)]


def _extremo(r, tipo, *prefijos, signo=-1):
    v = [x for t in _tablas(r, *prefijos) for x in _valores(t, tipo)]
    if not v:
        return None
    return min(v) if signo < 0 else max(v)


def _dir(nombre_interno):
    m = re.search(r"(\d+)", nombre_interno)
    return int(m.group(1)) if m else None


class Memoria:
    def __init__(self, r, rf, meta, obj=None):
        self.r, self.rf, self.meta, self.obj = r, rf, meta or {}, obj
        self.u = rf.unidades
        self.dib = r.dibujo or {}
        autor = self.meta.get("autor") or ""
        self.doc = PDF(titulo=f"CFE MDOC 2020 · Diseño por viento – {rf.titulo}",
                       pie="MDOC Viento 2020 · CFE MDOC C.1.4 Diseño por Viento (2020)" + (f" · Elaboró: {autor}" if autor else ""),
                       portada=True, logo=self.meta.get("logo") or None)
        from ..combinaciones import nombres_patrones
        self.et = nombres_patrones([(p.nombre, p.descripcion) for p in r.patrones])
        try:
            from ..modelo3d import resultantes
            self.res = resultantes(r)
        except Exception:
            self.res = {}

    # ------------------------------------------------------------ formato
    def P(self, v):
        return "—" if v is None else self.u.texto("P", v)

    def W(self, v):
        return "—" if v is None else self.u.texto("W", v)

    def F(self, v):
        return "—" if v is None else self.u.texto("F", v)

    @property
    def ancho(self):
        return self.doc.W - 2 * self.doc.m

    # ------------------------------------------------------------ bloques de dibujo
    def caja_texto(self, x, y, w, lineas, tam, negrita=False, color="#1c2430", inter=1.32):
        for ln in lineas:
            y -= tam * inter
            self.doc.texto(x, y, ln, tam, negrita, color)
        return y

    def seccion(self, t, reserva=80):
        """Título de sección; reserva = alto del bloque que sigue, para no dejar el título solo al final de la página."""
        d = self.doc
        d.espacio(min(reserva, d.H - 2 * d.m - 60) + 30)
        d.y -= 16
        tam = 10.5 if ancho_texto(_mayus(t), 10.5, True) < self.ancho else 9
        d.texto(d.m, d.y, _mayus(t), tam, True, AZUL)
        d.y -= 5
        d.linea(d.m, d.y, d.W - d.m, d.y, "#c9d7e6", 0.8)
        d.y -= 6

    def explicacion(self, titulo, texto, color=AZUL, fondo="#f3f7fb"):
        d = self.doc
        w = self.ancho - 22
        lt = d.envolver(titulo, w, 8.6, True)
        lx = d.envolver(texto, w, 8.2)
        h = (len(lt) * 8.6 + len(lx) * 8.2) * 1.34 + 14
        d.espacio(h + 6)
        y0 = d.y - h
        d.rect(d.m, y0, self.ancho, h, relleno=fondo, borde="#dbe4ee")
        d.rect(d.m, y0, 3.2, h, relleno=color)
        y = self.caja_texto(d.m + 12, d.y - 4, w, lt, 8.6, True)
        self.caja_texto(d.m + 12, y, w, lx, 8.2)
        d.y = y0 - 8

    def figura(self, titulo, alto, dibujar):
        """Panel con título en mayúsculas pequeñas y el dibujo dentro (dibujar(x, y_inferior, w, h))."""
        d = self.doc
        d.espacio(alto + 26)
        y0 = d.y - alto - 22
        d.rect(d.m, y0, self.ancho, alto + 20, relleno="#ffffff", borde=BORDE)
        d.texto(d.m + 10, d.y - 13, _mayus(titulo), 7.4, True, "#1c2430")
        dibujar(d.m + 10, y0 + 6, self.ancho - 20, alto - 4)
        d.y = y0 - 8

    def flecha(self, x1, y1, x2, y2, color, ancho=0.9, s=3.6):
        d = self.doc
        d.linea(x1, y1, x2, y2, color, ancho)
        a = math.atan2(y2 - y1, x2 - x1)
        d.poligono([(x2, y2), (x2 - s * math.cos(a - 0.45), y2 - s * math.sin(a - 0.45)),
                    (x2 - s * math.cos(a + 0.45), y2 - s * math.sin(a + 0.45))], color, None)

    def recuadro(self, x, y, t, tam=8.4, color=AZUL_P, fondo="#eef6ff"):
        """Valor en un recuadro (como el resultado de una ecuación). Devuelve el ancho usado."""
        w = ancho_texto(t, tam, True) + 8
        self.doc.rect(x, y - 3, w, tam + 6, relleno=fondo, borde=color)
        self.doc.texto(x + 4, y, t, tam, True, color)
        return w

    # ------------------------------------------------------------ portada
    def portada(self):
        d, rf = self.doc, self.rf
        d.y = d.H - d.m + 6
        pill = f"qh = {self.P(self.r.qz_ref)}"
        wp = ancho_texto(pill, 8.5, True) + 18
        # logo de la empresa a la izquierda del título
        xl = d.m
        if d.logo:
            aw, _ = d.imagen_en(d.logo, d.m, d.y - 58, 82, 58)
            xl = d.m + aw + 12
        lt = d.envolver("CFE MDOC 2020 · DISEÑO POR VIENTO — ASPECTOS ESTRUCTURALES, TRAYECTORIA DE CARGAS Y "
                        "FIGURAS EXPLICADAS", d.W - d.m - wp - 20 - xl, 14.5, True)
        y = self.caja_texto(xl, d.y, self.ancho, lt, 14.5, True, "#111827", 1.25)
        if d.logo:
            y = min(y, d.y - 60)
        d.rect(d.W - d.m - wp, d.y - 24, wp, 18, relleno=AZUL_P)
        d.texto(d.W - d.m - wp + 9, d.y - 18.5, pill, 8.5, True, "#ffffff")
        y = self.caja_texto(d.m, y - 2, self.ancho, d.envolver(rf.titulo + " · " + self.refs(), self.ancho, 8.4), 8.4,
                            color=GRIS)
        m = self.meta
        fecha = m.get("fecha") or datetime.datetime.now().strftime("%d/%m/%Y %H:%M")
        linea = f"Proyecto: {m.get('proyecto') or '—'}  |  Ubicación: {m.get('ubicacion') or self.ciudad() or '—'}  |  " \
                f"Elaboró: {m.get('autor') or '—'}  |  Fecha: {fecha}"
        y = self.caja_texto(d.m, y - 2, self.ancho, d.envolver(linea, self.ancho, 8.4, True), 8.4, True, "#1c2430")
        d.y = y - 8
        d.linea(d.m, d.y, d.W - d.m, d.y, "#1c2430", 1.4)
        d.y -= 12
        self.tarjetas()

    def refs(self):
        return {"edificio": "Inciso 3.5.1, Tablas 3.3 a 3.8", "cabana_a": "Inciso 3.5.1, Tabla 3.4(a) γ ≥ 45°",
                "arco": "Inciso 3.5.4, Tabla 3.11", "techo_aislado": "Inciso 3.5.5, Tablas 3.12 a 3.14",
                "voladizo": "Inciso 3.5.6", "letrero": "Inciso 3.5.7, Fig 3.16", "silo": "Inciso 3.5.8",
                "claros_multiples": "Inciso 3.5.2, Tabla 3.9", "sierra": "Inciso 3.5.3, Tabla 3.10",
                "dinamico": "Capítulo 4, análisis dinámico"}.get(self.r.caso, "MDOC CFE 2020")

    def ciudad(self):
        s = getattr(self.obj, "sitio", None)
        return getattr(s, "ciudad", "") if s else ""

    def tarjetas(self):
        d = self.doc
        res = self.res
        pmin = min((v["pmin"] for v in res.values() if v.get("pmin") is not None), default=None)
        pmax = max((v["pmax"] for v in res.values() if v.get("pmax") is not None), default=None)
        lat = max(((math.hypot(v["F"][0], v["F"][1]), k) for k, v in res.items()), default=(None, None))
        lev = max((v["F"][2] for v in res.values()), default=None)
        s = getattr(self.obj, "sitio", None)
        hbar = getattr(self.obj, "hbar", None)
        nota1 = (f"VR = {s.VR:.0f} km/h · Cat. {s.categoria}" + (f" · h̄ = {hbar:.2f} m" if isinstance(hbar, (int, float)) else "")) if s else ""
        npat = len(self.r.patrones)
        cards = [("PRESIÓN DINÁMICA qh", self.P(self.r.qz_ref), AZUL_P, nota1),
                 ("SUCCIÓN NETA MÁXIMA", self.P(pmin) if pmin is not None else "No aplica", ROJO if pmin is not None else GRIS,
                  f"Empuje máx: {self.P(pmax)}" if pmax is not None else "análisis dinámico: fuerzas por nivel"),
                 ("CORTANTE BASAL MÁXIMO", self.F(lat[0]), "#111827",
                  (f"{self.et.get(lat[1], lat[1])} · " if lat[1] else "") + f"levantamiento {self.F(lev if lev and lev > 0 else 0.0)}"),
                 ("PATRONES Y COMBINACIONES", f"{npat} patrones", VERDE,
                  f"{3 * npat + 2} combinaciones NTC + 2 envolventes" if npat else "")]
        n, gap = 4, 8
        w = (self.ancho - gap * (n - 1)) / n
        h = 58
        d.espacio(h + 10)
        y0 = d.y - h
        for i, (et, val, col, nota) in enumerate(cards):
            x = d.m + i * (w + gap)
            d.rect(x, y0, w, h, relleno="#ffffff", borde=BORDE)
            d.texto(x + 8, d.y - 13, et, 6.4, True, GRIS)
            tam = 13 if ancho_texto(val, 13, True) < w - 14 else 10
            d.texto(x + 8, d.y - 31, val, tam, True, col)
            self.caja_texto(x + 8, d.y - 37, w - 14, d.envolver(nota, w - 14, 6.4)[:2], 6.4, color=GRIS, inter=1.25)
        d.y = y0 - 6

    # ------------------------------------------------------------ 1. parámetros
    def parametros(self):
        self.seccion("1. Parámetros del sitio, del viento y de la geometría")
        d = self.doc
        pares = []
        s = getattr(self.obj, "sitio", None)
        if s:
            pares += [("Ciudad / sitio", s.ciudad or "—"), ("Grupo de importancia", f"{s.grupo}"),
                      ("Velocidad regional VR", f"{s.VR:.1f} km/h"), ("Categoría de terreno", f"{s.categoria} (Tabla 2.1)"),
                      ("Altitud / temperatura", f"{s.altitud:g} msnm / {s.temperatura:g} °C"),
                      ("Topografía", s.topografia.tipo)]
        pares += [(a, str(b)) for a, b, _ in self.rf.datos]
        filas = [pares[i:i + 2] for i in range(0, len(pares), 2)]
        wl, wv = self.ancho * 0.19, self.ancho * 0.31
        for fila in filas:
            celdas = []
            for k, (a, b) in enumerate(fila):
                celdas.append((d.envolver(a, wl - 8, 7.8), d.envolver(b, wv - 8, 7.8, True)))
            h = max(max(len(a), len(b)) for a, b in celdas) * 7.8 * 1.3 + 8
            d.espacio(h)
            y0 = d.y - h
            for k, (a, b) in enumerate(celdas):
                x = d.m + k * (wl + wv)
                d.rect(x, y0, wl, h, relleno="#f6f8fb", borde=BORDE)
                d.rect(x + wl, y0, wv, h, relleno="#ffffff", borde=BORDE)
                self.caja_texto(x + 5, d.y - 2, wl, a, 7.8, color="#334155")
                self.caja_texto(x + wl + 5, d.y - 2, wv, b, 7.8, True)
            d.y = y0

    # ------------------------------------------------------------ 2. ecuaciones
    def ecuaciones(self):
        self.seccion("2. Ecuaciones del MDOC que gobiernan (velocidad, presión dinámica y presión interior)")
        d = self.doc
        pasos = self.rf.pasos
        wt = self.ancho * 0.70
        bloques = []
        for i, (t, ref) in enumerate(pasos, 1):
            t = str(t)
            res = None
            k = t.rfind("=")
            if k > 0 and len(t) - k < 30 and RESULTADO.match(t[k + 1:].strip()):
                t, res = t[:k + 1].rstrip(), t[k + 1:].strip()
            ln = d.envolver(f"{i}. {t}", wt - 14, 8)
            bloques.append((ln, res, ref))
        h_tit = 20
        d.espacio(h_tit + 40)
        d.y -= 4
        y_top = d.y
        d.texto(d.m + 10, d.y - 13, "EVALUACIÓN COMPLETA DE LA VELOCIDAD DE DISEÑO, LA PRESIÓN DINÁMICA Y LA PRESIÓN INTERIOR",
                7.6, True, AZUL)
        d.y -= h_tit
        inicio = len(d.paginas)
        tramos = []                       # (página, y_superior, y_inferior) para dibujar el marco al final
        y_ini = y_top
        for ln, res, ref in bloques:
            h = len(ln) * 8 * 1.32 + (14 if res and ancho_texto(ln[-1], 8) + ancho_texto(res, 8.4, True) > wt - 30 else 0) + 6
            if d.y - h < d.m + 24:
                tramos.append((len(d.paginas), y_ini, d.y - 4))
                d.nueva_pagina()
                y_ini = d.y
            y = self.caja_texto(d.m + 12, d.y, wt, ln, 8, color="#1c2430")
            if res:
                x = d.m + 12 + ancho_texto(ln[-1], 8) + 4
                if x + ancho_texto(res, 8.4, True) + 10 > d.m + wt:
                    x, y = d.m + 24, y - 14
                fin = "qz" in ln[-1] or "q(" in ln[-1] or "Cpi" in ln[-1]
                self.recuadro(x, y, res, 8.2, VERDE if fin else AZUL_P, "#effaf2" if fin else "#eef6ff")
            if ref:
                d.texto(d.W - d.m - 10 - ancho_texto(ref, 7.2), d.y - 9, f"({ref})", 7.2, color=GRIS)
            d.y = y - 6
        tramos.append((len(d.paginas), y_ini, d.y - 2))
        for pag, ya, yb in tramos:
            ops = d.paginas[pag - 1]
            r, g, b = (0.122, 0.435, 0.624)
            ops.insert(0, f"0.953 0.973 0.988 rg {d.m:.2f} {yb:.2f} {self.ancho:.2f} {ya - yb:.2f} re f")
            ops.append(f"{r:.3f} {g:.3f} {b:.3f} RG 0.9 w {d.m:.2f} {yb:.2f} {self.ancho:.2f} {ya - yb:.2f} re S")
        d.y -= 8
        del inicio
        if self.rf.advertencias:
            self.explicacion("Advertencias del cálculo:", "  •  ".join(self.rf.advertencias), "#b45309", "#fffbeb")

    # ------------------------------------------------------------ 3. W1 perfil de velocidad
    def perfil(self):
        s = getattr(self.obj, "sitio", None)
        if not s:
            return
        hbar = getattr(self.obj, "hbar", None) or getattr(self.obj, "H", None) or getattr(self.obj, "h", None) or 10.0
        H = max(getattr(self.obj, "h_cumbrera", 0) or 0, getattr(self.obj, "H", 0) or 0, hbar)
        zmax = max(12.0, 1.6 * H)
        self.seccion("3. Figura W1 — perfil de la presión dinámica qz y altura de referencia", 215)
        Frz = type(s).Frz_categoria
        try:
            q_ref = s.qz(hbar)
        except Exception:
            return
        f_ref = Frz(s.categoria, max(hbar, 0.1)) if not s.rugosidad else s.Frz(hbar)

        def qcat(cat, z):
            return q_ref * (Frz(cat, max(z, 0.1)) / f_ref) ** 2

        def dibujar(x, y, w, h):
            d = self.doc
            wg = w * 0.58
            gx, gy, gw, gh = x + 34, y + 22, wg - 44, h - 34
            zs = [zmax * i / 40 for i in range(41)]
            qs_all = [qcat(c, z) for c in (1, 2, 3, 4) for z in zs]
            qmax = max(qs_all) * 1.08
            X = lambda q: gx + gw * q / qmax
            Y = lambda z: gy + gh * z / zmax
            d.rect(gx, gy, gw, gh, relleno="#fbfdff", borde=BORDE)
            for k in range(5):
                zz = zmax * k / 4
                d.linea(gx, Y(zz), gx + gw, Y(zz), "#e7edf4", 0.4)
                d.texto(gx - 26, Y(zz) - 2.5, f"{zz:.0f} m", 6.2, color=GRIS)
                qq = qmax * k / 4
                d.texto(X(qq) - 8, gy - 9, self.u.numero("P", qq), 6.2, color=GRIS)
            d.texto(gx + gw / 2 - 40, gy - 18, f"qz ({self.u.nombre('P')})", 6.6, True, GRIS)
            for c in (1, 2, 3, 4):
                pts = [(X(qcat(c, z)), Y(z)) for z in zs]
                col = AZUL_P if c == s.categoria else "#9aa8b8"
                for a, b in zip(pts, pts[1:]):
                    d.linea(a[0], a[1], b[0], b[1], col, 1.6 if c == s.categoria else 0.6)
                d.texto(pts[-1][0] - 22, pts[-1][1] - 9, f"Cat. {c}", 6.2, c == s.categoria, col)
            xh, yh = X(q_ref), Y(hbar)
            d.linea(gx, yh, xh, yh, AZUL_P, 0.6)
            d.linea(xh, gy, xh, yh, AZUL_P, 0.6)
            lab = f"h̄ = {hbar:.2f} m → qz = {self.P(q_ref)}"
            d.rect(xh + 4, yh - 4, ancho_texto(lab, 6.6, True) + 6, 11, relleno=OSCURO)
            d.texto(xh + 7, yh - 0.5, lab, 6.6, True, "#ffffff")
            # esquema: la estructura con flechas que crecen con la altura
            sx, sw = x + wg + 18, w - wg - 24
            base = y + 14
            esc = (h - 30) / zmax
            ha = getattr(self.obj, "h_alero", None)
            hc = getattr(self.obj, "h_cumbrera", None)
            bx0, bx1 = sx + sw * 0.45, sx + sw * 0.85
            d.linea(sx, base, sx + sw, base, "#1c2430", 1)
            if ha is not None and hc is not None:
                pts = [(bx0, base + esc * (ha if not self.dib.get("forma_a") else ha)), ((bx0 + bx1) / 2, base + esc * hc),
                       (bx1, base + esc * ha), (bx1, base), (bx0, base)]
                if not self.dib.get("forma_a"):
                    pts = [(bx0, base)] + pts
                d.poligono(pts, "#eef4fb", "#1c2430")
            else:
                d.rect(bx0, base, bx1 - bx0, esc * H, relleno="#eef4fb", borde="#1c2430")
            for k in range(1, 7):
                z = H * k / 6.5
                L = (sw * 0.36) * qcat(s.categoria, z) / max(q_ref, 1e-9) * 0.75
                self.flecha(bx0 - 4 - L, base + esc * z, bx0 - 4, base + esc * z, AZUL_P, 0.8)
            d.texto(sx, base + esc * H + 10, f"VR = {s.VR:.0f} km/h · Cat. {s.categoria}", 6.8, True, AZUL_P)
            d.linea(bx1 + 6, base, bx1 + 6, base + esc * H, GRIS, 0.5)
            d.texto(bx1 + 9, base + esc * H / 2, f"{H:.2f} m", 6.4, color=GRIS)
        self.figura("Figura W1 — perfil de qz(z) por categoría de terreno y altura de referencia h̄ (MDOC 2.3, ec. 3.1)",
                    190, dibujar)
        cat_txt = {1: "terreno abierto o costa", 2: "terreno con pocas obstrucciones", 3: "zona suburbana o industrial",
                   4: "centro de ciudad"}.get(s.categoria, "")
        self.explicacion(
            "Explicación (exposición y altura):",
            f"La velocidad del viento crece con la altura sobre el terreno según el factor de exposición Frz "
            f"(Tabla 2.2). El sitio es categoría {s.categoria} ({cat_txt}); la presión dinámica se evalúa a la altura de "
            f"referencia h̄ = {hbar:.2f} m y vale qz = {self.P(q_ref)}. Pasar a una categoría más abierta (número menor) "
            "aumenta qz y, en la misma proporción, todas las presiones de muros y cubierta, las cargas en largueros, "
            "los momentos en columnas y la tensión en las anclas. Por eso la categoría de terreno debe elegirse con el "
            "entorno real en cada dirección del viento.")

    # ------------------------------------------------------------ 4. W2 diagramas por dirección
    def presiones(self):
        dirs = diagramas.direcciones(self.r)
        if not self.r.dibujo:
            return
        self.seccion("4. Figura W2 — presiones netas de diseño en cada dirección del viento", self.ancho * 0.78 * 0.56 + 40)
        for th in (dirs or [None]):
            d = self.doc
            prims = diagramas.generar(self.rf, th, self.u)
            wd = self.ancho * 0.78
            alto = wd * 560 / 1000
            d.espacio(alto + 40)
            y0 = d.y - alto - 26
            d.rect(d.m, y0, self.ancho, alto + 24, relleno="#ffffff", borde=BORDE)
            d.texto(d.m + 10, d.y - 13, (f"Figura W2 — θ = {th}°: presiones netas pz = (Cpe·KA·KL − Cpi)·qz"
                                         if th is not None else "Figura W2 — presiones de diseño").upper(), 7.4, True, "#1c2430")
            d.y -= 18
            m0 = d.m
            d.m = m0 + (self.ancho - wd) / 2
            W0 = d.W
            d.W = W0 - (self.ancho - wd) / 2
            esp = d.espacio
            d.espacio = lambda h: None          # el panel ya reservó su lugar: no cambiar de página a la mitad
            try:
                d.diagrama(prims)
            finally:
                d.espacio = esp
                d.m, d.W = m0, W0
            d.y = y0 - 8
            self.explicacion(*self.texto_direccion(th), color=ROJO if th in (90, 270) else AZUL, fondo="#fff7f7" if th in (90, 270) else "#f3f7fb")

    def texto_direccion(self, th):
        dd = (self.dib.get("dirs") or {}).get(th) or {}
        pats = [p for p in self.r.patrones if _dir(p.nombre) == th] if th is not None else self.r.patrones
        ps = [self.res[p.nombre] for p in pats if p.nombre in self.res and self.res[p.nombre].get("pmin") is not None]
        pmin = min((v["pmin"] for v in ps), default=None)
        pmax = max((v["pmax"] for v in ps), default=None)
        partes = []
        if th is not None:
            normal = th in (0, 180)
            partes.append(f"Con el viento a θ = {th}° ({'normal' if normal else 'paralelo'} a la cumbrera) se revisan "
                          f"{len(pats)} patrones: los casos de cubierta 1 y 2 y cada presión interior Cpi.")
        if isinstance(dd.get("MB"), (int, float)) and not (self.dib.get("forma_a") and th in (0, 180)):
            nom = "testero" if self.dib.get("forma_a") else "muro"
            partes.append(f"El {nom} de barlovento recibe empuje de {self.P(dd['MB'])}" +
                          (f" y el de sotavento {self.P(dd['MS'])}." if isinstance(dd.get("MS"), (int, float)) else "."))
        techo = [z for z in dd.get("techo", []) if isinstance(z, (list, tuple)) and len(z) >= 5 and z[1] is not None]
        if techo:
            z = min(techo, key=lambda z: min(z[3], z[4]))
            partes.append(f"En la cubierta la succión mayor es {self.P(min(z[3], z[4]))} en la zona de {z[1]:.2f} a "
                          f"{z[2]:.2f} m desde la arista de barlovento: ahí trabajan más los largueros, sus clips y los "
                          "tornillos de la lámina.")
        if pmin is not None:
            partes.append(f"En toda la envolvente la presión neta va de {self.P(pmin)} (succión) a {self.P(pmax)} (empuje).")
        if self.dib.get("forma_a") and th in (90, 270):
            partes.append("En la cabaña tipo A los faldones llegan al piso, así que con el viento paralelo a la cumbrera "
                          "toda la «A» queda en succión y el levantamiento lo resisten los pilotes y sus anclas.")
        if not partes:
            partes.append("El diagrama muestra la distribución de presiones netas del caso.")
        return (f"Explicación (θ = {th}°):" if th is not None else "Explicación:"), " ".join(partes)

    # ------------------------------------------------------------ 5. W3 planta
    def planta(self):
        dib = self.dib
        cerrada = dib.get("tipo") in ("edificio", "arco")
        lado = "faldón" if dib.get("forma_a") else ("muro largo" if cerrada else "borde largo")
        A = dib.get("ancho") or dib.get("d")
        L = dib.get("largo") or dib.get("b")
        if not (isinstance(A, (int, float)) and isinstance(L, (int, float)) and A > 0 and L > 0):
            return
        self.seccion("5. Figura W3 — planta: direcciones del viento, zonas de la cubierta y marcos", 225)
        d0 = (dib.get("dirs") or {}).get(0) or {}
        techo = [z for z in d0.get("techo", []) if isinstance(z, (list, tuple)) and len(z) >= 5 and z[1] is not None]
        ejes = dib.get("ejes_y") or []

        def dibujar(x, y, w, h):
            d = self.doc
            wp = w * 0.60
            esc = min((wp - 70) / A, (h - 50) / L)
            px, py = x + 50, y + 26
            X = lambda u: px + u * esc
            Y = lambda v: py + v * esc
            cols = ["#fde2e2", "#fff1d6", "#e3f2fd", "#e8f5e9", "#f3e5f5"]
            for i, z in enumerate(techo):
                a, b = max(0.0, z[1]), min(A, z[2])
                if b > a:
                    d.rect(X(a), Y(0), (b - a) * esc, L * esc, relleno=cols[i % len(cols)])
                    t = f"{self.u.numero('P', min(z[3], z[4]))}"
                    d.texto((X(a) + X(b)) / 2 - ancho_texto(t, 6) / 2, Y(L) - 9, t, 6, True, ROJO)
            d.rect(X(0), Y(0), A * esc, L * esc, borde="#1c2430")
            if dib.get("techo") in ("dos_aguas", "cuatro_aguas") or dib.get("forma_a") or dib.get("tipo") == "arco":
                for k in range(0, 40, 2):
                    y1, y2 = L * k / 40, L * (k + 1) / 40
                    d.linea(X(A / 2), Y(y1), X(A / 2), Y(y2), AZUL_P, 0.6)
                d.texto(X(A / 2) + 3, Y(L / 2), "cumbrera", 6.2, color=AZUL_P)
            for k, yv in enumerate(ejes):
                d.linea(X(0), Y(yv), X(A), Y(yv), "#475569", 0.5)
                d.rect(X(0) - 2, Y(yv) - 2, 4, 4, relleno="#1c2430")
                d.rect(X(A) - 2, Y(yv) - 2, 4, 4, relleno="#1c2430")
            for k in range(4):
                yy = Y(L * (k + 0.5) / 4)
                self.flecha(X(0) - 36, yy, X(0) - 6, yy, ROJO, 1.0)
            d.texto(X(0) - 46, Y(L) + 4, "θ = 0°", 6.8, True, ROJO)
            for k in range(4):
                xx = X(A * (k + 0.5) / 4)
                self.flecha(xx, Y(0) - 22, xx, Y(0) - 4, AZUL_P, 1.0)
            d.texto(X(A) + 4, Y(0) - 16, "θ = 90°", 6.8, True, AZUL_P)
            d.texto(X(0), Y(L) + 6, f"Claro x = {A:.2f} m", 6.6, True, "#1c2430")
            d.texto(X(A) + 4, Y(L / 2), f"Largo y = {L:.2f} m", 6.6, True, "#1c2430")
            # resumen
            rx, rw = x + wp + 12, w - wp - 14
            d.rect(rx, y + 4, rw, h - 8, relleno="#f8fafc", borde=BORDE)
            ty = y + h - 18
            d.texto(rx + 8, ty, "RESUMEN DE DIRECCIONES", 7, True, AZUL)
            lineas = [f"θ = 0° / 180°: viento normal a la cumbrera; pega en el {lado} ({L:.2f} m de frente).",
                      f"θ = 90° / 270°: viento paralelo a la cumbrera; pega en el {'testero' if cerrada else 'borde corto'} ({A:.2f} m de frente).",
                      (f"Marcos: {len(ejes)} ejes en y = {', '.join(f'{e:g}' for e in ejes[:9])} m." if ejes else
                       "Sin ejes de marcos capturados (crujías)."),
                      "Colores: zonas de la cubierta con θ = 0° y su presión neta (caso 1)."]
            ty -= 4
            for ln in lineas:
                ty = self.caja_texto(rx + 8, ty, rw - 14, d.envolver("• " + ln, rw - 14, 6.8), 6.8, color="#334155") - 2
        self.figura("Figura W3 — planta con las direcciones del viento, zonas de la cubierta (θ = 0°) y ejes de marcos",
                    200, dibujar)
        self.explicacion(
            "Explicación (direcciones ortogonales y áreas tributarias):",
            f"El viento se revisa en las dos direcciones principales y en sus opuestas. Con θ = 0° el viento pega en el "
            f"{lado} ({L:.2f} m) y carga los marcos transversales con presión en el muro de barlovento y succión en la "
            "cubierta; rige la flexión de vigas y columnas de los marcos. Con θ = 90° pega en el testero: las zonas de "
            "succión más fuerte quedan en los primeros marcos de barlovento y rigen los contraventeos longitudinales, los "
            "largueros cerca del borde y la flexión de las columnas en su eje débil. Cada marco recibe la carga de la mitad "
            "de la crujía a cada lado; los de orilla, sólo la mitad.")

    # ------------------------------------------------------------ 6. W4 fuerzas resultantes
    def fuerzas(self):
        res = [(self.et.get(p.nombre, p.nombre), self.res[p.nombre]["F"]) for p in self.r.patrones if p.nombre in self.res]
        if not res:
            return
        self.seccion("6. Figura W4 — fuerzas resultantes del viento sobre la envolvente por patrón",
                     max(120, 22 + 11 * min(24, len(res))) + 25)
        res = res[:24]
        fmax = max(max(math.hypot(F[0], F[1]), abs(F[2])) for _, F in res) or 1.0

        def dibujar(x, y, w, h):
            d = self.doc
            fila = (h - 22) / len(res)
            lx, bw = x + 112, (w - 112 - 70) / 2
            d.texto(lx, y + h - 6, "Cortante lateral √(Fx² + Fy²)", 6.8, True, AZUL_P)
            d.texto(lx + bw + 35, y + h - 6, "Fuerza vertical Fz (+ levantamiento)", 6.8, True, ROJO)
            for i, (n, F) in enumerate(res):
                yy = y + h - 18 - (i + 1) * fila + fila * 0.2
                d.texto(x, yy + 1, n, 6.2, color="#1c2430")
                fh = math.hypot(F[0], F[1])
                d.rect(lx, yy, bw * fh / fmax, fila * 0.62, relleno="#3b82f6")
                d.texto(lx + bw * fh / fmax + 3, yy + 1, self.u.numero("F", fh), 6, color=AZUL_P)
                x0 = lx + bw + 35
                fz = F[2]
                col = ROJO if fz > 0 else "#64748b"
                d.rect(x0, yy, bw * abs(fz) / fmax, fila * 0.62, relleno=col)
                d.texto(x0 + bw * abs(fz) / fmax + 3, yy + 1, self.u.numero("F", fz), 6, color=col)
        self.figura(f"Figura W4 — resultante del viento por patrón ({self.u.F}); Fz positiva = levantamiento",
                    max(120, 22 + 11 * len(res)), dibujar)
        g = max(res, key=lambda r: math.hypot(r[1][0], r[1][1]))
        lev = max(res, key=lambda r: r[1][2])
        self.explicacion(
            "Explicación (por qué importa la resultante):",
            f"Las barras suman la presión de cada parte de la envolvente por su área. El mayor cortante lateral es "
            f"{self.F(math.hypot(g[1][0], g[1][1]))} con el patrón {g[0]}: es la fuerza que deben llevar a la "
            "cimentación los marcos, contraventeos y anclas. " +
            (f"El mayor levantamiento es {self.F(lev[1][2])} con {lev[0]}; si el peso propio (0.9 CM) es menor, las "
             "anclas y la cimentación trabajan a tensión y los elementos de la cubierta invierten su flexión."
             if lev[1][2] > 0 else "En ningún patrón la cubierta se levanta en conjunto, pero revisa las zonas locales."))

    # ------------------------------------------------------------ 7. W5 trayectoria de cargas
    def trayectoria(self):
        r = self.r
        self.seccion("7. Figura W5 — trayectoria completa de la carga de viento y efecto en cada elemento", 200)
        rec = _extremo(r, "P", "Recubrimientos")
        lc = _extremo(r, "W", "Cargas en largueros de cubierta")
        mar = _extremo(r, "W", "Presiones por marco")
        col = _extremo(r, "W", "Cargas en columnas", "Columnas de muros")
        lm = _extremo(r, "W", "Cargas en largueros de muro")
        mb = _extremo(r, "P", "Recubrimientos", signo=1)
        lev = max((v["F"][2] for v in self.res.values()), default=None)
        lat = max((math.hypot(v["F"][0], v["F"][1]) for v in self.res.values()), default=None)
        fila_a = [("1. Lámina / recubrimiento", f"p = {self.P(rec)}", "succión local con KL"),
                  ("2. Largueros de cubierta", f"w = {self.W(lc)}" if lc is not None else "w = p × separación", "flexión invertida"),
                  ("3. Vigas de los marcos", f"w = {self.W(mar)}" if mar is not None else "pz × crujía", "patín inferior a compresión"),
                  ("4. Columnas y conexiones", "tensión en la placa", "rodilla y cumbrera"),
                  ("5. Anclas y cimentación", f"Fz = {self.F(lev if lev and lev > 0 else 0.0)}", "levantamiento total")]
        fila_b = [("1. Muro / recubrimiento", f"p = {self.P(mb)}", "empuje en barlovento"),
                  ("2. Largueros de muro", f"w = {self.W(lm)}" if lm is not None else "w = p × separación", "flexión eje fuerte"),
                  ("3. Columnas de muro", f"w = {self.W(col)}" if col is not None else "pz × ancho tributario", "flexión y cortante"),
                  ("4. Marcos y contraventeo", "cortante de entrepiso", "lleva la carga lateral"),
                  ("5. Base y cimentación", f"V = {self.F(lat)}", "cortante y volteo")]

        def bloque(x, y, w, h, titulo, filas, color, fondo):
            d = self.doc
            d.rect(x, y, w, h, relleno=fondo, borde="#e5c7c7" if color == ROJO else "#c7d7ea")
            d.texto(x + 6, y + h - 11, titulo, 6.9, True, color)
            n = len(filas)
            gap = 12
            bw = (w - 12 - gap * (n - 1)) / n
            for i, (t, v, nota) in enumerate(filas):
                bx = x + 6 + i * (bw + gap)
                by = y + 8
                bh = h - 26
                d.rect(bx, by, bw, bh, relleno="#ffffff", borde=color)
                d.rect(bx, by + bh - 12, bw, 12, relleno=color)
                d.texto(bx + 3, by + bh - 9, t, 5.9, True, "#ffffff")
                yy = self.caja_texto(bx + 3, by + bh - 14, bw - 6, d.envolver(v, bw - 6, 6.4, True)[:2], 6.4, True, "#1c2430")
                self.caja_texto(bx + 3, yy, bw - 6, d.envolver(nota, bw - 6, 5.9)[:2], 5.9, color=GRIS)
                if i < n - 1:
                    self.flecha(bx + bw + 1, by + bh / 2, bx + bw + gap - 1, by + bh / 2, color, 0.9, 3)

        def dibujar(x, y, w, h):
            hb = (h - 10) / 2
            bloque(x, y + hb + 10, w, hb, "A. CARGA VERTICAL: SUCCIÓN Y LEVANTAMIENTO (rige 0.9 CM + 1.1 W)", fila_a, ROJO, "#fff6f6")
            bloque(x, y, w, hb, "B. CARGA LATERAL: MUROS AL TERRENO (rige 1.1 CM + 1.1 CVI + 1.1 W)", fila_b, AZUL_P, "#f2f7fd")
        self.figura("Figura W5 — trayectoria de la carga de viento por la estructura", 170, dibujar)
        self.explicacion(
            "Explicación (dos mecanismos que hay que revisar):",
            "• Levantamiento: en estructuras ligeras la succión de la cubierta es mayor que el peso propio, así que la "
            "flexión de largueros y vigas se invierte y su patín inferior, que no tiene arriostramiento, queda a compresión "
            "(revisa pandeo lateral-torsional y tensores). Las placas de las columnas y las anclas trabajan a tensión y la "
            "cimentación necesita peso o capacidad a tensión.  • Carga lateral: la presión de los muros pasa de la lámina a "
            "los largueros de muro, a las columnas y a los marcos o contraventeos, y llega a la base como cortante y momento "
            "de volteo. Cada eslabón se diseña con la carga de su propia área tributaria (KA y KL).")

    # ------------------------------------------------------------ 8. W6 combinaciones
    def combinaciones(self):
        pats = [p for p in self.r.patrones if p.nombre in self.res]
        if not pats:
            return
        self.seccion("8. Figura W6 — combinaciones NTC y la parte de viento de cada una",
                     min(500, max(120, 20 + 8.6 * min(36, 2 * len(pats)))) + 25)
        from ..combinaciones import nombres_usuario
        nombres = [self.et.get(p.nombre, p.nombre) for p in pats]
        org = {self.et.get(p.nombre, p.nombre): p.nombre for p in pats}
        desc = {self.et.get(p.nombre, p.nombre): p.descripcion for p in pats}
        filas = []
        for p, n in zip(pats, nombres):
            fa, es, se = nombres_usuario(n, nombres, desc, org)
            F = self.res[p.nombre]["F"]
            filas.append((fa, 1.1 * math.hypot(F[0], F[1]), "f"))
            filas.append((es, 1.1 * F[2], "e"))
        filas = filas[:36]
        vmax = max(abs(v) for _, v, _ in filas) or 1.0

        def dibujar(x, y, w, h):
            d = self.doc
            fila = (h - 18) / len(filas)
            lx, bw = x + 150, w - 150 - 70
            for i, (n, v, t) in enumerate(filas):
                yy = y + h - 14 - (i + 1) * fila + fila * 0.2
                d.texto(x, yy + 1, n, 6, color="#1c2430")
                col = "#2563eb" if t == "f" else (ROJO if v > 0 else "#64748b")
                d.rect(lx, yy, bw * abs(v) / vmax, fila * 0.62, relleno=col)
                d.texto(lx + bw * abs(v) / vmax + 3, yy + 1, self.u.numero("F", v), 5.8, color=col)
            d.texto(lx, y + h - 6, "Azul: FALLA, 1.1 × cortante lateral del viento.  Rojo: ESTABILIDAD, 1.1 × levantamiento del viento.",
                    6.4, True, GRIS)
        self.figura(f"Figura W6 — parte de viento de cada combinación ({self.u.F})", max(120, 20 + 8.6 * len(filas)), dibujar)
        self.doc.tabla(["Combinación", "Factores", "Uso"], [
            ["1.3 CM + 1.5 CVM", "1.3 muerta + 1.5 viva máxima (grupo A: 1.5 / 1.7)", "Gravedad, resistencia"],
            ["V… FALLA …", "1.1 CM + 1.1 CVI + 1.1 W (una por patrón)", "Resistencia con viento"],
            ["ESTABILIDAD V…", "0.9 CM + 1.1 W (una por patrón)", "Levantamiento, volteo y anclas"],
            ["SERVICIO V… / GRAVEDAD", "CM + CVI + W  /  CM + CVM", "Flechas y desplazamientos"],
            ["ENV DISEÑO / ENV SERVICIO", "Envolventes", "Diseño y revisión"]], 7.4, color_enc=OSCURO)
        self.explicacion(
            "Explicación (resistencia contra estabilidad):",
            "Las combinaciones de FALLA juntan el viento con la carga muerta y la viva instantánea y rigen la resistencia "
            "de vigas, columnas y conexiones. Las de ESTABILIDAD usan sólo 0.9 de la carga muerta, porque el peso ayuda: "
            "rigen el levantamiento de la cubierta, la tensión en las anclas y el volteo. Las de SERVICIO (factor 1.0) se usan "
            "para flechas y desplazamientos. El programa crea todas en SAP2000/ETABS con estos nombres y sus envolventes.")

    # ------------------------------------------------------------ 9. resumen de casos
    def resumen(self):
        if not self.r.patrones:
            return
        self.seccion("9. Resumen de los patrones de carga de viento (nombres en SAP2000 / ETABS)")
        rx = re.compile(r"Cpi\s*=\s*([+\-−]?\d+(?:\.\d+)?)")
        filas = []
        for p in self.r.patrones:
            v = self.res.get(p.nombre, {})
            F = v.get("F", [None] * 3)
            th = _dir(p.nombre)
            mc = rx.search(p.descripcion)
            caso = re.search(r"caso (\d)", p.descripcion)
            filas.append([self.et.get(p.nombre, p.nombre), f"{th}°" if th is not None else "—",
                          caso.group(1) if caso else "—", mc.group(1) if mc else "—",
                          "—" if v.get("pmax") is None else self.u.numero("P", v["pmax"]),
                          "—" if v.get("pmin") is None else self.u.numero("P", v["pmin"]),
                          "—" if F[0] is None else self.u.numero("F", F[0]),
                          "—" if F[1] is None else self.u.numero("F", F[1]),
                          "—" if F[2] is None else self.u.numero("F", F[2]), p.descripcion])

        def color(i, j, val):
            if j in (4, 5, 6, 7, 8) and isinstance(val, str) and val not in ("—", ""):
                try:
                    x = float(val.replace(" ", "").replace("−", "-"))
                except ValueError:
                    return None
                return ROJO if x < 0 else AZUL_P if x > 0 else None
            return None
        self.doc.tabla(["Patrón", "θ", "Caso cub.", "Cpi", f"p máx {self.u.nombre('P')}", f"p mín {self.u.nombre('P')}",
                        f"Fx {self.u.F}", f"Fy {self.u.F}", f"Fz {self.u.F}", "Descripción"], filas, 6.8,
                       color_enc=OSCURO, colores=color,
                       nota="p máx / p mín: presión neta extrema sobre la envolvente en el patrón (azul empuje, rojo succión). "
                            "Fx, Fy, Fz: resultante del viento (Fz positiva = levantamiento).")

    # ------------------------------------------------------------ 10. detalle
    def detalle(self, incluir):
        self.seccion("10. Tablas de presiones y fuerzas de diseño (detalle)")
        for t in self.rf.tablas:
            if incluir and t.grupo not in incluir:
                continue
            self.doc.tabla(t.columnas, t.filas, titulo=t.titulo, nota=t.nota, color_enc=OSCURO)
        figs = figuras.de_resultado(self.rf)
        if figs:
            self.seccion("Figuras del manual")
            for f, t in figs:
                self.doc.imagen(f, t + " (MDOC CFE 2020)")

    def generar(self, ruta, incluir=None):
        for paso in (self.portada, self.parametros, self.ecuaciones, self.perfil, self.presiones, self.planta,
                     self.fuerzas, self.trayectoria, self.combinaciones, self.resumen):
            paso()
        self.detalle(incluir)
        self.doc.guardar(ruta)
        return ruta
