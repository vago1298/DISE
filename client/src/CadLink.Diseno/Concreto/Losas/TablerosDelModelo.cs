namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  LOS TABLEROS DE UN MODELO (ETABS O SAP2000) Y SU DISEÑO POR LOTES (RONDA 27)
//
//  «si por ejemplo agarro 25 tableros, esos 25 tableros me los diseña». Lo que llega de un modelo son áreas de
//  losa en planta (polígonos, m) con su piso, su espesor y sus cargas. Aquí:
//
//    1. EL TABLERO EN PLANTA (TableroEnPlanta): el rectángulo que lo contiene (los lados paralelos a X y a Y). Si el
//       polígono no es un rectángulo con los lados en X y Y (un trapecio, una L, un rectángulo girado), se usa el
//       rectángulo que lo contiene y se avisa (3.4.2.1 a: «los tableros son aproximadamente rectangulares»).
//    2. PARTIR POR LOS APOYOS (Partir): un área que cubre varios tableros (dibujada de un solo trazo sobre las trabes)
//       se parte por las líneas de apoyo (trabes y muros de ese piso) que la cruzan de lado a lado.
//    3. LA CONTINUIDAD DE LOS BORDES (Continuidad): un borde es continuo si otro tablero de losa del mismo piso
//       comparte al menos la mitad de su largo (del otro lado de la misma línea, a 2 cm); si no, discontinuo. El
//       usuario lo puede cambiar borde por borde.
//    4. EL DISEÑO (DisenoDeTableros.Disenar): cada tablero con DisenoDeLosaPerimetral (tabla 3.4.2.1, flexión con
//       el peralte de cada lecho, esquinas, cortante, espesor mínimo), en dos pasadas: la primera da los negativos
//       de cada tablero con sus coeficientes; la segunda revisa 3.4.2.1 c) y distribuye el desequilibrio (3.4.3.1)
//       con el vecino de cada borde continuo (el que comparte más largo).
//    5. LOS IGUALES (Agrupar): tableros con los mismos claros, espesor, bordes y cargas dan el mismo diseño; se
//       juntan en un grupo para no repetirlos en la tabla ni en la memoria.
//
//  LAS FLECHAS no entran en el estado del lote: la hoja FLECHAS del libro ya las calcula («eso no lo toques porque
//  ya funciona»). Con h menor que el de la tabla 6.7.3.1.2 el tablero dice «revisar la flecha en la hoja FLECHAS»
//  (RequiereFlecha) y no cuenta como NO CUMPLE aquí.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Un lado de un tablero en planta, por los ejes globales.</summary>
public enum LadoEnPlanta
{
    /// <summary>El de y mínima.</summary>
    Sur,

    /// <summary>El de y máxima.</summary>
    Norte,

    /// <summary>El de x mínima.</summary>
    Oeste,

    /// <summary>El de x máxima.</summary>
    Este
}

/// <summary>Un punto en planta, m.</summary>
public readonly record struct PuntoEnPlanta(double X, double Y);

/// <summary>Una línea de apoyo en planta (una trabe o la cara superior de un muro), m.</summary>
public readonly record struct ApoyoEnPlanta(PuntoEnPlanta A, PuntoEnPlanta B, string Piso);

/// <summary>Un tablero de losa en planta, como sale del modelo.</summary>
public sealed record TableroEnPlanta
{
    /// <summary>Su nombre en la tabla («T-1»).</summary>
    public required string Id { get; init; }

    /// <summary>El piso del modelo.</summary>
    public string Piso { get; init; } = string.Empty;

    /// <summary>La elevación del piso, m.</summary>
    public double Elevacion { get; init; }

    /// <summary>Las áreas del modelo de donde sale (una, o la que se partió).</summary>
    public IReadOnlyList<string> Areas { get; init; } = Array.Empty<string>();

    /// <summary>La propiedad de área del modelo.</summary>
    public string Propiedad { get; init; } = string.Empty;

    /// <summary>El rectángulo, m.</summary>
    public required double X0 { get; init; }

    public required double Y0 { get; init; }

    public required double X1 { get; init; }

    public required double Y1 { get; init; }

    /// <summary>El polígono del modelo, m (para el dibujo).</summary>
    public IReadOnlyList<PuntoEnPlanta> Poligono { get; init; } = Array.Empty<PuntoEnPlanta>();

    /// <summary>El polígono es un rectángulo con los lados en X y Y.</summary>
    public bool Rectangular { get; init; } = true;

    /// <summary>Espesor de la propiedad, cm (0 si no se supo).</summary>
    public double Espesor { get; init; }

    /// <summary>Largo en X, m.</summary>
    public double LadoX => X1 - X0;

    /// <summary>Largo en Y, m.</summary>
    public double LadoY => Y1 - Y0;

    /// <summary>El claro largo va en X.</summary>
    public bool LargoEnX => LadoX >= LadoY;

    /// <summary>El centro, m.</summary>
    public PuntoEnPlanta Centro => new((X0 + X1) / 2, (Y0 + Y1) / 2);
}

/// <summary>Lo que se sabe de un borde del tablero: si es continuo y con quién.</summary>
/// <param name="Continuo">Otro tablero de losa del mismo piso comparte al menos la mitad del borde.</param>
/// <param name="Vecino">El tablero que comparte más largo (null si ninguno).</param>
/// <param name="Compartido">La fracción del borde que comparte con otros tableros, 0 a 1.</param>
public sealed record BordeEnPlanta(bool Continuo, string? Vecino, double Compartido);

/// <summary>La geometría de los tableros: rectángulos, partir por los apoyos, continuidad y grupos.</summary>
public static class GeometriaDeTableros
{
    /// <summary>A qué distancia dos bordes son la misma línea, m.</summary>
    public const double Tolerancia = 0.02;

    /// <summary>La fracción del borde que tiene que compartir con otros tableros para ser continuo.</summary>
    public const double FraccionContinua = 0.5;

    /// <summary>El rectángulo que contiene al polígono y si el polígono es ese rectángulo (área ≥ 97 % y lados en X y Y).</summary>
    public static (double X0, double Y0, double X1, double Y1, bool Rectangular) Rectangulo(IReadOnlyList<PuntoEnPlanta> p)
    {
        if (p.Count < 3)
        {
            return (0, 0, 0, 0, false);
        }

        var x0 = p.Min(q => q.X);
        var x1 = p.Max(q => q.X);
        var y0 = p.Min(q => q.Y);
        var y1 = p.Max(q => q.Y);
        var caja = (x1 - x0) * (y1 - y0);
        var area = Math.Abs(AreaConSigno(p));
        var ejes = true;

        for (var i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];

            if (Math.Abs(a.X - b.X) > Tolerancia && Math.Abs(a.Y - b.Y) > Tolerancia)
            {
                ejes = false;
            }
        }

        return (x0, y0, x1, y1, caja > 1e-9 && ejes && area >= 0.97 * caja);
    }

    /// <summary>El área con signo de un polígono (fórmula del agrimensor), m².</summary>
    public static double AreaConSigno(IReadOnlyList<PuntoEnPlanta> p)
    {
        var s = 0.0;

        for (var i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            s += (a.X * b.Y) - (b.X * a.Y);
        }

        return s / 2;
    }

    /// <summary>
    /// Parte un tablero por las líneas de apoyo paralelas a X o a Y que lo cruzan de lado a lado (al menos 95 % de su
    /// ancho, por dentro y a más de 10 cm de sus bordes). Los trozos se llaman como el tablero con «-1», «-2»...
    /// Un tablero que no es rectangular no se parte.
    /// </summary>
    public static IReadOnlyList<TableroEnPlanta> Partir(TableroEnPlanta t, IEnumerable<ApoyoEnPlanta> apoyos)
    {
        if (!t.Rectangular)
        {
            return new[] { t };
        }

        const double margen = 0.10;
        var xs = new List<double>();
        var ys = new List<double>();

        foreach (var a in apoyos)
        {
            if (Math.Abs(a.A.X - a.B.X) <= Tolerancia)
            {
                // Una línea en Y (x constante).
                var x = (a.A.X + a.B.X) / 2;
                var cubre = Solape(Math.Min(a.A.Y, a.B.Y), Math.Max(a.A.Y, a.B.Y), t.Y0, t.Y1);

                if (x > t.X0 + margen && x < t.X1 - margen && cubre >= 0.95 * t.LadoY)
                {
                    xs.Add(x);
                }
            }
            else if (Math.Abs(a.A.Y - a.B.Y) <= Tolerancia)
            {
                var y = (a.A.Y + a.B.Y) / 2;
                var cubre = Solape(Math.Min(a.A.X, a.B.X), Math.Max(a.A.X, a.B.X), t.X0, t.X1);

                if (y > t.Y0 + margen && y < t.Y1 - margen && cubre >= 0.95 * t.LadoX)
                {
                    ys.Add(y);
                }
            }
        }

        var cx = Cortes(t.X0, t.X1, xs);
        var cy = Cortes(t.Y0, t.Y1, ys);

        if (cx.Count == 2 && cy.Count == 2)
        {
            return new[] { t };
        }

        var res = new List<TableroEnPlanta>();
        var n = 0;

        for (var j = 0; j + 1 < cy.Count; j++)
        {
            for (var i = 0; i + 1 < cx.Count; i++)
            {
                n++;
                var (a0, a1, b0, b1) = (cx[i], cx[i + 1], cy[j], cy[j + 1]);
                res.Add(t with
                {
                    Id = t.Id + "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    X0 = a0, X1 = a1, Y0 = b0, Y1 = b1,
                    Poligono = new[] { new PuntoEnPlanta(a0, b0), new PuntoEnPlanta(a1, b0), new PuntoEnPlanta(a1, b1), new PuntoEnPlanta(a0, b1) },
                });
            }
        }

        return res;
    }

    private static List<double> Cortes(double desde, double hasta, List<double> dentro)
    {
        var res = new List<double> { desde };

        foreach (var v in dentro.OrderBy(v => v))
        {
            if (v - res[^1] > Tolerancia)
            {
                res.Add(v);
            }
        }

        if (hasta - res[^1] > Tolerancia)
        {
            res.Add(hasta);
        }
        else
        {
            res[^1] = hasta;
        }

        return res;
    }

    /// <summary>Lo que se traslapan dos intervalos, m.</summary>
    public static double Solape(double a0, double a1, double b0, double b1) => Math.Max(0, Math.Min(a1, b1) - Math.Max(a0, b0));

    /// <summary>
    /// La continuidad de los cuatro lados de cada tablero con los demás tableros de su mismo piso (ver el encabezado):
    /// por el Id del tablero, cada lado con su BordeEnPlanta.
    /// </summary>
    public static Dictionary<string, Dictionary<LadoEnPlanta, BordeEnPlanta>> Continuidad(IReadOnlyList<TableroEnPlanta> tableros)
    {
        var res = new Dictionary<string, Dictionary<LadoEnPlanta, BordeEnPlanta>>(StringComparer.Ordinal);

        foreach (var t in tableros)
        {
            var lados = new Dictionary<LadoEnPlanta, BordeEnPlanta>();

            foreach (var lado in Enum.GetValues<LadoEnPlanta>())
            {
                var largo = lado is LadoEnPlanta.Sur or LadoEnPlanta.Norte ? t.LadoX : t.LadoY;
                var total = 0.0;
                string? mejor = null;
                var mejorSolape = 0.0;

                foreach (var o in tableros)
                {
                    if (ReferenceEquals(o, t) || o.Id == t.Id || !string.Equals(o.Piso, t.Piso, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var s = lado switch
                    {
                        LadoEnPlanta.Sur when Math.Abs(o.Y1 - t.Y0) <= Tolerancia => Solape(o.X0, o.X1, t.X0, t.X1),
                        LadoEnPlanta.Norte when Math.Abs(o.Y0 - t.Y1) <= Tolerancia => Solape(o.X0, o.X1, t.X0, t.X1),
                        LadoEnPlanta.Oeste when Math.Abs(o.X1 - t.X0) <= Tolerancia => Solape(o.Y0, o.Y1, t.Y0, t.Y1),
                        LadoEnPlanta.Este when Math.Abs(o.X0 - t.X1) <= Tolerancia => Solape(o.Y0, o.Y1, t.Y0, t.Y1),
                        _ => 0,
                    };

                    if (s <= Tolerancia)
                    {
                        continue;
                    }

                    total += s;

                    if (s > mejorSolape)
                    {
                        (mejor, mejorSolape) = (o.Id, s);
                    }
                }

                var f = largo > 1e-9 ? Math.Min(1, total / largo) : 0;
                lados[lado] = new BordeEnPlanta(f >= FraccionContinua - 1e-9, mejor, f);
            }

            res[t.Id] = lados;
        }

        return res;
    }

    /// <summary>El lado del vecino que toca este lado.</summary>
    public static LadoEnPlanta Opuesto(LadoEnPlanta l) => l switch
    {
        LadoEnPlanta.Sur => LadoEnPlanta.Norte,
        LadoEnPlanta.Norte => LadoEnPlanta.Sur,
        LadoEnPlanta.Oeste => LadoEnPlanta.Este,
        _ => LadoEnPlanta.Oeste,
    };

    /// <summary>
    /// El borde del tablero de la tabla 3.4.2.1 (claro largo horizontal) que es ese lado en planta: con el largo en X,
    /// el sur es el largo inferior y el norte el superior; con el largo en Y (girado), el este es el largo inferior, el
    /// oeste el superior, el sur el corto izquierdo y el norte el derecho.
    /// </summary>
    public static BordeDeTablero Borde(bool largoEnX, LadoEnPlanta l) => largoEnX
        ? l switch
        {
            LadoEnPlanta.Sur => BordeDeTablero.LargoInferior,
            LadoEnPlanta.Norte => BordeDeTablero.LargoSuperior,
            LadoEnPlanta.Oeste => BordeDeTablero.CortoIzquierdo,
            _ => BordeDeTablero.CortoDerecho,
        }
        : l switch
        {
            LadoEnPlanta.Este => BordeDeTablero.LargoInferior,
            LadoEnPlanta.Oeste => BordeDeTablero.LargoSuperior,
            LadoEnPlanta.Sur => BordeDeTablero.CortoIzquierdo,
            _ => BordeDeTablero.CortoDerecho,
        };

    /// <summary>El lado en planta de un borde de la tabla (lo contrario de Borde).</summary>
    public static LadoEnPlanta Lado(bool largoEnX, BordeDeTablero b) =>
        Enum.GetValues<LadoEnPlanta>().First(l => Borde(largoEnX, l) == b);

    /// <summary>Los nombres de los lados como se escriben.</summary>
    public static string Nombre(LadoEnPlanta l) => l switch
    {
        LadoEnPlanta.Sur => "sur (y mín)",
        LadoEnPlanta.Norte => "norte (y máx)",
        LadoEnPlanta.Oeste => "oeste (x mín)",
        _ => "este (x máx)",
    };
}

/// <summary>Los datos de diseño que valen para todos los tableros del lote (cada tablero puede cambiar los suyos).</summary>
public sealed record ParametrosDeTableros
{
    /// <summary>f'c, kg/cm².</summary>
    public double Fc { get; init; } = 250;

    /// <summary>fy, kg/cm².</summary>
    public double Fy { get; init; } = 4200;

    /// <summary>Recubrimiento libre, cm.</summary>
    public double Recubrimiento { get; init; } = 2.0;

    /// <summary>Las varillas que se pueden usar («#3», «#4»); vacío: las usuales (#3 a #5).</summary>
    public IReadOnlyList<double> Varillas { get; init; } = Array.Empty<double>();

    /// <summary>Ancho de las vigas o muros de apoyo, cm.</summary>
    public double AnchoDeApoyos { get; init; } = 15;

    /// <summary>Losa colada monolíticamente con sus apoyos (caso I).</summary>
    public bool Monolitico { get; init; } = true;

    /// <summary>αfm de las vigas del tablero (tabla 6.7.3.1.2).</summary>
    public double AlfaFm { get; init; } = 2.5;

    /// <summary>Peso volumétrico del concreto, kg/m³.</summary>
    public double PesoDelConcreto { get; init; } = 2400;

    /// <summary>Factor de carga muerta (grupo B 1.3, A 1.5).</summary>
    public double FactorCM { get; init; } = 1.3;

    /// <summary>Factor de carga viva (grupo B 1.5, A 1.7).</summary>
    public double FactorCV { get; init; } = 1.5;

    /// <summary>Espesor para todos los tableros, cm (null: el de su propiedad del modelo).</summary>
    public double? Espesor { get; init; }

    /// <summary>La exposición (tabla 4.13.3.1), null: solo 4.13.2.2 b).</summary>
    public ExposicionDeLosa? Exposicion { get; init; }

    /// <summary>Las varillas del catálogo que se pueden usar.</summary>
    public IReadOnlyList<VarillaCorrugada>? VarillasDelCatalogo =>
        Varillas.Count == 0 ? null : Varillas.Select(v => CatalogoVarillas.Todas.FirstOrDefault(c => Math.Abs(c.Octavos - v) < 1e-9)).OfType<VarillaCorrugada>().ToList() is { Count: > 0 } l ? l : null;
}

/// <summary>Un tablero del lote, listo para diseñar: su planta, sus cargas, sus bordes y lo que se le cambió.</summary>
public sealed record TableroDelLote
{
    public required TableroEnPlanta Planta { get; init; }

    /// <summary>Carga muerta adicional al peso propio, kg/m² (sin factorizar).</summary>
    public double CargaMuerta { get; init; }

    /// <summary>Carga viva máxima Wm, kg/m².</summary>
    public double CargaViva { get; init; }

    /// <summary>Carga viva media W, kg/m² (solo para la flecha: informativa aquí).</summary>
    public double CargaVivaMedia { get; init; }

    /// <summary>Los lados discontinuos (los demás son continuos).</summary>
    public IReadOnlySet<LadoEnPlanta> Discontinuos { get; init; } = new HashSet<LadoEnPlanta>();

    /// <summary>Los parámetros de este tablero (los del lote con lo que se le cambió).</summary>
    public required ParametrosDeTableros Parametros { get; init; }

    /// <summary>El vecino de cada lado continuo (de la geometría).</summary>
    public IReadOnlyDictionary<LadoEnPlanta, string> Vecinos { get; init; } = new Dictionary<LadoEnPlanta, string>();

    /// <summary>
    /// Ronda 28: los momentos del análisis del modelo (ETABS o SAP2000, con la combinación de CadLink), kg-cm/m, con los bordes del
    /// tablero (el claro corto y el largo como en Tablero()); en cada lugar se diseña con el mayor de estos y los de la tabla. Null = solo la tabla.
    /// </summary>
    public MomentosDeTablero? MomentosDelModelo { get; init; }

    /// <summary>El espesor de diseño, cm: el del tablero, el del lote o el del modelo (o 10 cm si no se supo).</summary>
    public double Espesor => Parametros.Espesor ?? (Planta.Espesor > 0 ? Planta.Espesor : 10);

    /// <summary>El tablero de la tabla 3.4.2.1, sin vecinos.</summary>
    public TableroPerimetral Tablero()
    {
        var p = Parametros;
        var largoEnX = Planta.LargoEnX;
        return new TableroPerimetral
        {
            Nombre = Planta.Id,
            ClaroCorto = Math.Min(Planta.LadoX, Planta.LadoY) * 100,
            ClaroLargo = Math.Max(Planta.LadoX, Planta.LadoY) * 100,
            AnchoDeApoyos = p.AnchoDeApoyos,
            Espesor = Espesor,
            BordesDiscontinuos = Discontinuos.Select(l => GeometriaDeTableros.Borde(largoEnX, l)).ToList(),
            Monolitico = p.Monolitico,
            CargaMuerta = CargaMuerta,
            CargaViva = CargaViva,
            CargaVivaMedia = CargaVivaMedia,
            Concreto = new MaterialConcreto(p.Fc),
            Acero = new MaterialAcero(p.Fy),
            Recubrimiento = p.Recubrimiento,
            Exposicion = p.Exposicion,
            FactorDeCargaMuerta = p.FactorCM,
            FactorDeCargaViva = p.FactorCV,
            PesoDelConcreto = p.PesoDelConcreto,
            AlfaFm = p.AlfaFm,
        };
    }

    /// <summary>Lo que hace igual a dos tableros para el diseño (claros al cm, espesor, bordes, cargas y parámetros).</summary>
    public string Clave
    {
        get
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var t = Tablero();
            var bordes = string.Join(",", t.BordesDiscontinuos.OrderBy(b => b));
            var p = Parametros;
            return string.Join("|", Math.Round(t.ClaroCorto).ToString(inv), Math.Round(t.ClaroLargo).ToString(inv), t.Espesor.ToString("0.##", inv), bordes,
                CargaMuerta.ToString("0.#", inv), CargaViva.ToString("0.#", inv), p.Fc.ToString(inv), p.Fy.ToString(inv), p.Recubrimiento.ToString(inv),
                string.Join("/", p.Varillas), p.AnchoDeApoyos.ToString(inv), p.Monolitico ? "I" : "II", p.AlfaFm.ToString(inv), p.FactorCM.ToString(inv), p.FactorCV.ToString(inv));
        }
    }
}

/// <summary>El diseño de un tablero del lote.</summary>
public sealed class TableroDisenado
{
    public required TableroDelLote Datos { get; init; }

    public required TableroPerimetral Tablero { get; init; }

    public required ResultadoDeLosaPerimetral Resultado { get; init; }

    /// <summary>Ronda 28: los de la tabla 3.4.2.1 con la distribución entre vecinos (sin los del modelo), kg-cm/m.</summary>
    public MomentosDeTablero? MomentosDeLaTabla { get; init; }

    /// <summary>Ronda 28: los del modelo con que se comparó (Datos.MomentosDelModelo), o null.</summary>
    public MomentosDeTablero? MomentosDelModelo => Datos.MomentosDelModelo;

    /// <summary>Las revisiones que cuentan para el estado del lote: todas menos la flecha (la calcula la hoja FLECHAS).</summary>
    public IReadOnlyList<Revision> Revisiones => Resultado.Revisiones.Where(r => !EsDeFlecha(r)).ToList();

    public bool Cumple => Revisiones.All(r => r.Cumple);

    /// <summary>h menor que el de la tabla 6.7.3.1.2: la flecha se revisa en la hoja FLECHAS.</summary>
    public bool RequiereFlecha => Resultado.EspesorMinimo is not double hm || Tablero.Espesor < hm - 1e-9;

    /// <summary>La revisión con la mayor D/C (sin la flecha).</summary>
    public Revision? Gobierna => Revisiones.Count == 0 ? null : Revisiones.MaxBy(r => r.Indice);

    /// <summary>La D/C mayor.</summary>
    public double DemandaCapacidad => Gobierna?.Indice ?? 0;

    internal static bool EsDeFlecha(Revision r) => r.Concepto.StartsWith("Flecha", StringComparison.Ordinal);
}

/// <summary>Un grupo de tableros iguales (Agrupar).</summary>
/// <param name="Nombre">«TIPO 1».</param>
/// <param name="Tableros">Los del grupo, el primero es el que se muestra.</param>
public sealed record GrupoDeTableros(string Nombre, IReadOnlyList<TableroDisenado> Tableros)
{
    public TableroDisenado Tipico => Tableros[0];
}

/// <summary>El diseño por lotes de los tableros de losa maciza perimetralmente apoyada.</summary>
public static class DisenoDeTableros
{
    /// <summary>
    /// Diseña todos los tableros: primero los negativos de cada uno con la tabla 3.4.2.1; luego cada uno con el vecino
    /// de cada borde continuo (3.4.2.1 c y 3.4.3.1) y el armado de menos acero (DisenoDeLosaPerimetral.Disenar).
    /// </summary>
    public static IReadOnlyList<TableroDisenado> Disenar(IReadOnlyList<TableroDelLote> lote)
    {
        ArgumentNullException.ThrowIfNull(lote);
        var solos = lote.ToDictionary(t => t.Planta.Id, t => (Datos: t, Tablero: t.Tablero()), StringComparer.Ordinal);
        var momentos = new Dictionary<string, MomentosDeTablero>(StringComparer.Ordinal);

        foreach (var (id, x) in solos)
        {
            if (x.Tablero.ClaroCorto > 0 && x.Tablero.ClaroLargo > 0)
            {
                momentos[id] = CoeficientesDeTablero.Momentos(x.Tablero);
            }
        }

        var res = new List<TableroDisenado>();

        foreach (var d in lote)
        {
            var t = solos[d.Planta.Id].Tablero;
            var vecinos = new List<VecinoDeBorde>();

            foreach (var (lado, otro) in d.Vecinos)
            {
                if (d.Discontinuos.Contains(lado) || !solos.TryGetValue(otro, out var v) || !momentos.TryGetValue(otro, out var mv))
                {
                    continue;
                }

                var bordeDelOtro = GeometriaDeTableros.Borde(v.Datos.Planta.LargoEnX, GeometriaDeTableros.Opuesto(lado));

                // El vecino solo reparte si ese borde también es continuo para él.
                if (v.Datos.Discontinuos.Contains(GeometriaDeTableros.Opuesto(lado)))
                {
                    continue;
                }

                var dv = v.Tablero.Espesor - v.Tablero.Recubrimiento - 0.635;
                vecinos.Add(new VecinoDeBorde(GeometriaDeTableros.Borde(d.Planta.LargoEnX, lado), mv.Negativo(bordeDelOtro), dv, v.Tablero.A1));
            }

            var con = t with { Vecinos = vecinos };
            var r = DisenoDeLosaPerimetral.Disenar(con, null, d.Parametros.VarillasDelCatalogo, d.MomentosDelModelo);
            var tabla = con.ClaroCorto > 0 && con.ClaroLargo > 0 && con.ClaroCorto <= con.ClaroLargo ? DisenoDeLosaPerimetral.MomentosConVecinos(con) : r.Momentos;
            res.Add(new TableroDisenado { Datos = d, Tablero = con, Resultado = r, MomentosDeLaTabla = tabla });
        }

        return res;
    }

    /// <summary>Junta los tableros con la misma Clave y el mismo armado, en el orden en que aparecen.</summary>
    public static IReadOnlyList<GrupoDeTableros> Agrupar(IReadOnlyList<TableroDisenado> tableros)
    {
        var grupos = new List<(string Clave, List<TableroDisenado> Lista)>();

        foreach (var t in tableros)
        {
            var clave = t.Datos.Clave + "#" + Armado(t.Resultado.Armado);
            var g = grupos.FirstOrDefault(x => x.Clave == clave);

            if (g.Lista is null)
            {
                grupos.Add((clave, new List<TableroDisenado> { t }));
            }
            else
            {
                g.Lista.Add(t);
            }
        }

        return grupos.Select((g, i) => new GrupoDeTableros("TIPO " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), g.Lista)).ToList();
    }

    /// <summary>El armado para la tabla: «#3 @ 22.5 en los dos lechos y todos los bordes» si todas las mallas son iguales; si no, cada una.</summary>
    public static string ArmadoCorto(ArmadoDeLosaPerimetral a)
    {
        var mallas = new[] { a.InferiorCorto, a.InferiorLargo, a.BordeLargoSuperior, a.BordeLargoInferior, a.BordeCortoIzquierdo, a.BordeCortoDerecho }.OfType<MallaDeLosa>().ToList();
        var esquina = a.EsquinaSuperior is { } es ? " · esquinas " + es.Texto : string.Empty;
        return mallas.Select(m => m.Texto).Distinct().Count() == 1
            ? mallas[0].Texto + " abajo y arriba en los bordes" + esquina
            : DisenoDeTableros.Armado(a);
    }

    /// <summary>El armado en una línea («inf. corto #3 @ 20 · inf. largo #3 @ 25 · …»).</summary>
    public static string Armado(ArmadoDeLosaPerimetral a)
    {
        var partes = new List<string> { "inf. corto " + a.InferiorCorto.Texto, "inf. largo " + a.InferiorLargo.Texto };
        void Sup(string n, MallaDeLosa? m)
        {
            if (m is not null)
            {
                partes.Add(n + " " + m.Texto);
            }
        }

        Sup("sup. borde largo sup.", a.BordeLargoSuperior);
        Sup("sup. borde largo inf.", a.BordeLargoInferior);
        Sup("sup. borde corto izq.", a.BordeCortoIzquierdo);
        Sup("sup. borde corto der.", a.BordeCortoDerecho);
        Sup("esquina", a.EsquinaSuperior);
        return string.Join(" · ", partes);
    }
}
