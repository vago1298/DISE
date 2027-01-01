Attribute VB_Name = "CadLinkSecciones"
'==========================================================================================
' CadLinkSecciones  -  las secciones de las barras y los espesores de las áreas, para la vista «Extruido»
'
' Escrito desde cero para CadLink (ronda 23). Como los demás módulos de CadLink, no está en el libro ni se
' escribe en él: CadLink lo agrega EN MEMORIA al libro de modos (con CadLinkModos) y al de sismo (con
' CadLinkDesplazamientos), y lo corre con su intérprete. El archivo va en UTF-8: nunca pasa por el editor
' de VBA.
'
'   LeerSeccionesDelModelo(sm, programa, versión, unidades)
'       Con el modelo abierto en ETABS o en SAP2000 (sm, ya en las unidades de lectura), lee de cada barra
'       sus dos nudos, su sección y el ángulo de sus ejes locales, y de cada área sus nudos y su propiedad;
'       luego, una vez por sección, su peralte y su ancho, y una vez por propiedad de área, su espesor. Lo
'       junta CreateObject("CadLink.Secciones") y lo guarda en la parte de CadLink de la copia (nunca en
'       una hoja). Devuelve el resumen («547 de 547 barras con su sección…») o "" si no se leyó nada.
'       Cualquier falla de la API se salta: lo que no se pudo leer se dibuja con las medidas por tipo.
'
'   Llamadas: PointObj.GetNameList y GetCoordCartesian; FrameObj.GetNameList, GetPoints, GetSection y
'   GetLocalAxes; AreaObj.GetNameList, GetPoints y GetProperty; PropFrame.GetTypeOAPI, GetRectangle,
'   GetCircle, GetISection (o GetI, el nombre viejo), GetTube, GetPipe y, de cualquier otra forma,
'   GetSectProps (un rectángulo con su área y su inercia); PropArea.GetWall y GetSlab (ETABS) o GetShell_1
'   (SAP2000). Las mismas en los dos programas, salvo las de las áreas.
'==========================================================================================
Option Explicit

Private Const RECTANGULAR As Long = 1
Private Const CIRCULAR As Long = 2
Private Const FORMA_I As Long = 3
Private Const EQUIVALENTE As Long = 4

Public Function LeerSeccionesDelModelo(sm As Object, ByVal prog As String, ByVal ver As String, ByVal lectura As Long) As String
    Dim s As Object, ret As Long, i As Long, k As Long
    Dim nn As Long, nomPuntos() As String, x As Double, y As Double, z As Double
    Dim nb As Long, nomBarras() As String, p1 As String, p2 As String, sec As String, sAuto As String, ang As Double, avanzado As Boolean
    Dim na As Long, nomAreas() As String, npa As Long, ptsA() As String, prop As String
    Dim lista As Variant, forma As Long, t3 As Double, t2 As Double, espesor As Double

    LeerSeccionesDelModelo = ""
    On Error Resume Next
    Set s = CreateObject("CadLink.Secciones")
    If Err.Number <> 0 Or s Is Nothing Then Err.Clear: Exit Function
    s.Empezar prog, ver, lectura

    ' Los nudos.
    nn = 0
    ret = sm.PointObj.GetNameList(nn, nomPuntos)
    If Err.Number <> 0 Then Err.Clear: nn = 0
    For i = 0 To nn - 1
        x = 0: y = 0: z = 0
        ret = -1
        ret = sm.PointObj.GetCoordCartesian(nomPuntos(LBound(nomPuntos) + i), x, y, z)
        If Err.Number = 0 And ret = 0 Then s.Nudo nomPuntos(LBound(nomPuntos) + i), x, y, z
        Err.Clear
    Next i

    ' Las barras: sus nudos, su sección y el ángulo de sus ejes locales.
    Application.StatusBar = prog & ": leyendo las secciones de las barras..."
    nb = 0
    ret = sm.FrameObj.GetNameList(nb, nomBarras)
    If Err.Number <> 0 Then Err.Clear: nb = 0
    For i = 0 To nb - 1
        p1 = "": p2 = "": sec = "": sAuto = "": ang = 0
        ret = -1
        ret = sm.FrameObj.GetPoints(nomBarras(LBound(nomBarras) + i), p1, p2)
        If Err.Number = 0 And ret = 0 Then
            ret = sm.FrameObj.GetSection(nomBarras(LBound(nomBarras) + i), sec, sAuto)
            If Err.Number <> 0 Then Err.Clear: sec = ""
            ret = sm.FrameObj.GetLocalAxes(nomBarras(LBound(nomBarras) + i), ang, avanzado)
            If Err.Number <> 0 Or ret <> 0 Then Err.Clear: ang = 0
            s.Barra p1, p2, sec, ang
        End If
        Err.Clear
    Next i

    ' Las áreas: sus nudos y su propiedad.
    na = 0
    ret = sm.AreaObj.GetNameList(na, nomAreas)
    If Err.Number <> 0 Then Err.Clear: na = 0
    For i = 0 To na - 1
        npa = 0: prop = ""
        ret = -1
        ret = sm.AreaObj.GetPoints(nomAreas(LBound(nomAreas) + i), npa, ptsA)
        If Err.Number = 0 And ret = 0 And npa >= 3 Then
            ret = sm.AreaObj.GetProperty(nomAreas(LBound(nomAreas) + i), prop)
            If Err.Number <> 0 Then Err.Clear: prop = ""
            s.Area npa, ptsA, prop
        End If
        Err.Clear
    Next i

    ' Cada sección una vez.
    lista = s.PorLeer("barras")
    For k = LBound(lista) To UBound(lista)
        sec = CStr(lista(k))
        If MedidasDeSeccion(sm, sec, t3, t2, forma) Then s.Seccion sec, t3, t2, forma
    Next k
    Err.Clear

    ' Cada propiedad de área una vez.
    lista = s.PorLeer("areas")
    For k = LBound(lista) To UBound(lista)
        prop = CStr(lista(k))
        espesor = EspesorDeArea(sm, prop)
        If espesor > 0 Then s.Espesor prop, espesor
    Next k
    Err.Clear

    LeerSeccionesDelModelo = s.Guardar()
    If Err.Number <> 0 Then Err.Clear: LeerSeccionesDelModelo = ""
    On Error GoTo 0
End Function

' El peralte (t3) y el ancho (t2) de una sección, y su forma; Falso si no se supo. Primero se pregunta la forma
' (GetTypeOAPI: 8 rectangular, 9 circular, 1 I, 6 cajón, 7 tubo), como CadLinkColumnas; de otra forma (o si no
' contesta), un rectángulo con el área y la inercia de la sección (GetSectProps).
Private Function MedidasDeSeccion(sm As Object, ByVal nombre As String, ByRef t3 As Double, ByRef t2 As Double, ByRef forma As Long) As Boolean
    Dim tipoS As Long, ret As Long, fn As String, mat As String, tf As Double, tw As Double, t2b As Double, tfb As Double
    Dim col As Long, notas As String, guid As String
    Dim a As Double, as2 As Double, as3 As Double, tors As Double, i22 As Double, i33 As Double, s22 As Double, s33 As Double
    Dim z22 As Double, z33 As Double, r22 As Double, r33 As Double

    MedidasDeSeccion = False
    t3 = 0: t2 = 0: forma = 0
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(nombre, tipoS)
    If Err.Number <> 0 Or ret <> 0 Then tipoS = 8
    Err.Clear
    ret = -1
    Select Case tipoS
        Case 8: ret = sm.PropFrame.GetRectangle(nombre, fn, mat, t3, t2, col, notas, guid): forma = RECTANGULAR
        Case 9: ret = sm.PropFrame.GetCircle(nombre, fn, mat, t3, col, notas, guid): t2 = t3: forma = CIRCULAR
        Case 1
            ret = sm.PropFrame.GetISection(nombre, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
            If Err.Number <> 0 Then Err.Clear: ret = -1: ret = sm.PropFrame.GetI(nombre, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
            forma = FORMA_I
        Case 6: ret = sm.PropFrame.GetTube(nombre, fn, mat, t3, t2, tf, tw, col, notas, guid): forma = RECTANGULAR
        Case 7: ret = sm.PropFrame.GetPipe(nombre, fn, mat, t3, tw, col, notas, guid): t2 = t3: forma = CIRCULAR
    End Select
    If Err.Number = 0 And ret = 0 And t3 > 0 Then
        MedidasDeSeccion = True
        Err.Clear
        Exit Function
    End If
    Err.Clear

    ' De otra forma: el rectángulo con la misma área y la misma inercia (d = raíz(12·I33/A), b = A/d).
    a = 0: i33 = 0
    ret = -1
    ret = sm.PropFrame.GetSectProps(nombre, a, as2, as3, tors, i22, i33, s22, s33, z22, z33, r22, r33)
    If Err.Number = 0 And ret = 0 And a > 0 And i33 > 0 Then
        t3 = Sqr(12 * i33 / a)
        t2 = a / t3
        forma = EQUIVALENTE
        MedidasDeSeccion = True
    End If
    Err.Clear
End Function

' El espesor de una propiedad de área: GetWall o GetSlab (ETABS) o GetShell_1 (SAP2000); 0 si no se supo.
Private Function EspesorDeArea(sm As Object, ByVal prop As String) As Double
    Dim ret As Long, tipoMuro As Long, tipoCapa As Long, tipoLosa As Long, mat As String, esp As Double, color As Long, notas As String, guid As String
    Dim drill As Boolean, angMat As Double, flexion As Double

    EspesorDeArea = 0
    On Error Resume Next
    esp = 0: ret = -1
    ret = sm.PropArea.GetWall(prop, tipoMuro, tipoCapa, mat, esp, color, notas, guid)
    If Err.Number = 0 And ret = 0 And esp > 0 Then EspesorDeArea = esp: Err.Clear: Exit Function
    Err.Clear
    esp = 0: ret = -1
    ret = sm.PropArea.GetSlab(prop, tipoLosa, tipoCapa, mat, esp, color, notas, guid)
    If Err.Number = 0 And ret = 0 And esp > 0 Then EspesorDeArea = esp: Err.Clear: Exit Function
    Err.Clear
    esp = 0: ret = -1
    ret = sm.PropArea.GetShell_1(prop, tipoCapa, drill, mat, angMat, esp, flexion, color, notas, guid)
    If Err.Number = 0 And ret = 0 And esp > 0 Then EspesorDeArea = esp
    Err.Clear
End Function
