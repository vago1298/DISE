#!/usr/bin/env python3
"""
La junta y la fluencia de las varillas en las juntas de «Rev. Muros.Mampo.xlsm». Trabaja sobre el XML del libro, sin
Excel. LAS MACROS NO SE TOCAN (xl/vbaProject.bin se copia tal cual) y no se mueve ninguna celda: cambian dos datos, sus
rótulos y una lista nueva.

LO QUE DIJO EL USUARIO (ronda 7), a estas preguntas:
  «La fluencia del refuerzo de las juntas (fyh) está en 6 000 kg/cm², que es para alambre laminado en frío. Si ahora van
   varillas #2.5 o mayores (fy 4 200), con 6 000 la hoja da más resistencia de la real. ¿La pongo en 4 200?»
   → «pon la fluencia de los 2»: que se puedan escoger las dos.
  «¿Pongo la junta por omisión en 1.2 cm, para que quepa la #2.5?» → «sí ponlo».

 1. Hojas CS-PB … CS-9N, el refuerzo horizontal en las juntas (6.5.3, el bloque BB:BP):
    - BD7 (FLUENCIA fyh, el dato de la hoja que toman todos los muros en BD y, si el muro lleva ALAMBRE, en U): una lista
      con las dos, y por omisión 4 200 (era 6 000):
        4 200: varilla corrugada de grado 42 (NMX-B-506), la de la #2.5 o mayor que trae ahora BB7;
        6 000: alambre (o varilla) corrugado laminado en frío, grado 60 (NMX-B-072, citada en 2.7.3); es el máximo
               de 6.5.3.1.3 («El esfuerzo especificado de fluencia para diseño, fyh, no deberá ser mayor que 600 MPa
               (6 000 kg/cm²)»).
      El mensaje de la lista dice cuál es cuál. Las REV. de cada muro siguen revisando BD ≤ 6 000 (por si alguien
      escribe otro número encima de la lista desde una macro).
    - BD5 (el encabezado) dice que es una lista («▼», como BB5) y cuáles son, y BD8 (las unidades) cuál es cuál.
 2. DATOS:
    - E22 (hj, espesor de la junta horizontal de mortero): 1.2 cm (era 1). 10.2.4.1.2: «Si se usan piezas de
      fabricación mecanizada, el espesor de las juntas horizontales y verticales será de 10 mm. Si se coloca acero de
      refuerzo horizontal el espesor de las juntas podrá ser hasta de 12 mm» (10.2.4.1.3: hasta 15 mm con piezas
      artesanales). Con 12 mm cabe la #2.5 (Ø 7.9 mm ≤ 0.75 hj = 9 mm, 4.2.2.2.1: CS BH7 pasa a CUMPLE). hj mueve
      también la cuantía máxima de las varillas, 0.05 hj fyh/sh (6.5.3.3.2: CS BG y, con ALAMBRE, Z);
    - G22 (su referencia) lo dice.

Además: sin calcChain (si lo hubiera) y con recálculo al abrir (fullCalcOnLoad). Antes de cambiar cada celda se
comprueba que tenga lo que se espera; si no (el libro ya está cambiado o es otra versión), se detiene sin escribir
nada. Después se corre tools/recalcular-libro sobre DESTINO (tiene que terminar en LISTO) para guardar los resultados.

Uso: python3 tools/ntc2023_muros_juntas.py ORIGEN.xlsm DESTINO.xlsm
"""
import html
import os
import re
import sys
import zipfile

if len(sys.argv) != 3:
    sys.exit('Uso: python3 tools/ntc2023_muros_juntas.py ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('ntc2023_muros_juntas: DESTINO tiene que ser otro archivo (el original se queda como está).')

zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
vba_original = partes.get('xl/vbaProject.bin')


def leer(n):
    return partes[n].decode('utf-8')


def poner(n, texto):
    partes[n] = texto.encode('utf-8')


def falla(msg):
    sys.exit('ntc2023_muros_juntas: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def esc(s):
    return html.escape(s, quote=False)


wb = leer('xl/workbook.xml')
rels = leer('xl/_rels/workbook.xml.rels')
destinos = {m.group(1): m.group(2) for m in re.finditer(r'<Relationship Id="([^"]+)" Type="[^"]+/worksheet" Target="([^"]+)"', rels)}
hojas = {html.unescape(m.group(1)): 'xl/' + destinos[m.group(2)].lstrip('/').replace('xl/', '', 1)
         for m in re.finditer(r'<sheet name="([^"]+)" sheetId="\d+"(?: state="\w+")? r:id="([^"]+)"/>', wb)}
comunes = []
if 'xl/sharedStrings.xml' in partes:
    comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si, re.S)))
               for si in re.findall(r'<si>(.*?)</si>', leer('xl/sharedStrings.xml'), re.S)]

CELDA = r'<c r="%s"((?: [a-zA-Z:]+="[^"]*")*)(?:/>|>(.*?)</c>)'


class Hoja:
    """Los cambios de una hoja, sobre su XML; cada uno comprueba lo que había (como en ntc2023_varilla_estribos.py)."""

    def __init__(self, nombre):
        if nombre not in hojas:
            falla('no está la hoja «%s»' % nombre)
        self.nombre, self.parte = nombre, hojas[nombre]
        self.x = leer(self.parte)

    def _celda(self, ref):
        m = re.search(CELDA % ref, self.x, re.S)
        if not m:
            falla('%s!%s: no existe la celda' % (self.nombre, ref))
        return m

    def _texto_de(self, attrs, interior):
        if '<f' in interior:
            return None
        if 't="s"' in attrs:
            v = re.search(r'<v>(\d+)</v>', interior)
            return comunes[int(v.group(1))] if v else ''
        if 't="inlineStr"' in attrs:
            return html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', interior)))
        v = re.search(r'<v>(.*?)</v>', interior, re.S)
        return html.unescape(v.group(1)) if v else ''

    def _poner(self, m, xml):
        self.x = self.x[:m.start()] + xml + self.x[m.end():]

    def texto(self, ref, viejo, nuevo):
        """Un rótulo: el texto que tenía por otro, en línea, con su estilo."""
        m = self._celda(ref)
        attrs, interior = m.group(1), m.group(2) or ''
        actual = self._texto_de(attrs, interior)
        if actual != viejo:
            falla('%s!%s: el rótulo no es el esperado.\n  está:     %r\n  esperado: %r' % (self.nombre, ref, actual, viejo))
        attrs = re.sub(r' t="\w+"', '', attrs)
        self._poner(m, '<c r="%s"%s t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, attrs, esc(nuevo)))

    def numero(self, ref, viejo, nuevo):
        """Un dato numérico: el que tenía por otro."""
        m = self._celda(ref)
        attrs, interior = m.group(1), m.group(2) or ''
        if ' t="' in attrs or interior != '<v>%s</v>' % viejo:
            falla('%s!%s: el dato no es el esperado (%s): %r' % (self.nombre, ref, viejo, interior))
        self._poner(m, '<c r="%s"%s><v>%s</v></c>' % (ref, attrs, nuevo))

    def lista_nueva(self, ref, formula, titulo, mensaje):
        """Una lista nueva (validación normal) en una celda que no tenía, ni normal ni x14."""
        if re.search(r'<dataValidation [^>]*sqref="(?:[^"]* )?%s(?: [^"]*)?"' % ref, self.x) or \
                re.search(r'<xm:sqref>(?:[^<]* )?%s(?: [^<]*)?</xm:sqref>' % ref, self.x):
            falla('%s!%s: ya tiene una lista' % (self.nombre, ref))
        if len(titulo) > 32 or len(mensaje) > 255:
            falla('el título (32) o el mensaje (255) de la lista de %s es más largo de lo que deja Excel' % ref)
        c = re.search(r'<dataValidations count="(\d+)">', self.x)
        if not c:
            falla('%s: no tiene listas' % self.nombre)
        nueva = ('<dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" promptTitle="%s" prompt="%s" sqref="%s">'
                 '<formula1>%s</formula1></dataValidation>' % (html.escape(titulo), html.escape(mensaje), ref, esc(formula)))
        fin = self.x.index('</dataValidations>')
        self.x = self.x[:fin] + nueva + self.x[fin:]
        self.x = self.x[:c.start(1)] + str(int(c.group(1)) + 1) + self.x[c.end(1):]

    def guardar(self):
        poner(self.parte, self.x)


if not ('DATOS' in hojas and 'CS-PB' in hojas and 'ELEM. MECA.' in hojas):
    falla('no es Rev. Muros.Mampo')

NIVELES = ['PB'] + ['%dN' % k for k in range(1, 10)]
MENSAJE_FYH = ('4200: varilla corrugada de grado 42 (la #2.5 o mayor). 6000: alambre o varilla corrugada laminada en frío, '
               'grado 60; es el máximo de 6.5.3.1.3. La toman todos los muros de la hoja.')
cuenta = []

# ================================================================ CS: la fluencia de las varillas en las juntas
for nv in NIVELES:
    h = Hoja('CS-' + nv)
    h.numero('BD7', '6000', '4200')
    h.lista_nueva('BD7', '"4200,6000"', 'Fluencia fyh (kg/cm²)', MENSAJE_FYH)
    h.texto('BD5', 'FLUENCIA fyh (fila 7) ≤ 6000', 'FLUENCIA fyh ▼ (fila 7): 4200 o 6000')
    h.texto('BD8', 'kg/cm²', 'kg/cm² · 4200 varilla de grado 42 · 6000 alambre laminado en frío (el máximo, 6.5.3.1.3)')
    h.guardar()
    cuenta.append((h.nombre, 'BD7 = 4200 con su lista (4200 o 6000); BD5 y BD8'))

# ================================================================ DATOS: la junta
h = Hoja('DATOS')
h.numero('E22', '1', '1.2')
h.texto('G22', 'Mamp. 10.2.4.1.2 (10 mm; hasta 12 con refuerzo horizontal) · 6.5.3.3.2 · Ø en la junta ≤ 0.75 hj (4.2.2.2.1)',
        'Mamp. 10.2.4.1.2: 12 mm con refuerzo horizontal en las juntas (10 mm sin él; hasta 15 con piezas artesanales, 10.2.4.1.3) '
        '· 6.5.3.3.2 · Ø en la junta ≤ 0.75 hj (4.2.2.2.1)')
h.guardar()
cuenta.append(('DATOS', 'E22 = 1.2 cm y G22'))

# ================================================================ calcChain y recálculo al abrir
wb = re.sub(r'<calcPr[^>]*/>', lambda m: re.sub(r' fullCalcOnLoad="\w+"', '', m.group(0)).replace('/>', ' fullCalcOnLoad="1"/>'), wb, count=1)
poner('xl/workbook.xml', wb)
if 'xl/calcChain.xml' in partes:
    del partes['xl/calcChain.xml']
    poner('[Content_Types].xml', re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', leer('[Content_Types].xml')))
    poner('xl/_rels/workbook.xml.rels', re.sub(r'<Relationship [^>]*Target="calcChain.xml"[^>]*/>', '', leer('xl/_rels/workbook.xml.rels')))

if vba_original is not None and partes.get('xl/vbaProject.bin') != vba_original:
    falla('las macros cambiaron (no debía pasar)')

with zipfile.ZipFile(DESTINO, 'w') as z:
    for i in infos:
        if i.filename in partes:
            z.writestr(i, partes[i.filename])

print('Listo:', DESTINO, '(Rev. Muros.Mampo)')
for nombre, que in cuenta:
    print('  %-8s %s' % (nombre, que))
