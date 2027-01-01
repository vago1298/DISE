using System.Globalization;
using System.Text;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LOS DESPLAZAMIENTOS DE ETABS O SAP2000 DESDE UNA MACRO DE CADLINK: CreateObject("CadLink.Desplazamientos")
//
//  El modulo de CadLink de DESPLAZAMIENTOS HORIZONTALES (CadLinkDesplazamientos.bas) habla con ETABS o con SAP2000 por su API (como
//  toda macro: el interprete, ObjetosCsi y el modo de conexion ETABS 21 / ETABS 22+ de la App) y le pasa a este objeto lo que le
//  contestan, tal cual (los arreglos de JointDispl, los nombres de los casos): aqui se hace lo que en VBA tardaria (buscar los nombres
//  con sus variantes, la envolvente de cada nudo, pasar a metros y a milimetros) y se guarda en la parte de CadLink de la copia
//  (LibroCalculo.Desplazamientos.cs), nunca en una hoja:
//
//      Set d = CreateObject("CadLink.Desplazamientos")
//      d.Empezar "ETABS", version, archivo, unidadesDeAntes, unidadesDeLectura
//      d.Lista casos, combos                       ' los nombres del modelo
//      r = d.Buscar("servicio-x")                  ' «combo|SERVICIO X», «caso|SX_DIN» o "" (y d.Faltan lo dice)
//      d.Nudo nombre, x, y, z : d.Barra p1, p2 : d.Area n, puntos
//      d.EmpezarCaso "servicio-x", nombre, esCombo : d.Agregar n, obj, elm, caso, paso, u1, u2, u3, r3 : d.TerminarCaso
//      MsgBox d.Guardar()                          ' el resumen («4 casos, 446 nudos…»)
//
//  Lo da el interprete mismo (Interprete.CrearObjeto), como CadLink.Diseno y CadLink.Copias. No es de Excel: esos modulos no estan en el
//  libro ni corren en Excel.
// ============================================================================

/// <summary>CreateObject("CadLink.Desplazamientos"): lo que lee de ETABS o de SAP2000 el boton de DESPLAZAMIENTOS HORIZONTALES.</summary>
public sealed class DesplazamientosVba : ObjetoVba
{
    /// <summary>El nombre con que se crea.</summary>
    public const string Clase = "CadLink.Desplazamientos";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly string[] Miembros =
    {
        "Casos", "Empezar", "Lista", "Buscar", "Faltan", "Nudo", "Nudos", "Barra", "Area", "EmpezarCaso", "Agregar", "TerminarCaso", "Guardar", "Hoja",
        "NombreDeUnidades",
    };

    private readonly ExcelVba? _excel;

    // Lo que se va leyendo.
    private string _programa = "ETABS", _version = string.Empty, _archivo = string.Empty, _antes = string.Empty;
    private double _metro = 1;
    private readonly List<string> _casos = new(), _combos = new(), _nombres = new();
    private readonly Dictionary<string, int> _indice = new(StringComparer.Ordinal);
    private readonly List<float> _xyz = new();
    private readonly List<int> _barras = new(), _areas = new();
    private readonly List<CasoDeDesplazamientos> _leidos = new();
    private readonly List<string> _faltan = new();
    private readonly List<string> _sinResultados = new();

    // El caso que se esta leyendo.
    private string? _rol, _nombre, _buscado;
    private bool _esCombo, _envolvente;
    private double[]? _u;
    private bool[]? _con;

    internal DesplazamientosVba(ExcelVba? excel) => _excel = excel;

    public override string Tipo => "CadLinkDesplazamientos";

    public override bool Tiene(string miembro) => Miembros.Contains(miembro, StringComparer.OrdinalIgnoreCase);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "hoja":
                return HojaDeLaTabla() ?? string.Empty;
            case "casos":
                return ArregloVba.DeLista(DesplazamientosDeEtabs.Roles.Select(r => (object?)Configurado(r)).ToList());
            case "empezar":
                Empezar(Texto(args, 0, "Programa", "ETABS"), Texto(args, 1, "Version"), Texto(args, 2, "Archivo"), (int)Doble(args, 3, "UnidadesDeAntes"),
                    (int)Doble(args, 4, "UnidadesDeLectura", 6));
                return null;
            case "lista":
                _casos.Clear();
                _combos.Clear();
                _casos.AddRange(Textos(args.Arg(0, "Casos")));
                _combos.AddRange(Textos(args.Arg(1, "Combos")));
                return _casos.Count + _combos.Count;
            case "buscar":
                return Buscar(Texto(args, 0, "Rol"));
            case "faltan":
                return string.Join("\r\n", _faltan);
            case "nombredeunidades":
                return NombreDeUnidades((int)Doble(args, 0, "Unidades"));
            case "nudo":
                return Nudo(Texto(args, 0, "Nombre"), Doble(args, 1, "X"), Doble(args, 2, "Y"), Doble(args, 3, "Z"));
            case "barra":
                return Barra(Texto(args, 0, "Punto1"), Texto(args, 1, "Punto2"));
            case "area":
                return Area((int)Doble(args, 0, "NumeroDePuntos"), Textos(args.Arg(1, "Puntos")));
            case "empezarcaso":
                EmpezarCaso(Texto(args, 0, "Rol"), Texto(args, 1, "Nombre"), Vba.ABooleano(args.Arg(2, "EsCombinacion") is Ausente ? false : args.Arg(2, "EsCombinacion")));
                return null;
            case "agregar":
                return Agregar((int)Doble(args, 0, "NumeroDeResultados"), Textos(args.Arg(1, "Obj")), Textos(args.Arg(2, "Elm")), Textos(args.Arg(3, "Caso")),
                    Textos(args.Arg(4, "Paso")), Numeros(args.Arg(5, "U1")), Numeros(args.Arg(6, "U2")), Numeros(args.Arg(7, "U3")), Numeros(args.Arg(8, "R3")));
            case "terminarcaso":
                return TerminarCaso();
            case "guardar":
                return Guardar();
        }

        throw NoAdmite(miembro);
    }

    // ------------------------------------------------------------------ lo de la hoja

    private LibroCalculo? Calculo => _excel?.Calculo;

    /// <summary>La hoja DESPLAZAMIENTOS HORIZONTALES del libro (la primera que empieza con «DESPLAZAMIENTOS»), o null.</summary>
    private string? HojaDeLaTabla() =>
        Calculo?.Hojas.Select(h => h.Nombre).FirstOrDefault(n => n.Trim().Equals("DESPLAZAMIENTOS HORIZONTALES", StringComparison.OrdinalIgnoreCase))
        ?? Calculo?.Hojas.Select(h => h.Nombre).FirstOrDefault(n => n.Trim().StartsWith("DESPLAZAMIENTOS", StringComparison.OrdinalIgnoreCase));

    /// <summary>El nombre del caso de ese papel que se busca: el de la vista (dato de CadLink de la hoja) o el de siempre.</summary>
    private string Configurado(RolDeDesplazamientos r) =>
        (HojaDeLaTabla() is { } h && Calculo?.Dato(h, r.Dato) is { Length: > 0 } t ? t : r.PorOmision).Trim();

    /// <summary>El nombre de unas unidades de la API (eUnits): 14 → «kgf-cm».</summary>
    public static string NombreDeUnidades(int u) => u switch
    {
        1 => "lb-in",
        2 => "lb-ft",
        3 => "kip-in",
        4 => "kip-ft",
        5 => "kN-mm",
        6 => "kN-m",
        7 => "kgf-mm",
        8 => "kgf-m",
        9 => "N-mm",
        10 => "N-m",
        11 => "Ton-mm",
        12 => "Ton-m",
        13 => "kN-cm",
        14 => "kgf-cm",
        15 => "N-cm",
        16 => "Ton-cm",
        _ => "unidades " + u.ToString(Inv),
    };

    /// <summary>Cuantos metros vale la longitud de unas unidades de la API.</summary>
    public static double MetrosPorUnidad(int u) => u switch
    {
        1 or 3 => 0.0254,
        2 or 4 => 0.3048,
        5 or 7 or 9 or 11 => 0.001,
        13 or 14 or 15 or 16 => 0.01,
        _ => 1,
    };

    // ------------------------------------------------------------------ leer

    private void Empezar(string programa, string version, string archivo, int antes, int lectura)
    {
        _programa = string.IsNullOrWhiteSpace(programa) ? "ETABS" : programa.Trim();
        _version = version.Trim();
        _archivo = archivo.Trim();
        _antes = antes > 0 ? NombreDeUnidades(antes) : string.Empty;
        _metro = MetrosPorUnidad(lectura);
        _casos.Clear();
        _combos.Clear();
        _nombres.Clear();
        _indice.Clear();
        _xyz.Clear();
        _barras.Clear();
        _areas.Clear();
        _leidos.Clear();
        _faltan.Clear();
        _sinResultados.Clear();
        _u = null;
    }

    private string Buscar(string rol)
    {
        if (DesplazamientosDeEtabs.Roles.FirstOrDefault(r => r.Rol == rol) is not { } r)
        {
            throw new ErrorVba(5, $"CadLink.Desplazamientos: «{rol}» no es servicio-x, servicio-y, colapso-x ni colapso-y.");
        }

        var buscado = Configurado(r);

        if (DesplazamientosDeEtabs.Buscar(buscado, r, _casos, _combos) is { } e)
        {
            return (e.EsCombinacion ? "combo|" : "caso|") + e.Nombre;
        }

        _faltan.Add($"{r.Texto}: no hay un caso ni una combinación «{buscado}» en el modelo.");
        return string.Empty;
    }

    private bool Nudo(string nombre, double x, double y, double z)
    {
        if (nombre.Length == 0 || _indice.ContainsKey(nombre) || _nombres.Count >= DesplazamientosDeEtabs.NudosMaximos)
        {
            return false;
        }

        _indice[nombre] = _nombres.Count;
        _nombres.Add(nombre);
        _xyz.Add((float)(x * _metro));
        _xyz.Add((float)(y * _metro));
        _xyz.Add((float)(z * _metro));
        return true;
    }

    private bool Barra(string a, string b)
    {
        if (!_indice.TryGetValue(a, out var i) || !_indice.TryGetValue(b, out var j) || i == j)
        {
            return false;
        }

        _barras.Add(i);
        _barras.Add(j);
        return true;
    }

    private bool Area(int n, IReadOnlyList<string> puntos)
    {
        var vs = puntos.Take(n > 0 ? n : puntos.Count).Select(p => _indice.TryGetValue(p, out var i) ? i : -1).Where(i => i >= 0).ToList();

        if (vs.Count < 3)
        {
            return false;
        }

        // Muro si sus vertices no estan todos a la misma altura (como GuardarConectividad del libro de modos).
        var z0 = _xyz[(3 * vs[0]) + 2];
        var muro = vs.Any(v => Math.Abs(_xyz[(3 * v) + 2] - z0) > 0.01);
        _areas.Add(muro ? 1 : 0);
        _areas.Add(vs.Count);
        _areas.AddRange(vs);
        return true;
    }

    private void EmpezarCaso(string rol, string nombre, bool esCombo)
    {
        var r = DesplazamientosDeEtabs.Roles.FirstOrDefault(x => x.Rol == rol)
                ?? throw new ErrorVba(5, $"CadLink.Desplazamientos: «{rol}» no es servicio-x, servicio-y, colapso-x ni colapso-y.");
        _rol = r.Rol;
        _buscado = Configurado(r);
        _nombre = nombre.Trim();
        _esCombo = esCombo;
        _envolvente = false;
        _u = new double[_nombres.Count * 4];
        _con = new bool[_nombres.Count];
    }

    /// <summary>
    /// Los renglones de JointDispl del caso: de cada nudo, por componente, el de mayor magnitud (la envolvente de un espectro o de una
    /// combinacion, o el paso mayor de un caso por pasos). Los renglones de otro caso no cuentan. Cuantos renglones se tomaron.
    /// </summary>
    private int Agregar(int n, IReadOnlyList<string> obj, IReadOnlyList<string> elm, IReadOnlyList<string> caso, IReadOnlyList<string> paso,
        IReadOnlyList<double> u1, IReadOnlyList<double> u2, IReadOnlyList<double> u3, IReadOnlyList<double> r3)
    {
        if (_u is null || _con is null)
        {
            throw new ErrorVba(5, "CadLink.Desplazamientos: Agregar antes de EmpezarCaso.");
        }

        var tomados = 0;
        var mm = _metro * 1000;
        n = Math.Min(n, Math.Min(obj.Count, Math.Min(u1.Count, u2.Count)));

        for (var i = 0; i < n; i++)
        {
            if (i < caso.Count && caso[i].Trim().Length > 0 && !string.Equals(caso[i].Trim(), _nombre, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!_indice.TryGetValue(obj[i], out var k) && !(i < elm.Count && _indice.TryGetValue(elm[i], out k)))
            {
                continue;
            }

            if (i < paso.Count && paso[i].Trim() is var p && (p.Equals("Max", StringComparison.OrdinalIgnoreCase) || p.Equals("Min", StringComparison.OrdinalIgnoreCase)))
            {
                _envolvente = true;
            }

            void Mayor(int c, double v)
            {
                if (double.IsFinite(v) && Math.Abs(v) > Math.Abs(_u[(4 * k) + c]))
                {
                    _u[(4 * k) + c] = v;
                }
            }

            Mayor(0, u1[i] * mm);
            Mayor(1, u2[i] * mm);
            Mayor(2, i < u3.Count ? u3[i] * mm : 0);
            Mayor(3, i < r3.Count ? r3[i] : 0);
            _con[k] = true;
            tomados++;
        }

        return tomados;
    }

    private int TerminarCaso()
    {
        if (_u is null || _con is null || _rol is null || _nombre is null)
        {
            return 0;
        }

        var con = _con.Count(x => x);
        var r = DesplazamientosDeEtabs.Roles.First(x => x.Rol == _rol);

        if (con == 0)
        {
            _sinResultados.Add($"{r.Texto}: «{_nombre}» no trajo desplazamientos (¿está corrido el análisis de ese caso?).");
        }
        else
        {
            _leidos.RemoveAll(c => c.Rol == _rol);
            _leidos.Add(new CasoDeDesplazamientos(_rol, _buscado ?? _nombre, _nombre, _esCombo, _envolvente, con, _u.Select(v => (float)v).ToArray()));
        }

        _u = null;
        _con = null;
        return con;
    }

    /// <summary>Guarda lo leido en la parte de CadLink de la copia y devuelve el resumen para el cuadro; con nada que guardar, lanza el error que lo dice.</summary>
    private string Guardar()
    {
        var calc = Calculo ?? throw new ErrorVba(1004, "CadLink.Desplazamientos: no hay libro.");
        var hoja = HojaDeLaTabla() ?? throw new ErrorVba(1004, "CadLink.Desplazamientos: el libro no tiene la hoja DESPLAZAMIENTOS HORIZONTALES.");

        if (_nombres.Count < 2)
        {
            throw new ErrorVba(1004, $"{_programa} no devolvió los nudos del modelo: no se guardó nada.");
        }

        if (_leidos.Count == 0)
        {
            throw new ErrorVba(1004, string.Join("\r\n", _faltan.Concat(_sinResultados).DefaultIfEmpty("No se leyó ningún caso.")) + "\r\n\r\n" + Existentes() + "\r\n\r\nNo se guardó nada.");
        }

        var firma = string.Empty;

        try
        {
            if (_archivo.Length > 0 && File.Exists(_archivo))
            {
                firma = DesplazamientosDeEtabs.Firma(new FileInfo(_archivo));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            firma = string.Empty;
        }

        var orden = DesplazamientosDeEtabs.Roles.Select(r => r.Rol).ToList();
        var d = new DesplazamientosDeEtabs
        {
            Hoja = hoja,
            Programa = _programa,
            Version = _version,
            Archivo = _archivo,
            FirmaArchivo = firma,
            Leido = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv),
            Unidades = _antes,
            Nombres = _nombres.ToArray(),
            Xyz = _xyz.ToArray(),
            Barras = _barras.ToArray(),
            Areas = _areas.ToArray(),
            Casos = _leidos.OrderBy(c => orden.IndexOf(c.Rol)).ToList(),
        };
        calc.PonerDesplazamientosLeidos(d);

        var sb = new StringBuilder();
        sb.Append("Desplazamientos leídos de ").Append(d.ProgramaYVersion).Append(d.ArchivoCorto.Length > 0 ? " (modelo «" + d.ArchivoCorto + "»)" : string.Empty).Append(":\r\n");

        foreach (var c in d.Casos)
        {
            var (mm, _) = c.Mayor;
            sb.Append("  ").Append(c.DelRol!.Texto).Append(": «").Append(c.Nombre).Append("» (").Append(c.EsCombinacion ? "combinación" : "caso")
              .Append(c.EsEnvolvente ? ", envolvente: el máximo de cada nudo" : string.Empty).Append("), ").Append(c.ConResultado.ToString(Inv)).Append(" nudos, máx. ")
              .Append(mm.ToString("0.###", Inv)).Append(" mm\r\n");
        }

        sb.Append("Geometría: ").Append(d.Nudos.ToString(Inv)).Append(" nudos, ").Append(d.NumeroDeBarras.ToString(Inv)).Append(" barras y ")
          .Append(d.NumeroDeAreas.ToString(Inv)).Append(" áreas. Coordenadas en m y desplazamientos en mm")
          .Append(_antes.Length > 0 ? $" ({_programa} volvió a sus unidades, {_antes})." : ".").Append("\r\n");

        foreach (var t in _faltan.Concat(_sinResultados))
        {
            sb.Append("\r\nOJO: ").Append(t);
        }

        if (_faltan.Count > 0)
        {
            sb.Append("\r\n").Append(Existentes()).Append("\r\nEscribe el nombre que tiene en tu modelo en el recuadro de la vista y vuelve a leer.");
        }

        sb.Append("\r\n\r\nQuedaron en tu copia del libro (en la parte de CadLink, no en una hoja): la vista de DESPLAZAMIENTOS HORIZONTALES y la memoria ya los usan.");
        return sb.ToString();
    }

    /// <summary>«Casos del modelo: Dead, Live, SX… · Combinaciones: …» (a lo mas 25 de cada uno).</summary>
    private string Existentes()
    {
        static string L(List<string> l) => l.Count == 0 ? "(ninguno)" : string.Join(", ", l.Take(25)) + (l.Count > 25 ? $" y {(l.Count - 25).ToString(Inv)} más" : string.Empty);
        return "Casos del modelo: " + L(_casos) + ".\r\nCombinaciones: " + L(_combos) + ".";
    }

    // ------------------------------------------------------------------ los argumentos

    /// <summary>Un arreglo de VBA (o Empty, o un arreglo sin dimensiones) como textos.</summary>
    private static IReadOnlyList<string> Textos(object? v) =>
        Elementos(v).Select(x => Vba.ACadena(Vba.Simple(x) ?? string.Empty).Trim()).ToList();

    private static IReadOnlyList<double> Numeros(object? v) =>
        Elementos(v).Select(x => Vba.Simple(x) is { } s && Vba.EsNumero(s) ? Vba.ADouble(s) : 0.0).ToList();

    private static IEnumerable<object?> Elementos(object? v) => v switch
    {
        ArregloVba a => a.Datos,
        Array a => a.Cast<object?>(),
        _ => Array.Empty<object?>(),
    };
}
