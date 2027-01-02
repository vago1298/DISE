"""Generador de PDF sin dependencias externas (fuentes estándar Helvetica y Symbol).

Admite texto con acentos (WinAnsiEncoding), letras griegas y símbolos matemáticos
(se dibujan con la fuente Symbol), tablas con ajuste de línea y diagramas vectoriales.
"""
import datetime
import zlib

# Anchos AFM de Helvetica (1/1000 em) para los códigos 32..126
_HELV = [278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278, 556, 556, 556, 556, 556,
         556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556, 1015, 667, 667, 722, 722, 667, 611, 778, 722, 278,
         500, 667, 556, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469,
         556, 333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500,
         278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584]

# Caracteres que se dibujan con la fuente Symbol: unicode -> código Symbol
_SYMBOL = {"α": 0x61, "β": 0x62, "γ": 0x67, "δ": 0x64, "η": 0x68, "θ": 0x71, "λ": 0x6C, "ν": 0x6E, "π": 0x70,
           "ζ": 0x7A, "ς": 0x56, "τ": 0x74, "φ": 0x66, "ϕ": 0x6A, "Ω": 0x57, "Δ": 0x44, "Σ": 0x53, "μ": 0x6D,
           "≤": 0xA3, "≥": 0xB3, "→": 0xAE, "√": 0xD6, "∞": 0xA5, "≈": 0xBB, "′": 0xA2, "Ө": 0x71, "ρ": 0x72, "Φ": 0x46, "σ": 0x73, "ε": 0x65, "Ψ": 0x59, "±": 0xB1, "Θ": 0x51, "Γ": 0x47, "Λ": 0x4C, "Π": 0x50}
_REEMPLAZOS = {"\u0304": "\u00af", "−": "-", "–": "-", "—": "-", "’": "'", "“": '"', "”": '"', "ᾱ": "α\u00af",
               "…": "...", "•": "\u00b7", "✓": "Sí", "×": "\u00d7", "Ẍ": "X''", "ẍ": "x''", "⇪": "", "Ẋ": "X'"}


def _limpiar(t):
    t = str(t)
    for a, b in _REEMPLAZOS.items():
        t = t.replace(a, b)
    return t


def _ancho_car(ch, negrita=False):
    if ch in _SYMBOL:
        return 600
    o = ord(ch)
    if 32 <= o <= 126:
        w = _HELV[o - 32]
    elif ch in "áéóúñÁÉÓÚÑüÜ¿¡":
        w = 556 if ch.islower() else 700
    elif ch in "íÍ":
        w = 278
    else:
        w = 556
    return w * (1.06 if negrita else 1.0)


def ancho_texto(t, tam, negrita=False):
    return sum(_ancho_car(c, negrita) for c in _limpiar(t)) * tam / 1000.0


def _runs(t):
    """Divide el texto en tramos (fuente, bytes)."""
    out = []
    for ch in _limpiar(t):
        if ch in _SYMBOL:
            f, b = "S", bytes([_SYMBOL[ch]])
        else:
            try:
                f, b = "T", ch.encode("cp1252")
            except UnicodeEncodeError:
                f, b = "T", b"?"
        if out and out[-1][0] == f:
            out[-1][1].extend(b)
        else:
            out.append([f, bytearray(b)])
    return out


def _esc(b):
    return bytes(b).replace(b"\\", b"\\\\").replace(b"(", b"\\(").replace(b")", b"\\)").decode("latin-1")


def _tam_jpeg(d):
    """(ancho, alto) de un JPEG leyendo el marcador SOF."""
    i = 2
    while i < len(d) - 9:
        if d[i] != 0xFF:
            i += 1
            continue
        m = d[i + 1]
        if m in (0xC0, 0xC1, 0xC2):
            return int.from_bytes(d[i + 7:i + 9], "big"), int.from_bytes(d[i + 5:i + 7], "big")
        if m in (0xD8, 0x01) or 0xD0 <= m <= 0xD7:
            i += 2
            continue
        i += 2 + int.from_bytes(d[i + 2:i + 4], "big")
    return 0, 0


def _png(d):
    """PNG de 8 bits (escala de grises, RGB, con o sin alfa, o paleta) sin entrelazar -> (ancho, alto, bytes RGB).
    El canal alfa se mezcla sobre fondo blanco."""
    if d[:8] != b"\x89PNG\r\n\x1a\n":
        return None
    i, idat, pal = 8, b"", None
    w = h = prof = tipo = inter = 0
    while i < len(d):
        n = int.from_bytes(d[i:i + 4], "big")
        t = d[i + 4:i + 8]
        c = d[i + 8:i + 8 + n]
        if t == b"IHDR":
            w, h = int.from_bytes(c[:4], "big"), int.from_bytes(c[4:8], "big")
            prof, tipo, inter = c[8], c[9], c[12]
        elif t == b"PLTE":
            pal = c
        elif t == b"IDAT":
            idat += c
        elif t == b"IEND":
            break
        i += 12 + n
    if prof != 8 or inter or tipo not in (0, 2, 3, 4, 6):
        return None
    bpp = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[tipo]
    raw = zlib.decompress(idat)
    est = w * bpp
    prev = bytearray(est)
    out = bytearray()
    pos = 0
    for _ in range(h):
        f = raw[pos]
        fila = bytearray(raw[pos + 1:pos + 1 + est])
        pos += 1 + est
        for x in range(est):
            a = fila[x - bpp] if x >= bpp else 0
            b = prev[x]
            if f == 1:
                fila[x] = (fila[x] + a) & 255
            elif f == 2:
                fila[x] = (fila[x] + b) & 255
            elif f == 3:
                fila[x] = (fila[x] + ((a + b) >> 1)) & 255
            elif f == 4:
                c_ = prev[x - bpp] if x >= bpp else 0
                pa, pb, pc = abs(b - c_), abs(a - c_), abs(a + b - 2 * c_)
                fila[x] = (fila[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c_)) & 255
        prev = fila
        if tipo == 2:
            out += fila
        elif tipo == 6:
            for x in range(0, est, 4):
                al = fila[x + 3]
                out += bytes((fila[x + k] * al + 255 * (255 - al)) // 255 for k in range(3))
        elif tipo == 0:
            for v in fila:
                out += bytes((v, v, v))
        elif tipo == 4:
            for x in range(0, est, 2):
                v = (fila[x] * fila[x + 1] + 255 * (255 - fila[x + 1])) // 255
                out += bytes((v, v, v))
        else:
            for v in fila:
                out += pal[3 * v:3 * v + 3] if pal and 3 * v + 3 <= len(pal) else b"\xff\xff\xff"
    return w, h, bytes(out)


def leer_imagen(ruta):
    """('jpg' | 'png', ancho, alto, datos) o None. Para PNG los datos son RGB sin comprimir."""
    try:
        d = open(ruta, "rb").read()
    except OSError:
        return None
    if d[:2] == b"\xff\xd8":
        w, h = _tam_jpeg(d)
        return ("jpg", w, h, d) if w else None
    p = _png(d)
    return ("png",) + p if p else None


def _rgb(hexcol):
    h = hexcol.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


class PDF:
    def __init__(self, ancho=612, alto=792, margen=42, titulo="Reporte", pie="", portada=False, logo=None):
        self.W, self.H, self.m = ancho, alto, margen
        self.portada = portada
        self.logo = leer_imagen(logo) if isinstance(logo, str) else logo
        self.paginas = []
        self.titulo = titulo
        self.pie = pie
        self.nueva_pagina()

    # --------------------------------------------------------------- bajo nivel
    def nueva_pagina(self):
        self.ops = []
        self.paginas.append(self.ops)
        self.y = self.H - self.m
        if len(self.paginas) > 1 or True:
            self._encabezado()

    TOTAL = "\u00a7TOT\u00a7"

    def _encabezado(self):
        if len(self.paginas) > 1 or not getattr(self, "portada", False):
            if getattr(self, "logo", None):
                self.imagen_en(self.logo, self.W - self.m - 34, self.H - 29, 34, 20)
            self.texto(self.m, self.H - 24, self.titulo, 8, color="#57606a")
            self.linea(self.m, self.H - 30, self.W - self.m, self.H - 30, "#d0d7de", 0.6)
        self.linea(self.m, 34, self.W - self.m, 34, "#d0d7de", 0.6)
        self.texto(self.m, 22, f"Página {len(self.paginas)} de {self.TOTAL}", 8, True, "#1c2430")
        pie = self.pie if ancho_texto(self.pie, 7) < self.W - 2 * self.m - 90 else self.pie[:110] + "..."
        self.texto(self.W - self.m - ancho_texto(pie, 7), 22, pie, 7, color="#57606a")
        self.y = self.H - self.m - 4

    def texto(self, x, y, t, tam=10, negrita=False, color="#000000"):
        r, g, b = _rgb(color)
        partes = [f"{r:.3f} {g:.3f} {b:.3f} rg BT {x:.2f} {y:.2f} Td"]
        for f, by in _runs(t):
            fn = "/F2" if (f == "T" and negrita) else ("/F1" if f == "T" else "/F3")
            partes.append(f"{fn} {tam} Tf ({_esc(by)}) Tj")
        partes.append("ET")
        self.ops.append(" ".join(partes))

    def linea(self, x1, y1, x2, y2, color="#000000", ancho=0.8):
        r, g, b = _rgb(color)
        self.ops.append(f"{r:.3f} {g:.3f} {b:.3f} RG {ancho} w {x1:.2f} {y1:.2f} m {x2:.2f} {y2:.2f} l S")

    def rect(self, x, y, w, h, relleno=None, borde=None):
        s = []
        if relleno:
            s.append("%.3f %.3f %.3f rg" % _rgb(relleno))
        if borde:
            s.append("%.3f %.3f %.3f RG 0.5 w" % _rgb(borde))
        op = "B" if relleno and borde else ("f" if relleno else "S")
        s.append(f"{x:.2f} {y:.2f} {w:.2f} {h:.2f} re {op}")
        self.ops.append(" ".join(s))

    def poligono(self, pts, relleno=None, borde=None):
        relleno = None if relleno == "none" else relleno
        borde = None if borde == "none" else borde
        s = []
        if relleno:
            s.append("%.3f %.3f %.3f rg" % _rgb(relleno))
        if borde:
            s.append("%.3f %.3f %.3f RG 0.8 w" % _rgb(borde))
        s.append(f"{pts[0][0]:.2f} {pts[0][1]:.2f} m " + " ".join(f"{x:.2f} {y:.2f} l" for x, y in pts[1:]) + " h")
        s.append("B" if relleno and borde else ("f" if relleno else "S"))
        self.ops.append(" ".join(s))

    # --------------------------------------------------------------- alto nivel
    def espacio(self, h):
        if self.y - h < self.m + 20:
            self.nueva_pagina()

    def envolver(self, t, ancho, tam, negrita=False):
        palabras = str(t).split(" ")
        lineas, act = [], ""
        for p in palabras:
            prueba = (act + " " + p).strip()
            if ancho_texto(prueba, tam, negrita) <= ancho or not act:
                act = prueba
            else:
                lineas.append(act)
                act = p
        lineas.append(act)
        return lineas

    def parrafo(self, t, tam=9.5, negrita=False, color="#000000", sangria=0, interlineado=1.35):
        for ln in self.envolver(t, self.W - 2 * self.m - sangria, tam, negrita):
            self.espacio(tam * interlineado)
            self.y -= tam * interlineado
            self.texto(self.m + sangria, self.y, ln, tam, negrita, color)

    def titulo_seccion(self, t, tam=13):
        self.espacio(90)
        self.y -= 10
        self.y -= tam
        self.texto(self.m, self.y, t, tam, True, "#1f4e79")
        self.y -= 5
        self.linea(self.m, self.y, self.W - self.m, self.y, "#1f4e79", 1.2)
        self.y -= 4

    def pares(self, filas, tam=9):
        """Lista (concepto, valor, referencia) en tres columnas."""
        w = self.W - 2 * self.m
        for f in filas:
            c1 = self.envolver(f[0], w * 0.56, tam)
            c3 = self.envolver(f[2] if len(f) > 2 else "", w * 0.22, tam - 1)
            n = max(len(c1), len(c3))
            self.espacio(n * tam * 1.3 + 2)
            for i in range(n):
                self.y -= tam * 1.3
                if i < len(c1):
                    self.texto(self.m, self.y, c1[i], tam)
                if i == 0 and len(f) > 1:
                    self.texto(self.m + w * 0.58, self.y, f[1], tam, True)
                if i < len(c3):
                    self.texto(self.m + w * 0.78, self.y, c3[i], tam - 1, color="#57606a")
            self.linea(self.m, self.y - 3, self.W - self.m, self.y - 3, "#eaeef2", 0.4)
            self.y -= 3

    def pasos(self, pasos, tam=9):
        w = self.W - 2 * self.m
        for texto, ref in pasos:
            c1 = self.envolver(texto, w * 0.74, tam)
            self.espacio(len(c1) * tam * 1.3 + 2)
            for i, ln in enumerate(c1):
                self.y -= tam * 1.3
                self.texto(self.m, self.y, ln, tam)
                if i == 0 and ref:
                    self.texto(self.m + w * 0.77, self.y, ref, tam - 1, color="#57606a")
            self.y -= 2

    def tabla(self, columnas, filas, tam=7.2, titulo=None, nota=None, color_enc="#1f4e79", colores=None):
        """colores: función (i_fila, j_col, valor) -> color del texto o None."""
        w = self.W - 2 * self.m
        n = len(columnas)
        # anchos proporcionales al contenido
        largos = []
        for j in range(n):
            mx = ancho_texto(columnas[j], tam, True) * 0.55
            for f in filas[:200]:
                if j < len(f):
                    mx = max(mx, min(ancho_texto(str(f[j]), tam), 170))
            largos.append(mx + 6)
        tot = sum(largos)
        anchos = [l / tot * w for l in largos]
        if titulo:
            self.espacio(70)
            self.y -= 14
            self.texto(self.m, self.y, titulo, 9.5, True, "#24292f")
            self.y -= 4

        def fila(vals, negrita=False, fondo=None):
            celdas = [self.envolver(str(v), anchos[j] - 4, tam, negrita) for j, v in enumerate(vals)]
            h = max(len(c) for c in celdas) * tam * 1.25 + 4
            ii = fila.i
            if self.y - h < self.m + 20:
                self.nueva_pagina()
                encabezado()
                fila.i = ii
            if fondo:
                self.rect(self.m, self.y - h, w, h, relleno=fondo)
            x = self.m
            for j, c in enumerate(celdas):
                yy = self.y - tam - 2
                for ln in c:
                    col = "#ffffff" if fondo == color_enc else ((colores(ii, j, vals[j]) if colores and ii >= 0 else None) or "#000000")
                    self.texto(x + 2, yy, ln, tam, negrita or (col != "#000000" and col != "#ffffff"), col)
                    yy -= tam * 1.25
                x += anchos[j]
            self.y -= h
            self.linea(self.m, self.y, self.m + w, self.y, "#d0d7de", 0.4)

        def encabezado():
            fila.i = -1
            fila(columnas, True, color_enc)

        encabezado()
        for i, f in enumerate(filas):
            fila.i = i
            fila(list(f) + [""] * (n - len(f)), fondo="#f6f8fa" if i % 2 else None)
        if nota:
            self.y -= 2
            self.parrafo("Nota: " + nota, 7.5, color="#57606a")

    def diagrama(self, prims, ancho_lienzo=1000, alto_lienzo=560):
        w = self.W - 2 * self.m
        esc = w / ancho_lienzo
        h = alto_lienzo * esc
        self.espacio(h + 10)
        y0 = self.y - h
        X = lambda x: self.m + x * esc
        Y = lambda y: y0 + (alto_lienzo - y) * esc
        self.rect(self.m, y0, w, h, borde="#d0d7de")
        import math
        for p in prims:
            if p[0] == "linea":
                self.linea(X(p[1]), Y(p[2]), X(p[3]), Y(p[4]), p[5], p[6] * esc * 1.5)
            elif p[0] == "poligono":
                self.poligono([(X(a), Y(b)) for a, b in p[1]], p[2], p[3])
            elif p[0] == "flecha":
                x1, y1, x2, y2 = X(p[1]), Y(p[2]), X(p[3]), Y(p[4])
                self.linea(x1, y1, x2, y2, p[5], 0.9)
                ang = math.atan2(y2 - y1, x2 - x1)
                s = 4.0
                pts = [(x2, y2), (x2 - s * math.cos(ang - 0.4), y2 - s * math.sin(ang - 0.4)),
                       (x2 - s * math.cos(ang + 0.4), y2 - s * math.sin(ang + 0.4))]
                self.poligono(pts, p[5], None)
            elif p[0] == "texto":
                tam = p[4] * esc * 1.25
                tw = ancho_texto(p[3], tam)
                dx = {"c": -tw / 2, "w": 0, "e": -tw}[p[6]]
                self.texto(X(p[1]) + dx, Y(p[2]) - tam / 3, p[3], tam, color=p[5])
        self.y = y0 - 8

    def _registrar(self, img):
        if not hasattr(self, "imagenes"):
            self.imagenes = []
        for k, im in enumerate(self.imagenes, 1):
            if im is img:
                return f"Im{k}"
        self.imagenes.append(img)
        return f"Im{len(self.imagenes)}"

    def imagen_en(self, img, x, y, ancho_max, alto_max):
        """Dibuja la imagen (de leer_imagen) dentro del recuadro, conservando la proporción. Devuelve (ancho, alto)."""
        if not img:
            return 0, 0
        _, w, h, _ = img
        esc = min(ancho_max / w, alto_max / h)
        aw, ah = w * esc, h * esc
        nombre = self._registrar(img)
        self.ops.append(f"q {aw:.2f} 0 0 {ah:.2f} {x:.2f} {y + (alto_max - ah) / 2:.2f} cm /{nombre} Do Q")
        return aw, ah

    def imagen(self, ruta, pie="", alto_max=330):
        """Inserta una imagen JPEG (figuras del manual) centrada, con pie de figura."""
        img = leer_imagen(ruta)
        if not img:
            return
        _, w, h, _ = img
        nombre = self._registrar(img)
        ancho = min(self.W - 2 * self.m, alto_max * w / h)
        alto = ancho * h / w
        self.espacio(alto + 26)
        x = (self.W - ancho) / 2
        self.y -= alto + 4
        self.ops.append(f"q {ancho:.2f} 0 0 {alto:.2f} {x:.2f} {self.y:.2f} cm /{nombre} Do Q")
        self.rect(x, self.y, ancho, alto, None, "#d0d7de")
        if pie:
            self.y -= 12
            self.texto((self.W - ancho_texto(pie, 8.5)) / 2, self.y, pie, 8.5, color="#57606a")
        self.y -= 8

    # --------------------------------------------------------------- salida
    def guardar(self, ruta):
        objs = []

        def add(s):
            objs.append(s if isinstance(s, bytes) else s.encode("latin-1"))
            return len(objs)

        f1 = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>")
        f2 = add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>")
        f3 = add("<< /Type /Font /Subtype /Type1 /BaseFont /Symbol >>")
        xobj = []
        for k, (fmt, w, h, im) in enumerate(getattr(self, "imagenes", []), 1):
            if fmt == "png":
                im, filtro = zlib.compress(im, 9), b"/FlateDecode"
            else:
                filtro = b"/DCTDecode"
            n = add(b"<< /Type /XObject /Subtype /Image /Width %d /Height %d /ColorSpace /DeviceRGB "
                    b"/BitsPerComponent 8 /Filter %s /Length %d >>\nstream\n" % (w, h, filtro, len(im)) + im + b"\nendstream")
            xobj.append(f"/Im{k} {n} 0 R")
        recursos_img = f" /XObject << {' '.join(xobj)} >>" if xobj else ""
        pages_id = len(objs) + 1 + 2 * len(self.paginas)
        kids = []
        for ops in self.paginas:
            data = zlib.compress("\n".join(ops).replace(self.TOTAL, str(len(self.paginas))).encode("latin-1"))
            c = add(b"<< /Length %d /Filter /FlateDecode >>\nstream\n" % len(data) + data + b"\nendstream")
            p = add(f"<< /Type /Page /Parent {pages_id} 0 R /MediaBox [0 0 {self.W} {self.H}] "
                    f"/Resources << /Font << /F1 {f1} 0 R /F2 {f2} 0 R /F3 {f3} 0 R >>{recursos_img} >> /Contents {c} 0 R >>")
            kids.append(p)
        add(f"<< /Type /Pages /Kids [{' '.join(f'{k} 0 R' for k in kids)}] /Count {len(kids)} >>")
        cat = add(f"<< /Type /Catalog /Pages {pages_id} 0 R >>")
        fecha = datetime.datetime.now().strftime("%Y%m%d%H%M%S")
        info = add(f"<< /Producer (MDOC Viento 2020) /Title ({_esc(self.titulo.encode('cp1252', 'replace'))}) "
                   f"/CreationDate (D:{fecha}) >>")
        out = bytearray(b"%PDF-1.4\n%\xe2\xe3\xcf\xd3\n")
        offs = []
        for i, o in enumerate(objs, 1):
            offs.append(len(out))
            out += b"%d 0 obj\n" % i + o + b"\nendobj\n"
        xref = len(out)
        out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objs) + 1)
        for o in offs:
            out += b"%010d 00000 n \n" % o
        out += (f"trailer\n<< /Size {len(objs) + 1} /Root {cat} 0 R /Info {info} 0 R >>\nstartxref\n{xref}\n%%EOF\n"
                ).encode("latin-1")
        with open(ruta, "wb") as fh:
            fh.write(out)
