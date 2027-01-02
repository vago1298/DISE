namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS IMAGENES PEGADAS EN LAS HOJAS QUE NO SALEN EN LA VISTA COMO APP
//
//  «Todo lo relacionado a tablas no lo pongas en CadLink, déjalo en Excel solamente» y «elimina la imagen
//  de México de ahí» (el usuario, ronda 10). En el libro de sismo hay imagenes pegadas que son textos o
//  tablas de la norma (los textos del MDOC sobre los espectros ER y EPR, el factor por redundancia, la
//  sobrerresistencia Ro, la tabla 1.11, la tabla del amortiguamiento por sistema estructural, las tablas
//  5.2 y 5.3 de la NTC 2023 en CONDICIONES DE IRREGULARIDAD, las diapositivas de un curso con el texto de
//  la norma) y una imagen chica del mapa de las zonas: en la vista como app se enciman y no ayudan a
//  capturar (el mapa interactivo del recuadro sismico ya dice la zona). En Excel y en la memoria siguen
//  igual: esta lista solo la usa AppDeHoja (DibujosEnVivo).
//
//  COMO SE RECONOCEN: por el libro (el principio del nombre del archivo, asi tambien la copia del proyecto,
//  «1. ANALISIS SISMICO DINAMICO (2).xlsm»), la hoja y el nombre de la forma en el dibujo de la hoja (el
//  que se ve en el panel de seleccion de Excel: «Imagen 9», «Grupo 5»). Se descartaron: el texto
//  alternativo (estas imagenes no traen), el tamaño (la captura de PRODISIS y el texto de la tabla 1.11
//  miden casi lo mismo) y la posicion (cambia si se mueve una columna). La prueba [25] revisa que cada
//  forma de la lista exista con ese nombre y sea la imagen que dice su descripcion (su archivo en
//  xl/media), para que un cambio del libro no la deje sin efecto sin avisar.
//
//  PARA AGREGAR O QUITAR una imagen: un renglon de la lista. «Apartado» no nulo: la imagen si sale, pero en
//  ese apartado de la app (la captura de PRODISIS, junto a los datos del sitio que salen de ella).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>
/// Una imagen pegada en una hoja que en la vista como app no sale (Apartado null) o sale en otro apartado.
/// «Libro»: el principio del nombre del archivo, sin la extension; «Nombre»: el de la forma en el dibujo.
/// </summary>
public sealed record ImagenDeLaApp(string Libro, string Hoja, string Nombre, string Que, string? Apartado = null, string? Medio = null);

public static class ImagenesDeLaApp
{
    private const string Sismo = "1. ANALISIS SISMICO DINAMICO";
    private const string ER = "ESPECTRO (ER) MOC 2015";
    private const string EPR = "ESPECTRO (EPR) MOC 2015";

    /// <summary>El apartado de los datos del sitio en las hojas de espectro (FormularioDeEspectro).</summary>
    public const string ApartadoDelSitio = "Sitio y suelo";

    /// <summary>La lista, por libro y hoja. «Medio»: el archivo de la imagen en el libro, para la prueba.</summary>
    public static readonly IReadOnlyList<ImagenDeLaApp> Todas = new[]
    {
        // ESPECTRO (ER) MOC 2015
        new ImagenDeLaApp(Sismo, ER, "Imagen 3", "el mapa chico de las zonas sísmicas (el recuadro sísmico trae el mapa interactivo)", null, "image3.png"),
        new ImagenDeLaApp(Sismo, ER, "Grupo 5", "el texto 3.3.1.4 del MDOC (factor por redundancia ρ)", null, "image4.png"),
        new ImagenDeLaApp(Sismo, ER, "Imagen 6", "la tabla SISTEMA ESTRUCTURAL del MDOC (amortiguamiento ζe)", null, "image6.png"),
        new ImagenDeLaApp(Sismo, ER, "Imagen 8", "el texto del MDOC sobre la sobrerresistencia Ro", null, "image7.png"),
        new ImagenDeLaApp(Sismo, ER, "Imagen 9", "el texto del MDOC sobre los espectros ER y EPR", null, "image8.png"),
        new ImagenDeLaApp(Sismo, ER, "Imagen 11", "la tabla 1.11 del MDOC (restricción de a0r, a0 y c)", null, "image9.png"),
        new ImagenDeLaApp(Sismo, ER, "Imagen 7", "el texto del MDOC sobre el espectro probabilista (ER y EPR)", null, "image10.png"),
        // La captura de PRODISIS tampoco sale (el usuario: «lo que no debe estar es la captura de pantalla de PRODISIS que viene del
        // Excel»): sus valores se capturan en «Respuesta en roca». En Excel y en la memoria sigue como hoy.
        new ImagenDeLaApp(Sismo, ER, "Imagen 10", "la captura de PRODISIS con los valores del sitio (a0r, c, Tr, zona)", null, "image11.png"),

        // ESPECTRO (EPR) MOC 2015 (el nombre de la hoja lleva un espacio al final: se compara sin el)
        new ImagenDeLaApp(Sismo, EPR, "Imagen 11", "el mapa chico de las zonas sísmicas", null, "image3.png"),
        new ImagenDeLaApp(Sismo, EPR, "Grupo 3", "el texto 3.3.1.4 del MDOC (factor por redundancia ρ)", null, "image4.png"),
        new ImagenDeLaApp(Sismo, EPR, "Imagen 6", "la tabla SISTEMA ESTRUCTURAL del MDOC (amortiguamiento ζe)", null, "image6.png"),
        new ImagenDeLaApp(Sismo, EPR, "Imagen 7", "el texto del MDOC sobre la sobrerresistencia Ro", null, "image7.png"),
        new ImagenDeLaApp(Sismo, EPR, "Imagen 9", "el texto del MDOC sobre los espectros ER y EPR", null, "image8.png"),
        new ImagenDeLaApp(Sismo, EPR, "Imagen 10", "la tabla 1.11 del MDOC (restricción de a0r, a0 y c)", null, "image9.png"),

        // MOMENTOS TORSIONANTES DINAMICO: la diapositiva con el texto de la norma (la ecuación de Mo sí sale).
        new ImagenDeLaApp(Sismo, "MOMENTOS TORSIONANTES DINAMICO", "Imagen 4", "la diapositiva «Momentos torsionantes» con el texto de la norma", null, "image12.png"),

        // CONDICIONES DE IRREGULARIDAD: las tablas 5.2 y 5.3 de la NTC 2023 (incisos, condiciones y corrección).
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 2", "la tabla de la NTC 2023 del inciso 5.2.1 (irregularidad por torsión)", null, "image15.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 3", "una tabla de la NTC 2023 de irregularidades en planta", null, "image16.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 4", "una tabla de la NTC 2023 de irregularidades en planta", null, "image17.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 5", "una tabla de la NTC 2023 de irregularidades en planta", null, "image18.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 6", "la tabla de la NTC 2023 del inciso 5.2.5 (discontinuidad en el diafragma)", null, "image19.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 7", "una tabla de la NTC 2023 de irregularidades en elevación", null, "image20.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 8", "una tabla de la NTC 2023 de irregularidades en elevación", null, "image21.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 9", "la tabla de la NTC 2023 del inciso 5.3.2 (reducción brusca de rigidez)", null, "image22.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 10", "una tabla de la NTC 2023 de irregularidades en elevación", null, "image23.png"),
        new ImagenDeLaApp(Sismo, "CONDICIONES DE IRREGULARIDAD", "Imagen 11", "la tabla de la NTC 2023 del inciso 5.3.3 (fuerte reducción de rigidez)", null, "image24.png"),

        // CÁLCULO DE TORSIÓN: la diapositiva con el texto y la tabla de la norma (las capturas de ETABS sí salen).
        new ImagenDeLaApp(Sismo, "CÁLCULO DE TORSIÓN", "Imagen 1", "la diapositiva «Análisis sísmico y efectos a considerar» con el texto y una tabla", null, "image25.png"),
    };

    private static bool EsDelLibro(ImagenDeLaApp x, string libro) =>
        Path.GetFileNameWithoutExtension(libro).StartsWith(x.Libro, StringComparison.OrdinalIgnoreCase);

    private static bool EsDeLaHoja(ImagenDeLaApp x, string hoja) => string.Equals(x.Hoja.Trim(), hoja.Trim(), StringComparison.Ordinal);

    /// <summary>Lo que dice la lista de una forma de una hoja, o null si no esta (sale como siempre).</summary>
    public static ImagenDeLaApp? De(string libro, string hoja, string nombre) =>
        Todas.FirstOrDefault(x => EsDelLibro(x, libro) && EsDeLaHoja(x, hoja) && string.Equals(x.Nombre, nombre.Trim(), StringComparison.Ordinal));

    /// <summary>Si la forma no sale en la vista como app.</summary>
    public static bool NoSale(string libro, string hoja, string nombre) => De(libro, hoja, nombre) is { Apartado: null };

    /// <summary>Las de una hoja (para la prueba y la documentacion).</summary>
    public static IEnumerable<ImagenDeLaApp> DeLaHoja(string libro, string hoja) => Todas.Where(x => EsDelLibro(x, libro) && EsDeLaHoja(x, hoja));
}
