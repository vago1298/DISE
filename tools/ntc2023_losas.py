#!/usr/bin/env python3
"""
Pone al día con las NTC 2023 los dos libros de losas de CadLink:

    maciza       «LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm» (todas sus hojas de tablero)
    cimentacion  «LOSA DE CIMENTACION NTC2023.xlsm» (hoja CALCULO)

Trabaja sobre el XML del libro, sin Excel ni librerías. LAS MACROS NO SE TOCAN: xl/vbaProject.bin
se copia byte por byte, igual que los dibujos, botones, estilos, nombres definidos y la tabla de
textos compartidos (los rótulos que cambian se escriben «en línea» en su celda). No se inserta ni
se borra ningún renglón y ninguna celda cambia de lugar: las fórmulas cambian dentro de su celda y
las revisiones nuevas van en renglones que estaban vacíos.

Antes de cambiar cada fórmula o rótulo se comprueba que el libro trae el que se espera; si no,
el script se detiene con un mensaje y no escribe nada (así no se aplica en silencio a otra
versión del libro). Las fórmulas que cambian se quedan sin resultado guardado: al final se pide a
Excel recalcular todo al abrir (fullCalcOnLoad, sin calcChain.xml) y los resultados se ponen al
día con el motor de CadLink:

    dotnet tools/recalcular-libro/bin/Debug/net8.0/recalcular-libro.dll "LIBRO.xlsm"

Uso:
    python3 tools/ntc2023_losas.py maciza ORIGEN.xlsm DESTINO.xlsm
    python3 tools/ntc2023_losas.py cimentacion ORIGEN.xlsm DESTINO.xlsm

ORIGEN es el libro como está en git, por ejemplo:
    git -C /projects/sandbox/DISE show HEAD:"client/src/CadLink.App/Plantillas/Hojas/LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm" > maciza.xlsm

Cada cambio dice abajo, en su comentario, el inciso y la frase de la norma que lo pide.
"""
import html
import re
import sys
import zipfile


class LibroInesperado(Exception):
    """El libro no es la versión que este script sabe corregir."""


def esc(texto):
    return html.escape(texto, quote=False)


# --------------------------------------------------------------------------- el libro y sus hojas

class Hoja:
    """El XML de una hoja, con lo necesario para cambiar celdas en su lugar."""

    def __init__(self, nombre, xml, comunes):
        self.nombre = nombre
        self.x = xml
        self.comunes = comunes

    def _buscar(self, ref):
        m = re.search(r'<c r="%s"((?:\s[^>]*?)?)(/>|>(.*?)</c>)' % ref, self.x, re.S)
        if not m:
            return None
        return m

    def _falla(self, ref, que):
        raise LibroInesperado("%s!%s: %s" % (self.nombre, ref, que))

    def estilo(self, ref):
        m = self._buscar(ref)
        if not m:
            self._falla(ref, 'no existe la celda')
        s = re.search(r'\ss="(\d+)"', m.group(1))
        return s.group(1) if s else '0'

    def formula(self, ref):
        m = self._buscar(ref)
        if not m:
            return None
        interior = m.group(3) or ''
        f = re.search(r'<f([^>]*)>(.*?)</f>', interior, re.S)
        if f and 't="shared"' in f.group(1):
            self._falla(ref, 'es fórmula compartida (no se esperaba)')
        return html.unescape(f.group(2)) if f else None

    def texto(self, ref):
        m = self._buscar(ref)
        if not m:
            return None
        atributos, interior = m.group(1), m.group(3) or ''
        if '<f' in interior:
            return None
        t = re.search(r'\st="(\w+)"', atributos)
        t = t.group(1) if t else ''
        if t == 's':
            return self.comunes[int(re.search(r'<v>(\d+)</v>', interior).group(1))]
        if t == 'inlineStr':
            return html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', interior)))
        v = re.search(r'<v>(.*?)</v>', interior, re.S)
        return html.unescape(v.group(1)) if v else ''

    def _reemplazar(self, ref, nuevo):
        m = self._buscar(ref)
        self.x = self.x[:m.start()] + nuevo + self.x[m.end():]

    def cambiar_formula(self, ref, vieja, nueva):
        """Cambia la fórmula de la celda (con su mismo estilo) si es la que se espera."""
        actual = self.formula(ref)
        if actual != vieja:
            self._falla(ref, 'se esperaba la fórmula\n    =%s\n  y el libro trae\n    =%s' % (vieja, actual))
        # Sin resultado guardado: lo escribe recalcular-libro, y Excel lo recalcula al abrir.
        self._reemplazar(ref, '<c r="%s" s="%s"><f>%s</f></c>' % (ref, self.estilo(ref), esc(nueva)))

    def cambiar_texto(self, ref, viejo, nuevo):
        """Cambia un rótulo, en línea en su celda (no toca la tabla de textos compartidos)."""
        actual = self.texto(ref)
        if actual != viejo:
            self._falla(ref, 'se esperaba el texto «%s» y el libro trae «%s»' % (viejo, actual))
        self._reemplazar(ref, self._celda_texto(ref, self.estilo(ref), nuevo))

    @staticmethod
    def _celda_texto(ref, estilo, texto):
        return '<c r="%s" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, estilo, esc(texto))

    def llenar_vacia(self, ref, estilo, formula=None, texto=None):
        """
        Escribe en una celda que hoy está vacía (solo trae su formato), con el estilo dado. Sin
        fórmula ni texto, la celda queda vacía con ese estilo.
        """
        m = self._buscar(ref)
        if not m:
            self._falla(ref, 'se esperaba la celda vacía con formato y no existe')
        if m.group(3):
            self._falla(ref, 'se esperaba vacía y trae «%s»' % m.group(3))
        if texto is not None:
            nuevo = self._celda_texto(ref, estilo, texto)
        elif formula is not None:
            nuevo = '<c r="%s" s="%s"><f>%s</f></c>' % (ref, estilo, esc(formula))
        else:
            nuevo = '<c r="%s" s="%s"/>' % (ref, estilo)
        self._reemplazar(ref, nuevo)

    def renglon(self, fila):
        m = re.search(r'<row r="%d"(?:\s[^>]*)?(?:/>|>.*?</row>)' % fila, self.x, re.S)
        return m

    def alto(self, fila, alto):
        """Pone el alto del renglón (el texto del rótulo ocupa dos líneas)."""
        m = self.renglon(fila)
        if not m:
            raise LibroInesperado('%s: no existe el renglón %d' % (self.nombre, fila))
        abre = re.match(r'<row[^>]*>', m.group(0)).group(0)
        if ' ht="' in abre:
            nueva = re.sub(r' ht="[^"]*"', ' ht="%s"' % alto, abre)
        else:
            nueva = abre.replace(' x14ac:dyDescent=', ' ht="%s" x14ac:dyDescent=' % alto, 1) \
                if ' x14ac:dyDescent=' in abre else abre[:-1] + ' ht="%s">' % alto
        self.x = self.x[:m.start()] + nueva + self.x[m.start() + len(abre):]

    def renglon_nuevo(self, fila, atributos, celdas, antes_de):
        """Agrega un renglón que no existía (vacío en la hoja), antes del renglón «antes_de»."""
        if self.renglon(fila):
            raise LibroInesperado('%s: se esperaba vacío el renglón %d y ya existe' % (self.nombre, fila))
        m = self.renglon(antes_de)
        if not m:
            raise LibroInesperado('%s: no existe el renglón %d' % (self.nombre, antes_de))
        nuevo = '<row r="%d" %s>%s</row>' % (fila, atributos, ''.join(celdas))
        self.x = self.x[:m.start()] + nuevo + self.x[m.start():]

    def reemplazar_xml(self, viejo, nuevo, que):
        if self.x.count(viejo) != 1:
            raise LibroInesperado('%s: no se encontró (una vez) %s' % (self.nombre, que))
        self.x = self.x.replace(viejo, nuevo, 1)


class Libro:
    def __init__(self, ruta):
        with zipfile.ZipFile(ruta) as z:
            self.orden = z.namelist()
            self.partes = {n: z.read(n) for n in self.orden}
        self.vba = self.partes.get('xl/vbaProject.bin')
        wb = self.leer('xl/workbook.xml')
        rels = self.leer('xl/_rels/workbook.xml.rels')
        destino = {}
        for r in re.findall(r'<Relationship [^>]*>', rels):
            i = re.search(r'Id="([^"]+)"', r).group(1)
            t = re.search(r'Target="([^"]+)"', r).group(1).lstrip('/')
            destino[i] = t if t.startswith('xl/') else 'xl/' + t
        self.hojas = {}
        for s in re.findall(r'<sheet [^>]*>', wb):
            nombre = html.unescape(re.search(r'name="([^"]*)"', s).group(1))
            self.hojas[nombre] = destino[re.search(r'r:id="([^"]+)"', s).group(1)]
        ss = self.leer('xl/sharedStrings.xml')
        self.comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si, re.S)))
                        for si in re.findall(r'<si>(.*?)</si>', ss, re.S)]
        self._abiertas = {}

    def leer(self, n):
        return self.partes[n].decode('utf-8')

    def hoja(self, nombre):
        if nombre not in self._abiertas:
            self._abiertas[nombre] = Hoja(nombre, self.leer(self.hojas[nombre]), self.comunes)
        return self._abiertas[nombre]

    def guardar(self, destino):
        for nombre, h in self._abiertas.items():
            self.partes[self.hojas[nombre]] = h.x.encode('utf-8')

        # Que Excel recalcule todo al abrir y rehaga la cadena de cálculo (las fórmulas nuevas
        # no están en ella): fullCalcOnLoad y sin calcChain.xml, como en los otros libros.
        wb = self.leer('xl/workbook.xml')
        calc = re.search(r'<calcPr[^>]*/>', wb)
        if not calc:
            raise LibroInesperado('workbook.xml sin <calcPr>')
        nuevo = re.sub(r' fullCalcOnLoad="\w+"', '', calc.group(0))[:-2] + ' fullCalcOnLoad="1"/>'
        self.partes['xl/workbook.xml'] = wb.replace(calc.group(0), nuevo, 1).encode('utf-8')
        if 'xl/calcChain.xml' in self.partes:
            del self.partes['xl/calcChain.xml']
            ct = self.leer('[Content_Types].xml')
            self.partes['[Content_Types].xml'] = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', ct).encode('utf-8')
            rels = self.leer('xl/_rels/workbook.xml.rels')
            self.partes['xl/_rels/workbook.xml.rels'] = re.sub(r'<Relationship [^>]*Target="[^"]*calcChain.xml"[^>]*/>', '', rels).encode('utf-8')

        assert self.partes.get('xl/vbaProject.bin') is self.vba, 'las macros no deben cambiar'
        with zipfile.ZipFile(destino, 'w', zipfile.ZIP_DEFLATED) as z:
            for n in [n for n in self.orden if n in self.partes]:
                z.writestr(n, self.partes[n])


# =========================================================================== LOSA MACIZA

# El peralte del lecho interior. La hoja dice en E37 «Lecho exterior; el lecho interior tiene
# d − db», pero las fórmulas usaban d = h − r también en el lecho interior. NTC-Concreto 2023, 5.2
# (MR de la sección con su d) y 3.6.1: d es la distancia de la fibra comprimida al centroide del
# acero de tensión de cada dirección. El acero del claro largo va encima del corto en el lecho
# inferior y debajo de él en el superior (como en CadLink.Diseno, LosaPerimetral.cs): d − db.
DI = '($C$37-$C$35)'

# Sección controlada por tensión. NTC-Concreto 2023, 6.7.3.3.1: «Losas sin presfuerzo deben ser
# consideradas como controladas por tensión para fines de la tabla 3.8.2.2»; tabla 3.8.2.2:
# controlada por tensión si εt ≥ εty + 0.003. Con εcu = 0.003 (3.6.1 d), c/d ≤ 0.003/(0.006 + εty).
# 3.8.2.4: «Para barras corrugadas, εty se calculará como fy/Es. En caso de barras corrugadas Grado
# 42, se acepta que εty = 0.002»: con fy = 4 200 el límite sigue en 0.375 (no 0.370); con otro fy,
# εty = fy/Es con Es = 2×10⁶ kg/cm² (como MaterialAcero.Ety del motor).
LIM = '0.003/(0.006+IF($C$23=4200,0.002,$C$23/2000000))'


def cd_vieja(as_cell):
    c = 'IF(NOT(TRUE),"-",IF((0.375)>0,(%s*$C$23/($C$24*100*$C$25)/$C$37)/(0.375),99))' % as_cell
    d = 'IF(NOT(TRUE),"N/A",IF((%s*$C$23/($C$24*100*$C$25)/$C$37)<=(0.375),"CUMPLE","NO CUMPLE"))' % as_cell
    return c, d


def cd_nueva(as_cell, d):
    c = 'IF(NOT(TRUE),"-",IF((%s)>0,(%s*$C$23/($C$24*100*$C$25)/%s)/(%s),99))' % (LIM, as_cell, d, LIM)
    dd = 'IF(NOT(TRUE),"N/A",IF((%s*$C$23/($C$24*100*$C$25)/%s)<=(%s),"CUMPLE","NO CUMPLE"))' % (as_cell, d, LIM)
    return c, dd


# Los seis bloques de flexión: (renglón del índice q, momento Mu, ¿lecho interior?).
BLOQUES = [
    (122, '$C$93', False),    # negativo bordes continuos, claro corto (lecho exterior)
    (130, '$C$97', True),     # negativo bordes continuos, claro largo (lecho interior)
    (138, '$C$101', False),   # negativo bordes discontinuos, claro corto
    (146, '$C$105', True),    # negativo bordes discontinuos, claro largo
    (154, '$C$109', False),   # positivo, claro corto
    (162, '$C$113', True),    # positivo, claro largo
]

TXT_CD_B = 'Revisión: Sección controlada por tensión, c/d ≤ 0.375'
TXT_CD_E = '6.7.3.3.1 y tabla 3.8.2.2 (εt ≥ 0.005)'
NUEVO_CD_B = 'Revisión: Sección controlada por tensión, c/d ≤ 0.003/(0.006 + εty)'
NUEVO_CD_E = '6.7.3.3.1 y tabla 3.8.2.2 (εt ≥ εty + 0.003); Grado 42: εty = 0.002 (3.8.2.4), c/d ≤ 0.375'

# Refuerzo de las esquinas exteriores (renglones 171 y 172, que estaban vacíos).
# NTC-Concreto 2023, 6.7.7.3.1: «En las esquinas exteriores de las losas apoyadas sobre muros de
# borde o donde una o más de las vigas de borde tenga un valor de αf mayor que 1.0, el refuerzo en
# la parte superior e inferior de la losa se deberá diseñar para resistir Mu por unidad de ancho
# debido a los efectos de esquina tal que sea igual al momento máximo positivo Mu por unidad de
# ancho en el tablero de la losa.» 6.7.7.3.1.2: «a partir de la esquina en una distancia en cada
# dirección igual a un quinto del claro más largo»; 6.7.7.3.1.3: «Alternativamente, el refuerzo se
# colocará en dos capas paralelas a los lados de la losa en la parte superior e inferior».
# Hay esquina exterior donde se juntan dos bordes discontinuos: tableros 4 (esquina), 5 y 6
# (extremos) y 7 (aislado). La hoja supone apoyos rígidos (αfm > 2.0, renglón 49), así que la
# esquina se toma restringida, como el motor (TableroPerimetral.EsquinasRestringidas = true).
# La separación se diseña con la varilla de la sección 2 y d − db (la capa de dentro), con el
# As mínimo y la separación máxima de los demás bloques.
MUE = 'MAX($C$109,$C$113)'
ARG_E = '1-2*%s*100/($C$26*100*%s^2*$C$24)' % (MUE, DI)
F_C171 = ('IF($C$9<4,"-",IF(%s<0,0,FLOOR(MIN($C$36*100/MAX((1-SQRT(%s))*$C$24/$C$23*100*%s,$C$119),$C$120),$C$121)))'
          % (ARG_E, ARG_E, DI))
AS_E = '($C$36*100/$C$171)'
MR_E = 'IF(N($C$171)>0,$C$26*%s*$C$23*(%s-%s*$C$23/(2*$C$24*100))/100,0)' % (AS_E, DI, AS_E)
F_C172 = 'IF(NOT($C$9>=4),"-",IF((%s)>0,(%s)/(%s),99))' % (MR_E, MUE, MR_E)
F_D172 = 'IF(NOT($C$9>=4),"N/A",IF((%s)<=(%s),"CUMPLE","NO CUMPLE"))' % (MUE, MR_E)


def es_tablero(libro, nombre):
    h = libro.hoja(nombre)
    return (h.texto('B1') or '').startswith('LOSA MACIZA PERIMETRALMENTE APOYADA') and \
        h.texto('B196') == 'Claro entre esquinas en dirección X, lx ='


def corregir_maciza(libro):
    if 'DATOS' not in libro.hojas or 'RESUMEN' not in libro.hojas:
        raise LibroInesperado('no es el libro LOSA MACIZA (faltan las hojas RESUMEN y DATOS)')
    tableros = [n for n in libro.hojas if n not in ('RESUMEN', 'DATOS') and es_tablero(libro, n)]
    if not tableros:
        raise LibroInesperado('no hay hojas de tablero en el libro')

    for nombre in tableros:
        h = libro.hoja(nombre)

        # --- Claros libres (renglones 42 y 43): Ln y β de la tabla 6.7.3.1.2 y el cortante.
        # Pie de la tabla 3.4.2.1: «Para el Caso I, a1 y a2 pueden tomarse como los claros libres
        # entre paños de vigas. Para el Caso II, a1 y a2 se tomarán como los claros entre ejes, pero
        # sin exceder del claro libre más dos veces el espesor de la losa» (así lo pide E12). El
        # libro restaba b también en el caso I, donde a1 y a2 ya son libres (Ln menor que el real:
        # del lado inseguro en el espesor mínimo). En el caso II el claro libre es a − mín(b, 2h).
        # Tabla 6.7.3.1.2, nota [2]: «L es el claro libre en la dirección larga, medida cara a cara».
        h.cambiar_formula('C42', '$C$13*100-$C$16', '$C$13*100-IF($C$11="I",0,MIN($C$16,2*$C$32))')
        h.cambiar_formula('C43', '$C$12*100-$C$16', '$C$12*100-IF($C$11="I",0,MIN($C$16,2*$C$32))')
        h.cambiar_texto('B42', 'Claro libre largo, Ln = a2 − b =', 'Claro libre largo, Ln = a2 − mín(b, 2h) =')
        h.cambiar_texto('E42', 'Tabla 6.7.3.1.2, nota [2]', 'Tabla 6.7.3.1.2, nota [2]; en el caso I, a2 ya es el claro libre')
        h.llenar_vacia('E43', h.estilo('E43'), texto='a1 − mín(b, 2h); en el caso I, a1 ya es el claro libre')

        # --- Muro sobre el tablero (C69). Tabla 3.4.4.2: factores para m = 0.5, 0.8 y 1.0, y 3.4.4.3
        # «Se interpolará linealmente entre los valores tabulados». Con m < 0.5 el libro ponía 1 (no
        # está en la tabla y es menor que todos sus valores); como el motor
        # (CoeficientesDeTablero.FactorDeMuro), se toma el de m = 0.5. (Con m < 0.5 la hoja ya pide
        # diseñar en una dirección, renglón 83.)
        h.cambiar_formula(
            'C69',
            'IF($C$14<0.5,1,IF($C$14<=0.8,$C$67+($C$68-$C$67)*($C$14-0.5)/0.3,$C$68+(1.6-$C$68)*(MIN($C$14,1)-0.8)/0.2))',
            'IF($C$14<=0.8,$C$67+($C$68-$C$67)*(MAX($C$14,0.5)-0.5)/0.3,$C$68+(1.6-$C$68)*(MIN($C$14,1)-0.8)/0.2)')
        h.cambiar_texto('E69', '3.4.4.3: interpolación lineal entre 0.5, 0.8 y 1.0 (factor 1.6 en m = 1.0)',
                        '3.4.4.3: interpolación entre 0.5, 0.8 y 1.0; con m < 0.5, el de 0.5')

        # --- As mínimo (C119, sin cambio de fórmula): en losas en dos direcciones el inciso es
        # 6.7.6.1.1, «As,mín = 0.0018Ag ... cerca de la cara a tensión de la losa en la dirección del
        # claro bajo consideración»; 13.8.2.1.1, contracción y temperatura, «no deberá ser menor que
        # 0.0018 en cualquier sección». El rótulo citaba 6.6.6.1.1 (losas en una dirección).
        h.cambiar_texto('E119', '6.6.6.1.1 y 13.8.2.1.1', '6.7.6.1.1 y 13.8.2.1.1 (0.0018·Ag)')

        # --- Títulos de las secciones 5 y 6: los incisos de lo que ahora se revisa en ellas (el As
        # mínimo de dos direcciones, 6.7.6.1.1; las esquinas, 6.7.7.3; el cortante a d del paño, 6.7.4.3).
        h.cambiar_texto('B117', '5. DISEÑO POR FLEXIÓN (5.2, 6.6.6.1 Y 6.7.7.2.2)',
                        '5. DISEÑO POR FLEXIÓN (5.2, 6.7.6.1.1, 6.7.7.2.2 Y 6.7.7.3)')
        h.cambiar_texto('B173', '6. REVISIÓN POR FUERZA CORTANTE (5.5)', '6. REVISIÓN POR FUERZA CORTANTE (6.7.4.3 Y 5.5)')

        # --- Flexión: d del lecho interior en los tres bloques del claro largo y c/d de la tabla
        # 3.8.2.2 en los seis.
        for q, mu, interior in BLOQUES:
            d = DI if interior else '$C$37'
            as_col = '$C$%d' % (q + 4)       # acero colocado del bloque
            if interior:
                h.cambiar_formula(
                    'C%d' % q,
                    'IF(1-2*%s*100/($C$26*100*$C$37^2*$C$24)<0,99,1-SQRT(1-2*%s*100/($C$26*100*$C$37^2*$C$24)))' % (mu, mu),
                    'IF(1-2*%s*100/($C$26*100*%s^2*$C$24)<0,99,1-SQRT(1-2*%s*100/($C$26*100*%s^2*$C$24)))' % (mu, DI, mu, DI))
                h.cambiar_formula('C%d' % (q + 1), '$C$%d*$C$24/$C$23*100*$C$37' % q,
                                  '$C$%d*$C$24/$C$23*100*%s' % (q, DI))
                h.cambiar_formula('C%d' % (q + 5),
                                  '$C$26*%s*$C$23*($C$37-%s*$C$23/(2*$C$24*100))/100' % (as_col, as_col),
                                  '$C$26*%s*$C$23*(%s-%s*$C$23/(2*$C$24*100))/100' % (as_col, DI, as_col))
                h.cambiar_texto('E%d' % q, '5.2 (99 = la sección no resiste)',
                                '5.2 con d − db, lecho interior (99 = la sección no resiste)')
                h.cambiar_texto('E%d' % (q + 5), '5.2.2', '5.2.2, con d − db')
            vieja_c, vieja_d = cd_vieja(as_col)
            nueva_c, nueva_d = cd_nueva(as_col, d)
            h.cambiar_formula('C%d' % (q + 7), vieja_c, nueva_c)
            h.cambiar_formula('D%d' % (q + 7), vieja_d, nueva_d)
            h.cambiar_texto('B%d' % (q + 7), TXT_CD_B, NUEVO_CD_B)
            h.cambiar_texto('E%d' % (q + 7), TXT_CD_E, NUEVO_CD_E)
            h.alto(q + 7, '25.5')

        # --- Esquinas exteriores (6.7.7.3), renglones 171 y 172.
        for c in 'BCDE':
            if h.estilo('%s171' % c) != '9':
                raise LibroInesperado('%s!%s171: se esperaba la celda vacía de separación (estilo 9)' % (nombre, c))
        h.llenar_vacia('B171', h.estilo('B125'),
                       texto='Refuerzo de esquina (arriba y abajo, dos capas paralelas a los lados, en a2/5 desde la esquina), separación =')
        h.llenar_vacia('C171', h.estilo('C125'), formula=F_C171)
        h.llenar_vacia('D171', h.estilo('D125'))
        h.llenar_vacia('E171', h.estilo('E125'),
                       texto='6.7.7.3.1.2 y 6.7.7.3.1.3: para Mu = máx. positivo, con d − db y la varilla de la sección 2; '
                             'se supone la esquina restringida (muros o vigas de borde con αf > 1)')
        h.alto(171, '25.5')
        h.renglon_nuevo(172, 'spans="2:5" x14ac:dyDescent="0.2"', [
            Hoja._celda_texto('B172', h.estilo('B128'), 'Revisión: Refuerzo de esquina, Mu ≤ MR'),
            '<c r="C172" s="%s"><f>%s</f></c>' % (h.estilo('C128'), esc(F_C172)),
            '<c r="D172" s="%s"><f>%s</f></c>' % (h.estilo('D128'), esc(F_D172)),
            Hoja._celda_texto('E172', h.estilo('E128'), '6.7.7.3.1 (tableros de esquina, extremos y aislados)'),
        ], antes_de=173)
        # El verde y el rojo de «CUMPLE / NO CUMPLE», como las demás revisiones de la hoja.
        h.reemplazar_xml('D168 D169 D184', 'D168 D169 D172 D184', 'el formato condicional de las revisiones')

        # --- Cortante (C175). La expresión (a1/2 − d)(0.95 − 0.5m)w es la de la edición 2004; la
        # NTC-Concreto 2023 ya no trae una para losas perimetrales (3.4 solo da momentos). Se toma,
        # como el motor (LosaPerimetral.cs) y como dice docs/diseno-ntc.md, la franja corta al centro
        # del borde largo con su área tributaria a 45°: el cortante en el paño es wu·a1/2, el wuLn/2
        # de la tabla 3.3.3.4 («Cara de todos los demás apoyos wuLn/2»; 1.15 en el primer apoyo
        # interior, que da C176), y 6.7.4.3.2 permite diseñar con el de la sección crítica a d del
        # paño: Vu = (a1 libre/2 − d)·wu. VcR sigue siendo la ec. 5.5.3.2.1.a (6.7.5.3.1.1).
        h.cambiar_formula('C175', '($C$12/2-$C$37/100)*(0.95-0.5*$C$14)*$C$77', '($C$43/200-$C$37/100)*$C$77')
        h.cambiar_texto('B175', 'Cortante en la sección crítica, (a1/2 − d)(0.95 − 0.5m)·wu =',
                        'Cortante a d del paño, (a1 libre/2 − d)·wu =')
        h.cambiar_texto('E175', 'Sección crítica a un peralte del paño del apoyo',
                        '6.7.4.3.2; área tributaria a 45° de la franja corta, como el wuLn/2 de la tabla 3.3.3.4 '
                        '(la NTC 2023 no trae expresión para losas perimetrales)')
        h.cambiar_texto('E176', '15% solo si el tablero tiene ambos tipos de borde',
                        'Tabla 3.3.3.4: 1.15 en el primer apoyo interior (tableros con bordes continuos y discontinuos)')
        h.alto(175, '25.5')
        h.alto(176, '25.5')

    return tableros


# =========================================================================== LOSA DE CIMENTACION

# Suma de cargas verticales sin factor de la combinación con sismo (la de C65 sin FCa).
S = '(((CM+Wdir)+CVi)+(0.1*(Lx*Ly)))'


def excentricidades(fx, fy):
    """(ex, ey) con factor 1.1 en todo (3.3.2 a) y con Fv·0.9 y el sismo con 1.1 (3.3.2 b)."""
    ea = ('(e0x+((%sMsX)/(FCa*%s)))' % (fx, S), '(e0y+((%sMsY)/(FCa*%s)))' % (fy, S))
    eb = ('(e0x+((%sMsX)/(0.9*%s)))' % (fx, S), '(e0y+((%sMsY)/(0.9*%s)))' % (fy, S))
    return ea, eb


B1C = 'IF((fpc<=300),0.85,MAX((1.05-(fpc/1400)),0.65))'
LIMC = '(0.003/(0.006+IF((fy=4200),0.002,(fy/2000000))))'


def corregir_cimentacion(libro):
    if 'CALCULO' not in libro.hojas or 'TABLAS NTC' not in libro.hojas:
        raise LibroInesperado('no es el libro LOSA DE CIMENTACION (faltan las hojas CALCULO y TABLAS NTC)')
    h = libro.hoja('CALCULO')

    # --- Presión de contacto con sismo: las dos condiciones de NTC-Cimentaciones 3.3.2. «En el
    # caso de cimentaciones sometidas a una fuerza F con componentes vertical Fv y horizontal Fh, con
    # excentricidad ex ... la revisión de seguridad deberá realizarse para las dos condiciones
    # siguientes: a) Aplicando los factores de carga indicados en la NTC-Acciones ... b) Considerando
    # que el componente vertical Fv de la fuerza es una carga favorable y que, por tanto, le
    # corresponde un factor de carga de 0.9.» El libro solo hacía a). Con b) la carga vertical es
    # 0.9·ΣQ y el momento de volteo conserva su 1.1: e = e0 + 1.1·Ms/(0.9·ΣQ) (mayor), A' = B'L'
    # (3.4.2.3.7 y 3.4.2.3.8) y q = 0.9ΣQ/A' contra r (3.4.2.1); el tercio medio (3.4.2.3.10) se
    # revisa con la mayor de las dos excentricidades. Si la resultante sale del área, no hay A'
    # (99 = no cumple).
    for fila_q, fila_e, q, fx, fy in ((69, 70, 'q_sx', 'FCa*', '(0.3*FCa)*'), (79, 80, 'q_sy', '(0.3*FCa)*', 'FCa*')):
        (exa, eya), (exb, eyb) = excentricidades(fx, fy)
        vieja_q = '(%s/r_suelo)' % q
        nueva_q = ('IF(OR((Lx-(2*%s))<=0,(Ly-(2*%s))<=0),99,(MAX(%s,((0.9*%s)/((Lx-(2*%s))*(Ly-(2*%s)))))/r_suelo))'
                   % (exb, eyb, q, S, exb, eyb))
        h.cambiar_formula('C%d' % fila_q, vieja_q, nueva_q)
        vieja_e = 'MAX((%s/(Lx/6)),(%s/(Ly/6)))' % (exa, eya)
        nueva_e = 'MAX((%s/(Lx/6)),(%s/(Ly/6)),(%s/(Lx/6)),(%s/(Ly/6)))' % (exa, eya, exb, eyb)
        h.cambiar_formula('C%d' % fila_e, vieja_e, nueva_e)
        h.cambiar_texto('B%d' % fila_q, 'Revisión: Presión q ≤ r (capacidad del suelo)', 'Revisión: Presión q ≤ r (también con Fv × 0.9)')
        h.cambiar_texto('E%d' % fila_q, 'NTC-Cim. 3.4.2.1', 'NTC-Cim. 3.4.2.1 y 3.3.2 a) y b)')
        h.cambiar_texto('B%d' % fila_e, 'Revisión: Excentricidad en el tercio medio', 'Revisión: Tercio medio, también con Fv × 0.9')
        h.cambiar_texto('E%d' % fila_e, 'NTC-Cim. 3.4.2.3.10', 'NTC-Cim. 3.4.2.3.10 y 3.3.2 b)')

    # --- Los cuatro lechos de la losa: separación libre mínima y sección controlada por tensión.
    lechos = [  # (renglón de la separación libre, renglón libre de abajo, varilla, As, d, ¿con bastones?)
        (121, 123, 'nb_ic', 's_ic', 'As_ic', 'd_ic', True),
        (134, 136, 'nb_il', 's_il', 'As_il', 'd_il', True),
        (147, 149, 'nb_sc', 's_sc', 'As_sc', 'd_sc', False),
        (160, 162, 'nb_sl', 's_sl', 'As_sl', 'd_sl', False),
    ]
    prioridad = max(int(p) for p in re.findall(r'priority="(\d+)"', h.x))
    for fila_s, fila_n, nb, s, as_, d, bastones in lechos:
        # NTC-Concreto 2023, 14.2.1: «La separación mínima libre entre barras paralelas no
        # presforzadas ... no será menor que 25 mm, db, ni que 1.5tmag.» El libro solo pedía 25 mm;
        # se agrega db (el agregado no es dato del libro: se dice en el rótulo).
        vlook = "VLOOKUP(%s,'TABLAS NTC'!$C$56:$E$61,2,FALSE)" % nb
        resto = "MAX(0.01,((100/(((100/%s)+%s)+IF((bay=\"SI\"),(100/s_y),0)))-%s)))" % (
            s, 'IF((bast="SI"),(100/s_b),0)' if bastones else '0', vlook)
        h.cambiar_formula('C%d' % fila_s, '(2.5/' + resto, '(MAX(2.5,%s)/' % vlook + resto)
        h.cambiar_texto('B%d' % fila_s, 'Revisión: Separación libre entre barras ≥ 2.5 cm', 'Revisión: Separación libre ≥ máx(2.5 cm, db)')
        h.cambiar_texto('E%d' % fila_s, '14.2', '14.2.1 (y ≥ 1.5·tmag)')

        # Sección controlada por tensión (renglón que estaba vacío bajo la última revisión del
        # lecho). NTC-Concreto 2023, 9.3.1.4: las losas de cimentación «se diseñarán con 6.7»;
        # 6.7.3.3.1: «Losas sin presfuerzo deben ser consideradas como controladas por tensión para
        # fines de la tabla 3.8.2.2», que pide εt ≥ εty + 0.003: c/d ≤ 0.003/(0.006 + εty), con
        # εty = 0.002 en Grado 42 (3.8.2.4). El MR de arriba usa FR = 0.9, que solo vale así.
        # c = a/β1 con a = As·fy/(0.85f'c·b) y β1 de la ec. 3.6.1.
        ultima = fila_n - 1
        estilos = [h.estilo('%s%d' % (c, ultima)) for c in 'BCDE']
        formula = '((((%s*fy)/(((0.85*fpc)*100)*%s))/%s)/%s)' % (as_, B1C, d, LIMC)
        h.renglon_nuevo(fila_n, 'spans="2:5" ht="25.5" customHeight="1" x14ac:dyDescent="0.2"', [
            Hoja._celda_texto('B%d' % fila_n, estilos[0], 'Revisión: Sección controlada por tensión, c/d ≤ 0.003/(0.006 + εty)'),
            '<c r="C%d" s="%s"><f>%s</f></c>' % (fila_n, estilos[1], esc(formula)),
            '<c r="D%d" s="%s"><f>%s</f></c>' % (fila_n, estilos[2], esc('IF((C%d<=1),"CUMPLE","NO CUMPLE")' % fila_n)),
            Hoja._celda_texto('E%d' % fila_n, estilos[3], '6.7.3.3.1 y tabla 3.8.2.2; Grado 42: εty = 0.002 (3.8.2.4), c/d ≤ 0.375'),
        ], antes_de=fila_n + 1)
        # El rojo de «D/C > 1», como en las demás revisiones (mismo formato diferencial que el renglón de arriba).
        m = re.search(r'<conditionalFormatting sqref="C%d"><cfRule type="expression" dxfId="(\d+)" priority="\d+">'
                      r'<formula>AND\(ISNUMBER\(C%d\),C%d&gt;1\)</formula></cfRule></conditionalFormatting>' % (ultima, ultima, ultima), h.x)
        if not m:
            raise LibroInesperado('CALCULO: no se encontró el formato condicional de C%d' % ultima)
        prioridad += 1
        regla = ('<conditionalFormatting sqref="C%d"><cfRule type="expression" dxfId="%s" priority="%d">'
                 '<formula>AND(ISNUMBER(C%d),C%d&gt;1)</formula></cfRule></conditionalFormatting>'
                 % (fila_n, m.group(1), prioridad, fila_n, fila_n))
        h.x = h.x[:m.end()] + regla + h.x[m.end():]

    # --- Cortante de la losa (C165). Era «Expresión de las NTC-Concreto 2004/2017 para losas en
    # dos direcciones», (a1/2 − d)(0.95 − 0.5m)·qu, que la NTC 2023 ya no trae. Como en la losa
    # maciza y en el motor: franja corta con su área tributaria a 45°, wu·Ln/2 en el paño (tabla
    # 3.3.3.4, con 1.15 en el primer apoyo interior: tableros con bordes continuos y discontinuos)
    # y la sección crítica a d del paño (6.7.4.3.2; 9.4.8.2 para cimentaciones). Interior y aislado
    # no tienen esa mezcla de bordes: 1.0, como LOSA MACIZA C176 y LosaPerimetral.cs. VcR (C166) ya
    # es la ec. 5.5.3.2.1.a de la NTC 2023 (5.5.3.8.1: losas sin refuerzo por cortante).
    h.cambiar_formula(
        'C165',
        '(((((((L_corto-(bct/100))/2)-(d_ic/100))*(0.95-(0.5*mrel)))*wu)*IF((tablero="Interior"),1,1.15))/1000)',
        '((((((L_corto-(bct/100))/2)-(d_ic/100))*wu)*IF(OR((tablero="Interior"),(tablero="Aislado")),1,1.15))/1000)')
    h.cambiar_texto('B165', 'Cortante, Vu = (a1/2 − d)(0.95 − 0.5m)·qu·1.15 =', 'Cortante a d del paño, Vu = (a1/2 − d)·qu (×1.15) =')
    h.cambiar_texto('E165', 'Expresión de las NTC-Concreto 2004/2017 para losas en dos direcciones',
                    '6.7.4.3.2 y tabla 3.3.3.4 en la franja corta (área a 45°); ×1.15 con bordes continuos y discontinuos')
    return ['CALCULO']


# =========================================================================== principal

def main(argv):
    if len(argv) != 4 or argv[1] not in ('maciza', 'cimentacion'):
        print(__doc__)
        return 2
    cual, origen, destino = argv[1], argv[2], argv[3]
    libro = Libro(origen)
    try:
        hojas = corregir_maciza(libro) if cual == 'maciza' else corregir_cimentacion(libro)
    except LibroInesperado as e:
        print('NO SE CORRIGIÓ: el libro no es la versión que espera este script.\n  ' + str(e), file=sys.stderr)
        return 1
    libro.guardar(destino)
    print('Listo: %s (%s) · hojas corregidas: %s' % (destino, cual, ', '.join(hojas)))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
