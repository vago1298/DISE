using System.Globalization;

namespace SAP2000v1;

// ============================================================================
//  UN SAP2000 DE PRUEBA (ver SAP2000v1.csproj)
//
//  Las firmas son las de la API publica de SAP2000 (SAP2000v1, v20 en adelante): nombres de
//  interfaces, metodos, parametros, ByRef, opcionales y los numeros de las enumeraciones. Lo que
//  cambia respecto de ETABS y se prueba aqui:
//    - el ProgID de la aplicacion es «CSI.SAP2000.API.SapObject»;
//    - ApplicationStart trae unidades, visible y archivo, todos opcionales;
//    - las tablas de resultados se llaman igual pero sus campos no: «Modal Participating Mass
//      Ratios» trae OutputCase, StepType y StepNum (no Case ni Mode) y «Joint Displacements» trae
//      Joint, OutputCase, CaseType, StepType, StepNum, U1, U2, U3, R1, R2, R3 (no UniqueName ni Ux).
//  El modelo (nudos en metros, barras, areas, casos, modos y desplazamientos modales) lo pone la
//  prueba en SimuladorSap; las coordenadas salen en las unidades actuales, como en SAP2000.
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

public enum eLoadCaseType
{
    LinearStatic = 1,
    NonlinearStatic = 2,
    Modal = 3,
    ResponseSpectrum = 4,
    LinearHistory = 5,
    NonlinearHistory = 6,
    LinearDynamic = 7,
    NonlinearDynamic = 8,
    MovingLoad = 9,
    Buckling = 10,
    SteadyState = 11,
    PowerSpectralDensity = 12,
    LinearStaticMultiStep = 13,
    HyperStatic = 14,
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

    int ApplicationStart(eUnits Units = eUnits.kip_in_F, bool Visible = true, string FileName = "");

    int ApplicationExit(bool FileSave);
}

public partial interface cSapModel
{
    cFile File { get; }

    cLoadCases LoadCases { get; }

    cDatabaseTables DatabaseTables { get; }

    cPointObj PointObj { get; }

    cFrameObj FrameObj { get; }

    cAreaObj AreaObj { get; }

    string GetModelFilename(bool IncludePath = true);

    bool GetModelIsLocked();

    int SetModelIsLocked(bool LockIt);

    eUnits GetPresentUnits();

    int SetPresentUnits(eUnits Units);

    int GetProgramInfo(ref string ProgramName, ref string ProgramVersion, ref string ProgramLevel);
}

public interface cFile
{
    int OpenFile(string FileName);

    int Save(string FileName = "");
}

public partial interface cLoadCases
{
    int GetNameList(ref int NumberNames, ref string[] MyName, eLoadCaseType CaseType = 0);
}

public interface cDatabaseTables
{
    int GetAvailableTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType);

    int SetLoadCasesSelectedForDisplay(ref string[] LoadCaseList);

    int SetLoadCombinationsSelectedForDisplay(ref string[] LoadCombinationList);

    int GetTableForDisplayArray(string TableKey, ref string[] FieldKeyList, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData);
}

public partial interface cPointObj
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys = "Global");
}

public partial interface cFrameObj
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetPoints(string Name, ref string Point1, ref string Point2);
}

public partial interface cAreaObj
{
    int GetNameList(ref int NumberNames, ref string[] MyName);

    int GetPoints(string Name, ref int NumberPoints, ref string[] Point);
}

/// <summary>Lo que tiene el SAP2000 de prueba y como se comporta.</summary>
public static class SimuladorSap
{
    public const string ProgId = "CSI.SAP2000.API.SapObject";

    public const string TablaDeMasas = "Modal Participating Mass Ratios";

    public const string TablaDeDesplazamientos = "Joint Displacements";

    /// <summary>SAP2000 abierto con un modelo. Por omision, cerrado.</summary>
    public static bool Abierto { get; set; }

    /// <summary>SAP2000 abierto que no se deja enganchar por GetObject.</summary>
    public static bool GetObjectFalla { get; set; }

    /// <summary>Los pids por los que GetObjectProcess entrega la sesion del usuario.</summary>
    public static HashSet<int> ProcesosQueEntregan { get; } = new();

    public static string ModeloDeLaSesion { get; set; } = @"C:\Modelos\Edificio.sdb";

    public static eUnits Unidades { get; set; } = eUnits.kip_in_F;

    public static bool Bloqueado { get; set; } = true;

    public static List<string> Creadas { get; } = new();

    public static List<string> Guardados { get; } = new();

    public static List<bool> Salidas { get; } = new();

    public static List<string>? CasosParaMostrar { get; internal set; }

    /// <summary>Los nudos, en metros, en el orden en que se crearon.</summary>
    public static List<(string Nombre, double X, double Y, double Z)> Nudos { get; } = new();

    public static List<(string Nombre, string I, string J)> Barras { get; } = new();

    public static List<(string Nombre, string[] Nudos)> Areas { get; } = new();

    public static List<(string Nombre, eLoadCaseType Tipo)> Casos { get; } = new();

    /// <summary>Un modo: caso, numero, periodo y razones de masa participativa.</summary>
    public static List<(string Caso, int Numero, double Periodo, double UX, double UY, double UZ, double RX, double RY, double RZ)> Modos { get; } = new();

    /// <summary>El desplazamiento de un nudo en un modo (U1, U2, U3 en los ejes del nudo, que aqui son los globales).</summary>
    public static List<(string Caso, int Modo, string Nudo, double U1, double U2, double U3)> Desplazamientos { get; } = new();

    public static void Reiniciar()
    {
        Abierto = false;
        GetObjectFalla = false;
        ProcesosQueEntregan.Clear();
        ModeloDeLaSesion = @"C:\Modelos\Edificio.sdb";
        Unidades = eUnits.kip_in_F;
        Bloqueado = true;
        Creadas.Clear();
        Guardados.Clear();
        Salidas.Clear();
        CasosParaMostrar = null;
        Nudos.Clear();
        Barras.Clear();
        Areas.Clear();
        Casos.Clear();
        Modos.Clear();
        Desplazamientos.Clear();
    }

    /// <summary>Lo que vale un metro en la longitud de las unidades actuales.</summary>
    internal static double M => Unidades switch
    {
        eUnits.lb_in_F or eUnits.kip_in_F => 1 / 0.0254,
        eUnits.lb_ft_F or eUnits.kip_ft_F => 1 / 0.3048,
        eUnits.kN_mm_C or eUnits.kgf_mm_C or eUnits.N_mm_C or eUnits.Ton_mm_C => 1000.0,
        eUnits.kN_cm_C or eUnits.kgf_cm_C or eUnits.N_cm_C or eUnits.Ton_cm_C => 100.0,
        _ => 1.0
    };

    private static string N(double x) => x.ToString("R", CultureInfo.InvariantCulture);

    private static bool Pedido(string caso) => CasosParaMostrar is null || CasosParaMostrar.Contains(caso, StringComparer.OrdinalIgnoreCase);

    /// <summary>Las tablas de resultados modales como las da SAP2000 (sus campos, los numeros como texto).</summary>
    internal static (string[] Campos, string[] Datos)? Tabla(string clave)
    {
        var datos = new List<string>();

        if (clave == TablaDeMasas)
        {
            foreach (var g in Modos.Where(m => Pedido(m.Caso)).GroupBy(m => m.Caso))
            {
                double sx = 0, sy = 0, sz = 0, srx = 0, sry = 0, srz = 0;

                foreach (var m in g.OrderBy(m => m.Numero))
                {
                    (sx, sy, sz, srx, sry, srz) = (sx + m.UX, sy + m.UY, sz + m.UZ, srx + m.RX, sry + m.RY, srz + m.RZ);
                    datos.AddRange(new[] { m.Caso, "Mode", m.Numero.ToString(CultureInfo.InvariantCulture), N(m.Periodo), N(m.UX), N(m.UY), N(m.UZ),
                        N(sx), N(sy), N(sz), N(m.RX), N(m.RY), N(m.RZ), N(srx), N(sry), N(srz) });
                }
            }

            return (new[] { "OutputCase", "StepType", "StepNum", "Period", "UX", "UY", "UZ", "SumUX", "SumUY", "SumUZ", "RX", "RY", "RZ", "SumRX", "SumRY", "SumRZ" },
                datos.ToArray());
        }

        if (clave == TablaDeDesplazamientos)
        {
            foreach (var d in Desplazamientos.Where(d => Pedido(d.Caso)).OrderBy(d => d.Caso).ThenBy(d => d.Modo))
            {
                datos.AddRange(new[] { d.Nudo, d.Caso, "LinModal", "Mode", d.Modo.ToString(CultureInfo.InvariantCulture), N(d.U1), N(d.U2), N(d.U3), "0", "0", "0" });
            }

            return (new[] { "Joint", "OutputCase", "CaseType", "StepType", "StepNum", "U1", "U2", "U3", "R1", "R2", "R3" }, datos.ToArray());
        }

        return null;
    }
}

public class Helper : cHelper
{
    cOAPI cHelper.GetObject(string typeName)
    {
        if (typeName != SimuladorSap.ProgId || !SimuladorSap.Abierto)
        {
            throw new InvalidOperationException("No hay " + typeName);
        }

        return SimuladorSap.GetObjectFalla ? throw new System.Runtime.InteropServices.COMException("Operation unavailable", unchecked((int)0x800401E3)) : new wOAPI();
    }

    cOAPI cHelper.GetObjectProcess(string typeName, int pid) =>
        typeName == SimuladorSap.ProgId && SimuladorSap.Abierto && SimuladorSap.ProcesosQueEntregan.Contains(pid)
            ? new wOAPI()
            : throw new System.Runtime.InteropServices.COMException($"No hay {typeName} en el proceso {pid}", unchecked((int)0x800401E3));

    cOAPI cHelper.CreateObject(string fullPath)
    {
        SimuladorSap.Creadas.Add(fullPath);
        return new wOAPI(deLaApi: true);
    }

    cOAPI cHelper.CreateObjectProgID(string progID)
    {
        SimuladorSap.Creadas.Add(progID);
        return new wOAPI(deLaApi: true);
    }

    double cHelper.GetOAPIVersionNumber() => 1.0;
}

public class wOAPI : cOAPI
{
    private readonly wSapModel _modelo;

    public wOAPI()
        : this(deLaApi: false)
    {
    }

    public wOAPI(bool deLaApi)
    {
        _modelo = new wSapModel(deLaApi ? string.Empty : SimuladorSap.ModeloDeLaSesion);
    }

    cSapModel cOAPI.SapModel => _modelo.Cerrada ? throw new InvalidOperationException("Esta ventana de SAP2000 ya se cerró.") : _modelo;

    // Las unidades, visible y el archivo son de la ventana nueva; aqui todas las sesiones comparten el
    // modelo del simulador, asi que no se tocan.
    int cOAPI.ApplicationStart(eUnits Units, bool Visible, string FileName) => 0;

    int cOAPI.ApplicationExit(bool FileSave)
    {
        SimuladorSap.Salidas.Add(FileSave);
        _modelo.Cerrada = true;
        return 0;
    }
}

public partial class wSapModel : cSapModel
{
    private readonly wFile _file;
    private readonly wLoadCases _casos = new();
    private readonly wDatabaseTables _tablas = new();
    private readonly wPointObj _nudos = new();
    private readonly wFrameObj _barras = new();
    private readonly wAreaObj _areas = new();

    public wSapModel(string archivo)
    {
        Archivo = archivo;
        _file = new wFile(this);
    }

    internal string Archivo { get; set; }

    internal bool Cerrada { get; set; }

    cFile cSapModel.File => _file;

    cLoadCases cSapModel.LoadCases => _casos;

    cDatabaseTables cSapModel.DatabaseTables => _tablas;

    cPointObj cSapModel.PointObj => _nudos;

    cFrameObj cSapModel.FrameObj => _barras;

    cAreaObj cSapModel.AreaObj => _areas;

    string cSapModel.GetModelFilename(bool IncludePath) =>
        Cerrada ? throw new InvalidOperationException("Esta ventana de SAP2000 ya se cerró.")
        : IncludePath ? Archivo : Archivo[(Archivo.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];

    bool cSapModel.GetModelIsLocked() => SimuladorSap.Bloqueado;

    int cSapModel.SetModelIsLocked(bool LockIt)
    {
        SimuladorSap.Bloqueado = LockIt;
        return 0;
    }

    eUnits cSapModel.GetPresentUnits() => SimuladorSap.Unidades;

    int cSapModel.SetPresentUnits(eUnits Units)
    {
        SimuladorSap.Unidades = Units;
        return 0;
    }

    int cSapModel.GetProgramInfo(ref string ProgramName, ref string ProgramVersion, ref string ProgramLevel)
    {
        ProgramName = "SAP2000 (prueba)";
        ProgramVersion = "24.0.0";
        ProgramLevel = "Ultimate";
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
        if (!System.IO.File.Exists(FileName))
        {
            return 1;
        }

        _modelo.Archivo = FileName;
        return 0;
    }

    int cFile.Save(string FileName)
    {
        SimuladorSap.Guardados.Add(FileName);
        return 0;
    }
}

public partial class wLoadCases : cLoadCases
{
    int cLoadCases.GetNameList(ref int NumberNames, ref string[] MyName, eLoadCaseType CaseType)
    {
        MyName = SimuladorSap.Casos.Where(c => CaseType == 0 || c.Tipo == CaseType).Select(c => c.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }
}

public class wDatabaseTables : cDatabaseTables
{
    int cDatabaseTables.GetAvailableTables(ref int NumberTables, ref string[] TableKey, ref string[] TableName, ref int[] ImportType)
    {
        TableKey = new[] { "Analysis Messages", "Base Reactions", SimuladorSap.TablaDeDesplazamientos, "Modal Periods And Frequencies", SimuladorSap.TablaDeMasas };
        TableName = TableKey.ToArray();
        ImportType = TableKey.Select(_ => 0).ToArray();
        NumberTables = TableKey.Length;
        return 0;
    }

    int cDatabaseTables.SetLoadCasesSelectedForDisplay(ref string[] LoadCaseList)
    {
        SimuladorSap.CasosParaMostrar = (LoadCaseList ?? Array.Empty<string>()).ToList();
        return 0;
    }

    int cDatabaseTables.SetLoadCombinationsSelectedForDisplay(ref string[] LoadCombinationList) => 0;

    int cDatabaseTables.GetTableForDisplayArray(string TableKey, ref string[] FieldKeyList, string GroupName, ref int TableVersion, ref string[] FieldsKeysIncluded,
        ref int NumberRecords, ref string[] TableData)
    {
        if (SimuladorSap.Tabla(TableKey) is not { } t)
        {
            return 1;
        }

        FieldsKeysIncluded = t.Campos;
        TableData = t.Datos;
        NumberRecords = t.Datos.Length / t.Campos.Length;
        TableVersion = 1;
        return 0;
    }
}

public partial class wPointObj : cPointObj
{
    int cPointObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = SimuladorSap.Nudos.Select(n => n.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cPointObj.GetCoordCartesian(string Name, ref double X, ref double Y, ref double Z, string CSys)
    {
        var n = SimuladorSap.Nudos.FirstOrDefault(x => x.Nombre == Name);

        if (n.Nombre is null)
        {
            return 1;
        }

        var m = SimuladorSap.M;
        (X, Y, Z) = (n.X * m, n.Y * m, n.Z * m);
        return 0;
    }
}

public partial class wFrameObj : cFrameObj
{
    int cFrameObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = SimuladorSap.Barras.Select(b => b.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cFrameObj.GetPoints(string Name, ref string Point1, ref string Point2)
    {
        var b = SimuladorSap.Barras.FirstOrDefault(x => x.Nombre == Name);

        if (b.Nombre is null)
        {
            return 1;
        }

        (Point1, Point2) = (b.I, b.J);
        return 0;
    }
}

public partial class wAreaObj : cAreaObj
{
    int cAreaObj.GetNameList(ref int NumberNames, ref string[] MyName)
    {
        MyName = SimuladorSap.Areas.Select(a => a.Nombre).ToArray();
        NumberNames = MyName.Length;
        return 0;
    }

    int cAreaObj.GetPoints(string Name, ref int NumberPoints, ref string[] Point)
    {
        var a = SimuladorSap.Areas.FirstOrDefault(x => x.Nombre == Name);

        if (a.Nombre is null)
        {
            return 1;
        }

        Point = a.Nudos.ToArray();
        NumberPoints = Point.Length;
        return 0;
    }
}
