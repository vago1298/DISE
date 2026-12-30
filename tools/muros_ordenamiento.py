#!/usr/bin/env python3
"""
El ordenamiento de las macros de «Rev. Muros.Mampo.xlsm», de burbuja (y de inserción) a uno por mezcla. YA SE APLICÓ
al libro de client/src/CadLink.App/Plantillas/Hojas en la ronda 10, con el permiso del usuario (a «¿Me das permiso de
cambiar el ordenamiento de muros que usan tus macros de Rev. Muros por uno más rápido que dé el mismo orden?»
contestó «si hazlo el reordenamiento»): es una de las excepciones a «DEJA LAS MACROS INTACTAS TODAS» de esa ronda.

POR QUÉ. Las macros ordenaban los muros (piers), los antepechos y sus tramos comparando cada par de vecinos y
cambiándolos de lugar, y volvían a calcular la clave de los dos en cada comparación: con 350 muros, 61 000
comparaciones y 122 000 claves (PierSortKey, letra por letra con Mid) en cada botón 3 de ELEM. MECA.; en LONGITUD DE
MUROS, por cada piso y dirección (SortPierNames con CompareCustom). Era lo que más tardaba de esas macros en CadLink
(tools/prueba-macros-etabs -- fluidez) y en Excel también se nota con muchos muros.

LO QUE CAMBIA (nada más):
  - M2_ElemMeca_DIN_A, M3_ElemMeca_DIN_B, M4_ElemMeca_EST_A y M5_ElemMeca_EST_B, «7. SEPARAR Y ORDENAR PIERS»: la clave
    de cada muro (PierSortKey, la misma función) se calcula una vez y se ordena por mezcla (OrdenarIndices).
  - M6_LongitudMuros: SortPierNames (con la misma comparación, CompareCustom) y SortStoryNames (con la misma clave,
    ExtractStoryNumber, calculada una vez). CompareCustom, ExtractPierComponents y ExtractStoryNumber no cambian.
  - M8_ElemMeca_Antepechos, «6. SEPARAR X / Y y ORDENAR»: la clave NatKey una vez por antepecho, y por mezcla.
  - M1_PierLabels, «Ordenar: izquierda a derecha, abajo a arriba»: la clave de cada grupo (la misma expresión: eje y
    Format de su posición y de su inicio) una vez, por mezcla, y los seis arreglos se acomodan con ese orden.
  - M12_AsignarAntepechos, los dos ordenamientos por inserción («ordenar: story, eje, posicion del eje, inicio» y
    «numerar ubicaciones»): la clave ClaveG una vez por tramo, por mezcla.
  - Al final de cada uno de esos módulos, sus procedimientos privados nuevos (OrdenarIndices y, según el módulo,
    OrdenarIndicesNum, OrdenarIndicesComparando, PermutarTextos y PermutarNumeros). VBA puro: corre igual en Excel.
Los ordenamientos de los pisos por elevación que hay dentro de las macros (M1, M2 a M5, M8, M10, M12) se quedan: son
de 10 o 15 elementos (unas 100 comparaciones) y cambiarlos no ahorra nada.

EL MISMO ORDEN. El de burbuja solo cambiaba dos vecinos cuando la clave del primero era MAYOR que la del segundo, y el
de inserción solo pasaba uno cuando la del de antes era MAYOR: los dos son estables (los de clave igual se quedan en
el orden en que venían). El de mezcla también lo es y compara igual (el mismo «>» de VBA entre las mismas claves, o
CompareCustom > 0), así que el resultado es el mismo arreglo, elemento por elemento, para cualquier lista (la clave es
una función de cada elemento: calcularla una vez da lo mismo que en cada comparación). Lo prueba
tools/prueba-macros-etabs (Pisos.cs, «ordenamiento»): cada bloque de antes y de ahora, tomado tal cual de los dos
libros, con listas al azar con repetidos, y los libros completos (350 muros, 10 niveles) celda por celda.

Antes de cambiar se comprueba que cada bloque sea el que se espera; si no (ya está cambiado o es otra versión), se
detiene sin escribir nada. Después se vuelve a leer el proyecto: los módulos de arriba difieren del original solo
en esos bloques y en lo agregado al final, y los demás son iguales. Solo cambia xl/vbaProject.bin (se vuelve a armar
con vba_proyecto.rehacer, como tools/muros_grupo_a.py: sin su código compilado, que Excel vuelve a hacer al abrirlo).

Uso: python3 tools/muros_ordenamiento.py ORIGEN.xlsm DESTINO.xlsm
     python3 tools/muros_ordenamiento.py --deshacer ORIGEN.xlsm DESTINO.xlsm   (lo contrario: las macros como venían)
"""
import os
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ARGS = [a for a in sys.argv[1:] if a != '--deshacer']
DESHACER = len(ARGS) < len(sys.argv) - 1
if len(ARGS) != 2:
    sys.exit('Uso: python3 tools/muros_ordenamiento.py [--deshacer] ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = ARGS
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('muros_ordenamiento: DESTINO tiene que ser otro archivo (el original se queda como está).')


def L(*renglones):
    return list(renglones)


# ------------------------------------------------------------------ los bloques (renglones exactos del editor de VBA)

PIERS_ANTES = L(
    '    Dim pi As Long, pj As Long, tmpPier As String',
    '    For pi = 0 To nPiers - 2',
    '        For pj = 0 To nPiers - pi - 2',
    '            If PierSortKey(pierAll(pj)) > PierSortKey(pierAll(pj + 1)) Then',
    '                tmpPier = pierAll(pj): pierAll(pj) = pierAll(pj + 1): pierAll(pj + 1) = tmpPier',
    '            End If',
    '        Next pj',
    '    Next pi',
)
PIERS_AHORA = L(
    '    Dim pi As Long, pj As Long, tmpPier As String',
    '    \' Por mezcla (OrdenarIndices, al final del modulo), con la misma clave (PierSortKey) calculada una vez',
    '    \' por muro: el mismo orden que el de burbuja de antes, con muchas menos vueltas.',
    '    If nPiers > 1 Then',
    '        Dim pierClave() As String, pierOrd() As Long',
    '        ReDim pierClave(0 To nPiers - 1): ReDim pierOrd(0 To nPiers - 1)',
    '        For pi = 0 To nPiers - 1',
    '            pierClave(pi) = PierSortKey(pierAll(pi)): pierOrd(pi) = pi',
    '        Next pi',
    '        OrdenarIndices pierClave, pierOrd, nPiers',
    '        PermutarTextos pierAll, pierOrd, nPiers',
    '    End If',
)

STORIES_M6_ANTES = L(
    '    Dim n As Long, temp As String',
    '    n = UBound(allKeys) + 1',
    '    For i = 0 To n - 2',
    '        For j = 0 To n - 2 - i',
    '            If ExtractStoryNumber(allKeys(j)) > ExtractStoryNumber(allKeys(j + 1)) Then',
    '                temp = allKeys(j)',
    '                allKeys(j) = allKeys(j + 1)',
    '                allKeys(j + 1) = temp',
    '            End If',
    '        Next j',
    '    Next i',
    '    SortStoryNames = allKeys',
)
STORIES_M6_AHORA = L(
    '    Dim n As Long, temp As String',
    '    n = UBound(allKeys) + 1',
    '    \' Por mezcla (OrdenarIndicesNum, al final del modulo), con la misma clave (ExtractStoryNumber) calculada',
    '    \' una vez por story: el mismo orden que el de burbuja de antes.',
    '    If n > 1 Then',
    '        Dim stClave() As Long, stOrd() As Long',
    '        ReDim stClave(0 To n - 1): ReDim stOrd(0 To n - 1)',
    '        For i = 0 To n - 1',
    '            stClave(i) = ExtractStoryNumber(allKeys(i)): stOrd(i) = i',
    '        Next i',
    '        OrdenarIndicesNum stClave, stOrd, n',
    '        PermutarTextos allKeys, stOrd, n',
    '    End If',
    '    SortStoryNames = allKeys',
)

PIERS_M6_ANTES = L(
    '    Dim j As Long, temp As String, n As Long',
    '    n = UBound(allKeys) + 1',
    '    For i = 0 To n - 2',
    '        For j = 0 To n - 2 - i',
    '            If CompareCustom(allKeys(j), allKeys(j + 1)) > 0 Then',
    '                temp = allKeys(j)',
    '                allKeys(j) = allKeys(j + 1)',
    '                allKeys(j + 1) = temp',
    '            End If',
    '        Next j',
    '    Next i',
    '    SortPierNames = allKeys',
)
PIERS_M6_AHORA = L(
    '    Dim j As Long, temp As String, n As Long',
    '    n = UBound(allKeys) + 1',
    '    \' Por mezcla (OrdenarIndicesComparando, al final del modulo), con la misma comparacion (CompareCustom):',
    '    \' el mismo orden que el de burbuja de antes.',
    '    If n > 1 Then',
    '        Dim prOrd() As Long',
    '        ReDim prOrd(0 To n - 1)',
    '        For i = 0 To n - 1',
    '            prOrd(i) = i',
    '        Next i',
    '        OrdenarIndicesComparando allKeys, prOrd, n',
    '        PermutarTextos allKeys, prOrd, n',
    '    End If',
    '    SortPierNames = allKeys',
)

SP_M8_ANTES = L(
    '    For i = 0 To nSp - 2',
    '        For j = 0 To nSp - i - 2',
    '            If NatKey(spAll(j)) > NatKey(spAll(j + 1)) Then',
    '                tN = spAll(j): spAll(j) = spAll(j + 1): spAll(j + 1) = tN',
    '            End If',
    '        Next j',
    '    Next i',
)
SP_M8_AHORA = L(
    '    \' Por mezcla (OrdenarIndices, al final del modulo), con la misma clave (NatKey) calculada una vez por',
    '    \' antepecho: el mismo orden que el de burbuja de antes.',
    '    If nSp > 1 Then',
    '        Dim spClave() As String, spOrd() As Long',
    '        ReDim spClave(0 To nSp - 1): ReDim spOrd(0 To nSp - 1)',
    '        For i = 0 To nSp - 1',
    '            spClave(i) = NatKey(spAll(i)): spOrd(i) = i',
    '        Next i',
    '        OrdenarIndices spClave, spOrd, nSp',
    '        PermutarTextos spAll, spOrd, nSp',
    '    End If',
)

GRUPOS_M1_ANTES = L(
    '        For vi = 0 To nValid - 2',
    '            For vj = 0 To nValid - vi - 2',
    '',
    '                skA = gEje(vj) & _',
    '                      Format(gAxis(vj) + 100000, "0000000.0000") & _',
    '                      Format(gStart(vj) + 100000, "0000000.0000")',
    '',
    '                skB = gEje(vj + 1) & _',
    '                      Format(gAxis(vj + 1) + 100000, "0000000.0000") & _',
    '                      Format(gStart(vj + 1) + 100000, "0000000.0000")',
    '',
    '                If skA > skB Then',
    '                    tmpEje = gEje(vj): gEje(vj) = gEje(vj + 1): gEje(vj + 1) = tmpEje',
    '                    tmpAxis = gAxis(vj): gAxis(vj) = gAxis(vj + 1): gAxis(vj + 1) = tmpAxis',
    '                    tmpStart = gStart(vj): gStart(vj) = gStart(vj + 1): gStart(vj + 1) = tmpStart',
    '                    tmpEnd = gEnd(vj): gEnd(vj) = gEnd(vj + 1): gEnd(vj + 1) = tmpEnd',
    '                    tmpAr = gAreas(vj): gAreas(vj) = gAreas(vj + 1): gAreas(vj + 1) = tmpAr',
    '                    tmpProp = gProp(vj): gProp(vj) = gProp(vj + 1): gProp(vj + 1) = tmpProp',
    '                End If',
    '',
    '            Next vj',
    '        Next vi',
)
GRUPOS_M1_AHORA = L(
    '        \' Por mezcla (OrdenarIndices, al final del modulo), con la misma clave (eje, posicion del eje e inicio)',
    '        \' calculada una vez por grupo: el mismo orden que el de burbuja de antes; los seis arreglos se acomodan',
    '        \' con ese orden.',
    '        If nValid > 1 Then',
    '            Dim gClave() As String, gOrd() As Long',
    '            ReDim gClave(0 To nValid - 1): ReDim gOrd(0 To nValid - 1)',
    '            For vi = 0 To nValid - 1',
    '                gClave(vi) = gEje(vi) & _',
    '                      Format(gAxis(vi) + 100000, "0000000.0000") & _',
    '                      Format(gStart(vi) + 100000, "0000000.0000")',
    '                gOrd(vi) = vi',
    '            Next vi',
    '            OrdenarIndices gClave, gOrd, nValid',
    '            PermutarTextos gEje, gOrd, nValid',
    '            PermutarNumeros gAxis, gOrd, nValid',
    '            PermutarNumeros gStart, gOrd, nValid',
    '            PermutarNumeros gEnd, gOrd, nValid',
    '            PermutarTextos gAreas, gOrd, nValid',
    '            PermutarTextos gProp, gOrd, nValid',
    '        End If',
)

TRAMOS_M12_ANTES = L(
    '    For i = 1 To nG - 1',
    '        tL = ord(i): kA = ClaveG(gS(tL), gEje(tL), gAx(tL), gSt(tL))',
    '        j = i - 1',
    '        Do While j >= 0',
    '            kB = ClaveG(gS(ord(j)), gEje(ord(j)), gAx(ord(j)), gSt(ord(j)))',
    '            If kB <= kA Then Exit Do',
    '            ord(j + 1) = ord(j): j = j - 1',
    '        Loop',
    '        ord(j + 1) = tL',
    '    Next i',
)
TRAMOS_M12_AHORA = L(
    '    \' Por mezcla (OrdenarIndices, al final del modulo), con la misma clave (ClaveG) calculada una vez por',
    '    \' tramo: el mismo orden que el de insercion de antes.',
    '    If nG > 1 Then',
    '        Dim gClaves() As String',
    '        ReDim gClaves(0 To nG - 1)',
    '        For i = 0 To nG - 1',
    '            gClaves(i) = ClaveG(gS(i), gEje(i), gAx(i), gSt(i))',
    '        Next i',
    '        OrdenarIndices gClaves, ord, nG',
    '    End If',
)

UBICACIONES_M12_ANTES = L(
    '    For i = 1 To nL - 1',
    '        tL = lo(i): kA = ClaveG(0, lEje(tL), lAx(tL), lst(tL))',
    '        j = i - 1',
    '        Do While j >= 0',
    '            kB = ClaveG(0, lEje(lo(j)), lAx(lo(j)), lst(lo(j)))',
    '            If kB <= kA Then Exit Do',
    '            lo(j + 1) = lo(j): j = j - 1',
    '        Loop',
    '        lo(j + 1) = tL',
    '    Next i',
)
UBICACIONES_M12_AHORA = L(
    '    \' Por mezcla (OrdenarIndices), con la misma clave (ClaveG) calculada una vez por ubicacion: el mismo',
    '    \' orden que el de insercion de antes.',
    '    If nL > 1 Then',
    '        Dim lClaves() As String',
    '        ReDim lClaves(0 To nL - 1)',
    '        For i = 0 To nL - 1',
    '            lClaves(i) = ClaveG(0, lEje(i), lAx(i), lst(i))',
    '        Next i',
    '        OrdenarIndices lClaves, lo, nL',
    '    End If',
)

# ------------------------------------------------------------------ los procedimientos nuevos (al final del modulo)


def ordenar(nombre, firma, comparacion, encabezado):
    return L(
        '',
        '\' ================================================================',
    ) + encabezado + L(
        '\' ================================================================',
        'Private Sub %s(%s, ord() As Long, ByVal n As Long)' % (nombre, firma),
        '    Dim tmp() As Long, ancho As Long, ini As Long, med As Long, fin As Long',
        '    Dim a As Long, b As Long, k As Long',
        '    If n < 2 Then Exit Sub',
        '    ReDim tmp(0 To n - 1)',
        '    ancho = 1',
        '    Do While ancho < n',
        '        ini = 0',
        '        Do While ini < n',
        '            med = ini + ancho',
        '            If med > n Then med = n',
        '            fin = med + ancho',
        '            If fin > n Then fin = n',
        '            a = ini: b = med: k = ini',
        '            Do While a < med And b < fin',
        '                \' Pasa primero el de la derecha solo si el de la izquierda es MAYOR: los iguales no se cruzan.',
        '                If %s Then' % comparacion,
        '                    tmp(k) = ord(b): b = b + 1',
        '                Else',
        '                    tmp(k) = ord(a): a = a + 1',
        '                End If',
        '                k = k + 1',
        '            Loop',
        '            Do While a < med',
        '                tmp(k) = ord(a): a = a + 1: k = k + 1',
        '            Loop',
        '            Do While b < fin',
        '                tmp(k) = ord(b): b = b + 1: k = k + 1',
        '            Loop',
        '            ini = fin',
        '        Loop',
        '        For k = 0 To n - 1',
        '            ord(k) = tmp(k)',
        '        Next k',
        '        ancho = ancho * 2',
        '    Loop',
        'End Sub',
    )


ENCABEZADO = L(
    '\'  Ordenamiento por mezcla, estable (ronda 10; el usuario: «si hazlo el reordenamiento»). Acomoda ord(0..n-1),',
    '\'  que son indices, de la clave menor a la mayor; los de clave igual se quedan en el orden en que venian.',
    '\'  Da el mismo orden que el ordenamiento de burbuja (o de insercion) que habia, que tambien era estable: solo',
    '\'  movia uno cuando la clave del otro era MAYOR. Con unas n*log2(n) comparaciones en lugar de n*n/2 (con 350',
    '\'  muros, 3 000 en lugar de 61 000). VBA puro: corre igual en Excel y en CadLink.',
)
ORDENAR_TEXTO = ordenar('OrdenarIndices', 'clave() As String', 'clave(ord(a)) > clave(ord(b))', ENCABEZADO)
ORDENAR_NUMERO = ordenar('OrdenarIndicesNum', 'clave() As Long', 'clave(ord(a)) > clave(ord(b))',
                         L('\'  Como OrdenarIndices, con claves numericas (el numero del story).'))
ORDENAR_COMPARANDO = ordenar('OrdenarIndicesComparando', 'nombres() As String', 'CompareCustom(nombres(ord(a)), nombres(ord(b))) > 0',
                             ENCABEZADO + L('\'  Aqui no hay clave: compara dos nombres con CompareCustom, como el de burbuja de SortPierNames.'))


def permutar(nombre, tipo):
    return L(
        '',
        '\' Deja v(0..n-1) en el orden de ord() (los indices que acomodo OrdenarIndices).',
        'Private Sub %s(v() As %s, ord() As Long, ByVal n As Long)' % (nombre, tipo),
        '    Dim c() As %s, k As Long' % tipo,
        '    If n < 2 Then Exit Sub',
        '    ReDim c(0 To n - 1)',
        '    For k = 0 To n - 1',
        '        c(k) = v(ord(k))',
        '    Next k',
        '    For k = 0 To n - 1',
        '        v(k) = c(k)',
        '    Next k',
        'End Sub',
    )


PERMUTAR_TEXTOS = permutar('PermutarTextos', 'String')
PERMUTAR_NUMEROS = permutar('PermutarNumeros', 'Double')

# (modulo, [(bloque de antes, bloque de ahora)], lo que se agrega al final)
CAMBIOS = [
    ('M1_PierLabels', [(GRUPOS_M1_ANTES, GRUPOS_M1_AHORA)], ORDENAR_TEXTO + PERMUTAR_TEXTOS + PERMUTAR_NUMEROS),
] + [
    (m, [(PIERS_ANTES, PIERS_AHORA)], ORDENAR_TEXTO + PERMUTAR_TEXTOS)
    for m in ('M2_ElemMeca_DIN_A', 'M3_ElemMeca_DIN_B', 'M4_ElemMeca_EST_A', 'M5_ElemMeca_EST_B')
] + [
    ('M6_LongitudMuros', [(STORIES_M6_ANTES, STORIES_M6_AHORA), (PIERS_M6_ANTES, PIERS_M6_AHORA)],
     ORDENAR_NUMERO + ORDENAR_COMPARANDO + PERMUTAR_TEXTOS),
    ('M8_ElemMeca_Antepechos', [(SP_M8_ANTES, SP_M8_AHORA)], ORDENAR_TEXTO + PERMUTAR_TEXTOS),
    ('M12_AsignarAntepechos', [(TRAMOS_M12_ANTES, TRAMOS_M12_AHORA), (UBICACIONES_M12_ANTES, UBICACIONES_M12_AHORA)], ORDENAR_TEXTO),
]


def falla(msg):
    sys.exit('muros_ordenamiento: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def buscar(lineas, bloque):
    """Dónde está el bloque (una sola vez), o -1."""
    n = len(bloque)
    donde = [i for i in range(len(lineas) - n + 1) if lineas[i:i + n] == bloque]
    return donde[0] if len(donde) == 1 else (-1 if not donde else -2)


def aplicar(codigo, bloques, agregado):
    lineas = codigo.split('\r\n')
    for antes, ahora in bloques:
        i = buscar(lineas, antes)
        if i < 0:
            return None, 'no está (una sola vez) el bloque que empieza «%s»%s' % (
                antes[0].strip(), ' (ya está cambiado)' if buscar(lineas, ahora) >= 0 else '')
        lineas[i:i + len(antes)] = ahora
    # Lo nuevo va al final, despues del ultimo renglon con algo (y antes de los renglones vacios del final).
    fin = len(lineas)
    while fin > 0 and lineas[fin - 1] == '':
        fin -= 1
    lineas[fin:fin] = agregado
    return '\r\n'.join(lineas), None


def deshacer(codigo, bloques, agregado):
    lineas = codigo.split('\r\n')
    fin = len(lineas)
    while fin > 0 and lineas[fin - 1] == '':
        fin -= 1
    if lineas[fin - len(agregado):fin] != agregado:
        return None, 'no termina con los procedimientos que agrega este script (no está cambiado)'
    del lineas[fin - len(agregado):fin]
    for antes, ahora in bloques:
        i = buscar(lineas, ahora)
        if i < 0:
            return None, 'no está el bloque nuevo que empieza «%s»' % ahora[0].strip()
        lineas[i:i + len(ahora)] = antes
    return '\r\n'.join(lineas), None


zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
if 'xl/vbaProject.bin' not in partes:
    falla('no tiene macros (xl/vbaProject.bin)')
vba = partes['xl/vbaProject.bin']
codigo = {n: c for n, _, c in vba_proyecto.modulos_de(vba)}

nuevos = {}
for modulo, bloques, agregado in CAMBIOS:
    if modulo not in codigo:
        falla('no está el módulo %s' % modulo)
    nuevo, error = (deshacer if DESHACER else aplicar)(codigo[modulo], bloques, agregado)
    if error:
        falla('%s: %s' % (modulo, error))
    nuevos[modulo] = nuevo

nuevo_vba = vba_proyecto.rehacer(vba, nuevos)

# Se comprueba: el proyecto nuevo se lee con los mismos módulos, en el mismo orden; los cambiados son lo esperado
# (y al deshacer cada uno vuelve a quedar como antes de aplicar), y los demás son iguales.
leidos = vba_proyecto.modulos_de(nuevo_vba)
if [n for n, _, _ in leidos] != list(codigo):
    falla('el proyecto nuevo no tiene los mismos módulos')
for n, _, c in leidos:
    if c != nuevos.get(n, codigo[n]):
        falla('el módulo %s no quedó como se esperaba' % n)
for modulo, bloques, agregado in CAMBIOS:
    vuelta, error = (aplicar if DESHACER else deshacer)(nuevos[modulo], bloques, agregado)
    if error or vuelta != codigo[modulo]:
        falla('%s: al volver atrás no queda como venía (%s)' % (modulo, error or 'distinto'))

with zipfile.ZipFile(DESTINO, 'w') as z:
    for i in infos:
        z.writestr(i, nuevo_vba if i.filename == 'xl/vbaProject.bin' else partes[i.filename])

zout = zipfile.ZipFile(DESTINO)
if [i.filename for i in zout.infolist()] != [i.filename for i in infos]:
    falla('el libro nuevo no tiene las mismas partes')
for i in infos:
    if i.filename != 'xl/vbaProject.bin' and zout.read(i.filename) != partes[i.filename]:
        falla('la parte %s cambió' % i.filename)

print('Listo:', DESTINO + (' (las macros como venían)' if DESHACER else ''))
for modulo, bloques, agregado in CAMBIOS:
    print('  %-24s %d ordenamiento(s)%s' % (modulo, len(bloques), '' if DESHACER else ' por mezcla, %d renglones al final' % len(agregado)))
print('  %d módulos más, iguales; %d partes del libro más, iguales' % (len(codigo) - len(CAMBIOS), len(infos) - 1))
