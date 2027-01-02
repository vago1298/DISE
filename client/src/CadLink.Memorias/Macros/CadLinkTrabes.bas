Attribute VB_Name = "CadLinkTrabes"
'==========================================================================================
' CadLinkTrabes  -  todas las trabes de concreto del modelo de ETABS (o de SAP2000), de un jalón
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
'   DisenarTodasLasTrabes (hojas ETABS y TRABE)
'       Un diseño por cada sección de trabe que USA el modelo abierto de ETABS o de SAP2000 (las secciones con
'       «TRABE DE CONCRETO» en sus notas que tienen frames; las definidas que ningún frame usa no cuentan), con
'       la envolvente de sus trabes (las reglas de «Leer trabe crítica» del libro). El armado lo propone el
'       detallador de vigas de CadLink (CreateObject("CadLink.Diseno").ProponerTrabe: corridas, la varilla de
'       los bastones, el estribo y sus ramas, la piel) y, si la hoja TRABE pide más (la separación libre, el
'       cortante, el acero inferior), se ajusta con sus revisiones. Cada trabe queda en su propio libro, una
'       copia de este (CreateObject("CadLink.Copias")): en la memoria abierta, cada una en su sección; sin
'       memoria, junto a las copias sueltas. La primera va en este libro, sin preguntar, si su hoja TRABE
'       todavía tiene la trabe de ejemplo de la hoja de la empresa (CeldasDeLaTrabe y CadLink.Copias.Diferencia):
'       así la memoria no lleva el ejemplo. Si tiene una trabe del modelo o una llenada a mano, no se toca y todas
'       van en copias. Las que ya tienen su diseño (este libro o una copia cuya «Trabe =» es esa sección) no se
'       tocan: lo que el ingeniero editó en ellas se queda.
'   DisenarTrabe (hojas ETABS y TRABE)
'       La lista de las trabes que usa el modelo (sección, b × h, cuántas trabes y en qué pisos) y el diseño
'       de la que se escoja, en este libro si tiene la trabe de ejemplo (si no, en su copia); si ya tenía
'       diseño, se pregunta antes de volver a diseñarla.
'   AgregarTrabe (hojas ETABS y TRABE)
'       Una trabe que se llena a mano, con el nombre que se escriba en «Trabe =» y «Ubicación =» en blanco: en
'       este libro si tiene la trabe de ejemplo; si no, en un libro nuevo con la hoja de la empresa.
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

'========================================================================== DISEÑAR (UN LIBRO POR TRABE)
' Las secciones de trabe que usa el modelo (Secciones): nombre, b y h, cuántas trabes, sus pisos y
' etiquetas (para el cuadro y para «Ubicación =»), y la envolvente de sus trabes en un renglón de 40
' columnas como los de la hoja ETABS (la que «Leer trabe crítica» del libro manda a TRABE).
Private dNom() As String, dB() As Variant, dH() As Variant, dCuantas() As Long, dPisos() As String, dDonde() As String, dFila() As Variant, nD As Long
Private gPrograma As String

' Los datos del armado en TRABE, los que escribe el diseño: lo que tenían al empezar (vuelve al final, o
' cada vez que una trabe se diseña en una copia) y si era fórmula.
Private aDir As Variant, aAntes() As Variant, aFormula() As Boolean

' Las fórmulas de las cantidades de bastones de la hoja de la empresa: un diseño las usa (la hoja calcula
' cuántas hacen falta) aunque el libro tenga escrito un número que las forzaba.
' Con lo forzado a mano en CadLink (la celda lleva el número y CadLink guarda su fórmula, LibroCalculo.Forzar.cs):
' DISEÑAR TODAS LAS TRABES y DISEÑAR TRABE ponen estas fórmulas para diseñar cada trabe (cada copia sale en
' «automático») y al terminar regresan lo que había (DevolverElArmado): lo forzado sigue forzado, con su fórmula
' para «↺ automático»; la trabe que se diseña «aquí» se queda con el diseño (en automático). «Colocar» de la piel
' (F98) no lo cambia ningún botón. CALCULAR TODAS LAS TRABES no toca el armado: calcula cada trabe con lo forzado.
Private Const F_G77 As String = "=IF($F$59>$J$66,ROUNDUP(($F$59-$J$66)/VLOOKUP($B$77,$AN$7:$AP$14,2,FALSE),0),0)"
Private Const F_G81 As String = "=IF($F$61>$J$70,ROUNDUP(($F$61-$J$70)/VLOOKUP($B$81,$AN$7:$AP$14,2,FALSE),0),0)"
Private Const F_G85 As String = "=IF($F$63>$J$66,ROUNDUP(($F$63-$J$66)/VLOOKUP($B$85,$AN$7:$AP$14,2,FALSE),0),0)"

' DISEÑAR TODAS LAS TRABES: un diseño por cada sección de trabe que usa el modelo de ETABS o de SAP2000.
Public Sub DisenarTodasLasTrabes()
    Disenar True
End Sub

' DISEÑAR TRABE: la lista de las secciones de trabe que usa el modelo, para diseñar solo la que se escoja.
Public Sub DisenarTrabe()
    Disenar False
End Sub

Private Sub Disenar(ByVal todas As Boolean)
    Dim wt As Object, copias As Object, sm As Object, sap As Boolean, cmb As Variant, faltan As String, prev As Long, ret As Long
    Dim ok As Boolean, msg As String, aviso As String, t0 As Double, i As Long, k As Long, elegida As Long, txt As String, lista As String
    Dim disenos As Object, aqui As String, ejemplo As Boolean, deModelo As Boolean, cambio As String, quien() As String, donde() As String, enAqui As Long
    Dim hechas As String, nHechas As Long, cumplen As Long, guardadas As String, nGuardadas As Long, r As Variant, res As String, ruta As String
    Dim orden() As Long, resp As Long, ajustes As String, m As Long, resDe() As String

    t0 = Timer
    Set wt = ThisWorkbook.Worksheets(H_TRB)
    msg = HojaTrabeConocida(wt)
    If Len(msg) > 0 Then MsgBox "La hoja TRABE no es la que conoce CadLink: " & msg & "." & vbCrLf & "No se diseñó nada.", vbExclamation: Exit Sub
    Set copias = CreateObject("CadLink.Copias")
    If Not copias.Hay Then MsgBox "Aquí CadLink no puede hacer copias de este libro, y cada trabe diseñada va en su propio libro. Abra el libro desde la pestaña Hojas de cálculo de CadLink.", vbExclamation: Exit Sub

    Set sm = ModeloAbierto(sap)
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en " & gPrograma & ".", vbExclamation: Exit Sub
    cmb = CombinacionesDeD7(sm, faltan)
    If IsEmpty(cmb) Then MsgBox "Ninguna combinación de la lista existe en el modelo:" & vbCrLf & faltan, vbExclamation: Exit Sub

    prev = sm.GetPresentUnits
    ret = sm.SetPresentUnits(KGF_CM)
    On Error GoTo Falla
    aviso = Secciones(sm, sap, cmb)
    ok = True

Restaurar:
    On Error Resume Next
    ret = sm.SetPresentUnits(prev)
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de " & gPrograma & " (" & msg & ")." & vbCrLf & gPrograma & " se quedó con sus unidades y no se diseñó nada.", vbCritical: Exit Sub
    If Len(faltan) > 0 Then aviso = aviso & IIf(Len(aviso) > 0, vbCrLf & vbCrLf, "") & "No existen en el modelo (se omiten):" & vbCrLf & SinSaltoFinal(faltan)

    If nD = 0 Then
        MsgBox "No se diseñó nada: el modelo no tiene trabes de concreto rectangulares con resultados." & vbCrLf & vbCrLf & _
               IIf(Len(aviso) > 0, aviso, "Ninguna sección de frame dice «" & MARCA & "» en sus notas. Márquelas en " & gPrograma & ": " & _
               "Define > Section Properties > Frame Sections > la sección > Notes > «" & MARCA & "»."), vbExclamation
        Exit Sub
    End If

    ' Lo que tiene ahora la hoja TRABE de este libro: la trabe de ejemplo de la hoja de la empresa (sus datos de trabe son
    ' los de la plantilla: una copia nueva sin tocar, o con solo f'c, apoyos, Tu… cambiados), una trabe del modelo (su
    ' «Trabe =» es una sección del modelo: diseñada antes) o una que el ingeniero llenó a mano (AGREGAR TRABE, o editada).
    ' Solo la de ejemplo se reemplaza; las otras dos no se tocan.
    Entradas wt
    EntradasDelArmado wt
    cambio = copias.Diferencia(H_TRB, CeldasDeLaTrabe())
    ejemplo = (Len(cambio) = 0)
    aqui = Trim(CStr(wt.Cells(eFilaDe(wt, "Trabe ="), 6).Value))
    If ejemplo Then aqui = ""
    deModelo = False
    For k = 1 To nD
        If dNom(k) = aqui Then deModelo = True
    Next k

    ' Los diseños que ya hay en las copias de este libro (por su «Trabe =»).
    Set disenos = copias.Disenos(H_TRB, "F" & eFilaDe(wt, "Trabe ="))

    ' DISEÑAR TRABE: cuál.
    If todas Then
        elegida = 0
    Else
        lista = ""
        For k = 1 To nD
            lista = lista & k & ") " & dNom(k) & " · " & Medidas(k) & " · " & dCuantas(k) & IIf(dCuantas(k) = 1, " trabe", " trabes") & " en " & dPisos(k)
            If dNom(k) = aqui Then
                lista = lista & " (ya diseñada: en este libro)"
            ElseIf disenos.Exists(dNom(k)) Then
                lista = lista & " (ya diseñada)"
            End If
            lista = lista & vbCrLf
        Next k
        txt = InputBox("Las trabes que usa el modelo de " & gPrograma & " (secciones con «" & MARCA & "» en sus notas que tienen frames):" & vbCrLf & vbCrLf & _
                       lista & vbCrLf & "Escriba el número (o el nombre) de la que quiere diseñar:", "DISEÑAR TRABE", "1")
        If Len(Trim(txt)) = 0 Then Exit Sub
        elegida = 0
        If IsNumeric(Trim(txt)) Then
            If CLng(Trim(txt)) >= 1 And CLng(Trim(txt)) <= nD Then elegida = CLng(Trim(txt))
        End If
        If elegida = 0 Then
            For k = 1 To nD
                If StrComp(dNom(k), Trim(txt), vbTextCompare) = 0 Then elegida = k
            Next k
        End If
        If elegida = 0 Then MsgBox "«" & txt & "» no es una de las trabes de la lista: no se diseñó nada.", vbExclamation: Exit Sub
    End If

    ' Dónde va cada una: «aquí» (este libro), un archivo (una copia que ya la tiene, o una nueva) o «» (se queda como está).
    ReDim quien(1 To nD): ReDim donde(1 To nD)
    For k = 1 To nD
        If todas Or k = elegida Then
            If dNom(k) = aqui Then
                quien(k) = "aquí"
            ElseIf disenos.Exists(dNom(k)) Then
                quien(k) = "copia": donde(k) = disenos(dNom(k))
            Else
                quien(k) = "nueva"
            End If
            ' Una que ya tiene su diseño no se toca al diseñar todas (lo que se editó se queda); al escogerla, se pregunta.
            If quien(k) <> "nueva" Then
                If todas Then
                    guardadas = guardadas & IIf(nGuardadas > 0, vbCrLf, "") & "  " & dNom(k) & ": " & IIf(quien(k) = "aquí", "en este libro", NombreDeArchivo(donde(k)))
                    nGuardadas = nGuardadas + 1
                    quien(k) = ""
                Else
                    resp = MsgBox("La trabe " & dNom(k) & " ya tiene su diseño (" & IIf(quien(k) = "aquí", "en este libro", NombreDeArchivo(donde(k))) & ")." & vbCrLf & vbCrLf & _
                                  "¿La diseño otra vez con lo que dice ahora el modelo? Lo que se cambió a mano en ese diseño se pierde.", vbYesNo + vbQuestion, "DISEÑAR TRABE")
                    If resp <> vbYes Then Exit Sub
                End If
            End If
        End If
    Next k

    ' La primera trabe nueva va en este libro, sin preguntar, si todavía tiene la trabe de ejemplo: así la memoria lleva
    ' una trabe del modelo en lugar del ejemplo. Las demás, cada una en su copia.
    enAqui = 0
    If ejemplo Then
        For k = 1 To nD
            If quien(k) = "nueva" Then enAqui = k: Exit For
        Next k
        If enAqui > 0 Then quien(enAqui) = "aquí"
    End If

    ' Cada una, desde la hoja TRABE de ahora (los datos que no vienen del modelo: f'c, fy, apoyos, grupo…; Entradas y
    ' EntradasDelArmado, arriba), y la de este libro al final, para que la hoja se quede con ella.
    Revisiones wt
    ReDim orden(1 To nD): ReDim resDe(1 To nD)
    i = 0
    For k = 1 To nD
        If quien(k) <> "" And quien(k) <> "aquí" Then i = i + 1: orden(i) = k
    Next k
    For k = 1 To nD
        If quien(k) = "aquí" Then i = i + 1: orden(i) = k
    Next k

    For i = 1 To UBound(orden)
        k = orden(i)
        If k = 0 Then Exit For
        Application.StatusBar = "Diseñando la trabe " & dNom(k) & " (" & i & ")…"
        r = UnDiseno(wt, k, ajustes)
        res = "  " & dNom(k) & " (" & Medidas(k) & ", " & dCuantas(k) & IIf(dCuantas(k) = 1, " trabe", " trabes") & "): " & r(0) & " · arriba " & r(2) & _
              IIf(Len(r(3) & r(4)) > 0, " y bastones " & Unir(r(3), r(4)), "") & "; abajo " & r(5) & IIf(Len(r(6)) > 0, " y bastón " & r(6), "") & "; " & r(7)
        If r(0) = "CUMPLE" Then cumplen = cumplen + 1 Else res = res & vbCrLf & "      No cumple: " & r(1)
        If Len(ajustes) > 0 Then res = res & vbCrLf & "      La hoja pidió más que el motor: " & ajustes
        If quien(k) = "aquí" Then
            res = res & vbCrLf & "      → en este libro (en lugar de la trabe de ejemplo de la hoja de la empresa)"
        Else
            If quien(k) = "nueva" Then ruta = copias.Ruta(dNom(k)) Else ruta = donde(k)
            ruta = copias.Guardar(ruta, dNom(k))
            res = res & vbCrLf & "      → " & NombreDeArchivo(ruta)
            ' La que sigue parte de la hoja TRABE de antes, no de esta.
            For m = 1 To UBound(eFila)
                Devolver wt, m
            Next m
            DevolverElArmado wt
        End If
        resDe(k) = res
        nHechas = nHechas + 1
    Next i
    Application.StatusBar = False
    ' En el cuadro, en el orden de las secciones.
    For k = 1 To nD
        If Len(resDe(k)) > 0 Then hechas = hechas & IIf(Len(hechas) > 0, vbCrLf, "") & resDe(k)
    Next k

    ' Lo que se dice de este libro cuando no recibió una trabe: la que llenó el ingeniero no se tocó; y la de ejemplo,
    ' si todas las del modelo ya tenían su libro, sigue ahí (no hubo trabe nueva que poner en su lugar).
    txt = ""
    If ejemplo And enAqui = 0 Then
        txt = "Este libro todavía tiene la trabe de ejemplo de la hoja de la empresa: todas las trabes del modelo ya tienen su libro. " & _
              "Quítelo de la memoria, o úselo para una trabe a mano con «AGREGAR TRABE»."
    ElseIf Not ejemplo And Not deModelo Then
        txt = "Este libro tiene una trabe llenada a mano («Trabe = " & Corto(Trim(CStr(wt.Cells(eFilaDe(wt, "Trabe ="), 6).Value)), 60) & "»; " & cambio & "): no se tocó, y las trabes del modelo van cada una en su copia."
    End If

    If nHechas = 0 Then
        msg = "No se diseñó ninguna trabe: todas las del modelo ya tienen su diseño y no se tocaron (lo que se editó en ellas se queda):" & vbCrLf & guardadas & vbCrLf & vbCrLf & _
              "Para diseñar otra vez una, use «DISEÑAR TRABE» y escójala."
        If Len(txt) > 0 Then msg = msg & vbCrLf & vbCrLf & txt
        If Len(aviso) > 0 Then msg = msg & vbCrLf & vbCrLf & aviso
        MsgBox msg, vbInformation
        Exit Sub
    End If
    msg = nHechas & IIf(nHechas = 1, " trabe diseñada", " trabes diseñadas") & " con el detallador de CadLink (NTC-Concreto 2023) y revisada" & IIf(nHechas = 1, "", "s") & _
          " con la hoja TRABE, con lo que dice el modelo de " & gPrograma & " (" & Format(Timer - t0, "0.0") & " s): " & cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & (nHechas - cumplen) & " no." & _
          vbCrLf & vbCrLf & hechas
    If nGuardadas > 0 Then msg = msg & vbCrLf & vbCrLf & "Ya tenían su diseño y no se tocaron (lo que se editó en ellas se queda; para diseñar otra vez una, use «DISEÑAR TRABE»):" & vbCrLf & guardadas
    If Len(txt) > 0 Then msg = msg & vbCrLf & vbCrLf & txt
    If Len(aviso) > 0 Then msg = msg & vbCrLf & vbCrLf & aviso
    msg = msg & vbCrLf & vbCrLf & "Cada trabe es un libro aparte (en la memoria abierta, cada uno en su sección; sin memoria, en " & copias.Carpeta & "). " & _
          "Ábralo, cambie lo que quiera (varillas, cantidades, estribos, apoyos) y la hoja TRABE recalcula y revisa al momento."
    MsgBox msg, IIf(cumplen < nHechas, vbExclamation, vbInformation)
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' AGREGAR TRABE: un libro para una trabe que se llena a mano. Si este libro todavía tiene la trabe de ejemplo de la hoja
' de la empresa, es este (con los datos de la plantilla, como una copia nueva): queda como de esa trabe con su nombre en
' «Trabe =» y «Ubicación =» en blanco, y así ya no es el ejemplo. Si no, un libro nuevo con la hoja de la empresa.
Public Sub AgregarTrabe()
    Dim copias As Object, disenos As Object, nombre As String, n As Long, ruta As String, wt As Object, fila As Long, fUb As Long, ejemplo As Boolean

    Set copias = CreateObject("CadLink.Copias")
    If Not copias.Hay Then MsgBox "Aquí CadLink no puede hacer copias de este libro. Abra el libro desde la pestaña Hojas de cálculo de CadLink.", vbExclamation: Exit Sub
    Set wt = ThisWorkbook.Worksheets(H_TRB)
    fila = eFilaDe(wt, "Trabe =")
    fUb = eFilaDe(wt, "Ubicación =")
    If fila = 0 Or fUb = 0 Then MsgBox "La hoja TRABE no tiene los renglones «Trabe =» y «Ubicación =»: no es la que conoce CadLink.", vbExclamation: Exit Sub
    Set disenos = copias.Disenos(H_TRB, "F" & fila)
    n = disenos.Count + 1
    Do While disenos.Exists("T-" & n) Or Trim(CStr(wt.Cells(fila, 6).Value)) = "T-" & n
        n = n + 1
    Loop
    nombre = Trim(InputBox("Nombre de la trabe nueva (así se llama en su hoja TRABE y en la memoria; por ejemplo «T-3 eje B»):", "AGREGAR TRABE", "T-" & n))
    If Len(nombre) = 0 Then Exit Sub
    If disenos.Exists(nombre) Or Trim(CStr(wt.Cells(fila, 6).Value)) = nombre Then
        MsgBox "Ya hay una trabe que se llama «" & nombre & "»" & IIf(disenos.Exists(nombre), " (" & NombreDeArchivo(disenos(nombre)) & ")", " (este libro)") & ". Escoja otro nombre.", vbExclamation
        Exit Sub
    End If
    Entradas wt
    EntradasDelArmado wt
    ejemplo = (Len(copias.Diferencia(H_TRB, CeldasDeLaTrabe())) = 0)
    If ejemplo Then
        wt.Cells(fila, 6).Value = nombre
        wt.Cells(fUb, 6).Value = ""
        MsgBox "Trabe «" & nombre & "» agregada en este libro, en lugar de la trabe de ejemplo de la hoja de la empresa (la tiene todavía con sus datos)." & vbCrLf & vbCrLf & _
               "Llene su hoja TRABE a mano (medidas, momentos y cortantes, armado); la hoja calcula y revisa al momento.", vbInformation
        Exit Sub
    End If
    ruta = copias.DeLaPlantilla(copias.Ruta(nombre), nombre, H_TRB, Array("F" & fila, nombre, "F" & fUb, ""))
    MsgBox "Trabe «" & nombre & "» agregada: " & NombreDeArchivo(ruta) & ", con los datos por omisión de la hoja de la empresa." & vbCrLf & vbCrLf & _
           "Llene su hoja TRABE a mano (medidas, momentos y cortantes, armado); la hoja calcula y revisa al momento.", vbInformation
End Sub

'Las celdas de TRABE que dicen cuál es la trabe: las que escribe un diseño (las de Entradas, las del renglón de la hoja ETABS,
' y las del armado, EntradasDelArmado), como «F6,F7,F25,…,B66,G66,…». Si son las de la hoja de la empresa, la hoja TRABE
' todavía tiene la trabe de ejemplo (CadLink.Copias.Diferencia, con la regla de DatosDeEjemplo). Lo demás (f'c, fy, apoyos,
' c1 y c2, Tu, grupo) no cuenta: un diseño se queda con lo que diga la hoja.
Private Function CeldasDeLaTrabe() As String
    Dim k As Long, t As String, i As Long
    For k = 1 To UBound(eFila)
        If eFila(k) > 0 Then t = t & IIf(Len(t) > 0, ",", "") & Letras(eCol(k)) & eFila(k)
    Next k
    For i = 0 To UBound(aDir)
        t = t & "," & aDir(i)
    Next i
    CeldasDeLaTrabe = t
End Function

' La columna en letras: 6 → «F», 47 → «AU».
Private Function Letras(ByVal c As Long) As String
    Dim t As String
    Do While c > 0
        t = Chr(65 + ((c - 1) Mod 26)) & t
        c = (c - 1) \ 26
    Loop
    Letras = t
End Function

' El modelo abierto: ETABS o SAP2000 (si están los dos, se pregunta). Nothing, y el aviso, si no hay ninguno.
Private Function ModeloAbierto(ByRef sap As Boolean) As Object
    Dim etabs As Object, sap2000 As Object, resp As Long
    Set etabs = Abierto("CSI.ETABS.API.ETABSObject", "ETABSv1.Helper")
    Set sap2000 = Abierto("CSI.SAP2000.API.SapObject", "SAP2000v1.Helper")
    If Not etabs Is Nothing And Not sap2000 Is Nothing Then
        resp = MsgBox("Están abiertos ETABS y SAP2000. ¿Leo las trabes del modelo de ETABS?" & vbCrLf & vbCrLf & "Sí: de ETABS.   No: de SAP2000.", vbYesNoCancel + vbQuestion)
        If resp = vbCancel Then Exit Function
        If resp = vbNo Then Set etabs = Nothing
    End If
    If Not etabs Is Nothing Then
        sap = False: gPrograma = "ETABS"
        Set ModeloAbierto = etabs
    ElseIf Not sap2000 Is Nothing Then
        sap = True: gPrograma = "SAP2000"
        Set ModeloAbierto = sap2000
    Else
        MsgBox "No se encontró ETABS ni SAP2000 abierto. Abra el modelo (analizado) y vuelva a pulsar el botón.", vbExclamation
    End If
End Function

' El SapModel del programa abierto, o Nothing, sin avisos: GetObject y, si no responde, el Helper de su API (en
' CadLink las dos recorren la secuencia de conexión completa, la de STRUCTURAL DESIGN).
Private Function Abierto(ByVal progid As String, ByVal helper As String) As Object
    Dim app As Object, sm As Object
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
    Set Abierto = sm
End Function

' Las secciones de trabe que usa el modelo, cada una con la envolvente de sus trabes (dNom…, nD). Las mismas
' reglas que «LEER DE ETABS TODAS LAS TRABES DE CONCRETO»: «TRABE DE CONCRETO» en las notas de la sección, en
' palabras completas, sin contratrabes, solo rectangulares, y el renglón de cada trabe con LeerFrame del libro
' (en SAP2000, con FilaDeSap2000, el mismo cálculo). Una sección que ningún frame usa no sale: no está en la
' lista de frames. Devuelve lo que no entró, contado y con nombre.
Private Function Secciones(sm As Object, ByVal sap As Boolean, cmb As Variant) As String
    Dim n As Long, nom() As String, sec() As String, pis() As String, pt1() As String, pt2() As String
    Dim x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double
    Dim ang() As Double, dx1() As Double, dx2() As Double, dy1() As Double, dy2() As Double, dz1() As Double, dz2() As Double, card() As Long
    Dim clase As Object, cual As Object, nivel As Object, noRect As Object, ilegibles As Object, contras As Object, etq As Object
    Dim i As Long, j As Long, k As Long, f As Variant, e As Variant, ret As Long, lab As String, piso As String, sinRes As String, nSinRes As Long
    Dim nudos As Object, s As String, sAuto As String, p1 As String, p2 As String, c As Variant, z As Double, r As String
    Dim claves() As String, orden() As Long, tmpN() As String, tmpF() As Variant, tmpE() As Object, porPiso As Object, pk As Variant

    Set clase = CreateObject("Scripting.Dictionary")
    Set cual = CreateObject("Scripting.Dictionary")
    Set nivel = CreateObject("Scripting.Dictionary")
    Set noRect = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    Set contras = CreateObject("Scripting.Dictionary")
    nD = 0

    ' Todos los frames: en ETABS de un jalón; en SAP2000 (sin GetAllFrames ni pisos) uno por uno, y su «piso» es su elevación.
    If sap Then
        ret = sm.FrameObj.GetNameList(n, nom)
        If ret <> 0 Then Err.Raise 1004, , "SAP2000 no dio la lista de frames (FrameObj.GetNameList)"
        If n > 0 Then
            ReDim sec(0 To n - 1): ReDim pis(0 To n - 1): ReDim z1(0 To n - 1): ReDim z2(0 To n - 1)
        End If
        Set nudos = CreateObject("Scripting.Dictionary")
        For i = 0 To n - 1
            s = "": sAuto = "": p1 = "": p2 = ""
            On Error Resume Next
            ret = -1
            ret = sm.FrameObj.GetSection(nom(i), s, sAuto)
            If Err.Number <> 0 Or ret <> 0 Then s = ""
            Err.Clear
            On Error GoTo 0
            sec(i) = s
            ret = sm.FrameObj.GetPoints(nom(i), p1, p2)
            If ret <> 0 Then Err.Raise 1004, , "SAP2000 no dio los nudos de la barra " & nom(i) & " (FrameObj.GetPoints)"
            c = Nudo(sm, nudos, p1): z1(i) = c(2)
            c = Nudo(sm, nudos, p2): z2(i) = c(2)
            pis(i) = Elevacion(z1(i), z2(i))
        Next i
    Else
        ret = sm.FrameObj.GetAllFrames(n, nom, sec, pis, pt1, pt2, x1, y1, z1, x2, y2, z2, ang, dx1, dx2, dy1, dy2, dz1, dz2, card)
        If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de frames (FrameObj.GetAllFrames)"
    End If

    For i = 0 To n - 1
        If Not clase.Exists(sec(i)) Then
            If Len(Trim(sec(i))) = 0 Or UCase(Trim(sec(i))) = "NONE" Then clase.Add sec(i), 0 Else clase.Add sec(i), ClaseDeSeccion(sm, sec(i))
        End If
    Next i

    ReDim tmpN(1 To n + 1): ReDim tmpF(1 To n + 1)
    For i = 0 To n - 1
        Select Case clase(sec(i))
            Case 1
                f = Empty
                On Error Resume Next
                If sap Then f = FilaDeSap2000(sm, nom(i), pis(i), cmb) Else f = Application.Run("ModTrabesETABS.LeerFrame", sm, nom(i), cmb)
                If Err.Number <> 0 Then f = Empty
                Err.Clear
                On Error GoTo 0
                If IsEmpty(f) Then
                    nSinRes = nSinRes + 1
                    If nSinRes <= MAX_NOMBRES Then
                        lab = nom(i): piso = pis(i)
                        If Not sap Then
                            On Error Resume Next
                            ret = sm.FrameObj.GetLabelFromName(nom(i), lab, piso)
                            Err.Clear
                            On Error GoTo 0
                            If Len(lab) = 0 Then lab = nom(i)
                        End If
                        sinRes = sinRes & IIf(nSinRes > 1, ", ", "") & lab & " (" & piso & ")"
                    End If
                Else
                    z = z1(i)
                    If z2(i) > z Then z = z2(i)
                    If Not nivel.Exists(CStr(f(1))) Then
                        nivel.Add CStr(f(1)), z
                    ElseIf z > nivel(CStr(f(1))) Then
                        nivel(CStr(f(1))) = z
                    End If
                    ' La envolvente de la sección, con las reglas de «Leer trabe crítica» del libro: la mayor b, h y L, y el
                    ' mayor de cada momento y cortante con su combinación y la trabe de donde sale.
                    If Not cual.Exists(sec(i)) Then
                        nD = nD + 1
                        cual.Add sec(i), nD
                        tmpN(nD) = sec(i)
                        e = f
                        For j = 9 To 17 Step 2
                            If Len(CStr(e(j))) > 0 Then e(j) = e(j) & " [" & f(0) & " " & f(1) & "]"
                        Next j
                        tmpF(nD) = Array(e, CreateObject("Scripting.Dictionary"))
                    Else
                        k = cual(sec(i))
                        e = tmpF(k)(0)
                        For j = 5 To 7
                            If Val(CStr(f(j))) > Val(CStr(e(j))) Then e(j) = f(j)
                        Next j
                        For j = 8 To 16 Step 2
                            If f(j) > e(j) Then e(j) = f(j): e(j + 1) = f(j + 1) & " [" & f(0) & " " & f(1) & "]"
                        Next j
                        For j = 18 To 39
                            If f(j) > e(j) Then e(j) = f(j)
                        Next j
                        tmpF(k) = Array(e, tmpF(k)(1))
                    End If
                    k = cual(sec(i))
                    Set porPiso = tmpF(k)(1)
                    If porPiso.Exists(CStr(f(1))) Then porPiso(CStr(f(1))) = porPiso(CStr(f(1))) & vbTab & CStr(f(0)) Else porPiso.Add CStr(f(1)), CStr(f(0))
                End If
            Case 2
                Contar noRect, sec(i)
            Case 3
                Contar ilegibles, sec(i)
            Case 4
                Contar contras, sec(i)
        End Select
    Next i

    ' En orden natural de su nombre (T25X50 antes que T30X60), y en cada una sus pisos de arriba hacia abajo.
    If nD > 0 Then
        ReDim claves(1 To nD): ReDim orden(1 To nD)
        For k = 1 To nD
            claves(k) = ClaveNatural(tmpN(k)): orden(k) = k
        Next k
        Ordenar claves, orden, nD
        ReDim dNom(1 To nD): ReDim dB(1 To nD): ReDim dH(1 To nD): ReDim dCuantas(1 To nD): ReDim dPisos(1 To nD): ReDim dDonde(1 To nD): ReDim dFila(1 To nD)
        For k = 1 To nD
            e = tmpF(orden(k))(0)
            Set porPiso = tmpF(orden(k))(1)
            dNom(k) = tmpN(orden(k))
            dB(k) = e(5): dH(k) = e(6)
            DescribirPisos porPiso, nivel, dPisos(k), dDonde(k), dCuantas(k)
            e(0) = dNom(k)
            dFila(k) = e
        Next k
    End If

    If contras.Count > 0 Then r = Contratrabes(contras)
    If noRect.Count > 0 Or ilegibles.Count > 0 Or nSinRes > 0 Then r = r & IIf(Len(r) > 0, vbCrLf & vbCrLf, "") & Omitidos(noRect, ilegibles, nSinRes, sinRes)
    Secciones = r
End Function

' Los pisos de una sección, de arriba hacia abajo («AZOTEA, N2, N1»), sus trabes por piso en orden natural
' («AZOTEA B1, B2, B10 · N2 B3») y cuántas son.
Private Sub DescribirPisos(porPiso As Object, nivel As Object, ByRef pisos As String, ByRef donde As String, ByRef cuantas As Long)
    Dim k As Variant, n As Long, claves() As String, orden() As Long, nombres() As String, i As Long, j As Long, labs As Variant
    Dim cl() As String, ol() As Long, t As String, puestos As Long
    n = porPiso.Count
    ReDim claves(1 To n): ReDim orden(1 To n): ReDim nombres(1 To n)
    For Each k In porPiso.Keys
        i = i + 1
        nombres(i) = CStr(k)
        claves(i) = Format(1000000000# - nivel(CStr(k)), "0000000000.000") & "|" & ClaveNatural(CStr(k))
        orden(i) = i
    Next k
    Ordenar claves, orden, n
    pisos = "": donde = "": cuantas = 0
    For i = 1 To n
        labs = Split(porPiso(nombres(orden(i))), vbTab)
        ReDim cl(1 To UBound(labs) + 1): ReDim ol(1 To UBound(labs) + 1)
        For j = 0 To UBound(labs)
            cl(j + 1) = ClaveNatural(CStr(labs(j))): ol(j + 1) = j
        Next j
        Ordenar cl, ol, UBound(labs) + 1
        t = ""
        For j = 1 To UBound(labs) + 1
            If puestos < MAX_NOMBRES Then t = t & IIf(Len(t) > 0, ", ", "") & labs(ol(j))
            puestos = puestos + 1
        Next j
        cuantas = cuantas + UBound(labs) + 1
        pisos = pisos & IIf(i > 1, ", ", "") & nombres(orden(i))
        If Len(t) > 0 Then donde = donde & IIf(Len(donde) > 0, " · ", "") & nombres(orden(i)) & " " & t
    Next i
    If puestos > MAX_NOMBRES Then donde = donde & " y " & (puestos - MAX_NOMBRES) & " más"
End Sub

' «25 × 50 cm».
Private Function Medidas(ByVal k As Long) As String
    Medidas = Cifra(Val(CStr(dB(k)))) & " × " & Cifra(Val(CStr(dH(k)))) & " cm"
End Function

' 25 → «25»; 25.5 → «25.5».
Private Function Cifra(ByVal v As Double) As String
    If Abs(v - Round(v, 0)) < 0.001 Then Cifra = Format(v, "0") Else Cifra = Format(v, "0.0")
End Function

' Una trabe en la hoja TRABE: la envolvente de su sección (con las reglas de «Enviar renglón activo a TRABE»), su
' nombre en «Trabe =» y sus trabes en «Ubicación =»; el armado que propone el motor, ajustado si la hoja pide
' más; y su resumen, como el de «CALCULAR TODAS LAS TRABES» (AQ..BD). En «ajustes», lo que se cambió de lo del motor.
Private Function UnDiseno(wt As Object, ByVal k As Long, ByRef ajustes As String) As Variant
    Dim r As Object, lista As String, v As Double
    Llenar wt, dFila(k)
    If eFila(2) > 0 Then wt.Cells(eFila(2), 6).Value = "Envolvente de " & dCuantas(k) & IIf(dCuantas(k) = 1, " trabe", " trabes") & " (" & gPrograma & "): " & dDonde(k)
    DevolverElArmado wt
    If Not wt.Range("G77").HasFormula Then wt.Range("G77").Formula = F_G77
    If Not wt.Range("G81").HasFormula Then wt.Range("G81").Formula = F_G81
    If Not wt.Range("G85").HasFormula Then wt.Range("G85").Formula = F_G85

    Set r = CreateObject("CadLink.Diseno").ProponerTrabe(wt)
    ajustes = ""
    If r("Propuesta") Then
        PonerLecho wt, "B66", "G66", "B67", "G67", r("SupVarilla"), r("SupCantidad"), r("SupVarilla2"), r("SupCantidad2")
        PonerLecho wt, "B70", "G70", "B71", "G71", r("InfVarilla"), r("InfCantidad"), r("InfVarilla2"), r("InfCantidad2")
        ' La varilla de cada bastón (la del motor, o la de las corridas de su lecho si el motor no lo pide: la hoja
        ' revisa en el eje del apoyo y puede pedir uno); su cantidad la calcula la hoja.
        If r("BastonIzq") > 0 Then v = r("BastonIzq") Else v = r("SupVarilla")
        wt.Range("B77").Value = v
        If r("BastonDer") > 0 Then v = r("BastonDer") Else v = r("SupVarilla")
        wt.Range("B85").Value = v
        If r("BastonInf") > 0 Then v = r("BastonInf") Else v = r("InfVarilla")
        wt.Range("B81").Value = v
        If r("Estribo") > 0 Then wt.Range("F50").Value = r("Estribo")
        If r("Ramas") >= 2 Then wt.Range("X91").Value = r("Ramas")
        If r("Piel") > 0 Then wt.Range("F99").Value = r("Piel")
        ajustes = Ajustar(wt)
    Else
        ' Sin propuesta del motor, el armado de la hoja, ajustado con sus revisiones.
        ajustes = "el motor no propuso (" & r("Motivo") & "); se ajustó el armado de la hoja: " & Ajustar(wt)
    End If
    UnDiseno = Resumen(wt, lista)
End Function

' Las corridas de un lecho: las de esquina y las intermedias (la segunda varilla de la hoja; sin intermedias, la misma
' varilla con cantidad 0, para que la hoja la encuentre en su tabla).
Private Sub PonerLecho(wt As Object, ByVal cv As String, ByVal cn As String, ByVal cv2 As String, ByVal cn2 As String, ByVal v As Double, ByVal n As Double, ByVal v2 As Double, ByVal n2 As Double)
    If v <= 0 Or n <= 0 Then Exit Sub
    wt.Range(cv).Value = v
    wt.Range(cn).Value = n
    If n2 > 0 And v2 > 0 Then
        wt.Range(cv2).Value = v2
        wt.Range(cn2).Value = n2
    Else
        wt.Range(cv2).Value = v
        wt.Range(cn2).Value = 0
    End If
End Sub

' Lo que la hoja TRABE pide además de lo del motor (el motor revisa en el paño con la compatibilidad de deformaciones;
' la hoja, en el eje del apoyo y con sus fórmulas), un cambio a la vez y otra vez la hoja, mientras haya revisiones
' que se arreglan con el armado: la separación libre (una varilla más gruesa en el bastón o en las corridas), el
' cortante (un estribo más grueso o una rama más), el acero inferior y la piel. Lo que pide otra sección (b, h o
' f'c: «Aumentar sección», «Sobrereforzada», «Aumentar peralte», «Replantear dimensiones») no se toca: lo
' decide el ingeniero. Devuelve lo que se cambió.
Private Function Ajustar(wt As Object) As String
    Dim paso As Long, hecho As String, r As String
    For paso = 1 To 20
        hecho = ""
        If Pide(wt, "L90") Then
            hecho = MasGruesa(wt, "B77", "G77", "B66", "G66", "B67", "G67", "bastón superior izquierdo", "separación libre")
        ElseIf Pide(wt, "L94") Then
            hecho = MasGruesa(wt, "B85", "G85", "B66", "G66", "B67", "G67", "bastón superior derecho", "separación libre")
        ElseIf Pide(wt, "L92") Then
            hecho = MasGruesa(wt, "B81", "G81", "B70", "G70", "B71", "G71", "bastón inferior", "separación libre")
        ElseIf Pide(wt, "M70") Or Pide(wt, "AD132") Then
            wt.Range("G70").Value = wt.Range("G70").Value + 1
            hecho = "una corrida inferior más (" & Texto(wt, "AN21") & ")"
        ElseIf Pide(wt, "AD131") Then
            wt.Range("G66").Value = wt.Range("G66").Value + 1
            hecho = "una corrida superior más (" & Texto(wt, "AN20") & ")"
        ElseIf Pide(wt, "AD100") Or Pide(wt, "AD103") Then
            If wt.Range("F50").Value < 5 And Siguiente(wt, wt.Range("F50").Value, 5) > 0 Then
                wt.Range("F50").Value = Siguiente(wt, wt.Range("F50").Value, 5)
                hecho = "estribo del #" & wt.Range("F50").Value
            ElseIf wt.Range("X91").Value < 4 Then
                wt.Range("X91").Value = wt.Range("X91").Value + 1
                hecho = wt.Range("X91").Value & " ramas de estribo"
            End If
        ElseIf Pide(wt, "AD130") Or Pide(wt, "L106") Then
            If Siguiente(wt, wt.Range("F99").Value, 8) > 0 Then
                wt.Range("F99").Value = Siguiente(wt, wt.Range("F99").Value, 8)
                hecho = "piel del #" & wt.Range("F99").Value
            End If
        End If
        If Len(hecho) = 0 Then Exit For
        r = r & IIf(Len(r) > 0, "; ", "") & hecho
    Next paso
    Ajustar = r
End Function

' La revisión de esa celda no pasa («=>…»).
Private Function Pide(wt As Object, ByVal celda As String) As Boolean
    Pide = Left(Texto(wt, celda), 2) = "=>"
End Function

' Separación libre que no alcanza: el bastón con una varilla más gruesa (menos barras), o, si ya no hay, las corridas de
' ese lecho (la misma área con menos barras).
Private Function MasGruesa(wt As Object, ByVal cb As String, ByVal cnb As String, ByVal cv As String, ByVal cn As String, ByVal cv2 As String, ByVal cn2 As String, _
                           ByVal que As String, ByVal porque As String) As String
    Dim s As Double, area As Double, n As Double
    If wt.Range(cnb).Value > 0 Then
        s = Siguiente(wt, wt.Range(cb).Value, 8)
        If s > 0 Then
            wt.Range(cb).Value = s
            MasGruesa = que & " del #" & s & " (" & porque & ")"
            Exit Function
        End If
    End If
    s = Siguiente(wt, wt.Range(cv).Value, 8)
    If s = 0 Then Exit Function
    area = wt.Range(cn).Value * AreaDe(wt, wt.Range(cv).Value) + wt.Range(cn2).Value * AreaDe(wt, wt.Range(cv2).Value)
    n = Int(area / AreaDe(wt, s) - 0.000001) + 1
    If n < 2 Then n = 2
    wt.Range(cv).Value = s: wt.Range(cn).Value = n
    wt.Range(cv2).Value = s: wt.Range(cn2).Value = 0
    MasGruesa = "corridas del #" & s & " (" & porque & ")"
End Function

' La varilla que sigue a «v» en la tabla de la hoja (AN7:AN14), hasta «tope»; 0 si no hay.
Private Function Siguiente(wt As Object, ByVal v As Double, ByVal tope As Double) As Double
    Dim f As Long, x As Variant, mejor As Double
    For f = 7 To 14
        x = wt.Cells(f, 40).Value
        If VarType(x) = vbDouble Then
            If x > v + 0.000001 And x <= tope + 0.000001 Then
                If mejor = 0 Or x < mejor Then mejor = x
            End If
        End If
    Next f
    Siguiente = mejor
End Function

' El área de una varilla en la tabla de la hoja (AO).
Private Function AreaDe(wt As Object, ByVal v As Double) As Double
    Dim f As Long
    For f = 7 To 14
        If Abs(Val(CStr(wt.Cells(f, 40).Value)) - v) < 0.000001 Then AreaDe = Val(CStr(wt.Cells(f, 41).Value)): Exit Function
    Next f
    AreaDe = 1
End Function

' Los datos del armado de TRABE (las corridas, los bastones, el estribo, sus ramas y la piel): lo que tienen ahora.
Private Sub EntradasDelArmado(wt As Object)
    Dim i As Long
    aDir = Array("B66", "G66", "B67", "G67", "B70", "G70", "B71", "G71", "B77", "G77", "B81", "G81", "B85", "G85", "F50", "X91", "F99", "F98")
    ReDim aAntes(0 To UBound(aDir)): ReDim aFormula(0 To UBound(aDir))
    For i = 0 To UBound(aDir)
        aFormula(i) = wt.Range(aDir(i)).HasFormula
        If aFormula(i) Then aAntes(i) = wt.Range(aDir(i)).Formula Else aAntes(i) = wt.Range(aDir(i)).Value
    Next i
End Sub

Private Sub DevolverElArmado(wt As Object)
    Dim i As Long
    For i = 0 To UBound(aDir)
        If aFormula(i) Then wt.Range(aDir(i)).Formula = aAntes(i) Else wt.Range(aDir(i)).Value = aAntes(i)
    Next i
End Sub

' El renglón de un frame de SAP2000, con el mismo cálculo que LeerFrame del libro (la API de SAP2000 no tiene etiquetas
' ni pisos: la etiqueta es el nombre del frame y el piso, su elevación). Empty si no hay resultados.
Private Function FilaDeSap2000(sm As Object, ByVal nom As String, ByVal piso As String, cmb As Variant) As Variant
    Dim f(0 To 39) As Variant, ret As Long, secc As String, sAuto As String, p1 As String, p2 As String
    Dim x1 As Double, y1 As Double, z1 As Double, x2 As Double, y2 As Double, z2 As Double, Lc As Double
    Dim fn As String, mat As String, t3 As Double, t2 As Double, col As Long, notes As String, guid As String
    Dim nR As Long, obj() As String, sta() As Double, elm() As String, esta() As Double, cas() As String, stp() As String, stn() As Double
    Dim P() As Double, V2() As Double, V3() As Double, T() As Double, M2() As Double, M3() As Double
    Dim i As Long, j As Long, k As Long, a As Long, b As Long, xi As Double, m As Double, xk As Double, clave As String
    Dim mneg(0 To 10) As Double, mpos(0 To 10) As Double

    ret = sm.FrameObj.GetSection(nom, secc, sAuto)
    ret = sm.FrameObj.GetPoints(nom, p1, p2)
    ret = sm.PointObj.GetCoordCartesian(p1, x1, y1, z1)
    ret = sm.PointObj.GetCoordCartesian(p2, x2, y2, z2)
    Lc = Sqr((x2 - x1) ^ 2 + (y2 - y1) ^ 2 + (z2 - z1) ^ 2)
    f(0) = nom: f(1) = piso: f(2) = nom: f(3) = "BEAM": f(4) = secc: f(7) = Round(Lc / 100, 3)
    On Error Resume Next
    ret = sm.PropFrame.GetRectangle(secc, fn, mat, t3, t2, col, notes, guid)
    If ret = 0 And t3 > 0 Then f(5) = Round(t2, 1): f(6) = Round(t3, 1)
    On Error GoTo 0
    ret = sm.Results.Setup.DeselectAllCasesAndCombosForOutput
    For i = 0 To UBound(cmb)
        ret = sm.Results.Setup.SetComboSelectedForOutput(CStr(cmb(i)), True)
    Next i
    ret = sm.Results.FrameForce(nom, 0, nR, obj, sta, elm, esta, cas, stp, stn, P, V2, V3, T, M2, M3)
    If ret <> 0 Or nR = 0 Or Lc <= 0 Then FilaDeSap2000 = Empty: Exit Function
    f(8) = 0#: f(10) = 0#: f(12) = 0#: f(14) = 0#: f(16) = 0#
    For i = 0 To nR - 1
        xi = sta(i) / Lc
        m = M3(i) / 100000#
        clave = cas(i) & IIf(Len(stp(i)) > 0, " (" & stp(i) & ")", "")
        If xi <= 1 / 3 And -m > f(8) Then f(8) = -m: f(9) = clave
        If xi >= 2 / 3 And -m > f(12) Then f(12) = -m: f(13) = clave
        If m > f(10) Then f(10) = m: f(11) = clave & " x=" & Format(sta(i) / 100, "0.00") & " m"
        If xi <= 0.5 And Abs(V2(i)) / 1000# > f(14) Then f(14) = Abs(V2(i)) / 1000#: f(15) = clave
        If xi > 0.5 And Abs(V2(i)) / 1000# > f(16) Then f(16) = Abs(V2(i)) / 1000#: f(17) = clave
    Next i
    a = 0
    Do While a < nR
        b = a
        Do While b + 1 < nR
            If cas(b + 1) <> cas(a) Or stp(b + 1) <> stp(a) Or stn(b + 1) <> stn(a) Or sta(b + 1) < sta(b) Then Exit Do
            b = b + 1
        Loop
        For k = 0 To 10
            xk = k / 10 * Lc
            m = Interpolar(sta, M3, a, b, xk) / 100000#
            If -m > mneg(k) Then mneg(k) = -m
            If m > mpos(k) Then mpos(k) = m
        Next k
        a = b + 1
    Loop
    For k = 0 To 10
        f(18 + k) = Round(mneg(k), 3): f(29 + k) = Round(mpos(k), 3)
    Next k
    For j = 8 To 16 Step 2
        f(j) = Round(f(j), 3)
    Next j
    FilaDeSap2000 = f
End Function

' Como Interp del libro: el valor de una curva (renglones a..b) en xv, en línea recta entre estaciones.
Private Function Interpolar(x() As Double, y() As Double, ByVal a As Long, ByVal b As Long, ByVal xv As Double) As Double
    Dim i As Long
    If xv <= x(a) Then Interpolar = y(a): Exit Function
    If xv >= x(b) Then Interpolar = y(b): Exit Function
    For i = a To b - 1
        If xv >= x(i) And xv <= x(i + 1) Then
            If x(i + 1) - x(i) < 0.000001 Then Interpolar = y(i) Else Interpolar = y(i) + (y(i + 1) - y(i)) * (xv - x(i)) / (x(i + 1) - x(i))
            Exit Function
        End If
    Next i
End Function

' Las coordenadas de un nudo de SAP2000 (cm), pedidas una vez.
Private Function Nudo(sm As Object, nudos As Object, ByVal p As String) As Variant
    Dim x As Double, y As Double, z As Double, ret As Long
    If nudos.Exists(p) Then Nudo = nudos(p): Exit Function
    ret = sm.PointObj.GetCoordCartesian(p, x, y, z)
    If ret <> 0 Then Err.Raise 1004, , "SAP2000 no dio las coordenadas del nudo " & p & " (PointObj.GetCoordCartesian)"
    nudos.Add p, Array(x, y, z)
    Nudo = nudos(p)
End Function

' El «piso» de una barra de SAP2000: su elevación, «Z = 3.50 m» («Z = 3.50 a 4.20 m» si está inclinada).
Private Function Elevacion(ByVal za As Double, ByVal zb As Double) As String
    Dim t As Double
    If zb < za Then t = za: za = zb: zb = t
    If zb - za <= 0.5 Then
        Elevacion = "Z = " & Format(za / 100, "0.00") & " m"
    Else
        Elevacion = "Z = " & Format(za / 100, "0.00") & " a " & Format(zb / 100, "0.00") & " m"
    End If
End Function

' El renglón de TRABE que se nombra así en la columna B (B1:B400), o 0.
Private Function eFilaDe(wt As Object, ByVal etiqueta As String) As Long
    Dim b As Variant, m As Long
    b = wt.Range("B1:B400").Value
    For m = 1 To 400
        If Trim(CStr(b(m, 1))) = etiqueta Then eFilaDe = m: Exit Function
    Next m
End Function

Private Function NombreDeArchivo(ByVal ruta As String) As String
    Dim i As Long
    i = InStrRev(Replace(ruta, "/", "\"), "\")
    NombreDeArchivo = Mid(ruta, i + 1)
End Function

Private Function Corto(ByVal t As String, ByVal n As Long) As String
    If Len(t) <= n Then Corto = t Else Corto = Left(t, n - 1) & "…"
End Function

' «2 Ø#5 · L = 95 cm» y «2 Ø#5 · L = 90 cm» → «izq. 2 Ø#5 · L = 95 cm, der. 2 Ø#5 · L = 90 cm».
Private Function Unir(ByVal izq As String, ByVal der As String) As String
    If Len(izq) > 0 Then Unir = "izq. " & izq
    If Len(der) > 0 Then Unir = Unir & IIf(Len(Unir) > 0, ", ", "") & "der. " & der
End Function
