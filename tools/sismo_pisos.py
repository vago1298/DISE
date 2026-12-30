#!/usr/bin/env python3
"""
Los pisos del modelo en las tablas de «1. ANALISIS SISMICO DINAMICO.xlsm». YA SE APLICÓ al libro de
client/src/CadLink.App/Plantillas/Hojas en la ronda 10, con el permiso del usuario:

    «no se por que las macros de todo no lee que tengo 7 stories en etabs, siempre me da 5 stories, compon de que
    sea para n stories»

LA CAUSA. Las macros sí leen todos los pisos del modelo (Story.GetStories y las tablas de ETABS: lo prueba
tools/prueba-macros-etabs, Pisos.cs, con modelos de 3, 7, 10 y 15 pisos), y los escriben todos en sus hojas de
datos (STORY SHEARS, CENTER OF MASS AND RIGIDITY) y en DESPLAZAMIENTOS HORIZONTALES. Pero el libro venía del
ejemplo de un edificio de 5 niveles y sus tablas tienen OCULTOS los renglones de los niveles de más arriba:
  - MOMENTOS TORSIONANTES DINAMICO: seis bloques de 10 renglones (del nivel 10 al 1) con los niveles 6 a 10
    ocultos (renglones 7-11, 22-26, 36-40, 50-54, 65-69 y 79-83);
  - DESPLAZAMIENTOS HORIZONTALES: cuatro tablas de 12 entrepisos con del 6 en adelante ocultos (13-20, 28-34,
    48-54 y 62-69);
  - CÁLCULO DE TORSIÓN: dos bloques de 10 niveles con los 7 a 10 ocultos (6-9 y 19-22), y esos renglones sin la
    fuerza cortante (solo los niveles 1 a 6 la toman de la hoja oculta MOMENTOS TORSIONANTES ESTATICO) y con «N =»
    (B3, el número de niveles de la excentricidad accidental) escrito a mano: 6.
Con 7 pisos, la macro escribía los 7 y la hoja enseñaba 5 (o 6). En Excel igual.

LO QUE CAMBIA (nada más):
  1. La macro de DESPLAZAMIENTOS HORIZONTALES (DERIVAS.Procesa, botón «DISTORSIONES SERVICIO Y COLAPSO ETABS»): al
     escribir los niveles, muestra los renglones de los niveles del modelo y oculta los demás, en las cuatro tablas.
     La tabla tiene 12 renglones (con sus fórmulas y su formato): con más niveles escribe los 12 de abajo y lo dice
     en el cuadro final (antes seguía escribiendo encima del encabezado de la tabla siguiente), y con menos limpia la
     tabla entera (antes solo los renglones que iba a escribir: se quedaban los del ejemplo). Constante nueva
     NIVELES_TABLA = 12.
  2. La macro de las fuerzas cortantes (Módulo41.StoryShears_TABLA_NUMERICA_GRAFICA_FISICA, botones «FUERZA
     CORTANTE» de MOMENTOS TORSIONANTES DINAMICO, MOMENTOS TORSIONANTES ESTATICO y CÁLCULO DE TORSIÓN): al terminar,
     muestra en MOMENTOS TORSIONANTES DINAMICO y en CÁLCULO DE TORSIÓN los renglones de los niveles del modelo
     (hasta 10) y oculta los demás, y pone en CÁLCULO DE TORSIÓN B3 («N =») el número de niveles. Con más de 10, lo
     dice en su cuadro final. Procedimiento nuevo al final del módulo: MostrarNivelesDelModelo.
  3. CÁLCULO DE TORSIÓN, los renglones de los niveles 7 a 10 (6-9 para el sismo en X y 19-22 para el sismo en Y), que
     estaban ocultos y vacíos: su fuerza cortante sale de STORY SHEARS como la de los niveles 1 a 6 (la de esos sale
     de STORY SHEARS por MOMENTOS TORSIONANTES ESTATICO: los mismos renglones), su nombre de MOMENTOS TORSIONANTES
     DINAMICO, y sus anchos de planta con la misma celda que los demás renglones de su bloque (L6:L9 decían $J$3 y
     C19:C22 $L$15; los niveles 1 a 6 de esos bloques dicen $I$3 y $J$3). Los resultados guardados de esas celdas se
     escriben con lo que valen (las cortantes de esos niveles, 0 en el ejemplo), así que nada más del libro cambia.
Lo demás del libro queda byte por byte (también las otras macros: se comprueba al final). El proyecto de VBA se
vuelve a armar con vba_proyecto.rehacer (como tools/muros_grupo_a.py), sin su código compilado.

Antes de cambiar se comprueba que cada pedazo sea el que se espera; si no (ya está cambiado o es otra versión
del libro), se detiene sin escribir nada.

Uso: python3 tools/sismo_pisos.py ORIGEN.xlsm DESTINO.xlsm
     python3 tools/sismo_pisos.py --deshacer ORIGEN.xlsm DESTINO.xlsm   (lo contrario)
"""
import html
import os
import posixpath
import re
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ARGS = [a for a in sys.argv[1:] if a != '--deshacer']
DESHACER = len(ARGS) < len(sys.argv) - 1
if len(ARGS) != 2:
    sys.exit('Uso: python3 tools/sismo_pisos.py [--deshacer] ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = ARGS
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('sismo_pisos: DESTINO tiene que ser otro archivo (el original se queda como está).')


def falla(msg):
    sys.exit('sismo_pisos: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def L(*r):
    return list(r)


# ------------------------------------------------------------------ 1. DERIVAS

DERIVAS = [
    (L("Private Const APLICA_FMT   As Boolean = True    ' False = respeta tu formato"),
     L("Private Const APLICA_FMT   As Boolean = True    ' False = respeta tu formato",
       "Private Const NIVELES_TABLA As Long = 12        ' renglones de cada tabla de la hoja (Base - PB ... 12 entrepisos)")),
    (L('    If filaX + k - 1 >= filaY Then',
       '        msg = "AVISO: hay " & k & " niveles. El bloque X llega a la fila " & _',
       '              filaX + k - 1 & " y choca con el bloque Y (fila " & filaY & ")." & vbCrLf',
       '    End If'),
     L("    ' Cada tabla de la hoja tiene NIVELES_TABLA renglones: con mas niveles se escriben los de abajo y se dice",
       "    ' (antes se seguia escribiendo encima del encabezado de la tabla siguiente).",
       '    If k > NIVELES_TABLA Then',
       '        msg = "AVISO: el modelo tiene " & k & " niveles y cada tabla de la hoja tiene renglones para " & _',
       '              NIVELES_TABLA & ": se escriben los " & NIVELES_TABLA & " de abajo." & vbCrLf',
       '        k = NIVELES_TABLA',
       '    End If')),
    (L("    '--- limpia los seis rangos --------------------------------------------",
       '    LimpiaCol wb, filaX, COL_D, k',
       '    LimpiaCol wb, filaX, COL_G, k',
       '    LimpiaCol wb, filaX, COL_H, k',
       '    LimpiaCol wb, filaY, COL_D, k',
       '    LimpiaCol wb, filaY, COL_G, k',
       '    LimpiaCol wb, filaY, COL_H, k'),
     L("    '--- limpia los seis rangos, la tabla entera (con menos niveles no se quedan los del ejemplo) ---",
       '    LimpiaCol wb, filaX, COL_D, NIVELES_TABLA',
       '    LimpiaCol wb, filaX, COL_G, NIVELES_TABLA',
       '    LimpiaCol wb, filaX, COL_H, NIVELES_TABLA',
       '    LimpiaCol wb, filaY, COL_D, NIVELES_TABLA',
       '    LimpiaCol wb, filaY, COL_G, NIVELES_TABLA',
       '    LimpiaCol wb, filaY, COL_H, NIVELES_TABLA')),
    (L('    If APLICA_FMT Then',
       '        FormatoCol wb, filaX, COL_D, k, "0.00"'),
     L("    ' Se ven los renglones de los niveles del modelo y se ocultan los demas: el libro traia ocultos los de",
       "    ' arriba del ejemplo de 5 niveles y con mas niveles no se veian.",
       '    For s = 0 To NIVELES_TABLA - 1',
       '        wb.Rows(filaX + s).Hidden = (s >= k)',
       '        wb.Rows(filaY + s).Hidden = (s >= k)',
       '    Next s',
       '',
       '    If APLICA_FMT Then',
       '        FormatoCol wb, filaX, COL_D, k, "0.00"')),
]

# ------------------------------------------------------------------ 2. Modulo41

M41 = [
    (L('''    MsgBox "Datos y gráficos cargados exitosamente en la hoja '" & SheetName & "'.", vbInformation'''),
     L("    ' Los niveles del modelo en las tablas de MOMENTOS TORSIONANTES DINAMICO y CALCULO DE TORSION.",
       '''    MsgBox "Datos y gráficos cargados exitosamente en la hoja '" & SheetName & "'." & MostrarNivelesDelModelo(StoryCount), vbInformation''')),
]
M41_AL_FINAL = L(
    '',
    "' ================================================================",
    "'  Los niveles del modelo en las tablas (ronda 10; el usuario: «compon de que sea para n stories»). Las tablas de",
    "'  MOMENTOS TORSIONANTES DINAMICO (seis bloques) y de CALCULO DE TORSION (dos) tienen 10 renglones, del nivel 10",
    "'  al 1, y el libro traia ocultos los de arriba del ejemplo de 5 niveles: se ven los del modelo y se ocultan los",
    "'  demas. CALCULO DE TORSION B3 («N =», el numero de niveles de la excentricidad accidental) queda con los del",
    "'  modelo. Con mas de 10 niveles salen los 10 de abajo y lo dice el cuadro final (lo que devuelve).",
    "' ================================================================",
    'Private Function MostrarNivelesDelModelo(ByVal n As Long) As String',
    '    Const NIVELES_TABLA As Long = 10',
    '    Dim ws As Worksheet, b As Variant, i As Long, visibles As Long',
    '    If n < 1 Then Exit Function',
    '    visibles = n',
    '    If visibles > NIVELES_TABLA Then visibles = NIVELES_TABLA',
    '    On Error Resume Next',
    '    Set ws = ThisWorkbook.Worksheets("MOMENTOS TORSIONANTES DINAMICO")',
    '    If Not ws Is Nothing Then',
    '        For Each b In Array(7, 22, 36, 50, 65, 79)',
    '            For i = 0 To NIVELES_TABLA - 1',
    '                ws.Rows(b + i).Hidden = (NIVELES_TABLA - i > visibles)',
    '            Next i',
    '        Next b',
    '    End If',
    '    Set ws = Nothing',
    '    Set ws = ThisWorkbook.Worksheets("CÁLCULO DE TORSIÓN")',
    '    If Not ws Is Nothing Then',
    '        For Each b In Array(6, 19)',
    '            For i = 0 To NIVELES_TABLA - 1',
    '                ws.Rows(b + i).Hidden = (NIVELES_TABLA - i > visibles)',
    '            Next i',
    '        Next b',
    '        ws.Range("B3").Value = n',
    '    End If',
    '    Err.Clear',
    '    On Error GoTo 0',
    '    If n > NIVELES_TABLA Then',
    '        MostrarNivelesDelModelo = vbCrLf & vbCrLf & "AVISO: el modelo tiene " & n & " niveles y las tablas de " & _',
    '            "MOMENTOS TORSIONANTES DINAMICO y CÁLCULO DE TORSIÓN tienen renglones para " & NIVELES_TABLA & _',
    '            ": ahí salen los " & NIVELES_TABLA & " de abajo (en STORY SHEARS están los " & n & ")."',
    '    End If',
    'End Function',
)

# ------------------------------------------------------------------ 3. CALCULO DE TORSION (las celdas)

HOJA_CDT = 'CÁLCULO DE TORSIÓN'
MTD = "'MOMENTOS TORSIONANTES DINAMICO'"
SS = "'STORY SHEARS'"

# celda: (como esta, como queda) con «{v}» en el lugar de su resultado guardado. Los de como esta son exactos.
CELDAS = {}
for r in range(6, 10):           # niveles 10 a 7, sismo en X
    nivel = 16 - r
    CELDAS['B%d' % r] = ('<c r="B%d" s="182"/>' % r, '<c r="B%d" s="182" t="str"><f>%s!G%d</f><v>{v}</v></c>' % (r, MTD, r + 16))
    CELDAS['F%d' % r] = ('<c r="F%d" s="175"/>' % r, "<c r=\"F%d\" s=\"175\"><f>%s!D%d</f><v>{v}</v></c>" % (r, SS, nivel + 2))
    CELDAS['K%d' % r] = ('<c r="K%d" s="182"/>' % r, '<c r="K%d" s="182" t="str"><f>B%d</f><v>{v}</v></c>' % (r, r))
    CELDAS['L%d' % r] = ('<c r="L%d" s="179"><f>$J$3</f><v>{v}</v></c>' % r, '<c r="L%d" s="179"><f>$I$3</f><v>{v}</v></c>' % r)
for r in range(19, 23):          # niveles 10 a 7, sismo en Y
    nivel = 29 - r
    CELDAS['B%d' % r] = ('<c r="B%d" s="182"/>' % r, '<c r="B%d" s="182" t="str"><f>B%d</f><v>{v}</v></c>' % (r, r - 13))
    CELDAS['C%d' % r] = ('<c r="C%d" s="179"><f>$L$15</f><v>{v}</v></c>' % r, '<c r="C%d" s="179"><f>$J$3</f><v>{v}</v></c>' % r)
    CELDAS['F%d' % r] = ('<c r="F%d" s="175"/>' % r, '<c r="F%d" s="175"><f>O%d*0.3</f><v>{v}</v></c>' % (r, r))
    CELDAS['K%d' % r] = ('<c r="K%d" s="182"/>' % r, '<c r="K%d" s="182" t="str"><f>B%d</f><v>{v}</v></c>' % (r, r))
    CELDAS['L%d' % r] = ('<c r="L%d" s="179"/>' % r, '<c r="L%d" s="179"><f>$J$3</f><v>{v}</v></c>' % r)
    CELDAS['O%d' % r] = ('<c r="O%d" s="175"/>' % r, "<c r=\"O%d\" s=\"175\"><f>%s!E%d</f><v>{v}</v></c>" % (r, SS, nivel + 2))
# Las que no cambian de formula pero si de resultado guardado (dependen de L o de C): N = M*L y E = D*C.
DEPENDIENTES = ['N%d' % r for r in range(6, 10)] + ['E%d' % r for r in range(19, 23)] + ['N%d' % r for r in range(19, 23)]

# ------------------------------------------------------------------ el libro

zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}


def destino(base, target):
    return posixpath.normpath(posixpath.join(posixpath.dirname(base), target)) if not target.startswith('/') else target.lstrip('/')


def parte_de_hoja(nombre):
    wb = partes['xl/workbook.xml'].decode('utf-8')
    rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
    rid = {}
    for m in re.finditer(r'<Relationship\b[^>]*>', rels):
        t = m.group(0)
        rid[re.search(r'Id="([^"]+)"', t).group(1)] = destino('xl/workbook.xml', re.search(r'Target="([^"]+)"', t).group(1))
    for m in re.finditer(r'<sheet\b[^>]*>', wb):
        if html.unescape(re.search(r'name="([^"]*)"', m.group(0)).group(1)) == nombre:
            return rid[re.search(r'r:id="([^"]+)"', m.group(0)).group(1)]
    falla('no tiene la hoja ' + nombre)


def celdas_de(xml, nombre_hoja):
    """Los valores guardados de una hoja (los que hacen falta: numeros y textos en linea o compartidos)."""
    sst = []
    if 'xl/sharedStrings.xml' in partes:
        for si in re.findall(r'<si>(.*?)</si>', partes['xl/sharedStrings.xml'].decode('utf-8'), re.S):
            sst.append(html.unescape(''.join(re.findall(r'<t[^>]*>([^<]*)</t>', si))))
    res = {}
    for m in re.finditer(r'<c r="([A-Z]+\d+)"([^>]*?)(?:/>|>(.*?)</c>)', xml, re.S):
        ref, attrs, cuerpo = m.group(1), m.group(2), m.group(3) or ''
        v = re.search(r'<v>([^<]*)</v>', cuerpo)
        if not v:
            continue
        t = re.search(r't="([^"]+)"', attrs)
        t = t.group(1) if t else 'n'
        res[ref] = sst[int(v.group(1))] if t == 's' else html.unescape(v.group(1)) if t in ('str', 'inlineStr') else float(v.group(1))
    return res


def numero(x):
    """
    Como escribe Excel un resultado en el archivo: redondeado a 15 cifras (como lo calcula y lo enseña) y escrito con
    17 (0.14 → «0.14000000000000001», 15.68 → «15.68»).
    """
    t = '%.17g' % float('%.15g' % float(x))
    return '0' if t == '-0' else t


cdt = parte_de_hoja(HOJA_CDT)
xml = partes[cdt].decode('utf-8')
ss = celdas_de(partes[parte_de_hoja('STORY SHEARS')].decode('utf-8'), 'STORY SHEARS')
mtd = celdas_de(partes[parte_de_hoja('MOMENTOS TORSIONANTES DINAMICO')].decode('utf-8'), 'MOMENTOS TORSIONANTES DINAMICO')
c = celdas_de(xml, HOJA_CDT)


def resultado(ref, formula_nueva):
    """El resultado de la celda con su formula de ahora (las de este script), con los valores guardados del libro."""
    m = re.search(r'<f>(.*?)</f>', formula_nueva)
    f = html.unescape(m.group(1))
    if f.startswith(SS + '!'):
        v = ss.get(f.split('!')[1], 0.0)
        return v if isinstance(v, float) else 0.0
    if f.startswith(MTD + '!'):
        return mtd.get(f.split('!')[1], '')
    if f in ('$I$3', '$J$3', '$L$15'):
        return c[f.replace('$', '')]
    if re.fullmatch(r'B\d+', f):
        return None  # un texto de otra celda de esta hoja: se resuelve abajo
    if re.fullmatch(r'O\d+\*0\.3', f):
        return None
    falla('no sé calcular ' + f)


def aplicar_celdas(x):
    nuevos = {}
    for ref, (antes, ahora) in CELDAS.items():
        patron = re.escape(antes).replace(re.escape('{v}'), '[^<]*')
        if len(re.findall(patron, x)) != 1:
            hecho = re.escape(ahora).replace(re.escape('{v}'), '[^<]*')
            falla('%s!%s no es la celda que se espera%s' % (HOJA_CDT, ref, ' (ya está cambiada)' if re.search(hecho, x) else ''))
        nuevos[ref] = resultado(ref, ahora.replace('{v}', ''))
    # Las que copian a otra de esta hoja (B19 = B6, K = B) y F = O*0.3, ya con las de arriba.
    for _ in range(3):
        for ref, (antes, ahora) in CELDAS.items():
            f = re.search(r'<f>(.*?)</f>', ahora).group(1)
            if re.fullmatch(r'B\d+', f):
                nuevos[ref] = nuevos.get(f, c.get(f, ''))
            elif re.fullmatch(r'O\d+\*0\.3', f):
                o = nuevos.get(f.split('*')[0])
                nuevos[ref] = None if o is None else o * 0.3
    for ref in DEPENDIENTES:
        fila = int(ref[1:])
        if ref[0] == 'N':
            nuevos[ref] = c['M%d' % fila] * nuevos.get('L%d' % fila, c.get('L%d' % fila, 0.0))
        else:
            nuevos[ref] = c['D%d' % fila] * nuevos.get('C%d' % fila, c.get('C%d' % fila, 0.0))
    for ref, (antes, ahora) in CELDAS.items():
        patron = re.escape(antes).replace(re.escape('{v}'), '[^<]*')
        v = nuevos[ref]
        texto = html.escape(v, quote=False) if isinstance(v, str) else numero(v)
        x = re.sub(patron, lambda _: ahora.replace('{v}', texto), x, count=1)
    for ref in DEPENDIENTES:
        m = re.search(r'(<c r="%s"[^>]*>(?:<f[^>]*/>|<f[^>]*>[^<]*</f>))<v>([^<]*)</v>' % ref, x)
        if not m:
            falla('%s!%s no tiene su fórmula' % (HOJA_CDT, ref))
        x = x[:m.start()] + m.group(1) + '<v>' + numero(nuevos[ref]) + '</v>' + x[m.end():]
    return x, nuevos


# Las macros
vba = partes['xl/vbaProject.bin']
codigo = {n: cod for n, _, cod in vba_proyecto.modulos_de(vba)}
for m in ('DERIVAS', 'Módulo41'):
    if m not in codigo:
        falla('no está el módulo ' + m)


def reemplazar(cod, cambios, al_final, modulo):
    lineas = cod.split('\r\n')
    for antes, ahora in cambios:
        a, b = (ahora, antes) if DESHACER else (antes, ahora)
        donde = [i for i in range(len(lineas) - len(a) + 1) if lineas[i:i + len(a)] == a]
        if len(donde) != 1:
            falla('%s: no está una sola vez «%s»%s' % (modulo, a[0].strip(), '' if DESHACER else ' (¿ya está cambiado?)'))
        i = donde[0]
        lineas[i:i + len(a)] = b
    if al_final:
        fin = len(lineas)
        while fin > 0 and lineas[fin - 1] == '':
            fin -= 1
        if DESHACER:
            if lineas[fin - len(al_final):fin] != al_final:
                falla('%s: no termina con lo que agrega este script' % modulo)
            del lineas[fin - len(al_final):fin]
        else:
            lineas[fin:fin] = al_final
    return '\r\n'.join(lineas)


nuevos_mod = {
    'DERIVAS': reemplazar(codigo['DERIVAS'], DERIVAS, None, 'DERIVAS'),
    'Módulo41': reemplazar(codigo['Módulo41'], M41, M41_AL_FINAL, 'Módulo41'),
}
nuevo_vba = vba_proyecto.rehacer(vba, nuevos_mod)
leidos = vba_proyecto.modulos_de(nuevo_vba)
if [n for n, _, _ in leidos] != list(codigo):
    falla('el proyecto nuevo no tiene los mismos módulos')
for n, _, cod in leidos:
    if cod != nuevos_mod.get(n, codigo[n]):
        falla('el módulo %s no quedó como se esperaba' % n)

if DESHACER:
    # Las celdas vuelven a como venían: su fórmula de antes (o vacías) y su resultado de antes, que es el de la
    # fórmula de antes con los valores guardados del libro (L6:L9 = $J$3, C19:C22 = $L$15, L19:L22 vacías).
    x = xml
    for ref, (antes, ahora) in CELDAS.items():
        patron = re.escape(ahora).replace(re.escape('{v}'), '[^<]*')
        m = list(re.finditer(patron, x))
        if len(m) != 1:
            falla('%s!%s no está como la deja este script' % (HOJA_CDT, ref))
        viejo = antes.replace('{v}', numero(c['J3'] if ref[0] == 'L' else c['L15']))
        x = x[:m[0].start()] + viejo + x[m[0].end():]
    for ref in DEPENDIENTES:
        fila = int(ref[1:])
        m = re.search(r'(<c r="%s"[^>]*>(?:<f[^>]*/>|<f[^>]*>[^<]*</f>))<v>([^<]*)</v>' % ref, x)
        val = c['M%d' % fila] * (c['J3'] if fila < 10 else 0.0) if ref[0] == 'N' else c['D%d' % fila] * c['L15']
        x = x[:m.start()] + m.group(1) + '<v>' + numero(val) + '</v>' + x[m.end():]
    nuevo_xml = x
else:
    nuevo_xml, valores = aplicar_celdas(xml)

nuevas = {'xl/vbaProject.bin': nuevo_vba, cdt: nuevo_xml.encode('utf-8')}
with zipfile.ZipFile(DESTINO, 'w') as z:
    for i in infos:
        z.writestr(i, nuevas.get(i.filename, partes[i.filename]))

zout = zipfile.ZipFile(DESTINO)
if [i.filename for i in zout.infolist()] != [i.filename for i in infos]:
    falla('el libro nuevo no tiene las mismas partes')
for i in infos:
    if i.filename not in nuevas and zout.read(i.filename) != partes[i.filename]:
        falla('la parte %s cambió' % i.filename)

print('Listo:', DESTINO + (' (como venía)' if DESHACER else ''))
print('  DERIVAS: %d cambios · Módulo41: %d cambio y MostrarNivelesDelModelo al final' % (len(DERIVAS), len(M41)))
print('  %s: %d celdas de los niveles 7 a 10 y %d resultados guardados (%s)' % (HOJA_CDT, len(CELDAS), len(DEPENDIENTES), cdt))
print('  %d módulos más, iguales; %d partes del libro más, iguales' % (len(codigo) - 2, len(infos) - 2))
