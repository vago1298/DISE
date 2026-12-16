# MDOC Viento 2020

Programa de escritorio para calcular cargas de viento según el **Manual de Diseño de Obras Civiles de CFE, C.1.4 Diseño por Viento (2020)**. Genera la memoria de cálculo en PDF, HTML y Excel, y envía las cargas a **SAP2000** o **ETABS** con un botón.

## Qué calcula

| Caso | Inciso / tablas del manual |
|---|---|
| Construcción cerrada de planta rectangular: techo plano, a un agua, a dos aguas y a cuatro aguas | 3.5.1, Tablas 3.2 a 3.8 |
| Cubierta de arco circular (nave cilíndrica) | 3.5.4, Tabla 3.11 |
| Techos a dos aguas en claros múltiples | 3.5.3, Tabla 3.9 |
| Techos dentados en sierra | 3.5.3, Tabla 3.10 |
| Techos aislados: un agua, dos aguas e invertidos | 3.5.5, Tablas 3.12 a 3.15 |
| Techos y toldos en voladizo | 3.5.7, Tabla 3.17 |
| Letreros y muros aislados | 3.5.8, Tablas 3.18 |
| Silos y tanques cilíndricos | 3.5.9, Tabla 3.19 |
| Edificios altos (Tipo 2): factor de respuesta de ráfaga FRR y fuerzas Feq por nivel | Inciso 4 |
| Estados límite de servicio (distorsiones y desplazamiento lateral) | Apéndice 4B, Tabla B.3 |

En cada caso se calculan:

* la velocidad de diseño VD, el factor G y la presión dinámica de base qz, con la memoria paso a paso y la referencia al manual;
* las presiones de la **estructura principal** por zonas;
* en construcciones cerradas, también las presiones **por marco** y por **columna de testero** (como las Tablas E.6.1 a E.6.5), las de **elementos secundarios** (largueros, montantes) y las de **recubrimientos y anclajes** (KL de la Tabla 3.6, Kra = 1.5 y límite KL·Cpe ≥ −3.0);
* la presión interior con permeabilidad (Tabla 3.8a), abertura dominante (Tabla 3.8b, calculada para cada dirección) o valores propios.

Incluye la base de velocidades regionales de 176 ciudades (Apéndice 4C).

## Validación

Las pruebas automáticas (`tests/`) comparan los resultados con los ejemplos de aplicación del manual:

* **Ejemplo 5**, edificio de 61 niveles en Mérida (pp. 259–331): FRR = 2.256 y fuerzas Feq de la Tabla E.5.1.
* **Ejemplo 6**, nave industrial a dos aguas en San José del Cabo (pp. 332–374): Tablas E.6.1 a E.6.5, largueros y recubrimientos (E.6.9, E.6.10).
* **Ejemplo 7**, nave con cubierta cilíndrica en Campeche (pp. 375–392): Tablas E.7.1 a E.7.3.

Las diferencias son menores a 0.5 %. En el ejemplo 7, el manual redondea (b/d)^0.25 a 1.11 y la diferencia en la cubierta llega a 2 % de qz. Los tres ejemplos se pueden abrir desde el menú **Ejemplos del manual**.

```
python -m pytest tests
```

## Instalación (Windows)

### Con el instalador (recomendado)

1. Doble clic en **`MDOC_Viento_2020_Instalador_<versión>.bat`**. Si Windows muestra «Windows protegió su PC», elija *Más información → Ejecutar de todas formas* (el instalador no está firmado).
2. Acepte el mensaje de instalación. El programa se instala para su usuario en `%LOCALAPPDATA%\Programs\MDOC Viento 2020`, sin permisos de administrador.
3. Si no tiene Python 3.10 o posterior, el instalador ofrece descargar e instalar Python 3.12 desde python.org (necesita internet). También instala `comtypes` para la conexión con SAP2000/ETABS.
4. Crea accesos directos en el Escritorio y en el menú Inicio, y registra el programa en *Configuración → Aplicaciones* para desinstalarlo desde ahí (o con «Desinstalar MDOC Viento 2020» del menú Inicio). Desinstalar no borra sus proyectos de `Documentos`.

Para actualizar, ejecute el instalador de la versión nueva: reemplaza los archivos del programa y conserva sus proyectos.

Para generar el instalador (en cualquier sistema, solo con Python):
```
python instalador/construir_instalador.py dist
```

### Manual

1. Instale **Python 3.10 o posterior** desde <https://www.python.org/downloads/> y marque *Add Python to PATH*.
2. Solo para enviar cargas a SAP2000/ETABS, instale `comtypes`:
   ```
   pip install comtypes
   ```
3. Doble clic en **`Iniciar_MDOC_Viento.bat`** (o en `MDOC_Viento.pyw`).

El programa abre su propia ventana con Microsoft Edge o Google Chrome en modo aplicación (sin barra de direcciones). Funciona sin internet. Todos los cálculos se hacen en su computadora. El servidor interno solo acepta conexiones de la misma máquina (127.0.0.1).

Los reportes se guardan en `Documentos\MDOC Viento 2020`.

### Crear un ejecutable (.exe)

```
pip install pyinstaller
pyinstaller --noconsole --name "MDOC Viento 2020" --add-data "app\web;app\web" MDOC_Viento.pyw
```

El ejecutable queda en `dist\MDOC Viento 2020\`.

## Uso

1. **Tipo de estructura**: elija el caso.
2. **Sitio y viento**: escriba la ciudad. Se llenan VR (según el grupo A/B/C), la altitud y la temperatura, y puede corregirlos. También se capturan la categoría de terreno y la topografía (sitios expuestos con las ecs. 2.6 a 2.8).
3. **Geometría y datos**: dimensiones, direcciones de viento, presión interior y áreas tributarias. Con área 0 se usa KA = 1.
4. **▶ Calcular**: muestra la memoria, las tablas por grupo (estructura principal, secundarios, recubrimientos) y los diagramas.
5. **Reporte**: PDF, HTML (para imprimir desde el navegador) o Excel.
6. **SAP2000 / ETABS**: envía las cargas al modelo abierto.

Los proyectos se guardan como archivos `.mdocv.json` (botones Guardar y Abrir).

## Envío de cargas a SAP2000 / ETABS

Con el modelo abierto en SAP2000 (v20 o posterior) o ETABS (v18 o posterior), presione **Enviar cargas**. El programa:

1. se conecta al programa abierto mediante la API de CSI (OAPI);
2. fija las unidades a N, m, °C;
3. crea un patrón de carga tipo *Wind* por cada combinación de dirección, caso de techo y Cpi (por ejemplo `W0_T1_I1`);
4. lee la geometría y aplica las cargas:
   * **modo áreas**: a cada área (muro, losa o cubierta) le calcula la presión en su centroide, según la superficie (barlovento, sotavento, lateral o cubierta) y la zona en que cae, y la asigna como carga uniforme en ejes **globales** (componentes −pz·n̂). Así no importa cómo estén orientados los ejes locales de las áreas;
   * **modo marcos**: asigna cargas distribuidas (pz × ancho tributario) a las columnas perimetrales y a las vigas de cubierta de los marcos. El ancho tributario se calcula con la separación real de los marcos del modelo;
   * **análisis dinámico**: reparte la fuerza Feq de cada nivel entre los nudos de ese nivel.

**Orientación**: el origen del cálculo es la esquina mínima del modelo. Elija si el eje x del cálculo (claro, perpendicular a la cumbrera) corresponde al eje global X o Y.

**Recomendación**: si los recubrimientos no están modelados, dibuje áreas con sección *None* (SAP2000) o *Null* (ETABS) en muros y cubierta. Esos programas distribuyen la carga a las vigas y columnas, y así puede usar el modo áreas.

Si la computadora con SAP2000 no puede ejecutar la interfaz, use **Generar script de Python**. Crea un archivo `.py` que hace el envío con los datos del proyecto.

Al terminar, revise en SAP2000/ETABS las cargas asignadas (*Display > Show Load Assigns*) y las resultantes que reporta el programa.

## Estructura del código

```
MDOC_Viento.pyw          lanzador de la aplicación
app/servidor.py          servidor local y API de la interfaz
app/formularios.py       definición de los formularios por caso
app/web/                 interfaz (HTML, CSS, JavaScript)
viento/tablas.py         tablas del manual con su página
viento/velocidad.py      VR, Frz, FT, G, qz
viento/coeficientes.py   Cpe, Cpi, KA, KL, Kr
viento/casos/            edificio cerrado, arco, claros múltiples, sierra, aislados, voladizo, letreros, silos
viento/dinamico.py       FRR y fuerzas equivalentes (inciso 4)
viento/deformaciones.py  Tabla B.3
viento/csi.py            exportación a SAP2000/ETABS
viento/reportes/         PDF, HTML, Excel y diagramas
tests/                   validación contra los ejemplos del manual
```

El motor de cálculo solo usa la biblioteca estándar de Python. `comtypes` es necesario solo para la conexión con SAP2000/ETABS.

## Novedades de la versión 1.7.1
- **Logo de la empresa en el PDF:** sale junto al título de la primera hoja y en el encabezado de las demás. Por omisión es el logo GP. En el paso 8 «Reporte» puedes cargar tu propio logo (PNG o JPG), volver al logo GP o quitarlo. El logo se guarda en Documentos\MDOC Viento 2020 y se usa en todos los reportes.
- El generador de PDF acepta imágenes PNG además de JPG.

## Novedades de la versión 1.7.0
- **Nueva memoria en PDF con figuras explicadas** (formato del ejemplo del usuario): encabezado con proyecto y etiqueta de qh; tarjetas con qh, succión máxima, cortante basal y número de patrones; 1. parámetros en rejilla; 2. ecuaciones con los resultados en recuadros; figuras W1 perfil de qz por categoría, W2 presiones por dirección, W3 planta con zonas y marcos, W4 fuerzas resultantes por patrón, W5 trayectoria de cargas (levantamiento y carga lateral), W6 parte de viento de cada combinación; 9. resumen de patrones con nombres de ETABS; 10. tablas de detalle. Cada figura lleva su recuadro «Explicación». Pie «Página X de N».

## Novedades de la versión 1.6.12
- Mismo formato de nombres para todos los tipos de construcción, en la vista 3D, en el paso 9 y en SAP2000/ETABS: techo aislado y voladizo V00-CUB1, V00-CUB2…; letrero y silo V00; edificio alto V00, V90… (vórtices V90-VORT); claros múltiples y sierra (sólo 3D) V00-ZONAS. Las combinaciones siguen el mismo formato (V00 FALLA CASO 1, ESTABILIDAD V00 CASO 1, SERVICIO V00 CASO 1).

## Novedades de la versión 1.6.11
- La vista 3D y la lista de patrones del paso 9 muestran los mismos nombres que se crean en SAP2000/ETABS (V00-CUB1, V90-CUB1-CPI-0.10…). Si en el paso 9 eliges los nombres W0_T1_I1, también cambian ahí.

## Novedades de la versión 1.6.10
- **Corrección: combinaciones sin el viento.** ETABS rechazaba el renglón del viento cuando no existía el caso de carga con el nombre del patrón. Ahora el programa crea ese caso (Linear Static con su patrón), vuelve a agregar el renglón y al final revisa cada combinación. Si alguna queda incompleta, la lista en el registro. Las combinaciones que ya estaban sin viento se completan (no se duplican).
- El registro avisa si SAP2000/ETABS rechaza alguna asignación de carga o algún patrón.

## Novedades de la versión 1.6.9
- **Barras: una sola carga distribuida uniforme en toda la barra** (de 0 a 1), ya no tramos con valores distintos. Puedes usar la w mayor a lo largo de la barra (conservador, por omisión) o el promedio (misma fuerza total).
- **Patrones de viento con tu formato:** V00, V90-CUB1, V90-CUB2. Se agrega «-CPI-0.20» o «-CPI+0.00» sólo si la dirección tiene dos presiones interiores. Los patrones anteriores W0_T1_I1… y las combinaciones que los usaban se borran y se crean de nuevo con el nombre nuevo. Si un patrón con el mismo nombre ya existe, se le quitan sus cargas anteriores antes de asignar las nuevas.

## Novedades de la versión 1.6.8
- **Barras: toda la carga en el eje local 2, sin descomponer.** El signo se toma según hacia dónde apunte el eje 2. En una columna de esquina, la carga del otro muro (testero) es perpendicular al eje 2: esa va completa en el eje 3, sin repartirse. Si una barra tiene la carga a más de 10° de sus ejes, el registro la lista para que revises su ángulo de giro.

## Novedades de la versión 1.6.7
- **Guardar y Guardar como…:** «Guardar como…» (Ctrl+Shift+S) abre la ventana de Windows para elegir nombre y carpeta. «Guardar» (Ctrl+S) sobrescribe ese mismo archivo, sin crear copias «(1)», «(2)». Si el proyecto todavía no tiene archivo, se guarda como «nombre».mdocv.json en Documentos\MDOC Viento 2020, y el mismo nombre sobrescribe el mismo archivo. Si cambias el nombre del proyecto, «Guardar» crea el archivo con el nombre nuevo en la misma carpeta.
- «Abrir» usa la ventana de Windows y recuerda el archivo, así que «Guardar» guarda sobre él.

## Novedades de la versión 1.6.6
- **Sólo a los elementos seleccionados:** en el paso 9, la casilla «Sólo a los elementos que seleccione» asigna el viento únicamente a las áreas, barras o nudos seleccionados en SAP2000/ETABS. La geometría completa se sigue usando para las zonas y los anchos tributarios.
- **Cargas en ejes locales:** el programa lee los ejes locales de cada elemento (GetTransformationMatrix). Cada área recibe una sola presión en su eje local 3 y cada barra la carga completa en su eje 2 (desde la 1.6.8). Si el eje 3 de un área apunta hacia adentro, cambia el signo para que el sentido sea correcto, y lo indica en el registro. La fuerza total es la misma que en ejes globales.

## Novedades de la versión 1.6.5
- Si el modelo ya tiene combinaciones con nombres de fórmula creadas por una versión anterior («0.9 CM + 1.1 W0_T1_I1», «1.1 CM + 1.1 CVI + 1.1 W0_T1_I1»…), al enviar las cargas se borran y se crean de nuevo con nombres como «V00 FALLA CASO 1 CPI -0.20», «ESTABILIDAD V00 CASO 1 CPI -0.20» y «SERVICIO V00 CASO 1 CPI -0.20». Tus combinaciones con otros nombres no se tocan.

## Novedades de la versión 1.6.4
- Las combinaciones que crea el programa en SAP2000/ETABS llevan nombres como «V90 FALLA CASO 1 CPI -0.20», «ESTABILIDAD V90 CASO 1 CPI -0.20», «SERVICIO V90 CASO 1 CPI -0.20» y «SERVICIO GRAVEDAD» (CASO y CPI sólo cuando la dirección tiene dos). Si ya tienes una con el mismo nombre y otro viento, la nueva termina en «MDOC». Opción para usar nombres con la fórmula.

## Novedades de la versión 1.6.3
- **Presión interior explicada con dibujos:** cada caso de la Tabla 3.8(a) es una tarjeta con su planta (muros con huecos en línea punteada, viento, interior inflado o succionado), una explicación sencilla y su Cpi. La abertura dominante tiene su dibujo, qué es r con un ejemplo y la Tabla 3.8(b) resumida.

## Novedades de la versión 1.6.2
- **Combinaciones de carga automáticas en SAP2000 / ETABS** (paso 9): al enviar las cargas (o en el script .py) el programa crea, para cada patrón de viento de todas las direcciones (0°, 90°, 180°, 270°), casos de techo y Cpi: 1.1 CM + 1.1 CVI + 1.1 W (falla), 0.9 CM + 1.1 W (estabilidad) y CM + CVI + W (servicio); además 1.3 CM + 1.5 CVM (grupo A: 1.5/1.7), CM + CVM y las envolventes «ENV DISEÑO» y «ENV SERVICIO» con todas las combinaciones del modelo.
- Encuentra solo la carga muerta (patrones Dead y Super Dead), la viva máxima (CVM, VIVA MAX…) y la instantánea (CVI, VIVA INST…), o se capturan sus nombres. Con «Sólo las que falten» no duplica las combinaciones que ya tienes.

## Novedades de la versión 1.6.1
- **Cabaña tipo A con testeros abiertos:** nueva opción «Testeros: ¿cerrados o abiertos?» (cerrados, los dos abiertos, sólo el frente o sólo el fondo). El testero abierto no lleva carga y la presión interior sale de la Tabla 3.8: los dos abiertos → caso 2a (−0.10, +0.20) con viento sobre un testero y caso 2b (−0.30) con viento sobre los faldones; uno abierto → abertura dominante r ≥ 6 (Cpi = Cpe en la abertura). El 3D dibuja el testero abierto sólo con su contorno y el diagrama lo marca «abierto».

## Novedades de la versión 1.6.0
- **Nuevo caso «Cabaña tipo A»:** techo a dos aguas que llega hasta el piso, testeros triangulares y piso sobre pilotes. Se capturan la base, la profundidad, la altura de la punta, la altura del piso, las crujías (marcos «A») y los pilotes por eje.
- Se analiza como construcción cerrada a dos aguas sin muros en los costados; con γ ≥ 45° el faldón de barlovento usa Cpe = 0.8 sen γ (Tabla 3.4(a)). Las alturas z se miden desde el terreno.
- Tabla nueva «Fuerzas de viento en la base y en los pilotes»: Fx, Fy, levantamiento, momento de volteo, cortante por pilote y compresión/tensión máximas (cabezal rígido, sólo viento).
- Vista 3D de la cabaña: faldones, testeros triangulares con parteluces, marcos «A», largueros, tirantes y tapanco, piso de madera, terraza con barandal y pilotes. Diagramas con el triángulo sobre pilotes.

## Novedades de la versión 1.5.4
- **Instalador para Windows:** un solo archivo `MDOC_Viento_2020_Instalador_1.5.4.bat` que instala el programa (y Python si falta), crea los accesos directos y lo registra en «Aplicaciones» para desinstalarlo.
- **Los textos de la vista 3D ya no traspasan los muros:** al girar, los valores que quedan detrás de un muro o de la cubierta se ocultan (en modo «Transparente» se ven todos).
- **w en cada columna:** la vista 3D muestra la carga lineal de cada columna de muro; las de orilla (medio ancho tributario, carga menor) tienen prioridad para que siempre aparezcan.
- Se quitó la marca «orilla ½» de la vista 3D y de su tabla fija; la columna «Ancho trib.» ya muestra el ancho real.
- Corrección: en las columnas de esquina, la fila del testero muestra su propio ancho tributario (antes repetía el del muro largo).
- Con crujías desiguales la carga lineal de cada columna cambia: w = pz × ancho tributario (p. ej. 8, 12, 12, 8 m → 4, 10, 12, 10, 4 m de ancho).

## Novedades de la versión 1.5.3
- **Crujías desiguales:** debajo de «Número de crujías» en Y y en X aparece una casilla por crujía con su ancho (iguales por omisión). Cámbialas si no son todas iguales; el programa muestra la suma contra la longitud, con los botones «Igualar» y «Ajustar la última». Las posiciones de los ejes se calculan solas.
- **Orillas con medio ancho tributario:** las tablas de columnas de muros y de largueros de cubierta tienen la columna «Ubicación» (orilla: ½ ancho tributario / intermedia), los marcos de extremo dicen «orilla, ½ ancho», y en la vista 3D la tabla fija muestra el ancho tributario de cada elemento con la marca «orilla ½» (también en las etiquetas de los largueros de cubierta).

## Novedades de la versión 1.5.2
- **Vista 3D, valores fijos:** las etiquetas de w de los largueros se eligen una vez al dibujar el patrón y ya no aparecen ni desaparecen al girar. Debajo del visor hay una tabla fija «Cargas lineales del patrón» con la w de cada larguero de cubierta (LC), larguero de muro (LM) y columna (C) con su posición.
- **Todo en kgf/m:** al pedir la carga de los muros en columnas (o en largueros de muro), los largueros de cubierta también reciben su carga lineal (tabla «Cargas en largueros de cubierta» y flechas w en el 3D) y la cubierta ya no se muestra en kgf/m². La separación de largueros de cubierta queda siempre visible.

## Novedades de la versión 1.5.1
- **Vista 3D:** con la cubierta cargada en largueros, cada larguero de cubierta muestra su w (kgf/m) o su rango cuando cambia a lo largo del larguero (casilla «w en cada larguero de cubierta»). Las etiquetas que se enciman se omiten; acerca la vista para ver todas.
- **Diagramas:** debajo del corte se acota la longitud de cada zona de presión de la cubierta y de los muros laterales (longitud, presión y rango desde barlovento) y la altura de los muros. En arco, la longitud de cada zona; en techo aislado, el rango y la longitud.

## Novedades de la versión 1.5.0
- **Tipo de marco** (paso 3, recuadro «Estructura de la nave»): armadura triangular, armadura de cuerdas paralelas o marco rígido de perfil laminado, con tarjetas como eGsteel3D. Peralte de la armadura en el apoyo, diagonales estándar o invertidas, montantes en cada larguero.
- **Columna central** automática en naves anchas (claro ≥ 30 m, configurable) o forzada, con su zapata.
- **Perfiles por elemento**: columnas, columna central, vigas, cuerdas, montantes, diagonales, largueros de cubierta y de muro, columnas de testero, vigas perimetrales, contraventeos, tensores y tornapuntas. Series CF (montén), 2CF en cajón, 2CF espalda con espalda, U, W, LI, 2 LI, OR y barra redonda (catálogo en `viento/perfiles.py`). El 3D dibuja la forma real de cada perfil (labios del CF incluidos).
- **Vista 3D**: aberturas (portones de cortina, ventanas, celosías, vanos, puertas y la abertura dominante), muro de block, piso, dados y zapatas, clips de los largueros, tensores, tornapuntas, contraventeos y **cotas** (claro, longitud, crujía, alturas, pendiente). Los largueros de muro se interrumpen en las aberturas.
- **Detalles 3D de conexiones**: placa base, base de la columna central, rodilla, cumbrera, armadura a columna (atiesadores y placas de conexión), nudo de armadura con cartabón, larguero CF con clip, tornillos y lámina trapezoidal con pijas, tornapunta, tensores, larguero de muro a columna y contraventeo, cada pieza rotulada con su perfil.
- **Planos 2D** (menú «Planos»): planta de cubierta con ejes, marco tipo acotado (montantes y diagonales numerados con su longitud), elevación lateral y testero, con el cuadro de perfiles; se guardan en SVG y en DXF para AutoCAD.
- **Mapas de isotacas** en «Sitio y viento» según el grupo y el criterio (T = 10, 50, 200 años; óptimo Q = 5 y 15) y el mapa de tornados.
- **Canalones y bajantes** (menú «Canalones»): gasto con el método racional, capacidad del canalón (Manning) y del bajante, número y separación de bajantes, lista de materiales y dibujo en planta y en sección.

## Novedades de la versión 1.4.7
- **Vigas perimetrales principales:** en «Carga de viento en la cubierta» (construcción cerrada y arco) se elige «Vigas principales en el perímetro y largueros apoyados encima». La vista 3D dibuja las vigas perimetrales de los aleros con sección de viga principal y los largueros encima; en la exportación a SAP2000/ETABS (modo largueros), cuando en la misma línea del alero hay una viga y un larguero encima, la viga no recibe carga directa (la recibe de los largueros).
- **Vista 3D sin doble carga:** con la cubierta cargada en largueros, la cubierta ya no se pinta con presión (queda en gris) y sólo se ven las flechas w en los largueros; igual en los muros cuando la carga va a columnas o largueros de muro. Los largueros de muro de la vista 3D ahora siguen la separación capturada y muestran su w.
- **Figuras en la hoja «Sitio y viento»:** debajo de «Categoría de terreno» va la figura R1–R4 y debajo de «Topografía local» la figura T1–T5 (tomadas de tus hojas de Excel). Las opciones de topografía indican T2 (protegido), T3 (normal) y T5 (expuesto).

## Novedades de la versión 1.4.6
- **KL en esquinas para largueros de muro:** la tabla «Cargas en largueros de muro» aplica los factores de presión local de la Tabla 3.6 (Fig 3.4): MLA1/MLA2 (h/D ≤ 1) o MLA3/MLA4/MLA5 (h/D > 1) en las franjas de 0.5 a0 y a0 junto a la esquina de barlovento de los muros laterales, y MBA1 en barlovento, con KL·Cpe ≥ −3.0. Si el área tributaria del larguero excede Af, la nota indica en qué longitud actúa KL.
- **Muros que reciben viento:** en «Direcciones, muros con viento y presión interior» se desmarcan los muros que tienen un vecino pegado. Esos muros llevan Cpe = 0 (sólo presión interior) en la tabla principal, marcos, testeros, columnas, largueros de muro, diagramas, vista 3D y exportación a SAP2000/ETABS. Construcción cerrada y arco. El programa avisa que el manual no reduce el viento por vecinos.

## Novedades de la versión 1.4.5
- **Largueros de muro:** en el recuadro azul «Crujías, columnas y largueros de muro» se captura el número de largueros de cada muro (entre el piso y el alero) o su separación vertical. «Carga del viento en los muros» tiene ahora cuatro opciones: presión (kgf/m²), columnas, largueros de muro, o columnas y largueros (kgf/m).
- Nueva tabla «Cargas en largueros de muro»: w = pz × ancho tributario vertical para cada larguero, en muros largos y testeros (en el testero siguen hasta la cubierta), con los tramos de la Tabla 3.3 en muros laterales. Disponible en construcción cerrada, arco, claros múltiples y dientes de sierra.

## Novedades de la versión 1.4.4
- El grupo **«Crujías y columnas»** se movió arriba del formulario (paso 3), justo después de las dimensiones, resaltado en azul, y todos sus campos se muestran siempre (también peralte y patín de las columnas).
- La barra lateral muestra la versión instalada (debajo de «MDOC Viento»).

## Novedades de la versión 1.4.3
- El grupo **«Crujías y columnas: carga del viento de los muros en kgf/m»** (paso 3, al final del formulario) ahora siempre está visible: número de crujías en Y y en X, ancho de cada crujía o posiciones de ejes para crujías desiguales, y el plano «Así quedan tus crujías y columnas».
- Al capturar el número de crujías o los ejes, la carga de los muros cambia sola a «Carga lineal en cada columna (kgf/m)».
- Claros múltiples y dientes de sierra: nueva tabla «Cargas en columnas de muros» (w = pz × ancho de crujía en los muros a y s).

## Novedades de la versión 1.4.2

* Las columnas se definen por **crujías**: «Número de crujías en Y» (entre marcos, a lo largo de los muros longitudinales) y «Número de crujías en X» (testeros). Ejes de columnas = crujías + 1. También «Ancho de crujía» o, para crujías desiguales, las posiciones de todos los ejes. El cuadro «Así quedan tus crujías y columnas» muestra la planta, el ancho de cada crujía y los ejes.

## Novedades de la versión 1.4.1

* «Columnas de muros»: ahora se captura el **número de columnas** de cada muro longitudinal (eje Y) y de cada testero (eje X), contando las esquinas; por ejemplo 5 en Y y 3 en X. Prioridad: posiciones exactas (2 o más valores) → número de columnas → separación. Un solo valor en «posiciones» se toma como separación y se avisa.
* Debajo de los datos aparece «Así quedan tus columnas»: planta con las columnas y sus posiciones, que se actualiza al escribir.

## Novedades de la versión 1.4

* **Largueros también en cubiertas de arco y techos aislados** (un agua, dos aguas, invertido): tabla «Cargas en largueros» con w = p × ancho tributario por larguero (en el arco la separación se mide sobre el arco y la normal sigue la curvatura; en techos aislados se usa la presión neta pn de las Tablas 3.12 a 3.14).
* **Muros → columnas** (construcción cerrada y nave de arco): «Columnas de muros: datos de tus columnas» pide la separación o las posiciones de las columnas de los muros longitudinales (ejes de marcos/arcos) y de los testeros, y el peralte y ancho de patín (para la vista 3D). Tabla «Cargas en columnas de muros» con cada columna (A, B en muros longitudinales; T, U en testeros), altura, ancho y área tributarios, superficie (barlovento, sotavento o lateral), Cpe ponderado, KA y w = pz × ancho tributario. Las columnas de esquina reciben la carga de los dos muros.
* SAP2000/ETABS: se elige por separado a dónde va la carga de los **muros** (áreas o columnas) y de la **cubierta** (áreas, largueros o vigas de marcos). En columnas la presión se promedia en el ancho tributario y varía con la altura en barlovento.
* Vista 3D: cargas lineales en largueros y columnas con sus valores extremos.

## Novedades de la versión 1.3

* Construcción cerrada, «Carga de viento en la cubierta»: elige entre **presión en la cubierta (kgf/m²)** o **carga lineal directa en los largueros (kgf/m)**. Con largueros se captura su separación sobre la pendiente y el programa:
  * agrega la tabla «Cargas en largueros de cubierta» con cada larguero (L1, L2, …), su posición x, ancho tributario, Cpe, KA y w = pz × ancho tributario para cada Cpi y caso de techo; con θ = 90°/270° da w por tramo a lo largo del larguero;
  * muestra en la tabla de elementos secundarios, para la cubierta, pz → w;
  * dibuja en la vista 3D los largueros a esa separación con su carga lineal (flechas y valores mínimo y máximo);
  * exporta a SAP2000/ETABS en el modo «Largueros»: carga distribuida en las barras paralelas a la cumbrera sobre la cubierta (ancho tributario medido entre largueros vecinos) y los muros como presión de área; las áreas de cubierta no se cargan para no duplicar.
* KA de los largueros con su área tributaria (A trib. de largueros de cubierta, o separación × separación de marcos).

## Novedades de la versión 1.2

* Las direcciones de análisis son por defecto θ = 0°, 90°, 180° y 270° (diagramas, tablas, vista 3D y patrones para SAP2000/ETABS). Se pueden desactivar con los botones de «Direcciones de análisis».
* Icono propio del programa (`icono.ico`, `app/web/icono.svg`). El programa crea un acceso directo «MDOC Viento 2020» en el escritorio de Windows la primera vez; también con `Crear_acceso_directo.bat`.
* Techo aislado: selector con figura para un agua, dos aguas o invertido, y las cuatro direcciones (antes solo 0°, 180° y 90°). Con θ = 0° el viento llega por el borde alto, como en la Fig 3.12(a).
* Selector de ciudades con las 176 ciudades del Apéndice 4C, búsqueda sin acentos y datos de cada una; se corrigieron nombres mal escritos.
* Figuras del manual en la pantalla de cada caso (clic para ampliar), en «Sitio y viento» (Figs 2.7 y 2.8) y en los reportes PDF y HTML.
* Claros múltiples: diagrama y vista 3D para θ = 180° con las letras invertidas (Fig 3.9).

## Novedades de la versión 1.1

* **Vista 3D** (pestaña 6): envolvente coloreada con la presión de cada patrón de carga (la misma función que se usa para enviar cargas a SAP2000/ETABS), flechas de presión, estructura de acero esquemática (marcos, largueros, contraventeos) y detalles 3D de conexiones típicas: placa base con anclas, rodilla columna–viga con cartela y placa de extremo, empalme de cumbrera y empotre de voladizo. Visor WebGL propio, sin bibliotecas externas. Botón PNG para guardar la imagen.
* **Unidades seleccionables** (barra superior): por defecto kgf/m² para presiones, kgf/m para cargas lineales por marco y kgf para fuerzas. También tf, kgf/cm², SI (Pa, kN) e inglés (psf, kip), o una combinación propia, con una unidad secundaria opcional entre paréntesis. Se aplican a resultados, diagramas, vista 3D, PDF, HTML y Excel.
* **Vórtices periódicos** (inciso 4.9): V'D(H), Vcrit, criterio 0.8Vcrit, YF,máx, fuerzas Fw(z) por nivel y patrón exportable de fuerzas transversales; revisión de la ec. 4.56.
* **Galopeo** (inciso 4.10 y Apéndice 4B.1.1, Tabla B.1) y **divergencia torsional** de letreros (4B.1.4).
* **Aceleraciones y desplazamientos de edificios altos** (Apéndice 4B.2.2, procedimiento 1, Tabla B.4), validado con la Tabla E.5.19 del ejemplo 5.
* **Cambio gradual de rugosidad** (Comentarios 2.3.1, ecs. 2.14 y 2.15), validado con el ejemplo de aplicación 2.
* **Criterio de diseño óptimo** (inciso 2.2.2): VRO con Q = 15 (grupo A) o Q = 5 (grupo B); los recubrimientos conservan el periodo de retorno fijo.
* **Diagramas de zonas** para techos aislados (con zonas KL de la Tabla 3.15), voladizos (zonas interior y extremas), letreros (θ = 0°, 45° y 90°), claros múltiples y dientes de sierra.
* **Ciudades corregidas**: Metepec Q15 = 152.99 km/h (error de captura del Excel). El manual imprime altitudes imposibles para Manzanillo, Villahermosa, Cd. Santa Catarina y Xico; el programa usa una altitud corregida y lo indica en pantalla.

## Alcance y limitaciones

* La estructura y las conexiones de la vista 3D son esquemáticas: el manual de viento no cubre el diseño de elementos ni de conexiones (use AISC 360 / IMCA con las fuerzas de su análisis).
* El aleteo (flutter) y la inestabilidad por efecto de grupo requieren túnel de viento según el manual (inciso 4.10); el programa solo lo advierte.
* La exportación a SAP2000/ETABS se probó con un modelo simulado de la API; pruébela primero en un modelo de prueba.
* Es una herramienta de apoyo. El ingeniero responsable debe revisar los datos, las hipótesis y los resultados.
