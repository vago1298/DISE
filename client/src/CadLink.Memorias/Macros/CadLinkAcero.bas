Attribute VB_Name = "CadLinkAcero"
'==========================================================================================
' CadLinkAcero  -  todas las vigas de acero del modelo de ETABS o de SAP2000, de un jalón
'
' Escrito desde cero para CadLink. Este módulo no está en el libro ni se escribe en él: CadLink lo
' agrega EN MEMORIA, con CadLinkEtabs (lo que comparten los libros que leen de ETABS), a «Conexiones
' de Acero» cuando lee su proyecto de VBA (el libro se reconoce por su módulo ETABS_Vigas y sus hojas
' ETABS, REVISION DE VIGAS e IMCA5, no por el nombre del archivo) y lo corre con su intérprete, como
' los demás botones. El libro guardado y el que sale con «Exportar a Excel» llevan las macros de la
' empresa tal cual (el mismo xl/vbaProject.bin), y en Excel solo salen sus botones de siempre. El
' archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerTodasLasVigasDeAcero (hoja ETABS, «LEER DE ETABS TODAS LAS VIGAS DE ACERO»)
'       Un renglón por cada viga de acero del modelo abierto en ETABS, el mismo que escribe «1. LEER
'       VIGAS SELECCIONADAS EN ETABS» (LeerVigasSeleccionadasETABS de ETABS_Vigas) si se seleccionan, con
'       las combinaciones de C3 y C5 y los casos de Q3 a Q6: etiqueta, piso, nombre, sección, perfil de
'       IMCA5, L, Pu, Vu, Mu+ y Mu− con sus combinaciones, la deflexión con la combinación de servicio
'       y las cargas uniformes equivalentes. A la derecha, lo que agrega CadLink: el claro de la viga
'       (Y), su Lb (Z: la mayor separación entre sus secundarias o su claro, o la que ya había escrito el
'       usuario), Lb/L (AC, una fórmula), de qué programa, barra y archivo son Y y Z (AN, oculta) y de dónde
'       salió la Lb (AO, una fórmula que muestra AQ, oculta, o dice que es del usuario si Z no es la que se
'       leyó, AP, oculta). Una viga de acero es una barra cuya sección es de un
'       material de acero (Steel o formado en frío) y cuya orientación de diseño en ETABS es viga
'       (Beam: las horizontales; FrameObj.GetDesignOrientation), o una inclinada (Brace) cuya sección
'       IR dice «VIGA DE ACERO» en sus notas (los largueros de una cubierta a dos aguas). Las columnas y
'       los contravientos no se leen. Del piso más alto al más bajo y en cada piso por etiqueta (B2
'       antes que B10). Lo que no se puede revisar con la hoja REVISION DE VIGAS (una sección que no es
'       IR, un perfil que no está en IMCA5, una viga sin resultados) no se escribe: se cuenta y se dice
'       con su nombre. Todo en kgf-cm; al terminar, ETABS se queda con sus unidades y con lo que tenía
'       seleccionado para la salida.
'   LeerTodasLasVigasDeAceroDeSap2000 (hoja ETABS, «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO»)
'       Lo mismo con el modelo abierto en SAP2000 (la conexión es la de CadLinkModos). La API de SAP2000
'       no tiene pisos ni etiquetas, ni la lista de todas las barras de un jalón (GetAllFrames), ni la
'       orientación de diseño (GetDesignOrientation): cada barra se lee con GetNameList, GetPoints,
'       GetSection (su sección de análisis) y las coordenadas de sus nudos; en el renglón, la etiqueta
'       es el nombre de la barra y el piso, su elevación («Z = 3.50 m»); y una barra es viga por su
'       inclinación (la regla de Orientacion, la que ya era el respaldo con ETABS). Lo demás es lo mismo,
'       con las mismas llamadas, porque en eso las dos API son iguales: el material y la forma de la
'       sección, el perfil de IMCA5, la envolvente, la deflexión, las cargas equivalentes, las unidades
'       y la salida de vuelta.
'   CalcularTodasLasVigas (hoja ETABS)
'       Cada renglón de la hoja ETABS va a la hoja REVISION DE VIGAS con las reglas de «2. ENVIAR FILA
'       ACTIVA A REVISION DE VIGAS» (EnviarFila de ETABS_Vigas: los mismos datos, buscados por su
'       nombre en la columna B) y con la Lb de su renglón (columna Z; Cb, el acero y lo demás se quedan
'       como los tiene la hoja), se calcula y su resumen se escribe a la derecha (AD:AM): si cumple, lo
'       que no cumple, las D/C de flexión, cortante y deflexión, la que gobierna, el tipo de la sección,
'       la zona de pandeo lateral, la Lb con que se revisó y las observaciones. Al final REVISION DE
'       VIGAS queda como estaba. Los renglones de SAP2000 se calculan igual.
'
'   EL CLARO Y Lb. El claro de cada viga es el del modelo, de apoyo a apoyo; su Lb, al leer, la mayor
'   distancia entre dos puntos arriostrados seguidos a lo largo de ella: sus apoyos y cada punto donde le
'   llega una secundaria (o la cruza otra viga, o le llega un contraviento fuera de su plano). Sin
'   secundarias, su Lb es su claro. Lo explica la sección «EL CLARO Y LA Lb DE CADA VIGA», abajo. Las losas
'   y los muros no cuentan: una losa sostiene el patín a todo lo largo, y eso lo dice el usuario escribiendo
'   su Lb en el renglón. Al volver a leer el mismo modelo, la Lb que el usuario escribió (distinta de la que
'   se había leído, AP) se queda, por el programa, el nombre de la barra y el archivo del modelo (AN); la
'   que era la leída se vuelve a medir. La de otro archivo no se toma: un libro copiado de otra obra tiene
'   barras con los mismos nombres («12») que son otras vigas. La regla de antes («Lb de la hoja, sin pasar
'   de L») ya no existe: cada viga lleva la suya.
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
Private Const NC As Long = 23             ' columnas de un renglón: B..X (las que escribe la macro del libro)
Private Const COL_CLARO As Long = 25      ' Y: el claro de la viga en el modelo, de apoyo a apoyo
Private Const COL_LB As Long = 26         ' Z: su Lb (al leer, la mayor separación entre secundarias, o el claro; el usuario la cambia)
Private Const COL_CASOS As Long = 27      ' AA y AB: los casos y las combinaciones del modelo, como la macro
Private Const COL_RELLB As Long = 29      ' AC: Lb/L, una fórmula (con ella la app ve Lb como un dato que se escribe)
Private Const COL_RES As Long = 30        ' AD: aquí empieza el resumen
Private Const NRES As Long = 10           ' columnas del resumen: AD..AM
Private Const COL_LEIDA As Long = 40      ' AN (oculta): «ETABS 1174 | Edificio.EDB»: de qué programa, barra y archivo son Y y Z
Private Const COL_NOTALB As Long = 41     ' AO: de dónde salió la Lb (una fórmula: la nota de AQ, o que la escribió el usuario)
Private Const COL_LBLEIDA As Long = 42    ' AP (oculta): la Lb que se leyó (para saber si la de Z la escribió el usuario)
Private Const COL_TEXTOLB As Long = 43    ' AQ (oculta): la nota de la lectura, «separación entre secundarias: 3 tramos, el mayor de 2.40 m»
Private Const MARCA As String = "VIGA DE ACERO"
Private Const MAX_NOMBRES As Long = 30    ' cuántos nombres caben en un cuadro antes de decir «y N más»
Private Const PROGID_SAP As String = "CSI.SAP2000.API.SapObject"
Private Const TOLG As Double = 1#         ' cm: un nudo está sobre una barra si se aparta de ella esto o menos
Private Const COS_RECTA As Double = -0.9998   ' dos tramos siguen en línea recta si el ángulo entre ellos se aparta menos de 1.1° de 180°
Private Const SEN_ARRIOSTRA As Double = 0.1736 ' una barra arriostra de lado a una viga si se aparta 10° o más de su plano vertical
Private Const DIF_I As Double = 0.01      ' de dos vigas que se cruzan, sostiene la de I33 mayor en más de 1 %; si no, las dos siguen
Private Const CELDA As Double = 100#      ' cm: el lado de las celdas para buscar lo que toca a una barra (IndiceDeCeldas)
Private Const DESFASE As Double = 13.7    ' cm: cuánto se corren las celdas (los ejes redondos no caen en un borde)
Private Const MAX_CELDAS As Long = 400    ' una barra que ocuparía más celdas (una diagonal muy larga) se ve aparte
Private Const MAX_TRAMOS As Long = 200    ' cuántas barras puede tener una viga por cada lado

' Lo que es cada barra por su geometría (ClaseGeometrica) y lo que arriostra a una viga (TipoDeArriostre, sumados).
Private Const CL_NADA As Long = 0         ' sin largo
Private Const CL_HORIZONTAL As Long = 1   ' una viga
Private Const CL_VERTICAL As Long = 2     ' una columna
Private Const CL_INCLINADA As Long = 3    ' un contraviento (o un larguero inclinado)
Private Const AR_SECUNDARIA As Long = 1   ' una viga que le llega o la cruza y no es más fuerte
Private Const AR_TRABE As Long = 2        ' una viga más fuerte que la cruza a media barra (y la sostiene ahí)
Private Const AR_CONTRAVIENTO As Long = 4 ' una barra inclinada que llega fuera de su plano

' La orientación de diseño de ETABS (eFrameDesignOrientation), el tipo de sección (eFramePropType) y
' el tipo de material (eMatType). Los números son los mismos en SAP2000.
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
' cada viga van en el orden de CadLinkEtabs.Guardar (1 a 8).
Private vId As Long, vMu As Long, vVu As Long, vL As Long, vPerfil As Long, vOrigen As Long, vDelta As Long
Private vLb As Long, vCb As Long, vD As Long, vTipo As Long, vZona As Long, vCongruencia As Long
Private vFlexion As Long, vCortante As Long, vDeflexion As Long, vArea As Long, vFy As Long

' De qué programa se lee (Leer), «ETABS» o «SAP2000», y el archivo de su modelo (sin la carpeta).
Private gSap As Boolean, gPrograma As String, gArchivo As String

' Lo leído de cada viga (Calcular) y lo que se dice de ellas, para escribirlo al final (Escribir). Cada
' renglón lleva, después de sus NC datos, su claro (NC + 1), de cuántas barras es (NC + 2), su Lb (NC + 3) y
' de dónde salió (NC + 4). gSecciones: el área y el I33 de cada sección (AreaEInercia).
Private gFilas() As Variant, gClaves() As String, gN As Long, gPorSec As Object, gSinRes As Long, gSinResNom As String, gSinDef As Long, gSinDefNom As String
Private gSuyas As Long, gNoTomadas As Long, gPartidas As Long, gPartidasNom As String, gConSec As Long, gConSecNom As String, gSecciones As Object

' Todas las barras del modelo (BarrasDeEtabs o BarrasDeSap2000), en cm: nombre, sección, piso (o
' elevación), nudos y coordenadas de sus extremos.
Private bN As Long, bNom() As String, bSec() As String, bPis() As String, bP1() As String, bP2() As String
Private bX1() As Double, bY1() As Double, bZ1() As Double, bX2() As Double, bY2() As Double, bZ2() As Double

' Para el claro y la Lb (ClaroYLb): la clase de cada barra por su geometría y su sección de análisis; las barras
' que acaban en cada nudo (cNudos); lo que hace cada nudo con la viga que pasa por él (cJuntas) y si tiene apoyo
' (cApoyos), vistos una vez; las barras por celdas (cCeldas, y aparte las muy grandes), para ver lo que toca a una
' barra o pasa por un nudo, con su marca (cMarca, para ver cada barra una vez) y la lista de las que pasan (cPasan);
' lo calculado de cada viga, en cada una de sus barras; y los puntos arriostrados de la viga que se está viendo.
Private bClase() As Long, bSecA() As String
Private cNudos As Object, cJuntas As Object, cApoyos As Object, cCeldas As Object, cGrandes() As Long, cNGrandes As Long, cPasan() As Long
Private cMarca() As Long, cSello As Long
Private cHecho() As Boolean, cClaro() As Double, cTramos() As Long, cLb() As Double, cSegs() As Long, cTipos() As Long
Private cPos() As Double, cNPos As Long, cTiposPos As Long

'========================================================================== LEER DE ETABS O DE SAP2000
Public Sub LeerTodasLasVigasDeAcero()
    Leer False
End Sub

Public Sub LeerTodasLasVigasDeAceroDeSap2000()
    Leer True
End Sub

Private Sub Leer(ByVal sap As Boolean)
    Dim we As Object, sm As Object, t0 As Double, falta As String, faltan As String, msg As String, ok As Boolean, prev As Long
    Dim comboDef As String, txtDis As String, dis As Variant, servicio As Variant, ret As Long, i As Long, k As Long
    Dim nk As Long, combos() As String, nc_ As Long, casos() As String, lista() As String, grupo As String
    Dim lCD As Variant, lCM As Variant, lCV As Variant, faltaCaso As String, ppIncl As Boolean, nCargas As Long
    Dim etq As Object, clases As Object, cl As Variant, s As String, sAuto As String
    Dim noIR As Object, sinImca As Object, ilegibles As Object, sinAuto As Object, columnas As Long, contravientos As Long, otros As Long, porNota As Object
    Dim orient As Long, idx() As Long, vSec() As String, nV As Long, props As Object

    t0 = Timer
    gSap = sap
    If sap Then gPrograma = "SAP2000" Else gPrograma = "ETABS"
    gN = 0: gSinRes = 0: gSinResNom = "": gSinDef = 0: gSinDefNom = "": gSuyas = 0: gNoTomadas = 0: gPartidas = 0: gPartidasNom = "": bN = 0
    gConSec = 0: gConSecNom = ""
    Set gSecciones = CreateObject("Scripting.Dictionary")
    Set we = ThisWorkbook.Worksheets(H_ETB)
    falta = HojaEtabsConocida(we)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se leyó nada.", vbExclamation: Exit Sub

    If sap Then Set sm = SapModelDeSap2000() Else Set sm = CadLinkEtabs.SapModel()
    If sm Is Nothing Then Exit Sub
    gArchivo = ArchivoDelModelo(sm)
    If Not sm.GetModelIsLocked Then MsgBox "El modelo no tiene resultados. Corra el análisis en " & gPrograma & ".", vbExclamation: Exit Sub

    ' Las combinaciones, con las reglas de la macro del libro: la de servicio (C3) tiene que existir; las de
    ' diseño (C5) también, todas («*» o vacío: todas menos la de servicio). Los casos de Q3, Q5 y Q6 son
    ' opcionales: si uno no existe se lee todo menos las cargas equivalentes, y se dice.
    comboDef = Trim(CStr(we.Range("C3").Value))
    servicio = CadLinkEtabs.DeLaLista(sm, comboDef, faltan)
    If IsEmpty(servicio) Or Len(comboDef) = 0 Then
        MsgBox "La combinación de servicio '" & comboDef & "' no existe en el modelo." & vbCrLf & "Escriba en la celda C3 el nombre que usa " & gPrograma & ".", vbExclamation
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
                   "Revise el nombre en " & gPrograma & " o corrija la celda C5. No se leyó nada.", vbExclamation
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

    ' Todas las barras: nombre, sección, piso (o elevación), nudos y coordenadas; y sus etiquetas. Con eso
    ' se miden los claros y las Lb (PrepararClaros y ClaroYLb).
    Set etq = CreateObject("Scripting.Dictionary")
    If sap Then BarrasDeSap2000 sm, etq Else BarrasDeEtabs sm, etq
    PrepararClaros

    ' Cada sección se clasifica una vez (ClaseDeSeccion) y cada barra de acero se ve por su orientación
    ' de diseño: viga (Beam), o contraviento (Brace) con «VIGA DE ACERO» en las notas de su sección IR.
    Set clases = CreateObject("Scripting.Dictionary")
    Set noIR = CreateObject("Scripting.Dictionary")
    Set sinImca = CreateObject("Scripting.Dictionary")
    Set ilegibles = CreateObject("Scripting.Dictionary")
    Set sinAuto = CreateObject("Scripting.Dictionary")
    Set porNota = CreateObject("Scripting.Dictionary")
    If bN > 0 Then ReDim idx(1 To bN): ReDim vSec(1 To bN)
    For i = 0 To bN - 1
        s = bSec(i)
        cl = Clase(sm, clases, s)
        If cl(0) = C_AUTO Then
            ' La sección de análisis de esta barra, dentro de su lista (GetSection).
            s = "": sAuto = ""
            On Error Resume Next
            ret = -1
            ret = sm.FrameObj.GetSection(bNom(i), s, sAuto)
            If Err.Number <> 0 Or ret <> 0 Then s = ""
            Err.Clear
            On Error GoTo Falla
            If Len(s) = 0 Or s = bSec(i) Then
                cl = Array(C_NO)
                CadLinkEtabs.Contar sinAuto, bSec(i)
            Else
                cl = Clase(sm, clases, s)
                If cl(0) = C_AUTO Then cl = Array(C_NO): CadLinkEtabs.Contar sinAuto, bSec(i)
            End If
            ' Para ver, donde se cruzan dos vigas, cuál sostiene a la otra: el I33 de su sección de análisis.
            bSecA(i) = s
        End If
        If cl(0) = C_ILEGIBLE Then CadLinkEtabs.Contar ilegibles, s
        If cl(0) = C_IR Or cl(0) = C_NOIR Or cl(0) = C_SINIMCA Then
            orient = Orientacion(sm, bNom(i), bX1(i), bY1(i), bZ1(i), bX2(i), bY2(i), bZ2(i))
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

    ' Lo de cada viga: el renglón de la hoja ETABS, con las reglas de LeerVigasSeleccionadasETABS, y su claro.
    If nV > 0 Then
        Set props = CreateObject("Scripting.Dictionary")
        Calcular sm, nV, idx, vSec, bNom, bPis, bP1, bP2, bX1, bY1, bZ1, bX2, bY2, bZ2, etq, clases, props, dis, comboDef, lCD, lCM, lCV, nCargas, ppIncl
    End If
    ok = True

Restaurar:
    On Error Resume Next
    CadLinkEtabs.DevolverSalida sm
    CadLinkEtabs.DevolverUnidades sm, prev
    Err.Clear
    On Error GoTo 0
    If Not ok Then MsgBox "No se pudo leer el modelo de " & gPrograma & " (" & msg & ")." & vbCrLf & gPrograma & " se quedó con sus unidades y la hoja ETABS no cambió.", vbCritical: Exit Sub

    If nV = 0 Or gN = 0 Then
        msg = "No se leyó ninguna viga de acero: la hoja ETABS se quedó como estaba." & vbCrLf & vbCrLf
        If noIR.Count + sinImca.Count + ilegibles.Count + sinAuto.Count + gSinRes = 0 Then
            If sap Then
                msg = msg & "El modelo no tiene barras de acero horizontales. Se leen las barras cuya sección es de un material de acero (Steel) " & _
                      "y que son horizontales (SAP2000 no da la orientación de diseño: se ve por su inclinación, de hasta 10 %), y las inclinadas " & _
                      "cuya sección IR dice «" & MARCA & "» en sus notas (Define > Section Properties > Frame Sections > la sección > sus notas)."
            Else
                msg = msg & "El modelo no tiene barras de acero que ETABS diseñe como vigas. Se leen las barras cuya sección es de un material " & _
                      "de acero (Steel) y cuya orientación de diseño es viga (las horizontales), y las inclinadas cuya sección IR dice «" & MARCA & _
                      "» en sus notas (Define > Section Properties > Frame Sections > la sección > Notes)."
            End If
        Else
            msg = msg & Omitidos(noIR, sinImca, ilegibles, sinAuto)
        End If
        If columnas + contravientos + otros > 0 Then msg = msg & vbCrLf & vbCrLf & NoSonVigas(columnas, contravientos, otros)
        MsgBox msg, vbExclamation
        Exit Sub
    End If

    Escribir we, nk, combos, nc_, casos
    msg = gN & IIf(gN = 1, " viga de acero leída", " vigas de acero leídas") & " de " & gPrograma & " (" & Format(Timer - t0, "0.0") & " s):" & vbCrLf & CadLinkEtabs.PorClave(gPorSec)
    falta = Omitidos(noIR, sinImca, ilegibles, sinAuto)
    If Len(falta) > 0 Then msg = msg & vbCrLf & vbCrLf & falta
    If gSinDef > 0 Then msg = msg & vbCrLf & vbCrLf & "Sin deflexión de la combinación de servicio («sin resultado» en la columna O): " & gSinDefNom & Mas(gSinDef) & "."
    If porNota.Count > 0 Then msg = msg & vbCrLf & vbCrLf & "Inclinadas que se tratan como vigas por la nota «" & MARCA & "» de su sección: " & CadLinkEtabs.PorClave(porNota) & "."
    If columnas + contravientos + otros > 0 Then msg = msg & vbCrLf & vbCrLf & NoSonVigas(columnas, contravientos, otros)
    If Len(faltaCaso) > 0 Then
        msg = msg & vbCrLf & vbCrLf & "El caso de carga '" & faltaCaso & "' (celdas Q3 a Q6) no existe en el modelo: se leyeron Mu, Vu, L y la deflexión, " & _
              "pero no las cargas wCM, wCM,d y wCV. Los nombres de los casos del modelo quedaron en la columna AA."
    End If
    msg = msg & vbCrLf & vbCrLf & "Lb (columna «Lb (cm)»): la mayor separación entre los puntos donde está arriostrada cada viga, sus apoyos y " & _
          "donde le llegan las secundarias (o la cruza otra viga, o le llega un contraviento fuera de su plano); sin secundarias, su claro " & _
          "(columna «Claro (cm)», de apoyo a apoyo). De dónde salió cada una: columna «Lb: de dónde sale»."
    If gConSec > 0 Then
        msg = msg & " Con secundarias (su Lb es menor que su claro): " & gConSecNom & Mas(gConSec) & "."
    End If
    If gSuyas > 0 Then msg = msg & " " & IIf(gSuyas = 1, "Una viga se quedó con la Lb que ya tenía escrita", gSuyas & " vigas se quedaron con la Lb que ya tenían escrita") & " en la hoja (por su nombre)."
    msg = msg & " Donde el patín de compresión tenga soporte lateral (una losa o una lámina bien conectada), escriba su Lb en el renglón."
    If gNoTomadas > 0 Then
        msg = msg & " No se tomó la Lb escrita de " & IIf(gNoTomadas = 1, "un renglón que no es", gNoTomadas & " renglones que no son") & " de una viga de este modelo " & _
              "(de otro archivo, del botón 1 del libro o de una barra que ya no está): escríbala otra vez si sigue valiendo."
    End If
    If gPartidas > 0 Then
        msg = msg & vbCrLf & vbCrLf & "Vigas partidas en tramos en el modelo (su claro suma los tramos que siguen en línea recta por nudos que no " & _
              "la sostienen): " & gPartidasNom & Mas(gPartidas) & "."
    End If
    msg = msg & vbCrLf & vbCrLf & "Pulse «CALCULAR TODAS LAS VIGAS» para revisarlas con la hoja REVISION DE VIGAS."
    MsgBox msg, vbInformation
    Exit Sub

Falla:
    msg = "error " & Err.Number & ": " & Err.Description
    Resume Restaurar
End Sub

' Todos los frames de ETABS de un jalón (GetAllFrames: nombre, sección asignada, piso, nudos y coordenadas)
' y sus etiquetas y pisos (GetLabelNameList; si ETABS no los da así, Calcular los pide viga por viga).
Private Sub BarrasDeEtabs(sm As Object, etq As Object)
    Dim ret As Long, i As Long, nl As Long, nnl() As String, labs() As String, stos() As String
    Dim ang() As Double, dx1() As Double, dx2() As Double, dy1() As Double, dy2() As Double, dz1() As Double, dz2() As Double, card() As Long

    ret = sm.FrameObj.GetAllFrames(bN, bNom, bSec, bPis, bP1, bP2, bX1, bY1, bZ1, bX2, bY2, bZ2, ang, dx1, dx2, dy1, dy2, dz1, dz2, card)
    If ret <> 0 Then Err.Raise 1004, , "ETABS no dio la lista de frames (FrameObj.GetAllFrames)"
    On Error Resume Next
    ret = -1
    ret = sm.FrameObj.GetLabelNameList(nl, nnl, labs, stos)
    If Err.Number <> 0 Or ret <> 0 Then nl = 0
    Err.Clear
    On Error GoTo 0
    For i = 0 To nl - 1
        If Not etq.Exists(nnl(i)) Then etq.Add nnl(i), Array(labs(i), stos(i))
    Next i
End Sub

' Todos los frames de SAP2000. Su API no tiene GetAllFrames, ni pisos ni etiquetas: los nombres
' (GetNameList) y, de cada barra, sus nudos (GetPoints), su sección de análisis (GetSection: con una lista
' de selección automática, la que usó el último análisis) y las coordenadas de sus nudos
' (GetCoordCartesian, una vez por nudo). En el renglón, la etiqueta es el nombre de la barra y el piso, su
' elevación.
Private Sub BarrasDeSap2000(sm As Object, etq As Object)
    Dim ret As Long, i As Long, p1 As String, p2 As String, s As String, sAuto As String, nudos As Object, c As Variant

    bN = 0
    ret = sm.FrameObj.GetNameList(bN, bNom)
    If ret <> 0 Then Err.Raise 1004, , "SAP2000 no dio la lista de frames (FrameObj.GetNameList)"
    If bN = 0 Then Exit Sub
    ReDim bSec(0 To bN - 1): ReDim bPis(0 To bN - 1): ReDim bP1(0 To bN - 1): ReDim bP2(0 To bN - 1)
    ReDim bX1(0 To bN - 1): ReDim bY1(0 To bN - 1): ReDim bZ1(0 To bN - 1)
    ReDim bX2(0 To bN - 1): ReDim bY2(0 To bN - 1): ReDim bZ2(0 To bN - 1)
    Set nudos = CreateObject("Scripting.Dictionary")
    For i = 0 To bN - 1
        p1 = "": p2 = ""
        ret = sm.FrameObj.GetPoints(bNom(i), p1, p2)
        If ret <> 0 Then Err.Raise 1004, , "SAP2000 no dio los nudos de la barra " & bNom(i) & " (FrameObj.GetPoints)"
        s = "": sAuto = ""
        On Error Resume Next
        ret = -1
        ret = sm.FrameObj.GetSection(bNom(i), s, sAuto)
        If Err.Number <> 0 Or ret <> 0 Then s = ""
        Err.Clear
        On Error GoTo 0
        bSec(i) = s: bP1(i) = p1: bP2(i) = p2
        c = Coordenadas(sm, nudos, p1)
        bX1(i) = c(0): bY1(i) = c(1): bZ1(i) = c(2)
        c = Coordenadas(sm, nudos, p2)
        bX2(i) = c(0): bY2(i) = c(1): bZ2(i) = c(2)
        bPis(i) = Elevacion(bZ1(i), bZ2(i))
        If Not etq.Exists(bNom(i)) Then etq.Add bNom(i), Array(bNom(i), bPis(i))
    Next i
End Sub

' Las coordenadas de un nudo (en las unidades actuales: cm), del diccionario o pedidas una vez.
Private Function Coordenadas(sm As Object, nudos As Object, ByVal p As String) As Variant
    Dim x As Double, y As Double, z As Double, ret As Long
    If nudos.Exists(p) Then Coordenadas = nudos(p): Exit Function
    ret = sm.PointObj.GetCoordCartesian(p, x, y, z)
    If ret <> 0 Then Err.Raise 1004, , gPrograma & " no dio las coordenadas del nudo " & p & " (PointObj.GetCoordCartesian)"
    nudos.Add p, Array(x, y, z)
    Coordenadas = nudos(p)
End Function

' Lo que va en la columna del piso de una viga de SAP2000, que no tiene pisos: su elevación, «Z = 3.50 m»
' («Z = 3.50 a 4.20 m» en una inclinada).
Private Function Elevacion(ByVal za As Double, ByVal zb As Double) As String
    Dim t As Double
    If zb < za Then t = za: za = zb: zb = t
    If zb - za <= TOLG Then
        Elevacion = "Z = " & Format(za / 100, "0.00") & " m"
    Else
        Elevacion = "Z = " & Format(za / 100, "0.00") & " a " & Format(zb / 100, "0.00") & " m"
    End If
End Function

' El SapModel del SAP2000 abierto, o Nothing (y el aviso). Como SapModelDeSap2000 de CadLinkModos:
' GetObject y, si no responde, el Helper de la API. En CadLink las dos recorren la secuencia de conexión
' completa (la de STRUCTURAL DESIGN).
Private Function SapModelDeSap2000() As Object
    Dim app As Object, sm As Object

    On Error Resume Next
    Set app = GetObject(, PROGID_SAP)
    If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    If app Is Nothing Then
        Set app = CreateObject("SAP2000v1.Helper").GetObject(PROGID_SAP)
        If Err.Number <> 0 Then Err.Clear: Set app = Nothing
    End If
    If Not app Is Nothing Then
        Set sm = app.SapModel
        If Err.Number <> 0 Then Err.Clear: Set sm = Nothing
    End If
    On Error GoTo 0

    If sm Is Nothing Then MsgBox "No se encontró SAP2000 abierto.", vbExclamation
    Set SapModelDeSap2000 = sm
End Function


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
' material (PropFrame.GetMaterial y su tipo, PropMaterial.GetMaterial); de una I, sus notas y su
' material (DatosDeI) y su perfil de IMCA5 con PerfilIMCA5 del libro, la misma regla del botón 1.
Private Function ClaseDeSeccion(sm As Object, ByVal s As String) As Variant
    Dim tipo As Long, ret As Long, conForma As Boolean, leida As Boolean, mat As String, tm As Long, color As Long, notas As String, guid As String
    Dim conI As Boolean, matI As String, notasI As String, perfil As String

    If Len(Trim(s)) = 0 Or UCase(Trim(s)) = "NONE" Then ClaseDeSeccion = Array(C_NO, "", "", ""): Exit Function
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetTypeOAPI(s, tipo)
    conForma = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    If conForma And tipo = SEC_AUTO Then ClaseDeSeccion = Array(C_AUTO, "", "", ""): Exit Function
    If conForma And tipo = SEC_I Then conI = DatosDeI(sm, s, matI, notasI)
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetMaterial(s, mat)
    leida = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    ' Si PropFrame.GetMaterial no contesta, el material de una I es el de sus datos.
    If Not leida And conI Then
        mat = matI
        leida = (Len(mat) > 0)
    End If
    If leida Then
        On Error Resume Next
        ret = -1
        ret = sm.PropMaterial.GetMaterial(mat, tm, color, notas, guid)
        leida = (Err.Number = 0 And ret = 0)
        Err.Clear
        On Error GoTo 0
    End If
    If Not leida Then ClaseDeSeccion = Array(C_ILEGIBLE, "", "", ""): Exit Function
    If tm <> MAT_ACERO And tm <> MAT_FRIO Then ClaseDeSeccion = Array(C_NO, "", "", mat): Exit Function
    If Not conForma Then ClaseDeSeccion = Array(C_ILEGIBLE, "", "", mat): Exit Function
    If tipo <> SEC_I Then ClaseDeSeccion = Array(C_NOIR, "", "", mat): Exit Function
    perfil = CStr(Application.Run("ETABS_Vigas.PerfilIMCA5", s))
    If Len(perfil) = 0 Then ClaseDeSeccion = Array(C_SINIMCA, "", notasI, mat) Else ClaseDeSeccion = Array(C_IR, perfil, notasI, mat)
End Function

' El material y las notas de una sección I: PropFrame.GetISection, que es como se llama en ETABS (desde
' 2015) y en SAP2000; GetI, el nombre de las versiones viejas, si GetISection no está. Falso si ninguna
' contesta (la sección se queda sin notas: un larguero inclinado no se lee por la nota).
Private Function DatosDeI(sm As Object, ByVal s As String, ByRef mat As String, ByRef notas As String) As Boolean
    Dim fn As String, t3 As Double, t2 As Double, tf As Double, tw As Double, t2b As Double, tfb As Double, color As Long, guid As String, ret As Long

    mat = "": notas = ""
    On Error Resume Next
    ret = -1
    ret = sm.PropFrame.GetISection(s, fn, mat, t3, t2, tf, tw, t2b, tfb, color, notas, guid)
    If Err.Number <> 0 Or ret <> 0 Then
        Err.Clear
        mat = "": notas = ""
        ret = -1
        ret = sm.PropFrame.GetI(s, fn, mat, t3, t2, tf, tw, t2b, tfb, color, notas, guid)
    End If
    DatosDeI = (Err.Number = 0 And ret = 0)
    Err.Clear
    On Error GoTo 0
    If Not DatosDeI Then mat = "": notas = ""
End Function

' La orientación de diseño de una barra (FrameObj.GetDesignOrientation, de ETABS: SAP2000 no la tiene).
' Si no se tiene, por su geometría: columna si la parte vertical es al menos 0.7 del largo, viga si es a lo
' más 0.1 (una pendiente de hasta 10 %), contraviento entre las dos. Esa regla está adaptada de
' motor/etabs/oapi/extractor_completo.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia
' MIT; ver AGRADECIMIENTOS.md).
Private Function Orientacion(sm As Object, ByVal nombre As String, ByVal xa As Double, ByVal ya As Double, ByVal za As Double, _
                             ByVal xb As Double, ByVal yb As Double, ByVal zb As Double) As Long
    Dim o As Long, ret As Long, largo As Double
    If Not gSap Then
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
    End If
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

'========================================================================== EL CLARO Y LA Lb DE CADA VIGA
' EL CLARO. Una viga va de apoyo a apoyo: es su barra y las que la siguen en línea recta por nudos que no la
' sostienen (BarrasDeLaViga y Sigue). Un nudo sostiene a la viga que pasa por él (Junta) si:
'   - tiene un apoyo (una restricción, PointObj.GetRestraint);
'   - le llega o pasa por él una columna o una barra inclinada (un contraviento);
'   - pasa por él otra viga más fuerte, de una pieza o en dos barras en línea: la de mayor I33 (el de su sección).
' No la sostiene una viga que le llega y ahí acaba: es una secundaria, que se apoya en ella y no al revés, con la
' viga partida en ese nudo o de una pieza. De dos vigas que se cruzan y siguen las dos, sostiene la de mayor I33; si
' son iguales (la misma sección, o una diferencia de DIF_I o menos), ninguna sostiene a la otra: las dos siguen, y
' cada una arriostra a la otra en el cruce. Así, en una viga que se partió en tramos donde no la sostiene nada (un
' eje sin columna, una barra dividida para ponerle una carga, donde le llega una secundaria) el claro sigue: medir
' solo el tramo daría una Lb más corta que la de verdad, del lado inseguro. Las losas y los muros no cuentan.
'
' LA Lb. La mayor distancia entre dos puntos arriostrados seguidos a lo largo de la viga (ClaroYLb): sus extremos
' (los apoyos del claro) y cada punto entre ellos donde una barra la arriostra lateralmente (Lateral): una viga que
' le llega o la cruza (una secundaria; o una trabe más fuerte que la cruza a media barra y la sostiene ahí) o un
' contraviento, si la barra se aparta 10° o más del plano vertical de la viga. No la arriostran las columnas (no la
' detienen de lado; si la sostienen, son un extremo del claro) ni un contraviento en el plano vertical de la viga
' (el de un marco en V invertida, que la sostiene de abajo). Cuenta lo que la toca entre los extremos de una de sus
' barras, por la geometría a TOLG o menos (Toques): la secundaria que llega a la trabe de una pieza, que ETABS divide
' por dentro ahí. Dos barras que se cruzan sin un nudo en el cruce cuentan con ETABS, que las une ahí al analizar
' (salvo que a una se le quite la división automática); con SAP2000 no, porque SAP2000 solo las une si se dividen en
' el cruce o tienen la división automática, y sin unirlas el modelo corre igual. Todas las barras de una viga llevan
' su claro y su Lb: partida en los nudos de sus secundarias da lo mismo que de una pieza.

' Lo de cada barra que usan el claro y la Lb: su clase por su geometría (ClaseGeometrica), su sección de análisis
' (la cambia Leer en las de selección automática), las barras que acaban en cada nudo y lo ya calculado de cada viga.
' Las celdas (IndiceDeCeldas) se arman después, solo si hacen falta.
Private Sub PrepararClaros()
    Dim i As Long, claves As Variant, j As Long
    Set cNudos = CreateObject("Scripting.Dictionary")
    Set cJuntas = CreateObject("Scripting.Dictionary")
    Set cApoyos = CreateObject("Scripting.Dictionary")
    Set cCeldas = Nothing
    cNGrandes = 0: cSello = 0
    If bN = 0 Then Exit Sub
    ReDim bClase(0 To bN - 1): ReDim bSecA(0 To bN - 1): ReDim cMarca(0 To bN - 1)
    ReDim cHecho(0 To bN - 1): ReDim cClaro(0 To bN - 1): ReDim cTramos(0 To bN - 1)
    ReDim cLb(0 To bN - 1): ReDim cSegs(0 To bN - 1): ReDim cTipos(0 To bN - 1)
    For i = 0 To bN - 1
        bClase(i) = ClaseGeometrica(i)
        bSecA(i) = bSec(i)
        AlNudo bP1(i), i
        If bP2(i) <> bP1(i) Then AlNudo bP2(i), i
    Next i
    ' Cada lista, ya partida, para no partirla en cada nudo.
    claves = cNudos.Keys
    For j = 0 To cNudos.Count - 1
        cNudos(claves(j)) = Split(CStr(cNudos(claves(j))), ",")
    Next j
End Sub

Private Sub AlNudo(ByVal nudo As String, ByVal i As Long)
    If cNudos.Exists(nudo) Then
        cNudos(nudo) = cNudos(nudo) & "," & i
    Else
        cNudos.Add nudo, CStr(i)
    End If
End Sub

' La clase de una barra por su geometría, con la regla de Orientacion (la misma con ETABS y con SAP2000): vertical si
' su parte vertical es al menos 0.7 de su largo, horizontal si es a lo más 0.1, inclinada entre las dos.
Private Function ClaseGeometrica(ByVal i As Long) As Long
    Dim largo As Double, dz As Double
    largo = LargoDe(i)
    dz = Abs(bZ2(i) - bZ1(i))
    If largo <= TOLG Then
        ClaseGeometrica = CL_NADA
    ElseIf dz >= 0.7 * largo Then
        ClaseGeometrica = CL_VERTICAL
    ElseIf dz <= 0.1 * largo Then
        ClaseGeometrica = CL_HORIZONTAL
    Else
        ClaseGeometrica = CL_INCLINADA
    End If
End Function

Private Function LargoDe(ByVal i As Long) As Double
    LargoDe = Sqr((bX2(i) - bX1(i)) ^ 2 + (bY2(i) - bY1(i)) ^ 2 + (bZ2(i) - bZ1(i)) ^ 2)
End Function

' El claro y la Lb de la viga de la barra i, una vez por viga (van a todas sus barras): sus barras, su claro (la suma),
' y los puntos arriostrados a lo largo de ella: sus extremos, los nudos entre sus barras donde algo la arriostra
' (Junta) y lo que la toca entre los extremos de cada barra (Toques). Lb es la mayor separación entre dos seguidos.
Private Sub ClaroYLb(sm As Object, ByVal i As Long)
    Dim barras() As Long, desde1() As Boolean, m As Long, k As Long, o() As Double, j As Variant, sep As Double, lb As Double
    Dim segs As Long, previo As Double, q As Long, r As Long
    If cHecho(i) Then Exit Sub
    m = BarrasDeLaViga(sm, i, barras, desde1)
    ReDim o(0 To m)
    For k = 0 To m - 1
        o(k + 1) = o(k) + LargoDe(barras(k))
    Next k
    cNPos = 0: cTiposPos = 0
    ReDim cPos(1 To 16)
    MasPunto 0
    MasPunto o(m)
    For k = 1 To m - 1
        j = Junta(sm, NudoComun(barras(k - 1), barras(k)), barras(k - 1), barras(k))
        If j(1) <> 0 Then
            MasPunto o(k)
            cTiposPos = cTiposPos Or j(1)
        End If
    Next k
    For k = 0 To m - 1
        Toques sm, barras(k), desde1(k), o(k)
    Next k
    ' En orden; dos puntos a TOLG o menos son el mismo.
    OrdenarPuntos
    previo = cPos(1)
    For q = 2 To cNPos
        sep = cPos(q) - previo
        If sep > TOLG Then
            segs = segs + 1
            If sep > lb Then lb = sep
            previo = cPos(q)
        End If
    Next q
    If segs <= 1 Then segs = 1: lb = o(m): cTiposPos = 0
    For k = 0 To m - 1
        r = barras(k)
        cHecho(r) = True: cClaro(r) = o(m): cTramos(r) = m: cLb(r) = lb: cSegs(r) = segs: cTipos(r) = cTiposPos
    Next k
End Sub

Private Sub MasPunto(ByVal v As Double)
    cNPos = cNPos + 1
    If cNPos > UBound(cPos) Then ReDim Preserve cPos(1 To 2 * cNPos)
    cPos(cNPos) = v
End Sub

Private Sub OrdenarPuntos()
    Dim a As Long, b As Long, v As Double
    For a = 2 To cNPos
        v = cPos(a)
        b = a - 1
        Do While b >= 1
            If cPos(b) <= v Then Exit Do
            cPos(b + 1) = cPos(b)
            b = b - 1
        Loop
        cPos(b + 1) = v
    Next a
End Sub

' De dónde salió la Lb de una viga, para su renglón: «separación entre secundarias: 3 tramos, el mayor de 2.40 m», o
' «el claro: no le llegan secundarias». «trabes»: las más fuertes que la cruzan a media barra (una secundaria
' continua sobre varias trabes); «contravientos»: los que llegan fuera de su plano.
Private Function NotaDeLb(ByVal segs As Long, ByVal lb As Double, ByVal tipos As Long) As String
    Dim q As String
    If segs <= 1 Or tipos = 0 Then NotaDeLb = "el claro: no le llegan secundarias": Exit Function
    If (tipos And AR_SECUNDARIA) <> 0 Then q = "secundarias"
    If (tipos And AR_TRABE) <> 0 Then q = q & IIf(Len(q) > 0, IIf((tipos And AR_CONTRAVIENTO) <> 0, ", ", " y "), "") & "trabes"
    If (tipos And AR_CONTRAVIENTO) <> 0 Then q = q & IIf(Len(q) > 0, " y ", "") & "contravientos"
    NotaDeLb = "separación entre " & q & ": " & segs & " tramos, el mayor de " & Format(lb / 100, "0.00") & " m"
End Function

' Las barras de la viga de la barra i, de un extremo al otro (barras), y si cada una va de su nudo 1 a su nudo 2 en ese
' orden (desde1); regresa cuántas son.
Private Function BarrasDeLaViga(sm As Object, ByVal i As Long, ByRef barras() As Long, ByRef desde1() As Boolean) As Long
    Dim izq() As Long, izq1() As Boolean, der() As Long, der1() As Boolean, nI As Long, nD As Long, lado As Long
    Dim nudo As String, actual As Long, sig As Long, k As Long, m As Long
    ReDim izq(1 To MAX_TRAMOS): ReDim izq1(1 To MAX_TRAMOS): ReDim der(1 To MAX_TRAMOS): ReDim der1(1 To MAX_TRAMOS)
    For lado = 1 To 2
        actual = i
        If lado = 1 Then nudo = bP1(i) Else nudo = bP2(i)
        Do
            sig = Sigue(sm, nudo, actual)
            If sig < 0 Or sig = i Then Exit Do
            If lado = 1 Then
                If nI >= MAX_TRAMOS Then Exit Do
                nI = nI + 1
                izq(nI) = sig: izq1(nI) = (bP2(sig) = nudo)
            Else
                If nD >= MAX_TRAMOS Then Exit Do
                nD = nD + 1
                der(nD) = sig: der1(nD) = (bP1(sig) = nudo)
            End If
            If bP1(sig) = nudo Then nudo = bP2(sig) Else nudo = bP1(sig)
            actual = sig
        Loop
    Next lado
    m = nI + 1 + nD
    ReDim barras(0 To m - 1): ReDim desde1(0 To m - 1)
    For k = 1 To nI
        barras(nI - k) = izq(k): desde1(nI - k) = izq1(k)
    Next k
    barras(nI) = i: desde1(nI) = True
    For k = 1 To nD
        barras(nI + k) = der(k): desde1(nI + k) = der1(k)
    Next k
    BarrasDeLaViga = m
End Function

' La barra que sigue a «actual» por el nudo (la que acaba en él en línea recta con ella), si el nudo no la sostiene
' (Junta); -1 si ahí acaba el claro.
Private Function Sigue(sm As Object, ByVal nudo As String, ByVal actual As Long) As Long
    Dim lista As Variant, k As Long, c As Long, j As Variant
    Sigue = -1
    If Not cNudos.Exists(nudo) Then Exit Function
    lista = cNudos(nudo)
    For k = 0 To UBound(lista)
        c = CLng(lista(k))
        If c <> actual Then
            If EnLineaRecta(nudo, actual, c) Then
                j = Junta(sm, nudo, actual, c)
                If Not j(0) Then Sigue = c
                Exit Function
            End If
        End If
    Next k
End Function

' Lo que hace el nudo con la viga que pasa por él en las barras a y b (las dos acaban en él, en línea recta):
' Array(si la sostiene, qué la arriostra ahí). La sostiene (ahí acaba su claro): una columna o una barra inclinada que
' acaba en él o pasa por él; otra viga más fuerte que pasa por él, de una pieza o en dos barras en línea; o un apoyo.
' Una viga que acaba en él sin seguir no la sostiene (se apoya en ella). Si no la sostiene, lo que la arriostra ahí: lo
' que acaba en él o pasa por él y se aparta de su plano (Lateral y TipoDeArriostre; 0 si nada). Se ve una vez por nudo
' y viga; el apoyo, al final y solo si hace falta (es una llamada al programa por nudo).
Private Function Junta(sm As Object, ByVal nudo As String, ByVal a As Long, ByVal b As Long) As Variant
    Dim clave As String, lista As Variant, k As Long, c As Long, d As Long, fuerza As Double, sostiene As Boolean, arr As Long, nP As Long
    Dim pt As Variant, r As Variant
    If a > b Then k = a: a = b: b = k
    clave = nudo & "|" & a & "|" & b
    If cJuntas.Exists(clave) Then Junta = cJuntas(clave): Exit Function
    fuerza = FuerzaDe(sm, a, b)
    lista = cNudos(nudo)
    For k = 0 To UBound(lista)
        c = CLng(lista(k))
        If c <> a And c <> b And bClase(c) <> CL_NADA Then
            If bClase(c) <> CL_HORIZONTAL Then
                sostiene = True
            Else
                d = EnLineaConOtra(nudo, c, a, b)
                If d >= 0 Then
                    If MasFuerte(FuerzaDe(sm, c, d), fuerza) Then sostiene = True
                End If
                If Not sostiene Then
                    If Lateral(c, a) Then arr = arr Or TipoDeArriostre(sm, c, fuerza)
                End If
            End If
        End If
        If sostiene Then Exit For
    Next k
    If Not sostiene Then
        pt = NudoXYZ(nudo, a)
        nP = QuePasan(pt, a, b)
        For k = 1 To nP
            c = cPasan(k)
            If bClase(c) <> CL_HORIZONTAL Then
                sostiene = True
            ElseIf MasFuerte(FuerzaDe(sm, c, c), fuerza) Then
                sostiene = True
            ElseIf Lateral(c, a) Then
                arr = arr Or TipoDeArriostre(sm, c, fuerza)
            End If
            If sostiene Then Exit For
        Next k
    End If
    If Not sostiene Then sostiene = Apoyado(sm, nudo)
    If sostiene Then arr = 0
    r = Array(sostiene, arr)
    cJuntas.Add clave, r
    Junta = r
End Function

' Otra barra que acaba en el nudo en línea recta con la barra c (las dos son una viga que pasa por él), fuera de a y b;
' -1 si no hay.
Private Function EnLineaConOtra(ByVal nudo As String, ByVal c As Long, ByVal a As Long, ByVal b As Long) As Long
    Dim lista As Variant, k As Long, d As Long
    EnLineaConOtra = -1
    lista = cNudos(nudo)
    For k = 0 To UBound(lista)
        d = CLng(lista(k))
        If d <> a And d <> b And d <> c Then
            If EnLineaRecta(nudo, c, d) Then EnLineaConOtra = d: Exit Function
        End If
    Next k
End Function

' Si la barra c arriostra lateralmente a la viga de la barra a donde la toca: si se aparta SEN_ARRIOSTRA o más (10°)
' del plano vertical de la viga. Una columna nunca: va en el plano vertical de cualquier viga.
Private Function Lateral(ByVal c As Long, ByVal a As Long) As Boolean
    Dim ux As Double, uy As Double, h As Double, dx As Double, dy As Double, dz As Double, largo As Double
    If bClase(c) = CL_NADA Or bClase(c) = CL_VERTICAL Then Exit Function
    ux = bX2(a) - bX1(a): uy = bY2(a) - bY1(a)
    h = Sqr(ux * ux + uy * uy)
    If h <= TOLG Then Exit Function
    dx = bX2(c) - bX1(c): dy = bY2(c) - bY1(c): dz = bZ2(c) - bZ1(c)
    largo = Sqr(dx * dx + dy * dy + dz * dz)
    ' La parte de c en la dirección horizontal perpendicular a la viga, (−uy, ux)/h.
    Lateral = (Abs(ux * dy - uy * dx) >= SEN_ARRIOSTRA * h * largo)
End Function

' Qué es la barra c que arriostra a una viga de fuerza «fuerza» (Lateral ya lo vio): AR_CONTRAVIENTO si es inclinada;
' una horizontal, AR_TRABE si es más fuerte que la viga (la cruza y la sostiene ahí) o AR_SECUNDARIA si no.
Private Function TipoDeArriostre(sm As Object, ByVal c As Long, ByVal fuerza As Double) As Long
    If bClase(c) = CL_INCLINADA Then
        TipoDeArriostre = AR_CONTRAVIENTO
    ElseIf bClase(c) = CL_HORIZONTAL Then
        If MasFuerte(FuerzaDe(sm, c, c), fuerza) Then TipoDeArriostre = AR_TRABE Else TipoDeArriostre = AR_SECUNDARIA
    End If
End Function

' La fuerza de una viga en un nudo, para ver cuál de dos sostiene a la otra: el mayor I33 de sus barras a y b ahí (el
' de su sección de análisis, PropFrame.GetSectProps); -1 si de alguna no se sabe.
Private Function FuerzaDe(sm As Object, ByVal a As Long, ByVal b As Long) As Double
    Dim fa As Double, fb As Double
    fa = Inercia(sm, a)
    fb = fa
    If b <> a Then fb = Inercia(sm, b)
    If fa < 0 Or fb < 0 Then
        FuerzaDe = -1
    ElseIf fa >= fb Then
        FuerzaDe = fa
    Else
        FuerzaDe = fb
    End If
End Function

' Si una viga de fuerza f1 es más fuerte que una de f2: su I33 es mayor en más de DIF_I. Si de una no se sabe, ninguna
' es más fuerte (las dos siguen: su claro sale más largo, del lado seguro).
Private Function MasFuerte(ByVal f1 As Double, ByVal f2 As Double) As Boolean
    If f1 > 0 And f2 > 0 Then MasFuerte = (f1 > f2 * (1 + DIF_I))
End Function

' El I33 de la sección de análisis de la barra i; -1 si no se sabe.
Private Function Inercia(sm As Object, ByVal i As Long) As Double
    Dim sp As Variant
    sp = AreaEInercia(sm, bSecA(i))
    If sp(1) > 0 Then Inercia = sp(1) Else Inercia = -1
End Function

' El área y el I33 de una sección (PropFrame.GetSectProps), pedidos una vez por sección para el claro (Inercia) y para
' la deflexión (Propiedades): Array(A, I33), con ceros si no contesta.
Private Function AreaEInercia(sm As Object, ByVal s As String) As Variant
    Dim ret As Long, a As Double, as2 As Double, as3 As Double, tors As Double, i22 As Double, i33 As Double, s22 As Double, s33 As Double
    Dim z22 As Double, z33 As Double, r22 As Double, r33 As Double
    If gSecciones.Exists(s) Then AreaEInercia = gSecciones(s): Exit Function
    If Len(s) > 0 Then
        On Error Resume Next
        ret = -1
        ret = sm.PropFrame.GetSectProps(s, a, as2, as3, tors, i22, i33, s22, s33, z22, z33, r22, r33)
        If Err.Number <> 0 Or ret <> 0 Then a = 0: i33 = 0
        Err.Clear
        On Error GoTo 0
    End If
    gSecciones.Add s, Array(a, i33)
    AreaEInercia = gSecciones(s)
End Function

' El nudo que comparten dos barras seguidas de una viga.
Private Function NudoComun(ByVal a As Long, ByVal b As Long) As String
    If bP1(a) = bP1(b) Or bP1(a) = bP2(b) Then NudoComun = bP1(a) Else NudoComun = bP2(a)
End Function

' Las coordenadas del nudo, de la barra a que acaba en él: Array(x, y, z).
Private Function NudoXYZ(ByVal nudo As String, ByVal a As Long) As Variant
    If bP1(a) = nudo Then NudoXYZ = Array(bX1(a), bY1(a), bZ1(a)) Else NudoXYZ = Array(bX2(a), bY2(a), bZ2(a))
End Function

' Si las barras a y b, que acaban en el nudo, siguen en línea recta.
Private Function EnLineaRecta(ByVal nudo As String, ByVal a As Long, ByVal b As Long) As Boolean
    Dim ua As Variant, ub As Variant, la As Double, lb As Double
    ua = HaciaElOtroExtremo(nudo, a)
    ub = HaciaElOtroExtremo(nudo, b)
    la = Sqr(ua(0) ^ 2 + ua(1) ^ 2 + ua(2) ^ 2)
    lb = Sqr(ub(0) ^ 2 + ub(1) ^ 2 + ub(2) ^ 2)
    If la <= TOLG Or lb <= TOLG Then Exit Function
    EnLineaRecta = ((ua(0) * ub(0) + ua(1) * ub(1) + ua(2) * ub(2)) / (la * lb) <= COS_RECTA)
End Function

' Del nudo al otro extremo de la barra i (dx, dy, dz).
Private Function HaciaElOtroExtremo(ByVal nudo As String, ByVal i As Long) As Variant
    If bP1(i) = nudo Then
        HaciaElOtroExtremo = Array(bX2(i) - bX1(i), bY2(i) - bY1(i), bZ2(i) - bZ1(i))
    Else
        HaciaElOtroExtremo = Array(bX1(i) - bX2(i), bY1(i) - bY2(i), bZ1(i) - bZ2(i))
    End If
End Function

' Si el nudo tiene un apoyo, una vez por nudo (NudoApoyado).
Private Function Apoyado(sm As Object, ByVal nudo As String) As Boolean
    If Not cApoyos.Exists(nudo) Then cApoyos.Add nudo, NudoApoyado(sm, nudo)
    Apoyado = cApoyos(nudo)
End Function

' Si el nudo tiene un apoyo (alguna restricción, PointObj.GetRestraint). Si el programa no lo dice, se toma
' como que no: el claro sale más largo, del lado seguro.
Private Function NudoApoyado(sm As Object, ByVal nudo As String) As Boolean
    Dim r() As Boolean, ret As Long, j As Long, u As Long
    On Error Resume Next
    ret = -1
    ret = sm.PointObj.GetRestraint(nudo, r)
    If Err.Number <> 0 Or ret <> 0 Then Err.Clear: On Error GoTo 0: Exit Function
    u = -1
    u = UBound(r)
    If Err.Number <> 0 Then Err.Clear: On Error GoTo 0: Exit Function
    For j = LBound(r) To u
        If r(j) Then NudoApoyado = True
    Next j
    Err.Clear
    On Error GoTo 0
End Function

' Las barras que pasan por el punto p sin partirse (PasaPor: a TOLG o menos y adentro, no en un extremo), fuera de a y
' b, en cPasan(1 To n); regresa n.
Private Function QuePasan(p As Variant, ByVal a As Long, ByVal b As Long) As Long
    Dim clave As String, lista As Variant, j As Long, k As Long, n As Long
    If cCeldas Is Nothing Then IndiceDeCeldas
    clave = EnCelda(p(0)) & "|" & EnCelda(p(1)) & "|" & EnCelda(p(2))
    If cCeldas.Exists(clave) Then
        lista = cCeldas(clave)
        For j = 0 To UBound(lista)
            k = CLng(lista(j))
            If k <> a And k <> b Then
                If PasaPor(k, p(0), p(1), p(2)) Then
                    n = n + 1
                    cPasan(n) = k
                End If
            End If
        Next j
    End If
    For j = 1 To cNGrandes
        k = cGrandes(j)
        If k <> a And k <> b Then
            If PasaPor(k, p(0), p(1), p(2)) Then
                n = n + 1
                cPasan(n) = k
            End If
        End If
    Next j
    QuePasan = n
End Function

' Si el punto está sobre la barra k y adentro de ella (a más de TOLG de sus extremos).
Private Function PasaPor(ByVal k As Long, ByVal xp As Double, ByVal yp As Double, ByVal zp As Double) As Boolean
    Dim dx As Double, dy As Double, dz As Double, l2 As Double, l As Double, t As Double, ex As Double, ey As Double, ez As Double
    If xp < bX1(k) - TOLG And xp < bX2(k) - TOLG Then Exit Function
    If xp > bX1(k) + TOLG And xp > bX2(k) + TOLG Then Exit Function
    If yp < bY1(k) - TOLG And yp < bY2(k) - TOLG Then Exit Function
    If yp > bY1(k) + TOLG And yp > bY2(k) + TOLG Then Exit Function
    If zp < bZ1(k) - TOLG And zp < bZ2(k) - TOLG Then Exit Function
    If zp > bZ1(k) + TOLG And zp > bZ2(k) + TOLG Then Exit Function
    dx = bX2(k) - bX1(k): dy = bY2(k) - bY1(k): dz = bZ2(k) - bZ1(k)
    l2 = dx * dx + dy * dy + dz * dz
    If l2 <= TOLG * TOLG Then Exit Function
    l = Sqr(l2)
    t = ((xp - bX1(k)) * dx + (yp - bY1(k)) * dy + (zp - bZ1(k)) * dz) / l2
    If t * l <= TOLG Or (1 - t) * l <= TOLG Then Exit Function
    ex = bX1(k) + t * dx - xp: ey = bY1(k) + t * dy - yp: ez = bZ1(k) + t * dz - zp
    PasaPor = (ex * ex + ey * ey + ez * ez <= TOLG * TOLG)
End Function

' Lo que toca a la barra k de una viga entre sus extremos y la arriostra (Toque), con la barra que va del punto «o» de
' la viga (cm desde su principio) en el sentido de «desde1». Las barras candidatas son las de las celdas de su caja.
Private Sub Toques(sm As Object, ByVal k As Long, ByVal desde1 As Boolean, ByVal o As Double)
    Dim x0 As Long, x1 As Long, y0 As Long, y1 As Long, z0 As Long, z1 As Long, cx As Long, cy As Long, cz As Long, clave As String
    Dim lista As Variant, j As Long, c As Long, fuerza As Double
    If cCeldas Is Nothing Then IndiceDeCeldas
    cSello = cSello + 1
    cMarca(k) = cSello
    fuerza = -2
    x0 = EnCelda(MinimoDe(bX1(k), bX2(k))): x1 = EnCelda(MaximoDe(bX1(k), bX2(k)))
    y0 = EnCelda(MinimoDe(bY1(k), bY2(k))): y1 = EnCelda(MaximoDe(bY1(k), bY2(k)))
    z0 = EnCelda(MinimoDe(bZ1(k), bZ2(k))): z1 = EnCelda(MaximoDe(bZ1(k), bZ2(k)))
    For cx = x0 To x1
        For cy = y0 To y1
            For cz = z0 To z1
                clave = cx & "|" & cy & "|" & cz
                If cCeldas.Exists(clave) Then
                    lista = cCeldas(clave)
                    For j = 0 To UBound(lista)
                        c = CLng(lista(j))
                        If cMarca(c) <> cSello Then
                            cMarca(c) = cSello
                            Toque sm, k, c, desde1, o, fuerza
                        End If
                    Next j
                End If
            Next cz
        Next cy
    Next cx
    For j = 1 To cNGrandes
        c = cGrandes(j)
        If cMarca(c) <> cSello Then
            cMarca(c) = cSello
            Toque sm, k, c, desde1, o, fuerza
        End If
    Next j
End Sub

' Si la barra c toca a la barra k entre sus extremos y la arriostra: el punto, medido desde el principio de la viga, va
' a cPos y lo que es, a cTiposPos. En un extremo de k no cuenta: es un nudo de la viga (Junta) o uno de sus apoyos. Con
' SAP2000, dos barras que se cruzan sin nudo en el cruce no están unidas: no cuenta. «fuerza»: la de la viga, que se pide
' la primera vez que hace falta (-2 si todavía no).
Private Sub Toque(sm As Object, ByVal k As Long, ByVal c As Long, ByVal desde1 As Boolean, ByVal o As Double, ByRef fuerza As Double)
    Dim s As Double, u As Double, lk As Double, lc As Double
    If Not Lateral(c, k) Then Exit Sub
    If Cercania(k, c, s, u) > TOLG Then Exit Sub
    lk = LargoDe(k)
    If s * lk <= TOLG Or (1 - s) * lk <= TOLG Then Exit Sub
    lc = LargoDe(c)
    If gSap And u * lc > TOLG And (1 - u) * lc > TOLG Then Exit Sub
    If desde1 Then MasPunto o + s * lk Else MasPunto o + (1 - s) * lk
    If fuerza = -2 Then fuerza = FuerzaDe(sm, k, k)
    cTiposPos = cTiposPos Or TipoDeArriostre(sm, c, fuerza)
End Sub

' La distancia más corta entre las barras k y c, y dónde están los puntos más cercanos (s en k, u en c, de 0 en su nudo 1
' a 1 en su nudo 2). Las dos no son paralelas: Lateral lo vio antes.
Private Function Cercania(ByVal k As Long, ByVal c As Long, ByRef s As Double, ByRef u As Double) As Double
    Dim d1x As Double, d1y As Double, d1z As Double, d2x As Double, d2y As Double, d2z As Double, rx As Double, ry As Double, rz As Double
    Dim aa As Double, ee As Double, ff As Double, cc As Double, bb As Double, den As Double, ex As Double, ey As Double, ez As Double
    d1x = bX2(k) - bX1(k): d1y = bY2(k) - bY1(k): d1z = bZ2(k) - bZ1(k)
    d2x = bX2(c) - bX1(c): d2y = bY2(c) - bY1(c): d2z = bZ2(c) - bZ1(c)
    rx = bX1(k) - bX1(c): ry = bY1(k) - bY1(c): rz = bZ1(k) - bZ1(c)
    aa = d1x * d1x + d1y * d1y + d1z * d1z
    ee = d2x * d2x + d2y * d2y + d2z * d2z
    ff = d2x * rx + d2y * ry + d2z * rz
    cc = d1x * rx + d1y * ry + d1z * rz
    bb = d1x * d2x + d1y * d2y + d1z * d2z
    den = aa * ee - bb * bb
    If den <= 0 Or aa <= 0 Or ee <= 0 Then Cercania = 1000000000#: Exit Function
    s = EntreCeroYUno((bb * ff - cc * ee) / den)
    u = (bb * s + ff) / ee
    If u < 0 Then
        u = 0
        s = EntreCeroYUno(-cc / aa)
    ElseIf u > 1 Then
        u = 1
        s = EntreCeroYUno((bb - cc) / aa)
    End If
    ex = rx + s * d1x - u * d2x: ey = ry + s * d1y - u * d2y: ez = rz + s * d1z - u * d2z
    Cercania = Sqr(ex * ex + ey * ey + ez * ez)
End Function

Private Function EntreCeroYUno(ByVal v As Double) As Double
    If v < 0 Then
        EntreCeroYUno = 0
    ElseIf v > 1 Then
        EntreCeroYUno = 1
    Else
        EntreCeroYUno = v
    End If
End Function

' Las barras por celdas de CELDA cm de lado: cada una en las celdas de su caja crecida TOLG por cada lado (así una barra
' que pasa a TOLG o menos de un punto está en la celda del punto); la que ocuparía más de MAX_CELDAS (una diagonal muy
' larga) va en cGrandes, que se ve siempre. Con eso se encuentran rápido lo que toca a una viga (Toques) y lo que pasa
' por un nudo (QuePasan), sin ver todas las barras cada vez.
Private Sub IndiceDeCeldas()
    Dim k As Long, x0 As Long, x1 As Long, y0 As Long, y1 As Long, z0 As Long, z1 As Long, cx As Long, cy As Long, cz As Long
    Dim clave As String, claves As Variant, j As Long, cuantas As Double
    Set cCeldas = CreateObject("Scripting.Dictionary")
    cNGrandes = 0
    ReDim cGrandes(1 To bN): ReDim cPasan(1 To bN)
    For k = 0 To bN - 1
        If bClase(k) <> CL_NADA Then
            x0 = EnCelda(MinimoDe(bX1(k), bX2(k)) - TOLG): x1 = EnCelda(MaximoDe(bX1(k), bX2(k)) + TOLG)
            y0 = EnCelda(MinimoDe(bY1(k), bY2(k)) - TOLG): y1 = EnCelda(MaximoDe(bY1(k), bY2(k)) + TOLG)
            z0 = EnCelda(MinimoDe(bZ1(k), bZ2(k)) - TOLG): z1 = EnCelda(MaximoDe(bZ1(k), bZ2(k)) + TOLG)
            cuantas = CDbl(x1 - x0 + 1) * CDbl(y1 - y0 + 1) * CDbl(z1 - z0 + 1)
            If cuantas > MAX_CELDAS Then
                cNGrandes = cNGrandes + 1
                cGrandes(cNGrandes) = k
            Else
                For cx = x0 To x1
                    For cy = y0 To y1
                        For cz = z0 To z1
                            clave = cx & "|" & cy & "|" & cz
                            If cCeldas.Exists(clave) Then
                                cCeldas(clave) = cCeldas(clave) & "," & k
                            Else
                                cCeldas.Add clave, CStr(k)
                            End If
                        Next cz
                    Next cy
                Next cx
            End If
        End If
    Next k
    claves = cCeldas.Keys
    For j = 0 To cCeldas.Count - 1
        cCeldas(claves(j)) = Split(CStr(cCeldas(claves(j))), ",")
    Next j
End Sub

' La celda en que cae una coordenada (cm). Corridas DESFASE cm, para que los ejes redondos (0, 50, 600 cm) no caigan en
' un borde y una barra no ocupe el doble de celdas.
Private Function EnCelda(ByVal v As Double) As Long
    EnCelda = Int((v - DESFASE) / CELDA)
End Function

Private Function MinimoDe(ByVal a As Double, ByVal b As Double) As Double
    If a <= b Then MinimoDe = a Else MinimoDe = b
End Function

Private Function MaximoDe(ByVal a As Double, ByVal b As Double) As Double
    If a >= b Then MaximoDe = a Else MaximoDe = b
End Function

' Los renglones de las vigas, como los arma LeerVigasSeleccionadasETABS, en tres pasadas para no
' cambiar la salida de ETABS viga por viga: las combinaciones de diseño (la envolvente de Pu, Vu, Mu+ y
' Mu−), la de servicio (la deflexión) y cada caso de Q3, Q5 y Q6 (las cargas equivalentes). Cada
' FrameForce es el de la macro, con lo mismo seleccionado, así que los números son los mismos. Y el claro
' y la Lb de cada viga (ClaroYLb), con de cuántas barras es y de dónde salió la Lb.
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
    If k = 0 Then Err.Raise 1004, , gPrograma & " no aceptó las combinaciones de diseño para la salida (Results.Setup)"
    For v = 1 To nV
        i = idx(v): s = vSec(v)
        ReDim f(1 To NC + 4)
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
            ClaroYLb sm, i
            f(NC + 1) = cClaro(i): f(NC + 2) = cTramos(i): f(NC + 3) = cLb(i): f(NC + 4) = NotaDeLb(cSegs(i), cLb(i), cTipos(i))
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
    Dim modS() As Double, conMod As Boolean, fI As Double, fW As Double, wDen As Double, mDen As Double, conPeso As Boolean, ai As Variant

    If props.Exists(s) Then Propiedades = props(s): Exit Function
    ai = AreaEInercia(sm, s)
    a = ai(0): i33 = ai(1)
    On Error Resume Next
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
' tienen deflexión; antes se borra lo leído (B10:X, Y:Z, AC y AN:AQ) y el resumen de CALCULAR (AD:AM). En AA y
' AB, los casos y las combinaciones del modelo, como los deja la macro (para copiar sus nombres en C3 a
' Q6). En Y el claro, en Z la Lb (la leída, o la que el usuario ya había escrito para esa barra), en AC
' Lb/L, en AN de qué programa y barra son, en AO de dónde salió la Lb (una fórmula), en AP la Lb leída y en AQ
' la nota de la lectura.
Private Sub Escribir(we As Object, ByVal nk As Long, combos() As String, ByVal nc_ As Long, casos() As String)
    Dim orden() As Long, i As Long, j As Long, f As Variant, datos() As Variant, ultima As Long, fila As Long, lst() As Variant, m As Long
    Dim suyas As Object, clave As String, yz() As Variant, rel() As Variant, an() As Variant, nota() As Variant, leidas() As Variant

    ReDim orden(1 To gN)
    For i = 1 To gN
        orden(i) = i
    Next i
    CadLinkEtabs.Ordenar gClaves, orden, gN

    ' Antes de borrar: la Lb que el usuario escribió en las vigas que ya estaban en la hoja.
    Set suyas = LbEscritas(we)

    ultima = we.UsedRange.Row + we.UsedRange.Rows.Count - 1
    If ultima < FILA0 + 2000 Then ultima = FILA0 + 2000
    we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NC)).ClearContents
    we.Range(we.Cells(FILA0, COL_CLARO), we.Cells(ultima, COL_LB)).ClearContents
    we.Range(we.Cells(FILA0, COL_RELLB), we.Cells(ultima, COL_RELLB)).ClearContents
    we.Range(we.Cells(FILA0, COL_RES), we.Cells(ultima, COL_RES + NRES - 1)).ClearContents
    we.Range(we.Cells(FILA0, COL_LEIDA), we.Cells(ultima, COL_TEXTOLB)).ClearContents

    ReDim datos(1 To gN, 1 To NC): ReDim yz(1 To gN, 1 To 2): ReDim rel(1 To gN, 1 To 1): ReDim an(1 To gN, 1 To 1)
    ReDim nota(1 To gN, 1 To 1): ReDim leidas(1 To gN, 1 To 2)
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
        clave = ClaveLeida(gPrograma, CStr(f(3)))
        yz(i, 1) = f(NC + 1)
        If suyas.Exists(clave) Then
            yz(i, 2) = suyas(clave)
            gSuyas = gSuyas + 1
        Else
            yz(i, 2) = f(NC + 3)
        End If
        rel(i, 1) = FormulaLbL(fila)
        an(i, 1) = clave
        nota(i, 1) = FormulaNotaLb(fila)
        leidas(i, 1) = f(NC + 3): leidas(i, 2) = f(NC + 4)
        If f(NC + 2) > 1 Then
            gPartidas = gPartidas + 1
            If gPartidas <= MAX_NOMBRES Then gPartidasNom = gPartidasNom & IIf(gPartidas > 1, " · ", "") & CStr(f(1)) & " (" & CStr(f(2)) & "): " & _
                                                            f(NC + 2) & " tramos, " & Format(f(NC + 1), "0") & " cm"
        End If
        If f(NC + 3) < f(NC + 1) - TOLG Then
            gConSec = gConSec + 1
            If gConSec <= MAX_NOMBRES Then gConSecNom = gConSecNom & IIf(gConSec > 1, " · ", "") & CStr(f(1)) & " (" & CStr(f(2)) & "): " & _
                                                        Format(f(NC + 3) / 100, "0.00") & " de " & Format(f(NC + 1) / 100, "0.00") & " m"
        End If
    Next i
    we.Range(we.Cells(FILA0, 2), we.Cells(FILA0 + gN - 1, 1 + NC)).Formula = datos
    we.Range(we.Cells(FILA0, COL_CLARO), we.Cells(FILA0 + gN - 1, COL_LB)).Value = yz
    we.Range(we.Cells(FILA0, COL_RELLB), we.Cells(FILA0 + gN - 1, COL_RELLB)).Formula = rel
    we.Range(we.Cells(FILA0, COL_LEIDA), we.Cells(FILA0 + gN - 1, COL_LEIDA)).Value = an
    we.Range(we.Cells(FILA0, COL_NOTALB), we.Cells(FILA0 + gN - 1, COL_NOTALB)).Formula = nota
    we.Range(we.Cells(FILA0, COL_LBLEIDA), we.Cells(FILA0 + gN - 1, COL_TEXTOLB)).Value = leidas
    EncabezadosDeLb we, FILA0 + gN - 1
    gNoTomadas = suyas.Count - gSuyas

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

' La Lb que el usuario escribió en las vigas de la hoja (columna Z), por lo que dice AN («ETABS 1174 |
' Edificio.EDB»): la que no es la que se leyó para esa barra (columna AP; en una hoja leída antes de que
' hubiera AP, la del claro, Y, que era la Lb que se leía). Si AN es de otra barra (el botón 1 cambió el
' renglón), su Lb no se toma: era de otra viga. Un renglón del botón 1 (sin AN) con una Lb escrita va con una
' clave que no coincide con ninguna: no se sabe de qué modelo es, y se cuenta entre las que no se tomaron.
Private Function LbEscritas(we As Object) As Object
    Dim d As Object, ultima As Long, viejos As Variant, i As Long, nombre As String, leida As String, lb As Variant, lbLeida As Variant, clave As String
    Set d = CreateObject("Scripting.Dictionary")
    Set LbEscritas = d
    ultima = we.Cells(we.Rows.Count, 4).End(xlUp).Row
    If ultima < FILA0 Then Exit Function
    viejos = we.Range(we.Cells(FILA0, 4), we.Cells(ultima, COL_TEXTOLB)).Value
    For i = 1 To ultima - FILA0 + 1
        nombre = Texto(viejos(i, 1))
        lb = Numero(viejos(i, COL_LB - 3))
        If Len(nombre) > 0 And Not IsEmpty(lb) Then
            leida = Texto(viejos(i, COL_LEIDA - 3))
            lbLeida = Numero(viejos(i, COL_LBLEIDA - 3))
            If IsEmpty(lbLeida) Then lbLeida = Numero(viejos(i, COL_CLARO - 3))
            clave = ""
            If Len(leida) = 0 Then
                clave = "?|" & nombre
            ElseIf EsDeLaBarra(leida, nombre) Then
                If IsEmpty(lbLeida) Then
                    clave = leida
                ElseIf Abs(lb - lbLeida) > 0.05 Then
                    clave = leida
                End If
            End If
            If Len(clave) > 0 And lb > 0 Then
                If Not d.Exists(clave) Then d.Add clave, lb
            End If
        End If
    Next i
End Function

' Lo que va en AN: el programa, el nombre de la barra y el archivo del modelo.
Private Function ClaveLeida(ByVal programa As String, ByVal nombre As String) As String
    ClaveLeida = programa & " " & nombre & " | " & gArchivo
End Function

' Si lo que dice AN es de esa barra (de ETABS o de SAP2000, de cualquier archivo).
Private Function EsDeLaBarra(ByVal leida As String, ByVal nombre As String) As Boolean
    EsDeLaBarra = (Left(leida, Len("ETABS " & nombre & " |")) = "ETABS " & nombre & " |") Or (Left(leida, Len("SAP2000 " & nombre & " |")) = "SAP2000 " & nombre & " |")
End Function

' El archivo del modelo abierto, sin la carpeta (GetModelFilename); vacío si el programa no lo dice.
Private Function ArchivoDelModelo(sm As Object) As String
    Dim a As String
    On Error Resume Next
    a = ""
    a = CStr(sm.GetModelFilename(False))
    If Err.Number <> 0 Then a = ""
    Err.Clear
    On Error GoTo 0
    ArchivoDelModelo = a
End Function

' Lb/L del renglón: la fórmula de la columna AC. Hace ver Lb como un dato que se escribe en la app de la
' hoja (la app da por datos las celdas que usa una fórmula) y dice a simple vista si Lb es la longitud de la
' barra (1.00), la de un claro de varios tramos (2.00) o una más corta escrita a mano.
Private Function FormulaLbL(ByVal fila As Long) As String
    FormulaLbL = "=IF(AND(ISNUMBER(Z" & fila & "),ISNUMBER(G" & fila & ")),IF(G" & fila & ">0,Z" & fila & "/G" & fila & ",""""),"""")"
End Function

' Lo que dice la columna AO, «Lb: de dónde sale»: la nota de la lectura (AQ) si la Lb del renglón es la que se leyó
' (AP); si no, que la escribió el usuario, y cuál se había leído. Es una fórmula a propósito: en la app de la hoja
' cambia en cuanto se escribe otra Lb, y la nota queda fuera de los textos escritos (uno de más de 80 letras sacaría
' el renglón de la tabla de la app).
Private Function FormulaNotaLb(ByVal fila As Long) As String
    FormulaNotaLb = "=IF(AQ" & fila & "="""","""",IF(NOT(ISNUMBER(Z" & fila & ")),""sin Lb: se revisa con L""," & _
                    "IF(ABS(Z" & fila & "-AP" & fila & ")<=0.05,AQ" & fila & ",""escrita a mano (la leída: ""&TEXT(AP" & fila & ",""0"")&"" cm)"")))"
End Function

' Los encabezados de Y, Z, AC y AN:AQ (renglón 9, con el estilo de X9), sus anchos (AN, AP y AQ, ocultas) y sus
' formatos hasta el renglón «hasta».
Private Sub EncabezadosDeLb(we As Object, ByVal hasta As Long)
    Dim cols As Variant, textos As Variant, anchos As Variant, j As Long
    cols = Array(COL_CLARO, COL_LB, COL_RELLB, COL_LEIDA, COL_NOTALB, COL_LBLEIDA, COL_TEXTOLB)
    textos = Array("Claro (cm)", "Lb (cm)", "Lb/L", "Leída de", "Lb: de dónde sale", "Lb leída (cm)", "Nota de la Lb")
    anchos = Array(9, 9, 7, 0, 40, 0, 0)
    For j = 0 To UBound(cols)
        we.Range("X9").Copy we.Cells(9, cols(j))
        we.Cells(9, cols(j)).Value = textos(j)
        we.Columns(cols(j)).ColumnWidth = anchos(j)
    Next j
    If hasta >= FILA0 Then
        we.Range(we.Cells(FILA0, COL_CLARO), we.Cells(hasta, COL_LB)).NumberFormat = "0"
        we.Range(we.Cells(FILA0, COL_RELLB), we.Cells(hasta, COL_RELLB)).NumberFormat = "0.00"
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
            IIf(gSap, "): revísela con su perfil escrito a mano en REVISION DE VIGAS.", "): con «1. LEER VIGAS SELECCIONADAS EN ETABS» se elige el perfil a mano.") & vbCrLf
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
' (en SAP2000, por su inclinación).
Private Function NoSonVigas(ByVal columnas As Long, ByVal contravientos As Long, ByVal otros As Long) As String
    Dim r As String
    If columnas > 0 Then r = columnas & IIf(columnas = 1, " columna", " columnas")
    If contravientos > 0 Then r = r & IIf(Len(r) > 0, IIf(otros > 0, ", ", " y "), "") & contravientos & IIf(contravientos = 1, " contraviento", " contravientos")
    If otros > 0 Then r = r & IIf(Len(r) > 0, " y ", "") & otros & IIf(otros = 1, " barra", " barras") & " sin orientación de viga, columna ni contraviento"
    If gSap Then
        NoSonVigas = "No son vigas (no se leen): " & r & " de acero, por su inclinación (SAP2000 no da la orientación de diseño). Una inclinada se lee " & _
                     "como viga si su sección IR dice «" & MARCA & "» en sus notas."
    Else
        NoSonVigas = "No son vigas (no se leen): " & r & " de acero, por su orientación de diseño en ETABS."
    End If
End Function

Private Function Mas(ByVal n As Long) As String
    If n > MAX_NOMBRES Then Mas = " y " & (n - MAX_NOMBRES) & " más"
End Function

'========================================================================== CALCULAR TODAS
Public Sub CalcularTodasLasVigas()
    Dim we As Object, wv As Object, t0 As Double, falta As String, ultima As Long, n As Long, i As Long, j As Long, fila As Long, hasta As Long
    Dim datos As Variant, extra As Variant, revisiones As Variant, r As Variant, encabezados As Variant, anchos As Variant
    Dim cumplen As Long, noCumplen As Long, noCalc As Long, sinDelta As Long, cuales As String, sinCalc As String, sinDeltaNom As String, lista As String, nombre As String
    Dim conAxial As Long, conAxialNom As String, nomD As String, leida As String, lb As Variant, obsLb As String, programa As String
    Dim sinLb As Long, sinLbNom As String, ajenas As Long, ajenasNom As String, deEtabs As Long, deSap As Long, delModelo As String

    t0 = Timer
    Set we = ThisWorkbook.Worksheets(H_ETB)
    Set wv = ThisWorkbook.Worksheets(H_VIG)
    falta = HojaEtabsConocida(we)
    If Len(falta) > 0 Then MsgBox "La hoja ETABS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    falta = HojaRevisionConocida(wv)
    If Len(falta) > 0 Then MsgBox "La hoja REVISION DE VIGAS no es la que conoce CadLink: " & falta & "." & vbCrLf & "No se calculó nada.", vbExclamation: Exit Sub
    ultima = we.Cells(we.Rows.Count, 4).End(xlUp).Row
    If ultima < FILA0 Then
        MsgBox "La hoja ETABS no tiene vigas. Pulse «LEER DE ETABS TODAS LAS VIGAS DE ACERO» o «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO» " & _
               "(o «1. LEER VIGAS SELECCIONADAS EN ETABS»).", vbExclamation
        Exit Sub
    End If

    ' Lo que tiene REVISION DE VIGAS ahora: es lo que vuelve al final y lo que usa una viga que no trae
    ' un dato (sin perfil o sin deflexión de ETABS se queda el de la hoja, no el de la viga anterior).
    CadLinkEtabs.Guardar Array(wv.Cells(vId, 3), wv.Cells(vMu, 3), wv.Cells(vVu, 3), wv.Cells(vL, 3), wv.Cells(vPerfil, 3), wv.Cells(vOrigen, 3), wv.Cells(vDelta, 3), wv.Cells(vLb, 3))
    revisiones = CadLinkEtabs.RevisionesDe(wv)

    ' Lo que dejó una lectura anterior más abajo de la última viga (el botón 1 escribe menos renglones y no
    ' borra las columnas de CadLink) se borra: no es de ninguna viga.
    hasta = UltimoDeCadLink(we)
    If hasta > ultima Then
        we.Range(we.Cells(ultima + 1, COL_CLARO), we.Cells(hasta, COL_LB)).ClearContents
        we.Range(we.Cells(ultima + 1, COL_RELLB), we.Cells(hasta, COL_RES + NRES - 1)).ClearContents
        we.Range(we.Cells(ultima + 1, COL_LEIDA), we.Cells(hasta, COL_TEXTOLB)).ClearContents
    End If

    ' Los encabezados, en el renglón de los de la tabla y con su estilo (el de X9), y los anchos; también los
    ' de Y, Z, AC y AN:AQ, por si las vigas vienen del botón 1 (así se ve dónde va su Lb).
    encabezados = Array("Resultado", "No cumple", "D/C flexión", "D/C cortante", "D/C deflexión", "Gobierna", "Sección", "Pandeo lateral", "Lb (cm)", "Observaciones")
    anchos = Array(13, 44, 9, 9, 10, 11, 9, 30, 8, 44)
    For j = 0 To NRES - 1
        we.Range("X9").Copy we.Cells(9, COL_RES + j)
        we.Cells(9, COL_RES + j).Value = encabezados(j)
        we.Columns(COL_RES + j).ColumnWidth = anchos(j)
    Next j
    we.Range(we.Cells(FILA0, COL_RES + R_DCM), we.Cells(ultima, COL_RES + R_DCD)).NumberFormat = "0.00"
    we.Range(we.Cells(FILA0, COL_RES + R_LB), we.Cells(ultima, COL_RES + R_LB)).NumberFormat = "0"
    EncabezadosDeLb we, ultima

    datos = we.Range(we.Cells(FILA0, 2), we.Cells(ultima, 1 + NC)).Value
    extra = we.Range(we.Cells(FILA0, COL_CLARO), we.Cells(ultima, COL_LEIDA)).Value
    n = ultima - FILA0 + 1
    For i = 1 To n
        fila = FILA0 + i - 1
        nomD = Texto(datos(i, 3))
        ' Como EnviarFila: un renglón sin nombre (columna D) no es viga.
        If Len(nomD) > 0 Then
            nombre = Texto(datos(i, 1)) & " (" & Texto(datos(i, 2)) & ")"
            ' Su Lb, la de la columna Z, si es de esta barra: AN dice de qué programa, barra y archivo son Y y Z. Si
            ' AN es de otra barra (el botón 1 del libro cambió las vigas de la hoja: borra B:X y no Y:Z ni AN:AQ), lo
            ' de Y, Z y AN:AQ era de otra viga y se borra.
            leida = Texto(extra(i, COL_LEIDA - COL_CLARO + 1))
            lb = Numero(extra(i, COL_LB - COL_CLARO + 1))
            obsLb = ""
            programa = "ETABS"
            If Len(leida) > 0 And Not EsDeLaBarra(leida, nomD) Then
                we.Range(we.Cells(fila, COL_CLARO), we.Cells(fila, COL_LB)).ClearContents
                we.Range(we.Cells(fila, COL_LEIDA), we.Cells(fila, COL_TEXTOLB)).ClearContents
                lb = Empty
                obsLb = "Lb = L (su Lb era de otra viga)"
                ajenas = ajenas + 1
                If ajenas <= MAX_NOMBRES Then ajenasNom = ajenasNom & IIf(ajenas > 1, ", ", "") & nombre
            ElseIf Left(leida, 8) = "SAP2000 " Then
                programa = "SAP2000"
            End If
            If Not IsEmpty(lb) Then
                If lb <= 0 Then lb = Empty
            End If
            If IsEmpty(lb) Then
                lb = Numero(datos(i, 6))
                If Len(obsLb) = 0 Then
                    obsLb = "Lb = L (sin Lb en el renglón)"
                    sinLb = sinLb + 1
                    If sinLb <= MAX_NOMBRES Then sinLbNom = sinLbNom & IIf(sinLb > 1, ", ", "") & nombre
                End If
            End If
            we.Cells(fila, COL_RELLB).Formula = FormulaLbL(fila)
            we.Cells(fila, COL_NOTALB).Formula = FormulaNotaLb(fila)
            If programa = "SAP2000" Then deSap = deSap + 1 Else deEtabs = deEtabs + 1
            r = UnaViga(datos, i, wv, revisiones, lb, obsLb, programa)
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
            we.Range(we.Cells(fila, COL_RES), we.Cells(fila, COL_RES + NRES - 1)).Value = r
        Else
            ' Un renglón sin viga no lleva nada de CadLink.
            we.Range(we.Cells(fila, COL_CLARO), we.Cells(fila, COL_LB)).ClearContents
            we.Range(we.Cells(fila, COL_RELLB), we.Cells(fila, COL_RES + NRES - 1)).ClearContents
            we.Range(we.Cells(fila, COL_LEIDA), we.Cells(fila, COL_TEXTOLB)).ClearContents
        End If
        If i Mod 10 = 0 Then Application.StatusBar = "Calculando la viga " & i & " de " & n & "…"
    Next i

    ' REVISION DE VIGAS, como estaba antes de calcular.
    CadLinkEtabs.Devolver
    Application.StatusBar = False

    If cumplen + noCumplen + noCalc = 0 Then MsgBox "La hoja ETABS no tiene vigas con nombre (columna D).", vbExclamation: Exit Sub
    If deSap = 0 Then
        delModelo = "de ETABS"
    ElseIf deEtabs = 0 Then
        delModelo = "de SAP2000"
    Else
        delModelo = "del modelo"
    End If
    lista = (cumplen + noCumplen) & IIf(cumplen + noCumplen = 1, " viga calculada", " vigas calculadas") & " con la hoja REVISION DE VIGAS (" & Format(Timer - t0, "0.0") & " s): " & _
            cumplen & " " & IIf(cumplen = 1, "cumple", "cumplen") & " y " & noCumplen & " no."
    If noCumplen > 0 Then lista = lista & vbCrLf & vbCrLf & "No cumplen:" & vbCrLf & cuales & Mas(noCumplen)
    If noCalc > 0 Then lista = lista & vbCrLf & vbCrLf & "No se calcularon:" & vbCrLf & sinCalc & Mas(noCalc)
    If sinDelta > 0 Then lista = lista & vbCrLf & vbCrLf & "Sin deflexión " & delModelo & " (no se revisó su deflexión): " & sinDeltaNom & Mas(sinDelta) & "."
    If conAxial > 0 Then lista = lista & vbCrLf & vbCrLf & "Con carga axial mayor que 0.1·A·Fy (16.1.2.1: no trabajan solo en flexión; esta hoja no revisa la flexocompresión ni " & _
                                "la flexotensión, revíselas aparte): " & conAxialNom & Mas(conAxial) & "."
    lista = lista & vbCrLf & vbCrLf & "Lb es la de cada renglón (columna «Lb (cm)» de la hoja ETABS): al leer las vigas con CadLink, la mayor separación entre " & _
            "las secundarias que le llegan, o su claro (de apoyo a apoyo) si no le llega ninguna. " & _
            "Donde el patín de compresión tenga soporte lateral (una losa o una lámina bien conectada), escriba ahí su Lb y vuelva a calcular. El factor Cb («" & _
            Texto(wv.Cells(vCb, 3).Value) & "») es el de REVISION DE VIGAS, el mismo para todas las vigas."
    If sinLb > 0 Then lista = lista & vbCrLf & vbCrLf & "Sin Lb en su renglón (se revisaron con Lb = L, su longitud): " & sinLbNom & Mas(sinLb) & "."
    If ajenas > 0 Then
        lista = lista & vbCrLf & vbCrLf & "La Lb de " & IIf(ajenas = 1, "este renglón era de otra viga", "estos renglones era de otras vigas") & " («1. LEER VIGAS SELECCIONADAS EN ETABS» " & _
                "cambió las vigas de la hoja): se borró y se revisaron con Lb = L. Escriba su Lb o vuelva a leerlas con «LEER DE ETABS TODAS LAS VIGAS DE ACERO»: " & ajenasNom & Mas(ajenas) & "."
    End If
    lista = lista & vbCrLf & vbCrLf & "El resumen de cada viga está en la hoja ETABS, columnas AD a AM; REVISION DE VIGAS quedó como estaba."
    MsgBox lista, IIf(noCumplen + noCalc > 0, vbExclamation, vbInformation)
End Sub

' El último renglón con algo en las columnas de CadLink de la hoja ETABS (Y, Z, AC a AM y AN a AQ).
Private Function UltimoDeCadLink(we As Object) As Long
    Dim c As Long, u As Long
    For c = COL_CLARO To COL_TEXTOLB
        If c < COL_CASOS Or c > COL_CASOS + 1 Then
            u = we.Cells(we.Rows.Count, c).End(xlUp).Row
            If u > UltimoDeCadLink Then UltimoDeCadLink = u
        End If
    Next c
End Function

' Una viga de la hoja ETABS por REVISION DE VIGAS, con su Lb («lb»; si no se sabe, la de la hoja): el
' resumen de AD a AM (R_EST a R_OBS). «obsLb»: lo que hay que decir de su Lb; «programa»: de dónde es el
' renglón (ETABS o SAP2000), para la identificación. Si no se puede calcular, «NO SE CALCULÓ» y por qué (en
' la columna de lo que no cumple).
Private Function UnaViga(datos As Variant, ByVal i As Long, wv As Object, revisiones As Variant, ByVal lb As Variant, ByVal obsLb As String, ByVal programa As String) As Variant
    Dim r(0 To 9) As Variant, perfil As String, deltaO As Variant, hayDelta As Boolean, k As Long, v As Variant, nom As String, lista As String, obs As String
    Dim dcM As Variant, dcV As Variant, dcD As Variant, x As Variant, lv As Variant, gob As String, mayor As Double

    ' Los datos, con las reglas de EnviarFila (y lo que el renglón no trae, como estaba la hoja).
    PonerDato 1, Cadena(datos(i, 1)) & " / " & Cadena(datos(i, 2)) & " (" & programa & " " & Cadena(datos(i, 3)) & ")"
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
    ' Lb: la del renglón (EnviarFila no la cambia; el usuario la escribe para cada viga). Cb y lo demás, los
    ' de la hoja.
    If IsEmpty(lb) Then CadLinkEtabs.DevolverCelda 8 Else PonerDato 8, lb
    obs = obsLb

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

    ' Las revisiones de la hoja (la columna D: CUMPLE, NO CUMPLE o N/A); sin deflexión del modelo no se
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
    If Not hayDelta Then obs = obs & IIf(Len(obs) > 0, " · ", "") & "Sin deflexión de " & programa & ": no se revisó la deflexión"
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
