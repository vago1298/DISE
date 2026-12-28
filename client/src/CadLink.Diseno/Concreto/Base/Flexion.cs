namespace CadLink.Diseno.Concreto;

// ============================================================================
//  FLEXIÓN DE SECCIONES RECTANGULARES Y T (NTC-Concreto 2023, 3.6 y 5.2)
//
//  Dos preguntas, que son las de cualquier elemento a flexión —viga, losa, zapata, escalera—:
//
//    1. ¿Cuánto acero pide un momento? Con la fórmula cerrada de 5.2.2.1.1, despejada para As.
//    2. ¿Cuánto resiste un armado dado? Con compatibilidad de deformaciones y equilibrio (3.6),
//       capa por capa, para que el acero de compresión y las capas intermedias trabajen con su
//       esfuerzo real y no con fy supuesto. Con eso sale también εt, que da el FR de la tabla
//       3.8.2.2: es lo que cambió las cuentas de flexión en las NTC 2023.
//
//  Adaptado de motor/core/flexion.py de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la Torre,
//  licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son las de la NTC-Concreto 2023.
// ============================================================================

/// <summary>
/// La sección de concreto de una viga o una franja de losa: rectangular, o T con el patín arriba.
/// </summary>
/// <param name="Bw">Ancho del alma, cm.</param>
/// <param name="H">Peralte total, cm.</param>
/// <param name="Bf">Ancho del patín en compresión, cm (tabla 5.2.1.4.2); igual a Bw en una rectangular.</param>
/// <param name="Hf">Espesor del patín, cm; 0 en una rectangular.</param>
public sealed record SeccionDeViga(double Bw, double H, double Bf = 0, double Hf = 0)
{
    public bool EsT => Bf > Bw + 1e-9 && Hf > 0;

    /// <summary>El ancho de concreto a una profundidad y desde la fibra comprimida, cm.</summary>
    public double AnchoA(double y) => EsT && y < Hf ? Bf : Bw;

    /// <summary>El área de concreto comprimida hasta la profundidad a, cm².</summary>
    public double AreaComprimida(double a)
    {
        a = Math.Clamp(a, 0, H);
        return EsT ? (Bf * Math.Min(a, Hf)) + (Bw * Math.Max(0, a - Hf)) : Bw * a;
    }

    /// <summary>Profundidad del centroide de esa área, medida desde la fibra comprimida, cm.</summary>
    public double CentroideComprimido(double a)
    {
        a = Math.Clamp(a, 0, H);

        if (!EsT || a <= Hf)
        {
            return a / 2;
        }

        var a1 = Bf * Hf;
        var a2 = Bw * (a - Hf);
        return ((a1 * Hf / 2) + (a2 * (Hf + ((a - Hf) / 2)))) / (a1 + a2);
    }

    /// <summary>Una sección rectangular.</summary>
    public static SeccionDeViga Rectangular(double b, double h) => new(b, h, b, 0);
}

/// <summary>Una capa de acero longitudinal: su área y su profundidad desde la fibra comprimida.</summary>
/// <param name="As">Área de la capa, cm².</param>
/// <param name="Profundidad">Del borde comprimido al centroide de la capa, cm.</param>
public readonly record struct CapaDeAcero(double As, double Profundidad);

/// <summary>Lo que resiste una sección a flexión pura.</summary>
/// <param name="Mn">Momento nominal, kg-cm.</param>
/// <param name="FR">Factor de resistencia de la tabla 3.8.2.2, según εt.</param>
/// <param name="C">Profundidad del eje neutro, cm.</param>
/// <param name="A">Profundidad del bloque equivalente, β1·c, cm.</param>
/// <param name="Et">Deformación unitaria neta de tensión del acero más alejado, positiva en tensión.</param>
/// <param name="AceroCompresionFluye">El acero de compresión llegó a fy (si lo hay).</param>
public sealed record ResultadoFlexion(double Mn, double FR, double C, double A, double Et, bool AceroCompresionFluye)
{
    /// <summary>MR = FR·Mn, kg-cm.</summary>
    public double MR => FR * Mn;
}

/// <summary>Las cuentas de flexión de la NTC-Concreto 2023.</summary>
public static class Flexion
{
    /// <summary>
    /// La cuantía de la falla balanceada en una sección rectangular sin acero de compresión
    /// (ec. 5.2.1.3.1): ρb = (f''c/fy)·6000β1/(fy + 6000).
    /// </summary>
    public static double CuantiaBalanceada(MaterialConcreto c, MaterialAcero a) =>
        c.Fcpp / a.Fy * (6000.0 * c.Beta1 / (a.Fy + 6000.0));

    /// <summary>
    /// MR de una sección rectangular simplemente armada con la ec. 5.2.2.1.1.1.a:
    /// MR = FR·b·d²·f''c·q(1 − 0.5q), con q = ρ·fy/f''c.
    /// </summary>
    public static double MomentoResistenteSimple(double b, double d, double As, MaterialConcreto c, MaterialAcero a, double fr = FactoresDeResistencia.ControladaPorTension)
    {
        var q = As / (b * d) * a.Fy / c.Fcpp;
        return fr * b * d * d * c.Fcpp * q * (1 - (0.5 * q));
    }

    /// <summary>
    /// El acero de tensión que pide un momento en una sección rectangular sin acero de compresión,
    /// despejando q de la ec. 5.2.2.1.1.1.a: q = 1 − √(1 − 2Mu/(FR·b·d²·f''c)).
    /// </summary>
    /// <returns>As en cm², o null si el momento no cabe en la sección sin acero de compresión.</returns>
    /// <remarks>
    /// Se supone FR = 0.9 (sección controlada por tensión). Si con el As que sale εt queda por
    /// debajo de εty + 0.003 el FR real es menor; <see cref="AceroRequerido"/> lo revisa y recalcula.
    /// </remarks>
    public static double? AceroRequeridoSimple(double mu, double b, double d, MaterialConcreto c, MaterialAcero a, double fr = FactoresDeResistencia.ControladaPorTension)
    {
        if (mu <= 0)
        {
            return 0.0;
        }

        var k = 2 * mu / (fr * b * d * d * c.Fcpp);

        if (k >= 1)
        {
            return null;
        }

        var q = 1 - Math.Sqrt(1 - k);
        return q * b * d * c.Fcpp / a.Fy;
    }

    /// <summary>
    /// El acero de tensión de una sección rectangular o T (con el patín en compresión) para Mu, con
    /// el FR que de verdad le toca según su εt (tabla 3.8.2.2).
    /// </summary>
    /// <returns>As en cm², o null si no cabe sin acero de compresión.</returns>
    public static double? AceroRequerido(double mu, SeccionDeViga s, double d, MaterialConcreto c, MaterialAcero a)
    {
        if (mu <= 0)
        {
            return 0.0;
        }

        // Se busca el As que hace MR(As) = Mu con el análisis de la sección: así cuentan el patín de
        // la T y el FR variable.
        //
        // MR no siempre crece con As: pasado el límite de la sección controlada por tensión
        // (εt = εty + 0.003) el FR baja de 0.9 hacia 0.65 más rápido de lo que crece Mn, y MR puede
        // bajar. Por eso se busca primero hasta ese límite, donde FR es fijo y MR sí crece, y solo si
        // no alcanza se recorre la zona de transición hasta la falla balanceada.
        double MR(double area) => Resistencia(s, new[] { new CapaDeAcero(area, d) }, c, a).MR;

        double Biseccion(double lo, double hi)
        {
            for (var i = 0; i < 80; i++)
            {
                var m = (lo + hi) / 2;

                if (MR(m) < mu)
                {
                    lo = m;
                }
                else
                {
                    hi = m;
                }
            }

            return hi;
        }

        var asTension = AceroEnDeformacion(s, d, c, a, a.Ety + 0.003);

        if (MR(asTension) >= mu)
        {
            return Biseccion(0, asTension);
        }

        var asMax = AceroBalanceado(s, d, c, a);
        const int pasos = 200;

        for (var i = 1; i <= pasos; i++)
        {
            var area = asTension + ((asMax - asTension) * i / pasos);

            if (MR(area) >= mu)
            {
                return Biseccion(asTension + ((asMax - asTension) * (i - 1) / pasos), area);
            }
        }

        return null;
    }

    /// <summary>
    /// El área de acero en una capa a profundidad d con la que el acero queda justo en la deformación
    /// <paramref name="et"/> cuando el concreto llega a 0.003, sin acero de compresión.
    /// </summary>
    public static double AceroEnDeformacion(SeccionDeViga s, double d, MaterialConcreto c, MaterialAcero a, double et)
    {
        var cc = MaterialConcreto.DeformacionUltima / (MaterialConcreto.DeformacionUltima + et) * d;
        var fs = Math.Min(a.Fy, et * a.Es);
        return c.Fcpp * s.AreaComprimida(c.Beta1 * cc) / fs;
    }

    /// <summary>
    /// El área de acero de tensión, en una capa a profundidad d, que produce la falla balanceada:
    /// εs = εty cuando el concreto llega a 0.003 (5.2.1.2). Vale también para la T (5.2.1.4.1).
    /// </summary>
    public static double AceroBalanceado(SeccionDeViga s, double d, MaterialConcreto c, MaterialAcero a)
    {
        var cb = MaterialConcreto.DeformacionUltima / (MaterialConcreto.DeformacionUltima + (a.Fy / a.Es)) * d;
        return c.Fcpp * s.AreaComprimida(c.Beta1 * cb) / a.Fy;
    }

    /// <summary>
    /// Lo que resiste a flexión pura una sección con cualquier número de capas de acero, por
    /// compatibilidad de deformaciones y equilibrio (3.6.1): deformación plana, εcu = 0.003, bloque
    /// uniforme f''c hasta β1·c y acero elastoplástico (3.6.2).
    /// </summary>
    /// <param name="capas">Las capas con su área y su profundidad desde la fibra comprimida.</param>
    /// <param name="zunchos">El refuerzo transversal es helicoidal (cambia el FR controlado por compresión).</param>
    public static ResultadoFlexion Resistencia(SeccionDeViga s, IReadOnlyList<CapaDeAcero> capas, MaterialConcreto c, MaterialAcero a, bool zunchos = false)
    {
        var eu = MaterialConcreto.DeformacionUltima;
        var b1 = c.Beta1;
        var capasValidas = capas.Where(k => k.As > 0).ToList();

        if (capasValidas.Count == 0)
        {
            return new ResultadoFlexion(0, FactoresDeResistencia.ControladaPorTension, 0, 0, double.PositiveInfinity, false);
        }

        var dt = capasValidas.Max(k => k.Profundidad);

        double Esfuerzo(double eps) => Math.Clamp(eps * a.Es, -a.Fy, a.Fy);

        // Fuerza neta (compresión positiva) para un eje neutro c. Crece con c: más concreto
        // comprimido y menos acero en tensión. El acero dentro del bloque desplaza concreto, y su
        // área se descuenta del bloque para no contar dos veces ese pedazo.
        double Neta(double cc)
        {
            var aa = Math.Min(b1 * cc, s.H);
            var f = c.Fcpp * s.AreaComprimida(aa);

            foreach (var k in capasValidas)
            {
                var eps = eu * (cc - k.Profundidad) / cc;
                var fs = Esfuerzo(eps);

                if (k.Profundidad < aa)
                {
                    fs -= c.Fcpp;
                }

                f += k.As * fs;
            }

            return f;
        }

        double lo = 1e-6, hi = s.H * 2;

        for (var i = 0; i < 100; i++)
        {
            var m = (lo + hi) / 2;

            if (Neta(m) > 0)
            {
                hi = m;
            }
            else
            {
                lo = m;
            }
        }

        var cN = (lo + hi) / 2;
        var aN = Math.Min(b1 * cN, s.H);

        // Momento respecto a la fibra comprimida: la fuerza del concreto actúa en el centroide de
        // su área y cada capa en su profundidad.
        var cc0 = c.Fcpp * s.AreaComprimida(aN);
        var mn = -cc0 * s.CentroideComprimido(aN);
        var compresionFluye = true;
        var hayCompresion = false;

        foreach (var k in capasValidas)
        {
            var eps = eu * (cN - k.Profundidad) / cN;
            var fs = Esfuerzo(eps);

            if (eps > 0)
            {
                hayCompresion = true;
                compresionFluye &= Math.Abs(fs) >= a.Fy - 1e-6;
            }

            if (k.Profundidad < aN)
            {
                fs -= c.Fcpp;
            }

            mn -= k.As * fs * k.Profundidad;
        }

        var et = eu * (dt - cN) / cN;

        return new ResultadoFlexion(
            Math.Abs(mn), FactoresDeResistencia.Flexocompresion(et, a.Ety, zunchos), cN, aN, et,
            hayCompresion && compresionFluye);
    }

    /// <summary>
    /// El ancho efectivo del patín de una viga T o L, que trabaja a compresión (tabla 5.2.1.4.2): a
    /// cada lado del alma, el menor de 8t, la mitad de la distancia libre a la siguiente alma y Ln/8;
    /// de un solo lado, el menor de 6t, La/2 y Ln/12.
    /// </summary>
    /// <param name="bw">Ancho del alma, cm.</param>
    /// <param name="t">Espesor del patín, cm.</param>
    /// <param name="la">Distancia libre a la siguiente alma, cm.</param>
    /// <param name="ln">Claro libre de la viga, cm.</param>
    /// <param name="ambosLados">Patín a los dos lados (T) o de uno solo (L).</param>
    public static double AnchoEfectivoDelPatin(double bw, double t, double la, double ln, bool ambosLados)
    {
        var vuelo = ambosLados
            ? Math.Min(8 * t, Math.Min(la / 2, ln / 8))
            : Math.Min(6 * t, Math.Min(la / 2, ln / 12));

        return bw + ((ambosLados ? 2 : 1) * vuelo);
    }
}
