Attribute VB_Name = "CadLinkDesplazamientos"
'==========================================================================================
' CadLinkDesplazamientos  -  los desplazamientos de los nudos de SERVICIO X, SERVICIO Y, SX_DIN y SY_DIN
'                            leídos de ETABS o de SAP2000, para la hoja DESPLAZAMIENTOS HORIZONTALES
'
' Escrito desde cero para CadLink. Como CadLinkModos, no está en el libro ni se escribe en él: CadLink lo agrega
' EN MEMORIA a las macros de «1. ANALISIS SISMICO DINAMICO» (el libro se reconoce por sus hojas DESPLAZAMIENTOS
' HORIZONTALES y CORTANTE BASAL X y por la macro ETABS_Actualizar_Todo de su módulo DERIVAS) y lo corre con su
' intérprete. Sus botones están en la vista de la hoja, junto a cada tabla (Salida/DesplazamientosHtml), no en la
' hoja: en Excel el libro sigue con los suyos. El archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerDesplazamientosDeEtabs  («Leer desplazamientos de ETABS»)
'   LeerDesplazamientosDeSap2000  («Leer desplazamientos de SAP2000»)
'       Con el modelo abierto y analizado: los nombres de los casos y combinaciones del modelo (LoadCases y
'       RespCombo.GetNameList); los cuatro que se buscan (los de la vista o, por omisión, SERVICIO X, SERVICIO Y,
'       SX_DIN y SY_DIN, con sus variantes: CreateObject("CadLink.Desplazamientos").Buscar); la geometría (los nudos
'       con PointObj.GetNameList y GetCoordCartesian, las barras con FrameObj.GetPoints y las áreas con
'       AreaObj.GetPoints, como la extracción de los modos); y de cada caso, solo él seleccionado para la salida
'       (Results.Setup: SetCaseSelectedForOutput o SetComboSelectedForOutput, según sea caso o combinación),
'       Results.JointDispl del grupo «All» (GroupElm) o, si el programa no lo da, nudo por nudo (ObjectElm).
'       Todo en kN-m (coordenadas en m; CadLink pasa los desplazamientos a mm). Al terminar, pase lo que pase, el
'       programa vuelve a sus unidades y a los casos que tenía seleccionados para la salida.
'       Lo leído va a la parte de CadLink de la copia del libro (DesplazamientosVba), nunca a una celda.
'       Ronda 23: también las secciones de las barras y los espesores de las áreas, para la vista «Extruido»
'       (CadLinkSecciones.LeerSeccionesDelModelo).
'
'   Cualquier falla de la API (un COM que no contesta, «COM target does not implement IDispatch») se atrapa y se
'   dice en el cuadro; el libro se queda como estaba.
'==========================================================================================
Option Explicit

Private Const TITULO_MSG As String = "CadLink - Desplazamientos"
Private Const PROGID_ETABS As String = "CSI.ETABS.API.ETABSObject"
Private Const PROGID_SAP As String = "CSI.SAP2000.API.SapObject"
Private Const KN_M As Long = 6                                   ' eUnits.kN_m_C

' Los casos y combinaciones seleccionados para la salida antes de leer (GuardarSalida / DevolverSalida).
Private sNombres() As String, sEsCombo() As Boolean, sSel() As Boolean, sN As Long, sGuardada As Boolean

'========================================================================== LOS BOTONES
Public Sub LeerDesplazamientosDeEtabs()
    Leer False
End Sub

Public Sub LeerDesplazamientosDeSap2000()
    Leer True
End Sub

'========================================================================== LEER
Private Sub Leer(ByVal deSap As Boolean)
    Dim prog As String, sm As Object, d As Object, prev As Long, lectura As Long, cambie As Boolean
    Dim msg As String, icono As Long, ret As Long, i As Long, k As Long
    Dim nc As Long, casos() As String, nk As Long, combos() As String
    Dim nn As Long, nomPuntos() As String, x As Double, y As Double, z As Double
    Dim nb As Long, nomBarras() As String, p1 As String, p2 As String
    Dim na As Long, nomAreas() As String, npa As Long, ptsA() As String
    Dim roles As Variant, r As String, partes As Variant, nombre As String, esCombo As Boolean, leidos As Long
    Dim nr As Long, ob() As String, el() As String, lc() As String, st() As String, sp() As Double
    Dim u1() As Double, u2() As Double, u3() As Double, g1() As Double, g2() As Double, g3() As Double
    Dim conGrupo As Boolean, ultimoError As String, ver As String, archivo As String, nivel As String, nomProg As String
    Dim hallados(0 To 3) As String
    Dim secc As String

    If deSap Then prog = "SAP2000" Else prog = "ETABS"
    Set d = CreateObject("CadLink.Desplazamientos")

    If Len(d.Hoja) = 0 Then
        MsgBox "Este libro no tiene la hoja DESPLAZAMIENTOS HORIZONTALES.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    Set sm = ElModelo(deSap)
    If sm Is Nothing Then
        MsgBox "No se encontró " & prog & " abierto." & vbCrLf & vbCrLf & _
               "Abre el modelo en " & prog & ", corre el análisis y vuelve a pulsar el botón.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    On Error GoTo Falla
    Application.StatusBar = "Conectado con " & prog & ": revisando el modelo..."

    If Not sm.GetModelIsLocked Then
        msg = "El modelo de " & prog & " no tiene resultados (está desbloqueado): corre el análisis y vuelve a leer."
        icono = vbExclamation
        GoTo Restaurar
    End If

    ' La versión y el archivo, para decirlo y para saber después si el modelo cambió.
    On Error Resume Next
    ver = "": nivel = "": archivo = "": nomProg = ""
    ret = sm.GetProgramInfo(nomProg, ver, nivel)
    If Err.Number <> 0 Then Err.Clear: ver = ""
    archivo = sm.GetModelFilename(True)
    If Err.Number <> 0 Then Err.Clear: archivo = ""
    On Error GoTo Falla

    ' Todo en kN-m (y al final, las unidades de antes).
    prev = sm.GetPresentUnits
    cambie = True
    ret = sm.SetPresentUnits(KN_M)
    lectura = sm.GetPresentUnits
    d.Empezar prog, ver, archivo, prev, lectura

    ' Los casos y combinaciones del modelo, y los cuatro que se buscan.
    On Error Resume Next
    nc = 0: nk = 0
    ret = sm.LoadCases.GetNameList(nc, casos)
    If Err.Number <> 0 Or ret <> 0 Then Err.Clear: nc = 0
    ret = sm.RespCombo.GetNameList(nk, combos)
    If Err.Number <> 0 Or ret <> 0 Then Err.Clear: nk = 0
    On Error GoTo Falla
    If nc > 0 And nk > 0 Then
        d.Lista casos, combos
    ElseIf nc > 0 Then
        d.Lista casos, Empty
    ElseIf nk > 0 Then
        d.Lista Empty, combos
    Else
        d.Lista Empty, Empty
    End If

    roles = Array("servicio-x", "servicio-y", "colapso-x", "colapso-y")
    k = 0
    For i = 0 To 3
        hallados(i) = d.Buscar(CStr(roles(i)))
        If Len(hallados(i)) > 0 Then k = k + 1
    Next i

    If k = 0 Then
        msg = "En el modelo de " & prog & " no está ninguno de los cuatro casos:" & vbCrLf & d.Faltan & vbCrLf & vbCrLf & _
              "Escribe en la vista el nombre que tienen en tu modelo y vuelve a leer. No se guardó nada."
        icono = vbExclamation
        GoTo Restaurar
    End If

    ' La geometría: nudos, barras y áreas.
    Application.StatusBar = prog & ": leyendo los nudos..."
    nn = 0
    ret = sm.PointObj.GetNameList(nn, nomPuntos)
    If nn = 0 Then
        msg = prog & " no devolvió ningún nudo del modelo. No se guardó nada."
        icono = vbExclamation
        GoTo Restaurar
    End If
    For i = 0 To nn - 1
        x = 0: y = 0: z = 0
        ret = sm.PointObj.GetCoordCartesian(nomPuntos(LBound(nomPuntos) + i), x, y, z)
        d.Nudo nomPuntos(LBound(nomPuntos) + i), x, y, z
    Next i

    Application.StatusBar = prog & ": leyendo las barras y las áreas..."
    nb = 0
    On Error Resume Next
    ret = sm.FrameObj.GetNameList(nb, nomBarras)
    If Err.Number <> 0 Then Err.Clear: nb = 0
    On Error GoTo Falla
    For i = 0 To nb - 1
        p1 = "": p2 = ""
        ret = sm.FrameObj.GetPoints(nomBarras(LBound(nomBarras) + i), p1, p2)
        d.Barra p1, p2
    Next i

    na = 0
    On Error Resume Next
    ret = sm.AreaObj.GetNameList(na, nomAreas)
    If Err.Number <> 0 Then Err.Clear: na = 0
    On Error GoTo Falla
    For i = 0 To na - 1
        npa = 0
        ret = sm.AreaObj.GetPoints(nomAreas(LBound(nomAreas) + i), npa, ptsA)
        If npa >= 3 Then d.Area npa, ptsA
    Next i

    ' Los desplazamientos de cada caso, con solo él seleccionado para la salida.
    GuardarSalida sm
    conGrupo = True
    For i = 0 To 3
        If Len(hallados(i)) > 0 Then
            partes = Split(hallados(i), "|", 2)
            esCombo = (partes(0) = "combo")
            nombre = partes(1)
            Application.StatusBar = prog & ": desplazamientos de «" & nombre & "»..."
            ret = sm.Results.Setup.DeselectAllCasesAndCombosForOutput
            If esCombo Then
                ret = sm.Results.Setup.SetComboSelectedForOutput(nombre, True)
            Else
                ret = sm.Results.Setup.SetCaseSelectedForOutput(nombre, True)
            End If

            d.EmpezarCaso CStr(roles(i)), nombre, esCombo
            nr = 0
            If conGrupo Then
                On Error Resume Next
                ret = sm.Results.JointDispl("All", 2, nr, ob, el, lc, st, sp, u1, u2, u3, g1, g2, g3)
                If Err.Number <> 0 Then ultimoError = Err.Description: Err.Clear: ret = -1
                On Error GoTo Falla
                If ret = 0 And nr > 0 Then
                    d.Agregar nr, ob, el, lc, st, u1, u2, u3, g3
                Else
                    conGrupo = False
                End If
            End If
            If Not conGrupo Then
                ' Sin el grupo «All»: nudo por nudo.
                For k = 0 To nn - 1
                    nr = 0
                    On Error Resume Next
                    ret = sm.Results.JointDispl(nomPuntos(LBound(nomPuntos) + k), 0, nr, ob, el, lc, st, sp, u1, u2, u3, g1, g2, g3)
                    If Err.Number <> 0 Then ultimoError = Err.Description: Err.Clear: ret = -1
                    On Error GoTo Falla
                    If ret = 0 And nr > 0 Then d.Agregar nr, ob, el, lc, st, u1, u2, u3, g3
                    If k Mod 500 = 499 Then Application.StatusBar = prog & ": desplazamientos de «" & nombre & "», nudo " & (k + 1) & " de " & nn & "..."
                Next k
            End If
            If d.TerminarCaso() > 0 Then leidos = leidos + 1
        End If
    Next i

    If leidos = 0 Then
        msg = prog & " no devolvió desplazamientos de ninguno de los casos (¿está corrido el análisis?)." & _
              IIf(Len(ultimoError) > 0, vbCrLf & "Lo último que dijo " & prog & ": " & ultimoError, "") & vbCrLf & "No se guardó nada."
        icono = vbExclamation
        GoTo Restaurar
    End If

    ' Ronda 23: las secciones de las barras y los espesores de las áreas, para la vista «Extruido» (CadLinkSecciones).
    Application.StatusBar = prog & ": leyendo las secciones..."
    secc = CadLinkSecciones.LeerSeccionesDelModelo(sm, prog, ver, lectura)

    msg = d.Guardar()
    If Len(secc) > 0 Then msg = msg & vbCrLf & vbCrLf & "Para la vista «Extruido»: " & secc & "."
    icono = vbInformation

Restaurar:
    On Error Resume Next
    DevolverSalida sm
    If cambie Then ret = sm.SetPresentUnits(prev)
    Err.Clear
    On Error GoTo 0
    Application.StatusBar = False
    Set sm = Nothing
    MsgBox msg, icono, TITULO_MSG
    Exit Sub

Falla:
    msg = "No se pudieron leer los desplazamientos de " & prog & ": " & Err.Description & vbCrLf & vbCrLf & _
          "El libro se quedó como estaba. Revisa que " & prog & " esté abierto, con el modelo analizado y sin cuadros de diálogo abiertos."
    icono = vbCritical
    Resume Restaurar
End Sub

'========================================================================== APOYO

' El SapModel del programa abierto, o Nothing: GetObject y, si no responde, el Helper de su API (en CadLink los dos
' recorren la secuencia de conexión completa, con el modo ETABS 21 / ETABS 22+ de la App).
Private Function ElModelo(ByVal deSap As Boolean) As Object
    Dim app As Object, sm As Object, progid As String, helper As String

    If deSap Then
        progid = PROGID_SAP: helper = "SAP2000v1.Helper"
    Else
        progid = PROGID_ETABS: helper = "ETABSv1.Helper"
    End If

    On Error Resume Next
    Set app = GetObject(, progid)
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    If app Is Nothing Then
        Set app = CreateObject(helper).GetObject(progid)
        If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    End If
    If Not app Is Nothing Then
        Set sm = app.SapModel
        If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    End If
    On Error GoTo 0
    Set ElModelo = sm
End Function

' Qué casos y combinaciones tiene el programa seleccionados para los resultados, para dejarlos igual al terminar.
Private Sub GuardarSalida(sm As Object)
    Dim nk As Long, combos() As String, nc As Long, casos() As String, i As Long, ret As Long, sel As Boolean

    sN = 0
    sGuardada = False
    On Error Resume Next
    ret = sm.LoadCases.GetNameList(nc, casos)
    If Err.Number <> 0 Or ret <> 0 Then nc = 0
    Err.Clear
    ret = sm.RespCombo.GetNameList(nk, combos)
    If Err.Number <> 0 Or ret <> 0 Then nk = 0
    Err.Clear
    If nc + nk = 0 Then Exit Sub
    ReDim sNombres(1 To nc + nk): ReDim sEsCombo(1 To nc + nk): ReDim sSel(1 To nc + nk)
    For i = 0 To nc - 1
        sel = False
        ret = -1
        ret = sm.Results.Setup.GetCaseSelectedForOutput(casos(i), sel)
        If Err.Number <> 0 Or ret <> 0 Then Err.Clear: Exit Sub
        sN = sN + 1: sNombres(sN) = casos(i): sEsCombo(sN) = False: sSel(sN) = sel
    Next i
    For i = 0 To nk - 1
        sel = False
        ret = -1
        ret = sm.Results.Setup.GetComboSelectedForOutput(combos(i), sel)
        If Err.Number <> 0 Or ret <> 0 Then Err.Clear: Exit Sub
        sN = sN + 1: sNombres(sN) = combos(i): sEsCombo(sN) = True: sSel(sN) = sel
    Next i
    sGuardada = True
    On Error GoTo 0
End Sub

Private Sub DevolverSalida(sm As Object)
    Dim i As Long, ret As Long
    If Not sGuardada Then Exit Sub
    On Error Resume Next
    ret = sm.Results.Setup.DeselectAllCasesAndCombosForOutput
    For i = 1 To sN
        If sSel(i) Then
            If sEsCombo(i) Then ret = sm.Results.Setup.SetComboSelectedForOutput(sNombres(i), True) Else ret = sm.Results.Setup.SetCaseSelectedForOutput(sNombres(i), True)
        End If
    Next i
    Err.Clear
    On Error GoTo 0
    sGuardada = False
End Sub
