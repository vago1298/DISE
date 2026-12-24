using System.Reflection;
using System.Runtime.InteropServices;

namespace CadLink.Etabs;

// ============================================================================
//  ETABS Y SAP2000 PARA LAS MACROS QUE CORRE CADLINK
//
//  Las macros de los libros piden la API como en VBA:
//      Set myHelper = New ETABSv1.Helper                          ' o CreateObject("ETABSv1.Helper")
//      Set myETABSObject = myHelper.GetObject("CSI.ETABS.API.ETABSObject")
//      Set obj = GetObject(, "CSI.ETABS.API.ETABSObject")         ' el ETABS abierto, sin Helper
//      Dim mySapModel As ETABSv1.cSapModel                        ' el tipo dice por que interfaz hablarle
//  y SAP2000 igual con SAP2000v1 y «CSI.SAP2000.API.SapObject».
//
//  Aqui se resuelve cada cosa con las librerias de CSI que ya carga CadLink (EtabsAssembly: la
//  ETABSv1.dll del ETABS que esta corriendo; la SAP2000v1.dll de SAP2000). Las dos pueden estar
//  cargadas a la vez: hay macros del libro de sismo que hablan con ETABS y otras con SAP2000.
//  CadLink.Memorias no conoce esta libreria (es net8.0 y esta es de Windows): CadLink.App le
//  pasa estas funciones al interprete.
// ============================================================================

public static class ObjetosCsi
{
    private static Assembly? _etabs;
    private static Assembly? _sap;

    [DllImport("ole32.dll", PreserveSig = false)]
    private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid lpclsid);

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid rclsid, IntPtr pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

    /// <summary>Lo que se hizo (para el diagnostico de una macro que no conecta).</summary>
    public static List<string> Bitacora { get; } = new();

    /// <summary>La libreria de ETABS (ETABSv1) o de SAP2000 (SAP2000v1), cargada la primera vez que se pide.</summary>
    public static Assembly? Libreria(bool sap)
    {
        if (sap ? _sap is not null : _etabs is not null)
        {
            return sap ? _sap : _etabs;
        }

        var antes = EtabsAssembly.ParaSap2000;

        try
        {
            EtabsAssembly.ParaSap2000 = sap;
            var asm = EtabsAssembly.Cargar();

            if (sap)
            {
                _sap = asm;
            }
            else
            {
                _etabs = asm;
            }

            Bitacora.Add(asm is null ? $"No se encontró la librería de {(sap ? "SAP2000" : "ETABS")}." : $"Librería de {(sap ? "SAP2000" : "ETABS")}: {EtabsAssembly.RutaCargada}");
            return asm;
        }
        finally
        {
            EtabsAssembly.ParaSap2000 = antes;

            // Que la lectura de modelos de CadLink siga con la libreria que tenia.
            EtabsAssembly.Cargar();
        }
    }

    private static bool EsDeSap(string nombre) =>
        nombre.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase) || nombre.Contains(".SAP2000.", StringComparison.OrdinalIgnoreCase);

    /// <summary>Un tipo de la API por su nombre de VBA («ETABSv1.cSapModel», «SAP2000v1.eUnits», «cSapModel»).</summary>
    public static Type? Tipo(string nombre)
    {
        var sap = EsDeSap(nombre);

        if (!sap && !nombre.StartsWith("ETABSv1.", StringComparison.OrdinalIgnoreCase) && nombre.Contains('.'))
        {
            return null;
        }

        var asm = Libreria(sap);

        if (asm is null)
        {
            return null;
        }

        var t = asm.GetType(nombre, throwOnError: false, ignoreCase: true);

        if (t is not null)
        {
            return t;
        }

        var corto = nombre[(nombre.LastIndexOf('.') + 1)..];

        try
        {
            return asm.GetExportedTypes().FirstOrDefault(x => string.Equals(x.Name, corto, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// New ETABSv1.Helper / CreateObject("ETABSv1.Helper"): el Helper de la libreria (con su
    /// interfaz cHelper). Null si no es de CSI o no esta instalado.
    /// </summary>
    public static object? Crear(string clase, out Type? interfaz)
    {
        interfaz = null;
        var c = clase.Trim();
        var esHelper = c.EndsWith(".Helper", StringComparison.OrdinalIgnoreCase) || c.Equals("Helper", StringComparison.OrdinalIgnoreCase);

        if (!esHelper || !(c.StartsWith("ETABS", StringComparison.OrdinalIgnoreCase) || c.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase)
                           || c.StartsWith("CSI.", StringComparison.OrdinalIgnoreCase) || c.Equals("Helper", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var sap = EsDeSap(c);
        var asm = Libreria(sap);

        if (asm is null)
        {
            return null;
        }

        var prefijo = sap ? "SAP2000v1" : "ETABSv1";
        var tipo = asm.GetType(prefijo + ".Helper", false) ?? Tipo(prefijo + ".Helper");

        if (tipo is null || tipo.IsInterface || tipo.IsAbstract)
        {
            Bitacora.Add($"La librería no trae {prefijo}.Helper.");
            return null;
        }

        try
        {
            var h = Activator.CreateInstance(tipo);
            interfaz = Tipo(prefijo + ".cHelper") ?? tipo.GetInterfaces().FirstOrDefault(i => i.Name == "cHelper");
            Bitacora.Add($"{prefijo}.Helper creado.");
            return h;
        }
        catch (Exception ex) when (ex is TargetInvocationException or MissingMethodException or COMException or TypeLoadException)
        {
            Bitacora.Add($"No se pudo crear {prefijo}.Helper: {ex.GetBaseException().Message}");
            return null;
        }
    }

    /// <summary>
    /// GetObject(, "CSI.ETABS.API.ETABSObject"): el ETABS (o SAP2000) que esta abierto, con su
    /// interfaz cOAPI. Null si no hay ninguno abierto.
    /// </summary>
    public static object? Obtener(string? ruta, string? clase, out Type? interfaz)
    {
        interfaz = null;

        if (string.IsNullOrWhiteSpace(clase))
        {
            return null;
        }

        var c = clase.Trim();

        if (!c.StartsWith("CSI.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var sap = EsDeSap(c);

        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            CLSIDFromProgID(c, out var clsid);
            GetActiveObject(ref clsid, IntPtr.Zero, out var obj);
            interfaz = Tipo((sap ? "SAP2000v1" : "ETABSv1") + ".cOAPI");
            Bitacora.Add($"GetObject(, \"{c}\"): encontrado.");
            return obj;
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or EntryPointNotFoundException or DllNotFoundException)
        {
            Bitacora.Add($"GetObject(, \"{c}\"): no hay uno abierto ({ex.Message}).");
            return null;
        }
    }

    /// <summary>Las interfaces de las librerias cargadas que declaran un miembro.</summary>
    public static IEnumerable<Type> QuienDeclara(string miembro)
    {
        foreach (var asm in new[] { _etabs, _sap })
        {
            if (asm is null)
            {
                continue;
            }

            Type[] tipos;

            try
            {
                tipos = asm.GetExportedTypes();
            }
            catch (Exception ex) when (ex is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException)
            {
                continue;
            }

            foreach (var t in tipos.Where(t => t.IsInterface))
            {
                MemberInfo[] ms;

                try
                {
                    ms = t.GetMember(miembro, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                }
                catch (Exception ex) when (ex is NotSupportedException or TypeLoadException)
                {
                    continue;
                }

                if (ms.Length > 0)
                {
                    yield return t;
                }
            }
        }
    }
}
