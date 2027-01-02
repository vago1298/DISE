Attribute VB_Name = "CadLinkMampo"
'==========================================================================================
' CadLinkMampo  -  «LEER TODO DE ETABS» en el PANEL de Rev. Muros.Mampo: las macros de ETABS del
'                  libro, una tras otra, con una sola conexión y un solo cuadro al final
'
' Escrito desde cero para CadLink. Como CadLinkModos y CadLinkMuros, no está en el libro ni se escribe
' en él: CadLink lo agrega EN MEMORIA a las macros de Rev. Muros.Mampo (el libro se reconoce por sus
' hojas y por las macros que se llaman aquí, no por el nombre del archivo) y lo corre con su
' intérprete. Así el libro guardado y el que sale con «Exportar a Excel» llevan las macros de la
' empresa tal cual (el mismo xl/vbaProject.bin), y en Excel solo salen sus botones de siempre. El
' archivo va en UTF-8: nunca pasa por el editor de VBA.
'
'   LeerTodoDeEtabs (hoja PANEL, «LEER TODO DE ETABS»)
'       Lo que hacen los botones 2, 3, 3b, 7 y 4 del PANEL, en ese orden, con las macros del libro sin
'       cambiarlas:
'         1. LONGITUD DE MUROS: Extract_WallLengths_SumByPier, con esa hoja activa (como el botón 2).
'         2. ELEM. MECA.: el ExportarElemMecanicos… del grupo y del análisis del modelo, y después
'            AgregarAntepechos con ese tipo y en silencio (como los botones 3).
'         3. ENTREPISO: Distorsiones_ETABS, si el análisis es dinámico y el modelo tiene SX_DIN y SY_DIN,
'            los casos que lee esa macro (sin ellos la macro pregunta cuáles usar: eso queda para su
'            botón 7, «DISTORSIONES DESDE ETABS»).
'         4. Las filas de las hojas por nivel: ActualizarFilasMuros_Silencioso.
'       Y al final un solo cuadro: el grupo y el análisis que usó y por qué, el aviso del grupo A (abajo),
'       cuántos muros hay en cada nivel y qué no cumple (RESUMEN, renglones 8 a 21, columnas C a L; y los
'       muros cuyas revisiones dan error, que RESUMEN no cuenta), lo que no se pudo y lo que dijo cada macro.
'
'   CÓMO ELIGE EL GRUPO Y EL ANÁLISIS. El libro no tiene una celda que los diga: DATOS E16 (el factor de
'   carga) los saca del encabezado que escribe el botón 3 en ELEM. MECA. Aquí salen de las combinaciones
'   del modelo. Las de gravedad de cada grupo son las que dijo el usuario («Es 1.5 CARGA MAX para grupo A
'   y 1.4 CARGA MAX para grupo B»), las mismas del PANEL (E7 a E10); las envolventes, las de M2 a M5:
'       grupo A: «1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX»      grupo B: «1.3 CM + 1.5 CVMAX» y «1.4 CARGA MAX»
'       dinámico: «ENVOL X DIN» y «ENVOL Y DIN»        estático: «ENVOL X» y «ENVOL Y»
'   Una combinación existe si ETABS la acepta para la salida (SetComboSelectedForOutput), que es como la
'   busca la macro. El grupo lo decide la «CM + CVMAX», la que usa la macro para la carga de gravedad
'   (dGrav), si el modelo tiene la de un solo grupo; si tiene las dos o ninguna, la «CARGA MAX». Si tampoco
'   decide, o el modelo tiene los dos pares de envolventes, se pregunta, con el del último encabezado de
'   ELEM. MECA. por omisión; si no tiene ninguna, se usa el del encabezado (B y dinámico si no hay
'   encabezado) y el cuadro final lo dice. Un par de envolventes completo gana a uno incompleto. Todo se
'   decide antes de leer: «Cancelar» no cambia nada.
'
'   EL AVISO DEL GRUPO A. Las macros del grupo A del libro (M2 y M4, renglón 15, y M8, renglón 95) tomaban
'   «1.4 CARGA MAX», la del grupo B, en lugar de «1.5 CARGA MAX». En la ronda 7, con el permiso del usuario
'   («sí haz el cambio»), el libro de CadLink se corrigió con tools/muros_grupo_a.py: su encabezado dice
'   «1.5 CARGA MAX» y el aviso no sale. Queda para las copias de antes que ya estaban en una memoria: qué
'   «CARGA MAX» tomó la macro se lee en el encabezado que escribió (ELEM. MECA. B2) y, si es la del grupo B,
'   el cuadro final dice qué pasó en este modelo (si no la tiene, se saltó sin aviso y «1.5 CARGA MAX» no
'   entró en los máximos; si la tiene, entró y en cuántos rige) y que con una copia nueva del libro ya no pasa.
'
'   UNA CONEXIÓN Y UN CUADRO. Cada macro del libro hace su propio GetObject: en CadLink todas reciben la
'   conexión que hizo este módulo al empezar (CadLink.Etabs/ObjetosCsi: una por corrida) y al final ETABS
'   vuelve una vez a sus unidades. Sus cuadros de un solo botón («Proceso completado», «Exportacion
'   completada»...) no salen uno por uno: con CadLinkJuntarCuadros el intérprete los guarda, este módulo
'   los recoge después de cada paso (CadLinkCuadros) y los pone en su cuadro final. Los de error y los de
'   aviso (vbCritical, vbExclamation) van primero, en «Lo que no se pudo», con el paso en que salieron:
'   uno suelto («Error PierForce ret=1») no dice de qué paso es, y un error en un paso no detiene los
'   demás. Las preguntas sí salen en su momento. Ver Interprete.Juntar.
'
'   ETABS queda como estaba: las macros no cambian el modelo, y los casos y combinaciones seleccionados
'   para la salida se guardan al empezar y se devuelven al terminar (CadLinkEtabs.GuardarSalida y
'   DevolverSalida). Los botones 1 y 3a (NombrarPier_Consolidado y AsignarSpandrel_Antepechos) sí lo
'   cambian (SetPier, SetSpandrel): no se llaman aquí, van antes, a mano.
'==========================================================================================
Option Explicit

Private Const TITULO As String = "LEER TODO DE ETABS"
Private Const HOJA_PANEL As String = "PANEL"
Private Const HOJA_LONGITUD As String = "LONGITUD DE MUROS"
Private Const HOJA_EM As String = "ELEM. MECA."
Private Const HOJA_RESUMEN As String = "RESUMEN"

' Las combinaciones de gravedad de cada grupo (las dos primeras de ExportarElemMecanicosA, B, ESTA y ESTB,
' M2 a M5 del libro, con la «CARGA MAX» que dijo el usuario) y las envolventes de cada análisis (las dos
' últimas).
Private Const COMBO_A As String = "1.5 CM + 1.7 CVMAX"
Private Const CARGA_A As String = "1.5 CARGA MAX"
Private Const COMBO_B As String = "1.3 CM + 1.5 CVMAX"
Private Const CARGA_B As String = "1.4 CARGA MAX"
Private Const ENV_X_DIN As String = "ENVOL X DIN"
Private Const ENV_Y_DIN As String = "ENVOL Y DIN"
Private Const ENV_X_EST As String = "ENVOL X"
Private Const ENV_Y_EST As String = "ENVOL Y"

' Los casos que lee Distorsiones_ETABS (M10_Distorsiones: CASO_X y CASO_Y).
Private Const CASO_X As String = "SX_DIN"
Private Const CASO_Y As String = "SY_DIN"

' Los antepechos en ELEM. MECA. (M8_ElemMeca_Antepechos: en X de la fila 416 a la 515, en Y de la 517 a
' la 616, el nombre en B).
Private Const AP_X_INI As Long = 416
Private Const AP_X_FIN As Long = 515
Private Const AP_Y_INI As Long = 517
Private Const AP_Y_FIN As Long = 616

' Lo que se va juntando para el cuadro final, un renglón por cosa.
Private mNoSePudo As String

'========================================================================== LEER TODO DE ETABS
Public Sub LeerTodoDeEtabs()
    Dim sm As Object, grupoEnc As String, analisisEnc As String, grupo As String, analisis As String
    Dim porQueGrupo As String, porQueAnalisis As String, tipo As String, macroEM As String
    Dim faltan As String, nCombos As Long, conDerivas As Boolean, dijo As String, hecho As String
    Dim apX As Long, apY As Long, resumen As String, cuadro As String, carga As String, avisoA As String

    mNoSePudo = ""

    Set sm = CadLinkEtabs.SapModel(True)
    If sm Is Nothing Then
        MsgBox "No se encontró ETABS abierto." & vbCrLf & vbCrLf & _
               "Abre el modelo en ETABS, córrelo y vuelve a pulsar «" & TITULO & "». No se leyó nada.", vbExclamation, TITULO
        Exit Sub
    End If
    If Not sm.GetModelIsLocked Then
        MsgBox "El modelo no tiene resultados." & vbCrLf & vbCrLf & _
               "Corre el análisis en ETABS y vuelve a pulsar «" & TITULO & "». No se leyó nada.", vbExclamation, TITULO
        Exit Sub
    End If

    ' El grupo y el análisis, antes de leer nada. Buscar las combinaciones cambia la selección para la
    ' salida: se guarda antes y se devuelve al final (también si se cancela).
    CadLinkEtabs.GuardarSalida sm
    DelEncabezado grupoEnc, analisisEnc
    grupo = ElGrupo(sm, grupoEnc, porQueGrupo)
    If Len(grupo) > 0 Then analisis = ElAnalisis(sm, analisisEnc, porQueAnalisis)
    If Len(grupo) = 0 Or Len(analisis) = 0 Then
        CadLinkEtabs.DevolverSalida sm
        Exit Sub
    End If
    tipo = analisis & "_" & grupo
    macroEM = MacroDe(tipo)
    conDerivas = (analisis = "DIN") And ExisteCaso(sm, CASO_X) And ExisteCaso(sm, CASO_Y)

    ' Desde aquí los cuadros de las macros del libro se juntan para el final.
    CadLinkJuntarCuadros True

    ' ---- 1. LONGITUD DE MUROS
    If CorrerPaso(1, "1 de 4, LONGITUD DE MUROS", "LONGITUD DE MUROS (Extract_WallLengths_SumByPier)", tipo, dijo) Then
        hecho = hecho & "   · LONGITUD DE MUROS (Extract_WallLengths_SumByPier): " & Dicho(dijo) & vbCrLf
    End If

    ' ---- 2. ELEM. MECA. y los antepechos. La «CARGA MAX» que toma la macro del grupo B es «1.4 CARGA MAX»; la
    ' del grupo A la dice el encabezado que escribió (CargaQueTomo): «1.5» con el libro de ahora (corregido en
    ' la ronda 7, tools/muros_grupo_a.py), «1.4» en una copia de antes. Si la macro del grupo A se detuvo antes
    ' de escribirlo, no se sabe cuál toma y no se dice qué combinaciones le faltan al modelo (el error ya va en
    ' el cuadro).
    If CorrerPaso(2, "2 de 4, ELEM. MECA.", "ELEM. MECA. (" & macroEM & ")", tipo, dijo) Then
        hecho = hecho & "   · ELEM. MECA. (" & macroEM & "): " & Dicho(dijo) & vbCrLf
        If grupo = "A" Then carga = CargaQueTomo()
    End If
    If grupo = "B" Then carga = CARGA_B
    If Len(carga) > 0 Then
        faltan = QueFaltan(sm, tipo, carga, nCombos)
        If Len(faltan) > 0 Then
            Anotar "ELEM. MECA.: el modelo no tiene " & faltan & "; " & macroEM & " lee " & nCombos & " de sus 4 combinaciones."
        End If
    End If
    If CorrerPaso(3, "2 de 4, antepechos", "Antepechos (AgregarAntepechos """ & tipo & """)", tipo, dijo) Then
        apX = ContarAntepechos(AP_X_INI, AP_X_FIN)
        apY = ContarAntepechos(AP_Y_INI, AP_Y_FIN)
        hecho = hecho & "   · Antepechos (AgregarAntepechos """ & tipo & """): "
        If apX + apY = 0 Then
            hecho = hecho & "ninguno (spandrels AP1X, AP1Y…, del botón 3a, con resultados)." & vbCrLf
        Else
            hecho = hecho & apX & " en X y " & apY & " en Y, en ELEM. MECA. desde la fila 412." & vbCrLf
        End If
        If Len(dijo) > 0 Then hecho = hecho & "      " & Dicho(dijo) & vbCrLf
    End If

    ' ---- 3. Las distorsiones
    If conDerivas Then
        If CorrerPaso(4, "3 de 4, distorsiones", "Distorsiones (Distorsiones_ETABS)", tipo, dijo) Then
            hecho = hecho & "   · ENTREPISO (Distorsiones_ETABS): " & Dicho(dijo) & vbCrLf
        End If
    ElseIf analisis = "DIN" Then
        Anotar "Distorsiones: no se leyeron, el modelo no tiene " & SinCasos(sm) & " (Distorsiones_ETABS lee SX_DIN y SY_DIN). " & _
               "Usa el botón «DISTORSIONES DESDE ETABS» del PANEL: pregunta qué casos usar."
    Else
        Anotar "Distorsiones: no se leyeron, el análisis es estático y Distorsiones_ETABS lee los casos dinámicos SX_DIN y SY_DIN. " & _
               "Usa el botón «DISTORSIONES DESDE ETABS» del PANEL: pregunta qué casos usar."
    End If

    ' ---- 4. Las filas de las hojas por nivel
    If CorrerPaso(5, "4 de 4, filas de las hojas por nivel", "Filas de las hojas por nivel (ActualizarFilasMuros)", tipo, dijo) Then
        hecho = hecho & "   · Las hojas por nivel (ActualizarFilasMuros): se ven solo los renglones con muro." & vbCrLf
        If Len(dijo) > 0 Then hecho = hecho & "      " & Dicho(dijo) & vbCrLf
    End If

    ' El aviso del grupo A, con lo que quedó en ELEM. MECA. (muros y antepechos): antes de devolver la
    ' selección para la salida, porque busca combinaciones.
    If grupo = "A" And carga = CARGA_B Then avisoA = AvisoDelGrupoA(sm)

    CadLinkJuntarCuadros False
    CadLinkEtabs.DevolverSalida sm
    Set sm = Nothing
    ThisWorkbook.Worksheets(HOJA_PANEL).Activate
    Application.StatusBar = False

    ' ---- El cuadro final
    resumen = DelResumen()
    If Len(mNoSePudo) > 0 Then
        cuadro = "Se leyó de ETABS lo que se pudo: revisa «Lo que no se pudo»." & vbCrLf & vbCrLf
    ElseIf Len(avisoA) > 0 Then
        cuadro = "Se leyó todo de ETABS. Lee el aviso del grupo A." & vbCrLf & vbCrLf
    Else
        cuadro = "Se leyó todo de ETABS." & vbCrLf & vbCrLf
    End If
    cuadro = cuadro & "Grupo " & grupo & " (" & porQueGrupo & ") y análisis " & IIf(analisis = "DIN", "dinámico", "estático") & _
            " (" & porQueAnalisis & ")." & vbCrLf & vbCrLf
    If Len(avisoA) > 0 Then cuadro = cuadro & "Aviso del grupo A: " & avisoA & vbCrLf & vbCrLf
    cuadro = cuadro & "Muros por nivel (RESUMEN):" & vbCrLf & resumen & vbCrLf
    If Len(mNoSePudo) > 0 Then cuadro = cuadro & "Lo que no se pudo:" & vbCrLf & mNoSePudo & vbCrLf
    If Len(hecho) > 0 Then cuadro = cuadro & "Lo que se hizo:" & vbCrLf & hecho
    MsgBox CadLinkEtabs.SinSaltoFinal(cuadro), IIf(Len(mNoSePudo) > 0 Or Len(avisoA) > 0, vbExclamation, vbInformation), TITULO
End Sub

'========================================================================== LOS PASOS
' Corre un paso (la macro del libro) y recoge lo que dijo: los cuadros de error y de aviso van a «Lo que
' no se pudo», con el nombre del paso; los demás vuelven en «dijo», en un renglón. Un error que la macro
' no atendió se anota igual y no detiene los demás pasos. False si el paso no se hizo (un error).
Private Function CorrerPaso(ByVal cual As Long, ByVal estado As String, ByVal nombre As String, ByVal tipo As String, ByRef dijo As String) As Boolean
    dijo = ""
    Application.StatusBar = TITULO & ": " & estado & "…"
    On Error GoTo Falla
    Select Case cual
        Case 1
            ThisWorkbook.Worksheets(HOJA_LONGITUD).Activate      ' la macro escribe en la hoja activa
            Extract_WallLengths_SumByPier
        Case 2
            Select Case tipo
                Case "DIN_A": ExportarElemMecanicosA
                Case "DIN_B": ExportarElemMecanicosB
                Case "EST_A": ExportarElemMecanicosESTA
                Case Else: ExportarElemMecanicosESTB
            End Select
        Case 3
            AgregarAntepechos tipo, True
        Case 4
            Distorsiones_ETABS
        Case 5
            ActualizarFilasMuros_Silencioso
    End Select
    On Error GoTo 0
    CorrerPaso = Recoger(nombre, dijo)
    Exit Function

Falla:
    Anotar nombre & ": se detuvo con el error " & Err.Number & " (" & Err.Description & ")."
    Recoger nombre, dijo                 ' lo que alcanzó a decir antes del error también va al cuadro
    CorrerPaso = False
End Function

' Los cuadros que juntó el intérprete en el paso (CadLinkCuadros: 1 los botones y el icono, 2 la macro,
' 3 el texto). False si alguno era de error.
Private Function Recoger(ByVal nombre As String, ByRef dijo As String) As Boolean
    Dim c As Variant, i As Long, icono As Long, t As String, partes As Variant, k As Long

    Recoger = True
    c = CadLinkCuadros()
    If IsEmpty(c) Then Exit Function
    For i = 1 To UBound(c, 1)
        icono = CLng(c(i, 1)) And 112
        t = EnUnRenglon(CStr(c(i, 3)))
        If icono = vbCritical Or icono = vbExclamation Then
            Anotar nombre & ": «" & t & "»"
            If icono = vbCritical Then Recoger = False
        Else
            dijo = dijo & IIf(Len(dijo) > 0, " · ", "") & t
            ' Un aviso dentro de un cuadro de información (Distorsiones_ETABS: «Sin resultado: PB X, …»).
            partes = Split(t, " · ")
            For k = LBound(partes) To UBound(partes)
                If UCase(Left(CStr(partes(k)), 13)) = "SIN RESULTADO" Or UCase(Left(CStr(partes(k)), 5)) = "AVISO" Then
                    Anotar nombre & ": «" & CStr(partes(k)) & "»"
                End If
            Next k
        End If
    Next i
End Function

' Para «Lo que no se pudo».
Private Sub Anotar(ByVal que As String)
    mNoSePudo = mNoSePudo & "   · " & que & vbCrLf
End Sub

' Lo que dijo una macro, entre comillas; «listo» si no dijo nada.
Private Function Dicho(ByVal t As String) As String
    If Len(t) = 0 Then Dicho = "listo." Else Dicho = "«" & t & "»"
End Function

' Un cuadro de una macro del libro en un renglón: sus renglones separados por « · », sin los vacíos ni
' los espacios de más («Hoja          :  ELEM. MECA.» queda «Hoja: ELEM. MECA.»).
Private Function EnUnRenglon(ByVal t As String) As String
    Dim partes As Variant, i As Long, p As String, r As String

    t = Replace(Replace(t, vbCrLf, vbLf), vbCr, vbLf)
    partes = Split(t, vbLf)
    For i = LBound(partes) To UBound(partes)
        p = Trim(CStr(partes(i)))
        Do While InStr(p, "  ") > 0
            p = Replace(p, "  ", " ")
        Loop
        p = Replace(p, " :", ":")
        If Len(p) > 0 Then r = r & IIf(Len(r) > 0, " · ", "") & p
    Next i
    EnUnRenglon = r
End Function

'========================================================================== EL GRUPO Y EL ANÁLISIS
' El grupo («A» o «B») y el análisis («DIN» o «EST») del último encabezado de ELEM. MECA., leídos como
' los lee AgregarAntepechos (M8, DetectarTipo): B1 dice el grupo y B2 las combinaciones. Sin encabezado,
' B y dinámico (DATOS E16 también toma el grupo B si B1 no dice «GRUPO A»).
Private Sub DelEncabezado(ByRef grupo As String, ByRef analisis As String)
    Dim t1 As String, t2 As String

    grupo = "B"
    analisis = "DIN"
    On Error GoTo Fin
    t1 = UCase(CStr(ThisWorkbook.Worksheets(HOJA_EM).Range("B1").Value))
    t2 = UCase(CStr(ThisWorkbook.Worksheets(HOJA_EM).Range("B2").Value))
    If InStr(1, t1, "GRUPO") = 0 Or InStr(1, t2, "COMBOS") = 0 Then Exit Sub
    If InStr(1, t1, "GRUPO B") = 0 Then grupo = "A"
    If InStr(1, t2, "DIN") = 0 Then analisis = "EST"
Fin:
End Sub

' «A» o «B», por las combinaciones de gravedad de cada grupo; "" si el usuario canceló. Decide la «CM + CVMAX»
' si el modelo tiene la de un solo grupo (es la de la carga de gravedad de la macro, dGrav); si tiene las dos o
' ninguna, la «CARGA MAX». Si tampoco decide: con combinaciones de los dos grupos se pregunta, y sin ninguna va
' el del último encabezado. Un modelo hecho para las macros como vienen («1.5 CM + 1.7 CVMAX» y «1.4 CARGA
' MAX») es del grupo A; el aviso del grupo A dice qué pasa con su «1.4 CARGA MAX».
Private Function ElGrupo(sm As Object, ByVal delEncabezado As String, ByRef porQue As String) As String
    Dim a1 As Boolean, a2 As Boolean, b1 As Boolean, b2 As Boolean, otro As String, r As Long

    a1 = ExisteCombo(sm, COMBO_A)
    a2 = ExisteCombo(sm, CARGA_A)
    b1 = ExisteCombo(sm, COMBO_B)
    b2 = ExisteCombo(sm, CARGA_B)
    If a1 <> b1 Then
        ElGrupo = IIf(a1, "A", "B")
        porQue = "el modelo tiene «" & IIf(a1, COMBO_A, COMBO_B) & "» y no «" & IIf(a1, COMBO_B, COMBO_A) & "»"
    ElseIf a2 <> b2 Then
        ElGrupo = IIf(a2, "A", "B")
        porQue = "el modelo " & IIf(a1, "tiene «" & COMBO_A & "» y «" & COMBO_B & "»", "no tiene «" & COMBO_A & "» ni «" & COMBO_B & "»") & _
                 ", y tiene «" & IIf(a2, CARGA_A, CARGA_B) & "», la del grupo " & ElGrupo & ", y no «" & IIf(a2, CARGA_B, CARGA_A) & "»"
    ElseIf Not (a1 Or a2) Then
        ElGrupo = delEncabezado
        porQue = "el del último encabezado de ELEM. MECA.: el modelo no tiene las combinaciones de gravedad de ningún grupo («" & _
                 COMBO_A & "» y «" & CARGA_A & "» del A, «" & COMBO_B & "» y «" & CARGA_B & "» del B)"
    Else
        otro = IIf(delEncabezado = "A", "B", "A")
        r = MsgBox("El modelo tiene las combinaciones de gravedad de los dos grupos: del grupo A, " & LasQueTiene(a1, a2, COMBO_A, CARGA_A) & _
                   ", y del grupo B, " & LasQueTiene(b1, b2, COMBO_B, CARGA_B) & "." & vbCrLf & vbCrLf & _
                   "¿Leo los elementos mecánicos del grupo " & delEncabezado & "? Es el del último encabezado de ELEM. MECA." & vbCrLf & vbCrLf & _
                   "Sí: grupo " & delEncabezado & "        No: grupo " & otro & "        Cancelar: no leer nada", _
                   vbYesNoCancel + vbQuestion, TITULO)
        If r = vbYes Then
            ElGrupo = delEncabezado
        ElseIf r = vbNo Then
            ElGrupo = otro
        End If
        porQue = "lo elegiste: el modelo tiene las combinaciones de los dos grupos"
    End If
End Function

' «"1.5 CM + 1.7 CVMAX" y "1.5 CARGA MAX"», o solo la que tenga el modelo: las de un grupo, para la pregunta.
Private Function LasQueTiene(ByVal tiene1 As Boolean, ByVal tiene2 As Boolean, ByVal c1 As String, ByVal c2 As String) As String
    If tiene1 And tiene2 Then
        LasQueTiene = "«" & c1 & "» y «" & c2 & "»"
    ElseIf tiene1 Then
        LasQueTiene = "«" & c1 & "»"
    Else
        LasQueTiene = "«" & c2 & "»"
    End If
End Function

' «DIN» o «EST», por las envolventes de sismo; "" si el usuario canceló. Un par completo gana a uno
' incompleto; con los dos completos, o uno de cada uno, se pregunta.
Private Function ElAnalisis(sm As Object, ByVal delEncabezado As String, ByRef porQue As String) As String
    Dim din As Long, est As Long, otro As String, r As Long

    din = Cuantas(sm, ENV_X_DIN, ENV_Y_DIN)
    est = Cuantas(sm, ENV_X_EST, ENV_Y_EST)
    If (din = 2) <> (est = 2) Then
        ElAnalisis = IIf(din = 2, "DIN", "EST")
        porQue = "el modelo tiene «" & IIf(din = 2, ENV_X_DIN, ENV_X_EST) & "» y «" & IIf(din = 2, ENV_Y_DIN, ENV_Y_EST) & "»"
    ElseIf din + est = 0 Then
        ElAnalisis = delEncabezado
        porQue = "el del último encabezado de ELEM. MECA.: el modelo no tiene «" & ENV_X_DIN & "» y «" & ENV_Y_DIN & "» ni «" & ENV_X_EST & "» y «" & ENV_Y_EST & "»"
    ElseIf din = 0 Or est = 0 Then
        ElAnalisis = IIf(din > 0, "DIN", "EST")
        porQue = "el modelo solo tiene una de sus dos envolventes"
    Else
        otro = IIf(delEncabezado = "DIN", "EST", "DIN")
        r = MsgBox("El modelo tiene las envolventes de los dos análisis: «" & ENV_X_DIN & "» y «" & ENV_Y_DIN & "» (dinámico) y «" & ENV_X_EST & "» y «" & ENV_Y_EST & "» (estático)." & vbCrLf & vbCrLf & _
                   "¿Leo los elementos mecánicos del análisis " & NombreDe(delEncabezado) & "? Es el del último encabezado de ELEM. MECA." & vbCrLf & vbCrLf & _
                   "Sí: " & NombreDe(delEncabezado) & "        No: " & NombreDe(otro) & "        Cancelar: no leer nada", _
                   vbYesNoCancel + vbQuestion, TITULO)
        If r = vbYes Then
            ElAnalisis = delEncabezado
        ElseIf r = vbNo Then
            ElAnalisis = otro
        End If
        porQue = "lo elegiste: el modelo tiene las envolventes de los dos análisis"
    End If
End Function

Private Function NombreDe(ByVal analisis As String) As String
    If analisis = "DIN" Then NombreDe = "dinámico" Else NombreDe = "estático"
End Function

' La macro del libro de cada tipo (los botones 3 del PANEL).
Private Function MacroDe(ByVal tipo As String) As String
    Select Case tipo
        Case "DIN_A": MacroDe = "ExportarElemMecanicosA"
        Case "DIN_B": MacroDe = "ExportarElemMecanicosB"
        Case "EST_A": MacroDe = "ExportarElemMecanicosESTA"
        Case Else: MacroDe = "ExportarElemMecanicosESTB"
    End Select
End Function

' Las combinaciones de la macro de ese tipo que el modelo no tiene («A», «B» y «C»), y en «hay» cuántas de sus
' 4 sí tiene. «carga» es la «CARGA MAX» que toma la macro (CargaQueTomo). Si es la del grupo B en una macro del
' grupo A, no se dice que falta: de ella habla el aviso del grupo A, y el usuario no tiene que agregarla.
Private Function QueFaltan(sm As Object, ByVal tipo As String, ByVal carga As String, ByRef hay As Long) As String
    Dim lista As Variant, i As Long, f As String, n As Long, delAviso As Boolean

    delAviso = (Right(tipo, 1) = "A" And carga = CARGA_B)
    lista = Array(IIf(Right(tipo, 1) = "A", COMBO_A, COMBO_B), carga, _
                  IIf(Left(tipo, 3) = "DIN", ENV_X_DIN, ENV_X_EST), IIf(Left(tipo, 3) = "DIN", ENV_Y_DIN, ENV_Y_EST))
    For i = 0 To 3
        If ExisteCombo(sm, CStr(lista(i))) Then
            n = n + 1
        ElseIf Not (i = 1 And delAviso) Then
            f = f & IIf(Len(f) > 0, ", ", "") & "«" & lista(i) & "»"
        End If
    Next i
    hay = n
    QueFaltan = f
End Function

' La «CARGA MAX» que tomó la macro de ELEM. MECA. del grupo A: la que dice el encabezado que escribió (B1
' «… GRUPO A …», B2 «Combos: 1.5 CM + 1.7 CVMAX  |  1.4 CARGA MAX  |  ENVOL X DIN  |  …»), como lee ese
' encabezado AgregarAntepechos (M8, DetectarTipo). "" si el encabezado no es de una macro del grupo A.
Private Function CargaQueTomo() As String
    Dim t1 As String, t2 As String

    On Error GoTo Fin
    t1 = UCase(CStr(ThisWorkbook.Worksheets(HOJA_EM).Range("B1").Value))
    t2 = UCase(CStr(ThisWorkbook.Worksheets(HOJA_EM).Range("B2").Value))
    If InStr(1, t1, "GRUPO A") = 0 Or InStr(1, t2, "COMBOS") = 0 Then Exit Function
    If InStr(1, t2, CARGA_B) > 0 Then
        CargaQueTomo = CARGA_B
    ElseIf InStr(1, t2, CARGA_A) > 0 Then
        CargaQueTomo = CARGA_A
    End If
Fin:
End Function

' El aviso del grupo A (ver el encabezado del módulo): las macros del grupo A de una copia de antes del libro
' toman «1.4 CARGA MAX», la del grupo B, y lo que eso hizo con este modelo. Solo cuando la macro de ELEM. MECA.
' la tomó.
Private Function AvisoDelGrupoA(sm As Object) As String
    Dim conB As Boolean, conA As Boolean, n As Long, t As String

    conB = ExisteCombo(sm, CARGA_B)
    conA = ExisteCombo(sm, CARGA_A)
    t = "las macros del grupo A del libro (ExportarElemMecanicosA y ExportarElemMecanicosESTA, de los módulos M2 y M4, y " & _
        "AgregarAntepechos, de M8) toman «" & CARGA_B & "», que es la combinación del grupo B, en lugar de «" & CARGA_A & "». "
    If conB Then
        n = CuantasRige(CARGA_B)
        t = t & "El modelo tiene «" & CARGA_B & "»: entró en los máximos de P, V2 y M3 de ELEM. MECA. y " & _
            IIf(n = 0, "no rige en ninguno", "rige en " & n & " de ellos")
        If conA Then t = t & "; «" & CARGA_A & "», que el modelo también tiene, no se leyó"
        t = t & "."
    ElseIf conA Then
        t = t & "El modelo no la tiene: las macros la saltaron sin avisar, y «" & CARGA_A & "», que el modelo sí tiene, " & _
            "no entró en los máximos de P, V2 y M3 de ELEM. MECA."
    Else
        t = t & "El modelo no tiene ninguna de las dos: las macros saltaron «" & CARGA_B & "» sin avisar."
    End If
    AvisoDelGrupoA = t & " Este libro es una copia de antes de la corrección: el libro de CadLink ya toma «" & CARGA_A & _
        "» en esas tres macros. Haz una copia nueva del libro (pestaña Hojas de cálculo) y vuelve a pulsar «" & TITULO & "»."
End Function

' En cuántos de los máximos de ELEM. MECA. rige esa combinación: las columnas «Combo P», «Combo V2» y «Combo
' M3» de cada piso (diez columnas por piso desde la B: Pier, Combo P, Pmax, Combo V2, V2max, Combo M3, M3max…),
' de los muros (renglones 6 a 407) y de los antepechos (416 a 616).
Private Function CuantasRige(ByVal combo As String) As Long
    Dim v As Variant, i As Long, j As Long, k As Long, n As Long

    v = ThisWorkbook.Worksheets(HOJA_EM).Range("B6:CW616").Value
    For j = 1 To UBound(v, 2)
        k = j Mod 10
        If k = 2 Or k = 4 Or k = 6 Then
            For i = 1 To UBound(v, 1)
                If Not IsError(v(i, j)) Then
                    If UCase(Trim(CStr(v(i, j)))) = UCase(combo) Then n = n + 1
                End If
            Next i
        End If
    Next j
    CuantasRige = n
End Function

' Cuántas de las dos combinaciones tiene el modelo.
Private Function Cuantas(sm As Object, ByVal a As String, ByVal b As String) As Long
    If ExisteCombo(sm, a) Then Cuantas = 1
    If ExisteCombo(sm, b) Then Cuantas = Cuantas + 1
End Function

' Si el modelo tiene la combinación: si ETABS la acepta para la salida, que es como la buscan las
' macros M2 a M5 (cuentan las que aceptó: «Combinaciones : 3 de 4»).
Private Function ExisteCombo(sm As Object, ByVal nombre As String) As Boolean
    Dim ret As Long

    On Error GoTo No
    ret = -1
    ret = sm.Results.Setup.SetComboSelectedForOutput(nombre, True)
    ExisteCombo = (ret = 0)
No:
End Function

' Si el modelo tiene ese caso o combinación, como lo busca Distorsiones_ETABS (M10, Existe): por su nombre,
' sin distinguir mayúsculas, entre los casos y las combinaciones.
Private Function ExisteCaso(sm As Object, ByVal nombre As String) As Boolean
    Dim n As Long, nombres() As String, i As Long, ret As Long

    On Error GoTo No
    ret = sm.LoadCases.GetNameList(n, nombres)
    For i = 0 To n - 1
        If UCase(nombres(i)) = UCase(nombre) Then ExisteCaso = True: Exit Function
    Next i
    n = 0
    ret = sm.RespCombo.GetNameList(n, nombres)
    For i = 0 To n - 1
        If UCase(nombres(i)) = UCase(nombre) Then ExisteCaso = True: Exit Function
    Next i
No:
End Function

' «SX_DIN», «SY_DIN» o «SX_DIN ni SY_DIN»: los que faltan.
Private Function SinCasos(sm As Object) As String
    Dim x As Boolean, y As Boolean

    x = ExisteCaso(sm, CASO_X)
    y = ExisteCaso(sm, CASO_Y)
    If Not x And Not y Then
        SinCasos = "«" & CASO_X & "» ni «" & CASO_Y & "»"
    ElseIf Not x Then
        SinCasos = "«" & CASO_X & "»"
    Else
        SinCasos = "«" & CASO_Y & "»"
    End If
End Function

'========================================================================== LO QUE QUEDÓ
' Cuántos antepechos escribió AgregarAntepechos en ELEM. MECA., entre dos filas (su nombre en B).
Private Function ContarAntepechos(ByVal desde As Long, ByVal hasta As Long) As Long
    Dim v As Variant, i As Long, n As Long

    v = ThisWorkbook.Worksheets(HOJA_EM).Range("B" & desde & ":B" & hasta).Value
    For i = 1 To UBound(v, 1)
        If Not IsError(v(i, 1)) Then
            If Len(Trim(CStr(v(i, 1)))) > 0 Then n = n + 1
        End If
    Next i
    ContarAntepechos = n
End Function

' Cuántos muros hay en cada nivel y qué no cumple, de RESUMEN: los renglones 8, 9, 10 y 20 cuentan los
' muros de cada sistema (confinados, con refuerzo interior, de concreto y no confinados), del 11 al 18
' las revisiones que no pasan (un muro puede contar en varias), el 19 los materiales (solo en C) y el 21
' el estado de cada nivel; las columnas C a L son la planta baja y los niveles 1 a 9. Los nombres de los
' niveles (renglón 7) y de las revisiones (columna A) son los de la hoja. Solo salen los niveles con
' muros, y en cada uno los muros que dan error en sus revisiones (ConError), que RESUMEN no cuenta.
Private Function DelResumen() As String
    Dim v As Variant, c As Long, k As Long, n As Long, r As String, sistemas As String, estado As String
    Dim conErr As Long, hojasErr As String

    v = ThisWorkbook.Worksheets(HOJA_RESUMEN).Range("A7:L21").Value      ' renglón 7 = 1 ... renglón 21 = 15
    For c = 3 To 12
        n = Num(v(2, c)) + Num(v(3, c)) + Num(v(4, c)) + Num(v(14, c))
        If n > 0 Then
            sistemas = ""
            Sistema sistemas, Num(v(2, c)), "de mampostería confinada"
            Sistema sistemas, Num(v(3, c)), "de mampostería con refuerzo interior"
            Sistema sistemas, Num(v(4, c)), "de concreto"
            Sistema sistemas, Num(v(14, c)), "de mampostería no confinada"
            If IsError(v(15, c)) Then estado = "la fórmula del estado da error" Else estado = UCase(Trim(CStr(v(15, c))))
            r = r & "   " & Texto(v(1, c)) & ": " & n & IIf(n = 1, " muro", " muros") & " (" & sistemas & "): " & estado & vbCrLf
            For k = 5 To 12
                If Num(v(k, c)) > 0 Then r = r & "      " & Texto(v(k, 1)) & ": " & Num(v(k, c)) & vbCrLf
            Next k
            conErr = ConError(CodigoDe(c), hojasErr)
            If conErr > 0 Then
                r = r & "      Muros con error en sus revisiones (RESUMEN no los cuenta): " & conErr & " (" & hojasErr & ")" & vbCrLf
                Anotar Texto(v(1, c)) & ": " & conErr & IIf(conErr = 1, " muro da", " muros dan") & " error en sus revisiones (" & hojasErr & ") y RESUMEN no " & _
                       IIf(conErr = 1, "lo cuenta", "los cuenta") & " entre los que no pasan. Revisa sus datos: el material de ELEM. MECA. (las notas de su " & _
                       "sección en ETABS) tiene que ser uno de la hoja MATERIALES, como TABIQUE, o CONCRETO."
            End If
        End If
    Next c
    If Num(v(13, 3)) > 0 Then r = r & "   " & Texto(v(13, 1)) & ": " & Num(v(13, 3)) & " (hoja MATERIALES)" & vbCrLf
    If Len(r) = 0 Then
        r = "   Ninguno." & vbCrLf
        Anotar "RESUMEN no tiene muros: revisa que el modelo tenga pier labels M1X, M2X… / M1Y… (botón 1 del PANEL) y que ELEM. MECA. los tenga."
    End If
    DelResumen = r
End Function

' Cuántos muros del nivel dan un error (#N/A, #¡VALOR!...) en la decisión de alguna de sus revisiones, las que
' cuenta RESUMEN (CV AD, CS AJ, FC U y MC BF): COUNTIF no cuenta un error como «NO PASA», y el nivel diría
' CUMPLE. Pasa, por ejemplo, si el material de ELEM. MECA. no es uno de la hoja MATERIALES. Los renglones 10 a
' 411 de las cuatro hojas son los mismos muros (el nombre en A). En «hojas», en cuáles hubo.
Private Function ConError(ByVal cod As String, ByRef hojas As String) As Long
    Dim prefijos As Variant, columnas As Variant, k As Long, ws As Object, ids As Variant, v As Variant, i As Long
    Dim malos() As Boolean, n As Long, enEsta As Boolean

    hojas = ""
    prefijos = Array("CV-", "CS-", "FC-", "MC-")
    columnas = Array("AD", "AJ", "U", "BF")
    ReDim malos(1 To 402)
    For k = 0 To 3
        Set ws = Nothing
        On Error Resume Next
        Set ws = ThisWorkbook.Worksheets(prefijos(k) & cod)
        On Error GoTo 0
        If Not ws Is Nothing Then
            ids = ws.Range("A10:A411").Value
            v = ws.Range(columnas(k) & "10:" & columnas(k) & "411").Value
            enEsta = False
            For i = 1 To 402
                If Not IsError(ids(i, 1)) Then
                    If Len(Trim(CStr(ids(i, 1)))) > 0 And IsError(v(i, 1)) Then
                        malos(i) = True
                        enEsta = True
                    End If
                End If
            Next i
            If enEsta Then hojas = hojas & IIf(Len(hojas) > 0, ", ", "") & prefijos(k) & cod
        End If
    Next k
    For i = 1 To 402
        If malos(i) Then n = n + 1
    Next i
    ConError = n
End Function

' El código de las hojas del nivel de una columna de RESUMEN: C = PB, D = 1N ... L = 9N.
Private Function CodigoDe(ByVal columna As Long) As String
    If columna = 3 Then CodigoDe = "PB" Else CodigoDe = (columna - 3) & "N"
End Function

Private Sub Sistema(ByRef lista As String, ByVal n As Long, ByVal cual As String)
    If n > 0 Then lista = lista & IIf(Len(lista) > 0, ", ", "") & n & " " & cual
End Sub

Private Function Num(ByVal x As Variant) As Long
    If IsError(x) Then Exit Function
    If IsNumeric(x) Then Num = CLng(x)
End Function

Private Function Texto(ByVal x As Variant) As String
    If Not IsError(x) Then Texto = Trim(CStr(x))
End Function
