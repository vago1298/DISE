#!/usr/bin/env python3
"""
ZAPATA AISLADA CON LA NTC-CONCRETO 2023 Y LA NTC-CIMENTACIONES 2023 (libro de CadLink)

Escribe client/src/CadLink.App/Plantillas/Hojas/«ZAPATA AISLADA - NTC 2023.xlsx», la hoja de cálculo
de la zapata aislada que hace el motor CadLink.Diseno (Cimentacion/ZapataAislada.cs y sus vecinos),
con el aspecto de la hoja «ZAPATA CENTRAL» de ZAPATA_CORRIDA_NTC2023.xlsm:

  ZAPATA AISLADA   la hoja principal: datos, presiones y capacidad de carga, punzonamiento, flexión,
                   cortante, franja central, transferencia en la base y el RESULTADO arriba;
  COMBINACIONES    las combinaciones de diseño (factorizadas) y de servicio, cada una con sus
                   resultados en su renglón;
  ETABS            las zapatas de las columnas de concreto del modelo de ETABS, una por apoyo, y su
                   revisión con las dos hojas de arriba (la llenan tres botones de CadLink, el módulo
                   CadLinkZapatas.bas que CadLink agrega en memoria; ver hoja_etabs);
  _COMB, _PUNZ,    hojas ocultas con la cuenta de cada combinación (método rígido, área efectiva,
  _AUX             momentos y cortantes en las caras), de cada sección crítica de punzonamiento en
                   cada combinación, la lista de revisiones y los puntos de la planta;
  _FUERZAS         (oculta) las reacciones de cada apoyo leídas de ETABS, para la hoja ETABS.

Lo que hace el motor y cómo se escribe aquí (unidades internas kg y cm, como el motor):

  - Cuerpo libre de cada combinación: ΣQ·FC = P + FC·(peso de la zapata + piso) + relleno con factor
    1 (NTC-Cimentaciones 3.3.1), el relleno y el piso en A − Ac; momentos en el fondo Mx + Vy·H + (P − Δ)·yc
    y My + Vx·H + (P − Δ)·xc, con Δ = (γr·(Df − h) + FC·wp)·Ac lo que la huella de la columna desplaza
    del relleno y del piso (los pesos uniformes, centrados). La misma P − Δ en el punzonamiento.
  - Capacidad de carga con el área efectiva B' = B − 2ex, L' = L − 2ey (3.4.2.3.7 a 3.4.2.3.9)
    contra r (3.4.2.1), dada por el estudio, con la capacidad neta y FR de 3.3.3, o con las
    ecuaciones 3.4.2.3.2 y 3.4.2.3.3; también con la carga vertical favorable (3.3.2.b) si se da.
  - Método rígido (zapata rígida, suelo sin tensión): la hoja lo resuelve por casos —núcleo central,
    triángulo en una esquina, trapecio (los dos con fórmula cerrada) y pentágono (Newton en una hoja
    oculta, 8 pasos)—; el motor itera sobre polígonos. Dan lo mismo (prototipo con 20 000 casos).
  - Reacción para el concreto: la uniforme sobre el área efectiva (NTC-Concreto 9.3.2.4), menos el
    peso de la zapata y del relleno que gravita en el mismo punto (9.4.7.6).
  - Punzonamiento (5.6, 6.7.4.4, 9.4.9) en la sección a d/2 recortada por la zapata y en las que llegan
    a los bordes cercanos, con la transmisión del momento (γv) y la tabla 5.6.2.1.1; flexión en las
    caras (tabla 9.4.7.4) con εt y el FR de la tabla 3.8.2.2; cortante a d de la cara (9.4.8.2,
    5.5.3.2.1 con λs); acero mínimo, separación, franja central (9.4.7.8), acero en blosa
    (6.7.6.1.2), anclaje, concreto simple con momento negativo (12.5.2.1); aplastamiento, espigas,
    cortante por fricción y su anclaje (5.9, 6.10.3).

Lo que la hoja no hace (y el motor sí): dado o pedestal, columna girada, reacción lineal para el
concreto (comentario de 9.3.2.5) y franja central con separación propia. Ver el reporte.

    python3 tools/hojas_ntc/zapata_aislada.py [SALIDA.xlsx]

Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver
AGRADECIMIENTOS.md) a través de CadLink.Diseno; las cuentas son las de las NTC 2023. Este script se
escribió desde cero para CadLink.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (AZUL, GRIS_DESC, GRIS_NOTA, RELLENO_APARTADO, RELLENO_DATO, RELLENO_TABLA, VERDE_DATO, Grafica,  # noqa: E402
                   HojaDeCalculo, Libro, TablaEnHoja, hoja_colores, letra, nombre_de_hoja, rango, ref)

ARCHIVO = "ZAPATA AISLADA - NTC 2023.xlsx"
RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
DESTINO = os.path.join(RAIZ, "client", "src", "CadLink.App", "Plantillas", "Hojas", ARCHIVO)

HOJA = "ZAPATA AISLADA"
HCOMB = "COMBINACIONES"
P = "za_"

ND = 12      # renglones de combinaciones de diseño
NS = 6       # renglones de combinaciones de servicio
NSEC = 9     # secciones críticas de punzonamiento candidatas (la de d/2 y las ocho que llegan a los bordes)
NIT = 8      # pasos de Newton del método rígido en el caso del pentágono (bastan 6: prototipo)

# ---------------------------------------------------------------------------------- colores
# Los de STRUCTURAL DESIGN (desktop_app/src/index.css y components/views/graficosZapata.tsx,
# PALETA_ZAPATA_APP), como (tema claro, tema oscuro). La gráfica de Excel lleva un solo color por
# serie: va el del tema claro, que es el del papel (Excel y la memoria de Word, igual que la memoria
# de STRUCTURAL DESIGN, que «toma siempre los colores del tema claro»). La hoja oculta «_COLORES» da
# el par del tema oscuro (CadLink_Colores), con el que la vista de la hoja de CadLink la pinta en oscuro.
PALETA = {
    # clave: (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    "zapata": ("Zapata", "5B6470", "5B6470", "--sb-col-borde", "el contorno del concreto (igual en los dos temas, se lee como un plano)"),
    "columna": ("Columna", "66768C", "93A1B8", "--sb-col-stroke", "la columna que apoya"),
    "efectiva": ("Área efectiva B'·L'", "C2410C", "C2410C", "PALETA_ZAPATA_APP.presion", "la presión de contacto (área efectiva)"),
    "punzonamiento": ("Sección crítica de punzonamiento", "DC2626", "DC2626", "--sb-fail", "la sección crítica a d/2"),
    "cortante": ("Secciones de cortante a d de la cara", "29A9D6", "38BDF8", "--sb-cut", "las secciones de cortante"),
    "resultante": ("Resultante", "4D63C4", "7D93EC", "--sb-mpos-stroke", "la resultante de la combinación que rige"),
}


def color(clave):
    return PALETA[clave][1]


# ---------------------------------------------------------------------------------- utilidades

def N(nombre):
    """El nombre definido completo: «B» -> «za_B»."""
    return P + nombre


class TablaOculta:
    """
    Una tabla de cálculo en una hoja oculta: una columna por cantidad y un renglón por caso
    (combinación, sección). Las fórmulas son plantillas con {clave} de otras columnas del mismo
    renglón y de los valores que se dan por renglón (las celdas de los datos).
    """

    def __init__(self, libro, hoja, fila_enc, col0=1):
        self.lb, self.h, self.fila_enc, self.col0 = libro, hoja, fila_enc, col0
        self.columnas = []          # (clave, encabezado, plantilla, formato)
        self.letras = {}
        es = libro.estilos
        self.s_enc = es.xf(8, True, relleno=RELLENO_APARTADO, ajustar=True, horizontal="center")
        self.s_val = es.xf(8, formato="General")

    def col(self, clave, encabezado, plantilla):
        if clave in self.letras:
            raise ValueError(f"columna repetida: {clave}")
        c = self.col0 + len(self.columnas)
        self.columnas.append((clave, encabezado, plantilla))
        self.letras[clave] = c
        return clave

    def escribir(self, filas, extra):
        """filas: lista de renglones; extra(i, fila) da el diccionario de valores propios del renglón."""
        h = self.h
        for clave, enc, _ in self.columnas:
            h.poner(self.fila_enc, self.letras[clave], enc, estilo=self.s_enc)
            h.ancho(self.letras[clave], 11)
        for i, f in enumerate(filas):
            m = {k: f"${letra(c)}{f}" for k, c in self.letras.items()}
            m.update(extra(i, f))
            for clave, _, plantilla in self.columnas:
                h.poner(f, self.letras[clave], formula=plantilla.format(**m), estilo=self.s_val)

    def rango(self, clave, f1, f2):
        c = self.letras[clave]
        return f"{nombre_de_hoja(self.h.nombre)}!${letra(c)}${f1}:${letra(c)}${f2}"

    def celda(self, clave, f):
        return f"{nombre_de_hoja(self.h.nombre)}!${letra(self.letras[clave])}${f}"


# ================================================================================== el libro

lb = Libro("Zapata aislada (NTC-Concreto 2023 y NTC-Cimentaciones 2023)")
h = HojaDeCalculo(
    lb, HOJA, "DISEÑO DE ZAPATA AISLADA (NTC-Concreto 2023 y NTC-Cimentaciones 2023)",
    "Zapata aislada rectangular con su columna centrada, de lindero o de esquina, para todas las combinaciones de la "
    "hoja COMBINACIONES. Capacidad de carga con el área efectiva (NTC-Cimentaciones 3.4.2), presión máxima con el "
    "método rígido, punzonamiento con transmisión de momento, flexión y cortante en las dos direcciones, franja "
    "central, anclaje y transferencia en la base (NTC-Concreto 5.6, 5.9, 6.10.3 y 9.4). Algoritmos adaptados de "
    "STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la "
    "NTC-Concreto 2023 y la NTC-Cimentaciones 2023.",
    prefijo=P, unidades="Unidades: t, m, cm, kg/cm²")
hm = h.h
hc = lb.hoja(HCOMB)
# La hoja ETABS va después de COMBINACIONES (las zapatas del modelo, ver hoja_etabs); se llena al final, para que
# sus estilos vayan después de los de las demás hojas y estas salgan idénticas.
he = lb.hoja("ETABS")
hco = lb.hoja("_COMB", oculta=True)
hpz = lb.hoja("_PUNZ", oculta=True)
hax = lb.hoja("_AUX", oculta=True)
for x in (hco, hpz, hax):
    x.color_pestana = "FF7F7F7F"
hc.color_pestana = "FF548235"

# ---------------------------------------------------------------------------------- COMBINACIONES (los datos)
es = lb.estilos
s_titulo = es.xf(14, True, horizontal="center")
s_desc = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
s_nota = es.xf(7, cursiva=True, color=GRIS_NOTA, ajustar=True, vertical="top")
hc.congelar = 3
hc.ancho(1, 2)
hc.poner(1, 2, "COMBINACIONES DE LA ZAPATA AISLADA (NTC-Cimentaciones 2023 y NTC-Concreto 2023)", estilo=s_titulo)
hc.alto(1, 24)
hc.poner(2, 2, "Fuerzas que la columna entrega a la zapata en el punto donde las da el análisis (la base de la columna "
               "en ETABS), con la convención del motor: P positiva en compresión; Mx comprime el lado +y (ey = Mx/P) y My "
               "el lado +x (ex = My/P); Vx y Vy en +x y +y, y su brazo H sube los momentos del fondo. Las de diseño ya "
               "factorizadas (NTC-Criterios), con el factor de las permanentes que se aplica al peso propio; las de "
               "servicio con factor 1. Un renglón sin nombre no cuenta. Abajo, los resultados de cada combinación.",
         estilo=s_desc)
hc.alto(2, 46)

COLS_D = [("No.", 5, "resultado", "0"), ("Combinación", 26, "dato", "@"), ("¿Con sismo?", 9, "dato", "@"),
          ("FC de las permanentes", 10, "dato", "0.00"), ("P (t)", 10, "dato", "0.00"), ("Mx (t·m)", 10, "dato", "0.00"),
          ("My (t·m)", 10, "dato", "0.00"), ("Vx (t)", 10, "dato", "0.00"), ("Vy (t)", 10, "dato", "0.00"),
          ("P con FC = 0.9 (t), opcional", 11, "dato", "0.00")]
td = TablaEnHoja(lb, hc, 4, 2, COLS_D, ND, titulo="COMBINACIONES DE DISEÑO (cargas factorizadas)")
fila_res_d = td.ultima + 2
COLS_RD = [("No.", 5, "resultado", "0"), ("Combinación", 26, "texto", "@"), ("ΣQ·FC (t)", 9, "resultado", "0.00"),
           ("ex (cm)", 10, "resultado", "0.0"), ("ey (cm)", 10, "resultado", "0.0"), ("B' (m)", 10, "resultado", "0.000"),
           ("L' (m)", 10, "resultado", "0.000"), ("ΣQ·FC/A' (t/m²)", 10, "resultado", "0.00"), ("r (t/m²)", 10, "resultado", "0.00"),
           ("D/C capacidad", 11, "resultado", "0.000"), ("D/C con FC = 0.9", 9, "resultado", "0.000"),
           ("e/(B/6) máx.", 9, "resultado", "0.000"), ("qmáx rígido (t/m²)", 9, "resultado", "0.00"),
           ("En contacto (%)", 9, "resultado", "0.0"), ("vu/vcR punzonam.", 9, "resultado", "0.000"),
           ("Mu en x (t·m)", 9, "resultado", "0.00"), ("Mu en y (t·m)", 9, "resultado", "0.00"),
           ("Vu en x (t)", 9, "resultado", "0.00"), ("Vu en y (t)", 9, "resultado", "0.00"),
           ("D/C desliza-miento", 9, "resultado", "0.000")]
trd = TablaEnHoja(lb, hc, fila_res_d, 2, COLS_RD, ND, titulo="RESULTADOS DE LAS COMBINACIONES DE DISEÑO")
fila_s = trd.ultima + 2
COLS_S = [("No.", 5, "resultado", "0"), ("Combinación", 26, "dato", "@"), ("P (t)", 9, "dato", "0.00"),
          ("Mx (t·m)", 10, "dato", "0.00"), ("My (t·m)", 10, "dato", "0.00"), ("Vx (t)", 10, "dato", "0.00"),
          ("Vy (t)", 10, "dato", "0.00"), ("ΣQ (t)", 10, "resultado", "0.00"), ("ex (cm)", 10, "resultado", "0.0"),
          ("ey (cm)", 11, "resultado", "0.0"), ("qmáx rígido (t/m²)", 9, "resultado", "0.00"),
          ("qmín rígido (t/m²)", 9, "resultado", "0.00"), ("En contacto (%)", 9, "resultado", "0.0"),
          ("q media (t/m²)", 9, "resultado", "0.00"), ("qmáx/qa", 9, "resultado", "0.000")]
ts = TablaEnHoja(lb, hc, fila_s, 2, COLS_S, NS, titulo="COMBINACIONES DE SERVICIO (factor de carga 1) Y SUS PRESIONES")
fila_nota_c = ts.ultima + 2
hc.poner(fila_nota_c, 2, "qmáx rígido: la zapata rígida sobre un suelo que no toma tensión (comentario de NTC-Concreto 9.3.2.5); "
                         "resuelto por casos —núcleo central, triángulo, trapecio y pentágono— como el método rígido del motor. "
                         "ΣQ·FC/A': la presión con el área efectiva que pide NTC-Cimentaciones 3.4.2.3.7 contra r (3.4.2.1). "
                         "vu/vcR: la sección crítica de punzonamiento que rige en esa combinación.", estilo=s_nota)
hc.combinar(fila_nota_c, 2, fila_nota_c, 2 + len(COLS_RD) - 1)
hc.combinar(1, 2, 1, 2 + len(COLS_RD) - 1)
hc.combinar(2, 2, 2, 2 + len(COLS_RD) - 1)
hc.alto(fila_nota_c, 36)
hc.area_impresion = [(1, 1, fila_nota_c, 2 + len(COLS_RD))]
hc.filas_titulo = (1, 2)
hc.condicional_cumple(1, 2, fila_nota_c, 2 + len(COLS_RD) - 1)

# Datos de ejemplo: un edificio de concreto de cuatro niveles en Oaxaca; columna interior de 40 × 60.
# Gravitacional 1.3CM + 1.5CV y las ocho esquinas de 1.1(CM + CVa) ± Sx ± 0.3Sy ± ... (NTC-Criterios).
EJ_D = [
    ("1.3CM+1.5CV", "NO", 1.3, 148.0, 2.1, -1.4, 0.6, -0.4, ""),
    ("1.1(CM+CVa)+Sx+0.3Sy", "SI", 1.1, 118.0, 3.4, 16.5, 4.2, 1.1, 102.0),
    ("1.1(CM+CVa)+Sx-0.3Sy", "SI", 1.1, 112.0, -1.9, 16.1, 4.0, -1.3, 96.0),
    ("1.1(CM+CVa)-Sx+0.3Sy", "SI", 1.1, 104.0, 3.0, -17.2, -4.4, 1.0, 88.0),
    ("1.1(CM+CVa)-Sx-0.3Sy", "SI", 1.1, 98.0, -2.3, -17.6, -4.6, -1.2, 82.0),
    ("1.1(CM+CVa)+0.3Sx+Sy", "SI", 1.1, 116.0, 11.8, 4.6, 1.3, 3.6, 100.0),
    ("1.1(CM+CVa)-0.3Sx+Sy", "SI", 1.1, 110.0, 11.4, -5.6, -1.5, 3.5, 94.0),
    ("1.1(CM+CVa)+0.3Sx-Sy", "SI", 1.1, 106.0, -10.6, 5.0, 1.4, -3.4, 90.0),
    ("1.1(CM+CVa)-0.3Sx-Sy", "SI", 1.1, 100.0, -11.0, -5.2, -1.6, -3.5, 84.0),
]
EJ_S = [
    ("CM+CV", 108.0, 1.5, -1.0, 0.4, -0.3),
    ("CM+CVa+Sx/Q'", 104.0, 1.6, 6.4, 1.6, 0.4),
    ("CM+CVa+Sy/Q'", 104.0, 4.8, 1.2, 0.4, 1.4),
]
for i in range(ND):
    td.poner(i, 0, formula=f"{i + 1}")
    fila = EJ_D[i] if i < len(EJ_D) else ("", "", "", "", "", "", "", "", "")
    for j, v in enumerate(fila):
        td.poner(i, 1 + j, v if v != "" else None)
    hc.lista(td.primera + i, td.col0 + 2, ["NO", "SI"])
for i in range(NS):
    ts.poner(i, 0, formula=f"{i + 1}")
    fila = EJ_S[i] if i < len(EJ_S) else ("", "", "", "", "", "")
    for j, v in enumerate(fila):
        ts.poner(i, 1 + j, v if v != "" else None)

lb.nombre(N("cd_nombre"), rango(HCOMB, td.primera, td.col0 + 1, td.ultima, td.col0 + 1))
lb.nombre(N("cs_nombre"), rango(HCOMB, ts.primera, ts.col0 + 1, ts.ultima, ts.col0 + 1))

# ================================================================================== hoja principal
h.resumen([
    ("Zapata =", N("tx_zapata")),
    ("Presiones en el terreno =", N("tx_terreno")),
    ("Armado =", N("tx_armado")),
    ("Revisión que gobierna =", N("tx_gobierna")),
])

POSICIONES = ["CENTRAL", "LINDERO +x", "LINDERO -x", "LINDERO +y", "LINDERO -y",
              "ESQUINA +x +y", "ESQUINA +x -y", "ESQUINA -x +y", "ESQUINA -x -y"]
VARILLAS = ["3", "4", "5", "6", "8", "10", "12"]
SINO = ["NO", "SI"]

h.apartado("1. DATOS DE LA ZAPATA Y DE LA COLUMNA")
h.dato("Nombre de la zapata =", "Z-1", nombre="nombre")
h.dato("Posición de la columna en la zapata =", "CENTRAL", nombre="pos", opciones=POSICIONES,
       nota="LINDERO: una cara de la columna al ras de ese borde (colindancia); ESQUINA: al ras de dos bordes")
h.dato("Desplazamiento de la columna en x (dirección sin colindancia), x0 =", 0, "cm", formato="0.0", nombre="x0",
       nota="Del centro de la zapata al centro de la columna; + hacia +x")
h.dato("Desplazamiento de la columna en y (dirección sin colindancia), y0 =", 0, "cm", formato="0.0", nombre="y0")
h.dato("Forma de la columna =", "RECTANGULAR", nombre="forma", opciones=["RECTANGULAR", "CIRCULAR"],
       nota="Circular: secciones de flexión a 0.4D del centro y punzonamiento con el cuadrado de igual área (9.4.9.3.2)")
h.dato("Lado de la columna en x, cx =", 40, "cm", formato="0.0", nombre="cx", nota="El diámetro D si es circular")
h.dato("Lado de la columna en y, cy =", 60, "cm", formato="0.0", nombre="cy", nota="No se usa si es circular")
h.dato("Lado de la zapata en x, B =", 2.60, "m", formato="0.00", nombre="B")
h.dato("Lado de la zapata en y, L =", 2.90, "m", formato="0.00", nombre="L")
h.dato("Peralte total de la zapata, h =", 60, "cm", formato="0.0", nombre="h")
h.dato("Profundidad de desplante, Df =", 1.50, "m", formato="0.00", nombre="Df", nota="Del nivel del terreno al fondo de la zapata")
h.dato("Altura del punto donde se dan las fuerzas sobre la zapata =", 0, "cm", formato="0.0", nombre="hf",
       nota="0 si ETABS las da en la cara superior de la zapata; el brazo de los cortantes es H = h + esta altura")
h.dato("Recubrimiento libre =", 7.5, "cm", formato="0.0", nombre="rec", nota="Tabla 9.2.2.2: 75 mm en cimentaciones coladas en sitio")
h.dato("Peso volumétrico del concreto =", 2.4, "t/m³", formato="0.00", nombre="gc")
h.dato("Peso volumétrico del relleno sobre la zapata =", 1.6, "t/m³", formato="0.00", nombre="gr",
       nota="Con factor de carga 1 (NTC-Cimentaciones 3.3.1)")
h.dato("Carga permanente sobre el relleno (firme y piso) =", 0.25, "t/m²", formato="0.00", nombre="wp",
       nota="Con el factor de las permanentes de cada combinación")

h.apartado("2. MATERIALES")
h.dato("Concreto de la zapata, f'c =", 250, "kg/cm²", formato="#,##0", nombre="fc", nota="Tabla 2.2.6.3: mínimo 250 kg/cm² en cimentaciones")
h.dato("Concreto de la columna, f'c =", 250, "kg/cm²", formato="#,##0", nombre="fcc", nota="Para su aplastamiento (6.10.3.3.4)")
h.dato("Acero de refuerzo, fy =", 4200, "kg/cm²", formato="#,##0", nombre="fy")

TERRENOS = ["r DE DISEÑO", "CAPACIDAD NETA", "PARÁMETROS DEL SUELO", "PRESIÓN ADMISIBLE"]
h.apartado("3. TERRENO (estudio de mecánica de suelos)")
h.dato("Cómo da el estudio la resistencia del terreno =", "r DE DISEÑO", nombre="terr", opciones=TERRENOS,
       nota="r: ya con FR y pv (3.4.2.1) · capacidad neta: se aplican FR (3.3.3) y pv · parámetros: ecs. 3.4.2.3.2 y 3.4.2.3.3 · admisible: solo contra la presión de servicio")
h.dato("Capacidad de carga de diseño, r =", 30.0, "t/m²", formato="0.00", nombre="r", nota="Capacidad de carga unitaria reducida (NTC-Cimentaciones 3.4.2.1)")
h.dato("Capacidad de carga última neta, qn =", 60.0, "t/m²", formato="0.00", nombre="qn", nota="Con «CAPACIDAD NETA»: r = FR·qn + pv (3.3.4)")
h.dato("Zona geotécnica =", "I", nombre="zona", opciones=["I", "II", "III"],
       nota="FR = 0.35 en la zona I y en las de colindancia con Df < 5 m; 0.65 en las demás (3.3.3)")
h.dato("Peso volumétrico del suelo sobre el desplante, γm =", 1.6, "t/m³", formato="0.00", nombre="gs", nota="Para pv = γm·Df")
h.dato("Suelo bajo el desplante (con «PARÁMETROS») =", "FRICCIONANTE", nombre="suelo", opciones=["COHESIVO", "FRICCIONANTE"],
       nota="3.4.2.3.1: puramente cohesivo o puramente friccionante")
h.dato("Cohesión aparente, cu =", 4.0, "t/m²", formato="0.00", nombre="cu", nota="Ensaye no consolidado no drenado (UU)")
h.dato("Ángulo de fricción interna, φ =", 30, "°", formato="0.0", nombre="phi")
h.dato("Peso volumétrico sumergido, γ' =", 0, "t/m³", formato="0.00", nombre="gsum", nota="0: γm − 1")
h.dato("¿Hay nivel freático? =", "NO", nombre="hnaf", opciones=SINO, nota="En la posición más desfavorable durante la vida útil (3.4.2.3.5)")
h.dato("Profundidad del nivel freático =", 3.0, "m", formato="0.00", nombre="naf", nota="Desde la superficie")
h.dato("Presión de contacto máxima recomendable (admisible), qa =", 20.0, "t/m²", formato="0.00", nombre="qa",
       nota="Con «PRESIÓN ADMISIBLE»: se compara con la presión de servicio (comentario de 3.4.2)")
h.dato("Módulo de elasticidad del suelo, E =", 1500, "t/m²", formato="#,##0", nombre="Es", nota="0: no se calcula el asentamiento")
h.dato("Relación de Poisson del suelo, ν =", 0.35, formato="0.00", nombre="nu")
h.dato("¿Construcción colindante? =", "NO", nombre="colin", opciones=SINO, nota="Para el asentamiento máximo de la tabla 3.1.1.2.2.3")
h.dato("Coeficiente de fricción zapata–suelo, μ =", 0.45, formato="0.00", nombre="mus", nota="Del estudio; 0: no se revisa el deslizamiento")
h.dato("¿Elemento aislado que no forma marco? =", "NO", nombre="aislado", opciones=SINO,
       nota="Pedestal o muro de contención: se revisan volteo (tercio medio) y deslizamiento (NTC-Concreto 9.4.5)")

h.apartado("4. ARMADO")
h.dato("Parrilla inferior, varillas paralelas a x: varilla # =", 5, formato="0", nombre="nbx", opciones=VARILLAS, nota="Resisten la flexión en x")
h.dato("Parrilla inferior, separación de las varillas en x, sx =", 15, "cm", formato="0.0", nombre="sx")
h.dato("Parrilla inferior, varillas paralelas a y: varilla # =", 5, formato="0", nombre="nby", opciones=VARILLAS)
h.dato("Parrilla inferior, separación de las varillas en y, sy =", 15, "cm", formato="0.0", nombre="sy")
h.dato("Varillas de la capa de abajo (la exterior) =", "X", nombre="capa", opciones=["X", "Y"],
       nota="Las de la otra dirección van encima y su peralte es una varilla menor")
h.dato("¿Lleva parrilla superior? =", "NO", nombre="sup", opciones=SINO, nota="Si el momento negativo pasa de lo que resiste el concreto simple (12.5.2.1)")
h.dato("Parrilla superior paralela a x: varilla # =", 4, formato="0", nombre="nbsx", opciones=VARILLAS)
h.dato("Parrilla superior paralela a x: separación =", 20, "cm", formato="0.0", nombre="ssx")
h.dato("Parrilla superior paralela a y: varilla # =", 4, formato="0", nombre="nbsy", opciones=VARILLAS)
h.dato("Parrilla superior paralela a y: separación =", 20, "cm", formato="0.0", nombre="ssy")
h.dato("Varillas de la columna que bajan a la zapata (espigas), número =", 10, formato="0", nombre="nesp",
       nota="Las varillas de la columna prolongadas hasta la parrilla (6.10.3.5.1); 0: sin espigas")
h.dato("Varillas de la columna, varilla # =", 6, formato="0", nombre="nbesp", opciones=VARILLAS)
h.dato("Junta entre la columna y la zapata =", "SIN RUGOSIDAD", nombre="junta", opciones=["SIN RUGOSIDAD", "RUGOSA 6 mm"],
       nota="Tabla 5.7.2.1: μ = 0.6 sin rugosidad intencional; 1.0 con rugosidad de 6 mm")
h.dato("¿Despreciar el factor de tamaño λs? =", "NO", nombre="nols", opciones=SINO,
       nota="9.3.1.6 lo permite en cimentaciones apoyadas longitudinalmente en el terreno; en zapatas aisladas el motor lo aplica")

h.apartado("5. CARGAS")
h.nota("Las combinaciones de diseño (factorizadas) y de servicio están en la hoja COMBINACIONES, una por renglón, con sus "
       "resultados. Aquí se usan las que rigen cada revisión.")
h.resultado("Combinaciones de diseño =", f'COUNTIF({N("c_act")},1)', formato="0", nombre="nd")
h.resultado("Combinaciones de diseño con equilibrio (las que diseñan el concreto) =", f'COUNTIF({N("c_val")},1)', formato="0", nombre="nval",
            nota="Área efectiva B'·L' > 0 (NTC-Concreto 9.3.2.4)")
h.resultado("Combinaciones de servicio =", f'COUNTIF({N("s_act")},1)', formato="0", nombre="ns")

# ---------------------------------------------------------------------------------- _AUX: constantes internas
# Banderas y constantes en kg y cm que usan las hojas ocultas; lo que un revisor necesita ver va
# también en la hoja principal.
s_aux_enc = es.xf(9, True, relleno=RELLENO_APARTADO)
s_aux = es.xf(8, formato="General")
hax.ancho(1, 46)
hax.ancho(2, 16)
hax.poner(1, 1, "Constantes internas de la hoja ZAPATA AISLADA (kg y cm, como el motor). No se imprime.", estilo=s_aux_enc)
_aux_fila = [3]


def aux(nombre, formula, etiqueta):
    f = _aux_fila[0]
    hax.poner(f, 1, etiqueta, estilo=s_aux)
    hax.poner(f, 2, formula=formula, estilo=s_aux)
    lb.nombre(N(nombre), rango("_AUX", f, 2))
    _aux_fila[0] += 1
    return N(nombre)


aux("circ", f'IF({N("forma")}="CIRCULAR",1,0)', "Columna circular (1) o rectangular (0)")
aux("c1", N("cx"), "Lado 1 de la columna (o diámetro), cm")
aux("c2", f'IF({N("circ")}=1,{N("cx")},{N("cy")})', "Lado 2 de la columna, cm")
aux("lsx", f'IF(OR({N("pos")}="LINDERO +x",{N("pos")}="ESQUINA +x +y",{N("pos")}="ESQUINA +x -y"),1,'
           f'IF(OR({N("pos")}="LINDERO -x",{N("pos")}="ESQUINA -x +y",{N("pos")}="ESQUINA -x -y"),-1,0))',
    "Columna al ras del borde +x (1), −x (−1) o no (0)")
aux("lsy", f'IF(OR({N("pos")}="LINDERO +y",{N("pos")}="ESQUINA +x +y",{N("pos")}="ESQUINA -x +y"),1,'
           f'IF(OR({N("pos")}="LINDERO -y",{N("pos")}="ESQUINA +x -y",{N("pos")}="ESQUINA -x -y"),-1,0))',
    "Columna al ras del borde +y (1), −y (−1) o no (0)")
aux("enx", f'IF(OR({N("xc")}-{N("hx")}<=-{N("Lx")}/2+1,{N("xc")}+{N("hx")}>={N("Lx")}/2-1),1,0)', "Al ras de un borde en x (a menos de 1 cm, como el motor)")
aux("eny", f'IF(OR({N("yc")}-{N("hy")}<=-{N("Ly")}/2+1,{N("yc")}+{N("hy")}>={N("Ly")}/2-1),1,0)', "Al ras de un borde en y")
aux("colind", f'IF({N("tipo")}="CENTRAL",0,1)', "Zapata de colindancia (para el FR de 3.3.3)")
aux("Ak", f'{N("Lx")}*{N("Ly")}', "Área de la zapata, cm²")
aux("gck", f'{N("gc")}/1000', "Peso volumétrico del concreto, kg/cm³")
aux("grk", f'{N("gr")}/1000', "Peso volumétrico del relleno, kg/cm³")
aux("wpu", f'{N("wp")}/10', "Carga sobre el relleno, kg/cm²")
aux("rell", f'MAX(0,{N("Df")}*100-{N("h")})', "Altura del relleno sobre la zapata, cm")
aux("Wzk", f'{N("gck")}*{N("h")}*{N("Ak")}', "Peso de la zapata, kg")
aux("Wrk", f'{N("grk")}*{N("rell")}*MAX(0,{N("Ak")}-{N("Acol")})', "Peso del relleno, kg")
aux("Wpk", f'{N("wpu")}*MAX(0,{N("Ak")}-{N("Acol")})', "Carga sobre el relleno, kg")
aux("Ahu", f'MIN({N("Ak")},{N("Acol")})', "Huella de la columna, cm²: el relleno y el piso no están sobre ella")
aux("Hs", f'MAX(0,{N("Hb")}-{N("h")})', "Brazo de los cortantes hasta la cara superior, cm")
for k, nb in (("x", "nbx"), ("y", "nby"), ("sx", "nbsx"), ("sy", "nbsy"), ("e", "nbesp")):
    aux("db" + k, f'{N(nb)}/8*2.54', f"Diámetro de la varilla {nb}, cm")
    aux("ab" + k, f'PI()*{N("db" + k)}^2/4', f"Área de la varilla {nb}, cm²")
aux("xab", f'IF({N("capa")}="Y",0,1)', "Las varillas paralelas a x van abajo (1)")
aux("dsx", f'IF({N("circ")}=1,0.4*{N("c1")},{N("hx")})', "Del centro de la columna a la sección crítica de flexión en x (tabla 9.4.7.4), cm")
aux("dsy", f'IF({N("circ")}=1,0.4*{N("c1")},{N("hy")})', "Ídem en y, cm")
aux("spx", f'{N("xc")}+{N("dsx")}', "Sección crítica de flexión del lado +x, cm")
aux("smx", f'{N("xc")}-{N("dsx")}', "Sección crítica de flexión del lado −x, cm")
aux("spy", f'{N("yc")}+{N("dsy")}', "Sección crítica de flexión del lado +y, cm")
aux("smy", f'{N("yc")}-{N("dsy")}', "Sección crítica de flexión del lado −y, cm")
# Hay sección de un lado si la zapata sale más allá de la CARA de la columna (como el motor): una circular al ras de
# un borde no tiene volado de ese lado, aunque su sección esté a 0.1D hacia adentro del plano tangente.
aux("espx", f'IF(AND({N("xc")}+{N("hx")}<{N("Lx")}/2-1E-6,{N("spx")}<{N("Lx")}/2-1E-6),1,0)', "Hay volado del lado +x (la cara queda dentro)")
aux("esmx", f'IF(AND({N("xc")}-{N("hx")}>-{N("Lx")}/2+1E-6,{N("smx")}>-{N("Lx")}/2+1E-6),1,0)', "Hay volado del lado −x")
aux("espy", f'IF(AND({N("yc")}+{N("hy")}<{N("Ly")}/2-1E-6,{N("spy")}<{N("Ly")}/2-1E-6),1,0)', "Hay volado del lado +y")
aux("esmy", f'IF(AND({N("yc")}-{N("hy")}>-{N("Ly")}/2+1E-6,{N("smy")}>-{N("Ly")}/2+1E-6),1,0)', "Hay volado del lado −y")
aux("evpx", f'IF(AND({N("espx")}=1,{N("Lx")}/2-{N("spx")}>{N("dx")}+1E-6),1,0)', "Sección de cortante a d del lado +x (volado > d)")
aux("evmx", f'IF(AND({N("esmx")}=1,{N("smx")}+{N("Lx")}/2>{N("dx")}+1E-6),1,0)', "Ídem −x")
aux("evpy", f'IF(AND({N("espy")}=1,{N("Ly")}/2-{N("spy")}>{N("dy")}+1E-6),1,0)', "Ídem +y")
aux("evmy", f'IF(AND({N("esmy")}=1,{N("smy")}+{N("Ly")}/2>{N("dy")}+1E-6),1,0)', "Ídem −y")
aux("permite", f'IF({N("terr")}="PRESIÓN ADMISIBLE",0,1)', "El dato del terreno permite revisar la falla (3.4.2.1)")
aux("FRt", f'IF(OR({N("zona")}="I",AND({N("colind")}=1,{N("Df")}*100<500)),0.35,0.65)', "FR de la capacidad de carga (NTC-Cimentaciones 3.3.3)")
aux("dfk", f'{N("Df")}*100', "Desplante, cm")
aux("gmk", f'{N("gs")}/1000', "γm, kg/cm³")
aux("gsk", f'IF({N("gsum")}>0,{N("gsum")},MAX(0,{N("gs")}-1))/1000', "γ' sumergido, kg/cm³")
aux("nafk", f'IF({N("hnaf")}="SI",{N("naf")}*100,1E+30)', "Profundidad del nivel freático, cm (1E30: no hay)")
aux("pv", f'IF({N("nafk")}<{N("dfk")},{N("gmk")}*{N("nafk")}+({N("gsk")}+0.001)*({N("dfk")}-{N("nafk")}),{N("gmk")}*{N("dfk")})',
    "pv, presión vertical total al desplante, kg/cm² (3.4.2.3.2)")
aux("pve", f'{N("pv")}-IF({N("nafk")}<{N("dfk")},0.001*({N("dfk")}-{N("nafk")}),0)', "p̄v, presión vertical efectiva, kg/cm²")
aux("pvn", f'{N("gmk")}*{N("dfk")}', "pv = γ·Df para la capacidad neta, kg/cm²")
aux("tanp", f'TAN(RADIANS({N("phi")}))', "tan φ")
aux("nq0", f'EXP(PI()*{N("tanp")})*TAN(PI()/4+RADIANS({N("phi")})/2)^2', "Nq sin corregir (ec. 3.4.2.3.3c)")
aux("cuk", f'{N("cu")}/10', "cu, kg/cm²")
aux("fpp", f'0.85*{N("fc")}', "f''c = 0.85f'c, kg/cm² (3.6.1)")
aux("b1", f'IF({N("fc")}<=300,0.85,MAX(0.65,1.05-{N("fc")}/1400))', "β1 (ec. 3.6.1)")
aux("ety", f'IF(ABS({N("fy")}-4200)<1,0.002,{N("fy")}/2000000)', "εty (3.8.2.4: 0.002 en el Grado 42)")
aux("rfc", f'SQRT(MIN({N("fc")},1000))', "√f'c para cortante (5.5.2.4.1)")
aux("rfd", f'SQRT(MIN({N("fc")},700))', "√f'c para desarrollo (14.4.1.4)")
aux("psig", f'IF({N("fy")}<=5200+1E-6,1,IF({N("fy")}<=5600+1E-6,1.15,1.3))', "ψg (tabla 14.4.2.6)")
aux("hxp", f'IF({N("circ")}=1,{N("c1")}*SQRT(PI())/4,{N("hx")})', "Medio lado de la huella de punzonamiento en x (circular: el cuadrado de igual área), cm")
aux("hyp", f'IF({N("circ")}=1,{N("c1")}*SQRT(PI())/4,{N("hy")})', "Ídem en y, cm")
aux("cx0", f'{N("xc")}-{N("hxp")}-{N("d")}/2', "Sección a d/2: x mínima, cm")
aux("cx1", f'{N("xc")}+{N("hxp")}+{N("d")}/2', "Sección a d/2: x máxima, cm")
aux("cy0", f'{N("yc")}-{N("hyp")}-{N("d")}/2', "Sección a d/2: y mínima, cm")
aux("cy1", f'{N("yc")}+{N("hyp")}+{N("d")}/2', "Sección a d/2: y máxima, cm")
aux("fxm", f'IF(AND({N("cx0")}>-{N("Lx")}/2+1E-6,{N("cx0")}+{N("Lx")}/2<={N("d")}/2),1,0)', "La sección se lleva al borde −x (a no más de d/2 de él)")
aux("fxp", f'IF(AND({N("cx1")}<{N("Lx")}/2-1E-6,{N("Lx")}/2-{N("cx1")}<={N("d")}/2),1,0)', "Ídem +x")
aux("fym", f'IF(AND({N("cy0")}>-{N("Ly")}/2+1E-6,{N("cy0")}+{N("Ly")}/2<={N("d")}/2),1,0)', "Ídem −y")
aux("fyp", f'IF(AND({N("cy1")}<{N("Ly")}/2-1E-6,{N("Ly")}/2-{N("cy1")}<={N("d")}/2),1,0)', "Ídem +y")
aux("muj", f'IF({N("junta")}="RUGOSA 6 mm",1,0.6)', "μ de la junta (tabla 5.7.2.1)")
aux("Aesp", f'{N("nesp")}*{N("abe")}', "Área de las espigas, cm²")
aux("haysup", f'IF({N("sup")}="SI",1,0)', "Lleva parrilla superior")

# ---------------------------------------------------------------------------------- 6. geometría (visible)
h.apartado("6. GEOMETRÍA, PESOS Y PERALTES")
h.resultado("Lado de la zapata en x, Lx = 100·B =", f'{N("B")}*100', "cm", formato="0.0", nombre="Lx")
h.resultado("Lado de la zapata en y, Ly = 100·L =", f'{N("L")}*100', "cm", formato="0.0", nombre="Ly")
h.resultado("Medio ancho de la columna en x, hx =", f'{N("c1")}/2', "cm", formato="0.00", nombre="hx")
h.resultado("Medio ancho de la columna en y, hy =", f'{N("c2")}/2', "cm", formato="0.00", nombre="hy")
h.resultado("Centro de la columna respecto al centro de la zapata, xc =", f'IF({N("lsx")}<>0,{N("lsx")}*({N("Lx")}/2-{N("hx")}),{N("x0")})',
            "cm", formato="0.00", nombre="xc", nota="Al ras del borde: xc = ±(Lx/2 − hx)")
h.resultado("Centro de la columna respecto al centro de la zapata, yc =", f'IF({N("lsy")}<>0,{N("lsy")}*({N("Ly")}/2-{N("hy")}),{N("y0")})',
            "cm", formato="0.00", nombre="yc")
h.resultado("Tipo de zapata =", f'IF(AND({N("enx")}=1,{N("eny")}=1),"ESQUINA",IF(OR({N("enx")}=1,{N("eny")}=1),"LINDERO","CENTRAL"))',
            nombre="tipo", texto=True, destacado=True, nota="Como el motor: con una cara al ras de un borde (a menos de 1 cm) es de lindero; de dos, de esquina")
h.resultado("Área de la zapata, A = B·L =", f'{N("B")}*{N("L")}', "m²", formato="0.000", nombre="Am2")
h.resultado("Área de la columna, Ac =", f'IF({N("circ")}=1,PI()*{N("c1")}^2/4,{N("c1")}*{N("c2")})', "cm²", formato="#,##0", nombre="Acol")
h.resultado("Peso de la zapata, Wz = γc·h·A =", f'{N("Wzk")}/1000', "t", formato="0.00", nombre="Wz", nota="Con el factor de las permanentes de cada combinación")
h.resultado("Peso del relleno, Wr = γr·(Df − h)·(A − Ac) =", f'{N("Wrk")}/1000', "t", formato="0.00", nombre="Wr",
            nota="Factor de carga 1 (NTC-Cimentaciones 3.3.1)")
h.resultado("Carga sobre el relleno, Wp = wp·(A − Ac) =", f'{N("Wpk")}/1000', "t", formato="0.00", nombre="Wpt")
h.resultado("Relleno y carga que no hay sobre la columna, γr·(Df − h)·Ac y wp·Ac =",
            f'FIXED({N("grk")}*{N("rell")}*{N("Ahu")}/1000,3,TRUE)&" t y "&FIXED({N("wpu")}*{N("Ahu")}/1000,3,TRUE)&" t"', texto=True,
            nombre="huecos", nota="En el cuerpo libre la columna entra con P − Δ, Δ = (γr·(Df − h) + FC·wp)·Ac: los pesos uniformes van en toda el área")
h.resultado("Brazo de los cortantes hasta el fondo, H = h + altura de las fuerzas =", f'{N("h")}+{N("hf")}', "cm", formato="0.0", nombre="Hb",
            nota="M en el fondo = M + V·H + (P − Δ)·(posición de la columna): el cortante de la base no se descarta")
h.resultado("Peralte efectivo de las varillas en x, dx =", f'IF({N("xab")}=1,{N("h")}-{N("rec")}-{N("dbx")}/2,{N("h")}-{N("rec")}-{N("dby")}-{N("dbx")}/2)',
            "cm", formato="0.00", nombre="dx", nota="La capa de abajo: h − r − db/2; la de encima: una varilla menos")
h.resultado("Peralte efectivo de las varillas en y, dy =", f'IF({N("xab")}=1,{N("h")}-{N("rec")}-{N("dbx")}-{N("dby")}/2,{N("h")}-{N("rec")}-{N("dby")}/2)',
            "cm", formato="0.00", nombre="dy")
h.resultado("Peralte efectivo promedio, d = (dx + dy)/2 =", f'({N("dx")}+{N("dy")})/2', "cm", formato="0.00", nombre="d", nota="5.6.1.7")
h.resultado("Varillas paralelas a x en el ancho Ly, nx = ⌈(Ly − 2r)/sx⌉ + 1 =", f'ROUNDUP(MAX(0,{N("Ly")}-2*{N("rec")})/{N("sx")}-1E-9,0)+1',
            formato="0", nombre="nx", nota="La separación real no pasa de s")
h.resultado("Acero colocado en x, Asx = nx·ab =", f'{N("nx")}*{N("abx")}', "cm²", formato="0.00", nombre="Asx")
h.resultado("Varillas paralelas a y en el ancho Lx, ny = ⌈(Lx − 2r)/sy⌉ + 1 =", f'ROUNDUP(MAX(0,{N("Lx")}-2*{N("rec")})/{N("sy")}-1E-9,0)+1',
            formato="0", nombre="ny")
h.resultado("Acero colocado en y, Asy = ny·ab =", f'{N("ny")}*{N("aby")}', "cm²", formato="0.00", nombre="Asy")

# ---------------------------------------------------------------------------------- _COMB: cada combinación
# Un renglón por combinación, en kg y cm. Las de diseño diseñan el concreto y revisan la capacidad
# de carga (ΣQ·FC con sus factores, NTC-Cimentaciones 3.3.1); las de servicio dan la presión de
# contacto de servicio y el asentamiento.
hco.poner(1, 1, "Cálculo de cada combinación (kg y cm, como el motor). No se imprime.", estilo=s_aux_enc)
F_D0 = 4                     # primer renglón de diseño
F_S0 = F_D0 + ND + 3         # primer renglón de servicio
PZ_SEC0 = 4                  # _PUNZ: primer renglón de las secciones
PZ_C0 = PZ_SEC0 + NSEC + 3   # _PUNZ: primer renglón de (combinación, sección)


def formula_r(bp, lp, tan):
    """r en kg/cm² para los anchos efectivos bp, lp y la inclinación tan δ (como TerrenoDeCimentacion.Resistencia)."""
    b = f"MAX(1E-9,MIN({bp},{lp}))"
    l_ = f"MAX({bp},{lp})"
    incl = f"(1-{tan})^2"
    # Cohesivo (ec. 3.4.2.3.2): Nc = 5.14(1 + 0.25Df/B + 0.25B/L)(1 − tan δ)², Df/B ≤ 2 y B/L ≤ 1.
    coh = (f'{N("cuk")}*5.14*(1+0.25*MIN({N("dfk")}/{b},2)+0.25*MIN({b}/{l_},1))*{incl}*{N("FRt")}+{N("pv")}')
    # Friccionante (ec. 3.4.2.3.3a): Nq = Nq0(1 + (B/L)tan φ)(1 − tan δ)², Nγ = 2(Nq0 + 1)tan φ(1 − 0.4B/L),
    # γ bajo el desplante con el nivel freático (3.4.2.3.5).
    zz = f'({N("nafk")}-{N("dfk")})'
    gam = f'IF({zz}>={b},{N("gmk")},IF({zz}<=0,{N("gsk")},{N("gsk")}+{zz}/{b}*({N("gmk")}-{N("gsk")})))'
    nq = f'{N("nq0")}*(1+{b}/{l_}*{N("tanp")})*{incl}'
    ng = f'2*({N("nq0")}+1)*{N("tanp")}*(1-0.4*{b}/{l_})'
    fri = f'({N("pve")}*({nq}-1)+{gam}*{b}*{ng}/2)*{N("FRt")}+{N("pv")}'
    par = f'IF({tan}>=1,{N("pv")},IF({N("suelo")}="COHESIVO",{coh},{fri}))'
    return (f'IF({N("terr")}="r DE DISEÑO",{N("r")}/10,IF({N("terr")}="CAPACIDAD NETA",{N("qn")}/10*{N("FRt")}+{N("pvn")},'
            f'IF({N("terr")}="PARÁMETROS DEL SUELO",{par},0)))')


def columnas_rigido(t):
    """
    El método rígido (PresionDeContacto.Lineal) por casos, en coordenadas de la zapata normalizadas
    (el cuadrado unitario, con la esquina más cargada en (1, 1)): la presión en unidades de q0 = P/A.
      1 núcleo central (6e1 + 6e2 ≤ 1): q = q0(1 ± 6e1 ± 6e2), toda en contacto;
      2 triángulo (la resultante a ≤ 1/4 de los dos bordes): catetos 4s y 4t, qmáx = 6q0/(16st);
      3 y 4 trapecio (corta dos lados opuestos): A0/A1 = ρ con (4η−1)ρ² + (4η−2)ρ + 4η−3 = 0 y
        A1 = 4s(1+ρ+ρ²)/((1+ρ²)(1+ρ)); qmáx = 6q0·A1/(A1² + A1A0 + A0²);
      5 pentágono (se levanta una esquina): Newton sobre q = a + bξ + cη con los momentos exactos
        del cuadrado menos el triángulo levantado (la misma iteración que el motor, sin recortes).
    """
    t.col("rq0", "q0 = P/A (kg/cm²)", 'IF({eqr}=1,{PT}/(' + N("Lx") + "*" + N("Ly") + "),0)")
    t.col("re1", "e1 = |ex|/Lx", "ABS({ex})/" + N("Lx"))
    t.col("re2", "e2 = |ey|/Ly", "ABS({ey})/" + N("Ly"))
    t.col("rs", "s = 1/2 − e1", "0.5-{re1}")
    t.col("rt", "t = 1/2 − e2", "0.5-{re2}")
    t.col("rxi", "ξ = 1/2 + e1", "0.5+{re1}")
    t.col("reta", "η = 1/2 + e2", "0.5+{re2}")
    t.col("rhoA", "ρ (trapecio A)", "IF({reta}<=0.75,(-(4*{reta}-2)+SQRT(MAX(0,8*(-6*{reta}^2+6*{reta}-1))))/(2*(4*{reta}-1)),-1)")
    t.col("rA1a", "A1 (trapecio A)", "IF({rhoA}>=0,4*{rs}*(1+{rhoA}+{rhoA}^2)/((1+{rhoA}^2)*(1+{rhoA})),9)")
    t.col("rhoB", "ρ (trapecio B)", "IF({rxi}<=0.75,(-(4*{rxi}-2)+SQRT(MAX(0,8*(-6*{rxi}^2+6*{rxi}-1))))/(2*(4*{rxi}-1)),-1)")
    t.col("rA1b", "A1 (trapecio B)", "IF({rhoB}>=0,4*{rt}*(1+{rhoB}+{rhoB}^2)/((1+{rhoB}^2)*(1+{rhoB})),9)")
    t.col("rcaso", "Caso (0 sin equilibrio; 1 núcleo; 2 triángulo; 3 y 4 trapecio; 5 pentágono)",
          "IF({eqr}=0,0,IF(6*{re1}+6*{re2}<=1+1E-12,1,IF(AND({rs}<=0.25,{rt}<=0.25),2,IF({rA1a}<=1,3,IF({rA1b}<=1,4,5)))))")
    # Pentágono: Newton desde la solución con todo en contacto (b = 12e1, c = 12e2, a = 1 − b/2 − c/2).
    t.col("ra0", "a0", "IF({rcaso}<>5,0,1-6*{re1}-6*{re2})")
    t.col("rb0", "b0", "IF({rcaso}<>5,0,12*{re1})")
    t.col("rc0", "c0", "IF({rcaso}<>5,0,12*{re2})")
    for k in range(1, NIT + 1):
        a, b, c = f"{{ra{k - 1}}}", f"{{rb{k - 1}}}", f"{{rc{k - 1}}}"
        g = "IF({rcaso}<>5,0,"
        t.col(f"ru{k}", f"u{k} = −a/b", g + f"-{a}/{b})")
        t.col(f"rw{k}", f"w{k} = −a/c", g + f"-{a}/{c})")
        u, w = f"{{ru{k}}}", f"{{rw{k}}}"
        t.col(f"mA{k}", f"A{k}", g + f"1-{u}*{w}/2)")
        t.col(f"mSx{k}", f"Sx{k}", g + f"0.5-{u}^2*{w}/6)")
        t.col(f"mSy{k}", f"Sy{k}", g + f"0.5-{u}*{w}^2/6)")
        t.col(f"mIxx{k}", f"Ixx{k}", g + f"1/3-{u}^3*{w}/12)")
        t.col(f"mIyy{k}", f"Iyy{k}", g + f"1/3-{u}*{w}^3/12)")
        t.col(f"mIxy{k}", f"Ixy{k}", g + f"0.25-{u}^2*{w}^2/24)")
        A_, Sx, Sy, Ixx, Iyy, Ixy = (f"{{mA{k}}}", f"{{mSx{k}}}", f"{{mSy{k}}}", f"{{mIxx{k}}}", f"{{mIyy{k}}}", f"{{mIxy{k}}}")
        det = f"({A_}*({Ixx}*{Iyy}-{Ixy}^2)-{Sx}*({Sx}*{Iyy}-{Ixy}*{Sy})+{Sy}*({Sx}*{Ixy}-{Ixx}*{Sy}))"
        t.col(f"mdet{k}", f"det{k}", g + det + ")")
        D = f"{{mdet{k}}}"
        xi, eta = "{rxi}", "{reta}"
        t.col(f"ra{k}", f"a{k}", g + f"(({Ixx}*{Iyy}-{Ixy}^2)-{Sx}*({xi}*{Iyy}-{Ixy}*{eta})+{Sy}*({xi}*{Ixy}-{Ixx}*{eta}))/{D})")
        t.col(f"rb{k}", f"b{k}", g + f"({A_}*({xi}*{Iyy}-{Ixy}*{eta})-({Sx}*{Iyy}-{Ixy}*{Sy})+{Sy}*({Sx}*{eta}-{xi}*{Sy}))/{D})")
        t.col(f"rc{k}", f"c{k}", g + f"({A_}*({Ixx}*{eta}-{xi}*{Ixy})-{Sx}*({Sx}*{eta}-{xi}*{Sy})+({Sx}*{Ixy}-{Ixx}*{Sy}))/{D})")
    aN, bN, cN = f"{{ra{NIT}}}", f"{{rb{NIT}}}", f"{{rc{NIT}}}"
    t.col("rA0a", "A0 (trapecio A)", "{rhoA}*{rA1a}")
    t.col("rA0b", "A0 (trapecio B)", "{rhoB}*{rA1b}")
    t.col("rqmax", "qmáx rígido (kg/cm²)",
          "CHOOSE({rcaso}+1,0,{rq0}*(1+6*{re1}+6*{re2}),{rq0}*6/(16*{rs}*{rt}),"
          "{rq0}*6*{rA1a}/({rA1a}^2+{rA1a}*{rA0a}+{rA0a}^2),{rq0}*6*{rA1b}/({rA1b}^2+{rA1b}*{rA0b}+{rA0b}^2),"
          f"{{rq0}}*({aN}+{bN}+{cN}))")
    t.col("rqmin", "qmín rígido (kg/cm²)", "IF({rcaso}=1,{rq0}*(1-6*{re1}-6*{re2}),0)")
    t.col("rfrac", "Fracción en contacto",
          f"CHOOSE({{rcaso}}+1,0,1,8*{{rs}}*{{rt}},({{rA0a}}+{{rA1a}})/2,({{rA0b}}+{{rA1b}})/2,IF({{rcaso}}=5,1-{aN}*{aN}/({bN}*{cN})/2,0))")


# --- diseño
tD = TablaOculta(lb, hco, F_D0 - 1)
tD.col("act", "Cuenta (1)", 'IF(LEN(TRIM({Nm}))>0,1,0)')
tD.col("sis", "Con sismo (1)", 'IF(AND({act}=1,{Si}="SI"),1,0)')
tD.col("fcp", "FC de las permanentes", 'IF(ISNUMBER({FC}),{FC},1.3)')
tD.col("P", "P (kg)", 'IF({act}=1,N({Pt})*1000,0)')
tD.col("Mx", "Mx (kg·cm)", 'IF({act}=1,N({Mxt})*100000,0)')
tD.col("My", "My (kg·cm)", 'IF({act}=1,N({Myt})*100000,0)')
tD.col("Vx", "Vx (kg)", 'IF({act}=1,N({Vxt})*1000,0)')
tD.col("Vy", "Vy (kg)", 'IF({act}=1,N({Vyt})*1000,0)')
tD.col("hpf", "Con P favorable (1)", 'IF(AND({act}=1,ISNUMBER({Pft})),1,0)')
tD.col("pf", "P favorable (kg)", 'IF({hpf}=1,{Pft}*1000,0)')
tD.col("PT", "ΣQ·FC (kg)", '{P}+{fcp}*(' + N("Wzk") + "+" + N("Wpk") + ")+" + N("Wrk"))
tD.col("Pn", "P − Δ: menos el relleno y el piso que desplaza la columna (kg)",
       "{P}-(" + N("grk") + "*" + N("rell") + "+{fcp}*" + N("wpu") + ")*" + N("Ahu"))
tD.col("MxF", "Mx en el fondo (kg·cm)", "{Mx}+{Vy}*" + N("Hb") + "+{Pn}*" + N("yc"))
tD.col("MyF", "My en el fondo (kg·cm)", "{My}+{Vx}*" + N("Hb") + "+{Pn}*" + N("xc"))
tD.col("MxS", "Mx en la cara superior (kg·cm)", "{Mx}+{Vy}*" + N("Hs"))
tD.col("MyS", "My en la cara superior (kg·cm)", "{My}+{Vx}*" + N("Hs"))
tD.col("ex", "ex (cm)", "IF({PT}>0,{MyF}/{PT},0)")
tD.col("ey", "ey (cm)", "IF({PT}>0,{MxF}/{PT},0)")
tD.col("bp", "B' (cm)", N("Lx") + "-2*ABS({ex})")
tD.col("lp", "L' (cm)", N("Ly") + "-2*ABS({ey})")
tD.col("V", "V horizontal (kg)", "SQRT({Vx}^2+{Vy}^2)")
tD.col("tan", "tan δ", "IF({PT}>0,{V}/{PT},1E+300)")
tD.col("eqr", "Equilibrio, método rígido (1)",
       "IF(AND({act}=1,{PT}>0,ABS({ex})<" + N("Lx") + "/2-1E-9,ABS({ey})<" + N("Ly") + "/2-1E-9),1,0)")
tD.col("hay", "Equilibrio con el suelo (1)", "IF(AND({eqr}=1,{bp}>0,{lp}>0),1,0)")
tD.col("val", "Diseña el concreto (1)", "IF(AND({act}=1,{PT}>0,{bp}>0,{lp}>0),1,0)")
tD.col("q", "q = ΣQ·FC/A' (kg/cm²)", "IF({val}=1,{PT}/({bp}*{lp}),0)")
tD.col("xe0", "Área efectiva: x0 (cm)", "IF({ex}>=0,2*{ex}-" + N("Lx") + "/2,-" + N("Lx") + "/2)")
tD.col("xe1", "Área efectiva: x1 (cm)", "{xe0}+{bp}")
tD.col("ye0", "Área efectiva: y0 (cm)", "IF({ey}>=0,2*{ey}-" + N("Ly") + "/2,-" + N("Ly") + "/2)")
tD.col("ye1", "Área efectiva: y1 (cm)", "{ye0}+{lp}")
tD.col("r", "r (kg/cm²)", "IF({hay}=1," + formula_r("{bp}", "{lp}", "{tan}") + ",0)")
tD.col("cap", "ΣQ·FC/A' / r", "IF(AND({hay}=1," + N("permite") + "=1),IF({r}>0,{q}/{r},1E+300),\"\")")
tD.col("totf", "ΣQ con FC = 0.9 (kg)", "{pf}+0.9*" + N("Wzk") + "+" + N("Wrk"))
tD.col("pnf", "P favorable − Δ del relleno (kg)", "{pf}-" + N("grk") + "*" + N("rell") + "*" + N("Ahu"))
tD.col("mxf", "Mx en el fondo, favorable", "{Mx}+{Vy}*" + N("Hb") + "+{pnf}*" + N("yc"))
tD.col("myf", "My en el fondo, favorable", "{My}+{Vx}*" + N("Hb") + "+{pnf}*" + N("xc"))
tD.col("bpf", "B' favorable (cm)", "IF({totf}>0," + N("Lx") + "-2*ABS({myf}/{totf}),-1)")
tD.col("lpf", "L' favorable (cm)", "IF({totf}>0," + N("Ly") + "-2*ABS({mxf}/{totf}),-1)")
tD.col("fchk", "Revisa la favorable (1)", "IF(AND({hay}=1,{hpf}=1," + N("permite") + "=1),1,0)")
tD.col("feq", "Equilibrio favorable (1; 1 si no aplica)", "IF({fchk}=1,IF(AND({bpf}>0,{lpf}>0),1,0),1)")
tD.col("tanf", "tan δ favorable", "IF({totf}>0,{V}/{totf},1E+300)")
tD.col("rf", "r favorable (kg/cm²)", "IF(AND({fchk}=1,{feq}=1)," + formula_r("{bpf}", "{lpf}", "{tanf}") + ",0)")
tD.col("capf", "Capacidad favorable / r", "IF(AND({fchk}=1,{feq}=1),IF({rf}>0,{totf}/({bpf}*{lpf})/{rf},1E+300),\"\")")
tD.col("exc", "máx(ex/(Lx/6), ey/(Ly/6))", "IF({hay}=1,MAX(ABS({ex})/(" + N("Lx") + "/6),ABS({ey})/(" + N("Ly") + "/6)),\"\")")
columnas_rigido(tD)
tD.col("fracv", "Fracción en contacto (con equilibrio)", "IF({hay}=1,{rfrac},\"\")")
tD.col("w", "Peso que gravita (kg/cm²)", "{fcp}*" + N("gck") + "*" + N("h") + "+" + N("grk") + "*" + N("rell") + "+{fcp}*" + N("wpu"))
# Flexión en las caras (9.4.7.4, 9.4.7.6): reacción uniforme en el área efectiva menos el peso que gravita.
Lx, Ly = N("Lx"), N("Ly")
tD.col("mpx", "M cara +x (kg·cm)",
       "IF(AND({val}=1," + N("espx") + "=1),{q}*{lp}*MAX(0,MIN(" + Lx + "/2,{xe1})-MAX(" + N("spx") + ",{xe0}))*((MAX(" + N("spx")
       + ",{xe0})+MIN(" + Lx + "/2,{xe1}))/2-" + N("spx") + ")-{w}*" + Ly + "*(" + Lx + "/2-" + N("spx") + ")^2/2,\"\")")
tD.col("mmx", "M cara −x (kg·cm)",
       "IF(AND({val}=1," + N("esmx") + "=1),{q}*{lp}*MAX(0,MIN(" + N("smx") + ",{xe1})-MAX(-" + Lx + "/2,{xe0}))*(" + N("smx")
       + "-(MAX(-" + Lx + "/2,{xe0})+MIN(" + N("smx") + ",{xe1}))/2)-{w}*" + Ly + "*(" + N("smx") + "+" + Lx + "/2)^2/2,\"\")")
tD.col("mpy", "M cara +y (kg·cm)",
       "IF(AND({val}=1," + N("espy") + "=1),{q}*{bp}*MAX(0,MIN(" + Ly + "/2,{ye1})-MAX(" + N("spy") + ",{ye0}))*((MAX(" + N("spy")
       + ",{ye0})+MIN(" + Ly + "/2,{ye1}))/2-" + N("spy") + ")-{w}*" + Lx + "*(" + Ly + "/2-" + N("spy") + ")^2/2,\"\")")
tD.col("mmy", "M cara −y (kg·cm)",
       "IF(AND({val}=1," + N("esmy") + "=1),{q}*{bp}*MAX(0,MIN(" + N("smy") + ",{ye1})-MAX(-" + Ly + "/2,{ye0}))*(" + N("smy")
       + "-(MAX(-" + Ly + "/2,{ye0})+MIN(" + N("smy") + ",{ye1}))/2)-{w}*" + Lx + "*(" + N("smy") + "+" + Ly + "/2)^2/2,\"\")")
tD.col("mxmax", "M máx en x (kg·cm)", "IF({val}=1,MAX({mpx},{mmx}),\"\")")
tD.col("mxmin", "M mín en x (kg·cm)", "IF({val}=1,MIN({mpx},{mmx}),\"\")")
tD.col("mymax", "M máx en y (kg·cm)", "IF({val}=1,MAX({mpy},{mmy}),\"\")")
tD.col("mymin", "M mín en y (kg·cm)", "IF({val}=1,MIN({mpy},{mmy}),\"\")")
# Cortante en una dirección a d de la cara (9.4.8.2): la fuerza neta más allá de la sección.
tD.col("vpx", "V a d de la cara +x (kg)",
       "IF(AND({val}=1," + N("evpx") + "=1),ABS({q}*{lp}*MAX(0,MIN(" + Lx + "/2,{xe1})-MAX(" + N("spx") + "+" + N("dx") + ",{xe0}))-{w}*"
       + Ly + "*(" + Lx + "/2-(" + N("spx") + "+" + N("dx") + "))),\"\")")
tD.col("vmx", "V a d de la cara −x (kg)",
       "IF(AND({val}=1," + N("evmx") + "=1),ABS({q}*{lp}*MAX(0,MIN(" + N("smx") + "-" + N("dx") + ",{xe1})-MAX(-" + Lx + "/2,{xe0}))-{w}*"
       + Ly + "*((" + N("smx") + "-" + N("dx") + ")+" + Lx + "/2)),\"\")")
tD.col("vpy", "V a d de la cara +y (kg)",
       "IF(AND({val}=1," + N("evpy") + "=1),ABS({q}*{bp}*MAX(0,MIN(" + Ly + "/2,{ye1})-MAX(" + N("spy") + "+" + N("dy") + ",{ye0}))-{w}*"
       + Lx + "*(" + Ly + "/2-(" + N("spy") + "+" + N("dy") + "))),\"\")")
tD.col("vmy", "V a d de la cara −y (kg)",
       "IF(AND({val}=1," + N("evmy") + "=1),ABS({q}*{bp}*MAX(0,MIN(" + N("smy") + "-" + N("dy") + ",{ye1})-MAX(-" + Ly + "/2,{ye0}))-{w}*"
       + Lx + "*((" + N("smy") + "-" + N("dy") + ")+" + Ly + "/2)),\"\")")
tD.col("vx", "Vu en x (kg)", "IF({val}=1,MAX({vpx},{vmx}),\"\")")
tD.col("vy", "Vu en y (kg)", "IF({val}=1,MAX({vpy},{vmy}),\"\")")
tD.col("pz", "vu/vcR de punzonamiento, la peor sección", "MAX({pzr})")
# Transferencia y deslizamiento.
tD.col("pc", "P para la interfaz (kg): todas las combinaciones", "IF({act}=1,{P},\"\")")
tD.col("fric", "Criterio de cortante por fricción (el del motor)",
       "IF({act}=1,{V}/MAX(1E-9," + N("muj") + "*(" + N("Aesp") + "*MIN(" + N("fy") + ",4200)+MAX(0,{P}))),\"\")")
tD.col("fvd", "Fv para deslizamiento (kg)", "IF({hpf}=1,{pf},{P})+0.9*" + N("gck") + "*" + N("h") + "*" + N("Ak") + "+"
       + N("grk") + "*" + N("rell") + "*MAX(0," + N("Ak") + "-" + N("Acol") + ")")
tD.col("capd", "FR·μ·Fv (kg)", "IF({sis}=1,0.8,0.65)*" + N("mus") + "*MAX(0,{fvd})")
tD.col("desl", "V/(FR·μ·Fv)", "IF(AND({act}=1," + N("mus") + ">0),IF({capd}>1E-12,{V}/{capd},IF({V}>1E-12,1E+300,0)),\"\")")


def extra_d(i, f):
    c = lambda j: f"{nombre_de_hoja(HCOMB)}!{td.celda(i, j, True)}"
    r1 = PZ_C0 + i * NSEC
    return {"Nm": c(1), "Si": c(2), "FC": c(3), "Pt": c(4), "Mxt": c(5), "Myt": c(6), "Vxt": c(7), "Vyt": c(8), "Pft": c(9),
            "pzr": f"'_PUNZ'!$ZZ${r1}:$ZZ${r1 + NSEC - 1}"}


FILAS_D = list(range(F_D0, F_D0 + ND))
# --- servicio
hco.poner(F_S0 - 2, 1, "Combinaciones de servicio", estilo=s_aux_enc)
tS = TablaOculta(lb, hco, F_S0 - 1)
tS.col("act", "Cuenta (1)", 'IF(LEN(TRIM({Nm}))>0,1,0)')
tS.col("P", "P (kg)", 'IF({act}=1,N({Pt})*1000,0)')
tS.col("Mx", "Mx (kg·cm)", 'IF({act}=1,N({Mxt})*100000,0)')
tS.col("My", "My (kg·cm)", 'IF({act}=1,N({Myt})*100000,0)')
tS.col("Vx", "Vx (kg)", 'IF({act}=1,N({Vxt})*1000,0)')
tS.col("Vy", "Vy (kg)", 'IF({act}=1,N({Vyt})*1000,0)')
tS.col("PT", "ΣQ (kg), factor 1", "{P}+" + N("Wzk") + "+" + N("Wpk") + "+" + N("Wrk"))
tS.col("Pn", "P − Δ (kg)", "{P}-(" + N("grk") + "*" + N("rell") + "+" + N("wpu") + ")*" + N("Ahu"))
tS.col("MxF", "Mx en el fondo (kg·cm)", "{Mx}+{Vy}*" + N("Hb") + "+{Pn}*" + N("yc"))
tS.col("MyF", "My en el fondo (kg·cm)", "{My}+{Vx}*" + N("Hb") + "+{Pn}*" + N("xc"))
tS.col("ex", "ex (cm)", "IF({PT}>0,{MyF}/{PT},0)")
tS.col("ey", "ey (cm)", "IF({PT}>0,{MxF}/{PT},0)")
tS.col("eqr", "Equilibrio, método rígido (1)",
       "IF(AND({act}=1,{PT}>0,ABS({ex})<" + N("Lx") + "/2-1E-9,ABS({ey})<" + N("Ly") + "/2-1E-9),1,0)")
columnas_rigido(tS)
tS.col("med", "Presión media ΣQ/A (kg/cm²)", "IF({act}=1,{PT}/" + N("Ak") + ",\"\")")
tS.col("adm", "qmáx/qa", "IF(AND({act}=1," + N("permite") + "=0),IF({eqr}=1,{rqmax}/(" + N("qa") + "/10),1E+300),\"\")")


def extra_s(i, f):
    c = lambda j: f"{nombre_de_hoja(HCOMB)}!{ts.celda(i, j, True)}"
    return {"Nm": c(1), "Pt": c(2), "Mxt": c(3), "Myt": c(4), "Vxt": c(5), "Vyt": c(6)}


FILAS_S = list(range(F_S0, F_S0 + NS))

# ---------------------------------------------------------------------------------- _PUNZ: punzonamiento
# Las secciones críticas candidatas (CortanteEnDosDirecciones.Secciones): la de d/2 alrededor de la
# columna recortada por la zapata y, si la columna está a no más de d de un borde, las que llegan a
# ese borde (5.6.3.1.1: el bo mínimo). Luego cada sección en cada combinación (6.7.4.4.2).
hpz.poner(1, 1, "Punzonamiento: secciones críticas y cada sección en cada combinación (kg y cm). No se imprime.", estilo=s_aux_enc)
SECCIONES = [
    ("a d/2 de la columna", None, None, None, None, "1"),
    ("hasta el borde −x", "m", None, None, None, N("fxm")),
    ("hasta el borde +x", None, "p", None, None, N("fxp")),
    ("hasta el borde −y", None, None, "m", None, N("fym")),
    ("hasta el borde +y", None, None, None, "p", N("fyp")),
    ("hasta el borde −x y −y", "m", None, "m", None, f'{N("fxm")}*{N("fym")}'),
    ("hasta el borde −x y +y", "m", None, None, "p", f'{N("fxm")}*{N("fyp")}'),
    ("hasta el borde +x y −y", None, "p", "m", None, f'{N("fxp")}*{N("fym")}'),
    ("hasta el borde +x y +y", None, "p", None, "p", f'{N("fxp")}*{N("fyp")}'),
]
d_ = N("d")
tG = TablaOculta(lb, hpz, PZ_SEC0 - 1)
tG.col("desc", "Sección", '"{dsc}"')
tG.col("fl", "Se revisa (1)", "IF({flag}>0,1,0)")
tG.col("X0", "x0 (cm)", "MAX({px0},-" + Lx + "/2)")
tG.col("X1", "x1 (cm)", "MIN({px1}," + Lx + "/2)")
tG.col("Y0", "y0 (cm)", "MAX({py0},-" + Ly + "/2)")
tG.col("Y1", "y1 (cm)", "MIN({py1}," + Ly + "/2)")
tG.col("sL", "Lado −x (1)", "IF({X0}+" + Lx + "/2>1E-6,1,0)")
tG.col("sR", "Lado +x (1)", "IF(" + Lx + "/2-{X1}>1E-6,1,0)")
tG.col("sB", "Lado −y (1)", "IF({Y0}+" + Ly + "/2>1E-6,1,0)")
tG.col("sT", "Lado +y (1)", "IF(" + Ly + "/2-{Y1}>1E-6,1,0)")
tG.col("nl", "Lados", "{sL}+{sR}+{sB}+{sT}")
tG.col("ok", "Existe (1)", "IF(AND({fl}=1,{X1}-{X0}>1E-9,{Y1}-{Y0}>1E-9,{nl}>0),1,0)")
tG.col("Lh", "Lado en x (cm)", "{X1}-{X0}")
tG.col("Lv", "Lado en y (cm)", "{Y1}-{Y0}")
tG.col("bo", "bo (cm)", "({sL}+{sR})*{Lv}+({sB}+{sT})*{Lh}")
tG.col("al", "αs", "IF({nl}>=4,40,IF({nl}=3,30,20))")
tG.col("Ac", "bo·d (cm²)", "{bo}*" + d_)
tG.col("Xg", "Centroide x (cm)", "IF({bo}>0,({sL}*{Lv}*{X0}+{sR}*{Lv}*{X1}+({sB}+{sT})*{Lh}*({X0}+{X1})/2)/{bo},0)")
tG.col("Yg", "Centroide y (cm)", "IF({bo}>0,({sB}*{Lh}*{Y0}+{sT}*{Lh}*{Y1}+({sL}+{sR})*{Lv}*({Y0}+{Y1})/2)/{bo},0)")
tG.col("xm", "Centro de la región x (cm)", "({X0}+{X1})/2")
tG.col("ym", "Centro de la región y (cm)", "({Y0}+{Y1})/2")
tG.col("Juu", "Jx (cm⁴)", "({sB}+{sT})*(" + d_ + "*{Lh}*(({xm}-{Xg})^2+{Lh}^2/12)+" + d_ + "^3*{Lh}/12)+{sL}*" + d_
       + "*{Lv}*({X0}-{Xg})^2+{sR}*" + d_ + "*{Lv}*({X1}-{Xg})^2")
tG.col("Jww", "Jy (cm⁴)", "({sL}+{sR})*(" + d_ + "*{Lv}*(({ym}-{Yg})^2+{Lv}^2/12)+" + d_ + "^3*{Lv}/12)+{sB}*" + d_
       + "*{Lh}*({Y0}-{Yg})^2+{sT}*" + d_ + "*{Lh}*({Y1}-{Yg})^2")
tG.col("Juw", "Jxy (cm⁴)", d_ + "*{Lh}*({xm}-{Xg})*({sB}*({Y0}-{Yg})+{sT}*({Y1}-{Yg}))+" + d_ + "*{Lv}*({ym}-{Yg})*({sL}*({X0}-{Xg})+{sR}*({X1}-{Xg}))")
tG.col("b1", "b1 (cm)", "IF(OR({sB}+{sT}>0,{sL}*{sR}>0),{Lh},0)")
tG.col("b2", "b2 (cm)", "IF(OR({sL}+{sR}>0,{sB}*{sT}>0),{Lv},0)")
tG.col("g1", "γv para Msc en x", "IF(OR({b1}<=0,{b2}<=0),0.4,1-1/(1+2/3*SQRT({b1}/{b2})))")
tG.col("g2", "γv para Msc en y", "IF(OR({b1}<=0,{b2}<=0),0.4,1-1/(1+2/3*SQRT({b2}/{b1})))")
tG.col("det", "Jx·Jy − Jxy²", "{Juu}*{Jww}-{Juw}^2")
tG.col("dok", "Se puede repartir el momento (1)", "IF({det}>1E-12*{Juu}*{Jww},1,0)")
tG.col("p00", "Esquina (x0, y0)", "IF(OR({sL}=1,{sB}=1),1,0)")
tG.col("p10", "Esquina (x1, y0)", "IF(OR({sR}=1,{sB}=1),1,0)")
tG.col("p11", "Esquina (x1, y1)", "IF(OR({sR}=1,{sT}=1),1,0)")
tG.col("p01", "Esquina (x0, y1)", "IF(OR({sL}=1,{sT}=1),1,0)")
tG.col("u0", "x0 − xg", "{X0}-{Xg}")
tG.col("u1", "x1 − xg", "{X1}-{Xg}")
tG.col("w0", "y0 − yg", "{Y0}-{Yg}")
tG.col("w1", "y1 − yg", "{Y1}-{Yg}")
tG.col("Ar", "Área de la región (cm²)", "{Lh}*{Lv}")
tG.col("tb", "0.5(1 + 2/β)", "0.5*(1+2/MAX(" + N("beta") + ",1))")
tG.col("tc", "0.27(2 + αs·d/bo)", "IF({bo}>0,0.27*(2+{al}*" + d_ + "/{bo}),9)")


def extra_g(k, f):
    dsc, xm_, xp_, ym_, yp_, flag = SECCIONES[k]
    return {"dsc": dsc, "flag": flag,
            "px0": f'-{Lx}/2' if xm_ else N("cx0"), "px1": f'{Lx}/2' if xp_ else N("cx1"),
            "py0": f'-{Ly}/2' if ym_ else N("cy0"), "py1": f'{Ly}/2' if yp_ else N("cy1")}


FILAS_G = list(range(PZ_SEC0, PZ_SEC0 + NSEC))
tG.escribir(FILAS_G, extra_g)

tP = TablaOculta(lb, hpz, PZ_C0 - 1)
tP.col("ci", "Combinación (No.)", "{ci}")
tP.col("sk", "Sección (No.)", "{sk}")
tP.col("vl", "Se revisa (1)", "IF(AND({val}=1,{ok}=1),1,0)")
tP.col("ox0", "Área efectiva dentro: x0", "MAX({X0},{xe0})")
tP.col("ox1", "x1", "MIN({X1},{xe1})")
tP.col("oy0", "y0", "MAX({Y0},{ye0})")
tP.col("oy1", "y1", "MIN({Y1},{ye1})")
tP.col("Aov", "Área con presión dentro (cm²)", "MAX(0,{ox1}-{ox0})*MAX(0,{oy1}-{oy0})")
tP.col("F", "Reacción neta dentro (kg)", "{q}*{Aov}-{w}*{Ar}")
tP.col("bx", "Su momento en x (kg·cm)", "{q}*{Aov}*(({ox0}+{ox1})/2-{Xg})-{w}*{Ar}*({xm}-{Xg})")
tP.col("by", "Su momento en y (kg·cm)", "{q}*{Aov}*(({oy0}+{oy1})/2-{Yg})-{w}*{Ar}*({ym}-{Yg})")
tP.col("vu", "Vu (kg)", "{Pn}-{F}")
tP.col("m1", "Msc en x (kg·cm)", "{MyS}+{Pn}*(" + N("xc") + "-{Xg})-{bx}")
tP.col("m2", "Msc en y (kg·cm)", "{MxS}+{Pn}*(" + N("yc") + "-{Yg})-{by}")
tP.col("lim", "0.2·Vu·d (kg·cm)", "0.2*MAX({vu},0)*" + d_)
tP.col("t1", "γv·Msc en x", "IF(ABS({m1})<={lim},0,{g1}*{m1})")
tP.col("t2", "γv·Msc en y", "IF(ABS({m2})<={lim},0,{g2}*{m2})")
tP.col("dir", "vu = Vu/(bo·d) (kg/cm²)", "IF({ok}=1,MAX({vu},0)/{Ac},0)")
tP.col("aa", "Pendiente en x", "IF({dok}=1,({t1}*{Jww}-{t2}*{Juw})/{det},0)")
tP.col("bb", "Pendiente en y", "IF({dok}=1,({t2}*{Juu}-{t1}*{Juw})/{det},0)")
tP.col("ext", "Por el momento (kg/cm²)",
       "IF(AND({vu}>0,OR({t1}<>0,{t2}<>0),{dok}=1),MAX(IF({p00}=1,{aa}*{u0}+{bb}*{w0},-1E+300),IF({p10}=1,{aa}*{u1}+{bb}*{w0},-1E+300),"
       "IF({p11}=1,{aa}*{u1}+{bb}*{w1},-1E+300),IF({p01}=1,{aa}*{u0}+{bb}*{w1},-1E+300)),0)")
tP.col("vmax", "vu máximo (kg/cm²)", "{dir}+{ext}")
tP.col("FR", "FR", "IF({sis}=1,0.65,0.75)")
tP.col("va", "vcR a) (kg/cm²)", "{FR}*" + N("rfc") + "*" + N("lsp"))
tP.col("vb", "vcR b) (kg/cm²)", "{FR}*{tb}*" + N("rfc") + "*" + N("lsp"))
tP.col("vc", "vcR c) (kg/cm²)", "{FR}*{tc}*" + N("rfc") + "*" + N("lsp"))
tP.col("vcr", "vcR (kg/cm²)", "MIN({va},{vb},{vc})")
tP.col("ratio", "vu/vcR (−1: no se revisa)", "IF({vl}=1,{vmax}/{vcr},-1)")

G_KEYS = ["X0", "X1", "Y0", "Y1", "ok", "Ar", "Xg", "Yg", "xm", "ym", "Ac", "g1", "g2", "dok", "det", "Juu", "Jww", "Juw",
          "p00", "p10", "p11", "p01", "u0", "u1", "w0", "w1", "tb", "tc"]
C_KEYS = ["val", "q", "xe0", "xe1", "ye0", "ye1", "w", "Pn", "MxS", "MyS", "sis"]


def extra_p(n, f):
    i, k = divmod(n, NSEC)
    m = {"ci": str(i + 1), "sk": str(k)}
    for g in G_KEYS:
        m[g] = tG.celda(g, PZ_SEC0 + k)
    for c in C_KEYS:
        m[c] = tD.celda(c, F_D0 + i)
    return m


FILAS_P = list(range(PZ_C0, PZ_C0 + ND * NSEC))
tP.escribir(FILAS_P, extra_p)
PZ_LETRA = letra(tP.letras["ratio"])

# Ahora sí, las combinaciones (ya se sabe dónde queda vu/vcR de cada una).
_extra_d = extra_d


def extra_d2(i, f):
    m = _extra_d(i, f)
    r1 = PZ_C0 + i * NSEC
    m["pzr"] = f"'_PUNZ'!${PZ_LETRA}${r1}:${PZ_LETRA}${r1 + NSEC - 1}"
    return m


tD.escribir(FILAS_D, extra_d2)
tS.escribir(FILAS_S, extra_s)

# Nombres de las columnas que usa la hoja principal: za_c_* (diseño), za_s_* (servicio), za_p_* (punzonamiento).
for k in ("act", "sis", "P", "PT", "ex", "ey", "bp", "lp", "q", "r", "cap", "capf", "feq", "hay", "val", "exc", "rqmax", "rqmin",
          "rfrac", "mxmax", "mxmin", "mymax", "mymin", "vx", "vy", "pz", "pc", "fric", "desl", "V", "xe0", "xe1", "ye0", "ye1",
          "rcaso", "fcp", "w", "totf", "bpf", "lpf", "rf", "fracv"):
    lb.nombre(N("c_" + k), tD.rango(k, F_D0, F_D0 + ND - 1))
for k in ("act", "PT", "ex", "ey", "eqr", "rqmax", "rqmin", "rfrac", "med", "adm"):
    lb.nombre(N("s_" + k), tS.rango(k, F_S0, F_S0 + NS - 1))
for k in ("ci", "sk", "vl", "vu", "m1", "m2", "dir", "vmax", "FR", "va", "vb", "vc", "vcr", "ratio"):
    lb.nombre(N("p_" + k), tP.rango(k, PZ_C0, PZ_C0 + ND * NSEC - 1))
for k in ("desc", "bo", "al", "nl", "b1", "b2", "g1", "g2", "Xg", "Yg", "X0", "X1", "Y0", "Y1", "Juu", "Jww"):
    lb.nombre(N("g_" + k), tG.rango(k, PZ_SEC0, PZ_SEC0 + NSEC - 1))
aux("lsp", f'IF({N("nols")}="SI",1,MIN(1,SQRT(2/(1+0.04*{N("d")}))))', "λs del punzonamiento con d promedio (ec. 5.5.3.2.1.b)")
aux("beta", f'IF({N("circ")}=1,1,MAX({N("c1")},{N("c2")})/MIN({N("c1")},{N("c2")}))', "β = lado largo/lado corto de la columna")

# ---------------------------------------------------------------------------------- 7. planta (gráfica)
h.apartado("7. PLANTA DE LA ZAPATA")
h.nota("La zapata, la columna, el área efectiva B'·L' de la combinación que rige la capacidad de carga (NTC-Cimentaciones "
       "3.4.2.3.7) con su resultante, la sección crítica de punzonamiento que rige (a d/2, 5.6.3.1.1) y las secciones de "
       "cortante a d de las caras (9.4.8.2). Coordenadas en m desde el centro de la zapata.")
FILA_GRAFICA = h.fila
h.espacio(22)
FILA_GRAFICA_FIN = h.fila - 1

# ---------------------------------------------------------------------------------- 8. presiones y capacidad de carga
h.apartado("8. PRESIONES DE CONTACTO Y CAPACIDAD DE CARGA (combinaciones de diseño)")
aux("icap", f'IFERROR(MATCH(MAX({N("c_cap")}),{N("c_cap")},0),0)', "Combinación que rige la capacidad de carga")


def en_cap(col, factor="1", vacio="0"):
    return f'IF({N("icap")}>0,INDEX({N("c_" + col)},{N("icap")})*{factor},{vacio})'


h.resultado("Combinación que rige la capacidad de carga =", f'IF({N("icap")}>0,INDEX({N("cd_nombre")},{N("icap")}),"—")', texto=True,
            nombre="cap_comb", destacado=True)
h.resultado("Carga vertical en el desplante, ΣQ·FC = P + FC·(Wz + Wp) + Wr =", en_cap("PT", "1/1000"), "t", formato="0.00", nombre="cap_PT",
            nota="NTC-Cimentaciones 3.3.1: el relleno con factor de carga 1")
h.resultado("Excentricidad en x, ex = (My + Vx·H + (P − Δ)·xc)/ΣQ·FC =", en_cap("ex"), "cm", formato="0.00", nombre="cap_ex",
            nota="Δ = (γr·(Df − h) + FC·wp)·Ac: el relleno y el piso no están sobre la columna")
h.resultado("Excentricidad en y, ey = (Mx + Vy·H + (P − Δ)·yc)/ΣQ·FC =", en_cap("ey"), "cm", formato="0.00", nombre="cap_ey")
h.resultado("Ancho efectivo, B' = B − 2|ex| =", en_cap("bp", "1/100"), "m", formato="0.000", nombre="cap_bp", nota="NTC-Cimentaciones 3.4.2.3.7")
h.resultado("Largo efectivo, L' = L − 2|ey| =", en_cap("lp", "1/100"), "m", formato="0.000", nombre="cap_lp", nota="3.4.2.3.8")
h.resultado("Presión con el área efectiva, ΣQ·FC/A' =", en_cap("q", "10"), "t/m²", formato="0.00", nombre="cap_q", destacado=True)
h.resultado("Capacidad de carga unitaria reducida, r =", en_cap("r", "10"), "t/m²", formato="0.00", nombre="cap_r",
            nota="Del estudio, o FR·qn + pv (3.3.4), o ecs. 3.4.2.3.2 y 3.4.2.3.3 con B', L', Df y tan δ de la combinación (3.4.2.3.9)")
h.revision("Revisión: Capacidad de carga del terreno, ΣQ·FC/A' < r", f'IF({N("icap")}>0,MAX({N("c_cap")}),0)', nombre="rv_cap",
           estado=f'IF(OR({N("permite")}=0,{N("icap")}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))',
           nota="NTC-Cimentaciones 3.4.2.1 y 3.4.2.3.7 a 3.4.2.3.9 (N/A con presión admisible: revise el servicio)")
h.revision("Revisión: Capacidad de carga con la carga vertical favorable (FC = 0.9)", f'MAX({N("c_capf")})', nombre="rv_capf",
           estado=f'IF(COUNT({N("c_capf")})=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))',
           nota="3.3.2.b: la carga vertical con FC = 0.9 aumenta la excentricidad y la inclinación (columna «P con FC = 0.9»)")
h.revision_si("Revisión: Equilibrio, combinaciones con la resultante fuera de la zapata =",
              f'COUNTIFS({N("c_act")},1,{N("c_hay")},0)+COUNTIF({N("c_feq")},0)', "{C}=0", formato="0", nombre="rv_eq",
              nota="NTC-Cimentaciones 3.4.2.3.7 y NTC-Concreto 9.4.5: sin presión que equilibre la carga la zapata se voltea")
h.revision("Revisión: Excentricidad en el tercio medio, máx(ex/(B/6), ey/(L/6))", f'MAX({N("c_exc")})', nombre="rv_exc",
           estado=f'IF(COUNT({N("c_exc")})=0,"N/A",IF({N("aislado")}="SI",IF({{C}}<=1,"CUMPLE","NO CUMPLE"),IF({{C}}<=1,"CUMPLE","REVISAR")))',
           nota="NTC-Cimentaciones 3.4.2.3.10 («se buscará»); obligatoria como volteo en elementos aislados (NTC-Concreto 9.4.5). REVISAR: aviso")
aux("irig", f'IFERROR(MATCH(MAX({N("c_rqmax")}),{N("c_rqmax")},0),0)', "Combinación con la mayor presión del método rígido")
h.resultado("Presión máxima con el método rígido (la mayor de las combinaciones de diseño), qmáx =", f'MAX({N("c_rqmax")})*10', "t/m²",
            formato="0.00", nombre="rig_qmax", nota="Zapata rígida sobre un suelo sin tensión (comentario de NTC-Concreto 9.3.2.5)")
h.resultado("Combinación de esa presión máxima =", f'IF({N("irig")}>0,INDEX({N("cd_nombre")},{N("irig")}),"—")', texto=True, nombre="rig_comb")
h.resultado("Presión mínima en esa combinación, qmín =", f'IF({N("irig")}>0,INDEX({N("c_rqmin")},{N("irig")})*10,0)', "t/m²", formato="0.00",
            nombre="rig_qmin")
aux("fracmin", f'IF(COUNTIF({N("c_hay")},1)=0,1,MIN({N("c_fracv")}))',
    "Menor fracción en contacto de las combinaciones con equilibrio")
h.revision("Revisión: Toda la zapata en contacto con el suelo (método rígido), menor fracción en contacto",
           f'{N("fracmin")}', nombre="rv_cont", formato='0.0%',
           estado=f'IF(COUNTIF({N("c_hay")},1)=0,"N/A",IF({{C}}>=1-1E-9,"CUMPLE","REVISAR"))',
           nota="Aviso del motor: con parte de la zapata levantada la presión es mayor que la de toda la base (REVISAR: aviso)")
h.revision("Revisión: Deslizamiento, V ≤ FR·μ·Fv", f'IF({N("mus")}>0,MAX({N("c_desl")}),"—")', nombre="rv_desl",
           estado=f'IF({N("mus")}>0,IF({{C}}<=1,"CUMPLE","NO CUMPLE"),IF({N("aislado")}="SI","REVISAR","N/A"))',
           nota="NTC-Concreto 9.4.5 y NTC-Cimentaciones tabla 6.2.1.2: FR = 0.8 con sismo, 0.65 sin él; Fv con FC = 0.9")

# ---------------------------------------------------------------------------------- 9. servicio
h.apartado("9. PRESIONES DE SERVICIO Y ASENTAMIENTO")
aux("isrv", f'IFERROR(MATCH(MAX({N("s_rqmax")}),{N("s_rqmax")},0),0)', "Combinación de servicio con la mayor presión")
h.resultado("Presión de contacto de servicio con el método rígido, qmáx =", f'MAX({N("s_rqmax")})*10', "t/m²", formato="0.00", nombre="srv_qmax",
            destacado=True)
h.resultado("Combinación de servicio que la da =", f'IF({N("isrv")}>0,INDEX({N("cs_nombre")},{N("isrv")}),"—")', texto=True, nombre="srv_comb")
h.revision("Revisión: Presión de servicio contra la presión máxima recomendable, qmáx ≤ qa", f'MAX({N("s_adm")})', nombre="rv_adm",
           estado=f'IF(OR({N("permite")}=1,{N("ns")}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))',
           nota="Comentario de NTC-Cimentaciones 3.4.2: solo con «PRESIÓN ADMISIBLE»; no sustituye la revisión 3.4.2.1")
h.resultado("Presión media de servicio máxima, q0 = ΣQ/A =", f'MAX({N("s_med")})*10', "t/m²", formato="0.00", nombre="srv_q0")
h.resultado("αe = 1.29·log(L/B) + 0.95 =", f'1.29*LOG10(MAX({N("Lx")},{N("Ly")})/MIN({N("Lx")},{N("Ly")}))+0.95', formato="0.000", nombre="alfae")
h.resultado("Asentamiento inmediato, δ = αe·B·(1 − ν²)·q0/E =",
            f'IF({N("Es")}>0,{N("alfae")}*MIN({N("Lx")},{N("Ly")})*(1-{N("nu")}^2)*{N("srv_q0")}/{N("Es")},0)', "cm", formato="0.00",
            nombre="delta", nota="Ec. 3.4.3.2.1 con la presión media de servicio (en t/m² la de E)")
h.resultado("Asentamiento máximo, tabla 3.1.1.2.2.3 =",
            f'IF({N("zona")}="I",IF({N("colin")}="SI",2.5,5),IF({N("colin")}="SI",15,30))', "cm", formato="0.0", nombre="dmax",
            nota="Valor medio en el área de la construcción, no el de una zapata")
h.revision("Revisión: Asentamiento inmediato, δ ≤ δmáx", f'IF({N("dmax")}>0,{N("delta")}/{N("dmax")},0)', nombre="rv_asent",
           estado=f'IF(OR({N("Es")}<=0,{N("ns")}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="NTC-Cimentaciones 3.4.3.2.1")

# ---------------------------------------------------------------------------------- 10. punzonamiento
h.apartado("10. CORTANTE EN DOS DIRECCIONES (PUNZONAMIENTO)")
aux("ipz", f'IF(MAX({N("p_ratio")})<0,0,IFERROR(MATCH(MAX({N("p_ratio")}),{N("p_ratio")},0),0))', "Renglón de _PUNZ que rige el punzonamiento")
aux("pzc", f'IF({N("ipz")}>0,INDEX({N("p_ci")},{N("ipz")}),0)', "Combinación que rige el punzonamiento")
aux("pzs", f'IF({N("ipz")}>0,INDEX({N("p_sk")},{N("ipz")})+1,1)', "Sección que rige el punzonamiento (1 a 9)")


def en_pz(col, factor="1"):
    return f'IF({N("ipz")}>0,INDEX({N("p_" + col)},{N("ipz")})*{factor},0)'


def en_sec(col, factor=None):
    return f'INDEX({N("g_" + col)},{N("pzs")})' + (f"*{factor}" if factor else "")


h.resultado("Combinación que rige =", f'IF({N("pzc")}>0,INDEX({N("cd_nombre")},{N("pzc")}),"—")', texto=True, nombre="pz_comb", destacado=True)
h.resultado("Sección crítica que rige =", f'IF({N("ipz")}>0,{en_sec("desc")},"—")', texto=True, nombre="pz_sec",
            nota="5.6.3.1.1 y 9.4.9.3.1: a d/2 de la columna, recortada por los bordes; o hasta el borde si queda a no más de d/2 de él (el bo mínimo)")
h.resultado("Lados de la sección (4 interior, 3 de borde, 2 de esquina) =", en_sec("nl"), formato="0", nombre="pz_nl")
h.resultado("αs de la tabla 5.6.2.1.1 =", en_sec("al"), formato="0", nombre="pz_al")
h.resultado("Perímetro de la sección crítica, bo =", en_sec("bo"), "cm", formato="0.00", nombre="pz_bo")
h.resultado("Dimensión de la sección crítica en x, b1 =", en_sec("b1"), "cm", formato="0.00", nombre="pz_b1")
h.resultado("Dimensión de la sección crítica en y, b2 =", en_sec("b2"), "cm", formato="0.00", nombre="pz_b2")
h.resultado("β = lado largo/lado corto de la columna =", N("beta"), formato="0.000", nombre="pz_beta")
h.resultado("Fuerza cortante en la sección crítica, Vu = Pu − Δ − reacción neta dentro =", en_pz("vu", "1/1000"), "t", formato="0.00", nombre="pz_V",
            nota="9.4.9.2 y 9.4.7.6: la presión del área efectiva menos el peso de la zapata y del relleno dentro de la sección")
h.resultado("Momento en el centroide de la sección que varía en x, Msc =", en_pz("m1", "1/100000"), "t·m", formato="0.000", nombre="pz_m1",
            nota="El de la columna en la cara superior, más Pu y la reacción por su brazo al centroide")
h.resultado("Momento en el centroide de la sección que varía en y, Msc =", en_pz("m2", "1/100000"), "t·m", formato="0.000", nombre="pz_m2")
h.resultado("γv del momento en x = 1 − 1/(1 + (2/3)√(b1/b2)) =", en_sec("g1"), formato="0.000", nombre="pz_g1", nota="Ecs. 6.7.4.2.2.2 y 6.7.4.4.2.3")
h.resultado("γv del momento en y = 1 − 1/(1 + (2/3)√(b2/b1)) =", en_sec("g2"), formato="0.000", nombre="pz_g2")
h.resultado("Esfuerzo por cortante directo, vu = Vu/(bo·d) =", en_pz("dir"), "kg/cm²", formato="0.000", nombre="pz_vd")
h.resultado("Esfuerzo máximo con la transmisión de momento, vu = Vu/(bo·d) + γv·Msc·c/Jc =", en_pz("vmax"), "kg/cm²", formato="0.000",
            nombre="pz_vmax", destacado=True, nota="6.7.4.4.2; si Msc ≤ 0.2·Vu·d no se considera (ec. 6.7.4.4.2.2)")
h.resultado("Factor de resistencia, FR =", en_pz("FR"), formato="0.00", nombre="pz_FR", nota="Tabla 3.8.2.1: 0.75; 0.65 si la combinación incluye sismo")
h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04d)) ≤ 1 =", N("lsp"), formato="0.000", nombre="pz_ls", nota="Ec. 5.5.3.2.1.b, d en cm")
h.resultado("vcR a) = FR·λs·√f'c =", en_pz("va"), "kg/cm²", formato="0.000", nombre="pz_va", nota="Tabla 5.6.2.1.1")
h.resultado("vcR b) = FR·0.5(1 + 2/β)·λs·√f'c =", en_pz("vb"), "kg/cm²", formato="0.000", nombre="pz_vb")
h.resultado("vcR c) = FR·0.27(2 + αs·d/bo)·λs·√f'c =", en_pz("vc"), "kg/cm²", formato="0.000", nombre="pz_vc")
h.resultado("Resistencia, vcR = la menor de las tres =", en_pz("vcr"), "kg/cm²", formato="0.000", nombre="pz_vcr", destacado=True)
h.revision("Revisión: Cortante en dos direcciones (punzonamiento), vu ≤ vcR", f'IF({N("ipz")}>0,MAX({N("p_ratio")}),0)', nombre="rv_pz",
           estado=f'IF({N("ipz")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="NTC-Concreto 5.6.2.1.1, 6.7.4.4.2 y 9.4.9")


def conteo(n, x0, dx, a, b):
    """Cuántas varillas de una parrilla (posiciones x0 + i·dx, i = 0..n−1) caen en [a, b], con 1E-6 de holgura."""
    lo = f'MAX(0,-INT(-(({a})-1E-6-({x0}))/({dx})))'
    hi = f'MIN(({n})-1,INT((({b})+1E-6-({x0}))/({dx})))'
    return (f'IF(({n})<=1,IF(AND(({x0})>=({a})-1E-6,({x0})<=({b})+1E-6),1,0),MAX(0,{hi}-{lo}+1))')


h.nota("Acero mínimo por cortante en dos direcciones (6.7.6.1.2, al que remite 9.4.7.2): si vu directo pasa de 0.5·FR·λs·√f'c, "
       "en el ancho blosa (la columna más 1.5h a cada lado, hasta el borde) As ≥ 5·vu·blosa·bo/(FR·αs·fy).")
h.resultado("Límite, 0.5·FR·λs·√f'c =", f'0.5*{N("pz_FR")}*{N("lsp")}*{N("rfc")}', "kg/cm²", formato="0.000", nombre="bl_lim")
for dd, ancho, centro, med, nb, ab, nbar in (("x", N("Ly"), N("yc"), N("hy"), "x", N("abx"), N("nx")),
                                             ("y", N("Lx"), N("xc"), N("hx"), "y", N("aby"), N("ny"))):
    bl = N("bl" + dd)
    h.resultado(f"Ancho blosa para las varillas en {dd} =",
                f'2*{med}+MIN(1.5*{N("h")},MAX(0,{centro}-{med}+{ancho}/2))+MIN(1.5*{N("h")},MAX(0,{ancho}/2-{centro}-{med}))', "cm",
                formato="0.0", nombre="bl" + dd)
    h.resultado(f"Acero mínimo en blosa, varillas en {dd} =",
                f'IF(AND({N("ipz")}>0,{N("pz_vd")}>{N("bl_lim")}),5*{N("pz_vd")}*{bl}*{N("pz_bo")}/({N("pz_FR")}*{N("pz_al")}*{N("fy")}),0)',
                "cm²", formato="0.00", nombre="blr" + dd)
    cf = f'MIN(MAX({centro},-{ancho}/2+{bl}/2),{ancho}/2-{bl}/2)'
    x0 = f'-{ancho}/2+{N("rec")}'
    dxp = f'({ancho}-2*{N("rec")})/MAX(1,{nbar}-1)'
    h.resultado(f"Acero colocado en blosa, varillas en {dd} =", f'{conteo(nbar, x0, dxp, cf + "-" + bl + "/2", cf + "+" + bl + "/2")}*{ab}',
                "cm²", formato="0.00", nombre="blc" + dd)
    h.revision(f"Revisión: Acero en blosa por cortante en dos direcciones, varillas en {dd}",
               f'IF({N("blr" + dd)}>0,IF({N("blc" + dd)}>0,{N("blr" + dd)}/{N("blc" + dd)},1E+300),0)', nombre="rv_bl" + dd,
               estado=f'IF({N("blr" + dd)}<=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.6.1.2 (por 9.4.7.2)")


def resistencia_flexion(pre, As, b, d, etiqueta):
    """
    MR de una capa de acero As a la profundidad d en un ancho b (Flexion.Resistencia del motor):
    bloque f''c hasta β1·c (3.6.1), el acero elastoplástico y FR de la tabla 3.8.2.2 según εt.
    Si el acero fluye, c = As·fy/(f''c·b·β1); si no, la raíz de f''c·b·β1·c² + 0.003Es·As·c − 0.003Es·As·d = 0.
    """
    cy = f'({As}*{N("fy")}/({N("fpp")}*{b}*{N("b1")}))'
    k = f'({As}*2000000*0.003)'
    cq = f'(-{k}+SQRT({k}^2+4*{N("fpp")}*{b}*{N("b1")}*{k}*{d}))/(2*{N("fpp")}*{b}*{N("b1")})'
    h.resultado(f"Profundidad del eje neutro, c ({etiqueta}) =",
                f'IF({As}<=0,0,IF(0.003*({d}-{cy})/{cy}>={N("fy")}/2000000,{cy},{cq}))', "cm", formato="0.000", nombre=pre + "c",
                nota="Bloque equivalente f''c = 0.85f'c hasta β1·c (3.6.1)")
    c = N(pre + "c")
    h.resultado(f"Deformación del acero, εt = 0.003(d − c)/c =", f'IF({c}>0,0.003*({d}-{c})/{c},1)', formato="0.00000", nombre=pre + "et")
    et = N(pre + "et")
    h.resultado("Factor de resistencia, FR (tabla 3.8.2.2) =",
                f'IF({et}<={N("ety")},0.65,IF({et}>={N("ety")}+0.003,0.9,0.65+0.25*({et}-{N("ety")})/0.003))', formato="0.000", nombre=pre + "FR",
                nota="0.9 controlada por tensión (εt ≥ εty + 0.003); 0.65 controlada por compresión")
    h.resultado(f"Momento resistente, MR = FR·As·fs·(d − β1c/2) =",
                f'{N(pre + "FR")}*{As}*MIN({N("fy")},2000000*{et})*({d}-{N("b1")}*{c}/2)/100000', "t·m", formato="0.00", nombre=pre + "MR",
                destacado=True, nota="Ec. 5.2.2.1.1.1 con el FR de εt")
    return N(pre + "MR"), et


def flexion(dd, n_sec):
    """Flexión de la dirección dd («x» o «y»): las varillas paralelas a ella, en las caras (tabla 9.4.7.4)."""
    otra = "y" if dd == "x" else "x"
    b = N("Ly") if dd == "x" else N("Lx")
    d = N("d" + dd)
    As = N("As" + dd)
    sep = N("s" + dd)
    db = N("db" + dd)
    nb = N("nb" + dd)
    h.apartado(f"{n_sec}. FLEXIÓN EN {dd.upper()} (varillas paralelas a {dd}, lecho inferior)")
    aux("imu" + dd, f'IFERROR(MATCH(MAX({N("c_m" + dd + "max")}),{N("c_m" + dd + "max")},0),0)', f"Combinación del Mu inferior en {dd}")
    aux("ims" + dd, f'IFERROR(MATCH(MIN({N("c_m" + dd + "min")}),{N("c_m" + dd + "min")},0),0)', f"Combinación del Mu superior en {dd}")
    h.resultado(f"Ancho de la sección, b = L{otra} =", b, "cm", formato="0.0", nombre="b" + dd)
    h.resultado(f"Del centro de la columna a la sección crítica (la cara; 0.4D si es circular) =", N("ds" + dd), "cm", formato="0.00",
                nombre="dc" + dd, nota="Tabla 9.4.7.4: columnas de concreto, en la cara")
    h.resultado(f"Momento que tensa la cara inferior, Mu =", f'MAX(0,MAX({N("c_m" + dd + "max")}))/100000', "t·m", formato="0.00",
                nombre="Mu" + dd, destacado=True, nota="9.4.7.6: la reacción del área efectiva y el peso que gravita en el volado (el mayor de los dos lados)")
    h.resultado("Combinación que lo da =", f'IF(AND({N("imu" + dd)}>0,{N("Mu" + dd)}>0),INDEX({N("cd_nombre")},{N("imu" + dd)}),"—")', texto=True,
                nombre="Muc" + dd)
    h.resultado(f"Momento que tensa la cara superior, Mu− =", f'MAX(0,-MIN({N("c_m" + dd + "min")}))/100000', "t·m", formato="0.00",
                nombre="Ms" + dd, nota="Si el área efectiva no llega al volado, lo carga solo el peso de la zapata y del relleno")
    kk = f'2*{N("Mu" + dd)}*100000/(0.9*{b}*{d}^2*{N("fpp")})'
    h.resultado("Acero que pide Mu, As = (1 − √(1 − 2Mu/(0.9·b·d²·f''c)))·b·d·f''c/fy =",
                f'IF({N("Mu" + dd)}<=0,0,IF({kk}>=1,"NO CABE",(1-SQRT(1-{kk}))*{b}*{d}*{N("fpp")}/{N("fy")}))', "cm²", formato="0.00",
                nombre="Asr" + dd, nota="Ec. 5.2.2.1.1.1 despejada, sección controlada por tensión")
    h.resultado("Acero mínimo, As,mín = 0.0018·b·h =", f'0.0018*{b}*{N("h")}', "cm²", formato="0.00", nombre="Asm" + dd,
                nota="6.7.6.1.1, al que remite 9.4.7.2")
    h.resultado("Acero colocado, As = n·ab =", As, "cm²", formato="0.00", nombre="Asc" + dd)
    mr, et = resistencia_flexion("f" + dd + "_", As, b, d, "parrilla inferior")
    h.revision(f"Revisión: Flexión en la cara, varillas en {dd} (lecho inferior), Mu ≤ MR",
               f'IF({mr}>0,{N("Mu" + dd)}/{mr},IF({N("Mu" + dd)}>0,1E+300,0))', nombre="rv_f" + dd,
               estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="NTC-Concreto 9.4.7.4, 9.4.7.6 y 5.2")
    h.revision(f"Revisión: Acero mínimo por flexión, varillas en {dd}, As ≥ 0.0018·b·h", f'IF({As}>0,{N("Asm" + dd)}/{As},1E+300)',
               nombre="rv_am" + dd, estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.6.1.1 (por 9.4.7.2)")
    h.revision(f"Revisión: Separación de las varillas en {dd}, s ≤ menor(2h; 45 cm)", f'{sep}/MIN(2*{N("h")},45)', nombre="rv_s" + dd,
               estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.7.2.2: en las secciones críticas")
    h.revision(f"Revisión: Sección controlada por tensión, varillas en {dd}, εt ≥ εty + 0.003", f'IF({et}>0,({N("ety")}+0.003)/{et},1E+300)',
               nombre="rv_et" + dd, estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.3.3.1 y tabla 3.8.2.2")
    # Anclaje desde la cara (9.2.5.4): el volado más corto con sección; recta si cabe Ld (14.4.2), si no con doblez (14.4.3).
    vol = f'MIN(IF({N("esp" + dd)}=1,{N("L" + dd)}/2-{N("sp" + dd)},1E+300),IF({N("esm" + dd)}=1,{N("sm" + dd)}+{N("L" + dd)}/2,1E+300))'
    h.resultado("Volado más corto desde la sección crítica =", f'IF({vol}>1E+299,0,{vol})', "cm", formato="0.0", nombre="vol" + dd)
    h.resultado("Longitud disponible para el anclaje = volado − r =", f'MAX(0,{N("vol" + dd)}-{N("rec")})', "cm", formato="0.0", nombre="lan" + dd)
    kld = f'IF({N("rec")}>={db},IF({nb}<=6,6.6,5.3),IF({nb}<=6,4.4,3.5))'
    h.resultado("Longitud de desarrollo recta, Ld = fy·ψg/(k·√f'c)·db ≥ 30 cm =",
                f'MAX(30,{N("fy")}*{N("psig")}/({kld}*{N("rfd")})*{db})', "cm", formato="0.0", nombre="ld" + dd,
                nota="Tabla 14.4.2.4 (k = 6.6 hasta el #6 con recubrimiento ≥ db; 5.3 del #7 en adelante)")
    h.resultado("Longitud con doblez estándar, Ldh = 0.075·fy·ψr/√f'c·db ≥ 8db y 15 cm =",
                f'MAX(0.075*{N("fy")}*IF(AND({N("rec")}>=6.5,{nb}<=11),0.7,1)/{N("rfd")}*{db},8*{db},15)', "cm", formato="0.0",
                nombre="ldh" + dd, nota="14.4.3.1; ψr = 0.7 con recubrimiento lateral ≥ 6.5 cm")
    h.resultado("Anclaje =", f'IF({N("lan" + dd)}>={N("ld" + dd)}-1E-9,"RECTA (cabe Ld)","CON DOBLEZ ESTÁNDAR (no cabe Ld)")', texto=True,
                nombre="anc" + dd)
    h.revision(f"Revisión: Anclaje de las varillas en {dd} desde la cara",
               f'IF({N("lan" + dd)}>0,IF({N("lan" + dd)}>={N("ld" + dd)}-1E-9,{N("ld" + dd)},{N("ldh" + dd)})/{N("lan" + dd)},1E+300)',
               nombre="rv_an" + dd,
               estado=f'IF(OR({N("nval")}=0,{N("Mu" + dd)}<=0,{N("esp" + dd)}+{N("esm" + dd)}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))',
               nota="9.2.5.4, 14.4.2 y 14.4.3: la sección crítica de desarrollo es la de flexión")
    # Momento negativo: concreto simple con h − 5 cm (12.5.2.1.b, 12.4.4, FR = 0.60) o parrilla superior.
    h.resultado("Momento que resiste el concreto simple a tensión, MR = 0.60·1.33√f'c·b(h − 5)²/6 =",
                f'0.6*1.33*SQRT({N("fc")})*{b}*MAX(0,{N("h")}-5)^2/6/100000', "t·m", formato="0.00", nombre="Mcs" + dd,
                nota="12.5.2.1 y 12.4.4 (FR = 0.60, tabla 3.8.2.1)")
    h.resultado("¿Necesita parrilla superior? (Mu− > MR del concreto simple) =", f'IF({N("Ms" + dd)}*100000>{N("Mcs" + dd)}*100000+1E-6,"SI","NO")',
                texto=True, nombre="rs" + dd)
    h.revision(f"Revisión: Momento negativo en {dd} sin parrilla superior, Mu− ≤ MR del concreto simple",
               f'IF(OR({N("nval")}=0,{N("Ms" + dd)}<=0,AND({N("rs" + dd)}="SI",{N("haysup")}=1)),"—",'
               f'IF({N("Mcs" + dd)}>0,{N("Ms" + dd)}/{N("Mcs" + dd)},1E+300))', nombre="rv_ms" + dd,
               estado=f'IF(OR({N("nval")}=0,{N("Ms" + dd)}<=0),"N/A",IF({N("rs" + dd)}="NO","CUMPLE",IF({N("haysup")}=1,"N/A","NO CUMPLE")))',
               nota="Si no cumple, lleva parrilla superior (dato del apartado 4)")
    # Parrilla superior en espejo: la dirección que va abajo en la inferior va en la capa exterior arriba.
    dbs, abs_, ss = N("dbs" + dd), N("abs" + dd), N("ss" + dd)
    dbo = N("dbs" + otra)
    ext = f'{N("xab")}=1' if dd == "x" else f'{N("xab")}=0'
    h.resultado("Parrilla superior: peralte efectivo, d' = h − r − db/2 (− la otra capa) =",
                f'{N("h")}-{N("rec")}-{dbs}/2-IF({ext},0,{dbo})', "cm", formato="0.00", nombre="dsu" + dd)
    h.resultado("Parrilla superior: acero colocado =", f'(ROUNDUP(MAX(0,{b}-2*{N("rec")})/{ss}-1E-9,0)+1)*{abs_}', "cm²", formato="0.00",
                nombre="Asu" + dd)
    mrs, _ = resistencia_flexion("u" + dd + "_", N("Asu" + dd), b, N("dsu" + dd), "parrilla superior")
    na_sup = f'OR({N("nval")}=0,{N("haysup")}=0,{N("rs" + dd)}="NO")'
    h.revision(f"Revisión: Flexión en la cara, varillas en {dd} (lecho superior), Mu− ≤ MR", f'IF({mrs}>0,{N("Ms" + dd)}/{mrs},1E+300)',
               nombre="rv_fs" + dd, estado=f'IF({na_sup},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="9.4.7.4 y 5.2 (solo si la necesita)")
    h.revision(f"Revisión: Acero mínimo de la parrilla superior en {dd}", f'IF({N("Asu" + dd)}>0,{N("Asm" + dd)}/{N("Asu" + dd)},1E+300)',
               nombre="rv_ams" + dd, estado=f'IF({na_sup},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.6.1.1")
    h.revision(f"Revisión: Separación de la parrilla superior en {dd}", f'{ss}/MIN(2*{N("h")},45)', nombre="rv_ss" + dd,
               estado=f'IF({na_sup},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.7.7.2.2")


flexion("x", 11)
flexion("y", 12)

# ---------------------------------------------------------------------------------- 13. cortante en una dirección
h.apartado("13. CORTANTE EN UNA DIRECCIÓN (a d de la cara)")
for dd in ("x", "y"):
    b = N("Ly") if dd == "x" else N("Lx")
    d = N("d" + dd)
    aux("iv" + dd, f'IFERROR(MATCH(MAX({N("c_v" + dd)}),{N("c_v" + dd)},0),0)', f"Combinación del Vu en {dd}")
    hay = f'{N("evp" + dd)}+{N("evm" + dd)}'
    h.resultado(f"Cortante a d de la cara, sección perpendicular a {dd}, Vu =", f'MAX(0,MAX({N("c_v" + dd)}))/1000', "t", formato="0.00",
                nombre="Vu" + dd, destacado=True, nota="9.4.8.2: la reacción neta más allá de la sección a d de la cara")
    h.resultado("Combinación que lo da =", f'IF(AND({N("iv" + dd)}>0,{hay}>0),INDEX({N("cd_nombre")},{N("iv" + dd)}),"—")', texto=True,
                nombre="Vuc" + dd)
    h.resultado("Cuantía, ρ = As/(b·d) =", f'{N("As" + dd)}/({b}*{d})', formato="0.00000", nombre="rho" + dd)
    h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04d)) ≤ 1 =", f'IF({N("nols")}="SI",1,MIN(1,SQRT(2/(1+0.04*{d}))))', formato="0.000",
                nombre="lv" + dd, nota="Ec. 5.5.3.2.1.b (1 si se desprecia por 9.3.1.6)")
    h.resultado("Resistencia, VcR = 0.75·2λs·ρ^(1/3)·√f'c·b·d =",
                f'0.75*2*{N("lv" + dd)}*{N("rho" + dd)}^(1/3)*{N("rfc")}*{b}*{d}/1000', "t", formato="0.00", nombre="VcR" + dd, destacado=True,
                nota="Ec. 5.5.3.2.1.a, sin refuerzo en el alma; FR = 0.75")
    h.revision(f"Revisión: Cortante en una dirección, sección perpendicular a {dd}, Vu ≤ VcR",
               f'IF({N("VcR" + dd)}>0,{N("Vu" + dd)}/{N("VcR" + dd)},0)', nombre="rv_v" + dd,
               estado=f'IF(OR({N("nval")}=0,{hay}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))',
               nota="9.4.8.2 y 5.5.3.2.1 (N/A si el volado no llega a d)")

# ---------------------------------------------------------------------------------- 14. franja central
h.apartado("14. FRANJA CENTRAL DE LAS ZAPATAS RECTANGULARES (9.4.7.8)")
aux("rect", f'IF(ABS({N("Lx")}-{N("Ly")})<1E-6,0,1)', "Zapata rectangular (no cuadrada)")
aux("cey", f'IF({N("Ly")}<{N("Lx")},1,0)', "El lado corto es el de y")
h.resultado("Lado corto, a1 =", f'MIN({N("Lx")},{N("Ly")})', "cm", formato="0.0", nombre="fa1")
h.resultado("Lado largo, a2 =", f'MAX({N("Lx")},{N("Ly")})', "cm", formato="0.0", nombre="fa2")
h.resultado("Varillas paralelas al lado corto (repartidas en el largo) =", f'IF({N("rect")}=0,"—",IF({N("cey")}=1,"las de y","las de x"))',
            texto=True, nombre="fr_dir")
h.resultado("Fracción en la franja central de ancho a1, 2a1/(a1 + a2) =", f'2*{N("fa1")}/({N("fa1")}+{N("fa2")})', formato="0.000", nombre="fr_g")
h.resultado("Acero total requerido en esa dirección, máx(As por flexión; As,mín) =",
            f'IF({N("cey")}=1,MAX(IF(ISNUMBER({N("Asry")}),{N("Asry")},1E+300),{N("Asmy")}),MAX(IF(ISNUMBER({N("Asrx")}),{N("Asrx")},1E+300),{N("Asmx")}))',
            "cm²", formato="0.00", nombre="fr_tot")
cen = f'IF({N("cey")}=1,{N("xc")},{N("yc")})'
c0 = f'MIN(MAX({cen},-{N("fa2")}/2+{N("fa1")}/2),{N("fa2")}/2-{N("fa1")}/2)'
nbar = f'IF({N("cey")}=1,{N("ny")},{N("nx")})'
abar = f'IF({N("cey")}=1,{N("aby")},{N("abx")})'
x0 = f'-{N("fa2")}/2+{N("rec")}'
dxp = f'({N("fa2")}-2*{N("rec")})/MAX(1,{nbar}-1)'
h.resultado("Acero colocado dentro de la franja central =", f'{conteo(nbar, x0, dxp, c0 + "-" + N("fa1") + "/2", c0 + "+" + N("fa1") + "/2")}*{abar}',
            "cm²", formato="0.00", nombre="fr_col", nota="La franja centrada en la columna, recorrida para que quede dentro de la zapata")
h.revision("Revisión: Acero en la franja central, As ≥ 2a1/(a1 + a2)·As total",
           f'IF({N("fr_col")}>0,{N("fr_g")}*{N("fr_tot")}/{N("fr_col")},1E+300)', nombre="rv_fr",
           estado=f'IF(OR({N("rect")}=0,{N("nval")}=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="NTC-Concreto 9.4.7.8 (N/A en zapatas cuadradas)")

# ---------------------------------------------------------------------------------- 15. transferencia en la base
h.apartado("15. TRANSFERENCIA EN LA BASE DE LA COLUMNA (aplastamiento y espigas)")
h.resultado("Área cargada, A1 =", N("Acol"), "cm²", formato="#,##0", nombre="A1")
emax = (f'MIN({N("Lx")}/2-({N("xc")}+{N("hx")}),({N("xc")}-{N("hx")})+{N("Lx")}/2,{N("Ly")}/2-({N("yc")}+{N("hy")}),({N("yc")}-{N("hy")})+{N("Ly")}/2)')
dcen = f'MIN({N("Lx")}/2-{N("xc")},{N("xc")}+{N("Lx")}/2,{N("Ly")}/2-{N("yc")},{N("yc")}+{N("Ly")}/2)'
h.resultado("Desfase de la pirámide 1:2 dentro de la zapata, e = mín(2h; lo que cabe) =",
            f'IF({N("circ")}=1,MAX(0,MIN(2*{N("h")},{dcen}-{N("c1")}/2)),MAX(0,MIN(2*{N("h")},{emax})))', "cm", formato="0.00", nombre="eA2",
            nota="5.9.1.1: la base inferior de la pirámide (o cono) con pendiente 1:2 contenida en el apoyo")
h.resultado("Área A2 =", f'IF({N("circ")}=1,PI()*({N("c1")}/2+{N("eA2")})^2,IF({N("eA2")}<=1E-9,{N("A1")},({N("c1")}+2*{N("eA2")})*({N("c2")}+2*{N("eA2")})))',
            "cm²", formato="#,##0", nombre="A2")
h.resultado("√(A2/A1) ≤ 2 (1 si el apoyo no es más ancho en todos sus lados) =",
            f'IF({N("tipo")}="CENTRAL",MIN(SQRT(MAX({N("A2")},{N("A1")})/{N("A1")}),2),1)', formato="0.000", nombre="rA2",
            nota="Tabla 5.9.1.1: una columna de lindero o de esquina no tiene el aumento")
h.resultado("Aplastamiento en la zapata, FR·√(A2/A1)·0.85f'c·A1 =", f'0.65*{N("rA2")}*0.85*{N("fc")}*{N("A1")}/1000', "t", formato="0.00",
            nombre="BRz", nota="FR = 0.65 (tabla 3.8.2.1)")
h.resultado("Aplastamiento en la columna, FR·0.85f'c·A1 =", f'0.65*0.85*{N("fcc")}*{N("A1")}/1000', "t", formato="0.00", nombre="BRc",
            nota="6.10.3.3.4: rige el menor de los dos concretos")
h.resultado("Resistencia al aplastamiento, BR =", f'MIN({N("BRz")},{N("BRc")})', "t", formato="0.00", nombre="BR", destacado=True)
aux("ipu", f'IFERROR(MATCH(MAX({N("c_pc")}),{N("c_pc")},0),0)', "Combinación de la mayor compresión")
aux("ipt", f'IFERROR(MATCH(MIN({N("c_pc")}),{N("c_pc")},0),0)', "Combinación de la menor P")
h.resultado("Carga axial máxima, Pu =", f'MAX({N("c_pc")})/1000', "t", formato="0.00", nombre="Pumax")
h.resultado("Combinación que la da =", f'IF({N("ipu")}>0,INDEX({N("cd_nombre")},{N("ipu")}),"—")', texto=True, nombre="Puc")
h.resultado("Área de las varillas que cruzan la interfaz, As =", N("Aesp"), "cm²", formato="0.00", nombre="As_esp")
h.revision("Revisión: Compresión en la interfaz columna–zapata, Pu ≤ BR + 0.65·As·fy",
           f'{N("Pumax")}/({N("BR")}+0.65*{N("As_esp")}*{N("fy")}/1000)', nombre="rv_apl",
           estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="5.9.1.1, 6.10.3.1.2.a y 6.10.3.3.4")
h.resultado("Carga axial mínima, Pu,mín =", f'MIN({N("c_pc")})/1000', "t", formato="0.00", nombre="Pumin", nota="Negativa: tensión")
h.revision("Revisión: Tensión en la interfaz, Tu ≤ 0.9·As·fy", f'IF({N("As_esp")}>0,-{N("Pumin")}/(0.9*{N("As_esp")}*{N("fy")}/1000),1E+300)',
           nombre="rv_ten", estado=f'IF(OR({N("nval")}=0,{N("Pumin")}>=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.10.3.1.2.b")
h.revision("Revisión: Acero que cruza la interfaz, As ≥ 0.005·Ag", f'IF({N("As_esp")}>0,0.005*{N("A1")}/{N("As_esp")},1E+300)', nombre="rv_esp",
           estado=f'IF({N("nval")}=0,"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.10.3.4.1")
aux("ifr", f'IFERROR(MATCH(MAX({N("c_fric")}),{N("c_fric")},0),0)', "Combinación del cortante por fricción (el criterio del motor)")
h.resultado("Cortante horizontal en la junta, Vu = √(Vx² + Vy²) =", f'IF({N("ifr")}>0,INDEX({N("c_V")},{N("ifr")}),0)/1000', "t", formato="0.00",
            nombre="Vj", nota="La combinación con mayor V/(μ(As·fy + Nu))")
h.resultado("Compresión que acompaña, Nu =", f'IF({N("ifr")}>0,MAX(0,INDEX({N("c_P")},{N("ifr")})),0)/1000', "t", formato="0.00", nombre="Nuj",
            nota="5.7.2.4")
tope = (f'IF({N("muj")}>=1-1E-9,MIN(0.2*{N("fc")}*{N("A1")},(34+0.08*{N("fc")})*{N("A1")},110*{N("A1")}),MIN(0.2*{N("fc")}*{N("A1")},55*{N("A1")}))')
h.resultado("Resistencia por cortante por fricción, VR = FR·μ·(As·fy + Nu) ≤ FR·tope =",
            f'MIN(0.75*{N("muj")}*({N("As_esp")}*MIN({N("fy")},4200)+{N("Nuj")}*1000),0.75*{tope})/1000', "t", formato="0.00", nombre="VRj",
            nota="6.10.3.3.5, 5.7.2 y tabla 5.7.2.3; fy ≤ 4 200")
h.revision("Revisión: Cortante por fricción en la junta columna–zapata, Vu ≤ VR", f'IF({N("VRj")}>0,{N("Vj")}/{N("VRj")},1E+300)', nombre="rv_fri",
           estado=f'IF(OR({N("nval")}=0,{N("Vj")}<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="6.10.3.3.5 y 5.7.2")
h.resultado("Longitud con doblez a tensión de las espigas, Ldh = 0.075·fy·ψr/√f'c·db =",
            f'MAX(0.075*{N("fy")}*IF({N("nbesp")}<=11,0.7,1)/{N("rfd")}*{N("dbe")},8*{N("dbe")},15)', "cm", formato="0.0", nombre="ldhe",
            nota="14.4.3.1 con el doblez hacia el centro de la columna (9.2.5.6), ψr = 0.7")
h.resultado("Longitud de desarrollo a compresión, Ldc = máx(0.075·fy/√f'c·db; 0.0044·fy·db; 20 cm) =",
            f'MAX(0.075*{N("fy")}/{N("rfd")}*{N("dbe")},0.0044*{N("fy")}*{N("dbe")},20)', "cm", formato="0.0", nombre="ldce",
            nota="14.4.9: recta, el doblez no cuenta a compresión (14.4.1.2)")
h.resultado("Longitud disponible en la zapata = h − r − las dos capas de la parrilla =", f'{N("h")}-{N("rec")}-{N("dbx")}-{N("dby")}', "cm",
            formato="0.0", nombre="ldise")
h.revision("Revisión: Anclaje de las espigas en la zapata, máx(Ldh; Ldc) ≤ disponible",
           f'IF({N("ldise")}>0,MAX({N("ldhe")},{N("ldce")})/{N("ldise")},1E+300)', nombre="rv_ane",
           estado=f'IF(OR({N("nval")}=0,{N("nesp")}<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))', nota="9.2.5.6, 9.2.5.7, 14.4.3.1 y 14.4.9")

# ---------------------------------------------------------------------------------- 16. requisitos generales
h.apartado("16. REQUISITOS GENERALES")
h.revision("Revisión: Concreto de la cimentación, f'c ≥ 250 kg/cm²", f'250/{N("fc")}', nombre="rv_fc", nota="9.2.1.3 y tabla 2.2.6.3")
h.revision("Revisión: Recubrimiento libre ≥ 7.5 cm", f'7.5/{N("rec")}', nombre="rv_rec", nota="Tabla 9.2.2.2: 75 mm en cimentaciones coladas en sitio")
h.revision("Revisión: Peralte efectivo d ≥ 15 cm", f'15/MIN({N("dx")},{N("dy")})', nombre="rv_d", nota="9.4.6.1")

# ---------------------------------------------------------------------------------- 17. textos del resultado
h.apartado("17. TEXTOS DEL RESULTADO")
F2 = lambda x, n=2: f'FIXED({x},{n},TRUE)'
h.resultado("Texto zapata =",
            f'{N("nombre")}&" "&{N("tipo")}&": "&{F2(N("B"))}&" × "&{F2(N("L"))}&" m, h = "&{F2(N("h"), 0)}&" cm, Df = "&{F2(N("Df"))}'
            f'&" m; columna "&IF({N("circ")}=1,"circular D = "&{F2(N("cx"), 0)},{F2(N("cx"), 0)}&" × "&{F2(N("cy"), 0)})&" cm; f\'c "&{F2(N("fc"), 0)}',
            texto=True, nombre="tx_zapata")
h.resultado("Texto terreno =",
            f'IF({N("permite")}=1,"ΣQ·FC/A\' = "&{F2(N("cap_q"))}&" t/m² contra r = "&{F2(N("cap_r"))}&" t/m² ("&{N("cap_comb")}&")",'
            f'"servicio qmáx = "&{F2(N("srv_qmax"))}&" t/m² contra qa = "&{F2(N("qa"))}&" t/m²")'
            f'&" · qmáx rígido = "&{F2(N("rig_qmax"))}&" t/m²; "&{F2(N("fracmin") + "*100", 0)}&" % en contacto"',
            texto=True, nombre="tx_terreno")
h.resultado("Texto armado =",
            f'"Inferior #"&{N("nbx")}&" @ "&{F2(N("sx"), 1)}&" cm en x y #"&{N("nby")}&" @ "&{F2(N("sy"), 1)}&" cm en y (abajo las de "&LOWER({N("capa")})&")"'
            f'&IF({N("haysup")}=1,"; superior #"&{N("nbsx")}&" @ "&{F2(N("ssx"), 1)}&" en x y #"&{N("nbsy")}&" @ "&{F2(N("ssy"), 1)}&" en y","")'
            f'&"; "&{N("nesp")}&" #"&{N("nbesp")}&" de la columna"',
            texto=True, nombre="tx_armado")
h.resultado("Texto revisión que gobierna =", N("gob_txt"), texto=True, nombre="tx_gobierna")
h.finalizar()

# ---------------------------------------------------------------------------------- _AUX: la revisión que gobierna
filas_de = {n: int(r.split("$")[-1]) for n, r in lb.nombres if n.startswith(P + "rv_")}
# No son relaciones D/C (equilibrio y contacto) o casi siempre quedan justas en su límite (f'c, recubrimiento).
fuera = {filas_de[N(k)] for k in ("rv_eq", "rv_cont", "rv_fc", "rv_rec")}
revs = [f for f in h.revisiones if f not in fuera]


def condicion_na(formula):
    """La condición de «N/A» de un estado IF(cond,"N/A",…), o None."""
    if not formula or not formula.startswith("IF("):
        return None
    prof = 0
    for k in range(3, len(formula)):
        ch = formula[k]
        if ch == "(":
            prof += 1
        elif ch == ")":
            prof -= 1
        elif ch == "," and prof == 0:
            return formula[3:k] if formula[k + 1:].startswith('"N/A",') else None
    return None


# En las revisiones que no aplican, «—» en lugar de una D/C sin sentido.
for f in h.revisiones:
    vc, fc_, ec = hm.celdas[(f, 3)]
    _, fd, _ = hm.celdas[(f, 4)]
    cond = condicion_na(fd)
    if cond and fc_ and not fc_.startswith(f"IF({cond},"):
        hm.poner(f, 3, formula=f'IF({cond},"—",{fc_})', estilo=ec)
G0 = 3
hax.ancho(4, 60)
hax.poner(G0 - 1, 4, "Revisiones con su D/C (las N/A y los avisos no cuentan)", estilo=s_aux_enc)
for k, f in enumerate(revs):
    r = G0 + k
    hm_ = nombre_de_hoja(HOJA)
    hax.poner(r, 4, hm.celdas[(f, 2)][0], estilo=s_aux)
    hax.poner(r, 5, formula=f'IF(OR({hm_}!$D${f}="N/A",{hm_}!$D${f}="REVISAR",NOT(ISNUMBER({hm_}!$C${f}))),-1,{hm_}!$C${f})', estilo=s_aux)
lb.nombre(N("gob_rev"), rango("_AUX", G0, 4, G0 + len(revs) - 1, 4))
lb.nombre(N("gob_dc"), rango("_AUX", G0, 5, G0 + len(revs) - 1, 5))
aux("gob_i", f'IF(MAX({N("gob_dc")})<0,0,MATCH(MAX({N("gob_dc")}),{N("gob_dc")},0))', "La revisión de mayor D/C")
aux("gob_txt", f'IF({N("gob_i")}=0,"—","D/C = "&FIXED(MIN(MAX({N("gob_dc")}),999),2,TRUE)&IF(MAX({N("gob_dc")})>1," (NO CUMPLE)","")&" · "&'
               f'SUBSTITUTE(INDEX({N("gob_rev")},{N("gob_i")}),"Revisión: ",""))', "Texto de la revisión que gobierna")

# ---------------------------------------------------------------------------------- _AUX: los puntos de la planta (m)
GX = 8
hax.poner(G0 - 1, GX, "Puntos de la planta, m (gráfica de la hoja ZAPATA AISLADA)", estilo=s_aux_enc)
SERIES = []


def serie_puntos(nombre, puntos, clave, marcador=None, linea=True, ancho=2.0):
    """Escribe una serie (x, y) en dos columnas de _AUX y la registra para la gráfica."""
    c = GX + 2 * len(SERIES)
    hax.poner(G0, c, nombre + " x", estilo=s_aux)
    hax.poner(G0, c + 1, nombre + " y", estilo=s_aux)
    for k, (fx, fy) in enumerate(puntos):
        hax.poner(G0 + 1 + k, c, formula=fx, estilo=s_aux)
        hax.poner(G0 + 1 + k, c + 1, formula=fy, estilo=s_aux)
    f1, f2 = G0 + 1, G0 + len(puntos)
    SERIES.append((nombre, rango("_AUX", f1, c, f2, c), rango("_AUX", f1, c + 1, f2, c + 1), clave, marcador, linea, ancho))


def rectangulo(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)]


B2, L2 = f'{N("B")}/2', f'{N("L")}/2'
serie_puntos("Zapata", rectangulo(f'-{B2}', B2, f'-{L2}', L2), "zapata", ancho=2.25)
# La columna: el rectángulo, o el círculo con 24 lados (los puntos que sobran repiten el último).
col = []
for k in range(25):
    ang = f"RADIANS({15 * k})"
    rx = [f'{N("xc")}-{N("hx")}', f'{N("xc")}+{N("hx")}', f'{N("xc")}+{N("hx")}', f'{N("xc")}-{N("hx")}', f'{N("xc")}-{N("hx")}']
    ry = [f'{N("yc")}-{N("hy")}', f'{N("yc")}-{N("hy")}', f'{N("yc")}+{N("hy")}', f'{N("yc")}+{N("hy")}', f'{N("yc")}-{N("hy")}']
    k5 = min(k, 4)
    col.append((f'IF({N("circ")}=1,{N("xc")}+{N("c1")}/2*COS({ang}),{rx[k5]})/100', f'IF({N("circ")}=1,{N("yc")}+{N("c1")}/2*SIN({ang}),{ry[k5]})/100'))
serie_puntos("Columna", col, "columna", ancho=2.0)
ef = lambda c: f'IF({N("icap")}>0,INDEX({N("c_" + c)},{N("icap")})/100,NA())'
serie_puntos("Área efectiva B'·L' (la que rige)", rectangulo(ef("xe0"), ef("xe1"), ef("ye0"), ef("ye1")), "efectiva", ancho=1.75)
gs = lambda c: f'IF({N("ipz")}>0,INDEX({N("g_" + c)},{N("pzs")})/100,NA())'
serie_puntos("Sección crítica de punzonamiento", rectangulo(gs("X0"), gs("X1"), gs("Y0"), gs("Y1")), "punzonamiento", ancho=1.75)
vx0 = f'MAX(-{N("Lx")}/2,{N("xc")}-{N("dsx")}-{N("dx")})/100'
vx1 = f'MIN({N("Lx")}/2,{N("xc")}+{N("dsx")}+{N("dx")})/100'
vy0 = f'MAX(-{N("Ly")}/2,{N("yc")}-{N("dsy")}-{N("dy")})/100'
vy1 = f'MIN({N("Ly")}/2,{N("yc")}+{N("dsy")}+{N("dy")})/100'
serie_puntos("Secciones de cortante a d de la cara", rectangulo(vx0, vx1, vy0, vy1), "cortante", ancho=1.25)
serie_puntos("Resultante (la que rige)", [(f'IF({N("icap")}>0,INDEX({N("c_ex")},{N("icap")})/100,NA())',
                                           f'IF({N("icap")}>0,INDEX({N("c_ey")},{N("icap")})/100,NA())')], "resultante", marcador="circle", linea=False)

g = Grafica("Planta de la zapata (m)", (FILA_GRAFICA, 2, FILA_GRAFICA_FIN, 3), "x (m)", "y (m)", leyenda="b", formato_x="0.0", formato_y="0.0")
for nombre, rx, ry, clave, marcador, linea, ancho in SERIES:
    g.serie(nombre, rx, ry, color=color(clave), ancho=ancho, marcador=marcador, tamano=7, linea=linea)
hm.grafica(g)
hoja_colores(lb, list(PALETA.values()))

# ---------------------------------------------------------------------------------- COMBINACIONES: los resultados
ACTD = lambda i: tD.celda("act", F_D0 + i)
for i in range(ND):
    f = F_D0 + i
    cD = lambda k: tD.celda(k, f)
    a = ACTD(i)
    trd.poner(i, 0, formula=f"{i + 1}")
    trd.poner(i, 1, formula=f'IF({a}=1,{nombre_de_hoja(HCOMB)}!{td.celda(i, 1, True)},"")')
    vals = [
        f'{cD("PT")}/1000', cD("ex"), cD("ey"), f'IF({cD("hay")}=1,{cD("bp")}/100,"—")', f'IF({cD("hay")}=1,{cD("lp")}/100,"—")',
        f'IF({cD("hay")}=1,{cD("q")}*10,"SIN EQUILIBRIO")', f'IF(AND({cD("hay")}=1,{N("permite")}=1),{cD("r")}*10,"—")',
        f'IF(ISNUMBER({cD("cap")}),{cD("cap")},"—")', f'IF(ISNUMBER({cD("capf")}),{cD("capf")},IF({cD("feq")}=0,"SIN EQUILIBRIO","—"))',
        f'IF(ISNUMBER({cD("exc")}),{cD("exc")},"—")', f'IF({cD("eqr")}=1,{cD("rqmax")}*10,"—")', f'IF({cD("eqr")}=1,{cD("rfrac")}*100,"—")',
        f'IF({cD("pz")}>=0,{cD("pz")},"—")', f'IF({cD("val")}=1,MAX({cD("mxmax")},0)/100000,"—")', f'IF({cD("val")}=1,MAX({cD("mymax")},0)/100000,"—")',
        f'IF(AND({cD("val")}=1,ISNUMBER({cD("vx")})),{cD("vx")}/1000,"—")', f'IF(AND({cD("val")}=1,ISNUMBER({cD("vy")})),{cD("vy")}/1000,"—")',
        f'IF(ISNUMBER({cD("desl")}),{cD("desl")},"—")',
    ]
    for j, v in enumerate(vals):
        trd.poner(i, 2 + j, formula=f'IF({a}=1,{v},"")')
for i in range(NS):
    f = F_S0 + i
    cS = lambda k: tS.celda(k, f)
    a = tS.celda("act", f)
    vals = [f'{cS("PT")}/1000', cS("ex"), cS("ey"), f'IF({cS("eqr")}=1,{cS("rqmax")}*10,"SIN EQUILIBRIO")',
            f'IF({cS("eqr")}=1,{cS("rqmin")}*10,"—")', f'IF({cS("eqr")}=1,{cS("rfrac")}*100,"—")', f'{cS("med")}*10',
            f'IF(ISNUMBER({cS("adm")}),{cS("adm")},"—")']
    for j, v in enumerate(vals):
        ts.poner(i, 7 + j, formula=f'IF({a}=1,{v},"")')
# Las relaciones que pasan de 1 en rojo, como en la hoja principal.
for j in (9, 10, 11, 14, 19):
    for i in range(ND):
        hc.condicional_mayor_que_1(trd.primera + i, trd.col0 + j)
for i in range(NS):
    hc.condicional_mayor_que_1(ts.primera + i, ts.col0 + 14)

# ---------------------------------------------------------------------------------- altos de los renglones
# Los nombres largos (columna B, 54 de ancho, Arial 10) y las notas (columna E, 44, Arial 7) se ajustan
# al texto en varios renglones; el alto del renglón crece para que se lean completos en Excel y en la
# memoria, como en la hoja de la empresa.
combinadas = {(a, b) for a, b, _, _ in hm.combinadas}
for f in range(5, h.ultima + 1):
    if (f, 2) in combinadas:
        continue
    nombre = hm.celdas.get((f, 2), (None,))[0]
    nota = hm.celdas.get((f, 5), (None,))[0]
    lineas_b = math.ceil(len(nombre) / 62) if isinstance(nombre, str) else 1
    lineas_e = math.ceil(len(nota) / 66) if isinstance(nota, str) else 1
    alto = max(16.5, 13.0 * lineas_b + 2, 8.8 * lineas_e + 1.5)
    if alto > hm.altos.get(f, 16.5):
        hm.alto(f, round(alto, 1))

# El estado global de la hoja (lo lee «CALCULAR TODAS LAS ZAPATAS»).
lb.nombre(N("estado"), rango(HOJA, h._resumen[0], 3))

# ================================================================================== ETABS y _FUERZAS
# La hoja ETABS: las zapatas aisladas de las columnas de concreto del modelo de ETABS, una por apoyo, y lo
# que dan ZAPATA AISLADA y COMBINACIONES con cada una. La llenan tres botones de CadLink que no están en el
# libro (el módulo CadLinkZapatas.bas, que CadLink agrega en memoria junto con CadLinkEtabs.bas; en Excel la
# hoja se ve igual, sin los botones): «LEER DE ETABS TODAS LAS ZAPATAS» escribe los datos de cada zapata (B a
# T) y las reacciones de su apoyo en la hoja oculta _FUERZAS; «CALCULAR TODAS LAS ZAPATAS» pasa cada renglón
# por ZAPATA AISLADA y COMBINACIONES y escribe el resumen en las columnas ocultas AF a AN, que las de V a AD
# muestran con fórmulas (así la vista de la hoja como app pinta CUMPLE / NO CUMPLE como en las demás hojas);
# «PROPONER LAS ZAPATAS» escribe en cada renglón sin medidas del usuario B, L, h y la parrilla inferior del
# dimensionamiento automático de CadLink y lo calcula igual. En la columna oculta AO va lo que CadLink escribió
# de B, L, h, sx y sy en cada renglón: así sabe cuáles cambió el usuario (esos no los propone).
# CadLinkZapatas.bas conoce estos renglones y columnas (las constantes de su encabezado) y revisa los
# encabezados antes de escribir: si se mueven aquí, se mueven allá.
HETB = "ETABS"
HFZA = "_FUERZAS"
ETB_TITULO = "ZAPATAS AISLADAS DE LAS COLUMNAS DEL MODELO DE ETABS (NTC-Cimentaciones 2023 y NTC-Concreto 2023)"
ETB_ENC = 15                     # renglón del encabezado de la tabla de zapatas
ETB_PRIMERA = ETB_ENC + 1        # primera zapata
ETB_N = 1000                     # zapatas con fórmula en V:AD (CadLinkZapatas alarga las fórmulas si hay más)
ETB_COMB_B = "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX"
ETB_COMB_A = "ENVOL X DIN, ENVOL Y DIN, 1.5 CM + 1.7 CVMAX, 1.5 CARGA MAX"
ETB_SERV = "CM + CVMAX"
ETB_COLS = [
    # (encabezado, ancho, formato, dato, opciones): B a T, lo que escribe la lectura de ETABS. Los datos (en
    # verde) se llenan con los de la hoja ZAPATA AISLADA o los de ETABS y se pueden cambiar en cada renglón.
    ("Zapata", 10, "@", True, None),
    ("Columna", 9, "@", False, None),
    ("Nudo", 8, "@", False, None),
    ("Piso", 9, "@", False, None),
    ("X (m)", 8, "0.00", False, None),
    ("Y (m)", 8, "0.00", False, None),
    ("Forma", 13, "@", True, ["RECTANGULAR", "CIRCULAR"]),
    ("cx (cm)", 7, "0.0", True, None),
    ("cy (cm)", 7, "0.0", True, None),
    ("f'c de la columna (kg/cm²)", 9, "#,##0", True, None),
    ("Posición", 15, "@", True, POSICIONES),
    ("B (m)", 7, "0.00", True, None),
    ("L (m)", 7, "0.00", True, None),
    ("h (cm)", 7, "0.0", True, None),
    ("Varilla en x (#)", 7, "0", True, VARILLAS),
    ("sx (cm)", 7, "0.0", True, None),
    ("Varilla en y (#)", 7, "0", True, VARILLAS),
    ("sy (cm)", 7, "0.0", True, None),
    ("Pu máx (t)", 9, "0.00", False, None),
]
ETB_RES = [
    # (encabezado, ancho, formato): V a AD, el resumen de «CALCULAR TODAS LAS ZAPATAS» (de AF a AN). La lista de
    # lo que no cumple va al final: es larga, y así lo demás queda junto a los datos de la zapata.
    ("Resultado", 12, "@"),
    ("Presión (t/m²)", 9, "0.00"),
    ("Capacidad (t/m²)", 9, "0.00"),
    ("D/C terreno", 8, "0.000"),
    ("D/C punzonamiento", 9, "0.000"),
    ("D/C cortante", 8, "0.000"),
    ("D/C flexión", 8, "0.000"),
    ("Revisión que gobierna", 34, "@"),
    ("Revisiones que no cumplen", 46, "@"),
]
ETB_COL_RES = 2 + len(ETB_COLS) + 1             # V (U queda vacía)
ETB_COL_CRUDO = ETB_COL_RES + len(ETB_RES) + 1  # AF (AE queda vacía)
ETB_COL_MARCA = ETB_COL_CRUDO + len(ETB_RES)    # AO: lo que CadLink escribió de B, L, h, sx y sy (oculta)
ETB_MARCA = "Medidas que escribió CadLink"

FZA_ENC = 4                       # _FUERZAS: renglón del encabezado
FZA_COLS = [("Nudo", 8, "@"), ("Combinación", 24, "@"), ("Tipo", 9, "@"), ("Paso", 6, "0"),
            ("F1 (t)", 11, "0.000"), ("F2 (t)", 11, "0.000"), ("F3 (t)", 11, "0.000"),
            ("M1 (t·m)", 11, "0.000"), ("M2 (t·m)", 11, "0.000"), ("M3 (t·m)", 11, "0.000")]


def hoja_etabs():
    """
    La hoja ETABS: de dónde se leen las zapatas (las combinaciones de diseño, como en la hoja ETABS de MUROS DE
    CONCRETO, las de servicio, cuáles tienen sismo y el factor de las permanentes de cada una) y la tabla de
    zapatas con su revisión.
    """
    es = lb.estilos
    he.congelar = ETB_ENC
    he.color_pestana = "FF548235"
    ultima_col = ETB_COL_RES + len(ETB_RES) - 1
    he.ancho(1, 2)
    s_tit = es.xf(14, True, horizontal="center")
    s_desc_e = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
    s_apa = es.xf(10, True, relleno=RELLENO_APARTADO, horizontal="left")
    s_nom = es.xf(10, ajustar=True, sangria=1)
    s_dato = es.xf(10, True, color=VERDE_DATO, relleno=RELLENO_DATO, formato="@", horizontal="left", sangria=1)
    s_res = es.xf(10, True, color=AZUL, formato="@", horizontal="left", sangria=1)
    s_nota_e = es.xf(8, cursiva=True, color=GRIS_NOTA, ajustar=True, vertical="top")
    he.poner(1, 2, ETB_TITULO, estilo=s_tit)
    he.combinar(1, 2, 1, ultima_col)
    he.alto(1, 24)
    he.poner(2, 2, "Todas las zapatas aisladas de las columnas de concreto del modelo abierto en ETABS y su revisión con las hojas "
                   "ZAPATA AISLADA y COMBINACIONES. «LEER DE ETABS TODAS LAS ZAPATAS» (botón de CadLink) escribe un renglón por apoyo: "
                   "la columna que arranca en él (su forma, sus lados, su f'c y dónde está), la posición, las medidas y el armado de la "
                   "zapata (los de la hoja ZAPATA AISLADA, para cambiarlos en cada renglón) y, en la hoja oculta «_FUERZAS», las "
                   "reacciones del apoyo en cada combinación. «CALCULAR TODAS LAS ZAPATAS» pasa cada renglón por ZAPATA AISLADA (lo "
                   "demás: desplante, terreno, materiales de la zapata, parrilla superior y espigas, es lo de la hoja para todas) y "
                   "COMBINACIONES, y escribe aquí el resultado; al final las dos hojas quedan como estaban. «PROPONER LAS ZAPATAS» le pide "
                   "B, L, h y la parrilla inferior de cada renglón al dimensionamiento automático de CadLink (con la varilla del renglón) y lo "
                   "calcula igual; no cambia un renglón con medidas escritas a mano (para que lo proponga, borre su B, L y h). Los datos en "
                   "verde se pueden cambiar antes de calcular. Unidades: t, t·m, cm, m, t/m² y kg/cm².", estilo=s_desc_e)
    he.combinar(2, 2, 2, ultima_col)
    he.alto(2, 50)

    he.poner(4, 2, "1. LECTURA DE ETABS", estilo=s_apa)
    he.combinar(4, 2, 4, 10)
    he.alto(4, 18.95)
    filas = [
        (5, "Grupo de la estructura =", "B", "etgrupo", ["A", "B"]),
        (6, "Combinaciones de diseño, grupo B =", ETB_COMB_B, "etcombB", None),
        (7, "Combinaciones de diseño, grupo A =", ETB_COMB_A, "etcombA", None),
    ]
    for f, etiqueta, valor, nombre, opciones in filas:
        he.poner(f, 2, etiqueta, estilo=s_nom)
        he.combinar(f, 2, f, 3)
        he.poner(f, 4, valor, estilo=s_dato)
        he.combinar(f, 4, f, 10)
        if opciones:
            he.lista(f, 4, opciones)
        lb.nombre(N(nombre), rango(HETB, f, 4))
    he.poner(8, 2, "Combinaciones de diseño que se usan =", estilo=s_nom)
    he.combinar(8, 2, 8, 3)
    he.poner(8, 4, formula=f'IF({N("etgrupo")}="A",{N("etcombA")},{N("etcombB")})', estilo=s_res)
    he.combinar(8, 4, 8, 10)
    lb.nombre(N("etcomb"), rango(HETB, 8, 4))
    for f, etiqueta, valor, nombre in (
            (9, "Combinaciones de servicio (factor de carga 1) =", ETB_SERV, "etserv"),
            (10, "Combinaciones con sismo =", "ENVOL X DIN, ENVOL Y DIN", "etsis"),
            (11, "Factor de las permanentes de cada combinación, FC =",
             "1.3 CM + 1.5 CVMAX = 1.3, 1.4 CARGA MAX = 1.4, ENVOL X DIN = 1.1, ENVOL Y DIN = 1.1", "etfc")):
        he.poner(f, 2, etiqueta, estilo=s_nom)
        he.combinar(f, 2, f, 3)
        he.poner(f, 4, valor, estilo=s_dato)
        he.combinar(f, 4, f, 10)
        lb.nombre(N(nombre), rango(HETB, f, 4))
    cuantas = 'IF(TRIM({0})="",0,LEN(TRIM({0}))-LEN(SUBSTITUTE(TRIM({0}),",",""))+1)'
    he.poner(12, 2, "Combinaciones de diseño / de servicio / con sismo =", estilo=s_nom)
    he.combinar(12, 2, 12, 3)
    he.poner(12, 4, formula=f'{cuantas.format(N("etcomb"))}&" / "&{cuantas.format(N("etserv"))}&" / "&{cuantas.format(N("etsis"))}',
             estilo=s_res)
    he.combinar(12, 4, 12, 10)
    for f in range(5, 13):
        he.alto(f, 16.5)
    he.alto(11, 24)
    he.poner(13, 2, "Se leen los apoyos (los nudos con reacciones en ETABS) donde arranca una columna cuya sección (Define > Section "
                    "Properties > Frame Sections) es rectangular o circular y dice «COLUMNA DE CONCRETO» en sus notas (Notes), la misma "
                    "marca del libro COLUMNAS DE CONCRETO, sin distinguir mayúsculas, acentos ni espacios. Los apoyos de muros no se leen: "
                    "van en zapata corrida o losa de cimentación. «Combinaciones con sismo» y «FC» los escribe la lectura con lo que tiene "
                    "cada combinación en ETABS (un espectro o un patrón de sismo; el factor de la carga muerta) y se pueden corregir. "
                    "Signos como en la hoja COMBINACIONES: P = F3, Mx = M1, My = −M2, Vx = −F1 y Vy = −F2 de la reacción (una "
                    "columna con su punto de inserción fuera del nudo, o girada, no se lee). Una combinación de varios "
                    "valores (una envolvente, un espectro) entra con la mayor y la menor P, cada una con los mayores |Mx|, |My|, |Vx| y "
                    "|Vy| y con los dos signos en la dirección en que la columna no está centrada en la zapata.", estilo=s_nota_e)
    he.combinar(13, 2, 13, ultima_col)
    he.alto(13, 46)

    he.poner(14, 2, "2. ZAPATAS LEÍDAS Y SU REVISIÓN CON LAS HOJAS ZAPATA AISLADA Y COMBINACIONES", estilo=s_apa)
    he.combinar(14, 2, 14, ultima_col)
    he.alto(14, 18.95)
    s_enc = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    he.alto(ETB_ENC, 30)
    estilos = []
    ultima = ETB_PRIMERA + ETB_N - 1
    for j, (enc, ancho, fmt, dato, opciones) in enumerate(ETB_COLS):
        c = 2 + j
        he.poner(ETB_ENC, c, enc, estilo=s_enc)
        he.ancho(c, ancho)
        if dato:
            estilos.append(es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato=fmt, horizontal="center"))
        else:
            estilos.append(es.xf(9, borde="fino", formato=fmt, horizontal="left" if fmt == "@" else "center", sangria=1 if fmt == "@" else 0))
        if opciones:
            # Una lista para toda la columna (un solo rango, no mil validaciones).
            he.listas.append((f"{letra(c)}{ETB_PRIMERA}:{letra(c)}{ultima}", '"' + ",".join(opciones) + '"', None))
    he.ancho(ETB_COL_RES - 1, 2)
    for j, (enc, ancho, fmt) in enumerate(ETB_RES):
        he.poner(ETB_ENC, ETB_COL_RES + j, enc, estilo=s_enc)
        he.ancho(ETB_COL_RES + j, ancho)
    he.ancho(ETB_COL_CRUDO - 1, 2)
    s_crudo = es.xf(8, color=GRIS_NOTA)
    for j in range(len(ETB_RES)):
        # Las columnas del resumen tal cual lo escribe CadLink: ocultas (ancho 0).
        he.ancho(ETB_COL_CRUDO + j, 0)
        he.poner(ETB_ENC, ETB_COL_CRUDO + j, ETB_RES[j][0], estilo=s_crudo)
    # Lo que CadLink escribió de B, L, h, sx y sy en cada renglón («2.3|2.5|60|15|17.5»), también oculta.
    he.ancho(ETB_COL_MARCA, 0)
    he.poner(ETB_ENC, ETB_COL_MARCA, ETB_MARCA, estilo=s_crudo)
    s_resq = [es.xf(9, True, borde="fino", formato="@", horizontal="center")]
    for _, _, fmt in ETB_RES[1:7]:
        s_resq.append(es.xf(9, True, color=AZUL, borde="fino", formato=fmt, horizontal="center"))
    s_resq.append(es.xf(8, borde="fino", formato="@", horizontal="left"))
    s_resq.append(es.xf(8, borde="fino", formato="@", horizontal="left", ajustar=True))
    for i in range(ETB_N):
        f = ETB_PRIMERA + i
        for j in range(len(ETB_COLS)):
            he.poner(f, 2 + j, None, estilo=estilos[j])
        for j in range(len(ETB_RES)):
            crudo = ref(f, ETB_COL_CRUDO + j)
            he.poner(f, ETB_COL_RES + j, formula=f'IF({crudo}="","",{crudo})', estilo=s_resq[j])
        for j in (3, 4, 5, 6):
            he.condicional_mayor_que_1(f, ETB_COL_RES + j)
    he.condicional_cumple(ETB_PRIMERA, ETB_COL_RES, ultima, ETB_COL_RES)
    # El área de impresión llega a la primera zapata; «LEER DE ETABS TODAS LAS ZAPATAS» la lleva hasta la
    # última que escribe (así no se imprimen mil renglones vacíos).
    he.area_impresion = [(1, 1, ETB_PRIMERA, ultima_col)]
    he.horizontal = True
    he.filas_titulo = (ETB_ENC, ETB_ENC)


def hoja_fuerzas():
    """_FUERZAS (oculta): cada renglón de JointReact de los apoyos leídos, como lo da ETABS (en t y t·m)."""
    es = lb.estilos
    hf = lb.hoja(HFZA, oculta=True)
    hf.color_pestana = "FF7F7F7F"
    hf.poner(1, 2, "REACCIONES DE LOS APOYOS LEÍDAS DE ETABS (auxiliar de la hoja ETABS; no se imprime)", estilo=s_aux_enc)
    hf.poner(2, 2, "La escribe «LEER DE ETABS TODAS LAS ZAPATAS» y la usa «CALCULAR TODAS LAS ZAPATAS»: un renglón por cada renglón de "
                   "JointReact de los apoyos de la hoja ETABS, con los signos de ETABS (la reacción del apoyo sobre la estructura, en "
                   "ejes globales: F3 positiva hacia arriba). «Tipo»: de diseño o de servicio, según la lista de la hoja ETABS. Las "
                   "combinaciones de varios valores (las envolventes y las de espectro) dan dos renglones o más, numerados en «Paso» "
                   "en el orden de ETABS.",
             estilo=es.xf(8, cursiva=True, color=GRIS_DESC))
    s_e = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    hf.ancho(1, 2)
    for j, (enc, ancho, fmt) in enumerate(FZA_COLS):
        hf.poner(FZA_ENC, 2 + j, enc, estilo=s_e)
        hf.ancho(2 + j, ancho)
    hf.congelar = FZA_ENC
    return hf


hoja_etabs()
hoja_fuerzas()

if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else DESTINO
    lb.guardar(salida)
    print("escrito", salida)
