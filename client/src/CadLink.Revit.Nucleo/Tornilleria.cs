using System.Globalization;

namespace CadLink.Revit.Nucleo;

// ============================================================================
//  LA TORNILLERIA: TORNILLOS, ANCLAS, RONDANAS Y TUERCAS
//
//  Las medidas que hacen falta para modelar un tornillo, un ancla o un redondo de contraflambeo
//  con su cabeza, su rondana y su tuerca, y las reglas para colocarlo, sin nada de Revit:
//
//    - la cabeza y la tuerca son hexagonales pesadas (ASTM A325 / A563), la rondana es la
//      F436; el tornillo comun (A307) se modela igual, la diferencia esta en el rotulo;
//    - el largo del tornillo es el agarre (lo que aprieta: el ala y lo que toca) mas lo que pide
//      la tabla 7-15 del manual AISC para la rondana, la tuerca y unos hilos de sobra, redondeado
//      al cuarto de pulgada de arriba, que es como se venden;
//    - la distancia minima del centro del barreno al borde es la de la tabla J3.4 del AISC 2016
//      (la misma que la NTC-Acero para bordes laminados o cortados con soplete), y la separacion
//      minima entre tornillos es de tres diametros (J3.3);
//    - el gramil de un ala de angulo es el usual de la tabla 1-7A del manual AISC (el mismo del
//      manual IMCA): 1 3/4" en un ala de 3", 2 1/2" en una de 4".
//
//  Todo en METROS, como el resto del nucleo. Las medidas de las tablas se escriben en pulgadas
//  porque asi vienen en las normas, y se pasan a metros al leerlas.
// ============================================================================

/// <summary>De que es lo que toca el ala de un angulo, o lo que atraviesa un tornillo.</summary>
public enum ClaseApoyo
{
    /// <summary>Nada, o algo que no se sabe que es.</summary>
    Nada,

    /// <summary>Acero (o aluminio): el tornillo lo atraviesa y lleva tuerca del otro lado.</summary>
    Acero,

    /// <summary>Concreto o mamposteria: lo que va es un ancla, con su tuerca del lado del angulo.</summary>
    Concreto,

    /// <summary>Madera: tambien se atraviesa, como el acero.</summary>
    Madera,

    /// <summary>Un tornillo de CadLink que ya esta puesto en ese mismo eje.</summary>
    Tornillo
}

/// <summary>Las medidas de un tornillo y de su cabeza, tuerca, rondana y ancla, en metros.</summary>
/// <param name="Nombre">El diametro como se dice en obra: «1/2"».</param>
/// <param name="EntreCarasM">La cabeza y la tuerca: de cara a cara del hexagono.</param>
/// <param name="SumarAlAgarreM">Lo que se suma al agarre para el largo: rondana, tuerca e hilos (AISC tabla 7-15).</param>
/// <param name="BordeMinimoM">Del centro del barreno al borde, como minimo (AISC tabla J3.4).</param>
/// <param name="EmpotreM">Lo usual que se mete un ancla de expansion de ese diametro en el concreto.</param>
public sealed record MedidasTornillo(
    double DiametroM, string Nombre,
    double EntreCarasM, double CabezaM, double TuercaM,
    double RondanaM, double RondanaEspesorM,
    double SumarAlAgarreM, double BordeMinimoM, double EmpotreM)
{
    /// <summary>De centro a esquina del hexagono: lo que ocupa la tuerca hacia el ala de al lado.</summary>
    public double RadioDeEsquinaM => EntreCarasM / Math.Sqrt(3);

    /// <summary>La separacion minima entre tornillos: tres diametros.</summary>
    public double SeparacionMinimaM => 3 * DiametroM;

    /// <summary>Lo que sobresale la punta de un redondo o un ancla despues de su tuerca.</summary>
    public double SobranteM => Math.Max(0.25 * Tornilleria.Pulgada, 0.5 * DiametroM);
}

/// <summary>Las partes de un tornillo, un ancla o un redondo.</summary>
/// <remarks>
/// <c>Biselada</c> es la rondana de un tensor que llega inclinado: un cilindro a lo largo del eje que
/// se corta con el plano de la cara donde se asienta, asi su cara de arriba queda a escuadra con el
/// tensor y la tuerca aprieta derecha.
/// </remarks>
public enum ParteDePerno { Vastago, Cabeza, Rondana, Tuerca, Biselada }

/// <summary>
/// Una pieza de un tornillo, de un ancla o de un redondo a lo largo de su eje: se apoya en
/// <see cref="Apoyo"/> y crece <see cref="Alto"/> hacia <see cref="Sale"/> (+1 o -1).
/// </summary>
/// <remarks>
/// Asi se dice de una vez donde va la pieza y hacia donde mira: la cabeza y la tuerca se apoyan en
/// una cara y crecen hacia fuera de ella. <see cref="Ancho"/> es el diametro del vastago o de la
/// rondana, o la medida entre caras de la cabeza y la tuerca.
/// </remarks>
public readonly record struct PiezaDePerno(ParteDePerno Parte, double Apoyo, double Alto, int Sale, double Ancho)
{
    public double Desde => Sale > 0 ? Apoyo : Apoyo - Alto;

    public double Hasta => Sale > 0 ? Apoyo + Alto : Apoyo;
}

/// <summary>Las medidas y las reglas de la tornilleria.</summary>
public static class Tornilleria
{
    public const double Pulgada = 0.0254;

    /// <summary>
    /// Las medidas por diametro, en pulgadas: diametro, entre caras de cabeza y tuerca, alto de la
    /// cabeza, alto de la tuerca, diametro y espesor de la rondana, lo que se suma al agarre, la
    /// distancia minima al borde y el empotre usual de un ancla.
    /// </summary>
    /// <remarks>
    /// De 1/2" a 1": cabeza y tuerca hexagonales pesadas (A325 y A563), rondana F436, «sumar al
    /// agarre» de la tabla 7-15 y borde de la J3.4 del AISC. El de 3/8" -que el A325 no tiene, pero
    /// si el redondo del contraflambeo y el tornillo comun- con la cabeza y la tuerca hexagonales
    /// normales y la rondana SAE. El empotre es el nominal de un ancla de expansion comun (3 1/4"
    /// la de 1/2"); se puede cambiar en el cuadro.
    /// </remarks>
    private static readonly (double D, double F, double H, double Ht, double Od, double Tr, double Sumar, double Borde, double Empotre)[] Tabla =
    {
        (3.0 / 8, 9.0 / 16, 1.0 / 4, 21.0 / 64, 13.0 / 16, 5.0 / 64, 5.0 / 8, 5.0 / 8, 2.5),
        (1.0 / 2, 7.0 / 8, 5.0 / 16, 31.0 / 64, 17.0 / 16, 5.0 / 32, 11.0 / 16, 3.0 / 4, 3.25),
        (5.0 / 8, 17.0 / 16, 25.0 / 64, 39.0 / 64, 21.0 / 16, 5.0 / 32, 7.0 / 8, 7.0 / 8, 4.0),
        (3.0 / 4, 5.0 / 4, 15.0 / 32, 47.0 / 64, 47.0 / 32, 5.0 / 32, 1.0, 1.0, 4.75),
        (7.0 / 8, 23.0 / 16, 35.0 / 64, 55.0 / 64, 7.0 / 4, 5.0 / 32, 9.0 / 8, 9.0 / 8, 5.5),
        (1.0, 13.0 / 8, 39.0 / 64, 63.0 / 64, 2.0, 5.0 / 32, 5.0 / 4, 5.0 / 4, 6.0),
    };

    /// <summary>
    /// El gramil usual de un ala de angulo, en pulgadas: ancho del ala y distancia del talon a la
    /// linea de tornillos (AISC tabla 1-7A, IMCA). Para un ala que no esta en la tabla se
    /// interpola entre sus vecinas.
    /// </summary>
    private static readonly (double Ala, double G)[] Gramiles =
    {
        (1.0, 5.0 / 8), (1.25, 3.0 / 4), (1.375, 7.0 / 8), (1.5, 7.0 / 8), (1.75, 1.0), (2.0, 9.0 / 8),
        (2.5, 11.0 / 8), (3.0, 7.0 / 4), (3.5, 2.0), (4.0, 2.5), (5.0, 3.0), (6.0, 3.5), (7.0, 4.0), (8.0, 4.5),
    };

    /// <summary>Los diametros que se ofrecen en los cuadros, de menor a mayor.</summary>
    public static IReadOnlyList<double> Diametros => Tabla.Select(t => t.D * Pulgada).ToList();

    /// <summary>El diametro que se propone en el cuadro: 1/2", el de los largueros y los clips.</summary>
    public const double DiametroPorOmisionM = Pulgada / 2;

    /// <summary>El diametro en pulgadas y en milimetros, para la lista del cuadro: «1/2" (12.7 mm)».</summary>
    public static string ConMilimetros(double diametroM) =>
        $"{Nombre(diametroM)} ({(diametroM * 1000).ToString("0.#", CultureInfo.InvariantCulture)} mm)";

    /// <summary>El diametro como se dice en obra: «1/2"», «5/8"», «1"».</summary>
    public static string Nombre(double diametroM) => TextoMedida.Pulgadas(diametroM * 100);

    /// <summary>
    /// Las medidas de ese diametro. Si no es uno de la tabla, las del mas cercano escaladas al
    /// diametro pedido: para modelar alcanza.
    /// </summary>
    public static MedidasTornillo Medidas(double diametroM)
    {
        var d = diametroM / Pulgada;
        var fila = Tabla.OrderBy(t => Math.Abs(t.D - d)).First();
        var k = Math.Abs(fila.D - d) < 1.0 / 64 || d <= 0 ? 1.0 : d / fila.D;
        double M(double pulgadas) => pulgadas * k * Pulgada;

        return new MedidasTornillo(
            diametroM > 0 ? diametroM : fila.D * Pulgada,
            Nombre(diametroM > 0 ? diametroM : fila.D * Pulgada),
            M(fila.F), M(fila.H), M(fila.Ht), M(fila.Od), M(fila.Tr), M(fila.Sumar), M(fila.Borde), M(fila.Empotre));
    }

    /// <summary>El gramil usual del ala: del talon (la esquina de fuera) a la linea de tornillos.</summary>
    public static double GramilUsual(double anchoAlaM)
    {
        var b = anchoAlaM / Pulgada;

        foreach (var (ala, g) in Gramiles)
        {
            // Los angulos de catalogo en milimetros son las mismas pulgadas: 76 mm es 3".
            if (Math.Abs(ala - b) <= 1.0 / 16)
            {
                return g * Pulgada;
            }
        }

        if (b < Gramiles[0].Ala)
        {
            return anchoAlaM / 2;
        }

        if (b > Gramiles[^1].Ala)
        {
            return (Gramiles[^1].G + ((b - Gramiles[^1].Ala) / 2)) * Pulgada;
        }

        for (var i = 1; i < Gramiles.Length; i++)
        {
            var (a0, g0) = Gramiles[i - 1];
            var (a1, g1) = Gramiles[i];

            if (b <= a1)
            {
                return (g0 + ((b - a0) / (a1 - a0) * (g1 - g0))) * Pulgada;
            }
        }

        return anchoAlaM / 2;
    }

    /// <summary>
    /// El largo comercial: al cuarto de pulgada de arriba hasta 6", y a la media pulgada de arriba
    /// despues; nunca menos de 1".
    /// </summary>
    public static double LargoComercial(double largoM)
    {
        var pulgadas = largoM / Pulgada;
        var paso = pulgadas <= 6 + 1e-6 ? 0.25 : 0.5;
        var redondo = Math.Ceiling((pulgadas / paso) - 1e-6) * paso;

        return Math.Max(1.0, redondo) * Pulgada;
    }

    /// <summary>
    /// El mayor diametro que admite el ala mas angosta de los angulos elegidos, sin pasar de 1/2":
    /// que del gramil al borde quede su distancia minima y que su tuerca no choque con el ala de al
    /// lado. Es lo que se propone en el cuadro; ahi se cambia.
    /// </summary>
    /// <param name="alas">Cada ala: su ancho y el espesor de la OTRA ala del angulo, que es donde choca la tuerca.</param>
    public static double Sugerido(IEnumerable<(double Ancho, double Otra)> alas)
    {
        var lista = alas.ToList();

        if (lista.Count == 0)
        {
            return DiametroPorOmisionM;
        }

        foreach (var d in Diametros.Where(x => x <= DiametroPorOmisionM + 1e-9).OrderByDescending(x => x))
        {
            var m = Medidas(d);

            if (lista.All(a => Problemas(a.Ancho, a.Otra, m).Count == 0))
            {
                return d;
            }
        }

        return Diametros[0];
    }

    /// <summary>
    /// Lo que no cumple un tornillo de esas medidas en un ala de ese ancho: que del gramil al borde
    /// no quede la distancia minima, o que su tuerca no quepa junto al ala de al lado. Vacio = cabe.
    /// </summary>
    /// <param name="espesorDeLaOtra">El espesor del ala de al lado: su cara de dentro esta a esa distancia del talon.</param>
    public static List<string> Problemas(double anchoM, double espesorDeLaOtra, MedidasTornillo m)
    {
        var res = new List<string>();
        var g = GramilUsual(anchoM);
        var borde = anchoM - g;

        if (borde < m.BordeMinimoM - 1e-6)
        {
            res.Add($"en un ala de {Mm(anchoM)} mm un tornillo de {m.Nombre} queda a {Mm(borde)} mm del borde y pide {Mm(m.BordeMinimoM)} mm");
        }

        if (g - espesorDeLaOtra < m.RadioDeEsquinaM - 1e-6)
        {
            res.Add($"en un ala de {Mm(anchoM)} mm la tuerca de un tornillo de {m.Nombre} choca con el ala de al lado");
        }

        return res;
    }

    /// <summary>
    /// De que es una pieza segun el nombre o la clase de sus materiales: concreto o mamposteria,
    /// acero o madera. El concreto manda: una losa con lamina lleva anclas, no tornillos.
    /// </summary>
    /// <remarks>
    /// Se buscan pedazos de palabra en español y en ingles, porque los materiales de las plantillas
    /// vienen en los dos idiomas y con su clase: «Concreto - Colado en sitio», «Concrete, Cast-in-Place»,
    /// «Metal - Steel 345 MPa», «Acero A36».
    /// </remarks>
    public static ClaseApoyo ClaseDeMaterial(IEnumerable<string?> nombres)
    {
        var textos = nombres.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.ToLowerInvariant()).ToList();

        bool Alguno(params string[] pedazos) => textos.Any(t => pedazos.Any(p => t.Contains(p, StringComparison.Ordinal)));

        if (Alguno("concret", "hormig", "mortero", "mortar", "grout", "cement", "masonry", "mampost", "fábrica", "fabrica",
                "tabique", "ladrill", "brick", "block", "bloque", "piedra", "stone", "cmu"))
        {
            return ClaseApoyo.Concreto;
        }

        if (Alguno("steel", "acero", "metal", "alumin", "hierro", "iron"))
        {
            return ClaseApoyo.Acero;
        }

        if (Alguno("wood", "madera", "timber", "lumber", "triplay", "plywood"))
        {
            return ClaseApoyo.Madera;
        }

        return ClaseApoyo.Nada;
    }

    /// <summary>
    /// ¿Dos tornillos van en el mismo eje? El segundo cae a menos de un radio de la linea del primero,
    /// en paralelo y dentro de su largo. Asi un par de angulos espalda con espalda -uno a cada lado del
    /// alma- lleva UN tornillo que atraviesa los dos, no dos encimados.
    /// </summary>
    /// <param name="p1">Un punto del eje del primero; <paramref name="d1"/> su direccion, unitaria.</param>
    /// <param name="desde1">De donde a donde va el primero a lo largo de su eje, desde <paramref name="p1"/>.</param>
    public static bool MismoEje(V3 p1, V3 d1, double desde1, double hasta1, V3 p2, V3 d2, double radio)
    {
        if (Math.Abs(d1.Unitario().Punto(d2.Unitario())) < 0.999)
        {
            return false;
        }

        var rel = p2 - p1;
        var a = rel.Punto(d1.Unitario());
        var fuera = (rel - (d1.Unitario() * a)).Largo;

        return fuera <= radio && a >= Math.Min(desde1, hasta1) - radio && a <= Math.Max(desde1, hasta1) + radio;
    }

    internal static string Mm(double m) => (m * 1000).ToString("0.#", CultureInfo.InvariantCulture);

    internal static string Cm(double m) => (m * 100).ToString("0.#", CultureInfo.InvariantCulture);
}
