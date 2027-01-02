#!/usr/bin/env python3
"""
LIBRO «COLUMNAS DE CONCRETO - NTC 2023»: LA REVISIÓN DE UNA COLUMNA RECTANGULAR DE CONCRETO
REFORZADO CON LA NTC-CONCRETO 2023, COMO LA HACE EL MOTOR DE CADLINK (CadLink.Diseno, Concreto/Columnas)

    python3 tools/hojas_ntc/columnas.py

Escribe client/src/CadLink.App/Plantillas/Hojas/COLUMNAS DE CONCRETO - NTC 2023.xlsx con:

  COLUMNA        la hoja principal: datos (sección b × h con b en x y h en y, armado de esquinas e
                 intermedias por cara, estribos y grapas, materiales, ductilidad, esbeltez), las
                 propiedades de la sección y los puntos clave de sus diagramas de interacción, y las
                 revisiones de geometría (6.4.2.1.1, 8.4.2), refuerzo longitudinal (5.3.3.1, 6.4.3.1.1,
                 6.4.4.1, 7.4.4.1.1, 8.4.4, 14.2.3), flexocompresión (3.3.5, 5.3, 5.4.1.2), cortante
                 (5.5, 6.4.3.2, 7.4.2.1, 7.4.3, 8.4.6, 3.8.2.8.1), refuerzo transversal y confinamiento
                 (14.7, 6.4.4.4, 7.4.4.2, 8.4.5, 6.9.7, 7.9.2.4, 8.5.3) y traslapes en alta (8.4.4.5); al
                 final el apartado del diagrama de interacción 3D que dibuja CadLink.
  COMBINACIONES  24 renglones de demandas (Pu, Mux y Muy en los dos extremos, Vux, Vuy, βdns y la
                 parte lateral de los momentos) y, renglón por renglón, la esbeltez, los momentos de
                 diseño de la ubicación que gobierna, Bresler, los Mpr a la Pu y el cortante.
  DIAGRAMA       las capas de barras y los diagramas de interacción P–Mx y P–My (49 puntos cada uno:
                 nominal, de diseño y probable, una columna por capa) con sus gráficas y las demandas.
  NUDO           columna fuerte–viga débil (6.4.2.2, 7.4.2.2, 8.4.3) y cortante en el nudo (6.9, 7.9,
                 8.5) con los datos de las vigas que llegan (NudosDeColumnas).
  _ARMADO        (oculta) las varillas con sus coordenadas, las dos caras tipo con su soporte lateral
                 (hx, distancias libres, alternancia), las muestras de εt y las curvas de las gráficas.
  _COMB          (oculta) por combinación: la esbeltez en x y en y (EsbeltezDeColumnas.Amplificar), las
                 cinco demandas que revisa el motor (extremos y a lo largo) con Bresler, y el cortante.
  _MPR           (oculta) Mpr y Mn exactos a la Pu de cada combinación: bisección del eje neutro.
  _CADLINK3D     (oculta) los datos del diagrama de interacción 3D (bloque_cadlink_3d de libro.py).
  _COLORES       (oculta) los colores de las gráficas en el tema claro y en el oscuro de la app (los de
                 STRUCTURAL DESIGN; nombre definido CadLink_Colores: claro y oscuro, RRGGBB).
  ETABS          las columnas de concreto del modelo de ETABS, una por frame y por piso, y lo que da la
                 hoja COLUMNA con cada una: la llenan dos botones de CadLink que no están en el libro
                 (CadLinkColumnas.bas, en memoria): «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» y
                 «CALCULAR TODAS LAS COLUMNAS».
  _FUERZAS       (oculta) las fuerzas de esas columnas en sus dos extremos, como las da ETABS.

CÓMO SIGUE AL MOTOR (los incisos van en cada renglón):
  - El armado: ArmadosDeColumna.Rectangular. Cada barra con su centro a rec + de + db/2 de la cara,
    cada una con su diámetro; intermedias repartidas parejas entre las esquinas.
  - Los diagramas: SeccionArmada.Estado (3.6.1: εcu = 0.003, bloque f''c = 0.85f'c hasta a = β1c,
    no más que el peralte; acero elastoplástico con Es = 2×10⁶; las barras dentro del bloque
    descuentan f''c) en el meridiano θ = 90° (P–Mx) y θ = 0° (P–My). La sección es doblemente
    simétrica: ese meridiano es el corte uniaxial de SuperficieDeInteraccion. Los 49 puntos son la
    compresión pura, 47 de las 75 εt que muestrea el motor (todas cada 0.0001 entre −0.0011 y
    −0.0001, donde el tope PR,máx corta la curva, y las demás espaciadas) más la c del bloque en
    todo el peralte, y la tensión pura: cada punto de la hoja es un vértice de la poligonal del
    motor. FR por punto (tabla 3.8.2.2; con εty = 0.002 en Grado 42, 3.8.2.4). PR,máx con la
    excentricidad mínima de 5.3.2.1 en x y en y, como SuperficieDeInteraccion.PRMaxima.
  - Por combinación: EsbeltezDeColumnas.Amplificar en x y en y, las demandas de
    RevisionDeColumnas.Flexocompresion (extremo inferior, superior y, si hace falta, a lo largo con
    y sin la excentricidad mínima) y SuperficieDeInteraccion.Bresler (5.4.1.2 a y b), con PRx, PRy
    en el rayo de cada excentricidad y MRx, MRy en la carga Pu sobre la poligonal de diseño.
  - El cortante: CortanteDeColumnas (5.5.3.1.1 a y b con la carga axial, 5.5.2.2, Av,mín de
    6.4.3.2.1, tabla 6.4.4.4.5.1; en media y alta Ve = (Mpr⁺ + Mpr⁻)/H con el mayor Mpr en el
    intervalo de Pu con sismo, Vc = 0 en lo de 7.4.3.1 y 8.4.6.2.1, FR = 0.6 de 3.8.2.8.1). Los Mpr
    y Mn son exactos (bisección del eje neutro, como SeccionArmada.EstadoConCarga).
  - El confinamiento: RefuerzoTransversal, ArregloTransversal y ReglasDeColumnas.

Las fórmulas van en inglés y con comas; el libro no guarda resultados: después de escribirlo,
tools/recalcular-libro los guarda con el motor de CadLink.

Algoritmos adaptados de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
AGRADECIMIENTOS.md), a través del motor de CadLink; los cálculos son los de la NTC-Concreto 2023.
Escrito para CadLink.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (AZUL, GRIS_DESC, GRIS_NOTA, RELLENO_APARTADO, RELLENO_DATO, RELLENO_TABLA, VERDE_DATO, Grafica,  # noqa: E402
                   HojaDeCalculo, Libro, TablaEnHoja, bloque_cadlink_3d, letra, rango, ref)

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ARCHIVO = "COLUMNAS DE CONCRETO - NTC 2023.xlsx"
SALIDA = os.path.join(RAIZ, "client", "src", "CadLink.App", "Plantillas", "Hojas", ARCHIVO)

P = "co_"                 # prefijo de los nombres definidos
NMAX = 6                  # barras intermedias por cara que caben en la hoja
NCAP = NMAX + 4           # capas de barras por eje: esquinas, intermedias de la cara, NMAX laterales, intermedias, esquinas
NBAR = 4 + 4 * NMAX       # varillas posibles
NPOS = NMAX + 2           # posiciones de barra en una cara (dos esquinas y las intermedias)
NCOMB = 24                # combinaciones
NPTS = 49                 # puntos de cada diagrama: compresión pura, 47 muestras, tensión pura
NRAW = NPTS - 2           # muestras de εt de cada diagrama
NB = 24                   # pasos de la bisección del eje neutro (Mpr y Mn exactos)
NESP = 4                  # renglones especiales de cada bloque de _MPR (P = 0 y la columna de arriba del nudo)
NCASOS = 5                # demandas por combinación (RevisionDeColumnas.Flexocompresion)

VARILLAS = ["#3", "#4", "#5", "#6", "#8", "#10", "#12"]
ESTRIBOS = ["#2.5", "#3", "#4", "#5"]
SI_NO = ["SI", "NO"]
CASOS = ["extremo inferior", "extremo superior", "a lo largo (amplificados)", "a lo largo, excentricidad mínima en x",
         "a lo largo, excentricidad mínima en y"]

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css): la resistencia de diseño ϕPn–ϕMn va en
# --sb-phi, la nominal en --sb-text-dim y las demandas en verde (cumplen) o en rojo (--sb-fail), como
# los puntos de su diagrama 3D. Las gráficas llevan los del tema claro (Excel y la memoria son papel
# blanco); la hoja oculta «_COLORES» da el par del tema oscuro (CadLink_Colores: claro y oscuro,
# RRGGBB), la misma forma que los libros MUROS DE CONCRETO ARMADO, TRABES DUCTILES y ZAPATA COMBINADA.
COLORES = [
    # (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    ("Diseño ϕPn–ϕMn", "334155", "CBD5E1", "--sb-phi", "resistencia de diseño (con FR y el tope de compresión)"),
    ("Nominal Pn–Mn", "6B7280", "98A2AE", "--sb-text-dim", "resistencia nominal"),
    ("Cumple", "2E9D4A", "2E9D4A", "puntos de demanda que cumplen (diagrama 3D)", "demandas con D/C ≤ 1, igual en los dos temas"),
    ("No cumple", "DC2626", "DC2626", "--sb-fail", "demandas con D/C > 1, igual en los dos temas"),
]
COLOR = {serie: claro for serie, claro, _, _, _ in COLORES}

# Las fuerzas de una columna del segundo entrepiso de un edificio de cuatro niveles en Oaxaca (marcos
# de ductilidad media, Q = 3), ya factorizadas con la NTC-Criterios 2023: 1.3CM + 1.5CV; con sismo
# 1.1(CM + CVa) ± SX ± 0.3SY y ± 0.3SX ± SY, y 0.9CM con los mismos sismos. Pu positiva en
# compresión; Mux comprime la cara +y (va con SY), Muy la cara +x (va con SX). La parte lateral es la
# del sismo (Ms de 3.3.5.2.5): la que amplifica Fas en una columna no restringida.
EJEMPLO_COMB = [
    # nombre, sismo, Pu, Mux inf, Mux sup, Muy inf, Muy sup, Vux, Vuy, βdns, Mux,s inf, Mux,s sup, Muy,s inf, Muy,s sup
    ("1.3CM+1.5CV", "NO", 105.0, 2.5, -3.2, 1.8, -2.1, 1.4, 2.1, 0.6, 0, 0, 0, 0),
    ("1.1(CM+CVa)+SX+0.3SY", "SI", 85.5, 6.9, -6.8, 14.5, -12.8, 10.1, 5.0, 0.6, 4.8, -4.2, 13.0, -11.0),
    ("1.1(CM+CVa)−SX−0.3SY", "SI", 70.5, -2.7, 1.6, -11.5, 9.2, -7.7, -1.6, 0.6, -4.8, 4.2, -13.0, 11.0),
    ("1.1(CM+CVa)+0.3SX+SY", "SI", 84.8, 18.1, -16.6, 5.4, -5.1, 3.9, 12.8, 0.6, 16.0, -14.0, 3.9, -3.3),
    ("1.1(CM+CVa)−0.3SX−SY", "SI", 71.2, -13.9, 11.4, -2.4, 1.5, -1.5, -9.4, 0.6, -16.0, 14.0, -3.9, 3.3),
    ("0.9CM+SX+0.3SY", "SI", 63.3, 6.4, -6.5, 14.2, -12.4, 9.9, 4.8, 0.6, 4.8, -4.2, 13.0, -11.0),
    ("0.9CM−SX−0.3SY", "SI", 48.3, -3.2, 1.9, -11.8, 9.6, -7.9, -1.8, 0.6, -4.8, 4.2, -13.0, 11.0),
    ("0.9CM+0.3SX+SY", "SI", 62.6, 17.6, -16.3, 5.1, -4.7, 3.8, 12.6, 0.6, 16.0, -14.0, 3.9, -3.3),
    ("0.9CM−0.3SX−SY", "SI", 49.0, -14.4, 11.7, -2.7, 1.9, -1.6, -9.6, 0.6, -16.0, 14.0, -3.9, 3.3),
]


def n(x):
    """El nombre definido completo («fc» -> «co_fc»)."""
    return P + x


def si(nombre):
    """La condición «el dato es SI»."""
    return f'({n(nombre)}="SI")'


def oct_(nombre):
    """El número de una varilla («#4» → 4; «#2.5» → 2.5)."""
    return f'VALUE(SUBSTITUTE({n(nombre)},"#",""))'


def tol_max(lim):
    """«{C} ≤ límite» con la holgura de Revision del motor (1e-6 relativa)."""
    return f"{{C}}<={lim}+0.000001*MAX(1,ABS({lim}))"


def tol_min(lim):
    return f"{{C}}>={lim}-0.000001*MAX(1,ABS({lim}))"


def fr_de(et):
    """FR de la tabla 3.8.2.2 con estribos: 0.65 controlada por compresión, 0.9 por tensión y la recta entre las dos."""
    ety = n("ety")
    return f"IF({et}<={ety},0.65,IF({et}>={ety}+0.003,0.9,0.65+0.25*({et}-{ety})/0.003))"


def mayor(a, b):
    """El de mayor valor absoluto, con su signo (EsbeltezDeColumnas.Mayor: con empate, el primero)."""
    return f"IF(ABS({a})>=ABS({b}),{a},{b})"


def relacion_de_momentos(mi, ms):
    """M1/M2 con su signo: + en curvatura sencilla, − en doble; 1 si los dos son cero (3.3.5.2.1.1)."""
    return (f"IF(MAX(ABS({mi}),ABS({ms}))<1E-12,1,IF({mi}*{ms}>=0,1,-1)*MIN(ABS({mi}),ABS({ms}))/MAX(ABS({mi}),ABS({ms})))")


# ----------------------------------------------------------------------------- utilidades de hoja

def titulo_de_tabla(lb, h, titulo, descripcion, ancho, alto=52):
    """Título y descripción de una hoja de tablas (renglones 1 y 2), a lo ancho de la tabla."""
    es = lb.estilos
    h.ancho(1, 2)
    h.poner(1, 2, titulo, estilo=es.xf(14, True, horizontal="center"))
    h.combinar(1, 2, 1, 1 + ancho)
    h.alto(1, 24)
    h.poner(2, 2, descripcion, estilo=es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True))
    h.combinar(2, 2, 2, 1 + ancho)
    h.alto(2, alto)
    h.congelar = 3


def estilo_aux(lb, tipo="valor", formato="General"):
    """Estilos sencillos de las hojas auxiliares."""
    es = lb.estilos
    if tipo == "titulo":
        return es.xf(10, True, relleno=RELLENO_APARTADO)
    if tipo == "enc":
        return es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    if tipo == "texto":
        return es.xf(8, color=GRIS_DESC, ajustar=False)
    return es.xf(8, formato=formato, horizontal="center")


class Bloque:
    """
    Un bloque de una hoja auxiliar: título, encabezados y un renglón por combinación (o por punto).
    col(nombre) da la letra de su columna y c(nombre, i) la celda del renglón i (desde 0).
    """

    def __init__(self, lb, h, fila, col0, titulo, columnas, renglones):
        self.lb, self.h, self.fila, self.col0, self.renglones = lb, h, fila, col0, renglones
        self.nombres = [c[0] for c in columnas]
        self.primera = fila + 2
        h.poner(fila, col0, titulo, estilo=estilo_aux(lb, "titulo"))
        s_e = estilo_aux(lb, "enc")
        for j, (clave, enc, *_r) in enumerate(columnas):
            h.poner(fila + 1, col0 + j, enc, estilo=s_e)
            h.ancho(col0 + j, max(h.anchos.get(col0 + j, 0), 11))
        h.alto(fila + 1, 30)
        self.formatos = [c[2] if len(c) > 2 else "0.0000" for c in columnas]

    def j(self, clave):
        return self.nombres.index(clave)

    def col(self, clave):
        return letra(self.col0 + self.j(clave))

    def c(self, clave, i, absoluta=False):
        return ref(self.primera + i, self.col0 + self.j(clave), absoluta)

    def rng(self, clave, hoja=None):
        a = ref(self.primera, self.col0 + self.j(clave), True)
        b = ref(self.primera + self.renglones - 1, self.col0 + self.j(clave), True)
        return f"{hoja}!{a}:{b}" if hoja else f"{a}:{b}"

    def poner(self, clave, i, formula):
        j = self.j(clave)
        self.h.poner(self.primera + i, self.col0 + j, formula=formula, estilo=estilo_aux(self.lb, formato=self.formatos[j]))

    @property
    def ultima(self):
        return self.primera + self.renglones - 1


# ============================================================================= COLUMNA: los datos

DESCRIPCION = (
    "Revisión de una columna rectangular de concreto reforzado de b × h (b en x y h en y, como la «Base» y la «Altura» de la "
    "tabla de secciones de CadLink) con una varilla en cada esquina, barras intermedias en cada cara, estribo perimetral y grapas, "
    "con las combinaciones de la hoja «COMBINACIONES»: geometría y armado por grado de ductilidad, diagramas de interacción "
    "uniaxiales P–Mx y P–My por compatibilidad de deformaciones (hoja «DIAGRAMA»: nominal, de diseño con FR por punto y el tope "
    "de la excentricidad mínima, y probable), efectos de esbeltez por amplificación de momentos (3.3.5), flexocompresión biaxial "
    "con la fórmula de Bresler (5.4.1.2), cortante en las dos direcciones con la carga axial y por capacidad en ductilidad media "
    "y alta, y refuerzo transversal y confinamiento. Unidades: t, t·m, cm, m y kg/cm²; Pu positiva en compresión, Mux comprime "
    "la cara +y y Muy la cara +x. Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver "
    "AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023.")

ALTA = f'{n("duc")}="ALTA"'
CAPL = f'({n("capl")}="SI")'
BAJA = f'{n("duc")}="BAJA"'


def columna_datos(lb):
    """La hoja principal: el resumen de arriba y los datos (apartados 1 a 5)."""
    h = HojaDeCalculo(lb, "COLUMNA", "DISEÑO DE COLUMNA DE CONCRETO (NTC-Concreto 2023)", DESCRIPCION, prefijo=P,
                      unidades="Unidades: t, t·m, m, cm, kg/cm²", ancho_nota=46)
    h.h.alto(2, 74)
    h.resumen([
        ("Columna =", f'"Columna de "&TEXT({n("b")},"0.#")&" × "&TEXT({n("h")},"0.#")&" cm (b en x, h en y), H = "&TEXT({n("alt")},"0.00")'
                      f'&" m, f\'c = "&TEXT({n("fc")},"0")&" kg/cm², fy = "&TEXT({n("fy")},"#,##0")&" kg/cm², ductilidad "&LOWER({n("duc")})'),
        ("Armado =", f'{n("txtarm")}&" (ρ = "&TEXT(100*{n("rho")},"0.00")&" %); estribo "&{n("ve")}&" con "&{n("gx")}&" grapa(s) paralela(s) a x y "'
                     f'&{n("gy")}&" a y: @ "&TEXT({n("so")},"0.#")&" cm en lo = "&TEXT({n("lo")},"0")&" cm, @ "&TEXT({n("s")},"0.#")&" cm en el centro"'),
        ("Flexocompresión =", f'IF({n("ncomb")}=0,"sin combinaciones","D/C = "&TEXT({n("dcmax")},"0.000")&" con Bresler (5.4.1.2), «"&{n("dcnom")}&"», "&{n("dcub")}'
                              f'&"; PR,máx = "&TEXT({n("PRmax")},"0.0")&" t")'),
        ("Cortante =", f'"V/VR = "&TEXT({n("vrx")},"0.000")&" en x y "&TEXT({n("vry")},"0.000")&" en y"&IF({CAPL},"; Ve por capacidad = "'
                       f'&TEXT({n("Vex")},"0.0")&" t en x y "&TEXT({n("Vey")},"0.0")&" t en y (8.4.6.1.1)","")'),
    ])

    h.apartado("1. GEOMETRÍA Y MATERIALES")
    h.dato("Ancho de la sección en x («Base» de CadLink), b =", 40, "cm", "0.0", "b", "La flexión My comprime la cara +x")
    h.dato("Peralte de la sección en y («Altura» de CadLink), h =", 50, "cm", "0.0", "h", "La flexión Mx comprime la cara +y")
    h.dato("Altura libre, H =", 2.70, "m", "0.00", "alt", "Hasta la cara inferior de la viga más peraltada (notación de la NTC)")
    h.dato("Recubrimiento libre al estribo =", 4.0, "cm", "0.0", "rec", "NTC-Concreto 2023, 4.13; al paño exterior del estribo")
    h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc", "Concreto Clase 1 (2.2); λ = 1, peso normal")
    h.dato("Agregado grueso =", "CALIZO", None, nombre="agr", opciones=["CALIZO", "BASALTICO"], nota="Tabla 2.2.1: cambia el módulo Ec")
    h.dato("Tamaño máximo del agregado =", 2.0, "cm", "0.0", "tma", "NTC-Concreto 2023, 14.2.3")
    h.dato("Acero longitudinal, fy =", 4200, "kg/cm²", "#,##0", "fy", "Es = 2×10⁶ kg/cm² (2.4.2.2.2)")
    h.dato("Acero de estribos y grapas, fyt =", 4200, "kg/cm²", "#,##0", "fyt",
           "El motor toma el fy del longitudinal; ≤ 4 200 (5 600 en alta) por cortante y ≤ 7 000 por confinamiento")

    h.apartado("2. ARMADO LONGITUDINAL (ArmadosDeColumna.Rectangular)")
    h.dato("Varilla de las cuatro esquinas =", "#8", None, nombre="vesq", opciones=VARILLAS)
    h.dato("Barras intermedias en cada cara de ancho b (arriba y abajo) =", 1, None, "0", "nx", f"De 0 a {NMAX}; repartidas parejas entre las esquinas")
    h.dato("Su varilla =", "#6", None, nombre="vx", opciones=VARILLAS)
    h.dato("Barras intermedias en cada cara de peralte h (a los lados) =", 2, None, "0", "ny", f"De 0 a {NMAX}")
    h.dato("Su varilla =", "#6", None, nombre="vy", opciones=VARILLAS)

    h.apartado("3. REFUERZO TRANSVERSAL")
    h.dato("Varilla del estribo perimetral =", "#3", None, nombre="ve", opciones=ESTRIBOS)
    h.dato("Grapas paralelas a x (abrazan intermedias de las caras de peralte h) =", 1, None, "0", "gx",
           "Cada una suma una rama paralela a x (resiste Vx)")
    h.dato("Grapas paralelas a y (abrazan intermedias de las caras de ancho b) =", 1, None, "0", "gy", "Cada una suma una rama paralela a y")
    h.dato("Varilla de las grapas =", "#3", None, nombre="vg", opciones=ESTRIBOS, nota="6.4.4.4.2.6.c: no mayor que la del estribo")
    h.dato("Separación en la zona confinada de cada extremo, so =", 10, "cm", "0.0", "so")
    h.dato("Separación fuera de la zona confinada, s =", 12.5, "cm", "0.0", "s")
    h.dato("Longitud de la zona confinada en cada extremo, lo =", 60, "cm", "0", "lo", "Medida desde la cara del nudo")
    h.dato("Separación dentro del nudo (0: la de lo) =", 0, "cm", "0.0", "snu")
    h.dato("Separación a lo largo del traslape (0: la de fuera de lo) =", 0, "cm", "0.0", "stra", "En alta, la zona del traslape va confinada como lo (8.4.4.5)")
    h.dato("Nudo de arriba confinado por vigas en sus cuatro caras =", "NO", None, nombre="nuc", opciones=SI_NO,
           nota="6.9.5.2.5 en baja y media; 8.5.5.3 en alta: cambia el refuerzo del nudo")

    h.apartado("4. DUCTILIDAD Y UBICACIÓN")
    h.dato("Grado de ductilidad =", "MEDIA", None, nombre="duc", opciones=["BAJA", "MEDIA", "ALTA"],
           nota="Capítulos 6, 7 y 8; el del mayor Q de las dos direcciones (NTC-Sismo 4.2.c)")
    h.dato("Grupo de la estructura (NTC-Criterios) =", "B2", None, nombre="grupo", opciones=["A", "B1", "B2"],
           nota="6.4.2.1.1: dimensión mínima de 25 cm en el Subgrupo B2 y de 30 en los demás")
    h.dato("Columna de planta baja o del primer nivel sujeto a sismo =", "NO", None, nombre="pb", opciones=SI_NO,
           nota="6.4.4.4.2.4, 7.4.4.2.2 y 8.4.5.1.1: lo llega a H/2")
    h.dato("Ductilidad baja: columna en el tercio inferior de la estructura =", "SI", None, nombre="ter", opciones=SI_NO,
           nota="6.4.4.4.2.3: ahí se piden los extremos confinados")
    h.dato("Ductilidad baja: sistema dual (tabla 4.3.1 de la NTC-Sismo) =", "NO", None, nombre="dual", opciones=SI_NO,
           nota="6.4.4.4.1.4.1: solo 6.4.4.4.2.1 y 6.4.4.4.2.2")
    h.dato("Recibe elementos rígidos discontinuos (muros) con Pu sísmica > Ag·f'c/10 =", "NO", None, nombre="disc", opciones=SI_NO,
           nota="6.4.4.4.2.8, 7.4.4.2.6 y 8.4.5.6: confinada en toda su altura")
    h.dato("Ve en x que dan las vigas que llegan con su Mpr (0: sin límite) =", 0, "t", "0.00", "vvx", "8.4.6.1.1: Ve no necesita pasar de él")
    h.dato("Ve en y que dan las vigas que llegan con su Mpr (0: sin límite) =", 0, "t", "0.00", "vvy")

    h.apartado("5. EFECTOS DE ESBELTEZ (3.3.5)")
    h.dato("Para Mx: extremos restringidos lateralmente =", "NO", None, nombre="resx", opciones=SI_NO,
           nota="3.3.5.1.2; no restringidos: los efectos nunca se desprecian (3.3.5.2.2.2)")
    h.dato("Para Mx: factor de longitud efectiva, k =", 1.2, None, "0.00", "kx", "3.3.5.1.3; en no restringidas Pc se calcula con k ≥ 1")
    h.dato("Para Mx: Fas del entrepiso (0: estimarlo con la columna sola) =", 1.06, None, "0.000", "fasx",
           "Ec. 3.3.5.2.5.2.a (1/(1 − λest)) o b (1/(1 − ΣPu/0.75ΣPc))")
    h.dato("Para My: extremos restringidos lateralmente =", "NO", None, nombre="resy", opciones=SI_NO)
    h.dato("Para My: factor de longitud efectiva, k =", 1.2, None, "0.00", "ky")
    h.dato("Para My: Fas del entrepiso (0: estimarlo con la columna sola) =", 1.08, None, "0.000", "fasy")
    h.dato("Los momentos del análisis ya son de segundo orden (P-Δ) =", "NO", None, nombre="so2", opciones=SI_NO,
           nota="3.3.5.2.5.2.c: entonces Fas = 1")
    h.dato("Hay cargas transversales entre los apoyos =", "NO", None, nombre="cea", opciones=SI_NO, nota="3.3.5.2.4.4: Cm = 1")
    h.dato("βds para el Pc de las columnas no restringidas =", 0, None, "0.00", "bds", "3.3.5.2.5.2: 0 con sismo o viento")
    return h


# ============================================================================= la sección a una c dada

def ejes(eje):
    """(ancho perpendicular, peralte) de la flexión: Mx (eje «x») comprime la cara +y; My («y») la +x."""
    return ("b", "h") if eje == "x" else ("h", "b")


def _fs(c, eje, f):
    """El esfuerzo de cada capa menos f''c si queda dentro del bloque (SeccionArmada.Estado), como arreglo."""
    B, H = ejes(eje)
    D = n("cd" + eje)
    fy = n("fy") if f == "1" else f"{f}*{n('fy')}"
    a = f"MIN({n('b1')}*{c},{n(H)})"
    eps = f"{n('Es')}*0.003*({c}-{D})/{c}"
    # MAX(−fy, MIN(fy, x)) elemento por elemento: (|x + fy| − |x − fy|)/2.
    return f"(ABS({eps}+{fy})-ABS({eps}-{fy}))/2-({D}<{a})*{n('fcpp')}", a


def P_de(c, eje, f="1"):
    """Pn (t) con el eje neutro a la profundidad c (cm) desde la fibra más comprimida (3.6.1)."""
    B, H = ejes(eje)
    fs, a = _fs(c, eje, f)
    return f"({n('fcpp')}*{n(B)}*{a}+SUMPRODUCT({n('cA' + eje)},{fs}))/1000"


def M_de(c, eje, f="1"):
    """Mn (t·m) respecto del centroide con el eje neutro a la profundidad c (cm)."""
    B, H = ejes(eje)
    fs, a = _fs(c, eje, f)
    return f"({n('fcpp')}*{n(B)}*{a}*({n(H)}/2-{a}/2)+SUMPRODUCT({n('cA' + eje)},{fs},{n(H)}/2-{n('cd' + eje)}))/100000"


# ============================================================================= DIAGRAMA

D_CAPAS = 29               # título de la tabla de capas
D_GRAF1, D_GRAF2 = 5, 27   # renglones de las gráficas
D_X = 43                   # título de la tabla P–Mx nominal y de diseño
D_XP = D_X + NPTS + 4      # P–Mx probable
D_Y = D_XP + NPTS + 4      # P–My nominal y de diseño
D_YP = D_Y + NPTS + 4      # P–My probable

COLS_DIS = [
    # (clave, encabezado, ancho, formato, unidad)
    ("pt", "Punto", 6, "0", None),
    ("et", "εt de la muestra", 9, "0.00000", None),
    ("c", "c (cm)", 9, "0.00", None),
    ("a", "a = β1c ≤ peralte (cm)", 9, "0.00", None),
    ("cc", "Cc = f''c·ancho·a (t)", 9, "0.00", None),
] + [(f"f{i}", f"Capa {i} (t)", 8, "0.00", None) for i in range(1, NCAP + 1)] + [
    ("pn", "Pn (t)", 9, "0.00", None),
    ("mn", "Mn (t·m)", 9, "0.00", None),
    ("fr", "FR (tabla 3.8.2.2)", 7, "0.000", None),
    ("frp", "FR·Pn sin tope (t)", 9, "0.00", None),
    ("e0", "e = Mn/Pn (cm)", 8, "0.00", None),
    ("pr", "PR = FR·Pn ≤ PR,máx (t)", 9, "0.00", None),
    ("mr", "MR = FR·Mn (t·m)", 9, "0.00", None),
    ("e", "e = MR/PR (cm)", 8, "0.00", None),
    ("rt", "MR/|PR| en tensión (cm)", 8, "0.00", None),
    ("mni", "Mn con Pn entre las Pu con sismo (t·m)", 10, "0.00", None),
]
COLS_PRO = [
    ("pt", "Punto", 6, "0", None),
    ("c", "c (cm)", 9, "0.00", None),
] + [(f"f{i}", f"Capa {i} con 1.25fy (t)", 8, "0.00", None) for i in range(1, NCAP + 1)] + [
    ("pp", "Ppr (t)", 9, "0.00", None),
    ("mp", "Mpr (t·m)", 9, "0.00", None),
    ("mpi", "Mpr con Ppr entre las Pu con sismo (t·m)", 10, "0.00", None),
]


def jd(cols, clave):
    return [c[0] for c in cols].index(clave)


class TablaDiagrama:
    """Una tabla de puntos de DIAGRAMA: celdas por clave y renglón (0 a NPTS − 1)."""

    def __init__(self, t, cols):
        self.t, self.cols = t, cols

    def c(self, clave, i, absoluta=False):
        return self.t.celda(i, jd(self.cols, clave), absoluta)

    def rng(self, clave, hoja=True):
        return self.t.rango_columna(jd(self.cols, clave), hoja)


def capas(eje):
    """
    Las capas de barras de un eje: (descripción, área, coordenada, profundidad) como fórmulas. En P–Mx las
    capas van por su y, de la cara comprimida +y hacia la −y; en P–My por su x, de la +x a la −x.
    Esquinas, intermedias de la cara comprimida, NMAX lugares de intermedias laterales (las que no hay,
    con área cero), intermedias de la cara opuesta y esquinas (ArmadosDeColumna.Rectangular).
    """
    B, H = ejes(eje)
    esq, cara, lat = n("abe"), n("abx") if eje == "x" else n("aby"), n("aby") if eje == "x" else n("abx")
    ncara, nlat = (n("nxu"), n("nyu")) if eje == "x" else (n("nyu"), n("nxu"))
    vesq, vcara, vlat = n("vesq"), n("vx") if eje == "x" else n("vy"), n("vy") if eje == "x" else n("vx")
    ine, inc = n("ine"), n("inx") if eje == "x" else n("iny")
    ext = n("ye") if eje == "x" else n("xe")          # coordenada de las esquinas
    cint = n("yx") if eje == "x" else n("xy")         # coordenada de las intermedias de la cara comprimida
    cc = "y" if eje == "x" else "x"
    out = [(f'"2"&{vesq}&" (esquinas, {cc} > 0)"', f"2*{esq}", f"{ext}", f"{ine}"),
           (f'TEXT({ncara},"0")&{vcara}&" (intermedias de la cara {cc} > 0)"', f"{ncara}*{cara}", f"{cint}", f"{inc}")]
    for j in range(1, NMAX + 1):
        out.append((f'IF({j}<={nlat},"2"&{vlat}&" (intermedias laterales, {j}.ª desde {cc} > 0)","(no hay)")',
                    f"IF({j}<={nlat},2*{lat},0)", f"{ext}-2*{ext}*{j}/({nlat}+1)", f"{n(H)}/2-({ext}-2*{ext}*{j}/({nlat}+1))"))
    out.append((f'TEXT({ncara},"0")&{vcara}&" (intermedias de la cara {cc} < 0)"', f"{ncara}*{cara}", f"-{cint}", f"{n(H)}-{inc}"))
    out.append((f'"2"&{vesq}&" (esquinas, {cc} < 0)"', f"2*{esq}", f"-{ext}", f"{n(H)}-{ine}"))
    return out


def hoja_diagrama(lb, h):
    titulo_de_tabla(lb, h, "DIAGRAMAS DE INTERACCIÓN UNIAXIALES P–Mx Y P–My (NTC-Concreto 2023)",
                    "Puntos de los diagramas por compatibilidad de deformaciones (3.6.1): deformaciones planas, εcu = 0.003 en la fibra más "
                    "comprimida, bloque uniforme f''c = 0.85f'c hasta a = β1c (no más que el peralte), acero elastoplástico con Es = 2×10⁶ kg/cm² "
                    "y las barras que quedan dentro del bloque descuentan f''c. Una columna por capa de barras (las fuerzas, en t, positivas en "
                    "compresión). P–Mx: la cara +y comprimida; P–My: la +x; la sección es doblemente simétrica y el lado negativo es el espejo. "
                    "Las c salen de εt (la deformación del acero más alejado): 47 de las que muestrea el motor de CadLink (cada 0.0001 entre "
                    "−0.0011 y −0.0001, donde el tope PR,máx corta la curva), la del bloque en todo el peralte, la compresión pura y la tensión "
                    "pura. Diseño: FR por punto según εt (tabla 3.8.2.2; con estribos, sin el tope de 3.8.2.3 porque la sección y el armado son "
                    "simétricos) y el tope de compresión PR,máx de la excentricidad mínima de 5.3.2.1. Probable: 1.25fy y FR = 1 (8.2.4), para "
                    "el cortante por capacidad. Las gráficas llevan las demandas de «COMBINACIONES» con sus momentos de diseño: en verde las que "
                    "cumplen y en rojo las que no, según su D/C biaxial de Bresler.", len(COLS_DIS), alto=74)
    es = lb.estilos
    h.poner(3, 2, "Las demandas van con su Mu en cada plano; su color es el de su D/C biaxial (5.4.1.2): una demanda dentro de una curva "
                  "puede no cumplir por el momento del otro eje.", estilo=es.xf(8, cursiva=True, color=GRIS_NOTA))

    # --- las capas
    cap_cols = [("Capa", 6, "resultado", "0"), ("Barras", 30, "texto", "@"), ("A (cm²)", 9, "resultado", "0.000"),
                ("y o x (cm)", 9, "resultado", "0.000"), ("d desde la cara comprimida (cm)", 10, "resultado", "0.000")]
    tc = {}
    for k, eje in enumerate(("x", "y")):
        titulo = "CAPAS PARA P–Mx (POR SU y; LA CARA +y COMPRIMIDA)" if eje == "x" else "CAPAS PARA P–My (POR SU x; LA CARA +x COMPRIMIDA)"
        col = 2 + 7 * k
        t = TablaEnHoja(lb, h, D_CAPAS, col, cap_cols, NCAP, titulo=titulo)
        for i, (desc, area, coord, prof) in enumerate(capas(eje)):
            t.poner(i, 0, formula=f"{i + 1}")
            t.poner(i, 1, formula=desc)
            t.poner(i, 2, formula=area)
            t.poner(i, 3, formula=coord)
            t.poner(i, 4, formula=prof)
        lb.nombre(n("cA" + eje), t.rango_columna(2))
        lb.nombre(n("cd" + eje), t.rango_columna(4))
        tc[eje] = t
    for c in range(2, 2 + len(COLS_DIS)):
        h.ancho(c, 9)

    tablas = {}
    for eje, f_dis, f_pro in (("x", D_X, D_XP), ("y", D_Y, D_YP)):
        B, H = ejes(eje)
        M = "Mx" if eje == "x" else "My"
        caras = "+y" if eje == "x" else "+x"
        t = TablaEnHoja(lb, h, f_dis, 2, [(c[1], c[2], "resultado", c[3], c[4]) for c in COLS_DIS], NPTS,
                        titulo=f"DIAGRAMA P–{M}, NOMINAL Y DE DISEÑO (LA CARA {caras} COMPRIMIDA)")
        td = TablaDiagrama(t, COLS_DIS)
        tp_ = TablaEnHoja(lb, h, f_pro, 2, [(c[1], c[2], "resultado", c[3], c[4]) for c in COLS_PRO], NPTS,
                          titulo=f"DIAGRAMA P–{M} PROBABLE (1.25fy, FR = 1; 8.2.4)")
        tp = TablaDiagrama(tp_, COLS_PRO)
        A = [tc[eje].celda(i, 2, True) for i in range(NCAP)]
        Dd = [tc[eje].celda(i, 4, True) for i in range(NCAP)]
        raw = f"_ARMADO!${RAW_COL[eje]}${RAW_FILA}:${RAW_COL[eje]}${RAW_FILA + NRAW - 1}"
        fy, fcpp, Es, b1 = n("fy"), n("fcpp"), n("Es"), n("b1")
        for i in range(NPTS):
            C = lambda k: td.c(k, i)  # noqa: E731
            t.poner(i, jd(COLS_DIS, "pt"), formula=f"{i + 1}")
            tp_.poner(i, jd(COLS_PRO, "pt"), formula=f"{i + 1}")
            if i == 0:
                # Compresión pura: toda la sección a 0.003, el acero con el menor de fy y 0.003Es (SeccionArmada.CompresionPura).
                t.poner(i, jd(COLS_DIS, "et"), formula="-0.003")
                t.poner(i, jd(COLS_DIS, "c"), formula='"∞"')
                t.poner(i, jd(COLS_DIS, "a"), formula=n(H))
                t.poner(i, jd(COLS_DIS, "cc"), formula=f"{fcpp}*{n('Ag')}/1000")
                for k in range(NCAP):
                    t.poner(i, jd(COLS_DIS, f"f{k + 1}"), formula=f"{A[k]}*(MIN({fy},0.003*{Es})-{fcpp})/1000")
                    tp_.poner(i, jd(COLS_PRO, f"f{k + 1}"), formula=f"{A[k]}*(MIN(1.25*{fy},0.003*{Es})-{fcpp})/1000")
                t.poner(i, jd(COLS_DIS, "fr"), formula="0.65")
                tp_.poner(i, jd(COLS_PRO, "c"), formula='"∞"')
            elif i == NPTS - 1:
                # Tensión pura: todo el acero a −fy y el concreto agrietado (SeccionArmada.TensionPura).
                t.poner(i, jd(COLS_DIS, "et"), formula='"∞"')
                t.poner(i, jd(COLS_DIS, "c"), formula="0")
                t.poner(i, jd(COLS_DIS, "a"), formula="0")
                t.poner(i, jd(COLS_DIS, "cc"), formula="0")
                for k in range(NCAP):
                    t.poner(i, jd(COLS_DIS, f"f{k + 1}"), formula=f"-{A[k]}*{fy}/1000")
                    tp_.poner(i, jd(COLS_PRO, f"f{k + 1}"), formula=f"-{A[k]}*1.25*{fy}/1000")
                t.poner(i, jd(COLS_DIS, "fr"), formula="0.9")
                tp_.poner(i, jd(COLS_PRO, "c"), formula="0")
            else:
                c = C("c")
                a = C("a")
                t.poner(i, jd(COLS_DIS, "et"), formula=f"SMALL({raw},{i})")
                t.poner(i, jd(COLS_DIS, "c"), formula=f"0.003*{n('dt' + eje)}/(0.003+{C('et')})")
                t.poner(i, jd(COLS_DIS, "a"), formula=f"MIN({b1}*{c},{n(H)})")
                t.poner(i, jd(COLS_DIS, "cc"), formula=f"{fcpp}*{n(B)}*{a}/1000")
                for k in range(NCAP):
                    eps = f"{Es}*0.003*({c}-{Dd[k]})/{c}"
                    t.poner(i, jd(COLS_DIS, f"f{k + 1}"),
                            formula=f"{A[k]}*(MAX(-{fy},MIN({fy},{eps}))-IF({Dd[k]}<{a},{fcpp},0))/1000")
                    tp_.poner(i, jd(COLS_PRO, f"f{k + 1}"),
                              formula=f"{A[k]}*(MAX(-1.25*{fy},MIN(1.25*{fy},{eps}))-IF({Dd[k]}<{a},{fcpp},0))/1000")
                t.poner(i, jd(COLS_DIS, "fr"), formula=fr_de(C("et")))
                tp_.poner(i, jd(COLS_PRO, "c"), formula=f"{c}")
            f1, f2 = td.c("f1", i), td.c(f"f{NCAP}", i)
            brazos = ",".join(f"{td.c(f'f{k + 1}', i)}*({n(H)}/2-{Dd[k]})" for k in range(NCAP))
            t.poner(i, jd(COLS_DIS, "pn"), formula=f"{C('cc')}+SUM({f1}:{f2})")
            t.poner(i, jd(COLS_DIS, "mn"), formula=f"({C('cc')}*({n(H)}/2-{C('a')}/2)+SUM({brazos}))/100")
            t.poner(i, jd(COLS_DIS, "frp"), formula=f"{C('fr')}*{C('pn')}")
            t.poner(i, jd(COLS_DIS, "e0"), formula=f'IF({C("pn")}>0,100*{C("mn")}/{C("pn")},"—")')
            t.poner(i, jd(COLS_DIS, "pr"), formula=f"MIN({C('frp')},{n('PRmax')})")
            t.poner(i, jd(COLS_DIS, "mr"), formula=f"{C('fr')}*{C('mn')}")
            t.poner(i, jd(COLS_DIS, "e"), formula=f'IF({C("pr")}>0,100*{C("mr")}/{C("pr")},"—")')
            t.poner(i, jd(COLS_DIS, "rt"), formula=f'IF({C("pr")}<0,-100*{C("mr")}/{C("pr")},"—")')
            t.poner(i, jd(COLS_DIS, "mni"), formula=f"IF(AND({CAPL},{C('pn')}>={n('psmin')},{C('pn')}<={n('psmax')}),{C('mn')},0)")
            g1, g2 = tp.c("f1", i), tp.c(f"f{NCAP}", i)
            brazos_p = ",".join(f"{tp.c(f'f{k + 1}', i)}*({n(H)}/2-{Dd[k]})" for k in range(NCAP))
            tp_.poner(i, jd(COLS_PRO, "pp"), formula=f"{C('cc')}+SUM({g1}:{g2})")
            tp_.poner(i, jd(COLS_PRO, "mp"), formula=f"({C('cc')}*({n(H)}/2-{C('a')}/2)+SUM({brazos_p}))/100")
            tp_.poner(i, jd(COLS_PRO, "mpi"),
                      formula=f"IF(AND({CAPL},{tp.c('pp', i)}>={n('psmin')},{tp.c('pp', i)}<={n('psmax')}),{tp.c('mp', i)},0)")
        for clave in ("et", "c", "pn", "mn", "fr", "frp", "e0", "pr", "mr", "e", "rt", "mni"):
            lb.nombre(n(f"d{clave}{eje}"), td.rng(clave))
        for clave in ("pp", "mp", "mpi"):
            lb.nombre(n(f"d{clave}{eje}"), tp.rng(clave))
        tablas[eje] = (td, tp)
    h.saltos = [D_CAPAS - 2, D_X - 2, D_XP - 2, D_Y - 2, D_YP - 2]
    h.area_impresion = [(1, 1, D_YP + NPTS + 1, 1 + len(COLS_DIS) + 1)]
    h.filas_titulo = (1, 1)
    return tablas


# ============================================================================= _ARMADO

RAW_FILA = 5                                   # primer renglón de las muestras de εt
RAW_COL = {"x": letra(33), "y": letra(34)}     # AG y AH


def hoja_armado(lb, h, tablas):
    """
    Las varillas (para el diagrama 3D), las dos caras tipo con su soporte lateral (ArregloTransversal.De),
    las muestras de εt de los diagramas, las c para la bisección, la descripción del armado y las curvas
    cerradas de las gráficas.
    """
    es = lb.estilos
    h.poner(1, 1, "Auxiliar de COLUMNAS DE CONCRETO: varillas, caras, muestras de εt y curvas de las gráficas (no se imprime).",
            estilo=estilo_aux(lb, "titulo"))
    nxu, nyu = n("nxu"), n("nyu")
    xe, ye, yx, xy = n("xe"), n("ye"), n("yx"), n("xy")
    out = {}

    # --- las varillas, en el orden de ArmadosDeColumna.Rectangular (cada cara, en sentido antihorario)
    bb = Bloque(lb, h, 3, 1, "VARILLAS (centro de la sección en el origen; X, Y desde la esquina de abajo a la izquierda)",
                [("i", "N°", "0"), ("g", "Grupo", "@"), ("v", "Varilla", "@"), ("db", "db (cm)", "0.000"), ("A", "Área (cm²)", "0.000"),
                 ("x", "x (cm)", "0.000"), ("y", "y (cm)", "0.000"), ("X", "X (cm)", "0.000"), ("Y", "Y (cm)", "0.000")], NBAR)
    filas = []
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        filas.append(("esquina", "1", n("vesq"), n("dbs"), f"{'-' if sx < 0 else ''}{xe}", f"{'-' if sy < 0 else ''}{ye}"))
    for lado, sy in (("cara b de abajo", -1), ("cara b de arriba", 1)):
        for j in range(1, NMAX + 1):
            filas.append((lado, f"{j}<={nxu}", n("vx"), n("dbx"), f"-{xe}+2*{xe}*{j}/({nxu}+1)", f"{'-' if sy < 0 else ''}{yx}"))
    for lado, sx in (("cara h de la derecha", 1), ("cara h de la izquierda", -1)):
        for j in range(1, NMAX + 1):
            filas.append((lado, f"{j}<={nyu}", n("vy"), n("dby"), f"{'-' if sx < 0 else ''}{xy}", f"-{ye}+2*{ye}*{j}/({nyu}+1)"))
    for i, (g, existe, v, db, x, y) in enumerate(filas):
        bb.poner("i", i, f"{i + 1}")
        bb.poner("g", i, f'"{g}"')
        bb.poner("v", i, f'IF({existe},{v},"")')
        bb.poner("db", i, f"IF({existe},{db},0)")
        bb.poner("A", i, f"PI()*{bb.c('db', i)}^2/4")
        bb.poner("x", i, f"IF({existe},{x},0)")
        bb.poner("y", i, f"IF({existe},{y},0)")
        bb.poner("X", i, f"IF({existe},{bb.c('x', i)}+{n('b')}/2,0)")
        bb.poner("Y", i, f"IF({existe},{bb.c('y', i)}+{n('h')}/2,0)")
    out["barras"] = bb

    # --- las caras tipo: la de ancho b (la de abajo, de izquierda a derecha; la de arriba es su imagen) y la de
    # peralte h (la de la derecha, de abajo hacia arriba). Grapas paralelas a y soportan intermedias de las caras b.
    COLS_CARA = [("p", "Posición", "0"), ("ex", "¿Hay barra?", "0"), ("tipo", "Tipo", "@"), ("s", "A lo largo de la cara (cm)", "0.000"),
                 ("q", "Distancia al eje (cm)", "0.000"), ("db", "db (cm)", "0.000"), ("sop", "¿Soporte lateral?", "0"),
                 ("ant", "Soportada anterior", "0"), ("sig", "Soportada siguiente", "0"), ("gap", "hx: a la soportada anterior (cm)", "0.000"),
                 ("lib", "Libre a la soportada más lejana de las vecinas (cm)", "0.000"), ("mal", "Dos seguidas sin soporte", "0"),
                 ("sep", "Entre centros a la anterior (cm)", "0.000"), ("lcc", "Libre a la anterior (cm)", "0.000"),
                 ("lmin", "Libre mínima 14.2.3 (cm)", "0.000"), ("mar", "Libre − mínima (cm)", "0.000"),
                 ("rcc", "Entre centros / máx. de 7.4.4.1.1", "0.000")]
    COLS_GRA = [("k", "Grapa", "0"), ("idx", "Intermedia que soporta (desde 0)", "0")]
    for clave, fila, nn, g, ext, perp_i, dbi, dim in (("b", 3, nxu, n("gy"), xe, yx, n("dbx"), n("b")),
                                                      ("h", 16, nyu, n("gx"), ye, xy, n("dby"), n("h"))):
        perp_e = ye if clave == "b" else xe
        gr = Bloque(lb, h, fila, 29, f"GRAPAS DE LA CARA {clave.upper()} (ReglasDeColumnas.IntermediasSoportadas)", COLS_GRA, NMAX)
        gu = f"MIN(MAX(INT({g}),0),{nn})"
        for k in range(NMAX):
            gr.poner("k", k, f"{k + 1}")
            gr.poner("idx", k, f"IF({k + 1}<={gu},MIN(MAX(ROUND({k + 1}*({nn}+1)/({gu}+1),0)-1,0),{nn}-1),-10)")
        cb = Bloque(lb, h, fila, 11, f"CARA {'DE ANCHO b (LA DE ABAJO)' if clave == 'b' else 'DE PERALTE h (LA DE LA DERECHA)'}: "
                    "SOPORTE LATERAL (14.7.3.4), hx Y SEPARACIONES", COLS_CARA, NPOS)
        for p in range(NPOS):
            C = lambda k, i=p: cb.c(k, i)  # noqa: E731
            esq = f"OR({p}=0,{p}={nn}+1)"
            cb.poner("p", p, f"{p}")
            cb.poner("ex", p, f"IF({p}<={nn}+1,1,0)")
            cb.poner("tipo", p, f'IF({C("ex")}=0,"",IF({esq},"esquina","intermedia"))')
            cb.poner("s", p, f"IF({C('ex')}=0,0,IF({p}=0,-{ext},IF({p}={nn}+1,{ext},-{ext}+2*{ext}*{p}/({nn}+1))))")
            cb.poner("q", p, f"IF({C('ex')}=0,0,IF({esq},{perp_e},{perp_i}))")
            cb.poner("db", p, f"IF({C('ex')}=0,0,IF({esq},{n('dbs')},{dbi}))")
            cb.poner("sop", p, f"IF({C('ex')}=0,0,IF({esq},1,IF(COUNTIF({gr.rng('idx')},{p}-1)>0,1,0)))")
            cb.poner("ant", p, "-1" if p == 0 else f"IF({C('ex')}=0,-1,IF({cb.c('sop', p - 1)}=1,{p - 1},{cb.c('ant', p - 1)}))")
            cb.poner("sig", p, "-1" if p == NPOS - 1 else f"IF(OR({C('ex')}=0,{p}>={nn}+1),-1,IF({cb.c('sop', p + 1)}=1,{p + 1},{cb.c('sig', p + 1)}))")

            def dist(q):
                return (f"SQRT(({C('s')}-INDEX({cb.rng('s')},{q}+1))^2+({C('q')}-INDEX({cb.rng('q')},{q}+1))^2)")

            def libre(q):
                return f"({dist(q)}-({C('db')}+INDEX({cb.rng('db')},{q}+1))/2)"
            cb.poner("gap", p, f"IF({C('ex')}=0,0,IF({C('sop')}=0,0,IF({C('ant')}<0,0,{dist(C('ant'))})))")
            cb.poner("lib", p, f"IF({C('ex')}=0,0,IF({C('sop')}=1,0,MAX(IF({C('ant')}>=0,{libre(C('ant'))},0),IF({C('sig')}>=0,{libre(C('sig'))},0))))")
            if p == 0:
                for k in ("mal", "sep", "lcc", "lmin", "rcc"):
                    cb.poner(k, p, "0")
                cb.poner("mar", p, "1E+99")
            else:
                prev = lambda k: cb.c(k, p - 1)  # noqa: E731
                cb.poner("mal", p, f"IF({C('ex')}=0,0,IF(AND({C('sop')}=0,{prev('sop')}=0),1,0))")
                cb.poner("sep", p, f"IF({C('ex')}=0,0,SQRT(({C('s')}-{prev('s')})^2+({C('q')}-{prev('q')})^2))")
                cb.poner("lcc", p, f"IF({C('ex')}=0,0,{C('sep')}-({C('db')}+{prev('db')})/2)")
                cb.poner("lmin", p, f"IF({C('ex')}=0,0,MAX(1.5*MAX({C('db')},{prev('db')}),1.5*{n('tma')},4))")
                cb.poner("mar", p, f"IF({C('ex')}=0,1E+99,{C('lcc')}-{C('lmin')})")
                cb.poner("rcc", p, f"IF({C('ex')}=0,0,{C('sep')}/MAX(20,{dim}/3))")
        out["cara" + clave] = cb

    # --- las muestras de εt (SuperficieDeInteraccion.MuestrasDeEt: 47 de sus 75) y la c del bloque en el peralte
    rb = Bloque(lb, h, 3, 32, "MUESTRAS DE εt DE LOS DIAGRAMAS (se ordenan con SMALL)", [("i", "N°", "0"), ("x", "εt para P–Mx", "0.000000"),
                                                                                       ("y", "εt para P–My", "0.000000")], NRAW)
    etl, ety = n("etl"), n("ety")
    q = f"{ety}*30/{etl}"
    muestras = ([-0.0028, -0.0021, -0.0017, -0.0015, -0.0013] + [round(-0.0001 * i, 4) for i in range(11, 0, -1)])
    lista = [f"{m}" for m in muestras]
    lista.append("BLOQUE")
    lista += [f"{etl}*{i}/30" for i in range(0, 31, 2)]
    # εty es una de las de la transición en Grado 42 (0.002 = εtl·12/30): entonces va la siguiente impar.
    lista.append(f"IF(ABS({q}-2*ROUND({q}/2,0))<1E-9,{etl}*({q}+1)/30,{ety})")
    lista += [f"{etl}*(0.05/{etl})^({i}/12)" for i in range(1, 13)]
    lista.append("0.1")
    assert len(lista) == NRAW, len(lista)
    for i, v in enumerate(lista):
        rb.poner("i", i, f"{i + 1}")
        for eje in ("x", "y"):
            B, H = ejes(eje)
            if v == "BLOQUE":
                cbq = f"{n(H)}/{n('b1')}"
                rb.poner(eje, i, f"0.003*({n('dt' + eje)}-{cbq})/({cbq})")
            else:
                rb.poner(eje, i, v)
    assert RAW_COL["x"] == rb.col("x") and RAW_FILA == rb.primera

    # --- las c de cada punto para la bisección: la compresión pura con 1e9 veces el peralte y la tensión pura con 1e-7,
    # los extremos de SeccionArmada.EstadoConCarga.
    cn = Bloque(lb, h, 3, 36, "c DE CADA PUNTO PARA LA BISECCIÓN (cm)", [("i", "Punto", "0"), ("x", "P–Mx", "0.000000"), ("y", "P–My", "0.000000")], NPTS)
    for i in range(NPTS):
        cn.poner("i", i, f"{i + 1}")
        for eje in ("x", "y"):
            B, H = ejes(eje)
            td = tablas[eje][0]
            cn.poner(eje, i, f"1E9*{n(H)}" if i == 0 else (f"1E-7*{n(H)}" if i == NPTS - 1 else f"DIAGRAMA!{td.c('c', i, True)}"))
    lb.nombre(n("cnx"), rango("_ARMADO", cn.primera, cn.col0 + 1, cn.ultima, cn.col0 + 1))
    lb.nombre(n("cny"), rango("_ARMADO", cn.primera, cn.col0 + 2, cn.ultima, cn.col0 + 2))

    # --- las curvas cerradas de las gráficas: la rama positiva y su espejo
    cv = Bloque(lb, h, 3, 40, "CURVAS DE LAS GRÁFICAS (rama positiva y su espejo)",
                [("k", "N°", "0"), ("xmd", "MRx", "0.000"), ("xpd", "PR", "0.000"), ("xmn", "Mnx", "0.000"), ("xpn", "Pn", "0.000"),
                 ("ymd", "MRy", "0.000"), ("ypd", "PR", "0.000"), ("ymn", "Mny", "0.000"), ("ypn", "Pn", "0.000")], 2 * NPTS)
    for k in range(2 * NPTS):
        i = k if k < NPTS else 2 * NPTS - 1 - k
        sg = "" if k < NPTS else "-"
        cv.poner("k", k, f"{k + 1}")
        for eje in ("x", "y"):
            td = tablas[eje][0]
            cv.poner(eje + "md", k, f"{sg}DIAGRAMA!{td.c('mr', i, True)}")
            cv.poner(eje + "pd", k, f"DIAGRAMA!{td.c('pr', i, True)}")
            cv.poner(eje + "mn", k, f"{sg}DIAGRAMA!{td.c('mn', i, True)}")
            cv.poner(eje + "pn", k, f"DIAGRAMA!{td.c('pn', i, True)}")
    out["curvas"] = cv

    # --- la descripción del armado («4#8 + 6#6»), como ArmadoDeColumna.Descripcion: de la más gruesa a la más delgada
    da = Bloque(lb, h, 3, 54, "DESCRIPCIÓN DEL ARMADO", [("k", "Grupo", "@"), ("o", "Octavos", "0.##"), ("nb", "Barras", "0"),
                                                          ("L", "Diámetros distintos, de mayor a menor", "0.##"), ("N", "Cuántas", "0")], 3)
    os_ = [n("oesq"), f"IF({nxu}>0,{n('ox')},0)", f"IF({nyu}>0,{n('oy')},0)"]
    ns_ = ["4", f"2*{nxu}", f"2*{nyu}"]
    for i, (g, o, nb_) in enumerate(zip(("esquinas", "caras b", "caras h"), os_, ns_)):
        da.poner("k", i, f'"{g}"')
        da.poner("o", i, o)
        da.poner("nb", i, nb_)
    O = [da.c("o", i) for i in range(3)]
    Nn = [da.c("nb", i) for i in range(3)]
    da.poner("L", 0, f"MAX({','.join(O)})")
    da.poner("L", 1, "MAX(" + ",".join(f"IF({o}<{da.c('L', 0)},{o},0)" for o in O) + ")")
    da.poner("L", 2, "MAX(" + ",".join(f"IF({o}<{da.c('L', 1)},{o},0)" for o in O) + ")")
    for i in range(3):
        L = da.c("L", i)
        da.poner("N", i, f"IF({L}>0," + "+".join(f"({o}={L})*{nb_}" for o, nb_ in zip(O, Nn)) + ",0)")
    L0, L1, L2 = (da.c("L", i) for i in range(3))
    N0, N1, N2 = (da.c("N", i) for i in range(3))
    lb.nombre(n("txtarm"), rango("_ARMADO", da.primera + 3, da.col0, da.primera + 3, da.col0))
    h.poner(da.primera + 3, da.col0, formula=f'{N0}&"#"&{L0}&IF({L1}>0," + "&{N1}&"#"&{L1},"")&IF({L2}>0," + "&{N2}&"#"&{L2},"")',
            estilo=estilo_aux(lb, "texto"))

    # --- el número de cada varilla de los datos («#8» → 8)
    nv = Bloque(lb, h, 3, 60, "NÚMERO DE CADA VARILLA (octavos de pulgada)", [("k", "Varilla", "@"), ("o", "Número", "0.#")], 5)
    for i, (dato, nombre) in enumerate((("vesq", "oesq"), ("vx", "ox"), ("vy", "oy"), ("ve", "oe"), ("vg", "og"))):
        nv.poner("k", i, n(dato))
        nv.poner("o", i, oct_(dato))
        lb.nombre(n(nombre), rango("_ARMADO", nv.primera + i, nv.col0 + 1))

    # --- los puntos de las demandas en las gráficas: Pu donde cumplen o no (NA() en los que no van)
    dm = Bloque(lb, h, 3, 50, "DEMANDAS EN LAS GRÁFICAS", [("i", "N°", "0"), ("ycum", "Pu si cumple (t)", "0.00"), ("yno", "Pu si no cumple (t)", "0.00")], NCOMB)
    out["demandas"] = dm
    h.color_pestana = "FF7F7F7F"
    return out


# ============================================================================= COMBINACIONES

COLS_DEM = [
    # (clave, encabezado, ancho, tipo, formato, unidad)
    ("i", "N°", 5, "resultado", "0", None),
    ("kn", "Combinación", 24, "dato", "@", None),
    ("ks", "¿Sismo?", 7, "dato", "@", None),
    ("kp", "Pu (+ compresión)", 9, "dato", "0.00", "t"),
    ("kmxi", "Mux en el extremo inferior", 9, "dato", "0.00", "t·m"),
    ("kmxs", "Mux en el extremo superior", 9, "dato", "0.00", "t·m"),
    ("kmyi", "Muy en el extremo inferior", 9, "dato", "0.00", "t·m"),
    ("kmys", "Muy en el extremo superior", 9, "dato", "0.00", "t·m"),
    ("kvx", "Vux (va con Muy)", 8, "dato", "0.00", "t"),
    ("kvy", "Vuy (va con Mux)", 8, "dato", "0.00", "t"),
    ("kbd", "βdns (vacío: 0.6)", 7, "dato", "0.00", None),
    ("klxi", "Parte lateral de Mux inferior (Ms)", 9, "dato", "0.00", "t·m"),
    ("klxs", "Parte lateral de Mux superior (Ms)", 9, "dato", "0.00", "t·m"),
    ("klyi", "Parte lateral de Muy inferior (Ms)", 9, "dato", "0.00", "t·m"),
    ("klys", "Parte lateral de Muy superior (Ms)", 9, "dato", "0.00", "t·m"),
]
COLS_RES = [
    ("i", "N°", 5, "resultado", "0", None),
    ("rn", "Combinación", 24, "texto", "@", None),
    ("rex", "Esbeltez para Mx (3.3.5)", 22, "texto", "@", None),
    ("rey", "Esbeltez para My (3.3.5)", 22, "texto", "@", None),
    ("rub", "Demanda que gobierna", 16, "texto", "@", None),
    ("rmx", "Mux de diseño", 9, "resultado", "0.00", "t·m"),
    ("rmy", "Muy de diseño", 9, "resultado", "0.00", "t·m"),
    ("rprx", "PRx con ex = Muy/Pu", 9, "resultado", "0.00", "t"),
    ("rpry", "PRy con ey = Mux/Pu", 9, "resultado", "0.00", "t"),
    ("rpr", "PR (ec. 5.4.1.2.a)", 9, "resultado", "0.00", "t"),
    ("rec", "Ecuación", 10, "texto", "@", None),
    ("rdc", "D/C de flexo-compresión", 9, "resultado", "0.000", None),
    ("rmpx", "Mpr para Mx a la Pu", 9, "resultado", "0.00", "t·m"),
    ("rmpy", "Mpr para My a la Pu", 9, "resultado", "0.00", "t·m"),
    ("rvx", "V/VR en x", 8, "resultado", "0.000", None),
    ("rvy", "V/VR en y", 8, "resultado", "0.000", None),
    ("rest", "Estado", 10, "texto", "@", None),
]
C_DEM = 5                       # título de la tabla de demandas
C_RES = C_DEM + NCOMB + 4       # título de la de resultados


def jc(cols, clave):
    return [c[0] for c in cols].index(clave)


def cref(clave, i, absoluta=True):
    """La celda de la combinación i (desde 0) en la columna «clave» de la tabla de demandas."""
    return f"COMBINACIONES!{ref(C_DEM + 2 + i, 2 + jc(COLS_DEM, clave), absoluta)}"


def rref(clave, i, absoluta=True):
    return f"COMBINACIONES!{ref(C_RES + 2 + i, 2 + jc(COLS_RES, clave), absoluta)}"


def hoja_combinaciones(lb, h):
    titulo_de_tabla(lb, h, "COMBINACIONES DE DISEÑO DE LA COLUMNA (NTC-Concreto 2023)",
                    "Fuerzas de diseño de la columna, ya factorizadas con la NTC-Criterios: una combinación por renglón, hasta 24. Pu positiva "
                    "en compresión (en ETABS la compresión es negativa); Mux comprime la cara +y y Muy la cara +x, en los dos extremos (en "
                    "curvatura doble los dos momentos de un eje llevan signos contrarios); Vux es el cortante en x (va con Muy) y Vuy en y. "
                    "βdns: la carga axial sostenida entre la total (3.3.5.2.4.2). «Parte lateral»: la parte de cada momento que producen las "
                    "cargas que desplazan lateralmente (Ms de 3.3.5.2.5): solo cuenta en columnas no restringidas, donde se amplifica con Fas. "
                    "Abajo, por renglón: la esbeltez de cada eje (EsbeltezDeColumnas), la demanda que gobierna de las que revisa el motor "
                    "(extremos y, si hace falta, a lo largo con y sin la excentricidad mínima), Bresler (5.4.1.2), los Mpr con 1.25fy a la "
                    "Pu de la combinación y el cortante contra la resistencia (Ve por capacidad en ductilidad media y alta).",
                    len(COLS_DEM) + 2, alto=64)
    es = lb.estilos
    h.poner(3, 2, "Los renglones sin nombre no cuentan. Los detalles de cada demanda están en la hoja oculta «_COMB» y los Mpr exactos en «_MPR».",
            estilo=es.xf(8, cursiva=True, color=GRIS_NOTA))
    t = TablaEnHoja(lb, h, C_DEM, 2, [c[1:] for c in COLS_DEM], NCOMB, titulo="DEMANDAS (DATOS)")
    for i in range(NCOMB):
        ej = EJEMPLO_COMB[i] if i < len(EJEMPLO_COMB) else None
        t.poner(i, 0, formula=f"{i + 1}")
        for j, v in enumerate(ej if ej else (None,) * (len(COLS_DEM) - 1)):
            t.poner(i, 1 + j, v)
        h.lista(C_DEM + 2 + i, 2 + jc(COLS_DEM, "ks"), SI_NO)
    for c in COLS_DEM[1:]:
        lb.nombre(n(c[0]), t.rango_columna(jc(COLS_DEM, c[0])))
    tr = TablaEnHoja(lb, h, C_RES, 2, [c[1:] for c in COLS_RES], NCOMB, titulo="RESULTADOS POR COMBINACIÓN")
    for c in COLS_RES:
        lb.nombre(n(c[0] + "_"), tr.rango_columna(jc(COLS_RES, c[0]))) if c[0] != "i" else None
    for j, c in enumerate(COLS_DEM):
        h.ancho(2 + j, max(c[2], COLS_RES[j][2] if j < len(COLS_RES) else 0))
    for j in range(len(COLS_DEM), len(COLS_RES)):
        h.ancho(2 + j, COLS_RES[j][2])
    return t, tr


def llenar_resultados(lb, h, tr, cmb):
    """La tabla de resultados por combinación, de lo que calcula _COMB."""
    ex, ey, res, cx, cy = cmb["ex"], cmb["ey"], cmb["res"], cmb["cx"], cmb["cy"]
    mx_, my_ = cmb["mprx"], cmb["mpry"]
    for i in range(NCOMB):
        nom = cref("kn", i)
        S = lambda b, k: f"_COMB!{b.c(k, i, True)}"  # noqa: E731
        vacio = lambda f: f'IF({nom}="","",{f})'  # noqa: E731
        tr.poner(i, 0, formula=f"{i + 1}")
        tr.poner(i, jc(COLS_RES, "rn"), formula=vacio(nom))
        tr.poner(i, jc(COLS_RES, "rex"), formula=vacio(S(ex, "txt")))
        tr.poner(i, jc(COLS_RES, "rey"), formula=vacio(S(ey, "txt")))
        tr.poner(i, jc(COLS_RES, "rub"), formula=vacio(S(res, "ub")))
        for k, kk in (("rmx", "mx"), ("rmy", "my"), ("rprx", "prx"), ("rpry", "pry"), ("rpr", "pr"), ("rec", "ec"), ("rdc", "dc")):
            tr.poner(i, jc(COLS_RES, k), formula=vacio(S(res, kk)))
        tr.poner(i, jc(COLS_RES, "rmpx"), formula=vacio(f"_MPR!{mx_.c('M', i, True)}"))
        tr.poner(i, jc(COLS_RES, "rmpy"), formula=vacio(f"_MPR!{my_.c('M', i, True)}"))
        tr.poner(i, jc(COLS_RES, "rvx"), formula=vacio(S(cx, "ind")))
        tr.poner(i, jc(COLS_RES, "rvy"), formula=vacio(S(cy, "ind")))
        dcs = [tr.celda(i, jc(COLS_RES, k)) for k in ("rdc", "rvx", "rvy")]
        tr.poner(i, jc(COLS_RES, "rest"), formula=vacio(f'IF(AND({",".join(d + "<=1" for d in dcs)}),"CUMPLE","NO CUMPLE")'))
        f = tr.primera + i
        for k in ("rdc", "rvx", "rvy"):
            h.condicional_mayor_que_1(f, 2 + jc(COLS_RES, k))
    h.condicional_cumple(tr.primera, 2 + jc(COLS_RES, "rest"), tr.ultima, 2 + jc(COLS_RES, "rest"))
    h.area_impresion = [(1, 1, tr.ultima + 1, 2 + len(COLS_RES))]
    h.filas_titulo = (1, 1)
    h.saltos = [C_RES - 2]


# ============================================================================= _COMB

COLS_ESB = [("act", "¿Cuenta?", "0"), ("sis", "¿Sismo?", "0"), ("pu", "Pu (t)", "0.000"), ("mi", "M inferior (t·m)", "0.000"),
            ("ms", "M superior (t·m)", "0.000"), ("li", "Parte lateral inferior (t·m)", "0.000"), ("ls", "Parte lateral superior (t·m)", "0.000"),
            ("bd", "βdns", "0.00"), ("mmin", "Pu·emín (t·m)", "0.000"), ("rel", "M1/M2", "0.0000"), ("lim", "34 − 12M1/M2", "0.00"),
            ("desp", "Restringida: ¿se desprecian?", "0"), ("fas", "Fas (no restringida)", "0.0000"), ("fasinf", "Pu ≥ 0.75Pc de la columna sola", "0"),
            ("mid", "M inferior de diseño (t·m)", "0.000"), ("msd", "M superior de diseño (t·m)", "0.000"),
            ("lar", "¿Revisión a lo largo?", "0"), ("L", "Longitud para Pc (cm)", "0.0"), ("m2a", "M2 de los extremos (t·m)", "0.000"),
            ("rel2", "M1/M2 de diseño", "0.0000"), ("cm0", "Cm = 0.6 + 0.4M1/M2 ≥ 0.4", "0.0000"), ("pc", "Pc = π²(EI)ef/H'² (t)", "0.00"),
            ("inest", "Pu ≥ 0.75Pc", "0"), ("amp0", "Fab con Cm", "0.0000"), ("mcs", "Mc sin la mínima (t·m)", "0.000"),
            ("chk", "¿Gobierna Pu·emín?", "0"), ("m2", "M2 (t·m)", "0.000"), ("cm", "Cm", "0.0000"), ("fab", "Fab", "0.0000"),
            ("mc", "Mc = Fab·M2 (t·m)", "0.000"), ("ratio", "Pu/0.75Pc", "0.0000"), ("pmin", "Pu con sismo (mín.)", "0.000"),
            ("pmax", "Pu con sismo (máx.)", "0.000"), ("pall", "Pu de las que cuentan", "0.000"), ("txt", "Resumen", "@")]
COLS_CASO = [("act", "¿Se revisa?", "0"), ("pu", "Pu (t)", "0.000"), ("mx", "Mux (t·m)", "0.000"), ("my", "Muy (t·m)", "0.000"),
             ("ex", "ex = |Muy|/Pu (cm)", "0.000"), ("ey", "ey = |Mux|/Pu (cm)", "0.000"), ("kx", "Tramo de P–My", "0"),
             ("prx", "PRx (t)", "0.000"), ("ky", "Tramo de P–Mx", "0"), ("pry", "PRy (t)", "0.000"),
             ("inv", "1/PRx + 1/PRy − 1/PR0", "0.0000000"), ("pr", "PR (t)", "0.000"), ("r0", "PR/PR0", "0.0000"),
             ("mrx", "MRx a la Pu (t·m)", "0.000"), ("mry", "MRy a la Pu (t·m)", "0.000"),
             ("tkx", "Pu < 0: tramo de P–Mx", "0"), ("tpx", "Pu < 0: P en el rayo de (Pu, Mux) (t)", "0.000"), ("tdx", "Pu < 0: D/C radial con Mux", "0.0000"),
             ("tky", "Pu < 0: tramo de P–My", "0"), ("tpy", "Pu < 0: P en el rayo de (Pu, Muy) (t)", "0.000"), ("tdy", "Pu < 0: D/C radial con Muy", "0.0000"),
             ("ec", "Ecuación", "@"), ("dc", "D/C", "0.0000")]
COLS_COR = [("act", "¿Cuenta?", "0"), ("pu", "Pu (t)", "0.000"), ("vu", "|Vu| (t)", "0.000"), ("sis", "¿Sismo?", "0"),
            ("dem", "Cortante de diseño (t)", "0.000"), ("ax", "Pu/6Ag ≤ 0.05f'c (kg/cm²)", "0.000"),
            ("vca", "Vc ec. 5.5.3.1.1.a (t)", "0.000"), ("vcb", "Vc ec. 5.5.3.1.1.b (t)", "0.000"), ("vc0", "El mayor (t)", "0.000"),
            ("vc", "Vc con 5.5.3.1.2.a (t)", "0.000"), ("nulo", "¿Vc = 0 en lo?", "0"), ("vclo", "Vc en lo (t)", "0.000"),
            ("fr", "FR", "0.00"), ("vrlo", "VR en lo (t)", "0.000"), ("vrf", "VR fuera de lo (t)", "0.000"),
            ("ind", "V/VR (el mayor)", "0.0000"), ("tope", "FR(Vc + 2.2√f'c·bw·d) (t)", "0.000"), ("rt", "V/tope", "0.0000")]
COLS_RESU = [("s1", "D/C extremo inferior", "0.0000"), ("s2", "D/C extremo superior", "0.0000"), ("s3", "D/C a lo largo", "0.0000"),
             ("s4", "D/C emín en x", "0.0000"), ("s5", "D/C emín en y", "0.0000"), ("dc", "D/C que gobierna", "0.0000"),
             ("g", "Cuál", "0"), ("ub", "Ubicación", "@"), ("mx", "Mux (t·m)", "0.000"), ("my", "Muy (t·m)", "0.000"),
             ("prx", "PRx (t)", "0.000"), ("pry", "PRy (t)", "0.000"), ("pr", "PR (t)", "0.000"), ("ec", "Ecuación", "@")]


def rayo(e, eje):
    """
    La carga PR donde el rayo de excentricidad e (cm) toca la poligonal de diseño (con el tope) del eje:
    el tramo k → k + 1 donde e = MR/PR pasa por e, y la intersección con la recta M = e·P en ese tramo
    (SuperficieDeInteraccion.Relacion sobre el meridiano del eje). Devuelve (k, PR). El tramo es al menos el
    primero: los primeros puntos (la compresión pura y el tope) tienen MR = 0 con un residuo de redondeo de
    ±1E-15, y con un residuo positivo una demanda sin ese momento (e = 0, las de la excentricidad mínima en el
    otro eje) no contaba ninguno (k = 0) y daba #¡VALOR! en INDEX. Con k = 1 el rayo toca el primer tramo, el
    del tope.
    """
    E, P_, M_ = n(f"de{eje}"), n(f"dpr{eje}"), n(f"dmr{eje}")
    return f'MAX(1,COUNTIF({E},"<="&{e}))', (lambda k: (f"IFERROR(INDEX({P_},{k})+(({e}/100*INDEX({P_},{k})-INDEX({M_},{k}))/((INDEX({M_},{k}+1)-INDEX({M_},{k}))"
                                                 f"-{e}/100*(INDEX({P_},{k}+1)-INDEX({P_},{k}))))*(INDEX({P_},{k}+1)-INDEX({P_},{k})),INDEX({P_},{k}))"))


def rayo_tension(e, eje):
    """
    El rayo de una demanda con Pu < 0 sobre la poligonal de diseño del eje, del lado de la tensión: e =
    |M|/Pu (cm, negativa). Los puntos con PR < 0 tienen MR/|PR| decreciente hasta la tensión pura; el tramo
    es el de los que tienen MR/|PR| ≥ |e|, contados desde el primero en tensión (SuperficieDeInteraccion.
    Relacion con Pu < 0 en la flexión uniaxial). Devuelve (k, PR) como rayo().
    """
    P_, M_, R_ = n(f"dpr{eje}"), n(f"dmr{eje}"), n(f"drt{eje}")
    k = f'(COUNTIF({P_},">=0")+COUNTIF({R_},">="&(-{e})))'
    return k, (lambda kk: (f"IFERROR(INDEX({P_},{kk})+(({e}/100*INDEX({P_},{kk})-INDEX({M_},{kk}))/((INDEX({M_},{kk}+1)-INDEX({M_},{kk}))"
                           f"-{e}/100*(INDEX({P_},{kk}+1)-INDEX({P_},{kk}))))*(INDEX({P_},{kk}+1)-INDEX({P_},{kk})),INDEX({P_},{kk}))"))


def mr_en(pu, eje):
    """MR de diseño a la carga pu sobre la poligonal del eje (SuperficieDeInteraccion.Corte, con el tope): 0 fuera de ella."""
    P_, M_ = n(f"dpr{eje}"), n(f"dmr{eje}")
    k = f'COUNTIF({P_},">="&{pu})'
    return (f"IF(OR({k}=0,{k}>={NPTS}),0,IFERROR(INDEX({M_},{k})+({pu}-INDEX({P_},{k}))*(INDEX({M_},{k}+1)-INDEX({M_},{k}))"
            f"/(INDEX({P_},{k}+1)-INDEX({P_},{k})),INDEX({M_},{k})))")


def hoja_comb(lb, h):
    h.poner(1, 1, "Auxiliar de COLUMNAS DE CONCRETO: lo de cada combinación (no se imprime). Pu y Mu en t y t·m.", estilo=estilo_aux(lb, "titulo"))
    out = {}
    fila = 3
    for eje in ("x", "y"):
        M = "Mx" if eje == "x" else "My"
        b = Bloque(lb, h, fila, 2, f"ESBELTEZ PARA {M} (EsbeltezDeColumnas.Amplificar, 3.3.5)", COLS_ESB, NCOMB)
        fila += NCOMB + 4
        res, k_, fasd, esb, emin, I, pcs = (n("res" + eje), n("k" + eje), n("fas" + eje), n("esb" + eje),
                                            n("emin" + ("y" if eje == "x" else "x")), n("I" + eje), n("pcs" + eje))
        mi_, ms_, li_, ls_ = (("kmxi", "kmxs", "klxi", "klxs") if eje == "x" else ("kmyi", "kmys", "klyi", "klys"))
        for i in range(NCOMB):
            C = lambda k, i=i: b.c(k, i)  # noqa: E731
            b.poner("act", i, f'IF({cref("kn", i)}="",0,1)')
            b.poner("sis", i, f'IF(AND({C("act")}=1,{cref("ks", i)}="SI"),1,0)')
            b.poner("pu", i, f"N({cref('kp', i)})")
            b.poner("mi", i, f"N({cref(mi_, i)})")
            b.poner("ms", i, f"N({cref(ms_, i)})")
            b.poner("li", i, f"N({cref(li_, i)})")
            b.poner("ls", i, f"N({cref(ls_, i)})")
            b.poner("bd", i, f'IF(ISNUMBER({cref("kbd", i)}),{cref("kbd", i)},0.6)')
            b.poner("mmin", i, f"MAX({C('pu')},0)*{emin}/100")
            b.poner("rel", i, relacion_de_momentos(C("mi"), C("ms")))
            b.poner("lim", i, f"34-12*{C('rel')}")
            b.poner("desp", i, f'IF({res}="SI",IF(OR({esb}<{C("lim")},{C("pu")}<=0),1,0),0)')
            ra = f"MAX({C('pu')},0)/(0.75*{pcs})"
            b.poner("fas", i, f'IF({res}="SI",1,IF({n("so2")}="SI",1,IF({fasd}>0,MAX(1,{fasd}),IF({ra}>=1,1,MAX(1,1/(1-{ra}))))))')
            b.poner("fasinf", i, f'IF(AND({res}<>"SI",{n("so2")}<>"SI",NOT({fasd}>0)),IF({ra}>=1,1,0),0)')
            b.poner("mid", i, f'IF({res}="SI",{C("mi")},{C("mi")}-{C("li")}+{C("fas")}*{C("li")})')
            b.poner("msd", i, f'IF({res}="SI",{C("ms")},{C("ms")}-{C("ls")}+{C("fas")}*{C("ls")})')
            b.poner("lar", i, f'IF({C("act")}=0,0,IF({res}="SI",1-{C("desp")},IF({C("fasinf")}=1,0,IF({C("pu")}>0,'
                              f'IF({esb}>=35/SQRT({C("pu")}*1000/({n("fc")}*{n("Ag")})),1,0),0))))')
            b.poner("L", i, f'IF({res}="SI",{k_}*{n("Hcm")},{n("Hcm")})')
            b.poner("m2a", i, mayor(C("mid"), C("msd")))
            b.poner("rel2", i, relacion_de_momentos(C("mid"), C("msd")))
            b.poner("cm0", i, f'IF({n("cea")}="SI",1,MAX(0.4,0.6+0.4*{C("rel2")}))')
            b.poner("pc", i, f"IF({C('L')}>0,PI()^2*(0.4*{n('Ec')}*{I}/(1+MIN(MAX({C('bd')},0),1)))/{C('L')}^2/1000,1E+99)")
            b.poner("inest", i, f"IF({C('lar')}=1,IF({C('pu')}>=0.75*{C('pc')},1,0),0)")
            b.poner("amp0", i, f"IF(OR({C('lar')}=0,{C('inest')}=1),1,MAX(1,{C('cm0')}/(1-{C('pu')}/(0.75*{C('pc')}))))")
            b.poner("mcs", i, f"IF({C('lar')}=1,{C('amp0')}*{C('m2a')},{C('m2a')})")
            b.poner("chk", i, f"IF(AND({C('lar')}=1,ABS({C('m2a')})<{C('mmin')}),1,0)")
            b.poner("m2", i, f"IF({C('chk')}=1,IF({C('m2a')}<0,-1,1)*{C('mmin')},{C('m2a')})")
            b.poner("cm", i, f"IF({C('chk')}=1,1,{C('cm0')})")
            b.poner("fab", i, f"IF(OR({C('lar')}=0,{C('inest')}=1),1,MAX(1,{C('cm')}/(1-{C('pu')}/(0.75*{C('pc')}))))")
            b.poner("mc", i, f"IF({C('lar')}=1,{C('fab')}*{C('m2')},{C('m2a')})")
            b.poner("ratio", i, f"IF({C('lar')}=1,{C('pu')}/(0.75*{C('pc')}),IF({C('fasinf')}=1,{ra},0))")
            b.poner("pmin", i, f"IF({C('sis')}=1,{C('pu')},1E+99)")
            b.poner("pmax", i, f"IF({C('sis')}=1,{C('pu')},-1E+99)")
            b.poner("pall", i, f"IF({C('act')}=1,{C('pu')},-1E+99)")
            fab_t = f'IF({C("inest")}=1,"∞ (Pu ≥ 0.75Pc: inestable)",TEXT({C("fab")},"0.000"))'
            b.poner("txt", i, f'IF({C("act")}=0,"",IF({res}="SI",IF({C("desp")}=1,IF({C("pu")}<=0,"sin compresión: no hay efectos",'
                              f'"se desprecian: H\'/r = "&TEXT({esb},"0.0")&" < "&TEXT({C("lim")},"0.0")),"Cm = "&TEXT({C("cm")},"0.00")&", Fab = "&{fab_t}),'
                              f'"Fas = "&IF({C("fasinf")}=1,"∞ (inestable)",TEXT({C("fas")},"0.000"))&IF({C("lar")}=1,"; a lo largo Cm = "&TEXT({C("cm")},"0.00")'
                              f'&", Fab = "&{fab_t},"")))')
        out["e" + eje] = b
    ex, ey = out["ex"], out["ey"]
    # Cada columna de los bloques con su nombre (co_e + clave + eje): lo leen las sumas de COLUMNA y la prueba.
    for eje, b in (("x", ex), ("y", ey)):
        for k in b.nombres:
            lb.nombre(n(f"e{k}{eje}"), rango("_COMB", b.primera, b.col0 + b.j(k), b.ultima, b.col0 + b.j(k)))

    # --- las cinco demandas de cada combinación (RevisionDeColumnas.Flexocompresion) con Bresler (SuperficieDeInteraccion.Bresler)
    casos = []
    for c in range(NCASOS):
        b = Bloque(lb, h, fila, 2, f"DEMANDA {c + 1}: {CASOS[c].upper()} — BRESLER (5.4.1.2)", COLS_CASO, NCOMB)
        fila += NCOMB + 4
        for i in range(NCOMB):
            C = lambda k, i=i: b.c(k, i)  # noqa: E731
            X = lambda k, i=i: ex.c(k, i)  # noqa: E731
            Y = lambda k, i=i: ey.c(k, i)  # noqa: E731
            act = [f"{X('act')}", f"{X('act')}", f"IF(AND({X('act')}=1,OR({X('lar')}=1,{Y('lar')}=1)),1,0)",
                   f"IF(AND({X('act')}=1,{X('lar')}=1),IF(ABS({X('mc')}-{X('mcs')})>1E-9*ABS({X('mc')})+1E-12,1,0),0)",
                   f"IF(AND({Y('act')}=1,{Y('lar')}=1),IF(ABS({Y('mc')}-{Y('mcs')})>1E-9*ABS({Y('mc')})+1E-12,1,0),0)"][c]
            mx = [X("mid"), X("msd"), X("mcs"), X("mc"), "0"][c]
            my = [Y("mid"), Y("msd"), Y("mcs"), "0", Y("mc")][c]
            b.poner("act", i, act)
            b.poner("pu", i, X("pu"))
            b.poner("mx", i, mx)
            b.poner("my", i, my)
            b.poner("ex", i, f"IF({C('pu')}>0,ABS({C('my')})*100/{C('pu')},0)")
            b.poner("ey", i, f"IF({C('pu')}>0,ABS({C('mx')})*100/{C('pu')},0)")
            kx, fx = rayo(C("ex"), "y")
            ky, fy_ = rayo(C("ey"), "x")
            b.poner("kx", i, kx)
            b.poner("prx", i, fx(C("kx")))
            b.poner("ky", i, ky)
            b.poner("pry", i, fy_(C("ky")))
            b.poner("inv", i, f"IF(AND({C('prx')}>0,{C('pry')}>0),1/{C('prx')}+1/{C('pry')}-1/{n('PR0')},-1)")
            b.poner("pr", i, f"IF({C('inv')}>0,1/{C('inv')},0)")
            b.poner("r0", i, f"{C('pr')}/{n('PR0')}")
            b.poner("mrx", i, mr_en(C("pu"), "x"))
            b.poner("mry", i, mr_en(C("pu"), "y"))
            # Pu < 0: el rayo de (Pu, Mux) en P–Mx y el de (Pu, Muy) en P–My, del lado de la tensión.
            for e, mm in (("x", "mx"), ("y", "my")):
                tk, tf = rayo_tension(f"(ABS({C(mm)})*100/{C('pu')})", e)
                b.poner(f"tk{e}", i, f"IF({C('pu')}<0,{tk},0)")
                b.poner(f"tp{e}", i, f"IF({C('pu')}<0,{tf(C(f'tk{e}'))},0)")
                b.poner(f"td{e}", i, f"IF({C('pu')}<0,IF(ABS({C(mm)})<1E-12,{C('pu')}/{n('PRt')},IF({C(f'tp{e}')}<0,{C('pu')}/{C(f'tp{e}')},99)),0)")
            b.poner("ec", i, f'IF({C("pu")}>0,IF({C("r0")}<0.1,"5.4.1.2.b","5.4.1.2.a"),IF({C("pu")}=0,"Pu = 0","Pu < 0"))')
            eqb = f"IF(ABS({C('mx')})>0,ABS({C('mx')})/MAX({C('mrx')},1E-12),0)+IF(ABS({C('my')})>0,ABS({C('my')})/MAX({C('mry')},1E-12),0)"
            inest = f"OR({X('inest')}=1,{Y('inest')}=1,{X('fasinf')}=1,{Y('fasinf')}=1)"
            # Con Pu = 0 la relación radial uniaxial es M/MR(0); con los dos momentos, la suma es una cota superior de la
            # radial (la superficie es convexa: la D/C de una suma no pasa de la suma de las D/C). Con Pu < 0, la radial de
            # cada eje y, con los dos momentos, la menor de las dos cotas (Pu, Mux, 0) + (0, 0, Muy) y al revés.
            tension = (f"IF(ABS({C('my')})<1E-12,{C('tdx')},IF(ABS({C('mx')})<1E-12,{C('tdy')},"
                       f"MIN({C('tdx')}+ABS({C('my')})/MAX({n('MR0y')},1E-12),ABS({C('mx')})/MAX({n('MR0x')},1E-12)+{C('tdy')})))")
            b.poner("dc", i, f'IF({C("act")}=0,"",IF({inest},99,IF({C("pu")}>0,IF({C("r0")}<0.1,{eqb},{C("pu")}/{C("pr")}),'
                             f'IF({C("pu")}=0,{eqb},{tension}))))')
        casos.append(b)
        for k in b.nombres:
            lb.nombre(n(f"c{c + 1}{k}"), rango("_COMB", b.primera, b.col0 + b.j(k), b.ultima, b.col0 + b.j(k)))
    out["casos"] = casos

    # --- lo que gobierna en cada combinación: la primera de las de mayor D/C
    r = Bloque(lb, h, fila, 2, "LA DEMANDA QUE GOBIERNA CADA COMBINACIÓN", COLS_RESU, NCOMB)
    fila += NCOMB + 4
    for i in range(NCOMB):
        C = lambda k, i=i: r.c(k, i)  # noqa: E731
        for c in range(NCASOS):
            r.poner(f"s{c + 1}", i, f"N({casos[c].c('dc', i)})")
        r.poner("dc", i, f"MAX({C('s1')}:{C('s5')})")
        r.poner("g", i, f"MATCH({C('dc')},{C('s1')}:{C('s5')},0)")
        r.poner("ub", i, "CHOOSE(" + C("g") + "," + ",".join(f'"{x}"' for x in CASOS) + ")")
        for k in ("mx", "my", "prx", "pry", "pr", "ec"):
            r.poner(k, i, "CHOOSE(" + C("g") + "," + ",".join(casos[c].c(k, i) for c in range(NCASOS)) + ")")
    out["res"] = r

    # --- el cortante de cada combinación en x y en y (CortanteDeColumnas.Revisar)
    for d in ("x", "y"):
        b = Bloque(lb, h, fila, 2, f"CORTANTE EN {d.upper()} (CortanteDeColumnas.Revisar, 5.5)", COLS_COR, NCOMB)
        fila += NCOMB + 4
        bw, dd, ve, vmn = n("bw" + d), n("dv" + d), n("Ve" + d), n("vMn" + d)
        vsl, vsf, rho = n("vsl" + d), n("vsf" + d), n("rhot" + d)
        rfc = n("rfc")
        for i in range(NCOMB):
            C = lambda k, i=i: b.c(k, i)  # noqa: E731
            b.poner("act", i, ex.c("act", i))
            b.poner("pu", i, ex.c("pu", i))
            b.poner("vu", i, f"ABS(N({cref('kvx' if d == 'x' else 'kvy', i)}))")
            b.poner("sis", i, ex.c("sis", i))
            b.poner("dem", i, f"IF(AND({CAPL},{C('sis')}=1),MAX({ve},{C('vu')}),{C('vu')})")
            b.poner("ax", i, f"MIN({C('pu')}*1000/(6*{n('Ag')}),0.05*{n('fc')})")
            b.poner("vca", i, f"(0.5*{rfc}+{C('ax')})*{bw}*{dd}/1000")
            b.poner("vcb", i, f"(2*POWER(MAX({rho},0),1/3)*{rfc}+{C('ax')})*{bw}*{dd}/1000")
            b.poner("vc0", i, f"MAX({C('vca')},{C('vcb')})")
            techo, piso = f"1.25*{rfc}*{bw}*{dd}/1000", f"0.25*{rfc}*{bw}*{dd}/1000"
            b.poner("vc", i, f"MAX(0,IF({C('vc0')}>{techo},{techo},IF(AND({C('pu')}>=0,{C('vc0')}<{piso}),{piso},{C('vc0')})))")
            b.poner("nulo", i, f"IF(AND({CAPL},{C('sis')}=1,{C('pu')}<{n('Ag')}*{n('fc')}/20/1000,{ve}>=0.5*{C('dem')}),1,0)")
            b.poner("vclo", i, f"IF({C('nulo')}=1,0,{C('vc')})")
            b.poner("fr", i, f"IF(AND({ALTA},{C('sis')}=1,MIN({C('vclo')}+{vsl},{C('vc')}+{vsf})<{vmn}),0.6,0.75)")
            b.poner("vrlo", i, f"{C('fr')}*({C('vclo')}+{vsl})")
            b.poner("vrf", i, f"{C('fr')}*({C('vc')}+{vsf})")
            q = lambda vr: f"IF({vr}>1E-12,{C('dem')}/{vr},IF({C('dem')}>1E-12,1E+99,0))"  # noqa: E731
            b.poner("ind", i, f"IF({C('act')}=0,-1,MAX({q(C('vrlo'))},{q(C('vrf'))}))")
            b.poner("tope", i, f"0.75*({C('vc')}+2.2*{rfc}*{bw}*{dd}/1000)")
            b.poner("rt", i, f"IF({C('act')}=0,-1,{C('dem')}/{C('tope')})")
        out["c" + d] = b
        for k in b.nombres:
            lb.nombre(n(f"v{d}{k}"), rango("_COMB", b.primera, b.col0 + b.j(k), b.ultima, b.col0 + b.j(k)))
    h.color_pestana = "FF7F7F7F"
    return out


# ============================================================================= _MPR

COLS_MPR = ([("pu", "Pu (t)", "0.000"), ("k", "Tramo del diagrama", "0"), ("val", "¿Hay solución?", "0"), ("lo0", "ln c (abajo)", "0.000000"),
             ("hi0", "ln c (arriba)", "0.000000")]
            + [x for j in range(1, NB + 1) for x in ((f"p{j}", f"P en la mitad, paso {j} (t)", "0.000"), (f"lo{j}", f"ln c abajo {j}", "0.000000"),
                                                     (f"hi{j}", f"ln c arriba {j}", "0.000000"))]
            + [("cf", "c (cm)", "0.000000"), ("M", "M (t·m)", "0.0000"), ("Ms", "M si tiene sismo (t·m)", "0.0000"),
               ("Mmin", "M si tiene sismo, para el menor (t·m)", "0.0000")])
ESPECIALES = ["P = 0 (flexión pura)", "Columna de arriba del nudo: Pu mínima con sismo", "Columna de arriba del nudo: Pu máxima con sismo"]


def hoja_mpr(lb, h):
    """
    Mpr (1.25fy) y Mn (fy) a la Pu de cada combinación, exactos: la bisección del eje neutro de
    SeccionArmada.EstadoConCarga (en ln c), arrancando del tramo de la tabla de DIAGRAMA que tiene esa
    Pu; NB pasos bastan para la precisión del doble. Lo usa el cortante por capacidad (8.4.6.1.1), la
    regla de FR de 3.8.2.8.1 y la columna fuerte–viga débil (8.4.3.2).
    """
    h.poner(1, 1, "Auxiliar de COLUMNAS DE CONCRETO: Mpr y Mn exactos a la Pu de cada combinación, por bisección del eje neutro (no se imprime).",
            estilo=estilo_aux(lb, "titulo"))
    out = {}
    fila = 3
    for clave, eje, f, titulo in (("mprx", "x", "1.25", "Mpr PARA Mx (1.25fy)"), ("mpry", "y", "1.25", "Mpr PARA My (1.25fy)"),
                                  ("mnx", "x", "1", "Mn PARA Mx (fy)"), ("mny", "y", "1", "Mn PARA My (fy)")):
        b = Bloque(lb, h, fila, 2, titulo + " A LA Pu DE CADA COMBINACIÓN (renglones 25 a 27: P = 0 y la columna de arriba del nudo)",
                   COLS_MPR, NCOMB + len(ESPECIALES))
        fila += NCOMB + len(ESPECIALES) + 4
        Prng = n(("dpp" if f == "1.25" else "dpn") + eje)
        cn = n("cn" + eje)
        for i in range(NCOMB + len(ESPECIALES)):
            C = lambda k, i=i: b.c(k, i)  # noqa: E731
            if i < NCOMB:
                b.poner("pu", i, f'IF({cref("kn", i)}="",0,N({cref("kp", i)}))')
            else:
                b.poner("pu", i, ["0", n("nPamin"), n("nPamax")][i - NCOMB])
            b.poner("k", i, f'COUNTIF({Prng},">="&{C("pu")})')
            b.poner("val", i, f"IF(AND({C('k')}>=1,{C('k')}<={NPTS - 1}),1,0)")
            kk = f"MIN(MAX({C('k')},1),{NPTS - 1})"
            b.poner("lo0", i, f"LN(INDEX({cn},{kk}+1))")
            b.poner("hi0", i, f"LN(INDEX({cn},{kk}))")
            lo, hi = C("lo0"), C("hi0")
            for j in range(1, NB + 1):
                mid = f"EXP(({lo}+{hi})/2)"
                b.poner(f"p{j}", i, P_de(mid, eje, f))
                b.poner(f"lo{j}", i, f"IF({C(f'p{j}')}<{C('pu')},({lo}+{hi})/2,{lo})")
                b.poner(f"hi{j}", i, f"IF({C(f'p{j}')}<{C('pu')},{hi},({lo}+{hi})/2)")
                lo, hi = C(f"lo{j}"), C(f"hi{j}")
            b.poner("cf", i, f"EXP(({lo}+{hi})/2)")
            b.poner("M", i, f"IF({C('val')}=1,MAX(0,{M_de(C('cf'), eje, f)}),0)")
            if i < NCOMB:
                b.poner("Ms", i, f'IF(AND({cref("kn", i)}<>"",{cref("ks", i)}="SI"),{C("M")},0)')
                b.poner("Mmin", i, f'IF(AND({cref("kn", i)}<>"",{cref("ks", i)}="SI"),{C("M")},1E+99)')
            else:
                b.poner("Ms", i, "0")
                b.poner("Mmin", i, "1E+99")
        out[clave] = b
        lb.nombre(n("Ms" + clave), rango("_MPR", b.primera, b.col0 + b.j("Ms"), b.primera + NCOMB - 1, b.col0 + b.j("Ms")))
        lb.nombre(n("Mmin" + clave), rango("_MPR", b.primera, b.col0 + b.j("Mmin"), b.primera + NCOMB - 1, b.col0 + b.j("Mmin")))
        lb.nombre(n("M" + clave), rango("_MPR", b.primera, b.col0 + b.j("M"), b.ultima, b.col0 + b.j("M")))
    h.color_pestana = "FF7F7F7F"
    return out


# ============================================================================= COLUMNA: propiedades y puntos clave

def rayo_sin_tope(e, eje):
    """La P del rayo de excentricidad e (cm) sobre la poligonal de diseño SIN el tope (FR·Pn, FR·Mn): para PR,máx."""
    E, P_, M_ = n(f"de0{eje}"), n(f"dfrp{eje}"), n(f"dmr{eje}")
    k = f'COUNTIF({E},"<="&{e})'
    return (f"IFERROR(INDEX({P_},{k})+(({e}/100*INDEX({P_},{k})-INDEX({M_},{k}))/((INDEX({M_},{k}+1)-INDEX({M_},{k}))"
            f"-{e}/100*(INDEX({P_},{k}+1)-INDEX({P_},{k}))))*(INDEX({P_},{k}+1)-INDEX({P_},{k})),INDEX({P_},{k}))")


def columna_propiedades(h, lb, arm, mpr, cmb):
    """Apartados 6 y 7: materiales, varillas, coordenadas, la sección y los puntos clave de los diagramas."""
    h.apartado("6. MATERIALES, VARILLAS Y PROPIEDADES DE LA SECCIÓN")
    h.resultado("Altura libre en cm, H =", f"100*{n('alt')}", "cm", "0.0", "Hcm")
    h.resultado("Área bruta, Ag = b·h =", f"{n('b')}*{n('h')}", "cm²", "#,##0.0", "Ag")
    h.resultado("Esfuerzo del bloque equivalente, f''c = 0.85f'c =", f"0.85*{n('fc')}", "kg/cm²", "0.00", "fcpp", "NTC-Concreto 2023, 3.6.1.e")
    h.resultado("β1 =", f"IF({n('fc')}<=300,0.85,MAX(0.65,1.05-{n('fc')}/1400))", None, "0.000", "b1", "Ec. 3.6.1")
    h.resultado("Módulo de elasticidad del acero, Es =", "2000000", "kg/cm²", "#,##0", "Es", "NTC-Concreto 2023, 2.4.2.2.2")
    h.resultado("Deformación de fluencia para FR, εty =", f"IF(ABS({n('fy')}-4200)<1,0.002,{n('fy')}/{n('Es')})", None, "0.00000", "ety",
                "3.8.2.4: 0.002 en Grado 42")
    h.resultado("Fin de la zona de transición, εty + 0.003 =", f"{n('ety')}+0.003", None, "0.00000", "etl", "Tabla 3.8.2.2")
    h.resultado("Módulo de elasticidad del concreto, Ec =",
                f'IF({n("fc")}<=400,IF({n("agr")}="CALIZO",14000,11000)*SQRT({n("fc")}),8500*SQRT({n("fc")})+IF({n("agr")}="CALIZO",110000,50000))',
                "kg/cm²", "#,##0", "Ec", "Tabla 2.2.1: Clase 1A (hasta 400 kg/cm²) y 1B")
    h.resultado("√f'c para la fuerza cortante (f'c ≤ 1 000) =", f"SQRT(MIN({n('fc')},1000))", "kg/cm²", "0.000", "rfc", "NTC-Concreto 2023, 5.5.2.4.1")
    for clave, nom in (("esq", "Varilla de las esquinas"), ("x", "Varilla de las intermedias de las caras b"), ("y", "Varilla de las intermedias de las caras h"),
                       ("e", "Varilla del estribo"), ("g", "Varilla de las grapas")):
        o = {"esq": "oesq", "x": "ox", "y": "oy", "e": "oe", "g": "og"}[clave]
        d = {"esq": "dbs", "x": "dbx", "y": "dby", "e": "dbe", "g": "dbg"}[clave]
        a = {"esq": "abe", "x": "abx", "y": "aby", "e": "abt", "g": "abg"}[clave]
        h.resultado(f"{nom}: diámetro, db = n/8 de pulgada =", f"{n(o)}*2.54/8", "cm", "0.000", d, "Catálogo mexicano (CatalogoVarillas)" if clave == "esq" else None)
        h.resultado(f"{nom}: área =", f"PI()*{n(d)}^2/4", "cm²", "0.000", a)
    h.resultado("Intermedias que se usan por cara de ancho b =", f"MIN(MAX(INT({n('nx')}),0),{NMAX})", None, "0", "nxu")
    h.resultado("Intermedias que se usan por cara de peralte h =", f"MIN(MAX(INT({n('ny')}),0),{NMAX})", None, "0", "nyu")
    h.resultado("Número de barras longitudinales =", f"4+2*{n('nxu')}+2*{n('nyu')}", None, "0", "nbar")
    h.resultado("Armado longitudinal =", f"{n('txtarm')}", texto=True, nombre="txtarm2")
    h.resultado("Área de acero longitudinal, Ast =", f"4*{n('abe')}+2*{n('nxu')}*{n('abx')}+2*{n('nyu')}*{n('aby')}", "cm²", "0.00", "Ast")
    h.resultado("Cuantía, ρ = Ast/Ag =", f"{n('Ast')}/{n('Ag')}", None, "0.00000", "rho", destacado=True)
    h.resultado("Centro de las esquinas a la cara, rec + de + db/2 =", f"{n('rec')}+{n('dbe')}+{n('dbs')}/2", "cm", "0.000", "ine",
                "Las barras se apoyan en el estribo")
    h.resultado("Centro de las intermedias de las caras b a su cara =", f"{n('rec')}+{n('dbe')}+{n('dbx')}/2", "cm", "0.000", "inx")
    h.resultado("Centro de las intermedias de las caras h a su cara =", f"{n('rec')}+{n('dbe')}+{n('dby')}/2", "cm", "0.000", "iny")
    h.resultado("Esquinas: x = ±(b/2 − rec − de − db/2) =", f"{n('b')}/2-{n('ine')}", "cm", "0.000", "xe", "Desde el centro de la sección")
    h.resultado("Esquinas: y = ±(h/2 − rec − de − db/2) =", f"{n('h')}/2-{n('ine')}", "cm", "0.000", "ye")
    h.resultado("Intermedias de las caras b: y = ± =", f"{n('h')}/2-{n('inx')}", "cm", "0.000", "yx", "Repartidas parejas entre −x y +x de las esquinas")
    h.resultado("Intermedias de las caras h: x = ± =", f"{n('b')}/2-{n('iny')}", "cm", "0.000", "xy")
    h.resultado("Profundidad del acero extremo para Mx, dt =", f"{n('h')}/2+MAX({n('ye')},IF({n('nxu')}>0,{n('yx')},0))", "cm", "0.000", "dtx",
                "Para εt (tabla 3.8.2.2)")
    h.resultado("Profundidad del acero extremo para My, dt =", f"{n('b')}/2+MAX({n('xe')},IF({n('nyu')}>0,{n('xy')},0))", "cm", "0.000", "dty")
    h.resultado("Barra longitudinal más delgada, db =", f"MIN({n('oesq')},IF({n('nxu')}>0,{n('ox')},99),IF({n('nyu')}>0,{n('oy')},99))*2.54/8",
                "cm", "0.000", "dbdel")
    h.resultado("Barra longitudinal más gruesa (octavos) =", f"MAX({n('oesq')},IF({n('nxu')}>0,{n('ox')},0),IF({n('nyu')}>0,{n('oy')},0))",
                None, "0.#", "ogru")
    h.resultado("Barra longitudinal más gruesa, db =", f"{n('ogru')}*2.54/8", "cm", "0.000", "dbgru")
    h.resultado("Momento de inercia para Mx, Ix = b·h³/12 =", f"{n('b')}*{n('h')}^3/12", "cm⁴", "#,##0", "Ix")
    h.resultado("Momento de inercia para My, Iy = h·b³/12 =", f"{n('h')}*{n('b')}^3/12", "cm⁴", "#,##0", "Iy")
    h.resultado("Radio de giro para Mx, r = √(Ix/Ag) =", f"SQRT({n('Ix')}/{n('Ag')})", "cm", "0.00", "rx")
    h.resultado("Radio de giro para My, r = √(Iy/Ag) =", f"SQRT({n('Iy')}/{n('Ag')})", "cm", "0.00", "ry")
    h.resultado("Esbeltez para Mx, H'/r = k·H/r =", f"{n('kx')}*{n('Hcm')}/{n('rx')}", None, "0.00", "esbx", "3.3.5.1.3 y 3.3.5.2")
    h.resultado("Esbeltez para My, H'/r = k·H/r =", f"{n('ky')}*{n('Hcm')}/{n('ry')}", None, "0.00", "esby")
    h.resultado("Excentricidad mínima para Mx, el mayor de 0.05h y 2 cm =", f"MAX(0.05*{n('h')},2)", "cm", "0.00", "eminy", "NTC-Concreto 2023, 5.3.2.1")
    h.resultado("Excentricidad mínima para My, el mayor de 0.05b y 2 cm =", f"MAX(0.05*{n('b')},2)", "cm", "0.00", "eminx")
    for e in ("x", "y"):
        h.resultado(f"Pc de la columna sola para M{e} (estimar Fas: k ≥ 1, βds) =",
                    f"IF({n('Hcm')}>0,PI()^2*0.4*{n('Ec')}*{n('I' + e)}/(1+MIN(MAX({n('bds')},0),1))/(MAX(1,{n('k' + e)})*{n('Hcm')})^2/1000,1E+99)",
                    "t", "#,##0.0", "pcs" + e,
                    "Ec. 3.3.5.2.5.2.b con la columna sola" if e == "x" else None)
    h.resultado("Ramas paralelas a x (resisten Vx) =", f"2+MIN(MAX(INT({n('gx')}),0),{n('nyu')})", None, "0", "ramx", "Estribo (2) y grapas que abrazan barras")
    h.resultado("Área de las ramas paralelas a x en una separación, Av =", f"2*{n('abt')}+MIN(MAX(INT({n('gx')}),0),{n('nyu')})*{n('abg')}", "cm²", "0.000", "Avx")
    h.resultado("Ramas paralelas a y (resisten Vy) =", f"2+MIN(MAX(INT({n('gy')}),0),{n('nxu')})", None, "0", "ramy")
    h.resultado("Área de las ramas paralelas a y en una separación, Av =", f"2*{n('abt')}+MIN(MAX(INT({n('gy')}),0),{n('nxu')})*{n('abg')}", "cm²", "0.000", "Avy")
    h.resultado("Separación en el nudo que se usa =", f"IF({n('snu')}>0,{n('snu')},{n('so')})", "cm", "0.0", "snuu")
    h.resultado("Separación en el traslape que se usa =", f"IF({n('stra')}>0,{n('stra')},{n('s')})", "cm", "0.0", "strau")
    h.resultado("Área del núcleo a los paños exteriores del estribo, Ach =", f"({n('b')}-2*{n('rec')})*({n('h')}-2*{n('rec')})", "cm²", "#,##0.0", "Ach")
    h.resultado("bc de las ramas paralelas a x (el núcleo en y) =", f"{n('h')}-2*{n('rec')}", "cm", "0.00", "bcx", "Tabla 8.4.5.4")
    h.resultado("bc de las ramas paralelas a y (el núcleo en x) =", f"{n('b')}-2*{n('rec')}", "cm", "0.00", "bcy")
    h.resultado("fyt para la fuerza cortante =", f"MIN({n('fyt')},IF({ALTA},5600,4200))", "kg/cm²", "#,##0", "fytc", "5.5.2.4.3 y tabla 2.4.2.2.4.a")
    h.resultado("fyt para el confinamiento =", f"MIN({n('fyt')},7000)", "kg/cm²", "#,##0", "fytf", "Tabla 2.4.2.2.4.a y 14.7.4.3")

    h.apartado("7. DIAGRAMAS DE INTERACCIÓN: PUNTOS CLAVE (3.6, 3.8.2, 5.3.2; hoja «DIAGRAMA»)")
    h.resultado("Compresión pura, P0 = f''c(Ag − Ast) + Ast·mín(fy, 0.003Es) =",
                f"({n('fcpp')}*{n('Ag')}+{n('Ast')}*(MIN({n('fy')},0.003*{n('Es')})-{n('fcpp')}))/1000", "t", "#,##0.00", "P0", "3.6.1; ec. 9.7.3.1.c")
    h.resultado("Resistencia de diseño sin excentricidad, PR0 = 0.65·P0 =", f"0.65*{n('P0')}", "t", "#,##0.00", "PR0", "Tabla 3.8.2.2 (estribos) y 5.4.1.2")
    h.resultado("Tensión pura, −fy·Ast =", f"-{n('fy')}*{n('Ast')}/1000", "t", "#,##0.00", "Pt")
    h.resultado("Tensión pura de diseño, 0.9·(−fy·Ast) =", f"0.9*{n('Pt')}", "t", "#,##0.00", "PRt", "Tabla 3.8.2.2")
    h.resultado("PR con la excentricidad mínima para Mx (ey = emín) =", rayo_sin_tope(n("eminy"), "x"), "t", "#,##0.00", "PRmaxx",
                "5.3.2.1: rayo M = emín·P sobre la curva de diseño P–Mx")
    h.resultado("PR con la excentricidad mínima para My (ex = emín) =", rayo_sin_tope(n("eminx"), "y"), "t", "#,##0.00", "PRmaxy")
    h.resultado("Tope de compresión de diseño, PR,máx = el menor =", f"MIN({n('PRmaxx')},{n('PRmaxy')})", "t", "#,##0.00", "PRmax",
                "5.3.2.1 (SuperficieDeInteraccion.PRMaxima)", destacado=True)
    for e, M in (("x", "Mx"), ("y", "My")):
        cb = n("cb" + e)
        h.resultado(f"Punto balanceado de {M}: c = 0.003·dt/(0.003 + εty) =", f"0.003*{n('dt' + e)}/(0.003+{n('ety')})", "cm", "0.000", "cb" + e,
                    "El acero extremo en εty (SeccionArmada.PnBalanceada)")
        h.resultado(f"Punto balanceado de {M}: Pn =", P_de(cb, e), "t", "#,##0.00", "Pb" + e)
        h.resultado(f"Punto balanceado de {M}: Mn =", M_de(cb, e), "t·m", "#,##0.00", "Mb" + e)
        h.resultado(f"Punto balanceado de {M}: PR = 0.65·Pn y MR = 0.65·Mn =", f'TEXT(0.65*{n("Pb" + e)},"#,##0.00")&" t y "&TEXT(0.65*{n("Mb" + e)},"#,##0.00")&" t·m"',
                    texto=True, nota="FR = 0.65: εt = εty (tabla 3.8.2.2)")
        h.resultado(f"Flexión pura de {M} (P = 0), nominal Mn =", f"_MPR!{mpr['mn' + e].c('M', NCOMB, True)}", "t·m", "#,##0.00", "Mn0" + e,
                    "Exacto (eje neutro con P = 0)")
        h.resultado(f"Flexión pura de {M} (P = 0), de diseño MR =", mr_en("0", e), "t·m", "#,##0.00", "MR0" + e, "Sobre la curva de diseño")
    h.resultado("Combinaciones que cuentan =", f"SUM({n('eactx')})", None, "0", "ncomb")
    h.resultado("Combinaciones con sismo =", f"SUM({n('esisx')})", None, "0", "nsis")
    h.resultado("Pu mínima de las combinaciones con sismo =", f"IF({n('nsis')}>0,MIN({n('epminx')}),0)", "t", "0.00", "psmin")
    h.resultado("Pu máxima de las combinaciones con sismo =", f"IF({n('nsis')}>0,MAX({n('epmaxx')}),0)", "t", "0.00", "psmax")
    h.resultado("Pu para las revisiones con carga axial (la mayor con sismo o, si no hay, de todas) =",
                f"IF({n('nsis')}>0,{n('psmax')},IF({n('ncomb')}>0,MAX({n('epallx')}),0))", "t", "0.00", "Pumax",
                "RevisionDeColumnas.PuMaximaConSismo")
    h.resultado("¿Diseño por capacidad? (media o alta, con sismo y H) =", f'IF(AND({n("duc")}<>"BAJA",{n("nsis")}>0,{n("Hcm")}>0),"SI","NO")', texto=True,
                nombre="capl", nota="7.4.2.1.1 y 8.4.6.1.1")
    for e, M in (("x", "Mx"), ("y", "My")):
        h.resultado(f"Mpr máximo para {M} con Pu entre las de sismo =",
                    f"IF({CAPL},MAX(MAX({n('Msmpr' + e)}),MAX({n('dmpi' + e)})),0)", "t·m", "#,##0.00", "Mprm" + e,
                    "8.4.6.1.1: 1.25fy y FR = 1, con la Pu que da el mayor momento")
        h.resultado(f"Mn máximo para {M} con Pu entre las de sismo =",
                    f"IF({CAPL},MAX(MAX({n('Msmn' + e)}),MAX({n('dmni' + e)})),0)", "t·m", "#,##0.00", "Mnm" + e, "Para 3.8.2.8.1 (ductilidad alta)")
    h.resultado("Cortante por capacidad en x, Ve = (Mpr⁺ + Mpr⁻)/H con My =",
                f"IF({CAPL},IF({n('vvx')}>0,MIN(2*{n('Mprmy')}/{n('alt')},{n('vvx')}),2*{n('Mprmy')}/{n('alt')}),0)", "t", "#,##0.00", "Vex",
                "8.4.6.1.1 (7.4.2.1.1 en media); nunca menor que Vu", destacado=True)
    h.resultado("Cortante por capacidad en y, Ve = (Mpr⁺ + Mpr⁻)/H con Mx =",
                f"IF({CAPL},IF({n('vvy')}>0,MIN(2*{n('Mprmx')}/{n('alt')},{n('vvy')}),2*{n('Mprmx')}/{n('alt')}),0)", "t", "#,##0.00", "Vey",
                destacado=True)
    h.resultado("Cortante asociado a Mn en x (3.8.2.8.1) =", f"IF(AND({ALTA},{CAPL}),2*{n('Mnmy')}/{n('alt')},0)", "t", "#,##0.00", "vMnx",
                "En alta, FR = 0.6 si Vn es menor")
    h.resultado("Cortante asociado a Mn en y (3.8.2.8.1) =", f"IF(AND({ALTA},{CAPL}),2*{n('Mnmx')}/{n('alt')},0)", "t", "#,##0.00", "vMny")


# ============================================================================= COLUMNA: las revisiones

def na(cond):
    """El estado de una revisión de D/C que no aplica cuando «cond» es verdadera."""
    return f'IF({cond},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))'


def columna_revisiones(h, lb, arm, cmb):
    cb, ch = arm["carab"], arm["carah"]
    G = lambda b, k: f"_ARMADO!{b.rng(k)}"  # noqa: E731

    # ------------------------------------------------------------------ 8. geometría
    h.apartado("8. REVISIONES DE GEOMETRÍA (6.4.2.1.1 Y 8.4.2)")
    h.resultado("Menor dimensión de la sección (por el centroide) =", f"MIN({n('b')},{n('h')})", "cm", "0.0", "dmin", "8.4.2.1: medida por el centroide")
    h.resultado("Mayor dimensión de la sección =", f"MAX({n('b')},{n('h')})", "cm", "0.0", "dmax")
    h.resultado("Dimensión mínima que pide la norma =", f'IF(OR({ALTA},{n("grupo")}<>"B2"),30,25)', "cm", "0", "dlim",
                "6.4.2.1.1: 30 cm (25 en el Subgrupo B2); en alta, 30 cm (8.4.2.1)")
    h.revision("Revisión: dimensión transversal mínima", f"{n('dlim')}/{n('dmin')}", "6.4.2.1.1 (baja y media) y 8.4.2.1 (alta)", nombre="rv_dmin")
    h.revision("Revisión: relación de lados, mayor/menor ≤ 4 (baja y media)", f"({n('dmax')}/{n('dmin')})/4", "NTC-Concreto 2023, 6.4.2.1.1",
               estado=na(ALTA), nombre="rv_lados")
    h.revision("Revisión: menor dimensión entre la perpendicular ≥ 0.4 (alta)", f"0.4/({n('dmin')}/{n('dmax')})", "NTC-Concreto 2023, 8.4.2.2",
               estado=na(f"NOT({ALTA})"), nombre="rv_perp")
    h.revision("Revisión: área bruta, Ag ≥ Pu/(0.5f'c) con la mayor Pu (alta)", f"({n('Pumax')}*1000/(0.5*{n('fc')}))/{n('Ag')}", "NTC-Concreto 2023, 8.4.2.3",
               estado=na(f"OR(NOT({ALTA}),{n('Pumax')}<=0)"), nombre="rv_ag")
    h.revision("Revisión: altura libre entre la menor dimensión, H/b ≤ 15 (alta)", f"({n('Hcm')}/{n('dmin')})/15", "NTC-Concreto 2023, 8.4.2.4",
               estado=na(f"OR(NOT({ALTA}),{n('Hcm')}<=0)"), nombre="rv_hb")
    h.resultado("Alcance (6.4.1.1 y 8.4.1): Pu ≥ Ag·f'c/10 en alguna combinación =",
                f'IF({n("ncomb")}=0,"sin combinaciones",IF(MAX({n("epallx")})>={n("Ag")}*{n("fc")}/10/1000,"SI: se diseña como columna",'
                f'"NO: Pu < Ag·f\'c/10 = "&TEXT({n("Ag")}*{n("fc")}/10/1000,"0.0")&" t; trabaja como viga (6.3, 7.3, 8.3), se revisó como columna"))',
                texto=True, nombre="alcance")

    # ------------------------------------------------------------------ 9. refuerzo longitudinal
    h.apartado("9. REVISIONES DEL REFUERZO LONGITUDINAL (5.3.3.1, 6.4.3.1.1, 6.4.4.1, 7.4.4.1.1, 8.4.4 Y 14.2.3)")
    h.revision(f"Revisión: barras intermedias por cara ≤ {NMAX} (lo que admite esta hoja)", f"MAX({n('nx')},{n('ny')})/{NMAX}",
               "Para más barras, use el motor de CadLink", nombre="rv_nint")
    h.resultado("fy máximo para marcos =", f"IF({BAJA},5600,7000)", "kg/cm²", "#,##0", "fymax")
    h.revision("Revisión: fy ≤ 5 600 kg/cm² en baja y 7 000 en media y alta", f"{n('fy')}/{n('fymax')}", "5.3.3.1 y tabla 2.4.2.2.4.a", nombre="rv_fy")
    h.revision("Revisión: cuantía mínima, ρ ≥ 0.01", f"0.01/{n('rho')}", "6.4.3.1.1 (baja y media) y 8.4.4.1 (alta)", nombre="rv_rmin")
    h.resultado("Cuantía máxima =", f"IF({ALTA},0.04,0.06)", None, "0.00", "rhomax")
    h.revision("Revisión: cuantía máxima, ρ ≤ 0.06 (0.04 en alta)", f"{n('rho')}/{n('rhomax')}", "6.4.3.1.1 y 8.4.4.1", nombre="rv_rmax")
    h.revision("Revisión: número de barras ≥ 4 dentro de estribos rectangulares", f"4/{n('nbar')}", "6.4.4.1.1 y 8.4.4.2", nombre="rv_nbar")
    mb, mh = f"MIN({G(cb, 'mar')})", f"MIN({G(ch, 'mar')})"
    h.resultado("Separación libre entre barras vecinas (la de menor holgura) =",
                f"IF({mb}<={mh},INDEX({G(cb, 'lcc')},MATCH({mb},{G(cb, 'mar')},0)),INDEX({G(ch, 'lcc')},MATCH({mh},{G(ch, 'mar')},0)))", "cm", "0.00", "slib")
    h.resultado("Separación libre mínima: el mayor de 1.5db, 1.5 veces el agregado y 4 cm =",
                f"IF({mb}<={mh},INDEX({G(cb, 'lmin')},MATCH({mb},{G(cb, 'mar')},0)),INDEX({G(ch, 'lmin')},MATCH({mh},{G(ch, 'mar')},0)))", "cm", "0.00", "slmin")
    h.revision("Revisión: separación libre entre barras longitudinales", f"{n('slmin')}/{n('slib')}", "NTC-Concreto 2023, 14.2.3", nombre="rv_slib")
    rb, rh = f"MAX({G(cb, 'rcc')})", f"MAX({G(ch, 'rcc')})"
    h.resultado("Mayor separación entre centros de barras vecinas de una cara =",
                f"IF({rb}>={rh},INDEX({G(cb, 'sep')},MATCH({rb},{G(cb, 'rcc')},0)),INDEX({G(ch, 'sep')},MATCH({rh},{G(ch, 'rcc')},0)))", "cm", "0.00", "scc")
    h.resultado("Su límite: el mayor de 20 cm y un tercio de la dimensión de esa cara =",
                f"IF({rb}>={rh},MAX(20,{n('b')}/3),MAX(20,{n('h')}/3))", "cm", "0.00", "scclim")
    h.revision("Revisión: separación entre centros de barras (media y alta)", f"{n('scc')}/{n('scclim')}", "7.4.4.1.1 (en alta por 8.2.2)",
               estado=na(BAJA), nombre="rv_scc")
    psig = f"IF({n('fy')}<=5200.000001,1,IF({n('fy')}<=5600.000001,1.15,1.3))"
    h.resultado("Ld de la barra más gruesa = fy·ψg·db/(k√f'c) ≥ 30 cm =",
                f"MAX({n('fy')}*{psig}/(IF({n('ogru')}<=6,6.6,5.3)*SQRT(MIN({n('fc')},700)))*{n('dbgru')},30)", "cm", "0.0", "Ld",
                "Tabla 14.4.2.4 (k = 6.6 hasta el #6, 5.3 del #8 en adelante) y 14.4.2.1")
    h.revision("Revisión: 1.25Ld de la barra más gruesa ≤ H/2 (alta)", f"1.25*{n('Ld')}/({n('Hcm')}/2)", "NTC-Concreto 2023, 8.4.4.4",
               estado=na(f"OR(NOT({ALTA}),{n('Hcm')}<=0)"), nombre="rv_ld125")
    h.revision("Revisión: Ld de la barra más gruesa ≤ 2H/3 (baja y media con sismo)", f"{n('Ld')}/(2*{n('Hcm')}/3)", "NTC-Concreto 2023, 6.4.4.1.4",
               estado=na(f"OR({ALTA},{n('nsis')}=0,{n('Hcm')}<=0)"), nombre="rv_ld23")

    # ------------------------------------------------------------------ 10. flexocompresión
    h.apartado("10. FLEXOCOMPRESIÓN BIAXIAL Y ESBELTEZ (3.3.5, 5.3.1 Y 5.4.1.2; hoja «COMBINACIONES»)")
    h.nota("Cada combinación se revisa en sus dos extremos y, si los efectos de esbeltez no se desprecian, a lo largo con los momentos amplificados "
           "Fab·M2 (y, en el eje donde gobierna la excentricidad mínima, con ese momento solo), como RevisionDeColumnas. Con Pu > 0: Bresler, "
           "1/PR = 1/PRx + 1/PRy − 1/PR0 (ec. 5.4.1.2.a), con PRx y PRy en el rayo de cada excentricidad sobre la curva de diseño (que ya trae "
           "el tope de 5.3.2.1), y si PR/PR0 < 0.1, Mux/MRx + Muy/MRy ≤ 1 (ec. 5.4.1.2.b). Con Pu ≤ 0 la hoja usa la suma Mux/MRx + Muy/MRy a la "
           "carga Pu (el motor usa la relación radial contra la superficie).", alto=52)
    rdc = n("rdc_")
    h.resultado("D/C máxima de flexocompresión de todas las combinaciones =", f"IF({n('ncomb')}=0,0,MAX({rdc}))", None, "0.000", "dcmax", destacado=True)
    h.resultado("Renglón que gobierna =", f"IF({n('ncomb')}=0,0,MATCH({n('dcmax')},{rdc},0))", None, "0", "gcomb")
    G1 = lambda col: f'IF({n("ncomb")}=0,"",INDEX({n(col)},{n("gcomb")}))'  # noqa: E731
    h.resultado("Combinación que gobierna =", G1("kn"), texto=True, nombre="dcnom")
    h.resultado("Demanda que gobierna =", G1("rub_"), texto=True, nombre="dcub")
    h.resultado("Pu =", f"IF({n('ncomb')}=0,0,INDEX({n('kp')},{n('gcomb')}))", "t", "0.00", "gpu")
    h.resultado("Mux de diseño =", f"IF({n('ncomb')}=0,0,INDEX({n('rmx_')},{n('gcomb')}))", "t·m", "0.00", "gmx", "Con la amplificación de 3.3.5")
    h.resultado("Muy de diseño =", f"IF({n('ncomb')}=0,0,INDEX({n('rmy_')},{n('gcomb')}))", "t·m", "0.00", "gmy")
    h.resultado("PRx con ex = |Muy|/Pu =", f"IF({n('ncomb')}=0,0,INDEX({n('rprx_')},{n('gcomb')}))", "t", "0.00", "gprx", "Curva de diseño P–My")
    h.resultado("PRy con ey = |Mux|/Pu =", f"IF({n('ncomb')}=0,0,INDEX({n('rpry_')},{n('gcomb')}))", "t", "0.00", "gpry", "Curva de diseño P–Mx")
    h.resultado("PR = 1/(1/PRx + 1/PRy − 1/PR0) =", f"IF({n('ncomb')}=0,0,INDEX({n('rpr_')},{n('gcomb')}))", "t", "0.00", "gpr", "Ec. 5.4.1.2.a")
    h.resultado("Ecuación que se usó =", G1("rec_"), texto=True, nombre="gec")
    h.revision("Revisión: flexocompresión biaxial de todas las combinaciones (Bresler)", n("dcmax"), "5.3.1, 5.4.1.2 y 3.3.5",
               estado=na(f"{n('ncomb')}=0"), nombre="rv_flexo")
    h.resultado("Mayor Pu/0.75Pc de las combinaciones que lo piden =", f"MAX(0,MAX({n('eratiox')}),MAX({n('eratioy')}))", None, "0.000", "estab",
                "Pc de 3.3.5.2.4.1.d (o de la columna sola para Fas)")
    h.revision("Revisión: estabilidad, Pu < 0.75Pc", n("estab"), "NTC-Concreto 2023, 3.3.5.2.4.1", estado=na(f"{n('estab')}=0"), nombre="rv_estab")
    h.revision("Revisión: H'/r ≤ 100 para el método de amplificación (Mx)", f"{n('esbx')}/100", "3.3.5.2.2.1: con más, análisis de segundo orden (3.3.6)",
               estado=na(f'OR({n("resx")}<>"SI",SUM({n("elarx")})=0)'), nombre="rv_esbx")
    h.revision("Revisión: H'/r ≤ 100 para el método de amplificación (My)", f"{n('esby')}/100", "NTC-Concreto 2023, 3.3.5.2.2.1",
               estado=na(f'OR({n("resy")}<>"SI",SUM({n("elary")})=0)'), nombre="rv_esby")

    # ------------------------------------------------------------------ 11. cortante
    h.apartado("11. FUERZA CORTANTE (5.5, 6.4.3.2, 6.4.4.4.5, 7.4.2.1, 7.4.3, 8.4.6 Y 3.8.2.8.1)")
    h.nota("VR = FR(Vc + Vs) (ec. 5.5.1.1) con Vc de 5.5.3.1.1 a o b (la mayor) y la carga axial de cada combinación (Pu/6Ag ≤ 0.05f'c), d = 0.8 de la "
           "dimensión paralela al cortante y bw la perpendicular (5.5.2.3.a), y Vs = Av·fyt·d/s con las ramas paralelas al cortante. En media y alta, "
           "las combinaciones con sismo se diseñan con Ve = (Mpr⁺ + Mpr⁻)/H, nunca menor que Vu, y Vc = 0 en lo si Pu < Ag·f'c/20 y Ve es al menos "
           "la mitad del cortante de diseño (7.4.3.1, 8.4.6.2.1). En alta, FR = 0.6 si Vn es menor que el cortante asociado a Mn (3.8.2.8.1). Se "
           "revisa la combinación de mayor V/VR, en lo y fuera de lo.", alto=52)
    for d in ("x", "y"):
        b = cmb["c" + d]
        R = lambda k: f"_COMB!{b.rng(k)}"  # noqa: E731
        D = d.upper()
        bw_, d_ = ("h", "b") if d == "x" else ("b", "h")
        h.resultado(f"Cortante en {d}: ancho bw =", n(bw_), "cm", "0.0", "bw" + d, "5.5.2.3.a: la dimensión perpendicular al cortante")
        h.resultado(f"Cortante en {d}: peralte efectivo, d = 0.8·{d_} =", f"0.8*{n(d_)}", "cm", "0.00", "dv" + d)
        if d == "x":
            rt = f"(2*{n('abe')}+{n('nyu')}*{n('aby')}+2*INT({n('nxu')}/2)*{n('abx')})/({n('bwx')}*{n('dvx')})"
        else:
            rt = f"(2*{n('abe')}+{n('nxu')}*{n('abx')}+2*INT({n('nyu')}/2)*{n('aby')})/({n('bwy')}*{n('dvy')})"
        h.resultado(f"Cortante en {d}: cuantía del acero de tensión (la mitad opuesta), ρ =", rt, None, "0.00000", "rhot" + d,
                    "Para la ec. 5.5.3.1.1.b (CortanteDeColumnas.CuantiaDeTension)")
        h.resultado(f"Cortante en {d}: Vs en lo = Av·fyt·d/so =", f"{n('Av' + d)}*{n('fytc')}*{n('dv' + d)}/{n('so')}/1000", "t", "0.00", "vsl" + d,
                    "Ec. 5.5.3.6.1.b")
        h.resultado(f"Cortante en {d}: Vs fuera de lo = Av·fyt·d/s =", f"{n('Av' + d)}*{n('fytc')}*{n('dv' + d)}/{n('s')}/1000", "t", "0.00", "vsf" + d)
        h.resultado(f"Cortante en {d}: mayor V/VR de las combinaciones =", f"MAX(0,MAX({R('ind')}))", None, "0.000", "vr" + d, destacado=True)
        g = n("gv" + d)
        h.resultado(f"Cortante en {d}: renglón que gobierna =", f"MATCH(MAX({R('ind')}),{R('ind')},0)", None, "0", "gv" + d)
        h.resultado(f"Cortante en {d}: combinación que gobierna =", f'IF(INDEX({n("kn")},{g})="","(sin combinaciones)",INDEX({n("kn")},{g}))', texto=True)
        h.resultado(f"Cortante en {d}: fuerza de diseño (Ve o Vu) =", f"INDEX({R('dem')},{g})", "t", "0.00", "vd" + d)
        h.resultado(f"Cortante en {d}: Vc en lo (0 si se desprecia) =", f"INDEX({R('vclo')},{g})", "t", "0.00", "vcl" + d,
                    "7.4.3.1 y 8.4.6.2.1: Pu < Ag·f'c/20 y Ve ≥ la mitad")
        h.resultado(f"Cortante en {d}: Vc fuera de lo =", f"INDEX({R('vc')},{g})", "t", "0.00", "vcf" + d, "Ecs. 5.5.3.1.1 y 5.5.3.1.2")
        h.resultado(f"Cortante en {d}: FR =", f"INDEX({R('fr')},{g})", None, "0.00", "frv" + d, "Tabla 3.8.2.1.b; 0.6 por 3.8.2.8.1 en alta")
        h.resultado(f"Cortante en {d}: VR en lo =", f"INDEX({R('vrlo')},{g})", "t", "0.00", "vrl" + d)
        h.resultado(f"Cortante en {d}: VR fuera de lo =", f"INDEX({R('vrf')},{g})", "t", "0.00", "vrfu" + d)
        h.revision(f"Revisión: cortante en {d} en la zona confinada, V ≤ VR", f"IF({n('vrl' + d)}>0,{n('vd' + d)}/{n('vrl' + d)},0)",
                   "5.5.1.1, 7.4.2.1.1, 8.4.6 y 3.8.2.8.1", nombre="rv_vlo" + d)
        h.revision(f"Revisión: cortante en {d} fuera de lo, V ≤ VR", f"IF({n('vrfu' + d)}>0,{n('vd' + d)}/{n('vrfu' + d)},0)", "5.5.1.1", nombre="rv_vfu" + d)
        gl = f"MATCH(MAX({R('rt')}),{R('rt')},0)"
        h.revision(f"Revisión: dimensiones de la sección por cortante en {d}, V ≤ FR(Vc + 2.2√f'c·bw·d)",
                   f"INDEX({R('dem')},{gl})/(0.75*(INDEX({R('vc')},{gl})+2.2*{n('rfc')}*{n('bw' + d)}*{n('dv' + d)}/1000))", "NTC-Concreto 2023, 5.5.2.2", nombre="rv_vdim" + d)
        h.resultado(f"Cortante en {d}: Av mínimo = el mayor de 0.2√f'c y 3.5 por bw·s/fyt =",
                    f"MAX(0.2*SQRT({n('fc')}),3.5)*{n('bw' + d)}/{n('fytc')}*MAX({n('so')},{n('s')})", "cm²", "0.000", "avm" + d, "Con la mayor separación")
        h.revision(f"Revisión: refuerzo mínimo por cortante en {d}, Av ≥ Av,mín", f"{n('avm' + d)}/{n('Av' + d)}", "NTC-Concreto 2023, 6.4.3.2.1", nombre="rv_avm" + d)
        vsr = f"({n('vd' + d)}/{n('frv' + d)}-{n('vcf' + d)})"
        h.resultado(f"Cortante en {d}: separación máxima de la tabla 6.4.4.4.5.1 =",
                    f"IF({vsr}>1.1*{n('rfc')}*{n('bw' + d)}*{n('dv' + d)}/1000,MIN({n('dv' + d)}/4,30),MIN({n('dv' + d)}/2,60))", "cm", "0.00", "svm" + d,
                    "d/2 y 60 cm, o d/4 y 30 cm si Vs > 1.1√f'c·bw·d")
        h.revision(f"Revisión: separación por cortante en {d} (si hace falta acero por cortante)", f"{n('s')}/{n('svm' + d)}", "Tabla 6.4.4.4.5.1",
                   estado=na(f"{n('vd' + d)}<={n('frv' + d)}*{n('vcf' + d)}"), nombre="rv_svm" + d)

    # ------------------------------------------------------------------ 12. refuerzo transversal y confinamiento
    h.apartado("12. REFUERZO TRANSVERSAL Y CONFINAMIENTO (14.7, 6.4.4.4, 7.4.4.2, 8.4.5, 6.9.7, 7.9.2.4 Y 8.5.3)")
    h.resultado("¿La norma pide extremos confinados? =", f'IF(OR(NOT({BAJA}),AND({n("dual")}<>"SI",{n("ter")}="SI")),"SI","NO")', texto=True,
                nombre="extr", nota="En baja, solo en el tercio inferior y fuera de sistemas duales (6.4.4.4.2.3 y 6.4.4.4.1.4.1)")
    EXT = f'({n("extr")}="SI")'
    h.resultado("¿Carga axial alta? Pu > 0.3Ag·f'c o f'c > 700 =",
                f'IF(OR({n("Pumax")}>0.3*{n("Ag")}*{n("fc")}/1000,{n("fc")}>700),"SI","NO")', texto=True, nombre="calt",
                nota="6.4.4.4.2.6.f, 7.4.4.2.4.f y 8.4.5.2.f; con la mayor Pu con sismo")
    CALT = f'({n("calt")}="SI")'
    h.resultado("Grado del acero, fy/100 =", f"ROUND({n('fy')}/100,0)", None, "0", "grado")
    gr = n("grado")
    h.resultado("Estribos cerrados: el menor de 16db (la barra más delgada) y 48de =", f"MIN(16*{n('dbdel')},48*{n('dbe')})", "cm", "0.00", "scer",
                "NTC-Concreto 2023, 14.7.3.2.b")
    h.resultado("hx: mayor separación entre barras con soporte lateral de una cara =", f"MAX(_ARMADO!{cb.rng('gap')},_ARMADO!{ch.rng('gap')})", "cm", "0.00", "hx",
                "Esquinas de estribo y grapas, alrededor del perímetro (hoja oculta «_ARMADO»)")
    h.resultado("so de la ec. 8.4.5.3 = 10 + (35 − hx)/3, entre 10 y 15 cm =", f"MIN(MAX(10+(35-{n('hx')})/3,10),15)", "cm", "0.00", "sohx")
    so_bm = f"MIN(MIN(IF({gr}>=70,5,IF({gr}>=56,6,8))*{n('dbdel')},IF({gr}>=56,15,20)),{n('dmin')}/4)"
    so_a = f"MIN(MIN({n('dmin')}/4,IF({gr}>=70,4,IF({gr}>=56,5,6))*{n('dbdel')}),{n('sohx')})"
    h.resultado("Separación máxima en lo, so =", f"IF({EXT},MIN(IF({ALTA},{so_a},{so_bm}),{n('scer')}),{n('scer')})", "cm", "0.00", "somax",
                nota="6.4.4.4.2.4 y 7.4.4.2.2: el menor de 8db, 20 cm y b/4 (6db y 15 en Grado 56); 8.4.5.3: b/4, 6db y la ec. 8.4.5.3; 14.7.3.2",
                destacado=True)
    cen = f"IF({ALTA},MIN(MIN(15,IF({gr}>=70,5,IF({gr}>=56,6,8))*{n('dbdel')}),{n('scer')}),{n('scer')})"
    h.resultado("Separación máxima fuera de lo =", f'IF({n("disc")}="SI",MIN({cen},{n("somax")}),{cen})', "cm", "0.00", "scmax",
                "Alta: el menor de 15 cm y 8db (8.4.5.5); bajo elementos discontinuos, so en toda la altura")
    h.resultado("Longitud de la zona confinada que pide la norma, lo =",
                f'IF(AND({EXT},{n("Hcm")}>0),MAX({n("Hcm")}/6,{n("dmax")},60,IF({n("pb")}="SI",{n("Hcm")}/2,0)),0)', "cm", "0.0", "loreq",
                "6.4.4.4.2.4, 7.4.4.2.2 y 8.4.5.1: el mayor de H/6, la mayor dimensión y 60 cm; en planta baja, H/2 (8.4.5.1.1)")
    h.resultado("Separación máxima dentro del nudo =",
                f'MIN(IF({ALTA},IF({n("nuc")}="SI",15,{n("somax")}),IF({n("duc")}="MEDIA",{n("somax")},IF({n("nuc")}="SI",1E+99,20))),{n("scer")})', "cm", "0.00",
                "snmax", "Baja: 20 cm (6.9.7.1.1.4); media: so (7.9.2.4); alta: so, o 15 cm con cuatro vigas (8.5.3)")
    h.resultado("hx máximo =", f"IF({ALTA},IF({CALT},20,35),IF({CALT},30,50))", "cm", "0", "hxmax", "6.4.4.4.2.6.e, 7.4.4.2.4.e y 8.4.5.2.e (con carga alta, f)")
    h.resultado("Barras del perímetro con soporte lateral, nl =", f"4+2*(SUM(_ARMADO!{cb.rng('sop')})-2)+2*(SUM(_ARMADO!{ch.rng('sop')})-2)", None, "0", "nl",
                "Esquinas y las que abrazan las grapas (ReglasDeColumnas.IntermediasSoportadas)")
    h.resultado("Mayor distancia libre de una barra sin soporte a una soportada =", f"MAX(_ARMADO!{cb.rng('lib')},_ARMADO!{ch.rng('lib')})", "cm", "0.00", "libmax")
    h.resultado("¿Barras alternas con soporte (sin dos seguidas sin soporte)? =", f'IF(SUM(_ARMADO!{cb.rng("mal")})+SUM(_ARMADO!{ch.rng("mal")})=0,"SI","NO")',
                texto=True, nombre="alter")
    h.revision("Revisión: varilla del estribo ≥ #3 (#4 con barras del #11 o mayores)", f"IF({n('ogru')}>=11,4,3)/{n('oe')}", "14.7.3.3 y 6.4.4.4.2.6.a", nombre="rv_est")
    h.revision("Revisión: varilla de las grapas no mayor que la del estribo", f"{n('og')}/{n('oe')}", "NTC-Concreto 2023, 6.4.4.4.2.6.c",
               estado=na(f"AND({n('gx')}<=0,{n('gy')}<=0)"), nombre="rv_grapa")
    h.revision("Revisión: longitud de la zona confinada, lo ≥ lo requerida", f"{n('loreq')}/{n('lo')}", "6.4.4.4.2.4, 7.4.4.2.2 y 8.4.5.1",
               estado=na(f'OR(NOT({EXT}),{n("Hcm")}<=0)'), nombre="rv_lo")
    h.revision("Revisión: separación en lo, so ≤ so,máx (sin extremos confinados: 16db y 48de)", f"{n('so')}/{n('somax')}", "6.4.4.4.2.4, 7.4.4.2.2, 8.4.5.3 y 14.7.3.2", nombre="rv_so")
    h.revision("Revisión: separación fuera de lo, s ≤ s,máx", f"{n('s')}/{n('scmax')}", "14.7.3.2.b y 8.4.5.5 (alta)", nombre="rv_s")
    h.revision_si("Revisión: barras alternas con soporte lateral", n("alter"), '{C}="SI"', None, "@", "NTC-Concreto 2023, 14.7.3.4.a: cada esquina y una sí y "
                  "otra no en una esquina de estribo o una grapa", nombre="rv_alt")
    h.revision("Revisión: distancia libre de una barra sin soporte a una soportada ≤ 15 cm", f"{n('libmax')}/15", "NTC-Concreto 2023, 14.7.3.4.b", nombre="rv_lib")
    h.revision("Revisión: separación hx entre barras con soporte lateral, hx ≤ hx,máx", f"{n('hx')}/{n('hxmax')}", "6.4.4.4.2.6.e, 7.4.4.2.4.e y 8.4.5.2.e",
               estado=na(f"NOT({EXT})"), nombre="rv_hx")
    h.revision_si("Revisión: con carga axial alta, todas las barras del perímetro con soporte lateral", f"{n('nbar')}-{n('nl')}", "{C}<=0", None, "0",
                  "6.4.4.4.2.6.f, 7.4.4.2.4.f y 8.4.5.2.f", na=f"NOT(AND({EXT},{CALT}))", nombre="rv_sop")
    kf = f"MAX(1,{n('fc')}/1750+0.6)"
    kn = f"IF({n('nl')}>2,{n('nl')}/({n('nl')}-2),1E+99)"
    h.resultado("Ash/(s·bc): el mayor de 0.3(Ag/Ach − 1)f'c/fyt y 0.09f'c/fyt (y 0.2kf·kn·Pu/(fyt·Ach) con carga alta) =",
                f"MAX(0.3*({n('Ag')}/{n('Ach')}-1)*{n('fc')}/{n('fytf')},0.09*{n('fc')}/{n('fytf')},IF({CALT},0.2*{kf}*{kn}*MAX({n('Pumax')},0)*1000/({n('fytf')}*{n('Ach')}),0))",
                None, "0.000000", "ashk", "Tabla 8.4.5.4 a, b y c (ductilidad alta)")
    for d in ("x", "y"):
        h.resultado(f"Ash requerida, ramas paralelas a {d}, en lo = (Ash/s·bc)·so·bc =", f"{n('ashk')}*{n('so')}*{n('bc' + d)}", "cm²", "0.000", f"ashl{d}")
        h.revision(f"Revisión: Ash de las ramas paralelas a {d} en lo (alta)", f"{n('ashl' + d)}/{n('Av' + d)}", "Tabla 8.4.5.4", estado=na(f"NOT({ALTA})"), nombre="rv_ashl" + d)
    h.revision("Revisión: separación del refuerzo transversal en el nudo", f"{n('snuu')}/{n('snmax')}", "6.9.7.1.1, 7.9.2.4 y 8.5.3", nombre="rv_snudo")
    for d in ("x", "y"):
        h.resultado(f"Ash requerida, ramas paralelas a {d}, en el nudo =", f'IF({n("nuc")}="SI",0.5,1)*{n("ashk")}*{n("snuu")}*{n("bc" + d)}', "cm²", "0.000",
                    f"ashn{d}", "La mitad con el nudo confinado por cuatro vigas (8.5.3.2.b)")
        h.revision(f"Revisión: Ash de las ramas paralelas a {d} en el nudo (alta)", f"{n('ashn' + d)}/{n('Av' + d)}", "8.5.3.1 y 8.5.3.2.b",
                   estado=na(f"NOT({ALTA})"), nombre="rv_ashn" + d)

    # ------------------------------------------------------------------ 13. traslapes
    h.apartado("13. TRASLAPES DEL REFUERZO LONGITUDINAL (6.4.4.3, 14.5 Y 8.4.4.5)")
    h.resultado("Traslape a tensión clase B de la barra más gruesa, el mayor de 1.3Ld y 30 cm =", f"MAX(1.3*{n('Ld')},30)", "cm", "0.0", "ltb",
                "Tabla 14.5.2.1 (14.5.1.6: Ld sin reducir)")
    h.revision("Revisión: el traslape cabe en la mitad central, ≤ H/2 (alta)", f"{n('ltb')}/({n('Hcm')}/2)", "NTC-Concreto 2023, 8.4.4.5",
               estado=na(f"OR(NOT({ALTA}),{n('Hcm')}<=0)"), nombre="rv_tras")
    h.revision("Revisión: separación del refuerzo transversal en el traslape ≤ so,máx (alta)", f"{n('strau')}/{n('somax')}", "8.4.4.5, 8.4.5.2 y 8.4.5.3",
               estado=na(f"OR(NOT({ALTA}),{n('Hcm')}<=0)"), nombre="rv_stras")
    h.resultado("Dónde va el traslape =", f'IF({n("Hcm")}>0,"en la mitad central: de "&TEXT({n("Hcm")}/4,"0")&" a "&TEXT(3*{n("Hcm")}/4,"0")&" cm desde la cara inferior"'
                f'&IF({ALTA}," (obligatorio, 8.4.4.5)"," (recomendado), fuera de las zonas confinadas"),"(falta H)")', texto=True)

    # ------------------------------------------------------------------ 14. avisos
    h.apartado("14. AVISOS")
    h.resultado("Primer estribo =", f'"A no más de so/2 = "&TEXT({n("so")}/2,"0.#")&" cm de la cara del nudo o del apoyo (6.4.4.4.2.1, 6.4.4.4.2.5, 7.4.4.2.3)"', texto=True)
    h.resultado("Extremos confinados =", f'IF({EXT},"se piden en los dos extremos",IF({n("dual")}="SI","baja en sistema dual: solo 6.4.4.4.2.1 y 6.4.4.4.2.2 (6.4.4.4.1.4.1)",'
                f'"baja fuera del tercio inferior: basta 6.4.4.4.2.1, 6.4.4.4.2.2 y 6.4.4.4.5 (6.4.4.4.2.3)"))', texto=True)
    h.resultado("Anclaje en la cimentación =", f'IF({n("pb")}="SI","Planta baja: las barras se anclan en la cimentación con 1.25Ld = "&TEXT(1.25*{n("Ld")},"0")&" cm (6.4.4.1.3)","—")',
                texto=True)
    h.resultado("Recubrimiento =", f'IF(AND({ALTA},{n("rec")}>10),"Pasa de 10 cm: hace falta refuerzo transversal adicional con recubrimiento ≤ 10 cm a no más de 30 cm (8.4.5.7)","—")',
                texto=True)
    h.resultado("Traslape en baja y media =", f'IF({ALTA},"—","La hoja da la clase B ("&TEXT({n("ltb")},"0")&" cm), que vale siempre; si todas las barras quedan a '
                f'compresión el traslape puede ser más corto (6.4.4.3.2.1, 14.5.5.1)")', texto=True)


def columna_3d(lb, h, arm):
    """El apartado del diagrama de interacción 3D que dibuja CadLink (bloque_cadlink_3d de libro.py)."""
    h.apartado("15. DIAGRAMA DE INTERACCIÓN 3D")
    h.nota("CadLink dibuja aquí, en la vista de la hoja, la superficie de interacción de diseño P–Mx–My de la columna con sus varillas y las demandas de "
           "«COMBINACIONES» (la que gobierna en cada una, con sus momentos de diseño) en verde o en rojo según su D/C de esta hoja; se gira con sus "
           "botones. Mux comprime la cara +y y Muy la cara +x. En la memoria de CadLink va como figura, con el contorno Mx–My a la Pu de la "
           "demanda resaltada; en Excel van las gráficas P–Mx y P–My de la hoja «DIAGRAMA».", alto=48)
    ancla = h.fila
    h.espacio(1)
    for _ in range(16):           # el lugar del dibujo
        h._avanza(16.5)
    b, hh = n("b"), n("h")
    seccion = [("Forma", "RECTANGULAR"), ("B", f"={b}"), ("H", f"={hh}"), ("Fc", f"={n('fc')}"), ("Fy", f"={n('fy')}"), ("Zunchos", "NO"),
               ("Titulo", f'="Columna de "&TEXT({b},"0.#")&" × "&TEXT({hh},"0.#")&" cm, "&{n("txtarm")}'), ("Tipo", "DISENO")]
    bb = arm["barras"]
    barras = [(f"=_ARMADO!{bb.c('X', i, True)}", f"=_ARMADO!{bb.c('Y', i, True)}", f"=_ARMADO!{bb.c('db', i, True)}") for i in range(NBAR)]
    demandas = []
    for i in range(NCOMB):
        nom = cref("kn", i)
        demandas.append((f'=IF({nom}="","",{nom})', f'=IF({nom}="","",N({cref("kp", i)}))', f'=IF({nom}="","",N({rref("rmx", i)}))',
                         f'=IF({nom}="","",N({rref("rmy", i)}))', f'=IF({nom}="","",{rref("rdc", i)})'))
    bloque_cadlink_3d(lb, h.h, ancla, 2, seccion, barras, demandas)
    return ancla


def hoja_colores(lb):
    """
    Los colores de las series de las gráficas en el tema claro y en el oscuro de la app, los de STRUCTURAL
    DESIGN. Nombre definido CadLink_Colores: dos columnas, el color del tema claro (el de la serie en la
    gráfica) y el del oscuro, RRGGBB (la misma forma que los demás libros nuevos).
    """
    h = lb.hoja("_COLORES", oculta=True)
    s_t, s_e, s_v = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb, "texto")
    h.poner(1, 1, "Colores de las series de las gráficas en los temas claro y oscuro de la app (paleta de STRUCTURAL DESIGN, "
                  "desktop_app/src/index.css). No se imprime.", estilo=s_t)
    for j, (e, w) in enumerate((("Serie", 20), ("Tema claro", 12), ("Tema oscuro", 12), ("Variable", 30), ("Qué es", 50))):
        h.poner(3, 1 + j, e, estilo=s_e)
        h.ancho(1 + j, w)
    for k, fila in enumerate(COLORES):
        for j, v in enumerate(fila):
            h.poner(4 + k, 1 + j, v, estilo=s_v)
    lb.nombre("CadLink_Colores", rango("_COLORES", 4, 2, 3 + len(COLORES), 3))
    h.color_pestana = "FF7F7F7F"


def graficas(lb, hd, arm):
    """Las gráficas P–Mx y P–My de DIAGRAMA: nominal y de diseño (curvas cerradas) y las demandas como puntos."""
    cv, dm = arm["curvas"], arm["demandas"]
    g = lambda k: f"_ARMADO!{cv.rng(k)}"  # noqa: E731
    for i in range(NCOMB):
        nom, dc = cref("kn", i), rref("rdc", i)
        dm.poner("i", i, f"{i + 1}")
        dm.poner("ycum", i, f'IF(AND({nom}<>"",N({dc})<=1),N({cref("kp", i)}),NA())')
        dm.poner("yno", i, f'IF(AND({nom}<>"",N({dc})>1),N({cref("kp", i)}),NA())')
    ycum, yno = f"_ARMADO!{dm.rng('ycum')}", f"_ARMADO!{dm.rng('yno')}"
    xmx = f"COMBINACIONES!{ref(C_RES + 2, 2 + jc(COLS_RES, 'rmx'), True)}:{ref(C_RES + 1 + NCOMB, 2 + jc(COLS_RES, 'rmx'), True)}"
    xmy = f"COMBINACIONES!{ref(C_RES + 2, 2 + jc(COLS_RES, 'rmy'), True)}:{ref(C_RES + 1 + NCOMB, 2 + jc(COLS_RES, 'rmy'), True)}"
    mitad = 2 + len(COLS_DIS) // 2
    for eje, x, c1, c2 in (("x", xmx, 2, mitad - 1), ("y", xmy, mitad, 1 + len(COLS_DIS))):
        M = "Mx" if eje == "x" else "My"
        gr = hd.grafica(Grafica(f"Diagrama de interacción P–{M}", (D_GRAF1, c1, D_GRAF2, c2), f"{M} (t·m)", "P (t)",
                                formato_x="#,##0", formato_y="#,##0"))
        gr.serie("Nominal Pn–Mn", g(eje + "mn"), g(eje + "pn"), color=COLOR["Nominal Pn–Mn"], ancho=1.25)
        gr.serie("Diseño ϕPn–ϕMn", g(eje + "md"), g(eje + "pd"), color=COLOR["Diseño ϕPn–ϕMn"], ancho=2.0)
        gr.serie("Cumple", x, ycum, color=COLOR["Cumple"], marcador="circle", tamano=6, linea=False)
        gr.serie("No cumple", x, yno, color=COLOR["No cumple"], marcador="circle", tamano=7, linea=False)


# ============================================================================= NUDO

def hoja_nudo(lb, mpr):
    """
    El nudo de arriba de la columna (NudosDeColumnas): columna fuerte–viga débil (ColumnaFuerte) y la
    fuerza cortante en el nudo en x y en y (Cortante). La columna de abajo es la de COLUMNA, con las
    Pu de sus combinaciones con sismo; la de arriba se supone de la misma sección y armado, con sus
    dos Pu con sismo extremas (el Mn nominal es cóncavo en P: el menor está en uno de los extremos).
    """
    N_ = "co_n"
    v = lambda x: N_ + x  # noqa: E731
    h = HojaDeCalculo(lb, "NUDO", "COLUMNA FUERTE–VIGA DÉBIL Y CORTANTE EN EL NUDO (NTC-Concreto 2023)",
                      "Revisión del nudo de arriba de la columna de la hoja «COLUMNA» (su ductilidad, su sección y sus materiales): columna "
                      "fuerte–viga débil en cada plano y en los dos sentidos del sismo, con las resistencias nominales a flexión de las columnas "
                      "(fy, FR = 1) a la carga axial con sismo que da el menor momento (6.4.2.2.2, 7.4.2.2.2 y 8.4.3.2), y la fuerza cortante en "
                      "el nudo en x y en y con las fuerzas de las barras de las vigas (6.9.4.2, 7.9.2.7 y 8.5.5). La columna de abajo es la de "
                      "«COLUMNA» con las Pu de sus combinaciones con sismo; la de arriba se supone de la misma sección y armado. El acero de las "
                      "vigas, el fy de «COLUMNA». Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver "
                      "AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023.", prefijo=N_, unidades="Unidades: t, t·m, cm, kg/cm²", ancho_nota=46)
    h.h.alto(2, 62)
    h.resumen([
        ("Nudo =", f'"Arriba de la columna de "&TEXT({n("b")},"0.#")&" × "&TEXT({n("h")},"0.#")&" cm, ductilidad "&LOWER({n("duc")})'
                   f'&IF({v("nar")}="SI",", con columna arriba",", sin columna arriba (azotea)")'),
        ("Columna fuerte–viga débil =", f'IF({v("exento")}="SI","no se revisa (8.4.3.1)","ΣMnc/(factor·ΣMb): "&TEXT({v("cfx")},"0.000")&" en el plano de Mx y "'
                                        f'&TEXT({v("cfy")},"0.000")&" en el de My (D/C)")'),
        ("Cortante en el nudo =", f'"Vuj/VRj = "&TEXT({v("dcjx")},"0.000")&" en x y "&TEXT({v("dcjy")},"0.000")&" en y"'),
    ])
    h.apartado("1. LAS COLUMNAS QUE LLEGAN AL NUDO")
    h.dato("¿La columna sigue arriba del nudo? =", "SI", None, nombre="nar", opciones=SI_NO, nota="NO en azotea")
    h.dato("Columna de arriba: Pu mínima con sismo =", 45.0, "t", "0.00", "Pamin", "De sus combinaciones con sismo")
    h.dato("Columna de arriba: Pu máxima con sismo =", 62.0, "t", "0.00", "Pamax")
    h.resultado("Columna de abajo: la mayor Pu con sismo =", f"IF({n('nsis')}>0,{n('psmax')},0)", "t", "0.00", "Pbmax")
    for e, M in (("x", "Mx"), ("y", "My")):
        h.resultado(f"Columna de abajo: Mn para {M} con la Pu que da el menor =",
                    f"IF({n('nsis')}>0,MIN({n('Mminmn' + e)}),{n('Mn0' + e)})", "t·m", "0.00", "Mnb" + e, "Exacto (fy, FR = 1) con cada Pu con sismo")
        mn = mpr["mn" + e]
        h.resultado(f"Columna de arriba: Mn para {M} con la Pu que da el menor =",
                    f'IF({v("nar")}="SI",MIN(_MPR!{mn.c("M", NCOMB + 1, True)},_MPR!{mn.c("M", NCOMB + 2, True)}),0)', "t·m", "0.00", "Mna" + e)
        h.resultado(f"Suma de las columnas para {M}, ΣMnc =", f"{v('Mnb' + e)}+{v('Mna' + e)}", "t·m", "0.00", "SMc" + e,
                    "La sección es simétrica: igual en los dos sentidos")
    h.resultado("¿Exenta? (sin columna arriba y Pu < Ag·f'c/10) =",
                f'IF(AND({v("nar")}<>"SI",{v("Pbmax")}<{n("Ag")}*{n("fc")}/10/1000),"SI","NO")', texto=True, nombre="exento",
                nota="6.4.2.2.1, 7.4.2.2.1 y 8.4.3.1")
    h.resultado("Factor sobre las vigas =", f"IF({BAJA},1,1.2)", None, "0.0", "fac", "1.0 en baja (6.4.2.2.2); 1.2 en media (7.4.2.2.2) y alta (8.4.3.2)")

    h.apartado("2. COLUMNA FUERTE–VIGA DÉBIL (6.4.2.2, 7.4.2.2 Y 8.4.3)")
    h.nota("ΣMb: la suma de las resistencias a flexión de las vigas que llegan al nudo en ese plano y en ese sentido del sismo: ΣMnb (fy, FR = 1) en "
           "ductilidad baja y media, ΣMprb (1.25fy, FR = 1, con las barras de la losa en el ancho efectivo de 8.5.2.2 si queda a tensión) en alta. "
           "Plano de Mx: las vigas paralelas a y; plano de My: las paralelas a x.", alto=40)
    # Vigas de 30 × 50 con 3#6 arriba y 2#6 abajo a los dos lados: Mn⁻ ≈ 14.5 y Mn⁺ ≈ 9.7 t·m, ΣMnb ≈ 24 t·m por sentido.
    datos = {"x": (24.0, 24.0), "y": (22.0, 22.0)}
    for e, M, vig in (("x", "Mx", "paralelas a y"), ("y", "My", "paralelas a x")):
        for sg, nom in (("p", "positivo"), ("n", "negativo")):
            h.dato(f"Plano de {M} (vigas {vig}): ΣMb en el sentido {nom} =", datos[e][0 if sg == "p" else 1], "t·m", "0.00", f"Mb{e}{sg}")
        for sg, nom in (("p", "positivo"), ("n", "negativo")):
            h.revision(f"Revisión: plano de {M}, sentido {nom}: ΣMnc ≥ factor·ΣMb", f"{v('fac')}*{v(f'Mb{e}{sg}')}/{v('SMc' + e)}",
                       "6.4.2.2.2, 7.4.2.2.2 y 8.4.3.2", nombre=f"cf{e}{sg}", estado=f'IF({v("exento")}="SI","N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
        h.resultado(f"Plano de {M}: la mayor de las dos =", f"MAX({v(f'cf{e}p')},{v(f'cf{e}n')})", None, "0.000", "cf" + e)
    h.resultado("Aviso =", f'IF({ALTA},"Si no cumple, las columnas de este nudo no cuentan para la resistencia ni la rigidez laterales y deben cumplir 7.4 '
                f'(8.4.3.3)",IF({BAJA},"En baja la desigualdad es estricta (ΣMnc > ΣMnb)","—"))', texto=True)

    h.apartado("3. FUERZA CORTANTE EN EL NUDO (6.9, 7.9.2.7 Y 8.5.5)")
    h.nota("Vuj = α·fy·(As superior de un lado + As inferior del otro) − Vcol, en los dos sentidos, con α = 1.25 en media y alta (8.5.2.1, 8.5.5.1, "
           "7.9.2.7.1) y 1 en baja (6.9.4.2.3). VRj = coeficiente·FR·√f'c·Aj con la tabla 6.9.5.2.1 (FR = 0.75) o la 8.5.5.3 (alta, FR = 0.85 de "
           "3.8.2.8.4); Aj = h·b con b el menor de (bv + bc)/2, bv + h y bc (6.9.5.2.2), h la dimensión de la columna paralela al cortante.", alto=40)
    ej = {"x": (30, 8.55, 5.94, 8.55, 5.94, 6.0, "SI", "SI", 50, "#6", "NO", 0),
          "y": (30, 8.55, 5.94, 8.55, 5.94, 6.0, "SI", "SI", 50, "#6", "NO", 0)}
    for d in ("x", "y"):
        hn, bc = (n("b"), n("h")) if d == "x" else (n("h"), n("b"))
        D = d.upper()
        e = ej[d]
        h.dato(f"Cortante en {d} (vigas paralelas a {d}): ancho de las vigas, bv =", e[0], "cm", "0.0", "bv" + d)
        h.dato(f"Cortante en {d}: As superior de la viga izquierda =", e[1], "cm²", "0.00", "asi" + d, "En alta, con las barras de la losa (8.5.2.2)")
        h.dato(f"Cortante en {d}: As inferior de la viga izquierda =", e[2], "cm²", "0.00", "aii" + d)
        h.dato(f"Cortante en {d}: As superior de la viga derecha =", e[3], "cm²", "0.00", "asd" + d, "0 si no hay viga de ese lado")
        h.dato(f"Cortante en {d}: As inferior de la viga derecha =", e[4], "cm²", "0.00", "aid" + d)
        h.dato(f"Cortante en {d}: cortante de la columna congruente con las vigas, Vcol =", e[5], "t", "0.00", "vcol" + d, "8.5.2.1 y 6.9.4.2.3")
        h.dato(f"Cortante en {d}: hay vigas a los dos lados (o la viga se extiende, 6.9.5.2.4) =", e[6], None, nombre="vc" + d, opciones=SI_NO)
        h.dato(f"Cortante en {d}: nudo confinado por vigas transversales =", e[7], None, nombre="cnf" + d, opciones=SI_NO,
               nota="6.9.5.2.5; 8.5.5.3.a y b en alta")
        h.dato(f"Cortante en {d}: peralte de la viga más alta =", e[8], "cm", "0.0", "hv" + d)
        h.dato(f"Cortante en {d}: barra más gruesa de las vigas que pasa por el nudo =", e[9], None, nombre="vb" + d, opciones=VARILLAS)
        h.dato(f"Cortante en {d}: Pu/(Ag·f'c) ≥ 0.3 arriba, o los muros toman más de la mitad del sismo =", e[10], None, nombre="cam" + d, opciones=SI_NO,
               nota="8.5.2.5.1: 15db en vez de 20db")
        h.dato(f"Cortante en {d}: excentricidad entre el eje de la viga y el centroide de la columna =", e[11], "cm", "0.0", "exc" + d)
        al = f"IF({BAJA},1,1.25)"
        h.resultado(f"Cortante en {d}: Vuj (el mayor de los dos sentidos) =",
                    f"MAX({al}*{n('fy')}*({v('asi' + d)}+{v('aid' + d)})/1000,{al}*{n('fy')}*({v('asd' + d)}+{v('aii' + d)})/1000)-{v('vcol' + d)}",
                    "t", "0.00", "vuj" + d)
        h.resultado(f"Cortante en {d}: Aj = h·b =", f"{hn}*MIN(({v('bv' + d)}+{bc})/2,{v('bv' + d)}+{hn},{bc})", "cm²", "#,##0.0", "aj" + d, "6.9.5.2.2")
        cc, vc, cf = f'({v("nar")}="SI")', f'({v("vc" + d)}="SI")', f'({v("cnf" + d)}="SI")'
        coef = (f"IF({ALTA},IF(AND({cc},{vc}),IF({cf},5.5,4.5),IF(OR({cc},{vc}),IF({cf},4.5,3.5),IF({cf},3.5,2))),"
                f"IF(AND({cc},{vc}),IF({cf},6.4,5.3),IF(OR({cc},{vc}),IF({cf},5.3,4),IF({cf},4,3.2))))")
        h.resultado(f"Cortante en {d}: coeficiente de la tabla (kg y cm) =", coef, None, "0.0", "cj" + d, "Tabla 6.9.5.2.1 (baja y media) u 8.5.5.3 (alta)")
        h.resultado(f"Cortante en {d}: VRj = coeficiente·FR·√f'c·Aj =", f"{v('cj' + d)}*IF({ALTA},0.85,0.75)*SQRT({n('fc')})*{v('aj' + d)}/1000", "t", "0.00",
                    "vrj" + d, "FR = 0.85 en alta (3.8.2.8.4), 0.75 en baja y media")
        h.revision(f"Revisión: fuerza cortante en el nudo en {d}, Vuj ≤ VRj", f"MAX(0,{v('vuj' + d)})/{v('vrj' + d)}", "6.9.4.2, 7.9.2.7 y 8.5.5", nombre="dcj" + d)
        gr = n("grado")
        veces = f'IF(AND({v("cam" + d)}="SI",{gr}<56),15,IF({gr}>=70,32,IF({gr}>=56,26,20)))'
        dbv = f'VALUE(SUBSTITUTE({v("vb" + d)},"#",""))*2.54/8'
        h.revision(f"Revisión: peralte del nudo en {d} ≥ el mayor de 20db (de las vigas) y hv/2 (alta)",
                   f"MAX({veces}*{dbv},{v('hv' + d)}/2)/{hn}", "8.5.2.5 y 8.5.2.5.1", estado=na(f"NOT({ALTA})"), nombre="rpn" + d)
        h.revision(f"Revisión: excentricidad de la viga en {d} ≤ bc/10 (alta) o bc/8 (media)", f"ABS({v('exc' + d)})/IF({ALTA},{bc}/10,{bc}/8)",
                   "8.5.5.5 y 7.9.2.7.3", estado=na(BAJA), nombre="rex" + d)
        h.resultado(f"Cortante en {d}: aviso =", f'IF({v("hv" + d)}>2*{hn},"La viga mide más del doble del peralte de la columna: el nudo se diseña con '
                    f'puntales y tensores (6.9.3.1, 7.9.2.2)","—")', texto=True)
    h.finalizar()
    return h


# ============================================================================= ETABS y _FUERZAS

# La hoja ETABS: las columnas de concreto del modelo de ETABS, una por frame y por piso, y lo que da la
# hoja COLUMNA con cada una. La llenan dos botones de CadLink que no están en el libro (el módulo
# CadLinkColumnas.bas, que CadLink agrega en memoria con CadLinkEtabs.bas; en Excel la hoja se ve igual,
# sin los botones): «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» escribe los datos de cada columna (B a
# AF: lo que sale del modelo, y los estribos y la esbeltez de cada una), de dónde salió cada dato (en la
# columna oculta BB, que AG muestra con una fórmula) y sus fuerzas en la hoja oculta _FUERZAS; «CALCULAR
# TODAS LAS COLUMNAS» pasa cada renglón por COLUMNA y COMBINACIONES y escribe el resumen en las columnas
# ocultas AS a BA, que las de AI a AQ muestran con fórmulas (así la vista de la hoja como app pinta CUMPLE
# / NO CUMPLE como en las demás hojas, y la tabla no se rompe por un texto largo escrito en un renglón).
# Es la misma forma que la hoja ETABS de
# MUROS DE CONCRETO ARMADO (muros_concreto.py). CadLinkColumnas.bas conoce estos renglones y columnas
# (las constantes de su encabezado) y revisa los encabezados antes de escribir: si se mueven aquí, se
# mueven allá.
ETB_TITULO = "COLUMNAS DE CONCRETO DEL MODELO DE ETABS (NTC-Concreto 2023)"
ETB_ENC = 14                     # renglón del encabezado de la tabla de columnas
ETB_PRIMERA = ETB_ENC + 1        # primera columna
ETB_N = 1000                     # columnas con fórmula en AI:AQ (CadLinkColumnas alarga las fórmulas si hay más)
ETB_COMB_B = "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX"
ETB_COMB_A = "ENVOL X DIN, ENVOL Y DIN, 1.5 CM + 1.7 CVMAX, 1.5 CARGA MAX"
ETB_COLS = [
    # (encabezado, ancho, formato, dato): B a AF, lo que escribe la lectura de ETABS. Los datos (en verde) los
    # usa «CALCULAR TODAS LAS COLUMNAS»; uno vacío se queda con el de la hoja COLUMNA. De B a K y de AD a AF, lo
    # que sale del modelo; de L a S, el armado, que sale del modelo solo si en ETABS es para revisar; de T a AC,
    # el resto de los estribos y la esbeltez de cada columna, que el modelo no da. Lo que el modelo no da lo
    # llena la lectura con lo de COLUMNA (el armado longitudinal se queda vacío: el de COLUMNA), salvo lo, la
    # que pide la norma para esa columna, y so y s si los de COLUMNA pasan del máximo que pide para ella; al
    # volver a leer se queda lo que tenga el renglón. AG (ETB_NOTA) dice de dónde salió cada uno.
    ("Columna", 8, "@", False),
    ("Piso", 10, "@", False),
    ("Sección", 13, "@", False),
    ("b (cm)", 7, "0.0", True),
    ("h (cm)", 7, "0.0", True),
    ("L (m)", 7, "0.00", False),
    ("H (m)", 7, "0.00", True),
    ("f'c (kg/cm²)", 9, "#,##0", True),
    ("Planta baja", 7, "@", True),
    ("Tercio inferior", 8, "@", True),
    ("Varilla", 7, "@", True),
    ("Barras en cada cara b", 8, "0", True),
    ("Barras en cada cara h", 8, "0", True),
    ("Recubrimiento (cm)", 9, "0.0", True),
    ("Estribo", 7, "@", True),
    ("Grapa", 7, "@", True),
    ("Ramas en x", 7, "0", True),
    ("Ramas en y", 7, "0", True),
    ("so (cm)", 7, "0.0", True),
    ("s (cm)", 7, "0.0", True),
    ("lo (cm)", 7, "0", True),
    ("fyt (kg/cm²)", 8, "#,##0", True),
    ("Restringida para Mx", 9, "@", True),
    ("k para Mx", 7, "0.00", True),
    ("Fas para Mx", 7, "0.000", True),
    ("Restringida para My", 9, "@", True),
    ("k para My", 7, "0.00", True),
    ("Fas para My", 7, "0.000", True),
    ("Pu máx (t)", 9, "0.00", False),
    ("Mux máx (t·m)", 9, "0.00", False),
    ("Muy máx (t·m)", 9, "0.00", False),
]
# AG: de dónde salió cada dato de la columna, lo que escribe la lectura en BB (oculta); AG lo muestra con una
# fórmula, como el resumen (la vista de la hoja como app no toma como tabla un renglón con un texto largo escrito).
ETB_NOTA = "De dónde salen los datos (al leer)"
ETB_COL_NOTA = 2 + len(ETB_COLS)                # AG
ETB_RES = [
    # (encabezado, ancho, formato): AI a AQ, el resumen de «CALCULAR TODAS LAS COLUMNAS» (de AS a BA). La lista
    # de lo que no cumple va al final: es larga, y así lo demás queda junto a los datos de la columna.
    ("Resultado", 12, "@"),
    ("D/C flexocompresión", 10, "0.000"),
    ("Combinación que gobierna", 30, "@"),
    ("V/VR cortante", 9, "0.000"),
    ("Combinación que gobierna", 27, "@"),
    ("Esbeltez", 24, "@"),
    ("Confinamiento", 22, "@"),
    ("Revisión que gobierna", 34, "@"),
    ("Revisiones que no cumplen", 46, "@"),
]
ETB_COL_RES = ETB_COL_NOTA + 2                  # AI (AH queda vacía)
ETB_COL_CRUDO = ETB_COL_RES + len(ETB_RES) + 1  # AS (AR queda vacía)
ETB_COL_NOTA_CRUDO = ETB_COL_CRUDO + len(ETB_RES)  # BB: la nota tal cual la escribe la lectura (oculta)

FZA_ENC = 4                       # _FUERZAS: renglón del encabezado
FZA_COLS = [("Columna", 8, "@"), ("Piso", 10, "@"), ("Combinación", 24, "@"), ("Extremo", 10, "@"), ("Paso", 7, "@"),
            ("P (t)", 11, "0.000"), ("V2 (t)", 11, "0.000"), ("V3 (t)", 11, "0.000"), ("T (t·m)", 11, "0.000"),
            ("M2 (t·m)", 11, "0.000"), ("M3 (t·m)", 11, "0.000")]


def hoja_etabs(lb, h):
    """
    La hoja ETABS: de dónde se leen las columnas (las combinaciones de diseño, como en la hoja ETABS de
    TRABES DE CONCRETO y de MUROS DE CONCRETO ARMADO, y cuáles tienen sismo) y la tabla de columnas con su
    revisión. Se llena al final (sus estilos van después de los de las demás hojas, que así no cambian).
    """
    es = lb.estilos
    h.congelar = ETB_ENC
    ultima_col = ETB_COL_RES + len(ETB_RES) - 1
    h.ancho(1, 2)
    s_tit = es.xf(14, True, horizontal="center")
    s_desc = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
    s_apa = es.xf(10, True, relleno=RELLENO_APARTADO, horizontal="left")
    s_nom = es.xf(10, ajustar=True, sangria=1)
    s_dato = es.xf(10, True, color=VERDE_DATO, relleno=RELLENO_DATO, formato="@", horizontal="left", sangria=1)
    s_res = es.xf(10, True, color=AZUL, formato="@", horizontal="left", sangria=1)
    s_nota = es.xf(8, cursiva=True, color=GRIS_NOTA, ajustar=True, vertical="top")
    h.poner(1, 2, ETB_TITULO, estilo=s_tit)
    h.combinar(1, 2, 1, ultima_col)
    h.alto(1, 24)
    h.poner(2, 2, "Todas las columnas de concreto del modelo abierto en ETABS y su revisión con las hojas COLUMNA y COMBINACIONES. "
                  "«LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» (botón de CadLink) escribe un renglón por columna (frame) y por piso: su "
                  "sección b × h (t3 y t2 de ETABS), su longitud L de nudo a nudo, la altura libre H (L menos el peralte de la trabe más "
                  "peraltada que llega a su nudo de arriba), el f'c de su material, si es de planta baja y si arranca en el tercio inferior "
                  "de la estructura, el armado de su sección si en ETABS es para revisar («Reinforcement to be Checked»), los estribos y la "
                  "esbeltez de cada columna, y las fuerzas de cada combinación en sus dos extremos en la hoja oculta «_FUERZAS». «CALCULAR "
                  "TODAS LAS COLUMNAS» pasa cada renglón por COLUMNA (lo que no va en el renglón, como la ductilidad y el grupo, es lo de "
                  "COLUMNA para todas) y COMBINACIONES (cada combinación con sus dos extremos; las de varios valores, como las envolventes, "
                  "con las ocho combinaciones de signos de P, Mux y Muy), y escribe aquí el resultado; al final COLUMNA y COMBINACIONES "
                  "quedan como estaban. Los datos en verde se pueden cambiar antes de calcular; uno vacío se queda con el de COLUMNA. Al volver "
                  "a leer, cada columna que ya estaba (por su etiqueta y su piso) se queda con lo que tenga su renglón en lo que ETABS no da; "
                  "lo que sale del modelo se vuelve a leer. Unidades: t, t·m, cm, m y kg/cm².", estilo=s_desc)
    h.combinar(2, 2, 2, ultima_col)
    h.alto(2, 64)

    h.poner(4, 2, "1. LECTURA DE ETABS", estilo=s_apa)
    h.combinar(4, 2, 4, 10)
    h.alto(4, 18.95)
    filas = [
        (5, "Grupo de la estructura =", "B", "etgrupo", ["A", "B"], "NTC-Criterios: el grupo dice qué combinaciones de la lista se usan"),
        (6, "Combinaciones grupo B =", ETB_COMB_B, "etcombB", None, "Separadas por comas, como en la hoja ETABS de TRABES DE CONCRETO"),
        (7, "Combinaciones grupo A =", ETB_COMB_A, "etcombA", None, None),
    ]
    for f, etiqueta, valor, nombre, opciones, nota in filas:
        h.poner(f, 2, etiqueta, estilo=s_nom)
        h.combinar(f, 2, f, 3)
        h.poner(f, 4, valor, estilo=s_dato)
        h.combinar(f, 4, f, 10)
        if opciones:
            h.lista(f, 4, opciones)
        lb.nombre(n(nombre), rango("ETABS", f, 4))
        h.alto(f, 16.5)
    h.poner(8, 2, "Combinaciones que se usan =", estilo=s_nom)
    h.combinar(8, 2, 8, 3)
    h.poner(8, 4, formula=f'IF({n("etgrupo")}="A",{n("etcombA")},{n("etcombB")})', estilo=s_res)
    h.combinar(8, 4, 8, 10)
    lb.nombre(n("etcomb"), rango("ETABS", 8, 4))
    h.poner(9, 2, "Combinaciones con sismo =", estilo=s_nom)
    h.combinar(9, 2, 9, 3)
    h.poner(9, 4, "ENVOL X DIN, ENVOL Y DIN", estilo=s_dato)
    h.combinar(9, 4, 9, 10)
    lb.nombre(n("etsis"), rango("ETABS", 9, 4))
    cuantas = 'IF(TRIM({0})="",0,LEN(TRIM({0}))-LEN(SUBSTITUTE(TRIM({0}),",",""))+1)'
    h.poner(10, 2, "Combinaciones que se usan / con sismo =", estilo=s_nom)
    h.combinar(10, 2, 10, 3)
    h.poner(10, 4, formula=f'{cuantas.format(n("etcomb"))}&" / "&{cuantas.format(n("etsis"))}', estilo=s_res)
    h.combinar(10, 4, 10, 10)
    for f in (8, 9, 10):
        h.alto(f, 16.5)
    h.poner(11, 2, "Se leen las barras verticales (frames) cuya sección (Define > Section Properties > Frame Sections) dice «COLUMNA DE "
                   "CONCRETO» en sus notas (Notes), sin distinguir mayúsculas, acentos ni espacios. b en x (el eje local 2, t3 de ETABS) y h en y "
                   "(el eje local 3, t2), como el motor de CadLink. Signos como en la hoja COMBINACIONES: Pu = −P, Mux = −M2, Muy = M3, Vux = V2 y "
                   "Vuy = V3 de ETABS; el extremo inferior es el de menor cota. «Combinaciones con sismo» la escribe la lectura con lo que tiene "
                   "cada combinación en ETABS (un espectro de respuesta o un patrón de sismo) y se puede corregir. Las de la lista que no "
                   "existen en el modelo se dicen y se omiten. Armado: varilla, barras en cada cara (con las esquinas), estribo, grapa y ramas "
                   "en x y en y (con las dos del estribo) como en ETABS; la varilla y las barras vacías, el armado de la hoja COLUMNA. Lo que "
                   "ETABS no da lo llena la lectura con lo de COLUMNA: el estribo, la grapa y las ramas (de sus grapas), so, s, fyt, si es "
                   "restringida, k y Fas en cada dirección; salvo lo, que es la que pide la norma para esa columna (la lo requerida de COLUMNA: "
                   "el mayor de H/6, la mayor dimensión y 60 cm, y en planta baja H/2; 6.4.4.4.2.4, 7.4.4.2.2 y 8.4.5.1) redondeada hacia "
                   "arriba a 5 cm, y so y s, que si los de COLUMNA pasan del máximo que pide la norma para esa columna (b/4, 6db u 8db, 16db, "
                   "48 veces el estribo…) son ese máximo redondeado hacia abajo a 0.5 cm. La última columna dice de dónde salió cada uno.",
           estilo=s_nota)
    h.combinar(11, 2, 11, ultima_col)
    h.alto(11, 48)

    h.poner(13, 2, "2. COLUMNAS LEÍDAS Y SU REVISIÓN CON LA HOJA COLUMNA", estilo=s_apa)
    h.combinar(13, 2, 13, ultima_col)
    h.alto(13, 18.95)
    s_enc = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    h.alto(ETB_ENC, 42)
    estilos = []
    for j, (enc, ancho, fmt, dato) in enumerate(ETB_COLS):
        c = 2 + j
        h.poner(ETB_ENC, c, enc, estilo=s_enc)
        h.ancho(c, ancho)
        if dato:
            estilos.append(es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato=fmt, horizontal="center"))
        else:
            estilos.append(es.xf(9, borde="fino", formato=fmt, horizontal="left" if fmt == "@" else "center", sangria=1 if fmt == "@" else 0))
    # De dónde salió cada dato (una nota gris, como las de las hojas; la escribe la lectura en BB).
    h.poner(ETB_ENC, ETB_COL_NOTA, ETB_NOTA, estilo=s_enc)
    h.ancho(ETB_COL_NOTA, 44)
    s_origen = es.xf(8, cursiva=True, color=GRIS_NOTA, borde="fino", formato="@", horizontal="left", ajustar=True)
    h.ancho(ETB_COL_RES - 1, 2)
    for j, (enc, ancho, fmt) in enumerate(ETB_RES):
        h.poner(ETB_ENC, ETB_COL_RES + j, enc, estilo=s_enc)
        h.ancho(ETB_COL_RES + j, ancho)
    h.ancho(ETB_COL_CRUDO - 1, 2)
    s_crudo = es.xf(8, color=GRIS_NOTA)
    for j in range(len(ETB_RES)):
        # Las columnas del resumen tal cual lo escribe CadLink: ocultas (ancho 0).
        h.ancho(ETB_COL_CRUDO + j, 0)
        h.poner(ETB_ENC, ETB_COL_CRUDO + j, ETB_RES[j][0], estilo=s_crudo)
    h.ancho(ETB_COL_NOTA_CRUDO, 0)
    h.poner(ETB_ENC, ETB_COL_NOTA_CRUDO, ETB_NOTA, estilo=s_crudo)
    s_resq = [es.xf(9, True, borde="fino", formato="@", horizontal="center"),
              es.xf(9, True, color=AZUL, borde="fino", formato="0.000", horizontal="center"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(9, True, color=AZUL, borde="fino", formato="0.000", horizontal="center"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left", ajustar=True)]
    for i in range(ETB_N):
        f = ETB_PRIMERA + i
        for j in range(len(ETB_COLS)):
            h.poner(f, 2 + j, None, estilo=estilos[j])
        nota = ref(f, ETB_COL_NOTA_CRUDO)
        h.poner(f, ETB_COL_NOTA, formula=f'IF({nota}="","",{nota})', estilo=s_origen)
        for j in range(len(ETB_RES)):
            crudo = ref(f, ETB_COL_CRUDO + j)
            h.poner(f, ETB_COL_RES + j, formula=f'IF({crudo}="","",{crudo})', estilo=s_resq[j])
        for j in (1, 3):
            h.condicional_mayor_que_1(f, ETB_COL_RES + j)
    ultima = ETB_PRIMERA + ETB_N - 1
    h.condicional_cumple(ETB_PRIMERA, ETB_COL_RES, ultima, ETB_COL_RES)
    # Los datos de texto y los del armado se eligen de una lista, la misma de COLUMNA (así en la vista de la hoja como
    # app también son datos, y se pueden llenar los que la lectura deja vacíos): planta baja, tercio inferior y si es
    # restringida en cada dirección SI/NO, la varilla, el estribo y la grapa de su catálogo, y las barras de cada cara
    # (con las esquinas) y las ramas de 2 a NMAX + 2. Una lista por columna, para los mil renglones.
    piezas = [str(k) for k in range(2, NMAX + 3)]
    for enc, opciones in (("Planta baja", SI_NO), ("Tercio inferior", SI_NO), ("Varilla", VARILLAS), ("Barras en cada cara b", piezas),
                          ("Barras en cada cara h", piezas), ("Estribo", ESTRIBOS), ("Grapa", ESTRIBOS), ("Ramas en x", piezas),
                          ("Ramas en y", piezas), ("Restringida para Mx", SI_NO), ("Restringida para My", SI_NO)):
        c = 2 + [x[0] for x in ETB_COLS].index(enc)
        h.listas.append((f"{ref(ETB_PRIMERA, c)}:{ref(ultima, c)}", '"' + ",".join(opciones) + '"', None))
    # El área de impresión llega a la primera columna; «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» la lleva
    # hasta la última que escribe (así no se imprimen mil renglones vacíos).
    h.area_impresion = [(1, 1, ETB_PRIMERA, ultima_col)]
    h.horizontal = True
    h.filas_titulo = (ETB_ENC, ETB_ENC)
    return h


def hoja_fuerzas(lb):
    """_FUERZAS (oculta): las fuerzas de las columnas leídas en sus dos extremos, como las da FrameForce (en t y t·m)."""
    es = lb.estilos
    h = lb.hoja("_FUERZAS", oculta=True)
    h.color_pestana = "FF7F7F7F"
    h.poner(1, 2, "FUERZAS DE LAS COLUMNAS LEÍDAS DE ETABS (auxiliar de la hoja ETABS; no se imprime)", estilo=estilo_aux(lb, "titulo"))
    h.poner(2, 2, "La escribe «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO» y la usa «CALCULAR TODAS LAS COLUMNAS»: los renglones de FrameForce "
                  "de las columnas de la hoja ETABS en sus dos extremos (la primera y la última estación), con los signos de ETABS (P positiva "
                  "en tensión) y en sus ejes locales. Abajo es el extremo de menor cota. Las combinaciones de varios valores (las envolventes y "
                  "las de espectro) dan dos renglones en cada extremo, con su paso de ETABS («Max» y «Min»).", estilo=es.xf(8, cursiva=True, color=GRIS_DESC))
    s_e = estilo_aux(lb, "enc")
    h.ancho(1, 2)
    for j, (enc, ancho, fmt) in enumerate(FZA_COLS):
        h.poner(FZA_ENC, 2 + j, enc, estilo=s_e)
        h.ancho(2 + j, ancho)
    h.congelar = FZA_ENC
    return h


# ============================================================================= el libro

def construir():
    lb = Libro("Columnas de concreto - NTC 2023")
    h = columna_datos(lb)
    hc = lb.hoja("COMBINACIONES")
    hd = lb.hoja("DIAGRAMA")
    tdem, tres = hoja_combinaciones(lb, hc)
    tablas = hoja_diagrama(lb, hd)
    ha = lb.hoja("_ARMADO", oculta=True)
    hb = lb.hoja("_COMB", oculta=True)
    hm = lb.hoja("_MPR", oculta=True)
    arm = hoja_armado(lb, ha, tablas)
    cmb = hoja_comb(lb, hb)
    mpr = hoja_mpr(lb, hm)
    columna_propiedades(h, lb, arm, mpr, cmb)
    columna_revisiones(h, lb, arm, cmb)
    columna_3d(lb, h, arm)
    h.finalizar()
    estado, cuantas = h._resumen
    lb.nombre(n("estado"), rango(h.h.nombre, estado, 3))
    lb.nombre(n("nnc"), rango(h.h.nombre, cuantas, 3))
    llenar_resultados(lb, hc, tres, {**cmb, **mpr})
    graficas(lb, hd, arm)
    hn = hoja_nudo(lb, mpr)
    estado_n, _ = hn._resumen
    lb.nombre("co_nestado", rango(hn.h.nombre, estado_n, 3))
    # NUDO va después de DIAGRAMA, antes de las ocultas.
    lb.hojas.remove(hn.h)
    lb.hojas.insert(3, hn.h)
    hoja_colores(lb)
    # ETABS y _FUERZAS al final, para que las demás hojas (y sus estilos) salgan idénticas; ETABS se ve después
    # de NUDO, antes de las ocultas.
    he = lb.hoja("ETABS")
    hoja_etabs(lb, he)
    lb.hojas.remove(he)
    lb.hojas.insert(4, he)
    hoja_fuerzas(lb)
    return lb


if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    construir().guardar(salida)
    print("escrito", salida)
