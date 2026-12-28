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
cd tools/prueba-diseno && dotnet run                   # 1 237 comprobaciones, todas a mano
cd tools/prueba-fuerzas-etabs && dotnet run            # la lectura de ETABS contra el ETABS de prueba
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

**H/6 de los castillos (6.2.3.2), la pregunta pendiente:** «La separación del refuerzo transversal, s,
no será mayor que hc/2 dentro de una longitud H0 en cada extremo de los castillos. La longitud H0 se
tomará como la mayor de H/6 y 400 mm.» H es la altura libre del muro: con 2.5 m, H0 = 42 cm en cada
extremo. La NTC 2023 ya no incluye 2hc. No aplica a estructuras Tipo II (tabla 12.1.3).

## Lo que se encontró en los libros de Excel de las memorias

Se compararon, sin modificarlos, con la norma y con el motor. Ninguno se cambió.

| Libro | Diferencia con la NTC 2023 |
|---|---|
| TRABES DE CONCRETO - NTC 2023 | F55 usa el As mínimo de las NTC 2017; F115 calcula el momento de agrietamiento con 2√f'c; F145 usa el claro entre ejes; X56 aplica un factor 1.6 a los ganchos que la tabla 14.4.3.2 no tiene |
| ZAPATA_CORRIDA_NTC2023 | C51 multiplica también el peso del relleno por 1.3 (NTC-Cimentaciones 3.3.1 pide 1 para el peso del suelo) |
| LOSA MACIZA - NTC 2023 | C37 usa d = 10 cm también en el lecho largo (9.05 cm); c/d ≤ 0.375 cuando con fy = 4 200 es 0.370; C175 usa el cortante de la edición 2004; no revisa las esquinas (6.7.7.3) |
| LOSA DE ESCALERA NTC2023 | C56 toma los escalones como 150 kg/m² (en concreto son γ·cp/2 = 216); C73 pone M⁻ = M0/3 y multiplica por 0.99 sin base en la norma; C128 calcula la flecha con la longitud horizontal |
| LOSA DE CIMENTACION NTC2023 | Usa el cortante de la edición 2004 |
| Cadenas y Castillos | La zona extrema con máx(2hc, 40 cm) en lugar de máx(H/6, 40 cm); no revisa db ≤ dimensión/6; el área del #2 como 0.32 cm² (nominal 0.3167), con lo que un E#2 a 20 cm pasa cuando debe ir a 19.95 o menos |
| Rev. Muros.Mampo | La P de VmR sale sin el sismo (6.5.2.3 pide la acción accidental que dé el menor valor); combina P, V2 y M3 máximos de combinaciones distintas y su valor absoluto convierte tensión en compresión (del lado inseguro en flexocompresión); las distorsiones van sin factor de carga (NTC-Sismo 1.7) |
