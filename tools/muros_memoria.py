#!/usr/bin/env python3
"""
Prepara «Rev. Muros.Mampo.xlsm» para la memoria de calculo (y para imprimir) y revisa la
opcion NO CONFINADO contra la norma. Trabaja sobre el XML del libro, sin Excel.

1) Cada tabla cabe a lo ancho de una hoja carta vertical (504 pt utiles en la memoria):
   la tabla se parte en bloques de columnas, cada bloque es un area de impresion y la columna
   del muro (A) con los encabezados (renglones 4 a 8) se repite en cada bloque
   (Print_Titles), como lo hace Excel al imprimir. Algunas columnas se angostan un poco.
     MPB..M9N  A:H                         (captura)
     CV        A:K | L:AD                  (cargas verticales)
     CS        A:AI | AJ:AT | AU:BS        (cortante sismico; con malla, ver 3)
     FC        A:R | S:AB | AC:AN          (flexocompresion)
     MC        A:R | S:AL | AM:BF          (muros de concreto: hasta DECISION; sin la tabla
                                            de diagnostico ni las auxiliares de despues)
     AP        A:M | N:AA | AB:AP          (antepechos: hasta DECISION)
     ENTREPISO A:H | I:O                   (A:B se repiten)
     RESUMEN   A:E | F:H | I:L             (tres niveles por bloque; A:B se repiten)
2) En RESUMEN y ENTREPISO se ocultan los niveles que el edificio no tiene (DATOS E14) y que
   no tienen muros; en MC la columna del muro solo lleva ID si el muro es de CONCRETO (asi
   los de mamposteria no salen en esa hoja: ni en la memoria ni al imprimir).
3) DATOS E69: el refuerzo horizontal que sale en el cortante sismico: MALLA ELECTROSOLDADA,
   VARILLAS EN JUNTAS o AMBOS. Al cambiarlo, la macro CadLinkMemoria.AplicarFormatoMemoria
   muestra el bloque que toca y pone las areas de impresion (tools/vba/CadLinkMemoria.bas).
4) NO CONFINADO (la opcion ya estaba en la lista de SISTEMA; se revisa contra la norma):
     - NTC-Sismo 2023, tabla 4.3.3: «muros de carga de mamposteria de piezas huecas o macizas
       no confinados ni reforzados»: Q = 1.0, distorsion limite 0.0015, y nota [6]: «solo
       para revision de estructuras existentes». NTC-Mamposteria 2023 (Tipo I) ya no trae
       capitulo para disenar muros nuevos asi. -> DATOS E70 cuenta los muros NO CONFINADOS
       y avisa (G70) si la distorsion de DATOS E44/E45 no es la de ese sistema; RESUMEN
       renglon 20 los cuenta por nivel.
     - Cortante: VmR = FR(0.5v'm·AT + 0.3P) <= 1.5FR·v'm·AT con FR = 0.4 (ya estaba). El
       factor f de 6.5.2.4 (hasta 1.5 en muros chatos) es de la mamposteria CONFINADA: para
       NO CONFINADO se toma f = 1 (antes subia hasta 1.5).
     - Cuantia de refuerzo horizontal: para NO CONFINADO «NO APLICA» (antes decia
       «REQUIERE» con v'm >= 10 y RESUMEN lo contaba como problema). Si no pasa, la hoja ya
       dice «NO · CONFINAR O REFORZAR».
     - Carga vertical 0.3·FE·f'm·AT, flexocompresion 0.3·P·L/2·(1 − P/(f'm·L·t)), sin
       castillos ni revision de castillos, y FR = 0.4 en el cortante de entrepiso: ya estaban.
5) Sin calcChain (Excel lo rehace) y con recalculo al abrir.

Uso: python3 tools/muros_memoria.py ORIGEN.xlsm DESTINO.xlsm
"""
import html
import math
import os
import re
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
AQUI = os.path.dirname(os.path.abspath(__file__))
zin = zipfile.ZipFile(ORIGEN)
partes = {n: zin.read(n) for n in zin.namelist()}
orden_zip = zin.namelist()


def leer(n):
    return partes[n].decode('utf-8')


def poner(n, texto):
    partes[n] = texto.encode('utf-8')


def cn(c):
    n = 0
    for ch in c:
        n = n * 26 + ord(ch) - 64
    return n


def cl(n):
    s = ''
    while n:
        n, r = divmod(n - 1, 26)
        s = chr(65 + r) + s
    return s


def ancho_pt(w):
    return math.trunc(((256 * w) + math.trunc(128 / 7)) / 256 * 7) * 0.75


# ---------------------------------------------------------------- hojas
wb = leer('xl/workbook.xml')
rels = leer('xl/_rels/workbook.xml.rels')
destinos = {m.group(1): m.group(2) for m in re.finditer(r'<Relationship Id="([^"]+)" Type="[^"]+/worksheet" Target="([^"]+)"', rels)}
hojas = []  # (nombre, parte)
for m in re.finditer(r'<sheet name="([^"]+)" sheetId="\d+"(?: state="\w+")? r:id="([^"]+)"/>', wb):
    hojas.append((html.unescape(m.group(1)), 'xl/' + destinos[m.group(2)]))
indice = {n: i for i, (n, _) in enumerate(hojas)}
parte = dict(hojas)
NIVELES = ['PB'] + ['%dN' % k for k in range(1, 10)]

# Cadenas comunes (se agregan al final las nuevas).
sst = leer('xl/sharedStrings.xml')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si))) for si in re.findall(r'<si>(.*?)</si>', sst, re.S)]
nuevas_cadenas = []


def cadena(texto):
    if texto in comunes:
        return comunes.index(texto)
    comunes.append(texto)
    nuevas_cadenas.append(texto)
    return len(comunes) - 1


# ---------------------------------------------------------------- estilos con ajuste de texto
estilos = leer('xl/styles.xml')
m_xfs = re.search(r'<cellXfs count="(\d+)">(.*?)</cellXfs>', estilos, re.S)
xfs = re.findall(r'<xf [^>]*?(?:/>|>.*?</xf>)', m_xfs.group(2), re.S)
nuevos_xf = {}


def con_ajuste(s):
    """El estilo s con texto ajustado y centrado vertical (se agrega una vez)."""
    if s in nuevos_xf:
        return nuevos_xf[s]
    x = xfs[s]
    if '<alignment' in x:
        x = re.sub(r'<alignment([^>]*?)/>', lambda m: '<alignment' + re.sub(r' (wrapText|vertical)="[^"]*"', '', m.group(1)) + ' vertical="center" wrapText="1"/>', x)
    else:
        x = x.replace('/>', ' applyAlignment="1"><alignment vertical="center" wrapText="1"/></xf>', 1) if x.endswith('/>') else \
            x.replace('>', ' applyAlignment="1"><alignment vertical="center" wrapText="1"/>', 1)
    xfs.append(x)
    nuevos_xf[s] = len(xfs) - 1
    return nuevos_xf[s]


# ---------------------------------------------------------------- utilidades de hoja
def anchos(x, cambios):
    """Cambia el ancho de columnas sueltas {letra: ancho}; parte los <col> que las abarcan."""
    cols = re.search(r'<cols>(.*?)</cols>', x, re.S)
    lista = []
    for m in re.finditer(r'<col ([^>]*?)/>', cols.group(1)):
        a = m.group(1)
        mn, mx = int(re.search(r'min="(\d+)"', a).group(1)), int(re.search(r'max="(\d+)"', a).group(1))
        for k in range(mn, mx + 1):
            lista.append([k, re.sub(r'(min|max)="\d+"', '', a)])
    por_col = {k: a for k, a in lista}
    for letra, w in cambios.items():
        k = cn(letra)
        a = por_col.get(k, 'width="9.140625"')
        a = re.sub(r'width="[\d.]+"', 'width="%s"' % w, a)
        if 'customWidth' not in a:
            a += ' customWidth="1"'
        por_col[k] = a
    # Se vuelven a juntar las seguidas iguales.
    salida, prev = [], None
    for k in sorted(por_col):
        a = ' '.join(por_col[k].split())
        if prev and prev[2] == a and prev[1] == k - 1:
            prev[1] = k
        else:
            prev = [k, k, a]
            salida.append(prev)
    xml = ''.join('<col min="%d" max="%d" %s/>' % (a, b, c) for a, b, c in salida)
    return x[:cols.start(1)] + xml + x[cols.end(1):]


def ancho_de(x, letra):
    k = cn(letra)
    for m in re.finditer(r'<col ([^>]*?)/>', re.search(r'<cols>(.*?)</cols>', x, re.S).group(1)):
        a = m.group(1)
        if int(re.search(r'min="(\d+)"', a).group(1)) <= k <= int(re.search(r'max="(\d+)"', a).group(1)):
            return float(re.search(r'width="([\d.]+)"', a).group(1))
    return 9.140625


def ocultar_columnas(x, letras, oculto=True):
    cols = re.search(r'<cols>(.*?)</cols>', x, re.S)
    lista = {}
    for m in re.finditer(r'<col ([^>]*?)/>', cols.group(1)):
        a = m.group(1)
        mn, mx = int(re.search(r'min="(\d+)"', a).group(1)), int(re.search(r'max="(\d+)"', a).group(1))
        for k in range(mn, mx + 1):
            lista[k] = re.sub(r'(min|max)="\d+"', '', a)
    for letra in letras:
        k = cn(letra)
        a = re.sub(r' hidden="\d"', '', lista.get(k, 'width="9.140625" customWidth="1"'))
        lista[k] = a + (' hidden="1"' if oculto else '')
    salida, prev = [], None
    for k in sorted(lista):
        a = ' '.join(lista[k].split())
        if prev and prev[2] == a and prev[1] == k - 1:
            prev[1] = k
        else:
            prev = [k, k, a]
            salida.append(prev)
    xml = ''.join('<col min="%d" max="%d" %s/>' % (a, b, c) for a, b, c in salida)
    return x[:cols.start(1)] + xml + x[cols.end(1):]


def ocultar_renglones(x, filas, oculto=True):
    for f in filas:
        def cambiar(m):
            a = re.sub(r' hidden="\d"', '', m.group(1))
            return '<row r="%d"%s%s>' % (f, a, ' hidden="1"' if oculto else '')
        x = re.sub(r'<row r="%d"([^>]*?)>' % f, cambiar, x, count=1)
    return x


def pagina_vertical(x):
    """Carta vertical, un bloque a lo ancho por hoja, centrado."""
    def ps(m):
        rid = re.search(r' r:id="[^"]+"', m.group(0))
        return '<pageSetup paperSize="1" orientation="portrait" fitToWidth="1" fitToHeight="0"%s/>' % (rid.group(0) if rid else '')
    x = re.sub(r'<pageSetup[^>]*/>', ps, x, count=1)
    if '<printOptions' not in x:
        x = x.replace('<pageMargins', '<printOptions horizontalCentered="1"/><pageMargins', 1)
    if 'fitToPage="1"' not in x:
        if '<pageSetUpPr' in x:
            x = re.sub(r'<pageSetUpPr([^>]*)/>', r'<pageSetUpPr\1 fitToPage="1"/>', x, count=1)
        else:
            x = re.sub(r'(<sheetPr[^>]*?)(/?)>', lambda m: m.group(1) + ('><pageSetUpPr fitToPage="1"/></sheetPr>' if m.group(2) else '><pageSetUpPr fitToPage="1"/>'), x, count=1)
    x = re.sub(r'<rowBreaks.*?</rowBreaks>|<colBreaks.*?</colBreaks>', '', x, flags=re.S)
    return x


def valor_de(x, ref):
    m = re.search(r'<c r="%s"([^>]*?)(?:/>|>(.*?)</c>)' % ref, x, re.S)
    if not m:
        return None
    v = re.search(r'<v>(.*?)</v>', m.group(2) or '', re.S)
    if not v:
        return None
    if 't="s"' in m.group(1):
        return comunes[int(v.group(1))]
    return html.unescape(v.group(1))


def formulas(x, col, cambio):
    """Aplica cambio(formula, fila) a las formulas escritas de una columna (no a las compartidas hijas)."""
    def rep(m):
        fila = int(m.group(2))
        f = html.unescape(m.group(4))
        nueva = cambio(f, fila)
        return m.group(1) + html.escape(nueva, quote=False) + m.group(5)
    return re.sub(r'(<c r="%s(\d+)"[^>]*><f([^>/]*)>)(.*?)(</f>)' % col, rep, x)


# ---------------------------------------------------------------- areas de impresion
AREAS = {}    # hoja -> (areas, titulos)


def areas(hoja, bloques, titulos):
    AREAS[hoja] = (bloques, titulos)


for nv in NIVELES:
    areas('MPB' if nv == 'PB' else 'M' + nv, ['$A$1:$H$411'], '$A:$A,$4:$8')
    areas('CV-' + nv, ['$A$1:$K$411', '$L$1:$AD$411'], '$A:$A,$4:$8')
    areas('CS-' + nv, ['$A$1:$AI$411', '$AJ$1:$AT$411', '$AU$1:$BS$411'], '$A:$A,$4:$8')
    areas('FC-' + nv, ['$A$1:$R$411', '$S$1:$AB$411', '$AC$1:$AN$411'], '$A:$A,$4:$8')
    areas('MC-' + nv, ['$A$1:$R$411', '$S$1:$AL$411', '$AM$1:$BF$411'], '$A:$A,$4:$8')
    areas('AP-' + nv, ['$A$1:$M$411', '$N$1:$AA$411', '$AB$1:$AP$411'], '$A:$A,$4:$8')
areas('ENTREPISO', ['$A$1:$H$51', '$I$1:$O$28'], '$A:$B,$4:$6')
areas('RESUMEN', ['$A$1:$E$23', '$F$1:$H$23', '$I$1:$L$23'], '$A:$B,$7:$7')


def q(nombre):
    return "'%s'" % nombre.replace("'", "''") if re.search(r'[^A-Za-z0-9_]', nombre) else nombre


nombres = re.search(r'<definedNames>(.*?)</definedNames>', wb, re.S)
quedan = [d for d in re.findall(r'<definedName [^>]*>.*?</definedName>', nombres.group(1), re.S)
          if not (re.search(r'name="_xlnm\.(Print_Area|Print_Titles)"', d)
                  and int(re.search(r'localSheetId="(\d+)"', d).group(1)) in {indice[h] for h in AREAS if h in indice})]
for h, (bloques, titulos) in AREAS.items():
    if h not in indice:
        continue
    i, nq = indice[h], q(h)
    quedan.append('<definedName name="_xlnm.Print_Area" localSheetId="%d">%s</definedName>' % (i, ','.join(nq + '!' + b for b in bloques)))
    quedan.append('<definedName name="_xlnm.Print_Titles" localSheetId="%d">%s</definedName>'
                  % (i, ','.join(nq + '!' + t for t in titulos.split(','))))
# Excel los quiere ordenados por nombre y luego por hoja.
def _orden(d):
    hoja = re.search(r'localSheetId="(\d+)"', d)
    return (re.search(r'name="([^"]+)"', d).group(1).lower(), int(hoja.group(1)) if hoja else -1)


quedan.sort(key=_orden)
wb = wb[:nombres.start(1)] + ''.join(quedan) + wb[nombres.end(1):]
wb = re.sub(r'<calcPr[^>]*/>', lambda m: re.sub(r' fullCalcOnLoad="\w+"', '', m.group(0)).replace('/>', ' fullCalcOnLoad="1"/>'), wb)
poner('xl/workbook.xml', wb)

# ---------------------------------------------------------------- cada hoja
for h in AREAS:
    if h in parte:
        poner(parte[h], pagina_vertical(leer(parte[h])))

for nv in NIVELES:
    # CS: bloques mas angostos; las columnas de varillas en juntas con los anchos de las de malla.
    p = parte['CS-' + nv]
    x = leer(p)
    gemelas = dict(BB='AM', BC='AN', BD='AP', BE='AQ', BF='AR', BG='AS', BH='AT', BI='AU', BN='AY', BO='AZ', BP='BA')
    x = anchos(x, dict(A=8, G=11, I=10, J=10, **{b: ancho_de(x, a) for b, a in gemelas.items()}))
    # NO CONFINADO: f = 1 (el factor de 6.5.2.4 es de la mamposteria confinada).
    x = formulas(x, 'M', lambda f, r: f.replace('IF(DATOS!$E$13="TIPO II",1,', 'IF(OR(DATOS!$E$13="TIPO II",$E%d="NO CONFINADO"),1,' % r, 1)
                 if 'NO CONFINADO' not in f else f)
    # NO CONFINADO: no lleva refuerzo horizontal.
    x = formulas(x, 'AA', lambda f, r: f.replace('IF(S%d="NINGUNO",IF(OR(J%d>=10,E%d="REF. INTERIOR"),"REQUIERE","SIN REF.")' % (r, r, r),
                                                    'IF(S%d="NINGUNO",IF($E%d="NO CONFINADO","NO APLICA",IF(OR(J%d>=10,E%d="REF. INTERIOR"),"REQUIERE","SIN REF."))' % (r, r, r, r), 1))
    poner(p, x)

    p = parte['FC-' + nv]
    poner(p, anchos(leer(p), dict(Q=10)))

    # MC: solo los muros de concreto llevan ID.
    p = parte['MC-' + nv]
    x = leer(p)
    entrada = 'MPB' if nv == 'PB' else 'M' + nv

    def solo_concreto(m):
        fila = int(m.group(1))
        f = html.unescape(m.group(3))
        viejo = 'IF(N(%s!B%d)>0,' % (entrada, fila)
        if viejo not in f or 'CONCRETO' in f:
            return m.group(0)
        f = f.replace(viejo, 'IF(AND(N(%s!B%d)>0,%s!E%d="CONCRETO"),' % (entrada, fila, entrada, fila), 1)
        sistema = valor_de(x, 'E%d' % fila)
        v = m.group(4) if sistema == 'CONCRETO' else '<v></v>'
        attrs = m.group(2) if sistema == 'CONCRETO' else re.sub(r' t="\w+"', '', m.group(2)) + ' t="str"'
        return '<c r="A%d"%s><f>%s</f>%s</c>' % (fila, attrs, html.escape(f, quote=False), v)
    x = re.sub(r'<c r="A(\d+)"([^>]*)><f>(.*?)</f>((<v>.*?</v>)?)</c>', solo_concreto, x)
    poner(p, x)

p = parte['ENTREPISO']
poner(p, anchos(leer(p), dict(I=12, J=11, L=11, M=11)))

# ---------------------------------------------------------------- DATOS: opcion y aviso
p = parte['DATOS']
x = leer(p)
cuenta = '+'.join('COUNTIF(%s!$E$10:$E$411,"NO CONFINADO")' % q('MPB' if nv == 'PB' else 'M' + nv) for nv in NIVELES)
fila69 = ('<row r="69" spans="2:7"><c r="B69" s="16" t="s"><v>%d</v></c><c r="C69" s="16"/><c r="D69" s="16"/>'
          '<c r="E69" s="17" t="s"><v>%d</v></c><c r="F69" s="18" t="s"><v>%d</v></c><c r="G69" s="18" t="s"><v>%d</v></c></row>'
          % (cadena('Refuerzo horizontal que sale en la memoria (cortante sísmico)'), cadena('MALLA ELECTROSOLDADA'),
             cadena('lista'), cadena('Mamp. 6.5.4 (malla) · 6.5.3 (varillas en las juntas) · hojas CS')))
aviso = ('IF(E70=0,"",IF(AND(E44="MAMP. NO CONFINADA NI REFORZADA",E45="MAMP. NO CONFINADA NI REFORZADA"),'
         '"NTC-Sismo tabla 4.3.3 [6]: no confinados solo para revisar estructuras existentes",'
         '"¡Hay muros NO CONFINADOS! Q = 1 y distorsión 0.0015 (NTC-Sismo tabla 4.3.3; solo estructuras existentes, nota [6]): revise E44/E45"))')
fila70 = ('<row r="70" spans="2:7"><c r="B70" s="16" t="s"><v>%d</v></c><c r="C70" s="16"/><c r="D70" s="16"/>'
          '<c r="E70" s="17"><f>%s</f><v>0</v></c><c r="F70" s="18" t="s"><v>%d</v></c><c r="G70" s="18" t="str"><f>%s</f><v></v></c></row>'
          % (cadena('Muros NO CONFINADOS (todos los niveles)'), html.escape(cuenta, quote=False), cadena('muros'), html.escape(aviso, quote=False)))
x = x.replace('</sheetData>', fila69 + fila70 + '</sheetData>', 1)
x = re.sub(r'<dataValidations count="(\d+)">', lambda m: '<dataValidations count="%d">' % (int(m.group(1)) + 1), x, count=1)
x = x.replace('</dataValidations>', '<dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" '
              'promptTitle="Memoria de cálculo" prompt="Qué refuerzo horizontal sale en la revisión por cortante sísmico (hojas CS)." '
              'sqref="E69"><formula1>"MALLA ELECTROSOLDADA,VARILLAS EN JUNTAS,AMBOS"</formula1></dataValidation></dataValidations>', 1)
x = re.sub(r'<dimension ref="([A-Z]+)(\d+):([A-Z]+)(\d+)"/>', lambda m: '<dimension ref="%s%s:%s%d"/>' % (m.group(1), m.group(2), m.group(3), max(70, int(m.group(4)))), x, count=1)
poner(p, x)

# ---------------------------------------------------------------- RESUMEN
p = parte['RESUMEN']
x = leer(p)
fila20 = '<row r="20" spans="1:12" ht="25.5" customHeight="1"><c r="A20" s="%d" t="s"><v>%d</v></c><c r="B20" s="%d" t="s"><v>%d</v></c>' % (
    con_ajuste(127), cadena('Muros de mampostería NO CONFINADA (solo estructuras existentes)'), con_ajuste(128), cadena('NTC-Sismo 4.3.3 [6]'))
for k, nv in enumerate(NIVELES):
    fila20 += '<c r="%s20" s="82"><f>COUNTIF(%s!E10:E411,"NO CONFINADO")</f><v>0</v></c>' % (cl(3 + k), q('CV-' + nv))
fila20 += '</row>'
x = re.sub(r'(<row r="21")', fila20 + r'\1', x, count=1)
x = anchos(x, dict(A=44, B=18))
# A y B con texto ajustado; renglones de dos lineas.
for f in range(8, 20):
    x = re.sub(r'<c r="([AB])%d" s="(\d+)"' % f, lambda m: '<c r="%s%d" s="%d"' % (m.group(1), f, con_ajuste(int(m.group(2)))), x)
    x = re.sub(r'<row r="%d"([^>]*?)>' % f, lambda m: '<row r="%d"%s ht="25.5" customHeight="1">' % (f, re.sub(r' (ht|customHeight)="[^"]*"', '', m.group(1))), x, count=1)
# Niveles que el edificio no tiene (DATOS E14) y sin muros: ocultos.
n = int(float(valor_de(leer(parte['DATOS']), 'E14') or 10))
for k in range(10):
    con_muros = sum(float(valor_de(x, '%s%d' % (cl(3 + k), f)) or 0) for f in (8, 9, 10)) > 0
    if k + 1 > n and not con_muros:
        x = ocultar_columnas(x, [cl(3 + k)])
poner(p, x)

p = parte['ENTREPISO']
x = leer(p)
for k in range(10):
    r = 7 + 2 * k
    con_muros = sum(float(valor_de(x, 'C%d' % f) or 0) for f in (r, r + 1)) > 0
    if k + 1 > n and not con_muros:
        x = ocultar_renglones(x, [r, r + 1, 32 + 2 * k, 33 + 2 * k])
poner(p, x)

# ---------------------------------------------------------------- estilos y cadenas
estilos = estilos[:m_xfs.start()] + '<cellXfs count="%d">%s</cellXfs>' % (len(xfs), ''.join(xfs)) + estilos[m_xfs.end():]
poner('xl/styles.xml', estilos)
sst = re.sub(r'<sst ([^>]*?)count="\d+" uniqueCount="\d+"',
             lambda m: '<sst %scount="%d" uniqueCount="%d"' % (m.group(1), len(comunes) + 50, len(comunes)), sst, count=1)
sst = sst.replace('</sst>', ''.join('<si><t xml:space="preserve">%s</t></si>' % html.escape(t, quote=False) for t in nuevas_cadenas) + '</sst>')
poner('xl/sharedStrings.xml', sst)

# ---------------------------------------------------------------- sin calcChain
if 'xl/calcChain.xml' in partes:
    del partes['xl/calcChain.xml']
    poner('[Content_Types].xml', re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', leer('[Content_Types].xml')))
    poner('xl/_rels/workbook.xml.rels', re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', leer('xl/_rels/workbook.xml.rels')))

# ---------------------------------------------------------------- macros
vba = partes['xl/vbaProject.bin']
modulos = vba_proyecto.modulos_de(vba)
codigo = {n: c for n, _, c in modulos}
codename_datos = re.search(r'<sheetPr codeName="([^"]+)"', leer(parte['DATOS'])).group(1)
datos_codigo = codigo[codename_datos].rstrip('\r\n') + '\r\n'
if 'Worksheet_Change' not in datos_codigo:
    datos_codigo += ('\r\n' + "' DATOS E14 (niveles) o E69 (refuerzo en la memoria): acomoda lo que sale en la memoria.\r\n"
                     'Private Sub Worksheet_Change(ByVal Target As Range)\r\n'
                     '    If Intersect(Target, Me.Range("E14,E69")) Is Nothing Then Exit Sub\r\n'
                     '    Application.EnableEvents = False\r\n'
                     '    AplicarFormatoMemoria\r\n'
                     '    Application.EnableEvents = True\r\n'
                     'End Sub\r\n')
nuevo_mod = open(os.path.join(AQUI, 'vba', 'CadLinkMemoria.bas'), encoding='utf-8').read()
agregar = [] if 'CadLinkMemoria' in codigo else [('CadLinkMemoria', nuevo_mod)]
cambios = {codename_datos: datos_codigo}
if 'CadLinkMemoria' in codigo:
    cambios['CadLinkMemoria'] = nuevo_mod
nuevo = vba_proyecto.rehacer(vba, cambios, agregar)
# Se comprueba: todos los modulos se vuelven a leer con su mismo codigo.
leidos = {n: c for n, _, c in vba_proyecto.modulos_de(nuevo)}
for n, c in codigo.items():
    esperado = cambios.get(n, c).replace('\r\n', '\n').replace('\n', '\r\n')
    assert leidos[n] == esperado, n
assert leidos['CadLinkMemoria'].replace('\r\n', '\n') == nuevo_mod.replace('\r\n', '\n')
partes['xl/vbaProject.bin'] = nuevo

with zipfile.ZipFile(DESTINO, 'w', zipfile.ZIP_DEFLATED) as z:
    for nombre in [n for n in orden_zip if n in partes] + [n for n in partes if n not in orden_zip]:
        z.writestr(nombre, partes[nombre])

print('Listo:', DESTINO, '· modulos VBA:', len(leidos), '· hojas con areas:', sum(1 for h in AREAS if h in indice))
