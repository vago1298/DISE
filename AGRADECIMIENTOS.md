# Agradecimientos

## STRUCTURAL DESIGN, de Luis Maldonado de la Torre

El motor de diseño estructural de CadLink con las normas mexicanas (`client/src/CadLink.Diseno`), la
lectura de fuerzas de ETABS que lo alimenta (`client/src/CadLink.Etabs/FuerzasEtabs.cs`) y el
diagrama de interacción 3D de columnas y muros de concreto armado (`client/src/CadLink.Diseno/Graficos`
y la ventana `client/src/CadLink.App/VentanaDiagramaInteraccion.cs`) adaptan los algoritmos de
**STRUCTURAL DESIGN**, el programa de **Luis Maldonado de la Torre** (Universidad Nacional de
Ingeniería, Perú; [structural-tech.pe](https://structural-tech.pe/)):

<https://github.com/LuisMaldonado-py/structural-design>

STRUCTURAL DESIGN diseña concreto armado y albañilería confinada con las normas peruanas E.030, E.060
y E.070. De él se tomaron la organización del diseño y varios algoritmos: el detallado de vigas
continuas (corridos, bastones y puntos de corte), el análisis de secciones de cualquier forma para los
diagramas de interacción biaxial, el diseño de muros por paños, la revisión de muros de albañilería
por entrepiso, la revisión de zapatas por el método rígido, el diseño de losas por franjas y de
escaleras, la forma de leer de ETABS las fuerzas de todo el modelo en una sola llamada y de armar
las vigas continuas a partir de las barras, la regla con que se distingue por su geometría una viga de
una columna o de un contraviento (la usan los botones de vigas de acero de CadLink cuando ETABS no da
la orientación de diseño de una barra), y el diagrama de interacción en 3D (la superficie de
diseño coloreada por la carga axial, los puntos de demanda de cada combinación y, al lado, el
contorno Mx–My a la Pu de la combinación elegida). Lo que el original llama «placas», en CadLink son
muros de concreto armado.

**Las hojas de cálculo.** Lo que el usuario diseña a mano con ese motor también está en las hojas de
cálculo de CadLink, como libros de Excel con fórmulas y el aspecto de las hojas de la empresa
(`client/src/CadLink.App/Plantillas/Hojas`, los libros «... - NTC 2023.xlsx»): COLUMNAS DE CONCRETO,
MUROS DE CONCRETO ARMADO, TRABES DUCTILES, LOSA EN UNA DIRECCION, ZAPATA AISLADA, ZAPATA COMBINADA y
CIMIENTO DE PIEDRA. Los escriben los scripts de `tools/hojas_ntc` y cada libro dice en su segundo
renglón, que sale en la memoria: «Algoritmos adaptados de STRUCTURAL DESIGN (Luis Maldonado de la
Torre, licencia MIT; ver AGRADECIMIENTOS.md)». Los de columnas y muros llevan dentro el diagrama de
interacción 3D. LOSA EN DOS DIRECCIONES sigue al mismo motor, pero su método de coeficientes (tabla 3.4.2.1) se
escribió desde cero con la NTC-Concreto 2023 (el original analizaba las losas por elementos finitos), y así lo dice
su hoja.

**Los colores.** Las gráficas de esas hojas y la vista de las hojas de cálculo en CadLink usan la
paleta de STRUCTURAL DESIGN (`desktop_app/src/index.css`) en el tema claro y en el oscuro: la
resistencia de diseño en gris pizarra (`--sb-phi`), los momentos en azul y rojo (`--sb-mpos-stroke`,
`--sb-mneg-stroke`), la piedra y el terreno (`--sb-piedra`, `--sb-terreno`), y el fondo, los bordes,
el texto y el azul marino de la barra de título. La ventana de CadLink también: sus temas claro y oscuro
(`Tema.cs`) toman del original el fondo (`--sb-app`), las superficies (`--sb-bg`), las tarjetas
(`--sb-panel`), los bordes, el texto, los resaltes y el azul de marca (`--sb-brand`). Como en STRUCTURAL
DESIGN, el papel (Excel y la memoria) lleva siempre los colores del tema claro.

**El dibujo del refuerzo de los muros.** En la vista de las hojas de muros (Rev. Muros: DATOS y sus
hojas CS; MUROS DE CONCRETO ARMADO: MURO), el alzado, los cortes y las plantas del refuerzo siguen a
los de STRUCTURAL DESIGN (`AlzadoMuro.tsx`, `AlzadoEstribos.tsx`, `MuroView.tsx`, `cotasSeccion.tsx`,
`lib/piezasTransversales.ts`, `lib/piezasMuro.ts`, `lib/mallaHorizontalMuro.ts` y
`lib/planoAlbanileria.ts`): las cotas con sus marcas a 45°, las llamadas, los estribos encadenados y
las grapas con sus ganchos, el aparejo de la mampostería con su dentado, y sus colores. Las medidas,
los ganchos y los anclajes son los de las NTC-Mampostería y NTC-Concreto 2023; la malla
electrosoldada con su aplanado de mortero se dibujó desde cero, porque el original no la tiene.

**El dibujo del armado de las trabes.** En la vista de la hoja TRABE (TRABES DE CONCRETO) y en la
memoria, el alzado entre paños y los cortes siguen al detallado de vigas de STRUCTURAL DESIGN
(`DetalladoView.tsx`, `lib/planoVigaElevacion.ts`): la escala vertical del alzado, los muñones de los
apoyos con su rotura, las corridas en rojo y los bastones en azul con sus cotas desde el paño, los
estribos en gris con su rótulo en verde, las marcas de los cortes y las secciones con las corridas
como anillos, los bastones rellenos y sus rótulos «Sup.: / Inf.:». Las longitudes, los estribos y los
ganchos son los de la hoja y de las NTC-Concreto 2023.

**Las cuentas son las de las normas mexicanas.** Todas las fórmulas, factores, límites y tablas
salen de las NTC 2023 de la Ciudad de México (NTC-Concreto, NTC-Mampostería, NTC-Sismo y
NTC-Cimentaciones), con su inciso citado en el código. De las normas peruanas no se conservó
ninguna constante, y los errores encontrados en la revisión del programa original no se portaron.

**La vista 3D del modelo.** La vista 3D del visor del modelo de ETABS
(`client/src/CadLink.Memorias/Vista3D/Motor/vista3d.js`, que abre CadLink en un WebView2) adapta el motor
gráfico 3D de STRUCTURAL DESIGN (`desktop_app/src/lib/escena3d.ts`, `components/views/Vista3D.tsx` y
`components/views/ViewCube.tsx`): la cámara ortográfica con la vista inicial de ETABS, el encuadre, el
suelo grillado, las paletas clara y oscura, la luz, las piezas extruidas con sus aristas, el dibujo bajo
demanda y el cubo de vistas con su brújula. La geometría de cada pieza (su sección, su giro y su punto de
inserción) es la de CadLink.

Cada archivo que adapta código del programa original lo dice en su encabezado:

```
//  Adaptado de motor/<archivo>.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md).
```

(los del diagrama de interacción 3D citan `desktop_app/src/components/views/graficosComunes.tsx`;
los scripts de `tools/hojas_ntc` lo dicen en su encabezado y en la hoja).

Gracias a su autor por publicar su trabajo con licencia libre.

### Su licencia

STRUCTURAL DESIGN se publica con la licencia MIT. Permite usar, copiar, modificar, publicar,
distribuir, sublicenciar y vender el programa con una condición: que el aviso de copyright y el
texto de la licencia acompañen a todas las copias o partes sustanciales. CadLink la cumple así:

- este archivo, en la raíz del repositorio;
- `client/src/CadLink.Diseno/LICENCIA-STRUCTURAL-DESIGN.txt`, que se copia junto a la DLL y entra
  en el instalador con todo lo publicado;
- la aplicación lo muestra completo en **Ayuda → Agradecimientos**, y lo resume en **Ayuda → Acerca
  de** (el texto vive en `CadLink.Diseno.Creditos`);
- `tools/validar.py` comprueba que los tres textos de la licencia sean idénticos al original.

El texto de la licencia, sin cambios:

```
MIT License

Copyright (c) 2026 Luis Maldonado de la Torre

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## three.js

La vista 3D del modelo dibuja con **three.js** r169 y sus `OrbitControls`
(<https://threejs.org>, <https://github.com/mrdoob/three.js>), los mismos que usa STRUCTURAL DESIGN.
Van sin cambios dentro de `CadLink.Memorias` (`client/src/CadLink.Memorias/Vista3D/Motor`) y dentro de
la página de la vista, que lleva también su licencia como comentario. three.js se publica con la
licencia MIT; su texto, sin cambios, está en `client/src/CadLink.Memorias/Vista3D/Motor/LICENCIA-THREEJS.txt`:

```
The MIT License

Copyright © 2010-2024 three.js authors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

Gracias a sus autores.
