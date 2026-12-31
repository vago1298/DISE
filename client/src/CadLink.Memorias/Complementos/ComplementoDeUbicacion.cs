using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;

namespace CadLink.Memorias.Complementos;

// ============================================================================
//  EL PUNTO DE CARGA DE COMPLEMENTOS DE CADLINK: LA RESPUESTA EN ROCA POR UBICACION
//
//  CadLink no trae ningun dato ni metodo para sacar la respuesta en roca de un sitio por su longitud y latitud:
//  en la version que se distribuye, el usuario captura lo que le da su propio programa (RespuestaEnRocaDeHoja).
//  Lo que si trae es este punto de carga generico: si en el equipo hay una carpeta de complementos, CadLink
//  busca ahi un complemento que cumpla el contrato de abajo y, si lo encuentra, la vista de ESPECTRO (ER) ofrece
//  «Calcular con <Nombre>» con la longitud y la latitud del sitio. El complemento se compila y se instala aparte
//  (no es parte de CadLink ni de su instalador); CadLink no sabe que hay adentro.
//
//  LA CARPETA (Carpeta): la de la variable de entorno CADLINK_ADMIN o, si no hay variable, %LOCALAPPDATA%\CadLink\Admin
//  (la del perfil del usuario). Si no existe, CadLink no hace nada: no busca, no pide nada y no muestra nada.
//  No es C:\CADLINK_ADMIN a proposito: en Windows cualquier usuario del equipo puede crear carpetas en C:\, y CadLink
//  correria el .dll que alguien dejara ahi al abrir ESPECTRO (ER) de otro usuario. La carpeta del perfil solo la
//  puede escribir su dueño.
//
//  EL CONTRATO (por convencion, sin referencias: el complemento no usa ningun ensamblado de CadLink y se
//  compila solo). En una subcarpeta de la carpeta, un .dll de .NET 8 con una clase publica llamada
//  «CadLinkComplemento» (en cualquier espacio de nombres), con un constructor publico sin parametros y:
//
//      public string Nombre { get; }                 lo que dice el boton: «Calcular con <Nombre>»
//      public string Nota { get; }                   la nota de la vista y de la memoria sobre el origen de los valores
//      public string? Abrir(string carpeta, string contrasena)
//                                                    prepara sus datos (carpeta: la de los complementos); null si
//                                                    pudo, o el texto del error («Contraseña incorrecta»)
//      public double[]? RespuestaEnRoca(double lon, double lat)
//                                                    {a0r (cm/s²), c (cm/s²), Tr (años), v max (cm/s), d max (cm)};
//                                                    null si no tiene datos de ese sitio
//      public double[]? PeriodoDeRetornoFijo(double lon, double lat, double tr)
//                                                    {a0, c, Tr, v, d} para ese periodo de retorno; null igual
//      public void Cerrar()                          suelta sus datos (CadLink lo llama al cerrarse)
//
//  Nombre y Nota pueden ser tambien metodos sin parametros. La longitud va con su signo (oeste negativo).
//
//  COMO SE CARGA: cada subcarpeta en su propio AssemblyLoadContext (lo que el complemento necesite lo busca en
//  su misma subcarpeta), leyendo el .dll a memoria (el archivo no queda tomado: se puede reemplazar con CadLink
//  abierto). Un .dll que no es de .NET o que no trae la clase se salta sin error. Lo que falle adentro del
//  complemento se vuelve un mensaje: nunca tumba a CadLink.
//
//  LA CONTRASEÑA: la escribe el usuario en la pagina, una vez por sesion; pasa por aqui directo a Abrir y no se
//  guarda (ni en archivos, ni en el libro, ni en la barra de estado, ni en la pagina).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Lo que da el complemento para un sitio: a0r (o a0) y c en cm/s², Tr en años, v max en cm/s y d max en cm.</summary>
public sealed record RespuestaDeUbicacion(double A0r, double C, double Tr, double V, double D);

/// <summary>Un complemento de ubicacion cargado (ver el encabezado del archivo).</summary>
public sealed class ComplementoDeUbicacion
{
    /// <summary>La variable de entorno con la carpeta de los complementos.</summary>
    public const string VariableDeEntorno = "CADLINK_ADMIN";

    /// <summary>La carpeta por omision (sin la variable): %LOCALAPPDATA%\CadLink\Admin, que solo escribe el dueño del perfil.</summary>
    public static string CarpetaPorOmision =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "Admin");

    /// <summary>El nombre de la clase del contrato.</summary>
    public const string NombreDelTipo = "CadLinkComplemento";

    private readonly ContextoDelComplemento _contexto;
    private readonly object _instancia;
    private readonly Func<string, string, string?> _abrir;
    private readonly Func<double, double, double[]?> _respuesta;
    private readonly Func<double, double, double, double[]?> _fijo;
    private readonly Action _cerrar;

    private ComplementoDeUbicacion(ContextoDelComplemento contexto, object instancia, string carpeta, string archivo, string nombre, string nota,
        Func<string, string, string?> abrir, Func<double, double, double[]?> respuesta, Func<double, double, double, double[]?> fijo, Action cerrar)
    {
        _contexto = contexto;
        _instancia = instancia;
        Carpeta = carpeta;
        Archivo = archivo;
        Nombre = nombre;
        Nota = nota;
        _abrir = abrir;
        _respuesta = respuesta;
        _fijo = fijo;
        _cerrar = cerrar;
    }

    /// <summary>La carpeta de los complementos (la que se le pasa a Abrir).</summary>
    public string Carpeta { get; }

    /// <summary>El .dll de donde salio.</summary>
    public string Archivo { get; }

    public string Nombre { get; }

    public string Nota { get; }

    /// <summary>Abrir ya pudo (no se vuelve a pedir la contraseña) y no se ha cerrado.</summary>
    public bool Abierto { get; private set; }

    public bool Cerrado { get; private set; }

    // ---------------------------------------------------------------- buscar

    /// <summary>La carpeta de los complementos si existe (CADLINK_ADMIN o, en Windows, %LOCALAPPDATA%\CadLink\Admin), o null.</summary>
    public static string? CarpetaDelEquipo()
    {
        var v = Environment.GetEnvironmentVariable(VariableDeEntorno);
        var c = !string.IsNullOrWhiteSpace(v) ? v.Trim() : OperatingSystem.IsWindows() ? CarpetaPorOmision : null;

        try
        {
            return c is not null && Directory.Exists(c) ? Path.GetFullPath(c) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    /// <summary>
    /// El primer complemento que cumpla el contrato en las subcarpetas de «carpeta» (en orden alfabetico), o null. «problemas»: lo que se
    /// salto y por que (para las pruebas y el diagnostico; la vista no lo muestra).
    /// </summary>
    public static ComplementoDeUbicacion? Buscar(string? carpeta, out IReadOnlyList<string> problemas)
    {
        var lista = new List<string>();
        problemas = lista;

        if (carpeta is null || !Directory.Exists(carpeta))
        {
            return null;
        }

        IEnumerable<string> subcarpetas;

        try
        {
            subcarpetas = Directory.GetDirectories(carpeta).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lista.Add(carpeta + ": " + ex.Message);
            return null;
        }

        foreach (var sub in subcarpetas)
        {
            string[] dlls;

            try
            {
                dlls = Directory.GetFiles(sub, "*.dll").OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lista.Add(sub + ": " + ex.Message);
                continue;
            }

            if (dlls.Length == 0)
            {
                continue;
            }

            var contexto = new ContextoDelComplemento(sub);

            foreach (var dll in dlls)
            {
                if (Cargar(contexto, carpeta, dll, lista) is { } c)
                {
                    return c;
                }
            }

            contexto.Unload();
        }

        return null;
    }

    private static ComplementoDeUbicacion? Cargar(ContextoDelComplemento contexto, string carpeta, string dll, List<string> problemas)
    {
        Assembly ensamblado;

        try
        {
            ensamblado = contexto.Leer(dll);
        }
        catch (Exception ex) when (ex is BadImageFormatException or FileLoadException or IOException or UnauthorizedAccessException)
        {
            problemas.Add(Path.GetFileName(dll) + ": no es un ensamblado de .NET que se pueda cargar (" + ex.GetType().Name + ")");
            return null;
        }

        Type? tipo;

        try
        {
            tipo = ensamblado.GetExportedTypes().FirstOrDefault(t => t.Name == NombreDelTipo && t.IsClass && !t.IsAbstract);
        }
        catch (Exception ex) when (ex is ReflectionTypeLoadException or FileNotFoundException or FileLoadException or TypeLoadException)
        {
            problemas.Add(Path.GetFileName(dll) + ": sus tipos no se pueden leer (" + ex.GetType().Name + ")");
            return null;
        }

        if (tipo is null)
        {
            return null;
        }

        var faltan = new List<string>();
        var abrir = Metodo(tipo, "Abrir", typeof(string), new[] { typeof(string), typeof(string) }, faltan);
        var respuesta = Metodo(tipo, "RespuestaEnRoca", typeof(double[]), new[] { typeof(double), typeof(double) }, faltan);
        var fijo = Metodo(tipo, "PeriodoDeRetornoFijo", typeof(double[]), new[] { typeof(double), typeof(double), typeof(double) }, faltan);
        var cerrar = Metodo(tipo, "Cerrar", typeof(void), Type.EmptyTypes, faltan);
        var nombre = Texto(tipo, "Nombre", faltan);
        var nota = Texto(tipo, "Nota", faltan);

        if (tipo.GetConstructor(Type.EmptyTypes) is null)
        {
            faltan.Add("un constructor público sin parámetros");
        }

        if (faltan.Count > 0 || abrir is null || respuesta is null || fijo is null || cerrar is null || nombre is null || nota is null)
        {
            problemas.Add(Path.GetFileName(dll) + ": " + tipo.FullName + " no cumple el contrato; le falta " + string.Join(", ", faltan));
            return null;
        }

        try
        {
            var instancia = Activator.CreateInstance(tipo)!;
            var n = (nombre(instancia) ?? string.Empty).Trim();
            var t = (nota(instancia) ?? string.Empty).Trim();

            if (n.Length == 0)
            {
                problemas.Add(Path.GetFileName(dll) + ": su Nombre está vacío");
                return null;
            }

            return new ComplementoDeUbicacion(contexto, instancia, carpeta, dll, Corto(n, 80), Corto(t, 300),
                abrir.CreateDelegate<Func<string, string, string?>>(instancia),
                respuesta.CreateDelegate<Func<double, double, double[]?>>(instancia),
                fijo.CreateDelegate<Func<double, double, double, double[]?>>(instancia),
                cerrar.CreateDelegate<Action>(instancia));
        }
        catch (Exception ex)
        {
            // Lo que falle adentro del complemento (su constructor, su Nombre) no es de CadLink: se salta.
            problemas.Add(Path.GetFileName(dll) + ": falló al crearse (" + Interno(ex).GetType().Name + ": " + Interno(ex).Message + ")");
            return null;
        }
    }

    private static MethodInfo? Metodo(Type tipo, string nombre, Type devuelve, Type[] parametros, List<string> faltan)
    {
        var m = tipo.GetMethod(nombre, BindingFlags.Public | BindingFlags.Instance, parametros);

        if (m is null || m.ReturnType != devuelve)
        {
            faltan.Add($"{devuelve.Name} {nombre}({string.Join(", ", parametros.Select(p => p.Name))})");
            return null;
        }

        return m;
    }

    private static Func<object, string?>? Texto(Type tipo, string nombre, List<string> faltan)
    {
        if (tipo.GetProperty(nombre, BindingFlags.Public | BindingFlags.Instance) is { CanRead: true } p && p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
        {
            return o => (string?)p.GetValue(o);
        }

        if (tipo.GetMethod(nombre, BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is { } m && m.ReturnType == typeof(string))
        {
            return o => (string?)m.Invoke(o, null);
        }

        faltan.Add("string " + nombre);
        return null;
    }

    private static string Corto(string t, int max) => t.Length <= max ? t : t[..max];

    private static Exception Interno(Exception ex) => ex is TargetInvocationException { InnerException: { } i } ? i : ex;

    // ---------------------------------------------------------------- usar

    /// <summary>Abre el complemento con la contraseña: null si pudo (ya no se vuelve a pedir), o el error que da el complemento.</summary>
    public string? Abrir(string contrasena)
    {
        if (Cerrado)
        {
            return "El complemento ya se cerró.";
        }

        if (Abierto)
        {
            return null;
        }

        try
        {
            var error = _abrir(Carpeta, contrasena);

            if (error is null)
            {
                Abierto = true;
                return null;
            }

            return string.IsNullOrWhiteSpace(error) ? "El complemento no se pudo abrir." : Corto(error.Trim(), 300);
        }
        catch (Exception ex)
        {
            return "El complemento falló al abrirse (" + ex.GetType().Name + ": " + Corto(ex.Message, 200) + ").";
        }
    }

    /// <summary>La respuesta en roca del sitio, o null con el error (sin abrir, sin datos del sitio, o una respuesta que no sirve).</summary>
    public RespuestaDeUbicacion? RespuestaEnRoca(double lon, double lat, out string? error) => Llamar(() => _respuesta(lon, lat), out error);

    /// <summary>El espectro para un periodo de retorno fijo, o null con el error.</summary>
    public RespuestaDeUbicacion? PeriodoDeRetornoFijo(double lon, double lat, double tr, out string? error) => Llamar(() => _fijo(lon, lat, tr), out error);

    private RespuestaDeUbicacion? Llamar(Func<double[]?> llamada, out string? error)
    {
        error = null;

        if (!Abierto || Cerrado)
        {
            error = "El complemento no está abierto.";
            return null;
        }

        double[]? r;

        try
        {
            r = llamada();
        }
        catch (Exception ex)
        {
            error = "El complemento falló (" + ex.GetType().Name + ": " + Corto(ex.Message, 200) + ").";
            return null;
        }

        if (r is null)
        {
            error = $"{Nombre} no tiene datos para ese sitio (¿está fuera de su malla, o la longitud no lleva su signo?).";
            return null;
        }

        // a0r, c y Tr mayores que cero; v y d no negativos; todo finito.
        if (r.Length < 5 || r.Take(5).Any(x => !double.IsFinite(x)) || r[0] <= 0 || r[1] <= 0 || r[2] <= 0 || r[3] < 0 || r[4] < 0)
        {
            error = $"{Nombre} dio una respuesta que no sirve ({string.Join(", ", r.Take(6).Select(x => x.ToString("G6", CultureInfo.InvariantCulture)))}).";
            return null;
        }

        return new RespuestaDeUbicacion(r[0], r[1], r[2], r[3], r[4]);
    }

    /// <summary>Le dice al complemento que suelte sus datos y lo descarga. Se puede llamar mas de una vez.</summary>
    public void Cerrar()
    {
        if (Cerrado)
        {
            return;
        }

        Cerrado = true;
        Abierto = false;

        try
        {
            _cerrar();
        }
        catch (Exception)
        {
            // CadLink se esta cerrando o ya no lo usa: lo que falle al soltar sus datos no se puede atender.
        }

        GC.KeepAlive(_instancia);
        _contexto.Unload();
    }

    // ---------------------------------------------------------------- el contexto de carga

    /// <summary>Un contexto por subcarpeta: lo que el complemento pida lo busca primero ahi; lo de .NET sale del de CadLink.</summary>
    private sealed class ContextoDelComplemento : AssemblyLoadContext
    {
        private readonly string _carpeta;

        public ContextoDelComplemento(string carpeta)
            : base("Complemento de CadLink: " + Path.GetFileName(carpeta), isCollectible: true) => _carpeta = carpeta;

        /// <summary>Lee el .dll a memoria (asi el archivo no queda tomado).</summary>
        public Assembly Leer(string ruta)
        {
            using var s = new MemoryStream(File.ReadAllBytes(ruta));
            return LoadFromStream(s);
        }

        protected override Assembly? Load(AssemblyName nombre)
        {
            var ruta = Path.Combine(_carpeta, (nombre.Name ?? string.Empty) + ".dll");
            return nombre.Name is { Length: > 0 } && File.Exists(ruta) ? Leer(ruta) : null;
        }
    }
}
