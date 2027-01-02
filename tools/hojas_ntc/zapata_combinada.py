#!/usr/bin/env python3
"""
ZAPATA COMBINADA - NTC 2023.xlsx: ZAPATA COMBINADA DE DOS COLUMNAS CON LA NTC-CONCRETO 2023 Y LA
NTC-CIMENTACIONES 2023

Escribe el libro en client/src/CadLink.App/Plantillas/Hojas con tools/hojas_ntc/libro.py:

    python3 tools/hojas_ntc/zapata_combinada.py

y despues hay que guardar los resultados con tools/recalcular-libro (tiene que decir LISTO).

Las cuentas son las del motor (client/src/CadLink.Diseno/Cimentacion/ZapataCombinada.cs, con
PresionDeContacto.cs, CortanteEnDosDirecciones.cs, Terreno.cs y Concreto/Base), en el mismo orden
y con los mismos criterios, para que la hoja de lo mismo que el motor (tools/prueba-hojas-ntc/
ZapataCombinada.cs lo comprueba):

  - una zapata rectangular RIGIDA de L x B con dos columnas sobre su eje largo (x, medida desde el
    extremo izquierdo), cada una con su carga y sus dos momentos en la cara superior de la zapata;
  - TERRENO: la carga de las columnas, el peso de la zapata con el factor de las permanentes y el
    relleno con factor 1 (NTC-Cimentaciones 3.3.1), con la excentricidad en las dos direcciones,
    el area efectiva L'B' y la capacidad de carga reducida r como la da el estudio (3.4.2.1,
    3.4.2.3.2 a 3.4.2.3.9, FR de 3.3.3);
  - la reaccion para el diseno: la uniforme del area efectiva (9.3.2.4, la del motor por omision) o
    la lineal del metodo rigido (comentario de 9.3.2.5), menos el peso de la zapata y del relleno
    (9.4.7.6). En los dos casos es q = a + b*x + c*y sobre un rectangulo; la hoja resuelve el metodo
    rigido exacto con toda la zapata en contacto y con la resultante fuera del nucleo en UNA
    direccion (diagrama triangular). Con la resultante fuera del nucleo en las dos direcciones el
    motor itera (Newton sobre el poligono en contacto) y la hoja usa el area efectiva: lo dice;
  - EL RELLENO NO ESTA ENCIMA DE LAS COLUMNAS: ΣQFc lo cuenta en A − Ac, y como el cuerpo libre resta
    w en toda el area, cada columna entra con su carga menos el relleno que desplaza su huella,
    Pu − Δ con Δ = γr·(Df − h)·Ac: en la excentricidad, en los diagramas y en el punzonamiento. Asi
    el cuerpo libre cierra (V = M = 0 en el extremo derecho), como en el motor;
  - DIRECCION LONGITUDINAL: la zapata es una viga de ancho B; V(x) y M(x) salen del cuerpo libre a la
    izquierda de x, cerrados (la reaccion es lineal por tramos), en una tabla de estaciones que
    tiene los panos de las columnas, los puntos a d de los panos, los bordes de la reaccion y los
    puntos donde el cortante cruza cero, que es donde el momento es maximo (hoja DIAGRAMAS);
  - PUNZONAMIENTO de cada columna con la seccion a d/2 recortada por los bordes y, cerca de un borde,
    las que llegan hasta el (5.6.3.1.1, el bo minimo), con la reaccion neta dentro y el momento
    transmitido por excentricidad (6.7.4.4.2), contra la tabla 5.6.2.1.1 (hoja oculta _PUNZONAMIENTO);
  - FLEXION longitudinal arriba y abajo, cortante a d de los panos y flexion transversal en una
    franja de ancho c + d bajo cada columna con la carga de la columna repartida en B (el criterio
    del motor; la NTC no fija ese ancho), con acero minimo y separaciones; y el anclaje de las
    varillas (14.4.2 y 14.4.3), que el motor revisa en la aislada y no en la combinada.

Lo que la hoja hace de mas: el tercio medio (3.4.2.3.10, que el motor solo avisa en la aislada), la
presion de servicio contra la presion admisible (como el motor en la aislada) y el anclaje. La
flexion transversal de las DOS franjas la revisan la hoja y el motor (antes el motor revisaba solo la
de mayor momento).

Colores de las graficas: los de STRUCTURAL DESIGN (desktop_app/src/index.css). El libro lleva los del
tema claro, que es el de la memoria y de Excel (papel blanco: STRUCTURAL DESIGN tambien imprime con
los del tema claro), y la hoja oculta _COLORES lleva cada uno con su par del tema oscuro, con el
nombre definido CadLink_Colores (dos columnas: claro y oscuro, RRGGBB) para que la vista de la hoja de
CadLink los cambie cuando la app esta en oscuro.

Algoritmos adaptados de motor/cimentacion/verificacion.py y rigido.py de STRUCTURAL DESIGN
(© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md), a traves del motor de
CadLink. Las ecuaciones son las de la NTC-Concreto 2023 y la NTC-Cimentaciones 2023.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (GRIS_DESC, GRIS_NOTA, RELLENO_APARTADO, Grafica, HojaDeCalculo, Libro,  # noqa: E402
                   TablaEnHoja, letra, rango, ref)

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ARCHIVO = "ZAPATA COMBINADA - NTC 2023.xlsx"
SALIDA = os.path.join(RAIZ, "client", "src", "CadLink.App", "Plantillas", "Hojas", ARCHIVO)

HOJA = "ZAPATA COMBINADA"
DIAG = "DIAGRAMAS"
EST = "_ESTACIONES"
PUN = "_PUNZONAMIENTO"
RES = "_RESUMEN"
COL = "_COLORES"

VARILLAS = ["3", "4", "5", "6", "8", "10", "12"]
TERRENOS = ["r DEL ESTUDIO", "CAPACIDAD NETA", "COHESIVO", "FRICCIONANTE", "PRESION ADMISIBLE"]

# La paleta de STRUCTURAL DESIGN (desktop_app/src/index.css): «:root» es el tema claro y «.dark» el
# oscuro. Los diagramas de cortante usan --sb-mpos-stroke y --sb-mneg-stroke; los de momento,
# --sb-mom-pos y --sb-mom-neg; la resistencia de diseno (ϕVn, ϕMn), --sb-phi.
PALETA = [
    # (uso, variable, claro, oscuro)
    ("Cortante positivo", "--sb-mpos-stroke", "4D63C4", "7D93EC"),
    ("Cortante negativo", "--sb-mneg-stroke", "B8282E", "F06A6E"),
    ("Momento positivo (tensión abajo)", "--sb-mom-pos", "2550C0", "7C9CF2"),
    ("Momento negativo (tensión arriba)", "--sb-mom-neg", "B8282E", "F06A6E"),
    ("Resistencia de diseño (VcR, MR)", "--sb-phi", "334155", "CBD5E1"),
]
C_VPOS, C_VNEG, C_MPOS, C_MNEG, C_PHI = (p[2] for p in PALETA)

# Las 47 estaciones candidatas de _ESTACIONES van en las filas F0 a F1; los tramos donde se buscan los
# ceros del cortante, debajo (sus limites en LIM0 a LIM0 + 5 y los tramos en TR0 a TR0 + 4).
F0, F1 = 4, 50
LIM0, TR0 = 54, 62

# Tolerancias de posicion, en m (el motor usa 1e-6 cm para «dentro de la columna» y los extremos).
TOL = "0.00000001"
TOLJ = "0.000000001"
NO_VALIDA = 1000000000


def q(hoja, f, c, absoluta=True):
    """Una celda de otra hoja, siempre entre apostrofos: '_ESTACIONES'!$D$4."""
    r = ref(f, c, absoluta)
    return "'" + hoja.replace("'", "''") + "'!" + r


def qr(hoja, f1, c1, f2, c2):
    """Un rango de otra hoja entre apostrofos: '_ESTACIONES'!$D$4:$D$48."""
    return "'" + hoja.replace("'", "''") + "'!" + ref(f1, c1, True) + ":" + ref(f2, c2, True)


def db(v):
    """Diametro de la varilla del numero v (n/8 de pulgada exactos, como VarillaCorrugada), cm."""
    return f"({v}/8*2.54)"


def ab(v):
    """Area nominal de la varilla del numero v, cm²."""
    return f"(PI()*({v}/8*2.54)^2/4)"


def ld(v, superior="FALSE"):
    """
    Ld de una varilla recta a tension (NTC-Concreto 2023, 14.4.2 con la tabla 14.4.2.4), cm, como
    Desarrollo.Tension: separacion y recubrimiento amplios si el recubrimiento libre es al menos db
    (lo que pasa ParrillasDeCimentacion.Anclaje), ψp = 1.3 en una varilla superior con mas de 30 cm
    de concreto fresco debajo, ψg de la tabla 14.4.2.6, √f'c con el tope de 14.4.1.4, minimo 30 cm.
    """
    k = f"IF(zb_rec>={db(v)},IF({v}<=6,6.6,5.3),IF({v}<=6,4.4,3.5))"
    psig = "IF(zb_fy<=5200,1,IF(zb_fy<=5600,1.15,1.3))"
    return f"MAX(30,zb_fy*MIN(IF({superior},1.3,1),1.7)*{psig}/({k}*SQRT(MIN(zb_fc,700)))*{db(v)})"


def ldh(v):
    """
    Ldh de una varilla con doblez estandar (14.4.3.1), cm, como Desarrollo.Gancho: el mayor de
    0.075·fy·ψr/(√f'c)·db, 8db y 15 cm, con ψr = 0.7 si el recubrimiento es de 6.5 cm o mas y la
    varilla es del #11 o menor (tabla 14.4.3.2).
    """
    return f"MAX(0.075*zb_fy*IF(AND(zb_rec>=6.5,{v}<=11),0.7,1)/SQRT(MIN(zb_fc,700))*{db(v)},8*{db(v)},15)"


def na_si(cond):
    """El estado de una revision que no aplica cuando «cond» es verdadera."""
    return f'IF({cond},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))'


SIN_EQ = 'zb_hay<>"SI"'


# ============================================================================= el libro

lb = Libro("Zapata combinada de dos columnas (NTC-Concreto 2023 y NTC-Cimentaciones 2023)")

h = HojaDeCalculo(
    lb, HOJA, "DISEÑO DE ZAPATA COMBINADA DE DOS COLUMNAS (NTC-Concreto 2023 y NTC-Cimentaciones 2023)",
    "Zapata rectangular rígida con dos columnas sobre su eje largo. Carga vertical y excentricidad, presiones de contacto "
    "con el método rígido, capacidad de carga con el área efectiva (NTC-Cimentaciones 3.4.2), diagramas de cortante y "
    "momento a lo largo de la zapata (hoja DIAGRAMAS), cortante en dos direcciones de cada columna, cortante en una "
    "dirección a d de los paños, flexión longitudinal arriba y abajo, flexión transversal en la franja bajo cada "
    "columna, acero mínimo, separaciones y anclaje (NTC-Concreto 9.4). Algoritmos adaptados de STRUCTURAL DESIGN "
    "(Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023 y la "
    "NTC-Cimentaciones 2023.",
    prefijo="zb_")
hd = lb.hoja(DIAG)
he = lb.hoja(EST, oculta=True)
hp = lb.hoja(PUN, oculta=True)
hr = lb.hoja(RES, oculta=True)
hc = lb.hoja(COL, oculta=True)
es = lb.estilos

# Las revisiones que pueden gobernar (para el renglon «D/C que gobierna»): (etiqueta, fila).
GOBIERNAN = []


def revision(etiqueta, relacion, nota, nombre, estado=None, gobierna=True):
    """Una revision de la hoja; «gobierna»: entra en la busqueda de la D/C mayor."""
    h.revision("Revisión: " + etiqueta, relacion, nota=nota, nombre=nombre, estado=estado)
    if gobierna:
        GOBIERNAN.append((etiqueta[0].upper() + etiqueta[1:], h.fila - 1))


def nota_dinamica(formula):
    """Una nota (columna E) que sale de una formula, en el renglon que se acaba de escribir."""
    h.h.poner(h.fila - 1, 5, formula=formula, estilo=h.s_nota)


# ----------------------------------------------------------------------------- RESULTADO
h.resumen([
    ("Zapata =", "zb_tx_z"),
    ("Columnas =", "zb_tx_c"),
    ("Terreno =", "zb_tx_q"),
    ("Armado =", "zb_tx_a"),
    ("D/C que gobierna =", "zb_tx_g"),
])

# ----------------------------------------------------------------------------- 1. GEOMETRÍA Y MATERIALES
h.apartado("1. GEOMETRÍA DE LA ZAPATA Y MATERIALES")
h.dato("Nombre de la zapata =", "ZC-1", nombre="nom")
h.dato("Largo de la zapata (dirección de las columnas), L =", 5.10, "m", "0.00", "L",
       nota="El eje x va a lo largo de L, desde el extremo izquierdo")
h.dato("Ancho de la zapata, B =", 2.00, "m", "0.00", "B")
h.dato("Peralte total de la zapata, h =", 70, "cm", "0.0", "h")
h.dato("Profundidad de desplante, Df =", 1.20, "m", "0.00", "Df", nota="Del nivel del terreno al fondo de la zapata")
h.dato("Peso volumétrico del relleno, γr =", 1.6, "t/m³", "0.00", "gr", nota="NTC-Cimentaciones 3.3.1: el suelo con factor de carga 1")
h.dato("Peso volumétrico del concreto, γc =", 2.4, "t/m³", "0.00", "gc")
h.dato("Recubrimiento libre, r =", 7.5, "cm", "0.0", "rec", nota="Tabla 9.2.2.2: 75 mm en cimentaciones coladas en sitio")
h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc", nota="Tabla 2.2.6.3 y 9.2.1.3: mínimo 250 kg/cm² en cimentaciones")
h.dato("Acero de refuerzo, fy =", 4200, "kg/cm²", "#,##0", "fy")
h.resultado("Esfuerzo del bloque de compresión, f''c = 0.85·f'c =", "0.85*zb_fc", "kg/cm²", "0.0", "fpc", nota="3.6.1 e")
h.resultado("β1 =", "IF(zb_fc<=300,0.85,MAX(0.65,1.05-zb_fc/1400))", formato="0.000", nombre="b1c", nota="Ec. 3.6.1")
h.resultado("Deformación de fluencia para el FR, εty =", "IF(ABS(zb_fy-4200)<1,0.002,zb_fy/2000000)", formato="0.0000",
            nombre="ety", nota="3.8.2.4: 0.002 en barras Grado 42; si no, fy/Es")

# ----------------------------------------------------------------------------- 2. COLUMNAS
h.apartado("2. COLUMNAS SOBRE LA ZAPATA")
for i, (nom, a, b, x) in enumerate((("C-1", 40, 40, 0.90), ("C-2", 45, 45, 3.90)), start=1):
    lado = "izquierda" if i == 1 else "derecha"
    h.dato(f"Columna {i} ({lado}), nombre =", nom, nombre=f"n{i}")
    h.dato(f"Columna {i}: lado a lo largo de L, c{i}L =", a, "cm", "0.0", f"a{i}")
    h.dato(f"Columna {i}: lado a lo ancho de B, c{i}B =", b, "cm", "0.0", f"b{i}", nota="Las columnas van sobre el eje de la zapata")
    h.dato(f"Columna {i}: eje desde el extremo izquierdo, x{i} =", x, "m", "0.00", f"x{i}",
           nota="De lindero: x1 = c1L/2 (o x2 = L − c2L/2)" if i == 1 else None)
h.resultado("Volado izquierdo, del extremo al paño de la columna 1 =", "zb_x1-zb_a1/200", "m", "0.00", "voi")
h.resultado("Distancia libre entre los paños de las columnas =", "zb_x2-zb_a2/200-zb_x1-zb_a1/200", "m", "0.00", "sl")
h.resultado("Volado derecho, del paño de la columna 2 al extremo =", "zb_L-zb_x2-zb_a2/200", "m", "0.00", "vod")
h.revision_si("Revisión: las columnas quedan dentro de la zapata y no se enciman", "MIN(zb_voi,zb_sl,zb_vod)",
              "AND({C}>=-0.000001,zb_b1<=zb_B*100,zb_b2<=zb_B*100)", "m", "0.000",
              nota="Datos: volados y distancia libre ≥ 0, lados en B ≤ B", nombre="rv_geo")

# ----------------------------------------------------------------------------- 3. CARGAS
h.apartado("3. CARGAS DE LAS COLUMNAS (en la cara superior de la zapata)")
h.nota("P positiva en compresión. ML: momento en la dirección larga, positivo si comprime el lado derecho (+x); MB: momento "
       "en la dirección corta, positivo si comprime el lado +y. Las de servicio llevan factor de carga 1 (NTC-Cimentaciones "
       "3.3.1); las de diseño, los factores de la combinación (NTC-Criterios y Acciones).")
for i, (ps, mls, mbs) in enumerate(((56.0, 1.4, 0.7), (69.0, -2.1, 1.1)), start=1):
    h.dato(f"Columna {i}: carga de servicio, P{i} =", ps, "t", "0.00", f"P{i}s", nota="CM + CV" if i == 1 else None)
    h.dato(f"Columna {i}: momento de servicio en L, M{i}L =", mls, "t·m", "0.00", f"ML{i}s")
    h.dato(f"Columna {i}: momento de servicio en B, M{i}B =", mbs, "t·m", "0.00", f"MB{i}s")
for i, (pu, mlu, mbu) in enumerate(((78.0, 2.0, 1.0), (96.0, -3.0, 1.5)), start=1):
    h.dato(f"Columna {i}: carga de diseño, Pu{i} =", pu, "t", "0.00", f"P{i}", nota="Combinación ya factorizada" if i == 1 else None)
    h.dato(f"Columna {i}: momento de diseño en L, Mu{i}L =", mlu, "t·m", "0.00", f"ML{i}")
    h.dato(f"Columna {i}: momento de diseño en B, Mu{i}B =", mbu, "t·m", "0.00", f"MB{i}")
h.dato("Factor de carga de las permanentes en la combinación de diseño, FC =", 1.3, formato="0.00", nombre="FCp",
       nota="Multiplica el peso de la zapata: 1.3 gravitacional, 1.1 con sismo; el relleno va con 1 (NTC-Cim 3.3.1)")
h.dato("¿La combinación de diseño incluye sismo? =", "NO", nombre="sis", opciones=["NO", "SI"],
       nota="Con sismo, FR = 0.65 en cortante en dos direcciones (tabla 3.8.2.1 d)")

# ----------------------------------------------------------------------------- 4. TERRENO
h.apartado("4. TERRENO (como lo da el estudio de mecánica de suelos)")
h.dato("Forma del dato del terreno =", "r DEL ESTUDIO", nombre="tt", opciones=TERRENOS,
       nota="r: capacidad reducida, con FR y pv · CAPACIDAD NETA: qn · COHESIVO o FRICCIONANTE: ecs. 3.4.2.3.2 y "
            "3.4.2.3.3 · PRESION ADMISIBLE: no es de la NTC; solo contra la presión de servicio")
h.dato("Valor del estudio: r, qn o qadm =", 25.0, "t/m²", "0.00", "qe", nota="Del estudio de mecánica de suelos")
h.dato("Cohesión aparente (ensaye UU), cu =", 5.0, "t/m²", "0.00", "cu", nota="Solo con suelo COHESIVO")
h.dato("Ángulo de fricción interna, φ =", 30, "°", "0.0", "phi", nota="Solo con suelo FRICCIONANTE")
h.dato("Peso volumétrico del suelo, γm =", 1.6, "t/m³", "0.00", "gm", nota="Para pv (CAPACIDAD NETA, COHESIVO y FRICCIONANTE)")
h.dato("Profundidad del nivel freático, Zw =", 10.0, "m", "0.00", "zw",
       nota="La más desfavorable en la vida útil (3.4.2.3.5); sin agua cerca, cualquier valor mayor que Df + B")
h.dato("Zona geotécnica =", "I", nombre="zona", opciones=["I", "II", "III"], nota="Para el FR de 3.3.3")
h.dato("¿Zapata de colindancia? =", "NO", nombre="col", opciones=["NO", "SI"],
       nota="3.3.3 a): FR = 0.35 en las zonas II y III si además Df < 5 m")

# ----------------------------------------------------------------------------- 5. ARMADO
h.apartado("5. ARMADO PROPUESTO Y PERALTES")
h.dato("Varilla longitudinal del lecho inferior, # =", 6, formato="0", nombre="vi", opciones=VARILLAS,
       nota="Paralela a L, en todo el ancho B; va abajo de la transversal")
h.dato("Separación del lecho inferior, s =", 15, "cm", "0.0", "si")
h.dato("¿Lleva lecho superior longitudinal? =", "SI", nombre="ls", opciones=["SI", "NO"],
       nota="Entre las columnas el momento es negativo (tensión arriba)")
h.dato("Varilla longitudinal del lecho superior, # =", 6, formato="0", nombre="vs", opciones=VARILLAS)
h.dato("Separación del lecho superior, s =", 15, "cm", "0.0", "ss")
h.dato("Varilla transversal fuera de las franjas, # =", 5, formato="0", nombre="vt", opciones=VARILLAS,
       nota="Paralela a B, encima de la longitudinal inferior")
h.dato("Separación transversal fuera de las franjas, s =", 15, "cm", "0.0", "st")
h.dato("Varilla transversal en la franja bajo cada columna, # =", 5, formato="0", nombre="vf", opciones=VARILLAS,
       nota="Franja de ancho c + d bajo cada columna")
h.dato("Separación en las franjas, s =", 15, "cm", "0.0", "sf")
h.resultado("Diámetro de la varilla inferior longitudinal, db =", db("zb_vi"), "cm", "0.000", "dbi")
h.resultado("Diámetro de la varilla superior, db =", db("zb_vs"), "cm", "0.000", "dbs")
h.resultado("Diámetro de la varilla de las franjas, db =", db("zb_vf"), "cm", "0.000", "dbf")
h.resultado("Área de las varillas: inferior, superior, transversal y de franja, ab =",
            f'FIXED({ab("zb_vi")},3,TRUE)&" · "&FIXED({ab("zb_vs")},3,TRUE)&" · "&FIXED({ab("zb_vt")},3,TRUE)&" · "&FIXED({ab("zb_vf")},3,TRUE)&" cm²"',
            texto=True, nota="π·db²/4 con db = n/8 de pulgada")
h.resultado("Peralte efectivo longitudinal, dL = h − r − db/2 =", "zb_h-zb_rec-zb_dbi/2", "cm", "0.00", "dl",
            nota="Las longitudinales van abajo: rigen en una combinada")
h.resultado("Peralte efectivo transversal, dT = h − r − dbL − dbF/2 =", "zb_h-zb_rec-zb_dbi-zb_dbf/2", "cm", "0.00", "dt")
h.resultado("Peralte efectivo del lecho superior, dS = h − r − dbS/2 =", "zb_h-zb_rec-zb_dbs/2", "cm", "0.00", "ds")
h.resultado("Peralte efectivo promedio, d = (dL + dT)/2 =", "(zb_dl+zb_dt)/2", "cm", "0.00", "dp", nota="5.6.1.7: para el cortante en dos direcciones")

# ----------------------------------------------------------------------------- 6. REQUISITOS
h.apartado("6. REQUISITOS GENERALES")
revision("f'c ≥ 250 kg/cm² en cimentaciones", "250/zb_fc", "NTC-Concreto 2023, 9.2.1.3 y tabla 2.2.6.3", "rv_fc", gobierna=False)
revision("recubrimiento libre ≥ 7.5 cm", "7.5/zb_rec", "NTC-Concreto 2023, 9.2.2.2 (tabla 9.2.2.2)", "rv_rec", gobierna=False)
revision("peralte efectivo mín(dL, dT) ≥ 15 cm", "15/MIN(zb_dl,zb_dt)", "NTC-Concreto 2023, 9.4.6.1", "rv_d")

# ----------------------------------------------------------------------------- 7. CARGA Y EXCENTRICIDAD
h.apartado("7. CARGA VERTICAL Y EXCENTRICIDAD (combinación de diseño)")
h.resultado("Área de la zapata, A = L·B =", "zb_L*zb_B", "m²", "0.000", "A")
h.resultado("Área de las columnas, Ac =", "(zb_a1*zb_b1+zb_a2*zb_b2)/10000", "m²", "0.000", "Ac")
h.resultado("Altura del relleno sobre la zapata, Df − h =", "MAX(0,zb_Df-zb_h/100)", "m", "0.00", "rel")
h.resultado("Peso de la zapata, Wz = γc·A·h =", "zb_gc*zb_A*zb_h/100", "t", "0.00", "Wz")
h.resultado("Peso del relleno, Wr = γr·(Df − h)·(A − Ac) =", "zb_gr*zb_rel*MAX(0,zb_A-zb_Ac)", "t", "0.00", "Wr",
            nota="Con factor de carga 1 (NTC-Cimentaciones 3.3.1)")
h.resultado("Carga vertical de diseño, ΣQFc = Pu1 + Pu2 + FC·Wz + Wr =", "zb_P1+zb_P2+zb_FCp*zb_Wz+zb_Wr", "t", "0.00", "PT",
            nota="NTC-Cimentaciones 3.4.2.1", destacado=True)
for i in (1, 2):
    h.resultado(f"Relleno que desplaza la columna {i}, Δ{i} = γr·(Df − h)·Ac{i} =",
                f"zb_gr*zb_rel*zb_a{i}*zb_b{i}/10000*IF(zb_Ac>zb_A,zb_A/zb_Ac,1)", "t", "0.000", f"hu{i}",
                nota="El relleno no está encima de la columna: en el cuerpo libre entra con Pu − Δ" if i == 1 else None)
    h.resultado(f"Carga neta de la columna {i} en el cuerpo libre, Pu{i} − Δ{i} =", f"zb_P{i}-zb_hu{i}", "t", "0.00", f"Pn{i}",
                nota="Con el peso w de la zapata y del relleno en toda el área (9.4.7.6)" if i == 1 else None)
h.resultado("Momento en L respecto al centro, ΣML = ΣMuL + Σ(Pu − Δ)·(x − L/2) =",
            "zb_ML1+zb_ML2+zb_Pn1*(zb_x1-zb_L/2)+zb_Pn2*(zb_x2-zb_L/2)", "t·m", "0.00", "MLT",
            nota="Los pesos uniformes centrados y el hueco del relleno en cada columna")
h.resultado("Momento en B respecto al eje, ΣMB = Mu1B + Mu2B =", "zb_MB1+zb_MB2", "t·m", "0.00", "MBT")
h.resultado("Excentricidad en L, eL = ΣML/ΣQFc =", "IF(zb_PT>0,zb_MLT/zb_PT,0)", "m", "0.000", "eL")
h.resultado("Excentricidad en B, eB = ΣMB/ΣQFc =", "IF(zb_PT>0,zb_MBT/zb_PT,0)", "m", "0.000", "eB")
h.resultado("Resultante desde el extremo izquierdo, xR = L/2 + eL =", "zb_L/2+zb_eL", "m", "0.000", "xR")
h.resultado("¿Hay equilibrio con el suelo? =", 'IF(AND(zb_PT>0,ABS(zb_eL)<zb_L/2,ABS(zb_eB)<zb_B/2),"SI","NO")', texto=True,
            nombre="hay", nota="ΣQFc > 0 y la resultante dentro de la zapata")
revision("equilibrio, la resultante cae dentro de la zapata, máx(eL/(L/2), eB/(B/2)) < 1",
         "IF(zb_PT>0,MAX(ABS(zb_eL)/(zb_L/2),ABS(zb_eB)/(zb_B/2)),99)",
         "NTC-Cimentaciones 2023, 3.4.2.3.7: si no, la zapata se voltea", "rv_eq",
         estado='IF(AND(zb_PT>0,{C}<1),"CUMPLE","NO CUMPLE")')
revision("excentricidad en el tercio medio, máx(eL/(L/6), eB/(B/6)) ≤ 1",
         "MAX(ABS(zb_eL)/(zb_L/6),ABS(zb_eB)/(zb_B/6))", "NTC-Cimentaciones 2023, 3.4.2.3.10", "rv_tm")

# ----------------------------------------------------------------------------- 8. PRESIONES (MÉTODO RÍGIDO)
h.apartado("8. PRESIONES DE CONTACTO CON EL MÉTODO RÍGIDO")
h.nota("La zapata rígida sobre un suelo que solo trabaja a compresión: q = P/A ± ML·x/IL ± MB·y/IB con toda la zapata en contacto "
       "(resultante en el núcleo central); si no, el diagrama triangular y una parte de la zapata se levanta (comentario de "
       "NTC-Concreto 9.3.2.5). Lo que se compara con r es la presión del área efectiva (apartado 9).")


def presion_rigida(etq, P, eL, eB, caso, sufijo):
    """Los renglones del metodo rigido para una carga P con sus excentricidades (caso de _RESUMEN)."""
    h.resultado(f"{etq}: núcleo central, 6eL/L + 6eB/B =", f"6*ABS({eL})/zb_L+6*ABS({eB})/zb_B", formato="0.000",
                nombre=f"k{sufijo}", nota="≤ 1: toda la zapata en contacto")
    h.resultado(f"{etq}: distribución =",
                f'CHOOSE({caso}+1,"SIN EQUILIBRIO: la resultante cae fuera de la zapata","TRAPECIAL: toda la zapata en contacto",'
                f'"TRIANGULAR a lo largo de L: se levanta el extremo "&IF({eL}>0,"izquierdo","derecho"),'
                f'"TRIANGULAR a lo ancho: se levanta un borde","FUERA DEL NÚCLEO EN L Y EN B: lo resuelve el motor, la hoja no")',
                texto=True)
    h.resultado(f"{etq}: presión máxima, qmáx =",
                f'CHOOSE({caso}+1,"—",{P}/zb_A*(1+zb_k{sufijo}),2*{P}/(3*(zb_L/2-ABS({eL}))*zb_B),'
                f'2*{P}/(3*(zb_B/2-ABS({eB}))*zb_L),"—")', "t/m²", "0.00", f"qmax{sufijo}",
                nota="P/A·(1 + 6eL/L + 6eB/B); fuera del núcleo en una dirección, 2P/(3·a·B)")
    h.resultado(f"{etq}: presión mínima, qmín =", f'CHOOSE({caso}+1,"—",{P}/zb_A*(1-zb_k{sufijo}),0,0,"—")', "t/m²", "0.00",
                f"qmin{sufijo}")
    h.resultado(f"{etq}: parte de la zapata en contacto =",
                f'CHOOSE({caso}+1,0,1,3*(zb_L/2-ABS({eL}))/zb_L,3*(zb_B/2-ABS({eB}))/zb_B,"—")', formato="0.0%",
                nombre=f"cont{sufijo}")


presion_rigida("Diseño (ΣQFc)", "zb_PT", "zb_eL", "zb_eB", "zb_caso", "")
h.resultado("Carga vertical de servicio, ΣQ = P1 + P2 + Wz + Wr =", "zb_P1s+zb_P2s+zb_Wz+zb_Wr", "t", "0.00", "PTs",
            nota="Factor de carga 1 en servicio (NTC-Cimentaciones 3.3.1)")
h.resultado("Servicio: excentricidad en L, eL =",
            "IF(zb_PTs>0,(zb_ML1s+zb_ML2s+(zb_P1s-zb_hu1)*(zb_x1-zb_L/2)+(zb_P2s-zb_hu2)*(zb_x2-zb_L/2))/zb_PTs,0)", "m", "0.000", "eLs")
h.resultado("Servicio: excentricidad en B, eB =", "IF(zb_PTs>0,(zb_MB1s+zb_MB2s)/zb_PTs,0)", "m", "0.000", "eBs")
presion_rigida("Servicio (ΣQ)", "zb_PTs", "zb_eLs", "zb_eBs", "zb_casos", "s")
revision("presión de servicio qmáx ≤ qadm (terreno dado como PRESION ADMISIBLE)",
         'IF(zb_tt="PRESION ADMISIBLE",IF(ISNUMBER(zb_qmaxs),zb_qmaxs/zb_qe,0),0)',
         "NTC-Cimentaciones 2023, 3.4.2 (comentario): no sustituye la revisión 3.4.2.1", "rv_qs",
         estado='IF(zb_tt<>"PRESION ADMISIBLE","N/A",IF(ISNUMBER(zb_qmaxs),IF({C}<=1,"CUMPLE","NO CUMPLE"),"REVISAR"))')

# ----------------------------------------------------------------------------- 9. CAPACIDAD DE CARGA
h.apartado("9. CAPACIDAD DE CARGA (estado límite de falla, NTC-Cimentaciones 3.4.2)")
PARAM = 'OR(zb_tt="COHESIVO",zb_tt="FRICCIONANTE")'
h.resultado("Largo efectivo, L' = L − 2·eL =", "zb_L-2*ABS(zb_eL)", "m", "0.000", "Lp", nota="NTC-Cimentaciones 3.4.2.3.8")
h.resultado("Ancho efectivo, B' = B − 2·eB =", "zb_B-2*ABS(zb_eB)", "m", "0.000", "Bp", nota="NTC-Cimentaciones 3.4.2.3.7")
h.resultado("Área efectiva, A' = L'·B' =", "MAX(0,zb_Lp)*MAX(0,zb_Bp)", "m²", "0.000", "Ap", nota="3.4.2.3.8: con doble excentricidad")
h.resultado("Presión con el área efectiva, ΣQFc/A' =", f'IF({SIN_EQ},0,zb_PT/zb_Ap)', "t/m²", "0.00", "qef", destacado=True,
            nota="Ec. 3.4.2.1")
h.resultado("Factor de resistencia, FR =",
            'IF(OR(zb_tt="r DEL ESTUDIO",zb_tt="PRESION ADMISIBLE"),"—",IF(OR(zb_zona="I",AND(zb_col="SI",zb_Df<5)),0.35,0.65))',
            formato="0.00", nombre="FRt", nota="3.3.3: 0.35 en la zona I y en colindancia con Df < 5 m; 0.65 en otros casos")
h.resultado("Presión vertical total al desplante, pv =",
            f'IF(zb_tt="CAPACIDAD NETA",zb_gm*zb_Df,IF({PARAM},IF(zb_zw>=zb_Df,zb_gm*zb_Df,'
            f'zb_gm*zb_zw+(MAX(0,zb_gm-1)+1)*(zb_Df-zb_zw)),"—"))', "t/m²", "0.00", "pv",
            nota="Con el nivel freático arriba del desplante, γ' + γw debajo de él")
h.resultado("Presión vertical efectiva, p̄v = pv − u =", f'IF({PARAM},zb_pv-MAX(0,zb_Df-zb_zw),"—")', "t/m²", "0.00", "pve",
            nota="u = γw·(Df − Zw), con γw = 1 t/m³")
h.resultado("Lado menor para los coeficientes, B = mín(L', B') =", "MAX(0.00000000001,MIN(zb_Lp,zb_Bp))", "m", "0.000", "bm")
h.resultado("Lado mayor para los coeficientes, L = máx(L', B') =", "MAX(zb_Lp,zb_Bp)", "m", "0.000", "lm")
h.resultado("Nc = 5.14·(1 + 0.25·Df/B + 0.25·B/L) =",
            'IF(zb_tt="COHESIVO",5.14*(1+0.25*MIN(zb_Df/zb_bm,2)+0.25*MIN(zb_bm/zb_lm,1)),"—")', formato="0.000", nombre="Nc",
            nota="Ec. 3.4.2.3.3b, con Df/B ≤ 2 y B/L ≤ 1")
h.resultado("Nq sin forma = e^(π·tan φ)·tan²(45° + φ/2) =",
            'IF(zb_tt="FRICCIONANTE",EXP(PI()*TAN(RADIANS(zb_phi)))*TAN(PI()/4+RADIANS(zb_phi)/2)^2,"—")', formato="0.000",
            nombre="Nq0", nota="Ec. 3.4.2.3.3c")
h.resultado("Nq = Nq·(1 + (B/L)·tan φ) =", 'IF(zb_tt="FRICCIONANTE",zb_Nq0*(1+zb_bm/zb_lm*TAN(RADIANS(zb_phi))),"—")',
            formato="0.000", nombre="Nq", nota="Cimiento rectangular")
h.resultado("Nγ = 2·(Nq + 1)·tan φ·(1 − 0.4·B/L) =",
            'IF(zb_tt="FRICCIONANTE",2*(zb_Nq0+1)*TAN(RADIANS(zb_phi))*(1-0.4*zb_bm/zb_lm),"—")', formato="0.000", nombre="Ng",
            nota="Ec. 3.4.2.3.3d, con el Nq sin el factor de forma")
h.resultado("Peso volumétrico bajo el desplante, γ =",
            'IF(zb_tt="FRICCIONANTE",IF(zb_zw-zb_Df>=zb_bm,zb_gm,IF(zb_zw-zb_Df<=0,MAX(0,zb_gm-1),'
            'MAX(0,zb_gm-1)+(zb_zw-zb_Df)/zb_bm*(zb_gm-MAX(0,zb_gm-1)))),"—")', "t/m³", "0.000", "gb",
            nota="Ec. 3.4.2.3.5: γ = γ' + (Z/B)(γm − γ') si el agua está a menos de B bajo el desplante")
h.resultado("Capacidad de carga reducida, r =",
            'IF(zb_tt="r DEL ESTUDIO",zb_qe,IF(zb_tt="CAPACIDAD NETA",zb_FRt*zb_qe+zb_gm*zb_Df,'
            'IF(zb_tt="COHESIVO",zb_cu*zb_Nc*zb_FRt+zb_pv,IF(zb_tt="FRICCIONANTE",'
            '(zb_pve*(zb_Nq-1)+zb_gb*zb_bm*zb_Ng/2)*zb_FRt+zb_pv,"—"))))', "t/m²", "0.00", "r", destacado=True,
            nota="r del estudio · FR·qn + pv (3.3.4) · cu·Nc·FR + pv (3.4.2.3.2) · [p̄v(Nq − 1) + γBNγ/2]FR + pv (3.4.2.3.3a)")
revision("capacidad de carga, ΣQFc/A' < r", f'IF(OR(zb_tt="PRESION ADMISIBLE",{SIN_EQ}),0,zb_qef/zb_r)',
         "NTC-Cimentaciones 2023, 3.4.2.1 y 3.4.2.3.7 a 3.4.2.3.9", "rv_qa",
         estado=na_si(f'OR(zb_tt="PRESION ADMISIBLE",{SIN_EQ})'))

# ----------------------------------------------------------------------------- 10. REACCIÓN Y DIAGRAMAS
h.apartado("10. REACCIÓN PARA EL DISEÑO Y DIAGRAMAS A LO LARGO DE LA ZAPATA")
h.dato("Distribución de la reacción para el diseño =", "UNIFORME", nombre="dist", opciones=["UNIFORME", "LINEAL"],
       nota="UNIFORME: área efectiva, la de 9.3.2.4 (la del motor por omisión) · LINEAL: método rígido (com. 9.3.2.5: "
            "terreno firme o roca de la zona I)")
h.resultado("Distribución que se usa =",
            'CHOOSE(zb_modo,"UNIFORME en el área efectiva L\'·B\' (9.3.2.4)","LINEAL con toda la zapata en contacto",'
            '"LINEAL triangular a lo largo de L","LINEAL triangular a lo ancho de B")'
            '&IF(AND(zb_dist="LINEAL",zb_caso=4),": la resultante sale del núcleo en L y en B y la hoja usa el área efectiva","")',
            texto=True)
h.resultado("Peso que se resta a la presión, w = FC·γc·h + γr·(Df − h) =", "zb_FCp*zb_gc*zb_h/100+zb_gr*zb_rel", "t/m²", "0.000",
            "w", nota="9.4.7.6: la reacción y todas las fuerzas que actúan en el área")
SI_HAY = f'IF({SIN_EQ},0,'
h.resultado("Presión de diseño q = a + b·x + c·y: término a =",
            SI_HAY + 'CHOOSE(zb_modo,zb_q0,zb_aL-zb_bL*zb_L/2,-SIGN(zb_eL)*zb_qmu/(3*zb_u)*zb_xz,-SIGN(zb_eB)*zb_qmv/(3*zb_v)*zb_yz))',
            "t/m²", "0.000", "qa", nota="x desde el extremo izquierdo, y desde el eje")
h.resultado("Presión de diseño: pendiente en x, b =", SI_HAY + 'CHOOSE(zb_modo,0,zb_bL,SIGN(zb_eL)*zb_qmu/(3*zb_u),0))', "t/m³",
            "0.0000", "qb")
h.resultado("Presión de diseño: pendiente en y, c =", SI_HAY + 'CHOOSE(zb_modo,0,zb_cL,0,SIGN(zb_eB)*zb_qmv/(3*zb_v)))', "t/m³",
            "0.0000", "qc")
h.resultado("Zona con reacción a lo largo de L: desde x =",
            SI_HAY + 'CHOOSE(zb_modo,IF(zb_eL>=0,2*zb_eL,0),0,IF(zb_eL>0,zb_xz,0),0))', "m", "0.000", "s0")
h.resultado("Zona con reacción a lo largo de L: hasta x =",
            SI_HAY + 'CHOOSE(zb_modo,zb_s0+zb_Lp,zb_L,IF(zb_eL>0,zb_L,zb_xz),zb_L))', "m", "0.000", "s1")
h.resultado("Zona con reacción a lo ancho: desde y =",
            SI_HAY + 'CHOOSE(zb_modo,IF(zb_eB>=0,2*zb_eB-zb_B/2,-zb_B/2),-zb_B/2,-zb_B/2,IF(zb_eB>0,zb_yz,-zb_B/2)))', "m", "0.000", "y0")
h.resultado("Zona con reacción a lo ancho: hasta y =",
            SI_HAY + 'CHOOSE(zb_modo,zb_y0+zb_Bp,zb_B/2,zb_B/2,IF(zb_eB>0,zb_B/2,zb_yz)))', "m", "0.000", "y1")
h.resultado("Reacción del suelo por metro de zapata, p(x) = pa + pb·x: pa =", "(zb_y1-zb_y0)*(zb_qa+zb_qc*(zb_y0+zb_y1)/2)",
            "t/m", "0.000", "pa", nota="∫q dy en el ancho, dentro de la zona con reacción")
h.resultado("Reacción del suelo por metro: pb =", "(zb_y1-zb_y0)*zb_qb", "t/m²", "0.0000", "pb")
h.resultado("Peso que se resta por metro, w·B =", "zb_w*zb_B", "t/m", "0.000", "wB")
h.resultado("Momento positivo máximo (tensión abajo), Mu+ =", "MAX(0,MAX(" + qr(EST, F0, 17, F1, 17) + "))", "t·m", "0.00", "Mpos",
            destacado=True)
nota_dinamica(f'IF(zb_Mpos>0,"En x = "&FIXED(zb_xMpos,2,TRUE)&" m: "&zb_tMpos,"No hay momento positivo")')
h.resultado("Momento negativo máximo (tensión arriba), Mu− =", "-MIN(0,MIN(" + qr(EST, F0, 17, F1, 17) + "))", "t·m", "0.00", "Mneg",
            destacado=True)
nota_dinamica(f'IF(zb_Mneg>0,"En x = "&FIXED(zb_xMneg,2,TRUE)&" m: "&zb_tMneg,"No hay momento negativo")')
h.resultado("Cortante máximo a d de los paños, Vu =", "MAX(" + qr(EST, F0, 18, F1, 18) + ")", "t", "0.00", "Vud", destacado=True)
nota_dinamica(f'IF(zb_Vud>0,"En x = "&FIXED(zb_xVud,2,TRUE)&" m: "&zb_tVud,"Sin sección a d de los paños dentro de la zapata")')
h.nota("La tabla de estaciones (con los paños, los puntos a d de los paños y donde el cortante cruza cero) y las gráficas de "
       "cortante y momento están en la hoja DIAGRAMAS. M positivo con tensión abajo, por el cuerpo libre a la izquierda de "
       "cada estación (9.4.7.6).")

# ----------------------------------------------------------------------------- 11. PUNZONAMIENTO
h.apartado("11. CORTANTE EN DOS DIRECCIONES (PUNZONAMIENTO) DE CADA COLUMNA")
h.resultado("Factor de resistencia, FR =", 'IF(zb_sis="SI",0.65,0.75)', formato="0.00", nombre="FRv",
            nota="Tabla 3.8.2.1: 0.75; 0.65 con sismo (inciso d)")
h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04·d)) ≤ 1 =", 'IF(zb_nols="SI",1,MIN(1,SQRT(2/(1+0.04*zb_dp))))',
            formato="0.000", nombre="lsp", nota="Ec. 5.5.3.2.1.b (1 si se desprecia por 9.3.1.6)")
PU_FILAS = {1: (22, 30), 2: (33, 41)}  # renglones de las secciones candidatas de cada columna en _PUNZONAMIENTO
PU_GOB = {1: q(PUN, 20, 2), 2: q(PUN, 20, 3)}


def pu(i, col):
    """Lo que dice la seccion que rige de la columna i en la columna «col» de _PUNZONAMIENTO."""
    f1, f2 = PU_FILAS[i]
    return f"INDEX({qr(PUN, f1, col, f2, col)},{PU_GOB[i]})"


for i in (1, 2):
    h.resultado(f"Columna {i}: sección crítica que rige =", pu(i, 4), texto=True, nombre=f"sec{i}",
                nota="5.6.3.1.1: a d/2 del paño, recortada por los bordes; cerca de un borde, también hasta él")
    h.resultado(f"Columna {i}: lados de la sección y αs =", f'FIXED({pu(i, 14)},0,TRUE)&" lados, αs = "&FIXED({pu(i, 52)},0,TRUE)',
                texto=True, nombre=f"lad{i}", nota="Tabla 5.6.2.1.1: 40 interior, 30 de borde, 20 de esquina")
    h.resultado(f"Columna {i}: perímetro crítico, bo =", pu(i, 17), "cm", "0.0", f"bo{i}")
    h.resultado(f"Columna {i}: fuerza cortante neta, Vu = Pu − (q − w)·área interior =", pu(i, 36) + "/1000", "t", "0.00", f"Vp{i}",
                nota="9.4.9.2 y 9.4.7.6")
    h.resultado(f"Columna {i}: momentos que se transmiten, Msc en L y en B =",
                f'FIXED({pu(i, 37)}/100000,2,TRUE)&" y "&FIXED({pu(i, 38)}/100000,2,TRUE)&" t·m"', texto=True,
                nota="Al centroide de la sección, con la excentricidad de la carga y de la reacción")
    h.resultado(f"Columna {i}: fracciones por cortante, γv en L y en B =",
                f'FIXED({pu(i, 41)},3,TRUE)&" y "&FIXED({pu(i, 42)},3,TRUE)', texto=True,
                nota="Ecs. 6.7.4.2.2.2 y 6.7.4.4.2.3; no cuentan si Msc ≤ 0.2·Vu·d (6.7.4.4.2.2)")
    h.resultado(f"Columna {i}: esfuerzo cortante máximo, vu = Vu/(bo·d) + γv·Msc·c/J =", pu(i, 51), "kg/cm²", "0.00", f"vu{i}",
                nota="6.7.4.4.2")
    h.resultado(f"Columna {i}: resistencia, vcR =", pu(i, 56), "kg/cm²", "0.00", f"vc{i}")
    nota_dinamica(f'"Tabla 5.6.2.1.1, expresión "&{pu(i, 57)}&"); β = "&FIXED({q(PUN, 15 + i, 8)},2,TRUE)')
    revision(f"cortante en dos direcciones de la columna {i}, vu ≤ vcR", f"IF({SIN_EQ},0,zb_vu{i}/zb_vc{i})",
             "NTC-Concreto 2023, 5.6.2.1.1, 6.7.4.4.2 y 9.4.9", f"rv_p{i}", estado=na_si(SIN_EQ))

# ----------------------------------------------------------------------------- 12. FLEXIÓN LONGITUDINAL


def flexion(etq, b, d, As, suf):
    """
    El momento resistente de una seccion rectangular b x h con el acero As a la profundidad d (cm),
    como Flexion.Resistencia: compatibilidad de deformaciones (3.6), con c = a/β1 si el acero fluye
    y, si no, c de la ecuacion de equilibrio con fs = Es·εs; FR de la tabla 3.8.2.2 con εt.
    """
    h.resultado(f"{etq}: bloque de compresión, a = As·fy/(f''c·b) =", f"IF({As}>0,{As}*zb_fy/(zb_fpc*{b}),0)", "cm", "0.00",
                f"a{suf}", nota="3.6.1: el bloque equivalente, con el acero en fluencia")
    h.resultado(f"{etq}: eje neutro, c =",
                f"IF({As}>0,IF(0.003*({d}-zb_a{suf}/zb_b1c)/(zb_a{suf}/zb_b1c)>=zb_fy/2000000,zb_a{suf}/zb_b1c,"
                f"(-{As}*6000+SQRT(({As}*6000)^2+4*zb_fpc*{b}*zb_b1c*{As}*6000*{d}))/(2*zb_fpc*{b}*zb_b1c)),0)",
                "cm", "0.00", f"c{suf}", nota="c = a/β1 si el acero fluye (εs ≥ fy/Es); si no, con fs = Es·εs")
    h.resultado(f"{etq}: deformación del acero, εt = 0.003·(d − c)/c =", f"IF(zb_c{suf}>0,0.003*({d}-zb_c{suf})/zb_c{suf},0)",
                formato="0.0000", nombre=f"et{suf}")
    h.resultado(f"{etq}: factor de resistencia, FR =",
                f"IF(zb_et{suf}>=zb_ety+0.003,0.9,IF(zb_et{suf}<=zb_ety,0.65,0.65+0.25*(zb_et{suf}-zb_ety)/0.003))",
                formato="0.000", nombre=f"FR{suf}", nota="Tabla 3.8.2.2 con εt")
    h.resultado(f"{etq}: momento resistente, MR = FR·As·fy·(d − a/2) =",
                f"IF({As}>0,zb_FR{suf}*IF(zb_et{suf}>=zb_fy/2000000,{As}*zb_fy*({d}-zb_a{suf}/2),"
                f"zb_fpc*{b}*zb_b1c*zb_c{suf}*({d}-zb_b1c*zb_c{suf}/2))/100000,0)", "t·m", "0.00", f"MR{suf}", destacado=True,
                nota="Ec. 5.2.2.1.1.1 con el FR de εt")


h.apartado("12. FLEXIÓN LONGITUDINAL (la zapata como viga de ancho B)")
h.resultado("Lecho inferior: varillas en el ancho, n = ⌈(B − 2r)/s⌉ + 1 =",
            "MAX(0,ROUNDUP(MAX(0,zb_B*100-2*zb_rec)/zb_si-0.000000001,0))+1", formato="0", nombre="ni",
            nota="Como ParrillasDeCimentacion: la separación real no pasa de s")
h.resultado("Lecho inferior: acero colocado, As = n·ab =", f"zb_ni*{ab('zb_vi')}", "cm²", "0.00", "Asi")
h.resultado("Acero mínimo de cada lecho en tensión, As,mín = 0.0018·B·h =", "0.0018*zb_B*100*zb_h", "cm²", "0.00", "Asmin",
            nota="6.7.6.1.1 (por 9.4.7.2)")
h.resultado("Separación máxima, smáx = mín(2h, 45 cm) =", "MIN(2*zb_h,45)", "cm", "0.0", "smax", nota="6.7.7.2.2")
flexion("Lecho inferior", "zb_B*100", "zb_dl", "zb_Asi", "i")
h.resultado("Momento positivo de diseño (apartado 10), Mu+ =", "zb_Mpos", "t·m", "0.00")
revision("flexión longitudinal del lecho inferior, Mu+ ≤ MR", f"IF({SIN_EQ},0,zb_Mpos/zb_MRi)",
         "NTC-Concreto 2023, 9.4.7.2, 9.4.7.6 y 5.2", "rv_fi", estado=na_si(SIN_EQ))
revision("acero mínimo del lecho inferior, As ≥ 0.0018·B·h", "zb_Asmin/zb_Asi", "NTC-Concreto 2023, 6.7.6.1.1", "rv_ami")
revision("separación del lecho inferior, s ≤ mín(2h, 45 cm)", "zb_si/zb_smax", "NTC-Concreto 2023, 6.7.7.2.2", "rv_si")
revision("sección del lecho inferior controlada por tensión, εt ≥ εty + 0.003", "(zb_ety+0.003)/zb_eti",
         "NTC-Concreto 2023, 6.7.3.3.1 y tabla 3.8.2.2", "rv_ti")
h.resultado("Lecho superior: varillas en el ancho, n =",
            'IF(zb_ls="SI",MAX(0,ROUNDUP(MAX(0,zb_B*100-2*zb_rec)/zb_ss-0.000000001,0))+1,0)', formato="0", nombre="ns")
h.resultado("Lecho superior: acero colocado, As = n·ab =", f"zb_ns*{ab('zb_vs')}", "cm²", "0.00", "Ass")
flexion("Lecho superior", "zb_B*100", "zb_ds", "zb_Ass", "s")
h.resultado("Momento negativo de diseño (apartado 10), Mu− =", "zb_Mneg", "t·m", "0.00")
h.resultado("Sin lecho superior: MR del concreto simple = 0.60·1.33·√f'c·B·(h − 5)²/6 =",
            "0.6*1.33*SQRT(zb_fc)*zb_B*100*MAX(0,zb_h-5)^2/6/100000", "t·m", "0.00", "MRcs",
            nota="12.1.2 y 12.5.2.1: FR = 0.60, con h − 5 cm")
NEG = "zb_Mneg>0.000000001"
revision("flexión longitudinal del lecho superior, Mu− ≤ MR", f'IF(AND(zb_hay="SI",zb_ls="SI",{NEG}),zb_Mneg/zb_MRs,0)',
         "NTC-Concreto 2023, 9.4.7.2 y 5.2", "rv_fs", estado=na_si(f'OR({SIN_EQ},zb_ls<>"SI",NOT({NEG}))'))
revision("acero mínimo del lecho superior, As ≥ 0.0018·B·h", f'IF(AND(zb_hay="SI",zb_ls="SI",{NEG}),zb_Asmin/zb_Ass,0)',
         "NTC-Concreto 2023, 6.7.6.1.1: cerca de la cara en tensión", "rv_ams",
         estado=na_si(f'OR({SIN_EQ},zb_ls<>"SI",NOT({NEG}))'))
revision("separación del lecho superior, s ≤ mín(2h, 45 cm)", f'IF(AND(zb_hay="SI",zb_ls="SI",{NEG}),zb_ss/zb_smax,0)',
         "NTC-Concreto 2023, 6.7.7.2.2", "rv_ss", estado=na_si(f'OR({SIN_EQ},zb_ls<>"SI",NOT({NEG}))'))
revision("momento negativo sin lecho superior (concreto simple), Mu− ≤ MR",
         f'IF(AND(zb_hay="SI",zb_ls<>"SI",{NEG}),zb_Mneg/zb_MRcs,0)',
         "NTC-Concreto 2023, 12.1.2 y 12.5.2.1: con tensión arriba debe llevar lecho superior", "rv_cs",
         estado=na_si(f'OR({SIN_EQ},zb_ls="SI",NOT({NEG}))'))

# ----------------------------------------------------------------------------- 13. CORTANTE EN UNA DIRECCIÓN
h.apartado("13. CORTANTE EN UNA DIRECCIÓN (a d de los paños)")
h.dato("¿Despreciar el factor de tamaño λs? =", "NO", nombre="nols", opciones=["NO", "SI"],
       nota="9.3.1.6 lo permite en cimentaciones apoyadas longitudinalmente en el terreno; el motor no lo desprecia por omisión")
h.resultado("Cuantía del lecho inferior, ρ = As/(B·dL) =", "zb_Asi/(zb_B*100*zb_dl)", formato="0.00000", nombre="rho")
h.resultado("Factor de tamaño, λs = √(2/(1 + 0.04·dL)) ≤ 1 =", 'IF(zb_nols="SI",1,MIN(1,SQRT(2/(1+0.04*zb_dl))))',
            formato="0.000", nombre="lsl", nota="Ec. 5.5.3.2.1.b")
h.resultado("Resistencia, VcR = 0.75·2·λs·ρ^(1/3)·√f'c·B·dL =",
            "0.75*2*zb_lsl*zb_rho^(1/3)*SQRT(MIN(zb_fc,1000))*zb_B*100*zb_dl/1000", "t", "0.00", "VcR", destacado=True,
            nota="Ec. 5.5.3.2.1.a, sin refuerzo transversal; FR = 0.75")
h.resultado("Cortante a d de los paños (apartado 10), Vu =", "zb_Vud", "t", "0.00")
revision("cortante longitudinal a d de los paños, Vu ≤ VcR", f"IF({SIN_EQ},0,zb_Vud/zb_VcR)",
         "NTC-Concreto 2023, 9.4.8.2 y 5.5.3.2.1", "rv_v", estado=na_si(SIN_EQ))

# ----------------------------------------------------------------------------- 14. FLEXIÓN TRANSVERSAL
h.apartado("14. FLEXIÓN TRANSVERSAL (franja bajo cada columna)")
h.nota("Bajo cada columna, una franja de ancho c + d (la columna más d/2 a cada lado) toma la carga de la columna repartida "
       "uniforme en B y trabaja en voladizo desde el paño: el criterio usual de las zapatas combinadas y el del motor (la NTC "
       "no fija ese ancho). Fuera de las franjas, el acero mínimo.")
for i in (1, 2):
    h.resultado(f"Columna {i}: ancho de la franja, bF = mín(L, c{i}L + dT) =", f"MIN(zb_L*100,zb_a{i}+zb_dt)", "cm", "0.0", f"bf{i}")
    h.resultado(f"Columna {i}: volado transversal desde el paño, (B − c{i}B)/2 =", f"MAX(0,zb_B*100-zb_b{i})/2", "cm", "0.0", f"vo{i}")
    h.resultado(f"Columna {i}: momento en el paño, MuT = (Pu/B)·volado²/2 =",
                f"MAX(0,zb_P{i}*1000/(zb_B*100)*zb_vo{i}^2/2/100000)", "t·m", "0.00", f"MT{i}",
                nota="9.4.7.4: la carga de la columna repartida en B (0 con la columna a tensión, como el motor)")
    h.resultado(f"Columna {i}: varillas en la franja, n = ⌊bF/s⌋ + 1 =", f"INT(zb_bf{i}/zb_sf+0.000000001)+1", formato="0",
                nombre=f"nf{i}")
    h.resultado(f"Columna {i}: acero en la franja, As = n·ab =", f"zb_nf{i}*{ab('zb_vf')}", "cm²", "0.00", f"Asf{i}")
    flexion(f"Columna {i}, franja", f"zb_bf{i}", "zb_dt", f"zb_Asf{i}", f"f{i}")
    revision(f"flexión transversal en la franja de la columna {i}, MuT ≤ MR", f"IF({SIN_EQ},0,zb_MT{i}/zb_MRf{i})",
             "NTC-Concreto 2023, 9.4.7.2 y 5.2", f"rv_ft{i}", estado=na_si(SIN_EQ))
    revision(f"acero mínimo en la franja de la columna {i}, As ≥ 0.0018·bF·h", f"0.0018*zb_bf{i}*zb_h/zb_Asf{i}",
             "NTC-Concreto 2023, 6.7.6.1.1", f"rv_af{i}")
h.resultado("Fuera de las franjas: acero transversal por cm, ab/s =", f"{ab('zb_vt')}/zb_st", "cm²/cm", "0.0000", "AsT")
revision("acero transversal fuera de las franjas, ab/s ≥ 0.0018·h", "0.0018*zb_h/zb_AsT",
         "NTC-Concreto 2023, 6.7.6.1.1 y 13.8.2.1.1", "rv_at")
revision("separación de las varillas transversales, máx(s, sF) ≤ mín(2h, 45 cm)", "MAX(zb_st,zb_sf)/zb_smax",
         "NTC-Concreto 2023, 6.7.7.2.2", "rv_st")

# ----------------------------------------------------------------------------- 15. ANCLAJE
h.apartado("15. ANCLAJE DEL REFUERZO DESDE LAS SECCIONES CRÍTICAS")
h.nota("Recta si cabe Ld (14.4.2); si no, con doblez estándar y Ldh (14.4.3), como la zapata aislada del motor "
       "(ParrillasDeCimentacion.Anclaje). La sección crítica es la de flexión (9.2.5.4); lo disponible es hasta el extremo de "
       "la varilla, menos el recubrimiento.")
h.resultado("Varilla inferior longitudinal: Ld recta =", ld("zb_vi"), "cm", "0.0", "Ldi", nota="Tabla 14.4.2.4, mínimo 30 cm")
h.resultado("Varilla inferior longitudinal: Ldh con doblez estándar =", ldh("zb_vi"), "cm", "0.0", "Ldhi",
            nota="14.4.3.1; ψr = 0.7 con recubrimiento ≥ 6.5 cm")


def anclaje(etq, disponible, Ld, Ldh, aplica, nombre, nota):
    """La varilla va recta si cabe Ld; si no, con doblez si cabe Ldh (ParrillasDeCimentacion.Anclaje)."""
    h.resultado(f"{etq}: longitud disponible =", disponible, "cm", "0.0", f"dis{nombre}")
    h.resultado(f"{etq}: la varilla va =",
                f'IF(NOT({aplica}),"—",IF(zb_dis{nombre}>={Ld},"RECTA (cabe Ld)","CON DOBLEZ ESTÁNDAR (no cabe Ld)"))', texto=True)
    revision(f"anclaje {etq[0].lower() + etq[1:]}",
             f"IF({aplica},IF(zb_dis{nombre}<=0,99,IF(zb_dis{nombre}>={Ld},{Ld},{Ldh})/zb_dis{nombre}),0)", nota,
             f"rv_an{nombre}", estado=na_si(f"NOT({aplica})"))


MCARA = {1: q(EST, 25, 16), 2: q(EST, 32, 16)}  # M en el pano izquierdo de C-1 y en el derecho de C-2 (filas 25 y 32)
anclaje("Del lecho inferior en el volado izquierdo", "zb_voi*100-zb_rec", "zb_Ldi", "zb_Ldhi",
        f'AND(zb_hay="SI",zb_voi>0.0001,{MCARA[1]}>0.00001)', "i1",
        "NTC-Concreto 2023, 9.2.5.4, 14.4.2 y 14.4.3: desde el paño de la columna 1")
anclaje("Del lecho inferior en el volado derecho", "zb_vod*100-zb_rec", "zb_Ldi", "zb_Ldhi",
        f'AND(zb_hay="SI",zb_vod>0.0001,{MCARA[2]}>0.00001)', "i2",
        "NTC-Concreto 2023, 9.2.5.4, 14.4.2 y 14.4.3: desde el paño de la columna 2")
h.resultado("Varilla superior: Ld recta =", ld("zb_vs", "zb_h-zb_rec-zb_dbs>30"), "cm", "0.0", "Lds",
            nota="ψp = 1.3: más de 30 cm de concreto fresco debajo")
h.resultado("Varilla superior: Ldh con doblez estándar =", ldh("zb_vs"), "cm", "0.0", "Ldhs")
anclaje("Del lecho superior desde la sección de Mu−", "MIN(zb_xMneg,zb_L-zb_xMneg)*100-zb_rec", "zb_Lds", "zb_Ldhs",
        f'AND(zb_hay="SI",zb_ls="SI",{NEG})', "s", "NTC-Concreto 2023, 9.2.5.4, 14.4.2 y 14.4.3: al extremo más cercano")
h.resultado("Varilla de las franjas: Ld recta =", ld("zb_vf"), "cm", "0.0", "Ldf")
h.resultado("Varilla de las franjas: Ldh con doblez estándar =", ldh("zb_vf"), "cm", "0.0", "Ldhf")
for i in (1, 2):
    anclaje(f"De la franja de la columna {i}", f"zb_vo{i}-zb_rec", "zb_Ldf", "zb_Ldhf", f'AND(zb_hay="SI",zb_MT{i}>0)', f"f{i}",
            "NTC-Concreto 2023, 9.2.5.4, 14.4.2 y 14.4.3: desde el paño, en B")

# ----------------------------------------------------------------------------- 16. TEXTOS
h.apartado("16. TEXTOS DEL RESUMEN")
h.resultado("Texto zapata =",
            'zb_nom&": L = "&FIXED(zb_L,2,TRUE)&" m · B = "&FIXED(zb_B,2,TRUE)&" m · h = "&FIXED(zb_h,0,TRUE)&" cm · Df = "'
            '&FIXED(zb_Df,2,TRUE)&" m · f\'c = "&FIXED(zb_fc,0,TRUE)&" kg/cm²"', texto=True, nombre="tx_z")
h.resultado("Texto columnas =",
            'zb_n1&" "&FIXED(zb_a1,0,TRUE)&"×"&FIXED(zb_b1,0,TRUE)&" en x = "&FIXED(zb_x1,2,TRUE)&" m (Pu = "&FIXED(zb_P1,1,TRUE)'
            '&" t) · "&zb_n2&" "&FIXED(zb_a2,0,TRUE)&"×"&FIXED(zb_b2,0,TRUE)&" en x = "&FIXED(zb_x2,2,TRUE)&" m (Pu = "'
            '&FIXED(zb_P2,1,TRUE)&" t)"', texto=True, nombre="tx_c")
h.resultado("Texto terreno =",
            'IF(zb_hay<>"SI","Sin equilibrio: la resultante cae fuera de la zapata",'
            'IF(zb_tt="PRESION ADMISIBLE","Servicio: qmáx = "&IF(ISNUMBER(zb_qmaxs),FIXED(zb_qmaxs,2,TRUE),"—")&" t/m² · qadm = "'
            '&FIXED(zb_qe,2,TRUE)&" t/m²","ΣQFc/A\' = "&FIXED(zb_qef,2,TRUE)&" t/m² · r = "'
            '&IF(ISNUMBER(zb_r),FIXED(zb_r,2,TRUE),"—")&" t/m²"))&" · eL = "&FIXED(IF(ABS(zb_eL)<0.0005,0,zb_eL),3,TRUE)'
            '&" m · eB = "&FIXED(IF(ABS(zb_eB)<0.0005,0,zb_eB),3,TRUE)&" m"',
            texto=True, nombre="tx_q")
h.resultado("Texto armado =",
            '"Longitudinal: abajo "&FIXED(zb_ni,0,TRUE)&" #"&zb_vi&" @ "&FIXED(zb_si,1,TRUE)&" cm, arriba "'
            '&IF(zb_ls="SI",FIXED(zb_ns,0,TRUE)&" #"&zb_vs&" @ "&FIXED(zb_ss,1,TRUE)&" cm","sin lecho")&" · Transversal: #"&zb_vt'
            '&" @ "&FIXED(zb_st,1,TRUE)&" cm, franjas #"&zb_vf&" @ "&FIXED(zb_sf,1,TRUE)&" cm"', texto=True, nombre="tx_a")
h.resultado("Texto D/C que gobierna =", f'{q(RES, 2, 2)}&": D/C = "&FIXED({q(RES, 2, 3)},2,TRUE)', texto=True, nombre="tx_g")
h.finalizar()
estado, cuantas = h._resumen
lb.nombre("zb_estado", rango(HOJA, estado, 3))
lb.nombre("zb_nocumplen", rango(HOJA, cuantas, 3))

# ============================================================================= _RESUMEN (oculta)
# Los casos del metodo rigido, el modo de la reaccion de diseno y sus auxiliares, y la revision que
# gobierna. Hoja auxiliar: no va en la memoria.
s_enc = es.xf(9, True, relleno=RELLENO_APARTADO)
s_val = es.xf(9, formato="General")
s_txt = es.xf(9, formato="@")
hr.ancho(1, 52)
hr.ancho(2, 60)
hr.ancho(3, 14)
hr.poner(1, 1, "Auxiliares de la hoja ZAPATA COMBINADA (no se imprime).", estilo=s_enc)
filas_g = [f for _, f in GOBIERNAN]
G1, G2 = 30, 30 + len(GOBIERNAN) - 1
hr.poner(2, 1, "La revisión que gobierna (la D/C mayor) =", estilo=s_txt)
hr.poner(2, 2, formula=f"INDEX($A${G1}:$A${G2},MATCH(MAX($B${G1}:$B${G2}),$B${G1}:$B${G2},0))", estilo=s_txt)
hr.poner(2, 3, formula=f"MAX($B${G1}:$B${G2})", estilo=s_val)
AUX = [
    # (nombre, etiqueta, formula)
    ("caso", "Caso del método rígido de diseño: 0 sin equilibrio, 1 en el núcleo, 2 triangular en L, 3 en B, 4 fuera en los dos",
     f'IF({SIN_EQ},0,IF(zb_k<=1.000000000001,1,IF(ABS(zb_eB)<=0.000000001*zb_B,2,IF(ABS(zb_eL)<=0.000000001*zb_L,3,4))))'),
    ("casos", "Caso del método rígido de servicio",
     'IF(OR(zb_PTs<=0,ABS(zb_eLs)>=zb_L/2,ABS(zb_eBs)>=zb_B/2),0,IF(zb_ks<=1.000000000001,1,'
     'IF(ABS(zb_eBs)<=0.000000001*zb_B,2,IF(ABS(zb_eLs)<=0.000000001*zb_L,3,4))))'),
    ("modo", "Reacción de diseño: 1 uniforme en el área efectiva, 2 lineal en contacto total, 3 triangular en L, 4 en B",
     'IF(zb_dist="LINEAL",CHOOSE(zb_caso+1,1,2,3,4,1),1)'),
    ("q0", "Uniforme: q0 = ΣQFc/A' (t/m²)", f"IF({SIN_EQ},0,zb_PT/zb_Ap)"),
    ("aL", "Lineal: P/A (t/m²)", "zb_PT/zb_A"),
    ("bL", "Lineal: 12·P·eL/(B·L³) (t/m³)", "12*zb_PT*zb_eL/(zb_B*zb_L^3)"),
    ("cL", "Lineal: 12·P·eB/(L·B³) (t/m³)", "12*zb_PT*zb_eB/(zb_L*zb_B^3)"),
    ("u", "Triangular en L: u = L/2 − |eL| (m)", "MAX(0.000000001,zb_L/2-ABS(zb_eL))"),
    ("qmu", "Triangular en L: qmáx = 2P/(3·u·B) (t/m²)", "2*zb_PT/(3*zb_u*zb_B)"),
    ("xz", "Triangular en L: x donde la presión es cero (m)", "IF(zb_eL>0,zb_L-3*zb_u,3*zb_u)"),
    ("v", "Triangular en B: v = B/2 − |eB| (m)", "MAX(0.000000001,zb_B/2-ABS(zb_eB))"),
    ("qmv", "Triangular en B: qmáx = 2P/(3·v·L) (t/m²)", "2*zb_PT/(3*zb_v*zb_L)"),
    ("yz", "Triangular en B: y donde la presión es cero (m)", "IF(zb_eB>0,zb_B/2-3*zb_v,-zb_B/2+3*zb_v)"),
    ("xMpos", "x del momento positivo máximo (m)", f"IF(zb_Mpos>0,INDEX({qr(EST, F0, 4, F1, 4)},MATCH(zb_Mpos,{qr(EST, F0, 17, F1, 17)},0)),0)"),
    ("tMpos", "Dónde está", f'IF(zb_Mpos>0,INDEX({qr(EST, F0, 3, F1, 3)},MATCH(zb_Mpos,{qr(EST, F0, 17, F1, 17)},0)),"")'),
    ("xMneg", "x del momento negativo máximo (m)", f"IF(zb_Mneg>0,INDEX({qr(EST, F0, 4, F1, 4)},MATCH(-zb_Mneg,{qr(EST, F0, 17, F1, 17)},0)),0)"),
    ("tMneg", "Dónde está", f'IF(zb_Mneg>0,INDEX({qr(EST, F0, 3, F1, 3)},MATCH(-zb_Mneg,{qr(EST, F0, 17, F1, 17)},0)),"")'),
    ("xVud", "x del cortante máximo a d de los paños (m)", f"IF(zb_Vud>0,INDEX({qr(EST, F0, 4, F1, 4)},MATCH(zb_Vud,{qr(EST, F0, 18, F1, 18)},0)),0)"),
    ("tVud", "Dónde está", f'IF(zb_Vud>0,INDEX({qr(EST, F0, 3, F1, 3)},MATCH(zb_Vud,{qr(EST, F0, 18, F1, 18)},0)),"")'),
]
assert 3 + len(AUX) < G1 - 1
for k, (nm, etq, fo) in enumerate(AUX):
    f = 4 + k
    hr.poner(f, 1, etq, estilo=s_txt)
    hr.poner(f, 2, formula=fo, estilo=s_val)
    lb.nombre("zb_" + nm, q(RES, f, 2))
hr.poner(G1 - 1, 1, "Revisiones que pueden gobernar", estilo=s_enc)
hr.poner(G1 - 1, 2, "D/C", estilo=s_enc)
for k, (etq, fila) in enumerate(GOBIERNAN):
    f = G1 + k
    hr.poner(f, 1, etq, estilo=s_txt)
    hr.poner(f, 2, formula=f"IF(ISNUMBER({q(HOJA, fila, 3)}),{q(HOJA, fila, 3)},0)", estilo=s_val)
    hr.poner(f, 3, formula=q(HOJA, fila, 4), estilo=s_txt)

# ============================================================================= _ESTACIONES (oculta)
# Una fila por estacion candidata (sin ordenar) con V(x) y M(x) cerrados; a la derecha, las mismas
# ordenadas por x para la tabla de DIAGRAMAS y las graficas (#N/A en las que no van).
#
# La reaccion por metro es p(x) = pa + pb·x en [s0, s1] y cero fuera; con t = máx(s0, mín(x, s1)):
#   R(x) = ∫p = pa(t − s0) + pb(t² − s0²)/2
#   Mp(x) = ∫p·(x − ξ) = pa[x(t − s0) − (t² − s0²)/2] + pb[x(t² − s0²)/2 − (t³ − s0³)/3]
#   V(x) = R − wB·x − Σ Pni      M(x) = Mp − wB·x²/2 − Σ [Pni(x − xi) − Mi]  (columnas a la izquierda)
# con Pni = Pui − Δi (el relleno no esta sobre la columna), que es el cuerpo libre del motor
# (CortanteLongitudinal y MomentoLongitudinal), exacto: la presion es lineal por tramos. En el eje de una columna hay dos estaciones, a la izquierda y a la derecha de la
# carga («lado» 0 y 1).
he.ancho(1, 6)
he.ancho(2, 14)
he.ancho(3, 44)
for c in range(4, 34):
    he.ancho(c, 12)
he.poner(1, 1, "Estaciones de los diagramas de la hoja ZAPATA COMBINADA (no se imprime): x desde el extremo izquierdo, m.",
         estilo=s_enc)
enc = ["k", "Tipo", "Etiqueta", "x", "Lado", "Válida", "Clave", "t", "I1", "I2", "Dentro", "Incluida", "q (t/m²)",
       "Neta (t/m)", "V (t)", "M (t·m)", "M diseño", "|V| a d"]
for j, t in enumerate(enc):
    he.poner(3, 1 + j, t, estilo=s_enc)
enc2 = ["k", "Clave ordenada", "Fila", "x", "V+", "V−", "M+", "M−"]
for j, t in enumerate(enc2):
    he.poner(3, 20 + j, t, estilo=s_enc)
for j, t in enumerate(["x", "VcR", "−VcR", "MR inf.", "−MR sup."]):
    he.poner(3, 29 + j, t, estilo=s_enc)

# Las 47 candidatas: (tipo, etiqueta (formula de texto), x, lado, valida)
cand = []
for k in range(21):
    et = '"Extremo izquierdo"' if k == 0 else ('"Extremo derecho"' if k == 20 else '""')
    cand.append(("malla", et, f"zb_L*{k}/20", 0, None))
for i in (1, 2):
    n = f"zb_n{i}"
    cand.append(("paño", f'"Paño izquierdo de "&{n}', f"zb_x{i}-zb_a{i}/200", 0, "pos"))
    cand.append(("eje", f'"Eje de "&{n}&", a la izquierda de su carga"', f"zb_x{i}", 0, "pos"))
    cand.append(("eje", f'"Eje de "&{n}&", a la derecha de su carga"', f"zb_x{i}", 1, "pos"))
    cand.append(("paño", f'"Paño derecho de "&{n}', f"zb_x{i}+zb_a{i}/200", 0, "pos"))
cand.append(("reacción", '"Empieza la reacción del suelo"', "zb_s0", 0, "dentro"))
cand.append(("reacción", '"Termina la reacción del suelo"', "zb_s1", 0, "dentro"))
cand.append(("a d", '"A d del paño izquierdo de "&zb_n1&" (cortante)"', "zb_x1-zb_a1/200-zb_dl/100", 0, "d"))
cand.append(("a d", '"A d del paño derecho de "&zb_n1&" (cortante)"', "zb_x1+zb_a1/200+zb_dl/100", 0, "d"))
cand.append(("a d", '"A d del paño izquierdo de "&zb_n2&" (cortante)"', "zb_x2-zb_a2/200-zb_dl/100", 0, "d"))
cand.append(("a d", '"A d del paño derecho de "&zb_n2&" (cortante)"', "zb_x2+zb_a2/200+zb_dl/100", 0, "d"))
# Las estaciones del motor mas cercanas a los extremos (cada 2.5 cm desde el izquierdo, sin los extremos): el motor
# busca ahi los maximos (antes, sin cargas, junto al extremo derecho quedaba el «maximo» del cuerpo libre que no
# cerraba; ahora cierra y ahi el momento es casi cero).
cand.append(("motor", '"Junto al extremo izquierdo"', "0.025", 0, "d"))
cand.append(("motor", '"Junto al extremo derecho"', "(ROUNDUP(zb_L*100/2.5-0.000000001,0)-1)*2.5/100", 0, "d"))
for j in range(5):
    for m in range(2):
        fr_ = TR0 + j
        xr = f"IF(${'N' if m == 0 else 'O'}${fr_}=1,${'L' if m == 0 else 'M'}${fr_},0)"
        cand.append(("V = 0", '"Cortante nulo, V = 0 (momento máximo)"', xr, 0, f"raiz{m}:{fr_}"))
assert len(cand) == F1 - F0 + 1

for k, (tipo, et, x, lado, val) in enumerate(cand):
    f = F0 + k
    he.poner(f, 1, k + 1, estilo=s_val)
    he.poner(f, 2, tipo, estilo=s_txt)
    he.poner(f, 3, formula=et, estilo=s_txt)
    he.poner(f, 4, formula=x, estilo=s_val)
    he.poner(f, 5, lado, estilo=s_val)
    if val is None:
        # Un punto de la malla no va si coincide con una estacion de las otras (que dice mas).
        v = f"IF(SUMPRODUCT(($F${F0 + 21}:$F${F1}=1)*(ABS($D${F0 + 21}:$D${F1}-D{f})<0.000001))>0,0,1)"
    elif val == "pos":
        v = f"IF(AND(D{f}>=-0.000001,D{f}<=zb_L+0.000001),1,0)"
    elif val == "dentro":
        v = f'IF(AND(zb_hay="SI",D{f}>{TOL},D{f}<zb_L-{TOL}),1,0)'
    elif val == "d":
        v = f"IF(AND(D{f}>{TOL},D{f}<zb_L-{TOL},K{f}=0),1,0)"
    else:
        m, fr_ = val[4:].split(":")
        v = f"${'N' if m == '0' else 'O'}${fr_}"
    he.poner(f, 6, formula=v, estilo=s_val)
    he.poner(f, 7, formula=f"IF(F{f}=1,D{f}+A{f}*0.000000001,{NO_VALIDA}+A{f})", estilo=s_val)
    he.poner(f, 8, formula=f"MAX(zb_s0,MIN(D{f},zb_s1))", estilo=s_val)
    he.poner(f, 9, formula=f"IF(D{f}>zb_x1+{TOLJ},1,IF(D{f}<zb_x1-{TOLJ},0,E{f}))", estilo=s_val)
    he.poner(f, 10, formula=f"IF(D{f}>zb_x2+{TOLJ},1,IF(D{f}<zb_x2-{TOLJ},0,E{f}))", estilo=s_val)
    he.poner(f, 11, formula=(f"IF(OR(AND(D{f}>zb_x1-zb_a1/200+{TOL},D{f}<zb_x1+zb_a1/200-{TOL}),"
                             f"AND(D{f}>zb_x2-zb_a2/200+{TOL},D{f}<zb_x2+zb_a2/200-{TOL})),1,0)"), estilo=s_val)
    he.poner(f, 12, formula=f"IF(AND(F{f}=1,K{f}=0,D{f}>{TOL},D{f}<zb_L-{TOL}),1,0)", estilo=s_val)
    he.poner(f, 13, formula=f"IF(AND(D{f}>=zb_s0,D{f}<=zb_s1,zb_s1>zb_s0),(zb_pa+zb_pb*D{f})/zb_B,0)", estilo=s_val)
    he.poner(f, 14, formula=f"M{f}*zb_B-zb_wB", estilo=s_val)
    he.poner(f, 15, formula=(f"zb_pa*(H{f}-zb_s0)+zb_pb*(H{f}^2-zb_s0^2)/2-zb_wB*D{f}-I{f}*zb_Pn1-J{f}*zb_Pn2"), estilo=s_val)
    he.poner(f, 16, formula=(f"zb_pa*(D{f}*(H{f}-zb_s0)-(H{f}^2-zb_s0^2)/2)+zb_pb*(D{f}*(H{f}^2-zb_s0^2)/2-(H{f}^3-zb_s0^3)/3)"
                             f"-zb_wB*D{f}^2/2-I{f}*(zb_Pn1*(D{f}-zb_x1)-zb_ML1)-J{f}*(zb_Pn2*(D{f}-zb_x2)-zb_ML2)"), estilo=s_val)
    he.poner(f, 17, formula=f"IF(L{f}=1,P{f},0)", estilo=s_val)
    he.poner(f, 18, formula=(f"IF(L{f}=1,ABS(O{f}),0)" if tipo == "a d" else "0"), estilo=s_val)

# Ordenadas por x (la clave lleva el numero de la candidata para que no haya empates).
for k in range(F1 - F0 + 1):
    f = F0 + k
    he.poner(f, 20, k + 1, estilo=s_val)
    he.poner(f, 21, formula=f"SMALL($G${F0}:$G${F1},T{f})", estilo=s_val)
    he.poner(f, 22, formula=f"MATCH(U{f},$G${F0}:$G${F1},0)", estilo=s_val)
    for c, fo in ((23, "INDEX($D${0}:$D${1},V{2})"), (24, "MAX(0,INDEX($O${0}:$O${1},V{2}))"),
                  (25, "MIN(0,INDEX($O${0}:$O${1},V{2}))"), (26, "MAX(0,INDEX($P${0}:$P${1},V{2}))"),
                  (27, "MIN(0,INDEX($P${0}:$P${1},V{2}))")):
        he.poner(f, c, formula=f"IF(U{f}>{NO_VALIDA // 10},NA()," + fo.format(F0, F1, f) + ")", estilo=s_val)
# Las resistencias, de extremo a extremo.
for k, x in enumerate(("0", "zb_L")):
    f = F0 + k
    he.poner(f, 29, formula=x, estilo=s_val)
    he.poner(f, 30, formula="zb_VcR", estilo=s_val)
    he.poner(f, 31, formula="-zb_VcR", estilo=s_val)
    he.poner(f, 32, formula="zb_MRi", estilo=s_val)
    he.poner(f, 33, formula='-IF(zb_ls="SI",zb_MRs,zb_MRcs)', estilo=s_val)

# Los tramos donde V(x) = α + β·x + γ·x² es suave: entre los extremos, los bordes de la reaccion y los
# ejes de las columnas (donde salta). En cada uno, sus raices dentro del tramo (formula estable).
he.poner(LIM0 - 1, 1, "Límites de los tramos", estilo=s_enc)
he.poner(LIM0 - 1, 3, "Ordenados", estilo=s_enc)
for k, x in enumerate(("0", "zb_s0", "zb_s1", "zb_x1", "zb_x2", "zb_L")):
    he.poner(LIM0 + k, 2, formula=x, estilo=s_val)
    he.poner(LIM0 + k, 3, formula=f"SMALL($B${LIM0}:$B${LIM0 + 5},{k + 1})", estilo=s_val)
for j, t in enumerate(["Tramo", "Desde", "Hasta", "Medio", "Reacción", "ΣP izq.", "γ", "β", "α", "Discriminante", "q",
                       "Raíz 1", "Raíz 2", "Vale 1", "Vale 2"]):
    he.poner(TR0 - 1, 1 + j, t, estilo=s_enc)
for j in range(5):
    f = TR0 + j
    he.poner(f, 1, j + 1, estilo=s_val)
    he.poner(f, 2, formula=f"INDEX($C${LIM0}:$C${LIM0 + 5},A{f})", estilo=s_val)
    he.poner(f, 3, formula=f"INDEX($C${LIM0}:$C${LIM0 + 5},A{f}+1)", estilo=s_val)
    he.poner(f, 4, formula=f"(B{f}+C{f})/2", estilo=s_val)
    he.poner(f, 5, formula=f"IF(AND(D{f}>zb_s0,D{f}<zb_s1),1,0)", estilo=s_val)
    he.poner(f, 6, formula=f"IF(D{f}>zb_x1,zb_Pn1,0)+IF(D{f}>zb_x2,zb_Pn2,0)", estilo=s_val)
    he.poner(f, 7, formula=f"IF(E{f}=1,zb_pb/2,0)", estilo=s_val)
    he.poner(f, 8, formula=f"IF(E{f}=1,zb_pa,0)-zb_wB", estilo=s_val)
    he.poner(f, 9, formula=(f"IF(E{f}=1,-zb_pa*zb_s0-zb_pb*zb_s0^2/2,IF(D{f}>=zb_s1,zb_pa*(zb_s1-zb_s0)+zb_pb*(zb_s1^2-zb_s0^2)/2,0))"
                            f"-F{f}"), estilo=s_val)
    he.poner(f, 10, formula=f"H{f}^2-4*I{f}*G{f}", estilo=s_val)
    he.poner(f, 11, formula=f"-(H{f}+IF(H{f}>=0,1,-1)*SQRT(MAX(0,J{f})))/2", estilo=s_val)
    he.poner(f, 12, formula=f"IF(G{f}=0,IF(H{f}=0,-1,-I{f}/H{f}),IF(J{f}<0,-1,K{f}/G{f}))", estilo=s_val)
    he.poner(f, 13, formula=f"IF(G{f}=0,-1,IF(OR(J{f}<0,K{f}=0),-1,I{f}/K{f}))", estilo=s_val)
    for c, r_ in ((14, "L"), (15, "M")):
        he.poner(f, c, formula=f"IF(AND(C{f}-B{f}>{TOLJ},{r_}{f}>B{f}+{TOLJ},{r_}{f}<C{f}-{TOLJ}),1,0)", estilo=s_val)

# ============================================================================= _PUNZONAMIENTO (oculta)
# Como CortanteEnDosDirecciones.Secciones y Revisar, en cm y kg, con la zapata de [0, L] x [−B/2, B/2]:
# la seccion a d/2 de la columna recortada por los bordes y, si la columna esta cerca de un borde (la
# seccion a d/2 queda a no mas de d/2 de el), las que llegan hasta ese borde, solas o combinadas en
# x e y: nueve candidatas por columna (las que no aplican no cuentan). En cada una: los lados que no
# caen en el borde, bo, el centroide del area de cortante, los momentos polares Juu, Jww, Juw, la
# reaccion neta dentro (exacta: la presion es lineal en un rectangulo), Vu, los momentos al centroide,
# γv, el esfuerzo maximo en las esquinas de los lados y la resistencia de la tabla 5.6.2.1.1.
hp.ancho(1, 30)
for c in range(2, 60):
    hp.ancho(c, 11)
hp.poner(1, 1, "Cortante en dos direcciones de la hoja ZAPATA COMBINADA (no se imprime). cm, kg, kg/cm².", estilo=s_enc)
comunes = [
    ("d promedio (cm)", "zb_dp"), ("L (cm)", "zb_L*100"), ("B/2 (cm)", "zb_B*50"), ("w (kg/cm²)", "zb_w*0.1"),
    ("a de la presión (kg/cm²)", "zb_qa*0.1"), ("b (kg/cm³)", "zb_qb*0.001"), ("c (kg/cm³)", "zb_qc*0.001"),
    ("Reacción desde x (cm)", "zb_s0*100"), ("hasta x (cm)", "zb_s1*100"), ("desde y (cm)", "zb_y0*100"),
    ("hasta y (cm)", "zb_y1*100"), ("FR·λs·√f'c (kg/cm²)", "zb_FRv*zb_lsp*SQRT(MIN(zb_fc,1000))"),
]
for k, (t, fo) in enumerate(comunes):
    hp.poner(3 + k, 1, t, estilo=s_txt)
    hp.poner(3 + k, 2, formula=fo, estilo=s_val)
# d = B3, Lcm = B4, Bh = B5, w = B6, qa = B7, qb = B8, qc = B9, s0 = B10, s1 = B11, y0 = B12, y1 = B13, FRλs√f'c = B14
for j, t in enumerate(["Columna", "xc", "c en L", "c en B", "Pu − Δ (kg)", "Mu en L (kg·cm)", "Mu en B (kg·cm)", "β", "cx0", "cx1",
                       "cy0", "cy1", "cerca −x", "cerca +x", "cerca −y", "cerca +y"]):
    hp.poner(15, 1 + j, t, estilo=s_enc)
for i in (1, 2):
    f = 15 + i
    hp.poner(f, 1, f"Columna {i}", estilo=s_txt)
    for c, fo in ((2, f"zb_x{i}*100"), (3, f"zb_a{i}"), (4, f"zb_b{i}"), (5, f"zb_Pn{i}*1000"), (6, f"zb_ML{i}*100000"),
                  (7, f"zb_MB{i}*100000"), (8, f"MAX(C{f},D{f})/MAX(0.000001,MIN(C{f},D{f}))"),
                  (9, f"B{f}-C{f}/2-$B$3/2"), (10, f"B{f}+C{f}/2+$B$3/2"), (11, f"-D{f}/2-$B$3/2"), (12, f"D{f}/2+$B$3/2"),
                  (13, f"IF(AND(I{f}>0.000001,I{f}<=$B$3/2),1,0)"), (14, f"IF(AND(J{f}<$B$4-0.000001,$B$4-J{f}<=$B$3/2),1,0)"),
                  (15, f"IF(AND(K{f}>-$B$5+0.000001,K{f}+$B$5<=$B$3/2),1,0)"),
                  (16, f"IF(AND(L{f}<$B$5-0.000001,$B$5-L{f}<=$B$3/2),1,0)")):
        hp.poner(f, c, formula=fo, estilo=s_val)
hp.poner(19, 1, "Sección que rige (renglón de la tabla de cada columna)", estilo=s_enc)
hp.poner(20, 1, "C-1 y C-2:", estilo=s_txt)
for i in (1, 2):
    f1, f2 = PU_FILAS[i]
    hp.poner(20, 1 + i, formula=f"MATCH(MAX($BG${f1}:$BG${f2}),$BG${f1}:$BG${f2},0)", estilo=s_val)

PCOLS = ["k", "ox", "oy", "Sección", "", "X0", "X1", "Y0", "Y1", "kL", "kR", "kB", "kT", "Lados", "Ancho", "Alto", "bo", "Xg",
         "Yg", "Juu", "Jww", "Juw", "u0", "u1", "v0", "v1", "Área con reacción", "q media", "Reacción", "Mx reacción",
         "My reacción", "Área", "Fuerza neta", "Brazo x", "Brazo y", "Vu", "M en L", "M en B", "b1", "b2", "γv L", "γv B",
         "0.2·Vu·d", "γv·M L", "γv·M B", "vu directo", "det", "a", "b", "Usa J", "vu máx", "αs", "vcR a", "vcR b", "vcR c",
         "vcR", "Expresión", "Aplica", "vu/vcR"]
DESC = ["a d/2 de la columna", "hasta el borde −y", "hasta el borde +y", "hasta el borde izquierdo (−x)", "hasta los bordes −x y −y",
        "hasta los bordes −x y +y", "hasta el borde derecho (+x)", "hasta los bordes +x y −y", "hasta los bordes +x y +y"]
for i in (1, 2):
    f1, f2 = PU_FILAS[i]
    cr = 15 + i
    for j, t in enumerate(PCOLS):
        if t:
            hp.poner(f1 - 1, 1 + j, t, estilo=s_enc)
    for k in range(9):
        f = f1 + k
        ox, oy = k // 3, k % 3
        cond = []
        if ox == 1:
            cond.append(f"$M${cr}=1")
        if ox == 2:
            cond.append(f"$N${cr}=1")
        if oy == 1:
            cond.append(f"$O${cr}=1")
        if oy == 2:
            cond.append(f"$P${cr}=1")
        cond = ",".join(cond) if cond else "TRUE"
        celdas = {
            1: k, 2: ox, 3: oy,
            6: "0" if ox == 1 else f"MAX(0,$I${cr})",
            7: "$B$4" if ox == 2 else f"MIN($B$4,$J${cr})",
            8: "-$B$5" if oy == 1 else f"MAX(-$B$5,$K${cr})",
            9: "$B$5" if oy == 2 else f"MIN($B$5,$L${cr})",
            10: f"IF(F{f}>0.000001,1,0)", 11: f"IF(G{f}<$B$4-0.000001,1,0)",
            12: f"IF(H{f}>-$B$5+0.000001,1,0)", 13: f"IF(I{f}<$B$5-0.000001,1,0)",
            14: f"J{f}+K{f}+L{f}+M{f}", 15: f"G{f}-F{f}", 16: f"I{f}-H{f}",
            17: f"(J{f}+K{f})*P{f}+(L{f}+M{f})*O{f}",
            18: f"IF(Q{f}>0,(J{f}*P{f}*F{f}+K{f}*P{f}*G{f}+(L{f}+M{f})*O{f}*(F{f}+G{f})/2)/Q{f},(F{f}+G{f})/2)",
            19: f"IF(Q{f}>0,((J{f}+K{f})*P{f}*(H{f}+I{f})/2+L{f}*O{f}*H{f}+M{f}*O{f}*I{f})/Q{f},(H{f}+I{f})/2)",
            # Juu, Jww y Juw de los lados (el Jc de la fig. C6.7.4.4 generalizado, como SeccionCriticaDeCortante).
            20: (f"$B$3*(J{f}*P{f}*(F{f}-R{f})^2+K{f}*P{f}*(G{f}-R{f})^2+(L{f}+M{f})*O{f}*(((F{f}+G{f})/2-R{f})^2+O{f}^2/12))"
                 f"+(L{f}+M{f})*$B$3^3*O{f}/12"),
            21: (f"$B$3*((J{f}+K{f})*P{f}*(((H{f}+I{f})/2-S{f})^2+P{f}^2/12)+L{f}*O{f}*(H{f}-S{f})^2+M{f}*O{f}*(I{f}-S{f})^2)"
                 f"+(J{f}+K{f})*$B$3^3*P{f}/12"),
            22: (f"$B$3*(J{f}*P{f}*(F{f}-R{f})*((H{f}+I{f})/2-S{f})+K{f}*P{f}*(G{f}-R{f})*((H{f}+I{f})/2-S{f})"
                 f"+L{f}*O{f}*((F{f}+G{f})/2-R{f})*(H{f}-S{f})+M{f}*O{f}*((F{f}+G{f})/2-R{f})*(I{f}-S{f}))"),
            # La reaccion dentro de la seccion (la region recortada por la zona con reaccion).
            23: f"MAX(F{f},$B$10)", 24: f"MIN(G{f},$B$11)", 25: f"MAX(H{f},$B$12)", 26: f"MIN(I{f},$B$13)",
            27: f"IF(AND(X{f}>W{f},Z{f}>Y{f}),(X{f}-W{f})*(Z{f}-Y{f}),0)",
            28: f"$B$7+$B$8*(W{f}+X{f})/2+$B$9*(Y{f}+Z{f})/2",
            29: f"AA{f}*AB{f}",
            30: f"AA{f}*(AB{f}*((W{f}+X{f})/2-R{f})+$B$8*(X{f}-W{f})^2/12)",
            31: f"AA{f}*(AB{f}*((Y{f}+Z{f})/2-S{f})+$B$9*(Z{f}-Y{f})^2/12)",
            32: f"O{f}*P{f}",
            33: f"AC{f}-$B$6*AF{f}",
            34: f"AD{f}-$B$6*AF{f}*((F{f}+G{f})/2-R{f})",
            35: f"AE{f}-$B$6*AF{f}*((H{f}+I{f})/2-S{f})",
            36: f"$E${cr}-AG{f}",
            37: f"$F${cr}+$E${cr}*($B${cr}-R{f})-AH{f}",
            38: f"$G${cr}+$E${cr}*(0-S{f})-AI{f}",
            39: f"IF(L{f}+M{f}>0,O{f},IF(AND(J{f}=1,K{f}=1),O{f},0))",
            40: f"IF(J{f}+K{f}>0,P{f},IF(AND(L{f}=1,M{f}=1),P{f},0))",
            41: f"IF(OR(AM{f}<=0,AN{f}<=0),0.4,1-1/(1+2/3*SQRT(AM{f}/AN{f})))",
            42: f"IF(OR(AM{f}<=0,AN{f}<=0),0.4,1-1/(1+2/3*SQRT(AN{f}/AM{f})))",
            43: f"0.2*MAX(AJ{f},0)*$B$3",
            44: f"IF(ABS(AK{f})<=AQ{f},0,AO{f}*AK{f})",
            45: f"IF(ABS(AL{f})<=AQ{f},0,AP{f}*AL{f})",
            46: f"IF(Q{f}>0,MAX(AJ{f},0)/(Q{f}*$B$3),0)",
            47: f"T{f}*U{f}-V{f}^2",
            48: f"IF(AX{f}=1,(AR{f}*U{f}-AS{f}*V{f})/AU{f},0)",
            49: f"IF(AX{f}=1,(AS{f}*T{f}-AR{f}*V{f})/AU{f},0)",
            50: f"IF(AND(AJ{f}>0,OR(AR{f}<>0,AS{f}<>0),AU{f}>0.000000000001*T{f}*U{f}),1,0)",
            51: (f"IF(AX{f}=1,MAX(IF(OR(J{f}=1,L{f}=1),AT{f}+AV{f}*(F{f}-R{f})+AW{f}*(H{f}-S{f}),-1000000000),"
                 f"IF(OR(K{f}=1,L{f}=1),AT{f}+AV{f}*(G{f}-R{f})+AW{f}*(H{f}-S{f}),-1000000000),"
                 f"IF(OR(K{f}=1,M{f}=1),AT{f}+AV{f}*(G{f}-R{f})+AW{f}*(I{f}-S{f}),-1000000000),"
                 f"IF(OR(J{f}=1,M{f}=1),AT{f}+AV{f}*(F{f}-R{f})+AW{f}*(I{f}-S{f}),-1000000000)),AT{f})"),
            52: f"IF(N{f}>=4,40,IF(N{f}=3,30,20))",
            53: "$B$14",
            54: f"$B$14*0.5*(1+2/MAX($H${cr},1))",
            55: f"$B$14*0.27*(2+AZ{f}*$B$3/MAX(Q{f},0.000001))",
            56: f"MIN(BA{f},BB{f},BC{f})",
            57: f'IF(BD{f}=BA{f},"a",IF(BD{f}=BB{f},"b","c"))',
            58: f"IF(AND({cond},O{f}>0,P{f}>0,N{f}>=1),1,0)",
            59: f"IF(BF{f}=1,AY{f}/BD{f},-1)",
        }
        for c, v in celdas.items():
            if isinstance(v, int):
                hp.poner(f, c, v, estilo=s_val)
            else:
                hp.poner(f, c, formula=v, estilo=s_txt if c == 57 else s_val)
        hp.poner(f, 4, DESC[k], estilo=s_txt)

# ============================================================================= _COLORES (oculta)
hc.ancho(1, 40)
hc.ancho(2, 12)
hc.ancho(3, 12)
hc.ancho(4, 22)
hc.poner(1, 1, "Colores de las gráficas de la hoja DIAGRAMAS, de la paleta de STRUCTURAL DESIGN (desktop_app/src/index.css). "
               "El libro lleva los del tema claro (Excel y la memoria son papel blanco); el par del tema oscuro es para la "
               "vista de la hoja de CadLink con la app en oscuro. CadLink_Colores: claro y oscuro, RRGGBB.", estilo=s_enc)
for j, t in enumerate(["Serie", "Tema claro", "Tema oscuro", "Variable de STRUCTURAL DESIGN"]):
    hc.poner(3, 1 + j, t, estilo=s_enc)
for k, (uso, var, claro, oscuro) in enumerate(PALETA):
    f = 4 + k
    hc.poner(f, 1, uso, estilo=s_txt)
    hc.poner(f, 2, claro, estilo=s_txt)
    hc.poner(f, 3, oscuro, estilo=s_txt)
    hc.poner(f, 4, var, estilo=s_txt)
lb.nombre("CadLink_Colores", qr(COL, 4, 2, 3 + len(PALETA), 3))

# ============================================================================= DIAGRAMAS (visible)
s_titulo = es.xf(14, True, horizontal="center")
s_desc = es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
s_apartado = es.xf(10, True, relleno=RELLENO_APARTADO, horizontal="left")
s_nombre = es.xf(10, ajustar=True, sangria=1)
s_nota = es.xf(7, cursiva=True, color=GRIS_NOTA, ajustar=True)
hd.congelar = 3
for c, w in ((1, 2), (2, 10), (3, 40), (4, 14), (5, 14), (6, 14), (7, 14), (8, 2)):
    hd.ancho(c, w)
hd.poner(1, 2, "DIAGRAMAS DE CORTANTE Y MOMENTO A LO LARGO DE LA ZAPATA COMBINADA (NTC-Concreto 2023)", estilo=s_titulo)
hd.combinar(1, 2, 1, 7)
hd.alto(1, 24)
hd.poner(2, 2, "Cuerpo libre a la izquierda de cada estación, con x desde el extremo izquierdo: la reacción neta del suelo (la "
               "presión de diseño menos el peso de la zapata y del relleno, 9.4.7.6), las cargas de las columnas en sus ejes y sus "
               "momentos. V positivo hacia arriba en el cuerpo libre de la izquierda; M positivo con tensión abajo. Las estaciones "
               "tienen los paños de las columnas, los puntos a d de los paños (cortante, 9.4.8.2), los bordes de la reacción y los "
               "puntos donde el cortante cruza cero (momento máximo). Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de "
               "la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023.", estilo=s_desc)
hd.combinar(2, 2, 2, 7)
hd.alto(2, 48)


def fila_d(f, etiqueta, formula, formato, unidad, nota_formula=None, destacado=True, texto=False):
    """Un renglon de resultado en DIAGRAMAS: nombre en B:C, valor en D, nota en E:G."""
    hd.poner(f, 2, etiqueta, estilo=s_nombre)
    hd.combinar(f, 2, f, 3)
    hd.poner(f, 4, formula=formula, estilo=h.estilo_valor("@" if texto else formato, None if texto else unidad, destacado=destacado))
    if nota_formula:
        hd.poner(f, 5, formula=nota_formula, estilo=s_nota)
        hd.combinar(f, 5, f, 7)
    hd.alto(f, 16.5)


hd.poner(4, 2, "RESUMEN DE LOS DIAGRAMAS", estilo=s_apartado)
hd.combinar(4, 2, 4, 7)
hd.alto(4, 18.95)
fila_d(6, "Momento positivo máximo (tensión abajo), Mu+ =", "zb_Mpos", "0.00", "t·m",
       'IF(zb_Mpos>0,"En x = "&FIXED(zb_xMpos,2,TRUE)&" m: "&zb_tMpos,"No hay momento positivo")')
fila_d(7, "Momento negativo máximo (tensión arriba), Mu− =", "zb_Mneg", "0.00", "t·m",
       'IF(zb_Mneg>0,"En x = "&FIXED(zb_xMneg,2,TRUE)&" m: "&zb_tMneg,"No hay momento negativo")')
fila_d(8, "Cortante máximo a d de los paños, Vu =", "zb_Vud", "0.00", "t",
       'IF(zb_Vud>0,"En x = "&FIXED(zb_xVud,2,TRUE)&" m: "&zb_tVud,"Sin sección a d de los paños")')
fila_d(9, "Resistencias: VcR, MR abajo y MR arriba =",
       'FIXED(zb_VcR,2,TRUE)&" t · "&FIXED(zb_MRi,2,TRUE)&" t·m · "&FIXED(IF(zb_ls="SI",zb_MRs,zb_MRcs),2,TRUE)&" t·m"', "@", None,
       'IF(zb_ls="SI","MR arriba: lecho superior","MR arriba: concreto simple, sin lecho superior")', texto=True)
fila_d(10, "Reacción para el diseño =",
       'CHOOSE(zb_modo,"uniforme en el área efectiva","lineal, toda en contacto","lineal triangular en L","lineal triangular en B")',
       "@", None, '"w·B = "&FIXED(zb_wB,3,TRUE)&" t/m que se restan a la reacción"', texto=True)

fila_d(11, "En el extremo derecho, V(L) y M(L) =",
       'FIXED(' + q(EST, F0 + 20, 15) + ',2,TRUE)&" t y "&FIXED(' + q(EST, F0 + 20, 16) + ',2,TRUE)&" t·m"', "@", None,
       '"El cuerpo libre cierra: la reacción equilibra las cargas (cada columna con Pu − Δ, Δ = γr·(Df − h)·Ac: el relleno no está sobre ella)"',
       texto=True)
hd.poner(12, 2, "GRÁFICAS", estilo=s_apartado)
hd.combinar(12, 2, 12, 7)
hd.alto(12, 18.95)
XS = qr(EST, F0, 23, F1, 23)
gv = hd.grafica(Grafica("Diagrama de cortante, V (t)", (13, 2, 30, 7), "x desde el extremo izquierdo (m)", "V (t)",
                        formato_x="0.0", formato_y="0.0"))
gv.serie("V positivo", XS, qr(EST, F0, 24, F1, 24), color=C_VPOS, ancho=1.75)
gv.serie("V negativo", XS, qr(EST, F0, 25, F1, 25), color=C_VNEG, ancho=1.75)
gv.serie("VcR a d de los paños", qr(EST, F0, 29, F0 + 1, 29), qr(EST, F0, 30, F0 + 1, 30), color=C_PHI, ancho=1.0)
gv.serie("−VcR", qr(EST, F0, 29, F0 + 1, 29), qr(EST, F0, 31, F0 + 1, 31), color=C_PHI, ancho=1.0)
gm = hd.grafica(Grafica("Diagrama de momento, M (t·m), positivo con tensión abajo", (32, 2, 49, 7),
                        "x desde el extremo izquierdo (m)", "M (t·m)", formato_x="0.0", formato_y="0.0"))
gm.serie("M positivo (tensión abajo)", XS, qr(EST, F0, 26, F1, 26), color=C_MPOS, ancho=1.75)
gm.serie("M negativo (tensión arriba)", XS, qr(EST, F0, 27, F1, 27), color=C_MNEG, ancho=1.75)
gm.serie("MR del lecho inferior", qr(EST, F0, 29, F0 + 1, 29), qr(EST, F0, 32, F0 + 1, 32), color=C_PHI, ancho=1.0)
gm.serie("−MR arriba", qr(EST, F0, 29, F0 + 1, 29), qr(EST, F0, 33, F0 + 1, 33), color=C_PHI, ancho=1.0)
for f in range(13, 50):
    hd.alto(f, 15)

T0 = 51
t = TablaEnHoja(lb, hd, T0, 2, [("x (m)", 10, "resultado", "0.000"), ("Estación", 40, "texto"),
                                  ("Presión media en el ancho, q (t/m²)", 14, "resultado", "0.00"),
                                  ("Carga neta, (q − w)·B (t/m)", 14, "resultado", "0.00"),
                                  ("Cortante, V (t)", 14, "resultado", "0.00"), ("Momento, M (t·m)", 14, "resultado", "0.00")],
                F1 - F0 + 1, titulo="ESTACIONES A LO LARGO DE LA ZAPATA (x desde el extremo izquierdo)")
for k in range(F1 - F0 + 1):
    fe = F0 + k
    vacia = f"{q(EST, fe, 21)}>{NO_VALIDA // 10}"
    fila = q(EST, fe, 22)
    for j, col in enumerate((4, 3, 13, 14, 15, 16)):
        t.poner(k, j, formula=f'IF({vacia},"",INDEX({qr(EST, F0, col, F1, col)},{fila}))')
hd.area_impresion = [(1, 1, t.ultima + 1, 8)]
hd.filas_titulo = (t.encabezado, t.encabezado)
hd.saltos = [T0 - 1]

lb.guardar(SALIDA)
print("escrito", SALIDA)
