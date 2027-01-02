# Losas en dos direcciones y losa nervada: leer de ETABS o SAP2000 y diseñar todos los tableros (ronda 27)

Pedido del usuario: «vamos a sistema de piso, compara esas 2 formas de calcular una losa en dos direcciones y quédate con la más completa, agrega una opción que diga «Leer de ETABS» y que si por ejemplo agarro 25 tableros, esos 25 tableros me los diseña; obviamente de ETABS o SAP debe leer las cargas […] deja la posibilidad de modificar parámetros […] haz lo mismo para la losa aligerada o nervada; y muy aparte es lo de sacar flechas, eso no lo toques porque ya funciona. No se te olvide que cuando se agregue a la memoria de cálculo se agreguen imágenes de referencia.»

## 1. Las dos formas de calcular la losa en dos direcciones

En el panel «Sistema de piso» había dos libros para lo mismo:

- **A.** «Losa maciza en dos direcciones»: `LOSA EN DOS DIRECCIONES - NTC 2023.xlsx` (hojas LOSA EN DOS DIRECCIONES y FLECHAS). Lo escribe `tools/hojas_ntc/losa_dos_direcciones.py` y `tools/prueba-hojas-ntc` lo compara contra el motor `CadLink.Diseno/Concreto/Losas/LosaPerimetral.cs`.
- **B.** «Losa maciza (de la empresa)»: `LOSA MACIZA - NTC 2023 - FINAL ACTUALIZADO.xlsm` (RESUMEN y cuatro hojas de tablero).

Revisadas contra la NTC-Concreto 2023 (3.4.2 a 3.4.5, 6.7, 5.2, 5.5, 4.13 y 13.4):

| Qué pide la norma | A (NTC 2023, se queda) | B (de la empresa) |
|---|---|---|
| Tabla 3.4.2.1, 7 tipos de tablero, casos I y II, interpolación en m | Sí; el tipo sale solo de los cuatro bordes (continuo/discontinuo); coeficientes iguales a los impresos | Sí, pero el tipo se escoge de una lista (se puede escoger un tipo que no corresponde a los bordes) |
| Dos bordes opuestos discontinuos (la tabla no trae ese tablero) | Avisa y usa el «extremo» del lado seguro | No lo contempla |
| Claros de cálculo (caso I libres; caso II entre ejes ≤ libre + 2h) | Los calcula | Los captura el usuario (solo lo dice en una nota) |
| 3.4.2.1 c): negativos de vecinos ≤ 50 % | Se revisa con los vecinos | Solo una nota |
| 3.4.3.1: distribución del desequilibrio (2/3 o todo, rigidez d³/a1) | Sí, con los cuatro vecinos | No |
| 3.4.2.1 d): viva/muerta ≤ 2.5 (≤ 1.5 no monolítica) | Sí | Sí |
| Muros sobre el tablero (3.4.4.2 y 3.4.4.3) | Hasta 3 muros, factor interpolado | Un muro |
| Cargas concentradas (3.4.5) | **No** | Sí (suma P/2π(1 − 2r/3Rb) a cada momento, del lado seguro) |
| Franjas de columna (0.60, nota 1) | Sí, informativas | No |
| Flexión con el peralte de cada lecho | Sí (corto por fuera, largo por dentro, superiores según el cruce) | Sí con d − db en el largo; una sola varilla para todo |
| Varilla y separación por lecho | Cada lecho la suya | Una varilla para toda la losa |
| As mín 0.0018·b·h, s ≤ 2h y 45 cm, sección controlada por tensión (6.7.3.3.1) | Sí | Sí |
| Esquinas exteriores (6.7.7.3.1) | Sí, solo si dos bordes adyacentes son discontinuos | Con `tipo ≥ 4`: incluye el tablero «extremo con lado corto continuo» y el «aislado», bien, pero se calcula para el tipo y no por los bordes |
| Cortante a d del paño (criterio del área tributaria, ×1.15 con bordes mixtos) | Sí | Sí, y revisa además el límite de la sección |
| Espesor mínimo (tabla 6.7.3.1.2, +10 % sin viga de borde) | Con αfm y β de los claros libres | Solo αfm > 2; Ln = a2 − mín(b, 2h), que no es el claro libre (es del lado seguro) |
| Recubrimiento (4.13.2.2 b y 4.13.3.2) | Sí, con la exposición | Sí |
| Momentos o cortante de un análisis (ETABS) | El motor los acepta; la hoja no | Sí, «origen ETABS»: el mayor de coeficientes y ETABS |
| Flechas (13.4) | Hoja FLECHAS (franja central, Ie, diferida) | Con 18 nudos de ETABS por tablero |
| Resumen de varios tableros | Un tablero por libro | RESUMEN con 4 tableros |
| Comprobado contra un motor independiente | Sí (`tools/prueba-hojas-ntc`, 24 286 comprobaciones) | No |

**Se queda A** (es la más completa en lo que pide la norma y es la que revisa el motor de CadLink). B sale del panel (`Apartados.cs`) pero sigue en el catálogo (`CatalogoMemoria.FueraDelPanel`): las memorias que ya la traen la abren, la calculan y la imprimen como siempre. Lo que B tenía y A no: la carga concentrada de 3.4.5, los momentos de ETABS como «origen» y el resumen de varios tableros. El resumen de varios tableros ya lo da el diseño por lotes; la carga concentrada y los momentos de ETABS quedan pendientes (no se editó el Excel).

Errores o puntos débiles encontrados (no se tocaron los Excel):

- B, C42/C43: el claro libre es `a − mín(b, 2h)`; el claro libre es `a − b`. Da un h mín un poco mayor (del lado seguro).
- B: el tipo de tablero se escoge a mano y no se coteja con los bordes; el refuerzo de esquina depende del número de tipo (`C9 ≥ 4`).
- B: 3.4.3.1 (distribución entre tableros) y 3.4.2.1 c) solo como nota.
- B, TABLERO 1 PB: el recubrimiento libre 1.525 cm no cumple el mínimo 1.875 cm de A1 (lo marca la hoja, C41).
- Los dos: la tabla 3.4.2.1 impresa trae valores que parecen erratas (2 597, 446, la serie 448–402–220–313); se usan como están impresos (los mismos en los dos libros y en el motor).
- La losa nervada (libro del usuario): «profundidad ≤ 3.5 bw» interpretado como ACI; el punzonamiento en el borde de la zona maciza cuenta solo nervaduras (conservador); la revisión de integridad pide una varilla y no revisa que sea #4. El motor lo reproduce igual para dar lo mismo que el libro.

## 2. «Leer de ETABS» / «Leer de SAP2000»

En la vista de la hoja LOSA EN DOS DIRECCIONES (y de la hoja RESUMEN del libro de la nervada) va un apartado arriba, «TABLEROS DE ETABS / SAP2000», con los dos botones. Los corre CadLink con `Macros/CadLinkLosas.bas` (se agrega en memoria a esos dos .xlsx; el archivo no cambia) y `CreateObject("CadLink.Losas")` (`Macros/LosasVba.cs`). Todo en kgf-m mientras lee; al terminar, el programa vuelve a sus unidades. Cualquier falla de la API se atrapa (`On Error`) y se dice en el cuadro.

Llamadas de la API:

| Qué | ETABS | SAP2000 |
|---|---|---|
| Pisos | `Story.GetStories_2` (o `GetStories`) | — (el «piso» es la elevación: «Z = 3.00 m») |
| Nudos | `PointObj.GetNameList`, `GetCoordCartesian` | igual |
| Áreas | `AreaObj.GetNameList`, `GetPoints`, `GetProperty`, `GetLabelFromName` | `GetNameList`, `GetPoints`, `GetProperty` |
| Propiedad | `PropArea.GetSlab` (tipo: 0 losa, 3 nervada, 4 reticular…), `GetSlabRibbed`, `GetSlabWaffle`; `GetWall` para saber que es muro | `PropArea.GetShell_1` |
| f'c | `PropMaterial.GetOConcrete_1` (o `GetOConcrete`) | igual |
| Trabes (apoyos) | `FrameObj.GetNameList`, `GetPoints` (las horizontales) | igual |
| Patrones | `LoadPatterns.GetNameList`, `GetLoadType`, `GetSelfWTMultiplier` | igual |
| Cargas uniformes | `AreaObj.GetLoadUniform` (dirección 10/11 gravedad; 6, 3 y 9 con el signo cambiado) | igual |
| Shell Uniform Load Sets | `AreaObj.GetLoadUniformLoadSet`; la tabla «Shell Uniform Load Sets» (Name, LoadPattern, LoadValue) con `DatabaseTables.GetTableForDisplayArray`; si `GetLoadUniformLoadSet` no existe, la tabla «Area Load Assignments - Uniform Load Sets» | — |

Losas: las áreas horizontales (vértices a 2 cm de la misma altura) cuya propiedad no es de muro. Los muros dan su cara de arriba como línea de apoyo. Lo leído se guarda en la copia de trabajo, en una parte de CadLink (`customXml`, `urn:cadlink:losas-modelo:1`, `Calculo/LosasDelModelo.cs`), nunca en una celda ni en la plantilla. Una copia con losas leídas ya no cuenta como «datos de ejemplo» (`DatosDeEjemplo`).

## 3. Las cargas y el análisis de cargas

Cada patrón cuenta como CM, CV máx, CV media, CV instantánea, peso propio (no se suma) o nada. Lo que propone CadLink (`LosasEnLaVista.CategoriaPorOmision`): muerta y sobremuerta → CM; viva, viva reducible y viva de azotea → CV máx (CV media si el nombre dice MED, CV instantánea si dice INST, ACC o CVA); «PP», «PESO PROPIO», «SW» → peso propio; sismo, viento y lo demás → nada. El usuario lo cambia en «2. Cargas».

El peso propio no se cuenta dos veces: CadLink lo calcula con h·γ (en la nervada, teq·γ + casetón). El multiplicador de peso propio de ETABS no es una carga uniforme, así que las cargas uniformes de «Dead» son muerta adicional; lo que se llama peso propio se quita y se avisa.

**Contrato con el libro de análisis de cargas** (se hace aparte): un libro de la carpeta de la memoria que tenga los nombres definidos

```
CM_<SISTEMA>      carga muerta sin el peso propio de la losa (kg/m²)
CVMAX_<SISTEMA>   carga viva máxima Wm
CVMED_<SISTEMA>   carga viva media W        (o CVM_<SISTEMA>)
CVINST_<SISTEMA>  carga viva instantánea Wa (o CVA_<SISTEMA>)
PP_<SISTEMA>      peso propio (solo informativo)
```

aparece en la vista con sus valores (los guardados en el libro: `Calculo/SistemasDeCargas.cs`). Para cada Shell Uniform Load Set se escoge «por sus patrones» o «sistema X»; si el conjunto se llama como el sistema (ENTREPISO ↔ CM_ENTREPISO), se propone solo. La carpeta de plantillas no cuenta. La memoria usa los libros de la memoria.

Ronda 28: los Shell Uniform Load Sets con esos nombres se pueden crear desde el análisis de cargas: el botón «SINCRONIZAR CON ETABS» de la hoja RESUMEN del libro de cargas de las NTC 2023 (`Macros/CadLinkCargas.bas`) escribe uno por sistema (ENTREPISO, AZOTEA…) con PERMANENTE = `CM_`, VIVAMAX = `CVMAX_` y VIVAINST = `CVINST_`. Ver `docs/memorias-de-calculo.md`, ronda 28.

El libro que los da es «2. ANALISIS DE CARGAS - NTC 2023.xlsx» (ronda 27, `docs/memorias-de-calculo.md`, «el análisis de cargas hecho desde cero»): sus siete sistemas (ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO, VIGUETA, LOSACERO) con CM_ sin el peso propio (y CMT_ con él, que no se usa aquí).

## 4. El diseño por lotes

- Geometría (`CadLink.Diseno/Concreto/Losas/TablerosDelModelo.cs`): el rectángulo de cada área (si no es un rectángulo con lados en X y Y se usa el que la contiene y se avisa, 3.4.2.1 a); un área que cubre varios tableros se parte por las trabes y muros que la cruzan de lado a lado (se puede apagar); un borde es continuo si otros tableros del mismo piso comparten al menos la mitad de su largo.
- Losa maciza: `DisenoDeTableros.Disenar` usa `DisenoDeLosaPerimetral` (el motor que revisa el libro A) en dos pasadas: los negativos de cada tablero y luego la distribución con el vecino de cada borde continuo (3.4.2.1 c y 3.4.3.1) y el armado de menos acero. Las varillas, f'c, fy, recubrimiento, ancho de apoyos, caso I/II, αfm, γ, grupo (1.3/1.5 o 1.5/1.7) y el espesor se cambian para todos o para un tablero; cada borde y las cargas, por tablero.
- Losa nervada: `DisenoDeLosaNervada` (`LosaNervada.cs`) reproduce el libro «LOSA NERVADA 2D SIN CAPITEL» celda por celda (42 valores comparados con los que guardó Excel) y `Proponer` escoge las varillas por nervadura (de una a seis; si no alcanza, sube la varilla del lecho) y las de la zona maciza. El tipo (interior, de borde, de esquina) sale de los bordes; dos opuestos, tres o cuatro discontinuos no son del método directo: no cumple y se dice.
- Los tableros iguales (claros, espesor, bordes, cargas, parámetros y armado) se juntan en un tipo.
- **Las flechas no se tocan.** La hoja FLECHAS sigue igual. En el lote la flecha no entra en el estado: con h menor que el de la tabla 6.7.3.1.2 (o 6.7.3.1.1 en la nervada) el tablero dice «revisar flecha».

## 5. La vista

«1. Qué tableros» (todos, los de un piso o los marcados, en la tabla o en la planta; juntar iguales; partir por trabes), «2. Cargas» (patrones, conjuntos, sistemas y el papel de cada propiedad: maciza, nervada o no), «3. Parámetros», la planta de cada piso y la tabla (un renglón por tablero; «+» abre sus revisiones y lo que se le cambia). Todo lo cambiado va en un dato de CadLink (`losas.ajustes`, renglón 0, columna 16, un JSON: `Calculo/AjustesDeLosas.cs`); CadLink vuelve a diseñar y rehace la página.

## 6. La memoria

Después de la hoja (capítulo 3), si la copia trae losas leídas (`Salida/LosasEnLaMemoria.cs`, `Salida/DibujoDeLosas.cs`). Desde la ronda 28 (ver el apartado 9) van la planta de cada piso con todos los tableros, el tablero más crítico de cada piso con su análisis y el resumen de todos los tableros. Antes iban un dibujo por tipo (hasta 12) y la tabla de resultados como imagen.

## 7. Pruebas

- `tools/prueba-diseno`: secciones 76 a 79 (geometría, el lote contra la hoja LOSA EN DOS DIRECCIONES, la nervada celda por celda, la propuesta de varillas).
- `tools/prueba-macros-etabs`: `Losas.cs`, con la sección «desplazamientos» (grupo «conexion modos desplazamientos modo cargas») o sola con `solo losas`. ETABS y SAP2000 de prueba con losas, nervadas, muros, trabes, patrones, cargas y Shell Uniform Load Sets.
- `tools/prueba-memorias`: sección [42] (`Losas27.cs`; `dotnet run -- losas27`, y `losas27-demo CARPETA` para mirar la vista, la memoria y las figuras) y, desde la ronda 28, la sección [44] (`Losas28.cs`; `dotnet run -- losas28` y `losas28-demo CARPETA`).

## 8. Qué verificar en Windows con ETABS y SAP2000

- Que `AreaObj.GetLoadUniformLoadSet` exista en tu versión de ETABS (si no, CadLink usa la tabla de asignaciones: confirmar su nombre y sus campos).
- El nombre y los campos de la tabla «Shell Uniform Load Sets» (Name, LoadPattern, LoadValue) en la versión instalada, y que sus valores salgan en kgf/m² con el modelo en kgf-m.
- `PropArea.GetSlabRibbed` y `GetSlabWaffle` con una losa nervada y una reticular reales (qué ancho de nervadura es arriba y cuál abajo).
- La etiqueta y el piso de las áreas (`GetLabelFromName`) y la división de áreas grandes por trabes en un modelo real.
- En SAP2000, que `GetShell_1` dé el espesor de la propiedad y que las cargas de gravedad lleguen con la dirección 10.
- Los botones en la vista con el modo ETABS 21 y ETABS 22+, y que la vista se rehaga al cambiar un ajuste.

## 9. Ronda 28: la memoria más corta, sin escaleras y con los momentos del modelo

Pedidos del usuario:

- «en la memoria de cálculo haz que todos los tableros queden de 2 por hoja»;
- «en el índice, las figuras de los tableros no las pongas»;
- «NO DISEÑES LOS QUE EN PROPERTY NOTES DIGA LA PALABRA ESCALERA»;
- «agrega solo los más críticos de cada entrepiso, 1 por piso, pero que sigan apareciendo la imagen donde se ven todas las losas»;
- «los momentos calcúlalos con las fórmulas y aparte sácalos de ETABS y SAP con las combinaciones 1.3 CM + 1.5 CVMAX para grupo B y 1.5 CM + 1.7 CVMAX para grupo A […] y te quedes con el mayor para el diseño».

### 9.1 La memoria (`Salida/LosasEnLaMemoria.cs`)

Cada sistema va en la sección de su libro: la losa maciza en la de LOSA EN DOS DIRECCIONES y la nervada en la de la losa nervada. La losacero no se diseña aquí; las notas del resumen lo dicen («no aplica»). Después de la hoja, en este orden:

1. **La planta de cada piso con todos los tableros.** Van numerados y pintados por su estado (Cumple, Revisar flecha, No cumple, con su D/C). El más crítico lleva un marco azul y las escaleras y la losacero van en gris rayado con su rótulo; los dos tienen su renglón en la leyenda. Es una figura numerada y va en el índice. La primera planta empieza hoja, así que las plantas van de dos en dos.
2. **El tablero más crítico de cada piso** (`LosasApp.Criticos`): el de mayor D/C; si empatan, el de mayor claro; si también, el primero de la planta. Va el dibujo del tablero (maciza) o el corte de la nervadura (nervada) con un texto corto debajo: lo que gobierna, el cortante y, si los hay, los lugares donde rigen los momentos del modelo.
   - Su pie va **sin número y sin campo SEQ**, así que no entra al índice de figuras ni gasta número (`FiguraDeCadLink.EnElIndice = false`).
   - El primero empieza hoja (`FiguraDeCadLink.HojaNueva`: `pageBreakBefore` en el Word). Con dos pisos, los dos tableros quedan en una hoja.
3. **El análisis de cada tablero crítico**, como tabla de Word sin número (`FiguraDeCadLink.Tabla`):
   - sus datos (claros, h, f'c, cargas, wu y bordes discontinuos);
   - la comparación de momentos: tabla 3.4.2.1, ETABS o SAP2000, diseño y cuál rige;
   - el armado;
   - sus revisiones: de cada una (flexión, acero mínimo, separación…), la de mayor D/C de todos sus lugares, para que la tabla no se alargue.
4. **El resumen de todos los tableros**, un renglón por tablero, como tabla de Word (no como imagen). Va numerado y en el índice («Resultados del diseño…»). El más crítico de cada piso va en negritas. Debajo van sus notas: el método, las cargas, los momentos del modelo y las losas que no se diseñaron.

Se quitó el tope de 12 tipos dibujados y su aviso («De los 33 tipos…»).

**Dos por hoja.** `DosPorHoja.AltoMaximoPt` cuenta ahora también las notas de debajo del pie (letra de 8 pt, `AltoDeNotas`). En el Word, la figura, su pie y sus notas van juntos: `keepNext` en la imagen, en el pie y en cada nota menos la última. En la vista previa, el pie de una tabla (`p.pie-tabla junto`) se va con su tabla a la hoja siguiente. Si la tabla está sola en la hoja, se parte ahí.

### 9.2 Las escaleras y la losacero (`Calculo/LosasEnLaVista.cs`)

Una losa **no se diseña** si su propiedad dice ESCALERA o ESCALERAS en el nombre o en sus notas («Property Notes»). No importan las mayúsculas ni los acentos (`EsEscalera`). Las notas se leen con `PropArea.GetSlab` (ETABS) y `GetShell_1` (SAP2000).

- No va en los resultados.
- Para la continuidad no cuenta como vecino: el borde de un tablero junto a una escalera es **discontinuo**.
- La vista dice cuántas se excluyeron, de qué propiedad y por qué; en la tabla de propiedades sale «ESCALERA: no se diseña».
- Si el usuario escoge a mano el papel de esa propiedad en «2. Cargas», manda lo suyo.

**Losacero.** La macro lee con `PropArea.GetDeck` las propiedades que no son losa ni muro. Antes, una losacero sin leer se diseñaba como losa maciza. Ahora queda como «losacero», no se diseña y se dice que no aplica.

### 9.3 Los momentos del modelo (`Macros/CadLinkLosas.bas`, `Macros/LosasVba.cs`)

Al pulsar «Leer de ETABS / SAP2000», después de las cargas:

1. **La combinación `CADLINK_LOSAS`** se rehace cada vez (`RespCombo.Delete`, `Add` lineal y `SetCaseList` con el caso del mismo nombre que el patrón):
   - grupo B: 1.3 × (los patrones que en la vista son CM o peso propio) + 1.5 × (los de CV máx);
   - grupo A: 1.5 y 1.7;
   - el grupo es el parámetro «Grupo» de la vista (`g.grupo`).

   El peso propio entra con la CM porque en el modelo es carga muerta. Si el usuario cambia qué es CM o CV, o el grupo, hay que volver a leer.
2. **El análisis** (`GetModelIsLocked`):
   - con el modelo bloqueado (ya analizado) se usan sus resultados;
   - sin analizar, **no se corre nada**: se dice y los momentos van solo por coeficientes;
   - con «Correr el análisis en ETABS / SAP2000 al leer» prendido (`correr`, por omisión no: correrlo bloquea el modelo) se corre `Analyze.RunAnalysis`.
3. **Los resultados:**
   - solo `CADLINK_LOSAS` se escoge para la salida (`Results.Setup`);
   - de cada losa que se diseña (ni escaleras ni losacero) se lee `Results.AreaForceShell` (M11, M22 y M12 en cada nudo de su malla) y `AreaObj.GetLocalAxes` (el ángulo θ del eje local 1);
   - la posición de cada nudo sale de `PointElm.GetCoordCartesian`.
4. **El giro a los ejes globales.** CadLink (`LosasVba.MomentosGlobales`) calcula Mxx = M11 cos²θ − 2 M12 senθ cosθ + M22 sen²θ, Myy = M11 sen²θ + 2 M12 senθ cosθ + M22 cos²θ y Mxy. Se guardan en kgf·m/m: la fuerza·longitud/longitud de la API ya es por metro de ancho. Van en `LosasDelModelo.Momentos`, con `Combinacion` y `EstadoDeMomentos` (leidos, sin-analisis, sin-patrones, apagado o la falla).

En cada tablero de losa maciza (`LosasEnLaVista.MomentosDelModelo`) se toman los puntos de sus áreas dentro de su rectángulo:

- **positivos:** el mayor de cada dirección en la franja central (la mitad de en medio en las dos direcciones), con el momento que arma en esa dirección (corto y largo según la orientación del tablero);
- **negativos:** el mayor de cada borde, a lo más a 1/10 del claro y en la mitad de en medio del borde, con el momento perpendicular al borde;
- **convención de signo:** positivo = tensión abajo, la de ETABS y SAP2000 para la gravedad.

`DisenoDeLosaPerimetral.Disenar` y `Revisar` reciben esos momentos (`minimos`). En cada lugar se diseña con el mayor de la tabla 3.4.2.1, ya distribuida entre vecinos, y el del modelo (`EnvolventeConElModelo`). Las revisiones de la tabla (3.4.2.1 c y d) siguen igual. `TableroDisenado.MomentosDeLaTabla` guarda los de la tabla para la comparación (`TableroDeLaVista.Comparacion`, kg·m/m: tabla | modelo | diseño).

Sin momentos del modelo, el tablero se queda con la tabla y la vista lo dice. Eso pasa si no se leyeron, si el modelo no estaba analizado, si ningún punto cae en el tablero o si la casilla «Comparar con los momentos del modelo» (`modelo`) está apagada.

La comparación va en la vista, al abrir el renglón, y en la memoria, en el análisis de cada tablero crítico. **En la losa nervada no se comparan**, porque sus momentos son los del método directo (franjas de columna y centrales). Queda pendiente.

### 9.4 Pruebas

- `tools/prueba-memorias` [44] (`Losas28.cs`):
  - las escaleras por notas y por nombre, la losacero, los bordes junto a ellas y la excepción del usuario;
  - la comparación y el mayor (más acero donde rige el modelo), y la comparación apagada o sin análisis;
  - la memoria: el orden, uno por piso, fuera del índice (Word y vista previa), las tablas de Word, dos por hoja con su texto, la planta con el crítico y las escaleras, y sin el aviso de los 12 tipos.
- [42] se ajustó a lo nuevo.
- `tools/prueba-macros-etabs` (sección `losas`, «ronda 28»), con el ETABS y el SAP2000 de prueba extendidos (`RespCombo.Add`, `Delete` y `SetCaseList`, `Results.AreaForceShell`, `Analyze.RunAnalysis`, `AreaObj.GetLocalAxes`, `PointElm.GetCoordCartesian` y `PropArea.GetDeck`):
  - las notas y GetDeck;
  - sin análisis no toca el modelo;
  - los factores de los grupos B y A y el mapeo de la vista;
  - el giro de 90° (ETABS) y de 30° (SAP2000) de vuelta a los globales;
  - «correr» corre el análisis una vez;
  - la comparación apagada;
  - las unidades de vuelta.

### 9.5 Qué verificar en Windows

- El signo de M11 y M22 de `AreaForceShell` en una losa real: positivo con tensión abajo al centro del claro.
- Que M11 arme en la dirección del eje local 1 de un piso horizontal, con el ángulo de `GetLocalAxes`.
- Que `RespCombo.Add` y `SetCaseList` funcionen con el modelo bloqueado. En ETABS una combinación se define sin desbloquear; si no, CadLink lo dice.
- Que cada patrón tenga un caso de carga del mismo nombre: lo crea ETABS por omisión.
- `PropArea.GetDeck` y las notas («Notes») de `GetSlab` y `GetShell_1` en la versión instalada.
- Un modelo sin malla automática: `AreaForceShell` solo da las esquinas del área y entonces no hay positivos del modelo. Se queda la tabla y se dice que no pasan de ella.
