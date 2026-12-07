namespace CadLink.Revit.Nucleo;

/// <summary>Una cota del alzado: horizontal (puntos a lo largo, en S) a la altura En, o vertical (puntos en V) en la S En.</summary>
/// <param name="Textos">Un texto por tramo, en lugar del numero; null = el numero.</param>
/// <param name="Encima">Un texto encima del numero (el de los bastones, que conservan su largo).</param>
public sealed record CotaDeAlzado(bool Horizontal, double En, List<double> Puntos, List<string?> Textos, string? Encima = null);

/// <summary>Una zona de estribos de la misma separacion, de Ini a Fin (m desde el paño de arranque).</summary>
public readonly record struct ZonaDeEstribos(double Ini, double Fin, double PasoM);

/// <summary>Lo que se dibuja en el alzado de una trabe: S a lo largo desde el paño de arranque, V desde la cara de abajo.</summary>
public sealed record PlanDeAlzado(List<CotaDeAlzado> Cotas, List<(double S, string Letra)> Cortes, string Titulo, double VTitulo, double VMin, double VMax);

/// <summary>
/// EL ALZADO DE TRABE COMO EN AUTOCAD: arriba una cota por cada juego de varillas («3 Varillas
/// Superiores #5C», los bastones con su largo), abajo la cadena de las zonas de estribos («Est. #3 @
/// 6 cm») y debajo sus largos (L/4, L/2…), el peralte a la derecha, las marcas de los cortes y el titulo.
/// Y lo que lo alimenta: el confinamiento junto a las trabes secundarias y donde van los cortes.
/// </summary>
public static class PlanAlzado
{
    /// <summary>Lo que se separan los renglones de cotas, en m del modelo: 6 mm de papel a 1:25.</summary>
    public static double Renglon => 0.006 * PlanDespiece.EscalaAlzado;

    /// <summary>
    /// LOS ESTRIBOS JUNTO A UNA TRABE SECUNDARIA: donde llega una trabe de lado, se vuelven a juntar a la
    /// separacion de los extremos, a cada lado de ella <paramref name="extraM"/> (el peralte) y a traves
    /// de ella. Los que caian ahi se quitan y los de fuera que quedarian pegados tambien.
    /// </summary>
    /// <param name="secundarias">Donde esta cada trabe secundaria: de su cara a su otra cara, a lo largo.</param>
    public static List<double> Confinar(IReadOnlyList<double> centros, IEnumerable<(double S1, double S2)> secundarias,
        double pasoM, double extraM, double largoM)
    {
        if (pasoM <= 0.01 || centros.Count == 0)
        {
            return centros.ToList();
        }

        var zonas = secundarias
            .Select(z => (A: Math.Max(0.05, z.S1 - extraM), B: Math.Min(largoM - 0.05, z.S2 + extraM)))
            .Where(z => z.B > z.A)
            .OrderBy(z => z.A)
            .ToList();

        // Las que se enciman, juntas.
        var juntas = new List<(double A, double B)>();

        foreach (var z in zonas)
        {
            if (juntas.Count > 0 && z.A <= juntas[^1].B + pasoM)
            {
                juntas[^1] = (juntas[^1].A, Math.Max(juntas[^1].B, z.B));
            }
            else
            {
                juntas.Add(z);
            }
        }

        if (juntas.Count == 0)
        {
            return centros.ToList();
        }

        // Los de cada zona, a la separacion EXACTA de los extremos, centrados en ella.
        var nuevos = new List<(double Primero, double Ultimo, List<double> Pos)>();

        foreach (var (a, b) in juntas)
        {
            var n = Math.Max(1, (int)Math.Ceiling(((b - a) / pasoM) - 1e-6));
            var a0 = Math.Max(0.05, ((a + b) / 2) - (n * pasoM / 2));
            var pos = Enumerable.Range(0, n + 1).Select(i => a0 + (i * pasoM)).ToList();
            nuevos.Add((pos[0], pos[^1], pos));
        }

        // Los de antes que caen en una zona, o a menos de una separacion de sus estribos, se quitan.
        var res = centros.Where(c => !nuevos.Any(z => c > z.Primero - (pasoM * 0.9) && c < z.Ultimo + (pasoM * 0.9))).ToList();
        res.AddRange(nuevos.SelectMany(z => z.Pos));
        res = res.OrderBy(c => c).ToList();

        // Al quitar el pegado puede quedar un hueco grande junto a la zona: se parte con uno en medio.
        foreach (var (primero, ultimo, _) in nuevos)
        {
            foreach (var borde in new[] { primero, ultimo })
            {
                var i = res.FindIndex(c => Math.Abs(c - borde) < 1e-9);
                var j = borde == primero ? i - 1 : i + 1;

                if (i >= 0 && j >= 0 && j < res.Count && Math.Abs(res[j] - res[i]) > 2 * pasoM)
                {
                    res.Add((res[i] + res[j]) / 2);
                    res = res.OrderBy(c => c).ToList();
                }
            }
        }

        return res.OrderBy(c => c).ToList();
    }

    /// <summary>
    /// Las zonas de estribos de la misma separacion. Un hueco suelto entre dos zonas (el de la
    /// transicion) no es zona: su mitad es la frontera. Del paño de arranque al otro paño.
    /// </summary>
    public static List<ZonaDeEstribos> Zonas(IReadOnlyList<double> estribos, double largoM)
    {
        var c = estribos.OrderBy(x => x).ToList();
        var res = new List<ZonaDeEstribos>();

        if (c.Count < 2)
        {
            return res;
        }

        // Rachas de huecos iguales: (primer estribo, ultimo estribo, paso).
        var rachas = new List<(int I, int J, double Paso)>();
        var i = 0;

        while (i < c.Count - 1)
        {
            var paso = c[i + 1] - c[i];
            var j = i + 1;

            while (j + 1 < c.Count && Math.Abs((c[j + 1] - c[j]) - paso) <= 0.003)
            {
                j++;
            }

            rachas.Add((i, j, paso));
            i = j;
        }

        // Las de uno o dos huecos son la transicion (o el ultimo estribo que se ajusta al largo): no son zona.
        var buenas = rachas.Where(r => !(r.J - r.I <= 2 && rachas.Count > 1)).ToList();

        if (buenas.Count == 0)
        {
            buenas = rachas;
        }

        for (var k = 0; k < buenas.Count; k++)
        {
            var (ri, rj, rp) = buenas[k];
            var ini = k == 0 ? 0 : Frontera(c, buenas[k - 1].J, ri);
            var fin = k == buenas.Count - 1 ? largoM : Frontera(c, rj, buenas[k + 1].I);
            res.Add(new ZonaDeEstribos(ini, fin, rp));
        }

        return res;
    }

    /// <summary>Entre el ultimo estribo de una zona y el primero de la siguiente (el mismo, si se tocan).</summary>
    private static double Frontera(List<double> c, int fin, int ini) => (c[fin] + c[ini]) / 2;

    /// <summary>
    /// DONDE VAN LOS CORTES: uno por cada combinacion distinta de bastones a lo largo de la trabe (en
    /// el tramo mas largo de cada una), con su letra A, B, C… Si los bastones no cambian, uno a media
    /// trabe y sin letra.
    /// </summary>
    public static List<(double S, string Letra)> PuntosDeCorte(ArmadoJson a, double largoM)
    {
        var tramos = a.Bastones
            .Select((b, k) => (K: k, T: RecetaArmado.Tramos(b.Ubicacion, b.DistanciaM, largoM, a.MargenBastonesM)))
            .ToList();

        var puntos = new List<double> { 0, largoM };

        foreach (var (_, ts) in tramos)
        {
            foreach (var (ini, fin) in ts)
            {
                puntos.Add(ini);
                puntos.Add(fin);
            }
        }

        puntos = puntos.Where(p => p >= 0 && p <= largoM).OrderBy(p => p).ToList();

        var porFirma = new Dictionary<string, (double S, double Largo, int Orden)>();

        for (var i = 1; i < puntos.Count; i++)
        {
            var (p, q) = (puntos[i - 1], puntos[i]);

            // Un tramo muy corto (donde acaba un baston y empieza otro) no merece corte.
            if (q - p < 0.30)
            {
                continue;
            }

            var m = (p + q) / 2;
            var firma = string.Join(",", tramos.Where(t => t.T.Any(x => x.Ini <= m && x.Fin >= m)).Select(t => t.K));

            if (!porFirma.TryGetValue(firma, out var ya) || q - p > ya.Largo + 1e-6)
            {
                porFirma[firma] = (m, q - p, porFirma.TryGetValue(firma, out var y0) ? y0.Orden : porFirma.Count);
            }
        }

        if (porFirma.Count <= 1)
        {
            return new List<(double, string)> { (largoM / 2, string.Empty) };
        }

        return porFirma.Values.OrderBy(v => v.S)
            .Select((v, k) => (v.S, ((char)('A' + k)).ToString()))
            .ToList();
    }

    /// <summary>El plan de cotas y textos del alzado.</summary>
    /// <param name="estribos">Donde va cada estribo, ya con el confinamiento.</param>
    public static PlanDeAlzado Plan(ArmadoJson a, double largoM, IReadOnlyList<double> estribos, IReadOnlyList<(double S, string Letra)> cortes)
    {
        var h = a.AlturaCm / 100;
        var paso = Renglon;
        var cotas = new List<CotaDeAlzado>();
        var renglones = new List<(string Texto, double Ini, double Fin, bool Baston)>();

        string Var(string clave) => $"#{clave.Trim().TrimStart('#')}C";

        string Plural(int n, string uno, string varios) => n == 1 ? uno : varios;

        void Bastones(string lecho)
        {
            foreach (var b in a.Bastones.Where(b => b.Lecho == lecho))
            {
                var n = b.XsCm.Count;
                var texto = $"{n} {Plural(n, "Bastón", "Bastones")} {(lecho == "Superior" ? Plural(n, "Superior", "Superiores") : Plural(n, "Inferior", "Inferiores"))} {Var(b.Clave)}";

                foreach (var (ini, fin) in RecetaArmado.Tramos(b.Ubicacion, b.DistanciaM, largoM, a.MargenBastonesM))
                {
                    renglones.Add((texto, ini, fin, true));
                }
            }
        }

        void Corridas(string lecho, string uno, string varios)
        {
            foreach (var g in a.Varillas.Where(v => v.Lecho == lecho).GroupBy(v => v.Clave).OrderByDescending(g => g.First().DiamCm))
            {
                var n = g.Count();
                renglones.Add(($"{n} {Plural(n, "Varilla", "Varillas")} {Plural(n, uno, varios)} {Var(g.Key)}", 0, largoM, false));
            }
        }

        // ARRIBA, de arriba hacia la trabe: superiores, intermedias, inferiores y, pegados a la trabe,
        // los bastones de arriba (los de los extremos y los del centro, cada uno con su cota).
        Corridas("Superior", "Superior", "Superiores");
        Corridas("Lateral", "Intermedia", "Intermedias");
        Corridas("Inferior", "Inferior", "Inferiores");
        var nCorridas = renglones.Count;
        Bastones("Superior");
        var arriba = renglones.ToList();

        // ABAJO, pegados a la trabe: los bastones de abajo; luego los estribos.
        renglones.Clear();
        Bastones("Inferior");
        var abajoB = renglones.ToList();

        void Poner(List<(string Texto, double Ini, double Fin, bool Baston)> lista, Func<int, double> enRenglon)
        {
            // Los del mismo texto (los dos bastones de los extremos) comparten renglon.
            var k = -1;
            string? anterior = null;

            foreach (var (texto, ini, fin, baston) in lista)
            {
                if (texto != anterior)
                {
                    k++;
                    anterior = texto;
                }

                var v0 = enRenglon(k);

                // El baston con su LARGO en la cota y su nombre encima; las corridas con su texto en
                // lugar del numero.
                cotas.Add(baston
                    ? new CotaDeAlzado(true, v0, new List<double> { ini, fin }, new List<string?> { null }, texto)
                    : new CotaDeAlzado(true, v0, new List<double> { ini, fin }, new List<string?> { texto }));
            }
        }

        var renglonesArriba = arriba.Select(x => x.Texto).Distinct().Count();
        Poner(arriba, k => h + ((renglonesArriba - k) * paso));
        var vMax = h + ((renglonesArriba + 1) * paso);

        var renglonesAbajo = abajoB.Select(x => x.Texto).Distinct().Count();
        Poner(abajoB, k => -(k + 1) * paso);
        _ = nCorridas;

        // Abajo: la cadena de las zonas de estribos con su separacion, y debajo sus largos.
        var zonas = Zonas(estribos, largoM);
        var vEst = -(renglonesAbajo + 1) * paso;
        var vMin = vEst + paso;

        if (zonas.Count > 0)
        {
            var pts = new List<double> { zonas[0].Ini };
            pts.AddRange(zonas.Select(z => z.Fin));
            var est = $"Est. #{a.ClaveEstribo.Trim().TrimStart('#')}";
            cotas.Add(new CotaDeAlzado(true, vEst, pts, zonas.Select(z => (string?)$"{est} @ {z.PasoM * 100:0.#} cm").ToList()));

            var largos = zonas.Select(z =>
            {
                var l = z.Fin - z.Ini;
                return Math.Abs(l - (largoM / 4)) < largoM * 0.03 ? "L/4"
                    : Math.Abs(l - (largoM / 2)) < largoM * 0.03 ? "L/2"
                    : (string?)null;
            }).ToList();
            cotas.Add(new CotaDeAlzado(true, vEst - paso, pts, largos));
            vMin = vEst - paso;
        }

        // El peralte, a la derecha.
        cotas.Add(new CotaDeAlzado(false, largoM + 0.15, new List<double> { 0, h }, new List<string?> { null }));

        var titulo = $"DETALLE DE ALZADO DE TRABE \"{a.Id.Trim()}\"\rEscala 1:{PlanDespiece.EscalaAlzado}";

        return new PlanDeAlzado(cotas, cortes.Where(c => c.Letra.Length > 0).ToList(), titulo, vMin - paso, vMin - (3 * paso), vMax);
    }
}
