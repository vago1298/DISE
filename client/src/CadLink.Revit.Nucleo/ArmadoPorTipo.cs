using System.Collections.ObjectModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CadLink.Revit.Nucleo;

// ============================================================================
//  EL ARMADO POR TIPO DE REVIT
//
//  En Revit el armado se pone eligiendo una pieza ya dibujada. Con cien trabes iguales eso es
//  elegir cien veces. Aqui se hace por TIPO: el complemento lista los tipos de columna y de
//  trabe que hay en el proyecto -con cuantas piezas tiene cada uno-, a cada tipo se le asigna
//  una seccion de la tabla de CadLink, y se arman TODAS sus piezas de un jalon.
//
//  Las secciones llegan en un archivo propio, el .cadlink-armado.json, que CadLink escribe
//  desde la hoja de secciones de concreto con el boton «Armado para Revit». No hace falta
//  haber modelado en Revit desde ETABS: sirve para cualquier proyecto.
// ============================================================================

/// <summary>El archivo con las secciones de la tabla, para armar en Revit por tipo.</summary>
public sealed class ArchivoArmadoJson
{
    public const int VersionActual = 1;

    public int Version { get; set; } = VersionActual;

    public string Aplicacion { get; set; } = string.Empty;

    public DateTime Fecha { get; set; }

    /// <summary>De donde salio: el trabajo de CadLink.</summary>
    public string Origen { get; set; } = string.Empty;

    public List<ArmadoJson> Armados { get; set; } = new();
}

/// <summary>Leer y escribir el <c>.cadlink-armado.json</c>.</summary>
public static class ArchivoArmado
{
    public const string Extension = ".cadlink-armado.json";

    public const string Filtro = "Secciones de CadLink (*.cadlink-armado.json)|*.cadlink-armado.json";

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ATexto(ArchivoArmadoJson a) =>
        JsonSerializer.Serialize(a ?? throw new ArgumentNullException(nameof(a)), Opciones);

    /// <exception cref="InvalidDataException">Si el archivo no sirve o es de otra version.</exception>
    public static ArchivoArmadoJson DeTexto(string texto)
    {
        ArchivoArmadoJson? a;

        try
        {
            a = JsonSerializer.Deserialize<ArchivoArmadoJson>(texto, Opciones);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("El archivo de secciones no es un JSON valido: " + e.Message, e);
        }

        if (a is null)
        {
            throw new InvalidDataException("El archivo de secciones esta vacio.");
        }

        if (a.Version > ArchivoArmadoJson.VersionActual)
        {
            throw new InvalidDataException(
                $"El archivo es de la version {a.Version} y este complemento entiende hasta la "
                + $"{ArchivoArmadoJson.VersionActual}. Actualiza el complemento de Revit.");
        }

        a.Armados ??= new List<ArmadoJson>();

        foreach (var x in a.Armados)
        {
            x.Varillas ??= new List<VarillaJson>();
            x.Bastones ??= new List<BastonRecetaJson>();
            x.Rotulo ??= new List<string>();
            x.Elemento ??= string.Empty;
        }

        return a;
    }

    public static void Guardar(ArchivoArmadoJson a, string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta))
        {
            throw new ArgumentException("Falta la ruta.", nameof(ruta));
        }

        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, ATexto(a), new System.Text.UTF8Encoding(false));

        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }

        File.Move(temporal, ruta);
    }

    public static ArchivoArmadoJson Leer(string ruta)
    {
        if (!File.Exists(ruta))
        {
            throw new FileNotFoundException("No existe el archivo de secciones: " + ruta, ruta);
        }

        return DeTexto(File.ReadAllText(ruta));
    }
}

/// <summary>Lo elegido en la tabla de armaduras, recordado para la proxima vez.</summary>
public static class ArchivoVarillas
{
    /// <summary>En la carpeta del usuario: vale para todos sus proyectos.</summary>
    public static string Ruta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CadLink", "armaduras-revit.json");

    public static Dictionary<string, string> Leer(string? ruta = null)
    {
        try
        {
            var r = ruta ?? Ruta;
            return File.Exists(r)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(r)) ?? new()
                : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    /// <summary>Junta lo nuevo con lo que ya habia. Si no se puede guardar, no pasa nada.</summary>
    public static void Guardar(IReadOnlyDictionary<string, string> elecciones, string? ruta = null)
    {
        try
        {
            var r = ruta ?? Ruta;
            var todo = Leer(r);

            foreach (var (k, v) in elecciones)
            {
                todo[k] = v;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(r)!);
            File.WriteAllText(r, JsonSerializer.Serialize(todo, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Es una comodidad: armar ya se hizo.
        }
    }
}

/// <summary>Un tipo de Revit con sus piezas, como lo cuenta el complemento.</summary>
public sealed class TipoArmable
{
    /// <summary>El Id del tipo en Revit.</summary>
    public long Id { get; set; }

    /// <summary><see cref="ClasePieza.Columna"/> o <see cref="ClasePieza.Trabe"/>.</summary>
    public ClasePieza Clase { get; set; }

    public string Familia { get; set; } = string.Empty;

    public string Tipo { get; set; } = string.Empty;

    /// <summary>Cuantas piezas de este tipo hay en el proyecto.</summary>
    public int Piezas { get; set; }

    /// <summary>De esas, cuantas admite Revit como anfitrion de armado: las de concreto.</summary>
    public int DeConcreto { get; set; }

    /// <summary>Cuantas ya tienen armado puesto por CadLink.</summary>
    public int YaArmadas { get; set; }

    public double? AnchoM { get; set; }

    public double? PeralteM { get; set; }

    public string Nombre => Familia.Length == 0 ? Tipo : $"{Familia} : {Tipo}";
}

/// <summary>Una fila del cuadro: un tipo de Revit y la seccion de CadLink que lo arma.</summary>
public sealed class FilaArmadoTipo : Avisador
{
    /// <summary>La opcion de no armar este tipo.</summary>
    public const string SinArmar = "(no armar)";

    private readonly IReadOnlyDictionary<string, ArmadoJson> _armados;
    private string _seccion = SinArmar;
    private bool _armar;
    private bool _sinAvisar;

    /// <summary>Cuando la persona elige la seccion a mano: la vista la pasa a las de su misma medida.</summary>
    internal event Action<FilaArmadoTipo>? ElegidaAMano;

    /// <summary>Si la seccion la eligio la persona, y no el complemento.</summary>
    public bool AMano { get; private set; }

    internal FilaArmadoTipo(TipoArmable tipo, IReadOnlyList<ArmadoJson> compatibles)
    {
        Tipo = tipo;
        _armados = compatibles.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

        Secciones = new ObservableCollection<string>(
            new[] { SinArmar }.Concat(compatibles.Select(a => a.Id)));
    }

    public TipoArmable Tipo { get; }

    public string Categoria => Tipo.Clase == ClasePieza.Columna ? "Columna" : "Trabe";

    public string Familia => Tipo.Familia;

    public string NombreTipo => Tipo.Tipo;

    public int Piezas => Tipo.Piezas;

    public int DeConcreto => Tipo.DeConcreto;

    public int YaArmadas => Tipo.YaArmadas;

    public string Medidas => Tipo.AnchoM is double b && Tipo.PeralteM is double h
        ? $"{b * 100:0.#} x {h * 100:0.#}"
        : "?";

    /// <summary>Las secciones de la tabla que pueden armar este tipo, y la de no armarlo.</summary>
    public ObservableCollection<string> Secciones { get; }

    /// <summary>Como se eligio la seccion: por nombre, por medidas, o a mano.</summary>
    public string Sugerencia { get; private set; } = string.Empty;

    /// <summary>La seccion de CadLink elegida, o <see cref="SinArmar"/>.</summary>
    public string Seccion
    {
        get => _seccion;
        set
        {
            var v = Secciones.Contains(value) ? value : SinArmar;

            if (v == _seccion)
            {
                return;
            }

            _seccion = v;
            Sugerencia = string.Empty;
            // Un tipo YA ARMADO no se marca solo: al armar la cadena de desplante se volvia a
            // armar la contratrabe que ya estaba, con lo que el complemento le sugeria. Se rehace
            // solo si la persona lo pide (eligiendo la seccion o marcando Armar).
            _armar = v != SinArmar && DeConcreto > 0 && (!_sinAvisar || YaArmadas == 0);

            if (!_sinAvisar)
            {
                AMano = true;
            }

            Aviso();
            Aviso(nameof(Armar));
            Aviso(nameof(Sugerencia));
            Aviso(nameof(Diagnostico));
            Aviso(nameof(Coherente));

            if (!_sinAvisar)
            {
                ElegidaAMano?.Invoke(this);
            }
        }
    }

    /// <summary>Si mide lo mismo que <paramref name="otra"/>: la misma seccion, como todas las 15x30.</summary>
    public bool MismaMedida(FilaArmadoTipo otra) =>
        otra.Tipo.Clase == Tipo.Clase
        && Tipo.AnchoM is double b1 && Tipo.PeralteM is double h1
        && otra.Tipo.AnchoM is double b2 && otra.Tipo.PeralteM is double h2
        && ((Math.Abs(b1 - b2) <= 0.005 && Math.Abs(h1 - h2) <= 0.005)
            || (Tipo.Clase == ClasePieza.Columna && Math.Abs(b1 - h2) <= 0.005 && Math.Abs(h1 - b2) <= 0.005));

    /// <summary>La pone el complemento, sin contar como eleccion de la persona.</summary>
    internal void PonerSinAvisar(string seccion, string sugerencia)
    {
        _sinAvisar = true;

        try
        {
            Seccion = seccion;
        }
        finally
        {
            _sinAvisar = false;
        }

        Sugerencia = sugerencia;
        Aviso(nameof(Sugerencia));
        Aviso(nameof(Diagnostico));
    }

    /// <summary>Si se arma al aceptar. Solo se puede con una seccion elegida.</summary>
    public bool Armar
    {
        get => _armar;
        set
        {
            var v = value && Armado is not null && DeConcreto > 0;

            if (v == _armar)
            {
                return;
            }

            _armar = v;
            Aviso();
            Aviso(nameof(Diagnostico));
        }
    }

    /// <summary>La seccion elegida, o null.</summary>
    public ArmadoJson? Armado => _armados.TryGetValue(_seccion, out var a) ? a : null;

    /// <summary>Si las medidas del tipo cuadran con las de la seccion elegida.</summary>
    public bool Coherente => Armado is null || MedidasCuadran(Armado) != false;

    /// <summary>Por que no se sugirio ninguna seccion. Vacio si se sugirio.</summary>
    public string SinSugerencia { get; private set; } = string.Empty;

    /// <summary>Lo que conviene saber de la fila antes de armar.</summary>
    public string Diagnostico
    {
        get
        {
            var partes = new List<string>();

            if (Armado is null)
            {
                var hay = Secciones.Count - 1;

                partes.Add(hay == 0
                    ? "el archivo no trae ninguna seccion rectangular: en CadLink actualizado vuelve a pulsar «Armado para Revit…» y abre ese archivo"
                    : (SinSugerencia.Length > 0 ? SinSugerencia + ". " : string.Empty)
                      + $"Elige a mano en «Sección de CadLink» (hay {hay}) y se podra marcar Armar");
            }

            if (DeConcreto == 0)
            {
                partes.Add("ninguna pieza es de concreto: Revit no las deja armar");
            }
            else if (DeConcreto < Piezas)
            {
                partes.Add($"{Piezas - DeConcreto} de {Piezas} no son de concreto y se saltan");
            }

            if (Armado is { } a)
            {
                if (MedidasCuadran(a) == false)
                {
                    partes.Add($"OJO: «{a.Id}» mide {a.BaseCm:0.#} x {a.AlturaCm:0.#} y el tipo {Medidas}");
                }

                if (YaArmadas > 0)
                {
                    partes.Add(Armar
                        ? $"{YaArmadas} ya armadas: se rehacen"
                        : $"{YaArmadas} ya armadas: se dejan como estan (marca Armar para rehacerlas)");
                }
            }

            if (Sugerencia.Length > 0)
            {
                partes.Insert(0, Sugerencia);
            }

            return string.Join(" · ", partes);
        }
    }

    /// <summary>Con la tolerancia del emparejador: medio centimetro. Null si no se sabe.</summary>
    private bool? MedidasCuadran(ArmadoJson a)
    {
        if (Tipo.AnchoM is not double b || Tipo.PeralteM is not double h)
        {
            return null;
        }

        bool Mide(double x, double y) =>
            Math.Abs(a.BaseCm - (x * 100)) <= 0.5 && Math.Abs(a.AlturaCm - (y * 100)) <= 0.5;

        return Mide(b, h) || (Tipo.Clase == ClasePieza.Columna && Mide(h, b));
    }

    internal void Sugerir(EmparejarArmado.Resultado r)
    {
        if (r.Armado is null)
        {
            // Que se vea POR QUE no hay seccion: con las Notas vacias no se sabia que hacer.
            SinSugerencia = r.Motivo;
            Aviso(nameof(Diagnostico));
            return;
        }

        PonerSinAvisar(r.Armado.Id, r.Por == "nombre" ? "sugerida por su nombre" : "sugerida por sus medidas");
    }
}

/// <summary>Un tipo de armadura -<c>RebarBarType</c>- del proyecto de Revit.</summary>
public sealed class TipoDeVarillaRevit
{
    public long Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    /// <summary>Diametro nominal, en m.</summary>
    public double DiamM { get; set; }
}

/// <summary>
/// Una fila de la tabla de armaduras: con que tipo de armadura de Revit se pone la varilla
/// <see cref="Clave"/> cuando es <see cref="Uso"/> de una <see cref="Pieza"/>.
/// </summary>
/// <remarks>
/// En una oficina el mismo #4 tiene varios tipos de armadura -«VAR #4C TRABES», «VAR #4C
/// COLUMNAS/CASTILLOS», «VAR #4C BASTON»…- para que cada uso salga en su capa y su tabla de
/// cuantificacion. Por eso se elige por pieza y uso, no solo por diametro.
/// </remarks>
public sealed class FilaVarilla : Avisador
{
    /// <summary>La opcion de que el complemento elija por diametro, o cree el tipo.</summary>
    public const string Automatico = "(automático: por diámetro)";

    private readonly IReadOnlyList<TipoDeVarillaRevit> _tipos;
    private string _elegido = Automatico;

    internal FilaVarilla(string pieza, string uso, string clave, double diamCm,
        IReadOnlyList<TipoDeVarillaRevit> tipos)
    {
        Pieza = pieza;
        Uso = uso;
        Clave = clave;
        DiamCm = diamCm;
        _tipos = tipos;
        Opciones = new ObservableCollection<string>(new[] { Automatico }.Concat(tipos.Select(t => t.Nombre)));
    }

    /// <summary><c>Trabe</c> o <c>Columna</c>.</summary>
    public string Pieza { get; }

    /// <summary><c>Corrida</c>, <c>Baston</c> o <c>Estribo</c>.</summary>
    public string Uso { get; }

    public string Clave { get; }

    public double DiamCm { get; }

    public string Descripcion => Uso switch
    {
        "Estribo" => $"Estribos {Clave} de {(Pieza == "Trabe" ? "trabes" : "columnas")}",
        "Baston" => $"Bastones {Clave} de trabes",
        "Diamante" => $"Estribos diamante {Clave} de {(Pieza == "Trabe" ? "trabes" : "columnas")}",
        _ => $"Corridas y laterales {Clave} de {(Pieza == "Trabe" ? "trabes" : "columnas")}"
    };

    /// <summary>La llave con la que se recuerda la eleccion.</summary>
    public string Llave => $"{Pieza}|{Uso}|{Clave}";

    public ObservableCollection<string> Opciones { get; }

    /// <summary>Si la puso el complemento -por nombre, o la de la vez pasada- y no la persona.</summary>
    public string Origen { get; private set; } = string.Empty;

    public string Elegido
    {
        get => _elegido;
        set
        {
            var v = Opciones.Contains(value) ? value : Automatico;

            if (v == _elegido)
            {
                return;
            }

            _elegido = v;
            Origen = string.Empty;
            Aviso();
            Aviso(nameof(Origen));
        }
    }

    /// <summary>El Id del tipo de armadura elegido, o null para el automatico.</summary>
    public long? IdElegido => _tipos.FirstOrDefault(t => t.Nombre == _elegido)?.Id;

    internal void Poner(string? nombre, string origen)
    {
        if (nombre is null || !Opciones.Contains(nombre))
        {
            return;
        }

        Elegido = nombre;
        Origen = origen;
        Aviso(nameof(Origen));
    }
}

/// <summary>Los nombres de tipo de armadura que pone CadLink, como los de la oficina.</summary>
public static class NombresDeVarilla
{
    /// <summary>«#3» da «VAR #3C ESTRIBOS DIAMANTE».</summary>
    public static string Diamante(string clave)
    {
        var c = (clave ?? string.Empty).Trim().ToUpperInvariant();

        if (!c.StartsWith("#", StringComparison.Ordinal))
        {
            c = "#" + c;
        }

        if (!c.EndsWith("C", StringComparison.Ordinal))
        {
            c += "C";
        }

        return $"VAR {c} ESTRIBOS DIAMANTE";
    }

    /// <summary>Si el nombre es de un tipo de diamante de esa varilla: dice DIAMANTE y lleva su numero.</summary>
    public static bool EsDiamanteDe(string? nombre, string clave)
    {
        var n = (nombre ?? string.Empty).ToUpperInvariant();
        var num = System.Text.RegularExpressions.Regex.Match(clave ?? string.Empty, @"(\d+(?:[.,]\d+)?)");
        var suyo = System.Text.RegularExpressions.Regex.Match(n, @"#\s*(\d+(?:[.,]\d+)?)");

        return n.Contains("DIAMANTE") && num.Success && suyo.Success
               && num.Groups[1].Value.Replace(',', '.') == suyo.Groups[1].Value.Replace(',', '.');
    }
}

/// <summary>
/// El tipo de armadura de Revit que mejor le va a una varilla, por su NOMBRE: el numero de la
/// varilla exacto (#2 no es #2.5) y las palabras de su uso y de su pieza.
/// </summary>
public static class SugerirVarilla
{
    public static TipoDeVarillaRevit? Mejor(
        string clave, double diamCm, string pieza, string uso, IReadOnlyList<TipoDeVarillaRevit> tipos)
    {
        var numero = Numero(clave);

        var candidatos = tipos.Where(t => numero is not null && Numero(t.Nombre) == numero).ToList();

        if (candidatos.Count == 0 && diamCm > 0)
        {
            // Sin el numero en el nombre, los que tengan su diametro.
            candidatos = tipos.Where(t => Math.Abs((t.DiamM * 100) - diamCm) <= 0.05).ToList();
        }

        // Para el diamante, solo uno que diga DIAMANTE; si no hay, «automatico» y el complemento lo crea.
        if (uso == "Diamante")
        {
            candidatos = candidatos.Where(t => Sin(t.Nombre).Contains("DIAMANTE")).ToList();
        }

        return candidatos
            .Select(t => (t, p: Puntos(Sin(t.Nombre), pieza, uso)))
            .OrderByDescending(x => x.p)
            .ThenBy(x => x.t.Nombre.Length)
            .Select(x => x.t)
            .FirstOrDefault();
    }

    private static int Puntos(string n, string pieza, string uso)
    {
        var p = 0;
        var estribo = n.Contains("ESTRIB");
        var baston = n.Contains("BASTON");
        var diamante = n.Contains("DIAMANTE");

        // El diamante lleva SU tipo («VAR #3C ESTRIBOS DIAMANTE») y el estribo normal no lo toma.
        if (uso == "Diamante")
        {
            return diamante ? 20 : -20;
        }

        if (diamante)
        {
            p -= 15;
        }

        p += uso switch
        {
            "Estribo" => estribo ? 10 : -10,
            "Baston" => baston ? 10 : estribo ? -10 : -4,
            _ => estribo || baston || n.Contains("GRAPA") ? -10 : 0
        };

        // Lo que es de otros elementos.
        foreach (var otro in new[] { "LOSA", "MURO", "ZAPATA", "GRAPA" })
        {
            if (n.Contains(otro) && !(uso == "Corrida" && otro == "GRAPA"))
            {
                p -= 6;
            }
        }

        var deTrabe = n.Contains("TRABE") || n.Contains("CADENA") || n.Contains("VIGA");
        var deColumna = n.Contains("COLUMNA") || n.Contains("CASTILLO");

        if (pieza == "Trabe")
        {
            p += deTrabe ? 5 : deColumna ? -3 : 0;
        }
        else
        {
            p += deColumna ? 5 : deTrabe ? -3 : 0;
        }

        return p;
    }

    /// <summary>El numero de la varilla en un texto: «VAR #2.5C» da 2.5; «#4» da 4.</summary>
    private static string? Numero(string? texto)
    {
        var m = System.Text.RegularExpressions.Regex.Match(texto ?? string.Empty, @"#\s*(\d+(?:[.,]\d+)?)");
        return m.Success ? m.Groups[1].Value.Replace(',', '.') : null;
    }

    /// <summary>A mayusculas y sin acentos.</summary>
    private static string Sin(string s) =>
        new string(s.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                        != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray()).ToUpperInvariant();
}

/// <summary>El cuadro «Armar por tipo»: todos los tipos de columna y trabe del proyecto.</summary>
public sealed class VistaArmadoPorTipo : Avisador
{
    private readonly IReadOnlyList<TipoDeVarillaRevit> _tiposDeVarilla;
    private readonly IReadOnlyDictionary<string, string> _recordadas;
    private readonly Dictionary<string, FilaVarilla> _todasLasVarillas = new();

    public VistaArmadoPorTipo(IEnumerable<TipoArmable> tipos, IReadOnlyList<ArmadoJson> armados)
        : this(tipos, armados, Array.Empty<TipoDeVarillaRevit>(), null)
    {
    }

    /// <param name="tiposDeVarilla">Los tipos de armadura del proyecto.</param>
    /// <param name="recordadas">Lo que se eligio la vez pasada, por <see cref="FilaVarilla.Llave"/>.</param>
    public VistaArmadoPorTipo(
        IEnumerable<TipoArmable> tipos, IReadOnlyList<ArmadoJson> armados,
        IReadOnlyList<TipoDeVarillaRevit> tiposDeVarilla, IReadOnlyDictionary<string, string>? recordadas)
    {
        _tiposDeVarilla = tiposDeVarilla.OrderBy(t => t.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
        _recordadas = recordadas ?? new Dictionary<string, string>();

        // Solo las secciones que se pueden armar: rectangulares, con receta y con varillas.
        Armados = armados.Where(a => a.TieneReceta && a.BaseCm > 0 && a.AlturaCm > 0).ToList();

        foreach (var t in tipos
                     .Where(t => (t.Clase is ClasePieza.Columna or ClasePieza.Trabe) && t.Piezas > 0)
                     .OrderBy(t => t.Clase)
                     .ThenBy(t => t.Familia, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(t => t.Tipo, StringComparer.CurrentCultureIgnoreCase))
        {
            var compatibles = Armados.Where(a => Compatible(a, t.Clase)).ToList();

            // TODAS las secciones se ofrecen en cada fila: un cabezal o un dado se modela en Revit
            // como pilar o como viga segun la oficina, y con solo las de su clase el cuadro ofrecia
            // los castillos y nada mas. Las de la otra clase van despues, ya como de esta (vertical
            // en un pilar, tendida en una viga).
            var otras = Armados.Where(a => !Compatible(a, t.Clase)).Select(a => ComoDe(a, t.Clase));
            var f = new FilaArmadoTipo(t, compatibles.Concat(otras).ToList());

            // Lo mas parecido de una vez: por el nombre del tipo y, si no, por sus medidas. Primero
            // entre las de su clase, y si no hay, entre todas.
            var sugerida = EmparejarArmado.Buscar(t.Tipo, t.Clase, t.AnchoM ?? 0, t.PeralteM ?? 0, compatibles);

            if (sugerida.Armado is null && compatibles.Count == 0)
            {
                sugerida = EmparejarArmado.Buscar(t.Tipo, t.Clase, t.AnchoM ?? 0, t.PeralteM ?? 0,
                    Armados.Select(a => ComoDe(a, t.Clase)).ToList());
            }

            f.Sugerir(sugerida);

            f.PropertyChanged += (_, _) =>
            {
                ActualizarVarillas();
                Aviso(nameof(Resumen));
            };
            f.ElegidaAMano += AlasDeSuMedida;
            Filas.Add(f);
        }

        ActualizarVarillas();
    }

    /// <summary>
    /// Las varillas que llevan las secciones marcadas, una fila por pieza, uso y clave: lo que
    /// hay que decidir con que tipo de armadura de Revit va.
    /// </summary>
    public ObservableCollection<FilaVarilla> Varillas { get; } = new();

    /// <summary>Lo elegido en la tabla de armaduras, para recordarlo la proxima vez.</summary>
    public Dictionary<string, string> Elecciones() =>
        _todasLasVarillas.Values
            .Where(v => v.Elegido != FilaVarilla.Automatico)
            .ToDictionary(v => v.Llave, v => v.Elegido);

    /// <summary>
    /// El tipo de armadura elegido para esta varilla de esta seccion, o null para que el
    /// complemento lo busque por diametro.
    /// </summary>
    public long? IdDeVarilla(ArmadoJson a, VarillaArmada v) =>
        _todasLasVarillas.TryGetValue(LlaveDeVarilla(a, v), out var f) ? f.IdElegido : null;

    /// <summary>La llave con la que se recuerda el tipo de armadura de una varilla: «Trabe|Baston|#5».</summary>
    public static string LlaveDeVarilla(ArmadoJson a, VarillaArmada v)
    {
        var uso = v.Que switch { "diamante" => "Diamante", "estribo" or "grapa" => "Estribo", "baston" => "Baston", _ => "Corrida" }; // "traslape" = corrida
        var pieza = a.EsHorizontal ? "Trabe" : "Columna";

        return $"{pieza}|{uso}|{v.Clave}";
    }

    private void ActualizarVarillas()
    {
        var hacen = new Dictionary<string, (string Pieza, string Uso, string Clave, double Diam)>();

        void Agregar(string pieza, string uso, string clave, double diam)
        {
            if (clave.Length > 0)
            {
                hacen.TryAdd($"{pieza}|{uso}|{clave}", (pieza, uso, clave, diam));
            }
        }

        foreach (var a in AArmar.Select(f => f.Armado!).Distinct())
        {
            var pieza = a.EsHorizontal ? "Trabe" : "Columna";

            foreach (var v in a.Varillas)
            {
                Agregar(pieza, "Corrida", v.Clave, v.DiamCm);
            }

            foreach (var b in a.Bastones)
            {
                Agregar(pieza, "Baston", b.Clave, b.DiamCm);
            }

            Agregar(pieza, "Estribo", a.ClaveEstribo, a.DiamEstriboCm);

            // Solo si la seccion lleva diamante: su renglon, para darle su propio tipo de armadura.
            foreach (var ex in a.Extras.Where(e => e.Que == "diamante"))
            {
                Agregar(pieza, "Diamante", ex.Clave, ex.DiamCm);
            }
        }

        var orden = hacen.Values
            .OrderBy(x => x.Pieza == "Trabe" ? 0 : 1)
            .ThenBy(x => x.Uso == "Corrida" ? 0 : x.Uso == "Baston" ? 1 : x.Uso == "Estribo" ? 2 : 3)
            .ThenBy(x => x.Diam)
            .ToList();

        var nuevas = new List<FilaVarilla>();

        foreach (var x in orden)
        {
            var llave = $"{x.Pieza}|{x.Uso}|{x.Clave}";

            if (!_todasLasVarillas.TryGetValue(llave, out var f))
            {
                // Se crea una vez y se guarda: si la seccion se desmarca y se vuelve a marcar,
                // la eleccion de la persona sigue ahi.
                f = new FilaVarilla(x.Pieza, x.Uso, x.Clave, x.Diam, _tiposDeVarilla);

                if (_recordadas.TryGetValue(llave, out var antes) && f.Opciones.Contains(antes))
                {
                    f.Poner(antes, "la de la vez pasada");
                }
                else
                {
                    f.Poner(SugerirVarilla.Mejor(x.Clave, x.Diam, x.Pieza, x.Uso, _tiposDeVarilla)?.Nombre,
                        "sugerida por su nombre");
                }

                _todasLasVarillas[llave] = f;
            }

            nuevas.Add(f);
        }

        if (nuevas.SequenceEqual(Varillas))
        {
            return;
        }

        Varillas.Clear();

        foreach (var f in nuevas)
        {
            Varillas.Add(f);
        }
    }

    public IReadOnlyList<ArmadoJson> Armados { get; }

    public ObservableCollection<FilaArmadoTipo> Filas { get; } = new();

    /// <summary>Las filas que se van a armar.</summary>
    public IEnumerable<FilaArmadoTipo> AArmar => Filas.Where(f => f.Armar && f.Armado is not null);

    public int PiezasAArmar => AArmar.Sum(f => f.DeConcreto);

    public string Resumen
    {
        get
        {
            var tipos = AArmar.Count();
            return tipos == 0
                ? "Elige la seccion de CadLink de cada tipo que quieras armar."
                : $"Se van a armar {PiezasAArmar} pieza(s) de {tipos} tipo(s).";
        }
    }

    /// <summary>Escribir en el tipo de Revit las propiedades que lee su etiqueta.</summary>
    public bool EscribirPropiedades { get; set; } = true;

    /// <summary>Crear el despiece: un corte por seccion, con sus llamadas, en una hoja.</summary>
    public bool CrearDespiece { get; set; } = true;

    /// <summary>El armado de la columna de abajo sigue recto a la de arriba, con traslape de 40 diametros.</summary>
    public bool TraslapeColumnas { get; set; } = true;

    /// <summary>
    /// LA MISMA SECCION PARA TODAS LAS DE SU MEDIDA. Al elegir a mano la seccion de un tipo, los
    /// demas tipos de la misma clase y las mismas medidas -todas las 15x30, por ejemplo- toman la
    /// misma, salvo los que la persona ya eligio a mano.
    /// </summary>
    private void AlasDeSuMedida(FilaArmadoTipo elegida)
    {
        foreach (var f in Filas)
        {
            if (f == elegida || f.AMano || !f.MismaMedida(elegida) || !f.Secciones.Contains(elegida.Seccion))
            {
                continue;
            }

            f.PonerSinAvisar(elegida.Seccion, elegida.Seccion == FilaArmadoTipo.SinArmar
                ? string.Empty
                : $"misma sección que «{elegida.NombreTipo}»");
        }
    }

    /// <summary>Marca o desmarca todas las filas que tienen seccion.</summary>
    public void MarcarTodas(bool armar)
    {
        foreach (var f in Filas)
        {
            f.Armar = armar;
        }
    }

    private static bool Compatible(ArmadoJson a, ClasePieza clase) => clase switch
    {
        ClasePieza.Trabe => a.Tipo is "Trabe" or "Contratrabe",
        ClasePieza.Columna => a.Tipo is "Columna" or "Dado",
        _ => false
    };

    /// <summary>Una copia de la seccion armada como pieza de esa clase: vertical o tendida.</summary>
    private static ArmadoJson ComoDe(ArmadoJson a, ClasePieza clase)
    {
        var c = JsonSerializer.Deserialize<ArmadoJson>(JsonSerializer.Serialize(a)) ?? a;
        c.Tipo = clase == ClasePieza.Columna ? "Columna" : "Trabe";
        return c;
    }
}

/// <summary>Una fila del cuadro «Corte de sección»: un tipo armado y el nombre de su corte.</summary>
public sealed class FilaCorte : Avisador
{
    private bool _crear;
    private string _nombre;

    public FilaCorte(TipoArmable tipo, ArmadoJson armado, double largoM)
    {
        Tipo = tipo;
        Armado = armado;
        _nombre = armado.EsHorizontal && largoM > 0
            ? $"Corte {armado.Id.Trim()} - {largoM:0.00}m"
            : $"Corte {armado.Id.Trim()}";
    }

    public TipoArmable Tipo { get; }

    public ArmadoJson Armado { get; }

    public string Seccion => Armado.Id;

    public string NombreTipo => Tipo.Nombre;

    public int Piezas => Tipo.Piezas;

    public int YaArmadas => Tipo.YaArmadas;

    public bool Crear
    {
        get => _crear;
        set { if (value != _crear) { _crear = value; Aviso(); } }
    }

    /// <summary>Como se llama la vista nueva. Se puede cambiar antes de crearla.</summary>
    public string Nombre
    {
        get => _nombre;
        set { if (value != _nombre) { _nombre = value ?? string.Empty; Aviso(); } }
    }
}

/// <summary>
/// El cuadro «Corte de sección»: las secciones de CadLink que hay en el proyecto, para hacerle
/// un corte nuevo, con su nombre, a la que se pida.
/// </summary>
public sealed class VistaCortes : Avisador
{
    public VistaCortes(IEnumerable<FilaCorte> filas)
    {
        foreach (var f in filas
                     .OrderBy(f => f.Tipo.Clase)
                     .ThenBy(f => f.Seccion, StringComparer.CurrentCultureIgnoreCase))
        {
            f.PropertyChanged += (_, _) => Aviso(nameof(Resumen));
            Filas.Add(f);
        }
    }

    public ObservableCollection<FilaCorte> Filas { get; } = new();

    public IEnumerable<FilaCorte> ACrear => Filas.Where(f => f.Crear);

    /// <summary>
    /// ACTUALIZAR: el corte y el alzado que ya existen con ese nombre se rehacen con el armado de
    /// ahora, en su misma hoja, en vez de salir otro «(2)».
    /// </summary>
    public bool Reemplazar { get; set; } = true;

    /// <summary>Marca o desmarca todas.</summary>
    public void Todas(bool si)
    {
        foreach (var f in Filas)
        {
            f.Crear = si;
        }
    }

    public string Resumen
    {
        get
        {
            var n = ACrear.Count();
            return n == 0 ? "Marca la sección de la que quieres el corte." : $"Se van a crear {n} corte(s).";
        }
    }

    /// <summary>
    /// La seccion de CadLink de un tipo de Revit: la que dice su Descripcion -la escribe «Armar
    /// por tipo»- y si no, la que se llama o mide igual.
    /// </summary>
    public static ArmadoJson? SeccionDe(TipoArmable t, string? descripcion, IReadOnlyList<ArmadoJson> armados)
    {
        var d = EmparejarArmado.Normalizar(descripcion);

        if (d.Length > 0 && armados.FirstOrDefault(a => EmparejarArmado.Normalizar(a.Id) == d) is { } porDescripcion)
        {
            return porDescripcion;
        }

        return EmparejarArmado.Buscar(t.Tipo, t.Clase, t.AnchoM ?? 0, t.PeralteM ?? 0, armados).Armado;
    }
}

/// <summary>El ultimo archivo de secciones que se abrio, para no volver a pedirlo.</summary>
public static class UltimoArchivoArmado
{
    public static string Ruta => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CadLink", "ultimo-armado.txt");

    public static string? Leer()
    {
        try
        {
            var r = File.Exists(Ruta) ? File.ReadAllText(Ruta).Trim() : string.Empty;
            return r.Length > 0 && File.Exists(r) ? r : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Guardar(string ruta)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
            File.WriteAllText(Ruta, ruta);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Es una comodidad.
        }
    }
}
