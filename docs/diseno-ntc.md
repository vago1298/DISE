# Diseño estructural con las NTC 2023 (CadLink.Diseno)

CadLink ya leía ETABS, dibujaba en AutoCAD, modelaba en Revit y hacía memorias con los libros de
Excel, pero el armado de las trabes, columnas y zapatas lo capturaba el usuario. Este motor lo
**calcula** con las normas mexicanas, a partir de las fuerzas de ETABS, y lo entrega en los mismos
renglones de las tablas de CadLink, de donde ya salen los planos, el modelo de Revit y la memoria.

Los algoritmos se adaptaron de STRUCTURAL DESIGN, de Luis Maldonado de la Torre (licencia MIT), que
diseña con las normas peruanas E.030, E.060 y E.070. Las cuentas son las de las NTC 2023. Créditos y
licencia: [`AGRADECIMIENTOS.md`](../AGRADECIMIENTOS.md).

## Las normas

Los textos están en el repositorio de las memorias de cálculo (`MEMORIAS-DE-CALCULO`):
`NTC CONCRETO 2023.pdf`, `NTC MAMPOSTERIA 2023.pdf`, `NTC SISMO 2023.pdf` y `NTC CIMENTACIONES.pdf`.
Cada fórmula del código cita su inciso con este formato: `NTC-Concreto 2023, 8.3.3.1`. Se usa la
versión en kg y cm que la norma da entre paréntesis.

| Norma peruana del original | Se sustituyó por |
|---|---|
| E.060 Concreto armado | NTC-Concreto 2023 (capítulos 3, 5, 6, 7, 8, 9, 13 y 14) |
| E.070 Albañilería | NTC-Mampostería 2023 (capítulos 2, 3, 4, 6, 9 y 12) |
| E.030 Diseño sismorresistente | NTC-Sismo 2023 (tablas 4.3.1 y 4.3.3, 1.7 y 3.3) |
| Criterios de suelo del original (qadm, 1.3·qadm con sismo, 80 % de contacto) | NTC-Cimentaciones 2023 (capítulo 3, estados límite) |

La NTC-Criterios y Acciones no está en el repositorio: el motor no aplica factores de carga, recibe
las combinaciones ya factorizadas del modelo de ETABS.

Las diferencias de fondo con el original, además de los números:

- **FR variable.** La NTC 2023 usa FR de 0.65 a 0.90 según la deformación del acero (tabla 3.8.2.2),
  como el ACI 318-19. Cortante 0.75, punzonamiento con sismo 0.65 y 0.60 en elementos de ductilidad
  alta que fallarían por cortante (3.8.2.8.1).
- **Ductilidad en lugar de sistema.** El detallado lo decide el grado de ductilidad (capítulos 6, 7 y
  8), y el sistema con su ductilidad da Q (NTC-Sismo tabla 4.3.1).
- **Desplazamientos por Q·R'** (NTC-Sismo 1.7), no por 0.75R de la E.030.
- **Diseño por capacidad completo**: columna fuerte–viga débil (8.4.3), cortante en nudos (8.5),
  Vc = 0 en zonas de articulación (8.3.5, 8.4.6) y amplificación del cortante de muros con Ωv·ωv ≤ 2
  (8.7.4.3), que el original no tenía o tenía con otro tope.
- **No se portaron los errores** que encontró la revisión técnica del original: la regla 4/3 en vigas sísmicas, los mínimos
  sísmicos contra la demanda, la esbeltez apagada, la carga viva sin alternar, el cortante de la base
  descartado y la lectura de ETABS con el estado de los casos mal indexado, las grillas sin su giro y
  las envolventes que mezclaban casos sin factorar.

## Qué hay

Todo en `client/src/CadLink.Diseno` (net8.0, sin paquetes ni Windows), en kg y cm.

| Carpeta | Qué hace | Normas |
|---|---|---|
| `Comun/` | Materiales (Ec de la tabla 2.2.1, β1, f''c), catálogo de varillas #2 a #12, FR, grados de ductilidad, `Revision` (el renglón de la memoria), créditos | Concreto 2, 3.6, 3.8 |
| `Sismo/` | Q, γSV y γOI por sistema, R = k1R0 + k2, desplazamiento Q·R' | Sismo 1.7, 3.3, tablas 4.3.1 y 4.3.3 |
| `Concreto/Base/` | Flexión por compatibilidad (rectangular y T, varias capas), cortante en una dirección (con y sin refuerzo, λs), desarrollo, ganchos, traslapes, dobleces, separaciones | Concreto 5.2, 5.5, 14 |
| `Concreto/Vigas/` | Requisitos por ductilidad, cortante por capacidad y estribos «So-S-So», torsión, deflexiones, agrietamiento y el **detallador de vigas continuas** (corridos, bastones con su longitud real, estribos) | Concreto 5.8, 6.3, 7.3, 8.3, 13.4–13.6 |
| `Concreto/Columnas/` | Análisis de secciones de cualquier forma, superficie de interacción biaxial con FR por punto, esbeltez con y sin desplazamiento lateral, confinamiento, cortante por capacidad, columna fuerte–viga débil, nudos, diseño automático | Concreto 3.3.5, 5.3, 5.4, 6.4, 7.4, 8.4, 8.5 |
| `Concreto/Muros/` | Muros rectangulares, T, L y C por paños, flexocompresión, cortante amplificado, fricción, elementos de borde, vigas de acoplamiento, diseño automático para «Armar muros» de Revit | Concreto 5.7, 6.5, 7.5, 8.7 |
| `Concreto/Losas/`, `Concreto/Escaleras/` | Losa en una dirección, perimetral con la tabla 3.4.2.1, franjas con alternancia de la carga viva, escalera de un tramo | Concreto 3.3, 3.4, 6.6, 6.7, 13.4, 13.8 |
| `Cimentacion/` | Zapata aislada (centrada, de lindero, columna girada o circular), corrida, combinada, trabes de liga y contratrabes; capacidad de carga con parámetros del suelo o del informe geotécnico | Concreto 5.6, 5.9, 6.10.3, 9; Cimentaciones 3 |
| `Mamposteria/` | Piezas y materiales, muro confinado (FE, PR, MR, VmR con refuerzo horizontal), castillos y dalas, entrepiso, método simplificado con FAE, cimiento de piedra | Mampostería 2, 3, 4, 6, 9, 12 |
| `Integracion/` | Modelo neutro de fuerzas, combinaciones elegidas, ensamble de vigas continuas, columnas y zapatas desde el análisis, y los renglones de las tablas de CadLink agrupados por tipo | — |
| `Graficos/` | El diagrama de interacción 3D de columnas y muros de concreto armado: la malla de la superficie, las demandas con su D/C, la vista 3D con su cámara y su orden de pintado, el contorno Mx–My a la Pu de cada demanda y la escena en SVG (ver abajo) | Concreto 3.8.2, 5.3, 5.4 |

La lectura de ETABS está en `client/src/CadLink.Etabs/FuerzasEtabs.cs`: casos y combinaciones con su
estado, fuerzas de las barras en lote (`Results.FrameForce` del grupo «All»), piers, reacciones y
la cuadrícula con su origen y giro, en kgf-cm, dejando las unidades y la selección de salida del
usuario como estaban.

## Cómo entra en CadLink

```
ETABS ──FuerzasEtabs.Leer──► ModeloDeFuerzas ──CombinacionesDelModelo──► combinaciones de diseño y servicio
                                                        │
                                   DisenoDesdeElAnalisis.Disenar
                     (ensamble de vigas, columnas, zapatas y muros + el motor NTC)
                                                        │
                              ResultadoDeIntegracion: renglones por tipo de sección
                   (SeccionConcretoRow, BastonSeccion, ZapataAisladaRow) y sus revisiones
                                                        │
                 tablas de CadLink ──► AutoCAD (alzados, cuadros) · Revit (armado) · IFC · memoria
```

1. **Lo que ya funciona y está probado:** la lectura de ETABS, el ensamble, el diseño y la conversión a
   los renglones de las tablas, con los mismos campos y textos que usa la aplicación.
2. **Lo que falta en la aplicación** es la pantalla «Diseñar con NTC (desde ETABS)», junto a «Leer
   plantas de ETABS», y pasar los renglones a las tablas. El diseño paso por paso está en
   [`diseno-ntc-integracion-app.md`](diseno-ntc-integracion-app.md). No se escribió todavía porque la
   aplicación es WPF y aquí no se puede compilar ni probar.
3. **Decisiones pendientes antes de esa pantalla:**
   - **Bastones.** El detallador propone bastones distintos en cada extremo y, en ductilidad media y
     alta, bastones inferiores en los apoyos. El alzado de CadLink dibuja un solo bastón superior en
     los dos extremos y uno inferior al centro (`CadLink.Cad/Bastones.cs`, `Normalizar`); los demás
     se pierden al dibujar. Cada renglón lo marca (`BastonesCabenEnCadLink`), pero hay que decidir si
     el alzado acepta un bastón por extremo o si se juntan en uno del lado seguro.
   - **Estribos y grapas:** la tabla no guarda estribos de más de dos ramas, las grapas de columna
     salen como conteos y la aplicación las guarda como pares `RefVarilla`, y el alzado no dibuja una
     zona confinada de más de L/4.
   - **Zapatas:** la tabla guarda un solo ancho de columna, fija el recubrimiento en 5 cm (el diseño
     usa 7.5 cm) y no lleva el dado.
   - **Memoria:** cada resultado trae su lista de `Revision` (concepto, inciso, valor, límite,
     cumple); falta que `CadLink.Memorias` la escriba en Word.
4. **Más adelante:** el método de elementos finitos del original para losas de cimentación y losas
   sobre columnas (no depende de la norma), y la exportación a SAFE.

En la aplicación ya están los créditos: **Ayuda → Agradecimientos** (con la licencia completa) y una
línea en **Ayuda → Acerca de**.

## Pruebas

```
cd tools/prueba-diseno && dotnet run                   # 1 390 comprobaciones, todas a mano
cd tools/prueba-fuerzas-etabs && dotnet run            # la lectura de ETABS contra el ETABS de prueba
cd tools/prueba-app-compila && dotnet build            # la ventana del diagrama 3D contra los recortes de WPF
cd tools/prueba-memorias && dotnet run                 # los libros de Excel, con su sección 8 de las NTC 2023
```

`tools/prueba-diseno` corre en cualquier máquina. Cada valor esperado está calculado a mano en el
comentario, con su inciso, e incluye casos que no cumplen. Cada módulo tiene sus secciones:

| Módulo | Comprobaciones |
|---|---|
| Común (materiales, flexión, cortante, desarrollo, sismo) | 77 |
| Vigas | 199 |
| Columnas | 194 |
| Muros | 209 |
| Mampostería | 182 |
| Cimentación | 120 |
| Losas y escaleras | 84 |
| Integración | 172 |
| Diagrama de interacción 3D | 153 |

## Lo que se encontró al leer las normas

Textos que se tuvieron que interpretar. Cada uno está comentado en el código, junto a la fórmula:

- **NTC-Concreto 14.4.1.4** dice «√f'c no excederá 8.3 MPa (83 kg/cm²)»: como raíz, 8.3 √MPa son
  26.5 √(kg/cm²), es decir, f'c ≤ 700 kg/cm², que es lo que dice su comentario. Se usa 700.
- **14.4.2.5.b (Ktr):** las constantes en SI y en kg-cm no son coherentes; se usa Ktr = 0, que 14.4.2.5.1
  permite siempre.
- **Varilla #12:** la tabla 14.4.2.4 va por «no. 7 a no. 11» y «no. 14 y no. 18»; al #12 mexicano se le
  aplica el primer renglón y se avisa.
- **Columnas:** la NTC 2023 ya no trae 0.8P0; el tope de compresión sale de la excentricidad mínima
  (5.3.2.1). 3.3.5.2.4.3 cita 5.2.3 por 5.3.2. En la tabla 8.5.5.3 los coeficientes en kg-cm no son la
  conversión de los de SI; se usan los de kg-cm.
- **Vigas:** 7.3.3.1 y 7.3.4.1.2 piden fracciones distintas del momento positivo; se aplica la más
  estricta. 13.4.4.2 cita una «tabla 13.3.4.1» que es la 13.4.4.1.
- **Muros:** 6.5.5.3.3 dice αc = 0.53 para Hm/Lm ≤ 2.0 (debe ser ≥ 2.0, como en 8.7.5.1); la ec.
  8.7.7.2.b no se pudo leer y se tomó la del ACI 318-19 (18.10.6.2b), de la que viene; 8.7.7.2.a pide
  «Q y RT» sin definir RT, y se usa Q·R' de la NTC-Sismo.
- **Mampostería:** el puntal de 6.2.2.1 no tiene fórmula (se usa el puntal diagonal de cada tablero);
  con f'm·fan ≤ 20 la cuantía máxima de 6.5.3.3.2 queda igual a la mínima y se avisa.
- **Losas:** algunos coeficientes de la tabla 3.4.2.1 se ven fuera de serie (2 597, 446, 639): se usan
  como vienen impresos y conviene cotejarlos con la Gaceta. La NTC 2023 ya no trae la expresión del
  cortante de losas perimetrales: se usa el área tributaria a 45°, como criterio propio, y se dice.
- **Es** se lee «2×10 MPa» porque el exponente se pierde; es 2×10⁵ MPa (2×10⁶ kg/cm²).
- **c/d de la sección controlada por tensión:** con εt ≥ εty + 0.003 y εty = fy/Es sale 0.370 con
  fy = 4 200, pero 3.8.2.4 acepta εty = 0.002 en barras Grado 42, y con eso sale 0.375. Los libros de
  TRABES y LOSA MACIZA usan 0.375 y está bien (antes se dijo aquí que era un error); con otro fy lo
  calculan con fy/Es.

**H/6 de los castillos (6.2.3.2), la pregunta pendiente:** «La separación del refuerzo transversal, s,
no será mayor que hc/2 dentro de una longitud H0 en cada extremo de los castillos. La longitud H0 se
tomará como la mayor de H/6 y 400 mm.» H es la altura libre del muro: con 2.5 m, H0 = 42 cm en cada
extremo. La NTC 2023 ya no incluye 2hc. No aplica a estructuras Tipo II (tabla 12.1.3).

## Los libros de Excel, con las NTC 2023

Los libros de `client/src/CadLink.App/Plantillas/Hojas` que calculaban algo con otra edición o sin base en la
norma se corrigieron para que todo salga de las NTC 2023. Los originales de MEMORIAS-DE-CALCULO no se
tocaron. En cada libro:

- se cambiaron fórmulas y rótulos en su lugar, sin mover celdas, renglones ni columnas, porque las macros,
  la memoria y la app de la hoja leen por posición;
- las macros quedaron byte por byte iguales (`xl/vbaProject.bin`), y también los botones y los dibujos (salvo
  dos que el usuario pidió cambiar en la ronda 7, abajo);
- los resultados guardados se pusieron al día con el motor de CadLink (`tools/recalcular-libro`) y el libro
  pide a Excel recalcular al abrirse;
- un script reproducible hace la corrección y comprueba que la fórmula vieja sea la que espera:
  `tools/ntc2023_trabes.py`, `ntc2023_losas.py`, `ntc2023_escalera.py`, `ntc2023_zapata_corrida.py`,
  `ntc2023_castillos.py`, `ntc2023_muros_mampo.py`, para el #2 solo en estribos, `ntc2023_varilla_estribos.py`
  (Rev. Muros.Mampo y Cadenas y Castillos), y para la junta y la fluencia de las varillas en las juntas de Rev.
  Muros.Mampo, `ntc2023_muros_juntas.py`. Las dos macros que cambiaron con el permiso del usuario (ronda 7):
  `muros_grupo_a.py` (la «CARGA MAX» del grupo A de Rev. Muros.Mampo, M2, M4 y M8) y `castillos_quitar_blancos.py`
  («Quitar renglones en blanco» de Cadenas y Castillos, desde `tools/vba/Castillos.bas`).

`tools/prueba-memorias`, sección 8, fija cada corrección con el ejemplo del libro.

| Libro | Qué cambió |
|---|---|
| TRABES DE CONCRETO - NTC 2023 | As mín = máx(0.8√f'c, 14)/fy·b·d (6.3.5.1.2; era el 0.7√f'c de 2017): 3.00 → 3.80 cm² en el ejemplo. Agrietamiento con ff = 1.4√f'c (13.2.1, 2.2.7.3). Deflexiones con el claro libre (6.3.2.1). Ganchos sin el 1.6 que la tabla 14.4.3.2 no tiene. VcR con las dos ecuaciones de 5.5.3.1.1. Separación libre de 1.5 veces el agregado (14.2.1), piel con h > 90 cm (6.3.7.2.3), corridas inferiores de al menos ¼ del acero colocado (6.3.7.3.10.2), Es = 2×10⁶, c/d con εty y ψg para otros aceros |
| LOSA MACIZA | d − db en el lecho largo (9.05 cm). Cortante a d del paño por área tributaria (la NTC 2023 no trae expresión; la de 2004 daba la mitad). Claros libres. Refuerzo de las esquinas exteriores (6.7.7.3, celdas nuevas) |
| LOSA DE CIMENTACION | El mismo cortante. Presión y tercio medio también con la carga vertical por 0.9 (NTC-Cimentaciones 3.3.2 b). Separación libre mínima. Revisión nueva de sección controlada por tensión, que el armado del ejemplo **no cumple** |
| LOSA DE ESCALERA | Escalones con γ·P/2 según su material (0.216 t/m² de concreto; eran 150 kg/m² fijos). Flecha con la losa a lo largo de su eje (13.4.3.1). Recubrimiento, β1, cuantía del lecho en tensión, Clase 1B y Ld de la tabla 14.4.2.4. Los coeficientes de momento quedan rotulados como criterio del proyectista, sin el ×0.99: con eso los bastones #4 @ 12 del ejemplo **no cumplen** |
| ZAPATA_CORRIDA | El relleno con factor de carga 1 (NTC-Cimentaciones 3.3.1): 15.31 → 14.96 t/m, igual que el motor. β1. Revisión nueva del anclaje con gancho (9.4.3 d) |
| 6. Cadenas y Castillos | H0 = máx(H/6, 40 cm) con la altura libre H como dato nuevo en L7 (6.2.3.2; ya no 2hc), y sin zona extrema en las dalas. Revisión nueva db ≤ mín(t, h)/6 (4.2.2.1.2). La tabla de varillas con el catálogo de CadLink (#2 = 0.3167 cm²). El #2 solo para estribos (el usuario): las varillas longitudinales (I y K) se escogen del #2.5 en adelante y M38:M57 dice «NO CUMPLE: el #2 es solo para estribos» si un grupo con cantidad es del #2. La macro «Quitar renglones en blanco» quita también los renglones con ID sin t ni h (el usuario, ronda 7) |
| Rev. Muros.Mampo | La P de VmR es la menor con sismo y sin factor (6.5.2.3), la Pu de flexocompresión la que da el menor MR (6.4.2.2), la distorsión lleva el factor de carga (NTC-Sismo 1.7) y el peso W de σi es la suma de las P de servicio (4.1.12.1). Con eso 12 muros de PB y 14 de 1N del ejemplo quedan a tensión y **no pasan** por cortante. El #2 solo para estribos (el usuario): la varilla en las juntas (CS BB7) va del #2.5 en adelante, 2.5 por omisión, y BH7 revisa además que quepa en la junta, Ø ≤ 0.75 hj (4.2.2.2.1). Esa revisión entra en la REV. de los muros con varillas (BH y AA). La barra del castillo (FC K, DATOS E40) y la de la dala de los antepechos (AP V) tampoco aceptan el #2. Lo que contestó el usuario en la ronda 7: la junta por omisión es de 1.2 cm (DATOS E22, 10.2.4.1.2: hasta 12 mm con refuerzo horizontal), y con ella la #2.5 cabe (con 1 cm, no); fyh de las varillas en las juntas (CS BD7) se escoge de una lista, 4 200 (varilla de grado 42, por omisión; era 6 000) o 6 000 (alambre laminado en frío, el máximo de 6.5.3.1.3): en el ejemplo ph·fyh de M1X pasa de 9.33 a 6.53 kg/cm², el máximo sigue en 3 (0.15 f'm fan rige sobre 0.05 hj fyh/sh = 12) y RESUMEN no cambia; las macros del grupo A toman «1.5 CARGA MAX»; el anclaje de las varillas en el castillo no se revisa («omite la revisión») |

Lo que no se cambió y queda para decidir (el detalle está en los comentarios de cada script):

- TRABES revisa solo ductilidad baja (Q = 2): para Q = 3 o 4 le faltan las revisiones de 7.3 y 8.3. Los
  momentos de servicio por omisión (Mu/1.4) no tienen base en la norma.
- Rev. Muros.Mampo: P, V y M de una misma combinación no se pueden usar sin cambiar la macro, que solo escribe
  los máximos de cada uno; la P de VmR es exacta cuando la Pu máxima sale de una envolvente sísmica y cota
  inferior en otro caso. Se quitó un ×0.905 escrito a mano en CS-2N!N20.
- LOSA DE ESCALERA: para sacar los momentos de los apoyos reales (como el motor) hay que decir qué extremo está
  empotrado; el libro no lo tiene.
- Los pesos volumétricos y los factores de carga no se pudieron cotejar: la NTC-Criterios y Acciones no está en
  el repositorio.
- Los libros de sismo (MDOC CFE 2015), de cargas y de conexiones de acero siguen otras normas y no se tocaron.

## El diagrama de interacción 3D

El de STRUCTURAL DESIGN (`InteraccionBiaxial`, con Three.js), dentro de CadLink. Lo que el original llama
«placas», en CadLink son muros de concreto armado.

- **Dónde.** «Secciones Concreto» → «Rectangulares y circulares» y «Formas especiales», botón «Diagrama de
  interacción 3D…» con la fila elegida; y la subpestaña nueva «Muros de concreto armado», donde el muro
  (rectangular, T, L o C, con su malla y sus elementos de borde) se captura en la misma ventana.
- **Qué muestra.** La superficie de diseño ϕPn–ϕMnx–ϕMny (FR de la tabla 3.8.2.2 y el tope de compresión de
  5.3.2), o la nominal; los puntos de demanda en verde si D/C ≤ 1 y en rojo si no; el contorno Mx–My a la Pu de
  la demanda elegida, en la 3D y en el cuadro de al lado, con su D/C. Se gira con el ratón, se acerca con la
  rueda y se guarda como PNG o SVG.
- **Las varillas** salen de las mismas cuentas que el dibujo (`PosicionesDeLecho`, `PosicionesLaterales`, la
  circular de la vista previa y `GeometriaEspecial.Varillas`), y el f'c de la fila; fy se escribe en la
  ventana (4 200 si no).
- **Las demandas** se pegan de Excel (nombre, P en t positiva en compresión, Mx y My en t·m) o se leen de ETABS:
  las combinaciones elegidas y las columnas elegidas, en sus dos extremos (se proponen las de la misma sección y
  orientación), o los piers del muro, arriba y abajo. Con la convención del diseño: Pu = −P, Mx = −M2, My = M3,
  x de la sección sobre el eje local 2; en una combinación de varios valores, las ocho esquinas G ± S.
- **La D/C** es la radial de `SuperficieDeInteraccion` con las fuerzas de primer orden: la esbeltez (3.3.5)
  la revisa el diseño de columnas, no este diagrama.
- **Cómo está hecho.** Todo lo que no es pintar vive en `CadLink.Diseno/Graficos` y se prueba aquí
  (`tools/prueba-diseno`, sección 90): la malla, la cámara ortográfica, el orden de pintado, los colores, el
  contorno y el SVG. La ventana (`client/src/CadLink.App/VentanaDiagramaInteraccion.cs`) solo pinta la escena
  que le da el motor, y se compila contra recortes de WPF (`tools/prueba-app-compila`), porque la App no
  compila en Linux.

## Las hojas de cálculo del diseño (libros NTC 2023)

Lo que se adaptó de STRUCTURAL DESIGN también está en las hojas de cálculo: ocho libros de Excel con fórmulas
(«... - NTC 2023.xlsx»), en
`client/src/CadLink.App/Plantillas/Hojas`, con el aspecto de «ZAPATA CENTRAL» de ZAPATA_CORRIDA_NTC2023 (datos en
verde, resultados en negro, revisiones con su D/C y CUMPLE / NO CUMPLE, la nota con el inciso). Salen en la pestaña
«Hojas de cálculo», se ven como app, se agregan a la memoria (cada uno al final de su capítulo) y se exportan a Excel
como cualquier libro de la empresa. Son `.xlsx`: no llevan macros.

| Libro | Hojas visibles | Capítulo | Lo que revisa |
|---|---|---|---|
| COLUMNAS DE CONCRETO | COLUMNA, COMBINACIONES, DIAGRAMA, NUDO | 4 | Sección rectangular: diagramas P–M nominal y de diseño, flexocompresión biaxial (Bresler), esbeltez (3.3.5), cortante (por capacidad en media y alta), confinamiento, traslapes y el nudo con columna fuerte–viga débil. Diagrama de interacción 3D dentro de la hoja |
| MUROS DE CONCRETO ARMADO | MURO, COMBINACIONES, DIAGRAMA, VIGA DE ACOPLAMIENTO, ETABS | 4 | Muro rectangular con elementos de borde iguales en los dos extremos: flexocompresión contra la superficie de diseño (con momento fuera del plano), cortante amplificado, fricción en la junta, refuerzo distribuido, elementos de borde y la viga de acoplamiento. Diagrama 3D dentro de la hoja |
| TRABES DUCTILES | TRABE DÚCTIL, TABLAS | 4 | Trabes de marcos Q = 3 y 4 (capítulos 7 y 8): geometría, refuerzo mínimo y máximo, MR en paños y claro, Mpr y cortante por capacidad, estribos por zona y torsión. El #2 solo para estribos (el usuario): las varillas longitudinales se escogen del #2.5 al #12 y «td_rv_n2» dice NO CUMPLE si un grupo con cantidad es del #2; el estribo acepta el #2 |
| LOSA EN UNA DIRECCION | principal, SECCIONES, FLECHAS, ANALISIS | 3 | Franja continua de hasta cinco claros y dos volados, con la alternancia de la carga viva (ecuación de los tres momentos, 15 casos) o los coeficientes de la tabla 3.3.3.2, flexión, cortante, mínimos, separaciones y flechas |
| LOSA EN DOS DIRECCIONES | principal, FLECHAS | 3 | Un tablero perimetralmente apoyado, de cualquiera de los 7 tipos de la tabla 3.4.2.1 (y los dos aproximados con bordes opuestos discontinuos), casos I y II: muros sobre el tablero (3.4.4.2), vecinos (3.4.2.1 c y 3.4.3.1), flexión de cada lecho con su peralte, esquinas exteriores (6.7.7.3.1), cortante, recubrimiento, espesor mínimo (tabla 6.7.3.1.2) y flecha (13.4). Su método de coeficientes se escribió desde cero con la NTC-Concreto 2023 |
| ZAPATA AISLADA | ZAPATA AISLADA, COMBINACIONES, ETABS | 5 | Central, de lindero o de esquina, con hasta 12 combinaciones de diseño y 6 de servicio: capacidad de carga con el área efectiva, método rígido con levantamiento, punzonamiento, cortante, flexión, anclaje y aplastamiento. En ETABS, las zapatas de todas las columnas de concreto del modelo, una por apoyo, con tres botones de CadLink: leer, calcular y proponer (el dimensionamiento automático del motor) |
| ZAPATA COMBINADA | ZAPATA COMBINADA, DIAGRAMAS | 5 | Dos columnas sobre el eje: presiones, diagramas de cortante y momento, punzonamiento de cada columna, cortante y flexión longitudinal y transversal |
| CIMIENTO DE PIEDRA | una | 5 | Cimiento corrido de piedra braza, central o de lindero: escarpio, compresión en la corona (9.3.2.1), presión en el terreno y la tabla 9.4.3 |

**Cómo se hacen.** Los escribe un script de `tools/hojas_ntc` por libro (`columnas.py`, `muros_concreto.py`...), con
`libro.py`, que arma el `.xlsx` sin Excel y solo con la biblioteca de Python. El libro se escribe sin resultados y
pide a Excel recalcular al abrir; `tools/recalcular-libro` guarda los que calcula el motor de CadLink, para que la
memoria y la vista los tengan sin abrir Excel. Para cambiar un libro se cambia su script y se vuelve a escribir:

    python3 tools/hojas_ntc/columnas.py
    dotnet tools/recalcular-libro/bin/Debug/net8.0/recalcular-libro.dll "client/src/CadLink.App/Plantillas/Hojas/COLUMNAS DE CONCRETO - NTC 2023.xlsx"

**Cómo se prueban.** `tools/prueba-hojas-ntc` calcula cada libro con el motor de fórmulas de CadLink (el de la vista
de la hoja) y compara sus resultados con el de diseño (`CadLink.Diseno`) para los mismos datos: el ejemplo del libro,
casos que no cumplen, casos raros y barridos. 13 368 comprobaciones; las diferencias van de la millonésima a 0.5 %
donde la hoja usa menos puntos que el motor (el detalle, en el comentario de cada archivo de prueba). Además, cada
libro debe calcularse completo en CadLink, no dar errores en sus hojas visibles, verse como app, tener área de
impresión y los colores de los dos temas. `tools/prueba-memorias` los agrega a una memoria y escribe el Word, y
`tools/validar.py` §34 vigila que cada libro tenga su script, su prueba, su lugar en el catálogo y el crédito al autor
original en la hoja.

**El diagrama 3D dentro de la hoja (CadLink_3D).** Una hoja declara con nombres definidos su sección armada y sus
demandas, y la vista de la hoja de CadLink dibuja con ellas la superficie de interacción en el apartado del nombre
`CadLink_3D`, con sus botones (girar, subir o bajar la vista, la demanda anterior o la siguiente) y el contorno
Mx–My a la Pu de la demanda resaltada. Los nombres son `CadLink_3D_Seccion` (Forma, B, H, D, Fc, Fy, Zunchos,
Titulo, Tipo), `CadLink_3D_Barras` (X, Y y diámetro en cm), `CadLink_3D_Contorno` (la poligonal),
`CadLink_3D_Demandas` (nombre, Pu, Mux, Muy, D/C) y `CadLink_3D_Vista` (azimut, elevación y la demanda resaltada).
Las celdas de la vista van en la hoja visible, a la derecha del área de impresión: los botones las escriben como
cualquier dato y no salen en la memoria. Excel no dibuja nada con esto; la hoja lleva sus gráficas P–M. La
convención completa está en `bloque_cadlink_3d` de `libro.py` y en `CadLink.Memorias/Calculo/FiguraDeHoja.cs`.

**Los colores de los dos temas (CadLink_Colores).** Las gráficas llevan los colores del tema claro de STRUCTURAL
DESIGN (`desktop_app/src/index.css`), que son los del papel: Excel y la memoria. La hoja oculta `_COLORES` da, con
el nombre `CadLink_Colores`, dos columnas: el color del tema claro y el del oscuro, «RRGGBB» (si el rango tiene más
columnas, cuentan las dos últimas). Con la app en oscuro, la vista de la hoja cambia cada serie a su par
(`AppDeHoja.ColoresOscuros`). La página de la vista (`GeneradorApp`) usa la paleta de STRUCTURAL DESIGN en los dos
temas: barra de título `--sb-titlebar`, acento `--sb-brand`, fondo `--sb-app`, tarjetas `--sb-bg`, bordes y texto;
CUMPLE y NO CUMPLE siguen en verde y rojo, como en las hojas de la empresa (2E9D4A y `--sb-fail`).

**Lo que las hojas no hacen** (el motor sí; está en el reporte de cada libro, en su script):

- columnas circulares, T y L; muros T, L y C, con varios tramos en altura o con bordes distintos en cada extremo;
- más de 6 varillas intermedias por cara en columnas; corridas de dos diámetros en trabes dúctiles;
- cargas o anchos de apoyo distintos en cada claro de la losa; varias combinaciones a la vez en la zapata combinada
  (se revisa una de diseño y una de servicio) y su método rígido con la resultante fuera del núcleo en las dos
  direcciones;
- el diseño automático (proponer armados o dimensiones): las hojas revisan lo que se escribe.

**Lo que se encontró en el motor al compararlo con las hojas** (corregido; las hojas que lo copiaban, también):

- `PresionDeContacto.Lineal` (método rígido) no convergía con la resultante a menos de ~15 % del borde: su
  tolerancia era relativa a la presión media P/A y no a la de la iteración. Decía «sin equilibrio» en 15 de 90
  casos de la prueba (ex/B = 0.45 entre ellos), y la zapata de esquina o de lindero perdía la revisión de
  capacidad. Ahora itera con el origen en la resultante y acepta el plano que equilibra la carga: converge en los
  90 y da lo mismo que la hoja (1e-10).
- `DisenoDeZapataAislada.Proponer` subía el peralte de 60 a 115 cm en el ejemplo por la franja central (9.4.7.8):
  ahora elige la separación contando las varillas que caen en la franja, como la revisión, y una falla de la
  franja ya no sube el espesor (230 × 250 × 60 en lugar de 240 × 260 × 115).
- Zapatas aislada y combinada: el relleno (y en la aislada el piso) no está encima de la columna. Cada columna entra
  al cuerpo libre con P − Δ, Δ = γr·(Df − h)·Ac (+ FC·wp·Ac): en la excentricidad, en el punzonamiento y en los
  diagramas de la combinada, que ahora cierran en cero (antes −0.29 t y −0.74 t·m en el extremo del ejemplo, y
  Mu+ 2.9 % menor). Las hojas ZAPATA AISLADA y ZAPATA COMBINADA hacen lo mismo.
- Zapata combinada: se revisa la franja transversal de cada columna (antes solo la de mayor momento), y una
  combinación sin equilibrio ya no cambia las cargas de las demás en los diagramas (los tomaba por posición).
- Columna circular al ras de un borde: ya no hay sección crítica detrás de la columna (el anclaje no cumplía
  nunca); `ConResistenciaDeDiseno` y `ConPresionAdmisible` aceptan la zona (el asentamiento máximo de la zona II
  o III); el acero en blosa que ocupa todo el lado ya no lanza una excepción por el redondeo.
- Columnas no restringidas: con Fas infinito (Pu ≥ 0.75Pc de la columna sola) la columna es inestable y lo dice,
  en lugar de quedar «estable» con momentos infinitos.
- Losa en dos direcciones: a1 > a2 es una revisión que no cumple (antes una excepción); sin cargas no da NaN; la
  sección controlada por tensión cita 6.7.3.3.1.
