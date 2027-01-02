#!/usr/bin/env python3
"""
ANÁLISIS DE CARGAS (NTC-CRITERIOS Y ACCIONES 2023): EL LIBRO DE EXCEL NUEVO, HECHO DESDE CERO

Escribe client/src/CadLink.App/Plantillas/Hojas/2. ANALISIS DE CARGAS - NTC 2023.xlsx. Lo pidió el usuario
(ronda 27): «rediséñame por completo el análisis de carga tanto para CadLink como para Excel, siento que no es
tan sencillo de entender, crea uno desde 0 para ambos y que se vea en la memoria bien claro».

El libro de antes («2. ANALISIS DE CARGAS.xlsm», con sus macros de Load Sets de ETABS) no se toca: sigue en
Plantillas/Hojas y las memorias que lo usan siguen igual. Este es otro libro, sin macros (.xlsx), con fórmulas
cortas y a la vista:

  DATOS        el proyecto, los factores de carga, la carga muerta adicional de 5.1.2 y la tabla de cargas vivas;
  LOSAS        un bloque por sistema de piso: sus capas (material de la lista y espesor), la carga muerta,
               las cargas vivas del destino y las cargas para el diseño;
  MUROS        un bloque por muro: sus capas, el peso por m² y la carga lineal por su altura;
  EQUIPOS      tinacos, calentadores y tanques: peso total y carga por área de apoyo;
  RESUMEN      lo que usan los otros programas (ETABS, el diseño de la losa), con NOMBRES DEFINIDOS estables
               (CM_ENTREPISO, CVMAX_AZOTEA...): la lista de nombres está en la misma hoja;
  MATERIALES   el catálogo de la empresa, las tablas 1.A y 1.B de la NTC-CyA 2023 y TUS MATERIALES, en una
               sola tabla: de ahí sale la lista de cada capa.

Cada bloque tiene su área de impresión (una hoja por sistema). Las celdas verdes son datos; lo demás, fórmulas.
No hay columnas ocultas ni celdas de ayuda: la lista de materiales es la columna B de MATERIALES.

CadLink lee el libro por sus nombres (CadLink.Memorias/Calculo/CargasNtc2023.cs): la vista de la hoja dibuja las
capas de cada sistema y la memoria (1.3 ANÁLISIS DE CARGAS) pone, por sistema, el dibujo de sus capas y su tabla,
y al final el resumen. TUS MATERIALES se llenan con tu base de materiales (BaseDeMateriales.cs, nombre MAT_TUYOS).

No se guarda ningún resultado: el libro pide a Excel recalcular al abrirse y, después de escribirlo,
tools/recalcular-libro guarda los que calcula el motor de CadLink (tiene que decir LISTO).

    python3 tools/hojas_ntc/analisis_cargas.py [SALIDA.xlsx]

Escrito desde cero para CadLink.
"""
import csv
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from libro import (AZUL, GRIS_DESC, GRIS_NOTA, RELLENO_DATO, RELLENO_TABLA, VERDE_DATO, Libro,  # noqa: E402
                   formato_con_unidad, rango, ref)

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SALIDA = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    REPO, "client", "src", "CadLink.App", "Plantillas", "Hojas", "2. ANALISIS DE CARGAS - NTC 2023.xlsx")
CSV_NTC = os.path.join(REPO, "tools", "datos", "materiales-ntc-cya.csv")

BLANCO = "FFFFFFFF"
AZUL_TITULO = "FF1F4E79"
RELLENO_TOTAL = "FFDDEBF7"
RELLENO_TUYO = "FFF2F8EE"

lb = Libro("Análisis de cargas (NTC-Criterios y Acciones 2023)")
es = lb.estilos

# ----------------------------------------------------------------------------- estilos
S_TITULO = es.xf(14, True, color=AZUL_TITULO, horizontal="left")
S_DESC = es.xf(9, cursiva=True, color=GRIS_DESC, vertical="top", ajustar=True)
S_BLOQUE = es.xf(12, True, color=BLANCO, relleno=AZUL_TITULO, horizontal="left", sangria=1)
S_APARTADO = es.xf(10, True, relleno="FFD9D9D9", horizontal="left", sangria=1)
S_ETIQUETA = es.xf(10, ajustar=True, sangria=1)
S_ETIQUETA_TOTAL = es.xf(10, True, color=AZUL, relleno=RELLENO_TOTAL, sangria=1)
S_NOTA = es.xf(8, cursiva=True, color=GRIS_NOTA, ajustar=True)
S_GUIA = es.xf(9, cursiva=True, color=GRIS_DESC, ajustar=True, sangria=1)
S_ENC = es.xf(9, True, relleno=RELLENO_TABLA, borde="fino", horizontal="center", ajustar=True)
S_TEXTO_T = es.xf(9, borde="fino", formato="@", horizontal="left", sangria=1)
S_TEXTO_DATO = es.xf(10, True, color=VERDE_DATO, relleno=RELLENO_DATO, formato="@", horizontal="left", sangria=1)


def s_dato(formato="0.00", unidad=None, tabla=False, horizontal="center"):
    return es.xf(9 if tabla else 10, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino" if tabla else None,
                 formato=formato_con_unidad(formato, unidad), horizontal=horizontal, sangria=0 if horizontal == "center" else 1)


def s_resultado(formato="#,##0.00", unidad=None, tabla=False, total=False, horizontal="center"):
    if total:
        return es.xf(11, True, color=AZUL, relleno=RELLENO_TOTAL, formato=formato_con_unidad(formato, unidad), horizontal=horizontal)
    return es.xf(9 if tabla else 10, borde="fino" if tabla else None, formato=formato_con_unidad(formato, unidad), horizontal=horizontal)


def nombre(n, hoja, fila, col, fila2=None, col2=None):
    lb.nombre(n, rango(hoja, fila, col, fila2, col2))
    return n


def cabeza(h, titulo, descripcion, ultima_col):
    """El título de la hoja (renglón 1) y la explicación (renglón 2), de B a la última columna."""
    h.poner(1, 2, titulo, estilo=S_TITULO)
    h.combinar(1, 2, 1, ultima_col)
    h.alto(1, 24)
    h.poner(2, 2, descripcion, estilo=S_DESC)
    h.combinar(2, 2, 2, ultima_col)
    h.alto(2, 50)


def renglon_resultado(h, f, etiqueta, formula, unidad="kg/m²", nota=None, total=False, formato="#,##0.00"):
    h.poner(f, 2, etiqueta, estilo=S_ETIQUETA_TOTAL if total else S_ETIQUETA)
    if total:
        for c in (3, 4):
            h.poner(f, c, None, estilo=S_ETIQUETA_TOTAL)
    h.poner(f, 5, formula=formula, estilo=s_resultado(formato, unidad, total=total))
    if nota is not None:
        if isinstance(nota, tuple):
            h.poner(f, 7, formula=nota[0], estilo=S_NOTA)
        else:
            h.poner(f, 7, nota, estilo=S_NOTA)
    h.alto(f, 17)


# ============================================================================= MATERIALES

MAT = "MATERIALES"
M_ENC = 6
M1 = 7
TUYOS = 40

# El catálogo de la empresa (la hoja MATERIALES del libro de antes), en t/m³ o kg/m². «ETABS»: es la losa o el
# concreto estructural, cuyo peso propio calcula ETABS (no va en la carga muerta que se le asigna).
CATALOGO = [
    # material, unidad, valor, por cada (cm), peso propio, nota
    ("Losa de concreto", "t/m³", 2.4, None, "SI", "Concreto reforzado de la losa (peso propio)"),
    ("Capa de compresión", "t/m³", 2.4, None, "SI", "De la losa de vigueta y bovedilla (peso propio)"),
    ("Concreto en losacero", "t/m³", 2.4, None, "SI", "Peso propio"),
    ("Concreto (estructural, otro)", "t/m³", 2.4, None, "SI", "Peso propio"),
    ("Loseta", "t/m³", 2.6, None, "NO", ""),
    ("Mortero", "t/m³", 2.2, None, "NO", ""),
    ("Mortero cemento-arena", "t/m³", 2.1, None, "NO", ""),
    ("Junta (mortero de pegado)", "t/m³", 1.8, None, "NO", ""),
    ("Aplanado de mortero", "t/m³", 1.8, None, "NO", ""),
    ("Aplanado de yeso", "t/m³", 1.8, None, "NO", ""),
    ("Entortado de mortero", "t/m³", 2.0, None, "NO", ""),
    ("Firme de concreto", "t/m³", 2.2, None, "NO", ""),
    ("Pendiente con concreto fluido", "t/m³", 2.1, None, "NO", ""),
    ("Impermeabilizante", "t/m³", 1.25, None, "NO", ""),
    ("Relleno", "t/m³", 1.6, None, "NO", ""),
    ("Relleno de tepetzil", "t/m³", 1.2, None, "NO", ""),
    ("Relleno de tezontle", "t/m³", 1.3, None, "NO", ""),
    ("Bóveda (tabique)", "t/m³", 1.7, None, "NO", ""),
    ("Escalón (espesor promedio = peralte/2)", "t/m³", 2.4, None, "NO", "Espesor = peralte / 2"),
    ("Tabique rojo recocido", "t/m³", 1.5, None, "NO", "NTC-CyA 2023, tabla 1.A: tabique macizo hecho a mano, 1.3 a 1.5"),
    ("Bovedilla de Tepezil", "kg/m²", 145, None, "NO", ""),
    ("Calentador solar", "kg/m²", 31, None, "NO", "Mejor en la hoja EQUIPOS, con su peso y su área"),
    ("Carga debido a barandal e instalaciones", "kg/m²", 15, None, "NO", ""),
    ("Durock", "kg/m²", 12, None, "NO", ""),
    ("Falso plafón", "kg/m²", 10, None, "NO", ""),
    ("Instalaciones", "kg/m²", 20, None, "NO", ""),
    ("Lámina de losacero", "kg/m²", 9.54, None, "NO", ""),
    ("Maceta", "kg/m²", 50, None, "NO", ""),
    ("Piso de goma para gimnasio", "kg/m²", 20, None, "NO", ""),
    ("Plafón", "kg/m²", 20, None, "NO", ""),
    ("Plafón de tablaroca", "kg/m²", 12, None, "NO", ""),
    ("Sobrecarga (Muros divisorios)", "kg/m²", 91.47, None, "NO", "Muros divisorios repartidos en la losa"),
    ("Sobrepeso", "kg/m²", 40, None, "NO", ""),
    ("Tanque de gas", "kg/m²", 8.85, None, "NO", "Mejor en la hoja EQUIPOS, con su peso y su área"),
]

ntc = list(csv.DictReader(open(CSV_NTC, encoding="utf-8"), delimiter=";"))
if len(ntc) < 150:
    raise SystemExit(f"{CSV_NTC}: {len(ntc)} materiales, se esperaban 195")


def numero(t):
    t = (t or "").strip()
    return float(t) if t else None


def nota_ntc(r):
    n = r["nota"].strip()
    if r["grupo"] == "Recubrimientos" and r["tabla"] == "1.A":
        return "Peso por área (kg/m²): en la tabla 1.A va junto a los pesos volumétricos"
    if n.startswith("Peso por m2 de muro"):
        return "Peso por m² de muro, de ese espesor"
    if r["por_espesor_cm"]:
        x = r["por_espesor_cm"]
        pulg = {"2.54": '1"', "0.32": '1/8"'}.get(x)
        return f"Por cada {x} cm" + (f" ({pulg})" if pulg else "") + " de espesor"
    return n


hm = lb.hoja(MAT)
hm.horizontal = True
hm.congelar = M_ENC
hm.color_pestana = "FFBF8F00"
for c, w in ((1, 2), (2, 46), (3, 24), (4, 18), (5, 8), (6, 9), (7, 9), (8, 9), (9, 10), (10, 12), (11, 12), (12, 12), (13, 24),
             (14, 40), (15, 11), (16, 2)):
    hm.ancho(c, w)
cabeza(hm, "MATERIALES: CATÁLOGO DE LA EMPRESA, NTC-CRITERIOS Y ACCIONES 2023 (TABLAS 1.A Y 1.B) Y TUS MATERIALES",
       "De esta tabla sale la lista de Material de cada capa (LOSAS y MUROS). En t/m³ la capa pesa espesor × peso volumétrico; en kg/m² "
       "pesa el valor, sin espesor; «por cada x cm», valor × espesor / x. Cuando la NTC da un intervalo se usa el MÁXIMO (el más "
       "desfavorable para la carga muerta). Los últimos 40 renglones (en verde) son TUS MATERIALES: escribe ahí los tuyos; si uno se "
       "llama como otro de arriba, manda el tuyo. CadLink los guarda en tu base y los pone en tus libros de cargas siguientes. "
       "«Peso propio» = SI en el concreto de la losa: ese peso lo calcula ETABS.", 15)
hm.poner(3, 2, "Valor de diseño de la tabla de la NTC =", estilo=S_ETIQUETA)
hm.poner(3, 3, "MÁXIMO", estilo=S_TEXTO_DATO)
hm.lista(3, 3, ["MÁXIMO", "MÍNIMO"])
hm.poner(3, 4, "MÍNIMO solo para revisar volteo, flotación o succión por viento: la NTC-CyA pide el valor mínimo probable cuando una "
               "carga muerta menor es más desfavorable.", estilo=S_NOTA)
hm.combinar(3, 4, 3, 15)
hm.alto(3, 26)
nombre("MAT_VALOR", MAT, 3, 3)
ENC_M = ["Material", "Grupo", "Subgrupo", "Unidad", "Mínimo", "Máximo", "Por cada (cm)", "Valor de diseño", "Tipo",
         "Peso vol. (kg/m³)", "Carga fija (kg/m²)", "Fuente", "Nota", "Peso propio (ETABS)"]
for i, e in enumerate(ENC_M):
    hm.poner(M_ENC, 2 + i, e, estilo=S_ENC)
hm.alto(M_ENC, 30)

s_txt = S_TEXTO_T
s_num = es.xf(9, borde="fino", formato="General", horizontal="center")
s_num1 = es.xf(9, borde="fino", formato="#,##0.##", horizontal="center")
s_dtxt = es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato="@", horizontal="left", sangria=1)
s_dnum = es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato="General", horizontal="center")


def formulas_material(f):
    """Valor de diseño, tipo, peso volumétrico y carga fija de un renglón de MATERIALES: fórmulas cortas."""
    hm.poner(f, 9, formula=f'IF(COUNT(F{f}:G{f})=0,"",IF(MAT_VALOR="MÍNIMO",MIN(F{f}:G{f}),MAX(F{f}:G{f})))', estilo=s_num)
    hm.poner(f, 10, formula=f'IF(I{f}="","",IF(AND(LEFT(E{f},1)="k",N(H{f})=0),"CARGA FIJA","ESPESOR"))', estilo=s_num)
    hm.poner(f, 11, formula=f'IF(J{f}<>"ESPESOR","",IF(LEFT(E{f},1)="t",I{f}*1000,I{f}*100/H{f}))', estilo=s_num1)
    hm.poner(f, 12, formula=f'IF(J{f}="CARGA FIJA",I{f},"")', estilo=s_num1)


f = M1
for (m, u, v, x, pp, nt) in CATALOGO:
    hm.poner(f, 2, m, estilo=s_txt)
    hm.poner(f, 3, "Catálogo de la empresa", estilo=s_txt)
    hm.poner(f, 4, None, estilo=s_txt)
    hm.poner(f, 5, u, estilo=s_num)
    hm.poner(f, 6, v, estilo=s_num)
    hm.poner(f, 7, v, estilo=s_num)
    hm.poner(f, 8, x, estilo=s_num)
    formulas_material(f)
    hm.poner(f, 13, "Catálogo de la empresa", estilo=s_txt)
    hm.poner(f, 14, nt, estilo=s_txt)
    hm.poner(f, 15, pp, estilo=s_num)
    f += 1
for r in ntc:
    hm.poner(f, 2, r["material"], estilo=s_txt)
    hm.poner(f, 3, r["grupo"], estilo=s_txt)
    hm.poner(f, 4, r["subgrupo"] or None, estilo=s_txt)
    hm.poner(f, 5, "t/m³" if r["unidad"] == "t/m3" else "kg/m²", estilo=s_num)
    hm.poner(f, 6, numero(r["minimo"]), estilo=s_num)
    hm.poner(f, 7, numero(r["maximo"]), estilo=s_num)
    hm.poner(f, 8, numero(r["por_espesor_cm"]), estilo=s_num)
    formulas_material(f)
    hm.poner(f, 13, f"NTC-CyA 2023, tabla {r['tabla']}", estilo=s_txt)
    hm.poner(f, 14, nota_ntc(r), estilo=s_txt)
    hm.poner(f, 15, "NO", estilo=s_num)
    f += 1
T1 = f
for k in range(TUYOS):
    for c in (2, 3, 4, 14):
        hm.poner(f, c, None, estilo=s_dtxt)
    for c in (5, 6, 7, 8, 15):
        hm.poner(f, c, None, estilo=s_dnum)
    formulas_material(f)
    hm.poner(f, 13, formula=f'IF(LEN(B{f})=0,"","Tus materiales")', estilo=s_txt)
    f += 1
TN = f - 1
hm.listas.append((f"E{T1}:E{TN}", '"t/m³,kg/m²"', None))
hm.listas.append((f"O{T1}:O{TN}", '"SI,NO"', None))
nombre("MAT_TODOS", MAT, M1, 2, TN, 15)
nombre("MAT_TUYOS", MAT, T1, 2, TN, 15)
nombre("MAT_LISTA", MAT, M1, 2, TN, 2)
hm.area_impresion = [(1, 1, TN, 16)]
hm.filas_titulo = (M_ENC, M_ENC)

# ============================================================================= DATOS

DAT = "DATOS"
hd = lb.hoja(DAT)
hd.horizontal = False
hd.color_pestana = "FF1F4E79"
for c, w in ((1, 2), (2, 52), (3, 13), (4, 13), (5, 13), (6, 13), (7, 38), (8, 2)):
    hd.ancho(c, w)
cabeza(hd, "ANÁLISIS DE CARGAS (NTC-CRITERIOS Y ACCIONES 2023)",
       "Cómo se usa: 1) aquí, el proyecto y su grupo; 2) en LOSAS, las capas de cada sistema de piso (el material de la lista y su "
       "espesor) y su destino; 3) en MUROS, las capas y la altura de cada muro; 4) en EQUIPOS, los tinacos y equipos. RESUMEN junta las "
       "cargas que usan ETABS y el diseño de las losas. Celdas verdes = datos; lo demás se calcula. Unidades: kg, m.", 7)
nombre("CARGAS_NTC2023", DAT, 1, 2)


def apartado(h, f, texto, hasta):
    h.poner(f, 2, texto, estilo=S_APARTADO)
    h.combinar(f, 2, f, hasta)
    h.alto(f, 19)


apartado(hd, 4, "1. PROYECTO", 7)
hd.poner(5, 2, "Proyecto =", estilo=S_ETIQUETA)
hd.poner(5, 3, "CASA HABITACIÓN", estilo=S_TEXTO_DATO)
hd.combinar(5, 3, 5, 6)
nombre("PROYECTO", DAT, 5, 3)
hd.poner(6, 2, "Ubicación =", estilo=S_ETIQUETA)
hd.poner(6, 3, "Ciudad de México", estilo=S_TEXTO_DATO)
hd.combinar(6, 3, 6, 6)
hd.poner(7, 2, "Grupo de la construcción =", estilo=S_ETIQUETA)
hd.poner(7, 3, "B", estilo=s_dato("@"))
hd.lista(7, 3, ["A", "B"])
hd.poner(7, 7, "A: hospitales, escuelas, estadios...; B: casas, oficinas, comercios", estilo=S_NOTA)
nombre("GRUPO", DAT, 7, 3)
hd.poner(8, 2, "Factor de carga de la carga muerta, FcM =", estilo=S_ETIQUETA)
hd.poner(8, 3, formula='IF(GRUPO="A",1.5,1.3)', estilo=s_resultado("0.0#", horizontal="center"))
hd.poner(8, 7, "NTC-CyA 2023, 3.4: 1.3 (grupo B) o 1.5 (grupo A)", estilo=S_NOTA)
nombre("FC_CM", DAT, 8, 3)
hd.poner(9, 2, "Factor de carga de la carga viva, FcV =", estilo=S_ETIQUETA)
hd.poner(9, 3, formula='IF(GRUPO="A",1.7,1.5)', estilo=s_resultado("0.0#", horizontal="center"))
hd.poner(9, 7, "NTC-CyA 2023, 3.4: 1.5 (grupo B) o 1.7 (grupo A)", estilo=S_NOTA)
nombre("FC_CV", DAT, 9, 3)
hd.poner(10, 2, "Factor de carga con sismo o viento, Fc =", estilo=S_ETIQUETA)
hd.poner(10, 3, 1.1, estilo=s_dato("0.0#"))
hd.poner(10, 7, "NTC-CyA 2023, 3.4: 1.1 en las combinaciones con acciones accidentales", estilo=S_NOTA)
nombre("FC_ACC", DAT, 10, 3)

apartado(hd, 12, "2. CARGA MUERTA ADICIONAL DE LAS LOSAS (NTC-CyA 2023, 5.1.2)", 7)
hd.poner(13, 2, "Losa de concreto colada en el lugar =", estilo=S_ETIQUETA)
hd.poner(13, 3, 20, estilo=s_dato("0", "kg/m²"))
hd.poner(13, 7, "0.2 kN/m² (20 kg/m²) sobre su peso calculado", estilo=S_NOTA)
nombre("ADIC_LOSA", DAT, 13, 3)
hd.poner(14, 2, "Capa de mortero sobre la losa =", estilo=S_ETIQUETA)
hd.poner(14, 3, 20, estilo=s_dato("0", "kg/m²"))
hd.poner(14, 7, "Otros 0.2 kN/m² (20 kg/m²): 0.4 kN/m² (40 kg/m²) en total", estilo=S_NOTA)
nombre("ADIC_MORTERO", DAT, 14, 3)

apartado(hd, 16, "3. CARGAS VIVAS UNITARIAS (NTC-CyA 2023, tabla 6.1.1)", 7)
D_ENC = 17
for i, e in enumerate(["Destino", "W, media (kg/m²)", "Wa, instantánea (kg/m²)", "Wm, máxima (kg/m²)", "Wm (kN/m²)", "Nota"]):
    hd.poner(D_ENC, 2 + i, e, estilo=S_ENC)
hd.alto(D_ENC, 30)
DESTINOS = [
    ("Habitación (casas, departamentos, hoteles, hospitales)", 80, 100, 190, ""),
    ("Oficinas, despachos y laboratorios", 100, 180, 250, ""),
    ("Aulas", 100, 180, 250, ""),
    ("Comunicación para peatones (pasillos, escaleras, rampas)", 40, 150, 350, ""),
    ("Estadios y lugares de reunión sin asientos", 40, 350, 450, ""),
    ("Otros lugares de reunión (gimnasios, templos, restaurantes)", 40, 250, 350, ""),
    ("Comercios, fábricas y bodegas", None, None, None, "Escribe Wm, Wa y W según el uso (W = 0.8 Wm, Wa = 0.9 Wm)"),
    ("Azotea con pendiente ≤ 5%", 15, 70, 100, ""),
    ("Azotea con pendiente de 6 a 10%", 10, 30, 60, ""),
    ("Azotea con pendiente de 11 a 20%", 5, 20, 40, ""),
    ("Azotea con pendiente > 20%", 5, 20, 30, ""),
    ("Volados en vía pública (marquesinas, balcones)", 15, 70, 300, ""),
    ("Garajes y estacionamientos (automóviles)", 40, 100, 250, ""),
]
s_dtab = s_dato("#,##0", tabla=True)
s_rtab = s_resultado("0.00", tabla=True)
D1 = D_ENC + 1
for i, (d, w, wa, wm, nt) in enumerate(DESTINOS):
    f = D1 + i
    hd.poner(f, 2, d, estilo=S_TEXTO_T)
    hd.poner(f, 3, w, estilo=s_dtab)
    hd.poner(f, 4, wa, estilo=s_dtab)
    hd.poner(f, 5, wm, estilo=s_dtab)
    hd.poner(f, 6, formula=f"E{f}*0.00980665", estilo=s_rtab)
    hd.poner(f, 7, nt or None, estilo=es.xf(8, cursiva=True, color=GRIS_NOTA, borde="fino", ajustar=True))
DN = D1 + len(DESTINOS) - 1
nombre("CV_DESTINOS", DAT, D1, 2, DN, 2)
nombre("CV_TABLA", DAT, D1, 2, DN, 5)
hd.poner(DN + 1, 2, "Wm: carga viva máxima, para el diseño por cargas gravitacionales y los hundimientos; Wa: instantánea, para el "
                    "diseño por sismo y viento; W: media, para los asentamientos y las deformaciones diferidas.", estilo=S_GUIA)
hd.combinar(DN + 1, 2, DN + 1, 7)
hd.alto(DN + 1, 28)
hd.area_impresion = [(1, 1, DN + 1, 8)]

# ============================================================================= EQUIPOS (antes que LOSAS: las losas lo leen)

EQ = "EQUIPOS"
he = lb.hoja(EQ)
he.horizontal = True
he.color_pestana = "FF548235"
for c, w in ((1, 2), (2, 11), (3, 36), (4, 11), (5, 14), (6, 14), (7, 14), (8, 14), (9, 40), (10, 2)):
    he.ancho(c, w)
cabeza(he, "TINACOS Y EQUIPOS (CARGA CONCENTRADA Y CARGA POR ÁREA)",
       "Cada equipo con su peso lleno y el área donde se apoya: la carga por área (peso total / área) se suma a la carga muerta de la "
       "losa que lo lleva (en LOSAS, «Tinaco o equipo sobre la losa»). El peso total sirve como carga concentrada.", 9)
apartado(he, 4, "1. EQUIPOS", 9)
E_ENC = 5
for i, e in enumerate(["Clave", "Equipo", "Cantidad", "Peso c/u, lleno (kg)", "Peso total (kg)", "Área de apoyo (m²)", "Carga por área (kg/m²)", "Nota"]):
    he.poner(E_ENC, 2 + i, e, estilo=S_ENC)
he.alto(E_ENC, 30)
EQUIPOS = [
    ("Tinaco de 1 100 L (lleno)", 2, 1125, 9.76, "1 100 kg de agua + 25 kg del tinaco"),
    ("Calentador solar (lleno)", 1, 200, 6.45, ""),
    ("Tanque de gas estacionario (lleno)", 0, 300, 1.0, "Cantidad 0: no hay"),
    ("Equipo 4", 0, 0, 1.0, ""),
]
E1 = E_ENC + 1
s_dtab0 = s_dato("#,##0", tabla=True)
s_dtab2 = s_dato("#,##0.00", tabla=True)
for i, (n, q, p, a, nt) in enumerate(EQUIPOS):
    f = E1 + i
    k = i + 1
    he.poner(f, 2, f"EQUIPO {k}", estilo=es.xf(9, True, borde="fino", horizontal="center"))
    he.poner(f, 3, n, estilo=s_dtxt)
    he.poner(f, 4, q, estilo=s_dtab0)
    he.poner(f, 5, p, estilo=s_dtab0)
    he.poner(f, 6, formula=f"D{f}*E{f}", estilo=s_resultado("#,##0", tabla=True))
    he.poner(f, 7, a, estilo=s_dtab2)
    he.poner(f, 8, formula=f"IF(N(G{f})>0,F{f}/G{f},0)", estilo=s_resultado("#,##0.00", tabla=True))
    he.poner(f, 9, nt or None, estilo=es.xf(8, cursiva=True, color=GRIS_NOTA, borde="fino", ajustar=True))
EN = E1 + len(EQUIPOS) - 1
nombre("EQ_CLAVES", EQ, E1, 2, EN, 2)
nombre("EQ_NOMBRES", EQ, E1, 3, EN, 3)
nombre("EQ_TOTALES", EQ, E1, 6, EN, 6)
nombre("EQ_CARGAS", EQ, E1, 8, EN, 8)
nombre("EQ_TABLA", EQ, E1, 2, EN, 8)
he.area_impresion = [(1, 1, EN, 10)]

# ============================================================================= LOSAS

LOS = "LOSAS"
hl = lb.hoja(LOS)
hl.horizontal = False
hl.color_pestana = "FF2E75B6"
for c, w in ((1, 2), (2, 44), (3, 12), (4, 14), (5, 16), (6, 11), (7, 40), (8, 2)):
    hl.ancho(c, w)
cabeza(hl, "LOSAS: CARGA MUERTA Y CARGA VIVA DE CADA SISTEMA DE PISO",
       "Un bloque por sistema. Escribe las capas de arriba hacia abajo: el material de la lista (hoja MATERIALES) y su espesor en metros; "
       "las cargas fijas (instalaciones, plafón) van sin espesor. La carga muerta adicional de 5.1.2 y el tinaco o equipo se suman aparte. "
       "El peso propio de la losa (Peso propio = SI) lo calcula ETABS: por eso sale también la carga muerta sin él.", 7)

CAPAS = 8
LOSAS = [
    # clave, título, nombre, destino, capas (material, espesor), equipo, ¿colada en el lugar?, ¿mortero?
    ("ENTREPISO", "LOSA DE ENTREPISO", "Entrepiso", DESTINOS[0][0],
     [("Loseta", 0.02), ("Mortero", 0.02), ("Losa de concreto", 0.10), ("Aplanado de yeso", 0.02), ("Instalaciones", None), ("Plafón", None)],
     "NINGUNO", "SI", "SI"),
    ("BANOS", "LOSA DE BAÑOS DE ENTREPISO", "Baños de entrepiso", DESTINOS[0][0],
     [("Loseta", 0.02), ("Junta (mortero de pegado)", 0.02), ("Firme de concreto", 0.05), ("Relleno de tepetzil", 0.15),
      ("Losa de concreto", 0.10), ("Instalaciones", None), ("Plafón", None)],
     "NINGUNO", "SI", "SI"),
    ("ESCALERA", "RAMPA DE ESCALERA", "Escaleras", DESTINOS[3][0],
     [("Loseta", 0.02), ("Junta (mortero de pegado)", 0.015), ("Escalón (espesor promedio = peralte/2)", 0.085), ("Losa de concreto", 0.10),
      ("Aplanado de mortero", 0.015), ("Carga debido a barandal e instalaciones", None)],
     "NINGUNO", "SI", "SI"),
    ("AZOTEA", "LOSA DE AZOTEA", "Azotea", DESTINOS[7][0],
     [("Impermeabilizante", 0.005), ("Pendiente con concreto fluido", 0.04), ("Losa de concreto", 0.10), ("Aplanado de yeso", 0.02),
      ("Plafón", None), ("Instalaciones", None)],
     "NINGUNO", "SI", "SI"),
    ("AZOTEA_TINACO", "LOSA DE AZOTEA CON TINACO", "Azotea con tinaco", DESTINOS[7][0],
     [("Impermeabilizante", 0.005), ("Pendiente con concreto fluido", 0.02), ("Losa de concreto", 0.10), ("Aplanado de yeso", 0.02),
      ("Instalaciones", None)],
     "EQUIPO 1", "SI", "SI"),
    # Los dos sistemas de piso del libro de antes que no son losa maciza (vigueta y bovedilla, losacero), con sus capas de siempre.
    ("VIGUETA", "LOSA DE VIGUETA Y BOVEDILLA", "Entrepiso de vigueta y bovedilla", DESTINOS[0][0],
     [("Loseta", 0.015), ("Mortero", 0.015), ("Capa de compresión", 0.05), ("Bovedilla de Tepezil", None), ("Aplanado de yeso", 0.015),
      ("Instalaciones", None)],
     "NINGUNO", "SI", "SI"),
    ("LOSACERO", "LOSACERO", "Entrepiso de losacero", DESTINOS[0][0],
     [("Durock", None), ("Loseta", 0.02), ("Mortero", 0.02), ("Concreto en losacero", 0.05), ("Lámina de losacero", None), ("Plafón", None),
      ("Instalaciones", None)],
     "NINGUNO", "SI", "SI"),
]
ALTO_LOSA = 27
L0 = 4
s_mat = es.xf(9, True, color=VERDE_DATO, relleno=RELLENO_DATO, borde="fino", formato="@", horizontal="left", sangria=1)
s_esp = s_dato("0.000", tabla=True)
s_gam = s_resultado("#,##0", tabla=True)
s_car = s_resultado("#,##0.00", tabla=True)
s_pp = es.xf(9, borde="fino", horizontal="center")
s_nota_t = es.xf(8, cursiva=True, color=GRIS_NOTA, borde="fino", ajustar=True)
AVISO_MAT = ("Material que no está en la lista", "Ese material no está en la hoja MATERIALES: su capa pesa 0. Agrégalo en TUS MATERIALES "
             "(al final de MATERIALES) con su peso volumétrico o su carga.")


def tabla_de_capas(h, f, n, columnas_pp=True):
    """El encabezado y los renglones de capas desde el renglón f. Devuelve (primer renglón, último)."""
    encs = ["Material", "Espesor (m)", "Peso vol. (kg/m³)", "Carga (kg/m²)"] + (["Peso propio"] if columnas_pp else [None]) + ["Nota"]
    for i, e in enumerate(encs):
        if e:
            h.poner(f, 2 + i, e, estilo=S_ENC)
    h.alto(f, 28)
    a = f + 1
    for k in range(n):
        r = a + k
        h.poner(r, 2, None, estilo=s_mat)
        h.lista_de_rango(r, 2, "MAT_LISTA", AVISO_MAT)
        h.poner(r, 3, None, estilo=s_esp)
        h.poner(r, 4, formula=f'IF(B{r}="","",IFERROR(VLOOKUP(B{r},MAT_TUYOS,10,FALSE),IFERROR(VLOOKUP(B{r},MAT_TODOS,10,FALSE),"")))', estilo=s_gam)
        h.poner(r, 5, formula=f'IF(B{r}="","",IF(ISNUMBER(D{r}),N(C{r})*D{r},'
                                f'N(IFERROR(VLOOKUP(B{r},MAT_TUYOS,11,FALSE),IFERROR(VLOOKUP(B{r},MAT_TODOS,11,FALSE),0)))))', estilo=s_car)
        if columnas_pp:
            h.poner(r, 6, formula=f'IF(B{r}="","",IF(IFERROR(VLOOKUP(B{r},MAT_TUYOS,14,FALSE),IFERROR(VLOOKUP(B{r},MAT_TODOS,14,FALSE),"NO"))="SI","SI","NO"))',
                    estilo=s_pp)
        h.poner(r, 7, formula=f'IF(B{r}="","",IF(ISNA(MATCH(B{r},MAT_LISTA,0)),"No está en MATERIALES: pesa 0",""))', estilo=s_nota_t)
        h.alto(r, 16)
    return a, a + n - 1


def usar_fila(h, hoja, f, clave, valor="SI"):
    """«¿Sale en la memoria y en el resumen?»: SI o NO (un sistema que el proyecto no tiene)."""
    h.poner(f, 2, "¿Lo tiene el proyecto? (sale en la memoria) =", estilo=S_ETIQUETA)
    h.poner(f, 3, valor, estilo=s_dato("@"))
    h.lista(f, 3, ["SI", "NO"])
    h.poner(f, 7, "NO: el bloque sigue calculando, pero no sale en la memoria", estilo=S_NOTA)
    h.alto(f, 17)
    nombre(f"USAR_{clave}", hoja, f, 3)


def poner_capas(h, a, capas):
    for k, (m, e) in enumerate(capas):
        h.poner(a + k, 2, m, estilo=s_mat)
        h.poner(a + k, 3, e, estilo=s_esp)


BLOQUES_LOSA = {}
for i, (clave, titulo, nom, dest, capas, equipo, colada, mortero) in enumerate(LOSAS):
    r = L0 + i * ALTO_LOSA
    hl.poner(r, 2, f"{i + 1}. {titulo}", estilo=S_BLOQUE)
    hl.combinar(r, 2, r, 7)
    hl.alto(r, 22)
    nombre(f"TITULO_{clave}", LOS, r, 2)
    hl.poner(r + 1, 2, "Nombre en el resumen y en la memoria =", estilo=S_ETIQUETA)
    hl.poner(r + 1, 3, nom, estilo=S_TEXTO_DATO)
    hl.combinar(r + 1, 3, r + 1, 5)
    nombre(f"BLQ_NOMBRE_{clave}", LOS, r + 1, 3)
    usar_fila(hl, LOS, r + 2, clave)
    hl.poner(r + 3, 2, "Destino (carga viva, tabla 6.1.1) =", estilo=S_ETIQUETA)
    hl.poner(r + 3, 3, dest, estilo=S_TEXTO_DATO)
    hl.combinar(r + 3, 3, r + 3, 7)
    hl.lista_de_rango(r + 3, 3, "CV_DESTINOS")
    nombre(f"DESTINO_{clave}", LOS, r + 3, 3)
    a, b = tabla_de_capas(hl, r + 4, CAPAS)
    poner_capas(hl, a, capas)
    nombre(f"CAPAS_{clave}", LOS, a, 2, b, 6)
    f = b + 1
    renglon_resultado(hl, f, "Peso de las capas, Σ =", f"SUM(E{a}:E{b})", nota="Suma de la columna Carga")
    nombre(f"SUMA_{clave}", LOS, f, 5)
    fe = f + 1
    hl.poner(fe, 2, "Tinaco o equipo sobre la losa (hoja EQUIPOS) =", estilo=S_ETIQUETA)
    hl.poner(fe, 3, equipo, estilo=s_dato("@"))
    hl.combinar(fe, 3, fe, 4)
    hl.lista(fe, 3, ["NINGUNO", "EQUIPO 1", "EQUIPO 2", "EQUIPO 3", "EQUIPO 4"])
    hl.poner(fe, 5, formula=f'IF(C{fe}="NINGUNO",0,IFERROR(INDEX(EQ_CARGAS,MATCH(C{fe},EQ_CLAVES,0)),0))', estilo=s_resultado(unidad="kg/m²"))
    hl.poner(fe, 7, formula=f'IF(C{fe}="NINGUNO","",IFERROR(INDEX(EQ_NOMBRES,MATCH(C{fe},EQ_CLAVES,0))&": peso total / área de apoyo",""))', estilo=S_NOTA)
    hl.alto(fe, 17)
    nombre(f"EQUIPO_{clave}", LOS, fe, 2, fe, 7)
    fa = fe + 1
    hl.poner(fa, 2, "Adicional: losa colada en el lugar (5.1.2) =", estilo=S_ETIQUETA)
    hl.poner(fa, 3, colada, estilo=s_dato("@"))
    hl.lista(fa, 3, ["SI", "NO"])
    hl.poner(fa, 5, formula=f'IF(C{fa}="SI",ADIC_LOSA,0)', estilo=s_resultado(unidad="kg/m²"))
    hl.poner(fa, 7, "NTC-CyA 2023, 5.1.2: 0.2 kN/m² (20 kg/m²)", estilo=S_NOTA)
    hl.alto(fa, 17)
    fm = fa + 1
    hl.poner(fm, 2, "Adicional: capa de mortero sobre la losa (5.1.2) =", estilo=S_ETIQUETA)
    hl.poner(fm, 3, mortero, estilo=s_dato("@"))
    hl.lista(fm, 3, ["SI", "NO"])
    hl.poner(fm, 5, formula=f'IF(C{fm}="SI",ADIC_MORTERO,0)', estilo=s_resultado(unidad="kg/m²"))
    hl.poner(fm, 7, "NTC-CyA 2023, 5.1.2: otros 0.2 kN/m² (20 kg/m²)", estilo=S_NOTA)
    hl.alto(fm, 17)
    nombre(f"ADIC_{clave}", LOS, fa, 2, fm, 5)
    fc = fm + 1
    renglon_resultado(hl, fc, "CARGA MUERTA TOTAL, CM =", f"E{f}+E{fe}+E{fa}+E{fm}", nota="Σ capas + equipo + adicionales (con el peso propio)", total=True)
    fp = fc + 1
    renglon_resultado(hl, fp, "Peso propio de la losa (lo calcula ETABS) =", f'SUMIF(F{a}:F{b},"SI",E{a}:E{b})', nota="Las capas con Peso propio = SI")
    fs = fp + 1
    renglon_resultado(hl, fs, "CARGA MUERTA SIN EL PESO PROPIO (ETABS y losas) =", f"E{fc}-E{fp}",
                      nota="CM_ del RESUMEN: la que se asigna en ETABS y la que usa el diseño de las losas", total=True)
    fw = fs + 1
    renglon_resultado(hl, fw, "Carga viva máxima, Wm =", f"IFERROR(VLOOKUP(C{r + 3},CV_TABLA,4,FALSE),0)", nota="NTC-CyA 2023, tabla 6.1.1", total=True)
    fi = fw + 1
    renglon_resultado(hl, fi, "Carga viva instantánea, Wa =", f"IFERROR(VLOOKUP(C{r + 3},CV_TABLA,3,FALSE),0)", nota="Para sismo y viento")
    fmed = fi + 1
    renglon_resultado(hl, fmed, "Carga viva media, W =", f"IFERROR(VLOOKUP(C{r + 3},CV_TABLA,2,FALSE),0)", nota="Para asentamientos y deformaciones diferidas")
    fsv = fmed + 1
    renglon_resultado(hl, fsv, "Carga de servicio, CM + Wm =", f"E{fc}+E{fw}")
    fu = fsv + 1
    renglon_resultado(hl, fu, "Carga de diseño, wu = FcM·CM + FcV·Wm =", f"FC_CM*E{fc}+FC_CV*E{fw}",
                      nota=('TEXT(FC_CM,"0.0#")&" CM + "&TEXT(FC_CV,"0.0#")&" Wm (NTC-CyA 2023, 3.4)"',), total=True)
    fx = fu + 1
    renglon_resultado(hl, fx, "Carga de diseño con sismo, Fc·(CM + Wa) =", f"FC_ACC*(E{fc}+E{fi})",
                      nota=('TEXT(FC_ACC,"0.0#")&" (CM + Wa) (NTC-CyA 2023, 3.4)"',))
    assert fx == r + ALTO_LOSA - 2, (fx, r)
    BLOQUES_LOSA[clave] = dict(r=r, fin=fx, cm=fc, pp=fp, sp=fs, wm=fw, wa=fi, w=fmed, wu=fu, ws=fx, nombre=r + 1)
ULT_LOSA = L0 + len(LOSAS) * ALTO_LOSA - 2
hl.area_impresion = [(v["r"], 2, v["fin"], 7) for v in BLOQUES_LOSA.values()]

# ============================================================================= MUROS

MUR = "MUROS"
hw = lb.hoja(MUR)
hw.horizontal = False
hw.color_pestana = "FF7F6000"
for c, w in ((1, 2), (2, 44), (3, 12), (4, 14), (5, 16), (6, 4), (7, 40), (8, 2)):
    hw.ancho(c, w)
cabeza(hw, "MUROS: PESO POR METRO CUADRADO Y CARGA LINEAL",
       "Un bloque por tipo de muro. Escribe sus capas de una cara a la otra (aplanado, muro, aplanado), con el material de la lista y su "
       "espesor; un muro que la NTC da en kg/m² (bloque de concreto) pesa lo de la tabla: su espesor solo cuenta para el espesor total. Con la altura sale la carga por metro lineal que "
       "baja a la trabe, la dala o la cimentación.", 7)
MUROS = [
    ("MURO1", "MURO DE TABIQUE ROJO RECOCIDO", "Muro de tabique de 14 cm",
     [("Aplanado de mortero", 0.015), ("Tabique rojo recocido", 0.14), ("Aplanado de mortero", 0.015)], 2.50),
    ("MURO2", "MURO DE BLOQUE DE CONCRETO", "Muro de block de 15 cm",
     [("Aplanado de mortero", 0.015), ("Muro de bloque de concreto de 15 cm, 1 680 kg/m3, sin refuerzo", 0.15), ("Aplanado de yeso", 0.015)], 2.50),
]
CAPAS_MURO = 5
ALTO_MURO = 16
W0 = 4
BLOQUES_MURO = {}
for i, (clave, titulo, nom, capas, alto) in enumerate(MUROS):
    r = W0 + i * ALTO_MURO
    hw.poner(r, 2, f"{i + 1}. {titulo}", estilo=S_BLOQUE)
    hw.combinar(r, 2, r, 7)
    hw.alto(r, 22)
    nombre(f"TITULO_{clave}", MUR, r, 2)
    hw.poner(r + 1, 2, "Nombre en el resumen y en la memoria =", estilo=S_ETIQUETA)
    hw.poner(r + 1, 3, nom, estilo=S_TEXTO_DATO)
    hw.combinar(r + 1, 3, r + 1, 5)
    nombre(f"BLQ_NOMBRE_{clave}", MUR, r + 1, 3)
    usar_fila(hw, MUR, r + 2, clave, "SI" if i == 0 else "NO")
    a, b = tabla_de_capas(hw, r + 3, CAPAS_MURO, columnas_pp=False)
    poner_capas(hw, a, capas)
    nombre(f"CAPAS_{clave}", MUR, a, 2, b, 5)
    f = b + 1
    renglon_resultado(hw, f, "Peso del muro por m², w =", f"SUM(E{a}:E{b})", nota="Suma de la columna Carga", total=True)
    ft = f + 1
    renglon_resultado(hw, ft, "Espesor del muro con sus aplanados, t =", f"SUM(C{a}:C{b})", unidad="m", formato="0.000",
                      nota="Σ de los espesores escritos (en las capas en kg/m² no cambia su peso)")
    fh = ft + 1
    hw.poner(fh, 2, "Altura del muro, h =", estilo=S_ETIQUETA)
    hw.poner(fh, 3, alto, estilo=s_dato("0.00", "m"))
    hw.poner(fh, 7, "De piso a lecho bajo de la losa o la trabe", estilo=S_NOTA)
    hw.alto(fh, 17)
    fl = fh + 1
    renglon_resultado(hw, fl, "Carga lineal del muro, w·h =", f"E{f}*C{fh}", unidad="kg/m", nota="Sobre la trabe, la dala o la cimentación", total=True)
    BLOQUES_MURO[clave] = dict(r=r, fin=fl, peso=f, esp=ft, alto=fh, carga=fl, nombre=r + 1)
hw.area_impresion = [(v["r"], 2, v["fin"], 7) for v in BLOQUES_MURO.values()]

# ============================================================================= RESUMEN

RES = "RESUMEN"
hr = lb.hoja(RES)
hr.horizontal = True
hr.color_pestana = "FFC00000"
for c, w in ((1, 2), (2, 16), (3, 32), (4, 13), (5, 13), (6, 15), (7, 13), (8, 13), (9, 13), (10, 13), (11, 2)):
    hr.ancho(c, w)
cabeza(hr, "RESUMEN DE CARGAS",
       "Las cargas que usan ETABS (carga muerta sin el peso propio, carga viva máxima e instantánea) y el diseño de las losas "
       "(wu). Otros libros y CadLink las leen por su NOMBRE DEFINIDO (apartado 4): CM_ENTREPISO (carga muerta sin el peso propio), "
       "CVMAX_AZOTEA... El diseño de las losas desde ETABS de CadLink toma CM_, CVMAX_, CVMED_ y CVINST_. Los nombres no cambian aunque "
       "cambies el nombre del sistema.", 10)
apartado(hr, 4, "1. LOSAS (kg/m²)", 10)
R_ENC = 5
for i, e in enumerate(["Clave", "Sistema", "CM total", "Peso propio (ETABS)", "CM sin peso propio (ETABS y losas)", "CV máx, Wm",
                       "CV inst., Wa", "CV media, W", "wu (diseño)"]):
    hr.poner(R_ENC, 2 + i, e, estilo=S_ENC)
hr.alto(R_ENC, 30)
s_clave = es.xf(9, True, borde="fino", horizontal="center")
s_rn = s_resultado("#,##0.00", tabla=True)
s_rtxt = es.xf(9, borde="fino", formato="@", horizontal="left", sangria=1)
NOMBRES_DOC = []   # (nombre, qué es, hoja, fila, col)
for i, (clave, *_r) in enumerate(LOSAS):
    f = R_ENC + 1 + i
    b = BLOQUES_LOSA[clave]
    hr.poner(f, 2, clave, estilo=s_clave)
    hr.poner(f, 3, formula=f"LOSAS!C{b['nombre']}", estilo=s_rtxt)
    nombre(f"NOMBRE_{clave}", RES, f, 3)
    for col, key, pref, que in ((4, "cm", "CMT", "carga muerta total, con el peso propio"), (5, "pp", "PP", "peso propio de la losa (lo calcula ETABS)"),
                                (6, "sp", "CM", "carga muerta sin el peso propio (ETABS y el diseño de las losas)"), (7, "wm", "CVMAX", "carga viva máxima, Wm"),
                                (8, "wa", "CVINST", "carga viva instantánea, Wa"), (9, "w", "CVMED", "carga viva media, W"),
                                (10, "wu", "WU", "carga de diseño, wu = FcM·CM + FcV·Wm")):
        hr.poner(f, col, formula=f"LOSAS!E{b[key]}", estilo=s_rn)
        n = nombre(f"{pref}_{clave}", RES, f, col)
        NOMBRES_DOC.append((n, f"{que} (kg/m²)", f, col))
RL = R_ENC + len(LOSAS)

r2 = RL + 2
apartado(hr, r2, "2. MUROS", 10)
for i, e in enumerate(["Clave", "Muro", "Espesor (m)", "Peso (kg/m²)", "Altura (m)", "Carga lineal (kg/m)"]):
    hr.poner(r2 + 1, 2 + i, e, estilo=S_ENC)
hr.alto(r2 + 1, 30)
for i, (clave, *_r) in enumerate(MUROS):
    f = r2 + 2 + i
    b = BLOQUES_MURO[clave]
    hr.poner(f, 2, clave, estilo=s_clave)
    hr.poner(f, 3, formula=f"MUROS!C{b['nombre']}", estilo=s_rtxt)
    nombre(f"NOMBRE_{clave}", RES, f, 3)
    hr.poner(f, 4, formula=f"MUROS!E{b['esp']}", estilo=s_resultado("0.000", tabla=True))
    hr.poner(f, 5, formula=f"MUROS!E{b['peso']}", estilo=s_rn)
    NOMBRES_DOC.append((nombre(f"PESO_{clave}", RES, f, 5), "peso del muro por m² (kg/m²)", f, 5))
    hr.poner(f, 6, formula=f"MUROS!C{b['alto']}", estilo=s_resultado("0.00", tabla=True))
    NOMBRES_DOC.append((nombre(f"ALTURA_{clave}", RES, f, 6), "altura del muro (m)", f, 6))
    hr.poner(f, 7, formula=f"MUROS!E{b['carga']}", estilo=s_rn)
    NOMBRES_DOC.append((nombre(f"CARGA_{clave}", RES, f, 7), "carga lineal del muro (kg/m)", f, 7))
RM = r2 + 1 + len(MUROS)

r3 = RM + 2
apartado(hr, r3, "3. TINACOS Y EQUIPOS", 10)
for i, e in enumerate(["Clave", "Equipo", "Cantidad", "Peso total (kg)", "Área (m²)", "Carga por área (kg/m²)"]):
    hr.poner(r3 + 1, 2 + i, e, estilo=S_ENC)
hr.alto(r3 + 1, 30)
for i in range(len(EQUIPOS)):
    f = r3 + 2 + i
    fe = E1 + i
    clave = f"EQUIPO{i + 1}"
    hr.poner(f, 2, clave, estilo=s_clave)
    hr.poner(f, 3, formula=f"EQUIPOS!C{fe}", estilo=s_rtxt)
    nombre(f"NOMBRE_{clave}", RES, f, 3)
    hr.poner(f, 4, formula=f"EQUIPOS!D{fe}", estilo=s_resultado("#,##0", tabla=True))
    hr.poner(f, 5, formula=f"EQUIPOS!F{fe}", estilo=s_resultado("#,##0", tabla=True))
    NOMBRES_DOC.append((nombre(f"P_{clave}", RES, f, 5), "peso total del equipo, carga concentrada (kg)", f, 5))
    hr.poner(f, 6, formula=f"EQUIPOS!G{fe}", estilo=s_resultado("#,##0.00", tabla=True))
    hr.poner(f, 7, formula=f"EQUIPOS!H{fe}", estilo=s_rn)
    NOMBRES_DOC.append((nombre(f"W_{clave}", RES, f, 7), "carga por área de apoyo (kg/m²)", f, 7))
RE = r3 + 1 + len(EQUIPOS)
hr.area_impresion = [(1, 1, RE, 11)]

r4 = RE + 2
apartado(hr, r4, "4. NOMBRES PARA OTROS PROGRAMAS", 10)
hr.poner(r4 + 1, 2, "En otro libro de Excel: ='2. ANALISIS DE CARGAS - NTC 2023.xlsx'!CM_ENTREPISO. En CadLink y en los libros que lo leen, "
                    "por el nombre. Cada sistema de LOSAS tiene CM_ (sin el peso propio), CMT_ (total), PP_, CVMAX_, CVINST_, CVMED_ y WU_ con su "
                    "clave (ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO, VIGUETA, LOSACERO), en kg/m²; los muros PESO_, ALTURA_ y CARGA_ (MURO1, MURO2); los equipos P_ y W_ "
                    "(EQUIPO1 a EQUIPO4). NOMBRE_ con la clave da el nombre que escribiste.", estilo=S_GUIA)
hr.combinar(r4 + 1, 2, r4 + 1, 10)
hr.alto(r4 + 1, 40)
for i, e in enumerate(["Nombre definido", "Qué es", "Valor"]):
    hr.poner(r4 + 2, [2, 3, 7][i], e, estilo=S_ENC)
hr.combinar(r4 + 2, 3, r4 + 2, 6)
for k, (n, que, f, col) in enumerate(NOMBRES_DOC):
    fr = r4 + 3 + k
    hr.poner(fr, 2, n, estilo=es.xf(9, True, borde="fino", formato="@", horizontal="left", sangria=1))
    hr.poner(fr, 3, que, estilo=s_rtxt)
    for c in (4, 5, 6):
        hr.poner(fr, c, None, estilo=s_rtxt)
    hr.combinar(fr, 3, fr, 6)
    hr.poner(fr, 7, formula=n, estilo=s_rn)

# El orden de las hojas: DATOS, LOSAS, MUROS, EQUIPOS, RESUMEN, MATERIALES.
orden = [DAT, LOS, MUR, EQ, RES, MAT]
lb.hojas.sort(key=lambda h: orden.index(h.nombre))
lb.guardar(SALIDA)
print(f"escrito {SALIDA}: {len(lb.hojas)} hojas, {len(lb.nombres)} nombres, {len(CATALOGO)} materiales del catálogo, {len(ntc)} de la NTC, "
      f"{TUYOS} renglones para los tuyos")
