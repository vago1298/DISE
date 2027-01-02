namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  LA FORMA DE UNA SECCIÓN DE CONCRETO: POLÍGONOS, CÍRCULOS Y HUECOS
//
//  Es la geometría que necesita el análisis de secciones por compatibilidad de deformaciones
//  (NTC-Concreto 2023, 3.6.1): el área y el centroide de la parte de la sección que queda dentro
//  del bloque equivalente de compresión, para cualquier inclinación del eje neutro.
//
//  POR QUÉ ASÍ
//    - El programa original recortaba con shapely. Aquí no hay paquetes, y no hace falta: el
//      bloque de compresión es un semiplano (todo lo que está a menos de a = β1·c de la fibra más
//      comprimida), y recortar un polígono simple —convexo o cóncavo— contra UN semiplano es el
//      algoritmo de Sutherland–Hodgman con una sola arista de corte. En un polígono cóncavo (una
//      T, una L, una C) el resultado puede traer «puentes» de ancho cero sobre la recta de corte
//      que unen los pedazos separados; el área y los momentos de área se calculan con la fórmula
//      del polígono (de Gauss), en la que esos puentes se recorren de ida y de vuelta y no suman
//      nada. Así el área y el centroide salen exactos sin separar los pedazos.
//    - El círculo va aparte, con la fórmula cerrada del segmento circular: aproximarlo con un
//      polígono deja errores pequeños pero visibles en las pruebas hechas a mano.
//    - Una sección puede tener varias piezas llenas (un muro compuesto) y huecos (una columna
//      hueca, un ducto): el área comprimida es la de las piezas menos la de los huecos.
//
//  Las medidas van en cm; el origen y la orientación de los ejes los pone quien arma la sección.
//
//  Adaptado de motor/columnas/geometria.py y de _area_recortada en motor/columnas/interaccion.py
//  de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md).
//  Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Un punto del plano de la sección, en cm.</summary>
/// <param name="X">Abscisa, cm.</param>
/// <param name="Y">Ordenada, cm.</param>
public readonly record struct PuntoXY(double X, double Y);

/// <summary>Un área con su centroide: lo que queda de una figura al recortarla.</summary>
/// <param name="Area">Área, cm². Cero si no quedó nada.</param>
/// <param name="X">Abscisa del centroide, cm.</param>
/// <param name="Y">Ordenada del centroide, cm.</param>
public readonly record struct AreaConCentroide(double Area, double X, double Y)
{
    /// <summary>Nada.</summary>
    public static AreaConCentroide Vacia => new(0, 0, 0);
}

/// <summary>
/// Los momentos de inercia de un área respecto de dos ejes paralelos a x y a y que pasan por un
/// punto: Ixx = ∫(y − y0)² dA, Iyy = ∫(x − x0)² dA, Ixy = ∫(x − x0)(y − y0) dA, en cm⁴.
/// </summary>
/// <param name="Ixx">Respecto del eje paralelo a x (el de la flexión Mx), cm⁴.</param>
/// <param name="Iyy">Respecto del eje paralelo a y (el de la flexión My), cm⁴.</param>
/// <param name="Ixy">Producto de inercia, cm⁴.</param>
public readonly record struct MomentosDeInercia(double Ixx, double Iyy, double Ixy);

/// <summary>
/// Una figura llena de concreto (o un hueco) de la sección: lo que el análisis le pregunta.
/// </summary>
public interface IFiguraDeConcreto
{
    /// <summary>Área, cm².</summary>
    double Area { get; }

    /// <summary>Centroide, cm.</summary>
    PuntoXY Centroide { get; }

    /// <summary>Momentos de inercia respecto de ejes paralelos a x y a y por <paramref name="respectoDe"/>.</summary>
    MomentosDeInercia Inercias(PuntoXY respectoDe);

    /// <summary>La menor y la mayor proyección u·p de los puntos de la figura, con u = (ux, uy) unitario.</summary>
    (double Minima, double Maxima) Proyecciones(double ux, double uy);

    /// <summary>El área y el centroide de la parte de la figura con u·p ≥ <paramref name="limite"/>.</summary>
    AreaConCentroide Recorte(double ux, double uy, double limite);

    /// <summary>
    /// La longitud dentro de la figura de la recta que pasa por <paramref name="punto"/> con dirección
    /// u = (ux, uy) unitaria, cm. En figuras cóncavas suma los tramos.
    /// </summary>
    double Cuerda(PuntoXY punto, double ux, double uy);

    /// <summary>¿El punto cae dentro de la figura?</summary>
    bool Contiene(PuntoXY punto);

    /// <summary>La misma figura girada <paramref name="grados"/> (antihorario) alrededor del origen.</summary>
    IFiguraDeConcreto Girada(double grados);
}

/// <summary>Un polígono simple (convexo o cóncavo) de concreto.</summary>
public sealed class PoligonoDeConcreto : IFiguraDeConcreto
{
    /// <summary>
    /// Crea el polígono con sus vértices en orden (cualquier sentido; se guarda antihorario). No se
    /// repite el primer vértice al final; si viene repetido, se quita.
    /// </summary>
    public PoligonoDeConcreto(IEnumerable<PuntoXY> vertices)
    {
        var v = vertices.ToList();

        if (v.Count > 1 && Iguales(v[0], v[^1]))
        {
            v.RemoveAt(v.Count - 1);
        }

        if (v.Count < 3)
        {
            throw new ArgumentException("Un polígono necesita al menos tres vértices.", nameof(vertices));
        }

        var (a2, sx, sy) = Gauss(v);

        if (Math.Abs(a2) < 1e-12)
        {
            throw new ArgumentException("El polígono no tiene área.", nameof(vertices));
        }

        if (a2 < 0)
        {
            v.Reverse();
            (a2, sx, sy) = Gauss(v);
        }

        Vertices = v;
        Area = a2 / 2;
        Centroide = new PuntoXY(sx / (3 * a2), sy / (3 * a2));
    }

    /// <summary>Los vértices, en sentido antihorario.</summary>
    public IReadOnlyList<PuntoXY> Vertices { get; }

    /// <inheritdoc/>
    public double Area { get; }

    /// <inheritdoc/>
    public PuntoXY Centroide { get; }

    /// <summary>El rectángulo de esquinas (x0, y0) y (x1, y1), lados paralelos a los ejes.</summary>
    public static PoligonoDeConcreto Rectangulo(double x0, double y0, double x1, double y1) =>
        new(new[] { new PuntoXY(x0, y0), new PuntoXY(x1, y0), new PuntoXY(x1, y1), new PuntoXY(x0, y1) });

    /// <summary>Un rectángulo de b (en x) por h (en y) centrado en el origen.</summary>
    public static PoligonoDeConcreto Rectangular(double b, double h) => Rectangulo(-b / 2, -h / 2, b / 2, h / 2);

    /// <inheritdoc/>
    public MomentosDeInercia Inercias(PuntoXY respectoDe)
    {
        // Fórmulas de un polígono antihorario con los vértices referidos a (x0, y0).
        double ixx = 0, iyy = 0, ixy = 0;
        var n = Vertices.Count;

        for (var i = 0; i < n; i++)
        {
            var p = Vertices[i];
            var q = Vertices[(i + 1) % n];
            double x1 = p.X - respectoDe.X, y1 = p.Y - respectoDe.Y, x2 = q.X - respectoDe.X, y2 = q.Y - respectoDe.Y;
            var cruz = (x1 * y2) - (x2 * y1);
            ixx += cruz * ((y1 * y1) + (y1 * y2) + (y2 * y2));
            iyy += cruz * ((x1 * x1) + (x1 * x2) + (x2 * x2));
            ixy += cruz * ((x1 * y2) + (2 * x1 * y1) + (2 * x2 * y2) + (x2 * y1));
        }

        return new MomentosDeInercia(ixx / 12, iyy / 12, ixy / 24);
    }

    /// <inheritdoc/>
    public (double Minima, double Maxima) Proyecciones(double ux, double uy)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;

        foreach (var p in Vertices)
        {
            var s = (p.X * ux) + (p.Y * uy);
            min = Math.Min(min, s);
            max = Math.Max(max, s);
        }

        return (min, max);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Sutherland–Hodgman contra el semiplano u·p ≥ límite: se recorren las aristas, se conservan
    /// los vértices de adentro y se agrega el cruce cada vez que una arista atraviesa la recta.
    /// </remarks>
    public AreaConCentroide Recorte(double ux, double uy, double limite)
    {
        var n = Vertices.Count;
        var dentro = new List<PuntoXY>(n + 4);

        for (var i = 0; i < n; i++)
        {
            var p = Vertices[i];
            var q = Vertices[(i + 1) % n];
            var sp = (p.X * ux) + (p.Y * uy) - limite;
            var sq = (q.X * ux) + (q.Y * uy) - limite;

            if (sp >= 0)
            {
                dentro.Add(p);
            }

            if ((sp >= 0) != (sq >= 0))
            {
                var t = sp / (sp - sq);
                dentro.Add(new PuntoXY(p.X + (t * (q.X - p.X)), p.Y + (t * (q.Y - p.Y))));
            }
        }

        if (dentro.Count < 3)
        {
            return AreaConCentroide.Vacia;
        }

        var (a2, sx, sy) = Gauss(dentro);
        return a2 <= 1e-12 ? AreaConCentroide.Vacia : new AreaConCentroide(a2 / 2, sx / (3 * a2), sy / (3 * a2));
    }

    /// <inheritdoc/>
    public double Cuerda(PuntoXY punto, double ux, double uy)
    {
        // Parámetros t de los cruces de la recta p + t·u con las aristas; los tramos de adentro
        // quedan entre cruces consecutivos (pares e impares). Cada vértice se asigna a un lado de la
        // recta con la misma regla (los que caen sobre ella cuentan como «abajo»), para que una recta
        // que pasa justo por un vértice no cuente el cruce dos veces.
        var cruces = new List<double>();
        var n = Vertices.Count;

        for (var i = 0; i < n; i++)
        {
            var p = Vertices[i];
            var q = Vertices[(i + 1) % n];
            var dp = (ux * (p.Y - punto.Y)) - (uy * (p.X - punto.X));
            var dq = (ux * (q.Y - punto.Y)) - (uy * (q.X - punto.X));

            if ((dp > 0) == (dq > 0))
            {
                continue;
            }

            var f = dp / (dp - dq);
            var x = p.X + (f * (q.X - p.X));
            var y = p.Y + (f * (q.Y - p.Y));
            cruces.Add(((x - punto.X) * ux) + ((y - punto.Y) * uy));
        }

        cruces.Sort();
        var total = 0.0;

        for (var i = 0; i + 1 < cruces.Count; i += 2)
        {
            total += cruces[i + 1] - cruces[i];
        }

        return total;
    }

    /// <inheritdoc/>
    /// <remarks>Regla del número de cruces de un rayo horizontal.</remarks>
    public bool Contiene(PuntoXY punto)
    {
        var dentro = false;
        var n = Vertices.Count;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            var a = Vertices[i];
            var b = Vertices[j];

            if ((a.Y > punto.Y) != (b.Y > punto.Y)
                && punto.X < ((b.X - a.X) * (punto.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                dentro = !dentro;
            }
        }

        return dentro;
    }

    /// <inheritdoc/>
    public IFiguraDeConcreto Girada(double grados) => new PoligonoDeConcreto(Vertices.Select(p => Giro(p, grados)));

    /// <summary>El mismo polígono trasladado.</summary>
    public PoligonoDeConcreto Trasladado(double dx, double dy) =>
        new(Vertices.Select(p => new PuntoXY(p.X + dx, p.Y + dy)));

    /// <summary>Un punto girado alrededor del origen; los giros de 90° salen exactos.</summary>
    public static PuntoXY Giro(PuntoXY p, double grados)
    {
        var r = grados * Math.PI / 180;
        var c = Math.Round(Math.Cos(r), 12);
        var s = Math.Round(Math.Sin(r), 12);
        return new PuntoXY((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
    }

    /// <summary>El doble del área con signo y los dobles momentos de área de un polígono (fórmula de Gauss).</summary>
    private static (double A2, double Sx, double Sy) Gauss(IReadOnlyList<PuntoXY> v)
    {
        double a2 = 0, sx = 0, sy = 0;
        var n = v.Count;

        for (var i = 0; i < n; i++)
        {
            var p = v[i];
            var q = v[(i + 1) % n];
            var cruz = (p.X * q.Y) - (q.X * p.Y);
            a2 += cruz;
            sx += (p.X + q.X) * cruz;
            sy += (p.Y + q.Y) * cruz;
        }

        return (a2, sx, sy);
    }

    private static bool Iguales(PuntoXY a, PuntoXY b) => Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9;
}

/// <summary>Un círculo de concreto, con las fórmulas cerradas del segmento circular.</summary>
public sealed class CirculoDeConcreto : IFiguraDeConcreto
{
    /// <summary>Crea el círculo.</summary>
    /// <param name="centro">Centro, cm.</param>
    /// <param name="radio">Radio, cm.</param>
    public CirculoDeConcreto(PuntoXY centro, double radio)
    {
        if (radio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(radio), radio, "El radio debe ser positivo.");
        }

        Centro = centro;
        Radio = radio;
    }

    /// <summary>Centro, cm.</summary>
    public PuntoXY Centro { get; }

    /// <summary>Radio, cm.</summary>
    public double Radio { get; }

    /// <inheritdoc/>
    public double Area => Math.PI * Radio * Radio;

    /// <inheritdoc/>
    public PuntoXY Centroide => Centro;

    /// <inheritdoc/>
    public MomentosDeInercia Inercias(PuntoXY respectoDe)
    {
        var i0 = Math.PI * Math.Pow(Radio, 4) / 4;
        var dx = Centro.X - respectoDe.X;
        var dy = Centro.Y - respectoDe.Y;
        return new MomentosDeInercia(i0 + (Area * dy * dy), i0 + (Area * dx * dx), Area * dx * dy);
    }

    /// <inheritdoc/>
    public (double Minima, double Maxima) Proyecciones(double ux, double uy)
    {
        var s = (Centro.X * ux) + (Centro.Y * uy);
        return (s - Radio, s + Radio);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Segmento de flecha f = (u·centro + R) − límite y semiángulo α = arccos((R − f)/R):
    /// A = R²(α − sen α·cos α) y su centroide a 2R³sen³α/(3A) del centro, en la dirección u.
    /// </remarks>
    public AreaConCentroide Recorte(double ux, double uy, double limite)
    {
        var f = (Centro.X * ux) + (Centro.Y * uy) + Radio - limite;

        if (f <= 0)
        {
            return AreaConCentroide.Vacia;
        }

        if (f >= 2 * Radio)
        {
            return new AreaConCentroide(Area, Centro.X, Centro.Y);
        }

        var alfa = Math.Acos(Math.Clamp((Radio - f) / Radio, -1.0, 1.0));
        var sen = Math.Sin(alfa);
        var area = Radio * Radio * (alfa - (sen * Math.Cos(alfa)));

        if (area <= 1e-12)
        {
            return AreaConCentroide.Vacia;
        }

        var brazo = 2 * Math.Pow(Radio, 3) * Math.Pow(sen, 3) / (3 * area);
        return new AreaConCentroide(area, Centro.X + (brazo * ux), Centro.Y + (brazo * uy));
    }

    /// <inheritdoc/>
    public double Cuerda(PuntoXY punto, double ux, double uy)
    {
        var wx = Centro.X - punto.X;
        var wy = Centro.Y - punto.Y;
        var distancia = Math.Abs((ux * wy) - (uy * wx));
        return distancia >= Radio ? 0.0 : 2 * Math.Sqrt((Radio * Radio) - (distancia * distancia));
    }

    /// <inheritdoc/>
    public bool Contiene(PuntoXY punto)
    {
        var dx = punto.X - Centro.X;
        var dy = punto.Y - Centro.Y;
        return (dx * dx) + (dy * dy) < Radio * Radio;
    }

    /// <inheritdoc/>
    public IFiguraDeConcreto Girada(double grados) => new CirculoDeConcreto(PoligonoDeConcreto.Giro(Centro, grados), Radio);
}

/// <summary>
/// La forma de concreto de una sección: una o varias piezas llenas, que no se traslapan, menos
/// sus huecos. Es lo que el análisis de secciones recorta con el bloque de compresión.
/// </summary>
public sealed class SeccionDeConcreto
{
    /// <summary>Crea la forma.</summary>
    /// <param name="llenos">Las piezas de concreto; no deben traslaparse entre sí.</param>
    /// <param name="huecos">Los huecos, cada uno dentro de una pieza.</param>
    public SeccionDeConcreto(IEnumerable<IFiguraDeConcreto> llenos, IEnumerable<IFiguraDeConcreto>? huecos = null)
    {
        Llenos = llenos.ToList();
        Huecos = (huecos ?? Enumerable.Empty<IFiguraDeConcreto>()).ToList();

        if (Llenos.Count == 0)
        {
            throw new ArgumentException("La sección necesita al menos una pieza de concreto.", nameof(llenos));
        }

        var area = Llenos.Sum(f => f.Area) - Huecos.Sum(f => f.Area);

        if (area <= 1e-9)
        {
            throw new ArgumentException("Los huecos no pueden ocupar toda la sección.", nameof(huecos));
        }

        Area = area;
        var x = (Llenos.Sum(f => f.Area * f.Centroide.X) - Huecos.Sum(f => f.Area * f.Centroide.X)) / area;
        var y = (Llenos.Sum(f => f.Area * f.Centroide.Y) - Huecos.Sum(f => f.Area * f.Centroide.Y)) / area;
        Centroide = new PuntoXY(x, y);

        var (xmin, xmax) = Proyecciones(1, 0);
        var (ymin, ymax) = Proyecciones(0, 1);
        AnchoX = xmax - xmin;
        AltoY = ymax - ymin;
        Caja = (xmin, ymin, xmax, ymax);
    }

    /// <summary>Las piezas llenas.</summary>
    public IReadOnlyList<IFiguraDeConcreto> Llenos { get; }

    /// <summary>Los huecos.</summary>
    public IReadOnlyList<IFiguraDeConcreto> Huecos { get; }

    /// <summary>Área bruta, Ag, cm² (sin descontar las barras).</summary>
    public double Area { get; }

    /// <summary>Centroide de la sección bruta, cm.</summary>
    public PuntoXY Centroide { get; }

    /// <summary>Ancho total en x (de la caja que la contiene), cm.</summary>
    public double AnchoX { get; }

    /// <summary>Alto total en y (de la caja que la contiene), cm.</summary>
    public double AltoY { get; }

    /// <summary>La caja que la contiene: (x mínima, y mínima, x máxima, y máxima), cm.</summary>
    public (double X0, double Y0, double X1, double Y1) Caja { get; }

    /// <summary>¿Es una sola pieza circular, sin huecos?</summary>
    public bool EsCircular => Llenos.Count == 1 && Huecos.Count == 0 && Llenos[0] is CirculoDeConcreto;

    /// <summary>
    /// ¿Es un solo rectángulo con los lados paralelos a x y a y, sin huecos? Es la condición de la
    /// fórmula de Bresler (5.4.1.1: «para secciones cuadradas o rectangulares»).
    /// </summary>
    public bool EsRectangular =>
        Llenos.Count == 1 && Huecos.Count == 0 && Llenos[0] is PoligonoDeConcreto p && p.Vertices.Count == 4
        && Math.Abs(p.Area - (AnchoX * AltoY)) <= 1e-9 * Math.Max(1.0, p.Area);

    /// <summary>Los momentos de inercia centroidales de la sección bruta, cm⁴.</summary>
    public MomentosDeInercia InerciasCentroidales => Inercias(Centroide);

    /// <summary>Momentos de inercia respecto de ejes paralelos a x y a y por un punto, cm⁴.</summary>
    public MomentosDeInercia Inercias(PuntoXY respectoDe)
    {
        double ixx = 0, iyy = 0, ixy = 0;

        foreach (var f in Llenos)
        {
            var i = f.Inercias(respectoDe);
            ixx += i.Ixx;
            iyy += i.Iyy;
            ixy += i.Ixy;
        }

        foreach (var f in Huecos)
        {
            var i = f.Inercias(respectoDe);
            ixx -= i.Ixx;
            iyy -= i.Iyy;
            ixy -= i.Ixy;
        }

        return new MomentosDeInercia(ixx, iyy, ixy);
    }

    /// <summary>La menor y la mayor proyección u·p de la sección (de sus piezas llenas).</summary>
    public (double Minima, double Maxima) Proyecciones(double ux, double uy)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;

        foreach (var f in Llenos)
        {
            var (a, b) = f.Proyecciones(ux, uy);
            min = Math.Min(min, a);
            max = Math.Max(max, b);
        }

        return (min, max);
    }

    /// <summary>El peralte de la sección medido en la dirección u: la mayor menos la menor proyección, cm.</summary>
    public double Peralte(double ux, double uy)
    {
        var (min, max) = Proyecciones(ux, uy);
        return max - min;
    }

    /// <summary>El área y el centroide de la parte de la sección con u·p ≥ <paramref name="limite"/> (piezas menos huecos).</summary>
    public AreaConCentroide Recorte(double ux, double uy, double limite)
    {
        double a = 0, sx = 0, sy = 0;

        foreach (var f in Llenos)
        {
            var r = f.Recorte(ux, uy, limite);
            a += r.Area;
            sx += r.Area * r.X;
            sy += r.Area * r.Y;
        }

        foreach (var f in Huecos)
        {
            var r = f.Recorte(ux, uy, limite);
            a -= r.Area;
            sx -= r.Area * r.X;
            sy -= r.Area * r.Y;
        }

        return a <= 1e-12 ? AreaConCentroide.Vacia : new AreaConCentroide(a, sx / a, sy / a);
    }

    /// <summary>
    /// La longitud de concreto sobre la recta que pasa por <paramref name="punto"/> con dirección
    /// u = (ux, uy), cm: piezas menos huecos.
    /// </summary>
    public double Cuerda(PuntoXY punto, double ux, double uy) =>
        Llenos.Sum(f => f.Cuerda(punto, ux, uy)) - Huecos.Sum(f => f.Cuerda(punto, ux, uy));

    /// <summary>¿El punto cae dentro del concreto (en una pieza y fuera de los huecos)?</summary>
    public bool Contiene(PuntoXY punto) => Llenos.Any(f => f.Contiene(punto)) && !Huecos.Any(f => f.Contiene(punto));

    /// <summary>
    /// La menor dimensión transversal medida sobre una recta que pasa por el centroide (8.4.2.1), la
    /// dimensión perpendicular a ella (8.4.2.2) y el ángulo de la menor, en grados. Se barre cada
    /// medio grado.
    /// </summary>
    /// <remarks>
    /// En un rectángulo da los dos lados; en un círculo, el diámetro dos veces. En una L muy
    /// delgada el centroide puede caer fuera del concreto: entonces se suman los tramos de concreto
    /// que corta la recta, que es la única lectura posible de «medida a lo largo de una línea recta
    /// que pase por el centroide».
    /// </remarks>
    public (double Menor, double Perpendicular, double Angulo) DimensionesPorElCentroide()
    {
        double menor = double.PositiveInfinity, angulo = 0;

        for (var i = 0; i < 360; i++)
        {
            var t = i * 0.5 * Math.PI / 180;
            var l = Cuerda(Centroide, Math.Cos(t), Math.Sin(t));

            if (l < menor - 1e-9)
            {
                menor = l;
                angulo = i * 0.5;
            }
        }

        var tp = (angulo + 90) * Math.PI / 180;
        return (menor, Cuerda(Centroide, Math.Cos(tp), Math.Sin(tp)), angulo);
    }

    /// <summary>La misma sección girada <paramref name="grados"/> alrededor del origen.</summary>
    public SeccionDeConcreto Girada(double grados) =>
        new(Llenos.Select(f => f.Girada(grados)), Huecos.Select(f => f.Girada(grados)));

    /// <summary>Una sección rectangular de b (en x) por h (en y), centrada en el origen.</summary>
    public static SeccionDeConcreto Rectangular(double b, double h) => new(new[] { PoligonoDeConcreto.Rectangular(b, h) });

    /// <summary>Una sección circular de diámetro d, centrada en el origen.</summary>
    public static SeccionDeConcreto Circular(double d) => new(new IFiguraDeConcreto[] { new CirculoDeConcreto(new PuntoXY(0, 0), d / 2) });
}
