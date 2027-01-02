using System.Globalization;

namespace CadLink.Diseno.Concreto.Columnas;

// ============================================================================
//  EL ARMADO LONGITUDINAL DE UNA COLUMNA: SECCIONES DE FÁBRICA
//
//  Rectangular con barras en el perímetro (esquinas e intermedias por cara), circular, T y L. Cada
//  fábrica da la SeccionArmada del análisis y además lo que piden los requisitos y el dibujo:
//    - las CARAS: las barras de cada cara recta en orden, de una esquina a la otra (para la
//      separación de 7.4.4.1.1, el soporte lateral de 14.7.3.4 y hx de 6.4.4.4.2.6, 7.4.4.2.4 y
//      8.4.5.2);
//    - los BRAZOS: los rectángulos que forman la sección (uno en la rectangular, dos en la T y la
//      L), con los que se revisa el confinamiento de cada brazo;
//    - el renglón de la tabla de secciones de CadLink.
//
//  Las barras se apoyan en el estribo: su centro queda a recubrimiento libre + diámetro del
//  estribo + db/2 de la cara, cada una con su propio diámetro. El catálogo es el mexicano (#3 a
//  #12), no el peruano.
//
//  Adaptado de motor/columnas/secciones.py (SeccionRectangular, SeccionT, SeccionL,
//  SeccionCircular) y motor/columnas/armado.py (las caras) de STRUCTURAL DESIGN (© 2026 Luis
//  Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la
//  NTC-Concreto 2023.
// ============================================================================

/// <summary>La forma de la columna.</summary>
public enum FormaDeColumna
{
    /// <summary>Rectangular o cuadrada.</summary>
    Rectangular,

    /// <summary>Circular.</summary>
    Circular,

    /// <summary>T: patín arriba y alma hacia abajo (sin girar).</summary>
    T,

    /// <summary>L: un brazo horizontal abajo y uno vertical a la izquierda (sin girar).</summary>
    L
}

/// <summary>Una cara recta del armado: los índices de sus barras en orden, de una esquina a la otra.</summary>
/// <param name="Barras">Índices en <see cref="SeccionArmada.Barras"/>.</param>
/// <param name="DimensionTransversal">
/// La dimensión de la columna en la dirección de la cara, cm: la que usa 7.4.4.1.1 para la
/// separación máxima (un tercio de ella).
/// </param>
public sealed record CaraDeArmado(IReadOnlyList<int> Barras, double DimensionTransversal);

/// <summary>Un rectángulo que forma parte de la sección (un brazo de una T o una L), cm.</summary>
/// <param name="X0">x mínima, cm.</param>
/// <param name="Y0">y mínima, cm.</param>
/// <param name="X1">x máxima, cm.</param>
/// <param name="Y1">y máxima, cm.</param>
public sealed record BrazoDeSeccion(double X0, double Y0, double X1, double Y1)
{
    /// <summary>Ancho en x, cm.</summary>
    public double Ancho => X1 - X0;

    /// <summary>Alto en y, cm.</summary>
    public double Alto => Y1 - Y0;

    /// <summary>¿El punto cae dentro (con tolerancia)?</summary>
    public bool Contiene(double x, double y, double tolerancia = 1e-6) =>
        x >= X0 - tolerancia && x <= X1 + tolerancia && y >= Y0 - tolerancia && y <= Y1 + tolerancia;

    /// <summary>El mismo rectángulo girado (múltiplos de 90°) alrededor del origen.</summary>
    public BrazoDeSeccion Girado(double grados)
    {
        var a = PoligonoDeConcreto.Giro(new PuntoXY(X0, Y0), grados);
        var b = PoligonoDeConcreto.Giro(new PuntoXY(X1, Y1), grados);
        return new BrazoDeSeccion(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }
}

/// <summary>
/// El armado longitudinal de una columna: la sección armada y lo que de ella necesitan los
/// requisitos, el diseño y el dibujo.
/// </summary>
public sealed class ArmadoDeColumna
{
    /// <summary>Crea el armado (lo usan las fábricas de <see cref="ArmadosDeColumna"/>).</summary>
    /// <param name="fijas">Las barras que quedan en las esquinas de los estribos principales: siempre tienen soporte lateral.</param>
    public ArmadoDeColumna(
        FormaDeColumna forma, SeccionArmada seccion, IReadOnlyList<VarillaCorrugada> varillas, double recubrimiento,
        VarillaCorrugada estribo, IReadOnlyList<CaraDeArmado> caras, IReadOnlyList<BrazoDeSeccion> brazos, IReadOnlyList<int> fijas)
    {
        Forma = forma;
        Seccion = seccion;
        Varillas = varillas;
        Recubrimiento = recubrimiento;
        Estribo = estribo;
        Caras = caras;
        Brazos = brazos;
        BarrasFijas = fijas;
    }

    /// <summary>
    /// Las barras que quedan en las esquinas de los estribos principales (las cuatro esquinas de la
    /// rectangular, las esquinas y los cruces de estribos de la T y la L; todas en la circular).
    /// </summary>
    public IReadOnlyList<int> BarrasFijas { get; }

    /// <summary>La forma.</summary>
    public FormaDeColumna Forma { get; }

    /// <summary>La sección armada del análisis.</summary>
    public SeccionArmada Seccion { get; }

    /// <summary>La varilla de cada barra, en el orden de <see cref="SeccionArmada.Barras"/>.</summary>
    public IReadOnlyList<VarillaCorrugada> Varillas { get; }

    /// <summary>Recubrimiento libre a la cara exterior del estribo, cm.</summary>
    public double Recubrimiento { get; }

    /// <summary>La varilla del estribo con que se colocaron las barras.</summary>
    public VarillaCorrugada Estribo { get; }

    /// <summary>Las caras rectas, con sus barras en orden (vacía en la circular).</summary>
    public IReadOnlyList<CaraDeArmado> Caras { get; }

    /// <summary>Los rectángulos que forman la sección (vacía en la circular).</summary>
    public IReadOnlyList<BrazoDeSeccion> Brazos { get; }

    /// <summary>Ancho total en x, cm (el diámetro en la circular).</summary>
    public double B => Seccion.Forma.AnchoX;

    /// <summary>Alto total en y, cm (el diámetro en la circular).</summary>
    public double H => Seccion.Forma.AltoY;

    /// <summary>La barra longitudinal más delgada.</summary>
    public VarillaCorrugada MasDelgada => Varillas.MinBy(v => v.Octavos) ?? Estribo;

    /// <summary>La barra longitudinal más gruesa.</summary>
    public VarillaCorrugada MasGruesa => Varillas.MaxBy(v => v.Octavos) ?? Estribo;

    /// <summary>Número de barras.</summary>
    public int NumeroDeBarras => Varillas.Count;

    /// <summary>Las varillas agrupadas como en el plano, de la más gruesa a la más delgada: «4#8 + 8#6».</summary>
    public string Descripcion => string.Join(" + ", Varillas.GroupBy(v => v.Octavos).OrderByDescending(g => g.Key)
        .Select(g => g.Count().ToString(CultureInfo.InvariantCulture) + g.First().Nombre));

    /// <summary>Para la rectangular: la varilla de las esquinas.</summary>
    public VarillaCorrugada? Esquina { get; init; }

    /// <summary>Para la rectangular: barras intermedias en CADA cara paralela a x (las de ancho b, arriba y abajo).</summary>
    public int IntermediasEnCaraX { get; init; }

    /// <summary>Para la rectangular: la varilla de las intermedias de las caras paralelas a x.</summary>
    public VarillaCorrugada? VarillaEnCaraX { get; init; }

    /// <summary>Para la rectangular: barras intermedias en CADA cara paralela a y (las de alto h, a los lados).</summary>
    public int IntermediasEnCaraY { get; init; }

    /// <summary>Para la rectangular: la varilla de las intermedias de las caras paralelas a y.</summary>
    public VarillaCorrugada? VarillaEnCaraY { get; init; }

    /// <summary>Lo que ocupa el núcleo: el área dentro de los paños exteriores del estribo, Ach, cm².</summary>
    public double AreaDelNucleo
    {
        get
        {
            var r = Recubrimiento;

            if (Forma == FormaDeColumna.Circular)
            {
                var dc = B - (2 * r);
                return Math.PI * dc * dc / 4;
            }

            // Cada brazo pierde el recubrimiento en sus caras exteriores; en las T y L se descuenta
            // el traslape de los dos núcleos en el encuentro.
            var nucleos = Brazos.Select(b => NucleoDe(b)).ToList();
            var area = nucleos.Sum(n => Math.Max(0, n.Ancho) * Math.Max(0, n.Alto));

            for (var i = 0; i < nucleos.Count; i++)
            {
                for (var j = i + 1; j < nucleos.Count; j++)
                {
                    var w = Math.Min(nucleos[i].X1, nucleos[j].X1) - Math.Max(nucleos[i].X0, nucleos[j].X0);
                    var h = Math.Min(nucleos[i].Y1, nucleos[j].Y1) - Math.Max(nucleos[i].Y0, nucleos[j].Y0);
                    area -= Math.Max(0, w) * Math.Max(0, h);
                }
            }

            return area;
        }
    }

    /// <summary>
    /// El núcleo de un brazo: el rectángulo dentro de los paños exteriores del estribo. Los lados
    /// del brazo que dan al otro brazo (en el encuentro de una T o una L) no son caras de la columna
    /// y no pierden recubrimiento.
    /// </summary>
    /// <remarks>
    /// Un lado pierde el recubrimiento si en alguna parte es cara de la columna: si medio centímetro
    /// afuera de su cuarto, su mitad o sus tres cuartos ya no hay concreto. Así cada brazo de una T o
    /// una L queda con el núcleo de su propio estribo cerrado, y la unión de los núcleos de los brazos
    /// es el núcleo de toda la sección (Ach).
    /// </remarks>
    public BrazoDeSeccion NucleoDe(BrazoDeSeccion brazo)
    {
        var r = Recubrimiento;
        var forma = Seccion.Forma;
        bool LibreVertical(double x) => new[] { 0.25, 0.5, 0.75 }.Any(f => !forma.Contiene(new PuntoXY(x, brazo.Y0 + (f * brazo.Alto))));
        bool LibreHorizontal(double y) => new[] { 0.25, 0.5, 0.75 }.Any(f => !forma.Contiene(new PuntoXY(brazo.X0 + (f * brazo.Ancho), y)));
        var izquierda = brazo.X0 + (LibreVertical(brazo.X0 - 0.5) ? r : 0);
        var derecha = brazo.X1 - (LibreVertical(brazo.X1 + 0.5) ? r : 0);
        var abajo = brazo.Y0 + (LibreHorizontal(brazo.Y0 - 0.5) ? r : 0);
        var arriba = brazo.Y1 - (LibreHorizontal(brazo.Y1 + 0.5) ? r : 0);
        return new BrazoDeSeccion(izquierda, abajo, derecha, arriba);
    }
}

/// <summary>Las secciones de columna de fábrica.</summary>
public static class ArmadosDeColumna
{
    /// <summary>El recubrimiento libre usual en columnas, al paño exterior del estribo, cm.</summary>
    public const double RecubrimientoUsual = 4.0;

    /// <summary>
    /// Una columna rectangular de b (en x) por h (en y) con una barra en cada esquina y barras
    /// intermedias repartidas en cada cara. El origen queda en el centro.
    /// </summary>
    /// <param name="b">Ancho en x, cm (la «Base» de la tabla de CadLink).</param>
    /// <param name="h">Alto en y, cm (la «Altura»).</param>
    /// <param name="esquina">La varilla de las cuatro esquinas.</param>
    /// <param name="intermediasX">Barras intermedias en cada una de las dos caras de ancho b (arriba y abajo).</param>
    /// <param name="varillaX">Su varilla; si no se da, la de las esquinas.</param>
    /// <param name="intermediasY">Barras intermedias en cada una de las dos caras de alto h (a los lados).</param>
    /// <param name="varillaY">Su varilla; si no se da, la de las esquinas.</param>
    /// <param name="concreto">El concreto.</param>
    /// <param name="acero">El acero.</param>
    /// <param name="recubrimiento">Recubrimiento libre al estribo, cm.</param>
    /// <param name="estribo">La varilla del estribo; si no se da, #3.</param>
    public static ArmadoDeColumna Rectangular(
        double b, double h, VarillaCorrugada esquina, int intermediasX, VarillaCorrugada? varillaX, int intermediasY,
        VarillaCorrugada? varillaY, MaterialConcreto concreto, MaterialAcero acero, double recubrimiento = RecubrimientoUsual,
        VarillaCorrugada? estribo = null)
    {
        estribo ??= CatalogoVarillas.Numero(3);
        var vx = varillaX ?? esquina;
        var vy = varillaY ?? esquina;
        var nx = Math.Max(0, intermediasX);
        var ny = Math.Max(0, intermediasY);
        double Inset(VarillaCorrugada v) => recubrimiento + estribo.DiametroCm + (v.DiametroCm / 2);

        var xe = (b / 2) - Inset(esquina);
        var ye = (h / 2) - Inset(esquina);
        var yx = (h / 2) - Inset(vx);
        var xy = (b / 2) - Inset(vy);
        var barras = new List<BarraDeSeccion>();
        var varillas = new List<VarillaCorrugada>();

        int Agregar(VarillaCorrugada v, double x, double y)
        {
            barras.Add(BarraDeSeccion.De(v, x, y));
            varillas.Add(v);
            return barras.Count - 1;
        }

        static double Reparto(double a, double z, int j, int n) => a + ((z - a) * (j + 1) / (n + 1));

        // En sentido antihorario desde la esquina inferior izquierda.
        var abajo = new List<int> { Agregar(esquina, -xe, -ye) };

        for (var j = 0; j < nx; j++)
        {
            abajo.Add(Agregar(vx, Reparto(-xe, xe, j, nx), -yx));
        }

        var derecha = new List<int> { Agregar(esquina, xe, -ye) };
        abajo.Add(derecha[0]);

        for (var j = 0; j < ny; j++)
        {
            derecha.Add(Agregar(vy, xy, Reparto(-ye, ye, j, ny)));
        }

        var arriba = new List<int> { Agregar(esquina, xe, ye) };
        derecha.Add(arriba[0]);

        for (var j = 0; j < nx; j++)
        {
            arriba.Add(Agregar(vx, Reparto(xe, -xe, j, nx), yx));
        }

        var izquierda = new List<int> { Agregar(esquina, -xe, ye) };
        arriba.Add(izquierda[0]);

        for (var j = 0; j < ny; j++)
        {
            izquierda.Add(Agregar(vy, -xy, Reparto(ye, -ye, j, ny)));
        }

        izquierda.Add(abajo[0]);

        var seccion = new SeccionArmada(SeccionDeConcreto.Rectangular(b, h), barras, concreto, acero);
        var caras = new[] { new CaraDeArmado(abajo, b), new CaraDeArmado(derecha, h), new CaraDeArmado(arriba, b), new CaraDeArmado(izquierda, h) };
        var esquinas = new[] { abajo[0], derecha[0], arriba[0], izquierda[0] };
        return new ArmadoDeColumna(FormaDeColumna.Rectangular, seccion, varillas, recubrimiento, estribo, caras,
            new[] { new BrazoDeSeccion(-b / 2, -h / 2, b / 2, h / 2) }, esquinas)
        {
            Esquina = esquina,
            IntermediasEnCaraX = nx,
            VarillaEnCaraX = nx > 0 ? vx : null,
            IntermediasEnCaraY = ny,
            VarillaEnCaraY = ny > 0 ? vy : null
        };
    }

    /// <summary>Una columna circular de diámetro d con n barras iguales repartidas en un círculo.</summary>
    /// <param name="d">Diámetro, cm.</param>
    /// <param name="barras">Número de barras.</param>
    /// <param name="varilla">La varilla.</param>
    /// <param name="concreto">El concreto.</param>
    /// <param name="acero">El acero.</param>
    /// <param name="zunchos">Refuerzo helicoidal según 14.7.4 (si no, estribos circulares).</param>
    /// <param name="recubrimiento">Recubrimiento libre al zuncho o estribo, cm.</param>
    /// <param name="estribo">La varilla del zuncho o estribo; si no se da, #3.</param>
    public static ArmadoDeColumna Circular(
        double d, int barras, VarillaCorrugada varilla, MaterialConcreto concreto, MaterialAcero acero, bool zunchos = false,
        double recubrimiento = RecubrimientoUsual, VarillaCorrugada? estribo = null)
    {
        estribo ??= CatalogoVarillas.Numero(3);
        var radio = (d / 2) - recubrimiento - estribo.DiametroCm - (varilla.DiametroCm / 2);
        var lista = Enumerable.Range(0, Math.Max(0, barras))
            .Select(k => BarraDeSeccion.De(varilla, radio * Math.Cos((2 * Math.PI * k / barras) + (Math.PI / 2)),
                radio * Math.Sin((2 * Math.PI * k / barras) + (Math.PI / 2))))
            .ToList();
        var seccion = new SeccionArmada(SeccionDeConcreto.Circular(d), lista, concreto, acero, zunchos);
        return new ArmadoDeColumna(FormaDeColumna.Circular, seccion, Enumerable.Repeat(varilla, lista.Count).ToList(),
            recubrimiento, estribo, Array.Empty<CaraDeArmado>(), Array.Empty<BrazoDeSeccion>(), Enumerable.Range(0, lista.Count).ToList())
        {
            Esquina = varilla
        };
    }

    /// <summary>
    /// Una columna T: patín de bf por tf arriba y alma de ancho bw hacia abajo, alto total h (sin
    /// girar). Lleva barras en las seis esquinas exteriores y en los cuatro cruces de los estribos de
    /// patín y alma, y barras intermedias de la misma varilla en cada tramo de cara que pase de
    /// <paramref name="separacionMaxima"/> entre centros.
    /// </summary>
    /// <param name="giro">0, 90, 180 o 270 grados, antihorario, alrededor del centro de la caja.</param>
    public static ArmadoDeColumna T(
        double bf, double h, double tf, double bw, VarillaCorrugada varilla, double separacionMaxima, MaterialConcreto concreto,
        MaterialAcero acero, double recubrimiento = RecubrimientoUsual, VarillaCorrugada? estribo = null, int giro = 0)
    {
        estribo ??= CatalogoVarillas.Numero(3);
        var i = recubrimiento + estribo.DiametroCm + (varilla.DiametroCm / 2);
        var yf = (h / 2) - tf;
        var contorno = new[]
        {
            new PuntoXY(-bw / 2, -h / 2), new PuntoXY(bw / 2, -h / 2), new PuntoXY(bw / 2, yf), new PuntoXY(bf / 2, yf),
            new PuntoXY(bf / 2, h / 2), new PuntoXY(-bf / 2, h / 2), new PuntoXY(-bf / 2, yf), new PuntoXY(-bw / 2, yf)
        };

        // La trayectoria de las barras fijas, en sentido antihorario.
        var clave = new[]
        {
            new PuntoXY(-(bw / 2) + i, -(h / 2) + i), new PuntoXY((bw / 2) - i, -(h / 2) + i), new PuntoXY((bw / 2) - i, yf + i),
            new PuntoXY((bf / 2) - i, yf + i), new PuntoXY((bf / 2) - i, (h / 2) - i), new PuntoXY((bw / 2) - i, (h / 2) - i),
            new PuntoXY(-(bw / 2) + i, (h / 2) - i), new PuntoXY(-(bf / 2) + i, (h / 2) - i), new PuntoXY(-(bf / 2) + i, yf + i),
            new PuntoXY(-(bw / 2) + i, yf + i)
        };

        var brazos = new[] { new BrazoDeSeccion(-bf / 2, yf, bf / 2, h / 2), new BrazoDeSeccion(-bw / 2, -h / 2, bw / 2, h / 2) };
        return PorTrayectoria(FormaDeColumna.T, contorno, clave, brazos, varilla, separacionMaxima, concreto, acero, recubrimiento, estribo, giro);
    }

    /// <summary>
    /// Una columna L: brazo horizontal de bx por ty abajo y brazo vertical de tx por by a la
    /// izquierda (sin girar). Lleva barras en las cuatro esquinas del encuentro y en las cuatro
    /// esquinas de los extremos, e intermedias de la misma varilla en cada tramo de cara que pase de
    /// <paramref name="separacionMaxima"/> entre centros.
    /// </summary>
    /// <param name="bx">Largo total en x, cm.</param>
    /// <param name="by">Largo total en y, cm.</param>
    /// <param name="tx">Espesor del brazo vertical (medido en x), cm.</param>
    /// <param name="ty">Espesor del brazo horizontal (medido en y), cm.</param>
    /// <param name="giro">0, 90, 180 o 270 grados, antihorario, alrededor del centro de la caja.</param>
    public static ArmadoDeColumna L(
        double bx, double by, double tx, double ty, VarillaCorrugada varilla, double separacionMaxima, MaterialConcreto concreto,
        MaterialAcero acero, double recubrimiento = RecubrimientoUsual, VarillaCorrugada? estribo = null, int giro = 0)
    {
        estribo ??= CatalogoVarillas.Numero(3);
        var i = recubrimiento + estribo.DiametroCm + (varilla.DiametroCm / 2);
        double x0 = -bx / 2, y0 = -by / 2;
        var contorno = new[]
        {
            new PuntoXY(x0, y0), new PuntoXY(bx / 2, y0), new PuntoXY(bx / 2, y0 + ty), new PuntoXY(x0 + tx, y0 + ty),
            new PuntoXY(x0 + tx, by / 2), new PuntoXY(x0, by / 2)
        };

        var clave = new[]
        {
            new PuntoXY(x0 + i, y0 + i), new PuntoXY(x0 + tx - i, y0 + i), new PuntoXY((bx / 2) - i, y0 + i),
            new PuntoXY((bx / 2) - i, y0 + ty - i), new PuntoXY(x0 + tx - i, y0 + ty - i), new PuntoXY(x0 + tx - i, (by / 2) - i),
            new PuntoXY(x0 + i, (by / 2) - i), new PuntoXY(x0 + i, y0 + ty - i)
        };

        var brazos = new[] { new BrazoDeSeccion(x0, y0, bx / 2, y0 + ty), new BrazoDeSeccion(x0, y0, x0 + tx, by / 2) };
        return PorTrayectoria(FormaDeColumna.L, contorno, clave, brazos, varilla, separacionMaxima, concreto, acero, recubrimiento, estribo, giro);
    }

    /// <summary>Arma las barras sobre una trayectoria cerrada de barras fijas, rellenando cada tramo.</summary>
    private static ArmadoDeColumna PorTrayectoria(
        FormaDeColumna forma, IReadOnlyList<PuntoXY> contorno, IReadOnlyList<PuntoXY> clave, IReadOnlyList<BrazoDeSeccion> brazos,
        VarillaCorrugada varilla, double separacionMaxima, MaterialConcreto concreto, MaterialAcero acero, double recubrimiento,
        VarillaCorrugada estribo, int giro)
    {
        var barras = new List<BarraDeSeccion>();
        var caras = new List<CaraDeArmado>();
        var poligono = new PoligonoDeConcreto(contorno);
        var enX = poligono.Proyecciones(1, 0);
        var enY = poligono.Proyecciones(0, 1);
        var anchoX = enX.Maxima - enX.Minima;
        var altoY = enY.Maxima - enY.Minima;
        var indiceDeClave = new int[clave.Count];

        for (var k = 0; k < clave.Count; k++)
        {
            indiceDeClave[k] = barras.Count;
            barras.Add(BarraDeSeccion.De(varilla, clave[k].X, clave[k].Y));
        }

        for (var k = 0; k < clave.Count; k++)
        {
            var a = clave[k];
            var z = clave[(k + 1) % clave.Count];
            var largo = Math.Sqrt(((z.X - a.X) * (z.X - a.X)) + ((z.Y - a.Y) * (z.Y - a.Y)));
            var n = separacionMaxima > 0 ? Math.Max(0, (int)Math.Ceiling((largo / separacionMaxima) - 1e-9) - 1) : 0;
            var cara = new List<int> { indiceDeClave[k] };

            for (var j = 0; j < n; j++)
            {
                var t = (j + 1.0) / (n + 1);
                cara.Add(barras.Count);
                barras.Add(BarraDeSeccion.De(varilla, a.X + (t * (z.X - a.X)), a.Y + (t * (z.Y - a.Y))));
            }

            cara.Add(indiceDeClave[(k + 1) % clave.Count]);
            var horizontal = Math.Abs(z.Y - a.Y) < Math.Abs(z.X - a.X);
            caras.Add(new CaraDeArmado(cara, horizontal ? anchoX : altoY));
        }

        var forma2 = new SeccionDeConcreto(new IFiguraDeConcreto[] { poligono });
        var giradas = barras;
        IReadOnlyList<BrazoDeSeccion> brazosGirados = brazos;

        if (giro % 360 != 0)
        {
            forma2 = forma2.Girada(giro);
            giradas = barras.Select(b => b.Girada(giro)).ToList();
            brazosGirados = brazos.Select(b => b.Girado(giro)).ToList();
        }

        var seccion = new SeccionArmada(forma2, giradas, concreto, acero);
        return new ArmadoDeColumna(forma, seccion, Enumerable.Repeat(varilla, giradas.Count).ToList(), recubrimiento, estribo, caras,
            brazosGirados, indiceDeClave)
        {
            Esquina = varilla
        };
    }
}
