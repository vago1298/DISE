#!/usr/bin/env python3
"""
LOSA MACIZA EN DOS DIRECCIONES (NTC-Concreto 2023): EL LIBRO DE EXCEL DE CADLINK

Escribe client/src/CadLink.App/Plantillas/Hojas/LOSA EN DOS DIRECCIONES - NTC 2023.xlsx, la hoja de
cálculo de un tablero de losa maciza perimetralmente apoyada: rectangular, apoyado en vigas o muros en
sus cuatro lados, por metro de ancho. Es el par de «LOSA EN UNA DIRECCION - NTC 2023.xlsx» y da lo
mismo que el motor de CadLink para los mismos datos; el motor es la referencia de cada cuenta:

    client/src/CadLink.Diseno/Concreto/Losas/LosaPerimetral.cs        (TableroPerimetral, ArmadoDeLosaPerimetral,
                                                                       DisenoDeLosaPerimetral.Revisar y Deflexiones)
    client/src/CadLink.Diseno/Concreto/Losas/CoeficientesDeTablero.cs (tabla 3.4.2.1, 3.4.3.1 y tabla 3.4.4.2)
    client/src/CadLink.Diseno/Concreto/Losas/ReglasDeLosas.cs         (RevisarFlexion, mínimos, separaciones, flechas)
    client/src/CadLink.Diseno/Concreto/Base/*.cs                      (flexión por compatibilidad, cortante sin estribos)

Las hojas:
    LOSA EN DOS DIRECCIONES  datos, planta del tablero, momentos y todas las revisiones del motor, en su orden;
    FLECHAS                  la flecha de la franja central corta (13.4), paso a paso;
    _TABLAS                  oculta: las tablas 3.4.2.1 (7 tipos × 6 renglones × 7 valores de m × 2 casos),
                             3.4.4.2, 4.13.3.1 y 13.4.4.1;
    _PLANTA                  oculta: los puntos de la gráfica «Planta del tablero»;
    _REVISIONES              oculta: las revisiones con su D/C, para la que gobierna;
    _COLORES                 oculta: el par del tema oscuro de cada color de la gráfica (CadLink_Colores).

LO QUE HACE, COMO EL MOTOR (DisenoDeLosaPerimetral.Revisar):
    1. límites del método de coeficientes (3.4.2.1 d: viva/muerta ≤ 2.5 o 1.5; 3.4.4.3: carga de muros);
    2. tipo de tablero según sus bordes discontinuos (CoeficientesDeTablero.Clasificar), coeficientes
       interpolados en m y M = coeficiente·10⁻⁴·wu·a1²; con dos bordes opuestos discontinuos, el tablero
       extremo del lado seguro (el «aproximado» del motor);
    3. con los tableros vecinos que se den: 3.4.2.1 c) y la distribución de 3.4.3.1 (el borde común con el
       mayor de los dos negativos ya distribuidos);
    4. recubrimiento (4.13.2.2 b y 4.13.3.2);
    5. flexión de cada sección con el peralte de su lecho (el corto por fuera, el largo por dentro; el
       superior de los bordes cortos por dentro del de los largos): MR por compatibilidad (3.6) con el FR
       de la tabla 3.8.2.2, acero mínimo, separación y sección controlada por tensión (RevisarFlexion);
    6. franjas de columna (0.60, informativas), esquinas exteriores (6.7.7.3.1), cortante a d del paño con
       el criterio propio del motor y espesor mínimo o flecha (tabla 6.7.3.1.2 y 13.4).

LAS REVISIONES SE DECIDEN COMO EN EL MOTOR: la D/C va en la columna C y el estado en la D sale de
comparar el valor con su límite con la misma holgura de Revision.Cumple (una parte en un millón), en las
unidades del motor (kg y cm). Las que el motor no hace con esos datos dicen N/A.

Los colores de la gráfica son los de STRUCTURAL DESIGN (ver PALETA_SD abajo).

    python3 tools/hojas_ntc/losa_dos_direcciones.py [SALIDA.xlsx]

Sigue al motor de diseño de CadLink (CadLink.Diseno), que adapta la organización de STRUCTURAL DESIGN
(Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md); el método de coeficientes de la
tabla 3.4.2.1 se escribió desde cero con la NTC-Concreto 2023.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import RELLENO_APARTADO, RELLENO_TABLA, Grafica, HojaDeCalculo, Libro, hoja_colores, rango  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SALIDA = os.path.join(REPO, "client", "src", "CadLink.App", "Plantillas", "Hojas", "LOSA EN DOS DIRECCIONES - NTC 2023.xlsx")

P = "ld_"
HOJA = "LOSA EN DOS DIRECCIONES"
FLE, TAB, PLA, REV = "FLECHAS", "_TABLAS", "_PLANTA", "_REVISIONES"


def n(clave):
    """El nombre definido de una celda: «a1» → «ld_a1»."""
    return P + clave


# ----------------------------------------------------------------------------- colores

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css), cada papel con su valor del tema claro y
# del oscuro. La planta del tablero se dibuja como su vista de losas (PlantaLosa.tsx): el contorno del
# concreto en --sb-concrete-line y los bordes sin continuidad en --sb-borde-apoyado; los ejes en
# --sb-grid; las zonas de refuerzo de esquina en --sb-corrida (el refuerzo) y el límite de las franjas
# de columna en --sb-label-orange. La gráfica lleva el del tema claro (Excel y la memoria son papel
# blanco, como en STRUCTURAL DESIGN); la hoja oculta «_COLORES» da el par del tema oscuro
# (CadLink_Colores), con el que la vista de la hoja de CadLink la pinta en oscuro.
PALETA_SD = {
    # papel: (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    "ejes": ("Ejes de los apoyos", "8D97A6", "6F7A89", "--sb-grid", "los ejes de las vigas o muros de apoyo"),
    "continuo": ("Bordes continuos", "4B5563", "AAB3BF", "--sb-concrete-line", "los bordes con tablero vecino"),
    "discontinuo": ("Bordes discontinuos", "1666C5", "6AA8F2", "--sb-borde-apoyado", "los bordes sin continuidad (bordes de la losa)"),
    "franjas": ("Franjas de columna (a1/4)", "D9822B", "F0A04B", "--sb-label-orange", "el límite de las franjas de columna (6.7.4.1.4)"),
    "esquinas": ("Refuerzo de esquina (a2/5)", "A3181F", "E5575C", "--sb-corrida", "las zonas de refuerzo de las esquinas exteriores (6.7.7.3.1.2)"),
}


def color(papel):
    """El color de la serie en la gráfica: el del tema claro de STRUCTURAL DESIGN."""
    return PALETA_SD[papel][1]


# ----------------------------------------------------------------------------- tablas de la norma

# Tabla 3.4.2.1, tal como la tiene el motor (CoeficientesDeTablero.Tabla, que la transcribe de la edición
# 2023 sin corregir sus erratas aparentes: 2 597, 446 y la serie 448, 402, 220, 313). Por tipo de tablero
# (1 interior, 2 de borde con un lado corto discontinuo, 3 de borde con un lado largo discontinuo, 4 de
# esquina, 5 extremo con un lado largo continuo, 6 extremo con un lado corto continuo, 7 aislado) y
# renglón (1 negativo en bordes interiores o el continuo, claro corto; 2 ídem, claro largo; 3 negativo en
# bordes discontinuos, claro corto; 4 ídem, claro largo; 5 positivo corto; 6 positivo largo): por cada
# m = 0, 0.5 … 1.0, el valor del caso I y el del II. None: el renglón no existe en ese tipo (el motor da 0).
RELACIONES = [0.0, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0]
TIPOS = ["Interior (todos los bordes continuos)", "De borde (un lado corto discontinuo)", "De borde (un lado largo discontinuo)",
         "De esquina (dos lados adyacentes discontinuos)", "Extremo (tres bordes discontinuos, un lado largo continuo)",
         "Extremo (tres bordes discontinuos, un lado corto continuo)", "Aislado (cuatro lados discontinuos)"]
RENGLONES = ["Negativo en bordes interiores (o el continuo), claro corto", "Negativo en bordes interiores (o el continuo), claro largo",
             "Negativo en bordes discontinuos, claro corto", "Negativo en bordes discontinuos, claro largo",
             "Positivo, claro corto", "Positivo, claro largo"]
TABLA_3421 = {
    (1, 1): [998, 1018, 1160, 1450, 907, 1096, 736, 894, 607, 742, 503, 619, 418, 519],
    (1, 2): [516, 544, 550, 630, 517, 620, 492, 604, 466, 577, 436, 543, 418, 519],
    (1, 3): None,
    (1, 4): None,
    (1, 5): [630, 668, 312, 322, 331, 310, 330, 329, 298, 302, 256, 259, 209, 209],
    (1, 6): [175, 181, 139, 144, 174, 139, 200, 172, 213, 192, 216, 204, 209, 209],
    (2, 1): [998, 1018, 1163, 1691, 965, 1326, 785, 1072, 652, 895, 546, 746, 460, 639],
    (2, 2): [516, 544, 561, 630, 525, 620, 498, 604, 470, 577, 440, 543, 421, 639],
    (2, 3): None,
    (2, 4): [326, 0, 258, 0, 248, 0, 236, 0, 222, 0, 206, 0, 190, 0],
    (2, 5): [630, 668, 329, 356, 292, 306, 331, 288, 311, 307, 276, 288, 238, 255],
    (2, 6): [179, 187, 232, 201, 263, 225, 266, 254, 266, 270, 263, 277, 286, 346],
    (3, 1): [1060, 1143, 1292, 2597, 981, 1219, 777, 965, 628, 777, 512, 596, 421, 519],
    (3, 2): [587, 687, 566, 883, 540, 829, 513, 769, 482, 735, 483, 700, 461, 652],
    (3, 3): [651, 0, 362, 0, 321, 0, 283, 0, 250, 0, 219, 0, 190, 0],
    (3, 4): None,
    (3, 5): [751, 912, 458, 561, 433, 520, 383, 443, 323, 373, 293, 321, 286, 346],
    (3, 6): [185, 200, 217, 235, 237, 274, 248, 289, 250, 287, 243, 282, 238, 266],
    (4, 1): [1060, 1143, 1382, 1899, 1046, 1410, 830, 1119, 675, 785, 557, 759, 465, 652],
    (4, 2): [600, 713, 580, 875, 545, 829, 516, 769, 484, 704, 486, 700, 465, 652],
    (4, 3): [651, 0, 362, 0, 321, 0, 277, 0, 250, 0, 219, 0, 190, 0],
    (4, 4): [326, 0, 333, 0, 320, 0, 298, 0, 270, 0, 241, 0, 190, 0],
    (4, 5): [751, 912, 452, 523, 437, 535, 397, 490, 338, 436, 306, 386, 296, 381],
    (4, 6): [191, 212, 298, 345, 294, 362, 292, 368, 288, 365, 274, 358, 289, 381],
    (5, 1): [1060, 1143, 1470, 2146, 1108, 1602, 882, 1272, 730, 1050, 650, 886, 570, 710],
    (5, 2): None,
    (5, 3): [651, 0, 370, 0, 340, 0, 310, 0, 280, 0, 250, 0, 220, 0],
    (5, 4): [220, 0, 361, 0, 337, 0, 310, 0, 280, 0, 220, 0, 220, 0],
    (5, 5): [751, 912, 730, 800, 670, 760, 610, 710, 550, 650, 490, 600, 430, 540],
    (5, 6): [185, 200, 430, 520, 430, 520, 430, 520, 430, 520, 430, 520, 430, 520],
    (6, 1): None,
    (6, 2): [570, 710, 570, 1172, 570, 1122, 570, 1042, 570, 949, 570, 852, 570, 710],
    (6, 3): [570, 0, 480, 0, 420, 0, 370, 0, 310, 0, 270, 0, 220, 0],
    (6, 4): [330, 0, 448, 0, 402, 0, 220, 0, 313, 0, 220, 0, 220, 0],
    (6, 5): [1100, 1670, 960, 1060, 840, 950, 730, 850, 620, 740, 540, 660, 430, 520],
    (6, 6): [200, 250, 430, 540, 430, 540, 430, 540, 430, 540, 430, 540, 430, 540],
    (7, 1): None,
    (7, 2): None,
    (7, 3): [570, 0, 550, 0, 530, 0, 470, 0, 430, 0, 380, 0, 330, 0],
    (7, 4): [330, 0, 446, 0, 330, 0, 330, 0, 330, 0, 330, 0, 330, 0],
    (7, 5): [1100, 1670, 830, 1380, 800, 1330, 720, 1190, 640, 1070, 570, 950, 500, 830],
    (7, 6): [200, 250, 500, 830, 500, 830, 500, 830, 500, 830, 500, 830, 500, 830],
}
# Tabla 3.4.4.2: factor de la carga equivalente de un muro, por m = 0.5, 0.8 y 1.0.
TABLA_3442 = {"CORTO": [1.3, 1.5, 1.6], "LARGO": [1.8, 1.7, 1.6]}
# Tabla 4.13.3.1 (recubrimiento libre mínimo, mm) por la exposición y el f'c tabulado inmediato inferior;
# las casillas «---» de la norma llevan el primer valor de su renglón, como el motor.
FCS = [200, 250, 300, 400, 500, 600, 700]
REC = {"A1": [25, 25, 20, 20, 20, 15, 15], "A2": [40, 35, 30, 25, 25, 20, 20], "B1": [50, 40, 35, 30, 30, 25, 25],
       "B2": [50, 50, 45, 40, 35, 30, 30], "C": [70, 70, 70, 70, 70, 65, 60]}
# Tabla 13.4.4.1: ξ por la duración de la carga sostenida.
MESES_XI = [(3, 1.0), (6, 1.2), (12, 1.4), (60, 2.0)]

# Los cuatro bordes con el claro largo horizontal (BordeDeTablero del motor).
BORDES = [("ls", "borde largo superior"), ("li", "borde largo inferior"), ("ci", "borde corto izquierdo"), ("cd", "borde corto derecho")]
NOMBRE_BORDE = dict(BORDES)

# ----------------------------------------------------------------------------- utilidades


class HojaLosa(HojaDeCalculo):
    """La hoja de la empresa (libro.py) con un renglón más: el subtítulo de un apartado."""

    def __init__(self, *args, **kw):
        super().__init__(*args, **kw)
        self.s_sub = self.lb.estilos.xf(10, True, borde="abajo")

    def subtitulo(self, texto):
        f = self._avanza(18)
        self.h.poner(f, 2, texto, estilo=self.s_sub)
        for c in (3, 4, 5):
            self.h.poner(f, c, None, estilo=self.s_sub)
        self.h.combinar(f, 2, f, 5)
        return f


class GraficaConHuecos(Grafica):
    """
    Una gráfica de dispersión en la que los #N/A cortan la línea también en Excel (en la vista de CadLink
    ya la cortan). Sin esto, Excel une los puntos de los dos lados de un #N/A y la planta tendría rayas
    que no son bordes. Es la opción «Mostrar #N/A como celda vacía» de Excel (c16r3:dispNaAsBlank).
    """

    EXT = ('<c:extLst><c:ext uri="{56B9EC1D-385E-4148-901F-78D8002777C0}" '
           'xmlns:c16r3="http://schemas.microsoft.com/office/drawing/2017/03/chart">'
           '<c16r3:dataDisplayOptions16><c16r3:dispNaAsBlank val="1"/></c16r3:dataDisplayOptions16></c:ext></c:extLst>')

    def xml(self, numero):
        x = super().xml(numero)
        fin = '<c:dispBlanksAs val="gap"/></c:chart>'
        if fin not in x:
            raise ValueError("libro.py cambió el final de la gráfica")
        return x.replace(fin, '<c:dispBlanksAs val="gap"/>' + self.EXT + "</c:chart>", 1)


def est_max(valor, limite):
    """
    El estado de una revisión de máximo o de resistencia (valor ≤ límite) con la holgura de
    Revision.Cumple del motor: límite + 10⁻⁶·máx(1, |límite|). «valor» y «límite» van en las unidades
    del motor (kg y cm), para que la holgura sea la misma.
    """
    return f'IF({valor}<={limite}+1E-6*MAX(1,ABS({limite})),"CUMPLE","NO CUMPLE")'


def est_min(valor, limite):
    """El estado de una revisión de mínimo (valor ≥ límite), con la holgura del motor."""
    return f'IF({valor}>={limite}-1E-6*MAX(1,ABS({limite})),"CUMPLE","NO CUMPLE")'


def num_txt(x):
    """Un número como texto, sin decimales si es entero: 20 → «20», 12.5 → «12.5»."""
    return f"FIXED({x},IF({x}=INT({x}),0,1),TRUE)"


def num_varilla(celda):
    """El número de la varilla escrito en la celda; «NINGUNA», vacío o texto → 0."""
    return f'IFERROR(VALUE({celda}&""),0)'


# ----------------------------------------------------------------------------- el libro

DESCRIPCION = (
    "Tablero rectangular de losa maciza apoyado en vigas o muros en sus cuatro lados, por metro de ancho: momentos de la tabla "
    "3.4.2.1 (método de coeficientes, casos I y II, siete tipos de tablero) con la carga equivalente de muros de 3.4.4.2 y la "
    "distribución del desequilibrio con los tableros vecinos de 3.4.3.1; flexión de cada lecho con su peralte real (5.2), acero "
    "mínimo y separaciones (6.7.6.1.1 y 6.7.7.2.2), franjas de columna, refuerzo de las esquinas exteriores (6.7.7.3.1), "
    "cortante a d del paño (6.7.4.3.2 y 5.5.3.2.1), recubrimiento (4.13) y espesor mínimo o flecha de la franja central corta "
    "(tabla 6.7.3.1.2 y 13.4; detalle en la hoja FLECHAS). El armado se escribe en el apartado de cada lecho. Sigue al motor de "
    "diseño de CadLink (CadLink.Diseno), que adapta la organización de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia "
    "MIT; ver AGRADECIMIENTOS.md); el método de coeficientes de la tabla 3.4.2.1 se escribió desde cero con la NTC-Concreto 2023.")

lb = Libro("Losa maciza en dos direcciones (NTC-Concreto 2023)")
es = lb.estilos
h = HojaLosa(lb, HOJA, "LOSA MACIZA EN DOS DIRECCIONES, PERIMETRALMENTE APOYADA (NTC-Concreto 2023)", DESCRIPCION, prefijo=P,
             unidades="Unidades: t, m, kg, cm (por metro de ancho)")
h.h.alto(2, 66)
hf = HojaLosa(
    lb, FLE, "FLECHA DEL TABLERO EN LA FRANJA CENTRAL CORTA (NTC-Concreto 2023, 6.7.3.2 y 13.4)",
    "La franja central corta de un metro de ancho, con los momentos de diseño de la hoja LOSA EN DOS DIRECCIONES (los de la tabla "
    "3.4.2.1 ya distribuidos con los vecinos) llevados a servicio con la misma distribución: M = (w de servicio / wu)·Mu. Flecha al "
    "centro Δ = 5a1²/(48·Ec·Ie)·[Mc − 0.1(M1 + M2)], con Mc el positivo corto y M1 y M2 los negativos de los bordes largos; Ie de la "
    "tabla 13.4.3.2 con Mag de 13.4.3.3, promediada con la ec. 13.4.3.5 según los bordes largos continuos; la diferida con "
    "λΔ = ξ/(1 + 50ρ′) y ρ′ = 0 al centro (13.4.4.1); el límite de 13.4.1.1 con el claro corto entre ejes (13.4.1.2). Es un método de "
    "franjas, como el del motor.", prefijo=P, unidades="Unidades: kg, cm, t·m (por metro de ancho)")
hf.h.alto(2, 58)
ht = lb.hoja(TAB, oculta=True)
hp = lb.hoja(PLA, oculta=True)
hr = lb.hoja(REV, oculta=True)
for x in (ht, hp, hr):
    x.color_pestana = "FF7F7F7F"

s_t9 = es.xf(9, True, relleno=RELLENO_APARTADO)
s_e9 = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
s_v9 = es.xf(9, formato="General", borde="fino")
s_x9 = es.xf(9, formato="0.0000")

# ============================================================================= _TABLAS
ht.poner(1, 1, "Tablas de la NTC-Concreto 2023 que usa la hoja LOSA EN DOS DIRECCIONES (no se imprime).", estilo=s_t9)
ht.ancho(1, 46)
ht.ancho(2, 50)
for c in range(3, 17):
    ht.ancho(c, 9)

# --- Tabla 3.4.2.1
F342 = 3
ht.poner(F342, 1, "Tabla 3.4.2.1: coeficientes de momentos flexionantes para tableros rectangulares, franjas centrales (×10⁻⁴·wu·a1²). "
                  "Por cada m, el caso I (losa colada monolíticamente con sus apoyos) y el II (no monolítica). «—»: el renglón no "
                  "existe en ese tipo de tablero (el motor da 0). Los valores, como el motor (CoeficientesDeTablero).", estilo=s_t9)
ht.poner(F342 + 1, 1, "Tipo de tablero", estilo=s_e9)
ht.poner(F342 + 1, 2, "Momento", estilo=s_e9)
for k, m in enumerate(RELACIONES):
    ht.poner(F342 + 1, 3 + 2 * k, f"m = {m:g}, caso I", estilo=s_e9)
    ht.poner(F342 + 1, 4 + 2 * k, f"m = {m:g}, caso II", estilo=s_e9)
ht.alto(F342 + 1, 30)
ht.poner(F342 + 2, 2, "m de la tabla (para interpolar) =", estilo=s_v9)
for k, m in enumerate(RELACIONES):
    ht.poner(F342 + 2, 3 + k, m, estilo=s_v9)
lb.nombre(n("tab_m"), rango(TAB, F342 + 2, 3, F342 + 2, 9))
F342_0 = F342 + 3
for t in range(1, 8):
    for r in range(1, 7):
        f = F342_0 + (t - 1) * 6 + (r - 1)
        ht.poner(f, 1, f"{t}. {TIPOS[t - 1]}", estilo=s_v9)
        ht.poner(f, 2, RENGLONES[r - 1], estilo=s_v9)
        valores = TABLA_3421[(t, r)]
        for j in range(14):
            ht.poner(f, 3 + j, "—" if valores is None else valores[j], estilo=s_v9)
lb.nombre(n("tab342"), rango(TAB, F342_0, 3, F342_0 + 41, 16))

# --- Tabla 3.4.4.2
F3442 = F342_0 + 44
ht.poner(F3442, 1, "Tabla 3.4.4.2: factor para considerar las cargas lineales (muros) como cargas uniformes equivalentes.", estilo=s_t9)
ht.poner(F3442 + 1, 1, "Relación de lados m = a1/a2", estilo=s_e9)
for j, m in enumerate((0.5, 0.8, 1.0)):
    ht.poner(F3442 + 1, 3 + j, m, estilo=s_e9)
for i, (lado, fs) in enumerate(TABLA_3442.items()):
    ht.poner(F3442 + 2 + i, 1, f"Muro paralelo al lado {lado.lower()}", estilo=s_v9)
    ht.poner(F3442 + 2 + i, 2, lado, estilo=s_v9)
    for j, v in enumerate(fs):
        ht.poner(F3442 + 2 + i, 3 + j, v, estilo=s_v9)
lb.nombre(n("tab3442"), rango(TAB, F3442 + 2, 3, F3442 + 3, 5))

# --- Tabla 4.13.3.1
F4131 = F3442 + 6
ht.poner(F4131, 1, "Tabla 4.13.3.1: recubrimiento libre mínimo (mm). Las casillas «---» de la norma llevan el primer valor de su renglón, "
                   "como el motor (ReglasDeLosas.RecubrimientoMinimo).", estilo=s_t9)
ht.poner(F4131 + 1, 1, "Exposición \\ f'c (kg/cm²)", estilo=s_e9)
for j, v in enumerate(FCS):
    ht.poner(F4131 + 1, 3 + j, v, estilo=s_e9)
for i, (k, vals) in enumerate(REC.items()):
    ht.poner(F4131 + 2 + i, 1, k, estilo=s_v9)
    for j, v in enumerate(vals):
        ht.poner(F4131 + 2 + i, 3 + j, v, estilo=s_v9)
lb.nombre(n("tab_rec"), rango(TAB, F4131 + 2, 3, F4131 + 6, 9))
lb.nombre(n("tab_rec_exp"), rango(TAB, F4131 + 2, 1, F4131 + 6, 1))
lb.nombre(n("tab_rec_fc"), rango(TAB, F4131 + 1, 3, F4131 + 1, 9))

# --- Tabla 13.4.4.1
F13441 = F4131 + 9
ht.poner(F13441, 1, "Tabla 13.4.4.1: factor ξ por la duración de la carga sostenida (se interpola; ×2 en concreto Clase 2, 13.4.4.2).",
         estilo=s_t9)
ht.poner(F13441 + 1, 1, "Duración de la carga sostenida (meses)", estilo=s_e9)
ht.poner(F13441 + 2, 1, "ξ", estilo=s_e9)
for j, (t_, xi) in enumerate(MESES_XI):
    ht.poner(F13441 + 1, 3 + j, t_, estilo=s_v9)
    ht.poner(F13441 + 2, 3 + j, xi, estilo=s_v9)
lb.nombre(n("tab_xi_t"), rango(TAB, F13441 + 1, 3, F13441 + 1, 6))
lb.nombre(n("tab_xi"), rango(TAB, F13441 + 2, 3, F13441 + 2, 6))

# ============================================================================= LA HOJA PRINCIPAL
REVS = []   # (cómo se llama en el resumen, nombre de su D/C, si cuenta para la que gobierna), en el orden de la hoja


def revisar(etiqueta, dc, estado, nota, nombre, corto, na=None, dc_en_na=False, gobierna=True):
    """
    Una revisión: en C la D/C y en D el estado. «estado» es la fórmula de CUMPLE / NO CUMPLE (est_max
    o est_min, con la holgura del motor); «na», la condición con la que el motor no hace esa revisión
    (N/A). Con «dc_en_na» la D/C se ve también con N/A (la flecha informativa). «gobierna»: False en la
    que solo revisa los datos (a1 ≤ a2), que cuenta en el estado global pero no es «la que gobierna».
    """
    rel = dc if (na is None or dc_en_na) else f'IF({na},"—",{dc})'
    est = estado if na is None else f'IF({na},"N/A",{estado})'
    nm = h.revision(etiqueta, rel, nota=nota, nombre=nombre, estado=est)
    REVS.append((corto, nm, gobierna))
    return nm


h.resumen([("Tablero =", n("tx_tab")), ("Momentos de diseño =", n("tx_mom")), ("Armado =", n("tx_arm")),
           ("Revisión que gobierna =", n("tx_gob"))])

# ----------------------------------------------------------------------------- 1. geometría
h.apartado("1. GEOMETRÍA DEL TABLERO (en planta, con el claro largo horizontal)")
a1 = h.dato("Claro corto entre ejes de apoyos, a1 =", 5.00, "m", "0.00", "a1",
            nota="El lado corto del tablero: va vertical en la planta, entre los bordes largos")
a2 = h.dato("Claro largo entre ejes de apoyos, a2 =", 6.00, "m", "0.00", "a2", nota="El lado largo: va horizontal, entre los bordes cortos")
# El motor no revisa un tablero con a1 > a2 (lanza una excepción): aquí es una revisión que no cumple.
revisar("Revisión: Claro corto no mayor que el claro largo, a1 ≤ a2", f"IF({a2}>0,{a1}/{a2},99)",
        f'IF({a1}*100<={a2}*100+1E-9,"CUMPLE","NO CUMPLE")', "Capture a1 como el menor: el motor no revisa un tablero con a1 > a2",
        "rv_claros", "claros: a1 ≤ a2", gobierna=False)
b = h.dato("Ancho de los apoyos (vigas o muros), b =", 25, "cm", "0.0", "b", nota="Para los claros libres, a − b")
hh = h.dato("Espesor de la losa, h =", 13, "cm", "0.0", "h")
mono = h.dato("¿Losa colada monolíticamente con sus apoyos? =", "SI", nombre="mono", opciones=["SI", "NO"],
              nota="SI: caso I de la tabla 3.4.2.1 · NO: caso II (nota [3] de la tabla)")
BORDE = {}
EJEMPLO_BORDES = {"ls": "CONTINUO", "li": "DISCONTINUO", "ci": "DISCONTINUO", "cd": "CONTINUO"}
for k, nombre in BORDES:
    BORDE[k] = h.dato(f"{nombre[0].upper() + nombre[1:]} =", EJEMPLO_BORDES[k], nombre=k, opciones=["CONTINUO", "DISCONTINUO"],
                      nota=("CONTINUO: sigue otro tablero · DISCONTINUO: borde de la losa o sin continuidad con el tablero de al lado"
                            if k == "ls" else None))
l1 = h.resultado("Claro libre corto, a1 − b =", f"{a1}-{b}/100", "m", "0.000", "l1", nota="Entre paños de los apoyos")
l2 = h.resultado("Claro libre largo, a2 − b =", f"{a2}-{b}/100", "m", "0.000", "l2")
a1c = h.resultado("Claro corto de cálculo, a1 =", f'IF({mono}="SI",{l1},MIN({a1},{l1}+2*{hh}/100))', "m", "0.000", "a1c",
                  nota="Pie de la tabla 3.4.2.1: caso I, el claro libre; caso II, entre ejes sin exceder el libre más 2h")
a2c = h.resultado("Claro largo de cálculo, a2 =", f'IF({mono}="SI",{l2},MIN({a2},{l2}+2*{hh}/100))', "m", "0.000", "a2c")
mm = h.resultado("Relación de lados, m = a1/a2 =", f"IF({a2c}>0,{a1c}/{a2c},0)", None, "0.000", "m", nota="3.4.2.1, con los claros de cálculo",
                 destacado=True)


def es_disc(k):
    return f'{BORDE[k]}="DISCONTINUO"'


def es_cont(k):
    return f'{BORDE[k]}<>"DISCONTINUO"'


# ----------------------------------------------------------------------------- 2. planta (gráfica)
# La planta va en su propia página al imprimir (salto antes de su apartado): así no se parte la gráfica.
F_PLANTA = h.apartado("2. PLANTA DEL TABLERO")
h.h.saltos.append(F_PLANTA - 1)
h.nota("El tablero entre ejes con el claro largo horizontal, como lo ve el motor: los bordes continuos (con tablero vecino) y los "
       "discontinuos, el límite de las franjas de columna de ancho a1/4 junto a cada borde (6.7.4.1.4) y, si las hay, las zonas de "
       "refuerzo de las esquinas exteriores restringidas, de a2/5 por lado desde la esquina (6.7.7.3.1.2). Coordenadas en m desde el "
       "centro del tablero; los ejes de los apoyos se prolongan para que la planta quede a escala.")
F_GRAF = h.fila
h.espacio(27)
F_GRAF_FIN = h.fila - 1
h.espacio(1)

# ----------------------------------------------------------------------------- 3. materiales
h.apartado("3. MATERIALES Y RECUBRIMIENTO")
fc = h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc", nota="Tabla 2.2.6.3: mínimo 250 kg/cm² en concreto estructural")
clase = h.dato("Clase del concreto =", "CLASE 1", nombre="clase", opciones=["CLASE 1", "CLASE 2"],
               nota="2.2: la Clase 2 solo en estructuras menores (2.2.3.1)")
agr = h.dato("Agregado grueso =", "CALIZO", nombre="agr", opciones=["CALIZO", "BASÁLTICO"], nota="Cambia Ec y ff (tabla 2.2.1 y 2.2.7.3)")
fy = h.dato("Acero, fy =", 4200, "kg/cm²", "#,##0", "fy", nota="Grado 42")
gc = h.dato("Peso volumétrico del concreto, γc =", 2400, "kg/m³", "#,##0", "gc", nota="Para el peso propio de la losa")
r = h.dato("Recubrimiento libre del refuerzo, r =", 2.0, "cm", "0.00", "r", nota="Del paño del concreto al de la varilla más cercana (4.13)")
expo = h.dato("Clasificación de exposición =", "A1", nombre="exp", opciones=["NINGUNA", "A1", "A2", "B1", "B2", "C"],
              nota="Tabla 4.4.1: A1 interior de edificios. NINGUNA: solo 4.13.2.2 b), sin la tabla 4.13.3.1")
fpc = h.resultado("Esfuerzo del bloque de compresión, f''c = 0.85f'c =", f"0.85*{fc}", "kg/cm²", "0.0", "fpc", nota="3.6.1 e)")
b1 = h.resultado("Factor β1 =", f"IF({fc}<=300,0.85,MAX(0.65,1.05-{fc}/1400))", None, "0.000", "b1", nota="Ec. 3.6.1")
Ec = h.resultado("Módulo de elasticidad, Ec =",
                 f'IF({clase}="CLASE 2",8000*SQRT({fc}),IF({fc}>400,8500*SQRT({fc})+IF({agr}="CALIZO",110000,50000),'
                 f'IF({agr}="CALIZO",14000,11000)*SQRT({fc})))', "kg/cm²", "#,##0", "Ec",
                 nota="Tabla 2.2.1: Clase 1A 14 000√f'c (caliza) u 11 000√f'c (basalto); 1B 8 500√f'c + 110 000 o + 50 000; Clase 2 8 000√f'c")
ff = h.resultado("Módulo de rotura nominal, ff =",
                 f'IF({clase}="CLASE 2",0.9*1.4*SQRT({fc}),0.7*IF({fc}>400,IF({agr}="CALIZO",2.7,2.54),2)*SQRT({fc}))', "kg/cm²", "0.00", "ff",
                 nota="2.2.7.3: 0.7 del medio de la tabla 2.2.1 (2√f'c en 1A) y 0.9·1.4√f'c en Clase 2")
Es = h.resultado("Módulo de elasticidad del acero, Es =", "2000000", "kg/cm²", "#,##0", "Es", nota="2.4.2.2.2")
ety = h.resultado("Deformación de fluencia, εty =", f"IF(ABS({fy}-4200)<1,0.002,{fy}/{Es})", None, "0.0000", "ety",
                  nota="3.8.2.4: 0.002 en Grado 42; fy/Es en los demás")
nm = h.resultado("Relación modular, n = Es/Ec =", f"{Es}/{Ec}", None, "0.00", "nm")

# ----------------------------------------------------------------------------- 4. cargas
h.apartado("4. CARGAS (sin factorizar, por metro cuadrado de losa)")
cma = h.dato("Carga muerta adicional (sin el peso de la losa) =", 150, "kg/m²", "#,##0", "cma",
             nota="De su análisis de cargas: piso, mortero, instalaciones, plafón y lo que pide la NTC-Criterios")
wm = h.dato("Carga viva máxima, Wm =", 190, "kg/m²", "#,##0", "wm", nota="NTC-Criterios, tabla 6.1.2.2: resistencia y flecha inmediata")
w = h.dato("Carga viva media, W =", 80, "kg/m²", "#,##0", "w", nota="NTC-Criterios, tabla 6.1.2.2: la que actúa en forma sostenida (flecha diferida)")
fcm = h.dato("Factor de carga de la carga muerta, FCM =", 1.3, None, "0.00", "fcm", nota="NTC-Criterios: 1.3 en el grupo B (1.5 en el A)")
fcv = h.dato("Factor de carga de la carga viva, FCV =", 1.5, None, "0.00", "fcv", nota="NTC-Criterios: 1.5 en el grupo B (1.7 en el A)")
pp = h.resultado("Peso propio de la losa, γc·h =", f"{gc}*{hh}/100", "kg/m²", "#,##0.0", "pp")
h.subtitulo("Muros apoyados en el tablero (3.4.4.2; peso 0 = no hay)")
MUROS = []
mclamp = f"MIN(1,MAX(0.5,{mm}))"
for i in (1, 2, 3):
    p_ = h.dato(f"Muro {i}: peso total del muro, W{i} =", 0, "t", "0.000", f"mur{i}_p",
                nota="Longitud × altura × espesor × peso volumétrico (con sus aplanados)" if i == 1 else None)
    lado = h.dato(f"Muro {i}: paralelo al lado =", "CORTO", nombre=f"mur{i}_lado", opciones=["CORTO", "LARGO"],
                  nota="Tabla 3.4.4.2: al lado corto (a1) o al largo (a2)" if i == 1 else None)
    fila_t = f'IF({lado}="CORTO",1,2)'
    f05, f08, f10 = (f"INDEX({n('tab3442')},{fila_t},{j})" for j in (1, 2, 3))
    fac_m = h.resultado(f"Muro {i}: factor de la tabla 3.4.4.2 =",
                        f"IF({mclamp}<=0.8,{f05}+({f08}-{f05})*({mclamp}-0.5)/0.3,{f08}+({f10}-{f08})*({mclamp}-0.8)/0.2)", None, "0.000",
                        f"mur{i}_f", nota="Interpolado entre m = 0.5, 0.8 y 1.0; fuera de ahí, el del extremo (3.4.4.3)" if i == 1 else None)
    q_ = h.resultado(f"Muro {i}: carga uniforme equivalente, W{i}·factor/(a1·a2) =",
                     f"IF({p_}>0,{p_}*1000/({a1c}*{a2c})*{fac_m},0)", "kg/m²", "#,##0.0", f"mur{i}_q",
                     nota="3.4.4.2: el peso del muro entre el área del tablero (claros de cálculo) por el factor" if i == 1 else None)
    MUROS.append((p_, q_))
hay_muros = "OR(" + ",".join(f"{p_}>0" for p_, _ in MUROS) + ")"
cmur = h.resultado("Carga equivalente de los muros =", "+".join(q_ for _, q_ in MUROS), "kg/m²", "#,##0.0", "cmur")
cm = h.resultado("Carga muerta total, CM = peso propio + adicional + muros =", f"{pp}+{cma}+{cmur}", "kg/m²", "#,##0.0", "cm")
wu = h.resultado("Carga última, wu = FCM·CM + FCV·Wm =", f"{fcm}*{cm}+{fcv}*{wm}", "kg/m²", "#,##0.0", "wu", destacado=True,
                 nota="NTC-Criterios: combinación de cargas permanentes y variables")

# ----------------------------------------------------------------------------- 5. coeficientes
h.apartado("5. MOMENTOS POR EL MÉTODO DE COEFICIENTES (tabla 3.4.2.1, franjas centrales)")
vm = h.resultado("Relación carga viva / carga muerta, Wm/CM =", f"IF({cm}>0,{wm}/{cm},0)", None, "0.000", "vm",
                 nota="CM con el peso propio y la carga equivalente de los muros, como el motor")
lim_vm = f'IF({mono}="SI",2.5,1.5)'
revisar("Revisión: Relación carga viva / carga muerta para usar la tabla 3.4.2.1", f"{vm}/{lim_vm}", est_max(vm, lim_vm),
        "3.4.2.1 d): no mayor de 2.5 en losas monolíticas con sus apoyos, ni de 1.5 en las demás", "rv_vm",
        "relación carga viva / carga muerta (3.4.2.1 d)")
pesos = "+".join(f"IF({p_}>0,{p_},0)" for p_, _ in MUROS)
lin = h.resultado("Carga lineal de los muros (sin el factor), ΣW/(a1·a2) =", f"IF({a1c}*{a2c}>0,({pesos})*1000/({a1c}*{a2c}),0)", "kg/m²",
                  "#,##0.0", "mur_lin")
mrel = h.resultado("Carga de los muros entre la carga total, ΣW/(a1·a2) / (pp + adicional + ΣW/(a1·a2) + Wm) =",
                   f"IF({pp}+{cma}+{lin}+{wm}>0,{lin}/({pp}+{cma}+{lin}+{wm}),0)", None, "0.000", "mur_rel")
revisar("Revisión: Carga de los muros entre la carga total, para la carga equivalente", f"{mrel}/0.5", est_max(mrel, "0.5"),
        "3.4.4.3: los factores de la tabla 3.4.4.2 valen con carga lineal / carga total ≤ 0.5 (N/A: sin muros)", "rv_muros",
        "carga de muros (3.4.4.3)", na=f"NOT({hay_muros})")
nl = h.resultado("Bordes largos discontinuos =", f"IF({es_disc('ls')},1,0)+IF({es_disc('li')},1,0)", None, "0", "nl")
nc = h.resultado("Bordes cortos discontinuos =", f"IF({es_disc('ci')},1,0)+IF({es_disc('cd')},1,0)", None, "0", "nc")
# CoeficientesDeTablero.Clasificar: (largos, cortos) → tipo. Con dos bordes opuestos discontinuos, el
# tablero extremo que deja continuo uno solo de los dos bordes continuos (del lado seguro).
tipo = h.resultado("Número del tipo de tablero (1 a 7) =", f"CHOOSE(3*{nl}+{nc}+1,1,2,5,3,4,5,6,6,7)", None, "0", "tipo",
                   nota="1 interior · 2 y 3 de borde · 4 de esquina · 5 y 6 extremos · 7 aislado (los renglones de la tabla 3.4.2.1)")
tipo_tx = h.resultado("Tipo de tablero =", "CHOOSE(" + tipo + "," + ",".join(f'"{t}"' for t in TIPOS) + ")", nombre="tipo_tx", texto=True,
                      destacado=True, nota="Tabla 3.4.2.1, por cuántos y cuáles bordes son discontinuos")
aprox = h.resultado("¿Dos bordes opuestos discontinuos? =",
                    f'IF(OR(AND({nl}=0,{nc}=2),AND({nl}=2,{nc}=0)),"SI: la tabla 3.4.2.1 no trae este tablero; se usa el «"&{tipo_tx}&'
                    f'"» (del lado seguro) con su negativo en los dos bordes continuos","NO")', nombre="aprox", texto=True,
                    nota="Criterio del motor: el tablero extremo que deja continuo uno solo de los dos bordes continuos")
caso = h.resultado("Caso de la tabla 3.4.2.1 =", f'IF({mono}="SI","I","II")', nombre="caso", texto=True,
                   nota="Notas [2] y [3]: I, losa colada monolíticamente con sus apoyos; II, no monolítica")
h.resultado("Aviso de la relación de lados =",
            f'IF({mm}<0.5,"m = "&FIXED({mm},3,TRUE)&" < 0.5 (relación de lados mayor que 2): el comentario de 6.7.3 recomienda diseñar '
            f'como losa en una dirección (6.6).","—")', nombre="av_m", texto=True)
mtab = h.resultado("m para la tabla (entre 0 y 1) =", f"MIN(1,MAX(0,{mm}))", None, "0.000", "mtab")
kk = h.resultado("Columna de la tabla para m inferior (1 a 6) =", f"MIN(6,MATCH({mtab},{n('tab_m')},1))", None, "0", "k",
                 nota="m = 0, 0.5, 0.6 … 1.0 (hoja _TABLAS)")
m0 = h.resultado("m inferior de la tabla =", f"INDEX({n('tab_m')},{kk})", None, "0.0", "m0")
m1 = h.resultado("m superior de la tabla =", f"INDEX({n('tab_m')},{kk}+1)", None, "0.0", "m1", nota="3.4.2.1 d): se interpola linealmente")
COEF = {}
CLAVES_COEF = ["ncc", "ncl", "ndc", "ndl", "pc", "pl"]
col0 = f'(2*({kk}-1)+IF({mono}="SI",1,2))'
for ri, (clave, nombre) in enumerate(zip(CLAVES_COEF, RENGLONES), start=1):
    fila_t = f"(({tipo}-1)*6+{ri})"
    v0 = f"N(INDEX({n('tab342')},{fila_t},{col0}))"
    v1 = f"N(INDEX({n('tab342')},{fila_t},{col0}+2))"
    COEF[clave] = h.resultado(f"Coeficiente: {nombre[0].lower() + nombre[1:]} =", f"{v0}+({v1}-{v0})*({mtab}-{m0})/({m1}-{m0})", None, "0.000",
                              f"coef_{clave}", nota="Tabla 3.4.2.1 interpolada (0: no hay ese renglón en este tablero, o es 0 en el caso II)"
                              if ri == 1 else None)
fac = h.resultado("Factor 10⁻⁴·wu·a1² (con a1 de cálculo en m) =", f"1E-4*{wu}*{a1c}^2", "kg·m/m", "0.0000", "fac",
                  nota="Pie de la tabla 3.4.2.1: el coeficiente por este factor da el momento por metro de ancho")
MT = {}
MT["ic"] = h.resultado("Momento de la tabla, positivo en la dirección corta =", f"{COEF['pc']}*{fac}/1000", "t·m/m", "0.000", "mt_ic")
MT["il"] = h.resultado("Momento de la tabla, positivo en la dirección larga =", f"{COEF['pl']}*{fac}/1000", "t·m/m", "0.000", "mt_il")
for k, nombre in BORDES:
    # El negativo de un borde largo es un momento en la dirección corta (renglones «claro corto») y el de
    # un borde corto, en la larga; continuo o discontinuo según el borde (RenglonDelBorde).
    cont, disc = (COEF["ncc"], COEF["ndc"]) if k in ("ls", "li") else (COEF["ncl"], COEF["ndl"])
    MT[k] = h.resultado(f"Momento de la tabla, negativo en el {nombre} =", f"IF({es_cont(k)},{cont},{disc})*{fac}/1000", "t·m/m", "0.000",
                        f"mt_{k}", nota="Renglón del borde continuo o del discontinuo, según el borde" if k == "ls" else None)

# ----------------------------------------------------------------------------- 6. tableros vecinos
h.apartado("6. TABLEROS VECINOS: DIFERENCIA DE NEGATIVOS Y DESEQUILIBRIO (3.4.2.1 c y 3.4.3.1)")
h.nota("En cada borde continuo se puede dar el tablero vecino: su negativo en ese borde según su propio cálculo, su peralte efectivo y "
       "su claro corto de cálculo (0 en cualquiera = no se da). Se revisa que los dos negativos no difieran más de 50 % del menor "
       "(3.4.2.1 c) y se distribuye el desequilibrio: dos tercios si los tableros son monolíticos con sus apoyos y todo si no, en "
       "proporción a la rigidez d³/a1 de cada tablero (3.4.3.1). El borde común se diseña con el mayor de los dos negativos ya "
       "distribuidos, como el motor.")
dk = h.resultado("Peralte de este tablero para la rigidez, d = h − r − 0.635 =", f"{hh}-{r}-0.635", "cm", "0.000", "dk",
                 nota="Con varilla #4, como el motor")
kp = h.resultado("Rigidez de este tablero, d³/a1 =", f"IF({a1c}>0,{dk}^3/({a1c}*100),0)", "cm²", "0.000", "kp",
                 nota="3.4.3.1 con a1 de cálculo (el texto extraído de la norma dice d/a1; es d³/a1, como en la edición 2004)")
fdist = h.resultado("Fracción del desequilibrio que se distribuye =", f'IF({mono}="SI",2/3,1)', None, "0.000", "fdist",
                    nota="3.4.3.1: dos tercios con tableros monolíticos con sus apoyos; la totalidad si no lo son")
HAY_VEC = {}
MP, MV = {}, {}
for k, nombre in BORDES:
    h.subtitulo(f"Tablero vecino en el {nombre}")
    vmk = h.dato("Negativo del tablero vecino en el borde común, Mv =", 0, "t·m/m", "0.000", f"v{k}_m",
                 nota="El de su propio cálculo; 0 = no se da" if k == "ls" else None)
    vdk = h.dato("Peralte efectivo del tablero vecino, dv =", 0, "cm", "0.00", f"v{k}_d")
    vak = h.dato("Claro corto de cálculo del tablero vecino, a1v =", 0, "m", "0.000", f"v{k}_a1",
                 nota="El de su tabla 3.4.2.1 (el libre en el caso I)" if k == "ls" else None)
    hay = f'AND({es_cont(k)},{vmk}>0,{vdk}>0,{vak}>0)'
    HAY_VEC[k] = hay
    mt = MT[k]
    revisar(f"Revisión: Diferencia de negativos con el tablero vecino, {nombre}",
            f"IF(MIN({mt},{vmk})>0,ABS({mt}-{vmk})/(0.5*MIN({mt},{vmk})),99)",
            est_max(f"ABS({mt}-{vmk})*100000", f"0.5*MIN({mt},{vmk})*100000"),
            "3.4.2.1 c): no más de 50 % del menor (N/A: borde discontinuo o sin vecino)", f"rv_vec_{k}",
            f"diferencia de negativos con el vecino, {nombre} (3.4.2.1 c)", na=f"NOT({hay})")
    kv = h.resultado("Rigidez del tablero vecino, dv³/a1v =", f"IF({hay},{vdk}^3/({vak}*100),0)", "cm²", "0.000", f"kv_{k}")
    MP[k] = h.resultado("Negativo de este tablero tras distribuir, M − f·(M − Mv)·k/(k + kv) =",
                        f"IF({hay},{mt}-{fdist}*({mt}-{vmk})*{kp}/({kp}+{kv}),{mt})", "t·m/m", "0.000", f"mp_{k}", nota="3.4.3.1")
    MV[k] = h.resultado("Negativo del vecino tras distribuir, Mv + f·(M − Mv)·kv/(k + kv) =",
                        f"IF({hay},{vmk}+{fdist}*({mt}-{vmk})*{kv}/({kp}+{kv}),0)", "t·m/m", "0.000", f"mv_{k}",
                        nota="El borde común se diseña con el mayor de los dos")

# ----------------------------------------------------------------------------- 7. momentos de diseño
h.apartado("7. MOMENTOS DE DISEÑO (franja central, por metro de ancho)")
MU = {}
MU["ic"] = h.resultado("Positivo en la dirección corta, Mu =", MT["ic"], "t·m/m", "0.000", "mu_ic", destacado=True,
                       nota="Lecho inferior, varillas paralelas al claro corto")
MU["il"] = h.resultado("Positivo en la dirección larga, Mu =", MT["il"], "t·m/m", "0.000", "mu_il", destacado=True,
                       nota="Lecho inferior, varillas paralelas al claro largo")
for k, nombre in BORDES:
    MU[k] = h.resultado(f"Negativo en el {nombre}, Mu =", f"IF({HAY_VEC[k]},MAX({MP[k]},{MV[k]}),{MT[k]})", "t·m/m", "0.000", f"mu_{k}",
                        destacado=True, nota=("Lecho superior; con vecino, el mayor de los dos negativos distribuidos (3.4.3.1)"
                                              if k == "ls" else None))
h.subtitulo("Franjas de columna (informativas)")
FCOL = {}
for k, nombre in [("ic", "positivo corto"), ("il", "positivo largo")] + BORDES:
    FCOL[k] = h.resultado(f"Franja de columna, {('negativo en el ' + nombre) if k in NOMBRE_BORDE else nombre}, 0.60·Mu =", f"0.6*{MU[k]}",
                          "t·m/m", "0.000", f"fcol_{k}",
                          nota=("Nota [1] de la tabla 3.4.2.1: franjas de borde de ancho a1/4 (6.7.4.1.4); se revisa con la malla de la "
                                "franja central en todo el ancho, del lado seguro, como el motor") if k == "ic" else None)
h.resultado("Ancho de las franjas de columna, a1/4 =", f"{a1}/4", "m", "0.00", "afcol", nota="6.7.4.1.4, con el claro corto entre ejes")

# ----------------------------------------------------------------------------- 8. recubrimiento
# Las mallas de flexión (sección 9) dan los diámetros; la de mayor diámetro manda (4.13.2.2 b).
SECC = [("ic", "Positivo en la dirección corta (lecho inferior, por fuera)", "positivo corto (lecho inferior)"),
        ("il", "Positivo en la dirección larga (lecho inferior, por dentro del corto)", "positivo largo (lecho inferior)"),
        ("ls", "Negativo en el borde largo superior (lecho superior, por fuera)", "negativo en el borde largo superior"),
        ("li", "Negativo en el borde largo inferior (lecho superior, por fuera)", "negativo en el borde largo inferior"),
        ("ci", "Negativo en el borde corto izquierdo (lecho superior, por dentro del de los largos)", "negativo en el borde corto izquierdo"),
        ("cd", "Negativo en el borde corto derecho (lecho superior, por dentro del de los largos)", "negativo en el borde corto derecho")]
h.apartado("8. RECUBRIMIENTO")
dbmax = h.resultado("Varilla mayor de las mallas de flexión, db =", "MAX(" + ",".join(n(f"db_{k}") for k, _, _ in SECC) + ")", "cm", "0.000",
                    "dbmax", nota="De las seis mallas de los lechos (las de esquina no cuentan, como en el motor)")
fila_exp = f"MATCH({expo},{n('tab_rec_exp')},0)"
col_fc = f"IFERROR(MATCH({fc},{n('tab_rec_fc')},1),1)"
rmin = h.resultado("Recubrimiento libre mínimo = máx(db; 1.5 cm; 0.75·tabla 4.13.3.1) =",
                   f'IF({expo}="NINGUNA",MAX({dbmax},1.5),MAX(MAX({dbmax},1.5),0.75*INDEX({n("tab_rec")},{fila_exp},{col_fc})/10))', "cm", "0.000",
                   "rmin", nota="4.13.2.2 b) y 4.13.3.2 (columna del f'c tabulado inmediato inferior; con NINGUNA, solo 4.13.2.2 b)")
revisar("Revisión: Recubrimiento libre r ≥ mínimo", f"IF({r}>0,{rmin}/{r},99)", est_min(r, rmin), "4.13.2.2 b) y 4.13.3.2", "rv_rec",
        "recubrimiento libre (4.13)")

# ----------------------------------------------------------------------------- 9. flexión
h.apartado("9. FLEXIÓN DE LA FRANJA CENTRAL (5.2), LECHO POR LECHO")
h.nota("El refuerzo del claro corto va por fuera (abajo en el lecho inferior; arriba, en los bordes largos) y el del largo por dentro, "
       "un diámetro más adentro; el lecho superior de los bordes cortos va por dentro del de los bordes largos. MR por "
       "compatibilidad de deformaciones (3.6) con el FR de la tabla 3.8.2.2 según εt; las losas se diseñan controladas por tensión "
       "(6.7.3.3.1). Varilla NINGUNA o separación 0 en un borde: no lleva lecho superior.")
asmin = h.resultado("Acero mínimo, As mín = 0.0018·b·h =", f"0.0018*100*{hh}", "cm²/m", "0.00", "asmin",
                    nota="6.7.6.1.1, que cubre también el de contracción y temperatura (13.8.2.1.1)")
smax = h.resultado("Separación máxima en las secciones críticas, menor(2h; 45 cm) =", f"MIN(2*{hh},45)", "cm", "0.0", "smax",
                   nota="6.7.7.2.2: las secciones de momento máximo son críticas")
EJEMPLO_ARMADO = {"ic": (3, 20), "il": (3, 20), "ls": (3, 15), "li": (3, 20), "ci": (3, 20), "cd": (3, 15), "es": (3, 20), "ei": ("NINGUNA", 20)}
VAR, SEP, DB, AS, D, MR, NUM = {}, {}, {}, {}, {}, {}, {}
A_BLOQUE = f"({fpc}*100*{b1})"


def flexion(clave, as_, d, nota_mr=None):
    """
    Los renglones de la resistencia de un metro de losa con una capa de acero As a d (Flexion.Resistencia):
    el eje neutro c con el acero en fluencia, o de la cuadrática f''c·b·β1·c² + 0.003·Es·As·c − 0.003·Es·As·d = 0
    si no fluye; εt = 0.003(d − c)/c; el FR de la tabla 3.8.2.2 y MR = FR·f''c·b·a(d − a/2), a = β1·c.
    """
    cy = f"({as_}*{fy}/{A_BLOQUE})"
    bq = f"(0.003*{Es}*{as_})"
    cq = f"((-{bq}+SQRT({bq}^2+4*{A_BLOQUE}*{bq}*{d}))/(2*{A_BLOQUE}))"
    c = h.resultado("Profundidad del eje neutro, c =", f"IF({as_}>0,IF(0.003*({d}-{cy})/{cy}>={fy}/{Es},{cy},{cq}),0)", "cm", "0.000",
                    f"c_{clave}", nota="3.6.1: εcu = 0.003, bloque f''c hasta a = β1·c; acero en fluencia o, si no fluye, la cuadrática")
    et = h.resultado("Deformación neta del acero en tensión, εt = 0.003(d − c)/c =", f"IF({as_}>0,0.003*({d}-{c})/{c},0)", None, "0.00000",
                     f"et_{clave}")
    fr = h.resultado("Factor de resistencia, FR =",
                     f"IF({as_}>0,IF({et}>={ety}+0.003,0.9,IF({et}<={ety},0.65,0.65+0.25*({et}-{ety})/0.003)),0.9)", None, "0.000",
                     f"fr_{clave}", nota="Tabla 3.8.2.2: 0.9 con εt ≥ εty + 0.003; 0.65 con εt ≤ εty; lineal entre los dos")
    mr = h.resultado("Momento resistente, MR = FR·f''c·b·a·(d − a/2) =", f"IF({as_}>0,{fr}*{A_BLOQUE}*{c}*({d}-{b1}*{c}/2)/100000,0)", "t·m/m",
                     "0.000", f"mr_{clave}", destacado=True, nota=nota_mr or "5.2 (ec. 5.2.2.1.1.1) con el FR de la tabla 3.8.2.2")
    return c, et, fr, mr


def as_requerido(mu, d):
    """As para Mu con FR = 0.9 (ec. 5.2.2.1.1.1.a despejada), no menor que el mínimo; «NO CABE» si no alcanza la sección."""
    k_ = f"(2*{mu}*100000/(0.9*100*{d}^2*{fpc}))"
    return f'IF({mu}<=0,{asmin},IF({k_}<1,MAX({asmin},(1-SQRT(1-{k_}))*100*{d}*{fpc}/{fy}),"NO CABE"))'


def malla(clave, etiqueta, opciones):
    """La varilla y la separación de una malla (datos) y su diámetro y acero por metro."""
    v, s = EJEMPLO_ARMADO[clave]
    VAR[clave] = h.dato(f"{etiqueta}: varilla, # =", v, None, "0", f"var_{clave}", opciones=opciones,
                        nota="Varillas de 1/8\" en 1/8\": #3 = 3/8\"" if clave == "ic" else
                        ("NINGUNA = no lleva" if clave == "ls" else None))
    SEP[clave] = h.dato(f"{etiqueta}: separación, s =", s, "cm", "0.0", f"s_{clave}")
    NUM[clave] = num_varilla(VAR[clave])
    DB[clave] = h.resultado("Diámetro de la varilla, db = #/8·2.54 =", f"{NUM[clave]}/8*2.54", "cm", "0.000", f"db_{clave}")
    AS[clave] = h.resultado("Acero colocado, As = (π·db²/4)·100/s =",
                            f"IF(AND({DB[clave]}>0,{SEP[clave]}>0),PI()*{DB[clave]}*{DB[clave]}/4*100/{SEP[clave]},0)", "cm²/m", "0.000",
                            f"as_{clave}", nota="Por metro de ancho; separación 0 = sin acero" if clave == "ic" else None)


OPC_INF = ["3", "4", "5", "6", "8"]
OPC_SUP = ["NINGUNA", "3", "4", "5", "6", "8"]
DBX = None
for clave, titulo, donde in SECC:
    h.subtitulo(f"9.{[s[0] for s in SECC].index(clave) + 1} {titulo}")
    mu = MU[clave]
    if clave in NOMBRE_BORDE:
        h.resultado("Este borde es =", f'IF({es_disc(clave)},"DISCONTINUO: renglón «negativo en bordes discontinuos» de la tabla 3.4.2.1",'
                                       f'"CONTINUO: renglón «negativo en bordes interiores» de la tabla 3.4.2.1")', texto=True)
    h.resultado("Momento último de diseño, Mu =", mu, "t·m/m", "0.000", None)
    malla(clave, "Lecho inferior" if clave in ("ic", "il") else "Lecho superior", OPC_INF if clave in ("ic", "il") else OPC_SUP)
    as_, db_ = AS[clave], DB[clave]
    if clave == "ic":
        d = f"{hh}-{r}-{db_}/2"
        nota_d = "Por fuera: d = h − r − db/2"
    elif clave == "il":
        d = f"{hh}-{r}-{DB['ic']}-{db_}/2"
        nota_d = "Por dentro del lecho corto: d = h − r − db,corto − db/2"
    elif clave in ("ls", "li"):
        d = f"{hh}-{r}-{db_}/2"
        nota_d = "Por fuera (varillas en la dirección corta): d = h − r − db/2; la malla superior usa su propio d"
    else:
        if DBX is None:
            DBX = h.resultado("Varilla superior mayor de los bordes largos, que cruza por fuera, db,x =", f"MAX({DB['ls']},{DB['li']})", "cm",
                              "0.000", "dbx", nota="0 si los bordes largos no llevan lecho superior")
        d = f"{hh}-{r}-{DBX}-{db_}/2"
        nota_d = "Por dentro del de los bordes largos: d = h − r − db,x − db/2"
    D[clave] = h.resultado("Peralte efectivo de este lecho, d =", d, "cm", "0.000", f"d_{clave}", nota=nota_d)
    c, et, fr, mr = flexion(clave, as_, D[clave])
    MR[clave] = mr
    inferior = clave in ("ic", "il")
    # Sin malla en un borde: si no hay momento, el motor no lo revisa; si lo hay, «falta el lecho superior».
    sin_malla = f"{as_}<=0"
    na_flex = None if inferior else f"AND({sin_malla},{mu}<=0)"
    revisar(f"Revisión: Flexión, {donde}: Mu ≤ MR", f"IF({as_}>0,{mu}/{mr},IF({mu}>0,99,0))", est_max(f"{mu}*100000", f"{mr}*100000"),
            "5.2 (99: hay momento y no hay acero)", f"rv_flex_{clave}", f"flexión, {donde}", na=na_flex)
    revisar(f"Revisión: Acero mínimo, {donde}: As ≥ 0.0018·b·h", f"IF({as_}>0,{asmin}/{as_},99)", est_min(as_, asmin),
            "6.6.6.1.1 y 6.7.6.1.1" + ("" if inferior else " (N/A: sin lecho superior)"), f"rv_amin_{clave}", f"acero mínimo, {donde}",
            na=None if inferior else sin_malla)
    revisar(f"Revisión: Separación, {donde}: s ≤ menor(2h; 45 cm)", f"IF({smax}>0,{SEP[clave]}/{smax},99)", est_max(SEP[clave], smax),
            "6.7.7.2.2" + (" (N/A: sin acero)" if inferior else " (N/A: sin lecho superior)"), f"rv_sep_{clave}", f"separación, {donde}",
            na=sin_malla)
    revisar(f"Revisión: Sección controlada por tensión, {donde}: εt ≥ εty + 0.003", f"IF({et}>0,({ety}+0.003)/{et},99)",
            est_min(et, f"({ety}+0.003)"), "6.7.3.3.1 y tabla 3.8.2.2 (N/A: sin acero o sin momento)", f"rv_et_{clave}",
            f"sección controlada por tensión, {donde}", na=f"OR({sin_malla},{mu}<=0)")
    h.resultado("Acero requerido (ayuda), As req =", as_requerido(mu, D[clave]), "cm²/m", "0.00", f"asreq_{clave}",
                nota="Para Mu con FR = 0.9 (ec. 5.2.2.1.1.1.a despejada) y con el d de esta varilla, no menor que As mín")

# ----------------------------------------------------------------------------- 10. esquinas
h.apartado("10. ESQUINAS EXTERIORES (6.7.7.3.1)")
esqr = h.dato("¿Las esquinas están restringidas (muros de borde o una viga de borde con αf > 1.0)? =", "SI", nombre="esqr", opciones=["SI", "NO"],
              nota="6.7.7.3.1: si no, las esquinas se pueden levantar y no piden este refuerzo")
pares = [("ls", "ci"), ("ls", "cd"), ("li", "ci"), ("li", "cd")]
nesq = h.resultado("Esquinas exteriores restringidas (dos bordes adyacentes discontinuos) =",
                   f'IF({esqr}="SI",' + "+".join(f"IF(AND({es_disc(a_)},{es_disc(c_)}),1,0)" for a_, c_ in pares) + ",0)", None, "0", "nesq")
na_esq = f"{nesq}=0"
mesq = h.resultado("Momento de esquina, Mu = el positivo máximo del tablero =", f"IF({nesq}>0,MAX({MU['ic']},{MU['il']}),0)", "t·m/m", "0.000",
                   "mesq", destacado=True, nota="6.7.7.3.1: arriba y abajo, igual al momento positivo máximo por unidad de ancho")
lesq = h.resultado("Distancia desde la esquina en que va el refuerzo, a2/5 =", f"{a2}/5", "m", "0.00", "lesq",
                   nota="6.7.7.3.1.2: un quinto del claro más largo (entre ejes), en cada dirección")
h.subtitulo("Refuerzo superior de esquina (dos capas paralelas a los lados, 6.7.7.3.1.3)")
malla("es", "Refuerzo superior de esquina", OPC_SUP)
D["es"] = h.resultado("Peralte de la capa de dentro, d = h − r − 1.5·db =", f"{hh}-{r}-1.5*{DB['es']}", "cm", "0.000", "d_es",
                      nota="Las dos capas paralelas a los lados: la de dentro, como el motor")
_, _, _, MR["es"] = flexion("es", AS["es"], D["es"])
revisar("Revisión: Refuerzo superior de esquina: Mu ≤ MR", f"IF({AS['es']}>0,{mesq}/{MR['es']},IF({mesq}>0,99,0))",
        est_max(f"{mesq}*100000", f"{MR['es']}*100000"), "6.7.7.3.1 (99: no se colocó; N/A: sin esquinas exteriores restringidas)",
        "rv_esq_sup", "refuerzo superior de esquina (6.7.7.3.1)", na=na_esq)
revisar("Revisión: Separación del refuerzo de esquina: s ≤ menor(2h; 45 cm)", f"IF({smax}>0,{SEP['es']}/{smax},99)", est_max(SEP["es"], smax),
        "6.7.7.2.2 (N/A: sin esquinas o sin refuerzo superior)", "rv_esq_sep", "separación del refuerzo de esquina",
        na=f"OR({na_esq},{AS['es']}<=0)")
h.resultado("Acero superior requerido en la esquina (ayuda) =", as_requerido(mesq, D["es"]), "cm²/m", "0.00", "asreq_es",
            nota="Para Mu de esquina con el d de la capa de dentro, no menor que As mín")
h.subtitulo("Refuerzo inferior de esquina (la malla inferior más un adicional, en cada dirección)")
malla("ei", "Refuerzo inferior adicional de esquina", OPC_SUP)
AS["eil"] = h.resultado("Dirección larga: As = As del lecho inferior largo + adicional =", f"{AS['il']}+{AS['ei']}", "cm²/m", "0.000", "as_eil",
                        nota="Con el d del lecho inferior largo")
_, _, _, MR["eil"] = flexion("eil", AS["eil"], D["il"])
revisar("Revisión: Refuerzo inferior de esquina, dirección larga: Mu ≤ MR", f"IF({AS['eil']}>0,{mesq}/{MR['eil']},IF({mesq}>0,99,0))",
        est_max(f"{mesq}*100000", f"{MR['eil']}*100000"), "6.7.7.3.1 (N/A: sin esquinas exteriores restringidas)", "rv_esq_il",
        "refuerzo inferior de esquina, dirección larga", na=na_esq)
AS["eic"] = h.resultado("Dirección corta: As = As del lecho inferior corto + adicional =", f"{AS['ic']}+{AS['ei']}", "cm²/m", "0.000", "as_eic",
                        nota="Con el d del lecho inferior corto")
_, _, _, MR["eic"] = flexion("eic", AS["eic"], D["ic"])
revisar("Revisión: Refuerzo inferior de esquina, dirección corta: Mu ≤ MR", f"IF({AS['eic']}>0,{mesq}/{MR['eic']},IF({mesq}>0,99,0))",
        est_max(f"{mesq}*100000", f"{MR['eic']}*100000"), "6.7.7.3.1 (N/A: sin esquinas exteriores restringidas)", "rv_esq_ic",
        "refuerzo inferior de esquina, dirección corta", na=na_esq)
req_l, req_c = as_requerido(mesq, D["il"]), as_requerido(mesq, D["ic"])
h.resultado("Acero inferior adicional requerido en la esquina (ayuda) =",
            f'IF({nesq}=0,0,IF(OR(ISTEXT({req_l}),ISTEXT({req_c})),"NO CABE",MAX(0,{req_l}-{AS["il"]},{req_c}-{AS["ic"]})))', "cm²/m", "0.00",
            "asreq_ei", nota="Lo que falta a las mallas inferiores para el Mu de esquina, en la dirección que más pide")

# ----------------------------------------------------------------------------- 11. cortante
h.apartado("11. CORTANTE A d DEL PAÑO, SIN ESTRIBOS (6.7.4.3.2 y 5.5.3.2.1)")
h.nota("La NTC 2023 no trae una expresión del cortante de losas perimetrales (la de 2004, (a1/2 − d)(0.95 − 0.5m)w, ya no está). Como "
       "el motor, y como criterio propio, se toma la franja corta al centro del borde largo con su área tributaria a 45°: "
       "Vu = wu(a1/2 − d) con el claro libre corto, 15 % más si el tablero tiene bordes continuos y discontinuos (como la tabla "
       "3.3.3.4).")
fv = h.resultado("Factor por bordes continuos y discontinuos =", f"IF(AND({nl}+{nc}>0,{nl}+{nc}<4),1.15,1)", None, "0.00", "fv",
                 nota="1.15 con 1 a 3 bordes discontinuos")
vu = h.resultado("Cortante último a d del paño, Vu = factor·wu·(a1 libre/2 − d) =", f"{fv}*{wu}/100*({l1}*100/2-{D['ic']})/1000", "t/m",
                 "0.000", "vu", destacado=True, nota="Con el d del lecho inferior corto")
asv = h.resultado("Acero menor de las mallas en la dirección corta =",
                  f"MIN({AS['ic']},IF({AS['ls']}>0,{AS['ls']},{AS['ic']}),IF({AS['li']}>0,{AS['li']},{AS['ic']}))", "cm²/m", "0.000", "asv",
                  nota="Lecho inferior corto y lecho superior de los bordes largos, como el motor")
rho = h.resultado("Cuantía, ρ = As/(b·d) =", f"{asv}/(100*{D['ic']})", None, "0.00000", "rho")
lams = h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04d)) ≤ 1 =", f"MIN(1,SQRT(2/(1+0.04*{D['ic']})))", None, "0.000", "lams",
                   nota="Ec. 5.5.3.2.1 b (d en cm)")
vcr = h.resultado("Resistencia del concreto, VcR = 0.75·2·λs·λ·ρ^(1/3)·√f'c·b·d =",
                  f"0.75*(2*{lams}*MAX({rho},0)^(1/3)*SQRT(MIN({fc},1000)))*100*{D['ic']}/1000", "t/m", "0.000", "vcr", destacado=True,
                  nota="Ec. 5.5.3.2.1 a con λ = 1 (peso normal) y √f'c ≤ √1 000 (5.5.2.4.1)")
revisar("Revisión: Cortante a d del paño, sin estribos: Vu ≤ VcR", f"IF({vcr}>0,{vu}/{vcr},99)", est_max(f"{vu}*1000", f"{vcr}*1000"),
        "6.7.4.3.2, 6.7.5.3.1.1 y 5.5.3.2.1", "rv_v", "cortante a d del paño (5.5.3.2.1)")

# ----------------------------------------------------------------------------- 12. espesor mínimo y flechas
h.apartado("12. ESPESOR MÍNIMO Y FLECHA (tabla 6.7.3.1.2 y 13.4; detalle en la hoja FLECHAS)")
afm = h.dato("Rigidez relativa de las vigas del tablero, αfm =", 2.5, None, "0.00", "afm",
             nota="Promedio de αf = Ecb·Ib/(Ecs·Is) de las vigas de borde del tablero (tabla 6.7.3.1.2, nota [1]); con muros o trabes "
                  "rígidas, mayor que 2")
vbr = h.dato("¿Los bordes discontinuos tienen viga de borde con αf ≥ 0.8? =", "SI", nombre="vbr", opciones=["SI", "NO"],
             nota="6.7.3.1.2.1: si no, el espesor mínimo aumenta 10 %")
dana = h.dato("¿Soporta muros divisorios u otros elementos que se dañan con las flechas? =", "NO", nombre="dana", opciones=["SI", "NO"],
              nota="13.4.1.1 b): con SI, la flecha se revisa siempre, contra 0.3 + L/480")
meses = h.dato("Duración de la carga sostenida =", 60, "meses", "0", "meses", nota="Tabla 13.4.4.1: 60 meses o más, ξ = 2")
beta = h.resultado("Relación de claros libres, β = Ln largo / Ln corto =", f"IF({l1}>0,{l2}/{l1},0)", None, "0.000", "beta",
                   nota="Tabla 6.7.3.1.2, nota [3]")
ffy = h.resultado("Factor del acero, 0.8 + fy/14 000 =", f"0.8+{fy}/14000", None, "0.000", "ffy")
hmin0 = h.resultado("Espesor mínimo de la tabla 6.7.3.1.2 =",
                    f"IF({afm}<=0.2,0,IF({afm}>2,MAX({l2}*100*{ffy}/(36+9*{beta}),9),MAX({l2}*100*{ffy}/(36+5*{beta}*({afm}-0.2)),13)))", "cm", "0.00",
                    "hmin0", nota="αfm > 2: Ln(0.8 + fy/14 000)/(36 + 9β) ≥ 9 cm; 0.2 < αfm ≤ 2: /(36 + 5β(αfm − 0.2)) ≥ 13 cm; Ln libre largo. "
                                  "Con αfm ≤ 0.2 rige la tabla 6.7.3.1.1 (losas planas), que no se revisa aquí")
f10 = h.resultado("Aumento por borde discontinuo sin viga de borde rígida =", f'IF(AND({nl}+{nc}>0,{vbr}="NO"),1.1,1)', None, "0.00", "f10",
                  nota="6.7.3.1.2.1")
hmin = h.resultado("Espesor mínimo que exime de calcular la flecha, h mín =", f"{hmin0}*{f10}", "cm", "0.00", "hmin", destacado=True)
exime = h.resultado("¿El espesor exime de calcular la flecha? =",
                    f'IF({afm}<=0.2,"NO: αfm ≤ 0.2 (tabla 6.7.3.1.1, no se revisa aquí); la flecha calculada rige",'
                    f'IF({hh}>={hmin}-1E-9,"SI: h ≥ h mín; no se necesita calcular la flecha (6.7.3.2.2)",'
                    f'"NO: h < h mín; se calcula la flecha y rige (6.7.3.2.1 a)"))', nombre="exime", texto=True)
revfl = h.resultado("¿Se revisa la flecha? =", f'IF(OR(LEFT({exime},2)="NO",{dana}="SI"),"SI","NO")', nombre="revfl", texto=True,
                    nota="Si el espesor exime y la losa no soporta elementos que se dañan, la flecha es informativa (como el motor)")
fi = h.resultado("Flecha inmediata (CM + Wm) =", n("fl_inm"), "cm", "0.000", "fi", nota="Hoja FLECHAS")
fd = h.resultado("Flecha diferida, λΔ·(flecha con la carga sostenida) =", n("fl_dif"), "cm", "0.000", "fd")
ft = h.resultado("Flecha total a largo plazo al centro del tablero, Δ =", n("fl_tot"), "cm", "0.000", "ft", destacado=True)
flim = h.resultado("Flecha límite =", n("fl_lim"), "cm", "0.000", "flim",
                   nota="13.4.1.1: 0.5 + L/240, o 0.3 + L/480 si se dañan otros elementos, con el claro corto entre ejes (13.4.1.2)")
revisar("Revisión: Flecha a largo plazo al centro del tablero: Δ ≤ Δ límite", f"IF({flim}>0,{ft}/{flim},99)", est_max(ft, flim),
        "6.7.3.2.1, 13.4.1 y 13.4.4 (N/A: el espesor la exime y no hay elementos que se dañen; la D/C es informativa)", "rv_fl",
        "flecha a largo plazo (13.4)", na=f'{revfl}="NO"', dc_en_na=True)
h.resultado("Aviso de la carga viva media =",
            f'IF(AND({w}<=0,{wm}>0),"No se dio la carga viva media: la flecha diferida se calculó solo con la carga muerta.","—")',
            nombre="av_w", texto=True)

# ----------------------------------------------------------------------------- 13. textos del resumen
h.apartado("13. TEXTOS DEL RESUMEN")


def arm(clave):
    return f'IF({AS[clave]}>0,"#"&{NUM[clave]}&" @ "&{num_txt(SEP[clave])},"—")'


h.resultado("Texto del tablero =",
            f'FIXED({a1},2,TRUE)&" × "&FIXED({a2},2,TRUE)&" m entre ejes (m = "&FIXED({mm},3,TRUE)&") · "&{tipo_tx}&" · caso "&{caso}&'
            f'IF({mono}="SI"," (monolítica)"," (no monolítica)")&" · h = "&{num_txt(hh)}&" cm · f\'c "&FIXED({fc},0,TRUE)', nombre="tx_tab", texto=True)
h.resultado("Texto de los momentos =",
            f'"M+ corto "&FIXED({MU["ic"]},3,TRUE)&" · M+ largo "&FIXED({MU["il"]},3,TRUE)&" · M− bordes largos "&FIXED({MU["ls"]},3,TRUE)&'
            f'" (sup.) y "&FIXED({MU["li"]},3,TRUE)&" (inf.) · M− bordes cortos "&FIXED({MU["ci"]},3,TRUE)&" (izq.) y "&FIXED({MU["cd"]},3,TRUE)&'
            f'" (der.) t·m/m · wu = "&FIXED({wu},1,TRUE)&" kg/m²"', nombre="tx_mom", texto=True)
h.resultado("Texto del armado =",
            f'"Inferior: corto "&{arm("ic")}&" (por fuera), largo "&{arm("il")}&" · superior: largo sup. "&{arm("ls")}&", largo inf. "&{arm("li")}&'
            f'", corto izq. "&{arm("ci")}&", corto der. "&{arm("cd")}&IF({nesq}>0," · esquinas: "&{arm("es")}&" arriba"&'
            f'IF({AS["ei"]}>0," y "&{arm("ei")}&" abajo (adicional)",""),"")', nombre="tx_arm", texto=True)
# La que gobierna, de la hoja oculta _REVISIONES (una por revisión, con -1 en las N/A).
F_REV0 = 4
dcmax = h.resultado("D/C que gobierna =", f"MAX({n('rev_dc')})", None, "0.000", "dcmax")
gob = h.resultado("Revisión que gobierna =", f'IF({dcmax}<0,"—",INDEX({n("rev_tx")},MATCH({dcmax},{n("rev_dc")},0)))', nombre="gob", texto=True)
h.resultado("Texto de la que gobierna =",
            f'IF({dcmax}<0,"—","D/C = "&FIXED({dcmax},2,TRUE)&" · "&{gob})&IF({revfl}="NO"," · flecha informativa: D/C "&'
            f'FIXED({n("rv_fl")},2,TRUE),"")', nombre="tx_gob", texto=True)

h.finalizar()
lb.nombre(n("estado"), rango(HOJA, h._resumen[0], 3))
lb.nombre(n("no_cumplen"), rango(HOJA, h._resumen[1], 3))

# ============================================================================= FLECHAS
hf.apartado("1. CARGAS Y MOMENTOS DE SERVICIO DE LA FRANJA CENTRAL CORTA")
wt = hf.resultado("Carga de servicio total, CM + Wm =", f"{cm}+{wm}", "kg/m²", "#,##0.0", "fl_wt", nota="Para la flecha inmediata")
ws = hf.resultado("Carga sostenida, CM + W =", f"{cm}+{w}", "kg/m²", "#,##0.0", "fl_ws", nota="Para la flecha diferida")
kt = hf.resultado("Factor de servicio, (CM + Wm)/wu =", f"IF({wu}>0,{wt}/{wu},0)", None, "0.00000", "fl_kt",
                  nota="Los momentos de diseño llevados a servicio con la misma distribución, como el motor")
ks = hf.resultado("Factor sostenido, (CM + W)/wu =", f"IF({wu}>0,{ws}/{wu},0)", None, "0.00000", "fl_ks")
mct = hf.resultado("Positivo corto con la carga total, Mc =", f"{kt}*{MU['ic']}", "t·m/m", "0.0000", "fl_mct")
m1t = hf.resultado("Negativo en el borde largo superior con la carga total, M1 =", f"{kt}*{MU['ls']}", "t·m/m", "0.0000", "fl_m1t",
                   nota="Los negativos de los bordes largos, aunque sean discontinuos (como el motor)")
m2t = hf.resultado("Negativo en el borde largo inferior con la carga total, M2 =", f"{kt}*{MU['li']}", "t·m/m", "0.0000", "fl_m2t")
mcs = hf.resultado("Positivo corto con la carga sostenida, Mc =", f"{ks}*{MU['ic']}", "t·m/m", "0.0000", "fl_mcs")
m1s = hf.resultado("Negativo en el borde largo superior con la carga sostenida, M1 =", f"{ks}*{MU['ls']}", "t·m/m", "0.0000", "fl_m1s")
m2s = hf.resultado("Negativo en el borde largo inferior con la carga sostenida, M2 =", f"{ks}*{MU['li']}", "t·m/m", "0.0000", "fl_m2s")

hf.apartado("2. SECCIONES DE UN METRO DE ANCHO")
ig = hf.resultado("Momento de inercia bruto, Ig = b·h³/12 =", f"100*{hh}^3/12", "cm⁴/m", "#,##0", "fl_ig")
mag = hf.resultado("Momento de agrietamiento, Mag = ff·Ig/(h/2) =", f"{ff}*{ig}/({hh}/2)/100000", "t·m/m", "0.0000", "fl_mag",
                   nota="Ec. 13.4.3.3 con el módulo de rotura de 2.2.7.3")
hf.resultado("Relación modular, n = Es/Ec =", nm, None, "0.000", None)


def agrietada(clave, as_, d, nombre):
    """kd e Iag de la sección agrietada de 1 m con As a d, sin acero de compresión (ReglasDeLosas.SeccionAgrietada)."""
    na = f"({nm}*{as_})"
    kd = hf.resultado(f"{nombre}: eje neutro agrietado, kd (b·kd²/2 = n·As·(d − kd)) =",
                      f"IF({as_}>0,(-{na}+SQRT({na}^2+2*100*{na}*{d}))/100,0)", "cm", "0.000", f"fl_kd{clave}")
    iag = hf.resultado(f"{nombre}: momento de inercia agrietado, Iag = b·kd³/3 + n·As·(d − kd)² =",
                       f"IF({as_}>0,100*{kd}^3/3+{na}*({d}-{kd})^2,0)", "cm⁴/m", "#,##0", f"fl_iag{clave}")
    return iag


iag3 = agrietada("3", AS["ic"], D["ic"], "Lecho inferior corto, al centro (I3)")
d1 = hf.resultado("Peralte del lecho superior del borde largo superior, d = h − r − db/2 =", f"{hh}-{r}-{DB['ls']}/2", "cm", "0.000", "fl_d1",
                  nota="Sin lecho superior, el extremo toma Ig")
iag1 = agrietada("1", AS["ls"], d1, "Borde largo superior (I1)")
d2 = hf.resultado("Peralte del lecho superior del borde largo inferior, d = h − r − db/2 =", f"{hh}-{r}-{DB['li']}/2", "cm", "0.000", "fl_d2")
iag2 = agrietada("2", AS["li"], d2, "Borde largo inferior (I2)")

hf.apartado("3. MOMENTO DE INERCIA EFECTIVO (tabla 13.4.3.2 y ec. 13.4.3.5)")


def ie(m, iag):
    """Ie de la tabla 13.4.3.2: Ig con Mser ≤ (2/3)Mag; si no, Iag/[1 − ((2/3)Mag/Mser)²(1 − Iag/Ig)] ≤ Ig."""
    return f"IF(OR(ABS({m})<=2/3*{mag},{iag}<=0),{ig},MIN({ig},{iag}/(1-((2/3*{mag})/ABS({m}))^2*(1-{iag}/{ig}))))"


cont1, cont2 = es_cont("ls"), es_cont("li")
regla = (f'IF(AND({cont1},{cont2}),"los dos bordes largos son continuos: (I1 + I2 + 2·I3)/4",IF({cont1},"solo el superior es continuo: '
         f'(I1 + 2·I3)/3",IF({cont2},"solo el inferior es continuo: (I2 + 2·I3)/3","ninguno es continuo: I3")))')
hf.resultado("Promedio de 13.4.3.5 =", regla, nombre="fl_regla", texto=True,
             nota="13.4.3.5: el extremo discontinuo vale cero y el denominador es 3")


def promedio(i1, i2, i3):
    return f"IF(AND({cont1},{cont2}),({i1}+{i2}+2*{i3})/4,IF({cont1},({i1}+2*{i3})/3,IF({cont2},({i2}+2*{i3})/3,{i3})))"


IE = {}
for suf, (mc_, m1_, m2_), txt in (("t", (mct, m1t, m2t), "carga total"), ("s", (mcs, m1s, m2s), "carga sostenida")):
    i3 = hf.resultado(f"Con la {txt}: Ie al centro, I3 =", ie(mc_, iag3), "cm⁴/m", "#,##0", f"fl_i3{suf}")
    i1 = hf.resultado(f"Con la {txt}: Ie en el borde largo superior, I1 =", f"IF({AS['ls']}>0,{ie(m1_, iag1)},{ig})", "cm⁴/m", "#,##0", f"fl_i1{suf}")
    i2 = hf.resultado(f"Con la {txt}: Ie en el borde largo inferior, I2 =", f"IF({AS['li']}>0,{ie(m2_, iag2)},{ig})", "cm⁴/m", "#,##0", f"fl_i2{suf}")
    IE[suf] = hf.resultado(f"Con la {txt}: Ie promedio =", promedio(i1, i2, i3), "cm⁴/m", "#,##0", f"fl_ie{suf}", destacado=True)

hf.apartado("4. FLECHA AL CENTRO DEL TABLERO")
L_ = f"({a1c}*100)"


def flecha(mc_, m1_, m2_, ie_):
    return f"IF({ie_}>0,5*{L_}^2/(48*{Ec}*{ie_})*MAX(0,({mc_}-0.1*({m1_}+{m2_}))*100000),0)"


hf.resultado("Claro de la franja, a1 de cálculo =", f"{L_}", "cm", "0.0", None, nota="El de la tabla 3.4.2.1")
inm = hf.resultado("Flecha inmediata (CM + Wm), Δi = 5a1²/(48·Ec·Ie)·[Mc − 0.1(M1 + M2)] =", flecha(mct, m1t, m2t, IE["t"]), "cm", "0.0000",
                   "fl_inm", destacado=True, nota="13.4.3.1 con Ie de la carga total")
sos = hf.resultado("Flecha inmediata con la carga sostenida (CM + W), Δs =", flecha(mcs, m1s, m2s, IE["s"]), "cm", "0.0000", "fl_sos",
                   nota="Con su propia Ie")
xi_k = f"MATCH({meses},{n('tab_xi_t')},1)"
xi_t0, xi_t1 = f"INDEX({n('tab_xi_t')},{xi_k})", f"INDEX({n('tab_xi_t')},{xi_k}+1)"
xi_x0, xi_x1 = f"INDEX({n('tab_xi')},{xi_k})", f"INDEX({n('tab_xi')},{xi_k}+1)"
xi = hf.resultado("Factor ξ por la duración de la carga sostenida =",
                  f'IF({meses}<=3,INDEX({n("tab_xi")},1),IF({meses}>=60,INDEX({n("tab_xi")},4),{xi_x0}+({xi_x1}-{xi_x0})*({meses}-{xi_t0})/({xi_t1}-{xi_t0})))'
                  f'*IF({clase}="CLASE 2",2,1)', None, "0.000", "fl_xi", nota="Tabla 13.4.4.1 interpolada; ×2 en concreto Clase 2 (13.4.4.2)")
lam = hf.resultado("Factor de la flecha diferida, λΔ = ξ/(1 + 50ρ′) =", xi, None, "0.000", "fl_lam", nota="Ec. 13.4.4.1 con ρ′ = 0 al centro, como el motor")
dif = hf.resultado("Flecha diferida, λΔ·Δs =", f"{lam}*{sos}", "cm", "0.0000", "fl_dif")
tot = hf.resultado("Flecha total a largo plazo, Δ = Δi + λΔ·Δs =", f"{inm}+{dif}", "cm", "0.0000", "fl_tot", destacado=True)
hf.resultado("Flecha límite =", f'IF({dana}="SI",0.3+{a1}*100/480,0.5+{a1}*100/240)', "cm", "0.000", "fl_lim", destacado=True,
             nota="13.4.1.1: 0.5 cm + L/240, o 0.3 cm + L/480 si se dañan otros elementos; L = a1 entre ejes (13.4.1.2)")
hf.finalizar()

# ============================================================================= _REVISIONES
hr.poner(1, 1, "Las revisiones de la hoja LOSA EN DOS DIRECCIONES con su D/C (−1 si no aplica), para la que gobierna. No se imprime.", estilo=s_t9)
hr.ancho(1, 70)
hr.ancho(2, 12)
hr.poner(3, 1, "Revisión", estilo=s_e9)
hr.poner(3, 2, "D/C", estilo=s_e9)
for i, ((corto, nm_, cuenta), fila_rev) in enumerate(zip(REVS, h.revisiones)):
    dc_c, est_c = rango(HOJA, fila_rev, 3), rango(HOJA, fila_rev, 4)
    hr.poner(F_REV0 + i, 1, corto[0].upper() + corto[1:], estilo=s_v9)
    hr.poner(F_REV0 + i, 2, formula=f'IF({est_c}="N/A",-1,IF(ISNUMBER({dc_c}),{dc_c},-1))' if cuenta else "-1", estilo=s_x9)
lb.nombre(n("rev_tx"), rango(REV, F_REV0, 1, F_REV0 + len(REVS) - 1, 1))
lb.nombre(n("rev_dc"), rango(REV, F_REV0, 2, F_REV0 + len(REVS) - 1, 2))
for corto, nm_, _ in REVS:
    fila_rv = int(dict(lb.nombres)[nm_].rsplit("$", 1)[1])
    lb.nombre(nm_ + "_est", rango(HOJA, fila_rv, 4))

# ============================================================================= _PLANTA
# Los puntos de la planta, en m desde el centro del tablero: el largo a2 en x y el corto a1 en y. Cada
# trazo, dos o más puntos y un #N/A que lo corta del siguiente (también en Excel, ver GraficaConHuecos).
# Los ejes horizontales salen ex = a2/10 más allá de los bordes cortos y los verticales lo necesario para
# que lo dibujado ocupe lo mismo en x que en y: así las dos escalas automáticas son iguales y la planta
# queda a escala en un área de gráfica cuadrada.
hp.poner(1, 1, "Puntos de la gráfica «Planta del tablero» (hoja LOSA EN DOS DIRECCIONES), en m desde el centro del tablero. No se imprime.",
         estilo=s_t9)
X0, X1, Y0, Y1 = f"(-{a2}/2)", f"({a2}/2)", f"(-{a1}/2)", f"({a1}/2)"
EX = f"({a2}/10)"
HV = f"(MAX({a1},{a2})/2+{EX})"   # la mitad de lo largo de los ejes verticales
NA = "NA()"
SERIES = []


def serie_puntos(papel, trazos, ancho):
    """
    Escribe una serie en dos columnas de _PLANTA: los trazos (listas de (x, y), cada una con la condición
    con que se dibuja; None = siempre) separados por un #N/A. Un trazo que no va es todo #N/A.
    """
    c = 1 + 2 * len(SERIES)
    nombre = PALETA_SD[papel][0]
    hp.poner(3, c, nombre + ": x (m)", estilo=s_e9)
    hp.poner(3, c + 1, "y (m)", estilo=s_e9)
    hp.ancho(c, 16)
    hp.ancho(c + 1, 10)
    puntos = []
    for i, (cond, trazo) in enumerate(trazos):
        if i > 0:
            puntos.append((NA, NA))
        for x_, y_ in trazo:
            puntos.append((f"IF({cond},{x_},NA())", f"IF({cond},{y_},NA())") if cond else (x_, y_))
    for i, (x_, y_) in enumerate(puntos):
        hp.poner(4 + i, c, formula=x_, estilo=s_x9)
        hp.poner(4 + i, c + 1, formula=y_, estilo=s_x9)
    f2 = 3 + len(puntos)
    SERIES.append((nombre, rango(PLA, 4, c, f2, c), rango(PLA, 4, c + 1, f2, c + 1), papel, ancho))


serie_puntos("ejes", [(None, [(f"{X0}-{EX}", Y1), (f"{X1}+{EX}", Y1)]), (None, [(f"{X0}-{EX}", Y0), (f"{X1}+{EX}", Y0)]),
                      (None, [(X0, f"-{HV}"), (X0, HV)]), (None, [(X1, f"-{HV}"), (X1, HV)])], 0.75)
TRAZO_BORDE = {"ls": [(X0, Y1), (X1, Y1)], "cd": [(X1, Y1), (X1, Y0)], "li": [(X1, Y0), (X0, Y0)], "ci": [(X0, Y0), (X0, Y1)]}
serie_puntos("continuo", [(es_cont(k), TRAZO_BORDE[k]) for k in ("ls", "cd", "li", "ci")], 2.25)
serie_puntos("discontinuo", [(es_disc(k), TRAZO_BORDE[k]) for k in ("ls", "cd", "li", "ci")], 3.5)
F4 = f"({a1}/4)"
serie_puntos("franjas", [(None, [(X0, f"{Y1}-{F4}"), (X1, f"{Y1}-{F4}")]), (None, [(X0, f"{Y0}+{F4}"), (X1, f"{Y0}+{F4}")]),
                         (None, [(f"{X0}+{F4}", Y0), (f"{X0}+{F4}", Y1)]), (None, [(f"{X1}-{F4}", Y0), (f"{X1}-{F4}", Y1)])], 1.25)
LE = f"({a2}/5)"
ESQUINAS = []
for (larga, corta), (xe, ye, sx, sy) in zip(pares, [(X0, Y1, 1, -1), (X1, Y1, -1, -1), (X0, Y0, 1, 1), (X1, Y0, -1, 1)]):
    cond = f'AND({esqr}="SI",{es_disc(larga)},{es_disc(corta)})'
    xa = f"{xe}{'+' if sx > 0 else '-'}{LE}"
    ya = f"{ye}{'+' if sy > 0 else '-'}{LE}"
    ESQUINAS.append((cond, [(xe, ye), (xa, ye), (xa, ya), (xe, ya), (xe, ye)]))
serie_puntos("esquinas", ESQUINAS, 1.75)

g = GraficaConHuecos("Planta del tablero (m)", (F_GRAF, 2, F_GRAF_FIN, 3), "x (m), claro largo a2", "y (m), claro corto a1",
                     leyenda="b", formato_x="0.0", formato_y="0.0")
for nombre, rx, ry, papel, ancho in SERIES:
    g.serie(nombre, rx, ry, color=color(papel), ancho=ancho)
h.h.grafica(g)
hoja_colores(lb, list(PALETA_SD.values()))

# ============================================================================= altos de los renglones
# Los nombres largos (columna B, 54 de ancho, Arial 10) y las notas (columna E, 44, Arial 7) se ajustan al
# texto en varios renglones; el alto crece para que se lean completos en Excel y en la memoria.
for hoja in (h, hf):
    hm = hoja.h
    combinadas = {(a_, b_) for a_, b_, _, _ in hm.combinadas}
    for f in range(5, hoja.ultima + 1):
        if (f, 2) in combinadas:
            continue
        nombre = hm.celdas.get((f, 2), (None,))[0]
        nota = hm.celdas.get((f, 5), (None,))[0]
        lineas_b = math.ceil(len(nombre) / 62) if isinstance(nombre, str) else 1
        lineas_e = math.ceil(len(nota) / 66) if isinstance(nota, str) else 1
        alto = max(16.5, 13.0 * lineas_b + 2, 8.8 * lineas_e + 1.5)
        if alto > hm.altos.get(f, 16.5):
            hm.alto(f, round(alto, 1))

if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    lb.guardar(salida)
    print("escrito", salida)
