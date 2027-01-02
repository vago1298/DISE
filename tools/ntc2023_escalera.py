#!/usr/bin/env python3
"""
Corrige «LOSA DE ESCALERA NTC2023.xlsx» para que todo lo que calcula siga la NTC-Concreto 2023.
Trabaja sobre el XML del libro (sin Excel ni librerías): solo cambia celdas de las hojas ESCALERA
RAMPA (sheet1.xml) y ESCALERA DENTADA (sheet2.xml), ninguna se mueve, cada una conserva su estilo
y los rótulos que cambian quedan como texto en línea (sus textos compartidos los usan otras
celdas). Quita xl/calcChain.xml y pide a Excel recalcular todo al abrir. Los resultados guardados
se ponen al día después con tools/recalcular-libro (el motor de CadLink).

Antes de reemplazar algo comprueba que la celda tiene exactamente la fórmula o el texto que se
espera; si no (otra versión del libro), se detiene con un mensaje claro.

Uso: python3 tools/ntc2023_escalera.py ORIGEN.xlsx DESTINO.xlsx
     (ORIGEN puede ser «HEAD»: el libro como está en git.)
"""
import html
import io
import os
import re
import subprocess
import sys
import zipfile

RUTA_GIT = 'client/src/CadLink.App/Plantillas/Hojas/LOSA DE ESCALERA NTC2023.xlsx'
RAMPA, DENTADA = 'xl/worksheets/sheet1.xml', 'xl/worksheets/sheet2.xml'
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


# ---------------------------------------------------------------------------- lectura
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
ss = partes['xl/sharedStrings.xml'].decode('utf-8')
comunes = [html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si, re.S))) for si in re.findall(r'<si>(.*?)</si>', ss, re.S)]
hojas = {n: partes[n].decode('utf-8') for n in (RAMPA, DENTADA)}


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
    attrs, interior = m.group(1), m.group(3) or ''
    if 't="s"' in attrs:
        return comunes[int(re.search(r'<v>(\d+)</v>', interior).group(1))]
    if 't="inlineStr"' in attrs:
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
    """Cambia la fórmula de la celda (comprobando la que tiene); conserva estilo, tipo y el valor guardado."""
    m = buscar(parte, ref)
    actual = formula_de(m)
    if actual != antes:
        raise LibroDistinto(f'{parte}!{ref}: se esperaba la fórmula\n  {antes}\ny tiene\n  {actual}')
    tipo = ' t="str"' if 't="str"' in m.group(1) else ''
    v = re.search(r'<v>(.*?)</v>', m.group(3) or '', re.S)
    valor = '<v>%s</v>' % v.group(1) if v else ''
    reemplazar(parte, m, '<c r="%s" s="%s"%s><f>%s</f>%s</c>' % (ref, estilo_de(m), tipo, esc(despues), valor))


def texto(parte, ref, antes, despues):
    """Cambia un rótulo (comprobando el que tiene) a texto en línea, con el mismo estilo."""
    m = buscar(parte, ref)
    if formula_de(m) is not None or texto_de(m) != antes:
        raise LibroDistinto(f'{parte}!{ref}: se esperaba el texto «{antes}» y tiene «{texto_de(m)}»')
    reemplazar(parte, m, '<c r="%s" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, estilo_de(m), esc(despues)))


def dato_numero_a_texto(parte, ref, antes, despues, estilo_antes, estilo_texto):
    """
    Un dato numérico que pasa a ser una lista de texto. Es la única celda que cambia de estilo: del de
    dato con formato «0 "kg/m²"» al de dato de texto de la misma hoja (el de C30: mismo relleno, letra,
    borde y alineación; formato «@»). Con el formato numérico, la app de CadLink pondría «kg/m²» como
    unidad junto a la lista (AppDeHoja.UnidadDeFormato).
    """
    m = buscar(parte, ref)
    v = re.search(r'<v>(.*?)</v>', m.group(3) or '')
    if formula_de(m) is not None or 't=' in m.group(1) or not v or float(v.group(1)) != antes or estilo_de(m) != estilo_antes:
        raise LibroDistinto(f'{parte}!{ref}: se esperaba el dato {antes} con el estilo {estilo_antes}')
    if estilo_de(buscar(parte, 'C30')) != estilo_texto:
        raise LibroDistinto(f'{parte}!C30: se esperaba el estilo de dato de texto {estilo_texto}')
    reemplazar(parte, m, '<c r="%s" s="%s" t="inlineStr"><is><t xml:space="preserve">%s</t></is></c>' % (ref, estilo_texto, esc(despues)))


def validacion_de_lista(parte, sqref, opciones):
    x = hojas[parte]
    m = re.search(r'<dataValidations count="(\d+)">', x)
    if not m or 'sqref="%s"' % sqref in x:
        raise LibroDistinto(f'{parte}: no se esperaba una validación en {sqref}')
    nueva = ('<dataValidation type="list" allowBlank="1" showInputMessage="1" showErrorMessage="1" sqref="%s">'
             '<formula1>"%s"</formula1></dataValidation>') % (sqref, esc(opciones))
    x = x.replace(m.group(0), '<dataValidations count="%d">' % (int(m.group(1)) + 1), 1)
    hojas[parte] = x.replace('</dataValidations>', nueva + '</dataValidations>', 1)


# ---------------------------------------------------------------------------- expresiones comunes
def vlookup_db(p, nb):
    return "VLOOKUP(%s_%s,%s,2,FALSE)" % (p, nb, TABLA)


def beta1(p):
    # NTC-Concreto 2023, ec. 3.6.1: «β1 = 0.85 si f'c ≤ 300 kg/cm²; β1 = 1.05 − f'c/1 400 ≥ 0.65 si f'c > 300».
    return 'IF((%s_fpc<=300),0.85,MAX(0.65,(1.05-(%s_fpc/1400))))' % (p, p)


def epsilon_t(p, d, As, con_beta1):
    b = beta1(p) if con_beta1 else '0.85'
    return ('(((%s_fy/2000000)+0.003)/((0.003*(%s_%s-(((%s_%s*%s_fy)/((0.85*%s_fpc)*100))/%s)))/(((%s_%s*%s_fy)/((0.85*%s_fpc)*100))/%s)))'
            % (p, p, d, p, As, p, p, b, p, As, p, p, b))


def vcr(p, rho_as):
    return ('((((((1.5*MIN(1,SQRT((2/(1+(0.04*%s_di))))))*((%s/(100*%s_di))^0.333333333333333))*SQRT(%s_fpc))*100)*%s_di)/1000)'
            % (p, rho_as, p, p, p))


def ld_tension(p):
    # NTC-Concreto 2023, tabla 14.4.2.4 (kg y cm): Ld = fy·ψp·ψe·ψg/(k·λ·√f'c)·db, con k = 6.6 para barras
    # del no. 6 y menores y 5.3 del no. 7 al 11 cuando la «separación libre entre barras ... [es] al menos
    # 2db y [el] recubrimiento libre al menos db»; 4.4 y 3.5 en «otros casos». 14.4.2.1: «la mayor de a)
    # ... b) 300 mm». ψg (tabla 14.4.2.6): 1.0 en Grado 42 y 52, 1.15 en Grado 56, 1.3 en mayores;
    # ψp = ψe = λ = 1 (barras inferiores de una losa delgada, sin epóxico, concreto de peso normal).
    # √f'c ≤ 8.3 MPa (14.4.1.4), que el motor interpreta como f'c ≤ 700 kg/cm² (docs/diseno-ntc.md).
    db = vlookup_db(p, 'nbi')
    return ('MAX(((%s_fy*IF((%s_fy<=5200),1,IF((%s_fy<=5600),1.15,1.3)))*%s)/(IF(AND(((%s_si-%s)>=(2*%s)),(%s_rec>=%s)),'
            'IF((%s_nbi<=6),6.6,5.3),IF((%s_nbi<=6),4.4,3.5))*SQRT(MIN(%s_fpc,700))),30)'
            % (p, p, p, db, p, db, db, p, db, p, p, p))


# ---------------------------------------------------------------------------- las dos hojas
for parte, p in ((RAMPA, 'ra'), (DENTADA, 'de')):
    rampa = parte == RAMPA
    # Renglones de cada hoja (la dentada va un renglón arriba desde el 31).
    r = (lambda n: n) if rampa else (lambda n: n - 1)

    # 1) Revisión de f'c y del recubrimiento. NTC-Concreto 2023, 4.13.2.2: «El recubrimiento libre de toda
    #    barra de refuerzo no será menor que su diámetro, ni menor que ... b) En losas, 15 mm». El libro no
    #    revisaba el recubrimiento; se suma a la revisión de f'c (como la de la zapata corrida, C118) para no
    #    mover renglones. Por exposición (4.13.3.2: 0.75 × tabla 4.13.3.1) lo escoge el usuario en el dato.
    texto(parte, 'B%d' % r(39), "Revisión: f'c ≥ 250 kg/cm²", "Revisión: f'c ≥ 250 y recubrimiento ≥ db y 15 mm")
    formula(parte, 'C%d' % r(39), '(250/%s_fpc)' % p,
            'MAX((250/%s_fpc),(MAX(1.5,%s,%s)/%s_rec))' % (p, vlookup_db(p, 'nbi'), vlookup_db(p, 'nbs'), p))
    texto(parte, 'E%d' % r(39), 'Tabla 2.2.6.3', 'Tabla 2.2.6.3; 4.13.2.2 b) en losas')

    # 2) Momentos. La NTC-Concreto 2023 no trae coeficientes de momento para escaleras (3.3.3 es para vigas
    #    y losas continuas de al menos dos claros): el momento sale del análisis con los apoyos reales, como
    #    en el motor (EscaleraDeUnTramo.cs). El libro tiene una sola «Condición de apoyo» y en «UN EXTREMO
    #    EMPOTRADO» no dice cuál: no tiene con qué hacer ese análisis. Se dejan sus coeficientes rotulados
    #    como criterio del proyectista y, en la rampa, se quita el ×0.99 de Mu− (no tiene base en la norma).
    fila_mp, fila_mn, fila_vu = (72, 73, 74) if rampa else (71, 72, 73)
    texto(parte, 'E%d' % fila_mp, 'Simple: M0 · un extremo: wL²/14.2 · dos extremos: wL²/24',
          'Criterio del proyectista: simple M0 · un extremo wL²/14.2 · dos wL²/24')
    texto(parte, 'B%d' % fila_mn, 'Momento negativo, Mu− =', 'Momento negativo, Mu− (criterio del proyectista) =')
    mn = 'IF((%s_apoyo="SIMPLE"),(%s_M0/3),((%s_wmx*(%s_L^2))/IF((%s_apoyo="UN EXTREMO EMPOTRADO"),8,12)))' % (p, p, p, p, p)
    if rampa:
        formula(parte, 'C73', mn + '*0.99', mn)
    texto(parte, 'E%d' % fila_mn, 'Simple: M0/3 (refuerzo constructivo, ≈ wL²/24) · un extremo: wL²/8 · dos: wL²/12',
          'No es de la NTC 2023 (no trae coeficientes): simple M0/3 · un extremo wL²/8 · dos wL²/12')
    texto(parte, 'E%d' % fila_vu, 'Reacción mayor − w·d', 'Reacción mayor − w·d; empotrada 0.625 o 0.5·wL (mismo criterio)')

    # 3) Sección controlada por tensión (6.6.3.3.1, tabla 3.8.2.2) con el β1 de la ec. 3.6.1: el libro
    #    usaba 0.85 para cualquier f'c (vale hasta 300 kg/cm²).
    for fila, d, As in ((86, 'di', 'Asi'), (98, 'ds', 'Ass')) if rampa else ((85, 'di', 'Asi'), (97, 'ds', 'Ass')):
        formula(parte, 'C%d' % fila, epsilon_t(p, d, As, False), epsilon_t(p, d, As, True))
        texto(parte, 'E%d' % fila, '6.6.3.3.1; tabla 3.8.2.2', '6.6.3.3.1; tabla 3.8.2.2; β1 de 3.6.1')

    # 4) Cortante sin estribos, ec. 5.5.3.2.1.a: p es la cuantía del refuerzo longitudinal EN TENSIÓN. En un
    #    apoyo empotrado el lecho en tensión es el superior (los bastones); el libro usaba siempre el inferior.
    #    Como el motor, se toma el menor de los dos cuando hay empotramiento.
    fila = 111 if rampa else 110
    formula(parte, 'C%d' % fila, vcr(p, '%s_Asi' % p), vcr(p, 'IF((%s_apoyo="SIMPLE"),%s_Asi,MIN(%s_Asi,%s_Ass))' % (p, p, p, p)))
    texto(parte, 'E%d' % fila, 'Ec. 5.5.3.2.1 a (sin refuerzo transversal)', 'Ec. 5.5.3.2.1 a; p del lecho en tensión (superior si empotrada)')

    # 5) Ec y módulo de rotura de la tabla 2.2.1: el libro solo traía los del concreto Clase 1A
    #    (250 ≤ f'c < 400). Clase 1B (400 ≤ f'c ≤ 700): Ec = 8 500√f'c + 110 000 (calizo) o + 50 000
    #    (basáltico); f̄f = 2.70√f'c o 2.54√f'c. 2.2.7.3: ff = 0.7·f̄f en Clase 1.
    fila_ec = 118 if rampa else 117
    formula(parte, 'C%d' % fila_ec, '(IF((%s_agr="CALIZO"),14000,11000)*SQRT(%s_fpc))' % (p, p),
            'IF((%s_fpc>=400),((8500*SQRT(%s_fpc))+IF((%s_agr="CALIZO"),110000,50000)),(IF((%s_agr="CALIZO"),14000,11000)*SQRT(%s_fpc)))' % (p, p, p, p, p))
    texto(parte, 'E%d' % fila_ec, 'Tabla 2.2.1, concreto Clase 1', "Tabla 2.2.1: Clase 1A; 1B con f'c ≥ 400")
    texto(parte, 'B%d' % (fila_ec + 1), "Módulo de rotura nominal, ff' = 0.7·2√f'c =", "Módulo de rotura nominal, ff = 0.7·2√f'c (Clase 1A) =")
    texto(parte, 'E%d' % (fila_ec + 1), '2.2.7.3 y tabla 2.2.1', "2.2.7.3 y tabla 2.2.1 (1B: 2.70 o 2.54√f'c)")
    formula(parte, 'C%d' % (fila_ec + 1), '(1.4*SQRT(%s_fpc))' % p,
            '((0.7*IF((%s_fpc>=400),IF((%s_agr="CALIZO"),2.7,2.54),2))*SQRT(%s_fpc))' % (p, p, p))

    # 6) Longitud de desarrollo de las varillas que cruzan los quiebres: la de la tabla 14.4.2.4 en lugar de
    #    la «simplificada» máx(40db, 30 cm), que con f'c = 250 da 0.6 % menos que la norma.
    fila = 143 if rampa else 142
    texto(parte, 'B%d' % fila, 'Longitud de desarrollo (simplificada) = máx(40·db ; 30 cm) =',
          "Longitud de desarrollo, Ld = máx(fy·ψg·db/(k·√f'c) ; 30 cm) =")
    formula(parte, 'C%d' % fila, 'MAX((40*%s),30)' % vlookup_db(p, 'nbi'), ld_tension(p))
    texto(parte, 'E%d' % fila, 'Verificar con el capítulo 14',
          'Tabla 14.4.2.4 y 14.4.2.1: k = 6.6 (#6 o menor) o 5.3; 4.4 o 3.5 si s libre < 2db o rec < db')

# ---------------------------------------------------------------------------- solo la rampa
# 7) Peso de los escalones. Un escalón macizo de contrahuella P tiene, por m² en planta, un espesor medio
#    P/2: pesa γ·P/2 (así lo suma el motor, EscaleraDeUnTramo.PesoDeLaRampa = γ(t/cos θ + cp/2); los γ de
#    los materiales son de la NTC-Criterios, que no está en el repositorio). El libro lo tomaba como un dato fijo de
#    150 kg/m²; con la contrahuella del libro (18 cm) y concreto (γ = 2.4 t/m³, el mismo de la losa en C55)
#    son 2.4·0.18/2 = 0.216 t/m². El dato C31 pasa a ser el material (lista, como C30) y C56 la fórmula;
#    C31 toma el estilo de dato de texto de la hoja (el de C30), que solo difiere en el formato «@».
texto(RAMPA, 'B31', 'Peso de los escalones por m² en planta =', 'Material de los escalones =')
dato_numero_a_texto(RAMPA, 'C31', 150, 'CONCRETO', '22', '21')
validacion_de_lista(RAMPA, 'C31', 'CONCRETO,CONCRETO SIMPLE,TABIQUE')
texto(RAMPA, 'E31', 'Aprox. γ·P/2: tabique 1 500·P/2 · concreto simple 2 200·P/2 (P en m)',
      'γe: concreto 2.4 (como la losa) · concreto simple 2.2 · tabique 1.5 t/m³')
texto(RAMPA, 'B56', 'Peso de escalones =', 'Peso de escalones = γe·P/2 =')
formula(RAMPA, 'C56', '(ra_pe/1000)', 'IF((ra_pe="TABIQUE"),1.5,IF((ra_pe="CONCRETO SIMPLE"),2.2,2.4))*((ra_P/100)/2)')
texto(RAMPA, 'E56', 'Dato en kg/m²', 'Escalón macizo: espesor medio P/2 en planta')


# 8) Flecha de la rampa. NTC-Concreto 2023, 13.4.3.1: las deflexiones inmediatas «se calcularán con los
#    métodos o fórmulas usuales para determinar deflexiones elásticas». La losa inclinada se flexiona a lo
#    largo de su eje: en la rampa ds = dx/cos α, y la flecha vertical por trabajo virtual (la del motor,
#    EscaleraDeUnTramo.Deflexiones) es ∫M·m·ds/(Ec·Ie). El libro usaba K·M·L²/(Ec·Ie), que supone toda la
#    losa horizontal (con los datos del ejemplo y apoyos simples, 8 % menos que el motor). Se multiplica K por
#        F = 1 + (1/cos α − 1)·φ,   φ = parte de ∫M·m dx que cae en la rampa,
#    con M parabólico (carga uniforme, viga simplemente apoyada) y m el de una carga unitaria al centro:
#    ∫₀^ξ M·m = (8/5)·ξ³·(4 − 3ξ) para ξ = x/L ≤ 1/2 (normalizada a 1 en todo el claro) y simétrica arriba.
#    Con apoyos simples coincide con el motor (1.135 contra 1.136 en el ejemplo); con empotramientos da
#    más flexibilidad que el análisis completo (del lado seguro). La flecha que resulta es la vertical, y
#    13.4.1.1 («5 mm más el claro dividido entre 240») se revisa con el claro en planta, como el motor.
def phi(xi):
    return '(IF((%s<=0.5),((1.6*(%s^3))*(4-(3*%s))),(1-((1.6*((1-%s)^3))*(1+(3*%s))))))' % (xi, xi, xi, xi, xi)


k_antes = 'IF((ra_apoyo="SIMPLE"),0.104166666666667,IF((ra_apoyo="UN EXTREMO EMPOTRADO"),0.0769,0.0625))'
texto(RAMPA, 'B128', 'Coeficiente de deflexión, δ = K·M·L²/(Ec·Ie), K =',
      'Coeficiente de deflexión con la rampa, δ = K·F·M·L²/(Ec·Ie), K·F =')
formula(RAMPA, 'C128', k_antes,
        k_antes + '*(1+(((1/ra_cosa)-1)*(%s-%s)))' % (phi('((ra_Ldi+ra_Lr)/ra_L)'), phi('(ra_Ldi/ra_L)')))
texto(RAMPA, 'E128', 'Simple 5/48 · un extremo 0.0769 · dos extremos 1/16 (carga uniforme)',
      'K: simple 5/48 · uno 0.0769 · dos 1/16. F = 1 + (1/cos α − 1)·φ: ds = dx/cos α en la rampa')
texto(RAMPA, 'E134', '13.4.1.1: L/240 + 5 mm o L/480 + 3 mm (L horizontal)',
      '13.4.1.1 con el claro en planta L; δ es la flecha vertical')

# ---------------------------------------------------------------------------- libro
for n, x in hojas.items():
    partes[n] = x.encode('utf-8')

# Como en los ejemplos (corregir_cadenas_castillos.py): sin calcChain y con recálculo completo al abrir.
wb = partes['xl/workbook.xml'].decode('utf-8')
calc = re.search(r'<calcPr[^>]*/>', wb)
if not calc:
    raise LibroDistinto('xl/workbook.xml: no hay <calcPr/>')
nuevo = calc.group(0) if 'fullCalcOnLoad=' in calc.group(0) else calc.group(0)[:-2] + ' fullCalcOnLoad="1"/>'
partes['xl/workbook.xml'] = wb.replace(calc.group(0), nuevo, 1).encode('utf-8')
rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
partes['xl/_rels/workbook.xml.rels'] = re.sub(r'<Relationship [^>]*calcChain[^>]*/>', '', rels).encode('utf-8')
ct = partes['[Content_Types].xml'].decode('utf-8')
partes['[Content_Types].xml'] = re.sub(r'<Override PartName="/xl/calcChain\.xml"[^>]*/>', '', ct).encode('utf-8')
orden = [n for n in orden if n != 'xl/calcChain.xml']

temporal = DESTINO + '.tmp'
with zipfile.ZipFile(temporal, 'w') as z:
    for n in orden:
        z.writestr(n, partes[n], compress_type=compresion[n])
os.replace(temporal, DESTINO)
print('escrito', DESTINO)
