Attribute VB_Name = "CadLinkModos"
'==========================================================================================
' CadLinkModos  -  los modos de vibrar del modelo abierto en SAP2000, en la hoja MODOS
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA a las macros de «MODOS DE VIBRACION» cuando lee su proyecto de VBA (el libro se
' reconoce por sus hojas MODOS y _DATOS y por los procedimientos del libro que se usan aquí, no por
' el nombre del archivo) y lo corre con su intérprete, como los demás botones. Por eso el libro
' guardado y el que sale con «Exportar a Excel» llevan las macros de la empresa tal cual (el mismo
' xl/vbaProject.bin), y en Excel solo salen sus botones de siempre. El archivo va en UTF-8: nunca
' pasa por el editor de VBA.
'
'   ConectarSap2000 (hoja MODOS, «Conectar SAP2000»)
'       Lo que hace «Conectar ETABS» con el modelo abierto en SAP2000: llena la lista de casos de
'       carga (LST_CASOS, la del caso modal de J10) y escribe el estado de la conexión.
'   ExtraerModosDeSap2000 (hoja MODOS, «Extraer modos de SAP2000»)
'       Lo que hace «Extraer modos»: la tabla de modos (TBL_MODOS: modo, periodo, UX, UY, RZ, sumas y
'       tipo), los fundamentales, el diagnóstico y, en _DATOS, el modelo para dibujarlo y animarlo
'       sin el programa abierto (DAT_NUDOS, DAT_CONEX, DAT_DESPL, N_NUDOS, N_CONEX y
'       N_MODOS_GUARDADOS). Lo que se anima es lo que haya en _DATOS, venga de ETABS o de SAP2000.
'
'   LeerSeccionesDeEtabs / LeerSeccionesDeSap2000 (en la vista de los modos, con «Extruido»; ronda 23)
'       Las secciones de las barras y los espesores de las áreas del modelo abierto, para dibujar los modos
'       extruidos (CadLinkSecciones.LeerSeccionesDelModelo): a la parte de CadLink de la copia, no a _DATOS.
'       «Extraer modos de SAP2000» también las lee al terminar.
'
'   Lo que se usa del libro, sin cambiarlo: todo lo que hacen Boton_ConectarETABS y
'   Boton_ExtraerModos después de conectar, en el mismo orden (CargarCasosDeCarga, ExtraerModos,
'   GuardarModelo, VolcarModos, DetectarFundamentales, AjustarFilasModos, EscribirDiagnostico,
'   InvalidarDibujo, AjustarValidacionModo, EscribirEstado y LeerCasoModal). Así la hoja MODOS y
'   _DATOS quedan exactamente con la misma forma que deja la extracción de ETABS. Lo único que cambia
'   es a qué programa se conecta (y que al terminar SAP2000 se queda con sus unidades) y lo que dicen
'   los cuadros.
'
'   Por qué sirven con SAP2000: en todo lo que usan esos procedimientos la API de SAP2000 es la de
'   ETABS (DatabaseTables con «Modal Participating Mass Ratios» y «Joint Displacements», PointObj,
'   FrameObj, AreaObj, LoadCases y SetPresentUnits), y las columnas que SAP2000 llama distinto
'   (OutputCase, StepNum, Joint, U1, U2, U3) ya las buscan por su segundo nombre (IndiceColumna).
'   Sus argumentos dicen «ETABSv1.cSapModel»: en Excel este módulo no compilaría con un SapModel de
'   SAP2000, pero en CadLink el tipo declarado de un argumento no cambia el objeto, que se sigue
'   hablando por la interfaz de SAP2000 con la que llegó.
'
'   Se llaman directo, como se llaman entre sí los módulos del libro, y no con Application.Run (como
'   hace CadLinkTrabes): ExtraerModos devuelve los modos en sus argumentos ByRef, y Application.Run
'   no los devuelve.
'==========================================================================================
Option Explicit

Private Const TITULO_MSG As String = "Estructuras_pe"          ' el de los cuadros del libro
Private Const PROGID_SAP As String = "CSI.SAP2000.API.SapObject"
Private Const PROGID_ETABS As String = "CSI.ETABS.API.ETABSObject"
Private Const TON_M As Long = 12                                 ' eUnits.Ton_m_C: UNIDADES_ETABS del libro

'========================================================================== CONECTAR SAP2000
Public Sub ConectarSap2000()
    Dim sm As Object, nCasos As Long

    Set sm = SapModelDeSap2000(False)
    If sm Is Nothing Then Exit Sub

    nCasos = CargarCasosDeCarga(sm)

    If nCasos = 0 Then
        MsgBox "La conexión con SAP2000 se estableció, pero el modelo no tiene casos de carga definidos.", vbExclamation, TITULO_MSG
    Else
        MsgBox "Conexión establecida con SAP2000." & vbCrLf & vbCrLf & _
               nCasos & " casos de carga cargados en la lista." & vbCrLf & _
               "Seleccione el caso de análisis modal y pulse 'Extraer modos de SAP2000'.", vbInformation, TITULO_MSG
    End If

    Set sm = Nothing
End Sub

'========================================================================== EXTRAER MODOS DE SAP2000
Public Sub ExtraerModosDeSap2000()
    Dim sm As Object, modos() As Modo, nModos As Long, msgErr As String, msgGuardar As String
    Dim prev As Long, leidos As Boolean, guardado As Boolean
    Dim secc As String

    Set sm = SapModelDeSap2000(True)
    If sm Is Nothing Then
        MsgBox "No hay conexión con SAP2000." & vbCrLf & vbCrLf & _
               "Debe abrirse el modelo en SAP2000, ejecutarse el análisis y pulsarse 'Conectar SAP2000'.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    ' En Ton-m, como «Extraer modos» (ConectarETABS pone UNIDADES_ETABS): las coordenadas de _DATOS
    ' quedan en metros, igual que de ETABS. Al terminar, SAP2000 vuelve a sus unidades, pase lo que pase.
    prev = sm.GetPresentUnits
    sm.SetPresentUnits TON_M
    On Error GoTo Falla
    leidos = ExtraerModos(sm, modos, nModos, msgErr)
    If leidos Then guardado = GuardarModelo(sm, nModos, LeerCasoModal(), msgGuardar)

Restaurar:
    On Error Resume Next
    sm.SetPresentUnits prev
    On Error GoTo 0

    If Not leidos Then
        MsgBox ParaSap2000(msgErr), vbCritical, TITULO_MSG
        Exit Sub
    End If

    ' Como en el libro: si no se pudo guardar el modelo, se dice, pero los modos se escriben igual.
    If Not guardado Then
        MsgBox "Los modos se leyeron, pero no se pudo guardar el modelo para animarlo sin SAP2000:" & vbCrLf & vbCrLf & _
               ParaSap2000(msgGuardar), vbExclamation, TITULO_MSG
    End If

    Application.ScreenUpdating = False
    VolcarModos modos, nModos
    DetectarFundamentales modos, nModos
    AjustarFilasModos nModos
    EscribirDiagnostico modos, nModos

    ' Se invalida el dibujo guardado.
    InvalidarDibujo

    AjustarValidacionModo nModos
    Application.ScreenUpdating = True

    ' Ronda 23: las secciones, para ver los modos extruidos (en Ton-m, como _DATOS). SAP2000 vuelve a sus unidades.
    On Error Resume Next
    sm.SetPresentUnits TON_M
    secc = CadLinkSecciones.LeerSeccionesDelModelo(sm, "SAP2000", "", TON_M)
    sm.SetPresentUnits prev
    Err.Clear
    On Error GoTo 0

    Set sm = Nothing

    MsgBox nModos & " modos extraídos de SAP2000." & vbCrLf & vbCrLf & _
           "El modelo quedó guardado en el libro: a partir de ahora se puede dibujar y animar aunque SAP2000 esté cerrado." & vbCrLf & vbCrLf & _
           "Puede revisarse el diagnóstico al pie de la tabla y luego pulsar 'Animar' para visualizar la deformada.", _
           vbInformation, TITULO_MSG
    Exit Sub

Falla:
    msgErr = "Error al leer los modos de SAP2000: " & Err.Description
    leidos = False
    Resume Restaurar
End Sub

'========================================================================== LEER LAS SECCIONES (RONDA 23)
Public Sub LeerSeccionesDeEtabs()
    LeerSecciones False
End Sub

Public Sub LeerSeccionesDeSap2000()
    LeerSecciones True
End Sub

' Con el modelo abierto en ETABS o SAP2000: sus secciones en Ton-m (las unidades de _DATOS), y el programa vuelve a
' las suyas pase lo que pase.
Private Sub LeerSecciones(ByVal deSap As Boolean)
    Dim app As Object, sm As Object, prog As String, prev As Long, secc As String, ver As String, nivel As String, nomProg As String, ret As Long

    If deSap Then prog = "SAP2000" Else prog = "ETABS"
    On Error Resume Next
    If deSap Then
        Set app = GetObject(, PROGID_SAP)
        If Err.Number <> 0 Then Err.Clear: Set app = CreateObject("SAP2000v1.Helper").GetObject(PROGID_SAP)
    Else
        Set app = GetObject(, PROGID_ETABS)
        If Err.Number <> 0 Then Err.Clear: Set app = CreateObject("ETABSv1.Helper").GetObject(PROGID_ETABS)
    End If
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    If Not app Is Nothing Then Set sm = app.SapModel
    If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    On Error GoTo 0

    If sm Is Nothing Then
        MsgBox "No se encontró " & prog & " abierto." & vbCrLf & vbCrLf & _
               "Abre el modelo en " & prog & " y vuelve a pulsar el botón.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    On Error Resume Next
    ver = "": nivel = "": nomProg = ""
    ret = sm.GetProgramInfo(nomProg, ver, nivel)
    If Err.Number <> 0 Then Err.Clear: ver = ""
    prev = sm.GetPresentUnits
    sm.SetPresentUnits TON_M
    Err.Clear
    On Error GoTo 0

    secc = CadLinkSecciones.LeerSeccionesDelModelo(sm, prog, ver, TON_M)

    On Error Resume Next
    sm.SetPresentUnits prev
    Err.Clear
    On Error GoTo 0
    Application.StatusBar = False
    Set sm = Nothing

    If Len(secc) = 0 Then
        MsgBox prog & " no devolvió secciones del modelo: los modos extruidos se dibujan con las medidas por tipo de elemento " & _
               "(columnas de 40 × 40 cm, trabes de 25 × 50, diagonales de 15 × 15, losas de 12 cm y muros de 20).", vbExclamation, TITULO_MSG
    Else
        MsgBox "Secciones leídas de " & prog & IIf(Len(ver) > 0, " " & ver, "") & ": " & secc & "." & vbCrLf & vbCrLf & _
               "Quedaron en tu copia del libro (en la parte de CadLink, no en una hoja): la vista «Extruido» de los modos y la memoria ya las usan.", _
               vbInformation, TITULO_MSG
    End If
End Sub

'========================================================================== APOYO

' El SapModel del SAP2000 abierto, o Nothing. Como ConectarETABS del libro: GetObject y, si no
' responde, el Helper. En CadLink los dos recorren la secuencia de conexión completa (el Helper de la
' API, el objeto activo, cada proceso de SAP2000 y, si el usuario acepta, el modelo en otra ventana),
' así que el segundo casi nunca hace falta; se queda por si GetObject truena.
Private Function SapModelDeSap2000(ByVal silencioso As Boolean) As Object
    Dim app As Object, sm As Object

    On Error Resume Next
    Set app = GetObject(, PROGID_SAP)
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing

    If app Is Nothing Then
        Set app = CreateObject("SAP2000v1.Helper").GetObject(PROGID_SAP)
        If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    End If

    If Not app Is Nothing Then
        Set sm = app.SapModel
        If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    End If
    On Error GoTo 0

    If sm Is Nothing Then
        EscribirEstado "Sin conexion"
        If Not silencioso Then
            MsgBox "No se detectó SAP2000." & vbCrLf & vbCrLf & _
                   "Debe abrirse el modelo en SAP2000 y ejecutarse el análisis antes de conectar.", vbCritical, TITULO_MSG
        End If
        Exit Function
    End If

    ' El mismo estado que ConectarETABS («Conectado»), diciendo a qué programa.
    EscribirEstado "Conectado (SAP2000)"
    Set SapModelDeSap2000 = sm
End Function

' Los mensajes de los procedimientos del libro dicen ETABS («ETABS no devolvió datos modales»): aquí
' se habla con SAP2000.
Private Function ParaSap2000(ByVal texto As String) As String
    ParaSap2000 = Replace(texto, "ETABS", "SAP2000")
End Function
