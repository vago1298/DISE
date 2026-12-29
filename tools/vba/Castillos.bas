Attribute VB_Name = "Castillos"
Option Explicit

'==========================================================================================
' Botones de la hoja «Cadenas y Castillos»: agregar castillos (K), cadenas de cerramiento (CC),
' de desplante (CD) e intermedias (CI), y quitar los renglones en blanco.
'
' La hoja tiene dos tablas con un renglon por elemento y en el mismo orden: la 1 (geometria y
' acero longitudinal) y la 2 (refuerzo transversal), que toma el ID de la 1. Lo que se agrega o
' se quita en una se hace tambien en la otra. Solo se mueven las celdas de B a N: la tabla de
' varillas, a la derecha, no se toca. CadLink corre estas mismas macros desde sus botones.
'==========================================================================================

Private Const COL_ID As Long = 2      ' B
Private Const COL_FIN As Long = 14    ' N
Private Const COL_T As Long = 3       ' C: t (cm) de la tabla 1
Private Const COL_H As Long = 4       ' D: h (cm) de la tabla 1
Private Const ALTO_RENGLON As Double = 14.25
Private Const ALTO_ENCABEZADO As Double = 38
Private Const ALTO_BARRA As Double = 16
Private Const ALTO_ESPACIO As Double = 8

Public Sub AgregarK()
    Agregar "K", 15, 15
End Sub

Public Sub AgregarCC()
    Agregar "CC", 15, 20
End Sub

Public Sub AgregarCD()
    Agregar "CD", 15, 25
End Sub

Public Sub AgregarCI()
    Agregar "CI", 15, 15
End Sub

' Quita de las dos tablas los renglones sin ID y los que no tienen ni t ni h aunque tengan ID (el usuario:
' «si no tiene espesor ni altura, quitalos»). Un renglon con t o con h se queda. Deja al menos uno.
Public Sub QuitarRenglonesEnBlanco()
    Dim h As Worksheet, h1 As Long, h2 As Long, n As Long, r As Long
    Dim sinId As Boolean, sinMedidas As Boolean
    On Error GoTo Fallo
    Set h = Hoja()
    If h Is Nothing Then Exit Sub
    If Not Tablas(h, h1, h2, n) Then Exit Sub

    Application.ScreenUpdating = False
    For r = h1 + n To h1 + 1 Step -1
        If n <= 1 Then Exit For
        sinId = Len(Trim$(h.Cells(r, COL_ID).Text)) = 0
        sinMedidas = Len(Trim$(h.Cells(r, COL_T).Text)) = 0 And Len(Trim$(h.Cells(r, COL_H).Text)) = 0
        If sinId Or sinMedidas Then
            ' Primero el de la tabla 2 (esta abajo y toma el ID de este renglon).
            Fila(h, h2 + (r - h1)).Delete Shift:=xlUp
            Fila(h, r).Delete Shift:=xlUp
            h2 = h2 - 1
            n = n - 1
        End If
    Next r
    Altos h
    Application.ScreenUpdating = True
    Exit Sub
Fallo:
    Application.ScreenUpdating = True
End Sub

Private Sub Agregar(ByVal prefijo As String, ByVal t As Double, ByVal hc As Double)
    Dim h As Worksheet, h1 As Long, h2 As Long, n As Long, r As Long
    Dim ultimo As Long, vacio As Long, mayor As Long, k As Long, q As Long
    On Error GoTo Fallo
    Set h = Hoja()
    If h Is Nothing Then Exit Sub
    If Not Tablas(h, h1, h2, n) Then Exit Sub

    For r = h1 + 1 To h1 + n
        k = Numero(h.Cells(r, COL_ID).Text, prefijo)
        If k > 0 Then
            ultimo = r
            If k > mayor Then mayor = k
        End If
        If vacio = 0 And Len(Trim$(h.Cells(r, COL_ID).Text)) = 0 Then vacio = r
    Next r

    Application.ScreenUpdating = False

    ' Va despues del ultimo de su tipo; si no hay ninguno, en el primer renglon en blanco.
    If ultimo > 0 Then
        q = ultimo + 1
        If q > h1 + n Or Len(Trim$(h.Cells(q, COL_ID).Text)) > 0 Then
            q = Insertar(h, q, h1, h2, n)
        End If
    ElseIf vacio > 0 Then
        q = vacio
    Else
        q = Insertar(h, h1 + n + 1, h1, h2, n)
    End If

    ' Los datos del elemento nuevo (se cambian despues en la hoja).
    h.Cells(q, 2).Value = prefijo & "-" & CStr(mayor + 1)
    h.Cells(q, 3).Value = t
    h.Cells(q, 4).Value = hc
    h.Cells(q, 5).Value = 2
    h.Cells(q, 6).Value = 200
    h.Cells(q, 8).Value = 4
    h.Cells(q, 9).Value = 3
    h.Cells(q, 10).Value = 0
    h.Cells(q, 11).Value = 2
    h.Cells(h2 + (q - h1), 3).Value = 2
    Altos h
    Application.ScreenUpdating = True
    If ActiveSheet Is h Then h.Cells(q, 3).Select
    Exit Sub
Fallo:
    ' Sin cuadros de error: CadLink corre la macro con Excel escondido.
    Application.ScreenUpdating = True
End Sub

' Abre un renglon nuevo en la posicion q de la tabla 1 (y el suyo en la tabla 2), con el
' formato y las formulas de su vecino. Devuelve el renglon nuevo de la tabla 1.
Private Function Insertar(h As Worksheet, ByVal q As Long, ByVal h1 As Long, ByRef h2 As Long, ByRef n As Long) As Long
    Dim ultimo As Long, q2 As Long, modelo As Long, modelo2 As Long
    ultimo = h1 + n

    If q > ultimo Then
        ' Al final: se abre arriba del ultimo (asi queda dentro del area de impresion, del
        ' formato condicional y de las listas) y el ultimo baja.
        Dim nuevo As Long
        nuevo = Insertar(h, ultimo, h1, h2, n)
        CopiarDatos h, ultimo + 1, ultimo, h1, h2
        BorrarDatos h, ultimo + 1, h1, h2
        Insertar = ultimo + 1
        Exit Function
    End If

    Fila(h, q).Insert Shift:=xlDown
    h2 = h2 + 1
    q2 = h2 + (q - h1)
    Fila(h, q2).Insert Shift:=xlDown
    n = n + 1

    modelo = IIf(q > h1 + 1, q - 1, q + 1)
    modelo2 = IIf(q2 > h2 + 1, q2 - 1, q2 + 1)
    Fila(h, modelo).Copy Fila(h, q)
    Fila(h, modelo2).Copy Fila(h, q2)
    BorrarDatos h, q, h1, h2
    Insertar = q
End Function

' Los datos que se capturan (no las formulas) de un renglon a otro, en las dos tablas.
Private Sub CopiarDatos(h As Worksheet, ByVal de As Long, ByVal a As Long, ByVal h1 As Long, ByVal h2 As Long)
    Dim c As Variant
    For Each c In Array(2, 3, 4, 5, 6, 8, 9, 10, 11)
        h.Cells(a, c).Value = h.Cells(de, c).Value
    Next c
    h.Cells(h2 + (a - h1), 3).Value = h.Cells(h2 + (de - h1), 3).Value
End Sub

Private Sub BorrarDatos(h As Worksheet, ByVal r As Long, ByVal h1 As Long, ByVal h2 As Long)
    Dim c As Variant
    For Each c In Array(2, 3, 4, 5, 6, 8, 9, 10, 11)
        h.Cells(r, c).ClearContents
    Next c
    h.Cells(h2 + (r - h1), 3).ClearContents
End Sub

' Los altos de los renglones como en el formato (al mover celdas, el alto se queda en su lugar).
Private Sub Altos(h As Worksheet)
    Dim h1 As Long, h2 As Long, n As Long, r As Long
    If Not Tablas(h, h1, h2, n) Then Exit Sub
    h.Rows(h1).RowHeight = ALTO_ENCABEZADO
    h.Rows(h2).RowHeight = ALTO_ENCABEZADO
    h.Rows(h2 - 1).RowHeight = ALTO_BARRA
    h.Rows(h2 - 2).RowHeight = ALTO_ESPACIO
    For r = h1 + 1 To h1 + n
        h.Rows(r).RowHeight = ALTO_RENGLON
        h.Rows(h2 + (r - h1)).RowHeight = ALTO_RENGLON
    Next r
    ' Lo que quedo libre abajo, al alto normal.
    For r = h2 + n + 1 To h2 + n + 30
        If Application.WorksheetFunction.CountA(h.Rows(r)) = 0 Then h.Rows(r).RowHeight = h.StandardHeight
    Next r
End Sub

Private Function Fila(h As Worksheet, ByVal r As Long) As Range
    Set Fila = h.Range(h.Cells(r, COL_ID), h.Cells(r, COL_FIN))
End Function

Private Function Hoja() As Worksheet
    On Error Resume Next
    Set Hoja = ThisWorkbook.Worksheets("Cadenas y Castillos")
    If Hoja Is Nothing Then Set Hoja = ActiveSheet
End Function

' Las dos tablas: h1 y h2 = renglones de los encabezados «ID»; n = renglones de cada tabla.
Private Function Tablas(h As Worksheet, ByRef h1 As Long, ByRef h2 As Long, ByRef n As Long) As Boolean
    Dim r As Long
    h1 = 0: h2 = 0
    For r = 1 To 2000
        If Trim$(h.Cells(r, COL_ID).Text) = "ID" Then
            If h1 = 0 Then
                h1 = r
            Else
                h2 = r
                Exit For
            End If
        End If
    Next r
    ' Entre las dos: la tabla 1, un renglon de espacio y la barra de la tabla 2.
    n = h2 - h1 - 3
    Tablas = h1 > 0 And h2 > 0 And n >= 1
End Function

' «K-12» con prefijo «K» -> 12; otro prefijo -> 0.
Private Function Numero(ByVal id As String, ByVal prefijo As String) As Long
    Dim resto As String
    id = UCase$(Trim$(id))
    If Left$(id, Len(prefijo) + 1) <> prefijo & "-" Then Exit Function
    resto = Mid$(id, Len(prefijo) + 2)
    If Len(resto) > 0 And IsNumeric(resto) Then Numero = CLng(resto)
End Function
