// Tambien es parte de la libreria comun de prueba (CSiAPIv1): ver el encabezado de Api.cs.
using System.Globalization;

#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  LOS LOAD SETS DE LAS LOSAS EN EL ETABS DE PRUEBA (libro 2. ANALISIS DE CARGAS)
//
//  Lo que usan las macros del modulo ModLoadSetsETABS del libro (SINCRONIZAR CON ETABS, Solo
//  comparar, Asignar Load Set a losas seleccionadas):
//    - la tabla de ETABS «Shell Uniform Load Sets» (Define > Shell Uniform Load Sets), con un
//      renglon por Load Set y patron: Name, LoadPattern, LoadValue (en las unidades actuales, como
//      todas las tablas de ETABS: el campo dice cuales en UnitsString) y GUID. GetAvailableTables la
//      da junto con la de sus asignaciones («Area Load Assignments - Uniform Load Sets»), que la
//      macro tiene que saltarse;
//    - LoadPatterns.Add, AreaObj.SetLoadUniformLoadSet y View.RefreshView.
//  Las firmas son las de la API de ETABS (nombres, orden y ByRef de los parametros), como en Api.cs y
//  Resultados.cs; las clases las implementan de forma EXPLICITA.
//
//  Como ETABS:
//    - la tabla editada es la tabla completa: al aplicarla (ApplyEditedTables), el modelo queda con
//      los Load Sets que trae; un renglon con un patron que no existe es un error y no se aplica nada;
//    - con el modelo bloqueado (analizado) la tabla no se aplica (su ImportType es 2: «importable
//      cuando el modelo no esta bloqueado») y LoadPatterns.Add y SetLoadUniformLoadSet regresan 1.
//  Y para la prueba de «se queda congelado ahi»: ApplyEditedTables puede tardar (Demora) o no
//  contestar hasta que la prueba lo suelte (NoContesta), como un ETABS con un cuadro abierto detras
//  de CadLink; mientras no contesta, tampoco contestan GetPresentUnits ni SetPresentUnits (Trabado),
//  como un ETABS ocupado.
//
//  Esta apagado por omision (Activo): las demas pruebas ven las mismas tablas de antes.
// ============================================================================

public enum eItemType
{
    Objects = 0,
    Group = 1,
    SelectedObjects = 2
}

public partial interface cSapModel
{
    cView View { get; }
}

public partial class wSapModel
{
    cView cSapModel.View => ModeloFalsoDeCargas.Vista;
}

/// <summary>La ventana de ETABS (solo lo que usa la macro AsignarLoadSet).</summary>
public interface cView
{
    int RefreshView(int Window = 0, bool Zoom = true);
}

public class wView : cView
{
    int cView.RefreshView(int Window, bool Zoom)
    {
        ModeloFalsoDeCargas.Llamadas.Add("View.RefreshView");
        return 0;
    }
}

public partial interface cLoadPatterns
{
    int Add(string Name, eLoadPatternType MyType, double SelfWTMultiplier = 0, bool AddAnalysisCase = true);
}

public partial class wLoadPatterns
{
    int cLoadPatterns.Add(string Name, eLoadPatternType MyType, double SelfWTMultiplier, bool AddAnalysisCase)
    {
        ModeloFalsoDeCargas.Llamadas.Add($"LoadPatterns.Add({Name}, {MyType})");

        if (Simulador.Bloqueado || ModeloFalsoDeFuerzas.Patrones.Any(p => string.Equals(p.Nombre, Name, StringComparison.OrdinalIgnoreCase)))
        {
            return 1;
        }

        ModeloFalsoDeFuerzas.Patrones.Add((Name, MyType));
        return 0;
    }
}

public partial interface cAreaObj
{
    int SetLoadUniformLoadSet(string Name, string LoadSet, eItemType ItemType = eItemType.Objects);
}

public partial class wAreaObj
{
    int cAreaObj.SetLoadUniformLoadSet(string Name, string LoadSet, eItemType ItemType)
    {
        ModeloFalsoDeCargas.Llamadas.Add($"AreaObj.SetLoadUniformLoadSet({Name}, {LoadSet})");

        if (Simulador.Bloqueado || !ModeloFalsoDeCargas.LoadSets.Any(s => string.Equals(s.Set, LoadSet, StringComparison.OrdinalIgnoreCase))
            || !ModeloFalsoDeFuerzas.Areas.Any(a => a.Nombre == Name))
        {
            return 1;
        }

        ModeloFalsoDeCargas.Asignaciones[Name] = LoadSet;
        return 0;
    }
}

/// <summary>Los Load Sets del modelo de prueba (en kgf/m²) y como se comporta su tabla.</summary>
public static class ModeloFalsoDeCargas
{
    public const string Tabla = "Shell Uniform Load Sets";

    /// <summary>La tabla de las asignaciones a las losas: tambien dice «Uniform Load Sets» y la macro no la debe tomar.</summary>
    public const string TablaDeAsignaciones = "Area Load Assignments - Uniform Load Sets";

    public static readonly string[] Campos = { "Name", "LoadPattern", "LoadValue", "GUID" };

    /// <summary>Las tablas de los Load Sets existen (GetAvailableTables) solo si la prueba lo pide.</summary>
    public static bool Activo { get; set; }

    /// <summary>Lo que hay en el modelo: Load Set, patron y valor en kgf/m².</summary>
    public static List<(string Set, string Patron, double Valor)> LoadSets { get; } = new();

    /// <summary>A que Load Set quedo cada losa (AreaObj.SetLoadUniformLoadSet).</summary>
    public static Dictionary<string, string> Asignaciones { get; } = new(StringComparer.Ordinal);

    /// <summary>Lo que se le pidio a la tabla y a los patrones, en orden.</summary>
    public static List<string> Llamadas { get; } = new();

    /// <summary>Cuantas veces se aplico la tabla editada.</summary>
    public static int Aplicadas { get; private set; }

    /// <summary>ETABS no deja desbloquear el modelo (SetModelIsLocked(false) regresa 1: corriendo el analisis, por ejemplo).</summary>
    public static bool NoSeDesbloquea { get; set; }

    /// <summary>ApplyEditedTables tarda esto (ETABS ocupado).</summary>
    public static TimeSpan Demora { get; set; }

    /// <summary>ApplyEditedTables no contesta hasta que esto se ponga (un cuadro de ETABS detras de CadLink).</summary>
    public static ManualResetEventSlim? NoContesta { get; set; }

    /// <summary>Cuando la tabla aplicada ya contesto (para la prueba: lo que hizo despues de soltarla).</summary>
    public static ManualResetEventSlim Contesto { get; } = new(false);

    /// <summary>ApplyEditedTables esta esperando a NoContesta: ETABS no atiende nada mas.</summary>
    public static bool Trabado { get; private set; }

    /// <summary>Lo que llama cualquier otra cosa de ETABS que espera si esta trabado (las unidades, en Api.cs).</summary>
    internal static void EsperarSiTrabado()
    {
        if (Trabado)
        {
            NoContesta?.Wait();
        }
    }

    internal static readonly wView Vista = new();

    private static string[]? _campos;
    private static string[]? _datos;
    private static int _renglones;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Las tablas que agrega a GetAvailableTables (ninguna si no esta activo).</summary>
    internal static IEnumerable<string> Tablas => Activo ? new[] { TablaDeAsignaciones, Tabla } : Array.Empty<string>();

    internal static bool EsSuya(string tabla) => Activo && tabla == Tabla;

    /// <summary>Hay una tabla de Load Sets editada que falta aplicar.</summary>
    internal static bool Pendiente => _datos is not null;

    public static void Reiniciar()
    {
        Activo = false;
        MostrarAsignaciones = false;
        LoadSets.Clear();
        Asignaciones.Clear();
        Llamadas.Clear();
        Aplicadas = 0;
        NoSeDesbloquea = false;
        Demora = TimeSpan.Zero;
        NoContesta = null;
        Trabado = false;
        Contesto.Reset();
        _campos = null;
        _datos = null;
        _renglones = 0;
    }

    /// <summary>Lo que vale un kgf/m² en las unidades actuales.</summary>
    private static double Factor => ModeloFalsoDeFuerzas.F / Math.Pow(ModeloFalsoDeFuerzas.L * 100, 2);

    private static string Unidades()
    {
        var u = Simulador.Unidades.ToString();
        var fuerza = u[..u.IndexOf('_')];
        var largo = u[(u.IndexOf('_') + 1)..u.LastIndexOf('_')];
        return (fuerza == "Ton" ? "tonf" : fuerza) + "/" + largo + "²";
    }

    internal static int CamposDeLaTabla(ref int TableVersion, ref int NumberFields, ref string[] FieldKey, ref string[] FieldName, ref string[] Description,
        ref string[] UnitsString, ref bool[] IsImportable)
    {
        Llamadas.Add("GetAllFieldsInTable");
        TableVersion = 1;
        FieldKey = Campos.ToArray();
        FieldName = FieldKey.ToArray();
        Description = new[] { "Load set name", "Load pattern", "Uniform load value", "GUID" };
        UnitsString = new[] { string.Empty, string.Empty, Unidades(), string.Empty };
        IsImportable = FieldKey.Select(_ => true).ToArray();
        NumberFields = FieldKey.Length;
        return 0;
    }

    internal static int Leer(ref int TableVersion, ref string[] FieldsKeysIncluded, ref int NumberRecords, ref string[] TableData)
    {
        Llamadas.Add("GetTableForEditingArray");
        var datos = new List<string>();

        foreach (var (set, patron, valor) in LoadSets)
        {
            datos.AddRange(new[] { set, patron, (valor * Factor).ToString("R", Inv), "{" + set + "|" + patron + "}" });
        }

        TableVersion = 1;
        FieldsKeysIncluded = Campos.ToArray();
        NumberRecords = LoadSets.Count;
        TableData = datos.ToArray();
        return 0;
    }

    internal static int Escribir(ref int TableVersion, ref string[] FieldsKeysIncluded, int NumberRecords, ref string[] TableData)
    {
        Llamadas.Add($"SetTableForEditingArray({NumberRecords} renglones)");

        if (FieldsKeysIncluded is null || TableData is null || TableData.Length != NumberRecords * FieldsKeysIncluded.Length)
        {
            return 1;
        }

        _campos = FieldsKeysIncluded.ToArray();
        _datos = TableData.ToArray();
        _renglones = NumberRecords;
        return 0;
    }

    internal static int Aplicar(ref int NumFatalErrors, ref int NumErrorMsgs, ref int NumWarnMsgs, ref int NumInfoMsgs, ref string ImportLog)
    {
        Llamadas.Add("ApplyEditedTables");

        if (Demora > TimeSpan.Zero)
        {
            Thread.Sleep(Demora);
        }

        try
        {
            if (NoContesta is { } esperar)
            {
                Trabado = true;
                esperar.Wait();
            }

            return AplicarYa(ref NumFatalErrors, ref NumErrorMsgs, ref ImportLog);
        }
        finally
        {
            Trabado = false;
            Contesto.Set();
        }
    }

    private static int AplicarYa(ref int NumFatalErrors, ref int NumErrorMsgs, ref string ImportLog)
    {
        var campos = _campos!;
        var datos = _datos!;
        var renglones = _renglones;
        _campos = null;
        _datos = null;

        if (Simulador.Bloqueado)
        {
            NumFatalErrors = 1;
            ImportLog = "The model is locked. Unlock the model to apply the edited table \"" + Tabla + "\".";
            return 0;
        }

        int Col(string c) => Array.IndexOf(campos, c);
        var (cn, cp, cv) = (Col("Name"), Col("LoadPattern"), Col("LoadValue"));
        var nuevos = new List<(string, string, double)>();
        var log = new List<string>();
        var nc = campos.Length;

        for (var r = 0; r < renglones; r++)
        {
            string D(int c) => c < 0 ? string.Empty : datos[(r * nc) + c].Trim();

            if (D(cn).Length == 0 || !double.TryParse(D(cv), NumberStyles.Float, Inv, out var v))
            {
                log.Add($"Row {r + 1}: invalid data.");
                continue;
            }

            if (!ModeloFalsoDeFuerzas.Patrones.Any(p => string.Equals(p.Nombre, D(cp), StringComparison.OrdinalIgnoreCase)))
            {
                log.Add($"Row {r + 1}: load pattern \"{D(cp)}\" not found.");
                continue;
            }

            nuevos.Add((D(cn), D(cp), v / Factor));
        }

        if (log.Count > 0)
        {
            NumErrorMsgs = log.Count;
            ImportLog = string.Join(Environment.NewLine, log);
            return 0;
        }

        LoadSets.Clear();
        LoadSets.AddRange(nuevos);
        Aplicadas++;
        ImportLog = $"Table \"{Tabla}\": {renglones} records imported.";
        return 0;
    }

    /// <summary>
    /// Ronda 27: «Shell Uniform Load Sets» para mostrar (GetTableForDisplayArray, en las unidades actuales) y, si la prueba las dio, las
    /// asignaciones «Area Load Assignments - Uniform Load Sets» (Story, Label, UniqueName, LoadSet); null si no es una de ellas o no
    /// esta activo.
    /// </summary>
    internal static (string[] Campos, string[] Datos)? ParaMostrar(string tabla)
    {
        if (!Activo)
        {
            return null;
        }

        if (tabla == Tabla)
        {
            var datos = new List<string>();

            foreach (var (set, patron, valor) in LoadSets)
            {
                datos.AddRange(new[] { set, patron, (valor * Factor).ToString("R", Inv), "{" + set + "|" + patron + "}" });
            }

            return (Campos.ToArray(), datos.ToArray());
        }

        if (tabla == TablaDeAsignaciones && MostrarAsignaciones)
        {
            var datos = new List<string>();

            foreach (var (area, set) in Asignaciones)
            {
                datos.AddRange(new[] { "?", "?", area, set });
            }

            return (new[] { "Story", "Label", "UniqueName", "LoadSet" }, datos.ToArray());
        }

        return null;
    }

    /// <summary>Ronda 27: la tabla de asignaciones se da (para la prueba de cuando GetLoadUniformLoadSet no contesta).</summary>
    public static bool MostrarAsignaciones { get; set; }

    internal static void Cancelar()
    {
        _campos = null;
        _datos = null;
    }
}
