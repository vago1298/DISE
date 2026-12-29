#!/usr/bin/env python3
"""
La varilla #2 solo para estribos en los libros de la empresa: «Rev. Muros.Mampo.xlsm» y «6. Cadenas y
Castillos.xlsm». Trabaja sobre el XML del libro, sin Excel. LAS MACROS NO SE TOCAN (xl/vbaProject.bin se copia
tal cual) y no se mueve ninguna celda: cambian listas, fórmulas, rótulos y un dato en su lugar, y se escriben
dos celdas que estaban vacías (CS BH7 y DATOS H40).

LO QUE DIJO EL USUARIO (ronda 6), a la pregunta «una varilla #2 no alcanza a anclarse en un castillo de 15 cm
(pide 20.4 cm y hay 13.4) y la hoja no lo revisa, ¿agrego esa revisión?»: «la var #2 solo debe ser estribos».
El #2 de estos libros es el de los estribos (Rev. Muros, DATOS E19: «fy estribos (alambrón ≥ 2100)»; Cadenas y
Castillos, L6: «fy alambrón»), y el refuerzo horizontal en las juntas tiene que ser de barras corrugadas o de
alambres corrugados laminados en frío (NTC-Mampostería 2023, 6.5.3.1.1). Así que el #2 deja de ofrecerse para
lo que no es estribo y, si alguien lo escribe, una revisión lo marca.

REV. MUROS.MAMPO
 1. Hojas CS-PB … CS-9N, el refuerzo horizontal en las juntas (6.5.3, el bloque BB:BP):
    - BB7 (VARILLA #): la lista es DATOS I14:I19 (del #2.5 al #8; era I13:I19, con el #2), y el valor por
      omisión pasa del 2 al 2.5, la varilla más chica que queda;
    - BH7 (la columna REV., en el renglón de los datos; estaba vacía): la revisión de esa varilla. «NO CUMPLE:
      el #2 es solo para estribos»; «NO CUMPLE: Ø … mm > 0.75 hj = … mm (4.2.2.2.1)» si no cabe en la junta
      (4.2.2.2.1: «El diámetro del refuerzo horizontal no será menor que 3.5 mm ni mayor que tres cuartas
      partes del espesor de la junta»; hj es DATOS E22), y «CUMPLE». Con hj = 1 cm el #2.5 (7.9 mm) no cabe
      (0.75 hj = 7.5 mm); con hj = 1.2 cm sí (9 mm): 10.2.4.1.2 deja juntas de hasta 12 mm si llevan refuerzo
      horizontal (y 10.2.4.1.3, de hasta 15 mm con piezas artesanales). En Excel, rojo o verde como las
      decisiones de la hoja (un formato condicional nuevo, con los mismos estilos);
    - la REV. de cada muro con varillas cuenta esa revisión: BH (el bloque de varillas) y AA (REV. CUANTÍA,
      cuando el muro lleva ALAMBRE), que RESUMEN cuenta en «Refuerzo horizontal fuera de norma o requerido»
      (renglón 14). BH y AA son compartidas en bloques de 32 renglones: se cambia cada maestra;
    - el rótulo BH8 lo dice.
 2. DATOS:
    - E40 (Castillo: número de barra longitudinal; la toman las dalas de los antepechos, hojas AP): lista
      I14:I19, sin el #2 (no tenía lista);
    - H40 (vacía; como H18): «NO CUMPLE: el #2 es solo para estribos» si E40 = 2;
    - G40 (la referencia, vacía) y G22 (hj: «Mamp. 6.5.3.3.2 (10 a 12 mm)») dicen las reglas.
 3. Hojas FC-PB … FC-9N, la barra longitudinal del castillo de cada muro (K, «captura · DATOS I13:I19»): la
    lista es I14:I19, la REV. ACERO LONG. (Z, que RESUMEN cuenta en «Castillos / refuerzo interior fuera de
    norma», renglón 16) dice MAL con un #2, y los rótulos K8 y Z8 lo dicen.
 4. Hojas AP-PB … AP-9N, la varilla de la dala del antepecho (V, captura o DATOS E40): la REV. ACERO DALA (AF)
    dice MAL con un #2 (y la DECISIÓN del antepecho, NO PASA); el rótulo AF8 lo dice.
 5. Hojas de entrada MPB … M9N: la lista de las barras que no son estribo (S, la barra del castillo; AF, AH y
    AL, las de los muros de concreto) es I14:I19; ESTRIBO No. (V) sigue con I13:I19, con el #2.

6. CADENAS Y CASTILLOS
    - La lista de «Var N°» de las varillas longitudinales (I15:I34 y K15:K34) es $P$16:$P$24, sin el #2; la de
      «# Var Est» (C38:C57) sigue con $P$15:$P$24;
    - «¿Cumple? db ≤ mín(t, h)/6 (4.2.2.1.2)» (M38:M57, la de las varillas longitudinales) dice primero «NO
      CUMPLE: el #2 es solo para estribos» si un grupo de varillas con cantidad (H o J) es del #2. El segundo
      grupo viene vacío como «0 × #2» (J = 0, K = 2; así lo escribe también la macro AgregarK) y no cuenta.

Además: sin calcChain (si lo hubiera) y con recálculo al abrir (fullCalcOnLoad). Antes de cambiar cada celda se
comprueba que tenga lo que se espera; si no, se detiene sin escribir nada. Después se corre
tools/recalcular-libro sobre DESTINO (tiene que terminar en LISTO) para guardar los resultados.

Uso: python3 tools/ntc2023_varilla_estribos.py ORIGEN.xlsm DESTINO.xlsm
"""
import html
import os
import re
import sys
import uuid
import zipfile

if len(sys.argv) != 3:
    sys.exit('Uso: python3 tools/ntc2023_varilla_estribos.py ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = sys.argv[1], sys.argv[2]

zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
vba_original = partes.get('xl/vbaProject.bin')


def leer(n):
    return partes[n].decode('utf-8')


def poner(n, texto):
    partes[n] = texto.encode('utf-8')


def falla(msg):
    sys.exit('ntc2023_varilla_estribos: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def esc(s):
    return html.escape(s, quote=False)


def cn(c):
    n = 0
    for ch in c:
        n = n * 26 + ord(ch) - 64
    return n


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
    """Los cambios de una hoja, sobre su XML; cada uno comprueba lo que había."""

    def __init__(self, nombre):
        if nombre not in hojas:
            falla('no está la hoja «%s»' % nombre)
        self.nombre, self.parte = nombre, hojas[nombre]
        self.x = leer(self.parte)
        self.otras = []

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
        """Un rótulo: el texto que tenía (también '' si estaba vacía) por otro, en línea, con su estilo."""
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

    def formula_en_vacia(self, ref, formula, estilo=None):
        """Una fórmula de texto en una celda vacía (o con el texto ''), con su estilo o el que se diga; si la celda no
        existe, se agrega en su renglón, en el orden de las columnas."""
        m = re.search(CELDA % ref, self.x, re.S)
        xml = lambda attrs: '<c r="%s"%s t="str"><f>%s</f><v></v></c>' % (ref, attrs, esc(formula))
        if m:
            attrs, interior = m.group(1), m.group(2) or ''
            if self._texto_de(attrs, interior) != '':
                falla('%s!%s: se esperaba vacía y tiene %r' % (self.nombre, ref, interior))
            attrs = re.sub(r' t="\w+"', '', attrs)
            if estilo is not None:
                attrs = re.sub(r' s="\d+"', '', attrs) + ' s="%d"' % estilo
            self._poner(m, xml(attrs))
            return
        col, fila = re.match(r'([A-Z]+)(\d+)$', ref).groups()
        r = re.search(r'<row r="%s"[^>]*>(.*?)</row>' % fila, self.x, re.S)
        if not r:
            falla('%s: no existe el renglón %s' % (self.nombre, fila))
        nuevo = xml('' if estilo is None else ' s="%d"' % estilo)
        despues = [c for c in re.finditer(r'<c r="([A-Z]+)%s"' % fila, r.group(1)) if cn(c.group(1)) > cn(col)]
        pos = r.start(1) + (despues[0].start() if despues else len(r.group(1)))
        self.x = self.x[:pos] + nuevo + self.x[pos:]

    def columna(self, col, filas, vieja, nueva):
        """Las fórmulas de una columna en esos renglones: cada maestra (o fórmula propia) tiene que ser vieja(r) (o una de
        las que dé, si da varias) y queda nueva(r); las hijas de una maestra cambiada se quedan (siguen a su maestra).
        Devuelve cuántas cambiaron; en self.otras, los renglones que tenían otra de las viejas que la primera."""
        filas = set(filas)
        hechas, maestras_cambiadas, hijas = 0, set(), []

        def cambiar(m):
            nonlocal hechas
            r = int(m.group(1))
            attrs, interior = m.group(2), m.group(3) or ''
            if r not in filas:
                return m.group(0)
            f = re.search(r'<f((?: [a-z]+="[^"]*")*)(?:/>|>(.*?)</f>)', interior, re.S)
            if not f:
                return m.group(0)
            fa = f.group(1)
            si = re.search(r'si="(\d+)"', fa)
            if f.group(2) is None:
                hijas.append((r, si.group(1) if si else None))
                return m.group(0)
            actual = html.unescape(f.group(2))
            viejas = (vieja(r),) if isinstance(vieja(r), str) else tuple(vieja(r))
            if actual not in viejas:
                falla('%s!%s%d: la fórmula no es la esperada.\n  está:     %s\n  esperada: %s' % (self.nombre, col, r, actual, viejas[0]))
            if actual != viejas[0]:
                self.otras.append('%s%d' % (col, r))
            if si:
                maestras_cambiadas.add(si.group(1))
            hechas += 1
            interior = interior[:f.start()] + '<f%s>%s</f>' % (fa, esc(nueva(r))) + interior[f.end():]
            return '<c r="%s%d"%s>%s</c>' % (col, r, attrs, interior)

        self.x = re.sub(r'<c r="%s(\d+)"((?: [a-zA-Z:]+="[^"]*")*)(?:/>|>(.*?)</c>)' % col, cambiar, self.x, flags=re.S)
        sueltas = [r for r, si in hijas if si not in maestras_cambiadas]
        if sueltas:
            falla('%s!%s: hay fórmulas compartidas cuya maestra no se cambió (renglones %s)' % (self.nombre, col, sueltas[:6]))
        if hechas == 0:
            falla('%s!%s: no se encontró ninguna fórmula' % (self.nombre, col))
        return hechas

    def x14_lista(self, sqref, vieja, nueva, prompt=None):
        """La lista de una validación x14 (las que leen otra hoja) con esas celdas: su fórmula, y el mensaje."""
        patron = r'<x14:dataValidation ([^>]*)><x14:formula1><xm:f>%s</xm:f></x14:formula1><xm:sqref>%s</xm:sqref></x14:dataValidation>' % (
            re.escape(vieja), re.escape(sqref))
        m = re.search(patron, self.x)
        if not m:
            falla('%s: no está la lista %s de %s' % (self.nombre, vieja, sqref))
        attrs = m.group(1)
        if prompt is not None:
            attrs = re.sub(r' prompt="[^"]*"', ' prompt="%s"' % html.escape(prompt), attrs)
        self._poner(m, '<x14:dataValidation %s><x14:formula1><xm:f>%s</xm:f></x14:formula1><xm:sqref>%s</xm:sqref></x14:dataValidation>'
                    % (attrs, nueva, sqref))

    def x14_partir(self, vieja, sqref, quedan, aparte, nueva):
        """Parte una validación x14: las celdas «quedan» siguen con su lista y las de «aparte» van con la nueva (otra
        validación, con los mismos atributos y su propio identificador)."""
        patron = r'<x14:dataValidation ([^>]*)><x14:formula1><xm:f>%s</xm:f></x14:formula1><xm:sqref>%s</xm:sqref></x14:dataValidation>' % (
            re.escape(vieja), re.escape(sqref))
        m = re.search(patron, self.x)
        if not m or sorted(sqref.split()) != sorted((quedan + ' ' + aparte).split()):
            falla('%s: no está la lista %s de %s' % (self.nombre, vieja, sqref))
        attrs = m.group(1)
        otro = re.sub(r'xr:uid="\{[^}]*\}"', 'xr:uid="{%s}"' % str(uuid.uuid4()).upper(), attrs)
        xml = ('<x14:dataValidation %s><x14:formula1><xm:f>%s</xm:f></x14:formula1><xm:sqref>%s</xm:sqref></x14:dataValidation>' % (attrs, vieja, quedan)
               + '<x14:dataValidation %s><x14:formula1><xm:f>%s</xm:f></x14:formula1><xm:sqref>%s</xm:sqref></x14:dataValidation>' % (otro, nueva, aparte))
        self._poner(m, xml)
        c = re.search(r'<x14:dataValidations count="(\d+)"', self.x)
        self.x = self.x[:c.start(1)] + str(int(c.group(1)) + 1) + self.x[c.end(1):]

    def lista(self, sqref, vieja, nueva):
        """La lista de una validación normal con esas celdas."""
        patron = r'(<dataValidation [^>]*sqref="%s"[^>]*><formula1>)%s(</formula1>)' % (re.escape(sqref), re.escape(vieja))
        m = re.search(patron, self.x)
        if not m:
            falla('%s: no está la lista %s de %s' % (self.nombre, vieja, sqref))
        self._poner(m, m.group(1) + nueva + m.group(2))

    def lista_partir(self, vieja, sqref, quedan, aparte, nueva):
        """Parte una validación normal: «quedan» con su lista, «aparte» con la nueva."""
        patron = r'<dataValidation ([^>]*)sqref="%s"([^>]*)><formula1>%s</formula1></dataValidation>' % (re.escape(sqref), re.escape(vieja))
        m = re.search(patron, self.x)
        if not m or sorted(sqref.split()) != sorted((quedan + ' ' + aparte).split()):
            falla('%s: no está la lista %s de %s' % (self.nombre, vieja, sqref))
        a, b = m.group(1), m.group(2)
        self._poner(m, '<dataValidation %ssqref="%s"%s><formula1>%s</formula1></dataValidation>' % (a, quedan, b, vieja)
                    + '<dataValidation %ssqref="%s"%s><formula1>%s</formula1></dataValidation>' % (a, aparte, b, nueva))
        c = re.search(r'<dataValidations count="(\d+)"', self.x)
        self.x = self.x[:c.start(1)] + str(int(c.group(1)) + 1) + self.x[c.end(1):]

    def lista_nueva(self, ref, formula, titulo, mensaje):
        """Una lista nueva en una celda que no tenía."""
        if re.search(r'<dataValidation [^>]*sqref="(?:[^"]* )?%s(?: [^"]*)?"' % ref, self.x):
            falla('%s!%s: ya tiene una lista' % (self.nombre, ref))
        c = re.search(r'<dataValidations count="(\d+)">', self.x)
        if not c:
            falla('%s: no tiene listas' % self.nombre)
        nueva = ('<dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" promptTitle="%s" prompt="%s" sqref="%s">'
                 '<formula1>%s</formula1></dataValidation>' % (html.escape(titulo), html.escape(mensaje), ref, formula))
        fin = self.x.index('</dataValidations>')
        self.x = self.x[:fin] + nueva + self.x[fin:]
        self.x = self.x[:c.start(1)] + str(int(c.group(1)) + 1) + self.x[c.end(1):]

    def colores_de_decision(self):
        """Los estilos (dxfId) rojo y verde de las decisiones de la hoja: los de «NO PASA / MAL» y «PASA / BIEN»."""
        rojo = re.search(r'<cfRule type="expression" dxfId="(\d+)" priority="\d+"><formula>OR\(A10="NO PASA",A10="MAL"\)</formula>', self.x)
        verde = re.search(r'<cfRule type="expression" dxfId="(\d+)" priority="\d+"><formula>OR\(A10="PASA",A10="BIEN"\)</formula>', self.x)
        if not rojo or not verde:
            falla('%s: no encontré el formato de las decisiones' % self.nombre)
        return int(rojo.group(1)), int(verde.group(1))

    def formato_condicional(self, ref, reglas):
        """Un formato condicional nuevo para una celda: reglas [(dxfId, fórmula)], con prioridades después de las de la hoja."""
        if 'sqref="%s"' % ref in self.x:
            falla('%s!%s: ya tiene formato condicional' % (self.nombre, ref))
        p = max([int(x) for x in re.findall(r'<cfRule [^>]*priority="(\d+)"', self.x)] or [0])
        xml = '<conditionalFormatting sqref="%s">' % ref + ''.join(
            '<cfRule type="expression" dxfId="%d" priority="%d"><formula>%s</formula></cfRule>' % (d, p + k + 1, esc(f))
            for k, (d, f) in enumerate(reglas)) + '</conditionalFormatting>'
        fin = self.x.rindex('</conditionalFormatting>') + len('</conditionalFormatting>')
        self.x = self.x[:fin] + xml + self.x[fin:]

    def guardar(self):
        poner(self.parte, self.x)


NIVELES = ['PB'] + ['%dN' % k for k in range(1, 10)]
FILAS = list(range(10, 210)) + list(range(212, 412))
FILAS_AP = list(range(10, 110)) + list(range(212, 312))
NO_2 = 'NO CUMPLE: el #2 es solo para estribos'
cuenta = []

if 'DATOS' in hojas and 'CS-PB' in hojas and 'ELEM. MECA.' in hojas:
    libro = 'Rev. Muros.Mampo'
    # ============================================================ CS: las varillas en las juntas
    rev_varilla = (
        'IF(N($BB$7)=2,"%s",IF(ISNA(MATCH($BB$7,DATOS!$I$14:$I$19,0)),"NO CUMPLE: la varilla no está en DATOS I14:I19",'
        'IF(VLOOKUP($BB$7,DATOS!$I$14:$J$19,2,FALSE)>7.5*DATOS!$E$22+0.0001,'
        '"NO CUMPLE: Ø "&TEXT(VLOOKUP($BB$7,DATOS!$I$14:$J$19,2,FALSE),"0.0")&" mm > 0.75 hj = "&TEXT(7.5*DATOS!$E$22,"0.0")&" mm (4.2.2.2.1)",'
        'IF(VLOOKUP($BB$7,DATOS!$I$14:$J$19,2,FALSE)<3.5,"NO CUMPLE: Ø < 3.5 mm (4.2.2.2.1)","CUMPLE"))))' % NO_2)
    for nv in NIVELES:
        h = Hoja('CS-' + nv)
        h.x14_lista('BB7', 'DATOS!$I$13:$I$19', 'DATOS!$I$14:$I$19')
        h.numero('BB7', '2', '2.5')
        h.formula_en_vacia('BH7', rev_varilla)
        h.texto('BH8', 'mín ≤ ph·fyh ≤ máx · sh ≤ 6 hiladas, 45 cm', 'mín ≤ ph·fyh ≤ máx · sh ≤ 6 hiladas, 45 cm · la varilla (BH7)')
        rojo, verde = h.colores_de_decision()
        h.formato_condicional('BH7', [(rojo, 'LEFT(BH7,9)="NO CUMPLE"'), (verde, 'BH7="CUMPLE"')])
        n1 = h.columna('BH', FILAS,
                       lambda r: ('IF($B{r}="","",IF(OR($P{r}="PASA",$P{r}="F/DISEÑO",$E{r}="NO CONFINADO"),"-",IF($E{r}="CONCRETO","F/DISEÑO",'
                                  'IF(AND(BE{r}>=BF{r},BE{r}<=BG{r}+0.0001,BC{r}<=45,$BB$8<=6,BD{r}<=6000),"BIEN","MAL"))))').format(r=r),
                       lambda r: ('IF($B{r}="","",IF(OR($P{r}="PASA",$P{r}="F/DISEÑO",$E{r}="NO CONFINADO"),"-",IF($E{r}="CONCRETO","F/DISEÑO",'
                                  'IF(AND(BE{r}>=BF{r},BE{r}<=BG{r}+0.0001,BC{r}<=45,$BB$8<=6,BD{r}<=6000,$BH$7="CUMPLE"),"BIEN","MAL"))))').format(r=r))
        # CS-PB AA227 es una fórmula aparte dentro del bloque de AA212: ntc2023_muros_mampo.py (cambio 7) cambió solo las
        # maestras de los bloques y ahí quedó sin «≤ 6 hiladas» (6.5.3.2.1). Se acepta también esa y queda como las demás.
        n2 = h.columna('AA', FILAS,
                       lambda r: [x.format(r=r) for x in (
                           'IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(S{r}="NINGUNO",IF($E{r}="NO CONFINADO","NO APLICA",'
                           'IF(OR(J{r}>=10,E{r}="REF. INTERIOR"),"REQUIERE","SIN REF.")),IF(AND(X{r}>=Y{r},X{r}<=Z{r}+0.0001,'
                           'W{r}<=IF(S{r}="MALLA",100,45),OR(S{r}="MALLA",$BB$8<=6)),"BIEN","MAL"))))',
                           'IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(S{r}="NINGUNO",IF($E{r}="NO CONFINADO","NO APLICA",'
                           'IF(OR(J{r}>=10,E{r}="REF. INTERIOR"),"REQUIERE","SIN REF.")),IF(AND(X{r}>=Y{r},X{r}<=Z{r}+0.0001,'
                           'W{r}<=IF(S{r}="MALLA",100,45)),"BIEN","MAL"))))')],
                       lambda r: ('IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(S{r}="NINGUNO",IF($E{r}="NO CONFINADO","NO APLICA",'
                                  'IF(OR(J{r}>=10,E{r}="REF. INTERIOR"),"REQUIERE","SIN REF.")),IF(AND(X{r}>=Y{r},X{r}<=Z{r}+0.0001,'
                                  'W{r}<=IF(S{r}="MALLA",100,45),OR(S{r}="MALLA",AND($BB$8<=6,$BH$7="CUMPLE"))),"BIEN","MAL"))))').format(r=r))
        h.guardar()
        cuenta.append((h.nombre, n1 + n2 + 1, 'BB7 = 2.5 y su lista; BH7; BH y AA' + (' (%s sin «≤ 6 hiladas»: ya la lleva)' % ', '.join(h.otras) if h.otras else '')))

    # ============================================================ DATOS
    h = Hoja('DATOS')
    h.lista_nueva('E40', '$I$14:$I$19', 'Barra longitudinal (#)', 'Del #2.5 en adelante: el #2 es solo para estribos (E41). La toman las dalas de los antepechos (hojas AP).')
    h.formula_en_vacia('H40', 'IF(N(E40)=2,"%s","")' % NO_2, estilo=int(re.search(r' s="(\d+)"', h._celda('H18').group(1)).group(1)))
    h.texto('G40', '', 'Sin el #2: es solo para estribos (E41) · dalas de los antepechos')
    h.texto('G22', 'Mamp. 6.5.3.3.2 (10 a 12 mm)', 'Mamp. 10.2.4.1.2 (10 mm; hasta 12 con refuerzo horizontal) · 6.5.3.3.2 · Ø en la junta ≤ 0.75 hj (4.2.2.2.1)')
    h.guardar()
    cuenta.append(('DATOS', 4, 'E40 con lista, H40, G40 y G22'))

    # ============================================================ FC: la barra del castillo de cada muro
    for nv in NIVELES:
        h = Hoja('FC-' + nv)
        h.x14_lista('K10:K209 K212:K411', 'DATOS!$I$13:$I$19', 'DATOS!$I$14:$I$19',
                    prompt='No. de barra longitudinal del castillo de cada extremo (area en DATOS I14:K19). El #2 es solo para estribos.')
        n = h.columna('Z', FILAS,
                      lambda r: 'IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(E{r}<>"CONFINADO","-",IF(AND(X{r}>=Y{r},N(J{r})>=4),"BIEN","MAL"))))'.format(r=r),
                      lambda r: ('IF($B{r}="","",IF($E{r}="CONCRETO","F/DISEÑO",IF(E{r}<>"CONFINADO","-",'
                                 'IF(AND(X{r}>=Y{r},N(J{r})>=4,N(K{r})<>2),"BIEN","MAL"))))').format(r=r))
        h.texto('K8', 'captura · DATOS I13:I19', 'captura · DATOS I14:I19 (el #2 es solo para estribos)')
        h.texto('Z8', '≥ 4 barras', '≥ 4 barras · sin #2 (solo estribos)')
        h.guardar()
        cuenta.append((h.nombre, n, 'K: lista; Z'))

    # ============================================================ AP: la varilla de la dala del antepecho
    for nv in NIVELES:
        h = Hoja('AP-' + nv)
        n = h.columna('AF', FILAS_AP,
                      lambda r: 'IF($A{r}="","",IF($AR{r}<>"","-",IF(AND(W{r}>=AE{r}-0.0001,U{r}>=4),"BIEN","MAL")))'.format(r=r),
                      lambda r: 'IF($A{r}="","",IF($AR{r}<>"","-",IF(AND(W{r}>=AE{r}-0.0001,U{r}>=4,N(V{r})<>2),"BIEN","MAL")))'.format(r=r))
        h.texto('AF8', 'As ≥ mín y ≥ 4 barras · 6.2.2.2', 'As ≥ mín y ≥ 4 barras · 6.2.2.2 · sin #2 (solo estribos)')
        h.guardar()
        cuenta.append((h.nombre, n, 'AF'))

    # ============================================================ las hojas de entrada
    for nv in NIVELES:
        h = Hoja('MPB' if nv == 'PB' else 'M' + nv)
        h.x14_partir('DATOS!$I$13:$I$19', 'S10:S209 S212:S411 AL10:AL209 AL212:AL411 AH10:AH209 AH212:AH411 AF10:AF209 AF212:AF411 V10:V209 V212:V411',
                     'V10:V209 V212:V411', 'S10:S209 S212:S411 AF10:AF209 AF212:AF411 AH10:AH209 AH212:AH411 AL10:AL209 AL212:AL411', 'DATOS!$I$14:$I$19')
        h.guardar()
        cuenta.append((h.nombre, 0, 'listas: V con el #2; S, AF, AH y AL sin él'))

elif 'Cadenas y Castillos' in hojas:
    libro = '6. Cadenas y Castillos'
    h = Hoja('Cadenas y Castillos')
    h.lista_partir('$P$15:$P$24', 'I15:I34 K15:K34 C38:C57', 'C38:C57', 'I15:I34 K15:K34', '$P$16:$P$24')

    def m_vieja(r):
        k = r - 23
        return ('IF(OR($B{r}="",C{k}="",D{k}=""),"",IF(MAX(IF(H{k}>0,IFERROR(VLOOKUP(I{k},$P$15:$U$24,2,FALSE),0),0),'
                'IF(J{k}>0,IFERROR(VLOOKUP(K{k},$P$15:$U$24,2,FALSE),0),0))<=MIN(C{k},D{k})/6,"CUMPLE","NO CUMPLE"))').format(r=r, k=k)

    def m_nueva(r):
        k = r - 23
        return ('IF(OR($B{r}="",C{k}="",D{k}=""),"",IF(OR(AND(N(H{k})>0,N(I{k})=2),AND(N(J{k})>0,N(K{k})=2)),"%s",'
                'IF(MAX(IF(H{k}>0,IFERROR(VLOOKUP(I{k},$P$15:$U$24,2,FALSE),0),0),'
                'IF(J{k}>0,IFERROR(VLOOKUP(K{k},$P$15:$U$24,2,FALSE),0),0))<=MIN(C{k},D{k})/6,"CUMPLE","NO CUMPLE")))').format(r=r, k=k) % NO_2

    n = h.columna('M', range(38, 58), m_vieja, m_nueva)
    h.texto('M37', '¿Cumple? db ≤ mín(t, h)/6 (4.2.2.1.2)', '¿Cumple? db ≤ mín(t, h)/6 (4.2.2.1.2) · sin #2 (solo estribos)')
    h.guardar()
    cuenta.append((h.nombre, n + 1, 'listas de I y K sin el #2; M38:M57; M37'))
else:
    falla('no es Rev. Muros.Mampo ni Cadenas y Castillos')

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

print('Listo:', DESTINO, '(%s)' % libro)
for nombre, n, que in cuenta:
    print('  %-20s %4d fórmulas  %s' % (nombre, n, que))
