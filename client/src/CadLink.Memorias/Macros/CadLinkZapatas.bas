Attribute VB_Name = "CadLinkZapatas"
'==========================================================================================
' CadLinkZapatas  -  todas las zapatas aisladas de las columnas de concreto del modelo de ETABS
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA, con CadLinkEtabs (lo que comparten los libros que leen de ETABS), a «ZAPATA
' AISLADA - NTC 2023», un .xlsx sin macros que se reconoce por sus hojas ZAPATA AISLADA, COMBINACIONES,
' ETABS y _FUERZAS y por los nombres definidos que se usan aquí (no por el nombre del archivo), y lo
' corre con su intérprete. El libro guardado y el que sale con «Exportar a Excel» siguen sin macros;
' en Excel la hoja ETABS se ve con lo leído y lo calculado, sin estos botones. El archivo va en UTF-8:
' nunca pasa por el editor de VBA.
'
'   LeerTodasLasZapatas (hoja ETABS)
'       Un renglón por apoyo del modelo abierto (un nudo con reacciones en las combinaciones de la
'       lista) donde arranca hacia arriba una sola columna (una barra vertical) cuya sección es
'       rectangular o circular y dice «COLUMNA DE CONCRETO» en sus notas (Define > Section
'       Properties > Frame Sections > la sección > Notes; la misma marca que lee el libro COLUMNAS DE
'       CONCRETO), sin distinguir mayúsculas, acentos ni espacios de más. A un apoyo al que llega un
'       muro (o una losa) no le toca una zapata aislada: va en zapata corrida o losa de cimentación, y
'       se cuenta aparte, como lo demás que no se lee (columnas sin la marca, de otra forma, giradas o
'       con su punto de inserción fuera del nudo, dos columnas en un apoyo, apoyos sin columna). De
'       cada zapata: la etiqueta de la columna, el nudo, su piso y dónde está, la forma de la columna,
'       sus lados en x y en y (de t3 y t2 con el giro de sus ejes) y el f'c de su material; la
'       posición, las medidas y el armado son los de la hoja ZAPATA AISLADA, para que el usuario los
'       cambie en cada renglón. Las reacciones (JointReact) de las combinaciones de diseño y de
'       servicio de la lista van a la hoja oculta _FUERZAS en t y t·m, con los signos de ETABS; las
'       combinaciones que tienen sismo por su definición en ETABS, a «Combinaciones con sismo», y el
'       factor de su carga muerta, a «FC». Todo en kgf-cm; al terminar ETABS se queda con sus unidades
'       y con lo que tenía seleccionado para la salida. Por su elevación y por la etiqueta de la
'       columna (C2 antes que C10).
'   CalcularTodasLasZapatas (hoja ETABS)
'       Cada renglón pasa por ZAPATA AISLADA (nombre, forma y lados de la columna, su f'c, posición,
'       B, L, h y la parrilla inferior; un dato vacío se queda con el de la hoja) y COMBINACIONES, con
'       la convención de la hoja (P positiva en compresión): P = F3, Mx = M1, My = −M2, Vx = −F1 y
'       Vy = −F2 de la reacción, que es la fuerza del apoyo sobre la columna (lo que la columna le da
'       a la zapata es lo contrario: STRUCTURAL DESIGN, cimentacion/cargas.py). Una combinación de
'       varios valores (una envolvente, un espectro: dos renglones o más) no dice qué P va con qué
'       momento: entra con la mayor y la menor P, cada una con los mayores |Mx|, |My|, |Vx| y |Vy|, y
'       con los dos signos en la dirección en que la columna no está centrada en la zapata (de lindero,
'       de esquina o desplazada); centrada da lo mismo con un signo que con otro. Si no caben en los 12
'       renglones de diseño o en los 6 de servicio de COMBINACIONES, se calculan en tandas y se junta lo
'       peor. Se calcula con el motor de CadLink y el resumen se escribe en las columnas ocultas AF a AN
'       de la hoja ETABS (las de V a AD lo muestran): si cumple, la presión contra la capacidad del
'       terreno, las D/C de punzonamiento, cortante y flexión, la revisión que gobierna y las que no
'       cumplen. Al final ZAPATA AISLADA y COMBINACIONES quedan como estaban.
'   ProponerTodasLasZapatas (hoja ETABS)
'       Cada renglón que no tiene medidas del usuario pasa por ZAPATA AISLADA como en CALCULAR y le pide su
'       zapata al dimensionamiento automático de CadLink (CreateObject("CadLink.Diseno"): Proponer de
'       CadLink.Diseno, Cimentacion/DisenoDeZapataAislada) con todas sus demandas de una vez, las mismas que
'       CALCULAR escribe en COMBINACIONES: B, L, h y la separación de la varilla de su parrilla inferior. La
'       varilla es la del renglón (y solo si con ella no hay zapata que cumpla, la que sigue en la lista de la
'       hoja); la capa de abajo, la parrilla superior y las espigas son las de la hoja para todas. Se escriben
'       en el renglón (B y L en pasos de 5 cm, h de 5 en 5 cm, las separaciones de 2.5 en 2.5 cm) y el renglón
'       se calcula como en CALCULAR, para que el resumen diga si cumple con la hoja. Lo que escribe el usuario
'       manda: un renglón con B, L, h, sx o sy distintas de lo que escribió CadLink (la lectura, con las de la
'       hoja ZAPATA AISLADA, o una propuesta anterior: la columna oculta AO) no se cambia; se calcula con lo
'       suyo y el cuadro lo dice. Para que se proponga, se borran su B, L y h. Si el motor no puede (una de
'       lindero o de esquina que pide más de 1.5 veces el área de la centrada: lleva trabe de liga; la columna
'       desplazada del centro, x0 o y0, en la hoja; la hoja sin espigas; un dato que no entiende), el renglón
'       se queda como estaba, se calcula así y se dice por qué. Al final, cuántas se propusieron, cuántas
'       cumplen con la hoja, cuáles no y por qué, y el volumen de concreto.
'
'   Las constantes de abajo son los renglones y columnas de las hojas ETABS y _FUERZAS que escribe
'   tools/hojas_ntc/zapata_aislada.py (ETB_* y FZA_*); antes de escribir se revisan sus encabezados
'   (HojasConocidas), para no escribir en una hoja que cambió.
'==========================================================================================
Option Explicit

Private Const H_ETB As String = "ETABS"
Private Const H_FZA As String = "_FUERZAS"
Private Const H_ZAP As String = "ZAPATA AISLADA"
Private Const ENC As Long = 15            ' encabezado de la tabla de zapatas (ETB_ENC)
Private Const FILA0 As Long = 16          ' primera zapata (ETB_PRIMERA)
Private Const NDAT As Long = 19           ' columnas de datos de una zapata: B..T
Private Const COL_RES As Long = 22        ' V: el resumen que se ve (fórmulas que leen el oculto)
Private Const COL_CRUDO As Long = 32      ' AF: el resumen que escribe CALCULAR (columnas ocultas)
Private Const NRES As Long = 9            ' columnas del resumen: V..AD y AF..AN
Private Const COL_MARCA As Long = 41      ' AO (oculta): lo que CadLink escribió de B, L, h, sx y sy en el renglón (ETB_COL_MARCA)
Private Const ENC_MARCA As String = "Medidas que escribió CadLink"
Private Const NFORM As Long = 1000        ' zapatas con fórmula en V:AD en el libro (ETB_N)
Private Const FZA_ENC As Long = 4         ' encabezado de _FUERZAS
Private Const FZA0 As Long = 5            ' primer renglón de _FUERZAS
Private Const NFZA As Long = 10           ' columnas de _FUERZAS: B..K
Private Const NDIS As Long = 12           ' renglones de diseño de COMBINACIONES
Private Const NSER As Long = 6            ' renglones de servicio de COMBINACIONES
Private Const MARCA As String = "COLUMNA DE CONCRETO"
Private Const MAX_NOMBRES As Long = 30    ' cuántos nombres caben en un cuadro antes de decir «y N más»
Private Const TOL As Double = 0.5         ' cm: una barra es vertical si sus nudos no se separan más en planta
Private Const GRADOS As Double = 0.5      ' una columna rectangular está girada si sus ejes se apartan más de x y y

' Los datos de una zapata en la hoja ETABS (desde 1, de B a T).
Private Const D_ZAP As Long = 1
Private Const D_COL As Long = 2
Private Const D_NUDO As Long = 3
Private Const D_PISO As Long = 4
Private Const D_X As Long = 5
Private Const D_Y As Long = 6
Private Const D_FORMA As Long = 7
Private Const D_CX As Long = 8
Private Const D_CY As Long = 9
Private Const D_FCC As Long = 10
Private Const D_POS As Long = 11
Private Const D_B As Long = 12
Private Const D_L As Long = 13
Private Const D_H As Long = 14
Private Const D_NBX As Long = 15
Private Const D_SX As Long = 16
Private Const D_NBY As Long = 17
Private Const D_SY As Long = 18
Private Const D_PU As Long = 19

' Las columnas del resumen (desde 0, de AF a AN y de V a AD): el resultado, la presión y la capacidad
' del terreno con su D/C, las D/C de punzonamiento, cortante en una dirección y flexión, la revisión
' que gobierna y lo que no cumple (o por qué no se calculó), al final porque es largo.
Private Const R_EST As Long = 0
Private Const R_Q As Long = 1
Private Const R_R As Long = 2
Private Const R_DCT As Long = 3
Private Const R_PZ As Long = 4
Private Const R_V As Long = 5
Private Const R_F As Long = 6
Private Const R_GOB As Long = 7
Private Const R_LIS As Long = 8

' Las columnas de _FUERZAS (desde 1, de B a K).
Private Const F_NUDO As Long = 1
Private Const F_COMB As Long = 2
Private Const F_TIPO As Long = 3
Private Const F_PASO As Long = 4
Private Const F_F1 As Long = 5
Private Const F_F2 As Long = 6
Private Const F_F3 As Long = 7
Private Const F_M1 As Long = 8
Private Const F_M2 As Long = 9
Private Const F_M3 As Long = 10

' Los datos que un renglón le pone a ZAPATA AISLADA, en el orden de CadLinkEtabs.Guardar.
Private Const K_NOMBRE As Long = 1
Private Const K_FORMA As Long = 2
Private Const K_CX As Long = 3
Private Const K_CY As Long = 4
Private Const K_FCC As Long = 5
Private Const K_POS As Long = 6
Private Const K_B As Long = 7
Private Const K_L As Long = 8
Private Const K_H As Long = 9
Private Const K_NBX As Long = 10
Private Const K_SX As Long = 11
Private Const K_NBY As Long = 12
Private Const K_SY As Long = 13

' Las áreas que llegan a cada nudo, si ETABS no tiene PointObj.GetConnectivity (se leen una vez).
Private gSinConectividad As Boolean, gAreasDeNudo As Object

'========================================================================== LEER DE ETABS
Public Sub LeerTodasLasZapatas()
    Dim sm As Object, t0 As Double, faltanD As String, faltanS As String, dis As Variant, srv As Variant, todas As Variant, prev As Long, ok As Boolean
    Dim msg As String, falta As String, ret As Long, i As Long, j As Long, k As Long, n As Long, nTodas As Long
    Dim nFr As Long, frN() As String, frP() As String, frS() As String, p1() As String, p2() As String
    Dim x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double, ang() As Double
    Dim o1x() As Double, o2x() As Double, o1y() As Double, o2y() As Double, o1z() As Double, o2z() As Double, card() As Long
    Dim nL As Long, lN() As String, lL() As String, lS() As String, etq As Object, colDe As Object, abajo As String
    Dim nR As Long, rObj() As String, rElm() As String, rCaso() As String, rPaso() As String, rNum() As Double
    Dim rF1() As Double, rF2() As Double, rF3() As Double, rM1() As Double, rM2() As Double, rM3() As Double
    Dim enLista As Object, apoyos As Object, conReaccion As Object, p As Variant, areas As Variant, cols As Variant, w As Long
    Dim secs As Object, mats As Object, muros As Object, secMuro As String, hayMuro As Boolean, hayLosa As Boolean, pr As String
    Dim muroDe As Object, losas As Object, sinMarca As Object, otraForma As Object, ilegibles As Object
    Dim giradas As String, nGiradas As Long, excentricas As String, nExcentricas As Long, varias As String, nVarias As Long, sinCol As String, nSinCol As Long
    Dim cl As Variant, a As Double, lab As String, labP As String, piso As String, cx As Double, cy As Double, s As Long, bien As Boolean
    Dim zNudo() As String, zEtq() As String, zPiso() As String, zSec() As String, zForma() As String, zFilas() As String
    Dim zX() As Double, zY() As Double, zZ() As Double, zCx() As Double, zCy() As Double, zFc() As Variant, nZ As Long
    Dim claves() As String, orden() As Long, datos() As Variant, fz() As Variant, nF As Long, porSeccion As Object
    Dim we As Object, wf As Object, ultima As Long, conSismo As String, sinSaber As String, fcTexto As String, fcSinSaber As String, f As Double
    Dim pos As Variant, bB As Variant, bL As Variant, bH As Variant, nbx As Variant, sx As Variant, nby As Variant, sy As Variant
    Dim listas As Variant, tipos As Variant, li As Long, combo As String, renglones As Variant, cuantas As Long, paso As Long, pu As Variant
    Dim previos As Object, viejos As Variant, suyas As Variant, clave As String, nSuyas As Long
    Dim marcas() As Variant, marcaDeLaHoja As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se leyó nada.", vbExclamation: Exit Sub

    Set sm = CadLinkEtabs.SapModel()
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en ETABS.", vbExclamation: Exit Sub
    dis = CadLinkEtabs.DeLaLista(sm, CStr(Nombre("za_etcomb").Value), faltanD)
    If IsEmpty(dis) Then
        MsgBox "Ninguna combinación de diseño de la lista («Combinaciones de diseño que se usan») existe en el modelo:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltanD), vbExclamation
        Exit Sub
    End If
    srv = CadLinkEtabs.DeLaLista(sm, CStr(Nombre("za_etserv").Value), faltanS)

    ' Las de diseño y las de servicio, sin repetir, para la salida de ETABS.
    Set enLista = CreateObject("Scripting.Dictionary")
    For i = LBound(dis) To UBound(dis)
        If Not enLista.Exists(CStr(dis(i))) Then enLista.Add CStr(dis(i)), True
    Next i
    If Not IsEmpty(srv) Then
        For i = LBound(srv) To UBound(srv)
            If Not enLista.Exists(CStr(srv(i))) Then enLista.Add CStr(srv(i)), True
        Next i
    End If
    todas = enLista.Keys

    ' Todo en kgf-cm; las unidades del modelo y su selección para la salida regresan pase lo que pase
    ' (Restaurar).
    prev = CadLinkEtabs.PonerKgfCm(sm)
    CadLinkEtabs.GuardarSalida sm
    gSinConectividad = False
    Set gAreasDeNudo = Nothing
    On Error GoTo Falla

    ' 1. Las barras de un jalón: las verticales (las columnas), por el nudo de abajo, y sus etiquetas.
    ret = sm.FrameObj.GetAllFrames(nFr, frN, frP, frS, p1, p2, x1, y1, z1, x2, y2, z2, ang, o1x, o2x, o1y, o2y, o1z, o2z, card)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de barras (FrameObj.GetAllFrames)"
    Set colDe = CreateObject("Scripting.Dictionary")
    For i = 0 To nFr - 1
        If Abs(x1(i) - x2(i)) <= TOL And Abs(y1(i) - y2(i)) <= TOL And Abs(z1(i) - z2(i)) > TOL Then
            If z1(i) < z2(i) Then abajo = p1(i) Else abajo = p2(i)
            If colDe.Exists(abajo) Then colDe(abajo) = colDe(abajo) & "," & i Else colDe.Add abajo, CStr(i)
        End If
    Next i
    Set etq = CreateObject("Scripting.Dictionary")
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetLabelNameList(nL, lN, lL, lS)
    If Err.Number <> 0 Or ret <> 0 Then nL = 0
    Err.Clear
    On Error GoTo Falla
    For i = 0 To nL - 1
        If Not etq.Exists(lN(i)) Then etq.Add lN(i), lL(i)
    Next i

    ' 2. Las reacciones de todos los apoyos en las combinaciones de la lista, de un jalón (el grupo All).
    k = CadLinkEtabs.SeleccionarSalida(sm, todas)
    If k = 0 Then Err.Raise 1004, , "ETABS no aceptó las combinaciones de la lista para la salida (Results.Setup)"
    ret = sm.Results.JointReact("All", 2, nR, rObj, rElm, rCaso, rPaso, rNum, rF1, rF2, rF3, rM1, rM2, rM3)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio las reacciones de los apoyos (Results.JointReact)"

    ' Los apoyos: los nudos con alguna reacción en esas combinaciones, en el orden de ETABS.
    Set apoyos = CreateObject("Scripting.Dictionary")
    Set conReaccion = CreateObject("Scripting.Dictionary")
    For i = 0 To nR - 1
        If enLista.Exists(rCaso(i)) Then
            If apoyos.Exists(rObj(i)) Then apoyos(rObj(i)) = apoyos(rObj(i)) & "," & i Else apoyos.Add rObj(i), CStr(i)
            If Abs(rF1(i)) + Abs(rF2(i)) + Abs(rF3(i)) + Abs(rM1(i)) + Abs(rM2(i)) + Abs(rM3(i)) > 0.001 Then
                If Not conReaccion.Exists(rObj(i)) Then conReaccion.Add rObj(i), True
            End If
        End If
    Next i

    ' 3. Cada apoyo: si le llega un muro (o una losa) no es de zapata aislada; si arranca en él una sola
    ' columna con la marca, rectangular o circular, sin girar y con su punto de inserción en el nudo, es
    ' una zapata.
    Set secs = CreateObject("Scripting.Dictionary")
    Set mats = CreateObject("Scripting.Dictionary")
    Set muros = CreateObject("Scripting.Dictionary")
    Set muroDe = CreateObject("Scripting.Dictionary")
    Set losas = CreateObject("Scripting.Dictionary")
    Set sinMarca = CreateObject("Scripting.Dictionary")
    Set otraForma = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    n = apoyos.Count
    If n > 0 Then
        ReDim zNudo(1 To n): ReDim zEtq(1 To n): ReDim zPiso(1 To n): ReDim zSec(1 To n): ReDim zForma(1 To n): ReDim zFilas(1 To n)
        ReDim zX(1 To n): ReDim zY(1 To n): ReDim zZ(1 To n): ReDim zCx(1 To n): ReDim zCy(1 To n): ReDim zFc(1 To n)
    End If
    For Each p In apoyos.Keys
        If conReaccion.Exists(p) Then
            ' Las áreas que llegan al nudo: de muro (GetWall la conoce) o de losa.
            hayMuro = False: hayLosa = False: secMuro = ""
            areas = Split(AreasDelNudo(sm, CStr(p)), "|")
            For j = 0 To UBound(areas)
                If Len(areas(j)) > 0 Then
                    pr = ""
                    On Error Resume Next
                    ret = sm.AreaObj.GetProperty(CStr(areas(j)), pr)
                    Err.Clear
                    On Error GoTo Falla
                    If Not muroDe.Exists(pr) Then muroDe.Add pr, EsSeccionDeMuro(sm, pr)
                    If muroDe(pr) Then
                        hayMuro = True
                        If Len(secMuro) = 0 Then secMuro = pr
                    Else
                        hayLosa = True
                    End If
                End If
            Next j
            If colDe.Exists(CStr(p)) Then cols = Split(colDe(CStr(p)), ",") Else cols = Split("", ",")
            If hayMuro Then
                CadLinkEtabs.Contar muros, secMuro
            ElseIf hayLosa Then
                CadLinkEtabs.Contar losas, CStr(p)
            ElseIf UBound(cols) < 0 Then
                nSinCol = nSinCol + 1
                If nSinCol <= MAX_NOMBRES Then sinCol = sinCol & IIf(nSinCol > 1, ", ", "") & CStr(p)
            ElseIf UBound(cols) > 0 Then
                nVarias = nVarias + 1
                If nVarias <= MAX_NOMBRES Then varias = varias & IIf(nVarias > 1, ", ", "") & CStr(p)
            Else
                i = CLng(cols(0))
                If Not secs.Exists(frP(i)) Then secs.Add frP(i), SeccionDeColumna(sm, frP(i))
                cl = secs(frP(i))
                If etq.Exists(frN(i)) Then lab = etq(frN(i)) Else lab = EtiquetaDe(sm, frN(i))
                If Len(lab) = 0 Then lab = frN(i)
                Select Case cl(0)
                    Case 0
                        CadLinkEtabs.Contar sinMarca, frP(i)
                    Case 3
                        CadLinkEtabs.Contar otraForma, frP(i)
                    Case 4
                        CadLinkEtabs.Contar ilegibles, frP(i)
                    Case Else
                        ' El punto de inserción: la reacción es la del nudo, y la hoja la necesita en el centro
                        ' de la columna. Con otro punto cardinal o con desplazamientos, la columna no se lee.
                        If Not (card(i) = 5 Or card(i) = 10 Or card(i) = 11) Or Abs(o1x(i)) + Abs(o2x(i)) + Abs(o1y(i)) + Abs(o2y(i)) + Abs(o1z(i)) + Abs(o2z(i)) > 0.01 Then
                            nExcentricas = nExcentricas + 1
                            If nExcentricas <= MAX_NOMBRES Then excentricas = excentricas & IIf(nExcentricas > 1, ", ", "") & lab
                        Else
                            ' Los lados en x y en y: t3 se mide sobre el eje local 2, que en una columna con
                            ' giro 0 es el +X global (y t2 sobre el 3, el +Y); con 90° van al revés.
                            bien = True
                            If cl(0) = 2 Then
                                cx = cl(1): cy = cl(1)
                            Else
                                a = ang(i) - 180 * Int(ang(i) / 180)
                                If a <= GRADOS Or a >= 180 - GRADOS Then
                                    cx = cl(1): cy = cl(2)
                                ElseIf Abs(a - 90) <= GRADOS Then
                                    cx = cl(2): cy = cl(1)
                                Else
                                    bien = False
                                    nGiradas = nGiradas + 1
                                    If nGiradas <= MAX_NOMBRES Then giradas = giradas & IIf(nGiradas > 1, ", ", "") & lab & " (" & Format(ang(i), "0.#") & "°)"
                                End If
                            End If
                            If bien Then
                                nZ = nZ + 1
                                zNudo(nZ) = CStr(p): zEtq(nZ) = lab: zSec(nZ) = frP(i): zFilas(nZ) = apoyos(p)
                                zForma(nZ) = IIf(cl(0) = 2, "CIRCULAR", "RECTANGULAR")
                                zCx(nZ) = cx: zCy(nZ) = cy
                                If z1(i) < z2(i) Then
                                    zX(nZ) = x1(i): zY(nZ) = y1(i): zZ(nZ) = z1(i)
                                Else
                                    zX(nZ) = x2(i): zY(nZ) = y2(i): zZ(nZ) = z2(i)
                                End If
                                If Not mats.Exists(CStr(cl(3))) Then mats.Add CStr(cl(3)), FcDe(sm, CStr(cl(3)))
                                zFc(nZ) = mats(CStr(cl(3)))
                                labP = "": piso = ""
                                On Error Resume Next
                                ret = sm.PointObj.GetLabelFromName(CStr(p), labP, piso)
                                Err.Clear
                                On Error GoTo Falla
                                zPiso(nZ) = piso
                            End If
                        End If
                End Select
            End If
        End If
    Next p

    ' 4. Cuáles combinaciones de diseño tienen sismo y el factor de sus permanentes, por su definición en
    ' ETABS.
    For i = LBound(dis) To UBound(dis)
        s = CadLinkEtabs.TieneSismo(sm, CStr(dis(i)))
        If s <> 0 Then conSismo = conSismo & IIf(Len(conSismo) > 0, ", ", "") & CStr(dis(i))
        If s = -1 Then sinSaber = sinSaber & IIf(Len(sinSaber) > 0, ", ", "") & CStr(dis(i))
        f = FactorDePermanentes(sm, CStr(dis(i)), 0)
        If f <= 0 Then
            fcSinSaber = fcSinSaber & IIf(Len(fcSinSaber) > 0, ", ", "") & CStr(dis(i))
            If s <> 0 Then f = 1.1 Else f = IIf(UCase(Trim(CStr(Nombre("za_etgrupo").Value))) = "A", 1.5, 1.3)
        End If
        fcTexto = fcTexto & IIf(Len(fcTexto) > 0, ", ", "") & CStr(dis(i)) & " = " & Format(f, "0.0##")
    Next i
    ok = True

Restaurar:
    On Error Resume Next
    CadLinkEtabs.DevolverSalida sm
    CadLinkEtabs.DevolverUnidades sm, prev
    Err.Clear
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de ETABS (" & msg & ")." & vbCrLf & "ETABS se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    If nZ = 0 Then
        msg = "No se leyó ninguna zapata: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If conReaccion.Count = 0 Then
            msg = msg & "El modelo no tiene apoyos con reacciones en las combinaciones de la lista."
        Else
            ' Ninguna columna de un apoyo tiene la marca: se dice dónde se marca.
            If sinMarca.Count > 0 And otraForma.Count + ilegibles.Count + nGiradas + nExcentricas = 0 Then
                msg = msg & "Ninguna columna que arranca en un apoyo tiene una sección con «" & MARCA & "» en sus notas. Márquelas en ETABS: " & _
                      "Define > Section Properties > Frame Sections > la sección > Modify/Show Property > Notes > «" & MARCA & "» (la misma marca del libro COLUMNAS DE CONCRETO)." & vbCrLf & vbCrLf
            End If
            msg = msg & Omitidos(muros, losas, sinMarca, otraForma, ilegibles, nGiradas, giradas, nExcentricas, excentricas, nVarias, varias, nSinCol, sinCol)
        End If
        If Len(faltanD) + Len(faltanS) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltanD & faltanS)
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    ' Las zapatas en orden: por la elevación de su apoyo y por la etiqueta de la columna.
    ReDim claves(1 To nZ): ReDim orden(1 To nZ)
    For i = 1 To nZ
        claves(i) = Format(1000000000# + zZ(i), "0000000000.000") & "|" & CadLinkEtabs.ClaveNatural(zEtq(i)) & "|" & CadLinkEtabs.ClaveNatural(zNudo(i))
        orden(i) = i
    Next i
    CadLinkEtabs.Ordenar claves, orden, nZ

    ' Lo que tiene ahora la hoja ZAPATA AISLADA: la posición, las medidas y el armado de todas.
    pos = Nombre("za_pos").Value: bB = Nombre("za_B").Value: bL = Nombre("za_L").Value: bH = Nombre("za_h").Value
    nbx = Nombre("za_nbx").Value: sx = Nombre("za_sx").Value: nby = Nombre("za_nby").Value: sy = Nombre("za_sy").Value
    marcaDeLaHoja = FirmaDe(bB, bL, bH, sx, sy)

    ' Los renglones de _FUERZAS de cada zapata: las combinaciones de diseño y luego las de servicio, cada
    ' una en el orden de la lista y sus renglones en el orden de ETABS (numerados en «Paso» si son varios).
    listas = Array(dis, srv)
    tipos = Array("diseño", "servicio")
    For i = 1 To nZ
        renglones = Split(zFilas(orden(i)), ",")
        For li = 0 To 1
            If Not IsEmpty(listas(li)) Then
                For j = LBound(listas(li)) To UBound(listas(li))
                    For k = 0 To UBound(renglones)
                        If rCaso(CLng(renglones(k))) = CStr(listas(li)(j)) Then nF = nF + 1
                    Next k
                Next j
            End If
        Next li
    Next i
    ReDim datos(1 To nZ, 1 To NDAT)
    ' Lo que CadLink escribe de B, L, h, sx y sy en cada renglón (la columna oculta AO): así «PROPONER LAS ZAPATAS» sabe cuáles
    ' cambió el usuario. Las nuevas llevan lo de la hoja ZAPATA AISLADA.
    ReDim marcas(1 To nZ, 1 To 1)
    For i = 1 To nZ
        marcas(i, 1) = marcaDeLaHoja
    Next i
    If nF > 0 Then ReDim fz(1 To nF, 1 To NFZA)
    Set porSeccion = CreateObject("Scripting.Dictionary")
    nF = 0
    For i = 1 To nZ
        w = orden(i)
        renglones = Split(zFilas(w), ",")
        pu = Empty
        For li = 0 To 1
            If Not IsEmpty(listas(li)) Then
                For j = LBound(listas(li)) To UBound(listas(li))
                    combo = CStr(listas(li)(j))
                    cuantas = 0
                    For k = 0 To UBound(renglones)
                        If rCaso(CLng(renglones(k))) = combo Then cuantas = cuantas + 1
                    Next k
                    paso = 0
                    For k = 0 To UBound(renglones)
                        n = CLng(renglones(k))
                        If rCaso(n) = combo Then
                            paso = paso + 1
                            nF = nF + 1
                            fz(nF, F_NUDO) = zNudo(w)
                            fz(nF, F_COMB) = combo
                            fz(nF, F_TIPO) = tipos(li)
                            If cuantas > 1 Then fz(nF, F_PASO) = paso Else fz(nF, F_PASO) = Empty
                            fz(nF, F_F1) = Round(rF1(n) / 1000, 3)
                            fz(nF, F_F2) = Round(rF2(n) / 1000, 3)
                            fz(nF, F_F3) = Round(rF3(n) / 1000, 3)
                            fz(nF, F_M1) = Round(rM1(n) / 100000, 3)
                            fz(nF, F_M2) = Round(rM2(n) / 100000, 3)
                            fz(nF, F_M3) = Round(rM3(n) / 100000, 3)
                            If li = 0 Then
                                If IsEmpty(pu) Then
                                    pu = fz(nF, F_F3)
                                ElseIf fz(nF, F_F3) > pu Then
                                    pu = fz(nF, F_F3)
                                End If
                            End If
                        End If
                    Next k
                Next j
            End If
        Next li
        datos(i, D_ZAP) = "Z-" & zEtq(w)
        datos(i, D_COL) = zEtq(w)
        datos(i, D_NUDO) = zNudo(w)
        datos(i, D_PISO) = zPiso(w)
        datos(i, D_X) = Round(zX(w) / 100, 3)
        datos(i, D_Y) = Round(zY(w) / 100, 3)
        datos(i, D_FORMA) = zForma(w)
        datos(i, D_CX) = Round(zCx(w), 2)
        datos(i, D_CY) = Round(zCy(w), 2)
        datos(i, D_FCC) = zFc(w)
        datos(i, D_POS) = pos
        datos(i, D_B) = bB
        datos(i, D_L) = bL
        datos(i, D_H) = bH
        datos(i, D_NBX) = nbx
        datos(i, D_SX) = sx
        datos(i, D_NBY) = nby
        datos(i, D_SY) = sy
        datos(i, D_PU) = pu
        CadLinkEtabs.Contar porSeccion, zSec(w)
    Next i

    ' Lo que el usuario escribió en las zapatas que ya estaban en la hoja (por su nudo) se queda: el nombre, la
    ' posición, las medidas y el armado son suyos, no de ETABS. Lo de la columna (forma, lados, f'c, dónde está) y
    ' las reacciones vuelven a salir del modelo.
    Set previos = CreateObject("Scripting.Dictionary")
    ultima = we.Cells(we.Rows.Count, 1 + D_NUDO).End(xlUp).Row
    If ultima >= FILA0 Then
        viejos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
        For i = 1 To ultima - FILA0 + 1
            If Not IsError(viejos(i, D_NUDO)) Then
                clave = UCase(Trim(CStr(viejos(i, D_NUDO))))
                If Len(clave) > 0 And Not previos.Exists(clave) Then previos.Add clave, i
            End If
        Next i
    End If
    suyas = Array(D_ZAP, D_POS, D_B, D_L, D_H, D_NBX, D_SX, D_NBY, D_SY)
    For i = 1 To nZ
        clave = UCase(Trim(CStr(datos(i, D_NUDO))))
        If previos.Exists(clave) Then
            For j = 0 To UBound(suyas)
                datos(i, suyas(j)) = viejos(previos(clave), suyas(j))
            Next j
            ' Y lo que CadLink había escrito en ese renglón, para saber después si esas medidas son suyas o del usuario.
            marcas(i, 1) = we.Cells(FILA0 + previos(clave) - 1, COL_MARCA).Value
            nSuyas = nSuyas + 1
        End If
    Next i

    ' Lo leído antes (y lo calculado) se borra; los encabezados y las fórmulas que lo muestran no.
    If ultima < FILA0 + NFORM - 1 Then ultima = FILA0 + NFORM - 1
    we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).ClearContents
    we.Range(we.Cells(FILA0, COL_CRUDO), we.Cells(ultima, COL_CRUDO + NRES - 1)).ClearContents
    we.Range(we.Cells(FILA0, COL_MARCA), we.Cells(ultima, COL_MARCA)).ClearContents
    we.Range(we.Cells(FILA0, 2), we.Cells(FILA0 + nZ - 1, 1 + NDAT)).Value = datos
    ColumnaDeMarcas we
    we.Range(we.Cells(FILA0, COL_MARCA), we.Cells(FILA0 + nZ - 1, COL_MARCA)).Value = marcas
    If nZ > NFORM Then FormulasDelResumen we, FILA0 + NFORM, FILA0 + nZ - 1
    ultima = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row
    If ultima >= FZA0 Then wf.Range(wf.Cells(FZA0, 2), wf.Cells(ultima, 1 + NFZA)).ClearContents
    If nF > 0 Then wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value = fz
    Nombre("za_etsis").Value = conSismo
    Nombre("za_etfc").Value = fcTexto
    ' El área de impresión de la hoja ETABS, hasta la última zapata (la del libro llega a la primera): así
    ' la memoria y Excel imprimen solo los renglones que hay.
    we.Names.Add Name:="_xlnm.Print_Area", RefersTo:="='" & H_ETB & "'!$A$1:$AD$" & (FILA0 + nZ - 1)

    msg = nZ & IIf(nZ = 1, " zapata leída", " zapatas leídas") & " de ETABS (" & Format(Timer - t0, "0.0") & " s), una por apoyo de columna de concreto:" & vbCrLf & _
          CadLinkEtabs.PorClave(porSeccion) & vbCrLf & "Reacciones: " & nF & " renglones de JointReact en la hoja oculta _FUERZAS."
    falta = Omitidos(muros, losas, sinMarca, otraForma, ilegibles, nGiradas, giradas, nExcentricas, excentricas, nVarias, varias, nSinCol, sinCol)
    If Len(falta) > 0 Then msg = msg & vbCrLf & vbCrLf & falta
    If Len(faltanD) + Len(faltanS) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltanD & faltanS)
    If IsEmpty(srv) Then msg = msg & vbCrLf & vbCrLf & "Ninguna combinación de servicio de la lista existe en el modelo: no se revisan la presión de servicio ni el asentamiento."
    msg = msg & vbCrLf & vbCrLf & "Con sismo, por su definición en ETABS: " & IIf(Len(conSismo) > 0, conSismo, "ninguna") & "."
    If Len(sinSaber) > 0 Then msg = msg & vbCrLf & "No se pudo saber si tienen sismo (se toman con sismo; corríjalo en «Combinaciones con sismo»): " & sinSaber & "."
    msg = msg & vbCrLf & "Factor de las permanentes, el de la carga muerta en ETABS: " & fcTexto & "."
    If Len(fcSinSaber) > 0 Then msg = msg & vbCrLf & "No se pudo saber el de " & fcSinSaber & " (se usa el de NTC-Criterios: 1.1 con sismo; 1.3, o 1.5 en el grupo A, sin él; corríjalo en «FC»)."
    If nSuyas = nZ Then
        msg = msg & vbCrLf & vbCrLf & "El nombre, la posición, las medidas y el armado de " & IIf(nZ = 1, "la zapata", "las " & nZ & " zapatas") & " son los que ya tenía la hoja ETABS (por su nudo)."
    ElseIf nSuyas > 0 Then
        msg = msg & vbCrLf & vbCrLf & "El nombre, la posición, las medidas y el armado de " & nSuyas & IIf(nSuyas = 1, " zapata son los que ya tenía", " zapatas son los que ya tenían") & " la hoja ETABS (por su nudo); " & _
              "los de " & IIf(nZ - nSuyas = 1, "la nueva", "las " & (nZ - nSuyas) & " nuevas") & ", los de la hoja ZAPATA AISLADA (" & CStr(pos) & ", " & _
              Format(Numero(bB), "0.00") & " × " & Format(Numero(bL), "0.00") & " m, h = " & Format(Numero(bH), "0") & " cm)."
    Else
        msg = msg & vbCrLf & vbCrLf & "La posición, las medidas y el armado de cada zapata son los de la hoja ZAPATA AISLADA (" & CStr(pos) & ", " & _
              Format(Numero(bB), "0.00") & " × " & Format(Numero(bL), "0.00") & " m, h = " & Format(Numero(bH), "0") & " cm)."
    End If
    msg = msg & " Cámbielos en cada renglón de la hoja ETABS y pulse «CALCULAR TODAS LAS ZAPATAS»."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Las áreas que llegan a un nudo, separadas por «|» (PointObj.GetConnectivity: las de tipo 5). Si ETABS no
' tiene GetConnectivity, de los nudos de todas las áreas del modelo, que se leen una vez.
Private Function AreasDelNudo(sm As Object, ByVal nudo As String) As String
    Dim n As Long, tipos() As Long, nombres() As String, nums() As Long, ret As Long, i As Long, r As String, leida As Boolean

    If Not gSinConectividad Then
        On Error Resume Next
        ret = -1
        ret = sm.PointObj.GetConnectivity(nudo, n, tipos, nombres, nums)
        leida = (Err.Number = 0 And ret = 0)
        Err.Clear
        On Error GoTo 0
        If leida Then
            For i = 0 To n - 1
                If CLng(tipos(i)) = 5 Then r = r & IIf(Len(r) > 0, "|", "") & nombres(i)
            Next i
            AreasDelNudo = r
            Exit Function
        End If
        gSinConectividad = True
    End If
    If gAreasDeNudo Is Nothing Then LeerAreasDeLosNudos sm
    If gAreasDeNudo.Exists(nudo) Then AreasDelNudo = gAreasDeNudo(nudo)
End Function

' Los nudos de cada área del modelo (AreaObj.GetNameList y GetPoints): nudo -> «área|área».
Private Sub LeerAreasDeLosNudos(sm As Object)
    Dim n As Long, nombres() As String, ret As Long, i As Long, j As Long, np As Long, pts() As String

    Set gAreasDeNudo = CreateObject("Scripting.Dictionary")
    On Error Resume Next
    ret = -1
    ret = sm.AreaObj.GetNameList(n, nombres)
    If Err.Number <> 0 Or ret <> 0 Then n = 0
    Err.Clear
    For i = 0 To n - 1
        np = 0
        ret = -1
        ret = sm.AreaObj.GetPoints(nombres(i), np, pts)
        If Err.Number = 0 And ret = 0 Then
            For j = 0 To np - 1
                If gAreasDeNudo.Exists(pts(j)) Then gAreasDeNudo(pts(j)) = gAreasDeNudo(pts(j)) & "|" & nombres(i) Else gAreasDeNudo.Add pts(j), nombres(i)
            Next j
        End If
        Err.Clear
    Next i
    On Error GoTo 0
End Sub

' Si una sección de área es de muro (GetWall la conoce; GetSlab, la de una losa).
Private Function EsSeccionDeMuro(sm As Object, ByVal sec As String) As Boolean
    Dim wpt As Long, sht As Long, mat As String, esp As Double, color As Long, notas As String, guid As String, ret As Long
    If Len(sec) = 0 Then Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropArea.GetWall(sec, wpt, sht, mat, esp, color, notas, guid)
    EsSeccionDeMuro = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
End Function

' Lo que es una sección de barra para esta lectura: Array(clase, t3, t2, material). Clase 0 sin la marca,
' 1 columna rectangular, 2 circular (t3 es el diámetro), 3 con la marca y de otra forma, 4 sus notas no se
' pudieron leer. Las notas vienen en el «Get» de cada forma, así que primero se pregunta la forma
' (GetTypeOAPI), como ClaseDeSeccion del libro de trabes.
Private Function SeccionDeColumna(sm As Object, ByVal sec As String) As Variant
    Dim tipo As Long, ret As Long, notas As String, leidas As Boolean, clase As Long
    Dim fn As String, mat As String, t3 As Double, t2 As Double, tf As Double, tw As Double, t2b As Double, tfb As Double, tw2 As Double
    Dim col As Long, guid As String, m2 As Boolean, m3 As Boolean, nI As Long, formas() As String, tiposF() As Long, diseno As Long

    If Len(Trim(sec)) = 0 Or UCase(Trim(sec)) = "NONE" Then SeccionDeColumna = Array(0, 0, 0, ""): Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(sec, tipo)
    If Err.Number <> 0 Or ret <> 0 Then tipo = 8
    Err.Clear
    ret = -1
    Select Case tipo
        Case 8: ret = sm.PropFrame.GetRectangle(sec, fn, mat, t3, t2, col, notas, guid)
        Case 9: ret = sm.PropFrame.GetCircle(sec, fn, mat, t3, col, notas, guid)
        Case 1
            ' GetISection es el nombre en la API de ETABS (desde 2015) y en la de SAP2000; GetI, el de las
            ' versiones viejas, solo si ese no está.
            ret = sm.PropFrame.GetISection(sec, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
            If Err.Number <> 0 Then Err.Clear: ret = -1: ret = sm.PropFrame.GetI(sec, fn, mat, t3, t2, tf, tw, t2b, tfb, col, notas, guid)
        Case 2: ret = sm.PropFrame.GetChannel(sec, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 3: ret = sm.PropFrame.GetTee(sec, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 4: ret = sm.PropFrame.GetAngle(sec, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 6: ret = sm.PropFrame.GetTube(sec, fn, mat, t3, t2, tf, tw, col, notas, guid)
        Case 7: ret = sm.PropFrame.GetPipe(sec, fn, mat, t3, tw, col, notas, guid)
        Case 13: ret = sm.PropFrame.GetSDSection(sec, mat, nI, formas, tiposF, diseno, col, notas, guid)
        Case 28: ret = sm.PropFrame.GetConcreteL(sec, fn, mat, t3, t2, tf, tw, tw2, m2, m3, col, notas, guid)
        Case 35: ret = sm.PropFrame.GetConcreteTee(sec, fn, mat, t3, t2, tf, tw, tw2, m3, col, notas, guid)
    End Select
    leidas = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0

    If Not leidas Then
        clase = 4
    ElseIf Not CadLinkEtabs.TieneMarca(notas, MARCA) Then
        clase = 0
    ElseIf tipo = 8 And t3 > 0 And t2 > 0 Then
        clase = 1
    ElseIf tipo = 9 And t3 > 0 Then
        clase = 2
    Else
        clase = 3
    End If
    SeccionDeColumna = Array(clase, t3, t2, mat)
End Function

' La etiqueta de una barra (C12), si no vino en GetLabelNameList.
Private Function EtiquetaDe(sm As Object, ByVal barra As String) As String
    Dim lab As String, piso As String, ret As Long
    On Error Resume Next
    ret = sm.FrameObj.GetLabelFromName(barra, lab, piso)
    Err.Clear
    On Error GoTo 0
    EtiquetaDe = lab
End Function

' El f'c de un material en kg/cm² (GetOConcrete_1 y, en las versiones que no lo tienen, GetOConcrete);
' Empty si ETABS no lo da (se queda el de la hoja ZAPATA AISLADA).
Private Function FcDe(sm As Object, ByVal mat As String) As Variant
    Dim fcv As Double, ligero As Boolean, fcsf As Double, sst As Long, ssh As Long, e1 As Double, e2 As Double, pend As Double, fr As Double, dil As Double, ret As Long
    FcDe = Empty
    If Len(mat) = 0 Then Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropMaterial.GetOConcrete_1(mat, fcv, ligero, fcsf, sst, ssh, e1, e2, pend, fr, dil)
    If Err.Number <> 0 Or ret <> 0 Then
        Err.Clear
        fcv = 0
        ret = -1
        ret = sm.PropMaterial.GetOConcrete(mat, fcv, ligero, fcsf, sst, ssh, e1, e2, fr, dil)
    End If
    If Err.Number = 0 And ret = 0 And fcv > 0 Then FcDe = Round(fcv, 1)
    Err.Clear
    On Error GoTo 0
End Function

' El factor de las permanentes de una combinación por su definición en ETABS: el de su carga muerta (un
' caso cuyo patrón es Dead o Super Dead), en ella o en las combinaciones que la forman multiplicado por el
' factor de cada una; el mayor si hay varios. -1 si no se pudo saber.
Private Function FactorDePermanentes(sm As Object, ByVal combo As String, ByVal nivel As Long) As Double
    Dim n As Long, tipos() As Long, nombres() As String, sf() As Double, ret As Long, i As Long, f As Double, r As Double, esCombo As Boolean

    r = -1
    If nivel > 12 Then FactorDePermanentes = -1: Exit Function     ' una combinación que se contiene a sí misma
    On Error Resume Next
    ret = -1
    ret = sm.RespCombo.GetCaseList(combo, n, tipos, nombres, sf)
    esCombo = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    If Not esCombo Then
        If EsPermanente(sm, combo) = 1 Then FactorDePermanentes = 1 Else FactorDePermanentes = -1
        Exit Function
    End If
    For i = 0 To n - 1
        If CLng(tipos(i)) = 1 Then
            f = FactorDePermanentes(sm, nombres(i), nivel + 1)
            If f > 0 Then f = f * sf(i)
        ElseIf EsPermanente(sm, nombres(i)) = 1 Then
            f = sf(i)
        Else
            f = -1
        End If
        If f > r Then r = f
    Next i
    FactorDePermanentes = r
End Function

' Si un caso es de cargas permanentes: 1 si su patrón (el del mismo nombre) o alguno de los que carga
' (StaticLinear.GetLoads) es de carga muerta (Dead, 1, o Super Dead, 2); 0 si no; -1 si no se sabe.
Private Function EsPermanente(sm As Object, ByVal caso As String) As Long
    Dim tp As Long, ret As Long, n As Long, tipos() As String, nombres() As String, sf() As Double, i As Long

    On Error Resume Next
    ret = -1
    ret = sm.LoadPatterns.GetLoadType(caso, tp)
    If Err.Number = 0 And ret = 0 Then
        If tp = 1 Or tp = 2 Then EsPermanente = 1 Else EsPermanente = 0
        Err.Clear
        Exit Function
    End If
    Err.Clear
    ret = -1
    ret = sm.LoadCases.StaticLinear.GetLoads(caso, n, tipos, nombres, sf)
    If Err.Number <> 0 Or ret <> 0 Then Err.Clear: EsPermanente = -1: Exit Function
    For i = 0 To n - 1
        If UCase(Trim(tipos(i))) = "LOAD" Then
            ret = -1
            ret = sm.LoadPatterns.GetLoadType(nombres(i), tp)
            If Err.Number = 0 And ret = 0 And (tp = 1 Or tp = 2) Then Err.Clear: EsPermanente = 1: Exit Function
            Err.Clear
        End If
    Next i
    EsPermanente = 0
End Function

' Lo que no se leyó, contado y con nombre: no se omite nada callado.
Private Function Omitidos(muros As Object, losas As Object, sinMarca As Object, otraForma As Object, ilegibles As Object, ByVal nGiradas As Long, ByVal giradas As String, _
                          ByVal nExcentricas As Long, ByVal excentricas As String, ByVal nVarias As Long, ByVal varias As String, ByVal nSinCol As Long, ByVal sinCol As String) As String
    Dim r As String, n As Long
    If muros.Count > 0 Then
        n = CadLinkEtabs.Total(muros)
        r = r & "  · " & n & IIf(n = 1, " apoyo de muro", " apoyos de muros") & " (" & CadLinkEtabs.PorClave(muros) & "): no son de zapata aislada, van en zapata corrida o losa de cimentación." & vbCrLf
    End If
    If losas.Count > 0 Then
        n = CadLinkEtabs.Total(losas)
        r = r & "  · " & n & IIf(n = 1, " apoyo al que llega", " apoyos a los que llega") & " una losa u otra área que no es muro (nudos " & Nudos(losas) & "): no son de zapata aislada (una losa de cimentación en el modelo)." & vbCrLf
    End If
    If sinMarca.Count > 0 Then
        n = CadLinkEtabs.Total(sinMarca)
        r = r & "  · " & n & IIf(n = 1, " apoyo con una columna", " apoyos con columnas") & " sin «" & MARCA & "» en las notas de su sección (" & CadLinkEtabs.PorClave(sinMarca) & "): no son de concreto o les falta la marca." & vbCrLf
    End If
    If otraForma.Count > 0 Then
        n = CadLinkEtabs.Total(otraForma)
        r = r & "  · " & n & IIf(n = 1, " columna", " columnas") & " con la marca y de otra forma (" & CadLinkEtabs.PorClave(otraForma) & "): la hoja ZAPATA AISLADA es para columnas rectangulares o circulares." & vbCrLf
    End If
    If ilegibles.Count > 0 Then
        n = CadLinkEtabs.Total(ilegibles)
        r = r & "  · " & n & IIf(n = 1, " columna", " columnas") & " cuya sección no se pudo leer (" & CadLinkEtabs.PorClave(ilegibles) & ")." & vbCrLf
    End If
    If nGiradas > 0 Then
        r = r & "  · " & nGiradas & IIf(nGiradas = 1, " columna girada", " columnas giradas") & ": " & giradas & Mas(nGiradas) & ". La hoja ZAPATA AISLADA no resuelve columnas giradas." & vbCrLf
    End If
    If nExcentricas > 0 Then
        r = r & "  · " & nExcentricas & IIf(nExcentricas = 1, " columna", " columnas") & " con su punto de inserción fuera del nudo (otro punto cardinal o desplazamientos): " & excentricas & Mas(nExcentricas) & _
            ". La reacción del nudo no es la del centro de la columna; póngala en el centroide (Assign > Frame > Insertion Point) o calcule esa zapata a mano." & vbCrLf
    End If
    If nVarias > 0 Then
        r = r & "  · " & nVarias & IIf(nVarias = 1, " apoyo", " apoyos") & " donde arrancan dos columnas o más (nudos " & varias & Mas(nVarias) & ")." & vbCrLf
    End If
    If nSinCol > 0 Then
        r = r & "  · " & nSinCol & IIf(nSinCol = 1, " apoyo", " apoyos") & " sin columna ni muro (nudos " & sinCol & Mas(nSinCol) & ")." & vbCrLf
    End If
    If Len(r) > 0 Then Omitidos = "No se leyeron:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(r)
End Function

' «1, 2, 5 y 3 más»: las claves de un diccionario de cuentas, hasta MAX_NOMBRES.
Private Function Nudos(d As Object) As String
    Dim k As Variant, i As Long, r As String
    For Each k In d.Keys
        i = i + 1
        If i <= MAX_NOMBRES Then r = r & IIf(i > 1, ", ", "") & CStr(k)
    Next k
    Nudos = r & Mas(i)
End Function

Private Function Mas(ByVal n As Long) As String
    If n > MAX_NOMBRES Then Mas = " y " & (n - MAX_NOMBRES) & " más"
End Function

' Las fórmulas que muestran el resumen (V:AD) en los renglones que no las traen (más de NFORM zapatas).
Private Sub FormulasDelResumen(ws As Object, ByVal desde As Long, ByVal hasta As Long)
    Dim f As Long, j As Long, crudo As String
    For f = desde To hasta
        For j = 0 To NRES - 1
            crudo = ws.Cells(f, COL_CRUDO + j).Address(False, False)
            ws.Cells(f, COL_RES + j).Formula = "=IF(" & crudo & "="""",""""," & crudo & ")"
        Next j
    Next f
End Sub

'========================================================================== CALCULAR TODAS
Public Sub CalcularTodasLasZapatas()
    Dim we As Object, wf As Object, wz As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long
    Dim datos As Variant, fzas As Variant, nF As Long, porNudo As Object, sismo As Object, fcs As Object, revisiones As Variant, r As Variant
    Dim cumplen As Long, noCumplen As Long, noCalc As Long, cuales As String, sinCalc As String, lista As String, partes As Variant, clave As String
    Dim grupoA As Boolean, quien As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    Set wz = ThisWorkbook.Worksheets(H_ZAP)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 1 + D_NUDO).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene zapatas. Pulse «LEER DE ETABS TODAS LAS ZAPATAS».", vbExclamation
        Exit Sub
    End If

    ' Las reacciones de cada apoyo (por su nudo), de un jalón.
    Set porNudo = CreateObject("Scripting.Dictionary")
    nF = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row - FZA0 + 1
    If nF > 0 Then
        fzas = wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value
        For i = 1 To nF
            clave = UCase(Trim(CStr(fzas(i, F_NUDO))))
            If porNudo.Exists(clave) Then porNudo(clave) = porNudo(clave) & "," & i Else porNudo.Add clave, CStr(i)
        Next i
    End If

    ' Las combinaciones con sismo y el factor de las permanentes de cada una: los de la hoja ETABS (los
    ' escribe la lectura y el usuario los puede corregir).
    Set sismo = CreateObject("Scripting.Dictionary")
    partes = Split(CStr(Nombre("za_etsis").Value), ",")
    For i = 0 To UBound(partes)
        clave = CadLinkEtabs.SinEspacios(CStr(partes(i)))
        If Len(clave) > 0 And Not sismo.Exists(clave) Then sismo.Add clave, True
    Next i
    Set fcs = FactoresDeLaHoja(CStr(Nombre("za_etfc").Value))
    grupoA = (UCase(Trim(CStr(Nombre("za_etgrupo").Value))) = "A")

    ' Lo que tienen ZAPATA AISLADA y COMBINACIONES ahora: es lo que vuelve al final y lo que usa una zapata
    ' que no trae un dato (una B vacía se queda con la de la hoja, no con la de la zapata anterior).
    CadLinkEtabs.Guardar Array(Nombre("za_nombre"), Nombre("za_forma"), Nombre("za_cx"), Nombre("za_cy"), Nombre("za_fcc"), Nombre("za_pos"), _
                               Nombre("za_B"), Nombre("za_L"), Nombre("za_h"), Nombre("za_nbx"), Nombre("za_sx"), Nombre("za_nby"), Nombre("za_sy"), _
                               Nombre("za_cd_nombre").Resize(NDIS, 9), Nombre("za_cs_nombre").Resize(NSER, 6))
    revisiones = CadLinkEtabs.RevisionesDe(wz)

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        If Len(Trim(CStr(datos(i, D_NUDO)))) > 0 Then
            r = UnaZapata(datos, i, fzas, porNudo, sismo, fcs, grupoA, wz, revisiones)
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).Value = r
            quien = Trim(CStr(datos(i, D_ZAP)))
            If Len(quien) = 0 Then quien = "nudo " & Trim(CStr(datos(i, D_NUDO)))
            Select Case r(R_EST)
                Case "CUMPLE"
                    cumplen = cumplen + 1
                Case "NO CUMPLE"
                    noCumplen = noCumplen + 1
                    If noCumplen <= MAX_NOMBRES Then cuales = cuales & IIf(noCumplen > 1, " · ", "") & quien
                Case Else
                    noCalc = noCalc + 1
                    If noCalc <= MAX_NOMBRES Then sinCalc = sinCalc & IIf(noCalc > 1, vbCrLf, "") & "  " & quien & ": " & r(R_LIS)
            End Select
        Else
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).ClearContents
        End If
        If i Mod 5 = 0 Then Application.StatusBar = "Calculando la zapata " & i & " de " & n & "…"
    Next i

    ' ZAPATA AISLADA y COMBINACIONES, como estaban antes de calcular.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If cumplen + noCumplen + noCalc = 0 Then MsgBox "La hoja ETABS no tiene zapatas con nudo (columna D).", vbExclamation: Exit Sub
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " zapata calculada", " zapatas calculadas") & " con las hojas ZAPATA AISLADA y COMBINACIONES (" & _
            Format(Timer - t0, "0.0") & " s): " & cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & Mas(noCumplen)
    If noCalc > 0 Then lista = lista & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada zapata está en la hoja ETABS, columnas V a AD; ZAPATA AISLADA y COMBINACIONES quedaron como estaban."
    MsgBox lista, IIf(noCumplen + noCalc > 0, vbExclamation, vbInformation)
End Sub

' Una zapata de la hoja ETABS por ZAPATA AISLADA y COMBINACIONES: el resumen de AF a AN (R_EST a R_LIS). Si
' no se puede calcular, «NO SE CALCULÓ» y por qué (en la columna de lo que no cumple).
Private Function UnaZapata(datos As Variant, ByVal i As Long, fzas As Variant, porNudo As Object, sismo As Object, fcs As Object, ByVal grupoA As Boolean, _
                           wz As Object, revisiones As Variant) As Variant
    Dim r(0 To 8) As Variant, clave As String, filas As Variant, d As Variant, s As Variant, nd As Long, ns As Long, pases As Long, pase As Long
    Dim pos As String, cenX As Boolean, cenY As Boolean, estado As String, lista As String, malas As Variant, k As Long, x As Variant, malo As String
    Dim dct As Double, q As Variant, rr As Variant, pz As Double, dv As Double, df As Double, gob As Double, gobTxt As String, v As Double

    clave = UCase(Trim(CStr(datos(i, D_NUDO))))
    If Not porNudo.Exists(clave) Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "no tiene reacciones en la hoja _FUERZAS (vuelva a leer de ETABS)": UnaZapata = r: Exit Function
    End If
    malo = NoPositivas(datos, i)
    If Len(malo) > 0 Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "medidas que no son positivas: " & malo: UnaZapata = r: Exit Function
    End If
    filas = Split(porNudo(clave), ",")

    ' Los datos de la zapata; su posición dice en qué dirección no está centrada la columna (ahí cuentan los
    ' dos signos de una combinación de varios valores).
    PonerZapata datos, i
    pos = UCase(Trim(CStr(Nombre("za_pos").Value)))
    cenX = (InStr(pos, "X") = 0 And Numero(Nombre("za_x0").Value) = 0)
    cenY = (InStr(pos, "Y") = 0 And Numero(Nombre("za_y0").Value) = 0)
    d = Demandas(fzas, filas, "diseño", sismo, fcs, grupoA, cenX, cenY, nd)
    s = Demandas(fzas, filas, "servicio", sismo, fcs, grupoA, cenX, cenY, ns)
    If nd = 0 Then
        DevolverDatos
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "no tiene reacciones de diseño en la hoja _FUERZAS (vuelva a leer de ETABS)": UnaZapata = r: Exit Function
    End If

    ' Todas en un cálculo si caben en COMBINACIONES; si no, en tandas de 12 de diseño y 6 de servicio.
    pases = -Int(-nd / NDIS)
    If -Int(-ns / NSER) > pases Then pases = -Int(-ns / NSER)
    dct = -1: pz = -1: dv = -1: df = -1: gob = -1
    For pase = 0 To pases - 1
        PonerCombinaciones d, pase * NDIS + 1, Menor(nd, (pase + 1) * NDIS), s, pase * NSER + 1, Menor(ns, (pase + 1) * NSER)
        x = Nombre("za_estado").Value
        If IsError(x) Then
            estado = "NO CUMPLE"
            lista = Unir(lista, "estado global (la fórmula da error)")
        ElseIf CStr(x) <> "CUMPLE" Then
            estado = "NO CUMPLE"
        End If
        malas = Split(CadLinkEtabs.NoCumplen(wz, revisiones), " · ")
        For k = 0 To UBound(malas)
            If Len(malas(k)) > 0 Then lista = Unir(lista, CStr(malas(k)))
        Next k
        ' El terreno: la capacidad de carga con el área efectiva o, con presión admisible, la presión de servicio.
        If Numero(Nombre("za_permite").Value) = 1 Then
            v = DC("za_rv_cap")
            If v > dct Then dct = v: q = Valor("za_cap_q"): rr = Valor("za_cap_r")
        Else
            v = DC("za_rv_adm")
            If v > dct Then dct = v: q = Valor("za_srv_qmax"): rr = Valor("za_qa")
        End If
        pz = Mayor(pz, DC("za_rv_pz"))
        dv = Mayor(dv, Mayor(DC("za_rv_vx"), DC("za_rv_vy")))
        df = Mayor(df, Mayor(DC("za_rv_fx"), DC("za_rv_fy")))
        LaQueGobierna gob, gobTxt
    Next pase

    If Len(estado) = 0 And Len(lista) = 0 Then r(R_EST) = "CUMPLE" Else r(R_EST) = "NO CUMPLE"
    If dct >= 0 Then r(R_Q) = q: r(R_R) = rr: r(R_DCT) = dct
    If pz >= 0 Then r(R_PZ) = pz
    If dv >= 0 Then r(R_V) = dv
    If df >= 0 Then r(R_F) = df
    ' La que gobierna, con su D/C y sin «(NO CUMPLE)»: eso ya lo dice el resultado (y la vista de la hoja contaría el
    ' renglón dos veces).
    If gob >= 0 Then r(R_GOB) = "D/C = " & Format(IIf(gob > 999, 999, gob), "0.00") & " · " & gobTxt
    r(R_LIS) = lista
    UnaZapata = r
End Function

' Las medidas de un renglón que se escribieron y no son positivas (cx, cy, B, L, h, s): no se calcula con ellas.
Private Function NoPositivas(datos As Variant, ByVal i As Long) As String
    Dim cols As Variant, nombres As Variant, k As Long, v As Variant, r As String
    cols = Array(D_CX, D_CY, D_B, D_L, D_H, D_SX, D_SY)
    nombres = Array("cx", "cy", "B", "L", "h", "sx", "sy")
    For k = 0 To UBound(cols)
        v = datos(i, cols(k))
        If Not IsEmpty(v) And Not IsError(v) Then
            If IsNumeric(v) And Len(Trim(CStr(v))) > 0 Then
                If CDbl(v) <= 0 Then r = r & IIf(Len(r) > 0, ", ", "") & nombres(k)
            End If
        End If
    Next k
    NoPositivas = r
End Function

' Los datos del renglón en ZAPATA AISLADA. Uno vacío se queda con lo que tenía la hoja antes de calcular.
Private Sub PonerZapata(datos As Variant, ByVal i As Long)
    PonerTexto "za_nombre", K_NOMBRE, datos(i, D_ZAP), False
    PonerTexto "za_forma", K_FORMA, datos(i, D_FORMA), True
    Poner "za_cx", K_CX, datos(i, D_CX)
    Poner "za_cy", K_CY, datos(i, D_CY)
    Poner "za_fcc", K_FCC, datos(i, D_FCC)
    PonerTexto "za_pos", K_POS, datos(i, D_POS), False
    Poner "za_B", K_B, datos(i, D_B)
    Poner "za_L", K_L, datos(i, D_L)
    Poner "za_h", K_H, datos(i, D_H)
    Poner "za_nbx", K_NBX, datos(i, D_NBX)
    Poner "za_sx", K_SX, datos(i, D_SX)
    Poner "za_nby", K_NBY, datos(i, D_NBY)
    Poner "za_sy", K_SY, datos(i, D_SY)
End Sub

' Los datos de la hoja, como estaban (una zapata que no se calcula no deja los suyos).
Private Sub DevolverDatos()
    Dim k As Long
    For k = K_NOMBRE To K_SY
        CadLinkEtabs.DevolverCelda k
    Next k
End Sub

Private Sub Poner(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant)
    If IsError(v) Then
        CadLinkEtabs.DevolverCelda k
    ElseIf IsNumeric(v) And Not IsEmpty(v) And VarType(v) <> vbString Then
        Nombre(nombreDefinido).Value = CDbl(v)
    ElseIf VarType(v) = vbString And IsNumeric(v) Then
        Nombre(nombreDefinido).Value = CDbl(v)
    Else
        CadLinkEtabs.DevolverCelda k
    End If
End Sub

Private Sub PonerTexto(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant, ByVal mayusculas As Boolean)
    Dim t As String
    If Not IsError(v) And Not IsEmpty(v) Then t = Trim(CStr(v))
    If Len(t) = 0 Then
        CadLinkEtabs.DevolverCelda k
    ElseIf mayusculas Then
        Nombre(nombreDefinido).Value = UCase(t)
    Else
        Nombre(nombreDefinido).Value = t
    End If
End Sub

' Las demandas de una zapata, de sus renglones de _FUERZAS de un tipo («diseño» o «servicio»), en el orden de
' la hoja: Array(nombre, «SI»/«NO», FC, P, Mx, My, Vx, Vy), en t y t·m con la convención de COMBINACIONES. Una
' combinación con un renglón entra tal cual (P = F3, Mx = M1, My = −M2, Vx = −F1, Vy = −F2); con varios, con la
' mayor y la menor P, cada una con los mayores |Mx|, |My|, |Vx| y |Vy| y los dos signos en la dirección en que la
' columna no está centrada (Vx con el signo de My y Vy con el de Mx: así el cortante aumenta el momento del fondo).
' En «n», cuántas son.
Private Function Demandas(fzas As Variant, filas As Variant, ByVal tipo As String, sismo As Object, fcs As Object, ByVal grupoA As Boolean, _
                          ByVal cenX As Boolean, ByVal cenY As Boolean, ByRef n As Long) As Variant
    Dim d() As Variant, vistas As String, k As Long, j As Long, f As Long, g As Long, combo As String, nr As Long
    Dim pmx As Double, pmn As Double, mx As Double, my As Double, vx As Double, vy As Double, s As String, fc As Double, esSismo As Boolean
    Dim ps As Variant, sxs As Variant, sys As Variant, a As Long, b As Long, c As Long, etiqueta As String, ultimoP As Long

    ReDim d(1 To 8 * (UBound(filas) + 1) + 1)
    n = 0
    vistas = "|"
    For k = 0 To UBound(filas)
        f = CLng(filas(k))
        combo = CStr(fzas(f, F_COMB))
        If LCase(Trim(CStr(fzas(f, F_TIPO)))) = tipo And InStr(vistas, "|" & combo & "|") = 0 Then
            vistas = vistas & combo & "|"
            esSismo = sismo.Exists(CadLinkEtabs.SinEspacios(combo))
            s = IIf(esSismo, "SI", "NO")
            fc = FactorDe(fcs, combo, esSismo, grupoA)
            ' Todos los renglones de esa combinación.
            nr = 0
            For j = 0 To UBound(filas)
                g = CLng(filas(j))
                If CStr(fzas(g, F_COMB)) = combo And LCase(Trim(CStr(fzas(g, F_TIPO)))) = tipo Then
                    If nr = 0 Then
                        pmx = Numero(fzas(g, F_F3)): pmn = pmx
                        mx = Abs(Numero(fzas(g, F_M1))): my = Abs(Numero(fzas(g, F_M2))): vx = Abs(Numero(fzas(g, F_F1))): vy = Abs(Numero(fzas(g, F_F2)))
                    Else
                        If Numero(fzas(g, F_F3)) > pmx Then pmx = Numero(fzas(g, F_F3))
                        If Numero(fzas(g, F_F3)) < pmn Then pmn = Numero(fzas(g, F_F3))
                        If Abs(Numero(fzas(g, F_M1))) > mx Then mx = Abs(Numero(fzas(g, F_M1)))
                        If Abs(Numero(fzas(g, F_M2))) > my Then my = Abs(Numero(fzas(g, F_M2)))
                        If Abs(Numero(fzas(g, F_F1))) > vx Then vx = Abs(Numero(fzas(g, F_F1)))
                        If Abs(Numero(fzas(g, F_F2))) > vy Then vy = Abs(Numero(fzas(g, F_F2)))
                    End If
                    nr = nr + 1
                End If
            Next j
            If nr = 1 Then
                n = n + 1
                d(n) = Array(combo, s, fc, Numero(fzas(f, F_F3)), Numero(fzas(f, F_M1)), -Numero(fzas(f, F_M2)), -Numero(fzas(f, F_F1)), -Numero(fzas(f, F_F2)))
            Else
                ps = Array(pmx, pmn)
                If cenX Then sxs = Array(1) Else sxs = Array(1, -1)
                If cenY Then sys = Array(1) Else sys = Array(1, -1)
                If Abs(pmx - pmn) < 0.0005 Then ultimoP = 0 Else ultimoP = 1
                For a = 0 To ultimoP
                    For b = 0 To UBound(sys)
                        For c = 0 To UBound(sxs)
                            etiqueta = combo & " (" & IIf(a = 0, "Pmáx", "Pmín")
                            If Not cenY Then etiqueta = etiqueta & ", " & IIf(sys(b) > 0, "+Mx", "−Mx")
                            If Not cenX Then etiqueta = etiqueta & ", " & IIf(sxs(c) > 0, "+My", "−My")
                            etiqueta = etiqueta & ")"
                            n = n + 1
                            d(n) = Array(etiqueta, s, fc, ps(a), sys(b) * mx, sxs(c) * my, sxs(c) * vx, sys(b) * vy)
                        Next c
                    Next b
                Next a
            End If
        End If
    Next k
    Demandas = d
End Function

' Las demandas desde .. hasta en COMBINACIONES (los demás renglones, vacíos): las de diseño con su nombre, si tienen
' sismo, el factor de las permanentes, P, Mx, My, Vx y Vy (la P con FC = 0.9 queda vacía), y las de servicio con su
' nombre, P, Mx, My, Vx y Vy.
Private Sub PonerCombinaciones(d As Variant, ByVal d1 As Long, ByVal d2 As Long, s As Variant, ByVal s1 As Long, ByVal s2 As Long)
    Dim a() As Variant, b() As Variant, k As Long, j As Long
    ReDim a(1 To NDIS, 1 To 9)
    For k = 1 To NDIS
        For j = 1 To 9
            a(k, j) = Empty
        Next j
        If d1 + k - 1 <= d2 Then
            For j = 0 To 7
                a(k, j + 1) = d(d1 + k - 1)(j)
            Next j
        End If
    Next k
    Nombre("za_cd_nombre").Resize(NDIS, 9).Value = a
    ReDim b(1 To NSER, 1 To 6)
    For k = 1 To NSER
        For j = 1 To 6
            b(k, j) = Empty
        Next j
        If s1 + k - 1 <= s2 Then
            b(k, 1) = s(s1 + k - 1)(0)
            For j = 2 To 6
                b(k, j) = s(s1 + k - 1)(j + 1)
            Next j
        End If
    Next k
    Nombre("za_cs_nombre").Resize(NSER, 6).Value = b
End Sub

' «1.3 CM + 1.5 CVMAX = 1.3, ENVOL X DIN = 1.1»: el factor de las permanentes de cada combinación, por su nombre
' (sin espacios ni mayúsculas).
Private Function FactoresDeLaHoja(ByVal texto As String) As Object
    Dim d As Object, partes As Variant, i As Long, p As Long, nom As String, v As String
    Set d = CreateObject("Scripting.Dictionary")
    partes = Split(texto, ",")
    For i = 0 To UBound(partes)
        p = InStrRev(CStr(partes(i)), "=")
        If p > 1 Then
            nom = CadLinkEtabs.SinEspacios(Left(CStr(partes(i)), p - 1))
            v = Trim(Mid(CStr(partes(i)), p + 1))
            If Len(nom) > 0 And IsNumeric(v) Then
                If Not d.Exists(nom) Then d.Add nom, CDbl(v)
            End If
        End If
    Next i
    Set FactoresDeLaHoja = d
End Function

' El factor de las permanentes de una combinación: el de la hoja ETABS o, si no está, el de NTC-Criterios
' (1.1 con sismo; 1.3, o 1.5 en el grupo A, sin él).
Private Function FactorDe(fcs As Object, ByVal combo As String, ByVal esSismo As Boolean, ByVal grupoA As Boolean) As Double
    Dim clave As String
    clave = CadLinkEtabs.SinEspacios(combo)
    If fcs.Exists(clave) Then
        FactorDe = fcs(clave)
    ElseIf esSismo Then
        FactorDe = 1.1
    ElseIf grupoA Then
        FactorDe = 1.5
    Else
        FactorDe = 1.3
    End If
End Function

' La revisión de mayor D/C de la hoja (la lista de _AUX que usa «Revisión que gobierna»: sin las N/A ni los
' avisos), si es mayor que la de las tandas anteriores.
Private Sub LaQueGobierna(ByRef gob As Double, ByRef gobTxt As String)
    Dim dcs As Variant, revs As Variant, k As Long
    dcs = Nombre("za_gob_dc").Value
    revs = Nombre("za_gob_rev").Value
    For k = LBound(dcs, 1) To UBound(dcs, 1)
        If Not IsError(dcs(k, 1)) Then
            If IsNumeric(dcs(k, 1)) And Not IsEmpty(dcs(k, 1)) Then
                If CDbl(dcs(k, 1)) >= 0 And CDbl(dcs(k, 1)) > gob Then
                    gob = CDbl(dcs(k, 1))
                    gobTxt = Replace(CStr(revs(k, 1)), "Revisión: ", "")
                End If
            End If
        End If
    Next k
End Sub

' La D/C de una revisión (su celda C), o -1 si no aplica (N/A en la D, «—» en la C) o da error.
Private Function DC(ByVal n As String) As Double
    Dim c As Object, v As Variant, e As Variant
    DC = -1
    Set c = Nombre(n)
    v = c.Value
    e = c.Offset(0, 1).Value
    If IsError(v) Or IsError(e) Then Exit Function
    If UCase(Trim(CStr(e))) = "N/A" Then Exit Function
    If IsNumeric(v) And Not IsEmpty(v) And VarType(v) <> vbString Then
        DC = CDbl(v)
        If DC > 999 Then DC = 999
    End If
End Function

' Un resultado de la hoja que es número, o Empty.
Private Function Valor(ByVal n As String) As Variant
    Dim v As Variant
    v = Nombre(n).Value
    Valor = Empty
    If Not IsError(v) And Not IsEmpty(v) Then
        If IsNumeric(v) And VarType(v) <> vbString Then Valor = CDbl(v)
    End If
End Function

Private Function Mayor(ByVal a As Double, ByVal b As Double) As Double
    If a > b Then Mayor = a Else Mayor = b
End Function

Private Function Menor(ByVal a As Long, ByVal b As Long) As Long
    If a < b Then Menor = a Else Menor = b
End Function

' Lo que no cumple de varias tandas, sin repetir.
Private Function Unir(ByVal lista As String, ByVal uno As String) As String
    If InStr(" · " & lista & " · ", " · " & uno & " · ") > 0 Then Unir = lista: Exit Function
    Unir = lista & IIf(Len(lista) > 0, " · ", "") & uno
End Function

'========================================================================== PROPONER TODAS
Public Sub ProponerTodasLasZapatas()
    Dim we As Object, wf As Object, wz As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long, fila As Long
    Dim datos As Variant, fzas As Variant, nF As Long, porNudo As Object, sismo As Object, fcs As Object, revisiones As Variant, r As Variant
    Dim partes As Variant, clave As String, grupoA As Boolean, quien As String, motor As Object, res As Object, deLaHoja As String
    Dim escritas As String, motivo As String, propuesta As Boolean, prop(1 To 1, 1 To 7) As Variant, k As Long
    Dim nProp As Long, propCumplen As Long, propNo As Long, nManual As Long, nSin As Long, otrasCumplen As Long, otrasNo As Long, noCalc As Long
    Dim cualesNo As String, manuales As String, sinPropuesta As String, sinCalc As String, msg As String, nMayor As Long, mayores As String
    Dim vol As Double, volProp As Double, nVol As Long, v As Double

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    Set wz = ThisWorkbook.Worksheets(H_ZAP)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se propuso nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 1 + D_NUDO).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene zapatas. Pulse «LEER DE ETABS TODAS LAS ZAPATAS».", vbExclamation
        Exit Sub
    End If

    ' El dimensionamiento automático de CadLink (CadLink.Diseno). Solo existe en CadLink: en Excel este módulo no está.
    On Error Resume Next
    Set motor = CreateObject("CadLink.Diseno")
    Err.Clear
    On Error GoTo 0
    If motor Is Nothing Then MsgBox "«PROPONER LAS ZAPATAS» necesita el motor de diseño de CadLink: púlselo en CadLink.", vbExclamation: Exit Sub

    ' Las reacciones de cada apoyo (por su nudo), las combinaciones con sismo, el factor de las permanentes y el grupo: lo mismo
    ' que usa CALCULAR.
    Set porNudo = CreateObject("Scripting.Dictionary")
    nF = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row - FZA0 + 1
    If nF > 0 Then
        fzas = wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value
        For i = 1 To nF
            clave = UCase(Trim(CStr(fzas(i, F_NUDO))))
            If porNudo.Exists(clave) Then porNudo(clave) = porNudo(clave) & "," & i Else porNudo.Add clave, CStr(i)
        Next i
    End If
    Set sismo = CreateObject("Scripting.Dictionary")
    partes = Split(CStr(Nombre("za_etsis").Value), ",")
    For i = 0 To UBound(partes)
        clave = CadLinkEtabs.SinEspacios(CStr(partes(i)))
        If Len(clave) > 0 And Not sismo.Exists(clave) Then sismo.Add clave, True
    Next i
    Set fcs = FactoresDeLaHoja(CStr(Nombre("za_etfc").Value))
    grupoA = (UCase(Trim(CStr(Nombre("za_etgrupo").Value))) = "A")

    ' Lo que escribe la lectura en un renglón nuevo (las medidas y el armado de la hoja ZAPATA AISLADA, ahora), para los renglones
    ' que no tienen la marca de lo que escribió CadLink; y lo que tienen ZAPATA AISLADA y COMBINACIONES, que vuelve al final.
    deLaHoja = FirmaDe(Nombre("za_B").Value, Nombre("za_L").Value, Nombre("za_h").Value, Nombre("za_sx").Value, Nombre("za_sy").Value)
    CadLinkEtabs.Guardar Array(Nombre("za_nombre"), Nombre("za_forma"), Nombre("za_cx"), Nombre("za_cy"), Nombre("za_fcc"), Nombre("za_pos"), _
                               Nombre("za_B"), Nombre("za_L"), Nombre("za_h"), Nombre("za_nbx"), Nombre("za_sx"), Nombre("za_nby"), Nombre("za_sy"), _
                               Nombre("za_cd_nombre").Resize(NDIS, 9), Nombre("za_cs_nombre").Resize(NSER, 6))
    revisiones = CadLinkEtabs.RevisionesDe(wz)
    ColumnaDeMarcas we

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        fila = FILA0 + i - 1
        If Len(Trim(CStr(datos(i, D_NUDO)))) > 0 Then
            quien = Trim(CStr(datos(i, D_ZAP)))
            If Len(quien) = 0 Then quien = "nudo " & Trim(CStr(datos(i, D_NUDO)))
            propuesta = False
            motivo = ""
            escritas = DelUsuario(datos, i, we.Cells(fila, COL_MARCA).Value, deLaHoja)
            If Len(escritas) = 0 Then
                motivo = UnaPropuesta(motor, datos, i, fzas, porNudo, sismo, fcs, grupoA, wz, res)
                If Len(motivo) = 0 Then
                    ' B, L, h y la parrilla inferior en el renglón (M a S) y lo que escribió CadLink en la columna oculta.
                    prop(1, 1) = res("B"): prop(1, 2) = res("L"): prop(1, 3) = res("h")
                    prop(1, 4) = res("VarillaX"): prop(1, 5) = res("SepX"): prop(1, 6) = res("VarillaY"): prop(1, 7) = res("SepY")
                    we.Range(we.Cells(fila, 1 + D_B), we.Cells(fila, 1 + D_SY)).Value = prop
                    For k = 1 To 7
                        datos(i, D_B + k - 1) = prop(1, k)
                    Next k
                    we.Cells(fila, COL_MARCA).Value = FirmaDe(prop(1, 1), prop(1, 2), prop(1, 3), prop(1, 5), prop(1, 7))
                    propuesta = True
                    nProp = nProp + 1
                    ' Con la varilla del renglón no había zapata que cumpliera: va una mayor de la lista de la hoja.
                    If Len(CStr(res("Aviso"))) > 0 Then
                        nMayor = nMayor + 1
                        If nMayor <= MAX_NOMBRES Then mayores = mayores & IIf(nMayor > 1, vbCrLf, "") & "  " & quien & ": " & res("Aviso")
                    End If
                End If
            End If

            ' Y se calcula con la hoja, como en CALCULAR: la propuesta y también la que no se propuso, con lo que tiene.
            r = UnaZapata(datos, i, fzas, porNudo, sismo, fcs, grupoA, wz, revisiones)
            we.Range(we.Cells(fila, COL_CRUDO), we.Cells(fila, COL_CRUDO + NRES - 1)).Value = r
            If r(R_EST) = "CUMPLE" Or r(R_EST) = "NO CUMPLE" Then
                ' El volumen con las medidas que usó la hoja (las del renglón o, si falta una, la de ZAPATA AISLADA).
                v = Numero(Nombre("za_B").Value) * Numero(Nombre("za_L").Value) * Numero(Nombre("za_h").Value) / 100
                vol = vol + v
                nVol = nVol + 1
                If propuesta Then
                    volProp = volProp + v
                    If r(R_EST) = "CUMPLE" Then
                        propCumplen = propCumplen + 1
                    Else
                        propNo = propNo + 1
                        If propNo <= MAX_NOMBRES Then cualesNo = cualesNo & IIf(propNo > 1, vbCrLf, "") & "  " & quien & ": " & r(R_LIS)
                    End If
                Else
                    If r(R_EST) = "CUMPLE" Then otrasCumplen = otrasCumplen + 1 Else otrasNo = otrasNo + 1
                    ' La que no se propuso, por qué y cómo quedó con lo suyo.
                    If Len(escritas) > 0 Then
                        nManual = nManual + 1
                        If nManual <= MAX_NOMBRES Then manuales = manuales & IIf(nManual > 1, vbCrLf, "") & "  " & quien & " (" & escritas & "): " & r(R_EST)
                    Else
                        nSin = nSin + 1
                        If nSin <= MAX_NOMBRES Then sinPropuesta = sinPropuesta & IIf(nSin > 1, vbCrLf, "") & "  " & quien & ": " & motivo & " (como estaba: " & r(R_EST) & ")"
                    End If
                End If
            Else
                ' Sin reacciones o con una medida que no es positiva: ni se propone ni se calcula.
                noCalc = noCalc + 1
                If noCalc <= MAX_NOMBRES Then sinCalc = sinCalc & IIf(noCalc > 1, vbCrLf, "") & "  " & quien & ": " & r(R_LIS)
            End If
        Else
            we.Range(we.Cells(fila, COL_CRUDO), we.Cells(fila, COL_CRUDO + NRES - 1)).ClearContents
        End If
        If i Mod 5 = 0 Then Application.StatusBar = "Proponiendo la zapata " & i & " de " & n & "…"
    Next i

    ' ZAPATA AISLADA y COMBINACIONES, como estaban.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If nProp + nManual + nSin + noCalc = 0 Then MsgBox "La hoja ETABS no tiene zapatas con nudo (columna D).", vbExclamation: Exit Sub
    If nProp > 0 Then
        msg = nProp & IIf(nProp = 1, " zapata propuesta", " zapatas propuestas") & " con el dimensionamiento automático de CadLink y " & IIf(nProp = 1, "calculada", "calculadas") & _
              " con las hojas ZAPATA AISLADA y COMBINACIONES (" & Format(Timer - t0, "0.0") & " s): " & propCumplen & " " & IIf(propCumplen = 1, "cumple", "cumplen") & _
              " con la hoja y " & propNo & " no."
    Else
        msg = "No se propuso ninguna zapata (" & Format(Timer - t0, "0.0") & " s)."
    End If
    If propNo > 0 Then msg = msg & vbCrLf & vbCrLf & "Propuestas que no cumplen con la hoja:" & vbCrLf & cualesNo & Mas(propNo)
    If nMayor > 0 Then msg = msg & vbCrLf & vbCrLf & "Con una varilla mayor que la del renglón:" & vbCrLf & mayores & Mas(nMayor)
    If nManual > 0 Then
        msg = msg & vbCrLf & vbCrLf & "No se " & IIf(nManual = 1, "cambió 1 zapata", "cambiaron " & nManual & " zapatas") & " con medidas escritas a mano (se " & _
              IIf(nManual = 1, "calculó", "calcularon") & " con las suyas; para que se proponga una, borre su B, L y h):" & vbCrLf & manuales & Mas(nManual)
    End If
    If nSin > 0 Then msg = msg & vbCrLf & vbCrLf & "No se propusieron (se quedaron como estaban y se calcularon así):" & vbCrLf & sinPropuesta & Mas(nSin)
    If noCalc > 0 Then msg = msg & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    If nManual + nSin > 0 And otrasCumplen + otrasNo > 0 Then
        msg = msg & vbCrLf & vbCrLf & "De las que no se propusieron, " & otrasCumplen & " " & IIf(otrasCumplen = 1, "cumple", "cumplen") & " con la hoja y " & otrasNo & " no."
    End If
    If nVol > 0 Then
        msg = msg & vbCrLf & vbCrLf & "Volumen de concreto de " & IIf(nVol = 1, "la zapata calculada", "las " & nVol & " zapatas calculadas") & ": " & Format(vol, "0.00") & " m³"
        If nProp > 0 And nProp < nVol Then msg = msg & " (" & IIf(nProp = 1, "la propuesta", "las " & nProp & " propuestas") & ": " & Format(volProp, "0.00") & " m³)"
        msg = msg & "."
    End If
    msg = msg & vbCrLf & vbCrLf & "B, L, h y la parrilla inferior de cada zapata están en la hoja ETABS (columnas M a S) y su resumen en V a AD; ZAPATA AISLADA y COMBINACIONES quedaron como estaban."
    MsgBox msg, IIf(propNo + nSin + noCalc > 0, vbExclamation, vbInformation)
End Sub

' Una zapata de la hoja ETABS por el dimensionamiento automático: sus datos en ZAPATA AISLADA (como CALCULAR) y todas sus demandas
' de una vez (las mismas que CALCULAR pone en COMBINACIONES, sin tandas: el motor no tiene renglones). La propuesta queda en «res».
' Vacío si hay propuesta; si no, por qué.
Private Function UnaPropuesta(motor As Object, datos As Variant, ByVal i As Long, fzas As Variant, porNudo As Object, sismo As Object, fcs As Object, _
                              ByVal grupoA As Boolean, wz As Object, ByRef res As Object) As String
    Dim clave As String, filas As Variant, d As Variant, s As Variant, nd As Long, ns As Long, pos As String, cenX As Boolean, cenY As Boolean, malo As String

    clave = UCase(Trim(CStr(datos(i, D_NUDO))))
    If Not porNudo.Exists(clave) Then UnaPropuesta = "no tiene reacciones en la hoja _FUERZAS (vuelva a leer de ETABS)": Exit Function
    malo = NoPositivas(datos, i)
    If Len(malo) > 0 Then UnaPropuesta = "medidas que no son positivas: " & malo: Exit Function
    filas = Split(porNudo(clave), ",")
    PonerZapata datos, i
    pos = UCase(Trim(CStr(Nombre("za_pos").Value)))
    cenX = (InStr(pos, "X") = 0 And Numero(Nombre("za_x0").Value) = 0)
    cenY = (InStr(pos, "Y") = 0 And Numero(Nombre("za_y0").Value) = 0)
    d = Demandas(fzas, filas, "diseño", sismo, fcs, grupoA, cenX, cenY, nd)
    s = Demandas(fzas, filas, "servicio", sismo, fcs, grupoA, cenX, cenY, ns)
    If nd = 0 Then UnaPropuesta = "no tiene reacciones de diseño en la hoja _FUERZAS (vuelva a leer de ETABS)": Exit Function
    Set res = motor.ProponerZapataAislada(wz, d, s)
    If Not res("Propuesta") Then UnaPropuesta = res("Motivo")
End Function

' Qué medidas de un renglón escribió el usuario: las de B, L, h, sx y sy que no están vacías y no son lo que escribió CadLink (su
' marca en la columna oculta AO; sin marca, lo que escribe la lectura: lo de la hoja ZAPATA AISLADA). Vacío si ninguna, y también si
' B, L y h están vacías: el renglón no tiene medidas y se propone.
Private Function DelUsuario(datos As Variant, ByVal i As Long, ByVal suMarca As Variant, ByVal deLaHoja As String) As String
    Dim cols As Variant, nombres As Variant, trozos As Variant, k As Long, v As Variant, r As String, t As String

    If EsVacia(datos(i, D_B)) And EsVacia(datos(i, D_L)) And EsVacia(datos(i, D_H)) Then Exit Function
    If Not IsError(suMarca) Then t = Trim(CStr(suMarca))
    trozos = Split(t, "|")
    If UBound(trozos) <> 4 Then trozos = Split(deLaHoja, "|")
    cols = Array(D_B, D_L, D_H, D_SX, D_SY)
    nombres = Array("B", "L", "h", "sx", "sy")
    For k = 0 To 4
        v = datos(i, cols(k))
        If Not EsVacia(v) Then
            If ParteDeFirma(v) <> CStr(trozos(k)) Then r = r & IIf(Len(r) > 0, ", ", "") & nombres(k)
        End If
    Next k
    DelUsuario = r
End Function

' B, L, h, sx y sy como los escribe CadLink en la columna oculta AO: «2.3|2.5|60|15|17.5» (cada número con cuatro decimales a lo
' más y el punto decimal siempre; uno vacío, vacío).
Private Function FirmaDe(ByVal b As Variant, ByVal l As Variant, ByVal h As Variant, ByVal sepX As Variant, ByVal sepY As Variant) As String
    FirmaDe = ParteDeFirma(b) & "|" & ParteDeFirma(l) & "|" & ParteDeFirma(h) & "|" & ParteDeFirma(sepX) & "|" & ParteDeFirma(sepY)
End Function

Private Function ParteDeFirma(ByVal v As Variant) As String
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If IsNumeric(v) And Len(Trim(CStr(v))) > 0 Then
        ParteDeFirma = Trim(Str(Round(CDbl(v), 4)))
    Else
        ParteDeFirma = Trim(CStr(v))
    End If
End Function

Private Function EsVacia(ByVal v As Variant) As Boolean
    If IsError(v) Then Exit Function
    EsVacia = (Len(Trim(CStr(v))) = 0)
End Function

' La columna oculta AO con lo que escribió CadLink. Un libro de antes no la tiene: se le pone su encabezado, oculta, como en la
' plantilla.
Private Sub ColumnaDeMarcas(we As Object)
    If Len(Trim(CStr(we.Cells(ENC, COL_MARCA).Value))) = 0 Then
        we.Cells(ENC, COL_MARCA).Value = ENC_MARCA
        we.Columns(COL_MARCA).ColumnWidth = 0
    End If
End Sub

'========================================================================== APOYO
' El rango de un nombre definido del libro (resuelve en la hoja que diga el nombre).
Private Function Nombre(ByVal n As String) As Object
    Set Nombre = ThisWorkbook.Worksheets(H_ZAP).Range(n)
End Function

' Un número de la hoja (un texto que es número también); 0 si no lo es o da error.
Private Function Numero(ByVal v As Variant) As Double
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If IsNumeric(v) Then Numero = CDbl(v)
End Function

' Que las hojas ETABS y _FUERZAS sean las que conoce este módulo: sus encabezados. Vacío si sí; si no, qué celda
' no dice lo que debería (una hoja cambiada no recibe renglones en otro lugar).
Private Function HojasConocidas(we As Object, wf As Object) As String
    Dim lugares As Variant, textos As Variant, i As Long, t As String
    lugares = Array("B15", "C15", "D15", "E15", "H15", "I15", "J15", "K15", "L15", "M15", "O15", "P15", "S15", "T15", "V15", "Y15", "AC15", "AD15", "AF15", "AN15")
    textos = Array("Zapata", "Columna", "Nudo", "Piso", "Forma", "cx (cm)", "cy (cm)", "f'c de la columna (kg/cm²)", "Posición", "B (m)", "h (cm)", "Varilla en x (#)", "sy (cm)", _
                   "Pu máx (t)", "Resultado", "D/C terreno", "Revisión que gobierna", "Revisiones que no cumplen", "Resultado", "Revisiones que no cumplen")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(we.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
    ' La columna oculta AO (lo que escribió CadLink en cada renglón): un libro de antes no la tiene y se le pone (ColumnaDeMarcas);
    ' con otro encabezado, la hoja es otra.
    t = Trim(CStr(we.Cells(ENC, COL_MARCA).Value))
    If Len(t) > 0 And t <> ENC_MARCA Then HojasConocidas = "en AO15 dice «" & t & "» y se esperaba «" & ENC_MARCA & "»": Exit Function
    lugares = Array("B4", "C4", "D4", "E4", "F4", "H4", "I4", "K4")
    textos = Array("Nudo", "Combinación", "Tipo", "Paso", "F1 (t)", "F3 (t)", "M1 (t·m)", "M3 (t·m)")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(wf.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & H_FZA & "!" & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
End Function
