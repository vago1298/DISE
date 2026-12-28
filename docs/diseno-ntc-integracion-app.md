# Diseñar con las NTC desde ETABS: cómo entraría en la App

Este documento es una propuesta. La App todavía no tiene el botón: aquí se dice qué haría, qué
partes de la App tocaría y qué métodos de `CadLink.Diseno.Integracion` y `CadLink.Etabs` usaría.
La capa de integración, la lectura de ETABS y sus pruebas ya existen:

| Paso | Clase y método | Archivo |
|---|---|---|
| Leer casos y combinaciones (rápido, sin geometría) | `FuerzasEtabs.LeerCasos(cx)` | `client/src/CadLink.Etabs/FuerzasEtabs.cs` |
| Proponer qué combinaciones usar | `CombinacionesDelModelo.Proponer(m)` | `client/src/CadLink.Diseno/Integracion/CombinacionesDelModelo.cs` |
| Leer el modelo con sus fuerzas, en kgf-cm | `FuerzasEtabs.Leer(cx, seleccion.Nombres)` | `client/src/CadLink.Etabs/FuerzasEtabs.cs` |
| Revisar la selección contra lo leído | `CombinacionesDelModelo.Revisar(m, seleccion)` | `CombinacionesDelModelo.cs` |
| Ensamblar, diseñar y pasar a renglones | `DisenoDesdeElAnalisis.Disenar(m, seleccion, opciones)` | `client/src/CadLink.Diseno/Integracion/DisenoDesdeElAnalisis.cs` |
| Los renglones de las tablas, por tipo | `ResultadoDeIntegracion.Secciones` y `.RenglonesDeZapatas` | `client/src/CadLink.Diseno/Integracion/RenglonesDeCadLink.cs` |

Pruebas: `tools/prueba-diseno/Integracion.cs` (secciones 80 a 89) y `tools/prueba-fuerzas-etabs`
(la lectura contra el ETABS de prueba).

## El botón

**«Diseñar con NTC (desde ETABS)»**, en la pestaña «Dibujar planos estructurales», junto a «Leer
plantas de ETABS» (`MainWindow.xaml`, `LeerPlantasButton`, renglón 4274). Esa pestaña ya elige el
programa y ya se conecta a ETABS. El botón solo se habilita con ETABS: la lectura usa los pisos
(`GetStories_2`) y los piers, que SAP2000 no tiene igual.

## La pantalla, paso por paso

Una ventana con pasos. Se puede armar en código, como el cuadro de bastones
(`MainWindow.Bastones.cs`), o en XAML.

1. **Conectar.** `new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs }`,
   `Conectar()` y `FuerzasEtabs.LeerCasos(cx)`. Se muestran los casos con su estado
   (`EstadoDelCaso`: terminado, sin correr, sin terminar) y su naturaleza (muerta, viva, sismo,
   viento), que salen del tipo del caso y no del nombre. Si falta correr el análisis, se dice aquí y
   no se sigue.
2. **Elegir combinaciones.** Una tabla con la propuesta de `CombinacionesDelModelo.Proponer`:
   - de diseño, cada una con «lleva sismo» y el factor de las permanentes (`CombinacionElegida`);
   - de servicio (para el área de las zapatas);
   - la gravitacional para el Vg del cortante por capacidad
     (`SeleccionDeCombinaciones.ParaCortanteGravitacional`).

   El usuario agrega o quita. No se adivina nada por el nombre.
3. **Ductilidad y materiales.** Llenan `OpcionesDeIntegracion`:
   - ductilidad, grupo, sistema dual;
   - f'c de vigas, columnas y zapatas, o un f'c por cada material del modelo
     (`ConcretoPorMaterial`);
   - acero, recubrimientos y agregado;
   - el terreno (`TerrenoDeCimentacion`) y el desplante. Sin terreno no se proponen zapatas;
   - las columnas de lindero (`Linderos`, por su nombre «C3 (N1)»);
   - qué se diseña (vigas, columnas, zapatas).

   Conviene guardar estas opciones y la selección con el proyecto, para no capturarlas cada vez.
4. **Diseñar.** `FuerzasEtabs.Leer(cx, seleccion.Nombres)` en el hilo de la ventana, con el
   cursor de espera, como ya hace «Leer plantas de ETABS» (`OnLeerPlantas`,
   `MainWindow.xaml.cs:3042`). La lectura pide kgf-cm y deja como estaban las unidades y la
   selección de salida del usuario. Después, `await Task.Run(() => DisenoDesdeElAnalisis.Disenar(...))`:
   el diseño no toca ETABS y tarda decenas de segundos, porque cada columna calcula su superficie de
   interacción (con 72 meridianos, entre 0.8 y 1.4 s por columna).
5. **Revisar lo que no cumple.** Tres listas:
   - **avisos** (`ResultadoDeIntegracion.Avisos`): combinaciones que faltan o no están
     analizadas, barras sin resultados, vigas inclinadas, columnas no restringidas;
   - **lo que no se diseñó** (`SinDisenar`): vigas sin apoyos o giradas;
   - **fallas por elemento**: `VigaDisenada.Armado.Fallas`, `ColumnaDisenada.Diseno.Fallas`,
     `ZapataDisenada.Propuesta.Revision.Fallas`, cada una con su inciso.

   Cada renglón propuesto se muestra con:
   - el elemento que gobierna (`Gobierna`) y los que agrupa (`Elementos`);
   - si cubre a todos (`CubreATodos`) y si sus bastones caben en el dibujo de CadLink
     (`BastonesCabenEnCadLink`);
   - sus `Avisos`.

   Un renglón marcado no debe pasar a la tabla sin que el usuario lo vea.
6. **Aplicar a las tablas.** Ver la sección siguiente.
7. **Memoria.** Las revisiones de cada elemento son `Revision` (concepto, inciso, valor, límite,
   cumple), en `ResultadoDeRevision.Revisiones`, igual que en el resto de `CadLink.Diseno`. La
   memoria tendría una tabla por tipo: el elemento que gobierna, con sus revisiones, más la lista
   de los elementos que cubre. Hoy `CadLink.Memorias` no sabe escribir revisiones; hace falta ese
   capítulo (ver «Qué falta»).

## Cómo se pasan los renglones a las tablas

Los renglones traen los mismos nombres de campo y los mismos textos que las filas de la App, así
que se copian campo por campo, sin traducir.

**Secciones de concreto** (`RenglonDeSeccionConcreto` → `SeccionConcretoRow`,
`Models/StructuralRows.cs:205`). Se sigue la regla de `SincronizarSeccionesDeLibro`
(`MainWindow.SeccionesDelLibro.cs:28`):
- se busca la fila por ID; si no está, se crea poniendo primero `Elemento` y después `Id`;
- se actualizan solo los campos del renglón (`Aplicar`, renglón 112, es el modelo a copiar);
- nunca se borra ninguna fila.

Al poner `Fc` y `Estribo`, la fila los marca como puestos a mano. Eso es lo que se quiere: vienen
del diseño y un cambio de `Elemento` no debe pisarlos.
- Bastones: `fila.ReemplazarBastones(r.Bastones.Select(b => new BastonSeccion { Posicion = b.Posicion,
  Ubicacion = b.Ubicacion, Cantidad = b.Cantidad, Diametro = b.Diametro, DistanciaM = b.DistanciaM }))`
  (`StructuralRows.cs:1246`).
- Las vigas salen como «TRABE», no como «VIGA»: `MainWindow.TipoDe` (`MainWindow.xaml.cs:4833`) solo
  le da alzado a TRABE o a un ID «T-».
- Los IDs son T-n, C-n y Z-n desde 1. Si la tabla ya tiene un T-1 capturado a mano, se pisaría.
  La App debe preguntar, o numerar después del último con `RenglonesDeCadLink.DeVigas(r.Vigas,
  primerNumero)`, `DeColumnas` y `DeZapatas`, que reciben el primer número.

**Zapatas aisladas** (`RenglonDeZapataAislada` → `ZapataAisladaRow`, `_datos.ZapatasAisladas`).
- Misma regla por ID.
- `IdColumna` es el ID del renglón de la columna que baja (C-n). Después de copiar se llama
  `ReferenciarMedidas(fila)` (`MainWindow.Zapatas.cs:340`): toma de esa fila el ancho, el
  recubrimiento, las varillas y los estribos de la columna.
- Al final, `ActualizarTotalesZapatas()` (renglón 637). «Revisar zapatas» (`RevisarZapatas`,
  renglón 749) sigue sirviendo para lo que revisa la App.

## Qué partes de la App se tocarían

| Dónde | Qué |
|---|---|
| `MainWindow.xaml` (pestaña «Dibujar planos estructurales») | el botón |
| `MainWindow.DisenoNtc.cs` (nuevo, parcial de `MainWindow`) | el manejador, la ventana de pasos y la copia a las tablas |
| `Models/StructuralRows.cs` (`SeccionConcretoRow`, `DatosProyecto`) | nada para los campos de hoy; ver «Qué falta» para ramas, zonas confinadas y grapas |
| `Models/BastonesSeccion.cs` y `MainWindow.Bastones.cs` | nada si se acepta la regla de un bastón por lecho; ver «Qué falta» |
| `Models/ZapataAisladaRow.cs` y `MainWindow.Zapatas.cs` | se usan `ReferenciarMedidas` y `ActualizarTotalesZapatas`; el recubrimiento fijo, ver «Qué falta» |
| `CadLink.Memorias` | el capítulo con las revisiones |
| `client/CadLink.sln` | agregar `CadLink.Diseno` para que Visual Studio lo muestre; ya compila como referencia de `CadLink.Etabs` |

El instalador no cambia: `installer/CadLink.iss` copia toda la carpeta publicada, y con ella
`CadLink.Diseno.dll` y `LICENCIA-STRUCTURAL-DESIGN.txt`.

## Qué falta

- **Bastones.** CadLink dibuja en una trabe un solo bastón superior, en ambos extremos, y un
  solo bastón inferior, al centro. `MainWindow.BastonesCad` (`MainWindow.xaml.cs:4701`) los pasa
  por `CadLink.Cad.Bastones.Normalizar` (`CadLink.Cad/Bastones.cs:203`), que descarta los demás.
  La validación de la App (`RevisarBastones`, `MainWindow.xaml.cs:4653`) avisa cuando un lecho trae
  dos, pero no cuando uno cambia de lugar (un bastón en un solo extremo o uno inferior en los
  apoyos). El detallador propone uno distinto en cada extremo cuando los momentos difieren. En el
  edificio de prueba, 30 de 38 tramos tienen bastones que el dibujo cambiaría. El renglón lo marca
  (`BastonesCabenEnCadLink = false`) y dice cuáles. Para que pasen solos hay dos caminos:
  - que el alzado acepte bastones por extremo (`BastonSeccion` ya tiene «Extremo izquierdo» y
    «Extremo derecho»);
  - o juntarlos en uno del lado seguro y volver a revisar el anclaje en cada apoyo.
- **Ramas de estribo.** La tabla no guarda el número de ramas. Si el diseño pide más de dos, el
  renglón lo avisa y hay que poner las grapas a mano.
- **Grapas de columnas.** Vienen como conteos (`GrapasParalelasAX`, `GrapasParalelasAY`). La App
  las guarda como pares de varillas (`AgregarGrapa(RefVarilla, RefVarilla, diámetro)`,
  `CadLink.Cad/RefVarilla.cs:63`). Falta la conversión, que depende de cómo numera la App las
  varillas de cada lecho.
- **Zona confinada.** El alzado reparte L/4 – L/2 – L/4. Si la zona confinada de una columna
  (`LongitudConfinadaCm`) o los 2h de una trabe pasan de L/4, el renglón lo avisa y hay que
  dibujarla a mano.
- **Zapatas.**
  - La tabla guarda un solo ancho de columna: en columnas rectangulares, el renglón lo avisa.
  - El recubrimiento está fijo en 5 cm (`ZapataAisladaRow.RecM`), y el diseño usa 7.5 cm.
  - El dado no se propone.
- **Avance y cancelación.** `DisenoDesdeElAnalisis.Disenar` no informa avance ni se puede cancelar.
  Para la App conviene agregarle un `IProgress<string>` y un `CancellationToken`. Mientras tanto,
  se puede acelerar con menos meridianos (`OpcionesDeIntegracion.MeridianosDeColumnas`) y menos
  diámetros en las opciones de columnas. En la prueba, 24 meridianos y tres diámetros bajaron el
  diseño de 24 columnas de 62 a unos 25 s.
- **Lo que el diseño todavía no hace.** Ver el informe de la integración:
  - muros de concreto;
  - columnas T o L y secciones de Section Designer;
  - zapatas combinadas o corridas;
  - el signo modal;
  - la viga T con su patín.
