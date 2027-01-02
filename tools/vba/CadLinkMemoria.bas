Attribute VB_Name = "CadLinkMemoria"
Option Explicit

'==========================================================================================
' Lo que sale en la memoria de calculo (CadLink) y al imprimir, segun DATOS:
'
'  - DATOS E69: el refuerzo horizontal que sale en la revision por cortante sismico (hojas CS):
'      MALLA ELECTROSOLDADA  -> se ven las columnas de la malla (6.5.4)
'      VARILLAS EN JUNTAS    -> se ven las de las varillas en las juntas (6.5.3)
'      AMBOS                 -> las dos
'    y el area de impresion de cada hoja CS se acomoda a lo que se ve.
'  - DATOS E14 (numero de niveles): en RESUMEN y ENTREPISO se ocultan los niveles que el
'    edificio no tiene (si no tienen muros).
'
' Corre sola al cambiar E14 o E69 en DATOS (Worksheet_Change de la hoja DATOS). No borra ni
' cambia ningun calculo: solo oculta columnas y renglones y pone las areas de impresion.
'==========================================================================================

Private Const NIVELES As Long = 10

Public Sub AplicarFormatoMemoria()
    Dim n As Long, opcion As String, nv As Long, ws As Worksheet, c As Long, r As Long
    Dim conMuros As Boolean, calcAnt As Long

    On Error GoTo Fin
    Application.ScreenUpdating = False

    n = Val(ThisWorkbook.Worksheets("DATOS").Range("E14").Value)
    If n < 1 Or n > NIVELES Then n = NIVELES
    opcion = UCase$(Trim$(CStr(ThisWorkbook.Worksheets("DATOS").Range("E69").Value)))
    If opcion = "" Then opcion = "MALLA ELECTROSOLDADA"

    ' ---- Cortante sismico: malla o varillas en las juntas
    For nv = 1 To NIVELES
        Set ws = Nothing
        On Error Resume Next
        Set ws = ThisWorkbook.Worksheets("CS-" & CodigoNivel(nv))
        On Error GoTo Fin
        If Not ws Is Nothing Then
            ws.Range("AM:BA").EntireColumn.Hidden = (opcion = "VARILLAS EN JUNTAS")
            ws.Range("BB:BP").EntireColumn.Hidden = (opcion = "MALLA ELECTROSOLDADA")
            ' Las auxiliares de cada bloque siguen ocultas.
            ws.Range("AO:AO,AV:AX,BJ:BM").EntireColumn.Hidden = True
            PonerArea ws, AreasCortante(opcion)
        End If
    Next nv

    ' ---- RESUMEN: una columna por nivel (C = planta baja)
    With ThisWorkbook.Worksheets("RESUMEN")
        For c = 3 To 2 + NIVELES
            conMuros = Val(.Cells(8, c).Value) + Val(.Cells(9, c).Value) + Val(.Cells(10, c).Value) > 0
            .Columns(c).Hidden = (c - 2 > n) And Not conMuros
        Next c
    End With

    ' ---- ENTREPISO: dos renglones por nivel (X, Y) en las dos tablas
    With ThisWorkbook.Worksheets("ENTREPISO")
        For nv = 1 To NIVELES
            r = 5 + 2 * nv
            conMuros = Val(.Cells(r, 3).Value) + Val(.Cells(r + 1, 3).Value) > 0
            .Rows(r).Resize(2).Hidden = (nv > n) And Not conMuros
            .Rows(30 + 2 * nv).Resize(2).Hidden = (nv > n) And Not conMuros
        Next nv
    End With

Fin:
    Application.ScreenUpdating = True
End Sub

' Las areas de impresion de una hoja CS: cada bloque cabe a lo ancho de una hoja carta; la
' columna del muro (A) y los encabezados (4 a 8) se repiten en cada una.
Private Function AreasCortante(ByVal opcion As String) As String
    Select Case opcion
        Case "VARILLAS EN JUNTAS"
            AreasCortante = "$A$1:$AI$411,$AJ$1:$BH$411,$BI$1:$BS$411"
        Case "AMBOS"
            AreasCortante = "$A$1:$AI$411,$AJ$1:$AT$411,$AU$1:$BA$411,$BB$1:$BH$411,$BI$1:$BS$411"
        Case Else
            AreasCortante = "$A$1:$AI$411,$AJ$1:$AT$411,$AU$1:$BS$411"
    End Select
End Function

Private Sub PonerArea(ws As Worksheet, ByVal area As String)
    ' PageSetup pide la impresora; si no hay, se pone el nombre directo.
    On Error Resume Next
    ws.PageSetup.PrintArea = area
    If Err.Number <> 0 Then
        Dim partes As Variant, i As Long, ref As String
        Err.Clear
        partes = Split(area, ",")
        For i = LBound(partes) To UBound(partes)
            ref = ref & IIf(i > LBound(partes), ",", "") & "'" & ws.Name & "'!" & partes(i)
        Next i
        ws.Names.Add Name:="Print_Area", RefersTo:="=" & ref
    End If
End Sub

Private Function CodigoNivel(ByVal nv As Long) As String
    If nv = 1 Then CodigoNivel = "PB" Else CodigoNivel = (nv - 1) & "N"
End Function
