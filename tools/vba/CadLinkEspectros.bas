Attribute VB_Name = "CadLinkEspectros"
Option Explicit

'==========================================================================================
' MANDAR LOS ESPECTROS A ETABS Y A SAP2000
' Modulo que agrega CadLink (tools/sismo_vba_etabs.py). No cambia ninguna otra macro del
' libro: "GENERAR TXT ESPECTROS" sigue igual.
'
' Lee los espectros del libro (SISMOX, SISMOY y ESPECTROSERVICIO: periodo y ordenada en g),
' escribe SX.txt, SY.txt y SERVICIO.txt en el Escritorio (los mismos que GENERAR TXT
' ESPECTROS) y los carga como funciones de espectro de respuesta en ETABS y en SAP2000, en los
' que esten abiertos:
'     MDOC2015 SX, MDOC2015 SY y MDOC2015 SERVICIO
' Si la funcion ya existe se reemplaza. Las ordenadas van en g: en el caso de espectro el
' factor de escala es g (9.81 m/s2).
'
' Por que asi:
'  - La conexion prueba el objeto activo (GetObject) y despues el Helper de la API. En las
'    versiones nuevas de ETABS el objeto activo no entrega el SapModel (error 430) y el que
'    responde es el Helper; asi conecta tambien la macro de IRREGULARIDADES.
'  - Los espectros se cargan con FuncRS.SetUser, con los valores (arreglos con base 0: la API
'    es .NET y no acepta arreglos que empiezan en 1). Si esa llamada no responde, con
'    FuncRS.SetFromFile y el archivo de texto (solo textos y numeros).
'  - ETABS no trae ninguna de las dos (su FuncRS solo tiene las NTC italianas; SAP2000 si las
'    trae): ahi la funcion entra por la tabla "Functions - Response Spectrum - User Defined" de
'    la base de datos, como en Edit > Interactive Database Editing. Se lee la tabla completa,
'    se quitan los renglones de esa funcion (si ya existia) y se manda con todas las demas
'    funciones del modelo igual (CargarPorTabla).
'  - ETABS y SAP2000 no dejan cambiar funciones con el modelo BLOQUEADO (despues de correr el
'    analisis): la macro pregunta antes de desbloquearlo, porque al hacerlo se borran los
'    resultados del analisis.
'  - Todo con enlace tardio (As Object): no depende de la version de ETABS que tenga la
'    referencia del libro.
'==========================================================================================

Private mDiag As String

Public Sub Mandar_Espectros_ETABS_SAP()
    Dim rangos As Variant, archivos As Variant, funciones As Variant
    Dim escritorio As String, archivo As String, msg As String
    Dim repArchivos As String, repEtabs As String, repSap As String
    Dim T() As Double, A() As Double, i As Long, n As Long
    Dim smEtabs As Object, smSap As Object
    Dim estadoEtabs As String, estadoSap As String

    On Error GoTo EH
    rangos = Array("SISMOX", "SISMOY", "ESPECTROSERVICIO")
    archivos = Array("SX", "SY", "SERVICIO")
    funciones = Array("MDOC2015 SX", "MDOC2015 SY", "MDOC2015 SERVICIO")
    escritorio = CreateObject("WScript.Shell").SpecialFolders("Desktop") & "\"

    ' Con el calculo en manual, los espectros podrian no estar al dia.
    On Error Resume Next
    ThisWorkbook.Activate
    Application.Calculate
    Err.Clear
    On Error GoTo EH

    mDiag = ""
    Set smEtabs = SapModelDe("ETABS", "CSI.ETABS.API.ETABSObject", Array("ETABSv1.Helper", "ETABS2016.Helper"))
    Set smSap = SapModelDe("SAP2000", "CSI.SAP2000.API.SapObject", Array("SAP2000v1.Helper", "SAP2000v20.Helper"))

    estadoEtabs = Tx(" no est~a abierto (o no responde).")
    estadoSap = estadoEtabs
    If Not smEtabs Is Nothing Then
        If PuedeCambiar(smEtabs, "ETABS") Then
            estadoEtabs = ""
        Else
            estadoEtabs = Tx(" no se carg~o nada: el modelo sigue bloqueado.")
            Set smEtabs = Nothing
        End If
    End If
    If Not smSap Is Nothing Then
        If PuedeCambiar(smSap, "SAP2000") Then
            estadoSap = ""
        Else
            estadoSap = Tx(" no se carg~o nada: el modelo sigue bloqueado.")
            Set smSap = Nothing
        End If
    End If

    For i = 0 To 2
        n = LeerEspectro(CStr(rangos(i)), T, A)
        If n >= 2 Then
            archivo = escritorio & archivos(i) & ".txt"
            EscribirTxt archivo, T, A, n
            repArchivos = repArchivos & vbCrLf & "  " & archivos(i) & ".txt (" & n & " puntos)"
            If Not smEtabs Is Nothing Then repEtabs = repEtabs & vbCrLf & "  " & Cargar(smEtabs, CStr(funciones(i)), archivo, T, A, n)
            If Not smSap Is Nothing Then repSap = repSap & vbCrLf & "  " & Cargar(smSap, CStr(funciones(i)), archivo, T, A, n)
        Else
            repArchivos = repArchivos & vbCrLf & "  " & rangos(i) & Tx(": sin datos (el rango no existe o est~a vac~io)")
        End If
    Next i

    msg = "Archivos de texto en el Escritorio:" & repArchivos & vbCrLf & vbCrLf
    msg = msg & "ETABS:" & IIf(Len(estadoEtabs) > 0, estadoEtabs, repEtabs) & vbCrLf & vbCrLf
    msg = msg & "SAP2000:" & IIf(Len(estadoSap) > 0, estadoSap, repSap) & vbCrLf & vbCrLf
    msg = msg & "Las ordenadas van en g: en el caso de espectro use factor de escala = 9.81 m/s2."
    If smEtabs Is Nothing Or smSap Is Nothing Then
        msg = msg & vbCrLf & vbCrLf & Tx("Intentos de conexi~on:") & mDiag
    End If
    If Len(msg) > 1000 Then msg = Left$(msg, 997) & "..."
    MsgBox msg, IIf(smEtabs Is Nothing And smSap Is Nothing, vbExclamation, vbInformation), "Espectros a ETABS y SAP2000"
    Exit Sub
EH:
    Dim nErrEH As Long, dErrEH As String
    nErrEH = Err.Number: dErrEH = Err.Description
    MsgBox "Error " & nErrEH & ": " & dErrEH & vbCrLf & vbCrLf & Tx("Intentos de conexi~on:") & mDiag, _
           vbCritical, "Espectros a ETABS y SAP2000"
End Sub

' Los puntos validos del rango (periodo creciente y ordenada >= 0), en arreglos con base 0.
Private Function LeerEspectro(ByVal nombre As String, T() As Double, A() As Double) As Long
    Dim rng As Range, f As Long, n As Long, te As Variant, sa As Variant, ultimo As Double

    On Error Resume Next
    Set rng = ThisWorkbook.Names(nombre).RefersToRange
    Err.Clear
    On Error GoTo 0
    If rng Is Nothing Then Exit Function
    If rng.Columns.Count < 2 Then Exit Function

    ReDim T(0 To rng.Rows.Count - 1)
    ReDim A(0 To rng.Rows.Count - 1)
    ultimo = -1E+300
    For f = 1 To rng.Rows.Count
        te = rng.Cells(f, 1).Value2
        sa = rng.Cells(f, 2).Value2
        If VarType(te) = vbDouble And VarType(sa) = vbDouble Then
            If te > ultimo And sa >= 0 Then
                T(n) = te
                A(n) = sa
                ultimo = te
                n = n + 1
            End If
        End If
    Next f
    If n >= 2 Then
        ReDim Preserve T(0 To n - 1)
        ReDim Preserve A(0 To n - 1)
    End If
    LeerEspectro = n
End Function

' Periodo, tabulador, ordenada: como los escribe GENERAR TXT ESPECTROS.
Private Sub EscribirTxt(ByVal archivo As String, T() As Double, A() As Double, ByVal n As Long)
    Dim k As Long, num As Integer
    num = FreeFile
    Open archivo For Output As #num
    For k = 0 To n - 1
        Print #num, Numero(T(k)) & vbTab & Numero(A(k))
    Next k
    Close #num
End Sub

' Con punto decimal sin importar la configuracion regional de Windows.
Private Function Numero(ByVal x As Double) As String
    Numero = Replace(Format$(x, "0.0#########"), ",", ".")
End Function

' El SapModel del programa abierto, o Nothing: primero el objeto activo y despues el Helper.
Private Function SapModelDe(ByVal programa As String, ByVal progId As String, ByVal helpers As Variant) As Object
    Dim obj As Object, h As Object, sm As Object, i As Long

    On Error Resume Next
    Set obj = GetObject(, progId)
    If Err.Number <> 0 Then
        Nota programa & ": GetObject -> error " & Err.Number
        Err.Clear
    ElseIf Not obj Is Nothing Then
        Set sm = SapModelVivo(obj, programa & ": GetObject")
    End If

    For i = LBound(helpers) To UBound(helpers)
        If Not sm Is Nothing Then Exit For
        Set h = Nothing
        Set h = CreateObject(CStr(helpers(i)))
        If Err.Number <> 0 Then
            Nota programa & ": " & helpers(i) & " -> error " & Err.Number
            Err.Clear
        ElseIf Not h Is Nothing Then
            Set obj = Nothing
            Set obj = h.GetObject(progId)
            If Err.Number <> 0 Then
                Nota programa & ": " & helpers(i) & ".GetObject -> error " & Err.Number
                Err.Clear
            ElseIf Not obj Is Nothing Then
                Set sm = SapModelVivo(obj, programa & ": " & helpers(i))
            End If
        End If
    Next i
    Err.Clear
    On Error GoTo 0
    Set SapModelDe = sm
End Function

' El SapModel del objeto, si responde (tiene un modelo abierto).
Private Function SapModelVivo(ByVal obj As Object, ByVal etiqueta As String) As Object
    Dim sm As Object, archivo As String

    On Error Resume Next
    Set sm = obj.SapModel
    If Err.Number <> 0 Then
        Nota etiqueta & " -> SapModel -> error " & Err.Number
        Err.Clear
        Exit Function
    End If
    If sm Is Nothing Then Exit Function
    archivo = sm.GetModelFilename(True)
    If Err.Number <> 0 Then
        Nota etiqueta & " -> el modelo no responde (error " & Err.Number & ")"
        Err.Clear
        Exit Function
    End If
    Nota etiqueta & " -> CONECTADO"
    Set SapModelVivo = sm
End Function

' Con el modelo bloqueado (analisis corrido) no se pueden cambiar las funciones: se pregunta
' antes de desbloquear, porque se borran los resultados del analisis.
Private Function PuedeCambiar(ByVal sm As Object, ByVal programa As String) As Boolean
    Dim bloqueado As Boolean

    On Error Resume Next
    bloqueado = sm.GetModelIsLocked()
    If Err.Number <> 0 Then
        Err.Clear
        PuedeCambiar = True
        Exit Function
    End If
    If Not bloqueado Then
        PuedeCambiar = True
        Exit Function
    End If
    If MsgBox(programa & Tx(": el modelo est~a BLOQUEADO (ya se corri~o el an~alisis) y as~i no deja cambiar las ") & _
              "funciones de espectro." & vbCrLf & vbCrLf & _
              Tx("~qDesbloquearlo para cargar los espectros? ") & programa & Tx(" borra los resultados del an~alisis; ") & _
              Tx("despu~es vuelva a correrlo (F5)."), vbYesNo + vbQuestion, "Espectros a " & programa) = vbYes Then
        sm.SetModelIsLocked False
        PuedeCambiar = (Err.Number = 0)
        Err.Clear
    End If
End Function

' Carga una funcion de espectro: SetUser con los valores (SAP2000); si no responde,
' SetFromFile con el archivo (sin encabezados, un par por renglon, periodo contra valor); y si
' el programa no trae ninguna de las dos (ETABS), por la tabla de funciones.
Private Function Cargar(ByVal sm As Object, ByVal funcion As String, ByVal archivo As String, _
                        T() As Double, A() As Double, ByVal n As Long) As String
    Dim ret As Long, primero As String

    On Error Resume Next
    ret = -1
    ret = sm.Func.FuncRS.SetUser(funcion, n, T, A, 0.05)
    If Err.Number = 0 And ret = 0 Then
        Cargar = funcion & ": cargada (" & n & " puntos)"
        Exit Function
    End If
    If Err.Number <> 0 Then
        primero = "error " & Err.Number
    Else
        primero = Tx("respondi~o ") & ret
    End If
    Err.Clear

    ret = -1
    ret = sm.Func.FuncRS.SetFromFile(funcion, archivo, 0, 0, 1, 2, False, 0.05)
    If Err.Number = 0 And ret = 0 Then
        Cargar = funcion & ": cargada desde " & Mid$(archivo, InStrRev(archivo, "\") + 1)
        Err.Clear
        Exit Function
    End If
    If Err.Number <> 0 Then
        primero = primero & "; SetFromFile error " & Err.Number
    Else
        primero = primero & Tx("; SetFromFile respondi~o ") & ret
    End If
    Err.Clear
    On Error GoTo 0

    ' ETABS: por la tabla de funciones.
    Dim porTabla As String
    porTabla = CargarPorTabla(sm, funcion, T, A, n)
    If Len(porTabla) = 0 Then
        Cargar = funcion & ": cargada por la tabla de funciones (" & n & " puntos" & Comprobada(sm, funcion, n) & ")"
    Else
        Cargar = funcion & Tx(": NO se carg~o (") & porTabla & "; SetUser " & primero & ")"
    End If
End Function

' La funcion por la tabla "Functions - Response Spectrum - User Defined" (Name, Period, Value,
' DampRatio, GUID): un renglon por punto, el nombre en cada renglon y el amortiguamiento en el
' primero (o en todos, si asi tiene el programa las demas funciones; y si no lo acepta, la otra
' forma). Devuelve "" si se cargo, o el motivo. Con el modelo bloqueado el programa no la acepta.
Private Function CargarPorTabla(ByVal sm As Object, ByVal funcion As String, T() As Double, A() As Double, _
                                ByVal n As Long) As String
    Const CLAVE As String = "Functions - Response Spectrum - User Defined"
    Dim db As Object, ret As Long, version As Long, nReg As Long
    Dim campos() As String, datos() As String, nuevos() As String
    Dim nc As Long, nExist As Long, cNom As Long, cPer As Long, cVal As Long, cAmo As Long
    Dim r As Long, c As Long, k As Long, total As Long, intento As Long
    Dim actual As String, nombre As String, motivo As String
    Dim enCada As Boolean, sabe As Boolean
    Dim fatales As Long, errores As Long, avisos As Long, info As Long, bitacora As String

    On Error Resume Next
    Set db = sm.DatabaseTables
    If Err.Number <> 0 Or db Is Nothing Then
        CargarPorTabla = "el programa no trae las tablas (error " & Err.Number & ")"
        Err.Clear
        Exit Function
    End If

    For intento = 1 To 2
        Erase campos
        Erase datos
        version = 0
        nReg = 0
        ret = -1
        ret = db.GetTableForEditingArray(CLAVE, "", version, campos, nReg, datos)
        If Err.Number <> 0 Or ret <> 0 Then
            If Err.Number <> 0 Then
                motivo = "no se pudo leer la tabla (error " & Err.Number & ")"
            Else
                motivo = Tx("no se pudo leer la tabla (respondi~o ") & ret & ")"
            End If
            Err.Clear
            db.CancelTableEditing
            Err.Clear
            Exit For
        End If

        nc = 0
        nc = UBound(campos) - LBound(campos) + 1
        Err.Clear
        nExist = 0
        nExist = UBound(datos) - LBound(datos) + 1
        Err.Clear

        cNom = -1: cPer = -1: cVal = -1: cAmo = -1
        For c = 0 To nc - 1
            Select Case LCase$(Trim$(campos(LBound(campos) + c)))
                Case "name": cNom = c
                Case "period": cPer = c
                Case "value": cVal = c
                Case "dampratio": cAmo = c
            End Select
        Next c
        If cNom < 0 Or cPer < 0 Or cVal < 0 Then
            motivo = "la tabla no trae Name, Period y Value"
            db.CancelTableEditing
            Err.Clear
            Exit For
        End If
        nExist = (nExist \ nc) * nc

        ' La primera vez: como tiene el programa las demas funciones.
        If intento = 1 Then
            sabe = False
            enCada = False
            actual = ""
            If cAmo >= 0 Then
                For r = 0 To nExist \ nc - 1
                    nombre = Trim$(datos(LBound(datos) + r * nc + cNom))
                    If Len(actual) > 0 And (Len(nombre) = 0 Or StrComp(nombre, actual, vbTextCompare) = 0) Then
                        sabe = True
                        enCada = Len(Trim$(datos(LBound(datos) + r * nc + cAmo))) > 0
                        Exit For
                    End If
                    If Len(nombre) > 0 Then actual = nombre
                Next r
            End If
        Else
            enCada = Not enCada
        End If

        ' Los renglones de las demas funciones, igual; los de esta, nuevos.
        ReDim nuevos(0 To nExist + n * nc - 1)
        total = 0
        actual = ""
        For r = 0 To nExist \ nc - 1
            nombre = Trim$(datos(LBound(datos) + r * nc + cNom))
            If Len(nombre) > 0 Then actual = nombre
            If StrComp(actual, funcion, vbTextCompare) <> 0 Then
                For c = 0 To nc - 1
                    nuevos(total * nc + c) = datos(LBound(datos) + r * nc + c)
                Next c
                total = total + 1
            End If
        Next r
        For k = 0 To n - 1
            nuevos(total * nc + cNom) = funcion
            nuevos(total * nc + cPer) = Numero(T(k))
            nuevos(total * nc + cVal) = Numero(A(k))
            If cAmo >= 0 And (k = 0 Or enCada) Then nuevos(total * nc + cAmo) = Numero(0.05)
            total = total + 1
        Next k
        ReDim Preserve nuevos(0 To total * nc - 1)

        ret = -1
        ret = db.SetTableForEditingArray(CLAVE, version, campos, total, nuevos)
        If Err.Number <> 0 Or ret <> 0 Then
            If Err.Number <> 0 Then
                motivo = "no se pudo mandar la tabla (error " & Err.Number & ")"
            Else
                motivo = Tx("no se pudo mandar la tabla (respondi~o ") & ret & ")"
            End If
            Err.Clear
            db.CancelTableEditing
            Err.Clear
            Exit For
        End If

        fatales = 0: errores = 0: avisos = 0: info = 0: bitacora = ""
        ret = -1
        ret = db.ApplyEditedTables(True, fatales, errores, avisos, info, bitacora)
        If Err.Number = 0 And ret = 0 And fatales = 0 And errores = 0 Then
            CargarPorTabla = ""
            Exit Function
        End If
        If Err.Number <> 0 Then
            motivo = "no se pudo aplicar la tabla (error " & Err.Number & ")"
        Else
            motivo = Tx("el programa no acept~o la tabla: ") & fatales & " errores graves y " & errores & " errores"
            bitacora = Trim$(Replace(Replace(bitacora, vbCr, " "), vbLf, " "))
            If Len(bitacora) > 0 Then motivo = motivo & ": " & Left$(bitacora, 160)
        End If
        Err.Clear
        db.CancelTableEditing
        Err.Clear

        ' Otra forma solo si el problema pudo ser el amortiguamiento.
        If cAmo < 0 Or sabe Then Exit For
    Next intento
    CargarPorTabla = motivo
End Function

' "; comprobada" si el programa ya la tiene con esos puntos (Func.GetValues).
Private Function Comprobada(ByVal sm As Object, ByVal funcion As String, ByVal n As Long) As String
    Dim ret As Long, cuantos As Long, tt() As Double, vv() As Double
    On Error Resume Next
    ret = -1
    ret = sm.Func.GetValues(funcion, cuantos, tt, vv)
    If Err.Number = 0 And ret = 0 And cuantos = n Then Comprobada = ", comprobada"
    Err.Clear
End Function

Private Sub Nota(ByVal s As String)
    mDiag = mDiag & vbCrLf & "  " & s
End Sub

' Los acentos se escriben con ~ para que el codigo quede en ASCII (como en IRREGULARIDADES).
Private Function Tx(ByVal s As String) As String
    s = Replace(s, "~a", ChrW(225))
    s = Replace(s, "~e", ChrW(233))
    s = Replace(s, "~i", ChrW(237))
    s = Replace(s, "~o", ChrW(243))
    s = Replace(s, "~u", ChrW(250))
    s = Replace(s, "~n", ChrW(241))
    s = Replace(s, "~q", ChrW(191))
    Tx = s
End Function
