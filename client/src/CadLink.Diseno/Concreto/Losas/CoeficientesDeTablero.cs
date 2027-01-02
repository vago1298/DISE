namespace CadLink.Diseno.Concreto.Losas;

// ============================================================================
//  MOMENTOS EN LOSAS PERIMETRALMENTE APOYADAS (NTC-Concreto 2023, 3.4.2 a 3.4.4)
//
//  El método de coeficientes de la tabla 3.4.2.1 (franjas centrales): M = coeficiente·10⁻⁴·wu·a1²,
//  con el coeficiente interpolado linealmente en m = a1/a2 y elegido según el tipo de tablero (cuántos
//  y cuáles bordes son discontinuos) y el caso: I, losa colada monolíticamente con sus apoyos; II, no
//  monolítica. Las franjas de columna (de borde, de ancho a1/4, 6.7.4.1.4) llevan 0.60 de los
//  coeficientes (nota 1 de la tabla).
//
//    - 3.4.2.1: aplica si los tableros son aproximadamente rectangulares, la carga es aproximadamente
//      uniforme, los negativos del borde común de dos tableros no difieren más del 50 % del menor
//      (se revisa si se dan los tableros vecinos) y la viva no pasa de 2.5 veces la muerta en losas
//      monolíticas ni de 1.5 en las demás.
//    - Claros de cálculo (pie de la tabla): en el caso I, los claros libres entre paños; en el caso II,
//      los claros entre ejes sin exceder el claro libre más dos veces el espesor.
//    - 3.4.3.1: el desequilibrio en un borde común se distribuye 2/3 (monolíticos) o completo (no
//      monolíticos) en proporción a la rigidez d³/a1 de cada tablero. (El texto extraído de la norma
//      dice «d/a1» con un «3» suelto en la línea anterior: es el exponente de d³, como en la edición
//      2004.)
//    - 3.4.4.2: un muro sobre el tablero se toma como carga uniforme equivalente, su peso entre el área
//      del tablero por el factor de la tabla 3.4.4.2, si la carga lineal no pasa de la mitad de la
//      total (3.4.4.3).
//
//  La tabla no trae el tablero con dos bordes OPUESTOS discontinuos. Para ese caso se usa, como
//  criterio propio y del lado seguro, el tablero «extremo» que deja continuo uno solo de los dos
//  bordes continuos (menos restricción: positivos y negativos mayores) y se pone su negativo en los
//  dos bordes continuos; el resultado lo avisa.
//
//  Los coeficientes son los de la tabla 3.4.2.1 de la edición 2023 tal como están impresos (coinciden
//  con la hoja DATOS del libro «LOSA MACIZA - NTC 2023»). Algunos valores parecen erratas de la
//  norma y se reportan sin corregir: 2 597 (tablero de borde con un lado largo discontinuo, negativo
//  en bordes interiores, corto, m = 0.5, caso II; el doble del caso I, cuando en los demás tableros
//  la razón es 1.2 a 1.5), 446 (aislado, negativo largo, m = 0.5, entre valores de 330) y la serie
//  448, 402, 220, 313 (extremo con un lado corto continuo, negativo largo en bordes discontinuos).
//
//  Escrito desde cero con la NTC-Concreto 2023 (el original analizaba las losas por elementos
//  finitos y no tenía este método).
// ============================================================================

/// <summary>
/// Un borde del tablero visto en planta con el claro largo horizontal: los bordes largos (de longitud
/// a2) arriba y abajo, los cortos (de longitud a1) a la izquierda y a la derecha. El negativo de un
/// borde largo es un momento en la dirección corta; el de un borde corto, en la dirección larga.
/// </summary>
public enum BordeDeTablero
{
    /// <summary>Borde largo superior.</summary>
    LargoSuperior,

    /// <summary>Borde largo inferior.</summary>
    LargoInferior,

    /// <summary>Borde corto izquierdo.</summary>
    CortoIzquierdo,

    /// <summary>Borde corto derecho.</summary>
    CortoDerecho
}

/// <summary>Los tipos de tablero de la tabla 3.4.2.1.</summary>
public enum TipoDeTablero
{
    /// <summary>Interior: todos los bordes continuos.</summary>
    Interior,

    /// <summary>De borde: un lado corto discontinuo.</summary>
    BordeConLadoCortoDiscontinuo,

    /// <summary>De borde: un lado largo discontinuo.</summary>
    BordeConLadoLargoDiscontinuo,

    /// <summary>De esquina: dos lados adyacentes discontinuos.</summary>
    Esquina,

    /// <summary>Extremo: tres bordes discontinuos, un lado largo continuo.</summary>
    ExtremoConLadoLargoContinuo,

    /// <summary>Extremo: tres bordes discontinuos, un lado corto continuo.</summary>
    ExtremoConLadoCortoContinuo,

    /// <summary>Aislado: cuatro lados discontinuos.</summary>
    Aislado
}

/// <summary>Los renglones de la tabla 3.4.2.1 dentro de un tipo de tablero.</summary>
public enum MomentoDeTablero
{
    /// <summary>Negativo en bordes interiores (o en el borde continuo), claro corto.</summary>
    NegativoContinuoCorto,

    /// <summary>Negativo en bordes interiores (o en el borde continuo), claro largo.</summary>
    NegativoContinuoLargo,

    /// <summary>Negativo en bordes discontinuos, claro corto.</summary>
    NegativoDiscontinuoCorto,

    /// <summary>Negativo en bordes discontinuos, claro largo.</summary>
    NegativoDiscontinuoLargo,

    /// <summary>Positivo, claro corto.</summary>
    PositivoCorto,

    /// <summary>Positivo, claro largo.</summary>
    PositivoLargo
}

/// <summary>Un muro apoyado en el tablero (3.4.4.2).</summary>
/// <param name="Peso">El peso total del muro, kg.</param>
/// <param name="ParaleloAlLadoCorto">El muro es paralelo al lado corto (si no, al largo).</param>
public sealed record MuroSobreTablero(double Peso, bool ParaleloAlLadoCorto);

/// <summary>
/// El tablero vecino en un borde continuo, para 3.4.2.1 c) y la distribución de 3.4.3.1.
/// </summary>
/// <param name="Borde">El borde común (de este tablero).</param>
/// <param name="MomentoNegativo">El negativo del vecino en ese borde según su propio cálculo, kg-cm/m.</param>
/// <param name="Peralte">El peralte efectivo d del vecino, cm.</param>
/// <param name="ClaroCorto">El claro corto a1 del vecino, cm.</param>
public sealed record VecinoDeBorde(BordeDeTablero Borde, double MomentoNegativo, double Peralte, double ClaroCorto);

/// <summary>
/// Los momentos de diseño de un tablero por metro de ancho (franja central), kg-cm/m, y opcionalmente
/// el cortante. Los da la tabla 3.4.2.1 o un análisis externo (por ejemplo, elementos finitos): en ese
/// caso se construye directamente con los momentos del análisis.
/// </summary>
public sealed record MomentosDeTablero
{
    /// <summary>Positivo en la dirección corta, kg-cm/m.</summary>
    public required double PositivoCorto { get; init; }

    /// <summary>Positivo en la dirección larga, kg-cm/m.</summary>
    public required double PositivoLargo { get; init; }

    /// <summary>Negativo en el borde largo superior (dirección corta), kg-cm/m; 0 si no hay.</summary>
    public double NegativoLargoSuperior { get; init; }

    /// <summary>Negativo en el borde largo inferior (dirección corta), kg-cm/m.</summary>
    public double NegativoLargoInferior { get; init; }

    /// <summary>Negativo en el borde corto izquierdo (dirección larga), kg-cm/m.</summary>
    public double NegativoCortoIzquierdo { get; init; }

    /// <summary>Negativo en el borde corto derecho (dirección larga), kg-cm/m.</summary>
    public double NegativoCortoDerecho { get; init; }

    /// <summary>
    /// El cortante último a d del paño por metro, kg/m, si lo da el análisis; null: se estima con el
    /// área tributaria (DisenoDeLosaPerimetral).
    /// </summary>
    public double? CortanteUltimo { get; init; }

    /// <summary>La carga última uniforme con que se obtuvieron, kg/m² (para pasar a servicio en las flechas).</summary>
    public required double CargaUltima { get; init; }

    /// <summary>De dónde salen («tabla 3.4.2.1, caso I, tablero de esquina, m = 0.833» o «análisis externo»).</summary>
    public string Origen { get; init; } = "análisis externo";

    /// <summary>El tipo de tablero de la tabla (null con un análisis externo).</summary>
    public TipoDeTablero? Tipo { get; init; }

    /// <summary>Los coeficientes de la tabla, si salen de ella (en el orden de MomentoDeTablero).</summary>
    public IReadOnlyDictionary<MomentoDeTablero, double> Coeficientes { get; init; } = new Dictionary<MomentoDeTablero, double>();

    /// <summary>Lo que conviene saber de cómo se obtuvieron.</summary>
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();

    /// <summary>El negativo de un borde, kg-cm/m.</summary>
    public double Negativo(BordeDeTablero b) => b switch
    {
        BordeDeTablero.LargoSuperior => NegativoLargoSuperior,
        BordeDeTablero.LargoInferior => NegativoLargoInferior,
        BordeDeTablero.CortoIzquierdo => NegativoCortoIzquierdo,
        _ => NegativoCortoDerecho
    };

    /// <summary>Una copia con otro negativo en un borde.</summary>
    public MomentosDeTablero ConNegativo(BordeDeTablero b, double m) => b switch
    {
        BordeDeTablero.LargoSuperior => this with { NegativoLargoSuperior = m },
        BordeDeTablero.LargoInferior => this with { NegativoLargoInferior = m },
        BordeDeTablero.CortoIzquierdo => this with { NegativoCortoIzquierdo = m },
        _ => this with { NegativoCortoDerecho = m }
    };
}

/// <summary>La tabla 3.4.2.1 y lo que la acompaña en 3.4.3 y 3.4.4.</summary>
public static class CoeficientesDeTablero
{
    /// <summary>Las relaciones m = a1/a2 de las columnas de la tabla.</summary>
    public static IReadOnlyList<double> Relaciones { get; } = new[] { 0.0, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0 };

    /// <summary>Factor de las franjas de columna (nota 1 de la tabla 3.4.2.1).</summary>
    public const double FactorDeFranjaDeColumna = 0.60;

    /// <summary>
    /// Los renglones de la tabla: por cada m de 0, 0.5 … 1.0, el valor del caso I y el del caso II.
    /// </summary>
    private static readonly Dictionary<(TipoDeTablero, MomentoDeTablero), double[]> Tabla = new()
    {
        [(TipoDeTablero.Interior, MomentoDeTablero.NegativoContinuoCorto)] = new double[] { 998, 1018, 1160, 1450, 907, 1096, 736, 894, 607, 742, 503, 619, 418, 519 },
        [(TipoDeTablero.Interior, MomentoDeTablero.NegativoContinuoLargo)] = new double[] { 516, 544, 550, 630, 517, 620, 492, 604, 466, 577, 436, 543, 418, 519 },
        [(TipoDeTablero.Interior, MomentoDeTablero.PositivoCorto)] = new double[] { 630, 668, 312, 322, 331, 310, 330, 329, 298, 302, 256, 259, 209, 209 },
        [(TipoDeTablero.Interior, MomentoDeTablero.PositivoLargo)] = new double[] { 175, 181, 139, 144, 174, 139, 200, 172, 213, 192, 216, 204, 209, 209 },

        [(TipoDeTablero.BordeConLadoCortoDiscontinuo, MomentoDeTablero.NegativoContinuoCorto)] = new double[] { 998, 1018, 1163, 1691, 965, 1326, 785, 1072, 652, 895, 546, 746, 460, 639 },
        [(TipoDeTablero.BordeConLadoCortoDiscontinuo, MomentoDeTablero.NegativoContinuoLargo)] = new double[] { 516, 544, 561, 630, 525, 620, 498, 604, 470, 577, 440, 543, 421, 639 },
        [(TipoDeTablero.BordeConLadoCortoDiscontinuo, MomentoDeTablero.NegativoDiscontinuoLargo)] = new double[] { 326, 0, 258, 0, 248, 0, 236, 0, 222, 0, 206, 0, 190, 0 },
        [(TipoDeTablero.BordeConLadoCortoDiscontinuo, MomentoDeTablero.PositivoCorto)] = new double[] { 630, 668, 329, 356, 292, 306, 331, 288, 311, 307, 276, 288, 238, 255 },
        [(TipoDeTablero.BordeConLadoCortoDiscontinuo, MomentoDeTablero.PositivoLargo)] = new double[] { 179, 187, 232, 201, 263, 225, 266, 254, 266, 270, 263, 277, 286, 346 },

        [(TipoDeTablero.BordeConLadoLargoDiscontinuo, MomentoDeTablero.NegativoContinuoCorto)] = new double[] { 1060, 1143, 1292, 2597, 981, 1219, 777, 965, 628, 777, 512, 596, 421, 519 },
        [(TipoDeTablero.BordeConLadoLargoDiscontinuo, MomentoDeTablero.NegativoContinuoLargo)] = new double[] { 587, 687, 566, 883, 540, 829, 513, 769, 482, 735, 483, 700, 461, 652 },
        [(TipoDeTablero.BordeConLadoLargoDiscontinuo, MomentoDeTablero.NegativoDiscontinuoCorto)] = new double[] { 651, 0, 362, 0, 321, 0, 283, 0, 250, 0, 219, 0, 190, 0 },
        [(TipoDeTablero.BordeConLadoLargoDiscontinuo, MomentoDeTablero.PositivoCorto)] = new double[] { 751, 912, 458, 561, 433, 520, 383, 443, 323, 373, 293, 321, 286, 346 },
        [(TipoDeTablero.BordeConLadoLargoDiscontinuo, MomentoDeTablero.PositivoLargo)] = new double[] { 185, 200, 217, 235, 237, 274, 248, 289, 250, 287, 243, 282, 238, 266 },

        [(TipoDeTablero.Esquina, MomentoDeTablero.NegativoContinuoCorto)] = new double[] { 1060, 1143, 1382, 1899, 1046, 1410, 830, 1119, 675, 785, 557, 759, 465, 652 },
        [(TipoDeTablero.Esquina, MomentoDeTablero.NegativoContinuoLargo)] = new double[] { 600, 713, 580, 875, 545, 829, 516, 769, 484, 704, 486, 700, 465, 652 },
        [(TipoDeTablero.Esquina, MomentoDeTablero.NegativoDiscontinuoCorto)] = new double[] { 651, 0, 362, 0, 321, 0, 277, 0, 250, 0, 219, 0, 190, 0 },
        [(TipoDeTablero.Esquina, MomentoDeTablero.NegativoDiscontinuoLargo)] = new double[] { 326, 0, 333, 0, 320, 0, 298, 0, 270, 0, 241, 0, 190, 0 },
        [(TipoDeTablero.Esquina, MomentoDeTablero.PositivoCorto)] = new double[] { 751, 912, 452, 523, 437, 535, 397, 490, 338, 436, 306, 386, 296, 381 },
        [(TipoDeTablero.Esquina, MomentoDeTablero.PositivoLargo)] = new double[] { 191, 212, 298, 345, 294, 362, 292, 368, 288, 365, 274, 358, 289, 381 },

        [(TipoDeTablero.ExtremoConLadoLargoContinuo, MomentoDeTablero.NegativoContinuoCorto)] = new double[] { 1060, 1143, 1470, 2146, 1108, 1602, 882, 1272, 730, 1050, 650, 886, 570, 710 },
        [(TipoDeTablero.ExtremoConLadoLargoContinuo, MomentoDeTablero.NegativoDiscontinuoCorto)] = new double[] { 651, 0, 370, 0, 340, 0, 310, 0, 280, 0, 250, 0, 220, 0 },
        [(TipoDeTablero.ExtremoConLadoLargoContinuo, MomentoDeTablero.NegativoDiscontinuoLargo)] = new double[] { 220, 0, 361, 0, 337, 0, 310, 0, 280, 0, 220, 0, 220, 0 },
        [(TipoDeTablero.ExtremoConLadoLargoContinuo, MomentoDeTablero.PositivoCorto)] = new double[] { 751, 912, 730, 800, 670, 760, 610, 710, 550, 650, 490, 600, 430, 540 },
        [(TipoDeTablero.ExtremoConLadoLargoContinuo, MomentoDeTablero.PositivoLargo)] = new double[] { 185, 200, 430, 520, 430, 520, 430, 520, 430, 520, 430, 520, 430, 520 },

        [(TipoDeTablero.ExtremoConLadoCortoContinuo, MomentoDeTablero.NegativoContinuoLargo)] = new double[] { 570, 710, 570, 1172, 570, 1122, 570, 1042, 570, 949, 570, 852, 570, 710 },
        [(TipoDeTablero.ExtremoConLadoCortoContinuo, MomentoDeTablero.NegativoDiscontinuoCorto)] = new double[] { 570, 0, 480, 0, 420, 0, 370, 0, 310, 0, 270, 0, 220, 0 },
        [(TipoDeTablero.ExtremoConLadoCortoContinuo, MomentoDeTablero.NegativoDiscontinuoLargo)] = new double[] { 330, 0, 448, 0, 402, 0, 220, 0, 313, 0, 220, 0, 220, 0 },
        [(TipoDeTablero.ExtremoConLadoCortoContinuo, MomentoDeTablero.PositivoCorto)] = new double[] { 1100, 1670, 960, 1060, 840, 950, 730, 850, 620, 740, 540, 660, 430, 520 },
        [(TipoDeTablero.ExtremoConLadoCortoContinuo, MomentoDeTablero.PositivoLargo)] = new double[] { 200, 250, 430, 540, 430, 540, 430, 540, 430, 540, 430, 540, 430, 540 },

        [(TipoDeTablero.Aislado, MomentoDeTablero.NegativoDiscontinuoCorto)] = new double[] { 570, 0, 550, 0, 530, 0, 470, 0, 430, 0, 380, 0, 330, 0 },
        [(TipoDeTablero.Aislado, MomentoDeTablero.NegativoDiscontinuoLargo)] = new double[] { 330, 0, 446, 0, 330, 0, 330, 0, 330, 0, 330, 0, 330, 0 },
        [(TipoDeTablero.Aislado, MomentoDeTablero.PositivoCorto)] = new double[] { 1100, 1670, 830, 1380, 800, 1330, 720, 1190, 640, 1070, 570, 950, 500, 830 },
        [(TipoDeTablero.Aislado, MomentoDeTablero.PositivoLargo)] = new double[] { 200, 250, 500, 830, 500, 830, 500, 830, 500, 830, 500, 830, 500, 830 }
    };

    /// <summary>
    /// El coeficiente de la tabla interpolado linealmente en m; null si el renglón no existe en ese
    /// tipo de tablero.
    /// </summary>
    public static double? Coeficiente(TipoDeTablero tipo, MomentoDeTablero momento, double m, bool monolitico)
    {
        if (!Tabla.TryGetValue((tipo, momento), out var fila))
        {
            return null;
        }

        var caso = monolitico ? 0 : 1;
        m = Math.Clamp(m, 0.0, 1.0);
        var i = 1;

        while (i < Relaciones.Count - 1 && m > Relaciones[i] + 1e-12)
        {
            i++;
        }

        var m0 = Relaciones[i - 1];
        var m1 = Relaciones[i];
        var v0 = fila[(2 * (i - 1)) + caso];
        var v1 = fila[(2 * i) + caso];
        return v0 + ((v1 - v0) * (m - m0) / (m1 - m0));
    }

    /// <summary>
    /// El tipo de tablero según sus bordes discontinuos. «Aproximado» indica dos bordes opuestos
    /// discontinuos, que la tabla no trae (se usa el tablero extremo, del lado seguro).
    /// </summary>
    public static (TipoDeTablero Tipo, bool Aproximado) Clasificar(IReadOnlyCollection<BordeDeTablero> discontinuos)
    {
        var largos = discontinuos.Count(b => b is BordeDeTablero.LargoSuperior or BordeDeTablero.LargoInferior);
        var cortos = discontinuos.Count(b => b is BordeDeTablero.CortoIzquierdo or BordeDeTablero.CortoDerecho);

        return (largos, cortos) switch
        {
            (0, 0) => (TipoDeTablero.Interior, false),
            (0, 1) => (TipoDeTablero.BordeConLadoCortoDiscontinuo, false),
            (1, 0) => (TipoDeTablero.BordeConLadoLargoDiscontinuo, false),
            (1, 1) => (TipoDeTablero.Esquina, false),
            (1, 2) => (TipoDeTablero.ExtremoConLadoLargoContinuo, false),
            (2, 1) => (TipoDeTablero.ExtremoConLadoCortoContinuo, false),
            (2, 2) => (TipoDeTablero.Aislado, false),
            (0, 2) => (TipoDeTablero.ExtremoConLadoLargoContinuo, true),
            _ => (TipoDeTablero.ExtremoConLadoCortoContinuo, true)
        };
    }

    /// <summary>El renglón de la tabla que da el negativo de un borde.</summary>
    public static MomentoDeTablero RenglonDelBorde(BordeDeTablero b, bool continuo) =>
        (b is BordeDeTablero.LargoSuperior or BordeDeTablero.LargoInferior, continuo) switch
        {
            (true, true) => MomentoDeTablero.NegativoContinuoCorto,
            (true, false) => MomentoDeTablero.NegativoDiscontinuoCorto,
            (false, true) => MomentoDeTablero.NegativoContinuoLargo,
            _ => MomentoDeTablero.NegativoDiscontinuoLargo
        };

    /// <summary>El factor de la tabla 3.4.4.2, interpolado entre m = 0.5, 0.8 y 1.0 (fuera de ese intervalo, el del extremo).</summary>
    public static double FactorDeMuro(double m, bool paraleloAlLadoCorto)
    {
        var f = paraleloAlLadoCorto ? new[] { 1.3, 1.5, 1.6 } : new[] { 1.8, 1.7, 1.6 };
        m = Math.Clamp(m, 0.5, 1.0);
        return m <= 0.8 ? f[0] + ((f[1] - f[0]) * (m - 0.5) / 0.3) : f[1] + ((f[2] - f[1]) * (m - 0.8) / 0.2);
    }

    /// <summary>
    /// La distribución del desequilibrio de 3.4.3.1 en un borde común: 2/3 del desequilibrio si los
    /// tableros son monolíticos con sus apoyos y todo si no lo son, en proporción a las rigideces.
    /// Devuelve los dos negativos corregidos.
    /// </summary>
    /// <param name="kPropio">Rigidez del tablero, d³/a1.</param>
    /// <param name="kVecino">Rigidez del vecino, d³/a1.</param>
    public static (double Propio, double Vecino) DistribuirDesequilibrio(double mPropio, double kPropio, double mVecino, double kVecino, bool monolitico)
    {
        var distribuido = (monolitico ? 2.0 / 3.0 : 1.0) * (mPropio - mVecino);
        var suma = kPropio + kVecino;
        return (mPropio - (distribuido * kPropio / suma), mVecino + (distribuido * kVecino / suma));
    }

    /// <summary>
    /// Los momentos del tablero por la tabla 3.4.2.1 con la carga última del tablero (incluidos los
    /// muros como carga equivalente), sin la distribución de 3.4.3 (la hace el diseño, que conoce los
    /// vecinos).
    /// </summary>
    public static MomentosDeTablero Momentos(TableroPerimetral t)
    {
        var (tipo, aproximado) = Clasificar(t.BordesDiscontinuos);
        var m = t.RelacionDeLados;
        var wu = t.CargaUltima;
        var factor = 1e-4 * wu * (t.A1 / 100.0) * (t.A1 / 100.0) * 100.0;   // kg-cm/m por unidad de coeficiente
        var coef = new Dictionary<MomentoDeTablero, double>();
        var avisos = new List<string>();

        double De(MomentoDeTablero renglon)
        {
            var c = Coeficiente(tipo, renglon, m, t.Monolitico) ?? 0.0;
            coef[renglon] = c;
            return c * factor;
        }

        double Borde(BordeDeTablero b) => De(RenglonDelBorde(b, !t.BordesDiscontinuos.Contains(b)));

        if (aproximado)
        {
            avisos.Add($"La tabla 3.4.2.1 no trae el tablero con dos bordes opuestos discontinuos: se usó el tablero «{tipo}» (del lado seguro) y su negativo en los dos bordes continuos.");
        }

        if (m < 0.5)
        {
            avisos.Add($"m = {m:0.000} < 0.5 (relación de lados mayor que 2): el comentario de 6.7.3 recomienda diseñar como losa en una dirección (6.6).");
        }

        return new MomentosDeTablero
        {
            PositivoCorto = De(MomentoDeTablero.PositivoCorto),
            PositivoLargo = De(MomentoDeTablero.PositivoLargo),
            NegativoLargoSuperior = Borde(BordeDeTablero.LargoSuperior),
            NegativoLargoInferior = Borde(BordeDeTablero.LargoInferior),
            NegativoCortoIzquierdo = Borde(BordeDeTablero.CortoIzquierdo),
            NegativoCortoDerecho = Borde(BordeDeTablero.CortoDerecho),
            CargaUltima = wu,
            Tipo = tipo,
            Coeficientes = coef,
            Avisos = avisos,
            Origen = $"tabla 3.4.2.1, caso {(t.Monolitico ? "I" : "II")}, tablero {tipo}, m = {m:0.000}, M = coeficiente·10⁻⁴·wu·a1² con a1 = {t.A1:0.#} cm"
        };
    }
}
