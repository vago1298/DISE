# Memorias de cálculo y MDOC Viento en CadLink

CadLink tiene ahora dos pestañas más:

- **Memorias de cálculo**: arma la memoria con las hojas de cálculo de la empresa, la muestra mientras se trabaja en Excel y la exporta a Word (editable) y a Excel.
- **Viento (CFE 2020)**: el programa MDOC Viento 2020, el mismo de siempre, dentro de CadLink. Su reporte en Excel entra solo a la memoria abierta.

## Cómo se usa

1. **Nueva memoria**. Pide un nombre y una carpeta. La memoria es una carpeta:

   ```
   Casa Ramos\
     Casa Ramos.memoria.json   datos, capítulos y qué hojas salen
     hojas\                    COPIAS de las hojas de cálculo de esta obra
     viento\                   proyecto y reporte de MDOC Viento
     imagenes\                 plantas, renders, capturas de ETABS
   ```

   La memoria nueva trae los capítulos de la memoria modelo (Casa Thania Ramos), con su texto de introducción y sus especificaciones:
   1. Consideraciones de proyecto
   2. Análisis de la estructura
   3. Sistema de piso
   4. Diseño de elementos estructurales
   5. Cimentación
   6. Especificaciones

   Los datos del proyecto (nombre, ubicación, quién calculó, cédula, fecha...) se escriben una vez. Los textos los usan con campos como `{PROYECTO}` o `{UBICACION}`.

2. **Agregar hoja**. Elige una hoja de cálculo de la lista y pulsa «Agregar hoja». CadLink copia el libro a `hojas\` y crea su sección **al final de su capítulo**: la losa maciza en el 3, las trabes en el 4, la zapata corrida en el 5. La numeración (3.1, 4.2...) se recalcula sola. Un capítulo sin secciones no sale en el documento.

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

5. **Exportar Word**. Genera un `.docx` con la plantilla de la empresa (`Plantillas\plantilla-memoria.docx`, sacada de la memoria modelo). De la plantilla se toman los encabezados y pies con los logos, los estilos y los márgenes, y se arma lo siguiente:
   - portada con los datos;
   - índice de contenido e índice de figuras como campos de Word. Al abrir el archivo, Word pregunta si actualiza los campos: hay que decir que sí para que salgan los números de página;
   - cada capítulo en hoja nueva;
   - los cálculos de Excel como **tablas de Word con su formato**: fuentes, rellenos, bordes, celdas combinadas y anchos. No son imágenes, así que se pueden corregir en Word.

   Con «Plantilla de Word...» se puede usar otro `.docx`.

6. **Exportar Excel**. Copia todos los libros de la memoria, con sus fórmulas y sus macros, a la carpeta que se elija. Avisa si algún libro tiene cambios sin guardar en Excel.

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

Para regenerar la plantilla de Word desde otra memoria terminada, se pasan a la prueba los argumentos `plantilla RUTA.docx`.

`CadLink.App` sí usa un paquete de NuGet nuevo: `Microsoft.Web.WebView2`. `dotnet publish` lo baja la primera vez.

## Límites conocidos

- **Fórmulas sin resultado guardado.** El libro de TRABES se guardó con un programa que no es Excel, así que sus fórmulas no traen resultado. La memoria lo avisa en amarillo. Basta abrirlo con «Abrir en Excel»: los valores en vivo los traen al momento, y al guardarlo quedan en el archivo.
- **Gráficas e imágenes dentro de las hojas.** Las gráficas (como la de MODOS DE VIBRACION) y las imágenes pegadas en la hoja no se copian. Se agregan como figura: copia la gráfica en Excel, pégala en Paint, guárdala como PNG y súbela con «Agregar imágenes...».
- **Formato condicional.** No se aplica. Los «CUMPLE / NO CUMPLE» salen con el formato fijo de la celda, no con el color condicional.
- **Hojas muy anchas.** Una hoja que pasa del ancho de la página se reduce para que quepa, con un mínimo de letra de 4.5 pt. Si la hoja tiene columnas auxiliares a la derecha (TRABE llega hasta la BF), escribe el rango de la hoja que va impreso, por ejemplo `B2:R164`.
- **Hojas muy largas.** Se copian como máximo 1500 renglones visibles por hoja.
