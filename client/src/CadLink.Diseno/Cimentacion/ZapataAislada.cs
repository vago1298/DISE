using CadLink.Diseno.Concreto;

namespace CadLink.Diseno.Cimentacion;

// ============================================================================
//  ZAPATA AISLADA RECTANGULAR (NTC-Concreto 2023, capítulo 9; NTC-Cimentaciones 2023, capítulo 3)
//
//  Una zapata de Lx × Ly × h desplantada a Df, con una columna (o un dado con su columna) en
//  cualquier posición —centrada, de lindero o de esquina—, rectangular, girada o circular. Para
//  cada combinación se arma el cuerpo libre completo:
//
//    - la carga de la columna, el peso propio de la zapata y del dado con el factor de las
//      permanentes de la combinación, y el relleno con factor unitario (NTC-Cimentaciones 3.3.1);
//    - los momentos en el fondo de la zapata: los de la columna, MÁS el cortante por el brazo H
//      desde donde se dan las fuerzas hasta el fondo (el «cortante de la base» que el programa
//      original descartaba), MÁS la carga por su excentricidad respecto al centro de la zapata
//      (menos el relleno que la huella de la columna desplaza: el relleno no está sobre ella).
//
//  Con eso se revisa, en el orden de una memoria:
//
//    TERRENO  capacidad de carga con el área efectiva (NTC-Cimentaciones 3.4.2.1 a 3.4.2.3.9), y
//             también con la carga vertical favorable (3.3.2.b) si se da; excentricidad en el tercio
//             medio (3.4.2.3.10; obligatoria como volteo en elementos aislados, NTC-Concreto 9.4.5);
//             zona en contacto con el método rígido (una zapata que se queda sin contacto no se da
//             por buena: el original solo avisaba, revisión problema 18); deslizamiento (9.4.5);
//             presión de servicio contra la presión admisible si así se dio el terreno, y
//             asentamiento inmediato (3.4.3.2.1) si se da el módulo del suelo.
//    CONCRETO punzonamiento (5.6, 6.7.4.4, 9.4.9) con el perímetro real; cortante en una dirección
//             a d de la sección crítica (9.4.8, con 5.5.3.2.1 y λs); flexión en la cara (tabla
//             9.4.7.4) con el refuerzo mínimo 0.0018·b·h (6.7.6.1.1), la separación máxima
//             (6.7.7.2.2), la sección controlada por tensión (6.7.3.3.1), la franja central de las
//             zapatas rectangulares (9.4.7.8) y el mínimo de 6.7.6.1.2 por cortante en dos
//             direcciones; la parrilla superior cuando el momento negativo pasa de lo que resiste
//             el concreto simple (12.5.2.1 con h − 5 cm, 12.4.4); el anclaje desde la cara;
//             d ≥ 15 cm (9.4.6.1), recubrimiento de 75 mm (tabla 9.2.2.2) y f'c ≥ 250 (tabla 2.2.6.3).
//    BASE     aplastamiento (5.9) y espigas (6.10.3), en TransferenciaEnLaBase.
//
//  LA REACCIÓN PARA DISEÑAR EL CONCRETO es la uniforme sobre el área efectiva que pide 9.3.2.4
//  (por omisión) o la lineal del método rígido (comentario de 9.3.2.5, zona I), a elección. A la
//  presión se le resta el peso factorizado de la zapata y del relleno que gravita sobre el mismo
//  punto (9.4.7.6: la reacción y todas las fuerzas que actúan en el área); sobre la huella de la
//  columna no hay relleno, y por eso en el punzonamiento la columna entra con P − Δ.
//
//  LAS SECCIONES CRÍTICAS (tabla 9.4.7.4): en la cara de la columna (o del dado); en una columna
//  circular, a un décimo del diámetro hacia adentro del plano tangente (a 0.4D del centro); en una
//  columna girada, los planos tangentes a ella paralelos a los lados de la zapata. El cortante en
//  una dirección se revisa a d de ellas (9.4.8.2) y el punzonamiento alrededor del contorno real.
//
//  Adaptado de motor/cimentacion/verificacion.py y motor/cimentacion_engine.py de STRUCTURAL DESIGN
//  (© 2026 Luis Maldonado de la Torre, licencia MIT; ver AGRADECIMIENTOS.md). Las ecuaciones son
//  las de la NTC-Concreto 2023 y la NTC-Cimentaciones 2023.
// ============================================================================

/// <summary>El elemento que baja a la zapata: una columna o un dado (pedestal).</summary>
public sealed record ElementoSobreZapata
{
    /// <summary>Lado en el eje local 1, cm; el diámetro si es circular.</summary>
    public required double Lado1 { get; init; }

    /// <summary>Lado en el eje local 2, cm (igual a <see cref="Lado1"/> si no se da).</summary>
    public double Lado2 { get; init; }

    /// <summary>Es circular (diámetro <see cref="Lado1"/>).</summary>
    public bool Circular { get; init; }

    /// <summary>Giro del eje local 1 respecto al eje x de la zapata, grados.</summary>
    public double Giro { get; init; }

    /// <summary>El concreto del elemento (para su aplastamiento); null: el de la zapata.</summary>
    public MaterialConcreto? Concreto { get; init; }

    /// <summary>El lado 2 que se usa.</summary>
    public double LadoEfectivo2 => Circular ? Lado1 : Lado2 > 0 ? Lado2 : Lado1;

    /// <summary>Área de la sección, cm².</summary>
    public double Area => Circular ? Math.PI * Lado1 * Lado1 / 4 : Lado1 * LadoEfectivo2;

    /// <summary>Una columna rectangular de b × h alineada con la zapata.</summary>
    public static ElementoSobreZapata Rectangular(double lado1, double lado2, double giro = 0) =>
        new() { Lado1 = lado1, Lado2 = lado2, Giro = giro };

    /// <summary>Una columna circular de diámetro D.</summary>
    public static ElementoSobreZapata DeDiametro(double diametro) => new() { Lado1 = diametro, Circular = true };

    /// <summary>
    /// Medio ancho de la caja que encierra al elemento en x y en y, cm: los planos tangentes que
    /// dan las secciones críticas de flexión en una columna girada.
    /// </summary>
    internal (double X, double Y) MedioAnchoDeCaja()
    {
        if (Circular)
        {
            return (Lado1 / 2, Lado1 / 2);
        }

        var g = Giro * Math.PI / 180;
        var c = Math.Abs(Math.Cos(g));
        var s = Math.Abs(Math.Sin(g));
        return (((Lado1 * c) + (LadoEfectivo2 * s)) / 2, ((Lado1 * s) + (LadoEfectivo2 * c)) / 2);
    }

    /// <summary>
    /// La distancia del centro a la sección crítica de flexión (tabla 9.4.7.4), cm: la cara (el
    /// plano tangente) o 0.4D en una columna circular.
    /// </summary>
    internal (double X, double Y) DistanciaASeccionCritica()
    {
        if (Circular)
        {
            return (0.4 * Lado1, 0.4 * Lado1);
        }

        return MedioAnchoDeCaja();
    }

    /// <summary>¿Sus lados son paralelos a los de la zapata?</summary>
    internal bool Alineado => Circular || Math.Abs(Math.IEEERemainder(Giro, 90.0)) < 1e-6;

    /// <summary>
    /// La huella para el punzonamiento: el rectángulo real (girado) o, en columnas circulares, el
    /// cuadrado de la misma área (9.4.9.3.2 y 5.6.3.1.3).
    /// </summary>
    internal HuellaDeApoyo Huella(double xc, double yc)
    {
        if (Circular)
        {
            var lado = Lado1 * Math.Sqrt(Math.PI) / 2;
            return new HuellaDeApoyo(PoligonosConvexos.RectanguloGirado(xc, yc, lado, lado, 0), 0, lado, lado, true);
        }

        var g = Giro * Math.PI / 180;
        var contorno = PoligonosConvexos.RectanguloGirado(xc, yc, Lado1, LadoEfectivo2, g);
        return new HuellaDeApoyo(contorno, g, Math.Max(Lado1, LadoEfectivo2), Math.Min(Lado1, LadoEfectivo2), Alineado);
    }

    /// <summary>El contorno real para el aplastamiento (null en una circular: se usa el círculo).</summary>
    internal List<PuntoEnPlanta>? ContornoReal(double xc, double yc) =>
        Circular ? null : PoligonosConvexos.RectanguloGirado(xc, yc, Lado1, LadoEfectivo2, Giro * Math.PI / 180);
}

/// <summary>Dónde queda la columna respecto a los bordes de la zapata.</summary>
public enum TipoDeZapataAislada
{
    /// <summary>Con volados en los cuatro lados.</summary>
    Central,

    /// <summary>Una cara de la columna al ras de un borde (colindancia).</summary>
    Lindero,

    /// <summary>Dos caras al ras de dos bordes.</summary>
    Esquina
}

/// <summary>Una zapata aislada rectangular con su columna o su dado. Todo en cm.</summary>
public sealed record ZapataAislada
{
    /// <summary>Como se llama: «Z-1».</summary>
    public string Nombre { get; init; } = "Z-1";

    /// <summary>Lado en x, cm.</summary>
    public required double Lx { get; init; }

    /// <summary>Lado en y, cm.</summary>
    public required double Ly { get; init; }

    /// <summary>Espesor h, cm.</summary>
    public required double Espesor { get; init; }

    /// <summary>Profundidad de desplante Df, del nivel del terreno al fondo de la zapata, cm.</summary>
    public required double Desplante { get; init; }

    /// <summary>La columna que baja a la zapata (o al dado).</summary>
    public required ElementoSobreZapata Columna { get; init; }

    /// <summary>El dado o pedestal entre la columna y la zapata, si lo hay.</summary>
    public ElementoSobreZapata? Dado { get; init; }

    /// <summary>Altura del dado sobre la zapata, cm.</summary>
    public double AlturaDelDado { get; init; }

    /// <summary>Posición del centro de la columna (y del dado) respecto al centro de la zapata, en x, cm.</summary>
    public double PosicionX { get; init; }

    /// <summary>Posición del centro de la columna respecto al centro de la zapata, en y, cm.</summary>
    public double PosicionY { get; init; }

    /// <summary>
    /// Distancia del punto donde se dan las fuerzas (la base de la columna en ETABS) al fondo de la
    /// zapata, cm. Si no se da, el espesor más la altura del dado.
    /// </summary>
    public double? BrazoDeLasFuerzas { get; init; }

    /// <summary>El concreto de la zapata.</summary>
    public required MaterialConcreto Concreto { get; init; }

    /// <summary>El acero de refuerzo.</summary>
    public MaterialAcero Acero { get; init; } = new();

    /// <summary>Recubrimiento libre, cm (tabla 9.2.2.2: 7.5 cm en cimentaciones coladas en sitio).</summary>
    public double Recubrimiento { get; init; } = 7.5;

    /// <summary>El brazo H que multiplica a los cortantes, cm.</summary>
    public double Brazo => BrazoDeLasFuerzas ?? (Espesor + AlturaDelDado);

    /// <summary>El elemento que se apoya directamente en la zapata: el dado o la columna.</summary>
    public ElementoSobreZapata Apoyo => Dado ?? Columna;

    /// <summary>La zapata como polígono, centrada en el origen.</summary>
    internal List<PuntoEnPlanta> Contorno() => PoligonosConvexos.Rectangulo(-Lx / 2, -Ly / 2, Lx / 2, Ly / 2);

    /// <summary>Si la columna está al ras de uno o dos bordes (a menos de 1 cm).</summary>
    public TipoDeZapataAislada Tipo
    {
        get
        {
            var (hx, hy) = Apoyo.MedioAnchoDeCaja();
            var enX = (PosicionX - hx) <= (-Lx / 2) + 1.0 || (PosicionX + hx) >= (Lx / 2) - 1.0;
            var enY = (PosicionY - hy) <= (-Ly / 2) + 1.0 || (PosicionY + hy) >= (Ly / 2) - 1.0;
            return enX && enY ? TipoDeZapataAislada.Esquina : enX || enY ? TipoDeZapataAislada.Lindero : TipoDeZapataAislada.Central;
        }
    }
}

/// <summary>El armado de una zapata aislada.</summary>
public sealed record ArmadoDeZapata
{
    /// <summary>Parrilla inferior con varillas paralelas a x (resisten la flexión en x).</summary>
    public required ParrillaDeZapata InferiorX { get; init; }

    /// <summary>Parrilla inferior con varillas paralelas a y.</summary>
    public required ParrillaDeZapata InferiorY { get; init; }

    /// <summary>Parrilla superior paralela a x, si la hay.</summary>
    public ParrillaDeZapata? SuperiorX { get; init; }

    /// <summary>Parrilla superior paralela a y, si la hay.</summary>
    public ParrillaDeZapata? SuperiorY { get; init; }

    /// <summary>Las varillas paralelas a x van en la capa de abajo (las de y encima).</summary>
    public bool XEnLaCapaInferior { get; init; } = true;

    /// <summary>Las varillas que cruzan de la columna (o del dado) a la zapata.</summary>
    public EspigasDeColumna? Espigas { get; init; }

    /// <summary>Lleva parrilla superior.</summary>
    public bool DobleParrilla => SuperiorX is not null || SuperiorY is not null;
}

/// <summary>Lo que se decide al revisar una zapata y no es geometría ni armado.</summary>
public sealed record CriteriosDeZapata
{
    /// <summary>La reacción para el diseño del concreto (por omisión el área efectiva de 9.3.2.4).</summary>
    public DistribucionDeReaccion Distribucion { get; init; } = DistribucionDeReaccion.AreaEfectiva;

    /// <summary>
    /// Despreciar λs en cortante (9.3.1.6). La norma lo permite en cimentaciones «apoyadas
    /// longitudinalmente en el terreno, como las zapatas corridas»; en una zapata aislada el texto
    /// no es claro y por omisión se aplica λs.
    /// </summary>
    public bool DespreciarFactorDeTamano { get; init; }

    /// <summary>
    /// La zapata soporta un elemento aislado que no forma marco (un pedestal, un muro de
    /// contención): se revisan volteo y deslizamiento (9.4.5).
    /// </summary>
    public bool ElementoAislado { get; init; }

    /// <summary>Coeficiente de fricción zapata–suelo del estudio, para el deslizamiento; null: no se revisa.</summary>
    public double? FriccionConElSuelo { get; init; }

    /// <summary>Peso volumétrico del concreto, kg/m³.</summary>
    public double PesoDelConcreto { get; init; } = 2400;

    /// <summary>Peso volumétrico del relleno sobre la zapata, kg/m³.</summary>
    public double PesoDelRelleno { get; init; } = 1600;

    /// <summary>Carga permanente sobre el relleno (firme, piso), kg/m².</summary>
    public double CargaSobreElRelleno { get; init; }

    /// <summary>La zapata es de colindancia (para el FR de 3.3.3); si no se dice, se deduce de la posición de la columna.</summary>
    public bool? Colindancia { get; init; }

    /// <summary>Módulo de elasticidad del suelo, kg/cm², para el asentamiento inmediato; null: no se calcula.</summary>
    public double? ModuloDelSuelo { get; init; }

    /// <summary>Relación de Poisson del suelo.</summary>
    public double PoissonDelSuelo { get; init; } = 0.35;

    /// <summary>Construcción colindante (límites de la tabla 3.1.1.2.2.3).</summary>
    public bool ConstruccionColindante { get; init; }

    /// <summary>μ de la junta columna–zapata (tabla 5.7.2.1): 0.6 sin rugosidad intencional, 1.0 con 6 mm.</summary>
    public double FriccionEnLaJunta { get; init; } = 0.6;

    /// <summary>Revisar el mínimo de 6.7.6.1.2 por cortante en dos direcciones (losas en dos direcciones, al que remite 9.4.7.2).</summary>
    public bool MinimoPorPunzonamiento { get; init; } = true;
}

/// <summary>Las presiones de una combinación: capacidad de carga y contacto.</summary>
public sealed record PresionEnCombinacion
{
    /// <summary>La combinación.</summary>
    public required string Combinacion { get; init; }

    /// <summary>ΣQ·FC en el desplante, kg.</summary>
    public double CargaTotal { get; init; }

    /// <summary>Excentricidad en x, cm.</summary>
    public double Ex { get; init; }

    /// <summary>Excentricidad en y, cm.</summary>
    public double Ey { get; init; }

    /// <summary>B' en x, cm.</summary>
    public double AnchoEfectivoX { get; init; }

    /// <summary>L' en y, cm.</summary>
    public double AnchoEfectivoY { get; init; }

    /// <summary>ΣQ·FC/A', kg/cm².</summary>
    public double PresionEfectiva { get; init; }

    /// <summary>r de la NTC-Cimentaciones, kg/cm²; null si el terreno se dio como presión admisible.</summary>
    public ResistenciaDelTerreno? Resistencia { get; init; }

    /// <summary>Presión máxima con el método rígido lineal, kg/cm².</summary>
    public double PresionMaximaLineal { get; init; }

    /// <summary>Presión mínima con el método rígido lineal, kg/cm².</summary>
    public double PresionMinimaLineal { get; init; }

    /// <summary>Fracción de la zapata en contacto con el método rígido.</summary>
    public double FraccionEnContacto { get; init; }

    /// <summary>tan δ de la resultante.</summary>
    public double TanDelta { get; init; }

    /// <summary>Hay equilibrio (la resultante cae dentro de la zapata).</summary>
    public bool HayEquilibrio { get; init; }
}

/// <summary>La flexión de una dirección de la zapata.</summary>
public sealed record FlexionDeZapata
{
    /// <summary>«x» o «y»: la dirección de las varillas.</summary>
    public required string Direccion { get; init; }

    /// <summary>Ancho de la sección (el lado perpendicular), cm.</summary>
    public double Ancho { get; init; }

    /// <summary>Peralte efectivo de la parrilla inferior, cm.</summary>
    public double D { get; init; }

    /// <summary>Mu que tensa la cara inferior, kg-cm, y la combinación.</summary>
    public double MuInferior { get; init; }

    /// <summary>La combinación de <see cref="MuInferior"/>.</summary>
    public string CombinacionInferior { get; init; } = "";

    /// <summary>Mu que tensa la cara superior (su valor absoluto), kg-cm.</summary>
    public double MuSuperior { get; init; }

    /// <summary>La combinación de <see cref="MuSuperior"/>.</summary>
    public string CombinacionSuperior { get; init; } = "";

    /// <summary>As que pide Mu inferior, cm² (null si no cabe sin acero de compresión).</summary>
    public double? AceroPorFlexion { get; init; }

    /// <summary>As mínimo, 0.0018·b·h, cm².</summary>
    public double AceroMinimo { get; init; }

    /// <summary>As colocado abajo, cm².</summary>
    public double AceroColocado { get; init; }

    /// <summary>MR de la parrilla inferior, kg-cm.</summary>
    public double MomentoResistente { get; init; }

    /// <summary>MR del concreto simple con h − 5 cm (12.5.2.1, 12.4.4), kg-cm.</summary>
    public double MomentoDelConcretoSimple { get; init; }

    /// <summary>La cara superior necesita parrilla.</summary>
    public bool RequiereParrillaSuperior { get; init; }

    /// <summary>La parrilla inferior lleva doblez estándar en los extremos.</summary>
    public bool ConGanchos { get; init; }
}

/// <summary>El cortante en una dirección de la zapata.</summary>
/// <param name="Direccion">«x» o «y».</param>
/// <param name="Vu">Vu a d de la sección crítica, kg.</param>
/// <param name="VcR">FR·Vc, kg.</param>
/// <param name="Combinacion">La que rige.</param>
/// <param name="D">Peralte efectivo, cm.</param>
public sealed record CortanteDeZapata(string Direccion, double Vu, double VcR, string Combinacion, double D);

/// <summary>Lo que se revisó de una zapata aislada.</summary>
public sealed class ResultadoDeZapataAislada : ResultadoDeRevision
{
    /// <summary>La zapata revisada.</summary>
    public required ZapataAislada Zapata { get; init; }

    /// <summary>El armado revisado.</summary>
    public required ArmadoDeZapata Armado { get; init; }

    /// <summary>Central, de lindero o de esquina.</summary>
    public TipoDeZapataAislada Tipo { get; init; }

    /// <summary>Las presiones de cada combinación última.</summary>
    public List<PresionEnCombinacion> Presiones { get; } = new();

    /// <summary>Las presiones de cada combinación de servicio.</summary>
    public List<PresionEnCombinacion> PresionesDeServicio { get; } = new();

    /// <summary>El punzonamiento que rige (null si no hay sección crítica dentro de la zapata).</summary>
    public RevisionDePunzonamiento? Punzonamiento { get; set; }

    /// <summary>La flexión con varillas en x.</summary>
    public FlexionDeZapata? FlexionEnX { get; set; }

    /// <summary>La flexión con varillas en y.</summary>
    public FlexionDeZapata? FlexionEnY { get; set; }

    /// <summary>El cortante en una dirección, sección perpendicular a x.</summary>
    public CortanteDeZapata? CortanteEnX { get; set; }

    /// <summary>El cortante en una dirección, sección perpendicular a y.</summary>
    public CortanteDeZapata? CortanteEnY { get; set; }

    /// <summary>El aplastamiento en la base del elemento que carga la zapata.</summary>
    public AplastamientoEnLaBase? Aplastamiento { get; set; }

    /// <summary>Peralte efectivo de las varillas en x, cm.</summary>
    public double PeralteX { get; init; }

    /// <summary>Peralte efectivo de las varillas en y, cm.</summary>
    public double PeralteY { get; init; }

    /// <summary>d promedio (5.6.1.7), cm.</summary>
    public double PeraltePromedio => (PeralteX + PeralteY) / 2;

    /// <summary>El asentamiento inmediato con la combinación de servicio que rige, cm (si se calculó).</summary>
    public double? Asentamiento { get; set; }
}

/// <summary>La revisión completa de una zapata aislada.</summary>
public static class RevisionDeZapataAislada
{
    private const string Ntc = "NTC-Concreto 2023, ";

    private const string NtcCim = "NTC-Cimentaciones 2023, ";

    /// <summary>
    /// El estado de una combinación: la carga total, los momentos en el fondo y la reacción. CargaNeta
    /// es la que baja por el elemento menos el relleno y la carga sobre el relleno que su huella
    /// desplaza (P − Δ), la que acompaña al peso uniforme PesoUniforme en toda el área.
    /// </summary>
    private sealed record Estado(
        CargaEnCimentacion Carga, double PTotal, double Mx, double My, double CargaNeta, double MxSuperior, double MySuperior,
        PresionDeContacto Diseno, PresionDeContacto Rigida, double PesoUniforme);

    /// <summary>
    /// Revisa la zapata con su armado para las combinaciones últimas (y las de servicio, si se dan).
    /// </summary>
    public static ResultadoDeZapataAislada Revisar(
        ZapataAislada z, ArmadoDeZapata armado, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno,
        CriteriosDeZapata? criterios = null, IReadOnlyList<CargaEnCimentacion>? servicio = null) =>
        Revisar(z, armado, ultimas, terreno, criterios, servicio, false);

    /// <summary>La revisión, completa o solo del terreno (lo que usa el dimensionamiento para el área).</summary>
    internal static ResultadoDeZapataAislada Revisar(
        ZapataAislada z, ArmadoDeZapata armado, IReadOnlyList<CargaEnCimentacion> ultimas, TerrenoDeCimentacion terreno,
        CriteriosDeZapata? criterios, IReadOnlyList<CargaEnCimentacion>? servicio, bool soloTerreno)
    {
        var cr = criterios ?? new CriteriosDeZapata();
        var c = z.Concreto;
        var a = z.Acero;
        var tipo = z.Tipo;
        var colindancia = cr.Colindancia ?? tipo != TipoDeZapataAislada.Central;

        // Peraltes: la parrilla de la capa de abajo tiene d = h − r − db/2; la de encima, h − r − db1 − db2/2.
        var dbx = armado.InferiorX.Varilla.DiametroCm;
        var dby = armado.InferiorY.Varilla.DiametroCm;
        var dx = armado.XEnLaCapaInferior ? z.Espesor - z.Recubrimiento - (dbx / 2) : z.Espesor - z.Recubrimiento - dby - (dbx / 2);
        var dy = armado.XEnLaCapaInferior ? z.Espesor - z.Recubrimiento - dbx - (dby / 2) : z.Espesor - z.Recubrimiento - (dby / 2);

        var r = new ResultadoDeZapataAislada { Zapata = z, Armado = armado, Tipo = tipo, PeralteX = dx, PeralteY = dy };

        RequisitosGenerales(r, z, dx, dy);

        var estados = ultimas.Select(u => Calcular(z, u, cr)).ToList();
        RevisarTerreno(r, z, estados, terreno, cr, colindancia);

        if (servicio is { Count: > 0 })
        {
            RevisarServicio(r, z, servicio.Select(u => Calcular(z, u, cr)).ToList(), terreno, cr);
        }
        else if (terreno.Forma == FormaDelDatoDelTerreno.PresionAdmisible)
        {
            r.Avisos.Add("El terreno se dio como presión admisible y no hay combinaciones de servicio: no se pudo comparar la presión de contacto.");
        }

        if (soloTerreno)
        {
            return r;
        }

        var validos = estados.Where(e => e.Diseno.HayEquilibrio).ToList();

        if (validos.Count == 0)
        {
            r.Avisos.Add("Ninguna combinación tiene equilibrio con el suelo: no se revisó el concreto.");
            return r;
        }

        RevisarPunzonamiento(r, z, armado, validos, cr, dx, dy);
        RevisarFlexion(r, z, armado, validos, cr, "x", dx);
        RevisarFlexion(r, z, armado, validos, cr, "y", dy);
        RevisarCortante(r, z, armado, validos, cr, "x", dx);
        RevisarCortante(r, z, armado, validos, cr, "y", dy);
        RevisarFranjaCentral(r, z, armado);
        RevisarTransferencia(r, z, armado, ultimas, cr);
        return r;
    }

    /// <summary>La carga total, los momentos en el fondo y las dos reacciones de una combinación.</summary>
    /// <remarks>
    /// EL RELLENO Y LA CARGA SOBRE EL RELLENO NO ESTÁN ENCIMA DE LA COLUMNA: ΣQ·FC los cuenta en A − Ac.
    /// Las cuentas del concreto restan un peso uniforme w en toda el área (lo que gravita en cada
    /// punto fuera de la columna), así que la columna entra con su carga menos lo que su huella
    /// desplaza, P − Δ con Δ = (γr·(Df − h) + FC·wp)·Ac: en los momentos en el fondo (el relleno no
    /// está centrado en la zapata cuando la columna no lo está) y en el punzonamiento, cuya sección
    /// encierra la huella. Así el cuerpo libre es el mismo en todas las revisiones; antes el
    /// punzonamiento restaba un relleno que no existe sobre la columna (Vu mayor en Δ) y la
    /// excentricidad de una zapata de lindero o de esquina salía un poco mayor.
    /// </remarks>
    private static Estado Calcular(ZapataAislada z, CargaEnCimentacion u, CriteriosDeZapata cr)
    {
        var gc = cr.PesoDelConcreto / 1e6;
        var gr = cr.PesoDelRelleno / 1e6;
        var area = z.Lx * z.Ly;
        var areaApoyo = z.Apoyo.Area;
        var relleno = Math.Max(0, z.Desplante - z.Espesor);

        var wZapata = gc * z.Espesor * area;
        var wDado = z.Dado is null ? 0 : gc * z.Dado.Area * z.AlturaDelDado;
        var wRelleno = gr * relleno * Math.Max(0, area - areaApoyo);
        var wPiso = cr.CargaSobreElRelleno / 1e4 * Math.Max(0, area - areaApoyo);
        var fc = u.FactorDePermanentes;

        var porElemento = u.P + (fc * wDado);
        var total = porElemento + (fc * (wZapata + wPiso)) + wRelleno;

        // Lo que la huella del elemento desplaza del relleno y de la carga sobre el relleno.
        var hueco = ((gr * relleno) + (fc * cr.CargaSobreElRelleno / 1e4)) * Math.Min(area, areaApoyo);
        var neta = porElemento - hueco;

        // Momentos en el fondo: los de la columna, el cortante por su brazo y la carga por su posición
        // (con los pesos uniformes centrados en la zapata, la columna con P − Δ).
        var mx = u.Mx + (u.Vy * z.Brazo) + (neta * z.PosicionY);
        var my = u.My + (u.Vx * z.Brazo) + (neta * z.PosicionX);

        // Momentos en la cara superior de la zapata (para el punzonamiento): el brazo menos el espesor.
        var brazoArriba = Math.Max(0, z.Brazo - z.Espesor);
        var mxs = u.Mx + (u.Vy * brazoArriba);
        var mys = u.My + (u.Vx * brazoArriba);

        var ex = total > 0 ? my / total : 0;
        var ey = total > 0 ? mx / total : 0;
        var diseno = PresionDeContacto.Calcular(cr.Distribucion, z.Lx, z.Ly, total, ex, ey);
        var rigida = PresionDeContacto.Lineal(z.Lx, z.Ly, total, ex, ey);

        // Lo que gravita sobre cada punto de la zapata y se resta a la presión para el diseño.
        var uniforme = (fc * gc * z.Espesor) + (gr * relleno) + (fc * cr.CargaSobreElRelleno / 1e4);
        return new Estado(u, total, mx, my, neta, mxs, mys, diseno, rigida, uniforme);
    }

    private static void RequisitosGenerales(ResultadoDeZapataAislada r, ZapataAislada z, double dx, double dy)
    {
        var c = z.Concreto;
        r.Agregar(Revision.Minimo("Resistencia del concreto de la cimentación", Ntc + "9.2.1.3 y tabla 2.2.6.3", c.Fc, 250, "kg/cm²"));
        r.Agregar(Revision.Minimo("Concreto Clase 1 de peso normal", Ntc + "9.2.1.1 y 9.2.1.2",
            c.Clase == ClaseConcreto.Clase1 && c.Lambda >= 1 ? 1 : 0, 1, "", "1 = cumple; en cimentaciones no se acepta Clase 2 ni concreto ligero"));
        r.Agregar(Revision.Minimo("Recubrimiento libre", Ntc + "9.2.2.2 (tabla 9.2.2.2)", z.Recubrimiento, 7.5, "cm",
            "75 mm en cimentaciones superficiales coladas en sitio"));
        r.Agregar(Revision.Minimo("Peralte efectivo de la zapata", Ntc + "9.4.6.1", Math.Min(dx, dy), 15.0, "cm"));
    }

    private static void RevisarTerreno(
        ResultadoDeZapataAislada r, ZapataAislada z, List<Estado> estados, TerrenoDeCimentacion terreno, CriteriosDeZapata cr, bool colindancia)
    {
        Revision? peorCarga = null;
        Revision? peorExcentricidad = null;
        PresionEnCombinacion? peorContacto = null;

        foreach (var e in estados)
        {
            var bp = z.Lx - (2 * Math.Abs(e.Rigida.Ex));
            var lp = z.Ly - (2 * Math.Abs(e.Rigida.Ey));
            var tan = e.PTotal > 0 ? e.Carga.CortanteHorizontal / e.PTotal : double.PositiveInfinity;
            var hay = e.Rigida.HayEquilibrio && bp > 0 && lp > 0;
            var q = hay ? e.PTotal / (bp * lp) : double.PositiveInfinity;
            var res = hay ? terreno.Resistencia(new CasoDeCapacidad(bp, lp, z.Desplante, tan, false), colindancia) : null;

            var fila = new PresionEnCombinacion
            {
                Combinacion = e.Carga.Nombre,
                CargaTotal = e.PTotal,
                Ex = e.Rigida.Ex,
                Ey = e.Rigida.Ey,
                AnchoEfectivoX = bp,
                AnchoEfectivoY = lp,
                PresionEfectiva = q,
                Resistencia = res,
                PresionMaximaLineal = e.Rigida.HayEquilibrio ? e.Rigida.Maxima : double.PositiveInfinity,
                PresionMinimaLineal = e.Rigida.HayEquilibrio ? e.Rigida.Minima : 0,
                FraccionEnContacto = e.Rigida.HayEquilibrio ? e.Rigida.FraccionEnContacto : 0,
                TanDelta = tan,
                HayEquilibrio = hay
            };
            r.Presiones.Add(fila);

            if (!hay)
            {
                r.Agregar(Revision.Minimo("Equilibrio de la zapata con el suelo (resultante dentro de la zapata)", NtcCim + "3.4.2.3.7 y NTC-Concreto 9.4.5",
                    0, 1, "", $"{e.Carga.Nombre}: la resultante cae fuera de la zapata y no hay presión que la equilibre (1 = hay equilibrio)"));
                continue;
            }

            if (fila.FraccionEnContacto < 1 - 1e-9 && (peorContacto is null || fila.FraccionEnContacto < peorContacto.FraccionEnContacto))
            {
                peorContacto = fila;
            }

            if (res is not null)
            {
                var rev = Revision.Resistencia("Capacidad de carga del terreno, ΣQ·FC/A' < r", NtcCim + "3.4.2.1 y 3.4.2.3.7 a 3.4.2.3.9",
                    q, res.R, "kg/cm²",
                    $"{e.Carga.Nombre}: ΣQFc = {e.PTotal:0} kg en A' = {bp:0.#} × {lp:0.#} cm; {res.Ecuacion}"
                    + (res.FR > 0 ? $" con FR = {res.FR:0.00}" : ""));

                if (peorCarga is null || rev.Indice > peorCarga.Indice)
                {
                    peorCarga = rev;
                }
            }

            // Carga vertical favorable (3.3.2.b): Fv con factor 0.9 aumenta e y δ.
            if (e.Carga.PFavorable is double pf && terreno.PermiteRevisarFalla)
            {
                var gc = cr.PesoDelConcreto / 1e6;
                var gr = cr.PesoDelRelleno / 1e6;
                var area = z.Lx * z.Ly;
                var wz = gc * z.Espesor * area;
                var wd = z.Dado is null ? 0 : gc * z.Dado.Area * z.AlturaDelDado;
                var wr = gr * Math.Max(0, z.Desplante - z.Espesor) * Math.Max(0, area - z.Apoyo.Area);
                var porElemento = pf + (0.9 * wd);
                var total = porElemento + (0.9 * wz) + wr;

                // La columna con su carga menos el relleno que desplaza su huella (ver Calcular).
                var neta = porElemento - (gr * Math.Max(0, z.Desplante - z.Espesor) * Math.Min(area, z.Apoyo.Area));
                var mx = e.Carga.Mx + (e.Carga.Vy * z.Brazo) + (neta * z.PosicionY);
                var my = e.Carga.My + (e.Carga.Vx * z.Brazo) + (neta * z.PosicionX);
                var bpf = z.Lx - (2 * Math.Abs(my / total));
                var lpf = z.Ly - (2 * Math.Abs(mx / total));

                if (bpf <= 0 || lpf <= 0)
                {
                    r.Agregar(Revision.Minimo("Equilibrio de la zapata con la carga vertical favorable", NtcCim + "3.3.2.b",
                        0, 1, "", $"{e.Carga.Nombre} con Fv·0.9: la resultante cae fuera de la zapata (1 = hay equilibrio)"));
                }
                else
                {
                    var resf = terreno.Resistencia(new CasoDeCapacidad(bpf, lpf, z.Desplante, e.Carga.CortanteHorizontal / total, false), colindancia);

                    if (resf is not null)
                    {
                        var rev = Revision.Resistencia("Capacidad de carga con la carga vertical favorable (FC = 0.9)", NtcCim + "3.3.2.b y 3.4.2.1",
                            total / (bpf * lpf), resf.R, "kg/cm²", $"{e.Carga.Nombre}: ΣQ = {total:0} kg en A' = {bpf:0.#} × {lpf:0.#} cm");

                        if (rev.Indice > (peorCarga?.Indice ?? 0))
                        {
                            peorCarga = rev;
                        }
                    }
                }
            }

            var exc = Math.Max(Math.Abs(e.Rigida.Ex) / (z.Lx / 6), Math.Abs(e.Rigida.Ey) / (z.Ly / 6));

            if (peorExcentricidad is null || exc > peorExcentricidad.Valor)
            {
                peorExcentricidad = Revision.Maximo("Excentricidad de la resultante en el tercio medio, máx(ex/(Lx/6), ey/(Ly/6))",
                    NtcCim + "3.4.2.3.10 y NTC-Concreto 9.4.5 (volteo)", exc, 1.0, "",
                    $"{e.Carga.Nombre}: ex = {e.Rigida.Ex:0.0} cm, ey = {e.Rigida.Ey:0.0} cm");
            }
        }

        if (peorCarga is not null)
        {
            r.Agregar(peorCarga);
        }
        else if (!terreno.PermiteRevisarFalla)
        {
            r.Avisos.Add("El terreno se dio como presión admisible: la NTC-Cimentaciones revisa la falla con la capacidad de carga reducida r (3.4.2.1), que el estudio de mecánica de suelos debe dar. La presión admisible solo se usa contra la presión de servicio.");
        }

        if (peorExcentricidad is not null)
        {
            if (cr.ElementoAislado)
            {
                r.Agregar(peorExcentricidad);
            }
            else if (!peorExcentricidad.Cumple)
            {
                r.Avisos.Add($"La resultante sale del tercio medio ({peorExcentricidad.Nota}): 3.4.2.3.10 pide buscar que quede dentro; parte de la zapata pierde contacto.");
            }
        }

        if (peorContacto is not null)
        {
            r.Avisos.Add($"Con {peorContacto.Combinacion} solo el {peorContacto.FraccionEnContacto * 100:0} % de la zapata queda en contacto con el suelo (método rígido).");
        }

        // Deslizamiento (9.4.5), con los factores de resistencia de la tabla 6.2.1.2 de la NTC-Cimentaciones.
        if (cr.FriccionConElSuelo is double mu && estados.Count > 0)
        {
            Revision? peor = null;

            foreach (var e in estados)
            {
                var gc = cr.PesoDelConcreto / 1e6;
                var gr = cr.PesoDelRelleno / 1e6;
                var area = z.Lx * z.Ly;
                var pv = e.Carga.PFavorable ?? e.Carga.P;
                var fv = pv + (0.9 * gc * ((z.Espesor * area) + (z.Dado is null ? 0 : z.Dado.Area * z.AlturaDelDado)))
                         + (gr * Math.Max(0, z.Desplante - z.Espesor) * Math.Max(0, area - z.Apoyo.Area));
                var fr = e.Carga.ConSismo ? 0.8 : 0.65;
                var rev = Revision.Resistencia("Deslizamiento de la zapata", Ntc + "9.4.5 y NTC-Cimentaciones tabla 6.2.1.2",
                    e.Carga.CortanteHorizontal, fr * mu * Math.Max(0, fv), "kg",
                    $"{e.Carga.Nombre}: FR·μ·Fv con μ = {mu:0.00}, FR = {fr:0.00}" + (e.Carga.PFavorable is null ? " y Fv con la P de la combinación (no se dio la favorable)" : " y Fv favorable"));

                if (peor is null || rev.Indice > peor.Indice)
                {
                    peor = rev;
                }
            }

            if (peor is not null)
            {
                r.Agregar(peor);
            }
        }
        else if (cr.ElementoAislado)
        {
            r.Avisos.Add("Elemento aislado: 9.4.5 pide revisar el deslizamiento; dé el coeficiente de fricción zapata–suelo del estudio.");
        }
    }

    private static void RevisarServicio(ResultadoDeZapataAislada r, ZapataAislada z, List<Estado> estados, TerrenoDeCimentacion terreno, CriteriosDeZapata cr)
    {
        Revision? peor = null;
        var maxima = 0.0;

        foreach (var e in estados)
        {
            r.PresionesDeServicio.Add(new PresionEnCombinacion
            {
                Combinacion = e.Carga.Nombre,
                CargaTotal = e.PTotal,
                Ex = e.Rigida.Ex,
                Ey = e.Rigida.Ey,
                PresionMaximaLineal = e.Rigida.HayEquilibrio ? e.Rigida.Maxima : double.PositiveInfinity,
                PresionMinimaLineal = e.Rigida.HayEquilibrio ? e.Rigida.Minima : 0,
                FraccionEnContacto = e.Rigida.HayEquilibrio ? e.Rigida.FraccionEnContacto : 0,
                HayEquilibrio = e.Rigida.HayEquilibrio
            });

            maxima = Math.Max(maxima, e.PTotal / (z.Lx * z.Ly));

            if (terreno.Forma != FormaDelDatoDelTerreno.PresionAdmisible)
            {
                continue;
            }

            var q = e.Rigida.HayEquilibrio ? e.Rigida.Maxima : double.PositiveInfinity;
            var rev = Revision.Maximo("Presión de contacto de servicio contra la presión máxima recomendable", NtcCim + "3.4.2 (comentario)",
                q, terreno.Valor, "kg/cm²", $"{e.Carga.Nombre}: método rígido; la presión admisible no sustituye la revisión 3.4.2.1");

            if (peor is null || rev.Indice > peor.Indice)
            {
                peor = rev;
            }
        }

        if (peor is not null)
        {
            r.Agregar(peor);
        }

        if (cr.ModuloDelSuelo is double modulo && modulo > 0)
        {
            var delta = TerrenoDeCimentacion.AsentamientoInmediato(z.Lx, z.Ly, maxima, modulo, cr.PoissonDelSuelo);
            r.Asentamiento = delta;
            r.Agregar(Revision.Maximo("Asentamiento inmediato de la zapata", NtcCim + "3.4.3.2.1 y tabla 3.1.1.2.2.3", delta,
                TerrenoDeCimentacion.AsentamientoMaximo(terreno.Zona, cr.ConstruccionColindante), "cm",
                "δ = αe·B(1 − ν²)q0/E con la presión media de servicio; el límite de la tabla es el valor medio de toda la construcción"));
        }
    }

    private static void RevisarPunzonamiento(ResultadoDeZapataAislada r, ZapataAislada z, ArmadoDeZapata armado, List<Estado> estados, CriteriosDeZapata cr, double dx, double dy)
    {
        var d = (dx + dy) / 2;
        var huella = z.Apoyo.Huella(z.PosicionX, z.PosicionY);
        var secciones = CortanteEnDosDirecciones.Secciones(huella, z.Contorno(), d);
        RevisionDePunzonamiento? peor = null;

        foreach (var e in estados)
        {
            foreach (var s in secciones)
            {
                var rev = CortanteEnDosDirecciones.Revisar(s, e.Carga.Nombre, e.Diseno, e.PesoUniforme, e.CargaNeta,
                    z.PosicionX, z.PosicionY, e.MxSuperior, e.MySuperior, z.Concreto, e.Carga.ConSismo, huella.Beta, cr.DespreciarFactorDeTamano);

                if (peor is null || rev.EsfuerzoMaximo / rev.Resistencia > peor.EsfuerzoMaximo / peor.Resistencia)
                {
                    peor = rev;
                }
            }
        }

        if (peor is null)
        {
            r.Avisos.Add("La sección crítica de punzonamiento queda fuera de la zapata: no se revisa (5.6.3.1.1).");
            return;
        }

        r.Punzonamiento = peor;
        var s0 = peor.Seccion;
        r.Agregar(Revision.Resistencia("Cortante en dos direcciones (punzonamiento), vu ≤ vcR", Ntc + "5.6.2.1.1, 6.7.4.4.2 y 9.4.9",
            peor.EsfuerzoMaximo, peor.Resistencia, "kg/cm²",
            $"{peor.Combinacion}, sección {s0.Descripcion}: Vu = {peor.Vu:0} kg, bo = {s0.Bo:0.0} cm, d = {s0.D:0.0} cm, αs = {s0.AlfaS:0}, "
            + $"β = {peor.Beta:0.00}, γv = {peor.GammaV1:0.000}/{peor.GammaV2:0.000}, FR = {peor.FR:0.00}, λs = {peor.LambdaS:0.000} (expresión {peor.Expresion} de la tabla)"));

        if (!cr.MinimoPorPunzonamiento)
        {
            return;
        }

        // 6.7.6.1.2: con vuv > 0.5·FR·λs·λ√f'c, el acero en blosa (la columna más 1.5h a cada lado, hasta el borde).
        var (hx, hy) = z.Apoyo.MedioAnchoDeCaja();
        var h = z.Espesor;
        double Blosa(double centro, double medio, double lado) =>
            (2 * medio) + Math.Min(1.5 * h, Math.Max(0, centro - medio + (lado / 2))) + Math.Min(1.5 * h, Math.Max(0, (lado / 2) - centro - medio));

        foreach (var (dir, parrilla, blosa, centro, lado) in new[]
                 {
                     ("x", armado.InferiorX, Blosa(z.PosicionY, hy, z.Ly), z.PosicionY, z.Ly),
                     ("y", armado.InferiorY, Blosa(z.PosicionX, hx, z.Lx), z.PosicionX, z.Lx)
                 })
        {
            var req = CortanteEnDosDirecciones.AceroMinimoPorCortante(peor, z.Concreto, z.Acero, blosa);

            if (req <= 0)
            {
                continue;
            }

            // Cuando blosa llega a todo el lado, (−lado/2 + medio) puede quedar un pelo arriba de (lado/2 − medio)
            // por el redondeo y Math.Clamp lanzaría ArgumentException: entonces la franja es todo el lado.
            var medio = blosa / 2;
            var desde = (-lado / 2) + medio;
            var hasta = (lado / 2) - medio;
            var centroFranja = desde < hasta ? Math.Clamp(centro, desde, hasta) : 0;
            var colocado = ParrillasDeCimentacion.AceroEnFranja(parrilla, lado, z.Recubrimiento, centroFranja - medio, centroFranja + medio, centro, (lado == z.Ly ? z.Lx : z.Ly));
            r.Agregar(Revision.Minimo($"Acero en blosa por cortante en dos direcciones, varillas en {dir}", Ntc + "6.7.6.1.2 (por 9.4.7.2)",
                colocado, req, "cm²",
                $"vuv = {peor.EsfuerzoDirecto:0.00} kg/cm² > 0.5·FR·λs·√f'c: As,mín = 5·vuv·blosa·bo/(FR·αs·fy) en blosa = {blosa:0} cm"));
        }
    }

    /// <summary>El momento de una combinación en la cara del elemento, a un lado: positivo si tensa abajo.</summary>
    private static double MomentoEnLaCara(Estado e, ZapataAislada z, string dir, int lado, double seccion)
    {
        var zap = z.Contorno();
        List<PuntoEnPlanta> region;

        if (dir == "x")
        {
            region = lado > 0 ? PoligonosConvexos.Rectangulo(seccion, -z.Ly / 2, z.Lx / 2, z.Ly / 2) : PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, seccion, z.Ly / 2);
        }
        else
        {
            region = lado > 0 ? PoligonosConvexos.Rectangulo(-z.Lx / 2, seccion, z.Lx / 2, z.Ly / 2) : PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, z.Lx / 2, seccion);
        }

        region = PoligonosConvexos.Recortar(region, zap);

        if (region.Count < 3)
        {
            return 0;
        }

        var x0 = dir == "x" ? seccion : 0;
        var y0 = dir == "y" ? seccion : 0;
        var integral = e.Diseno.Integrar(region, x0, y0);
        var m = PoligonosConvexos.Momentos(region);
        var brazo = dir == "x" ? integral.MomentoEnX - (e.PesoUniforme * (m.Sx - (x0 * m.A))) : integral.MomentoEnY - (e.PesoUniforme * (m.Sy - (y0 * m.A)));
        return lado > 0 ? brazo : -brazo;
    }

    /// <summary>El cortante neto de una combinación más allá de una sección: positivo hacia arriba.</summary>
    private static double CortanteMasAlla(Estado e, ZapataAislada z, string dir, int lado, double seccion)
    {
        var zap = z.Contorno();
        var region = dir == "x"
            ? (lado > 0 ? PoligonosConvexos.Rectangulo(seccion, -z.Ly / 2, z.Lx / 2, z.Ly / 2) : PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, seccion, z.Ly / 2))
            : (lado > 0 ? PoligonosConvexos.Rectangulo(-z.Lx / 2, seccion, z.Lx / 2, z.Ly / 2) : PoligonosConvexos.Rectangulo(-z.Lx / 2, -z.Ly / 2, z.Lx / 2, seccion));
        region = PoligonosConvexos.Recortar(region, zap);

        if (region.Count < 3)
        {
            return 0;
        }

        return e.Diseno.Integrar(region).Fuerza - (e.PesoUniforme * PoligonosConvexos.Area(region));
    }

    /// <summary>
    /// Las secciones críticas de flexión en una dirección: (posición, lado, volado disponible). Hay
    /// sección de un lado solo si la zapata sale más allá de la cara (el plano tangente) del elemento.
    /// </summary>
    /// <remarks>
    /// En una columna circular la sección está a 0.1D hacia adentro del plano tangente (tabla
    /// 9.4.7.4), pero lo que decide si hay volado es la cara: con la columna al ras de un borde no
    /// hay volado de ese lado, igual que con una rectangular. Antes se decidía con la sección a 0.4D,
    /// y la circular al ras dejaba un «volado» de 0.1D debajo de la propia columna, sin momento, cuyo
    /// anclaje (9.2.5.4) no cumplía nunca.
    /// </remarks>
    private static List<(double Seccion, int Lado, double Volado)> SeccionesCriticas(ZapataAislada z, string dir)
    {
        var (sx, sy) = z.Apoyo.DistanciaASeccionCritica();
        var (cx, cy) = z.Apoyo.MedioAnchoDeCaja();
        var centro = dir == "x" ? z.PosicionX : z.PosicionY;
        var dist = dir == "x" ? sx : sy;
        var cara = dir == "x" ? cx : cy;
        var lado = dir == "x" ? z.Lx : z.Ly;
        var salida = new List<(double, int, double)>();
        var mas = centro + dist;
        var menos = centro - dist;

        if (centro + cara < (lado / 2) - 1e-6 && mas < (lado / 2) - 1e-6)
        {
            salida.Add((mas, 1, (lado / 2) - mas));
        }

        if (centro - cara > (-lado / 2) + 1e-6 && menos > (-lado / 2) + 1e-6)
        {
            salida.Add((menos, -1, menos + (lado / 2)));
        }

        return salida;
    }

    private static void RevisarFlexion(ResultadoDeZapataAislada r, ZapataAislada z, ArmadoDeZapata armado, List<Estado> estados, CriteriosDeZapata cr, string dir, double d)
    {
        var c = z.Concreto;
        var a = z.Acero;
        var h = z.Espesor;
        var ancho = dir == "x" ? z.Ly : z.Lx;
        var parrilla = dir == "x" ? armado.InferiorX : armado.InferiorY;
        var superior = dir == "x" ? armado.SuperiorX : armado.SuperiorY;
        var secciones = SeccionesCriticas(z, dir);

        double muInf = 0, muSup = 0;
        string combInf = "", combSup = "";

        foreach (var e in estados)
        {
            foreach (var (s, lado, _) in secciones)
            {
                var m = MomentoEnLaCara(e, z, dir, lado, s);

                if (m > muInf)
                {
                    (muInf, combInf) = (m, e.Carga.Nombre);
                }

                if (-m > muSup)
                {
                    (muSup, combSup) = (-m, e.Carga.Nombre);
                }
            }
        }

        var seccion = SeccionDeViga.Rectangular(ancho, h);
        var asMin = 0.0018 * ancho * h;
        var asFlex = Flexion.AceroRequerido(muInf, seccion, d, c, a);
        var colocado = ParrillasDeCimentacion.AceroColocado(parrilla, dir == "x" ? z.Ly : z.Lx, z.Recubrimiento);
        var res = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(colocado, d) }, c, a);
        var sMax = Math.Min(2 * h, 45.0);

        // El concreto simple a tensión por flexión con h − 5 cm (12.5.2.1.b, 12.4.4, FR = 0.60).
        var hSimple = Math.Max(0, h - 5);
        var mSimple = FactoresDeResistencia.ConcretoSimple * 1.33 * c.Lambda * Math.Sqrt(c.Fc) * ancho * hSimple * hSimple / 6;
        var requiereSuperior = muSup > mSimple + 1e-6;

        r.Agregar(Revision.Resistencia($"Flexión en la cara, varillas en {dir} (lecho inferior)", Ntc + "9.4.7.4, 9.4.7.6 y 5.2", muInf, res.MR, "kg-cm",
            $"{(combInf.Length > 0 ? combInf : "sin momento positivo")}: {parrilla.Texto} en {ancho:0} cm, d = {d:0.0} cm, As = {colocado:0.00} cm²"));
        r.Agregar(Revision.Minimo($"Acero mínimo por flexión, varillas en {dir}", Ntc + "6.7.6.1.1 (por 9.4.7.2)", colocado, asMin, "cm²",
            $"0.0018·b·h = 0.0018·{ancho:0}·{h:0}"));
        r.Agregar(Revision.Maximo($"Separación de las varillas en {dir}", Ntc + "6.7.7.2.2", parrilla.SeparacionCentral is double sc ? Math.Max(sc, parrilla.Separacion) : parrilla.Separacion, sMax, "cm",
            "el menor de 2h y 45 cm en las secciones críticas"));
        r.Agregar(Revision.Minimo($"Sección controlada por tensión, varillas en {dir}", Ntc + "6.7.3.3.1 y tabla 3.8.2.2", res.Et, a.Ety + 0.003, "",
            $"εt = {res.Et:0.0000}"));

        // Anclaje desde la cara (9.2.5.4): el volado más corto que tenga momento.
        var volado = secciones.Count == 0 ? 0 : secciones.Min(t => t.Volado);
        var conGanchos = false;

        if (secciones.Count > 0 && muInf > 0)
        {
            var (rev, gancho) = ParrillasDeCimentacion.Anclaje($"parrilla inferior en {dir}", parrilla.Varilla, c, a, volado - z.Recubrimiento, false, z.Recubrimiento);
            r.Agregar(rev);
            conGanchos = gancho;
        }

        if (requiereSuperior)
        {
            if (superior is null)
            {
                r.Agregar(Revision.Resistencia($"Momento negativo en la cara, varillas en {dir}: sin parrilla superior lo toma el concreto simple", Ntc + "12.5.2.1 y 12.4.4",
                    muSup, mSimple, "kg-cm", $"{combSup}: MR = 0.60·1.33√f'c·b(h − 5)²/6; si no cumple, lleva parrilla superior"));
            }
            else
            {
                // La parrilla superior se coloca en espejo de la inferior: la dirección que va abajo
                // en la parrilla inferior va arriba (en la capa exterior) en la superior.
                var exterior = (dir == "x") == armado.XEnLaCapaInferior;
                var otra = dir == "x" ? armado.SuperiorY : armado.SuperiorX;
                var dSup = h - z.Recubrimiento - (superior.Varilla.DiametroCm / 2) - (exterior ? 0 : otra?.Varilla.DiametroCm ?? 0);
                var colSup = ParrillasDeCimentacion.AceroColocado(superior, ancho, z.Recubrimiento);
                var resSup = Flexion.Resistencia(seccion, new[] { new CapaDeAcero(colSup, dSup) }, c, a);
                r.Agregar(Revision.Resistencia($"Flexión en la cara, varillas en {dir} (lecho superior)", Ntc + "9.4.7.4 y 5.2", muSup, resSup.MR, "kg-cm",
                    $"{combSup}: {superior.Texto}, d = {dSup:0.0} cm"));
                r.Agregar(Revision.Minimo($"Acero mínimo de la parrilla superior en {dir}", Ntc + "6.7.6.1.1", colSup, asMin, "cm²",
                    "la cara superior trabaja a tensión: 0.0018·b·h cerca de ella"));
                r.Agregar(Revision.Maximo($"Separación de la parrilla superior en {dir}", Ntc + "6.7.7.2.2", superior.Separacion, sMax, "cm"));
            }
        }

        var f = new FlexionDeZapata
        {
            Direccion = dir,
            Ancho = ancho,
            D = d,
            MuInferior = muInf,
            CombinacionInferior = combInf,
            MuSuperior = muSup,
            CombinacionSuperior = combSup,
            AceroPorFlexion = asFlex,
            AceroMinimo = asMin,
            AceroColocado = colocado,
            MomentoResistente = res.MR,
            MomentoDelConcretoSimple = mSimple,
            RequiereParrillaSuperior = requiereSuperior,
            ConGanchos = conGanchos
        };

        if (dir == "x")
        {
            r.FlexionEnX = f;
        }
        else
        {
            r.FlexionEnY = f;
        }
    }

    private static void RevisarCortante(ResultadoDeZapataAislada r, ZapataAislada z, ArmadoDeZapata armado, List<Estado> estados, CriteriosDeZapata cr, string dir, double d)
    {
        var ancho = dir == "x" ? z.Ly : z.Lx;
        var parrilla = dir == "x" ? armado.InferiorX : armado.InferiorY;
        var colocado = ParrillasDeCimentacion.AceroColocado(parrilla, ancho, z.Recubrimiento);
        var vc = CortanteSinRefuerzo(z.Concreto, ancho, d, colocado / (ancho * d), cr.DespreciarFactorDeTamano);
        var secciones = SeccionesCriticas(z, dir).Where(t => t.Volado > d + 1e-6).ToList();

        if (secciones.Count == 0)
        {
            r.Avisos.Add($"El volado en {dir} no llega a d de la sección crítica: no hay sección de cortante en una dirección (9.4.8.2).");
            return;
        }

        double vu = 0;
        var comb = "";

        foreach (var e in estados)
        {
            foreach (var (s, lado, _) in secciones)
            {
                var v = CortanteMasAlla(e, z, dir, lado, s + (lado * d));

                if (Math.Abs(v) > vu)
                {
                    (vu, comb) = (Math.Abs(v), e.Carga.Nombre);
                }
            }
        }

        var cortante = new CortanteDeZapata(dir, vu, vc.VcR, comb, d);

        if (dir == "x")
        {
            r.CortanteEnX = cortante;
        }
        else
        {
            r.CortanteEnY = cortante;
        }

        r.Agregar(Revision.Resistencia($"Cortante en una dirección a d de la cara, sección perpendicular a {dir}", Ntc + "9.4.8.2 y 5.5.3.2.1", vu, vc.VcR, "kg",
            $"{(comb.Length > 0 ? comb : "sin cortante")}: b = {ancho:0} cm, d = {d:0.0} cm, ρ = {colocado / (ancho * d):0.00000}; {vc.Ecuacion}"
            + (cr.DespreciarFactorDeTamano ? " (λs despreciado por 9.3.1.6)" : "")));
    }

    /// <summary>
    /// Vc de un elemento sin refuerzo en el alma (5.5.3.2.1): el de la capa común, o con λs = 1 si
    /// se desprecia por 9.3.1.6 (la capa común no tiene esa opción).
    /// </summary>
    internal static ResistenciaDelConcreto CortanteSinRefuerzo(MaterialConcreto c, double bw, double d, double rho, bool despreciarLambdaS)
    {
        if (!despreciarLambdaS)
        {
            return CortanteUnaDireccion.SinRefuerzo(c, bw, d, rho);
        }

        var vc = 2.0 * c.Lambda * Math.Cbrt(Math.Max(rho, 0)) * c.RaizFcCortante * bw * d;
        return new ResistenciaDelConcreto(vc, "5.5.3.2.1.a con λs = 1 (9.3.1.6)");
    }

    /// <summary>La franja central de las zapatas rectangulares (9.4.7.8).</summary>
    private static void RevisarFranjaCentral(ResultadoDeZapataAislada r, ZapataAislada z, ArmadoDeZapata armado)
    {
        if (Math.Abs(z.Lx - z.Ly) < 1e-6)
        {
            return;
        }

        // Las varillas paralelas al lado menor se reparten en el lado mayor.
        var cortoEsY = z.Ly < z.Lx;
        var a1 = Math.Min(z.Lx, z.Ly);
        var a2 = Math.Max(z.Lx, z.Ly);
        var flex = cortoEsY ? r.FlexionEnY : r.FlexionEnX;
        var parrilla = cortoEsY ? armado.InferiorY : armado.InferiorX;

        if (flex is null)
        {
            return;
        }

        var total = Math.Max(flex.AceroPorFlexion ?? double.PositiveInfinity, flex.AceroMinimo);
        var gamma = 2 * a1 / (a1 + a2);
        var centro = cortoEsY ? z.PosicionX : z.PosicionY;
        var medio = a1 / 2;
        var c0 = Math.Clamp(centro, (-a2 / 2) + medio, (a2 / 2) - medio);
        var enFranja = ParrillasDeCimentacion.AceroEnFranja(parrilla, a2, z.Recubrimiento, c0 - medio, c0 + medio, centro, a1);
        r.Agregar(Revision.Minimo($"Acero en la franja central de ancho a1 (varillas paralelas al lado corto, en {(cortoEsY ? "y" : "x")})", Ntc + "9.4.7.8",
            enFranja, gamma * total, "cm²", $"2a1/(a1 + a2) = {gamma:0.000} del total ({total:0.00} cm²) en {a1:0} cm"));
    }

    private static void RevisarTransferencia(ResultadoDeZapataAislada r, ZapataAislada z, ArmadoDeZapata armado, IReadOnlyList<CargaEnCimentacion> ultimas, CriteriosDeZapata cr)
    {
        var apoyo = z.Apoyo;
        var contornoApoyo = apoyo.ContornoReal(z.PosicionX, z.PosicionY);
        var centro = new PuntoEnPlanta(z.PosicionX, z.PosicionY);
        var a2 = TransferenciaEnLaBase.AreaA2(contornoApoyo, apoyo.Lado1, centro, z.Contorno(), z.Espesor);
        var masAncho = z.Tipo == TipoDeZapataAislada.Central;
        var ap = TransferenciaEnLaBase.Aplastamiento(apoyo.Area, a2, masAncho, apoyo.Concreto ?? z.Concreto, z.Concreto);
        r.Aplastamiento = ap;

        // Las varillas descansan en la parrilla inferior: el anclaje es el espesor menos el recubrimiento y las dos capas.
        var parrillas = armado.InferiorX.Varilla.DiametroCm + armado.InferiorY.Varilla.DiametroCm;

        // En la interfaz dado–zapata baja también el peso del dado, con el factor de las permanentes de cada combinación.
        var pesoDado = z.Dado is null ? 0 : cr.PesoDelConcreto / 1e6 * z.Dado.Area * z.AlturaDelDado;
        var conDado = ultimas.Select(u => u with { P = u.P + (u.FactorDePermanentes * pesoDado) }).ToList();

        if (z.Dado is not null)
        {
            // Columna sobre el dado: el dado es el apoyo de la columna (A2 dentro del dado).
            var col = z.Columna;
            var contornoCol = col.ContornoReal(z.PosicionX, z.PosicionY);
            var contornoDado = z.Dado.ContornoReal(z.PosicionX, z.PosicionY)
                               ?? PoligonosConvexos.RectanguloGirado(z.PosicionX, z.PosicionY, z.Dado.Lado1 * Math.Sqrt(Math.PI) / 2, z.Dado.Lado1 * Math.Sqrt(Math.PI) / 2, 0);
            var a2c = TransferenciaEnLaBase.AreaA2(contornoCol, col.Lado1, centro, contornoDado, z.AlturaDelDado);
            var apc = TransferenciaEnLaBase.Aplastamiento(col.Area, a2c, true, col.Concreto ?? z.Concreto, z.Dado.Concreto ?? z.Concreto);
            TransferenciaEnLaBase.Revisar(r, "columna–dado", apc, armado.Espigas, col.Area, ultimas, 0,
                z.AlturaDelDado + z.Espesor - z.Recubrimiento - parrillas, cr.FriccionEnLaJunta, z.Dado.Concreto ?? z.Concreto, z.Acero);
            r.Avisos.Add("En la interfaz dado–zapata se revisan las varillas de la columna, que se prolongan hasta la parrilla; el refuerzo propio del dado se diseña como columna corta.");
        }

        TransferenciaEnLaBase.Revisar(r, z.Dado is null ? "columna–zapata" : "dado–zapata", ap, armado.Espigas, apoyo.Area, conDado, 0,
            (z.Dado is null ? 0 : z.AlturaDelDado) + z.Espesor - z.Recubrimiento - parrillas, cr.FriccionEnLaJunta, z.Concreto, z.Acero);
    }
}
