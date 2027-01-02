#!/usr/bin/env python3
"""
CIMIENTO CORRIDO DE PIEDRA BRAZA (NTC-Mampostería 2023 y NTC-Cimentaciones 2023): EL LIBRO DE EXCEL DE CADLINK

Escribe client/src/CadLink.App/Plantillas/Hojas/CIMIENTO DE PIEDRA - NTC 2023.xlsx, la hoja de cálculo de un
cimiento corrido de mampostería de piedra braza bajo un muro, por metro de longitud, central o de lindero.
Sigue al motor de CadLink, que es la referencia de cada cuenta:

    client/src/CadLink.Diseno/Mamposteria/CimientoDePiedra.cs   (la revisión: 9.3.1.1, 9.3.2.1, 9.4.1 a 9.4.5)
    client/src/CadLink.Diseno/Cimentacion/Terreno.cs             (r = FR·qn + pv, si el estudio da qn: 3.3.3 y 3.3.4)

Copia el estilo de la hoja «ZAPATA CENTRAL» de ZAPATA_CORRIDA_NTC2023.xlsm, con la que el usuario la usa: los
mismos renglones (cargas por metro de muro en t/m, «Capacidad de carga de diseño, r», «Factores de carga»), el
mismo RESULTADO arriba y, al final, los textos del resumen.

El motor recibe la carga de servicio del muro y UN factor de carga, que aplica también al peso propio. La hoja
pide CM y CV con sus factores (como la de la zapata) y usa FC = Pu/P: es el mismo modelo del motor, del lado
seguro para el peso propio (FC ≥ FCM cuando FCV ≥ FCM).

Los colores del corte son los de STRUCTURAL DESIGN (ver PALETA_SD abajo).

    python3 tools/hojas_ntc/cimiento_piedra.py [SALIDA.xlsx]

Algoritmos adaptados de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver
AGRADECIMIENTOS.md). El cimiento de piedra es de la NTC-Mampostería 2023 (el original ponía un cimiento
ciclópeo de la norma peruana, que la NTC no tiene).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import RELLENO_APARTADO, Grafica, HojaDeCalculo, Libro, hoja_colores, rango  # noqa: E402

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SALIDA = os.path.join(REPO, "client", "src", "CadLink.App", "Plantillas", "Hojas", "CIMIENTO DE PIEDRA - NTC 2023.xlsx")

P = "cp_"
HOJA = "CIMIENTO DE PIEDRA"
CORTE = "_CORTE"

# ----------------------------------------------------------------------------- colores

# Los colores de STRUCTURAL DESIGN (desktop_app/src/index.css) para el corte del cimiento, cada uno con su valor
# del tema claro y del oscuro: la piedra del cimiento corrido (--sb-piedra), el terreno (--sb-terreno), el
# concreto de la dala (--sb-wall-conc-stroke) y el muro de mampostería (--sb-wall-alb-stroke). La gráfica lleva
# el del tema claro (Excel y la memoria son papel blanco, como en STRUCTURAL DESIGN); la hoja oculta «_COLORES»
# da el par del tema oscuro (CadLink_Colores), con el que la vista de la hoja de CadLink la pinta en oscuro.
PALETA_SD = {
    # papel: (serie, claro, oscuro, variable de STRUCTURAL DESIGN, qué es)
    "piedra": ("Cimiento de piedra", "8A8886", "6F7175", "--sb-piedra", "la piedra del cimiento corrido"),
    "concreto": ("Dala de concreto", "5B6675", "94A3B8", "--sb-wall-conc-stroke", "el contorno de la dala de desplante"),
    "muro": ("Muro", "9E5B1C", "D9A066", "--sb-wall-alb-stroke", "el arranque del muro de mampostería"),
    "terreno": ("Nivel de terreno", "9C7B45", "B89660", "--sb-terreno", "el nivel de terreno a Df del desplante"),
}


def color(papel):
    """El color de la serie en la gráfica: el del tema claro de STRUCTURAL DESIGN."""
    return PALETA_SD[papel][1]


def fx(x, dec):
    """Un número como texto para los resúmenes, con sus decimales y la coma de miles."""
    return f"FIXED({x},{dec},TRUE)"


# ----------------------------------------------------------------------------- el libro

lb = Libro("Cimiento corrido de piedra braza (NTC-Mampostería 2023)")
es = lb.estilos
h = HojaDeCalculo(
    lb, HOJA, "CIMIENTO CORRIDO DE PIEDRA BRAZA (NTC-Mampostería 2023 y NTC-Cimentaciones 2023)",
    "Análisis por metro de longitud de un cimiento corrido de mampostería de piedra braza bajo un muro, central o de "
    "lindero: escarpio (9.4.1), compresión en la corona con la ec. 9.3.2.1 (FR·f'm = 20 kg/cm², 9.3.1.1), presión de "
    "diseño en el terreno contra la resistencia del terreno de la NTC-Cimentaciones (3.4.2.1) y, en el de lindero, la "
    "separación de los cimientos perpendiculares de la tabla 9.4.3 (9.4.2). Va con la hoja ZAPATA CENTRAL de "
    "ZAPATA_CORRIDA_NTC2023 para las zapatas de concreto. Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de "
    "la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Cálculos con la NTC-Mampostería 2023 y la NTC-Cimentaciones 2023.",
    prefijo=P)
hc = lb.hoja(CORTE, oculta=True)

h.resumen([("Cimiento =", f"{P}tx_c"), ("Escarpio y peso propio =", f"{P}tx_e"), ("Presión sobre el terreno =", f"{P}tx_q"),
           ("Compresión en la corona =", f"{P}tx_p")])

h.apartado("1. DATOS DEL CIMIENTO")
h.dato("Tipo de cimiento =", "CENTRAL", nombre="tipo", opciones=["CENTRAL", "LINDERO"],
       nota="CENTRAL: dos caras inclinadas · LINDERO: un paramento vertical y el otro inclinado (9.4.2)")
h.dato("Ancho de la corona, t =", 30, "cm", "0.0", "t", nota="Donde se apoyan la dala y el muro")
h.dato("Ancho de la base (desplante), B =", 80, "cm", "0.0", "B")
h.dato("Altura del cimiento de piedra, H =", 60, "cm", "0.0", "H")
h.dato("Peso volumétrico de la mampostería de piedra, γm =", 2.2, "t/m³", "0.00", "gm",
       nota="Del proyecto o de la NTC-Criterios (piedra braza con mortero: de 2.0 a 2.5 t/m³)")
h.dato("Profundidad de desplante, Df =", 0.80, "m", "0.00", "Df", nota="Desde el nivel de terreno; para pv (si el estudio da qn) y para el corte")
h.dato("Dala de desplante: ancho, bd =", 15, "cm", "0.0", "bd", nota="9.4.4: en todo cimiento va una dala de concreto reforzado")
h.dato("Dala de desplante: peralte, hd =", 20, "cm", "0.0", "hd")
h.dato("Espesor del muro =", 14, "cm", "0.0", "tmu", nota="Solo para el corte")
h.dato("Excentricidad de la carga respecto del eje de la corona, e =", 0, "cm", "0.0", "e",
       nota="Ec. 9.3.2.1; en un lindero, la del muro respecto del centro de la corona")

h.apartado("2. CARGAS POR METRO DE MURO")
h.dato("Carga muerta del muro sobre la dala, CM =", 3.00, "t/m", "0.000", "CM", nota="Bajada de cargas o ETABS (sin la dala)")
h.dato("Carga viva máxima, CV =", 0.80, "t/m", "0.000", "CV")
h.resultado("Peso de la dala, 2.4·bd·hd =", f"2.4*{P}bd*{P}hd/10000", "t/m", "0.000", "Wd", nota="Concreto de 2.4 t/m³")
h.dato("Factor de carga de la carga muerta, FCM =", 1.3, None, "0.00", "fcm", nota="NTC-Criterios: 1.3 en el grupo B (1.5 en el A)")
h.dato("Factor de carga de la carga viva, FCV =", 1.5, None, "0.00", "fcv", nota="NTC-Criterios: 1.5 en el grupo B (1.7 en el A)")
h.resultado("Carga de servicio sobre el cimiento, P = CM + dala + CV =", f"{P}CM+{P}Wd+{P}CV", "t/m", "0.000", "Ps")
h.resultado("Carga última, Pu = FCM·(CM + dala) + FCV·CV =", f"{P}fcm*({P}CM+{P}Wd)+{P}fcv*{P}CV", "t/m", "0.000", "Pu", destacado=True)
h.resultado("Factor de carga de la combinación, FC = Pu/P =", f"IF({P}Ps>0,{P}Pu/{P}Ps,{P}fcm)", None, "0.000", "FC",
            nota="El motor (CimientoDePiedra.cs) aplica un mismo factor a la carga y al peso propio del cimiento")

h.apartado("3. TERRENO (NTC-Cimentaciones 2023)")
h.dato("Dato del estudio de mecánica de suelos =", "r", nombre="forma", opciones=["r", "qn"],
       nota="r: capacidad de carga de diseño (ya reducida, 3.4.2.1) · qn: capacidad última neta; la hoja hace r = FR·qn + pv (3.3.4)")
h.dato("Capacidad de carga de diseño, r =", 10.0, "t/m²", "0.00", "rdato", nota="Del estudio de mecánica de suelos (ya reducida por FR y con pv)")
h.dato("Capacidad de carga última neta, qn =", 25.0, "t/m²", "0.00", "qn", nota="Solo cuenta con el dato qn")
h.dato("Zona geotécnica =", "I", nombre="zona", opciones=["I", "II", "III"],
       nota="NTC-Cimentaciones, capítulo 2: I lomas (terreno firme), II transición, III lacustre")
h.dato("Peso volumétrico del suelo sobre el desplante, γs =", 1.6, "t/m³", "0.00", "gs", nota="Para pv")
h.resultado("Factor de resistencia, FR =", f'IF(OR({P}zona="I",AND({P}tipo="LINDERO",{P}Df<5)),0.35,0.65)', None, "0.00", "fr",
            nota="3.3.3: 0.35 en la zona I y en cimientos de colindancia desplantados a menos de 5 m; 0.65 en los demás")
h.resultado("Presión vertical total al desplante, pv = γs·Df =", f"{P}gs*{P}Df", "t/m²", "0.00", "pv", nota="3.3.4")
h.resultado("Resistencia de diseño del terreno, r =", f'IF({P}forma="qn",{P}fr*{P}qn+{P}pv,{P}rdato)', "t/m²", "0.00", "r",
            destacado=True,
            nota="El dato r, o FR·qn + pv (Terreno.cs, capacidad neta)")

h.apartado("4. GEOMETRÍA DE LA SECCIÓN (por metro de cimiento)")
h.resultado("Vuelo de la cara inclinada = (B − t)/2, o B − t en lindero =", f'IF({P}tipo="LINDERO",{P}B-{P}t,({P}B-{P}t)/2)', "cm", "0.0", "vu")
h.resultado("Pendiente del escarpio, H/vuelo (vertical : horizontal) =", f"IF({P}vu>1E-9,{P}H/{P}vu,99)", None, "0.00", "pend",
            nota="9.4.1: medida desde la arista de la dala; 99 = cara vertical")
h.resultado("Área de la sección, (t + B)/2·H =", f"({P}t+{P}B)/2*{P}H", "cm²", "#,##0", "area")
h.resultado("Peso propio del cimiento, W = área·γm =", f"{P}area/10000*{P}gm", "t/m", "0.000", "W")
h.resultado("Espesor medio, (t + B)/2 =", f"({P}t+{P}B)/2", "cm", "0.0", "tmed")
h.resultado("Relación altura / espesor medio =", f"{P}H/{P}tmed", None, "0.00", "esb")
h.resultado("Factor por esbeltez =", f"IF({P}esb<=5,1,IF({P}esb<=10,0.8,0))", None, "0.00", "fesb",
            nota="9.3.2.1: 1 hasta 5; 0.8 de 5 a 10; con más de 10 hay que considerar la esbeltez como en 3.1.2 (aquí 0, como el motor)")
h.revision("Revisión: Escarpio, pendiente ≥ 1.5 : 1", f"1.5/{P}pend", nota="NTC-Mampostería 9.4.1", nombre="rv_esc")

h.apartado("5. COMPRESIÓN EN LA CORONA (NTC-Mampostería 9.3.2.1)")
h.resultado("Resistencia de diseño a compresión, FR·f'm =", "20", "kg/cm²", "0.0", "frfm",
            nota="9.3.1.1: piedras naturales con mortero tipo I o II (al menos tipo II, f'j ≥ 75 kg/cm², 9.2.2.1)")
h.resultado("Área de la corona por metro, AT = t·100 =", f"{P}t*100", "cm²", "#,##0", "AT")
h.resultado("Factor por excentricidad, 1 − 2e/t ≥ 0 =", f"MAX(0,1-2*{P}e/{P}t)", None, "0.000", "fe")
h.resultado("Resistencia, PR = FR·f'm·AT·(1 − 2e/t)·factor =", f"{P}frfm*{P}AT*{P}fe*{P}fesb/1000", "t/m", "0.00", "PR", destacado=True,
            nota="Ec. 9.3.2.1")
h.revision("Revisión: Carga vertical en la corona, Pu ≤ PR", f"IF({P}PR>0,{P}Pu/{P}PR,99)", nota="NTC-Mampostería 9.3.2.1", nombre="rv_pr")
h.resultado("Aviso de esbeltez =", f'IF({P}esb>10,"La altura pasa de diez veces el espesor medio: considere la esbeltez como en 3.1.2 (9.3.2.1)","—")',
            nombre="av_esb", texto=True)

h.apartado("6. PRESIÓN SOBRE EL TERRENO (cargas factorizadas + peso propio)")
h.resultado("Carga vertical de diseño al desplante, Pu + FC·W =", f"{P}Pu+{P}FC*{P}W", "t/m", "0.000", "Qd")
h.resultado("Presión de diseño, q = (Pu + FC·W)/B =", f"{P}Qd/({P}B/100)", "t/m²", "0.00", "q", destacado=True,
            nota="Repartida en el ancho de la base, como el motor")
h.revision("Revisión: Capacidad de carga, q ≤ r", f"{P}q/{P}r", nota="NTC-Cimentaciones 3.4.2.1", nombre="rv_q")

h.apartado("7. CIMIENTO DE LINDERO: ESTABILIDAD A TORSIÓN (NTC-Mampostería 9.4.2 y 9.4.3)")
h.dato("Claro entre cimientos perpendiculares =", 5.5, "m", "0.00", "claro",
       nota="Entre ejes, menos el promedio de sus anchos medios (9.4.3); 0 = no se revisa con la tabla")
h.resultado("Presión de contacto de servicio, (P + W)/B =", f"({P}Ps+{P}W)/({P}B/100)", "t/m²", "0.00", "qs")
h.resultado("Claro máximo de la tabla 9.4.3 =", f"IF({P}qs<2,10,IF({P}qs<=2.5,9,IF({P}qs<=3,7.5,IF({P}qs<=4,6,IF({P}qs<=5,4.5,0)))))", "m", "0.0", "cmax",
            nota="Con más de 5 t/m² la tabla no da claro: hay que revisar la torsión (0)")
h.revision("Revisión: Claro entre cimientos perpendiculares ≤ máximo",
           f'IF(OR({P}tipo<>"LINDERO",{P}claro<=0),0,IF({P}cmax>0,{P}claro/{P}cmax,99))',
           nota="9.4.3 (N/A: cimiento central, o lindero sin claro)", nombre="rv_tor",
           estado=f'IF(OR({P}tipo<>"LINDERO",{P}claro<=0),"N/A",IF({{C}}<=1,"CUMPLE","NO CUMPLE"))')
h.resultado("Aviso de torsión =",
            f'IF(AND({P}tipo="LINDERO",{P}claro<=0),"Cimiento de lindero sin claro: revise su estabilidad a torsión (9.4.2) o ponga '
            f'cimientos perpendiculares a las separaciones de la tabla 9.4.3","—")', nombre="av_tor", texto=True)

h.apartado("8. DALA, CASTILLOS Y CRUCES (9.4.4, 9.4.5 y 4.1.16.5)")
h.nota("Sobre el cimiento va una dala de concreto reforzado, también sobre los cimientos perpendiculares (9.4.4). Los castillos se "
       "empotran en el cimiento no menos de 40 cm ni de Ldh, la longitud de desarrollo con doblez de la NTC-Concreto, y se rellenan "
       "con su concreto (9.4.4 y 4.1.16.5; hoja «6. Cadenas y Castillos»). En el diseño se descuenta el área que se pierde en los "
       "cruces de cimientos (9.4.5). La piedra cumple 9.2.1 (150 y 100 kg/cm², absorción de 4 % o menos) y el mortero es al menos "
       "tipo II (9.2.2.1).", alto=52)

h.apartado("9. CORTE TRANSVERSAL DEL CIMIENTO")
f_graf = h.fila
h.espacio(21)
h.nota("Dibujo a escala (cm), con los datos de arriba: cimiento de piedra, dala, arranque del muro y nivel de terreno (Df).")

h.apartado("10. TEXTOS DEL RESUMEN")
h.resultado("Texto cimiento =",
            f'"Cimiento "&IF({P}tipo="LINDERO","de lindero","central")&" de piedra braza: corona "&{fx(P + "t", 0)}&" cm · base "&'
            f'{fx(P + "B", 0)}&" cm · altura "&{fx(P + "H", 0)}&" cm · γ = "&{fx(P + "gm", 2)}&" t/m³"', nombre="tx_c", texto=True)
h.resultado("Texto escarpio =",
            f'"escarpio "&IF({P}pend>=99,"vertical",{fx(P + "pend", 2)}&" : 1")&" (mín. 1.5 : 1) · peso propio "&{fx(P + "W", 3)}&" t/m"',
            nombre="tx_e", texto=True)
h.resultado("Texto presión =", f'"q = "&{fx(P + "q", 2)}&" t/m² · r = "&{fx(P + "r", 2)}&" t/m²"', nombre="tx_q", texto=True)
h.resultado("Texto corona =", f'"Pu = "&{fx(P + "Pu", 2)}&" t/m · PR = "&{fx(P + "PR", 2)}&" t/m"', nombre="tx_p", texto=True)
h.finalizar()
lb.nombre(P + "estado", rango(HOJA, h._resumen[0], 3))
lb.nombre(P + "no_cumplen", rango(HOJA, h._resumen[1], 3))
for nm, r in list(lb.nombres):
    if nm.startswith(P + "rv_"):
        lb.nombre(nm + "_est", rango(HOJA, int(r.rsplit("$", 1)[1]), 4))

# ============================================================================= _CORTE
# Las coordenadas del corte (cm), desde el centro de la base: el cimiento (la corona centrada, o pegada al
# paramento vertical, a la izquierda, en uno de lindero), la dala y el arranque del muro sobre el centro de la
# corona, y el nivel de terreno a Df sobre el desplante. Los ejes van fijos de −125 a 125 y de −10 a 120 cm,
# con la proporción de la gráfica (≈ 2:1): así el escarpio se ve con su pendiente real.
s9 = es.xf(9, formato="0.0")
hc.poner(1, 1, "Coordenadas del corte del cimiento (cm), para la gráfica de la hoja CIMIENTO DE PIEDRA. No se imprime.",
         estilo=es.xf(9, True, relleno=RELLENO_APARTADO))
for j, e in enumerate(["Piedra x", "Piedra y", "Dala x", "Dala y", "Muro x", "Muro y", "Terreno x", "Terreno y"]):
    hc.poner(3, 1 + j, e, estilo=es.xf(9, True))
    hc.ancho(1 + j, 11)
izq = f'IF({P}tipo="LINDERO",-{P}B/2,-{P}t/2)'          # arista izquierda de la corona
der = f'IF({P}tipo="LINDERO",-{P}B/2+{P}t,{P}t/2)'      # arista derecha
xc = f'IF({P}tipo="LINDERO",-{P}B/2+{P}t/2,0)'          # centro de la corona
ytope = f"MAX({P}H+{P}hd+5,MIN({P}H+{P}hd+35,115))"
piedra = [(f"-{P}B/2", "0"), (f"{P}B/2", "0"), (der, f"{P}H"), (izq, f"{P}H"), (f"-{P}B/2", "0")]
dala = [(f"{xc}-{P}bd/2", f"{P}H"), (f"{xc}+{P}bd/2", f"{P}H"), (f"{xc}+{P}bd/2", f"{P}H+{P}hd"), (f"{xc}-{P}bd/2", f"{P}H+{P}hd"),
        (f"{xc}-{P}bd/2", f"{P}H")]
muro = [(f"{xc}-{P}tmu/2", f"{P}H+{P}hd"), (f"{xc}-{P}tmu/2", ytope), (f"{xc}+{P}tmu/2", ytope), (f"{xc}+{P}tmu/2", f"{P}H+{P}hd")]
terreno = [(f"-{P}B/2-35", f"{P}Df*100"), (f"{P}B/2+35", f"{P}Df*100")]
for c0, puntos in ((1, piedra), (3, dala), (5, muro), (7, terreno)):
    for i, (x, y) in enumerate(puntos):
        hc.poner(4 + i, c0, formula=x, estilo=s9)
        hc.poner(4 + i, c0 + 1, formula=y, estilo=s9)

g = h.h.grafica(Grafica("Corte transversal del cimiento (cm)", (f_graf, 2, f_graf + 20, 5), "cm", "cm",
                        x_min=-125, x_max=125, y_min=-10, y_max=120, formato_x="0", formato_y="0"))
g.serie("Cimiento de piedra", rango(CORTE, 4, 1, 8, 1), rango(CORTE, 4, 2, 8, 2), color=color("piedra"), ancho=2.25)
g.serie("Dala de concreto", rango(CORTE, 4, 3, 8, 3), rango(CORTE, 4, 4, 8, 4), color=color("concreto"), ancho=1.75)
g.serie("Muro", rango(CORTE, 4, 5, 7, 5), rango(CORTE, 4, 6, 7, 6), color=color("muro"), ancho=1.5)
g.serie("Nivel de terreno", rango(CORTE, 4, 7, 5, 7), rango(CORTE, 4, 8, 5, 8), color=color("terreno"), ancho=1.25)
hoja_colores(lb, list(PALETA_SD.values()))

if __name__ == "__main__":
    salida = sys.argv[1] if len(sys.argv) > 1 else SALIDA
    lb.guardar(salida)
    print("escrito", salida)
