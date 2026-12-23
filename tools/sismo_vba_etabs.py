#!/usr/bin/env python3
"""
Libro de sismo («1. ANALISIS SISMICO DINAMICO.xlsm»): las macros que hablan con ETABS.

1) IRREGULARIDADES daba «Error 13: No coinciden los tipos · Ocurrio en: Conectar con ETABS»
   aunque la conexion SI funcionaba (los intentos terminaban en «... -> CONECTADO»). Entre la
   conexion y la lectura del modelo solo corre AppRapido, que lee Application.Calculation; y
   Excel da justo ese error (13) al leer o cambiar el modo de calculo cuando la macro arranca
   sin un libro activo, como cuando la lanza otro programa (CadLink, con Excel dentro de su
   ventana). Ahora:
     - AppRapido activa ESTE libro y lee y cambia el modo de calculo con proteccion: si Excel
       no lo deja, la macro sigue sin cambiarlo (y AppNormal no lo restaura);
     - el paso «Preparar Excel» queda marcado: si algo falla ahi, el mensaje lo dice;
     - la hoja IRREGULARIDADES se busca y se crea en ESTE libro, no en el que este activo;
     - el ultimo Activate/Select (poner el cursor en la tabla) ya no puede tirar la macro
       despues de haber llenado la tabla.
   El resto del modulo queda igual.

2) Los espectros a ETABS y SAP2000 desde el libro: modulo nuevo «CadLinkEspectros»
   (tools/vba/CadLinkEspectros.bas) con la macro Mandar_Espectros_ETABS_SAP, y su boton
   «MANDAR ESPECTROS A ETABS Y SAP2000» en la hoja DATOS, abajo de «GENERAR TXT ESPECTROS»
   (esa macro y su boton quedan igual).

Se puede correr otra vez sobre el mismo libro: lo que ya esta hecho no se repite.

Uso: python3 tools/sismo_vba_etabs.py LIBRO.xlsm   (lo cambia en su lugar)
"""
import html
import os
import re
import sys
import zipfile

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
import vba_proyecto  # noqa: E402

MACRO = 'Mandar_Espectros_ETABS_SAP'
MODULO = 'CadLinkEspectros'


def reemplazar(c, viejo, nuevo, veces=1):
    n = c.count(viejo)
    assert n == veces, (viejo[:60], n)
    return c.replace(viejo, nuevo)


def irregularidades(c):
    """El modulo Irregularidades corregido (texto con \\n)."""
    if 'mCalcGuardado' in c:
        return c

    c = reemplazar(c, 'Private mCalcOrig As Long\n',
                   'Private mCalcOrig As Long\n'
                   "' Se pudo leer el modo de calculo (sin libro activo, Excel no lo deja: Error 13).\n"
                   'Private mCalcGuardado As Boolean\n')

    c = reemplazar(c, '''Private Sub AppRapido()
    If Not mEstadoGuardado Then
        mCalcOrig = Application.Calculation
        mEventsOrig = Application.EnableEvents
        mEstadoGuardado = True
    End If
    Application.ScreenUpdating = False
    Application.EnableEvents = False
    On Error Resume Next
    Application.Calculation = xlCalculationManual
    Err.Clear
    On Error GoTo 0
End Sub''', '''Private Sub AppRapido()
    ' Si la macro arranca sin un libro activo (la lanza otro programa, como CadLink), Excel no
    ' deja leer ni cambiar Application.Calculation y da "Error 13: No coinciden los tipos".
    ' Se activa este libro y, si aun asi no se puede, se sigue sin tocar el modo de calculo.
    On Error Resume Next
    ThisWorkbook.Activate
    Err.Clear
    If Not mEstadoGuardado Then
        mCalcGuardado = False
        mCalcOrig = Application.Calculation
        If Err.Number = 0 Then mCalcGuardado = True
        Err.Clear
        mEventsOrig = True
        mEventsOrig = Application.EnableEvents
        Err.Clear
        mEstadoGuardado = True
    End If
    Application.ScreenUpdating = False
    Application.EnableEvents = False
    If mCalcGuardado Then Application.Calculation = xlCalculationManual
    Err.Clear
    On Error GoTo 0
End Sub''')

    c = reemplazar(c, '''    On Error Resume Next
    If mEstadoGuardado Then
        Application.Calculation = mCalcOrig
        Application.EnableEvents = mEventsOrig
    Else
        Application.Calculation = xlCalculationAutomatic
        Application.EnableEvents = True
    End If
    Err.Clear
    On Error GoTo 0
    Application.ScreenUpdating = True
    mEstadoGuardado = False''', '''    On Error Resume Next
    If mEstadoGuardado Then
        If mCalcGuardado Then Application.Calculation = mCalcOrig
        Application.EnableEvents = mEventsOrig
    Else
        Application.Calculation = xlCalculationAutomatic
        Application.EnableEvents = True
    End If
    Err.Clear
    Application.ScreenUpdating = True
    Err.Clear
    On Error GoTo 0
    mEstadoGuardado = False''')

    # El paso entre la conexion y la lectura del modelo (Crear, Actualizar y Diagnostico_Rigidez).
    c = reemplazar(c, '\n    AppRapido\n    If Not LeerDatosETABS(SapModel) Then\n',
                   '\n    mPaso = "Preparar Excel"\n    AppRapido\n    If Not LeerDatosETABS(SapModel) Then\n', veces=3)

    # La hoja: en este libro (el que tiene la macro), no en el activo.
    c = reemplazar(c, '    Set wb = ActiveWorkbook\n    If wb Is Nothing Then Set wb = ThisWorkbook\n',
                   '    Set wb = ThisWorkbook\n')

    # Poner el cursor en la tabla no debe tirar la macro con la tabla ya llena.
    c = reemplazar(c, '''    EscribirDatosETABS ws
    ws.Activate
    ws.Range("B" & FILA_CAPITULO).Select
    AppNormal
''', '''    EscribirDatosETABS ws
    On Error Resume Next
    ws.Activate
    ws.Range("B" & FILA_CAPITULO).Select
    Err.Clear
    On Error GoTo EH
    AppNormal
''')
    return c


def boton_datos(dibujo):
    """El boton de la macro nueva en el dibujo de DATOS, abajo de GENERAR TXT ESPECTROS."""
    if MACRO in dibujo:
        return dibujo
    m = re.search(r'<xdr:from><xdr:col>(\d+)</xdr:col><xdr:colOff>(\d+)</xdr:colOff><xdr:row>(\d+)</xdr:row>'
                  r'<xdr:rowOff>(\d+)</xdr:rowOff></xdr:from><xdr:to><xdr:col>(\d+)</xdr:col><xdr:colOff>(\d+)</xdr:colOff>'
                  r'<xdr:row>(\d+)</xdr:row><xdr:rowOff>(\d+)</xdr:rowOff></xdr:to>(?:(?!</xdr:twoCellAnchor>).)*GENERAR TXT ESPECTROS',
                  dibujo, re.S)
    assert m, 'no se encontro el boton GENERAR TXT ESPECTROS en DATOS'
    c1, x1, f1, y1, c2, x2, f2, y2 = (int(v) for v in m.groups())
    alto = f2 - f1 + 1
    ids = [int(v) for v in re.findall(r'<xdr:cNvPr id="(\d+)"', dibujo)]
    nuevo_id = max(ids + [1]) + 1
    texto = 'MANDAR ESPECTROS A ETABS Y SAP2000'
    ancla = (
        '<xdr:twoCellAnchor>'
        '<xdr:from><xdr:col>%d</xdr:col><xdr:colOff>%d</xdr:colOff><xdr:row>%d</xdr:row><xdr:rowOff>%d</xdr:rowOff></xdr:from>'
        '<xdr:to><xdr:col>%d</xdr:col><xdr:colOff>%d</xdr:colOff><xdr:row>%d</xdr:row><xdr:rowOff>%d</xdr:rowOff></xdr:to>'
        '<xdr:sp macro="[0]!%s" textlink=""><xdr:nvSpPr><xdr:cNvPr id="%d" name="Boton espectros ETABS SAP2000"/><xdr:cNvSpPr/></xdr:nvSpPr>'
        '<xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="1409700" cy="657225"/></a:xfrm><a:prstGeom prst="roundRect"><a:avLst/></a:prstGeom>'
        '<a:solidFill><a:srgbClr val="1F4E79"/></a:solidFill><a:ln w="9525"><a:solidFill><a:srgbClr val="1F4E79"/></a:solidFill></a:ln></xdr:spPr>'
        '<xdr:txBody><a:bodyPr vertOverflow="clip" horzOverflow="clip" wrap="square" lIns="36000" tIns="0" rIns="36000" bIns="0" rtlCol="0" anchor="ctr"/>'
        '<a:lstStyle/><a:p><a:pPr algn="ctr"/><a:r><a:rPr lang="es-MX" sz="1000" b="1"><a:solidFill><a:srgbClr val="FFFFFF"/></a:solidFill>'
        '<a:latin typeface="Aptos Narrow"/></a:rPr><a:t>%s</a:t></a:r></a:p></xdr:txBody></xdr:sp>'
        '<xdr:clientData fPrintsWithSheet="0"/></xdr:twoCellAnchor>'
        % (c1, x1, f1 + alto, y1 + 38100, c2, x2, f2 + alto, y2 + 38100, MACRO, nuevo_id, html.escape(texto)))
    i = dibujo.rindex('</xdr:wsDr>')
    return dibujo[:i] + ancla + dibujo[i:]


def main(ruta):
    z = zipfile.ZipFile(ruta)
    orden = z.namelist()
    partes = {n: z.read(n) for n in orden}
    z.close()

    # ---------------------------------------------------------------- macros
    vba = partes['xl/vbaProject.bin']
    mods = {n: c for n, _, c in vba_proyecto.modulos_de(vba)}
    viejo = mods['Irregularidades'].replace('\r\n', '\n')
    nuevo_irr = irregularidades(viejo)
    codigo_esp = open(os.path.join(AQUI, 'vba', MODULO + '.bas'), encoding='ascii').read().replace('\r\n', '\n')

    cambios = {}
    if nuevo_irr != viejo:
        cambios['Irregularidades'] = nuevo_irr
    agregar = []
    if MODULO in mods:
        if mods[MODULO].replace('\r\n', '\n') != codigo_esp:
            cambios[MODULO] = codigo_esp
    else:
        agregar.append((MODULO, codigo_esp))

    if cambios or agregar:
        nuevo = vba_proyecto.rehacer(vba, cambios, agregar)
        leidos = {n: c for n, _, c in vba_proyecto.modulos_de(nuevo)}
        for n, c in mods.items():
            esperado = cambios.get(n, c).replace('\r\n', '\n').replace('\n', '\r\n')
            assert leidos[n] == esperado, n
        assert leidos[MODULO].replace('\r\n', '\n') == codigo_esp
        partes['xl/vbaProject.bin'] = nuevo

    # ---------------------------------------------------------------- boton en DATOS
    wb = partes['xl/workbook.xml'].decode('utf-8')
    rels = partes['xl/_rels/workbook.xml.rels'].decode('utf-8')
    rid = re.search(r'<sheet [^>]*name="DATOS"[^>]*r:id="([^"]+)"', wb).group(1)
    destino = re.search(r'<Relationship [^>]*Id="%s"[^>]*Target="([^"]+)"' % rid, rels) or \
        re.search(r'<Relationship [^>]*Target="([^"]+)"[^>]*Id="%s"' % rid, rels)
    hoja = 'xl/' + destino.group(1).lstrip('/').replace('xl/', '')
    rels_hoja = partes[hoja.replace('worksheets/', 'worksheets/_rels/') + '.rels'].decode('utf-8')
    dib = re.search(r'Type="[^"]*/drawing" Target="\.\./drawings/([^"]+)"', rels_hoja) or \
        re.search(r'Target="\.\./drawings/([^"]+)" [^>]*Type="[^"]*/drawing"', rels_hoja)
    parte_dib = 'xl/drawings/' + dib.group(1)
    dibujo = partes[parte_dib].decode('utf-8')
    partes[parte_dib] = boton_datos(dibujo).encode('utf-8')

    with zipfile.ZipFile(ruta, 'w', zipfile.ZIP_DEFLATED) as out:
        for n in orden:
            out.writestr(n, partes[n])

    print('Listo:', ruta, '· Irregularidades', 'corregido' if 'Irregularidades' in cambios else 'ya estaba',
          '·', MODULO, 'agregado' if agregar else ('al dia' if MODULO not in cambios else 'actualizado'),
          '· boton en', parte_dib)


if __name__ == '__main__':
    main(sys.argv[1])
