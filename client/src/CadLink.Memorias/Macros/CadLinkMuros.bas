Attribute VB_Name = "CadLinkMuros"
'==========================================================================================
' CadLinkMuros  -  todos los muros de concreto armado del modelo de ETABS, de un jalón
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA, con CadLinkEtabs (lo que comparten los libros que leen de ETABS), a «MUROS DE
' CONCRETO ARMADO - NTC 2023», un .xlsx sin macros que se reconoce por sus hojas MURO, COMBINACIONES,
' ETABS y _FUERZAS y por los nombres definidos que se usan aquí (no por el nombre del archivo), y lo
' corre con su intérprete. El libro guardado y el que sale con «Exportar a Excel» siguen sin macros;
' en Excel la hoja ETABS se ve con lo leído y lo calculado, sin estos botones. El archivo va en UTF-8:
' nunca pasa por el editor de VBA.
'
'   LeerTodosLosMurosDeConcreto (hoja ETABS)
'       Un renglón por pier y por piso del modelo abierto cuyas áreas tienen una sección de muro con
'       «MURO DE CONCRETO» en sus notas (Define > Section Properties > Wall Sections > la sección >
'       Notes), sin distinguir mayúsculas, acentos ni espacios de más, o cuyas notas son solo
'       «CONCRETO»: es la nota con que Rev. Muros.Mampo separa los muros de concreto de los de
'       mampostería (sus hojas MC y la columna «Sistema»: un muro con otra nota lo toma como
'       confinado), así que un modelo hecho para ese libro sirve igual. Lw y t del pier abajo
'       (PierLabel.GetSectionProperties), la altura H del pier en ese piso, la altura Hm del muro (del
'       pie del pier en su piso más bajo a su punta en el más alto), el f'c de su material, su sección y
'       su material, los mayores Pu, Vu y Mu y la Nu de la junta (la menor compresión abajo, sin
'       tensión). Sus fuerzas, cada renglón de PierForce de las combinaciones de la lista de la hoja
'       (P, V2, V3, T, M2 y M3 abajo y arriba), van a la hoja oculta _FUERZAS, y las combinaciones
'       que tienen sismo por su definición en ETABS, a «Combinaciones con sismo». Todo en kgf-cm; al
'       terminar ETABS se queda con sus unidades y con lo que tenía seleccionado para la salida. Del
'       piso más alto al más bajo y en cada piso por pier (M2 antes que M10).
'   CalcularTodosLosMuros (hoja ETABS)
'       Cada renglón pasa por MURO (Lw, t, H, Hm, f'c y Nu; un dato vacío se queda con el de MURO) y
'       COMBINACIONES: cada combinación abajo y arriba, con Pu = −P, Vu = V2, Mu en el plano = M3 y
'       fuera del plano = −M2 (la convención de CadLink.Diseno, DemandasDelDiagrama); una de varios
'       valores (una envolvente, un espectro: dos renglones en el mismo lugar) entra como dos, la de
'       mayor y la de menor compresión, con los mayores |V2|, |M3| y |M2| de ese lugar (como
'       EnsambleDeMuros). Si no caben en los 24 renglones de COMBINACIONES, abajo y arriba se calculan
'       por separado (cada uno es su propia sección) y se junta lo peor. Se calcula con el motor de
'       CadLink y el resumen se escribe en las columnas ocultas Y a AE de la hoja ETABS (las de Q a W lo
'       muestran): si cumple, la D/C de flexocompresión y Ve/VR con la combinación que gobierna cada
'       una, si pide elementos de borde y las revisiones de MURO que no cumplen. El armado, la
'       ductilidad y lo demás de MURO son los de la hoja para todos. Al final MURO y COMBINACIONES
'       quedan como estaban.
'
'   Las constantes de abajo son los renglones y columnas de las hojas ETABS y _FUERZAS que escribe
'   tools/hojas_ntc/muros_concreto.py (ETB_* y FZA_*); antes de escribir se revisan sus encabezados
'   (HojasConocidas), para no escribir en una hoja que cambió.
'==========================================================================================
Option Explicit

Private Const H_ETB As String = "ETABS"
Private Const H_FZA As String = "_FUERZAS"
Private Const H_MURO As String = "MURO"
Private Const ENC As Long = 14            ' encabezado de la tabla de muros (ETB_ENC)
Private Const FILA0 As Long = 15          ' primer muro (ETB_PRIMERA)
Private Const NDAT As Long = 14           ' columnas de datos de un muro: B..O
Private Const COL_RES As Long = 17        ' Q: el resumen que se ve (fórmulas que leen el oculto)
Private Const COL_CRUDO As Long = 25      ' Y: el resumen que escribe CALCULAR (columnas ocultas)
Private Const NRES As Long = 7            ' columnas del resumen: Q..W y Y..AE
Private Const NFORM As Long = 1000        ' muros con fórmula en Q:W en el libro (ETB_N)
Private Const FZA_ENC As Long = 4         ' encabezado de _FUERZAS
Private Const FZA0 As Long = 5            ' primer renglón de _FUERZAS
Private Const NFZA As Long = 11           ' columnas de _FUERZAS: B..L
Private Const NCOMB As Long = 24          ' renglones de COMBINACIONES
Private Const MARCA As String = "MURO DE CONCRETO"
Private Const MAX_NOMBRES As Long = 30    ' cuántos nombres caben en un cuadro antes de decir «y N más»

' Las columnas del resumen (desde 0, de Y a AE y de Q a W): el resultado, la D/C de flexocompresión y
' su combinación, Ve/VR y su combinación, los elementos de borde y lo que no cumple (o por qué no se
' calculó), al final porque es largo.
Private Const R_EST As Long = 0
Private Const R_DC As Long = 1
Private Const R_DCC As Long = 2
Private Const R_DV As Long = 3
Private Const R_DVC As Long = 4
Private Const R_BOR As Long = 5
Private Const R_LIS As Long = 6

' Los datos que un renglón le pone a MURO (en el orden de CadLinkEtabs.Guardar).
Private Const N_LW As Long = 1
Private Const N_T As Long = 2
Private Const N_H As Long = 3
Private Const N_HM As Long = 4
Private Const N_FC As Long = 5
Private Const N_NU As Long = 6

' Lo que se lee de ETABS, un elemento por pier y piso (LeerTodosLosMurosDeConcreto).
Private wPier() As String, wPiso() As String, wSecc() As String, wMat() As String, wMarc() As Long, wSin() As Long
Private wLw() As Double, wT() As Double, wZb() As Double, wZt() As Double, wHm() As Double, wFc() As Variant, wEstado() As String
Private wN As Long

'========================================================================== LEER DE ETABS
Public Sub LeerTodosLosMurosDeConcreto()
    Dim sm As Object, t0 As Double, faltan As String, cmb As Variant, prev As Long, ok As Boolean, msg As String, falta As String
    Dim ret As Long, i As Long, j As Long, k As Long, w As Long, clave As String
    Dim nP As Long, props() As String, secs As Object, wpt As Long, sht As Long, mat As String, esp As Double, color As Long, notas As String, guid As String, leida As Boolean
    Dim nA As Long, areas() As String, etqs() As String, pisos() As String, prop As String, pier As String, sp As String, et As String, ps As String
    Dim grupos As Object, sinPier As Object, sinMarca As Object, distintas As String, nDistintas As Long
    Dim piers As Object, ns As Long, sPisos() As String, ang() As Double, nAr() As Long, nLi() As Long, anchoAb() As Double, espAb() As Double, anchoAr() As Double, espAr() As Double
    Dim mp() As String, cxb() As Double, cyb() As Double, czb() As Double, cxt() As Double, cyt() As Double, czt() As Double, p As Variant
    Dim fcs As Object, fcv As Double, ligero As Boolean, fcsf As Double, sst As Long, ssh As Long, e1 As Double, e2 As Double, pend As Double, fr As Double, dil As Double
    Dim sinFc As Object, conSismo As String, sinSaber As String, s As Long
    Dim nR As Long, fPiso() As String, fPier() As String, fCaso() As String, fLugar() As String, fP() As Double, fV2() As Double, fV3() As Double, fT() As Double, fM2() As Double, fM3() As Double
    Dim cuantos() As Long, inicio() As Long, idx() As Long, ocupado() As Long, deCombo() As Long
    Dim noLeidos As String, sinRes As String, nSinRes As Long, conBarras As String, nConBarras As Long, cambia As String, nCambia As Long, sinMedidas As String, nSinMedidas As Long
    Dim pisoZ As Object, claves() As String, orden() As Long, nW As Long, datos() As Variant, fz() As Variant, nF As Long, porSeccion As Object
    Dim we As Object, wf As Object, ultima As Long, hm As Object, partes As Variant

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se leyó nada.", vbExclamation: Exit Sub

    Set sm = CadLinkEtabs.SapModel()
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en ETABS.", vbExclamation: Exit Sub
    cmb = CadLinkEtabs.DeLaLista(sm, CStr(Nombre("mc_etcomb").Value), faltan)
    If IsEmpty(cmb) Then MsgBox "Ninguna combinación de la lista («Combinaciones que se usan») existe en el modelo:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan), vbExclamation: Exit Sub

    ' Todo en kgf-cm; las unidades del modelo y su selección para la salida regresan pase lo que pase
    ' (Restaurar).
    prev = CadLinkEtabs.PonerKgfCm(sm)
    CadLinkEtabs.GuardarSalida sm
    On Error GoTo Falla

    ' 1. Las secciones de muro, cada una una vez: si sus notas dicen «MURO DE CONCRETO», su espesor y
    ' su material. Las de losa (GetWall no las da) no son de muro.
    Set secs = CreateObject("Scripting.Dictionary")
    ret = sm.PropArea.GetNameList(nP, props)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de secciones de área (PropArea.GetNameList)"
    For i = 0 To nP - 1
        mat = "": esp = 0: notas = ""
        On Error Resume Next
        ret = -1
        ret = sm.PropArea.GetWall(props(i), wpt, sht, mat, esp, color, notas, guid)
        leida = (Err.Number = 0 And ret = 0)
        Err.Clear
        On Error GoTo Falla
        If leida Then secs.Add props(i), Array(EsDeConcreto(notas), esp, mat)
    Next i

    ' 2. Los paños: su piso de un jalón (si ETABS no lo da así, uno por uno), y de los de muro su
    ' pier. Un paño de muro marcado sin pier se cuenta (no se puede leer); uno de un spandrel se ignora.
    On Error Resume Next
    ret = -1
    ret = sm.AreaObj.GetLabelNameList(nA, areas, etqs, pisos)
    leida = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo Falla
    If Not leida Then
        ret = sm.AreaObj.GetNameList(nA, areas)
        If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de paños (AreaObj.GetNameList)"
        If nA > 0 Then ReDim pisos(0 To nA - 1)
        For i = 0 To nA - 1
            et = "": ps = ""
            ret = sm.AreaObj.GetLabelFromName(areas(i), et, ps)
            pisos(i) = ps
        Next i
    End If

    Set grupos = CreateObject("Scripting.Dictionary")
    Set sinPier = CreateObject("Scripting.Dictionary")
    wN = 0
    For i = 0 To nA - 1
        prop = ""
        ret = sm.AreaObj.GetProperty(areas(i), prop)
        If secs.Exists(prop) Then
            pier = ""
            ret = sm.AreaObj.GetPier(areas(i), pier)
            If Len(Trim(pier)) = 0 Or UCase(Trim(pier)) = "NONE" Then
                If secs(prop)(0) Then
                    sp = ""
                    On Error Resume Next
                    ret = sm.AreaObj.GetSpandrel(areas(i), sp)
                    Err.Clear
                    On Error GoTo Falla
                    If Len(Trim(sp)) = 0 Or UCase(Trim(sp)) = "NONE" Then CadLinkEtabs.Contar sinPier, prop
                End If
            Else
                clave = pier & "|" & pisos(i)
                If Not grupos.Exists(clave) Then
                    wN = wN + 1
                    Crecer wN
                    grupos.Add clave, wN
                    wPier(wN) = pier: wPiso(wN) = pisos(i): wSecc(wN) = prop
                End If
                w = grupos(clave)
                If InStr("|" & wSecc(w) & "|", "|" & prop & "|") = 0 Then wSecc(w) = wSecc(w) & "|" & prop
                If secs(prop)(0) Then wMarc(w) = wMarc(w) + 1 Else wSin(w) = wSin(w) + 1
            End If
        End If
    Next i

    ' 3. Cada pier y piso: sin la marca en ninguna de sus áreas no es de concreto (se cuenta); con
    ' áreas de secciones distintas (otro espesor u otro material, o unas con la marca y otras no) no
    ' es un muro rectangular de la hoja MURO (se dice cuál).
    Set sinMarca = CreateObject("Scripting.Dictionary")
    Set piers = CreateObject("Scripting.Dictionary")
    For w = 1 To wN
        If wMarc(w) = 0 Then
            wEstado(w) = "sin marca"
            CadLinkEtabs.Contar sinMarca, Replace(wSecc(w), "|", " y ")
        ElseIf wSin(w) > 0 Or Not MismaSeccion(secs, wSecc(w)) Then
            wEstado(w) = "distintas"
            nDistintas = nDistintas + 1
            If nDistintas <= MAX_NOMBRES Then distintas = distintas & IIf(nDistintas > 1, ", ", "") & wPier(w) & " (" & wPiso(w) & "): " & Replace(wSecc(w), "|", " y ")
        Else
            wEstado(w) = "ok"
            partes = Split(wSecc(w), "|")
            wMat(w) = secs(partes(0))(2)
            If Not piers.Exists(wPier(w)) Then piers.Add wPier(w), 1
        End If
    Next w

    ' 4. Las medidas de cada pier en cada piso (PierLabel.GetSectionProperties): Lw y t abajo, la
    ' altura del pier en el piso y si tiene barras (frames) asignadas.
    For Each p In piers.Keys
        ns = 0
        On Error Resume Next
        ret = -1
        ret = sm.PierLabel.GetSectionProperties(CStr(p), ns, sPisos, ang, nAr, nLi, anchoAb, espAb, anchoAr, espAr, mp, cxb, cyb, czb, cxt, cyt, czt)
        leida = (Err.Number = 0 And ret = 0)
        Err.Clear
        On Error GoTo Falla
        If Not leida Then
            nSinMedidas = nSinMedidas + 1
            If nSinMedidas <= MAX_NOMBRES Then sinMedidas = sinMedidas & IIf(nSinMedidas > 1, ", ", "") & CStr(p)
        End If
        For w = 1 To wN
            If wPier(w) = CStr(p) And wEstado(w) = "ok" Then
                wEstado(w) = "sin medidas"
                If leida Then
                    For s = 0 To ns - 1
                        If sPisos(s) = wPiso(w) Then
                            wLw(w) = anchoAb(s): wT(w) = espAb(s): wZb(w) = czb(s): wZt(w) = czt(s)
                            If Len(wMat(w)) = 0 Then wMat(w) = mp(s)
                            If nLi(s) > 0 Then
                                wEstado(w) = "con barras"
                                nConBarras = nConBarras + 1
                                If nConBarras <= MAX_NOMBRES Then conBarras = conBarras & IIf(nConBarras > 1, ", ", "") & wPier(w) & " (" & wPiso(w) & ")"
                            ElseIf Abs(anchoAb(s) - anchoAr(s)) > 0.5 Or Abs(espAb(s) - espAr(s)) > 0.5 Then
                                wEstado(w) = "cambia"
                                nCambia = nCambia + 1
                                If nCambia <= MAX_NOMBRES Then cambia = cambia & IIf(nCambia > 1, ", ", "") & wPier(w) & " (" & wPiso(w) & ")"
                            ElseIf anchoAb(s) > 0 And espAb(s) > 0 Then
                                wEstado(w) = "ok"
                            End If
                            Exit For
                        End If
                    Next s
                    If wEstado(w) = "sin medidas" Then
                        nSinMedidas = nSinMedidas + 1
                        If nSinMedidas <= MAX_NOMBRES Then sinMedidas = sinMedidas & IIf(nSinMedidas > 1, ", ", "") & wPier(w) & " (" & wPiso(w) & ")"
                    End If
                End If
            End If
        Next w
    Next p

    ' La altura Hm de cada muro: del pie del pier en su piso más bajo a su punta en el más alto, de los
    ' pisos en que es muro de concreto.
    Set hm = CreateObject("Scripting.Dictionary")
    For w = 1 To wN
        If wEstado(w) = "ok" Then
            If Not hm.Exists(wPier(w)) Then
                hm.Add wPier(w), Array(wZb(w), wZt(w))
            Else
                If wZb(w) < hm(wPier(w))(0) Then hm(wPier(w)) = Array(wZb(w), hm(wPier(w))(1))
                If wZt(w) > hm(wPier(w))(1) Then hm(wPier(w)) = Array(hm(wPier(w))(0), wZt(w))
            End If
        End If
    Next w
    For w = 1 To wN
        If wEstado(w) = "ok" Then wHm(w) = (hm(wPier(w))(1) - hm(wPier(w))(0)) / 100
    Next w

    ' 5. El f'c de cada material, una vez (GetOConcrete_1 y, en las versiones que no lo tienen,
    ' GetOConcrete); sin f'c se queda el de la hoja MURO, y se dice.
    Set fcs = CreateObject("Scripting.Dictionary")
    Set sinFc = CreateObject("Scripting.Dictionary")
    For w = 1 To wN
        If wEstado(w) = "ok" Then
            If Not fcs.Exists(wMat(w)) Then
                fcv = 0
                On Error Resume Next
                ret = -1
                ret = sm.PropMaterial.GetOConcrete_1(wMat(w), fcv, ligero, fcsf, sst, ssh, e1, e2, pend, fr, dil)
                If Err.Number <> 0 Or ret <> 0 Then
                    Err.Clear
                    fcv = 0
                    ret = -1
                    ret = sm.PropMaterial.GetOConcrete(wMat(w), fcv, ligero, fcsf, sst, ssh, e1, e2, fr, dil)
                End If
                If Err.Number <> 0 Or ret <> 0 Or fcv <= 0 Then fcv = 0
                Err.Clear
                On Error GoTo Falla
                If fcv > 0 Then fcs.Add wMat(w), Round(fcv, 1) Else fcs.Add wMat(w), Empty
            End If
            wFc(w) = fcs(wMat(w))
            If IsEmpty(wFc(w)) Then CadLinkEtabs.Contar sinFc, wMat(w)
        End If
    Next w

    ' 6. Cuáles combinaciones tienen sismo, por su definición en ETABS.
    For i = LBound(cmb) To UBound(cmb)
        s = CadLinkEtabs.TieneSismo(sm, CStr(cmb(i)))
        If s <> 0 Then conSismo = conSismo & IIf(Len(conSismo) > 0, ", ", "") & CStr(cmb(i))
        If s = -1 Then sinSaber = sinSaber & IIf(Len(sinSaber) > 0, ", ", "") & CStr(cmb(i))
    Next i

    ' 7. Las fuerzas de los piers en las combinaciones de la lista, de un jalón.
    k = CadLinkEtabs.SeleccionarSalida(sm, cmb)
    If k = 0 Then Err.Raise 1004, , "ETABS no aceptó las combinaciones de la lista para la salida (Results.Setup)"
    ret = sm.Results.PierForce(nR, fPiso, fPier, fCaso, fLugar, fP, fV2, fV3, fT, fM2, fM3)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio las fuerzas de los piers (Results.PierForce)"
    ok = True

Restaurar:
    On Error Resume Next
    CadLinkEtabs.DevolverSalida sm
    CadLinkEtabs.DevolverUnidades sm, prev
    Err.Clear
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de ETABS (" & msg & ")." & vbCrLf & "ETABS se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    ' Cada renglón de PierForce con su muro, agrupados: cuántos tiene cada muro, de qué combinación y
    ' dónde (abajo antes que arriba), en el orden de ETABS.
    ReDim cuantos(1 To IIf(wN > 0, wN, 1)): ReDim inicio(1 To IIf(wN > 0, wN, 1))
    If nR > 0 Then ReDim idx(0 To nR - 1): ReDim deCombo(0 To nR - 1)
    For i = 0 To nR - 1
        idx(i) = 0
        clave = fPier(i) & "|" & fPiso(i)
        If grupos.Exists(clave) Then
            w = grupos(clave)
            k = PosicionEn(cmb, fCaso(i))
            If wEstado(w) = "ok" And k >= 0 Then idx(i) = w: deCombo(i) = k: cuantos(w) = cuantos(w) + 1
        End If
    Next i

    ' Los muros que se escriben, ordenados: del piso más alto al más bajo (la elevación del piso es la
    ' de la punta más alta de sus piers) y en cada piso por pier.
    Set pisoZ = CreateObject("Scripting.Dictionary")
    For w = 1 To wN
        If wEstado(w) = "ok" Then
            If cuantos(w) = 0 Then
                wEstado(w) = "sin resultados"
                nSinRes = nSinRes + 1
                If nSinRes <= MAX_NOMBRES Then sinRes = sinRes & IIf(nSinRes > 1, ", ", "") & wPier(w) & " (" & wPiso(w) & ")"
            Else
                nW = nW + 1
                If Not pisoZ.Exists(wPiso(w)) Then
                    pisoZ.Add wPiso(w), wZt(w)
                ElseIf wZt(w) > pisoZ(wPiso(w)) Then
                    pisoZ(wPiso(w)) = wZt(w)
                End If
            End If
        End If
    Next w

    If nW = 0 Then
        msg = "No se leyó ningún muro: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If CadLinkEtabs.Total(sinMarca) = wN And sinPier.Count = 0 Then
            ' Ningún pier tiene un área marcada: se dice dónde se marca.
            msg = msg & "Ningún pier tiene áreas con una sección de muro que diga «" & MARCA & "» en sus notas. Márquelas en ETABS: " & _
                  "Define > Section Properties > Wall Sections > la sección > Modify/Show Property > Notes > «" & MARCA & "» " & _
                  "(o solo «CONCRETO», la nota que usa Rev. Muros.Mampo)."
            If sinMarca.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Piers con muros sin la marca (por pier y piso): " & CadLinkEtabs.PorClave(sinMarca) & "."
        Else
            msg = msg & Omitidos(sinMarca, sinPier, nDistintas, distintas, nConBarras, conBarras, nCambia, cambia, nSinMedidas, sinMedidas, nSinRes, sinRes)
        End If
        If Len(faltan) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan)
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    ReDim claves(1 To nW): ReDim orden(1 To nW)
    k = 0
    For w = 1 To wN
        If wEstado(w) = "ok" Then
            k = k + 1
            claves(k) = Format(1000000000# - pisoZ(wPiso(w)), "0000000000.000") & "|" & UCase(wPiso(w)) & "|" & CadLinkEtabs.ClaveNatural(wPier(w))
            orden(k) = w
        End If
    Next w
    CadLinkEtabs.Ordenar claves, orden, nW

    ' Los renglones de _FUERZAS de cada muro, en ese orden: por combinación (la de la lista), abajo y
    ' luego arriba, y en el orden de ETABS.
    k = 0
    For i = 1 To nW
        inicio(orden(i)) = k
        k = k + cuantos(orden(i))
    Next i
    nF = k
    ReDim ocupado(0 To nF - 1)
    ReDim cuantos(1 To wN)
    For i = 0 To nR - 1
        If idx(i) > 0 Then
            w = idx(i)
            ocupado(inicio(w) + cuantos(w)) = i
            cuantos(w) = cuantos(w) + 1
        End If
    Next i

    ReDim datos(1 To nW, 1 To NDAT)
    ReDim fz(1 To nF, 1 To NFZA)
    Set porSeccion = CreateObject("Scripting.Dictionary")
    For i = 1 To nW
        w = orden(i)
        EnOrden ocupado, inicio(w), cuantos(w), deCombo, fLugar
        LlenarMuro datos, i, w, fz, ocupado, inicio(w), cuantos(w), cmb, fCaso, fLugar, fP, fV2, fV3, fT, fM2, fM3
        CadLinkEtabs.Contar porSeccion, Replace(wSecc(w), "|", " y ")
    Next i

    ' Lo leído antes (y lo calculado) se borra; los encabezados y las fórmulas que lo muestran no.
    ultima = we.Cells(we.Rows.Count, 2).End(xlUp).Row
    If ultima < FILA0 + NFORM - 1 Then ultima = FILA0 + NFORM - 1
    we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).ClearContents
    we.Range(we.Cells(FILA0, COL_CRUDO), we.Cells(ultima, COL_CRUDO + NRES - 1)).ClearContents
    we.Range(we.Cells(FILA0, 2), we.Cells(FILA0 + nW - 1, 1 + NDAT)).Value = datos
    If nW > NFORM Then FormulasDelResumen we, FILA0 + NFORM, FILA0 + nW - 1
    ultima = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row
    If ultima >= FZA0 Then wf.Range(wf.Cells(FZA0, 2), wf.Cells(ultima, 1 + NFZA)).ClearContents
    wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value = fz
    Nombre("mc_etsis").Value = conSismo
    ' El área de impresión de la hoja ETABS, hasta el último muro (la del libro llega al primero): así la
    ' memoria y Excel imprimen solo los renglones que hay.
    we.Names.Add Name:="_xlnm.Print_Area", RefersTo:="='" & H_ETB & "'!$A$1:$W$" & (FILA0 + nW - 1)

    msg = nW & IIf(nW = 1, " muro de concreto leído", " muros de concreto leídos") & " de ETABS (" & Format(Timer - t0, "0.0") & " s), uno por pier y piso:" & vbCrLf & _
          CadLinkEtabs.PorClave(porSeccion) & vbCrLf & "Fuerzas: " & nF & " renglones de PierForce en la hoja oculta _FUERZAS."
    noLeidos = Omitidos(sinMarca, sinPier, nDistintas, distintas, nConBarras, conBarras, nCambia, cambia, nSinMedidas, sinMedidas, nSinRes, sinRes)
    If Len(noLeidos) > 0 Then msg = msg & vbCrLf & vbCrLf & noLeidos
    If Len(faltan) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan)
    msg = msg & vbCrLf & vbCrLf & "Con sismo, por su definición en ETABS: " & IIf(Len(conSismo) > 0, conSismo, "ninguna") & "."
    If Len(sinSaber) > 0 Then msg = msg & vbCrLf & "No se pudo saber si tienen sismo (se toman con sismo; corríjalo en «Combinaciones con sismo»): " & sinSaber & "."
    If sinFc.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Sin f'c en ETABS (se usa el de la hoja MURO): " & CadLinkEtabs.PorClave(sinFc) & "."
    msg = msg & vbCrLf & vbCrLf & "Pulse «CALCULAR TODOS LOS MUROS» para revisarlos con la hoja MURO."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Si las notas de una sección de muro dicen que es de concreto: «MURO DE CONCRETO» como palabras
' completas, o solo «CONCRETO» (la nota de Rev. Muros.Mampo). «BLOCK DE CONCRETO» no: es mampostería.
Private Function EsDeConcreto(ByVal notas As String) As Boolean
    EsDeConcreto = CadLinkEtabs.TieneMarca(notas, MARCA) Or CadLinkEtabs.Palabras(notas) = " CONCRETO "
End Function

' Los arreglos de lo leído, con lugar para n elementos.
Private Sub Crecer(ByVal n As Long)
    Dim m As Long
    If n = 1 Then
        ReDim wPier(1 To 64): ReDim wPiso(1 To 64): ReDim wSecc(1 To 64): ReDim wMat(1 To 64): ReDim wMarc(1 To 64): ReDim wSin(1 To 64)
        ReDim wLw(1 To 64): ReDim wT(1 To 64): ReDim wZb(1 To 64): ReDim wZt(1 To 64): ReDim wHm(1 To 64): ReDim wFc(1 To 64): ReDim wEstado(1 To 64)
        Exit Sub
    End If
    If n <= UBound(wPier) Then Exit Sub
    m = 2 * UBound(wPier)
    ReDim Preserve wPier(1 To m): ReDim Preserve wPiso(1 To m): ReDim Preserve wSecc(1 To m): ReDim Preserve wMat(1 To m)
    ReDim Preserve wMarc(1 To m): ReDim Preserve wSin(1 To m): ReDim Preserve wLw(1 To m): ReDim Preserve wT(1 To m)
    ReDim Preserve wZb(1 To m): ReDim Preserve wZt(1 To m): ReDim Preserve wHm(1 To m): ReDim Preserve wFc(1 To m): ReDim Preserve wEstado(1 To m)
End Sub

' Las secciones de un pier («MURO25|MURO25B»): todas de muro con la marca, del mismo espesor y del
' mismo material.
Private Function MismaSeccion(secs As Object, ByVal lista As String) As Boolean
    Dim ps As Variant, i As Long
    ps = Split(lista, "|")
    For i = 1 To UBound(ps)
        If Abs(secs(ps(i))(1) - secs(ps(0))(1)) > 0.05 Or UCase(secs(ps(i))(2)) <> UCase(secs(ps(0))(2)) Then MismaSeccion = False: Exit Function
    Next i
    MismaSeccion = True
End Function

' Dónde está una combinación en la lista (desde 0), o -1.
Private Function PosicionEn(lista As Variant, ByVal nombre As String) As Long
    Dim i As Long
    For i = LBound(lista) To UBound(lista)
        If CStr(lista(i)) = nombre Then PosicionEn = i - LBound(lista): Exit Function
    Next i
    PosicionEn = -1
End Function

' Los renglones de un muro (ocupado(desde .. desde + n − 1)), por combinación de la lista y abajo
' antes que arriba; dentro de cada una, en el orden de ETABS (inserción estable: son pocos).
Private Sub EnOrden(ocupado() As Long, ByVal desde As Long, ByVal n As Long, deCombo() As Long, fLugar() As String)
    Dim i As Long, j As Long, x As Long, kx As Long
    For i = desde + 1 To desde + n - 1
        x = ocupado(i)
        kx = 2 * deCombo(x) + Arriba(fLugar(x))
        j = i - 1
        Do While j >= desde
            If 2 * deCombo(ocupado(j)) + Arriba(fLugar(ocupado(j))) <= kx Then Exit Do
            ocupado(j + 1) = ocupado(j)
            j = j - 1
        Loop
        ocupado(j + 1) = x
    Next i
End Sub

' 1 si es la fuerza de arriba del pier («Top»), 0 si es la de abajo («Bottom»).
Private Function Arriba(ByVal lugar As String) As Long
    If UCase(Left(Trim(lugar), 1)) = "B" Then Arriba = 0 Else Arriba = 1
End Function

' El renglón de un muro en la hoja ETABS y sus renglones en _FUERZAS.
Private Sub LlenarMuro(datos() As Variant, ByVal i As Long, ByVal w As Long, fz() As Variant, ocupado() As Long, ByVal desde As Long, ByVal n As Long, cmb As Variant, _
                       fCaso() As String, fLugar() As String, fP() As Double, fV2() As Double, fV3() As Double, fT() As Double, fM2() As Double, fM3() As Double)
    Dim j As Long, r As Long, x As Long, pmax As Double, vmax As Double, m3 As Double, m2 As Double, nu As Variant, paso As Long, grupo As Long, enGrupo As Long, g As Long

    datos(i, 1) = wPier(w)
    datos(i, 2) = wPiso(w)
    datos(i, 3) = Round(wLw(w), 2)
    datos(i, 4) = Round(wT(w), 2)
    datos(i, 5) = Round((wZt(w) - wZb(w)) / 100, 3)
    datos(i, 6) = Round(wHm(w), 3)
    datos(i, 7) = wFc(w)
    datos(i, 8) = Replace(wSecc(w), "|", ", ")
    datos(i, 9) = wMat(w)

    pmax = -1E+30
    nu = Empty
    For j = 0 To n - 1
        x = ocupado(desde + j)
        r = desde + j + 1
        ' Cuántos renglones tiene su combinación en ese lugar (para numerar «Paso» en las de varios).
        grupo = 2 * PosicionEn(cmb, fCaso(x)) + Arriba(fLugar(x))
        enGrupo = 0
        paso = 0
        For g = 0 To n - 1
            If 2 * PosicionEn(cmb, fCaso(ocupado(desde + g))) + Arriba(fLugar(ocupado(desde + g))) = grupo Then
                enGrupo = enGrupo + 1
                If g <= j Then paso = paso + 1
            End If
        Next g
        fz(r, 1) = wPier(w)
        fz(r, 2) = wPiso(w)
        fz(r, 3) = fCaso(x)
        fz(r, 4) = IIf(Arriba(fLugar(x)) = 1, "arriba", "abajo")
        If enGrupo > 1 Then fz(r, 5) = paso Else fz(r, 5) = Empty
        fz(r, 6) = Round(fP(x) / 1000, 3)
        fz(r, 7) = Round(fV2(x) / 1000, 3)
        fz(r, 8) = Round(fV3(x) / 1000, 3)
        fz(r, 9) = Round(fT(x) / 100000, 3)
        fz(r, 10) = Round(fM2(x) / 100000, 3)
        fz(r, 11) = Round(fM3(x) / 100000, 3)
        If -fz(r, 6) > pmax Then pmax = -fz(r, 6)
        If Abs(fz(r, 7)) > vmax Then vmax = Abs(fz(r, 7))
        If Abs(fz(r, 11)) > m3 Then m3 = Abs(fz(r, 11))
        If Abs(fz(r, 10)) > m2 Then m2 = Abs(fz(r, 10))
        If Arriba(fLugar(x)) = 0 Then
            If IsEmpty(nu) Then
                nu = -fz(r, 6)
            ElseIf -fz(r, 6) < nu Then
                nu = -fz(r, 6)
            End If
        End If
    Next j
    datos(i, 10) = pmax
    datos(i, 11) = vmax
    datos(i, 12) = m3
    datos(i, 13) = m2
    If IsEmpty(nu) Then
        datos(i, 14) = Empty
    ElseIf nu < 0 Then
        datos(i, 14) = 0
    Else
        datos(i, 14) = nu
    End If
End Sub

' Lo que no se leyó, contado y con nombre: no se omite nada callado.
Private Function Omitidos(sinMarca As Object, sinPier As Object, ByVal nDistintas As Long, ByVal distintas As String, ByVal nConBarras As Long, ByVal conBarras As String, _
                          ByVal nCambia As Long, ByVal cambia As String, ByVal nSinMedidas As Long, ByVal sinMedidas As String, ByVal nSinRes As Long, ByVal sinRes As String) As String
    Dim r As String, n As Long
    If sinMarca.Count > 0 Then
        n = CadLinkEtabs.Total(sinMarca)
        r = r & "  · " & n & IIf(n = 1, " muro", " muros") & " (pier y piso) sin «" & MARCA & "» (ni «CONCRETO») en las notas de su sección (" & CadLinkEtabs.PorClave(sinMarca) & "): no son de concreto o falta la marca." & vbCrLf
    End If
    If nDistintas > 0 Then
        r = r & "  · " & nDistintas & IIf(nDistintas = 1, " pier", " piers") & " con áreas de secciones distintas (otro espesor u otro material, o sin la marca): " & distintas & Mas(nDistintas) & ". La hoja MURO es de sección rectangular." & vbCrLf
    End If
    If sinPier.Count > 0 Then
        n = CadLinkEtabs.Total(sinPier)
        r = r & "  · " & n & IIf(n = 1, " paño", " paños") & " de muro con la marca sin pier (" & CadLinkEtabs.PorClave(sinPier) & "): asígneles un pier en ETABS (Assign > Shell > Pier Label)." & vbCrLf
    End If
    If nConBarras > 0 Then
        r = r & "  · " & nConBarras & IIf(nConBarras = 1, " pier", " piers") & " con barras (frames) asignadas al pier: " & conBarras & Mas(nConBarras) & ". Sus fuerzas no son las de un muro rectangular." & vbCrLf
    End If
    If nCambia > 0 Then
        r = r & "  · " & nCambia & IIf(nCambia = 1, " pier", " piers") & " cuya sección cambia de abajo a arriba en su piso: " & cambia & Mas(nCambia) & "." & vbCrLf
    End If
    If nSinMedidas > 0 Then
        r = r & "  · " & nSinMedidas & IIf(nSinMedidas = 1, " pier", " piers") & " sin sus medidas (PierLabel.GetSectionProperties no las dio): " & sinMedidas & Mas(nSinMedidas) & "." & vbCrLf
    End If
    If nSinRes > 0 Then
        r = r & "  · " & nSinRes & IIf(nSinRes = 1, " muro", " muros") & " sin resultados en las combinaciones: " & sinRes & Mas(nSinRes) & "." & vbCrLf
    End If
    If Len(r) > 0 Then Omitidos = "No se leyeron:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(r)
End Function

Private Function Mas(ByVal n As Long) As String
    If n > MAX_NOMBRES Then Mas = " y " & (n - MAX_NOMBRES) & " más"
End Function

' Las fórmulas que muestran el resumen (Q:W) en los renglones que no las traen (más de NFORM muros).
Private Sub FormulasDelResumen(ws As Object, ByVal desde As Long, ByVal hasta As Long)
    Dim f As Long, j As Long, crudo As String
    For f = desde To hasta
        For j = 0 To NRES - 1
            crudo = ws.Cells(f, COL_CRUDO + j).Address(False, False)
            ws.Cells(f, COL_RES + j).Formula = "=IF(" & crudo & "="""",""""," & crudo & ")"
        Next j
    Next f
End Sub

'========================================================================== CALCULAR TODOS
Public Sub CalcularTodosLosMuros()
    Dim we As Object, wf As Object, wm As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long, j As Long
    Dim datos As Variant, fzas As Variant, nF As Long, porMuro As Object, sismo As Object, revisiones As Variant, r As Variant
    Dim cumplen As Long, noCumplen As Long, noCalc As Long, cuales As String, sinCalc As String, lista As String, partes As Variant, clave As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    Set wm = ThisWorkbook.Worksheets(H_MURO)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 2).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene muros. Pulse «LEER DE ETABS TODOS LOS MUROS DE CONCRETO».", vbExclamation
        Exit Sub
    End If

    ' Las fuerzas de cada muro (por pier y piso), de un jalón.
    Set porMuro = CreateObject("Scripting.Dictionary")
    nF = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row - FZA0 + 1
    If nF > 0 Then
        fzas = wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value
        For i = 1 To nF
            clave = UCase(Trim(CStr(fzas(i, 1)))) & "|" & UCase(Trim(CStr(fzas(i, 2))))
            If porMuro.Exists(clave) Then porMuro(clave) = porMuro(clave) & "," & i Else porMuro.Add clave, CStr(i)
        Next i
    End If

    ' Las combinaciones con sismo: las de «Combinaciones con sismo» (las escribe la lectura y el
    ' usuario las puede corregir).
    Set sismo = CreateObject("Scripting.Dictionary")
    partes = Split(CStr(Nombre("mc_etsis").Value), ",")
    For i = 0 To UBound(partes)
        clave = CadLinkEtabs.SinEspacios(CStr(partes(i)))
        If Len(clave) > 0 And Not sismo.Exists(clave) Then sismo.Add clave, True
    Next i

    ' Lo que tienen MURO y COMBINACIONES ahora: es lo que vuelve al final y lo que usa un muro que no
    ' trae un dato (un f'c vacío se queda con el de MURO, no con el del muro anterior).
    CadLinkEtabs.Guardar Array(Nombre("mc_Lw"), Nombre("mc_t"), Nombre("mc_H"), Nombre("mc_Hm"), Nombre("mc_fc"), Nombre("mc_Nu"), _
                               Nombre("mc_kn"), Nombre("mc_ks"), Nombre("mc_kp"), Nombre("mc_kv"), Nombre("mc_kvs"), Nombre("mc_km3"), Nombre("mc_km2"))
    revisiones = CadLinkEtabs.RevisionesDe(wm)

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        If Len(Trim(CStr(datos(i, 1)))) > 0 Then
            r = UnMuro(datos, i, fzas, porMuro, sismo, wm, revisiones)
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).Value = r
            Select Case r(R_EST)
                Case "CUMPLE"
                    cumplen = cumplen + 1
                Case "NO CUMPLE"
                    noCumplen = noCumplen + 1
                    If noCumplen <= MAX_NOMBRES Then cuales = cuales & IIf(noCumplen > 1, " · ", "") & CStr(datos(i, 1)) & " (" & CStr(datos(i, 2)) & ")"
                Case Else
                    noCalc = noCalc + 1
                    If noCalc <= MAX_NOMBRES Then sinCalc = sinCalc & IIf(noCalc > 1, vbCrLf, "") & "  " & CStr(datos(i, 1)) & " (" & CStr(datos(i, 2)) & "): " & r(R_LIS)
            End Select
        Else
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).ClearContents
        End If
        If i Mod 5 = 0 Then Application.StatusBar = "Calculando el muro " & i & " de " & n & "…"
    Next i

    ' MURO y COMBINACIONES, como estaban antes de calcular.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If cumplen + noCumplen + noCalc = 0 Then MsgBox "La hoja ETABS no tiene muros con pier (columna B).", vbExclamation: Exit Sub
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " muro calculado", " muros calculados") & " con la hoja MURO (" & Format(Timer - t0, "0.0") & " s): " & _
            cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & Mas(noCumplen)
    If noCalc > 0 Then lista = lista & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada muro está en la hoja ETABS, columnas Q a W; MURO y COMBINACIONES quedaron como estaban."
    MsgBox lista, IIf(noCumplen + noCalc > 0, vbExclamation, vbInformation)
End Sub

' Un muro de la hoja ETABS por MURO y COMBINACIONES: el resumen de Y a AE (R_EST a R_LIS). Si no se
' puede calcular, «NO SE CALCULÓ» y por qué (en la columna de lo que no cumple).
Private Function UnMuro(datos As Variant, ByVal i As Long, fzas As Variant, porMuro As Object, sismo As Object, wm As Object, revisiones As Variant) As Variant
    Dim r(0 To 6) As Variant, clave As String, filas As Variant, d() As Variant, nd As Long, k As Long, pase As Long, lugares As Variant
    Dim desde As Long, hasta As Long, estado As String, lista As String, dc As Double, dcComb As String, dv As Double, dvComb As String, reqp As Boolean, reqn As Boolean, metodo As String
    Dim x As Variant, malas As Variant, abajo As Long

    If Numero(datos(i, 3)) <= 0 Or Numero(datos(i, 4)) <= 0 Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "le falta Lw o t": UnMuro = r: Exit Function
    End If
    clave = UCase(Trim(CStr(datos(i, 1)))) & "|" & UCase(Trim(CStr(datos(i, 2))))
    If Not porMuro.Exists(clave) Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "no tiene fuerzas en la hoja _FUERZAS (vuelva a leer de ETABS)": UnMuro = r: Exit Function
    End If
    filas = Split(porMuro(clave), ",")
    d = Demandas(fzas, filas, sismo, nd, abajo)

    ' Todas en un cálculo si caben en COMBINACIONES; si no, abajo y arriba por separado.
    If nd <= NCOMB Then
        lugares = Array(Array(1, nd))
    ElseIf abajo <= NCOMB And nd - abajo <= NCOMB Then
        lugares = Array(Array(1, abajo), Array(abajo + 1, nd))
    Else
        r(R_EST) = "NO SE CALCULÓ"
        r(R_LIS) = IIf(abajo > NCOMB, abajo, nd - abajo) & " combinaciones en una sección y COMBINACIONES tiene " & NCOMB & " renglones: acorte la lista de combinaciones"
        UnMuro = r: Exit Function
    End If

    dc = -1: dv = -1
    For pase = 0 To UBound(lugares)
        desde = lugares(pase)(0): hasta = lugares(pase)(1)
        PonerMuro datos, i
        PonerCombinaciones d, desde, hasta
        x = Nombre("mc_estado").Value
        If IsError(x) Then
            estado = "NO CUMPLE"
            lista = Unir(lista, "estado global (la fórmula da error)")
        ElseIf CStr(x) <> "CUMPLE" Then
            estado = "NO CUMPLE"
        End If
        malas = Split(CadLinkEtabs.NoCumplen(wm, revisiones), " · ")
        For k = 0 To UBound(malas)
            If Len(malas(k)) > 0 Then lista = Unir(lista, CStr(malas(k)))
        Next k
        x = Nombre("mc_dcmax").Value
        If Not IsError(x) Then
            If Numero(x) > dc Then dc = Numero(x): dcComb = Texto(Nombre("mc_dccomb").Value)
        End If
        x = Nombre("mc_dvmax").Value
        If Not IsError(x) Then
            If Numero(x) > dv Then dv = Numero(x): dvComb = Texto(Nombre("mc_dvcomb").Value)
        End If
        If Numero(Nombre("mc_reqp").Value) = 1 Then reqp = True
        If Numero(Nombre("mc_reqn").Value) = 1 Then reqn = True
        metodo = Texto(Nombre("mc_metodo").Value)
    Next pase

    If Len(estado) = 0 And Len(lista) = 0 Then r(R_EST) = "CUMPLE" Else r(R_EST) = "NO CUMPLE"
    If dc >= 0 Then r(R_DC) = dc
    r(R_DCC) = dcComb
    If dv >= 0 Then r(R_DV) = dv
    r(R_DVC) = dvComb
    r(R_BOR) = Bordes(metodo, reqp, reqn)
    r(R_LIS) = lista
    UnMuro = r
End Function

' Los datos del renglón en MURO: Lw, t, H, Hm, f'c y Nu. Uno vacío (o que no es número) se queda con
' lo que tenía MURO antes de calcular.
Private Sub PonerMuro(datos As Variant, ByVal i As Long)
    Poner "mc_Lw", N_LW, datos(i, 3)
    Poner "mc_t", N_T, datos(i, 4)
    Poner "mc_H", N_H, datos(i, 5)
    Poner "mc_Hm", N_HM, datos(i, 6)
    Poner "mc_fc", N_FC, datos(i, 7)
    Poner "mc_Nu", N_NU, datos(i, 14)
End Sub

Private Sub Poner(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant)
    If IsNumeric(v) And Not IsEmpty(v) And VarType(v) <> vbString Then
        Nombre(nombreDefinido).Value = CDbl(v)
    ElseIf VarType(v) = vbString And IsNumeric(v) Then
        Nombre(nombreDefinido).Value = CDbl(v)
    Else
        CadLinkEtabs.DevolverCelda k
    End If
End Sub

' Las demandas de un muro, de sus renglones de _FUERZAS, en el orden de la hoja (primero las de abajo
' de todas las combinaciones, luego las de arriba): (0) nombre, (1) «SI»/«NO», (2) Pu, (3) Vu, (4) Mu
' en el plano y (5) fuera del plano, en t y t·m con la convención de COMBINACIONES. Una combinación
' con un renglón en un lugar entra tal cual (Pu = −P, Vu = V2, M3, −M2); con varios (una envolvente,
' un espectro), como dos: la de mayor y la de menor compresión, cada una con los mayores |V2|, |M3| y
' |M2| de ese lugar. En «abajo», cuántas son de abajo.
Private Function Demandas(fzas As Variant, filas As Variant, sismo As Object, ByRef nd As Long, ByRef abajo As Long) As Variant
    Dim d() As Variant, lugar As Long, k As Long, f As Long, j As Long, combo As String, vistas As String, nr As Long
    Dim pmx As Double, pmn As Double, v As Double, m3 As Double, m2 As Double, s As String, ubic As String, una As Long

    ReDim d(1 To 2 * (UBound(filas) + 1) + 1)
    nd = 0: abajo = 0
    For lugar = 0 To 1
        ubic = IIf(lugar = 0, "abajo", "arriba")
        vistas = "|"
        For k = 0 To UBound(filas)
            f = CLng(filas(k))
            combo = CStr(fzas(f, 3))
            If LCase(Trim(CStr(fzas(f, 4)))) = ubic And InStr(vistas, "|" & combo & "|") = 0 Then
                vistas = vistas & combo & "|"
                ' Todos los renglones de esa combinación en ese lugar.
                nr = 0
                For j = 0 To UBound(filas)
                    If CStr(fzas(CLng(filas(j)), 3)) = combo And LCase(Trim(CStr(fzas(CLng(filas(j)), 4)))) = ubic Then
                        una = CLng(filas(j))
                        If nr = 0 Then
                            pmx = -Numero(fzas(una, 6)): pmn = pmx: v = Abs(Numero(fzas(una, 7))): m3 = Abs(Numero(fzas(una, 11))): m2 = Abs(Numero(fzas(una, 10)))
                        Else
                            If -Numero(fzas(una, 6)) > pmx Then pmx = -Numero(fzas(una, 6))
                            If -Numero(fzas(una, 6)) < pmn Then pmn = -Numero(fzas(una, 6))
                            If Abs(Numero(fzas(una, 7))) > v Then v = Abs(Numero(fzas(una, 7)))
                            If Abs(Numero(fzas(una, 11))) > m3 Then m3 = Abs(Numero(fzas(una, 11)))
                            If Abs(Numero(fzas(una, 10))) > m2 Then m2 = Abs(Numero(fzas(una, 10)))
                        End If
                        nr = nr + 1
                    End If
                Next j
                If sismo.Exists(CadLinkEtabs.SinEspacios(combo)) Then s = "SI" Else s = "NO"
                If nr = 1 Then
                    nd = nd + 1
                    d(nd) = Array(combo & " (" & ubic & ")", s, -Numero(fzas(f, 6)), Numero(fzas(f, 7)), Numero(fzas(f, 11)), -Numero(fzas(f, 10)))
                Else
                    nd = nd + 1
                    d(nd) = Array(combo & " (" & ubic & ", Pmáx)", s, pmx, v, m3, m2)
                    nd = nd + 1
                    d(nd) = Array(combo & " (" & ubic & ", Pmín)", s, pmn, v, m3, m2)
                End If
            End If
        Next k
        If lugar = 0 Then abajo = nd
    Next lugar
    Demandas = d
End Function

' Las demandas desde .. hasta en COMBINACIONES (los demás renglones, vacíos): nombre, sismo, Pu, Vu,
' Vu por sismo (vacío: en ductilidad alta se amplifica todo Vu, 8.7.4.3.2), Mu en el plano y fuera.
Private Sub PonerCombinaciones(d() As Variant, ByVal desde As Long, ByVal hasta As Long)
    Dim cols As Variant, c As Long, k As Long, a() As Variant
    cols = Array("mc_kn", "mc_ks", "mc_kp", "mc_kv", "mc_kvs", "mc_km3", "mc_km2")
    For c = 0 To 6
        ReDim a(1 To NCOMB, 1 To 1)
        For k = 1 To NCOMB
            If desde + k - 1 <= hasta Then
                Select Case c
                    Case 0: a(k, 1) = d(desde + k - 1)(0)
                    Case 1: a(k, 1) = d(desde + k - 1)(1)
                    Case 2: a(k, 1) = d(desde + k - 1)(2)
                    Case 3: a(k, 1) = d(desde + k - 1)(3)
                    Case 4: a(k, 1) = Empty
                    Case 5: a(k, 1) = d(desde + k - 1)(4)
                    Case 6: a(k, 1) = d(desde + k - 1)(5)
                End Select
            Else
                a(k, 1) = Empty
            End If
        Next k
        Nombre(CStr(cols(c))).Value = a
    Next c
End Sub

' «En los dos extremos (por desplazamientos)», «No se requieren (por esfuerzos)»...
Private Function Bordes(ByVal metodo As String, ByVal reqp As Boolean, ByVal reqn As Boolean) As String
    If UCase(metodo) = "NO SE REQUIEREN" Then Bordes = "No se piden (baja, sistema dual)": Exit Function
    If reqp And reqn Then
        Bordes = "En los dos extremos"
    ElseIf reqp Then
        Bordes = "En el extremo +x"
    ElseIf reqn Then
        Bordes = "En el extremo −x"
    Else
        Bordes = "No se requieren"
    End If
    If Len(metodo) > 0 Then Bordes = Bordes & " (por " & LCase(metodo) & ")"
End Function

' Lo que no cumple de varios cálculos (abajo y arriba), sin repetir.
Private Function Unir(ByVal lista As String, ByVal uno As String) As String
    If InStr(" · " & lista & " · ", " · " & uno & " · ") > 0 Then Unir = lista: Exit Function
    Unir = lista & IIf(Len(lista) > 0, " · ", "") & uno
End Function

'========================================================================== APOYO
' El rango de un nombre definido del libro (resuelve en la hoja que diga el nombre).
Private Function Nombre(ByVal n As String) As Object
    Set Nombre = ThisWorkbook.Worksheets(H_MURO).Range(n)
End Function

' Un número de la hoja (un texto que es número también); 0 si no lo es o da error.
Private Function Numero(ByVal v As Variant) As Double
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If IsNumeric(v) Then Numero = CDbl(v)
End Function

Private Function Texto(ByVal v As Variant) As String
    If Not IsError(v) Then Texto = Trim(CStr(v))
End Function

' Que las hojas ETABS y _FUERZAS sean las que conoce este módulo: sus encabezados. Vacío si sí; si
' no, qué celda no dice lo que debería (una hoja cambiada no recibe renglones en otro lugar).
Private Function HojasConocidas(we As Object, wf As Object) As String
    Dim lugares As Variant, textos As Variant, i As Long, t As String
    lugares = Array("B14", "C14", "D14", "E14", "F14", "G14", "H14", "O14", "Q14", "R14", "T14", "V14", "W14", "Y14", "AE14")
    textos = Array("Pier", "Piso", "Lw (cm)", "t (cm)", "H (m)", "Hm (m)", "f'c (kg/cm²)", "Nu (t)", "Resultado", "D/C flexocompresión", "Ve/VR", "Elementos de borde", _
                   "Revisiones que no cumplen", "Resultado", "Revisiones que no cumplen")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(we.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
    lugares = Array("B4", "C4", "D4", "E4", "F4", "G4", "L4")
    textos = Array("Pier", "Piso", "Combinación", "Ubicación", "Paso", "P (t)", "M3 (t·m)")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(wf.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & H_FZA & "!" & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
End Function
