namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  CORTANTE EN DOS DIRECCIONES (PUNZONAMIENTO) EN ZAPATAS (NTC-Concreto 2023, 5.6, 6.7.4.4 y 9.4.9)
//
//  LA SECCIÓN CRÍTICA (5.6.3.1.1, 9.4.9.3.1). A d/2 de la cara del elemento que carga la zapata
//  —la columna, o el dado si lo hay—, con d el promedio de los peraltes efectivos de las dos
//  direcciones (5.6.1.7). Se toma el perímetro de la columna REAL: si está girada, el rectángulo
//  girado desplazado d/2, no su caja envolvente (la revisión del programa original señaló que
//  usar la caja no es conservador). Una columna circular se toma como el cuadrado de la misma
//  área (9.4.9.3.2 y 5.6.3.1.3). El perímetro se recorta con los bordes de la zapata: en una de
//  lindero quedan tres lados y en una de esquina dos (αs = 30 y 20). Como la norma pide el
//  perímetro bo mínimo, en columnas alineadas con la zapata también se prueban las secciones que
//  van hasta el borde cercano cuando la columna está cerca de él (la sección a d/2 queda a no
//  más de d/2 del borde), y gobierna la peor. Ese umbral es un criterio de este módulo: la norma
//  solo dice que la sección esté a d/2 y tenga el bo mínimo.
//
//  EL ESFUERZO DE DISEÑO (6.7.4.4.2). vu = Vu/(bo·d) más el esfuerzo de γv·Msc, que varía
//  linealmente alrededor del centroide de la sección crítica:
//
//      γf = 1/(1 + (2/3)√(b1/b2))  (ec. 6.7.4.2.2.2)       γv = 1 − γf  (ec. 6.7.4.4.2.3)
//
//  con b1 la dimensión de la sección crítica en la dirección del momento. Vu y Msc salen del
//  cuerpo libre dentro de la sección crítica (9.4.9.2, 9.4.7.6): la carga y los momentos de la
//  columna menos la reacción neta del suelo dentro de ella (la presión menos el peso de la zapata
//  y del relleno), con los momentos llevados al centroide de la sección crítica. Por eso una
//  columna de lindero transfiere, además de su momento, Vu por su excentricidad respecto al
//  centroide. El esfuerzo se reparte con los momentos de inercia polares Jx, Jy y el producto Jxy
//  de los lados (el Jc de la fig. C6.7.4.4 generalizado), así que sirve para secciones de borde,
//  de esquina y giradas. Si Msc no pasa de 0.2·Vu·d, vu = Vu/(bo·d) (ec. 6.7.4.4.2.2).
//
//  LA RESISTENCIA (tabla 5.6.2.1.1, en kg/cm²). La menor de
//      FR·1.0·λs·λ·√f'c,   FR·0.50(1 + 2/β)·λs·λ·√f'c,   FR·0.27(2 + αs·d/bo)·λs·λ·√f'c
//  con FR = 0.75 (tabla 3.8.2.1.b) y 0.65 si la combinación incluye sismo (tabla 3.8.2.1.d), λs el
//  factor de tamaño de la ec. 5.5.3.2.1.b (que 9.3.1.6 permite despreciar en cimentaciones
//  apoyadas longitudinalmente en el terreno), β el cociente del lado largo al corto de la columna
//  y αs = 40, 30 o 20.
//
//  El programa original usaba vc de la E.060 (0.53(1 + 2/β), 0.27(αs·d/bo + 2) y 1.06, con
//  φ = 0.85) y λs del ACI 318-19 como opción; aquí todo es de la NTC 2023.
//
//  Adaptado de motor/cimentacion/verificacion.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>Un lado de la sección crítica, en planta (cm).</summary>
public readonly record struct LadoCritico(PuntoEnPlanta Inicio, PuntoEnPlanta Fin)
{
    /// <summary>Longitud del lado, cm.</summary>
    public double Longitud => Math.Sqrt(((Fin.X - Inicio.X) * (Fin.X - Inicio.X)) + ((Fin.Y - Inicio.Y) * (Fin.Y - Inicio.Y)));
}

/// <summary>
/// Una sección crítica de cortante en dos direcciones: sus lados, la región que encierra (para
/// integrar la reacción dentro) y las propiedades de su área de cortante.
/// </summary>
public sealed class SeccionCriticaDeCortante
{
    internal SeccionCriticaDeCortante(List<PuntoEnPlanta> region, List<LadoCritico> lados, double d, double angulo, string descripcion)
    {
        Region = region;
        Lados = lados;
        D = d;
        Angulo = angulo;
        Descripcion = descripcion;
        Bo = lados.Sum(l => l.Longitud);

        double a = 0, sx = 0, sy = 0;

        foreach (var l in lados)
        {
            var area = l.Longitud * d;
            a += area;
            sx += area * (l.Inicio.X + l.Fin.X) / 2;
            sy += area * (l.Inicio.Y + l.Fin.Y) / 2;
        }

        Area = a;
        Xg = a > 0 ? sx / a : 0;
        Yg = a > 0 ? sy / a : 0;

        // Extensiones en los ejes locales del elemento (para b1 y b2 de γf).
        var u = lados.SelectMany(l => new[] { l.Inicio, l.Fin }).Select(p => Local(p)).ToList();
        AnchoLocal1 = u.Count > 0 ? u.Max(p => p.U) - u.Min(p => p.U) : 0;
        AnchoLocal2 = u.Count > 0 ? u.Max(p => p.W) - u.Min(p => p.W) : 0;

        double juu = 0, jww = 0, juw = 0;

        foreach (var l in lados)
        {
            var p1 = Local(l.Inicio);
            var p2 = Local(l.Fin);
            var largo = l.Longitud;

            if (largo < 1e-12)
            {
                continue;
            }

            var lu = p2.U - p1.U;
            var lw = p2.W - p1.W;
            var um = (p1.U + p2.U) / 2;
            var wm = (p1.W + p2.W) / 2;

            // ∫u² dA del lado más la flexión propia de las caras paralelas al momento (los términos
            // d³ del Jc de la fig. C6.7.4.4).
            juu += (d * largo * ((um * um) + (lu * lu / 12))) + (d * d * d / 12 * lu * lu / largo);
            jww += (d * largo * ((wm * wm) + (lw * lw / 12))) + (d * d * d / 12 * lw * lw / largo);
            juw += d * largo * ((um * wm) + (lu * lw / 12));
        }

        Juu = juu;
        Jww = jww;
        Juw = juw;
        NumeroDeLados = lados.Count;
    }

    /// <summary>La región que encierra la sección crítica (dentro de la zapata), polígono antihorario.</summary>
    public IReadOnlyList<PuntoEnPlanta> Region { get; }

    /// <summary>Los lados que forman la sección crítica (los que no caen en el borde de la zapata).</summary>
    public IReadOnlyList<LadoCritico> Lados { get; }

    /// <summary>Peralte efectivo promedio, cm (5.6.1.7).</summary>
    public double D { get; }

    /// <summary>El giro del elemento respecto al eje x, radianes: sus ejes locales.</summary>
    public double Angulo { get; }

    /// <summary>Qué sección es: «a d/2 de la columna», «hasta el borde −x»…</summary>
    public string Descripcion { get; }

    /// <summary>bo, el perímetro de la sección crítica, cm.</summary>
    public double Bo { get; }

    /// <summary>bo·d, cm².</summary>
    public double Area { get; }

    /// <summary>Centroide del área de cortante, cm.</summary>
    public double Xg { get; }

    /// <summary>Centroide del área de cortante, cm.</summary>
    public double Yg { get; }

    /// <summary>Extensión de la sección crítica en el eje local 1 del elemento, cm.</summary>
    public double AnchoLocal1 { get; }

    /// <summary>Extensión en el eje local 2, cm.</summary>
    public double AnchoLocal2 { get; }

    /// <summary>∫u² dA alrededor del centroide en ejes locales, cm⁴.</summary>
    public double Juu { get; }

    /// <summary>∫w² dA, cm⁴.</summary>
    public double Jww { get; }

    /// <summary>∫u·w dA, cm⁴.</summary>
    public double Juw { get; }

    /// <summary>Cuántos lados tiene: 4 interior, 3 de borde, 2 de esquina.</summary>
    public int NumeroDeLados { get; }

    /// <summary>αs de la tabla 5.6.2.1.1: 40 interior, 30 de borde, 20 de esquina.</summary>
    public double AlfaS => NumeroDeLados >= 4 ? 40 : NumeroDeLados == 3 ? 30 : 20;

    /// <summary>Un punto en los ejes locales (u, w) del elemento con origen en el centroide.</summary>
    internal (double U, double W) Local(PuntoEnPlanta p)
    {
        var c = Math.Cos(Angulo);
        var s = Math.Sin(Angulo);
        var dx = p.X - Xg;
        var dy = p.Y - Yg;
        return ((dx * c) + (dy * s), (-dx * s) + (dy * c));
    }
}

/// <summary>El elemento que carga la zapata, en planta: su contorno convexo, su giro y su forma.</summary>
/// <param name="Contorno">El contorno en planta, antihorario, en coordenadas de la zapata (cm).</param>
/// <param name="Angulo">El giro de sus ejes locales respecto a x, radianes.</param>
/// <param name="LadoLargo">Lado largo, cm (para β).</param>
/// <param name="LadoCorto">Lado corto, cm.</param>
/// <param name="AlineadoConLaZapata">Sus lados son paralelos a los de la zapata (se prueban las secciones hasta el borde).</param>
public sealed record HuellaDeApoyo(IReadOnlyList<PuntoEnPlanta> Contorno, double Angulo, double LadoLargo, double LadoCorto, bool AlineadoConLaZapata)
{
    /// <summary>β = lado largo/lado corto (tabla 5.6.2.1.1).</summary>
    public double Beta => LadoCorto > 0 ? LadoLargo / LadoCorto : 1;
}

/// <summary>La revisión de cortante en dos direcciones de un elemento en una combinación.</summary>
public sealed record RevisionDePunzonamiento
{
    /// <summary>La combinación.</summary>
    public required string Combinacion { get; init; }

    /// <summary>La sección crítica revisada.</summary>
    public required SeccionCriticaDeCortante Seccion { get; init; }

    /// <summary>Vu, la fuerza cortante neta en la sección crítica, kg.</summary>
    public double Vu { get; init; }

    /// <summary>Msc alrededor del eje local 2 (varía a lo largo del eje 1), kg-cm.</summary>
    public double MomentoLocal1 { get; init; }

    /// <summary>Msc que varía a lo largo del eje 2, kg-cm.</summary>
    public double MomentoLocal2 { get; init; }

    /// <summary>γv para el momento que varía a lo largo del eje 1.</summary>
    public double GammaV1 { get; init; }

    /// <summary>γv para el momento que varía a lo largo del eje 2.</summary>
    public double GammaV2 { get; init; }

    /// <summary>vuv = Vu/(bo·d), kg/cm².</summary>
    public double EsfuerzoDirecto { get; init; }

    /// <summary>vu máximo en la sección crítica, kg/cm².</summary>
    public double EsfuerzoMaximo { get; init; }

    /// <summary>vcR de la tabla 5.6.2.1.1, kg/cm².</summary>
    public double Resistencia { get; init; }

    /// <summary>FR usado: 0.75, o 0.65 con sismo.</summary>
    public double FR { get; init; }

    /// <summary>λs (1 si se desprecia por 9.3.1.6).</summary>
    public double LambdaS { get; init; }

    /// <summary>β del elemento.</summary>
    public double Beta { get; init; }

    /// <summary>Cuál de las tres expresiones de la tabla rige: «a», «b» o «c».</summary>
    public string Expresion { get; init; } = "";
}

/// <summary>Las cuentas de cortante en dos direcciones en zapatas.</summary>
public static class CortanteEnDosDirecciones
{
    /// <summary>
    /// Las secciones críticas a revisar alrededor de un elemento: la de d/2 recortada por la zapata
    /// y, si el elemento está alineado con ella, las que llegan hasta los bordes cercanos (5.6.3.1.1:
    /// el bo mínimo).
    /// </summary>
    /// <param name="zapata">La zapata, polígono antihorario.</param>
    public static IReadOnlyList<SeccionCriticaDeCortante> Secciones(HuellaDeApoyo apoyo, IReadOnlyList<PuntoEnPlanta> zapata, double d)
    {
        var salida = new List<SeccionCriticaDeCortante>();
        var desfasado = PoligonosConvexos.Desfasar(apoyo.Contorno, d / 2);
        var basica = Construir(desfasado, zapata, d, apoyo.Angulo, "a d/2 del elemento");

        if (basica is not null)
        {
            salida.Add(basica);
        }

        if (!apoyo.AlineadoConLaZapata)
        {
            return salida;
        }

        var zx0 = zapata.Min(p => p.X);
        var zx1 = zapata.Max(p => p.X);
        var zy0 = zapata.Min(p => p.Y);
        var zy1 = zapata.Max(p => p.Y);
        var cx0 = apoyo.Contorno.Min(p => p.X) - (d / 2);
        var cx1 = apoyo.Contorno.Max(p => p.X) + (d / 2);
        var cy0 = apoyo.Contorno.Min(p => p.Y) - (d / 2);
        var cy1 = apoyo.Contorno.Max(p => p.Y) + (d / 2);

        // Un lado se lleva al borde solo si la columna está cerca de él: si la sección a d/2 queda a
        // no más de d/2 del borde (la cara de la columna a no más de d). Más lejos, la sección que
        // va al borde ya no está «a d/2 del elemento» (5.6.3.1.1) y en una columna interior daría
        // un mecanismo de esquina que no corresponde.
        var opciones = new List<(bool Xm, bool Xp, bool Ym, bool Yp)>();
        var xm = cx0 > zx0 + 1e-6 && cx0 - zx0 <= d / 2;
        var xp = cx1 < zx1 - 1e-6 && zx1 - cx1 <= d / 2;
        var ym = cy0 > zy0 + 1e-6 && cy0 - zy0 <= d / 2;
        var yp = cy1 < zy1 - 1e-6 && zy1 - cy1 <= d / 2;

        foreach (var ox in new[] { (false, false), (xm, false), (false, xp) })
        {
            foreach (var oy in new[] { (false, false), (ym, false), (false, yp) })
            {
                if (!(ox.Item1 || ox.Item2 || oy.Item1 || oy.Item2))
                {
                    continue;
                }

                opciones.Add((ox.Item1, ox.Item2, oy.Item1, oy.Item2));
            }
        }

        foreach (var (oxm, oxp, oym, oyp) in opciones.Distinct())
        {
            var rect = PoligonosConvexos.Rectangulo(oxm ? zx0 : cx0, oym ? zy0 : cy0, oxp ? zx1 : cx1, oyp ? zy1 : cy1);
            var bordes = string.Join(" y ", new[] { oxm ? "−x" : null, oxp ? "+x" : null, oym ? "−y" : null, oyp ? "+y" : null }.Where(t => t is not null));
            var s = Construir(rect, zapata, d, apoyo.Angulo, "hasta el borde " + bordes);

            if (s is not null)
            {
                salida.Add(s);
            }
        }

        return salida;
    }

    /// <summary>La sección crítica con la región dada recortada por la zapata; null si no le queda ningún lado.</summary>
    private static SeccionCriticaDeCortante? Construir(IReadOnlyList<PuntoEnPlanta> region, IReadOnlyList<PuntoEnPlanta> zapata, double d, double angulo, string descripcion)
    {
        var dentro = PoligonosConvexos.Recortar(region, zapata);

        if (dentro.Count < 3)
        {
            return null;
        }

        var lados = new List<LadoCritico>();

        for (var i = 0; i < dentro.Count; i++)
        {
            var a = dentro[i];
            var b = dentro[(i + 1) % dentro.Count];

            if (!PoligonosConvexos.SobreElContorno(zapata, a, b))
            {
                lados.Add(new LadoCritico(a, b));
            }
        }

        return lados.Count == 0 ? null : new SeccionCriticaDeCortante(dentro, lados, d, angulo, descripcion);
    }

    /// <summary>
    /// vcR de la tabla 5.6.2.1.1, kg/cm²: la menor de FR·λs·λ√f'c, FR·0.5(1 + 2/β)λs·λ√f'c y
    /// FR·0.27(2 + αs·d/bo)λs·λ√f'c.
    /// </summary>
    public static (double VcR, string Expresion) Resistencia(MaterialConcreto c, double fr, double lambdaS, double beta, double alfaS, double d, double bo)
    {
        var raiz = c.RaizFcCortante * c.Lambda * lambdaS;
        var a = fr * 1.0 * raiz;
        var b = fr * 0.50 * (1 + (2 / Math.Max(beta, 1.0))) * raiz;
        var cc = fr * 0.27 * (2 + (alfaS * d / bo)) * raiz;
        var min = Math.Min(a, Math.Min(b, cc));
        return (min, min == a ? "a" : min == b ? "b" : "c");
    }

    /// <summary>γv = 1 − 1/(1 + (2/3)√(b1/b2)) (ecs. 6.7.4.2.2.2 y 6.7.4.4.2.3).</summary>
    public static double GammaV(double b1, double b2) =>
        b1 <= 0 || b2 <= 0 ? 0.4 : 1 - (1 / (1 + ((2.0 / 3.0) * Math.Sqrt(b1 / b2))));

    /// <summary>
    /// El esfuerzo cortante de diseño en una sección crítica para una combinación, con la reacción
    /// neta del suelo dentro de ella.
    /// </summary>
    /// <param name="presion">La presión de contacto de la combinación.</param>
    /// <param name="pesoUniforme">El peso factorizado de la zapata y del relleno por unidad de área, kg/cm², que se resta a la presión.</param>
    /// <param name="carga">La carga que baja por el elemento al nivel de la zapata (con el peso del dado), kg.</param>
    /// <param name="xc">Centro del elemento, cm.</param>
    /// <param name="yc">Centro del elemento, cm.</param>
    /// <param name="mx">Momento que comprime +y al nivel de la cara superior de la zapata, kg-cm.</param>
    /// <param name="my">Momento que comprime +x, kg-cm.</param>
    public static RevisionDePunzonamiento Revisar(
        SeccionCriticaDeCortante s, string combinacion, PresionDeContacto presion, double pesoUniforme,
        double carga, double xc, double yc, double mx, double my,
        MaterialConcreto c, bool conSismo, double beta, bool despreciarLambdaS)
    {
        // Reacción neta dentro de la sección crítica, con sus momentos respecto al centroide de la
        // sección (9.4.9.2 y 9.4.7.6: la reacción del suelo y todas las fuerzas en el área).
        var integral = presion.Integrar(s.Region, s.Xg, s.Yg);
        var mr = PoligonosConvexos.Momentos(s.Region);
        var fuerza = integral.Fuerza - (pesoUniforme * mr.A);
        var brazoX = integral.MomentoEnX - (pesoUniforme * (mr.Sx - (s.Xg * mr.A)));
        var brazoY = integral.MomentoEnY - (pesoUniforme * (mr.Sy - (s.Yg * mr.A)));

        var vu = carga - fuerza;
        var myc = my + (carga * (xc - s.Xg)) - brazoX;
        var mxc = mx + (carga * (yc - s.Yg)) - brazoY;

        var cos = Math.Cos(s.Angulo);
        var sin = Math.Sin(s.Angulo);
        var m1 = (myc * cos) + (mxc * sin);
        var m2 = (-myc * sin) + (mxc * cos);

        var g1 = GammaV(s.AnchoLocal1, s.AnchoLocal2);
        var g2 = GammaV(s.AnchoLocal2, s.AnchoLocal1);

        // 6.7.4.4.2.2: si Msc ≤ 0.2·Vu·d no se considera la transmisión de momento.
        var limite = 0.2 * Math.Max(vu, 0) * s.D;
        var t1 = Math.Abs(m1) <= limite ? 0 : g1 * m1;
        var t2 = Math.Abs(m2) <= limite ? 0 : g2 * m2;

        var directo = Math.Max(vu, 0) / s.Area;
        var maximo = directo;

        if (vu > 0 && (Math.Abs(t1) > 0 || Math.Abs(t2) > 0))
        {
            var det = (s.Juu * s.Jww) - (s.Juw * s.Juw);

            if (det > 1e-12 * s.Juu * s.Jww)
            {
                var a = ((t1 * s.Jww) - (t2 * s.Juw)) / det;
                var b = ((t2 * s.Juu) - (t1 * s.Juw)) / det;
                maximo = s.Lados.SelectMany(l => new[] { l.Inicio, l.Fin })
                    .Select(p => s.Local(p))
                    .Max(p => directo + (a * p.U) + (b * p.W));
            }
        }

        var fr = conSismo ? FactoresDeResistencia.CortanteDosDireccionesConSismo : FactoresDeResistencia.Cortante;
        var lambdaS = despreciarLambdaS ? 1.0 : CadLink.Diseno.Concreto.CortanteUnaDireccion.FactorDeTamano(s.D);
        var (vcr, expresion) = Resistencia(c, fr, lambdaS, beta, s.AlfaS, s.D, s.Bo);

        return new RevisionDePunzonamiento
        {
            Combinacion = combinacion,
            Seccion = s,
            Vu = vu,
            MomentoLocal1 = m1,
            MomentoLocal2 = m2,
            GammaV1 = g1,
            GammaV2 = g2,
            EsfuerzoDirecto = directo,
            EsfuerzoMaximo = maximo,
            Resistencia = vcr,
            FR = fr,
            LambdaS = lambdaS,
            Beta = beta,
            Expresion = expresion
        };
    }

    /// <summary>
    /// El acero mínimo de 6.7.6.1.2 cuando vuv &gt; 0.5·FR·λs·λ√f'c: As,mín = 5·vuv·blosa·bo/(FR·αs·fy),
    /// colocado en el ancho blosa; 0 si vuv no pasa de ese límite.
    /// </summary>
    public static double AceroMinimoPorCortante(RevisionDePunzonamiento r, MaterialConcreto c, MaterialAcero a, double blosa)
    {
        var umbral = 0.5 * r.FR * r.LambdaS * c.Lambda * c.RaizFcCortante;
        return r.EsfuerzoDirecto <= umbral ? 0 : 5 * r.EsfuerzoDirecto * blosa * r.Seccion.Bo / (r.FR * r.Seccion.AlfaS * a.Fy);
    }
}
