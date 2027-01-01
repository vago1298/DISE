# Revisión del cortante basal de «1. ANALISIS SISMICO DINAMICO.xlsm» contra el MDOC CFE 2015 (Diseño por Sismo)

Ronda 21 · rama `wt-cortante21` · el libro **no se modificó** (SHA-256 `9cd662aa…a330` antes y después). Todo lo que sigue es un informe: las fórmulas propuestas las aplicas tú si estás de acuerdo.

## Cómo se revisó

- **Norma:** `MEMORIAS-DE-CALCULO/MDOC CFE 2015.pdf` (el MDOC 2015 del repositorio), leído en texto. Incisos usados: 3.3.1.4 (ρ), 3.3.2.4 y tabla 3.2 (α), 3.3.5.1 (método estático, ec. 3.8), 3.3.6.1 (modos), 3.3.6.3 (revisión por cortante basal), 3.3.7.1 y 3.3.7.2 (desplazamientos). En el PDF las ecuaciones son imágenes y el texto sale incompleto. Donde la ecuación no se lee completa lo digo.
- **Cálculo:** con el motor de CadLink (`LibroCalculo.Abrir` sobre una copia). Leí fórmulas y valores, y cambié datos para ver cómo responde la hoja: M8 = ER/EPR, VOX = 120 t, Te0X = 1.2 s y 0.315 s. También leí el XML de las hojas y el VBA (BASE REACTION, DERIVAS).
- **Valores guardados:** los resultados que trae el archivo son viejos, porque `tools/sismo_mdoc2015.py` cambió fórmulas sin recalcular. Por ejemplo, C45 guardado = 2 y calculado = 1.408. El libro trae `fullCalcOnLoad=1`, así que Excel recalcula al abrir. Las cifras de este informe son las calculadas.

Datos de la plantilla, ya calculados: WT = 964.42 t; VOX = 215.30 t; VOY = 169.93 t; Te0X = Te0Y = 0.31 s; Q = 2; Ro = 2; ρx = ρy = 1 (ρy pasa de 1.25 a 1 porque la condición 10 no cumple); α = 0.8; Ta = 0.1 s; Tb = 0.6 s; Tc = 2 s; k = 1.5; a(Te0) = Sa = 0.6228 g; a0 = 0.2216 g.

Resultado: 0.7·a/(Q'Rρ) = 0.1548, que da 149.3 t; a0/(Q'(0)R(0)ρ)·WT = 71.25 t. Los dos cortantes cumplen.

---

## 1. Lo que está bien

| Qué | Dónde | Comentario |
|---|---|---|
| a(Te0, β) elástica (sin reducir), con Acd si se activó | X/Y C57 | La columna P (Sa/g) se multiplica por D (Acd) si ACD = «Si». Es lo que pide 3.3.6.3: el mínimo divide entre Q'Rρ una sola vez. |
| Q'(Te0), R(Te0) y β(Te0) evaluados en Te0 | C44:C46 | X toma Q' x (columna G) y Y toma Q' y (columna H). R es la misma para las dos direcciones, que es correcto porque Ro es uno solo. |
| Q'(0) = 1, R(0) = Ro + 1, a(0) = a0 | C49:C52, C69 | Salen del renglón Te = 0 del espectro elegido. |
| Mínimo absoluto a(0)·WT/[Q'(0)R(0)ρ] y la variante con Acd(0) | F71, F74 | Coinciden con las recomendaciones de 3.3.6.3. |
| V0/WT contra 0.7·a(Te0)/[Q'R ρ] y el factor 0.7·…/(V0/WT) | G59, G62, A65, D67 | Es el criterio y el factor de incremento de 3.3.6.3 («…en una proporción tal que V0/WT iguale a este valor»). |
| ER/EPR con 'CORTANTE BASAL X'!M8 | X y Y (C44…C69, T), DATOS | Al cambiar a EPR, los parámetros espectrales y los mínimos cambian solos. Por ejemplo, F71 pasa de 71.25 a 62.34 t y G62 de 0.1548 a 0.1354. Y lee la M8 de la X. |
| ρ por número de crujías, limitado a 1 si no cumple la condición 10 u 11 o si la estructura es fuertemente irregular | ER Q8, Q9, AK12 | 3.3.1.4. |
| α de IRREGULARIDADES (tabla 3.2: 0.9, 0.8 o 0.7) | ER Q10 ← IRREGULARIDADES E53 | Se aplica en el espectro reducido (columnas I/J): αQ' nunca es menor que 1 (3.3.2.4). |
| WT = FZ de «WO SISMO», V0 = FX de SX_DIN y FY de SY_DIN (cortante dinámico, «Max») | C4, C7 | Es el peso con carga muerta y viva y el cortante modal-espectral en cada dirección. |
| X y Y no se mezclan | Y: C7 = E3 (FY), C8 = Q6, C10 = Q9, C45 = columna H | Correcto. Solo el rótulo A57 de la Y está mal (ver 2.10). |
| Coeficiente del método estático: el máximo del espectro reducido | ER Q12 (X) y C12 (Y) | Equivale a a(Ta)/[Q'(Ta)R(Ta)ρ] de 3.3.5.1 (ec. 3.8). |
| Unidades | WT y V en t; a en g; T en s | Son consistentes. V0/WT no tiene unidades. |

---

## 2. Problemas encontrados

### 2.1 El «CUMPLE» final no revisa el criterio del 70 % (alta)

- **Celdas:** X N79 y A78; Y O79 y A79.
- **Fórmula actual:** `=IF(C7<F71,("NO CUMPLE"),IF(C7<F74,("NO CUMPLE"),"CUMPLE"))`
- **Problema:** solo compara contra los mínimos de a(0). El criterio principal de 3.3.6.3 está en A65/G62 y no entra.
- **Prueba:** con VOX = 120 t (V0/WT = 0.124, menor que 0.1548), A65 dice «Se deben incrementar… factor 1.244». Al mismo tiempo N79 dice «CUMPLE» y A78 dice «No se requiere incrementar…». La hoja se contradice y, en la memoria, la conclusión final (A78) es la equivocada.
- **Qué pide el MDOC (3.3.6.3):** V0 ≥ 0.7·a(Te0,β)·[Acd]/[Q'(Te0)R(Te0)ρ]·WT y, en ningún caso, menos que a(0,β)·[Acd(0)]/[Q'(0)R(0)ρ]·WT.
- **Corrección propuesta (X; en Y igual, con O79):**
  ```
  N79: =IF(OR(G59<G62,C7<F71,C7<F74),"NO CUMPLE","CUMPLE")
  D67: =IF(MAX(G62*C4,F71,F74)>C7,MAX(G62*C4,F71,F74)/C7," ")
  A67: =IF(N79="NO CUMPLE","Factor de incremento:"," ")
  ```
  Con esto, el factor también cubre el caso en que gobierna el mínimo de a(0).
- **Lo que corregí en CadLink:** el recuadro del sismo (los pasos del análisis) ya no cuenta como «cumple» un cortante que no llega a alguno de los tres mínimos. Agrega la explicación con el factor (ver 4).

### 2.2 El mínimo del 70 % no lleva α (alta, unos 25 % del lado inseguro con esta plantilla)

- **Celda:** X/Y G62.
- **Fórmula actual:** `=(0.7*C57)/(C45*C46*C10)`
- **Problema:** C45 es Q'(Te0) sin α. Según 3.3.2.4, Q' «se multiplicará por α … a fin de obtener las fuerzas sísmicas reducidas», y αQ' no se toma menor que 1. El espectro que va a ETABS sí lleva α (ER columnas I/J y N/O). La revisión debe usar el mismo factor; si no, el mínimo sale más bajo que el que corresponde. El texto de 3.3.6.3 escribe Q'(Te0,Q) a secas, pero Q' ahí es el factor reductor por ductilidad definido en 3.2.4 y corregido por 3.3.2.4. Esa es la lectura que propongo; confírmala.
- **Efecto con la plantilla (α = 0.8):** αQ' = 1.127, el mínimo pasa de 0.1548 a 0.1935 y de 149.3 t a 186.6 t. VOX = 215.3 t sigue cumpliendo.
- **Corrección propuesta:** agregar un renglón (por ejemplo, el 48 de X y Y) y usarlo en G62:
  ```
  A48: α        C48: =IF('CORTANTE BASAL X'!$M$8="ER",'ESPECTRO (ER) MOC 2015'!$Q$10,'ESPECTRO (EPR) MOC 2015 '!$Q$10)
  E48: [Factor correctivo por irregularidad, 3.3.2.4 y tabla 3.2]
  G62: =(0.7*C57)/(MAX(1,C48*C45)*C46*C10)
  C63 (rótulo): αQ'(Te0X,Q)R(Te0X,R0)ρ
  ```
  En F71 y F74 no cambia nada, porque Q'(0) = 1 y entonces αQ'(0) se toma como 1.

### 2.3 Te0X y Te0Y escritos a mano, los dos con 0.31 s (media)

- **Celdas:** X/Y C12 (sin fórmula). También O4/O5 = C12, y N4 = 0 escrito a mano.
- **Problema:** 3.3.6.3 usa el periodo fundamental de la estructura en la dirección considerada. Nada en el libro lo trae del análisis modal. MASA PARTICIPATIVA solo tiene la tabla resumen (Static %/Dynamic %), sin periodos, y la macro de BASE REACTION no escribe C12. En la plantilla X y Y tienen el mismo valor, cuando el libro MODOS de la misma obra da 0.309 s (X) y 0.310 s (Y). VO MIN trae otros periodos, también a mano (0.85 y 0.81 s).
- **Corrección propuesta:** traer a MASA PARTICIPATIVA la tabla «Modal Participating Mass Ratios» de ETABS (Mode, Period, UX, UY, RZ), por ejemplo en A10:F…, y poner:
  ```
  'CORTANTE BASAL X'!C12: =INDEX('MASA PARTICIPATIVA'!$B$11:$B$400,MATCH(MAX('MASA PARTICIPATIVA'!$D$11:$D$400),'MASA PARTICIPATIVA'!$D$11:$D$400,0))
  'CORTANTE BASAL Y'!C12: igual, con la columna de UY.
  ```
  Si prefieres seguir capturándolo, deja C12 como dato con una nota «del modo con mayor UX de la tabla de modos». Además, quita o corrige N4.

### 2.4 La búsqueda de Te0 cae en el renglón anterior (baja; casi siempre del lado seguro)

- **Celdas:** X/Y C44, C45, C46 y C57: `VLOOKUP($C$12, …B19:S1019, n)` con coincidencia aproximada.
- **Problema:** los periodos de ER/EPR columna B se arman sumando (`=B19+0.01`). Desde 0.18 s el valor guardado queda un poco arriba del número redondo; por ejemplo, el renglón de 0.31 tiene 0.31000000000000005. Con Te0 = 0.31, VLOOKUP toma el renglón de 0.30: Q' = 1.408 en lugar de 1.422. Con Te0 = 0.315 toma 0.31. Lo comprobé con el motor de CadLink, que compara como Excel (doble precisión). En Excel no lo probé, pero la suma es la misma.
- **Efecto:** el error es menor al 1 % y en la meseta y la rama descendente queda del lado seguro.
- **Corrección propuesta** (la más local, sin tocar el espectro): `VLOOKUP(ROUND($C$12,2)+1E-9, …)` en las cuatro celdas. La alternativa, en ER y EPR: `B20: =ROUND(B19+0.01,2)` y copiarla hacia abajo.

### 2.5 Con EPR, los datos de la página 1 siguen siendo los de ER (media, de presentación)

- **Celdas:** X/Y C5 (Ts), C8:C11 (Q, Ro, ρ, ζ) y C13:C16 (Ta, Tb, Tc, k). Todas son `='ESPECTRO (ER) MOC 2015'!…`.
- **Problema:** con M8 = EPR la revisión usa el espectro EPR, pero la hoja muestra los datos de ER. En la plantilla, EPR!C10 vale Ts = 0.2 s y ER!C10 vale 0.1 s. Ese Ts entra en Acd (columna D). Ta, Tb, Tc y k de EPR salen de su propia tabla y pueden ser otros. Q, Ro, ρ y α de EPR ya apuntan a los de ER, así que esos coinciden.
- **Corrección propuesta:** `=IF($M$8="ER",'ESPECTRO (ER) MOC 2015'!C10,'ESPECTRO (EPR) MOC 2015 '!C10)` en C5, y lo mismo en C13 (B16), C14 (C16), C15 (M16) y C16 (P16). En Y, con `'CORTANTE BASAL X'!$M$8`. Conviene también un rótulo junto a A3: «Espectro: ER/EPR (M8)».

### 2.6 «Vo min» (C56) no es el cortante mínimo que gobierna (media, de presentación)

- **Celda:** C56 `=IF(M8="ER",ER!R19,EPR!R19)*C4`, con el rótulo «[Cortante basal mínimo requerido]».
- **Problema:** C56 es el espectro reducido en Te = 0 por WT, es decir, lo mismo que F71/F74 (71.25 t). El mínimo que gobierna es el mayor de 0.7·a(Te0)…·WT (149.3 t, o 186.6 t con α) y F71/F74. En la memoria se lee «Vo min = 71.25 t» antes de la revisión, y eso confunde.
- **Corrección propuesta:**
  ```
  C56: =MAX(G62*C4,F71,F74)
  E56: [Cortante basal mínimo que gobierna, 3.3.6.3]
  ```
  Otra opción es mover el renglón al final, como resumen (ver 3).

### 2.7 La sección citada es la de estructuras industriales (baja)

- **Celdas:** X/Y A2 = «SECCIÓN 3.4.11.3 MOC-SISMO-2015».
- **Problema:** 3.4.11.3 es la revisión por cortante basal de las estructuras industriales. Para edificios (TIPOS DE ESTRUCTURA = «3.3 TIPO 1 EDIFICIOS») es **3.3.6.3**. Además, X R61 = «3.3.2.1» y R62 = «3.4.12.2» son notas sueltas fuera del área de impresión.
- **Corrección propuesta:** `A2: SECCIÓN 3.3.6.3 MOC-SISMO-2015`, o una fórmula que tome la sección del tipo elegido en TIPOS DE ESTRUCTURA. Borrar R61:R62.

### 2.8 Acd se aplica sin revisar el tipo de terreno (baja)

- **Celdas:** C57 (y F74), con el interruptor `ER!S8 = "Si"`.
- **Problema:** 3.3.6.3 pide Acd «para estructuras con comportamiento histerético degradante ubicadas en terrenos Tipo II y III». La hoja lo aplica en cualquier terreno si S8 = «Si». Del lado seguro, porque Acd ≥ 1. El texto del PDF que leí trae la ecuación del criterio con Acd y no una con 0.8. Si tu edición dice 0.8, avísame.
- **Corrección propuesta (opcional):** en C57, cambiar `…="Si"` por `AND(…="Si",OR(ER!$C$6="II",ER!$C$6="III"))`. Lo mismo en el D19 del espectro, o un aviso junto a S8.

### 2.9 La masa participativa del 90 % no se revisa en la hoja (media)

- **Hoja:** MASA PARTICIPATIVA. Solo trae Static %/Dynamic % de UX, UY y UZ (99.99 %). No tiene ninguna fórmula que compare contra el 90 %, y no entra en la memoria. El aviso existe solo como mensaje de la macro de IRREGULARIDADES (`mAvisoModal`).
- **Qué pide el MDOC (3.3.6.1, diagrama de flujo):** sin acoplamiento, todos los modos con Te > 0.4 s y al menos tres de traslación por dirección; con acoplamiento, los modos que sumen al menos el 90 % del peso modal efectivo.
- **Corrección propuesta:**
  ```
  F1: ¿≥ 90 %?
  F2: =IF(E2>=90,"CUMPLE","NO CUMPLE")
  F3: =IF(E3>=90,"CUMPLE","NO CUMPLE")
  ```
  Y llevarla a la memoria en 2.3.3, o citar la suma acumulada de la tabla del libro MODOS.

### 2.10 Rótulos, consistencia y referencias frágiles (baja)

- **Y A57:** dice «a (Te0x,β)»; debe decir «a (Te0y,β)».
- **Rótulos:** «sobreresistencia» (E9, E46) debe ser «sobrerresistencia»; «pata Te=0» (E51) debe ser «para Te=0».
- **X C47 «ρb(Te0X)»:** vale 1 a mano y no lo usa nada (Y C47 = X C47). El parámetro del espectro es p(Te0) (ER columna E, que vale 0 si Te0 ≤ Tb). Corregir con `=IF($M$8="ER",VLOOKUP(…,4),VLOOKUP(…,4))` o borrar el renglón.
- **Posición de la conclusión:** en X está en A78/N79 y en Y en A79/O79. Conviene ponerla en el mismo renglón y la misma columna para que las dos páginas se vean iguales.
- **N2:O5 «Período fundamental»:** N5 = T5 = MAX(T7:T1006) es el **máximo de ax**, no un periodo, y N4 = 0. Está fuera del área de impresión. Quitar o rotular «ax máx (g)».
- **Columna T de X y Y:** salta del renglón 54 al 56 (T55 vacío) y T5 = MAX(T7:T1006) no llega a T1008. DATOS ya lo toma en cuenta, así que solo es estético.
- **BASE REACTION por posición:** C4/C7 toman D2, E3 y F4 de 'BASE REACTION ETABS/SAP' por su lugar. La macro las escribe en el orden que devuelve ETABS. Si cambia el orden o hay más pasos, la referencia apunta al caso equivocado. Más seguro: `=INDEX('BASE REACTION ETABS'!$D:$D,MATCH("SX_DIN",'BASE REACTION ETABS'!$A:$A,0))`, y lo mismo con FY de SY_DIN y FZ de WO SISMO.
- **Unidades de BASE REACTION:** la macro (Módulo9/10) no fija las unidades de ETABS. La hoja dice «t». Si el modelo está en kN, V0/WT sigue bien, pero los valores en t no. Sugerencia: `SapModel.SetPresentUnits 12` (Ton_m_C) en la macro. Es VBA, no lo toqué.
- **ER Q5:Q7 (Q, Ro) y Q4 (ζ):** caen en 2, 2 y 0.05 escritos dentro de la fórmula cuando TIPOS DE ESTRUCTURA C5 = «NO» o el tipo no trae valor, que es el caso de «3.3 TIPO 1 EDIFICIOS». QX y QY salen siempre iguales (los dos de TIPOS!C7). Para un edificio, Q (3.3.1.1) y Ro (3.3.1.3) dependen del sistema estructural. Conviene una celda de captura visible en lugar del 2 dentro de la fórmula.
- **Nota de A11/A18:** «ζ* … * Estructuras de Acero» con ζ = 0.05. La nota no queda clara para concreto. Revisar contra la tabla 3.1 o quitar el asterisco.
- **VO MIN:** es el mínimo de las NTC 2023 (amín = 0.04 a 0.06/R'), no del MDOC. Tiene sus propios periodos escritos a mano (0.85 y 0.81 s), distintos de C12. No se mezcla con la revisión del MDOC, pero conviene ponerle «NTC 2023» en el título para que no se confunda.

### 2.11 De paso, en DESPLAZAMIENTOS HORIZONTALES (para la parte 2; revísalo tú)

- **Mezcla de desplazamiento total y relativo:** J/K revisan `AND(H<=E, G<=F)`. G es el **desplazamiento total** del nivel (la macro DERIVAS: «desplazamiento máximo del nivel»; es acumulado, G9 = 1.47 mm con H9·3000 = 0.86 mm). F = h·Өlímite es el **relativo** permitido de un entrepiso. Comparar el total contra el relativo es conservador pero no es la revisión de 3.3.7. La revisión correcta es la de la distorsión H (o I en colapso).
- **Factor de colapso:** usa solo Q (J40, de la tabla 3.5 según el sistema: Q = 4 con «contraventeos excéntricos»), mientras el espectro está hecho con Q = 2. 3.3.7.2 multiplica por el factor «Q R(Te0,Ro)» (el texto del PDF sale incompleto en ese punto). Hay que revisar dos cosas: (a) que el Q de J40 sea el mismo del espectro; (b) si falta R (con Ro = 2, las distorsiones de colapso saldrían al doble).

---

## 3. Orden y presentación sugeridos (para la memoria, 2.3.4)

El orden actual es: datos (WT, Ts, V0, Q, Ro, ρ, ζ, Te0, Ta, Tb, Tc, k), después los parámetros en Te0 y en 0, después «Vo min» (el de a(0)), después el criterio del 70 %, después a(0) y los mínimos absolutos, y al final la conclusión. Eso pone el mínimo de a(0) antes y después del 70 %, y el «CUMPLE» final no resume las dos revisiones. Propuesta, siguiendo 3.3.6.3:

1. **Datos del análisis:** WT y V0 de ETABS (con el caso), Te0 del modo dominante, el espectro (ER/EPR) y Ts.
2. **Factores en Te0:** β, Q', α, αQ' (≥ 1), R y ρ; a(Te0,β) y Acd si aplica.
3. **Revisión 1 (70 %):** V0/WT contra 0.7·a·Acd/(αQ'·R·ρ).
4. **Revisión 2 (mínimo absoluto):** a(0)·Acd(0)/(Q'(0)·R(0)·ρ)·WT.
5. **Resumen:** el V0 mínimo que gobierna = máx. de las dos; V0 de diseño; el factor de escala, si hace falta («multiplica fuerzas y desplazamientos de SX_DIN por …», 3.3.6.3); y un solo CUMPLE / NO CUMPLE.

Lo mismo en X y en Y, en los mismos renglones. En la memoria convendría además una línea con la masa participativa de 2.3.3 (≥ 90 %).

---

## 4. Lo que corregí en CadLink (no en el Excel)

- **`client/src/CadLink.Memorias/Calculo/SismoDeHoja.cs`, `LeerCortante`:** el recuadro del sismo leía el estado del cortante de N79/O79. Por el problema 2.1, contaba como «cumple» un cortante menor que 0.7·a(Te0)·WT/(Q'Rρ). Ahora, si el actuante no llega a alguno de los tres mínimos que lee de la hoja, el estado es «NO CUMPLE». Agrega la conclusión «El cortante basal actuante (120.00 t) es menor que el mínimo 0.7·a(Te0)·WT / (Q'·R·ρ) = 149.29 t (…): no cumple 3.3.6.3 y hay que escalar … por 1.244, aunque la revisión de la hoja diga CUMPLE». La prueba está en la sección [33] de `tools/prueba-memorias`.
- **Lo que no cambié:** la memoria saca la tabla de la hoja tal cual, así que el texto de A78 («No se requiere incrementar…») sigue saliendo hasta que corrijas N79. El catálogo (`Proyecto/Catalogo.cs`) ya pone CORTANTE BASAL X y Y en 2.3.4 con sus dos áreas de impresión, en el orden correcto. No hacía falta cambiarlo.

## 5. Resumen de severidades

| # | Problema | Severidad |
|---|---|---|
| 2.1 | El CUMPLE final (N79/O79, A78/A79) ignora el criterio del 70 % | Alta |
| 2.2 | G62 sin α (mínimo un 25 % bajo con α = 0.8) | Alta (confirmar la lectura de 3.3.2.4) |
| 2.3 | Te0X/Te0Y a mano e iguales | Media |
| 2.5 | Con EPR se muestran Ts, Ta, Tb, Tc y k de ER | Media (presentación; Ts sí entra en Acd) |
| 2.6 | «Vo min» no es el mínimo que gobierna | Media (presentación) |
| 2.9 | No hay revisión del 90 % de masa en la hoja ni en la memoria | Media |
| 2.4 | VLOOKUP cae en el renglón anterior | Baja |
| 2.7 | Cita 3.4.11.3 en lugar de 3.3.6.3 | Baja |
| 2.8 | Acd sin revisar el terreno II/III | Baja |
| 2.10 | Rótulos, celdas sueltas, referencias por posición, unidades | Baja |
| 2.11 | Desplazamientos: total contra relativo; factor Q contra Q·R | A revisar |
