#!/usr/bin/env python3
"""
MODOS DE VIBRACION.xlsm para la memoria de calculo (2.3.3 MODOS DE VIBRAR DE LA ESTRUCTURA).

La hoja MODOS es un formulario completo: conexion con ETABS, botones, la tabla de resultados,
el diagnostico y la grafica animada de la deformada. Su area de impresion era toda la hoja
(A1:O192), y la memoria la ponia entera, achicada. En la memoria solo va la TABLA de
resultados, grande y legible: lo que quepa en una pagina y lo demas en las siguientes, con su
encabezado repetido.

Este script deja, solo en xl/workbook.xml:
  - _xlnm.Print_Area de MODOS = $C$25:$N$129: el titulo «RESULTADOS DEL ANÁLISIS MODAL», el
    encabezado y los renglones de hasta 100 modos (la macro de extraccion oculta los de los
    modos que no se extrajeron, ModConexion: rgTabla.Rows(i).Hidden = (i > nModos)). C y N son
    el margen de la tabla, para que quede centrada;
  - _xlnm.Print_Titles de MODOS = $28:$29: el encabezado (Modo, Periodo, UX...) y el renglon de
    unidades, que Excel y la memoria repiten en cada pagina.

Todo lo demas del libro se copia tal cual (las macros no se tocan: ninguna usa PageSetup).

Uso: python3 tools/modos_memoria.py ORIGEN.xlsm DESTINO.xlsm
"""
import html
import os
import re
import sys
import zipfile

ORIGEN, DESTINO = sys.argv[1], sys.argv[2]
HOJA = 'MODOS'
AREA = '$C$25:$N$129'
TITULOS = '$28:$29'

with zipfile.ZipFile(ORIGEN) as z:
    infos = z.infolist()
    datos = {i.filename: z.read(i.filename) for i in infos}

vba = datos.get('xl/vbaProject.bin')
wb = datos['xl/workbook.xml'].decode('utf-8')
nombres = [html.unescape(m) for m in re.findall(r'<sheet name="([^"]+)"', wb)]
ix = nombres.index(HOJA)
dn = re.search(r'<definedNames>(.*?)</definedNames>', wb, re.S)
assert dn, 'el libro no tiene nombres definidos'
lista = [d for d in re.findall(r'<definedName [^>]*>.*?</definedName>', dn.group(1), re.S)
         if not (re.search(r'name="_xlnm\.Print_(Area|Titles)"', d) and re.search(r'localSheetId="%d"' % ix, d))]
lista.append('<definedName name="_xlnm.Print_Area" localSheetId="%d">%s!%s</definedName>' % (ix, HOJA, AREA))
lista.append('<definedName name="_xlnm.Print_Titles" localSheetId="%d">%s!%s</definedName>' % (ix, HOJA, TITULOS))


def _orden(d):
    # Como los guarda Excel: por nombre (sin distinguir mayusculas) y luego por hoja.
    hs = re.search(r'localSheetId="(\d+)"', d)
    return (re.search(r'name="([^"]+)"', d).group(1).lower(), int(hs.group(1)) if hs else -1)


lista.sort(key=_orden)
datos['xl/workbook.xml'] = (wb[:dn.start(1)] + ''.join(lista) + wb[dn.end(1):]).encode('utf-8')

tmp = DESTINO + '.tmp'
with zipfile.ZipFile(tmp, 'w') as z:
    for i in infos:
        # Con su misma compresion y fecha; el contenido es el mismo salvo workbook.xml.
        z.writestr(i, datos[i.filename])
os.replace(tmp, DESTINO)

with zipfile.ZipFile(DESTINO) as z:
    assert z.read('xl/vbaProject.bin') == vba, 'las macros cambiaron'
    nuevo = z.read('xl/workbook.xml').decode('utf-8')
    assert '%s!%s' % (HOJA, AREA) in nuevo and '%s!%s' % (HOJA, TITULOS) in nuevo
print('Listo:', DESTINO, '· área de impresión', HOJA + '!' + AREA, '· títulos', TITULOS)
