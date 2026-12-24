"""Utilidades numéricas comunes."""
import math

PA_A_KGM2 = 0.0048 / 0.047     # misma relación que usa el manual (0.047 Pa / 0.0048 kg/m²)


def kgm2(pa):
    """Convierte Pa a kg/m² con la relación del manual (qz=0.047GV² Pa = 0.0048GV² kg/m²)."""
    return pa * PA_A_KGM2


def interp(x, puntos):
    """Interpolación lineal en una lista [(x, y), ...] ordenada; fuera del rango se acota."""
    if x <= puntos[0][0]:
        return puntos[0][1]
    for (x0, y0), (x1, y1) in zip(puntos, puntos[1:]):
        if x <= x1:
            if x1 == x0:
                return y1
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    return puntos[-1][1]


def interp_lineal(x, x0, y0, x1, y1):
    if x1 == x0:
        return y0
    t = min(max((x - x0) / (x1 - x0), 0.0), 1.0)
    return y0 + (y1 - y0) * t


def promedio_por_tramos(a, b, tramos):
    """Promedio ponderado de una función escalonada en [a, b].

    tramos: lista [(x_ini, x_fin, valor)] que cubre el dominio. Devuelve el promedio
    ponderado por longitud (como en las Tablas E.6.1 y E.6.4 del manual).
    """
    if b <= a:
        for x0, x1, v in tramos:
            if x0 <= a <= x1:
                return v
        return tramos[-1][2]
    total = 0.0
    for x0, x1, v in tramos:
        lo, hi = max(a, x0), min(b, x1)
        if hi > lo:
            total += (hi - lo) * v
    return total / (b - a)


def r2(x):
    return round(x + 0.0, 2)


def fmt(x, nd=2):
    if x is None:
        return "—"
    if isinstance(x, str):
        return x
    if abs(x) < 0.5 * 10 ** (-nd):
        x = 0.0
    return f"{x:,.{nd}f}".replace(",", " ")


def grados(rad):
    return math.degrees(rad)


def ejes(L, sep, lista=None, n=0):
    """Ejes de columnas/marcos a lo largo de L: [(posición, inicio y fin del ancho tributario)].

    Prioridad: `lista` de posiciones (m, con 2 o más valores) → `n` columnas iguales con las
    esquinas incluidas → separación `sep` (ajustada para que la primera y la última queden en 0 y L)."""
    if lista and len(lista) >= 2:
        pos = sorted({round(min(max(float(p), 0.0), L), 4) for p in lista})
    elif n and n >= 2:
        pos = [L * i / (int(n) - 1) for i in range(int(n))]
    elif lista and len(lista) == 1 and float(lista[0]) > 0:
        return ejes(L, float(lista[0]))          # un solo valor: se interpreta como separación
    elif sep and sep > 0:
        n = max(1, int(round(L / sep)))
        pos = [L * i / n for i in range(n + 1)]
    else:
        return []
    out = []
    for i, p in enumerate(pos):
        a = (p + pos[i - 1]) / 2 if i > 0 else 0.0 if p > 0 else p
        b = (p + pos[i + 1]) / 2 if i < len(pos) - 1 else L if p < L else p
        if i == 0:
            a = 0.0 if p > 0 else p
        out.append((p, max(a, 0.0), min(b, L)))
    return out
