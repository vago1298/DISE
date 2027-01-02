#!/usr/bin/env python3
"""
«Quitar renglones en blanco» de «6. Cadenas y Castillos.xlsm»: pone en el libro el código de tools/vba/Castillos.bas
(el módulo Castillos), con la macro QuitarRenglonesEnBlanco nueva. Es una de las dos excepciones a «DEJA LAS MACROS
INTACTAS TODAS» de la ronda 7: el usuario la pidió («en la parte de castillos el botón que dice quitar blancos debe
quitar los que no tengan t y h aunque sí tenga ID; si no tiene espesor ni altura, quítalos»). La macro es de CadLink
(commit 3acac0a: tools/formato_cadenas_castillos.py armó el libro con este .bas).

LO QUE CAMBIA (nada más):
  - QuitarRenglonesEnBlanco quita de las dos tablas los renglones sin ID (como antes) y además los que no tienen ni t
    ni h (C y D de la tabla 1) aunque tengan ID; un renglón con t o con h se queda. Deja al menos uno, como antes;
  - dos constantes para esas columnas (COL_T y COL_H) en las declaraciones del módulo.
Los demás procedimientos del módulo (AgregarK, AgregarCC, AgregarCD, AgregarCI, Agregar, Insertar, CopiarDatos,
BorrarDatos, Altos, Fila, Hoja, Tablas y Numero) quedan con su código tal cual, y los otros módulos (ThisWorkbook,
Hoja1) y las demás partes del .xlsm (hojas, botones, estilos...), byte por byte: solo cambia xl/vbaProject.bin. El
proyecto de VBA se vuelve a armar con su código (vba_proyecto.rehacer, como lo hacen tools/muros_memoria.py y
tools/muros_grupo_a.py): sin código compilado, que Excel vuelve a hacer al abrir el libro.

EL .bas Y EL LIBRO. Tienen el mismo código. Se guardan distinto: el .bas va en UTF-8 con fin de renglón LF, como los
demás .bas del repositorio, y VBA lo guarda en el libro en cp1252 con CRLF (vba_proyecto convierte al armar). Por eso
un cmp o un diff de los dos archivos sale distinto desde el primer renglón aunque el código sea el mismo; se
comparan con los fines de renglón iguales.

Antes de escribir se comprueba que el módulo del libro sea el de antes (con la macro de antes y todo lo demás igual
al .bas); si ya tiene el código del .bas, o es otra versión, se detiene sin escribir nada. Después se vuelve a leer
el proyecto nuevo.

Uso: python3 tools/castillos_quitar_blancos.py ORIGEN.xlsm DESTINO.xlsm
"""
import os
import re
import sys
import zipfile

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
import vba_proyecto  # noqa: E402

if len(sys.argv) != 3:
    sys.exit('Uso: python3 tools/castillos_quitar_blancos.py ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('castillos_quitar_blancos: DESTINO tiene que ser otro archivo (el original se queda como está).')

MODULO = 'Castillos'
MACRO = 'QuitarRenglonesEnBlanco'
CONSTANTES = ["Private Const COL_T As Long = 3       ' C: t (cm) de la tabla 1",
              "Private Const COL_H As Long = 4       ' D: h (cm) de la tabla 1"]


def falla(msg):
    sys.exit('castillos_quitar_blancos: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


def renglones(codigo):
    return codigo.replace('\r\n', '\n').split('\n')


def partes_del_modulo(lineas):
    """El módulo en pedazos: las declaraciones y cada procedimiento con los comentarios de arriba, {nombre: [renglones]}."""
    res, actual, nombre, pendientes = {'(declaraciones)': []}, '(declaraciones)', None, []
    for linea in lineas:
        m = re.match(r'(?:Public |Private )?(?:Sub|Function) (\w+)', linea)
        if m:
            nombre = m.group(1)
            # Los comentarios y blancos de justo arriba son del procedimiento.
            k = len(res[actual])
            while k > 0 and (res[actual][k - 1].startswith("'") or res[actual][k - 1].strip() == ''):
                k -= 1
            pendientes, res[actual] = res[actual][k:], res[actual][:k]
            actual = nombre
            res[actual] = pendientes + [linea]
            continue
        res[actual].append(linea)
    return res


nuevo_codigo = open(os.path.join(AQUI, 'vba', 'Castillos.bas'), encoding='utf-8').read()

zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
if 'xl/vbaProject.bin' not in partes:
    falla('no tiene macros (xl/vbaProject.bin)')
vba = partes['xl/vbaProject.bin']
modulos = vba_proyecto.modulos_de(vba)
codigo = {n: c for n, _, c in modulos}
if MODULO not in codigo:
    falla('no está el módulo %s' % MODULO)

viejo, nuevo = renglones(codigo[MODULO]), renglones(nuevo_codigo)
if viejo == nuevo:
    falla('el módulo %s ya tiene el código de tools/vba/Castillos.bas (ya está cambiado)' % MODULO)

# Lo que se espera: los mismos procedimientos, iguales salvo QuitarRenglonesEnBlanco, y las declaraciones con las
# dos constantes nuevas.
pv, pn = partes_del_modulo(viejo), partes_del_modulo(nuevo)
if list(pv) != list(pn):
    falla('el módulo del libro no tiene los mismos procedimientos que el .bas:\n  libro: %s\n  .bas:  %s' % (list(pv), list(pn)))
distintos = [p for p in pv if pv[p] != pn[p]]
if sorted(distintos) != sorted(['(declaraciones)', MACRO]):
    falla('cambiarían otros procedimientos además de %s: %s' % (MACRO, ', '.join(distintos)))
if [x for x in pn['(declaraciones)'] if x not in CONSTANTES] != pv['(declaraciones)'] or not all(c in pn['(declaraciones)'] for c in CONSTANTES):
    falla('las declaraciones del módulo cambiarían en algo más que las constantes COL_T y COL_H')
if 'Len(Trim$(h.Cells(r, COL_ID).Text)) = 0 Then' not in '\n'.join(pv[MACRO]):
    falla('la macro %s del libro no es la de antes (la que quitaba solo los renglones sin ID)' % MACRO)

nuevo_vba = vba_proyecto.rehacer(vba, {MODULO: nuevo_codigo})

# Se comprueba: el proyecto nuevo se lee con los mismos módulos, en el mismo orden; Castillos con el código del .bas y
# los demás iguales.
leidos = vba_proyecto.modulos_de(nuevo_vba)
if [(n, d) for n, d, _ in leidos] != [(n, d) for n, d, _ in modulos]:
    falla('el proyecto nuevo no tiene los mismos módulos')
for n, _, c in leidos:
    esperado = '\r\n'.join(nuevo) if n == MODULO else codigo[n]
    if c != esperado:
        falla('el módulo %s no quedó como se esperaba' % n)

# El libro nuevo: las mismas partes, en el mismo orden y con los mismos datos de cada una (fecha, compresión); solo
# xl/vbaProject.bin es otro.
with zipfile.ZipFile(DESTINO, 'w') as z:
    for i in infos:
        z.writestr(i, nuevo_vba if i.filename == 'xl/vbaProject.bin' else partes[i.filename])

zout = zipfile.ZipFile(DESTINO)
if [i.filename for i in zout.infolist()] != [i.filename for i in infos]:
    falla('el libro nuevo no tiene las mismas partes')
for i in infos:
    if i.filename != 'xl/vbaProject.bin' and zout.read(i.filename) != partes[i.filename]:
        falla('la parte %s cambió' % i.filename)

print('Listo:', DESTINO)
print('  %s.%s: quita también los renglones con ID sin t ni h; las constantes COL_T y COL_H' % (MODULO, MACRO))
print('  %d procedimientos más del módulo, iguales; %d módulos más, iguales; %d partes del libro más, iguales'
      % (len(pv) - 2, len(modulos) - 1, len(infos) - 1))
