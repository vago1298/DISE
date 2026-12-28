#!/usr/bin/env python3
"""
«6. Cadenas y Castillos.xlsm»: lo que le faltaba para seguir en todo la NTC-Mampostería 2023.

El libro ya se habia corregido contra la NTC 2023 (tools/corregir_cadenas_castillos.py) y luego se
rearmo en formato vertical con macros (tools/formato_cadenas_castillos.py). Quedaron pendientes:

  1. La longitud de los extremos del castillo con estribos a hc/2 se calculaba con máx(2hc, 40 cm),
     que es la de la edición 2017. La 2023 (6.2.3.2) pide H0 = máx(H/6, 400 mm), con H la altura
     libre del muro, y el libro no tenia H: se agrega como dato (L7) y la columna I de la tabla 2
     calcula H0 con él.
  2. Esa zona de los extremos es solo de los castillos («en cada extremo de los castillos»): en las
     dalas (CC, CD, CI) la separacion en extremos y H0 salen «N/A».
  3. No se revisaba el diametro de la barra longitudinal más gruesa contra un sexto de la menor
     dimension de la seccion (4.2.2.1.2): revision nueva en la columna M de la tabla 2.
  4. La tabla de varillas tenia el #2 con 0.32 cm² (el nominal es 0.3167): ahora el diametro, el
     area, el peso y el perimetro salen de la regla del catalogo de CadLink (n/8 de pulgada).
  5. Rotulos con el inciso exacto de lo que calculan.

Trabaja sobre el XML del libro, sin Excel. Solo cambia xl/worksheets/sheet1.xml y
xl/sharedStrings.xml (y xl/workbook.xml si hiciera falta pedir el recalculo al abrir): las macros
(xl/vbaProject.bin), los dibujos y botones, los estilos y los nombres quedan byte por byte iguales.
No se insertan ni se borran renglones o columnas y ninguna celda cambia de lugar.

Antes de cambiar cada formula comprueba que la que encuentra es la que espera; si no, se detiene
sin escribir nada (asi no se aplica en silencio a otra version del libro).

Uso:
    git -C /projects/sandbox/DISE show HEAD:"client/src/CadLink.App/Plantillas/Hojas/6. Cadenas y Castillos.xlsm" > /tmp/castillos-git.xlsm
    python3 tools/ntc2023_castillos.py /tmp/castillos-git.xlsm "client/src/CadLink.App/Plantillas/Hojas/6. Cadenas y Castillos.xlsm"
    dotnet tools/recalcular-libro/bin/Debug/net8.0/recalcular-libro.dll "client/src/CadLink.App/Plantillas/Hojas/6. Cadenas y Castillos.xlsm"

El destino se escribe primero en DESTINO.tmp y luego se renombra: nadie lee un libro a medias.
"""
import html
import math
import os
import re
import sys
import zipfile

if len(sys.argv) != 3:
    sys.exit(__doc__)

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
HOJA = 'Cadenas y Castillos'
HOJA_XML = 'xl/worksheets/sheet1.xml'
TEXTOS_XML = 'xl/sharedStrings.xml'


def falla(mensaje):
    sys.exit('ntc2023_castillos: ' + mensaje +
             '\nEl libro de origen no es la version que espera este script: no se escribio nada.')


zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
intactas = {n: b for n, b in partes.items() if n not in (HOJA_XML, TEXTOS_XML, 'xl/workbook.xml')}

wb = partes['xl/workbook.xml'].decode('utf-8')
rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
m = re.search(r'<sheet name="%s"[^>]*r:id="([^"]+)"' % re.escape(HOJA), wb)
if not m or not re.search(r'Id="%s"[^>]*Target="worksheets/sheet1\.xml"' % m.group(1), rels):
    falla('no encontre la hoja «%s» en xl/worksheets/sheet1.xml' % HOJA)

x = partes[HOJA_XML].decode('utf-8')
ss = partes[TEXTOS_XML].decode('utf-8')
si_xml = re.findall(r'<si>.*?</si>', ss, re.S)
textos = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', s, re.S))) for s in si_xml]


# ------------------------------------------------------------------ leer y escribir celdas
def esc(s):
    return html.escape(str(s), quote=False)


def patron(ref):
    return re.compile(r'<c r="%s"[^>]*?(?:/>|>.*?</c>)' % ref, re.S)


def xml_de(ref):
    """El XML de la celda (o None si no existe); falla si esta repetida."""
    ms = patron(ref).findall(x)
    if len(ms) > 1:
        falla('la celda %s esta repetida en la hoja' % ref)
    return ms[0] if ms else None


def leer(ref):
    """(estilo, tipo, formula, valor) de la celda; valor como numero, texto o None."""
    c = xml_de(ref)
    if c is None:
        return None, None, None, None
    abre = c[:c.index('>') + 1]
    s = re.search(r'\ss="(\d+)"', abre)
    t = re.search(r'\st="(\w+)"', abre)
    t = t.group(1) if t else None
    f = re.search(r'<f>(.*?)</f>', c, re.S)
    f = html.unescape(f.group(1)) if f else None
    v = re.search(r'<v>(.*?)</v>', c, re.S)
    v = html.unescape(v.group(1)) if v else None
    if t == 's' and v is not None:
        v = textos[int(v)]
    elif t == 'inlineStr':
        v = html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', c, re.S)))
    elif t in ('str', 'e'):
        pass
    elif v is not None:
        v = float(v)
    return (s.group(1) if s else '0'), t, f, v


def num(ref):
    """El numero de una celda de dato (None si esta vacia, como la ve una formula: «»)."""
    v = leer(ref)[3]
    return v if isinstance(v, float) else None


def texto(ref):
    v = leer(ref)[3]
    return '' if v is None else str(v)


def poner(ref, nuevo, estilo_esperado=None, formula_esperada=None, debe_estar_vacia=False):
    """Cambia la celda «ref» por «nuevo», comprobando antes lo que hay."""
    global x
    c = xml_de(ref)
    if c is None:
        falla('no existe la celda %s' % ref)
    s, _, f, v = leer(ref)
    if estilo_esperado is not None and s != str(estilo_esperado):
        falla('%s tiene el estilo s="%s" y se esperaba s="%s"' % (ref, s, estilo_esperado))
    if formula_esperada is not None and f != formula_esperada:
        falla('%s tiene la formula\n    =%s\n  y se esperaba\n    =%s' % (ref, f, formula_esperada))
    if debe_estar_vacia and (f is not None or v not in (None, '')):
        falla('%s deberia estar vacia (es parte de una celda combinada) y trae «%s»' % (ref, f or v))
    x = x.replace(c, nuevo, 1)


def con_formula(ref, estilo, formula, valor):
    """La celda con su formula y el resultado guardado (texto, numero o error)."""
    f = esc(formula)
    if isinstance(valor, str):
        if valor.startswith('#'):
            return '<c r="%s" s="%s" t="e"><f>%s</f><v>%s</v></c>' % (ref, estilo, f, valor)
        return '<c r="%s" s="%s" t="str"><f>%s</f><v>%s</v></c>' % (ref, estilo, f, esc(valor))
    return '<c r="%s" s="%s"><f>%s</f><v>%s</v></c>' % (ref, estilo, f, repr(float(valor)))


def con_resultado(ref, formula, valor):
    """La misma formula de la celda, con otro resultado guardado."""
    s, _, f, _ = leer(ref)
    if f != formula:
        falla('%s tiene la formula\n    =%s\n  y se esperaba\n    =%s' % (ref, f, formula))
    poner(ref, con_formula(ref, s, formula, valor))


def cambiar_rotulo(ref, viejo, nuevo):
    """
    Cambia el texto de un rotulo. Si su texto compartido (t="s") solo lo usa esta celda, se cambia
    en xl/sharedStrings.xml; si lo usan otras, solo esta celda pasa a texto en linea.
    """
    global x
    s, t, f, v = leer(ref)
    if v != viejo:
        falla('%s dice «%s» y se esperaba «%s»' % (ref, v, viejo))
    if t != 's':
        poner(ref, '<c r="%s" s="%s" t="inlineStr"><is><t>%s</t></is></c>' % (ref, s, esc(nuevo)))
        return
    i = int(re.search(r'<v>(\d+)</v>', xml_de(ref)).group(1))
    usos = len(re.findall(r'<c r="[A-Z]+\d+"[^>]*\st="s"[^>]*><v>%d</v>' % i, x))
    if usos == 1:
        si_xml[i] = '<si><t xml:space="preserve">%s</t></si>' % esc(nuevo)
        textos[i] = nuevo
    else:
        poner(ref, '<c r="%s" s="%s" t="inlineStr"><is><t>%s</t></is></c>' % (ref, s, esc(nuevo)))


def col_num(col):
    n = 0
    for ch in col:
        n = n * 26 + ord(ch) - 64
    return n


# ------------------------------------------------------------------ las dos tablas
# Como las encuentra la macro (Tablas, en el modulo «Castillos»): los dos «ID» de la columna B;
# entre ellas, la tabla 1, un renglon de espacio y la barra de la tabla 2.
filas_id = sorted(int(fila) for fila in re.findall(r'<c r="B(\d+)"', x) if texto('B' + fila).strip() == 'ID')
if len(filas_id) != 2:
    falla('se esperaban dos encabezados «ID» en la columna B y hay %d' % len(filas_id))
H1, H2 = filas_id
N = H2 - H1 - 3
if N < 1:
    falla('las tablas no tienen el acomodo de la macro (ID en B%d y B%d)' % (H1, H2))
T1 = list(range(H1 + 1, H1 + N + 1))     # tabla 1: geometria y acero longitudinal
DT = H2 - H1                             # renglon de la tabla 2 = renglon de la tabla 1 + DT
VAR = '$P$15:$U$24'                      # la tabla de varillas: no la mueven las macros

for col, esperado in (('C', 't (cm)'), ('D', 'h (cm)'), ('E', 'r (cm)'), ('H', 'Cantidad de Varillas (1)'),
                      ('I', 'Var N°'), ('J', 'Cantidad de Varillas (2)'), ('K', 'Var N°')):
    if texto('%s%d' % (col, H1)) != esperado:
        falla('el encabezado %s%d dice «%s» y se esperaba «%s»' % (col, H1, texto('%s%d' % (col, H1)), esperado))
for col, esperado in (('C', '# Var Est'), ('E', 'As mín (cm²)'), ('F', 'As real (cm²)'), ('G', 's (cm)')):
    if texto('%s%d' % (col, H2)) != esperado:
        falla('el encabezado %s%d dice «%s» y se esperaba «%s»' % (col, H2, texto('%s%d' % (col, H2)), esperado))

FY, FYT = num('E6'), num('L6')
if FY is None or FYT is None or texto('B6') != 'fy varillas =' or texto('J6') != 'fy alambrón =':
    falla('no encontre fy varillas en E6 y fy alambrón en L6')

# ------------------------------------------------------------------ 1. la tabla de varillas
# NTC-Mampostería 2023, 6.2.2.3 (comentario): «El área Asc incluye las dos ramas de estribos
# rectangulares». El libro tomaba el área del #2 como 0.32 cm²; la nominal es π(0.635)²/4 =
# 0.3167 cm². Con 0.32, Asc = 0.64 cm² y un estribo #2 de fy = 2 100 kg/cm² en un castillo de
# hc = 15 cm pasaba a s = 20 cm (Asc mín = 1 000·20/(2 100·15) = 0.635 cm²), cuando con el área
# nominal (Asc = 0.633 cm²) la separacion debe ser de 19.95 cm o menos.
#
# Se usa la regla del catalogo de CadLink (client/src/CadLink.Diseno/Comun/Varillas.cs:
# DiametroCm = Octavos / 8.0 * 2.54; AreaCm2 = Math.PI * DiametroCm * DiametroCm / 4.0;
# PesoKgPorMetro = AreaCm2 * 1e-4 * 7850.0; y Varilla.DiametrosCm de
# client/src/CadLink.App/Models/StructuralRows.cs, «la varilla del número n mide n/8 de pulgada»),
# escrita como formula en cada celda para que se vea de donde sale. La columna R (pulgadas) ya era
# exacta y no se toca. El #11 no esta en el catalogo de CadLink; se le aplica la misma regla.
VIEJAS = {  # n: (diametro cm, area cm², peso kg/m, perimetro cm) de la tabla de la empresa
    2: (0.64, 0.32, 0.251, 2.01), 2.5: (0.79, 0.49, 0.384, 2.48), 3: (0.95, 0.71, 0.557, 2.98),
    4: (1.27, 1.27, 0.996, 3.99), 5: (1.59, 1.99, 1.56, 5.0), 6: (1.9, 2.87, 2.25, 6.0),
    8: (2.54, 5.07, 3.975, 7.98), 10: (3.18, 7.94, 6.225, 9.99), 11: (3.49, 9.57, 7.503, 10.96),
    12: (3.81, 11.4, 8.938, 11.97)}
DIAMETRO, AREA = {}, {}
cambios_varillas = []
for r in range(15, 25):
    n = num('P%d' % r)
    if n not in VIEJAS:
        falla('P%d trae «%s», que no es un numero de la tabla de varillas esperada' % (r, texto('P%d' % r)))
    d = n / 8 * 2.54
    a = math.pi * d * d / 4
    nuevo = {'Q': ('P{0}/8*2.54'.format(r), d),
             'S': ('PI()*Q{0}*Q{0}/4'.format(r), a),
             'T': ('S{0}*0.0001*7850'.format(r), a * 0.0001 * 7850),
             'U': ('PI()*Q{0}'.format(r), math.pi * d)}
    for col, viejo in zip('QSTU', VIEJAS[n]):
        ref = '%s%d' % (col, r)
        s, t, f, v = leer(ref)
        if f is not None or v != viejo or s != '20':
            falla('%s deberia ser el numero %s (estilo 20) de la tabla de varillas y trae «%s»' % (ref, viejo, f or v))
        formula, valor = nuevo[col]
        poner(ref, con_formula(ref, s, formula, valor))
        cambios_varillas.append((ref, viejo, formula, valor))
    DIAMETRO[n], AREA[n] = d, a
if texto('R16') != '0.3125':
    falla('R16 deberia ser 0.3125 (el #2.5 es de 5/16")')


def area(nvar):
    """VLOOKUP(n, tabla, 4, FALSE) dentro de IFERROR(..., 0)."""
    return AREA.get(nvar, 0.0) if nvar is not None else 0.0


def diametro(nvar):
    """VLOOKUP(n, tabla, 2, FALSE) dentro de IFERROR(..., 0)."""
    return DIAMETRO.get(nvar, 0.0) if nvar is not None else 0.0


# ------------------------------------------------------------------ 2. el dato H
# NTC-Mampostería 2023, 6.2.3.2: «La longitud H0 se tomará como la mayor de H/6 y 400 mm», y en la
# notacion: «H altura libre del muro entre elementos capaces de darle apoyo lateral». El libro no
# tenia H. Va en L7, debajo de «fy alambrón» (que, como H, solo usa la tabla 2), con el mismo
# acomodo que el renglon 6: rotulo en J7:K7, dato en L7 con el estilo de los datos de la hoja
# (s="6", azul en negritas, el de E6 y L6: asi la app de CadLink lo ve como dato) y unidad en M7.
#
# Un solo H para la hoja y no uno por renglon: las dos tablas ocupan todas las columnas de B a N
# (lo que mueven las macros y lo que se imprime), y las macros solo copian y borran los datos de
# las columnas que conocen (B, C, D, E, F, H, I, J, K de la tabla 1 y C de la tabla 2): un H por
# renglon en otra columna no se moveria con su renglon. Arriba de las tablas, las macros no lo
# mueven nunca (solo insertan y borran celdas de B a N del renglon 15 para abajo). Con un H para
# todos se usa el del muro mas alto: H0 crece con H.
#
# 280 cm por omision: la altura libre por omision del otro libro de mamposteria de las memorias
# («Rev. Muros.Mampo», DATOS!E56: «H = altura libre por omisión»). Se cambia en cada proyecto.
H_POR_OMISION = 280
fila7 = re.search(r'<row r="7"([^>]*?)(?:/>|>(.*?)</row>)', x, re.S)
if not fila7 or (fila7.group(2) or '').strip():
    falla('el renglon 7 deberia estar vacio (ahi va el dato H)')
for ref, estilo in (('J6', '5'), ('K6', '5'), ('L6', '6'), ('M6', '7')):
    if leer(ref)[0] != estilo:
        falla('%s deberia tener el estilo s="%s" (rotulo, dato y unidad del renglon 6)' % (ref, estilo))
x = x.replace(fila7.group(0),
              '<row r="7"%s>' % fila7.group(1) +
              '<c r="J7" s="5" t="inlineStr"><is><t>H (altura libre) =</t></is></c><c r="K7" s="5"/>'
              '<c r="L7" s="6"><v>%d</v></c>' % H_POR_OMISION +
              '<c r="M7" s="7" t="inlineStr"><is><t>cm</t></is></c></row>', 1)
H = float(H_POR_OMISION)
REF_H = '$L$7'

# ------------------------------------------------------------------ 3, 4 y 5. tablas 1 y 2
# La regla de las dalas es la de CadLink (SeccionesDelLibro.ElementoDe y los botones de la hoja):
# el ID que empieza con CC, CD o CI es una cadena (dala); lo demas, castillo.
ES_DALA = 'OR(LEFT(TRIM($B{b}),2)="CC",LEFT(TRIM($B{b}),2)="CD",LEFT(TRIM($B{b}),2)="CI")'


def es_dala(ident):
    return ident.strip().upper()[:2] in ('CC', 'CD', 'CI')


ejemplo = []
for a in T1:
    b = a + DT
    ident = texto('B%d' % a).strip()
    t, h = num('C%d' % a), num('D%d' % a)
    n1, v1, n2, v2 = num('H%d' % a), num('I%d' % a), num('J%d' % a), num('K%d' % a)
    est = num('C%d' % b)

    # Las formulas que no cambian y de las que salen los resultados: se comprueban.
    for ref, formula in (('G%d' % a, 'IF(OR($B{a}="",C{a}="",D{a}=""),"",0.2*(F{a}/$E$6)*C{a}*D{a})'),
                         ('B%d' % b, 'IF($B{a}="","",$B{a})'),
                         ('G%d' % b, 'IF(OR($B{b}="",C{a}=""),"",MIN(20,1.5*C{a}))'),
                         ('E%d' % b, 'IF(OR($B{b}="",D{a}="",G{b}=""),"",1000*G{b}/($L$6*D{a}))'),
                         ('L%d' % b, 'IF(OR($B{b}="",C{a}="",D{a}=""),"",IF(AND(C{a}>=12,D{a}>=15),"CUMPLE","NO CUMPLE"))'),
                         ('N%d' % b, 'IF(OR($B{b}="",C{a}="",D{a}=""),"",IF(F{a}>=200,"CUMPLE","NO CUMPLE"))')):
        if leer(ref)[2] != formula.format(a=a, b=b):
            falla('%s tiene la formula\n    =%s\n  y se esperaba\n    =%s' % (ref, leer(ref)[2], formula.format(a=a, b=b)))
    as_min = leer('G%d' % a)[3]
    id2 = leer('B%d' % b)[3] or ''
    s_max = leer('G%d' % b)[3]
    asc_min = leer('E%d' % b)[3]

    # Tabla 1, L y M: el As real con las areas nuevas (la formula no cambia).
    as_real = '' if ident == '' else (n1 or 0) * area(v1) + (n2 or 0) * area(v2)
    con_resultado('L%d' % a, 'IF($B{0}="","",H{0}*IFERROR(VLOOKUP(I{0},{1},4,FALSE),0)+J{0}*IFERROR(VLOOKUP(K{0},{1},4,FALSE),0))'
                  .format(a, VAR), as_real)
    con_resultado('M%d' % a, 'IF(G{0}="","",IF(L{0}>=G{0},"CUMPLE","NO CUMPLE"))'.format(a),
                  '' if as_min in (None, '') else ('CUMPLE' if as_real >= as_min else 'NO CUMPLE'))

    # Tabla 2, F y J: el Asc real (dos ramas) con el area nueva (la formula no cambia).
    asc = '' if id2 == '' else 2 * area(est)
    con_resultado('F%d' % b, 'IF($B{0}="","",2*IFERROR(VLOOKUP(C{0},{1},4,FALSE),0))'.format(b, VAR), asc)
    con_resultado('J%d' % b, 'IF(E{0}="","",IF(F{0}>=E{0},"CUMPLE","NO CUMPLE"))'.format(b),
                  '' if asc_min in (None, '') else ('CUMPLE' if asc >= asc_min else 'NO CUMPLE'))

    dala = es_dala(id2)

    # Tabla 2, H: s en los extremos. NTC-Mampostería 2023, 6.2.3.2: «La separación del refuerzo
    # transversal, s, no será mayor que hc/2 dentro de una longitud H0 en cada extremo de los
    # castillos.» Es de los castillos: en las dalas la norma no pide zona extrema (tampoco el motor
    # de CadLink, CastillosYDalas.cs: «extremosAplican = castillo && !tipoII»), y sale «N/A». Con
    # «N/A», SeccionesDelLibro lee 0 y la dala pasa a «Secciones Concreto» con una sola separacion.
    viejo = 'IF(G{b}="","",MIN(G{b},D{a}/2))'.format(a=a, b=b)
    nuevo = 'IF(G{b}="","",IF({dala},"N/A",MIN(G{b},D{a}/2)))'.format(a=a, b=b, dala=ES_DALA.format(b=b))
    s_ext = '' if s_max in (None, '') else ('N/A' if dala else min(s_max, (h or 0) / 2))
    poner('H%d' % b, con_formula('H%d' % b, '13', nuevo, s_ext), estilo_esperado=13, formula_esperada=viejo)

    # Tabla 2, I: H0. NTC-Mampostería 2023, 6.2.3.2: «La longitud H0 se tomará como la mayor de H/6
    # y 400 mm.» Antes: máx(2hc, 40 cm), de la NTC 2017; la 2023 ya no tiene 2hc. Se redondea al
    # centimetro hacia arriba (del lado de la seguridad, como el armado que propone el motor de
    # CadLink: Math.Ceiling en DisenoDeConfinantes.Proponer). Sin H (L7 vacio) no se calcula.
    # No aplica a estructuras Tipo II (tabla 12.1.3: «Detallado de refuerzo de castillos y dalas
    # ... No Aplica»); el libro revisa con lo general (Tipo I), que 12.1.2 permite usar tambien en
    # Tipo II.
    viejo = 'IF(G{b}="","",MAX(2*D{a},40))'.format(a=a, b=b)
    nuevo = 'IF(G{b}="","",IF({dala},"N/A",IF({H}="","",ROUNDUP(MAX({H}/6,40),0))))'.format(
        b=b, dala=ES_DALA.format(b=b), H=REF_H)
    h0 = '' if s_max in (None, '') else ('N/A' if dala else math.ceil(max(H / 6, 40.0)))
    poner('I%d' % b, con_formula('I%d' % b, '13', nuevo, h0), estilo_esperado=13, formula_esperada=viejo)

    # Tabla 2, M (nueva): NTC-Mampostería 2023, 4.2.2.1.2: «En castillos y dalas, el diámetro de la
    # barra más gruesa no deberá exceder de un sexto de la menor dimensión de la sección transversal
    # del castillo o dala». 6.2.3.1 pide cumplir 4.2. Cuentan las barras que se ponen (cantidad > 0);
    # el diametro sale de la columna 2 de la tabla de varillas. Va en M, que era la mitad derecha de
    # la celda combinada L:M de «Dimensiones mín.»: L se queda con su formula y M, que estaba vacia,
    # lleva la revision nueva, con el estilo s="16" de las demas «CUMPLE / NO CUMPLE».
    nuevo = ('IF(OR($B{b}="",C{a}="",D{a}=""),"",IF(MAX(IF(H{a}>0,IFERROR(VLOOKUP(I{a},{v},2,FALSE),0),0),'
             'IF(J{a}>0,IFERROR(VLOOKUP(K{a},{v},2,FALSE),0),0))<=MIN(C{a},D{a})/6,"CUMPLE","NO CUMPLE"))'
             ).format(a=a, b=b, v=VAR)
    if id2 == '' or t is None or h is None:
        db_ok = ''
    else:
        db = max(diametro(v1) if (n1 or 0) > 0 else 0.0, diametro(v2) if (n2 or 0) > 0 else 0.0)
        db_ok = 'CUMPLE' if db <= min(t, h) / 6 else 'NO CUMPLE'
    poner('M%d' % b, con_formula('M%d' % b, '16', nuevo, db_ok), estilo_esperado=16, debe_estar_vacia=True)

    if id2:
        ejemplo.append((id2, t, h, as_real, asc, s_ext, h0, db_ok))

# ------------------------------------------------------------------ celdas combinadas
# L:M de la tabla 2 se separa (encabezado y renglones) para que M lleve la revision nueva.
mc = re.search(r'<mergeCells count="(\d+)">(.*?)</mergeCells>', x, re.S)
lista = re.findall(r'<mergeCell ref="[^"]+"/>', mc.group(2))
for r in range(H2, H2 + N + 1):
    quitar = '<mergeCell ref="L%d:M%d"/>' % (r, r)
    if quitar not in lista:
        falla('no encontre la celda combinada L%d:M%d' % (r, r))
    lista.remove(quitar)
if '<mergeCell ref="J6:K6"/>' not in lista:
    falla('no encontre la celda combinada J6:K6')
lista.insert(lista.index('<mergeCell ref="J6:K6"/>') + 1, '<mergeCell ref="J7:K7"/>')
x = x.replace(mc.group(0), '<mergeCells count="%d">%s</mergeCells>' % (len(lista), ''.join(lista)), 1)

# Ancho de L: de 54 a 64 px (el de M y N). Separada de M, L se queda con «¿Cumple? Dimensiones
# mín.» y en 54 px no cabe «NO CUMPLE» (7 pt en negritas, unos 56 px). Las dos tablas quedan de
# 666 px = 499.5 pt, dentro de los 504 pt utiles de la hoja de la memoria (sigue al 100 %).
# Ninguna celda se mueve; los dibujos de la izquierda (formulas y croquis) estan antes de L y no
# cambian de lugar; los botones (P a U) se recorren 10 px con sus celdas.
col_l = '<col min="12" max="12" width="7.714285714285714" customWidth="1"/>'
if x.count(col_l) != 1:
    falla('la columna L no tiene el ancho esperado (54 px)')
x = x.replace(col_l, '<col min="12" max="12" width="9.142857142857142" customWidth="1"/>')
anchos = {int(c.group(1)): float(c.group(3)) for c in re.finditer(r'<col min="(\d+)" max="(\d+)" width="([\d.]+)"', x)}


def pt(w):  # TablaDeHoja.AnchoEnPuntos
    return math.trunc(((256 * w) + math.trunc(128.0 / 7)) / 256 * 7) * 0.75


ancho_pt = sum(pt(anchos[c]) for c in range(col_num('B'), col_num('N') + 1))
if ancho_pt > 504:
    falla('las tablas quedarian de %.1f pt, mas que los 504 pt de la hoja de la memoria' % ancho_pt)

# ------------------------------------------------------------------ rotulos
# El rotulo dice lo que se calcula, con su inciso de la NTC-Mampostería 2023. Las pruebas de la
# memoria buscan «hc/2» en H37, «6.2.1.1» en L37 y «200» en N37; SeccionesDelLibro necesita que H
# siga empezando con «s extremos» y G con «s (cm)» (esa no se toca).
cambiar_rotulo('B11', 'Acero longitudinal mínimo, ec. 6.2.3.2', 'Acero longitudinal mínimo, 6.2.2.2 (ec. 6.2.3.2)')
cambiar_rotulo('J11', 'Acero transversal mínimo, ec. 6.2.3.3', 'Acero transversal mínimo, 6.2.2.3 (ec. 6.2.3.3)')
cambiar_rotulo('H%d' % H2, 's extremos (cm) hc/2', 's extremos (cm) hc/2 (6.2.3.2)')
cambiar_rotulo('I%d' % H2, 'Long. extremos (cm)', 'H0 (cm) máx(H/6, 40) (6.2.3.2)')
# 6.2.1.1 b) castillos: «dimensión mínima 120 mm en la dirección perpendicular al plano del muro,
# bc y de 150 mm en la dimensión paralela al muro, hc»; 6.2.1.2 b) dalas: «120 mm de ancho, bc y
# 150 mm de peralte, hc». La formula (t ≥ 12 y h ≥ 15) ya era la de los dos.
cambiar_rotulo('L%d' % H2, '¿Cumple? Dimensiones mín. (6.2.1.1)', '¿Cumple? Dimensiones mín. (6.2.1.1, 6.2.1.2)')
# 6.2.1.3.1: «El concreto de castillos y dalas en ambientes no agresivos tendrá un f'c no menor
# que 20 MPa (200 kg/cm²).»
cambiar_rotulo('N%d' % H2, "¿Cumple? f'c ≥ 200 (6.2.1.3)", "¿Cumple? f'c ≥ 200 (6.2.1.3.1)")
poner('M%d' % H2, '<c r="M%d" s="9" t="inlineStr"><is><t>%s</t></is></c>' % (H2, esc('¿Cumple? db ≤ mín(t, h)/6 (4.2.2.1.2)')),
      estilo_esperado=9, debe_estar_vacia=True)

# ------------------------------------------------------------------ armar el libro
ss = re.sub(r'(<sst[^>]*>).*(</sst>)', lambda mm: mm.group(1) + ''.join(si_xml) + mm.group(2), ss, count=1, flags=re.S)
partes[HOJA_XML] = x.encode('utf-8')
partes[TEXTOS_XML] = ss.encode('utf-8')

# Excel recalcula todo al abrir y rehace la cadena de calculo.
quitar = set()
if 'xl/calcChain.xml' in partes:
    quitar.add('xl/calcChain.xml')
    partes['[Content_Types].xml'] = re.sub(r'<Override PartName="/xl/calcChain\.xml"[^>]*/>', '',
                                           partes['[Content_Types].xml'].decode('utf-8')).encode('utf-8')
    partes['xl/_rels/workbook.xml.rels'] = re.sub(r'<Relationship [^>]*Target="calcChain\.xml"[^>]*/>', '',
                                                  rels).encode('utf-8')
    intactas.pop('[Content_Types].xml', None)
    intactas.pop('xl/_rels/workbook.xml.rels', None)
if 'fullCalcOnLoad="1"' not in wb:
    wb = re.sub(r'<calcPr([^>]*?)/>', lambda mm: '<calcPr%s fullCalcOnLoad="1"/>' % mm.group(1), wb, count=1)
    partes['xl/workbook.xml'] = wb.encode('utf-8')

tmp = DESTINO + '.tmp'
with zipfile.ZipFile(tmp, 'w') as z:
    for i in infos:
        if i.filename in quitar:
            continue
        zi = zipfile.ZipInfo(i.filename, date_time=i.date_time)
        zi.compress_type = i.compress_type
        zi.external_attr = i.external_attr
        z.writestr(zi, partes[i.filename])

# Lo que no debia cambiar, igual byte por byte (las macros, los dibujos y botones, los estilos...).
with zipfile.ZipFile(tmp) as z:
    for n, b in intactas.items():
        if z.read(n) != b:
            os.remove(tmp)
            falla('cambio %s, que no debia cambiar' % n)
os.replace(tmp, DESTINO)

print('escrito', DESTINO)
print('  tablas: ID en B%d y B%d, %d renglones; ancho B:N = %.1f pt' % (H1, H2, N, ancho_pt))
print('  dato nuevo L7: H = %d cm (altura libre del muro)' % H_POR_OMISION)
print('  macros (xl/vbaProject.bin): %s' % ('idénticas' if 'xl/vbaProject.bin' in intactas else 'NO HAY'))
print('  ID     t x h      As real  Asc real  s ext  H0     db<=min/6')


def f2(v):
    return '%.4f' % v if isinstance(v, float) else str(v)


for ident, t, h, as_real, asc, s_ext, h0, db_ok in ejemplo:
    print('  %-6s %-10s %-8s %-9s %-6s %-6s %s' % (ident, '%gx%g' % (t, h) if t and h else '-', f2(as_real), f2(asc),
                                                   s_ext, h0, db_ok))
