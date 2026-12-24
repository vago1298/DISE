using System.Globalization;

namespace CadLink.Etabs;

/// <summary>
/// Carga funciones de espectro de respuesta por la tabla de la base de datos del programa
/// (<c>SapModel.DatabaseTables</c>), como «Edit > Interactive Database Editing» de ETABS.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué así en ETABS.</b> La OAPI de ETABS no trae <c>FuncRS.SetUser</c> ni
/// <c>FuncRS.SetFromFile</c>: su <c>cFunctionRS</c> solo tiene las funciones NTC 2008 y 2018
/// (italianas). SAP2000 sí las trae. Por eso CadLink decía «la OAPI no trae SetUser ni
/// SetFromFile» con ETABS abierto y conectado. La vía que sí existe es la tabla
/// <c>Functions - Response Spectrum - User Defined</c>, con los campos <c>Name</c>,
/// <c>Period</c>, <c>Value</c>, <c>DampRatio</c> y <c>GUID</c>: un renglón por punto, el
/// nombre en cada renglón y el amortiguamiento en el primero de cada función (así la escriben
/// los ejemplos públicos verificados con ETABS 22 y 23).
/// </para>
/// <para>
/// <b>Las demás funciones del modelo no se tocan.</b> Al aplicar la tabla, el programa toma lo
/// que trae la tabla. Por eso primero se lee la tabla completa (GetTableForEditingArray), se
/// quitan solo los renglones de las funciones que se van a cargar (si ya existían, se
/// reemplazan) y se vuelve a mandar con todo lo demás igual, renglón por renglón.
/// </para>
/// <para>
/// <b>Lo que puede variar entre versiones</b> se busca y no se supone: si la tabla no se llama
/// así, se busca entre las del programa (GetAllTables) una de espectros «User»; los campos se
/// ubican por su nombre. El amortiguamiento va como el programa tiene las demás funciones (en
/// el primer renglón o en todos); si no tiene ninguna de varios puntos y no acepta la tabla con
/// el amortiguamiento en el primero, se manda otra vez con el amortiguamiento en todos. Al final
/// se lee cada función (Func.GetValues) para comprobar cuántos puntos quedaron.
/// </para>
/// <para>
/// Con el modelo bloqueado (ya se corrió el análisis) el programa no acepta la tabla: quien
/// llama pregunta antes de desbloquearlo (<see cref="EspectrosCsi.Bloqueado"/>).
/// </para>
/// </remarks>
public static class EspectrosPorTabla
{
    /// <summary>La tabla de ETABS para las funciones de espectro definidas por el usuario.</summary>
    public const string Tabla = "Functions - Response Spectrum - User Defined";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Dónde está cada dato en los renglones de la tabla (-1: la tabla no lo trae).</summary>
    public sealed record Columnas(int Nombre, int Periodo, int Valor, int Amortiguamiento);

    /// <summary>
    /// Cómo le fue. Si se cargó: la tabla usada y, por función, cuántos puntos tiene ahora en el
    /// programa (null si no se pudo leer). Si no: el motivo.
    /// </summary>
    public sealed record Carga(bool Ok, string Mensaje, string? TablaUsada, IReadOnlyDictionary<string, int?> PuntosLeidos);

    /// <summary>Ubica las columnas por el nombre del campo (Name, Period, Value, DampRatio, o parecidos).</summary>
    public static Columnas? Buscar(IReadOnlyList<string> campos)
    {
        int Indice(Func<string, bool> criterio)
        {
            for (var i = 0; i < campos.Count; i++)
            {
                if (criterio((campos[i] ?? string.Empty).Trim().ToLowerInvariant()))
                {
                    return i;
                }
            }

            return -1;
        }

        var nombre = Indice(c => c == "name");

        if (nombre < 0)
        {
            nombre = Indice(c => c.Contains("name", StringComparison.Ordinal) && !c.Contains("file", StringComparison.Ordinal));
        }

        var periodo = Indice(c => c.Contains("period", StringComparison.Ordinal));
        var valor = Indice(c => c == "value");

        if (valor < 0)
        {
            valor = Indice(c => c.Contains("accel", StringComparison.Ordinal) || (c.Contains("value", StringComparison.Ordinal) && !c.Contains("period", StringComparison.Ordinal)));
        }

        var amort = Indice(c => c.Contains("damp", StringComparison.Ordinal));
        return nombre < 0 || periodo < 0 || valor < 0 || new[] { nombre, periodo, valor }.Distinct().Count() < 3
            ? null
            : new Columnas(nombre, periodo, valor, amort);
    }

    /// <summary>
    /// Cómo pone el programa el amortiguamiento en las funciones que ya tiene: true si lo repite
    /// en todos los renglones, false si solo en el primero de cada una, null si no se sabe (no
    /// hay funciones de más de un punto, o la tabla no trae ese campo).
    /// </summary>
    public static bool? AmortiguamientoEnCadaRenglon(IReadOnlyList<string> campos, IReadOnlyList<string> datos, Columnas col)
    {
        var nc = campos.Count;

        if (col.Amortiguamiento < 0 || nc == 0)
        {
            return null;
        }

        var anterior = string.Empty;
        bool? res = null;

        for (var r = 0; r + nc <= datos.Count; r += nc)
        {
            var nombre = (datos[r + col.Nombre] ?? string.Empty).Trim();
            var sigue = nombre.Length == 0 || string.Equals(nombre, anterior, StringComparison.OrdinalIgnoreCase);

            if (sigue && anterior.Length > 0)
            {
                // Un renglon que sigue a otro de la misma funcion: ¿trae el amortiguamiento?
                if (string.IsNullOrWhiteSpace(datos[r + col.Amortiguamiento]))
                {
                    return false;
                }

                res = true;
            }

            if (nombre.Length > 0)
            {
                anterior = nombre;
            }
        }

        return res;
    }

    /// <summary>Un número como lo lee el programa en sus tablas: punto decimal, sin exponente.</summary>
    public static string Numero(double x) => x.ToString("0.############", Inv);

    /// <summary>
    /// Los datos nuevos de la tabla: los renglones que ya tenía, sin los de las funciones que se
    /// cargan (un renglón sin nombre es de la función del renglón anterior), y después los de
    /// esas funciones, un renglón por punto. El amortiguamiento va en el primer renglón de cada
    /// función o, con «amortiguamientoEnCadaRenglon», en todos.
    /// </summary>
    public static string[] Combinar(IReadOnlyList<string> campos, IReadOnlyList<string> datos, Columnas col,
        IReadOnlyList<(string Nombre, double[] Periodos, double[] Ordenadas)> funciones, double amortiguamiento,
        bool amortiguamientoEnCadaRenglon, out int renglones)
    {
        var nc = campos.Count;
        var nuestras = new HashSet<string>(funciones.Select(f => f.Nombre.Trim()), StringComparer.OrdinalIgnoreCase);
        var res = new List<string>(datos.Count + funciones.Sum(f => f.Periodos.Length) * nc);
        var actual = string.Empty;
        renglones = 0;

        for (var r = 0; r + nc <= datos.Count; r += nc)
        {
            var nombre = (datos[r + col.Nombre] ?? string.Empty).Trim();

            if (nombre.Length > 0)
            {
                actual = nombre;
            }

            if (nuestras.Contains(actual))
            {
                continue;
            }

            for (var c = 0; c < nc; c++)
            {
                res.Add(datos[r + c] ?? string.Empty);
            }

            renglones++;
        }

        foreach (var (nombre, t, a) in funciones)
        {
            for (var k = 0; k < t.Length; k++)
            {
                var renglon = new string[nc];
                Array.Fill(renglon, string.Empty);
                renglon[col.Nombre] = nombre;
                renglon[col.Periodo] = Numero(t[k]);
                renglon[col.Valor] = Numero(a[k]);

                if (col.Amortiguamiento >= 0 && (k == 0 || amortiguamientoEnCadaRenglon))
                {
                    renglon[col.Amortiguamiento] = Numero(amortiguamiento);
                }

                res.AddRange(renglon);
                renglones++;
            }
        }

        return res.ToArray();
    }

    /// <summary>Carga las funciones por la tabla del programa (todas juntas, en una sola vez).</summary>
    public static Carga Cargar(EtabsConnection cx, IReadOnlyList<(string Nombre, double[] Periodos, double[] Ordenadas)> funciones,
        double amortiguamiento)
    {
        var vacio = new Dictionary<string, int?>();
        var db = Com.TryGet(cx.SapModel, "DatabaseTables");

        if (db is null)
        {
            return new Carga(false, $"la OAPI de {cx.NombreDelDestino} no trae las tablas de la base de datos (DatabaseTables)", null, vacio);
        }

        var motivos = new List<string>();

        foreach (var clave in Claves(db))
        {
            var leida = Leer(db, clave);

            if (leida is not { } t)
            {
                motivos.Add($"la tabla «{clave}» no respondió");
                continue;
            }

            if (Buscar(t.NombresDeCampo) is not { } col)
            {
                Cancelar(db);
                motivos.Add($"la tabla «{clave}» no trae nombre, periodo y valor (campos: {string.Join(", ", t.NombresDeCampo)})");
                continue;
            }

            // Como el programa escribe las funciones que ya tiene: el amortiguamiento en el primer
            // renglon de cada una (lo normal) o en todos. Si no se sabe (no tiene funciones de
            // varios puntos) y no la acepta en el primero, en todos.
            string? error = null;
            var formas = AmortiguamientoEnCadaRenglon(t.NombresDeCampo, t.Datos, col) is { } sabido
                ? new[] { sabido }
                : col.Amortiguamiento < 0 ? new[] { false } : new[] { false, true };

            foreach (var enCadaRenglon in formas)
            {
                if (error is not null)
                {
                    // La segunda vuelta empieza otra vez desde la tabla del programa.
                    if (Leer(db, clave) is not { } otra)
                    {
                        break;
                    }

                    t = otra;
                }

                var datos = Combinar(t.NombresDeCampo, t.Datos, col, funciones, amortiguamiento, enCadaRenglon, out var renglones);
                error = Aplicar(db, clave, t.Version, t.NombresDeCampo.ToArray(), datos, renglones);

                if (error is null)
                {
                    return new Carga(true, $"por la tabla «{clave}»", clave, Comprobar(cx, funciones));
                }
            }

            motivos.Add($"{cx.NombreDelDestino} no aceptó la tabla «{clave}»: {error}");

            // Si la tabla se encontro pero no se acepto, otra tabla no lo va a arreglar.
            break;
        }

        return new Carga(false, motivos.Count > 0 ? string.Join("; ", motivos) : "no se encontró la tabla de espectros del usuario", null, vacio);
    }

    /// <summary>La tabla conocida y, si el programa la llama distinto, las de espectros «User» que tenga.</summary>
    private static IEnumerable<string> Claves(object db)
    {
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Tabla };
        yield return Tabla;

        // GetAllTables trae tambien las vacias (un modelo sin funciones del usuario); las
        // versiones viejas solo tienen GetAvailableTables.
        (string, int, object?)[] pedido =
        {
            ("NumberTables", 0, 0), ("TableKey", 1, Array.Empty<string>()), ("TableName", 2, Array.Empty<string>()),
            ("ImportType", 3, Array.Empty<int>()), ("IsEmpty", 4, Array.Empty<bool>()),
        };
        var todas = Com.CallConNombres(db, "GetAllTables", pedido) is { Codigo: 0 } t0 ? t0 : Com.CallConNombres(db, "GetAvailableTables", pedido[..4]);

        if (todas is not { Codigo: 0 } r || !r.Salidas.TryGetValue("TableKey", out var v) || v is not string[] claves)
        {
            yield break;
        }

        foreach (var c in claves.Where(c => c is not null).OrderByDescending(c => c.Contains("Function", StringComparison.OrdinalIgnoreCase)))
        {
            var l = c.ToLowerInvariant();

            if ((l.Contains("spectrum", StringComparison.Ordinal) || l.Contains(" rs ", StringComparison.Ordinal) || l.Contains("- rs -", StringComparison.Ordinal))
                && l.Contains("user", StringComparison.Ordinal) && !l.Contains("case", StringComparison.Ordinal) && vistas.Add(c))
            {
                yield return c;
            }
        }
    }

    private readonly record struct TablaLeida(int Version, IReadOnlyList<string> NombresDeCampo, IReadOnlyList<string> Datos);

    /// <summary>La tabla para editarla (abre la edicion en el programa: si no se aplica, hay que cancelarla).</summary>
    private static TablaLeida? Leer(object db, string clave)
    {
        var r = Com.CallConNombres(db, "GetTableForEditingArray",
            ("TableKey", 0, clave), ("GroupName", 1, string.Empty), ("TableVersion", 2, 0),
            ("FieldsKeysIncluded", 3, Array.Empty<string>()), ("NumberRecords", 4, 0), ("TableData", 5, Array.Empty<string>()));

        if (r is not { Codigo: 0 } ok)
        {
            // Por si el programa dejo la edicion abierta aunque no entrego la tabla.
            Cancelar(db);
            return null;
        }

        var campos = Com.AsStrings(ok.Salidas.GetValueOrDefault("FieldsKeysIncluded"));
        var datos = Com.AsStrings(ok.Salidas.GetValueOrDefault("TableData"));
        var version = ok.Salidas.GetValueOrDefault("TableVersion") is { } v ? Convert.ToInt32(v, Inv) : 0;

        if (campos.Length == 0)
        {
            // Sin renglones algunas versiones no dicen los campos: se piden aparte (la tabla esta
            // vacia, asi que no hay nada que conservar).
            var f = Com.CallConNombres(db, "GetAllFieldsInTable",
                ("TableKey", 0, clave), ("TableVersion", 1, 0), ("NumberFields", 2, 0), ("FieldKey", 3, Array.Empty<string>()),
                ("FieldName", 4, Array.Empty<string>()), ("Description", 5, Array.Empty<string>()), ("UnitsString", 6, Array.Empty<string>()),
                ("IsImportable", 7, Array.Empty<bool>()));

            if (f is not { Codigo: 0 } fo || datos.Length > 0)
            {
                Cancelar(db);
                return null;
            }

            campos = Com.AsStrings(fo.Salidas.GetValueOrDefault("FieldKey"));
            version = fo.Salidas.GetValueOrDefault("TableVersion") is { } fv ? Convert.ToInt32(fv, Inv) : version;

            if (campos.Length == 0)
            {
                Cancelar(db);
                return null;
            }
        }

        return new TablaLeida(version, campos, datos);
    }

    /// <summary>Manda la tabla y la aplica. null si se aceptó; si no, el motivo (y se cancela la edición).</summary>
    private static string? Aplicar(object db, string clave, int version, string[] campos, string[] datos, int renglones)
    {
        var s = Com.CallConNombres(db, "SetTableForEditingArray",
            ("TableKey", 0, clave), ("TableVersion", 1, version), ("FieldsKeysIncluded", 2, campos),
            ("NumberRecords", 3, renglones), ("TableData", 4, datos));

        if (s is not { Codigo: 0 })
        {
            Cancelar(db);
            return s is { } x ? $"SetTableForEditingArray devolvió {x.Codigo}" : "no se pudo llamar a SetTableForEditingArray";
        }

        var a = Com.CallConNombres(db, "ApplyEditedTables",
            ("FillImportLog", 0, true), ("NumFatalErrors", 1, 0), ("NumErrorMsgs", 2, 0), ("NumWarnMsgs", 3, 0),
            ("NumInfoMsgs", 4, 0), ("ImportLog", 5, string.Empty));

        if (a is not { } ap)
        {
            Cancelar(db);
            return "no se pudo llamar a ApplyEditedTables";
        }

        int Num(string n) => ap.Salidas.GetValueOrDefault(n) is { } v ? Convert.ToInt32(v, Inv) : 0;
        var fatales = Num("NumFatalErrors");
        var errores = Num("NumErrorMsgs");

        if (ap.Codigo == 0 && fatales == 0 && errores == 0)
        {
            return null;
        }

        Cancelar(db);
        var bitacora = (ap.Salidas.GetValueOrDefault("ImportLog") as string ?? string.Empty).Replace("\r", " ").Replace('\n', ' ').Trim();
        bitacora = System.Text.RegularExpressions.Regex.Replace(bitacora, @"\s+", " ");
        return $"{fatales} errores graves y {errores} errores" + (ap.Codigo != 0 ? $" (devolvió {ap.Codigo})" : string.Empty)
               + (bitacora.Length > 0 ? ": " + (bitacora.Length > 400 ? bitacora[..400] + "…" : bitacora) : string.Empty);
    }

    private static void Cancelar(object db)
    {
        try
        {
            Com.CallConNombres(db, "CancelTableEditing");
        }
        catch (Exception ex) when (ex is EtabsException or InvalidOperationException)
        {
            // Cancelar es limpieza: si no se puede, no cambia lo que se informa.
        }
    }

    /// <summary>Cuántos puntos tiene ahora cada función en el programa (Func.GetValues), o null si no se pudo leer.</summary>
    private static Dictionary<string, int?> Comprobar(EtabsConnection cx, IReadOnlyList<(string Nombre, double[] Periodos, double[] Ordenadas)> funciones)
    {
        var res = new Dictionary<string, int?>(StringComparer.Ordinal);
        var func = Com.TryGet(cx.SapModel, "Func");

        foreach (var (nombre, _, _) in funciones)
        {
            int? n = null;

            if (func is not null && Com.CallConNombres(func, "GetValues",
                    ("Name", 0, nombre), ("NumberItems", 1, 0), ("MyTime", 2, Array.Empty<double>()), ("Value", 3, Array.Empty<double>())) is { Codigo: 0 } r)
            {
                n = r.Salidas.GetValueOrDefault("NumberItems") is { } v ? Convert.ToInt32(v, Inv) : null;
            }

            res[nombre] = n;
        }

        return res;
    }
}
