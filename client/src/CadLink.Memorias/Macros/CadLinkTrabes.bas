Attribute VB_Name = "CadLinkTrabes"
'==========================================================================================
' CadLinkTrabes  -  todas las trabes de concreto del modelo de ETABS, de un jalón
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA a las macros de «TRABES DE CONCRETO» cuando lee su proyecto de VBA (el libro se
' reconoce por su módulo ModTrabesETABS y sus hojas TRABE y ETABS, no por el nombre del archivo) y
' lo corre con su intérprete, como los demás botones. Por eso el libro guardado y el que sale con
' «Exportar a Excel» llevan las macros de la empresa tal cual (el mismo xl/vbaProject.bin), y en
' Excel solo salen sus botones de siempre. El archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerTodasLasTrabesDeConcreto (hoja ETABS)
'       Un renglón por cada frame del modelo abierto cuya sección diga «TRABE DE CONCRETO» en sus
'       notas (Define > Section Properties > Frame Sections > la sección > Notes), sin distinguir
'       mayúsculas, acentos ni espacios de más. Las contratrabes no (CONTRATRABE, o CONTRA antes de
'       TRABE: «CONTRA TRABE DE CONCRETO», «Contra-trabe…»): se diseñan en su propio módulo, y el cuadro
'       dice cuántas se saltaron. El renglón de 40 columnas lo arma LeerFrame del libro,
'       el mismo de «Leer trabes seleccionadas», con las combinaciones de D7 y en kgf-cm; al terminar,
'       ETABS se queda con las unidades que tenía. Van del piso más alto al más bajo, como los lista
'       ETABS, y en cada piso por etiqueta (B2 antes que B10).
'   CalcularTodasLasTrabes (hoja ETABS)
'       Cada renglón de la hoja ETABS va a la hoja TRABE (los mismos renglones y celdas que «Enviar
'       renglón activo a TRABE»), se calcula y su resumen se escribe a la derecha de la tabla (AQ:BD;
'       AP queda vacía): si cumple, qué revisiones no, el armado y los estribos que da la hoja, las D/C
'       de flexión y de cortante y la flecha. Al final la hoja TRABE queda como estaba.
'
'   Lo que se usa del libro (sin cambiarlo): Conectar (los mismos avisos con ETABS cerrado) y LeerFrame
'   (el mismo renglón), por Application.Run. Lo que escribe en TRABE no se le pide a EnviarFila sino que
'   se hace aquí con sus mismas reglas, porque CadLink tiene que saber qué celdas toca para dejar TRABE
'   como estaba y para que cada trabe parta de la misma hoja: así el resumen de una trabe no depende
'   de cuál se calculó antes (una trabe sin b se calcula con la b de TRABE, no con la de la anterior).
'==========================================================================================
Option Explicit

Private Const H_ETB As String = "ETABS"
Private Const H_TRB As String = "TRABE"
Private Const FILA0 As Long = 11          ' primer renglón de trabes en la hoja ETABS (el de ModTrabesETABS)
Private Const NC As Long = 40             ' columnas de un renglón: B..AO
Private Const COL_RES As Long = 43        ' AQ: aquí empieza el resumen; AP queda vacía
Private Const NRES As Long = 14           ' columnas del resumen: AQ..BD
Private Const KGF_CM As Long = 14         ' eUnits.kgf_cm_C, como ModTrabesETABS
Private Const MARCA As String = "TRABE DE CONCRETO"
Private Const MAX_NOMBRES As Long = 40    ' cuántos nombres caben en un cuadro antes de decir «y N más»

' Las celdas de TRABE que llena un renglón (Entradas): renglón, columna, lo que tenían antes de
' calcular y si era fórmula (una fórmula escrita en CadLink vuelve como fórmula).
Private eFila() As Long, eCol() As Long, eAntes() As Variant, eFormula() As Boolean

' Las revisiones de TRABE (Revisiones): renglón, columna y el nombre con que se dicen.
Private rFila() As Long, rCol() As Long, rNombre() As String, nRev As Long

'========================================================================== LEER DE ETABS
Public Sub LeerTodasLasTrabesDeConcreto()
    Dim sm As Object, ws As Object, cmb As Variant, faltan As String, ret As Long, prev As Long, ok As Boolean, msg As String
    Dim n As Long, nom() As String, sec() As String, pis() As String, pt1() As String, pt2() As String
    Dim x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double
    Dim ang() As Double, dx1() As Double, dx2() As Double, dy1() As Double, dy2() As Double, dz1() As Double, dz2() As Double, card() As Long
    Dim clase As Object, nivel As Object, secciones As Object, noRect As Object, ilegibles As Object, contras As Object
    Dim filas() As Variant, claves() As String, orden() As Long, nF As Long, f As Variant, z As Double
    Dim sinRes As String, nSinRes As Long, lab As String, piso As String, i As Long, j As Long, ultima As Long
    Dim datos() As Variant, t0 As Double

    t0 = Timer
    Set sm = Application.Run("ModTrabesETABS.Conectar")
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en ETABS.", vbExclamation: Exit Sub
    cmb = CombinacionesDeD7(sm, faltan)
    If IsEmpty(cmb) Then MsgBox "Ninguna combinación de la lista existe en el modelo:" & vbCrLf & faltan, vbExclamation: Exit Sub

    ' Todo en kgf-cm (LeerFrame cuenta con eso, como en «Leer trabes seleccionadas»); las unidades
    ' del modelo regresan pase lo que pase (Restaurar).
    prev = sm.GetPresentUnits
    ret = sm.SetPresentUnits(KGF_CM)
    On Error GoTo Falla

    ' Todos los frames de un jalón: nombre, sección, piso y las coordenadas de sus nudos (para saber
    ' qué tan alto está cada piso y ordenarlos de arriba hacia abajo).
    ret = sm.FrameObj.GetAllFrames(n, nom, sec, pis, pt1, pt2, x1, y1, z1, x2, y2, z2, ang, dx1, dx2, dy1, dy2, dz1, dz2, card)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de frames (FrameObj.GetAllFrames)"

    ' Cada sección se lee una vez: 0 no es trabe, 1 trabe rectangular, 2 trabe no rectangular,
    ' 3 sus notas no se pudieron leer, 4 contratrabe.
    Set clase = CreateObject("Scripting.Dictionary")
    For i = 0 To n - 1
        If Not clase.Exists(sec(i)) Then
            ' Los frames sin sección («None», los de ayuda del modelo) no son trabes: ni se preguntan.
            If Len(Trim(sec(i))) = 0 Or UCase(Trim(sec(i))) = "NONE" Then clase.Add sec(i), 0 Else clase.Add sec(i), ClaseDeSeccion(sm, sec(i))
        End If
    Next i

    Set nivel = CreateObject("Scripting.Dictionary")
    Set noRect = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    Set contras = CreateObject("Scripting.Dictionary")
    ReDim filas(1 To n + 1)
    For i = 0 To n - 1
        Select Case clase(sec(i))
            Case 1
                f = Empty
                On Error Resume Next
                f = Application.Run("ModTrabesETABS.LeerFrame", sm, nom(i), cmb)
                If Err.Number <> 0 Then f = Empty
                On Error GoTo Falla
                If IsEmpty(f) Then
                    ' Sin resultados (o ETABS no los dio): se cuenta y se dice al final, con su etiqueta.
                    nSinRes = nSinRes + 1
                    If nSinRes <= MAX_NOMBRES Then
                        lab = "": piso = pis(i)
                        On Error Resume Next
                        ret = sm.FrameObj.GetLabelFromName(nom(i), lab, piso)
                        On Error GoTo Falla
                        If Len(lab) = 0 Then lab = nom(i)
                        sinRes = sinRes & IIf(nSinRes > 1, ", ", "") & lab & " (" & piso & ")"
                    End If
                Else
                    nF = nF + 1
                    filas(nF) = f
                    ' Lo alto del piso: el nudo más alto de sus trabes.
                    z = z1(i)
                    If z2(i) > z Then z = z2(i)
                    If Not nivel.Exists(CStr(f(1))) Then
                        nivel.Add CStr(f(1)), z
                    ElseIf z > nivel(CStr(f(1))) Then
                        nivel(CStr(f(1))) = z
                    End If
                End If
            Case 2
                Contar noRect, sec(i)
            Case 3
                Contar ilegibles, sec(i)
            Case 4
                Contar contras, sec(i)
        End Select
    Next i
    ok = True

Restaurar:
    On Error Resume Next
    ret = sm.SetPresentUnits(prev)
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de ETABS (" & msg & ")." & vbCrLf & "ETABS se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    If nF = 0 Then
        msg = "No se leyó ninguna trabe: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If contras.Count > 0 Then msg = msg & Contratrabes(contras) & vbCrLf & vbCrLf
        If noRect.Count = 0 And ilegibles.Count = 0 And nSinRes = 0 Then
            msg = msg & "Ninguna sección de frame dice «" & MARCA & "» en sus notas. Márquelas en ETABS: " & _
                  "Define > Section Properties > Frame Sections > la sección > Notes > «" & MARCA & "»."
        Else
            msg = msg & Omitidos(noRect, ilegibles, nSinRes, sinRes)
        End If
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    ' Del piso más alto al más bajo (como los lista ETABS) y, en cada piso, por etiqueta.
    ReDim claves(1 To nF)
    ReDim orden(1 To nF)
    For i = 1 To nF
        f = filas(i)
        claves(i) = Format(1000000000# - nivel(CStr(f(1))), "0000000000.000") & "|" & UCase(CStr(f(1))) & "|" & ClaveNatural(CStr(f(0))) & "|" & ClaveNatural(CStr(f(2)))
        orden(i) = i
    Next i
    Ordenar claves, orden, nF

    ' Lo leído antes (y los resultados de «CALCULAR TODAS LAS TRABES») se borra; los encabezados no.
    Set ws = ThisWorkbook.Worksheets(H_ETB)
    ultima = ws.Cells(ws.Rows.Count, 4).End(xlUp).Row
    If ultima < FILA0 + 2000 Then ultima = FILA0 + 2000
    ws.Range(ws.Cells(FILA0, 2), ws.Cells(ultima, 1 + NC)).ClearContents
    ws.Range(ws.Cells(FILA0, COL_RES), ws.Cells(ultima, COL_RES + NRES - 1)).ClearContents

    ReDim datos(1 To nF, 1 To NC)
    Set secciones = CreateObject("Scripting.Dictionary")
    For i = 1 To nF
        f = filas(orden(i))
        For j = 0 To NC - 1
            datos(i, j + 1) = f(j)
        Next j
        Contar secciones, CStr(f(4))
    Next i
    ws.Range(ws.Cells(FILA0, 2), ws.Cells(FILA0 + nF - 1, 1 + NC)).Value = datos

    msg = nF & IIf(nF = 1, " trabe de concreto leída", " trabes de concreto leídas") & " de ETABS (" & Format(Timer - t0, "0.0") & " s):" & vbCrLf & PorSeccion(secciones)
    If contras.Count > 0 Then msg = msg & vbCrLf & vbCrLf & Contratrabes(contras)
    If noRect.Count > 0 Or ilegibles.Count > 0 Or nSinRes > 0 Then msg = msg & vbCrLf & vbCrLf & Omitidos(noRect, ilegibles, nSinRes, sinRes)
    If Len(faltan) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & SinSaltoFinal(faltan)
    msg = msg & vbCrLf & vbCrLf & "Pulse «CALCULAR TODAS LAS TRABES» para revisarlas con la hoja TRABE."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Los nombres reales de las combinaciones de D7 que existen en el modelo, con la regla de Combos del
' libro (sin espacios ni mayúsculas). Se escribe aquí porque Application.Run no devuelve los ByRef:
' sin esto no se sabría cuáles faltan.
Private Function CombinacionesDeD7(sm As Object, ByRef faltan As String) As Variant
    Dim lista As Variant, n As Long, nn() As String, i As Long, j As Long, ret As Long, sal() As String, k As Long, hay As Boolean
    lista = Split(CStr(ThisWorkbook.Worksheets(H_ETB).Range("D7").Value), ",")
    ret = sm.RespCombo.GetNameList(n, nn)
    If UBound(lista) < 0 Then CombinacionesDeD7 = Empty: Exit Function
    ReDim sal(0 To UBound(lista))
    For i = 0 To UBound(lista)
        hay = False
        For j = 0 To n - 1
            If SinEspacios(nn(j)) = SinEspacios(CStr(lista(i))) Then sal(k) = nn(j): k = k + 1: hay = True: Exit For
        Next j
        If Not hay And Len(Trim(lista(i))) > 0 Then faltan = faltan & "  " & Trim(lista(i)) & vbCrLf
    Next i
    If k = 0 Then CombinacionesDeD7 = Empty: Exit Function
    ReDim Preserve sal(0 To k - 1)
    CombinacionesDeD7 = sal
End Function

Private Function SinEspacios(ByVal t As String) As String
    SinEspacios = UCase(Replace(Replace(Trim(t), " ", ""), vbTab, ""))
End Function

' Qué es una sección para esta lectura: 0 no es trabe de concreto, 1 trabe rectangular (la que
' calcula la hoja TRABE), 2 trabe que no es rectangular, 3 sus notas no se pudieron leer, 4 una
' contratrabe (se salta y se cuenta). Las notas
' vienen en el «Get» de cada forma, así que primero se pregunta la forma (GetTypeOAPI); si ETABS no
' lo sabe decir, se prueba como rectangular, que es lo que hace LeerFrame.
Private Function ClaseDeSeccion(sm As Object, ByVal nombre As String) As Long
    Dim tipo As Long, ret As Long, notas As String, leidas As Boolean
    Dim fn As String, mat As String, t3 As Double, t2 As Double, tf As Double, tw As Double, t2b As Double, tfb As Double, tw2 As Double
    Dim col As Long, guid As String, m2 As Boolean, m3 As Boolean, nI As Long, formas() As String, tiposF() As Long, diseno As Long

    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(nombre, tipo)
    If Err.Number <> 0 Or ret <> 0 Then tipo = 8
    Err.Clear
    ret = -1
    Select Case tipo
        Case 8: ret = sm.PropFrame.GetRectangle(nombre, fn, mat, t3, t2, col, notas, guid)
        Case 9: ret = sm.PropFrame.GetCircle(nombre, fn, mat, t3, col, notas, guid)
        Case 1
            ' GetISection es el nombre en la API de ETABS (desde 2015) y en la de SAP2000; GetI, el de las
            ' versiones viejas, solo si ese no está.
            ret = sm.PropFrame.GetISection(nombre, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
            If Err.Number <> 0 Then Err.Clear: ret = -1: ret = sm.PropFrame.GetI(nombre, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
        Case 2: ret = sm.PropFrame.GetChannel(nombre, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 3: ret = sm.PropFrame.GetTee(nombre, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 4: ret = sm.PropFrame.GetAngle(nombre, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 6: ret = sm.PropFrame.GetTube(nombre, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 7: ret = sm.PropFrame.GetPipe(nombre, fn, mat, t3, tw, col, notas, guid)
        Case 13: ret = sm.PropFrame.GetSDSection(nombre, mat, nI, formas, tiposF, diseno, col, notas, guid)
        Case 28: ret = sm.PropFrame.GetConcreteL(nombre, fn, mat, t3, t2, tf, tw, tw2, m2, m3, col, notas, guid)
        Case 35: ret = sm.PropFrame.GetConcreteTee(nombre, fn, mat, t3, t2, tf, tw, tw2, m3, col, notas, guid)
    End Select
    leidas = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0

    If Not leidas Then ClaseDeSeccion = 3: Exit Function
    If EsContratrabe(notas) Then ClaseDeSeccion = 4: Exit Function
    If InStr(Palabras(notas), " " & MARCA & " ") = 0 Then ClaseDeSeccion = 0: Exit Function
    If tipo = 8 And t3 > 0 Then ClaseDeSeccion = 1 Else ClaseDeSeccion = 2
End Function

' Una contratrabe: una palabra de las notas que empieza con CONTRATRABE («CONTRATRABE DE CONCRETO»,
' «contratrabes»), o CONTRA antes de TRABE («CONTRA TRABE DE CONCRETO», «Contra-trabe»). Las de la
' cimentación se diseñan en su propio módulo: no se leen aunque digan «TRABE DE CONCRETO».
Private Function EsContratrabe(ByVal notas As String) As Boolean
    Dim w As Variant, i As Long, contra As Boolean
    w = Split(Trim(Palabras(notas)), " ")
    For i = 0 To UBound(w)
        If Left(w(i), 11) = "CONTRATRABE" Then EsContratrabe = True: Exit Function
        If w(i) = "CONTRA" Then contra = True
        If contra And (w(i) = "TRABE" Or w(i) = "TRABES") Then EsContratrabe = True: Exit Function
    Next i
End Function

' «Se saltaron 3 contratrabes (CT40X80: 1 · …): las contratrabes se diseñan en su propio módulo.»
Private Function Contratrabes(d As Object) As String
    Dim k As Variant, n As Long
    For Each k In d.Keys
        n = n + d(k)
    Next k
    Contratrabes = "Se " & IIf(n = 1, "saltó 1 contratrabe", "saltaron " & n & " contratrabes") & " (" & PorSeccion(d) & "): las contratrabes se diseñan en su propio módulo."
End Function

' «trabe  de concreto (eje B)» → « TRABE DE CONCRETO EJE B »: mayúsculas, sin acentos y una sola
' separación entre palabras. La marca se busca como palabras completas: CONTRATRABE no es TRABE (y
' antes se pregunta si es contratrabe: EsContratrabe).
Private Function Palabras(ByVal t As String) As String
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

' Para ordenar como se leen las etiquetas: cada número con diez cifras (B2 antes que B10).
Private Function ClaveNatural(ByVal t As String) As String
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

' Shell sort de las claves (y del orden con ellas): con cientos de trabes, un ordenamiento simple de
' n² se nota en el intérprete.
Private Sub Ordenar(claves() As String, orden() As Long, ByVal n As Long)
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

Private Sub Contar(d As Object, ByVal clave As String)
    If d.Exists(clave) Then d(clave) = d(clave) + 1 Else d.Add clave, 1
End Sub

' «T25X50: 12 · T30X60: 8», las secciones en orden natural.
Private Function PorSeccion(d As Object) As String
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
    PorSeccion = r
End Function

' Lo que no entró, contado y con nombre: no se omite nada callado.
Private Function Omitidos(noRect As Object, ilegibles As Object, ByVal nSinRes As Long, ByVal sinRes As String) As String
    Dim r As String, k As Variant, total As Long
    If noRect.Count > 0 Then
        total = 0
        For Each k In noRect.Keys
            total = total + noRect(k)
        Next k
        r = r & "  · " & total & IIf(total = 1, " frame", " frames") & " con «" & MARCA & "» en una sección que no es rectangular (" & PorSeccion(noRect) & "): la hoja TRABE calcula secciones rectangulares." & vbCrLf
    End If
    If ilegibles.Count > 0 Then
        total = 0
        For Each k In ilegibles.Keys
            total = total + ilegibles(k)
        Next k
        r = r & "  · " & ilegibles.Count & IIf(ilegibles.Count = 1, " sección", " secciones") & " cuyas notas no se pudieron leer (" & PorSeccion(ilegibles) & "; " & total & IIf(total = 1, " frame", " frames") & "): no se sabe si son trabes." & vbCrLf
    End If
    If nSinRes > 0 Then
        r = r & "  · " & nSinRes & IIf(nSinRes = 1, " trabe", " trabes") & " sin resultados en las combinaciones: " & sinRes & IIf(nSinRes > MAX_NOMBRES, " y " & (nSinRes - MAX_NOMBRES) & " más", "") & "." & vbCrLf
    End If
    Omitidos = "No se leyeron:" & vbCrLf & SinSaltoFinal(r)
End Function

Private Function SinSaltoFinal(ByVal t As String) As String
    Do While Right(t, 2) = vbCrLf
        t = Left(t, Len(t) - 2)
    Loop
    SinSaltoFinal = t
End Function

'========================================================================== CALCULAR TODAS
Public Sub CalcularTodasLasTrabes()
    Dim we As Object, wt As Object, ultima As Long, n As Long, i As Long, j As Long, k As Long, t0 As Double
    Dim datos As Variant, f(0 To 39) As Variant, r() As Variant, falta As String, lista As String
    Dim cumplen As Long, noCumplen As Long, cuales As String, encabezados As Variant, anchos As Variant

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wt = ThisWorkbook.Worksheets(H_TRB)
    ultima = we.Cells(we.Rows.Count, 4).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene trabes. Pulse «LEER DE ETABS TODAS LAS TRABES DE CONCRETO» (o «Leer trabes seleccionadas»).", vbExclamation
        Exit Sub
    End If
    falta = HojaTrabeConocida(wt)
    If Len(falta) > 0 Then MsgBox "La hoja TRABE no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    Entradas wt
    Revisiones wt

    ' Los encabezados, con el estilo de los de la tabla (el de AO10), y los anchos.
    encabezados = Array("Resultado", "No cumple", "Corridas sup.", "Bastón sup. izq.", "Bastón sup. der.", "Corridas inf.", "Bastón inf.", _
                        "Estribos", "Piel", "D/C flexión", "D/C cortante", "Δ total (cm)", "Δ adm (cm)", "D/C flecha")
    anchos = Array(11, 48, 11, 16, 16, 11, 16, 24, 14, 8, 8, 8, 8, 8)
    For j = 0 To NRES - 1
        we.Range("AO10").Copy we.Cells(10, COL_RES + j)
        we.Cells(10, COL_RES + j).Value = encabezados(j)
        we.Columns(COL_RES + j).ColumnWidth = anchos(j)
    Next j
    we.Range(we.Cells(FILA0, COL_RES + 9), we.Cells(ultima, COL_RES + NRES - 1)).NumberFormat = "0.00"

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NC)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        ' Como «Enviar renglón activo a TRABE»: un renglón sin nombre (columna D) no es trabe.
        If Len(CStr(datos(i, 3))) > 0 Then
            For j = 0 To NC - 1
                f(j) = datos(i, j + 1)
            Next j
            Llenar wt, f
            r = Resumen(wt, lista)
            we.Range(we.Cells(FILA0 + i - 1, COL_RES), we.Cells(FILA0 + i - 1, COL_RES + NRES - 1)).Value = r
            If Len(lista) = 0 Then
                cumplen = cumplen + 1
            Else
                noCumplen = noCumplen + 1
                If noCumplen <= MAX_NOMBRES Then cuales = cuales & IIf(noCumplen > 1, " · ", "") & CStr(f(0)) & " (" & CStr(f(1)) & ")"
            End If
        Else
            we.Range(we.Cells(FILA0 + i - 1, COL_RES), we.Cells(FILA0 + i - 1, COL_RES + NRES - 1)).ClearContents
        End If
        If i Mod 10 = 0 Then Application.StatusBar = "Calculando la trabe " & i & " de " & n & "…"
    Next i

    ' La hoja TRABE, como estaba antes de calcular.
    For k = 1 To UBound(eFila)
        Devolver wt, k
    Next k
    Application.StatusBar = False

    If cumplen + noCumplen = 0 Then MsgBox "La hoja ETABS no tiene trabes con nombre (columna D).", vbExclamation: Exit Sub
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " trabe calculada", " trabes calculadas") & " con la hoja TRABE (" & Format(Timer - t0, "0.0") & " s): " & _
            cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & IIf(noCumplen > MAX_NOMBRES, " y " & (noCumplen - MAX_NOMBRES) & " más", "")
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada trabe está en la hoja ETABS, columnas AQ a BD; la hoja TRABE quedó como estaba."
    MsgBox lista, IIf(noCumplen > 0, vbExclamation, vbInformation)
End Sub

' Que TRABE sea la hoja que este módulo conoce: los renglones de donde sale el resumen. Vacío si sí;
' si no, qué celda no dice lo que debería (una hoja cambiada no da un resumen equivocado callado).
Private Function HojaTrabeConocida(wt As Object) As String
    Dim lugares As Variant, textos As Variant, i As Long, t As String
    lugares = Array("B37", "B39", "B41", "T43", "T46", "T49", "T87", "T100", "B154", "B156", "B157")
    textos = Array("Mu(-) izq =", "Mu(+) =", "Mu(-) der =", "MR (-) izq =", "MR (+) =", "MR (-) der =", "Vu =", "VR =", "Δ total =", "Δ adm =", "Δ total ≤ Δ adm")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(wt.Range(lugares(i)).Value))
        If t <> textos(i) Then HojaTrabeConocida = "en " & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
    lugares = Array("AN20", "AN21", "AN22", "AN23", "AN24", "AN25", "AN26", "AN27", "AN29", "AN30")
    For i = 0 To UBound(lugares)
        If Not wt.Range(lugares(i)).HasFormula Then HojaTrabeConocida = lugares(i) & " no tiene la fórmula del armado": Exit Function
    Next i
End Function

' Las celdas de TRABE que llena un renglón de la hoja ETABS, las mismas de EnviarRenglonATrabe: la
' columna F de los renglones «Trabe =», «Ubicación =», «b =», «h =», «L =», «Mu(-) izq =», «Mu(+) =»,
' «Mu(-) der =», «Vu izq =» y «Vu der =» (buscados en la columna B como BuscarFila, B1:B400), la
' combinación en el renglón de abajo de los Mu y de Vu der, y la envolvente a décimos en AU7:AV17.
' Se guarda lo que tienen ahora: es lo que vuelve al final y lo que usa una trabe que no trae un dato.
Private Sub Entradas(wt As Object)
    Dim etiquetas As Variant, conCombo As Variant, b As Variant, i As Long, r As Long, k As Long, m As Long
    etiquetas = Array("Trabe =", "Ubicación =", "b =", "h =", "L =", "Mu(-) izq =", "Mu(+) =", "Mu(-) der =", "Vu izq =", "Vu der =")
    conCombo = Array(False, False, False, False, False, True, True, True, False, True)
    b = wt.Range("B1:B400").Value
    ReDim eFila(1 To 36): ReDim eCol(1 To 36): ReDim eAntes(1 To 36): ReDim eFormula(1 To 36)
    ' 1..14: los de la columna F (cada combinación justo después de su valor); 15..25 AU7:AU17; 26..36 AV7:AV17.
    k = 0
    For i = 0 To UBound(etiquetas)
        r = 0
        For m = 1 To 400
            If Trim(CStr(b(m, 1))) = etiquetas(i) Then r = m: Exit For
        Next m
        k = k + 1: eFila(k) = r: eCol(k) = 6
        If conCombo(i) Then
            k = k + 1: eFila(k) = IIf(r = 0, 0, r + 1): eCol(k) = 6
        End If
    Next i
    For i = 0 To 10
        eFila(15 + i) = 7 + i: eCol(15 + i) = 47
        eFila(26 + i) = 7 + i: eCol(26 + i) = 48
    Next i
    For k = 1 To 36
        If eFila(k) > 0 Then
            eFormula(k) = wt.Cells(eFila(k), eCol(k)).HasFormula
            If eFormula(k) Then eAntes(k) = wt.Cells(eFila(k), eCol(k)).Formula Else eAntes(k) = wt.Cells(eFila(k), eCol(k)).Value
        End If
    Next k
End Sub

' Un renglón a TRABE con las reglas de EnviarFila: cada dato que trae va a su celda, y lo que no trae
' (un b vacío, un Mu en blanco) se queda como estaba TRABE antes de calcular.
Private Sub Llenar(wt As Object, f As Variant)
    Dim k As Long
    Poner wt, 1, f(0), Lleno(f(0))
    Poner wt, 2, "Piso " & f(1) & " · " & f(3) & " " & f(2), True
    Poner wt, 3, f(5), Val(CStr(f(5))) > 0
    Poner wt, 4, f(6), Val(CStr(f(6))) > 0
    Poner wt, 5, f(7), Val(CStr(f(7))) > 0
    Poner wt, 6, f(8), Lleno(f(8))
    Poner wt, 7, f(9), True
    Poner wt, 8, f(10), Lleno(f(10))
    Poner wt, 9, f(11), True
    Poner wt, 10, f(12), Lleno(f(12))
    Poner wt, 11, f(13), True
    Poner wt, 12, f(14), Lleno(f(14))
    Poner wt, 13, f(16), Lleno(f(16))
    Poner wt, 14, IIf(f(14) >= f(16), f(15), f(17)), True
    For k = 0 To 10
        Poner wt, 15 + k, f(18 + k), True
        Poner wt, 26 + k, f(29 + k), True
    Next k
End Sub

Private Function Lleno(v As Variant) As Boolean
    If Not IsEmpty(v) Then Lleno = Len(CStr(v)) > 0
End Function

Private Sub Poner(wt As Object, ByVal k As Long, v As Variant, ByVal hay As Boolean)
    If eFila(k) = 0 Then Exit Sub
    If hay Then wt.Cells(eFila(k), eCol(k)).Value = v Else Devolver wt, k
End Sub

' Lo que tenía la celda antes de calcular: la fórmula, o el valor (un texto que parece número se
' queda texto).
Private Sub Devolver(wt As Object, ByVal k As Long)
    Dim v As Variant
    If eFila(k) = 0 Then Exit Sub
    v = eAntes(k)
    If eFormula(k) Then
        wt.Cells(eFila(k), eCol(k)).Formula = v
    ElseIf VarType(v) = vbString And IsNumeric(v) Then
        wt.Cells(eFila(k), eCol(k)).Value = "'" & v
    Else
        wt.Cells(eFila(k), eCol(k)).Value = v
    End If
End Sub

' Las revisiones de TRABE: sus fórmulas que dan «<=...» o «=>...» (o CUMPLE / NO CUMPLE), las que
' CadLink pinta en verde o en rojo. Se buscan en la hoja y no en una lista fija, para que cuente
' también una revisión que se le agregue al libro. Cada una se dice por el nombre de su renglón (el
' texto a su izquierda, o el título de su apartado si el renglón no tiene nombre, como «As corrido
' INFERIOR»); si el nombre se repite («c/d =», «s libre =»), lleva también su celda.
Private Sub Revisiones(wt As Object)
    Dim u As Object, fs As Variant, vs As Variant, f0 As Long, c0 As Long, i As Long, j As Long, t As String
    Dim cols() As Long, claves() As String, orden() As Long, nombres() As String, filas() As Long, columnas() As Long
    Dim k As Long, m As Long, cc As Long, ff As Long, textos As Long, uno As String, unoCol As Long, nom As String, veces As Long

    Set u = wt.UsedRange
    fs = u.Formula
    vs = u.Value
    f0 = u.Row: c0 = u.Column
    nRev = 0
    For i = 1 To UBound(fs, 1)
        For j = 1 To UBound(fs, 2)
            t = CStr(fs(i, j))
            If Left(t, 1) = "=" Then
                If InStr(t, """=>") > 0 Or InStr(t, """<=") > 0 Or InStr(1, t, "CUMPLE", vbTextCompare) > 0 Then
                    nRev = nRev + 1
                    ReDim Preserve filas(1 To nRev): ReDim Preserve columnas(1 To nRev)
                    ReDim Preserve nombres(1 To nRev): ReDim Preserve cols(1 To nRev)
                    filas(nRev) = i: columnas(nRev) = j
                End If
            End If
        Next j
    Next i
    If nRev = 0 Then Exit Sub

    For k = 1 To nRev
        i = filas(k): j = columnas(k): nom = "": cols(k) = 0
        ' El texto a la izquierda en el mismo renglón...
        For cc = j - 1 To 1 Step -1
            If EsTexto(fs(i, cc), vs(i, cc)) Then nom = CStr(vs(i, cc)): cols(k) = cc: Exit For
        Next cc
        ' ...o el título de arriba: el primer renglón con un solo texto antes de la revisión (un
        ' encabezado como «Con varilla del: | Cantidad | As.Total» no es título).
        If Len(nom) = 0 Then
            For ff = i - 1 To IIf(i > 10, i - 10, 1) Step -1
                textos = 0
                For cc = 1 To j - 1
                    If EsTexto(fs(ff, cc), vs(ff, cc)) Then textos = textos + 1: uno = CStr(vs(ff, cc)): unoCol = cc
                Next cc
                If textos = 1 Then nom = uno: cols(k) = unoCol: Exit For
            Next ff
        End If
        nom = Trim(nom)
        If Right(nom, 1) = "=" Then nom = Trim(Left(nom, Len(nom) - 1))
        If Len(nom) = 0 Then nom = wt.Cells(f0 + i - 1, c0 + j - 1).Address(False, False)
        nombres(k) = nom
    Next k

    ' En el orden en que se lee la hoja: el panel de la izquierda (nombres en B) y luego el de la
    ' derecha (nombres en T), cada uno de arriba hacia abajo.
    ReDim claves(1 To nRev): ReDim orden(1 To nRev)
    For k = 1 To nRev
        claves(k) = Format(cols(k), "000") & Format(filas(k), "000000") & Format(columnas(k), "000")
        orden(k) = k
    Next k
    Ordenar claves, orden, nRev
    ReDim rFila(1 To nRev): ReDim rCol(1 To nRev): ReDim rNombre(1 To nRev)
    For k = 1 To nRev
        m = orden(k)
        rFila(k) = f0 + filas(m) - 1: rCol(k) = c0 + columnas(m) - 1
        veces = 0
        For i = 1 To nRev
            If nombres(i) = nombres(m) Then veces = veces + 1
        Next i
        rNombre(k) = nombres(m)
        If veces > 1 Then rNombre(k) = rNombre(k) & " (" & wt.Cells(rFila(k), rCol(k)).Address(False, False) & ")"
    Next k
End Sub

' Un texto escrito en la hoja (no una fórmula, no un número): lo que nombra un renglón.
Private Function EsTexto(formula As Variant, valor As Variant) As Boolean
    If VarType(valor) <> vbString Then Exit Function
    If Left(CStr(formula), 1) = "=" Then Exit Function
    EsTexto = Len(Trim(CStr(valor))) > 0
End Function

' El resumen de la trabe que está en TRABE ahora (AQ..BD) y, en «lista», las revisiones que no cumple.
Private Function Resumen(wt As Object, ByRef lista As String) As Variant
    Dim r(0 To 13) As Variant, k As Long, v As Variant, t As String, dc As Variant
    lista = ""
    For k = 1 To nRev
        v = wt.Cells(rFila(k), rCol(k)).Value
        If IsError(v) Then t = "=>la fórmula da error" Else t = Trim(CStr(v))
        If Left(t, 2) = "=>" Then
            lista = lista & IIf(Len(lista) > 0, " · ", "") & rNombre(k) & ": " & Trim(Mid(t, 3))
        ElseIf InStr(1, t, "NO CUMPLE", vbTextCompare) > 0 Then
            lista = lista & IIf(Len(lista) > 0, " · ", "") & rNombre(k) & ": " & t
        End If
    Next k
    r(0) = IIf(Len(lista) = 0, "CUMPLE", "NO CUMPLE")
    r(1) = lista
    ' El armado y los estribos, como los escribe la hoja para su croquis (AN20:AN30).
    r(2) = Replace(Texto(wt, "AN20"), " corridas", "")
    r(3) = Baston(Texto(wt, "AN22"), Texto(wt, "AN25"))
    r(4) = Baston(Texto(wt, "AN24"), Texto(wt, "AN26"))
    r(5) = Replace(Texto(wt, "AN21"), " corridas", "")
    r(6) = Baston(Texto(wt, "AN23"), Texto(wt, "AN27"))
    t = Texto(wt, "AN29")
    If InStr(t, "), ") > 0 Then t = Left(t, InStr(t, "), "))
    r(7) = t
    r(8) = Texto(wt, "AN30")
    ' D/C: Mu/MR en los dos apoyos y al centro (la mayor), Vu/VR, y la flecha contra la admisible.
    dc = Mayor(Cociente(wt.Range("F37").Value, wt.Range("X43").Value), Cociente(wt.Range("F39").Value, wt.Range("X46").Value))
    r(9) = Mayor(dc, Cociente(wt.Range("F41").Value, wt.Range("X49").Value))
    r(10) = Cociente(wt.Range("X87").Value, wt.Range("X100").Value)
    r(11) = Numero(wt.Range("F154").Value)
    r(12) = Numero(wt.Range("F156").Value)
    r(13) = Numero(wt.Range("F157").Value)
    Resumen = r
End Function

Private Function Texto(wt As Object, ByVal celda As String) As String
    Dim v As Variant
    v = wt.Range(celda).Value
    If Not IsError(v) Then Texto = Trim(CStr(v))
End Function

' «2 Ø#5 · L = 150 cm»; vacío si la hoja no pide bastón.
Private Function Baston(ByVal barras As String, ByVal largo As String) As String
    If Len(barras) = 0 Then Exit Function
    Baston = barras
    If Len(largo) > 0 Then Baston = Baston & " · L = " & largo
End Function

' Un número de la hoja; vacío si la celda no da número (un error, un texto).
Private Function Numero(ByVal v As Variant) As Variant
    If IsError(v) Then Numero = Empty: Exit Function
    If VarType(v) = vbDouble Then Numero = v Else Numero = Empty
End Function

' a/b, o vacío si alguno no es número o b no es positivo (sin acero, MR = 0: no hay D/C que decir).
Private Function Cociente(ByVal a As Variant, ByVal b As Variant) As Variant
    a = Numero(a)
    b = Numero(b)
    If IsEmpty(a) Or IsEmpty(b) Then Cociente = Empty: Exit Function
    If b <= 0 Then Cociente = Empty Else Cociente = a / b
End Function

' El mayor de dos números, contando vacío como «no hay».
Private Function Mayor(ByVal a As Variant, ByVal b As Variant) As Variant
    If IsEmpty(a) Then
        Mayor = b
    ElseIf IsEmpty(b) Then
        Mayor = a
    ElseIf b > a Then
        Mayor = b
    Else
        Mayor = a
    End If
End Function
