using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LA API DE ETABS Y SAP2000 DESDE UNA MACRO
//
//  Las macros hablan con ETABS como en Excel:
//      Set myHelper = New ETABSv1.Helper
//      Set myETABSObject = myHelper.GetObject("CSI.ETABS.API.ETABSObject")
//      Set mySapModel = myETABSObject.SapModel
//      ret = mySapModel.Story.GetStories(nStories, sNames, sElev, ...)   ' ByRef: salen llenos
//  CadLink lo hace con la misma libreria que usa Excel (ETABSv1.dll, la del ETABS abierto, que
//  carga CadLink.Etabs) y por reflexion: cada objeto se recuerda junto con la INTERFAZ de la que
//  salio (cSapModel, cStory...), porque los objetos de ETABS llegan como un COM sin tipo y los
//  miembros hay que pedirselos a la interfaz que los declara (ver CadLink.Etabs/ComLateBinding.cs:
//  es la leccion de «el lector reportaba cero puntos con el modelo abierto»).
//
//  Los argumentos ByRef se escriben de vuelta en las variables de la macro (como VBA), con los
//  arreglos de .NET convertidos a arreglos de VBA (limite 0) y al reves. Las enumeraciones de la
//  API (eUnits, eItemType) entran como el numero que escribe la macro.
//
//  Cada llamada a ETABS o SAP2000 va con reloj (EsperaDeOtroPrograma): si el programa no contesta,
//  CadLink lo dice, pregunta si seguir esperando y «Detener macro» deja de esperar.
// ============================================================================

/// <summary>Un objeto de otro programa (ETABS, SAP2000) con la interfaz por la que se le habla.</summary>
public sealed class ObjetoExterno
{
    public ObjetoExterno(object real, Type? interfaz)
    {
        Real = real;
        Interfaz = interfaz;
    }

    public object Real { get; }

    public Type? Interfaz { get; set; }

    public string NombreDeTipo => Interfaz?.Name ?? Real.GetType().Name;

    public override string ToString() => NombreDeTipo;
}

/// <summary>Llama a los miembros de un ObjetoExterno por reflexion.</summary>
public sealed class PuenteNet
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly ConcurrentDictionary<(Type, string), MemberInfo[]> _cache = new();

    /// <summary>Las interfaces de la libreria que declaran un miembro (para objetos que llegaron sin tipo conocido).</summary>
    public Func<string, IEnumerable<Type>>? QuienDeclara { get; set; }

    /// <summary>Lo que se hizo (para el diagnostico, como la bitacora de CadLink.Etabs).</summary>
    public List<string> Bitacora { get; } = new();

    /// <summary>Quien dice que ETABS no contesta y pregunta si seguir esperando (el anfitrion de la macro).</summary>
    public IAnfitrionVba? Anfitrion { get; set; }

    /// <summary>«Detener macro»: deja de esperar a ETABS (EsperaDeOtroPrograma).</summary>
    public CancellationToken Detener { get; set; }

    public object? Leer(ObjetoExterno o, string miembro, ArgsVba args)
    {
        if (miembro.Length == 0)
        {
            miembro = "Item";
        }

        Exception? ultimo = null;

        foreach (var tipo in Tipos(o))
        {
            var ms = Miembros(tipo, miembro);

            // Propiedad.
            foreach (var p in ms.OfType<PropertyInfo>())
            {
                var idx = p.GetIndexParameters();

                if (idx.Length != args.Count && !(idx.Length == 0 && args.Count > 0))
                {
                    continue;
                }

                try
                {
                    object? v;

                    if (idx.Length == 0)
                    {
                        v = EsperaDeOtroPrograma.Llamar(this, o, p.Name, () => p.GetValue(o.Real));

                        if (args.Count > 0)
                        {
                            // «obj.Lista(3)»: la propiedad es un arreglo o una coleccion.
                            return Indexar(ANet0(v, p.PropertyType), args);
                        }
                    }
                    else
                    {
                        var indices = idx.Select((q, i) => AlTipo(args[i], q.ParameterType)).ToArray();
                        v = EsperaDeOtroPrograma.Llamar(this, o, p.Name, () => p.GetValue(o.Real, indices));
                    }

                    return AVba(v, p.PropertyType);
                }
                catch (Exception ex) when (ex is TargetInvocationException or InvalidCastException or ArgumentException or TargetException)
                {
                    ultimo = ex;
                }
            }

            // Metodo: primero los que piden justo esos argumentos.
            foreach (var m in ms.OfType<MethodInfo>().Where(m => m.GetParameters().Length >= args.Count)
                         .OrderBy(m => m.GetParameters().Length - args.Count))
            {
                try
                {
                    return Invocar(o, m, args);
                }
                catch (ErrorVba)
                {
                    throw;
                }
                catch (Exception ex) when (ex is InvalidCastException or ArgumentException or TargetException or TargetParameterCountException or FormatException or OverflowException)
                {
                    ultimo = ex;
                }
            }
        }

        if (ultimo is not null)
        {
            Bitacora.Add($"{o.NombreDeTipo}.{miembro}: {ultimo.GetType().Name}: {ultimo.Message}");
            throw new ErrorVba(13, $"No coinciden los tipos al llamar {o.NombreDeTipo}.{miembro} ({ultimo.Message})");
        }

        throw new ErrorVba(438, $"El objeto no admite esta propiedad o método ({o.NombreDeTipo}.{miembro})");
    }

    public void Escribir(ObjetoExterno o, string miembro, ArgsVba args, object? valor)
    {
        foreach (var tipo in Tipos(o))
        {
            foreach (var p in Miembros(tipo, miembro).OfType<PropertyInfo>())
            {
                if (!p.CanWrite)
                {
                    continue;
                }

                try
                {
                    var nuevo = AlTipo(valor, p.PropertyType);
                    EsperaDeOtroPrograma.Llamar(this, o, p.Name, () =>
                    {
                        p.SetValue(o.Real, nuevo);
                        return null;
                    });
                    return;
                }
                catch (Exception ex) when (ex is TargetInvocationException or InvalidCastException or ArgumentException)
                {
                    throw new ErrorVba(440, Desenvolver(ex).Message);
                }
            }
        }

        throw new ErrorVba(438, $"El objeto no admite esta propiedad o método ({o.NombreDeTipo}.{miembro})");
    }

    /// <summary>For Each sobre un objeto externo (una coleccion de .NET).</summary>
    public IEnumerable<object?> Elementos(ObjetoExterno o)
    {
        if (o.Real is IEnumerable e)
        {
            foreach (var x in e)
            {
                yield return AVba(x, typeof(object));
            }
        }
        else
        {
            throw new ErrorVba(438);
        }
    }

    private IEnumerable<Type> Tipos(ObjetoExterno o)
    {
        var vistos = new HashSet<Type>();

        if (o.Interfaz is { } i)
        {
            foreach (var t in ConSusBases(i))
            {
                if (vistos.Add(t))
                {
                    yield return t;
                }
            }
        }

        foreach (var t in ConSusBases(o.Real.GetType()))
        {
            if (vistos.Add(t))
            {
                yield return t;
            }
        }
    }

    /// <summary>El tipo y sus interfaces (las interfaces no heredan los miembros en la reflexion).</summary>
    private static IEnumerable<Type> ConSusBases(Type t)
    {
        yield return t;

        Type[] interfaces;

        try
        {
            interfaces = t.GetInterfaces();
        }
        catch (Exception ex) when (ex is TypeLoadException or NotSupportedException)
        {
            yield break;
        }

        foreach (var i in interfaces)
        {
            yield return i;
        }
    }

    private MemberInfo[] Miembros(Type t, string nombre) => _cache.GetOrAdd((t, nombre.ToLowerInvariant()), k =>
    {
        try
        {
            return k.Item1.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                .Where(m => string.Equals(m.Name, nombre, StringComparison.OrdinalIgnoreCase) && m is MethodInfo or PropertyInfo)
                .ToArray();
        }
        catch (Exception ex) when (ex is TypeLoadException or NotSupportedException)
        {
            return Array.Empty<MemberInfo>();
        }
    });

    /// <summary>
    /// El miembro no esta en el tipo conocido del objeto: las interfaces de la libreria que lo
    /// declaran (un objeto de ETABS que llego sin tipo, como el de GetObject sin Helper).
    /// </summary>
    public object? LeerSinTipo(ObjetoExterno o, string miembro, ArgsVba args)
    {
        try
        {
            return Leer(o, miembro, args);
        }
        catch (ErrorVba e) when (e.Numero == 438 && QuienDeclara is not null)
        {
            foreach (var t in QuienDeclara(miembro))
            {
                try
                {
                    var conTipo = new ObjetoExterno(o.Real, t);
                    var r = Leer(conTipo, miembro, args);
                    o.Interfaz ??= t;
                    return r;
                }
                catch (ErrorVba)
                {
                    // otra interfaz
                }
            }

            throw;
        }
    }

    private object? Invocar(ObjetoExterno o, MethodInfo m, ArgsVba args)
    {
        var ps = m.GetParameters();
        var valores = new object?[ps.Length];

        for (var i = 0; i < ps.Length; i++)
        {
            var dado = i < args.Count ? args[i] : Ausente.Valor;

            if (args.NombreDe(i) is not null)
            {
                dado = Ausente.Valor;
            }

            // Por nombre: «Item:=...».
            for (var k = 0; k < args.Count; k++)
            {
                if (args.NombreDe(k) is { } n && string.Equals(n, ps[i].Name, StringComparison.OrdinalIgnoreCase))
                {
                    dado = args[k];
                }
            }

            if (dado is Ausente)
            {
                valores[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : Neutro(ps[i].ParameterType);
                continue;
            }

            valores[i] = AlTipo(dado, ps[i].ParameterType);
        }

        object? r;

        try
        {
            r = EsperaDeOtroPrograma.Llamar(this, o, m.Name, () => m.Invoke(o.Real, valores));
        }
        catch (TargetInvocationException ex)
        {
            var e = Desenvolver(ex);
            Bitacora.Add($"{o.NombreDeTipo}.{m.Name}: {e.GetType().Name}: {e.Message}");

            if (e is InvalidCastException)
            {
                // QueryInterface fallo: esta interfaz no es la del objeto; que pruebe otra.
                throw new InvalidCastException(e.Message, e);
            }

            throw new ErrorVba(e.HResult is < 0 and not -2146233088 ? e.HResult : 440, $"{o.NombreDeTipo}.{m.Name}: {e.Message}");
        }

        // Los ByRef: de vuelta a las variables de la macro.
        if (args.Refs is { } refs)
        {
            for (var i = 0; i < ps.Length && i < refs.Length; i++)
            {
                if (ps[i].ParameterType.IsByRef && refs[i] is { } variable)
                {
                    var t = ps[i].ParameterType.GetElementType() ?? typeof(object);
                    var v = AVba(valores[i], t);

                    if (variable.Tipo is TipoVba.Variant or TipoVba.Object || v is ArregloVba)
                    {
                        variable.Valor = v;

                        if (v is ArregloVba)
                        {
                            variable.EsArreglo = variable.EsArreglo || variable.Tipo != TipoVba.Variant;
                        }
                    }
                    else
                    {
                        variable.Valor = Vba.Convertir(v, variable.Tipo);
                    }
                }
            }
        }

        return m.ReturnType == typeof(void) ? null : AVba(r, m.ReturnType);
    }

    private static Exception Desenvolver(Exception ex)
    {
        while (ex is TargetInvocationException && ex.InnerException is not null)
        {
            ex = ex.InnerException;
        }

        return ex;
    }

    private static object? Neutro(Type t)
    {
        if (t.IsByRef)
        {
            t = t.GetElementType() ?? t;
        }

        if (t.IsArray || !t.IsValueType)
        {
            return t == typeof(string) ? string.Empty : t == typeof(object) ? Type.Missing : null;
        }

        return Activator.CreateInstance(t);
    }

    // ------------------------------------------------------------------ conversiones

    /// <summary>Un valor de la macro como lo pide un parametro de .NET.</summary>
    public static object? AlTipo(object? v, Type t)
    {
        if (t.IsByRef)
        {
            t = t.GetElementType() ?? t;
        }

        if (v is ObjetoExterno x)
        {
            return x.Real;
        }

        if (t == typeof(object))
        {
            return ANetNatural(v);
        }

        v = Vba.Simple(v);

        if (t.IsArray)
        {
            if (v is null || v is ArregloVba { Dimensiones: 0 })
            {
                return null;
            }

            if (v is not ArregloVba a)
            {
                throw new InvalidCastException($"se esperaba un arreglo de {t.GetElementType()?.Name}");
            }

            var et = t.GetElementType()!;

            if (t.GetArrayRank() == 1)
            {
                var r = Array.CreateInstance(et, a.Datos.Length);

                for (var i = 0; i < a.Datos.Length; i++)
                {
                    r.SetValue(AlTipo(a.Datos[i], et), i);
                }

                return r;
            }

            if (t.GetArrayRank() == 2 && a.Dimensiones == 2)
            {
                var r = Array.CreateInstance(et, a.Largo[0], a.Largo[1]);

                for (var i = 0; i < a.Largo[0]; i++)
                {
                    for (var j = 0; j < a.Largo[1]; j++)
                    {
                        r.SetValue(AlTipo(a.Datos[i + (j * a.Largo[0])], et), i, j);
                    }
                }

                return r;
            }

            throw new InvalidCastException("arreglo de dimensiones distintas");
        }

        if (t.IsEnum)
        {
            return v is string s && Enum.TryParse(t, s, true, out var en) ? en : Enum.ToObject(t, Vba.ALong(v));
        }

        if (t == typeof(int))
        {
            return Vba.ALong(v);
        }

        if (t == typeof(double))
        {
            return Vba.ADouble(v);
        }

        if (t == typeof(string))
        {
            return v is null ? string.Empty : Vba.ACadena(v);
        }

        if (t == typeof(bool))
        {
            return Vba.ABooleano(v);
        }

        if (t == typeof(short))
        {
            return Vba.AInteger(v);
        }

        if (t == typeof(long))
        {
            return v is long l ? l : Vba.Redondear(Vba.ADouble(v));
        }

        if (t == typeof(float))
        {
            return (float)Vba.ADouble(v);
        }

        if (t == typeof(byte))
        {
            return (byte)Vba.ALong(v);
        }

        if (t == typeof(decimal))
        {
            return (decimal)Vba.ADouble(v);
        }

        if (t == typeof(DateTime))
        {
            return Vba.AFecha(v);
        }

        if (v is null || v is Nada)
        {
            return null;
        }

        if (t.IsInstanceOfType(v))
        {
            return v;
        }

        return Convert.ChangeType(v, t, Inv);
    }

    /// <summary>Un valor de la macro tal cual a .NET (para un parametro «object»).</summary>
    private static object? ANetNatural(object? v)
    {
        v = Vba.Simple(v);

        return v switch
        {
            null or Nada or Ausente => null,
            Nulo => DBNull.Value,
            ArregloVba a when a.Dimensiones == 1 => a.Datos.Select(ANetNatural).ToArray(),
            ArregloVba a when a.Dimensiones == 2 => ANet2(a),
            ObjetoExterno x => x.Real,
            _ => v,
        };
    }

    private static object?[,] ANet2(ArregloVba a)
    {
        var r = new object?[a.Largo[0], a.Largo[1]];

        for (var i = 0; i < a.Largo[0]; i++)
        {
            for (var j = 0; j < a.Largo[1]; j++)
            {
                r[i, j] = ANetNatural(a.Datos[i + (j * a.Largo[0])]);
            }
        }

        return r;
    }

    private static object? ANet0(object? v, Type t) => AVba(v, t);

    private static object? Indexar(object? v, ArgsVba args)
    {
        if (v is ArregloVba a)
        {
            var idx = new int[args.Count];

            for (var i = 0; i < idx.Length; i++)
            {
                idx[i] = Vba.ALong(args[i]);
            }

            return a[idx];
        }

        throw new ErrorVba(13);
    }

    /// <summary>Un valor de .NET como lo ve la macro: arreglos de limite 0, enumeraciones como numero, objetos con su tipo.</summary>
    public static object? AVba(object? v, Type declarado)
    {
        if (declarado.IsByRef)
        {
            declarado = declarado.GetElementType() ?? declarado;
        }

        switch (v)
        {
            case null:
                return declarado == typeof(string) ? string.Empty : declarado.IsArray ? new ArregloVba(Array.Empty<int>(), Array.Empty<int>(), TipoVba.Variant, null, null) : declarado.IsValueType || declarado == typeof(object) ? null : Nada.Valor;
            case DBNull:
                return Nulo.Valor;
            case string or int or double or bool or short or long or float or byte or decimal or DateTime:
                return v;
            case Enum e:
                return Convert.ToInt32(e, Inv);
            case uint u:
                return (double)u;
            case ushort us:
                return (int)us;
            case sbyte sb:
                return (short)sb;
            case ulong ul:
                return (double)ul;
            case char c:
                return c.ToString();
            case Array arr:
            {
                var et = arr.GetType().GetElementType() ?? typeof(object);
                var tipo = TipoDeElemento(et);

                if (arr.Rank == 1)
                {
                    var a = new ArregloVba(new[] { arr.GetLowerBound(0) }, new[] { arr.Length }, tipo, null, null);

                    for (var i = 0; i < arr.Length; i++)
                    {
                        a.Datos[i] = AVba(arr.GetValue(arr.GetLowerBound(0) + i), et);
                    }

                    return a;
                }

                if (arr.Rank == 2)
                {
                    var a = new ArregloVba(new[] { arr.GetLowerBound(0), arr.GetLowerBound(1) }, new[] { arr.GetLength(0), arr.GetLength(1) }, tipo, null, null);

                    for (var i = 0; i < arr.GetLength(0); i++)
                    {
                        for (var j = 0; j < arr.GetLength(1); j++)
                        {
                            a.Datos[i + (j * arr.GetLength(0))] = AVba(arr.GetValue(arr.GetLowerBound(0) + i, arr.GetLowerBound(1) + j), et);
                        }
                    }

                    return a;
                }

                throw new ErrorVba(13);
            }

            case IObjetoVba or ObjetoExterno:
                return v;
            default:
                return new ObjetoExterno(v, declarado == typeof(object) || !(declarado.IsInterface || declarado.IsClass) ? null : declarado);
        }
    }

    private static TipoVba TipoDeElemento(Type t)
    {
        if (t == typeof(string))
        {
            return TipoVba.String;
        }

        if (t == typeof(double))
        {
            return TipoVba.Double;
        }

        if (t == typeof(int) || t.IsEnum)
        {
            return TipoVba.Long;
        }

        if (t == typeof(bool))
        {
            return TipoVba.Boolean;
        }

        if (t == typeof(short))
        {
            return TipoVba.Integer;
        }

        if (t == typeof(float))
        {
            return TipoVba.Single;
        }

        if (t == typeof(byte))
        {
            return TipoVba.Byte;
        }

        return TipoVba.Variant;
    }
}
