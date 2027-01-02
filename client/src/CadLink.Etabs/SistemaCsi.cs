using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CadLink.Etabs;

// ============================================================================
//  LO QUE LA CONEXIÓN CON ETABS Y SAP2000 SOLO PUEDE PREGUNTARLE A WINDOWS
//
//  La secuencia de conexión (EtabsConnection.Conectar, la de STRUCTURAL DESIGN) necesita cosas que
//  no son de la API de CSI sino del sistema: el objeto que el programa registró en la ROT
//  (GetActiveObject), sus procesos con la línea de comandos con que se abrieron (de ahí sale el
//  .EDB o el .SDB cuando el usuario abrió el modelo con doble clic), dónde está instalado (el
//  registro de Windows y las carpetas de siempre), el Helper registrado por COM y si está el archivo
//  de una librería de la API (así la prueba quita la de un modo sin borrarla). Todo eso vive
//  aquí, en métodos virtuales: la prueba (tools/prueba-macros-etabs) los reemplaza para recorrer la
//  secuencia entera en Linux con el ETABS de prueba, y en la PC del usuario se usan estos.
//
//  Aquí van también las vías de la secuencia (ViaCsi) y lo que se le pregunta al usuario antes del
//  último recurso (AperturaPropuesta, con el texto del cuadro que muestra la App).
// ============================================================================

/// <summary>Un proceso del programa que está corriendo: su pid y, si se deja leer, su ejecutable.</summary>
public sealed record ProcesoCsi(int Pid, string? Ejecutable);

/// <summary>
/// Lo que la conexión le pregunta a Windows. Cada método es virtual para que la prueba lo reemplace;
/// fuera de Windows no encuentran nada (y no fallan).
/// </summary>
public class SistemaCsi
{
    [DllImport("ole32.dll", PreserveSig = false)]
    private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid lpclsid);

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid rclsid, IntPtr pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

    /// <summary>
    /// GetActiveObject(ProgID): el objeto que el programa registró en la tabla de objetos activos
    /// (ROT), lo mismo que da <c>GetObject(, "CSI.ETABS.API.ETABSObject")</c> en VBA. Null fuera de
    /// Windows; si no hay ninguno, la excepción de COM (MK_E_UNAVAILABLE), que va a la bitácora.
    /// </summary>
    public virtual object? ObjetoActivo(string progId)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        CLSIDFromProgID(progId, out var clsid);
        GetActiveObject(ref clsid, IntPtr.Zero, out var obj);
        return obj;
    }

    /// <summary>Los procesos del programa que están corriendo (ver EtabsConnection.ProcesosEtabs).</summary>
    public virtual IReadOnlyList<ProcesoCsi> Procesos(EtabsConnection.ProgramaCsi programa) => EtabsConnection.ProcesosEtabs(programa);

    /// <summary>
    /// La línea de comandos de cada proceso, por WMI (Win32_Process.CommandLine), con PowerShell como
    /// STRUCTURAL DESIGN (detectar_modelo_abierto_en_windows): .NET no la da sin un paquete. Falta la
    /// de los procesos que Windows no deja leer, que es justo el caso de ETABS como administrador y
    /// CadLink no (o al revés).
    /// </summary>
    public virtual IReadOnlyDictionary<int, string> LineasDeComandos(IReadOnlyList<int> pids)
    {
        var lineas = new Dictionary<int, string>();

        if (!OperatingSystem.IsWindows() || pids.Count == 0)
        {
            return lineas;
        }

        // Solo números en el filtro, y el guion codificado en base 64 (UTF-16), para que nada del
        // texto se pueda leer como otra orden y las comillas no pasen por la línea de comandos.
        var filtro = string.Join(" OR ", pids.Select(p => "ProcessId=" + p.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var guion = "[Console]::OutputEncoding = [Text.Encoding]::UTF8; " +
                    $"Get-CimInstance Win32_Process -Filter '{filtro}' | ForEach-Object {{ [string]$_.ProcessId + [char]9 + $_.CommandLine }}";
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-NonInteractive");
        info.ArgumentList.Add("-EncodedCommand");
        info.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(guion)));

        try
        {
            using var p = Process.Start(info);

            if (p is null)
            {
                return lineas;
            }

            var salida = p.StandardOutput.ReadToEndAsync();

            // Ocho segundos (STRUCTURAL DESIGN da cinco, pero PowerShell tarda en arrancar en una PC
            // lenta): si no contesta, se sigue sin el dato.
            if (!p.WaitForExit(8000))
            {
                try
                {
                    p.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // Ya terminó.
                }

                return lineas;
            }

            foreach (var renglon in salida.Result.Split('\n'))
            {
                var tab = renglon.IndexOf('\t');

                if (tab > 0 && int.TryParse(renglon[..tab].Trim(), out var pid) && renglon[(tab + 1)..].Trim() is { Length: > 0 } linea)
                {
                    lineas[pid] = linea;
                }
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or AggregateException)
        {
            // Sin PowerShell (o sin permiso para correrlo) solo se pierde este dato.
        }

        return lineas;
    }

    /// <summary>
    /// Dónde puede estar instalado el programa, del más confiable al menos: la ruta con que COM
    /// arranca el objeto de la API (el ProgID en el registro), las entradas de «Agregar o quitar
    /// programas» y las carpetas de siempre (ETABS 23 a 18, SAP2000 26 a 21). Solo las que existen.
    /// </summary>
    public virtual IEnumerable<string> Instalaciones(EtabsConnection.ProgramaCsi programa)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Array.Empty<string>();
        }

        var sap = programa == EtabsConnection.ProgramaCsi.Sap2000;
        var exe = sap ? "SAP2000.exe" : "ETABS.exe";
        var nombre = sap ? "SAP2000" : "ETABS";
        var lista = new List<string>();

        void Agregar(string? ruta)
        {
            if (!string.IsNullOrWhiteSpace(ruta))
            {
                var r = ruta.Trim().Trim('"');

                if (File.Exists(r) && !lista.Contains(r, StringComparer.OrdinalIgnoreCase))
                {
                    lista.Add(r);
                }
            }
        }

        // 1) El servidor de COM del ProgID: lo registra RegisterETABS.exe (o RegisterSAP2000.exe) y es
        //    con el que CreateObjectProgID arrancaría el programa.
        try
        {
            using var clsid = Registry.ClassesRoot.OpenSubKey((sap ? "CSI.SAP2000.API.SapObject" : "CSI.ETABS.API.ETABSObject") + @"\CLSID");

            if (clsid?.GetValue(null) is string id)
            {
                using var servidor = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id}\LocalServer32");
                Agregar(ExeDeLaOrden(servidor?.GetValue(null) as string));
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // Sin permiso para leer esa rama, se sigue con las demás.
        }

        // 2) «Agregar o quitar programas»: el nombre empieza con el del programa y dice dónde se instaló.
        foreach (var rama in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
        {
            try
            {
                using var raiz = Registry.LocalMachine.OpenSubKey(rama);

                foreach (var sub in (raiz?.GetSubKeyNames() ?? Array.Empty<string>()).OrderByDescending(s => s, StringComparer.OrdinalIgnoreCase))
                {
                    using var k = raiz!.OpenSubKey(sub);

                    if (k?.GetValue("DisplayName") is string dn && dn.TrimStart().StartsWith(nombre, StringComparison.OrdinalIgnoreCase)
                        && k.GetValue("InstallLocation") is string lugar && lugar.Length > 0)
                    {
                        Agregar(Path.Combine(lugar.Trim().Trim('"'), exe));
                    }
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                // Igual que arriba.
            }
        }

        // 3) Las carpetas de siempre, de la versión más nueva a la más vieja.
        foreach (var pf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            var csi = Path.Combine(Environment.GetFolderPath(pf), "Computers and Structures");

            foreach (var v in sap ? Enumerable.Range(21, 6).Reverse() : Enumerable.Range(18, 6).Reverse())
            {
                Agregar(Path.Combine(csi, $"{nombre} {v}", exe));
            }

            try
            {
                if (Directory.Exists(csi))
                {
                    foreach (var d in Directory.GetDirectories(csi).Where(d => Path.GetFileName(d).StartsWith(nombre, StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                    {
                        Agregar(Path.Combine(d, exe));
                    }
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // Una carpeta que no se deja listar no aporta.
            }
        }

        return lista;
    }

    /// <summary>
    /// Si existe el archivo de una librería de la API (ETABSv1.dll, SAP2000v1.dll o CSiAPIv1.dll): es
    /// File.Exists. La prueba lo reemplaza para «quitar» la librería de un modo sin borrarla y ver que
    /// CadLink se conecta con la del otro y lo dice.
    /// </summary>
    public virtual bool ExisteArchivo(string ruta) => File.Exists(ruta);

    /// <summary>
    /// CreateObject("ETABSv1.Helper") por COM: el Helper registrado con ese ProgID, por si la
    /// librería no da el suyo. Null si no está registrado (o fuera de Windows).
    /// </summary>
    public virtual object? HelperRegistrado(string progId)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var tipo = Type.GetTypeFromProgID(progId, throwOnError: false);
        return tipo is null ? null : Activator.CreateInstance(tipo);
    }

    /// <summary>ETABS o SAP2000, para los mensajes.</summary>
    public static string NombreDe(EtabsConnection.ProgramaCsi programa) => programa == EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS";

    // ------------------------------------------------------------------------------------
    //  Leer la línea de comandos
    // ------------------------------------------------------------------------------------

    /// <summary>
    /// Los archivos con esa extensión (.EDB, .SDB) que aparecen en una línea de comandos: entre
    /// comillas o sueltos, tambien con espacios (C:\Mis modelos\Edificio.EDB). STRUCTURAL DESIGN
    /// partía por comillas y por espacios; aquí además se toma una ruta sin comillas que tenga
    /// espacios, desde su unidad (C:\) o su servidor (\\) hasta la extensión.
    /// </summary>
    public static List<string> ModelosEnLaLinea(string? linea, string extension)
    {
        var modelos = new List<string>();

        if (string.IsNullOrWhiteSpace(linea))
        {
            return modelos;
        }

        var ext = Regex.Escape(extension);

        foreach (Match m in Regex.Matches(linea, "\"([^\"]+)\""))
        {
            var r = m.Groups[1].Value.Trim();

            if (r.EndsWith(extension, StringComparison.OrdinalIgnoreCase) && !modelos.Contains(r, StringComparer.OrdinalIgnoreCase))
            {
                modelos.Add(r);
            }
        }

        // Sin comillas: desde la última unidad (C:\) o servidor (\\) antes de la extensión, para no
        // tomar con el modelo la ruta del ejecutable que va antes («C:\CSI\ETABS.exe C:\Mis modelos\A.edb»).
        foreach (Match m in Regex.Matches(linea, @"(?:[A-Za-z]:\\|\\\\)(?:(?![A-Za-z]:\\|\s\\\\)[^""])*?" + ext + @"(?=\s|""|$)", RegexOptions.IgnoreCase))
        {
            var r = m.Value.Trim();

            if (!modelos.Contains(r, StringComparer.OrdinalIgnoreCase))
            {
                modelos.Add(r);
            }
        }

        return modelos;
    }

    /// <summary>El ejecutable de una orden de COM («"C:\...\ETABS.exe" /automation»).</summary>
    private static string? ExeDeLaOrden(string? orden)
    {
        if (string.IsNullOrWhiteSpace(orden))
        {
            return null;
        }

        var o = orden.Trim();

        if (o.StartsWith('"'))
        {
            var fin = o.IndexOf('"', 1);
            return fin > 1 ? o[1..fin] : null;
        }

        var exe = o.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? o[..(exe + 4)] : o;
    }
}

/// <summary>Por dónde se llega al programa (las vías de <see cref="EtabsConnection.Conectar"/>).</summary>
public enum ViaCsi
{
    /// <summary>1. El Helper de la librería de CSI: GetObject(ProgID).</summary>
    Helper,

    /// <summary>2. El objeto activo: GetActiveObject(ProgID), el GetObject(, ProgID) de VBA.</summary>
    ObjetoActivo,

    /// <summary>3. GetObjectProcess(ProgID, pid) con cada proceso del programa.</summary>
    PorProceso,
}

/// <summary>
/// Lo que se le pregunta al usuario antes del último recurso: abrir el modelo en otra ventana del
/// programa. <see cref="Texto"/> es el cuadro que muestra la App.
/// </summary>
public sealed record AperturaPropuesta(EtabsConnection.ProgramaCsi Programa, string Modelo, string? Ejecutable, bool ProgramaAbierto)
{
    /// <summary>ETABS o SAP2000.</summary>
    public string NombreDelPrograma => SistemaCsi.NombreDe(Programa);

    /// <summary>El texto del cuadro de Sí/No.</summary>
    public string Texto
    {
        get
        {
            var p = NombreDelPrograma;
            var inicio = ProgramaAbierto
                ? $"{p} está abierto con el modelo\n\n    {Modelo}\n\npero CadLink no se pudo enganchar a esa ventana (ni por el Helper de la API, ni como objeto activo, ni por su proceso).\n\n"
                : $"{p} no está abierto (o no se deja enganchar). El modelo pedido es\n\n    {Modelo}\n\n";
            return inicio +
                   $"CadLink puede abrir ese archivo en otra ventana de {p}, por la API, solo para leerlo:\n" +
                   $"  • tarda lo que {p} tarde en abrir el modelo y ocupa una licencia mientras esté abierta;\n" +
                   "  • se lee el modelo como está guardado en el disco: lo que no hayas guardado no se ve;\n" +
                   $"  • CadLink nunca guarda sobre tu archivo y cierra esa ventana sin guardar al cerrarse CadLink.\n" +
                   (Ejecutable is { Length: > 0 } e ? $"\nSe abre con: {e}\n" : string.Empty) +
                   $"\n¿Abrir el modelo en otra ventana de {p}?";
        }
    }
}
