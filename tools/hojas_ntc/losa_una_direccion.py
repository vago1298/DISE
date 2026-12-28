#!/usr/bin/env python3
"""
LOSA MACIZA EN UNA DIRECCIÓN (NTC-Concreto 2023): EL LIBRO DE EXCEL DE CADLINK

Escribe client/src/CadLink.App/Plantillas/Hojas/LOSA EN UNA DIRECCION - NTC 2023.xlsx, la hoja de
cálculo de una franja de losa maciza de un metro de ancho, continua sobre sus apoyos, con hasta cinco
claros y un volado en cada extremo. Sigue al motor de CadLink, que es la referencia de cada cuenta:

    client/src/CadLink.Diseno/Concreto/Losas/LosaEnUnaDireccion.cs   (el diseño y la revisión)
    client/src/CadLink.Diseno/Concreto/Losas/AnalisisDeFranjas.cs    (viga continua con alternancia)
    client/src/CadLink.Diseno/Concreto/Losas/ReglasDeLosas.cs        (mínimos, separaciones, flechas)
    client/src/CadLink.Diseno/Concreto/Base/*.cs                      (flexión, cortante, desarrollo)

Las hojas:
    LOSA EN UNA DIRECCION  datos, cargas, resumen de las revisiones y la envolvente de momentos;
    SECCIONES              la flexión de cada sección (el armado se escribe ahí, sección por sección);
    FLECHAS                el espesor mínimo de la tabla 6.6.3.1.1 y las flechas de 13.4 por claro;
    ANALISIS               la viga continua: ecuación de los tres momentos resuelta caso por caso
                           (eliminación de Gauss de una matriz tridiagonal, renglón por renglón), los
                           patrones de la carga viva de 3.3.2.2 y la envolvente;
    _DIAGRAMA, _TABLAS     auxiliares ocultas (puntos de la gráfica y la tabla 4.13.3.1).

LA ALTERNANCIA DE LA CARGA VIVA, SIN VOLVERSE ILEGIBLE. El motor resuelve la franja por rigideces
(un giro por apoyo) para cada caso de carga y toma la envolvente en 41 estaciones por claro. La hoja
hace la misma viga continua con la ecuación de los tres momentos (es el mismo sistema: un momento
por apoyo en lugar de un giro), con una tabla por paso: los coeficientes, que no cambian entre casos;
la carga de cada caso en cada claro; el término independiente y la eliminación; los momentos en los
apoyos; y, de ahí, el momento máximo de cada claro (con su fórmula cerrada, sin estaciones), los
momentos en los paños y los cortantes a d. Son 15 casos fijos: viva en todo, un patrón por claro,
uno por apoyo y solo muerta; los que no aplican repiten el primero y no mueven la envolvente.

Los colores de la gráfica son los de STRUCTURAL DESIGN (ver PALETA_SD abajo).

    python3 tools/hojas_ntc/losa_una_direccion.py [SALIDA.xlsx]

Algoritmos adaptados de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
AGRADECIMIENTOS.md). Las cuentas son las de la NTC-Concreto 2023, como en el motor.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import GRIS_DESC, RELLENO_APARTADO, Grafica, HojaDeCalculo, Libro, TablaEnHoja, hoja_colores, rango, ref  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SALIDA = os.path.join(REPO, "client", "src", "CadLink.App", "Plantillas", "Hojas", "LOSA EN UNA DIRECCION - NTC 2023.xlsx")

P = "lu_"
HOJA = "LOSA EN UNA DIRECCION"
SEC, FLE, ANA, DIA, TAB = "SECCIONES", "FLECHAS", "ANALISIS", "_DIAGRAMA", "_TABLAS"

# ----------------------------------------------------------------------------- colores

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css): cada papel con su valor del tema claro
# y del oscuro. La gráfica de la franja es la de su panel «Franja» (graficosLosa.tsx): momento positivo
# en azul (--sb-mpos-stroke), negativo en rojo (--sb-mneg-stroke) y la resistencia en pizarra
# (--sb-phi). La gráfica lleva el del tema claro (Excel y la memoria son papel blanco, como en
# STRUCTURAL DESIGN); la hoja oculta «_COLORES» da el par del tema oscuro (CadLink_Colores), con el que
# la vista de la hoja de CadLink la pinta en oscuro.
PALETA_SD = {
    # papel: (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    "positivo": ("Mu máximo (envolvente)", "4D63C4", "7D93EC", "--sb-mpos-stroke", "el momento positivo de la envolvente"),
    "negativo": ("Mu mínimo (envolvente)", "B8282E", "F06A6E", "--sb-mneg-stroke", "el momento negativo de la envolvente"),
    "resistente": ("MR lecho inferior y −MR lecho superior", "334155", "CBD5E1", "--sb-phi", "los momentos resistentes"),
}


def color(papel):
    """El color de la serie en la gráfica: el del tema claro de STRUCTURAL DESIGN."""
    return PALETA_SD[papel][1]


# ----------------------------------------------------------------------------- las posiciones fijas

# Siete lugares para los claros (el volado izquierdo, cinco claros y el volado derecho) y seis apoyos.
CLAROS = ["vi", "c1", "c2", "c3", "c4", "c5", "vd"]
NOMBRE_CLARO = {"vi": "Volado izquierdo", "vd": "Volado derecho", **{f"c{m}": f"Claro {m}" for m in range(1, 6)}}
CERO = '0.0000;-0.0000;"—"'   # el cero se ve «—»: en las tablas, un claro o un apoyo que la losa no tiene
CERO_I = '#,##0;-#,##0;"—"'
NC = 15   # casos de carga factorizados: 1 + 7 patrones de positivo + 6 de negativo + solo muerta
CASOS = (["Viva en todos los claros"]
         + [f"0.75·viva en el {NOMBRE_CLARO[k].lower()} y alternados" for k in CLAROS]
         + [f"0.75·viva en los claros junto al apoyo {s}" for s in range(1, 7)]
         + ["Solo carga muerta", "Servicio: CM + Wm (sin factores)", "Servicio: CM + W sostenida"])


def existe(k):
    """La fórmula de si el lugar k tiene claro."""
    if k == "vi":
        return f"{P}ai>0"
    if k == "vd":
        return f"{P}ad>0"
    return f"{P}n>={k[1]}"


def longitud(k):
    return {"vi": f"{P}ai", "vd": f"{P}ad"}.get(k, f"{P}L{k[1:]}")


# ----------------------------------------------------------------------------- el libro

lb = Libro("Losa maciza en una dirección (NTC-Concreto 2023)")
es = lb.estilos
h = HojaDeCalculo(
    lb, HOJA, "LOSA MACIZA EN UNA DIRECCIÓN (NTC-Concreto 2023)",
    "Franja de un metro de ancho, continua sobre sus apoyos (hasta cinco claros y un volado en cada extremo). Análisis "
    "elástico con la alternancia de la carga viva de 3.3.2.2 (hoja ANALISIS) o por los coeficientes de 3.3.3; flexión en "
    "el paño de los apoyos y en el máximo de cada claro (5.2, 6.6.4.3.1), acero mínimo y separaciones (6.6.6, 6.6.7), "
    "cortante a d del paño sin estribos (5.5.3.2.1), acero por contracción y temperatura (13.8) y espesor mínimo o "
    "flechas (6.6.3, 13.4). El armado de cada sección se escribe en la hoja SECCIONES. Algoritmos adaptados de "
    "STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la "
    "NTC-Concreto 2023.",
    prefijo=P, unidades="Unidades: t, m, kg, cm (por metro de ancho)")
hs = lb.hoja(SEC)
hf = lb.hoja(FLE)
ha = lb.hoja(ANA)
hd = lb.hoja(DIA, oculta=True)
ht = lb.hoja(TAB, oculta=True)
for x in (hs, hf, ha):
    x.congelar = 3

s_titulo = es.xf(14, True, horizontal="center")
s_desc = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
s_nota = es.xf(8, cursiva=True, color=GRIS_DESC, ajustar=True, vertical="top")


def encabezado(hoja, titulo, descripcion, hasta):
    """Título y descripción de una hoja de tablas, como los de la hoja principal."""
    hoja.poner(1, 2, titulo, estilo=s_titulo)
    hoja.combinar(1, 2, 1, hasta)
    hoja.alto(1, 24)
    hoja.poner(2, 2, descripcion, estilo=s_desc)
    hoja.combinar(2, 2, 2, hasta)
    hoja.alto(2, 40)
    hoja.ancho(1, 2)


def nota_en(hoja, fila, texto, hasta, alto=24):
    hoja.poner(fila, 2, texto, estilo=s_nota)
    hoja.combinar(fila, 2, fila, hasta)
    hoja.alto(fila, alto)


def nombrar(nombre, hoja, celda_ref):
    """Un nombre definido para una celda de una tabla («lu_mr_c1»)."""
    fila = int("".join(ch for ch in celda_ref if ch.isdigit()))
    col_l = "".join(ch for ch in celda_ref if ch.isalpha())
    col = 0
    for ch in col_l:
        col = col * 26 + ord(ch) - 64
    lb.nombre(P + nombre, rango(hoja.nombre, fila, col))
    return P + nombre


def abs_(hoja, celda):
    """Referencia absoluta a una celda de otra hoja: 'ANALISIS'!$E$12."""
    col = "".join(ch for ch in celda if ch.isalpha())
    fila = "".join(ch for ch in celda if ch.isdigit())
    nombre = hoja if hoja.replace("_", "").isalnum() and not hoja[0].isdigit() else "'" + hoja + "'"
    return f"{nombre}!${col}${fila}"


def num_txt(x):
    """Un número como texto, sin decimales si es entero: 20 → «20», 12.5 → «12.5» (TEXT con "0.#" deja «20.»)."""
    return f"FIXED({x},IF({x}=INT({x}),0,1),TRUE)"


def es_celda(x):
    return re.fullmatch(r"[A-Z]{1,3}[0-9]+", x) is not None


def rango_col(t, j, filas=None):
    """El rango de la columna j de la tabla t (o de algunos de sus renglones, contiguos), con su hoja."""
    i0, i1 = (0, t.renglones - 1) if filas is None else filas
    return f"{abs_(t.h.nombre, t.celda(i0, j))}:{abs_(t.h.nombre, t.celda(i1, j)).split('!')[1]}"


# ============================================================================= _TABLAS
# Tabla 4.13.3.1 (recubrimiento libre mínimo, mm) por la exposición y el f'c tabulado inmediato
# inferior. Las casillas que la norma deja vacías («---», B2 y C con f'c bajos) llevan el primer valor
# de su renglón, que es lo que hace el motor (ReglasDeLosas.RecubrimientoMinimo).
ht.poner(1, 1, "Tabla 4.13.3.1 de la NTC-Concreto 2023: recubrimiento libre mínimo (mm). Las casillas «---» de la norma "
               "llevan el primer valor de su renglón, como el motor.", estilo=es.xf(9, True, relleno=RELLENO_APARTADO))
ht.ancho(1, 18)
FCS = [200, 250, 300, 400, 500, 600, 700]
REC = {"A1": [25, 25, 20, 20, 20, 15, 15], "A2": [40, 35, 30, 25, 25, 20, 20], "B1": [50, 40, 35, 30, 30, 25, 25],
       "B2": [50, 50, 45, 40, 35, 30, 30], "C": [70, 70, 70, 70, 70, 65, 60]}
s_t9 = es.xf(9, formato="General")
ht.poner(3, 1, "f'c (kg/cm²)", estilo=s_t9)
for j, v in enumerate(FCS):
    ht.poner(3, 2 + j, v, estilo=s_t9)
for i, (k, vals) in enumerate(REC.items()):
    ht.poner(4 + i, 1, k, estilo=s_t9)
    for j, v in enumerate(vals):
        ht.poner(4 + i, 2 + j, v, estilo=s_t9)
lb.nombre(P + "tab_rec", rango(TAB, 4, 2, 8, 8))
lb.nombre(P + "tab_rec_exp", rango(TAB, 4, 1, 8, 1))
lb.nombre(P + "tab_rec_fc", rango(TAB, 3, 2, 3, 8))

# ============================================================================= ANALISIS
encabezado(ha, "ANÁLISIS DE LA FRANJA CONTINUA CON ALTERNANCIA DE LA CARGA VIVA (NTC-Concreto 2023)",
           "Ecuación de los tres momentos en cada apoyo, L₁·M₁ + 2(L₁ + L₂)·M₂ + L₂·M₃ = −(w₁L₁³ + w₂L₂³)/4, con EI constante (como el "
           "motor, que resuelve el mismo sistema por rigideces). Un extremo articulado o monolítico tiene M = 0, uno empotrado "
           "2L·M₁ + L·M₂ = −wL³/4 y uno con volado M = −w·a²/2. Se resuelve por eliminación (c′ y d′) y sustitución hacia atrás. "
           "Momentos positivos con tensión abajo; t y m por metro de ancho.", 20)
ha.ancho(2, 44)
for c in range(3, 21):
    ha.ancho(c, 10.5)
fila = 4

# --- 1. Claros
tA = TablaEnHoja(lb, ha, fila, 2, [("Claro", None, "texto"), ("Existe", None, "texto"), ("Índice en la franja", None, "resultado", "0"),
                                    ("L (m)", None, "resultado", "0.000"), ("Ln = L − b (m)", None, "resultado", "0.000"),
                                    ("x paño izq. (m)", None, "resultado", "0.000"), ("x paño der. (m)", None, "resultado", "0.000"),
                                    ("x cortante izq. (m)", None, "resultado", "0.000"), ("x cortante der. (m)", None, "resultado", "0.000"),
                                    ("X inicial en la franja (m)", None, "resultado", "0.000"), ("X final (m)", None, "resultado", "0.000")],
                 7, titulo="1. CLAROS DE LA FRANJA (x desde el apoyo izquierdo; en el volado izq., desde el borde)")
A = {}   # A[k][campo] = celda
for i, k in enumerate(CLAROS):
    L = longitud(k)
    c = {n: tA.celda(i, j) for j, n in enumerate(["nom", "ex", "idx", "L", "Ln", "xa", "xb", "xva", "xvb", "X0", "X1"])}
    A[k] = c
    tA.poner(i, 0, NOMBRE_CLARO[k])
    tA.poner(i, 1, formula=f'IF({existe(k)},"SI","NO")')
    tA.poner(i, 2, formula={"vi": "0", "vd": f"{P}n+1"}.get(k, k[1]))
    tA.poner(i, 3, formula=f"IF({c['ex']}=\"SI\",{L},0)")
    # Claro libre: para los coeficientes (3.3.3) y el mínimo wu·Ln²/24 de un extremo monolítico.
    tA.poner(i, 4, formula=f"IF({c['ex']}=\"SI\",MAX(0,{c['L']}-{P}b/100*IF(LEFT(\"{k}\",1)=\"v\",0.5,1)),0)")
    d = f"{P}dd/100"
    if k == "vi":
        tA.poner(i, 5, formula="0")
        tA.poner(i, 6, formula=f"MAX({c['L']}-{P}b/200,{c['L']}/2)")
        tA.poner(i, 7, formula="0")
        tA.poner(i, 8, formula=f"MAX({c['xb']}-{d},0)")
    elif k == "vd":
        tA.poner(i, 5, formula=f"MIN({P}b/200,{c['L']}/2)")
        tA.poner(i, 6, formula=f"{c['L']}")
        tA.poner(i, 7, formula=f"MIN({c['xa']}+{d},{c['L']})")
        tA.poner(i, 8, formula=f"{c['L']}")
    else:
        tA.poner(i, 5, formula=f"MIN({P}b/200,{c['L']}/2)")
        tA.poner(i, 6, formula=f"MAX({c['L']}-{P}b/200,{c['L']}/2)")
        tA.poner(i, 7, formula=f"MIN({c['xa']}+{d},{c['L']}/2)")
        tA.poner(i, 8, formula=f"MAX({c['xb']}-{d},{c['L']}/2)")
for i, k in enumerate(CLAROS):
    c = A[k]
    if k == "vi":
        tA.poner(i, 9, formula=f"-{c['L']}")
        tA.poner(i, 10, formula="0")
    elif k == "c1":
        tA.poner(i, 9, formula="0")
        tA.poner(i, 10, formula=f"{c['X0']}+{c['L']}")
    else:
        prev = A[CLAROS[i - 1]]
        tA.poner(i, 9, formula=f"{prev['X1']}")
        tA.poner(i, 10, formula=f"{c['X0']}+{c['L']}")
fila = tA.ultima + 2

# --- 2. Coeficientes de la ecuación de los tres momentos (iguales en todos los casos)
tB = TablaEnHoja(lb, ha, fila, 2, [("Apoyo", None, "texto"), ("Existe", None, "texto"), ("Ecuación", None, "texto"),
                                    ("a: coef. de M anterior (m)", None, "resultado", "0.000"), ("b: coef. de M (m)", None, "resultado", "0.000"),
                                    ("c: coef. de M siguiente (m)", None, "resultado", "0.000"), ("m = b − a·c′ ant. (m)", None, "resultado", "0.000"),
                                    ("c′ = c/m", None, "resultado", "0.0000")],
                 6, titulo="2. ECUACIÓN DE LOS TRES MOMENTOS: COEFICIENTES (iguales en todos los casos)")
B = {}
for i, s in enumerate(range(1, 7)):
    c = {n: tB.celda(i, j) for j, n in enumerate(["nom", "ex", "eq", "a", "b", "c", "m", "cp"])}
    B[s] = c
    tB.poner(i, 0, f"Apoyo {s}")
    tB.poner(i, 1, formula=f'IF({s}<={P}n+1,"SI","NO")')
    fin_d = f'IF({P}ad>0,"VOLADO",IF({P}ext_d="EMPOTRADO","EMPOTRADO","ARTICULADO"))'
    if s == 1:
        tB.poner(i, 2, formula=f'IF({P}ai>0,"VOLADO",IF({P}ext_i="EMPOTRADO","EMPOTRADO","ARTICULADO"))')
        tB.poner(i, 3, formula="0")
        tB.poner(i, 4, formula=f'IF({c["eq"]}="EMPOTRADO",2*{P}L1,1)')
        tB.poner(i, 5, formula=f'IF({c["eq"]}="EMPOTRADO",{P}L1,0)')
        tB.poner(i, 6, formula=f"{c['b']}")
    else:
        Lant = f"{P}L{s - 1}"
        tB.poner(i, 2, formula=f'IF({s}>{P}n+1,"NO EXISTE",IF({s}={P}n+1,{fin_d},"INTERIOR"))')
        tB.poner(i, 3, formula=f'IF(OR({c["eq"]}="INTERIOR",{c["eq"]}="EMPOTRADO"),{Lant},0)')
        if s <= 5:
            tB.poner(i, 4, formula=f'IF({c["eq"]}="INTERIOR",2*({Lant}+{P}L{s}),IF({c["eq"]}="EMPOTRADO",2*{Lant},1))')
            tB.poner(i, 5, formula=f'IF({c["eq"]}="INTERIOR",{P}L{s},0)')
        else:
            tB.poner(i, 4, formula=f'IF({c["eq"]}="EMPOTRADO",2*{Lant},1)')
            tB.poner(i, 5, formula="0")
        tB.poner(i, 6, formula=f"{c['b']}-{c['a']}*{B[s - 1]['cp']}")
    tB.poner(i, 7, formula=f"{c['c']}/{c['m']}")
fila = tB.ultima + 2

# --- 3. Casos de carga: la carga w de cada claro (t/m por metro de ancho)
cols_C = [("Caso", None, "texto"), ("Activo", None, "texto")] + [(f"w {NOMBRE_CLARO[k].lower()} (t/m)", None, "resultado", "0.0000") for k in CLAROS]
tC = TablaEnHoja(lb, ha, fila, 2, cols_C, NC + 2,
                 titulo="3. CASOS DE CARGA: w EN CADA CLARO (t/m; los dos últimos, de servicio)")
C = {}   # C[r][k] = celda de la carga; C[r]["act"]
for r in range(NC + 2):
    C[r] = {"act": tC.celda(r, 1)}
    tC.poner(r, 0, f"{r + 1}. {CASOS[r]}")
    if r == 0:
        act = '"SI"'
    elif 1 <= r <= 7:
        kj = CLAROS[r - 1]
        act = f'IF(AND({P}alt="SI",{existe(kj)}),"SI","NO (= caso 1)")'
    elif 8 <= r <= 13:
        s = r - 7
        cond = f"{P}ai>0" if s == 1 else f"IF({s}<={P}n,TRUE,IF({s}={P}n+1,{P}ad>0,FALSE))"
        act = f'IF(AND({P}alt="SI",{cond}),"SI","NO (= caso 1)")'
    elif r == 14:
        act = f'IF({P}alt="SI","SI","NO (= caso 1)")'
    else:
        act = '"SERVICIO"'
    tC.poner(r, 1, formula=act)
    for j, k in enumerate(CLAROS):
        cel = tC.celda(r, 2 + j)
        C[r][k] = cel
        ex = f'{A[k]["ex"]}="SI"'
        a = C[r]["act"]
        if r == 0:
            w = f"{P}wD+{P}wL"
        elif 1 <= r <= 7:
            kj = CLAROS[r - 1]
            idx_k, idx_j = A[k]["idx"], A[kj]["idx"]
            w = f'{P}wD+IF({a}="SI",IF(MOD(ABS({idx_k}-{idx_j}),2)=0,{P}frac*{P}wL,0),{P}wL)'
        elif 8 <= r <= 13:
            s = r - 7
            # Los dos claros junto al apoyo s: a su izquierda (el volado izquierdo si s = 1) y a su derecha
            # (el volado derecho si s = n + 1).
            if k == "vi":
                junto = "TRUE" if s == 1 else "FALSE"
            elif k == "vd":
                junto = f"{s}={P}n+1"
            else:
                m = int(k[1])
                junto = "TRUE" if s in (m, m + 1) else "FALSE"
            w = f'{P}wD+IF({a}="SI",IF({junto},{P}frac*{P}wL,0),{P}wL)'
        elif r == 14:
            w = f'{P}wD+IF({a}="SI",0,{P}wL)'
        elif r == 15:
            w = f"({P}cm+{P}wm)/1000"
        else:
            w = f"({P}cm+{P}w)/1000"
        tC.poner(r, 2 + j, formula=f"IF({ex},{w},0)")
fila = tC.ultima + 2

# --- 4. Término independiente d y eliminación d′ (t·m²)
cols_D = [("Caso", None, "texto")] + [(f"d{s} (t·m²)", None, "resultado", "0.0000") for s in range(1, 7)] \
         + [(f"d′{s} (t·m)", None, "resultado", "0.0000") for s in range(1, 7)]
tD = TablaEnHoja(lb, ha, fila, 2, cols_D, NC + 2,
                 titulo="4. TÉRMINO INDEPENDIENTE d Y ELIMINACIÓN, d′ = (d − a·d′ anterior)/m")
D = {}
for r in range(NC + 2):
    D[r] = {}
    tD.poner(r, 0, f"{r + 1}. {CASOS[r]}")
    w = C[r]
    for s in range(1, 7):
        eq = B[s]["eq"]
        if s == 1:
            f = f'IF({eq}="VOLADO",-{w["vi"]}*{P}ai^2/2,IF({eq}="EMPOTRADO",-{w["c1"]}*{P}L1^3/4,0))'
        else:
            wa, La = w[f"c{s - 1}"], f"{P}L{s - 1}"
            inter = f'-({wa}*{La}^3+{w[f"c{s}"]}*{P}L{s}^3)/4' if s <= 5 else "0"
            f = (f'IF({eq}="INTERIOR",{inter},IF({eq}="VOLADO",-{w["vd"]}*{P}ad^2/2,'
                 f'IF({eq}="EMPOTRADO",-{wa}*{La}^3/4,0)))')
        tD.poner(r, s, formula=f)
        D[r][f"d{s}"] = tD.celda(r, s)
    for s in range(1, 7):
        if s == 1:
            f = f"{D[r]['d1']}/{B[1]['m']}"
        else:
            f = f"({D[r][f'd{s}']}-{B[s]['a']}*{D[r][f'dp{s - 1}']})/{B[s]['m']}"
        tD.poner(r, 6 + s, formula=f)
        D[r][f"dp{s}"] = tD.celda(r, 6 + s)
fila = tD.ultima + 2

# --- 5. Momentos en los apoyos (sustitución hacia atrás)
cols_E = [("Caso", None, "texto")] + [(f"M apoyo {s} (t·m)", None, "resultado", "0.0000") for s in range(1, 7)]
tE = TablaEnHoja(lb, ha, fila, 2, cols_E, NC + 2,
                 titulo="5. MOMENTOS EN LOS APOYOS, M = d′ − c′·M siguiente (t·m/m; negativo arriba)")
E = {}
for r in range(NC + 2):
    E[r] = {}
    tE.poner(r, 0, f"{r + 1}. {CASOS[r]}")
    for s in range(6, 0, -1):
        f = D[r]["dp6"] if s == 6 else f"{D[r][f'dp{s}']}-{B[s]['cp']}*{tE.celda(r, s + 1)}"
        tE.poner(r, s, formula=f)
        E[r][s] = tE.celda(r, s)


def m_extremos(r, k, t=tE):
    """Los momentos en los extremos del lugar k en el caso r: (izquierdo, derecho)."""
    fila_m = f"{abs_(ANA, t.celda(r, 1))}:{abs_(ANA, t.celda(r, 6)).split('!')[1]}"
    if k == "vi":
        return "0", E[r][1]
    if k == "vd":
        return f"INDEX({fila_m},{P}n+1)", "0"
    m = int(k[1])
    return E[r][m], E[r][m + 1]


fila = tE.ultima + 2

# --- 6 a 10. Por caso y por claro: momento máximo, momentos en los paños y cortantes a d
F = {}
cols_F = [("Caso", None, "texto")] + [(NOMBRE_CLARO[k], None, "resultado", CERO) for k in CLAROS]
titulos_F = {
    "pos": "6. MOMENTO POSITIVO MÁXIMO: (M₁ + M₂)/2 + wL²/8 + (M₂ − M₁)²/(2wL²) (t·m/m)",
    "mi": "7. MOMENTO EN EL PAÑO IZQUIERDO: M₁(1 − x/L) + M₂·x/L + w·x(L − x)/2 (t·m/m)",
    "md": "8. MOMENTO EN EL PAÑO DERECHO (t·m/m; en el volado izquierdo, −w·x²/2)",
    "vi": "9. CORTANTE A d DEL PAÑO IZQUIERDO: |(M₂ − M₁)/L + w(L/2 − x)| (t/m)",
    "vd": "10. CORTANTE A d DEL PAÑO DERECHO (t/m; en un volado, w por lo que queda a d)",
}
for clave, titulo in titulos_F.items():
    t = TablaEnHoja(lb, ha, fila, 2, cols_F, NC, titulo=titulo)
    F[clave] = t
    for r in range(NC):
        t.poner(r, 0, f"{r + 1}. {CASOS[r]}")
        for j, k in enumerate(CLAROS):
            a = A[k]
            w, L = C[r][k], a["L"]
            ml, mr = m_extremos(r, k)
            if clave == "pos":
                f = "0" if k in ("vi", "vd") else (
                    f"IF({w}>0,IF(ABS({mr}-{ml})<={w}*{L}^2/2,({ml}+{mr})/2+{w}*{L}^2/8+({mr}-{ml})^2/(2*{w}*{L}^2),MAX({ml},{mr})),MAX({ml},{mr}))")
            elif clave in ("mi", "md"):
                x = a["xa"] if clave == "mi" else a["xb"]
                if k == "vi":
                    f = "0" if clave == "mi" else f"-{w}*{x}^2/2"
                elif k == "vd":
                    f = f"-{w}*({L}-{x})^2/2" if clave == "mi" else "0"
                else:
                    f = f"{ml}*(1-{x}/{L})+{mr}*{x}/{L}+{w}*{x}*({L}-{x})/2"
            else:
                x = a["xva"] if clave == "vi" else a["xvb"]
                if k == "vi":
                    f = "0" if clave == "vi" else f"{w}*{x}"
                elif k == "vd":
                    f = f"{w}*({L}-{x})" if clave == "vi" else "0"
                else:
                    f = f"ABS(({mr}-{ml})/{L}+{w}*({L}/2-{x}))"
            t.poner(r, 1 + j, formula=f'IF({a["ex"]}="SI",{f},0)')
    fila = t.ultima + 2

# --- 11. Envolvente por claro y momentos de diseño (elástico o coeficientes)
cols_G = [("Claro", None, "texto"), ("M+ elástico (t·m/m)", None, "resultado", CERO), ("M paño izq. mín. (t·m/m)", None, "resultado", CERO),
          ("M paño der. mín. (t·m/m)", None, "resultado", CERO), ("V elástico (t/m)", None, "resultado", CERO),
          ("Coef. M+ (tabla 3.3.3.2)", None, "texto"), ("M+ coeficientes (t·m/m)", None, "resultado", CERO),
          ("V coeficientes (t/m)", None, "resultado", CERO), ("M+ de diseño (t·m/m)", None, "resultado", CERO),
          ("V de diseño (t/m)", None, "resultado", CERO)]
tG = TablaEnHoja(lb, ha, fila, 2, cols_G, 7,
                 titulo="11. ENVOLVENTE POR CLARO Y MOMENTO POSITIVO DE DISEÑO (tablas 3.3.3.2 y 3.3.3.4)")
G = {}
for i, k in enumerate(CLAROS):
    a = A[k]
    g = {n: tG.celda(i, j) for j, n in enumerate(["nom", "pos", "mi", "md", "v", "coef", "posc", "vc", "posd", "vd"])}
    G[k] = g
    ex = f'{a["ex"]}="SI"'
    tG.poner(i, 0, NOMBRE_CLARO[k])
    pos_col = rango_col(F["pos"], 1 + i)
    tG.poner(i, 1, formula=f'IF({ex},MAX(0,{pos_col}),0)' if k[0] == "c" else "0")
    tG.poner(i, 2, formula=f'IF({ex},MIN({rango_col(F["mi"], 1 + i)}),0)')
    tG.poner(i, 3, formula=f'IF({ex},MIN({rango_col(F["md"], 1 + i)}),0)')
    tG.poner(i, 4, formula=f'IF({ex},MAX({rango_col(F["vi"], 1 + i)},{rango_col(F["vd"], 1 + i)}),0)')
    if k[0] == "c":
        m = int(k[1])
        extremo = f"OR({m}=1,{m}={P}n)"
        restr = f'IF({m}=1,{P}ext_i<>"ARTICULADO",{P}ext_d<>"ARTICULADO")'
        den = f"IF({extremo},IF({restr},14,11),16)"
        tG.poner(i, 5, formula=f'IF({ex},"1/"&{den},"")')
        tG.poner(i, 6, formula=f'IF({ex},{P}wu*{a["Ln"]}^2/{den},0)')
        tG.poner(i, 7, formula=f'IF({ex},IF({extremo},1.15,1)*{P}wu*{a["Ln"]}/2-{P}wu*{P}dd/100,0)')
    else:
        tG.poner(i, 5, formula='""')
        tG.poner(i, 6, formula="0")
        tG.poner(i, 7, formula="0")
    tG.poner(i, 8, formula=f'IF({ex},IF({P}usa="COEFICIENTES",{g["posc"]},{g["pos"]}),0)')
    tG.poner(i, 9, formula=f'IF({ex},IF({P}usa="COEFICIENTES",{g["vc"]},{g["v"]}),0)')
    nombrar(f"mpos_{k}", ha, g["posd"])
    nombrar(f"v_{k}", ha, g["vd"])
fila = tG.ultima + 2

# --- 12. Momento negativo en los apoyos
cols_H = [("Apoyo", None, "texto"), ("Existe", None, "texto"), ("Desde el claro izq. (t·m/m)", None, "resultado", CERO),
          ("Desde el claro der. (t·m/m)", None, "resultado", CERO), ("Mínimo wuLn²/24, monolítico (t·m/m)", None, "resultado", CERO),
          ("M− elástico (t·m/m)", None, "resultado", CERO), ("M− coeficientes (t·m/m)", None, "resultado", CERO),
          ("M− de diseño (t·m/m)", None, "resultado", CERO)]
tH = TablaEnHoja(lb, ha, fila, 2, cols_H, 6,
                 titulo="12. MOMENTO NEGATIVO DE DISEÑO EN EL PAÑO DE LOS APOYOS (6.6.4.3.1)")
H = {}
Ln_col = rango_col(tA, 4, (1, 5))
for i, s in enumerate(range(1, 7)):
    hh = {n: tH.celda(i, j) for j, n in enumerate(["nom", "ex", "izq", "der", "mono", "el", "coef", "dis"])}
    H[s] = hh
    tH.poner(i, 0, f"Apoyo {s}")
    tH.poner(i, 1, formula=f'IF({s}<={P}n+1,"SI","NO")')
    ex = f'{hh["ex"]}="SI"'
    # Del lado izquierdo del apoyo s: el volado izquierdo (s = 1) o el claro s − 1; del derecho: el
    # claro s o el volado derecho (s = n + 1). Se toma el mayor negativo de los dos paños.
    izq = f'IF({A["vi"]["ex"]}="SI",-{G["vi"]["md"]},0)' if s == 1 else f'-{G[f"c{s - 1}"]["md"]}'
    if s <= 5:
        der = f'IF({s}<={P}n,-{G[f"c{s}"]["mi"]},IF(AND({s}={P}n+1,{A["vd"]["ex"]}="SI"),-{G["vd"]["mi"]},0))'
    else:
        der = f'IF(AND({s}={P}n+1,{A["vd"]["ex"]}="SI"),-{G["vd"]["mi"]},0)'
    tH.poner(i, 2, formula=f'IF({ex},{izq},0)')
    tH.poner(i, 3, formula=f'IF({ex},{der},0)')
    ln_fin = f"INDEX({Ln_col},{P}n)"
    if s == 1:
        mono = f'IF(AND({P}ext_i="MONOLÍTICO",{P}ai=0),{P}wu*{A["c1"]["Ln"]}^2/24,0)'
        coef = f'IF({P}ext_i="ARTICULADO",0,{P}wu*{A["c1"]["Ln"]}^2/IF({P}ext_i="MONOLÍTICO",24,10))'
    else:
        mono = f'IF(AND({s}={P}n+1,{P}ext_d="MONOLÍTICO",{P}ad=0),{P}wu*{ln_fin}^2/24,0)'
        prom = f'(({A[f"c{s - 1}"]["Ln"]}+{A[f"c{s}"]["Ln"]})/2)' if s <= 5 else "0"
        coef = (f'IF({s}={P}n+1,IF({P}ext_d="ARTICULADO",0,{P}wu*{ln_fin}^2/IF({P}ext_d="MONOLÍTICO",24,10)),'
                f'{P}wu*{prom}^2/10)')
    tH.poner(i, 4, formula=f'IF({ex},{mono},0)')
    tH.poner(i, 5, formula=f'IF({ex},MAX(0,N({hh["izq"]}),N({hh["der"]}),N({hh["mono"]})),0)')
    tH.poner(i, 6, formula=f'IF(AND({ex},{P}usa="COEFICIENTES"),{coef},0)')
    tH.poner(i, 7, formula=f'IF({ex},IF({P}usa="COEFICIENTES",{hh["coef"]},{hh["el"]}),0)')
    nombrar(f"mneg_a{s}", ha, hh["dis"])
fila = tH.ultima + 2
nota_en(ha, fila, "La envolvente toma, en cada claro, lo peor de los 15 casos: el positivo máximo con su fórmula cerrada (el motor "
                  "lo busca en 41 estaciones por claro: la diferencia es de unas milésimas), el negativo en el paño de cada lado del "
                  "apoyo (6.6.4.3.1) y el cortante a d del paño (6.6.4.4.2). Con los coeficientes de 3.3.3, los momentos no se "
                  "redistribuyen (3.3.3.3) y el cortante es el de la tabla 3.3.3.4 menos wu·d.", 20, alto=36)
ultima_ana = fila
ha.area_impresion = [(1, 1, ultima_ana, 21)]
ha.filas_titulo = (1, 2)

# ============================================================================= SECCIONES
encabezado(hs, "FLEXIÓN DE CADA SECCIÓN DE LA LOSA (NTC-Concreto 2023, 5.2 y 6.6)",
           "Un metro de ancho. El armado (varilla y separación) se escribe aquí: lecho inferior en cada claro y volado, lecho superior "
           "en cada apoyo (NINGUNA si no lleva). MR por compatibilidad de deformaciones (3.6) con el FR de la tabla 3.8.2.2 según εt; "
           "las losas se diseñan controladas por tensión (6.6.3.3.1). Las relaciones en rojo pasan de 1. «As req.» es informativo "
           "(FR = 0.9, ec. 5.2.2.1.1.1.a despejada).", 21)
hs.ancho(2, 30)
cols_S = [("Sección", None, "texto"), ("Aplica", 8, "texto"), ("Mu (t·m/m)", 10, "resultado", "0.000"), ("Varilla #", 9, "dato", "0"),
          ("s (cm)", 8, "dato", "0.0"), ("db (cm)", 8, "resultado", "0.000"), ("As (cm²/m)", 9, "resultado", "0.00"),
          ("d (cm)", 8, "resultado", "0.00"), ("c (cm)", 8, "resultado", "0.000"), ("εt", 8, "resultado", "0.0000"),
          ("FR", 7, "resultado", "0.000"), ("MR (t·m/m)", 10, "resultado", "0.000"), ("Mu/MR", 8, "resultado", "0.000"),
          ("As mín/As", 9, "resultado", "0.000"), ("s/s máx", 8, "resultado", "0.000"), ("(εty + 0.003)/εt", 10, "resultado", "0.000"),
          ("Estado", 12, "texto"), ("As req. (cm²/m)", 10, "resultado", "0.00"), ("Armado", 11, "texto")]
SECC = [(k, "inf") for k in CLAROS] + [(f"a{s}", "sup") for s in range(1, 7)]
tS = TablaEnHoja(lb, hs, 4, 2, cols_S, len(SECC), titulo="FLEXIÓN POR SECCIÓN: LECHO INFERIOR (+) Y LECHO SUPERIOR EN LOS APOYOS (−)")
S = {}
ARMADO_EJEMPLO = {"vi": (3, 25), "c1": (3, 20), "c2": (3, 20), "c3": (3, 20), "c4": (3, 20), "c5": (3, 20), "vd": (3, 25),
                  "a1": (3, 25), "a2": (3, 20), "a3": (3, 20), "a4": (3, 20), "a5": ("NINGUNA", 20), "a6": ("NINGUNA", 20)}
for i, (k, lecho) in enumerate(SECC):
    c = {n: tS.celda(i, j) for j, n in enumerate(["nom", "ap", "mu", "var", "s", "db", "as", "d", "c", "et", "fr", "mr", "dc",
                                                   "amin", "smax", "etr", "est", "asreq", "txt"])}
    S[k] = c
    if lecho == "inf":
        tS.poner(i, 0, f"{NOMBRE_CLARO[k]}: inferior (+)")
        tS.poner(i, 1, formula=f'IF({existe(k)},"SI","NO")')
        tS.poner(i, 2, formula=f'IF({c["ap"]}="SI",{P}mpos_{k},"")')
        opciones = ["3", "4", "5", "6", "8"]
    else:
        s = int(k[1])
        tS.poner(i, 0, f"Apoyo {s}: superior (−)")
        tS.poner(i, 1, formula=f'IF({s}<={P}n+1,"SI","NO")')
        tS.poner(i, 2, formula=f'IF({c["ap"]}="SI",{P}mneg_a{s},"")')
        opciones = ["NINGUNA", "3", "4", "5", "6", "8"]
    var, sep = ARMADO_EJEMPLO[k]
    tS.poner(i, 3, var)
    hs.lista(tS.primera + i, tS.col0 + 3, opciones)
    tS.poner(i, 4, sep)
    num = f'IFERROR(VALUE({c["var"]}&""),0)'      # «NINGUNA» → 0
    si = f'{c["ap"]}="SI"'

    def pon(j, f):
        # Los renglones que no aplican (un claro o un apoyo que la losa no tiene) quedan en blanco.
        tS.poner(i, j, formula=f'IF({si},{f},"")')
    pon(5, f"{num}*2.54/8")
    pon(6, f'IF(AND({c["db"]}>0,{c["s"]}>0),PI()*{c["db"]}^2/4*100/{c["s"]},0)')   # s = 0: sin acero, como NINGUNA
    pon(7, f"{P}h-{P}r-{c['db']}/2")
    # Eje neutro con el acero en fluencia; si no fluye (εs < fy/Es), de la cuadrática del equilibrio
    # f''c·b·β1·c = As·Es·0.003(d − c)/c (3.6.1 y 3.6.2).
    cy = f"({c['as']}*{P}fy/({P}fpc*100*{P}b1))"
    A_ = f"({P}fpc*100*{P}b1)"
    B_ = f"(0.003*{P}Es*{c['as']})"
    cq = f"(-{B_}+SQRT({B_}^2+4*{A_}*{B_}*{c['d']}))/(2*{A_})"
    pon(8, f'IF({c["as"]}>0,IF(0.003*({c["d"]}-{cy})/{cy}>={P}fy/{P}Es,{cy},{cq}),"")')
    pon(9, f'IF({c["as"]}>0,0.003*({c["d"]}-{c["c"]})/{c["c"]},"")')
    pon(10, f'IF({c["as"]}>0,IF({c["et"]}>={P}ety+0.003,0.9,IF({c["et"]}<={P}ety,0.65,0.65+0.25*({c["et"]}-{P}ety)/0.003)),"")')
    # MR = FR·f''c·b·a·(d − a/2), a = β1·c (kg·cm → t·m).
    pon(11, f'IF({c["as"]}>0,{c["fr"]}*{P}fpc*100*{P}b1*{c["c"]}*({c["d"]}-{P}b1*{c["c"]}/2)/100000,0)')
    pon(12, f'IF({c["as"]}>0,{c["mu"]}/{c["mr"]},IF({c["mu"]}>0,99,""))')
    pon(13, f'IF({c["as"]}>0,{P}asmin/{c["as"]},"")')
    pon(14, f'IF({c["as"]}>0,{c["s"]}/{P}smax,"")')
    pon(15, f'IF(AND({c["as"]}>0,{c["mu"]}>0),({P}ety+0.003)/{c["et"]},"")')
    tS.poner(i, 16, formula=(f'IF({c["ap"]}="NO","N/A",IF(AND({c["as"]}=0,{c["mu"]}<=0),"N/A",'
                             f'IF(MAX(N({c["dc"]}),N({c["amin"]}),N({c["smax"]}),N({c["etr"]}))<=1,"CUMPLE","NO CUMPLE")))'))
    k_ = f"2*{c['mu']}*100000/(0.9*100*{c['d']}^2*{P}fpc)"
    pon(17, f'IF({c["mu"]}<=0,{P}asmin,IF({k_}<1,MAX({P}asmin,(1-SQRT(1-{k_}))*100*{c["d"]}*{P}fpc/{P}fy),"NO CABE"))')
    pon(18, f'IF({c["as"]}>0,"#"&{num}&" @ "&{num_txt(c["s"])},"—")')
    for j in (12, 13, 14, 15):
        hs.condicional_mayor_que_1(tS.primera + i, tS.col0 + j)
    for n_, cel in (("mu", c["mu"]), ("var", c["var"]), ("s", c["s"]), ("as", c["as"]), ("d", c["d"]), ("mr", c["mr"]),
                    ("et", c["et"]), ("est", c["est"]), ("dc", c["dc"])):
        nombrar(f"{n_}_{k}", hs, cel)
hs.condicional_cumple(tS.primera, tS.col0 + 16, tS.ultima, tS.col0 + 16)
f_nota = tS.ultima + 2
nota_en(hs, f_nota, "Mu: momento de diseño de la hoja ANALISIS (en el volado, el lecho inferior lleva el mínimo y Mu = 0). As = ab·100/s; "
                    "d = h − r − db/2 de la varilla de cada sección; c con el acero en fluencia, o de la cuadrática si no fluye; "
                    "εt = 0.003(d − c)/c; FR = 0.9 con εt ≥ εty + 0.003 y 0.65 + 0.25(εt − εty)/0.003 en la transición (tabla 3.8.2.2). "
                    "Un apoyo con Mu > 0 y sin lecho superior no cumple (Mu/MR = 99).", 21, alto=36)
hs.area_impresion = [(1, 1, f_nota, 22)]
hs.filas_titulo = (tS.encabezado, tS.encabezado)

# ============================================================================= FLECHAS
encabezado(hf, "ESPESOR MÍNIMO Y FLECHAS DE CADA CLARO (NTC-Concreto 2023, 6.6.3 y 13.4)",
           "Si h cumple la tabla 6.6.3.1.1 en todos los claros y la losa no soporta elementos que se dañen, la flecha es informativa "
           "(6.6.3.1.1); si no, se revisa contra 13.4.1.1. Momentos de servicio de la hoja ANALISIS (casos 16 y 17, sin alternar ni "
           "factorizar). Ie de la tabla 13.4.3.2 con Mag de 13.4.3.3 y ff de 2.2.7.3, promediada con 13.4.3.5; flecha inmediata "
           "5L²/(48·Ec·Ie)·[Mc + 0.1(M1 + M2)] (en el volado M·L²/(4·Ec·Ie)); diferida λΔ = ξ/(1 + 50ρ′) por la sostenida (13.4.4.1).", 22)
hf.ancho(2, 20)
cols_I = [("Claro", None, "texto"), ("Aplica", 8, "texto"), ("Iag inferior (cm⁴)", 10, "resultado", CERO_I),
          ("Iag sup. izq. (cm⁴)", 10, "resultado", CERO_I), ("Iag sup. der. (cm⁴)", 10, "resultado", CERO_I),
          ("Ma izq. (t·m/m)", 9, "resultado", CERO), ("Ma centro (t·m/m)", 9, "resultado", CERO), ("Ma der. (t·m/m)", 9, "resultado", CERO),
          ("Ie izq. (cm⁴)", 10, "resultado", CERO_I), ("Ie centro (cm⁴)", 10, "resultado", CERO_I), ("Ie der. (cm⁴)", 10, "resultado", CERO_I),
          ("Ie promedio (cm⁴)", 10, "resultado", CERO_I),
          ("Ms izq. (t·m/m)", 9, "resultado", CERO), ("Ms centro (t·m/m)", 9, "resultado", CERO), ("Ms der. (t·m/m)", 9, "resultado", CERO),
          ("Ie,s izq. (cm⁴)", 10, "resultado", CERO_I), ("Ie,s centro (cm⁴)", 10, "resultado", CERO_I), ("Ie,s der. (cm⁴)", 10, "resultado", CERO_I),
          ("Ie,s promedio (cm⁴)", 10, "resultado", CERO_I)]
tI = TablaEnHoja(lb, hf, 4, 2, cols_I, 7, titulo="1. MOMENTOS DE SERVICIO E INERCIAS EFECTIVAS (Ma: CM + Wm; Ms: CM + W)")
I = {}


def ax(x):
    """Una celda de la hoja ANALISIS vista desde otra hoja: con su hoja y absoluta."""
    return abs_(ANA, x) if es_celda(x) else x


def ie(m, iag):
    """Ie de la tabla 13.4.3.2 con el momento de servicio m (t·m) y la Iag de la sección."""
    return (f"IF(OR(ABS({m})<=2/3*{P}mag,{iag}<=0),{P}ig,MIN({P}ig,{iag}/(1-((2/3*{P}mag)/ABS({m}))^2*(1-{iag}/{P}ig))))")


def iag(as_, d):
    """Iag de la sección agrietada de 1 m con As a d (sin acero de compresión), cm⁴."""
    na = f"({P}nm*{as_})"
    kd = f"((-{na}+SQRT({na}^2+2*100*{na}*{d}))/100)"
    return f"IF({as_}>0,100*{kd}^3/3+{na}*({d}-{kd})^2,0)"


for i, k in enumerate(CLAROS):
    c = {n: tI.celda(i, j) for j, n in enumerate(["nom", "ap", "iagi", "iag1", "iag2", "ma1", "mac", "ma2", "ie1", "ie3", "ie2", "ieT",
                                                   "ms1", "msc", "ms2", "ies1", "ies3", "ies2", "ieS"])}
    I[k] = c
    a = A[k]
    ex = f'{ax(a["ex"])}="SI"'
    tI.poner(i, 0, NOMBRE_CLARO[k])
    tI.poner(i, 1, formula=f'IF({ex},"SI","NO")')
    tI.poner(i, 2, formula=f'IF({ex},{iag(P + "as_" + k, P + "dinf")},0)')
    # El lecho superior en los apoyos del claro, a dSup = h − r − 0.635 (como el motor).
    if k == "vi":
        izq, der = None, "a1"
    elif k == "vd":
        izq, der = "_fin", None
    else:
        m = int(k[1])
        izq, der = f"a{m}", f"a{m + 1}"
    dsup = f"({P}h-{P}r-0.635)"

    def as_apoyo(ap):
        if ap is None:
            return "0"
        if ap == "_fin":
            return f"INDEX({rango_col(tS, 6, (7, 12))},{P}n+1)"
        return f"{P}as_{ap}"
    tI.poner(i, 3, formula=f'IF({ex},{iag(as_apoyo(izq), dsup)},0)')
    tI.poner(i, 4, formula=f'IF({ex},{iag(as_apoyo(der), dsup)},0)')
    for (rr, pre) in ((15, "a"), (16, "s")):
        ml, mr = (ax(x) for x in m_extremos(rr, k))
        w, L = ax(C[rr][k]), ax(a["L"])
        if k == "vi":
            cen = f"ABS({mr})"
        elif k == "vd":
            cen = f"ABS({ml})"
        else:
            cen = f"({ml}+{mr})/2+{w}*{L}^2/8"
        base = 5 if pre == "a" else 12
        tI.poner(i, base, formula=f'IF({ex},{ml},0)')
        tI.poner(i, base + 1, formula=f'IF({ex},{cen},0)')
        tI.poner(i, base + 2, formula=f'IF({ex},{mr},0)')
    for (base, ib) in ((5, 8), (12, 15)):
        m1, mc, m2 = (tI.celda(i, base), tI.celda(i, base + 1), tI.celda(i, base + 2))
        # Sin lecho superior en el apoyo, el motor toma Ig en ese extremo.
        tI.poner(i, ib, formula=f'IF({ex},IF({c["iag1"]}>0,{ie(m1, c["iag1"])},{P}ig),0)')
        tI.poner(i, ib + 1, formula=f'IF({ex},{ie(mc, c["iagi"])},0)')
        tI.poner(i, ib + 2, formula=f'IF({ex},IF({c["iag2"]}>0,{ie(m2, c["iag2"])},{P}ig),0)')
        i1, i3, i2 = tI.celda(i, ib), tI.celda(i, ib + 1), tI.celda(i, ib + 2)
        if k == "vi":
            prom = i2
        elif k == "vd":
            prom = i1
        else:
            m = int(k[1])
            ci = f'OR({m}>1,{P}ai>0,{P}ext_i="EMPOTRADO")'
            cd = f'OR({m}<{P}n,{P}ad>0,{P}ext_d="EMPOTRADO")'
            prom = f"IF(AND({ci},{cd}),({i1}+{i2}+2*{i3})/4,IF({ci},({i1}+2*{i3})/3,IF({cd},({i2}+2*{i3})/3,{i3})))"
        tI.poner(i, ib + 3, formula=f'IF({ex},{prom},0)')
fila = tI.ultima + 2

cols_L = [("Claro", None, "texto"), ("Aplica", 8, "texto"), ("L (cm)", 9, "resultado", '0.0;-0.0;"—"'), ("Apoyo (tabla 6.6.3.1.1)", 26, "texto"),
          ("h mín (cm)", 9, "resultado", '0.00;-0.00;"—"'), ("h ≥ h mín", 9, "texto"), ("Δ inmediata (cm)", 10, "resultado", CERO),
          ("Δ sostenida (cm)", 10, "resultado", CERO), ("λΔ", 7, "resultado", '0.00;-0.00;"—"'), ("Δ diferida (cm)", 10, "resultado", CERO),
          ("Δ total (cm)", 10, "resultado", CERO), ("Δ límite (cm)", 10, "resultado", '0.000;-0.000;"—"'), ("Δ/Δ lím", 9, "resultado", '0.000;-0.000;"—"'),
          ("Estado", 12, "texto")]
tL = TablaEnHoja(lb, hf, fila, 2, cols_L, 7, titulo="2. ESPESOR MÍNIMO Y FLECHAS A LARGO PLAZO (tabla 6.6.3.1.1 y 13.4.1.1)")
for i, k in enumerate(CLAROS):
    c = {n: tL.celda(i, j) for j, n in enumerate(["nom", "ap", "L", "tipo", "hmin", "ok", "fi", "fs", "lam", "fd", "ft", "flim", "rel", "est"])}
    a = A[k]
    ex = f'{ax(a["ex"])}="SI"'
    tL.poner(i, 0, NOMBRE_CLARO[k])
    tL.poner(i, 1, formula=f'IF({ex},"SI","NO")')
    tL.poner(i, 2, formula=f'IF({ex},{ax(a["L"])}*100,0)')
    if k[0] == "v":
        tL.poner(i, 3, formula=f'IF({ex},"Voladizo (L/10)","")')
        div = "10"
    else:
        m = int(k[1])
        ci = f'OR({m}>1,{P}ai>0,{P}ext_i="EMPOTRADO")'
        cd = f'OR({m}<{P}n,{P}ad>0,{P}ext_d="EMPOTRADO")'
        tL.poner(i, 3, formula=(f'IF({ex},IF(AND({ci},{cd}),"Dos extremos continuos (L/28)",IF(OR({ci},{cd}),'
                                f'"Un extremo continuo (L/24)","Simple (L/20)")),"")'))
        div = f"IF(AND({ci},{cd}),28,IF(OR({ci},{cd}),24,20))"
    tL.poner(i, 4, formula=f'IF({ex},{c["L"]}/{div}*{P}ffy,0)')
    tL.poner(i, 5, formula=f'IF({ex},IF({P}h>={c["hmin"]}-1E-9,"SI","NO"),"")')
    ii = I[k]
    for (col, mcel, iecel) in ((6, (ii["ma1"], ii["mac"], ii["ma2"]), ii["ieT"]), (7, (ii["ms1"], ii["msc"], ii["ms2"]), ii["ieS"])):
        m1, mc, m2 = mcel
        Lc = c["L"]
        if k == "vi":
            f = f"ABS({m2})*100000*{Lc}^2/(4*{P}Ec*{iecel})"
        elif k == "vd":
            f = f"ABS({m1})*100000*{Lc}^2/(4*{P}Ec*{iecel})"
        else:
            f = f"5*{Lc}^2/(48*{P}Ec*{iecel})*({mc}+0.1*({m1}+{m2}))*100000"
        tL.poner(i, col, formula=f'IF({ex},{f},0)')
    tL.poner(i, 8, formula=f'IF({ex},{P}lam,0)')
    tL.poner(i, 9, formula=f'IF({ex},{c["lam"]}*{c["fs"]},0)')
    tL.poner(i, 10, formula=f'IF({ex},{c["fi"]}+{c["fd"]},0)')
    tL.poner(i, 11, formula=f'IF({ex},IF({P}dana="SI",0.3+{c["L"]}/480,0.5+{c["L"]}/240),0)')
    tL.poner(i, 12, formula=f'IF({ex},{c["ft"]}/{c["flim"]},0)')
    tL.poner(i, 13, formula=f'IF({ex},IF({P}revfl="NO","INFORMATIVA",IF({c["rel"]}<=1,"CUMPLE","NO CUMPLE")),"N/A")')
    hf.condicional_mayor_que_1(tL.primera + i, tL.col0 + 12)
    for n_, cel in (("hmin", c["hmin"]), ("fi", c["fi"]), ("fs", c["fs"]), ("ft", c["ft"]), ("flim", c["flim"]), ("ie", ii["ieT"])):
        nombrar(f"{n_}_{k}", hf, cel)
hf.condicional_cumple(tL.primera, tL.col0 + 13, tL.ultima, tL.col0 + 13)
f_nota = tL.ultima + 2
nota_en(hf, f_nota, "Iag: sección agrietada de 1 m con n = Es/Ec, el lecho inferior a d de la varilla inferior mayor y el superior de "
                    "cada apoyo a h − r − 0.635 (sin acero de compresión); un extremo sin lecho superior toma Ig. Promedio de 13.4.3.5: "
                    "(I1 + I2 + 2I3)/4 con los dos extremos continuos, (I1 + 2I3)/3 con uno; en el volado, la del apoyo. Un volado o un "
                    "extremo empotrado cuentan como continuidad (como el motor). ρ′ = 0: el motor no cuenta el acero superior al centro.",
        22, alto=36)
hf.area_impresion = [(1, 1, f_nota, 23)]
hf.filas_titulo = (1, 2)

# ============================================================================= _DIAGRAMA
# Los puntos de la gráfica: 12 estaciones por claro (la de la mitad, dos veces: ahí cambia el MR del
# lecho superior de un apoyo al otro) con el momento de cada uno de los 15 casos y su envolvente. Un
# lugar sin claro repite el punto donde termina el anterior: la línea sigue sin quiebres ni huecos.
hd.poner(1, 1, "Puntos de la gráfica de la envolvente (hoja LOSA EN UNA DIRECCION). No se imprime.", estilo=es.xf(9, True, relleno=RELLENO_APARTADO))
XIS = [0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0]
enc = ["Claro", "ξ = x/L", "X (m)"] + [f"M caso {r + 1}" for r in range(NC)] + ["M máx", "M mín", "MR inferior", "−MR superior"]
s9 = es.xf(9, formato="0.0000")
for j, e in enumerate(enc):
    hd.poner(3, 1 + j, e, estilo=es.xf(9, True))
d0 = 4
fila = d0
mr_sup = rango_col(tS, 11, (7, 12))
for k in CLAROS:
    a = A[k]
    for n_e, xi in enumerate(XIS):
        hd.poner(fila, 1, NOMBRE_CLARO[k], estilo=s9)
        hd.poner(fila, 2, xi, estilo=s9)
        hd.poner(fila, 3, formula=f"{abs_(ANA, a['X0'])}+{xi}*({abs_(ANA, a['X1'])}-{abs_(ANA, a['X0'])})", estilo=s9)
        for r in range(NC):
            ml, mr = m_extremos(r, k)
            ml, mr = (abs_(ANA, x) if es_celda(x) else x for x in (ml, mr))
            w, L = abs_(ANA, C[r][k]), abs_(ANA, a["L"])
            ex = f'{abs_(ANA, a["ex"])}="SI"'
            fila_m = f"{abs_(ANA, tE.celda(r, 1))}:{abs_(ANA, tE.celda(r, 6)).split('!')[1]}"
            if k == "vi":
                f = f"IF({ex},-{w}*({xi}*{L})^2/2,{abs_(ANA, E[r][1])})"
            elif k == "vd":
                f = f"IF({ex},-{w}*((1-{xi})*{L})^2/2,INDEX({fila_m},{P}n+1))"
            else:
                f = f"IF({ex},{ml}*(1-{xi})+{mr}*{xi}+{w}*{L}^2*{xi}*(1-{xi})/2,INDEX({fila_m},{P}n+1))"
            hd.poner(fila, 4 + r, formula=f, estilo=s9)
        hd.poner(fila, 4 + NC, formula=f"MAX({ref(fila, 4)}:{ref(fila, 3 + NC)})", estilo=s9)
        hd.poner(fila, 5 + NC, formula=f"MIN({ref(fila, 4)}:{ref(fila, 3 + NC)})", estilo=s9)
        # MR del lecho inferior del claro (el del último claro donde no hay) y −MR del superior: el del
        # apoyo izquierdo en la primera mitad del claro y el del derecho en la segunda.
        ex = f'{abs_(ANA, a["ex"])}="SI"'
        ult = f"INDEX({rango_col(tS, 11, (1, 5))},{P}n)"
        hd.poner(fila, 6 + NC, formula=f"IF({ex},{P}mr_{k},{ult if k[0] == 'c' else P + 'mr_c1' if k == 'vi' else ult})", estilo=s9)
        if k == "vi":
            sup = f"{P}mr_a1"
        elif k == "vd":
            sup = f"INDEX({mr_sup},{P}n+1)"
        else:
            m = int(k[1])
            sup_ap = f"{P}mr_a{m}" if n_e <= 5 else f"{P}mr_a{m + 1}"
            sup = f"IF({ex},{sup_ap},INDEX({mr_sup},{P}n+1))"
        hd.poner(fila, 7 + NC, formula=f"-{sup}", estilo=s9)
        fila += 1
d1 = fila - 1
hd.ancho(1, 16)

# ============================================================================= LA HOJA PRINCIPAL
h.resumen([("Losa =", f"{P}tx_losa"), ("Armado =", f"{P}tx_arm"), ("Momentos y cortante de diseño =", f"{P}tx_mom"),
           ("Revisión que gobierna =", f"{P}tx_gob")])

h.apartado("1. GEOMETRÍA Y APOYOS (franja de 1 m de ancho)")
h.dato("Número de claros entre apoyos, n =", 3, None, "0", "n", nota="De 1 a 5; los volados van aparte", opciones=["1", "2", "3", "4", "5"])
for m, v in enumerate([3.00, 3.20, 3.00, 3.00, 3.00], start=1):
    h.dato(f"Claro {m} entre ejes de apoyos, L{m} =", v, "m", "0.00", f"L{m}",
           nota="De eje a eje de los apoyos" if m == 1 else (None if m <= 3 else f"Solo cuenta si n ≥ {m}"))
h.dato("Volado izquierdo (del eje del apoyo al borde), a izq. =", 0.0, "m", "0.00", "ai", nota="0 = sin volado")
h.dato("Volado derecho, a der. =", 1.00, "m", "0.00", "ad", nota="0 = sin volado")
EXTREMOS = ["ARTICULADO", "MONOLÍTICO", "EMPOTRADO"]
h.dato("Extremo izquierdo de la franja =", "MONOLÍTICO", nombre="ext_i", opciones=EXTREMOS,
       nota="ARTICULADO: apoyo simple · MONOLÍTICO: colado con su viga de borde (se analiza articulado y pide al menos wuLn²/24 en el "
            "paño, tabla 3.3.3.2) · EMPOTRADO: giro nulo. Con volado no cuenta")
h.dato("Extremo derecho de la franja =", "MONOLÍTICO", nombre="ext_d", opciones=EXTREMOS)
h.dato("Ancho de los apoyos (vigas o muros), b =", 25, "cm", "0.0", "b",
       nota="Mu y Vu se toman en el paño (6.6.4.3.1 y 6.6.4.4.2); 0 = en el eje")
h.dato("Espesor de la losa, h =", 12, "cm", "0.0", "h")
h.dato("Recubrimiento libre del refuerzo, r =", 2.0, "cm", "0.00", "r", nota="Del paño del concreto al de la varilla (4.13)")
h.dato("Clasificación de exposición =", "A1", nombre="exp", opciones=["A1", "A2", "B1", "B2", "C", "SOLO 4.13.2.2"],
       nota="Tabla 4.4.1: A1 interior de edificios. Con SOLO 4.13.2.2 no se aplica la tabla 4.13.3.1")
h.dato("Método de análisis pedido =", "ELÁSTICO", nombre="met", opciones=["ELÁSTICO", "COEFICIENTES"],
       nota="ELÁSTICO: viga continua con la alternancia de la viva (3.3.2.2, hoja ANALISIS) · COEFICIENTES: tabla 3.3.3.2 si se cumple 3.3.3.1")

h.apartado("2. MATERIALES")
h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc", nota="Tabla 2.2.6.3: mínimo 250 kg/cm² en concreto estructural")
h.dato("Clase del concreto =", "CLASE 1", nombre="clase", opciones=["CLASE 1", "CLASE 2"], nota="2.2: la Clase 2 solo en estructuras menores (2.2.3.1)")
h.dato("Agregado grueso =", "CALIZO", nombre="agr", opciones=["CALIZO", "BASÁLTICO"], nota="Cambia Ec y ff (tabla 2.2.1 y 2.2.7.3)")
h.dato("Acero, fy =", 4200, "kg/cm²", "#,##0", "fy", nota="Grado 42")
h.dato("Peso volumétrico del concreto, γc =", 2400, "kg/m³", "#,##0", "gc", nota="Para el peso propio de la losa")
h.resultado("Esfuerzo del bloque de compresión, f''c = 0.85f'c =", f"0.85*{P}fc", "kg/cm²", "0.0", "fpc", nota="3.6.1 e)")
h.resultado("Factor β1 =", f"IF({P}fc<=300,0.85,MAX(0.65,1.05-{P}fc/1400))", None, "0.000", "b1", nota="Ec. 3.6.1")
h.resultado("Módulo de elasticidad, Ec =",
            f'IF({P}clase="CLASE 2",8000*SQRT({P}fc),IF({P}fc>400,8500*SQRT({P}fc)+IF({P}agr="CALIZO",110000,50000),'
            f'IF({P}agr="CALIZO",14000,11000)*SQRT({P}fc)))', "kg/cm²", "#,##0", "Ec",
            nota="Tabla 2.2.1: Clase 1A 14 000√f'c (caliza) u 11 000√f'c (basalto); 1B 8 500√f'c + 110 000 o + 50 000; Clase 2 8 000√f'c")
h.resultado("Módulo de rotura nominal, ff =",
            f'IF({P}clase="CLASE 2",0.9*1.4*SQRT({P}fc),0.7*IF({P}fc>400,IF({P}agr="CALIZO",2.7,2.54),2)*SQRT({P}fc))', "kg/cm²", "0.00", "ff",
            nota="2.2.7.3: 0.7 del medio de la tabla 2.2.1 (2√f'c en 1A) y 0.9·1.4√f'c en Clase 2")
h.resultado("Módulo de elasticidad del acero, Es =", "2000000", "kg/cm²", "#,##0", "Es", nota="2.4.2.2.2")
h.resultado("Deformación de fluencia, εty =", f"IF(ABS({P}fy-4200)<1,0.002,{P}fy/{P}Es)", None, "0.0000", "ety",
            nota="3.8.2.4: 0.002 en Grado 42; fy/Es en los demás")
h.resultado("Relación modular, n = Es/Ec =", f"{P}Es/{P}Ec", None, "0.00", "nm")

h.apartado("3. CARGAS (sin factorizar, por metro cuadrado de losa)")
h.dato("Carga muerta adicional (sin el peso de la losa) =", 180, "kg/m²", "#,##0", "cma",
       nota="De su análisis de cargas: piso, mortero, instalaciones, plafón y lo que pide la NTC-Criterios")
h.resultado("Peso propio de la losa, γc·h =", f"{P}gc*{P}h/100", "kg/m²", "#,##0", "pp")
h.resultado("Carga muerta total, CM = adicional + peso propio =", f"{P}cma+{P}pp", "kg/m²", "#,##0", "cm")
h.dato("Carga viva máxima, Wm =", 250, "kg/m²", "#,##0", "wm", nota="NTC-Criterios, tabla 6.1.2.2 (oficinas): resistencia y flecha inmediata")
h.dato("Carga viva media, W =", 100, "kg/m²", "#,##0", "w", nota="NTC-Criterios, tabla 6.1.2.2: la que actúa en forma sostenida (flecha diferida)")
h.dato("Factor de carga de la carga muerta, FCM =", 1.3, None, "0.00", "fcm", nota="NTC-Criterios: 1.3 en el grupo B (1.5 en el A)")
h.dato("Factor de carga de la carga viva, FCV =", 1.5, None, "0.00", "fcv", nota="NTC-Criterios: 1.5 en el grupo B (1.7 en el A)")
h.resultado("Carga muerta factorizada, wD = FCM·CM =", f"{P}fcm*{P}cm/1000", "t/m", "0.0000", "wD", nota="Por metro de ancho de franja")
h.resultado("Carga viva factorizada, wL = FCV·Wm =", f"{P}fcv*{P}wm/1000", "t/m", "0.0000", "wL")
h.resultado("Carga última, wu = wD + wL =", f"{P}wD+{P}wL", "t/m", "0.0000", "wu", destacado=True)
h.resultado("¿Se alterna la carga viva? (Wm > 0.75·CM) =", f'IF({P}wm>0.75*{P}cm,"SI","NO")', nombre="alt", texto=True,
            nota="3.3.2.2.3: con Wm ≤ 0.75·CM basta la viva en todos los claros; si no, los patrones de 3.3.2.2.5")
h.resultado("Fracción de la viva factorizada en los patrones =", "0.75", None, "0.00", "frac", nota="3.3.2.2.5 a) y b)")

h.apartado("4. ANÁLISIS Y MOMENTOS DE DISEÑO (detalle en la hoja ANALISIS)")
h.resultado("Peralte para ubicar la sección crítica de cortante, d = h − r − 0.635 =", f"{P}h-{P}r-0.635", "cm", "0.00", "dd",
            nota="Con varilla #4, como el motor; Vu se toma a d del paño (6.6.4.4.2)")
razones = []
for m in range(1, 5):
    a_, b_ = f"{P}L{m}", f"{P}L{m + 1}"
    razones.append(f"IF({m}<{P}n,MAX({a_},{b_})<=1.2*MIN({a_},{b_})+1E-9,TRUE)")
ratios_ok = "AND(" + ",".join(razones) + ")"
h.resultado("¿Se cumplen las condiciones de 3.3.3.1 para los coeficientes? =",
            f'IF(AND({P}n>=2,{P}ai=0,{P}ad=0,{P}wm<=3*{P}cm,{ratios_ok}),"SI","NO: "&IF({P}n<2,"menos de dos claros; ","")&'
            f'IF(OR({P}ai>0,{P}ad>0),"hay volados; ","")&IF({P}wm>3*{P}cm,"viva mayor que 3 veces la muerta; ","")&'
            f'IF({ratios_ok},"","claros vecinos que difieren más de 20 %; "))', nombre="cond", texto=True,
            nota="3.3.3.1: prismática, carga uniforme, viva ≤ 3 veces la muerta, al menos dos claros, vecinos que no difieran más de 20 %")
h.resultado("Método de análisis usado =", f'IF(AND({P}met="COEFICIENTES",{P}cond="SI"),"COEFICIENTES","ELÁSTICO")', nombre="usa", texto=True,
            nota="Si se piden coeficientes y no se cumple 3.3.3.1, va el análisis elástico (como el motor); no se redistribuyen (3.3.3.3)")
inf_mu = rango_col(tS, 2, (0, 6))
sup_mu = rango_col(tS, 2, (7, 12))
h.resultado("Momento positivo de diseño máximo, M+ =", f"MAX({inf_mu})", "t·m/m", "0.000", "mpos", destacado=True)
NOMBRES_INF = ",".join(f'"{NOMBRE_CLARO[k].lower()}"' for k in CLAROS)
NOMBRES_SEC = ",".join(f'"{NOMBRE_CLARO[k].lower()}, inferior"' for k in CLAROS) + "," + ",".join(f'"apoyo {s}, superior"' for s in range(1, 7))
h.resultado("Sección del positivo máximo =", f'IF({P}mpos>0,CHOOSE(MATCH({P}mpos,{inf_mu},0),{NOMBRES_INF}),"—")', nombre="mpos_en", texto=True)
h.resultado("Momento negativo de diseño máximo (en el paño), M− =", f"MAX({sup_mu})", "t·m/m", "0.000", "mneg", destacado=True)
h.resultado("Apoyo del negativo máximo =", f'IF({P}mneg>0,"apoyo "&MATCH({P}mneg,{sup_mu},0),"—")', nombre="mneg_en", texto=True)
v_col = rango_col(tG, 9)
h.resultado("Cortante último máximo a d del paño, Vu =", f"MAX({v_col})", "t/m", "0.000", "vu", destacado=True,
            nota="Envolvente (o tabla 3.3.3.4 con coeficientes)")

h.apartado("5. FLEXIÓN DE TODAS LAS SECCIONES (detalle y armado en la hoja SECCIONES)")
db_inf = rango_col(tS, 5, (0, 6))
h.resultado("Varilla inferior mayor, db =", f"MAX({db_inf})", "cm", "0.000", "dbi")
h.resultado("Peralte efectivo del lecho inferior, d = h − r − db/2 =", f"{P}h-{P}r-{P}dbi/2", "cm", "0.00", "dinf",
            nota="Con la varilla inferior mayor: el del cortante y las flechas, como el motor")
h.resultado("Acero mínimo, As mín = 0.0018·b·h =", f"0.0018*100*{P}h", "cm²/m", "0.00", "asmin", nota="6.6.6.1.1")
h.resultado("Separación máxima, s máx = menor(3h; 45 cm) =", f"MIN(3*{P}h,45)", "cm", "0.0", "smax", nota="6.6.7.1.2")
fila_exp = f"MATCH({P}exp,{P}tab_rec_exp,0)"
col_fc = f"IFERROR(MATCH({P}fc,{P}tab_rec_fc,1),1)"
h.resultado("Recubrimiento libre mínimo = máx(db; 1.5 cm; 0.75·tabla 4.13.3.1) =",
            f'IF({P}exp="SOLO 4.13.2.2",MAX({P}dbi,1.5),MAX({P}dbi,1.5,0.75*INDEX({P}tab_rec,{fila_exp},{col_fc})/10))', "cm", "0.000", "rmin",
            nota="4.13.2.2 b) y 4.13.3.2 (columna del f'c tabulado inmediato inferior)")
h.revision("Revisión: Recubrimiento libre r ≥ mínimo", f"{P}rmin/{P}r", nota="4.13.2.2 b) y 4.13.3.2", nombre="rv_rec")
h.revision("Revisión: Flexión Mu ≤ MR en todas las secciones", f"MAX({rango_col(tS, 12)})", nota="5.2 y 6.6.5.1.1 (máximo de la hoja SECCIONES)",
           nombre="rv_flex")
h.revision("Revisión: Acero mínimo As ≥ 0.0018·b·h en todas las secciones", f"MAX({rango_col(tS, 13)})", nota="6.6.6.1.1", nombre="rv_amin")
h.revision("Revisión: Separación s ≤ menor(3h; 45 cm) en todas las secciones", f"MAX({rango_col(tS, 14)})", nota="6.6.7.1.2", nombre="rv_sep")
h.revision("Revisión: Secciones controladas por tensión, εt ≥ εty + 0.003", f"MAX({rango_col(tS, 15)})", nota="6.6.3.3.1 y tabla 3.8.2.2",
           nombre="rv_et")
dc_col = rango_col(tS, 12)
h.resultado("Sección que gobierna la flexión =", f'IF(MAX({dc_col})>0,CHOOSE(MATCH(MAX({dc_col}),{dc_col},0),{NOMBRES_SEC}),"—")', nombre="flex_en",
            texto=True)

h.apartado("6. CORTANTE A d DEL PAÑO, SIN ESTRIBOS (5.5.3.2.1)")
as_inf = rango_col(tS, 6, (0, 6))
h.resultado("Acero inferior menor de la franja =", f"MIN({as_inf})", "cm²/m", "0.00", "asinf",
            nota="El motor toma el ρ del acero inferior menor")
h.resultado("Cuantía, ρ = As/(b·d) =", f"{P}asinf/(100*{P}dinf)", None, "0.00000", "rho")
h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04d)) ≤ 1 =", f"MIN(1,SQRT(2/(1+0.04*{P}dinf)))", None, "0.000", "ls", nota="Ec. 5.5.3.2.1 b (d en cm)")
h.resultado("Resistencia, VcR = 0.75·2·λs·ρ^(1/3)·√f'c·b·d =", f"0.75*2*{P}ls*{P}rho^(1/3)*SQRT(MIN({P}fc,1000))*100*{P}dinf/1000", "t/m", "0.000", "vcr",
            nota="Ec. 5.5.3.2.1 a (λ = 1, concreto de peso normal; √f'c ≤ √1000, 5.5.2.4.1)")
h.revision("Revisión: Cortante Vu ≤ VcR", f"{P}vu/{P}vcr", nota="6.6.4.4.2 y 5.5.3.2.1; si Vu ≥ VcR la losa pide Av,mín (6.6.6.3.1)", nombre="rv_v")

h.apartado("7. ACERO POR CONTRACCIÓN Y TEMPERATURA (perpendicular al principal, 6.6.7.5.1)")
h.dato("Varilla # =", 3, None, "0", "nt", opciones=["3", "4", "5"])
h.dato("Separación, s =", 25, "cm", "0.0", "st")
h.resultado("Acero colocado, As = ab·100/s =", f"IF({P}st>0,PI()*({P}nt*2.54/8)^2/4*100/{P}st,0)", "cm²/m", "0.00", "ast")
h.resultado("Acero mínimo, 0.0018·b·h =", f"0.0018*100*{P}h", "cm²/m", "0.00", "astmin", nota="13.8.2.1.1")
h.resultado("Separación máxima, menor(5h; 45 cm) =", f"MIN(5*{P}h,45)", "cm", "0.0", "stmax", nota="6.6.7.5.2.1")
h.revision("Revisión: Temperatura As ≥ 0.0018·b·h", f"IF({P}ast>0,{P}astmin/{P}ast,99)", nota="13.8.2.1.1 y 6.6.6.4.1", nombre="rv_ast")
h.revision("Revisión: Separación s ≤ menor(5h; 45 cm)", f"{P}st/{P}stmax", nota="6.6.7.5.2.1", nombre="rv_st")

h.apartado("8. ESPESOR MÍNIMO Y FLECHAS (detalle en la hoja FLECHAS)")
h.dato("Duración de la carga sostenida =", 60, "meses", "0", "meses", nota="Tabla 13.4.4.1: 60 meses o más, ξ = 2")
h.dato("¿Soporta muros divisorios u otros elementos que se dañan con las flechas? =", "SI", nombre="dana", opciones=["SI", "NO"],
       nota="6.6.3.1.1 y 13.4.1.1 b): con SI, la flecha se revisa siempre contra 0.3 + L/480")
h.resultado("Factor por el acero, 0.4 + fy/7 000 =", f"IF(ABS({P}fy-4200)<1,1,0.4+{P}fy/7000)", None, "0.000", "ffy", nota="6.6.3.1.1.1 (1 en Grado 42)")
hmin_col = rango_col(tL, 4)
h.resultado("Espesor mínimo que gobierna, h mín =", f"MAX({hmin_col})", "cm", "0.00", "hmin", nota="Tabla 6.6.3.1.1 (L entre ejes)")
h.resultado("¿Se revisan las flechas? =", f'IF(OR({P}h<{P}hmin-1E-9,{P}dana="SI"),"SI","NO")', nombre="revfl", texto=True,
            nota="6.6.3.1.1: con h ≥ h mín en todos los claros y sin elementos que se dañen, la flecha es informativa")
h.resultado("Momento de inercia bruto, Ig = b·h³/12 =", f"100*{P}h^3/12", "cm⁴", "#,##0", "ig")
h.resultado("Momento de agrietamiento, Mag = ff·Ig/(h/2) =", f"{P}ff*{P}ig/({P}h/2)/100000", "t·m/m", "0.0000", "mag", nota="13.4.3.3")
h.resultado("Factor ξ por la duración de la carga sostenida =",
            f'IF({P}meses<=3,1,IF({P}meses>=60,2,IF({P}meses<=6,1+0.2*({P}meses-3)/3,IF({P}meses<=12,1.2+0.2*({P}meses-6)/6,'
            f'1.4+0.6*({P}meses-12)/48))))*IF({P}clase="CLASE 2",2,1)', None, "0.000", "xi", nota="Tabla 13.4.4.1 interpolada; ×2 en Clase 2 (13.4.4.2)")
h.resultado("Factor de la flecha diferida, λΔ = ξ/(1 + 50ρ′) =", f"{P}xi", None, "0.000", "lam", nota="Ec. 13.4.4.1 con ρ′ = 0, como el motor")
rel_col = rango_col(tL, 12)
h.resultado("Claro de la flecha que gobierna =", f'CHOOSE(MATCH(MAX({rel_col}),{rel_col},0),{NOMBRES_INF})', nombre="fl_en", texto=True)
h.resultado("Flecha total a largo plazo en ese claro, Δ =", f'INDEX({rango_col(tL, 10)},MATCH(MAX({rel_col}),{rel_col},0))', "cm", "0.000", "ft")
h.resultado("Flecha límite en ese claro =", f'INDEX({rango_col(tL, 11)},MATCH(MAX({rel_col}),{rel_col},0))', "cm", "0.000", "flim",
            nota="13.4.1.1: 0.5 + L/240, o 0.3 + L/480 si se dañan otros elementos")
h.revision("Revisión: Flechas Δ ≤ Δ límite en todos los claros", f"MAX({rel_col})", nota="13.4.1.1, 13.4.3 y 13.4.4 (N/A: el espesor la exime)",
           nombre="rv_fl", estado=f'IF({P}revfl="NO","N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')

h.apartado("9. DESARROLLO Y CORTE DEL REFUERZO (informativo: el motor no lo revisa en losas)")
db_sup = rango_col(tS, 5, (7, 12))
h.resultado("Varilla superior mayor, db =", f"MAX({db_sup})", "cm", "0.000", "dbs")
ld = (lambda db, psi: f"MAX({P}fy*{psi}*IF({P}fy<=5200,1,IF({P}fy<=5600,1.15,1.3))/(IF({db}<=6*2.54/8+1E-9,6.6,5.3)*SQRT(MIN({P}fc,700)))*{db},30)")
h.resultado("Ld de la varilla inferior mayor, barra recta =", ld(f"{P}dbi", "1"), "cm", "0.0", "ldi",
            nota="Tabla 14.4.2.4 (separación y recubrimiento amplios; ≥ 30 cm, 14.4.2.1)")
h.resultado("Factor por barra superior, ψp =", f"IF({P}h-{P}r-{P}dbs>30,1.3,1)", None, "0.0", "psip",
            nota="Tabla 14.4.2.6: 1.3 con más de 30 cm de concreto fresco abajo")
h.resultado("Ld de la varilla superior mayor, barra recta =", ld(f"{P}dbs", f"{P}psip"), "cm", "0.0", "lds", nota="Tabla 14.4.2.4")
h.resultado("Ldh de la varilla superior mayor con doblez de 90° =", f"MAX(0.075*{P}fy/SQRT(MIN({P}fc,700))*{P}dbs,8*{P}dbs,15)", "cm", "0.0", "ldh",
            nota="14.4.3.1 (ψe = ψr = ψc = 1): para anclar el lecho superior en las vigas de borde")
h.resultado("Prolongación más allá de donde ya no se necesita, máx(d; 12db) =", f"MAX({P}dinf,12*MAX({P}dbi,{P}dbs))", "cm", "0.0", "prol",
            nota="6.6.7.2.3")
h.nota("6.6.7.2.8: al menos la cuarta parte del refuerzo positivo se prolonga 15 cm dentro de los apoyos (la tercera parte en apoyos "
       "simples); el refuerzo continuo se ancla Ld más allá de donde ya no se necesita (6.6.7.2.4).")

h.apartado("10. TEXTOS DEL RESUMEN")
claros_txt = "&".join([f'IF({P}n>={m},IF({m}>1,", ","")&FIXED({P}L{m},2,TRUE),"")' for m in range(1, 6)])
h.resultado("Texto losa =",
            f'"h = "&FIXED({P}h,0,TRUE)&" cm · "&{P}n&IF({P}n=1," claro"," claros")&" ("&{claros_txt}&" m)"&'
            f'IF({P}ai>0," · volado izq. "&FIXED({P}ai,2,TRUE)&" m","")&IF({P}ad>0," · volado der. "&FIXED({P}ad,2,TRUE)&" m","")&'
            f'" · f\'c "&FIXED({P}fc,0,TRUE)', nombre="tx_losa", texto=True)
arm_inf = "&".join([f'IF({P}n>={m},IF({m}>1," / ","")&"#"&{P}var_c{m}&" @ "&{num_txt(P + "s_c" + str(m))},"")' for m in range(1, 6)])
arm_sup = "&".join([f'IF({P}n+1>={s},IF({s}>1," / ","")&IF({P}as_a{s}>0,"#"&{P}var_a{s}&" @ "&{num_txt(P + "s_a" + str(s))},"—"),"")'
                    for s in range(1, 7)])
h.resultado("Texto armado =",
            f'"Inferior "&{arm_inf}&IF({P}ai>0," (volado izq. #"&{P}var_vi&" @ "&{num_txt(P + "s_vi")}&")","")&'
            f'IF({P}ad>0," (volado der. #"&{P}var_vd&" @ "&{num_txt(P + "s_vd")}&")","")&'
            f'" · superior en apoyos "&{arm_sup}&" · temperatura #"&{P}nt&" @ "&{num_txt(P + "st")}',
            nombre="tx_arm", texto=True)
h.resultado("Texto momentos =",
            f'"M+ = "&FIXED({P}mpos,3,TRUE)&" ("&{P}mpos_en&") · M− = "&FIXED({P}mneg,3,TRUE)&" ("&{P}mneg_en&") t·m/m · Vu = "&'
            f'FIXED({P}vu,3,TRUE)&" t/m · "&{P}usa', nombre="tx_mom", texto=True)
REVS = [("rv_rec", "recubrimiento"), ("rv_flex", "flexión"), ("rv_amin", "acero mínimo"), ("rv_sep", "separación"),
        ("rv_et", "sección controlada por tensión"), ("rv_v", "cortante"), ("rv_ast", "acero por temperatura"),
        ("rv_st", "separación del acero por temperatura"), ("rv_fl", "flecha")]
dc_fl = f'IF({P}revfl="SI",{P}rv_fl,0)'
valores = [f"{P}{n}" if n != "rv_fl" else dc_fl for n, _ in REVS]
h.resultado("D/C que gobierna =", "MAX(" + ",".join(valores) + ")", None, "0.000", "dcmax")
cadena = '"—"'
for (n, t), v in reversed(list(zip(REVS, valores))):
    cadena = f'IF({P}dcmax={v},"{t}",{cadena})'
h.resultado("Revisión que gobierna =", cadena, nombre="gob", texto=True)
h.resultado("Texto gobierna =",
            f'"D/C = "&FIXED({P}dcmax,2,TRUE)&" ("&{P}gob&IF({P}gob="flexión",", "&{P}flex_en,IF({P}gob="flecha",", "&{P}fl_en,""))&")"&'
            f'IF({P}revfl="NO"," · flecha informativa: D/C "&FIXED({P}rv_fl,2,TRUE),"")', nombre="tx_gob", texto=True)

ap = h.apartado("11. ENVOLVENTE DE MOMENTOS Y MOMENTOS RESISTENTES (análisis elástico)")
f_graf = h.fila
h.espacio(23)
h.nota("Envolvente de los 15 casos de la hoja ANALISIS de eje a eje (con coeficientes, los momentos de diseño son los de la tabla "
       "3.3.3.2 y la gráfica sigue mostrando el análisis elástico). MR del lecho inferior en cada claro y −MR del superior, el de cada "
       "apoyo hasta la mitad de los claros vecinos (la hoja no conoce los cortes de las varillas). Momento positivo hacia arriba.")
h.finalizar()
lb.nombre(P + "estado", rango(HOJA, h._resumen[0], 3))
lb.nombre(P + "no_cumplen", rango(HOJA, h._resumen[1], 3))
for nm, r in list(lb.nombres):
    if nm.startswith(P + "rv_"):
        fila_rv = int(r.rsplit("$", 1)[1])
        lb.nombre(nm + "_est", rango(HOJA, fila_rv, 4))

# La gráfica, en el apartado 11, con los colores de STRUCTURAL DESIGN (ver PALETA_SD).
X = rango(DIA, d0, 3, d1, 3)
g = h.h.grafica(Grafica("Envolvente de momentos de diseño y momentos resistentes (t·m/m)", (f_graf, 2, f_graf + 22, 5),
                        "Posición en la franja (m)", "M (t·m/m)", formato_x="0.0", formato_y="0.00"))
g.serie("Mu máximo (envolvente)", X, rango(DIA, d0, 4 + NC, d1, 4 + NC), color=color("positivo"), ancho=2.0)
g.serie("Mu mínimo (envolvente)", X, rango(DIA, d0, 5 + NC, d1, 5 + NC), color=color("negativo"), ancho=2.0)
g.serie("MR lecho inferior", X, rango(DIA, d0, 6 + NC, d1, 6 + NC), color=color("resistente"), ancho=1.5)
g.serie("−MR lecho superior", X, rango(DIA, d0, 7 + NC, d1, 7 + NC), color=color("resistente"), ancho=1.5)
hoja_colores(lb, list(PALETA_SD.values()))

if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    lb.guardar(salida)
    print("escrito", salida)
