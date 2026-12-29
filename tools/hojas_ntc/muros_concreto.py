#!/usr/bin/env python3
"""
LIBRO «MUROS DE CONCRETO ARMADO - NTC 2023»: LA REVISIÓN DE UN MURO RECTANGULAR DE CONCRETO
ARMADO CON LA NTC-CONCRETO 2023, COMO LA HACE EL MOTOR DE CADLINK (CadLink.Diseno, Concreto/Muros)

    python3 tools/hojas_ntc/muros_concreto.py

Escribe client/src/CadLink.App/Plantillas/Hojas/MUROS DE CONCRETO ARMADO - NTC 2023.xlsx con:

  MURO           la hoja principal: datos, materiales, malla, elementos de borde, sismo, y las
                 revisiones de geometría (6.5.3, 7.5.2, 8.7.3.1), flexocompresión (5.3 con 3.6),
                 cortante en el plano (6.5.5.3, 7.5, 8.7.4, 8.7.5 y 3.8.2.8.1), fricción en la junta de
                 la base (5.7), límites de la malla (6.5.6, 6.5.7, 8.7.3.2), elementos de borde (8.7.7,
                 7.5.3.1, 6.5.3.3) y extremos de ductilidad alta (8.7.3.2.4); al final el apartado del
                 diagrama de interacción 3D que dibuja CadLink.
  COMBINACIONES  24 renglones: nombre, sismo, Pu, Vu (y su parte sísmica), Mu en el plano y fuera
                 del plano; por renglón la D/C de flexocompresión, Ve, VR y la fricción.
  DIAGRAMA       los 78 puntos del diagrama de interacción en el plano (nominal, de diseño y
                 probable) con sus gráficas P–M (en el plano y fuera del plano) y las demandas.
  VIGA DE ACOPLAMIENTO
                 la viga de acoplamiento entre dos muros de ductilidad alta (VigasDeAcoplamiento):
                 8.7.8.1 a 8.7.8.3 según Ln/h, diagonales (ec. 8.7.8.4.a) y su confinamiento.
  ETABS          los muros de concreto del modelo de ETABS (un renglón por pier y por piso) y su
                 revisión con MURO y COMBINACIONES: la llenan dos botones de CadLink («LEER DE ETABS
                 TODOS LOS MUROS DE CONCRETO» y «CALCULAR TODOS LOS MUROS», CadLinkMuros.bas, que
                 CadLink agrega en memoria: el libro sigue sin macros).
  _ARMADO        (oculta) las capas de refuerzo vertical a lo largo del muro (una por cada
                 posición de varilla: malla y bordes), cada varilla con sus coordenadas, los estribos
                 de los bordes, la profundidad del eje neutro de cada extremo y lo de cada combinación.
  _SUPERFICIE    (oculta) la superficie de interacción de diseño en el primer cuadrante (19
                 meridianos, θ = 0° a 90° cada 5°, como el motor) y sus contornos a 41 cargas.
  _BIAXIAL       (oculta) la relación demanda/capacidad radial de cada combinación con el momento
                 fuera del plano: contornos y cinco pasos de bisección por combinación.
  _CADLINK3D     (oculta) los datos del diagrama de interacción 3D (bloque_cadlink_3d de libro.py).
  _COLORES       (oculta) los colores de las gráficas en el tema claro y en el oscuro de la app, los
                 de STRUCTURAL DESIGN (nombre definido CadLink_Colores: claro y oscuro, RRGGBB).
  _FUERZAS       (oculta) las fuerzas de los piers de la hoja ETABS, cada renglón de PierForce como
                 lo da ETABS (P, V2, V3, T, M2 y M3 abajo y arriba de cada combinación, en t y t·m).

CÓMO SIGUE AL MOTOR (los incisos están en cada renglón):
  - La sección: un paño a lo largo de x con su malla (SeccionDeMuro): junto a una orilla libre la
    primera vertical queda a rec + db,h + db,v/2; entre dos elementos de borde, a media separación
    de ellos; los elementos de borde, rectángulos de Lb × t con sus barras en el perímetro del
    núcleo (SeccionesDeMuro.Rectangular con la misma plantilla en los dos extremos).
  - La flexocompresión: compatibilidad de deformaciones de 3.6 (SeccionArmada.Estado: bloque
    f''c hasta β1c, acero elastoplástico, las barras dentro del bloque descuentan f''c), los puntos
    de cada meridiano con las mismas εt que muestrea SuperficieDeInteraccion, FR por punto (tabla
    3.8.2.2), el tope de compresión con la excentricidad mínima de 5.3.2.1 en ±x y ±y, y la relación
    radial de 5.3/5.4.1.1: en el plano (sin momento fuera del plano) es exacta sobre el meridiano
    θ = 0; con momento fuera del plano se arma el contorno Mx–My a la carga de cada paso con los 19
    meridianos del primer cuadrante (la sección es doblemente simétrica) y se busca la carga en que
    el rayo de la demanda toca la superficie: 41 cargas fijas dan el tramo y cinco bisecciones con
    el contorno exacto lo cierran (la diferencia con la bisección del motor queda bajo 0.01 %).
  - El cortante, los bordes y los límites del refuerzo: CortanteDeMuros, BordesDeMuros,
    ReglasDeMuros y RevisionDeMurosDeConcreto, con la sección crítica en la base (todas las
    combinaciones son de la base del muro).

Las fórmulas van en inglés y con comas; el libro no guarda resultados: después de escribirlo,
tools/recalcular-libro los guarda con el motor de CadLink.

Algoritmos adaptados de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
AGRADECIMIENTOS.md), a través del motor de CadLink; los cálculos son los de la NTC-Concreto 2023.
Escrito para CadLink.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (AZUL, GRIS_DESC, GRIS_NOTA, RELLENO_APARTADO, RELLENO_DATO, RELLENO_TABLA, VERDE_DATO, Grafica, HojaDeCalculo,  # noqa: E402
                   Libro, TablaEnHoja, bloque_cadlink_3d, letra, rango, ref)

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ARCHIVO = "MUROS DE CONCRETO ARMADO - NTC 2023.xlsx"
SALIDA = os.path.join(RAIZ, "client", "src", "CadLink.App", "Plantillas", "Hojas", ARCHIVO)

P = "mc_"                      # prefijo de los nombres definidos
NL = 120                       # capas (posiciones de varilla a lo largo del muro) que caben
NY_MAX = 6                     # filas de barras de un elemento de borde, como máximo
NX_MAX = 10                    # columnas de barras de un elemento de borde, como máximo
NEXTRA = 4 * (NY_MAX - 2)      # barras de las filas intermedias de las cuatro columnas extremas de los bordes
NBAR = 2 * NL + NEXTRA         # renglones de la lista de varillas
NCOMB = 24                     # combinaciones
NPTS = 78                      # puntos de cada meridiano: compresión pura, 75 εt + c del peralte, tensión pura
NMER = 19                      # meridianos del primer cuadrante: θ = 0°, 5°, …, 90°
NNIV = 41                      # cargas fijas para el contorno: el tope y 40 más
NBIS = 5                       # pasos de bisección por combinación

VARILLAS = ["#2.5", "#3", "#4", "#5", "#6", "#8", "#10", "#12"]
SI_NO = ["SI", "NO"]

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css y components/views/graficosMuro.tsx):
# la curva de diseño ϕPn–ϕMn va en --sb-phi, la nominal en --sb-text-dim y las demandas en verde
# (cumplen) o en rojo (--sb-fail), como los puntos de su diagrama 3D. La gráfica lleva los del tema
# claro (los de Excel y la memoria); la hoja oculta «_COLORES» da el par del tema oscuro de cada uno
# (nombre definido CadLink_Colores: claro y oscuro, RRGGBB), con la misma forma que los demás libros
# nuevos, para que la vista de la hoja cambie el color de cada serie cuando pinta en oscuro.
COLORES = [
    # (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    ("Diseño ϕPn–ϕMn", "334155", "CBD5E1", "--sb-phi", "resistencia de diseño (con FR y el tope de compresión)"),
    ("Nominal Pn–Mn", "6B7280", "98A2AE", "--sb-text-dim", "resistencia nominal"),
    ("Cumple", "2E9D4A", "2E9D4A", "puntos de demanda que cumplen (diagrama 3D)", "demandas con D/C ≤ 1, igual en los dos temas"),
    ("No cumple", "DC2626", "DC2626", "--sb-fail", "demandas con D/C > 1, igual en los dos temas"),
]
COLOR = {serie: claro for serie, claro, _, _, _ in COLORES}


def n(x):
    """El nombre definido completo («Lw» -> «mc_Lw»)."""
    return P + x


def si(nombre):
    """La condición «el dato es SI»."""
    return f'({n(nombre)}="SI")'


# ----------------------------------------------------------------------------- utilidades de hoja


def titulo_de_tabla(lb, h, titulo, descripcion, ancho):
    """Título y descripción de una hoja de tablas (renglones 1 y 2), a lo ancho de la tabla."""
    es = lb.estilos
    h.ancho(1, 2)
    h.poner(1, 2, titulo, estilo=es.xf(14, True, horizontal="center"))
    h.combinar(1, 2, 1, 1 + ancho)
    h.alto(1, 24)
    h.poner(2, 2, descripcion, estilo=es.xf(8, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True))
    h.combinar(2, 2, 2, 1 + ancho)
    h.alto(2, 52)
    h.congelar = 4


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


# ----------------------------------------------------------------------------- MURO: los datos

DESCRIPCION = (
    "Revisión de un muro de concreto armado de sección rectangular (Lw × t) con su malla (una o dos capas) y elementos "
    "de borde iguales en los dos extremos, en su sección crítica (la base), con las combinaciones de la hoja "
    "«COMBINACIONES»: geometría, flexocompresión por compatibilidad de deformaciones (una capa por cada posición de "
    "varilla a lo largo del muro; en «DIAGRAMA» el diagrama en el plano y su gráfica; con momento fuera del plano, la "
    "superficie de interacción de 19 meridianos como el motor de CadLink), cortante en el plano con la amplificación de "
    "ductilidad alta, fricción en la junta de la base, límites de la malla y elementos de borde. Unidades: t, t·m, cm, "
    "m y kg/cm²; Pu positiva en compresión y Mu en el plano positivo cuando comprime el extremo derecho (+x). "
    "Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). "
    "Cálculos con la NTC-Concreto 2023.")


def muro_datos(lb):
    """La hoja principal: el resumen de arriba y los datos de la sección (apartados 1 a 4)."""
    h = HojaDeCalculo(lb, "MURO", "DISEÑO DE MURO DE CONCRETO ARMADO (NTC-Concreto 2023)", DESCRIPCION, prefijo=P,
                      unidades="Unidades: t, t·m, m, cm, kg/cm²", ancho_nota=46)
    h.resumen([
        ("Muro =", f'"Muro de "&TEXT({n("Lw")},"0")&" × "&TEXT({n("t")},"0")&" cm, Hm = "&TEXT({n("Hm")},"0.00")&" m, f\'c = "'
                   f'&TEXT({n("fc")},"0")&" kg/cm², ductilidad "&LOWER({n("duc")})'),
        ("Armado =", f'"Malla V "&{n("vv")}&"@"&TEXT({n("sv")},"0.#")&" y H "&{n("vh")}&"@"&TEXT({n("sh")},"0.#")&", "&{n("capas")}'
                     f'&IF({n("capas")}=1," capa"," capas")&IF({n("bon")}=1,"; en cada extremo "&TEXT({n("nbb")},"0")&{n("vb")}&" en "'
                     f'&TEXT({n("Lb")},"0")&" cm"&IF({n("se")}>0,", E"&{n("ve")}&"@"&TEXT({n("se")},"0.#"),", sin estribos"),"; sin elementos de borde")'),
        ("Flexocompresión =", f'IF(COUNTIF({n("kn")},"?*")=0,"Sin combinaciones","D/C = "&TEXT({n("dcmax")},"0.00")&" con «"&{n("dccomb")}&"»'
                              f' (Pu = "&TEXT({n("dcpu")},"0.0")&" t)")'),
        ("Cortante =", f'IF(COUNTIF({n("kn")},"?*")=0,"Sin combinaciones","Ve/VR = "&TEXT({n("dvmax")},"0.00")&" con «"&{n("dvcomb")}&"»'
                       f' (Ve = "&TEXT({n("dvve")},"0.0")&" t, VR = "&TEXT({n("dvvr")},"0.0")&" t)")'),
        ("Elementos de borde =", f'IF({n("metodo")}="NO SE REQUIEREN","No se piden (ductilidad baja en un sistema dual, 6.5.3.3)",'
                                 f'"Extremo +x: "&IF({n("reqp")}=1,"se requiere","no se requiere")&" (c = "&TEXT({n("cp")},"0.0")&" cm); extremo −x: "'
                                 f'&IF({n("reqn")}=1,"se requiere","no se requiere")&" (c = "&TEXT({n("cn")},"0.0")&" cm)")'),
    ])

    # ------------------------------------------------------------------ 1. geometría
    h.apartado("1. GEOMETRÍA DEL MURO")
    h.dato("Longitud del muro, Lw =", 400, "cm", "0.0", "Lw", "A lo largo de x; sección rectangular (las formas T, L y C del motor no van en esta hoja)")
    h.dato("Espesor del muro, t =", 25, "cm", "0.0", "t", "8.7.3.1.1.c: 25 cm en alta; 7.5.2.1: 18 cm en media; tabla 6.5.3.2 en baja")
    h.dato("Altura total del muro, Hm =", 15.0, "m", "0.00", "Hm", "Del desplante (o de la parte superior del cajón) a la punta, 6.5.1.4 y 8.7.1.2")
    h.dato("Altura no restringida del entrepiso, H =", 2.70, "m", "0.00", "H", "Espesor mínimo (tabla 6.5.3.2, 7.5.2.1, 8.7.3.1.1.d) y ancho del borde (8.7.7.4.b)")
    h.dato("Niveles de la construcción =", 5, None, "0", "niv", "7.5.2.2 y 8.7.1.4: media y alta no se permiten con dos niveles o menos; 0: no se revisa")
    h.dato("Altura del edificio hasta el último nivel del sistema, Hn =", 15.0, "m", "0.00", "Hn", "ωv de la tabla 8.7.4.3.3; 0: la del muro")
    h.dato("Recubrimiento libre a la barra más exterior =", 3.0, "cm", "0.0", "rec", "4.13.3.2: 0.75 veces el de la tabla 4.13.3.1 y no menos que db (4.13.2.2)")
    h.resultado("Área bruta, Ag = Lw·t =", f'{n("Lw")}*{n("t")}', "cm²", "#,##0", "Ag")
    h.resultado("Área de cortante, Acv = t·Lw =", f'{n("t")}*{n("Lw")}', "cm²", "#,##0", "Acv", "Notación: espesor del alma por la longitud en la dirección del cortante")
    h.resultado("Relación Hm/Lm =", f'{n("Hm")}*100/{n("Lw")}', None, "0.000", "HmLm", "αc (6.5.5.3.3), cuantías (ec. 6.5.6.2) y dos capas (8.7.3.2.2)")
    h.resultado("Altura del muro arriba de la sección crítica, Hmsc =", f'{n("Hm")}', "m", "0.00", "Hmsc", "La sección crítica es la base del muro")
    h.resultado("Relación Hmsc/Lm =", f'{n("Hmsc")}*100/{n("Lw")}', None, "0.000", "HmscLm", "Tabla 8.7.4.3.3; con 2 o más, bordes por desplazamientos (8.7.7.2)")
    h.resultado("Hn que se usa =", f'IF({n("Hn")}>0,{n("Hn")},{n("Hm")})', "m", "0.00", "Hnu")

    # ------------------------------------------------------------------ 2. materiales
    h.apartado("2. MATERIALES")
    h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc", "Tabla 2.2.1")
    h.dato("Acero de refuerzo, fy =", 4200, "kg/cm²", "#,##0", "fy", "Grado 42 (4 200), 56 o 70")
    h.resultado("f''c = 0.85f'c =", f'0.85*{n("fc")}', "kg/cm²", "0.0", "fcpp", "Ec. 3.6.1 (bloque uniforme)")
    h.resultado("β1 =", f'IF({n("fc")}<=300,0.85,MAX(0.65,1.05-{n("fc")}/1400))', None, "0.000", "b1", "3.6.1.e")
    h.resultado("Módulo de elasticidad del acero, Es =", "2000000", "kg/cm²", "#,##0", "Es", "3.6.2.1")
    h.resultado("Deformación de fluencia, εty =", f'IF(ABS({n("fy")}-4200)<1,0.002,{n("fy")}/{n("Es")})', None, "0.00000", "ety",
                "3.8.2.4: 0.002 en Grado 42; fy/Es en los demás")
    h.resultado("Grado del acero =", f'ROUND({n("fy")}/100,0)', None, "0", "grado")
    h.resultado("√f'c =", f'SQRT({n("fc")})', "kg/cm²", "0.000", "rfc")
    h.resultado("√f'c para cortante (f'c ≤ 1 000) =", f'SQRT(MIN({n("fc")},1000))', "kg/cm²", "0.000", "rfcv", "En baja y media (6.5.5.3)")

    # ------------------------------------------------------------------ 3. malla
    h.apartado("3. REFUERZO DISTRIBUIDO (MALLA)")
    h.dato("Varilla vertical =", "#4", None, nombre="vv", opciones=VARILLAS, nota="Forma ρl, perpendicular al cortante en el plano")
    h.dato("Separación de las verticales, sv =", 20, "cm", "0.0", "sv", "6.5.7.1.1")
    h.dato("Varilla horizontal =", "#4", None, nombre="vh", opciones=VARILLAS, nota="Forma ρt, paralela al cortante en el plano")
    h.dato("Separación de las horizontales, sh =", 20, "cm", "0.0", "sh", "6.5.7.2.1")
    h.dato("Capas de refuerzo (parrillas) =", 2, None, "0", "capas", "1: al centro del espesor; 2: junto a cada cara (6.5.7.1.3)", opciones=["1", "2"])
    h.dato("Horizontales con doblez estándar en la orilla =", "SI", None, nombre="gancho", opciones=SI_NO,
           nota="Abrazan las verticales de la orilla o se anclan en el núcleo del borde (8.7.7.5.a y 8.7.7.4.k)")
    h.dato("Grapas en las verticales del alma =", "NO", None, nombre="grapas", opciones=SI_NO, nota="6.5.7.4.1 y 8.7.7.4.i")
    h.dato("Separación vertical de las grapas del alma =", 30, "cm", "0.0", "sgr", "8.7.7.4.i: no más de 30 cm")
    h.resultado("Diámetro de la vertical, db =", f'VALUE(SUBSTITUTE({n("vv")},"#",""))*2.54/8', "cm", "0.000", "dbv")
    h.resultado("Área de una vertical =", f'PI()*{n("dbv")}^2/4', "cm²", "0.0000", "av")
    h.resultado("Diámetro de la horizontal, db =", f'VALUE(SUBSTITUTE({n("vh")},"#",""))*2.54/8', "cm", "0.000", "dbh")
    h.resultado("Área de una horizontal =", f'PI()*{n("dbh")}^2/4', "cm²", "0.0000", "ah")
    h.resultado("Cuantía vertical, ρl = capas·ab/(t·sv) =", f'{n("capas")}*{n("av")}/({n("t")}*{n("sv")})', None, "0.00000", "rl",
                "Notación: con la varilla y la separación especificadas")
    h.resultado("Cuantía horizontal, ρt = capas·ab/(t·sh) =", f'{n("capas")}*{n("ah")}/({n("t")}*{n("sh")})', None, "0.00000", "rt")
    h.resultado("Centro de las verticales a la cara, rec + db,h + db,v/2 =", f'{n("rec")}+{n("dbh")}+{n("dbv")}/2', "cm", "0.000", "cv",
                "Con dos capas, a esa distancia de cada cara; con una, al centro")

    # ------------------------------------------------------------------ 4. elementos de borde
    h.apartado("4. ELEMENTOS DE BORDE (IGUALES EN LOS DOS EXTREMOS)")
    h.dato("Elementos de borde en los dos extremos =", "SI", None, nombre="be", opciones=SI_NO,
           nota="Rectángulos de Lb × t con barras en el perímetro del núcleo (8.7.7)")
    h.dato("Longitud de cada elemento desde la orilla, Lb =", 50, "cm", "0.0", "Lb", "8.7.7.4.a: al menos el mayor de c − 0.1Lm y c/2")
    h.dato("Varilla longitudinal del elemento =", "#6", None, nombre="vb", opciones=VARILLAS)
    h.dato("Barras a lo largo del muro (columnas) =", 4, None, "0", "nx", f"De 2 a {NX_MAX}")
    h.dato("Barras en el espesor (filas) =", 2, None, "0", "ny", f"De 2 a {NY_MAX}")
    h.dato("Varilla de estribos y grapas =", "#4", None, nombre="ve", opciones=VARILLAS[:5], nota="8.4.5.2.a: no. 3 con barras hasta el no. 10")
    h.dato("Separación de los estribos, s =", 7.5, "cm", "0.0", "se", "0: barras sin estribos")
    h.dato("Estribos cerrados encadenados a lo largo =", 2, None, "0", "ke", "Cada uno se traslapa con el siguiente en un vano (8.7.7.4.f)")
    h.dato("Grapas que cruzan el espesor =", 0, None, "0", "gc", "De 135°; soportan columnas intermedias (8.4.5.2.b)")
    h.dato("Grapas a lo largo del muro =", 0, None, "0", "gl", "Soportan filas intermedias")
    h.resultado("¿Lleva elementos de borde? (1 sí, 0 no) =", f'IF({si("be")},1,0)', None, "0", "bon")
    h.resultado("Diámetro de la varilla longitudinal, db =", f'VALUE(SUBSTITUTE({n("vb")},"#",""))*2.54/8', "cm", "0.000", "dbl")
    h.resultado("Área de una barra longitudinal =", f'PI()*{n("dbl")}^2/4', "cm²", "0.0000", "al")
    h.resultado("Diámetro del estribo =", f'VALUE(SUBSTITUTE({n("ve")},"#",""))*2.54/8', "cm", "0.000", "dbe")
    h.resultado("Área de una rama de estribo =", f'PI()*{n("dbe")}^2/4', "cm²", "0.0000", "ae")
    h.resultado("Centro de las barras del borde a la cara, rec + de + db/2 =", f'{n("rec")}+IF({n("se")}>0,{n("dbe")},0)+{n("dbl")}/2', "cm", "0.000", "ins",
                "SeccionDeMuro: las barras se apoyan en los estribos")
    h.resultado("Barras en cada elemento de borde, 2nx + 2(ny − 2) =", f'IF({n("bon")}=1,2*{n("nx")}+2*({n("ny")}-2),0)', None, "0", "nbb")
    h.resultado("Columnas de barras de cada borde =", f'IF({n("bon")}=1,{n("nx")},0)', None, "0", "nb")

    # Las posiciones de la malla (SeccionDeMuro.PosicionesDeMalla): entre dos elementos de borde, n = ⌈largo/s⌉
    # tramos con la primera a media separación del borde; de orilla a orilla, n + 1 posiciones desde
    # rec + db,h + db,v/2 de cada orilla.
    h.resultado("Tramo de muro para la malla vertical =", f'IF({n("bon")}=1,{n("Lw")}-2*{n("Lb")},{n("Lw")}-2*{n("cv")})', "cm", "0.00", "libre",
                "Entre los elementos de borde, o de orilla a orilla a rec + db,h + db,v/2")
    h.resultado("Tramos de la malla, n = ⌈largo/sv⌉ =",
                f'IF({n("bon")}=1,IF({n("libre")}<0.5*{n("sv")},0,MAX(1,CEILING({n("libre")}/{n("sv")}-0.000000001,1))),'
                f'IF({n("libre")}<=0.000001,0,MAX(1,CEILING({n("libre")}/{n("sv")}-0.000000001,1))))', None, "0", "ndiv")
    h.resultado("Posiciones de la malla vertical =", f'IF({n("bon")}=1,{n("ndiv")},IF({n("libre")}<=0.000001,1,{n("ndiv")}+1))', None, "0", "nm",
                "Con bordes, n; de orilla a orilla, n + 1")
    h.resultado("Separación real de las verticales =", f'IF({n("ndiv")}>0,{n("libre")}/{n("ndiv")},0)', "cm", "0.00", "paso")
    h.resultado("Primera vertical de la malla desde la orilla izquierda =",
                f'IF({n("bon")}=1,{n("Lb")}+{n("paso")}/2,IF({n("libre")}<=0.000001,{n("Lw")}/2,{n("cv")}))', "cm", "0.00", "x0m")
    h.resultado("Capas de refuerzo vertical a lo largo del muro =", f'2*{n("nb")}+{n("nm")}', None, "0", "ncap",
                "Una por cada posición de varilla (malla y bordes): las del análisis en el plano")
    h.resultado("Barras verticales en la sección =", f'2*{n("nbb")}+{n("nm")}*{n("capas")}', None, "0", "nbar")
    h.resultado("Área total del refuerzo vertical, Ast =", f'SUM({n("las")})', "cm²", "0.00", "Ast")
    h.resultado("Ast/Ag =", f'{n("Ast")}/{n("Ag")}', None, "0.00000", "rAst")
    return h


def muro_sismo(h):
    """Apartado 5: ductilidad, sismo y la junta de colado de la base."""
    h.apartado("5. DUCTILIDAD, SISMO Y JUNTA DE COLADO")
    h.dato("Grado de ductilidad =", "MEDIA", None, nombre="duc", opciones=["BAJA", "MEDIA", "ALTA"],
           nota="Baja: 6.5 · media: 7.5 (con 6.5) · alta: 8.7 (con 6.5 y 7.5, 8.2.2)")
    h.dato("Muro de carga =", "SI", None, nombre="carga", opciones=SI_NO, nota="Tabla 6.5.3.2 (si no, muro de relleno)")
    h.dato("Parte de un sistema dual (tabla 4.3.1 de la NTC-Sismo) =", "NO", None, nombre="dual", opciones=SI_NO,
           nota="6.5.3.3: en baja dentro de un sistema dual no se piden elementos de borde")
    h.dato("Continuo desde la base hasta la punta =", "SI", None, nombre="cont", opciones=SI_NO, nota="8.7.3.2.4 y 8.7.7.2")
    h.dato("Diseñado para una sola sección crítica a flexión =", "SI", None, nombre="unasc", opciones=SI_NO, nota="8.7.3.2.4 y 8.7.7.2")
    h.dato("Con análisis de pandeo lateral de los bordes =", "NO", None, nombre="pandeo", opciones=SI_NO,
           nota="7.5.2.1 y 8.7.3.1.1: entonces no rige t ≥ 0.06H")
    h.dato("Desplazamiento de la punta del análisis, δ =", 2.0, "cm", "0.00", "delta",
           "Espectro reducido, con el factor de carga; 0: se usa δu/Hmsc = 0.005 (8.7.7.2.a)")
    h.dato("Factor de comportamiento sísmico, Q =", 3, None, "0.0", "Q", "NTC-Sismo tabla 4.3.1; 0: el de un sistema de muros (2, 3 o 4)")
    h.dato("Factor de sobre-resistencia, R' =", 2, None, "0.00", "Rp", "NTC-Sismo 3.3; 0: R0 (2 con Q ≥ 3; 1.75 con Q < 3)")
    h.dato("Ωv = Mpr/Mu de la sección crítica en vez de la tabla =", "NO", None, nombre="ompr", opciones=SI_NO,
           nota="8.7.4.3.3 (solo en alta); Mpr con 1.25fy (8.2.4)")
    h.dato("Superficie de la junta de colado en la base =", "RUGOSA", None, nombre="junta", opciones=["MONOLITICA", "RUGOSA", "LISA"],
           nota="Tabla 5.7.2.1: monolítica μ = 1.4, rugosa (6 mm) 1.0, lisa 0.6; 8.7.11.1 pide rugosa en alta")
    h.dato("Compresión permanente a través de la junta, Nu =", 115, "t", "0.00", "Nu", "5.7.2.4: con el factor de carga que dé la menor compresión")
    h.dato("f'c del sistema de piso en el espesor del muro =", 0, "kg/cm²", "#,##0", "fcpiso", "6.5.2.3.2 y 8.7.7.4.h; 0: no se revisa")
    h.resultado("Grado (1 baja, 2 media, 3 alta) =", f'MATCH({n("duc")},{{"BAJA","MEDIA","ALTA"}},0)', None, "0", "dn")
    h.resultado("Q que se usa =", f'IF({n("Q")}>0,{n("Q")},CHOOSE({n("dn")},2,3,4))', None, "0.00", "Qu", "Muros de concreto, tabla 4.3.1 de la NTC-Sismo")
    h.resultado("R' que se usa =", f'IF({n("Rp")}>0,{n("Rp")},IF({n("Qu")}>=3,2,1.75))', None, "0.00", "Rpu", "R0 de NTC-Sismo 3.3 (k1 = 1, k2 = 0)")
    h.resultado("Desplazamiento inelástico, δu = δ·Q·R' =", f'{n("delta")}*{n("Qu")}*{n("Rpu")}', "cm", "0.00", "du", "NTC-Sismo 1.7")
    h.resultado("δu/Hmsc (no menor que 0.005) =", f'IF({n("delta")}>0,MAX(0.005,{n("du")}/({n("Hmsc")}*100)),0.005)', None, "0.00000", "rel",
                "Ec. 8.7.7.2.a")


# ----------------------------------------------------------------------------- COMBINACIONES

# Las fuerzas del pier en la base, ya factorizadas (NTC-Criterios 2023: 1.3CM + 1.5CV; con sismo
# 1.1(CM + CVa) ± S, y 0.9CM ± S para la menor compresión). Pu en compresión positiva; Mu en el
# plano positivo cuando comprime el extremo derecho (+x); fuera del plano, positivo cuando
# comprime la cara +y. SY da el momento fuera del plano.
EJEMPLO_COMBINACIONES = [
    # nombre, sismo, Pu, Vu, Vu sísmica, Mu en el plano, Mu fuera del plano
    ("1.3CM+1.5CV", "NO", 236.0, 2.0, None, 9.5, 0.8),
    ("1.1(CM+CVa)+SX+0.3SY", "SI", 192.0, 72.0, 70.0, 640.0, 1.6),
    ("1.1(CM+CVa)+SX−0.3SY", "SI", 192.0, 72.0, 70.0, 640.0, -1.4),
    ("1.1(CM+CVa)−SX+0.3SY", "SI", 186.0, -69.0, -70.0, -636.0, 1.6),
    ("1.1(CM+CVa)−SX−0.3SY", "SI", 186.0, -69.0, -70.0, -636.0, -1.4),
    ("1.1(CM+CVa)+0.3SX+SY", "SI", 190.0, 23.0, 21.0, 196.0, 4.9),
    ("1.1(CM+CVa)+0.3SX−SY", "SI", 190.0, 23.0, 21.0, 196.0, -4.7),
    ("1.1(CM+CVa)−0.3SX+SY", "SI", 188.0, -19.0, -21.0, -186.0, 4.9),
    ("1.1(CM+CVa)−0.3SX−SY", "SI", 188.0, -19.0, -21.0, -186.0, -4.7),
    ("0.9CM+SX+0.3SY", "SI", 118.0, 71.0, 70.0, 632.0, 1.5),
    ("0.9CM+SX−0.3SY", "SI", 118.0, 71.0, 70.0, 632.0, -1.5),
    ("0.9CM−SX+0.3SY", "SI", 112.0, -70.0, -70.0, -630.0, 1.5),
    ("0.9CM−SX−0.3SY", "SI", 112.0, -70.0, -70.0, -630.0, -1.5),
    ("0.9CM+0.3SX+SY", "SI", 116.0, 22.0, 21.0, 191.0, 4.8),
]

COLS_COMB = [
    # (encabezado, ancho, tipo, formato, unidad, nombre)
    ("N°", 5, "resultado", "0", None, None),
    ("Combinación", 26, "dato", "@", None, "kn"),
    ("¿Sismo?", 8, "dato", "@", None, "ks"),
    ("Pu (+ compresión)", 11, "dato", "0.00", "t", "kp"),
    ("Vu en el plano", 10, "dato", "0.00", "t", "kv"),
    ("Vu por sismo (vacío: todo)", 11, "dato", "0.00", "t", "kvs"),
    ("Mu en el plano (+ comprime +x)", 12, "dato", "0.00", "t·m", "km3"),
    ("Mu fuera del plano (+ comprime +y)", 12, "dato", "0.00", "t·m", "km2"),
    ("D/C en el plano (solo Mu en el plano)", 11, "resultado", "0.000", None, "kdcp"),
    ("D/C flexocompresión (P–Mx–My)", 11, "resultado", "0.000", None, "kdc"),
    ("Ve de diseño", 10, "resultado", "0.00", "t", "kve"),
    ("VR en el plano", 10, "resultado", "0.00", "t", "kvr"),
    ("Ve/VR", 9, "resultado", "0.000", None, "kdv"),
    ("Ve/tope de la sección", 9, "resultado", "0.000", None, "kdt"),
    ("Ve/VR por fricción en la junta", 10, "resultado", "0.000", None, "kdf"),
    ("Estado", 11, "texto", "@", None, "kest"),
]
COMB_FILA = 5                       # renglón del encabezado de la tabla
COMB_COL = 2                        # columna B
COMB_PRIMERA = COMB_FILA + 1        # primer renglón de combinaciones


def comb_ref(j, i, absoluta=False):
    """La celda de la combinación i (desde 0) en la columna j de COMBINACIONES."""
    return ref(COMB_PRIMERA + i, COMB_COL + j, absoluta)


def comb_col(nombre):
    """El índice de columna de COMBINACIONES por su nombre corto («kp»)."""
    return next(j for j, c in enumerate(COLS_COMB) if c[5] == nombre)


def hoja_combinaciones(lb, h):
    titulo_de_tabla(lb, h, "COMBINACIONES DE CARGA DEL MURO (NTC-Concreto 2023)",
                    "Fuerzas del muro en su sección crítica (la base), ya factorizadas: una por renglón, hasta 24. Pu positiva en "
                    "compresión (en ETABS la compresión es negativa); Mu en el plano positivo cuando comprime el extremo derecho "
                    "(+x); Mu fuera del plano positivo cuando comprime la cara +y. «Vu por sismo» es la parte del cortante debida al "
                    "sismo, la que se amplifica en ductilidad alta (8.7.4.3.2); si se deja vacía se amplifica todo Vu. Por renglón: la "
                    "relación D/C radial de flexocompresión (5.3; en el plano y con los dos momentos, como el motor de CadLink), el "
                    "cortante de diseño Ve contra VR y contra el tope de la sección, y la fricción en la junta de la base (5.7).",
                    len(COLS_COMB))
    h.poner(3, 2, "Los renglones sin nombre no cuentan.", estilo=lb.estilos.xf(8, cursiva=True, color=GRIS_NOTA))
    columnas = [c[:5] for c in COLS_COMB]
    t = TablaEnHoja(lb, h, COMB_FILA, COMB_COL, columnas, NCOMB)
    for i in range(NCOMB):
        r = COMB_PRIMERA + i
        ej = EJEMPLO_COMBINACIONES[i] if i < len(EJEMPLO_COMBINACIONES) else None
        t.poner(i, 0, formula=f"{i + 1}")
        for j, v in enumerate(ej if ej else (None,) * 7):
            t.poner(i, 1 + j, v)
        h.lista(r, COMB_COL + 2, SI_NO)
        nom = comb_ref(1, i)
        aux = lambda col: f"_ARMADO!${col}${AUX_PRIMERA + i}"  # noqa: E731
        t.poner(i, comb_col("kdcp"), formula=f'IF({nom}="","",_BIAXIAL!{BIAX_DCP[i]})')
        t.poner(i, comb_col("kdc"), formula=f'IF({nom}="","",_BIAXIAL!{BIAX_DC[i]})')
        t.poner(i, comb_col("kve"), formula=f'IF({nom}="","",{aux(AUXC["Ve"])}/1000)')
        t.poner(i, comb_col("kvr"), formula=f'IF({nom}="","",{aux(AUXC["VR"])}/1000)')
        t.poner(i, comb_col("kdv"), formula=f'IF({nom}="","",IFERROR({aux(AUXC["Ve"])}/{aux(AUXC["VR"])},9.999))')
        t.poner(i, comb_col("kdt"), formula=f'IF({nom}="","",{aux(AUXC["Ve"])}/({n("tope")}*1000))')
        t.poner(i, comb_col("kdf"), formula=f'IF({nom}="","",IFERROR({aux(AUXC["Ve"])}/({n("VRf")}*1000),9.999))')
        dc = [comb_ref(comb_col(x), i) for x in ("kdc", "kdv", "kdt", "kdf")]
        t.poner(i, comb_col("kest"), formula=f'IF({nom}="","",IF(AND({",".join(d + "<=1" for d in dc)}),"CUMPLE","NO CUMPLE"))')
        for x in ("kdcp", "kdc", "kdv", "kdt", "kdf"):
            h.condicional_mayor_que_1(r, COMB_COL + comb_col(x))
    ultima = COMB_PRIMERA + NCOMB - 1
    h.condicional_cumple(COMB_PRIMERA, COMB_COL + comb_col("kest"), ultima, COMB_COL + comb_col("kest"))
    for (enc, ancho, tipo, fmt, uni, nombre) in COLS_COMB:
        if nombre:
            j = comb_col(nombre)
            lb.nombre(n(nombre), rango(h.nombre, COMB_PRIMERA, COMB_COL + j, ultima, COMB_COL + j))
    h.area_impresion = [(1, 1, ultima + 1, COMB_COL + len(COLS_COMB))]
    h.filas_titulo = (COMB_FILA, COMB_FILA)
    h.horizontal = True
    return t


# ----------------------------------------------------------------------------- _ARMADO

ARM_PRIMERA = 5                         # primer renglón de las capas y de las varillas
AUX_PRIMERA = 5                         # primer renglón de lo de cada combinación
AUXC = dict(zip(
    ["i", "val", "sis", "P", "V", "Vs", "M3", "M2", "ac", "Vc", "Vn", "Mpr", "Om", "OmU", "fac", "Vush", "Ve", "VR", "rtq", "rq",
     "vmn", "fr6", "sp", "sn", "ycum", "yno"],
    [letra(27 + k) for k in range(26)]))   # de AA a AZ
GRAF_COL = 79                           # CA: los datos de las gráficas
GRAF_PRIMERA = 5
BIS_COL = {+1: 14, -1: 20}              # N y T: la bisección de c en cada extremo
BIS_N = 50
HX_FILA = 60                            # el arreglo de estribos y grapas del borde


def rng(hoja, col, f1, f2):
    """Rango absoluto de una columna («'_ARMADO'!$B$5:$B$124»)."""
    return rango(hoja, f1, col, f2, col)


def hoja_armado(lb, h):
    s_t, s_e = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc")
    s_v, s_x = estilo_aux(lb), estilo_aux(lb, "texto")
    h.poner(1, 1, "Capas de refuerzo vertical, varillas, eje neutro de los bordes y lo de cada combinación (auxiliar de «MURO»; no se imprime)",
            estilo=s_t)
    for c in range(1, 120):
        h.ancho(c, 10)

    # ---- las capas: una por cada posición de varilla a lo largo del muro (malla y bordes), de
    # izquierda a derecha: las columnas del borde izquierdo, la malla y las del borde derecho.
    h.poner(3, 1, "CAPAS A LO LARGO DEL MURO", estilo=s_t)
    for j, enc in enumerate(("Capa", "x (cm)", "Barras", "As (cm²)", "Origen")):
        h.poner(4, 1 + j, enc, estilo=s_e)
    nb, nm, Lw, Lb, ins = n("nb"), n("nm"), n("Lw"), n("Lb"), n("ins")
    for i in range(1, NL + 1):
        f = ARM_PRIMERA + i - 1
        A = f"$A{f}"
        xbe = f"({ins}+({{j}})*({Lb}-2*{ins})/MAX(1,{n('nx')}-1))"
        h.poner(f, 1, i, estilo=s_v)
        x = (f"IF({A}<={nb},{xbe.format(j=f'{A}-1')},IF({A}<={nb}+{nm},{n('x0m')}+({A}-{nb}-1)*{n('paso')},"
             f"IF({A}<=2*{nb}+{nm},{Lw}-{Lb}+{xbe.format(j=f'{A}-{nb}-{nm}-1')},0)))")
        h.poner(f, 2, formula=x, estilo=s_v)
        barras = (f"IF({A}<={nb},IF(OR({A}=1,{A}={nb}),{n('ny')},2),IF({A}<={nb}+{nm},{n('capas')},"
                  f"IF({A}<=2*{nb}+{nm},IF(OR({A}={nb}+{nm}+1,{A}=2*{nb}+{nm}),{n('ny')},2),0)))")
        h.poner(f, 3, formula=barras, estilo=s_v)
        h.poner(f, 4, formula=f"$C{f}*IF(AND({A}>{nb},{A}<={nb}+{nm}),{n('av')},{n('al')})", estilo=s_v)
        h.poner(f, 5, formula=f'IF($C{f}=0,"",IF(AND({A}>{nb},{A}<={nb}+{nm}),"malla","borde"))', estilo=s_x)
    u = ARM_PRIMERA + NL - 1
    lb.nombre(n("lx"), rng(h.nombre, 2, ARM_PRIMERA, u))
    lb.nombre(n("ln"), rng(h.nombre, 3, ARM_PRIMERA, u))
    lb.nombre(n("las"), rng(h.nombre, 4, ARM_PRIMERA, u))

    # ---- las varillas, cada una con sus coordenadas desde la esquina de abajo a la izquierda: primero
    # las filas intermedias de las cuatro columnas extremas de los bordes y después dos lugares por
    # capa (abajo y arriba; con una capa de malla, solo el del centro). Así las varillas que hay son
    # los primeros renglones de la lista y las sumas de la superficie recorren solo esos.
    h.poner(3, 7, "VARILLAS (x, y desde la esquina de abajo a la izquierda)", estilo=s_t)
    for j, enc in enumerate(("Varilla", "x (cm)", "y (cm)", "db (cm)", "Área (cm²)", "Origen")):
        h.poner(4, 7 + j, enc, estilo=s_e)
    t_, cv, capas = n("t"), n("cv"), n("capas")
    for r in range(1, NBAR + 1):
        f = ARM_PRIMERA + r - 1
        h.poner(f, 7, r, estilo=s_v)
        if r > NEXTRA:
            i = (r - NEXTRA - 1) // 2 + 1
            lado = (r - NEXTRA - 1) % 2        # 0 abajo, 1 arriba
            fc_ = ARM_PRIMERA + i - 1
            borde = f"OR({i}<={nb},AND({i}>{nb}+{nm},{i}<=2*{nb}+{nm}))"
            malla = f"AND({i}>{nb},{i}<={nb}+{nm})"
            h.poner(f, 8, formula=f"$B${fc_}", estilo=s_v)
            y_b = ins if lado == 0 else f"{t_}-{ins}"
            y_m = f"IF({capas}=2,{cv if lado == 0 else f'{t_}-{cv}'},{t_}/2)"
            h.poner(f, 9, formula=f"IF({borde},{y_b},IF({malla},{y_m},0))", estilo=s_v)
            d_m = n("dbv") if lado == 0 else f"IF({capas}=2,{n('dbv')},0)"
            h.poner(f, 10, formula=f"IF({borde},{n('dbl')},IF({malla},{d_m},0))", estilo=s_v)
        else:
            e = r - 1
            col, fila = e // (NY_MAX - 2), e % (NY_MAX - 2) + 1
            capa = ["1", nb, f"{nb}+{nm}+1", f"2*{nb}+{nm}"][col]
            existe = f"AND({n('bon')}=1,{fila}<={n('ny')}-2)"
            h.poner(f, 8, formula=f"IF({existe},INDEX({n('lx')},{capa}),0)", estilo=s_v)
            h.poner(f, 9, formula=f"IF({existe},{ins}+{fila}*({t_}-2*{ins})/({n('ny')}-1),0)", estilo=s_v)
            h.poner(f, 10, formula=f"IF({existe},{n('dbl')},0)", estilo=s_v)
        h.poner(f, 11, formula=f"PI()*$J{f}^2/4", estilo=s_v)
        h.poner(f, 12, formula=f'IF($J{f}=0,"",IF(AND($J{f}={n("dbl")},{n("bon")}=1,OR($H{f}<{Lb},$H{f}>{Lw}-{Lb})),"borde","malla"))', estilo=s_x)
    u = ARM_PRIMERA + NBAR - 1
    h.poner(2, 7, "Renglones con varilla posible:", estilo=s_x)
    h.poner(2, 10, formula=f"{NEXTRA}+2*MAX(1,{n('ncap')})", estilo=s_v)
    lb.nombre(n("nbr"), rango(h.nombre, 2, 10))
    lb.nombre(n("bx"), rng(h.nombre, 8, ARM_PRIMERA, u))
    lb.nombre(n("by"), rng(h.nombre, 9, ARM_PRIMERA, u))
    lb.nombre(n("bd"), rng(h.nombre, 10, ARM_PRIMERA, u))
    lb.nombre(n("ba"), rng(h.nombre, 11, ARM_PRIMERA, u))


def dinamico(nombre, cuantos):
    """Los primeros renglones de un rango con nombre: INDEX(r,1):INDEX(r,n) (Excel y CadLink lo aceptan)."""
    return f"INDEX({n(nombre)},1):INDEX({n(nombre)},{cuantos})"


def capas(nombre):
    """Solo las capas que hay («las», «lx»)."""
    return dinamico(nombre, f"MAX(1,{n('ncap')})")


def varillas(nombre):
    """Solo los renglones de la lista de varillas que pueden tener varilla («bx», «by», «ba»)."""
    return dinamico(nombre, n("nbr"))


def fs_capas(c, d, fy, a):
    """El esfuerzo del acero de cada capa (arreglo): Es·εcu(c − d)/c entre ±fy, menos f''c si la capa está dentro del bloque."""
    e = f"({n('Es')}*0.003*({c}-{d})/{c})"
    return f"((ABS({e}+{fy})-ABS({e}-{fy}))/2-{n('fcpp')}*({d}<{a}))"


def p_en_el_plano(c, lado=+1, factor=1.0):
    """P (kg) de la sección con el eje neutro a la profundidad c comprimiendo el extremo +x (lado +1) o −x (3.6.1)."""
    Lw = n("Lw")
    a = f"MIN({n('b1')}*{c},{Lw})"
    d = f"({Lw}-{capas('lx')})" if lado > 0 else f"({capas('lx')})"
    fy = n("fy") if factor == 1.0 else f"{factor}*{n('fy')}"
    return f"{n('fcpp')}*{a}*{n('t')}+SUMPRODUCT({capas('las')}*{fs_capas(c, d, fy, a)})"


def m_en_el_plano(c, factor=1.0):
    """My (kg·cm) respecto del centro del muro con el eje neutro a la profundidad c comprimiendo el extremo +x."""
    Lw = n("Lw")
    a = f"MIN({n('b1')}*{c},{Lw})"
    d = f"({Lw}-{capas('lx')})"
    fy = n("fy") if factor == 1.0 else f"{factor}*{n('fy')}"
    return f"{n('fcpp')}*{a}*{n('t')}*({Lw}-{a})/2+SUMPRODUCT({capas('las')}*{fs_capas(c, d, fy, a)}*({capas('lx')}-{Lw}/2))"


def armado_bisecciones(lb, h):
    """La profundidad del eje neutro de cada extremo con la resistencia nominal (EstadoConCarga: bisección en ln c)."""
    s_t, s_e, s_v = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb)
    for lado, nombre, objetivo in ((+1, "cxp", f"({n('pbp')}*1000)"), (-1, "cxn", f"({n('pbn')}*1000)")):
        c0 = BIS_COL[lado]
        h.poner(3, c0, f"EJE NEUTRO, EXTREMO {'+x' if lado > 0 else '−x'} (bisección en ln c, P = Pu de la combinación de mayor carga)", estilo=s_t)
        for j, enc in enumerate(("Paso", "ln c bajo", "ln c alto", "c (cm)", "P(c) (kg)")):
            h.poner(4, c0 + j, enc, estilo=s_e)
        L = [letra(c0 + j) for j in range(5)]
        for k in range(1, BIS_N + 1):
            f = ARM_PRIMERA + k - 1
            h.poner(f, c0, k, estilo=s_v)
            if k == 1:
                h.poner(f, c0 + 1, formula=f"LN(0.0000001*{n('Lw')})", estilo=s_v)
                h.poner(f, c0 + 2, formula=f"LN(1000000000*{n('Lw')})", estilo=s_v)
            else:
                g = f - 1
                h.poner(f, c0 + 1, formula=f"IF({L[4]}{g}<{objetivo},LN({L[3]}{g}),{L[1]}{g})", estilo=s_v)
                h.poner(f, c0 + 2, formula=f"IF({L[4]}{g}<{objetivo},{L[2]}{g},LN({L[3]}{g}))", estilo=s_v)
            h.poner(f, c0 + 3, formula=f"EXP(({L[1]}{f}+{L[2]}{f})/2)", estilo=s_v)
            h.poner(f, c0 + 4, formula=p_en_el_plano(f"{L[3]}{f}", lado), estilo=s_v)
        fin = ARM_PRIMERA + BIS_N - 1
        fr = fin + 2
        h.poner(fr, c0, "P con c muy grande", estilo=s_v)
        h.poner(fr, c0 + 1, formula=p_en_el_plano(f"EXP({L[2]}{ARM_PRIMERA})", lado), estilo=s_v)
        h.poner(fr + 1, c0, "P con c muy chica", estilo=s_v)
        h.poner(fr + 1, c0 + 1, formula=p_en_el_plano(f"EXP({L[1]}{ARM_PRIMERA})", lado), estilo=s_v)
        h.poner(fr + 2, c0, "c (cm)", estilo=s_v)
        # Fuera de lo que resiste la sección (más que P0 o que la tensión pura) la c es el peralte o 0;
        # si ni con c muy grande alcanza, es la compresión pura (c = ∞, y se toma el peralte/β1).
        tol = f"0.000000001*MAX(1,ABS({n('P0k')}))"
        h.poner(fr + 2, c0 + 1, formula=(
            f"IF({objetivo}>{n('P0k')}+{tol},{n('Lw')},IF({objetivo}<{n('PTk')}-{tol},0,"
            f"IF({letra(c0 + 1)}{fr}<{objetivo},{n('Lw')}/{n('b1')},IF({letra(c0 + 1)}{fr + 1}>{objetivo},0,"
            f"MIN({L[3]}{fin},{n('Lw')}/{n('b1')})))))"), estilo=s_v)
        lb.nombre(n(nombre), rango(h.nombre, fr + 2, c0 + 1))


def armado_estribos(lb, h):
    """
    El arreglo del refuerzo transversal del elemento de borde (ArregloDeBorde.De): núcleo, ramas,
    hx con los estribos encadenados (Tramos) y las grapas puestas donde parten el mayor vano, la
    relación de aspecto y el traslape de los estribos.
    """
    s_t, s_e, s_v, s_x = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb), estilo_aux(lb, "texto")
    f0 = HX_FILA
    h.poner(f0, 14, "ARREGLO DE ESTRIBOS Y GRAPAS DEL ELEMENTO DE BORDE (ArregloDeBorde)", estilo=s_t)
    Lb, t_ = n("Lb"), n("t")
    escalares = [
        ("hxlx", "Lado mayor a lo largo de x (1 sí)", f"IF({Lb}>={t_},1,0)"),
        ("hnl", "Columnas a lo largo del lado mayor, nL", f"IF({n('hxlx')}=1,{n('nx')},{n('ny')})"),
        ("hnc", "Filas a lo largo del lado menor, nC", f"IF({n('hxlx')}=1,{n('ny')},{n('nx')})"),
        ("hgc", "Grapas paralelas al lado menor", f"MIN(MAX(IF({n('hxlx')}=1,{n('gc')},{n('gl')}),0),MAX(0,{n('hnl')}-2))"),
        ("hgl", "Grapas paralelas al lado mayor", f"MIN(MAX(IF({n('hxlx')}=1,{n('gl')},{n('gc')}),0),MAX(0,{n('hnc')}-2))"),
        ("hk", "Estribos encadenados, k", f"MIN(MAX({n('ke')},1),MAX(1,{n('hnl')}-1))"),
        ("hladol", "Lado mayor", f"MAX({Lb},{t_})"),
        ("hladoc", "Lado menor", f"MIN({Lb},{t_})"),
        ("hspl", "Separación entre columnas", f"({n('hladol')}-2*{n('ins')})/MAX(1,{n('hnl')}-1)"),
        ("hspc", "Separación entre filas", f"({n('hladoc')}-2*{n('ins')})/MAX(1,{n('hnc')}-1)"),
        ("hvanos", "Vanos de la cadena, nL + k − 2", f"{n('hnl')}+{n('hk')}-2"),
        ("hbas", "Vanos por estribo (entero)", f"INT({n('hvanos')}/{n('hk')})"),
        ("hres", "Estribos con un vano más", f"MOD({n('hvanos')},{n('hk')})"),
    ]
    for k, (nom, txt, fml) in enumerate(escalares):
        f = f0 + 1 + k
        h.poner(f, 14, txt, estilo=s_x)
        h.poner(f, 17, formula=fml, estilo=s_v)
        lb.nombre(n(nom), rango(h.nombre, f, 17))
    # Los estribos encadenados (Tramos): del h-ésimo, su primera columna i y su última j.
    ft = f0 + 1
    for j, enc in enumerate(("Estribo h", "i", "j", "Activo")):
        h.poner(ft, 19 + j, enc, estilo=s_e)
    for hh in range(9):
        f = ft + 1 + hh
        h.poner(f, 19, hh, estilo=s_v)
        h.poner(f, 20, formula="0" if hh == 0 else f"MAX(0,$U{f - 1}-1)", estilo=s_v)
        h.poner(f, 21, formula=f"MIN({n('hnl')}-1,$T{f}+{n('hbas')}+IF($S{f}<{n('hres')},1,0))", estilo=s_v)
        h.poner(f, 22, formula=f"IF($S{f}<{n('hk')},1,0)", estilo=s_v)
    tr_i = f"$T${ft + 1}:$T${ft + 9}"
    tr_j = f"$U${ft + 1}:$U${ft + 9}"
    tr_a = f"$V${ft + 1}:$V${ft + 9}"
    # Columnas soportadas por los estribos y, después, por cada grapa (la que parte el mayor vano).
    fi = f0 + 12
    c1 = 24                                   # X: columna c = 0
    idx = f"${letra(c1)}${fi}:${letra(c1 + 9)}${fi}"
    h.poner(fi, 23, "Columna c", estilo=s_e)
    for c in range(10):
        h.poner(fi, c1 + c, c, estilo=s_v)
    h.poner(fi + 1, 23, "Con estribo", estilo=s_x)
    for c in range(10):
        col = letra(c1 + c)
        h.poner(fi + 1, c1 + c, formula=(f"IF({col}${fi}>={n('hnl')},0,IF(OR({col}${fi}=0,{col}${fi}={n('hnl')}-1,"
                                         f"COUNTIFS({tr_j},{col}${fi},{tr_a},1)>0,COUNTIFS({tr_j},{col}${fi}+1,{tr_a},1,$S${ft + 1}:$S${ft + 9},\"<\"&({n('hk')}-1))>0),1,0))"),
                 estilo=s_v)
    for g in range(1, 9):
        fs_ = fi + 2 * g                         # puntajes
        fsop = fi + 2 * g + 1                    # soportadas después de la grapa g
        prev = fs_ - 1
        h.poner(fs_, 23, f"Grapa {g}: vano", estilo=s_x)
        h.poner(fsop, 23, f"Tras la grapa {g}", estilo=s_x)
        S = f"${letra(c1)}${prev}:${letra(c1 + 9)}${prev}"
        for c in range(10):
            col = letra(c1 + c)
            atras = f"SUMPRODUCT(MAX(({idx}<{col}${fi})*{S}*{idx}))"
            adelante = f"SUMPRODUCT(MIN(({idx}>{col}${fi})*{S}*{idx}+(1-({idx}>{col}${fi})*{S})*999))"
            h.poner(fs_, c1 + c, formula=(f"IF(AND({g}<={n('hgc')},{col}{prev}=0,{col}${fi}>=1,{col}${fi}<={n('hnl')}-2),"
                                          f"MIN({col}${fi}-{atras},{adelante}-{col}${fi}),-1)"), estilo=s_v)
        sc = f"${letra(c1)}${fs_}:${letra(c1 + 9)}${fs_}"
        h.poner(fs_, c1 + 10, formula=f"IF(MAX({sc})<0,-1,MATCH(MAX({sc}),{sc},0)-1)", estilo=s_v)
        for c in range(10):
            col = letra(c1 + c)
            h.poner(fsop, c1 + c, formula=f"IF(OR({col}{prev}=1,{col}${fi}=${letra(c1 + 10)}${fs_}),1,0)", estilo=s_v)
    ffin = fi + 17                              # las soportadas al final
    S = f"${letra(c1)}${ffin}:${letra(c1 + 9)}${ffin}"
    fg = ffin + 1
    h.poner(fg, 23, "Vano a la siguiente", estilo=s_x)
    for c in range(10):
        col = letra(c1 + c)
        adelante = f"SUMPRODUCT(MIN(({idx}>{col}${fi})*{S}*{idx}+(1-({idx}>{col}${fi})*{S})*999))"
        h.poner(fg, c1 + c, formula=f"IF(AND({col}{ffin}=1,{col}${fi}<{n('hnl')}-1),{adelante}-{col}${fi},0)", estilo=s_v)
    # Las filas: las de las caras van en los estribos y las intermedias en grapas paralelas al lado
    # mayor (ReglasDeColumnas.IntermediasSoportadas).
    fr = fg + 2
    h.poner(fr, 23, "Fila r", estilo=s_e)
    for r in range(10):
        h.poner(fr, c1 + r, r, estilo=s_v)
    ridx = f"${letra(c1)}${fr}:${letra(c1 + 9)}${fr}"
    h.poner(fr + 1, 23, "Intermedia con grapa", estilo=s_x)
    for kk in range(8):
        col = letra(c1 + kk)
        nint = f"({n('hnc')}-2)"
        h.poner(fr + 1, c1 + kk, formula=(f"IF({kk}<{n('hgl')},MIN(MAX(ROUND(({kk}+1)*({nint}+1)/({n('hgl')}+1),0)-1,0),MAX(0,{nint}-1))+1,-9)"),
                 estilo=s_v)
    gint = f"${letra(c1)}${fr + 1}:${letra(c1 + 7)}${fr + 1}"
    h.poner(fr + 2, 23, "Soportada", estilo=s_x)
    for r in range(10):
        col = letra(c1 + r)
        h.poner(fr + 2, c1 + r, formula=(f"IF({col}${fr}>={n('hnc')},0,IF(OR({col}${fr}=0,{col}${fr}={n('hnc')}-1,COUNTIF({gint},{col}${fr})>0),1,0))"),
                 estilo=s_v)
    R = f"${letra(c1)}${fr + 2}:${letra(c1 + 9)}${fr + 2}"
    h.poner(fr + 3, 23, "Vano a la siguiente", estilo=s_x)
    for r in range(10):
        col = letra(c1 + r)
        adelante = f"SUMPRODUCT(MIN(({ridx}>{col}${fr})*{R}*{ridx}+(1-({ridx}>{col}${fr})*{R})*999))"
        h.poner(fr + 3, c1 + r, formula=f"IF(AND({col}{fr + 2}=1,{col}${fr}<{n('hnc')}-1),{adelante}-{col}${fr},0)", estilo=s_v)
    de = f"IF({n('se')}>0,{n('dbe')},0)"
    resultados = [
        ("hxl", "hx a lo largo del lado mayor", f"MAX(${letra(c1)}${fg}:${letra(c1 + 9)}${fg})*{n('hspl')}"),
        ("hxc", "hx a lo largo del lado menor", f"MAX(${letra(c1)}${fr + 3}:${letra(c1 + 9)}${fr + 3})*{n('hspc')}"),
        ("hsop", "Columnas soportadas", f"SUM({S})"),
        ("hsopr", "Filas soportadas", f"SUM({R})"),
        ("hancho", "Ancho de los estribos", f"({n('hladoc')}-2*{n('ins')})+{n('dbl')}+{de}"),
        ("haspecto", "Relación de aspecto mayor de los estribos",
         f"SUMPRODUCT(MAX({tr_a}*(({tr_j}-{tr_i})*{n('hspl')}+{n('dbl')}+{de})))/{n('hancho')}"),
    ]
    for k, (nom, txt, fml) in enumerate(resultados):
        f = fr + 5 + k
        h.poner(f, 14, txt, estilo=s_x)
        h.poner(f, 17, formula=fml, estilo=s_v)
        lb.nombre(n(nom), rango(h.nombre, f, 17))


def armado_combinaciones(lb, h):
    """Lo de cada combinación: cortante (CortanteDeMuros), Ωv, el FR de 3.8.2.8.1, esfuerzos de 8.7.7.3 y las gráficas."""
    s_t, s_e, s_v = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb)
    c0 = 27
    h.poner(3, c0, "LO DE CADA COMBINACIÓN (en kg y cm)", estilo=s_t)
    encabezados = {
        "i": "N°", "val": "Con nombre", "sis": "Con sismo", "P": "Pu (kg)", "V": "|Vu| (kg)", "Vs": "|Vu sísmico| (kg)",
        "M3": "Mu en el plano (kg·cm)", "M2": "Mu fuera (kg·cm)", "ac": "αc", "Vc": "αc√f'c·Acv (kg)", "Vn": "Vn (kg)",
        "Mpr": "Mpr (kg·cm)", "Om": "Mpr/Mu", "OmU": "Ωv", "fac": "Ωv·ωv", "Vush": "Vush (kg)", "Ve": "Ve (kg)", "VR": "VR (kg)",
        "rtq": "ρt que pide", "rq": "Pide refuerzo por cortante", "vmn": "Vu·Mn/Mu (kg)", "fr6": "Vn < Vu·Mn/Mu", "sp": "σ +x (kg/cm²)",
        "sn": "σ −x (kg/cm²)", "ycum": "Pu que cumple", "yno": "Pu que no cumple"}
    for k, col in AUXC.items():
        h.poner(4, c0 + list(AUXC).index(k), encabezados[k], estilo=s_e)
    for i in range(NCOMB):
        f = AUX_PRIMERA + i
        C = lambda k: f"${AUXC[k]}{f}"  # noqa: E731
        com = lambda nombre: f"COMBINACIONES!{comb_ref(comb_col(nombre), i)}"  # noqa: E731
        fml = {
            "i": f"{i + 1}",
            "val": f'IF({com("kn")}<>"",1,0)',
            "sis": f'IF(AND({C("val")}=1,{com("ks")}="SI"),1,0)',
            "P": f'IF({C("val")}=1,N({com("kp")})*1000,0)',
            "V": f'IF({C("val")}=1,ABS(N({com("kv")}))*1000,0)',
            "Vs": f'IF(ISNUMBER({com("kvs")}),ABS({com("kvs")})*1000,{C("V")})',
            "M3": f'IF({C("val")}=1,N({com("km3")})*100000,0)',
            "M2": f'IF({C("val")}=1,N({com("km2")})*100000,0)',
            "ac": f'IF({C("P")}<0,MIN({n("ac0")},MAX(0,0.53*(1+{C("P")}/(35*{n("Ag")})))),{n("ac0")})',
            "Vc": f'{C("ac")}*{n("rv")}*{n("Acv")}',
            "Vn": f'{C("Vc")}+{n("Vs")}*1000',
            "Mpr": f'IFERROR({interp_diag(C("P") + "/1000", "dPpr", "dMpr")},0)*100000',
            "Om": f'IF(AND({C("sis")}=1,ABS({C("M3")})>0.000001),MAX(1,{C("Mpr")}/ABS({C("M3")})),"")',
            "OmU": f'IF({n("conmpr")}=1,IF(ISNUMBER({C("Om")}),{C("Om")},{n("OmV")}),{n("OmV")})',
            "fac": f'IF(AND({n("dn")}=3,{C("sis")}=1),MIN({C("OmU")}*{n("wv")},2),1)',
            "Vush": f'IF(AND({n("dn")}=3,{C("sis")}=1),MIN({C("V")},{C("Vs")}),0)',
            "Ve": f'{C("V")}-{C("Vush")}+{C("fac")}*{C("Vush")}',
            "VR": f'{n("FRv")}*IF({n("dn")}=3,MIN({C("Vn")},{n("VnMax")}*1000),{C("Vn")})',
            "rtq": f'IF({C("val")}=1,MAX(0,({C("Ve")}/{n("FRv")}-{C("Vc")})/({n("fyt")}*{n("Acv")})),0)',
            "rq": f'IF(AND({C("val")}=1,{C("Ve")}>{n("FRv")}*{C("Vc")}),1,0)',
            "vmn": f'IF(AND({C("sis")}=1,ABS({C("M3")})>0.000001),{C("V")}*{n("Mnmax")}*100000/ABS({C("M3")}),"")',
            "fr6": f'IF(ISNUMBER({C("vmn")}),IF(MIN({C("Vn")},{n("VnMax")}*1000)<{C("vmn")},1,0),0)',
            "sp": f'IF({C("sis")}=1,{C("P")}/{n("Ag")}+6*{C("M3")}/({n("t")}*{n("Lw")}^2)+6*ABS({C("M2")})/({n("Lw")}*{n("t")}^2),"")',
            "sn": f'IF({C("sis")}=1,{C("P")}/{n("Ag")}-6*{C("M3")}/({n("t")}*{n("Lw")}^2)+6*ABS({C("M2")})/({n("Lw")}*{n("t")}^2),"")',
            "ycum": f'IF(AND({C("val")}=1,N({com("kdc")})<=1),{com("kp")},NA())',
            "yno": f'IF(AND({C("val")}=1,N({com("kdc")})>1),{com("kp")},NA())',
        }
        for k in AUXC:
            h.poner(f, c0 + list(AUXC).index(k), formula=fml[k], estilo=s_v)
    u = AUX_PRIMERA + NCOMB - 1
    for k in AUXC:
        lb.nombre(n("x" + k), rng(h.nombre, c0 + list(AUXC).index(k), AUX_PRIMERA, u))


def interp_diag(p, col_p, col_m):
    """Interpolación lineal de una columna de DIAGRAMA (col_m) a la carga p sobre su columna de cargas (col_p, descendente)."""
    P_, M_ = n(col_p), n(col_m)
    i = f"MATCH({p},{P_},-1)"
    return (f"INDEX({M_},{i})+IF(INDEX({P_},{i}+1)=INDEX({P_},{i}),0,({p}-INDEX({P_},{i}))/(INDEX({P_},{i}+1)-INDEX({P_},{i})))"
            f"*(INDEX({M_},{i}+1)-INDEX({M_},{i}))")


def armado_graficas(lb, h):
    """Los diagramas cerrados (rama positiva y su espejo) para las gráficas de DIAGRAMA."""
    s_t, s_e, s_v = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb)
    c0 = GRAF_COL
    h.poner(3, c0, "DATOS DE LAS GRÁFICAS (rama positiva y su espejo)", estilo=s_t)
    encs = ("M nominal en el plano (t·m)", "Pn (t)", "M de diseño en el plano (t·m)", "PR (t)",
            "M nominal fuera del plano (t·m)", "Pn (t)", "M de diseño fuera del plano (t·m)", "PR (t)")
    for j, e in enumerate(encs):
        h.poner(4, c0 + j, e, estilo=s_e)
    b18 = sup_bloque(NMER - 1)
    for r in range(1, 2 * NPTS + 1):
        f = GRAF_PRIMERA + r - 1
        k, sg = (r, "") if r <= NPTS else (2 * NPTS + 1 - r, "-")
        fd = DIAG_PRIMERA + k - 1
        fs_ = b18 + 1 + k
        h.poner(f, c0, formula=f"{sg}DIAGRAMA!$G${fd}", estilo=s_v)
        h.poner(f, c0 + 1, formula=f"DIAGRAMA!$F${fd}", estilo=s_v)
        h.poner(f, c0 + 2, formula=f"{sg}DIAGRAMA!$J${fd}", estilo=s_v)
        h.poner(f, c0 + 3, formula=f"DIAGRAMA!$I${fd}", estilo=s_v)
        h.poner(f, c0 + 4, formula=f"{sg}_SUPERFICIE!${SUPC['Mnx']}${fs_}", estilo=s_v)
        h.poner(f, c0 + 5, formula=f"_SUPERFICIE!${SUPC['Pn']}${fs_}", estilo=s_v)
        h.poner(f, c0 + 6, formula=f"{sg}_SUPERFICIE!${SUPC['MRx']}${fs_}", estilo=s_v)
        h.poner(f, c0 + 7, formula=f"_SUPERFICIE!${SUPC['PR']}${fs_}", estilo=s_v)


# ----------------------------------------------------------------------------- DIAGRAMA

DIAG_FILA = 5
DIAG_PRIMERA = DIAG_FILA + 1
DIAG_COLS = [
    # (encabezado, ancho, tipo, formato, unidad, nombre)
    ("Punto", 6, "resultado", "0", None, None),
    ("c (cm)", 10, "resultado", "0.00", None, "dc"),
    ("εt", 9, "resultado", "0.00000", None, "det"),
    ("FR", 7, "resultado", "0.000", None, "dfr"),
    ("Pn (t)", 10, "resultado", "0.00", None, "dPn"),
    ("Mn (t·m)", 10, "resultado", "0.00", None, "dMn"),
    ("FR·Pn sin tope (t)", 10, "resultado", "0.00", None, "dPRs"),
    ("PR = FR·Pn ≤ PR,máx (t)", 11, "resultado", "0.00", None, "dPR"),
    ("MR = FR·Mn (t·m)", 10, "resultado", "0.00", None, "dMR"),
    ("Ppr con 1.25fy (t)", 10, "resultado", "0.00", None, "dPpr"),
    ("Mpr con 1.25fy (t·m)", 10, "resultado", "0.00", None, "dMpr"),
]


def fr_de(et):
    """FR de la tabla 3.8.2.2 (con estribos): 0.65 controlada por compresión, 0.90 por tensión y la recta entre las dos."""
    ety = n("ety")
    return f"IF({et}<={ety},0.65,IF({et}>={ety}+0.003,0.9,0.65+0.25*({et}-{ety})/0.003))"


def hoja_diagrama(lb, h):
    titulo_de_tabla(lb, h, "DIAGRAMA DE INTERACCIÓN EN EL PLANO DEL MURO (NTC-Concreto 2023)",
                    "Puntos del diagrama P–M en el plano (eje neutro perpendicular al muro, comprimiendo el extremo +x; por "
                    "simetría el del −x es su espejo) por compatibilidad de deformaciones (3.6.1): εcu = 0.003, bloque f''c hasta "
                    "β1c, acero elastoplástico con Es = 2×10⁶ kg/cm² y una capa por cada posición de varilla a lo largo del muro "
                    "(«_ARMADO»). Las c salen de las mismas εt que muestrea el motor de CadLink (cada 0.0001 en compresión, 30 tramos "
                    "en la transición y espaciado geométrico después) más la del bloque en todo el peralte; en Grado 42, εty = 0.002 es "
                    "también una de las de la transición y ese punto sale dos veces. FR por punto según εt "
                    "(tabla 3.8.2.2) y el tope PR,máx de la excentricidad mínima de 5.3.2.1 en las dos direcciones. Probable: 1.25fy "
                    "(8.2.4). Las gráficas llevan las demandas de «COMBINACIONES»: en verde las que cumplen y en rojo las que no "
                    "(con su D/C de flexocompresión, que incluye el momento fuera del plano).", len(DIAG_COLS))
    t = TablaEnHoja(lb, h, DIAG_FILA, 2, [c[:5] for c in DIAG_COLS], NPTS)
    Lw, b1, fy = n("Lw"), n("b1"), n("fy")
    for k in range(NPTS):
        f = DIAG_PRIMERA + k
        F = lambda j: ref(f, 2 + j)  # noqa: E731
        t.poner(k, 0, formula=f"{k + 1}")
        if k == 0:
            t.poner(k, 1, formula='"∞"')
            t.poner(k, 2, formula="-0.003")
            fs0 = f"(MIN({fy},0.003*{n('Es')})-{n('fcpp')})"
            fs0p = f"(MIN(1.25*{fy},0.003*{n('Es')})-{n('fcpp')})"
            t.poner(k, 4, formula=f"{n('P0k')}/1000")
            t.poner(k, 5, formula=f"SUMPRODUCT({n('las')}*{fs0}*({n('lx')}-{Lw}/2))/100000")
            t.poner(k, 9, formula=f"({n('fcpp')}*{n('Ag')}+SUMPRODUCT({n('las')}*{fs0p}))/1000")
            t.poner(k, 10, formula=f"SUMPRODUCT({n('las')}*{fs0p}*({n('lx')}-{Lw}/2))/100000")
        elif k == NPTS - 1:
            t.poner(k, 1, formula="0")
            t.poner(k, 2, formula='"∞"')
            t.poner(k, 4, formula=f"{n('PTk')}/1000")
            t.poner(k, 5, formula=f"-{fy}*SUMPRODUCT({n('las')}*({n('lx')}-{Lw}/2))/100000")
            t.poner(k, 9, formula=f"-1.25*{fy}*SUM({n('las')})/1000")
            t.poner(k, 10, formula=f"-1.25*{fy}*SUMPRODUCT({n('las')}*({n('lx')}-{Lw}/2))/100000")
        else:
            m = k            # 1..76
            q = n("q0")
            t.poner(k, 1, formula=f"IF({m}={q},{Lw}/{b1},0.003*{n('dt0')}/(0.003+INDEX({n('et')},{m}-IF({m}>{q},1,0))))")
            c = F(1)
            t.poner(k, 2, formula=f"0.003*({n('dt0')}-{c})/{c}")
            t.poner(k, 4, formula=f"({p_en_el_plano(c)})/1000")
            t.poner(k, 5, formula=f"({m_en_el_plano(c)})/100000")
            t.poner(k, 9, formula=f"({p_en_el_plano(c, factor=1.25)})/1000")
            t.poner(k, 10, formula=f"({m_en_el_plano(c, factor=1.25)})/100000")
        t.poner(k, 3, formula="0.9" if k == NPTS - 1 else fr_de(F(2)))
        t.poner(k, 6, formula=f"{F(3)}*{F(4)}")
        t.poner(k, 7, formula=f"MIN({F(6)},{n('PRmax')})")
        t.poner(k, 8, formula=f"{F(3)}*{F(5)}")
    u = DIAG_PRIMERA + NPTS - 1
    for j, c in enumerate(DIAG_COLS):
        if c[5]:
            lb.nombre(n(c[5]), rango(h.nombre, DIAG_PRIMERA, 2 + j, u, 2 + j))
    h.area_impresion = [(1, 1, u + 1, 2 + len(DIAG_COLS) + 12)]
    h.filas_titulo = (DIAG_FILA, DIAG_FILA)

    # Las gráficas: los diagramas cerrados están en «_ARMADO» (rama positiva y su espejo).
    g = lambda c, f1, f2: rango("_ARMADO", f1, c, f2, c)  # noqa: E731
    f1, f2 = GRAF_PRIMERA, GRAF_PRIMERA + 2 * NPTS - 1
    c0 = GRAF_COL
    a1, a2 = AUX_PRIMERA, AUX_PRIMERA + NCOMB - 1
    xm3 = rango("COMBINACIONES", COMB_PRIMERA, COMB_COL + comb_col("km3"), COMB_PRIMERA + NCOMB - 1, COMB_COL + comb_col("km3"))
    xm2 = rango("COMBINACIONES", COMB_PRIMERA, COMB_COL + comb_col("km2"), COMB_PRIMERA + NCOMB - 1, COMB_COL + comb_col("km2"))
    ycum = rng("_ARMADO", 27 + list(AUXC).index("ycum"), a1, a2)
    yno = rng("_ARMADO", 27 + list(AUXC).index("yno"), a1, a2)
    gx = h.grafica(Grafica("Diagrama de interacción en el plano (P–M3)", (DIAG_FILA, 15, DIAG_FILA + 30, 24),
                           "Mu en el plano (t·m)", "P (t)", formato_x="#,##0", formato_y="#,##0"))
    gx.serie("Nominal Pn–Mn", g(c0, f1, f2), g(c0 + 1, f1, f2), color=COLOR["Nominal Pn–Mn"], ancho=1.25)
    gx.serie("Diseño ϕPn–ϕMn", g(c0 + 2, f1, f2), g(c0 + 3, f1, f2), color=COLOR["Diseño ϕPn–ϕMn"], ancho=2.0)
    gx.serie("Cumple", xm3, ycum, color=COLOR["Cumple"], marcador="circle", tamano=6, linea=False)
    gx.serie("No cumple", xm3, yno, color=COLOR["No cumple"], marcador="circle", tamano=7, linea=False)
    gy = h.grafica(Grafica("Fuera del plano (P–M2)", (DIAG_FILA + 32, 15, DIAG_FILA + 62, 24),
                           "Mu fuera del plano (t·m)", "P (t)", formato_x="#,##0.0", formato_y="#,##0"))
    gy.serie("Nominal Pn–Mn", g(c0 + 4, f1, f2), g(c0 + 5, f1, f2), color=COLOR["Nominal Pn–Mn"], ancho=1.25)
    gy.serie("Diseño ϕPn–ϕMn", g(c0 + 6, f1, f2), g(c0 + 7, f1, f2), color=COLOR["Diseño ϕPn–ϕMn"], ancho=2.0)
    gy.serie("Cumple", xm2, ycum, color=COLOR["Cumple"], marcador="circle", tamano=6, linea=False)
    gy.serie("No cumple", xm2, yno, color=COLOR["No cumple"], marcador="circle", tamano=7, linea=False)
    h.poner(3, 2, "Las demandas van con su Mu en cada plano; su color es el de su D/C de flexocompresión con los dos momentos: una "
            "demanda dentro de la curva en el plano puede no cumplir por su momento fuera del plano.",
            estilo=lb.estilos.xf(8, cursiva=True, color=GRIS_NOTA))
    return t


# ----------------------------------------------------------------------------- _SUPERFICIE

SUPC = dict(zip(["n", "c", "a", "A", "Qx", "Qy", "Pn", "Mnx", "Mny", "et", "FR", "PRs", "PR", "MRx", "MRy", "angs", "ang"],
                [letra(5 + k) for k in range(17)]))     # de E a U
SUP_ET_FILA = 5                 # las εt de los meridianos (columnas A a C)
NIV_FILA = 5                    # las cargas fijas del contorno
NIV_COL = 26                    # Z: j; AA: p; después índice, Mx, My y φ, 19 columnas cada uno


def sup_bloque(k):
    """El renglón del título del meridiano k (θ = 5k°); el encabezado va abajo y los 78 puntos después."""
    return 4 + k * (NPTS + 3)


def sup_rango(k, col):
    """El rango de una columna de los 78 puntos del meridiano k («_SUPERFICIE!$Q$6:$Q$83»)."""
    f = sup_bloque(k) + 2
    c = SUPC[col]
    return f"_SUPERFICIE!${c}${f}:${c}${f + NPTS - 1}"


def niv_col(tabla, k):
    """La columna de la tabla de contornos («idx», «Mx», «My» o «phi») del meridiano k."""
    base = {"idx": 0, "Mx": 1, "My": 2, "phi": 3}[tabla]
    return NIV_COL + 2 + base * NMER + k


def hoja_superficie(lb, h):
    s_t, s_e, s_v, s_x = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb), estilo_aux(lb, "texto")
    h.poner(1, 1, "Superficie de interacción de diseño en el primer cuadrante: 19 meridianos (θ = 0° a 90° cada 5°) de 78 puntos, "
                  "el tope PR,máx y los contornos Mx–My a 41 cargas (auxiliar de «MURO»; no se imprime)", estilo=s_t)
    for c in range(1, NIV_COL + 2 + 4 * NMER + 2):
        h.ancho(c, 10)

    # ---- las εt que muestrea el motor (SuperficieDeInteraccion.MuestrasDeEt) y ordenadas
    h.poner(3, 1, "εt DE LOS MERIDIANOS", estilo=s_t)
    for j, e in enumerate(("k", "εt (orden del motor)", "εt ordenadas")):
        h.poner(4, 1 + j, e, estilo=s_e)
    ety = n("ety")
    lim = f"({ety}+0.003)"
    muestras = [f"-0.0001*{i}" for i in range(1, 30)] + [f"{lim}*{i}/30" for i in range(31)] + [ety] + \
               [f"{lim}*({0.05}/{lim})^({i}/12)" for i in range(1, 13)] + ["0.1", "0.3"]
    assert len(muestras) == 75
    for k, m in enumerate(muestras):
        f = SUP_ET_FILA + k
        h.poner(f, 1, k + 1, estilo=s_v)
        h.poner(f, 2, formula=m, estilo=s_v)
        h.poner(f, 3, formula=f"SMALL($B${SUP_ET_FILA}:$B${SUP_ET_FILA + 74},A{f})", estilo=s_v)
    lb.nombre(n("et"), f"_SUPERFICIE!$C${SUP_ET_FILA}:$C${SUP_ET_FILA + 74}")

    Lw, t_, b1, fcpp, fy = n("Lw"), n("t"), n("b1"), n("fcpp"), n("fy")
    bx, by, ba = varillas("bx"), varillas("by"), varillas("ba")
    for k in range(NMER):
        ft = sup_bloque(k)
        th = 5 * k
        h.poner(ft, 5, f"MERIDIANO {k}: θ = {th}°", estilo=s_t)
        h.poner(ft, 7, formula=f"COS(RADIANS({th}))" if 0 < k else "1", estilo=s_v)            # G: cos
        h.poner(ft, 8, formula=f"SIN(RADIANS({th}))" if 0 < k else "0", estilo=s_v)            # H: sin
        cs, sn = f"$G${ft}", f"$H${ft}"
        h.poner(ft, 9, formula=f"{Lw}*{cs}+{t_}*{sn}", estilo=s_v)                             # I: máx = peralte
        h.poner(ft, 10, formula=f"$I${ft}-SUMPRODUCT(MIN({bx}*{cs}+{by}*{sn}+({ba}=0)*1000000000))", estilo=s_v)  # J: dt
        h.poner(ft, 11, formula=f"$I${ft}/{b1}", estilo=s_v)                                   # K: c del peralte
        h.poner(ft, 12, formula=f"0.003*($J${ft}*{b1}/$I${ft}-1)", estilo=s_v)                 # L: εt con c = peralte/β1
        h.poner(ft, 13, formula=f'1+COUNTIF({n("et")},"<"&$L${ft})', estilo=s_v)               # M: su lugar
        for j, col in enumerate(SUPC):
            h.poner(ft + 1, 5 + j, {"n": "Punto", "c": "c", "a": "a", "A": "Área del bloque", "Qx": "Qx del bloque", "Qy": "Qy del bloque",
                                    "Pn": "Pn (t)", "Mnx": "Mnx (t·m)", "Mny": "Mny (t·m)", "et": "εt", "FR": "FR", "PRs": "FR·Pn (t)",
                                    "PR": "PR (t)", "MRx": "MRx (t·m)", "MRy": "MRy (t·m)", "angs": "Ángulo sin tope", "ang": "Ángulo"}[col],
                     estilo=s_e)
        mx, dt, cper, q = f"$I${ft}", f"$J${ft}", f"$K${ft}", f"$M${ft}"
        for p in range(NPTS):
            f = ft + 2 + p
            C = lambda col: f"{SUPC[col]}{f}"  # noqa: E731
            put = lambda col, fml: h.poner(f, 5 + list(SUPC).index(col), formula=fml, estilo=s_v)  # noqa: E731
            h.poner(f, 5, p + 1, estilo=s_v)
            if k == 0:
                # El meridiano θ = 0 es el diagrama en el plano de «DIAGRAMA» (con las capas).
                fd = DIAG_PRIMERA + p
                put("c", f"DIAGRAMA!$C${fd}")
                put("Pn", f"DIAGRAMA!$F${fd}")
                put("Mnx", "0")
                put("Mny", f"DIAGRAMA!$G${fd}")
                put("et", f"DIAGRAMA!$D${fd}")
                put("FR", f"DIAGRAMA!$E${fd}")
                put("PRs", f"DIAGRAMA!$H${fd}")
                put("PR", f"DIAGRAMA!$I${fd}")
                put("MRx", "0")
                put("MRy", f"DIAGRAMA!$J${fd}")
            else:
                if p == 0:
                    fs0 = f"(MIN({fy},0.003*{n('Es')})-{fcpp})"
                    h.poner(f, 6, formula='"∞"', estilo=s_v)
                    put("Pn", f"{n('P0k')}/1000")
                    put("Mnx", f"SUMPRODUCT({ba}*{fs0}*({by}-{t_}/2))/100000")
                    put("Mny", f"SUMPRODUCT({ba}*{fs0}*({bx}-{Lw}/2))/100000")
                    put("et", "-0.003")
                elif p == NPTS - 1:
                    put("c", "0")
                    put("Pn", f"{n('PTk')}/1000")
                    put("Mnx", f"-{fy}*SUMPRODUCT({ba}*({by}-{t_}/2))/100000")
                    put("Mny", f"-{fy}*SUMPRODUCT({ba}*({bx}-{Lw}/2))/100000")
                    h.poner(f, 5 + list(SUPC).index("et"), formula='"∞"', estilo=s_v)
                else:
                    c = C("c")
                    put("c", f"IF({p}={q},{cper},0.003*{dt}/(0.003+INDEX({n('et')},{p}-IF({p}>{q},1,0))))")
                    put("a", f"MIN({b1}*{c},{mx})")
                    a = C("a")
                    if k == NMER - 1:
                        put("A", f"{a}*{Lw}")
                        put("Qx", f"{C('A')}*{Lw}/2")
                        put("Qy", f"{C('A')}*({t_}-{a}/2)")
                    else:
                        T = lambda z: f"MAX({z},0)^2/(2*{cs}*{sn})"  # noqa: E731
                        z11, z01, z10, z00 = a, f"({a}-{Lw}*{cs})", f"({a}-{t_}*{sn})", f"({a}-{mx})"
                        put("A", f"{T(z11)}-{T(z01)}-{T(z10)}+{T(z00)}")
                        put("Qx", f"{T(z11)}*({Lw}-{z11}/(3*{cs}))-{T(z01)}*(0-{z01}/(3*{cs}))-{T(z10)}*({Lw}-{z10}/(3*{cs}))"
                                  f"+{T(z00)}*(0-{z00}/(3*{cs}))")
                        put("Qy", f"{T(z11)}*({t_}-{z11}/(3*{sn}))-{T(z01)}*({t_}-{z01}/(3*{sn}))-{T(z10)}*(0-{z10}/(3*{sn}))"
                                  f"+{T(z00)}*(0-{z00}/(3*{sn}))")
                    d = f"({mx}-({bx}*{cs}+{by}*{sn}))"
                    fs = fs_capas(c, d, fy, a)
                    put("Pn", f"({fcpp}*{C('A')}+SUMPRODUCT({ba}*{fs}))/1000")
                    put("Mnx", f"({fcpp}*({C('Qy')}-{C('A')}*{t_}/2)+SUMPRODUCT({ba}*{fs}*({by}-{t_}/2)))/100000")
                    put("Mny", f"({fcpp}*({C('Qx')}-{C('A')}*{Lw}/2)+SUMPRODUCT({ba}*{fs}*({bx}-{Lw}/2)))/100000")
                    put("et", f"0.003*({dt}-{c})/{c}")
                put("FR", "0.9" if p == NPTS - 1 else fr_de(C("et")))
                put("PRs", f"{C('FR')}*{C('Pn')}")
                put("PR", f"MIN({C('PRs')},{n('PRmax')})")
                put("MRx", f"{C('FR')}*{C('Mnx')}")
                put("MRy", f"{C('FR')}*{C('Mny')}")
            if k in (0, NMER - 1):
                mcol = "MRy" if k == 0 else "MRx"
                put("angs", f"IFERROR(ATAN2({C(mcol)},{C('PRs')}),0)")
                put("ang", f"IFERROR(ATAN2({C(mcol)},{C('PR')}),0)")

    # ---- el tope de compresión (SuperficieDeInteraccion.PRMaxima): la menor resistencia de diseño
    # sin tope con la excentricidad mínima de 5.3.2.1 en el plano (ex, meridiano 0) y fuera de él
    # (ey, meridiano 90°): el rayo de (e, 1) contra el diagrama sin tope.
    c0 = 23
    h.poner(3, c0, "TOPE DE COMPRESIÓN, 5.3.2.1", estilo=s_t)
    filas = []

    def escalar(nombre, texto, fml):
        f = 4 + len(filas)
        h.poner(f, c0, texto, estilo=s_x)
        h.poner(f, c0 + 1, formula=fml, estilo=s_v)
        lb.nombre(n(nombre), rango(h.nombre, f, c0 + 1))
        filas.append(nombre)

    escalar("P0k", "P0 = f''c·Ag + Σ As(fs − f''c) (kg)", f"{fcpp}*{n('Ag')}+SUMPRODUCT({n('las')}*(MIN({fy},0.003*{n('Es')})-{fcpp}))")
    escalar("PTk", "Tensión pura, −fy·Ast (kg)", f"-{fy}*SUM({n('las')})")
    escalar("ex", "ex = máx(0.05Lw, 2 cm)", f"MAX(0.05*{Lw},2)")
    escalar("ey", "ey = máx(0.05t, 2 cm)", f"MAX(0.05*{t_},2)")
    for nombre, k, e, mcol in (("PRex", 0, n("ex"), "MRy"), ("PRey", NMER - 1, n("ey"), "MRx")):
        escalar("j" + nombre, f"Tramo del rayo (meridiano {5 * k}°)", f"MATCH(ATAN2({e}/100,1),{sup_rango(k, 'angs')},-1)")
        j = n("j" + nombre)
        M_, P_ = sup_rango(k, mcol), sup_rango(k, "PRs")
        escalar(nombre, f"PR con la excentricidad mínima (t)", radial_lambda(M_, P_, j, f"{e}/100", "1"))
    escalar("PRmax", "PR,máx = el menor (t)", f"MIN({n('PRex')},{n('PRey')})")
    escalar("PRT", "PR de tensión pura = 0.9(−fy·Ast) (t)", f"0.9*{n('PTk')}/1000")

    # ---- los contornos Mx–My a 41 cargas: el tope y 40 repartidas hasta la tensión pura. En cada
    # meridiano, el cruce con esa carga (SuperficieDeInteraccion.ContornoDe) y su ángulo medido
    # desde el eje My.
    h.poner(3, NIV_COL, "CONTORNOS A CARGAS FIJAS: índice del tramo, Mx, My (t·m) y ángulo φ desde el eje My", estilo=s_t)
    h.poner(4, NIV_COL, "j", estilo=s_e)
    h.poner(4, NIV_COL + 1, "P (t)", estilo=s_e)
    for k in range(NMER):
        for tabla in ("idx", "Mx", "My", "phi"):
            h.poner(4, niv_col(tabla, k), f"{tabla} θ={5 * k}°", estilo=s_e)
    for j in range(NNIV):
        f = NIV_FILA + j
        h.poner(f, NIV_COL, j, estilo=s_v)
        p = f"${letra(NIV_COL + 1)}{f}"
        h.poner(f, NIV_COL + 1, formula=(f"{n('PRmax')}" if j == 0 else
                                         f"{n('PRmax')}-({n('PRmax')}-{n('PRT')})*({j}-0.5)/{NNIV - 1}"), estilo=s_v)
        for k in range(NMER):
            ic = f"{letra(niv_col('idx', k))}{f}"
            h.poner(f, niv_col("idx", k), formula=f"MIN(MATCH({p},{sup_rango(k, 'PR')},-1),{NPTS - 1})", estilo=s_v)
            for tabla, col in (("Mx", "MRx"), ("My", "MRy")):
                h.poner(f, niv_col(tabla, k), formula=interp_sup(k, col, p, ic), estilo=s_v)
            mxc, myc = f"{letra(niv_col('Mx', k))}{f}", f"{letra(niv_col('My', k))}{f}"
            h.poner(f, niv_col("phi", k), formula=f"IF(AND({mxc}=0,{myc}=0),0,ATAN2({myc},{mxc}))", estilo=s_v)


def interp_sup(k, col, p, i):
    """El valor de la columna col del meridiano k a la carga p, con i el índice del tramo (PR[i] ≥ p > PR[i+1])."""
    PR, V = sup_rango(k, "PR"), sup_rango(k, col)
    return (f"INDEX({V},{i})+IF(INDEX({PR},{i}+1)=INDEX({PR},{i}),0,({p}-INDEX({PR},{i}))/(INDEX({PR},{i}+1)-INDEX({PR},{i})))"
            f"*(INDEX({V},{i}+1)-INDEX({V},{i}))")


def radial_lambda(M_, P_, j, m, pu):
    """
    λ del rayo λ·(m, pu) que toca la poligonal (M_, P_) en su tramo j → j + 1: λ = (A × B)/(D × (B − A)),
    con × el producto cruz en el plano (M, P). La relación D/C es 1/λ.
    """
    aM, aP = f"INDEX({M_},{j})", f"INDEX({P_},{j})"
    bM, bP = f"INDEX({M_},{j}+1)", f"INDEX({P_},{j}+1)"
    return f"({aM}*{bP}-{aP}*{bM})/({m}*({bP}-{aP})-{pu}*({bM}-{aM}))"


# ----------------------------------------------------------------------------- _BIAXIAL

BIAX_ALTO = NNIV + NBIS + 10            # renglones por combinación
BIAX_PRIMERA = 4


def biax_bloque(i):
    return BIAX_PRIMERA + i * BIAX_ALTO


BIAX_DCP = [f"$K${biax_bloque(i) + 1}" for i in range(NCOMB)]      # D/C en el plano (exacta sobre el meridiano 0)
BIAX_DC = [f"$M${biax_bloque(i) + 1}" for i in range(NCOMB)]       # D/C de flexocompresión de la combinación


def contorno_en(h, f, c0, p, s_v, ):
    """En el renglón f, desde la columna c0: índice, Mx, My y φ de los 19 meridianos a la carga p (celda)."""
    for k in range(NMER):
        ic = f"{letra(c0 + k)}{f}"
        h.poner(f, c0 + k, formula=f"MIN(IFERROR(MATCH({p},{sup_rango(k, 'PR')},-1),1),{NPTS - 1})", estilo=s_v)
        h.poner(f, c0 + NMER + k, formula=interp_sup(k, "MRx", p, ic), estilo=s_v)
        h.poner(f, c0 + 2 * NMER + k, formula=interp_sup(k, "MRy", p, ic), estilo=s_v)
        mxc, myc = f"{letra(c0 + NMER + k)}{f}", f"{letra(c0 + 2 * NMER + k)}{f}"
        h.poner(f, c0 + 3 * NMER + k, formula=f"IF(AND({mxc}=0,{myc}=0),0,ATAN2({myc},{mxc}))", estilo=s_v)


def cap_en_arista(mx_row, my_row, k, dx, dy):
    """
    El radio del contorno en la dirección d = (dx, dy) sobre la arista de los meridianos k y k + 1
    (SuperficieDeInteraccion.Capacidad): t = (a × b)/(d × (b − a)).
    """
    ax, ay = f"INDEX({mx_row},{k})", f"INDEX({my_row},{k})"
    bx, by = f"INDEX({mx_row},{k}+1)", f"INDEX({my_row},{k}+1)"
    return f"IFERROR(({ax}*{by}-{ay}*{bx})/({dx}*({by}-{ay})-{dy}*({bx}-{ax})),{ay})"


def hoja_biaxial(lb, h):
    s_t, s_e, s_v, s_x = estilo_aux(lb, "titulo"), estilo_aux(lb, "enc"), estilo_aux(lb), estilo_aux(lb, "texto")
    h.poner(1, 1, "Relación demanda/capacidad radial de cada combinación (5.3 y 5.4.1.1): el rayo del origen a (Pu, Mux, Muy) contra la "
                  "superficie de diseño. Contorno a 41 cargas para encontrar el tramo y cinco bisecciones con el contorno exacto (auxiliar; "
                  "no se imprime)", estilo=s_t)
    for c in range(1, 90):
        h.ancho(c, 10)
    PRmax, PRT = n("PRmax"), n("PRT")
    for i in range(NCOMB):
        b = biax_bloque(i)
        com = lambda nombre: f"COMBINACIONES!{comb_ref(comb_col(nombre), i)}"  # noqa: E731
        h.poner(b, 1, f"Combinación {i + 1}", estilo=s_t)
        etiquetas = ("Pu (t)", "|Mu fuera| (t·m)", "|Mu en el plano| (t·m)", "|Mu| (t·m)", "dx", "dy", "φ demanda", "α del rayo",
                     "Tramo s", "D/C en el plano", "D/C con los dos", "D/C")
        for j, e in enumerate(etiquetas):
            h.poner(b, 2 + j, e, estilo=s_e)
        f = b + 1
        V = lambda col: f"${col}${f}"  # noqa: E731
        pu, m2, m3, m, dx, dy, phid, alfa, s_, dcp, dcb = (V(x) for x in "BCDEFGHIJKL")
        h.poner(f, 2, formula=f"N({com('kp')})", estilo=s_v)
        h.poner(f, 3, formula=f"ABS(N({com('km2')}))", estilo=s_v)
        h.poner(f, 4, formula=f"ABS(N({com('km3')}))", estilo=s_v)
        h.poner(f, 5, formula=f"SQRT({m2}^2+{m3}^2)", estilo=s_v)
        h.poner(f, 6, formula=f"IF({m}>0,{m2}/{m},0)", estilo=s_v)
        h.poner(f, 7, formula=f"IF({m}>0,{m3}/{m},1)", estilo=s_v)
        h.poner(f, 8, formula=f"IF({m}>0,ATAN2({m3},{m2}),0)", estilo=s_v)
        h.poner(f, 9, formula=f"IF({m}>0,ATAN2({m},{pu}),0)", estilo=s_v)
        fp1, fp2 = b + 3, b + 3 + NNIV + 1           # la poligonal: el tope, las 41 cargas y la tensión pura
        Pp, Cp, Gp = (f"${c}${fp1}:${c}${fp2}" for c in "CEF")
        h.poner(f, 10, formula=f"IF({m}>0,MATCH({alfa},{Gp},-1),0)", estilo=s_v)
        # En el plano: el rayo (|Mu|, Pu) contra el diagrama de diseño del meridiano 0 (exacto).
        jp = f"MATCH(ATAN2({m3},{pu}),{sup_rango(0, 'ang')},-1)"
        axial = f"IF({pu}>0,{pu}/{PRmax},IF({pu}<0,{pu}/{PRT},0))"
        h.poner(f, 11, formula=(f"IF({m3}=0,{axial},IFERROR(1/({radial_lambda(sup_rango(0, 'MRy'), sup_rango(0, 'PR'), jp, m3, pu)}),9.999))"),
                 estilo=s_v)
        # Con los dos momentos: el tope plano o la bisección.
        fb = b + 4 + NNIV + 2                         # primer paso de bisección
        ffin = fb + NBIS
        lam = (f"(${'C'}${ffin}*${'D'}${ffin}-${'B'}${ffin}*${'E'}${ffin})/({m}*(${'D'}${ffin}-${'B'}${ffin})-{pu}*(${'E'}${ffin}-${'C'}${ffin}))")
        h.poner(f, 12, formula=f"IF({m}=0,{axial},IF({s_}=1,{pu}/{PRmax},IFERROR(1/({lam}),9.999)))", estilo=s_v)
        h.poner(f, 13, formula=f"IF({m2}=0,{dcp},{dcb})", estilo=s_v)

        # La poligonal en el plano (Cap, P) de la dirección de la demanda.
        for j, e in enumerate(("Punto", "P (t)", "Arista k", "Capacidad en la dirección (t·m)", "γ")):
            h.poner(b + 2, 2 + j, e, estilo=s_e)
        for q in range(NNIV + 2):
            fq = fp1 + q
            if q == 0:
                h.poner(fq, 2, "tope", estilo=s_x)
                h.poner(fq, 3, formula=PRmax, estilo=s_v)
                h.poner(fq, 5, formula="0", estilo=s_v)
            elif q == NNIV + 1:
                h.poner(fq, 2, "tensión", estilo=s_x)
                h.poner(fq, 3, formula=PRT, estilo=s_v)
                h.poner(fq, 5, formula="0", estilo=s_v)
            else:
                j = q - 1
                fn = NIV_FILA + j
                h.poner(fq, 2, j, estilo=s_v)
                h.poner(fq, 3, formula=f"_SUPERFICIE!${letra(NIV_COL + 1)}${fn}", estilo=s_v)
                phi_row = f"_SUPERFICIE!${letra(niv_col('phi', 0))}${fn}:${letra(niv_col('phi', NMER - 1))}${fn}"
                mx_row = f"_SUPERFICIE!${letra(niv_col('Mx', 0))}${fn}:${letra(niv_col('Mx', NMER - 1))}${fn}"
                my_row = f"_SUPERFICIE!${letra(niv_col('My', 0))}${fn}:${letra(niv_col('My', NMER - 1))}${fn}"
                h.poner(fq, 4, formula=f"MIN(MATCH({phid},{phi_row},1),{NMER - 1})", estilo=s_v)
                h.poner(fq, 5, formula=cap_en_arista(mx_row, my_row, f"$D{fq}", dx, dy), estilo=s_v)
            h.poner(fq, 6, formula=f"IFERROR(ATAN2($E{fq},$C{fq}),0)", estilo=s_v)

        # La bisección: el tramo [A, B] de la poligonal que corta el rayo y, en cada paso, el contorno
        # exacto a la carga de en medio (los 19 meridianos), su capacidad en la dirección y de qué lado
        # del rayo queda: D × Q = m·P − Pu·Cap.
        for j, e in enumerate(("P de A (t)", "Cap de A", "P de B (t)", "Cap de B", "P de en medio")):
            h.poner(fb - 1, 2 + j, e, estilo=s_e)
        h.poner(fb - 1, 7, "índice, Mx, My y φ de los 19 meridianos a esa P →", estilo=s_x)
        c_cont = 7
        c_k = c_cont + 4 * NMER
        for j, e in enumerate(("Arista k", "Cap (t·m)", "Lado del punto", "Lado de A")):
            h.poner(fb - 1, c_k + j, e, estilo=s_e)
        for st in range(NBIS + 1):
            fr = fb + st
            if st == 0:
                h.poner(fr, 2, formula=f"INDEX({Pp},MAX(1,{s_}))", estilo=s_v)
                h.poner(fr, 3, formula=f"INDEX({Cp},MAX(1,{s_}))", estilo=s_v)
                h.poner(fr, 4, formula=f"INDEX({Pp},MAX(1,{s_})+1)", estilo=s_v)
                h.poner(fr, 5, formula=f"INDEX({Cp},MAX(1,{s_})+1)", estilo=s_v)
            else:
                g = fr - 1
                mismo = f"SIGN(${letra(c_k + 2)}{g})=SIGN(${letra(c_k + 3)}{g})"
                h.poner(fr, 2, formula=f"IF({mismo},$F{g},$B{g})", estilo=s_v)
                h.poner(fr, 3, formula=f"IF({mismo},${letra(c_k + 1)}{g},$C{g})", estilo=s_v)
                h.poner(fr, 4, formula=f"IF({mismo},$D{g},$F{g})", estilo=s_v)
                h.poner(fr, 5, formula=f"IF({mismo},$E{g},${letra(c_k + 1)}{g})", estilo=s_v)
            if st == NBIS:
                h.poner(fr, 6, "λ final", estilo=s_x)
                continue
            h.poner(fr, 6, formula=f"($B{fr}+$D{fr})/2", estilo=s_v)
            contorno_en(h, fr, c_cont, f"$F{fr}", s_v)
            phi_row = f"${letra(c_cont + 3 * NMER)}{fr}:${letra(c_cont + 4 * NMER - 1)}{fr}"
            mx_row = f"${letra(c_cont + NMER)}{fr}:${letra(c_cont + 2 * NMER - 1)}{fr}"
            my_row = f"${letra(c_cont + 2 * NMER)}{fr}:${letra(c_cont + 3 * NMER - 1)}{fr}"
            h.poner(fr, c_k, formula=f"MIN(MATCH({phid},{phi_row},1),{NMER - 1})", estilo=s_v)
            h.poner(fr, c_k + 1, formula=cap_en_arista(mx_row, my_row, f"${letra(c_k)}{fr}", dx, dy), estilo=s_v)
            h.poner(fr, c_k + 2, formula=f"{m}*$F{fr}-{pu}*${letra(c_k + 1)}{fr}", estilo=s_v)
            h.poner(fr, c_k + 3, formula=f"{m}*$B{fr}-{pu}*$C{fr}", estilo=s_v)


# ----------------------------------------------------------------------------- MURO: las revisiones

def tol_min(lim):
    """«{C} ≥ límite» con la holgura de Revision.Minimo del motor (1e-6 relativa)."""
    return f"{{C}}>={lim}-0.000001*MAX(1,ABS({lim}))"


def tol_max(lim):
    return f"{{C}}<={lim}+0.000001*MAX(1,ABS({lim}))"


def max_si(valores, filtro):
    """El mayor de los valores donde el filtro (arreglo de 1 y 0) es 1, sin MAXIFS (que Excel 2016 no tiene)."""
    return f"SUMPRODUCT(MAX({valores}*({filtro})-(1-({filtro}))*1E+15))"


def min_si(valores, filtro):
    """El menor de los valores donde el filtro es 1, sin MINIFS."""
    return f"SUMPRODUCT(MIN({valores}*({filtro})+(1-({filtro}))*1E+15))"


def oct_(v):
    """El número de la varilla («#4» → 4)."""
    return f'VALUE(SUBSTITUTE({n(v)},"#",""))'


def muro_revisiones(h):
    sin_comb = f'(COUNTIF({n("kn")},"?*")=0)'

    # ------------------------------------------------------------------ 6. geometría
    h.apartado("6. REVISIONES DE GEOMETRÍA")
    h.resultado("Mayor carga axial de las combinaciones, Pu,máx =", f'IF(SUM({n("xval")})=0,0,{max_si(n("xP"), n("xval"))})/1000', "t", "0.00", "pumax")
    h.resultado("0.3·Ag·f'c =", f'0.3*{n("Ag")}*{n("fc")}/1000', "t", "0.00", "p03", "8.7.3.1.1 y tabla 6.5.3.1")
    h.revision_si("Revisión: muros de ductilidad media o alta con más de dos niveles", n("niv"), "{C}>2", None, "0",
                  "7.5.2.2 y 8.7.1.4", na=f"OR({n('dn')}=1,{n('niv')}<=0)")
    h.revision("Revisión: fy de diseño ≤ 7 000 kg/cm²", f'{n("fy")}/7000', "Tabla 2.4.2.2.4.a")
    hcm = f'{n("H")}*100'
    tmin = (f'IF({n("dn")}=3,MAX(25,IF({si("pandeo")},0,0.06*{hcm})),IF({n("dn")}=2,MAX(18,IF({si("pandeo")},0,0.06*{hcm})),'
            f'IF(AND({n("niv")}>=1,{n("niv")}<=2,{hcm}<=300.000000001),10,IF({si("carga")},MAX(14,0.06*{hcm}),MAX(10,0.04*{hcm})))))')
    h.resultado("Espesor mínimo, tmín =", tmin, "cm", "0.00", "tmin",
                "Alta: 25 cm y 0.06H; media: 18 cm y 0.06H; baja: tabla 6.5.3.2 (10 cm en dos niveles de 3 m o menos, 6.5.3.2.1)")
    h.revision("Revisión: espesor del muro, t ≥ tmín", f'{n("tmin")}/{n("t")}', "Tabla 6.5.3.2, 7.5.2.1 y 8.7.3.1.1.c y d")
    h.resultado("Relación L/t máxima =", f'IF({n("pumax")}>={n("p03")},40,70)', None, "0", "ltmax", "Tabla 6.5.3.1 y 8.7.3.1.1.b: 40 si Pu ≥ 0.3Ag·f\'c")
    h.revision("Revisión: L/t ≤ máximo", f'({n("Lw")}/{n("t")})/{n("ltmax")}', "Tabla 6.5.3.1 y 8.7.3.1.1.b")
    h.revision_si("Revisión: f'c del piso ≥ 0.8f'c con Pu > 0.2Ag·f'c", n("fcpiso"), tol_min(f'0.8*{n("fc")}'), "kg/cm²", "#,##0",
                  "6.5.2.3.2", na=f'OR({n("pumax")}<=0.2*{n("Ag")}*{n("fc")}/1000,{n("fcpiso")}<=0)')
    h.revision_si("Revisión: datos de la sección dentro de lo que resuelve la hoja",
                  f'IF(AND({n("ncap")}<={NL},OR({n("bon")}=0,AND({n("nx")}>=2,{n("nx")}<={NX_MAX},{n("ny")}>=2,{n("ny")}<={NY_MAX},'
                  f'2*{n("Lb")}<={n("Lw")},{n("ke")}<=9,{n("gc")}<=8,{n("gl")}<=8)),{n("capas")}>=1,{n("capas")}<=2),"SI","NO")',
                  '{C}="SI"', None, "@", f"Hasta {NL} posiciones de varilla; bordes de 2 a {NX_MAX} columnas y 2 a {NY_MAX} filas, 2Lb ≤ Lw")

    # ------------------------------------------------------------------ 7. flexocompresión
    h.apartado("7. FLEXOCOMPRESIÓN (5.3 CON LAS HIPÓTESIS DE 3.6)")
    h.resultado("Profundidad del acero extremo en el plano, dt =", f'{n("Lw")}-INDEX({n("lx")},1)', "cm", "0.000", "dt0",
                "Desde la fibra más comprimida hasta la capa más alejada")
    h.resultado("Lugar de c = Lw/β1 entre los 76 puntos del meridiano =", f'1+COUNTIF({n("et")},"<"&0.003*({n("dt0")}*{n("b1")}/{n("Lw")}-1))',
                None, "0", "q0", "El bloque llega a todo el peralte (SuperficieDeInteraccion)")
    h.resultado("Resistencia nominal a compresión pura, P0 =", f'{n("P0k")}/1000', "t", "0.00", "P0",
                "f''c(Ag − Ast) + fs·Ast con fs = el menor de fy y 0.003Es (3.6.1)")
    h.resultado("PR0 = 0.65·P0 =", f'0.65*{n("P0")}', "t", "0.00", "PR0", "Tabla 3.8.2.2: controlada por compresión")
    h.resultado("Excentricidad mínima en el plano, ex =", n("ex"), "cm", "0.00", None, "5.3.2.1: el mayor de 0.05Lw y 2 cm")
    h.resultado("Excentricidad mínima fuera del plano, ey =", n("ey"), "cm", "0.00", None, "5.3.2.1: el mayor de 0.05t y 2 cm")
    h.resultado("PR con la excentricidad mínima en el plano =", n("PRex"), "t", "0.00", None, "Meridiano θ = 0° sin tope")
    h.resultado("PR con la excentricidad mínima fuera del plano =", n("PRey"), "t", "0.00", None, "Meridiano θ = 90° sin tope")
    h.resultado("Tope de compresión de diseño, PR,máx =", n("PRmax"), "t", "0.00", None,
                "El menor de los dos: arriba, la superficie se corta en PR,máx (SuperficieDeInteraccion.PRMaxima)", destacado=True)
    h.resultado("Resistencia de diseño a tensión pura, 0.9(−fy·Ast) =", n("PRT"), "t", "0.00", None, "Tabla 3.8.2.2")
    h.resultado("Mayor D/C de flexocompresión =", f'IF({sin_comb},0,MAX({n("kdc")}))', None, "0.000", "dcmax", destacado=True)
    h.resultado("Combinación que gobierna =", f'IF({sin_comb},"—",INDEX({n("kn")},MATCH({n("dcmax")},{n("kdc")},0)))', texto=True, nombre="dccomb")
    h.resultado("Su carga axial, Pu =", f'IF({sin_comb},0,INDEX({n("kp")},MATCH({n("dcmax")},{n("kdc")},0)))', "t", "0.00", "dcpu")
    h.revision("Revisión: flexocompresión, D/C radial ≤ 1", n("dcmax"),
               "5.3, 6.5.5.1.1 y 8.7.6.1: el rayo (Pu, Mux, Muy) contra la superficie de diseño; detalle en COMBINACIONES y DIAGRAMA")

    # ------------------------------------------------------------------ 8. cortante en el plano
    h.apartado("8. CORTANTE EN EL PLANO (6.5.5.3, 7.5, 8.7.4, 8.7.5 Y 3.8.2.8.1)")
    hl = n("HmLm")
    h.resultado("αc con Hm/Lm (sin tensión neta) =", f'IF({hl}<=1.5,0.8,IF({hl}>=2,0.53,0.8-0.27*({hl}-1.5)/0.5))', None, "0.000", "ac0",
                "Ecs. 6.5.5.3.3 y 8.7.5.1: 0.80 hasta 1.5, 0.53 desde 2.0; con tensión, 0.53(1 + Pu/35Ag) (ec. 6.5.5.3.4)")
    h.resultado("fyt para el cortante =", f'MIN({n("fy")},IF({n("dn")}=3,7000,4200))', "kg/cm²", "#,##0", "fyt", "Tabla 2.4.2.2.4.a")
    h.resultado("√f'c del cortante =", f'IF({n("dn")}=3,{n("rfc")},{n("rfcv")})', "kg/cm²", "0.000", "rv")
    h.resultado("Contribución del concreto sin tensión, αc√f'c·Acv =", f'{n("ac0")}*{n("rv")}*{n("Acv")}/1000', "t", "0.00", "Vc0")
    h.resultado("Contribución de la malla horizontal, ρt·fyt·Acv =", f'{n("rt")}*{n("fyt")}*{n("Acv")}/1000', "t", "0.00", "Vs")
    h.resultado("Tope de Vn en alta, 2.12√f'c·Acv =", f'2.12*{n("rfc")}*{n("Acv")}/1000', "t", "0.00", "VnMax",
                "8.7.5.4: los segmentos que resisten en común la fuerza lateral")
    hs = n("HmscLm")
    h.resultado("Ωv de la tabla 8.7.4.3.3 =", f'IF({hs}<=1,1,IF({hs}>=2,1.5,1+0.5*({hs}-1)))', None, "0.000", "OmT",
                "Con Hmsc/Lm: 1.0 hasta 1.0 y 1.5 desde 2.0")
    h.resultado("ωv de la tabla 8.7.4.3.3 =", f'IF({hs}>=2,0.8+0.13*{n("Hnu")}^(1/3),1)', None, "0.000", "wv", "0.8 + 0.13·Hn^(1/3) con Hn en m si Hmsc/Lm ≥ 2")
    h.resultado("¿Ωv con Mpr/Mu? (1 sí) =", f'IF(AND({n("dn")}=3,{si("ompr")},COUNT({n("xOm")})>0),1,0)', None, "0", "conmpr", "8.7.4.3.3")
    h.resultado("Ωv que se usa =", f'IF({n("conmpr")}=1,MAX({n("xOm")}),{n("OmT")})', None, "0.000", "OmV",
                "Con Mpr/Mu, el mayor para la regla de 8.7.5.6 y el de cada combinación para su Ve")
    h.resultado("Factor de amplificación, Ωv·ωv ≤ 2.0 =", f'IF({n("dn")}=3,MIN({n("OmV")}*{n("wv")},2),1)', None, "0.000", "fac",
                "8.7.4.3.2 y 8.7.4.3.4: Ve = (Vu − Vush) + Ωv·ωv·Vush, solo en alta; en baja y media Ve = Vu (6.5.4.3.1)", destacado=True)
    s6 = f'{n("xsis")}*({n("xM3")}<>0)'
    h.resultado("Combinaciones con sismo y Mu ≠ 0, Pu menor =", f'IF(SUMPRODUCT({s6})=0,0,{min_si(n("xP"), s6)})/1000', "t", "0.00", "pmin6")
    h.resultado("Combinaciones con sismo y Mu ≠ 0, Pu mayor =", f'IF(SUMPRODUCT({s6})=0,0,{max_si(n("xP"), s6)})/1000', "t", "0.00", "pmax6")
    mn = lambda p: f"IFERROR({interp_diag(p, 'dPn', 'dMn')},0)"  # noqa: E731
    h.resultado("Mayor Mn en ese intervalo de Pu =",
                f'IF(SUMPRODUCT({s6})=0,0,MAX({mn(n("pmin6"))},{mn(n("pmax6"))},'
                f'SUMPRODUCT(MAX({n("dMn")}*({n("dPn")}>={n("pmin6")})*({n("dPn")}<={n("pmax6")})))))', "t·m", "0.00", "Mnmax",
                "La resistencia nominal a flexión con la carga axial que da el mayor momento")
    h.resultado("FR de cortante =", f'IF(AND({n("dn")}=3,{n("OmV")}<1.5-0.000000001,SUM({n("xfr6")})>0),0.6,0.75)', None, "0.00", "FRv",
                "Tabla 3.8.2.1.b; 0.60 en alta si Vn < Vu·Mn/Mu (3.8.2.8.1), salvo con Ωv ≥ 1.5 (8.7.5.6)", destacado=True)
    h.resultado("Mayor cortante de diseño, Ve =", f'MAX({n("xVe")})/1000', "t", "0.00", "vemax")
    h.resultado("Mayor relación Ve/VR =", f'IF({sin_comb},0,MAX({n("kdv")}))', None, "0.000", "dvmax", destacado=True)
    h.resultado("Combinación que gobierna =", f'IF({sin_comb},"—",INDEX({n("kn")},MATCH({n("dvmax")},{n("kdv")},0)))', texto=True, nombre="dvcomb")
    h.resultado("Su cortante de diseño, Ve =", f'IF({sin_comb},0,INDEX({n("kve")},MATCH({n("dvmax")},{n("kdv")},0)))', "t", "0.00", "dvve")
    h.resultado("Su resistencia, VR = FR(αc√f'c + ρt·fyt)Acv =", f'IF({sin_comb},0,INDEX({n("kvr")},MATCH({n("dvmax")},{n("kdv")},0)))', "t", "0.00",
                "dvvr", "Con el αc de su carga axial y el tope 2.12√f'c·Acv en alta")
    h.revision("Revisión: cortante en el plano, Ve ≤ VR", n("dvmax"), "Ecs. 6.5.5.3.3 y 8.7.5.1")
    h.resultado("Tope de la sección =", f'IF({n("dn")}=3,{n("FRv")}*2.12*{n("rfc")}*{n("Acv")},2*{n("rfcv")}*{n("Acv")})/1000', "t", "0.00", "tope",
                "8.7.5.4: FR·2.12√f'c·Acv en alta; 6.5.5.3.2: 2√f'c·Acv en baja y media")
    h.revision("Revisión: tope de la sección por cortante", f'IF({sin_comb},0,MAX({n("kdt")}))',
               "Si no cumple hay que agrandar el muro o subir f'c: el refuerzo no lo arregla")

    # ------------------------------------------------------------------ 9. fricción
    h.apartado("9. CORTANTE POR FRICCIÓN EN LA JUNTA DE COLADO DE LA BASE (5.7)")
    h.resultado("Coeficiente de fricción, μ =", f'CHOOSE(MATCH({n("junta")},{{"MONOLITICA","RUGOSA","LISA"}},0),1.4,1,0.6)', None, "0.00", "mu",
                "Tabla 5.7.2.1 (λ = 1)")
    h.resultado("Acero que cruza la junta, Avf (malla vertical) =", f'{n("nm")}*{n("capas")}*{n("av")}', "cm²", "0.00", "Avf",
                "El acero de los bordes trabaja a tensión por la flexión (5.7.2.5)")
    h.resultado("fy para fricción (≤ 4 200) =", f'MIN({n("fy")},4200)', "kg/cm²", "#,##0", "fyf", "5.7.2.1")
    h.resultado("μ(Avf·fy + Nu) =", f'{n("mu")}*({n("Avf")}*{n("fyf")}+MAX(0,{n("Nu")})*1000)/1000', "t", "0.00", "VRfn", "Ec. 5.7.2.1")
    h.resultado("Máximo de VR/FR, tabla 5.7.2.3 =",
                f'IF({n("junta")}="LISA",MIN(0.2*{n("fc")},55),MIN(0.2*{n("fc")},34+0.08*{n("fc")},110))*{n("Acv")}/1000', "t", "0.00", "VRft")
    h.resultado("Resistencia por fricción, VR = FR·μ(Avf·fy + Nu) =", f'0.75*MIN({n("VRfn")},{n("VRft")})', "t", "0.00", "VRf", "FR = 0.75")
    h.revision("Revisión: fricción en la junta de la base, Ve ≤ VR", f'IF({sin_comb},0,MAX({n("kdf")}))', "5.7.2.1 y tabla 5.7.2.3")
    h.revision_si("Revisión: superficie de la junta en ductilidad alta", n("junta"), '{C}<>"LISA"', None, "@",
                  "8.7.11.1: condición b) de la tabla 5.7.2.1 (rugosidades de 6 mm)", na=f'OR({n("dn")}<3,{sin_comb})')

    # ------------------------------------------------------------------ 10. límites de la malla
    h.apartado("10. LÍMITES DEL REFUERZO DISTRIBUIDO (6.5.6, 6.5.7, 8.7.3.2 Y 8.7.5.3)")
    h.resultado("ρt que pide el cortante, (Ve/FR − αc√f'c·Acv)/(fyt·Acv) =", f'MAX({n("xrtq")})', None, "0.00000", "rtc", "La mayor de las combinaciones")
    h.resultado("¿Se requiere refuerzo por cortante (Ve > FR·αc√f'c·Acv)? =", f'IF(SUM({n("xrq")})>0,"SI","NO")', texto=True, nombre="rqc")
    h.resultado("Umbral de 6.5.6.1, 0.13·FR·αc√f'c·Acv =", f'0.13*{n("FRv")}*{n("ac0")}*{n("rfcv")}*{n("Acv")}/1000', "t", "0.00", "umbral",
                "Con Ve menor, basta la tabla 6.5.6.1 (baja y media)")
    rama = f'IF({n("dn")}=3,"ALTA: 8.7.3.2.1",IF({n("vemax")}<={n("umbral")},"TABLA 6.5.6.1","EC. 6.5.6.2"))'
    h.resultado("Mínimos que rigen =", rama, texto=True, nombre="rama")
    cvmin = (f'MIN(MAX(0.0025,0.0025+0.5*(2.5-{n("HmLm")})*({n("rt")}-0.0025)),MAX(0.0025,{n("rtc")}))')
    h.resultado("ρt mínima =", f'IF({n("dn")}=3,MAX(0.0025,{n("rtc")}),IF({n("vemax")}<={n("umbral")},MAX(IF({oct_("vh")}<=5,0.002,0.0025),{n("rtc")}),'
                               f'MAX(0.0025,{n("rtc")})))', None, "0.00000", "rtmin",
                "Tabla 6.5.6.1 (0.0020 con no. 5 o menor), 6.5.6.2.b y 8.7.3.2.1 (0.0025), y la que pide el cortante")
    h.resultado("ρl mínima =", f'IF({n("dn")}=3,MAX(0.0025,{cvmin}),IF({n("vemax")}<={n("umbral")},IF({oct_("vv")}<=5,0.0012,0.0015),{cvmin}))',
                None, "0.00000", "rlmin", "Tabla 6.5.6.1 o ec. 6.5.6.2: 0.0025 + 0.5(2.5 − Hm/Lm)(ρt − 0.0025), sin pasar de la ρt del cortante")
    h.revision_si("Revisión: cuantía horizontal, ρt ≥ ρt,mín", n("rt"), tol_min(n("rtmin")), None, "0.00000", "6.5.6, 8.7.3.2.1 y 8.7.5.1")
    h.revision_si("Revisión: cuantía vertical, ρl ≥ ρl,mín", n("rl"), tol_min(n("rlmin")), None, "0.00000", "6.5.6 y 8.7.3.2.1")
    h.revision_si("Revisión: ρl ≥ ρt con Hm/Lm ≤ 2 en ductilidad alta", n("rl"), tol_min(n("rt")), None, "0.00000", "8.7.5.3",
                  na=f'OR({n("dn")}<3,{n("HmLm")}>2)')
    h.resultado("Separación máxima de las verticales =", f'MIN(3*{n("t")},45,IF({n("rqc")}="SI",{n("Lw")}/3,1000000))', "cm", "0.0", "svmax",
                "6.5.7.1.1 y 8.7.3.2.1: 3t y 45 cm; L/3 si se requiere refuerzo por cortante")
    h.revision("Revisión: separación de las verticales", f'{n("sv")}/{n("svmax")}', "6.5.7.1.1")
    h.resultado("Separación máxima de las horizontales =", f'MIN(3*{n("t")},45,IF({n("rqc")}="SI",{n("Lw")}/5,1000000))', "cm", "0.0", "shmax",
                "6.5.7.2.1 y 8.7.3.2.1: 3t y 45 cm; L/5 si se requiere refuerzo por cortante")
    h.revision("Revisión: separación de las horizontales", f'{n("sh")}/{n("shmax")}', "6.5.7.2.1")
    h.resultado("¿Se requieren dos capas? =",
                f'IF({n("dn")}=3,IF(OR({n("vemax")}*1000>0.5*{n("rfcv")}*{n("Acv")},{n("HmLm")}>=2),"SI","NO"),'
                f'IF(AND({n("t")}>=15,{n("vemax")}*1000/{n("Acv")}>=0.6*{n("rfcv")}),"SI","NO"))', texto=True, nombre="dosc",
                nota="6.5.7.1.3: t ≥ 15 cm y Vu/Acv ≥ 0.6√f'c; 8.7.3.2.2: Vu > 0.5√f'c·Acv o Hm/Lm ≥ 2")
    h.revision_si("Revisión: capas de refuerzo", n("capas"), "{C}>=2", None, "0", "6.5.7.1.3 y 8.7.3.2.2", na=f'{n("dosc")}="NO"')
    h.revision_si("Revisión: restricción lateral de las verticales con Ast > 0.01Ag", n("grapas"), '{C}="SI"', None, "@",
                  "6.5.7.4.1 (baja, con ρl > 0.01): estribos o grapas según 14.7",
                  na=f'OR({n("dn")}>1,{n("rAst")}<=0.01,{n("rl")}<=0.01)')

    # ------------------------------------------------------------------ 11. ¿se requieren elementos de borde?
    h.apartado("11. ELEMENTOS DE BORDE: ¿SE REQUIEREN? (8.7.7.2, 8.7.7.3, 7.5.3.1 Y 6.5.3.3)")
    h.resultado("Criterio =", f'IF(AND({n("dn")}=1,{si("dual")}),"NO SE REQUIEREN",IF(AND({n("HmscLm")}>=2,{si("cont")},{si("unasc")}),'
                              f'"DESPLAZAMIENTOS","ESFUERZOS"))', texto=True, nombre="metodo",
                nota="Por desplazamientos con Hmsc/Lm ≥ 2, continuo y una sección crítica (8.7.7.2); si no, por esfuerzos (8.7.7.3)")
    h.resultado("Profundidad límite del eje neutro, Lm/(600·1.5·δu/Hmsc) =", f'{n("Lw")}/(600*1.5*{n("rel")})', "cm", "0.00", "clim",
                "Ec. 8.7.7.2.a (solo en el criterio por desplazamientos)")
    h.resultado("Combinaciones con sismo =", f'SUM({n("xsis")})', None, "0", "nsis", "El eje neutro y los esfuerzos se toman de las combinaciones con sismo")
    def pmax_lado(sg):
        # La mayor Pu de las que comprimen ese extremo (con sismo si las hay; si ninguna lo comprime, de todas).
        S1, S0 = f'{n("xsis")}*({n("xM3")}{sg}0)', n("xsis")
        T1, T0 = f'{n("xval")}*({n("xM3")}{sg}0)', n("xval")
        return (f'IF({n("nsis")}>0,IF(SUMPRODUCT({S1})>0,{max_si(n("xP"), S1)},{max_si(n("xP"), S0)}),'
                f'IF(SUMPRODUCT({T1})>0,{max_si(n("xP"), T1)},IF(SUM({T0})>0,{max_si(n("xP"), T0)},0)))/1000')
    h.resultado("Pu mayor de las que comprimen el extremo +x (Mu > 0) =", pmax_lado(">"), "t", "0.00", "pbp", "Si ninguna, todas (el sismo se invierte)")
    h.resultado("Pu mayor de las que comprimen el extremo −x (Mu < 0) =", pmax_lado("<"), "t", "0.00", "pbn")
    h.resultado("Profundidad del eje neutro, extremo +x, c =", n("cxp"), "cm", "0.00", "cp",
                "Resistencia nominal, eje neutro perpendicular al muro (3.6.1), sin pasar de Lw/β1", destacado=True)
    h.resultado("Profundidad del eje neutro, extremo −x, c =", n("cxn"), "cm", "0.00", "cn", destacado=True)
    h.resultado("Esfuerzo en la fibra extrema +x, P/A + M·c/I =", f'IF({n("nsis")}>0,MAX({n("xsp")}),0)', "kg/cm²", "0.00", "sigp",
                "Sección bruta elástica con los dos momentos (8.7.7.3)")
    h.resultado("Esfuerzo en la fibra extrema −x =", f'IF({n("nsis")}>0,MAX({n("xsn")}),0)', "kg/cm²", "0.00", "sign")
    h.resultado("0.2f'c =", f'0.2*{n("fc")}', "kg/cm²", "0.00", "s02", "8.7.7.3: con más, se requiere elemento de borde")
    for lado, sg, c, sig in (("p", "+x", n("cp"), n("sigp")), ("n", "−x", n("cn"), n("sign"))):
        h.resultado(f"¿Se requiere elemento de borde en el extremo {sg}? (1 sí) =",
                    f'IF({n("metodo")}="DESPLAZAMIENTOS",IF(AND({n("nsis")}>0,{c}>={n("clim")}-0.000001),1,0),'
                    f'IF({n("metodo")}="ESFUERZOS",IF({sig}>={n("s02")}-0.000001,1,0),0))', None, "0", "req" + lado, destacado=True)
    for lado, c in (("p", n("cp")), ("n", n("cn"))):
        h.resultado(f"Longitud requerida desde la orilla, extremo {'+x' if lado == 'p' else '−x'}, el mayor de c − 0.1Lm y c/2 =",
                    f'MAX({c}-0.1*{n("Lw")},{c}/2)', "cm", "0.00", "lreq" + lado, "8.7.7.4.a")
    h.resultado("Longitud confinada con estribos desde la orilla =", f'IF(AND({n("bon")}=1,{n("se")}>0),{n("Lb")},0)', "cm", "0.00", "lprov",
                "Hasta ahí todo el concreto va dentro de estribos")
    for lado, sg in (("p", "+x"), ("n", "−x")):
        h.revision_si(f"Revisión: longitud del elemento de borde, extremo {sg}", n("lprov"), tol_min(n("lreq" + lado)), "cm", "0.00",
                      "8.7.7.4.a", na=f'{n("req" + lado)}=0')
    h.resultado("¿Algún extremo lo requiere? (1 sí) =", f'MAX({n("reqp")},{n("reqn")})', None, "0", "reqa")
    h.resultado("c del extremo que gobierna =", f'IF({n("reqp")}*{n("cp")}>={n("reqn")}*{n("cn")},{n("cp")},{n("cn")})', "cm", "0.00", "cg")
    h.revision_si("Revisión: hay refuerzo transversal donde se requiere elemento de borde", f'IF({n("lprov")}>0,"SI","NO")', '{C}="SI"', None, "@",
                  "8.7.7.4.e y g", na=f'{n("reqa")}=0')
    h.revision_si("Revisión: ancho de la zona de compresión, b ≥ H/16", n("t"), tol_min(f'{n("H")}*100/16'), "cm", "0.00", "8.7.7.4.b",
                  na=f'OR({n("reqa")}=0,{n("H")}<=0)')
    h.revision_si("Revisión: ancho de 30 cm o más con c/Lm ≥ 3/8", n("t"), tol_min("30"), "cm", "0.00", "8.7.7.4.c",
                  na=f'OR({n("reqa")}=0,{n("HmLm")}<2,NOT({si("cont")}),NOT({si("unasc")}),{n("cg")}/{n("Lw")}<3/8)')
    h.resultado("Ancho por estabilidad, √(Lm·c/40) =", f'SQRT({n("Lw")}*{n("cg")}/40)', "cm", "0.00", "bestab", "8.7.7.2.b.2")
    h.resultado("Ancho medio de la zona comprimida, b =", f'IF({n("cg")}>{n("Lw")},{n("t")}*{n("Lw")}/{n("cg")},{n("t")})', "cm", "0.00", "bc")
    h.resultado("Capacidad de distorsión, δc/Hmsc (no menor que 0.015) =",
                f'MAX(0.015,(4-({n("Lw")}/{n("bc")})*({n("cg")}/{n("bc")})/50-{n("vemax")}*1000/(2.1*{n("rfc")}*{n("Acv")}))/100)', None, "0.00000", "dch",
                "Ec. 8.7.7.2.b, con el mayor Ve de la base")
    desp = f'{n("metodo")}<>"DESPLAZAMIENTOS"'
    h.revision_si("Revisión: ancho por estabilidad, b ≥ √(Lm·c/40)", n("bc"), tol_min(n("bestab")), "cm", "0.00", "8.7.7.2.b.2",
                  na=f'OR({n("reqa")}=0,{desp},{n("bc")}<{n("bestab")}-0.000001)')
    h.revision_si("Revisión: capacidad de distorsión, δc/Hmsc ≥ 1.5δu/Hmsc", n("dch"), tol_min(f'1.5*{n("rel")}'), None, "0.00000",
                  "8.7.7.2.b.3 (si b < √(Lm·c/40))", na=f'OR({n("reqa")}=0,{desp},{n("bc")}>={n("bestab")}-0.000001)')
    h.revision_si("Revisión: grapas en las verticales del alma con δc < 2δu", f'IF(AND({si("grapas")},{n("sgr")}<=30.000001),"SI","NO")', '{C}="SI"',
                  None, "@", "8.7.7.4.i: grapas de 135° a 30 cm o menos", na=f'OR({n("reqa")}=0,{desp},{n("dch")}>=2*{n("rel")})')
    h.revision_si("Revisión: f'c del piso en el elemento de borde ≥ 0.7f'c", n("fcpiso"), tol_min(f'0.7*{n("fc")}'), "kg/cm²", "#,##0", "8.7.7.4.h",
                  na=f'OR({n("reqa")}=0,{n("fcpiso")}<=0)')

    # ------------------------------------------------------------------ 12. confinamiento del elemento de borde
    h.apartado("12. ELEMENTOS DE BORDE: REFUERZO TRANSVERSAL (8.7.7.4, 8.4.5 Y 7.5.3.1.2)")
    h.resultado("Ramas paralelas al lado menor, 2k + grapas =", f'2*{n("hk")}+{n("hgc")}', None, "0", "rcor", "Confinan el núcleo a lo largo del lado mayor")
    h.resultado("Ramas paralelas al lado mayor, 2 + grapas =", f'2+{n("hgl")}', None, "0", "rlar")
    h.resultado("Núcleo a lo largo del lado mayor, bc =", f'{n("hladol")}-2*{n("rec")}', "cm", "0.00", "bcl", "A los paños exteriores de los estribos")
    h.resultado("Núcleo a lo largo del lado menor, bc =", f'{n("hladoc")}-2*{n("rec")}', "cm", "0.00", "bcc")
    h.resultado("Ag del elemento de borde =", f'{n("hladol")}*{n("hladoc")}', "cm²", "0.00", "agb")
    h.resultado("Ach del núcleo =", f'{n("bcl")}*{n("bcc")}', "cm²", "0.00", "ach")
    h.resultado("hx, la mayor separación entre barras soportadas =", f'MAX({n("hxl")},{n("hxc")})', "cm", "0.00", "hx",
                "Estribos encadenados y grapas en los vanos mayores (ArregloDeBorde)")
    h.resultado("Barras del perímetro sin soporte lateral =", f'2*({n("hnl")}-{n("hsop")})+2*({n("hnc")}-{n("hsopr")})', None, "0", "sinsop")
    h.resultado("Separación de la tabla 8.7.7.5.b en la zona crítica =",
                f'MIN(IF({n("grado")}>=70,4,IF({n("grado")}>=56,5,6))*{n("dbl")},15)', "cm", "0.00", "s8775", "6db y 15 cm en Grado 42")
    h.resultado("so = 10 + (35 − hx)/3, entre 10 y 15 cm =", f'MIN(MAX(10+(35-{n("hx")})/3,10),15)', "cm", "0.00", "so", "8.4.5.3.e")
    h.resultado("Separación máxima de los estribos del elemento de borde =",
                f'IF({n("dn")}=3,MIN({n("hladoc")}/3,{n("so")},{n("s8775")}),MIN({n("s8775")},{n("hladoc")}/3))', "cm", "0.00", "sesp",
                "Alta: b/3, so y la tabla 8.7.7.5.b (8.7.7.4.e); media y baja: la tabla y b/3 (7.5.3.1.2)")
    esp = f'OR({n("reqa")}=0,{n("lprov")}=0)'
    h.revision_si("Revisión: varilla de los estribos", oct_("ve"), f'{{C}}>=IF({oct_("vb")}>=11,4,3)', None, "0", "8.4.5.2.a y 14.7.3.3: no. 3; no. 4 con barras del no. 11 o mayores",
                  na=esp)
    h.revision("Revisión: separación de los estribos del elemento de borde", f'IFERROR({n("se")}/{n("sesp")},0)', "8.7.7.4.e y tabla 8.7.7.5.b",
               estado=f'IF({esp},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision("Revisión: hx ≤ el menor de 35 cm y 2b/3", f'{n("hx")}/MIN(35,2*{n("hladoc")}/3)', "8.7.7.4.f",
               estado=f'IF({esp},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision_si("Revisión: barras sin soporte lateral", n("sinsop"), "{C}=0", None, "0", "8.7.7.4.f: cada barra en esquina de estribo o en grapa de 135°",
                  na=esp)
    h.resultado("¿Exento de estribos sobrepuestos? (b ≥ √(Lm·c/40) y δu/Hmsc ≤ 0.012) =",
                f'IF(AND({n("bc")}>={n("bestab")}-0.000001,{n("rel")}<=0.012),1,0)', None, "0", "exento", "8.7.7.4.f.1")
    h.revision("Revisión: relación de aspecto de los estribos ≤ 2", f'{n("haspecto")}/2', "8.7.7.4.f",
               estado=f'IF(OR({esp},{n("exento")}=1),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision_si("Revisión: traslape entre estribos vecinos", f'{n("hspl")}+{n("dbl")}+{n("dbe")}', tol_min(f'MIN(15,2*{n("hladoc")}/3)'), "cm", "0.00",
                  "8.7.7.4.f: el menor de 15 cm y 2b/3", na=f'OR({esp},{n("exento")}=1,{n("hk")}<=1)')
    fyc = f'MIN({n("fy")},7000)'
    h.resultado("Ash/(s·bc) = el mayor de 0.3(Ag/Ach − 1)f'c/fyt y 0.09f'c/fyt =",
                f'MAX(0.3*({n("agb")}/{n("ach")}-1)*{n("fc")}/{fyc},0.09*{n("fc")}/{fyc})', None, "0.000000", "kash", "Tabla 8.7.7.4.g (fyt ≤ 7 000)")
    h.revision_si("Revisión: Ash de las ramas paralelas al lado menor", f'{n("rcor")}*{n("ae")}', tol_min(f'{n("kash")}*{n("se")}*{n("bcl")}'), "cm²",
                  "0.000", "Tabla 8.7.7.4.g", na=esp)
    h.revision_si("Revisión: Ash de las ramas paralelas al lado mayor", f'{n("rlar")}*{n("ae")}', tol_min(f'{n("kash")}*{n("se")}*{n("bcc")}'), "cm²",
                  "0.000", "Tabla 8.7.7.4.g", na=esp)
    h.resultado("Largo disponible en el núcleo para la horizontal, Lb − 2rec − de =", f'{n("Lb")}-2*{n("rec")}-{n("dbe")}', "cm", "0.00", "ldisp")
    rfd = f'SQRT(MIN({n("fc")},700))'
    h.resultado("Ldh de la horizontal con doblez =", f'MAX(0.075*{n("fy")}/{rfd}*{n("dbh")},8*{n("dbh")},15)', "cm", "0.00", "ldh", "14.4.3.1")
    psig = f'IF({n("fy")}<=5200.000001,1,IF({n("fy")}<=5600.000001,1.15,1.3))'
    h.resultado("Ld de la horizontal recta =", f'MAX({n("fy")}*{psig}/(IF({oct_("vh")}<=6,6.6,5.3)*{rfd})*{n("dbh")},30)', "cm", "0.00", "ld", "14.4.2")
    h.revision_si("Revisión: anclaje de las horizontales en el núcleo del elemento de borde", n("ldisp"),
                  tol_min(f'IF({si("gancho")},{n("ldh")},{n("ld")})'), "cm", "0.00", "8.7.7.4.k", na=esp)
    ram_k = f'IF({n("hxlx")}=1,{n("rlar")},{n("rcor")})'
    h.revision_si("Revisión: horizontales rectas, As·fy/s ≤ Ash·fyt/s del borde", f'{n("capas")}*{n("ah")}*{n("fy")}/{n("sh")}',
                  tol_max(f'{ram_k}*{n("ae")}*{fyc}/{n("se")}'), "kg/cm", "0.0", "8.7.7.4.k", na=f'OR({esp},{si("gancho")})')

    # ------------------------------------------------------------------ 13. orillas sin elemento de borde
    h.apartado("13. ORILLAS DONDE NO SE REQUIERE ELEMENTO DE BORDE (8.7.7.5, 7.5.3.1.3, 6.5.3.4 Y 6.5.7.4)")
    base = f'OR({n("metodo")}="NO SE REQUIEREN",AND({n("reqp")}=1,{n("reqn")}=1))'
    h.resultado("0.27√f'c·Acv =", f'0.27*{n("rfc")}*{n("Acv")}/1000', "t", "0.00", "v027", "8.7.7.5.a: con Ve menor, las horizontales no necesitan doblez")
    h.revision_si("Revisión: doblez de las horizontales en la orilla", n("gancho"), '{C}="SI"', None, "@",
                  "8.7.7.5.a: dobleces que abracen las verticales de la orilla o estribos en U", na=f'OR({base},{n("vemax")}<{n("v027")})')
    h.resultado("Cuantía que pide confinar la orilla, 28/fy =", f'28/{n("fy")}', None, "0.00000", "r28", "8.7.7.5.b")
    h.resultado("Cuantía del refuerzo de la orilla =", f'IF({n("bon")}=1,{n("nbb")}*{n("al")}/({n("Lb")}*{n("t")}),{n("rl")})', None, "0.00000", "rori",
                "El elemento de borde o, sin él, la malla")
    h.revision_si("Revisión: cuantía de la orilla sin refuerzo transversal ≤ 28/fy", n("rl"), tol_max(n("r28")), None, "0.00000", "8.7.7.5.b",
                  na=f'OR({base},{n("bon")}=1)')
    ori = f'OR({base},{n("bon")}=0,{n("rori")}<={n("r28")})'
    h.revision_si("Revisión: estribos en la orilla con cuantía mayor que 28/fy", f'IF({n("se")}>0,"SI","NO")', '{C}="SI"', None, "@",
                  "8.7.7.5.b, 7.5.3.1.3 y 6.5.3.3", na=ori)
    ori_e = f'OR({ori},{n("se")}<=0)'
    s_ori = f'IF({n("grado")}>=56,MIN(6*{n("dbl")},15),MIN(8*{n("dbl")},20))'
    h.resultado("Separación en orillas de baja y media (tablas 6.5.3.4 y 7.5.3.1.3) =", s_ori, "cm", "0.00", "sori", "8db y 20 cm en Grado 42")
    h.revision_si("Revisión: varilla de los estribos de la orilla", oct_("ve"), f'{{C}}>=IF({oct_("vb")}>=11,4,3)', None, "0", "8.4.5.2.a", na=ori_e)
    h.revision("Revisión: separación de los estribos de la orilla", f'IFERROR({n("se")}/IF({n("dn")}=3,{n("s8775")},{n("sori")}),0)',
               "Tabla 8.7.7.5.b (alta) y tabla 7.5.3.1.3", estado=f'IF({ori_e},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision("Revisión: hx de la orilla ≤ 35 cm", f'{n("hx")}/35', "8.4.5.2.e", estado=f'IF({ori_e},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision_si("Revisión: barras de la orilla sin soporte lateral", n("sinsop"), "{C}=0", None, "0", "14.7.3.4", na=ori_e)
    h.resultado("Longitud requerida de las orillas que no lo requieren =",
                f'MAX((1-{n("reqp")})*{n("lreqp")},(1-{n("reqn")})*{n("lreqn")})', "cm", "0.00", "lreqo")
    h.revision_si("Revisión: longitud confinada de la orilla", n("Lb"), tol_min(n("lreqo")), "cm", "0.00", "8.7.7.5.b y 8.7.7.4.a", na=ori_e)
    rest = f'OR({base},{n("bon")}=0,{n("rori")}>{n("r28")},{n("dn")}>1,{n("rAst")}<=0.01)'
    h.revision_si("Revisión: restricción lateral del refuerzo de la orilla (baja, Ast > 0.01Ag)", f'IF({n("se")}>0,"SI","NO")', '{C}="SI"', None, "@",
                  "6.5.7.4.1", na=rest)
    h.revision("Revisión: separación del refuerzo transversal de la orilla (baja, Ast > 0.01Ag)",
               f'IFERROR({n("se")}/MIN({n("sori")},{n("t")}/2),0)', "Tabla 6.5.7.4.1: 8db, t/2 y 20 cm",
               estado=f'IF(OR({rest},{n("se")}<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    otra = f'OR({base},{n("bon")}=0,{n("rori")}>{n("r28")},AND({n("dn")}=1,{n("rAst")}>0.01),{n("se")}<=0,{n("dn")}=3)'
    h.revision("Revisión: separación del refuerzo transversal de la orilla (baja y media)", f'IFERROR({n("se")}/{n("sori")},0)',
               "Tablas 6.5.3.4 y 7.5.3.1.3", estado=f'IF({otra},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    dual = f'OR({n("metodo")}<>"NO SE REQUIEREN",{n("bon")}=0)'
    h.revision_si("Revisión: refuerzo concentrado de la orilla con estribos (baja, sistema dual)", f'IF({n("se")}>0,"SI","NO")', '{C}="SI"',
                  None, "@", "6.5.3.3 y 6.5.7.4.2", na=dual)
    h.revision_si("Revisión: hx de la orilla ≤ 50 cm (baja, sistema dual)", n("hx"), tol_max("50"), "cm", "0.00", "6.5.7.4.2",
                  na=f'OR({dual},{n("se")}<=0)')
    h.revision("Revisión: separación en la orilla (baja, sistema dual)", f'IFERROR({n("se")}/{n("sori")},0)', "Tabla 6.5.3.4",
               estado=f'IF(OR({dual},{n("se")}<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')

    # ------------------------------------------------------------------ 14. extremos en alta
    h.apartado("14. EXTREMOS DE LOS MUROS DE DUCTILIDAD ALTA (8.7.3.2.4)")
    na_ext = f'OR({n("dn")}<3,NOT({si("cont")}),NOT({si("unasc")}),{n("HmscLm")}<2)'
    h.resultado("Acero vertical dentro de 0.15Lm desde cada extremo =", f'SUMPRODUCT({n("las")}*({n("lx")}>=0.85*{n("Lw")}-0.0000001))', "cm²", "0.00",
                "asext", "Por simetría, el mismo en los dos extremos")
    h.resultado("Cuantía en el extremo, As/(0.15Lm·t) =", f'{n("asext")}/(0.15*{n("Lw")}*{n("t")})', None, "0.00000", "rext")
    h.resultado("Cuantía mínima, 1.6√f'c/fy =", f'1.6*{n("rfc")}/{n("fy")}', None, "0.00000", "rextmin")
    h.revision_si("Revisión: cuantía en los extremos (alta, continuo, una sección crítica, Hmsc/Lm ≥ 2)", n("rext"), tol_min(n("rextmin")),
                  None, "0.00000", "8.7.3.2.4.a", na=na_ext)
    h.resultado("Altura que se extiende arriba y abajo de la sección crítica, el mayor de Lm y Mu/3Vu =",
                f'MAX({n("Lw")},SUMPRODUCT(MAX({n("xsis")}*ABS({n("xM3")})/(3*MAX(1,{n("xV")})+(1-{n("xsis")})*1))))', "cm", "0.0", "hext3",
                "8.7.3.2.4.b; sin terminar más de la mitad del refuerzo en una sección (8.7.3.2.4.c)")

    # ------------------------------------------------------------------ 15. avisos
    h.apartado("15. AVISOS")
    h.resultado("Carga axial alta en ductilidad alta =",
                f'IF(AND({n("dn")}=3,{n("pumax")}>{n("p03")}),"Pu > 0.3Ag·f\'c: el muro se revisa además con 8.7.2 y como columna de ductilidad alta (8.4)'
                f' (8.7.3.1.1)","—")', texto=True)
    h.resultado("Concreto del piso =",
                f'IF(AND({n("pumax")}>0.2*{n("Ag")}*{n("fc")}/1000,{n("fcpiso")}<=0),"Con Pu > 0.2Ag·f\'c el concreto del piso en el espesor del muro'
                f' debe tener al menos 0.8f\'c del muro (6.5.2.3.2): dé su f\'c arriba","—")', texto=True)
    h.resultado("Desplazamiento =", f'IF({n("delta")}<=0,"Sin el desplazamiento de la punta se usa δu/Hmsc = 0.005, el mínimo de 8.7.7.2.a",'
                                    f'IF(OR({n("Q")}<=0,{n("Rp")}<=0),"δu con Q o R\' supuestos (tabla 4.3.1 y R0 de NTC-Sismo 3.3): conviene darlos","—"))',
                texto=True)
    h.resultado("Parte sísmica del cortante =",
                f'IF(AND({n("dn")}=3,COUNTIFS({n("ks")},"SI",{n("kvs")},"")>0),"Hay combinaciones con sismo sin la parte sísmica del cortante: se amplificó'
                f' todo Vu (8.7.4.3.2)","—")', texto=True)
    h.resultado("Traslapes de las horizontales =",
                f'IF(AND({n("reqa")}=1,{n("HmLm")}>=2,{n("vemax")}*1000>{n("rfc")}*{n("Acv")}),"Ve > 1.0√f\'c·Acv: los traslapes de las horizontales del'
                f' alma se confinan con estribos o grapas a 30 cm o menos (8.7.7.4.l)","—")', texto=True)
    h.resultado("Refuerzo de flexión =",
                f'IF({n("dn")}=3,"8.7.3.2.3: el refuerzo longitudinal se desarrolla con 1.25fy y no se traslapa en las regiones de borde a lo largo de'
                f' hi (≤ 6 m) arriba y Ld abajo de la sección crítica","6.5.7.1.4 y 6.5.7.1.5: el refuerzo de flexión se concentra en los extremos,'
                f' en (0.25 − 0.1Hm/L)L ≤ 0.4Hm si Hm/L ≤ 1.2 o en 0.15L si Hm/L > 1.2")', texto=True)
    h.nota("No se revisan los efectos de esbeltez fuera del plano (6.5.4.1.1 con 3.3.5 o 6.5.8), las aberturas (6.5.5.1.1.2 y 6.5.7.5), el "
           "cortante fuera del plano (6.5.5.4) ni el diagrama de momentos desplazado arriba de la base (6.5.4.2.2): la hoja revisa la sección "
           "crítica, en la base del muro.")


def muro_3d(lb, h):
    """El apartado del diagrama de interacción 3D que dibuja CadLink (bloque_cadlink_3d de libro.py)."""
    h.apartado("16. DIAGRAMA DE INTERACCIÓN 3D")
    h.nota("CadLink dibuja aquí, en la vista de la hoja, la superficie de interacción de diseño P–Mx–My del muro con sus varillas (malla y "
                  "elementos de borde) y las demandas de «COMBINACIONES» en verde o en rojo según su D/C de esta hoja; se gira con sus botones. "
                  "Mux es el momento fuera del plano (comprime la cara +y) y Muy el momento en el plano (comprime el extremo +x). En la "
                  "memoria de CadLink va como figura, con el contorno Mx–My a la Pu de la demanda resaltada; en Excel van las gráficas P–M "
                  "de la hoja «DIAGRAMA».", alto=60)
    ancla = h.fila
    h.espacio(1)
    for _ in range(14):           # el lugar del dibujo
        h._avanza(16.5)
    Lw, t_ = n("Lw"), n("t")
    seccion = [("Forma", "RECTANGULAR"), ("B", f"={Lw}"), ("H", f"={t_}"), ("Fc", f"={n('fc')}"), ("Fy", f"={n('fy')}"), ("Zunchos", "NO"),
               ("Titulo", f'="Muro de "&TEXT({Lw},"0")&" × "&TEXT({t_},"0")&" cm"'), ("Tipo", "DISENO")]
    barras = []
    for r in range(NBAR):
        f = ARM_PRIMERA + r
        barras.append((f"=_ARMADO!$H${f}", f"=_ARMADO!$I${f}", f"=_ARMADO!$J${f}"))
    demandas = []
    for i in range(NCOMB):
        nom = f"COMBINACIONES!{comb_ref(1, i, True)}"
        c = lambda j: f"COMBINACIONES!{comb_ref(j, i, True)}"  # noqa: E731
        demandas.append((f'=IF({nom}="","",{nom})', f'=IF({nom}="","",N({c(comb_col("kp"))}))',
                         f'=IF({nom}="","",N({c(comb_col("km2"))}))', f'=IF({nom}="","",N({c(comb_col("km3"))}))',
                         f'=IF({nom}="","",{c(comb_col("kdc"))})'))
    bloque_cadlink_3d(lb, h.h, ancla, 2, seccion, barras, demandas)
    return ancla


def hoja_colores(lb):
    """
    Los colores de las series de las gráficas en el tema claro y en el oscuro de la app, los de
    STRUCTURAL DESIGN. Nombre definido CadLink_Colores: dos columnas, el color del tema claro (el de la
    serie en la gráfica) y el del oscuro, RRGGBB (la misma forma que los demás libros nuevos).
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


def hoja_viga(lb):
    """
    VIGA DE ACOPLAMIENTO (VigasDeAcoplamiento.Revisar): entre dos muros de ductilidad alta, según Ln/h
    (8.7.8.1 a 8.7.8.3), con diagonales (ec. 8.7.8.4.a con FR = 0.85 de 3.8.2.8.4 y el tope de
    8.7.5.5) y su confinamiento por grupo (8.7.8.4.c) o en toda la sección (8.7.8.4.d).
    """
    V = "mc_va"
    v = lambda x: V + x  # noqa: E731
    h = HojaDeCalculo(lb, "VIGA DE ACOPLAMIENTO", "VIGA DE ACOPLAMIENTO DE DUCTILIDAD ALTA (NTC-Concreto 2023)",
                      "Revisión de una viga de acoplamiento entre dos muros de concreto armado de ductilidad alta (8.7.8): según su "
                      "relación claro libre/peralte, como viga de ductilidad alta (Ln/h ≥ 4, 8.7.8.1), con dos grupos de diagonales que "
                      "se cruzan (Ln/h < 2 y Vu ≥ 1.1√f'c·Acm, 8.7.8.2) o con cualquiera de los dos (8.7.8.3). Con diagonales, VR = 2FR·Avd·fy"
                      "·sen α con FR = 0.85 (3.8.2.8.4) sin pasar de FR·2.65√f'c·Acm (8.7.5.5), y su confinamiento por grupo (8.7.8.4.c) o en "
                      "toda la sección (8.7.8.4.d). Vu sin amplificar (comentario de 8.7.4.3). Algoritmos adaptados de STRUCTURAL DESIGN "
                      "(Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la NTC-Concreto 2023.",
                      prefijo=V, unidades="Unidades: t, cm, kg/cm²", ancho_nota=46)
    h.resumen([
        ("Viga =", f'"bw × h = "&TEXT({v("bw")},"0")&" × "&TEXT({v("h")},"0")&" cm, Ln = "&TEXT({v("Ln")},"0")&" cm (Ln/h = "&TEXT({v("rel")},"0.00")&"), rige "&{v("clas")}'),
        ("Armado =", f'IF({v("arm")}="CONVENCIONAL","Como viga de ductilidad alta (8.3)",TEXT({v("nd")},"0")&{v("vd")}&" por grupo diagonal en "&TEXT({v("ld")},"0")'
                     f'&" lechos, α = "&TEXT({v("alfa")},"0.0")&"°, E"&{v("ve")}&"@"&TEXT({v("s")},"0.#"))'),
        ("Cortante =", f'"Vu = "&TEXT({v("Vu")},"0.0")&" t contra "&IF({v("arm")}="CONVENCIONAL","FR·2.65√f\'c·Acm = "&TEXT({v("topec")},"0.0"),"VR = "&TEXT({v("VR")},"0.0"))&" t"'),
    ])
    h.apartado("1. DATOS")
    h.dato("Claro libre entre las caras de los muros, Ln =", 150, "cm", "0.0", "Ln")
    h.dato("Peralte, h =", 100, "cm", "0.0", "h")
    h.dato("Ancho, bw =", 25, "cm", "0.0", "bw", "Normalmente el espesor de los muros")
    h.dato("Concreto, f'c =", 250, "kg/cm²", "#,##0", "fc")
    h.dato("Acero, fy =", 4200, "kg/cm²", "#,##0", "fy")
    h.dato("Fuerza cortante de diseño, Vu =", 60, "t", "0.00", "Vu", "Sin amplificar (comentario de 8.7.4.3)")
    h.dato("Armado =", "DIAGONAL EN TODA LA SECCIÓN", None, nombre="arm", opciones=["CONVENCIONAL", "DIAGONAL POR GRUPO", "DIAGONAL EN TODA LA SECCIÓN"],
           nota="Convencional: 8.3.3 a 8.3.5; diagonal: 8.7.8.4.c (cada grupo confinado) u 8.7.8.4.d (toda la sección)")
    h.dato("Varilla de las diagonales =", "#8", None, nombre="vd", opciones=VARILLAS)
    h.dato("Barras de cada grupo diagonal =", 4, None, "0", "nd", "8.7.8.4.b: al menos 4")
    h.dato("Lechos de cada grupo diagonal =", 2, None, "0", "ld", "8.7.8.4.b: al menos 2")
    h.dato("De la cara de la viga al centroide de cada grupo, y =", 12, "cm", "0.0", "y", "En la cara del muro: α = atan((h − 2y)/Ln)")
    h.dato("Varilla del refuerzo transversal =", "#4", None, nombre="ve", opciones=VARILLAS[:5])
    h.dato("Separación del refuerzo transversal, s =", 10, "cm", "0.0", "s")
    h.dato("Ramas paralelas al peralte =", 4, None, "0", "rp", "Del grupo (8.7.8.4.c) o de toda la sección (8.7.8.4.d)")
    h.dato("Ramas paralelas al ancho bw =", 8, None, "0", "ra")
    h.dato("Mayor separación entre grapas o ramas =", 13, "cm", "0.0", "sr", "8.7.8.4.c: 35 cm (perpendicular a las diagonales); d: 20 cm en la sección")
    h.dato("Grupo: estribo paralelo a bw (exterior), bc1 =", 15, "cm", "0.0", "bc1", "Solo 8.7.8.4.c: al menos bw/2")
    h.dato("Grupo: estribo en el otro lado (exterior), bc2 =", 15, "cm", "0.0", "bc2", "Solo 8.7.8.4.c: al menos bw/5")
    h.dato("Grupo: refuerzo perimetral en cada dirección, por separación =", 0.71, "cm²", "0.00", "ap", "Solo 8.7.8.4.c: al menos 0.002·bw·s")
    h.dato("Grupo: separación del refuerzo perimetral =", 20, "cm", "0.0", "sp", "Solo 8.7.8.4.c: no más de 30 cm")
    h.dato("Recubrimiento libre =", 4.0, "cm", "0.0", "rec", "4.13 a 4.15")

    h.apartado("2. CLASIFICACIÓN (8.7.8.1 A 8.7.8.3)")
    h.resultado("Ln/h =", f'{v("Ln")}/{v("h")}', None, "0.000", "rel")
    h.resultado("Acm = bw·h =", f'{v("bw")}*{v("h")}', "cm²", "#,##0", "Acm")
    h.resultado("√f'c =", f'SQRT({v("fc")})', "kg/cm²", "0.000", "rfc")
    h.resultado("1.1√f'c·Acm =", f'1.1*{v("rfc")}*{v("Acm")}/1000', "t", "0.00", "v11", "8.7.8.2")
    h.resultado("Inciso que rige =", f'IF({v("rel")}>=4,"8.7.8.1",IF(AND({v("rel")}<2,{v("Vu")}>={v("v11")}),"8.7.8.2","8.7.8.3"))', texto=True, nombre="clas",
                nota="8.7.8.1: viga de ductilidad alta; 8.7.8.2: diagonales obligatorias; 8.7.8.3: diagonales o refuerzo de viga")
    dg = f'({v("arm")}<>"CONVENCIONAL")'
    h.revision_si("Revisión: diagonales que se cruzan con Ln/h < 2 y Vu ≥ 1.1√f'c·Acm", f'IF({dg},"SI","NO")', '{C}="SI"', None, "@", "8.7.8.2",
                  na=f'{v("clas")}<>"8.7.8.2"')
    h.resultado("Aviso =", f'IF({v("clas")}="8.7.8.1","Ln/h ≥ 4: se diseña como viga de ductilidad alta (8.3) con los elementos de borde como columnas","—")',
                texto=True)

    h.apartado("3. CORTANTE")
    rd = f'VALUE(SUBSTITUTE({v("vd")},"#",""))*2.54/8'
    h.resultado("Diámetro de la diagonal, db =", rd, "cm", "0.000", "dbd")
    h.resultado("Ángulo de las diagonales, α = atan((h − 2y)/Ln) =", f'DEGREES(ATAN2({v("Ln")},MAX(0,{v("h")}-2*{v("y")})))', "°", "0.000", "alfa")
    h.resultado("Área de cada grupo diagonal, Avd =", f'{v("nd")}*PI()*{v("dbd")}^2/4', "cm²", "0.000", "Avd")
    h.resultado("fy de diseño (≤ 7 000) =", f'MIN({v("fy")},7000)', "kg/cm²", "#,##0", "fyd", "Tabla 2.4.2.2.4.a")
    h.resultado("2FR·Avd·fy·sen α con FR = 0.85 =", f'2*0.85*{v("Avd")}*{v("fyd")}*SIN(RADIANS({v("alfa")}))/1000', "t", "0.00", "VRd",
                "Ec. 8.7.8.4.a y 3.8.2.8.4")
    h.resultado("Tope, FR·2.65√f'c·Acm con FR = 0.85 =", f'0.85*2.65*{v("rfc")}*{v("Acm")}/1000', "t", "0.00", "toped", "8.7.5.5")
    h.resultado("Resistencia con diagonales, VR =", f'MIN({v("VRd")},{v("toped")})', "t", "0.00", "VR", destacado=True)
    h.revision("Revisión: cortante con diagonales, Vu ≤ VR", f'{v("Vu")}/{v("VR")}', "Ec. 8.7.8.4.a, 8.7.5.5 y 3.8.2.8.4",
               estado=f'IF(NOT({dg}),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.resultado("Tope sin diagonales, FR·2.65√f'c·Acm con FR = 0.75 =", f'0.75*2.65*{v("rfc")}*{v("Acm")}/1000', "t", "0.00", "topec", "8.7.5.5")
    h.revision("Revisión: tope de la sección por cortante (armado convencional)", f'{v("Vu")}/{v("topec")}', "8.7.5.5",
               estado=f'IF({dg},"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    tabla = f'MIN(IF(ROUND({v("fy")}/100,0)>=70,4,IF(ROUND({v("fy")}/100,0)>=56,5,6))*{{db}},15)'
    rde = f'VALUE(SUBSTITUTE({v("ve")},"#",""))*2.54/8'
    h.resultado("Diámetro del refuerzo transversal =", rde, "cm", "0.000", "dbe")
    h.resultado("Separación de la tabla 8.7.8.4.c =", tabla.format(db=v("dbd")), "cm", "0.00", "stab", "El menor de 6db (Grado 42) y 15 cm")
    h.revision("Revisión: separación del refuerzo transversal (armado convencional)", f'{v("s")}/{v("stab")}', "8.7.8.3 y tabla 8.7.8.4.c",
               estado=f'IF(OR({dg},{v("clas")}<>"8.7.8.3",{v("s")}<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')

    h.apartado("4. DIAGONALES Y SU CONFINAMIENTO (8.7.8.4)")
    h.revision_si("Revisión: barras de cada grupo diagonal", v("nd"), "{C}>=4", None, "0", "8.7.8.4.b", na=f'NOT({dg})')
    h.revision_si("Revisión: lechos de cada grupo diagonal", v("ld"), "{C}>=2", None, "0", "8.7.8.4.b", na=f'NOT({dg})')
    psig = f'IF({v("fy")}<=5200.000001,1,IF({v("fy")}<=5600.000001,1.15,1.3))'
    od = f'VALUE(SUBSTITUTE({v("vd")},"#",""))'
    h.resultado("Desarrollo de las diagonales dentro de los muros, 1.25Ld =",
                f'1.25*MAX({v("fy")}*{psig}/(IF({od}<=6,6.6,5.3)*SQRT(MIN({v("fc")},700)))*{v("dbd")},30)', "cm", "0.00", "ldd", "8.7.3.2.5.b y 14.4.2")
    h.revision_si("Revisión: varilla del refuerzo transversal", f'VALUE(SUBSTITUTE({v("ve")},"#",""))', "{C}>=3", None, "0", "8.4.5.2.a", na=f'NOT({dg})')
    grupo = f'({v("arm")}="DIAGONAL POR GRUPO")'
    fyt = f'MIN({v("fy")},7000)'
    h.resultado("Área de una rama =", f'PI()*{v("dbe")}^2/4', "cm²", "0.0000", "ae")
    h.resultado("bc en la primera dirección =", f'IF({grupo},{v("bc1")},{v("bw")}-2*{v("rec")})', "cm", "0.00", "bca", "Grupo: bc1; toda la sección: bw − 2rec")
    h.resultado("bc en la segunda dirección =", f'IF({grupo},{v("bc2")},{v("h")}-2*{v("rec")})', "cm", "0.00", "bcb", "Grupo: bc2; toda la sección: h − 2rec")
    h.resultado("Ag del área confinada =", f'IF({grupo},({v("bc1")}+2*{v("rec")})*({v("bc2")}+2*{v("rec")}),{v("Acm")})', "cm²", "0.00", "ag")
    h.resultado("Ash/(s·bc) = el mayor de 0.09f'c/fyt y 0.3(Ag/Ach − 1)f'c/fyt =",
                f'MAX(0.09*{v("fc")}/{fyt},0.3*({v("ag")}/({v("bca")}*{v("bcb")})-1)*{v("fc")}/{fyt})', None, "0.000000", "k", "8.7.8.4.c y d")
    h.revision_si("Revisión: Ash en la primera dirección", f'{v("rp")}*{v("ae")}', tol_min(f'{v("k")}*{v("s")}*{v("bca")}'), "cm²", "0.000",
                  "8.7.8.4.c y d: ramas paralelas al peralte", na=f'NOT({dg})')
    h.revision_si("Revisión: Ash en la segunda dirección", f'{v("ra")}*{v("ae")}', tol_min(f'{v("k")}*{v("s")}*{v("bcb")}'), "cm²", "0.000",
                  "8.7.8.4.c y d: ramas paralelas al ancho", na=f'NOT({dg})')
    h.revision_si("Revisión: estribo del grupo paralelo a bw ≥ bw/2", v("bc1"), tol_min(f'{v("bw")}/2'), "cm", "0.00", "8.7.8.4.c", na=f'NOT({grupo})')
    h.revision_si("Revisión: estribo del grupo en el otro lado ≥ bw/5", v("bc2"), tol_min(f'{v("bw")}/5'), "cm", "0.00", "8.7.8.4.c", na=f'NOT({grupo})')
    h.revision("Revisión: separación del refuerzo transversal de las diagonales", f'{v("s")}/IF({grupo},MIN({v("stab")},MIN({v("bc1")},{v("bc2")})/4),{v("stab")})',
               "8.7.8.4.c (tabla y la cuarta parte del grupo) y 8.7.8.4.d (tabla 8.7.8.4.c)",
               estado=f'IF(NOT({dg}),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision("Revisión: separación entre grapas y ramas", f'{v("sr")}/IF({grupo},35,20)', "8.7.8.4.c: 35 cm; 8.7.8.4.d: 20 cm",
               estado=f'IF(NOT({dg}),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
    h.revision_si("Revisión: refuerzo perimetral ≥ 0.002·bw·s", v("ap"), tol_min(f'0.002*{v("bw")}*{v("sp")}'), "cm²", "0.00", "8.7.8.4.c", na=f'NOT({grupo})')
    h.revision_si("Revisión: separación del refuerzo perimetral ≤ 30 cm", v("sp"), tol_max("30"), "cm", "0.0", "8.7.8.4.c", na=f'NOT({grupo})')
    h.nota("8.7.8.4.d: cada grapa y cada rama de estribo abraza una barra longitudinal del mismo diámetro o mayor. 8.7.10: en muros acoplados, "
           "Ln/h ≥ 2 en todos los pisos y Ln/h ≤ 5 en al menos el 90 % de los niveles, con cada muro de Hmsc/Lm ≥ 2.")
    h.finalizar()
    estado, cuantas = h._resumen
    lb.nombre(v("estado"), rango(h.h.nombre, estado, 3))
    return h


# ----------------------------------------------------------------------------- ETABS y _FUERZAS

# La hoja ETABS: los muros de concreto del modelo de ETABS, uno por pier y por piso, y lo que da la
# hoja MURO con cada uno. La llenan dos botones de CadLink que no están en el libro (el módulo
# CadLinkMuros.bas, que CadLink agrega en memoria; en Excel la hoja se ve igual, sin los botones):
# «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» escribe los datos de cada muro (B a O) y sus fuerzas
# en la hoja oculta _FUERZAS; «CALCULAR TODOS LOS MUROS» pasa cada renglón por MURO y COMBINACIONES y
# escribe el resumen en las columnas ocultas Y a AE, que las de Q a W muestran con fórmulas (así la
# vista de la hoja como app pinta CUMPLE / NO CUMPLE como en las demás hojas). CadLinkMuros.bas
# conoce estos renglones y columnas (las constantes de su encabezado) y revisa los encabezados antes
# de escribir: si se mueven aquí, se mueven allá.
ETB_TITULO = "MUROS DE CONCRETO ARMADO DEL MODELO DE ETABS (NTC-Concreto 2023)"
ETB_ENC = 14                     # renglón del encabezado de la tabla de muros
ETB_PRIMERA = ETB_ENC + 1        # primer muro
ETB_N = 1000                     # muros con fórmula en Q:W (CadLinkMuros alarga las fórmulas si hay más)
ETB_COMB_B = "ENVOL X DIN, ENVOL Y DIN, 1.3 CM + 1.5 CVMAX, 1.4 CARGA MAX"
ETB_COMB_A = "ENVOL X DIN, ENVOL Y DIN, 1.5 CM + 1.7 CVMAX, 1.5 CARGA MAX"
ETB_COLS = [
    # (encabezado, ancho, formato, dato): B a O, lo que escribe la lectura de ETABS
    ("Pier", 8, "@", False),
    ("Piso", 10, "@", False),
    ("Lw (cm)", 8, "0.0", True),
    ("t (cm)", 7, "0.0", True),
    ("H (m)", 7, "0.00", True),
    ("Hm (m)", 7, "0.00", True),
    ("f'c (kg/cm²)", 9, "#,##0", True),
    ("Sección", 13, "@", False),
    ("Material", 11, "@", False),
    ("Pu máx (t)", 9, "0.00", False),
    ("Vu máx (t)", 9, "0.00", False),
    ("Mu máx en el plano (t·m)", 11, "0.00", False),
    ("Mu máx fuera del plano (t·m)", 11, "0.00", False),
    ("Nu (t)", 8, "0.00", True),
]
ETB_RES = [
    # (encabezado, ancho, formato): Q a W, el resumen de «CALCULAR TODOS LOS MUROS» (de Y a AE). La lista
    # de lo que no cumple va al final: es larga, y así lo demás queda junto a los datos del muro.
    ("Resultado", 12, "@"),
    ("D/C flexocompresión", 10, "0.000"),
    ("Combinación que gobierna", 27, "@"),
    ("Ve/VR", 8, "0.000"),
    ("Combinación que gobierna", 27, "@"),
    ("Elementos de borde", 24, "@"),
    ("Revisiones que no cumplen", 46, "@"),
]
ETB_COL_RES = 2 + len(ETB_COLS) + 1           # Q (P queda vacía)
ETB_COL_CRUDO = ETB_COL_RES + len(ETB_RES) + 1  # Y (X queda vacía)

FZA_ENC = 4                       # _FUERZAS: renglón del encabezado
FZA_COLS = [("Pier", 8, "@"), ("Piso", 10, "@"), ("Combinación", 24, "@"), ("Ubicación", 10, "@"), ("Paso", 6, "0"),
            ("P (t)", 11, "0.000"), ("V2 (t)", 11, "0.000"), ("V3 (t)", 11, "0.000"), ("T (t·m)", 11, "0.000"),
            ("M2 (t·m)", 11, "0.000"), ("M3 (t·m)", 11, "0.000")]


def hoja_etabs(lb, h):
    """
    La hoja ETABS: de dónde se leen los muros (las combinaciones de diseño, como en la hoja ETABS de
    TRABES DE CONCRETO, y cuáles tienen sismo) y la tabla de muros con su revisión. Se llena al final
    (sus estilos van después de los de las demás hojas, que así no cambian).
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
    h.poner(2, 2, "Todos los muros de concreto armado del modelo abierto en ETABS y su revisión con las hojas MURO y COMBINACIONES. "
                  "«LEER DE ETABS TODOS LOS MUROS DE CONCRETO» (botón de CadLink) escribe un renglón por pier y por piso: su longitud Lw y "
                  "su espesor t (los del pier abajo), la altura H del pier en el entrepiso, la altura Hm del muro (del pie del pier más bajo a "
                  "la punta del más alto), el f'c de su material, y las fuerzas de cada combinación arriba y abajo en la hoja oculta "
                  "«_FUERZAS». «CALCULAR TODOS LOS MUROS» pasa cada renglón por MURO (Lw, t, H, Hm, f'c y Nu; lo demás, el armado y la "
                  "ductilidad, son los de MURO para todos) y COMBINACIONES (cada combinación abajo y arriba; las de varios valores, como las "
                  "envolventes, con la mayor y la menor compresión y los mayores |V2|, |M3| y |M2|), y escribe aquí el resultado; al final MURO "
                  "y COMBINACIONES quedan como estaban. Los datos en verde se pueden cambiar antes de calcular. Unidades: t, t·m, cm, m y "
                  "kg/cm².", estilo=s_desc)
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
    h.poner(11, 2, "Se leen los piers cuyas áreas tienen una sección de muro (Define > Section Properties > Wall Sections) con «MURO DE CONCRETO» "
                   "en sus notas (Notes), sin distinguir mayúsculas, acentos ni espacios; los spandrels no. «Combinaciones con sismo» la escribe "
                   "la lectura con lo que tiene cada combinación en ETABS (un espectro de respuesta o un patrón de sismo) y se puede corregir. "
                   "Las de la lista que no existen en el modelo se dicen y se omiten. Signos como en la hoja COMBINACIONES: Pu positiva en "
                   "compresión, Mu en el plano = M3 y fuera del plano = −M2 de ETABS. Nu: la menor compresión del muro abajo (sin tensión), "
                   "conservadora para la fricción en la junta (5.7.2.4).", estilo=s_nota)
    h.combinar(11, 2, 11, ultima_col)
    h.alto(11, 36)

    h.poner(13, 2, "2. MUROS LEÍDOS Y SU REVISIÓN CON LA HOJA MURO", estilo=s_apa)
    h.combinar(13, 2, 13, ultima_col)
    h.alto(13, 18.95)
    s_enc = es.xf(8, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
    h.alto(ETB_ENC, 30)
    estilos = []
    for j, (enc, ancho, fmt, dato) in enumerate(ETB_COLS):
        c = 2 + j
        h.poner(ETB_ENC, c, enc, estilo=s_enc)
        h.ancho(c, ancho)
        if dato:
            estilos.append(es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato=fmt, horizontal="center"))
        else:
            estilos.append(es.xf(9, borde="fino", formato=fmt, horizontal="left" if fmt == "@" else "center", sangria=1 if fmt == "@" else 0))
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
    s_resq = [es.xf(9, True, borde="fino", formato="@", horizontal="center"),
              es.xf(9, True, color=AZUL, borde="fino", formato="0.000", horizontal="center"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(9, True, color=AZUL, borde="fino", formato="0.000", horizontal="center"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left"),
              es.xf(8, borde="fino", formato="@", horizontal="left", ajustar=True)]
    for i in range(ETB_N):
        f = ETB_PRIMERA + i
        for j in range(len(ETB_COLS)):
            h.poner(f, 2 + j, None, estilo=estilos[j])
        for j in range(len(ETB_RES)):
            crudo = ref(f, ETB_COL_CRUDO + j)
            h.poner(f, ETB_COL_RES + j, formula=f'IF({crudo}="","",{crudo})', estilo=s_resq[j])
        for j in (1, 3):
            h.condicional_mayor_que_1(f, ETB_COL_RES + j)
    ultima = ETB_PRIMERA + ETB_N - 1
    h.condicional_cumple(ETB_PRIMERA, ETB_COL_RES, ultima, ETB_COL_RES)
    # El área de impresión llega al primer muro; «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» la lleva
    # hasta el último que escribe (así no se imprimen mil renglones vacíos).
    h.area_impresion = [(1, 1, ETB_PRIMERA, ultima_col)]
    h.horizontal = True
    h.filas_titulo = (ETB_ENC, ETB_ENC)
    return h


def hoja_fuerzas(lb):
    """_FUERZAS (oculta): cada renglón de PierForce de los muros leídos, como lo da ETABS (en t y t·m)."""
    es = lb.estilos
    h = lb.hoja("_FUERZAS", oculta=True)
    h.color_pestana = "FF7F7F7F"
    h.poner(1, 2, "FUERZAS DE LOS PIERS LEÍDAS DE ETABS (auxiliar de la hoja ETABS; no se imprime)", estilo=estilo_aux(lb, "titulo"))
    h.poner(2, 2, "La escribe «LEER DE ETABS TODOS LOS MUROS DE CONCRETO» y la usa «CALCULAR TODOS LOS MUROS»: un renglón por cada renglón de "
                  "PierForce de los muros de la hoja ETABS, con los signos de ETABS (P positiva en tensión). Abajo y arriba son la base (Bottom) y "
                  "la punta (Top) del pier en su piso. Las combinaciones de varios valores (las envolventes y las de espectro) dan dos renglones "
                  "en cada lugar, numerados en «Paso» en el orden de ETABS.", estilo=es.xf(8, cursiva=True, color=GRIS_DESC))
    s_e = estilo_aux(lb, "enc")
    h.ancho(1, 2)
    for j, (enc, ancho, fmt) in enumerate(FZA_COLS):
        h.poner(FZA_ENC, 2 + j, enc, estilo=s_e)
        h.ancho(2 + j, ancho)
    h.congelar = FZA_ENC
    return h


def construir():
    lb = Libro("Muros de concreto armado - NTC 2023")
    h = muro_datos(lb)
    hc = lb.hoja("COMBINACIONES")
    hd = lb.hoja("DIAGRAMA")
    hoja_viga(lb)
    he = lb.hoja("ETABS")
    ha = lb.hoja("_ARMADO", oculta=True)
    hs = lb.hoja("_SUPERFICIE", oculta=True)
    hb = lb.hoja("_BIAXIAL", oculta=True)
    muro_sismo(h)
    muro_revisiones(h)
    muro_3d(lb, h)
    h.finalizar()
    estado, cuantas = h._resumen
    lb.nombre(n("estado"), rango(h.h.nombre, estado, 3))
    lb.nombre(n("nnc"), rango(h.h.nombre, cuantas, 3))
    hoja_combinaciones(lb, hc)
    hoja_diagrama(lb, hd)
    hoja_armado(lb, ha)
    armado_bisecciones(lb, ha)
    armado_estribos(lb, ha)
    armado_combinaciones(lb, ha)
    armado_graficas(lb, ha)
    hoja_superficie(lb, hs)
    hoja_biaxial(lb, hb)
    hoja_colores(lb)
    hoja_etabs(lb, he)
    hoja_fuerzas(lb)
    for x in (ha, hs, hb):
        x.color_pestana = "FF7F7F7F"
    return lb


if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    construir().guardar(salida)
    print("escrito", salida)
