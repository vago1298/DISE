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

Después de la hoja (capítulo 3), si la copia trae losas leídas (`Salida/LosasEnLaMemoria.cs`, `Salida/DibujoDeLosas.cs`): la planta de cada piso con los tableros numerados y pintados por su estado; de cada tipo (hasta 12) el tablero con a1, a2, bordes continuos achurados, franjas, momentos y armado (maciza) o el corte de la nervadura (nervada); y la tabla de resultados (20 renglones por tabla). La planta y los tableros van del tamaño en que caben dos por hoja con su pie (`DosPorHoja`).

## 7. Pruebas

- `tools/prueba-diseno`: secciones 76 a 79 (geometría, el lote contra la hoja LOSA EN DOS DIRECCIONES, la nervada celda por celda, la propuesta de varillas).
- `tools/prueba-macros-etabs`: `Losas.cs`, con la sección «desplazamientos» (grupo «conexion modos desplazamientos modo cargas») o sola con `solo losas`. ETABS y SAP2000 de prueba con losas, nervadas, muros, trabes, patrones, cargas y Shell Uniform Load Sets.
- `tools/prueba-memorias`: sección [42] (`Losas27.cs`; `dotnet run -- losas27`, y `losas27-demo CARPETA` para mirar la vista, la memoria y las figuras).

## 8. Qué verificar en Windows con ETABS y SAP2000

- Que `AreaObj.GetLoadUniformLoadSet` exista en tu versión de ETABS (si no, CadLink usa la tabla de asignaciones: confirmar su nombre y sus campos).
- El nombre y los campos de la tabla «Shell Uniform Load Sets» (Name, LoadPattern, LoadValue) en la versión instalada, y que sus valores salgan en kgf/m² con el modelo en kgf-m.
- `PropArea.GetSlabRibbed` y `GetSlabWaffle` con una losa nervada y una reticular reales (qué ancho de nervadura es arriba y cuál abajo).
- La etiqueta y el piso de las áreas (`GetLabelFromName`) y la división de áreas grandes por trabes en un modelo real.
- En SAP2000, que `GetShell_1` dé el espesor de la propiedad y que las cargas de gravedad lleguen con la dirección 10.
- Los botones en la vista con el modo ETABS 21 y ETABS 22+, y que la vista se rehaga al cambiar un ajuste.
