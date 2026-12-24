#!/usr/bin/env python3
"""
Arregla los mensajes de error del modulo «Irregularidades» del libro de sismo.

En sus manejadores de error (EH) se llamaba a AppNormal ANTES del MsgBox, y AppNormal hace
Err.Clear: el mensaje salia siempre «Error 0: En:» y no decia que fallo. Ahora el numero, la
descripcion y el paso se guardan antes de AppNormal, y Actualizar_Valores_ETABS marca sus
pasos (buscar la hoja, conectar con ETABS) para saber donde fallo. El resto del codigo y los
demas modulos quedan igual.

Uso: python3 tools/sismo_vba_errores.py LIBRO.xlsm   (lo cambia en su lugar)
"""
import os
import re
import sys
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vba_proyecto  # noqa: E402

ruta = sys.argv[1]
z = zipfile.ZipFile(ruta)
orden = z.namelist()
partes = {n: z.read(n) for n in orden}
z.close()
vba = partes['xl/vbaProject.bin']
mods = {n: c for n, _, c in vba_proyecto.modulos_de(vba)}
c = mods['Irregularidades'].replace('\r\n', '\n')

if 'nErrEH' not in c:
    # Cada EH: se guarda el error antes de AppNormal.
    c = re.sub(r'\nEH:\n    AppNormal\n    MsgBox "Error " & Err\.Number & ": " & Err\.Description',
               '\nEH:\n    Dim nErrEH As Long, dErrEH As String\n    nErrEH = Err.Number: dErrEH = Err.Description\n'
               '    AppNormal\n    MsgBox "Error " & nErrEH & ": " & dErrEH', c)
    c = c.replace('IIf(Err.Number = 430,', 'IIf(nErrEH = 430,').replace('IIf(Err.Number = 9,', 'IIf(nErrEH = 9,')
    # Pasos de Actualizar_Valores_ETABS antes de leer ETABS.
    c = c.replace('''    On Error GoTo EH

    Set ws = HojaIrregularidad(False)
    If ws Is Nothing Then
        MsgBox "No existe la hoja " & HOJA_PRINCIPAL & "." & vbCrLf & _''', '''    On Error GoTo EH

    mPaso = "Buscar la hoja " & HOJA_PRINCIPAL
    Set ws = HojaIrregularidad(False)
    If ws Is Nothing Then
        MsgBox "No existe la hoja " & HOJA_PRINCIPAL & "." & vbCrLf & _''', 1)
    c = c.replace('''    Set SapModel = ConectarETABS()
    If SapModel Is Nothing Then
        MsgBox "No se encontro una instancia abierta de ETABS."''', '''    mPaso = "Conectar con ETABS"
    Set SapModel = ConectarETABS()
    If SapModel Is Nothing Then
        MsgBox "No se encontro una instancia abierta de ETABS."''', 1)
    c = c.replace('''    Set SapModel = ConectarETABS()
    If SapModel Is Nothing Then
        MsgBox "No se logro conectar con ETABS."''', '''    mPaso = "Conectar con ETABS"
    Set SapModel = ConectarETABS()
    If SapModel Is Nothing Then
        MsgBox "No se logro conectar con ETABS."''', 1)
    assert c.count('nErrEH = Err.Number') >= 4, c.count('nErrEH = Err.Number')

nuevo = vba_proyecto.rehacer(vba, {'Irregularidades': c})
leidos = {n: x for n, _, x in vba_proyecto.modulos_de(nuevo)}
for n, x in mods.items():
    esperado = (c if n == 'Irregularidades' else x).replace('\r\n', '\n').replace('\n', '\r\n')
    assert leidos[n] == esperado, n
partes['xl/vbaProject.bin'] = nuevo
with zipfile.ZipFile(ruta, 'w', zipfile.ZIP_DEFLATED) as out:
    for n in orden:
        out.writestr(n, partes[n])
print('Listo:', ruta, '· manejadores corregidos:', c.count('nErrEH = Err.Number'))
