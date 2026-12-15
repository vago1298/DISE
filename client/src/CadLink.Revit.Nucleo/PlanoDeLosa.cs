namespace CadLink.Revit.Nucleo;

/// <summary>
/// LA PENDIENTE DE UNA LOSA, medida de su solido: el plano z = A·x + B·y + C que mejor pasa por sus
/// vertices (minimos cuadrados). En una losa inclinada la cara de arriba y la de abajo son paralelas,
/// asi que el ajuste da su pendiente; con ella el armado sigue la losa en vez de ir horizontal.
/// </summary>
public readonly record struct PlanoDeLosa(double A, double B, double CArriba, double CAbajo)
{
    /// <summary>Mas de ~0.6° (1%): se arma inclinado.</summary>
    public bool Inclinada => Math.Sqrt((A * A) + (B * B)) > 0.01;

    /// <summary>La normal hacia arriba, unitaria.</summary>
    public V3 Normal => new V3(-A, -B, 1).Unitario();

    /// <summary>El espesor perpendicular a la losa.</summary>
    public double Espesor => (CArriba - CAbajo) / Math.Sqrt(1 + (A * A) + (B * B));

    /// <summary>La z de la cara de arriba en ese punto de la planta.</summary>
    public double ZArriba(double x, double y) => (A * x) + (B * y) + CArriba;

    /// <summary>Cuanto se alarga, sobre la losa, un metro de planta en esa direccion horizontal.</summary>
    public double Estira(V3 d) => Math.Sqrt(1 + Math.Pow((A * d.X) + (B * d.Y), 2));

    /// <summary>Esa direccion horizontal llevada al plano de la losa, unitaria.</summary>
    public V3 Sobre(V3 d) => new V3(d.X, d.Y, (A * d.X) + (B * d.Y)).Unitario();

    /// <summary>
    /// El punto de la planta (x, y) a <paramref name="desdeAbajo"/> de la cara de abajo, medido
    /// perpendicular a la losa.
    /// </summary>
    public V3 En(double x, double y, double desdeAbajo) =>
        new V3(x, y, ZArriba(x, y)) - (Normal * (Espesor - desdeAbajo));

    /// <summary>Null si no hay puntos que ajustar.</summary>
    public static PlanoDeLosa? Ajustar(IReadOnlyList<V3> p)
    {
        if (p.Count < 4)
        {
            return null;
        }

        // Normales de minimos cuadrados, centradas para que no se pierda precision.
        var mx = p.Average(q => q.X);
        var my = p.Average(q => q.Y);
        var mz = p.Average(q => q.Z);
        double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0;

        foreach (var q in p)
        {
            var (x, y, z) = (q.X - mx, q.Y - my, q.Z - mz);
            sxx += x * x;
            sxy += x * y;
            syy += y * y;
            sxz += x * z;
            syz += y * z;
        }

        var det = (sxx * syy) - (sxy * sxy);

        if (Math.Abs(det) < 1e-12)
        {
            return null;
        }

        var a = ((sxz * syy) - (syz * sxy)) / det;
        var b = ((syz * sxx) - (sxz * sxy)) / det;
        var c = p.Select(q => q.Z - (a * q.X) - (b * q.Y)).ToList();

        return new PlanoDeLosa(a, b, c.Max(), c.Min());
    }
}
