using System.Reflection;
using System.Text.Json;

namespace CadLink.Etabs;

// ============================================================================
//  EL MODO DE CONEXIÓN CON ETABS Y SAP2000: CON QUÉ LIBRERÍA DE LA API DE CSI
//
//  CadLink habla con ETABS y SAP2000 por la librería .NET de la API de CSI, cargada en tiempo de
//  ejecución (EtabsAssembly). Hay dos:
//    - la de cada programa: ETABSv1.dll (ETABS) y SAP2000v1.dll (SAP2000). Es la de siempre, la que
//      usan las macros de Excel con su referencia;
//    - la común de CSI para todos sus programas: CSiAPIv1.dll. CSI la ofrece para escribir un solo
//      programa que sirva con ETABS, SAP2000, SAFE y CSiBridge (desde ETABS 18 y SAP2000 21, según la
//      página de desarrolladores de CSI). Las notas de ETABS 22.0.0 y de SAP2000 26.0.0 dicen que desde
//      esas versiones ETABSv1.dll, SAP2000v1.dll y CSiAPIv1.dll apuntan a .NET Standard 2.0 (sirven
//      desde .NET Framework 4.6.1 a 4.8.1 y desde .NET Core 2 a .NET 8), y el ejemplo de complemento
//      .NET 8 de CSI usa la común, que está en la carpeta del programa (…\ETABS 22\).
//
//  El usuario usa ETABS 21 y pidió las dos, con un botón: «ETABS 21» (por omisión, exactamente lo de
//  antes) y «ETABS 22+» (CSiAPIv1.dll). La secuencia de conexión es la misma con las dos
//  (EtabsConnection.Conectar); solo cambia de qué archivo salen el Helper y las interfaces con que se
//  le habla al programa. Si la del modo no está o no conecta, CadLink prueba la otra y lo dice.
//
//  LO QUE NO SE PUDO CONFIRMAR de CSiAPIv1.dll sin tenerla (la documentación pública de CSI no lo
//  muestra): el espacio de nombres de sus tipos. Se espera «CSiAPIv1» (como ETABSv1 y SAP2000v1, y
//  como el módulo comtypes.gen.CSiAPIv1 que Python arma con su CSiAPIv1.tlb, según foros de
//  usuarios de la API), con Helper, cHelper, cOAPI y cSapModel; pero el
//  Helper se busca también por su interfaz cHelper (ClaseHelper) y los tipos que piden las macros
//  («ETABSv1.cSapModel») por su nombre corto, así que otro espacio de nombres no rompe nada.
// ============================================================================

/// <summary>Con qué librería de la API de CSI se conecta CadLink primero.</summary>
public enum ModoConexion
{
    /// <summary>
    /// «ETABS 21 o anterior», el de siempre y el que va por omisión: la librería de cada programa,
    /// ETABSv1.dll o SAP2000v1.dll.
    /// </summary>
    Etabs21 = 0,

    /// <summary>
    /// «ETABS 22 o más reciente»: la librería común de CSI, CSiAPIv1.dll, la misma para ETABS y para
    /// SAP2000, de la carpeta del programa.
    /// </summary>
    Etabs22 = 1,
}

/// <summary>Los nombres, los archivos y los textos de los dos modos de conexión.</summary>
public static class LibreriasCsi
{
    /// <summary>El archivo de la librería común de CSI (el modo ETABS 22 o más reciente).</summary>
    public const string DllComun = "CSiAPIv1.dll";

    /// <summary>
    /// El espacio de nombres que se espera en la librería común (no confirmado: ver el encabezado). Si
    /// no es este, el Helper se encuentra por su interfaz (<see cref="ClaseHelper"/>).
    /// </summary>
    public const string EspacioComun = "CSiAPIv1";

    /// <summary>Los archivos de las librerías de CSI que conoce CadLink.</summary>
    public static IReadOnlyList<string> Archivos { get; } = new[] { "ETABSv1.dll", "SAP2000v1.dll", DllComun };

    /// <summary>El otro modo.</summary>
    public static ModoConexion OtroModo(ModoConexion modo) => modo == ModoConexion.Etabs22 ? ModoConexion.Etabs21 : ModoConexion.Etabs22;

    /// <summary>El modo y luego el otro: el orden en que se prueban las librerías.</summary>
    public static IReadOnlyList<ModoConexion> EnOrden(ModoConexion primero) => new[] { primero, OtroModo(primero) };

    /// <summary>El archivo de la librería de un modo para un programa: ETABSv1.dll, SAP2000v1.dll o CSiAPIv1.dll.</summary>
    public static string Dll(ModoConexion libreria, EtabsConnection.ProgramaCsi programa) =>
        libreria == ModoConexion.Etabs22 ? DllComun : programa == EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000v1.dll" : "ETABSv1.dll";

    /// <summary>«ETABS 21 o anterior» o «ETABS 22 o más reciente»: el nombre del modo.</summary>
    public static string Nombre(ModoConexion modo) => modo == ModoConexion.Etabs22 ? "ETABS 22 o más reciente" : "ETABS 21 o anterior";

    /// <summary>
    /// De qué versiones es la librería, dicho con el programa al que se habla: con SAP2000, sus versiones
    /// equivalentes (SAP2000 26 salió con ETABS 22, con las mismas librerías de .NET Standard).
    /// </summary>
    public static string NombreDeLaLibreria(ModoConexion libreria, EtabsConnection.ProgramaCsi programa) =>
        programa != EtabsConnection.ProgramaCsi.Sap2000 ? Nombre(libreria)
        : libreria == ModoConexion.Etabs22 ? "SAP2000 26 o más reciente" : "SAP2000 25 o anterior";

    /// <summary>Lo que dice el botón de la barra de arriba: el modo en que se está.</summary>
    public static string TextoDelBoton(ModoConexion modo) => modo == ModoConexion.Etabs22 ? "ETABS 22+" : "ETABS 21";

    /// <summary>El globo del botón: qué es cada modo y qué hace el clic.</summary>
    public static string AyudaDelBoton(ModoConexion modo) =>
        $"Modo de conexión con ETABS y SAP2000: {Nombre(modo)}.\n\n" +
        "• ETABS 21 (por omisión): la librería de cada programa,\n" +
        "  ETABSv1.dll o SAP2000v1.dll. Para ETABS 21 o anterior\n" +
        "  y SAP2000 25 o anterior.\n" +
        $"• ETABS 22+: la librería común de CSI, {DllComun}, de la\n" +
        "  carpeta del programa. Para ETABS 22 o más reciente y\n" +
        "  SAP2000 26 o más reciente.\n\n" +
        "Vale para leer el modelo, las fuerzas, los piers y los espectros,\n" +
        "y para las macros de los libros. Si la librería del modo no está\n" +
        "o no conecta, CadLink prueba la otra y lo dice.\n\n" +
        $"Clic para cambiar a «{TextoDelBoton(OtroModo(modo))}». Se recuerda para la próxima vez.";

    /// <summary>«Conectado con la librería de ETABS 22 o más reciente (CSiAPIv1.dll)».</summary>
    public static string ConectadoCon(ModoConexion libreria, EtabsConnection.ProgramaCsi programa) =>
        $"Conectado con la librería de {NombreDeLaLibreria(libreria, programa)} ({Dll(libreria, programa)})";

    /// <summary>
    /// El aviso cuando CadLink se conectó con la librería del otro modo: por qué no fue con la del modo
    /// (no estaba, o estaba y no conectó) y con cuál sí.
    /// </summary>
    public static string AvisoDeOtraLibreria(ModoConexion modo, ModoConexion usada, EtabsConnection.ProgramaCsi programa, bool laDelModoEstaba)
    {
        var delModo = $"{Dll(modo, programa)}, la librería del modo {NombreDeLaLibreria(modo, programa)}";
        var inicio = laDelModoEstaba ? $"Con {delModo}, no se pudo conectar" : $"No se encontró {delModo}";
        return $"{inicio}: CadLink se conectó con la de {NombreDeLaLibreria(usada, programa)} ({Dll(usada, programa)}). " +
               $"Si siempre pasa, cambia el modo con el botón «{TextoDelBoton(modo)}» de la barra de arriba.";
    }

    /// <summary>Lo que dice la barra de estado al cambiar de modo.</summary>
    public static string AlCambiar(ModoConexion modo) =>
        $"Modo de conexión: {Nombre(modo)} (" + (modo == ModoConexion.Etabs22 ? DllComun : "ETABSv1.dll y SAP2000v1.dll") + "). " +
        "La siguiente lectura de ETABS o SAP2000 y las macros de los libros empiezan por esa librería.";

    /// <summary>
    /// La clase Helper de una librería de CSI aunque sus tipos no estén en el espacio de nombres que se
    /// espera: la clase que implementa la interfaz cHelper y, si no, la que se llama Helper. Null si no
    /// trae ninguna. Es la búsqueda tolerante de la librería común, cuyo espacio de nombres no se pudo
    /// confirmar.
    /// </summary>
    public static Type? ClaseHelper(Assembly asm)
    {
        Type[] tipos;

        try
        {
            tipos = asm.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            // Los tipos que sí cargaron; el Helper casi siempre está entre ellos.
            tipos = ex.Types.OfType<Type>().ToArray();
        }

        static bool Concreta(Type t)
        {
            try
            {
                return t.IsClass && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) is not null;
            }
            catch (Exception ex) when (ex is TypeLoadException or NotSupportedException or FileNotFoundException)
            {
                return false;
            }
        }

        static bool ImplementaCHelper(Type t)
        {
            try
            {
                return t.GetInterfaces().Any(i => i.Name == "cHelper");
            }
            catch (Exception ex) when (ex is TypeLoadException or NotSupportedException or FileNotFoundException)
            {
                return false;
            }
        }

        return tipos.FirstOrDefault(t => Concreta(t) && ImplementaCHelper(t))
               ?? tipos.FirstOrDefault(t => t.Name == "Helper" && Concreta(t));
    }

    /// <summary>
    /// Las librerías que se buscaron para un programa, una por renglón: el archivo, de qué modo es y dónde
    /// se encontró o, si no, dónde se buscó. Va en los mensajes cuando no se conecta.
    /// </summary>
    public static string Renglones(EtabsConnection.ProgramaCsi programa, ModoConexion modo)
    {
        var s = new System.Text.StringBuilder();

        foreach (var libreria in EnOrden(modo))
        {
            var b = EtabsAssembly.UltimaBusqueda(programa, libreria);
            s.Append($"  {Dll(libreria, programa)}, la librería de {NombreDeLaLibreria(libreria, programa)}");
            s.Append(libreria == modo ? " (la del modo elegido): " : ": ");

            if (b is null)
            {
                s.AppendLine("no se buscó.");
            }
            else if (b.Encontrada is { } ruta)
            {
                s.AppendLine(ruta);
            }
            else
            {
                s.AppendLine(b.Rutas.Count == 0 ? "no se encontró (no hubo dónde buscarla)." : "no se encontró. Se buscó en:");

                foreach (var r in b.Rutas)
                {
                    s.AppendLine("      " + r);
                }
            }
        }

        return s.ToString().TrimEnd();
    }

    /// <summary>
    /// El mensaje cuando no se encontró ninguna de las dos librerías: qué archivos se buscaron y dónde, y
    /// qué hacer.
    /// </summary>
    public static string MensajeSinLibreria(EtabsConnection.ProgramaCsi programa, ModoConexion modo, IEnumerable<string> detalle)
    {
        var p = SistemaCsi.NombreDe(programa);
        var dll = Dll(ModoConexion.Etabs21, programa);

        return $"No encontré la librería de la API de {p}: ni {dll} (modo «{TextoDelBoton(ModoConexion.Etabs21)}») ni {DllComun} " +
               $"(modo «{TextoDelBoton(ModoConexion.Etabs22)}»).\n\n" +
               "Es la misma que tus macros de Excel tienen como referencia. Sin ella no se puede leer el\n" +
               "modelo: la API de CSI no se deja usar a ciegas.\n\n" +
               "Busqué estos archivos:\n" + Renglones(programa, modo) + "\n\n" +
               $"Solución: abre {p} antes de conectar (CadLink busca la librería junto al {p} abierto). Si aun\n" +
               $"así falla, busca {dll} o {DllComun} en la carpeta donde instalaste {p} y escribe esa carpeta\n" +
               "en cadlink.config.json, en la clave \"rutaLibreriaEtabs\".\n\n" +
               "Detalle (lo último):\n" + string.Join(Environment.NewLine, detalle.TakeLast(40));
    }
}

/// <summary>
/// El modo de conexión que eligió el usuario, guardado para la próxima vez en
/// <c>%LOCALAPPDATA%\CadLink\conexion-csi.json</c>, junto a <c>preferencias.json</c> (la del tema).
/// </summary>
/// <remarks>
/// <para>
/// Es un archivo propio y no una clave más de preferencias.json: ese archivo lo escribe entero Tema.cs
/// con su propia clase, y al guardar el tema se perdería lo que no conoce.
/// </para>
/// <para>
/// Como el tema, va en la carpeta del usuario y no en el .clk: depende de qué ETABS tiene instalado esa
/// PC, no del trabajo. Si el archivo no está, no se entiende o no se deja leer, el modo es el de
/// siempre, ETABS 21: quedarse sin conectar por una preferencia sería absurdo.
/// </para>
/// </remarks>
public static class PreferenciaDeConexion
{
    /// <summary>El nombre del archivo.</summary>
    public const string Archivo = "conexion-csi.json";

    /// <summary>Dónde se guarda el modo. La prueba lo cambia para no escribir en la carpeta del usuario.</summary>
    public static string Ruta { get; set; } = RutaPorOmision();

    /// <summary>%LOCALAPPDATA%\CadLink\conexion-csi.json, la carpeta de preferencias.json.</summary>
    public static string RutaPorOmision() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", Archivo);

    /// <summary>
    /// Lee el modo guardado y lo pone en <see cref="EtabsAssembly.Modo"/>. Lo llama la App al arrancar,
    /// antes de cualquier conexión: por eso también deja puesta la librería de ese modo, y así nada carga
    /// la del otro sin necesidad.
    /// </summary>
    public static ModoConexion Cargar()
    {
        var modo = Leer();
        EtabsAssembly.Modo = modo;
        EtabsAssembly.Libreria = modo;
        return modo;
    }

    /// <summary>El modo guardado; ETABS 21 si no hay archivo o no se entiende.</summary>
    public static ModoConexion Leer()
    {
        try
        {
            if (!File.Exists(Ruta))
            {
                return ModoConexion.Etabs21;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(Ruta));

            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("modo", out var m) && m.ValueKind == JsonValueKind.String
                && Enum.TryParse<ModoConexion>(m.GetString(), ignoreCase: true, out var modo) && Enum.IsDefined(modo))
            {
                return modo;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException or ArgumentException)
        {
            // Un archivo que no se deja leer, o que no es JSON: el modo de siempre.
        }

        return ModoConexion.Etabs21;
    }

    /// <summary>Guarda el modo. False si no se pudo (el modo sigue puesto en esta sesión; solo no se recordará).</summary>
    public static bool Guardar(ModoConexion modo)
    {
        try
        {
            if (Path.GetDirectoryName(Ruta) is { Length: > 0 } carpeta)
            {
                Directory.CreateDirectory(carpeta);
            }

            File.WriteAllText(Ruta, JsonSerializer.Serialize(new { modo = modo.ToString() }));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Cambia el modo de esta sesión y lo guarda. Devuelve si se pudo guardar.</summary>
    public static bool Cambiar(ModoConexion modo)
    {
        EtabsAssembly.Modo = modo;
        return Guardar(modo);
    }
}
