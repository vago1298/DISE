using CadLink.Diseno.Graficos;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL MODELO «EXTRUIDO»: CADA BARRA UN PRISMA CON SU SECCION Y CADA AREA UNA PLACA CON SU ESPESOR (RONDA 23)
//
//  Lo comparten la memoria (las figuras de los modos en 2.3.3 y de los desplazamientos en 2.3.6 y 2.3.7, cuando la hoja tiene
//  «Extruido») y, con la misma regla escrita en su script (SolidosHtml), las vistas 3D de la app.
//
//  LA GEOMETRIA. Cada vertice es un nudo del modelo mas un desplazamiento fijo (el de la seccion, medido en la estructura sin
//  deformar): la deformada mueve el nudo y el prisma se mueve con el, sin volver a armar nada. De cada barra:
//    - los ejes locales de ETABS y SAP2000: 1 de su nudo i a su nudo j; en una vertical (columna) 2 = +X y 3 = 1 × 2; en las demas,
//      2 en el plano vertical de la barra, hacia arriba, y 3 = 1 × 2; luego girados el angulo de la barra (GetLocalAxes);
//    - la seccion en el plano 2-3: el peralte (T3) a lo largo de 2 y el ancho (T2) a lo largo de 3; rectangular, circular (un
//      octagono), I (con patines y alma) o la equivalente de sus propiedades (un rectangulo);
//    - una trabe (horizontal) cuelga de su eje, con su cara de arriba en el nivel del piso, como la pone ETABS (punto de insercion
//      «Top Center»); las columnas y las diagonales van centradas.
//  De cada area: la placa de su espesor, centrada en su plano en un muro y, en una losa, con la cara de arriba en el nivel del piso.
//
//  EL DIBUJO. Cada cara tiene su normal hacia afuera (de la estructura sin deformar): las que dan la espalda al ojo no se dibujan
//  (la mitad), y las demas van sombreadas con una luz fija respecto al ojo (de arriba, a la izquierda y de frente), del color del
//  |u| de sus nudos (la escala de ModosEnTresD), con un borde un poco mas oscuro, ordenadas de la mas lejana a la mas cercana (el
//  pintor). La estructura sin deformar sigue debajo, en lineas grises.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Los prismas de las barras y las placas de las areas de un modelo (ver el encabezado del archivo).</summary>
internal sealed class SolidosDelModelo
{
    /// <summary>Una cara: sus vertices (indices de Vertices), su normal hacia afuera y si es de un area.</summary>
    internal sealed record Cara(int[] V, double Nx, double Ny, double Nz, bool DeArea)
    {
        /// <summary>La cara de arriba o la de abajo de una placa (la que lleva la malla, ronda 26).</summary>
        public bool DePlaca { get; init; }
    }

    /// <summary>El nudo de cada vertice.</summary>
    public int[] Nudo { get; private init; } = Array.Empty<int>();

    /// <summary>Lo que se aparta cada vertice de su nudo, tres por vertice (unidades del modelo).</summary>
    public double[] Desplazado { get; private init; } = Array.Empty<double>();

    public IReadOnlyList<Cara> Caras { get; private init; } = Array.Empty<Cara>();

    /// <summary>Los ejes locales 2 y 3 de una barra (ver el encabezado), girados «angulo» grados alrededor del 1.</summary>
    internal static ((double X, double Y, double Z) L2, (double X, double Y, double Z) L3) Ejes(double dx, double dy, double dz, double angulo)
    {
        var l = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        var (ax, ay, az) = (dx / l, dy / l, dz / l);
        (double X, double Y, double Z) l2;

        if (Math.Abs(az) >= 0.999)
        {
            l2 = (1, 0, 0);
        }
        else
        {
            var (px, py, pz) = (-az * ax, -az * ay, 1 - (az * az));
            var n = Math.Sqrt((px * px) + (py * py) + (pz * pz));
            l2 = (px / n, py / n, pz / n);
        }

        var l3 = Cruz((ax, ay, az), l2);
        var a = angulo * Math.PI / 180;
        var (c, s) = (Math.Cos(a), Math.Sin(a));
        return ((c * l2.X + s * l3.X, c * l2.Y + s * l3.Y, c * l2.Z + s * l3.Z), (-s * l2.X + c * l3.X, -s * l2.Y + c * l3.Y, -s * l2.Z + c * l3.Z));
    }

    private static (double X, double Y, double Z) Cruz((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        ((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    /// <summary>La seccion en el plano 2-3 (u a lo largo de 2, v de 3), en sentido antihorario.</summary>
    internal static IReadOnlyList<(double U, double V)> Perfil(int forma, double peralte, double ancho)
    {
        var (d, b) = (peralte / 2, ancho / 2);
        List<(double U, double V)> p;

        if (forma == SeccionesDelModelo.Circular)
        {
            p = Enumerable.Range(0, 8).Select(k => (d * Math.Cos((k + 0.5) * Math.PI / 4), d * Math.Sin((k + 0.5) * Math.PI / 4))).ToList();
        }
        else if (forma == SeccionesDelModelo.FormaI)
        {
            var tf = Math.Max(0.07 * peralte, 0.004);
            var tw = Math.Min(Math.Max(0.6 * tf, 0.05 * ancho), ancho / 3) / 2;
            p = new List<(double, double)>
            {
                (-d, -b), (-d + tf, -b), (-d + tf, -tw), (d - tf, -tw), (d - tf, -b), (d, -b),
                (d, b), (d - tf, b), (d - tf, tw), (-d + tf, tw), (-d + tf, b), (-d, b),
            };
        }
        else
        {
            p = new List<(double, double)> { (-d, -b), (d, -b), (d, b), (-d, b) };
        }

        // Antihorario (en el plano u-v): si no, se voltea.
        var area = 0.0;

        for (var k = 0; k < p.Count; k++)
        {
            var (u0, v0) = p[k];
            var (u1, v1) = p[(k + 1) % p.Count];
            area += (u0 * v1) - (u1 * v0);
        }

        if (area < 0)
        {
            p.Reverse();
        }

        return p;
    }

    /// <summary>Arma los prismas y las placas del modelo con sus medidas (SeccionesDelModelo.Alinear).</summary>
    public static SolidosDelModelo Armar(IReadOnlyList<double> xyz, IReadOnlyList<int> barras, IReadOnlyList<(bool Muro, int[] V)> areas, SeccionesAlineadas s)
    {
        var nudo = new List<int>();
        var des = new List<double>();
        var caras = new List<Cara>();

        int Vertice(int n, double x, double y, double z)
        {
            nudo.Add(n);
            des.Add(x);
            des.Add(y);
            des.Add(z);
            return nudo.Count - 1;
        }

        for (var b = 0; b + 1 < barras.Count; b += 2)
        {
            var (i, j) = (barras[b], barras[b + 1]);
            var (dx, dy, dz) = (xyz[3 * j] - xyz[3 * i], xyz[(3 * j) + 1] - xyz[(3 * i) + 1], xyz[(3 * j) + 2] - xyz[(3 * i) + 2]);
            var largo = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            var k = b / 2;

            if (largo < 1e-6 || k >= s.NumeroDeBarras)
            {
                continue;
            }

            var (peralte, ancho, angulo, forma) = (s.Barras[4 * k], s.Barras[(4 * k) + 1], s.Barras[(4 * k) + 2], (int)s.Barras[(4 * k) + 3]);
            var (l2, l3) = Ejes(dx, dy, dz, angulo);
            var perfil = Perfil(forma, peralte, ancho);

            // Una trabe cuelga de su eje (la cara de arriba en el piso).
            var baja = Math.Abs(dz) / largo <= 0.05 ? -peralte / 2 : 0;
            var vi = new int[perfil.Count];
            var vj = new int[perfil.Count];

            for (var p = 0; p < perfil.Count; p++)
            {
                var (u, v) = (perfil[p].U + baja, perfil[p].V);
                var (ox, oy, oz) = ((u * l2.X) + (v * l3.X), (u * l2.Y) + (v * l3.Y), (u * l2.Z) + (v * l3.Z));
                vi[p] = Vertice(i, ox, oy, oz);
                vj[p] = Vertice(j, ox, oy, oz);
            }

            for (var p = 0; p < perfil.Count; p++)
            {
                var q = (p + 1) % perfil.Count;
                var (du, dv) = (perfil[q].U - perfil[p].U, perfil[q].V - perfil[p].V);
                var ln = Math.Sqrt((du * du) + (dv * dv));

                if (ln < 1e-12)
                {
                    continue;
                }

                // La normal de la orilla de un perfil antihorario: (dv, −du), hacia afuera.
                var (nu, nv) = (dv / ln, -du / ln);
                caras.Add(new Cara(new[] { vi[p], vi[q], vj[q], vj[p] }, (nu * l2.X) + (nv * l3.X), (nu * l2.Y) + (nv * l3.Y), (nu * l2.Z) + (nv * l3.Z), false));
            }

            var (ax, ay, az) = (dx / largo, dy / largo, dz / largo);
            caras.Add(new Cara(Enumerable.Reverse(vi).ToArray(), -ax, -ay, -az, false));
            caras.Add(new Cara(vj.ToArray(), ax, ay, az, false));
        }

        for (var a = 0; a < areas.Count; a++)
        {
            var vs = areas[a].V;

            if (vs.Length < 3)
            {
                continue;
            }

            // La normal de Newell (la del orden de sus vertices).
            var (nx, ny, nz) = (0.0, 0.0, 0.0);

            for (var p = 0; p < vs.Length; p++)
            {
                var (c, d) = (vs[p], vs[(p + 1) % vs.Length]);
                nx += (xyz[(3 * c) + 1] - xyz[(3 * d) + 1]) * (xyz[(3 * c) + 2] + xyz[(3 * d) + 2]);
                ny += (xyz[(3 * c) + 2] - xyz[(3 * d) + 2]) * (xyz[3 * c] + xyz[3 * d]);
                nz += (xyz[3 * c] - xyz[3 * d]) * (xyz[(3 * c) + 1] + xyz[(3 * d) + 1]);
            }

            var ln = Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

            if (ln < 1e-12)
            {
                continue;
            }

            (nx, ny, nz) = (nx / ln, ny / ln, nz / ln);
            var orden = vs;

            // Una losa con la normal hacia arriba (el orden de sus vertices se voltea si hace falta).
            if (!areas[a].Muro && nz < 0)
            {
                orden = Enumerable.Reverse(vs).ToArray();
                (nx, ny, nz) = (-nx, -ny, -nz);
            }

            var t = a < s.Areas.Length && s.Areas[a] > 0 ? s.Areas[a] : (areas[a].Muro ? SeccionesDelModelo.MuroEspesor : SeccionesDelModelo.LosaEspesor);
            var (arriba, abajo) = areas[a].Muro ? (t / 2, -t / 2) : (0.0, -t);
            var sup = orden.Select(v => Vertice(v, arriba * nx, arriba * ny, arriba * nz)).ToArray();
            var inf = orden.Select(v => Vertice(v, abajo * nx, abajo * ny, abajo * nz)).ToArray();
            caras.Add(new Cara(sup, nx, ny, nz, true) { DePlaca = true });
            caras.Add(new Cara(Enumerable.Reverse(inf).ToArray(), -nx, -ny, -nz, true) { DePlaca = true });

            for (var p = 0; p < orden.Length; p++)
            {
                var q = (p + 1) % orden.Length;
                var (ex, ey, ez) = (xyz[3 * orden[q]] - xyz[3 * orden[p]], xyz[(3 * orden[q]) + 1] - xyz[(3 * orden[p]) + 1], xyz[(3 * orden[q]) + 2] - xyz[(3 * orden[p]) + 2]);
                var (cx, cy, cz) = Cruz((ex, ey, ez), (nx, ny, nz));
                var lc = Math.Sqrt((cx * cx) + (cy * cy) + (cz * cz));

                if (lc < 1e-12)
                {
                    continue;
                }

                caras.Add(new Cara(new[] { sup[p], inf[p], inf[q], sup[q] }, cx / lc, cy / lc, cz / lc, true));
            }
        }

        return new SolidosDelModelo { Nudo = nudo.ToArray(), Desplazado = des.ToArray(), Caras = caras };
    }

    /// <summary>La luz, respecto al ojo: de arriba, un poco a la izquierda y de frente (la misma del script de la pagina).</summary>
    internal static (double X, double Y, double Z) Luz((double X, double Y, double Z) derecha, (double X, double Y, double Z) arriba, (double X, double Y, double Z) ojo)
    {
        var (x, y, z) = ((-0.35 * derecha.X) + (0.55 * arriba.X) + (0.76 * ojo.X), (-0.35 * derecha.Y) + (0.55 * arriba.Y) + (0.76 * ojo.Y),
            (-0.35 * derecha.Z) + (0.55 * arriba.Z) + (0.76 * ojo.Z));
        var l = Math.Sqrt((x * x) + (y * y) + (z * z));
        return (x / l, y / l, z / l);
    }

    /// <summary>Lo que aclara u oscurece la luz a una cara (de 0.4 a 1).</summary>
    internal static double Sombra(double nx, double ny, double nz, (double X, double Y, double Z) luz) =>
        0.4 + (0.6 * Math.Max(0, (nx * luz.X) + (ny * luz.Y) + (nz * luz.Z)));

    /// <summary>Un modo de la memoria extruido: cada nudo en xyz + amp·u, con el color de |u| (u en fracciones del mayor del modo).</summary>
    public static void ExtruirModo(Escena2D e, ModosEnTresD.Modelo m, double[] u, double amp, ModosEnTresD.VistaDelModelo v, SeccionesDelModelo? secciones = null)
    {
        var mag = new double[m.Nudos];

        for (var i = 0; i < m.Nudos; i++)
        {
            mag[i] = Math.Sqrt((u[3 * i] * u[3 * i]) + (u[(3 * i) + 1] * u[(3 * i) + 1]) + (u[(3 * i) + 2] * u[(3 * i) + 2]));
        }

        Extruir(e, m, SeccionesDelModelo.Alinear(secciones ?? m.Secciones, m.Xyz, m.Barras, m.Areas), i =>
            (m.Xyz[3 * i] + (amp * u[3 * i]), m.Xyz[(3 * i) + 1] + (amp * u[(3 * i) + 1]), m.Xyz[(3 * i) + 2] + (amp * u[(3 * i) + 2])), mag, v);
    }

    /// <summary>Los desplazamientos de la memoria extruidos: como su dibujo de lineas, solo X y Y (cada nudo en x + amp·ux, y + amp·uy).</summary>
    public static void ExtruirDesplazamientos(Escena2D e, ModosEnTresD.Modelo m, double[] u, double amp, ModosEnTresD.VistaDelModelo v, SeccionesDelModelo? secciones)
    {
        var mag = new double[m.Nudos];

        for (var i = 0; i < m.Nudos; i++)
        {
            mag[i] = Math.Sqrt((u[3 * i] * u[3 * i]) + (u[(3 * i) + 1] * u[(3 * i) + 1]));
        }

        Extruir(e, m, SeccionesDelModelo.Alinear(secciones ?? m.Secciones, m.Xyz, m.Barras, m.Areas), i =>
            (m.Xyz[3 * i] + (amp * u[3 * i]), m.Xyz[(3 * i) + 1] + (amp * u[(3 * i) + 1]), m.Xyz[(3 * i) + 2]), mag, v);
    }

    /// <summary>
    /// En una figura de la memoria: cambia las areas y las barras de la deformada (capas «muro», «losa» y «barra») por los solidos, en el
    /// mismo lugar del orden de pintado. «deformado»: la posicion de cada nudo en la deformada; «mag»: su |u| / |u|max (el color).
    /// </summary>
    public static void Extruir(Escena2D e, ModosEnTresD.Modelo m, SeccionesAlineadas s, Func<int, (double X, double Y, double Z)> deformado, double[] mag,
        ModosEnTresD.VistaDelModelo v)
    {
        var donde = e.Primitivas.FindIndex(p => p.Capa is "muro" or "losa" or "barra");
        e.Primitivas.RemoveAll(p => p.Capa is "muro" or "losa" or "barra");
        donde = donde < 0 ? e.Primitivas.Count : Math.Min(donde, e.Primitivas.Count);
        var solidos = Armar(m.Xyz, m.Barras, m.Areas, s);
        var ojo = v.HaciaElOjo;
        var luz = Luz(v.Derecha, v.Arriba, ojo);
        var n = m.Nudos;
        var pos = new (double X, double Y, double Z)[n];

        for (var i = 0; i < n; i++)
        {
            pos[i] = deformado(i);
        }

        var caras = new List<(double P, Poligono G)>();

        foreach (var c in solidos.Caras)
        {
            if ((c.Nx * ojo.X) + (c.Ny * ojo.Y) + (c.Nz * ojo.Z) <= 1e-9)
            {
                continue;
            }

            var puntos = new Punto2D[c.V.Length];
            var (p, t) = (0.0, 0.0);

            for (var k = 0; k < c.V.Length; k++)
            {
                var w = c.V[k];
                var q = pos[solidos.Nudo[w]];
                var (x, y, z) = (q.X + solidos.Desplazado[3 * w], q.Y + solidos.Desplazado[(3 * w) + 1], q.Z + solidos.Desplazado[(3 * w) + 2]);
                puntos[k] = v.P(x, y, z);
                p += v.Profundidad(x, y, z) / c.V.Length;
                t += mag[solidos.Nudo[w]] / c.V.Length;
            }

            var color = ModosEnTresD.ColorDe(t).Escalado(Sombra(c.Nx, c.Ny, c.Nz, luz));
            caras.Add((p, new Poligono(puntos, color, color.Escalado(0.72), 0.45) { Capa = c.DeArea ? "area-extruida" : "barra-extruida", Profundidad = p }));
        }

        e.Primitivas.InsertRange(donde, caras.OrderByDescending(x => x.P).Select(x => (Primitiva)x.G));
    }
}
