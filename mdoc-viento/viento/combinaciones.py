"""Combinaciones de carga para SAP2000 / ETABS (NTC-Criterios y Acciones, CDMX).

    Gravitacional:      1.3 CM + 1.5 CVM        (grupo A: 1.5 CM + 1.7 CVM)
    Viento (falla):     1.1 CM + 1.1 CVI + 1.1 W
    Viento (estabilidad, levantamiento): 0.9 CM + 1.1 W
    Servicio:           CM + CVM ;  CM + CVI + W

CM = todos los patrones de carga muerta (peso propio y permanentes), CVM = viva máxima, CVI = viva
instantánea, W = cada patrón de viento que exporta el programa (todas las direcciones, casos de techo y Cpi).

`planear` sólo decide qué crear (no toca el modelo): así se puede probar sin SAP2000/ETABS.
Con `solo_faltantes` no se crea la combinación de un patrón de viento que ya aparece en alguna
combinación del modelo, ni la gravitacional si ya hay una con la viva máxima y sin viento.
"""
import re
from dataclasses import dataclass, field
from typing import Dict, List, Tuple

# eLoadPatternType de la OAPI de CSI
DEAD, SUPERDEAD, LIVE, REDUCELIVE, WIND = 1, 2, 3, 4, 6
LINEAL, ENVOLVENTE = 0, 1          # eCNameType del combo: 0 = Linear Additive, 1 = Envelope
CASO, COMBO = 0, 1                 # eCNameType de cada renglón: caso de carga o combinación

RX_MAX = re.compile(r"(CV\s*-?\s*M(AX)?\b|VIVA\s*-?\s*MAX|\bMAX|L\s*MAX)", re.I)
RX_INST = re.compile(r"(CV\s*-?\s*[IA](NST)?\b|VIVA\s*-?\s*INST|INST|ACCIDENTAL|\bCVA\b|L\s*INST)", re.I)
RX_MUERTA = re.compile(r"(DEAD|\bCM\b|PERMANENTE|MUERTA|PESO|SOBRECARGA|SCM|ACABADO)", re.I)

FACTORES = {"B": (1.3, 1.5), "A": (1.5, 1.7)}


@dataclass
class Plan:
    crear: List[Tuple[str, int, List[Tuple[int, str, float]]]] = field(default_factory=list)
    omitidas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)
    muertas: List[str] = field(default_factory=list)
    viva_max: str = ""
    viva_inst: str = ""
    reparadas: List[str] = field(default_factory=list)


def _lista(v):
    if not v:
        return []
    if isinstance(v, str):
        return [x.strip() for x in v.split(",") if x.strip()]
    return [str(x) for x in v]


def clasificar(cargas: Dict[str, int], muertas=None, viva_max=None, viva_inst=None):
    """Elige los patrones de muerta, viva máxima y viva instantánea entre los del modelo.
    cargas: {nombre: tipo OAPI}. Los nombres que captura el usuario tienen prioridad."""
    no_viento = {n: t for n, t in cargas.items() if t != WIND}
    m = [n for n in _lista(muertas) if n in cargas] or \
        [n for n, t in no_viento.items() if t in (DEAD, SUPERDEAD) or (t not in (LIVE, REDUCELIVE) and RX_MUERTA.search(n))]
    vivas = [n for n, t in no_viento.items() if t in (LIVE, REDUCELIVE) or RX_MAX.search(n) or RX_INST.search(n)]
    vivas = [n for n in vivas if n not in m]
    vm = viva_max if viva_max in cargas else next((n for n in vivas if RX_MAX.search(n)), "")
    vi = viva_inst if viva_inst in cargas else next((n for n in vivas if RX_INST.search(n) and n != vm), "")
    resto = [n for n in vivas if n not in (vm, vi)]
    if not vm and resto:
        vm = resto.pop(0)
    if not vi and resto:
        vi = resto.pop(0)
    return m, vm, vi


# combinaciones que creó una versión anterior del programa con nombres de fórmula
# nombres internos de los patrones de cada tipo de construcción
#   W{θ}_T{k}_I{j}  cerrada, cabaña A y arco (caso de techo k, presión interior j)
#   WA{θ}_C{k}      techo aislado (caso k)        WV{θ}_C{k}  techo en voladizo (caso k)
#   WL{θ}           letrero o muro aislado         WS{θ}       silo o tanque
#   WD{θ}           edificio alto, dinámico        WV{θ}       vórtices periódicos (dinámico)
#   Z{θ}            zonas de claros múltiples y sierra (sólo vista 3D)
INTERNO = r"(?:W\d+_T\d+_I\d+|WA\d+_C\d+|WV\d+_C\d+|WL\d+|WS\d+|WD\d+|WV\d+|Z\d+)"
RX_INTERNO = re.compile("^" + INTERNO + "$")
RX_VIEJAS = re.compile(r"^(1\.1 CM \+ (1\.1 CVI \+ )?1\.1 |0\.9 CM \+ 1\.1 |CM \+ (CVI \+ )?)\S*" + INTERNO + r"( \(servicio\))?$")
RX_CPI = re.compile(r"Cpi\s*=\s*([+\-−]?\d+(?:\.\d+)?)")
_FORMAS = [
    (re.compile(r"W(\d+)_T(\d+)_I(\d+)$"), lambda g: (g[0], g[1], g[2], "")),
    (re.compile(r"WA(\d+)_C(\d+)$"), lambda g: (g[0], g[1], None, "")),
    (re.compile(r"WV(\d+)_C(\d+)$"), lambda g: (g[0], g[1], None, "")),
    (re.compile(r"WV(\d+)$"), lambda g: (g[0], None, None, "VORT")),
    (re.compile(r"W[LSD](\d+)$"), lambda g: (g[0], None, None, "")),
    (re.compile(r"Z(\d+)$"), lambda g: (g[0], None, None, "ZONAS")),
]


def viejas(combos):
    """Nombres de combinaciones con fórmula creadas antes por el programa (y sus envolventes)."""
    v = [n for n in combos if RX_VIEJAS.match(n) or n == "CM + CVM (servicio)"]
    if v:
        v += [n for n in ("ENV DISEÑO", "ENV SERVICIO") if n in combos]
    return v


def analizar(nombre):
    """(prefijo, θ, caso de cubierta o None, índice de Cpi o None, sufijo) del nombre interno, o None."""
    for rx, f in _FORMAS:
        mt = rx.search(nombre)
        if mt and (mt.start() == 0 or not nombre[mt.start() - 1].isalnum()):
            th, k, j, suf = f(mt.groups())
            return nombre[:mt.start()], int(th), k, j, suf
    return None


def _grupos(nombres, descripciones=None):
    """{nombre: (prefijo, θ, k, cpi, sufijo, varios casos, varias Cpi)} con el mismo formato para todos los casos."""
    info = {}
    for n in nombres:
        a = analizar(n)
        if a:
            mc = RX_CPI.search((descripciones or {}).get(n, ""))
            cpi = mc.group(1).replace("−", "-") if (mc and a[3] is not None) else a[3]
            info[n] = (a[0], a[1], a[2], cpi, a[4])
    out = {}
    for n, (pre, th, k, cpi, suf) in info.items():
        mismos = [v for v in info.values() if v[0] == pre and v[1] == th and v[4] == suf]
        out[n] = (pre, th, k, cpi, suf, k is not None and len({v[2] for v in mismos if v[2] is not None}) > 1,
                  cpi is not None and len({v[3] for v in mismos if v[3] is not None}) > 1)
    return out


def nombres_patrones(patrones, prefijo=""):
    """Nombres de los patrones al estilo del usuario, iguales para todos los tipos de construcción:
    «V00», «V90-CUB1», «V90-CUB2-CPI+0.00», «V90-VORT». patrones: [(nombre interno, descripción)].
    Devuelve {nombre interno: nombre en el modelo}."""
    g = _grupos([n for n, _ in patrones], dict(patrones))
    out, usados = {}, set()
    for nom, _ in patrones:
        if nom not in g:
            out[nom] = prefijo + nom
            continue
        pre, th, k, cpi, suf, varios_k, varias_c = g[nom]
        n = f"{prefijo}{pre}V{th:02d}" + (f"-{suf}" if suf else "") + (f"-CUB{k}" if varios_k else "") + \
            (f"-CPI{cpi}" if varias_c else "")
        if n in usados:
            n += f"-{nom}"
        usados.add(n)
        out[nom] = n
    return out


def nombres_usuario(w, vientos, descripciones=None, originales=None):
    """Nombres al estilo «V90 FALLA CASO 1», «ESTABILIDAD V90 CASO 1», «SERVICIO V90 CASO 1».
    Se agrega «CASO k» si la dirección tiene dos casos de cubierta y «CPI x» si tiene dos presiones interiores.
    originales: {nombre del patrón en el modelo: nombre interno} (si se renombraron)."""
    org = originales or {}
    internos = [org.get(x, x) for x in vientos]
    desc = {org.get(x, x): d for x, d in (descripciones or {}).items()}
    g = _grupos(internos, desc).get(org.get(w, w))
    if not g:
        return f"{w} FALLA", f"ESTABILIDAD {w}", f"SERVICIO {w}"
    pre, th, k, cpi, suf, varios_k, varias_c = g
    sfx = (f" CASO {k}" if varios_k else "") + (f" CPI {cpi}" if varias_c else "")
    d = f"{pre if not org else ''}V{th:02d}" + (f" {suf}" if suf else "")
    return f"{d} FALLA{sfx}", f"ESTABILIDAD {d}{sfx}", f"SERVICIO {d}{sfx}"


def _f(x):
    return f"{x:g}"


def planear(vientos: List[str], cargas: Dict[str, int], combos: Dict[str, Tuple[int, List[Tuple[int, str, float]]]],
            grupo="B", muertas=None, viva_max=None, viva_inst=None, solo_faltantes=True, servicio=True,
            envolventes=True, descripciones=None, estilo="usuario", originales=None) -> Plan:
    """vientos: patrones de viento a combinar. cargas: patrones del modelo {nombre: tipo}.
    combos: combinaciones del modelo {nombre: (tipo, [(tipo_renglón, nombre, factor)])}."""
    p = Plan()
    m, vm, vi = clasificar(cargas, muertas, viva_max, viva_inst)
    p.muertas, p.viva_max, p.viva_inst = m, vm, vi
    if not m:
        p.avisos.append("No se encontró ningún patrón de carga muerta (DEAD o SUPERDEAD): las combinaciones sólo "
                        "llevan viento y viva. Captura sus nombres en «Carga muerta».")
    if not vm:
        p.avisos.append("No se encontró la viva máxima: no se creó la combinación gravitacional. Crea un patrón tipo "
                        "Live (p. ej. «CVM» o «VIVA MAX») o captura su nombre.")
    if not vi:
        p.avisos.append("No se encontró la viva instantánea: las combinaciones con viento no llevan viva. Crea un "
                        "patrón tipo Live (p. ej. «CVI» o «VIVA INST») o captura su nombre.")
    fm, fv = FACTORES.get(grupo, FACTORES["B"])
    usados = {c for _, (t, filas) in combos.items() if t == LINEAL for _, c, _ in filas}
    nombres = set(combos)

    def nuevo(nombre, filas, tipo=LINEAL, w=None):
        if nombre in nombres and w is not None and nombre in combos and \
                not any(c == w for _, c, _ in combos[nombre][1]):
            ya = {(c, round(sf, 6)) for _, c, sf in combos[nombre][1]}
            quiero = {(c, round(sf, 6)) for _, c, sf in filas}
            if ya <= quiero:
                # la creó el programa pero quedó incompleta (p. ej. sin el viento): se le agregan los renglones que faltan
                p.crear.append((nombre, combos[nombre][0], [f for f in filas if (f[1], round(f[2], 6)) not in ya]))
                p.reparadas.append(nombre)
                return True
            nombre += " MDOC"              # mismo nombre que una tuya con otro patrón de viento: no se sobrescribe
        if nombre in nombres:
            p.omitidas.append(f"{nombre} (ya existe)")
            return False
        p.crear.append((nombre, tipo, filas))
        nombres.add(nombre)
        return True

    def cm(f):
        return [(CASO, n, f) for n in m]
    tag_m = "CM"
    # gravitacional y su servicio
    grav_existe = any(t == LINEAL and any(c == vm for _, c, _ in fl) and not any(c in vientos for _, c, _ in fl)
                      and any(abs(sf - 1.0) > 1e-9 for _, _, sf in fl) for _, (t, fl) in combos.items())
    if vm:
        if solo_faltantes and grav_existe:
            p.omitidas.append("gravitacional (ya hay una con la viva máxima)")
        else:
            nuevo(f"{_f(fm)} {tag_m} + {_f(fv)} CVM", cm(fm) + [(CASO, vm, fv)])
        if servicio:
            serv_existe = any(t == LINEAL and any(c == vm for _, c, _ in fl) and not any(c in vientos for _, c, _ in fl)
                              and all(abs(sf - 1.0) < 1e-9 for _, _, sf in fl) for _, (t, fl) in combos.items())
            if not (solo_faltantes and serv_existe):
                nuevo("SERVICIO GRAVEDAD" if estilo == "usuario" else f"{tag_m} + CVM (servicio)", cm(1.0) + [(CASO, vm, 1.0)])
    # viento: falla, estabilidad y servicio para cada patrón
    for w in vientos:
        vi_f = [(CASO, vi, 1.1)] if vi else []
        if estilo == "usuario":
            n_f, n_e, n_s = nombres_usuario(w, vientos, descripciones, originales)
        else:
            n_f = f"1.1 {tag_m} + 1.1 CVI + 1.1 {w}" if vi else f"1.1 {tag_m} + 1.1 {w}"
            n_e = f"0.9 {tag_m} + 1.1 {w}"
            n_s = f"{tag_m} + CVI + {w} (servicio)" if vi else f"{tag_m} + {w} (servicio)"
        quiero = [(n_f, cm(1.1) + vi_f + [(CASO, w, 1.1)]), (n_e, cm(0.9) + [(CASO, w, 1.1)])]
        if servicio:
            quiero.append((n_s, cm(1.0) + ([(CASO, vi, 1.0)] if vi else []) + [(CASO, w, 1.0)]))
        if solo_faltantes and w in usados:
            # ya tiene combinaciones: sólo se completan las del programa que hayan quedado sin el viento
            for nom, filas in quiero:
                if nom in combos and not any(c == w for _, c, _ in combos[nom][1]):
                    nuevo(nom, filas, w=w)
            p.omitidas.append(f"{w} (ya tiene combinaciones)")
            continue
        for nom, filas in quiero:
            nuevo(nom, filas, w=w)
    # envolventes: todas las combinaciones lineales del modelo y las nuevas, separadas por sus factores
    if envolventes:
        todas = {n: fl for n, (t, fl) in combos.items() if t == LINEAL}
        todas.update({n: fl for n, t, fl in p.crear if t == LINEAL})
        dis = sorted(n for n, fl in todas.items() if any(abs(sf - 1.0) > 1e-9 for _, _, sf in fl))
        ser = sorted(n for n, fl in todas.items() if fl and all(abs(sf - 1.0) < 1e-9 for _, _, sf in fl))
        for nombre, lst in (("ENV DISEÑO", dis), ("ENV SERVICIO", ser)):
            if not lst:
                continue
            if nombre in combos:
                ya = {c for _, c, _ in combos[nombre][1]}
                falta = [c for c in lst if c not in ya]
                if falta:
                    p.crear.append((nombre, ENVOLVENTE, [(COMBO, c, 1.0) for c in falta]))   # se agregan a la existente
            else:
                nuevo(nombre, [(COMBO, c, 1.0) for c in lst], ENVOLVENTE)
    return p


def texto(p: Plan) -> List[str]:
    out = [f"Carga muerta: {', '.join(p.muertas) or '—'} · viva máxima: {p.viva_max or '—'} · "
           f"viva instantánea: {p.viva_inst or '—'}"]
    for n, t, fl in p.crear:
        if t == ENVOLVENTE:
            out.append(f"  + {n} (envolvente de {len(fl)} combinaciones)")
        else:
            out.append(f"  + {n}: " + " + ".join(f"{sf:g}·{c}" for _, c, sf in fl))
    if p.reparadas:
        out.append(f"  Se completaron {len(p.reparadas)} combinaciones que estaban sin viento: " +
                   ", ".join(p.reparadas[:6]) + (" …" if len(p.reparadas) > 6 else ""))
    if p.omitidas:
        out.append(f"  Sin cambio: {len(p.omitidas)} (" + "; ".join(p.omitidas[:6]) + (" …" if len(p.omitidas) > 6 else "") + ")")
    out += ["  ⚠ " + a for a in p.avisos]
    return out
