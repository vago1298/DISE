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
/// valores en memoria (SAP2000);</item>
/// <item><c>FuncRS.SetFromFile(Name, FileName, HeadLines, PreChars, PointsPerLine, ValueType,
/// FreqTypeInFile, DampRatio)</c>, con el archivo de texto que ya se escribio (periodo y
/// ordenada por renglon: ValueType = 2, periodo contra valor);</item>
/// <item>la tabla «Functions - Response Spectrum - User Defined» de la base de datos del
/// programa (<see cref="EspectrosPorTabla"/>), todas las funciones que falten de una vez.</item>
/// </list>
/// </para>
/// <para>
/// <b>ETABS no trae las dos primeras.</b> Su <c>cFunctionRS</c> solo tiene las funciones NTC
/// 2008 y 2018: por eso CadLink decía «la OAPI no trae SetUser ni SetFromFile» con ETABS
/// conectado, y por eso antes, al llamarla por su nombre, daba «Method 'ETABSv1.wFunctionRS.
/// SetUser' not found». En ETABS las funciones entran por la tabla, como en «Edit > Interactive
/// Database Editing». SAP2000 sí trae SetUser y se queda con la primera.
/// </para>
/// <para>
/// Los argumentos se arman con la FIRMA REAL de cada metodo (por reflexion, en el objeto, sus
/// interfaces y las de los ensamblados de ETABS y SAP2000 cargados), asi no importa la version
/// ni si los parametros son ByRef.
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
        var lista = funciones.ToList();
        var res = new Resultado?[lista.Count];
        var porTabla = new List<int>();
        var notas = new Dictionary<int, string>();
        var func = Com.TryGet(cx.SapModel, "Func");
        var rs = func is null ? null : Com.TryGet(func, "FuncRS");

        for (var i = 0; i < lista.Count; i++)
        {
            var (nombre, t, a, archivo) = lista[i];
            var errores = new List<string>();

            if (t.Length != a.Length || t.Length < 2)
            {
                res[i] = new Resultado(nombre, false, "sin puntos suficientes");
                continue;
            }

            if (rs is not null)
            {
                if (Llamar(rs, "SetUser", p => ArgsSetUser(p, nombre, t, a, amortiguamiento), errores) is { } r1)
                {
                    if (r1 == 0)
                    {
                        res[i] = new Resultado(nombre, true, $"{t.Length} puntos");
                        continue;
                    }

                    errores.Add($"SetUser devolvió {r1}");
                }
                else if (archivo is not null && File.Exists(archivo)
                         && Llamar(rs, "SetFromFile", p => ArgsSetFromFile(p, nombre, archivo, amortiguamiento), errores) is { } r2)
                {
                    if (r2 == 0)
                    {
                        res[i] = new Resultado(nombre, true, $"{t.Length} puntos (desde {Path.GetFileName(archivo)})");
                        continue;
                    }

                    errores.Add($"SetFromFile devolvió {r2}");
                }
            }

            // Lo que falte (en ETABS, todo): por la tabla del programa.
            notas[i] = string.Join(" | ", errores);
            porTabla.Add(i);
        }

        if (porTabla.Count > 0)
        {
            var carga = EspectrosPorTabla.Cargar(cx, porTabla.Select(i => (lista[i].Nombre, lista[i].Periodos, lista[i].Ordenadas)).ToList(), amortiguamiento);

            foreach (var i in porTabla)
            {
                var (nombre, t, _, _) = lista[i];

                if (!carga.Ok)
                {
                    res[i] = new Resultado(nombre, false, carga.Mensaje + (notas[i].Length > 0 ? " (antes: " + notas[i] + ")" : string.Empty));
                    continue;
                }

                // Lo que dice el programa que quedo, leido de vuelta.
                var leidos = carga.PuntosLeidos.GetValueOrDefault(nombre);
                var comprobado = leidos switch
                {
                    null => string.Empty,
                    var n when n == t.Length => $"; {cx.NombreDelDestino} la lee con {n} puntos",
                    var n => $"; ojo: {cx.NombreDelDestino} la lee con {n} puntos",
                };
                res[i] = new Resultado(nombre, true, $"{t.Length} puntos, {carga.Mensaje}{comprobado}");
            }
        }

        return res.Select(r => r!).ToList();
    }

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
