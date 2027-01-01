using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS MODOS DE VIBRAR ANIMADOS EN LA VISTA DE LA HOJA (EL LIBRO «MODOS DE VIBRACION»)
//
//  El libro extrae los modos de ETABS (o de SAP2000) con sus macros, que CadLink corre sin Excel, y
//  deja en su hoja auxiliar el modelo con sus desplazamientos modales para animarlo con el programa
//  cerrado (ModModelo.GuardarModelo):
//
//    DAT_NUDOS          un nudo por renglon: nombre, X, Y y Z;
//    DAT_CONEX          un elemento por renglon: tipo (1 barra, 2 area), si el area es muro (1) o
//                       losa (0), cuantos vertices y los indices de sus vertices en DAT_NUDOS (desde
//                       1, hasta 8);
//    DAT_DESPL          UX, UY y UZ de cada nudo (el renglon de su nudo), tres columnas por modo;
//    N_NUDOS, N_CONEX y N_MODOS_GUARDADOS, cuantos renglones y cuantos modos valen;
//
//  y en la hoja visible la tabla de los modos (TBL_MODOS: numero, periodo, UX, UY, RZ, ΣUX, ΣUY y
//  tipo) y los parametros de la animacion (CFG_MODO_ANIMAR, CFG_FACTOR y CFG_VELOCIDAD). En Excel,
//  las macros de ModDibujo dibujan la deformada en la grafica GRAF_MODO con formas encima; en
//  CadLink la anima la pagina de la hoja (Salida/ModosHtml), en el apartado de GRAF_ANCLA y en lugar
//  de esa grafica. En Excel y en la memoria sigue la grafica del libro.
//
//  LA HOJA SE RECONOCE POR SUS NOMBRES (los seis de arriba), no por el nombre del archivo: una copia
//  del libro, o el mismo modelo extraido de SAP2000 (que deja _DATOS igual), se anima igual. La parte
//  va en la hoja de GRAF_ANCLA (sin ese nombre, en la de TBL_MODOS); en las demas hojas no hay nada.
//
//  LO QUE VA A LA PAGINA. Los nudos que usan los elementos (sus coordenadas, con seis cifras), las
//  barras y las areas con sus indices, y por cada modo sus desplazamientos normalizados como en
//  ModDibujo.CalcularFactor: divididos entre el mayor del modo (el |u| del nudo que mas se mueve),
//  en milesimas enteras (de −1000 a 1000: una milesima del mayor no se ve en pantalla). La pagina
//  los escala con el factor λ de la hoja por la altura del modelo, como la macro: el nudo que mas se
//  mueve se dibuja a λ·H de su lugar. Con muchos nudos, los desplazamientos de todos los modos no
//  caben bien en la pagina: van el modo de la hoja y los siguientes mientras quepan (ValoresMaximos),
//  y la pagina dice cuales no van y por que. Lo mismo con un renglon que no se entiende (un indice que
//  no es de un nudo, una coordenada que no es numero): se deja fuera y se dice.
//
//  LA FIRMA. Los datos solo van con la pagina (GeneradorApp.Html): su huella va en la firma de la
//  app, asi que al extraer otra vez (otro modelo, otros modos) la ventana rehace la pagina sola. El
//  modo, el factor y la velocidad de la hoja van con los valores (GeneradorApp.Valores): si cambian,
//  la animacion cambia sin recargar la pagina.
//
//  LO YA ARMADO. Con la misma version del calculo (LibroCalculo.Version, que cambia con cada celda
//  escrita, a mano o por una macro) se devuelve lo de la vez anterior: la ventana vuelve a armar la
//  hoja al cambiar el tema o al guardar el libro, y leer un modelo de miles de nudos tarda cientos
//  de milisegundos. Con el libro abierto en Excel (vivos) siempre se lee.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>
/// Un modo de vibrar para la animacion: lo que dice de el TBL_MODOS y sus desplazamientos
/// normalizados (los de DAT_DESPL entre el mayor del modo, en milesimas).
/// </summary>
public sealed record ModoAnimado
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Su lugar en DAT_DESPL y en TBL_MODOS: 1, 2...</summary>
    public int Indice { get; init; }

    /// <summary>El numero del modo (el de TBL_MODOS si lo dice; si no, su lugar).</summary>
    public int Numero { get; init; }

    /// <summary>El periodo, s, o null si TBL_MODOS no lo dice.</summary>
    public double? Periodo { get; init; }

    /// <summary>Las razones de masa participativa (de 0 a 1) en X, en Y y de giro, o null.</summary>
    public double? Ux { get; init; }

    public double? Uy { get; init; }

    public double? Rz { get; init; }

    /// <summary>«Traslacional X», «Traslacional Y», «Torsional» (TBL_MODOS), o null.</summary>
    public string? Tipo { get; init; }

    /// <summary>El desplazamiento mayor del modo (|u| del nudo dibujado que mas se mueve), en las unidades del modelo; 0 sin desplazamientos.</summary>
    public double Mayor { get; init; }

    /// <summary>
    /// (ux, uy, uz) de cada nudo de la pagina, en milesimas de <see cref="Mayor"/>; null si el modo no
    /// trae desplazamientos o si no cabe en la pagina (ver <see cref="Falta"/>).
    /// </summary>
    public IReadOnlyList<int>? Desplazamientos { get; init; }

    /// <summary>
    /// (ux, uy, uz) de cada nudo de la pagina en milesimas de <see cref="Mayor"/>, quepa o no en la pagina: lo que dibuja la
    /// memoria (Salida/ModosEnLaMemoria); null solo si el modo no trae desplazamientos. No va en la pagina ni en la huella.
    /// </summary>
    internal IReadOnlyList<int>? Forma { get; init; }

    /// <summary>Por que no se anima («sin desplazamientos», «no cabe en la página»), o null si se anima.</summary>
    public string? Falta { get; init; }

    /// <summary>La direccion que domina (la mayor masa): «X», «Y» o «RZ», con su porcentaje; null si TBL_MODOS no lo dice.</summary>
    public (string Direccion, double Razon)? Domina =>
        Ux is null && Uy is null && Rz is null ? null
        : (Ux ?? 0) >= (Uy ?? 0) && (Ux ?? 0) >= (Rz ?? 0) ? ("X", Ux ?? 0)
        : (Uy ?? 0) >= (Rz ?? 0) ? ("Y", Uy ?? 0)
        : ("RZ", Rz ?? 0);

    /// <summary>Lo que dice la lista de la pagina: «Modo 2 · T = 0.309 s · X 77 %».</summary>
    public string Etiqueta
    {
        get
        {
            var sb = new StringBuilder("Modo ").Append(Numero.ToString(Inv));

            if (Periodo is { } t)
            {
                sb.Append(" · T = ").Append(t.ToString("0.000", Inv)).Append(" s");
            }

            if (Domina is { } d)
            {
                sb.Append(" · ").Append(d.Direccion).Append(' ').Append(Math.Round(100 * d.Razon).ToString("0", Inv)).Append(" %");
            }

            return Falta is null ? sb.ToString() : sb.Append(" (").Append(Falta).Append(')').ToString();
        }
    }

    /// <summary>Lo que dice la pagina del modo que se ve: «Modo 2 · Traslacional X · T = 0.309 s · UX 77.2 % · UY 3.5 % · RZ 0.3 %».</summary>
    public string Descripcion
    {
        get
        {
            var sb = new StringBuilder("Modo ").Append(Numero.ToString(Inv));

            if (Tipo is { Length: > 0 } tipo)
            {
                sb.Append(" · ").Append(tipo);
            }

            if (Periodo is { } t)
            {
                sb.Append(" · T = ").Append(t.ToString("0.000", Inv)).Append(" s");
            }

            foreach (var (nombre, v) in new[] { ("UX", Ux), ("UY", Uy), ("RZ", Rz) })
            {
                if (v is { } x)
                {
                    sb.Append(" · ").Append(nombre).Append(' ').Append((100 * x).ToString("0.0", Inv)).Append(" %");
                }
            }

            return sb.ToString();
        }
    }
}

/// <summary>
/// Los modos de vibrar de la hoja, animados en la pagina (ver ModosDeHoja): va en el apartado de
/// GRAF_ANCLA, en lugar de la grafica del libro. Sin modelo guardado, <see cref="Datos"/> es null y
/// <see cref="Aviso"/> dice que hacer.
/// </summary>
public sealed class ModosApp
{
    /// <summary>El renglon del ancla (GRAF_ANCLA, o la primera celda de TBL_MODOS) en la hoja.</summary>
    public int Fila { get; init; }

    /// <summary>La columna del ancla.</summary>
    public int Columna { get; init; }

    /// <summary>Los nudos que van a la pagina (los que usan los elementos).</summary>
    public int Nudos { get; init; }

    public int Barras { get; init; }

    public int Muros { get; init; }

    public int Losas { get; init; }

    /// <summary>Los modos guardados (N_MODOS_GUARDADOS), con lo que dice TBL_MODOS; los que no se animan dicen por que.</summary>
    public IReadOnlyList<ModoAnimado> Modos { get; init; } = Array.Empty<ModoAnimado>();

    /// <summary>El modo con que empieza la animacion (su <see cref="ModoAnimado.Indice"/>): el de CFG_MODO_ANIMAR, o el primero que se anima; null si ninguno.</summary>
    public int? Modo { get; init; }

    /// <summary>El factor λ de la deformada (CFG_FACTOR): el nudo que mas se mueve se dibuja a λ·H.</summary>
    public double Factor { get; init; } = ModosDeHoja.FactorPorOmision;

    /// <summary>La velocidad (CFG_VELOCIDAD), cuadros por segundo de la macro: la fase avanza 0.25 rad por cuadro.</summary>
    public double Velocidad { get; init; } = ModosDeHoja.VelocidadPorOmision;

    /// <summary>La altura H del modelo (la Z mayor menos la menor; sin altura, el lado mayor), en sus unidades.</summary>
    public double Altura { get; init; }

    /// <summary>Por que no hay animacion (no hay modelo guardado), o null.</summary>
    public string? Aviso { get; init; }

    /// <summary>Lo que no impide animar pero se dice (modos sin desplazamientos, renglones que no se entienden, lo que no cabe).</summary>
    public IReadOnlyList<string> Notas { get; init; } = Array.Empty<string>();

    /// <summary>Las celdas de los parametros en la hoja, para decirlas («J153»), o null si el libro no tiene el nombre.</summary>
    public string? CeldaModo { get; init; }

    public string? CeldaFactor { get; init; }

    public string? CeldaVelocidad { get; init; }

    /// <summary>
    /// Los datos para la pagina, JSON: «n» las coordenadas (x, y, z de cada nudo), «b» las barras (dos
    /// indices desde 0 cada una), «a» las areas (1 muro o 0 losa, cuantos vertices y sus indices),
    /// «h» la altura, «d» los desplazamientos de cada modo que se anima (por su indice, en
    /// milesimas) e «i» lo que la pagina dice de cada modo. Null si no hay modelo.
    /// </summary>
    public string? Datos { get; init; }

    /// <summary>Lo que cambia la pagina (los datos, los modos, los avisos): va en la firma de la app. No lleva el modo, el factor ni la velocidad.</summary>
    public string Huella { get; init; } = string.Empty;

    /// <summary>El modo, el factor y la velocidad de la hoja, JSON {m, f, v}: van con los valores (GeneradorApp.Valores).</summary>
    public string Configuracion => "{\"m\":" + (Modo?.ToString(CultureInfo.InvariantCulture) ?? "null") + ",\"f\":"
                                   + Factor.ToString("R", CultureInfo.InvariantCulture) + ",\"v\":" + Velocidad.ToString("R", CultureInfo.InvariantCulture) + "}";

    /// <summary>Cuantos modos se animan.</summary>
    public int ModosAnimados => Modos.Count(m => m.Desplazamientos is not null);

    /// <summary>Ronda 23: las secciones leidas de ETABS o SAP2000 (la parte de CadLink de la copia), o null: la vista «Extruido» y la memoria.</summary>
    public SeccionesDelModelo? Secciones { get; internal set; }

    /// <summary>Ronda 23: lo escogido en la vista («lineas» o «extruido», el dato de CadLink de la hoja), o null si nunca se escogio.</summary>
    public string? Estilo { get; internal set; }

    /// <summary>Si la memoria dibuja los modos extruidos (lo escogido en la vista; por omision, lineas).</summary>
    public bool Extruido => Estilo == EstiloDeVista3D.Extruido;
}

/// <summary>Lee de la hoja auxiliar el modelo y sus modos de vibrar, para animarlos en la pagina.</summary>
internal static class ModosDeHoja
{
    public const string NombreNudos = "DAT_NUDOS";
    public const string NombreConexiones = "DAT_CONEX";
    public const string NombreDesplazamientos = "DAT_DESPL";
    public const string NombreNumeroDeNudos = "N_NUDOS";
    public const string NombreNumeroDeConexiones = "N_CONEX";
    public const string NombreNumeroDeModos = "N_MODOS_GUARDADOS";
    public const string NombreAncla = "GRAF_ANCLA";
    public const string NombreTabla = "TBL_MODOS";
    public const string NombreModo = "CFG_MODO_ANIMAR";
    public const string NombreFactor = "CFG_FACTOR";
    public const string NombreVelocidad = "CFG_VELOCIDAD";

    /// <summary>La grafica que dibujan las macros de ModDibujo (NOMBRE_GRAFICO): la animacion va en su lugar.</summary>
    public const string NombreGrafica = "GRAF_MODO";

    /// <summary>Los de ModDibujo: un factor que no es positivo es 0.1 y una velocidad menor que 1, 25.</summary>
    public const double FactorPorOmision = 0.1;

    public const double VelocidadPorOmision = 25;

    /// <summary>Los limites de la pagina para el factor y la velocidad (los mismos de sus cajas).</summary>
    public const double FactorMinimo = 0.01;

    public const double FactorMaximo = 2;

    public const double VelocidadMaxima = 60;

    /// <summary>El tope de vertices de un area (MAX_VERTICES de ModModelo).</summary>
    private const int MaximoDeVertices = 8;

    /// <summary>
    /// Cuantos desplazamientos (tres por nudo y modo) caben bien en la pagina: 400 000 milesimas son
    /// unos 1.2 MB de JSON (3 letras cada una con su coma, en promedio); con el modelo, la pagina pesa
    /// unos 1.5 MB y Chromium la carga en menos de 0.2 s. La plantilla (446 nudos dibujados, 12 modos
    /// con desplazamientos) lleva 16 056.
    /// </summary>
    internal const int ValoresMaximos = 400_000;

    /// <summary>Lo que pesa en la pagina cada desplazamiento, en promedio (para decir cuanto pesaria lo que no va).</summary>
    private const int BytesPorValor = 3;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Lo ultimo armado de cada calculo (uno por libro abierto; se va con el libro).</summary>
    private sealed record Guardado(int Version, string Hoja, LibroConFormato Formato, ModosApp App);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LibroCalculo, Guardado> Guardados = new();

    /// <summary>
    /// Los modos de la hoja si la hoja es la del ancla de un libro con los nombres del modelo (null si
    /// no): la animacion, o un aviso si todavia no hay modelo guardado. Nunca lanza por un dato mal
    /// escrito.
    /// </summary>
    /// <param name="vivos">Los valores de Excel de la hoja visible cuando el libro esta abierto en Excel, o null.</param>
    public static ModosApp? Leer(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos)
    {
        var n = formato.Nombres;

        if (!n.TryGetValue(NombreNudos, out var rNudos) || !n.TryGetValue(NombreConexiones, out var rConex)
            || !n.TryGetValue(NombreDesplazamientos, out var rDespl) || !n.TryGetValue(NombreNumeroDeNudos, out var rNN)
            || !n.TryGetValue(NombreNumeroDeConexiones, out var rNC) || !n.TryGetValue(NombreNumeroDeModos, out var rNM))
        {
            return null;
        }

        var ancla = n.TryGetValue(NombreAncla, out var a) ? a : n.TryGetValue(NombreTabla, out var t) ? t : default;

        if (ancla.Hoja is null || !MismaHoja(ancla.Hoja, hf.Nombre))
        {
            return null;
        }

        var (fila, columna) = (ancla.Rango.Fila1, ancla.Rango.Columna1);

        // Lo ya armado con esta misma version del calculo (LibroCalculo.Version cambia con cada celda
        // escrita, tambien por una macro): la ventana vuelve a armar la hoja al cambiar el tema o al
        // guardar, y un modelo grande tarda cientos de milisegundos en leerse.
        var version = calc.Version;

        if (vivos is null && Guardados.TryGetValue(calc, out var g) && g.Version == version && g.Hoja == hf.Nombre && ReferenceEquals(g.Formato, formato))
        {
            return g.App;
        }

        try
        {
            var app = Armar(LeerDelLibro(calc, formato, hf.Nombre, vivos, fila, columna, rNudos, rConex, rDespl, rNN, rNC, rNM));
            app.Secciones = calc.SeccionesLeidas();
            app.Estilo = EstiloDeVista3D.Escogido(calc, hf.Nombre);

            if (vivos is null)
            {
                Guardados.AddOrUpdate(calc, new Guardado(version, hf.Nombre, formato, app));
            }

            return app;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or ArithmeticException or FormatException
                                       or IndexOutOfRangeException or KeyNotFoundException)
        {
            // Lo que no se previo (una formula que el calculo no resuelve): aviso, no excepcion.
            var aviso = "No se pueden animar los modos de vibrar: " + ex.Message;
            return new ModosApp { Fila = fila, Columna = columna, Aviso = aviso, Huella = Hash("error|" + aviso) };
        }
    }

    // ---------------------------------------------------------------- leer el libro

    /// <summary>Lo leido de la hoja, tal cual (los valores de las celdas), para armar la animacion.</summary>
    internal sealed class Lectura
    {
        public int Fila { get; init; }

        public int Columna { get; init; }

        /// <summary>N_NUDOS, N_CONEX y N_MODOS_GUARDADOS como estan en la hoja.</summary>
        public object? NumeroDeNudos { get; init; }

        public object? NumeroDeConexiones { get; init; }

        public object? NumeroDeModos { get; init; }

        /// <summary>Cuantos renglones tienen DAT_NUDOS y DAT_CONEX, y cuantos modos caben en DAT_DESPL (sus columnas entre tres).</summary>
        public int RenglonesDeNudos { get; init; }

        public int RenglonesDeConexiones { get; init; }

        public int ModosQueCaben { get; init; }

        /// <summary>Cada nudo: nombre, X, Y, Z (los primeros N_NUDOS renglones).</summary>
        public IReadOnlyList<object?[]> Nudos { get; init; } = Array.Empty<object?[]>();

        /// <summary>Cada elemento: tipo, es muro, vertices, v1..v8 (los primeros N_CONEX renglones).</summary>
        public IReadOnlyList<object?[]> Conexiones { get; init; } = Array.Empty<object?[]>();

        /// <summary>El desplazamiento de un nudo (su renglon desde 0) en un modo (desde 1) y una direccion (0 ux, 1 uy, 2 uz), o null.</summary>
        public Func<int, int, int, object?> Desplazamiento { get; init; } = (_, _, _) => null;

        /// <summary>Los renglones de TBL_MODOS (numero, periodo, UX, UY, RZ, ΣUX, ΣUY, tipo), o vacio.</summary>
        public IReadOnlyList<object?[]> Tabla { get; init; } = Array.Empty<object?[]>();

        /// <summary>CFG_MODO_ANIMAR, CFG_FACTOR y CFG_VELOCIDAD como estan en la hoja (null si el libro no tiene el nombre).</summary>
        public object? Modo { get; init; }

        public object? Factor { get; init; }

        public object? Velocidad { get; init; }

        public string? CeldaModo { get; init; }

        public string? CeldaFactor { get; init; }

        public string? CeldaVelocidad { get; init; }

        /// <summary>El libro esta abierto en Excel (la ventana paso «vivos»).</summary>
        public bool EnExcel { get; init; }
    }

    private static Lectura LeerDelLibro(LibroCalculo calc, LibroConFormato formato, string hoja,
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos, int fila, int columna,
        (string Hoja, RangoCeldas Rango) rNudos, (string Hoja, RangoCeldas Rango) rConex, (string Hoja, RangoCeldas Rango) rDespl,
        (string Hoja, RangoCeldas Rango) rNN, (string Hoja, RangoCeldas Rango) rNC, (string Hoja, RangoCeldas Rango) rNM)
    {
        // LibroCalculo.Valores recorre la hoja entera en cada llamada (y en su propio hilo): los bloques
        // de cada hoja se piden de una vez, en el rectangulo que los abarca, y las celdas sueltas (los
        // contadores y los parametros) con LibroCalculo.Valor, que va directo a la celda.
        Dictionary<string, Dictionary<(int Fila, int Columna), object?>> Pedir(IEnumerable<(string Hoja, RangoCeldas Rango)> rangos)
        {
            var res = new Dictionary<string, Dictionary<(int Fila, int Columna), object?>>(StringComparer.OrdinalIgnoreCase);

            foreach (var g in rangos.Where(r => r.Rango.Filas > 0 && r.Rango.Columnas > 0).GroupBy(r => r.Hoja, StringComparer.OrdinalIgnoreCase))
            {
                var caja = new RangoCeldas(g.Min(r => r.Rango.Fila1), g.Min(r => r.Rango.Columna1), g.Max(r => r.Rango.Fila2), g.Max(r => r.Rango.Columna2));
                res[g.Key] = calc.Valores(g.Key, caja);
            }

            return res;
        }

        // Los de la hoja visible, de Excel si calcula Excel (vivos); los demas, de lo que calcula CadLink.
        object? Valor(Dictionary<string, Dictionary<(int Fila, int Columna), object?>> leidos, string h, int f, int c) =>
            vivos is not null && MismaHoja(h, hoja) && vivos.TryGetValue((f, c), out var v) ? v
            : leidos.TryGetValue(h, out var d) ? d.GetValueOrDefault((f, c)) : null;

        object? Suelta((string Hoja, RangoCeldas Rango) r) =>
            r.Hoja is null ? null
            : vivos is not null && MismaHoja(r.Hoja, hoja) && vivos.TryGetValue((r.Rango.Fila1, r.Rango.Columna1), out var v) ? v
            : calc.Valor(r.Hoja, r.Rango.Fila1, r.Rango.Columna1);

        var nn = Suelta(rNN);
        var nc = Suelta(rNC);
        var nm = Suelta(rNM);

        // Lo que se lee: los renglones que dicen las cuentas, sin pasar de los rangos.
        var nudos = Math.Clamp(Entero(nn) ?? 0, 0, rNudos.Rango.Filas);
        var conex = Math.Clamp(Entero(nc) ?? 0, 0, rConex.Rango.Filas);
        var caben = rDespl.Rango.Columnas / 3;
        var modos = Math.Clamp(Entero(nm) ?? 0, 0, caben);

        var n = formato.Nombres;
        var tabla = n.TryGetValue(NombreTabla, out var rTabla) ? rTabla : default;
        var celdaModo = n.TryGetValue(NombreModo, out var rModo) ? rModo : default;
        var celdaFactor = n.TryGetValue(NombreFactor, out var rFactor) ? rFactor : default;
        var celdaVelocidad = n.TryGetValue(NombreVelocidad, out var rVel) ? rVel : default;

        var pedidos = new List<(string Hoja, RangoCeldas Rango)>
        {
            (rNudos.Hoja, new RangoCeldas(rNudos.Rango.Fila1, rNudos.Rango.Columna1, rNudos.Rango.Fila1 + nudos - 1, Math.Min(rNudos.Rango.Columna2, rNudos.Rango.Columna1 + 3))),
            (rConex.Hoja, new RangoCeldas(rConex.Rango.Fila1, rConex.Rango.Columna1, rConex.Rango.Fila1 + conex - 1,
                Math.Min(rConex.Rango.Columna2, rConex.Rango.Columna1 + 2 + MaximoDeVertices))),
            (rDespl.Hoja, new RangoCeldas(rDespl.Rango.Fila1, rDespl.Rango.Columna1, rDespl.Rango.Fila1 + nudos - 1, rDespl.Rango.Columna1 + (3 * modos) - 1)),
        };

        if (tabla.Hoja is not null && modos > 0)
        {
            pedidos.Add((tabla.Hoja, new RangoCeldas(tabla.Rango.Fila1, tabla.Rango.Columna1, Math.Min(tabla.Rango.Fila2, tabla.Rango.Fila1 + modos - 1),
                Math.Min(tabla.Rango.Columna2, tabla.Rango.Columna1 + 7))));
        }

        var leidos = Pedir(pedidos);

        // Los desplazamientos son lo que mas se lee (tres por nudo y modo): directo de lo leido de su hoja.
        var deDespl = vivos is not null && MismaHoja(rDespl.Hoja, hoja) ? null : leidos.GetValueOrDefault(rDespl.Hoja);
        var (fd, cd) = (rDespl.Rango.Fila1, rDespl.Rango.Columna1);

        List<object?[]> Renglones((string Hoja, RangoCeldas Rango) r, int cuantos, int columnas)
        {
            var lista = new List<object?[]>(cuantos);

            for (var i = 0; i < cuantos; i++)
            {
                var renglon = new object?[columnas];

                for (var j = 0; j < columnas && r.Rango.Columna1 + j <= r.Rango.Columna2; j++)
                {
                    renglon[j] = Valor(leidos, r.Hoja, r.Rango.Fila1 + i, r.Rango.Columna1 + j);
                }

                lista.Add(renglon);
            }

            return lista;
        }

        string? Direccion((string Hoja, RangoCeldas Rango) c) =>
            c.Hoja is null ? null : LibroConFormato.NombreColumna(c.Rango.Columna1) + c.Rango.Fila1.ToString(Inv);

        return new Lectura
        {
            Fila = fila,
            Columna = columna,
            NumeroDeNudos = nn,
            NumeroDeConexiones = nc,
            NumeroDeModos = nm,
            RenglonesDeNudos = rNudos.Rango.Filas,
            RenglonesDeConexiones = rConex.Rango.Filas,
            ModosQueCaben = caben,
            Nudos = Renglones(rNudos, nudos, 4),
            Conexiones = Renglones(rConex, conex, 3 + MaximoDeVertices),
            Desplazamiento = deDespl is not null
                ? (i, k, d) => deDespl.GetValueOrDefault((fd + i, cd + (3 * (k - 1)) + d))
                : (i, k, d) => Valor(leidos, rDespl.Hoja, fd + i, cd + (3 * (k - 1)) + d),
            Tabla = tabla.Hoja is null ? Array.Empty<object?[]>() : Renglones(tabla, Math.Min(modos, tabla.Rango.Filas), 8),
            Modo = Suelta(celdaModo),
            Factor = Suelta(celdaFactor),
            Velocidad = Suelta(celdaVelocidad),
            CeldaModo = Direccion(celdaModo),
            CeldaFactor = Direccion(celdaFactor),
            CeldaVelocidad = Direccion(celdaVelocidad),
            EnExcel = vivos is not null,
        };
    }

    /// <summary>La grafica que la animacion reemplaza en la app: la que abarca su ancla, o la que se llama GRAF_MODO (la de ModDibujo).</summary>
    public static bool Reemplaza(ModosApp modos, GraficaExcel g) =>
        g.Celdas.Contiene(modos.Fila, modos.Columna) || g.Nombre.Equals(NombreGrafica, StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- armar la animacion

    /// <summary>La animacion con lo leido de la hoja: lo que se dibuja, lo que va a la pagina y lo que se dice.</summary>
    internal static ModosApp Armar(Lectura l)
    {
        var notas = new List<string>();

        if (l.EnExcel)
        {
            notas.Add("El libro está abierto en Excel: la animación es la del modelo guardado en el archivo (lo que extraiga Excel se ve aquí cuando Excel lo guarde).");
        }

        // Las cuentas: si dicen mas de lo que cabe en los rangos, se lee lo que cabe y se dice.
        var nn = Entero(l.NumeroDeNudos) ?? 0;
        var nc = Entero(l.NumeroDeConexiones) ?? 0;
        var nm = Entero(l.NumeroDeModos) ?? 0;

        if (nn > l.RenglonesDeNudos)
        {
            notas.Add($"N_NUDOS dice {Miles(nn)}, pero DAT_NUDOS tiene {Miles(l.RenglonesDeNudos)} renglones: se leen esos.");
        }

        if (nc > l.RenglonesDeConexiones)
        {
            notas.Add($"N_CONEX dice {Miles(nc)}, pero DAT_CONEX tiene {Miles(l.RenglonesDeConexiones)} renglones: se leen esos.");
        }

        if (nm > l.ModosQueCaben)
        {
            notas.Add($"N_MODOS_GUARDADOS dice {Miles(nm)}, pero DAT_DESPL tiene lugar para {Miles(l.ModosQueCaben)}: se leen esos.");
        }

        if (l.Nudos.Count < 2)
        {
            var aviso = "Todavía no hay un modelo guardado en el libro: pulsa «Extraer Modos» con ETABS o SAP2000 abierto (lo corre CadLink) "
                        + "y aquí se anima la deformada de cada modo, sin Excel y con el programa ya cerrado.";
            return SinModelo(l, aviso, notas);
        }

        // Los nudos: un renglon con una coordenada que no es numero no se puede dibujar.
        var xyz = new double[l.Nudos.Count * 3];
        var valido = new bool[l.Nudos.Count];
        var malos = new List<int>();

        for (var i = 0; i < l.Nudos.Count; i++)
        {
            if (Numero(l.Nudos[i][1]) is { } x && Numero(l.Nudos[i][2]) is { } y && Numero(l.Nudos[i][3]) is { } z)
            {
                (xyz[3 * i], xyz[(3 * i) + 1], xyz[(3 * i) + 2]) = (x, y, z);
                valido[i] = true;
            }
            else if (!l.Nudos[i].All(v => v is null || v is string { Length: 0 }))
            {
                // Un renglon vacio (de sobra, si N_NUDOS dice mas) no es un nudo; uno a medias si se dice.
                malos.Add(i + 1);
            }
        }

        if (malos.Count > 0)
        {
            notas.Add($"{Cuantos(malos.Count, "nudo", "nudos")} de DAT_NUDOS sin sus tres coordenadas no se dibuja{(malos.Count == 1 ? "" : "n")} "
                      + $"({Lista(malos, "renglón", "renglones")}), ni los elementos que lo{(malos.Count == 1 ? "" : "s")} usan.");
        }

        // Los elementos: las barras con sus dos nudos y las areas con tres a ocho; lo que no se entiende se cuenta.
        var barras = new List<int>();
        var areas = new List<(bool Muro, int[] Vertices)>();
        var raros = new List<int>();
        var usados = new bool[l.Nudos.Count];

        for (var e = 0; e < l.Conexiones.Count; e++)
        {
            var r = l.Conexiones[e];

            // Un renglon vacio (de sobra) no cuenta.
            if (r.All(v => v is null || v is string { Length: 0 }))
            {
                continue;
            }

            var tipo = Entero(r[0]);
            var nv = Entero(r[2]) ?? 0;
            var vertices = new List<int>(Math.Max(0, Math.Min(nv, MaximoDeVertices)));
            var bien = (tipo == 1 && nv == 2) || (tipo == 2 && nv >= 3 && nv <= MaximoDeVertices);
            var sinNudo = false;

            for (var k = 0; bien && k < nv; k++)
            {
                if (Entero(r[3 + k]) is { } idx && idx >= 1 && idx <= l.Nudos.Count)
                {
                    vertices.Add(idx - 1);
                    sinNudo |= !valido[idx - 1];
                }
                else
                {
                    bien = false;
                }
            }

            // Los de un nudo sin coordenadas ya los dice la nota de los nudos.
            if (bien && sinNudo)
            {
                continue;
            }

            if (!bien || vertices.Distinct().Count() < (tipo == 1 ? 2 : 3))
            {
                raros.Add(e + 1);
                continue;
            }

            foreach (var v in vertices)
            {
                usados[v] = true;
            }

            if (tipo == 1)
            {
                barras.Add(vertices[0]);
                barras.Add(vertices[1]);
            }
            else
            {
                areas.Add((Entero(r[1]) is { } m && m != 0, vertices.ToArray()));
            }
        }

        if (raros.Count > 0)
        {
            notas.Add($"{Cuantos(raros.Count, "elemento", "elementos")} de DAT_CONEX no se entiende{(raros.Count == 1 ? "" : "n")} y no se dibuja{(raros.Count == 1 ? "" : "n")} "
                      + $"(tipo que no es 1 ni 2, vértices que no son 2 en una barra o de 3 a 8 en un área, o índices que no son de un nudo: {Lista(raros, "renglón", "renglones")}).");
        }

        if (barras.Count == 0 && areas.Count == 0)
        {
            return SinModelo(l, "El modelo guardado en el libro no tiene barras ni áreas que se puedan dibujar: vuelve a pulsar «Extraer Modos».", notas);
        }

        // Solo van los nudos que usan los elementos, en el orden de DAT_NUDOS.
        var nuevo = new int[l.Nudos.Count];
        var deLaPagina = new List<int>();

        for (var i = 0; i < l.Nudos.Count; i++)
        {
            nuevo[i] = usados[i] ? deLaPagina.Count : -1;

            if (usados[i])
            {
                deLaPagina.Add(i);
            }
        }

        // La altura: con ella se escala la deformada (λ·H, como CalcularFactor). Un modelo plano usa su lado mayor.
        double Lado(int d) => deLaPagina.Max(i => xyz[(3 * i) + d]) - deLaPagina.Min(i => xyz[(3 * i) + d]);
        var altura = Lado(2);

        if (!(altura > 1e-9 * Math.Max(1, Math.Max(Lado(0), Lado(1)))))
        {
            altura = Math.Max(Lado(0), Lado(1));
        }

        if (!(altura > 0))
        {
            altura = 1;
        }

        // Los modos: los desplazamientos de los nudos de la pagina, entre el mayor del modo.
        var tabla = l.Tabla;
        var crudos = new List<(int Indice, double Mayor, int[]? Milesimas, bool SinDatos)>();

        for (var k = 1; k <= Math.Min(nm, l.ModosQueCaben); k++)
        {
            var u = new double[deLaPagina.Count * 3];
            var hay = false;
            var mayor = 0.0;

            for (var j = 0; j < deLaPagina.Count; j++)
            {
                var suma = 0.0;

                for (var d = 0; d < 3; d++)
                {
                    var v = Numero(l.Desplazamiento(deLaPagina[j], k, d));
                    hay |= v is not null;
                    var x = v ?? 0;
                    u[(3 * j) + d] = x;
                    suma += x * x;
                }

                mayor = Math.Max(mayor, Math.Sqrt(suma));
            }

            if (!hay || !(mayor > 0) || !double.IsFinite(mayor))
            {
                crudos.Add((k, 0, null, !hay));
                continue;
            }

            var q = new int[u.Length];

            for (var j = 0; j < u.Length; j++)
            {
                q[j] = (int)Math.Round(1000 * u[j] / mayor, MidpointRounding.AwayFromZero);
            }

            crudos.Add((k, mayor, q, false));
        }

        // El modo de la hoja (CFG_MODO_ANIMAR): si no es un modo que se anima, el primero que si.
        var conDatos = crudos.Where(c => c.Milesimas is not null).Select(c => c.Indice).ToList();
        int? modo = null;

        if (Entero(l.Modo) is { } pedido && conDatos.Contains(pedido))
        {
            modo = pedido;
        }
        else if (conDatos.Count > 0)
        {
            modo = conDatos[0];

            if (l.Modo is not null && !(l.Modo is string { Length: 0 }))
            {
                var dice = Texto(l.Modo);
                var porque = Entero(l.Modo) is not { } p0 ? "no es un número de modo"
                    : p0 < 1 || p0 > crudos.Count ? $"y hay {Cuantos(crudos.Count, "modo guardado", "modos guardados")}"
                    : "y ese modo no trae desplazamientos";
                notas.Add($"«Modo a visualizar» ({NombreModo}{Entre(l.CeldaModo)}) dice {dice} {porque}: la animación empieza con el modo {conDatos[0].ToString(Inv)}.");
            }
        }

        // Lo que cabe en la pagina: el modo de la hoja y los siguientes, mientras quepan.
        var porModo = deLaPagina.Count * 3;
        var enLaPagina = new HashSet<int>();
        var total = 0L;

        foreach (var k in (modo is { } m0 ? new[] { m0 } : Array.Empty<int>()).Concat(conDatos.Where(k => k != modo)))
        {
            if (enLaPagina.Count > 0 && total + porModo > ValoresMaximos)
            {
                continue;
            }

            enLaPagina.Add(k);
            total += porModo;
        }

        var fuera = conDatos.Where(k => !enLaPagina.Contains(k)).ToList();

        if (fuera.Count > 0)
        {
            var bytes = fuera.Count * (long)porModo * BytesPorValor;
            notas.Add($"Los desplazamientos de todos los modos no caben bien en la página ({Miles(deLaPagina.Count)} nudos): se animan {Cuantos(enLaPagina.Count, "modo", "modos")} "
                      + $"y {Lista(fuera, "el modo", "los modos")} no van (pesarían unos {Megas(bytes)} más). Para ver uno de ellos, "
                      + $"escribe su número en «Modo a visualizar» ({NombreModo}{Entre(l.CeldaModo)}) en la vista como hoja.");
        }

        var sinDatos = crudos.Where(c => c.Milesimas is null).Select(c => c.Indice).ToList();

        if (sinDatos.Count > 0)
        {
            notas.Add(sinDatos.Count == crudos.Count
                ? "Ningún modo guardado trae desplazamientos en DAT_DESPL: se dibuja la estructura sin deformar. Vuelve a pulsar «Extraer Modos»."
                : $"{Capital(Lista(sinDatos, "el modo", "los modos"))} no trae{(sinDatos.Count == 1 ? "" : "n")} desplazamientos en DAT_DESPL "
                  + "(sus columnas están vacías o en cero) y no se anima" + (sinDatos.Count == 1 ? "" : "n")
                  + ": para animarlo" + (sinDatos.Count == 1 ? "" : "s") + ", vuelve a pulsar «Extraer Modos».");
        }

        if (crudos.Count == 0)
        {
            notas.Add("El libro no tiene modos guardados (N_MODOS_GUARDADOS): se dibuja la estructura sin deformar.");
        }

        var lista = new List<ModoAnimado>(crudos.Count);

        foreach (var c in crudos)
        {
            var renglon = c.Indice - 1 < tabla.Count ? tabla[c.Indice - 1] : null;
            var tipo = renglon?[7] is string tx && tx.Trim().Length > 0 ? tx.Trim() : null;
            lista.Add(new ModoAnimado
            {
                Indice = c.Indice,
                Numero = Entero(renglon?[0]) is { } num && num > 0 ? num : c.Indice,
                Periodo = Numero(renglon?[1]),
                Ux = Numero(renglon?[2]),
                Uy = Numero(renglon?[3]),
                Rz = Numero(renglon?[4]),
                Tipo = tipo,
                Mayor = c.Mayor,
                Desplazamientos = c.Milesimas is not null && enLaPagina.Contains(c.Indice) ? c.Milesimas : null,
                Forma = c.Milesimas,
                Falta = c.Milesimas is null ? "sin desplazamientos" : enLaPagina.Contains(c.Indice) ? null : "no cabe en la página",
            });
        }

        // El factor y la velocidad: los de la hoja, con los mismos remedios que ModDibujo.
        var factor = Numero(l.Factor) is { } f && f > 0 ? f : FactorPorOmision;

        if (l.Factor is not null && !(l.Factor is string { Length: 0 }) && !(Numero(l.Factor) is > 0))
        {
            notas.Add($"El factor de la deformada ({NombreFactor}{Entre(l.CeldaFactor)}) dice {Texto(l.Factor)}: va {FactorPorOmision.ToString("0.0#", Inv)}, como en la macro.");
        }
        else if (factor < FactorMinimo || factor > FactorMaximo)
        {
            var nuevoFactor = Math.Clamp(factor, FactorMinimo, FactorMaximo);
            notas.Add($"El factor de la deformada ({NombreFactor}{Entre(l.CeldaFactor)}) es {factor.ToString("0.###", Inv)}: aquí va {nuevoFactor.ToString("0.###", Inv)} "
                      + $"(de {FactorMinimo.ToString("0.##", Inv)} a {FactorMaximo.ToString("0.##", Inv)} veces la altura).");
            factor = nuevoFactor;
        }

        var velocidad = Numero(l.Velocidad) is { } vel && vel >= 1 ? vel : VelocidadPorOmision;

        if (l.Velocidad is not null && !(l.Velocidad is string { Length: 0 }) && Numero(l.Velocidad) is null)
        {
            notas.Add($"La velocidad ({NombreVelocidad}{Entre(l.CeldaVelocidad)}) dice {Texto(l.Velocidad)}: va {VelocidadPorOmision.ToString("0", Inv)} cuadros/s, como en la macro.");
        }
        else if (velocidad > VelocidadMaxima)
        {
            notas.Add($"La velocidad ({NombreVelocidad}{Entre(l.CeldaVelocidad)}) es {velocidad.ToString("0.#", Inv)} cuadros/s: aquí va {VelocidadMaxima.ToString("0", Inv)}, la mayor de la página.");
            velocidad = VelocidadMaxima;
        }

        var muros = areas.Count(x => x.Muro);
        var datos = Json(xyz, deLaPagina, nuevo, barras, areas, altura, lista);
        var huella = new StringBuilder(datos.Length + 512).Append(l.Fila).Append('|').Append(l.Columna).Append('|').Append(datos).Append('|')
            .AppendJoin('\u0001', lista.Select(x => x.Etiqueta)).Append('|').AppendJoin('\u0001', notas)
            .Append('|').Append(l.CeldaModo).Append(l.CeldaFactor).Append(l.CeldaVelocidad);

        return new ModosApp
        {
            Fila = l.Fila,
            Columna = l.Columna,
            Nudos = deLaPagina.Count,
            Barras = barras.Count / 2,
            Muros = muros,
            Losas = areas.Count - muros,
            Modos = lista,
            Modo = modo,
            Factor = factor,
            Velocidad = velocidad,
            Altura = altura,
            Notas = notas,
            CeldaModo = l.CeldaModo,
            CeldaFactor = l.CeldaFactor,
            CeldaVelocidad = l.CeldaVelocidad,
            Datos = datos,
            Huella = Hash(huella.ToString()),
        };
    }

    private static ModosApp SinModelo(Lectura l, string aviso, List<string> notas) => new()
    {
        Fila = l.Fila,
        Columna = l.Columna,
        Aviso = aviso,
        Notas = notas,
        CeldaModo = l.CeldaModo,
        CeldaFactor = l.CeldaFactor,
        CeldaVelocidad = l.CeldaVelocidad,
        Huella = Hash("aviso|" + l.Fila + "|" + l.Columna + "|" + aviso + "|" + string.Join("\u0001", notas)),
    };

    /// <summary>Los datos de la pagina (ver <see cref="ModosApp.Datos"/>), escritos a mano: son numeros y unos textos.</summary>
    private static string Json(double[] xyz, List<int> deLaPagina, int[] nuevo, List<int> barras, List<(bool Muro, int[] Vertices)> areas,
        double altura, List<ModoAnimado> modos)
    {
        var sb = new StringBuilder(64 + (deLaPagina.Count * 30) + (barras.Count * 5) + (areas.Count * 24)
                                   + modos.Sum(m => m.Desplazamientos is { } d ? d.Count * 5 : 0));
        sb.Append("{\"n\":[");

        for (var j = 0; j < deLaPagina.Count; j++)
        {
            var i = deLaPagina[j];
            sb.Append(j > 0 ? "," : string.Empty).Append(G6(xyz[3 * i])).Append(',').Append(G6(xyz[(3 * i) + 1])).Append(',').Append(G6(xyz[(3 * i) + 2]));
        }

        sb.Append("],\"b\":[");

        for (var k = 0; k < barras.Count; k++)
        {
            sb.Append(k > 0 ? "," : string.Empty).Append(nuevo[barras[k]].ToString(Inv));
        }

        sb.Append("],\"a\":[");
        var primero = true;

        foreach (var (muro, vertices) in areas)
        {
            sb.Append(primero ? string.Empty : ",").Append(muro ? '1' : '0').Append(',').Append(vertices.Length.ToString(Inv));
            primero = false;

            foreach (var v in vertices)
            {
                sb.Append(',').Append(nuevo[v].ToString(Inv));
            }
        }

        sb.Append("],\"h\":").Append(G6(altura)).Append(",\"d\":{");
        primero = true;

        foreach (var m in modos.Where(m => m.Desplazamientos is not null))
        {
            sb.Append(primero ? string.Empty : ",").Append('"').Append(m.Indice.ToString(Inv)).Append("\":[");
            primero = false;
            var d = m.Desplazamientos!;

            for (var j = 0; j < d.Count; j++)
            {
                sb.Append(j > 0 ? "," : string.Empty).Append(d[j].ToString(Inv));
            }

            sb.Append(']');
        }

        sb.Append("},\"i\":{");
        primero = true;

        foreach (var m in modos)
        {
            sb.Append(primero ? string.Empty : ",").Append('"').Append(m.Indice.ToString(Inv)).Append("\":")
              .Append(System.Text.Json.JsonSerializer.Serialize(m.Descripcion));
            primero = false;
        }

        return sb.Append("}}").ToString();
    }

    // ---------------------------------------------------------------- valores y textos

    /// <summary>Un numero de la hoja (o un texto que es numero), o null.</summary>
    internal static double? Numero(object? v) => v switch
    {
        double d when double.IsFinite(d) => d,
        string s when ConvExcel.TextoANumero(s) is { } n && double.IsFinite(n) => n,
        _ => null,
    };

    /// <summary>Un entero de la hoja (3, «3» o 3.0), o null.</summary>
    internal static int? Entero(object? v) => Numero(v) is { } d && Math.Abs(d) < 1e9 ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : null;

    private static string Texto(object? v) => v switch
    {
        null => "nada",
        double d => d.ToString("0.####", Inv),
        _ => "«" + ConvExcel.Texto(v) + "»",
    };

    private static string G6(double v) => v == 0 ? "0" : v.ToString("G6", Inv);

    private static string Entre(string? celda) => celda is null ? string.Empty : ", " + celda;

    /// <summary>«20 000», con un espacio duro entre los miles.</summary>
    private static string Miles(long n) => n.ToString("#,0", Inv).Replace(",", "\u00A0", StringComparison.Ordinal);

    private static string Megas(long bytes) => (bytes / 1048576.0).ToString(bytes < 10 * 1048576 ? "0.0" : "0", Inv) + " MB";

    private static string Cuantos(int n, string uno, string varios) => Miles(n) + " " + (n == 1 ? uno : varios);

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>«el modo 3», «los modos 13 a 30», «los renglones 4, 7 y 12 a 15»: los tramos seguidos se juntan.</summary>
    internal static string Lista(IReadOnlyList<int> numeros, string uno, string varios)
    {
        if (numeros.Count == 0)
        {
            return varios;
        }

        var tramos = new List<string>();
        var i = 0;

        while (i < numeros.Count)
        {
            var j = i;

            while (j + 1 < numeros.Count && numeros[j + 1] == numeros[j] + 1)
            {
                j++;
            }

            tramos.Add(j - i >= 2 ? $"{numeros[i].ToString(Inv)} a {numeros[j].ToString(Inv)}"
                : j > i ? $"{numeros[i].ToString(Inv)}, {numeros[j].ToString(Inv)}" : numeros[i].ToString(Inv));
            i = j + 1;
        }

        // A lo mas diez tramos: «… y 40 más».
        var mas = tramos.Count > 10 ? tramos.Count - 10 : 0;
        var vistos = tramos.Take(10).ToList();
        var texto = vistos.Count == 1 ? vistos[0] : string.Join(", ", vistos.Take(vistos.Count - 1)) + (mas > 0 ? ", " : " y ") + vistos[^1];
        return (numeros.Count == 1 ? uno : varios) + " " + texto + (mas > 0 ? $" y {mas.ToString(Inv)} tramos más" : string.Empty);
    }

    private static bool MismaHoja(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..16];
}
