"""Largueros de muro (girts): carga lineal w = pz × ancho tributario vertical.

Los largueros corren horizontalmente entre columnas. Se suponen apoyos del forro en la base
(z = 0) y en el alero o la cubierta, de modo que cada larguero toma la mitad del espacio a cada lado.
"""
from . import coeficientes as C
from .resultado import Tabla
from .unidades import P, W, UP, UW

SEP_DEFECTO = 1.5


def separacion(h_ref, n=0, sep=0.0):
    """Separación vertical: con n largueros entre la base y h_ref, s = h_ref/(n + 1); si no, sep (o 1.5 m)."""
    if n and n > 0 and h_ref > 0:
        return h_ref / (int(n) + 1)
    return sep if sep and sep > 0 else SEP_DEFECTO


def niveles(Hmax, s):
    """[(z, z_inf, z_sup)] de los largueros a z = s, 2s, … < Hmax, con su franja tributaria."""
    if Hmax <= 0 or s <= 0:
        return []
    zs = []
    i = 1
    while s * i < Hmax - 1e-6:
        zs.append(round(s * i, 6))
        i += 1
    out = []
    for k, z in enumerate(zs):
        lo = (zs[k - 1] + z) / 2 if k else z / 2
        hi = (z + zs[k + 1]) / 2 if k < len(zs) - 1 else (z + Hmax) / 2
        out.append((z, lo, hi))
    return out


def _extension(Hfun, L, z, k=400):
    """Tramo [s0, s1] del muro donde la altura del muro supera z."""
    pts = [L * j / k for j in range(k + 1)]
    dentro = [j for j, s in enumerate(pts) if Hfun(s) > z + 1e-6]
    if not dentro:
        return None
    j0, j1 = dentro[0], dentro[-1]

    def cruce(a, b):
        ha, hb = Hfun(a) - z, Hfun(b) - z
        return a if abs(hb - ha) < 1e-12 else a + (b - a) * (-ha) / (hb - ha)
    s0 = 0.0 if j0 == 0 else cruce(pts[j0 - 1], pts[j0])
    s1 = L if j1 == k else cruce(pts[j1], pts[j1 + 1])
    return s0, s1


def tabla(th, titulo_dir, muros, cpis, qh, qz, cms, d, hbar, s_vert, A_sec=0.0, w=(1.0, 0.0, 0.0),
          a_0=None, H_D=None):
    """Tabla «Cargas en largueros de muro».

    muros: [(letra, nombre, normal, L, Hfun, span, eje, fijo)] con
      L longitud del muro, Hfun(s) altura del muro en la posición s, span = claro del larguero
      (ancho de crujía típico) para KA, eje 'x' o 'y' (coordenada s) y fijo = None o (Cpe, qz)
      para usar un Cpe fijo (claros múltiples, dientes de sierra; Cpe = 0 en muros con vecino),
      opcionalmente (Cpe, qz, etiqueta).
    a_0, H_D: si se dan, se aplican los factores de presión local KL de la Tabla 3.6."""
    filas = []
    def kl_lateral(a, b):
        """KL de la Tabla 3.6 (muros laterales) para el segmento [a, b] medido desde la arista de barlovento."""
        if not a_0:
            return "—", 1.0, None
        if H_D is not None and H_D > 1.0:
            if b <= 0.5 * a_0 + 1e-9:
                return "MLA5", 3.0, 0.25 * a_0 ** 2
            if b <= a_0 + 1e-9:
                return "MLA4", 2.0, a_0 ** 2
            return "MLA3", 1.5, 0.25 * a_0 ** 2
        if b <= 0.5 * a_0 + 1e-9:
            return "MLA2", 2.0, 0.25 * a_0 ** 2
        if b <= a_0 + 1e-9:
            return "MLA1", 1.5, a_0 ** 2
        return "—", 1.0, None

    def nota_kl(kl, kl_ef, Af, area, bt):
        t = []
        if kl > 1 and Af is not None and area > Af + 1e-9:
            t.append(f"KL sólo en {Af / bt:.2f} m del larguero (Af = {Af:.2f} m²); resto KL = 1")
        if kl_ef < kl - 1e-9:
            t.append("KL·Cpe limitado a −3.0")
        return "; ".join(t)

    for letra, nombre, n, L, Hfun, span, eje, fijo in muros:
        Hmax = max(Hfun(L * j / 200) for j in range(201))
        for i, (z, lo, hi) in enumerate(niveles(Hmax, s_vert), 1):
            ext = _extension(Hfun, L, z)
            if not ext:
                continue
            s0, s1 = ext
            bt = hi - lo
            A = A_sec if A_sec > 0 else bt * (span or (s1 - s0))
            sp = n[0] * w[0] + n[1] * w[1]
            tramos = []          # (superficie, zona, ref, Cpe, KA, KL, Af, área con KL, qz del Cpe)
            if fijo:
                cpe, qq = fijo[:2]
                etiqueta = fijo[2] if len(fijo) > 2 else "muro a/s"
                tramos.append((etiqueta, "toda la longitud" if cpe else "sólo Cpi", "—", cpe, 1.0, 1.0, None, A, qq))
            elif sp < -0.5:
                zt = min(hi, Hmax)
                zona = f"qz(z = {zt:.2f} m)" if zt > 10 else "z ≤ 10 m"
                tramos.append(("barlovento", zona, "—", 0.8, 1.0, 1.0, None, A, qz(zt)))
                if a_0:
                    tramos.append(("barlovento", zona + ", en cualquier posición", "MBA1", 0.8, 1.0, 1.5,
                                   0.25 * a_0 ** 2, A, qz(zt)))
            elif sp > 0.5:
                tramos.append(("sotavento", "toda la longitud", "—", cms, 1.0, 1.0, None, A, qh))
            else:
                ka = C.KA(A)
                inv = not ((eje == "y" and th == 90) or (eje == "x" and th == 0))
                u0, u1 = (L - s1, L - s0) if inv else (s0, s1)
                cortes = {u0, u1}
                for a, b, _ in C.tramos_lateral(d, hbar):
                    cortes |= {a, b}
                if a_0:
                    cortes |= {0.5 * a_0, a_0}
                cortes = sorted(c for c in cortes if u0 - 1e-9 <= c <= u1 + 1e-9)
                for a2, b2 in zip(cortes, cortes[1:]):
                    if b2 - a2 < 1e-6:
                        continue
                    cpe = C.cpe_lateral((a2 + b2) / 2, hbar)
                    ref, kl, Af = kl_lateral(a2, b2)
                    tramos.append(("lateral", f"{a2:.2f} – {b2:.2f} m desde barlovento", ref, cpe, ka, kl, Af,
                                   (b2 - a2) * bt, qh))
            for sup, zona, ref, cpe, ka, kl, Af, area, qq in tramos:
                kl_ef = C.limitar_KL(kl, cpe) if kl > 1 else 1.0
                vals = [cpe * ka * kl_ef * qq - c * qh for c in cpis]
                filas.append([f"{letra}{i}", nombre, f"{z:.2f}", f"{bt:.3f}", f"{s0:.2f} – {s1:.2f}", f"{A:.2f}",
                              sup, zona, round(cpe, 3), round(ka, 3), ref, round(kl_ef, 3)]
                             + [f"{P(v)} → {W(v * bt)}" for v in vals] + [nota_kl(kl, kl_ef, Af, area, bt)])
    return Tabla(
        titulo=f"Cargas en largueros de muro – {titulo_dir}",
        columnas=["Larguero", "Muro", "z m", "Ancho trib. m", "Tramo s m", "A trib. m²", "Superficie", "Zona",
                  "Cpe", "KA", "Ref. Tabla 3.6", "KL"] + [f"pz Cpi={c:+.2f} {UP} → w {UW}" for c in cpis] + ["Nota"],
        filas=filas, grupo="Largueros de muro",
        nota=(f"Separación vertical de largueros {s_vert:.3f} m. w = pz × ancho tributario (mitad del espacio a "
              "cada lado; apoyos del forro en la base z = 0 y en el alero o la cubierta), perpendicular al muro y "
              "positiva hacia la superficie. «Tramo s» es la parte del muro que cubre el larguero (en los testeros, "
              "bajo la cubierta). En muros laterales w cambia a lo largo del larguero según la Tabla 3.3. "
              f"KA con el área tributaria de un larguero ({'capturada' if A_sec > 0 else 'ancho × crujía'}). "
              + (f"Presiones locales KL de la Tabla 3.6 (Fig 3.4) con a0 = {a_0:.2f} m"
                 + (f" y h/D = {H_D:.2f}" if H_D is not None else "") +
                 ": en muros laterales junto a la esquina de barlovento (franjas de 0.5 a0 y a0) y MBA1 en "
                 "barlovento; pz = Cpe·KA·KL·qz − Cpi·qz, KL·Cpe ≥ −3.0, Kra = 1. Cuando el área tributaria en "
                 "la franja excede Af, KL actúa sólo en la longitud indicada en la nota y el resto del larguero "
                 "lleva KL = 1 (renglón del tramo siguiente o de KL = 1)." if a_0 else
                 "KL = Kra = 1 (los Cpe de las Tablas 3.9 y 3.10 se aplican a toda la superficie).")))
