// El mismo ETABS de prueba sirve de librería común de CSI (CSiAPIv1, la del modo «ETABS 22+»):
// tools/prueba-macros-etabs/CsiApiFalso lo compila con CSIAPIV1 (ver los #if de este archivo).
#if CSIAPIV1
namespace CSiAPIv1;
#else
namespace ETABSv1;
#endif

// ============================================================================
//  UN ETABS DE PRUEBA (ver ETABSv1.csproj)
//
//  Las firmas son las de la API publica de ETABS (nombres de interfaces, metodos, parametros y
//  ByRef). Las clases «w...» las implementan de forma EXPLICITA, como pasa en ETABS: por
//  reflexion sobre la clase no se ven, solo por la interfaz.
//
//  El Simulador guarda las funciones de espectro del usuario y se comporta como lo hace ETABS
//  con la tabla «Functions - Response Spectrum - User Defined»: un renglon por punto, el nombre
//  en cada renglon y el amortiguamiento en el primero de cada funcion. Al aplicar la tabla, el
//  modelo queda con lo que trae la tabla (lo que no venga se borra): asi la prueba comprueba
//  que CadLink conserva las demas funciones. Con el modelo bloqueado no acepta la tabla.
//
//  LA CONEXION (tools/prueba-macros-etabs/Conexion.cs, la secuencia de STRUCTURAL DESIGN): el
//  Helper entrega la sesion del usuario por GetObject salvo que ETABS este cerrado (Cerrado) o no
//  se deje enganchar (GetObjectFalla); GetObjectProcess la entrega por los pids que diga
//  ProcesosQueEntregan; CreateObject/CreateObjectProgID crean una ventana nueva «por la API», sin
//  modelo hasta File.OpenFile, y se anota todo (Creadas, Arrancadas, Abiertos, Guardados, Salidas)
//  para comprobar que CadLink nunca guarda y cierra sin guardar. Cada sesion tiene su archivo
//  (GetModelFilename): la del usuario, ModeloDeLaSesion; la nueva, el que abrio.
// ============================================================================

public enum eUnits
{
    lb_in_F = 1,
    lb_ft_F = 2,
    kip_in_F = 3,
    kip_ft_F = 4,
    kN_mm_C = 5,
    kN_m_C = 6,
    kgf_mm_C = 7,
    kgf_m_C = 8,
    N_mm_C = 9,
    N_m_C = 10,
    Ton_mm_C = 11,
    Ton_m_C = 12,
    kN_cm_C = 13,
    kgf_cm_C = 14,
    N_cm_C = 15,
    Ton_cm_C = 16,
}

public interface cHelper
{
    cOAPI GetObject(string typeName);

    cOAPI GetObjectProcess(string typeName, int pid);

    cOAPI CreateObject(string fullPath);

    cOAPI CreateObjectProgID(string progID);

    double GetOAPIVersionNumber();
}

public interface cOAPI
{
    cSapModel SapModel { get; }

    int ApplicationStart();

    int ApplicationExit(bool FileSave);
}

/// <summary>Los archivos del modelo (solo lo que usa CadLink para abrir el modelo en otra ventana).</summary>
public interface cFile
{
    int OpenFile(string FileName);

    int Save(string FileName = "");
}

public partial interface cSapModel
{
    cFunction Func { get; }

    cStory Story { get; }

    cDatabaseTables DatabaseTables { get; }

    // Lo que usa la lectura de fuerzas (CadLink.Etabs/FuerzasEtabs.cs): ver Resultados.cs.
    cAnalysisResults Results { get; }

    cAnalyze Analyze { get; }

    cCombo RespCombo { get; }

    cLoadCases LoadCases { get; }

    cLoadPatterns LoadPatterns { get; }

    cFrameObj FrameObj { get; }

    cPropFrame PropFrame { get; }

    cPierLabel PierLabel { get; }

    cPointObj PointObj { get; }

    cGroup GroupDef { get; }

    cGridSys GridSys { get; }

    // Lo seleccionado en la ventana de ETABS (la macro «Leer trabes seleccionadas» del libro de trabes).
    cSelect SelectObj { get; }

    // Las areas (muros y losas) del libro MODOS DE VIBRACION, y el archivo para abrir el modelo.
    cAreaObj AreaObj { get; }

    cFile File { get; }

    string GetModelFilename(bool IncludePath = true);

    bool GetModelIsLocked();

    int SetModelIsLocked(bool Lockit);

    eUnits GetPresentUnits();

    int SetPresentUnits(eUnits Units);

    int GetProgramInfo(ref string ProgramName, ref string ProgramVersion, ref string ProgramLevel);
}

/// <summary>Los pisos (para las macros de los libros: LlenarNivelesETABS).</summary>
public interface cStory
{
    /// <summary>La firma de ETABS 2016 en adelante; los datos salen de ModeloFalsoDeFuerzas (Resultados.cs), en las unidades actuales.</summary>
    int GetStories_2(ref double BaseElevation, ref int NumberStories, ref string[] StoryNames, ref double[] StoryElevations, ref double[] StoryHeights,
        ref bool[] IsMasterStory, ref string[] SimilarToStory, ref bool[] SpliceAbove, ref double[] SpliceHeight, ref int[] color);

    int GetStories(ref int NumberStories, ref string[] StoryNames, ref double[] StoryElevations, ref double[] StoryHeights, ref bool[] IsMasterStory,
        ref string[] SimilarToStory, ref bool[] SpliceAbove, ref double[] SpliceHeight);
}

public interface cFunction
{
    cFunctionRS FuncRS { get; }

    int GetValues(string Name, ref int NumberItems, ref double[] MyTime, ref double[] Value);
}

/// <summary>Como en ETABS: solo las NTC italianas, sin SetUser ni SetFromFile.</summary>
public interface cFunctionRS
{
    int SetNTC2018(string Name, int ParamsOption, double Latitude, double Longitude, int Island, int LimitState, int UsageClass,
        double NomLife, double PeakAccel, double F0, double Tcs, int SpecType, int SoilType, int Topography, double hRatio,
        double Damping, double q);
}

public interface cDatabaseTables
{
    int GetAllTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType, ref bool[] IsEmpty);

    int GetAllFieldsInTable(string TableKey, ref int TableVersion, ref int NumberFields, ref string[] FieldKey, ref string[] FieldName,
        ref string[] Description, ref string[] UnitsString, ref bool[] IsImportable);

    int GetTableForEditingArray(string TableKey, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData);

    int SetTableForEditingArray(string TableKey, ref int TableVersion, ref string[] FieldsKeysIncluded, int NumberRecords,
        ref string[] TableData);

    int ApplyEditedTables(bool FillImportLog, ref int NumFatalErrors, ref int NumErrorMsgs, ref int NumWarnMsgs,
        ref int NumInfoMsgs, ref string ImportLog);

    int CancelTableEditing();

    int GetTableForDisplayArray(string TableKey, ref string[] FieldKeyList, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData);

    // Lo que usan las macros del libro MODOS DE VIBRACION (ModExtraccion y ModModelo).
    int GetAvailableTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType);

    int SetLoadCasesSelectedForDisplay(ref string[] LoadCaseList);

    int SetLoadCombinationsSelectedForDisplay(ref string[] LoadComboList);
}

/// <summary>Lo que tiene el «modelo» de prueba y como se comporta.</summary>
public static class Simulador
{
    public const string Tabla = "Functions - Response Spectrum - User Defined";

    public static readonly string[] Campos = { "Name", "Period", "Value", "DampRatio", "GUID" };

    public static bool Bloqueado { get; set; }

    /// <summary>
    /// ETABS cerrado: el Helper se crea (la libreria esta instalada) pero GetObject no encuentra un
    /// ETABS abierto y falla, como en Windows sin ETABS corriendo. La libreria comun de prueba arranca
    /// CERRADA, como el SAP2000 de prueba: las pruebas de siempre (modo ETABS 21) ven lo mismo aunque
    /// CadLink tambien la pruebe cuando la suya no conecta; las del modo ETABS 22+ la abren.
    /// </summary>
    public static bool Cerrado { get; set; } = CerradoAlReiniciar;

#if CSIAPIV1
    private const bool CerradoAlReiniciar = true;

    /// <summary>Lo que dice GetProgramInfo: la libreria comun es la de ETABS 22.</summary>
    public const string VersionDelPrograma = "22.0.0";
#else
    private const bool CerradoAlReiniciar = false;

    /// <summary>Lo que dice GetProgramInfo.</summary>
    public const string VersionDelPrograma = "21.0.0";
#endif

    /// <summary>Para probar la segunda vuelta: el programa pide el amortiguamiento en todos los renglones.</summary>
    public static bool ExigirAmortiguamientoEnCadaRenglon { get; set; }

    /// <summary>Si la tabla se llama distinto en esta «version» (se busca con GetAllTables).</summary>
    public static string NombreDeLaTabla { get; set; } = Tabla;

    public static Dictionary<string, (double Amortiguamiento, List<(double T, double V)> Puntos)> Funciones { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static bool Editando { get; internal set; }

    /// <summary>Los pisos del modelo de prueba: nombre, elevacion y altura (m), de abajo hacia arriba.</summary>
    public static List<(string Nombre, double Elevacion, double Altura)> Pisos { get; } = new();

    /// <summary>La masa traslacional UX de cada piso (tonf·s²/m), para la tabla «Mass Summary by Story».</summary>
    public static Dictionary<string, double> Masas { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Las unidades que tenia el modelo y las que dejo la ultima macro.</summary>
    public static eUnits Unidades { get; set; } = eUnits.kN_m_C;

    public static int Aplicadas { get; internal set; }

    /// <summary>El archivo del modelo que tiene abierto el ETABS del usuario (GetModelFilename de su sesion).</summary>
    public static string ModeloDeLaSesion { get; set; } = @"C:\Modelos\Prueba espectros.EDB";

    /// <summary>ETABS abierto que no se deja enganchar por GetObject (varias instancias, o la ROT no responde).</summary>
    public static bool GetObjectFalla { get; set; }

    /// <summary>Los pids por los que GetObjectProcess entrega la sesion del usuario.</summary>
    public static HashSet<int> ProcesosQueEntregan { get; } = new();

    /// <summary>Las ventanas nuevas que se pidieron (CreateObject: la ruta del exe; CreateObjectProgID: el ProgID).</summary>
    public static List<string> Creadas { get; } = new();

    public static int Arrancadas { get; internal set; }

    /// <summary>Los archivos que se pidio abrir (File.OpenFile) y los que se pidio guardar (File.Save).</summary>
    public static List<string> Abiertos { get; } = new();

    public static List<string> Guardados { get; } = new();

    /// <summary>Cada ApplicationExit, con su FileSave.</summary>
    public static List<bool> Salidas { get; } = new();

    /// <summary>Los casos y combinaciones que se pidieron para las tablas (Set...SelectedForDisplay); null = todos.</summary>
    public static List<string>? CasosParaMostrar { get; internal set; }

    public static List<string>? CombinacionesParaMostrar { get; internal set; }

    public static void Reiniciar()
    {
        Bloqueado = false;
        Cerrado = CerradoAlReiniciar;
#if CSIAPIV1
        SimuladorComun.Reiniciar();
#endif
        ExigirAmortiguamientoEnCadaRenglon = false;
        NombreDeLaTabla = Tabla;
        Funciones.Clear();
        Pisos.Clear();
        Masas.Clear();
        Unidades = eUnits.kN_m_C;
        Editando = false;
        Aplicadas = 0;
        ModeloDeLaSesion = @"C:\Modelos\Prueba espectros.EDB";
        GetObjectFalla = false;
        ProcesosQueEntregan.Clear();
        Creadas.Clear();
        Arrancadas = 0;
        Abiertos.Clear();
        Guardados.Clear();
        Salidas.Clear();
        CasosParaMostrar = null;
        CombinacionesParaMostrar = null;
        ModeloFalsoDeCargas.Reiniciar();
        ModeloFalsoSismico.Reiniciar();
    }
}

public class Helper : cHelper
{
    private const string ProgId = "CSI.ETABS.API.ETABSObject";

#if CSIAPIV1
    // La libreria comun es la misma para todos los programas de CSI: con el ProgID de SAP2000 su Helper
    // entrega SAP2000 (SimuladorComun, en tools/prueba-macros-etabs/CsiApiFalso/Comun.cs).
    private static bool Abierto(string typeName) => typeName == ProgId ? !Simulador.Cerrado : SimuladorComun.Atiende(typeName);

    private static cOAPI Sesion(string typeName) => typeName == ProgId ? new wOAPI() : SimuladorComun.Sesion();
#else
    private static bool Abierto(string typeName) => typeName == ProgId && !Simulador.Cerrado;

    private static cOAPI Sesion(string typeName) => new wOAPI();
#endif

    cOAPI cHelper.GetObject(string typeName)
    {
#if CSIAPIV1
        SimuladorComun.Pedidos.Add(typeName);
#endif
        if (!Abierto(typeName))
        {
            throw new InvalidOperationException("No hay " + typeName);
        }

        // Como ETABS cuando la ROT no lo entrega: «Operation unavailable» (MK_E_UNAVAILABLE).
        return Simulador.GetObjectFalla ? throw new System.Runtime.InteropServices.COMException("Operation unavailable", unchecked((int)0x800401E3)) : Sesion(typeName);
    }

    cOAPI cHelper.GetObjectProcess(string typeName, int pid) =>
        Abierto(typeName) && Simulador.ProcesosQueEntregan.Contains(pid)
            ? Sesion(typeName)
            : throw new System.Runtime.InteropServices.COMException($"No hay {typeName} en el proceso {pid}", unchecked((int)0x800401E3));

    cOAPI cHelper.CreateObject(string fullPath)
    {
        Simulador.Creadas.Add(fullPath);
        return new wOAPI(deLaApi: true);
    }

    cOAPI cHelper.CreateObjectProgID(string progID)
    {
        Simulador.Creadas.Add(progID);
        return new wOAPI(deLaApi: true);
    }

    double cHelper.GetOAPIVersionNumber() => 1.0;
}

/// <summary>Una sesion de ETABS: la del usuario (la de GetObject) o una ventana nueva creada por la API.</summary>
public class wOAPI : cOAPI
{
    private readonly wSapModel _modelo;
    private bool _cerrada;

    public wOAPI()
        : this(deLaApi: false)
    {
    }

    public wOAPI(bool deLaApi)
    {
        _modelo = new wSapModel(deLaApi ? string.Empty : Simulador.ModeloDeLaSesion);
    }

    /// <summary>Una sesion con su modelo (la de SAP2000 de la libreria comun).</summary>
    internal wOAPI(wSapModel modelo)
    {
        _modelo = modelo;
    }

    cSapModel cOAPI.SapModel => _cerrada ? throw new InvalidOperationException("Esta ventana de ETABS ya se cerró.") : _modelo;

    int cOAPI.ApplicationStart()
    {
        Simulador.Arrancadas++;
        return 0;
    }

    int cOAPI.ApplicationExit(bool FileSave)
    {
        Simulador.Salidas.Add(FileSave);
        _cerrada = true;
        _modelo.Cerrada = true;
        return 0;
    }
}

public class wFile : cFile
{
    private readonly wSapModel _modelo;

    internal wFile(wSapModel modelo)
    {
        _modelo = modelo;
    }

    int cFile.OpenFile(string FileName)
    {
        Simulador.Abiertos.Add(FileName);

        if (!System.IO.File.Exists(FileName))
        {
            return 1;
        }

        _modelo.Archivo = FileName;
        return 0;
    }

    int cFile.Save(string FileName)
    {
        Simulador.Guardados.Add(FileName);
        return 0;
    }
}

public partial class wSapModel : cSapModel
{
    private readonly wFunction _func = new();
    private readonly wDatabaseTables _tablas = new();
    private readonly wStory _pisos = new();
    private readonly wFile _archivo;

    public wSapModel()
        : this(Simulador.ModeloDeLaSesion)
    {
    }

    public wSapModel(string archivo)
    {
        Archivo = archivo;
        _archivo = new wFile(this);
    }

    /// <summary>El archivo que tiene abierto esta sesion (vacio: una ventana nueva sin modelo).</summary>
    internal string Archivo { get; set; }

    /// <summary>Su ventana se cerro (ApplicationExit): ya no contesta.</summary>
    internal bool Cerrada { get; set; }

    /// <summary>Lo que dice GetProgramInfo: el ETABS de prueba (la libreria comun tambien da SAP2000).</summary>
    internal string NombreDelPrograma { get; init; } = "ETABS (prueba)";

    internal string VersionDelPrograma { get; init; } = Simulador.VersionDelPrograma;

    cFunction cSapModel.Func => _func;

    cStory cSapModel.Story => _pisos;

    cDatabaseTables cSapModel.DatabaseTables => _tablas;

    cAnalysisResults cSapModel.Results => ObjetosDeResultados.Results;

    cAnalyze cSapModel.Analyze => ObjetosDeResultados.Analyze;

    cCombo cSapModel.RespCombo => ObjetosDeResultados.RespCombo;

    cLoadCases cSapModel.LoadCases => ObjetosDeResultados.LoadCases;

    cLoadPatterns cSapModel.LoadPatterns => ObjetosDeResultados.LoadPatterns;

    cFrameObj cSapModel.FrameObj => ObjetosDeResultados.FrameObj;

    cPropFrame cSapModel.PropFrame => ObjetosDeResultados.PropFrame;

    cPierLabel cSapModel.PierLabel => ObjetosDeResultados.PierLabel;

    cPointObj cSapModel.PointObj => ObjetosDeResultados.PointObj;

    cGroup cSapModel.GroupDef => ObjetosDeResultados.GroupDef;

    cGridSys cSapModel.GridSys => ObjetosDeResultados.GridSys;

    cSelect cSapModel.SelectObj => ObjetosDeResultados.SelectObj;

    cAreaObj cSapModel.AreaObj => ObjetosDeResultados.AreaObj;

    cFile cSapModel.File => _archivo;

    string cSapModel.GetModelFilename(bool IncludePath) =>
        Cerrada ? throw new InvalidOperationException("Esta ventana de ETABS ya se cerró.")
        : IncludePath ? Archivo : Archivo[(Archivo.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];

    bool cSapModel.GetModelIsLocked() => Simulador.Bloqueado;

    int cSapModel.SetModelIsLocked(bool Lockit)
    {
        // Un ETABS que no deja desbloquear el modelo (Cargas.cs).
        if (!Lockit && ModeloFalsoDeCargas.NoSeDesbloquea)
        {
            return 1;
        }

        Simulador.Bloqueado = Lockit;
        return 0;
    }

    eUnits cSapModel.GetPresentUnits()
    {
        // ETABS trabado aplicando una tabla (Cargas.cs) no contesta nada mas.
        ModeloFalsoDeCargas.EsperarSiTrabado();
        return Simulador.Unidades;
    }

    int cSapModel.SetPresentUnits(eUnits Units)
    {
        ModeloFalsoDeCargas.EsperarSiTrabado();
        Simulador.Unidades = Units;
        return 0;
    }

    int cSapModel.GetProgramInfo(ref string ProgramName, ref string ProgramVersion, ref string ProgramLevel)
    {
        ProgramName = NombreDelPrograma;
        ProgramVersion = VersionDelPrograma;
        ProgramLevel = "Ultimate";
        return 0;
    }
}

public class wStory : cStory
{
    int cStory.GetStories_2(ref double BaseElevation, ref int NumberStories, ref string[] StoryNames, ref double[] StoryElevations, ref double[] StoryHeights,
        ref bool[] IsMasterStory, ref string[] SimilarToStory, ref bool[] SpliceAbove, ref double[] SpliceHeight, ref int[] color) =>
        ObjetosDeResultados.Pisos(ref BaseElevation, ref NumberStories, ref StoryNames, ref StoryElevations, ref StoryHeights, ref IsMasterStory, ref SimilarToStory,
            ref SpliceAbove, ref SpliceHeight, ref color);

    int cStory.GetStories(ref int NumberStories, ref string[] StoryNames, ref double[] StoryElevations, ref double[] StoryHeights, ref bool[] IsMasterStory,
        ref string[] SimilarToStory, ref bool[] SpliceAbove, ref double[] SpliceHeight)
    {
        // Como ETABS: la base va primero (elevacion 0, altura 0) y luego los pisos de abajo hacia arriba;
        // los arreglos traen un renglon mas que NumberStories, que no cuenta la base (la documentacion de
        // la API lo dice de SetStories, «This array has length (Number of stories + 1)»). Asi lo suponen
        // las macros de Rev. Muros.Mampo (M1 a M5 recorren de 0 a NumberStories); las demas recorren
        // hasta UBound y no dependen de esto. Las elevaciones (guardadas en m) salen en las unidades
        // actuales, como todo lo demas (M3 pide kgf-cm y M6 kgf-m).
        var pisos = new List<(string Nombre, double Elevacion, double Altura)> { ("Base", 0, 0) };
        pisos.AddRange(Simulador.Pisos);
        var l = 100 * ModeloFalsoDeFuerzas.L;
        NumberStories = pisos.Count - 1;
        StoryNames = pisos.Select(p => p.Nombre).ToArray();
        StoryElevations = pisos.Select(p => p.Elevacion * l).ToArray();
        StoryHeights = pisos.Select(p => p.Altura * l).ToArray();
        IsMasterStory = pisos.Select(_ => true).ToArray();
        SimilarToStory = pisos.Select(_ => "None").ToArray();
        SpliceAbove = pisos.Select(_ => false).ToArray();
        SpliceHeight = pisos.Select(_ => 0.0).ToArray();
        return 0;
    }
}

public class wFunction : cFunction
{
    private readonly wFunctionRS _rs = new();

    cFunctionRS cFunction.FuncRS => _rs;

    int cFunction.GetValues(string Name, ref int NumberItems, ref double[] MyTime, ref double[] Value)
    {
        if (!Simulador.Funciones.TryGetValue(Name, out var f))
        {
            return 1;
        }

        NumberItems = f.Puntos.Count;
        MyTime = f.Puntos.Select(p => p.T).ToArray();
        Value = f.Puntos.Select(p => p.V).ToArray();
        return 0;
    }
}

public class wFunctionRS : cFunctionRS
{
    int cFunctionRS.SetNTC2018(string Name, int ParamsOption, double Latitude, double Longitude, int Island, int LimitState, int UsageClass,
        double NomLife, double PeakAccel, double F0, double Tcs, int SpecType, int SoilType, int Topography, double hRatio,
        double Damping, double q) => 0;
}

public class wDatabaseTables : cDatabaseTables
{
    int cDatabaseTables.GetTableForDisplayArray(string TableKey, ref string[] FieldKeyList, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData)
    {
        // Las tablas de resultados modales (libro MODOS DE VIBRACION): ver ModeloFalsoDeFuerzas.TablaModal.
        if (ModeloFalsoDeFuerzas.TablaModal(TableKey) is { } modal)
        {
            FieldsKeysIncluded = modal.Campos;
            TableData = modal.Datos;
            NumberRecords = modal.Datos.Length / modal.Campos.Length;
            TableVersion = 1;
            return 0;
        }

        // Ronda 27: los Shell Uniform Load Sets y sus asignaciones para las losas (Cargas.cs), si la prueba los encendio.
        if (ModeloFalsoDeCargas.ParaMostrar(TableKey) is { } cargas)
        {
            FieldsKeysIncluded = cargas.Campos;
            TableData = cargas.Datos;
            NumberRecords = cargas.Datos.Length / cargas.Campos.Length;
            TableVersion = 1;
            return 0;
        }

        // Las del libro de sismo (Sismo.cs), si el inventario las encendio.
        if (ModeloFalsoSismico.Tabla(TableKey) is { } sismica)
        {
            FieldsKeysIncluded = sismica.Campos;
            TableData = sismica.Datos;
            NumberRecords = sismica.Datos.Length / sismica.Campos.Length;
            TableVersion = 1;
            return 0;
        }

        if (TableKey != "Mass Summary by Story")
        {
            return 1;
        }

        // Como ETABS: de arriba hacia abajo, con los numeros como texto (y en las unidades del modelo).
        FieldsKeysIncluded = new[] { "Story", "UX", "UY", "UZ" };
        var datos = new List<string>();

        foreach (var (nombre, _, _) in Enumerable.Reverse(Simulador.Pisos))
        {
            var m = Simulador.Masas.TryGetValue(nombre, out var x) ? x : 0;
            datos.AddRange(new[] { nombre, m.ToString("R", System.Globalization.CultureInfo.InvariantCulture), m.ToString("R", System.Globalization.CultureInfo.InvariantCulture), "0" });
        }

        TableData = datos.ToArray();
        NumberRecords = datos.Count / 4;
        TableVersion = 1;
        return 0;
    }

    int cDatabaseTables.GetAvailableTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType)
    {
        // Las que tiene un modelo analizado, con su nombre de ETABS (la clave y el nombre son el mismo texto).
        TableKey = new[] { "Mass Summary by Story", ModeloFalsoDeFuerzas.TablaDeMasas, ModeloFalsoDeFuerzas.TablaDeDesplazamientos, "Story Definitions", Simulador.NombreDeLaTabla }
            .Concat(ModeloFalsoDeCargas.Tablas).Concat(ModeloFalsoSismico.Activo ? ModeloFalsoSismico.Tablas : Array.Empty<string>()).Distinct().ToArray();
        TableName = TableKey.ToArray();
        ImportType = TableKey.Select(t => ModeloFalsoDeCargas.Tablas.Contains(t) ? 2 : 0).ToArray();
        NumberTables = TableKey.Length;
        return 0;
    }

    int cDatabaseTables.SetLoadCasesSelectedForDisplay(ref string[] LoadCaseList)
    {
        Simulador.CasosParaMostrar = (LoadCaseList ?? Array.Empty<string>()).ToList();
        return 0;
    }

    int cDatabaseTables.SetLoadCombinationsSelectedForDisplay(ref string[] LoadComboList)
    {
        Simulador.CombinacionesParaMostrar = (LoadComboList ?? Array.Empty<string>()).ToList();
        return 0;
    }

    private string[]? _campos;
    private string[]? _datos;
    private int _renglones;

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

    int cDatabaseTables.GetAllTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType, ref bool[] IsEmpty)
    {
        TableKey = new[] { "Load Case Definitions - Response Spectrum", Simulador.NombreDeLaTabla, "Story Definitions" };
        TableName = TableKey.ToArray();
        ImportType = new[] { 2, 2, 2 };
        IsEmpty = new[] { false, Simulador.Funciones.Count == 0, false };
        NumberTables = TableKey.Length;
        return 0;
    }

    int cDatabaseTables.GetAllFieldsInTable(string TableKey, ref int TableVersion, ref int NumberFields, ref string[] FieldKey,
        ref string[] FieldName, ref string[] Description, ref string[] UnitsString, ref bool[] IsImportable)
    {
        // Los Load Sets de las losas (Cargas.cs).
        if (ModeloFalsoDeCargas.EsSuya(TableKey))
        {
            return ModeloFalsoDeCargas.CamposDeLaTabla(ref TableVersion, ref NumberFields, ref FieldKey, ref FieldName, ref Description, ref UnitsString, ref IsImportable);
        }

        if (TableKey != Simulador.NombreDeLaTabla)
        {
            return 1;
        }

        TableVersion = 1;
        FieldKey = Simulador.Campos.ToArray();
        FieldName = FieldKey.ToArray();
        Description = new string[FieldKey.Length];
        UnitsString = new string[FieldKey.Length];
        IsImportable = FieldKey.Select(_ => true).ToArray();
        NumberFields = FieldKey.Length;
        return 0;
    }

    int cDatabaseTables.GetTableForEditingArray(string TableKey, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData)
    {
        if (ModeloFalsoDeCargas.EsSuya(TableKey))
        {
            return ModeloFalsoDeCargas.Leer(ref TableVersion, ref FieldsKeysIncluded, ref NumberRecords, ref TableData);
        }

        if (TableKey != Simulador.NombreDeLaTabla)
        {
            return 1;
        }

        var datos = new List<string>();
        var n = 0;

        foreach (var (nombre, (amort, puntos)) in Simulador.Funciones)
        {
            for (var k = 0; k < puntos.Count; k++)
            {
                // Una «version» que pide el amortiguamiento en cada renglon tambien lo escribe asi.
                datos.AddRange(new[]
                {
                    nombre, puntos[k].T.ToString(Inv), puntos[k].V.ToString(Inv),
                    k == 0 || Simulador.ExigirAmortiguamientoEnCadaRenglon ? amort.ToString(Inv) : string.Empty,
                    k == 0 ? "{" + nombre + "}" : string.Empty,
                });
                n++;
            }
        }

        TableVersion = 1;
        FieldsKeysIncluded = Simulador.Campos.ToArray();
        NumberRecords = n;
        TableData = datos.ToArray();
        Simulador.Editando = true;
        return 0;
    }

    int cDatabaseTables.SetTableForEditingArray(string TableKey, ref int TableVersion, ref string[] FieldsKeysIncluded, int NumberRecords,
        ref string[] TableData)
    {
        if (ModeloFalsoDeCargas.EsSuya(TableKey))
        {
            return ModeloFalsoDeCargas.Escribir(ref TableVersion, ref FieldsKeysIncluded, NumberRecords, ref TableData);
        }

        if (TableKey != Simulador.NombreDeLaTabla || FieldsKeysIncluded is null || TableData is null
            || TableData.Length != NumberRecords * FieldsKeysIncluded.Length)
        {
            return 1;
        }

        _campos = FieldsKeysIncluded.ToArray();
        _datos = TableData.ToArray();
        _renglones = NumberRecords;
        Simulador.Editando = true;
        return 0;
    }

    int cDatabaseTables.ApplyEditedTables(bool FillImportLog, ref int NumFatalErrors, ref int NumErrorMsgs, ref int NumWarnMsgs,
        ref int NumInfoMsgs, ref string ImportLog)
    {
        if (ModeloFalsoDeCargas.Pendiente && _campos is null)
        {
            return ModeloFalsoDeCargas.Aplicar(ref NumFatalErrors, ref NumErrorMsgs, ref NumWarnMsgs, ref NumInfoMsgs, ref ImportLog);
        }

        if (_campos is null || _datos is null)
        {
            NumFatalErrors = 1;
            ImportLog = "No hay tablas editadas.";
            return 1;
        }

        if (Simulador.Bloqueado)
        {
            NumFatalErrors = 1;
            ImportLog = "The model is locked. Unlock the model to apply the edited tables.";
            return 0;
        }

        int Col(string c) => Array.IndexOf(_campos, c);
        var (cn, cp, cv, ca) = (Col("Name"), Col("Period"), Col("Value"), Col("DampRatio"));
        var nuevas = new Dictionary<string, (double, List<(double, double)>)>(StringComparer.OrdinalIgnoreCase);
        var actual = string.Empty;
        var nc = _campos.Length;

        for (var r = 0; r < _renglones; r++)
        {
            string D(int c) => c < 0 ? string.Empty : _datos[r * nc + c];
            var nombre = D(cn).Trim();

            if (nombre.Length > 0)
            {
                actual = nombre;
            }

            if (actual.Length == 0 || !double.TryParse(D(cp), System.Globalization.NumberStyles.Float, Inv, out var t)
                || !double.TryParse(D(cv), System.Globalization.NumberStyles.Float, Inv, out var v))
            {
                NumErrorMsgs++;
                ImportLog += $"Renglon {r + 1}: datos invalidos. ";
                continue;
            }

            var esNueva = !nuevas.ContainsKey(actual);
            var amortTexto = D(ca);

            if (Simulador.ExigirAmortiguamientoEnCadaRenglon && amortTexto.Length == 0)
            {
                NumErrorMsgs++;
                ImportLog += $"Renglon {r + 1}: DampRatio is required. ";
                continue;
            }

            if (esNueva)
            {
                var amort = double.TryParse(amortTexto, System.Globalization.NumberStyles.Float, Inv, out var a) ? a : 0.05;
                nuevas[actual] = (amort, new List<(double, double)>());
            }

            var puntos = nuevas[actual].Item2;

            if (puntos.Count > 0 && t <= puntos[^1].Item1)
            {
                NumErrorMsgs++;
                ImportLog += $"Renglon {r + 1}: el periodo debe crecer. ";
                continue;
            }

            puntos.Add((t, v));
        }

        if (NumErrorMsgs > 0)
        {
            return 0;
        }

        // El modelo queda con lo que trae la tabla.
        Simulador.Funciones.Clear();

        foreach (var (n, (a, p)) in nuevas)
        {
            Simulador.Funciones[n] = (a, p);
        }

        _campos = null;
        _datos = null;
        Simulador.Editando = false;
        Simulador.Aplicadas++;
        return 0;
    }

    int cDatabaseTables.CancelTableEditing()
    {
        ModeloFalsoDeCargas.Cancelar();
        _campos = null;
        _datos = null;
        Simulador.Editando = false;
        return 0;
    }
}
