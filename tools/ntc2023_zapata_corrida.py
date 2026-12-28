#!/usr/bin/env python3
"""
Corrige «ZAPATA_CORRIDA_NTC2023.xlsm» para que todo lo que calcula siga la NTC-Cimentaciones (la del
repositorio), la NTC-Concreto 2023 y la NTC-Sismo 2023. Trabaja sobre el XML del libro (sin Excel ni
librerías): solo cambia celdas de las hojas ZAPATA CENTRAL, ZAPATA LINDERO, PRESIONES y MOMENTO DE
VOLTEO; ninguna celda se mueve y cada una conserva su estilo. LAS MACROS NO SE TOCAN: xl/vbaProject.bin
se copia byte por byte (se comprueba al final). El libro ya pedía recalcular al abrir (fullCalcOnLoad)
y no trae calcChain. Los resultados guardados se ponen al día después con tools/recalcular-libro.

Antes de reemplazar algo comprueba que la celda tiene exactamente la fórmula o el texto que se
espera; si no (otra versión del libro), se detiene con un mensaje claro.

Celdas nuevas: la revisión del anclaje del refuerzo transversal (NTC-Concreto 2023, 9.4.3 d), en el
renglón vacío que cierra la sección 7 de cada zapata (ZAPATA CENTRAL B101:E101, ZAPATA LINDERO
B104:E104), con los estilos de la última revisión de esa sección; entra en el conteo de C7 y C8.

Uso: python3 tools/ntc2023_zapata_corrida.py ORIGEN.xlsm DESTINO.xlsm
     (ORIGEN puede ser «HEAD»: el libro como está en git.)
"""
import html
import io
import os
import re
import subprocess
import sys
import zipfile

RUTA_GIT = 'client/src/CadLink.App/Plantillas/Hojas/ZAPATA_CORRIDA_NTC2023.xlsm'
VOLTEO, PRESIONES, CENTRAL, LINDERO = ('xl/worksheets/sheet2.xml', 'xl/worksheets/sheet3.xml',
                                       'xl/worksheets/sheet4.xml', 'xl/worksheets/sheet5.xml')
TABLA = "'TABLAS NTC'!$C$56:$E$61"


class LibroDistinto(Exception):
    pass


def _avisar(tipo, valor, rastro):
    """Si el libro no es el esperado, un mensaje claro en lugar del rastro de Python (sale con código 1)."""
    if issubclass(tipo, LibroDistinto):
        print('NO SE APLICÓ NINGÚN CAMBIO: ' + str(valor), file=sys.stderr)
    else:
        sys.__excepthook__(tipo, valor, rastro)


sys.excepthook = _avisar


def abrir(origen):
    if origen == 'HEAD':
        repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        datos = subprocess.run(['git', '-C', repo, 'show', 'HEAD:' + RUTA_GIT], capture_output=True, check=True).stdout
        return zipfile.ZipFile(io.BytesIO(datos))
    return zipfile.ZipFile(origen)


zin = abrir(sys.argv[1])
DESTINO = sys.argv[2]
orden = [i.filename for i in zin.infolist()]
partes = {n: zin.read(n) for n in orden}
compresion = {i.filename: i.compress_type for i in zin.infolist()}
vba_original = partes['xl/vbaProject.bin']
hojas = {n: partes[n].decode('utf-8') for n in (VOLTEO, PRESIONES, CENTRAL, LINDERO)}


def esc(s):
    return html.escape(s, quote=False)


def buscar(parte, ref):
    m = re.search(r'<c r="%s"(?= )([^>]*?)(/>|>(.*?)</c>)' % ref, hojas[parte], re.S)
    if not m:
        raise LibroDistinto(f'{parte}: no existe la celda {ref}')
    return m


def formula_de(m):
    f = re.search(r'<f>(.*?)</f>', m.group(3) or '', re.S)
    return html.unescape(f.group(1)) if f else None


def texto_de(m):
    interior = m.group(3) or ''
    if 't="inlineStr"' in m.group(1):
        return html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', interior)))
    v = re.search(r'<v>(.*?)</v>', interior)
    return html.unescape(v.group(1)) if v else ''


def estilo_de(m):
    s = re.search(r' s="(\d+)"', m.group(1))
    return s.group(1) if s else '0'


def reemplazar(parte, m, nueva):
    x = hojas[parte]
    hojas[parte] = x[:m.start()] + nueva + x[m.end():]


def formula(parte, ref, antes, despues):
    """Cambia la fórmula (comprobando la que tiene); conserva estilo, tipo y el valor guardado."""
    m = buscar(parte, ref)
    actual = formula_de(m)
    if actual != antes:
        raise LibroDistinto(f'{parte}!{ref}: se esperaba la fórmula\n  {antes}\ny tiene\n  {actual}')
    tipo = ' t="str"' if 't="str"' in m.group(1) else ''
    v = re.search(r'<v>(.*?)</v>', m.group(3) or '', re.S)
    valor = '<v>%s</v>' % v.group(1) if v else ''
    reemplazar(parte, m, '<c r="%s" s="%s"%s><f>%s</f>%s</c>' % (ref, estilo_de(m), tipo, esc(despues), valor))


def texto(parte, ref, antes, despues):
    """Cambia un texto en línea (comprobando el que tiene), con el mismo estilo."""
    m = buscar(parte, ref)
    if formula_de(m) is not None or texto_de(m) != antes:
        raise LibroDistinto(f'{parte}!{ref}: se esperaba el texto «{antes}» y tiene «{texto_de(m)}»')
    reemplazar(parte, m, '<c r="%s" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, estilo_de(m), esc(despues)))


# ---------------------------------------------------------------------------- expresiones
def beta1(p):
    # NTC-Concreto 2023, ec. 3.6.1: «β1 = 0.85 si f'c ≤ 300 kg/cm²; β1 = 1.05 − f'c/1 400 ≥ 0.65 si f'c > 300».
    return 'IF((%s_fpc<=300),0.85,MAX(0.65,(1.05-(%s_fpc/1400))))' % (p, p)


def epsilon_t(p, con_beta1):
    b = beta1(p) if con_beta1 else '0.85'
    return ('(((%s_fy/2000000)+0.003)/((0.003*(%s_d-(((%s_As*%s_fy)/((0.85*%s_fpc)*100))/%s)))/(((%s_As*%s_fy)/((0.85*%s_fpc)*100))/%s)))'
            % (p, p, p, p, p, b, p, p, p, b))


def carga_vertical(p, con_relleno_unitario):
    if not con_relleno_unitario:
        return '(%s_Pu+(%s_fcm*%s_Wz))' % (p, p, p)
    # ΣQFc = Pu + Fc·(peso de la zapata) + 1.0·(peso del relleno): el mismo peso de C38/C40 (2.4·B·h y
    # γr·(Df − h)·(B − c)), pero el suelo con factor unitario.
    return ('((%s_Pu+(%s_fcm*(((2.4*%s_B)*%s_h)/100)))+((%s_gr*MAX(0,(%s_Df-(%s_h/100))))*(%s_B-%s_c)))'
            % (p, p, p, p, p, p, p, p, p))


def ldh(p):
    # NTC-Concreto 2023, 14.4.3.1: Ldh, «la mayor de a) a c)»: a) 0.075·fy·ψe·ψr·ψc/(λ√f'c)·db (kg y cm),
    # b) 8db, c) 150 mm. Tabla 14.4.3.2: ψr = 0.7 en barras del no. 11 y menores con recubrimiento lateral
    # ≥ 65 mm (y 50 mm en la extensión de un doblez a 90°): aquí el recubrimiento libre de la zapata;
    # ψe = ψc = λ = 1. √f'c con el tope de 14.4.1.4 (f'c ≤ 700, como el motor).
    db = "VLOOKUP(%s_nb,%s,2,FALSE)" % (p, TABLA)
    return ('MAX((((0.075*%s_fy)*IF(AND((%s_nb<=11),(%s_rec>=6.5)),0.7,1))*%s)/SQRT(MIN(%s_fpc,700)),(8*%s),15)'
            % (p, p, p, db, p, db))


# ---------------------------------------------------------------------------- las dos zapatas
for parte, p, f in ((CENTRAL, 'zc', {'P': 51, 'et': 100, 'dist': 77, 'nueva': 101}),
                    (LINDERO, 'zl', {'P': 54, 'et': 103, 'dist': 80, 'nueva': 104})):
    # 1) Peso del relleno con factor de carga unitario. NTC-Cimentaciones 3.3.1: «Los factores de carga, FC,
    #    que deberán aplicarse a las acciones para el diseño de cimentaciones serán los indicados en la
    #    sección 3.4 de la NTC-Acciones. [...] La acción del peso propio del suelo y de la subpresión se
    #    considerará con un factor de carga unitario.» El peso propio de la zapata (concreto) es una acción
    #    permanente (3.2.1.1.1) y conserva Fc. El libro multiplicaba también el relleno por Fc = 1.3. Es lo
    #    que hace el motor (ZapataCorrida.cs: total = P + fc·(wz + wp) + wr).
    texto(parte, 'B%d' % f['P'], 'Carga vertical, P =', 'Carga vertical, ΣQFc = Pu + Fc·zapata + relleno =')
    formula(parte, 'C%d' % f['P'], carga_vertical(p, False), carga_vertical(p, True))
    texto(parte, 'E%d' % f['P'], '', 'NTC-Cim. 3.3.1: el suelo con factor de carga 1')

    # 2) Sección controlada por tensión (6.6.3.3.1, tabla 3.8.2.2) con el β1 de la ec. 3.6.1 (el libro usaba
    #    0.85 para cualquier f'c; vale hasta 300 kg/cm²).
    formula(parte, 'C%d' % f['et'], epsilon_t(p, False), epsilon_t(p, True))
    texto(parte, 'E%d' % f['et'], 'Tabla 3.8.2.2', 'Tabla 3.8.2.2; β1 de 3.6.1')

    # 3) La reacción para el diseño del concreto. NTC-Concreto 2023, 9.3.2.4: con cargas excéntricas «se
    #    adoptará la aproximación simplificada de área efectiva equivalente [...] con una reacción uniforme
    #    incrementada»; el comentario de 9.3.2.5 acepta la distribución lineal «en zapatas o losas con
    #    carga excéntrica desplantadas en terreno firme o roca de la zona geotécnica I». El dato (LINEAL)
    #    no cambia: el rótulo dice cuándo vale cada una.
    texto(parte, 'E%d' % f['dist'], 'LINEAL: módulo de sección · UNIFORME: área efectiva (NTC-Concreto 9.3.2.4)',
          'UNIFORME: área efectiva, la de 9.3.2.4 · LINEAL: módulo de sección (com. 9.3.2.5: terreno firme)')

    # 4) Revisión nueva: anclaje. NTC-Concreto 2023, 9.4.3: «El diseño estructural de zapatas [...] deberá
    #    incluir al menos, las revisiones a) a d): [...] d) Anclaje»; 9.2.5.4: las secciones críticas para
    #    la longitud de desarrollo «son las mismas que las secciones críticas por flexión de la tabla
    #    9.4.7.4». Las varillas transversales del libro llevan doblez a 90° en los dos extremos (despiece,
    #    C122/C125): se revisa Ldh contra lo que hay de la sección crítica al extremo, lv − rec.
    n = f['nueva']
    x = hojas[parte]
    if re.search(r'<row r="%d"[ >]' % n, x) or not re.search(r'<row r="%d"[ >]' % (n + 1), x):
        raise LibroDistinto(f'{parte}: el renglón {n} debía estar vacío y el {n + 1} existir')
    ultima = buscar(parte, 'B%d' % f['et']), buscar(parte, 'C%d' % f['et']), buscar(parte, 'D%d' % f['et']), buscar(parte, 'E%d' % f['et'])
    sB, sC, sD, sE = (estilo_de(m) for m in ultima)
    fila = ('<row r="%d" ht="16.5" customHeight="1">'
            '<c r="B%d" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>'
            '<c r="C%d" s="%s"><f>%s</f></c>'
            '<c r="D%d" s="%s" t="str"><f>%s</f></c>'
            '<c r="E%d" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c></row>') % (
        n, n, sB, esc('Revisión: Anclaje con gancho, Ldh ≤ volado − rec'),
        n, sC, esc('(%s/((%s_lv*100)-%s_rec))' % (ldh(p), p, p)),
        n, sD, esc('IF((C%d<=1),"CUMPLE","NO CUMPLE")' % n),
        n, sE, esc('9.4.3 d), 9.2.5.4 y 14.4.3.1 (doblez a 90°)'))
    i = re.search(r'<row r="%d"[ >]' % (n + 1), x).start()
    x = x[:i] + fila + x[i:]
    # El formato condicional de la revisión de arriba (rojo si D/C > 1) cubre también la nueva.
    cf = '<conditionalFormatting sqref="C%d">' % f['et']
    if x.count(cf) != 1:
        raise LibroDistinto(f'{parte}: no se encontró el formato condicional de C{f["et"]}')
    hojas[parte] = x.replace(cf, '<conditionalFormatting sqref="C%d:C%d">' % (f['et'], n), 1)
    texto(parte, 'E8', 'De 12 revisiones', 'De 13 revisiones')

# ---------------------------------------------------------------------------- PRESIONES
# 5) La misma regla para toda la cimentación (NTC-Cimentaciones 3.3.1): el relleno con factor de carga 1;
#    el peso de las zapatas, con el de la combinación. C23 sigue siendo el peso total, sin factores.
for ref, fc in (('33', 'fac_g'), ('46', 'fac_s'), ('59', 'fac_s')):
    texto(PRESIONES, 'B' + ref, 'Carga vertical, P =', 'Carga vertical, P = Fc·(ΣP + zapatas) + relleno =')
    formula(PRESIONES, 'C' + ref, '(%s*(Ps_t+Wcim))' % fc, '((%s*(Ps_t+((A_t*2.4)*hz)))+((A_t*1.6)*MAX(0,(Dfz-hz))))' % fc)
    texto(PRESIONES, 'E' + ref, '', 'NTC-Cim. 3.3.1: el suelo con factor de carga 1')

# ---------------------------------------------------------------------------- MOMENTO DE VOLTEO
# 6) NTC-Sismo 2023, 6.3: Fi = c·ΣWi/(Q′R·ΣWihi)·Wihi, donde «el valor de Q' debe evaluarse con la
#    ecuación 3.2.1 para el caso en que T este comprendido en el intervalo que va de Ta a Tb»: el dato es
#    Q′, no el factor de comportamiento Q (Q′ = 1 + (Q − 1)√(β/k)).
texto(VOLTEO, 'E5', 'Factor de comportamiento en X', 'Q′ de la ec. 3.2.1 con Ta < T ≤ Tb (6.3); no es Q')
texto(VOLTEO, 'E6', 'Factor de comportamiento en Y', 'Q′ de la ec. 3.2.1 con Ta < T ≤ Tb (6.3); no es Q')
# 7) La reducción del momento de volteo con J = 0.8 + 0.2z no está en la NTC-Sismo 2023 (era de
#    ediciones anteriores). El dato se queda (por omisión NO, que es lo que pide la 2023) y el rótulo lo dice.
texto(VOLTEO, 'J7', 'J = 0.8 + 0.2z (NTC-Sismo); NO es conservador', 'La NTC-Sismo 2023 no trae J = 0.8 + 0.2z: use NO')

# ---------------------------------------------------------------------------- libro
for n, x in hojas.items():
    partes[n] = x.encode('utf-8')
wb = partes['xl/workbook.xml'].decode('utf-8')
if 'fullCalcOnLoad="1"' not in wb or 'xl/calcChain.xml' in partes:
    raise LibroDistinto('se esperaba un libro con fullCalcOnLoad="1" y sin calcChain')
if partes['xl/vbaProject.bin'] != vba_original:
    raise LibroDistinto('las macros cambiaron')

temporal = DESTINO + '.tmp'
with zipfile.ZipFile(temporal, 'w') as z:
    for n in orden:
        z.writestr(n, partes[n], compress_type=compresion[n])
with zipfile.ZipFile(temporal) as z:
    if z.read('xl/vbaProject.bin') != vba_original:
        raise LibroDistinto('las macros cambiaron al escribir')
os.replace(temporal, DESTINO)
print('escrito', DESTINO)
