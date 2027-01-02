# Revisión del cortante basal de «1. ANALISIS SISMICO DINAMICO.xlsm» contra el MDOC CFE 2015 (Diseño por Sismo)

Ronda 21 · rama `wt-cortante21`, revisada en la ronda 23 (rama `wt-cortante23`, **sección 0**) · el libro **no se modificó** (SHA-256 `9cd662aa…a330` antes y después). Todo lo que sigue es un informe: las fórmulas propuestas las aplicas tú si estás de acuerdo.

**Ronda 23, en corto:** el «Se deben incrementar las fuerzas y desplazamientos» es el A65 de tu hoja. Tu Excel original no lo decía porque su mínimo del 70 % reducía la ordenada espectral dos veces (3 a 5 veces más bajo que el de 3.3.6.3). La plantilla de CadLink usa la ordenada elástica, como pide el MDOC. Si sale, revisa primero que V0 sea de ETABS corrido con el mismo espectro y que Te0 sea el real. Las afirmaciones 2.1 y 2.2 de la ronda 21 estaban sobrevaloradas o mal (0.4).

## Cómo se revisó

- **Norma:** `MEMORIAS-DE-CALCULO/MDOC CFE 2015.pdf` (el MDOC 2015 del repositorio), leído en texto. Incisos usados: 3.3.1.4 (ρ), 3.3.2.4 y tabla 3.2 (α), 3.3.5.1 (método estático, ec. 3.8), 3.3.6.1 (modos), 3.3.6.3 (revisión por cortante basal), 3.3.7.1 y 3.3.7.2 (desplazamientos). En el PDF las ecuaciones son imágenes y el texto sale incompleto. Donde la ecuación no se lee completa lo digo. *(Ronda 23: no son imágenes. Son texto con la fuente Symbol y se leen completas; ver 0.3.)*
- **Cálculo:** con el motor de CadLink (`LibroCalculo.Abrir` sobre una copia). Leí fórmulas y valores, y cambié datos para ver cómo responde la hoja: M8 = ER/EPR, VOX = 120 t, Te0X = 1.2 s y 0.315 s. También leí el XML de las hojas y el VBA (BASE REACTION, DERIVAS).
- **Valores guardados:** los resultados que trae el archivo son viejos, porque `tools/sismo_mdoc2015.py` cambió fórmulas sin recalcular. Por ejemplo, C45 guardado = 2 y calculado = 1.408. El libro trae `fullCalcOnLoad=1`, así que Excel recalcula al abrir. Las cifras de este informe son las calculadas.

Datos de la plantilla, ya calculados: WT = 964.42 t; VOX = 215.30 t; VOY = 169.93 t; Te0X = Te0Y = 0.31 s; Q = 2; Ro = 2; ρx = ρy = 1 (ρy pasa de 1.25 a 1 porque la condición 10 no cumple); α = 0.8; Ta = 0.1 s; Tb = 0.6 s; Tc = 2 s; k = 1.5; a(Te0) = Sa = 0.6228 g; a0 = 0.2216 g.

Resultado: 0.7·a/(Q'Rρ) = 0.1548, que da 149.3 t; a0/(Q'(0)R(0)ρ)·WT = 71.25 t. Los dos cortantes cumplen.

## 0. Ronda 23: «me dice que se deben incrementar las fuerzas y desplazamientos»

Rama `wt-cortante23`. El libro sigue **sin modificarse** (SHA-256 `9cd662aa…a330`). Esta sección corrige lo que la ronda 21 dijo mal y explica de dónde sale el mensaje. Donde choque con las secciones 1 a 5, vale esta.

### 0.1 De dónde sale el mensaje

- **Es el texto de tu propia hoja.** `'CORTANTE BASAL X'!A65` (y la misma celda en Y) tiene `=IF(G59<G62,"Se deben incrementar todas las fuerzas de diseño y los desplazamientos laterales correspondientes","No se requiere incrementar…")`, y D67 da el factor G62/G59. Esa fórmula es la de tu libro original, sin cambios. CadLink la calcula y la muestra en la vista de CORTANTE BASAL X/Y y en la memoria (2.3.4).
- **No es el texto que agregó CadLink en la ronda 21** (commit `c67facf`, `SismoDeHoja.LeerCortante`). Ese texto queda en `SismoApp.Cortantes` y `SismoApp.Pasos`, que la página del sismo ya no muestra (rondas 15 y 18) y que la memoria no usa. Tampoco hay un aviso de CadLink con ese texto.
- A65 cambia a «Se deben incrementar…» cuando V0/WT (G59) es menor que G62. Lo que cambió entre tu Excel original y la copia de CadLink es **G62** (y el espectro; ver 0.5).

### 0.2 Por qué en tu Excel original no salía

En la ronda 5d7d707 (`tools/sismo_mdoc2015.py`, correcciones 7 a 9), CadLink reescribió estas celdas de la plantilla. El cambio no lo hiciste tú, y la ronda 21 no lo aclaró:

| Celda (X) | Tu libro original | Plantilla de CadLink |
|---|---|---|
| C57 a(Te0,β) | `VLOOKUP(C12, ER!B18:S1019, 17)` = columna R = **ax (g)**, la ordenada ya reducida = a/(αQ′Rρ) | `VLOOKUP($C$12, ER!$B$19:$S$1019, 15)` = columna P = **Sa (g)**, la ordenada elástica (por Acd si S8 = «Si») |
| C45 Q′(Te0) | `ER!Q5` = Q = 2 | Q′ en Te0 (columna G) = 1.408 |
| C46 R(Te0) | `ER!Q7` = Ro = 2 | R en Te0 (columna K) = 2 |
| C69 a(0) | `ER!R19` = ax(0), reducida | `ER!P19` = Sa(0), elástica |
| Y: C57, C45, C69 | ay (columna S), Q′ y de ER Q6, R y β de la X | Sa, Q′ y (columna H), R en Te0 |

G62 sigue siendo `=(0.7*C57)/(C45*C46*C10)` y F71 `=(C69*C4/(C51*C50*C10))`. En tu original, C57 y C69 ya venían divididos entre αQ′Rρ, y G62 y F71 los volvían a dividir entre Q·Ro·ρ (o Q′(0)·R(0)·ρ). **La ordenada se reducía dos veces.**

Con los datos de la plantilla (WT = 964.42 t, VOX = 215.30 t, VOY = 169.93 t, Te0 = 0.31 s, Q = Ro = 2, α = 0.8):

| | Original X | Plantilla X | Original Y | Plantilla Y |
|---|---|---|---|---|
| ρ (C10) | 1 | 1 | 1.25 | 1 |
| a(Te0) (C57) | 0.2764 | 0.6228 | 0.2211 | 0.6228 |
| G62 = 0.7·a/(Q′Rρ) | 0.0484 (46.65 t) | 0.1548 (149.28 t) | 0.0310 (29.86 t) | 0.1548 (149.28 t) |
| F71 = a(0)·WT/(Q′(0)R(0)ρ) | 23.75 t | 71.25 t | 15.20 t | 71.25 t |
| V0/WT (G59) | 0.2232 | 0.2232 | 0.1762 | 0.1762 |

El mínimo del 70 % de tu original es 3.2 veces menor en X y 5 veces menor en Y que el que pide el MDOC. El mínimo absoluto es 3 y 4.7 veces menor. Con los datos de la plantilla, las dos versiones dicen «No se requiere incrementar…». La diferencia aparece cuando el espectro sube (0.5): la versión original casi nunca pide escalar.

### 0.3 Qué dice el MDOC 2015

Lo leí del PDF (`MEMORIAS-DE-CALCULO/MDOC CFE 2015.pdf`), esta vez con las ecuaciones. Son texto con la fuente Symbol (β, ρ y ′ salen como U+F062, U+F072 y U+F0A2), no imágenes como dijo la ronda 21. Las páginas son las impresas, que coinciden con las del PDF.

- **3.3.6.3 Revisión por cortante basal (p. 88):** «Si con el método dinámico aplicado se encuentra que, en la dirección considerada, la relación V0/WT es menor que 0.7 a(Te0,β)/[Q′(Te0,Q) R(Te0,Ro) ρ] o 0.7 a(Te0,β) Acd(Te0)/[Q′(Te0,Q) R(Te0,Ro) ρ] para estructuras con comportamiento histerético degradante ubicadas en terrenos Tipo II y III (suelos blandos), según sea el caso, se incrementarán todas las fuerzas de diseño y los desplazamientos laterales correspondientes en una proporción tal que V0/WT iguale a este valor.»
- **Recomendaciones de 3.3.6.3 (p. 89):** «Esta condición implica que siempre debe hacerse el análisis estático […]. La fuerza cortante basal de diseño no puede ser menor que 70% de la que suministraría dicho análisis tomando en cuenta el periodo fundamental de la estructura. Sin embargo, en ningún caso el cortante será menor que a(0,β)/[Q′(0,Q) R(0,Ro) ρ]·WT o a(0,β) Acd(0)/[Q′(0,Q) R(0,Ro) ρ]·WT, donde Te = 0.»
- **Qué es a(Te,β):** en 3.3.5.1 (p. 79) el cortante estático es «la ordenada espectral máxima normalizada, a(Ta,β), reducida por ductilidad, redundancia y sobrerresistencia y multiplicado por el peso total». La ec. 3.8 (p. 80) es V0/WT = a(Ta,β)/[Q′(Ta,Q) R(Ta,Ro) ρ]. En 3.2.4 (p. 49): «las ordenadas espectrales se dividirán por el factor reductor por ductilidad Q′(Te,Q) a fin de obtener las fuerzas sísmicas reducidas». a(Te,β) es la ordenada del espectro de diseño transparente (3.1.6, ec. 1.8, p. 32), **sin reducir**. La reducción la hace el denominador de 3.3.6.3, una sola vez.
- **α, 3.3.2.4 (p. 75):** «el factor reductor por ductilidad Q′(Te,Q) […] se multiplicará por el factor α indicado en la tabla 3.2 a fin de obtener las fuerzas sísmicas reducidas por ductilidad. Sin embargo, en ningún caso αQ′(Te,Q) se tomará menor que la unidad.» La ecuación de 3.3.6.3 no lleva α.

### 0.4 Lo que la ronda 21 dijo mal

- **(a) «El CUMPLE final ignora el criterio del 70 %» (2.1, severidad alta).** Es cierto que N79/O79 solo comparan contra los mínimos de a(0). Lo que estuvo mal fue presentarlo como una revisión que falta. La hoja sí hace la revisión del 70 %: G59 contra G62, con el texto en A65 y el factor en D67. El criterio es obligatorio, porque está en el cuerpo del inciso («se incrementarán»). Lo que pide si no se cumple es **escalar** las fuerzas y los desplazamientos del análisis dinámico; la norma no lo trata como un «no cumple» de la estructura. El único defecto es de presentación: cuando A65 pide escalar, A78 sigue diciendo «No se requiere incrementar…». Baja a **media (presentación)**. La fórmula para N79 de 2.1 sigue siendo opcional y solo unifica el texto.
- **(b) «G62 no lleva α» (2.2, severidad alta, «25 % del lado inseguro»).** Está mal como requisito. La ecuación de 3.3.6.3 dice Q′(Te0,Q)·R(Te0,Ro)·ρ, sin α, y G62 sigue la letra de la norma. Meter α (αQ′ ≥ 1) es una lectura conservadora, porque en el análisis dinámico α ya va en el espectro: sube el mínimo 25 % con α = 0.8. No es un error de la hoja. Baja a **opcional**.
- **Lo que no dijo la ronda 21:** que C57, C45, C46 y C69 de la plantilla ya no son los de tu libro (0.2). La ronda 21 revisó la versión corregida por CadLink y la dio por buena («Lo que está bien», sección 1). Esa parte sí es correcta según 0.3.
- **2.4 (VLOOKUP en el renglón anterior):** ahora está comprobado en Excel. El C57 que guardó Excel en tu libro original (0.276412426234314) es el ER!R49, el renglón de 0.30 s, aunque Te0 = 0.31 s, porque B50 vale 0.31000000000000011. El motor de CadLink hace lo mismo.

### 0.5 Por qué puede salir en tu copia: el espectro cambió y V0 no

Cuando el espectro sube, G62 sube en proporción, pero V0 (C7, de BASE REACTION) es el de la última corrida de ETABS. Lo que sube el espectro en la copia de CadLink:

- FSit y FRes de ER siempre como PRODISIS;
- la zona que escribe «Calcular con PRODISIS»;
- el terreno;
- ρ limitado a 1 por IRREGULARIDADES (ER AK12; en la plantilla, ρy pasó de 1.25 a 1);
- el selector ER/EPR de M8.

Ejemplo con la plantilla y «Calcular con PRODISIS» en lon −99.1332, lat 19.4326, terreno III (a0 = 276.6 cm/s², Sa(0.30 s) = 1.097 g, Q′ = 1.212, αQ′ < 1, así que se toma 1):

| | V0 de la plantilla (ETABS con el espectro de antes) | V0 con ETABS corrido con este espectro |
|---|---|---|
| VOX / VOY | 215.30 t / 169.93 t | ≈ 427.3 t / 337.2 t (×1.98, lo que subió ax en Te0) |
| G59 X / Y | 0.2232 / 0.1762 | 0.443 / 0.350 |
| G62 (X y Y) | 0.3168 (305.51 t) | 0.3168 |
| A65 | «Se deben incrementar…», factor 1.419 (X) y 1.798 (Y) | «No se requiere…» |
| N79/O79 (mínimo con a(0), 90.63 t) | CUMPLE | CUMPLE |

Con tus fórmulas originales y el mismo V0 viejo, el mínimo sería 92.6 t (X) y nunca lo pediría. Cuando veas «Se deben incrementar…», revisa dos cosas:

1. Que **V0 sea del mismo espectro**: manda el espectro a ETABS, corre el modelo y vuelve a leer BASE REACTION.
2. Que **Te0 (C12) sea el periodo real** de la dirección. Está escrito a mano (2.3): con un Te0 equivocado, a(Te0) se lee en otro punto del espectro.

Si con las dos cosas en orden A65 sigue pidiendo escalar, 3.3.6.3 lo exige. Multiplica las fuerzas y los desplazamientos de SX_DIN (o SY_DIN) por D67. En ETABS basta con el factor de escala del caso de respuesta espectral.

### 0.6 El motor de CadLink contra lo que guardó Excel

- **Tu libro original** (`MEMORIAS-DE-CALCULO/1. ANALISIS SISMICO DINAMICO.xlsm`): 60 128 fórmulas, **60 128 iguales** a lo que guardó Excel, 0 distintas. Incluye todas las de CORTANTE BASAL X/Y, ESPECTRO (ER)/(EPR), DATOS, BASE REACTION ETABS/SAP, MASA PARTICIPATIVA, VO MIN e IRREGULARIDADES. El motor no tiene errores en estas hojas.
- **La plantilla de CadLink:** 60 175 fórmulas, 54 135 iguales y 6 040 distintas. Todas las diferencias vienen de fórmulas que reescribió `tools/sismo_mdoc2015.py` sin recalcular lo guardado:
  - ER Q9 y AK12: ρy de 1.25 a 1. De ahí sale ×1.25 exacto en ER y EPR (columnas O y S y C12: 2 003 cada hoja), DATOS H (1 001) y CORTANTE BASAL Y (T, N5, C56: 1 004).
  - CORTANTE BASAL X/Y: C45, C57, C69, G62, F71 y F74, y X T1007:T1008 (con DATOS E1004:E1005).
  - ER AN52: FSit B-III, que se había guardado con un valor a mano.
  - ER W12: el aviso de Fres.
  - VO MIN: B4, F11:F12 y H11:H12, que eran #REF!.
  - TIPOS DE ESTRUCTURA: F7 y C8, hoja nueva.
  
  TIPOS DE ESTRUCTURA no existe en tu original. Ninguna diferencia es del motor.

### 0.7 Lo que cambié en CadLink (ronda 23)

- **La regla de `c67facf` se queda.** El MDOC sí exige el criterio del 70 % (0.3). Cambié el texto para que diga qué revisión es, con sus números, la celda, el inciso, el factor y lo que sí cumple, sin alarma, y para que recuerde que V0 debe ser del mismo espectro. Ejemplo: «MDOC 2015, 3.3.6.3 (p. 88) en X: V0/WT = 215.30 t / 964.42 t = 0.2232, menor que 0.7·a(Te0,β)/[Q′(Te0)·R(Te0)·ρ] = 0.3168 (CORTANTE BASAL X!G62); el mínimo es 305.51 t. Lo que pide el inciso es multiplicar las fuerzas y los desplazamientos del análisis dinámico en X por 1.419; no es una falla del modelo. El «CUMPLE» de la hoja es el del mínimo con a(0) (90.63 t), que sí se cumple. Si cambiaste el espectro […] vuelve a mandarlo, correr y leer BASE REACTION […]». Está en `SismoDeHoja.ConclusionDelEscalado`.
- **Pruebas:** la sección [36] de `tools/prueba-memorias` (`CortanteBasalRonda23.cs`) comprueba:
  - las diferencias contra Excel (solo las celdas de 0.6);
  - G62 con la ordenada elástica, dividida una sola vez;
  - el renglón de VLOOKUP;
  - el caso de 0.5, con el V0 viejo y con el V0 corrido otra vez;
  - el texto nuevo.
  
  La sección [34] se ajustó al texto nuevo.
- **Sin cambios:** la hoja, sus macros y el motor de cálculo.

---

## 1. Lo que está bien

| Qué | Dónde | Comentario |
|---|---|---|
| a(Te0, β) elástica (sin reducir), con Acd si se activó | X/Y C57 | La columna P (Sa/g) se multiplica por D (Acd) si ACD = «Si». Es lo que pide 3.3.6.3: el mínimo divide entre Q'Rρ una sola vez. |
| Q'(Te0), R(Te0) y β(Te0) evaluados en Te0 | C44:C46 | X toma Q' x (columna G) y Y toma Q' y (columna H). R es la misma para las dos direcciones, que es correcto porque Ro es uno solo. |
| Q'(0) = 1, R(0) = Ro + 1, a(0) = a0 | C49:C52, C69 | Salen del renglón Te = 0 del espectro elegido. |
| Mínimo absoluto a(0)·WT/[Q'(0)R(0)ρ] y la variante con Acd(0) | F71, F74 | Coinciden con las recomendaciones de 3.3.6.3. |
| V0/WT contra 0.7·a(Te0)/[Q'R ρ] y el factor 0.7·…/(V0/WT) | G59, G62, A65, D67 | Es el criterio y el factor de incremento de 3.3.6.3 («…en una proporción tal que V0/WT iguale a este valor»). *(Ronda 23: C57 y C45 ya no son los de tu libro original; ver 0.2.)* |
| ER/EPR con 'CORTANTE BASAL X'!M8 | X y Y (C44…C69, T), DATOS | Al cambiar a EPR, los parámetros espectrales y los mínimos cambian solos. Por ejemplo, F71 pasa de 71.25 a 62.34 t y G62 de 0.1548 a 0.1354. Y lee la M8 de la X. |
| ρ por número de crujías, limitado a 1 si no cumple la condición 10 u 11 o si la estructura es fuertemente irregular | ER Q8, Q9, AK12 | 3.3.1.4. |
| α de IRREGULARIDADES (tabla 3.2: 0.9, 0.8 o 0.7) | ER Q10 ← IRREGULARIDADES E53 | Se aplica en el espectro reducido (columnas I/J): αQ' nunca es menor que 1 (3.3.2.4). |
| WT = FZ de «WO SISMO», V0 = FX de SX_DIN y FY de SY_DIN (cortante dinámico, «Max») | C4, C7 | Es el peso con carga muerta y viva y el cortante modal-espectral en cada dirección. |
| X y Y no se mezclan | Y: C7 = E3 (FY), C8 = Q6, C10 = Q9, C45 = columna H | Correcto. Solo el rótulo A57 de la Y está mal (ver 2.10). |
| Coeficiente del método estático: el máximo del espectro reducido | ER Q12 (X) y C12 (Y) | Equivale a a(Ta)/[Q'(Ta)R(Ta)ρ] de 3.3.5.1 (ec. 3.8). |
| Unidades | WT y V en t; a en g; T en s | Son consistentes. V0/WT no tiene unidades. |

---

## 2. Problemas encontrados

### 2.1 El «CUMPLE» final no revisa el criterio del 70 % (ronda 21: alta; ronda 23: media, de presentación; ver 0.4)

> **Ronda 23:** la hoja sí hace esta revisión, en A65 y D67. Solo el resumen (N79, A78) no la toma en cuenta. Lo que pide 3.3.6.3 es escalar, no declarar que la estructura no cumple.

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

### 2.2 El mínimo del 70 % no lleva α (ronda 21: alta; ronda 23: **opcional**; ver 0.4)

> **Ronda 23:** la ecuación de 3.3.6.3 (p. 88) no lleva α, y G62 sigue la letra de la norma. Lo que sigue es una lectura conservadora, no un requisito. «Del lado inseguro» estaba mal dicho.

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
- **Problema:** los periodos de ER/EPR columna B se arman sumando (`=B19+0.01`). Desde 0.18 s el valor guardado queda un poco arriba del número redondo; por ejemplo, el renglón de 0.31 tiene 0.31000000000000005. Con Te0 = 0.31, VLOOKUP toma el renglón de 0.30: Q' = 1.408 en lugar de 1.422. Con Te0 = 0.315 toma 0.31. Lo comprobé con el motor de CadLink, que compara como Excel (doble precisión). *(Ronda 23: comprobado también en Excel. El C57 que guardó tu libro original es el R49, el renglón de 0.30.)*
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

> **Ronda 23:** la regla se queda, con el texto nuevo de 0.7.

- **`client/src/CadLink.Memorias/Calculo/SismoDeHoja.cs`, `LeerCortante`:** el recuadro del sismo leía el estado del cortante de N79/O79. Por el problema 2.1, contaba como «cumple» un cortante menor que 0.7·a(Te0)·WT/(Q'Rρ). Ahora, si el actuante no llega a alguno de los tres mínimos que lee de la hoja, el estado es «NO CUMPLE». Agrega la conclusión «El cortante basal actuante (120.00 t) es menor que el mínimo 0.7·a(Te0)·WT / (Q'·R·ρ) = 149.29 t (…): no cumple 3.3.6.3 y hay que escalar … por 1.244, aunque la revisión de la hoja diga CUMPLE». La prueba está en la sección [33] de `tools/prueba-memorias`.
- **Lo que no cambié:** la memoria saca la tabla de la hoja tal cual, así que el texto de A78 («No se requiere incrementar…») sigue saliendo hasta que corrijas N79. El catálogo (`Proyecto/Catalogo.cs`) ya pone CORTANTE BASAL X y Y en 2.3.4 con sus dos áreas de impresión, en el orden correcto. No hacía falta cambiarlo.

## 5. Resumen de severidades

| # | Problema | Severidad |
|---|---|---|
| 2.1 | El CUMPLE final (N79/O79, A78/A79) no resume el criterio del 70 %, que la hoja hace en A65/D67 | Media (presentación; era «Alta» en la ronda 21) |
| 2.2 | G62 sin α: así lo dice 3.3.6.3; con α sería un 25 % más conservador | Opcional (era «Alta» en la ronda 21) |
| 2.3 | Te0X/Te0Y a mano e iguales | Media |
| 2.5 | Con EPR se muestran Ts, Ta, Tb, Tc y k de ER | Media (presentación; Ts sí entra en Acd) |
| 2.6 | «Vo min» no es el mínimo que gobierna | Media (presentación) |
| 2.9 | No hay revisión del 90 % de masa en la hoja ni en la memoria | Media |
| 2.4 | VLOOKUP cae en el renglón anterior | Baja |
| 2.7 | Cita 3.4.11.3 en lugar de 3.3.6.3 | Baja |
| 2.8 | Acd sin revisar el terreno II/III | Baja |
| 2.10 | Rótulos, celdas sueltas, referencias por posición, unidades | Baja |
| 2.11 | Desplazamientos: total contra relativo; factor Q contra Q·R | A revisar |
