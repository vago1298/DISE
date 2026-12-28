using System.Globalization;
using CadLink.Diseno.Concreto.Columnas;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  EL DIAGRAMA DE INTERACCIÓN 3D: LA MALLA DE LA SUPERFICIE Y LAS DEMANDAS
//
//  Lo que se dibuja de la superficie de interacción P–Mx–My de una sección armada
//  (SuperficieDeInteraccion: NTC-Concreto 2023, 3.6, 3.8.2 y 5.3.2) y de las demandas que se revisan
//  contra ella. Sirve igual para columnas y para muros de concreto armado: los dos son una
//  SeccionArmada. Unidades del motor: kg y kg-cm, P positiva en compresión, Mx positivo comprime la
//  cara +y y My la +x.
//
//  LA MALLA. Cada meridiano de la superficie (una inclinación del eje neutro) es una fila de la
//  malla, de la compresión a la tensión, como en el original. El motor trae en cada meridiano los
//  puntos que necesita su cuenta (muy juntos en la zona comprimida, de donde sale el tope, y
//  espaciados en tensión); para dibujar se remuestrean por longitud de arco en las coordenadas de
//  la escena (M/Mmáx y 1.4·P/Pmáx), con el mismo número de puntos en todos los meridianos, para que
//  cada cuadrilátero una puntos de la misma posición relativa en dos meridianos vecinos.
//  En la superficie de diseño cada meridiano se remuestrea en dos tramos: el tope plano de 5.3.2
//  (de la compresión pura a donde el meridiano deja PR,máx) y el resto, con el mismo número de
//  puntos en el tope en todos los meridianos. Así la orilla del tope es un anillo de la malla y no se
//  redondea entre dos muestras. La malla se cierra uniendo el último meridiano con el primero (no se
//  repite el primero). Los polos (la compresión pura y la tensión pura) son el mismo punto en todos
//  los meridianos: los cuadriláteros que los tocan son triángulos.
//
//  LAS DEMANDAS. Cada una con su relación D/C radial (SuperficieDeInteraccion.RelacionRadial: el rayo
//  del origen a la demanda hasta la superficie, 5.3.1 y 5.4.1.1) y el contorno Mx–My de la
//  superficie a su Pu, el que dibuja el panel de al lado (ContornoDelDiagrama).
//
//  LA ESCALA DE LA ESCENA. La vista 3D dibuja x = Mx/MomentoMaximo, y = My/MomentoMaximo y
//  z = 1.4·P/CargaMaxima, con el mayor |M| y la mayor |P| de la malla y de las demandas: todo cabe en
//  la caja [−1, 1] × [−1, 1] × [−1.4, 1.4], como en el original.
//
//  Adaptado de desktop_app/src/components/views/graficosComunes.tsx (SuperficieInteraccion,
//  InteraccionBiaxial y ContornoCombinacionSvg) de STRUCTURAL DESIGN (© 2026 Luis Maldonado de la
//  Torre, licencia MIT; ver AGRADECIMIENTOS.md).
// ============================================================================

/// <summary>Una demanda para el diagrama: kg y kg-cm, en la convención del motor.</summary>
/// <param name="Nombre">Cómo se llama: «C3 (N1) · COMB1 · abajo».</param>
/// <param name="Pu">Carga axial, kg (compresión positiva).</param>
/// <param name="Mux">Momento alrededor de x, kg-cm (positivo comprime la cara +y).</param>
/// <param name="Muy">Momento alrededor de y, kg-cm (positivo comprime la cara +x).</param>
public sealed record DemandaDeInteraccion(string Nombre, double Pu, double Mux, double Muy);

/// <summary>Un punto de la malla de la superficie: kg y kg-cm.</summary>
/// <param name="P">Carga axial, kg.</param>
/// <param name="Mx">Momento alrededor de x, kg-cm.</param>
/// <param name="My">Momento alrededor de y, kg-cm.</param>
public readonly record struct PuntoDeMalla(double P, double Mx, double My);

/// <summary>
/// Una demanda revisada: su relación D/C radial (SuperficieDeInteraccion.RelacionRadial con el tipo
/// del diagrama) y el contorno Mx–My de la superficie a su Pu (vacío si la Pu queda fuera).
/// </summary>
/// <param name="Demanda">La demanda.</param>
/// <param name="Relacion">Demanda/capacidad sobre el rayo desde el origen (infinita si la sección no resiste momento en esa dirección).</param>
/// <param name="Contorno">El contorno a su Pu: un punto por meridiano, kg-cm.</param>
public sealed record DemandaEvaluada(DemandaDeInteraccion Demanda, double Relacion, IReadOnlyList<MomentosXY> Contorno)
{
    /// <summary>¿Cumple? D/C ≤ 1.</summary>
    public bool Cumple => Relacion <= 1.0;

    /// <summary>«COMB1 · Pu = 123.4 t · Mx = 5.60 t·m · My = −7.80 t·m · D/C 0.85».</summary>
    public string Etiqueta =>
        $"{Demanda.Nombre} · Pu = {Formato.Toneladas(Demanda.Pu)} t · Mx = {Formato.TonMetro(Demanda.Mux)} t·m · "
        + $"My = {Formato.TonMetro(Demanda.Muy)} t·m · D/C {Formato.Relacion(Relacion)}";
}

/// <summary>
/// El diagrama de interacción 3D de una sección armada: la malla de su superficie (nominal, de
/// diseño o probable) y las demandas revisadas contra ella. Es inmutable: se puede armar fuera del
/// hilo de la ventana y dibujar con cualquier <see cref="VistaDelDiagrama3D"/>.
/// </summary>
public sealed class DiagramaDeInteraccion3D
{
    /// <summary>La altura de la escena: z = 1.4·P/<see cref="CargaMaxima"/>, como en el original.</summary>
    public const double AlturaDeLaEscena = 1.4;

    private GeometriaDelDiagrama? _geometria;

    /// <summary>Arma la superficie (SuperficieDeInteraccion con esos meridianos) y revisa las demandas.</summary>
    /// <param name="seccion">La sección armada (columna o muro de concreto armado).</param>
    /// <param name="demandas">Las demandas, kg y kg-cm.</param>
    /// <param name="tipo">La superficie que se dibuja y contra la que se revisa.</param>
    /// <param name="meridianos">Inclinaciones del eje neutro en la vuelta (36: cada 10°; el motor no baja de 8).</param>
    /// <param name="puntosPorMeridiano">Puntos de cada fila de la malla (no menos de 4).</param>
    /// <param name="titulo">Para la ventana: «C3 (N1) · 40 × 60 · 10#6».</param>
    public DiagramaDeInteraccion3D(
        SeccionArmada seccion, IEnumerable<DemandaDeInteraccion> demandas, TipoDeResistencia tipo = TipoDeResistencia.Diseno,
        int meridianos = 36, int puntosPorMeridiano = 32, string titulo = "")
        : this(seccion, ArmarSuperficie(seccion, meridianos), tipo, null, puntosPorMeridiano, demandas, titulo)
    {
    }

    // «evaluadas»: las demandas ya revisadas (ConRelaciones); si vienen, «demandas» no se usa.
    private DiagramaDeInteraccion3D(
        SeccionArmada seccion, SuperficieDeInteraccion superficie, TipoDeResistencia tipo, IReadOnlyList<IReadOnlyList<PuntoDeMalla>>? malla,
        int puntosPorMeridiano, IEnumerable<DemandaDeInteraccion> demandas, string titulo, IReadOnlyList<DemandaEvaluada>? evaluadas = null)
    {
        ArgumentNullException.ThrowIfNull(demandas);

        if (!Enum.IsDefined(tipo))
        {
            throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "No es un tipo de resistencia.");
        }

        Seccion = seccion;
        Superficie = superficie;
        Tipo = tipo;
        Titulo = titulo ?? string.Empty;
        Malla = malla ?? ArmarMalla(superficie, tipo, Math.Max(4, puntosPorMeridiano));

        var lista = new List<DemandaEvaluada>();

        if (evaluadas is not null)
        {
            lista.AddRange(evaluadas);
        }
        else
        {
            foreach (var d in demandas)
            {
                lista.Add(Evaluar(d));
            }
        }

        Demandas = lista.AsReadOnly();

        for (var i = 0; i < lista.Count; i++)
        {
            if (IndiceDelGobernante is not int g || lista[i].Relacion > lista[g].Relacion)
            {
                IndiceDelGobernante = i;
            }
        }

        Gobernante = IndiceDelGobernante is int k ? lista[k] : null;

        var momento = Malla.SelectMany(f => f).Select(q => Math.Max(Math.Abs(q.Mx), Math.Abs(q.My)))
            .Concat(lista.Select(x => Math.Max(Math.Abs(x.Demanda.Mux), Math.Abs(x.Demanda.Muy))));
        var carga = Malla.SelectMany(f => f).Select(q => Math.Abs(q.P)).Concat(lista.Select(x => Math.Abs(x.Demanda.Pu)));
        MomentoMaximo = Math.Max(1e-6, momento.Max());
        CargaMaxima = Math.Max(1e-6, carga.Max());
        Resumen = ArmarResumen();
    }

    /// <summary>La sección.</summary>
    public SeccionArmada Seccion { get; }

    /// <summary>La superficie de interacción del motor.</summary>
    public SuperficieDeInteraccion Superficie { get; }

    /// <summary>Nominal, de diseño o probable.</summary>
    public TipoDeResistencia Tipo { get; }

    /// <summary>El título que se le dio.</summary>
    public string Titulo { get; }

    /// <summary>
    /// [meridiano][punto], de la compresión a la tensión, con el mismo número de puntos en todos los
    /// meridianos (remuestreados por longitud de arco en las coordenadas de la escena). La malla se
    /// cierra uniendo el último meridiano con el primero (no se repite el primero).
    /// </summary>
    public IReadOnlyList<IReadOnlyList<PuntoDeMalla>> Malla { get; }

    /// <summary>Las demandas revisadas, en el orden en que llegaron.</summary>
    public IReadOnlyList<DemandaEvaluada> Demandas { get; }

    /// <summary>La de mayor D/C (la primera si empatan), o null sin demandas.</summary>
    public DemandaEvaluada? Gobernante { get; }

    /// <summary>El índice de <see cref="Gobernante"/> en <see cref="Demandas"/> (la que se resalta al abrir), o null sin demandas.</summary>
    public int? IndiceDelGobernante { get; }

    /// <summary>El mayor |Mx| o |My| de la malla y de las demandas, kg-cm: la unidad de x y y en la escena.</summary>
    public double MomentoMaximo { get; }

    /// <summary>La mayor |P| de la malla y de las demandas, kg: z = 1.4·P/CargaMaxima en la escena.</summary>
    public double CargaMaxima { get; }

    /// <summary>
    /// Renglones para mostrar junto al dibujo: qué superficie es, la sección (Ag, Ast, ρ, f'c, fy),
    /// la mayor compresión y la mayor tensión de la superficie, el número de demandas, cuántas no
    /// cumplen y la que gobierna.
    /// </summary>
    public IReadOnlyList<string> Resumen { get; }

    /// <summary>Lo que la vista 3D necesita de la malla en coordenadas de la escena (se arma la primera vez).</summary>
    internal GeometriaDelDiagrama Geometria => _geometria ??= new GeometriaDelDiagrama(this);

    /// <summary>Las mismas superficie y sección con otras demandas (sin volver a calcular la superficie ni la malla).</summary>
    public DiagramaDeInteraccion3D ConDemandas(IEnumerable<DemandaDeInteraccion> demandas) =>
        new(Seccion, Superficie, Tipo, Malla, Malla.Count > 0 ? Malla[0].Count : 4, demandas, Titulo);

    /// <summary>
    /// Las mismas demandas con las relaciones D/C dadas: las de una hoja de cálculo, para que el color
    /// de cada punto, la gobernante y el resumen digan lo mismo que su tabla. La relación i es la de la
    /// demanda i; las que vienen null (o que faltan al final de la lista) se quedan con la del motor
    /// (RelacionRadial). La superficie, la malla y el contorno a cada Pu no se vuelven a calcular.
    /// </summary>
    /// <param name="relaciones">Una por demanda, en su orden: cero o más (∞ si la hoja la da así), o null.</param>
    /// <exception cref="ArgumentException">Si hay más relaciones que demandas, o una es NaN o negativa.</exception>
    public DiagramaDeInteraccion3D ConRelaciones(IReadOnlyList<double?> relaciones)
    {
        ArgumentNullException.ThrowIfNull(relaciones);

        if (relaciones.Count > Demandas.Count)
        {
            throw new ArgumentException($"Vienen {relaciones.Count} relaciones D/C para {Demandas.Count} demandas.", nameof(relaciones));
        }

        var lista = new List<DemandaEvaluada>(Demandas.Count);

        for (var i = 0; i < Demandas.Count; i++)
        {
            var x = Demandas[i];

            if (i >= relaciones.Count || relaciones[i] is not double r)
            {
                lista.Add(x);
                continue;
            }

            if (double.IsNaN(r) || r < 0)
            {
                throw new ArgumentException($"La relación D/C de «{x.Demanda.Nombre}» debe ser un número de cero o más.", nameof(relaciones));
            }

            lista.Add(x with { Relacion = r });
        }

        return new(Seccion, Superficie, Tipo, Malla, Malla.Count > 0 ? Malla[0].Count : 4, Array.Empty<DemandaDeInteraccion>(), Titulo, lista);
    }

    private static SuperficieDeInteraccion ArmarSuperficie(SeccionArmada seccion, int meridianos)
    {
        ArgumentNullException.ThrowIfNull(seccion);
        return new SuperficieDeInteraccion(seccion, meridianos);
    }

    private DemandaEvaluada Evaluar(DemandaDeInteraccion d)
    {
        if (d is null)
        {
            throw new ArgumentException("Hay una demanda nula en la lista.", "demandas");
        }

        if (!double.IsFinite(d.Pu) || !double.IsFinite(d.Mux) || !double.IsFinite(d.Muy))
        {
            throw new ArgumentException($"La demanda «{d.Nombre}» trae un valor que no es un número.", "demandas");
        }

        return new DemandaEvaluada(d, Superficie.RelacionRadial(d.Pu, d.Mux, d.Muy, Tipo), Superficie.Contorno(d.Pu, Tipo));
    }

    private List<string> ArmarResumen()
    {
        var s = Seccion;
        var inv = CultureInfo.InvariantCulture;
        var (arriba, abajo) = Formato.Limites(Tipo);
        var lineas = new List<string>
        {
            Tipo switch
            {
                TipoDeResistencia.Nominal => "Superficie nominal: fy y FR = 1",
                TipoDeResistencia.Probable => "Superficie probable: 1.25fy y FR = 1 (8.2.4)",
                _ => "Superficie de diseño: FR de la tabla 3.8.2.2 y el tope de compresión de 5.3.2"
            },
            string.Create(inv, $"Sección: Ag = {s.Ag:0.#} cm² · Ast = {s.Ast:0.00} cm² · ρ = {s.Cuantia * 100:0.00} %"),
            string.Create(inv, $"f'c = {s.Concreto.Fc:0.#} kg/cm² · fy = {s.Acero.Fy:0.#} kg/cm²") + (s.Zunchos ? " · zunchos (14.7.4)" : string.Empty),
            $"{arriba} = {Formato.Toneladas(Superficie.Arriba(Tipo))} t · {abajo} = {Formato.Toneladas(Superficie.Abajo(Tipo))} t"
        };

        if (Demandas.Count == 0)
        {
            lineas.Add("Sin demandas");
            return lineas;
        }

        var malas = Demandas.Count(x => !x.Cumple);
        var cuantas = Demandas.Count.ToString(inv) + (Demandas.Count == 1 ? " demanda" : " demandas");
        var estado = malas == 0
            ? (Demandas.Count == 1 ? "cumple" : "todas cumplen")
            : malas.ToString(inv) + (malas == 1 ? " no cumple" : " no cumplen");
        lineas.Add(cuantas + " · " + estado);
        lineas.Add("Gobierna: " + Gobernante!.Etiqueta);
        return lineas;
    }

    /// <summary>La malla: cada meridiano remuestreado por longitud de arco (ver el encabezado).</summary>
    private static IReadOnlyList<IReadOnlyList<PuntoDeMalla>> ArmarMalla(SuperficieDeInteraccion s, TipoDeResistencia tipo, int puntos)
    {
        var crudos = s.Meridianos.Select(m => m.Puntos.Select(p => tipo switch
        {
            TipoDeResistencia.Nominal => new PuntoDeMalla(p.Pn, p.Mnx, p.Mny),
            TipoDeResistencia.Probable => new PuntoDeMalla(p.Ppr, p.Mprx, p.Mpry),
            _ => new PuntoDeMalla(p.PR, p.MRx, p.MRy)
        }).ToArray()).ToArray();

        // Las coordenadas de la escena con la escala de la propia superficie: la de las demandas
        // cambia con ellas, y la malla no debe depender de las demandas (ConDemandas la reusa).
        var todos = crudos.SelectMany(c => c).ToList();
        var escalaM = Math.Max(1e-9, todos.Max(q => Math.Max(Math.Abs(q.Mx), Math.Abs(q.My))));
        var escalaP = Math.Max(1e-9, todos.Max(q => Math.Abs(q.P)));
        var largos = crudos.Select(c => Acumulados(c, escalaM, escalaP)).ToArray();

        // El tope de 5.3.2: los primeros puntos de cada meridiano de diseño quedan en PR,máx. Las
        // nominales y las probables no tienen tope (arrancan en la compresión pura).
        var finDelTope = crudos.Select(c => tipo == TipoDeResistencia.Diseno ? FinDelTope(c, s.PRMaxima) : 0).ToArray();
        var fracciones = Enumerable.Range(0, crudos.Length).Where(k => finDelTope[k] > 0 && largos[k][^1] > 0)
            .Select(k => largos[k][finDelTope[k]] / largos[k][^1]).ToList();
        var enElTope = fracciones.Count == 0 ? 0 : Math.Clamp((int)Math.Round((puntos - 1) * fracciones.Average()), 1, puntos - 3);

        var malla = new IReadOnlyList<PuntoDeMalla>[crudos.Length];

        for (var k = 0; k < crudos.Length; k++)
        {
            var c = crudos[k];
            var fila = new PuntoDeMalla[puntos];

            if (enElTope > 0)
            {
                Remuestrear(c, largos[k], 0, finDelTope[k], fila, 0, enElTope);
                Remuestrear(c, largos[k], finDelTope[k], c.Length - 1, fila, enElTope, puntos - 1);
            }
            else
            {
                Remuestrear(c, largos[k], 0, c.Length - 1, fila, 0, puntos - 1);
            }

            malla[k] = Array.AsReadOnly(fila);
        }

        return Array.AsReadOnly(malla);
    }

    /// <summary>La longitud de arco acumulada de un meridiano en las coordenadas de la escena.</summary>
    private static double[] Acumulados(PuntoDeMalla[] c, double escalaM, double escalaP)
    {
        var l = new double[c.Length];

        for (var i = 1; i < c.Length; i++)
        {
            var dx = (c[i].Mx - c[i - 1].Mx) / escalaM;
            var dy = (c[i].My - c[i - 1].My) / escalaM;
            var dz = AlturaDeLaEscena * (c[i].P - c[i - 1].P) / escalaP;
            l[i] = l[i - 1] + Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        }

        return l;
    }

    /// <summary>El índice del último punto del tope plano (los primeros puntos con P = PR,máx); 0 si no hay tope.</summary>
    private static int FinDelTope(PuntoDeMalla[] c, double tope)
    {
        var tolerancia = 1e-9 * Math.Max(1.0, Math.Abs(tope));

        if (c.Length < 2 || c[0].P < tope - tolerancia)
        {
            return 0;
        }

        var i = 0;

        while (i + 2 < c.Length && c[i + 1].P >= tope - tolerancia)
        {
            i++;
        }

        return i;
    }

    /// <summary>
    /// Pone en fila[j0..j1] los puntos del tramo c[i0..i1] repartidos por igual en longitud de arco;
    /// los extremos son exactamente c[i0] y c[i1].
    /// </summary>
    private static void Remuestrear(PuntoDeMalla[] c, double[] largo, int i0, int i1, PuntoDeMalla[] fila, int j0, int j1)
    {
        var s0 = largo[i0];
        var s1 = largo[i1];

        if (i1 <= i0 || !(s1 > s0))
        {
            for (var j = j0; j <= j1; j++)
            {
                fila[j] = c[i0];
            }

            fila[j1] = c[i1];
            return;
        }

        var i = i0;

        for (var j = j0; j <= j1; j++)
        {
            if (j == j0 || j == j1)
            {
                fila[j] = c[j == j0 ? i0 : i1];
                continue;
            }

            var s = s0 + ((s1 - s0) * (j - j0) / (j1 - j0));

            while (i + 1 < i1 && largo[i + 1] < s)
            {
                i++;
            }

            var a = largo[i];
            var b = largo[i + 1];
            var t = b > a ? Math.Clamp((s - a) / (b - a), 0, 1) : 0;
            var p = c[i];
            var q = c[i + 1];
            fila[j] = new PuntoDeMalla(p.P + (t * (q.P - p.P)), p.Mx + (t * (q.Mx - p.Mx)), p.My + (t * (q.My - p.My)));
        }
    }
}

/// <summary>Cómo se escriben los números del diagrama: t y t·m, con el signo menos tipográfico.</summary>
internal static class Formato
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>El número con ese formato; «−» en vez de «-», y sin signo si redondea a cero.</summary>
    public static string Numero(double v, string formato)
    {
        var s = v.ToString(formato, Inv);

        if (s.StartsWith('-'))
        {
            var sinSigno = s[1..];
            return double.TryParse(sinSigno, NumberStyles.Float, Inv, out var r) && r == 0 ? sinSigno : "\u2212" + sinSigno;
        }

        return s;
    }

    /// <summary>kg → t con un decimal: «123.4».</summary>
    public static string Toneladas(double kg) => Numero(UnidadesMks.KgATon(kg), "0.0");

    /// <summary>kg-cm → t·m con dos decimales: «−7.80».</summary>
    public static string TonMetro(double kgcm) => Numero(UnidadesMks.KgCmATonMetro(kgcm), "0.00");

    /// <summary>Una relación D/C con dos decimales, o «∞».</summary>
    public static string Relacion(double r) => double.IsPositiveInfinity(r) ? "∞" : double.IsNaN(r) ? "?" : Numero(r, "0.00");

    /// <summary>Cómo se llaman la mayor compresión y la mayor tensión de cada superficie.</summary>
    public static (string Arriba, string Abajo) Limites(TipoDeResistencia tipo) => tipo switch
    {
        TipoDeResistencia.Nominal => ("P0", "Pn de tensión"),
        TipoDeResistencia.Probable => ("Ppr máx", "Ppr de tensión"),
        _ => ("PR máx", "PR de tensión")
    };
}
