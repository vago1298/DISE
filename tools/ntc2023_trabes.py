#!/usr/bin/env python3
"""
Pone «TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm» (hoja TRABE) al día con la NTC-Concreto
2023. Trabaja sobre el XML del libro, sin Excel: solo cambia celdas de xl/worksheets/sheet1.xml
(la hoja TRABE), sin insertar, borrar ni mover renglones o columnas. Las macros
(xl/vbaProject.bin), los botones, los dibujos, los estilos y la hoja ETABS se copian byte por
byte. Antes de cambiar cada celda comprueba que trae lo que se espera; si no, se detiene y no
escribe nada (así no se aplica en silencio a otra versión del libro). Si una celda ya trae lo
nuevo, la deja como está y lo dice.

Este libro guarda sus resultados vacíos a propósito (pide recalcular al abrir): las fórmulas
nuevas también se escriben sin resultado y se deja fullCalcOnLoad="1".

Las citas son de la NTC-Concreto 2023 (texto en _tmp/normas/concreto.txt). Lo que se cambia:

  1. As mínimo (F55): era el de las NTC 2017, 0.7√f'c/fy·b·d. 6.3.5.1.2: «As,mín será el
     mayor de a) y b) [...] El valor de fy para calcular As,mín estará limitado a un máximo de
     560 MPa (5 600 kg/cm²)», a) 0.80√f'c/fy·bw·d, b) 14/fy·bw·d.
  2. As máximo (F57) y la revisión c/d (AD44, AD47, AD50): 6.3.3.3.1, «Las vigas no
     presforzadas [...] serán consideradas como controladas por tensión de acuerdo con la tabla
     3.8.2.2» (su comentario: «la sección debe ser controlada por tensión»); tabla 3.8.2.2:
     controlada por tensión si εt ≥ εty + 0.003; 3.8.2.4: «εty se calculará como fy/Es. En caso
     de barras corrugadas Grado 42, se acepta que εty = 0.002». Con 0.003 en el concreto:
     c/d ≤ 0.003/(0.006 + εty). Con Grado 42 da 0.375, lo que ya tenía el libro; ahora sale
     bien también con otro fy. (El 90 % del área balanceada de 6.3.5.2.1 queda por arriba:
     c/d = 0.53 con Grado 42.)
  3. Es (F14): era 2 040 000. 2.4.2.2.2: «Es, se supondrá igual a 2×10⁵ MPa (2×10⁶ kg/cm²)».
  4. Ld (X58, X67, X76): faltaba ψg. Tabla 14.4.2.4: Ld = fy·ψp·ψe·ψg/(6.6λ√f'c)·db (no. 6 y
     menores) o /(5.3λ√f'c) (no. 7 a 11); tabla 14.4.2.6: ψg = 1.0 en Grado 42 y 52, 1.15 en
     Grado 56, 1.3 en mayores. Con fy = 4 200 no cambia nada.
  5. ψr de los ganchos (X56): era 1.6, que la tabla 14.4.3.2 no tiene. Ahí ψr es el factor
     de recubrimiento: «0.7 [barras no. 11 y menores con recubrimiento lateral ≥ 65 mm y, a 90°,
     de la extensión ≥ 50 mm]; Otro 1.0». Queda 1.0 (el usuario pone 0.7 si cumple). Ldh de
     14.4.3.1: el mayor de 0.075·fy·ψe·ψr·ψc/(λ√f'c)·db, 8db y 150 mm (ψc = 1.0, «Otro»).
  6. VcR (X90): calculaba solo 0.5√f'c aunque su rótulo (T89) dice el mayor de las dos
     ecuaciones con el tope de 1.25√f'c. 5.5.3.1.1: «la fuerza cortante que resiste el concreto
     se calculará con cualquiera de las ecs. 5.5.3.1.1.a o 5.5.3.1.1.b», a) FR·0.5λ√f'c·bw·d,
     b) FR·2λ·p^(1/3)·√f'c·bw·d; 5.5.3.1.2.a: «no deberá tomarse mayor que FR 1.25λ√f'c bwd».
     Es lo que hace el motor de CadLink. Su nota (AD90) citaba 6.2.2.1.
  7. Separación libre mínima (L90, L92, L94): usaba 4/3 del agregado. 14.2.1: «no será menor
     que 25 mm, db, ni que 1.5tmag».
  8. Refuerzo de piel (F97, L97): pedía h > 60 cm. 6.3.7.2.3: «con h mayor que 900 mm, se
     deberá colocar refuerzo longitudinal superficial».
  9. Corridas inferiores (M70): comparaba con As(+) requerido y no pedía el #4. 6.3.7.3.10.2:
     «cuando menos la cuarta parte del refuerzo de tensión para momento positivo máximo» (el
     colocado, F91); 6.3.5.1.1: «Constará de al menos dos barras corridas del no. 4».
 10. Momento de agrietamiento (F115): usaba 2√f'c, el módulo de rotura MEDIO. 13.2.1: «Para
     calcular el momento de agrietamiento se usará el módulo de rotura, ff, prescrito en 2.2.7»;
     2.2.7.3: «Para diseñar, se usarán valores nominales [...] ff, iguales a [...] 0.7 f̄f [...]
     para concretos Clase 1»; tabla 2.2.1, Clase 1A: f̄f = 2√f'c. ff = 1.4√f'c (la lista de
     F10 llega a 400 kg/cm²: Clase 1A; en 400 el motor también usa 1A).
 11. Deflexiones (F145, F146) y su límite (F156, L156): usaban el claro entre ejes. 6.3.2.1:
     «Para vigas monolíticas con sus apoyos, se tomará el claro libre» (Ln, F34); 13.4.1.1:
     «5 mm más el claro dividido entre 240» o «3 mm más el claro entre 480».
 12. Rótulos que describen las fórmulas (B54, B56, B58, B60, B62, B114, B144, L21, AD56):
     dicen la fórmula y el inciso de la 2023. La regla de 4/3 de B58 a B62 es la de 6.3.5.1.3
     (ductilidad baja): «Si el As suministrado en cada sección es al menos un tercio mayor que
     el requerido en el análisis, no será necesario satisfacer 6.3.5.1.1 ni 6.3.5.1.2». En
     ductilidad alta no vale: 8.3.3.1 pide el As,mín de 6.3.5.1.2 en cada lecho de toda sección.

Uso: python3 tools/ntc2023_trabes.py ORIGEN.xlsm DESTINO.xlsm

Para aplicarlo al libro como está en git (DESTINO se escribe a un temporal y luego se renombra):
     L="client/src/CadLink.App/Plantillas/Hojas/TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm"
     git show HEAD:"$L" > /tmp/trabes-head.xlsm
     python3 tools/ntc2023_trabes.py /tmp/trabes-head.xlsm "$L"
"""
import html
import os
import re
import sys
import zipfile

HOJA = 'TRABE'

# ψg de la tabla 14.4.2.6 con el fy de la hoja (F12).
PSI_G = 'IF($F$12<=5200,1,IF($F$12<=5600,1.15,1.3))'
# c/d máximo de una sección controlada por tensión (tabla 3.8.2.2 y 3.8.2.4), con Es de F14.
CD_MAX = '0.003/(0.006+IF($F$12=4200,0.002,$F$12/$F$14))'


def ld(barra, psi_p):
    """Ld de la tabla 14.4.2.4 tal como la escribe la hoja, sin ψg (antes) y con ψg (después)."""
    db = 'VLOOKUP($%s,$AN$7:$AP$14,3,FALSE)' % barra
    antes = ('MAX(IF($%s<=6,$F$12*MIN(%s,1.7)/(6.6*SQRT($F$10))*%s,$F$12*MIN(%s,1.7)/(5.3*SQRT($F$10))*%s),30)'
             % (barra, psi_p, db, psi_p, db))
    despues = ('MAX(IF($%s<=6,$F$12*MIN(%s,1.7)*%s/(6.6*SQRT($F$10))*%s,$F$12*MIN(%s,1.7)*%s/(5.3*SQRT($F$10))*%s),30)'
               % (barra, psi_p, PSI_G, db, psi_p, PSI_G, db))
    return antes, despues


def separacion(f, barra_corrida, baston):
    """Separación libre mínima de 14.2.1 en las revisiones L90, L92 y L94."""
    base = ('IF($F$%d>=MAX(VLOOKUP($%s,$AN$7:$AP$14,3,FALSE),VLOOKUP($%s,$AN$7:$AP$14,3,FALSE),2.5,%s*$F$11/10),'
            '"<=OK","=>2 lechos o paquetes")')
    return base % (f, barra_corrida, baston, '4/3'), base % (f, barra_corrida, baston, '1.5')


def cd(celda):
    antes = 'IF($%s<=0.375,"<=OK (εt ≥ 0.005)","=>Sobrereforzada")' % celda
    despues = 'IF($%s<=%s,"<=OK (εt ≥ εty+0.003)","=>Sobrereforzada")' % (celda, CD_MAX)
    return antes, despues


AS_REQ = ("IF($F${m}<=0,0,IF(2*$F${m}*100000/($F$21*$F$16*$F$25*$F$52^2)>=1,999,"
          "MAX($F$16/$F$12*$F$25*$F$52*(1-SQRT(1-2*$F${m}*100000/($F$21*$F$16*$F$25*$F$52^2))),"
          "MIN($F$55,4/3*$F$16/$F$12*$F$25*$F$52*(1-SQRT(1-2*$F${m}*100000/($F$21*$F$16*$F$25*$F$52^2)))))))")
ROTULO_AS_ANTES = "As = f''c/Fy*b*d*[1-√(1-2Mu/(FR*f''c*b*d²))]  ·  mayor de As y mín(As.min, 4/3 As)"
ROTULO_AS = "As = f''c/Fy·b·d·[1-√(1-2Mu/(FR·f''c·b·d²))] ≥ mín(As.min, 4/3 As) (6.3.5.1.3)"

# (celda, clase, antes, después). Clases: «f» fórmula, «n» número escrito, «t» texto escrito.
CAMBIOS = [
    # 3. Es = 2×10⁶ kg/cm² (2.4.2.2.2).
    ('F14', 'n', '2040000', '2000000'),
    # Rótulo de FR: 0.9 es el de una sección controlada por tensión (tabla 3.8.2.2, e), que la
    # hoja exige con c/d (6.3.3.3.1).
    ('L21', 'f', '"flexión (tabla 3.8.2.1)"', '"flexión (tabla 3.8.2.2)"'),
    # 1. As,mín = el mayor de 0.80√f'c/fy y 14/fy por bw·d, fy ≤ 5 600 (6.3.5.1.2).
    ('B54', 't', "As.min = mayor de 0.8*√f'c/Fy y 14/Fy * b*d  (6.3.5.1.2)",
     "As.min = máx(0.8√f'c ; 14)·b·d/Fy,  Fy ≤ 5 600  (6.3.5.1.2)"),
    ('F55', 'f', '0.7*SQRT($F$10)/$F$12*$F$25*$F$52', 'MAX(0.8*SQRT($F$10),14)/MIN($F$12,5600)*$F$25*$F$52'),
    # 2. As,máx de la sección controlada por tensión: εt ≥ εty + 0.003 (6.3.3.3.1, tabla 3.8.2.2,
    #    3.8.2.4); c/d = 0.375 con Grado 42.
    ('B56', 't', "As.max: c/d = 0.375 → As = 0.375*β1*f''c*b*d/Fy",
     "As.max = c/d·β1·f''c·b·d/Fy, c/d = 0.003/(0.006+εty) (6.3.3.3.1)"),
    ('F57', 'f', '0.375*$F$18*$F$16*$F$25*$F$52/$F$12', CD_MAX + '*$F$18*$F$16*$F$25*$F$52/$F$12'),
    # 12. La regla de 4/3 es la de 6.3.5.1.3 (ductilidad baja); las fórmulas no cambian.
    ('B58', 't', ROTULO_AS_ANTES, ROTULO_AS),
    ('B60', 't', ROTULO_AS_ANTES, ROTULO_AS),
    ('B62', 't', ROTULO_AS_ANTES, ROTULO_AS),
    # Se comprueba que las tres fórmulas de As sean las que describe el rótulo.
    ('F59', 'f', AS_REQ.format(m=37), AS_REQ.format(m=37)),
    ('F61', 'f', AS_REQ.format(m=39), AS_REQ.format(m=39)),
    ('F63', 'f', AS_REQ.format(m=41), AS_REQ.format(m=41)),
    # 9. Corridas inferiores: dos del #4 (6.3.5.1.1) y un cuarto del acero positivo máximo
    #    colocado, F91 (6.3.7.3.10.2).
    ('M70', 'f',
     'IF($G$70+$G$71>=2,IF($J$70>=0.25*$F$61,"<=OK (≥ As+/4)","=>< As+/4"),"=>mín 2 barras")',
     'IF($G$70+$G$71>=2,IF(MIN(IF($G$70>0,$B$70,99),IF($G$71>0,$B$71,99))>=4,'
     'IF($J$70>=0.25*$F$91,"<=OK (≥ As.centro/4)","=>< As.centro/4"),"=>mín 2 #4"),"=>mín 2 barras")'),
    # 2. Revisión c/d de las tres secciones.
    ('AD44',) + ('f',) + cd('X$44'),
    ('AD47',) + ('f',) + cd('X$47'),
    ('AD50',) + ('f',) + cd('X$50'),
    # 5. ψr = factor de recubrimiento de la tabla 14.4.3.2: 1.0 («Otro») o 0.7.
    ('X56', 'n', '1.6', '1'),
    ('AD56', 'f', '"gancho (14.4.3.2)"', '"recubr. (14.4.3.2)"'),
    # 4. ψg en Ld (tabla 14.4.2.4 y 14.4.2.6).
    ('X58', 'f') + ld('B$77', '$X$55*$X$54'),
    ('X67', 'f') + ld('B$85', '$X$55*$X$54'),
    ('X76', 'f') + ld('B$81', '1*$X$54'),
    # Ldh (14.4.3.1) no cambia de fórmula: se comprueba que sea la de la norma con ψe·ψr.
    ('X63', 'f', 'MAX(0.075*$F$12*$X$54*$X$56/SQRT($F$10)*VLOOKUP($B$77,$AN$7:$AP$14,3,FALSE),8*VLOOKUP($B$77,$AN$7:$AP$14,3,FALSE),15)',
     'MAX(0.075*$F$12*$X$54*$X$56/SQRT($F$10)*VLOOKUP($B$77,$AN$7:$AP$14,3,FALSE),8*VLOOKUP($B$77,$AN$7:$AP$14,3,FALSE),15)'),
    ('X72', 'f', 'MAX(0.075*$F$12*$X$54*$X$56/SQRT($F$10)*VLOOKUP($B$85,$AN$7:$AP$14,3,FALSE),8*VLOOKUP($B$85,$AN$7:$AP$14,3,FALSE),15)',
     'MAX(0.075*$F$12*$X$54*$X$56/SQRT($F$10)*VLOOKUP($B$85,$AN$7:$AP$14,3,FALSE),8*VLOOKUP($B$85,$AN$7:$AP$14,3,FALSE),15)'),
    # 7. Separación libre mínima: 25 mm, db y 1.5 tmag (14.2.1).
    ('L90', 'f') + separacion(90, 'B$66', 'B$77'),
    ('L92', 'f') + separacion(92, 'B$70', 'B$81'),
    ('L94', 'f') + separacion(94, 'B$66', 'B$85'),
    # 6. VcR: el mayor de 5.5.3.1.1.a y .b, no más de FR·1.25√f'c·bw·d (5.5.3.1.2.a), como dice T89.
    ('T89', 't', "VcR = FR*máx[0.5√f'c ; 2p^(1/3)√f'c]*b*d ≤ FR*1.25√f'c*b*d",
     "VcR = FR*máx[0.5√f'c ; 2p^(1/3)√f'c]*b*d ≤ FR*1.25√f'c*b*d"),
    ('X90', 'f', '$F$22*0.5*SQRT($F$10)*$F$25*$F$52', '$F$22*MIN(MAX(0.5,2*$X$88^(1/3)),1.25)*SQRT($F$10)*$F$25*$F$52'),
    ('AD90', 't', 'kg (6.2.2.1)', 'kg (5.5.3.1.1)'),
    # 8. Refuerzo de piel obligatorio con h > 900 mm (6.3.7.2.3).
    ('F97', 'f', 'IF($F$26>60,"SI","NO")', 'IF($F$26>90,"SI","NO")'),
    ('L97', 't', 'obligatorio si h > 60 cm', 'obligatorio si h > 90 cm'),
    # 10. Mag con ff = 0.7·2√f'c = 1.4√f'c (13.2.1, 13.4.3.3, 2.2.7.3 y tabla 2.2.1, Clase 1A).
    ('B114', 't', "Mag = ff*Ig/(h/2),  ff = 2√f'c  (13.4.3.3)",
     "Mag = ff·Ig/(h/2),  ff = 0.7·2√f'c = 1.4√f'c  (13.4.3.3, 2.2.7.3)"),
    ('F115', 'f', '2*SQRT($F$10)*$F$113/($F$26/2)/100000', '1.4*SQRT($F$10)*$F$113/($F$26/2)/100000'),
    # 11. Deflexiones y su límite con el claro libre Ln (6.3.2.1 y 13.4.1.1).
    ('B144', 't', 'Δ = 5*L²/(48*Ec*Ie)*[Ms(+) - 0.1*(Ms izq + Ms der)]',
     'Δ = 5*Ln²/(48*Ec*Ie)*[Ms(+) - 0.1*(Ms izq + Ms der)]  (6.3.2.1)'),
    ('F145', 'f', 'MAX(0,5*($F$28*100)^2/(48*$F$111*$F$142)*($F$127-0.1*($F$119+$F$135))*100000)',
     'MAX(0,5*$F$34^2/(48*$F$111*$F$142)*($F$127-0.1*($F$119+$F$135))*100000)'),
    ('F146', 'f', 'MAX(0,5*($F$28*100)^2/(48*$F$111*$F$143)*($F$128-0.1*($F$120+$F$136))*100000)',
     'MAX(0,5*$F$34^2/(48*$F$111*$F$143)*($F$128-0.1*($F$120+$F$136))*100000)'),
    ('F156', 'f', 'IF($F$155="SI",$F$28*100/480+0.3,$F$28*100/240+0.5)', 'IF($F$155="SI",$F$34/480+0.3,$F$34/240+0.5)'),
    ('L156', 'f', 'IF($F$155="SI","cm = L/480 + 0.3","cm = L/240 + 0.5")', 'IF($F$155="SI","cm = Ln/480 + 0.3","cm = Ln/240 + 0.5")'),
    # Ln = L − (c1 + c2)/2, en cm: lo que usan ahora F145, F146 y F156.
    ('F34', 'f', '$F$28*100-($F$29+$F$30)/2', '$F$28*100-($F$29+$F$30)/2'),
]


def falla(msg):
    sys.exit('ntc2023_trabes: ' + msg + '\nNo se escribió nada.')


def esc(s):
    return html.escape(s, quote=False)


def ruta_de_hoja(partes, nombre):
    wb = partes['xl/workbook.xml'].decode('utf-8')
    rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
    destinos = {}
    for r in re.findall(r'<Relationship [^>]*/>', rels):
        rid = re.search(r'Id="([^"]+)"', r).group(1)
        destinos[rid] = re.search(r'Target="([^"]+)"', r).group(1)
    for s in re.findall(r'<sheet [^>]*/>', wb):
        if html.unescape(re.search(r'name="([^"]*)"', s).group(1)) == nombre:
            t = destinos[re.search(r'r:id="([^"]+)"', s).group(1)].lstrip('/')
            return t if t.startswith('xl/') else 'xl/' + t
    falla('el libro no tiene la hoja «%s»' % nombre)


def aplicar(x, ref, clase, antes, despues):
    """Cambia una celda de la hoja (texto XML x) y devuelve (x, 'cambió' | 'ya estaba' | 'se comprobó')."""
    m = re.search(r'<c r="%s"((?: [a-zA-Z:]+="[^"]*")*)\s*(?:/>|>(.*?)</c>)' % ref, x, re.S)
    if not m:
        falla('no está la celda TRABE!%s' % ref)
    attrs, interior = m.group(1), m.group(2) or ''
    estilo = re.search(r' s="\d+"', attrs)
    estilo = estilo.group(0) if estilo else ''
    if clase == 'f':
        f = re.search(r'<f>(.*?)</f>', interior, re.S)
        if not f or 't="shared"' in interior:
            falla('TRABE!%s no es la fórmula que se esperaba (no tiene fórmula propia)' % ref)
        actual = html.unescape(f.group(1))
        nueva = '<c r="%s"%s><f>%s</f><v></v></c>' % (ref, estilo, esc(despues))
    elif clase == 'n':
        v = re.search(r'<v>(.*?)</v>', interior, re.S)
        if '<f>' in interior or not v:
            falla('TRABE!%s no es el número que se esperaba' % ref)
        actual = v.group(1)
        nueva = '<c r="%s"%s t="n"><v>%s</v></c>' % (ref, estilo, despues)
    else:
        t = re.search(r'<is>(.*?)</is>', interior, re.S)
        if 't="inlineStr"' not in attrs or not t:
            falla('TRABE!%s no es el texto que se esperaba' % ref)
        actual = html.unescape(''.join(re.findall(r'<t[^>]*>(.*?)</t>', t.group(1), re.S)))
        nueva = '<c r="%s"%s t="inlineStr"><is><t>%s</t></is></c>' % (ref, estilo, esc(despues))
    if actual == despues:
        return x, 'ya estaba' if antes != despues else 'se comprobó'
    if actual != antes:
        falla('TRABE!%s no trae lo que se esperaba.\n  esperado: %s\n  encontrado: %s' % (ref, antes, actual))
    return x[:m.start()] + nueva + x[m.end():], 'cambió'


def main():
    if len(sys.argv) != 3:
        sys.exit('Uso: python3 tools/ntc2023_trabes.py ORIGEN.xlsm DESTINO.xlsm')
    origen, destino = sys.argv[1], sys.argv[2]
    zin = zipfile.ZipFile(origen)
    infos = zin.infolist()
    partes = {i.filename: zin.read(i.filename) for i in infos}
    vba = partes.get('xl/vbaProject.bin')
    if vba is None:
        falla('el libro no tiene macros (xl/vbaProject.bin): no parece el de TRABES')

    hoja = ruta_de_hoja(partes, HOJA)
    x = partes[hoja].decode('utf-8')
    for ref, clase, antes, despues in CAMBIOS:
        x, que = aplicar(x, ref, clase, antes, despues)
        if que != 'se comprobó':
            print('  %-5s %s' % (ref, que))
    partes[hoja] = x.encode('utf-8')

    # Sin calcChain (si lo hubiera) y recalcular todo al abrir: Excel rehace la cadena.
    wb = partes['xl/workbook.xml'].decode('utf-8')
    if 'fullCalcOnLoad="1"' not in wb:
        wb = re.sub(r'<calcPr([^>]*?)\s*/>',
                    lambda m: '<calcPr%s fullCalcOnLoad="1"/>' % re.sub(r' fullCalcOnLoad="\w+"', '', m.group(1)), wb, count=1)
        partes['xl/workbook.xml'] = wb.encode('utf-8')
    if 'xl/calcChain.xml' in partes:
        del partes['xl/calcChain.xml']
        ct = partes['[Content_Types].xml'].decode('utf-8')
        partes['[Content_Types].xml'] = re.sub(r'<Override PartName="/xl/calcChain.xml"[^>]*/>', '', ct).encode('utf-8')
        rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
        partes['xl/_rels/workbook.xml.rels'] = re.sub(r'<Relationship [^>]*calcChain[^>]*/>', '', rels).encode('utf-8')

    assert partes['xl/vbaProject.bin'] is vba  # las macros, intactas

    # Se escribe a un temporal junto al destino y luego se renombra: nadie lee un libro a medias.
    tmp = destino + '.tmp'
    with zipfile.ZipFile(tmp, 'w', zipfile.ZIP_DEFLATED) as z:
        for i in infos:
            if i.filename in partes:
                z.writestr(i, partes[i.filename])
    os.replace(tmp, destino)
    print('escrito', destino)


if __name__ == '__main__':
    main()
