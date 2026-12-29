# Memorias de cálculo y MDOC Viento en CadLink

CadLink tiene ahora tres pestañas nuevas, las primeras de la tira:

- **Memorias de cálculo**: arma la memoria con las hojas de cálculo de la empresa, la muestra mientras se trabaja en Excel y la exporta a Word (editable) y a Excel.
- **Hojas de cálculo**: las 9 hojas de la empresa, para calcular desde CadLink. Eliges una y pulsas «Calcular en Excel»: se abre tu copia de trabajo en Excel, con sus fórmulas y macros, y en la pestaña se ve la hoja con los valores en vivo. Con una memoria abierta, la copia es la de la memoria y entra sola en su capítulo; sin memoria, va a `Documentos\CadLink\Hojas de cálculo`. Desde aquí también se exporta el libro a Excel. Los cálculos van ordenados por apartados (análisis, sistema de piso, muros estructurales, concreto, acero y cimentación; ver «Los apartados de la pestaña Hojas de cálculo»); MDOC Viento está en el de análisis y lleva a su pestaña.
- **Viento (CFE 2020)**: el programa MDOC Viento 2020, el mismo de siempre, dentro de CadLink. Su reporte en Excel entra solo a la memoria abierta.

El cálculo de las hojas lo hace Excel, con los libros tal como están: no se reescribieron, para no perder nada de lo que ya está revisado. Por eso cada PC necesita Microsoft Excel instalado.

## Cómo se usa

1. **Nueva memoria**. Pide un nombre y una carpeta. La memoria es una carpeta:

   ```
   Casa Ramos\
     Casa Ramos.memoria.json   datos, capítulos y qué hojas salen
     hojas\                    COPIAS de las hojas de cálculo de esta obra
     viento\                   proyecto y reporte de MDOC Viento
     imagenes\                 plantas, renders, capturas de ETABS
   ```

   La memoria nueva trae **toda la estructura de la memoria modelo** (Casa Thania Ramos), con su texto de introducción y sus especificaciones:

   ```
   1. CONSIDERACIONES DE PROYECTO     1.1 Introducción · 1.2 Plantas arquitectónicas · 1.3 Análisis de cargas
   2. ANÁLISIS DE LA ESTRUCTURA       2.1 Datos de entrada (2.1.1 Modelo 3D, 2.1.2 Estados de carga)
                                      2.2 Datos de salida (2.2.1 Identificación de elementos)
                                      2.3 Análisis sísmico (regularidad, espectro, modos, cortante basal,
                                          torsión, desplazamientos ELS y colapso) · 2.4 Análisis por viento
   3. SISTEMA DE PISO                 3.1 Losa maciza · 3.2 Losa de escalera
   4. DISEÑO DE ELEMENTOS             4.1 Muros · 4.2 Trabes · 4.3 Cadenas y castillos · 4.4 Viga de acero · 4.5 Placa base
   5. CIMENTACIÓN                     5.1 Losa de cimentación · 5.2 Zapata corrida · 5.3 Contratrabes
   6. ESPECIFICACIONES
   ```

   **Qué aparece y qué no.** Cada sección tiene «Aparece: Automático / Siempre / Nunca».
   - **Automático** (lo normal): la sección aparece en cuanto tiene algo, sea texto, figuras o una hoja de cálculo. Un capítulo aparece si aparece alguna de sus secciones.
   - **Siempre**: la sección sale aunque esté vacía.
   - **Nunca**: la sección no sale.

   La numeración se corre sola. Si la obra no tiene escalera ni viento, no aparecen, y la zapata corrida queda como 5.1 si no hay losa de cimentación. En la lista de la izquierda, las secciones en gris son las que no aparecen.

   Los datos del proyecto (nombre, ubicación, quién calculó, cédula, fecha, imagen de portada...) se escriben una vez. Los textos los usan con campos como `{PROYECTO}` o `{UBICACION}`.

2. **Agregar hoja**. Elige una hoja de cálculo de la lista y pulsa «Agregar hoja». CadLink copia el libro a `hojas\` y **llena su lugar** en la memoria: la losa maciza en «Losa maciza», los modos en «2.3 → Modos de vibrar», y el libro de acero llena «Viga de acero» y también «Placa base» con su hoja PLACA BASE. Si su lugar ya tiene libro (una segunda trabe), la sección nueva va justo después.

   | Hoja de la empresa | Capítulo | Hojas que salen al agregarla |
   |---|---|---|
   | 2. ANALISIS DE CARGAS | 1 | las visibles, menos ETABS |
   | Reporte de MDOC Viento | 2 | todas (entra sola desde la pestaña Viento) |
   | MODOS DE VIBRACION | 2 | MODOS (con su área de impresión) |
   | LOSA MACIZA | 3 | las visibles |
   | LOSA DE ESCALERA | 3 | rampa y dentada |
   | Rev. Muros.Mampo | 4 | RESUMEN (hay 70 hojas: palomea las que quieras) |
   | TRABES DE CONCRETO | 4 | TRABE |
   | Conexiones de Acero | 4 | RESUMEN (palomea las conexiones que diseñaste) |
   | LOSA DE CIMENTACION | 5 | las visibles, menos ETABS |
   | ZAPATA CORRIDA | 5 | las visibles, menos ETABS |

   Con «Libro propio...» se agrega cualquier otro libro de Excel, en el capítulo de la sección elegida.

3. **Abrir en Excel**. Abre la copia de esta memoria. **Lo que se escribe en Excel aparece en la vista previa en uno o dos segundos, sin guardar.** Al guardar en Excel, la memoria lee el archivo otra vez.

4. **Editar**. En medio se edita la sección elegida: título, nivel (capítulo, sección o subsección), si sale o no, su texto, qué hojas del libro salen y con qué rango, y sus figuras con su pie («Fig. 1.1» se numera solo). «Subir» y «Bajar» mueven una sección dentro de su capítulo; un capítulo se mueve con todas sus secciones. Todo se guarda solo, a los pocos segundos de cada cambio.

   Marcas del texto: cada renglón es un párrafo, `# ` hace un subtítulo en negritas, `- ` una viñeta y `> ` un párrafo centrado.

5. **Exportar Word**. CadLink **arma el documento completo desde cero**, con el formato de tu memoria: no abre ni copia ninguna memoria existente. El formato va dentro del programa, en el recurso `CadLink.Memorias/Formato/formato-memoria.docx`, sacado de la memoria modelo sin su contenido. Trae los estilos (Título 1, 2 y 3, INFO, Fuerte...), los encabezados y pies con los logos, el campo REF NOM del encabezado, los márgenes y los tres apartados de página. Igual que la memoria modelo, el documento lleva:
   - **portada**: «MEMORIA DE CÁLCULO», el proyecto, los renglones INFO y la imagen grande del modelo detrás del texto;
   - **índice** de contenido e **índice de figuras**, como campos de Word. Al abrir el archivo, Word pregunta si actualiza los campos: di que Sí para que salgan los números de página;
   - **portada de cada capítulo**: el título a media altura y abajo la lista de sus secciones que aparecen, en azul y alineada a la derecha;
   - **cada sección en hoja nueva**, con el rótulo de su capítulo arriba («1.CONSIDERACIONES DE PROYECTO») y su título centrado;
   - **cada subsección en hoja nueva**, con el rótulo de su sección («2.3 ANÁLISIS SÍSMICO...»), salvo que vaya justo debajo del título de su sección;
   - figuras con «Fig. 1.1», numeradas por capítulo;
   - los cálculos de Excel como **tablas de Word con su formato**: fuentes, rellenos, bordes, celdas combinadas y anchos. No son imágenes, así que se pueden corregir en Word.

   Con «Otro formato...» se pueden tomar los encabezados y estilos de otro `.docx`.

6. **Exportar Excel**. Copia todos los libros de la memoria, con sus fórmulas y sus macros, a la carpeta que se elija. Avisa si algún libro tiene cambios sin guardar en Excel.

## Editar las hojas en CadLink

En «Hojas de cálculo», o con «Editar en CadLink» en una sección de la memoria, cada hoja se ve **como una app**, como MDOC Viento: apartados, datos para escribir o elegir, resultados y revisiones en verde o rojo (ver «La hoja como app» más abajo). Con «Ver como hoja» se ve la hoja con su formato de Excel, tal como sale en la memoria, y los datos también se escriben ahí: haz clic en una celda que no sea fórmula, escribe y pulsa Enter (Tab pasa a la siguiente, Esc deshace).

- **CadLink calcula el libro él mismo, sin Excel**, como MDOC Viento (ver «Cálculo en CadLink» más abajo). El resultado sale al momento. Las celdas con fórmula no se editan.
- A los 2.5 segundos del último cambio el libro se guarda solo: en el archivo cambian solo las celdas que cambiaron. La memoria lo ve y se actualiza: la vista previa y el Word siguiente ya llevan los valores nuevos.
- Si el libro está abierto en tu Excel («Abrir en Excel»), CadLink escribe en ese Excel para no tener dos copias distintas. También lo hace Excel si el libro usa una función que CadLink todavía no calcula; la barra de estado dice cuál.

### Los botones de macro

Los botones de tus libros salen sobre la hoja, en el mismo lugar y con su texto: los de formulario («SINCRONIZAR CON ETABS», «Extraer Modos»...) y las formas con macro (los del PANEL de muros). Se leen del libro (`BotonesMacro.cs`), así que si agregas uno en Excel aparece solo. Son 74 botones en los 10 libros con macros.

Al pulsar uno, **CadLink corre la macro él mismo, sin abrir Excel** (ver «Las macros corren en CadLink», abajo). Solo los botones que usan algo que CadLink todavía no hace sin Excel (gráficas, formas, Word, formato condicional, insertar renglones) se corren en Excel, sobre la copia de trabajo y nunca sobre la hoja de la empresa:
- antes activa el libro y su hoja, porque las macros usan la hoja y la celda activas (por ejemplo, «Enviar fila activa»);
- Excel se muestra mientras la macro corre, para que veas sus avisos, formularios y preguntas, la conexión con ETABS o el dibujo de los modos de vibrar;
- la macro se lanza con `Application.OnTime`, así CadLink no se congela con las macros largas o con la animación;
- la hoja de CadLink se va actualizando con lo que la macro escribe, y al terminar el libro se guarda solo y la memoria se actualiza.

Las macros se habilitan para los libros que abre CadLink. Las que leen de ETABS necesitan ETABS abierto, igual que en Excel.

## Cálculos como imagen, como en la memoria modelo

En la memoria modelo los cálculos están pegados como imagen de Excel. Cada sección con hojas trae «Pegar como imagen de Excel» marcado:
- la imagen la hace Excel (`Range.CopyPicture`), así que sale igual a la hoja, con el formato condicional;
- al Word va el dibujo vectorial de Excel (EMF, el mismo de «Pegar como imagen»), así que se ve nítido con cualquier zoom, al imprimir y en el PDF; la vista previa usa un PNG a unos 300 ppp al ancho de la hoja (`ImagenVectorial`, `PortapapelesEmf`);
- se rehace sola cuando cambia el libro;
- sin marcar, o sin Excel en la PC, va como tabla de Word, que se puede corregir en Word.

Al hacer las imágenes, Excel usa el portapapeles: lo que tuvieras copiado se pierde.

## Cadenas y castillos: sus secciones pasan a «Secciones Concreto»

El libro «6. Cadenas y Castillos» está en el catálogo (capítulo 4) y se corrigió contra la NTC-Mampostería 2023 con `tools/corregir_cadenas_castillos.py` (lista de cambios en el PR).

**Formato vertical.** La versión actual del libro (la que subió la empresa como «Cadenas y Castillos.xlsx») se rearmó con `tools/formato_cadenas_castillos.py ORIGEN.xlsx DESTINO.xlsx` para que quepa en la hoja carta vertical de la memoria sin reducirse:

- Antes era una sola tabla de 25 columnas; ahora son dos tablas, una debajo de la otra, de 13 columnas y 492 pt de ancho (la hoja de la memoria tiene 504 pt útiles), así que la imagen entra al 100 %, con letra de 8 pt.
- Tabla 1, geometría y acero longitudinal: ID, t, h, r, f'c, As mín, varillas (dos diámetros), As real, y las revisiones de As mín y de 4 varillas (6.2.2.2).
- Tabla 2, refuerzo transversal: el ID se repite solo, y lleva estribo, d, As mín y As real del estribo, s, s en extremos, longitud de extremos, y las revisiones de estribos (6.2.2.3), de dimensiones mínimas (6.2.1.1) y de f'c ≥ 200 (6.2.1.3).
- Cada tabla es un área de impresión: en la memoria sale como una imagen propia y en Excel en una página propia. El encabezado lleva los fy, las dos fórmulas y el croquis de la sección. No lleva notas al pie.
- La tabla de varillas queda a la derecha (P14:U24), fuera de lo que se imprime.
- Los renglones sin ID quedan en blanco.
- `SeccionesDelLibro` junta las dos tablas por el ID, así que las secciones siguen pasando a «Secciones Concreto» con su estribo y su separación.

Cada vez que el libro se agrega a la memoria o se guarda (desde CadLink o desde Excel), cada renglón con ID pasa a la pestaña «Secciones Concreto»:
- se toman el elemento por su prefijo (K- castillo, CC- cadena de cerramiento, CD- de desplante, CI- intermedia), t × h, el recubrimiento y el f'c;
- las varillas se reparten en dos lechos y se toma el estribo con su separación, con la zona de extremos (por ejemplo, 7.5-20-7.5);
- si ya hay una sección con ese ID se actualiza, y si no, se agrega;
- no se borra nada: lo que captures a mano en la pestaña se queda, y una sección cuyo ID quites del libro también;
- los renglones ocultos del libro no pasan.

## Viento

La pestaña «Viento (CFE 2020)» arranca MDOC Viento al entrar a ella. Si hay una memoria abierta, sus proyectos y reportes se guardan en la carpeta `viento\` de esa memoria. Al pulsar «Excel» en el paso «Reporte», el reporte aparece en la memoria como «2.x Análisis por viento», con todas sus tablas.

MDOC Viento no se reescribió. Corre igual que antes, con su interfaz y sus 108 pruebas contra los ejemplos del manual de CFE, pero en «modo embebido»:
- `MDOC_Viento.pyw --embebido` no abre navegador;
- escribe el puerto en la primera línea;
- guarda en la carpeta que dice `MDOC_CARPETA`, que se puede cambiar con `/api/carpeta`;
- termina cuando CadLink cierra su entrada estándar.

El código está en `mdoc-viento/` y se copia a `MdocViento\` junto al ejecutable.

El instalador mete un Python embebido (3.12, con comtypes para SAP2000/ETABS) en `python\` junto a `CadLink.exe`, con `installer/python-embebido.ps1`. Si no lo hay, CadLink usa el Python de la PC (`py -3` o `python`).

## Cómo está hecho

| Parte | Dónde | Se prueba en Linux |
|---|---|---|
| Leer los libros con formato (estilos, tema y tintes, combinadas, anchos, alto de renglones, ocultos, área de impresión, formatos de número) | `client/src/CadLink.Memorias/Excel` | sí |
| Proyecto de la memoria, catálogo, numeración, mover, campos | `client/src/CadLink.Memorias/Proyecto` | sí |
| Armar el documento, HTML de la vista previa, Word | `client/src/CadLink.Memorias/Salida` | sí |
| Dibujar los dibujos de las hojas sin Excel (DrawingML a SVG: formas, grupos, cuadros de texto, textos ligados, ecuaciones, imágenes) | `client/src/CadLink.Memorias/Excel/DibujosDeHoja.cs`, `DibujosDeHoja.Texto.cs`, `ColoresDeOffice.cs` | sí |
| Pestaña WPF, vigilante de la carpeta, WebView2 | `client/src/CadLink.App/MainWindow.Memorias.cs` | no |
| Valores en vivo de Excel por COM (`Range.Value2`) | `client/src/CadLink.App/ExcelEnVivo.cs` | no |
| MDOC Viento dentro de CadLink | `client/src/CadLink.App/MainWindow.Viento.cs`, `mdoc-viento/` | el lado de Python sí |

`CadLink.Memorias` es `net8.0` sin paquetes, como `CadLink.Ifc`. Para probarlo:

```
cd tools/prueba-memorias && dotnet run
```

La prueba lee los 9 libros reales y arma una memoria completa. Escribe el HTML y dos Word (con la plantilla y sin ella) y revisa el `.docx` por dentro:
- que el XML esté bien formado;
- que ninguna relación esté rota;
- los tipos de contenido;
- el orden de `tcPr`;
- que cada renglón cubra la cuadrícula de la tabla;
- que cada celda tenga párrafo;
- los campos del índice, el marcador `NOM` del encabezado y los apartados.

Para regenerar el formato incrustado desde otra memoria terminada (por ejemplo, si cambian el logo o el encabezado), se pasan a la prueba los argumentos `plantilla RUTA.docx`. Eso reescribe `CadLink.Memorias/Formato/formato-memoria.docx`; después hay que volver a compilar.

`CadLink.App` sí usa un paquete de NuGet nuevo: `Microsoft.Web.WebView2`. `dotnet publish` lo baja la primera vez.

## Límites conocidos

- **Fórmulas sin resultado guardado.** El libro de TRABES se guardó con un programa que no es Excel, así que sus fórmulas no traen resultado. Ahora CadLink las calcula (`ArmadorMemoria.ResultadosDeCadLink`, en libros de hasta 8 MB que piden recalcular al abrir) y la memoria sale completa sin abrir Excel.
- **Gráficas e imágenes dentro de las hojas.** En la memoria de Word, las gráficas (como la de MODOS DE VIBRACION) y las imágenes pegadas en la hoja no se copian a la tabla. Se agregan como figura: copia la gráfica en Excel, pégala en Paint, guárdala como PNG y súbela con «Agregar imágenes...». Con «Pegar como imagen de Excel» van dentro de la imagen de Excel.
- **Los dibujos que hace CadLink son para la pestaña «Hojas de cálculo».** La app y la vista como hoja los dibujan sin Excel (ver «Los dibujos de la hoja»), pero la memoria de Word no cambió: lleva la imagen de Excel o la tabla, como antes.
  - No se dibujan las imágenes EMF o WMF (se dice en un aviso), los dibujos a mano (tinta) ni las formas de dentro de una gráfica: los 291 rellenos de entrepiso de MODOS DE VIBRACIÓN son de la gráfica (los pone la macro de dibujar modos, con Excel), y la gráfica se dibuja en vivo con su propia escala.
  - Los textos se dibujan con la letra del libro si está en la PC (Arial, Calibri, Cambria Math); con otra, un texto puede medir un poco más que en Excel. Un cuadro de texto marcado para recortar lo que no cabe no se recorta: es mejor que se salga a que se corte una letra.
  - Las ecuaciones se pasan a HTML con lo que traen los libros (fracciones, índices, delimitadores, arreglos, raíces, sumatorias); lo que no se conoce sale como sus letras, una tras otra.
- **Formato condicional.** No se aplica. Los «CUMPLE / NO CUMPLE» salen con el formato fijo de la celda, no con el color condicional.
- **Hojas muy anchas.** Una hoja que pasa del ancho de la página se reduce para que quepa, con un mínimo de letra de 4.5 pt. Si la hoja tiene columnas auxiliares a la derecha (TRABE llega hasta la BF), escribe el rango de la hoja que va impreso, por ejemplo `B2:R164`.
- **Hojas muy largas.** Se copian como máximo 1500 renglones visibles por hoja.

## Hojas de título a media hoja en Word

En el Word, cada hoja de título (1.1 INTRODUCCIÓN, 4.3 DISEÑO DE CADENAS Y CASTILLOS...) es un apartado propio con alineación vertical centrada, así que Word la pone a media hoja siempre. Antes se bajaba con un renglón de alto fijo, y en Word no siempre quedaba al centro. Lo que va antes y lo que va después son otros apartados, con el mismo encabezado, el mismo pie y la numeración seguida: solo el primer apartado del cuerpo empieza en 1. El salto de página que había antes de la hoja de título se quita para que no quede una hoja en blanco.

## Castillos y cadenas sin datos

Los renglones sin ID, o con ID pero sin t o h (K-7 a K-11 en el ejemplo), no salen en la memoria. CadLink los oculta solo para hacer la imagen de Excel y los vuelve a mostrar enseguida; en la tabla sin Excel tampoco salen. En el libro siguen ahí para capturarlos. Tampoco pasan a «Secciones Concreto». Esto solo aplica en hojas que traen la tabla de castillos (ID, t, h y varillas); las demás hojas no pierden renglones (`SeccionesDelLibro.FilasSinDatos`).

## Pestaña «Hojas de cálculo»: lo que está en la memoria, sus hojas y sus dibujos

- **En verde claro, lo que ya está en la memoria abierta.** El cálculo se marca en el panel con «· en la memoria», y el encabezado de su apartado dice cuántos de los suyos hay. Debajo de cada cálculo salen sus hojas (las pestañas visibles del libro; en los de acero, las suyas), y van en verde las que entran en la memoria. Al pulsar una hoja, se muestra a la derecha. El panel se pone al día al entrar a la pestaña y al hacer una copia nueva.
- **Las imágenes y dibujos de Excel se ven en la hoja**, donde están en Excel: los cuadros de texto con fórmulas, los croquis hechos con formas, las gráficas y las imágenes pegadas. Van encima de las celdas, pero sin tapar los clics, así que se puede seguir escribiendo en la celda de abajo.
  - Las imágenes PNG o JPG pegadas salen directo del libro (`ImagenesDeHoja`).
  - Las formas, los grupos y los cuadros de texto los dibuja Excel si está en la PC (`ExcelMotor.ImagenesDeFormas`), como antes. Los que Excel no dibuja (no hay Excel, o no dio la imagen) los dibuja CadLink él mismo, en SVG, en el lugar de su ancla (`DibujosDeHoja`, ver «Los dibujos de la hoja» en «La hoja como app»). Sus textos ligados a una celda dicen lo que guardó el libro.
  - Las gráficas y las imágenes EMF o WMF siguen necesitando Excel en esta vista.
  - Los dibujos se rehacen solo cuando cambia el libro guardado o la hoja; al escribir en las celdas no se rehacen. Como CadLink guarda el libro a los 2.5 s del último dato, los textos ligados se ponen al día entonces.

## Cadenas y castillos: botones para agregar y quitar renglones

El libro ahora es «6. Cadenas y Castillos.xlsm», con macros. A la derecha de las tablas, fuera de lo que se imprime, trae los botones «Agregar K», «Agregar CC», «Agregar CD», «Agregar CI» y «Quitar renglones en blanco». El código está en `tools/vba/Castillos.bas`, y `tools/vba_proyecto.py` arma el `vbaProject.bin` sin Excel.

- **Agregar** pone el elemento nuevo después del último de su tipo, o en el primer renglón en blanco si no hay ninguno de ese tipo. Le da el número siguiente (K-12, CC-3...) y datos de inicio que luego se cambian en la hoja: 15 x 15 para K y CI, 15 x 20 para CC, 15 x 25 para CD, r = 2, f'c = 200, 4 del #3 y estribo del #2. Si no hay lugar, abre un renglón en las dos tablas, con el formato y las fórmulas de su vecino.
- **Quitar renglones en blanco** borra los renglones sin ID de las dos tablas. Siempre deja al menos uno.
- Solo se mueven las celdas de B a N, así que la tabla de varillas no se toca. Las áreas de impresión, los formatos y las listas se ajustan solos.
- En CadLink, la vista de la hoja muestra todo lo que se imprime (las dos tablas), los botones y la tabla de varillas. Los botones corren las mismas macros sin abrir la ventana de Excel, y el libro se guarda enseguida.
- Las memorias que ya tenían la copia .xlsx la conservan; los botones salen en las copias nuevas.

## Revisión de muros (Rev. Muros.Mampo.xlsm) en la memoria

El libro se prepara con `tools/muros_memoria.py ORIGEN.xlsm DESTINO.xlsm`, que trabaja sobre el XML sin Excel.

**Tablas que caben en la hoja carta.** Cada tabla ancha se parte en bloques de columnas. Cada bloque es un área de impresión, y la columna del muro (A) y los encabezados (renglones 4 a 8) se repiten en cada bloque («Imprimir títulos»):

| Hoja | Bloques |
|---|---|
| CV | A:K, L:AD |
| CS | A:AI, AJ:AT, AU:BS (depende del refuerzo elegido) |
| FC | A:R, S:AB, AC:AN |
| MC | A:R, S:AL, AM:BF (hasta DECISIÓN; sin el diagnóstico ni las auxiliares) |
| AP | A:M, N:AA, AB:AP |
| ENTREPISO | A:H, I:O |
| RESUMEN | A:E, F:H, I:L |

Excel imprime igual: carta vertical, un bloque a lo ancho por hoja.

CadLink respeta los títulos de impresión en cualquier libro (`TablaDeHoja.Piezas`):
- Pone delante las columnas y renglones de título.
- Parte en varios pedazos un área más alta que la hoja; cada pedazo lleva sus encabezados.
- No saca las áreas sin columnas visibles.
- Quita los renglones cuya celda de título es una fórmula que dio vacío (un muro que no existe).

Para la imagen de Excel, oculta esos renglones y columnas solo mientras la copia.

**MC.** La columna del muro solo lleva ID si el muro es de CONCRETO. Los de mampostería ya no salen en esa hoja, ni en la memoria ni al imprimir.

**Refuerzo en el cortante sísmico.** DATOS E69 elige entre MALLA ELECTROSOLDADA, VARILLAS EN JUNTAS o AMBOS. La macro `CadLinkMemoria.AplicarFormatoMemoria` (`tools/vba/CadLinkMemoria.bas`) corre sola al cambiar E69 o E14. Muestra el bloque que toca en las hojas CS, pone sus áreas de impresión y oculta en RESUMEN y ENTREPISO los niveles que no existen. El proyecto VBA se rehace con su código fuente (`vba_proyecto.rehacer`); Excel lo vuelve a compilar al abrir.

En la vista de la hoja de CadLink, DATOS (debajo de E69) y cada hoja CS llevan el recuadro «Refuerzo del muro»: el muro típico del nivel armado con el refuerzo que dice E69, con botones en DATOS para cambiarlo (ver «El refuerzo del muro en la vista de la hoja»).

**NO CONFINADO.** Ya estaba en la lista de SISTEMA; se revisó contra la norma:
- NTC-Sismo 2023, tabla 4.3.3: Q = 1, distorsión 0.0015, y nota [6]: solo para revisar estructuras existentes. NTC-Mampostería 2023 Tipo I no trae diseño para muros nuevos así. DATOS E70/G70 cuenta los muros no confinados y avisa; RESUMEN renglón 20 los cuenta por nivel.
- Cortante: FR = 0.4. Ahora f = 1, porque el factor de 6.5.2.4 es de la mampostería confinada. La cuantía de refuerzo horizontal dice «NO APLICA».
- Se revisó y ya estaba bien: carga vertical 0.3·FE·f'm·AT, flexocompresión, sin castillos, y FR = 0.4 en el entrepiso.

## Análisis sísmico dinámico (MDOC CFE 2015)

El libro «1. ANALISIS SISMICO DINAMICO.xlsm» se revisó contra el MDOC 2015 y se corrigió con `tools/sismo_mdoc2015.py ORIGEN.xlsm DESTINO.xlsm`. El encabezado del script trae la lista completa con el inciso de cada corrección. El `vbaProject.bin` se copia tal cual: las macros no se tocan. Solo se corrigió a qué macro llaman dos botones:
- «IRREGULARIDADES» de la hoja IRRE. llamaba a una macro que no existe.
- «CENTRO DE MASAS Y RIGIDECES» llamaba a `Macro1`, que está repetida en dos módulos.

**Hoja TIPOS DE ESTRUCTURA.** Trae las secciones 3.3 a 3.15 con sus Q, Ro y ζe recomendados y una nota del método de cada sección. Con «Aplicar» = SI, esos valores pasan a ESPECTRO (ER); donde la tabla deja vacío, se queda lo capturado. Para industriales, tanques, chimeneas, torres y aerogeneradores no se aplica α.

**Espectros a ETABS y SAP2000.** En la pestaña Hojas de cálculo, con un libro que tenga los nombres SISMOX, SISMOY y ESPECTROSERVICIO, aparece el botón «Espectros a [ETABS y SAP2000 | ETABS | SAP2000]». El botón:
1. Guarda lo escrito en CadLink y lee los espectros (con lo que Excel tenga en ese momento, si el libro está abierto en Excel).
2. Escribe SX.txt, SY.txt y SERVICIO.txt en la carpeta «espectros» junto al libro.
3. Los carga como funciones de espectro «MDOC2015 SX», «MDOC2015 SY» y «MDOC2015 SERVICIO»: en SAP2000 con `FuncRS.SetUser`; en ETABS, que no trae esa llamada, por la tabla «Functions - Response Spectrum - User Defined» (ver abajo). Las ordenadas van en g, así que el factor de escala del caso es g.
4. Si el modelo está bloqueado (ya se corrió el análisis), ETABS y SAP2000 no dejan cambiar funciones: CadLink pregunta antes de desbloquearlo, porque así se borran los resultados.
5. Al final dice en un cuadro qué se cargó en cada programa y qué no, con el motivo. Antes solo lo decía la barra de estado y no se notaba.

En el mismo libro, la hoja DATOS trae además el botón «MANDAR ESPECTROS A ETABS Y SAP2000» (macro `Mandar_Espectros_ETABS_SAP`, módulo `CadLinkEspectros`, `tools/vba/CadLinkEspectros.bas`), abajo de «GENERAR TXT ESPECTROS». Hace lo mismo desde Excel: escribe los TXT en el Escritorio (como «GENERAR TXT ESPECTROS») y los carga en ETABS y en SAP2000, en los que estén abiertos. Se conecta como la macro de IRREGULARIDADES (objeto activo y después el Helper de la API), carga con `SetUser` (arreglos con base 0) o `SetFromFile` y, en ETABS, por la misma tabla de funciones; también pregunta antes de desbloquear el modelo. «GENERAR TXT ESPECTROS» queda igual.

Código: `EspectrosDelLibro`, `CadLink.Etabs.EspectrosCsi`, `tools/sismo_vba_etabs.py`.

**IRREGULARIDADES: «Error 13: No coinciden los tipos · Ocurrió en: Conectar con ETABS».** La conexión sí funcionaba: los intentos terminaban en «Helper ETABSv1.Helper → Helper(CSI.ETABS.API.ETABSObject).SapModel → CONECTADO». Entre la conexión y la lectura del modelo solo corre `AppRapido`, que lee `Application.Calculation`. Excel da justo ese error al leer o cambiar el modo de cálculo cuando la macro arranca sin un libro activo, como cuando la lanza otro programa (CadLink, con Excel dentro de su ventana). `tools/sismo_vba_etabs.py` corrige el módulo:
- `AppRapido` activa ese libro y lee y cambia el modo de cálculo con protección; si Excel no lo deja, la macro sigue sin cambiarlo (y `AppNormal` no lo restaura);
- el paso «Preparar Excel» queda marcado: si algo falla ahí, el mensaje lo dice;
- la hoja IRREGULARIDADES se busca y se crea en ese libro, no en el que esté activo;
- poner el cursor en la tabla al final ya no puede tirar la macro.

El resto del módulo queda igual. Las copias de trabajo que ya existían traen el módulo anterior: para tener el nuevo, «Copia nueva» del libro de sismo.

**Macros desde CadLink sin abrir Excel.** Los botones de macro de todos los libros corren con Excel escondido. Si la macro pregunta algo (MsgBox, InputBox, formulario o error de VBA), CadLink pone el cuadro al frente (`VentanasDeExcel`). Las pruebas revisan que cada botón de cada libro llame a una macro que existe, que sea pública y que no tenga el nombre repetido.

## Excel dentro de CadLink

En la pestaña Hojas de cálculo, «Calcular aquí (Excel)» mete la ventana de Excel dentro de CadLink (`ExcelIntegrado`, por SetParent). Es el mismo Excel de siempre, así que en esa ventana:
- se calcula ahí mismo;
- se ven las gráficas y los controles de opción;
- los botones de las macros se pulsan y sus cuadros salen ahí.

El Excel usado es el motor de CadLink, o el del usuario si ya tenía el libro abierto. Las demás ventanas de libros de ese Excel se esconden.

«Vista para la memoria» guarda el libro y regresa a la vista. Al cambiar de pestaña o cerrar CadLink, el libro se guarda y Excel se saca de la ventana. Al regresar a la pestaña, Excel vuelve a entrar. Los botones de la vista también abren el Excel de dentro y corren ahí la macro. «Exportar a Excel» guarda antes de copiar.

## Espectros: SetUser en SAP2000, la tabla de funciones en ETABS

**ETABS no trae `FuncRS.SetUser` ni `FuncRS.SetFromFile`.** Su `cFunctionRS` solo tiene las funciones NTC 2008 y 2018 (italianas); SAP2000 sí trae las dos. Por eso, con ETABS abierto y conectado, CadLink decía «la OAPI no trae SetUser ni SetFromFile», y antes, al llamarla por su nombre, «Method 'ETABSv1.wFunctionRS.SetUser' not found».

En ETABS las funciones entran por la tabla de la base de datos «Functions - Response Spectrum - User Defined» (campos Name, Period, Value, DampRatio y GUID), como en Edit > Interactive Database Editing (`EspectrosPorTabla`):
1. Se lee la tabla completa (`GetTableForEditingArray`).
2. Se quitan solo los renglones de las funciones que se cargan (si ya existían, se reemplazan) y se agregan las nuevas: un renglón por punto, el nombre en cada renglón y el amortiguamiento en el primero, como ETABS escribe las que ya tiene.
3. Se manda con todas las demás funciones del modelo igual (`SetTableForEditingArray`) y se aplica (`ApplyEditedTables`). Si ETABS no la acepta, se cancela la edición y se dice por qué, con su registro. Si el modelo no tiene otras funciones de donde copiar la forma y ETABS no acepta el amortiguamiento en el primer renglón, se manda otra vez con el amortiguamiento en todos.
4. Se lee cada función de vuelta (`Func.GetValues`) para comprobar cuántos puntos quedaron.

Si la tabla se llama distinto en otra versión, se busca entre las del programa (`GetAllTables`) una de espectros «User», y los campos se ubican por su nombre. Con el modelo bloqueado (ya se corrió el análisis) ETABS no acepta la tabla: CadLink pregunta antes de desbloquearlo.

Los argumentos se arman con la firma real de cada método, por reflexión sobre las interfaces del ensamblado de ETABS o SAP2000 (`Com.CallConNombres` da las entradas por el nombre del parámetro). Ningún error de ETABS tira CadLink.

Prueba: `tools/prueba-espectros-etabs` (`dotnet run`, corre también en Linux). Usa un ETABS de prueba (`EtabsFalso`: una librería ETABSv1 con las mismas interfaces y nombres de parámetros, sin nada de CSI, cuyo `FuncRS` tampoco trae SetUser) y recorre el camino completo del botón: conectar, ver el bloqueo, desbloquear, cargar por la tabla sin borrar las demás funciones, reemplazar las que ya existían y leerlas de vuelta.

## Sismo en Word como la memoria modelo

El libro de sismo (clave `regularidad`) llena 2.3.1 a 2.3.7, cada hoja en su subsección:

| Subsección | Hoja |
|---|---|
| 2.3.1 Condiciones de regularidad | IRREGULARIDADES (B a G, sin la trazabilidad) |
| 2.3.2 Espectro de diseño sísmico | ESPECTRO (ER) o (EPR) y su primera gráfica |
| 2.3.3 Modos de vibrar | la tabla de MODOS (libro MODOS DE VIBRACION) |
| 2.3.4 Revisión cortante basal | CORTANTE BASAL X y Y |
| 2.3.5 Momentos torsionantes | MOMENTOS TORSIONANTES DINAMICO, toda la hoja |
| 2.3.6 Desplazamientos (ELS) | DESPLAZAMIENTOS HORIZONTALES B1:J35 |
| 2.3.7 Desplazamientos (prevención colapso) | DESPLAZAMIENTOS HORIZONTALES B36:K69 |

`Adicionales` acepta «HOJA|RANGO|CONDICIÓN». En lugar del rango, «#Gráfico 2» pide esa gráfica de la hoja, sola (`HojaIncluida.Grafico`). Si un lugar lo llenó otro libro con una hoja de más, el libro propio de ese lugar lo toma (MODOS DE VIBRACION toma 2.3.3).

El libro trae áreas de impresión para esas hojas. Los renglones vacíos del final de un área no salen; un renglón con una gráfica o un cuadro de texto encima no cuenta como vacío.

## Las hojas de cálculo abarcan toda la hoja de Word

Cada imagen de Excel se pone al ancho útil de la hoja (504 pt): se agranda o se achica según haga falta. Lo que cabe a lo alto (590 pt) se calcula con esa escala. Si la hoja no cabe, se parte en páginas (`TablaDeHoja.Paginar`), para todas las hojas de la empresa:

1. Si lo que queda cabe pasándose hasta 20 % (`TablaDeHoja.Holgura`), va entero y apenas más chico (al 83 % del ancho o más).
2. Si no, se corta antes del último título de apartado que deje la página llena al menos al 60 %. Un título de apartado es un renglón con un solo texto después de un renglón vacío, como «EXCENTRICIDAD ACCIDENTAL NEGATIVA».
3. Si no hay, en el último renglón que la deje llena al menos al 85 %: una tabla larga, renglón por renglón.
4. Si tampoco, en el primer corte que se pase de la página sin pasar de la holgura. Así una gráfica que llega al pie de la hoja va con lo de arriba.
5. Si nada de eso sirve, en el último título de apartado que llene un 30 %, en el último corte que quepa o en el primero que se pueda.

Nunca se corta a media celda combinada ni a media gráfica, imagen o cuadro de texto (`HojaConFormato.Dibujos`, leído del dibujo de la hoja sin sus imágenes). Tampoco antes de los renglones de título ni en un pedazo sin datos. Los pedazos de después repiten los títulos («Imprimir títulos»).

En Word ninguna imagen pasa de 590 pt de alto: así la primera cabe bajo el título de su sección.

En el libro de sismo:

- **2.3.1 Irregularidades:** de B a G, como en la memoria modelo, sin los «DATOS AUXILIARES» de H e I. La «TRAZABILIDAD DE LOS DATOS» se queda en el libro y no sale en la memoria (`CatalogoMemoria.FinesDeHoja`, por su texto, porque su renglón cambia con el número de niveles). Sale en dos páginas: condiciones 1 a 7, y 8 a 11 con la clasificación.
- **2.3.2 Espectro:** sale la hoja ER o la EPR, según lo elegido en CORTANTE BASAL X!M8 (`HojaIncluida.SoloSi`). La tabla va hasta Te = 5 s (A1:T519), con el renglón 18 repetido en cada página. Después, solo la primera gráfica: «Gráfico 2» en ER y «Gráfico 1» en EPR, dibujada por Excel por su nombre (`ExcelMotor.ImagenesDeFormas`). No van «Gráfico 12» (ER contra EPR) ni la captura azul de PRODISIS de junto.
- **2.3.3 Modos:** solo la tabla de MODOS (C25:N129), con los renglones 28 y 29 en cada página. `tools/modos_memoria.py ORIGEN.xlsm DESTINO.xlsm` cambia solo el área de impresión y los títulos del libro; las macros quedan igual.
- **2.3.4 Cortante basal:** columnas A a I. Una página hasta donde acaba la gráfica (renglón 42) y lo demás en otra, como en la memoria modelo.
- **2.3.5 Momentos torsionantes:** toda la hoja (A1:L89, con la fórmula de Mo). Sale en dos páginas, cortada antes de «EXCENTRICIDAD ACCIDENTAL NEGATIVA».
- **2.3.6 y 2.3.7 Desplazamientos:** primero las capturas, cada una con la nota «NOTA: El programa ETABS exagera la imagen…». Después la tabla de derivas hasta «¿CUMPLE?», sin la tabla de distorsiones de M a O, que hacía la imagen el doble de ancha.

**Memorias hechas antes.** Al abrir una memoria, `EditorMemoria.ActualizarDelCatalogo` agrega la gráfica del espectro después de su tabla y cambia los rangos viejos de desplazamientos (A1:O35 y A36:O97). Un libro copiado con una versión anterior trae las áreas de impresión viejas. En la memoria salen las de ahora (`CatalogoMemoria.AreasAnteriores`), sin tocar el archivo ni sus datos. Si el usuario cambió el área en Excel, se respeta la suya.

**Mensajes de error de IRREGULARIDADES.** Los manejadores de error del módulo `Irregularidades` llamaban a AppNormal, que hace `Err.Clear`, antes del MsgBox. Por eso el mensaje salía siempre «Error 0: En:» y no decía qué falló. `tools/sismo_vba_errores.py` guarda el número y la descripción del error antes de AppNormal, y marca los pasos de Actualizar_Valores_ETABS (buscar la hoja, conectar con ETABS). El resto del código queda igual y Excel vuelve a compilar el proyecto al abrir el libro.

## Sin trabarse al hacer las imágenes de Excel

- **Por bloques:** cada imagen oculta en Excel lo que no sale por bloques de renglones o columnas seguidos (`PedidoDeImagen.BloquesDeFilas` y `BloquesDeColumnas`). Antes se ocultaba renglón por renglón, y en la hoja de muros eran cientos de llamadas.
- **Vista previa por vueltas:** en cada vuelta se hacen las imágenes que caben en 0.4 s, al menos una. Mientras tanto se ve la imagen anterior del pedazo (o la tabla) y la siguiente vuelta sigue sola.
- **Mientras se escribe:** si los valores de Excel cambiaron hace menos de 2 s, no se rehace ninguna imagen.
- **Al exportar a Word:** se hacen todas, de a poco y con el avance en la barra de estado («faltan N»), sin congelar la ventana.

## Cálculo en CadLink (sin Excel)

Las hojas de cálculo se editan y se recalculan dentro de CadLink, como MDOC Viento. No hay nada escrito para un libro en particular: CadLink lee las fórmulas que Excel guardó en el libro y las calcula (`CadLink.Memorias/Calculo`). Así sirve para los libros de la empresa y para los que se agreguen después.

- **Qué entiende.** Referencias (A1, $A$1:B5, A:A, 1:3, Hoja!A1, 'Hoja con espacios'!A1, libros externos [1]HOJA!A1), nombres definidos, fórmulas compartidas y de matriz, matrices constantes y 126 funciones: las que usan los libros de la empresa (IF, IFS, IFERROR, VLOOKUP, INDEX, MATCH, TEXT, FIXED, FLOOR, ROUNDUP, MROUND, SUMIFS, COUNTIF, SEARCH, SUBSTITUTE...) y las comunes en hojas de ingeniería. Sigue las reglas de Excel: precedencia (−2^2 = 4), comparación con 15 cifras (0.1+0.2=0.3), búsquedas exactas sin esa tolerancia, redondeo con los decimales que se ven (ROUND(2.675,2) = 2.68), comodines, implícita de un rango en una fórmula normal.
- **Comprobado contra Excel.** Cada libro se recalcula desde cero y se compara con los resultados que guardó Excel (`dotnet run -- calculo` en `tools/prueba-memorias`). En los 11 libros originales de la empresa dan lo mismo las 1 066 506 fórmulas: sismo 60 128, cargas 2 292, cadenas 308, acero 4 840, losa de cimentación 285, escalera 229, losa maciza 920, muros 996 647 y zapata corrida 857. TRABES no trae resultados de Excel para comparar; usa las mismas funciones.
- **Al guardar.** Solo cambian las celdas que cambiaron (los datos y los resultados nuevos), cada una con su estilo; las fórmulas quedan tal cual. Un texto nuevo va «en línea» y no toca la tabla de textos. El formato, las macros, los botones, las gráficas y las áreas de impresión se copian igual, así que «Exportar a Excel» entrega el libro con el formato con que lo subió la empresa. Se marca `fullCalcOnLoad` para que Excel recalcule al abrirlo. Si una celda deja de tener fórmula se quita `calcChain.xml` y Excel la rehace.
- **Cuándo sigue Excel.** Cuando el libro está abierto en el Excel del usuario, con «Calcular aquí (Excel)», para las macros (ETABS y botones) y en libros con funciones que CadLink no conoce. Antes de que Excel tome el libro se guarda lo calculado en CadLink; si el Excel escondido de CadLink lo tenía abierto (por las imágenes de la memoria), se cierra primero para que no guarde encima una versión vieja.
- **Rendimiento.** Cada fórmula se lee una vez por «forma» (las copiadas hacia abajo comparten el mismo árbol) y se calcula cuando se pide su valor (lo que se ve primero). La revisión de muros (un millón de fórmulas) se lee en 3 s y se recalcula completa en 6 s; los demás libros, en menos de un segundo.

## El nombre del proyecto en el encabezado

Como en la memoria modelo, el renglón «PROYECTO: NOMBRE» del encabezado va todo en negritas. En el Word el nombre es el resultado del campo REF NOM, con el formato del renglón. Antes CadLink juntaba todo el renglón fuera del campo y dejaba el campo vacío; al actualizar los campos, Word ponía el nombre dos veces. Si la memoria todavía no tiene nombre, la vista previa dice dónde escribirlo («Datos del proyecto»).

## Hacer PDF

El botón «Hacer PDF» (junto a «Word» en la pestaña de la memoria) guarda la memoria en PDF. El nombre que propone es `MEMORIA DE CÁLCULO NOMBRE DEL PROYECTO.pdf`, todo en mayúsculas, con el nombre de «Datos del proyecto» (sin nombre, el del archivo de la memoria). Se quitan los caracteres que Windows no deja en un nombre de archivo.

- **Con Word** (lo normal): CadLink arma el mismo Word que «Word», Word lo abre escondido, actualiza los campos, el índice y el índice de figuras, y lo exporta a PDF (`WordPdf.cs`, `ExportAsFixedFormat`). El PDF queda idéntico al Word: mismas páginas, mismos números en el índice. Word se cierra al terminar si no tenías otro documento abierto.
- **Sin Word**: el PDF sale de la vista previa (WebView2, `PrintToPdfAsync`) en hoja carta sin márgenes extra; los saltos de página son los de la vista previa y el índice puede no traer los números de página.

## La hoja como app (como MDOC Viento)

Cada hoja de cálculo se ve como una aplicación y no como la cuadrícula de Excel. Los cálculos los hace CadLink en código («Cálculo en CadLink»), con la lógica de las fórmulas del libro: dan lo mismo que Excel. El libro de Excel no se abre, y «Exportar a Excel» entrega tu libro con su formato, sus macros y los datos que escribiste en la app.

**Cómo se ve.** A la izquierda, las hojas del libro (cada una es un módulo). En medio, los apartados de la hoja como tarjetas («1. DATOS GENERALES Y MATERIALES»). Cada renglón trae su nombre, el dato en una caja (o una lista, si la celda tiene lista en Excel), el resultado, la unidad, la revisión en verde (CUMPLE, OK) o rojo (NO CUMPLE, =>Replantear) y la referencia de la norma. Las tablas (espectros, muros por eje, castillos, desplazamientos) salen como tablas con su encabezado. Los botones de macro de la hoja salen arriba del apartado donde están en Excel; los corre CadLink (al pasar el ratón dice si lo hace CadLink o, si no, por qué lo hace Excel).

**Las gráficas, en vivo.** Las gráficas de la hoja (los espectros ER y EPR, el del cortante basal, los de la NTC 2023...) salen en la app dibujadas por CadLink, con los valores que calcula al momento: al cambiar la zona, el suelo o Q, la gráfica cambia enseguida, como en Excel. CadLink lee cómo es cada gráfica en el libro (`xl/charts/chartN.xml`, `GraficasDeHoja`): tipo, título, de qué celdas sale cada serie, sus colores (con los del tema del libro), los ejes con sus títulos, mínimo y máximo, y la leyenda. No usa la imagen de Excel ni los valores que la gráfica guardó la última vez. Al pasar el ratón muestra el valor de cada serie en ese punto. Cada gráfica va en el apartado donde está en la hoja, antes de la tabla de donde sale.

**Los dibujos de la hoja.** Los croquis de los libros (la zapata con su armado y sus cotas, el tablero de la losa, la escalera, las conexiones de acero, el castillo), sus cuadros de texto, las ecuaciones de Office (la de Mo de los momentos torsionantes) y las imágenes pegadas salen en la app, dibujados por CadLink sin Excel (`CadLink.Memorias/Excel/DibujosDeHoja.cs`, que lee el dibujo de la hoja en DrawingML y lo pasa a SVG):
- Los dibujos que se tocan o se enciman en la hoja (por su caja, con las anchuras de columna y las alturas de renglón del libro) son una figura. Cada figura va en el apartado donde está en la hoja, como las gráficas, a su tamaño (como Excel al 100 %) sin pasar del ancho de la tarjeta. Un croquis de buen tamaño va a un lado de los datos de su apartado y se queda a la vista mientras se recorre («La hoja como app, más interactiva»).
- El dibujo es papel: sale en blanco también en el tema oscuro, con los colores del libro y un borde del color del tema.
- Los **textos ligados** a una celda (la cota que dice «S1 = 6.5 cm» sale de `=C365`) dicen lo que calcula CadLink en ese momento, con el formato de número de la celda: al escribir un dato cambian como un resultado (parpadean en amarillo), sin volver a cargar la página.
- No salen en la app los botones de macro (ya están arriba de su apartado), las formas ocultas ni los controles de formulario. Tampoco las figuras que solo traen marcos o líneas sueltas (una o dos formas sin texto, sin imagen y sin relleno de color): enmarcan o señalan celdas, y en la app las celdas no están donde las dibujó la hoja. Las gráficas salen en vivo, aparte («Las gráficas, en vivo»).
- Qué se dibuja: grupos (también uno dentro de otro), rectángulos, elipses, rectángulos redondeados, líneas, conectores y otras figuras de Office comunes, y los trazos propios; rellenos y líneas con su grueso, color, transparencia y guiones; puntas de flecha (triángulo, óvalo, rombo, abierta) en su extremo y de su tamaño; los colores del tema del libro; giro y espejo; imágenes con su recorte; y el texto con sus márgenes, su alineación, su anclaje, negritas, cursivas, color, letra, subíndices y superíndices. Las ecuaciones se pasan a HTML: fracciones, índices, llaves y paréntesis que crecen, arreglos, raíces y sumatorias.
- El dibujo de cada hoja se hace una vez y se guarda (por libro, hoja y la huella del dibujo y de la rejilla); al escribir datos solo cambian los textos ligados. Conexiones de Acero, la hoja más cargada (411 formas en UNIÓN VIGA-COLUMNA), se dibuja en unos 30 ms la primera vez.

**Cómo se usa.** Escribe un dato y pulsa Enter o cambia de caja: CadLink calcula y cambian solo los valores, sin volver a cargar la página (los que cambiaron destellan y, con el ratón encima, dicen cuánto valían). Pulsa un resultado para ver de dónde sale («La hoja como app, más interactiva»). En una caja también se puede escribir una fórmula («=3.7+0.15»); se calcula y la caja la conserva. «Ver como hoja» cambia a la hoja de Excel tal como sale en la memoria, y «Ver como app» regresa.

**Sirve para los libros que subas después.** Nada está escrito para un libro en particular: la app sale de la hoja misma (`AppDeHoja.cs`):
- un **dato** es una celda sin fórmula que usan las fórmulas, que tiene lista, o un número con el color de los datos de la hoja (el relleno de casi todas las celdas que usan las fórmulas: «celdas verdes = datos»);
- un **resultado** es una celda con fórmula; las fórmulas de puro texto («="t·m"», como pone TRABES sus unidades) son texto;
- el **nombre** del renglón es el texto de la izquierda, la **unidad** un texto corto a la derecha (o el texto del formato de número, «0.0 "kg/m²"»), y lo que sigue es la nota;
- un **título** de apartado es un renglón con un solo texto corto, en mayúsculas o en negritas;
- una **fracción** escrita en dos renglones (el nombre arriba con una raya, el denominador abajo y el resultado combinado en los dos) se lee en uno: «V0/WT»;
- un renglón con cuatro o más valores es de una **tabla**, y también los que le siguen pegados con menos (un castillo al que aún le faltan medidas). Su encabezado son los renglones de textos de arriba (hasta dos, como «LONGITUD DEL MURO» y «L (m)»); la tabla siguiente con las mismas columnas lo repite (EJE Y después de EJE X);
- las hojas con **dos columnas de cálculo** lado a lado (TRABES) se leen como dos paneles: primero el izquierdo y luego el derecho.

Si un libro nuevo usa una función que CadLink todavía no calcula, la app lo avisa y ese libro lo sigue calculando Excel. Si el libro está abierto en tu Excel, la app muestra los valores de Excel en vivo. Las tablas muy largas muestran 300 renglones; completas se ven con «Ver como hoja».

Comprobado en `tools/prueba-memorias` (apartado 6): las 83 hojas visibles de los 11 libros se arman como app, y en la losa, el cortante basal, los momentos torsionantes, TRABES, cadenas y muros se revisan los datos, las listas, las unidades, las revisiones, las fracciones, los paneles, las tablas y los botones. Los dibujos, en el apartado 10 (`DibujosEnLaHoja.cs`): todos los de todos los libros se dibujan sin error y su SVG es XML válido; de las 7 037 formas de las hojas salen 6 941 (las demás son 28 botones de macro, 52 controles de formulario y formas ocultas, y 16 formas vacías que tampoco se ven en Excel); un libro chico armado en la prueba fija con números el grupo con chOff/chExt, las puntas, los guiones, el color del tema, el recorte de una imagen y el texto ligado que cambia al escribir un dato; y en la app, cada figura en su apartado, el papel blanco en oscuro y las hojas sin dibujos igual que antes. Con `dotnet run -- dibujos` se mide cada hoja (formas, milisegundos y KB) y se escribe cada figura como .svg.

## Las macros corren en CadLink (sin Excel)

Los botones de las hojas ya no abren Excel. CadLink lee el código de las macros del libro (sus módulos de VBA, tal como están en el `.xlsm`) y lo corre con su propio intérprete, sobre el mismo cálculo de la app: lo que la macro escribe se ve al momento en la app, y lo que trae de ETABS o SAP2000 llega directo por su API, con la misma `ETABSv1.dll` que usaba Excel. Los `MsgBox` e `InputBox` de la macro salen como cuadros de CadLink. Las macros del libro no cambian: «Exportar a Excel» entrega el libro con sus macros y botones, y en Excel funcionan como siempre.

**Qué hace igual que Excel.**
- El VBA de los libros: `Sub`/`Function`, `ByRef`/`ByVal`, `Optional`, `Type`, arreglos con `ReDim Preserve`, `For`/`For Each`/`Do`/`While`/`Select Case`/`With`, `GoTo`, `On Error GoTo`, `On Error Resume Next`, `Resume Etiqueta`, `Err`, `Collection`, `Scripting.Dictionary`, `VBScript.RegExp`, archivos de texto (`Open`/`Print #`), y las funciones de VBA (`Format`, `Round` bancario, `Val`, `Split`, `InStr`...). Las variables de los módulos duran entre un botón y otro, como con el libro abierto en Excel: la conexión de «Conectar Etabs» la usa «Extraer Modos».
- Lo de Excel que usan las macros: `Range`, `Cells`, `Offset`, `Resize`, `End(xlUp)`, `Rows`/`Columns`, `Value` con arreglos, `Formula` (ajustada en cada renglón), `Font`, `Interior`, `Borders`, `NumberFormat`, alineación, combinar celdas, anchos, altos, ocultar renglones, columnas y hojas, `ClearContents`, `Copy`/`PasteSpecial`, `Find`, `Sort`, `Validation` (listas), `Names`, `WorksheetFunction`, `Application.Calculation`, `StatusBar`, `Application.Run`. Todo eso se guarda en el libro (`styles.xml`, `<cols>`, `<row>`, `<mergeCells>`, `<dataValidations>`, nombres), así que el Excel exportado y la memoria quedan como los dejaría Excel.
- ETABS y SAP2000: `New ETABSv1.Helper`, `CreateObject("ETABSv1.Helper")`, `GetObject(, "CSI.ETABS.API.ETABSObject")` y los mismos de SAP2000; cada objeto se trata por su interfaz (`cSapModel`, `cStory`...) y los resultados `ByRef` (`GetStories`, `GetTableForDisplayArray`) regresan a las variables de la macro.
- `Worksheet_Change`: al escribir un dato en la app, corre la macro de la hoja si la tiene (en CARGAS filtra la tabla; en DATOS de muros acomoda lo que sale en la memoria).

**Cómo se ve.** Mientras corre, la barra de la hoja dice «▶ Corriendo …» y aparece «Detener macro». Al terminar, el libro se guarda solo y la app se actualiza. Si la macro se detiene por un error que no atendió, sale el error como en Excel (número, texto y renglón); lo que alcanzó a hacer se queda, como en Excel. Si una macro se queda dando vueltas en su manejador de errores (pasa en Excel cuando ETABS no está instalado), CadLink la detiene y lo dice.

**Lo que todavía corre Excel.** Antes de correr, CadLink revisa todo lo que la macro llama (`MacrosDelLibro.Revisar`). Si usa gráficas de Excel, formas, Word, formato condicional, o insertar o borrar renglones, ese botón se corre con Excel como antes, y la barra y el globo del botón dicen por qué. De los 60 botones distintos de los libros, 40 corren completos en CadLink: todos los de ETABS de cargas, acero, losas, trabes, zapata, modos (conectar y extraer), muros (pier labels, longitudes, elementos mecánicos, antepechos, distorsiones, mostrar niveles) y de sismo (espectros, TXT, masas modales, cortante basal, centros de masa y rigidez, joints de SAP2000). Los 5 de cadenas empiezan en CadLink y, cuando tienen que insertar o borrar renglones, pasan solos a Excel escondido, como antes. Siguen con Excel los otros 15: IRREGULARIDADES y las distorsiones de sismo (formato condicional), fuerza cortante y diagramas P-M (gráficas), dibujar, animar y girar los modos (gráficas y formas; en la hoja como app los hace CadLink en la página, ver «Los modos de vibrar animados en CadLink») y capturas a Word.

**Cómo está hecho.** `CadLink.Memorias/Macros`: `ProyectoVba` lee `xl/vbaProject.bin` (archivo compuesto MS-CFB y la compresión de MS-OVBA); `Lexico` y `Analizador` leen cada módulo; `Interprete` lo corre; `ExcelVba` y `RangoVba` son Excel sobre `LibroCalculo` y `LibroConFormato`; `ObjetoExterno` habla con la API de CSI por reflexión; `FormatoDeMacro` y `EscritorLibro` guardan el formato. En `CadLink.Etabs`, `ObjetosCsi` da el Helper, el objeto abierto y los tipos de la librería; en la app, `MainWindow.Macros.cs` decide quién corre cada botón y muestra los cuadros.

Comprobado en `tools/prueba-memorias` (apartado 7): los 199 módulos de los 10 libros (23,884 renglones) se leen; el código de cada módulo sale igual al que guardó Excel; las reglas de VBA dan lo que da Excel; una macro de prueba escribe valores, fórmulas, formato, combinadas, anchos, renglones ocultos, una lista y un nombre, y el libro guardado los trae y conserva sus macros. Con `dotnet run -- todos`, cada botón que corre CadLink se corre sin ETABS sobre una copia: los de muros (ACTUALIZAR FILAS, MOSTRAR NIVELES...) terminan como en Excel. En `tools/prueba-macros-etabs`, con un ETABS de prueba: «LLENAR NIVELES DESDE ETABS» de zapata y losa de cimentación llena la tabla con los niveles, pesos y alturas, y regresa las unidades; «MANDAR ESPECTROS A ETABS Y SAP2000» carga las tres funciones por la tabla, con el modelo bloqueado pregunta antes de desbloquear, y conserva las demás funciones.

## Los libros con las NTC 2023

TRABES, LOSA MACIZA, LOSA DE CIMENTACION, LOSA DE ESCALERA, ZAPATA_CORRIDA, «6. Cadenas y Castillos» y
«Rev. Muros.Mampo» se corrigieron para que todo lo que calculan salga de las NTC 2023 (el As mínimo de
TRABES, por ejemplo, era el de 2017). Qué cambió en cada uno, y lo que quedó para decidir, está en
[`diseno-ntc.md`](diseno-ntc.md#los-libros-de-excel-con-las-ntc-2023).

Cómo se hizo, para la próxima corrección de un libro:

1. Un script `tools/ntc2023_*.py` edita el XML de la hoja: solo las fórmulas y los rótulos, en su lugar, sin
   mover celdas. Las macros (`xl/vbaProject.bin`), los botones y los dibujos no se tocan.
2. `tools/recalcular-libro` pone al día los resultados guardados con el motor de CadLink y comprueba que las
   macros queden idénticas y que, vuelto a abrir, CadLink dé lo mismo que quedó guardado.
3. `tools/prueba-memorias` (sección 8) fija cada corrección con el ejemplo del libro.

## Las hojas de cálculo adaptadas de STRUCTURAL DESIGN

Ocho libros nuevos («COLUMNAS DE CONCRETO - NTC 2023.xlsx», «MUROS DE CONCRETO ARMADO», «TRABES DUCTILES», «LOSA
EN UNA DIRECCION», «LOSA EN DOS DIRECCIONES», «ZAPATA AISLADA», «ZAPATA COMBINADA» y «CIMIENTO DE PIEDRA») están en el
catálogo junto a los de la empresa, con sus hojas por omisión. Sus claves no tienen lugar en la memoria modelo: al
agregarlos van al final de su capítulo (las losas en el 3, columnas, muros y trabes en el 4, zapatas y cimiento en el 5). Qué revisa cada uno, cómo
se escriben y cómo se prueban está en [`diseno-ntc.md`](diseno-ntc.md#las-hojas-de-cálculo-del-diseño-libros-ntc-2023).

En la vista de la hoja, los de columnas y muros de concreto armado dibujan el diagrama de interacción 3D en su
apartado (bloque `CadLink_3D`), con botones para girarlo y para pasar de una demanda a otra. En MURO, al final de
«4. ELEMENTOS DE BORDE», va además el recuadro «Refuerzo del muro de concreto armado» con la planta, el detalle del
borde y el alzado (ver «El refuerzo del muro en la vista de la hoja»). Las gráficas de los ocho
cambian de color con el tema de la app (`CadLink_Colores`), y la página de la vista, como toda la ventana, usa en los dos temas la
paleta de STRUCTURAL DESIGN. En la memoria y en Excel van siempre los colores del tema claro.

Comprobado en `tools/prueba-memorias`: en el apartado 3, los ocho en una memoria, cada uno en su capítulo, con sus
tablas, sin errores de Excel y sin las celdas de la vista 3D, y el Word; en el 5, CadLink da en cada uno lo mismo que
quedó guardado; en el 6, la paleta de los dos temas; en el 9, el diagrama 3D dentro de la hoja.

## Trabes de concreto: todas las trabes del modelo de ETABS

En la hoja ETABS del libro de trabes («TRABES DE CONCRETO - NTC 2023», y sus copias con otro nombre, como «TRABES (2).xlsm») hay dos botones más, junto a «Leer trabes seleccionadas» y «Enviar renglón activo a TRABE»: **LEER DE ETABS TODAS LAS TRABES DE CONCRETO** y **CALCULAR TODAS LAS TRABES**. Son de CadLink: salen en la app de la hoja y en la vista como hoja como los demás botones, y los corre CadLink, sin Excel. Sirven para revisar de un jalón todas las trabes del modelo en lugar de mandarlas una por una a la hoja TRABE.

**Cómo se marcan las trabes en ETABS.** En Define → Section Properties → Frame Sections, elige la sección y en sus notas (Notes) escribe «TRABE DE CONCRETO». No importan las mayúsculas, los acentos ni los espacios de más, y puede llevar algo después: «trabe de concreto (eje B)» también cuenta. Se busca como palabras completas. Las contratrabes no entran aunque digan «TRABE DE CONCRETO»: ni «CONTRATRABE DE CONCRETO», ni «CONTRA TRABE DE CONCRETO», ni «Contra-trabe de concreto», ni ninguna nota con CONTRATRABE o con CONTRA antes de TRABE. Se diseñan en su propio módulo, y el cuadro final dice cuántas se saltaron y de qué secciones. Basta con marcar la sección: entran todos los frames que la usan.

**Qué lee.** Con ETABS abierto y el modelo analizado, LEER DE ETABS TODAS LAS TRABES DE CONCRETO:
- toma todos los frames del modelo cuya sección diga «TRABE DE CONCRETO» en sus notas, sin tener que seleccionarlos en ETABS;
- escribe por cada uno el mismo renglón que «Leer trabes seleccionadas», porque lo arma la misma macro del libro (LeerFrame): etiqueta, piso, nombre, sección, b, h, L, Mu(−) izq, Mu(+) y Mu(−) der con su combinación, Vu izq y Vu der, y las envolventes M− y M+ a cada décimo del claro. Usa las combinaciones de D7 (las del grupo de TRABE!F5) y lee en kgf-cm; al terminar, ETABS se queda con las unidades que tenía, también si algo falla a media lectura;
- ordena los renglones por piso, del más alto al más bajo como los lista ETABS, y en cada piso por etiqueta (B2 antes que B10);
- antes de escribir, borra lo leído antes y los resultados de CALCULAR TODAS LAS TRABES (los encabezados se quedan).

Al terminar, un cuadro dice cuántas trabes leyó y cuántas de cada sección («T25X50: 12 · T30X60: 8»), y lo que no leyó, contado y con nombre: las trabes de sección no rectangular (la hoja TRABE calcula secciones rectangulares), las secciones cuyas notas no se pudieron leer y las trabes sin resultados en las combinaciones; también las combinaciones de D7 que no existen en el modelo. Si ETABS está cerrado o el modelo no tiene resultados, da los mismos avisos que las macros del libro y la hoja no cambia. Si ninguna sección está marcada, dice dónde se marcan y tampoco borra nada.

**Qué calcula.** CALCULAR TODAS LAS TRABES manda cada renglón de la hoja ETABS a la hoja TRABE (los mismos renglones y celdas que «Enviar renglón activo a TRABE»), la hoja calcula, y a la derecha de la tabla, de AQ a BD (AP queda vacía), escribe el resumen de esa trabe, con encabezados en el renglón 10 con el estilo de la tabla:

| Columna | Qué dice | De dónde sale en TRABE |
|---|---|---|
| AQ Resultado | CUMPLE si pasan todas las revisiones de la hoja; si no, NO CUMPLE | las fórmulas que dan «<=…» o «=>…» (las que CadLink pinta en verde o rojo) |
| AR No cumple | las que no pasan, con el nombre de su renglón: «MR (-) izq: Replantear aceros · VR: No cumple»; si el nombre se repite, con su celda: «s libre (L92)» | el texto de la revisión |
| AS Corridas sup. | «4 Ø#6» | AN20 |
| AT Bastón sup. izq. / AU Bastón sup. der. | «2 Ø#5 · L = 150 cm» (vacío si no lleva) | AN22 y AN25 / AN24 y AN26 |
| AV Corridas inf. / AW Bastón inf. | | AN21 / AN23 y AN27 |
| AX Estribos | «E Ø#3 @ 15.0 cm (39 pzas)» | AN29 |
| AY Piel | «Sin piel» o «1 Ø#4 por cara (piel)» | AN30 |
| AZ D/C flexión | la mayor de Mu/MR en los dos apoyos y al centro | F37/X43, F39/X46, F41/X49 |
| BA D/C cortante | Vu/VR | X87/X100 |
| BB Δ total, BC Δ adm (cm) | la flecha y la admisible | F154, F156 |
| BD D/C flecha | Δ total/Δ adm | F157 |

Cada trabe parte de la hoja TRABE como estaba: un dato que el renglón no trae (una sección sin b, un Mu vacío) se queda con el de la hoja TRABE, no con el de la trabe anterior. Al final la hoja TRABE queda como estaba antes de calcular, y un cuadro dice cuántas cumplen y cuáles no. Las revisiones se buscan en la hoja y no en una lista fija, así que una revisión que se le agregue al libro también cuenta. Si «Detener macro» la para a medias, los resúmenes que alcanzó a escribir se quedan y la hoja TRABE queda con la última trabe que recibió, como si se hubiera pulsado «Enviar renglón activo a TRABE». La tabla con su resumen se ve completa con «Ver como hoja»; en la hoja como app, cada renglón de la hoja ETABS sale como un renglón de texto, como antes.

**Cuánto tarda.** Con 100 trabes en el ETABS de prueba: leer, entre 0.3 y 0.5 s; calcular las 100, 0.15 s; guardar el libro, 0.1 s. Con ETABS de verdad, leer tarda además lo que ETABS tarde en dar las fuerzas de cada trabe: las pide una por una, como «Leer trabes seleccionadas».

**El libro y sus macros no cambian.** El código de los dos botones es un módulo de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkTrabes.bas`, dentro del ensamblado) que CadLink agrega a las macros del libro solo en memoria, al leerlas (`MacrosDeCadLink`); nunca se escribe en el archivo. El libro se reconoce por sus macros (el módulo ModTrabesETABS con las hojas TRABE y ETABS), no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel» como siempre, llevan en la hoja ETABS lo leído y lo calculado, y sus macros tal cual (el mismo `xl/vbaProject.bin`, byte por byte): en Excel salen sus botones de siempre y no estos dos, que solo existen en CadLink. Si el libro está abierto en Excel, CadLink no corre estos botones y dice que son de CadLink, porque Excel no los tiene. No hace falta otro botón para exportar.

Comprobado en `tools/prueba-macros-etabs` (`Trabes.cs`), con un modelo de prueba de tres pisos: trabes de dos secciones (una con las notas «  trabe  de concreto (eje B) ») y lo que no debe salir (una columna con notas «COLUMNA», un frame sin notas, una viga de acero y tres contratrabes, que el cuadro cuenta); los renglones, comparados con los números calculados aparte de las fuerzas del modelo y con lo que da «Leer trabes seleccionadas» del libro; el orden; lo que se omite y se dice; el resumen de cada trabe, igual al que da la hoja TRABE con esa trabe escrita a mano y al que da después de «Enviar renglón activo a TRABE»; la hoja TRABE como estaba; el `xl/vbaProject.bin` idéntico al de la plantilla; los botones solo en este libro (también en su copia con otro nombre); y el tiempo con 100 trabes.

## El diagrama de interacción en la memoria

Las hojas que traen el diagrama de interacción 3D (el bloque `CadLink_3D`: hoy COLUMNAS DE CONCRETO y MUROS DE
CONCRETO ARMADO) lo llevan también en la memoria, en la vista previa y en el Word, no solo en la vista de la hoja.

**Qué sale y dónde.** En la sección del libro, después de los cálculos de la hoja donde está el ancla (COLUMNA o
MURO; si esa hoja sale en varios rangos, después del último), va una figura numerada como las demás, con su pie y su
lugar en el índice de figuras: «Fig. 4.1 Diagrama de interacción de diseño de la columna de 40 × 50 cm, 4#8 + 6#6».
El pie sale del título del bloque. La figura lleva los dos dibujos de la ventana del diagrama:

- a la izquierda, la superficie de diseño ϕPn–ϕMnx–ϕMny con las demandas en verde (D/C ≤ 1) o en rojo;
- a la derecha, el contorno Mx–My a la Pu de la demanda resaltada, con su Pu y su D/C en el título.

Van con la vista que guarda la hoja en `CadLink_3D_Vista` (azimut, elevación y demanda resaltada, las que dejan los
botones de la vista de la hoja), con las D/C de la hoja y con los colores del tema claro, que son los del papel,
también con la app en oscuro. Los dibuja el mismo motor que la ventana (`VistaDelDiagrama3D` y
`ContornoDelDiagrama`).

**Con qué valores.** Con los que calcula CadLink del libro guardado. Si el libro está abierto en Excel, los datos que
Excel tiene en pantalla (los mismos valores en vivo de las tablas) se escriben en un cálculo aparte del libro y
CadLink recalcula el bloque, que sale de fórmulas de una hoja oculta. Así la figura dice lo mismo que las tablas
aunque Excel no haya guardado. El archivo no se toca. El dibujo se guarda mientras no cambien el archivo ni esos
valores: rehacer la vista previa no lo vuelve a calcular.

**Cómo se quita.** Debajo de «Hojas que salen en la memoria» está la casilla «Con su diagrama de interacción 3D
(figura)». Solo aparece con un libro que trae el bloque. Sin marcar, la sección sale solo con sus hojas, como antes
(`FuenteExcel.Diagramas` en el `.memoria.json`). Las memorias hechas antes no la traen y la figura sale. Si no sale
la hoja del ancla, tampoco sale la figura.

**Si el bloque está mal** (una forma que no existe, sin varillas, una medida que no es número), la sección sale como
antes y la vista previa muestra el aviso con lo que le falta, el mismo de la vista de la hoja. Lo que no impide
dibujar (una D/C de la hoja que no es número) también se avisa.

**Cómo se acomoda.** Los dos dibujos van lado a lado en el ancho útil de la hoja: en los 504 pt de la hoja carta, la
3D de 288 pt y el contorno de 207 pt, 240 pt de alto, a 0.75 pt por píxel del motor. La letra más chica, la de los
números de los ejes, queda de 7.5 pt. En una hoja tan angosta que esa letra quedaría de menos de 6.5 pt, van uno
bajo el otro. Con su pie, la figura nunca pasa de lo alto útil de la hoja (590 pt). La vista previa y el Word usan la
misma disposición (`DiagramaEnLaMemoria`).

**En la vista previa** van los SVG del motor (`SvgDeEscena`), los mismos de la vista de la hoja.

**En el Word** va un EMF que CadLink escribe desde cero (`EmfDeEscena`). Word lo abre sin complementos y lo dibuja
como vector, como las imágenes de Excel: nítido con cualquier zoom, al imprimir y en el PDF. No es un SVG con su PNG
de respaldo porque Word pide el PNG y aquí no hay con qué hacerlo sin paquetes. El EMF usa solo registros de GDI que
cualquier lector conoce:

- el encabezado con su marco en centésimas de milímetro y un aparato de referencia de 100 puntos por milímetro, así
  que cada unidad del dibujo es 0.01 mm;
- brochas, plumas y letras (Arial) en dos casillas cada una: cada objeto se crea, se selecciona y se borra cuando
  ya no está seleccionado;
- `POLYGON16`, `POLYLINE16`, `ELLIPSE` y `EXTTEXTOUTW` con el avance de cada letra. Cada texto va por su línea base
  y alineado a la izquierda, al centro o a la derecha de su punto, como en el SVG.

GDI no tiene transparencia, y la superficie de la pantalla es translúcida. En el EMF:

- cada cara va opaca con el color que da la pantalla en su centro: el blanco y, encima, las caras de atrás que lo
  cubren y la cara misma, cada una con su opacidad;
- la arista de cada cara va mezclada sobre su cara;
- las demandas que quedan dentro de la superficie se pintan tenues, encima de la cara que las tapa, como se ven a
  través de ella;
- el relleno tenue del contorno Mx–My va debajo de la rejilla.

Lo único que no se ve igual que en la pantalla son las aristas de las caras de atrás, que en la pantalla se
transparentan. Cada EMF mide unos 160 KB.

**Cómo se probó.** `tools/prueba-memorias`, apartado 11 (`FiguraEnLaMemoria.cs`; solo, con `dotnet run --
diagrama`). Una memoria con columnas y muros lleva sus dos figuras en su lugar. El Word se abre y lleva cada EMF de
su tamaño. Un lector de EMF hecho para la prueba (`LectorEmf.cs`) lee cada uno completo y revisa:

- el encabezado: firma, bytes, registros, casillas y marco;
- los tamaños de cada registro, múltiplos de 4;
- que cada objeto se seleccione y se borre;
- los polígonos, líneas, círculos y textos de las escenas del motor: cuántos y dónde, a una centésima de milímetro;
- los colores mezclados.

El lector vuelve a dibujar cada EMF en SVG para mirarlo junto al de la vista previa (`diagramas-vista-y-emf.html` en
la salida de la prueba). Más acero, más carga, otra vista de la hoja o los valores de Excel en vivo cambian la figura
y su D/C. Un bloque roto, la casilla apagada, un libro sin el ancla y los 11 libros de la empresa dan la memoria de
antes.

**Lo que no se probó.** No hay Word ni Windows en la máquina de las pruebas: cómo pinta Word el EMF (el suavizado de
las orillas, la letra si falta Arial) se revisó con el lector, no en Word. Son registros básicos de GDI; tampoco se
abrieron en Word para Mac ni en LibreOffice.

## La conexión con ETABS y SAP2000, como STRUCTURAL DESIGN

CadLink se conecta a ETABS y a SAP2000 con la secuencia de STRUCTURAL DESIGN (`ConectorEtabs.conectar`), y es la
misma en todos lados: al leer el modelo, las fuerzas, los piers o los espectros, y en las macros de los libros que
corre CadLink («Conectar ETABS», «Leer trabes seleccionadas», «LLENAR NIVELES», «MANDAR ESPECTROS»…). La secuencia
está en `CadLink.Etabs/EtabsConnection.cs`; las macros llegan a ella por `ObjetosCsi`.

**En qué orden.** Cada paso cuenta solo si entrega el modelo (el `SapModel`); si no, se pasa al siguiente:

1. El Helper de la API de CSI, la librería del programa (`ETABSv1.dll` o `SAP2000v1.dll`, la que está junto al
   programa abierto; en el modo «ETABS 22+», la común `CSiAPIv1.dll`, ver «El modo de conexión: ETABS 21 o
   ETABS 22+»): `GetObject("CSI.ETABS.API.ETABSObject")` (en SAP2000, `CSI.SAP2000.API.SapObject`). Si la
   librería no trae su Helper, el registrado en Windows.
2. El objeto activo: lo que da `GetObject(, "CSI.ETABS.API.ETABSObject")` en VBA.
3. Con varios ETABS abiertos, o si los dos primeros no responden: `GetObjectProcess` con cada proceso de ETABS (o de
   SAP2000) que esté corriendo.
4. El último recurso. Si el programa está abierto pero no se deja enganchar, CadLink busca qué modelo tiene en la
   línea de comandos de su proceso (el `.EDB` o el `.SDB`, que aparece cuando el modelo se abrió con doble clic) y
   pregunta si se abre ese archivo en otra ventana del programa, por la API, solo para leerlo. Abrirlo tarda lo que el
   programa tarde en abrir el modelo y ocupa una licencia mientras la ventana está abierta. Se lee el modelo como está
   guardado en el disco. CadLink nunca guarda sobre el archivo. Esa ventana se usa en las siguientes lecturas y
   botones sin volver a preguntar, y al cerrar CadLink se cierra sin guardar. Si el usuario dice que no, no se abre
   nada. Se abre con el ejecutable del mismo proceso (la misma versión que tiene abierta el usuario) o, si no se deja
   leer, con el instalado: la ruta que tiene registrada la API en Windows, las entradas de «Agregar o quitar
   programas» o las carpetas de siempre, de ETABS 23 a 18 y de SAP2000 26 a 21.

Si el programa no está abierto, no se arranca: no hay nada que leer.

**Las macros de los libros no cambian.** Cuando una macro pide ETABS con `GetObject(, "CSI.ETABS.API.ETABSObject")`
o con `New ETABSv1.Helper` y su `GetObject`, CadLink empieza por esa vía y, si no responde, prueba las demás antes de
que la macro diga «No se encontró ETABS abierto». Si nada responde, la macro recibe lo mismo que en Excel y da sus
mensajes de siempre. Si una macro prueba dos vías seguidas, CadLink pregunta una sola vez por el último recurso.

**Las unidades.** CadLink guarda las unidades que tenía el programa al conectarse y se las regresa al terminar, la
lectura o el botón. Antes, «Conectar ETABS» y «Extraer modos» de MODOS DE VIBRACION dejaban ETABS en Ton-m.

**El modelo que se lee.** CadLink nunca cambia el modelo de la ventana del usuario, porque podría tener cambios sin
guardar. Lee el que esté abierto y lo dice: el nombre del archivo sale de `GetModelFilename`.

**Si no conecta.** El mensaje dice por qué y, debajo, qué respondió cada intento: «ETABS no está abierto», «ETABS está
abierto, pero no se deja enganchar y no se pudo saber qué modelo tiene», «… y no se aceptó abrir ese modelo en otra
ventana», o que no se encontró la librería de la API. Qué revisar en la PC:

- Que ETABS (o SAP2000) esté abierto con el modelo y sin ningún cuadro esperando respuesta.
- Que ETABS y CadLink corran igual: los dos como administrador o los dos normales. Si no, Windows no deja que se
  vean, y tampoco deja leer la línea de comandos de ETABS: así CadLink no puede saber qué modelo ofrecer abrir.
- Con dos o más ETABS abiertos, que el modelo esté en uno solo, o cerrar los que sobran.
- Que la API esté registrada: `RegisterETABS.exe` (o `RegisterSAP2000.exe`), en la carpeta del programa, como
  administrador, una vez por instalación.
- Si CadLink no encuentra la librería, `rutaLibreriaEtabs` en `cadlink.config.json` puede ser la carpeta del programa
  o el archivo `ETABSv1.dll`. Con la ruta de `ETABSv1.dll`, para SAP2000 se busca `SAP2000v1.dll` en esa carpeta y
  después en la del SAP2000 abierto. Antes se cargaba la de ETABS, y SAP2000 no se podía leer. En el modo
  «ETABS 22+» se busca `CSiAPIv1.dll` en esa misma carpeta.
- Para que el último recurso encuentre el modelo, abrir el modelo con doble clic en el archivo. Si se abre desde
  ETABS, su línea de comandos no lo dice.

Se probó en `tools/prueba-macros-etabs` (`Conexion.cs`) con un ETABS y un SAP2000 de prueba (librerías con las firmas
de la API; lo de Windows lo pone la prueba): el orden de las vías; GetObject que falla y GetObjectProcess que entrega
con dos procesos; ETABS cerrado, que no pregunta nada; el modelo de la línea de comandos con y sin permiso; la ventana
que se reusa, que se nota cuando el usuario la cierra y que se cierra sin guardar (nunca se llama a Save y el archivo
queda igual, byte por byte); las unidades que regresan; un modelo pedido distinto del abierto, que no se toca;
SAP2000 con su librería; y las macros del libro que se conectan por la vía de respaldo (LLENAR NIVELES por el Helper
y «Conectar Etabs» de MODOS con el modelo abierto por CadLink). Sin Windows no se probaron: `GetActiveObject`, la
lista de procesos con su ejecutable, la línea de comandos por PowerShell (WMI), el registro, el cuadro de la App ni
un ETABS o SAP2000 de verdad.

## Los modos de vibrar de SAP2000

En la hoja MODOS de MODOS DE VIBRACION, a la derecha de «Conectar Etabs» y «Extraer Modos», hay dos botones más:
**Conectar SAP2000** y **Extraer modos de SAP2000**. Hacen lo mismo que los de ETABS, con el modelo abierto en SAP2000:

- **Conectar SAP2000** se conecta con la secuencia de arriba, llena la lista de casos de carga (la de J10) y pone el
  estado de la conexión en «Conectado (SAP2000)».
- **Extraer modos de SAP2000** lee el caso modal elegido en J10 y escribe lo mismo que «Extraer Modos»: la tabla de
  modos (modo, periodo, UX, UY, RZ, ΣUX, ΣUY y tipo), los modos fundamentales, el diagnóstico y, en la hoja oculta
  _DATOS, el modelo para dibujarlo y animarlo sin SAP2000 abierto: los nudos (nombre y x, y, z en metros), las barras
  y áreas con los índices de sus nudos (los muros marcados), los desplazamientos UX, UY y UZ de cada nudo en cada modo
  (hasta 30) y sus contadores. Lee en Ton-m, como «Extraer Modos», y SAP2000 vuelve a sus unidades al terminar.

MODOS y _DATOS quedan exactamente con la misma forma que con ETABS, porque las cuentas son las del libro:
`CadLinkModos` (un módulo de VBA de CadLink, `CadLink.Memorias/Macros/CadLinkModos.bas`) solo cambia a qué programa se
conecta, y después llama, en el mismo orden, a los procedimientos que usa «Extraer Modos» (ExtraerModos, GuardarModelo,
VolcarModos, DetectarFundamentales, AjustarFilasModos, EscribirDiagnostico, InvalidarDibujo y AjustarValidacionModo).
Sirven con SAP2000 porque las tablas y llamadas que usan son las mismas en las dos API, y las columnas que SAP2000
llama distinto (OutputCase, StepNum, Joint, U1, U2, U3) ya las buscaban por ese nombre. Lo que se anima en la vista de
la hoja es lo que haya en _DATOS, venga de ETABS o de SAP2000.

**Qué hay que revisar en SAP2000.** El modelo tiene que estar analizado con su caso modal. Después de «Conectar
SAP2000», elige en J10 el caso modal (en SAP2000 suele llamarse MODAL; no importan las mayúsculas). Los
desplazamientos de SAP2000 van en los ejes locales de cada nudo, que son los globales salvo que se hayan girado: un
nudo con ejes girados se dibujaría movido en otra dirección. Los mensajes del libro que dicen ETABS («ETABS no devolvio
datos modales…») salen diciendo SAP2000.

**El libro y sus macros no cambian.** Como los botones de CadLink del libro de trabes, el módulo se agrega a las
macros del libro solo en memoria, y el libro se reconoce por sus macros y sus hojas MODOS y _DATOS, no por el nombre
del archivo. El libro guardado y el de «Exportar a Excel» llevan las macros de la empresa tal cual (el mismo
`xl/vbaProject.bin`); en Excel no salen estos dos botones.

Se probó en `tools/prueba-macros-etabs` (`Modos.cs`) con el mismo modelo chico en el ETABS y el SAP2000 de prueba: dos
niveles con columnas, trabes, dos muros, dos losas (una de cinco vértices), 12 modos del caso Modal y otro caso modal
que no se pide. TBL_MODOS, los fundamentales, el diagnóstico y _DATOS se comparan con números calculados aparte del
modelo, y lo que deja SAP2000 con lo que deja ETABS, celda por celda, con los mismos renglones ocultos y las mismas
listas. El `xl/vbaProject.bin` guardado es idéntico al de la plantilla, y los botones salen solo en este libro. Con
SAP2000 cerrado, o con un caso modal que no existe, se avisa y la hoja no cambia.

## Los modos de vibrar animados en CadLink

En el libro MODOS DE VIBRACION, «Extraer Modos» trae de ETABS (o de SAP2000) la tabla de los modos y guarda en la hoja oculta _DATOS el modelo con sus desplazamientos modales. En Excel, los botones «Dibujar Modelo», «Animar / Pausar», «Reiniciar» y las flechas dibujan la deformada en una gráfica. En CadLink, la hoja como app anima la deformada ella misma, sin Excel, en el apartado de la gráfica («Periodos y masa participativa por modo»), justo debajo de sus botones y antes de la tabla de los 60 modos. En Excel y en la memoria sigue la gráfica del libro.

**Qué se ve.** La estructura sin deformar en gris tenue y encima la deformada del modo, oscilando: las barras (columnas, trabes, contravientos) como líneas, los muros y las losas como polígonos rellenos translúcidos, con los colores de STRUCTURAL DESIGN del tema claro u oscuro de la app (`--sb-brand` en las barras, `--sb-wall-conc` en los muros, `--sb-slab` en las losas, `--sb-border-strong` en la estructura sin deformar). En la esquina, los ejes X, Y y Z en rojo, verde y azul, como en la macro. Abajo, el modo con su tipo, periodo y masas («Modo 2 · Traslacional X · T = 0.309 s · UX 77.2 % · UY 3.5 % · RZ 0.3 %»). Al abrir la hoja la animación corre sola con el modo, el factor y la velocidad de la hoja.

**Cómo se usa.**
- La lista de los modos dice cada uno como TBL_MODOS: «Modo 2 · T = 0.309 s · X 77 %» (la dirección con más masa). Los modos sin desplazamientos guardados van apagados y lo dicen.
- «Animar / Pausar» anima o pausa; «Dibujar Modelo» deja la deformada quieta en su amplitud mayor; «Reiniciar» deja todo como al abrir la hoja (la vista 3D, el modo, el factor y la velocidad de la hoja) y anima desde el principio.
- «Factor λ»: el nudo que más se mueve se dibuja a λ veces la altura del modelo de su lugar (0.1 × 15.2 m = 1.52 m en la plantilla), como la macro. «Velocidad»: cuadros por segundo de la macro (la fase avanza 0.25 rad por cuadro; con 30, un ciclo en 0.84 s).
- La vista es ortográfica, con azimut y elevación como el diagrama de interacción. Las flechas giran 15° y 10°. Arrastrar con el ratón gira, con el botón derecho (o con Mayús) mueve, la rueda acerca hacia el cursor y el doble clic vuelve a encuadrar. Las vistas fijas: 3D (la de ETABS, planta 225° y elevación 35°), planta, elevación X (de frente, desde −Y) y elevación Y (desde +X).
- Lo que se elige en la página no cambia el libro: es la vista, como girar. Si el modo, el factor o la velocidad de la hoja (CFG_MODO_ANIMAR, CFG_FACTOR y CFG_VELOCIDAD, en J153:J155, que se escriben en «Ver como hoja») cambian, la animación toma lo que cambió.

**Los botones del libro.** Los de ModDibujo (Dibujar, Animar / Pausar, Reiniciar, Detener y las cuatro de girar) salen dentro del recuadro de la animación, con sus mandos, y la mueven en la página: no van a la ventana ni a Excel, y la página no pone otros que hagan lo mismo. Las flechas de girar se ven como flechas (el libro les pone ⊕ y ⊖ a subir y bajar, que se leerían como acercar y alejar). «Conectar Etabs» y «Extraer Modos» siguen como siempre. En «Ver como hoja» los botones de ModDibujo siguen yendo a Excel, como dice «Las macros corren en CadLink».

**Al extraer.** La página lleva el modelo y sus desplazamientos, y su huella va en la firma de la app: cuando «Extraer Modos» (o cualquier macro) cambia _DATOS o la tabla de los modos, la vista de la hoja se rehace sola con el modelo nuevo. Un modelo extraído de SAP2000 deja _DATOS igual y se anima igual.

**Cómo se reconoce la hoja.** Por los nombres definidos del libro: DAT_NUDOS, DAT_CONEX, DAT_DESPL, N_NUDOS, N_CONEX y N_MODOS_GUARDADOS; la animación va en la hoja de GRAF_ANCLA (sin ese nombre, en la de TBL_MODOS). No importa el nombre del archivo. Si falta uno de esos nombres, la hoja queda como antes, con su gráfica.

**Qué va a la página.** Los nudos que usan los elementos, las barras y las áreas por sus índices, y de cada modo los desplazamientos de cada nudo divididos entre el mayor del modo, en milésimas enteras: en la plantilla (446 nudos, 547 barras, 148 losas y 12 modos con desplazamientos) son 76 KB, y la página pasa de 107 a 131 KB (ya no lleva los 80 KB de series de la gráfica). Con muchos nudos los desplazamientos de todos los modos no caben bien en la página: van el modo de la hoja y los siguientes hasta 400 000 valores (unos 1.2 MB), y una nota dice cuáles no van; para ver uno de esos, se escribe en CFG_MODO_ANIMAR. Con 5 239 nudos y 30 modos van 25 y la página pesa 1.5 MB.

**Lo que se dice y no detiene.** Sin modelo guardado, en lugar de la animación va un aviso: pulsar «Extraer Modos». Un elemento con índices que no son de un nudo, un nudo sin sus coordenadas, más renglones en N_NUDOS que en DAT_NUDOS, un modo de la hoja que no está guardado o un factor que no es número se dicen en una nota y se anima lo demás. En la plantilla, N_MODOS_GUARDADOS dice 30 pero DAT_DESPL solo trae los modos 1 a 12 (las columnas de los demás están vacías): esos 18 van apagados en la lista.

**Cómo está hecho.** `CadLink.Memorias/Calculo/ModosDeHoja.cs` lee la hoja auxiliar (con LibroCalculo, o con los valores de Excel si el libro está abierto en Excel) y arma la parte `ModosApp`; `AppDeHoja` la pone en su apartado en lugar de la gráfica, que ya ni se lee. `CadLink.Memorias/Salida/ModosHtml.cs` escribe el recuadro, sus colores y el script que la anima en un lienzo (canvas 2D). Se eligió el lienzo y no SVG porque cada cuadro mueve todos los nudos: en SVG son miles de nodos con sus atributos cambiados 60 veces por segundo. Medido en Chromium con los mismos elementos: con 2 100, los dos van a 60 cuadros por segundo, pero el script del SVG tarda 2.8 ms por cuadro y el del lienzo 0.6 (con la plantilla, 0.3); con 19 000, el SVG da 1 cuadro por segundo y el lienzo 29. El pintor ordena los muros y las losas por profundidad con la estructura sin deformar, para que no parpadeen al oscilar, y una barra que es borde de un área va justo después de ella, para que el relleno no la tape a medias. En un modelo de miles de elementos, si no se alcanzan 25 cuadros por segundo (en Chromium sin tarjeta de video pasó con 19 000), mientras anima los muros y las losas van sin relleno, y la página lo dice.

Comprobado en `tools/prueba-memorias`, apartado 12 (`ModosEnLaHoja.cs`; solo, con `dotnet run -- modos`; las páginas de ejemplo con `dotnet run -- modos-demo`): la parte en su apartado con los nudos, barras, muros, losas y modos que se leen aparte del XML del libro; los desplazamientos de cada modo en la página contra DAT_DESPL, nudo por nudo; que cambiar _DATOS, extraer otro modelo o correr una macro del libro cambia la firma y la página; los parámetros de la hoja en los valores; los botones; los avisos; el modelo grande; y que las hojas de los demás libros quedan como antes. Con node (`js/pagina.js --modos`): la página carga sin errores, anima y pausa, gira con las flechas y con el ratón, acerca, cambia de modo, de factor y de velocidad, en planta el modo 1 se traslada en Y, el 2 en X y el 3 gira, y ningún botón manda nada a la ventana. Lo que no se pudo probar sin Windows: la animación dentro del WebView2 de CadLink (se vio en Chromium sin pantalla), con la tarjeta de video de la máquina.

## Los apartados de la pestaña Hojas de cálculo

A la izquierda de la pestaña «Hojas de cálculo», los cálculos ya no van en una sola lista: van en apartados, en este
orden.

| Apartado | Cálculos | Pendientes (falta su libro) |
|---|---|---|
| ANÁLISIS DE LA ESTRUCTURA | Análisis de cargas, Viento (MDOC Viento, lleva a su pestaña), Sismo dinámico (MDOC CFE 2015), Modos de vibrar | — |
| SISTEMA DE PISO | Losa maciza (de la empresa), Losa maciza en una dirección, Losa maciza en dos direcciones, Losa de escalera | Losa aligerada, Vigueta y bovedilla, Losacero |
| MUROS ESTRUCTURALES | Muros de carga (Rev. Muros: mampostería y muros de concreto de ductilidad baja), Muros de concreto armado, Cadenas y castillos | — |
| CONCRETO | Trabes de concreto, Trabes dúctiles (Q = 3 y 4), Columnas de concreto | Muros de contención, Ménsulas de trabes |
| ACERO | Vigas de acero, Placa base, Contraventeos, Conexiones ► (subpágina) | Columnas de acero |
| CIMENTACIÓN | Zapata corrida, Zapata aislada, Zapata combinada, Cimiento de piedra, Losa de cimentación | Pilas y pilotes |

Las contratrabes no están: se diseñan en su propio módulo. Un apartado más, «OTROS LIBROS», sale solo si subes un libro
cuyo nombre no dice a qué apartado va (ver abajo).

**Cómo se usa.**
- Pulsa el encabezado de un apartado para abrirlo o cerrarlo (► cerrado, ▼ abierto). Pueden estar abiertos varios a la
  vez. Debajo de su nombre dice cuántos cálculos tiene, cuántos pendientes y cuántos están en la memoria abierta.
- Pulsa un cálculo para abrir su libro, como antes, en su hoja. Debajo de cada cálculo salen los botones de sus hojas;
  pulsa uno para ir a esa hoja. El cálculo elegido lleva una raya azul a la izquierda, y en verde claro va lo que ya
  está en la memoria abierta (el cálculo y sus hojas).
- Al pasar el ratón por un cálculo, el globo dice qué revisa, de qué libro es y a qué capítulo de la memoria va. El
  apartado es para encontrarlo; el capítulo de la memoria es el de siempre: «Análisis de cargas» se elige en ANÁLISIS
  y va al capítulo 1, y la losa de escalera va al capítulo 3, Sistema de piso, como en la memoria modelo.
- Los pendientes van en gris, con un borde punteado, y dicen «Falta su libro de Excel: cuando lo subas a
  Plantillas/Hojas aparece aquí». Pulsarlos solo dice, abajo, qué palabra tiene que llevar el nombre del libro.
- «Editar en CadLink» en una sección de la memoria abre la pestaña con su libro, abre el apartado donde está y marca su
  cálculo.

### Acero y la subpágina de conexiones

Todo lo de acero sale de un solo libro, «Conexiones de Acero.xlsm»: cada cálculo del apartado abre su hoja. Los nombres
y los globos de ayuda resumen lo que dice la hoja PORTADA del libro.

- **Vigas de acero**: REVISION DE VIGAS, VIGAS SECUNDARIAS, VIBRACIONES y ATIESADORES. En la hoja ETABS del libro,
  «LEER DE ETABS TODAS LAS VIGAS DE ACERO» y «CALCULAR TODAS LAS VIGAS» revisan de un jalón todas las vigas de acero del
  modelo con REVISION DE VIGAS (sección «Vigas de acero: todas las vigas del modelo de ETABS»).
- **Placa base**: PLACA BASE.
- **Contraventeos**: CONTRAVENTEO, CONTRAVENTEO X, CONTRAVENTEO V-K y CONTRAVENTEO EXCENTRICO 1 a 3.
- **Conexiones ►** abre una subpágina en el mismo panel, con «◄ Acero» arriba para regresar:
  - **A momento**: Viga–columna con placas en los patines (UNION VIGA-COLUMNA), Viga de sección reducida (RBS),
    Placa de extremo 4E, 4ES y 8ES, Patines y alma soldados (WUF-W), Viga IR a columna OR con diafragmas, y Viga–viga
    soldada a momento.
  - **A cortante**: Viga secundaria a viga primaria con placa simple (CONEXION CORTANTE).
  - **Placas gusset de contraventeos**: las cuatro hojas PLACA GUSSET (una por placa; las cuatro toman sus fuerzas de
    CONTRAVENTEO).

Varias de estas hojas están ocultas en el libro (las conexiones precalificadas, VIBRACIONES, ATIESADORES): desde el
panel se abren igual, y en la lista de hojas de la app aparece la que estás viendo. RESUMEN, ETABS, ACEROS, IMCA5 y
PORTADA siguen en el selector «Hoja». Si eliges otra hoja en el selector o en la lista de la app, el panel marca su
cálculo. Al agregar el libro de acero a la memoria desde cualquiera de sus cálculos entra como siempre: «Diseño de viga
de acero» con REVISION DE VIGAS y RESUMEN, y «Diseño de placa base» con PLACA BASE; las demás hojas (una conexión) se
eligen en su sección de la memoria.

### Cuando subas un libro nuevo

Copia el libro (.xlsx o .xlsm) a `client/src/CadLink.App/Plantillas/Hojas`. Al compilar se copia junto al programa y
entra en el instalador; no hay que tocar nada más. Al abrir la pestaña, CadLink lo pone solo en su lugar por las
palabras de su nombre de archivo (en mayúsculas o minúsculas, con o sin acentos, también en plural):

1. **En el lugar de su pendiente**, con el nombre del pendiente:

   | Pendiente | Palabras del nombre |
   |---|---|
   | Losa aligerada | ALIGERADA, NERVADA o RETICULAR |
   | Vigueta y bovedilla | VIGUETA o BOVEDILLA |
   | Losacero | LOSACERO, LOSA y ACERO, o STEEL y DECK |
   | Muros de contención | CONTENCION |
   | Ménsulas de trabes | MENSULA |
   | Columnas de acero | COLUMNA y ACERO |
   | Pilas y pilotes | PILA o PILOTE |

   Si dos libros llenan el mismo pendiente, el segundo va justo después del primero, con su nombre de archivo.
2. Si no llena un pendiente, **al final del apartado que dicen sus palabras**, revisadas en este orden (el primero que
   coincide gana: «LOSA DE CIMENTACION» va a cimentación y no a sistema de piso, «VIGAS DE ACERO» a acero y no a
   concreto, «MUROS DE CONCRETO» a muros):

   | Apartado | Palabras |
   |---|---|
   | CIMENTACIÓN | ZAPATA, CIMENTACION, CIMIENTO, PILA, PILOTE, CONTRATRABE, DADO |
   | ACERO | ACERO, CONEXION, SOLDADURA, TORNILLO, GUSSET, CONTRAVENTEO, ATIESADOR, ARMADURA, IR, HSS, PTR, MONTEN |
   | MUROS ESTRUCTURALES | MURO, MAMPOSTERIA, CASTILLO, CADENA, DALA, TABIQUE, BLOCK |
   | SISTEMA DE PISO | LOSA, LOSACERO, VIGUETA, BOVEDILLA, ALIGERADA, NERVADA, RETICULAR, ESCALERA |
   | CONCRETO | TRABE, VIGA, COLUMNA, MENSULA, CONTENCION, CONCRETO |
   | ANÁLISIS DE LA ESTRUCTURA | CARGA, SISMO, SISMICO, VIENTO, ESPECTRO, MODO, MODAL, DINAMICO, ANALISIS |

3. Si no dice nada de eso, en **OTROS LIBROS**.

Los archivos temporales que deja Excel al abrir un libro («~$...») no cuentan.

El libro nuevo se abre, se ve como app, se calcula sin Excel, se abre en Excel y se exporta a Excel como los demás. Con
una memoria abierta, al escribir un dato o con «Copia nueva» su copia entra al final de su capítulo: sistema de piso al
3; muros, concreto, acero y otros libros al 4; cimentación al 5; análisis al 2. Su sección lleva el título del
pendiente («DISEÑO DE LOSACERO») o el nombre del archivo, y las hojas visibles del libro. También sale en «Agregar
hoja» de la memoria, marcado «libro nuevo». Lo que ya estaba en la memoria no se mueve.

Para que un libro nuevo tenga su lugar en la memoria modelo, sus hojas por omisión y su texto, hay que darle su entrada
en el catálogo (`CadLink.Memorias/Proyecto/Catalogo.cs`) y ponerla en su apartado
(`CadLink.Memorias/Proyecto/Apartados.cs`), como los demás libros.

Comprobado en `tools/prueba-memorias` (apartado 13, `ApartadosDeHojas.cs`; `dotnet run -- apartados` lo corre solo):
los 20 libros del catálogo tienen su lugar (el de acero en 11 cálculos, uno por hoja); las 22 hojas nombradas existen en
el libro de acero y todas las del libro se alcanzan, salvo las cinco del selector; los pendientes no tienen libro; 20
nombres de ejemplo caen donde deben; un libro nuevo copiado a una carpeta de prueba entra en el lugar de «Losacero», va
al final del capítulo 3 sin mover lo demás, sale en verde y se ve como app; el catálogo de la memoria no cambió. `dotnet
run -- apartados-demo` escribe una maqueta del panel en HTML con los colores de la ventana.

## La paleta de STRUCTURAL DESIGN en toda la ventana

La ventana de CadLink usa ahora, en sus dos temas, los colores de STRUCTURAL DESIGN, los mismos de la página de la hoja
como app: el fondo de la ventana (`--sb-app`), las superficies y las cajas (`--sb-bg`), las tarjetas (`--sb-panel`), las
pestañas sin elegir y la barra de totales (`--sb-chrome`), los bordes (`--sb-border`), el texto y el texto apagado
(`--sb-text`, `--sb-text-dim`), el resalte al pasar el ratón (`--sb-hover-ui`) y lo elegido (`--sb-select-ui`), y el azul
marino de marca (`--sb-brand`) en los botones principales, el foco y la pestaña elegida. En el tema oscuro los títulos van
en el azul claro con que STRUCTURAL DESIGN escribe sobre su barra de título (`--sb-titlebar-dim`). Cambia con el botón
«Tema oscuro» / «Tema claro» de siempre, que se recuerda para la próxima vez.

Se quedan como estaban, a propósito:
- los colores con significado: el rojo, el ámbar y el verde de errores, avisos y CUMPLE en la ventana (son texto
  normal y así se leen bien sobre los fondos; la página usa el verde #2e9d4a y el rojo #dc2626 en negritas), el verde
  claro de lo que está en la memoria y el aviso amarillo de arriba;
- la cuadrícula de captura: sus colores de columna, su tinta oscura y, en el tema oscuro, su gris intermedio;
- el lienzo de las vistas previas, claro en los dos temas (el dibujo va en tinta oscura).

El botón principal, al pasar el ratón, se oscurece en los dos temas. Antes, en el tema oscuro, se aclaraba y su texto
blanco casi no se leía.

El contraste se revisa con `python3 tools/contraste_tema.py` (WCAG: el texto a 4.5:1 o más, el texto apagado a 3:1 o
más); con `--antes OTRO/Tema.cs --html muestras.html` compara con otra versión y escribe una página con las muestras
de color y una ventana chica en cada tema. Todo el texto de la ventana pasa, salvo cuatro casos que ya estaban así y
uno que es el mismo de STRUCTURAL DESIGN: el texto blanco del botón principal en el tema oscuro (3.7:1, antes 3.0:1); el
ámbar de los avisos sobre el fondo claro (3.6:1); y, en el tema oscuro, la tinta oscura de las cuadrículas sin colores de
columna (losas, planos, piers, ETABS y formas especiales) sobre su gris, y la de la celda elegida de cualquier cuadrícula
(1.5 a 2.0:1).

## La hoja como app, más interactiva

Para que la hoja se entienda sin abrir Excel, la vista como app explica cada resultado, marca lo que mueve cada dato y
dice cuánto le falta a cada revisión para no cumplir. Todo sale de las fórmulas del libro, igual en los libros de la
empresa, en los NTC 2023 y en los que subas después. Nada cambia en Excel ni en la memoria: «Exportar a Excel» entrega
tu libro como siempre.

**¿De dónde sale?** Pulsa un resultado (un número en negritas) o una revisión (CUMPLE / NO CUMPLE). Abajo a la derecha
se abre un panel con:
- la fórmula en palabras, con el nombre corto de cada renglón que usa: «q = Carga vertical de diseño al desplante /
  (B / 100)»;
- la misma fórmula con los valores de ahora: «= 6.167 / (80 / 100)»;
- el resultado con su unidad: «= 7.71 t/m²»;
- la nota del renglón (el inciso de la norma que trae la hoja);
- «Lo que usa»: cada dato con su valor y «ir al dato», y cada resultado con «¿de dónde sale?» para seguir la cuenta
  hacia atrás. Con «‹» regresas al resultado anterior;
- «Depende de N datos de esta hoja», también los que usa de forma indirecta. Pulsa uno para ir a él.

Cómo se escribe la fórmula:
- El nombre corto sale de la etiqueta del renglón: «Ancho de la base (desplante), B» se llama «B»; «Carga última, Pu =
  FCM·(CM + dala) + FCV·CV» se llama «Pu». Si la etiqueta no trae símbolo, va su principio («Peso de la dala»). Los
  nombres definidos del libro (cp_B, za_c_q…) se cambian por el renglón al que apuntan.
- Una celda que no está en la app (otra hoja, una hoja oculta como _AUX, una columna oculta) sale como «Hoja!Celda»,
  con su valor en la fórmula con valores. En una tabla, una celda de otro renglón lleva el nombre de su renglón entre
  corchetes.
- Las funciones van con su nombre del Excel en español, el de la barra de fórmulas: SI, Y, O, MAX, MIN, RAIZ,
  BUSCARV, INDICE, CONTAR.SI, REDONDEAR.MAS… Los signos van como se escriben a mano: «·» para multiplicar, «−»,
  «≤», «≥», «≠» y «²».
- Una fórmula larga se parte: los argumentos de un SI, uno abajo del otro; una suma larga sigue en el renglón de
  abajo con su signo.

Mientras el panel está abierto, el resultado va con un marco y lo que usa con un marco punteado. Si cambias un dato, el
panel se pone al día solo y dice cuánto valía antes. Pulsa el encabezado del panel para plegarlo y «×» (o Esc) para
cerrarlo.

**Lo que mueve cada dato.** Pon el cursor en un dato: se marcan en azul los resultados y las revisiones que dependen
de él (también los que dependen de forma indirecta), la barra de arriba dice cuántos son («B mueve 31 resultados y 4
revisiones de esta hoja») y en el índice de la izquierda se marcan con un punto los apartados donde están. Si ningún
resultado de la hoja depende de ese dato, la barra lo dice.

**Lo que cambió con el último dato.** Al escribir un dato, los valores que cambiaron destellan un momento y se quedan
subrayados con puntos hasta el dato siguiente. Con el ratón encima dicen cuánto valían: «antes: 7.71 t/m² · cambió
con «B»».

**La D/C de cada revisión.** Junto a cada CUMPLE / NO CUMPLE va una barra con su D/C (demanda entre capacidad). La raya
fina marca el 1.00. Los colores:
- verde hasta 0.90;
- ámbar de 0.90 a 1.00: cumple, pero con menos de 10 % de margen; un cambio chico de cargas o de medidas lo voltea
  (los colores de D/C del diseño de ETABS también cortan en 0.90);
- rojo arriba de 1.00, o si la hoja dice que no cumple.

La D/C sale de la comparación que decide la revisión: «SI(q ≤ r; "CUMPLE"; "NO CUMPLE")» da q/r; «a ≥ b» da b/a; con
Y, la mayor; con O, la menor. Así sale también en las revisiones de la empresa («<=OK», «=>2 lechos o paquetes») y en
las tablas de muros (PASA / NO PASA, una raya chica bajo cada uno). Una revisión que da justo 1.00 y cumple es un
requisito que se cumple justo (f'c = 250 contra 250, recubrimiento de 7.5 cm contra 7.5, toda la zapata en contacto):
va en verde y no cuenta para la que gobierna. Una revisión que compara textos («N/A», un tipo de cimiento) no lleva barra.

**La barra de estado.** Arriba, fija al bajar: CUMPLE o NO CUMPLE, cuántas revisiones no cumplen («1 de 27 revisiones
no cumplen») y la que gobierna con su D/C. Gobierna la que no cumple con mayor D/C; si todas cumplen, la de mayor D/C.
Pulsa CUMPLE / NO CUMPLE para ir a la primera revisión que no cumple (o a la que gobierna). «Revisiones» despliega la
lista de todas: primero las que no cumplen y luego de mayor a menor D/C, con su apartado. Pulsa una para ir a su
renglón. El «Estado global» de la hoja no se cuenta dos veces: es el resumen de las demás. En el bloque RESULTADO de
la hoja se agrega el renglón «Revisión que gobierna», salvo que la hoja ya lo traiga, como ZAPATA AISLADA.

**El índice de los apartados.** A la izquierda, bajo la hoja elegida, van sus apartados con cuántas revisiones cumplen
(en verde) y cuántas no (en rojo). Pulsa uno para ir a él. Al bajar por la hoja se resalta el apartado que estás viendo.

**El croquis junto a sus datos.** Un croquis de buen tamaño (la planta del tablero de la losa, las elevaciones de las
conexiones de acero) va a un lado de los datos de su apartado y se queda a la vista mientras recorres ese apartado,
hasta la mitad del ancho de la tarjeta. En una ventana angosta (menos de 1180 px) va arriba de los datos. Las
ecuaciones y los cuadros de texto chicos siguen en su lugar.

**Lo que hay que saber.**
- Con el libro abierto en tu Excel (ahí calcula Excel), el panel no da los valores de otras hojas y las revisiones van
  sin barra: los valores de CadLink podrían no ser los de Excel.
- Una función que elige su rango al calcular (DESREF, INDIRECTO) cuenta solo lo que tiene escrito. Lo que mueve el dato
  puede quedarse corto en esas celdas.
- En las tablas sin encabezado (las de cortante de Rev. Muros) el nombre corto es la letra de la columna («N ≤ AY»).
- Lo que no cambia con los datos (los nombres, las fórmulas en palabras, la red de qué depende de qué) se saca la
  primera vez que abres la hoja: de 1 ms a 0.2 s, según la hoja. Al escribir un dato solo se ponen al día los valores y
  las D/C, en menos de 40 ms en las hojas más grandes (Rev. Muros, el análisis sísmico, el diagrama de columnas).

Comprobado en `tools/prueba-memorias` (apartado 13, `InteractivaEnLaHoja.cs`), con los libros de Plantillas/Hojas:
nombres cortos, funciones en español, fórmulas en palabras de casos conocidos (CIMIENTO DE PIEDRA, TRABES, el diagrama
de COLUMNAS con celdas de otra hoja, ZAPATA AISLADA con la hoja _AUX), la red de dependencias, la D/C de las revisiones
(también las de las tablas), los valores que van con cada cálculo y el tiempo en los libros grandes. El script de la
página se prueba con node (`js/pagina.js --interactiva` y el DOM de `js/dom.js`): pulsar un resultado, ir al dato,
el foco, el destello y el «antes», la barra de estado, la lista de revisiones y el índice.

## Muros de concreto armado: todos los muros del modelo de ETABS

El libro «MUROS DE CONCRETO ARMADO - NTC 2023» revisa un muro a la vez en las hojas MURO y COMBINACIONES. Su hoja **ETABS** sirve para revisar de un jalón todos los muros de concreto del modelo. Tiene dos botones: **LEER DE ETABS TODOS LOS MUROS DE CONCRETO** y **CALCULAR TODOS LOS MUROS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, junto a las combinaciones que se leen, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «MUROS (2).xlsx».

**Cómo se marcan los muros en ETABS.** Los muros se leen por pier, así que primero cada muro tiene que tener su pier (Assign → Shell → Pier Label). Después, en Define → Section Properties → Wall Sections, elige la sección del muro, pulsa Modify/Show Property y escribe «MURO DE CONCRETO» en sus notas (Notes). No importan las mayúsculas, los acentos ni los espacios de más, y puede llevar algo después: «muro de concreto (eje 3)» también cuenta. También cuenta una sección cuyas notas dicen solo «CONCRETO», que es la nota con que Rev. Muros.Mampo separa los muros de concreto de los de mampostería; así un modelo preparado para ese libro sirve sin cambiarlo. «BLOCK DE CONCRETO» no cuenta, porque es mampostería. Basta con marcar la sección: entran todos los paños que la usan.

**Qué lee.** Con ETABS abierto y el modelo analizado, LEER DE ETABS TODOS LOS MUROS DE CONCRETO escribe un renglón por pier y por piso:
- Pier, piso, Lw y t (los de abajo del pier en ese piso, de ETABS), H (la altura del pier en ese piso), Hm (la altura del muro, del pie del pier en su piso más bajo a su punta en el más alto), f'c (el del material de la sección; si ETABS no lo da, queda vacío y se usa el de la hoja MURO), sección y material;
- Pu máx, Vu máx y Mu máx en el plano y fuera del plano, para darse una idea de cada muro;
- Nu: la menor compresión del muro abajo (sin tensión), para la fricción en la junta de colado. Es conservadora: la norma pide la compresión permanente con el factor que dé la menor (5.7.2.4).

Las fuerzas de cada muro (P, V2, V3, T, M2 y M3 abajo y arriba del pier en cada combinación, como las da ETABS) van a la hoja oculta «_FUERZAS». Se leen las combinaciones de «Combinaciones que se usan», como en la hoja ETABS de TRABES: las del grupo B o las del grupo A, según «Grupo de la estructura». Las que no existen en el modelo se dicen y se omiten. La lectura también escribe «Combinaciones con sismo», con lo que tiene cada combinación en ETABS (un espectro de respuesta, una historia en el tiempo o un patrón de sismo, nunca por su nombre). Se puede corregir a mano antes de calcular.

Los renglones van del piso más alto al más bajo y, en cada piso, por pier (M2 antes que M10). Todo se lee en kgf-cm; al terminar, ETABS se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Antes de escribir se borra lo leído antes y el resumen anterior.

Al terminar, un cuadro dice cuántos muros leyó y de qué secciones, y lo que no leyó, contado y con nombre:
- los muros sin la marca (de mampostería, o de concreto sin marcar);
- los piers con áreas de secciones distintas (otro espesor u otro material, o unas con la marca y otras sin ella), porque la hoja MURO es de sección rectangular;
- los paños marcados sin pier (los de un spandrel se ignoran);
- los piers con barras (frames) asignadas al pier;
- los piers cuya sección cambia de abajo a arriba en su piso;
- los muros sin resultados en las combinaciones.

Si ETABS está cerrado o el modelo no tiene resultados, lo dice y la hoja no cambia. Si ningún pier tiene un área marcada, dice dónde se marcan.

**Qué calcula.** CALCULAR TODOS LOS MUROS pasa cada renglón por las hojas MURO y COMBINACIONES, como lo haría uno a mano:
- en MURO pone Lw, t, H, Hm, f'c y Nu; un dato vacío se queda con el de MURO. El armado (malla y elementos de borde), la ductilidad, Q, R', el desplazamiento de la punta y lo demás de MURO son los mismos para todos los muros;
- en COMBINACIONES pone cada combinación abajo y arriba del pier, con los signos de la hoja: Pu = −P, Vu = V2, Mu en el plano = M3 y Mu fuera del plano = −M2. Una combinación de varios valores (una envolvente, un espectro: ETABS da dos renglones en el mismo lugar) entra como dos, la de mayor y la de menor compresión, cada una con los mayores |V2|, |M3| y |M2| de ese lugar. Se llaman como «ENVOL X DIN (abajo, Pmáx)». «Vu por sismo» queda vacío: en ductilidad alta se amplifica todo Vu, que es lo conservador;
- si las combinaciones no caben en los 24 renglones de COMBINACIONES, abajo y arriba se calculan por separado y se junta lo peor de las dos.

El resumen de cada muro se escribe en la misma hoja, de Q a W:

| Columna | Qué dice |
|---|---|
| Q Resultado | CUMPLE o NO CUMPLE (el estado global de MURO), o NO SE CALCULÓ |
| R D/C flexocompresión | la mayor D/C de flexocompresión |
| S Combinación que gobierna | la de esa D/C, como «ENVOL X DIN (abajo, Pmín)» |
| T Ve/VR | la mayor relación de cortante |
| U Combinación que gobierna | la de ese cortante |
| V Elementos de borde | «En los dos extremos», «En el extremo +x», «No se requieren»… y el criterio (por desplazamientos o por esfuerzos) |
| W Revisiones que no cumplen | el nombre de cada revisión de MURO que dice NO CUMPLE, o por qué no se calculó |

Al final MURO y COMBINACIONES quedan como estaban, y un cuadro dice cuántos cumplen y cuáles no. Cada muro tarda unos 0.25 s en el motor de CadLink: 100 muros, menos de medio minuto. La barra de estado dice en cuál va. Si «Detener macro» la para a medias, los resúmenes que alcanzó a escribir se quedan y MURO queda con el último muro que recibió.

Para revisar un muro con detalle (o cambiarle el armado), se pasan sus datos y sus combinaciones a MURO y COMBINACIONES a mano: los números están en su renglón y en «_FUERZAS».

**En la hoja como app** la tabla de muros sale como tabla: Lw, t, H, Hm, f'c y Nu son datos que se pueden cambiar antes de calcular, y el resultado sale en verde o en rojo. Para no imprimir mil renglones vacíos, la lectura lleva el área de impresión de la hoja ETABS hasta el último muro.

**El libro sigue sin macros.** El código de los dos botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkMuros.bas` y `CadLinkEtabs.bas`, dentro del ensamblado) que CadLink agrega al libro solo en memoria. El libro se reconoce por sus hojas y sus nombres definidos, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», es el mismo .xlsx con lo leído y lo calculado: en Excel se ve la hoja ETABS con su resumen (y la hoja oculta _FUERZAS), sin estos botones, que solo existen en CadLink. Si el libro está abierto en Excel, CadLink no los corre y dice que son de CadLink.

Comprobado en `tools/prueba-macros-etabs` (`Muros.cs`) con un modelo de prueba de tres pisos: muros de dos espesores y dos concretos, uno con dos secciones iguales y piers desordenados, y lo que no debe salir (mampostería, concreto sin la marca, secciones distintas, un pier con una barra, uno que cambia de sección, uno sin fuerzas, un paño sin pier, un spandrel y las losas). Cada renglón y cada fuerza se comparan con números calculados aparte de las fuerzas del modelo. El resumen de cada muro se compara con el que da MURO con ese muro escrito a mano y con el motor de muros de CadLink (CadLink.Diseno). También se comprueban MURO y COMBINACIONES como estaban, las unidades y la selección de ETABS de vuelta, los avisos, más de 24 combinaciones, el libro guardado sin macros, la tabla en la app y el tiempo con 40 muros.

## El modo de conexión: ETABS 21 o ETABS 22+

CadLink le habla a ETABS y a SAP2000 por la librería de la API de CSI, la misma que tus macros de Excel tienen como
referencia. Hay dos librerías, y el modo dice con cuál empieza CadLink:

| Modo | Librería | Para |
|---|---|---|
| **ETABS 21** (por omisión) | `ETABSv1.dll` con ETABS y `SAP2000v1.dll` con SAP2000: la de cada programa, la de siempre | ETABS 21 o anterior, SAP2000 25 o anterior |
| **ETABS 22+** | `CSiAPIv1.dll`: la librería común de CSI, la misma para ETABS y SAP2000, en la carpeta del programa (por ejemplo `C:\Program Files\Computers and Structures\ETABS 22\`) | ETABS 22 o más reciente, SAP2000 26 o más reciente |

**Qué modo usar.** Con ETABS 21, deja «ETABS 21». Con ETABS 22 o 23, usa «ETABS 22+». No hay que acertarle: si la
librería del modo no está o no conecta, CadLink prueba la otra y te dice con cuál se conectó.

**Dónde se cambia.**

- En la barra de arriba, junto a «Tema oscuro», hay un botón que dice el modo en que estás: «ETABS 21» o «ETABS 22+».
  Un clic lo cambia al otro y la barra de estado de abajo dice el modo nuevo. Al pasar el ratón encima, el globo
  explica cada modo.
- En el menú **ETABS / SAP2000**, al final, están las dos opciones («Modo ETABS 21 o anterior» y «Modo ETABS 22 o más
  reciente»), con la palomita en la de ahora.

CadLink recuerda el modo para la próxima vez. Lo guarda en `conexion-csi.json`, en la misma carpeta que
`preferencias.json` (la del tema): `%LOCALAPPDATA%\CadLink`. Es de tu PC, no del trabajo: abrir el archivo .clk de un
compañero no te cambia el modo.

**A qué le aplica.** A todo lo que se conecta a ETABS o SAP2000:

- leer el modelo, las plantas, los piers, las fuerzas y los espectros;
- las macros de los libros que corre CadLink, como «Conectar ETABS» y «Extraer Modos» de MODOS DE VIBRACION, o «LLENAR
  NIVELES» de ZAPATA CORRIDA.

Las macros no cambian: lo que escriben con la librería de ETABS (`New ETABSv1.Helper`, `ETABSv1.cSapModel`…) CadLink lo
resuelve con la librería del modo. «Exportar a Excel» sigue entregando el libro con sus macros de siempre.

**Probar conexión** (menú ETABS / SAP2000 o el botón de la pestaña) dice:

- el modo;
- la librería que se usó, con su archivo, su versión y su carpeta;
- el programa con su versión, si la API la da;
- el modelo abierto y por dónde se conectó.

Si CadLink tuvo que usar la librería del otro modo, también lo dice, por ejemplo: «No se encontró CSiAPIv1.dll, la
librería del modo ETABS 22 o más reciente: CadLink se conectó con la de ETABS 21 o anterior (ETABSv1.dll)». Ese mismo
aviso sale arriba del resumen de «Leer modelo» y en la bitácora de la macro. Si te sale siempre, cambia el modo con el
botón de la barra para que empiece por la librería que sí conecta.

**Si no conecta.** El mensaje dice qué librerías se probaron y dónde está cada una. Si no encontró ninguna, dice qué
archivos buscó y en qué carpetas. Qué hacer:

1. Si no encontró ninguna librería: abre ETABS (o SAP2000) antes de conectar, porque CadLink busca la librería junto al
   programa abierto. Si aun así no la encuentra, escribe la carpeta del programa en `cadlink.config.json`, en la clave
   `rutaLibreriaEtabs` (por ejemplo `C:\Program Files\Computers and Structures\ETABS 22`). En esa carpeta CadLink busca
   la librería de los dos modos.
2. Si encontró las librerías pero no se conectó, revisa lo de siempre:
   - el programa abierto, con el modelo y sin ningún cuadro esperando respuesta;
   - ETABS y CadLink corriendo igual: los dos como administrador o los dos normales;
   - la API registrada con `RegisterETABS.exe` (o `RegisterSAP2000.exe`), en la carpeta del programa, como
     administrador.

   Ver «La conexión con ETABS y SAP2000, como STRUCTURAL DESIGN».
3. Cambiar de modo no hace falta para que CadLink pruebe la otra librería: ya prueba las dos. El modo solo decide con
   cuál empieza.

Se probó en `tools/prueba-macros-etabs` (`ModoDeConexion.cs`) con un ETABS, un SAP2000 y una librería común de prueba.
No se probó con un ETABS 22 de verdad: el nombre interno de los tipos de `CSiAPIv1.dll` no viene en la documentación
pública de CSI, así que CadLink los busca también por su nombre corto.

## Correcciones al diseño de CadLink (motor NTC 2023)

Al comparar el motor de diseño de CadLink con las hojas de cálculo NTC 2023 aparecieron fallas en el motor.
Aquí está qué estaba mal, qué cambia en los resultados y qué se hizo en las hojas que lo copiaban. Las
cuentas siguen siendo las de las NTC 2023 y cada cambio cita su inciso en el código.

### Zapatas de esquina y de lindero que salían «sin equilibrio»

El método rígido (zapata rígida sobre un suelo que no toma tensiones) no llegaba a su tolerancia cuando la
resultante quedaba cerca de un borde, a menos de ~15 % del lado. Esa tolerancia se medía contra la presión
media P/A, que en esos casos es 10 a 100 veces menor que la presión real. La zapata salía «sin equilibrio»
aunque la resultante estuviera dentro, y sin revisión de capacidad de carga en esa combinación. Le pasaba
al triángulo de presiones de toda la vida (ex/B = 0.45) y a 15 de los 90 casos de la prueba de la hoja.

Ahora el cálculo se hace con el origen en la resultante y se acepta la presión que equilibra la carga. Hay
equilibrio siempre que la resultante cae dentro de la zapata, y la presión es la de las fórmulas cerradas:
2P/(3·L·(B/2 − e)) en el triángulo y 6P/(16·s·t·B·L) en la esquina. Ejemplo: zapata de esquina de
2.0 × 2.0 m con 40 t y 8 t·m en cada dirección. Antes decía «sin equilibrio»; ahora qmáx = 507 t/m², y lo
que no cumple es la capacidad de carga.

### El dimensionamiento automático de la zapata aislada ya no engorda la zapata

Proponer subía el espesor cuando fallaba la franja central de 9.4.7.8. Esa falla se arregla con más
varillas en la franja, no con espesor. Con el ejemplo de la hoja ZAPATA AISLADA proponía
240 × 260 × 115 cm (7.2 m³). El problema estaba en el conteo: suponía que la franja central se lleva la
fracción a1/a2 de las varillas, y con pocas varillas las dos de las orillas caen fuera de la franja. Ahora
cuenta una por una las varillas que caen en la franja, como la revisión, y una falla de la franja ya no
sube el espesor. El mismo ejemplo da 230 × 250 × 60 cm (3.5 m³); el espesor lo pide el cortante.

### El relleno no está encima de la columna (zapatas aisladas y combinadas)

ΣQ·FC contaba el relleno (y el firme o piso sobre él) solo fuera de la columna. Las cuentas del concreto,
en cambio, lo restaban en toda el área, también bajo la columna. Ahora cada columna entra al cuerpo libre
con su carga menos lo que su huella desplaza: P − Δ, con Δ = γr·(Df − h)·Ac, más FC·wp·Ac en la aislada.

- **Zapata combinada:** los diagramas de cortante y momento no cerraban. En el extremo derecho quedaban
  V = −0.29 t y M = −0.74 t·m en el ejemplo, y el error crecía hacia la derecha: el momento positivo en
  el paño derecho de C-2 salía 2.9 % bajo (15.70 → 16.15 t·m). Ahora V = M = 0 en el extremo. En el
  ejemplo, Mu− pasa de 17.09 a 16.91 t·m y el cortante de 26.23 a 26.36 t.
- **Punzonamiento (aislada y combinada):** Vu baja en Δ. En el ejemplo de la aislada pasa de 99.67 a
  99.26 t (D/C 0.688 → 0.686).
- **Excentricidad de zapatas de lindero o de esquina:** el relleno ya no se supone centrado. La resultante
  se acerca un poco al centro: en la zapata de lindero de la prueba, ex pasa de 48.02 a 47.92 cm y
  ΣQ·FC/A' de 50.94 a 50.75 t/m².

Las hojas ZAPATA AISLADA y ZAPATA COMBINADA hacen lo mismo. En DIAGRAMAS, el renglón «En el extremo
derecho» ahora dice 0.00 t y 0.00 t·m.

### Zapata combinada: las dos franjas transversales y las combinaciones sin equilibrio

- Se revisa la franja transversal de cada columna (flexión y acero mínimo). Antes solo se revisaba la de
  mayor momento, aunque la otra, más angosta, podía tener más D/C. Ejemplo: una columna de 60 × 60 con
  140 t y otra de 30 × 30 con 75 t. La de 30 × 30 tiene menos momento (9.0 contra 9.45 t·m) pero más D/C
  (0.41 contra 0.33), y antes no se revisaba.
- Si una combinación no tenía equilibrio, los diagramas de las siguientes tomaban las cargas de la
  combinación equivocada. En una prueba, Mu+ salía de 1 011 t·m en lugar de 16.2 t·m. Ahora cada
  combinación usa sus cargas.

### Columna circular al ras de un borde de la zapata

La sección crítica de una columna circular está a 0.1D hacia adentro del plano tangente (tabla 9.4.7.4).
Con la columna al ras de un borde, esa sección dejaba un «volado» de 0.1D debajo de la propia columna. Su
anclaje no cumplía nunca: no había espacio, −2.5 cm disponibles. Ahora, igual que con una columna
rectangular, del lado del borde no hay volado ni sección crítica. En la hoja también.

### Asentamiento con la capacidad de carga dada por el estudio

Con r (o una presión admisible) del estudio, el motor fijaba la zona I, y el asentamiento se revisaba con
5 cm aunque el predio estuviera en la zona II o III (30 cm, tabla 3.1.1.2.2.3). Ahora se da la zona, como
en la hoja. Ejemplo: δ = 8.0 cm en la zona II. Antes no cumplía; ahora cumple.

### Columnas no restringidas que son inestables

Sin los datos del entrepiso, Fas se estima con la columna sola. Si Pu ≥ 0.75Pc, ese Fas es infinito
(3.3.5.2.5.2). El motor la daba por «estable», con momentos infinitos, y sin revisión de estabilidad en
ese eje. Ahora dice que es inestable, con D/C = Pu/0.75Pc. En la hoja ya era así (D/C 99).

### Losa en dos direcciones

- Si el claro corto que se captura es mayor que el largo, ahora sale NO CUMPLE en «a1 ≤ a2», como en la
  hoja. Antes el cálculo se detenía con un error.
- Sin ninguna carga ya no salen resultados indefinidos.
- La sección controlada por tensión cita 6.7.3.3.1, la de losas en dos direcciones.

### Un error que detenía el cálculo de algunas zapatas

En zapatas donde el acero en blosa (6.7.6.1.2) ocupa todo el lado, el redondeo de medidas dadas en metros
podía detener la revisión con un error, por ejemplo en 2.2 × 2.4 m. Ya no pasa.

### Lo que queda para decidir

- **Cimiento de piedra:** el motor y la hoja no suman el relleno sobre los escarpios a la presión en el
  terreno. 3.4.2.1 pide todas las acciones verticales al nivel de desplante, y en las zapatas sí se suma.
  En el ejemplo serían unos 0.45 t/m (q de 7.7 a ~8.3 t/m²). Tampoco revisan el cortante de 9.3.2.2.
- **Zapata corrida de lindero:** su excentricidad todavía supone el relleno centrado, como la hoja ZAPATA
  LINDERO de la empresa («centrado en la zapata»). Es del lado seguro: sin contratrabe que tome el momento, q
  sale unos 5 % mayor; con la contratrabe no cambia nada.

## El refuerzo del muro en la vista de la hoja

En la vista de la hoja como app, las hojas de muros llevan el recuadro **«Refuerzo del muro»**: un dibujo a escala, con
cotas en cm, de cómo va armado el muro, con el estilo de STRUCTURAL DESIGN (los mismos colores, las cotas con sus marcas
a 45°, las llamadas con su línea guía). Los dibujos van sobre papel blanco también con la app en el tema Noche, como en
STRUCTURAL DESIGN; el marco del recuadro sigue al tema. Pulsa un dibujo para verlo a todo lo ancho, y otra vez para
regresarlo. Nada cambia en Excel ni en la memoria: «Exportar a Excel» entrega tu libro como siempre, con sus macros.

**Dónde sale.**
- **Rev. Muros.Mampo**, hoja **DATOS**: debajo del renglón «Refuerzo horizontal que sale en la memoria» (E69), con el
  muro típico de planta baja.
- **Rev. Muros.Mampo**, hojas **CS-PB, CS-1N, CS-2N…**: debajo de sus renglones 7 y 8 (los del refuerzo), con el muro
  típico de ese nivel. Al final dice cuántos muros del nivel necesitan refuerzo horizontal y cuáles: los que sin
  refuerzo no pasan («DECISIÓN SIN REFUERZO» = NO PASA, Vu > VmR).
- **MUROS DE CONCRETO ARMADO - NTC 2023**, hoja **MURO**: al final de «4. ELEMENTOS DE BORDE».

En las demás hojas y en los demás libros no sale nada.

**Mampostería: varillas en las juntas, malla electrosoldada o las dos.** DATOS E69 elige qué se dibuja, igual que elige
qué sale en la memoria. En la vista, ese renglón sale como nota (no trae su lista), así que el recuadro de DATOS lleva
tres botones: **Malla electrosoldada**, **Varillas en juntas** y **Ambos**. Cada uno escribe su opción en E69, como si la
eligieras en la lista de Excel: CadLink corre la macro del libro que acomoda las hojas CS y vuelve a escribir la página.
Las hojas CS dibujan lo que dice E69; ahí no hay botones.
- **Varillas en las juntas** (NTC-Mampostería 6.5.3): el alzado del muro con sus castillos (barras y estribos, más
  cerrados en H0 de cada extremo), sus dalas, el tabique con su aparejo y las varillas en las juntas a su separación,
  continuas de castillo a castillo y con su doblez a 90° dentro de cada castillo; el corte A-A de la junta (la varilla
  dentro del mortero, hj, la hilada y sh); y la planta del anclaje en el castillo (la sección crítica en la cara del
  castillo, Ldh y lo que da el castillo).
- **Malla electrosoldada** (6.5.4): el alzado con la malla sobre la cara, encima de castillos y dalas, sus fijadores y
  el aplanado de mortero roto en diagonal para ver la malla y el tabique; y el corte B-B en planta de la orilla del muro,
  con la vuelta de la malla alrededor del castillo.
- **Ambos**: las dos láminas, primero la de las varillas.

Cada lámina lleva sus notas con el inciso de la norma y, donde hay una regla que se puede comprobar, su CUMPLE o NO
CUMPLE: la separación de las varillas (no más de 6 hiladas ni de 45 cm), su diámetro (de 3.5 mm a 0.75 hj), fyh (6 000
para varillas, 5 000 para malla), los fijadores (a no más de 45 cm), los calibres iguales de la malla en las dos
direcciones y los estribos de los castillos (no más de 1.5t ni de 20 cm). Estas notas son del dibujo: no cuentan en la
barra de estado ni en el índice, que siguen siendo los de la hoja.

**El muro típico.** Es un detalle típico del nivel, no un muro de la tabla:
- el espesor, el castillo (bc × hc, sus barras y su estribo), la junta hj, f'c y fy son los valores por omisión de DATOS;
- la altura es la H del nivel en «DATOS POR NIVEL»;
- el refuerzo horizontal es el de la hoja CS del nivel (renglones 7 y 8), que es el que la hoja usa en todos sus muros.
  En DATOS va el de la primera hoja CS (planta baja);
- el largo es el mayor que permite la norma entre castillos: el menor de 1.5 H y 4 m, menos hc (6.2.1.1.a).

Las celdas se buscan por su rótulo, no por su dirección. Si falta un rótulo o un dato no es un número, se dibuja con el
valor por omisión y una nota lo dice; el recuadro nunca tumba la vista.

**Muro de concreto armado.** La planta de la sección completa (los elementos de borde con sus barras, sus estribos
encadenados con ganchos de 135° y sus grapas; la malla del alma en una o dos capas), el detalle de un elemento de borde
(con las horizontales que entran a su núcleo) y el alzado del entrepiso de la base. Las varillas son las de la hoja
(_ARMADO) y el arreglo de estribos y grapas es el que revisa la hoja. La cimentación va cortada: la hoja no la revisa.

**Qué lo mueve.** Todo dato que entra al dibujo: en DATOS, las medidas de los castillos y del muro y E69; en las hojas
CS, la malla, las caras y la fluencia; en MURO, Lw, t, H, el armado de la malla y de los bordes. Al escribir el dato, el
dibujo se pone al día sin volver a cargar la página, casi sin tardar más que el resto de la hoja (en DATOS y en las hojas
CS, menos de una décima de segundo por dato). Con «¿De dónde sale?» abierto, el panel sigue abierto mientras el dibujo
cambia.

**Lo que la hoja no revisa (y el dibujo dice).**
- **El anclaje de las varillas en el castillo.** El dibujo compara Ldh (NTC-Concreto 14.4.3.1) con lo que da el
  castillo desde su cara: con varilla #2 y castillo de 15 cm, Ldh = 20.4 cm contra 13.4 cm, y la nota dice NO CUMPLE
  («el doblez no desarrolla fyh»). Rev. Muros no lo revisa.
- **La dala.** DATOS no trae su armado: se dibuja con el del castillo, y la nota lo dice.
- **Muros con otras medidas.** El dibujo es uno por nivel; un muro de la tabla con otro espesor no se dibuja aparte.
- **Desde la vista como app**, en las hojas CS solo se cambian la malla, las caras y la fluencia de la malla. Las
  varillas en las juntas (BB7:BD7 y BB8:BC8) se cambian con «Ver como hoja» o en Excel.
- **MUROS DE CONCRETO ARMADO no tiene malla electrosoldada**, y no se le agregó: se dibuja lo que trae. Ojo con la
  NTC-Concreto 2023: la tabla 2.4.2.2.4.a no permite malla de alambre soldado como refuerzo de flexión y carga axial en
  muros; para cortante sí, en muros con cortante bajo (tabla 6.5.6.1) y, en ductilidad alta, con su nota [6].

El recuadro todavía no va en la memoria de Word: la memoria sigue llevando la imagen de la hoja.

Comprobado en `tools/prueba-memorias` (apartado 14, `RefuerzoEnLaHoja.cs`), con los libros de Plantillas/Hojas tal
cual: dónde va cada recuadro, que las medidas y el refuerzo sean los de las celdas del libro, que lo dibujado (juntas,
alambres, fijadores, estribos, varillas de _ARMADO) cuente lo mismo que una cuenta aparte, las tres opciones de E69, que
cambie al escribir un dato, los datos que no se entienden, los dos temas, que los demás libros queden como antes, y con
node el script del recuadro solo y junto con lo interactivo de la hoja (barra de estado, índice, D/C y «¿De dónde
sale?» iguales con el recuadro y sin él).

## Rev. Muros.Mampo: «LEER TODO DE ETABS»

En el PANEL de Rev. Muros.Mampo, las macros que traen de ETABS los datos de los muros se pulsan una por una: el botón 2 (longitud de muros), el 3 que toque (elementos mecánicos y antepechos), el 7 (distorsiones) y el 4 (actualizar filas), y cada una muestra su cuadro. El botón **LEER TODO DE ETABS** hace todo eso de una vez, con una sola conexión a ETABS y un solo cuadro al final. Es de CadLink: sale en el PANEL a la derecha de la tabla de botones, a la altura de los dos primeros (en la hoja como app, junto a «ASIGNAR PIER LABELS»), y lo corre CadLink, sin Excel. También funciona en las copias del libro con otro nombre, como «Muros Casa Oaxaca (2).xlsm».

**Antes de pulsarlo.** ETABS abierto, con el modelo analizado y los muros nombrados con el botón 1 («ASIGNAR PIER LABELS»: M1X, M2X… / M1Y…) y, si hay antepechos, con el 3a («ASIGNAR SPANDREL A ANTEPECHOS») y el análisis corrido otra vez. Esos dos botones cambian el modelo de ETABS, por eso LEER TODO DE ETABS no los corre: van antes, a mano. Las notas de cada sección de muro (Define → Section Properties → Wall Sections → Notes) dicen su material, como siempre en este libro: uno de la hoja MATERIALES (TABIQUE, TABICON, LIGERO, ADOBE, CANTERA) o CONCRETO para los muros de concreto.

**Qué hace**, con las macros del libro, sin cambiarlas, en este orden:
1. LONGITUD DE MUROS: la longitud y la altura de cada muro por piso (la macro del botón 2).
2. ELEM. MECA.: P, V2, M3, material y espesor de cada muro y piso, con la macro del grupo y del análisis del modelo (la de uno de los cuatro botones 3), y después los antepechos (los spandrels AP1X, AP1Y…) desde la fila 412.
3. ENTREPISO: las distorsiones de los casos SX_DIN y SY_DIN, en la columna C (la macro del botón 7). Solo si el análisis es dinámico y el modelo tiene esos dos casos.
4. Las hojas por nivel: se ven solo los renglones con muro (la macro del botón 4).

El libro queda igual que si se hubieran pulsado esos botones uno por uno. ETABS queda como estaba: el modelo no se cambia, vuelve a sus unidades y a los casos y combinaciones que tenía seleccionados para los resultados.

**Cómo elige el grupo y el análisis.** El libro no tiene una celda que los diga: el factor de carga de DATOS E16 sale del encabezado que deja el botón 3 en ELEM. MECA. LEER TODO DE ETABS los saca de las combinaciones del modelo, las mismas que usa cada botón 3:

| Si el modelo tiene | Usa |
|---|---|
| «1.5 CM + 1.7 CVMAX» | el grupo A |
| «1.3 CM + 1.5 CVMAX» | el grupo B |
| «ENVOL X DIN» y «ENVOL Y DIN» | el análisis dinámico |
| «ENVOL X» y «ENVOL Y» | el análisis estático |

Las cuatro macros usan además «1.4 CARGA MAX». Si el modelo tiene las combinaciones de los dos grupos, LEER TODO DE ETABS pregunta cuál usar, y propone el del último encabezado de ELEM. MECA. («Sí»); lo mismo si tiene las envolventes de los dos análisis. Con «Cancelar» no lee nada. Si no tiene la de ningún grupo, usa el del último encabezado (el B si no hay) y lo dice; igual con las envolventes (el dinámico si no hay encabezado). Si de un análisis tiene las dos envolventes y del otro solo una, usa el que las tiene completas.

**El cuadro final** dice:
- el grupo y el análisis que usó, y por qué (las combinaciones que encontró, o que lo elegiste);
- cuántos muros hay en cada nivel, de qué sistema (mampostería confinada, con refuerzo interior, no confinada, concreto) y si el nivel CUMPLE o NO CUMPLE, con las revisiones que no pasan y cuántos muros cada una (de la hoja RESUMEN; un muro puede contar en varias);
- **Lo que no se pudo**, primero: los errores y avisos de las macros, con el paso en que salieron («ELEM. MECA. (ExportarElemMecanicosB): «Error PierForce ret=1»»), las combinaciones que faltan, si no se leyeron las distorsiones y por qué, y los muros cuyas revisiones dan error;
- **Lo que se hizo**: lo que dijo cada macro, en un renglón («Exportacion completada · Stories: 3 (sin BASE) · Muros X: 2 · Muros Y: 1 · Combinaciones: 4 de 4…»).

Si un paso falla, los demás se hacen igual y el cuadro lo dice. Si ETABS está cerrado o el modelo no tiene resultados, sale un solo cuadro que lo dice y no se lee nada. Las preguntas (el grupo, el análisis) salen en su momento. Mientras corre, la barra de estado dice en qué paso va.

**Si algo no sale:**
- *«No se encontró ETABS abierto» o «El modelo no tiene resultados»*: abre el modelo en ETABS y córrelo (Run Analysis) antes de pulsar.
- *Un nivel con muros que no aparece, o «RESUMEN no tiene muros»*: los muros tienen que tener pier label con X o Y en el nombre (M1X, M1Y: botón 1 del PANEL); ELEM. MECA. separa por ahí los de cada dirección.
- *«Muros con error en sus revisiones (RESUMEN no los cuenta)»*: las revisiones de esos muros (hojas CV, CS, FC o MC del nivel) dan #N/A, y RESUMEN no cuenta un error como «NO PASA», así que el nivel podría decir CUMPLE. Casi siempre es el material: las notas de la sección de muro en ETABS tienen que ser un material de la hoja MATERIALES (TABIQUE…) o CONCRETO. Corrige las notas en ETABS y vuelve a pulsar.
- *«el modelo no tiene «1.4 CARGA MAX»…»*: la macro leyó con las combinaciones que encontró (dice cuántas de 4). Revisa los nombres de las combinaciones en ETABS: tienen que ser exactamente los de la tabla.
- *«No existe la combinacion 'CM + CVINST' (DATOS E53)»*: es el aviso de la macro de siempre. Las hojas CS usan entonces |Pmáx| entre el factor de la combinación que rige; crea esa combinación en ETABS o escribe en DATOS E53 la de servicio que tengas.
- *«Distorsiones: no se leyeron»*: con análisis estático, o sin los casos SX_DIN y SY_DIN, pulsa el botón 7 «DISTORSIONES DESDE ETABS» del PANEL, que pregunta qué casos usar.
- *Ningún antepecho*: solo se leen los spandrels AP1X, AP1Y… con resultados (botón 3a y el análisis corrido después).
- *Se eligió el grupo o el análisis que no era*: vuelve a pulsar y contesta la pregunta, o corrige los nombres de las combinaciones en ETABS. El grupo queda en el encabezado de ELEM. MECA., y de ahí sale el factor de carga de DATOS E16.

**El libro no cambia.** El código del botón es un módulo de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkMampo.bas`, con lo de conexión de `CadLinkEtabs.bas`) que CadLink agrega al libro solo en memoria. El libro guardado, y el que entrega «Exportar a Excel», lleva las macros de la empresa tal cual (el mismo xl/vbaProject.bin): en Excel no sale este botón y los del PANEL funcionan como siempre.

Comprobado en `tools/prueba-macros-etabs` (`Mampo.cs`) con un modelo de prueba de tres pisos: dos muros de mampostería en X, uno de concreto en Y y un antepecho, con las distorsiones de SX_DIN y SY_DIN. ELEM. MECA., LONGITUD DE MUROS, ENTREPISO, RESUMEN y las 18 hojas de los tres niveles quedan iguales, celda por celda y renglón oculto por renglón oculto, que pulsando los botones 2, 3, 7 y 4 uno por uno, que muestran seis cuadros: el botón muestra uno y se conecta una vez. También se comprueba que pregunta solo cuando el modelo tiene de los dos (y «Sí», «No» y «Cancelar»), ETABS cerrado o sin analizar, una macro que falla, una combinación que falta, el análisis estático, los muros con error en sus revisiones, las unidades y la selección de ETABS de vuelta, y el libro guardado con sus macros intactas.

## Columnas de concreto: todas las columnas del modelo de ETABS

El libro «COLUMNAS DE CONCRETO - NTC 2023» revisa una columna a la vez en las hojas COLUMNA y COMBINACIONES. Su hoja **ETABS** sirve para revisar de un jalón todas las columnas de concreto del modelo. Tiene dos botones: **LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO** y **CALCULAR TODAS LAS COLUMNAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, junto a las combinaciones que se leen, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «COLUMNAS (2).xlsx».

**Cómo se marcan las columnas en ETABS.** En Define → Section Properties → Frame Sections, elige la sección de la columna, pulsa Modify/Show Property y escribe «COLUMNA DE CONCRETO» en sus notas (Notes). No importan las mayúsculas, los acentos ni los espacios de más, y puede llevar algo después: «columna de concreto (eje B)» también cuenta. Se busca como palabras completas. Basta con marcar la sección: entran todas las barras verticales que la usan, una por piso.

**El armado de ETABS (opcional).** Si la sección tiene su armado en ETABS para revisar (Modify/Show Rebar: «P-M2-M3 Design (Column)», rectangular, con estribos, y **«Reinforcement to be Checked»**), CadLink lo usa: la varilla longitudinal, las barras de cada cara, el estribo, las ramas en cada dirección y el recubrimiento. Si es **«Reinforcement to be Designed»** (lo que ETABS trae por omisión), o la varilla no es de las de la hoja (#3 a #12; el estribo, #2.5 a #5), se usa el armado de la hoja COLUMNA, y el cuadro final dice de qué secciones y por qué. La separación de los estribos (so en los extremos, s en el centro y lo) es siempre la de COLUMNA: ETABS guarda una sola separación.

**Qué lee.** Con ETABS abierto y el modelo analizado, LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO escribe un renglón por columna y por piso:
- columna (su etiqueta, como «C3»), piso y sección;
- b y h: b es t3 (Depth) y h es t2 (Width) de ETABS. Es la misma regla que en el resto de CadLink: b va en x, sobre el eje local 2 de la columna, y h en y, sobre el eje local 3;
- L, de nudo a nudo, y H, la altura libre: L menos el peralte de la trabe más peraltada que llega al nudo de arriba de la columna. Es la H de la NTC, hasta la cara inferior de la viga más peraltada. Sin trabes arriba (una losa plana, una columna de doble altura), H es L: corríjala si hace falta;
- f'c: el del material de la sección. Si ETABS no lo da, queda vacío y se usa el de COLUMNA;
- planta baja: SI si no tiene columna abajo y arranca en un apoyo (también en una cimentación escalonada) o en la cota más baja de las columnas. Tercio inferior: SI si arranca en el tercio de abajo de la altura de la estructura (cuenta en ductilidad baja);
- el armado de ETABS, si es para revisar: varilla, barras en cada cara b y en cada cara h (con las esquinas, como en ETABS), estribo, ramas en x y en y (con las dos del estribo) y recubrimiento libre al estribo. Vacío si se usa el de COLUMNA;
- Pu máx, Mux máx y Muy máx, para darse una idea de cada columna.

Las fuerzas de cada columna (P, V2, V3, T, M2 y M3 en sus dos extremos en cada combinación, como las da ETABS) van a la hoja oculta «_FUERZAS». Se leen las combinaciones de «Combinaciones que se usan», como en la hoja ETABS de TRABES y de MUROS: las del grupo B o las del grupo A, según «Grupo de la estructura». Las que no existen en el modelo se dicen y se omiten. Use las combinaciones de diseño (las envolventes), no un caso de espectro solo: ETABS da sus valores sin signo. La lectura también escribe «Combinaciones con sismo», con lo que tiene cada combinación en ETABS (un espectro de respuesta, una historia en el tiempo o un patrón de sismo, nunca por su nombre). Se puede corregir a mano antes de calcular.

Los renglones van del piso más alto al más bajo y, en cada piso, por etiqueta (C2 antes que C10). Todo se lee en kgf-cm; al terminar, ETABS se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Antes de escribir se borra lo leído antes y el resumen anterior.

Al terminar, un cuadro dice cuántas columnas leyó y de qué secciones, de dónde salió el armado, y lo que no leyó, contado y con nombre:
- las barras verticales sin la marca (de concreto sin marcar, de acero);
- las columnas circulares: la hoja COLUMNA es de sección rectangular (revíselas con el motor de CadLink);
- las de otra forma (T, L, Section Designer);
- las barras verticales cuya sección no deja leer sus notas;
- las barras marcadas que no son verticales (más de 1 cm en planta);
- las columnas sin resultados en sus dos extremos.

Si ETABS está cerrado o el modelo no tiene resultados, lo dice y la hoja no cambia. Si ninguna sección tiene la marca, dice dónde se marca.

**Qué calcula.** CALCULAR TODAS LAS COLUMNAS pasa cada renglón por las hojas COLUMNA y COMBINACIONES, como lo haría uno a mano:
- en COLUMNA pone b, h, H, f'c, planta baja, tercio inferior y, si el renglón lo trae, el armado. Un dato vacío se queda con el de COLUMNA. Los estribos (so, s y lo), la ductilidad, el grupo, la esbeltez (restringida o no, k y Fas), el fy y lo demás de COLUMNA son los mismos para todas las columnas;
- en COMBINACIONES pone cada combinación con sus dos extremos, con los signos de la hoja: Pu = −P, Mux = −M2, Muy = M3, Vux = V2 y Vuy = V3. Pu es la de abajo. Una combinación de varios valores (una envolvente, un espectro: ETABS da «Max» y «Min» en cada extremo) entra como ocho, una por cada combinación de signos de P, Mux y Muy, como «ENVOL X DIN (P+ Mx− My+)»: así se revisan los signos más desfavorables (NTC-Sismo 2.5). Es lo mismo que hace el motor de CadLink. Todo el momento se toma como de las cargas laterales: en una columna no restringida lo amplifica Fas, que es lo seguro, porque de una combinación ya sumada no se puede separar;
- si las combinaciones no caben en los 24 renglones de COMBINACIONES (por ejemplo, cuatro envolventes son 32), se calculan en tandas y se junta lo peor. En cada tanda van también la de menor y la de mayor Pu con sismo y la de mayor Pu, para que el cortante por capacidad y el confinamiento usen las cargas de todas.

El resumen de cada columna se escribe en la misma hoja, de W a AE:

| Columna | Qué dice |
|---|---|
| W Resultado | CUMPLE o NO CUMPLE (el estado global de COLUMNA), o NO SE CALCULÓ |
| X D/C flexocompresión | la mayor D/C de flexocompresión biaxial (Bresler) |
| Y Combinación que gobierna | la de esa D/C y dónde: «ENVOL X DIN (P+ Mx− My+), extremo inferior» |
| Z V/VR cortante | la mayor relación de cortante, en x o en y |
| AA Combinación que gobierna | la de ese cortante: «en x: ENVOL X DIN (P− Mx+ My+)» |
| AB Esbeltez | «Estable», «Estable: Pu/0.75Pc = 0.21» o «INESTABLE: Pu/0.75Pc = 1.28»; «H'/r > 100» si pide análisis de segundo orden |
| AC Confinamiento | lo que pide la norma para esa columna: «lo ≥ 145 cm, so ≤ 10.0 cm» |
| AD Revisión que gobierna | la revisión de COLUMNA de mayor D/C, con su D/C |
| AE Revisiones que no cumplen | el nombre de cada revisión de COLUMNA que dice NO CUMPLE, o por qué no se calculó |

Al final COLUMNA y COMBINACIONES quedan como estaban, y un cuadro dice cuántas cumplen y cuáles no. Cada columna tarda menos de una décima de segundo en el motor de CadLink: en la prueba, 40 columnas en 2.5 s. La barra de estado dice en cuál va. Si «Detener macro» la para a medias, los resúmenes que alcanzó a escribir se quedan y COLUMNA queda con la última columna que recibió.

Como la separación de los estribos es la de COLUMNA para todas, una columna de planta baja suele salir NO CUMPLE por «lo ≥ lo requerida» si COLUMNA tiene lo = 60 cm: en planta baja la norma pide H/2. La columna AC dice la lo y la so que pide cada una.

Para revisar una columna con detalle (o cambiarle los estribos), se pasan sus datos y sus combinaciones a COLUMNA y COMBINACIONES a mano: los números están en su renglón y en «_FUERZAS».

**En la hoja como app** la tabla de columnas sale como tabla: b, h, H, f'c y el recubrimiento se escriben; planta baja, tercio inferior, la varilla, el estribo, las barras de cada cara y las ramas se eligen de una lista. Así se puede cambiar un dato o darle armado a una columna antes de calcular. El resultado sale en verde o en rojo. Para no imprimir mil renglones vacíos, la lectura lleva el área de impresión de la hoja ETABS hasta la última columna.

**El libro sigue sin macros.** El código de los dos botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkColumnas.bas` y `CadLinkEtabs.bas`, dentro del ensamblado) que CadLink agrega al libro solo en memoria. El libro se reconoce por sus hojas y sus nombres definidos, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», es el mismo .xlsx con lo leído y lo calculado: en Excel se ve la hoja ETABS con su resumen (y la hoja oculta _FUERZAS), sin estos botones, que solo existen en CadLink.

Comprobado en `tools/prueba-macros-etabs` (`Columnas.cs`) con un modelo de prueba de tres pisos: columnas de tres secciones y dos concretos, una dibujada de arriba hacia abajo, una sobre una trabe, una en un apoyo de un piso de arriba, una de doble altura que sale inestable, armados para revisar y para diseñar, y lo que no debe salir (circular, sin marca, de acero, notas que no se leen, una inclinada, una sin fuerzas). Cada renglón y cada fuerza se comparan con números calculados aparte de las fuerzas del modelo. El resumen de cada columna se compara con el que da COLUMNA con esa columna escrita a mano, con las demandas que arma el motor de CadLink, y con la revisión del motor de columnas (CadLink.Diseno). También se comprueban COLUMNA y COMBINACIONES como estaban, las unidades y la selección de ETABS de vuelta, los avisos, más de 24 combinaciones, el libro guardado sin macros, la tabla en la app y el tiempo con 40 columnas.

## Zapatas aisladas: todas las zapatas de las columnas del modelo de ETABS

El libro «ZAPATA AISLADA - NTC 2023» revisa una zapata a la vez en las hojas ZAPATA AISLADA y COMBINACIONES. Su hoja **ETABS** sirve para revisar de un jalón las zapatas de todas las columnas de concreto del modelo. Tiene dos botones: **LEER DE ETABS TODAS LAS ZAPATAS** y **CALCULAR TODAS LAS ZAPATAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, junto a las combinaciones que se leen, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «ZAPATA AISLADA (2).xlsx».

**Qué apoyos lee.** Un renglón por apoyo: un nudo con reacciones en ETABS (con restricciones o con resortes) donde arranca hacia arriba una sola columna cuya sección es rectangular o circular y dice «COLUMNA DE CONCRETO» en sus notas. Es la misma marca que lee el libro COLUMNAS DE CONCRETO, así que una sola marca sirve para los dos libros. Para marcarla, en Define → Section Properties → Frame Sections, elige la sección de la columna, pulsa Modify/Show Property y escribe «COLUMNA DE CONCRETO» en sus notas (Notes). No importan las mayúsculas, los acentos ni los espacios de más, y puede llevar algo después: «columna de concreto (marco 2)» también cuenta. Basta con marcar la sección: entran todas las columnas que la usan.

No se leen, y el cuadro final los cuenta y los nombra:
- los apoyos a los que llega un muro, aunque también arranque una columna: van en zapata corrida o losa de cimentación;
- los apoyos a los que llega una losa u otra área que no es muro (una losa de cimentación en el modelo);
- las columnas sin la marca (un castillo, una de acero: estas van con placa base y dado);
- las columnas con la marca de otra forma (en L, en T, de Section Designer): la hoja es para columnas rectangulares o circulares;
- las columnas giradas (sus ejes a un ángulo que no es 0°, 90°, 180° ni 270°): la hoja no resuelve columnas giradas;
- las columnas con su punto de inserción fuera del nudo (otro punto cardinal que el centroide, o desplazamientos): la reacción del nudo no es la del centro de la columna. Póngalas en el centroide (Assign → Frame → Insertion Point) o calcule esa zapata a mano;
- los apoyos donde arrancan dos columnas o más, y los apoyos sin columna ni muro.

Una columna que arranca sobre una trabe (sin apoyo) no lleva zapata y no se menciona. Si en el modelo hay contratrabes entre los apoyos, la reacción ya trae lo que ellas toman: la zapata se revisa con lo que le llega a su apoyo.

**Qué lee.** Con ETABS abierto y el modelo analizado, LEER DE ETABS TODAS LAS ZAPATAS escribe en cada renglón:
- la zapata («Z-» y la etiqueta de la columna, que se puede cambiar), la columna, el nudo, su piso y dónde está (X y Y, en m);
- la forma de la columna, sus lados cx y cy (t3 y t2 de la sección, según el giro de sus ejes: con 90° o 270° van al revés) y el f'c de su material (si ETABS no lo da, queda vacío y se usa el de la hoja ZAPATA AISLADA);
- la posición de la columna en la zapata, B, L, h y la parrilla inferior (varilla y separación en x y en y): los de la hoja ZAPATA AISLADA, porque no salen del modelo. Escriba los de cada zapata en su renglón. La posición se elige de la lista: central, de lindero o de esquina;
- Pu máx, la mayor compresión de las combinaciones de diseño, para darse una idea de cada zapata.

Las reacciones de cada apoyo (F1, F2, F3, M1, M2 y M3 en cada combinación, como las da ETABS) van a la hoja oculta «_FUERZAS». Se leen las combinaciones de diseño de «Combinaciones de diseño que se usan» (las del grupo B o las del grupo A, según «Grupo de la estructura», como en la hoja ETABS de MUROS) y las de «Combinaciones de servicio». Las que no existen en el modelo se dicen y se omiten. La lectura también escribe dos datos de cada combinación de diseño, con lo que tiene en ETABS, y se pueden corregir a mano antes de calcular:
- «Combinaciones con sismo»: las que tienen un espectro de respuesta, una historia en el tiempo o un patrón de sismo (nunca por su nombre). Cambian el FR del punzonamiento y del deslizamiento;
- «FC»: el factor de las permanentes, el de la carga muerta en la combinación (1.4 en «1.4 CARGA MAX», 1.1 en una envolvente de combinaciones con 1.1 CM). Es el que se le aplica al peso de la zapata y del piso. Si no se puede saber, se usa el de NTC-Criterios (1.1 con sismo; 1.3, o 1.5 en el grupo A, sin él) y se dice.

Las zapatas van por la elevación de su apoyo y por la etiqueta de la columna (C2 antes que C10). Todo se lee en kgf-cm; al terminar, ETABS se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Si vuelve a leer, lo que escribió en las zapatas que siguen en el modelo (el nombre, la posición, las medidas y el armado) se queda, por su nudo; lo de la columna y las reacciones vuelven a salir de ETABS. Para empezar de cero, borre los renglones antes de leer.

**Qué calcula.** CALCULAR TODAS LAS ZAPATAS pasa cada renglón por las hojas ZAPATA AISLADA y COMBINACIONES, como lo haría uno a mano:
- en ZAPATA AISLADA pone el nombre, la forma y los lados de la columna, su f'c, la posición, B, L, h y la parrilla inferior; un dato vacío se queda con el de la hoja. El desplante, el terreno, los materiales de la zapata, la parrilla superior, las espigas y lo demás son los de la hoja para todas;
- en COMBINACIONES pone cada combinación con los signos de la hoja. La reacción es la fuerza del apoyo sobre la columna; lo que la columna le da a la zapata es lo contrario: P = F3 (positiva en compresión), Mx = M1 (comprime el lado +y), My = −M2 (comprime el lado +x), Vx = −F1 y Vy = −F2;
- una combinación de varios valores (una envolvente, un espectro: ETABS da dos renglones) no dice qué P va con qué momento. Entra con la mayor y la menor P, cada una con los mayores |Mx|, |My|, |Vx| y |Vy|. En la dirección en que la columna no está centrada en la zapata (de lindero, de esquina o desplazada) entra con los dos signos, porque ahí el signo cambia el resultado; centrada da lo mismo con uno que con otro. Se llaman como «ENVOL X DIN (Pmáx, −My)». El cortante va con el signo de su momento, así el momento en el fondo de la zapata es el mayor;
- si las combinaciones no caben en los 12 renglones de diseño o en los 6 de servicio de COMBINACIONES (por ejemplo, una de esquina con varias envolventes), se calculan en tandas y se junta lo peor.

El resumen de cada zapata se escribe en la misma hoja, de V a AD:

| Columna | Qué dice |
|---|---|
| V Resultado | CUMPLE o NO CUMPLE (el estado global de ZAPATA AISLADA), o NO SE CALCULÓ |
| W Presión | ΣQ·FC/A' de la combinación que rige la capacidad de carga, t/m² (con presión admisible, la presión de servicio) |
| X Capacidad | r, la capacidad de carga de diseño, t/m² (con presión admisible, qa) |
| Y D/C terreno | la de la capacidad de carga (o la de la presión de servicio) |
| Z D/C punzonamiento | vu/vcR de la sección y la combinación que rigen |
| AA D/C cortante | la mayor de cortante en una dirección, en x o en y |
| AB D/C flexión | la mayor de flexión en la cara, en x o en y |
| AC Revisión que gobierna | la de mayor D/C, como «D/C = 0.94 · Cortante en una dirección, sección perpendicular a y» |
| AD Revisiones que no cumplen | el nombre de cada revisión de ZAPATA AISLADA que dice NO CUMPLE, o por qué no se calculó |

Una D/C vacía es una revisión que no aplica (por ejemplo, el cortante en una dirección cuando el volado no llega a d). Al final ZAPATA AISLADA y COMBINACIONES quedan como estaban, y un cuadro dice cuántas cumplen y cuáles no. El motor de CadLink calcula 40 zapatas en menos de un segundo. No se calcula una zapata sin reacciones en «_FUERZAS» (vuelva a leer) ni una con una medida que no es positiva; el resumen dice por qué.

Para revisar una zapata con detalle (ver su planta, su punzonamiento o cambiarle la parrilla superior), escriba sus datos en ZAPATA AISLADA y sus combinaciones en COMBINACIONES: los números están en su renglón y en «_FUERZAS».

**En la hoja como app** la tabla de zapatas sale como tabla: la forma, los lados, el f'c, la posición, las medidas y el armado son datos que se pueden cambiar antes de calcular (la forma, la posición y las varillas, de una lista), y el resultado sale en verde o en rojo. Para no imprimir mil renglones vacíos, la lectura lleva el área de impresión de la hoja ETABS hasta la última zapata.

**El libro sigue sin macros.** El código de los dos botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkZapatas.bas` y `CadLinkEtabs.bas`, el mismo del libro de muros, dentro del ensamblado) que CadLink agrega al libro solo en memoria. El libro se reconoce por sus hojas y sus nombres definidos, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», es el mismo .xlsx con lo leído y lo calculado: en Excel se ve la hoja ETABS con su resumen (y la hoja oculta _FUERZAS), sin estos botones, que solo existen en CadLink.

Comprobado en `tools/prueba-macros-etabs` (`Zapatas.cs`) con un modelo de prueba: seis columnas de concreto en sus apoyos (con giro de 0°, 90°, 180° y 270°, una circular y dos f'c), y lo que no debe salir (un castillo, una columna girada, una con su punto de inserción fuera del nudo, una de otra forma, los dos apoyos de un muro, uno de una losa, uno sin columna, uno con dos columnas, una contratrabe y una columna sobre una trabe). Cada renglón y cada reacción se comparan con números calculados aparte de las del modelo. El resumen de cada zapata se compara con el que dan ZAPATA AISLADA y COMBINACIONES con esa zapata escrita a mano y con el motor de zapatas de CadLink (CadLink.Diseno), también una de esquina calculada en dos tandas. También se comprueban las hojas como estaban, las unidades y la selección de ETABS de vuelta, los avisos, el libro guardado sin macros, la tabla en la app, lo que se queda al volver a leer y el tiempo con 40 zapatas.

## Vigas de acero: todas las vigas del modelo de ETABS

El libro «Conexiones de Acero» revisa una viga IR a la vez en la hoja REVISION DE VIGAS (clasificación de la sección, flexión con pandeo lateral, cortante y deflexiones). Su hoja **ETABS** ya traía dos botones del libro: «1. LEER VIGAS SELECCIONADAS EN ETABS» y «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS». Ahora tiene dos más, a su derecha: **LEER DE ETABS TODAS LAS VIGAS DE ACERO** y **CALCULAR TODAS LAS VIGAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «ACERO (2).xlsm».

**Qué vigas lee.** No hace falta seleccionar nada en ETABS ni marcar las secciones: las de acero salen del catálogo de ETABS y casi nunca llevan notas. Se lee cada barra (frame) del modelo que cumple dos cosas:
- su sección es de un material de acero (Steel, o formado en frío) en ETABS;
- ETABS la diseña como viga: su orientación de diseño es «Beam», que ETABS da a las barras horizontales. Es la misma regla que «Solo vigas = SI» (celda C6) del botón 1.

Las columnas y los contravientos (orientación «Column» y «Brace») no se leen; el cuadro final dice cuántos hay. Un larguero inclinado de una cubierta a dos aguas es un contraviento para ETABS. Si quieres que se lea, escribe «VIGA DE ACERO» en las notas de su sección (Define > Section Properties > Frame Sections > la sección > Notes). No importan las mayúsculas ni los acentos, y puede llevar algo más, como «Viga de acero (largueros)». Una barra con una lista de selección automática (Auto Select) se lee con su sección de análisis, la que usó ETABS en el último análisis.

**Qué escribe.** Un renglón por viga, el mismo que escribe el botón 1 si seleccionas esas vigas: etiqueta, piso, nombre, sección, perfil de IMCA5, L, Pu, Vu, Mu+ y Mu− con su combinación, la deflexión con la combinación de servicio (relativa a los apoyos, los desplazamientos de los nudos y la absoluta), L/Δ, Δ ≤ L/240 y las cargas uniformes equivalentes wCM, wCM,d y wCV. Usa las mismas celdas que el botón 1:
- C3: la combinación de servicio para la deflexión;
- C5: las combinaciones de diseño, según el grupo de C4 (con «*», todas menos la de servicio);
- Q3 a Q6: los casos de carga muerta y viva para las cargas equivalentes.

Las combinaciones se buscan sin distinguir espacios ni mayúsculas. Si una combinación de diseño o la de servicio no existe en el modelo, lo dice y no lee nada, como el botón 1. Si falta un caso de Q3 a Q6, lee todo menos las cargas equivalentes y lo dice. En las columnas AA y AB quedan los casos y las combinaciones del modelo, para copiar sus nombres exactos.

Los renglones van del piso más alto al más bajo y, en cada piso, por etiqueta (B2 antes que B10). Todo se lee en kgf-cm. Al terminar, ETABS se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Antes de escribir se borra lo leído antes y el resumen anterior.

**Lo que no lee, contado y con nombre.** Al terminar, un cuadro dice cuántas vigas leyó y de qué secciones. También dice lo que no pudo leer:
- las vigas de acero cuya sección no es IR (ángulos, tubos, canales, joists): la hoja REVISION DE VIGAS revisa perfiles IR;
- las vigas IR cuyo perfil no está en la hoja IMCA5. El perfil se busca con la misma regla del botón 1: «W12X26» es «W - 12'' x 26.07 lb/ft». Un nombre como «IR 305X38.7» no lo reconoce esa regla; para esas vigas usa el botón 1 y elige el perfil a mano;
- las vigas sin resultados en las combinaciones de diseño;
- las secciones cuya forma o material no se pudo leer en ETABS.

Las vigas sin resultados en la combinación de servicio sí se leen, con «sin resultado» en la deflexión, y el cuadro dice cuáles son. Si ETABS está cerrado o el modelo no tiene resultados, lo dice y la hoja no cambia.

**Qué calcula.** CALCULAR TODAS LAS VIGAS pasa cada renglón por REVISION DE VIGAS con las reglas del botón 2:
- escribe la identificación, Mu (|Mu| máx), Vu, L y el perfil;
- si la viga tiene deflexión de ETABS, escribe «ETABS» como origen de la deflexión y la deflexión relativa;
- lo demás (el acero, E, Cb, las cargas, el tipo de construcción) se queda como lo tiene la hoja, igual para todas las vigas.

**Lb.** El botón 2 tampoco cambia Lb: es la que tenga REVISION DE VIGAS, la misma para todas las vigas. La única excepción es una viga más corta que esa Lb, que se revisa con Lb = L. Lb decide la flexión. Por ejemplo, las 65 vigas W12X14 de 4.47 m que trae la plantilla no cumplen con Lb = 445 cm, por pandeo lateral elástico. Con Lb = 50 cm, que es un patín con soporte lateral continuo de la losa, cumplen todas. Antes de calcular, escribe en REVISION DE VIGAS la Lb que corresponde. Si escribes «=C11», cada viga se revisa con su propio claro (Lb = L).

Cada viga se calcula con el motor de CadLink y su resumen se escribe en la misma hoja, de AD a AM:

| Columna | Qué dice |
|---|---|
| AD Resultado | CUMPLE si ninguna revisión de REVISION DE VIGAS dice NO CUMPLE; si alguna lo dice, NO CUMPLE; o NO SE CALCULÓ |
| AE No cumple | el nombre corto de cada revisión que no cumple («Flexión», «Cortante», «Deflexión total»…), o por qué no se calculó |
| AF D/C flexión | Mu/FR·Mn |
| AG D/C cortante | Vu/VR |
| AH D/C deflexión | la mayor de las deflexiones que aplican (total contra L/240, y L/480 o L/360 si la hoja las pide) |
| AI Gobierna | la mayor de las tres: Flexión, Cortante o Deflexión |
| AJ Sección | el tipo de la sección (1 a 4) |
| AK Pandeo lateral | la zona: fluencia, pandeo lateral inelástico o elástico |
| AL Lb (cm) | la Lb con que se revisó |
| AM Observaciones | lo que hay que saber de esa viga (abajo) |

Las observaciones dicen:
- si se usó Lb = L porque la viga es más corta que la Lb de la hoja;
- si la viga lleva una carga axial mayor que 0.1·A·Fy. Entonces ya no trabaja solo en flexión (16.1.2.1; en marcos contraventeados las vigas van en flexocompresión, 3.2.1.4). REVISION DE VIGAS no usa Pu, así que esa viga se revisa aparte en flexocompresión (9.1) o flexotensión (9.2);
- si la viga no tiene deflexión de ETABS. Entonces su deflexión no se revisa, porque la de la hoja sería de otra viga, y no cuenta para el resultado;
- si los datos del perfil en IMCA5 no son congruentes (la revisión de la hoja).

Al final REVISION DE VIGAS queda como estaba. Un cuadro dice cuántas cumplen y cuáles no, cuáles no tienen deflexión, cuáles llevan carga axial y qué Lb y Cb se usaron. El cálculo es rápido: 150 vigas en menos de un segundo con el modelo de prueba. La barra de estado dice en cuál va. Si «Detener macro» lo para a medias, los resúmenes escritos se quedan y REVISION DE VIGAS queda con la última viga que recibió, como después del botón 2.

Para ver una viga con todo detalle, selecciona su renglón y usa el botón 2: REVISION DE VIGAS queda con esa viga, con sus dibujos.

**En la hoja como app** la tabla de vigas sale como tabla, con el resumen a la derecha. Una viga sin deflexión de ETABS sale abajo de la tabla, en un renglón de texto, porque su renglón no tiene fórmulas. Los textos del resumen son cortos a propósito: la app deja fuera de la tabla un renglón con un texto de más de 80 letras.

**Las macros del libro no cambian.** El código de los dos botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkAcero.bas` y `CadLinkEtabs.bas`, dentro del ensamblado). CadLink los agrega al libro solo en memoria. El libro se reconoce por su módulo ETABS_Vigas y sus hojas ETABS, REVISION DE VIGAS e IMCA5, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», lleva el mismo `xl/vbaProject.bin` de la empresa, con lo leído y lo calculado en la hoja ETABS. En Excel salen solo los botones del libro. Si el libro está abierto en Excel, CadLink no corre los suyos y dice que son de CadLink.

**Un arreglo de CadLink.** Los tres botones del libro que leen las vigas seleccionadas en ETABS se detenían en CadLink con «No coinciden los tipos»: el botón 1 de la hoja ETABS, el de REVISION DE VIGAS y el de VIGAS SECUNDARIAS. El intérprete de VBA de CadLink no entendía `mt.SubMatches(0)` de la búsqueda del perfil en IMCA5. Ya lo entiende, y los tres corren en CadLink sin Excel.

Comprobado en `tools/prueba-macros-etabs` (`Acero.cs`) con un modelo de prueba de tres pisos:
- vigas IR de cuatro perfiles (una con lista de selección automática, una con su modificador de I33, un larguero inclinado con la nota);
- lo que no debe salir: columnas, contravientos y una trabe de concreto;
- lo que se omite y se dice: un ángulo horizontal, dos perfiles que no están en IMCA5, una viga sin resultados y una sección que no se lee.

Cada renglón se compara de dos maneras. Primero, con números calculados aparte de las fuerzas del modelo: la envolvente, y la deflexión y las cargas equivalentes de una viga simplemente apoyada. Después, número por número, con el que da el botón 1 del libro con esas vigas seleccionadas. El resumen de cada viga se compara con el que da REVISION DE VIGAS con esa viga escrita a mano, y con el botón 2 del libro. También se comprueban:
- REVISION DE VIGAS como estaba;
- las unidades y la selección de ETABS de vuelta;
- los avisos;
- la orientación por la geometría si ETABS no la da;
- Lb = 50 cm y «=C11» con las 65 vigas de la plantilla;
- el `xl/vbaProject.bin` idéntico;
- los botones solo en este libro;
- el tiempo con 150 vigas.
