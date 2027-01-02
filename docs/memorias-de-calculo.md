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
   - **Automático** (lo normal): la sección aparece en cuanto tiene algo, sea texto, figuras o una hoja de cálculo. Un capítulo aparece si aparece alguna de sus secciones. Una hoja de cálculo que todavía tiene los datos de ejemplo de su plantilla no cuenta: ver «Solo lo del modelo: los libros de ejemplo no salen».
   - **Siempre**: la sección sale aunque esté vacía.
   - **Nunca**: la sección no sale.

   La numeración se corre sola. Si la obra no tiene escalera ni viento, no aparecen, y la zapata corrida queda como 5.1 si no hay losa de cimentación. En la lista de la izquierda, las secciones en gris son las que no aparecen.

   Los datos del proyecto (nombre, ubicación, quién calculó, cédula, fecha, imagen de portada...) se escriben una vez. Los textos los usan con campos como `{PROYECTO}` o `{UBICACION}`.

2. **Agregar hoja**. Elige una hoja de cálculo de la lista y pulsa «Agregar hoja». CadLink copia el libro a `hojas\` y **llena su lugar** en la memoria: la losa maciza en «Losa maciza», los modos en «2.3 → Modos de vibrar», y el libro de acero llena «Viga de acero» y también «Placa base» con su hoja PLACA BASE. Si su lugar ya tiene libro (una segunda trabe), la copia nueva va justo después y, en los capítulos 4 y 5, sale en la misma sección que la primera, con su subtítulo (ver «Una sola sección por libro» más abajo). Las secciones de los libros del catálogo van en el orden del catálogo dentro de su capítulo (4.1 muros, 4.2 trabes, 4.3 cadenas y castillos...), aunque se agreguen en otro orden.

   | Hoja de la empresa | Capítulo | Hojas que salen al agregarla |
   |---|---|---|
   | 2. ANALISIS DE CARGAS | 1 | las visibles, menos ETABS y BASE DE MATERIALES |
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
- A los 2.5 segundos del último cambio el libro se guarda solo, en segundo plano: en el archivo cambian solo las celdas que cambiaron. Si escribes otro dato mientras se guarda, el guardado se deja para la pausa siguiente y el dato no lo espera. La memoria lo ve y se actualiza: la vista previa (al volver a su pestaña) y el Word siguiente ya llevan los valores nuevos. La barra de estado dice cuánto tardó cada dato («● Calculado en CadLink en 0.12 s»; ver «Qué tan rápido debe sentirse una hoja» más abajo).
- Si el libro está abierto en tu Excel («Abrir en Excel»), CadLink escribe en ese Excel para no tener dos copias distintas. También lo hace Excel si el libro usa una función que CadLink todavía no calcula; la barra de estado dice cuál.

### Los botones de macro

Los botones de tus libros salen sobre la hoja, en el mismo lugar y con su texto: los de formulario («SINCRONIZAR CON ETABS», «Extraer Modos»...) y las formas con macro (los del PANEL de muros). Se leen del libro (`BotonesMacro.cs`), así que si agregas uno en Excel aparece solo. Son 74 botones en los 10 libros con macros.

Al pulsar uno, **CadLink corre la macro él mismo; ningún botón abre Excel** (ver «Las macros corren en CadLink», abajo). Corre sobre la copia de trabajo, nunca sobre la hoja de la empresa; usa la hoja y la última celda que tocaste como las activas (por ejemplo, para «Enviar fila activa»); la hoja se actualiza con lo que la macro escribe y al terminar el libro se guarda solo y la memoria se actualiza. Si el libro está abierto en tu Excel (o en la vista de Excel de CadLink), el botón no corre: CadLink pide cerrarlo, porque los dos escribirían el mismo archivo.

Las macros se habilitan para los libros que abre CadLink. Las que leen de ETABS necesitan ETABS abierto, igual que en Excel.

## Cálculos como imagen, como en la memoria modelo

En la memoria modelo los cálculos están pegados como imagen de Excel. Cada sección con hojas trae «Pegar como imagen de Excel» marcado:
- la imagen la hace Excel (`Range.CopyPicture`), así que sale igual a la hoja, con el formato condicional;
- al Word va el dibujo vectorial de Excel (EMF, el mismo de «Pegar como imagen»), así que se ve nítido con cualquier zoom, al imprimir y en el PDF; la vista previa usa un PNG a unos 400 ppp al ancho de la hoja (`ImagenVectorial`, `PortapapelesEmf`; ver «Imágenes de Excel nítidas en el Word»);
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
- **Gráficas e imágenes dentro de las hojas.** En la memoria de Word, las gráficas (como la de MODOS DE VIBRACION) y las imágenes pegadas en la hoja no se copian a la tabla (los croquis hechos con formas sí salen: ver «Los croquis de las hojas en la memoria»). Se agregan como figura: copia la gráfica en Excel, pégala en Paint, guárdala como PNG y súbela con «Agregar imágenes...». Con «Pegar como imagen de Excel» van dentro de la imagen de Excel.
- **Los dibujos que hace CadLink de las hojas.** La app y la vista como hoja los dibujan sin Excel (ver «Los dibujos de la hoja»). En la memoria salen los croquis (formas, cuadros de texto y cotas) después de su pedazo de hoja, con Excel y sin Excel, y el refuerzo del muro como figura numerada (ver «Los croquis de las hojas en la memoria» y «Los dibujos de CadLink como figuras»). Las imágenes pegadas dentro de un croquis y los textos girados no salen en esos croquis.
  - No se dibujan las imágenes EMF o WMF (se dice en un aviso), los dibujos a mano (tinta) ni las formas de dentro de una gráfica: los 291 rellenos de entrepiso de MODOS DE VIBRACIÓN son de la gráfica (los pone la macro de dibujar modos, con Excel), y la gráfica se dibuja en vivo con su propia escala.
  - Los textos se dibujan con la letra del libro si está en la PC (Arial, Calibri, Cambria Math); con otra, un texto puede medir un poco más que en Excel. Un cuadro de texto marcado para recortar lo que no cabe no se recorta: es mejor que se salga a que se corte una letra.
  - Las ecuaciones se pasan a HTML con lo que traen los libros (fracciones, índices, delimitadores, arreglos, raíces, sumatorias); lo que no se conoce sale como sus letras, una tras otra.
- **Formato condicional.** No se aplica. Los «CUMPLE / NO CUMPLE» salen con el formato fijo de la celda, no con el color condicional.
- **Hojas muy anchas.** Una hoja que pasa del ancho de la página se reduce para que quepa, con un mínimo de letra de 4.5 pt. Si la hoja tiene columnas auxiliares a la derecha (TRABE llega hasta la BF), escribe el rango de la hoja que va impreso, por ejemplo `B2:R164`.
- **Hojas muy largas.** Se copian como máximo 1500 renglones visibles por hoja.

## Hojas de título a media hoja en Word

En el Word, cada hoja de título (1.1 INTRODUCCIÓN, 4.3 DISEÑO DE CADENAS Y CASTILLOS...) es un apartado propio, y lo que lleva (las tres barras rojas, el rótulo del capítulo y el título) va en una tabla de una celda, sin bordes, **flotante y centrada a lo alto y a lo ancho de los márgenes** (Diseño › Propiedades de tabla › Posición: vertical «Centro», relativa a «Margen»). Word mide la tabla con lo que lleva y la pone a media hoja, como la vista previa, en pantalla, al imprimir y en el PDF, sin importar si el título ocupa uno o dos renglones.

Antes (hasta la ronda 20) el apartado llevaba la alineación vertical centrada de Word (`w:vAlign`), pero en Word la hoja seguía saliendo arriba; y antes de eso se bajaba con un renglón de alto fijo, que no siempre quedaba al centro. Ahora ningún apartado lleva `w:vAlign`.

Lo que va antes y lo que va después son otros apartados, con el mismo encabezado, el mismo pie, los márgenes y el tamaño del formato, y la numeración seguida: solo el primer apartado del cuerpo empieza en 1. El salto de página que había antes de la hoja de título se quita para que no quede una hoja en blanco. El apartado de la hoja de título termina con un renglón de 1 pt (la tabla flotante necesita un párrafo después). Los títulos dentro de la tabla siguen en el índice y con su marcador.

Las portadas de capítulo (la barra azul y la lista de sus secciones) van con el título a unos renglones de arriba, como en la memoria modelo, y siempre en **una sola hoja** (ronda 23, ver «Sin hojas de más en el Word»).

## Imágenes de Excel nítidas en el Word

Ronda 21 («que se vea tal y como en el Excel, alta calidad»). Cada cálculo pegado como imagen de Excel llega al Word así:

1. **El dibujo vectorial de Excel (EMF).** CadLink copia el rango con `Range.CopyPicture(xlPrinter, xlPicture)` y toma el EMF del portapapeles (`PortapapelesEmf`). Ahora se revisa que sea un dibujo de verdad (`ImagenVectorial.EsVectorial`: tiene textos, o trazos sin mapas de bits); un EMF que solo trae una foto adentro no es más nítido que el PNG. Si el de impresión no sirve, se pide el de pantalla (`xlScreen`). En el Word, el EMF va al ancho de la hoja, con las letras como texto y las líneas como trazos: nítido con cualquier zoom, al imprimir y en el PDF.
2. **El PNG de respaldo** (la vista previa, y el Word si Excel no entregó un dibujo): unos 400 ppp al ancho de la hoja (2800 pixeles; antes 300 ppp), hasta 10 veces el tamaño del rango si es angosto y sin pasar de 4000 pt de gráfico temporal (`ImagenVectorial.EscalaDePng`). En el Word lleva sus ppp (el trozo `pHYs`) según lo que mide en la página (`MedidasImagen.ConResolucion`).
3. **Sin compresión.** El Word lleva «No comprimir las imágenes del archivo» (`w:doNotAutoCompressPictures` en `settings.xml`, lo mismo que «Alta fidelidad»). Sin esto Word baja las imágenes a 220 ppp al guardar y al hacer el PDF. El PDF se hace «para imprimir» (`ExportAsFixedFormat`, OptimizeFor = 0).
4. **Se rehacen una vez.** Las imágenes de `imagenes\.calculos` se llaman ahora «v3 huella.png» (y «.emf»); las «v2» de antes se rehacen la primera vez y se borran.

El tamaño en la hoja no cambia: al ancho útil de la hoja, como en la memoria modelo (los pedazos ya vienen partidos para que quepan). Si el rango es más angosto que la hoja, sale más grande que en Excel al 100 %.

Lo que no se pudo probar aquí (no hay Excel ni Word): que Excel entregue el EMF en todas las hojas, y cómo lo pinta Word. Las pruebas ([33] en `tools/prueba-memorias`, `dotnet run -- imagenes21`) revisan el Word que arma CadLink: el EMF en lugar del PNG, el PNG cuando el EMF es una foto, los ppp del PNG, `doNotAutoCompressPictures` en su lugar, el nombre «v3» y las hojas de título.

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
- **Quitar renglones en blanco** borra de las dos tablas los renglones sin ID y los que no tienen ni t ni h aunque
  tengan ID («si no tiene espesor ni altura, quítalos»). Un renglón con t o con h se queda. Siempre deja al menos uno.
  Es una de las dos macros que cambiaron con tu permiso en la ronda 7 (`tools/castillos_quitar_blancos.py` la pone en
  el libro desde `tools/vba/Castillos.bas`; las demás macros del libro quedaron igual).
- Solo se mueven las celdas de B a N, así que la tabla de varillas no se toca. Las áreas de impresión, los formatos y las listas se ajustan solos.
- En CadLink, la vista de la hoja muestra todo lo que se imprime (las dos tablas), los botones y la tabla de varillas. Los botones corren las mismas macros sin abrir la ventana de Excel, y el libro se guarda enseguida. CadLink todavía no borra ni inserta celdas por sí solo: «Quitar renglones en blanco», y «Agregar» cuando tiene que abrir un renglón, los corre Excel, escondido, así que necesitan Excel en la PC.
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

En la vista como app, ESPECTRO (ER) y (EPR) llevan arriba el mapa de México con las zonas sísmicas, la ficha del sitio, la curva del espectro con los periodos del modelo y el cortante basal, y abajo cada dato en su renglón y en su apartado: ver «El análisis sísmico en la vista de la hoja de espectro» y «Los datos del espectro en sus apartados». El libro no cambia.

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

**Macros desde CadLink sin abrir Excel.** Los botones de macro de todos los libros los corre CadLink con su intérprete (ver «Las macros corren en CadLink»); Excel ya no se usa para ningún botón. Las pruebas revisan que cada botón de cada libro llame a una macro que existe, que sea pública y que no tenga el nombre repetido.

## Excel dentro de CadLink

En la pestaña Hojas de cálculo, «Calcular aquí (Excel)» mete la ventana de Excel dentro de CadLink (`ExcelIntegrado`, por SetParent). Es el mismo Excel de siempre, así que en esa ventana:
- se calcula ahí mismo;
- se ven las gráficas y los controles de opción;
- los botones de las macros se pulsan y sus cuadros salen ahí.

El Excel usado es el motor de CadLink, o el del usuario si ya tenía el libro abierto. Las demás ventanas de libros de ese Excel se esconden.

«Vista para la memoria» guarda el libro y regresa a la vista. Al cambiar de pestaña o cerrar CadLink, el libro se guarda y Excel se saca de la ventana. Al regresar a la pestaña, Excel vuelve a entrar. Los botones de la vista ya no abren el Excel de dentro: los corre CadLink; mientras Excel tiene el libro, CadLink pide salir de la vista de Excel antes de pulsar uno. «Exportar a Excel» guarda antes de copiar.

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

`Adicionales` acepta «HOJA|RANGO|CONDICIÓN». En lugar del rango, «#Gráfico 2» pide esa gráfica de la hoja, sola (`HojaIncluida.Grafico`). La dibuja CadLink, con Excel y sin Excel (ver «La gráfica del espectro y el mapa sísmico en 2.3.2»); solo una gráfica de barras o de área sale como imagen de Excel. Si un lugar lo llenó otro libro con una hoja de más, el libro propio de ese lugar lo toma (MODOS DE VIBRACION toma 2.3.3).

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
- **2.3.2 Espectro:** sale la hoja ER o la EPR, según lo elegido en CORTANTE BASAL X!M8 (`HojaIncluida.SoloSi`). La tabla va hasta Te = 3 s (desde la ronda 23; antes hasta 5 s, A1:T519), con el renglón 18 repetido en cada página. Después de la tabla, solo la primera gráfica: «Gráfico 2» en ER y «Gráfico 1» en EPR, dibujada por CadLink con los valores de la hoja (SVG en la vista previa, EMF en el Word), con Excel y sin Excel. Después, el mapa de las zonas sísmicas como croquis. No van «Gráfico 12» (ER contra EPR) ni la captura azul de PRODISIS de junto.
- **2.3.3 Modos:** solo la tabla de MODOS (C25:N129), con los renglones 28 y 29 en cada página. `tools/modos_memoria.py ORIGEN.xlsm DESTINO.xlsm` cambia solo el área de impresión y los títulos del libro; las macros quedan igual. Debajo de la última parte de la tabla van las figuras de los modos 1, 2 y 3 deformados en 3D (ver «Los modos 1, 2 y 3 en 3D en 2.3.3»).
- **2.3.4 Cortante basal:** columnas A a I. Una página hasta donde acaba la gráfica (renglón 42) y lo demás en otra, como en la memoria modelo. Entre CORTANTE BASAL X y CORTANTE BASAL Y no queda ninguna hoja en blanco (ronda 23).
- **2.3.5 Momentos torsionantes:** toda la hoja (A1:L89, con la fórmula de Mo). Sale en dos páginas, cortada antes de «EXCENTRICIDAD ACCIDENTAL NEGATIVA». La fórmula de Mo sale una vez: en la imagen de Excel, o como croquis si la hoja va como tabla de Word (ronda 23).
- **2.3.6 y 2.3.7 Desplazamientos:** primero las capturas, cada una con la nota «NOTA: El programa ETABS exagera la imagen…». Después la tabla de derivas hasta «¿CUMPLE?», sin la tabla de distorsiones de M a O, que hacía la imagen el doble de ancha. Debajo de la tabla, las figuras de cómo se mueve el edificio en X y en Y (ver «Cómo se mueve el edificio en 2.3.6 y 2.3.7»).

**Memorias hechas antes.** Al abrir una memoria, `EditorMemoria.ActualizarDelCatalogo` agrega la gráfica del espectro después de su tabla y cambia los rangos viejos de desplazamientos (A1:O35 y A36:O97). Un libro copiado con una versión anterior trae las áreas de impresión viejas. En la memoria salen las de ahora (`CatalogoMemoria.AreasAnteriores`), sin tocar el archivo ni sus datos. Si el usuario cambió el área en Excel, se respeta la suya.

**Mensajes de error de IRREGULARIDADES.** Los manejadores de error del módulo `Irregularidades` llamaban a AppNormal, que hace `Err.Clear`, antes del MsgBox. Por eso el mensaje salía siempre «Error 0: En:» y no decía qué falló. `tools/sismo_vba_errores.py` guarda el número y la descripción del error antes de AppNormal, y marca los pasos de Actualizar_Valores_ETABS (buscar la hoja, conectar con ETABS). El resto del código queda igual y Excel vuelve a compilar el proyecto al abrir el libro.

## Sin trabarse al hacer las imágenes de Excel

- **Por bloques:** cada imagen oculta en Excel lo que no sale por bloques de renglones o columnas seguidos (`PedidoDeImagen.BloquesDeFilas` y `BloquesDeColumnas`). Antes se ocultaba renglón por renglón, y en la hoja de muros eran cientos de llamadas.
- **Vista previa por vueltas:** en cada vuelta se hacen las imágenes que caben en 0.4 s, al menos una. Mientras tanto se ve la imagen anterior del pedazo (o la tabla) y la siguiente vuelta sigue sola.
- **Mientras se escribe:** si los valores de Excel cambiaron hace menos de 2 s, no se rehace ninguna imagen.
- **Al exportar a Word:** se hacen todas, de a poco y con el avance en la barra de estado («faltan N»), sin congelar la ventana.

## Cálculo en CadLink (sin Excel)

Las hojas de cálculo se editan y se recalculan dentro de CadLink, como MDOC Viento. No hay nada escrito para un libro en particular: CadLink lee las fórmulas que Excel guardó en el libro y las calcula (`CadLink.Memorias/Calculo`). Así sirve para los libros de la empresa y para los que se agreguen después.

- **Qué entiende.** Referencias (A1, $A$1:B5, A:A, 1:3, Hoja!A1, 'Hoja con espacios'!A1, libros externos [1]HOJA!A1), nombres definidos (ver «Los nombres del libro: [0]!NOMBRE y HOJA!NOMBRE»), fórmulas compartidas y de matriz, matrices constantes y 126 funciones: las que usan los libros de la empresa (IF, IFS, IFERROR, VLOOKUP, INDEX, MATCH, TEXT, FIXED, FLOOR, ROUNDUP, MROUND, SUMIFS, COUNTIF, SEARCH, SUBSTITUTE...) y las comunes en hojas de ingeniería. Sigue las reglas de Excel: precedencia (−2^2 = 4), comparación con 15 cifras (0.1+0.2=0.3), búsquedas exactas sin esa tolerancia, redondeo con los decimales que se ven (ROUND(2.675,2) = 2.68), comodines, implícita de un rango en una fórmula normal.
- **Comprobado contra Excel.** Cada libro se recalcula desde cero y se compara con los resultados que guardó Excel (`dotnet run -- calculo` en `tools/prueba-memorias`). En los 11 libros originales de la empresa dan lo mismo las 1 066 506 fórmulas: sismo 60 128, cargas 2 292, cadenas 308, acero 4 840, losa de cimentación 285, escalera 229, losa maciza 920, muros 996 647 y zapata corrida 857. TRABES no trae resultados de Excel para comparar; usa las mismas funciones.
- **Al guardar.** Solo cambian las celdas que cambiaron (los datos y los resultados nuevos), cada una con su estilo; las fórmulas quedan tal cual. Un texto nuevo va «en línea» y no toca la tabla de textos. Las partes del archivo que no cambian (las macros, las imágenes, las hojas sin valores nuevos) se copian tal cual, sin volver a comprimirse. El formato, las macros, los botones, las gráficas y las áreas de impresión se copian igual, así que «Exportar a Excel» entrega el libro con el formato con que lo subió la empresa. Se marca `fullCalcOnLoad` para que Excel recalcule al abrirlo. Si una celda deja de tener fórmula se quita `calcChain.xml` y Excel la rehace.
- **Cuándo sigue Excel.** Cuando el libro está abierto en el Excel del usuario, con «Calcular aquí (Excel)» y en libros con funciones que CadLink no conoce. Los botones de macro no: esos los corre siempre CadLink (ver «Las macros corren en CadLink»). Antes de que Excel tome el libro se guarda lo calculado en CadLink; si el Excel escondido de CadLink lo tenía abierto (por las imágenes de la memoria), se cierra primero para que no guarde encima una versión vieja.
- **Rendimiento.** Cada fórmula se lee una vez por «forma» (las copiadas hacia abajo comparten el mismo árbol) y se calcula cuando se pide su valor (lo que se ve primero). Al calcular una fórmula se anota qué celdas leyó: al escribir un dato solo se vuelve a calcular lo que depende de él (en CS-PB de la revisión de muros, unas 400 fórmulas por dato en lugar de 31 000), y da lo mismo que recalcular todo: está comprobado celda por celda en los 19 libros con 900 datos al azar (`dotnet run -- incremental 50` en `tools/prueba-memorias`). La revisión de muros (un millón de fórmulas) se lee en 2 a 3 s y se recalcula completa en medio segundo; los demás libros, en menos de un segundo. Ver «Qué tan rápido debe sentirse una hoja».

### Los nombres del libro: [0]!NOMBRE y HOJA!NOMBRE (ronda 23)

En ESPECTRO NTC 2023 del libro de sismo salía el aviso amarillo «CadLink todavía no calcula todo este libro (ESPECTRO NTC 2023!AG3: falta un nombre …; ESPECTRO NTC 2023!AB9: falta un nombre …)». Las dos fórmulas de matriz de esa hoja usan `INDEX([0]!ACERO,0,1)` e `INDEX(BASEDATOS!CONCRETO,0,1)`. Así guarda Excel en el archivo un nombre definido: «[0]!» es el libro 0, el mismo libro, y no aparece en la barra de fórmulas. El lector de fórmulas entendía `[1]HOJA!A1` (otro libro) pero no un «!» justo después del «]», y se detenía con «falta un nombre». La app revisa todas las fórmulas de la hoja al mostrarla, también las de matriz de varias celdas, y por eso salía el aviso aunque esas celdas conservan el valor de Excel.

Cómo se resuelve ahora un nombre (`Calculo/Formula.cs` y `LibroCalculo.ArbolDe`):

- `[0]!NOMBRE`: el nombre del libro (sin `localSheetId`), aunque la hoja de la fórmula tenga uno igual. Si el libro no lo tiene y solo una hoja sí, el de esa hoja.
- `HOJA!NOMBRE`: el de esa hoja (`localSheetId`); si la hoja no lo tiene, el del libro. En el libro de sismo, `BASEDATOS!CONCRETO` es el de BASEDATOS ($D$2:$H$32): el CONCRETO del libro es `#REF!`.
- `NOMBRE`: el de la hoja de la fórmula; si no, el del libro.
- Sin distinguir mayúsculas, como Excel. `[0]HOJA!A1` es una celda de este libro.
- `[1]!NOMBRE`, un nombre de otro libro, sigue sin calcularse: esa celda conserva el valor que guardó Excel.

En la plantilla, AG3:AG6 (el sistema estructural) y AB9:AB39 (el Q) dan, elemento por elemento, lo que guardó Excel. Con eso CadLink calcula todo el libro. En las demás plantillas de `Plantillas/Hojas`, «[0]!» solo sale en las macros de los botones (`macro="[0]!Boton_…"`), no en fórmulas, y todas siguen calculando todo. Pruebas: sección [36] de `tools/prueba-memorias` (`dotnet run -- nombres23`).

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

**Cómo se ve.** Mientras corre, la barra de la hoja dice qué hace la macro y cuánto lleva (lo que la macro escribe en su barra de estado, el procedimiento que corre, los segundos, las llamadas a ETABS o SAP2000 y las celdas escritas; se pone al día dos veces por segundo) y aparece «Detener macro». La ventana sigue libre: puedes desplazarte por la hoja y cambiar de pestaña; en la hoja no se puede escribir mientras tanto (lo dice una franja arriba). Al terminar, el libro se guarda una vez y la app se actualiza una vez (sección «Mientras corre una macro»). Si la macro se detiene por un error que no atendió, sale el error como en Excel (número, texto y renglón); lo que alcanzó a hacer se queda, como en Excel. Si una macro se queda dando vueltas en su manejador de errores (pasa en Excel cuando ETABS no está instalado), CadLink la detiene y lo dice.

**Si ETABS o SAP2000 no contesta.** Cada cosa que la macro le pide a ETABS o SAP2000 va con reloj, y la ventana de CadLink nunca se traba. Si a los 5 s no ha contestado, la barra lo dice y cuenta los segundos: «ETABS no contesta desde hace 5.0 s (DatabaseTables.ApplyEditedTables, aplicar las tablas editadas). Si tiene un cuadro abierto, contéstalo en ETABS (puede estar detrás de CadLink); para dejar de esperar, pulsa «Detener macro».» A los 30 s CadLink pregunta una vez «¿Seguir esperando?» (Sí / No), salvo en lo que tarda de por sí (correr el análisis, diseñar, abrir o guardar el modelo, arrancar el programa), donde solo avisa. «Detener macro» deja de esperar al momento. Si se deja de esperar, la macro se detiene, lo que alcanzó a hacer se queda (como en Excel) y un cuadro dice qué no contestó y qué revisar en ETABS; si ETABS lo termina después, queda anotado en la bitácora. En ese caso CadLink no le regresa a ETABS sus unidades al terminar (no contestaba, y un cambio de unidades que le llegara tarde podría caer en la siguiente macro): revísalas en ETABS. Antes, una llamada que no regresaba dejaba la macro «Corriendo» para siempre y «Detener macro» no hacía nada; es lo más probable detrás de «SINCRONIZAR CON ETABS» congelado después de «Aceptar».

**Ningún botón va a Excel.** Lo que antes mandaba un botón a Excel ya lo hace CadLink, como Excel (ver «Lo que hacía Excel, ahora en CadLink»): agregar, copiar, borrar y renombrar hojas; formato condicional; gráficas; insertar y borrar celdas y renglones; las capturas a Word. Antes de correr, CadLink revisa todo lo que la macro llama (`MacrosDelLibro.Revisar`); si algo no lo hace todavía, o la macro llega a algo así, el botón no se manda a Excel: un cuadro dice qué botón, qué instrucción y dónde (módulo, procedimiento y renglón), y el libro se queda como estaba. Los de dibujar, animar y girar los modos los hace la animación de CadLink en la hoja MODOS (ver «Los modos de vibrar animados en CadLink»). Los 90 botones de los 14 libros con botones corren en CadLink (`tools/prueba-macros-etabs`, `dotnet run -- inventario`).

**Cómo está hecho.** `CadLink.Memorias/Macros`: `ProyectoVba` lee `xl/vbaProject.bin` (archivo compuesto MS-CFB y la compresión de MS-OVBA); `Lexico` y `Analizador` leen cada módulo; `Interprete` lo corre; `ExcelVba` y `RangoVba` son Excel sobre `LibroCalculo` y `LibroConFormato`; `ObjetoExterno` habla con la API de CSI por reflexión; `FormatoDeMacro` y `EscritorLibro` guardan el formato. En `CadLink.Etabs`, `ObjetosCsi` da el Helper, el objeto abierto y los tipos de la librería; en la app, `MainWindow.Macros.cs` corre cada botón y muestra los cuadros, y `MainWindow.Hojas.cs` (`AvisarQueNoCorrio`) dice por qué uno no corrió.

Comprobado en `tools/prueba-memorias` (apartado 7): los 199 módulos de los 10 libros (23,884 renglones) se leen; el código de cada módulo sale igual al que guardó Excel; las reglas de VBA dan lo que da Excel; una macro de prueba escribe valores, fórmulas, formato, combinadas, anchos, renglones ocultos, una lista y un nombre, y el libro guardado los trae y conserva sus macros. Con `dotnet run -- todos`, cada botón que corre CadLink se corre sin ETABS sobre una copia: los de muros (ACTUALIZAR FILAS, MOSTRAR NIVELES...) terminan como en Excel. En `tools/prueba-macros-etabs`, con un ETABS de prueba: «LLENAR NIVELES DESDE ETABS» de zapata y losa de cimentación llena la tabla con los niveles, pesos y alturas, y regresa las unidades; «MANDAR ESPECTROS A ETABS Y SAP2000» carga las tres funciones por la tabla, con el modelo bloqueado pregunta antes de desbloquear, y conserva las demás funciones. «SINCRONIZAR CON ETABS» de cargas crea, cambia y deja igual los Load Sets que dice su cuadro; con «Cancelar» no toca ETABS; con el modelo bloqueado pregunta antes de desbloquear; y con un ETABS que tarda o no contesta, la barra avisa, CadLink pregunta, «Detener macro» la detiene y el libro vuelve a sincronizar después sin problema.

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

**Cómo se quita.** Debajo de «Hojas que salen en la memoria» está la casilla «Con sus dibujos de CadLink como figuras
(diagrama de interacción 3D, refuerzo del muro)». Solo aparece con un libro que trae el bloque, otro dibujo de CadLink o
croquis en sus hojas; quita también esos. Sin marcar, la sección sale solo con sus hojas, como antes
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

En el libro MODOS DE VIBRACION, «Extraer Modos» trae de ETABS (o de SAP2000) la tabla de los modos y guarda en la hoja oculta _DATOS el modelo con sus desplazamientos modales. En Excel, los botones «Dibujar Modelo», «Animar / Pausar», «Reiniciar» y las flechas dibujan la deformada en una gráfica. En CadLink, la hoja como app anima la deformada ella misma, sin Excel, en el apartado de la gráfica («Periodos y masa participativa por modo»), justo debajo de sus botones y antes de la tabla de los 60 modos. En Excel sigue la gráfica del libro. En la memoria, debajo de la tabla de 2.3.3, van los modos 1, 2 y 3 deformados en 3D, dibujados por CadLink con el mismo modelo (ver «Los modos 1, 2 y 3 en 3D en 2.3.3»).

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

**El encuadre (ronda 22).** El modelo llena el lienzo: se toma la caja en pantalla de los nudos que se dibujan (los de alguna barra o área; un punto suelto del modelo, lejos, ya no achica el dibujo) y de la deformada del modo a ±λ·H, y se centra con su margen. Antes se centraba el centro de la caja 3D y se dejaba lugar para λ·H a cada lado en las dos direcciones, y el modelo quedaba chico en medio de un lienzo grande. El alto del lienzo es el que pide el modelo a ese ancho (de 300 a 620 px, sin pasar del 75 % de la ventana). Se vuelve a encuadrar al abrir, cuando cambia el ancho del lienzo (la ventana o el panel de la vista, aunque la ventana no cambie), con otro modo, con otro factor, con una vista fija, con Reiniciar y con doble clic; al girar se queda.

**Cómo está hecho.** `CadLink.Memorias/Calculo/ModosDeHoja.cs` lee la hoja auxiliar (con LibroCalculo, o con los valores de Excel si el libro está abierto en Excel) y arma la parte `ModosApp`; `AppDeHoja` la pone en su apartado en lugar de la gráfica, que ya ni se lee. `CadLink.Memorias/Salida/ModosHtml.cs` escribe el recuadro, sus colores y el script que la anima en un lienzo (canvas 2D). Se eligió el lienzo y no SVG porque cada cuadro mueve todos los nudos: en SVG son miles de nodos con sus atributos cambiados 60 veces por segundo. Medido en Chromium con los mismos elementos: con 2 100, los dos van a 60 cuadros por segundo, pero el script del SVG tarda 2.8 ms por cuadro y el del lienzo 0.6 (con la plantilla, 0.3); con 19 000, el SVG da 1 cuadro por segundo y el lienzo 29. El pintor ordena los muros y las losas por profundidad con la estructura sin deformar, para que no parpadeen al oscilar, y una barra que es borde de un área va justo después de ella, para que el relleno no la tape a medias. En un modelo de miles de elementos, si no se alcanzan 25 cuadros por segundo (en Chromium sin tarjeta de video pasó con 19 000), mientras anima los muros y las losas van sin relleno, y la página lo dice.

Comprobado en `tools/prueba-memorias`, apartado 12 (`ModosEnLaHoja.cs`; solo, con `dotnet run -- modos`; las páginas de ejemplo con `dotnet run -- modos-demo`): la parte en su apartado con los nudos, barras, muros, losas y modos que se leen aparte del XML del libro; los desplazamientos de cada modo en la página contra DAT_DESPL, nudo por nudo; que cambiar _DATOS, extraer otro modelo o correr una macro del libro cambia la firma y la página; los parámetros de la hoja en los valores; los botones; los avisos; el modelo grande; y que las hojas de los demás libros quedan como antes. Con node (`js/pagina.js --modos`): la página carga sin errores, anima y pausa, gira con las flechas y con el ratón, acerca, cambia de modo, de factor y de velocidad, en planta el modo 1 se traslada en Y, el 2 en X y el 3 gira, y ningún botón manda nada a la ventana. Lo que no se pudo probar sin Windows: la animación dentro del WebView2 de CadLink (se vio en Chromium sin pantalla), con la tarjeta de video de la máquina.

## Los apartados de la pestaña Hojas de cálculo

A la izquierda de la pestaña «Hojas de cálculo», los cálculos ya no van en una sola lista: van en apartados, en este
orden.

| Apartado | Cálculos | Pendientes (falta su libro) |
|---|---|---|
| ANÁLISIS DE LA ESTRUCTURA | Análisis de cargas, Viento (MDOC Viento, lleva a su pestaña), Sismo dinámico (MDOC CFE 2015), Sismo dinámico (NTC 2023), Modos de vibrar | — |
| SISTEMA DE PISO | Losa maciza (de la empresa), Losa maciza en una dirección, Losa maciza en dos direcciones, Losa aligerada (nervada en dos direcciones), Losa de escalera | Vigueta y bovedilla, Losacero |
| MUROS ESTRUCTURALES | Muros de carga (Rev. Muros: mampostería y muros de concreto de ductilidad baja), Muros de concreto armado, Cadenas y castillos | — |
| CONCRETO | Trabes de concreto, Trabes dúctiles (Q = 3 y 4), Columnas de concreto | Muros de contención, Ménsulas de trabes |
| ACERO | Vigas de acero, Vigas de acero HSS (OR), Placa base, Contraventeos, Conexiones ► (subpágina) | Columnas de acero |
| CIMENTACIÓN | Zapata corrida, Zapata aislada, Zapata combinada, Cimiento de piedra, Losa de cimentación | Pilas y pilotes |

**El sismo del MDOC CFE 2015 y el de las NTC 2023 van separados.** El libro «1. ANALISIS SISMICO DINAMICO.xlsm» trae los
dos análisis. En el panel son dos cálculos del mismo libro (la misma copia de trabajo y el mismo capítulo de la memoria):
«Sismo dinámico (MDOC CFE 2015)» lleva las hojas de IRREGULARIDADES a DESPLAZAMIENTOS HORIZONTALES, y «Sismo dinámico
(NTC 2023)» las de ESPECTRO NTC 2023 a TIPOS DE ESTRUCTURA (las de la NTC empiezan en ESPECTRO NTC 2023). Al elegir el de
las NTC se abre en ESPECTRO NTC 2023. En la lista de hojas de la página (a la izquierda de la vista) van igual, con los
títulos «MOC 2015» y «NTC 2023». El corte está en el catálogo (`HojaCatalogo.Tramos`, `CatalogoMemoria.HojasPorTramo`); el
libro no cambia.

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

Casi todo lo de acero sale de un solo libro, «Conexiones de Acero.xlsm»: cada cálculo del apartado abre su hoja. Los
nombres y los globos de ayuda resumen lo que dice la hoja PORTADA del libro. Las vigas HSS son otro libro, «VIGA HSS -
NTC 2023.xlsm», y van junto a las vigas (sección «La losa nervada y la viga HSS»).

- **Vigas de acero**: REVISION DE VIGAS, VIGAS SECUNDARIAS, VIBRACIONES y ATIESADORES. En la hoja ETABS del libro,
  «LEER DE ETABS TODAS LAS VIGAS DE ACERO» (o «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO») y «CALCULAR TODAS LAS VIGAS»
  revisan de un jalón todas las vigas de acero del modelo con REVISION DE VIGAS, cada una con su Lb: la mayor separación
  entre las secundarias que le llegan, o su claro si no le llega ninguna (sección «Vigas de acero: todas las vigas del
  modelo de ETABS o de SAP2000»).
- **Vigas de acero HSS (OR)**: el libro «VIGA HSS - NTC 2023.xlsm» entero, con su hoja VIGA OR y su botón «LEER VIGAS
  DE ETABS (LO MÁS CRÍTICO)».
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
   | Vigueta y bovedilla | VIGUETA o BOVEDILLA |
   | Losacero | LOSACERO, LOSA y ACERO, o STEEL y DECK |
   | Muros de contención | CONTENCION |
   | Ménsulas de trabes | MENSULA |
   | Columnas de acero | COLUMNA y ACERO |
   | Pilas y pilotes | PILA o PILOTE |

   Si dos libros llenan el mismo pendiente, el segundo va justo después del primero, con su nombre de archivo. La losa
   aligerada ya no es pendiente: la llena la losa nervada, y otro libro de losa aligerada, nervada o reticular (con
   capitel, sobre trabes) entra al final de SISTEMA DE PISO.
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
los 22 libros del catálogo tienen su lugar (el de acero en 11 cálculos, uno por hoja); las 22 hojas nombradas existen en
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
  dentro del mortero, hj, la hilada y sh); y la planta del anclaje en el castillo (el doblez a 90° junto al estribo de
  afuera y lo que entra la varilla en el castillo).
- **Malla electrosoldada** (6.5.4): el alzado con la malla sobre la cara, encima de castillos y dalas, sus fijadores y
  el aplanado de mortero roto en diagonal para ver la malla y el tabique; y el corte B-B en planta de la orilla del muro,
  con la vuelta de la malla alrededor del castillo.
- **Ambos**: las dos láminas, primero la de las varillas.

Cada lámina lleva sus notas con el inciso de la norma y, donde hay una regla que se puede comprobar, su CUMPLE o NO
CUMPLE: la separación de las varillas (no más de 6 hiladas ni de 45 cm), su diámetro (de 3.5 mm a 0.75 hj), fyh (no más
de 6 000 para varillas, y dice si es la de la varilla de grado 42, 4 200, o la del alambre laminado en frío, 6 000; no
más de 5 000 para malla), los fijadores (a no más de 45 cm), los calibres iguales de la malla en las dos direcciones y
los estribos de los castillos (no más de 1.5t ni de 20 cm). Si la varilla de las juntas o la barra
longitudinal del castillo es del #2, la primera nota lo dice, NO CUMPLE: el #2 es solo para estribos, como lo revisa la
hoja (ver «La varilla #2, solo para estribos»). Estas notas son del dibujo: no cuentan en la barra de estado ni en el
índice, que siguen siendo los de la hoja.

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

**Lo que la hoja no revisa.**
- **El anclaje de las varillas en el castillo.** No se revisa, ni en la hoja ni en el dibujo: lo pediste así («omite la
  revisión»). El dibujo solo muestra el doblez a 90° dentro del castillo, junto al estribo de afuera, con su tramo recto
  de 12 db (4.2.6.2.2), y cuánto entra la varilla en el castillo (13.4 cm con la #2.5 en un castillo de 15 cm).
- **La dala.** DATOS no trae su armado: se dibuja con el del castillo, y la nota lo dice.
- **Muros con otras medidas.** El dibujo es uno por nivel; un muro de la tabla con otro espesor no se dibuja aparte.
- **Desde la vista como app**, las varillas en las juntas de las hojas CS (BB7:BD7 y BB8:BC8) se cambian cuando DATOS
  E69 dice VARILLAS EN JUNTAS o AMBOS: la macro del libro muestra sus columnas y la varilla se escoge de su lista (del
  #2.5 en adelante). Con MALLA ELECTROSOLDADA esas columnas están ocultas y en la vista solo se cambian la malla, las
  caras y la fluencia de la malla; las varillas, con «Ver como hoja» o en Excel.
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

Desde la ronda 10, las macros del libro ordenan los muros, los antepechos y los pisos por mezcla y no de dos en dos
(`tools/muros_ordenamiento.py`, con permiso del usuario). Dan el mismo orden y tardan menos: con 350 muros en 10 niveles,
«LEER TODO DE ETABS» pasó de unos 9 s a unos 5 s en CadLink sin contar ETABS, y en Excel también se nota.

El libro queda igual que si se hubieran pulsado esos botones uno por uno. ETABS queda como estaba: el modelo no se cambia, vuelve a sus unidades y a los casos y combinaciones que tenía seleccionados para los resultados.

**Cómo elige el grupo y el análisis.** El libro no tiene una celda que los diga: el factor de carga de DATOS E16 sale del encabezado que deja el botón 3 en ELEM. MECA. LEER TODO DE ETABS los saca de las combinaciones del modelo. Las de gravedad de cada grupo son las que dice el PANEL (E7 a E10): **1.5 CARGA MAX para el grupo A y 1.4 CARGA MAX para el grupo B**.

| Grupo o análisis | Sus combinaciones |
|---|---|
| grupo A | «1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX» |
| grupo B | «1.3 CM + 1.5 CVMAX» y «1.4 CARGA MAX» |
| análisis dinámico | «ENVOL X DIN» y «ENVOL Y DIN» |
| análisis estático | «ENVOL X» y «ENVOL Y» |

El grupo lo decide primero la «CM + CVMAX»: si el modelo tiene la de un solo grupo, es ese. Si tiene las dos o ninguna, decide la «CARGA MAX» que tenga. Si así tampoco se sabe, porque el modelo tiene las de los dos grupos, LEER TODO DE ETABS pregunta cuál usar y propone el del último encabezado de ELEM. MECA. («Sí»); lo mismo si tiene las envolventes de los dos análisis. Con «Cancelar» no lee nada. Si no tiene ninguna de las cuatro de gravedad, usa el del último encabezado (el B si no hay) y lo dice; igual con las envolventes (el dinámico si no hay encabezado). Si de un análisis tiene las dos envolventes y del otro solo una, usa el que las tiene completas.

**El grupo A ya toma «1.5 CARGA MAX».** Las macros del grupo A del libro (ExportarElemMecanicosA y ExportarElemMecanicosESTA, los botones 3 del grupo A, y AgregarAntepechos, la de los antepechos) tomaban «1.4 CARGA MAX», la del grupo B. Con tu permiso («sí haz el cambio») se corrigieron con `tools/muros_grupo_a.py`: cambiaron solo esos tres renglones (M2 y M4, renglón 15; M8, renglón 95) y nada más del libro. Las del grupo B siguen con «1.4 CARGA MAX». El encabezado de ELEM. MECA. dice qué combinaciones tomó la macro («Combos: 1.5 CM + 1.7 CVMAX | 1.5 CARGA MAX | ENVOL X DIN | ENVOL Y DIN»), y si al modelo le falta «1.5 CARGA MAX», el cuadro final lo dice en «Lo que no se pudo» (la macro lee 3 de sus 4).

**El aviso del grupo A, en las copias de antes.** Las copias del libro que ya estaban en una memoria antes de la corrección traen las macros como venían. Con una de esas y un modelo del grupo A, el cuadro final lo dice en un párrafo propio, «Aviso del grupo A», con lo que pasó en tu modelo:
- si no tiene «1.4 CARGA MAX», la macro la saltó sin avisar (lee 3 de sus 4 combinaciones) y «1.5 CARGA MAX» no entró en los máximos de P, V2 y M3 de ELEM. MECA.;
- si la tiene, entró en esos máximos, y el aviso dice en cuántos rige.

Para que no pase, haz una copia nueva del libro en la pestaña Hojas de cálculo («Copia nueva») y vuelve a pulsar LEER TODO DE ETABS. LEER TODO DE ETABS sabe qué «CARGA MAX» tomó la macro porque la lee en el encabezado de ELEM. MECA.

**El cuadro final** dice:
- el grupo y el análisis que usó, y por qué (las combinaciones que encontró, o que lo elegiste);
- con el grupo A y una copia de antes del libro, el aviso del grupo A (arriba); el cuadro sale entonces con el icono de aviso;
- cuántos muros hay en cada nivel, de qué sistema (mampostería confinada, con refuerzo interior, no confinada, concreto) y si el nivel CUMPLE o NO CUMPLE, con las revisiones que no pasan y cuántos muros cada una (de la hoja RESUMEN; un muro puede contar en varias);
- **Lo que no se pudo**, primero: los errores y avisos de las macros, con el paso en que salieron («ELEM. MECA. (ExportarElemMecanicosB): «Error PierForce ret=1»»), las combinaciones que faltan, si no se leyeron las distorsiones y por qué, y los muros cuyas revisiones dan error;
- **Lo que se hizo**: lo que dijo cada macro, en un renglón («Exportacion completada · Stories: 3 (sin BASE) · Muros X: 2 · Muros Y: 1 · Combinaciones: 4 de 4…»).

Si un paso falla, los demás se hacen igual y el cuadro lo dice. Si ETABS está cerrado o el modelo no tiene resultados, sale un solo cuadro que lo dice y no se lee nada. Las preguntas (el grupo, el análisis) salen en su momento. Mientras corre, la barra de estado dice en qué paso va.

**Si algo no sale:**
- *«No se encontró ETABS abierto» o «El modelo no tiene resultados»*: abre el modelo en ETABS y córrelo (Run Analysis) antes de pulsar.
- *Un nivel con muros que no aparece, o «RESUMEN no tiene muros»*: los muros tienen que tener pier label con X o Y en el nombre (M1X, M1Y: botón 1 del PANEL); ELEM. MECA. separa por ahí los de cada dirección.
- *«Muros con error en sus revisiones (RESUMEN no los cuenta)»*: las revisiones de esos muros (hojas CV, CS, FC o MC del nivel) dan #N/A, y RESUMEN no cuenta un error como «NO PASA», así que el nivel podría decir CUMPLE. Casi siempre es el material: las notas de la sección de muro en ETABS tienen que ser un material de la hoja MATERIALES (TABIQUE…) o CONCRETO. Corrige las notas en ETABS y vuelve a pulsar.
- *«el modelo no tiene «1.5 CARGA MAX»…»* (o la que falte): la macro leyó con las combinaciones que encontró (dice cuántas de 4). Revisa los nombres de las combinaciones en ETABS: tienen que ser exactamente los de la tabla. Con una copia de antes del libro, en el grupo A no se pide «1.4 CARGA MAX», que no es de ese grupo: de ella habla el aviso del grupo A.
- *«No existe la combinacion 'CM + CVINST' (DATOS E53)»*: es el aviso de la macro de siempre. Las hojas CS usan entonces |Pmáx| entre el factor de la combinación que rige; crea esa combinación en ETABS o escribe en DATOS E53 la de servicio que tengas.
- *«Distorsiones: no se leyeron»*: con análisis estático, o sin los casos SX_DIN y SY_DIN, pulsa el botón 7 «DISTORSIONES DESDE ETABS» del PANEL, que pregunta qué casos usar.
- *Ningún antepecho*: solo se leen los spandrels AP1X, AP1Y… con resultados (botón 3a y el análisis corrido después).
- *Se eligió el grupo o el análisis que no era*: vuelve a pulsar y contesta la pregunta, o corrige los nombres de las combinaciones en ETABS. El grupo queda en el encabezado de ELEM. MECA., y de ahí sale el factor de carga de DATOS E16. Un modelo hecho para las macros como venían («1.5 CM + 1.7 CVMAX» con «1.4 CARGA MAX») es del grupo A por su «CM + CVMAX»; con el libro de ahora le falta «1.5 CARGA MAX», y el cuadro lo dice.

**El libro no cambia.** El código del botón es un módulo de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkMampo.bas`, con lo de conexión de `CadLinkEtabs.bas`) que CadLink agrega al libro solo en memoria. El libro guardado, y el que entrega «Exportar a Excel», lleva las macros de la empresa tal cual (el mismo xl/vbaProject.bin, con la corrección del grupo A): en Excel no sale este botón y los del PANEL funcionan como siempre.

Comprobado en `tools/prueba-macros-etabs` (`Mampo.cs`) con un modelo de prueba de tres pisos: dos muros de mampostería en X, uno de concreto en Y y un antepecho, con las distorsiones de SX_DIN y SY_DIN. ELEM. MECA., LONGITUD DE MUROS, ENTREPISO, RESUMEN y las 18 hojas de los tres niveles quedan iguales, celda por celda y renglón oculto por renglón oculto, que pulsando los botones 2, 3, 7 y 4 uno por uno, que muestran seis cuadros: el botón muestra uno y se conecta una vez. También se comprueba que pregunta solo cuando el modelo tiene de los dos (y «Sí», «No» y «Cancelar»), ETABS cerrado o sin analizar, una macro que falla, una combinación que falta, el análisis estático, los muros con error en sus revisiones, las unidades y la selección de ETABS de vuelta, y el libro guardado con sus macros intactas. Y el grupo: modelos del grupo A, del B, de los dos, con solo una «CARGA MAX» o con las dos «CM + CVMAX»; que el libro corregido difiere de una copia de antes solo en esos tres renglones, que sus macros del grupo A corren en CadLink y leen «1.5 CARGA MAX» (también en los antepechos y en el estático), que el grupo B sigue con «1.4 CARGA MAX» y que el aviso no sale; y el aviso del grupo A con una copia de antes (`tools/muros_grupo_a.py --deshacer`: la «1.4 CARGA MAX» que falta, que entra o que rige).

## Columnas de concreto: todas las columnas del modelo de ETABS

El libro «COLUMNAS DE CONCRETO - NTC 2023» revisa una columna a la vez en las hojas COLUMNA y COMBINACIONES. Su hoja **ETABS** sirve para revisar de un jalón todas las columnas de concreto del modelo. Tiene dos botones: **LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO** y **CALCULAR TODAS LAS COLUMNAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, junto a las combinaciones que se leen, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «COLUMNAS (2).xlsx».

**Cómo se marcan las columnas en ETABS.** En Define → Section Properties → Frame Sections, elige la sección de la columna, pulsa Modify/Show Property y escribe «COLUMNA DE CONCRETO» en sus notas (Notes). No importan las mayúsculas, los acentos ni los espacios de más, y puede llevar algo después: «columna de concreto (eje B)» también cuenta. Se busca como palabras completas. Basta con marcar la sección: entran todas las barras verticales que la usan, una por piso.

**El armado de ETABS (opcional).** Si la sección tiene su armado en ETABS para revisar (Modify/Show Rebar: «P-M2-M3 Design (Column)», rectangular, con estribos, y **«Reinforcement to be Checked»**), CadLink lo usa: la varilla longitudinal, las barras de cada cara, el recubrimiento, el estribo (también para las grapas: ETABS da una sola varilla) y las ramas en cada dirección. Si es **«Reinforcement to be Designed»** (lo que ETABS trae por omisión), o la varilla no es de las de la hoja (#3 a #12; el estribo, #2.5 a #5), se usa el armado de la hoja COLUMNA, y el cuadro final dice de qué secciones y por qué. La separación de ETABS no se usa (ETABS guarda una sola): so, s y lo van en el renglón de cada columna (abajo).

**Qué lee.** Con ETABS abierto y el modelo analizado, LEER DE ETABS TODAS LAS COLUMNAS DE CONCRETO escribe un renglón por columna y por piso:
- columna (su etiqueta, como «C3»), piso y sección;
- b y h: b es t3 (Depth) y h es t2 (Width) de ETABS. Es la misma regla que en el resto de CadLink: b va en x, sobre el eje local 2 de la columna, y h en y, sobre el eje local 3;
- L, de nudo a nudo, y H, la altura libre: L menos el peralte de la trabe más peraltada que llega al nudo de arriba de la columna. Es la H de la NTC, hasta la cara inferior de la viga más peraltada. Sin trabes arriba (una losa plana, una columna de doble altura), H es L: corríjala si hace falta;
- f'c: el del material de la sección. Si ETABS no lo da, queda vacío y se usa el de COLUMNA;
- planta baja: SI si no tiene columna abajo y arranca en un apoyo (también en una cimentación escalonada) o en la cota más baja de las columnas. Tercio inferior: SI si arranca en el tercio de abajo de la altura de la estructura (cuenta en ductilidad baja);
- el armado de ETABS, si es para revisar: varilla, barras en cada cara b y en cada cara h (con las esquinas, como en ETABS), recubrimiento libre al estribo, estribo, grapa y ramas en x y en y (con las dos del estribo). Si no, la varilla, las barras y el recubrimiento quedan vacíos (el armado de COLUMNA) y el estribo, la grapa y las ramas son los de COLUMNA;
- los estribos y la esbeltez de cada columna (so, s, lo, fyt, y si es restringida, k y Fas para Mx y para My): ver «Los estribos y la esbeltez, por renglón»;
- Pu máx, Mux máx y Muy máx, para darse una idea de cada columna;
- «De dónde salen los datos (al leer)»: qué salió de ETABS, qué de la norma, qué del renglón y qué de COLUMNA.

Las fuerzas de cada columna (P, V2, V3, T, M2 y M3 en sus dos extremos en cada combinación, como las da ETABS) van a la hoja oculta «_FUERZAS». Se leen las combinaciones de «Combinaciones que se usan», como en la hoja ETABS de TRABES y de MUROS: las del grupo B o las del grupo A, según «Grupo de la estructura». Las que no existen en el modelo se dicen y se omiten. Use las combinaciones de diseño (las envolventes), no un caso de espectro solo: ETABS da sus valores sin signo. La lectura también escribe «Combinaciones con sismo», con lo que tiene cada combinación en ETABS (un espectro de respuesta, una historia en el tiempo o un patrón de sismo, nunca por su nombre). Se puede corregir a mano antes de calcular.

Los renglones van del piso más alto al más bajo y, en cada piso, por etiqueta (C2 antes que C10). Todo se lee en kgf-cm; al terminar, ETABS se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Antes de escribir se borra lo leído antes y el resumen anterior; lo que cada renglón tenía en lo que ETABS no da se queda (abajo).

**Los estribos y la esbeltez, por renglón.** Cada columna lleva en su renglón lo que ETABS no da, para cambiarlo columna por columna:
- el estribo, la grapa (su varilla) y las ramas en x y en y, si la sección no es para revisar (si lo es, son los de ETABS);
- so (la separación en cada extremo), s (la del centro), lo (la longitud confinada de cada extremo) y fyt;
- para Mx y para My: si la columna es restringida lateralmente, su k y el Fas del entrepiso (0: estimarlo con la columna sola). Fas va por renglón porque es del entrepiso: cambia de un piso a otro.

Al leer una columna nueva se llenan con lo de COLUMNA, salvo:
- **lo**: la que pide la norma para esa columna, la «longitud de la zona confinada que pide la norma» de COLUMNA con los datos del renglón (el mayor de H/6, la mayor dimensión y 60 cm; en planta baja, H/2), redondeada hacia arriba a 5 cm. Con H = 2.90 m en planta baja, lo = 145 cm; en un piso de arriba con H = 2.40 m, 60 cm. Si la norma no pide extremos confinados (ductilidad baja fuera del tercio inferior o en un sistema dual), la de COLUMNA;
- **so y s**: los de COLUMNA, salvo que pasen del máximo que pide la norma para esa columna (la «separación máxima en lo» y «fuera de lo» de COLUMNA: dependen de sus barras, de su menor dimensión, del estribo y de las grapas; por ejemplo b/4 en una de 30 × 30). Entonces van con ese máximo, redondeado hacia abajo a 0.5 cm. No se toma el máximo sin más porque s también la pide el cortante (Vs = Av·fyt·d/s), y la de COLUMNA es la que usted diseñó.

Se quedan para todas las columnas, en COLUMNA: el fy del longitudinal, la separación dentro del nudo y en el traslape (con 0 siguen a so y s de cada renglón), si el nudo de arriba está confinado por vigas en sus cuatro caras («NO» es lo seguro), la ductilidad, el grupo, si los momentos ya son de segundo orden (el P-Δ es de todo el análisis), las cargas entre los apoyos (en un modelo de ETABS cada columna se parte en cada nudo; son raras) y βds (0 con sismo o viento: depende de la carga, no de la columna).

La columna «De dónde salen los datos (al leer)» dice, en cada renglón, de dónde salió cada dato: «De ETABS: el armado, el estribo y las ramas · De la norma: lo = 145 cm (pide ≥ 145) · Lo demás, de COLUMNA».

**Al volver a leer se queda lo escrito.** Una columna que ya estaba en la hoja (por su etiqueta y su piso) se queda con lo que tenga su renglón en lo que ETABS no da: los estribos, la esbeltez y, si ETABS no los da, el armado y el f'c. Lo que sale del modelo (sección, b, h, L, H, f'c, planta baja, tercio inferior, las fuerzas y el armado de una sección para revisar) se vuelve a leer. lo, so y s que llenó la lectura y nadie cambió se vuelven a llenar, para que sigan al modelo (una trabe más peraltada cambia H, y con ella H/2). Una celda vacía se vuelve a llenar como en una columna nueva; para que una columna vuelva a tomar lo de COLUMNA, borre esas celdas (o el renglón) antes de leer. El cuadro final dice cuántas ya estaban y en cuáles lo que se quedó es distinto de lo de COLUMNA y de la norma, y la última columna lo dice en cada renglón: «Del renglón: lo (la norma pide ≥ 145)».

Al terminar, un cuadro dice cuántas columnas leyó y de qué secciones, de dónde salió el armado, y lo que no leyó, contado y con nombre:
- las barras verticales sin la marca (de concreto sin marcar, de acero);
- las columnas circulares: la hoja COLUMNA es de sección rectangular (revíselas con el motor de CadLink);
- las de otra forma (T, L, Section Designer);
- las barras verticales cuya sección no deja leer sus notas;
- las barras marcadas que no son verticales (más de 1 cm en planta);
- las columnas sin resultados en sus dos extremos.

Si ETABS está cerrado o el modelo no tiene resultados, lo dice y la hoja no cambia. Si ninguna sección tiene la marca, dice dónde se marca.

**Qué calcula.** CALCULAR TODAS LAS COLUMNAS pasa cada renglón por las hojas COLUMNA y COMBINACIONES, como lo haría uno a mano:
- en COLUMNA pone b, h, H, f'c, planta baja, tercio inferior, el armado si el renglón lo trae, y los estribos y la esbeltez de su renglón. Un dato vacío se queda con el de COLUMNA. Lo que no va en el renglón (la ductilidad, el grupo, el fy y lo demás) es lo de COLUMNA para todas. Si so, s, fyt o k son cero o negativos, esa columna no se calcula y se dice por qué;
- en COMBINACIONES pone cada combinación con sus dos extremos, con los signos de la hoja: Pu = −P, Mux = −M2, Muy = M3, Vux = V2 y Vuy = V3. Pu es la de abajo. Una combinación de varios valores (una envolvente, un espectro: ETABS da «Max» y «Min» en cada extremo) entra como ocho, una por cada combinación de signos de P, Mux y Muy, como «ENVOL X DIN (P+ Mx− My+)»: así se revisan los signos más desfavorables (NTC-Sismo 2.5). Es lo mismo que hace el motor de CadLink. Todo el momento se toma como de las cargas laterales: en una columna no restringida lo amplifica Fas, que es lo seguro, porque de una combinación ya sumada no se puede separar;
- si las combinaciones no caben en los 24 renglones de COMBINACIONES (por ejemplo, cuatro envolventes son 32), se calculan en tandas y se junta lo peor. En cada tanda van también la de menor y la de mayor Pu con sismo y la de mayor Pu, para que el cortante por capacidad y el confinamiento usen las cargas de todas.

El resumen de cada columna se escribe en la misma hoja, de AI a AQ:

| Columna | Qué dice |
|---|---|
| AI Resultado | CUMPLE o NO CUMPLE (el estado global de COLUMNA), o NO SE CALCULÓ |
| AJ D/C flexocompresión | la mayor D/C de flexocompresión biaxial (Bresler) |
| AK Combinación que gobierna | la de esa D/C y dónde: «ENVOL X DIN (P+ Mx− My+), extremo inferior» |
| AL V/VR cortante | la mayor relación de cortante, en x o en y |
| AM Combinación que gobierna | la de ese cortante: «en x: ENVOL X DIN (P− Mx+ My+)» |
| AN Esbeltez | «Estable», «Estable: Pu/0.75Pc = 0.21» o «INESTABLE: Pu/0.75Pc = 1.28»; «H'/r > 100» si pide análisis de segundo orden |
| AO Confinamiento | lo que pide la norma para esa columna: «lo ≥ 145 cm, so ≤ 10.0 cm» |
| AP Revisión que gobierna | la revisión de COLUMNA de mayor D/C, con su D/C |
| AQ Revisiones que no cumplen | el nombre de cada revisión de COLUMNA que dice NO CUMPLE (con los datos de su renglón), o por qué no se calculó |

Al final COLUMNA y COMBINACIONES quedan como estaban, y un cuadro dice cuántas cumplen y cuáles no. Cada columna tarda menos de una décima de segundo en el motor de CadLink: en la prueba, 40 columnas en 2.5 s. La barra de estado dice en cuál va. Si «Detener macro» la para a medias, los resúmenes que alcanzó a escribir se quedan y COLUMNA queda con la última columna que recibió.

Como lo va con lo que pide la norma para cada columna, las de planta baja ya no salen NO CUMPLE por «lo ≥ lo requerida» solo porque COLUMNA tenía lo = 60 cm. Si escribe otra lo en un renglón, se revisa la suya: con 60 cm en una de planta baja, sale NO CUMPLE por esa revisión. La columna AO dice la lo y la so que pide cada una.

Para cambiarle los estribos o la esbeltez a una columna, cámbielos en su renglón y vuelva a calcular. Para revisar una columna con detalle, se pasan sus datos y sus combinaciones a COLUMNA y COMBINACIONES a mano: los números están en su renglón y en «_FUERZAS».

**En la hoja como app** la tabla de columnas sale como tabla: b, h, H, f'c, el recubrimiento, so, s, lo, fyt, k y Fas se escriben; planta baja, tercio inferior, si es restringida, la varilla, el estribo, la grapa, las barras de cada cara y las ramas se eligen de una lista. Así se puede cambiar un dato o darle armado a una columna antes de calcular. «De dónde salen los datos» y el resultado no son datos; el resultado sale en verde o en rojo. Para no imprimir mil renglones vacíos, la lectura lleva el área de impresión de la hoja ETABS hasta la última columna.

**El libro sigue sin macros.** El código de los dos botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkColumnas.bas` y `CadLinkEtabs.bas`, dentro del ensamblado) que CadLink agrega al libro solo en memoria. El libro se reconoce por sus hojas y sus nombres definidos, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», es el mismo .xlsx con lo leído y lo calculado: en Excel se ve la hoja ETABS con su resumen (y la hoja oculta _FUERZAS), sin estos botones, que solo existen en CadLink.

Comprobado en `tools/prueba-macros-etabs` (`Columnas.cs`) con un modelo de prueba de tres pisos: columnas de tres secciones y dos concretos, una dibujada de arriba hacia abajo, una sobre una trabe, una en un apoyo de un piso de arriba, una de doble altura que sale inestable, armados para revisar y para diseñar, y lo que no debe salir (circular, sin marca, de acero, notas que no se leen, una inclinada, una sin fuerzas). Cada renglón y cada fuerza se comparan con números calculados aparte de las fuerzas del modelo, también los estribos y la esbeltez de cada renglón (lo, la que pide la norma, igual a la del motor de CadLink; so de una columna de 30 × 30, el máximo de la norma). El resumen de cada columna se compara con el que da COLUMNA con esa columna escrita a mano, con las demandas que arma el motor de CadLink, y con la revisión del motor de columnas (CadLink.Diseno), con los datos de su renglón. También se comprueban las columnas de planta baja, que ya cumplen lo; una lo escrita a mano que no cumple; una columna no restringida con su k y otra restringida; que al volver a leer se queda lo escrito y lo que sale del modelo se vuelve a leer; COLUMNA y COMBINACIONES como estaban, las unidades y la selección de ETABS de vuelta, los avisos, más de 24 combinaciones, el libro guardado sin macros, la tabla en la app y el tiempo con 40 columnas.

## Zapatas aisladas: todas las zapatas de las columnas del modelo de ETABS

El libro «ZAPATA AISLADA - NTC 2023» revisa una zapata a la vez en las hojas ZAPATA AISLADA y COMBINACIONES. Su hoja **ETABS** sirve para revisar de un jalón las zapatas de todas las columnas de concreto del modelo. Tiene tres botones: **LEER DE ETABS TODAS LAS ZAPATAS**, **CALCULAR TODAS LAS ZAPATAS** y **PROPONER LAS ZAPATAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, junto a las combinaciones que se leen, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «ZAPATA AISLADA (2).xlsx».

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
- la posición de la columna en la zapata, B, L, h y la parrilla inferior (varilla y separación en x y en y): los de la hoja ZAPATA AISLADA, porque no salen del modelo. Escriba los de cada zapata en su renglón, o pulse PROPONER LAS ZAPATAS (abajo). La posición se elige de la lista: central, de lindero o de esquina;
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

**Qué propone.** PROPONER LAS ZAPATAS le pide la zapata de cada renglón al dimensionamiento automático de CadLink (el «Proponer» del motor de zapatas, con lo que se corrigió en la versión 1.2.0) y después calcula el renglón como CALCULAR TODAS LAS ZAPATAS, para que el resumen diga si cumple con la hoja:
- pone el renglón en ZAPATA AISLADA como CALCULAR (la columna, su f'c y su posición) y le da al motor todas sus combinaciones de una vez, las mismas que CALCULAR pone en COMBINACIONES. El motor no tiene el tope de 12 renglones, así que no hay tandas;
- lo demás sale de la hoja ZAPATA AISLADA, igual para todas las zapatas: el desplante, el terreno, los materiales, el recubrimiento, los pesos, qué varillas van en la capa de abajo, la parrilla superior (o ninguna, si dice NO) y las espigas. Así la hoja revisa la propuesta igual que el motor;
- la varilla de cada dirección es la del renglón: la que trae la hoja o la que usted le ponga. El motor elige su separación. Solo si con esa varilla no hay zapata que cumpla (ni a 10 cm da el acero que hace falta), usa la que sigue en la lista de la hoja (#3, #4, #5, #6, #8, #10 y #12) y lo dice;
- escribe en el renglón B y L (los volados crecen de 5 en 5 cm), h (de 5 en 5 cm) y la separación de cada dirección (de 2.5 en 2.5 cm).

**Lo que usted escribe manda.** CadLink apunta en una columna oculta de la hoja ETABS (AO) lo que escribió en cada renglón: B, L, h, sx y sy, al leer de ETABS (los de la hoja ZAPATA AISLADA) y al proponer. Si usted cambia alguno de esos cinco, el renglón es suyo: PROPONER no lo cambia, lo calcula con lo suyo y el cuadro lo dice. Para que lo proponga, borre su B, L y h. Cambiar la varilla, la posición o la columna no hace suyo el renglón: son datos de la propuesta. Al volver a leer de ETABS, cada renglón (por su nudo) se queda con lo que tenía, también con lo que escribió CadLink, así que pulsar PROPONER otra vez vuelve a proponer las que eran propuestas.

**Lo que el motor no resuelve.** El renglón se queda como estaba, se calcula así y el cuadro dice por qué:
- una de lindero o de esquina que pide más de 1.5 veces el área de la centrada: lleva trabe de liga o va en una zapata combinada. Con sismo pasa casi siempre, porque el ancho efectivo de una zapata de lindero no pasa mucho del de la columna. Funciona cuando el momento lleva la carga hacia adentro de la zapata;
- la columna desplazada del centro (x0 o y0 de ZAPATA AISLADA distinto de cero) en una dirección sin colindancia: el motor la pone al centro;
- sin espigas en ZAPATA AISLADA (número = 0): la hoja nunca cumpliría el acero que cruza la interfaz (6.10.3.4.1);
- un dato de la hoja que no entiende.

Al final ZAPATA AISLADA y COMBINACIONES quedan como estaban. Un cuadro dice cuántas propuso, cuántas cumplen con la hoja, cuáles no y por qué, cuáles van con una varilla mayor que la del renglón, cuáles no cambió por tener medidas suyas, cuáles no se propusieron y el volumen de concreto de las zapatas. Con el modelo de prueba, 40 zapatas se proponen y se calculan en unos 2 segundos.

**En la hoja como app** la tabla de zapatas sale como tabla: la forma, los lados, el f'c, la posición, las medidas y el armado son datos que se pueden cambiar antes de calcular (la forma, la posición y las varillas, de una lista), y el resultado sale en verde o en rojo. Para no imprimir mil renglones vacíos, la lectura lleva el área de impresión de la hoja ETABS hasta la última zapata.

**El libro sigue sin macros.** El código de los tres botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkZapatas.bas` y `CadLinkEtabs.bas`, el mismo del libro de muros, dentro del ensamblado) que CadLink agrega al libro solo en memoria. PROPONER le pide su zapata al motor de diseño de CadLink con `CreateObject("CadLink.Diseno")`, un objeto que da el intérprete de VBA de CadLink (en Excel no existe). El libro se reconoce por sus hojas y sus nombres definidos, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», es el mismo .xlsx con lo leído y lo calculado: en Excel se ve la hoja ETABS con su resumen (y la hoja oculta _FUERZAS), sin estos botones, que solo existen en CadLink.

Comprobado en `tools/prueba-macros-etabs` (`Zapatas.cs`) con un modelo de prueba: seis columnas de concreto en sus apoyos (con giro de 0°, 90°, 180° y 270°, una circular y dos f'c), y lo que no debe salir (un castillo, una columna girada, una con su punto de inserción fuera del nudo, una de otra forma, los dos apoyos de un muro, uno de una losa, uno sin columna, uno con dos columnas, una contratrabe y una columna sobre una trabe). Cada renglón y cada reacción se comparan con números calculados aparte de las del modelo. El resumen de cada zapata se compara con el que dan ZAPATA AISLADA y COMBINACIONES con esa zapata escrita a mano y con el motor de zapatas de CadLink (CadLink.Diseno), también una de esquina calculada en dos tandas. También se comprueban las hojas como estaban, las unidades y la selección de ETABS de vuelta, los avisos, el libro guardado sin macros, la tabla en la app, lo que se queda al volver a leer y el tiempo con 40 zapatas.

PROPONER se comprueba en el mismo modelo. Cada propuesta es la de «Proponer» llamado aparte con los mismos datos, y cumple con la hoja (su resumen se compara con ZAPATA AISLADA y COMBINACIONES escritas a mano). Un renglón escrito a mano no cambia; uno con #3 va con #4 y se dice; la de esquina y las de columna desplazada no se proponen y se dice por qué. También se comprueba que volver a proponer da lo mismo, que un renglón propuesto al que se le cambia h ya no se toca, que volver a leer conserva lo que escribió CadLink y que, con B, L y h borradas, el renglón se propone. En `tools/prueba-hojas-ntc` se revisa en la hoja la propuesta de diez casos: central, circular, capa de abajo en y, con parrilla superior, columna de otro f'c, tres terrenos, uno de lindero y uno de esquina. En `tools/prueba-diseno` se comprueba lo que la hoja le fija al motor: la capa de abajo, la varilla de cada dirección y la parrilla superior.

## Vigas de acero: todas las vigas del modelo de ETABS o de SAP2000

El libro «Conexiones de Acero» revisa una viga IR a la vez en la hoja REVISION DE VIGAS (clasificación de la sección, flexión con pandeo lateral, cortante y deflexiones). Su hoja **ETABS** ya traía dos botones del libro: «1. LEER VIGAS SELECCIONADAS EN ETABS» y «2. ENVIAR FILA ACTIVA A REVISION DE VIGAS». Ahora tiene tres más, a su derecha: **LEER DE ETABS TODAS LAS VIGAS DE ACERO**, **LEER DE SAP2000 TODAS LAS VIGAS DE ACERO** y **CALCULAR TODAS LAS VIGAS**. Son de CadLink: salen en la app de la hoja y en la vista como hoja, y los corre CadLink, sin Excel. También funcionan en las copias del libro con otro nombre, como «ACERO (2).xlsm».

**Qué vigas lee.** No hace falta seleccionar nada en ETABS ni marcar las secciones: las de acero salen del catálogo de ETABS y casi nunca llevan notas. Se lee cada barra (frame) del modelo que cumple dos cosas:
- su sección es de un material de acero (Steel, o formado en frío) en ETABS;
- ETABS la diseña como viga: su orientación de diseño es «Beam», que ETABS da a las barras horizontales. Es la misma regla que «Solo vigas = SI» (celda C6) del botón 1.

Las columnas y los contravientos (orientación «Column» y «Brace») no se leen; el cuadro final dice cuántos hay. Un larguero inclinado de una cubierta a dos aguas es un contraviento para ETABS. Si quieres que se lea, escribe «VIGA DE ACERO» en las notas de su sección (Define > Section Properties > Frame Sections > la sección > Notes). No importan las mayúsculas ni los acentos, y puede llevar algo más, como «Viga de acero (largueros)». Una barra con una lista de selección automática (Auto Select) se lee con su sección de análisis, la que usó ETABS en el último análisis.

**Con SAP2000.** «LEER DE SAP2000 TODAS LAS VIGAS DE ACERO» hace lo mismo con el modelo abierto en SAP2000. Se conecta como «Conectar SAP2000» de MODOS DE VIBRACION, y escribe los mismos renglones con las mismas celdas de la hoja (C3, C5 y Q3 a Q6). Lo que cambia es lo que SAP2000 no tiene:
- **La orientación de diseño.** La API de SAP2000 no la da. Una barra de acero es viga si es horizontal: su parte vertical es a lo más la décima parte de su largo, o sea una pendiente de hasta 10 %. Es la regla que CadLink ya usaba con ETABS cuando ETABS no daba la orientación. Las verticales son columnas y las inclinadas, contravientos. Un larguero inclinado se lee si su sección dice «VIGA DE ACERO» en sus notas, como con ETABS.
- **Los pisos y las etiquetas.** En el renglón, la etiqueta es el nombre de la barra y el piso es su elevación: «Z = 3.50 m», o «Z = 7.00 a 8.00 m» en una inclinada. Los renglones van de la elevación más alta a la más baja y, en cada una, por nombre.
- **Los perfiles.** Los del catálogo de SAP2000 se llaman como en ETABS («W12X26»), y la búsqueda en IMCA5 es la del libro. De los 289 perfiles W del catálogo AISC 16, encuentra 269, cada uno con su peralte y su peso. Los 20 que IMCA5 no trae son de los más pesados: W14X176, W14X808, W14X873, W18X192, W21X223, W21X248, W21X275, W36X231, ocho W36 de 286 a 925 lb/ft, W40X655, W44X368 y W44X408. El cuadro los dice con su nombre. Un nombre propio, como «IR 305X38.7», tampoco se encuentra: la regla del libro busca «W12X26».

Lo demás es igual: la envolvente, la deflexión, las cargas equivalentes, todo en kgf-cm, y al terminar SAP2000 se queda con sus unidades y con los casos que tenía seleccionados para los resultados. El botón 1 del libro solo lee de ETABS.

**Qué escribe.** Un renglón por viga, el mismo que escribe el botón 1 si seleccionas esas vigas: etiqueta, piso, nombre, sección, perfil de IMCA5, L, Pu, Vu, Mu+ y Mu− con su combinación, la deflexión con la combinación de servicio (relativa a los apoyos, los desplazamientos de los nudos y la absoluta), L/Δ, Δ ≤ L/240 y las cargas uniformes equivalentes wCM, wCM,d y wCV. Usa las mismas celdas que el botón 1:
- C3: la combinación de servicio para la deflexión;
- C5: las combinaciones de diseño, según el grupo de C4 (con «*», todas menos la de servicio);
- Q3 a Q6: los casos de carga muerta y viva para las cargas equivalentes.

A la derecha de lo del botón 1 van las columnas de CadLink:

| Columna | Qué dice |
|---|---|
| Y Claro (cm) | el claro de la viga en el modelo, de apoyo a apoyo (abajo) |
| Z Lb (cm) | la Lb con que se revisa la viga: al leer, la mayor separación entre sus secundarias, o su claro si no le llega ninguna (abajo); la cambias tú |
| AC Lb/L | Lb entre el largo de la barra: 1.00 si Lb es su largo, 2.00 en una viga de dos tramos sin secundarias, menos de 1 si le llegan secundarias o si escribiste una Lb más corta |
| AN (oculta) | de qué programa, barra y archivo del modelo son el claro y la Lb, como «ETABS 1174 \| Edificio A.EDB» |
| AO Lb: de dónde sale | de dónde salió la Lb: «separación entre secundarias: 3 tramos, el mayor de 2.40 m», «el claro: no le llegan secundarias», o «escrita a mano (la leída: 240 cm)» si escribiste otra |
| AP y AQ (ocultas) | la Lb que se leyó y la nota de la lectura, las que muestra AO |

Las combinaciones se buscan sin distinguir espacios ni mayúsculas. Si una combinación de diseño o la de servicio no existe en el modelo, lo dice y no lee nada, como el botón 1. Si falta un caso de Q3 a Q6, lee todo menos las cargas equivalentes y lo dice. En las columnas AA y AB quedan los casos y las combinaciones del modelo, para copiar sus nombres exactos.

Los renglones van del piso más alto al más bajo y, en cada piso, por etiqueta (B2 antes que B10). Todo se lee en kgf-cm. Al terminar, el programa se queda con sus unidades y con los casos y combinaciones que tenía seleccionados para los resultados, también si algo falla a media lectura. Antes de escribir se borra lo leído antes y el resumen anterior.

**El claro.** El claro de cada viga es el del modelo, de apoyo a apoyo. Casi siempre es el largo de la barra. Pero si el modelo la parte en tramos en un nudo que no la sostiene, el claro sigue por el tramo que continúa en línea recta hasta un nudo que sí la sostenga. Pasa en un eje sin columna, en una barra dividida para ponerle una carga, o donde le llega una secundaria. Un nudo sostiene la viga si:
- le llega o pasa por él una columna, o una barra inclinada (un contraviento);
- pasa por él otra viga más fuerte, de una pieza o en dos barras en línea (abajo);
- tiene un apoyo (una restricción).

Una viga que le llega y ahí acaba no la sostiene: es una secundaria, que se apoya en la trabe y no al revés, esté la trabe partida en ese nudo o de una pieza. Medir solo el tramo daría una Lb más corta que la de verdad, del lado inseguro. Las losas y los muros no cuentan. El cuadro final dice qué vigas están partidas en tramos, en cuántos y su claro. L (columna G) sigue siendo el largo de la barra, como en el botón 1: con ella se revisan las deflexiones.

**Dos vigas que se cruzan.** Si las dos siguen del otro lado del cruce, sostiene la de mayor momento de inercia (I33 de su sección, el de ETABS o SAP2000): la otra acaba ahí su claro. Si son iguales (la misma sección, o una diferencia de 1 % o menos), ninguna sostiene a la otra y las dos siguen. En los dos casos cada una arriostra a la otra en el cruce. Por eso una secundaria partida en las trabes (varias barras en línea) no se junta a través de ellas: la trabe es más fuerte.

**La Lb: la separación entre secundarias.** Dijiste que donde llegan vigas secundarias a una trabe, su Lb es la separación entre ellas. Al leer, la Lb de cada viga es la mayor distancia entre dos puntos arriostrados seguidos a lo largo de ella:
- sus extremos, los apoyos del claro;
- cada punto donde le llega una secundaria o la cruza otra viga (de cualquier material y sección);
- cada punto donde le llega un contraviento fuera del plano vertical de la viga.

No la arriostran las columnas (no la detienen de lado; si la sostienen, son un extremo del claro) ni un contraviento en el plano vertical de la viga, como el de un marco en V invertida. Una barra cuenta si se aparta 10° o más de ese plano. Si no le llega nada, su Lb es su claro. Todas las barras de una viga llevan su claro y su Lb: una trabe partida en los nudos de sus secundarias da lo mismo que de una pieza. Por ejemplo, una trabe de 9 m con secundarias a 2 y a 5 m tiene tramos de 2, 3 y 4 m: su Lb es 400 cm, y la columna «Lb: de dónde sale» dice «separación entre secundarias: 3 tramos, el mayor de 4.00 m». Una secundaria continua sobre varias trabes lleva la mayor separación entre ellas («separación entre trabes»).

Lo que llega a la viga entre los extremos de una de sus barras se ve por su posición, a 1 cm o menos: la secundaria que llega a una trabe de una pieza, que ETABS divide por dentro ahí. Dos barras que se cruzan sin un nudo en el cruce cuentan con ETABS, que las une ahí al analizar, salvo que a una le quites la división automática (Assign > Frame > Frame Auto Mesh Options). Con SAP2000 no cuentan: SAP2000 solo las une si las divides en el cruce o les asignas la división automática, y si no están unidas el modelo corre igual. El cuadro final dice qué vigas tienen secundarias, con su Lb y su claro.

**Escribe la Lb donde el patín tenga otro soporte lateral.** En la columna Lb (cm) del renglón va la longitud sin soporte lateral del patín de compresión de esa viga; en la app de la hoja es una casilla. Por ejemplo, 50 cm en una viga cuyo patín de compresión sostiene una losa o una lámina bien conectada. En cuanto la escribes, «Lb: de dónde sale» dice «escrita a mano» y cuál se había leído. Al volver a leer el mismo modelo, la Lb que escribiste se queda y la leída se vuelve a medir con el modelo nuevo; la que escribiste se reconoce por el programa, el nombre de la barra y el archivo del modelo. El cuadro dice cuántas se quedaron. En una hoja leída antes de esta versión, la Lb leída era el claro: la que sea igual al claro se vuelve a medir y la distinta se queda. No se toma la Lb escrita para otro archivo (en un libro copiado de otra obra, la barra «12» es otra viga) ni la de un renglón del botón 1, que no dice de qué modelo es; el cuadro también lo dice.

Un renglón que escribió el botón 1 del libro no trae claro ni Lb: se revisa con Lb = L, o con la Lb que le escribas. Si después de leer con CadLink usas el botón 1, sus renglones nuevos quedan junto a la Lb de las vigas de antes; CALCULAR la reconoce como de otra viga, la borra, revisa esa viga con Lb = L y lo dice.

**Qué calcula.** CALCULAR TODAS LAS VIGAS pasa cada renglón por REVISION DE VIGAS con las reglas del botón 2:
- escribe la identificación, con el programa del que viene la viga («B3 / AZOTEA (ETABS 1)» o «101 / Z = 3.50 m (SAP2000 101)»), Mu (|Mu| máx), Vu, L y el perfil;
- si la viga tiene deflexión del modelo, escribe «ETABS» como origen de la deflexión (la opción de la hoja para la del modelo, también con SAP2000) y la deflexión relativa;
- escribe la Lb del renglón;
- lo demás (el acero, E, Cb, las cargas, el tipo de construcción) se queda como lo tiene la hoja, igual para todas las vigas.

La regla de antes, «la Lb de REVISION DE VIGAS para todas, sin pasar de L», ya no existe: cada viga lleva la suya. Lb decide la flexión. Las 65 vigas W12X14 que trae la plantilla, de 4.47 a 4.88 m, vienen del botón 1 (sin Lb) y se revisan con Lb = L, y no cumple ninguna: D/C de flexión de 1.85 a 3.08, por pandeo lateral elástico. Son secundarias (simplemente apoyadas: su momento negativo es cero): a una secundaria no le llegan otras vigas, así que leídas con CadLink su Lb seguiría siendo su claro. Las ayuda la losa, no la regla nueva. Con su Lb escrita en el renglón:

| Lb | Cumplen |
|---|---|
| L (447 a 488 cm) | 0 de 65 |
| 300 cm | 6 |
| 250 cm | 63 |
| 240 cm | las 65 (la más cargada llega a D/C 0.98) |
| 50 cm (patín sostenido por la losa) | las 65 |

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
- «Lb = L (sin Lb en el renglón)», si el renglón no traía Lb (uno del botón 1);
- «Lb = L (su Lb era de otra viga)», si la Lb del renglón era de otra viga (arriba);
- si la viga lleva una carga axial mayor que 0.1·A·Fy. Entonces ya no trabaja solo en flexión (16.1.2.1; en marcos contraventeados las vigas van en flexocompresión, 3.2.1.4). REVISION DE VIGAS no usa Pu, así que esa viga se revisa aparte en flexocompresión (9.1) o flexotensión (9.2);
- si la viga no tiene deflexión de ETABS (o de SAP2000). Entonces su deflexión no se revisa, porque la de la hoja sería de otra viga, y no cuenta para el resultado;
- si los datos del perfil en IMCA5 no son congruentes (la revisión de la hoja).

Al final REVISION DE VIGAS queda como estaba. Un cuadro dice cuántas cumplen y cuáles no, cuáles no tienen deflexión, cuáles llevan carga axial, cuáles se revisaron con Lb = L porque su renglón no traía Lb, y qué Cb se usó. El cálculo es rápido: 150 vigas en menos de un segundo con el modelo de prueba. La barra de estado dice en cuál va. Si «Detener macro» lo para a medias, los resúmenes escritos se quedan y REVISION DE VIGAS queda con la última viga que recibió, como después del botón 2.

Para ver una viga con todo detalle, selecciona su renglón y usa el botón 2. REVISION DE VIGAS queda con esa viga y sus dibujos; escribe ahí su Lb, porque el botón 2 no la cambia.

**En la hoja como app** la tabla de vigas sale como tabla, con el resumen a la derecha y «Lb: de dónde sale» al final, y Lb (cm) es una casilla en cada renglón. Una viga sin deflexión de ETABS sale abajo de la tabla, en un renglón de texto. Los textos del resumen son cortos a propósito: la app deja fuera de la tabla un renglón con un texto escrito de más de 80 letras. «Lb: de dónde sale» es una fórmula que muestra la nota oculta de AQ, y por eso no cuenta.

**Las macros del libro no cambian.** El código de los tres botones son dos módulos de VBA de CadLink (`CadLink.Memorias/Macros/CadLinkAcero.bas` y `CadLinkEtabs.bas`, dentro del ensamblado). CadLink los agrega al libro solo en memoria. El libro se reconoce por su módulo ETABS_Vigas y sus hojas ETABS, REVISION DE VIGAS e IMCA5, no por el nombre del archivo. El libro guardado, y el que entrega «Exportar a Excel», lleva el mismo `xl/vbaProject.bin` de la empresa, con lo leído y lo calculado en la hoja ETABS. En Excel salen solo los botones del libro. Si el libro está abierto en Excel, CadLink no corre los suyos y dice que son de CadLink.

**Dos arreglos de CadLink.**
- Los tres botones del libro que leen las vigas seleccionadas en ETABS se detenían en CadLink con «No coinciden los tipos»: el botón 1 de la hoja ETABS, el de REVISION DE VIGAS y el de VIGAS SECUNDARIAS. El intérprete de VBA de CadLink no entendía `mt.SubMatches(0)` de la búsqueda del perfil en IMCA5. Ya lo entiende, y los tres corren en CadLink sin Excel.
- Las notas de una sección I (las que dicen «VIGA DE ACERO» en un larguero inclinado) se pedían con `PropFrame.GetI`, un nombre que ya no tienen ni ETABS ni SAP2000. Ahora se piden con `PropFrame.GetISection`, el de la API, y con GetI solo si GetISection no está. Con un ETABS de verdad, un larguero inclinado no se leía por su nota.

Comprobado en `tools/prueba-macros-etabs` (`Acero.cs`):
- un modelo de ETABS de tres pisos: vigas IR de cuatro perfiles (una con lista de selección automática, una con su modificador de I33, un larguero inclinado con la nota), lo que no debe salir (columnas, contravientos y una trabe de concreto) y lo que se omite y se dice (un ángulo horizontal, dos perfiles que no están en IMCA5, una viga sin resultados y una sección que no se lee);
- un piso de ETABS con vigas partidas de varias maneras: en un nudo sin nada y donde les llega una secundaria (se juntan, 2 y 3 tramos), donde pasa la trabe principal sin partirse, en un apoyo, con un quiebre, donde pasa una columna de corrido y donde pasa una trabe en diagonal (no se juntan);
- la Lb: una trabe de una pieza con 2 y con 3 secundarias a distintas separaciones (la mayor), la misma partida en los nudos de sus secundarias (el mismo claro y la misma Lb), una secundaria continua sobre cuatro trabes de tres maneras (de una pieza sin nudo en los cruces, partida en las trabes, con las trabes partidas), dos vigas que se cruzan (más débil, igual y más fuerte), una trabe sin secundarias, un contraviento fuera de su plano y uno en su plano, una columna que llega abajo y una que pasa de corrido;
- la Lb escrita que se queda al volver a leer (también en una hoja leída con la versión anterior), la leída que se vuelve a medir cuando cambia el modelo, la de otra viga después del botón 1, la de un renglón del botón 1 y la de otro archivo;
- un modelo chico de SAP2000 (en el SAP2000 de prueba, en kip-in): vigas de cuatro perfiles, una partida en un nudo sin nada y otra en un apoyo, un larguero inclinado con la nota y otro sin ella, columnas, un contraviento, una trabe de concreto y un perfil del catálogo que no está en IMCA5;
- la Lb con SAP2000: la trabe con 2 secundarias de una pieza y partida, el cruce de dos vigas en un nudo que comparten, y la secundaria de una pieza que cruza trabes sin nudo (con SAP2000 no cuenta);
- los 289 perfiles W del catálogo AISC 16 en el SAP2000 de prueba.

Cada renglón se compara con números calculados aparte de las fuerzas del modelo (la envolvente, y la deflexión y las cargas equivalentes de una viga simplemente apoyada) y, los de ETABS, número por número con el que da el botón 1 del libro con esas vigas seleccionadas. El resumen de cada viga se compara con el que da REVISION DE VIGAS con esa viga y su Lb escritas a mano, y con el botón 2 del libro. También se comprueban:
- REVISION DE VIGAS como estaba;
- las unidades y la selección de ETABS y de SAP2000 de vuelta;
- los avisos, con ETABS y con SAP2000;
- la orientación por la geometría si ETABS no la da;
- las 65 vigas de la plantilla con Lb = L y con su Lb escrita (50, 240, 250 y 300 cm);
- la columna «Lb: de dónde sale» en la tabla de la app de la hoja;
- el `xl/vbaProject.bin` idéntico;
- los botones solo en este libro;
- el tiempo con 150 vigas.

## La varilla #2, solo para estribos

Dijiste «la var #2 solo debe ser estribos». En los libros de la empresa, el #2 ya no se ofrece para lo que no es
estribo, y si alguien lo escribe (o lo pega), una revisión lo marca: **«NO CUMPLE: el #2 es solo para estribos»**. El #2
de estos libros es el de los estribos (en Rev. Muros, DATOS E19 dice «fy estribos (alambrón ≥ 2100)»), y el refuerzo
horizontal en las juntas tiene que ser de barras corrugadas o de alambres corrugados laminados en frío
(NTC-Mampostería 2023, 6.5.3.1.1).

**Rev. Muros.Mampo**
- **Hojas CS, varillas en las juntas** (6.5.3, el bloque «RESISTENCIA DEL MURO CON VARILLAS EN LAS JUNTAS»): la varilla
  (BB7) se escoge del #2.5 al #8, y la que trae el libro es la #2.5. Debajo de «REV.», en el renglón de los datos (BH7),
  está su revisión:
  - «NO CUMPLE: el #2 es solo para estribos»;
  - «NO CUMPLE: Ø 7.9 mm > 0.75 hj = 7.5 mm (4.2.2.2.1)» si la varilla no cabe en la junta. NTC-Mampostería 2023,
    4.2.2.2.1: el diámetro del refuerzo horizontal no será menor que 3.5 mm ni mayor que tres cuartas partes del
    espesor de la junta. La junta hj es la de DATOS E22;
  - «CUMPLE».

  La REV. de cada muro con varillas (la del bloque de varillas y la «REV. CUANTÍA» de los muros que llevan ALAMBRE) dice
  MAL si BH7 no cumple, y RESUMEN la cuenta en «Refuerzo horizontal fuera de norma o requerido».
- **La junta es ahora de 1.2 cm** (DATOS E22; lo pediste en la ronda 7). Con hj = 1.2 cm, 0.75 hj = 9 mm y la #2.5
  (7.9 mm) cabe; con 1 cm (7.5 mm) no cabe, y BH7 lo dice. La norma deja juntas de 10 mm con piezas mecanizadas y de
  hasta 12 mm si llevan refuerzo horizontal (10.2.4.1.2); con piezas artesanales, de hasta 15 mm (10.2.4.1.3). Escribe
  en DATOS E22 la junta que vas a especificar en los planos. La #3 (9.5 mm) pide una junta de 12.7 mm o más.
- **La barra longitudinal del castillo** no puede ser del #2:
  - DATOS E40 (la de omisión; la usan las dalas de los antepechos) tiene ahora su lista, del #2.5 al #8, y H40 dice
    NO CUMPLE si es del #2;
  - en las hojas FC, la barra del castillo de cada muro (K) ya no ofrece el #2, y la «REV. ACERO LONG.» (Z) dice MAL
    con un #2 aunque el acero alcance el mínimo; RESUMEN la cuenta en «Castillos / refuerzo interior fuera de norma»;
  - en las hojas AP, la «REV. ACERO DALA» dice MAL si la dala del antepecho lleva #2, y su DECISIÓN, NO PASA.
- **Las hojas de entrada** (MPB … M9N): la barra del castillo y las de los muros de concreto se escogen del #2.5 en
  adelante; el ESTRIBO No. sigue ofreciendo el #2.
- **El dibujo del refuerzo** (en la vista de la hoja, DATOS y CS) sigue a la hoja: dibuja la varilla que tenga, con su
  doblez a 90° en el castillo, y, si es del #2, la primera nota lo dice, NO CUMPLE. El anclaje no se revisa, ni en la
  hoja ni en el dibujo: lo pediste así («omite la revisión»).
- Una corrección de paso: la «REV. CUANTÍA» del muro del renglón 227 de CS-PB no revisaba «sh ≤ 6 hiladas»
  (6.5.3.2.1), como los demás. Ya lo revisa.

**6. Cadenas y Castillos**
- Las varillas longitudinales («Var N°» de las dos cantidades, I y K) se escogen del #2.5 en adelante; la del estribo
  («# Var Est») sigue con el #2.
- «¿Cumple? db ≤ mín(t, h)/6 (4.2.2.1.2)» dice primero «NO CUMPLE: el #2 es solo para estribos» si alguna de las dos
  cantidades de varillas longitudinales es del #2. La segunda cantidad que viene vacía, «0 × #2», no cuenta: así la
  escribe también el botón que agrega castillos y cadenas.

**Lo que no cambia.** Este cambio no tocó las macros de los dos libros ni movió ninguna celda: cambiaron listas,
fórmulas y rótulos en su lugar, y dos celdas que estaban vacías (BH7 de cada hoja CS y H40 de DATOS). Los resultados se
guardaron con el cálculo de CadLink y Excel recalcula al abrir el libro. El cambio lo hace
`tools/ntc2023_varilla_estribos.py`. (Después, en la ronda 7, cambiaron con tu permiso dos macros: las del grupo A de
Rev. Muros y «Quitar renglones en blanco» de Cadenas y Castillos.)

**Las trabes** (ronda 7: «quita la varilla del #2 de las trabes en acero longitudinal, déjala en estribos porque luego
hay que revisar trabes existentes»):
- **TRABES DUCTILES - NTC 2023.** Las varillas de las corridas, de los bastones y de la piel (C54, C56, C58, C60, C62,
  C64, C66 y C69) se escogen de una lista, del #2.5 al #12. El estribo (C76) sigue sin lista y acepta el #2, para
  revisar trabes existentes; en estos marcos 14.7.3.3 pide el #3 (el #4 con varillas mayores que el #10), y «Revisión:
  diámetro del estribo» lo dice. En el apartado 8, «Revisión: varillas longitudinales del #2.5 o mayores» dice dónde hay
  un #2 que sí va («El #2 es solo para estribos: corridas superiores») y NO CUMPLE, y el estado global lo cuenta; un
  grupo con cantidad 0 no cuenta. La base en la norma: a flexión van barras corrugadas (tabla 2.4.2.2.4.a), y las
  corrugadas empiezan en la #2.5 (tabla C2.4.2). El libro lo escribe `tools/hojas_ntc/trabes_ductiles.py`, y
  `tools/prueba-hojas-ntc` sigue dando lo mismo que el motor, también con un estribo del #2. Si revisas una trabe
  existente con estribos de alambrón del #2, escribe su fyt real: la hoja usa la que le des.
- **TRABES DE CONCRETO - NTC 2023 - CORREGIDO** (de la empresa) no cambió: sus varillas, las longitudinales y la del
  estribo, se escogen de su tabla AN7:AN14, del #2.5 al #12, así que el #2 no se ofrece en ningún lado, ni en el
  estribo. «CALCULAR TODAS LAS TRABES» no escoge varillas: calcula cada trabe con las de la hoja TRABE.
- **Los demás libros.** LOSA MACIZA, ZAPATA CORRIDA, LOSA DE CIMENTACION (también su contratrabe crítica, del #3 al
  #10) y LOSA DE ESCALERA no ofrecen el #2 en ninguna lista (empiezan en el #2.5 o en el #3). En acero no aplica.

## Rev. Muros.Mampo: la junta de 1.2 cm, la fluencia de las varillas en las juntas y el grupo A

Lo que contestaste en la ronda 7 ya está en el libro de la pestaña Hojas de cálculo:

| Pregunta | Lo que dijiste | Qué cambió |
|---|---|---|
| ¿«1.5 CARGA MAX» en las macros M2, M4 y M8? | «sí haz el cambio» | Las macros del grupo A leen «1.5 CARGA MAX» |
| fyh de las varillas en las juntas, ¿4 200? | «pon la fluencia de los 2» | En cada hoja CS, fyh se escoge de una lista: 4 200 o 6 000 |
| ¿La junta por omisión en 1.2 cm? | «sí ponlo» | DATOS E22 = 1.2 cm |
| ¿Revisar el anclaje de la #2.5 en el castillo? | «omite la revisión» | No se revisa, y el dibujo ya no lo dice |

**La fluencia de las varillas en las juntas (hojas CS, BD7).** Es el dato de la hoja que usan todos sus muros en el
bloque «RESISTENCIA DEL MURO CON VARILLAS EN LAS JUNTAS», y el de los muros que llevan ALAMBRE. Ahora es una lista con
las dos:
- **4 200 kg/cm²**: varilla corrugada de grado 42, la de la #2.5 o mayor. Es la que trae el libro.
- **6 000 kg/cm²**: alambre (o varilla) corrugado laminado en frío, de grado 60. Es el máximo que deja la
  NTC-Mampostería 2023 (6.5.3.1.3: fyh no mayor que 600 MPa).

El encabezado (BD5) dice «FLUENCIA fyh ▼ (fila 7): 4200 o 6000» y el renglón de las unidades (BD8) dice cuál es cuál. Al
escoger la celda en Excel, su mensaje lo dice también. Escoge la del acero que vas a especificar en los planos: el número
de la varilla no dice su grado (la norma cita varilla corrugada de grado 42, NMX-B-506, y varilla o alambre corrugado de
grado 60 laminado en frío, NMX-B-072). En la vista
de la hoja como app, la lista sale cuando DATOS E69 dice VARILLAS EN JUNTAS o AMBOS (con MALLA ELECTROSOLDADA esas columnas
están ocultas).

**La junta (DATOS E22): 1.2 cm.** La norma deja juntas de 10 mm con piezas mecanizadas y de hasta 12 mm si llevan refuerzo
horizontal (10.2.4.1.2); con piezas artesanales, de hasta 15 mm (10.2.4.1.3). Con 1.2 cm la #2.5 (7.9 mm) cabe en la
junta (no más de 0.75 hj = 9 mm, 4.2.2.2.1), y la revisión de la varilla de cada hoja CS (BH7) dice CUMPLE. La junta
también entra en la cuantía máxima de las varillas, 0.05 hj fyh/sh (6.5.3.3.2).

**Qué cambia en el ejemplo del libro.** M1X de planta baja, con la #2.5 cada 3 hiladas de 7 cm (sh = 21 cm), en un muro
de 15 cm de tabique (f'm = 20 kg/cm², fan = 1):

| | Antes (fyh 6 000, hj 1 cm) | Ahora (fyh 4 200, hj 1.2 cm) |
|---|---|---|
| ph·fyh = Ash/(sh·t)·fyh | 9.33 kg/cm² | 6.53 kg/cm² |
| 0.05 hj fyh/sh | 14.29 kg/cm² | 12.0 kg/cm² |
| Cuantía máxima: el menor de máx(3, 0.15 f'm fan) y 0.05 hj fyh/sh | 3 kg/cm² | 3 kg/cm² |
| La varilla en la junta (BH7) | NO CUMPLE: Ø 7.9 mm > 7.5 mm | CUMPLE |
| REV. de las varillas del muro | MAL (6.53 y 9.33 pasan de 3) | MAL |
| (ph·fyh)e, la que da resistencia (≤ 0.1 f'm fan) | 2 kg/cm² | 2 kg/cm² |

Con este tabique, 0.15 f'm fan = 3, así que la cuantía máxima es 3 kg/cm², igual que la mínima: las varillas pasan solo
con ph·fyh de 3 exacto. El RESUMEN no cambia: 12 muros de planta baja y 14 del nivel 1 no pasan por cortante, y 0 en
«Refuerzo horizontal fuera de norma o requerido», porque los muros que necesitan refuerzo lo llevan de malla (DATOS E69).

**El grupo A.** Las macros del grupo A (los botones 3 «DINÁMICO GRUPO A» y «ESTÁTICO GRUPO A», y los antepechos) toman
ahora «1.5 CARGA MAX», como dice el PANEL. Las del grupo B siguen con «1.4 CARGA MAX». Ver «Rev. Muros.Mampo: "LEER TODO
DE ETABS"» para lo que hace el botón de CadLink con las copias de antes.

**El anclaje de las varillas en el castillo.** No se revisa, ni en la hoja ni en el dibujo del refuerzo. El dibujo sigue
mostrando el doblez a 90° dentro del castillo y cuánto entra la varilla (ver «El refuerzo del muro en la vista de la
hoja»).

**Las memorias que ya tenías.** Las copias del libro que ya estaban en una memoria no cambian: siguen con hj = 1 cm,
fyh = 6 000 y las macros del grupo A como venían. Con una copia nueva del libro («Copia nueva», en la pestaña Hojas de
cálculo) tienes todo lo de arriba. En una copia de antes también puedes escribir la junta en DATOS E22 y la fluencia
en BD7 de cada hoja CS.

**Lo que no cambia.** Ninguna celda se movió: cambiaron dos datos (BD7 de las hojas CS y DATOS E22), sus rótulos y la
lista nueva. Los resultados se guardaron con el cálculo de CadLink y Excel recalcula al abrir el libro. Las hojas las
cambia `tools/ntc2023_muros_juntas.py`, y las macros, `tools/muros_grupo_a.py`. «Exportar a Excel» sigue entregando el
libro con sus fórmulas y sus macros.

## La losa nervada y la viga HSS

Los dos libros que subiste a tu repositorio de libros ya están en CadLink, tal cual (las macros de la viga HSS, byte por
byte):

| Libro | Dónde está en «Hojas de cálculo» | En la memoria |
|---|---|---|
| LOSA NERVADA 2D SIN CAPITEL - NTC 2023.xlsx | SISTEMA DE PISO → «Losa aligerada (nervada en dos direcciones)», en el lugar del pendiente «Losa aligerada» | Capítulo 3, «DISEÑO DE LOSA NERVADA EN DOS DIRECCIONES», con DATOS, GEOMETRIA, FLEXION, CORTANTE y RESUMEN |
| VIGA HSS - NTC 2023.xlsm | ACERO → «Vigas de acero HSS (OR)», junto a las vigas de acero | Capítulo 4, «DISEÑO DE VIGAS DE ACERO HSS», con VIGA OR |

La losa nervada llena el pendiente de la losa aligerada porque en las NTC «losa aligerada» es la losa plana con
casetones (6.7.2.6), y sus nervaduras son las de las losas encasetonadas (6.7.8). Este libro es esa losa apoyada
directamente en columnas, sin capitel. Si después subes otra (con capitel, o apoyada en trabes), entra sola al final de
SISTEMA DE PISO.

Las dos se ven como app, se calculan sin Excel (CadLink da lo mismo que Excel en sus 292 y 102 fórmulas), se ven como
hoja, entran a la memoria (vista previa y Word) y «Exportar a Excel» entrega el libro con sus fórmulas y su macro. TABLAS
(de la losa) y PORTADA, ETABS, ACEROS e IMCA5 (de la viga) son de consulta: no entran a la memoria, pero se abren desde el
selector «Hoja».

### Losa nervada en dos direcciones, sin capitel

Losa encasetonada (reticular) apoyada en columnas, de ductilidad baja, por el método directo:
- **DATOS**: el proyecto, f'c y su clase, fy, los factores de carga del grupo y los de resistencia.
- **GEOMETRIA**: el tablero (l1, l2, columnas, tipo de tablero), la sección nervada (h, firme, nervaduras, casetón), la
  zona maciza alrededor de la columna, los requisitos geométricos (6.7.2.6.3 y 6.7.8.1), el espesor mínimo (tabla
  6.7.3.1.1), las cargas y si se puede usar el método directo.
- **FLEXION**: Mo de cada dirección, su reparto a franjas (tabla 6.7.2.6.4.2), las nervaduras de franja de columna y
  central (positivo y negativo), el negativo al paño de la columna en la zona maciza, la integridad y la malla del firme.
- **CORTANTE**: el punzonamiento a d/2 del paño de la columna y del borde de la zona maciza con el momento transmitido,
  el acero sobre la columna en c2 + 3h, el cortante en las nervaduras y la carga concentrada sobre el firme.
- **RESUMEN**: las 30 revisiones con su D/C y su estado. El ejemplo del libro no cumple 12 (es una losa de 30 cm para un
  tablero de 9.48 × 12.20 m).

### Vigas HSS (OR)

La hoja VIGA OR revisa una viga de sección tubular cuadrada o rectangular con la NTC-Acero 2023: clasificación de las
paredes, flexión en los dos ejes con pandeo local y pandeo lateral (solo las rectangulares), cortante en las dos
direcciones, flujo plástico y aplastamiento de las paredes bajo una carga concentrada, deflexión e interacción con la
carga axial. Los elementos mecánicos salen de cargas uniformes (CARGAS) o se capturan (CAPTURA).

El botón **«LEER VIGAS DE ETABS (LO MÁS CRÍTICO)»** (la macro del libro) corre en CadLink como en Excel: selecciona en
ETABS las vigas OR, horizontales o inclinadas, y púlsalo. Lee cada viga con las combinaciones del grupo de la hoja
(B: «1.3 CM + 1.5 CVMAX», «1.4 CARGA MAX», «ENVOL X DIN», «ENVOL Y DIN»; A: «1.5 CARGA MAX», «1.5CM + 1.7CVMAX» y las dos
envolventes; sin importar los espacios), pone en VIGA OR el perfil de IMCA5, el claro, Mux, Muy, Pu y los cortantes del
caso más crítico, y deja el detalle de cada viga en la hoja ETABS. Omite, y lo dice, lo que ETABS clasifica como columna
y lo que no es tubo. Tú capturas Lb, Cb y la deflexión de servicio.

### Lo que encontré en la losa nervada (para que decidas; el libro no se cambió)

Bien hecho, contra la NTC-Concreto 2023: la zona maciza de 2.5h, los anchos de nervaduras, el firme, la separación libre
y las seis hileras de casetones; la tabla 6.7.3.1.1; el reparto a franjas y el ancho de la franja de columna; el acero
mínimo y la #4 continua por nervadura; el punzonamiento con la tabla 5.6.2.1.1, λs, γf y γv; c2 + 3h; el cortante de
las nervaduras con 1.1 veces el de 5.5; la carga concentrada de 1 000 kg sobre el firme; el acero por temperatura.

Lo que no cuadra o conviene revisar:
1. **6.7.8.1.3**: la NTC limita el peralte **total** de la nervadura a 3.5 veces su ancho; la hoja revisa el peralte
   **libre** (h − t), como el ACI 318. Con h = 40, t = 5 y bw = 10 cm la hoja dice CUMPLE y la NTC no.
2. **6.7.6.1.2** (nuevo en 2023): con el cortante del punzonamiento alto, pide un acero mínimo en c2 + 3h. La hoja no lo
   revisa. En el ejemplo pediría 30.8 cm² en 1.10 m.
3. **Solo la dirección X** en tres revisiones: el acero sobre la columna, el cortante de las nervaduras (en Y, con
   l2 = 12.20 m, la nervadura daría D/C 1.72 en vez de 1.09) y el Msc estimado.
4. **Las nervaduras de franja de columna** se revisan con el negativo completo de la franja (la hoja lo dice:
   conservador); en el borde de la zona maciza el momento es mucho menor. Por eso salen «Insuf.» en el ejemplo.
5. **No hay dónde poner varillas adicionales sobre la columna** (6.7.4.2.2.5): la hoja reparte las del ancho macizo a
   la misma separación, y para que el acero en c2 + 3h alcance la mitad del negativo hay que poner 1.73 veces el acero.
6. **El espesor mínimo** se compara con el macizo de igual inercia (21.7 cm) y no con h; es más conservador y la hoja
   dice REVISAR, no NO CUMPLE.
7. **El peso de la zona maciza** entra en la reacción de la columna pero no en Mo (Mo sale unos 4.5 % bajo).
8. **El firme**: 6.7.8.1.8 pide que su malla resista el momento de la carga concentrada; la hoja solo revisa la de
   temperatura. Su punzonamiento usa FR = 0.75; con 0.65 (el de dos direcciones) sería más conservador.
9. Menores: la interpolación del espesor mínimo con fy entre 4 200 y 5 600 usa el mismo factor en las tres columnas (en
   la de tableros exteriores sin vigas da 1 % menos) y extrapola arriba de 5 600; no revisa dos condiciones del método
   directo (columnas desalineadas ≤ 10 % y solo cargas de gravedad), ni el refuerzo por sismo de 6.7.2.6.4.2 b), ni la
   losa como diafragma (6.7.2.6.3.4); f'c ≥ 400 (Clase 1B) sale NO CUMPLE.

En la viga HSS: la hoja ETABS dice «de la hoja COLUMNA OR» y «una fila por columna», y el cuadro de la macro dice
«Columna B21/…» por la viga que rige (textos de la hoja de columnas); el rótulo de B127 dice «Límite de la deflexión
total: L/ , L/ =». La macro escoge el caso crítico con la Rc del claro que ya tenía la hoja (escribe el claro nuevo
después), y si las vigas tienen secciones distintas usa el perfil de la primera para todas (lo avisa). En el ejemplo
del libro Muy es mucho mayor que Mux: en un tubo cuadrado da lo mismo; en uno rectangular revisa que M3 de ETABS sea el
eje fuerte.

### Lo que cambió en la vista como app (también en otros libros)

- **Una tabla no se corta por una referencia larga.** El RESUMEN de la losa sale en una sola tabla, y las referencias
  largas se parten en renglones para que la D/C y el estado se vean. El RESUMEN del libro de acero también: su tabla
  llega a 300 revisiones y las demás siguen abajo, todas a la vista.
- **Los textos que escribes son datos.** Un texto con el color de los datos junto a su nombre con «=» («Proyecto =»,
  «Identificación =») se escribe en una caja, como los números. También en LOSA DE CIMENTACION («Proyecto»), LOSA MACIZA
  (las combinaciones de ETABS), TRABES DE CONCRETO («Trabe», «Ubicación», las combinaciones) y la hoja ETABS de ZAPATA
  AISLADA.
- **Una fórmula no es unidad.** Si el formato del valor ya trae su unidad, el texto corto de la derecha («teq·γc»,
  «bo·d», «IMCA5») va como nota. También en el libro de acero («IMCA5», «ACEROS»).

## El libro de cargas: cuando ETABS no contesta, y la base de materiales

### «SINCRONIZAR CON ETABS» ya no deja congelado a CadLink

Antes, si después de «Aceptar» en el cuadro «Sincronizar con ETABS … ¿Continuar?» ETABS no contestaba, CadLink se quedaba esperándolo
para siempre: la barra seguía en «Corriendo» y «Detener macro» no hacía nada. La macro del libro no cambió; lo que cambió es cómo
CadLink espera a ETABS (y a SAP2000), en todos los botones de las hojas:

- **Lo normal no cambia.** Si ETABS contesta enseguida, la macro corre igual que antes.
- **A los 5 s** sin respuesta, la barra de la hoja dice qué se le pidió a ETABS y cuenta los segundos, por ejemplo: «ETABS no
  contesta desde hace 12 s (DatabaseTables.ApplyEditedTables, aplicar las tablas editadas)…».
- **A los 30 s** CadLink pregunta una vez «¿Seguir esperando?». **Sí**: sigue esperando (puedes pulsar «Detener macro» cuando
  quieras). **No**: la macro se detiene. Lo que tarda de por sí (correr el análisis, diseñar, abrir o guardar el modelo, arrancar
  ETABS) no pregunta: solo avisa.
- **«Detener macro»** deja de esperar en ese momento.

Si la macro se detiene así, lo que alcanzó a hacer se queda en el libro (como en Excel) y un cuadro dice qué no contestó. Antes de
volver a pulsar el botón, revisa en ETABS:

1. **Un cuadro abierto.** Es lo más común: ETABS espera que le contestes algo y su ventana quedó detrás de CadLink. Búscala en la
   barra de tareas o con Alt+Tab y contesta el cuadro.
2. **Que no esté analizando o guardando**, y que no esté trabado (si no responde a nada, ciérralo y ábrelo otra vez).
3. **Los Load Sets.** ETABS puede hacer después lo que se le pidió (por ejemplo, aplicar la tabla de Load Sets cuando cierras su
   cuadro). Revísalos en Define > Shell Uniform Load Sets, o vuelve a pulsar «SINCRONIZAR CON ETABS»: compara y solo cambia lo que
   falte.
4. **Las unidades.** Normalmente CadLink le regresa a ETABS las unidades que tenía al terminar cada macro. Si la macro se detuvo
   porque ETABS no contestaba, no se las regresa (no contestaría, y un cambio de unidades que le llegara tarde podría caer a la
   mitad de la siguiente macro): revisa las unidades de ETABS, abajo a la derecha de su ventana.

Si vuelve a pasar, la barra dice exactamente qué llamada no contestó: con eso se sabe qué hacía ETABS.

### La base de materiales

**Dónde está.** En la hoja **BASE DE MATERIALES** del libro «2. ANALISIS DE CARGAS», después de MATERIALES. La traen las copias de
trabajo nuevas; los libros de cargas que ya tenías (copias hechas antes de esta versión) siguen como estaban. No sale en la memoria:
es una hoja de consulta.

**Qué trae.** Las tablas 1.A (pesos volumétricos) y 1.B (cargas muertas) de la NTC-Criterios y Acciones 2023: 195 materiales con su
grupo, unidad, valor mínimo y máximo, «por cada x cm» cuando la tabla lo dice, y la fuente. Abajo, **TUS MATERIALES**: 120 renglones
para los tuyos. Los «Recubrimientos» de la tabla 1.A (azulejo, loseta, mosaico, granito) son pesos por área, en kg/m², aunque la
tabla 1.A esté en t/m³; la hoja lo dice.

**Cómo se escoge un material.** En ANALISIS, la columna Material de cada capa es una lista con, en este orden, los de MATERIALES (el
catálogo de la empresa), los tuyos y los de la NTC. Escoges el material, escribes el espesor (m) y el peso de la capa sale solo:

- en t/m³: peso volumétrico × espesor (Basalto de 5 cm: 0.05 × 2 600 = 130 kg/m²);
- en kg/m²: el valor tal cual, sin espesor (Azulejo: 15 kg/m²);
- «por cada x cm»: valor × espesor / x (Relleno de concreto ligero, 40 kg/m² por cada 2.54 cm, con 2.54 cm: 40 kg/m²).

Si un material está en más de una lista, manda MATERIALES, luego el tuyo, luego la NTC. Por ejemplo, Aplanado de yeso sale con los
1 800 kg/m³ de MATERIALES y no con los 1.1 a 1.5 t/m³ de la NTC. Si quieres otro valor en una sola capa, escríbelo en «Carga
directa» de esa capa, como antes.

**El valor de diseño.** Cuando la tabla da un intervalo (Granito: 2.4 a 3.2 t/m³), la base toma el **máximo**, el más desfavorable
para la carga muerta: Granito sale con 3.2 t/m³. Arriba de la hoja, «Valor de diseño» se puede cambiar a **MÍNIMO** para todo el
libro: la NTC-CyA pide el valor mínimo probable cuando una carga muerta menor es más desfavorable para la estabilidad (volteo,
flotación, lastre, succión por viento). Para las cargas de los Load Sets, déjalo en MÁXIMO.

**Cómo agregar los tuyos.** En TUS MATERIALES escribe el nombre, la unidad (t/m³ o kg/m², de la lista), el mínimo y el máximo (si
solo tienes uno, escríbelo en los dos) y, si el valor es «por cada x cm», la x. La columna Aviso dice si falta algo. En cuanto el
renglón está completo, el material sale en la lista de ANALISIS y la barra de CadLink dice «quedó en tu base de materiales». Si le
pones el nombre de uno de la NTC, manda el tuyo. Los valores de la NTC también se pueden cambiar, pero ese cambio se queda en ese
libro: para que te sirva en otros proyectos, agrégalo en TUS MATERIALES con el mismo nombre.

**Tus materiales en tus otros proyectos.** CadLink guarda los tuyos en tu computadora
(`%LOCALAPPDATA%\CadLink\materiales-cargas.json`, junto a tus preferencias) y los pone en cada libro de cargas que abre, en las copias
nuevas y en las de tus memorias. También pasan a tu base los que tenga un libro y tu base no (por ejemplo, los que agregaste en
Excel). Lo que ya tiene un libro no se cambia solo: si un material está en el libro y en tu base con valores distintos, el libro se
queda con el suyo (los números de un proyecto no cambian al volver a abrirlo) y la barra lo dice. Si borras uno o le cambias el
nombre en CadLink, sale de tu base y ya no aparece en los libros nuevos; los que ya lo tienen se quedan con el suyo. Lo que borres en
Excel solo se borra de ese libro. Para llevarte tus materiales a otra computadora, copia ese archivo a la misma carpeta.

**En Excel.** «Exportar a Excel» entrega el libro con la base, sus listas y sus fórmulas, y con las macros intactas. Un cuidado: si
corres en Excel «SINCRONIZAR CON ETABS» (cuando trae un Load Set que solo estaba en ETABS) o «NUEVO LOAD SET EXCEL», el bloque de
ANALISIS que la macro limpia vuelve a las fórmulas de antes, que solo buscan en MATERIALES: ahí un material de la NTC o tuyo pesa 0
hasta que abras el libro en CadLink, que las pone al día. Con los botones en CadLink no pasa.

**Un arreglo en el libro de la empresa.** La columna «blq» de CARGAS dice en qué renglón de ANALISIS empieza el bloque de cada uso, y
estaba mal desde el uso 4. Las macros la usan para ocultar los bloques y para limpiar el bloque de un uso nuevo o traído de ETABS:
escribían encima de la suma del bloque, y el uso traído de ETABS podía quedar con carga muerta 0. En el libro nuevo ya está bien (las
macros no cambiaron). En tus copias viejas sigue mal: revisa los usos que se trajeron de ETABS en esos proyectos.

## Qué tan rápido debe sentirse una hoja

En la pestaña «Hojas de cálculo», con la hoja vista como app:

- **Al escribir un dato**, el resultado sale en menos de un décimo de segundo en casi todas las hojas. Las que más
  calculan: MUROS DE CONCRETO ARMADO, hasta tres décimas con un dato de la geometría (se vuelve a calcular la
  superficie de interacción del muro), y el espectro de 500 renglones del análisis sísmico, una o dos décimas contando
  lo que tarda la página en poner sus valores.
- **La barra de estado de abajo dice cuánto tardó** cada dato, con la celda y el valor:
  «● Calculado en CadLink en 0.12 s · C18 = 70 · se guarda solo en unos segundos».
- **Solo se vuelve a calcular lo que depende del dato que escribiste.** Lo demás conserva su resultado, que es el mismo.
  Por eso un dato que mueve casi todo (f'c, el espesor o la longitud del muro) tarda más que uno que mueve poco (la
  fuerza de una combinación, el nombre de un muro). En CS-PB de la revisión de muros, un dato recalcula unas
  400 fórmulas en lugar de 31 000.
- **Mientras escribes, la ventana no se traba.** El libro se guarda solo 2.5 s después del último dato, en segundo
  plano. Si escribes otro dato mientras se guarda, el guardado se deja para la siguiente pausa y el dato no lo espera.
  Después de guardar, CadLink ya no vuelve a leer el libro entero (antes se trababa hasta 2.7 s en MUROS DE CONCRETO
  ARMADO y 1.7 s en la revisión de muros).
- **El primer dato en una hoja de la empresa** hace tu copia de trabajo, y la copia se queda con lo que ya estaba
  leído y calculado: no se vuelve a leer el libro ni se pierde el lugar de la página.
- **Con la memoria abierta**, su vista previa se rehace cuando vuelves a la pestaña «Memorias», no con cada guardado.
- **La primera vez que abres un libro grande tarda**: la revisión de muros de 7 a 10 s («Preparando el cálculo en
  CadLink…»), MUROS DE CONCRETO ARMADO unos 4 s, COLUMNAS DE CONCRETO 1 s, los demás menos de un segundo. Las demás
  hojas del mismo libro ya no.

### Si algo sigue lento

1. Mira la barra de estado: cuánto dice «Calculado en CadLink en … s», en qué libro y en qué hoja.
2. Si un dato pasa de medio segundo, anota el libro, la hoja, la celda y el valor que escribiste (la barra los dice:
   «C18 = 70»). Anota también si tenías la memoria abierta y si tenías Excel abierto con otro libro.
3. Si la ventana se traba (no deja escribir ni mover la hoja) unos segundos después de escribir, anota lo mismo. Con la
   memoria abierta y cálculos «como imagen», CadLink le pide a Excel las imágenes al volver a la pestaña «Memorias», y
   eso tarda mientras Excel las hace.
4. Si el libro está abierto en tu Excel, lo calcula Excel y no CadLink (la barra dice «En vivo con Excel»). Ciérralo en
   Excel para que lo calcule CadLink.
5. Para medirlo en la PC: en `tools/prueba-memorias`, `dotnet run -- tiempos "LIBRO.xlsm" "HOJA"` hace lo mismo que la
   ventana con diez datos y dice cuánto tarda cada paso (escribir, recalcular, armar la página, guardar y lo que pasa
   después de guardar). Sin libro, mide todos los de `Plantillas/Hojas`.

## Lo que hacía Excel, ahora en CadLink

Desde la versión de esta ronda, **ningún botón de macro abre Excel**. Lo que antes mandaba un botón a Excel (o a Excel escondido) lo hace CadLink con su intérprete de VBA, como lo haría Excel, y lo guarda en el libro igual que Excel:

- **Hojas nuevas, copiadas, borradas y renombradas** (`Worksheets.Add`, `ws.Copy Before/After`, `ws.Delete`, `ws.Name =`, `ws.Move`). Una hoja nueva se llama «Hoja1», «Hoja2»…; una copia, «IRREGULARIDADES (2)», con sus valores, fórmulas, formato, botones y gráficas. Al renombrar, las fórmulas y nombres que leían la hoja la siguen («='Otra hoja'!A1»); al borrarla, quedan con `#¡REF!`. Con `DisplayAlerts` encendido, borrar una hoja pregunta, como Excel. Lo usan las irregularidades del libro de sismo (la copia de respaldo en IRREG_RESPALDO, oculta, y la hoja con la que miden el alto de los textos) y «GRÁFICAS P-M» de Rev. Muros.
- **Formato condicional** (`Range.FormatConditions`: `Add` con `xlCellValue` o `xlTextString`, `Delete`, `.Font.Color`, `.Font.Bold`, `.Interior.Color`). El veredicto de las irregularidades y de las distorsiones sale en verde, rojo o amarillo, y así queda en el Excel exportado.
- **Gráficas** (`ChartObjects`, `Chart`, `SeriesCollection.NewSeries`, `XValues`, `Values`, marcadores, colores, etiquetas por punto, títulos y ejes). Las de «FUERZA CORTANTE» del libro de sismo y los diagramas P-M de Rev. Muros se guardan como gráficas de Excel, con sus series ligadas a las celdas, y la vista de la hoja en CadLink las dibuja como las demás.
- **Insertar y borrar celdas y renglones** (`Range.Insert`, `Range.Delete`, `EntireRow`, `EntireColumn`, con `Shift:=xlDown/xlUp/xlToRight/xlToLeft`). Como en Excel: las celdas se recorren con su formato, las fórmulas de todo el libro siguen a sus celdas (un rango crece si se inserta adentro y se achica si se borra; lo que apuntaba a una celda borrada da `#¡REF!`), y se recorren las celdas combinadas, las validaciones, el formato condicional y el área de impresión; con renglones o columnas enteros, también los altos, los anchos y los dibujos. Si el corrimiento partiría una celda combinada, CadLink no lo hace (error 1004, como Excel). Lo usan «Agregar K», «Agregar CC», «Agregar CD», «Agregar CI» y «Quitar renglones en blanco» de Cadenas y Castillos.
- **Capturas a Word** («CAPTURAS DE HOJAS A WORD» de Rev. Muros). La macro cree que habla con Word; CadLink arma el documento con el generador de la memoria: un subtítulo por hoja y su captura como **imagen vectorial** (EMF, nítida con cualquier zoom), como la pegaba Excel, una por página, al tamaño que le pone la macro, con el formato de la empresa y sin portada (ver «Capturas a Word como imagen»). El `.docx` queda junto al libro («Memoria_Capturas_AAAAMMDD_HHMM.docx») y el cuadro final de la macro dice dónde. No se abre Word.
- **Los de los modos de vibrar** («Dibujar Modelo», «Animar / Pausar», «Reiniciar», ◀ ▶ ⊕ ⊖) los hace la animación de CadLink en la hoja MODOS, sin correr la macro.
- `VBA.IsNumeric(...)`, `VBA.Trim$(...)` y las demás funciones de VBA pedidas con el nombre de su biblioteca.

**Si algo no se puede.** Antes de correr, CadLink revisa lo que la macro llama. Si usa algo que todavía no hace (dibujar formas sobre la hoja, cortar celdas, PowerPoint), o la corrida llega a algo así, el botón no se corre: un cuadro dice qué botón, qué instrucción y dónde (módulo, procedimiento y renglón de la macro), y el libro se queda como estaba. Hoy ningún botón de los libros de Plantillas/Hojas llega ahí.

**Si el libro está abierto en Excel.** Con el libro abierto en tu Excel, o en la vista de Excel de CadLink («Calcular aquí (Excel)»), los botones no corren: CadLink pide cerrarlo (guárdalo antes si cambiaste algo) y volver a pulsar el botón. Los dos escribirían el mismo archivo y uno perdería lo del otro.

**Cómo se comprueba.** En `tools/prueba-macros-etabs`:
- `dotnet run --no-build -- inventario` corre cada botón de cada libro (90 botones en 14 libros) con el ETABS de prueba y dice si CadLink lo corre completo, y si no, qué y dónde. La tabla queda en `$TMPDIR/prueba-macros-etabs/inventario.md`.
- `dotnet run --no-build -- sin-excel` corre los botones que antes iban a Excel, guarda el libro y lo revisa contra lo que haría Excel: las hojas, el respaldo oculto con sus botones, las gráficas, el formato condicional, el corrimiento de Cadenas y Castillos (fórmulas, área de impresión, combinadas, formato), el `.docx` de las capturas; y que el archivo es un paquete bien hecho y conserva sus macros.
- `dotnet run --no-build -- solo <secciones>` corre una o varias secciones (la máquina se puede quedar sin memoria con todas juntas).

## Trabes de concreto: diseñar todas las trabes del modelo, una por una o a mano

El libro «TRABES DE CONCRETO - NTC 2023 - CORREGIDO» tiene tres botones de CadLink para diseñar. Están en la hoja
TRABE, arriba (entre el título y «GRUPO =»), y en la hoja ETABS, abajo de los de leer y calcular. Los corre CadLink,
sin abrir Excel. Las macros del libro no cambian: «Exportar a Excel» entrega el libro de siempre.

### Cómo se marca una trabe en ETABS o en SAP2000

En el modelo, la sección de la trabe dice «TRABE DE CONCRETO» en sus notas:
Define > Section Properties > Frame Sections > la sección > Notes. No importan las mayúsculas, los acentos ni los
espacios de más («Trabe de concreto (eje B)» también sirve). Las contratrabes («CONTRATRABE DE CONCRETO»,
«CONTRA TRABE…») no entran: se diseñan en su propio módulo, y el cuadro final dice cuántas se saltaron.

Una «trabe» para estos botones es una **sección de trabe que usa el modelo**: la que tiene al menos un frame.
Las secciones definidas que ningún frame usa no salen. Solo se diseñan secciones rectangulares.

### DISEÑAR TODAS LAS TRABES

1. Lee el modelo abierto: ETABS o SAP2000 (si están abiertos los dos, pregunta cuál). Usa las combinaciones de la
   hoja ETABS (D7, según el grupo de la estructura).
2. Para cada sección de trabe que usa el modelo junta la envolvente de todos sus frames: la mayor b, h y L, y el
   mayor de cada momento y cortante, con su combinación y la trabe de donde sale. Es la misma regla de «Leer trabes
   seleccionadas de ETABS (la más desfavorable)».
3. Llena la hoja TRABE con esa envolvente. «Trabe =» queda con el nombre de la sección (T25X50) y «Ubicación =»
   dice qué trabes son («Envolvente de 3 trabes (ETABS): AZOTEA B1, B2 · N1 B1»).
4. Propone el armado con el detallador de vigas de CadLink (NTC-Concreto 2023): las corridas de arriba y de abajo
   (varilla y cantidad), la varilla de cada bastón, el estribo y sus ramas, y la piel. Usa varillas del #4 al #8 y
   estribos del #3 al #5. La cantidad de bastones y la separación de los estribos las sigue calculando la hoja con
   sus fórmulas.
5. Revisa con la hoja TRABE. Si la hoja pide más que el motor, CadLink lo ajusta y lo dice en el cuadro: una
   varilla más gruesa si no alcanza la separación libre, un estribo más grueso o una rama más por cortante, una
   corrida más abajo, una piel más gruesa por torsión. Lo que pide otra sección (b, h o f'c: «Aumentar sección»,
   «Aumentar peralte») no lo cambia CadLink: la trabe sale NO CUMPLE y el cuadro dice por qué.
6. Cada trabe queda en **su propio libro**:
   - La primera va en el libro donde pulsó el botón si ese libro todavía tiene **la trabe de ejemplo** de la hoja
     de la empresa (vea abajo). CadLink no pregunta: la trabe del modelo toma el lugar del ejemplo, y así la memoria
     no lleva ninguna sección con la trabe de ejemplo.
   - Si el libro ya tiene una trabe del modelo (diseñada antes) o una que usted llenó a mano (con AGREGAR TRABE, o
     editada), no se toca y todas las trabes van en copias.
   - Las demás van en copias de este libro, «TRABES DE CONCRETO - NTC 2023 - CORREGIDO - T30X60.xlsm». Con una
     memoria abierta, cada copia entra a la memoria en la sección de trabes. Sin memoria, quedan en
     Documentos\CadLink\Hojas de cálculo.
7. El cuadro final dice cada trabe con su armado, si cumple y dónde quedó.

Los datos que no vienen del modelo (f'c, fy, grupo, apoyos CONTINUO o EXTREMO, c1 y c2, torsión Tu, momentos de
servicio) salen de la hoja TRABE del libro donde pulsó el botón. Escríbalos antes de diseñar.

**Cuándo un libro «todavía tiene la trabe de ejemplo».** La hoja de la empresa trae una trabe de ejemplo ya llena
(25 × 50, «Trabe = Envolvente: C25, C26, …»). Un libro la tiene todavía si las casillas que dicen cuál es la trabe
son las de la hoja de la empresa: «Trabe =», «Ubicación =», b, h, L, los momentos y cortantes con sus
combinaciones, la envolvente a décimos (AU7:AV17) y el armado (corridas, bastones, estribo, ramas, piel). Es lo
que pasa con una copia nueva sin tocar. Si solo cambió f'c, fy, los apoyos, c1 y c2, Tu o el grupo, el libro
sigue teniendo la trabe de ejemplo: la primera trabe del modelo va en él y se queda con esos datos. Si cambió una
de esas casillas (b = 35, otro armado, un número escrito encima de una fórmula), es una trabe suya y no se toca;
el cuadro final dice cuál casilla («TRABE!F25 = 35 (la hoja de la empresa: 25)»).

Si todas las trabes del modelo ya tienen su libro y pulsa el botón desde una copia que todavía tiene la trabe de
ejemplo, no hay trabe nueva que poner en ella. El cuadro lo dice. Quite esa copia de la memoria, o úsela para una
trabe a mano con AGREGAR TRABE.

**Si vuelve a pulsar DISEÑAR TODAS LAS TRABES**, las trabes que ya tienen su diseño no se tocan: lo que editó en
ellas se queda. Solo se diseñan las secciones nuevas del modelo. Una trabe «ya tiene su diseño» si este libro o
una de sus copias dice esa sección en «Trabe =».

### DISEÑAR TRABE

Lee el modelo y muestra la lista de las trabes que usa: sección, b × h, cuántas trabes y en qué pisos, y cuáles ya
tienen diseño. Escriba el número (o el nombre) de la que quiere y CadLink diseña solo esa, con las mismas reglas:
si el libro donde pulsó todavía tiene la trabe de ejemplo, la trabe va en él, sin preguntar; si no, en su copia.
Si ya tenía diseño, pregunta antes de volver a diseñarla, porque se pierde lo que haya cambiado a mano. Al
terminar, el libro de esa trabe se abre en CadLink (si quedó en una copia).

### AGREGAR TRABE

Es para una trabe que no quiere diseñar con el modelo. Pide el nombre de la trabe (propone «T-1», «T-2»…), que
queda en «Trabe =»; «Ubicación =» queda en blanco.
- Si el libro donde pulsó todavía tiene la trabe de ejemplo, la trabe nueva es la de ese libro: queda con los
  datos de la hoja de la empresa para que los cambie, y con su nombre en «Trabe =» ya es suya (deja de ser el
  ejemplo: otro DISEÑAR TODAS no la toca).
- Si no, hace un libro nuevo con la hoja de la empresa y sus datos por omisión. Con una memoria abierta entra a la
  memoria. Al terminar, se abre en CadLink para llenarlo a mano.

### Cómo se edita un diseño

Cada diseño es un libro como cualquier copia: ábralo y cambie lo que quiera (varillas, cantidades, estribos,
apoyos, momentos). La hoja TRABE recalcula y revisa al momento.
- Con memoria: pestaña Memorias > la sección de la trabe > «Editar en CadLink».
- Sin memoria: los libros están en Documentos\CadLink\Hojas de cálculo.

Para forzar una cantidad de bastones, escriba el número en su casilla (en lugar de la fórmula), como siempre.

## El armado de la trabe: el dibujo en la vista de la hoja y en la memoria

La hoja TRABE del libro de trabes («TRABES DE CONCRETO - NTC 2023 - CORREGIDO.xlsm», y sus copias con otro nombre de libro o de hoja) lleva ahora el dibujo de su armado, como el detallado de vigas de STRUCTURAL DESIGN. Sale en la hoja como app y en la memoria de cálculo, y cambia al escribir un dato.

**Dónde sale en la hoja como app.** Al final del apartado «BASTONES: CORTES Y LONGITUDES», en el recuadro «Armado de la trabe». Arriba dice la ubicación de la trabe, b × h, el claro entre ejes y Ln. Lleva cuatro dibujos sobre papel blanco, también con el tema Noche:

- **El alzado entre paños.** Muestra los dos apoyos con sus columnas cortadas arriba y abajo, su eje, y la trabe vecina cortada si el apoyo es CONTINUO. Las corridas van en rojo, de apoyo a apoyo. En un apoyo EXTREMO llevan su doblez a 90° de 12 db; en uno CONTINUO siguen al claro vecino. Los bastones van en azul, junto a su lecho, con su longitud desde el paño: los superiores cruzan el apoyo, como el «Habilitado» de la hoja, y el inferior llega al apoyo si la hoja dice «llega al apoyo: anclar Ld». Los estribos van en gris a su separación, el primero a 5 cm de cada paño, y la piel, si va, también en gris. Las marcas de los cortes A, B y C van en azul claro. Las cotas: L entre ejes, los apoyos y Ln de paño a paño, cada bastón desde su paño y la zona de los estribos. Abajo va su rótulo, por ejemplo «63 E#3 @ 12.5 cm en 7.65 m (2 ramas; el primero a 5 cm del paño)». Cada barra lleva su rótulo como en un plano: «4#6 corridas», «3#5 bastón L = 1.59 m». La altura se dibuja a una escala mayor que el largo, como en STRUCTURAL DESIGN, y el pie del dibujo dice cuántas veces.
- **Los cortes A-A (apoyo izquierdo), B-B (centro) y C-C (apoyo derecho).** A-A y C-C van a un peralte del paño, o a la mitad del bastón superior si es más corto. Cada corte lleva la sección a escala con las barras que pasan por ahí: las corridas como anillos rojos, los bastones rellenos de azul y la piel en gris. También lleva el estribo con sus ganchos de 135°, las grapas si lleva más de dos ramas, las cotas b y h, y debajo sus rótulos: «Sup.: 4#6 corr. + 3#5 bastón», «Inf.: …», el estribo con sus ramas y el recubrimiento, y la piel.
- Debajo van las notas: las corridas con su área, cada bastón con su longitud y su habilitado, los estribos con sus ganchos, la piel, y lo que dice la hoja de la separación libre de cada lecho (14.2), con su CUMPLE / NO CUMPLE. Si la hoja dice «2 lechos o paquetes», los bastones que no caben se dibujan en un segundo lecho, a 2.5 cm libres del primero.
- Pulsar un dibujo lo ve a todo lo ancho; pulsarlo otra vez lo regresa.

**De dónde sale cada medida.** Todo sale de la hoja; el dibujo no recalcula nada:

- de GEOMETRÍA: b, h, r libre, L, c1, c2, los apoyos y Ln;
- el número del estribo, de PERALTE Y CUANTÍAS;
- las corridas, de las tablas «As corrido SUPERIOR» e «INFERIOR»;
- los bastones, de sus tres tablas, y sus longitudes, de «BASTONES: CORTES Y LONGITUDES»;
- las ramas, la separación final y cuántos estribos, de REVISIÓN POR CORTANTE y POR TORSIÓN;
- la piel, de REFUERZO DE PIEL.

Las celdas se encuentran por sus rótulos, no por su dirección. Un dato que no se entiende (un texto donde va un número, una varilla que no está en la tabla de la hoja, un apoyo que no es CONTINUO ni EXTREMO) se dibuja con un valor por omisión y se dice en una nota bajo el recuadro. La vista nunca se cae por eso.

**En la memoria.** Cada hoja TRABE que sale en la memoria lleva después de sus cálculos una figura numerada en su capítulo, por ejemplo «Fig. 4.1 Armado de la trabe de 25 × 50 cm, L = 8.00 m entre ejes (Piso Story1 · BEAM 1): alzado y cortes». Arriba va el alzado y abajo los tres cortes lado a lado, al ancho de la hoja. Entra en el índice de figuras. En la vista previa son los mismos dibujos (SVG), y en el Word van como dibujo vectorial (EMF), que se ve nítido al imprimir y en el PDF. Si la hoja sale en varios rangos, la figura va después del último. Con el libro abierto en Excel, la figura lleva los datos que Excel tiene en pantalla, aunque no se hayan guardado, y el archivo no se toca. La figura se apaga con la misma opción que el diagrama de interacción, «Con su diagrama de interacción 3D (figura)». Esa casilla todavía no se ve en las secciones de trabes: por ahora la figura sale siempre.

**El libro no cambia.** El dibujo es de CadLink. El libro, sus fórmulas y sus macros quedan igual, y «Exportar a Excel» entrega el libro de siempre.

## La memoria: una sola sección por elemento, sin lo que no se ocupa y con los dibujos de las hojas

### Una sola sección por libro (capítulos 3, 4 y 5)

Cuando un libro va varias veces en la memoria (una copia por trabe, por zapata, por columna de otras dimensiones, por
losa), en los capítulos 3, 4 y 5 todas sus copias salen en **una sola sección**: un número, un título y el texto de la sección una
vez. Adentro va cada copia, una tras otra, con un subtítulo sin número en azul con una raya abajo. Desde la segunda,
cada copia empieza en hoja nueva si la sección tiene marcada «Cada hoja en página nueva».

```
4.1 DISEÑO DE MUROS DE CONCRETO ARMADO
4.2 DISEÑO DE TRABES DE CONCRETO
      Trabe T-1 (25 × 50 cm)        sus cálculos
      Trabe T-2 (30 × 60 cm)        sus figuras, sus cálculos
      Trabe T-3 (20 × 40 cm)        su texto, sus cálculos
4.3 DISEÑO DE CADENAS Y CASTILLOS
```

- En el índice, en la portada del capítulo y en el Word, la 4.2 sale una vez. Las figuras siguen la numeración del
  capítulo.
- En la lista de la izquierda cada copia sigue siendo su propia entrada, con el número de su sección y su subtítulo
  («4.2 DISEÑO DE TRABES DE CONCRETO · Trabe T-2 (30 × 60 cm)»). Ahí se eligen sus hojas, su rango, su texto y sus
  figuras, como antes.
- El título y el texto de la sección son los de la primera copia. Si otra copia tiene un texto distinto, sale debajo
  de su subtítulo.
- **El subtítulo sale de la hoja**: el renglón «Trabe =», «Zapata =», «Columna =», «Muro =» o «Cimiento =» del
  libro, con sus medidas (en TRABE, b y h). En las losas: los tableros de la copia en LOSA MACIZA («Identificación del
  tablero =» de cada hoja que lleva), «Escalera de rampa (7 peraltes de 18.0 cm)» o la dentada, el espesor y los
  claros de la losa en una dirección («Losa h = 12 cm · 3 claros (3.00, 3.20, 3.00 m)»), el tablero en dos
  direcciones con su h, y la losa nervada con su «Elemento / nivel» de DATOS. Si a una copia le cambias el título, ese título es su subtítulo. Si la
  hoja no dice nada, va «Trabe 1», «Trabe 2». Si dos copias dicen lo mismo, la segunda lleva su lugar: «Zapata Z-1
  CENTRAL: 2.60 × 2.90 m (3)».
- **El orden es el del catálogo**: muros, muros de concreto, trabes, trabes dúctiles, columnas, cadenas y castillos,
  acero; en el 5, losa de cimentación, zapata corrida, zapata aislada, zapata combinada y cimiento de piedra. Por eso,
  si la obra tiene muros, las trabes son la 4.2 aunque se hayan agregado antes. Lo que muevas con «Subir» y «Bajar» se
  respeta. Solo las copias de un mismo libro no se separan: salen juntas.
- **Una memoria que ya tenías** se abre ya junta y en el orden del catálogo, una sola vez. No se pierde nada: solo se
  mueven secciones enteras, con lo que escribiste y palomeaste en cada una.
- En el capítulo 3 (sistema de piso) también: dos copias de LOSA MACIZA son una sola 3.1, cada una con su
  subtítulo; las figuras siguen la numeración del capítulo 3.

### Lo que no se ocupa no sale

Los bloques de una hoja que solo aplican con una opción no salen en la memoria (vista previa, imagen de Excel y Word)
cuando la opción dice otra cosa. En la hoja como app y en Excel siguen a la vista. Las macros y los libros no
cambiaron.

| Libro | Hoja | Bloque | Sale solo si |
|---|---|---|---|
| TRABES DE CONCRETO | TRABE | REFORZAMIENTO CON PLACAS DE ACERO (columnas T a AL, a la derecha de las deflexiones) | X136 «¿Refuerza?» = SI |
| CIMIENTO DE PIEDRA | CIMIENTO DE PIEDRA | 7. CIMIENTO DE LINDERO: ESTABILIDAD A TORSIÓN | C16 = LINDERO |
| Conexiones de Acero | CONEXION CORTANTE | el despatinado (de «Profundidad del despatinado» a «5.») y «Flexión del extremo despatinado» | C40 = SI |
| | | datos de la unión atornillada; «Distancia a ≤ 9 cm», «Ductilidad» y «Holgura vertical»; 6. TORNILLOS; la ruptura en la línea de tornillos | C53 = ATORNILLADA |
| | | datos de la unión soldada; 6B. SOLDADURA PLACA–ALMA | C53 = SOLDADA |
| | CONEXION RBS | Alma atornillada (Q = 3) | C121 = ATORNILLADA |
| | CONEXION PLACA EXTREMO | 10. ATIESADOR DE LA PLACA | C19 = SI |
| | ATIESADORES | 4. intermedios / 6. de apoyo | C42 = SI / C114 = SI |
| | MOMENTO VIGA-VIGA SOLDADA | 3. TRABE QUE RECIBE, Patín inferior en CONTINUIDAD, placa de cortante de CONTINUIDAD / patines a penetración / 8. CRUCE DIRECTO | C10 = SI / C69 = SI / C11 = SI |
| | UNION VIGA-COLUMNA | 6. LÍMITES DE LA CONEXIÓN PRECALIFICADA y 7. RELACIONES ANCHO/GRUESO | C9 = SI |
| | | placas atornilladas y 9. TORNILLOS / placas soldadas y 10. SOLDADURA | C68 = SI / C68 = NO |
| | | placa de corte atornillada / soldada y sus filetes | C241 = ATORNILLADA / SOLDADA |
| | CONTRAVENTEO X | 7. CRUCE EMPALMADO / 9. SEPARADORES DE ÁNGULOS DOBLES / 10. VIGA INTERMEDIA | C10 = EMPALMADA / C22 = LD / C8 = 2 NIVELES |
| | PLACA GUSSET (y 1, 2, 3) | 2. y 9. soldada / 3. y 10. atornillada | C17 = SI / NO |
| | PLACA BASE | fricción / llave de cortante / cortante en las anclas (la interacción sale siempre) | C144 = FRICCION / LLAVE / ANCLAS |
| | VIBRACIONES | 7. ACTIVIDADES RÍTMICAS | C101 distinto de NINGUNA |
| Rev. Muros.Mampo | CS-… | malla, varillas en las juntas o ambos | DATOS E69 (lo hace la macro del libro al ocultar las columnas; no cambió) |

- Los bloques se reconocen por su título, no por su renglón. Si un libro cambia y CadLink ya no encuentra el título,
  el final o la celda de la opción, el bloque sale como siempre. Nunca se esconde de más.
- Con el libro abierto en Excel, la opción se lee de lo que Excel tiene en pantalla.
- El reforzamiento de TRABE ocupa media hoja. En la tabla de Word esas celdas van en blanco. En la imagen de Excel,
  esos renglones van en su propia imagen sin las columnas del bloque, a la misma escala y pegada a la izquierda. Los
  renglones que solo traían el reforzamiento (158 a 164) ya no salen.
- LOSA DE ESCALERA (rampa y dentada) y ZAPATA CORRIDA (central y de lindero) no traen una celda que diga cuál se usa:
  son hojas aparte. Palomea en «Hojas que salen en la memoria» solo la que va.

### Los croquis de las hojas en la memoria

Casi todos los croquis de los libros (la conexión con sus tornillos y cotas, la zapata con su armado, el tablero de la
losa) están a un lado de lo que se imprime o abajo. En Conexiones de Acero, por ejemplo, el área de impresión es B:E y
los croquis van de la F a la R. La imagen de Excel de la memoria es la del área de impresión, así que no los llevaba, y
la tabla de Word no llevaba ningún dibujo.

Ahora cada croquis sale después del pedazo de la hoja donde empieza, sin número, a su tamaño (como Excel al 100 %,
o más chico si no cabe):

- con la imagen de Excel, los que Excel no copió: cuenta como copiado el que tiene la mitad de sus renglones o más en el pedazo y todas sus columnas (antes tenía que caber entero; el cuadro de texto de la fórmula de Mo, A87:H89, con una hoja que acaba en el renglón 88, salía dos veces: en la imagen y otra vez como croquis); sin Excel (tabla de Word), todos;
- en el Word va como dibujo vectorial (EMF) que Word abre sin complementos; en la vista previa, el mismo dibujo;
- los textos ligados dicen lo que dicen sus celdas;
- no salen las imágenes pegadas dentro de un croquis ni los textos girados. Las ecuaciones salen como su texto, en un
  renglón, y las letras en cursiva salen derechas.

### Los dibujos de CadLink como figuras

Los dibujos que CadLink hace con los datos salen como figuras numeradas después de los cálculos de su hoja, con su pie
en el índice de figuras:

- **el refuerzo del muro**: después de MURO (MUROS DE CONCRETO ARMADO), después de su diagrama de interacción, y después
  de DATOS y de cada hoja CS de Rev. Muros, si las palomeas. Va una figura por lámina (varillas en las juntas, malla
  electrosoldada o muro de concreto armado), con las notas de la norma debajo, en letra chica, con su CUMPLE o NO CUMPLE;
- **los modos 1, 2 y 3 deformados en 3D**: después de la tabla de MODOS (MODOS DE VIBRACION), en 2.3.3 (ver «Los modos 1, 2
  y 3 en 3D en 2.3.3»);
- el diagrama de interacción 3D, como antes.

La casilla «Con sus dibujos de CadLink como figuras (diagrama de interacción 3D, refuerzo del muro)» de la sección
quita las figuras y los croquis.

## Los encabezados de las tablas de varios renglones en la vista como app

Las hojas de Rev. Muros con tablas por muro (MC, CS, FC y CV de cada nivel, y MATERIALES) traen arriba de
la tabla un encabezado de varios renglones: el grupo combinado sobre sus columnas («CORTANTE Y REFUERZO
DISTRIBUIDO»), el nombre de cada columna («BARRA HORIZ.»), el símbolo con su unidad («s (cm)») y un
renglón de notas («n·ab/(pt req·t) ≤ 6.5.7.2.1…»). En la vista como app ese encabezado sale como en la hoja:

- **Los grupos** van arriba, cada uno sobre las columnas que abarca; abajo, el nombre y el símbolo de cada
  columna. Las columnas que Excel tiene ocultas tampoco salen en la app, y el grupo abarca solo las que se ven.
- **Las listas que valen para toda una columna** van en el primer renglón del encabezado, arriba de su
  columna, con fondo verde claro: en MC, la varilla del refuerzo horizontal (BARRA HORIZ.) y la del vertical
  (BARRA VERT.); en CS, la malla (con su área en cm²/m abajo), las caras y la fluencia fyh (con su unidad).
  Se cambian ahí, como en la hoja, y CadLink recalcula todos los muros.
- **EJE Y repite el encabezado de EJE X**, con las mismas listas: cambiar una en cualquiera de las dos tablas
  cambia la misma celda de la hoja, y las dos quedan con el valor nuevo.
- **Las notas de cada columna** (de dónde sale el valor, el inciso de la norma) salen en el globo al pasar el
  ratón sobre el nombre de la columna (los nombres con nota van subrayados con puntos). También van completas
  abajo de la primera tabla, en «Notas de las columnas», que se abre con un clic.
- **El encabezado se queda fijo** arriba al bajar por una tabla larga (CS y FC con 15 muros o más), y la
  columna del muro (M1X, M2X…) se queda fija a la izquierda al recorrer la tabla de lado.
- En CS, el dibujo del refuerzo del muro (la malla) va en EJE X, junto a las listas de la malla que lo mueven.

«¿De dónde sale?» y la barra de estado nombran ahora cada valor con su grupo y su columna: por ejemplo,
«CORTANTE Y REFUERZO DISTRIBUIDO REV. · M8X» en lugar de «Revisión · M8X».

Esto sale de la forma de la hoja (sus celdas combinadas y sus renglones de textos), sin nada escrito para
Rev. Muros: cualquier hoja con un encabezado de tres o más renglones, o con listas dentro del encabezado, se
ve igual. Hoy también lo usa CONDICIONES DE IRREGULARIDAD del libro sísmico («Dirección X» y «Dirección Y»
sobre sus columnas). Las tablas con encabezado de uno o dos renglones se ven como antes.

En Excel, en «Ver como hoja» y en la memoria de cálculo la hoja sale como siempre.

## Solo lo del modelo: los libros de ejemplo no salen

Cada libro de la empresa trae datos de ejemplo (la trabe de 25 × 50, las tablas de un modelo de ETABS, los tableros de
otra casa). Una copia que todavía tiene esos datos **no va en la memoria**: ni sus tablas, ni su título, ni su número. Lo
que sigue se recorre: si los muros de concreto son de ejemplo, las trabes son la 4.1.

En la vista previa queda un aviso amarillo donde iría la sección (en el Word no sale):

```
⚠ 4.1 DISEÑO DE TRABES DE CONCRETO · Trabe 1: tiene los datos de ejemplo de la plantilla; no va en la memoria
  hasta que la llenes o la diseñes desde ETABS.
⚠ Capítulo 4 · DISEÑO DE MUROS DE CONCRETO ARMADO: tiene los datos de ejemplo de la plantilla; …
```

En la lista de la izquierda la sección sale con «—» y «(datos de ejemplo)», y al elegirla, debajo del nombre del libro,
dice lo mismo. Los avisos también salen en el cuadro que aparece al terminar el PDF.

**Cuándo un libro todavía es el ejemplo.** Cuando tiene las mismas hojas que su plantilla de Plantillas/Hojas y lo mismo
escrito en cada celda de todas ellas, también en las ocultas. «Escrito» es el dato de una celda, o que la celda tiene
fórmula. No cuentan:

- los resultados de las fórmulas: si Excel o CadLink recalcularon y guardaron sin que cambiara ningún dato, sigue siendo
  el ejemplo;
- el formato, los renglones y columnas ocultos, el área de impresión y el orden de las hojas.

En cuanto escribes un dato (en CadLink o en Excel), fuerzas a mano una celda que tenía fórmula, o una macro escribe lo
que leyó de ETABS (DISEÑAR TODAS LAS TRABES, LEER DE ETABS, los modos, el sismo), el libro ya es de esta obra y sale.
Si el libro está abierto en Excel y escribiste algo sin guardar, también sale.

**Si los datos de ejemplo son a propósito los de la obra**, marca en la sección «Usar estos datos en la memoria» (debajo del nombre del libro; solo aparece cuando el libro tiene los datos de ejemplo). La sección sale como cualquier otra, sin aviso. Es de cada sección: en dos trabes, cada una lleva la suya. Se guarda en la memoria; las memorias de antes la abren apagada.

**Una sección con algo más.** Si la sección tiene texto, figuras o «Aparece: Siempre», sale con eso y con el aviso, sin
los cálculos del libro de ejemplo. Por eso los lugares de la memoria modelo que llena el libro de sismo (2.3.1
CONDICIONES DE REGULARIDAD…) siguen ahí, con el aviso, hasta que el libro tenga los datos del modelo.

**Si no se puede saber, sale.** Un libro propio (que no salió de Plantillas/Hojas), una plantilla que ya no está o un
libro que no se puede leer salen como siempre. Si actualizas una plantilla después de copiar el libro, la copia ya no es
igual a la nueva plantilla y también sale.

## Capturas a Word como imagen

«CAPTURAS DE HOJAS A WORD» de Rev. Muros pone cada hoja capturada como **imagen vectorial** (EMF), como la pegaba
Excel: se ve nítida con cualquier zoom, al imprimir y en el PDF. La dibuja CadLink sin Excel, con lo que la hoja tiene
ahora:

- los rellenos;
- los bordes, con su grueso y su color;
- los textos con su tamaño, negritas, color y alineación;
- las celdas combinadas;
- sin lo oculto.

Va una por página, centrada y al tamaño que le pone la macro: al ancho y al alto de la página, hasta 1.6 veces el
tamaño de la hoja, sin pasar del ancho útil.

Como en Excel, un texto que no cabe pasa a las celdas vacías de al lado. Si aun así no cabe, la letra se achica lo
necesario en lugar de cortarse o salir «####». La letra es Arial. El texto girado sale derecho y la cursiva sale
derecha.

La memoria sigue igual: con Excel, las hojas van como la imagen que hace Excel; sin Excel, como tabla de Word.

## Escribir a mano sobre una fórmula del libro (y volver a «automático»)

Algunos libros traen datos que ya tienen una fórmula por omisión. En la hoja TRABE son la **cantidad de
bastones** (G77, G81 y G85: «escriba un número para forzarla») y **«Colocar»** de la piel (F98). En
Conexiones de Acero son varias celdas verdes (PORTADA, punto 2: «Algunas celdas verdes traen una fórmula
por omisión… Puede sobrescribirlas con un valor»). CadLink las deja escribir igual que Excel.

**Cuáles se pueden escribir.** Son las celdas con fórmula que tienen **el color de los datos** de su hoja
(el verde o amarillo de las celdas que se llenan). Hay una condición: en esa hoja, las fórmulas con ese
color deben ser pocas, a lo más la mitad de los datos con ese color. Si el color también pinta resultados,
no sirve para distinguirlos. Con los libros de hoy son 25 celdas:

| Libro | Hoja | Celdas |
|---|---|---|
| TRABES DE CONCRETO | TRABE | G77, G81, G85 (bastones), F98 (piel) |
| Conexiones de Acero | REVISION DE VIGAS | C67 a C70 (los momentos de Cb, «Por omisión: viga simplemente apoyada…») |
| | VIGAS SECUNDARIAS | C105 (Ec) |
| | CONTRAVENTEO X | C63 (K fuera del plano), C198 (K de la placa) |
| | PLACA GUSSET y sus copias 1 a 3 | C11 (E, de la hoja CONTRAVENTEO) |
| | CONTRAVENTEO EXCENTRICO 1 a 3 | C200 (bc), C201 (nw), C222 (xc) |
| VIGA HSS | VIGA OR | C80 (Lb, «Por omisión = L») |

Los resultados (las celdas sin el color de los datos) siguen sin poder escribirse. Si escribes en uno, la
barra de estado dice «Esa celda tiene una fórmula del libro: se calcula sola».

**Cómo se ve.** La celda se ve como un dato. Muestra el valor que da la fórmula, en cursiva y con borde
punteado, y a un lado la marca **automático**. Pulsa la marca para ver «¿De dónde sale?» con la fórmula.

**Escribir.** Escribe un número (o elige SI / NO en «Colocar»). El valor reemplaza la fórmula, como en
Excel, y se recalcula todo lo que depende de él. Por ejemplo, con la cantidad de bastones cambian la
separación libre (F90, F92, F94), el dibujo del armado y las revisiones. Desde ese momento:

- la caja lleva un borde ámbar;
- la marca dice **a mano · automático daría 3**, o sea lo que daría la fórmula con los datos de ahora;
- junto a la marca aparece el botón **↺ automático**.

**↺ automático** vuelve a poner la fórmula del libro y el resultado se calcula otra vez. Escribir la
fórmula a mano en la caja hace lo mismo. Basta con que sea la misma fórmula, aunque tenga otros espacios o
esté en minúsculas.

**«¿De dónde sale?»** de una celda forzada dice «Escrito a mano» y «La fórmula era…». Muestra la fórmula
en palabras y como la escribe Excel, lo que daría ahora, y el botón ↺ automático. Mientras la celda está
forzada no depende de nada. Por eso, si pones el foco en el dato del que dependía (por ejemplo, la varilla
del bastón), ya no se marca la celda forzada.

**Dónde se guarda.** El valor escrito queda en la celda del libro, como si lo hubieras escrito en Excel.
La fórmula que tenía se guarda dentro del mismo archivo, en una parte propia de CadLink. Excel la conserva
al abrir y guardar el libro y no la muestra. Esto tiene tres consecuencias:

- **«Exportar a Excel»** entrega el libro con el valor escrito, igual que Excel.
- Si ese libro se vuelve a abrir en CadLink, la celda sigue forzada y ↺ automático recupera su fórmula.
- Si en Excel escribes otra fórmula en esa celda, gana la de Excel. CadLink ya no la toma por forzada.

**La memoria** toma el valor escrito: la tabla de la hoja y la figura del armado de la trabe (por
ejemplo, 5 bastones si escribiste 5).

**Los botones de macro.** Las macros ven lo forzado como lo vería Excel: un valor, sin fórmula.

- **CALCULAR TODAS LAS TRABES** no toca el armado. Calcula cada trabe con lo que forzaste.
- **DISEÑAR TODAS LAS TRABES** y **DISEÑAR TRABE** ponen otra vez las fórmulas de los bastones para
  diseñar desde cero. Cada trabe diseñada en su propio libro sale en automático. Al terminar, la hoja de
  este libro regresa a como estaba: lo forzado sigue forzado y ↺ automático sigue disponible. Si eliges
  que una trabe se diseñe «aquí», esa hoja se queda con el diseño, en automático.
- **«Colocar»** de la piel (F98) no lo cambia ningún botón.
- Si una macro escribe un valor encima de una de estas celdas, la celda queda forzada y se puede volver a
  automático.

**Con el libro abierto en tu Excel**, CadLink escribe con Excel. Escribir encima funciona igual, y
↺ automático manda la fórmula del libro a Excel. Lo que se escriba directamente en Excel no lo recuerda
CadLink: ahí Excel pierde la fórmula, como siempre.

## El análisis sísmico en la vista de la hoja de espectro

En la pestaña Hojas de cálculo, vista como app, las hojas ESPECTRO (ER) MOC 2015 y ESPECTRO (EPR) MOC 2015 de «1. ANALISIS SISMICO DINAMICO.xlsm» llevan un recuadro arriba (sin el título de la hoja «VALORES QUE MODIFICAN EL ESPECTRO»: desde la ronda 18 no sale). El libro no cambia: ni sus celdas ni sus macros. En Excel y en la memoria todo sigue igual.

Todo lo que muestra el recuadro sale de la hoja. CadLink no calcula el MDOC por su cuenta: lee lo que calcula el libro, con su motor de fórmulas, o lo de Excel si el libro está abierto ahí.

### Lo que se ve

**Sin los pasos del análisis.** Hasta la ronda 17 arriba iban las hojas del libro en el orden en que se trabajan (1 Tipo de estructura · 2 Espectro · 3 Irregularidades · 4 Cortante basal · 5 Torsión · 6 Desplazamientos · 7 Segundo orden). Ya no van: el menú de la izquierda ya lleva las hojas («todos esos títulos quítalos de las vistas»).

**El mapa de México con las zonas sísmicas.** Muestra los 32 estados y las zonas A (baja), B (moderada), C (alta) y D (muy alta) de la figura 1.2 del MDOC CFE 2015, con los colores de la figura.
- La zona de la hoja (C5) va con su color y su contorno. Las demás van tenues.
- Con el ratón encima, un globo dice el estado, la zona en ese punto y qué parte del estado es de cada zona. Por ejemplo: «Oaxaca · zona D (Muy alta) · El estado: C 45 % · D 55 %».
- **Pulsar un punto del mapa**: en ER toma su longitud y su latitud para «Calcular con PRODISIS» (abajo, en «Respuesta en roca»); la zona la escribe «Calcular con PRODISIS». Si CadLink está en «capturar a mano», la zona del punto se escribe en C5, igual que escribir la celda, y la hoja se recalcula. El punto pulsado queda marcado.
- La leyenda de abajo hace lo mismo: un botón por zona, con su rango de a0r de la tabla 1.3. La zona de la hoja va oprimida, y «← a0r» marca la que le toca a la a0r.
- Para moverse: la rueda acerca hacia el cursor, arrastrar mueve el mapa, + y − acercan y alejan, y «País» o el doble clic vuelven a todo el país.

El mapa dice que **las zonas son aproximadas, de referencia: la zona que vale es la que se escribe en la hoja**, la de la tabla 1.3 del MDOC con la a0r de PRODISIS del sitio.

**El sitio en el mapa.** Al escribir la longitud y la latitud del sitio en «Respuesta en roca», el mapa marca el punto y se acerca a él. Abajo del mapa dice «El sitio: Oaxaca, zona D (tabla 1.3 con a0r = 220.59 cm/s² de PRODISIS)». La zona sale de la a0r, no de la figura. **«Calcular con PRODISIS» escribe esa zona en C5** (tabla 1.3), así que ya no hay que pulsar «Usar D». Se puede cambiar a mano después, en la leyenda; si la hoja tiene otra zona (la escogiste a mano o capturaste la a0r), lo avisa con el botón «Usar D». Al abrir una copia ya calculada, el mapa marca el sitio guardado.

**La ficha.**
- **Sitio:**
  - la zona;
  - la **a0r de PRODISIS**. Va a V8 de la hoja, que está fuera del área de impresión. En ER sale abajo, en el recuadro «Respuesta en roca de PRODISIS 4», junto con la c, la Tr, la v y la d: la calcula CadLink con «Calcular con PRODISIS» o la capturas a mano (ver «FRes y FSit como PRODISIS»). En EPR se escribe aquí;
  - el tipo de terreno, con botones I, II y III que escriben C6.
- **La revisión de la tabla 1.3.** Con la a0r, el recuadro dice qué zona le toca: D si a0r ≥ 200, C si es de 100 a 200, B si es de 50 a 100 y A si es menor que 50 (cm/s²).
  - Si coincide con la de la hoja, lo dice en verde.
  - Si no coincide, lo avisa. Por ejemplo, con la plantilla: «Con a0r = 217.43 cm/s² la tabla 1.3 da la zona D; la hoja tiene C». El botón «Usar D» la escribe. Después de «Calcular con PRODISIS» siempre coincide: CadLink escribió la zona.

Los demás datos y parámetros de la hoja (Q, Ro, ρ, α, ζe, a0, c, los coeficientes para el análisis estático…) ya no se repiten en la ficha: van abajo, en la hoja, cada uno en su renglón y en su apartado (ver «Los datos del espectro en sus apartados»). Ta, Tb, Tc, k, r, Fsit y Fres siguen en la tabla de la hoja, en «Parámetros sísmicos del MOC 2015».

**La gráfica del espectro.** Desde la ronda 18 va fuera del recuadro, justo abajo de los coeficientes para el análisis estático (ver «Los datos del espectro en sus apartados»). Dibuja los valores de la tabla de la hoja (renglón 19 en adelante, de 0 a 10 s):
- las curvas: Sa regional elástico, servicio, diseño X (ax) y diseño Y (ay);
- Ta, Tb y Tc, marcados con líneas punteadas;
- los periodos del modelo, Te0X y Te0Y de CORTANTE BASAL X y Y, con su punto sobre la curva de su dirección y su ordenada.

Con el ratón encima, la gráfica lee el renglón de la tabla: T, Sa, servicio, ax, ay, Q'x, Q'y y R, y en qué renglón de la hoja están. Los botones de la leyenda apagan y prenden curvas, y los de 0–2 s, 0–4 s y 0–10 s cambian el rango. Al cambiar la zona, el terreno, la a0r, Ts, el tipo de estructura o cualquier dato de la hoja, la curva se mueve.

Esta gráfica reemplaza en la app a la del libro que dibujaba esas mismas cuatro series. La de ER contra EPR sigue como estaba.

El cortante basal (V0 contra sus mínimos) ya no va en este recuadro: en la hoja del espectro todavía no se necesita. Está en las hojas CORTANTE BASAL X y Y, que no cambian.

### En ESPECTRO (EPR)

La zona y el terreno de EPR salen de ER: sus celdas son referencias a las de ER. Por eso en EPR el mapa y los botones no escriben. La ficha dice «se escoge en «ESPECTRO (ER) MOC 2015»» y ese botón lleva a ER.

La a0r de EPR es la de su periodo de retorno (su V8) y sí se escribe aquí. La revisión de la tabla 1.3 se hace en ER, porque va con la a0r del nivel de referencia.

### De dónde salen los datos del mapa

- **Los estados:** Natural Earth, «Admin 1 – States, Provinces», escala 1:10 m. Son de dominio público ([naturalearthdata.com](https://www.naturalearthdata.com/)).
- **Las zonas:** no hay datos abiertos de la regionalización que se puedan bajar. La capa «Regionalización sísmica (CFE, 2015)» del Atlas Nacional de Riesgos de CENAPRED no respondió. Por eso las zonas se digitalizaron de la figura 1.2 del propio MDOC CFE 2015 (inciso 3.1.3.5, página 25 del PDF):
  1. La figura se ajustó sobre los estados de Natural Earth. Coinciden en 97 %.
  2. Cada píxel tomó la zona de su color.
  3. Las rayas, las letras y la costa tomaron la zona del píxel de color más cercano.
  4. Los contornos se simplificaron.

  Un píxel de la figura mide unos 4 km. Las islas del Pacífico que la figura no pinta (Revillagigedo, Guadalupe) quedan sin zona.
- El mapa va dentro de CadLink (68 KB) y no necesita red. Lo arma `tools/mapa_sismico/construir_mapa.py` con el PDF del MDOC y el archivo de Natural Earth.

Prueba: `tools/prueba-memorias`, sección [24]. Para correr solo esa sección: `dotnet run -- sismo`. Para escribir las páginas de ejemplo de ER y EPR en los dos temas: `dotnet run -- sismo-demo`.

## Mientras corre una macro

Los botones de las hojas (los del libro y los de CadLink: «LEER TODO DE ETABS», el 3 «DINÁMICO GRUPO B», «LEER DE ETABS TODAS LAS
TRABES», «CALCULAR TODAS…», los del análisis sísmico, «SINCRONIZAR CON ETABS») corren en CadLink, aparte de la ventana. La
ventana no se traba mientras tanto.

### Qué ves

- **La barra de estado**, abajo de la hoja, dice qué hace la macro y cuánto lleva, y se pone al día dos veces por segundo. Por
  ejemplo: «▶ LEER TODO DE ETABS: 2 de 4, ELEM. MECA. · ExportarElemMecanicosB · 12 s · 3 520 llamadas a ETABS o SAP2000 · 4 210
  celdas escritas». Lo primero es lo que la macro escribe en su barra (si escribe algo); luego el procedimiento que corre, los
  segundos, cuántas cosas le ha pedido a ETABS o SAP2000 y cuántas celdas ha escrito.
- **Una franja anaranjada arriba de la hoja**: la macro está corriendo y mientras tanto no se puede escribir en el libro (lo que
  escribieras no entraría al cálculo: el libro lo tiene la macro). Puedes desplazarte por la hoja, cambiar de pestaña y pulsar
  «Detener macro».
- **«Detener macro»**, a la derecha de la barra: la para entre instrucción e instrucción, o deja de esperar a ETABS si ETABS no
  contesta. Lo que alcanzó a hacer se queda, como en Excel.
- **Al terminar**: la barra dice «… terminó en 12.5 s; guardando lo que dejó en el libro…», el libro se guarda **una vez** y la
  hoja se actualiza **una vez**. Luego sale el cuadro de la macro, si tiene.

Si escribiste un dato justo antes de pulsar el botón, primero se guarda ese dato (sin trabar la ventana) y luego corre la
macro.

**Los cuadros que CadLink contesta solo.** Algunas preguntas de las macros tienen sentido en Excel y no en CadLink. CadLink las
contesta solo y la macro sigue; en Excel siguen saliendo, porque la macro no cambia. Hoy es una: el cuadro «Confirmar · Hoja
"IRREGULARIDADES". SE REEMPLAZA el rango B:I de la tabla…» de «OBTENCIÓN DE IRREGULARIDADES» (libro de sismo), que CadLink
contesta con «Sí». La macro deja de todos modos su respaldo en la hoja oculta IRREG_RESPALDO, y en CadLink el libro se guarda
al terminar el botón. La lista está en `CadLink.Memorias/Macros/RespuestasDeCadLink.cs`; cada renglón dice el libro, la macro,
el principio del texto del cuadro y la respuesta. Lo que CadLink contestó queda en la bitácora de la macro.

### Si algo se siente lento

1. **Mira si los números de la barra se mueven.** Si los segundos y las llamadas a ETABS suben, CadLink está trabajando: casi
   siempre es ETABS contestando. Cada cosa que una macro le pide a ETABS cruza a otro programa y tarda de 0.1 a 1 ms; con 350
   muros en 10 niveles, «LEER TODO DE ETABS» le pide unas 100 000 cosas (en Excel es igual). Deja que termine, o pulsa «Detener
   macro».
2. **Si los segundos suben y las llamadas no**, la barra dice «ETABS no contesta desde hace … s»: ETABS tiene un cuadro abierto
   (puede estar detrás de CadLink), está analizando o se trabó (ver «Si ETABS o SAP2000 no contesta»).
3. **Si la macro ya terminó y dice «guardando…»**, es el libro grande guardándose: en Rev. Muros con muchos muros, unos segundos.
   Puedes seguir viendo otras pestañas.
4. **Si la ventana misma no responde** (no se mueve, no se desplaza), eso no debería pasar: anota qué botón, con qué libro, y qué
   decía la barra, y mándalo a quien mantiene CadLink.

Para medirlo en la PC de quien mantiene CadLink: `tools/prueba-macros-etabs`, `dotnet run -c Release -- fluidez` (Rev. Muros con
350 muros en 10 niveles y 1 500 trabes contra el ETABS de prueba: cuánto tarda cada macro, el guardado, y qué se le pide a la
ventana).

## Los datos del espectro en sus apartados

En la vista como app de ESPECTRO (ER) MOC 2015 y ESPECTRO (EPR) MOC 2015, abajo del recuadro sísmico, cada dato de la hoja sale en su propio renglón: con el rótulo de la hoja completo y lo que es («Factor de comportamiento sísmico en X, QX»), su unidad y una nota de dónde sale. Van en cinco apartados. Primero, justo abajo del recuadro, los **coeficientes para el análisis estático** (el de X y el de Y: el mayor ax y el mayor ay de la tabla), y **justo abajo de ellos la gráfica del espectro** del recuadro («ponlos justo arriba de la gráfica del espectro», ronda 18). Después, en el orden en que se usan:

1. **Sitio y suelo.** La zona sísmica; la a0r de PRODISIS (V8) y su periodo de retorno Tr (Q11), que se escriben aquí; la a0r que usa la hoja (C7, en ER limitada a 32–490 cm/s² por la tabla 1.11); los datos del suelo (Sí/No, Vs, Hs, el periodo del depósito 4·Hs/Vs y el tipo de terreno que le toca); el tipo de terreno (C6) y el periodo dominante del terreno Ts (C10). La captura de PRODISIS va a un lado de estos renglones.
2. **Tipo de estructura y comportamiento.** El tipo de estructura, FIE, el amortiguamiento ζe, QX, QY, Ro y el factor correctivo por irregularidad α.
3. **Factor por redundancia ρ (3.3.1.4).** Las crujías en X y en Y (U9:V10 de la hoja, fuera del área de impresión), el ρ máximo que deja IRREGULARIDADES (AK12), ρx y ρy. Al escribir las crujías, ρ se recalcula: 1 crujía da 0.8, 2 dan 1.0 y 3 o más 1.25, sin pasar del máximo.
4. **Parámetros del espectro.** a0, c y ACD (si se aplica el factor Acd).

Lo que queda de la hoja sin ser nada no sale: un renglón de cajas vacías (el «Tipo de suelo» con dos cajas vacías que quedaba abajo de la gráfica cuando su lista no tenía valor; ahora sale en su renglón de «Sitio y suelo», con su lista) y, en «Parámetros sísmicos del MOC 2015», la caja vacía de B17 debajo de Ta (una celda que solo nombra la fórmula de A20). En «Parámetros sísmicos del MOC 2015», Fsit y Fres (R16 y S16) son resultados con dos decimales, como en la hoja.

En EPR casi todo sale de ER: esos renglones lo dicen («Sale de «ESPECTRO (ER) MOC 2015» (se cambia ahí)»). EPR no tiene crujías: su ρ es el de ER.

Q, Ro y ζe salen de TIPOS DE ESTRUCTURA (con «Aplicar» = SI); en la app se ven como resultado, igual que antes.

La hoja no cambia: en Excel y en la memoria todo sigue igual. Los datos se buscan por su rótulo en la hoja, así que una columna movida no los pierde; la lista de qué va en cada apartado está en `Calculo/FormularioDeEspectro.cs`.

## Las imágenes de tablas y textos de la norma no salen en la vista

Las imágenes pegadas en las hojas del libro de sismo que son textos o tablas de la norma no salen en la vista como app: se quedan en el libro (Excel) y en la memoria. Son:

- ESPECTRO (ER) y (EPR): los textos del MDOC sobre los espectros ER y EPR, el factor por redundancia y la sobrerresistencia Ro, la tabla 1.11, la tabla SISTEMA ESTRUCTURAL y la imagen chica del mapa de México (el mapa interactivo del recuadro sigue). La captura de PRODISIS sí sale, sola, en «Sitio y suelo».
- MOMENTOS TORSIONANTES DINAMICO: la diapositiva con el texto de la norma (la ecuación de Mo sí sale).
- CONDICIONES DE IRREGULARIDAD: las diez tablas de la NTC 2023 (incisos 5.2 y 5.3). La página pasa de unos 2 MB a menos de 200 KB.
- CÁLCULO DE TORSIÓN: la diapositiva con el texto y la tabla (las capturas de ETABS sí salen).

La lista, por libro, hoja y nombre de la forma, está en `Calculo/ImagenesDeLaApp.cs`. Para que una vuelva a salir, o para quitar otra, basta un renglón de esa lista.

## IRREGULARIDADES: cada condición a lo alto de sus pisos

En la vista como app de IRREGULARIDADES, cada condición que se captura por nivel (la 4, 6, 7, 8, 10 y 11) es una tabla como la de la hoja:

- a la izquierda, el texto de la condición, a lo alto de su encabezado y de todos sus pisos;
- en medio, el encabezado de la hoja («Nivel · Entrante o saliente (m) · …») y un renglón por piso, con su nombre («Nivel 5»), sus datos y su verificación;
- a la derecha, a lo alto también, la revisión de la condición (CUMPLE o NO CUMPLE).

Salen los pisos que tiene la hoja, sean 1 o 20: el texto abarca hasta el último porque en la hoja su celda combinada llega hasta ahí. Las condiciones 2 y 3 (H y B menor, L y A) también llevan el texto a la izquierda de sus dos renglones, con la unidad junto al nombre («H (m)»).

El texto de una celda combinada sale una vez: si una macro escribió «CAPITULO 3.3.2 MDOC CFE 2015» en todo el rango B2:G2, en la app sale una vez, como en Excel. Lo mismo vale para las listas «Si/No» de las condiciones 1, 5 y 9 (una sola) y en cualquier hoja de cualquier libro.

En Excel no se mueve nada.

## Las fracciones como en Excel

Los números con formato de fracción salen como en Excel: «1/2», «5/16», «1 3/8». Antes salían con decimales y los signos del formato pegados («.5 ??»). Se ve en el r del espectro (ESPECTRO (ER) y (EPR)) y en los gruesos en pulgadas de Conexiones de Acero.

## Los niveles del modelo en las tablas del libro de sismo

Las macros de «1. ANALISIS SISMICO DINAMICO» leen todos los pisos del modelo de ETABS y los escriben todos. Hasta la ronda 10,
las tablas del libro tenían ocultos los renglones de los niveles 6 en adelante, porque el libro venía del ejemplo de un edificio
de 5 niveles. Con 7 pisos, la macro escribía los 7 y la hoja solo enseñaba 5 (6 en CÁLCULO DE TORSIÓN). En Excel pasaba lo mismo.

Ahora, al pulsar el botón, cada tabla muestra los renglones de los niveles del modelo y oculta los demás:

| Hoja | Botón | Renglones por tabla | Con más niveles |
|---|---|---|---|
| IRREGULARIDADES | OBTENCIÓN DE IRREGULARIDADES, ACTUALIZAR VALORES DE IRREGULARIDADES | la macro rehace la tabla con los niveles del modelo (hasta 200) | — |
| MOMENTOS TORSIONANTES DINAMICO (seis bloques) | FUERZA CORTANTE ETABS | 10, del nivel 10 al 1 | salen los 10 de abajo y el cuadro final lo dice; en STORY SHEARS están todos |
| CÁLCULO DE TORSIÓN (sismo en X y en Y) | FUERZA CORTANTE | 10 | lo mismo; «N =» (B3) queda con el número de niveles del modelo |
| DESPLAZAMIENTOS HORIZONTALES (servicio y colapso, X y Y) | DISTORSIONES SERVICIO Y COLAPSO ETABS | 12 entrepisos | se escriben los 12 de abajo y el cuadro final lo dice (antes se escribía encima del encabezado de la tabla siguiente) |

En CÁLCULO DE TORSIÓN, los niveles 7 a 10 no tomaban la fuerza cortante. Ahora la toman de STORY SHEARS, como los niveles 1 a 6.
También usan el ancho de planta de su bloque: By para el sismo en X y Bx para el sismo en Y.

**«N =» de CÁLCULO DE TORSIÓN** es el número de niveles de la excentricidad accidental, 0.05 + 0.05 (i − 1)/(n − 1). Lo pone el
botón FUERZA CORTANTE. Si lo escribes a mano, se respeta hasta la siguiente vez que pulses el botón.

**Lo que no cambió:**
- SEGUNDO ORDEN y CONDICIONES DE IRREGULARIDAD son tablas que se llenan a mano, con 10 niveles.
- La hoja oculta MOMENTOS TORSIONANTES ESTATICO tiene 6 niveles fijos.
- En Rev. Muros.Mampo, DATOS E14 admite de 1 a 10 niveles, porque hay hojas para PB y los niveles 1 a 9.
- ZAPATA CORRIDA y LOSA DE CIMENTACIÓN admiten 8 niveles, y su macro lo avisa.

Lo cambió `tools/sismo_pisos.py`, en las macros DERIVAS y Módulo41 y en las celdas de los niveles 7 a 10 de CÁLCULO DE TORSIÓN.

## «OBTENCIÓN DE IRREGULARIDADES»

En la hoja IRREGULARIDADES, el primer botón ahora se llama **OBTENCIÓN DE IRREGULARIDADES**, en Excel y en CadLink. Es la misma
macro, `Crear_Y_Llenar_Desde_ETABS`. El segundo, ACTUALIZAR VALORES DE IRREGULARIDADES, no cambió. En CadLink ya no sale el
cuadro «Confirmar» antes de rehacer la tabla (ver «Los cuadros que CadLink contesta solo», en «Mientras corre una macro»). En
Excel sigue saliendo. Lo cambió `tools/sismo_boton_irregularidades.py`: el texto y el alto del botón en los dos dibujos de la
hoja.

## Lo que cambió en cada libro (ronda 10)

| Libro | Qué | Script |
|---|---|---|
| 1. ANALISIS SISMICO DINAMICO | Texto y alto del primer botón de IRREGULARIDADES (`xl/drawings/vmlDrawing2.vml` y `drawing3.xml`) | `tools/sismo_boton_irregularidades.py` |
| 1. ANALISIS SISMICO DINAMICO | Macros DERIVAS (NIVELES_TABLA, se ven los niveles del modelo, la tabla se limpia entera, aviso con más de 12) y Módulo41 (MostrarNivelesDelModelo, «N =» de CÁLCULO DE TORSIÓN, aviso con más de 10) | `tools/sismo_pisos.py` |
| 1. ANALISIS SISMICO DINAMICO | CÁLCULO DE TORSIÓN, niveles 7 a 10: B, F, K, L, C, O (40 celdas) y el resultado guardado de 12 más (`sheet24.xml`) | `tools/sismo_pisos.py` |
| Rev. Muros.Mampo | M1, M2 a M5, M6, M8 y M12: ordenamiento por mezcla con el mismo orden (`OrdenarIndices` y sus parecidos al final de cada módulo) | `tools/muros_ordenamiento.py` |

Cada script revisa, antes de escribir, que el libro sea la versión que espera. Al terminar comprueba que los demás módulos y las
demás partes del libro queden byte por byte, y con `--deshacer` hace lo contrario. Las otras macros de los libros no cambiaron.

## La gráfica del espectro y el mapa sísmico en 2.3.2

En 2.3.2 ESPECTRO DE DISEÑO SÍSMICO, después de la tabla del espectro escogido en CORTANTE BASAL X!M8 (ER o EPR, hasta 3 s), van dos dibujos sin número:

1. **La gráfica del espectro**, después de la tabla (con toda su serie, hasta donde la trae el libro): «Gráfico 2» de ESPECTRO (ER) o «Gráfico 1» de ESPECTRO (EPR).
2. **El mapa de las zonas sísmicas**, después de la gráfica.

Los dos los dibuja CadLink. Salen igual con Excel y sin Excel: en la vista previa como SVG y en el Word como EMF, que se ve nítido al imprimir y en el PDF. Van sin número y fuera del índice de figuras, como en la memoria modelo, donde la gráfica es parte de la hoja.

**La gráfica.** CadLink la dibuja como está en el libro:

- las cuatro series (espectro regional, de servicio, de diseño X y de diseño Y), con sus colores y gruesos;
- el título, la leyenda arriba y los títulos de los ejes;
- el eje X hasta 6 s, como en el libro, y el eje Y con dos decimales;
- la rejilla punteada.

Los valores son los de la tabla de la hoja. Si el libro está abierto en Excel, son los que Excel tiene en pantalla: CadLink le pide las columnas de la gráfica hasta 10 s, no solo el área de impresión. Ya no se le pide a Excel la imagen de la gráfica. Lo único distinto del libro es el título del eje Y, que va derecho arriba del eje y no girado. La gráfica mide 504 × 232 pt; con la tabla hasta 3 s, la gráfica y el mapa caben juntos en una página.

**El mapa.** Es el de la vista de la hoja de espectro, con los colores del tema claro:

- la zona de la hoja va con su color y su contorno, y las demás tenues;
- la leyenda trae la tabla 1.3, con la zona de la hoja marcada «(la de la hoja)»;
- la nota dice «Zonas aproximadas, de referencia; la zona que vale es la de la hoja: zona D (celda C5).». En EPR dice «(se escoge en «ESPECTRO (ER) MOC 2015»)»;
- abajo va de dónde salen los estados y las zonas.

**El sitio en el mapa (ronda 23).** «Cuando agregues el mapa de México pon un marcador de dónde queda la ubicación.» Si tu copia del libro trae el sitio que guardó CadLink (la longitud y la latitud de «Calcular con PRODISIS» o del municipio, en los datos de CadLink de ESPECTRO (ER); en EPR, los de ER), el mapa lo marca:

- un punto negro dentro de un anillo negro, sobre un halo blanco, para que se vea sobre cualquier zona;
- junto al punto, en un recuadro blanco, el municipio de PRODISIS si el sitio son sus coordenadas («Oaxaca De Juárez, Oaxaca») o sus coordenadas («Sitio: lon −96.7242, lat 17.0646»);
- en la leyenda, abajo de la tabla 1.3, el mismo marcador con «Sitio del proyecto» y sus coordenadas.

Sin sitio guardado, el mapa sale sin marcador. Un sitio fuera del mapa tampoco se marca, y un aviso de la vista previa lo dice.

La zona es la de C5 de ER, también en EPR. El mapa se quita con la casilla «Con sus dibujos de CadLink» de la sección; la gráfica no, porque es de la hoja.

**La nota de PRODISIS.** Al final de 2.3.2 va un párrafo con de dónde salen la a0r y la c. Si las calculó CadLink con «Calcular con PRODISIS»: «a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon −96.7242, lat 17.0646: a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.2 años, v máx = 23.0 cm/s, d máx = 44.0 cm.». Si las capturaste: «a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario: a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.8 años.», con la v y la d si se capturaron. Con la c, agrega que FRes y FSit son los de PRODISIS (en terreno I, «FRes = c/a0r = 614.91/220.59 = 2.788; FSit = 1»). Sin la c dice «a0r obtenida con PRODISIS (INEEL/CFE), capturada por el usuario». La nota sale aunque se apague la casilla de los dibujos.

## Los modos 1, 2 y 3 en 3D en 2.3.3

En 2.3.3 MODOS DE VIBRAR DE LA ESTRUCTURA, debajo de la última parte de la tabla de modos, van tres figuras numeradas: el modelo 3D deformado según el modo 1, el 2 y el 3. Cada una lleva su pie con el periodo y la dirección del movimiento, por ejemplo:

- «Fig. 2.3 Modo 1: T = 0.310 s, dirección predominante: traslación en Y (UY = 74.7 %)»
- «Fig. 2.4 Modo 2: T = 0.309 s, dirección predominante: traslación en X (UX = 77.2 %)»
- «Fig. 2.5 Modo 3: T = 0.260 s, dirección predominante: torsión alrededor de Z (RZ = 75.8 %)»

Van en el índice de figuras y siguen la numeración de las demás figuras del capítulo.

**De dónde salen.** Del modelo que «Extraer Modos» guarda en la hoja oculta _DATOS (nudos, barras, muros, losas y los desplazamientos de cada modo), el mismo que anima la hoja MODOS en CadLink. El periodo y las razones de masa salen de la tabla de la hoja (TBL_MODOS). La dirección es la de la mayor razón de masa: UX es «traslación en X», UY es «traslación en Y» y RZ es «torsión alrededor de Z». Si la tabla no trae las masas, la dirección sale de la forma del modo (la traslación media en X, la de Y o el giro medio alrededor del centro de la planta, la mayor) y el pie dice «(según la forma del modo)».

**Cómo se ve cada figura:**

- la vista 3D de ETABS (planta 225°, elevación 35°), la misma de la animación;
- la estructura sin deformar en gris claro y delgado;
- la deformada con el nudo que más se mueve dibujado a 10 % de la altura del modelo. En un edificio bajo y ancho se usa 6 % del lado mayor de la planta, si es más. La figura lo dice. La escala es la misma en las tres figuras;
- el color según el desplazamiento: azul donde no se mueve, después verde y amarillo, y rojo donde más se mueve, con su escala a la derecha («|u| / |u|máx»);
- losas y muros translúcidos, del más lejano al más cercano; las barras gruesas encima;
- la tríada X, Y, Z abajo a la izquierda, en rojo, verde y azul, como en ETABS;
- arriba, «Modo 1 · T = 0.310 s · Traslación en Y (UY = 74.7 %)».

Las dibuja CadLink, sin Excel y sin ETABS. En la vista previa van como SVG y en el Word como EMF, igual que el refuerzo de los muros: miden el ancho útil de la hoja (504 × 330 pt) y se ven nítidas con cualquier zoom, al imprimir y en el PDF. El EMF no tiene transparencias: el color de cada losa es el que da la pantalla con lo que tiene debajo. El papel de la vista previa es blanco con el tema claro y con el oscuro, así que la figura se ve igual en los dos.

**Cuándo no salen.** Sin modelo guardado en _DATOS (antes de «Extraer Modos») no sale ninguna figura, y un aviso dice que hay que pulsar «Extraer Modos». Un modo sin desplazamientos en _DATOS no se dibuja, y también lo dice un aviso. Con la casilla «Con sus dibujos de CadLink» de la sección apagada, solo sale la tabla.

**Para verlas.** `dotnet run -- modos3d-demo CARPETA` en `tools/prueba-memorias` escribe los SVG y los EMF de cada modo, la vista previa y el Word, con el libro de la plantilla y con un edificio de prueba. `dotnet run -- modos3d` corre sus pruebas (sección [31]).

## «Usar estos datos en la memoria»

Una sección cuyo libro todavía tiene los datos de ejemplo de su plantilla no sale en la memoria (ver «Solo lo del modelo: los libros de ejemplo no salen»). Si esos datos son a propósito los de la obra, marca **«Usar estos datos en la memoria»** en la sección: la sección sale como cualquier otra, sin aviso.

- La casilla está debajo del nombre del libro, en la ventanita «Hojas y datos del libro…» de la sección (ver «El editor de la sección: tres pasos», abajo), y solo aparece cuando el libro tiene los datos de ejemplo. Con ella marcada, ese renglón dice «van en la memoria porque marcaste…». Mientras no está marcada, el botón dice «Hojas y datos del libro… · datos de ejemplo: no sale».
- Es de cada sección. En dos trabes del mismo libro, cada una lleva la suya.
- Se guarda en el archivo de la memoria (`UsarDatosDeEjemplo`). Una memoria hecha antes la abre apagada.
- Si cambias de libro en la sección, se apaga.

### El editor de la sección: tres pasos (ronda 21)

«Elimina el punto 3. de la tabla izquierda de la memoria de cálculo, y el punto 4 conviértelo en el punto 3.» El panel de la sección elegida (pestaña Memoria) quedó con **1. Nombre y lugar**, **2. Texto (opcional)** y **3. Figuras**. Lo que estaba en el paso «3. Hoja de cálculo» no se perdió: está en el botón **«Hojas y datos del libro…»**, debajo del título de la sección (solo en las secciones con libro), que abre una ventanita con lo mismo de antes:

- el nombre del libro y si tiene los datos de ejemplo de su plantilla, con «Usar estos datos en la memoria»;
- «Editar en CadLink», «Abrir en Excel» y «Cambiar libro...» (los botones cierran la ventanita);
- «Hojas que salen en la memoria», con su rango;
- «Con sus dibujos de CadLink como figuras» y «Cómo se pega» (como imagen de Excel, cada hoja en página nueva).

Se cierra al pulsar fuera de ella. Editar el libro también se puede desde la pestaña Hojas de cálculo (su panel de la izquierda pinta de verde las hojas que están en la memoria, pero no las pone ni las quita); escoger las hojas, sus rangos, los datos de ejemplo y cambiar el libro solo están en esa ventanita.

## FRes y FSit como PRODISIS

PRODISIS 4 (INEEL/CFE) da, con la longitud y la latitud de la obra, la **respuesta en roca**: a0r, c, el periodo de retorno, la velocidad máxima y el desplazamiento máximo. CadLink la calcula con «Calcular con PRODISIS» (ver «PRODISIS incluido en CadLink»), o tú la capturas de tu PRODISIS. Con eso CadLink calcula FRes y FSit como los calcula PRODISIS, con las fórmulas del MDOC CFE 2015, y **siempre** los usa en ESPECTRO (ER) (ronda 18: «el fsit y fres en cadlink siempre lo obtenga como prodisis, en excel déjalo como está»). El libro de sismo de la empresa no cambia.

### Qué capturas (o qué escribe «Calcular con PRODISIS»)

En la vista de **ESPECTRO (ER) MOC 2015**, debajo del mapa y de la ficha, está el recuadro **«Respuesta en roca de PRODISIS 4 (INEEL/CFE)»**. Arriba van la longitud y la latitud del sitio y el botón «Calcular con PRODISIS». Abajo, lo que da PRODISIS en «Respuesta en roca», que el botón llena y que también puedes escribir a mano:

| Dato | Dónde queda |
|---|---|
| a0r (cm/s²) | En V8 de la hoja, como siempre |
| c (cm/s²) | La hoja no tiene celda para la c: CadLink la guarda en tu copia del libro |
| Tr (años) | En Q11 de la hoja (la hoja solo la anota) |
| v máx (cm/s), d máx (cm) | Opcionales. CadLink los guarda en tu copia y los pone en la memoria |

Lo que no tiene celda (c, v, d, la longitud y la latitud) se guarda **en tu copia de trabajo del libro**, en una parte propia de CadLink que Excel conserva y no muestra. Nunca se escribe en la plantilla de la empresa. Si abres la copia en Excel, la guardas y la vuelves a abrir en CadLink, los datos siguen ahí. Para escribirlos, el libro no debe estar abierto en Excel.

La longitud y la latitud se escriben a mano o se toman pulsando un punto del mapa. La c, la a0r y la Tr van con dos decimales. En ER, «Calcular con PRODISIS» escribe además la **zona sísmica (C5)** que le toca a la a0r por la tabla 1.3 (con el municipio, con el punto del mapa o con las coordenadas escritas); se puede cambiar a mano después, en la leyenda del mapa.

También se pueden escoger **por municipio**, como en PRODISIS: en «O por municipio» escoges el estado, la lista de municipios se filtra a los de ese estado y, al escoger uno, sus coordenadas se escriben arriba y se marcan en el mapa. Después se pulsa «Calcular con PRODISIS». La lista es la de PRODISIS 4 tal cual (32 estados y 2 463 municipios, en `client/src/CadLink.Memorias/Sismo/prodisis-municipios.json`); PRODISIS repite algunos nombres con otro punto, y esos salen con sus coordenadas para distinguirlos.

### En ESPECTRO (EPR): el periodo de retorno

Junto al mapa de ER está el cuadro **«RESPUESTA EN ROCA»**, como el de PRODISIS: la longitud y la latitud, los parámetros de referencia (a0r, v máx, d máx, c, Tr y zona) y el **espectro para periodo de retorno**. Escribes el Tr y pulsas «Calcular»: CadLink calcula con PRODISIS 4 para el sitio de ER y lo escribe en la hoja EPR (el Tr en Q11, la a0r en V8, y la c, la v y la d), sin tener que ir a esa hoja.


La vista de **ESPECTRO (EPR) MOC 2015** tiene el mismo recuadro, sin FRes ni FSit (en EPR salen de ER). La longitud y la latitud son las de ER mientras EPR no tenga las suyas. «Calcular con PRODISIS» usa la **Tr que escribes en Q11** y escribe en V8 la a0r de PRODISIS para ese periodo de retorno, más la c, la v y la d. La Tr no la cambia. Si cambias a mano la Tr, la a0r o el sitio, la nota vuelve a «capturada por el usuario». Ejemplo: Oaxaca (−96.7242, 17.0646) con Tr = 100 años da a0r = 128.58 y c = 353.17 cm/s².

La a0 de EPR (C8) es `=C7*R16`, la a0r por FSit. Así la corrigió el usuario en el libro de sismo (antes era `=IF(AK8="A",R16*V8,C7*R16)`, que da lo mismo porque C7 = V8).

### Qué calcula CadLink

Con la a0r, la c, el tipo de terreno (C6) y el FIE (C11):

1. a0r y c se limitan a 32–490 y 80–1 225 cm/s² (tabla 1.11).
2. La zona sale de esa a0r (tabla 1.3): A menor que 50, B de 50 a 100, C de 100 a 200 y D desde 200 cm/s².
3. **Terreno I (roca): FSit = 1 y FRes = c / a0r**, como PRODISIS. La hoja, en cambio, toma un FRes fijo de su tabla (por ejemplo 2.81 en zona C).
   Terrenos II y III: las fórmulas de las tablas 1.9 (FSit) y 1.10 (FRes) para la zona.
4. a0 = FSit · a0r y c = FRes · a0, con los límites del terreno (tabla 1.11), y por FIE.

El recuadro pone en una tabla lo que da CadLink junto a lo que tiene la hoja, con la diferencia (la hoja menos CadLink):

| | CadLink, como PRODISIS | La hoja | La hoja − CadLink |
|---|---|---|---|
| Zona sísmica | D | D (C5) | igual |
| FSit | 1.0000 | 1.0000 (R16) | igual |
| FRes | 2.7876 | 2.7876 (S16) | igual |
| a0 de diseño | 220.59 | 220.59 (C8) | igual |
| c de diseño | 614.91 | 614.91 (C9) | igual |

(Con la tabla de la hoja, sin la c, FRes sería 2.81 en zona C y c 619.86.)

El botón **?** de cada renglón dice de dónde sale, con sus números. Por ejemplo: «Terreno tipo I (roca): FRes = c / a0r = 614.91 / 220.59 = 2.788, como PRODISIS».

Abajo va la nota: **«a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon −96.7242, lat 17.0646.»** si los calculó CadLink, o **«a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario.»** si los escribiste tú.

### FRes y FSit, siempre como PRODISIS

Hasta la ronda 17 había un control «FRes y FSit del espectro: como PRODISIS / como la tabla de la hoja» (por omisión, la tabla). Ya no está: **con la a0r, la c y el tipo de terreno, CadLink pone siempre en tu copia el FSit y el FRes de PRODISIS en R16 y S16**, encima de sus fórmulas. Con eso el espectro, los cortantes basales, los coeficientes para el análisis estático, la memoria y los espectros que mandas a ETABS o SAP2000 salen con ellos. La plantilla y sus fórmulas no cambian (la fórmula de la hoja se guarda en la parte de CadLink de la copia); si abres la copia en Excel, ves los mismos valores.

- Si cambias la a0r, la c o el tipo de terreno, CadLink vuelve a poner FSit y FRes.
- Sin la c (o sin a0r, o con un terreno que no es I, II ni III) no hay FRes de PRODISIS: la hoja usa su tabla y el recuadro dice qué falta.
- En la vista, R16 y S16 son **resultados** con el formato de la hoja (1.00 y 2.79), no cajas para escribir: ya no llevan «como PRODISIS · automático daría 2.81» ni «↺ automático». Su «¿de dónde sale?» dice que los pone CadLink como PRODISIS; el detalle está en el «?» de la tabla del recuadro.
- Si algo escribe en R16 o S16 (una macro), CadLink vuelve a poner los de PRODISIS.
- Una copia de antes que iba «como la tabla de la hoja» queda como PRODISIS al abrirla en CadLink (y se guarda así); el dato del control viejo se quita.

En ESPECTRO (EPR) no se ponen: su terreno y su zona salen de ER, y su a0r (la del periodo de retorno) se escribe en su V8. Ojo: R16 y S16 de EPR no son los de ER; son su propia tabla, con la zona y el terreno de ER y su a0r (en terreno I, los números fijos de la tabla de ER).

### El tipo de terreno (ronda 19)

«Corrige bien que me deje elegir el tipo de suelo porque viene por default tipo 1 y le pongo 2 y no se mueve.» El terreno de ESPECTRO (ER) (C6) se escoge con los botones I, II y III de la ficha «Sitio» o con la lista de «Sitio y suelo»; los dos mandan lo mismo (C6 = «II») y con eso cambian R16 y S16 (los de PRODISIS para ese terreno), a0 (C8), c (C9), la tabla del espectro, la gráfica, los cortantes y EPR (que toma el terreno de ER). Lo que se corrigió:

- **«2» no es «II» para la hoja.** La hoja compara el texto tal cual (C6 = "II" y la tabla de Ta, Tb, FSit y FRes por zona y terreno). Escribir «2» (en la vista como hoja la celda es una caja de texto) lo guardaba como número y dejaba la hoja en #N/A; «Tipo II» dejaba el espectro en #N/A. Ahora «2», «Tipo II», « ii » o «terreno tipo I» se escriben como los pide la hoja («II», «I»…, el texto de su lista), y lo que no es I, II ni III (por ejemplo «IV») no se escribe y se dice por qué, como la validación de datos de Excel.
- **Con el libro abierto en Excel** (o en la vista de Excel de CadLink), lo escribe Excel: R16 y S16 de la copia son números que puso CadLink, así que Excel se quedaba con los del terreno de antes. Ahora, al cambiar el terreno o la a0r desde la vista de CadLink, también se escriben en Excel los de PRODISIS. Si cambias C6 directamente en Excel, FSit y FRes se corrigen al volver a abrir la copia en CadLink.
- **El botón queda pulsado al momento.** Antes esperaba la respuesta de CadLink y, si CadLink seguía calculando lo anterior, el clic se perdía sin decir nada; ahora lo dice («CadLink todavía está calculando lo anterior: vuelve a pulsar»).

### Lo que sale dos veces se queda igual (ronda 21)

«Corrige que para que cualquiera de los dos que presione el otro se actualice en automático.» En ESPECTRO (ER) el terreno está en los botones I, II, III de la ficha «Sitio» y en la lista «Tipo de suelo» de «Sitio y suelo»; la zona, en la leyenda del mapa, en la ficha y en la lista «Zona sísmica»; la a0r y la Tr, en el recuadro y en sus cajas de «Sitio y suelo». Ahora lo que se pulsa, se escoge o se escribe en un lugar se pone en el otro **al momento**, sin esperar a CadLink, y lo que contesta CadLink se pone en los dos.

Lo que fallaba: una lista se queda con el foco después de escogerla (así es Chromium, el de la vista), y la página no le ponía lo que mandaba CadLink a la caja que tenía el foco, para no pisar lo que se está escribiendo. Así, después de escoger B en «Zona sísmica» y pulsar C en el mapa (que no toma el foco), la leyenda y la ficha decían C y la lista se quedaba en B. Además, cada lugar esperaba la respuesta de CadLink para cambiar. Ahora a una lista siempre se le pone lo que manda CadLink (no se escribe a medias), y a una caja con el foco también, si no tiene algo escrito sin mandar. Pruebas: sección [31.4] de `tools/prueba-memorias` (con node, `js/sismo21.js`).

### FSit y FRes de ESPECTRO (EPR) (ronda 19)

«FSit y FRes deben ser diferentes en EPR, así como viene en mi Excel está bien.» No cambió nada: en EPR R16 y S16 siguen con las fórmulas de su tabla (con la zona y el terreno de ER y la a0r de EPR); CadLink no los pone. Con Oaxaca, terreno II: ER 2.0645 y 3.3645 (PRODISIS con a0r = 220.59), EPR 2.1168 y 3.4168 (su tabla con a0r = 190.25).

## El espectro para ETABS y para la revisión del cortante basal: ER o EPR

Hasta arriba de ESPECTRO (ER) MOC 2015 (y también en EPR) va «Espectro para ETABS y para la revisión del cortante basal: [ER] [EPR]», con el que se usa ahora pulsado. Pulsar el otro escribe en tu copia la celda con la que el libro decide eso: **'CORTANTE BASAL X'!M8** («¿ESPECTRO?»). La siguen solas:

- CORTANTE BASAL X (ax) y CORTANTE BASAL Y (ay, con la M8 de la X): la revisión del cortante basal;
- la hoja DATOS (Sa de servicio, ax y ay): los nombres SISMOX, SISMOY y ESPECTROSERVICIO, que son los que mandan a ETABS y SAP2000 tanto el botón de CadLink como la macro «Mandar_Espectros_ETABS_SAP» del libro. Las funciones se llaman igual con los dos espectros (MDOC2015 SX, MDOC2015 SY, MDOC2015 SERVICIO); el cuadro de CadLink al mandarlos dice cuál se mandó;
- la memoria (2.3.2 lleva el ER o el EPR según esa celda).

La plantilla y las macros no cambian. La hoja DATOS tiene otra lista ER/EPR (K4), vacía y sin fórmulas que la lean: no se toca. Si el libro está abierto en Excel, el botón escribe M8 en Excel.

### En la memoria

Al final de 2.3.2 va la nota (ver «La gráfica del espectro y el mapa sísmico en 2.3.2»): «a0r, c y Tr calculados con PRODISIS 4 (INEEL/CFE) para lon …, lat …: a0r = …» o «a0r y c obtenidos con PRODISIS (INEEL/CFE), capturados por el usuario: a0r = 220.59 cm/s², c = 614.91 cm/s², Tr = 345.8 años.». Con la c (FRes y FSit van siempre como PRODISIS), agrega «FRes y FSit del espectro son los de PRODISIS (terreno tipo I: FRes = c/a0r = 614.91/220.59 = 2.788; FSit = 1).».

## La vista previa no se queda actualizando

Cuando cambias algo que ya está en la memoria (por ejemplo, el espectro), la vista previa se rehace una vez. Si faltan imágenes de Excel, lo vuelve a intentar cada 3 segundos, como máximo 12 veces. Después muestra la tabla en su lugar, y esas imágenes se hacen al exportar el Word o el PDF. Antes se rehacía cada medio segundo sin parar.

- Las imágenes que CadLink guarda en `imagenes\.calculos` ya no cuentan como cambios tuyos. Antes, cada imagen nueva volvía a rehacer la vista.
- Si un libro cambia solo una y otra vez (más de 5 veces en 30 segundos sin que lo guarde CadLink), la vista deja de seguirlo un minuto y lo avisa.
- Mientras se rehace la vista aparece el botón **«Detener»**, junto al mensaje de abajo. La detiene hasta que cambies algo o pulses «Reanudar». Exportar a Word o PDF sigue funcionando.


## Cómo se mueve el edificio en 2.3.6 y 2.3.7

En 2.3.6 DESPLAZAMIENTOS (ELS), debajo de la tabla de servicio, van dos figuras numeradas: el edificio deformado con los desplazamientos de servicio en X y en Y. En 2.3.7 DESPLAZAMIENTOS (PREVENCIÓN COLAPSO), debajo de la tabla de colapso, otras dos con los de colapso. El pie dice lo que gobierna, con los valores de la hoja:

- «Fig. 2.4 Desplazamientos de servicio en X: distorsión máxima 0.000286 en el entrepiso PB - 1er Niv (límite 0.002); desplazamiento máximo 3.56 mm en 4to Niv»
- «Fig. 2.6 Desplazamientos para seguridad contra colapso en X: distorsión de diseño máxima 0.002772 (Q = 4) en el entrepiso PB - 1er Niv (límite 0.02); desplazamiento máximo de diseño 34.46 mm en 4to Niv»

Si un entrepiso pasa del límite, el pie lo dice («NO CUMPLE en 1 entrepiso») y la figura lo marca en rojo. Van en el índice de figuras y siguen la numeración del capítulo (después de los modos de 2.3.3).

**No es una captura de ETABS.** CadLink no tiene ETABS al armar la memoria, así que la figura la dibuja CadLink con lo que ya tiene la memoria. Desde la ronda 23 la figura va sin nota debajo del pie («ese texto que subrayé quítalo en todas las capturas»): ni la de «Dibujo de CadLink, no captura de ETABS…» ni la de «Foto de la vista 3D de CadLink…». Lo que importa va en los avisos de la vista previa (no salen impresos): que se dibujó sobre la caja porque no hay modelo, que la altura del modelo no es la de la tabla o que lo leído es de otro análisis. De dónde sale cada cosa:

- **Los desplazamientos** son los de la hoja DESPLAZAMIENTOS HORIZONTALES: el «∆real» de cada nivel que trae de ETABS la macro ETABS_Actualizar_Todo (tabla Story Drifts, casos SERVICIO X/Y y SX_DIN/SY_DIN). En colapso se multiplican por Q (J40), como la hoja hace Өdiseño = Өreal·Q. Cada nivel se traslada entero en la dirección de la tabla (diafragma rígido); entre niveles se interpola por la elevación y la base no se mueve.
- **La geometría** es la del modelo que «Extraer Modos» guarda en el libro MODOS DE VIBRACION de la misma memoria (la de los modos de 2.3.3). Si la memoria no trae ese libro, o no tiene el modelo, se dibuja una caja de 2 × 2 claros con la planta de IRREGULARIDADES (L en X y A en Y, condiciones 2 y 3) y las alturas de entrepiso de la tabla. Sin nada de eso no sale la figura y un aviso dice por qué.
- Si el modelo está en mm, cm o pies (su altura es 1000, 100 o 3.28 veces la de la tabla), se toma en cuenta. Si la altura no coincide con la de la tabla, lo dice un aviso de la vista previa.

**Cómo se ve cada figura:**

- arriba, el estado y la dirección («Límite de servicio (3.3.7.1) · dirección X»), la distorsión que gobierna con su entrepiso y su límite, y CUMPLE en verde o NO CUMPLE en rojo;
- a la izquierda, la vista 3D de ETABS (planta 225°, elevación 35°): la estructura sin deformar en gris y la deformada amplificada (el nivel que más se mueve a 10 % de la altura, o a 6 % del lado mayor de la planta), de azul (no se mueve) a rojo, con la escala en mm. El renglón gris que explicaba la vista y el factor de amplificación («Vista 3D como en ETABS (planta 225°, elevación 35°), deformada × 372; en gris, sin deformar.») ya no sale (ronda 23), ni los dos de los modos de 2.3.3. X y Y de un mismo estado van con la misma amplificación y la misma escala de colores, para compararlas;
- a la derecha, el perfil de la distorsión de cada entrepiso contra la altura, con el nombre de cada nivel, el límite de la hoja a trazos en rojo y la mayor marcada con su valor.

En la vista previa van como SVG y en el Word como EMF, como los modos. La figura de una tabla sale solo en la sección que lleva esa parte de la hoja (B1:J35 servicio, B36:K69 colapso); una sección con toda la hoja lleva las cuatro. Con la casilla «Con sus dibujos de CadLink» de la sección apagada, solo sale la tabla.

**Para verlas.** `dotnet run -- desplazamientos-demo CARPETA` en `tools/prueba-memorias` escribe los SVG y los EMF, la vista previa y el Word, con la plantilla, con un edificio de prueba y sin el libro de los modos (la caja). `dotnet run -- desplazamientos` corre sus pruebas (sección [33]).

## Los desplazamientos de ETABS o SAP2000 en 3D junto a cada tabla (ronda 22)

«Quiero que así como genera la animación de los modos de vibrar de la estructura, CadLink lea los casos SX_DIN, SY_DIN para colapso y SERVICIO X y SERVICIO Y para servicio, los dibuje en la pestaña de DESPLAZAMIENTOS HORIZONTALES, que cada tabla tenga a un lado su modelo 3D de cómo se mueve y que de ahí tome la foto para la memoria de cálculo.»

**Dónde.** En el libro «1. ANALISIS SISMICO DINAMICO», hoja DESPLAZAMIENTOS HORIZONTALES, vista como app. Arriba de la primera tabla va el recuadro «Cómo se mueve el edificio»; cada una de las cuatro tablas (servicio X, servicio Y, colapso X, colapso Y) va a la izquierda y a su derecha su modelo 3D. Si la tabla y el 3D no caben lado a lado (una ventana angosta), el 3D va debajo de su tabla.

**Leer.** El recuadro y cada lugar del 3D traen los botones «Leer desplazamientos de ETABS» y «Leer desplazamientos de SAP2000». Los corre CadLink como cualquier botón, con su intérprete y con el modo de conexión de la barra de arriba (ETABS 21 o ETABS 22+); no van a Excel. Con el modelo abierto y analizado:

1. Se revisa que el modelo tenga resultados (si está desbloqueado, el cuadro pide correr el análisis).
2. Se guardan las unidades del programa y se lee todo en kN-m. Al terminar, el programa vuelve a sus unidades y a los casos que tenía seleccionados para la salida, pase lo que pase.
3. Se buscan los cuatro casos en las combinaciones y en los casos del modelo (`RespCombo.GetNameList` y `LoadCases.GetNameList`): así se sabe si cada uno es combinación o caso.
4. Se lee la geometría: los nudos (`PointObj.GetNameList` y `GetCoordCartesian`), las barras (`FrameObj.GetPoints`) y las áreas (`AreaObj.GetPoints`; un área con vértices a distintas alturas es muro). Son las mismas llamadas de la extracción de los modos.
5. De cada caso, solo él seleccionado para la salida (`Results.Setup.DeselectAllCasesAndCombosForOutput` y `SetComboSelectedForOutput` o `SetCaseSelectedForOutput`), se piden los desplazamientos de todos los nudos con `Results.JointDispl("All", GroupElm)`. Si el programa no da el grupo «All», se piden nudo por nudo (`ObjectElm`). De cada nudo se guarda, por componente (U1, U2, U3 y R3), el valor de mayor magnitud de todos sus renglones, con su signo. Un espectro de respuesta da la envolvente (`StepType` «Max», o «Max» y «Min» en una combinación).

El cuadro final dice qué se leyó: el programa y su versión, el modelo, cada caso (combinación o caso, envolvente, cuántos nudos y el máximo en mm), la geometría y las unidades a las que volvió el programa. Cualquier falla de la API (un COM que no contesta, «COM target does not implement IDispatch») se atrapa y se dice en el cuadro, y el libro se queda como estaba.

**Los nombres de los casos.** Por omisión, SERVICIO X, SERVICIO Y, SX_DIN y SY_DIN (los de la macro DERIVAS del libro). En el recuadro hay una caja para cada uno: lo que se escriba ahí se busca en lugar del de siempre (vacío = el de siempre). Se compara sin mayúsculas, espacios, guiones ni acentos, y se reconocen sus variantes: «SERVICIO_X», «SERVX», «SERV X»; «SX DIN», «SISMO X DIN», «DIN SX». Si falta alguno, se leen los demás y el cuadro dice cuál faltó y qué casos y combinaciones tiene el modelo. Si no está ninguno, no se guarda nada.

**Dónde se guarda.** En tu copia del libro, en una parte propia de CadLink (`customXml/itemN.xml`, `urn:cadlink:desplazamientos-etabs:1`), como las fórmulas forzadas y los datos de PRODISIS. Excel la conserva al abrir y guardar y no la muestra. Nunca va en una celda ni en la plantilla. Es compacta: las coordenadas (m) y los desplazamientos (mm, y R3 en rad) van como números de 4 bytes en base64, cuatro por nudo y por caso; con 120 nudos son 18 KB. Los nombres de los casos escritos en la vista van como datos de CadLink de la hoja (renglón 0, columnas 11 a 14).

**El 3D de cada tabla.** Es el dibujo de los modos: la vista 3D de ETABS (planta 225°, elevación 35°), la estructura sin deformar en gris tenue y la deformada encima, en los colores del tema. La deformada va de azul (no se mueve) a rojo (el desplazamiento mayor del estado), con su escala en mm a la derecha; en colapso, por la Q de la tabla, como la hoja (Өdiseño = Өreal·Q). Se anima de 0 al máximo (la envolvente de un espectro no tiene signo, así que no oscila de lado a lado como un modo). «Pausar», «Deformada máxima» (quieta, como en la memoria) y la caja «× N» (cuántos mm del dibujo por mm de desplazamiento; al abrir, el de la memoria: el nudo que más se mueve del estado a 10 % de la altura, o a 6 % del lado mayor de la planta, el mismo en X y en Y). Las vistas fijas 3D, planta, elevación X y elevación Y; arrastrar gira, la rueda acerca y el doble clic encuadra. El dibujo llena su lienzo, como el de los modos arreglado en esta ronda, y se vuelve a encuadrar si cambia el ancho. Solo anima el que está a la vista.

**Avisos.** Si el archivo del modelo cambió después de leer (otra fecha o tamaño), el recuadro lo dice y pide volver a leer. Si el mayor ∆real de una tabla no se parece (más de 15 %) al mayor desplazamiento leído en su dirección, el 3D lo dice: la tabla o lo leído es de otro análisis.

**La foto en la memoria.** Con lo leído, las figuras de 2.3.6 y 2.3.7 son la foto de ese 3D: la misma vista, los mismos colores, la misma amplificación, encuadrada, con el perfil de distorsiones de la hoja a la derecha. El pie sigue con la distorsión máxima, su entrepiso, el límite y el desplazamiento máximo de las tablas de la hoja, y dice la fuente: «…; desplazamientos del caso SX_DIN leídos de ETABS». Desde la ronda 23 no lleva nota debajo (el programa, la versión y el modelo se ven en la vista de la hoja). Sin lo leído, las figuras son las de la ronda 21 (los desplazamientos de la hoja, como diafragma rígido, sobre el modelo del libro de los modos o la caja de IRREGULARIDADES). Si solo se leyeron algunos casos, esas tablas van con la foto y las demás como antes.

**Cómo está hecho.** `CadLink.Memorias/Macros/CadLinkDesplazamientos.bas` (el módulo de los dos botones, que CadLink agrega en memoria al libro de sismo; el libro se reconoce por sus hojas DESPLAZAMIENTOS HORIZONTALES y CORTANTE BASAL X y por ETABS_Actualizar_Todo), `Macros/DesplazamientosVba.cs` (`CreateObject("CadLink.Desplazamientos")`: busca los nombres, hace la envolvente, pasa a m y mm y guarda), `Calculo/DesplazamientosDeEtabs.cs` (lo leído y su parte), `Calculo/LibroCalculo.Desplazamientos.cs` (leerla y escribirla en la copia), `Calculo/DesplazamientosEnLaVista.cs` (qué tabla de la app es cuál), `Salida/DesplazamientosHtml.cs` (el recuadro, los pares tabla–3D y el script de los cuatro lienzos) y `Salida/DesplazamientosEnLaMemoria.cs` (la foto). Pruebas: `tools/prueba-macros-etabs`, sección «desplazamientos» (`dotnet run --no-build -- solo conexion modos desplazamientos modo cargas`), con el ETABS y el SAP2000 de prueba; y `tools/prueba-memorias`, sección [35] (`dotnet run -- despl22`; `dotnet run -- despl22-demo CARPETA` escribe las páginas y los SVG).

**Lo que hay que probar en Windows con ETABS y SAP2000 de verdad.** Que `JointDispl` con el grupo «All» devuelva todos los nudos (en ETABS el grupo existe siempre; en SAP2000 también, pero si no, va nudo por nudo y tarda más); que los casos de espectro den `StepType` «Max»; y el tiempo de lectura en un modelo grande.

## «Líneas» o «Extruido» en la vista 3D de los modos y de los desplazamientos (ronda 23)

«Me gustaría que pusieras una opción para que tanto los modos de vibrar como los desplazamientos por sismo se vean extruidos o así como lo tienes.»

**Dónde.** En la vista de la hoja MODOS (junto a los botones de las vistas fijas) y en cada uno de los cuatro 3D de DESPLAZAMIENTOS HORIZONTALES (junto a «Elev. Y») hay dos botones: «Líneas» (como siempre) y «Extruido». En DESPLAZAMIENTOS HORIZONTALES los cuatro lienzos cambian juntos.

**Cómo se ve «Extruido».** Cada barra es un prisma con su sección y cada muro y losa una placa con su espesor. Las caras van sombreadas con una luz fija respecto al ojo (de arriba, un poco a la izquierda y de frente) y con el color del desplazamiento de sus nudos: la misma escala de azul a rojo. En los modos, el color es el |u| del modo y lleva su escala chica a la derecha. La estructura sin deformar sigue debajo, en líneas grises. Se dibujan solo las caras que dan hacia el ojo, de la más lejana a la más cercana.

- **Los ejes de cada barra**, como en ETABS y SAP2000: el 1 del nudo i al j; en una columna (vertical) el 2 es +X; en las demás, el 2 va en el plano vertical de la barra, hacia arriba. Luego se giran con el ángulo de la barra. El peralte (T3) va a lo largo del 2 y el ancho (T2) a lo largo del 3.
- **Las formas**: rectangular, circular (un octágono), I (patines y alma) y, de cualquier otra, un rectángulo con el área y la inercia de la sección (d = √(12·I33/A), b = A/d).
- **Dónde va cada una**: una trabe (horizontal) cuelga de su eje, con la cara de arriba en el nivel del piso, como el punto de inserción «Top Center» de ETABS. Las columnas y las diagonales van centradas. Una losa tiene su cara de arriba en el nivel del piso; un muro va centrado en su plano.

**Las secciones.** El modelo de `_DATOS` (lo escribe la macro del libro de modos) y lo leído de los desplazamientos no traían secciones. Ahora se leen de ETABS o SAP2000 y se guardan en la copia, en una parte propia de CadLink (`customXml`, `urn:cadlink:secciones-modelo:1`), nunca en una hoja:

- en el libro de sismo, al pulsar «Leer desplazamientos de ETABS / SAP2000» (el cuadro final lo dice: «Para la vista «Extruido»: 547 de 547 barras con su sección…»);
- en el libro de modos, con «Leer secciones de ETABS» o «Leer secciones de SAP2000», que salen debajo de las vistas con «Extruido». «Extraer modos de SAP2000» también las lee al terminar. Se leen en Ton-m, las unidades de `_DATOS`, y el programa vuelve a las suyas.

Se guardan por coordenadas (los dos extremos de cada barra, a 1 cm, en cualquier orden; el centro de cada área), así que sirven para el modelo de `_DATOS` y para el de los desplazamientos. Lo que no se leyó va **por tipo**: columnas de 40 × 40 cm, trabes de 25 × 50, diagonales de 15 × 15, losas de 12 cm y muros de 20. La vista dice de dónde salen.

Llamadas de la API (`Macros/CadLinkSecciones.bas`, con `CreateObject("CadLink.Secciones")`, `Macros/SeccionesVba.cs`): `PointObj.GetNameList` y `GetCoordCartesian`; `FrameObj.GetNameList`, `GetPoints`, `GetSection` y `GetLocalAxes`; `AreaObj.GetNameList`, `GetPoints` y `GetProperty`; una vez por sección, `PropFrame.GetTypeOAPI` y `GetRectangle`, `GetCircle`, `GetISection` (o `GetI`), `GetTube` o `GetPipe`, y si no, `GetSectProps`; una vez por propiedad de área, `PropArea.GetWall` o `GetSlab` (ETABS) o `GetShell_1` (SAP2000). Todo va con `On Error Resume Next`: lo que falla se dibuja por tipo.

**Que no se trabe.** La geometría se arma una vez. Cada vértice es un nudo más un desplazamiento fijo (el de su sección), así que la deformada solo mueve los nudos, que la página ya proyecta en cada cuadro. Las caras que se ven, su luz y el orden del pintor se calculan solo cuando cambia la vista (girar, acercar, otro tamaño), con la estructura sin deformar: la deformada es chica junto al modelo y el orden no cambia mientras se mueve. Los colores van en una tabla de textos ya hechos. Con más de 6 000 caras a la vista, mientras anima, no se pintan los bordes y las caras seguidas del mismo color van en un solo relleno; con más de 20 000, tampoco las caras chicas (las puntas de las barras y las orillas de las placas). En pausa se pinta todo. Medido en Chromium sin tarjeta de video: el modelo de 648 nudos y 2 100 elementos anima a unos 47 cuadros por segundo (2 ms de script por cuadro); el de 5 239 nudos y 18 870 elementos, a unos 14 (con «Líneas», en la misma máquina, 19).

**Se recuerda.** En esta computadora (localStorage, para las dos vistas y para los libros que no dicen nada) y en la copia del libro, como dato de CadLink de la hoja (renglón 0, columna 15, «lineas» o «extruido»). Al abrir, gana lo del libro; si el libro no dice nada, lo último que se escogió aquí; si no, «Líneas». Escoger no rehace la página.

**En la memoria.** Si en la hoja se escogió «Extruido», las figuras de 2.3.3 (los modos 1, 2 y 3) y de 2.3.6 y 2.3.7 (los desplazamientos) van con los mismos sólidos, en SVG en la vista previa y en EMF en el Word. Los pies no cambian. Con «Líneas», o si nunca se escogió, van como antes.

**Cómo está hecho.** `Calculo/SeccionesDelModelo.cs` (las secciones, su parte, las medidas por tipo y lo escogido: `EstiloDeVista3D`), `Macros/CadLinkSecciones.bas` y `Macros/SeccionesVba.cs` (leerlas), `Salida/SolidosDelModelo.cs` (los sólidos en la memoria), `Salida/SolidosHtml.cs` (el script de los sólidos y los botones) y los cambios en `ModosHtml.cs`, `DesplazamientosHtml.cs`, `ModosEnLaMemoria.cs` y `DesplazamientosEnLaMemoria.cs`. Pruebas: sección [37] de `tools/prueba-memorias` (`dotnet run -- vista23`; `dotnet run -- vista23-demo CARPETA` escribe las páginas y los SVG) con `js/vista23.js`, y la parte «ronda 23» de la sección desplazamientos de `tools/prueba-macros-etabs`.

**Lo que hay que probar en Windows con ETABS y SAP2000 de verdad.** Que `GetLocalAxes` y `GetTypeOAPI` contesten en los dos programas; que las trabes de acero salgan como I; que `PropArea.GetShell_1` dé el espesor en SAP2000; el tiempo de lectura de un modelo grande (se leen otra vez los nudos y las barras); y que la animación se sienta fluida en la computadora del usuario con su modelo más grande.

## La revisión del cortante basal en el recuadro del sismo

La revisión de la hoja CORTANTE BASAL X ('CORTANTE BASAL X'!N79, y O79 en la Y) solo compara el cortante dinámico con los mínimos de a(0) (F71 y F74). El mínimo de 3.3.6.3 del MDOC 2015, 0.7·a(Te0,β)/[Q'(Te0)·R(Te0)·ρ]·WT, lo revisa aparte el texto de A65. Con un cortante menor que ese mínimo pero mayor que los de a(0), la hoja dice «Se deben incrementar…» en A65 y CUMPLE en N79.

El recuadro del sismo de CadLink (los pasos del análisis, en la vista de ESPECTRO) ya no lo cuenta como cumple: si el cortante no llega a alguno de los tres mínimos, ese paso dice que no cumple, con el mínimo que falta y el factor por el que hay que escalar las fuerzas y los desplazamientos. La hoja y sus fórmulas no cambian. La revisión completa del cortante basal contra el MDOC 2015, con lo que conviene corregir en el libro, está en el informe de la ronda 21.

## Ronda 23: la memoria en Word

Seis cosas que pidió el usuario sobre la memoria (Word, PDF y vista previa). Pruebas: `tools/prueba-memorias`, sección [36] (`Word23.cs`).

**Sin notas debajo de las figuras de CadLink.** Los modos de 2.3.3 y los desplazamientos de 2.3.6 y 2.3.7 van con su pie numerado («Fig. 2.4 Desplazamientos de servicio en X: …») y sin nota debajo. Dentro del dibujo tampoco van los renglones grises que explicaban la vista y la amplificación; el título, lo que gobierna, CUMPLE, la escala, la tríada y el perfil siguen. Lo que importa sale como aviso de la vista previa. Las notas de la norma del refuerzo del muro (con su CUMPLE / NO CUMPLE) sí siguen.

**El sitio en el mapa sísmico.** Ver «La gráfica del espectro y el mapa sísmico en 2.3.2».

**Los espectros hasta 3 s.** La tabla de ESPECTRO (ER) y de ESPECTRO (EPR) llega hasta el renglón cuya Te es 3.00 s, incluido (el 319 en el libro de hoy). El corte se busca por el valor de la columna «Te (s)», no por el número de renglón (`CatalogoMemoria.CortesDeTabla`), y vale igual para la tabla de Word y para las imágenes que se le piden a Excel. El libro no cambia. La gráfica sigue con toda su serie.

**Sin hojas de más en el Word.**

- *La portada del capítulo en una hoja.* En el Word cada renglón de la portada llevaba los 8 pt de espacio después que trae el formato, y la lista del capítulo 2 (2.1 a 2.3.7) pasaba a una segunda hoja con solo «2.3.7 DESPLAZAMIENTOS (PREVENCIÓN COLAPSO).». En la vista previa, con los renglones pegados, cabía. Ahora el Word va como la vista previa: sin espacio entre renglones, a interlineado sencillo y cada párrafo pegado al siguiente (keepNext, keepLines). CadLink mide lo que ocupa la portada (los renglones que se parten, a lo ancho que hay junto a la barra azul) contra lo que cabe en la hoja (590 pt, con 24 pt de holgura). Si un capítulo trae muchas secciones, primero quita renglones en blanco arriba del título (hasta 2) y luego achica la letra de la lista (de 18 y 16 pt hacia abajo). La vista previa hace lo mismo. La barra azul mide lo de la memoria modelo (7.30 in) y no pasa del alto de la hoja.
- *Sin hoja en blanco entre una hoja de cálculo y otra* (2.3.4, CORTANTE BASAL X y Y, y cualquier sección con varias hojas). La causa: cada pedazo que empieza hoja llevaba antes un párrafo con un salto de página, y la imagen de un pedazo largo (el de la gráfica del cortante basal) medía justo lo que cabe en la hoja; con sus 6 pt de espacio ya no cabía, y el párrafo del salto siguiente caía solo arriba de la otra hoja y la dejaba en blanco. Ahora la hoja nueva va en el párrafo de la imagen («Salto de página anterior», `pageBreakBefore`, que no agrega hoja si ya está arriba de una); antes de una tabla va en un párrafo de 1 pt. Ninguna imagen pasa de lo que cabe menos 14 pt (576 pt en la carta de la empresa), y el párrafo del cambio de apartado antes de una hoja de título es de 1 pt. Con «Cada hoja empieza en página nueva» apagada en la sección, las hojas van seguidas.

**La fórmula de Mo una sola vez** en 2.3.5. Ver «Los croquis de las hojas en la memoria».

**Qué revisar en Word.** La portada del capítulo 2 en una hoja; 2.3.4 sin hojas en blanco entre X y Y ni antes de 2.3.5; las tablas del espectro hasta 3.00 s; el marcador del sitio en el mapa; las figuras de los modos y desplazamientos sin nota ni renglones grises; 2.3.5 con una sola fórmula de Mo.

### Ronda 24: el bucle que quedaba

Había otras dos vueltas sin fin:

- El Excel escondido que saca las imágenes dejaba el libro abierto. Así CadLink no podía guardar su cálculo («¿está abierto en Excel?»), lo reintentaba cada 2.5 s, y cada reintento rehacía la memoria, que volvía a abrir el libro en ese Excel.
- Cada guardado que hacía CadLink contaba como un cambio tuyo y le devolvía a las imágenes sus 12 reintentos.

Ahora:

- Antes de guardar, CadLink cierra el libro en el Excel escondido sin guardar. Vale lo de CadLink: a ese Excel solo se le piden imágenes.
- Los guardados de CadLink no reinician los reintentos. Solo rehacen la vista si de verdad se guardó algo.
- Un libro que el Excel escondido tiene abierto y sin cambios ya no se lee «en vivo».
- Un valor puesto por CadLink (FSit y FRes como PRODISIS) que difiere solo en el último decimal ya no deja la copia «con cambios sin guardar» cada vez que se abre.

## Ronda 25: las vistas del modelo en 2.1.1 y 2.2.1, «Figuras 3D» y la torsión

Pruebas: `tools/prueba-memorias`, sección [40] (`Vistas25.cs`; `dotnet run -- vistas25`). `dotnet run -- vistas25-demo CARPETA` pinta las cuatro vistas de una casa de ejemplo (PNG) y dibuja las cuatro figuras de 2.2.1 (SVG y EMF) para mirarlas.

### «Figuras 3D: Líneas / Extruido» en la memoria

«¿Y si quiero que en la memoria las capturas del modelo salgan extruidas cómo le hago?»

En el panel de la sección, dentro de «3. Figuras», las secciones con figuras 3D de CadLink (2.3.3 MODOS DE VIBRAR y 2.3.6 y 2.3.7 DESPLAZAMIENTOS) traen **Figuras 3D** con tres opciones:

- **Como en la vista de su hoja** (la de siempre): lo que se escogió con los botones «Líneas» y «Extruido» de la vista de MODOS o de DESPLAZAMIENTOS HORIZONTALES; si nunca se escogió, líneas.
- **Líneas**: los modos y los desplazamientos van con líneas, diga lo que diga la hoja.
- **Extruido**: cada barra con su sección y cada muro y losa con su espesor (ver la ronda 23), diga lo que diga la hoja.

Es de toda la memoria (vale para 2.3.3, 2.3.6 y 2.3.7 a la vez) y se guarda en el `.memoria.json` como `"Figuras3D": "lineas"` o `"extruido"`; sin escoger no se escribe. Cambiarla rehace la vista previa una vez. Las vistas de 2.1.1 y 2.2.1 no cambian con ella: las de 2.1.1 siempre son sólidas y las de 2.2.1 son como las de ETABS (muros y losas con su espesor, barras como líneas). Código: `EstiloDeVista3D.EnLaMemoria` y `EsExtruido(calc, hoja, deLaMemoria)` en `Calculo/SeccionesDelModelo.cs`, `ProyectoMemoria.Figuras3D`, `HojaParaDibujar.Estilo3D` y `MainWindow.VistasDelModelo.cs`.

### «Agregar vistas del modelo»

«Agrega un botón en CadLink en la tabla de la parte derecha del apartado de memoria de cálculo, abajo del punto 3, y que diga «Agregar vistas del modelo», y agregue todo lo que te pedí.»

El botón está debajo de «3. Figuras» y sirve en cualquier sección. Al pulsarlo:

1. **Lee el modelo** abierto en ETABS o SAP2000, el programa que se elige en la pestaña ETABS, con el modo de conexión de siempre. Usa el lector del plano y del visor 3D (`EtabsReader`): nudos, barras con su sección, medidas, forma, giro y punto de inserción, y muros y losas con su espesor y su propiedad. Además pregunta el tipo de cada material (`MaterialesCsi`: `PropMaterial.GetTypeOAPI` o, si no está, `GetMaterial`). Las unidades del programa se regresan al cerrar la conexión.
2. **Lo guarda** en la carpeta de la memoria: `modelo\modelo3d.json`, un archivo de CadLink (no lo toca Excel ni ETABS).
3. **Hace las figuras** en `imagenes\modelo\`, en segundo plano, y la línea de estado dice en qué va: «Pintando la vista frontal (1 de 4)…».
4. **Llena 2.1.1 RENDERIZADO Y MODELO EN 3D y 2.2.1 IDENTIFICACIÓN DE ELEMENTOS.** Si la memoria no las tiene (alguien las quitó), las crea en su lugar: 2.1 DATOS DE ENTRADA con 2.1.1 al principio del capítulo 2, y 2.2 DATOS DE SALIDA con 2.2.1 después. Las figuras quedan como cualquier figura de la sección («3. Figuras»): se les puede cambiar el pie, quitar o agregar otras.
5. Guarda la memoria y rehace la vista previa una vez.

Volver a pulsarlo reemplaza el modelo y las figuras de CadLink. Lo que se pegó a mano en esas secciones se queda. Los nombres de las figuras llevan la huella del modelo, así que la vista previa no se queda con las viejas. Si algo falla (ETABS cerrado, sin modelo abierto, un miembro de la API que no responde), la línea de estado dice por qué y la memoria no cambia.

### 2.1.1: las cuatro vistas «realistas»

Son las de la memoria modelo (Casa Thania Ramos): «Vista frontal de la edificación en 3D», «Vista lateral…», «Vista posterior…» y «Vista superior (azotea)…». Cada una mide 340 pt de ancho, así que caben dos por hoja. Las pinta CadLink pixel por pixel (`Salida/VistasDelModelo.cs`), sin tarjeta de video y sin instalar nada. Cada una es un PNG de 2400 × 1860 px y tarda unos 3 a 4 s en una computadora normal.

- **Los sólidos.** Cada barra va con su sección (rectángulo, círculo, I o el contorno del plano) extruida con su triedro y su punto de inserción. Cada muro y cada losa van con su espesor. Son las mismas reglas del visor 3D (`Vista3D/MallaDelModelo.cs`, con `EscenaVista3D`).
- **La cámara.** Es una perspectiva suave desde unas tres veces el tamaño del edificio, que encuadra el edificio con su margen:
  - la frontal mira desde −Y, con el edificio girado 28° y visto desde 20° arriba;
  - la posterior mira desde +Y y la lateral desde +X, con los mismos ángulos;
  - la de la azotea mira desde arriba (64°) y casi alineada con la planta.

  El «frente» es la fachada de las Y menores (la de abajo en la planta de ETABS).
- **La luz.**
  - Un sol de arriba y de frente, con sus sombras: un mapa de profundidad desde el sol con filtro de 3 × 3, así que las sombras salen suaves.
  - La luz del cielo, más fuerte arriba que abajo, y un poco de luz desde la cámara, para que ninguna cara quede negra.
  - El acero lleva su brillo.
  - El piso es gris claro y recibe la sombra del edificio; a lo lejos se funde con el cielo degradado.
- **Las texturas** van en metros sobre la cara, así que no se estiran:
  - *concreto*: gris claro con manchas suaves y grano fino;
  - *mampostería*: tabique rojo recocido de 24 × 6 cm con juntas de mortero de 1 cm, cuatrapeado, cada tabique con su tono;
  - *acero*: gris azulado metálico;
  - *madera*: café con su veta a lo largo de la pieza.

  Las orillas de cada cara van en gris oscuro, como en ETABS. La imagen se pinta al doble de pixeles y se promedia, así que las orillas salen sin escalones.
- **De qué es cada pieza** (`ModeloParaVistas.De`):
  1. si el nombre de la propiedad o sus notas dicen mampostería o madera (MAMPOSTERIA, MAMPO, TABIQUE, TABICON, BLOCK, BLOQUE, LADRILLO, ADOBE; MADERA, WOOD, PINO, ENCINO), eso, aunque su material sea uno de concreto;
  2. si no, las palabras del nombre del material (MAMPOSTERIA, A992Fy50, A36, CONC250…) y luego las de la propiedad (IPR, HSS, PTR, OR, ACERO…);
  3. si no, el tipo del material en ETABS o SAP2000 (acero, concreto, mampostería);
  4. si no, un perfil de acero por su forma (I, C, L, T, TUBO, CAJON);
  5. si nada de eso, concreto.

### 2.2.1: las secciones de muros y losas y las de las barras

Son como «Display > Object Assignments > Section Property» de ETABS, igual que en la memoria modelo: dos figuras de los muros y las losas («Secciones de muros de carga y losas (vista frontal)» y «(vista posterior)») y dos de las barras («Secciones de castillos, cadenas, columnas y vigas…»). Salen en vectorial: el EMF en el Word y un SVG hermano en la vista previa. Miden 440 pt de ancho (`Salida/IdentificacionDeElementos.cs`).

- **Los muros y las losas** van con su espesor y cada propiedad con su color: las de mampostería en rojos, los muros de concreto en azules y las losas en grises y cafés claros, como ETABS. **Las barras** van como líneas gruesas del color de su sección.
- **El nombre de cada elemento** va una sola vez y no se encima con otro, para evitar el amontonamiento de la memoria modelo:
  - va donde más se ve el elemento (se cuenta lo visible en una rejilla de pixeles con su profundidad), con la letra a lo que mide (de 6.5 a 11 px);
  - un nombre que chocaría con otro no sale, y se ponen primero los de los elementos más grandes;
  - en un muro o una losa, el nombre no sale si tapa otra cosa; en una barra va sobre un recuadro blanco con la orilla de su color, a la mitad o un poco antes o después.
- **La leyenda** a la derecha lista cada propiedad o sección con su color y cuántos elementos la usan. La tríada X, Y, Z va abajo a la izquierda.

### Qué verificar en Windows con ETABS y SAP2000

- El botón con ETABS y con SAP2000 abiertos, y sin ninguno (el aviso en la línea de estado).
- Que `PropMaterial.GetTypeOAPI` conteste. Si no, se usa el nombre.
- Que las unidades de ETABS queden como estaban.
- Lo que tarda con el modelo más grande. La lectura es la del plano; las ocho figuras, unos 15 a 20 s.
- Las cuatro vistas y las cuatro figuras en el Word (dos por hoja) y en el PDF.
- Que el frente de la obra sea la fachada de las Y menores del modelo. Si no, basta cambiar de lugar las figuras en «3. Figuras».

### La fórmula que redibujaba CadLink en 2.3.5

«También te dije que eliminaras esa fórmula que pones tú, la de la imagen 2.»

El cuadro de texto «Motn=Vne+n; e+n=+0.05 b n…» de MOMENTOS TORSIONANTES DINAMICO (CuadroTexto 3, una ecuación de Office) lo volvía a dibujar CadLink como croquis cuando la hoja iba como tabla de Word, o cuando la imagen de Excel no lo traía. Ahora:

- **Los cuadros de texto ya no salen como croquis**, en ninguna hoja. Esto incluye las ecuaciones y las formas de una sola figura que solo llevan su letrero (`ArmadorMemoria.SoloCuadrosDeTexto`). Con la hoja como imagen de Excel ya van en la imagen, si caen en el rango; como tabla, CadLink los ponía aparte, fuera de lugar y con otra letra. En los libros de la empresa son las fórmulas de las hojas de torsión y dos textos de Cadenas y Castillos. Los croquis de verdad (formas, cotas, grupos) y las imágenes pegadas siguen.
- **En las hojas de torsión** (MOMENTOS TORSIONANTES DINAMICO y ESTATICO y CÁLCULO DE TORSIÓN) solo salen las imágenes pegadas (`ArmadorMemoria.HojasDeTorsion`).

### Sin hoja en blanco entre los pedazos de 2.3.5

«Cuando coloques el cálculo del momento torsionante no dejes una hoja en blanco entre hojas.»

Había dos causas, además de la de la ronda 23:

- **El párrafo de detrás de cada tabla.** Cada tabla de Word llevaba detrás un párrafo vacío de 4 pt y, si el pedazo siguiente empezaba hoja, otro párrafo con su «empezar en hoja nueva». Cuando la tabla llenaba la hoja (en Word los renglones miden a veces un poco más que en Excel, y con pocos niveles el primer pedazo de la hoja de torsión llega hasta «EXCENTRICIDAD ACCIDENTAL NEGATIVA»), el vacío caía solo arriba de la hoja siguiente y el salto dejaba esa hoja en blanco. Ahora el párrafo que sigue a una tabla es el de lo que viene: el de su hoja nueva, el del cambio de apartado o el de una imagen. Solo entre dos tablas pegadas va uno de 1 pt, porque Word junta dos tablas sin párrafo en medio. Lo mismo pasaba antes de una hoja de título.
- **Un pedazo sin nada** (solo renglones en blanco, por ejemplo una segunda área de impresión vacía o lo que sobra tras un salto de página de la hoja) salía en su propia hoja. Ahora no sale; sus croquis, si los tiene, sí.

Se prueba con las tres hojas de torsión, como tabla y como imagen, con su área de impresión, con 70 renglones en blanco de más y con una segunda área en blanco. En el Word no puede haber dos saltos seguidos, ni un párrafo vacío entre una tabla y su hoja nueva, ni un salto suelto detrás de una tabla o una imagen.

## Ronda 26: 2.1.1 sin fondo, la malla de ETABS, dos figuras por hoja, 2.1.2, el índice y DATOS solo en Excel

Pruebas: `tools/prueba-memorias`, sección [41] (`Ronda26.cs`; `dotnet run -- ronda26`); `tools/prueba-fuerzas-etabs` (los estados de carga con el ETABS de prueba) y `tools/prueba-macros-etabs solo modos` (con el SAP2000 de prueba, `Cargas26.cs`). `dotnet run -- r26-demo CARPETA` escribe las cuatro vistas, las figuras de los modos y de los desplazamientos con «Líneas» y con «Extruido» (SVG) y una memoria con 2.1.2 (HTML y Word) para mirarlas.

### 2.1.1 sin fondo

«Me gusta cómo lo pusiste, pero quítale el fondo.»

Las cuatro vistas ya no llevan cielo ni piso: van sobre el blanco del papel. Del piso solo queda la sombra del edificio, suave y cerca de él (se calcula con un sol más alto que el de la luz, para que no se alargue sobre la hoja), y se desvanece lejos de su planta. La imagen se recorta a lo que no es blanco con un margen de 2.5 % del lado mayor, así el edificio llena la figura. Código: `Salida/VistasDelModelo.cs` (`SombraEnElPiso`, `Recorte`, `CasiBlanco`, `MargenDelRecorte`).

### Los modos y los desplazamientos con la malla de ETABS

«Para las otras figuras de desplazamiento y modos de vibrar aplica el mismo mesh que en ETABS para que se vea profesional.»

En 2.3.3, 2.3.6 y 2.3.7, con «Líneas» y con «Extruido», la estructura se pinta como una captura de ETABS de la forma deformada con contornos:

- Cada muro y cada losa se parte en su malla (`Salida/MallaDeAreas.cs`). Un cuadrilátero se parte en n × m cuadritos, en forma bilineal, así que sirve aunque la deformada lo tuerza. Un triángulo se parte en k² triangulitos. Un polígono de más lados (una losa en L) se cubre con una rejilla alineada con su lado más largo, recortada con el polígono. Cada cuadrito mide unos 11 px del lienzo (unos 8 pt en el papel), con un máximo de 16 por lado.
- El color de cada pixel se interpola de los vértices de su cuadrito, con el |u| de los nudos del área. El contorno queda suave, sin escalones de un cuadrito a otro ni de un área a otra.
- Las líneas de la malla van delgadas y un poco más oscuras. La orilla de cada área y la de cada cara de un sólido van oscuras.
- Los muros y las losas son opacos, como en ETABS. Lo que tapa a qué se decide pixel por pixel (z-buffer), no ordenando caras. Con «Líneas», las barras van de su grosor y de su color a lo largo, un poco adelante del muro o la losa en que están. Con «Extruido» van los prismas y las placas de siempre, con su luz.
- La estructura sin deformar va en gris claro, debajo de todo, y el fondo es blanco.

El resultado es una imagen (`ImagenRgb`, en `CadLink.Diseno/Graficos/Escena2D.cs`) de 2 pixeles por px del lienzo (unos 190 ppp). Va en el mismo lugar del dibujo; el título, la escala de colores, la tríada, el perfil de distorsiones y los textos siguen como vector encima. En el Word va dentro del EMF (`EMR_STRETCHDIBITS`, 24 bits), con cerca de 1.6 MB por figura sin comprimir. En la vista previa va dentro del SVG como PNG. Se eligió así porque, como polígonos sueltos, un modelo real daba decenas de miles de cuadritos (EMF y SVG de varios MB cada uno) y el orden de pintado fallaba donde se cruzan muros, losas y trabes. La imagen guarda, en `Origen`, los polígonos y líneas que reemplazó (para revisar el dibujo; las pruebas los leen con `Planas()`). Código: `Salida/RasterDeLaMalla.cs`, `EmfDeEscena.Imagen`, `SvgDeEscena` (`<image>`).

Las vistas de la app (MODOS y DESPLAZAMIENTOS HORIZONTALES) siguen como estaban.

### Dos figuras del modelo por hoja

«Procura que en una hoja entren 2 imágenes para que no quede blanco debajo.»

Las figuras de 2.1.1, 2.2.1, 2.3.3, 2.3.6 y 2.3.7 van del alto en que dos, cada una con su pie, caben en una hoja del cuerpo (`Salida/DosPorHoja.cs`):

- El alto máximo de cada imagen es (590 − 10) / 2 − 31 − renglones del pie × 14.6 pt.
- 590 pt es el alto útil bajo el encabezado (`ArmadorMemoria.AltoUtilPt`) y 10 pt son de holgura.
- 31 pt son los espacios fijos: 12 pt antes de la imagen, 4 pt de su renglón, 3 pt hasta el pie y 12 pt después del pie.
- Los renglones del pie (Calibri de 12 pt) se cuentan por su largo.
- El ancho sale de ese alto y de la proporción de la figura, sin pasar de 504 pt.

La imagen va pegada a su pie (`keepNext`) y entre dos figuras no hay saltos de hoja. En 2.1.1 y 2.2.1 el ancho se guarda en la figura (`ImagenMemoria.AnchoPt`) al pulsar «Agregar vistas del modelo», y el Word además limita el alto de las figuras de `imagenes\modelo\`. En los modos y los desplazamientos lo decide `DibujosDeLaMemoria.Disposicion` (`FiguraDeCadLink.DosPorHoja`). En la vista previa estas figuras llevan 6 pt de margen (clase `modelo`) para que también quepan dos por hoja.

### 2.1.2 ESTADOS DE CARGA Y COMBINACIONES

«En 2.1.2 pon mis estados de carga y combinaciones de ETABS o SAP en Word así como viene mi memoria de cálculo de ejemplo, revísalo bien.»

En la memoria modelo, 2.1.2 es la tabla «TABLE:  Load Combination Definitions» que ETABS exporta a Excel, pegada como imagen (un EMF de Excel recortado). Su formato:

- el título en un renglón turquesa (33CCCC);
- los encabezados «Name» y «Load Name» en amarillo (FFFF00), en negritas y centrados;
- el renglón de las unidades en amarillo y vacío;
- los renglones con una rejilla gris muy clara (E0E0E0);
- todo en Aptos Narrow, sin pie (ver abajo las medidas de la ronda 27).

**El botón.** El mismo botón «Agregar vistas del modelo» ahora también lee, con la misma conexión, lo que tiene definido el modelo (`CadLink.Etabs/CargasCsi.cs`):

- los patrones de carga: `LoadPatterns.GetNameList`, `GetLoadType` y `GetSelfWTMultiplier`;
- los casos: `LoadCases.GetNameList` y `GetTypeOAPI`, con su subtipo;
- las combinaciones: `RespCombo.GetNameList`, `GetTypeOAPI` y `GetCaseList`, con cada término y su factor.

Nada de eso tiene unidades, así que no se tocan. Lo que no responde se dice en la línea de estado y lo demás se lee igual. Si la lectura de las cargas falla, las vistas se agregan de todos modos.

**Dónde se guarda.** Va junto al modelo, en `modelo\cargas.json` (`Vista3D/CargasDelModelo.cs`). Los tipos se guardan con el nombre que usa ETABS en sus tablas: Dead, Superimposed Dead, Live, Seismic…; Linear Static, Response Spectrum, Modal - Eigen…; Linear Add, Envelope, SRSS…

**En la memoria.** 2.1.2 muestra una sola tabla de Word con ese formato (`Salida/EstadosDeCargaEnLaMemoria.cs`): «TABLE:  Load Combination Definitions», con las columnas Name y Load Name.

En la tabla va un renglón por término, con el nombre de la combinación repetido, como en la memoria modelo. Los tres renglones de arriba se repiten en cada hoja (`tblHeader`), ningún renglón se parte (`cantSplit`) y el título va pegado al primer renglón. La vista previa pinta la misma tabla y, al partirla, repite sus tres renglones de arriba. Sin `cargas.json`, 2.1.2 sale como antes. Si alguien quitó 2.1.2, el botón la vuelve a crear después de 2.1.1.

#### Ronda 27: solo lo que trae la memoria modelo

«Checa qué estados de carga y combinaciones sale y cómo se ve en mi memoria, porque tú pusiste de más.»

En la memoria modelo, 2.1.2 es una sola imagen (`image21.emf`, recortada abajo con `srcRect b=61214` para que quepa en una hoja). Lo que trae, leído del EMF:

- el título «TABLE:  Load Combination Definitions» en un renglón turquesa (33CCCC) de todo el ancho, en negritas y a la izquierda;
- un renglón amarillo (FFFF00) con «Name» y «Load Name» en negritas y centrados, y otro amarillo vacío (el de las unidades);
- un renglón por término: el nombre de la combinación (repetido) y el del caso o la combinación que suma;
- la rejilla gris muy clara (E0E0E0; C0C0C0 en los renglones amarillos) y la letra Aptos Narrow;
- nada más: no trae los patrones de carga, ni los casos, ni el factor (SF) ni el tipo.

La ronda 26 había puesto además «Load Pattern Definitions», «Load Case Definitions» y las columnas SF y Type. Ya no van. `modelo\cargas.json` se sigue guardando igual, con todo lo que se lee del modelo.

**Las medidas.** La imagen mide 383 × 1 600 px y está pegada a 356.8 pt de ancho: 0.932 pt por px. Así se ve en la hoja, y así se escribe ahora:

| | En la imagen | En el Word de CadLink |
|---|---|---|
| Columna Name | 248 px | 231 pt |
| Columna Load Name | 135 px | 126 pt |
| Alto de cada renglón | 20 px | 18.65 pt (`trHeight` 373, «atLeast») |
| Letra | 15 px (11 pt de Excel) | Aptos Narrow de 14 pt |

La ronda 26 escribía la letra de 11 pt, el tamaño de Excel. Como la imagen está agrandada, en la hoja de la memoria modelo se ve de 14 pt. La vista previa usa las mismas medidas. La prueba [41.4] revisa el XML de la tabla en el Word: dos columnas de 4 620 y 2 520 twips, el título, «Name», «Load Name», el renglón vacío y luego los pares Name y Load Name, sin factores ni tipos.

### La barra azul del índice y la letra del índice de figuras

«En contenido e índice de figuras no lleva el rectángulo azul a la izquierda que debería llevar, revisa cómo viene mi memoria de cálculo original y así debe quedar.» «Respeta el tipo de letra y número en el índice de figuras a como viene mi memoria original.»

**La barra.** En la memoria modelo, la barra de las hojas del índice está en el encabezado del apartado del índice («Shape 1427920» de `header2.xml`):

- mide 31.3 × 581.5 pt y está a 4.7 pt del margen;
- es azul 0070C0 con borde de 2.25 pt en 000099;
- el texto la rodea (`wrapSquare`);
- como está en el encabezado, se repite en cada hoja del índice y del índice de figuras.

El formato de la empresa de CadLink (`Formato/formato-memoria.docx`) trae ese mismo encabezado en ese apartado, y el Word de CadLink lo usa; la prueba [41.5] lo revisa. En la vista previa no estaba: ahora las hojas del índice llevan la clase `indice`, que pinta la barra a la izquierda del texto (a 45 pt) en cada hoja, también en las que agrega la paginación.

**La letra.** El índice de figuras de la memoria modelo usa el estilo «Tabla de ilustraciones»: Calibri del tema, de 10 pt, en mayúsculas, sin negritas, con el número de página a la derecha sin puntos y una sangría francesa de 24 pt. El Word de CadLink ya usaba ese estilo, sin poner otra letra en los renglones. La vista previa lo tenía en Arial de 12 pt y ahora lo pinta igual que el Word. Los títulos «Contenido» e «ÍNDICE DE FIGURAS» y los renglones del índice (TDC1 a TDC3) ya coincidían con la memoria modelo.

Los números de las figuras siguen siendo por capítulo («Fig. 2.1»). La memoria modelo numera todas como «Fig. 1.x», incluso las del capítulo 2.

### DATOS y MASA PARTICIPATIVA solo en Excel

«Oculta la pestaña de DATOS y MASA PARTICIPATIVA solo en CadLink, en Excel déjala normal.»

En el libro de sismo, esas dos hojas ya no salen en las listas de CadLink:

- el panel «Hojas de cálculo»;
- el selector «Hoja»;
- la lista de hojas de la página.

Esto lo decide `CatalogoMemoria.SoloEnExcel` y `OcultaEnCadLink`. En Excel siguen visibles, la plantilla no cambia y sus cálculos corren igual. La memoria tampoco cambia, porque no las usaba.

Los botones de DATOS siguen disponibles en la barra de arriba del libro, que se ve en todas sus hojas, también en ESPECTRO (ER) junto al botón ER / EPR:

- «GENERAR TXT ESPECTROS» ahora es el botón **TXT de espectros**, nuevo. Escribe SX.txt, SY.txt y SERVICIO.txt en la carpeta `espectros` junto al libro.
- «MANDAR ESPECTROS A ETABS Y SAP2000» ahora es **Espectros a** (ETABS, SAP2000 o los dos), el botón que ya existía.

## Ronda 27: losas en dos direcciones y losa nervada leídas de ETABS o SAP2000 y diseñadas por lotes

«compara esas 2 formas de calcular una losa en dos direcciones y quédate con la más completa, agrega una opción que diga «Leer de ETABS» y que si por ejemplo agarro 25 tableros, esos 25 tableros me los diseña […] haz lo mismo para la losa aligerada o nervada […] lo de sacar flechas, eso no lo toques». Todo el detalle (la comparación, las llamadas de la API, el contrato con el análisis de cargas, el motor y qué verificar en Windows) está en `docs/losas-desde-etabs.md`. En resumen:

- **Una sola losa en dos direcciones en el panel**: queda «LOSA EN DOS DIRECCIONES - NTC 2023» (la más completa y la que revisa el motor de CadLink.Diseno). La losa maciza de la empresa sale del panel (`CatalogoMemoria.FueraDelPanel`) pero sigue en el catálogo: las memorias que la traen la abren como siempre. Ningún Excel cambió.
- **«Leer de ETABS» y «Leer de SAP2000»** arriba de la hoja LOSA EN DOS DIRECCIONES y de la RESUMEN de la nervada (`CadLinkLosas.bas`, `CreateObject("CadLink.Losas")`): las losas con su piso, su propiedad (losa, nervada o reticular con sus nervaduras), el f'c, las trabes y muros que las apoyan, los patrones con su tipo y las cargas uniformes y, en ETABS, los Shell Uniform Load Sets. Se guarda en la parte de CadLink de la copia (`urn:cadlink:losas-modelo:1`).
- **Las cargas**: cada patrón como CM, CV máx, CV media, CV instantánea, peso propio (no se suma: CadLink lo calcula con h·γ) o nada; cada Shell Uniform Load Set por sus patrones o por un sistema del análisis de cargas de la memoria, con los nombres `CM_<SISTEMA>`, `CVMAX_<SISTEMA>`, `CVMED_<SISTEMA>` y `CVINST_<SISTEMA>`.
- **El diseño por lotes**: todos los tableros, los de un piso o los marcados; bordes por la geometría (cambiables); la tabla 3.4.2.1 con la distribución entre vecinos y el armado de menos acero; la nervada con el cálculo del libro del usuario (`DisenoDeLosaNervada`, comparado celda por celda) y las varillas propuestas; los iguales juntos. Las flechas siguen en la hoja FLECHAS: en el lote solo se avisa «revisar flecha».
- **La memoria** (capítulo 3): la planta de cada piso con los tableros numerados y pintados por su estado, el dibujo de cada tipo de tablero (bordes achurados, franjas, momentos y armado) o el corte de la nervadura, y la tabla de resultados; la planta y los tableros, dos por hoja.
- Pruebas: `tools/prueba-diseno` (76 a 79), `tools/prueba-macros-etabs` (`Losas.cs`, con «desplazamientos» o `solo losas`) y `tools/prueba-memorias` [42].

## Ronda 27: el análisis de cargas hecho desde cero («2. ANALISIS DE CARGAS - NTC 2023.xlsx»)

«rediséñame por completo el análisis de carga tanto para CadLink como para Excel, siento que no es tan sencillo de entender, crea uno desde 0 para ambos y que se vea en la memoria bien claro». El libro nuevo lo escribe `tools/hojas_ntc/analisis_cargas.py` (un .xlsx sin macros); después `tools/recalcular-libro` guarda los resultados del motor de CadLink (dice LISTO: todas las fórmulas las calcula el motor y, vuelto a abrir, da lo mismo). El libro de antes, «2. ANALISIS DE CARGAS.xlsm» (con sus macros de los Load Sets de ETABS), no cambió ni un byte: sigue en Plantillas/Hojas, se abría desde el apartado «Análisis» («cargas:anterior», `CatalogoMemoria.CargasAnterior`; desde la ronda 28 ya no sale en el panel) y las memorias que lo traen salen como antes. El catálogo (1.3 ANÁLISIS DE CARGAS) propone el nuevo.

### Las hojas

| Hoja | Qué tiene |
|---|---|
| DATOS | El proyecto, el grupo (A o B) con sus factores de carga (NTC-CyA 2023, 3.4), la carga muerta adicional de las losas (5.1.2: 20 kg/m² por losa colada en el lugar y 20 más por la capa de mortero) y la tabla de cargas vivas W, Wa y Wm por destino (tabla 6.1.1). |
| LOSAS | Un bloque por sistema de piso, cada uno con su área de impresión: nombre, «¿lo tiene el proyecto?», destino (lista), la tabla de capas (Capa/Material de la lista, espesor, peso volumétrico, carga, peso propio), Σ capas, tinaco o equipo, las dos adicionales de 5.1.2 con su inciso, **CM total**, peso propio, **CM sin el peso propio (ETABS y losas)**, **Wm**, Wa, W, servicio, **wu** y Fc·(CM + Wa). Los totales llevan el relleno azul claro. |
| MUROS | Un bloque por muro: capas de una cara a la otra (aplanados y muro), peso por m², espesor total, altura y carga lineal w·h. |
| EQUIPOS | Tinacos, calentador, tanque de gas: cantidad, peso lleno, peso total y carga por área de apoyo (la usa la losa que lo lleva). |
| RESUMEN | Las tablas de losas (CM total, peso propio, CM sin peso propio, CV máx, CV inst., CV media, wu), muros y equipos, y la lista de los nombres definidos con lo que es cada uno. |
| MATERIALES | El catálogo de la empresa (el de la hoja MATERIALES de antes), las 195 de las tablas 1.A y 1.B de la NTC-CyA 2023 (MÁXIMO o MÍNIMO) y 40 renglones de TUS MATERIALES (nombre `MAT_TUYOS`; los llena tu base de materiales como en el libro de antes). |

Los sistemas de piso: ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO y, del libro de antes que no eran losa maciza, VIGUETA (vigueta y bovedilla) y LOSACERO. Los muros: MURO1 (tabique) y MURO2 (block, «no lo tiene»). Un material que no está en la lista pesa 0 y la capa lo dice (Excel solo avisa).

### Los nombres definidos (para ETABS, las losas y otros libros)

Todos en RESUMEN, una celda cada uno, en kg/m² sin factorizar:

```
CM_<SISTEMA>      carga muerta SIN el peso propio de la losa (la que se asigna en ETABS y la que usa el diseño de las losas)
CMT_<SISTEMA>     carga muerta total, con el peso propio
PP_<SISTEMA>      peso propio (las capas con «Peso propio» = SI)
CVMAX_<SISTEMA>   carga viva máxima Wm
CVMED_<SISTEMA>   carga viva media W
CVINST_<SISTEMA>  carga viva instantánea Wa
WU_<SISTEMA>      carga de diseño FcM·CM total + FcV·Wm
PESO_, ALTURA_, CARGA_<MURO>    kg/m², m, kg/m
P_, W_<EQUIPO>                   kg, kg/m²
NOMBRE_<CLAVE>    el nombre que escribió el usuario
```

`CM_`, `CVMAX_`, `CVMED_`, `CVINST_` y `PP_` son el contrato de `Calculo/SistemasDeCargas.cs` (ver `docs/losas-desde-etabs.md`, apartado 3): con el libro en la carpeta de la memoria, la vista de la losa en dos direcciones y de la nervada ofrece sus siete sistemas y los Shell Uniform Load Sets que se llaman como uno (ENTREPISO, AZOTEA…) lo toman solos. El libro se lee con los valores guardados: lo que se cambia en CadLink y se guarda llega a las losas.

### En CadLink

`Calculo/CargasNtc2023.cs` lee el libro por sus nombres (`CAPAS_k`, `TITULO_k`, `EQUIPO_k`, `ADIC_k` y los de RESUMEN). En la vista, cada sistema es una tarjeta: el corte de sus capas (SVG, a escala, con el rótulo de cada una y la carga viva arriba), la tabla de capas con el material en lista y el espesor editables, y los totales resaltados (`RenglonApp.Total`, «renglon total»).

### En la memoria (1.3)

`Salida/ArmadorMemoria.Cargas.cs` y `Salida/CargasEnLaMemoria.cs`: por cada sistema que el proyecto tiene, en su hoja, su subtítulo, el corte compacto (figura numerada, sin los renglones que ya dice la tabla) y su tabla (capas, Σ, adicionales de 5.1.2, CM total, peso propio, CM sin peso propio, cargas vivas, wu); después los equipos y el RESUMEN (CM total, CM sin peso propio, CV máx, CV media, CV inst. y wu por sistema; los muros con su carga lineal). El corte va del alto en que caben dos por hoja y, además, del que deja su tabla en la misma hoja (`AltoDelCorte`), y cada sistema empieza hoja: nunca queda un subtítulo suelto ni el corte separado de su tabla. En Word los cortes son EMF y las tablas, tablas de Word; a Excel no se le piden imágenes de esas hojas.

Pruebas: `tools/prueba-memorias` [43] (`dotnet run -- cargas27`; `cargas27-demo [CARPETA]` escribe las vistas, los cortes y la memoria), con la memoria de punta a punta junto a la losa en dos direcciones leída de ETABS ([43.10]).

## Ronda 28: la gráfica del espectro, el mapa y su texto en una hoja; las losas más cortas

**El espectro.** Pedido del usuario: «haz que todo eso entre en una sola hoja, haz más pequeño las dos cosas para que entre el texto debajo del mapa de México».

Después de una hoja de espectro van la gráfica del espectro, el mapa de las zonas sísmicas y el texto que va debajo del mapa (la nota de PRODISIS). Ahora caben juntos en una hoja del cuerpo (`ArmadorMemoria.EspectroMapaYNotaEnUnaHoja`):

- si sus altos naturales no caben con el texto, la gráfica y el mapa se achican en la misma proporción (`BloqueCroquis.AltoMaximoPt`);
- en el Word se quedan juntos (`keepNext`, `BloqueCroquis.JuntoAlSiguiente`); en la vista previa, la gráfica se va con el mapa a la hoja siguiente si no caben.

Prueba: `tools/prueba-memorias` [26] (`dotnet run -- espectro`).

**Las losas.** La planta de cada piso, el tablero más crítico de cada piso fuera del índice de figuras (dos por hoja con su texto), su análisis y el resumen como tablas de Word, sin las escaleras, y los momentos de ETABS / SAP2000 comparados con los coeficientes. Ver `docs/losas-desde-etabs.md`, apartado 9.

## Ronda 28: «Hoja 12 de 63», los paneles que se ajustan y un solo análisis de cargas

### En qué hoja estás y cuántas lleva la memoria

- En la vista previa de la memoria sale un letrero fijo abajo a la derecha: «Hoja 12 de 63 · pág. 9».
  - «Hoja 12 de 63» cuenta todas las hojas de la vista previa, con la portada y el índice. La vista previa reparte las hojas con las mismas reglas que el Word.
  - «pág. 9» es el número que lleva el pie de esa hoja (el cuerpo se numera desde 1, como en el Word). En la portada y el índice dice «portada» o «índice».
  - La hoja en que estás es la que más se ve en la ventana. Se vuelve a medir al desplazarte o al cambiar el tamaño, una vez por cuadro.
  - Al imprimir o hacer el PDF de la vista previa, el letrero no sale.
- La barra de abajo de la vista previa, en CadLink, repite lo mismo: la página se lo manda a CadLink cada vez que cambia.
- Código: `GeneradorHtml.IndicadorDeHoja` (el script) y `GeneradorHtml.TextoDeLaHoja` (el texto de la barra); `MainWindow.Paneles.cs` (`OnMemoriaVistaMensaje`).

### Los paneles de los lados se ajustan

- En «Memorias de cálculo», la lista de la izquierda y el panel de la derecha tienen una barra junto a la vista previa. Arrástrala para cambiar el ancho. La vista previa toma lo que queda y se ajusta mientras arrastras.
- En «Hojas de cálculo», el panel de los apartados también tiene su barra.
- Cada panel tiene un mínimo y un máximo: izquierda de la memoria 200 a 720, derecha 260 a 820, apartados 220 a 760. La vista previa no baja de 320 y la hoja de 360.
- El ancho se recuerda al soltar la barra, en `%LOCALAPPDATA%\CadLink\paneles.json` (como el tema, es de tu PC y no del proyecto). Doble clic en una barra: vuelve al ancho de siempre.
- Código: `MainWindow.xaml` (las `GridSplitter`), `MainWindow.Paneles.cs` y `AnchosDePaneles.cs`.

### Un solo análisis de cargas

- En «Hojas de cálculo», ANÁLISIS DE LA ESTRUCTURA tiene un solo análisis de cargas: el de las NTC 2023. «Análisis de cargas anterior (Load Sets de ETABS)» ya no sale. Ese apartado queda con 5 cálculos.
- La lista «Agregar una hoja de cálculo» de la memoria ya ofrecía solo el nuevo.
- Las memorias que traen el libro de antes («2. ANALISIS DE CARGAS.xlsm») siguen igual: se abren desde el mismo renglón del panel, se calculan y se imprimen como antes. El libro sigue en Plantillas/Hojas sin cambiar.
- En una memoria con el libro de antes en 1.3, al agregar el nuevo se cambia el libro de esa misma sección. No se crea una segunda sección, y el libro de antes se queda en la carpeta.
- Si una memoria de todos modos trae las dos secciones, la del libro de antes no sale en el documento ni toma número (en la lista se ve gris). Si la del libro nuevo se pone en «Nunca», la de antes vuelve a salir.
- Código: `Proyecto/Apartados.cs`, `CatalogoMemoria.AnteriorDe` y `EsElLibro`, `EditorMemoria.LugarDelOtroLibro` y `TapadaPorElLibroDeAhora`.

### «SINCRONIZAR CON ETABS» en el libro nuevo

El libro de antes tenía un botón que el nuevo no tenía: «SINCRONIZAR CON ETABS», que escribía los Shell Uniform Load Sets en ETABS. Para no perderlo, CadLink le pone ese botón a la hoja RESUMEN del libro nuevo (y a su vista), a la derecha de la tabla de las losas y fuera del área de impresión. El libro no cambia: sigue siendo un .xlsx sin macros, y en Excel no sale el botón.

- Va un Load Set por cada sistema de piso que dice SI en «¿Lo tiene el proyecto?» y tiene carga. El Load Set se llama con la clave del sistema: ENTREPISO, BANOS, ESCALERA, AZOTEA, AZOTEA_TINACO, VIGUETA o LOSACERO. Es el mismo nombre que busca el diseño de las losas desde ETABS.
- Cada Load Set lleva tres renglones, en kgf/m²: PERMANENTE = `CM_` (sin el peso propio, que lo pone ETABS con su Dead), VIVAMAX = `CVMAX_` y VIVAINST = `CVINST_`. Son los patrones del libro de antes. Si falta alguno en el modelo, se crea: PERMANENTE como Super Dead y los otros dos como Live.
- Lee la tabla «Shell Uniform Load Sets» y la compara. Un cuadro dice qué se crea, qué cambia y qué ya está igual.
  - Con «Aceptar» escribe la tabla, la aplica y la vuelve a leer para confirmar. Los demás Load Sets del modelo se quedan como están.
  - Con «Cancelar» no toca ETABS.
- Si el modelo está analizado, pregunta antes de desbloquearlo. Al terminar, ETABS vuelve a sus unidades.
- Lo que no se trajo: importar a la hoja los Load Sets que solo están en ETABS, y «ASIGNAR LOAD SET» a las losas seleccionadas. Asígnalos en ETABS con Assign > Shell Loads > Uniform Load Sets.
- Código: `Macros/CadLinkCargas.bas` y `MacrosDeCadLink` (`EsLibroDeCargas`, `BotonesDeCargas`).


### Pruebas

- `tools/prueba-memorias`, sección [44] (`dotnet run -- ui28`), con `js/hoja28.js` para el letrero con node. `dotnet run -- ui28-mapa [CARPETA]` escribe la vista previa de 2.3.2 para verla.
- `tools/prueba-macros-etabs`: `Cargas28.cs`, con la sección «cargas» (o sola con `solo cargas28`), contra el ETABS de prueba.

### Qué verificar en Windows

- Que las barras se arrastran, que el WebView2 se ajusta y que el ancho se recuerda al volver a abrir CadLink.
- Que «Hoja N de M» cambia al desplazarte, abajo de la vista previa y en su letrero.
- «SINCRONIZAR CON ETABS» con un modelo real: el nombre y los campos de la tabla «Shell Uniform Load Sets» en tu versión de ETABS, y que los valores queden en kgf/m².
- En Word, que la gráfica, el mapa y la nota queden en una hoja.
