namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  TEXTOS DE LA MEMORIA MODELO
//
//  Son los de la memoria de la Casa Thania Ramos, con los datos del proyecto cambiados por
//  campos ({PROYECTO}, {UBICACION}...) y los numeros propios de esa obra dejados como algo a
//  revisar. Se editan en el programa para cada memoria; esto es solo el punto de partida.
//
//  Marcas del texto: cada renglon es un parrafo; «# » subtitulo en negritas; «- » viñeta;
//  «> » parrafo centrado.
// ============================================================================

public static class TextosModelo
{
    public const string Introduccion =
@"MEMORIA DE CÁLCULO ESTRUCTURAL REALIZADA PARA LA OBTENCIÓN DE LOS PLANOS ESTRUCTURALES CON LOS QUE SE CONSTRUIRÁ EL PROYECTO {PROYECTO}, LOCALIZADO EN {UBICACION}.
> EDIFICIO CALCULADO: {PROYECTO}
> {CALCULO}
> {FECHA}
{CIUDAD}, {FECHA}
# ANTECEDENTES.
A través de {SOLICITANTE} se solicitó la realización de los cálculos estructurales y su representación gráfica del proyecto “{PROYECTO}”, ubicado en {UBICACION}. Para esto se proporcionó la información del proyecto arquitectónico realizado.
# DESCRIPCIÓN GENERAL.
Esta entrega consta de (describe la estructura: uso, número de niveles, área de construcción, altura y dimensiones en los ejes X y Y).
La estructuración principal fue a base de (sistema estructural). La cimentación es a base de (tipo de cimentación), de esta forma se tiene estabilidad de la estructura tanto para solicitaciones ante carga vertical como sísmicas.
Para la cimentación se consideró una capacidad de carga de (capacidad) ton/m², con un factor de seguridad de (FS), un peso volumétrico del material de (peso) ton/m³, zona sísmica (zona) y tipo de suelo (tipo).
# ESPECIFICACIÓN DE CARGAS BÁSICAS.
Las estructuras se analizaron utilizando la información contenida en el proyecto arquitectónico. Con el fin de obtener los planos de carga de los diferentes niveles, se definieron las especificaciones de cargas básicas de acuerdo con el reglamento vigente de construcciones.
# PARÁMETROS DE ANÁLISIS SÍSMICO.
- Estructura del “Grupo B”.
- Terreno tipo II.
- Zona sísmica C.
- Factor de comportamiento sísmico: Q = 2.
- Coeficiente de diseño: método dinámico.
- Máxima distorsión permisible de entrepiso: Dr = 0.0025H.
- Factores de carga: cargas permanentes 1.3 y 1.4; cargas accidentales 1.1.
# MATERIALES.
- Concreto para castillos y dalas: f´c = 200 kg/cm².
- Concreto para losas y zapatas: f´c = 250 kg/cm².
- Concreto para trabes: f´c = 250 kg/cm².
- Módulo de elasticidad del concreto: Ec = 14,000 √f´c.
- Acero de refuerzo: fy = 4,200 kg/cm².
- Peso volumétrico del mortero: γ = 2,000 kg/m³.
- Peso volumétrico del concreto: γ = 2,400 kg/m³.
- Peso volumétrico de la mampostería: γ = 1,700 kg/m³.
# NORMAS DE DISEÑO.
- Reglamento de Construcción y Seguridad Estructural para el Estado de Oaxaca.
- Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto.
- Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Mampostería.
- Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Acero.
- Normas Técnicas Complementarias para Diseño y Construcción de Cimentaciones.
- Manual de Diseño de Obras Civiles, Diseño por Sismo, CFE.
- Manual de Diseño de Obras Civiles, Diseño por Viento, CFE 2020.
# PROGRAMAS.
- Procesador de palabras para documentos.
- Programa de computadora para dibujo.
- Programa de computadora para análisis sísmico.
# DATOS DEL TERRENO.
- Capacidad de carga: (capacidad) ton/m².
- Profundidad de desplante mínima: (profundidad) m.
# ANÁLISIS ESTRUCTURAL.
Se realizó un análisis modelando la estructura con ayuda de software de ingeniería civil. Las deformaciones y fuerzas internas que resultaron se combinaron entre sí como lo especifican las Normas Técnicas Complementarias, y se combinaron con los efectos de fuerzas gravitacionales que marca el reglamento de construcciones vigente.
En este proceso se idealizaron mediante la discretización tanto losas como trabes y muros de carga. Se realizó el análisis estructural y diseño de estos ante cargas verticales y sísmicas, tomando en cuenta todos los elementos mecánicos que actúan sobre la estructura, tales como los efectos de flexión, fuerza axial, cortante y torsión.
# ANÁLISIS SÍSMICO.
Las fuerzas se evaluaron mediante un análisis dinámico en dos direcciones ortogonales.
Estas fuerzas sísmicas se comparan con el cortante estático basal mínimo según la revisión de análisis dinámico que se especifica en el Manual de Diseño de Obras Civiles, Diseño por Sismo de la CFE vigente.
Se realizó un análisis estructural para cada una de las condiciones básicas de carga: peso propio, carga muerta, carga viva máxima, carga viva instantánea, sismo en dirección X y sismo en dirección Y.
En el modelo analítico se verificó que el desplazamiento lateral total de la estructura y el desplazamiento relativo de los entrepisos (distorsión de entrepiso) se encuentren dentro de los límites de servicio reglamentarios.
# DISEÑO ESTRUCTURAL.
Las áreas de acero de refuerzo en trabes, losas y muros se obtuvieron con el método de carga última y sus respectivos factores de carga y reducción, tal como se indica en las Normas Técnicas Complementarias para Diseño y Construcción de Estructuras de Concreto para edificaciones del grupo B.
Se revisaron los requisitos reglamentarios para el diseño de vigas y losas macizas de acuerdo con su geometría y con la disposición del armado de refuerzo longitudinal y transversal.
> Atentamente
> {CALCULO}
> {CARGO}
> CED. PROF. {CEDULA}";

    public const string Sismo =
@"El análisis sísmico se realizó con el método dinámico modal espectral en dos direcciones ortogonales. Se revisaron las condiciones de regularidad, el espectro de diseño, los modos de vibrar, el cortante basal, los momentos torsionantes y los desplazamientos de servicio y de prevención de colapso.";

    public const string Especificaciones =
@"# GENERALES:
- Cualquier cambio en lo especificado deberá ser consultado con el director responsable de obra y/o corresponsable en seguridad estructural.
- Las resistencias del concreto y el mortero aquí indicadas son las que se presentan a la edad de 28 días.
- En caso de que haya diferencia entre medidas según escala y cotas, respétense estas últimas.
# CONCRETO:
- En plantillas y pisos: f´c = 100 kg/cm².
- En dalas, cadenas y castillos: f´c = 200 kg/cm².
- En zapatas y trabes: f´c = 250 kg/cm².
- Se utilizará un agregado máximo de ¾” debidamente graduado y limpio.
- En todos los elementos de concreto armado el recubrimiento mínimo será el diámetro del acero a utilizar.
- Curar durante un mínimo de 7 días manteniendo la superficie del concreto húmeda y protegida de altas temperaturas.
- La cimbra deberá estar limpia, nivelada, a plomo y con contraflechas si es necesario.
- La cimbra se quitará a los quince días de colada la losa y se apuntalará en el centro del claro quince días más.
- Recubrimientos mínimos libres: cimentación en contacto con el suelo 5 cm, con plantilla 3 cm; muros, trabes y losas 2 cm.
- Las contraflechas en losas serán L/360 al centro del claro y L/100 en volados.
# ACERO fy = 4200 kg/cm²:
- El acero a utilizar será de fy = 4,200 kg/cm².
- La separación mínima entre varillas será de 1.5 veces el diámetro del agregado máximo.
- La longitud de anclaje será la indicada en el cuadro de longitudes de anclaje correspondiente al diámetro del acero.
- La cama inferior del armado corresponde al claro corto y la superior al claro largo.
- No se traslapará más del 30% del acero de refuerzo en una misma sección.
- La longitud de traslape será de 40 diámetros; en escuadras será de 12 diámetros, salvo donde se indique otra medida.
- Las varillas de refuerzo se doblarán lentamente en frío para dar la forma que indique el proyecto.";
}
