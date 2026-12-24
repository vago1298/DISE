Attribute VB_Name = "PruebaExcel"
Option Explicit

' Prueba del Excel de CadLink (tools/prueba-memorias, seccion 7): lo que escribe una macro en el
' libro (valores, formulas, formato, combinadas, anchos, renglones ocultos, listas) debe quedar en
' el archivo como lo dejaria Excel. Trabaja en una zona vacia de la primera hoja (columnas Z a AC).

Public Function Escribir() As String
    Dim ws As Worksheet
    Set ws = ThisWorkbook.Worksheets(1)
    ws.Range("Z1").Value = 5
    ws.Range("Z2").Formula = "=Z1*2"
    ws.Range("AA1:AA3").Formula = "=Z1+1"
    ws.Cells(4, 26).Value = "'007"
    ws.Range("Z5").Value = "12.5"
    ws.Range("Z6:AA7").Value = ws.Range("Z1:AA2").Value
    Escribir = ws.Range("Z2").Value & "|" & ws.Range("AA3").Formula & "|" & ws.Range("Z4").Value & "|" & _
               TypeName(ws.Range("Z5").Value) & "|" & ws.Range("Z1").End(xlDown).Row & "|" & ws.Range("Z7").Value & "|" & _
               ws.Cells(ws.Rows.Count, 26).End(xlUp).Row
End Function

Public Function Formato() As String
    Dim ws As Worksheet
    Set ws = ThisWorkbook.Worksheets(1)
    With ws.Range("Z1:AB3")
        .Font.Bold = True
        .Font.Color = RGB(255, 0, 0)
        .Interior.Color = RGB(0, 255, 0)
        .Borders.LineStyle = xlContinuous
        .NumberFormat = "0.000"
        .HorizontalAlignment = xlCenter
    End With
    ws.Range("Z3").Borders(xlEdgeBottom).Weight = xlMedium
    ws.Range("Z10:AB10").Merge
    ws.Columns("Z").ColumnWidth = 20
    ws.Rows(30).Hidden = True
    ws.Rows(31).RowHeight = 40
    With ws.Range("AC1").Validation
        .Delete
        .Add Type:=xlValidateList, AlertStyle:=xlValidAlertStop, Operator:=xlBetween, Formula1:="SI,NO"
        .InputMessage = "Elige"
    End With
    Formato = ws.Range("Z1").Font.Bold & "|" & ws.Range("Z1").Interior.Color & "|" & ws.Range("Z2").Text & "|" & _
              ws.Range("Z10").MergeArea.Address & "|" & ws.Columns("Z").ColumnWidth & "|" & ws.Rows(30).Hidden & "|" & ws.Range("Z3").Borders(xlEdgeBottom).Weight
End Function

Public Function Nombres() As String
    ThisWorkbook.Names.Add Name:="prueba_macro", RefersTo:="='" & ThisWorkbook.Worksheets(1).Name & "'!$Z$1:$Z$2"
    Nombres = ThisWorkbook.Names("prueba_macro").RefersToRange.Cells(2, 1).Value & "|" & Application.WorksheetFunction.Sum(ThisWorkbook.Worksheets(1).Range("Z1:Z2"))
End Function

Public Function Buscar() As String
    Dim ws As Worksheet, c As Range
    Set ws = ThisWorkbook.Worksheets(1)
    Set c = ws.Range("Z1:AA10").Find(What:="007", LookAt:=xlWhole)
    If c Is Nothing Then Buscar = "nada" Else Buscar = c.Address(False, False)
End Function
