namespace CadLink.Diseno.Integracion;

// ============================================================================
//  EL MODELO NEUTRO DE FUERZAS: LO QUE DEL ANÁLISIS NECESITA EL DISEÑO
//
//  Un edificio analizado, sin nada de ETABS: los niveles, la cuadrícula, las barras (vigas y
//  columnas) con su sección y sus extremos, los piers de los muros, los nudos de la base y, por
//  cada caso o combinación leída, las fuerzas de cada barra en sus estaciones, las de cada pier
//  y las reacciones de cada nudo de la base. Lo llena CadLink.Etabs (FuerzasEtabs) y también se
//  puede armar a mano o desde un archivo: el ensamble y el diseño no saben de dónde salió.
//
//  UNIDADES: kg, cm, kg-cm. Las coordenadas en cm, en el sistema global del modelo.
//
//  CONVENCIÓN DE LAS FUERZAS: la de ETABS, sin tocar, para que un número de aquí se pueda
//  comparar a simple vista con la tabla de ETABS:
//    - Ejes locales de la barra: 1 del nudo I al J; en vigas horizontales, 2 hacia arriba (+Z) y
//      3 = 1 × 2; en columnas, 2 en la dirección del ángulo de la barra (con ángulo 0, +X) y
//      3 = 1 × 2. El ángulo gira el eje 2 alrededor del 1.
//    - P, V2, V3, T, M2, M3 son las resultantes en la cara positiva (la de normal +1): P positiva
//      en tensión; M3 positivo comprime la fibra +2 (en una viga horizontal, momento positivo
//      = tensión abajo); M2 positivo tensa la fibra +3; V2 = −dM3/dx1. P, T y M3 no cambian si la
//      barra se dibuja al revés; V2 y M2 sí (CSI Analysis Reference Manual, «Frame element
//      internal forces»).
//    - Distancia: la de ETABS (ObjSta), medida desde el nudo I.
//    - Reacciones de la base (JointReact): las fuerzas que el apoyo ejerce sobre la estructura,
//      en ejes globales: F3 positiva hacia arriba.
//    - Fuerzas de pier (PierForce): como las barras, con el eje 2 del pier a lo largo del muro;
//      cada renglón dice si es arriba («Top») o abajo («Bottom») del pier en ese nivel.
//
//  LOS PASOS. Una combinación de varios valores (espectral, envolvente, paso a paso) trae más de
//  un renglón por estación («Max» y «Min»): se guardan todos, con su paso, y el que diseña decide
//  cómo usarlos (CombinacionesDelModelo). Aquí no se envuelve nada.
//
//  Escrito desde cero para CadLink (el programa original guardaba ya envuelto: ver
//  CombinacionesDelModelo y la revisión técnica, problema 10).
// ============================================================================

/// <summary>Un punto del modelo, en cm, en el sistema global.</summary>
public readonly record struct PuntoDelModelo(double X, double Y, double Z);

/// <summary>La forma de la sección de una barra, como importa al diseño.</summary>
public enum FormaDeSeccion
{
    /// <summary>Rectangular de concreto.</summary>
    Rectangular,

    /// <summary>Circular de concreto.</summary>
    Circular,

    /// <summary>Cualquier otra (T, L, Section Designer, acero): no se diseña aquí.</summary>
    Otra
}

/// <summary>Una sección de barra del modelo.</summary>
/// <param name="Nombre">El nombre de la sección en el modelo («V30X60»): es el TIPO de la tabla de CadLink.</param>
/// <param name="Forma">Rectangular, circular u otra.</param>
/// <param name="T3">Peralte: la dimensión que se mide sobre el eje local 2, cm (el diámetro en la circular).</param>
/// <param name="T2">Ancho: la dimensión que se mide sobre el eje local 3, cm (igual a T3 en la circular).</param>
/// <param name="Material">El nombre del material que el modelo le asigna, para elegir su f'c.</param>
public sealed record SeccionDeBarra(string Nombre, FormaDeSeccion Forma, double T3, double T2, string Material = "")
{
    /// <summary>¿Trae medidas con las que se pueda diseñar?</summary>
    public bool TieneMedidas => T3 > 0 && (Forma == FormaDeSeccion.Circular || T2 > 0);
}

/// <summary>Qué es una barra por su geometría.</summary>
public enum TipoDeBarra
{
    /// <summary>Horizontal (los dos extremos a la misma cota, ±5 cm).</summary>
    Viga,

    /// <summary>Vertical (los dos extremos en la misma vertical, ±1 cm).</summary>
    Columna,

    /// <summary>Ni una ni otra: rampas, diagonales, techos inclinados.</summary>
    Diagonal
}

/// <summary>
/// Las fuerzas de una barra en una estación, para un caso o combinación y un paso, con la
/// convención de ETABS (ver el encabezado del archivo). kg y kg-cm.
/// </summary>
/// <param name="Distancia">Distancia desde el nudo I, cm (ObjSta).</param>
/// <param name="Paso">El paso de ETABS: «Max», «Min» o vacío en una combinación de un solo valor.</param>
/// <param name="P">Fuerza axial, positiva en tensión, kg.</param>
/// <param name="V2">Cortante en la dirección 2, kg.</param>
/// <param name="V3">Cortante en la dirección 3, kg.</param>
/// <param name="T">Momento torsionante, kg-cm.</param>
/// <param name="M2">Momento alrededor del eje 2, kg-cm.</param>
/// <param name="M3">Momento alrededor del eje 3, kg-cm.</param>
public readonly record struct FuerzaEnEstacion(double Distancia, string Paso, double P, double V2, double V3, double T, double M2, double M3);

/// <summary>Una barra del modelo (viga, columna o diagonal) con sus fuerzas.</summary>
public sealed class BarraDelModelo
{
    /// <summary>Lo que se tolera para tomar una barra por horizontal: 5 cm de desnivel (el mismo criterio del original).</summary>
    public const double DesnivelDeViga = 5.0;

    /// <summary>Lo que se tolera para tomar una barra por vertical: 1 cm en planta.</summary>
    public const double DesplomeDeColumna = 1.0;

    /// <summary>El nombre único en el modelo (el «Unique Name» de ETABS): con él llegan las fuerzas.</summary>
    public required string Nombre { get; init; }

    /// <summary>La etiqueta que ve el usuario («B12», «C3»); se repite en cada nivel.</summary>
    public string Etiqueta { get; init; } = string.Empty;

    /// <summary>El nivel al que pertenece (en ETABS, el del extremo superior).</summary>
    public string Nivel { get; init; } = string.Empty;

    /// <summary>La sección.</summary>
    public required SeccionDeBarra Seccion { get; init; }

    /// <summary>El nudo I, cm.</summary>
    public required PuntoDelModelo I { get; init; }

    /// <summary>El nudo J, cm.</summary>
    public required PuntoDelModelo J { get; init; }

    /// <summary>El nombre del nudo I en el modelo (para encontrar su reacción).</summary>
    public string NudoI { get; init; } = string.Empty;

    /// <summary>El nombre del nudo J en el modelo.</summary>
    public string NudoJ { get; init; } = string.Empty;

    /// <summary>El giro del eje local 2 alrededor del 1, grados (GetLocalAxes).</summary>
    public double Angulo { get; init; }

    /// <summary>
    /// Cuánto queda corrido en planta el centro de la sección respecto de la línea de los nudos, en x,
    /// cm: el punto de inserción y los desplazamientos de los extremos. Con él se ubica la huella real
    /// de una columna excéntrica (el original la ponía en el nudo; revisión técnica, «sospechas»).
    /// </summary>
    public double CorrimientoX { get; init; }

    /// <summary>Lo mismo en y, cm.</summary>
    public double CorrimientoY { get; init; }

    /// <summary>Las fuerzas por caso o combinación, en el orden en que llegaron.</summary>
    public Dictionary<string, List<FuerzaEnEstacion>> Fuerzas { get; } = new(StringComparer.Ordinal);

    /// <summary>La longitud de nudo a nudo, cm.</summary>
    public double Longitud => Math.Sqrt(Cuadrado(J.X - I.X) + Cuadrado(J.Y - I.Y) + Cuadrado(J.Z - I.Z));

    /// <summary>La longitud en planta, cm.</summary>
    public double LongitudEnPlanta => Math.Sqrt(Cuadrado(J.X - I.X) + Cuadrado(J.Y - I.Y));

    /// <summary>Viga, columna o diagonal, por su geometría.</summary>
    public TipoDeBarra Tipo =>
        LongitudEnPlanta <= DesplomeDeColumna ? TipoDeBarra.Columna
        : Math.Abs(J.Z - I.Z) <= DesnivelDeViga ? TipoDeBarra.Viga
        : TipoDeBarra.Diagonal;

    /// <summary>El extremo de abajo (el de menor cota).</summary>
    public PuntoDelModelo Inferior => I.Z <= J.Z ? I : J;

    /// <summary>El extremo de arriba.</summary>
    public PuntoDelModelo Superior => I.Z <= J.Z ? J : I;

    /// <summary>El nombre del nudo de abajo.</summary>
    public string NudoInferior => I.Z <= J.Z ? NudoI : NudoJ;

    /// <summary>Cómo se la nombra en un aviso: «B12 (N1)».</summary>
    public string Identificacion => Etiqueta.Length > 0 ? $"{Etiqueta} ({Nivel})" : Nombre;

    /// <summary>Agrega el renglón de un caso o combinación.</summary>
    public void Agregar(string combinacion, FuerzaEnEstacion f)
    {
        if (!Fuerzas.TryGetValue(combinacion, out var lista))
        {
            lista = new List<FuerzaEnEstacion>();
            Fuerzas[combinacion] = lista;
        }

        lista.Add(f);
    }

    private static double Cuadrado(double x) => x * x;
}

/// <summary>Las fuerzas de un pier en un renglón de PierForce, con la convención de ETABS. kg y kg-cm.</summary>
/// <param name="Ubicacion">«Top» o «Bottom»: arriba o abajo del pier en su nivel.</param>
/// <param name="P">Axial, positiva en tensión.</param>
/// <param name="V2">Cortante en el plano del muro.</param>
/// <param name="V3">Cortante fuera del plano.</param>
/// <param name="T">Torsión.</param>
/// <param name="M2">Momento fuera del plano.</param>
/// <param name="M3">Momento en el plano del muro.</param>
public readonly record struct FuerzaDePier(string Ubicacion, double P, double V2, double V3, double T, double M2, double M3)
{
    /// <summary>¿Es la de abajo del pier («Bottom»)?</summary>
    public bool EnLaBase => Ubicacion.TrimStart().StartsWith("B", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Un pier de muro en un nivel: su geometría en planta (la de PierLabel.GetSectionProperties) y sus
/// fuerzas por combinación. El pier se toma como un muro recto: un pier en L o en T se debe partir
/// en piers rectos para que sus apoyos de vigas salgan bien.
/// </summary>
public sealed class PierDelModelo
{
    /// <summary>La etiqueta del pier («M1»).</summary>
    public required string Nombre { get; init; }

    /// <summary>El nivel.</summary>
    public required string Nivel { get; init; }

    /// <summary>Ángulo del eje 2 del pier (a lo largo del muro) desde +X, grados.</summary>
    public double Angulo { get; init; }

    /// <summary>Largo del muro abajo, cm.</summary>
    public double LongitudInferior { get; init; }

    /// <summary>Espesor abajo, cm.</summary>
    public double EspesorInferior { get; init; }

    /// <summary>Largo del muro arriba, cm.</summary>
    public double LongitudSuperior { get; init; }

    /// <summary>Espesor arriba, cm.</summary>
    public double EspesorSuperior { get; init; }

    /// <summary>El centroide de la sección de abajo, cm.</summary>
    public PuntoDelModelo CentroInferior { get; init; }

    /// <summary>El centroide de la sección de arriba, cm.</summary>
    public PuntoDelModelo CentroSuperior { get; init; }

    /// <summary>El material del pier.</summary>
    public string Material { get; init; } = string.Empty;

    /// <summary>Las fuerzas por caso o combinación, en el orden en que llegaron.</summary>
    public Dictionary<string, List<FuerzaDePier>> Fuerzas { get; } = new(StringComparer.Ordinal);

    /// <summary>«M1 (N1)».</summary>
    public string Identificacion => $"{Nombre} ({Nivel})";

    /// <summary>Agrega un renglón.</summary>
    public void Agregar(string combinacion, FuerzaDePier f)
    {
        if (!Fuerzas.TryGetValue(combinacion, out var lista))
        {
            lista = new List<FuerzaDePier>();
            Fuerzas[combinacion] = lista;
        }

        lista.Add(f);
    }
}

/// <summary>Una reacción de un nudo de la base (JointReact), en ejes globales: lo que el apoyo ejerce sobre la estructura.</summary>
/// <param name="Paso">«Max», «Min» o vacío.</param>
/// <param name="F1">Fuerza en X, kg.</param>
/// <param name="F2">Fuerza en Y, kg.</param>
/// <param name="F3">Fuerza en Z, kg (positiva hacia arriba).</param>
/// <param name="M1">Momento alrededor de X, kg-cm (regla de la mano derecha).</param>
/// <param name="M2">Momento alrededor de Y, kg-cm.</param>
/// <param name="M3">Momento alrededor de Z, kg-cm.</param>
public readonly record struct ReaccionEnApoyo(string Paso, double F1, double F2, double F3, double M1, double M2, double M3);

/// <summary>Un nudo con apoyo y sus reacciones por combinación.</summary>
public sealed class ApoyoDelModelo
{
    /// <summary>El nombre del nudo en el modelo.</summary>
    public required string Nudo { get; init; }

    /// <summary>Dónde está, cm.</summary>
    public required PuntoDelModelo Posicion { get; init; }

    /// <summary>Las reacciones por caso o combinación.</summary>
    public Dictionary<string, List<ReaccionEnApoyo>> Reacciones { get; } = new(StringComparer.Ordinal);

    /// <summary>Agrega un renglón.</summary>
    public void Agregar(string combinacion, ReaccionEnApoyo r)
    {
        if (!Reacciones.TryGetValue(combinacion, out var lista))
        {
            lista = new List<ReaccionEnApoyo>();
            Reacciones[combinacion] = lista;
        }

        lista.Add(r);
    }
}

/// <summary>Un nivel del modelo.</summary>
/// <param name="Nombre">Su nombre («N1», «AZOTEA»).</param>
/// <param name="Elevacion">Cota, cm.</param>
/// <param name="Altura">Altura del entrepiso que termina en él, cm.</param>
public sealed record NivelDelModelo(string Nombre, double Elevacion, double Altura);

/// <summary>
/// Un eje de la cuadrícula, ya en coordenadas globales: la recta que pasa por (X0, Y0) con dirección
/// (Ux, Uy). Se guarda así, con el origen y el giro del sistema de ejes ya aplicados, para que nadie
/// vuelva a leer la ordenada como si el sistema estuviera en el origen y sin girar (el error del
/// original: revisión técnica, problema 9).
/// </summary>
/// <param name="Nombre">El nombre de la burbuja («A», «3»).</param>
/// <param name="X0">Un punto del eje, x, cm.</param>
/// <param name="Y0">Un punto del eje, y, cm.</param>
/// <param name="Ux">Dirección del eje, componente x (unitaria).</param>
/// <param name="Uy">Dirección del eje, componente y.</param>
/// <param name="Sistema">El sistema de ejes al que pertenece.</param>
public sealed record EjeDeCuadricula(string Nombre, double X0, double Y0, double Ux, double Uy, string Sistema = "")
{
    /// <summary>
    /// El eje de un sistema cartesiano con origen (xo, yo) y giro rz (grados, antihorario): una línea
    /// «X» (de x local constante, que corre en la dirección local y) o una «Y».
    /// </summary>
    public static EjeDeCuadricula DeSistema(string nombre, bool lineaX, double ordenada, double xo, double yo, double rz, string sistema = "")
    {
        var g = rz * Math.PI / 180.0;
        var (c, s) = (Math.Cos(g), Math.Sin(g));

        // El punto (ordenada, 0) o (0, ordenada) en los ejes del sistema, llevado a globales.
        var (lx, ly) = lineaX ? (ordenada, 0.0) : (0.0, ordenada);
        var (dx, dy) = lineaX ? (0.0, 1.0) : (1.0, 0.0);
        return new EjeDeCuadricula(nombre, xo + (c * lx) - (s * ly), yo + (s * lx) + (c * ly), (c * dx) - (s * dy), (s * dx) + (c * dy), sistema);
    }

    /// <summary>Distancia de un punto a la recta del eje, cm.</summary>
    public double Distancia(double x, double y) => Math.Abs(((x - X0) * Uy) - ((y - Y0) * Ux));
}

/// <summary>El estado de un caso de carga en ETABS (Analyze.GetCaseStatus).</summary>
public enum EstadoDelCaso
{
    /// <summary>No se pudo leer.</summary>
    Desconocido = 0,

    /// <summary>1: no se ha corrido.</summary>
    SinCorrer = 1,

    /// <summary>2: no se pudo iniciar.</summary>
    NoPudoIniciar = 2,

    /// <summary>3: empezó y no terminó.</summary>
    SinTerminar = 3,

    /// <summary>4: terminado.</summary>
    Terminado = 4
}

/// <summary>Qué carga representa un caso, por el TIPO que le da el modelo (nunca por su nombre).</summary>
public enum NaturalezaDeCarga
{
    /// <summary>No se pudo saber.</summary>
    Desconocida,

    /// <summary>Muerta o sobremuerta (patrón Dead, SuperDead).</summary>
    Muerta,

    /// <summary>Viva (Live, ReduceLive, RoofLive).</summary>
    Viva,

    /// <summary>Sismo: espectro de respuesta o patrón Quake.</summary>
    Sismo,

    /// <summary>Viento.</summary>
    Viento,

    /// <summary>Cualquier otra (temperatura, empuje, modal).</summary>
    Otra
}

/// <summary>Un caso de carga del modelo.</summary>
/// <param name="Nombre">Su nombre.</param>
/// <param name="TipoEtabs">El eLoadCaseType de ETABS (1 estático lineal, 3 modal, 4 espectro…); 0 si no se sabe.</param>
/// <param name="Estado">Su estado de análisis.</param>
/// <param name="Naturaleza">Qué carga es, por su tipo.</param>
public sealed record CasoDeCarga(string Nombre, int TipoEtabs, EstadoDelCaso Estado, NaturalezaDeCarga Naturaleza)
{
    /// <summary>eLoadCaseType.ResponseSpectrum.</summary>
    public const int Espectral = 4;

    /// <summary>¿Es un caso de espectro de respuesta (da magnitudes sin signo)?</summary>
    public bool EsEspectral => TipoEtabs == Espectral;
}

/// <summary>Cómo combina ETABS los términos (cCombo.GetTypeOAPI).</summary>
public enum TipoDeCombinacion
{
    /// <summary>No se pudo leer.</summary>
    Desconocido = -1,

    /// <summary>0: suma lineal.</summary>
    SumaLineal = 0,

    /// <summary>1: envolvente.</summary>
    Envolvente = 1,

    /// <summary>2: suma de valores absolutos.</summary>
    SumaAbsoluta = 2,

    /// <summary>3: raíz de la suma de los cuadrados.</summary>
    Srss = 3,

    /// <summary>4: suma de rangos.</summary>
    SumaDeRango = 4
}

/// <summary>Una parte de una combinación: un caso o una combinación, con su factor.</summary>
/// <param name="Nombre">El caso o la combinación que entra.</param>
/// <param name="EsCombinacion">Entra una combinación (eCNameType.LoadCombo) y no un caso.</param>
/// <param name="Factor">Su factor de escala.</param>
public sealed record ParteDeCombinacion(string Nombre, bool EsCombinacion, double Factor);

/// <summary>Una combinación del modelo con sus partes (casos o combinaciones, cada uno con su factor).</summary>
public sealed record CombinacionDeCargas(string Nombre, TipoDeCombinacion Tipo, IReadOnlyList<ParteDeCombinacion> Partes);

/// <summary>Un caso de carga que entra en una combinación, con el factor acumulado de la cadena de combinaciones.</summary>
public sealed record TerminoDeCarga(CasoDeCarga Caso, double Factor);

/// <summary>El modelo neutro: geometría, casos, combinaciones y fuerzas de un edificio analizado.</summary>
public sealed class ModeloDeFuerzas
{
    /// <summary>De dónde salió (el archivo del modelo).</summary>
    public string Archivo { get; init; } = string.Empty;

    /// <summary>Los niveles, de abajo hacia arriba.</summary>
    public List<NivelDelModelo> Niveles { get; } = new();

    /// <summary>Los ejes de la cuadrícula, en globales.</summary>
    public List<EjeDeCuadricula> Ejes { get; } = new();

    /// <summary>Las barras.</summary>
    public List<BarraDelModelo> Barras { get; } = new();

    /// <summary>Los piers, uno por pier y nivel.</summary>
    public List<PierDelModelo> Piers { get; } = new();

    /// <summary>Los nudos con apoyo (la base).</summary>
    public List<ApoyoDelModelo> Apoyos { get; } = new();

    /// <summary>Los casos de carga con su estado.</summary>
    public List<CasoDeCarga> Casos { get; } = new();

    /// <summary>Las combinaciones con sus términos.</summary>
    public List<CombinacionDeCargas> Combinaciones { get; } = new();

    /// <summary>Los casos y combinaciones cuyos resultados se leyeron.</summary>
    public HashSet<string> Leidas { get; } = new(StringComparer.Ordinal);

    /// <summary>Lo que hay que avisar de la lectura.</summary>
    public List<string> Avisos { get; } = new();

    /// <summary>El caso con ese nombre, o null.</summary>
    public CasoDeCarga? Caso(string nombre) => Casos.FirstOrDefault(c => string.Equals(c.Nombre, nombre, StringComparison.Ordinal));

    /// <summary>La combinación con ese nombre, o null.</summary>
    public CombinacionDeCargas? Combinacion(string nombre) =>
        Combinaciones.FirstOrDefault(c => string.Equals(c.Nombre, nombre, StringComparison.Ordinal));

    /// <summary>¿Hay un caso o una combinación con ese nombre?</summary>
    public bool Existe(string nombre) => Caso(nombre) is not null || Combinacion(nombre) is not null;

    /// <summary>
    /// El estado de un caso, o el de una combinación: el peor de los casos que la forman (una
    /// combinación solo tiene resultados si todos sus casos terminaron).
    /// </summary>
    public EstadoDelCaso EstadoDe(string nombre)
    {
        var terminos = Terminos(nombre);

        if (terminos.Count == 0)
        {
            return Caso(nombre)?.Estado ?? EstadoDelCaso.Desconocido;
        }

        // Un caso de estado desconocido deja la combinación desconocida (no se presume terminada).
        var peor = terminos.Min(t => t.Caso.Estado == EstadoDelCaso.Desconocido ? 0 : (int)t.Caso.Estado);
        return peor == 0 ? EstadoDelCaso.Desconocido : (EstadoDelCaso)peor;
    }

    /// <summary>
    /// Los casos que forman un caso o una combinación, con el factor acumulado (las combinaciones de
    /// combinaciones se recorren; un ciclo se corta). Vacía si el nombre no existe.
    /// </summary>
    public IReadOnlyList<TerminoDeCarga> Terminos(string nombre)
    {
        var salida = new List<TerminoDeCarga>();
        Recorrer(nombre, 1.0, new HashSet<string>(StringComparer.Ordinal), salida);
        return salida;
    }

    private void Recorrer(string nombre, double factor, HashSet<string> pila, List<TerminoDeCarga> salida)
    {
        var combo = Combinacion(nombre);

        if (combo is null)
        {
            if (Caso(nombre) is { } caso)
            {
                salida.Add(new TerminoDeCarga(caso, factor));
            }

            return;
        }

        if (!pila.Add(nombre))
        {
            return;
        }

        foreach (var c in combo.Partes)
        {
            Recorrer(c.Nombre, factor * c.Factor, pila, salida);
        }

        pila.Remove(nombre);
    }
}
