namespace CadLink.Diseno;

/// <summary>
/// Los créditos del diseño con las NTC: de dónde salen los algoritmos y la licencia que lo permite.
/// </summary>
/// <remarks>
/// <para>
/// Los algoritmos de CadLink.Diseno se adaptaron de STRUCTURAL DESIGN, el programa de Luis
/// Maldonado de la Torre para las normas peruanas. Su licencia MIT permite usarlo, modificarlo y
/// venderlo con una sola condición: que el aviso de copyright y el texto de la licencia acompañen a
/// todas las copias. Por eso el texto completo está aquí, se muestra en «Ayuda → Agradecimientos»
/// de la aplicación, viaja junto a la DLL (LICENCIA-STRUCTURAL-DESIGN.txt) y está en
/// AGRADECIMIENTOS.md, en la raíz del repositorio.
/// </para>
/// <para>
/// <c>tools/validar.py</c> comprueba que la licencia de aquí sea, letra por letra, la del archivo, y
/// que este siga en el proyecto y en el menú.
/// </para>
/// </remarks>
public static class Creditos
{
    /// <summary>El programa del que se adaptaron los algoritmos.</summary>
    public const string ProgramaOriginal = "STRUCTURAL DESIGN";

    public const string AutorOriginal = "Luis Maldonado de la Torre";

    public const string RepositorioOriginal = "https://github.com/LuisMaldonado-py/structural-design";

    /// <summary>Lo que se dice en «Acerca de»: una línea.</summary>
    public const string Resumen =
        "El diseño con las NTC 2023, sus hojas de cálculo, el diagrama de interacción 3D y los dibujos del refuerzo de " +
        "los muros y del armado de las trabes adaptan los algoritmos y los colores de STRUCTURAL DESIGN, de Luis Maldonado de la Torre (licencia MIT). " +
        "Ver Ayuda → Agradecimientos.";

    /// <summary>
    /// La licencia MIT del programa original, tal cual: así lo pide la propia licencia.
    /// </summary>
    public const string LicenciaOriginal =
        "MIT License\n" +
        "\n" +
        "Copyright (c) 2026 Luis Maldonado de la Torre\n" +
        "\n" +
        "Permission is hereby granted, free of charge, to any person obtaining a copy\n" +
        "of this software and associated documentation files (the \"Software\"), to deal\n" +
        "in the Software without restriction, including without limitation the rights\n" +
        "to use, copy, modify, merge, publish, distribute, sublicense, and/or sell\n" +
        "copies of the Software, and to permit persons to whom the Software is\n" +
        "furnished to do so, subject to the following conditions:\n" +
        "\n" +
        "The above copyright notice and this permission notice shall be included in all\n" +
        "copies or substantial portions of the Software.\n" +
        "\n" +
        "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR\n" +
        "IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,\n" +
        "FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE\n" +
        "AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER\n" +
        "LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,\n" +
        "OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE\n" +
        "SOFTWARE.\n";

    /// <summary>El texto de «Ayuda → Agradecimientos».</summary>
    public static string TextoCompleto =>
        "Agradecimientos\n" +
        "\n" +
        "El diseño de vigas, columnas, muros de concreto armado, mampostería confinada, cimentación, losas y " +
        "escaleras con las NTC 2023 de la Ciudad de México, el diagrama de interacción 3D de columnas y muros " +
        "de concreto armado, el dibujo del refuerzo de los muros en la vista de las hojas (varillas, estribos, " +
        "grapas y cotas), el del armado de las trabes en la vista de la hoja y en la memoria (alzado y cortes), y las hojas de cálculo «... - NTC 2023» (columnas, muros de concreto armado, " +
        "trabes dúctiles, losa en una dirección, zapata aislada, zapata combinada y cimiento de piedra) adaptan " +
        "los algoritmos del programa STRUCTURAL DESIGN, de Luis Maldonado de la Torre (Universidad Nacional " +
        "de Ingeniería, Perú), escrito para las normas peruanas E.030, E.060 y E.070:\n" +
        RepositorioOriginal + "\n" +
        "\n" +
        "Las fórmulas, factores y límites son los de las NTC-Concreto, NTC-Mampostería, NTC-Sismo y " +
        "NTC-Cimentaciones 2023; de las normas peruanas no se conservó ninguna constante. Los colores de las " +
        "gráficas, de la vista de las hojas y de la ventana de CadLink, en el tema claro y en el oscuro, son los de " +
        "STRUCTURAL DESIGN. " +
        "Gracias a su autor por publicar su trabajo con licencia libre.\n" +
        "\n" +
        "Su licencia, que se reproduce sin cambios como ella misma lo pide:\n" +
        "\n" +
        LicenciaOriginal;
}
