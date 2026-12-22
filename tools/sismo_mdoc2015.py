#!/usr/bin/env python3
"""
Corrige «1. ANALISIS SISMICO DINAMICO.xlsm» contra el MDOC CFE Sismo 2015 y le agrega la hoja
«TIPOS DE ESTRUCTURA» (secciones 3.3 a 3.15). Trabaja sobre el XML del libro, sin Excel.

LAS MACROS NO SE TOCAN: el vbaProject.bin se copia tal cual. Solo se corrige a que macro
llaman dos botones (eso esta en el dibujo de la hoja, no en el codigo):
  - hoja «IRRE.»: «Importar_ETABS_Todo» no existe en el libro -> Crear_Y_Llenar_Desde_ETABS.
  - «CENTRO DE MASAS Y RIGIDECES»: «Macro1» existe en Módulo1 y en Módulo7 (nombre ambiguo,
    Excel no sabe cual correr) -> Módulo1.Macro1, que es la que llena esa hoja.

Correcciones de calculo (cada una con su inciso):
 ESPECTRO (ER)
  1. Fsit, zona B, terreno III: 3.0 − 0.3(a0r − 50)/50 (tabla 1.9); el libro tenia 0.4.
  2. Fsit, zona D, terrenos II y III: el libro cambiaba a 1.408 / 1.535 con a0r >= 490; la
     tabla 1.9 no trae ese caso: con a0r = 490 la ecuacion da 1.6 / 1.7 (a0r ya va limitado
     a 490 en C7).
  3. Factor de importancia FIE (tabla 1.4): A+ = 1.75, A1 y A2 = 1.5, B1 y B2 = 1.0. El libro
     aplicaba 1.5 a todo el grupo A y no usaba la celda FIE. Ahora C11 lo calcula y a0 y c se
     multiplican por el, despues de los limites de la tabla 1.11 (3.1.6.1 paso 8).
  4. Redundancia (3.3.1.4): si no se cumple la condicion 10 u 11 de regularidad o la
     estructura es fuertemente irregular, ρ no puede pasar de 1. Se toma de IRREGULARIDADES.
  5. Factor correctivo por irregularidad α (3.3.2.4, tabla 3.2): sale de IRREGULARIDADES (la
     hoja que llena la macro), ya no se captura a mano.
  6. El aviso «Valor PRODISIS» (Fres de terreno Tipo I) tenia «C1» en lugar de «CI» y no
     incluia DI: ahora sale para cualquier zona con terreno Tipo I.
 CORTANTE BASAL X / Y (3.3.6.3)
  7. a(Te0, β) era la ordenada YA REDUCIDA (ax, ay) y luego se volvia a dividir entre Q'Rρ:
     el minimo 0.7·a(Te0)·Acd/(Q'Rρ) salia de 2 a 4 veces menor. Ahora es la ordenada
     elastica Sa(Te0) (y Acd si se activo).
  8. Q'(Te0) y R(Te0) se tomaban como Q y Ro; ahora se evaluan en Te0 (ecs. 2.2 y 2.4) y
     β(Te0) tambien (antes β(0)). En Y se usan los de Y (antes Ro y β de X).
  9. a(0, β) para el minimo a0·β/(Q'(0)R(0)ρ) era la ordenada reducida: ahora la elastica.
 10. Las busquedas empezaban en el renglon de titulos (B18): ahora en el primer periodo.
 11. Los dos ultimos puntos del espectro X (9.99 y 10 s) no estaban en la hoja y salian en
     cero en el archivo de texto SX: se agregan.
 VO MIN
 12. W0 era #REF!: ahora es el peso total WT de CORTANTE BASAL X.

Uso: python3 tools/sismo_mdoc2015.py ORIGEN.xlsm DESTINO.xlsm
"""
import html
import re
import sys
import zipfile

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
zin = zipfile.ZipFile(ORIGEN)
orden = zin.namelist()
partes = {n: zin.read(n) for n in orden}
vba_original = partes['xl/vbaProject.bin']


def leer(n):
    return partes[n].decode('utf-8')


def poner(n, t):
    partes[n] = t.encode('utf-8')


wb = leer('xl/workbook.xml')
rels = leer('xl/_rels/workbook.xml.rels')
destinos = {m.group(1): m.group(2) for m in re.finditer(r'<Relationship Id="([^"]+)" Type="[^"]+/worksheet" Target="([^"]+)"', rels)}
hojas = {html.unescape(m.group(1)): 'xl/' + destinos[m.group(2)]
         for m in re.finditer(r'<sheet name="([^"]+)" sheetId="\d+"(?: state="\w+")? r:id="([^"]+)"/>', wb)}

ER = "'ESPECTRO (ER) MOC 2015'"
EPR = "'ESPECTRO (EPR) MOC 2015 '"
TP = "'TIPOS DE ESTRUCTURA'"
IRR = 'IRREGULARIDADES'


def esc(s):
    return html.escape(s, quote=False)


def celda(x, ref, formula, valor=None, texto=False):
    """Pone la formula en la celda (con su estilo); la celda no debe ser formula compartida."""
    m = re.search(r'<c r="%s"([^>]*?)(/>|>(.*?)</c>)' % ref, x, re.S)
    assert m, ref
    attrs, interior = m.group(1), m.group(3) or ''
    assert 't="shared"' not in interior, ref + ' es formula compartida'
    estilo = re.search(r' s="\d+"', attrs)
    estilo = estilo.group(0) if estilo else ''
    if valor is None:
        v = re.search(r'<v>(.*?)</v>', interior)
        valor = v.group(1) if v else ''
        texto = texto or ('t="str"' in attrs) or ('t="s"' in attrs and False)
    tipo = ' t="str"' if texto else ''
    nueva = '<c r="%s"%s%s><f>%s</f><v>%s</v></c>' % (ref, estilo, tipo, esc(formula), valor)
    return x[:m.start()] + nueva + x[m.end():]


# ---------------------------------------------------------------- ESPECTRO (ER)
p = hojas['ESPECTRO (ER) MOC 2015']
x = leer(p)
x = celda(x, 'AN52', '3-0.3*(($C$7-50)/50)', '1.73042')
x = celda(x, 'AN57', '2.1-0.5*(($C$7-200)/290)')
x = celda(x, 'AN58', '2.3-0.6*(($C$7-200)/290)')
x = celda(x, 'W12', 'IF($C$6="I","Fres terreno Tipo I: valor de PRODISIS (tabla 1.10)","")', '', texto=True)
x = celda(x, 'C11', 'IF(C4="A+",1.75,IF(OR(C4="A1",C4="A2"),1.5,1))', '1')
lim_a0 = 'IF(R16*C7<AL29,AL29,IF(R16*C7>AM29,AM29,R16*C7))'
x = celda(x, 'C8', '%s*$C$11' % lim_a0)
x = celda(x, 'C9', 'IF(S16*%s<AL30,AL30,IF(S16*%s>AM30,AM30,S16*%s))*$C$11' % (lim_a0, lim_a0, lim_a0))

# Lo que sale de IRREGULARIDADES (los renglones dependen del numero de niveles: por su texto).
def irr(col, texto):
    return "INDEX(%s!$%s:$%s,MATCH(\"%s\",%s!$B:$B,0))" % (IRR, col, col, texto, IRR)


rho_max = ('IFERROR(IF(OR(%s="NO CUMPLE",%s="NO CUMPLE",%s="SI"),1,1.25),1.25)'
           % (irr('G', '10.-*'), irr('G', '11.-*'), irr('E', 'Fuertemente irregular (3.3.2.3)')))
x = celda(x, 'AK11', '"ρ máx (3.3.1.4)"', 'ρ máx (3.3.1.4)', texto=True)
x = celda(x, 'AK12', rho_max, '1.25')
x = re.sub(r'<c r="Q8"[^>]*>.*?</c>', '<c r="Q8" s="152"><f>MIN(IF(V9=2,1,IF(V9&lt;2,0.8,1.25)),$AK$12)</f><v>1</v></c>', x, count=1)
x = re.sub(r'<c r="Q9"[^>]*>.*?</c>', '<c r="Q9" s="152"><f>MIN(IF(V10=2,1,IF(V10&lt;2,0.8,1.25)),$AK$12)</f><v>1.25</v></c>', x, count=1)

# Tipo de estructura (secciones 3.3 a 3.15): si se pide aplicar, Q, Ro y ζ salen de la tabla.
aplica = "%s!$C$5=\"SI\"" % TP


def de_tipo(col_tabla, manual):
    v = "%s!$%s$7" % (TP, col_tabla)
    return 'IF(AND(%s,ISNUMBER(%s)),%s,%s)' % (aplica, v, v, manual)


x = celda(x, 'Q4', de_tipo('E', '0.05'))
x = celda(x, 'Q5', de_tipo('C', '2'))
x = celda(x, 'Q6', de_tipo('C', '2'))
x = celda(x, 'Q7', de_tipo('D', '2'))
alfa = 'IFERROR(IF(ISNUMBER(%s),%s,1),1)' % (irr('E', 'Factor correctivo*'), irr('E', 'Factor correctivo*'))
x = re.sub(r'<c r="Q10"[^>]*>.*?</c>',
           '<c r="Q10" s="152"><f>%s</f><v>0.8</v></c>' % esc('IF(AND(%s,%s!$F$7="NO"),1,%s)' % (aplica, TP, alfa)), x, count=1)
poner(p, x)

# ---------------------------------------------------------------- CORTANTE BASAL X y Y
for hoja, eje in (('CORTANTE BASAL X', 'X'), ('CORTANTE BASAL Y', 'Y')):
    p = hojas[hoja]
    x = leer(p)
    m8 = "$M$8" if eje == 'X' else "'CORTANTE BASAL X'!$M$8"

    def busca(col):
        return 'IF(%s="ER",VLOOKUP($C$12,%s!$B$19:$S$1019,%d),VLOOKUP($C$12,%s!$B$19:$S$1019,%d))' % (m8, ER, col, EPR, col)

    x = celda(x, 'C44', busca(2))                         # β(Te0)
    x = celda(x, 'C45', busca(6 if eje == 'X' else 7))    # Q'(Te0)
    x = celda(x, 'C46', busca(10))                        # R(Te0)
    acd = 'IF(IF(%s="ER",%s!$S$8,%s!$S$8)="Si",%s,1)' % (m8, ER, EPR, busca(3))
    x = celda(x, 'C57', '%s*%s' % (busca(15), acd))       # Sa(Te0) elastica · Acd
    x = celda(x, 'C69', 'IF(%s="ER",%s!P19,%s!P19)' % (m8, ER, EPR))   # a0 elastica
    if eje == 'X':
        filas = ''
        for t, r in ((1007, 1018), (1008, 1019)):
            filas += ('<row r="%d" spans="20:20"><c r="T%d" s="129"><f>%s</f><v>0</v></c></row>'
                      % (t, t, esc("IF($M$8=\"ER\",%s!R%d,%s!R%d)" % (ER, r, EPR, r))))
        x = x.replace('</sheetData>', filas + '</sheetData>', 1)
        x = re.sub(r'<dimension ref="([A-Z]+\d+):([A-Z]+)\d+"/>', r'<dimension ref="\1:\g<2>1008"/>', x, count=1)
    poner(p, x)

# ---------------------------------------------------------------- VO MIN
p = hojas['VO MIN']
x = leer(p)
x = re.sub(r'<c r="B4"[^>]*>.*?</c>', '<c r="B4" s="34"><f>\'CORTANTE BASAL X\'!C4</f><v>0</v></c>', x, count=1)
poner(p, x)

# ---------------------------------------------------------------- botones (solo a que macro llaman)
v1 = partes['xl/drawings/vmlDrawing1.vml']
assert b'[0]!Importar_ETABS_Todo' in v1
partes['xl/drawings/vmlDrawing1.vml'] = v1.replace(b'[0]!Importar_ETABS_Todo', b'[0]!Crear_Y_Llenar_Desde_ETABS')
v9 = partes['xl/drawings/vmlDrawing9.vml']
assert b'<x:FmlaMacro>[0]!Macro1</x:FmlaMacro>' in v9
partes['xl/drawings/vmlDrawing9.vml'] = v9.replace(b'<x:FmlaMacro>[0]!Macro1</x:FmlaMacro>',
                                                    '<x:FmlaMacro>[0]!Módulo1.Macro1</x:FmlaMacro>'.encode('utf-8'))

# ---------------------------------------------------------------- hoja TIPOS DE ESTRUCTURA
# (Clave, Q, Ro, ζe, ¿aplica α por irregularidad?, nota). Vacio = se queda lo capturado.
TIPOS = [
    ('3.3 TIPO 1 EDIFICIOS', '', '', '', 'SI', 'Q 3.3.1.1 (4, 3, 2, 1.5 o 1.25), Ro 3.3.1.3 (2, 2.5 o 3), ζe tabla 3.1: se capturan en ESPECTRO (ER)'),
    ('3.4 TIPO 2 INDUSTRIAL I · BAJA ALTURA · ACERO', 2, 1.8, '', 'NO', 'h/b ≤ 0.5 · tabla 4.2 · ζe tabla 4.1 · sin α (3.4.7)'),
    ('3.4 TIPO 2 INDUSTRIAL I · BAJA ALTURA · CONCRETO', 1.5, 1.8, 0.05, 'NO', 'tabla 4.2 · sin α (3.4.7)'),
    ('3.4 TIPO 2 INDUSTRIAL I · GRAN ALTURA · ACERO', 1.25, 2, '', 'NO', 'h/b > 0.5 · tabla 4.2 · ζe tabla 4.1'),
    ('3.4 TIPO 2 INDUSTRIAL I · GRAN ALTURA · CONCRETO', 1.25, 2, 0.05, 'NO', 'tabla 4.2'),
    ('3.4 TIPO 2 INDUSTRIAL II · ACERO', 2, 2, '', 'NO', 'tabla 4.2 · ζe tabla 4.1'),
    ('3.4 TIPO 2 INDUSTRIAL II · CONCRETO', 1.5, 2, 0.05, 'NO', 'tabla 4.2'),
    ('3.4 TIPO 2 INDUSTRIAL III · ACERO', 1.8, 2, '', 'NO', 'tabla 4.2 · ζe tabla 4.1'),
    ('3.4 TIPO 2 INDUSTRIAL III · CONCRETO', 1.5, 2, 0.05, 'NO', 'tabla 4.2'),
    ('3.5 TIPO 3 PÉNDULOS INVERTIDOS Y APÉNDICES', 1, 1.25, '', 'SI', 'sin reducir V por el periodo ni el momento de volteo (3.5.1)'),
    ('3.6 TIPO 4 MUROS DE RETENCIÓN · CANTILIVER', '', 1.6, '', 'NO', 'método seudoestático (3.6.2); Ro tabla 6.1'),
    ('3.6 TIPO 4 MUROS DE RETENCIÓN · CON CONTRAFUERTE', '', 1.8, '', 'NO', 'método seudoestático (3.6.2); Ro tabla 6.1'),
    ('3.6 TIPO 4 MUROS DE RETENCIÓN · GRAVEDAD', '', 1.1, '', 'NO', 'método seudoestático (3.6.2); Ro tabla 6.1'),
    ('3.6 TIPO 4 MUROS DE RETENCIÓN · RESTRINGIDOS', '', 1.6, '', 'NO', 'método seudoestático (3.6.2); Ro tabla 6.1'),
    ('3.7 TIPO 5 CHIMENEAS Y SILOS · CONCRETO', 2, 1.25, 0.03, 'NO', '3.7.3 a 3.7.5 · al menos 10 segmentos'),
    ('3.7 TIPO 5 CHIMENEAS Y SILOS · ACERO', 2, 1.25, 0.02, 'NO', '3.7.3 a 3.7.5 · al menos 10 segmentos'),
    ('3.8 TIPO 6 TANQUES ACERO · NO ANCLADOS (PATA DE ELEFANTE)', 2, 1.25, '', 'NO', 'tabla 8.1 · presiones impulsivas y convectivas 3.8.4'),
    ('3.8 TIPO 6 TANQUES ACERO · NO ANCLADOS (DIAMANTE)', 1.25, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.8 TIPO 6 TANQUES ACERO · ANCLADOS PERNOS NO DÚCTILES', 1.25, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.8 TIPO 6 TANQUES ACERO · ANCLADOS PERNOS DÚCTILES', 3, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.8 TIPO 6 TANQUES ACERO · SOBRE PEDESTALES DÚCTILES', 3, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.8 TIPO 6 TANQUES CONCRETO REFORZADO', 1.25, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.8 TIPO 6 TANQUES CONCRETO PRESFORZADO', 1, 1.25, '', 'NO', 'tabla 8.1'),
    ('3.9 TIPO 7 PUENTES', '', 1.5, 0.05, 'NO', 'Q por demanda de ductilidad (tabla 9.4); grupo A: espectro × 1.5 (tabla 9.1); servicio 1/5.5'),
    ('3.10 TIPO 8 TUBERÍAS ENTERRADAS', 1, 1, '', 'NO', 'por deformación del terreno (3.10); soportadas: según el soporte'),
    ('3.11 TIPO 9 PRESAS', 1, 1, '', 'NO', 'no se reduce por Q ni R (3.11); análisis según tablas 11.6 a 11.10'),
    ('3.12 TIPO 10 AISLAMIENTO Y DISIPACIÓN', '', '', '', 'NO', 'ζ efectivo del sistema (3.12); aisladores y disipadores con su modelo'),
    ('3.13 TIPO 11 TORRES DE TELECOMUNICACIÓN', 1, 1, 0.02, 'NO', '3.13.3 a 3.13.5'),
    ('3.14 TIPO 12 TÚNELES Y LUMBRERAS', '', '', '', 'NO', 'por deformaciones del suelo (3.14); no usa espectro reducido'),
    ('3.15 TIPO 13 AEROGENERADORES', 2, 1.5, 0.01, 'NO', 'ζ máx = 1 % (3.15.5) · al menos 10 segmentos'),
]

# Estilos que ya trae el libro (titulo, etiqueta, captura, encabezado, dato).
S_TIT, S_ETQ, S_CAP, S_ENC, S_DATO = 434, 20, 34, 245, 36

cad = leer('xl/sharedStrings.xml')
comunes = re.findall(r'<si>.*?</si>', cad, re.S)
nuevas = []


def s(texto):
    nuevas.append('<si><t xml:space="preserve">%s</t></si>' % esc(texto))
    return len(comunes) + len(nuevas) - 1


def c_txt(ref, texto, estilo):
    return '<c r="%s" s="%d" t="s"><v>%d</v></c>' % (ref, estilo, s(texto))


def c_num(ref, v, estilo):
    return '<c r="%s" s="%d"><v>%s</v></c>' % (ref, estilo, v)


def c_f(ref, f, estilo, texto=False, v=''):
    return '<c r="%s" s="%d"%s><f>%s</f><v>%s</v></c>' % (ref, estilo, ' t="str"' if texto else '', esc(f), v)


filas = []
filas.append('<row r="1">%s</row>' % c_txt('B1', 'TIPOS DE ESTRUCTURA · MDOC CFE SISMO 2015 (tabla 2.1, secciones 3.3 a 3.15)', S_TIT))
filas.append('<row r="2">%s</row>' % c_txt('B2', 'Q, Ro y ζe recomendados por sección. Con «Aplicar» = SI pasan a ESPECTRO (ER); vacío = se queda lo capturado ahí.', S_ETQ))
filas.append('<row r="4">%s%s</row>' % (c_txt('B4', 'Tipo de estructura', S_ETQ), c_txt('C4', TIPOS[0][0], S_CAP)))
filas.append('<row r="5">%s%s</row>' % (c_txt('B5', '¿Aplicar al espectro ER?', S_ETQ), c_txt('C5', 'NO', S_CAP)))
filas.append('<row r="6">%s%s%s%s%s</row>' % (c_txt('B6', 'Recomendado', S_ENC), c_txt('C6', 'Q', S_ENC), c_txt('D6', 'Ro', S_ENC),
                                              c_txt('E6', 'ζe', S_ENC), c_txt('F6', '¿α por irregularidad?', S_ENC)))
fila7 = c_txt('B7', 'de la tabla', S_ETQ)
for k, col in enumerate('CDEF'):
    fila7 += c_f('%s7' % col, 'IFERROR(IF(INDEX($%s$12:$%s$60,MATCH($C$4,$B$12:$B$60,0))="","",INDEX($%s$12:$%s$60,MATCH($C$4,$B$12:$B$60,0))),"")'
                 % (col, col, col, col), S_DATO, texto=True)
filas.append('<row r="7">%s</row>' % fila7)
filas.append('<row r="8">%s%s</row>' % (c_txt('B8', 'Nota', S_ETQ),
                                        c_f('C8', 'IFERROR(INDEX($G$12:$G$60,MATCH($C$4,$B$12:$B$60,0)),"")', S_ETQ, texto=True)))
filas.append('<row r="11">%s</row>' % ''.join(c_txt('%s11' % c, t, S_ENC) for c, t in
                                              zip('BCDEFG', ['Sección · tipo', 'Q', 'Ro', 'ζe', '¿α?', 'Notas / método'])))
for i, (clave, q, ro, z, a, nota) in enumerate(TIPOS):
    r = 12 + i
    cs = c_txt('B%d' % r, clave, S_DATO)
    for col, v in zip('CDE', (q, ro, z)):
        cs += c_num('%s%d' % (col, r), v, S_DATO) if v != '' else '<c r="%s%d" s="%d"/>' % (col, r, S_DATO)
    cs += c_txt('F%d' % r, a, S_DATO) + c_txt('G%d' % r, nota, S_DATO)
    filas.append('<row r="%d">%s</row>' % (r, cs))
ult = 12 + len(TIPOS) - 1
hoja_tipos = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
              '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
              'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
              '<sheetPr><tabColor rgb="FF1F3864"/><pageSetUpPr fitToPage="1"/></sheetPr><dimension ref="B1:G%d"/>' % ult +
              '<sheetViews><sheetView showGridLines="0" workbookViewId="0"/></sheetViews><sheetFormatPr defaultRowHeight="15"/>'
              '<cols><col min="1" max="1" width="2" customWidth="1"/><col min="2" max="2" width="58" customWidth="1"/>'
              '<col min="3" max="5" width="9" customWidth="1"/><col min="6" max="6" width="12" customWidth="1"/>'
              '<col min="7" max="7" width="70" customWidth="1"/></cols>'
              '<sheetData>%s</sheetData>' % ''.join(filas) +
              '<dataValidations count="2"><dataValidation type="list" allowBlank="1" showErrorMessage="1" sqref="C4">'
              '<formula1>$B$12:$B$%d</formula1></dataValidation>' % ult +
              '<dataValidation type="list" allowBlank="1" showErrorMessage="1" sqref="C5"><formula1>"SI,NO"</formula1></dataValidation>'
              '</dataValidations><printOptions horizontalCentered="1"/>'
              '<pageMargins left="0.5" right="0.5" top="0.75" bottom="0.75" header="0.3" footer="0.3"/>'
              '<pageSetup paperSize="1" orientation="landscape" fitToWidth="1" fitToHeight="0"/></worksheet>')
# Areas de impresion: lo que sale en la memoria (2.3.1 a 2.3.7) y al imprimir, como en la memoria
# modelo. Sin ellas saldria lo usado de la hoja (el espectro trae 1001 renglones).
AREAS = {
    # La tabla de condiciones: en la memoria sale al ancho de la hoja, partida en 2 o 3 paginas
    # entre una condicion y otra (nunca a media celda combinada).
    # Hasta la columna G (CUMPLE / NO CUMPLE), como en la memoria modelo: sin los «DATOS
    # AUXILIARES» de H:I (areas de cortante y dimensiones que usan las condiciones 10 y 11),
    # que achicaban la tabla una cuarta parte.
    'IRREGULARIDADES': ['$B$1:$G$120'],
    # Datos y tabla hasta Te = 5 s (renglon 519). La grafica va aparte en la memoria, sola y
    # por su nombre (CatalogoMemoria: «#Gráfico 2» en ER, «#Gráfico 1» en EPR); un area sobre
    # las graficas traia tambien la captura azul de PRODISIS que esta junto a ellas.
    'ESPECTRO (ER) MOC 2015': ['$A$1:$T$519'],
    'ESPECTRO (EPR) MOC 2015 ': ['$A$1:$T$519'],
    # Una pagina hasta donde acaba la grafica (renglon 42) y otra con lo demas, como en la
    # memoria modelo; hasta la columna I.
    'CORTANTE BASAL X': ['$A$1:$I$42', '$A$43:$I$80'],
    'CORTANTE BASAL Y': ['$A$1:$I$42', '$A$43:$I$80'],
    # Toda la hoja: dimensiones, cortantes, excentricidades, revision de minimos y momentos,
    # con la formula de Mo (cuadro de texto en A87, que llega al renglon 89). En la memoria
    # sale en las paginas que hagan falta, cortada entre un apartado y otro.
    'MOMENTOS TORSIONANTES DINAMICO': ['$A$1:$L$89'],
    # Solo las tablas de derivas, hasta «¿CUMPLE?» (J en servicio, K en colapso), como en la
    # memoria modelo: sin la tabla de distorsiones de M:O, que hacia la imagen el doble de ancha.
    'DESPLAZAMIENTOS HORIZONTALES': ['$B$1:$J$35', '$B$36:$K$69'],
}
# En cada pagina del espectro se repite el encabezado de la tabla (renglon 18).
TITULOS = {'ESPECTRO (ER) MOC 2015': '$18:$18', 'ESPECTRO (EPR) MOC 2015 ': '$18:$18'}
orden_hojas = [html.unescape(m) for m in re.findall(r'<sheet name="([^"]+)"', wb)]
dn = re.search(r'<definedNames>(.*?)</definedNames>', wb, re.S)
lista = [d for d in re.findall(r'<definedName [^>]*>.*?</definedName>', dn.group(1), re.S)
         if not (re.search(r'name="_xlnm\.Print_(Area|Titles)"', d) and int(re.search(r'localSheetId="(\d+)"', d).group(1)) in
                 {orden_hojas.index(h) for h in AREAS})]
for h, filas in TITULOS.items():
    q = "'%s'" % h.replace("'", "''")
    lista.append('<definedName name="_xlnm.Print_Titles" localSheetId="%d">%s</definedName>' % (orden_hojas.index(h), esc(q + '!' + filas)))
for h, bloques in AREAS.items():
    q = "'%s'" % h.replace("'", "''")
    lista.append('<definedName name="_xlnm.Print_Area" localSheetId="%d">%s</definedName>'
                 % (orden_hojas.index(h), esc(','.join(q + '!' + b for b in bloques))))


def _orden(d):
    hs = re.search(r'localSheetId="(\d+)"', d)
    return (re.search(r'name="([^"]+)"', d).group(1).lower(), int(hs.group(1)) if hs else -1)


lista.sort(key=_orden)
wb = wb[:dn.start(1)] + ''.join(lista) + wb[dn.end(1):]

n_hoja = max(int(n) for n in re.findall(r'xl/worksheets/sheet(\d+)\.xml', ' '.join(partes))) + 1
ruta_tipos = 'xl/worksheets/sheet%d.xml' % n_hoja
poner(ruta_tipos, hoja_tipos)
rid = 'rIdTipos1'
poner('xl/_rels/workbook.xml.rels', rels.replace('</Relationships>',
      '<Relationship Id="%s" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" '
      'Target="worksheets/sheet%d.xml"/></Relationships>' % (rid, n_hoja)))
sheet_id = max(int(v) for v in re.findall(r'sheetId="(\d+)"', wb)) + 1
# Al final de la lista: asi no cambian los indices (localSheetId) de los nombres del libro.
wb = wb.replace('</sheets>', '<sheet name="TIPOS DE ESTRUCTURA" sheetId="%d" r:id="%s"/></sheets>' % (sheet_id, rid), 1)
wb = re.sub(r'<calcPr([^>]*?)/>', lambda m: '<calcPr%s fullCalcOnLoad="1"/>' % re.sub(r' fullCalcOnLoad="\w+"', '', m.group(1)), wb, count=1)
poner('xl/workbook.xml', wb)
ct = leer('[Content_Types].xml')
ct = ct.replace('</Types>', '<Override PartName="/%s" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>' % ruta_tipos)
partes['xl/sharedStrings.xml'] = re.sub(r'(<sst [^>]*?)count="\d+" uniqueCount="\d+"',
                                        lambda m: '%scount="%d" uniqueCount="%d"' % (m.group(1), len(comunes) + len(nuevas), len(comunes) + len(nuevas)),
                                        cad, count=1).replace('</sst>', ''.join(nuevas) + '</sst>').encode('utf-8')

# Sin calcChain: Excel lo rehace (las formulas nuevas no estan en el).
if 'xl/calcChain.xml' in partes:
    del partes['xl/calcChain.xml']
    ct = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', ct)
    poner('xl/_rels/workbook.xml.rels', re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', leer('xl/_rels/workbook.xml.rels')))
poner('[Content_Types].xml', ct)

assert partes['xl/vbaProject.bin'] is vba_original   # las macros, intactas
with zipfile.ZipFile(DESTINO, 'w', zipfile.ZIP_DEFLATED) as z:
    for n in [n for n in orden if n in partes] + [n for n in partes if n not in orden]:
        z.writestr(n, partes[n])
print('Listo:', DESTINO, '· hoja nueva:', ruta_tipos, '·', len(TIPOS), 'tipos')
