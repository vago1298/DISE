Attribute VB_Name = "CadLinkCargas"
'==========================================================================================
' CadLinkCargas  -  «SINCRONIZAR CON ETABS» del análisis de cargas de las NTC 2023: los Shell Uniform Load Sets de ETABS
'                   con las cargas de cada sistema de piso del libro
'
' Escrito para CadLink (ronda 28). Como CadLinkLosas, no está en el libro ni se escribe en él: CadLink lo agrega EN MEMORIA a
' «2. ANALISIS DE CARGAS - NTC 2023.xlsx» (un .xlsx sin macros, que se reconoce por sus hojas LOSAS y RESUMEN y sus nombres
' CARGAS_NTC2023 y CM_ENTREPISO) y lo corre con su intérprete. Su botón va en la hoja RESUMEN (y en su vista), a la derecha de
' la tabla de las losas. El archivo va en UTF-8: nunca pasa por el editor de VBA.
'
' Hace lo que hacía «SINCRONIZAR CON ETABS» del libro de antes («2. ANALISIS DE CARGAS.xlsm», ModLoadSetsETABS.SincronizarETABS),
' con los nombres del libro nuevo en lugar de la hoja CARGAS:
'   - un Load Set por sistema de piso que el proyecto tiene (USAR_<SISTEMA> no es NO) y que tiene carga, con el nombre de su
'     clave (ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO, VIGUETA, LOSACERO: el mismo que busca el diseño de las losas
'     desde ETABS, SistemasDeCargas) y tres renglones, en kgf/m²:
'         PERMANENTE  = CM_<SISTEMA>      (carga muerta sin el peso propio: el peso propio lo pone ETABS con su patrón Dead)
'         VIVAMAX     = CVMAX_<SISTEMA>   (carga viva máxima, Wm)
'         VIVAINST    = CVINST_<SISTEMA>  (carga viva instantánea, Wa)
'     (los patrones del libro de antes; los que falten se crean: PERMANENTE como Super Dead, los otros dos como Live);
'   - lee la tabla «Shell Uniform Load Sets» (DatabaseTables.GetTableForEditingArray), compara y dice qué se crea, qué cambia y
'     qué ya está igual; con «Aceptar» escribe la tabla (los demás Load Sets del modelo se quedan como están), la aplica
'     (ApplyEditedTables) y la vuelve a leer para confirmar; con «Cancelar» no toca ETABS;
'   - si el modelo está analizado, pregunta antes de desbloquearlo (ETABS borra los resultados);
'   - ETABS vuelve a sus unidades al terminar, pase lo que pase.
' El libro no cambia: lo que se mandó lo dice el último cuadro.
'==========================================================================================
Option Explicit

Private Const TITULO_MSG As String = "Sincronizar con ETABS"
Private Const H_RES As String = "RESUMEN"
Private Const PROGID_ETABS As String = "CSI.ETABS.API.ETABSObject"
Private Const KGF_M As Long = 8                                  ' eUnits.kgf_m_C
Private Const PAT_CM As String = "PERMANENTE"
Private Const PAT_CVMAX As String = "VIVAMAX"
Private Const PAT_CVINST As String = "VIVAINST"

'========================================================================== EL BOTÓN
Public Sub SincronizarConEtabs()
    Dim claves As Variant, nombres() As String, vals() As Double, n As Long, i As Long, j As Long, k As Long
    Dim pat(1 To 3) As String, tipoP(1 To 3) As Long, cm As Double, wm As Double, wa As Double
    Dim sm As Object, prev As Long, cambie As Boolean, ret As Long, clave As String, ver As Long
    Dim campos() As String, nR As Long, dat() As String, iNom As Long, iPat As Long, iVal As Long, fac As Double
    Dim estado() As String, nNue As Long, nCam As Long, nIg As Long, nuevos As String, cambian As String, falta As String
    Dim nc As Long, nOut As Long, out() As String, nFat As Long, nErr As Long, nWar As Long, nInf As Long, logx As String
    Dim msg As String, icono As Long, nIgFin As Long

    claves = Array("ENTREPISO", "BANOS", "ESCALERA", "AZOTEA", "AZOTEA_TINACO", "VIGUETA", "LOSACERO")
    pat(1) = PAT_CM: pat(2) = PAT_CVMAX: pat(3) = PAT_CVINST
    tipoP(1) = 2: tipoP(2) = 3: tipoP(3) = 3                     ' eLoadPatternType: SuperDead, Live, Live

    If Len(Texto(Valor("CARGAS_NTC2023"))) = 0 And IsEmpty(Valor("CM_ENTREPISO")) Then
        MsgBox "Este libro no es el análisis de cargas de las NTC 2023.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    ' ---- los sistemas del libro que van a ETABS
    ReDim nombres(0 To UBound(claves))
    ReDim vals(0 To UBound(claves), 1 To 3)
    For i = 0 To UBound(claves)
        If UCase(Texto(Valor("USAR_" & claves(i)))) <> "NO" Then
            cm = Numero(Valor("CM_" & claves(i))): wm = Numero(Valor("CVMAX_" & claves(i))): wa = Numero(Valor("CVINST_" & claves(i)))
            If cm > 0 Or wm > 0 Or wa > 0 Then
                nombres(n) = CStr(claves(i))
                vals(n, 1) = cm: vals(n, 2) = wm: vals(n, 3) = wa
                n = n + 1
            End If
        End If
    Next i
    If n = 0 Then
        MsgBox "No hay sistemas de piso para mandar: en LOSAS, ninguno dice SI en «¿Lo tiene el proyecto?» con alguna carga.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    Set sm = ElModelo()
    If sm Is Nothing Then
        MsgBox "No se encontró ETABS abierto." & vbCrLf & vbCrLf & "Abre el modelo en ETABS y vuelve a pulsar el botón.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    On Error GoTo Falla
    Application.StatusBar = "Conectado con ETABS: leyendo los Shell Uniform Load Sets..."
    prev = sm.GetPresentUnits
    cambie = True
    ret = sm.SetPresentUnits(KGF_M)
    clave = ClaveTabla(sm)
    If Not LeerTabla(sm, clave, ver, campos, nR, dat, iNom, iPat, iVal, fac) Then
        msg = "No se pudo leer la tabla «" & clave & "» de ETABS. ETABS se quedó como estaba."
        icono = vbExclamation
        GoTo Restaurar
    End If

    ' ---- los patrones: el nombre que tienen en el modelo (sin importar mayúsculas ni espacios)
    For j = 1 To 3
        If Len(Patron(sm, pat(j))) = 0 Then
            falta = falta & "  " & pat(j) & IIf(j = 1, " (Super Dead)", " (Live)") & vbCrLf
        Else
            pat(j) = Patron(sm, pat(j))
        End If
    Next j

    ' ---- qué se crea, qué cambia, qué ya está igual
    ReDim estado(0 To n - 1)
    For i = 0 To n - 1
        estado(i) = Comparar(nombres(i), vals, i, pat, campos, nR, dat, iNom, iPat, iVal, fac)
        Select Case estado(i)
            Case "IGUAL": nIg = nIg + 1
            Case "DIFERENTE": nCam = nCam + 1: cambian = cambian & "  " & nombres(i) & vbCrLf
            Case Else: nNue = nNue + 1: nuevos = nuevos & "  " & nombres(i) & vbCrLf
        End Select
    Next i

    If nNue + nCam = 0 And Len(falta) = 0 Then
        msg = "ETABS ya está al día: " & nIg & " Load Sets iguales al análisis de cargas."
        icono = vbInformation
        GoTo Restaurar
    End If

    If MsgBox("Se crearán " & nNue & " y se actualizarán " & nCam & " Load Sets (" & nIg & " ya están iguales)." & vbCrLf & vbCrLf & _
              IIf(nNue > 0, "Nuevos:" & vbCrLf & nuevos, "") & IIf(nCam > 0, "Cambian:" & vbCrLf & cambian, "") & _
              IIf(Len(falta) > 0, "Patrones que se crearán:" & vbCrLf & falta, "") & vbCrLf & _
              "Cada Load Set lleva " & pat(1) & " = CM (sin el peso propio), " & pat(2) & " = CV máx. y " & pat(3) & " = CV inst., en kgf/m²." & vbCrLf & _
              "Los demás Load Sets del modelo no se tocan. ¿Continuar?", vbQuestion + vbOKCancel, TITULO_MSG) = vbCancel Then
        msg = ""
        GoTo Restaurar
    End If

    If sm.GetModelIsLocked Then
        If MsgBox("El modelo está analizado. ETABS lo desbloquea y borra los resultados. ¿Continuar?", vbExclamation + vbYesNo, TITULO_MSG) = vbNo Then
            msg = ""
            GoTo Restaurar
        End If
        ret = sm.SetModelIsLocked(False)
        If ret <> 0 Then
            msg = "ETABS no dejó desbloquear el modelo (contestó " & ret & "). No se cambió nada."
            icono = vbExclamation
            GoTo Restaurar
        End If
    End If

    For j = 1 To 3
        If Len(Patron(sm, pat(j))) = 0 Then ret = sm.LoadPatterns.Add(pat(j), tipoP(j), 0, True)
    Next j

    ' ---- la tabla nueva: los Load Sets que no son del análisis de cargas se quedan como están
    nc = UBound(campos) - LBound(campos) + 1
    ReDim out(0 To (nR + n * 3) * nc - 1)
    For i = 0 To nR - 1
        If Not EsDelLibro(dat(i * nc + iNom), nombres, n) Then
            For k = 0 To nc - 1: out(nOut * nc + k) = dat(i * nc + k): Next k
            nOut = nOut + 1
        End If
    Next i
    For i = 0 To n - 1
        For j = 1 To 3
            If vals(i, j) > 0 Then
                For k = 0 To nc - 1: out(nOut * nc + k) = "": Next k
                out(nOut * nc + iNom) = nombres(i): out(nOut * nc + iPat) = pat(j)
                out(nOut * nc + iVal) = Replace(CStr(Round(vals(i, j) * fac, 4)), ",", ".")
                nOut = nOut + 1
            End If
        Next j
    Next i
    ReDim Preserve out(0 To nOut * nc - 1)

    Application.StatusBar = "ETABS: escribiendo " & n & " Load Sets..."
    ret = sm.DatabaseTables.SetTableForEditingArray(clave, ver, campos, nOut, out)
    If ret = 0 Then ret = sm.DatabaseTables.ApplyEditedTables(True, nFat, nErr, nWar, nInf, logx)
    If ret <> 0 Or nFat > 0 Or nErr > 0 Then
        msg = "ETABS reportó errores al aplicar la tabla «" & clave & "»:" & vbCrLf & Left(logx, 900)
        icono = vbExclamation
        GoTo Restaurar
    End If

    ' ---- confirmar: se vuelve a leer
    If LeerTabla(sm, clave, ver, campos, nR, dat, iNom, iPat, iVal, fac) Then
        For i = 0 To n - 1
            If Comparar(nombres(i), vals, i, pat, campos, nR, dat, iNom, iPat, iVal, fac) = "IGUAL" Then nIgFin = nIgFin + 1
        Next i
    End If
    msg = "Listo." & vbCrLf & "Load Sets del análisis de cargas: " & n & vbCrLf & "  Iguales: " & nIgFin & vbCrLf & "  Diferentes: " & (n - nIgFin) & _
          vbCrLf & vbCrLf & "Asígnalos a las losas en ETABS (Assign > Shell Loads > Uniform Load Sets)."
    icono = IIf(nIgFin = n, vbInformation, vbExclamation)

Restaurar:
    On Error Resume Next
    If cambie Then ret = sm.SetPresentUnits(prev)
    Err.Clear
    On Error GoTo 0
    Application.StatusBar = False
    Set sm = Nothing
    If Len(msg) > 0 Then MsgBox msg, icono, TITULO_MSG
    Exit Sub

Falla:
    msg = "No se pudieron sincronizar los Load Sets con ETABS: " & Err.Description & vbCrLf & vbCrLf & _
          "Revisa en ETABS Define > Shell Uniform Load Sets; puedes volver a pulsar el botón: compara y solo cambia lo que falta."
    icono = vbCritical
    Resume Restaurar
End Sub

'========================================================================== COMPARAR
' IGUAL: el Load Set está en ETABS con los mismos patrones y valores (±0.01 kgf/m²); DIFERENTE: está con otros; NUEVO: no está.
Private Function Comparar(ByVal nombre As String, vals() As Double, ByVal i As Long, pat() As String, campos() As String, ByVal nR As Long, _
                          dat() As String, ByVal iNom As Long, ByVal iPat As Long, ByVal iVal As Long, ByVal fac As Double) As String
    Dim nc As Long, r As Long, j As Long, hay As Long, pide As Long, iguales As Long, v As Double, p As String

    nc = UBound(campos) - LBound(campos) + 1
    For j = 1 To 3
        If vals(i, j) > 0 Then pide = pide + 1
    Next j
    For r = 0 To nR - 1
        If Norm(dat(r * nc + iNom)) = Norm(nombre) Then
            hay = hay + 1
            p = Norm(dat(r * nc + iPat))
            v = Val(dat(r * nc + iVal)) / fac
            For j = 1 To 3
                If vals(i, j) > 0 And p = Norm(pat(j)) And Abs(v - vals(i, j)) < 0.01 Then iguales = iguales + 1
            Next j
        End If
    Next r
    If hay = 0 Then
        Comparar = "NUEVO"
    ElseIf hay = pide And iguales = pide Then
        Comparar = "IGUAL"
    Else
        Comparar = "DIFERENTE"
    End If
End Function

Private Function EsDelLibro(ByVal nombre As String, nombres() As String, ByVal n As Long) As Boolean
    Dim i As Long
    For i = 0 To n - 1
        If Norm(nombres(i)) = Norm(nombre) Then EsDelLibro = True: Exit Function
    Next i
End Function

'========================================================================== ETABS
Private Function ElModelo() As Object
    Dim app As Object, sm As Object

    On Error Resume Next
    Set app = GetObject(, PROGID_ETABS)
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    If app Is Nothing Then
        Set app = CreateObject("ETABSv1.Helper").GetObject(PROGID_ETABS)
        If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    End If
    If Not app Is Nothing Then
        Set sm = app.SapModel
        If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    End If
    On Error GoTo 0
    Set ElModelo = sm
End Function

' La tabla de los Load Sets: «Shell Uniform Load Sets» (no la de sus asignaciones a las losas).
Private Function ClaveTabla(sm As Object) As String
    Dim n As Long, k() As String, nm() As String, tipoImp() As Long, i As Long, ret As Long
    ClaveTabla = "Shell Uniform Load Sets"
    ret = sm.DatabaseTables.GetAvailableTables(n, k, nm, tipoImp)
    If ret <> 0 Then Exit Function
    For i = 0 To n - 1
        If InStr(1, k(i), "Uniform Load Set", vbTextCompare) > 0 And InStr(1, k(i), "Shell Loads", vbTextCompare) = 0 _
           And InStr(1, k(i), "Assign", vbTextCompare) = 0 Then ClaveTabla = k(i): Exit Function
    Next i
End Function

' Lee la tabla: campos, datos, índices (nombre, patrón, valor) y el factor de kgf/m² a las unidades de la tabla.
Private Function LeerTabla(sm As Object, clave As String, ByRef ver As Long, ByRef campos() As String, ByRef nR As Long, _
                           ByRef dat() As String, ByRef iNom As Long, ByRef iPat As Long, ByRef iVal As Long, ByRef fac As Double) As Boolean
    Dim ret As Long, nF As Long, fk() As String, fn() As String, ds() As String, un() As String, esImp() As Boolean, i As Long, u As String
    ret = sm.DatabaseTables.GetAllFieldsInTable(clave, ver, nF, fk, fn, ds, un, esImp)
    ret = sm.DatabaseTables.GetTableForEditingArray(clave, "", ver, campos, nR, dat)
    If nR = 0 Or ret <> 0 Then
        If nF = 0 Then Exit Function
        ReDim campos(0 To nF - 1)
        For i = 0 To nF - 1: campos(i) = fk(i): Next i
        nR = 0
    End If
    iNom = -1: iPat = -1: iVal = -1: fac = 1
    For i = LBound(campos) To UBound(campos)
        If iPat < 0 And InStr(1, campos(i), "Pattern", vbTextCompare) > 0 Then iPat = i
        If iVal < 0 And InStr(1, campos(i), "Value", vbTextCompare) > 0 Then iVal = i
    Next i
    For i = LBound(campos) To UBound(campos)
        If iNom < 0 And i <> iPat And i <> iVal And (InStr(1, campos(i), "Name", vbTextCompare) > 0 Or _
           InStr(1, campos(i), "Set", vbTextCompare) > 0) Then iNom = i
    Next i
    If iNom < 0 Then iNom = LBound(campos)
    If iPat < 0 Or iVal < 0 Then Exit Function
    For i = 0 To nF - 1
        If fk(i) = campos(iVal) Then u = LCase(Replace(un(i), " ", ""))
    Next i
    If InStr(u, "tonf/m") > 0 Then
        fac = 0.001
    ElseIf InStr(u, "kn/m") > 0 Then
        fac = 0.00980665
    ElseIf InStr(u, "kgf/cm") > 0 Then
        fac = 0.0001
    ElseIf Left(u, 3) = "n/m" Then
        fac = 9.80665
    End If
    LeerTabla = True
End Function

' El nombre que tiene el patrón en el modelo, o vacío si no está.
Private Function Patron(sm As Object, ByVal nombre As String) As String
    Dim n As Long, nN() As String, i As Long, ret As Long
    ret = sm.LoadPatterns.GetNameList(n, nN)
    For i = 0 To n - 1
        If Norm(nN(i)) = Norm(nombre) Then Patron = nN(i): Exit Function
    Next i
End Function

'========================================================================== APOYO
' El valor de un nombre definido del libro (Empty si no está).
Private Function Valor(ByVal nombre As String) As Variant
    On Error Resume Next
    Valor = ThisWorkbook.Worksheets(H_RES).Range(nombre).Value
    If Err.Number <> 0 Then Err.Clear: Valor = Empty
    On Error GoTo 0
End Function

Private Function Numero(ByVal v As Variant) As Double
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If IsNumeric(v) Then Numero = CDbl(v)
End Function

Private Function Texto(ByVal v As Variant) As String
    If IsError(v) Or IsEmpty(v) Then Exit Function
    Texto = Trim(CStr(v))
End Function

Private Function Norm(ByVal t As String) As String
    Norm = UCase(Replace(Trim(t), " ", ""))
End Function
