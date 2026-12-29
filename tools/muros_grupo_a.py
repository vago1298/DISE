#!/usr/bin/env python3
"""
La «CARGA MAX» del grupo A en las macros de «Rev. Muros.Mampo.xlsm». YA SE APLICÓ al libro de
client/src/CadLink.App/Plantillas/Hojas en la ronda 7, con el permiso del usuario (a «¿Me das permiso de cambiar
"1.4 CARGA MAX" por "1.5 CARGA MAX" en las macros M2, M4 y M8?» contestó «sí haz el cambio»): es una de las dos
excepciones a «DEJA LAS MACROS INTACTAS TODAS» de esa ronda. Sirve todavía para las copias de antes del libro (las
que ya estaban en una memoria) y, con --deshacer, para hacer una copia con las macros como venían (la prueba del
aviso del grupo A de CadLinkMampo.bas, tools/prueba-macros-etabs/Mampo.cs).

LO QUE DIJO EL USUARIO: «Es 1.5 CARGA MAX para grupo A y 1.4 CARGA MAX para grupo B». El PANEL ya lo dice
(E7 y E9: «1.5CM+1.7CVMAX, 1.5 CARGA MAX»; E8 y E10: «1.3CM+1.5CVMAX, 1.4 CARGA MAX»), pero las macros del
grupo A toman la del grupo B:
  - M2_ElemMeca_DIN_A (ExportarElemMecanicosA, botón 3 «DINÁMICO GRUPO A»), renglón 15:
        combos(1) = "1.4 CARGA MAX"
  - M4_ElemMeca_EST_A (ExportarElemMecanicosESTA, botón 3 «ESTÁTICO GRUPO A»), renglón 15: lo mismo;
  - M8_ElemMeca_Antepechos (AgregarAntepechos: los antepechos de los botones 3 y el 3b), renglón 95, la
    misma para los dos grupos:
        combos(1) = "1.4 CARGA MAX"
Las macros seleccionan sus cuatro combinaciones para la salida y saltan sin aviso las que el modelo no
tiene (M2, renglones 106 a 112); combos(1) entra en los máximos de P, V2 y M3 (dictCrit) y en el encabezado
de ELEM. MECA. (B2: «Combos: …»). Con un modelo del grupo A («1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX»),
«1.5 CARGA MAX» no se lee nunca; si el modelo tiene además «1.4 CARGA MAX», esa entra en los máximos.

LO QUE CAMBIA (nada más):
  - M2 y M4, renglón 15:  combos(1) = "1.5 CARGA MAX"
  - M8, renglón 95:       If grupo = "GRUPO A" Then combos(1) = "1.5 CARGA MAX" Else combos(1) = "1.4 CARGA MAX"
    (un solo renglón: los demás no se mueven; «grupo» lo pone el If de arriba, renglones 90 a 94).
Los grupos B (M3 y M5) ya toman «1.4 CARGA MAX» y no se tocan. Los demás módulos quedan con su código tal
cual, y las demás partes del .xlsm (hojas, botones, estilos...) byte por byte: solo cambia
xl/vbaProject.bin. El proyecto de VBA se vuelve a armar con su código (vba_proyecto.rehacer, como lo hace
tools/muros_memoria.py): sin su código compilado, que Excel vuelve a hacer al abrir el libro; se conservan
las referencias (ETABSv1...), el PROJECT y los nombres.

Antes de cambiar se comprueba que cada renglón sea el que se espera (y que sea del grupo A); si no (el libro
ya está corregido o es otra versión), se detiene sin escribir nada. Después se vuelve a leer el proyecto
nuevo: los tres módulos tienen que diferir del original solo en esos renglones y los demás ser iguales.

CadLink (LEER TODO DE ETABS, CadLinkMampo.bas) se da cuenta solo: lee en el encabezado de ELEM. MECA. qué
«CARGA MAX» tomó la macro, y el aviso del grupo A deja de salir con el libro corregido.

Uso: python3 tools/muros_grupo_a.py ORIGEN.xlsm DESTINO.xlsm
     python3 tools/muros_grupo_a.py --deshacer ORIGEN.xlsm DESTINO.xlsm   (lo contrario: las macros como venían)
"""
import os
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ARGS = [a for a in sys.argv[1:] if a != '--deshacer']
DESHACER = len(ARGS) < len(sys.argv) - 1
if len(ARGS) != 2:
    sys.exit('Uso: python3 tools/muros_grupo_a.py [--deshacer] ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = ARGS
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('muros_grupo_a: DESTINO tiene que ser otro archivo (el original se queda como está).')

GRUPO_A = '    combos(0) = "1.5 CM + 1.7 CVMAX"'
VIEJO = '    combos(1) = "1.4 CARGA MAX"'

# (módulo, renglón contando desde 1 como el editor de VBA, el renglón que tiene que estar, el nuevo,
#  y un renglón de antes que dice que es del grupo A: (renglón, texto)).
CAMBIOS = [
    ('M2_ElemMeca_DIN_A', 15, VIEJO, '    combos(1) = "1.5 CARGA MAX"', (14, GRUPO_A)),
    ('M4_ElemMeca_EST_A', 15, VIEJO, '    combos(1) = "1.5 CARGA MAX"', (14, GRUPO_A)),
    ('M8_ElemMeca_Antepechos', 95, VIEJO,
     '    If grupo = "GRUPO A" Then combos(1) = "1.5 CARGA MAX" Else combos(1) = "1.4 CARGA MAX"',
     (93, '        combos(0) = "1.5 CM + 1.7 CVMAX": grupo = "GRUPO A"')),
]


def falla(msg):
    sys.exit('muros_grupo_a: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}
if 'xl/vbaProject.bin' not in partes:
    falla('no tiene macros (xl/vbaProject.bin)')
vba = partes['xl/vbaProject.bin']
codigo = {n: c for n, _, c in vba_proyecto.modulos_de(vba)}

# Con --deshacer, al revés: de lo corregido a como venía.
if DESHACER:
    CAMBIOS = [(m, r, nuevo, viejo, g) for m, r, viejo, nuevo, g in CAMBIOS]

nuevos = {}
for modulo, renglon, viejo, nuevo, (r_grupo, t_grupo) in CAMBIOS:
    if modulo not in codigo:
        falla('no está el módulo %s' % modulo)
    lineas = codigo[modulo].split('\r\n')
    if len(lineas) < renglon or lineas[renglon - 1] != viejo:
        actual = lineas[renglon - 1] if len(lineas) >= renglon else '(no hay)'
        hecho = actual == nuevo
        falla('%s, renglón %d: %s.\n  está:     %s\n  esperado: %s'
              % (modulo, renglon, ('ya está como venía' if DESHACER else 'ya está corregido') if hecho else 'no es el esperado', actual, viejo))
    if lineas[r_grupo - 1] != t_grupo:
        falla('%s, renglón %d: no es el del grupo A.\n  está:     %s\n  esperado: %s' % (modulo, r_grupo, lineas[r_grupo - 1], t_grupo))
    lineas[renglon - 1] = nuevo
    nuevos[modulo] = '\r\n'.join(lineas)

nuevo_vba = vba_proyecto.rehacer(vba, nuevos)

# Se comprueba: el proyecto nuevo se lee con los mismos módulos, en el mismo orden; los tres cambiados
# difieren solo en su renglón, y los demás son iguales.
leidos = vba_proyecto.modulos_de(nuevo_vba)
if [n for n, _, _ in leidos] != list(codigo):
    falla('el proyecto nuevo no tiene los mismos módulos')
for n, _, c in leidos:
    esperado = nuevos.get(n, codigo[n])
    if c != esperado:
        falla('el módulo %s no quedó como se esperaba' % n)
for modulo, renglon, viejo, nuevo, _ in CAMBIOS:
    a, b = codigo[modulo].split('\r\n'), dict((n, c) for n, _, c in leidos)[modulo].split('\r\n')
    distintos = [k + 1 for k in range(max(len(a), len(b))) if k >= len(a) or k >= len(b) or a[k] != b[k]]
    if distintos != [renglon]:
        falla('%s cambió en los renglones %s (solo debía cambiar el %d)' % (modulo, distintos, renglon))

# El libro nuevo: las mismas partes, en el mismo orden y con los mismos datos de cada una (fecha,
# compresión); solo xl/vbaProject.bin es otro.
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
for modulo, renglon, viejo, nuevo, _ in CAMBIOS:
    print('  %-24s renglón %3d: %s' % (modulo, renglon, nuevo.strip()))
print('  %d módulos más, iguales; %d partes del libro más, iguales' % (len(codigo) - len(CAMBIOS), len(infos) - 1))
