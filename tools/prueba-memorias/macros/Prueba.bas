Attribute VB_Name = "Prueba"
Option Explicit

' Modulo de prueba del interprete de macros de CadLink (tools/prueba-memorias, seccion 7).
' Cada funcion devuelve un texto; la prueba lo compara con lo que da el VBA de Excel.

Public Type Punto
    x As Double
    y As Double
    nombre As String
    vals() As Long
End Type

Private mContador As Long

Public Function Doble(ByVal n As Long) As Long
    Doble = n * 2
End Function

Private Sub Incrementa(ByRef n As Long, Optional ByVal paso As Long = 1)
    n = n + paso
End Sub

Public Function PruebaByRef() As String
    Dim a As Long, b As Long
    a = 5: b = 5
    Incrementa a
    Incrementa (b)
    Incrementa a, paso:=10
    PruebaByRef = a & "," & b
End Function

Public Function PruebaArreglos() As String
    Dim v() As Double, i As Long, s As String
    ReDim v(1 To 3)
    For i = 1 To 3: v(i) = i * 1.5: Next i
    ReDim Preserve v(1 To 5)
    v(5) = 9
    For i = LBound(v) To UBound(v)
        s = s & v(i) & ";"
    Next
    Dim m(0 To 1, 0 To 2) As Long
    m(1, 2) = 7
    PruebaArreglos = s & "|" & UBound(m, 2) & "|" & m(1, 2) & "|" & UBound(Split("a,b,c", ","))
End Function

Public Function PruebaErrores() As String
    Dim r As String, x As Double
    On Error Resume Next
    x = 1 / 0
    r = Err.Number & ":"
    Err.Clear
    x = CDbl("no")
    r = r & Err.Number
    On Error GoTo Manejador
    Err.Raise 1234, , "mio"
    r = r & "no-llega"
Seguir:
    PruebaErrores = r
    Exit Function
Manejador:
    r = r & ":" & Err.Number & "=" & Err.Description
    Resume Seguir
End Function

Public Function PruebaSaltos() As String
    Dim i As Long, s As String
    For i = 1 To 6
        If i Mod 2 = 0 Then GoTo Siguiente
        s = s & i
Siguiente:
    Next i
    Do While Len(s) < 6
        s = s & "x"
        If Len(s) = 5 Then Exit Do
    Loop
    PruebaSaltos = s
End Function

Public Function PruebaSelect(ByVal v As Variant) As String
    Select Case v
        Case 1, 2: PruebaSelect = "uno-dos"
        Case 3 To 5: PruebaSelect = "tres-cinco"
        Case Is > 100: PruebaSelect = "grande"
        Case Else: PruebaSelect = "otro"
    End Select
End Function

Public Function PruebaSelectTexto(ByVal v As String) As String
    Select Case v
        Case "a" To "m": PruebaSelectTexto = "letra"
        Case "SI", "NO": PruebaSelectTexto = "respuesta"
        Case Else: PruebaSelectTexto = "otro"
    End Select
End Function

Public Function PruebaTipos() As String
    Dim p As Punto, q As Punto, lista(1 To 2) As Punto
    p.x = 1.5: p.nombre = "P"
    ReDim p.vals(0 To 2)
    p.vals(2) = 42
    q = p
    q.x = 9
    lista(2) = p
    With lista(2)
        .y = 3
    End With
    PruebaTipos = p.x & "/" & q.x & "/" & q.vals(2) & "/" & lista(2).y & "/" & lista(2).nombre
End Function

Public Function PruebaObjetos() As String
    Dim d As Object, c As New Collection, k As Variant, s As String
    Set d = CreateObject("Scripting.Dictionary")
    d.Add "b", 2
    d("a") = 1
    d.Item("b") = d("b") + 10
    For Each k In d.Keys
        s = s & k & "=" & d(k) & ";"
    Next k
    c.Add "uno"
    c.Add "dos", "k2"
    s = s & c.Count & c("k2") & c(1)
    If d.Exists("zz") Then s = s & "!"
    PruebaObjetos = s & "|" & d.Count & "|" & TypeName(d) & "|" & (c Is Nothing)
End Function

Public Function PruebaTextos() As String
    Dim s As String
    s = Trim$("  Hola Mundo  ")
    PruebaTextos = UCase(Left(s, 4)) & "|" & Mid(s, 6) & "|" & InStr(1, s, "mundo", vbTextCompare) & "|" & _
        Replace(s, "o", "0") & "|" & Format(1234.5, "#,##0.00") & "|" & Format(0.256, "0.0%") & "|" & _
        Val("  12.5 kN") & "|" & Round(2.5) & Round(3.5) & "|" & CLng(2.5) & "|" & (7 \ 2) & (7 Mod 3) & "|" & _
        IIf("abc" Like "a*", "si", "no") & "|" & Join(Split("x-y-z", "-"), "+") & "|" & ("B" < "a") & "|" & Len(CStr(1 / 3))
End Function

Public Function Factorial(ByVal n As Long) As Double
    If n <= 1 Then Factorial = 1 Else Factorial = n * Factorial(n - 1)
End Function

Public Function PruebaNumeros() As String
    Dim i As Integer, l As Long, d As Double, v As Variant
    l = 7 / 2
    i = 2.5
    d = 2 ^ 10
    v = "5" + 3
    PruebaNumeros = l & "|" & i & "|" & d & "|" & v & "|" & (True + 1) & "|" & (5 And 3) & "|" & CStr(True) & "|" & Factorial(10) & "|" & Doble(21)
End Function

Public Sub Contar()
    mContador = mContador + 1
End Sub

Public Function Contador() As Long
    Contador = mContador
End Function
