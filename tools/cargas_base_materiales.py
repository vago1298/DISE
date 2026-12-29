#!/usr/bin/env python3
"""
La base de materiales del libro «2. ANALISIS DE CARGAS.xlsm» (NTC-Criterios y Acciones 2023).

Lo pidio el usuario: «que en las cargas tenga yo una base de datos con las tablas que te pase para que
si quiero un material lo tome de ahi (si hay dos valores de un material que tome el mas desfavorable)
y que esa misma tabla me deje editarla por si mas adelante agrego mas materiales».

Lo que hace, sobre el XML del libro (sin Excel ni librerias, como tools/corregir_cadenas_castillos.py):

1. Una hoja nueva, visible, «BASE DE MATERIALES», despues de MATERIALES:
   - las tablas 1.A (pesos volumetricos) y 1.B (cargas muertas minimas) de la NTC-CyA 2023, version de
     consulta publica (tools/datos/materiales-ntc-cya.csv, 195 materiales): grupo, subgrupo, unidad
     (t/m³ o kg/m²), minimo, maximo y «por cada x cm» cuando la tabla lo dice; la fuente y una nota;
   - el VALOR DE DISEÑO, que es el maximo: el mas desfavorable para la carga muerta. Arriba se puede
     cambiar a MINIMO, porque la NTC-CyA pide el minimo probable cuando una carga muerta menor es mas
     desfavorable (volteo, flotacion, lastre, succion por viento). Este libro no tiene esos casos: va
     en MAXIMO;
   - lo que ANALISIS necesita de cada material: su tipo (ESPESOR o CARGA FIJA), su peso volumetrico
     equivalente (kg/m³: t/m³ × 1000; «valor por cada x cm» = valor × 100 / x) o su carga (kg/m²);
   - «TUS MATERIALES»: 120 renglones vacios para los del usuario. CadLink los guarda en su archivo
     (LocalApplicationData\\CadLink\\materiales-cargas.json) y los pone en sus libros de cargas siguientes
     (CadLink.Memorias/Proyecto/BaseDeMateriales.cs).
   Los «Recubrimientos» de la tabla 1.A (azulejo, loseta, mosaico, granito) son pesos por area (kg/m²)
   aunque la tabla diga t/m³: la hoja lo dice.

2. ANALISIS: el material de cada capa se escoge de una lista con los de MATERIALES (el catalogo de la
   empresa), los tuyos y los de la NTC, y el peso de la capa sale solo (γ·espesor para t/m³, el valor
   para kg/m², valor·espesor/x para «por cada x cm»). Si un material esta en MATERIALES manda MATERIALES
   (el catalogo de la empresa, con sus tipos ESTRUCTURAL y TINACO); luego los tuyos; luego la NTC. Lo que
   no esta en ninguna sigue como antes: tipo ESPESOR y su peso volumetrico escrito a mano. Solo cambian
   las formulas de Peso vol. (D), Carga (F) y Tipo (H) que son las de siempre; un valor escrito a mano se
   queda. La lista avisa (no prohibe) si el material no esta en ninguna: se puede escribir otro.

3. CARGAS, columna «blq» (P9:P48): el renglon de ANALISIS donde empieza el bloque de cada uso. Estaba mal
   desde el bloque 4 (decia 49 y el bloque empieza en el 48; desde el 12, tres renglones de mas), porque
   en ANALISIS se borraron renglones y la columna no se corrigio. Las macros la usan para ocultar el
   bloque (AplicarFiltro) y para limpiarlo y llenarlo al traer un Load Set de ETABS o hacer uno nuevo
   (ImportarDeETABS, NuevoLoadSetExcel → ResetBloque): con el numero mal, escribian encima de la suma y
   del PERMANENTE del bloque, y el uso traido de ETABS quedaba con carga muerta 0; y al ocultar, un bloque
   escondia el titulo del siguiente («4. Baños» salia con los materiales de «Azotea con tinaco»). Es un dato
   de la hoja, no de las macros: las macros no cambian. Los renglones ocultos de ANALISIS se ponen como los
   dejaria AplicarFiltro con la columna bien.

Nada de esto mueve una celda que lean o escriban las macros: MATERIALES!B5:E84 sigue siendo su tabla (y
la de las formulas que escribe ResetBloque, que CadLink pone al dia al terminar la macro), ANALISIS y
CARGAS tienen los mismos renglones y columnas. xl/vbaProject.bin queda byte por byte igual (se revisa).

Uso:
    python3 tools/cargas_base_materiales.py [LIBRO] [CSV]
Por omision, el libro de client/src/CadLink.App/Plantillas/Hojas y tools/datos/materiales-ntc-cya.csv.
Se puede correr otra vez sobre el libro ya hecho: no hace nada. Despues hay que guardar los resultados con
el motor de CadLink: tools/recalcular-libro (tiene que terminar en LISTO).
"""
import csv
import hashlib
import html
import os
import re
import sys
import zipfile

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(AQUI)
LIBRO = sys.argv[1] if len(sys.argv) > 1 else os.path.join(RAIZ, 'client', 'src', 'CadLink.App', 'Plantillas', 'Hojas', '2. ANALISIS DE CARGAS.xlsm')
CSV = sys.argv[2] if len(sys.argv) > 2 else os.path.join(AQUI, 'datos', 'materiales-ntc-cya.csv')

HOJA = 'BASE DE MATERIALES'
TITULO_NTC = 'NTC-CRITERIOS Y ACCIONES 2023: TABLAS 1.A Y 1.B'
TITULO_TUYOS = 'TUS MATERIALES'
RENGLONES_TUYOS = 120

# Los renglones de la hoja nueva.
F_TITULO, F_EXPLICA, F_VALOR, F_NOTA = 1, 2, 3, 4
F_NTC_TITULO, F_NTC_ENC = 6, 7
F_NTC1 = 8

T_T = 't/m³'
T_K = 'kg/m²'


def falla(msg):
    print('FALLA: ' + msg)
    sys.exit(1)


def esc(s):
    return html.escape(str(s), quote=False)


def esc_attr(s):
    return html.escape(str(s), quote=True)


# ------------------------------------------------------------------ el libro

zin = zipfile.ZipFile(LIBRO)
orden = [i.filename for i in zin.infolist()]
partes = {n: zin.read(n) for n in orden}
zin.close()

if 'xl/vbaProject.bin' not in partes:
    falla('el libro no trae macros (xl/vbaProject.bin): ¿es el libro de cargas?')

huella_vba = hashlib.sha256(partes['xl/vbaProject.bin']).hexdigest()


def leer(n):
    return partes[n].decode('utf-8')


wb = leer('xl/workbook.xml')

if f'name="{HOJA}"' in wb:
    print(f'{os.path.basename(LIBRO)} ya tiene la hoja «{HOJA}»: no se hace nada.')
    sys.exit(0)

rels = leer('xl/_rels/workbook.xml.rels')
hojas = re.findall(r'<sheet name="([^"]+)" sheetId="(\d+)" r:id="(rId\d+)"/>', wb)
destinos = dict(re.findall(r'<Relationship Id="(rId\d+)" Type="[^"]+/worksheet" Target="([^"]+)"/>', rels))
archivo = {nombre: 'xl/' + destinos[rid] for nombre, _, rid in hojas}

for h in ('CARGAS', 'ANALISIS', 'MATERIALES', 'CARGAS VIVAS', 'ETABS'):
    if h not in archivo:
        falla(f'el libro no tiene la hoja «{h}»')

# ------------------------------------------------------------------ las tablas de la NTC

ntc = list(csv.DictReader(open(CSV, encoding='utf-8'), delimiter=';'))

if len(ntc) < 150:
    falla(f'{CSV}: {len(ntc)} materiales, se esperaban 195')


def numero(t):
    t = (t or '').strip()
    return float(t) if t else None


def nota(r):
    """La nota de la tabla, en español claro (el CSV va sin acentos)."""
    n = r['nota'].strip()
    if r['grupo'] == 'Recubrimientos' and r['tabla'] == '1.A':
        return 'Peso por área (kg/m²): en la tabla 1.A va junto a los pesos volumétricos'
    if n.startswith('Peso por m2 de muro'):
        return 'Peso por m² de muro, de ese espesor'
    if r['por_espesor_cm']:
        x = r['por_espesor_cm']
        pulg = {'2.54': '1"', '0.32': '1/8"'}.get(x)
        return f'Por cada {x} cm' + (f' ({pulg})' if pulg else '') + ' de espesor'
    return n


# ------------------------------------------------------------------ estilos

st = leer('xl/styles.xml')
xfs = re.search(r'<cellXfs count="(\d+)">(.*?)</cellXfs>', st, re.S)
n_xfs = int(xfs.group(1))
# El valor de diseño, como los resultados del libro (azul sobre azul claro) pero en General: 2.35 t/m³ no es «2.4».
xf_valor = n_xfs
st = st.replace(xfs.group(0), f'<cellXfs count="{n_xfs + 1}">' + xfs.group(2) +
                '<xf numFmtId="0" fontId="7" fillId="6" borderId="2" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1">'
                '<alignment horizontal="center" vertical="center"/></xf></cellXfs>')
partes['xl/styles.xml'] = st.encode('utf-8')

S_TITULO, S_VACIO, S_EXPLICA, S_ENC = 19, 20, 21, 1
S_TEXTO, S_CENTRO, S_NUM1 = 10, 2, 11
S_DATO_TEXTO, S_DATO = 4, 3
S_ETIQUETA, S_NOTA, S_SECCION = 13, 24, 25

# ------------------------------------------------------------------ la hoja nueva


def col(n):
    s = ''
    while n:
        n, r = divmod(n - 1, 26)
        s = chr(65 + r) + s
    return s


def texto(ref, s, estilo):
    if s is None or s == '':
        return f'<c r="{ref}" s="{estilo}"/>'
    espacio = ' xml:space="preserve"' if s != s.strip() else ''
    return f'<c r="{ref}" s="{estilo}" t="inlineStr"><is><t{espacio}>{esc(s)}</t></is></c>'


def num(ref, v, estilo):
    if v is None:
        return f'<c r="{ref}" s="{estilo}"/>'
    return f'<c r="{ref}" s="{estilo}"><v>{repr(float(v)) if v != int(v) else int(v)}</v></c>'


def formula(ref, f, estilo, de_texto=False):
    # Sin resultado guardado: lo calcula tools/recalcular-libro (y Excel al abrir, fullCalcOnLoad).
    tipo = ' t="str"' if de_texto else ''
    return f'<c r="{ref}" s="{estilo}"{tipo}><f>{esc(f)}</f></c>'


def renglon(fila, celdas, alto=None, oculto=False):
    attrs = f' r="{fila}"'
    if alto:
        attrs += f' ht="{alto}" customHeight="1"'
    if oculto:
        attrs += ' hidden="1"'
    return f'<row{attrs}>' + ''.join(celdas) + '</row>'


n_ntc = len(ntc)
F_NTCN = F_NTC1 + n_ntc - 1
F_TUS_TITULO = F_NTCN + 2
F_TUS_NOTA = F_TUS_TITULO + 1
F_TUS_ENC = F_TUS_NOTA + 1
F_TUS1 = F_TUS_ENC + 1
F_TUSN = F_TUS1 + RENGLONES_TUYOS - 1

MAT = 'MATERIALES!$B$5:$B$84'
NOMBRES_TUS = f'$B${F_TUS1}:$B${F_TUSN}'
NOMBRES_NTC = f'$B${F_NTC1}:$B${F_NTCN}'
ENCABEZADOS = ['Material', 'Grupo', 'Subgrupo', 'Unidad', 'Mínimo', 'Máximo', 'Por cada (cm)', 'Valor de diseño',
               'Tipo en ANALISIS', 'Peso vol. (kg/m³)', 'Carga fija (kg/m²)', 'Fuente', 'Nota', 'Aviso']

# Las columnas de ayuda (ocultas): la lista de ANALISIS sin vacios ni repetidos, como la quiere Excel.
#   P: la lista (los de MATERIALES, luego los tuyos, luego los de la NTC); P3, P4 y P5 cuantos de cada uno.
#   Q: el lugar en la lista de cada material de la base que entra (uno tuyo o de la NTC, completo y que
#      no este ya en MATERIALES; uno de la NTC, ademas, que no sea tambien tuyo).
#   R: el lugar en la lista de cada renglon de MATERIALES!B5:B84 que tiene nombre (R8 es B5).
#   S: en TUS MATERIALES, une el grupo, el subgrupo y la nota: asi la vista como app de CadLink los deja
#      escribir (son los datos que usa una formula).
#   T: en la tabla de la NTC, el nombre del material (INDEX de toda la columna): las formulas de su renglon lo
#      toman de ahi y no de B, para que la vista como app muestre el nombre, el grupo y la nota completos, como
#      texto (lo que se escribe de la tabla son la unidad, el minimo, el maximo y el «por cada x cm»).
LISTA = 80 + RENGLONES_TUYOS + n_ntc


def renglon_material(f, r=None):
    """Un renglon de la base: uno de la NTC (r) o uno vacio para el usuario."""
    tuyo = r is None
    s_texto = S_DATO_TEXTO if tuyo else S_TEXTO
    s_dato = S_DATO if tuyo else S_CENTRO
    celdas = [
        texto(f'B{f}', None if tuyo else r['material'], s_texto),
        texto(f'C{f}', None if tuyo else r['grupo'], s_texto),
        texto(f'D{f}', None if tuyo else r['subgrupo'], s_texto),
        texto(f'E{f}', None if tuyo else (T_T if r['unidad'] == 't/m3' else T_K), s_dato),
        num(f'F{f}', None if tuyo else numero(r['minimo']), s_dato),
        num(f'G{f}', None if tuyo else numero(r['maximo']), s_dato),
        num(f'H{f}', None if tuyo else numero(r['por_espesor_cm']), s_dato),
        formula(f'I{f}', f'IF(COUNT(F{f}:G{f})=0,"",IF($C${F_VALOR}="MÍNIMO",MIN(F{f}:G{f}),MAX(F{f}:G{f})))', xf_valor),
        formula(f'J{f}', f'IF(LEN(B{f})=0,"",IF(AND(I{f}<>"",LEFT(E{f},1)="k",N(H{f})=0),"CARGA FIJA","ESPESOR"))' if tuyo
                else f'IF(I{f}="","",IF(AND(LEFT(E{f},1)="k",N(H{f})=0),"CARGA FIJA","ESPESOR"))', S_CENTRO, True),
        formula(f'K{f}', f'IF(OR(J{f}<>"ESPESOR",I{f}=""),"",IF(LEFT(E{f},1)="t",I{f}*1000,IF(AND(LEFT(E{f},1)="k",N(H{f})>0),I{f}*100/H{f},"")))', S_NUM1),
        formula(f'L{f}', f'IF(J{f}="CARGA FIJA",I{f},"")', S_NUM1),
        formula(f'M{f}', f'IF(LEN(B{f})=0,"","Tuyo: CadLink lo guarda en tu base")', S_TEXTO, True) if tuyo
        else texto(f'M{f}', f'NTC-CyA 2023, tabla {r["tabla"]}', S_TEXTO),
        texto(f'N{f}', None if tuyo else nota(r), s_texto),
    ]

    if tuyo:
        aviso = (f'IF(LEN(B{f})=0,"",IF(COUNTIF({MAT},B{f})>0,"Está en MATERIALES: ANALISIS usa el de MATERIALES",'
                 f'IF(I{f}="","Faltan el mínimo o el máximo",IF(AND(LEFT(E{f},1)<>"t",LEFT(E{f},1)<>"k"),"Falta la unidad: t/m³ o kg/m²",'
                 f'IF(COUNTIF({NOMBRES_NTC},B{f})>0,"También está en la tabla de la NTC: ANALISIS usa el tuyo","")))))')
        lugar = f'IF(OR(LEN(B{f})=0,I{f}="",COUNTIF({MAT},B{f})>0),"",COUNT(Q${F_TUS_ENC}:Q{f - 1})+1)'
    else:
        aviso = (f'IF(LEN(T{f})=0,"",IF(COUNTIF({MAT},T{f})>0,"Está en MATERIALES: ANALISIS usa el de MATERIALES",'
                 f'IF(COUNTIF({NOMBRES_TUS},T{f})>0,"Está en TUS MATERIALES: ANALISIS usa el tuyo","")))')
        lugar = f'IF(OR(LEN(T{f})=0,I{f}="",COUNTIF({MAT},T{f})>0,COUNTIF({NOMBRES_TUS},T{f})>0),"",COUNT(Q${F_NTC_ENC}:Q{f - 1})+1)'

    celdas.append(formula(f'O{f}', aviso, S_NOTA, True))
    celdas.extend(ayuda(f))
    celdas.append(formula(f'Q{f}', lugar, S_CENTRO))
    if 8 <= f <= 87:
        celdas.append(formula(f'R{f}', f'IF(LEN(MATERIALES!B{f - 3})=0,"",COUNT(R$7:R{f - 1})+1)', S_CENTRO))
    if tuyo:
        celdas.append(formula(f'S{f}', f'LEN(C{f}&D{f}&N{f})', S_CENTRO))
    else:
        celdas.append(formula(f'T{f}', f'INDEX({NOMBRES_NTC},ROW()-{F_NTC1 - 1})&""', S_CENTRO, True))
    return renglon(f, celdas)


def ayuda(f):
    """La lista (columna P) en los renglones 8 a 8 + LISTA - 1: el k-esimo nombre."""
    k = f - 7
    if k < 1 or k > LISTA:
        return []
    return [formula(f'P{f}',
                    f'IF({k}<=$P$3,INDEX({MAT},MATCH({k},$R$8:$R$87,0)),'
                    f'IF({k}<=$P$3+$P$4,INDEX({NOMBRES_TUS},MATCH({k}-$P$3,$Q${F_TUS1}:$Q${F_TUSN},0)),'
                    f'IF({k}<=$P$3+$P$4+$P$5,INDEX({NOMBRES_NTC},MATCH({k}-$P$3-$P$4,$Q${F_NTC1}:$Q${F_NTCN},0)),"")))',
                    S_CENTRO, True)]


def ancho(c1, c2, w, oculta=False):
    escondida = ' hidden="1"' if oculta else ''
    return f'<col min="{c1}" max="{c2}" width="{w}" customWidth="1"{escondida}/>'


filas = []
vacias = ''.join(f'<c r="{col(c)}{F_TITULO}" s="{S_VACIO}"/>' for c in range(3, 16))
filas.append(renglon(F_TITULO, [texto(f'B{F_TITULO}', 'BASE DE MATERIALES (NTC-CRITERIOS Y ACCIONES 2023 Y LOS TUYOS)', S_TITULO), vacias], 24))
filas.append(renglon(F_EXPLICA, [texto(f'B{F_EXPLICA}',
    'Escoge el material de cada capa en ANALISIS (columna Material) y el peso de la capa sale solo: en t/m³, espesor × peso volumétrico; '
    'en kg/m², el valor tal cual; «por cada x cm», valor × espesor / x. El valor de diseño es el MÁXIMO de la tabla, el más desfavorable '
    'para la carga muerta. Si un material está también en MATERIALES (el catálogo de la empresa), ANALISIS usa el de MATERIALES; luego '
    'los tuyos; luego los de la NTC. Agrega los tuyos en TUS MATERIALES, abajo: CadLink los guarda y los pone en tus libros de cargas siguientes.',
    S_EXPLICA)], 52))
filas.append(renglon(F_VALOR, [
    texto(f'B{F_VALOR}', 'Valor de diseño =', S_ETIQUETA),
    texto(f'C{F_VALOR}', 'MÁXIMO', S_DATO),
    texto(f'D{F_VALOR}',
          'MÁXIMO: el más desfavorable para la carga muerta, el de este libro. La NTC-CyA 2023 pide el valor mínimo probable cuando una '
          'carga muerta menor es más desfavorable para la estabilidad (volteo, flotación, lastre, succión por viento) y el máximo probable '
          'en los demás casos: escoge MÍNIMO solo para revisar esos casos.', S_NOTA),
    formula(f'P{F_VALOR}', 'COUNT(R8:R87)', S_CENTRO),
], 34))
filas.append(renglon(F_NOTA, [
    texto(f'B{F_NOTA}',
          'Los «Recubrimientos» de la tabla 1.A (azulejo, loseta de cerámica, mosaico de pasta, loseta asfáltica o vinílica, granito) son pesos '
          'por área, en kg/m², aunque la tabla 1.A esté en t/m³. En ANALISIS, lo que va «por cada x cm» sale como un peso volumétrico '
          'equivalente: 60 kg/m² por cada 2.54 cm = 2 362 kg/m³.', S_EXPLICA),
    formula(f'P{F_NOTA}', f'COUNT(Q{F_TUS1}:Q{F_TUSN})', S_CENTRO),
], 30))
filas.append(renglon(5, [formula('P5', f'COUNT(Q{F_NTC1}:Q{F_NTCN})', S_CENTRO)]))
filas.append(renglon(F_NTC_TITULO, [texto(f'B{F_NTC_TITULO}', TITULO_NTC, S_SECCION)] +
                     [f'<c r="{col(c)}{F_NTC_TITULO}" s="{S_SECCION}"/>' for c in range(3, 16)]))
filas.append(renglon(F_NTC_ENC, [texto(f'{col(2 + i)}{F_NTC_ENC}', e, S_ENC) for i, e in enumerate(ENCABEZADOS)] +
                     [texto(f'{c}{F_NTC_ENC}', f'(ayuda {c})', S_CENTRO) for c in 'PQRST'], 26))

for i, r in enumerate(ntc):
    filas.append(renglon_material(F_NTC1 + i, r))

# Del renglon que sigue a la NTC al de TUS MATERIALES, la lista (P) sigue.
for f in range(F_NTCN + 1, F_TUS_TITULO):
    filas.append(renglon(f, ayuda(f)))

filas.append(renglon(F_TUS_TITULO, [texto(f'B{F_TUS_TITULO}', TITULO_TUYOS, S_SECCION)] +
                     [f'<c r="{col(c)}{F_TUS_TITULO}" s="{S_SECCION}"/>' for c in range(3, 16)] + ayuda(F_TUS_TITULO)))
filas.append(renglon(F_TUS_NOTA, [texto(f'B{F_TUS_NOTA}',
    'Escribe aquí los tuyos: el nombre, la unidad (t/m³ o kg/m²), el mínimo y el máximo (si la tabla da uno solo, escríbelo en los dos) y, '
    'si es «por cada x cm», la x. Los que agregues o cambies en CadLink se guardan en tu base y salen en tus libros de cargas siguientes; '
    'si borras uno en CadLink, ya no sale en los libros nuevos (los que ya lo tienen se quedan con el suyo).', S_EXPLICA)] + ayuda(F_TUS_NOTA), 40))
filas.append(renglon(F_TUS_ENC, [texto(f'{col(2 + i)}{F_TUS_ENC}', e, S_ENC) for i, e in enumerate(ENCABEZADOS)] + ayuda(F_TUS_ENC), 26))

for f in range(F_TUS1, F_TUSN + 1):
    filas.append(renglon_material(f))

for f in range(F_TUSN + 1, 7 + LISTA + 1):
    filas.append(renglon(f, ayuda(f)))

ultima = max(F_TUSN, 7 + LISTA)
mezclas = [f'B{F_TITULO}:O{F_TITULO}', f'B{F_EXPLICA}:O{F_EXPLICA}', f'D{F_VALOR}:O{F_VALOR}', f'B{F_NOTA}:O{F_NOTA}',
           f'B{F_NTC_TITULO}:O{F_NTC_TITULO}', f'B{F_TUS_TITULO}:O{F_TUS_TITULO}', f'B{F_TUS_NOTA}:O{F_TUS_NOTA}']
listas = [
    (f'C{F_VALOR}', '"MÁXIMO,MÍNIMO"', 'stop', None),
    (f'E{F_NTC1}:E{F_NTCN} E{F_TUS1}:E{F_TUSN}', f'"{T_T},{T_K}"', 'stop', None),
]

hoja_xml = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
    '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
    'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
    '<sheetPr><tabColor rgb="FFBF8F00"/><pageSetUpPr fitToPage="1"/></sheetPr>'
    f'<dimension ref="B1:T{ultima}"/>'
    '<sheetViews><sheetView showGridLines="0" workbookViewId="0">'
    f'<pane ySplit="{F_NTC_ENC}" topLeftCell="A{F_NTC_ENC + 1}" activePane="bottomLeft" state="frozen"/>'
    f'<selection pane="bottomLeft" activeCell="B{F_TUS1}" sqref="B{F_TUS1}"/></sheetView></sheetViews>'
    '<sheetFormatPr defaultRowHeight="12.75"/>'
    '<cols>' + ancho(1, 1, 2) + ancho(2, 2, 46) + ancho(3, 3, 26) + ancho(4, 4, 18) + ancho(5, 5, 8) + ancho(6, 8, 9)
    + ancho(9, 9, 11) + ancho(10, 12, 12) + ancho(13, 13, 24) + ancho(14, 14, 40) + ancho(15, 15, 36) + ancho(16, 20, 10, oculta=True) + '</cols>'
    '<sheetData>' + ''.join(filas) + '</sheetData>'
    f'<mergeCells count="{len(mezclas)}">' + ''.join(f'<mergeCell ref="{m}"/>' for m in mezclas) + '</mergeCells>'
    f'<dataValidations count="{len(listas)}">' + ''.join(
        f'<dataValidation type="list" errorStyle="{estilo}" allowBlank="1" showInputMessage="1" showErrorMessage="1" sqref="{sq}">'
        f'<formula1>{esc(f1)}</formula1></dataValidation>' for sq, f1, estilo, _ in listas) + '</dataValidations>'
    '<pageMargins left="0.5" right="0.5" top="0.6" bottom="0.6" header="0.3" footer="0.3"/>'
    '<pageSetup fitToHeight="0" orientation="landscape"/>'
    '</worksheet>')

numeros = [int(x) for x in re.findall(r'worksheets/sheet(\d+)\.xml', rels)]
nueva = f'xl/worksheets/sheet{max(numeros) + 1}.xml'
partes[nueva] = hoja_xml.encode('utf-8')
rid = 'rId' + str(max(int(x) for x in re.findall(r'Id="rId(\d+)"', rels)) + 1)
sheet_id = max(int(i) for _, i, _ in hojas) + 1

# workbook.xml: la hoja despues de MATERIALES; los nombres; recalcular al abrir.
wb = re.sub(r'(<sheet name="MATERIALES" sheetId="\d+" r:id="rId\d+"/>)', r'\1' + f'<sheet name="{HOJA}" sheetId="{sheet_id}" r:id="{rid}"/>', wb)
ref_hoja = "'" + HOJA + "'"
nombres = {
    'BaseNTC': f'{ref_hoja}!$B${F_NTC1}:$L${F_NTCN}',
    'BaseTuya': f'{ref_hoja}!$B${F_TUS1}:$L${F_TUSN}',
    'ListaDeMateriales': f'OFFSET({ref_hoja}!$P$8,0,0,MAX(1,{ref_hoja}!$P$3+{ref_hoja}!$P$4+{ref_hoja}!$P$5),1)',
}
definidos = ''.join(f'<definedName name="{n}">{esc(f)}</definedName>' for n, f in nombres.items())
if '<definedNames>' in wb:
    wb = wb.replace('<definedNames>', '<definedNames>' + definidos)
else:
    wb = wb.replace('</sheets>', '</sheets><definedNames>' + definidos + '</definedNames>')
wb = re.sub(r'<calcPr[^>]*/>', '<calcPr calcId="191029" fullCalcOnLoad="1"/>', wb)
partes['xl/workbook.xml'] = wb.encode('utf-8')

rels = rels.replace('</Relationships>', f'<Relationship Id="{rid}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="{nueva[3:]}"/></Relationships>')
rels = re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', rels)
partes['xl/_rels/workbook.xml.rels'] = rels.encode('utf-8')

ct = leer('[Content_Types].xml')
ct = ct.replace('</Types>', f'<Override PartName="/{nueva}" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>')
ct = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', ct)
partes['[Content_Types].xml'] = ct.encode('utf-8')
partes.pop('xl/calcChain.xml', None)

app = leer('docProps/app.xml')
m = re.search(r'<TitlesOfParts><vt:vector size="(\d+)" baseType="lpstr">(.*?)</vt:vector></TitlesOfParts>', app, re.S)
if m:
    titulos = m.group(2).replace('<vt:lpstr>MATERIALES</vt:lpstr>', f'<vt:lpstr>MATERIALES</vt:lpstr><vt:lpstr>{HOJA}</vt:lpstr>')
    app = app.replace(m.group(0), f'<TitlesOfParts><vt:vector size="{int(m.group(1)) + 1}" baseType="lpstr">{titulos}</vt:vector></TitlesOfParts>')
    app = re.sub(r'(<vt:lpstr>Hojas de cálculo</vt:lpstr></vt:variant><vt:variant><vt:i4>)(\d+)(</vt:i4>)', lambda x: x.group(1) + str(int(x.group(2)) + 1) + x.group(3), app)
    partes['docProps/app.xml'] = app.encode('utf-8')

# ------------------------------------------------------------------ ANALISIS

ana = leer(archivo['ANALISIS'])

VIEJA_H = re.compile(r'^IF\(LEN\(B(\d+)\)=0,"",IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,2,FALSE\),"ESPESOR"\)\)$')
VIEJA_D = re.compile(r'^IF\(OR\(LEN\(B(\d+)\)=0,H\1="CARGA FIJA",H\1="TINACO"\),"",IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,3,FALSE\),""\)\)$')
VIEJA_F = re.compile(r'^IF\(LEN\(B(\d+)\)=0,0,IF\(ISNUMBER\(E\1\),E\1,IF\(H\1="TINACO",IF\(N\(K\1\)>0,N\(I\1\)\*N\(J\1\)/K\1,0\),'
                     r'IF\(H\1="CARGA FIJA",N\(IFERROR\(VLOOKUP\(B\1,MATERIALES!\$B\$5:\$E\$84,4,FALSE\),0\)\),N\(C\1\)\*N\(D\1\)\)\)\)\)$')


def nueva_h(r):
    return (f'IF(LEN(B{r})=0,"",IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,2,FALSE),'
            f'IFERROR(VLOOKUP(B{r},BaseTuya,9,FALSE),IFERROR(VLOOKUP(B{r},BaseNTC,9,FALSE),"ESPESOR"))))')


def nueva_d(r):
    return (f'IF(OR(LEN(B{r})=0,H{r}="CARGA FIJA",H{r}="TINACO"),"",IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,3,FALSE),'
            f'IFERROR(VLOOKUP(B{r},BaseTuya,10,FALSE),IFERROR(VLOOKUP(B{r},BaseNTC,10,FALSE),""))))')


def nueva_f(r):
    return (f'IF(LEN(B{r})=0,0,IF(ISNUMBER(E{r}),E{r},IF(H{r}="TINACO",IF(N(K{r})>0,N(I{r})*N(J{r})/K{r},0),'
            f'IF(H{r}="CARGA FIJA",N(IFERROR(VLOOKUP(B{r},MATERIALES!$B$5:$E$84,4,FALSE),IFERROR(VLOOKUP(B{r},BaseTuya,11,FALSE),'
            f'IFERROR(VLOOKUP(B{r},BaseNTC,11,FALSE),0)))),N(C{r})*N(D{r})))))')


cambiadas = {'D': 0, 'F': 0, 'H': 0}


def cambiar(m):
    ref, atributos, f, resto = m.group(1), m.group(2), html.unescape(m.group(3)), m.group(4)
    columna = re.match(r'[A-Z]+', ref).group(0)
    for c, vieja, nueva_ in (('H', VIEJA_H, nueva_h), ('D', VIEJA_D, nueva_d), ('F', VIEJA_F, nueva_f)):
        if columna == c and (x := vieja.match(f)) and x.group(1) == ref[1:]:
            cambiadas[c] += 1
            # Sin el resultado guardado: lo pone tools/recalcular-libro.
            return f'<c r="{ref}"{atributos}><f>{esc(nueva_(int(x.group(1))))}</f></c>'
    return m.group(0)


ana = re.sub(r'<c r="([DFH]\d+)"([^>]*)><f>([^<]*)</f>(<v>[^<]*</v>|<v/>)?</c>', cambiar, ana)
if min(cambiadas.values()) < 300:
    falla(f'ANALISIS: se esperaban unas 400 formulas de cada columna y se cambiaron {cambiadas}')

# La lista del material: la de la base (y avisa si no esta, en lugar de prohibirlo).
lista_vieja = '<xm:f>MATERIALES!$B$5:$B$84</xm:f>'
if ana.count(lista_vieja) != 1:
    falla('ANALISIS: no esta la lista del material (MATERIALES!$B$5:$B$84)')
ana = ana.replace(lista_vieja, '<xm:f>ListaDeMateriales</xm:f>')
x14 = re.search(r'<x14:dataValidation type="list" ([^>]*)><x14:formula1><xm:f>ListaDeMateriales</xm:f>', ana)
otros = re.sub(r'(allowBlank|showInputMessage|showErrorMessage|errorStyle|errorTitle|error)="[^"]*" ?', '', x14.group(1))
avisa = ('errorStyle="warning" allowBlank="1" showInputMessage="1" showErrorMessage="1" '
         'errorTitle="Material que no está en la lista" error="Ese material no está en MATERIALES ni en BASE DE MATERIALES. Puedes '
         'dejarlo: escribe su peso volumétrico (o su carga directa) a mano. O agrégalo a TUS MATERIALES en BASE DE MATERIALES." ' + otros)
ana = ana.replace(x14.group(0), x14.group(0).replace(x14.group(1), avisa))

b2 = re.search(r'<c r="B2" s="(\d+)" t="s"><v>\d+</v></c>', ana)
if not b2:
    falla('ANALISIS: no esta la explicacion de B2')
ana = ana.replace(b2.group(0), texto('B2',
    'Elija el material de la lista (hojas MATERIALES y BASE DE MATERIALES: la de la NTC-CyA 2023 y los suyos) y capture el espesor: el peso '
    'volumétrico, la carga y "¿Lo calcula ETABS?" salen solos. Puede escribir encima de cualquier celda verde claro para cambiar su valor '
    'solo en ese uso.', b2.group(1)))
partes[archivo['ANALISIS']] = ana.encode('utf-8')

# ------------------------------------------------------------------ CARGAS: la columna «blq»

bloques = {}
for m in re.finditer(r'<c r="B(\d+)"[^>]*t="str"><f>"(\d+)\. "&amp;IF\(LEN\(CARGAS!E(\d+)\)=0', ana):
    bloques[int(m.group(3))] = int(m.group(1))

car = leer(archivo['CARGAS'])
corregidas = []
for fila_car, fila_ana in sorted(bloques.items()):
    m = re.search(r'<c r="P%d"( s="\d+")?><v>(\d+)</v></c>' % fila_car, car)
    if not m:
        falla(f'CARGAS!P{fila_car}: no tiene el renglon del bloque')
    if int(m.group(2)) != fila_ana:
        corregidas.append((fila_car, int(m.group(2)), fila_ana))
        car = car.replace(m.group(0), f'<c r="P{fila_car}"{m.group(1) or ""}><v>{fila_ana}</v></c>')

if len(bloques) != 40:
    falla(f'ANALISIS: se esperaban 40 bloques y hay {len(bloques)}')
partes[archivo['CARGAS']] = car.encode('utf-8')

# Los renglones ocultos de ANALISIS los dejo AplicarFiltro con la columna mal: un bloque oculto escondia el
# titulo del siguiente y dejaba a la vista el suyo («4. Baños» con los materiales de «Azotea con tinaco»). Se
# ponen como los dejaria la macro con la columna bien: a la vista los bloques de los usos que se muestran
# (CARGAS!D3 y D4) y ocultos, completos, los demas (b a b + 14, como AplicarFiltro).
ss = leer('xl/sharedStrings.xml')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si))) for si in re.findall(r'<si>(.*?)</si>', ss, re.S)]


def valor_car(ref):
    m = re.search(r'<c r="%s"([^>]*?)(?:/>|>(.*?)</c>)' % ref, car, re.S)
    if not m or not m.group(2):
        return ''
    v = re.search(r'<v>(.*?)</v>', m.group(2), re.S)
    if 't="s"' in m.group(1) and v:
        return comunes[int(v.group(1))]
    if 't="inlineStr"' in m.group(1):
        return html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', m.group(2))))
    return html.unescape(v.group(1)) if v else ''


sistema = valor_car('D3').strip().upper() or 'TODOS'
solo = valor_car('D4').strip().upper() != 'TODOS'
ocultos = set()
for fila_car, fila_ana in bloques.items():
    if not valor_car(f'B{fila_car}'):
        continue
    visible = (sistema == 'TODOS' or valor_car(f'D{fila_car}').strip().upper() == sistema) and (not solo or valor_car(f'C{fila_car}').strip() == '●')
    if not visible:
        ocultos.update(range(fila_ana, fila_ana + 15))


def ocultar(m):
    fila = int(m.group(1))
    attrs = re.sub(r' hidden="1"', '', m.group(2))
    return f'<row r="{fila}"{attrs}' + (' hidden="1"' if fila in ocultos else '') + m.group(3) + '>'


ana = re.sub(r'<row r="(\d+)"([^>]*?)(/?)>', ocultar, ana)
partes[archivo['ANALISIS']] = ana.encode('utf-8')

# ------------------------------------------------------------------ guardar

if hashlib.sha256(partes['xl/vbaProject.bin']).hexdigest() != huella_vba:
    falla('xl/vbaProject.bin cambio')

tmp = LIBRO + '.tmp'
with zipfile.ZipFile(tmp, 'w', zipfile.ZIP_DEFLATED) as z:
    for n in [n for n in orden if n in partes] + [nueva]:
        if n in partes:
            z.writestr(n, partes.pop(n))
os.replace(tmp, LIBRO)

print(f'{os.path.basename(LIBRO)}: hoja «{HOJA}» con {n_ntc} materiales de la NTC-CyA 2023 (renglones {F_NTC1} a {F_NTCN}) '
      f'y {RENGLONES_TUYOS} renglones para los tuyos ({F_TUS1} a {F_TUSN}); lista de ANALISIS de {LISTA} lugares.')
print(f'  ANALISIS: {cambiadas["D"]} formulas de Peso vol. (D), {cambiadas["F"]} de Carga (F) y {cambiadas["H"]} de Tipo (H) con la base.')
print(f'  CARGAS «blq»: {len(corregidas)} de 40 corregidas (' + ', '.join(f'P{a}: {b} → {c}' for a, b, c in corregidas[:4]) + ', …).')
print(f'  ANALISIS: {len(ocultos)} renglones ocultos, los de los bloques de los usos que no se muestran (como AplicarFiltro).')
print(f'  xl/vbaProject.bin igual ({huella_vba[:16]}…). Falta: tools/recalcular-libro (tiene que decir LISTO).')
