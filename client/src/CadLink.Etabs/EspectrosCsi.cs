using System.Reflection;

namespace CadLink.Etabs;

/// <summary>
/// Carga funciones de espectro de respuesta en ETABS o SAP2000.
/// </summary>
/// <remarks>
/// <para>
/// Se intenta, en este orden, y la primera que funcione se queda:
/// <list type="number">
/// <item><c>FuncRS.SetUser(Name, NumberItems, ref Period(), ref Value(), DampRatio)</c>, con los
/// valores en memoria;</item>
/// <item><c>FuncRS.SetFromFile(Name, FileName, HeadLines, PreChars, PointsPerLine, ValueType,
/// FreqTypeInFile, DampRatio)</c>, con el archivo de texto que ya se escribio (periodo y
/// ordenada por renglon: ValueType = 2, periodo contra valor).</item>
/// </list>
/// Los argumentos se arman con la FIRMA REAL de cada metodo (por reflexion, buscando tambien en
/// las interfaces que implementa el objeto: en ETABS el objeto es <c>wFunctionRS</c> y los metodos
/// estan en la interfaz <c>cFunctionRS</c>; por IDispatch «no se encuentran»). Asi no importa la
/// version de ETABS ni si los parametros son ByRef.
/// </para>
/// <para>
/// Las ordenadas van en g, como en los archivos del libro de sismo: en el caso de carga de
/// espectro el factor de escala es la gravedad en las unidades del modelo. No se crean casos.
/// </para>
/// </remarks>
public static class EspectrosCsi
{
    /// <summary>Resultado de cada funcion: nombre y si se cargo (con el mensaje si no).</summary>
    public sealed record Resultado(string Funcion, bool Ok, string Mensaje);

    public static List<Resultado> Enviar(EtabsConnection cx,
        IEnumerable<(string Nombre, double[] Periodos, double[] Ordenadas, string? Archivo)> funciones, double amortiguamiento = 0.05)
    {
        var res = new List<Resultado>();
        object rs;

        try
        {
            rs = Com.Get(Com.Get(cx.SapModel, "Func"), "FuncRS");
        }
        catch (Exception ex)
        {
            return funciones.Select(f => new Resultado(f.Nombre, false, "no se encontró Func.FuncRS: " + ex.Message)).ToList();
        }

        foreach (var (nombre, t, a, archivo) in funciones)
        {
            var errores = new List<string>();

            if (t.Length != a.Length || t.Length < 2)
            {
                res.Add(new Resultado(nombre, false, "sin puntos suficientes"));
                continue;
            }

            if (Llamar(rs, "SetUser", p => ArgsSetUser(p, nombre, t, a, amortiguamiento), errores) is { } r1)
            {
                res.Add(r1 == 0 ? new Resultado(nombre, true, $"{t.Length} puntos") : Fallo(nombre, cx, r1));
                continue;
            }

            if (archivo is not null && File.Exists(archivo)
                && Llamar(rs, "SetFromFile", p => ArgsSetFromFile(p, nombre, archivo, amortiguamiento), errores) is { } r2)
            {
                res.Add(r2 == 0 ? new Resultado(nombre, true, $"{t.Length} puntos (desde {Path.GetFileName(archivo)})") : Fallo(nombre, cx, r2));
                continue;
            }

            res.Add(new Resultado(nombre, false, errores.Count == 0 ? "la OAPI no trae SetUser ni SetFromFile" : string.Join(" | ", errores)));
        }

        return res;
    }

    private static Resultado Fallo(string nombre, EtabsConnection cx, int codigo) =>
        new(nombre, false, $"{cx.NombreDelDestino} devolvió {codigo} (¿el modelo está bloqueado? desbloquéalo e intenta de nuevo)");

    /// <summary>
    /// ¿El modelo está bloqueado? Lo está en cuanto se corre el análisis, y así ETABS y SAP2000
    /// no dejan cambiar las funciones de espectro: SetUser devuelve error sin decir por qué.
    /// null si el programa no lo dice.
    /// </summary>
    public static bool? Bloqueado(EtabsConnection cx)
    {
        try
        {
            return Com.Call(cx.SapModel, "GetModelIsLocked", Array.Empty<object?>()) is bool b ? b : null;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or MissingMethodException
                                       or TargetInvocationException or InvalidCastException or EtabsException)
        {
            return null;
        }
    }

    /// <summary>Desbloquea el modelo (el programa borra los resultados del análisis). True si quedó desbloqueado.</summary>
    public static bool Desbloquear(EtabsConnection cx)
    {
        try
        {
            var r = Com.Call(cx.SapModel, "SetModelIsLocked", new object?[] { false });
            return (r is null || Convert.ToInt32(r, System.Globalization.CultureInfo.InvariantCulture) == 0) && Bloqueado(cx) != true;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or MissingMethodException
                                       or TargetInvocationException or InvalidCastException or FormatException or EtabsException)
        {
            return false;
        }
    }

    /// <summary>Los metodos con ese nombre: del tipo del objeto y de todas sus interfaces.</summary>
    private static IEnumerable<MethodInfo> Metodos(object objetivo, string nombre)
    {
        var tipo = objetivo.GetType();
        var vistos = new HashSet<string>();

        // Con un objeto COM (System.__ComObject) el tipo no dice sus interfaces: se buscan las de
        // los ensamblados cargados (ETABSv1, SAP2000v1) que el objeto implemente.
        var deEnsamblados = AppDomain.CurrentDomain.GetAssemblies()
            .Where(x => x.GetName().Name is { } n && (n.StartsWith("ETABS", StringComparison.OrdinalIgnoreCase)
                                                       || n.StartsWith("SAP2000", StringComparison.OrdinalIgnoreCase)
                                                       || n.StartsWith("CSI", StringComparison.OrdinalIgnoreCase)))
            .SelectMany(TiposDe)
            .Where(y => y.IsInterface && y.GetMethods().Any(m => m.Name == nombre) && y.IsInstanceOfType(objetivo));

        foreach (var t in new[] { tipo }.Concat(tipo.GetInterfaces()).Concat(deEnsamblados))
        {
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var corto = m.Name.Contains('.') ? m.Name[(m.Name.LastIndexOf('.') + 1)..] : m.Name;

                if (corto == nombre && vistos.Add(t.FullName + "|" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))))
                {
                    yield return m;
                }
            }
        }
    }

    private static IEnumerable<Type> TiposDe(Assembly a)
    {
        try
        {
            return a.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }

    /// <summary>Invoca el metodo con los argumentos armados para su firma; el codigo de regreso, o null si no se pudo.</summary>
    private static int? Llamar(object objetivo, string nombre, Func<ParameterInfo[], object?[]?> armar, List<string> errores)
    {
        foreach (var m in Metodos(objetivo, nombre))
        {
            var ps = m.GetParameters();
            var args = armar(ps);

            if (args is null)
            {
                continue;
            }

            try
            {
                var r = m.Invoke(objetivo, args);
                return r is int i ? i : 0;
            }
            catch (Exception ex)
            {
                errores.Add($"{m.DeclaringType?.Name}.{nombre}: {(ex is TargetInvocationException { InnerException: { } inner } ? inner.Message : ex.Message)}");
            }
        }

        return null;
    }

    private static Type Base(Type t) => t.IsByRef ? t.GetElementType()! : t;

    /// <summary>SetUser(Name, NumberItems, ref Period(), ref Value(), DampRatio): por tipo y orden.</summary>
    private static object?[]? ArgsSetUser(ParameterInfo[] ps, string nombre, double[] t, double[] a, double amort)
    {
        var args = new object?[ps.Length];
        var arreglos = 0;

        for (var i = 0; i < ps.Length; i++)
        {
            var tipo = Base(ps[i].ParameterType);

            if (tipo == typeof(string))
            {
                args[i] = nombre;
            }
            else if (tipo == typeof(int))
            {
                args[i] = t.Length;
            }
            else if (tipo == typeof(double[]))
            {
                args[i] = (double[])(arreglos++ == 0 ? t : a).Clone();
            }
            else if (tipo == typeof(double))
            {
                args[i] = amort;
            }
            else
            {
                args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (tipo.IsValueType ? Activator.CreateInstance(tipo) : null);
            }
        }

        return arreglos == 2 ? args : null;
    }

    /// <summary>
    /// SetFromFile(Name, FileName, HeadLines = 0, PreChars = 0, PointsPerLine = 1,
    /// ValueType = 2 (periodo contra valor), FreqTypeInFile = false, DampRatio).
    /// </summary>
    private static object?[]? ArgsSetFromFile(ParameterInfo[] ps, string nombre, string archivo, double amort)
    {
        var args = new object?[ps.Length];
        var textos = 0;
        var enteros = new Queue<int>(new[] { 0, 0, 1, 2 });

        for (var i = 0; i < ps.Length; i++)
        {
            var tipo = Base(ps[i].ParameterType);

            if (tipo == typeof(string))
            {
                args[i] = textos++ == 0 ? nombre : archivo;
            }
            else if (tipo == typeof(int))
            {
                args[i] = enteros.Count > 0 ? enteros.Dequeue() : 0;
            }
            else if (tipo == typeof(bool))
            {
                args[i] = false;
            }
            else if (tipo == typeof(double))
            {
                args[i] = amort;
            }
            else
            {
                args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (tipo.IsValueType ? Activator.CreateInstance(tipo) : null);
            }
        }

        return textos == 2 ? args : null;
    }
}
