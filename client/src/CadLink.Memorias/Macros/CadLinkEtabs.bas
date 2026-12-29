Attribute VB_Name = "CadLinkEtabs"
'==========================================================================================
' CadLinkEtabs  -  lo que comparten los botones de CadLink que leen de ETABS los elementos de un
'                  libro y los calculan todos con sus hojas
'
' Escrito desde cero para CadLink. Como CadLinkTrabes y CadLinkModos, no está en el libro ni se
' escribe en él: CadLink lo agrega EN MEMORIA, junto con el módulo del libro que lo usa (CadLinkMuros
' en MUROS DE CONCRETO ARMADO - NTC 2023; después, los de columnas y zapatas), y lo corre con su
' intérprete. No tiene botones. Sus procedimientos se llaman con el nombre del módulo delante
' («CadLinkEtabs.Palabras(notas)»): así no se confunden con los de un libro que tenga otros con el
' mismo nombre. El archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   La conexión         SapModel: el ETABS abierto (GetObject y, si no responde, el Helper de la API),
'                       con el aviso de siempre si no hay. En CadLink las dos vías recorren la
'                       secuencia de conexión completa (la de STRUCTURAL DESIGN).
'   Las unidades        PonerKgfCm y DevolverUnidades: todo se lee en kgf-cm y ETABS se queda con las
'                       suyas.
'   Las notas           Palabras y TieneMarca: «muro  de concréto (eje 3)» tiene MURO DE CONCRETO;
'                       «MURO DE CONCRETOS» no. Palabras completas, sin mayúsculas, acentos ni signos.
'   Las combinaciones   DeLaLista: los nombres, como están en el modelo, de una lista separada por
'                       comas, sin distinguir espacios ni mayúsculas (la regla de la hoja ETABS de
'                       TRABES); y TieneSismo: si una combinación tiene un espectro de respuesta o un
'                       caso de un patrón de sismo, por su definición en ETABS y nunca por su nombre.
'   La salida           GuardarSalida, SeleccionarSalida y DevolverSalida: los casos y combinaciones
'                       seleccionados para los resultados (Results.Setup) quedan como estaban.
'   Las entradas        Guardar, Devolver y DevolverCelda: lo que tienen ahora unas celdas (valor o
'                       fórmula), para que cada elemento parta de la misma hoja y al final quede como
'                       estaba.
'   Las revisiones      RevisionesDe y NoCumplen: las de una hoja escrita con tools/hojas_ntc/libro.py
'                       (en B el nombre, en D «CUMPLE», «NO CUMPLE» o «N/A»).
'   Ordenar y contar    ClaveNatural, Ordenar (shell sort), Contar, PorClave y SinSaltoFinal.
'==========================================================================================
Option Explicit

Private Const PROGID As String = "CSI.ETABS.API.ETABSObject"
Private Const KGF_CM As Long = 14                 ' eUnits.kgf_cm_C

' Las celdas guardadas (Guardar): hoja, renglón, columna, lo de antes y si era fórmula.
Private gHoja() As String, gFila() As Long, gCol() As Long, gAntes() As Variant, gFormula() As Boolean, gN As Long

' Los casos y combinaciones seleccionados para la salida (GuardarSalida).
Private sNombres() As String, sEsCombo() As Boolean, sSel() As Boolean, sN As Long, sGuardada As Boolean

'========================================================================== LA CONEXIÓN
' El SapModel del ETABS abierto, o Nothing (y el aviso, si no es «silencioso»). Como Conectar de las
' macros de la empresa: GetObject y, si no responde, el Helper de la API.
Public Function SapModel(Optional ByVal silencioso As Boolean = False) As Object
    Dim app As Object, sm As Object

    On Error Resume Next
    Set app = GetObject(, PROGID)
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    If app Is Nothing Then
        Set app = CreateObject("ETABSv1.Helper").GetObject(PROGID)
        If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    End If
    If Not app Is Nothing Then
        Set sm = app.SapModel
        If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    End If
    On Error GoTo 0

    If sm Is Nothing And Not silencioso Then MsgBox "No se encontró ETABS abierto.", vbExclamation
    Set SapModel = sm
End Function

' Las unidades que tiene ETABS ahora; lo deja en kgf-cm (cm, kgf y kgf·cm en todo lo que se lea).
Public Function PonerKgfCm(sm As Object) As Long
    Dim ret As Long
    PonerKgfCm = sm.GetPresentUnits
    ret = sm.SetPresentUnits(KGF_CM)
End Function

' ETABS vuelve a sus unidades, pase lo que pase (también si la conexión ya no responde).
Public Sub DevolverUnidades(sm As Object, ByVal antes As Long)
    Dim ret As Long
    On Error Resume Next
    ret = sm.SetPresentUnits(antes)
    Err.Clear
    On Error GoTo 0
End Sub

'========================================================================== LAS NOTAS
' «muro  de concréto (eje 3)» → « MURO DE CONCRETO EJE 3 »: mayúsculas, sin acentos y una sola
' separación entre palabras, con un espacio al principio y al final para buscar palabras completas.
Public Function Palabras(ByVal t As String) As String
    Dim acentuadas As String, base As String, i As Long, ch As String, r As String
    t = UCase(t)
    acentuadas = "ÁÉÍÓÚÀÈÌÒÙÄËÏÖÜÂÊÎÔÛ"
    base = "AEIOUAEIOUAEIOUAEIOU"
    For i = 1 To Len(acentuadas)
        t = Replace(t, Mid(acentuadas, i, 1), Mid(base, i, 1))
    Next i
    For i = 1 To Len(t)
        ch = Mid(t, i, 1)
        If (ch >= "A" And ch <= "Z") Or (ch >= "0" And ch <= "9") Or ch = "Ñ" Then r = r & ch Else r = r & " "
    Next i
    Do While InStr(r, "  ") > 0
        r = Replace(r, "  ", " ")
    Loop
    Palabras = " " & Trim(r) & " "
End Function

' Si las notas de una sección traen la marca como palabras completas («MURO DE CONCRETO»).
Public Function TieneMarca(ByVal notas As String, ByVal marca As String) As Boolean
    TieneMarca = InStr(Palabras(notas), Palabras(marca)) > 0
End Function

'========================================================================== LAS COMBINACIONES
' Los nombres, como están en el modelo, de las combinaciones (o casos) de una lista «A, B, C» que
' existen; en «faltan», las que no, una por renglón. Se comparan sin espacios ni mayúsculas, como
' Combos del libro de trabes. Empty si no existe ninguna.
Public Function DeLaLista(sm As Object, ByVal lista As String, ByRef faltan As String) As Variant
    Dim partes As Variant, nk As Long, combos() As String, nc As Long, casos() As String
    Dim i As Long, j As Long, k As Long, ret As Long, sal() As String, hay As Boolean, buscado As String

    faltan = ""
    partes = Split(lista, ",")
    If UBound(partes) < 0 Then DeLaLista = Empty: Exit Function
    On Error Resume Next
    ret = sm.RespCombo.GetNameList(nk, combos)
    If Err.Number <> 0 Or ret <> 0 Then nk = 0
    Err.Clear
    ret = sm.LoadCases.GetNameList(nc, casos)
    If Err.Number <> 0 Or ret <> 0 Then nc = 0
    Err.Clear
    On Error GoTo 0

    ReDim sal(0 To UBound(partes))
    For i = 0 To UBound(partes)
        buscado = SinEspacios(CStr(partes(i)))
        If Len(buscado) > 0 Then
            hay = False
            For j = 0 To nk - 1
                If SinEspacios(combos(j)) = buscado Then sal(k) = combos(j): hay = True: Exit For
            Next j
            If Not hay Then
                For j = 0 To nc - 1
                    If SinEspacios(casos(j)) = buscado Then sal(k) = casos(j): hay = True: Exit For
                Next j
            End If
            If hay Then
                ' Una que se repite en la lista se lee una vez.
                For j = 0 To k - 1
                    If sal(j) = sal(k) Then hay = False: Exit For
                Next j
                If hay Then k = k + 1
            Else
                faltan = faltan & "  " & Trim(CStr(partes(i))) & vbCrLf
            End If
        End If
    Next i
    If k = 0 Then DeLaLista = Empty: Exit Function
    ReDim Preserve sal(0 To k - 1)
    DeLaLista = sal
End Function

Public Function SinEspacios(ByVal t As String) As String
    SinEspacios = UCase(Replace(Replace(Trim(t), " ", ""), vbTab, ""))
End Function

' Si una combinación (o un caso) tiene sismo: 1 sí, 0 no, -1 no se pudo saber. Sismo es un caso de
' espectro de respuesta, uno de historia en el tiempo o uno estático de un patrón de sismo (Quake),
' en ella o en las combinaciones que la forman; nunca se deduce del nombre (como CadLink.Etabs/
' FuerzasEtabs).
Public Function TieneSismo(sm As Object, ByVal nombre As String) As Long
    TieneSismo = Sismo(sm, nombre, 0)
End Function

Private Function Sismo(sm As Object, ByVal nombre As String, ByVal nivel As Long) As Long
    Dim n As Long, tipos() As Long, nombres() As String, sf() As Double, ret As Long, i As Long, r As Long, desconocido As Boolean, esCombo As Boolean

    If nivel > 12 Then Sismo = -1: Exit Function       ' una combinación que se contiene a sí misma
    On Error Resume Next
    ret = -1
    ret = sm.RespCombo.GetCaseList(nombre, n, tipos, nombres, sf)
    esCombo = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    If Not esCombo Then Sismo = CasoConSismo(sm, nombre): Exit Function

    For i = 0 To n - 1
        If CLng(tipos(i)) = 1 Then r = Sismo(sm, nombres(i), nivel + 1) Else r = CasoConSismo(sm, nombres(i))
        If r = 1 Then Sismo = 1: Exit Function
        If r = -1 Then desconocido = True
    Next i
    If desconocido Then Sismo = -1 Else Sismo = 0
End Function

' Un caso: espectro (eLoadCaseType 4) o historia en el tiempo (5 y 6) es sismo; modal (3) no; uno
' estático, si su patrón (el del mismo nombre, el que crea ETABS con cada patrón) es de sismo (5) o,
' si no hay patrón con su nombre, si alguno de los que carga lo es (DeSusPatrones).
Private Function CasoConSismo(sm As Object, ByVal caso As String) As Long
    Dim tipo As Long, subtipo As Long, ret As Long, tp As Long

    On Error Resume Next
    ret = -1
    ret = sm.LoadCases.GetTypeOAPI(caso, tipo, subtipo)
    If Err.Number <> 0 Or ret <> 0 Then Err.Clear: CasoConSismo = -1: Exit Function
    Select Case tipo
        Case 4, 5, 6
            CasoConSismo = 1
        Case 3
            CasoConSismo = 0
        Case Else
            ret = -1
            ret = sm.LoadPatterns.GetLoadType(caso, tp)
            If Err.Number = 0 And ret = 0 Then
                If tp = 5 Then CasoConSismo = 1 Else CasoConSismo = 0
            Else
                Err.Clear
                CasoConSismo = DeSusPatrones(sm, caso)
            End If
    End Select
    Err.Clear
End Function

' Un caso estático lineal cuyo patrón no se llama como él: los patrones que carga
' (LoadCases.StaticLinear.GetLoads). 1 si alguno es de sismo; 0 si se sabe el tipo de todos y
' ninguno lo es; -1 si no se pudo saber (una aceleración, un patrón que no contesta).
Private Function DeSusPatrones(sm As Object, ByVal caso As String) As Long
    Dim n As Long, tipos() As String, nombres() As String, sf() As Double, ret As Long, i As Long, tp As Long, sabidos As Long

    On Error Resume Next
    ret = -1
    ret = sm.LoadCases.StaticLinear.GetLoads(caso, n, tipos, nombres, sf)
    If Err.Number <> 0 Or ret <> 0 Or n = 0 Then Err.Clear: DeSusPatrones = -1: Exit Function
    For i = 0 To n - 1
        If UCase(Trim(tipos(i))) = "LOAD" Then
            ret = -1
            ret = sm.LoadPatterns.GetLoadType(nombres(i), tp)
            If Err.Number = 0 And ret = 0 Then
                If tp = 5 Then DeSusPatrones = 1: Exit Function
                sabidos = sabidos + 1
            End If
            Err.Clear
        End If
    Next i
    If sabidos = n Then DeSusPatrones = 0 Else DeSusPatrones = -1
End Function

'========================================================================== LA SALIDA
' Qué casos y combinaciones tiene ETABS seleccionados para los resultados, para dejarlos igual al
' terminar (DevolverSalida). Si ETABS no lo dice, no se guarda y no se devuelve.
Public Sub GuardarSalida(sm As Object)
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

' Solo esas combinaciones (o casos) para los resultados; cuántas aceptó ETABS.
Public Function SeleccionarSalida(sm As Object, nombres As Variant) As Long
    Dim i As Long, ret As Long, k As Long
    ret = sm.Results.Setup.DeselectAllCasesAndCombosForOutput
    For i = LBound(nombres) To UBound(nombres)
        ret = sm.Results.Setup.SetComboSelectedForOutput(CStr(nombres(i)), True)
        If ret <> 0 Then ret = sm.Results.Setup.SetCaseSelectedForOutput(CStr(nombres(i)), True)
        If ret = 0 Then k = k + 1
    Next i
    SeleccionarSalida = k
End Function

' Los casos y combinaciones para los resultados, como estaban en GuardarSalida.
Public Sub DevolverSalida(sm As Object)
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

'========================================================================== LAS ENTRADAS
' Guarda lo que tienen ahora las celdas de unos rangos (un arreglo de Range), en ese orden: la
' fórmula si la tienen, si no el valor. DevolverCelda(k) deja como estaba la k-ésima (desde 1) y
' Devolver, todas. Cuántas son.
Public Function Guardar(rangos As Variant) As Long
    Dim i As Long, f As Long, c As Long, r As Object, k As Long, cuantas As Long
    For i = LBound(rangos) To UBound(rangos)
        Set r = rangos(i)
        cuantas = cuantas + r.Rows.Count * r.Columns.Count
    Next i
    ReDim gHoja(1 To cuantas): ReDim gFila(1 To cuantas): ReDim gCol(1 To cuantas): ReDim gAntes(1 To cuantas): ReDim gFormula(1 To cuantas)
    For i = LBound(rangos) To UBound(rangos)
        Set r = rangos(i)
        For f = 1 To r.Rows.Count
            For c = 1 To r.Columns.Count
                k = k + 1
                gHoja(k) = r.Worksheet.Name
                gFila(k) = r.Row + f - 1
                gCol(k) = r.Column + c - 1
                gFormula(k) = r.Cells(f, c).HasFormula
                If gFormula(k) Then gAntes(k) = r.Cells(f, c).Formula Else gAntes(k) = r.Cells(f, c).Value
            Next c
        Next f
    Next i
    gN = cuantas
    Guardar = cuantas
End Function

' La k-ésima celda guardada, como estaba: la fórmula, o el valor (un texto que parece número se
' queda texto).
Public Sub DevolverCelda(ByVal k As Long)
    Dim v As Variant, celda As Object
    If k < 1 Or k > gN Then Exit Sub
    Set celda = ThisWorkbook.Worksheets(gHoja(k)).Cells(gFila(k), gCol(k))
    v = gAntes(k)
    If gFormula(k) Then
        celda.Formula = v
    ElseIf VarType(v) = vbString And IsNumeric(v) Then
        celda.Value = "'" & v
    Else
        celda.Value = v
    End If
End Sub

Public Sub Devolver()
    Dim k As Long
    For k = 1 To gN
        DevolverCelda k
    Next k
End Sub

'========================================================================== LAS REVISIONES
' Los renglones de las revisiones de una hoja escrita con libro.py: los que tienen en la columna D
' una fórmula que da «CUMPLE», «NO CUMPLE» o «N/A»; su nombre es el texto de la columna B sin
' «Revisión: ». Se buscan en la hoja (no en una lista fija), así cuenta también una revisión que se
' le agregue al libro. Devuelve un arreglo de dos renglones: (1, i) el renglón y (2, i) el nombre.
Public Function RevisionesDe(ws As Object) As Variant
    Dim ultima As Long, fs As Variant, bs As Variant, f As Long, n As Long, t As String, r() As Variant, nom As String

    ultima = ws.UsedRange.Row + ws.UsedRange.Rows.Count - 1
    fs = ws.Range(ws.Cells(1, 4), ws.Cells(ultima, 4)).Formula
    bs = ws.Range(ws.Cells(1, 2), ws.Cells(ultima, 2)).Value
    For f = 1 To ultima
        t = CStr(fs(f, 1))
        If Left(t, 1) = "=" And InStr(1, t, "CUMPLE", vbTextCompare) > 0 Then n = n + 1
    Next f
    If n = 0 Then RevisionesDe = Empty: Exit Function
    ReDim r(1 To 2, 1 To n)
    n = 0
    For f = 1 To ultima
        t = CStr(fs(f, 1))
        If Left(t, 1) = "=" And InStr(1, t, "CUMPLE", vbTextCompare) > 0 Then
            n = n + 1
            nom = Trim(CStr(bs(f, 1)))
            If LCase(Left(nom, 10)) = "revisión: " Then nom = Trim(Mid(nom, 11))
            If Right(nom, 1) = "=" Then nom = Trim(Left(nom, Len(nom) - 1))
            If Len(nom) = 0 Then nom = "D" & f
            r(1, n) = f: r(2, n) = nom
        End If
    Next f
    RevisionesDe = r
End Function

' Las revisiones que dicen NO CUMPLE ahora (o dan error), por su nombre, separadas por « · ».
Public Function NoCumplen(ws As Object, revisiones As Variant) As String
    Dim primera As Long, ultima As Long, vs As Variant, k As Long, v As Variant, r As String
    If IsEmpty(revisiones) Then Exit Function
    primera = revisiones(1, 1): ultima = revisiones(1, UBound(revisiones, 2))
    vs = ws.Range(ws.Cells(primera, 4), ws.Cells(ultima, 4)).Value
    For k = 1 To UBound(revisiones, 2)
        v = vs(revisiones(1, k) - primera + 1, 1)
        If IsError(v) Then
            r = r & IIf(Len(r) > 0, " · ", "") & revisiones(2, k) & " (la fórmula da error)"
        ElseIf UCase(Trim(CStr(v))) = "NO CUMPLE" Then
            r = r & IIf(Len(r) > 0, " · ", "") & revisiones(2, k)
        End If
    Next k
    NoCumplen = r
End Function

'========================================================================== ORDENAR Y CONTAR
' Para ordenar como se leen las etiquetas: cada número con diez cifras (M2 antes que M10).
Public Function ClaveNatural(ByVal t As String) As String
    Dim i As Long, ch As String, num As String, r As String
    For i = 1 To Len(t)
        ch = Mid(t, i, 1)
        If ch >= "0" And ch <= "9" Then
            num = num & ch
        Else
            If Len(num) > 0 Then r = r & Right(String(10, "0") & num, 10): num = ""
            r = r & UCase(ch)
        End If
    Next i
    If Len(num) > 0 Then r = r & Right(String(10, "0") & num, 10)
    ClaveNatural = r
End Function

' Shell sort de las claves (1 a n) y del orden con ellas: con cientos de elementos, un ordenamiento
' de n² se nota en el intérprete.
Public Sub Ordenar(claves() As String, orden() As Long, ByVal n As Long)
    Dim salto As Long, i As Long, j As Long, k As String, o As Long
    salto = 1
    Do While salto < n \ 3
        salto = 3 * salto + 1
    Loop
    Do While salto >= 1
        For i = salto + 1 To n
            k = claves(i): o = orden(i)
            j = i
            Do While j > salto
                If claves(j - salto) <= k Then Exit Do
                claves(j) = claves(j - salto): orden(j) = orden(j - salto)
                j = j - salto
            Loop
            claves(j) = k: orden(j) = o
        Next i
        salto = salto \ 3
    Loop
End Sub

Public Sub Contar(d As Object, ByVal clave As String, Optional ByVal cuanto As Long = 1)
    If d.Exists(clave) Then d(clave) = d(clave) + cuanto Else d.Add clave, cuanto
End Sub

' «MURO25: 12 · MURO20: 8», las claves en orden natural.
Public Function PorClave(d As Object) As String
    Dim k As Variant, claves() As String, orden() As Long, nombres() As String, i As Long, n As Long, r As String
    n = d.Count
    If n = 0 Then Exit Function
    ReDim claves(1 To n): ReDim orden(1 To n): ReDim nombres(1 To n)
    For Each k In d.Keys
        i = i + 1
        nombres(i) = CStr(k): claves(i) = ClaveNatural(CStr(k)): orden(i) = i
    Next k
    Ordenar claves, orden, n
    For i = 1 To n
        r = r & IIf(i > 1, " · ", "") & nombres(orden(i)) & ": " & d(nombres(orden(i)))
    Next i
    PorClave = r
End Function

' Cuántos hay en un diccionario de cuentas.
Public Function Total(d As Object) As Long
    Dim k As Variant
    For Each k In d.Keys
        Total = Total + d(k)
    Next k
End Function

Public Function SinSaltoFinal(ByVal t As String) As String
    Do While Right(t, 2) = vbCrLf
        t = Left(t, Len(t) - 2)
    Loop
    SinSaltoFinal = t
End Function
