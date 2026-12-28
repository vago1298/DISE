namespace ETABSv1;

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
}

public interface cOAPI
{
    cSapModel SapModel { get; }
}

public interface cSapModel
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
}

/// <summary>Lo que tiene el «modelo» de prueba y como se comporta.</summary>
public static class Simulador
{
    public const string Tabla = "Functions - Response Spectrum - User Defined";

    public static readonly string[] Campos = { "Name", "Period", "Value", "DampRatio", "GUID" };

    public static bool Bloqueado { get; set; }

    /// <summary>
    /// ETABS cerrado: el Helper se crea (la libreria esta instalada) pero GetObject no encuentra un
    /// ETABS abierto y falla, como en Windows sin ETABS corriendo.
    /// </summary>
    public static bool Cerrado { get; set; }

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

    public static void Reiniciar()
    {
        Bloqueado = false;
        Cerrado = false;
        ExigirAmortiguamientoEnCadaRenglon = false;
        NombreDeLaTabla = Tabla;
        Funciones.Clear();
        Pisos.Clear();
        Masas.Clear();
        Unidades = eUnits.kN_m_C;
        Editando = false;
        Aplicadas = 0;
    }
}

public class Helper : cHelper
{
    cOAPI cHelper.GetObject(string typeName) =>
        typeName == "CSI.ETABS.API.ETABSObject" && !Simulador.Cerrado ? new wOAPI() : throw new InvalidOperationException("No hay " + typeName);
}

public class wOAPI : cOAPI
{
    private readonly wSapModel _modelo = new();

    cSapModel cOAPI.SapModel => _modelo;
}

public class wSapModel : cSapModel
{
    private readonly wFunction _func = new();
    private readonly wDatabaseTables _tablas = new();
    private readonly wStory _pisos = new();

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

    string cSapModel.GetModelFilename(bool IncludePath) => IncludePath ? @"C:\Modelos\Prueba espectros.EDB" : "Prueba espectros.EDB";

    bool cSapModel.GetModelIsLocked() => Simulador.Bloqueado;

    int cSapModel.SetModelIsLocked(bool Lockit)
    {
        Simulador.Bloqueado = Lockit;
        return 0;
    }

    eUnits cSapModel.GetPresentUnits() => Simulador.Unidades;

    int cSapModel.SetPresentUnits(eUnits Units)
    {
        Simulador.Unidades = Units;
        return 0;
    }

    int cSapModel.GetProgramInfo(ref string ProgramName, ref string ProgramVersion, ref string ProgramLevel)
    {
        ProgramName = "ETABS (prueba)";
        ProgramVersion = "21.0.0";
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
        // Como ETABS: la base va primero (elevacion 0, altura 0) y luego los pisos de abajo hacia arriba.
        var pisos = new List<(string Nombre, double Elevacion, double Altura)> { ("Base", 0, 0) };
        pisos.AddRange(Simulador.Pisos);
        NumberStories = pisos.Count;
        StoryNames = pisos.Select(p => p.Nombre).ToArray();
        StoryElevations = pisos.Select(p => p.Elevacion).ToArray();
        StoryHeights = pisos.Select(p => p.Altura).ToArray();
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
        _campos = null;
        _datos = null;
        Simulador.Editando = false;
        return 0;
    }
}
