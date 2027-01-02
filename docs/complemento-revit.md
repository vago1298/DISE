# El complemento de CadLink para Revit

Un plugin propio que lee el modelo exportado por CadLink, **se conecta a Revit para ver qué
familias tienes cargadas**, te pregunta con cuál modelar cada sección del cálculo, y crea
columnas, trabes, diagonales, muros y losas **nativas de Revit**.

Es lo que el IFC no puede hacer. Conviene tener claro en qué se diferencian.

| | `.ifc` | El complemento |
|---|---|---|
| Cómo entra | *Vincular IFC* o *Abrir IFC* | Botón **CadLink → Importar modelo** |
| Qué llega | Geometría con tipos por sección | **Elementos nativos** de Revit |
| Elegir familia | No es posible | **Sí, en un cuadro, sección por sección** |
| Reimportar | Duplica o hay que rehacer | Actualiza lo que ya está |
| Editable en Revit | Limitado | Como cualquier elemento del modelo |

Los dos salen del mismo botón de CadLink: al exportar se escriben el `.ifc` **y** el
`.cadlink-modelo.json` que come el complemento.

---

## Por qué el IFC no puede pedirte la familia

Porque no es cosa de CadLink: es del formato y del importador de Revit.

Revit, al importar un IFC, mapea **clase IFC → categoría de Revit** (`IfcColumn` → Pilares
estructurales) usando un archivo de texto de mapeo. Es un mapeo **por categoría, no por
familia ni por tipo**, y no hay ningún punto del proceso donde Revit te ofrezca elegir. No
sabe qué familias tienes en tu plantilla.

De ahí este complemento: es un programa que corre **dentro** de Revit, puede preguntarle qué
hay cargado, y puede crear elementos nativos con el tipo que elijas.

---

## Instalar

Hace falta **Revit 2025 o 2026** y el **SDK de .NET 8**.

> Revit 2025 y 2026 usan .NET 8. Hasta Revit 2024 los complementos eran .NET Framework 4.8,
> así que este **no sirve para 2024 o anterior** sin recompilarlo con otro
> `TargetFramework`.

### La forma fácil

Doble clic en **`7-instalar-plugin-revit.bat`**, en la raíz del proyecto. Compila, busca Revit,
y copia los tres archivos donde van.

Si tu Revit está en una carpeta que no es la normal, pasale la ruta:

```
7-instalar-plugin-revit.bat "D:\Autodesk\Revit 2026"
```

Después: **cerrar Revit y volver a abrirlo**. El complemento se carga al arrancar, así que no
aparece hasta que Revit se reinicia. Es el motivo número uno de «lo instalé y no sale nada».

### A mano

Por si el `.bat` falla o querés entender qué hace.

1. Compilar:

   ```
   dotnet build client\CadLink.Revit.sln -c Release
   ```

   Si Revit no está en la ruta normal:

   ```
   dotnet build client\CadLink.Revit.sln -c Release /p:RutaRevit="D:\Autodesk\Revit 2026"
   ```

   Si falta Revit, el proyecto se detiene con un mensaje que lo dice. Sin eso, el primer
   síntoma serían doscientos errores `CS0246` de tipos que no existen, y nadie relaciona eso
   con una ruta mal puesta.

2. Copiar **dos** archivos a la carpeta de complementos de Revit:

   ```
   %APPDATA%\Autodesk\Revit\Addins\2026\
   ```

   - `CadLink.Revit.dll`
   - `CadLink.Revit.addin`
   - y también `CadLink.Revit.Nucleo.dll`, que va al lado de la primera.

3. Abrir Revit. Aparece una pestaña **CadLink** con el botón *Importar modelo*.

---

## Cómo aparece la ventana dentro de Revit

No hace falta ningún otro complemento: la ventana de mapeo **es parte de este**. La cadena
completa, para que se entienda dónde mirar si algo no sale:

```
1. Revit arranca y lee los .addin de  %APPDATA%\Autodesk\Revit\Addins\2026\
        |
2. Encuentra CadLink.Revit.addin, que le dice que cargue CadLink.Revit.dll
   y que la clase de entrada es  CadLink.Revit.Aplicacion
        |
3. Llama a  Aplicacion.OnStartup(...)  -> IExternalApplication
   Ahi se crea la pestana CadLink y el boton "Importar modelo"      (Aplicacion.cs)
        |
4. Al pulsar el boton, Revit ejecuta  ComandoImportar.Execute(...)  -> IExternalCommand
        |
5. El comando pide el archivo, recorre el documento para ver que familias hay,
   y hace  ventana.ShowDialog()                                     (ComandoImportar.cs)
        |
6. Y esa ventana es  VentanaMapeo.xaml  <-- LA DE LA IMAGEN
        |
7. Al pulsar "Modelar nuevos", el comando abre una transaccion y crea los elementos
```

Donde mirar si falla cada paso:

| Síntoma | Dónde está el problema |
|---|---|
| No aparece la pestaña CadLink | Paso 1 o 2: los archivos no están en la carpeta, o no reiniciaste Revit |
| Revit avisa de un complemento que falló al cargar | Paso 3: `FullClassName` del `.addin` no coincide, o falta `CadLink.Revit.Nucleo.dll` al lado |
| El botón está pero no hace nada | Paso 4: falta el atributo `[Transaction]` en el comando |
| Se abre el diálogo de archivo y luego nada | Paso 5: la ventana quedó detrás de Revit, o el modelo no trae piezas |
| La ventana sale vacía | Paso 5: en el proyecto no hay familias estructurales cargadas |

> **Las DLL de Revit no se copian.** Las referencias van con `Private=false` a propósito.
> Copiar `RevitAPI.dll` junto al complemento hace que Revit cargue dos veces los mismos tipos
> y falle con errores incomprensibles.

---

## Usar

1. En CadLink: leer el modelo de ETABS o SAP2000 y pulsar **Exportar a Revit (IFC)**. Se
   escriben el `.ifc`, el `.secciones.csv` y el **`.cadlink-modelo.json`**.
2. En Revit, con el proyecto abierto: **CadLink → Importar modelo**, y elegir ese `.json`.
3. Se abre el cuadro de mapeo.

### El cuadro

Una fila **por sección**, no por pieza. Un modelo con tres mil columnas suele tener quince
secciones, y esa es la diferencia entre un cuadro que se puede llenar y uno que no.

| Columna | Qué es |
|---|---|
| Sección del cálculo | `K 30X60 (columna)` — el nombre de ETABS y su clase |
| Medidas | `30 x 60 cm`, o `e = 20 cm` en muros y losas |
| Piezas | Cuántas la usan |
| Familia de Revit | Las familias **que hay en tu proyecto**, de la categoría que toca |
| Tipo | Los tipos de esa familia |

La clase va entre paréntesis porque **la misma propiedad de ETABS se usa a veces como
columna y a veces como trabe**, y entonces no va a la misma categoría de Revit. Sin la clase
a la vista, las dos filas se verían idénticas y parecería un error del programa.

Los colores: **azul claro** es una propuesta automática, **rojo claro** es una sección sin
tipo elegido, que **no se va a modelar**.

### Los tres botones

- **Modelar nuevos** — crea lo que falta y **no toca** lo que ya está. Es lo que se quiere la
  primera vez, y también cuando el cálculo creció y solo hay piezas nuevas. Lo que ya está en
  Revit puede llevar trabajo encima —uniones, anotaciones, ajustes a mano— y machacarlo sin
  que nadie lo pida sería destructivo.
- **Actualizar existentes** — re-tipa y recoloca lo que ya está, y **no crea nada**. Es para
  después de cambiar secciones en ETABS.
- **Aceptar lo más parecido** — rellena las filas vacías con el candidato más cercano, aunque
  no convenza. Es un acto explícito: nunca pasa solo.

**Un solo Ctrl+Z deshace la importación completa**, porque todo va en una sola transacción.

### La cinta

La pestaña **CadLink** va por elemento:

Cada botón lleva su icono (`tools/make_iconos_cinta.py`): piezas en isométrico, en azules.

| Panel | Botones |
|---|---|
| Entrada | **Importar ETABS**, **Armar modelo** (el armado que trae el modelo de ETABS) |
| Columnas | **Acero** (Armar por tipo, solo columnas), **Corte** (Corte de sección, solo columnas) |
| Vigas | **Acero** (solo trabes y contratrabes), **Corte** |
| Todo | **Armar por tipo** y **Corte de sección** con columnas y trabes juntas |

---

## Cómo se emparejan las secciones con tus familias

El complemento **no trae ninguna lista de familias escrita**. Recorre el proyecto abierto y
ofrece lo que encuentra. Si no tienes ninguna familia de perfiles de acero, una sección de
acero se quedará sin propuesta, y esa es la respuesta correcta.

Para proponer, mira tres cosas con este peso:

| Qué | Puntos | De dónde sale |
|---|---|---|
| **Forma** | 100 | La sección estructural que declara Revit. Es el dato bueno |
| Forma | 60 | Deducida del nombre de la familia, si Revit no la declara |
| Forma distinta | −80 | Descarta en la práctica |
| **Medidas** | hasta 60 | Parámetros del tipo (`b`, `h`, `d`, `bf`…), o del nombre |
| **Nombre** | 40 | Si el del tipo y el de la sección se parecen |

Y solo se deja **puesta** en el cuadro si suma 80 o más. Por debajo se muestra como pista
pero la fila queda vacía: una propuesta floja aceptada sin mirar produce un modelo con las
secciones cambiadas, y eso es peor que un cuadro que obliga a elegir.

Detalles que importan:

- **Las medidas valen al revés.** Un tipo de Revit de 30 × 60 sirve para una sección de
  60 × 30: lo que cambia es el giro de la pieza, no el tipo.
- **Un cajón puede caer en un rectángulo** del mismo tamaño, y un tubo en un círculo. En
  muchas plantillas no hay familia para la versión hueca, y modelar un HSS con un rectángulo
  macizo es mucho mejor que no modelarlo. Lo que **no** se cruza son familias distintas: una
  I nunca se propone donde va un ángulo.
- **Más de un 25 % de diferencia y no se propone nada.** Una columna de 30 y otra de 40 son
  columnas distintas.
- **El nombre del tipo se lee con prudencia.** `300 x 450` se toma como milímetros, y
  `HSS3X2X1/4` **no** se interpreta: son pulgadas con fracciones, y equivocarse ahí
  propondría una familia con las medidas mal por un factor de dos y medio.

### El mapeo se guarda

Junto al modelo, como `<obra>.cadlink-mapeo.json`. La siguiente importación viene ya
rellenada y **lo guardado manda sobre lo propuesto**: es una decisión que alguien ya tomó.

Se guarda por **nombre** de familia y tipo, no por su `ElementId` interno, para que el mapeo
siga sirviendo al abrirlo en otro proyecto. Lo que ya no exista se reporta en vez de dejar la
fila vacía sin explicación.

---

## Qué hace al modelar

| Clase | Se crea como |
|---|---|
| Columna | `FamilyInstance` en Pilares estructurales |
| Trabe | `FamilyInstance` en Estructura, como viga |
| Diagonal | `FamilyInstance` en Estructura, como arriostre |
| Muro | Rectangular: `Wall.Create` por su **línea, altura y desfase de base**; de otra forma, desde su **contorno** |
| Losa | `Floor.Create` desde el contorno |

Un muro **rectangular** se crea por su línea con su altura y su **desfase de base** escritos:
con el contorno, Revit ponía la base del muro en su nivel y no en la cota del contorno, y los
dinteles salían sobre la losa o en el suelo. Solo los paños de otra forma se crean desde su
contorno, para no perder su geometría.

**Los niveles** se emparejan primero por nombre y, si no, **por cota** con 10 cm de
tolerancia: en ETABS el nivel se llama `Story1` y en Revit `PLANTA BAJA`. Los que no tengan
pareja **se crean**.

### Cuatro convenciones de ETABS que hay que deshacer

No son detalles de implementación: son las formas en que el modelo de cálculo dice una cosa y
Revit entiende otra. Cada una produjo un fallo con un síntoma que no se parecía a su causa.

| En ETABS | Si se toma tal cual | Lo que hace el complemento |
|---|---|---|
| Una **viga** se inserta por *top center*: la línea que se exporta es la de su **cara de arriba** | La cadena de cerramiento queda un peralte más arriba y asoma por encima del muro | Justifica la trabe con `z Justification = Top` e `y Justification = Origin` —el **punto cardinal 8**— y después **mide la pieza** y la baja si aun así asoma |
| Un **área** pertenece a la planta de su **parte de arriba** | Un muro de planta baja queda atado a la planta primera y no sale en la vista de planta baja | Lo ata al nivel más cercano a su **base**, igual que ya se hacía con las columnas |
| La etiqueta de un muro es su **pier**, y un pier agrupa **varios** paños | Los trozos de un muro mallado comparten llave y solo se modela uno: la planta con más huecos se queda vacía | La etiqueta de un paño lleva **siempre** su posición; y si aun así dos llaves chocan, se desempatan en vez de descartar |
| La orientación de una sección es el **ángulo del eje local**, no un intercambio de medidas | Los castillos a plomo salen girados 90° | Rota la pieza como hace el plano de AutoCAD, sumando el cuarto de vuelta que corrige un tipo de Revit emparejado con las medidas al revés |

La equivalencia entre la justificación de Revit y el punto cardinal de ETABS no es una
suposición: es la que usa el propio exportador de IFC de Autodesk para traducir entre los dos
sistemas.

**La trabe va «normal», como a mano**: atada al nivel más cercano a su línea, con el
*Valor de desfase Z* en **cero** y la altura en sus desfases de nivel inicial y final (los que
salen de la cota de su línea; a menos de 2 cm del nivel, en cero). Antes salían con un
desfase Z que nadie pone (0.60 m en un modelo de prueba): el *Nivel de referencia* de una viga
ya colocada es de solo lectura, su escritura fallaba y arrastraba la del desfase Z. Ahora cada
parámetro va por su cuenta, también el desfase Z inicial y final, se repite al final con todo
regenerado, se aplica también al **actualizar**, y si alguna viga se queda con desfase sale
como error.

**Los dinteles, en su sitio.** Un muro va atado al nivel en que **se apoya** (el más alto que
no pasa de su base), no al más cercano: el de un dintel es el de arriba, y atado a él Revit lo
subía por encima de la losa. Además, al final se mide el sólido de cada muro y, si su base no
quedó en la cota del cálculo, se lleva ahí.

**Los muros, a paño de las columnas.** Las barras se modelan primero; después se **mide el
sólido** de cada columna del proyecto y cada punta de muro se lleva a la cara de la columna que
tiene ahí: se recorta si se metía y se **alarga** si quedaba separada. Antes se recortaba medio
castillo calculado con la sección y su giro, y en algunos muros la cuenta no coincidía con la
columna dibujada. En CadLink los muros ya solo se bajan bajo su cadena.

Un muro junto a una puerta trae, de la malla de ETABS, un vértice de más en su canto a la
altura del dintel. Esos vértices en medio de un lado recto se quitan antes de ver si el muro es
un rectángulo; si no, no se llevaba al paño de sus columnas y se metía en ellas.

**Las losas, a paño, todas, y cada tablero como viene de ETABS.** ETABS modela losas, muros y
trabes por su eje, así que cada tablero llegaba con su orilla en el eje de la trabe. Ahora, igual
que el achurado del plano de AutoCAD, y **sin unir los tableros**:

1. La orilla de fachada que tiene debajo un muro o una trabe se corre hacia fuera medio espesor
   (el del tipo de Revit elegido), hasta su cara exterior.
2. Entre dos tableros con una trabe o un muro debajo, cada tablero se mete medio ancho hasta
   **su** paño de esa pieza. Ninguno se queda en el eje. Si no hay nada debajo, los dos siguen
   tocándose en el eje.
3. Por **tramos**: donde el muro llega solo a media orilla, la losa escalona. El muro del piso de
   arriba que arranca en la losa no cuenta. Los volados sin nada debajo no se mueven, y las
   losas inclinadas se dejan como están.

#### Por qué la trabe se mide y no solo se justifica

Pedir la justificación no basta, y fallaba de la peor manera: `get_Parameter` devuelve `null`
en una familia que no la expone, el `?.` se lo traga, y la trabe queda un peralte más arriba
**sin que nada lo diga**. Así que después de crearlas se mide la caja de cada trabe y se baja
la que asome. Medir es independiente de dónde tenga el origen la familia y de si el parámetro
se aplicó. Va en **una sola pasada** al final, con un único `Regenerate`: hacerlo pieza por
pieza en un modelo de cuatrocientas es inusable.

### Los niveles y la malla de ejes

**Los niveles se renombran** al exportar, porque `Story1` no sirve en un plano:

| Cota | Nombre |
|---|---|
| bajo cero | `Cimentacion` |
| 0 | `Planta baja +0.00` |
| 2.89 | `Nvl-01 + 2.89` |
| 5.78 | `Nvl-02 + 5.78` |

La numeración va por **cota**, no por el número que traiga el nombre de ETABS: ETABS lista las
plantas de arriba abajo, así que `Story3` puede estar debajo de `Story2`. El renombrado ocurre
sobre el modelo ya armado y arrastra **la planta que cita cada pieza**; renombrar solo el nivel
dejaría a las piezas pidiendo una planta que ya no existe, y esas piezas no se modelarían.

**La malla de ejes** se crea con el mismo criterio que el plano de AutoCAD: **los extremos a
paño y el interior al eje**. ETABS modela los muros por su línea media, así que el eje de
fachada pasa por el centro del muro; en un plano lo que se acota por fuera es la cara
exterior, de modo que el primer y el último eje de cada dirección se corren hacia fuera medio
espesor de la pieza más gruesa que corre a lo largo de ellos, con preferencia **muro, trabe,
apoyo**. Los ejes interiores no se mueven. Un eje cuyo nombre ya existe no se vuelve a crear,
para que reimportar no deje seis rejillas llamadas `1` una encima de otra, **pero solo si va
por la misma línea** (misma dirección, a menos de 1 cm). Si ya había un eje con ese nombre en
otra dirección u otra ordenada (de otra importación o de la plantilla), se rehace donde dice el
modelo: antes se saltaba y las letras viejas se quedaban horizontales, con lo que salían todos
los ejes en Y. El informe dice qué ejes van en X (verticales) y cuáles en Y (horizontales), los
que se rehicieron y los del proyecto que no vienen en el modelo, que no se tocan.

**Las burbujas en los dos extremos** se encienden en el **tipo** de eje (*Símbolos de vista
de plano en extremo 1 y 2*), que vale en todas las vistas, y además en cada vista de planta.

### El informe

En pantalla solo salen las cuentas y los **errores**. El informe completo —muros recortados,
niveles renombrados, avisos de Revit— se guarda junto al mapeo como
`<modelo>.cadlink-informe.txt`.

### Cómo reconoce sus propias piezas

Cada pieza creada lleva una marca en su parámetro **Comentarios**:
`CadLink|Columna|C1|Story1`.

- Va en *Comentarios* y no en *Marca* porque Revit avisa de marcas repetidas y llenaría la
  pantalla de advertencias.
- Lleva el **nivel** además de la etiqueta, porque las etiquetas de ETABS se repiten de un
  nivel a otro: la columna `C1` existe en todos los pisos. Sin el nivel, la segunda
  importación creería que todas son la misma pieza.
- **Lo que no lleve esa marca no se toca nunca.** Si alguien puso una viga a mano, se queda.

Las piezas que están en Revit con la marca y **ya no están en el modelo** se **informan y no
se borran**. Borrar en Revit sin que nadie lo pida no se puede deshacer de forma obvia, y una
pieza que "sobra" puede ser una que alguien renombró.

---

## El armado (fase 1)

El botón **CadLink → Armar** pone **varillas nativas de Revit** (`Rebar`) en las trabes y
columnas que ya importó *Importar modelo*.

### Cómo se usa

1. En CadLink, llena la tabla de secciones de concreto y exporta con **Exportar a Revit
   (IFC)**. El armado viaja en el mismo `.cadlink-modelo.json` (versión 4).
2. En Revit: **Importar modelo**, si aún no están las piezas, y luego **Armar**, con el mismo
   archivo.

### Qué fila arma cada pieza

La sección de ETABS se empareja con la fila de la tabla:

1. **Por nombre**: la sección se llama como el ID de la fila, sin distinguir mayúsculas,
   espacios, guiones ni puntos (`T 01` = `T-01`).
2. **Por medidas**: si no, la **única** fila del mismo tipo con la misma base y peralte.
   Si hay dos, no se elige ninguna y se avisa: dos trabes de 30×60 con distinto armado no se
   distinguen por sus medidas.

Lo que no tiene fila se modela igual y se queda sin varillas; el informe lo dice por sección.

### Qué se arma

| | Trabe y contratrabe | Columna y dado |
|---|---|---|
| Corridas de arriba y abajo | Con gancho de 90° (12 db) en las dos puntas, hacia dentro | Rectas |
| Laterales | Rectas | Rectas |
| Bastones | Con su longitud real, su lecho y sus ganchos de 12 db | — |
| Estribos | Por zonas, en juegos de separación constante, gancho de 135° | Igual |

Las posiciones, los estribos y los tramos de los bastones **los calcula CadLink** con las
mismas funciones del dibujo de AutoCAD. Revit no vuelve a decidir nada. Si se cambia una regla
en CadLink, cambia en los dos sitios.

Los ganchos son tipos propios, `CadLink - 90° (12 db)` y `CadLink - 135° estribo (6 db)`, para
que midan lo del plano aunque la plantilla traiga otros. Los tipos de varilla se buscan por
nombre (`#4`) o por diámetro; si faltan, se crean, y el informe lo dice.

**Volver a armar rehace** el armado de CadLink de cada pieza (marca `CadLink|Armado|…` en
*Comentarios*). El armado puesto a mano no se toca. Todo va en una transacción: un Ctrl+Z.

### Límites de la fase 1

- Solo trabes **horizontales** y columnas **verticales**; las inclinadas se saltan y se avisa.
- Solo secciones **rectangulares**. Sin grapas, estribo diamante ni zuncho.
- Las varillas van de recubrimiento a recubrimiento de la línea de la pieza; no se calculan
  anclajes ni traslapes en los nudos.
- La pieza tiene que ser de **concreto**: Revit no arma otro material, y se avisa.

### Sin probar, y qué revisar primero

**Nada del armado se ha ejecutado en Revit.** La lógica tiene 38 comprobaciones en
`tools/prueba-revit` y la capa de Revit compila contra `tools/prueba-revit-compila`, pero los
recortes de la API de armado (`Recortes.Armado.cs`) salen de la documentación, no de la DLL.

En la primera prueba:

1. **Que compile**: si falla, la firma que no cuadra estará en `Recortes.Armado.cs`.
2. **Hacia dónde doblan los ganchos.** Es la suposición más delicada. Si salen hacia fuera de
   la pieza, se invierte **una línea**: `PlanDeArmado.Lado`.
3. **Que la columna no salga girada**: su base va por la `HandOrientation` de la familia.
4. **La cara de abajo de la trabe**: se toma de la caja del elemento.

---

## El despiece: un corte por sección, con el armado a la vista

Al armar por tipo con **Crear el despiece** se crea **un corte del modelo por sección** («Corte
K-05»…), con sus llamadas, cotas y etiqueta, todos en una hoja. Se ve el armado de verdad de la pieza.

El armado que se crea queda **a la vista**: en cada vista 3D se ve sólido (*View as Solid*) y sin que
lo tape el concreto (*View Unobscured*), y en los cortes sin taparse. Las flechas de las llamadas se
rellenan con líneas de detalle, así que una plantilla de vista que apague los *Detail Items* ya no las
borra. Si la plantilla apaga **Structural Rebar**, enciéndelo en ella para ver las varillas.

## Placas base como acero de Revit

En **Placas base** está la casilla **Placa y anclas como ACERO DE REVIT**. Con ella la placa y sus anclas
se crean como los elementos de **Structure > Connection > Plate** y **Anchors** de Steel Connections
(categorías *Structural Plates* y *Structural Anchors*): se seleccionan, se filtran, se editan en
**Properties** y salen en tablas. El grout y la soldadura siguen como formas. Hace falta **Steel
Connections for Revit**: el instalador lo detecta en `Revit 20xx\AddIns\SteelConnections` y, si no
está, el complemento compila sin esta parte y lo dice. Son dos Ctrl+Z (la API de Advance Steel usa su
propia transacción). Si ya hay una placa de acero de Revit en ese lugar no se pone otra.

## Muro con malla electrosoldada

Botón **CadLink → Detalles → Muro con malla**. Elige uno o varios muros de **cualquier material**
(también tabique, que Revit no acepta como anfitrión de una *Fabric Sheet*) y en el cuadro:

- **Malla:** 6x6-10/10, 6x6-8/8, 6x6-6/6, 6x6-4/4 o 4x4-10/10 (alambre y separación de catálogo).
- **Caras:** la exterior o las dos.
- **Aplanado:** roto en diagonal (para el detalle: se ve el tabique, la malla y el aplanado), completo
  o sin aplanado, con su espesor.
- **Isométrico:** una vista 3D nueva solo de ese muro (caja de corte, Realista, detalle fino, el muro
  aislado), mirando a la cara de la malla, y se abre.

La malla y el aplanado siguen la **forma de la cara del muro** (remate inclinado, perfil editado,
puertas y ventanas), y la malla va dentro del aplanado. En el isométrico salen también los
**castillos y cadenas** que tocan el muro. La malla **pasa por encima de los castillos y las cadenas** que confinan el muro (sin cortarse en la orilla del tabique) y **da la vuelta a los castillos de las puntas**: dobla por su cara de fuera y regresa por la de atrás hasta el muro. El aplanado también los cubre, y es un **muro de Revit** delgado de mortero (tipo «CadLink - Aplanado N cm»): selecciónalo y con **Edit Profile** cambias su contorno a mano. La malla sigue siendo sólida y no se edita.

La malla va como sólidos (un cilindro por alambre), medida del
sólido del muro: se ve en 3D y en cortes, pero **no se cuantifica** como armado. Volver a ponerla en
el mismo muro la reemplaza.

## Armar losas: corridas, bayonetas y bastones a L/4

Botón **CadLink → Detalles → Armar losas**. Elige las losas (Floor o Foundation Slab); **cada
losa es un tablero** y se arma por separado, con varillas nativas en los dos sentidos.

- **L/4 es del claro libre**, de paño a paño, y se mide desde el paño. Cada sentido usa su claro.
- **Corridas** de lado a lado; **bayonetas** arriba sobre el apoyo, doblan a 45° y llegan abajo a
  L/4 del paño; **bastones** arriba sobre el apoyo, L/4 hacia el claro. La separación es la de la
  parrilla: corrida y bayoneta se alternan (cada una a 2s) y sobre los apoyos bayoneta y bastón.
- **Cada orilla se mira sola.** Si del otro lado de la trabe hay otra losa a la misma cota, es
  **continua**: la bayoneta y el bastón pasan la trabe y L/4 del claro del vecino, y la corrida llega
  al eje de la trabe. Si no, es **borde**: se mide la trabe o el muro que la losa cubre (su paño
  interior da el claro libre) y las varillas se anclan con pata de 90° en la orilla menos el
  recubrimiento.
- Entre dos losas que se arman juntas, el bastón del apoyo común lo pone **una** sola, para que no
  salga doble. Si las armas por separado, ese bastón sale de los dos lados.
- **Cimentación**: todo al revés (corridas arriba, bayonetas abajo sobre las contratrabes y arriba
  al centro, bastones abajo). Se elige en el cuadro o según la pieza (Foundation Slab = cimentación).
- Las varillas del sentido corto van por fuera; las del largo, por dentro.
- **De dónde sale el armado:** escrito en el cuadro (varilla y separación en X y en Y, bastón,
  recubrimientos) o de la pestaña **Losas** de CadLink: pulsa **Para Revit…** en esa pestaña y,
  en Revit, la losa que lleve el ID del tablero en su **Marca** toma su fila.
- Volver a armar reemplaza el armado de CadLink de esa losa, solo si salió el nuevo.

## Armar por tipo: todas las piezas de un tipo, de un jalón

En Revit el armado se pone eligiendo una pieza ya dibujada. Con cien trabes iguales eso es
elegirla cien veces. El botón **CadLink → Armar por tipo** lo hace **una vez por tipo**, en
**cualquier proyecto** (no hace falta haber importado desde ETABS).

### Cómo se usa

1. En CadLink, hoja **Secciones Concreto**, pulsa **Armado para Revit…**. Guarda un
   `.cadlink-armado.json` con todas las trabes, contratrabes, columnas y dados rectangulares de la
   hoja, con sus varillas, estribos por zonas y bastones.
2. En Revit: **CadLink → Armar por tipo** y abre ese archivo.
3. Sale un renglón por cada **tipo** de columna estructural y de trabe (armazón estructural) que
   tiene piezas en el proyecto: familia, tipo, medidas, cuántas piezas tiene y cuántas son de
   concreto.
4. En **Sección de CadLink** eliges qué fila de la tabla lo arma. Ya viene sugerida la que se
   **llama** como el tipo o, si no, la única que **mide** lo mismo. Solo se ofrecen trabes para
   las trabes y columnas o dados para las columnas.
5. Marca los tipos que quieras (**Marcar todas** / **Desmarcar todas**) y pulsa **Armar**.

**Lo que ya está armado no se toca.** Un tipo que ya tiene piezas armadas sale **sin marcar**
("ya armadas: se dejan como están"); para rehacerlo, márcalo. Cada pieza rehace solo las varillas
que **ella** aloja (su marca de CadLink y ella como anfitrión), así que armar una cadena de desplante
no borra el armado de una contratrabe aunque las dos tengan el mismo comentario. Y el armado viejo
de una pieza se quita solo si salió el nuevo: si Revit no acepta ninguna varilla, se queda el que
tenía y el informe lo dice.

### Qué tipo de armadura de Revit lleva cada varilla

Abajo del cuadro hay una segunda tabla, **"Tipo de armadura de Revit con que se pone cada
varilla"**. Sale sola de las secciones marcadas: un renglón por pieza, uso y diámetro —*Corridas y
laterales #4 de trabes*, *Bastones #5 de trabes*, *Estribos #3 de columnas*…— y en cada uno eliges
el tipo de armadura del proyecto (`VAR #4C TRABES`, `VAR #4C COLUMNAS/CASTILLOS`, `VAR #5C BASTON`,
`VAR #3C ESTRIBOS TRABES/CADENAS`…).

- Ya viene **sugerido** el que mejor se llama: el número de la varilla exacto (el #2 no es el
  #2.5), la palabra de su uso (ESTRIBO, BASTON) y la de su pieza (TRABE/CADENA o
  COLUMNA/CASTILLO). Los de losas, muros, zapatas y grapas quedan al final.
- Lo que elijas **se recuerda** para la próxima vez, en `%LOCALAPPDATA%\CadLink\armaduras-revit.json`.
- *(automático: por diámetro)* hace lo de siempre: el tipo que se llame como la varilla (`#4`) o
  tenga su diámetro, y si no hay, lo crea.

Los botones **Armar** y **Armar por tipo** llevan su propio icono: la sección de una trabe con su
estribo y sus cuatro varillas.

### El despiece en Revit

Abajo del cuadro hay dos casillas, las dos encendidas:

- **Escribir propiedades de tipo.** En el tipo de Revit de cada sección armada se escriben:

  | Propiedad de tipo | Qué lleva | Ejemplo |
  |---|---|---|
  | Código de montaje | Las varillas, como en el rótulo de AutoCAD | `4 vars. #3C` |
  | Nota clave | `CONTRATRABE` en las contratrabes; en lo demás, `CONCRETO` | `CONCRETO` |
  | Modelo | Sus medidas | `15 X 30 CM` |
  | Descripción | El ID de CadLink | `T-04` |
  | Marca de tipo | El elemento | `TRABE`, `CASTILLO`, `COLUMNA`… |
  | Comentarios de tipo | El estribo, como AutoCAD | `Estr. #3C @15 cm` o `Estr. #3C @10-20-10 cm` |

  Las **etiquetas** leen esas propiedades: para cambiar lo que dice el plano se editan las
  propiedades de tipo. Los textos son los mismos del rótulo de AutoCAD (`LineasDeRotulo`).
- **Crear el despiece.** Un **corte por sección** a escala 1:10 (a media longitud en la trabe,
  a media altura en la columna), con las llamadas de sus lechos (`2 vars. #3C`) a la izquierda y
  la **etiqueta** de la pieza debajo, acomodados en renglones en la hoja **"DESPIECE DE
  SECCIONES - CadLink"**. Si no caben, se crea otra hoja. La etiqueta es la de la categoría que
  tenga cargada el proyecto (armazón o pilar estructural); si no hay, el informe lo dice.
  Las llamadas van **como en AutoCAD**: el texto a la izquierda, una espina horizontal 2.5 cm
  debajo de su renglón de varillas y una línea con **flecha rellena** a cada varilla (un segundo
  diámetro en el mismo renglón se escalona). Son líneas de detalle y regiones rellenas del corte;
  si el proyecto no tiene relleno sólido, la flecha sale solo con su contorno. La **etiqueta**
  se mide al crearla y se acomoda centrada, con su borde de arriba a 4 cm del paño de abajo.
  El tamaño de los textos es el del tipo de texto por defecto del proyecto.
  Cada corte lleva sus **cotas**: la base arriba y el peralte a la derecha (a la izquierda van
  las llamadas), amarradas a las caras de la pieza (el número del peralte, a la derecha de su línea); si no se puede, a los planos de referencia
  de la familia. Si Revit da una cota por mala, se deshace y el informe pide acotarla a mano.

**La misma sección para todas las de su medida**: al elegir a mano la sección de un tipo, los
demás tipos de la misma clase y las mismas medidas (todas las 15x30, por ejemplo) toman la misma.
Los que ya elegiste a mano no se tocan.

Todo —armado, propiedades y despiece— va en la misma transacción: un Ctrl+Z.

Cada pieza se arma con **su longitud real**: los estribos por zonas y los bastones se calculan en
Revit con las mismas reglas del alzado de AutoCAD. El reparto de estribos es el **mismo archivo**
(`Estribos.cs`) compilado en el núcleo; los tramos de bastón siguen la regla de
`Bastones.Tramos`, comprobada igual en 16 000 casos.

### De cara a cara de columna

La línea de una trabe suele dibujarse de centro a centro de columna, pero Revit recorta su sólido
en la **cara** de la columna. Antes se armaba con el largo de la línea, así que el estribo de la
punta (a 5 cm del extremo) caía dentro de la columna y Revit avisaba *«La armadura se encuentra
totalmente fuera de su anfitrión»*. Ahora se mide el sólido de la trabe a lo largo de su eje y
se arma el **claro libre**: corridas, bastones y zonas de estribos, como en el alzado.

### Las secciones que Revit no tiene

Al abrir el archivo, *Armar por tipo* compara las secciones de CadLink con los tipos de columna
y de trabe del proyecto (por su Descripción o por sus medidas; la columna vale también girada).
Si falta alguna —una trabe de 50x90, por ejemplo—, pregunta si se crea. El tipo nuevo se
llama `TRABE 50x90` y se hace duplicando un tipo de la familia de concreto que más se usa en el
proyecto, cambiándole `b` y `h`. Si solo una sección mide eso, se le escriben sus propiedades
de tipo y queda emparejada sola. Los tipos sin piezas no salen en la tabla hasta que dibujes
alguna con ellos.

Lo que dice Revit en el informe lleva el **Id** de los elementos que lo causaron: búscalos con
*Gestionar › Consultas › Seleccionar por ID*.

### Corte de sección: un corte nuevo, con su nombre

El botón **Corte de sección** crea solo la vista —no rearma nada— de la sección que pidas:

1. Selecciona en Revit las trabes o columnas que quieres cortar (opcional). Sin selección, sale
   un renglón por cada tipo que ya tiene sección de CadLink, cortado en su primera pieza.
2. Marca el renglón, escribe el nombre del corte (se propone `Corte T-01 - 6.00m` o
   `Corte K-01`) y pulsa **Crear cortes**.
3. Se crea el corte 1:10 con llamadas, etiqueta y cotas, y se abre el primero. Si el nombre ya
   existe se le añade `(2)`, `(3)`…

La sección de cada tipo sale de su **Descripción** (la escribe *Armar por tipo*) o, si no, de
su nombre o medidas. Al crear el corte también deja al día las propiedades de tipo, con el
estribo en *Comentarios de tipo*. Usa el último `.cadlink-armado.json` abierto; solo lo pide si no hay
ninguno.

### Lo que avisa el cuadro (columna Notas)

- **Ámbar**: la sección elegida no mide lo que el tipo de Revit. Se puede armar igual, pero las
  varillas se colocan con las medidas de la sección de CadLink.
- **Gris**: ninguna pieza del tipo es de concreto; Revit no deja armarlas y no se puede marcar.
- *"N ya armadas: se rehacen"*: volver a armar **rehace** el armado de CadLink de esas piezas
  (marca `CadLink|Armado|…`); el puesto a mano no se toca.

Todo va en una sola transacción: **un Ctrl+Z** deshace el armado de todos los tipos. Los
límites son los de la fase 1 (arriba): piezas horizontales o verticales y secciones
rectangulares.

---

## Placas base, cimentación y soldadura: el panel Detalles

Tres botones para lo que va **debajo y entre** las piezas ya modeladas. Funcionan igual que
«Armar por tipo»: las hojas de CadLink describen **tipos** —«la placa PB-1»—, no piezas
colocadas, así que en Revit se **eligen las piezas** y se escoge la fila. La posición, el giro y
la cota salen de la pieza de Revit.

El botón **Conexiones del libro** del mismo panel lee directamente el libro de revisiones de acero (.xlsm) y modela sus conexiones; está descrito en [`conexiones-del-libro.md`](conexiones-del-libro.md).

### Cómo se usa

1. En CadLink, en la hoja **Placa Base**, **Zapatas Aisladas** o **Zapatas Corridas**, pulsa
   **«Para Revit…»**. Se guardan las **tres** hojas en un solo `.cadlink-detalles.json`.
2. En Revit, pestaña **CadLink → Detalles**:
   - **Placas base**: elige las columnas, abre el archivo y escoge la placa.
   - **Cimentación**: elige columnas (zapata aislada) y muros (zapata corrida), abre el archivo
     y escoge la zapata de cada uno. La plantilla se pregunta; por omisión 5 cm.
   - **Conectar vigas**: elige cómo —filete o a momento—, si van los dos extremos o uno, y
     después las vigas. Con «uno» se da clic en cada viga **cerca del extremo** que se conecta;
     cada clic se conecta al momento y Esc termina (Enter no: una selección de un punto no termina con
     Enter). No necesita archivo.
   - **Soldar columnas**: elige las columnas y si va en la base, en la cabeza o en las dos.
   - **Encamisar trabes**: elige las trabes de concreto y si van con **placas corridas** (fondo,
     laterales y, si se pide, arriba; tornillos pasantes en varias filas en los lados y anclas
     al concreto en las placas de abajo y arriba, en tresbolillo) o con **ángulos en las
     esquinas y soleras** rodeando la trabe. Lleva su capa de adhesivo epóxico. La sección y el largo
     se miden de la trabe dibujada, de cara a cara de columna y bajo la losa; las vigas de acero se
     saltan. Volver a encamisar la misma trabe reemplaza el anterior.
   - **Armar muros**: elige todos los muros de concreto a la vez, la varilla y la separación de
     verticales y horizontales, una o dos parrillas y el gancho de las verticales. Se pone un Area
     Reinforcement por muro (verticales = Major, horizontales = Minor), de punta a punta y de la base
     a la corona, con el recubrimiento del muro; recorta solo en puertas y ventanas. Los que no sean
     estructurales de concreto se saltan. Volver a armar reemplaza el de CadLink.

Si ya había piezas elegidas al pulsar el botón, se usan esas; si no, el botón las pide.

### Qué se modela

| Botón | Piezas |
|---|---|
| Placas base | Placa con sus barrenos, anclas con su **codo redondo** y tuerca **con chaflán**, cama de grout y filete de la columna **todo alrededor** |
| Cimentación, columnas | Zapata, dado (rectangular o circular) y plantilla |
| Cimentación, muros | Zapata corrida con su contratrabe o, sin ella, el muro de enrase; y la plantilla |
| Conectar vigas, a una columna | Filete todo alrededor del perfil, **o a momento IR a IR**: placa sobre el patín de arriba y bajo el de abajo, placa de cortante al alma con su hilera de tornillos, y cada placa soldada a la columna. **O a cortante**: solo la placa de cortante. Se eligen ancho, largo, espesor y filete de las placas de patín, y alto, largo, espesor, filete, diámetro y separación de tornillos de la de cortante. La de cortante va **atornillada o soldada** al alma, con su filete todo alrededor |
| Conectar vigas, a concreto | Si la viga llega al **costado** del muro o cabezal: **placa embebida** vertical a paño, con sus anclas hacia dentro, y la viga soldada a ella. Si va **encima** de un muro, cabezal, columna o castillo: **placa de apoyo horizontal** bajo el patín, del ancho del patín más las anclas por fuera, con grout y el patín soldado |
| Soldar columnas | Filete todo alrededor en la base o en la cabeza, sobre lo que tenga: placa, losa, dado o la columna de abajo |

- **Las anclas van donde las pone el detalle de AutoCAD.** CadLink las calcula con las mismas
  cuentas —`AnclasPlacaBase.Construir`, la separación ajustada a la columna K y el alzado de
  `ElevacionPlacaBase.AnclasDeCanto`— y el complemento solo las coloca.
- **La placa es de la columna de ACERO.** Si el dado está modelado como columna de concreto y
  se elige junto con la columna, se salta: antes se llevaba su propia placa en el fondo.
- **Contraplaca**, solo si se marca: una segunda placa al fondo de las anclas, ahogada en el dado,
  con su tuerca abajo. Con ella las anclas van rectas.
- **Las patas de las anclas apuntan al centro de la placa**, para que no se salgan por las caras del
  dado.
- **Los materiales** de CadLink toman la apariencia de render de un concreto, mortero o acero del
  proyecto. Sin eso, en la vista Realista el grout salía negro y parecía un hueco.
- **La placa va sobre el dado o el muro, o embebida.** Sobre el apoyo —lo normal—, el grout se
  apoya en la cara de arriba del concreto que la columna tiene debajo —dado, columna de concreto,
  muro, zapata o losa— y la columna se sube a la cara de la placa (se puede apagar). Embebida, la
  cara de arriba de la placa queda a paño del arranque de la columna.
- **La placa se orienta sola.** Se mide el paño de la columna modelada en sus dos direcciones y se
  compara con el del detalle. Si aun así queda girada, la casilla «Girar 90°» la corrige.
- **El dado termina bajo el grout** si la columna ya tiene placa base de CadLink; si no, en el
  arranque de la columna. La zapata baja desde ahí la **profundidad de desplante** de la tabla,
  que es la misma cuenta del corte de AutoCAD.
- **La zapata corrida de lindero** queda a paño con la cara exterior del muro y crece hacia dentro.
  La **aislada de lindero** se pone centrada y se avisa: desde la columna no se sabe hacia qué
  lado está el vecino.
- **La soldadura sale del contorno de la pieza dibujada**, no de una tabla de perfiles: la cara de
  abajo de la columna o la cara del extremo de la viga, ya recortada en la columna. Por eso sirve
  con OR, IR, canal o cualquier perfil. La sección es el triángulo del filete; si Revit no puede
  armarlo con ese contorno, sale cuadrada y se avisa.

### Placa de apoyo de viga sobre muro o cabezal

El cuadro pregunta **a dónde llega la placa de la viga**: al **muro, cabezal, castillo o columna**
(placa **vertical** en su cara), al **dado o la cimentación** (placa **horizontal** bajo la viga), o que
lo decida CadLink en cada extremo por la geometría.

Se puede elegir directamente el **muro, castillo, cabezal o Floor**: el botón busca las vigas y
columnas de acero que llegan a ese concreto y les pone la placa, solo sobre lo elegido.

En **Placas base** también se pueden elegir **vigas de acero**. En cada extremo que se **apoya** en
concreto —muro, cabezal, columna de concreto o zapata— va la placa con su cara de arriba en el patín
de abajo: la viga no se mueve, el grout llena hasta el concreto y las anclas bajan a él. El patín se
suelda a la placa. La placa **horizontal** va solo donde la viga queda **encima** del concreto (su cara de arriba bajo el patín). Donde el concreto **sube por encima** de la viga —muro, cabezal o columna hasta el nivel de arriba— la viga llega a su **costado**, y el mismo botón le pone la placa **vertical embebida** a paño de su cara, con sus anclas hacia dentro y la viga soldada a ella. Los castillos pueden ser columnas estructurales o arquitectónicas, de cualquier material que no sea acero. Si la viga llega al **costado** del muro o del cabezal, se avisa: eso es la placa
embebida de **Conectar vigas**, que ahora también toma cabezales y columnas de concreto.

### Armar cimentación

Parrilla de abajo y, si se pide, la de arriba, en las dos direcciones y con sus patas. El armado se
**escribe en el cuadro** o se **lee de la hoja de CadLink** (el `.cadlink-detalles.json` ya lleva las
varillas de Zapatas Aisladas y Zapatas Corridas); las zapatas de CadLink toman su fila por su marca.
«Largas» corren a lo largo del lado mayor. Las zapatas pueden estar modeladas como cimentación o como **Floor** (estructural). En zapatas de Revit van **varillas nativas**; en las de
CadLink, que son DirectShape y Revit no acepta como anfitrión de armado, van **como sólidos** que se
ven pero no se cuantifican.

### Armar columnas y trabes escrito en Revit

**Acero** (Columnas y Vigas) y **Armar por tipo** preguntan primero de dónde sale el armado: de la
hoja de CadLink (`.cadlink-armado.json`, como siempre) o **escrito en Revit**. Escrito: se eligen las
piezas de concreto y se escriben recubrimiento, estribo con sus separaciones en extremos (L/4) y al
centro (L/2), y las varillas —arriba, abajo y laterales en trabes; por cara en X y en Y en columnas—,
cada una con su tipo de varilla de Revit. La base y el peralte salen del tipo de cada pieza, así que
un mismo armado se acomoda a tipos de distinto tamaño. Lo coloca el mismo armador que la hoja.

### Los croquis de guía

Cada cuadro trae a la derecha un croquis con una **letra roja** por medida; el renglón que la pide
empieza con la misma letra: «(A) Placas de patín: ancho…». Son esquemas, no a escala.

### Ganchos distintos en los muros

En **Armar muros** se elige el gancho de **arriba (A)** y el de **abajo (B)** de las verticales, cada uno
con su ángulo y su largo en diámetros (por omisión 12d arriba y 40d abajo). CadLink crea el tipo de
gancho «CadLink 90° - 40d» si no existe. Con los dos iguales queda como Area Reinforcement; distintos,
el armado se suelta en varillas, porque el Area Reinforcement solo admite un gancho por capa.

### Cómo se reconocen y se reemplazan

Todo va como **DirectShape**, con su material propio (`CadLink - Acero`, `- Anclas`,
`- Soldadura`, `- Grout`, `- Concreto`, `- Plantilla`). En el `ApplicationDataId` lleva la llave
`CadLink|Placa|<id de la columna>` —o `Zapata`, `Corrida`, `Soldadura|<id>|<extremo>`—, y en
*Comentarios* y *Marca* lo que es. **Volver a poner** una placa en la misma columna **reemplaza**
la anterior; no se encima.

- **El codo del ancla** es un barrido a lo largo de su eje, con el mismo radio que redondea el
  alzado de AutoCAD (`ElevacionPlacaBase.RadioDelDoblez`).
- **La conexión a momento mide la IR de su dibujo**: peralte, patín y espesores salen de las
  aristas del contorno del extremo, no de los parámetros del tipo, que cada familia llama distinto.
  Si el perfil no es una I, se avisa y no se pone.

### Límites

- Los **cartabones** de la placa no se modelan todavía: se avisa cuántos lleva.
- En la conexión a momento, las soldaduras de las placas a los **patines de la viga** y los
  **barrenos** no se modelan; solo las soldaduras a la columna y los tornillos.
- Son DirectShape, **no familias**: no se editan arrastrando ni admiten armado de Revit. Se
  cambian en CadLink y se vuelven a poner.
- Solo **muros rectos** para la zapata corrida y **vigas rectas** para la soldadura.
- La capa de Revit **no se ha ejecutado** en Revit: se compila contra los recortes de
  `tools/prueba-revit-compila`. Lo primero que conviene revisar es la lista de
  `Recortes.Detalles.cs`: `DirectShape`, `CreateBlendGeometry`, `CurveLoop.CreateViaOffset` y
  `BooleanOperationsUtils`.


## Largueros: tornillos en ángulos y contraflambeo

Dos botones en el panel **Largueros**. Ninguno pide archivo de CadLink: los ángulos y los
largueros se miden de lo que Revit dibujó —sus caras planas—, no de los parámetros de la familia,
que cada familia llama distinto y que una forma genérica no tiene.

### Tornillos en ángulos

1. Elige los ángulos: clips de larguero, ménsulas, ángulos de conexión. Pueden estar modelados como
   viga, como placa o pieza de Steel Connections, o como modelo genérico.
2. El cuadro pide el **diámetro** —de 3/8" a 1" en la lista, o escrito en mm— y propone el mayor
   hasta 1/2" que cabe en el ala más angosta. Además: A307 o A325, en qué alas, cuántos por ala (o
   los que quepan), la separación (7.5 cm) y el empotre de las anclas (lo usual del diámetro:
   3 1/4" la de 1/2").

Qué se modela:

- En cada ala los tornillos van en el **gramil usual** (AISC 1-7A: 1 3/4" en un ala de 3"), a lo
  largo del ángulo, con la **distancia mínima al borde** (AISC J3.4) en cada punta, centrados y
  nunca a menos de tres diámetros. Si el diámetro no cabe en el ala, se pone igual y se avisa.
- CadLink prueba una línea por el eje de cada tornillo, detrás del ala y, si ahí no toca nada, por
  dentro. Lo que toca el ala —y lo que sigue pegado a eso— es lo que el tornillo aprieta:
  - **acero o madera**: tornillo pasante, con la cabeza contra el ala, rondana y tuerca del otro
    lado, y el **largo comercial** (al 1/4" de arriba) del agarre más lo de la tabla 7-15 del AISC;
  - **concreto o mampostería**: **ancla**, con rondana y tuerca del lado del ángulo y la barra
    metida en el concreto lo que pide su diámetro; en un muro delgado, lo que cabe dejando 2.5 cm,
    y se avisa.
- De qué es cada pieza sale de su material estructural, luego del nombre de sus materiales
  («Concreto», «Masonry», «Steel», «Madera»…) y, si no dicen nada, de la categoría: muros, losas y
  cimentación cuentan como concreto; vigas, columnas y conexiones, como acero.
- **Dos ángulos espalda con espalda** llevan un solo tornillo que atraviesa los dos.
- Cada tornillo es un DirectShape con su rótulo en *Comentarios*: «tornillo A307 Ø 1/2" × 1 1/4",
  en el ala horizontal de 76 mm de un L 76×76×6.4 mm». La llave es
  `CadLink|TornillosAngulo|<id>|tornillo|<n>` o `…|ancla|<n>`: volver a poner tornillos en el mismo
  ángulo los cambia, y «solo anclas» cambia las anclas sin tocar los tornillos. Así se pueden poner
  tornillos de 1/2" al larguero y anclas de 5/8" al muro.

### Contraflambeo

1. Elige los largueros: montenes, polines, IR o PTR. Conviene elegir toda la cubierta; en una a dos
   aguas también se amarran los dos largueros de la cumbrera.
2. El cuadro pide el **redondo** (1/2" por omisión), cuántas **líneas** por claro, la **altura** en
   el alma y si va **uno por claro** o **corrido**.

Qué se modela:

- Los largueros **paralelos que se enciman** forman un grupo y se ordenan de un alero al otro; cada
  dos seguidos son un claro.
- **Líneas**: en automático, una a la mitad si el claro mide hasta 6 m, dos a los tercios hasta 9 m
  y tres a los cuartos si es más largo. El claro es el largo común del grupo, así las líneas quedan
  derechas de un larguero al otro.
- Cada redondo **atraviesa las almas** con rondana y tuerca en las **dos caras** de cada alma y
  sobresale lo de su rosca. Va a la mitad del peralte o a un cuarto desde arriba o desde abajo,
  corrido lo necesario para que la rondana quepa entre los patines.
- **Uno por claro**: de larguero a larguero, roscado en sus puntas. En un larguero de en medio, el
  que llega y el que sale van en **dos barrenos**, uno arriba del otro a tres diámetros (4 cm con
  1/2"), para que cada uno tenga sus tuercas; en planta se ven en línea.
- **Corrido**: uno solo por línea, que atraviesa todos los largueros seguidos; se corta donde
  cambia la pendiente (la cumbrera) y en un PTR.
- **PTR o cajón**: por dentro no cabe una tuerca, así que el redondo va de cara a cara y se suelda.
- Se avisa si dos largueros seguidos están a más de 3 m (no se les pone), si entre dos hay casi el
  doble que entre los demás (¿falta elegir el de en medio?), si un larguero no llega a la línea, o
  si su alma está acostada y el redondo no la atravesaría.
- La llave es `CadLink|Contraflambeo|<id>,<id>…|<n>`, con los largueros que amarra. Al volver a
  ponerlo se quita lo que CadLink tenía entre **dos o más** de los largueros elegidos; el claro de
  al lado que no se eligió se queda.

### Sin probar

- La capa de Revit (`Detallador.Largueros.cs`) se compila contra los recortes. Lo primero que
  conviene revisar está en `Recortes.Largueros.cs`: `Solid.IntersectWithCurve`,
  `BoundingBoxIntersectsFilter` y `Element.GetMaterialIds`.
- Los cuadros (`ComandoLargueros.cs`) y los croquis no se compilan aquí: piden WPF.
- Las cuentas del núcleo —medir ángulos y largueros, la tornillería, qué aprieta cada tornillo y el
  reparto de los redondos— se prueban en `tools/prueba-revit`, en las secciones «Largueros».


## Contraventeo: tensores de varilla a columnas

Botón **Contraventeo → Tensores a columnas**. Se eligen los tensores ya modelados —redondo liso o
varilla roscada, de muro o de cubierta— y en cada punta se pone su conexión a la columna o la viga
a la que llega. No pide archivo de CadLink.

- **Cada tensor se mide de su geometría**: una varilla recta, redonda y llena, por lo menos 15 veces
  más larga que gruesa. El diámetro se lee del dibujo y se toma el de catálogo si está a menos de
  1 mm. Un ángulo o una solera de contraventeo se saltan.
- **El apoyo**: en cada punta se sigue el eje del tensor hasta 60 cm más allá. La primera columna de
  acero que atraviesa es su apoyo; si no hay, la primera viga. A una columna de concreto no se
  conecta —ahí va un ancla— y se avisa.
- **Placa soldada** (por omisión): placa de 3/8" con barreno, a escuadra con la columna, soldada a
  su cara con filete por las dos caras de la placa. El barreno queda a la distancia justa para que la
  tuerca y la punta no toquen la columna (5 mm libres, redondeado a 5 mm); el ancho y el largo de la
  placa siguen la distancia al borde de la tabla J3.4. Si el tensor llega casi a escuadra con la
  columna, la placa le quedaría de canto: esa punta va por el alma y se avisa.
- **Por el alma**: el tensor atraviesa la placa de la columna que encuentra, que entre los patines
  es el alma. Si detrás no cabe la tuerca, se avisa.
- **Del otro lado de la placa**: rondana biselada asentada en la cara y a escuadra con el tensor (de
  1/4" en su lado delgado; con menos de 3° de inclinación basta una rondana plana, y con más de 60°
  se avisa), tuerca y contratuerca, y la punta roscada que sobresale. La rondana biselada se modela
  de forma genérica, no de un catálogo.
- **Ajustar el largo** (por omisión): se sueltan las puntas del tensor de Revit (sin unión) y se
  alargan o acortan para que termine en su rosca. Si no se puede, la punta roscada va como pieza
  aparte y se avisa.
- La llave es `CadLink|Tensor|<id>|<punta>`, con `…|placa` y `…|soldadura`: volver a conectar una
  punta la cambia entera.

### Sin probar

- `Detallador.Tensores.cs` se compila contra los recortes. Además de lo de Largueros, usa
  `StructuralFramingUtils.DisallowJoinAtEnd` y el cambio de `LocationCurve.Curve`.
- `ComandoTensores.cs` y sus croquis piden WPF y no se compilan aquí.
- Las cuentas del núcleo se prueban en `tools/prueba-revit`, en la sección «Contraventeo».

---

## Piezas sueltas: sin uniones

Al importar desde ETABS, lo que se crea queda suelto al final, en la misma transacción
(el mismo Ctrl+Z lo deshace): las puntas de los muros sin unión (*Disallow Join*) y los
*Join Geometry* separados. **Las puntas de las vigas se quedan unidas**: sueltas, en una esquina o
un cruce cada viga acaba en el eje y la esquina queda mocha. Antes de soltar cada viga se le deja la línea del largo que mide de cara a
cara, para que no crezca hasta el centro de la columna (solo con el botón). Para modelos de antes está el botón
**Entrada → Soltar piezas**: con piezas elegidas suelta esas; sin elegir, todo el modelo.

## Cómo está construido, y por qué

El complemento es el único proyecto de este repositorio que **no se puede compilar sin Revit
instalado**: necesita `RevitAPI.dll`, que viene con el programa, es de Windows y no se puede
redistribuir.

Así que se partió en dos:

```
CadLink.Revit.Nucleo   net8.0, sin dependencias   -> compila y se EJECUTA en cualquier maquina
    · leer el modelo                                 · 167 comprobaciones en tools/prueba-revit
    · inventariar secciones
    · emparejarlas con las familias
    · el plan de que crear y que actualizar
    · el comportamiento del cuadro

CadLink.Revit          net8.0-windows + RevitAPI  -> NO se puede compilar aqui
    · leer el documento y llenar los DTO del nucleo
    · ensenar la ventana
    · llamar a la API para crear las piezas
```

La regla que lo sostiene: **el núcleo no conoce ningún tipo de Revit.** Lo que sabe de Revit
llega como DTO de texto y números que el complemento rellena. `tools/validar.py` §26
comprueba que ningún archivo del núcleo tenga un `using Autodesk.*`, porque si esa frontera
se rompe se pierde la única parte comprobable del complemento y no hay error que lo delate.

Es la misma división que se hizo con `CadLink.Ifc`, y por el mismo motivo.

### Dos consecuencias prácticas de ese reparto

**La forma de un perfil se traduce como texto.** Revit sabe de verdad qué forma tiene un
perfil: `FamilySymbol.GetStructuralSection()` dice si es una I de patín ancho, un HSS
rectangular o un ángulo. El complemento pasa el **nombre** de esa forma como cadena y la
traducción ocurre en el núcleo. Así tiene pruebas, y así no se escribe en el código el nombre
de ningún miembro de un enum que cambia entre versiones de Revit: nombrar uno que no exista
en la versión instalada es un error de compilación, mientras que un texto que no coincide es
como mucho una forma que no se reconoce, y eso ya se sabe tratar.

**Las unidades se convierten en un solo sitio.** Revit trabaja por dentro en **pies
decimales**, siempre, sin importar lo que muestre el proyecto. Todo pasa por `Unidades.cs`, y
el validador comprueba que nadie más convierta. Es el error más fácil de cometer y el más
difícil de ver: un modelo metido en pies como si fueran metros sale con la escala
multiplicada por 3.28, y como todo queda proporcionado, en pantalla parece bien hasta que
alguien acota.

---

## Qué está comprobado y qué no

| Herramienta | Qué cubre | Dónde corre |
|---|---|---|
| `tools/prueba-revit` (`dotnet run`) | **167 comprobaciones**: el archivo de intercambio, el inventario, el emparejador, el mapeo y su archivo, el plan en los dos modos, el emparejamiento de niveles y el comportamiento del cuadro | **Cualquier máquina** |
| `tools/validar.py` §26 | **42 comprobaciones** de la frontera y del empaquetado: que el núcleo no toque la Revit API, que el complemento no entre en la solución principal, que el manifiesto cuadre con las clases, y los errores clásicos que hacen que un complemento no cargue | Cualquier máquina |

Dos bugs los encontraron esas pruebas y no el compilador: `CParallelFlange` —un canal— se
clasificaba como perfil I porque «parallelflange» aparece en los dos nombres, y el
emparejador se resolvió mirando la letra con que Revit prefija cada perfil.

### Sin probar

**Nada de la capa que llama a la Revit API se ha ejecutado nunca.** No hay Revit en el
entorno donde se escribió. Lo que más conviene revisar en la primera prueba:

- Que el complemento **cargue** y aparezca la pestaña.
- Que la **rotación de la sección** quede bien. Se escribe en
  `BuiltInParameter.STRUCTURAL_BEND_DIR_ANGLE`; si las vigas salen giradas, es ahí.
- Que `Wall.Create` y `Floor.Create` acepten los contornos de tus paños. Un paño no plano
  —cosa que pasa en mallas de ETABS— puede ser rechazado.
- Que las **columnas** no salgan giradas 90° en planta. Es el mismo cabo pendiente que en el
  IFC, y está explicado en [`docs/exportar-a-revit.md`](exportar-a-revit.md): el lector
  invierte `T2` y `T3` en las columnas y dos comentarios del repositorio se contradicen.

### Límites conocidos

- **Solo Revit 2025 y 2026** (.NET 8). Para 2024 o anterior hace falta otra compilación.
- **Cinco clases de pieza**: columnas, trabes, diagonales, muros y losas. Es todo lo que un
  modelo de ETABS entrega. Las zapatas y las placas base no llegan por la importación,
  porque el lector no las trae: se ponen aparte con el panel **Detalles** (ver abajo).
- **No se exporta armado** ni cargas ni combinaciones.
- **Los muros cortina y apilados no se ofrecen**: no se pueden crear desde un contorno con un
  espesor, y ofrecerlos sería ofrecer algo que después falla.
- **Las secciones variables** salen con las medidas de un extremo.
- **No se borra nada.** Lo que sobra se informa.
