#!/usr/bin/env python3
"""
El texto del primer botón de la hoja IRREGULARIDADES de «1. ANALISIS SISMICO DINAMICO.xlsm». YA SE APLICÓ al libro
de client/src/CadLink.App/Plantillas/Hojas en la ronda 10, con el permiso del usuario:

    «en el caso de irregularidades cambia el nombre del primer boton, en vez de irregularidades ponle OBTENCIÓN DE
    IRREGULARIDADES y el segundo esta bien asi, que sea tanto en excel como cadlink»

El botón es un control de formulario (Button 1, macro Crear_Y_Llenar_Desde_ETABS) y su texto está dos veces en el
archivo: en el dibujo VML de la hoja (lo que pinta Excel, <v:textbox>) y en el dibujo DrawingML (<a:t>, lo que lee
también CadLink, Excel/BotonesMacro.cs). Se cambian los dos. Con el texto nuevo el botón ocupa dos renglones, así
que se le da más alto (27 pt → 40.5 pt; el renglón 1 de la hoja mide 55.5 pt, así que sigue dentro de él) en los
dos dibujos: el estilo y el Anchor del VML (en pixeles) y el <xdr:to> del DrawingML (en EMU). El ancho y el lugar
no cambian. El segundo botón («ACTUALIZAR VALORES DE IRREGULARIDADES»), las macros y todo lo demás del libro se
quedan byte por byte (se comprueba al final). La hoja oculta IRREG_RESPALDO no se toca: la macro la vuelve a
hacer como copia de IRREGULARIDADES cada vez que corre, con el texto nuevo.

Antes de cambiar se comprueba que cada pedazo sea el que se espera; si no (ya está cambiado o es otra versión
del libro), se detiene sin escribir nada.

Uso: python3 tools/sismo_boton_irregularidades.py ORIGEN.xlsm DESTINO.xlsm
     python3 tools/sismo_boton_irregularidades.py --deshacer ORIGEN.xlsm DESTINO.xlsm   (lo contrario)
"""
import html
import os
import posixpath
import re
import sys
import zipfile

ARGS = [a for a in sys.argv[1:] if a != '--deshacer']
DESHACER = len(ARGS) < len(sys.argv) - 1
if len(ARGS) != 2:
    sys.exit('Uso: python3 tools/sismo_boton_irregularidades.py [--deshacer] ORIGEN.xlsm DESTINO.xlsm')
ORIGEN, DESTINO = ARGS
if os.path.abspath(ORIGEN) == os.path.abspath(DESTINO):
    sys.exit('sismo_boton_irregularidades: DESTINO tiene que ser otro archivo (el original se queda como está).')

HOJA = 'IRREGULARIDADES'
MACRO = 'Crear_Y_Llenar_Desde_ETABS'
TEXTO_VIEJO = 'IRREGULARIDADES'
TEXTO_NUEVO = 'OBTENCIÓN DE IRREGULARIDADES'

# (viejo, nuevo) en el VML: el texto, el alto del estilo y el Anchor (columna, px, renglón, px ×2: el último es
# el pixel de abajo dentro del renglón 1; 27 pt = 36 px, 40.5 pt = 54 px, desde el pixel 5).
VML = [
    ('<b>' + TEXTO_VIEJO + '</b>', '<b>' + TEXTO_NUEVO + '</b>'),
    ('width:101.25pt;height:27pt;', 'width:101.25pt;height:40.5pt;'),
    ('12, 75, 0, 5, 14, 50, 0, 41</x:Anchor>', '12, 75, 0, 5, 14, 50, 0, 59</x:Anchor>'),
]
# En el DrawingML: el texto y el borde de abajo (47 625 + 40.5 pt × 12 700 EMU = 561 975).
DML = [
    ('<a:t>' + TEXTO_VIEJO + '</a:t>', '<a:t>' + TEXTO_NUEVO + '</a:t>'),
    ('<xdr:to><xdr:col>14</xdr:col><xdr:colOff>476250</xdr:colOff><xdr:row>0</xdr:row><xdr:rowOff>390525</xdr:rowOff></xdr:to>',
     '<xdr:to><xdr:col>14</xdr:col><xdr:colOff>476250</xdr:colOff><xdr:row>0</xdr:row><xdr:rowOff>561975</xdr:rowOff></xdr:to>'),
]
if DESHACER:
    VML = [(b, a) for a, b in VML]
    DML = [(b, a) for a, b in DML]


def falla(msg):
    sys.exit('sismo_boton_irregularidades: ' + msg + '\nEl libro no es la versión que espera este script; no se escribió nada.')


zin = zipfile.ZipFile(ORIGEN)
infos = zin.infolist()
partes = {i.filename: zin.read(i.filename) for i in infos}


def destino(base, target):
    return posixpath.normpath(posixpath.join(posixpath.dirname(base), target)) if not target.startswith('/') else target.lstrip('/')


def rels(parte):
    r = posixpath.join(posixpath.dirname(parte), '_rels', posixpath.basename(parte) + '.rels')
    x = partes.get(r, b'').decode('utf-8')
    res = {}
    for m in re.finditer(r'<Relationship\b[^>]*>', x):
        t = m.group(0)
        res[re.search(r'Id="([^"]+)"', t).group(1)] = (re.search(r'Type="([^"]+)"', t).group(1), destino(parte, re.search(r'Target="([^"]+)"', t).group(1)))
    return res


# La parte de la hoja y sus dos dibujos, por las relaciones (no por el número del archivo).
wb = partes['xl/workbook.xml'].decode('utf-8')
hoja = None
for m in re.finditer(r'<sheet\b[^>]*>', wb):
    if html.unescape(re.search(r'name="([^"]*)"', m.group(0)).group(1)) == HOJA:
        hoja = rels('xl/workbook.xml')[re.search(r'r:id="([^"]+)"', m.group(0)).group(1)][1]
if hoja is None:
    falla('no tiene la hoja ' + HOJA)
de_la_hoja = rels(hoja).values()
vml = [p for t, p in de_la_hoja if t.endswith('/vmlDrawing')]
dml = [p for t, p in de_la_hoja if t.endswith('/drawing')]
if len(vml) != 1 or len(dml) != 1:
    falla('la hoja %s no tiene un dibujo VML y uno DrawingML (%s, %s)' % (HOJA, vml, dml))
vml, dml = vml[0], dml[0]


def cambiar(parte, cambios, debe_tener):
    x = partes[parte].decode('utf-8')
    if debe_tener not in x:
        falla('%s no tiene el botón de la macro %s' % (parte, MACRO))
    for viejo, nuevo in cambios:
        if x.count(viejo) != 1:
            hecho = x.count(nuevo) == 1
            falla('%s: %s «%s»' % (parte, ('ya está como venía' if DESHACER else 'ya está cambiado') if hecho else 'no se encontró una sola vez', viejo))
        x = x.replace(viejo, nuevo)
    return x.encode('utf-8')


# El VML: solo dentro del <v:shape> del botón de la macro (el segundo botón no se toca).
x = partes[vml].decode('utf-8')
formas = list(re.finditer(r'<v:shape\b.*?</v:shape>', x, re.S))
del_boton = [f for f in formas if '<x:FmlaMacro>[0]!' + MACRO + '</x:FmlaMacro>' in f.group(0)]
if len(del_boton) != 1:
    falla('%s no tiene un solo botón con la macro %s' % (vml, MACRO))
f = del_boton[0]
forma = f.group(0)
for viejo, nuevo in VML:
    if forma.count(viejo) != 1:
        falla('%s: el botón no tiene una sola vez «%s»%s' % (vml, viejo, ' (ya está cambiado)' if forma.count(nuevo) == 1 else ''))
    forma = forma.replace(viejo, nuevo)
nuevo_vml = (x[:f.start()] + forma + x[f.end():]).encode('utf-8')

# El DrawingML: el <xdr:twoCellAnchor> que lleva el mismo id del control (spid del VML).
spid = re.search(r'<v:shape id="_x0000_s(\d+)"', f.group(0)).group(1)
x = partes[dml].decode('utf-8')
anclas = [a for a in re.finditer(r'<xdr:twoCellAnchor\b.*?</xdr:twoCellAnchor>', x, re.S) if 'id="%s"' % spid in a.group(0)]
if len(anclas) != 1:
    falla('%s no tiene el dibujo del control %s' % (dml, spid))
a = anclas[0]
ancla = a.group(0)
for viejo, nuevo in DML:
    if ancla.count(viejo) != 1:
        falla('%s: el control %s no tiene una sola vez «%s»%s' % (dml, spid, viejo, ' (ya está cambiado)' if ancla.count(nuevo) == 1 else ''))
    ancla = ancla.replace(viejo, nuevo)
nuevo_dml = (x[:a.start()] + ancla + x[a.end():]).encode('utf-8')

nuevas = {vml: nuevo_vml, dml: nuevo_dml}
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
print('  hoja %s, botón de %s: «%s» (%s y %s)' % (HOJA, MACRO, TEXTO_VIEJO if DESHACER else TEXTO_NUEVO, vml, dml))
print('  %d partes del libro más, iguales (también xl/vbaProject.bin)' % (len(infos) - 2))
