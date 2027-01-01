Attribute VB_Name = "CadLinkLosas"
'==========================================================================================
' CadLinkLosas  -  las losas del modelo de ETABS o de SAP2000, con sus cargas y sus apoyos, para diseñar
'                  de una vez todos los tableros (losa maciza en dos direcciones y losa nervada)
'
' Escrito desde cero para CadLink (ronda 27). Como CadLinkDesplazamientos, no está en el libro ni se escribe en él:
' CadLink lo agrega EN MEMORIA a «LOSA EN DOS DIRECCIONES - NTC 2023» y a «LOSA NERVADA 2D SIN CAPITEL - NTC 2023» (dos
' .xlsx sin macros, que se reconocen por sus hojas y sus nombres) y lo corre con su intérprete. Sus botones están en la
' vista de la hoja (Salida/LosasHtml), no en la hoja. El archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerLosasDeEtabs  («Leer de ETABS»)
'   LeerLosasDeSap2000  («Leer de SAP2000»)
'       Con el modelo abierto (no hace falta el análisis), en kgf-m mientras lee:
'         - los pisos: Story.GetStories_2 (o GetStories);
'         - los nudos: PointObj.GetNameList y GetCoordCartesian;
'         - las áreas: AreaObj.GetNameList, GetPoints, GetProperty y GetLabelFromName (etiqueta y piso, en ETABS);
'         - de cada propiedad de área, una vez: PropArea.GetSlab (tipo de losa y espesor) y, si es nervada o reticular,
'           GetSlabRibbed o GetSlabWaffle; GetWall si es muro; en SAP2000 GetShell_1; el f'c de su material con
'           PropMaterial.GetOConcrete_1;
'         - las trabes (barras horizontales): FrameObj.GetNameList y GetPoints, para partir las áreas grandes en tableros;
'         - los patrones de carga: LoadPatterns.GetNameList, GetLoadType y GetSelfWTMultiplier;
'         - de cada losa: AreaObj.GetLoadUniform (las cargas uniformes por patrón) y, en ETABS, AreaObj.GetLoadUniformLoadSet
'           (su Shell Uniform Load Set);
'         - en ETABS, la tabla «Shell Uniform Load Sets» (conjunto, patrón y valor) y, si GetLoadUniformLoadSet no contesta,
'           la tabla «Area Load Assignments - Uniform Load Sets» (DatabaseTables.GetTableForDisplayArray).
'       Al terminar, pase lo que pase, el programa vuelve a sus unidades. Lo leído va a la parte de CadLink de la copia del
'       libro (LosasVba), nunca a una celda; lo que es CM o CV y los bordes los decide CadLink en la vista.
'
'   Cualquier falla de la API (un COM que no contesta, «COM target does not implement IDispatch») se atrapa y se dice en el
'   cuadro; el libro se queda como estaba. Lo que un programa no tiene (los Load Sets en SAP2000) se salta.
'==========================================================================================
Option Explicit

Private Const TITULO_MSG As String = "CadLink - Losas de ETABS / SAP2000"
Private Const PROGID_ETABS As String = "CSI.ETABS.API.ETABSObject"
Private Const PROGID_SAP As String = "CSI.SAP2000.API.SapObject"
Private Const KGF_M As Long = 8                                  ' eUnits.kgf_m_C

'========================================================================== LOS BOTONES
Public Sub LeerLosasDeEtabs()
    Leer False
End Sub

Public Sub LeerLosasDeSap2000()
    Leer True
End Sub

'========================================================================== LEER
Private Sub Leer(ByVal deSap As Boolean)
    Dim prog As String, sm As Object, l As Object, prev As Long, lectura As Long, cambie As Boolean
    Dim msg As String, icono As Long, ret As Long, i As Long, k As Long
    Dim ver As String, nivel As String, archivo As String, nomProg As String
    Dim lista As Variant, nombre As String

    If deSap Then prog = "SAP2000" Else prog = "ETABS"
    Set l = CreateObject("CadLink.Losas")

    If Len(l.Hoja) = 0 Then
        MsgBox "Este libro no es el de la losa en dos direcciones ni el de la losa nervada.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    Set sm = ElModelo(deSap)
    If sm Is Nothing Then
        MsgBox "No se encontró " & prog & " abierto." & vbCrLf & vbCrLf & _
               "Abre el modelo en " & prog & " y vuelve a pulsar el botón.", vbExclamation, TITULO_MSG
        Exit Sub
    End If

    On Error GoTo Falla
    Application.StatusBar = "Conectado con " & prog & ": leyendo las losas..."

    On Error Resume Next
    ver = "": nivel = "": archivo = "": nomProg = ""
    ret = sm.GetProgramInfo(nomProg, ver, nivel)
    If Err.Number <> 0 Then Err.Clear: ver = ""
    archivo = sm.GetModelFilename(True)
    If Err.Number <> 0 Then Err.Clear: archivo = ""
    On Error GoTo Falla

    ' Todo en kgf-m (y al final, las unidades de antes).
    prev = sm.GetPresentUnits
    cambie = True
    ret = sm.SetPresentUnits(KGF_M)
    lectura = sm.GetPresentUnits
    l.Empezar prog, ver, archivo, lectura

    LeerPisos sm, l
    LeerGeometria sm, l, deSap, prog

    If l.Areas = 0 Then
        msg = "El modelo de " & prog & " no tiene áreas. No se guardó nada."
        icono = vbExclamation
        GoTo Restaurar
    End If

    Application.StatusBar = prog & ": leyendo las propiedades de las áreas..."
    LeerPropiedades sm, l, deSap

    If l.Losas = 0 Then
        msg = "En el modelo de " & prog & " no hay losas (áreas horizontales que no son muros). No se guardó nada."
        icono = vbExclamation
        GoTo Restaurar
    End If

    Application.StatusBar = prog & ": leyendo las trabes..."
    LeerTrabes sm, l

    Application.StatusBar = prog & ": leyendo las cargas..."
    LeerCargas sm, l, deSap

    msg = l.Guardar()
    If Len(msg) = 0 Then
        msg = "No se encontraron losas para guardar."
        icono = vbExclamation
    Else
        msg = "Se leyó de " & prog & ": " & msg & vbCrLf & vbCrLf & "Escoge en la vista los tableros que quieres diseñar y revisa qué es CM y qué es CV."
        icono = vbInformation
    End If

Restaurar:
    On Error Resume Next
    If cambie Then ret = sm.SetPresentUnits(prev)
    Err.Clear
    On Error GoTo 0
    Application.StatusBar = False
    Set sm = Nothing
    MsgBox msg, icono, TITULO_MSG
    Exit Sub

Falla:
    msg = "No se pudieron leer las losas de " & prog & ": " & Err.Description & vbCrLf & vbCrLf & _
          "El libro se quedó como estaba. Revisa que " & prog & " esté abierto y sin cuadros de diálogo abiertos."
    icono = vbCritical
    Resume Restaurar
End Sub

'========================================================================== LAS PARTES

Private Sub LeerPisos(sm As Object, l As Object)
    Dim ret As Long, i As Long, n As Long, base As Double, nombres() As String, elev() As Double, alt() As Double
    Dim maestro() As Boolean, similar() As String, empalme() As Boolean, hEmpalme() As Double, color() As Long

    On Error Resume Next
    n = 0: ret = -1
    ret = sm.Story.GetStories_2(base, n, nombres, elev, alt, maestro, similar, empalme, hEmpalme, color)
    If Err.Number <> 0 Or ret <> 0 Then
        Err.Clear
        n = 0: ret = -1
        ret = sm.Story.GetStories(n, nombres, elev, alt, maestro, similar, empalme, hEmpalme)
        If Err.Number <> 0 Or ret <> 0 Then n = 0
    End If
    Err.Clear
    For i = 0 To n - 1
        l.Piso nombres(LBound(nombres) + i), elev(LBound(elev) + i)
    Next i
    Err.Clear
    On Error GoTo 0
End Sub

Private Sub LeerGeometria(sm As Object, l As Object, ByVal deSap As Boolean, ByVal prog As String)
    Dim ret As Long, i As Long, nn As Long, nomPuntos() As String, x As Double, y As Double, z As Double
    Dim na As Long, nomAreas() As String, npa As Long, ptsA() As String, prop As String, etiqueta As String, piso As String

    On Error Resume Next
    nn = 0
    ret = sm.PointObj.GetNameList(nn, nomPuntos)
    If Err.Number <> 0 Then Err.Clear: nn = 0
    For i = 0 To nn - 1
        x = 0: y = 0: z = 0
        ret = -1
        ret = sm.PointObj.GetCoordCartesian(nomPuntos(LBound(nomPuntos) + i), x, y, z)
        If Err.Number = 0 And ret = 0 Then l.Nudo nomPuntos(LBound(nomPuntos) + i), x, y, z
        Err.Clear
    Next i

    na = 0
    ret = sm.AreaObj.GetNameList(na, nomAreas)
    If Err.Number <> 0 Then Err.Clear: na = 0
    For i = 0 To na - 1
        npa = 0: prop = "": etiqueta = "": piso = ""
        ret = -1
        ret = sm.AreaObj.GetPoints(nomAreas(LBound(nomAreas) + i), npa, ptsA)
        If Err.Number = 0 And ret = 0 And npa >= 3 Then
            ret = sm.AreaObj.GetProperty(nomAreas(LBound(nomAreas) + i), prop)
            If Err.Number <> 0 Then Err.Clear: prop = ""
            If Not deSap Then
                ret = sm.AreaObj.GetLabelFromName(nomAreas(LBound(nomAreas) + i), etiqueta, piso)
                If Err.Number <> 0 Or ret <> 0 Then Err.Clear: etiqueta = "": piso = ""
            End If
            l.Area nomAreas(LBound(nomAreas) + i), npa, ptsA, prop, etiqueta, piso
        End If
        Err.Clear
        If i Mod 500 = 499 Then Application.StatusBar = prog & ": área " & (i + 1) & " de " & na & "..."
    Next i
    On Error GoTo 0
End Sub

Private Sub LeerPropiedades(sm As Object, l As Object, ByVal deSap As Boolean)
    Dim lista As Variant, k As Long, prop As String, ret As Long
    Dim tipoLosa As Long, tipoCapa As Long, tipoMuro As Long, mat As String, esp As Double, color As Long, notas As String, guid As String
    Dim drill As Boolean, angMat As Double, flexion As Double
    Dim peralte As Double, firme As Double, arriba As Double, abajo As Double, sep1 As Double, sep2 As Double, paralelas As Long
    Dim fc As Double, ligero As Boolean, fcs As Double, ss As Long, ssh As Long, eFc As Double, eU As Double, pend As Double, fric As Double, dil As Double

    lista = l.PorLeer("propiedades")
    On Error Resume Next
    For k = LBound(lista) To UBound(lista)
        prop = CStr(lista(k))
        If deSap Then
            esp = 0: mat = "": ret = -1
            ret = sm.PropArea.GetShell_1(prop, tipoCapa, drill, mat, angMat, esp, flexion, color, notas, guid)
            If Err.Number = 0 And ret = 0 Then l.Shell prop, esp, mat
            Err.Clear
        Else
            esp = 0: mat = "": tipoLosa = 0: ret = -1
            ret = sm.PropArea.GetSlab(prop, tipoLosa, tipoCapa, mat, esp, color, notas, guid)
            If Err.Number = 0 And ret = 0 Then
                l.Losa prop, tipoLosa, esp, mat
                If tipoLosa = 3 Then
                    ret = -1
                    ret = sm.PropArea.GetSlabRibbed(prop, peralte, firme, arriba, abajo, sep1, paralelas)
                    If Err.Number = 0 And ret = 0 Then l.Nervadura prop, peralte, firme, arriba, abajo, sep1, sep1
                    Err.Clear
                ElseIf tipoLosa = 4 Then
                    ret = -1
                    ret = sm.PropArea.GetSlabWaffle(prop, peralte, firme, arriba, abajo, sep1, sep2)
                    If Err.Number = 0 And ret = 0 Then l.Nervadura prop, peralte, firme, arriba, abajo, sep1, sep2
                    Err.Clear
                End If
            Else
                Err.Clear
                esp = 0: ret = -1
                ret = sm.PropArea.GetWall(prop, tipoMuro, tipoCapa, mat, esp, color, notas, guid)
                If Err.Number = 0 And ret = 0 Then l.Muro prop, esp
            End If
            Err.Clear
        End If
    Next k

    ' El f'c de los materiales de las losas.
    lista = l.PorLeer("materiales")
    For k = LBound(lista) To UBound(lista)
        fc = 0: ret = -1
        ret = sm.PropMaterial.GetOConcrete_1(CStr(lista(k)), fc, ligero, fcs, ss, ssh, eFc, eU, pend, fric, dil)
        If Err.Number <> 0 Or ret <> 0 Then
            Err.Clear
            ret = -1
            ret = sm.PropMaterial.GetOConcrete(CStr(lista(k)), fc, ligero, fcs, ss, ssh, eFc, eU, fric, dil)
        End If
        If Err.Number = 0 And ret = 0 And fc > 0 Then l.Concreto CStr(lista(k)), fc
        Err.Clear
    Next k
    On Error GoTo 0
End Sub

Private Sub LeerTrabes(sm As Object, l As Object)
    Dim ret As Long, i As Long, nb As Long, nomBarras() As String, p1 As String, p2 As String

    On Error Resume Next
    nb = 0
    ret = sm.FrameObj.GetNameList(nb, nomBarras)
    If Err.Number <> 0 Then Err.Clear: nb = 0
    For i = 0 To nb - 1
        p1 = "": p2 = "": ret = -1
        ret = sm.FrameObj.GetPoints(nomBarras(LBound(nomBarras) + i), p1, p2)
        If Err.Number = 0 And ret = 0 Then l.Barra p1, p2
        Err.Clear
    Next i
    On Error GoTo 0
End Sub

Private Sub LeerCargas(sm As Object, l As Object, ByVal deSap As Boolean)
    Dim ret As Long, i As Long, k As Long, np As Long, pats() As String, tipo As Long, mult As Double
    Dim lista As Variant, n As Long, areaN() As String, pat() As String, csys() As String, dirs() As Long, vals() As Double
    Dim sets() As String, sinConjuntos As Boolean
    Dim campos() As String, ver As Long, incluidos() As String, nr As Long, datos() As String

    On Error Resume Next
    ' Los patrones y su tipo (muerta, sobremuerta, viva...).
    np = 0
    ret = sm.LoadPatterns.GetNameList(np, pats)
    If Err.Number <> 0 Then Err.Clear: np = 0
    For i = 0 To np - 1
        tipo = 0: mult = 0
        ret = sm.LoadPatterns.GetLoadType(pats(LBound(pats) + i), tipo)
        If Err.Number <> 0 Then Err.Clear: tipo = 0
        ret = sm.LoadPatterns.GetSelfWTMultiplier(pats(LBound(pats) + i), mult)
        If Err.Number <> 0 Then Err.Clear: mult = 0
        l.Patron pats(LBound(pats) + i), tipo, mult
    Next i

    ' Las cargas uniformes de cada losa y, en ETABS, su conjunto de cargas.
    lista = l.PorLeer("losas")
    sinConjuntos = deSap
    For k = LBound(lista) To UBound(lista)
        n = 0: ret = -1
        ret = sm.AreaObj.GetLoadUniform(CStr(lista(k)), n, areaN, pat, csys, dirs, vals)
        If Err.Number = 0 And ret = 0 And n > 0 Then l.Cargas n, areaN, pat, dirs, vals
        Err.Clear
        If Not sinConjuntos Then
            n = 0: ret = -1
            ret = sm.AreaObj.GetLoadUniformLoadSet(CStr(lista(k)), n, areaN, sets)
            If Err.Number <> 0 Then
                Err.Clear
                sinConjuntos = True
            ElseIf ret = 0 And n > 0 Then
                l.Asignados n, areaN, sets
            End If
        End If
        Err.Clear
    Next k

    If Not deSap Then
        ' Los Shell Uniform Load Sets: conjunto → patrón → valor.
        nr = 0: ret = -1
        ret = sm.DatabaseTables.GetTableForDisplayArray("Shell Uniform Load Sets", campos, "", ver, incluidos, nr, datos)
        If Err.Number = 0 And ret = 0 And nr > 0 Then l.Tabla "conjuntos", incluidos, nr, datos
        Err.Clear
        ' Sin GetLoadUniformLoadSet: las asignaciones por su tabla.
        If sinConjuntos Then
            nr = 0: ret = -1
            ret = sm.DatabaseTables.GetTableForDisplayArray("Area Load Assignments - Uniform Load Sets", campos, "", ver, incluidos, nr, datos)
            If Err.Number = 0 And ret = 0 And nr > 0 Then l.Tabla "asignaciones", incluidos, nr, datos
            Err.Clear
        End If
    End If
    On Error GoTo 0
End Sub

'========================================================================== APOYO

' El SapModel del programa abierto, o Nothing: GetObject y, si no responde, el Helper de su API (en CadLink los dos
' recorren la secuencia de conexión completa, con el modo ETABS 21 / ETABS 22+ de la App).
Private Function ElModelo(ByVal deSap As Boolean) As Object
    Dim app As Object, sm As Object, progid As String, helper As String

    If deSap Then
        progid = PROGID_SAP: helper = "SAP2000v1.Helper"
    Else
        progid = PROGID_ETABS: helper = "ETABSv1.Helper"
    End If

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
    Set ElModelo = sm
End Function
