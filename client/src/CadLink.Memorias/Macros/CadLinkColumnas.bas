Attribute VB_Name = "CadLinkColumnas"
'==========================================================================================
' CadLinkColumnas  -  todas las columnas de concreto del modelo de ETABS, de un jalón
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA, con CadLinkEtabs (lo que comparten los libros que leen de ETABS), a «COLUMNAS DE
' CONCRETO - NTC 2023», un .xlsx sin macros que se reconoce por sus hojas COLUMNA, COMBINACIONES, ETABS
' y _FUERZAS y por los nombres definidos que se usan aquí (no por el nombre del archivo), y lo corre con
' su intérprete. El libro guardado y el que sale con «Exportar a Excel» siguen sin macros; en Excel la
' hoja ETABS se ve con lo leído y lo calculado, sin estos botones. El archivo va en UTF-8: nunca pasa por
' el editor de VBA. Es la misma receta que CadLinkMuros (MUROS DE CONCRETO ARMADO - NTC 2023).
'
'   LeerTodasLasColumnasDeConcreto (hoja ETABS)
'       Un renglón por cada barra vertical (frame) del modelo abierto cuya sección diga «COLUMNA DE
'       CONCRETO» en sus notas (Define > Section Properties > Frame Sections > la sección > Notes), sin
'       distinguir mayúsculas, acentos ni espacios de más: cada columna en su piso. De cada una:
'         - b y h, en los ejes del motor de CadLink (EnsambleDeColumnas): b en x, sobre el eje local 2
'           (t3 de ETABS), y h en y, sobre el 3 (t2);
'         - L, de nudo a nudo, y la altura libre H: L menos el peralte de la trabe más peraltada que
'           llega a su nudo de arriba (la H de la NTC, hasta la cara inferior de la viga más peraltada);
'         - el f'c de su material;
'         - si es de planta baja (nada abajo y arranca en un apoyo o en la cota más baja de las columnas,
'           6.4.4.4.2.4, 7.4.4.2.2, 8.4.5.1.1) y si arranca en el tercio inferior de la estructura
'           (6.4.4.4.2.3), como el motor;
'         - el armado de su sección si en ETABS es para revisar («Reinforcement to be Checked»,
'           PropFrame.GetRebarColumn): la varilla, las barras en cada cara (con las esquinas), el
'           recubrimiento libre al estribo, el estribo (también la grapa: ETABS da una varilla para los dos)
'           y las ramas en x y en y (con las dos del estribo). Si es para diseñar, o no se entiende, la
'           varilla, las barras y el recubrimiento se quedan vacíos: el armado de la hoja COLUMNA;
'         - los mayores Pu, Mux y Muy, para dar una idea de cada columna.
'       Sus fuerzas, los renglones de FrameForce de las combinaciones de la lista de la hoja en sus dos
'       extremos (la primera y la última estación; abajo es el de menor cota), van a la hoja oculta
'       _FUERZAS, y las combinaciones que tienen sismo por su definición en ETABS, a «Combinaciones con
'       sismo». Todo en kgf-cm; al terminar ETABS se queda con sus unidades y con lo que tenía
'       seleccionado para la salida. Del piso más alto al más bajo y en cada piso por etiqueta (C2 antes
'       que C10). Lo que no se lee se cuenta y se dice (sin la marca, circulares, de otra forma, notas que
'       no se leen, barras marcadas que no son verticales, sin resultados).
'       Lo que ETABS no da va también en el renglón, para cambiarlo columna por columna: los estribos (el
'       estribo, la grapa y las ramas si la sección no es para revisar; so, s, lo y fyt) y la esbeltez (si es
'       restringida, k y Fas para Mx y para My). En una columna nueva se llenan con lo de COLUMNA, salvo lo,
'       que es la que pide la norma para esa columna (co_loreq de COLUMNA con los datos del renglón: el mayor
'       de H/6, la mayor dimensión y 60 cm, y H/2 en planta baja) redondeada hacia arriba a 5 cm, y so y s,
'       que si los de COLUMNA pasan del máximo que pide la norma para esa columna (co_somax y co_scmax: b/4,
'       6db u 8db, 16db, 48 veces el estribo…) son ese máximo redondeado hacia abajo a 0.5 cm. Una columna
'       que ya estaba en la hoja (por su etiqueta y su piso) se queda con lo que tenga su renglón en lo que
'       ETABS no da (también el armado y el f'c, si ETABS no los da), salvo lo, so y s que llenó la lectura
'       anterior y nadie cambió: esos siguen al modelo; lo vacío se llena como en una nueva. De dónde salió
'       cada dato va en la columna oculta BB (AG la muestra).
'   CalcularTodasLasColumnas (hoja ETABS)
'       Cada renglón pasa por COLUMNA (b, h, H, f'c, planta baja, tercio inferior, el armado, los estribos y
'       la esbeltez; un dato vacío se queda con el de COLUMNA) y COMBINACIONES, como EnsambleDeColumnas.
'       Combinaciones del motor: Pu = −P, Mux = −M2, Muy = M3, Vux = V2 y Vuy = V3, cada combinación con sus
'       dos extremos; una de un valor por estación, tal cual (Pu la de abajo; Vux y Vuy, los mayores de los
'       dos extremos); una de varios valores (una envolvente, un espectro: «Max» y «Min» en el mismo
'       extremo), como las ocho esquinas de la caja de P, Mux y Muy (los signos más desfavorables, NTC-Sismo
'       2.5), en los dos extremos con el mismo juego de signos. Toda la flexión se toma como lateral (Ms de 3.3.5.2.5: lo
'       amplifica Fas en una columna no restringida, del lado seguro: desde una combinación ya sumada no se
'       separa). Si no caben en los 24 renglones de COMBINACIONES, van en tandas con las de menor y mayor
'       Pu con sismo y la de mayor Pu en cada una, y se junta lo peor. Se calcula con el motor de CadLink y
'       el resumen se escribe en las columnas ocultas AS a BA de la hoja ETABS (las de AI a AQ lo muestran):
'       si cumple, la D/C de flexocompresión (Bresler) y la de cortante con la combinación que gobierna cada
'       una, la esbeltez (estable o inestable), el confinamiento que pide la norma (lo y so), la revisión
'       de mayor D/C y las que no cumplen. Lo que no va en el renglón (la ductilidad, el grupo, el fy, la
'       separación en el nudo y en el traslape, si los momentos ya son de segundo orden, βds…) es lo de
'       COLUMNA para todas. Al final COLUMNA y COMBINACIONES quedan como estaban.
'
'   Las constantes de abajo son los renglones y columnas de las hojas ETABS y _FUERZAS que escribe
'   tools/hojas_ntc/columnas.py (ETB_* y FZA_*); antes de escribir se revisan sus encabezados
'   (HojasConocidas), para no escribir en una hoja que cambió.
'==========================================================================================
Option Explicit

Private Const H_ETB As String = "ETABS"
Private Const H_FZA As String = "_FUERZAS"
Private Const H_COL As String = "COLUMNA"
Private Const FILA0 As Long = 15          ' primera columna (ETB_PRIMERA); el encabezado va en el 14
Private Const NDAT As Long = 31           ' columnas de datos de una columna: B..AF
Private Const COL_NOTA As Long = 33       ' AG: de dónde salió cada dato (una fórmula que lee la oculta)
Private Const COL_NOTA_CRUDO As Long = 54 ' BB: de dónde salió cada dato, como lo escribe la lectura (oculta)
Private Const COL_RES As Long = 35        ' AI: el resumen que se ve (fórmulas que leen el oculto)
Private Const COL_CRUDO As Long = 45      ' AS: el resumen que escribe CALCULAR (columnas ocultas)
Private Const NRES As Long = 9            ' columnas del resumen: AI..AQ y AS..BA
Private Const NFORM As Long = 1000        ' columnas con fórmula en AI:AQ en el libro (ETB_N)
Private Const FZA0 As Long = 5            ' primer renglón de _FUERZAS (el encabezado va en el 4)
Private Const NFZA As Long = 11           ' columnas de _FUERZAS: B..L
Private Const NCOMB As Long = 24          ' renglones de COMBINACIONES
Private Const MARCA As String = "COLUMNA DE CONCRETO"
Private Const MAX_NOMBRES As Long = 30    ' cuántos nombres caben en un cuadro antes de decir «y N más»
Private Const DESPLOME As Double = 1#     ' cm en planta: una barra vertical (BarraDelModelo.DesplomeDeColumna)
Private Const DESNIVEL As Double = 5#     ' cm de desnivel: una barra horizontal, una trabe (BarraDelModelo.DesnivelDeViga)
Private Const TOL_COTA As Double = 10#    ' cm: la misma cota (OpcionesDeEnsamble.ToleranciaDeCota)
Private Const MISMA_ESTACION As Double = 0.5   ' cm: la misma estación (CombinacionesDelModelo.MismaEstacion)
Private Const PASO_LO As Double = 5#      ' cm: lo se redondea hacia arriba a 5 cm
Private Const PASO_S As Double = 0.5      ' cm: so y s, cuando van con el máximo de la norma, hacia abajo a 0.5 cm
Private Const HOLGURA As Double = 0.000001     ' la de Revision del motor y de las revisiones de la hoja (relativa)
' Las varillas de las listas de COLUMNA (columnas.py: VARILLAS y ESTRIBOS).
Private Const VARILLAS As String = "|#3|#4|#5|#6|#8|#10|#12|"
Private Const ESTRIBOS As String = "|#2.5|#3|#4|#5|"

' Las columnas de un renglón de la hoja ETABS (desde 1, de B a AF): lo que sale del modelo (de B a K y de AD a AF),
' el armado (de L a S: del modelo si en ETABS es para revisar) y lo demás de los estribos y la esbeltez (de T a AC: el
' modelo no lo da). De dónde salió cada dato va aparte, en BB (AG lo muestra).
Private Const D_COL As Long = 1
Private Const D_PISO As Long = 2
Private Const D_SEC As Long = 3
Private Const D_B As Long = 4
Private Const D_H As Long = 5
Private Const D_L As Long = 6
Private Const D_HL As Long = 7
Private Const D_FC As Long = 8
Private Const D_PB As Long = 9
Private Const D_TER As Long = 10
Private Const D_VAR As Long = 11
Private Const D_NB As Long = 12
Private Const D_NH As Long = 13
Private Const D_REC As Long = 14
Private Const D_EST As Long = 15
Private Const D_GRA As Long = 16
Private Const D_RX As Long = 17
Private Const D_RY As Long = 18
Private Const D_SO As Long = 19
Private Const D_S As Long = 20
Private Const D_LO As Long = 21
Private Const D_FYT As Long = 22
Private Const D_RESX As Long = 23
Private Const D_KX As Long = 24
Private Const D_FASX As Long = 25
Private Const D_RESY As Long = 26
Private Const D_KY As Long = 27
Private Const D_FASY As Long = 28
Private Const D_PU As Long = 29
Private Const D_MX As Long = 30
Private Const D_MY As Long = 31

' Las columnas del resumen (desde 0, de AS a BA y de AI a AQ): el resultado, la D/C de flexocompresión y su
' combinación, V/VR y su combinación, la esbeltez, el confinamiento, la revisión que gobierna y lo que no
' cumple (o por qué no se calculó), al final porque es largo.
Private Const R_EST As Long = 0
Private Const R_DC As Long = 1
Private Const R_DCC As Long = 2
Private Const R_DV As Long = 3
Private Const R_DVC As Long = 4
Private Const R_ESB As Long = 5
Private Const R_CONF As Long = 6
Private Const R_GOB As Long = 7
Private Const R_LIS As Long = 8

' Los datos que un renglón le pone a COLUMNA (en el orden de GuardarColumna, el de CadLinkEtabs.Guardar).
Private Const N_B As Long = 1
Private Const N_H As Long = 2
Private Const N_ALT As Long = 3
Private Const N_FC As Long = 4
Private Const N_PB As Long = 5
Private Const N_TER As Long = 6
Private Const N_VESQ As Long = 7
Private Const N_VX As Long = 8
Private Const N_VY As Long = 9
Private Const N_NX As Long = 10
Private Const N_NY As Long = 11
Private Const N_VE As Long = 12
Private Const N_VG As Long = 13
Private Const N_GX As Long = 14
Private Const N_GY As Long = 15
Private Const N_REC As Long = 16
Private Const N_SO As Long = 17
Private Const N_S As Long = 18
Private Const N_LO As Long = 19
Private Const N_FYT As Long = 20
Private Const N_RESX As Long = 21
Private Const N_KX As Long = 22
Private Const N_FASX As Long = 23
Private Const N_RESY As Long = 24
Private Const N_KY As Long = 25
Private Const N_FASY As Long = 26

' Lo que se lee de ETABS, un elemento por columna (LeerTodasLasColumnasDeConcreto).
Private cNom() As String, cEtq() As String, cPiso() As String, cSec() As String, cMat() As String, cPtB() As String, cPtT() As String
Private cB() As Double, cH() As Double, cZb() As Double, cZt() As Double, cAbajoI() As Boolean, cHl() As Double
Private cFc() As Variant, cPB() As String, cTer() As String, cArm() As Variant, cEstado() As String
Private cDesde() As Long, cCuantos() As Long, cN As Long

' Sus fuerzas en los dos extremos, en el orden en que van a _FUERZAS (las de cada columna juntas).
Private fCol() As Long, fCombo() As String, fExt() As Long, fPaso() As String, fP() As Double, fV2() As Double, fV3() As Double
Private fT() As Double, fM2() As Double, fM3() As Double, fN As Long

'========================================================================== LEER DE ETABS
Public Sub LeerTodasLasColumnasDeConcreto()
    Dim sm As Object, t0 As Double, faltan As String, cmb As Variant, prev As Long, ok As Boolean, msg As String, falta As String
    Dim we As Object, wf As Object, ret As Long, i As Long, j As Long, k As Long, w As Long, s As Long
    Dim n As Long, nom() As String, sec() As String, pis() As String, pt1() As String, pt2() As String
    Dim x1() As Double, y1() As Double, z1() As Double, x2() As Double, y2() As Double, z2() As Double
    Dim ang() As Double, dx1() As Double, dx2() As Double, dy1() As Double, dy2() As Double, dz1() As Double, dz2() As Double, card() As Long
    Dim nL As Long, nomL() As String, etqL() As String, pisL() As String, etiquetas As Object, et As String, ps As String, leida As Boolean
    Dim secs As Object, info As Variant, clase As Long, tipo() As Long, enPlanta As Double
    Dim sinMarca As Object, circulares As Object, noRect As Object, ilegibles As Object, noVert As String, nNoVert As Long
    Dim zMin As Double, zMax As Double, hayVert As Boolean, topes As Object, peraltes As Object, apoyos As Object
    Dim fcs As Object, sinFc As Object, fcv As Double, ligero As Boolean, fcsf As Double, sst As Long, ssh As Long, e1 As Double, e2 As Double, pend As Double, fr As Double, dil As Double
    Dim armados As Object, deEtabs As Object, deLaHoja As Object, conSismo As String, sinSaber As String
    Dim grupo As String, nG As Long, grupos() As String, nJ As Long, jObj() As String, jElm() As String, jCaso() As String, jPaso() As String, jNum() As Double
    Dim jF1() As Double, jF2() As Double, jF3() As Double, jM1() As Double, jM2() As Double, jM3() As Double
    Dim nR As Long, rObj() As String, rSta() As Double, rElm() As String, rElmSta() As Double, rCaso() As String, rPaso() As String, rNum() As Double
    Dim rP() As Double, rV2() As Double, rV3() As Double, rT() As Double, rM2() As Double, rM3() As Double
    Dim sMin As Double, sMax As Double, hay As Boolean, ext As Long, posicion As Long
    Dim noLeidos As String, sinRes As String, nSinRes As Long
    Dim pisoZ As Object, claves() As String, orden() As Long, nW As Long, datos() As Variant, fz() As Variant, nF As Long, porSeccion As Object, ultima As Long
    Dim razon() As String, notas() As String, nYa As Long, nNorma As Long, aMano As String, nAMano As Long, nArmado As Long

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se leyó nada.", vbExclamation: Exit Sub

    Set sm = CadLinkEtabs.SapModel()
    If sm Is Nothing Then Exit Sub
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en ETABS.", vbExclamation: Exit Sub
    cmb = CadLinkEtabs.DeLaLista(sm, CStr(Nombre("co_etcomb").Value), faltan)
    If IsEmpty(cmb) Then MsgBox "Ninguna combinación de la lista («Combinaciones que se usan») existe en el modelo:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan), vbExclamation: Exit Sub

    ' Todo en kgf-cm; las unidades del modelo y su selección para la salida regresan pase lo que pase
    ' (Restaurar).
    prev = CadLinkEtabs.PonerKgfCm(sm)
    CadLinkEtabs.GuardarSalida sm
    On Error GoTo Falla

    ' 1. Todos los frames de un jalón: nombre, sección, piso, sus nudos y sus coordenadas.
    ret = sm.FrameObj.GetAllFrames(n, nom, sec, pis, pt1, pt2, x1, y1, z1, x2, y2, z2, ang, dx1, dx2, dy1, dy2, dz1, dz2, card)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de frames (FrameObj.GetAllFrames)"

    ' Las etiquetas («C3»), de un jalón; si ETABS no las da así, se piden una por una (solo las de las
    ' columnas que se leen, más abajo).
    Set etiquetas = CreateObject("Scripting.Dictionary")
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetLabelNameList(nL, nomL, etqL, pisL)
    leida = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo Falla
    If leida Then
        For i = 0 To nL - 1
            If Not etiquetas.Exists(nomL(i)) Then etiquetas.Add nomL(i), etqL(i)
        Next i
    End If

    ' 2. Qué es cada frame por su geometría (como BarraDelModelo.Tipo): 1 vertical (±1 cm en planta),
    ' 2 horizontal (±5 cm de desnivel), 0 lo demás. Las barras verticales con sección dan la cota más baja y
    ' la más alta de las columnas (planta baja y tercio inferior) y los nudos donde termina una (lo que tiene
    ' algo abajo no es de planta baja); las horizontales, el peralte de las trabes en cada nudo (la H).
    Set secs = CreateObject("Scripting.Dictionary")
    Set topes = CreateObject("Scripting.Dictionary")
    Set peraltes = CreateObject("Scripting.Dictionary")
    If n > 0 Then ReDim tipo(0 To n - 1)
    For i = 0 To n - 1
        enPlanta = Sqr((x2(i) - x1(i)) ^ 2 + (y2(i) - y1(i)) ^ 2)
        If enPlanta <= DESPLOME And Abs(z2(i) - z1(i)) > DESNIVEL Then
            tipo(i) = 1
        ElseIf Abs(z2(i) - z1(i)) <= DESNIVEL Then
            tipo(i) = 2
        End If
        If Len(Trim(sec(i))) = 0 Or UCase(Trim(sec(i))) = "NONE" Then
            ' Los frames sin sección (los de ayuda del modelo) no son nada: ni se preguntan.
            tipo(i) = -1
        ElseIf Not secs.Exists(sec(i)) Then
            secs.Add sec(i), DeSeccion(sm, sec(i))
        End If
        If tipo(i) = 1 Then
            If z1(i) <= z2(i) Then
                If Not topes.Exists(pt2(i)) Then topes.Add pt2(i), 1
                If Not hayVert Or z1(i) < zMin Then zMin = z1(i)
                If Not hayVert Or z2(i) > zMax Then zMax = z2(i)
            Else
                If Not topes.Exists(pt1(i)) Then topes.Add pt1(i), 1
                If Not hayVert Or z2(i) < zMin Then zMin = z2(i)
                If Not hayVert Or z1(i) > zMax Then zMax = z1(i)
            End If
            hayVert = True
        ElseIf tipo(i) = 2 Then
            info = secs(sec(i))
            If info(1) > 0 Then
                PeraltoEn peraltes, pt1(i), info(1)
                PeraltoEn peraltes, pt2(i), info(1)
            End If
        End If
    Next i

    ' 3. Las columnas: las barras verticales con una sección marcada y rectangular. Lo demás se cuenta: las
    ' verticales sin la marca, circulares, de otra forma o cuyas notas no se leen, y las barras marcadas que
    ' no son verticales.
    Set sinMarca = CreateObject("Scripting.Dictionary")
    Set circulares = CreateObject("Scripting.Dictionary")
    Set noRect = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    cN = 0
    For i = 0 To n - 1
        If tipo(i) >= 0 Then
            info = secs(sec(i))
            clase = info(0)
            If tipo(i) = 1 Then
                Select Case clase
                    Case 0
                        CadLinkEtabs.Contar sinMarca, sec(i)
                    Case 2
                        CadLinkEtabs.Contar circulares, sec(i)
                    Case 3
                        CadLinkEtabs.Contar noRect, sec(i)
                    Case 4
                        CadLinkEtabs.Contar ilegibles, sec(i)
                    Case 1
                        cN = cN + 1
                        Crecer cN
                        cNom(cN) = nom(i): cPiso(cN) = pis(i): cSec(cN) = sec(i): cMat(cN) = info(3)
                        cB(cN) = info(1): cH(cN) = info(2)
                        cAbajoI(cN) = (z1(i) <= z2(i))
                        If cAbajoI(cN) Then
                            cZb(cN) = z1(i): cZt(cN) = z2(i): cPtB(cN) = pt1(i): cPtT(cN) = pt2(i)
                        Else
                            cZb(cN) = z2(i): cZt(cN) = z1(i): cPtB(cN) = pt2(i): cPtT(cN) = pt1(i)
                        End If
                        If etiquetas.Exists(nom(i)) Then cEtq(cN) = etiquetas(nom(i)) Else cEtq(cN) = Etiqueta(sm, nom(i))
                        cEstado(cN) = "ok"
                End Select
            ElseIf clase >= 1 And clase <= 3 Then
                nNoVert = nNoVert + 1
                If nNoVert <= MAX_NOMBRES Then
                    If etiquetas.Exists(nom(i)) Then et = etiquetas(nom(i)) Else et = Etiqueta(sm, nom(i))
                    noVert = noVert & IIf(nNoVert > 1, ", ", "") & et & " (" & pis(i) & ")"
                End If
            End If
        End If
    Next i

    ' 4. De cada columna: el f'c de su material (una vez por material; sin f'c se queda el de COLUMNA), el
    ' armado de su sección (una vez por sección), la planta baja, el tercio inferior y la altura libre.
    Set fcs = CreateObject("Scripting.Dictionary")
    Set sinFc = CreateObject("Scripting.Dictionary")
    Set armados = CreateObject("Scripting.Dictionary")
    For w = 1 To cN
        If Not fcs.Exists(cMat(w)) Then
            fcv = 0
            On Error Resume Next
            ret = -1
            ret = sm.PropMaterial.GetOConcrete_1(cMat(w), fcv, ligero, fcsf, sst, ssh, e1, e2, pend, fr, dil)
            If Err.Number <> 0 Or ret <> 0 Then
                Err.Clear
                fcv = 0
                ret = -1
                ret = sm.PropMaterial.GetOConcrete(cMat(w), fcv, ligero, fcsf, sst, ssh, e1, e2, fr, dil)
            End If
            If Err.Number <> 0 Or ret <> 0 Or fcv <= 0 Then fcv = 0
            Err.Clear
            On Error GoTo Falla
            If fcv > 0 Then fcs.Add cMat(w), Round(fcv, 1) Else fcs.Add cMat(w), Empty
        End If
        cFc(w) = fcs(cMat(w))
        If IsEmpty(cFc(w)) Then CadLinkEtabs.Contar sinFc, cMat(w)
        If Not armados.Exists(cSec(w)) Then armados.Add cSec(w), ArmadoDe(sm, cSec(w))
        cArm(w) = armados(cSec(w))
        If topes.Exists(cPtB(w)) Then cPB(w) = "NO" Else cPB(w) = "pendiente"
        If cZb(w) < zMin + (zMax - zMin) / 3 - 0.000001 Then cTer(w) = "SI" Else cTer(w) = "NO"
        If peraltes.Exists(cPtT(w)) Then cHl(w) = cZt(w) - cZb(w) - peraltes(cPtT(w)) Else cHl(w) = cZt(w) - cZb(w)
        If cHl(w) < 0 Then cHl(w) = 0
    Next w

    ' 5. Cuáles combinaciones tienen sismo, por su definición en ETABS.
    For i = LBound(cmb) To UBound(cmb)
        s = CadLinkEtabs.TieneSismo(sm, CStr(cmb(i)))
        If s <> 0 Then conSismo = conSismo & IIf(Len(conSismo) > 0, ", ", "") & CStr(cmb(i))
        If s = -1 Then sinSaber = sinSaber & IIf(Len(sinSaber) > 0, ", ", "") & CStr(cmb(i))
    Next i

    ' 6. Las fuerzas en las combinaciones de la lista: los apoyos (los nudos con reacción, para la planta
    ' baja) de un jalón y, de cada columna, sus renglones de FrameForce en sus dos extremos.
    k = CadLinkEtabs.SeleccionarSalida(sm, cmb)
    If k = 0 Then Err.Raise 1004, , "ETABS no aceptó las combinaciones de la lista para la salida (Results.Setup)"
    Set apoyos = CreateObject("Scripting.Dictionary")
    grupo = "All"
    On Error Resume Next
    ret = -1
    ret = sm.GroupDef.GetNameList(nG, grupos)
    If Err.Number = 0 And ret = 0 Then
        For i = 0 To nG - 1
            If UCase(Trim(grupos(i))) = "ALL" Then grupo = grupos(i)
        Next i
    End If
    Err.Clear
    ret = -1
    ret = sm.Results.JointReact(grupo, 2, nJ, jObj, jElm, jCaso, jPaso, jNum, jF1, jF2, jF3, jM1, jM2, jM3)
    If Err.Number = 0 And ret = 0 Then
        For i = 0 To nJ - 1
            If Not apoyos.Exists(jObj(i)) Then apoyos.Add jObj(i), 1
        Next i
    End If
    Err.Clear
    On Error GoTo Falla
    For w = 1 To cN
        If cPB(w) = "pendiente" Then
            If apoyos.Exists(cPtB(w)) Or cZb(w) <= zMin + TOL_COTA Then cPB(w) = "SI" Else cPB(w) = "NO"
        End If
    Next w

    fN = 0
    For w = 1 To cN
        cDesde(w) = fN + 1
        cCuantos(w) = 0
        nR = 0
        ret = sm.Results.FrameForce(cNom(w), 0, nR, rObj, rSta, rElm, rElmSta, rCaso, rPaso, rNum, rP, rV2, rV3, rT, rM2, rM3)
        If ret <> 0 Then nR = 0
        ' Los dos extremos: la primera y la última estación de los renglones de la lista.
        hay = False
        For i = 0 To nR - 1
            If PosicionEn(cmb, rCaso(i)) >= 0 Then
                If Not hay Or rSta(i) < sMin Then sMin = rSta(i)
                If Not hay Or rSta(i) > sMax Then sMax = rSta(i)
                hay = True
            End If
        Next i
        If Not hay Then
            cEstado(w) = "sin resultados"
        ElseIf sMax - sMin <= MISMA_ESTACION Then
            cEstado(w) = "sin resultados"
        Else
            ' Por combinación de la lista, abajo y luego arriba, cada uno en el orden de ETABS.
            For k = LBound(cmb) To UBound(cmb)
                For ext = 0 To 1
                    For i = 0 To nR - 1
                        If rCaso(i) = CStr(cmb(k)) Then
                            ' La estación de abajo: la primera si el nudo I es el de abajo; si no, la última.
                            If (Abs(rSta(i) - sMin) <= MISMA_ESTACION And (cAbajoI(w) = (ext = 0))) Or (Abs(rSta(i) - sMax) <= MISMA_ESTACION And (cAbajoI(w) = (ext = 1))) Then
                                fN = fN + 1
                                CrecerF fN
                                fCol(fN) = w: fCombo(fN) = rCaso(i): fExt(fN) = ext: fPaso(fN) = Trim(rPaso(i))
                                fP(fN) = rP(i): fV2(fN) = rV2(i): fV3(fN) = rV3(i): fT(fN) = rT(i): fM2(fN) = rM2(i): fM3(fN) = rM3(i)
                                cCuantos(w) = cCuantos(w) + 1
                            End If
                        End If
                    Next i
                Next ext
            Next k
            If cCuantos(w) = 0 Then cEstado(w) = "sin resultados"
        End If
    Next w
    ok = True

Restaurar:
    On Error Resume Next
    CadLinkEtabs.DevolverSalida sm
    CadLinkEtabs.DevolverUnidades sm, prev
    Err.Clear
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de ETABS (" & msg & ")." & vbCrLf & "ETABS se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    ' Las columnas que se escriben, ordenadas: del piso más alto al más bajo (la elevación del piso es la de la
    ' punta más alta de sus columnas) y en cada piso por etiqueta.
    Set pisoZ = CreateObject("Scripting.Dictionary")
    For w = 1 To cN
        If cEstado(w) = "ok" Then
            nW = nW + 1
            If Not pisoZ.Exists(cPiso(w)) Then
                pisoZ.Add cPiso(w), cZt(w)
            ElseIf cZt(w) > pisoZ(cPiso(w)) Then
                pisoZ(cPiso(w)) = cZt(w)
            End If
        Else
            nSinRes = nSinRes + 1
            If nSinRes <= MAX_NOMBRES Then sinRes = sinRes & IIf(nSinRes > 1, ", ", "") & cEtq(w) & " (" & cPiso(w) & ")"
        End If
    Next w

    If nW = 0 Then
        msg = "No se leyó ninguna columna: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If circulares.Count = 0 And noRect.Count = 0 And ilegibles.Count = 0 And nNoVert = 0 And nSinRes = 0 Then
            ' Ninguna sección de columna tiene la marca: se dice dónde se marca.
            msg = msg & "Ninguna barra vertical tiene una sección que diga «" & MARCA & "» en sus notas. Márquelas en ETABS: " & _
                  "Define > Section Properties > Frame Sections > la sección > Modify/Show Property > Notes > «" & MARCA & "»."
            If sinMarca.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Barras verticales sin la marca (por sección): " & CadLinkEtabs.PorClave(sinMarca) & "."
        Else
            msg = msg & Omitidos(sinMarca, circulares, noRect, ilegibles, nNoVert, noVert, nSinRes, sinRes)
        End If
        If Len(faltan) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan)
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    ReDim claves(1 To nW): ReDim orden(1 To nW)
    k = 0
    For w = 1 To cN
        If cEstado(w) = "ok" Then
            k = k + 1
            claves(k) = Format(1000000000# - pisoZ(cPiso(w)), "0000000000.000") & "|" & UCase(cPiso(w)) & "|" & CadLinkEtabs.ClaveNatural(cEtq(w)) & "|" & CadLinkEtabs.ClaveNatural(cNom(w))
            orden(k) = w
        End If
    Next w
    CadLinkEtabs.Ordenar claves, orden, nW

    ' Los renglones de la hoja ETABS y de _FUERZAS, en ese orden.
    For i = 1 To nW
        nF = nF + cCuantos(orden(i))
    Next i
    ReDim datos(1 To nW, 1 To NDAT)
    ReDim fz(1 To nF, 1 To NFZA)
    ReDim razon(1 To nW)
    Set porSeccion = CreateObject("Scripting.Dictionary")
    Set deEtabs = CreateObject("Scripting.Dictionary")
    Set deLaHoja = CreateObject("Scripting.Dictionary")
    k = 0
    For i = 1 To nW
        w = orden(i)
        LlenarColumna datos, i, w, fz, k
        CadLinkEtabs.Contar porSeccion, cSec(w)
        If IsArray(cArm(w)) Then
            CadLinkEtabs.Contar deEtabs, cSec(w)
        Else
            CadLinkEtabs.Contar deLaHoja, cSec(w) & " (" & CStr(cArm(w)) & ")"
            razon(i) = CStr(cArm(w))
        End If
    Next i

    ' Lo que ETABS no da (los estribos y la esbeltez, y el armado y el f'c si ETABS no los da): lo que ya tenía el renglón
    ' de las columnas que ya estaban en la hoja; en las nuevas, lo de COLUMNA, con la lo (y so y s, si hace falta) que pide
    ' la norma para cada una. Lo que pide lo calcula la hoja COLUMNA, que queda como estaba.
    ReDim notas(1 To nW)
    nYa = EstribosYEsbeltez(we, datos, nW, razon, notas, nNorma, aMano, nAMano, nArmado)

    ' Lo leído antes (y lo calculado) se borra; los encabezados y las fórmulas que lo muestran no.
    ultima = we.Cells(we.Rows.Count, 2).End(xlUp).Row
    If ultima < FILA0 + NFORM - 1 Then ultima = FILA0 + NFORM - 1
    we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).ClearContents
    we.Range(we.Cells(FILA0, COL_CRUDO), we.Cells(ultima, COL_NOTA_CRUDO)).ClearContents
    we.Range(we.Cells(FILA0, 2), we.Cells(FILA0 + nW - 1, 1 + NDAT)).Value = datos
    For i = 1 To nW
        we.Cells(FILA0 + i - 1, COL_NOTA_CRUDO).Value = notas(i)
    Next i
    If nW > NFORM Then FormulasDelResumen we, FILA0 + NFORM, FILA0 + nW - 1
    ultima = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row
    If ultima >= FZA0 Then wf.Range(wf.Cells(FZA0, 2), wf.Cells(ultima, 1 + NFZA)).ClearContents
    wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value = fz
    Nombre("co_etsis").Value = conSismo
    ' El área de impresión de la hoja ETABS, hasta la última columna (la del libro llega a la primera): así la
    ' memoria y Excel imprimen solo los renglones que hay.
    we.Names.Add Name:="_xlnm.Print_Area", RefersTo:="='" & H_ETB & "'!$A$1:$AQ$" & (FILA0 + nW - 1)

    msg = nW & IIf(nW = 1, " columna de concreto leída", " columnas de concreto leídas") & " de ETABS (" & Format(Timer - t0, "0.0") & " s), una por frame y piso:" & vbCrLf & _
          CadLinkEtabs.PorClave(porSeccion) & vbCrLf & "Fuerzas: " & nF & " renglones de FrameForce (los dos extremos de cada columna) en la hoja oculta _FUERZAS."
    If deEtabs.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Con el armado de su sección en ETABS («Reinforcement to be Checked»): " & CadLinkEtabs.PorClave(deEtabs) & _
                                     ". Sus estribos van con so, s y lo de cada renglón (la separación de ETABS no se usa)."
    If deLaHoja.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Con el armado de la hoja COLUMNA" & _
                                      IIf(nArmado > 0, " (o el que ya tenía su renglón: " & nArmado & IIf(nArmado = 1, " columna)", " columnas)"), "") & ": " & CadLinkEtabs.PorClave(deLaHoja) & "."
    msg = msg & vbCrLf & vbCrLf & "Estribos y esbeltez, en el renglón de cada columna: lo, la que pide la norma para ella (redondeada hacia arriba a 5 cm; la de COLUMNA si " & _
          "no pide extremos confinados); so y s, los de COLUMNA" & _
          IIf(nNorma > 0, ", salvo en " & nNorma & IIf(nNorma = 1, " columna, donde pasan", " columnas, donde pasan") & " del máximo que pide la norma y van con él (hacia abajo, a 0.5 cm)", "") & _
          "; el estribo, la grapa y las ramas (si ETABS no los da), fyt, si es restringida, k y Fas, los de COLUMNA."
    If nYa > 0 Then
        msg = msg & vbCrLf & IIf(nYa = nW, IIf(nW = 1, "La columna ya estaba", "Las " & nW & " columnas ya estaban"), nYa & " de las columnas ya estaban") & _
              " en la hoja ETABS: se quedaron con lo que tenía su renglón en lo que ETABS no da"
        If nAMano > 0 Then msg = msg & " (distinto de lo de COLUMNA y de la norma en " & aMano & Mas(nAMano) & ")"
        msg = msg & "."
    End If
    msg = msg & vbCrLf & "La última columna de cada renglón dice de dónde salió cada dato."
    noLeidos = Omitidos(sinMarca, circulares, noRect, ilegibles, nNoVert, noVert, nSinRes, sinRes)
    If Len(noLeidos) > 0 Then msg = msg & vbCrLf & vbCrLf & noLeidos
    If Len(faltan) > 0 Then msg = msg & vbCrLf & vbCrLf & "No existen en el modelo (se omiten):" & vbCrLf & CadLinkEtabs.SinSaltoFinal(faltan)
    msg = msg & vbCrLf & vbCrLf & "Con sismo, por su definición en ETABS: " & IIf(Len(conSismo) > 0, conSismo, "ninguna") & "."
    If Len(sinSaber) > 0 Then msg = msg & vbCrLf & "No se pudo saber si tienen sismo (se toman con sismo; corríjalo en «Combinaciones con sismo»): " & sinSaber & "."
    If sinFc.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Sin f'c en ETABS (va el que ya tenía su renglón; vacío, el de la hoja COLUMNA): " & CadLinkEtabs.PorClave(sinFc) & "."
    msg = msg & vbCrLf & vbCrLf & "Pulse «CALCULAR TODAS LAS COLUMNAS» para revisarlas con la hoja COLUMNA."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Lo que es una sección de frame para esta lectura: Array(clase, t3, t2, material), con la clase 0 si sus notas
' no dicen «COLUMNA DE CONCRETO», 1 rectangular con la marca (la que calcula la hoja COLUMNA), 2 circular con la
' marca, 3 de otra forma con la marca y 4 si sus notas no se pudieron leer. Las notas vienen en el «Get» de cada
' forma, así que primero se pregunta la forma (GetTypeOAPI), como CadLinkTrabes; si ETABS no lo sabe decir, se
' prueba como rectangular. t3 es el peralte (el de las trabes que llegan a una columna da su altura libre).
Private Function DeSeccion(sm As Object, ByVal nombre As String) As Variant
    Dim tipoS As Long, ret As Long, notas As String, leidas As Boolean, clase As Long
    Dim fn As String, mat As String, t3 As Double, t2 As Double, tf As Double, tw As Double, t2b As Double, tfb As Double, tw2 As Double
    Dim col As Long, guid As String, m2 As Boolean, m3 As Boolean, nI As Long, formas() As String, tiposF() As Long, diseno As Long

    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(nombre, tipoS)
    If Err.Number <> 0 Or ret <> 0 Then tipoS = 8
    Err.Clear
    ret = -1
    Select Case tipoS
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

    If Not leidas Then
        clase = 4
        t3 = 0: t2 = 0
    ElseIf Not CadLinkEtabs.TieneMarca(notas, MARCA) Then
        clase = 0
    ElseIf tipoS = 8 And t3 > 0 And t2 > 0 Then
        clase = 1
    ElseIf tipoS = 9 Then
        clase = 2
    Else
        clase = 3
    End If
    If tipoS = 9 Then t2 = t3
    DeSeccion = Array(clase, t3, t2, mat)
End Function

' El armado de una sección rectangular de columna en ETABS, si es para revisar («Reinforcement to be Checked»):
' Array(varilla, barras en cada cara b, barras en cada cara h, estribo, ramas en x, ramas en y, recubrimiento).
' Si no se usa, un texto que dice por qué (y el armado es el de la hoja COLUMNA). b va sobre el eje local 2:
' sus caras son las paralelas al 2 (NumberR2Bars, con las esquinas) y las de h las paralelas al 3
' (NumberR3Bars); las ramas «en la dirección 2» (Number2DirTieBars) son paralelas a x y resisten Vx. Cover
' es el recubrimiento libre al estribo, el de la hoja.
Private Function ArmadoDe(sm As Object, ByVal nombre As String) As Variant
    Dim mlong As String, mconf As String, patron As Long, confina As Long, rec As Double, nCirc As Long, n3 As Long, n2 As Long
    Dim barra As String, estribo As String, sep As Double, r2 As Long, r3 As Long, disenar As Boolean, ret As Long, leida As Boolean

    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetRebarColumn(nombre, mlong, mconf, patron, confina, rec, nCirc, n3, n2, barra, estribo, sep, r2, r3, disenar)
    leida = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    If Not leida Then ArmadoDe = "sin armado de columna en ETABS": Exit Function
    If disenar Then ArmadoDe = "en ETABS es para diseñar": Exit Function
    If patron <> 1 Or confina <> 1 Then ArmadoDe = "en ETABS no es de estribos rectangulares": Exit Function
    If Len(ComoVarilla(barra, VARILLAS)) = 0 Then ArmadoDe = "varilla «" & barra & "» que no está en la hoja (#3 a #12)": Exit Function
    If Len(ComoVarilla(estribo, ESTRIBOS)) = 0 Then ArmadoDe = "estribo «" & estribo & "» que no está en la hoja (#2.5 a #5)": Exit Function
    If n2 < 2 Or n3 < 2 Or r2 < 2 Or r3 < 2 Then ArmadoDe = "faltan barras o ramas en sus caras": Exit Function
    ArmadoDe = Array(ComoVarilla(barra, VARILLAS), n2, n3, ComoVarilla(estribo, ESTRIBOS), r2, r3, Round(rec, 2))
End Function

' «#8», «# 8» → «#8», si es una de las de la lista («|#3|#4|…|»: las de COLUMNA, en octavos de pulgada). Otra cosa
' (un nombre métrico como «25», una que la hoja no tiene) → vacío.
Private Function ComoVarilla(ByVal t As String, ByVal lista As String) As String
    Dim r As String
    r = UCase(Replace(Trim(t), " ", ""))
    If Left(r, 1) <> "#" Or Len(r) < 2 Then Exit Function
    If InStr(lista, "|" & r & "|") > 0 Then ComoVarilla = r
End Function

' La etiqueta de un frame («C3»), cuando GetLabelNameList no la dio; su nombre si tampoco así.
Private Function Etiqueta(sm As Object, ByVal nombre As String) As String
    Dim lab As String, piso As String, ret As Long
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetLabelFromName(nombre, lab, piso)
    If Err.Number <> 0 Or ret <> 0 Or Len(Trim(lab)) = 0 Then lab = nombre
    Err.Clear
    On Error GoTo 0
    Etiqueta = lab
End Function

' El peralte de la trabe más peraltada que llega a cada nudo.
Private Sub PeraltoEn(d As Object, ByVal nudo As String, ByVal peralte As Double)
    If d.Exists(nudo) Then
        If peralte > d(nudo) Then d(nudo) = peralte
    Else
        d.Add nudo, peralte
    End If
End Sub

' Los arreglos de lo leído, con lugar para n columnas.
Private Sub Crecer(ByVal n As Long)
    Dim m As Long
    If n = 1 Then
        m = 64
        ReDim cNom(1 To m): ReDim cEtq(1 To m): ReDim cPiso(1 To m): ReDim cSec(1 To m): ReDim cMat(1 To m): ReDim cPtB(1 To m): ReDim cPtT(1 To m)
        ReDim cB(1 To m): ReDim cH(1 To m): ReDim cZb(1 To m): ReDim cZt(1 To m): ReDim cAbajoI(1 To m): ReDim cHl(1 To m)
        ReDim cFc(1 To m): ReDim cPB(1 To m): ReDim cTer(1 To m): ReDim cArm(1 To m): ReDim cEstado(1 To m): ReDim cDesde(1 To m): ReDim cCuantos(1 To m)
        Exit Sub
    End If
    If n <= UBound(cNom) Then Exit Sub
    m = 2 * UBound(cNom)
    ReDim Preserve cNom(1 To m): ReDim Preserve cEtq(1 To m): ReDim Preserve cPiso(1 To m): ReDim Preserve cSec(1 To m): ReDim Preserve cMat(1 To m)
    ReDim Preserve cPtB(1 To m): ReDim Preserve cPtT(1 To m): ReDim Preserve cB(1 To m): ReDim Preserve cH(1 To m): ReDim Preserve cZb(1 To m)
    ReDim Preserve cZt(1 To m): ReDim Preserve cAbajoI(1 To m): ReDim Preserve cHl(1 To m): ReDim Preserve cFc(1 To m): ReDim Preserve cPB(1 To m)
    ReDim Preserve cTer(1 To m): ReDim Preserve cArm(1 To m): ReDim Preserve cEstado(1 To m): ReDim Preserve cDesde(1 To m): ReDim Preserve cCuantos(1 To m)
End Sub

' Los arreglos de las fuerzas, con lugar para n renglones.
Private Sub CrecerF(ByVal n As Long)
    Dim m As Long
    If n = 1 Then
        m = 256
        ReDim fCol(1 To m): ReDim fCombo(1 To m): ReDim fExt(1 To m): ReDim fPaso(1 To m): ReDim fP(1 To m): ReDim fV2(1 To m)
        ReDim fV3(1 To m): ReDim fT(1 To m): ReDim fM2(1 To m): ReDim fM3(1 To m)
        Exit Sub
    End If
    If n <= UBound(fCol) Then Exit Sub
    m = 2 * UBound(fCol)
    ReDim Preserve fCol(1 To m): ReDim Preserve fCombo(1 To m): ReDim Preserve fExt(1 To m): ReDim Preserve fPaso(1 To m): ReDim Preserve fP(1 To m)
    ReDim Preserve fV2(1 To m): ReDim Preserve fV3(1 To m): ReDim Preserve fT(1 To m): ReDim Preserve fM2(1 To m): ReDim Preserve fM3(1 To m)
End Sub

' Dónde está una combinación en la lista (desde 0), o -1.
Private Function PosicionEn(lista As Variant, ByVal nombre As String) As Long
    Dim i As Long
    For i = LBound(lista) To UBound(lista)
        If CStr(lista(i)) = nombre Then PosicionEn = i - LBound(lista): Exit Function
    Next i
    PosicionEn = -1
End Function

' El renglón de una columna en la hoja ETABS y sus renglones en _FUERZAS (desde el k + 1; k queda en el último).
Private Sub LlenarColumna(datos() As Variant, ByVal i As Long, ByVal w As Long, fz() As Variant, ByRef k As Long)
    Dim j As Long, x As Long, pmax As Double, mx As Double, my As Double, arm As Variant

    datos(i, D_COL) = cEtq(w)
    datos(i, D_PISO) = cPiso(w)
    datos(i, D_SEC) = cSec(w)
    datos(i, D_B) = Round(cB(w), 2)
    datos(i, D_H) = Round(cH(w), 2)
    datos(i, D_L) = Round((cZt(w) - cZb(w)) / 100, 3)
    datos(i, D_HL) = Round(cHl(w) / 100, 3)
    datos(i, D_FC) = cFc(w)
    datos(i, D_PB) = cPB(w)
    datos(i, D_TER) = cTer(w)
    If IsArray(cArm(w)) Then
        ' El de ETABS: una varilla para el estribo y las grapas.
        arm = cArm(w)
        datos(i, D_VAR) = arm(0)
        datos(i, D_NB) = arm(1)
        datos(i, D_NH) = arm(2)
        datos(i, D_EST) = arm(3)
        datos(i, D_GRA) = arm(3)
        datos(i, D_RX) = arm(4)
        datos(i, D_RY) = arm(5)
        datos(i, D_REC) = arm(6)
    End If

    pmax = -1E+30
    For j = 0 To cCuantos(w) - 1
        x = cDesde(w) + j
        k = k + 1
        fz(k, 1) = cEtq(w)
        fz(k, 2) = cPiso(w)
        fz(k, 3) = fCombo(x)
        fz(k, 4) = IIf(fExt(x) = 1, "arriba", "abajo")
        If Len(fPaso(x)) > 0 Then fz(k, 5) = fPaso(x) Else fz(k, 5) = Empty
        fz(k, 6) = Round(fP(x) / 1000, 3)
        fz(k, 7) = Round(fV2(x) / 1000, 3)
        fz(k, 8) = Round(fV3(x) / 1000, 3)
        fz(k, 9) = Round(fT(x) / 100000, 3)
        fz(k, 10) = Round(fM2(x) / 100000, 3)
        fz(k, 11) = Round(fM3(x) / 100000, 3)
        If -fz(k, 6) > pmax Then pmax = -fz(k, 6)
        If Abs(fz(k, 10)) > mx Then mx = Abs(fz(k, 10))
        If Abs(fz(k, 11)) > my Then my = Abs(fz(k, 11))
    Next j
    datos(i, D_PU) = pmax
    datos(i, D_MX) = mx
    datos(i, D_MY) = my
End Sub

' Lo que ETABS no da de cada columna, en su renglón de datos: los estribos (el estribo, la grapa y las ramas si la sección
' no es para revisar; so, s, lo y fyt), la esbeltez (si es restringida, k y Fas para Mx y para My), y el armado y el f'c si
' ETABS no los da. Una columna que ya estaba en la hoja (por su etiqueta y su piso) se queda con lo que tenga su renglón,
' salvo lo, so y s que llenó la lectura anterior y nadie cambió (los que pedía la norma con los datos de entonces): esos
' se vuelven a llenar, para que sigan al modelo si cambió (una trabe más peraltada cambia H y H/2). Lo vacío, y todo en
' una columna nueva, se llena con lo de COLUMNA (el armado longitudinal, el recubrimiento y el f'c se quedan vacíos: los
' de COLUMNA), salvo lo, so y s, que van con lo que pide la norma para esa columna (NormaDe). Lo que pide la norma lo
' calcula COLUMNA con los datos del renglón (no depende de las demandas: COMBINACIONES no se toca) y COLUMNA queda como
' estaba. En notas, de dónde salió cada dato. Devuelve cuántas columnas ya estaban; en conNorma, en cuántas so o s van
' con el máximo de la norma; en aMano (y nAMano), las que tienen en su renglón algo distinto de lo que se llenaría; en
' conArmado, las que se quedaron con el armado que tenía su renglón.
Private Function EstribosYEsbeltez(we As Object, datos() As Variant, ByVal nW As Long, razon() As String, notas() As String, _
                                   ByRef conNorma As Long, ByRef aMano As String, ByRef nAMano As Long, ByRef conArmado As Long) As Long
    Dim previos As Object, viejos As Variant, ultima As Long, i As Long, j As Long, f As Long, c As Variant, clave As String
    Dim deColumna As Variant, llena() As Variant, deNorma() As Boolean, pide() As Variant, suyo() As Boolean, etabs As Boolean, ya As Long
    Dim antes() As Variant, antesNorma() As Boolean, antesPide() As Variant, cuales As Variant, sinExtremos As Boolean, otra As Boolean
    Dim norma As String, renglon As String, nota As String, distinto As Boolean, armadoSuyo As Boolean, conMaximo As Boolean, deCol As Boolean
    Dim errNum As Long, errTxt As String

    ' Lo que tenía la hoja: cada columna por su etiqueta y su piso.
    Set previos = CreateObject("Scripting.Dictionary")
    ultima = we.Cells(we.Rows.Count, 2).End(xlUp).Row
    If ultima >= FILA0 Then
        viejos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
        For i = 1 To ultima - FILA0 + 1
            clave = ClaveDe(viejos(i, D_COL), viejos(i, D_PISO))
            If Len(clave) > 1 And Not previos.Exists(clave) Then previos.Add clave, i
        Next i
    End If

    ' Lo de COLUMNA ahora, en el orden de D_EST a D_FASY: el estribo, la grapa, las ramas en x y en y (sus grapas más las
    ' dos del estribo), so, s, lo, fyt, y si es restringida, k y Fas para Mx y para My.
    deColumna = Array(Texto(Nombre("co_ve").Value), Texto(Nombre("co_vg").Value), Numero(Nombre("co_gx").Value) + 2, Numero(Nombre("co_gy").Value) + 2, _
                      Nombre("co_so").Value, Nombre("co_s").Value, Nombre("co_lo").Value, Nombre("co_fyt").Value, Texto(Nombre("co_resx").Value), _
                      Nombre("co_kx").Value, Nombre("co_fasx").Value, Texto(Nombre("co_resy").Value), Nombre("co_ky").Value, Nombre("co_fasy").Value)

    ' Desde aquí se escribe en COLUMNA: si algo falla, COLUMNA vuelve a como estaba antes de decirlo (Falla).
    GuardarColumna
    On Error GoTo Falla
    For i = 1 To nW
        etabs = (Len(razon(i)) = 0)
        ReDim llena(1 To NDAT): ReDim deNorma(1 To NDAT): ReDim pide(1 To NDAT): ReDim suyo(1 To NDAT)
        For j = D_EST To D_FASY
            If j > D_RY Or Not etabs Then llena(j) = deColumna(j - D_EST)
        Next j
        cuales = SinEtabs(datos, i, etabs)

        ' Lo que tenía su renglón, si ya estaba (lo vacío se llena como en una nueva). lo, so y s, si son los que llenó la
        ' lectura anterior con lo que pedía la norma entonces, se vuelven a llenar.
        clave = ClaveDe(datos(i, D_COL), datos(i, D_PISO))
        f = 0
        If previos.Exists(clave) Then
            f = previos(clave)
            ya = ya + 1
            For Each c In cuales
                If Not Vacio(viejos(f, c)) Then suyo(c) = True
            Next c
            If suyo(D_LO) Or suyo(D_SO) Or suyo(D_S) Then
                ReDim antes(1 To NDAT): ReDim antesNorma(1 To NDAT): ReDim antesPide(1 To NDAT)
                PonerColumna viejos, f
                NormaDe deColumna, antes, antesNorma, antesPide, otra
                For Each c In Array(D_LO, D_SO, D_S)
                    If suyo(c) Then
                        If Iguales(viejos(f, c), antes(c)) Then suyo(c) = False
                    End If
                Next c
            End If
        End If
        For Each c In cuales
            If suyo(c) Then datos(i, c) = viejos(f, c) Else datos(i, c) = llena(c)
        Next c

        ' Lo que pide la norma para esta columna: COLUMNA con los datos del renglón.
        PonerColumna datos, i
        NormaDe deColumna, llena, deNorma, pide, sinExtremos
        For Each c In Array(D_LO, D_SO, D_S)
            If Not suyo(c) Then datos(i, c) = llena(c)
        Next c

        ' De dónde salió cada dato: de ETABS, de la norma, del renglón (lo distinto de lo que se llenaría) o de COLUMNA.
        norma = "": renglon = "": nota = "": distinto = False: armadoSuyo = False: conMaximo = False: deCol = False
        If etabs Then nota = "De ETABS: el armado, el estribo y las ramas"
        For Each c In cuales
            If suyo(c) And Not Iguales(datos(i, c), llena(c)) Then
                distinto = True
                renglon = Junta(renglon, NombreDe(c) & Falta(c, datos(i, c), pide(c)), ", ")
                If c >= D_VAR And c <= D_REC Then armadoSuyo = True
            ElseIf deNorma(c) Then
                norma = Junta(norma, NombreDe(c) & " = " & Cm(datos(i, c)) & " cm (pide " & IIf(c = D_LO, "≥ ", "≤ ") & Cm(pide(c)) & ")", "; ")
                If c <> D_LO Then conMaximo = True
            ElseIf c <> D_FC And (c < D_VAR Or c > D_REC) Then
                deCol = True
            End If
        Next c
        If sinExtremos Then norma = Junta(norma, "no pide extremos confinados", "; ")
        If Len(norma) > 0 Then nota = Junta(nota, "De la norma: " & norma, " · ")
        If Len(renglon) > 0 Then nota = Junta(nota, "Del renglón: " & renglon, " · ")
        If deCol Then nota = Junta(nota, "Lo demás, de COLUMNA", " · ")
        If Not etabs And Not armadoSuyo Then nota = nota & IIf(deCol, " (el armado: ", IIf(Len(nota) > 0, " · ", "") & "Armado de COLUMNA (") & razon(i) & ")"
        notas(i) = nota

        If conMaximo Then conNorma = conNorma + 1
        If armadoSuyo Then conArmado = conArmado + 1
        If distinto Then
            nAMano = nAMano + 1
            If nAMano <= MAX_NOMBRES Then aMano = aMano & IIf(nAMano > 1, ", ", "") & CStr(datos(i, D_COL)) & " (" & CStr(datos(i, D_PISO)) & ")"
        End If
    Next i
    On Error GoTo 0
    CadLinkEtabs.Devolver
    EstribosYEsbeltez = ya
    Exit Function

Falla:
    errNum = Err.Number: errTxt = Err.Description
    On Error Resume Next
    CadLinkEtabs.Devolver
    On Error GoTo 0
    Err.Raise errNum, , errTxt & " (al llenar los estribos y la esbeltez; COLUMNA quedó como estaba)"
End Function

' lo, so y s con lo que pide la norma para la columna que tiene ahora COLUMNA (co_loreq, co_somax y co_scmax), en llena:
'   - lo, la que pide (el mayor de H/6, la mayor dimensión y 60 cm, y H/2 en planta baja; 6.4.4.4.2.4, 7.4.4.2.2 y
'     8.4.5.1) redondeada hacia arriba a 5 cm; la de COLUMNA si la norma no pide extremos confinados (ductilidad baja fuera
'     del tercio inferior o en un sistema dual: entonces sinExtremos);
'   - so y s, los de COLUMNA o, si pasan del máximo que pide para esa columna (dependen de sus barras, de su menor dimensión,
'     del estribo y de las grapas), ese máximo redondeado hacia abajo a 0.5 cm. No se toman los máximos sin más: s también
'     la pide el cortante (Vs = Av·fyt·d/s), y la de COLUMNA es la que se diseñó.
' En pide, lo que pide (para la nota); en deNorma, cuáles van con lo que pide.
Private Sub NormaDe(deColumna As Variant, llena() As Variant, deNorma() As Boolean, pide() As Variant, ByRef sinExtremos As Boolean)
    Dim req As Variant, c As Variant
    llena(D_LO) = deColumna(D_LO - D_EST): llena(D_SO) = deColumna(D_SO - D_EST): llena(D_S) = deColumna(D_S - D_EST)
    sinExtremos = False
    req = Nombre("co_loreq").Value
    If EsNumero(req) Then
        pide(D_LO) = CDbl(req)
        If CDbl(req) > 0 Then
            llena(D_LO) = ArribaDe(CDbl(req), PASO_LO): deNorma(D_LO) = True
        Else
            sinExtremos = True
        End If
    End If
    For Each c In Array(D_SO, D_S)
        If c = D_SO Then req = Nombre("co_somax").Value Else req = Nombre("co_scmax").Value
        If EsNumero(req) Then
            pide(c) = CDbl(req)
            If CDbl(req) > 0 And EsNumero(llena(c)) Then
                If CDbl(llena(c)) > CDbl(req) * (1 + HOLGURA) Then
                    llena(c) = AbajoDe(CDbl(req), PASO_S): deNorma(c) = True
                End If
            End If
        End If
    Next c
End Sub

' Las columnas del renglón i que ETABS no da: el armado (la varilla, las barras, el recubrimiento, el estribo, la grapa y las
' ramas) si la sección no es para revisar, el f'c si su material no lo da, y siempre lo, so, s, fyt y la esbeltez (en
' este orden van en la nota de dónde salió cada dato).
Private Function SinEtabs(datos() As Variant, ByVal i As Long, ByVal etabs As Boolean) As Variant
    If etabs Then
        If Vacio(datos(i, D_FC)) Then
            SinEtabs = Array(D_FC, D_LO, D_SO, D_S, D_FYT, D_RESX, D_KX, D_FASX, D_RESY, D_KY, D_FASY)
        Else
            SinEtabs = Array(D_LO, D_SO, D_S, D_FYT, D_RESX, D_KX, D_FASX, D_RESY, D_KY, D_FASY)
        End If
    ElseIf Vacio(datos(i, D_FC)) Then
        SinEtabs = Array(D_FC, D_VAR, D_NB, D_NH, D_REC, D_EST, D_GRA, D_RX, D_RY, D_LO, D_SO, D_S, D_FYT, D_RESX, D_KX, D_FASX, D_RESY, D_KY, D_FASY)
    Else
        SinEtabs = Array(D_VAR, D_NB, D_NH, D_REC, D_EST, D_GRA, D_RX, D_RY, D_LO, D_SO, D_S, D_FYT, D_RESX, D_KX, D_FASX, D_RESY, D_KY, D_FASY)
    End If
End Function

' El nombre de una columna del renglón, para decir de dónde salió.
Private Function NombreDe(ByVal c As Long) As String
    Select Case c
        Case D_FC: NombreDe = "f'c"
        Case D_VAR: NombreDe = "varilla"
        Case D_NB: NombreDe = "barras en cada cara b"
        Case D_NH: NombreDe = "barras en cada cara h"
        Case D_REC: NombreDe = "recubrimiento"
        Case D_EST: NombreDe = "estribo"
        Case D_GRA: NombreDe = "grapa"
        Case D_RX: NombreDe = "ramas en x"
        Case D_RY: NombreDe = "ramas en y"
        Case D_SO: NombreDe = "so"
        Case D_S: NombreDe = "s"
        Case D_LO: NombreDe = "lo"
        Case D_FYT: NombreDe = "fyt"
        Case D_RESX: NombreDe = "restringida para Mx"
        Case D_KX: NombreDe = "k para Mx"
        Case D_FASX: NombreDe = "Fas para Mx"
        Case D_RESY: NombreDe = "restringida para My"
        Case D_KY: NombreDe = "k para My"
        Case D_FASY: NombreDe = "Fas para My"
    End Select
End Function

' Si lo, so o s que tenía el renglón no llegan a lo que pide la norma para esa columna: «(la norma pide ≥ 145)».
Private Function Falta(ByVal c As Long, ByVal v As Variant, ByVal req As Variant) As String
    If Not EsNumero(v) Or Not EsNumero(req) Then Exit Function
    If c = D_LO Then
        If CDbl(req) > 0 And CDbl(v) < CDbl(req) * (1 - HOLGURA) Then Falta = " (la norma pide ≥ " & Cm(req) & ")"
    ElseIf c = D_SO Or c = D_S Then
        If CDbl(req) > 0 And CDbl(v) > CDbl(req) * (1 + HOLGURA) Then Falta = " (la norma pide ≤ " & Cm(req) & ")"
    End If
End Function

' La clave de una columna en la hoja: su etiqueta y su piso, sin mayúsculas ni espacios de más.
Private Function ClaveDe(ByVal etq As Variant, ByVal piso As Variant) As String
    ClaveDe = UCase(Texto(etq)) & "|" & UCase(Texto(piso))
End Function

' Una celda vacía (o con un error): se llena como en una columna nueva.
Private Function Vacio(ByVal v As Variant) As Boolean
    If IsError(v) Or IsEmpty(v) Then Vacio = True: Exit Function
    If VarType(v) = vbString Then Vacio = (Len(Trim(v)) = 0)
End Function

' Si dos datos de un renglón son el mismo: los números con la holgura de las revisiones; los textos sin mayúsculas ni
' espacios de más (y «SÍ» es «SI»).
Private Function Iguales(ByVal a As Variant, ByVal b As Variant) As Boolean
    If Vacio(a) Or Vacio(b) Then Iguales = (Vacio(a) And Vacio(b)): Exit Function
    If EsNumero(a) And EsNumero(b) Then
        Iguales = (Abs(CDbl(a) - CDbl(b)) <= HOLGURA * IIf(Abs(CDbl(b)) > 1, Abs(CDbl(b)), 1))
    Else
        Iguales = (Replace(UCase(Texto(a)), "Í", "I") = Replace(UCase(Texto(b)), "Í", "I"))
    End If
End Function

' x redondeado hacia arriba al múltiplo de paso (lo a 5 cm): 145 → 145, 145.2 → 150. La holgura no deja que un residuo de
' redondeo (145.0000001) suba un paso.
Private Function ArribaDe(ByVal x As Double, ByVal paso As Double) As Double
    ArribaDe = paso * (-Int(-(x / paso - HOLGURA)))
End Function

' x redondeado hacia abajo al múltiplo de paso (so y s a 0.5 cm): 7.62 → 7.5, 10 → 10. Si no llega a un paso, x a centésimas.
Private Function AbajoDe(ByVal x As Double, ByVal paso As Double) As Double
    AbajoDe = paso * Int(x / paso + HOLGURA)
    If AbajoDe <= 0 Then AbajoDe = Round(x, 2)
End Function

' Un número en cm para un texto: a centésimas, sin ceros de más (145, 172.5, 7.62).
Private Function Cm(ByVal v As Variant) As String
    Dim t As String
    If Not EsNumero(v) Then Cm = Texto(v): Exit Function
    t = Format(Round(CDbl(v), 2), "0.00")
    Do While Right(t, 1) = "0"
        t = Left(t, Len(t) - 1)
    Loop
    If Right(t, 1) = "." Or Right(t, 1) = "," Then t = Left(t, Len(t) - 1)
    Cm = t
End Function

' «a» y «uno», con «sep» entre los dos si los dos tienen algo.
Private Function Junta(ByVal a As String, ByVal uno As String, ByVal sep As String) As String
    If Len(a) = 0 Then Junta = uno Else Junta = a & sep & uno
End Function

' Lo que no se leyó, contado y con nombre: no se omite nada callado.
Private Function Omitidos(sinMarca As Object, circulares As Object, noRect As Object, ilegibles As Object, ByVal nNoVert As Long, ByVal noVert As String, _
                          ByVal nSinRes As Long, ByVal sinRes As String) As String
    Dim r As String, n As Long
    If sinMarca.Count > 0 Then
        n = CadLinkEtabs.Total(sinMarca)
        r = r & "  · " & n & IIf(n = 1, " barra vertical", " barras verticales") & " sin «" & MARCA & "» en las notas de su sección (" & CadLinkEtabs.PorClave(sinMarca) & "): no son columnas de concreto o falta la marca." & vbCrLf
    End If
    If circulares.Count > 0 Then
        n = CadLinkEtabs.Total(circulares)
        r = r & "  · " & n & IIf(n = 1, " columna circular", " columnas circulares") & " (" & CadLinkEtabs.PorClave(circulares) & "): la hoja COLUMNA es de sección rectangular; revíselas con el motor de CadLink." & vbCrLf
    End If
    If noRect.Count > 0 Then
        n = CadLinkEtabs.Total(noRect)
        r = r & "  · " & n & IIf(n = 1, " columna", " columnas") & " de sección que no es rectangular (" & CadLinkEtabs.PorClave(noRect) & "): la hoja COLUMNA es de sección rectangular." & vbCrLf
    End If
    If ilegibles.Count > 0 Then
        n = CadLinkEtabs.Total(ilegibles)
        r = r & "  · " & n & IIf(n = 1, " barra vertical", " barras verticales") & " cuya sección no deja leer sus notas (" & CadLinkEtabs.PorClave(ilegibles) & ")." & vbCrLf
    End If
    If nNoVert > 0 Then
        r = r & "  · " & nNoVert & IIf(nNoVert = 1, " barra", " barras") & " con la marca que no " & IIf(nNoVert = 1, "es vertical", "son verticales") & " (más de 1 cm en planta): " & noVert & Mas(nNoVert) & "." & vbCrLf
    End If
    If nSinRes > 0 Then
        r = r & "  · " & nSinRes & IIf(nSinRes = 1, " columna", " columnas") & " sin resultados en sus dos extremos en las combinaciones: " & sinRes & Mas(nSinRes) & "." & vbCrLf
    End If
    If Len(r) > 0 Then Omitidos = "No se leyeron:" & vbCrLf & CadLinkEtabs.SinSaltoFinal(r)
End Function

Private Function Mas(ByVal n As Long) As String
    If n > MAX_NOMBRES Then Mas = " y " & (n - MAX_NOMBRES) & " más"
End Function

' Las fórmulas que muestran el resumen (AI:AQ) y de dónde salió cada dato (AG) en los renglones que no las traen (más
' de NFORM columnas).
Private Sub FormulasDelResumen(ws As Object, ByVal desde As Long, ByVal hasta As Long)
    Dim f As Long, j As Long, crudo As String
    For f = desde To hasta
        For j = 0 To NRES - 1
            crudo = ws.Cells(f, COL_CRUDO + j).Address(False, False)
            ws.Cells(f, COL_RES + j).Formula = "=IF(" & crudo & "="""",""""," & crudo & ")"
        Next j
        crudo = ws.Cells(f, COL_NOTA_CRUDO).Address(False, False)
        ws.Cells(f, COL_NOTA).Formula = "=IF(" & crudo & "="""",""""," & crudo & ")"
    Next f
End Sub

'========================================================================== CALCULAR TODAS
Public Sub CalcularTodasLasColumnas()
    Dim we As Object, wf As Object, wc As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long
    Dim datos As Variant, fzas As Variant, nF As Long, porCol As Object, sismo As Object, revisiones As Variant, esDC As Variant, r As Variant
    Dim cumplen As Long, noCumplen As Long, noCalc As Long, cuales As String, sinCalc As String, lista As String, partes As Variant, clave As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wf = ThisWorkbook.Worksheets(H_FZA)
    Set wc = ThisWorkbook.Worksheets(H_COL)
    falta = HojasConocidas(we, wf)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 2).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene columnas. Pulse «LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO».", vbExclamation
        Exit Sub
    End If

    ' Las fuerzas de cada columna (por etiqueta y piso), de un jalón.
    Set porCol = CreateObject("Scripting.Dictionary")
    nF = wf.Cells(wf.Rows.Count, 2).End(xlUp).Row - FZA0 + 1
    If nF > 0 Then
        fzas = wf.Range(wf.Cells(FZA0, 2), wf.Cells(FZA0 + nF - 1, 1 + NFZA)).Value
        For i = 1 To nF
            clave = UCase(Trim(CStr(fzas(i, 1)))) & "|" & UCase(Trim(CStr(fzas(i, 2))))
            If porCol.Exists(clave) Then porCol(clave) = porCol(clave) & "," & i Else porCol.Add clave, CStr(i)
        Next i
    End If

    ' Las combinaciones con sismo: las de «Combinaciones con sismo» (las escribe la lectura y el usuario las
    ' puede corregir).
    Set sismo = CreateObject("Scripting.Dictionary")
    partes = Split(CStr(Nombre("co_etsis").Value), ",")
    For i = 0 To UBound(partes)
        clave = CadLinkEtabs.SinEspacios(CStr(partes(i)))
        If Len(clave) > 0 And Not sismo.Exists(clave) Then sismo.Add clave, True
    Next i

    ' Lo que tienen COLUMNA y COMBINACIONES ahora: es lo que vuelve al final y lo que usa una columna a la que
    ' le falta un dato (un f'c vacío se queda con el de COLUMNA, no con el de la columna anterior).
    GuardarColumna
    revisiones = CadLinkEtabs.RevisionesDe(wc)
    esDC = DeRelacion(wc, revisiones)

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NDAT)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        If Len(Trim(CStr(datos(i, D_COL)))) > 0 Then
            r = UnaColumna(datos, i, fzas, porCol, sismo, wc, revisiones, esDC)
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).Value = r
            Select Case r(R_EST)
                Case "CUMPLE"
                    cumplen = cumplen + 1
                Case "NO CUMPLE"
                    noCumplen = noCumplen + 1
                    If noCumplen <= MAX_NOMBRES Then cuales = cuales & IIf(noCumplen > 1, " · ", "") & CStr(datos(i, D_COL)) & " (" & CStr(datos(i, D_PISO)) & ")"
                Case Else
                    noCalc = noCalc + 1
                    If noCalc <= MAX_NOMBRES Then sinCalc = sinCalc & IIf(noCalc > 1, vbCrLf, "") & "  " & CStr(datos(i, D_COL)) & " (" & CStr(datos(i, D_PISO)) & "): " & r(R_LIS)
            End Select
        Else
            we.Range(we.Cells(FILA0 + i - 1, COL_CRUDO), we.Cells(FILA0 + i - 1, COL_CRUDO + NRES - 1)).ClearContents
        End If
        If i Mod 5 = 0 Then Application.StatusBar = "Calculando la columna " & i & " de " & n & "…"
    Next i

    ' COLUMNA y COMBINACIONES, como estaban antes de calcular.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If cumplen + noCumplen + noCalc = 0 Then MsgBox "La hoja ETABS no tiene columnas con etiqueta (columna B).", vbExclamation: Exit Sub
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " columna calculada", " columnas calculadas") & " con la hoja COLUMNA (" & Format(Timer - t0, "0.0") & " s): " & _
            cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & Mas(noCumplen)
    If noCalc > 0 Then lista = lista & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada columna está en la hoja ETABS, columnas AI a AQ; COLUMNA y COMBINACIONES quedaron como estaban."
    MsgBox lista, IIf(noCumplen + noCalc > 0, vbExclamation, vbInformation)
End Sub

' Una columna de la hoja ETABS por COLUMNA y COMBINACIONES: el resumen de AS a BA (R_EST a R_LIS). Si no se
' puede calcular, «NO SE CALCULÓ» y por qué (en la columna de lo que no cumple).
Private Function UnaColumna(datos As Variant, ByVal i As Long, fzas As Variant, porCol As Object, sismo As Object, wc As Object, revisiones As Variant, esDC As Variant) As Variant
    Dim r(0 To 8) As Variant, clave As String, filas As Variant, d As Variant, nd As Long, porTanda As Variant, t As Long, k As Long
    Dim estado As String, lista As String, dc As Double, dcComb As String, dv As Double, dvComb As String, estab As Double, inestable As Boolean, esbelta As Boolean
    Dim lo As Double, so As Double, gobNom As String, gobVal As Double, x As Variant, malas As Variant, e As Variant, g As Long, malo As String

    If Numero(datos(i, D_B)) <= 0 Or Numero(datos(i, D_H)) <= 0 Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "le falta b o h": UnaColumna = r: Exit Function
    End If
    malo = NoPositivos(datos, i)
    If Len(malo) > 0 Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = malo: UnaColumna = r: Exit Function
    End If
    clave = UCase(Trim(CStr(datos(i, D_COL)))) & "|" & UCase(Trim(CStr(datos(i, D_PISO))))
    If Not porCol.Exists(clave) Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "no tiene fuerzas en la hoja _FUERZAS (vuelva a leer de ETABS)": UnaColumna = r: Exit Function
    End If
    filas = Split(porCol(clave), ",")
    d = Demandas(fzas, filas, sismo, nd)
    If nd = 0 Then
        r(R_EST) = "NO SE CALCULÓ": r(R_LIS) = "ninguna combinación trae sus dos extremos en _FUERZAS (vuelva a leer de ETABS)": UnaColumna = r: Exit Function
    End If
    porTanda = Tandas(d, nd)

    dc = -1: dv = -1: gobVal = -1
    For t = 0 To UBound(porTanda)
        PonerColumna datos, i
        PonerCombinaciones d, porTanda(t)
        x = Nombre("co_estado").Value
        If IsError(x) Then
            estado = "NO CUMPLE"
            lista = Unir(lista, "estado global (la fórmula da error)")
        ElseIf CStr(x) <> "CUMPLE" Then
            estado = "NO CUMPLE"
        End If
        malas = Split(CadLinkEtabs.NoCumplen(wc, revisiones), " · ")
        For k = 0 To UBound(malas)
            If Len(malas(k)) > 0 Then lista = Unir(lista, CStr(malas(k)))
        Next k
        x = Nombre("co_dcmax").Value
        If Not IsError(x) Then
            If Numero(x) > dc Then dc = Numero(x): dcComb = Texto(Nombre("co_dcnom").Value) & ", " & Texto(Nombre("co_dcub").Value)
        End If
        For Each e In Array("x", "y")
            x = Nombre("co_vr" & e).Value
            If Not IsError(x) Then
                If Numero(x) > dv Then
                    dv = Numero(x)
                    g = CLng(Numero(Nombre("co_gv" & e).Value))
                    If g >= 1 And g <= NCOMB Then dvComb = "en " & e & ": " & Texto(Nombre("co_kn").Cells(g, 1).Value) Else dvComb = "en " & e
                End If
            End If
        Next e
        If Numero(Nombre("co_estab").Value) > estab Then estab = Numero(Nombre("co_estab").Value)
        If EstadoDe("co_rv_estab") = "NO CUMPLE" Then inestable = True
        If EstadoDe("co_rv_esbx") = "NO CUMPLE" Or EstadoDe("co_rv_esby") = "NO CUMPLE" Then esbelta = True
        lo = Numero(Nombre("co_loreq").Value)
        so = Numero(Nombre("co_somax").Value)
        Gobierna wc, revisiones, esDC, gobNom, gobVal
    Next t

    If Len(estado) = 0 And Len(lista) = 0 Then r(R_EST) = "CUMPLE" Else r(R_EST) = "NO CUMPLE"
    If dc >= 0 Then r(R_DC) = dc
    r(R_DCC) = dcComb
    If dv >= 0 Then r(R_DV) = dv
    r(R_DVC) = dvComb
    If inestable Then
        r(R_ESB) = "INESTABLE: Pu/0.75Pc = " & Format(estab, "0.00")
    ElseIf estab > 0 Then
        r(R_ESB) = "Estable: Pu/0.75Pc = " & Format(estab, "0.00")
    Else
        r(R_ESB) = "Estable"
    End If
    If esbelta Then r(R_ESB) = r(R_ESB) & "; H'/r > 100"
    If lo > 0 Then
        r(R_CONF) = "lo ≥ " & Format(lo, "0") & " cm, so ≤ " & Format(so, "0.0") & " cm"
    Else
        r(R_CONF) = "Sin extremos confinados; s ≤ " & Format(so, "0.0") & " cm"
    End If
    If gobVal >= 0 Then r(R_GOB) = gobNom & " (" & Format(gobVal, "0.000") & ")"
    r(R_LIS) = lista
    UnaColumna = r
End Function

' Lo que tienen ahora los datos de COLUMNA que cambia un renglón y COMBINACIONES (CadLinkEtabs.Guardar, en el orden de
' N_B a N_FASY y luego las columnas de COMBINACIONES): es lo que vuelve al final (CadLinkEtabs.Devolver) y lo que usa un
' renglón al que le falta un dato (un f'c vacío se queda con el de COLUMNA, no con el de la columna anterior).
Private Sub GuardarColumna()
    CadLinkEtabs.Guardar Array(Nombre("co_b"), Nombre("co_h"), Nombre("co_alt"), Nombre("co_fc"), Nombre("co_pb"), Nombre("co_ter"), _
                               Nombre("co_vesq"), Nombre("co_vx"), Nombre("co_vy"), Nombre("co_nx"), Nombre("co_ny"), Nombre("co_ve"), Nombre("co_vg"), _
                               Nombre("co_gx"), Nombre("co_gy"), Nombre("co_rec"), _
                               Nombre("co_so"), Nombre("co_s"), Nombre("co_lo"), Nombre("co_fyt"), Nombre("co_resx"), Nombre("co_kx"), Nombre("co_fasx"), _
                               Nombre("co_resy"), Nombre("co_ky"), Nombre("co_fasy"), _
                               Nombre("co_kn"), Nombre("co_ks"), Nombre("co_kp"), Nombre("co_kmxi"), Nombre("co_kmxs"), Nombre("co_kmyi"), Nombre("co_kmys"), _
                               Nombre("co_kvx"), Nombre("co_kvy"), Nombre("co_kbd"), Nombre("co_klxi"), Nombre("co_klxs"), Nombre("co_klyi"), Nombre("co_klys"))
End Sub

' Los datos del renglón en COLUMNA. Uno vacío (o que no se entiende) se queda con lo que tenía COLUMNA antes de
' calcular. Las barras y las ramas van como en ETABS (con las esquinas y con las dos del estribo); COLUMNA
' pide las intermedias y las grapas: dos menos.
Private Sub PonerColumna(datos As Variant, ByVal i As Long)
    Poner "co_b", N_B, datos(i, D_B)
    Poner "co_h", N_H, datos(i, D_H)
    Poner "co_alt", N_ALT, datos(i, D_HL)
    Poner "co_fc", N_FC, datos(i, D_FC)
    PonerSiNo "co_pb", N_PB, datos(i, D_PB)
    PonerSiNo "co_ter", N_TER, datos(i, D_TER)
    PonerVarilla "co_vesq", N_VESQ, datos(i, D_VAR), VARILLAS
    PonerVarilla "co_vx", N_VX, datos(i, D_VAR), VARILLAS
    PonerVarilla "co_vy", N_VY, datos(i, D_VAR), VARILLAS
    PonerMenosDos "co_nx", N_NX, datos(i, D_NB)
    PonerMenosDos "co_ny", N_NY, datos(i, D_NH)
    Poner "co_rec", N_REC, datos(i, D_REC)
    PonerVarilla "co_ve", N_VE, datos(i, D_EST), ESTRIBOS
    PonerVarilla "co_vg", N_VG, datos(i, D_GRA), ESTRIBOS
    PonerMenosDos "co_gx", N_GX, datos(i, D_RX)
    PonerMenosDos "co_gy", N_GY, datos(i, D_RY)
    Poner "co_so", N_SO, datos(i, D_SO)
    Poner "co_s", N_S, datos(i, D_S)
    Poner "co_lo", N_LO, datos(i, D_LO)
    Poner "co_fyt", N_FYT, datos(i, D_FYT)
    PonerSiNo "co_resx", N_RESX, datos(i, D_RESX)
    Poner "co_kx", N_KX, datos(i, D_KX)
    Poner "co_fasx", N_FASX, datos(i, D_FASX)
    PonerSiNo "co_resy", N_RESY, datos(i, D_RESY)
    Poner "co_ky", N_KY, datos(i, D_KY)
    Poner "co_fasy", N_FASY, datos(i, D_FASY)
End Sub

' Los datos de un renglón que se escribieron y no pueden ser cero ni negativos: so, s, fyt y k (con ellos la hoja divide
' entre cero o calcula una columna sin longitud). lo puede ser 0 (sin zona confinada, donde la norma no la pide) y Fas
' también (0: estimarlo con la columna sola). Vacío si todo está bien; si no, por qué no se calcula.
Private Function NoPositivos(datos As Variant, ByVal i As Long) As String
    Dim cols As Variant, k As Long, v As Variant, r As String
    cols = Array(D_SO, D_S, D_FYT, D_KX, D_KY)
    For k = 0 To UBound(cols)
        v = datos(i, cols(k))
        If EsNumero(v) Then
            If CDbl(v) <= 0 Then r = Junta(r, NombreDe(cols(k)), ", ")
        End If
    Next k
    If Len(r) > 0 Then r = "tienen que ser mayores que cero: " & r
    v = datos(i, D_LO)
    If EsNumero(v) Then
        If CDbl(v) < 0 Then r = Junta(r, "lo no puede ser negativa", "; ")
    End If
    NoPositivos = r
End Function

Private Sub Poner(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant)
    If EsNumero(v) Then Nombre(nombreDefinido).Value = CDbl(v) Else CadLinkEtabs.DevolverCelda k
End Sub

Private Sub PonerMenosDos(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant)
    If EsNumero(v) Then
        If CDbl(v) >= 2 Then Nombre(nombreDefinido).Value = CDbl(v) - 2: Exit Sub
    End If
    CadLinkEtabs.DevolverCelda k
End Sub

Private Sub PonerSiNo(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant)
    Dim t As String
    If Not IsError(v) Then t = UCase(Trim(CStr(v)))
    If t = "SÍ" Then t = "SI"
    If t = "SI" Or t = "NO" Then Nombre(nombreDefinido).Value = t Else CadLinkEtabs.DevolverCelda k
End Sub

' Una varilla del renglón («#8»; un número solo, 8, también), si es de la lista de COLUMNA.
Private Sub PonerVarilla(ByVal nombreDefinido As String, ByVal k As Long, ByVal v As Variant, ByVal lista As String)
    Dim t As String
    If IsError(v) Or IsEmpty(v) Then CadLinkEtabs.DevolverCelda k: Exit Sub
    If EsNumero(v) Then t = ComoVarilla("#" & CStr(v), lista) Else t = ComoVarilla(CStr(v), lista)
    If Len(t) > 0 Then Nombre(nombreDefinido).Value = t Else CadLinkEtabs.DevolverCelda k
End Sub

' Un número de la hoja (también un texto que es número), y no un vacío ni un error.
Private Function EsNumero(ByVal v As Variant) As Boolean
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If VarType(v) = vbString Then
        If Len(Trim(v)) = 0 Then Exit Function
    End If
    EsNumero = IsNumeric(v)
End Function

' Las demandas de una columna, de sus renglones de _FUERZAS, en el orden de la lista (la de la lectura), como
' EnsambleDeColumnas.Combinaciones: cada una Array(nombre, «SI»/«NO», Pu, Mux inferior, Mux superior, Muy
' inferior, Muy superior, Vux, Vuy) en t y t·m, con Pu = −P, Mux = −M2, Muy = M3, Vux = V2 y Vuy = V3. Una
' combinación con un paso en cada extremo entra tal cual (Pu la de abajo, Vux y Vuy los de mayor magnitud de los
' dos extremos); con varios pasos en un extremo («Max» y «Min» de una envolvente o un espectro), como las ocho
' esquinas de la caja: con G = (máx + mín)/2 y S = (máx − mín)/2 de cada componente, P = GP ± SP, Mux = GMx ± SMx
' y Muy = GMy ± SMy en los dos extremos con el mismo juego de signos; Vuy va con el signo de Mux y Vux con el de
' Muy. Una combinación sin uno de sus dos extremos no entra.
Private Function Demandas(fzas As Variant, filas As Variant, sismo As Object, ByRef nd As Long) As Variant
    Dim d() As Variant, k As Long, f As Long, combo As String, vistas As String, s As String, b As Variant, t As Variant
    Dim sp As Variant, sx As Variant, sy As Variant, signos As Variant

    ReDim d(1 To 8 * (UBound(filas) + 1) + 1)
    nd = 0
    vistas = "|"
    signos = Array(1, -1)
    For k = 0 To UBound(filas)
        f = CLng(filas(k))
        combo = CStr(fzas(f, 3))
        If InStr(vistas, "|" & combo & "|") = 0 Then
            vistas = vistas & combo & "|"
            b = Extremo(fzas, filas, combo, "abajo")
            t = Extremo(fzas, filas, combo, "arriba")
            If b(0) > 0 And t(0) > 0 Then
                If sismo.Exists(CadLinkEtabs.SinEspacios(combo)) Then s = "SI" Else s = "NO"
                If Not b(1) And Not t(1) Then
                    nd = nd + 1
                    d(nd) = Array(combo, s, Mayor(b(2), b(3)), Mayor(b(4), b(5)), Mayor(t(4), t(5)), Mayor(b(6), b(7)), Mayor(t(6), t(7)), _
                                  Mayor(Mayor(b(8), b(9)), Mayor(t(8), t(9))), Mayor(Mayor(b(10), b(11)), Mayor(t(10), t(11))))
                Else
                    For Each sp In signos
                        For Each sx In signos
                            For Each sy In signos
                                nd = nd + 1
                                d(nd) = Array(combo & " (P" & Signo(sp) & " Mx" & Signo(sx) & " My" & Signo(sy) & ")", s, Esquina(b(2), b(3), sp), _
                                              Esquina(b(4), b(5), sx), Esquina(t(4), t(5), sx), Esquina(b(6), b(7), sy), Esquina(t(6), t(7), sy), _
                                              Esquina(b(8), b(9), sy), Esquina(b(10), b(11), sx))
                            Next sy
                        Next sx
                    Next sp
                End If
            End If
        End If
    Next k
    Demandas = d
End Function

' Un extremo de una combinación en la convención de COLUMNA: Array(renglones, varios pasos, Pu máx, Pu mín, Mux
' máx, Mux mín, Muy máx, Muy mín, Vux máx, Vux mín, Vuy máx, Vuy mín), con Pu = −P, Mux = −M2, Muy = M3, Vux = V2
' y Vuy = V3 de sus renglones de _FUERZAS (CombinacionesDelModelo.Envolver y Extremo.De de EnsambleDeColumnas).
Private Function Extremo(fzas As Variant, filas As Variant, ByVal combo As String, ByVal ubic As String) As Variant
    Dim r(0 To 11) As Variant, k As Long, f As Long, n As Long, pasos As String, paso As String, varios As Boolean, j As Long, v(0 To 4) As Double

    For k = 0 To UBound(filas)
        f = CLng(filas(k))
        If CStr(fzas(f, 3)) = combo And LCase(Trim(CStr(fzas(f, 4)))) = ubic Then
            paso = "|" & UCase(Trim(CStr(fzas(f, 5)))) & "|"
            If n = 0 Then
                pasos = paso
            ElseIf pasos <> paso Then
                varios = True
            End If
            v(0) = -Numero(fzas(f, 6)): v(1) = -Numero(fzas(f, 10)): v(2) = Numero(fzas(f, 11)): v(3) = Numero(fzas(f, 7)): v(4) = Numero(fzas(f, 8))
            For j = 0 To 4
                If n = 0 Then
                    r(2 + 2 * j) = v(j): r(3 + 2 * j) = v(j)
                Else
                    If v(j) > r(2 + 2 * j) Then r(2 + 2 * j) = v(j)
                    If v(j) < r(3 + 2 * j) Then r(3 + 2 * j) = v(j)
                End If
            Next j
            n = n + 1
        End If
    Next k
    r(0) = n
    r(1) = varios
    Extremo = r
End Function

' El de mayor magnitud con su signo (con empate, el primero), como EnsambleDeColumnas.Mayor.
Private Function Mayor(ByVal a As Double, ByVal b As Double) As Double
    If Abs(a) >= Abs(b) Then Mayor = a Else Mayor = b
End Function

' Una esquina de la caja: G ± S con G = (máx + mín)/2 y S = (máx − mín)/2 (EnsambleDeColumnas.Esquina).
Private Function Esquina(ByVal mx As Double, ByVal mn As Double, ByVal s As Long) As Double
    Esquina = ((mx + mn) / 2) + (s * (mx - mn) / 2)
End Function

Private Function Signo(ByVal s As Long) As String
    If s > 0 Then Signo = "+" Else Signo = "−"
End Function

' Las demandas en tandas de NCOMB (24) a lo más: todas juntas si caben. Si no, en cada tanda van la de menor y la
' de mayor Pu con sismo y la de mayor Pu (así el intervalo de Pu del cortante por capacidad, 8.4.6.1.1, y la Pu
' máxima del confinamiento y de 8.4.2.3 son los de todas) y las demás repartidas, cada tanda en el orden de la
' lista. Cada tanda es un arreglo de los números de sus demandas.
Private Function Tandas(d As Variant, ByVal nd As Long) As Variant
    Dim fija() As Boolean, k As Long, nf As Long, kmin As Long, kmax As Long, kall As Long, pu As Double
    Dim cupo As Long, nt As Long, t() As Variant, una() As Long, m As Long, j As Long, resto As Long, desde As Long, hasta As Long

    If nd <= NCOMB Then
        ReDim una(1 To nd)
        For k = 1 To nd
            una(k) = k
        Next k
        Tandas = Array(una)
        Exit Function
    End If

    ReDim fija(1 To nd)
    For k = 1 To nd
        pu = d(k)(2)
        If d(k)(1) = "SI" Then
            If kmin = 0 Then
                kmin = k
            ElseIf pu < d(kmin)(2) Then
                kmin = k
            End If
            If kmax = 0 Then
                kmax = k
            ElseIf pu > d(kmax)(2) Then
                kmax = k
            End If
        End If
        If kall = 0 Then
            kall = k
        ElseIf pu > d(kall)(2) Then
            kall = k
        End If
    Next k
    If kmin > 0 Then fija(kmin) = True
    If kmax > 0 Then fija(kmax) = True
    fija(kall) = True
    For k = 1 To nd
        If fija(k) Then nf = nf + 1
    Next k
    cupo = NCOMB - nf
    resto = nd - nf
    nt = (resto + cupo - 1) \ cupo
    ReDim t(0 To nt - 1)
    For j = 0 To nt - 1
        desde = j * cupo + 1
        hasta = desde + cupo - 1
        ReDim una(1 To NCOMB)
        m = 0
        resto = 0
        For k = 1 To nd
            If fija(k) Then
                m = m + 1: una(m) = k
            Else
                resto = resto + 1
                If resto >= desde And resto <= hasta Then m = m + 1: una(m) = k
            End If
        Next k
        ReDim Preserve una(1 To m)
        t(j) = una
    Next j
    Tandas = t
End Function

' Las demandas de una tanda en COMBINACIONES (los demás renglones, vacíos): nombre, sismo, Pu, Mux y Muy en los dos
' extremos, Vux y Vuy; βdns vacío (0.6, el de la hoja y el del motor) y la parte lateral de cada momento igual al
' momento (todo se amplifica con Fas si la columna no es restringida; en una restringida no cuenta).
Private Sub PonerCombinaciones(d As Variant, una As Variant)
    Dim cols As Variant, c As Long, k As Long, a() As Variant, m As Long, x As Variant
    cols = Array("co_kn", "co_ks", "co_kp", "co_kmxi", "co_kmxs", "co_kmyi", "co_kmys", "co_kvx", "co_kvy", "co_kbd", "co_klxi", "co_klxs", "co_klyi", "co_klys")
    m = UBound(una) - LBound(una) + 1
    For c = 0 To 13
        ReDim a(1 To NCOMB, 1 To 1)
        For k = 1 To NCOMB
            If k <= m Then
                x = d(una(LBound(una) + k - 1))
                If c <= 8 Then
                    a(k, 1) = x(c)
                ElseIf c = 9 Then
                    a(k, 1) = Empty
                Else
                    a(k, 1) = x(c - 7)
                End If
            Else
                a(k, 1) = Empty
            End If
        Next k
        Nombre(CStr(cols(c))).Value = a
    Next c
End Sub

' Cuáles de las revisiones de COLUMNA son una relación demanda/capacidad («D/C = …» en su columna C): las que
' cuentan para la revisión que gobierna.
Private Function DeRelacion(ws As Object, revisiones As Variant) As Variant
    Dim r() As Boolean, k As Long
    If IsEmpty(revisiones) Then DeRelacion = Empty: Exit Function
    ReDim r(1 To UBound(revisiones, 2))
    For k = 1 To UBound(revisiones, 2)
        r(k) = InStr(1, CStr(ws.Cells(revisiones(1, k), 3).NumberFormat), "D/C", vbTextCompare) > 0
    Next k
    DeRelacion = r
End Function

' La revisión de COLUMNA de mayor D/C ahora (de las que son una relación y dicen CUMPLE o NO CUMPLE): su nombre
' y su D/C, si es mayor que la que ya se tiene (de otra tanda).
Private Sub Gobierna(ws As Object, revisiones As Variant, esDC As Variant, ByRef nombreRev As String, ByRef valor As Double)
    Dim primera As Long, ultima As Long, cs As Variant, ds As Variant, k As Long, v As Variant, e As String, f As Long
    If IsEmpty(revisiones) Then Exit Sub
    primera = revisiones(1, 1): ultima = revisiones(1, UBound(revisiones, 2))
    cs = ws.Range(ws.Cells(primera, 3), ws.Cells(ultima, 3)).Value
    ds = ws.Range(ws.Cells(primera, 4), ws.Cells(ultima, 4)).Value
    For k = 1 To UBound(revisiones, 2)
        If esDC(k) Then
            f = revisiones(1, k) - primera + 1
            e = ""
            If Not IsError(ds(f, 1)) Then e = UCase(Trim(CStr(ds(f, 1))))
            v = cs(f, 1)
            If (e = "CUMPLE" Or e = "NO CUMPLE") And EsNumero(v) Then
                If CDbl(v) > valor Then valor = CDbl(v): nombreRev = revisiones(2, k)
            End If
        End If
    Next k
End Sub

' Lo que no cumple de varias tandas, sin repetir.
Private Function Unir(ByVal lista As String, ByVal uno As String) As String
    If InStr(" · " & lista & " · ", " · " & uno & " · ") > 0 Then Unir = lista: Exit Function
    Unir = lista & IIf(Len(lista) > 0, " · ", "") & uno
End Function

'========================================================================== APOYO
' El rango de un nombre definido del libro (resuelve en la hoja que diga el nombre).
Private Function Nombre(ByVal n As String) As Object
    Set Nombre = ThisWorkbook.Worksheets(H_COL).Range(n)
End Function

' El estado de una revisión de COLUMNA (CUMPLE, NO CUMPLE o N/A): la celda a la derecha de su relación.
Private Function EstadoDe(ByVal n As String) As String
    Dim v As Variant
    v = Nombre(n).Offset(0, 1).Value
    If Not IsError(v) Then EstadoDe = UCase(Trim(CStr(v)))
End Function

' Un número de la hoja (un texto que es número también); 0 si no lo es o da error.
Private Function Numero(ByVal v As Variant) As Double
    If IsError(v) Or IsEmpty(v) Then Exit Function
    If IsNumeric(v) Then Numero = CDbl(v)
End Function

Private Function Texto(ByVal v As Variant) As String
    If Not IsError(v) Then Texto = Trim(CStr(v))
End Function

' Que las hojas ETABS y _FUERZAS sean las que conoce este módulo: sus encabezados. Vacío si sí; si no, qué
' celda no dice lo que debería (una hoja cambiada no recibe renglones en otro lugar).
Private Function HojasConocidas(we As Object, wf As Object) As String
    Dim lugares As Variant, textos As Variant, i As Long, t As String
    lugares = Array("B14", "C14", "D14", "E14", "F14", "H14", "I14", "J14", "L14", "M14", "O14", "P14", "Q14", "R14", "T14", "U14", "V14", "W14", "X14", "Y14", _
                    "Z14", "AA14", "AC14", "AF14", "AG14", "AI14", "AJ14", "AL14", "AQ14", "AS14", "BA14", "BB14")
    textos = Array("Columna", "Piso", "Sección", "b (cm)", "h (cm)", "H (m)", "f'c (kg/cm²)", "Planta baja", "Varilla", "Barras en cada cara b", "Recubrimiento (cm)", _
                   "Estribo", "Grapa", "Ramas en x", "so (cm)", "s (cm)", "lo (cm)", "fyt (kg/cm²)", "Restringida para Mx", "k para Mx", "Fas para Mx", _
                   "Restringida para My", "Fas para My", "Muy máx (t·m)", "De dónde salen los datos (al leer)", "Resultado", "D/C flexocompresión", "V/VR cortante", _
                   "Revisiones que no cumplen", "Resultado", "Revisiones que no cumplen", "De dónde salen los datos (al leer)")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(we.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
    lugares = Array("B4", "C4", "D4", "E4", "F4", "G4", "L4")
    textos = Array("Columna", "Piso", "Combinación", "Extremo", "Paso", "P (t)", "M3 (t·m)")
    For i = 0 To UBound(lugares)
        t = Trim(CStr(wf.Range(lugares(i)).Value))
        If t <> textos(i) Then HojasConocidas = "en " & H_FZA & "!" & lugares(i) & " dice «" & t & "» y se esperaba «" & textos(i) & "»": Exit Function
    Next i
End Function
