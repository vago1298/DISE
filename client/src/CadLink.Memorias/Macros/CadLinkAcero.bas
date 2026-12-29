Attribute VB_Name = "CadLinkAcero"
'==========================================================================================
' CadLinkAcero  -  todas las vigas de acero del modelo de ETABS, de un jalón
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA, con CadLinkEtabs (lo que comparten los libros que leen de ETABS), a «Conexiones
' de Acero» cuando lee su proyecto de VBA (el libro se reconoce por su módulo ETABS_Vigas y sus hojas
' ETABS, REVISION DE VIGAS e IMCA5, no por el nombre del archivo) y lo corre con su intérprete, como
' los demás botones. El libro guardado y el que sale con «Exportar a Excel» llevan las macros de la
' empresa tal cual (el mismo xl/vbaProject.bin), y en Excel solo salen sus botones de siempre. El
' archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerTodasLasVigasDeAcero (hoja ETABS)
'       Un renglón por cada viga de acero del modelo abierto, el mismo que escribe «1. LEER VIGAS
'       SELECCIONADAS EN ETABS» (LeerVigasSeleccionadasETABS de ETABS_Vigas) si se seleccionan, con las
'       combinaciones de C3 y C5 y los casos de Q3 a Q6: etiqueta, piso, nombre, sección, perfil de
'       IMCA5, L, Pu, Vu, Mu+ y Mu− con sus combinaciones, la deflexión con la combinación de servicio
'       y las cargas uniformes equivalentes. Una viga de acero es una barra cuya sección es de un
'       material de acero (Steel o formado en frío) y cuya orientación de diseño en ETABS es viga
'       (Beam: las horizontales; FrameObj.GetDesignOrientation), o una inclinada (Brace) cuya sección
'       IR dice «VIGA DE ACERO» en sus notas (los largueros de una cubierta a dos aguas). Las columnas y
'       los contravientos no se leen. Del piso más alto al más bajo y en cada piso por etiqueta (B2
'       antes que B10). Lo que no se puede revisar con la hoja REVISION DE VIGAS (una sección que no es
'       IR, un perfil que no está en IMCA5, una viga sin resultados) no se escribe: se cuenta y se dice
'       con su nombre. Todo en kgf-cm; al terminar, ETABS se queda con sus unidades y con lo que tenía
'       seleccionado para la salida.
'   CalcularTodasLasVigas (hoja ETABS)
'       Cada renglón de la hoja ETABS va a la hoja REVISION DE VIGAS con las reglas de «2. ENVIAR FILA
'       ACTIVA A REVISION DE VIGAS» (EnviarFila de ETABS_Vigas: los mismos datos, buscados por su
'       nombre en la columna B; Cb, el acero y lo demás se quedan como los tiene la hoja, y Lb también,
'       salvo en una viga más corta que ella, que se revisa con Lb = L), se calcula y su resumen se
'       escribe a la derecha (AD:AM; AC queda vacía): si cumple, lo que no cumple, las D/C de flexión,
'       cortante y deflexión, la que gobierna, el tipo de la sección, la zona de pandeo lateral, la Lb con
'       que se revisó y las observaciones. Al final REVISION DE VIGAS queda como estaba.
'
'   Lo que se usa del libro (sin cambiarlo): PerfilIMCA5 de ETABS_Vigas (cómo se pasa «W12X14» al
'   perfil «W - 12'' x 14.04 lb/ft» de IMCA5), por Application.Run. Lo demás de la lectura se hace
'   aquí con las mismas reglas que LeerVigasSeleccionadasETABS (la misma envolvente, la misma
'   integración de la curvatura para la deflexión, las mismas cargas equivalentes), porque la macro
'   del libro solo lee lo seleccionado en ETABS, escribe la hoja una viga a la vez y sus cálculos
'   regresan por argumentos ByRef, que Application.Run no devuelve. Lo que escribe en REVISION DE VIGAS
'   tampoco se le pide a EnviarFila: CadLink tiene que saber qué celdas toca para dejar la hoja como
'   estaba y para que cada viga parta de la misma hoja (una viga sin deflexión de ETABS no se queda
'   con la de la anterior).
'==========================================================================================
Option Explicit

Private Const H_ETB As String = "ETABS"
Private Const H_VIG As String = "REVISION DE VIGAS"
Private Const FILA0 As Long = 10          ' primer renglón de vigas en la hoja ETABS (FILA_INI de ETABS_Vigas)
Private Const NC As Long = 23             ' columnas de un renglón: B..X
Private Const COL_CASOS As Long = 27      ' AA y AB: los casos y las combinaciones del modelo, como la macro
Private Const COL_RES As Long = 30        ' AD: aquí empieza el resumen; AC queda vacía
Private Const NRES As Long = 10           ' columnas del resumen: AD..AM
Private Const MARCA As String = "VIGA DE ACERO"
Private Const MAX_NOMBRES As Long = 30    ' cuántos nombres caben en un cuadro antes de decir «y N más»

' La orientación de diseño de ETABS (eFrameDesignOrientation), el tipo de sección (eFramePropType) y
' el tipo de material (eMatType).
Private Const OR_COLUMNA As Long = 1
Private Const OR_VIGA As Long = 2
Private Const OR_CONTRAVIENTO As Long = 3
Private Const SEC_I As Long = 1
Private Const SEC_AUTO As Long = 12
Private Const MAT_ACERO As Long = 1
Private Const MAT_FRIO As Long = 5

' Lo que es una sección para esta lectura (ClaseDeSeccion).
Private Const C_NO As Long = 0            ' no es de acero (concreto, «None»)
Private Const C_IR As Long = 1            ' IR con su perfil en IMCA5: la que revisa REVISION DE VIGAS
Private Const C_NOIR As Long = 2          ' de acero, pero no es una I
Private Const C_SINIMCA As Long = 3       ' una I de acero cuyo perfil no está en IMCA5
Private Const C_ILEGIBLE As Long = 4      ' no se pudo saber su forma o su material
Private Const C_AUTO As Long = 5          ' una lista de selección automática: se ve barra por barra

' Las columnas del resumen (desde 0, de AD a AM).
Private Const R_EST As Long = 0
Private Const R_LIS As Long = 1
Private Const R_DCM As Long = 2
Private Const R_DCV As Long = 3
Private Const R_DCD As Long = 4
Private Const R_GOB As Long = 5
Private Const R_TIPO As Long = 6
Private Const R_ZONA As Long = 7
Private Const R_LB As Long = 8
Private Const R_OBS As Long = 9

' Los renglones de REVISION DE VIGAS que usa CALCULAR (HojaRevisionConocida). Los datos que escribe
' cada viga van en el orden de CadLinkEtabs.Guardar (1 a 7).
Private vId As Long, vMu As Long, vVu As Long, vL As Long, vPerfil As Long, vOrigen As Long, vDelta As Long
Private vLb As Long, vCb As Long, vD As Long, vTipo As Long, vZona As Long, vCongruencia As Long
Private vFlexion As Long, vCortante As Long, vDeflexion As Long, vArea As Long, vFy As Long

' Lo leído de cada viga (Calcular) y lo que se dice de ellas, para escribirlo al final (Escribir).
Private gFilas() As Variant, gClaves() As String, gN As Long, gPorSec As Object, gSinRes As Long, gSinResNom As String, gSinDef As Long, gSinDefNom As String

'========================================================================== LEER DE ETABS
Public Sub LeerTodasLasVigasDeAcero()
    Dim we As Object, sm As Object, t0 As Double, falta As String, faltan As String, msg As String, ok As Boolean, prev As Long
    Dim comboDef As String, txtDis As String, dis As Variant, servicio As Variant, ret As Long, i As Long, j As Long, k As Long
    Dim nk As Long, combos() As String, nc_ As Long, casos() As String, lista() As String, grupo As String
    Dim lCD As Variant, lCM As Variant, lCV As Variant, faltaCaso As String, ppIncl As Boolean, nCargas As Long
    Dim n As Long, nom() As String, sec() As String, pis() As String, pt1() As String, pt2() As String
    Dim x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double
    Dim ang() As Double, dx1() As Double, dx2() As Double, dy1() As Double, dy2() As Double, dz1() As Double, dz2() As Double, card() As Long
    Dim nl As Long, nnl() As String, labs() As String, stos() As String, etq As Object, clases As Object, cl As Variant, s As String, sAuto As String
    Dim noIR As Object, sinImca As Object, ilegibles As Object, sinAuto As Object, columnas As Long, contravientos As Long, otros As Long, porNota As Object
    Dim orient As Long, idx() As Long, vSec() As String, nV As Long, props As Object

    t0 = Timer
    gN = 0: gSinRes = 0: gSinResNom = "": gSinDef = 0: gSinDefNom = ""
    Set we = ThisWorkbook.Worksheets(H_ETB)
    falta = HojaEtabsConocida(we)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se leyó nada.", vbExclamation: Exit Sub

    Set sm = CadLinkEtabs.SapModel()
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en ETABS.", vbExclamation: Exit Sub

    ' Las combinaciones, con las reglas de la macro del libro: la de servicio (C3) tiene que existir; las de
    ' diseño (C5) también, todas («*» o vacío: todas menos la de servicio). Los casos de Q3, Q5 y Q6 son
    ' opcionales: si uno no existe se lee todo menos las cargas equivalentes, y se dice.
    comboDef = Trim(CStr(we.Range("C3").Value))
    servicio = CadLinkEtabs.DeLaLista(sm, comboDef, faltan)
    If IsEmpty(servicio) Or Len(comboDef) = 0 Then
        MsgBox "La combinación de servicio '" & comboDef & "' no existe en el modelo." & vbCrLf & "Escriba en la celda C3 el nombre que usa ETABS.", vbExclamation
        Exit Sub
    End If
    comboDef = CStr(servicio(0))
    On Error Resume Next
    ret = sm.RespCombo.GetNameList(nk, combos)
    If Err.Number <> 0 Or ret <> 0 Then nk = 0
    Err.Clear
    ret = sm.LoadCases.GetNameList(nc_, casos)
    If Err.Number <> 0 Or ret <> 0 Then nc_ = 0
    Err.Clear
    On Error GoTo 0
    txtDis = Trim(CStr(we.Range("C5").Value))
    grupo = Trim(CStr(we.Range("C4").Value))
    If txtDis = "*" Or txtDis = "" Then
        k = 0
        If nk > 0 Then ReDim lista(0 To nk - 1)
        For i = 0 To nk - 1
            If StrComp(combos(i), comboDef, vbTextCompare) <> 0 Then lista(k) = combos(i): k = k + 1
        Next i
        If k = 0 Then MsgBox "No hay combinaciones de diseño. Revise la celda C5.", vbExclamation: Exit Sub
        ReDim Preserve lista(0 To k - 1)
        dis = lista
    Else
        dis = CadLinkEtabs.DeLaLista(sm, txtDis, faltan)
        If Len(faltan) > 0 Then
            MsgBox "Estas combinaciones de diseño no existen en el modelo (celda C5, grupo " & grupo & "):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan) & vbCrLf & vbCrLf & _
                   "Revise el nombre en ETABS o corrija la celda C5. No se leyó nada.", vbExclamation
            Exit Sub
        End If
        If IsEmpty(dis) Then MsgBox "No hay combinaciones de diseño. Revise la celda C5.", vbExclamation: Exit Sub
    End If
    lCM = ListaDeCasos(sm, CStr(we.Range("Q3").Value), faltaCaso)
    lCD = ListaDeCasos(sm, CStr(we.Range("Q5").Value), faltaCaso)
    lCV = ListaDeCasos(sm, CStr(we.Range("Q6").Value), faltaCaso)
    If Len(faltaCaso) > 0 Then
        lCD = Empty: lCM = Empty: lCV = Empty
    End If
    nCargas = Cuantos(lCD) + Cuantos(lCM) + Cuantos(lCV)
    ppIncl = (UCase(Trim(CStr(we.Range("Q4").Value))) = "SI")

    ' Todo en kgf-cm; las unidades del modelo y su selección para la salida regresan pase lo que pase
    ' (Restaurar).
    prev = CadLinkEtabs.PonerKgfCm(sm)
    CadLinkEtabs.GuardarSalida sm
    On Error GoTo Falla

    ' Todos los frames de un jalón: nombre, sección, piso, nudos y coordenadas.
    ret = sm.FrameObj.GetAllFrames(n, nom, sec, pis, pt1, pt2, x1, y1, z1, x2, y2, z2, ang, dx1, dx2, dy1, dy2, dz1, dz2, card)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de frames (FrameObj.GetAllFrames)"

    ' Las etiquetas y los pisos de un jalón (si ETABS no los da así, se piden viga por viga).
    Set etq = CreateObject("Scripting.Dictionary")
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetLabelNameList(nl, nnl, labs, stos)
    If Err.Number <> 0 Or ret <> 0 Then nl = 0
    Err.Clear
    On Error GoTo Falla
    For i = 0 To nl - 1
        If Not etq.Exists(nnl(i)) Then etq.Add nnl(i), Array(labs(i), stos(i))
    Next i

    ' Cada sección se clasifica una vez (ClaseDeSeccion) y cada barra de acero se ve por su orientación
    ' de diseño: viga (Beam), o contraviento (Brace) con «VIGA DE ACERO» en las notas de su sección IR.
    Set clases = CreateObject("Scripting.Dictionary")
    Set noIR = CreateObject("Scripting.Dictionary")
    Set sinImca = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    Set sinAuto = CreateObject("Scripting.Dictionary")
    Set porNota = CreateObject("Scripting.Dictionary")
    If n > 0 Then ReDim idx(1 To n): ReDim vSec(1 To n)
    For i = 0 To n - 1
        s = sec(i)
        cl = Clase(sm, clases, s)
        If cl(0) = C_AUTO Then
            ' La sección de análisis de esta barra, dentro de su lista (GetSection).
            s = "": sAuto = ""
            On Error Resume Next
            ret = -1
            ret = sm.FrameObj.GetSection(nom(i), s, sAuto)
            If Err.Number <> 0 Or ret <> 0 Then s = ""
            Err.Clear
            On Error GoTo Falla
            If Len(s) = 0 Or s = sec(i) Then
                cl = Array(C_NO)
                CadLinkEtabs.Contar sinAuto, sec(i)
            Else
                cl = Clase(sm, clases, s)
                If cl(0) = C_AUTO Then cl = Array(C_NO): CadLinkEtabs.Contar sinAuto, sec(i)
            End If
        End If
        If cl(0) = C_ILEGIBLE Then CadLinkEtabs.Contar ilegibles, s
        If cl(0) = C_IR Or cl(0) = C_NOIR Or cl(0) = C_SINIMCA Then
            orient = Orientacion(sm, nom(i), x1(i), y1(i), z1(i), x2(i), y2(i), z2(i))
            If orient = OR_CONTRAVIENTO And cl(0) <> C_NOIR Then
                If CadLinkEtabs.TieneMarca(CStr(cl(2)), MARCA) Then orient = OR_VIGA: CadLinkEtabs.Contar porNota, s
            End If
            Select Case orient
                Case OR_VIGA
                    Select Case cl(0)
                        Case C_IR
                            nV = nV + 1
                            idx(nV) = i: vSec(nV) = s
                        Case C_NOIR
                            CadLinkEtabs.Contar noIR, s
                        Case C_SINIMCA
                            CadLinkEtabs.Contar sinImca, s
                    End Select
                Case OR_COLUMNA
                    columnas = columnas + 1
                Case OR_CONTRAVIENTO
                    contravientos = contravientos + 1
                Case Else
                    otros = otros + 1
            End Select
        End If
    Next i

    ' Lo de cada viga: el renglón de la hoja ETABS, con las reglas de LeerVigasSeleccionadasETABS.
    If nV > 0 Then
        Set props = CreateObject("Scripting.Dictionary")
        Calcular sm, nV, idx, vSec, nom, pis, pt1, pt2, x1, y1, z1, x2, y2, z2, etq, clases, props, dis, comboDef, lCD, lCM, lCV, nCargas, ppIncl
    End If
    ok = True

Restaurar:
    On Error Resume Next
    CadLinkEtabs.DevolverSalida sm
    CadLinkEtabs.DevolverUnidades sm, prev
    Err.Clear
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de ETABS (" & msg & ")." & vbCrLf & "ETABS se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    If nV = 0 Or gN = 0 Then
        msg = "No se leyó ninguna viga de acero: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If noIR.Count + sinImca.Count + ilegibles.Count + sinAuto.Count + gSinRes = 0 Then
            msg = msg & "El modelo no tiene barras de acero que ETABS diseñe como vigas. Se leen las barras cuya sección es de un material " & _
                  "de acero (Steel) y cuya orientación de diseño es viga (las horizontales), y las inclinadas cuya sección IR dice «" & MARCA & _
                  "» en sus notas (Define > Section Properties > Frame Sections > la sección > Notes)."
        Else
            msg = msg & Omitidos(noIR, sinImca, ilegibles, sinAuto)
        End If
        If columnas + contravientos + otros > 0 Then msg = msg & vbCrLf & vbCrLf & NoSonVigas(columnas, contravientos, otros)
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    Escribir we, nk, combos, nc_, casos
    msg = gN & IIf(gN = 1, " viga de acero leída", " vigas de acero leídas") & " de ETABS (" & Format(Timer - t0, "0.0") & " s):" & vbCrLf & CadLinkEtabs.PorClave(gPorSec)
    falta = Omitidos(noIR, sinImca, ilegibles, sinAuto)
    If Len(falta) > 0 Then msg = msg & vbCrLf & vbCrLf & falta
    If gSinDef > 0 Then msg = msg & vbCrLf & vbCrLf & "Sin deflexión de la combinación de servicio («sin resultado» en la columna O): " & gSinDefNom & Mas(gSinDef) & "."
    If porNota.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Inclinadas que se tratan como vigas por la nota «" & MARCA & "» de su sección: " & CadLinkEtabs.PorClave(porNota) & "."
    If columnas + contravientos + otros > 0 Then msg = msg & vbCrLf & vbCrLf & NoSonVigas(columnas, contravientos, otros)
    If Len(faltaCaso) > 0 Then
        msg = msg & vbCrLf & vbCrLf & "El caso de carga '" & faltaCaso & "' (celdas Q3 a Q6) no existe en el modelo: se leyeron Mu, Vu, L y la deflexión, " & _
              "pero no las cargas wCM, wCM,d y wCV. Los nombres de los casos del modelo quedaron en la columna AA."
    End If
    msg = msg & vbCrLf & vbCrLf & "Pulse «CALCULAR TODAS LAS VIGAS» para revisarlas con la hoja REVISION DE VIGAS."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Los casos (o combinaciones) de una lista de la hoja (Q3, Q5 o Q6), como ResolverLista de la macro: vacía
' no es error; si un nombre no existe, en «falta» queda el primero que no (si no había otro antes: se
' preguntan en el orden de la macro, Q3, Q5 y Q6).
Private Function ListaDeCasos(sm As Object, ByVal txt As String, ByRef falta As String) As Variant
    Dim faltan As String, partes As Variant
    ListaDeCasos = Empty
    If Len(Trim(txt)) = 0 Then Exit Function
    ListaDeCasos = CadLinkEtabs.DeLaLista(sm, txt, faltan)
    If Len(faltan) > 0 And Len(falta) = 0 Then
        partes = Split(faltan, vbCrLf)
        falta = Trim(CStr(partes(0)))
    End If
End Function

Private Function Cuantos(v As Variant) As Long
    If Not IsEmpty(v) Then Cuantos = UBound(v) - LBound(v) + 1
End Function

' La clase de una sección, del diccionario o leída de ETABS una vez: Array(clase, perfil, notas, material).
Private Function Clase(sm As Object, clases As Object, ByVal s As String) As Variant
    If Not clases.Exists(s) Then clases.Add s, ClaseDeSeccion(sm, s)
    Clase = clases(s)
End Function

' Qué es una sección: C_NO, C_IR (con su perfil de IMCA5), C_NOIR, C_SINIMCA, C_ILEGIBLE o C_AUTO.
' Primero su forma (GetTypeOAPI: una lista de selección automática se ve barra por barra), luego su
' material (PropFrame.GetMaterial y su tipo, PropMaterial.GetMaterial); de una I, sus notas (GetI) y su
' perfil de IMCA5 con PerfilIMCA5 del libro, la misma regla del botón 1.
Private Function ClaseDeSeccion(sm As Object, ByVal s As String) As Variant
    Dim tipo As Long, ret As Long, conForma As Boolean, leida As Boolean, mat As String, tm As Long, color As Long, notas As String, guid As String
    Dim fn As String, matI As String, t3 As Double, t2 As Double, tf As Double, tw As Double, t2b As Double, tfb As Double, perfil As String

    If Len(Trim(s)) = 0 Or UCase(Trim(s)) = "NONE" Then ClaseDeSeccion = Array(C_NO, "", "", ""): Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(s, tipo)
    conForma = (Err.Number = 0 And ret = 0)
    Err.Clear
    If conForma And tipo = SEC_AUTO Then
        On Error GoTo 0
        ClaseDeSeccion = Array(C_AUTO, "", "", "")
        Exit Function
    End If
    ret = -1
    ret = sm.PropFrame.GetMaterial(s, mat)
    leida = (Err.Number = 0 And ret = 0)
    Err.Clear
    If leida Then
        ret = -1
        ret = sm.PropMaterial.GetMaterial(mat, tm, color, notas, guid)
        leida = (Err.Number = 0 And ret = 0)
        Err.Clear
    End If
    On Error GoTo 0
    If Not leida Then ClaseDeSeccion = Array(C_ILEGIBLE, "", "", ""): Exit Function
    If tm <> MAT_ACERO And tm <> MAT_FRIO Then ClaseDeSeccion = Array(C_NO, "", "", mat): Exit Function
    If Not conForma Then ClaseDeSeccion = Array(C_ILEGIBLE, "", "", mat): Exit Function
    If tipo <> SEC_I Then ClaseDeSeccion = Array(C_NOIR, "", "", mat): Exit Function

    notas = ""
    On Error Resume Next
    ret = sm.PropFrame.GetI(s, fn, matI, t3, t2, tf, tw, t2b, tfb, color, notas, guid)
    If Err.Number <> 0 Or ret <> 0 Then notas = ""
    Err.Clear
    On Error GoTo 0
    perfil = CStr(Application.Run("ETABS_Vigas.PerfilIMCA5", s))
    If Len(perfil) = 0 Then ClaseDeSeccion = Array(C_SINIMCA, "", notas, mat) Else ClaseDeSeccion = Array(C_IR, perfil, notas, mat)
End Function

' La orientación de diseño de una barra (FrameObj.GetDesignOrientation). Si ETABS no la da, por su
' geometría: columna si la parte vertical es al menos 0.7 del largo, viga si es a lo más 0.1,
' contraviento entre las dos. Esa regla está adaptada de motor/etabs/oapi/extractor_completo.py de
' STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
Private Function Orientacion(sm As Object, ByVal nombre As String, ByVal xa As Double, ByVal ya As Double, ByVal za As Double, _
                             ByVal xb As Double, ByVal yb As Double, ByVal zb As Double) As Long
    Dim o As Long, ret As Long, largo As Double
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetDesignOrientation(nombre, o)
    If Err.Number = 0 And ret = 0 Then
        On Error GoTo 0
        Orientacion = o
        Exit Function
    End If
    Err.Clear
    On Error GoTo 0
    largo = Sqr((xb - xa) ^ 2 + (yb - ya) ^ 2 + (zb - za) ^ 2)
    If largo <= 0 Then
        Orientacion = 4
    ElseIf Abs(zb - za) >= 0.7 * largo Then
        Orientacion = OR_COLUMNA
    ElseIf Abs(zb - za) <= 0.1 * largo Then
        Orientacion = OR_VIGA
    Else
        Orientacion = OR_CONTRAVIENTO
    End If
End Function

' Los renglones de las vigas, como los arma LeerVigasSeleccionadasETABS, en tres pasadas para no
' cambiar la salida de ETABS viga por viga: las combinaciones de diseño (la envolvente de Pu, Vu, Mu+ y
' Mu−), la de servicio (la deflexión) y cada caso de Q3, Q5 y Q6 (las cargas equivalentes). Cada
' FrameForce es el de la macro, con lo mismo seleccionado, así que los números son los mismos.
Private Sub Calcular(sm As Object, ByVal nV As Long, idx() As Long, vSec() As String, nom() As String, pis() As String, pt1() As String, pt2() As String, _
                     x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double, etq As Object, clases As Object, props As Object, _
                     dis As Variant, ByVal comboDef As String, lCD As Variant, lCM As Variant, lCV As Variant, ByVal nCargas As Long, ByVal ppIncl As Boolean)
    Dim v As Long, i As Long, j As Long, k As Long, ret As Long, nRes As Long, s As String, pr As Variant, cl As Variant
    Dim rObj() As String, rObjSta() As Double, rElm() As String, rElmSta() As Double, rCaso() As String, rTipoPaso() As String, rPaso() As Double
    Dim P() As Double, V2() As Double, V3() As Double, T() As Double, M2() As Double, M3() As Double
    Dim Pmax As Double, Vmax As Double, Mpos As Double, Mneg As Double, cM As String, cV As String, cMp As String
    Dim conRes() As Boolean, Lobj() As Double, EI() As Double, fW() As Double, f() As Variant, lab As String, piso As String, modO() As Double, fI As Double, fw_ As Double
    Dim u3 As Object, u3i As Double, u3j As Double, dRel As Double, dAbs As Double, okDef As Boolean, dR As Double, dA As Double
    Dim tot() As Double, lista As Variant, l As Long, wCMe As Double, wCDe As Double, wCVe As Double, nivel As Object, z As Double

    ReDim conRes(1 To nV): ReDim Lobj(1 To nV): ReDim EI(1 To nV): ReDim fW(1 To nV): ReDim gFilas(1 To nV): ReDim tot(1 To nV, 0 To 2)
    gN = 0: gSinRes = 0: gSinResNom = "": gSinDef = 0: gSinDefNom = ""
    Set gPorSec = CreateObject("Scripting.Dictionary")
    Set nivel = CreateObject("Scripting.Dictionary")

    ' 1. Las combinaciones de diseño: Pu, Vu, Mu+ y Mu− de cada viga (la envolvente de la macro).
    k = CadLinkEtabs.SeleccionarSalida(sm, dis)
    If k = 0 Then Err.Raise 1004, , "ETABS no aceptó las combinaciones de diseño para la salida (Results.Setup)"
    For v = 1 To nV
        i = idx(v): s = vSec(v)
        ReDim f(1 To NC)
        lab = "": piso = ""
        If etq.Exists(nom(i)) Then
            lab = CStr(etq(nom(i))(0)): piso = CStr(etq(nom(i))(1))
        Else
            On Error Resume Next
            ret = sm.FrameObj.GetLabelFromName(nom(i), lab, piso)
            Err.Clear
            On Error GoTo 0
        End If
        If Len(piso) = 0 Then piso = pis(i)
        Lobj(v) = Sqr((x2(i) - x1(i)) ^ 2 + (y2(i) - y1(i)) ^ 2 + (z2(i) - z1(i)) ^ 2)

        ' La rigidez E·I33 con los modificadores de la barra y de la sección, y el del peso.
        pr = Propiedades(sm, props, clases, s)
        fI = 1#
        On Error Resume Next
        ret = -1
        ret = sm.FrameObj.GetModifiers(nom(i), modO)
        If Err.Number <> 0 Then ret = -1
        Err.Clear
        On Error GoTo 0
        If ret = 0 Then fI = fI * modO(5)
        If pr(3) Then fI = fI * pr(4)
        EI(v) = pr(1) * pr(0) * fI
        If ppIncl Then
            fw_ = 1#
            If ret = 0 Then fw_ = fw_ * modO(7)
            If pr(3) Then fw_ = fw_ * pr(5)
            fW(v) = fw_
        End If

        Pmax = 0: Vmax = 0: Mpos = 0: Mneg = 0: cM = "": cV = "": cMp = ""
        ret = Fuerzas(sm, nom(i), nRes, rObj, rObjSta, rElm, rElmSta, rCaso, rTipoPaso, rPaso, P, V2, V3, T, M2, M3)
        If ret = 0 And nRes > 0 Then
            conRes(v) = True
            For j = 0 To nRes - 1
                If Abs(P(j)) > Abs(Pmax) Then Pmax = P(j)
                If Abs(V2(j)) > Vmax Then Vmax = Abs(V2(j)): cV = rCaso(j)
                If M3(j) > Mpos Then Mpos = M3(j)
                If M3(j) < Mneg Then Mneg = M3(j)
            Next j
            If Mpos > 0 Then cMp = CasoDeMaximo(rCaso, M3, nRes, Mpos)
            If Mpos >= -Mneg Then cM = CasoDeMaximo(rCaso, M3, nRes, Mpos) Else cM = CasoDeMaximo(rCaso, M3, nRes, Mneg)
            cl = clases(s)
            f(1) = lab: f(2) = piso: f(3) = nom(i): f(4) = s: f(5) = cl(1): f(6) = Lobj(v)
            f(7) = Pmax: f(8) = Vmax: f(9) = Mpos: f(10) = Mneg: f(11) = IIf(Mpos >= -Mneg, Mpos, -Mneg)
            f(12) = cM: f(13) = cV: f(20) = cMp
            gFilas(v) = f
            ' Lo alto del piso: el nudo más alto de sus vigas.
            z = z1(i)
            If z2(i) > z Then z = z2(i)
            If Not nivel.Exists(piso) Then
                nivel.Add piso, z
            ElseIf z > nivel(piso) Then
                nivel(piso) = z
            End If
        Else
            gSinRes = gSinRes + 1
            If gSinRes <= MAX_NOMBRES Then gSinResNom = gSinResNom & IIf(gSinRes > 1, ", ", "") & IIf(Len(lab) > 0, lab, nom(i)) & " (" & piso & ")"
        End If
    Next v

    ' 2. La combinación de servicio: el desplazamiento vertical de los nudos (cada nudo una vez) y la
    ' deflexión relativa a la cuerda (Deflexion, la integración de la macro).
    Set u3 = CreateObject("Scripting.Dictionary")
    k = CadLinkEtabs.SeleccionarSalida(sm, Array(comboDef))
    For v = 1 To nV
        If conRes(v) Then
            i = idx(v)
            f = gFilas(v)
            u3i = DesplazamientoU3(sm, u3, pt1(i))
            u3j = DesplazamientoU3(sm, u3, pt2(i))
            okDef = False
            ret = Fuerzas(sm, nom(i), nRes, rObj, rObjSta, rElm, rElmSta, rCaso, rTipoPaso, rPaso, P, V2, V3, T, M2, M3)
            If ret = 0 And nRes > 1 And EI(v) > 0 Then okDef = Deflexion(rObjSta, M3, rTipoPaso, rPaso, nRes, EI(v), u3i, u3j, dRel, dAbs)
            If okDef Then
                f(14) = dRel: f(15) = u3i: f(16) = u3j: f(17) = dAbs
            Else
                f(14) = "sin resultado"
                gSinDef = gSinDef + 1
                If gSinDef <= MAX_NOMBRES Then gSinDefNom = gSinDefNom & IIf(gSinDef > 1, ", ", "") & CStr(f(1)) & " (" & CStr(f(2)) & ")"
            End If
            gFilas(v) = f
        End If
    Next v

    ' 3. Las cargas uniformes equivalentes de servicio (WEquiv de la macro): por cada caso de cada lista,
    ' la deflexión de esa viga como si fuera simplemente apoyada, sumadas en el orden de la lista.
    If nCargas > 0 Then
        For l = 0 To 2
            Select Case l
                Case 0: lista = lCD
                Case 1: lista = lCM
                Case Else: lista = lCV
            End Select
            If Not IsEmpty(lista) Then
                For k = LBound(lista) To UBound(lista)
                    ret = CadLinkEtabs.SeleccionarSalida(sm, Array(CStr(lista(k))))
                    For v = 1 To nV
                        If conRes(v) And Lobj(v) > 0 And EI(v) > 0 Then
                            ret = Fuerzas(sm, nom(idx(v)), nRes, rObj, rObjSta, rElm, rElmSta, rCaso, rTipoPaso, rPaso, P, V2, V3, T, M2, M3)
                            If ret = 0 And nRes > 1 Then
                                If Deflexion(rObjSta, M3, rTipoPaso, rPaso, nRes, EI(v), 0, 0, dR, dA) Then tot(v, l) = tot(v, l) + dR
                            End If
                        End If
                    Next v
                Next k
            End If
        Next l
        For v = 1 To nV
            If conRes(v) Then
                f = gFilas(v)
                If Lobj(v) > 0 And EI(v) > 0 Then
                    wCDe = tot(v, 0) * 384 * EI(v) / (5 * Lobj(v) ^ 4) * 100
                    wCMe = tot(v, 1) * 384 * EI(v) / (5 * Lobj(v) ^ 4) * 100 + wCDe
                    wCVe = tot(v, 2) * 384 * EI(v) / (5 * Lobj(v) ^ 4) * 100
                    pr = Propiedades(sm, props, clases, vSec(v))
                    If ppIncl And pr(6) Then wCMe = wCMe - pr(2) * pr(7) * fW(v) * 100
                    f(21) = wCMe: f(22) = wCDe: f(23) = wCVe
                End If
                gFilas(v) = f
            End If
        Next v
    End If

    ' El orden: del piso más alto al más bajo y, en cada piso, por etiqueta y por nombre.
    ReDim gClaves(1 To nV)
    For v = 1 To nV
        If conRes(v) Then
            gN = gN + 1
            f = gFilas(v)
            gFilas(gN) = f
            gClaves(gN) = Format(1000000000# - nivel(CStr(f(2))), "0000000000.000") & "|" & UCase(CStr(f(2))) & "|" & CadLinkEtabs.ClaveNatural(CStr(f(1))) & "|" & CadLinkEtabs.ClaveNatural(CStr(f(3)))
            CadLinkEtabs.Contar gPorSec, CStr(f(4))
        End If
    Next v
End Sub

' Lo de una sección que usa la deflexión, leído una vez: Array(I33, E, Area, modificadores leídos,
' modificador de I33, modificador del peso, peso volumétrico leído, peso volumétrico).
Private Function Propiedades(sm As Object, props As Object, clases As Object, ByVal s As String) As Variant
    Dim ret As Long, a As Double, as2 As Double, as3 As Double, tors As Double, i22 As Double, i33 As Double, s22 As Double, s33 As Double
    Dim z22 As Double, z33 As Double, r22 As Double, r33 As Double, mat As String, e As Double, nu As Double, alfa As Double, g As Double
    Dim modS() As Double, conMod As Boolean, fI As Double, fW As Double, wDen As Double, mDen As Double, conPeso As Boolean

    If props.Exists(s) Then Propiedades = props(s): Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetSectProps(s, a, as2, as3, tors, i22, i33, s22, s33, z22, z33, r22, r33)
    If Err.Number <> 0 Or ret <> 0 Then a = 0: i33 = 0
    Err.Clear
    mat = CStr(Clase(sm, clases, s)(3))
    ret = -1
    ret = sm.PropMaterial.GetMPIsotropic(mat, e, nu, alfa, g)
    If Err.Number <> 0 Or ret <> 0 Then e = 0
    Err.Clear
    ret = -1
    ret = sm.PropFrame.GetModifiers(s, modS)
    conMod = (Err.Number = 0 And ret = 0)
    Err.Clear
    If conMod Then fI = modS(5): fW = modS(7)
    ret = -1
    ret = sm.PropMaterial.GetWeightAndMass(mat, wDen, mDen)
    conPeso = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    props.Add s, Array(i33, e, a, conMod, fI, fW, conPeso, wDen)
    Propiedades = props(s)
End Function

' FrameForce de una barra (por su objeto, como la macro) en lo seleccionado para la salida; si ETABS
' falla con esa barra, regresa -1 (la barra se queda sin resultados y se dice).
Private Function Fuerzas(sm As Object, ByVal nombre As String, ByRef nRes As Long, rObj() As String, rObjSta() As Double, rElm() As String, rElmSta() As Double, _
                         rCaso() As String, rTipoPaso() As String, rPaso() As Double, P() As Double, V2() As Double, V3() As Double, T() As Double, M2() As Double, M3() As Double) As Long
    Dim ret As Long
    nRes = 0
    On Error Resume Next
    ret = -1
    ret = sm.Results.FrameForce(nombre, 0, nRes, rObj, rObjSta, rElm, rElmSta, rCaso, rTipoPaso, rPaso, P, V2, V3, T, M2, M3)
    If Err.Number <> 0 Then ret = -1
    Err.Clear
    On Error GoTo 0
    Fuerzas = ret
End Function

' El primer renglón cuyo momento es el buscado: su combinación (CasoDeMaximo de la macro).
Private Function CasoDeMaximo(casos() As String, M() As Double, ByVal n As Long, ByVal objetivo As Double) As String
    Dim k As Long
    For k = 0 To n - 1
        If M(k) = objetivo Then CasoDeMaximo = casos(k): Exit Function
    Next k
End Function

' El desplazamiento vertical U3 de un nudo en lo seleccionado para la salida (el primer renglón, como
' DesplazamientoU3 de la macro); cada nudo se pide una vez.
Private Function DesplazamientoU3(sm As Object, u3 As Object, ByVal punto As String) As Double
    Dim n As Long, o() As String, e() As String, c() As String, st() As String, sn() As Double
    Dim U1() As Double, U2() As Double, U3_() As Double, R1() As Double, R2() As Double, R3() As Double, ret As Long, d As Double
    If u3.Exists(punto) Then DesplazamientoU3 = u3(punto): Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.Results.JointDispl(punto, 0, n, o, e, c, st, sn, U1, U2, U3_, R1, R2, R3)
    If Err.Number = 0 And ret = 0 And n > 0 Then d = U3_(0)
    Err.Clear
    On Error GoTo 0
    u3.Add punto, d
    DesplazamientoU3 = d
End Function

' La deflexión de una viga, con la integración de Deflexion de ETABS_Vigas (la misma, paso por paso, para
' que el número sea el mismo): integra dos veces la curvatura M3/EI, con el momento interpolado por
' parábolas entre estaciones, y la mide respecto a la cuerda entre la primera y la última estación
' (dRel); dAbs suma el desplazamiento de los nudos. Solo el primer paso de la combinación.
Private Function Deflexion(sta() As Double, M3() As Double, tipo() As String, paso() As Double, ByVal n As Long, _
                           ByVal EI As Double, ByVal u3i As Double, ByVal u3j As Double, ByRef dRel As Double, ByRef dAbs As Double) As Boolean
    Const SUBDIV As Long = 8
    Dim x() As Double, M() As Double, m_ As Long, k As Long, a As Long, b As Long, tx As Double
    ReDim x(0 To n - 1): ReDim M(0 To n - 1)
    For k = 0 To n - 1
        If tipo(k) = tipo(0) And paso(k) = paso(0) Then x(m_) = sta(k): M(m_) = M3(k): m_ = m_ + 1
    Next k
    If m_ < 2 Then Exit Function
    ' Por estación.
    For a = 0 To m_ - 2
        For b = a + 1 To m_ - 1
            If x(b) < x(a) Then
                tx = x(a): x(a) = x(b): x(b) = tx
                tx = M(a): M(a) = M(b): M(b) = tx
            End If
        Next b
    Next a
    ' Sin estaciones repetidas (las uniones entre elementos).
    Dim q As Long: q = 0
    For k = 1 To m_ - 1
        If x(k) - x(q) > 0.001 Then q = q + 1: x(q) = x(k): M(q) = M(k)
    Next k
    m_ = q + 1
    If m_ < 2 Then Exit Function
    ' El diagrama de momento, más denso.
    Dim nx As Long, xs() As Double, ms() As Double, s_ As Long, i0 As Long, t_ As Double
    Dim xa As Double, xb As Double, xc As Double
    nx = (m_ - 1) * SUBDIV + 1
    ReDim xs(0 To nx - 1): ReDim ms(0 To nx - 1)
    xs(0) = x(0): ms(0) = M(0)
    For k = 0 To m_ - 2
        i0 = k - 1
        If i0 < 0 Then i0 = 0
        If i0 > m_ - 3 Then i0 = m_ - 3
        For s_ = 1 To SUBDIV
            t_ = x(k) + (x(k + 1) - x(k)) * s_ / SUBDIV
            If m_ >= 3 Then
                xa = x(i0): xb = x(i0 + 1): xc = x(i0 + 2)
                ms(k * SUBDIV + s_) = M(i0) * (t_ - xb) * (t_ - xc) / ((xa - xb) * (xa - xc)) _
                                    + M(i0 + 1) * (t_ - xa) * (t_ - xc) / ((xb - xa) * (xb - xc)) _
                                    + M(i0 + 2) * (t_ - xa) * (t_ - xb) / ((xc - xa) * (xc - xb))
            Else
                ms(k * SUBDIV + s_) = M(k) + (M(k + 1) - M(k)) * s_ / SUBDIV
            End If
            xs(k * SUBDIV + s_) = t_
        Next s_
    Next k
    ' Doble integración (exacta para un momento lineal en cada subtramo).
    Dim y() As Double, th As Double, h As Double, k0 As Double, k1 As Double
    ReDim y(0 To nx - 1)
    y(0) = 0: th = 0
    For k = 0 To nx - 2
        h = xs(k + 1) - xs(k)
        k0 = ms(k) / EI: k1 = ms(k + 1) / EI
        y(k + 1) = y(k) + th * h + h * h * (2 * k0 + k1) / 6
        th = th + h * (k0 + k1) / 2
    Next k
    Dim Lc As Double, v As Double, vAbs As Double, peorAbs As Double
    Lc = xs(nx - 1) - xs(0)
    If Lc <= 0 Then Exit Function
    dRel = 0: peorAbs = 0
    For k = 0 To nx - 1
        v = y(k) - y(nx - 1) * (xs(k) - xs(0)) / Lc        ' negativa = hacia abajo
        If Abs(v) > dRel Then dRel = Abs(v)
        vAbs = u3i + (u3j - u3i) * (xs(k) - xs(0)) / Lc + v
        If Abs(vAbs) > Abs(peorAbs) Then peorAbs = vAbs
    Next k
    dAbs = Abs(peorAbs)
    Deflexion = True
End Function

' Los renglones en la hoja ETABS, ordenados, con las fórmulas de L/Δ y Δ ≤ L/240 de la macro en los que
' tienen deflexión; antes se borra lo leído (B10:X) y el resumen de CALCULAR (AD:AM). En AA y AB, los
' casos y las combinaciones del modelo, como los deja la macro (para copiar sus nombres en C3 a Q6).
Private Sub Escribir(we As Object, ByVal nk As Long, combos() As String, ByVal nc_ As Long, casos() As String)
    Dim orden() As Long, i As Long, j As Long, f As Variant, datos() As Variant, ultima As Long, fila As Long, lst() As Variant, m As Long

    ReDim orden(1 To gN)
    For i = 1 To gN
        orden(i) = i
    Next i
    CadLinkEtabs.Ordenar gClaves, orden, gN

    ultima = we.UsedRange.Row + we.UsedRange.Rows.Count - 1
    If ultima < FILA0 + 2000 Then ultima = FILA0 + 2000
    we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NC)).ClearContents
    we.Range(we.Cells(FILA0, COL_RES), we.Cells(ultima, COL_RES + NRES - 1)).ClearContents

    ReDim datos(1 To gN, 1 To NC)
    For i = 1 To gN
        f = gFilas(orden(i))
        fila = FILA0 + i - 1
        For j = 1 To NC
            datos(i, j) = f(j)
        Next j
        If Not IsEmpty(f(17)) Then
            datos(i, 18) = "=IF(O" & fila & ">0,G" & fila & "/O" & fila & ","""")"
            datos(i, 19) = "=IF(O" & fila & "="""","""",IF(O" & fila & "<=G" & fila & "/240,""CUMPLE"",""NO CUMPLE""))"
        End If
    Next i
    we.Range(we.Cells(FILA0, 2), we.Cells(FILA0 + gN - 1, 1 + NC)).Formula = datos

    we.Range(we.Cells(9, COL_CASOS), we.Cells(ultima, COL_CASOS + 1)).ClearContents
    we.Cells(9, COL_CASOS).Value = "Casos de carga del modelo"
    we.Cells(9, COL_CASOS + 1).Value = "Combinaciones del modelo"
    m = nc_
    If nk > m Then m = nk
    If m > 0 Then
        ReDim lst(1 To m, 1 To 2)
        For i = 0 To nc_ - 1
            lst(i + 1, 1) = casos(i)
        Next i
        For i = 0 To nk - 1
            lst(i + 1, 2) = combos(i)
        Next i
        we.Range(we.Cells(10, COL_CASOS), we.Cells(9 + m, COL_CASOS + 1)).Value = lst
    End If
End Sub

' Lo que no se leyó, contado y con nombre: no se omite nada callado.
Private Function Omitidos(noIR As Object, sinImca As Object, ilegibles As Object, sinAuto As Object) As String
    Dim r As String, t As Long
    If noIR.Count > 0 Then
        t = CadLinkEtabs.Total(noIR)
        r = r & "  · " & t & IIf(t = 1, " viga de acero con una sección que no es IR", " vigas de acero con secciones que no son IR") & " (" & CadLinkEtabs.PorClave(noIR) & _
            "): la hoja REVISION DE VIGAS revisa perfiles IR (W)." & vbCrLf
    End If
    If sinImca.Count > 0 Then
        t = CadLinkEtabs.Total(sinImca)
        r = r & "  · " & t & IIf(t = 1, " viga IR cuyo perfil no está", " vigas IR cuyo perfil no está") & " en la hoja IMCA5 (" & CadLinkEtabs.PorClave(sinImca) & _
            "): con «1. LEER VIGAS SELECCIONADAS EN ETABS» se elige el perfil a mano." & vbCrLf
    End If
    If gSinRes > 0 Then
        r = r & "  · " & gSinRes & IIf(gSinRes = 1, " viga", " vigas") & " sin resultados en las combinaciones de diseño: " & gSinResNom & Mas(gSinRes) & "." & vbCrLf
    End If
    If ilegibles.Count > 0 Then
        t = CadLinkEtabs.Total(ilegibles)
        r = r & "  · " & ilegibles.Count & IIf(ilegibles.Count = 1, " sección", " secciones") & " cuya forma o material no se pudo leer (" & CadLinkEtabs.PorClave(ilegibles) & _
            "; " & t & IIf(t = 1, " barra): no se sabe si es una viga de acero.", " barras): no se sabe si son vigas de acero.") & vbCrLf
    End If
    If sinAuto.Count > 0 Then
        t = CadLinkEtabs.Total(sinAuto)
        r = r & "  · " & t & IIf(t = 1, " barra", " barras") & " con una lista de selección automática cuya sección de análisis no se pudo saber (" & CadLinkEtabs.PorClave(sinAuto) & ")." & vbCrLf
    End If
    If Len(r) > 0 Then Omitidos = "No se leyeron:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(r)
End Function

' «No son vigas (no se leen): 4 columnas y 2 contravientos de acero, por su orientación de diseño en ETABS.»
Private Function NoSonVigas(ByVal columnas As Long, ByVal contravientos As Long, ByVal otros As Long) As String
    Dim r As String
    If columnas > 0 Then r = columnas & IIf(columnas = 1, " columna", " columnas")
    If contravientos > 0 Then r = r & IIf(Len(r) > 0, IIf(otros > 0, ", ", " y "), "") & contravientos & IIf(contravientos = 1, " contraviento", " contravientos")
    If otros > 0 Then r = r & IIf(Len(r) > 0, " y ", "") & otros & IIf(otros = 1, " barra", " barras") & " sin orientación de viga, columna ni contraviento"
    NoSonVigas = "No son vigas (no se leen): " & r & " de acero, por su orientación de diseño en ETABS."
End Function

Private Function Mas(ByVal n As Long) As String
    If n > MAX_NOMBRES Then Mas = " y " & (n - MAX_NOMBRES) & " más"
End Function

'========================================================================== CALCULAR TODAS
Public Sub CalcularTodasLasVigas()
    Dim we As Object, wv As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long, j As Long
    Dim datos As Variant, revisiones As Variant, r As Variant, encabezados As Variant, anchos As Variant
    Dim cumplen As Long, noCumplen As Long, noCalc As Long, sinDelta As Long, cuales As String, sinCalc As String, sinDeltaNom As String, lista As String, nombre As String
    Dim conAxial As Long, conAxialNom As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wv = ThisWorkbook.Worksheets(H_VIG)
    falta = HojaEtabsConocida(we)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    falta = HojaRevisionConocida(wv)
    If Len(falta) > 0 Then MsgBox "La hoja REVISION DE VIGAS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 4).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene vigas. Pulse «LEER DE ETABS TODAS LAS VIGAS DE ACERO» (o «1. LEER VIGAS SELECCIONADAS EN ETABS»).", vbExclamation
        Exit Sub
    End If

    ' Lo que tiene REVISION DE VIGAS ahora: es lo que vuelve al final y lo que usa una viga que no trae
    ' un dato (sin perfil o sin deflexión de ETABS se queda el de la hoja, no el de la viga anterior). Lb
    ' también: es la de la hoja para todas, salvo en una viga más corta (UnaViga).
    CadLinkEtabs.Guardar Array(wv.Cells(vId, 3), wv.Cells(vMu, 3), wv.Cells(vVu, 3), wv.Cells(vL, 3), wv.Cells(vPerfil, 3), wv.Cells(vOrigen, 3), wv.Cells(vDelta, 3), wv.Cells(vLb, 3))
    revisiones = CadLinkEtabs.RevisionesDe(wv)

    ' Los encabezados, en el renglón de los de la tabla y con su estilo (el de X9), y los anchos.
    encabezados = Array("Resultado", "No cumple", "D/C flexión", "D/C cortante", "D/C deflexión", "Gobierna", "Sección", "Pandeo lateral", "Lb (cm)", "Observaciones")
    anchos = Array(13, 44, 9, 9, 10, 11, 9, 30, 8, 44)
    For j = 0 To NRES - 1
        we.Range("X9").Copy we.Cells(9, COL_RES + j)
        we.Cells(9, COL_RES + j).Value = encabezados(j)
        we.Columns(COL_RES + j).ColumnWidth = anchos(j)
    Next j
    we.Range(we.Cells(FILA0, COL_RES + R_DCM), we.Cells(ultima, COL_RES + R_DCD)).NumberFormat = "0.00"
    we.Range(we.Cells(FILA0, COL_RES + R_LB), we.Cells(ultima, COL_RES + R_LB)).NumberFormat = "0"

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NC)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        ' Como EnviarFila: un renglón sin nombre (columna D) no es viga.
        If Len(Texto(datos(i, 3))) > 0 Then
            r = UnaViga(datos, i, wv, revisiones)
            nombre = Texto(datos(i, 1)) & " (" & Texto(datos(i, 2)) & ")"
            Select Case r(R_EST)
                Case "CUMPLE"
                    cumplen = cumplen + 1
                Case "NO CUMPLE"
                    noCumplen = noCumplen + 1
                    If noCumplen <= MAX_NOMBRES Then cuales = cuales & IIf(noCumplen > 1, " · ", "") & nombre
                Case Else
                    noCalc = noCalc + 1
                    If noCalc <= MAX_NOMBRES Then sinCalc = sinCalc & IIf(noCalc > 1, vbCrLf, "") & "  " & nombre & ": " & r(R_LIS)
            End Select
            If r(R_EST) <> "NO SE CALCULÓ" And IsEmpty(r(R_DCD)) Then
                sinDelta = sinDelta + 1
                If sinDelta <= MAX_NOMBRES Then sinDeltaNom = sinDeltaNom & IIf(sinDelta > 1, ", ", "") & nombre
            End If
            If InStr(CStr(r(R_OBS)), "> 0.1·A·Fy") > 0 Then
                conAxial = conAxial + 1
                If conAxial <= MAX_NOMBRES Then conAxialNom = conAxialNom & IIf(conAxial > 1, ", ", "") & nombre
            End If
            we.Range(we.Cells(FILA0 + i - 1, COL_RES), we.Cells(FILA0 + i - 1, COL_RES + NRES - 1)).Value = r
        Else
            we.Range(we.Cells(FILA0 + i - 1, COL_RES), we.Cells(FILA0 + i - 1, COL_RES + NRES - 1)).ClearContents
        End If
        If i Mod 10 = 0 Then Application.StatusBar = "Calculando la viga " & i & " de " & n & "…"
    Next i

    ' REVISION DE VIGAS, como estaba antes de calcular.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If cumplen + noCumplen + noCalc = 0 Then MsgBox "La hoja ETABS no tiene vigas con nombre (columna D).", vbExclamation: Exit Sub
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " viga calculada", " vigas calculadas") & " con la hoja REVISION DE VIGAS (" & Format(Timer - t0, "0.0") & " s): " & _
            cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & Mas(noCumplen)
    If noCalc > 0 Then lista = lista & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    If sinDelta > 0 Then lista = lista & vbCrLf & vbCrLf & "Sin deflexión de ETABS (no se revisó su deflexión): " & sinDeltaNom & Mas(sinDelta) & "."
    If conAxial > 0 Then lista = lista & vbCrLf & vbCrLf & "Con carga axial mayor que 0.1·A·Fy (16.1.2.1: no trabajan solo en flexión; esta hoja no revisa la flexocompresión ni " & _
                                "la flexotensión, revíselas aparte): " & conAxialNom & Mas(conAxial) & "."
    lista = lista & vbCrLf & vbCrLf & "Lb = " & Format(Numero(wv.Cells(vLb, 3).Value), "0") & " cm (o L, en las vigas más cortas) y el factor Cb («" & Texto(wv.Cells(vCb, 3).Value) & _
            "») son los de REVISION DE VIGAS, los mismos para todas las vigas: el botón 2 del libro tampoco los cambia. Si el patín de compresión tiene " & _
            "soporte lateral continuo (una losa o una lámina bien conectada), escriba en REVISION DE VIGAS su Lb y vuelva a calcular."
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada viga está en la hoja ETABS, columnas AD a AM; REVISION DE VIGAS quedó como estaba."
    MsgBox lista, IIf(noCumplen + noCalc > 0, vbExclamation, vbInformation)
End Sub

' Una viga de la hoja ETABS por REVISION DE VIGAS: el resumen de AD a AM (R_EST a R_OBS). Si no se puede
' calcular, «NO SE CALCULÓ» y por qué (en la columna de lo que no cumple).
Private Function UnaViga(datos As Variant, ByVal i As Long, wv As Object, revisiones As Variant) As Variant
    Dim r(0 To 9) As Variant, perfil As String, deltaO As Variant, hayDelta As Boolean, k As Long, v As Variant, nom As String, lista As String, obs As String
    Dim dcM As Variant, dcV As Variant, dcD As Variant, x As Variant, lv As Variant, gob As String, mayor As Double

    ' Los datos, con las reglas de EnviarFila (y lo que el renglón no trae, como estaba la hoja).
    PonerDato 1, Cadena(datos(i, 1)) & " / " & Cadena(datos(i, 2)) & " (ETABS " & Cadena(datos(i, 3)) & ")"
    PonerDato 2, datos(i, 11)
    PonerDato 3, datos(i, 8)
    PonerDato 4, datos(i, 6)
    perfil = Texto(datos(i, 5))
    If Len(perfil) > 0 Then PonerDato 5, datos(i, 5) Else CadLinkEtabs.DevolverCelda 5
    deltaO = datos(i, 14)
    hayDelta = False
    If Not IsEmpty(deltaO) And Not IsError(deltaO) Then hayDelta = IsNumeric(deltaO)
    If hayDelta Then
        PonerDato 6, "ETABS"
        PonerDato 7, deltaO
    Else
        CadLinkEtabs.DevolverCelda 6
        CadLinkEtabs.DevolverCelda 7
    End If
    ' Lb y Cb no los cambia EnviarFila: son los de la hoja (el usuario los escribe a mano para cada viga). Con
    ' todas a la vez, Lb es la de la hoja (su valor, o su fórmula: con «=C11» cada viga se revisa con Lb = L),
    ' pero nunca mayor que la viga, que es lo que escribiría el usuario en una más corta.
    CadLinkEtabs.DevolverCelda 8
    x = Numero(wv.Cells(vLb, 3).Value)
    lv = Numero(wv.Cells(vL, 3).Value)
    If Not IsEmpty(x) And Not IsEmpty(lv) Then
        If x > lv And lv > 0 Then
            PonerDato 8, lv
            obs = "Lb = L: la de la hoja (" & Format(x, "0") & " cm) es mayor que L"
        End If
    End If

    If Len(perfil) = 0 Then
        r(R_EST) = "NO SE CALCULÓ"
        r(R_LIS) = "sin perfil de IMCA5 (" & Texto(datos(i, 4)) & "): elija el perfil con el botón 2"
        UnaViga = r: Exit Function
    End If
    If IsError(wv.Cells(vD, 3).Value) Then
        r(R_EST) = "NO SE CALCULÓ"
        r(R_LIS) = "el perfil «" & perfil & "» no está en IMCA5"
        UnaViga = r: Exit Function
    End If

    ' Las revisiones de la hoja (la columna D: CUMPLE, NO CUMPLE o N/A); sin deflexión de ETABS no se
    ' toman en cuenta las de deflexión, que serían de la viga que tenía la hoja.
    If Not IsEmpty(revisiones) Then
        For k = 1 To UBound(revisiones, 2)
            nom = CStr(revisiones(2, k))
            If hayDelta Or Left(nom, 9) <> "Deflexión" Then
                v = wv.Cells(revisiones(1, k), 4).Value
                If IsError(v) Then
                    lista = lista & IIf(Len(lista) > 0, " · ", "") & Corto(nom) & " (la fórmula da error)"
                ElseIf UCase(Trim(CStr(v))) = "NO CUMPLE" Then
                    lista = lista & IIf(Len(lista) > 0, " · ", "") & Corto(nom)
                End If
            End If
        Next k
    End If

    ' Las D/C: Mu/FR·Mn, Vu/VR y la mayor de las de deflexión que aplican (la columna C de cada revisión).
    dcM = Numero(wv.Cells(vFlexion, 3).Value)
    dcV = Numero(wv.Cells(vCortante, 3).Value)
    dcD = Empty
    If hayDelta And Not IsEmpty(revisiones) Then
        For k = 1 To UBound(revisiones, 2)
            If Left(CStr(revisiones(2, k)), 9) = "Deflexión" Then
                x = Numero(wv.Cells(revisiones(1, k), 3).Value)
                If Not IsEmpty(x) Then
                    If IsEmpty(dcD) Then
                        dcD = x
                    ElseIf x > dcD Then
                        dcD = x
                    End If
                End If
            End If
        Next k
    End If
    mayor = -1
    If Not IsEmpty(dcM) Then mayor = dcM: gob = "Flexión"
    If Not IsEmpty(dcV) Then
        If dcV > mayor Then mayor = dcV: gob = "Cortante"
    End If
    If Not IsEmpty(dcD) Then
        If dcD > mayor Then mayor = dcD: gob = "Deflexión"
    End If

    ' La hoja revisa flexión y cortante, sin la carga axial: un miembro trabaja solo en flexión si su fuerza
    ' axial no pasa de 0.1·Py = 0.1·A·Fy (16.1.2.1; en marcos contraventeados las vigas van en flexocompresión,
    ' 3.2.1.4). Si pasa, se dice: esa viga se revisa aparte (9.1 o 9.2).
    x = Numero(datos(i, 7))
    lv = Numero(wv.Cells(vArea, 3).Value)
    v = Numero(wv.Cells(vFy, 3).Value)
    If Not IsEmpty(x) And Not IsEmpty(lv) And Not IsEmpty(v) Then
        If Abs(x) > 0.1 * lv * v Then
            obs = obs & IIf(Len(obs) > 0, " · ", "") & "Pu = " & Format(Abs(x) / 1000, "0.0") & " t > 0.1·A·Fy = " & Format(0.1 * lv * v / 1000, "0.0") & _
                  " t: revísela en " & IIf(x < 0, "flexocompresión (9.1)", "flexotensión (9.2)")
        End If
    End If
    If Not hayDelta Then obs = obs & IIf(Len(obs) > 0, " · ", "") & "Sin deflexión de ETABS: no se revisó la deflexión"
    x = wv.Cells(vCongruencia, 3).Value
    If Not IsError(x) Then
        If Len(Texto(x)) > 0 And UCase(Texto(x)) <> "DATOS CONGRUENTES" Then obs = obs & IIf(Len(obs) > 0, " · ", "") & Texto(x)
    End If

    r(R_EST) = IIf(Len(lista) = 0, "CUMPLE", "NO CUMPLE")
    r(R_LIS) = lista
    r(R_DCM) = dcM
    r(R_DCV) = dcV
    r(R_DCD) = dcD
    r(R_GOB) = gob
    x = Numero(wv.Cells(vTipo, 3).Value)
    If Not IsEmpty(x) Then r(R_TIPO) = "Tipo " & x
    r(R_ZONA) = Texto(wv.Cells(vZona, 3).Value)
    r(R_LB) = Numero(wv.Cells(vLb, 3).Value)
    r(R_OBS) = obs
    UnaViga = r
End Function

' El nombre corto de una revisión de la hoja, hasta « (», «:» o « ≤»: «Flexión: Mu ≤ FR·Mn» es «Flexión»,
' «Deflexión total ≤ deflexión permisible» es «Deflexión total». Los textos del resumen son cortos (de 80
' letras o menos) para que la app de la hoja muestre cada viga como un renglón de su tabla.
Private Function Corto(ByVal nombre As String) As String
    Dim corte As Variant, p As Long
    Corto = nombre
    For Each corte In Array(" (", ":", " ≤")
        p = InStr(Corto, CStr(corte))
        If p > 1 Then Corto = Left(Corto, p - 1)
    Next corte
    Corto = Trim(Corto)
End Function

' Un dato en la columna C de REVISION DE VIGAS (PonerDato de la macro, el renglón ya buscado): 1 a 7, los de
' EnviarFila; 8, Lb.
Private Sub PonerDato(ByVal k As Long, ByVal v As Variant)
    Dim f As Long
    Select Case k
        Case 1: f = vId
        Case 2: f = vMu
        Case 3: f = vVu
        Case 4: f = vL
        Case 5: f = vPerfil
        Case 6: f = vOrigen
        Case 7: f = vDelta
        Case 8: f = vLb
    End Select
    ThisWorkbook.Worksheets(H_VIG).Cells(f, 3).Value = v
End Sub

'========================================================================== APOYO
' Un número de la hoja; vacío si no es número (un error, un texto como «-»).
Private Function Numero(ByVal v As Variant) As Variant
    Numero = Empty
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If VarType(v) = vbDouble Or VarType(v) = vbLong Or VarType(v) = vbInteger Or VarType(v) = vbSingle Then Numero = CDbl(v)
End Function

Private Function Texto(ByVal v As Variant) As String
    If Not IsError(v) Then Texto = Trim(CStr(v))
End Function

' Como se pega un valor en un texto (la Identificación de EnviarFila), sin recortarlo.
Private Function Cadena(ByVal v As Variant) As String
    If Not IsError(v) Then Cadena = CStr(v)
End Function

' El renglón de REVISION DE VIGAS cuyo texto en B empieza con «etiqueta», buscado de B5 a B400 como
' PonerDato de la macro (el primero que empieza así); 0 si no hay.
Private Function Renglon(bs As Variant, ByVal etiqueta As String) As Long
    Dim f As Long
    For f = 5 To 400
        If Left(CStr(bs(f, 1)), Len(etiqueta)) = etiqueta Then Renglon = f: Exit Function
    Next f
End Function

' Que REVISION DE VIGAS sea la hoja que conoce este módulo: los renglones de los datos que escribe
' EnviarFila y los de los resultados que se leen, por su nombre. Vacío si sí; si no, qué falta (una
' hoja cambiada no da un resumen equivocado callado).
Private Function HojaRevisionConocida(wv As Object) As String
    Dim bs As Variant, nombres As Variant, i As Long, f As Long, cs As Variant
    bs = wv.Range("B1:B400").Value
    nombres = Array("Identificación", "Momento último de diseño", "Cortante último de diseño", "Longitud de la viga", "Perfil (hoja IMCA5)", _
                    "Origen de la deflexión total", "Deflexión total de ETABS", "Longitud sin soporte lateral", "Factor Cb", "Peralte de la viga, d", _
                    "Tipo de la sección", "Comportamiento", "Congruencia de datos", "Revisión: Flexión", "Revisión: Cortante", "Revisión: Deflexión total", _
                    "Área, A", "Esfuerzo de fluencia, Fy")
    For i = 0 To UBound(nombres)
        f = Renglon(bs, CStr(nombres(i)))
        If f = 0 Then HojaRevisionConocida = "no tiene el renglón «" & nombres(i) & "…» en la columna B": Exit Function
        Select Case i
            Case 0: vId = f
            Case 1: vMu = f
            Case 2: vVu = f
            Case 3: vL = f
            Case 4: vPerfil = f
            Case 5: vOrigen = f
            Case 6: vDelta = f
            Case 7: vLb = f
            Case 8: vCb = f
            Case 9: vD = f
            Case 10: vTipo = f
            Case 11: vZona = f
            Case 12: vCongruencia = f
            Case 13: vFlexion = f
            Case 14: vCortante = f
            Case 15: vDeflexion = f
            Case 16: vArea = f
            Case 17: vFy = f
        End Select
    Next i
    cs = Array(vD, vTipo, vZona, vFlexion, vCortante, vDeflexion, vArea, vFy)
    For i = 0 To UBound(cs)
        If Not wv.Cells(cs(i), 3).HasFormula Then HojaRevisionConocida = "C" & cs(i) & " no tiene fórmula": Exit Function
    Next i
End Function

' Que la hoja ETABS sea la que conoce este módulo: los encabezados de la tabla (renglón 9) y los nombres
' de las celdas de las combinaciones y los casos. Vacío si sí; si no, qué celda no dice lo que debería.
Private Function HojaEtabsConocida(we As Object) As String
    Dim lugares As Variant, textos As Variant, i As Long, t As String
    lugares = Array("B9", "C9", "D9", "E9", "F9", "G9", "H9", "I9", "L9", "M9", "N9", "O9", "P9", "Q9", "R9", "U9", "V9", "W9", "X9", _
                    "B3", "B4", "B5", "P3", "P4", "P5", "P6")
    textos = Array("Etiqueta", "Piso", "Nombre único", "Sección ETABS", "Perfil IMCA5", "L (cm)", "Pu (kg)", "Vu (kg)", "|Mu| máx (kg-cm)", "Combinación de Mu", _
                   "Combinación de Vu", "Δ relativa (cm)", "U3 nudo I (cm)", "U3 nudo J (cm)", "Δ absoluta (cm)", "Combinación de Mu+", "wCM equiv. sin pp (kg/m)", _
                   "wCM,d equiv. (kg/m)", "wCV equiv. (kg/m)", "Combinación de servicio para la deflexión:", "Grupo de la estructura:", _
                   "Combinaciones de diseño (separadas por coma):", "Casos de carga muerta (coma):", "¿Esos casos incluyen el peso propio?", _
                   "Casos de CM colocada después de muros:", "Casos de carga viva media (coma):")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(we.Range(lugares(i)).Value))
        If t <> textos(i) Then HojaEtabsConocida = "en " & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
End Function
