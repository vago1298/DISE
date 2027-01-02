using System.Globalization;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS LOSAS DE ETABS O SAP2000 DESDE UNA MACRO DE CADLINK: CreateObject("CadLink.Losas") (RONDA 27)
//
//  Lo usa CadLinkLosas.bas («Leer de ETABS» / «Leer de SAP2000» de la vista de la losa en dos direcciones y de la
//  losa nervada). El módulo le pasa lo que contesta la API, tal cual, y aquí se junta, se pasa a m y kgf/m² y se
//  guarda en la parte de CadLink de la copia (Calculo/LosasDelModelo.cs):
//
//      Set l = CreateObject("CadLink.Losas")
//      l.Empezar "ETABS", version, archivo, unidadesDeLectura
//      l.Piso nombre, elevacion                                   ' Story.GetStories_2
//      l.Nudo nombre, x, y, z                                     ' PointObj.GetCoordCartesian
//      l.Area nombre, n, puntos, propiedad, etiqueta, piso        ' AreaObj.GetPoints, GetProperty, GetLabelFromName
//      For Each p In l.PorLeer("propiedades") ... l.Losa p, tipo, espesor, material   ' PropArea.GetSlab (o l.Muro p / l.Shell p, espesor, material)
//          l.Nervadura p, peralte, firme, arriba, abajo, sep1, sep2                   ' PropArea.GetSlabRibbed / GetSlabWaffle
//      For Each m In l.PorLeer("materiales") ... l.Concreto m, fc                     ' PropMaterial.GetOConcrete_1
//      l.Barra p1, p2                                             ' FrameObj.GetPoints (las horizontales son apoyos)
//      l.Patron nombre, tipo, multiplicador                       ' LoadPatterns.GetLoadType, GetSelfWTMultiplier
//      For Each a In l.PorLeer("losas") ... l.Cargas n, areas, patrones, direcciones, valores   ' AreaObj.GetLoadUniform
//          l.Asignados n, areas, conjuntos                        ' AreaObj.GetLoadUniformLoadSet (ETABS)
//      l.Tabla "conjuntos", campos, n, datos                      ' DatabaseTables «Shell Uniform Load Sets»
//      l.Tabla "asignaciones", campos, n, datos                   ' «Area Load Assignments - Uniform Load Sets»
//      r = l.Guardar()                                            ' «25 losas en 3 pisos; 4 patrones; 3 conjuntos»
//
//  Lo da el intérprete (InterpreteEjecucion.CrearObjeto), como CadLink.Secciones; en Excel no existe.
// ============================================================================

/// <summary>CreateObject("CadLink.Losas"): lo que lee de ETABS o de SAP2000 el botón de las losas.</summary>
public sealed class LosasVba : ObjetoVba
{
    public const string Clase = "CadLink.Losas";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly string[] Miembros =
    {
        "Empezar", "Hoja", "Piso", "Nudo", "Area", "PorLeer", "Losa", "Muro", "Shell", "Nervadura", "Concreto", "Barra", "Patron", "Cargas",
        "Asignados", "Tabla", "Aviso", "Guardar", "Areas", "Losas",
    };

    private readonly ExcelVba? _excel;
    private string _programa = "ETABS", _version = string.Empty, _archivo = string.Empty;
    private double _metro = 1, _kgf = 1;
    private readonly List<PisoLeido> _pisos = new();
    private readonly Dictionary<string, (double X, double Y, double Z)> _nudos = new(StringComparer.Ordinal);
    private readonly List<(string Nombre, string Etiqueta, string Piso, string Propiedad, List<(double X, double Y, double Z)> V)> _areas = new();
    private readonly Dictionary<string, PropiedadLeida> _propiedades = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _concretos = new(StringComparer.Ordinal);
    private readonly List<ApoyoLeido> _apoyos = new();
    private readonly List<PatronLeido> _patrones = new();
    private readonly List<CargaLeida> _cargas = new();
    private readonly List<ConjuntoLeido> _conjuntos = new();
    private readonly Dictionary<string, string> _asignados = new(StringComparer.Ordinal);
    private readonly List<string> _avisos = new();

    internal LosasVba(ExcelVba? excel) => _excel = excel;

    public override string Tipo => "CadLinkLosas";

    public override bool Tiene(string miembro) => Miembros.Contains(miembro, StringComparer.OrdinalIgnoreCase);

    /// <summary>Kgf por unidad de fuerza de eUnits.</summary>
    public static double KgfPorUnidad(int u) => u switch
    {
        1 or 2 => 0.45359237,
        3 or 4 => 453.59237,
        5 or 6 or 13 => 101.971621,
        9 or 10 or 15 => 0.101971621,
        11 or 12 or 16 => 1000,
        _ => 1,
    };

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "empezar":
                Empezar(Texto(args, 0, "Programa", "ETABS"), Texto(args, 1, "Version"), Texto(args, 2, "Archivo"), (int)Doble(args, 3, "UnidadesDeLectura", 8));
                return null;
            case "hoja":
                return HojaDeLaVista(_excel?.Calculo) ?? string.Empty;
            case "piso":
                _pisos.Add(new PisoLeido(Texto(args, 0, "Nombre"), Doble(args, 1, "Elevacion") * _metro));
                return true;
            case "nudo":
                var n = Texto(args, 0, "Nombre");

                if (n.Length > 0 && _nudos.Count < DesplazamientosDeEtabs.NudosMaximos)
                {
                    _nudos[n] = (Doble(args, 1, "X") * _metro, Doble(args, 2, "Y") * _metro, Doble(args, 3, "Z") * _metro);
                }

                return true;
            case "area":
                return Area(Texto(args, 0, "Nombre"), (int)Doble(args, 1, "NumeroDePuntos"), Textos(args.Arg(2, "Puntos")), Texto(args, 3, "Propiedad"),
                    Texto(args, 4, "Etiqueta"), Texto(args, 5, "Piso"));
            case "porleer":
                return ArregloVba.DeLista(PorLeer(Texto(args, 0, "Que", "propiedades")).Select(x => (object?)x).ToList());
            case "losa":
                return Losa(Texto(args, 0, "Propiedad"), (int)Doble(args, 1, "TipoDeLosa"), Doble(args, 2, "Espesor"), Texto(args, 3, "Material"));
            case "muro":
                _propiedades[Texto(args, 0, "Propiedad")] = new PropiedadLeida(Texto(args, 0, "Propiedad"), "muro", Doble(args, 1, "Espesor") * _metro);
                return true;
            case "shell":
                return Losa(Texto(args, 0, "Propiedad"), -1, Doble(args, 1, "Espesor"), Texto(args, 2, "Material"));
            case "nervadura":
                return Nervadura(Texto(args, 0, "Propiedad"), Doble(args, 1, "Peralte"), Doble(args, 2, "Firme"), Doble(args, 3, "Arriba"), Doble(args, 4, "Abajo"),
                    Doble(args, 5, "Separacion1"), Doble(args, 6, "Separacion2"));
            case "concreto":
                var fc = Doble(args, 1, "Fc") * _kgf / (_metro * _metro) / 10000;

                if (fc > 50 && fc < 2000)
                {
                    _concretos[Texto(args, 0, "Material")] = Math.Round(fc, 1);
                }

                return true;
            case "barra":
                return Barra(Texto(args, 0, "Punto1"), Texto(args, 1, "Punto2"));
            case "patron":
                _patrones.Add(new PatronLeido(Texto(args, 0, "Nombre"), (int)Doble(args, 1, "Tipo"), Doble(args, 2, "PesoPropio")));
                return true;
            case "cargas":
                return Cargas((int)Doble(args, 0, "NumeroDeCargas"), Textos(args.Arg(1, "Areas")), Textos(args.Arg(2, "Patrones")), Numeros(args.Arg(3, "Direcciones")),
                    Numeros(args.Arg(4, "Valores")));
            case "asignados":
                var na = (int)Doble(args, 0, "Numero");
                var areas = Textos(args.Arg(1, "Areas"));
                var sets = Textos(args.Arg(2, "Conjuntos"));

                for (var i = 0; i < Math.Min(na, Math.Min(areas.Count, sets.Count)); i++)
                {
                    if (areas[i].Length > 0 && sets[i].Length > 0 && !sets[i].Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        _asignados[areas[i]] = sets[i];
                    }
                }

                return true;
            case "tabla":
                return Tabla(Texto(args, 0, "Que"), Textos(args.Arg(1, "Campos")), (int)Doble(args, 2, "Renglones"), Textos(args.Arg(3, "Datos")));
            case "aviso":
                var aviso = Texto(args, 0, "Texto");

                if (aviso.Length > 0 && _avisos.Count < 20)
                {
                    _avisos.Add(aviso);
                }

                return true;
            case "areas":
                return _areas.Count;
            case "losas":
                return Losas().Count;
            case "guardar":
                return Guardar();
        }

        throw NoAdmite(miembro);
    }

    /// <summary>La hoja del libro donde va la vista de las losas (LosasEnLaVista), o null si el libro no es uno de losas.</summary>
    internal static string? HojaDeLaVista(LibroCalculo? calc) =>
        calc is null ? null : LosasEnLaVista.HojaDelLibro(calc.Hojas.Select(h => h.Nombre).ToList());

    private void Empezar(string programa, string version, string archivo, int lectura)
    {
        _programa = string.IsNullOrWhiteSpace(programa) ? "ETABS" : programa.Trim();
        _version = version.Trim();
        _archivo = archivo.Trim();
        _metro = DesplazamientosVba.MetrosPorUnidad(lectura);
        _kgf = KgfPorUnidad(lectura);
        _pisos.Clear();
        _nudos.Clear();
        _areas.Clear();
        _propiedades.Clear();
        _concretos.Clear();
        _apoyos.Clear();
        _patrones.Clear();
        _cargas.Clear();
        _conjuntos.Clear();
        _asignados.Clear();
        _avisos.Clear();
    }

    /// <summary>Kgf/m² por unidad de presión de lectura.</summary>
    private double Presion => _kgf / (_metro * _metro);

    private bool Area(string nombre, int n, IReadOnlyList<string> puntos, string propiedad, string etiqueta, string piso)
    {
        var vs = puntos.Take(n > 0 ? n : puntos.Count).Where(p => _nudos.ContainsKey(p)).Select(p => _nudos[p]).ToList();

        if (nombre.Length == 0 || vs.Count < 3)
        {
            return false;
        }

        _areas.Add((nombre, etiqueta.Length > 0 ? etiqueta : nombre, piso, propiedad.Trim(), vs));
        return true;
    }

    /// <summary>Un área horizontal (todos sus vértices a 2 cm de la misma altura): una losa; si no, un muro o una rampa.</summary>
    private static bool EsHorizontal(List<(double X, double Y, double Z)> v) => v.Max(p => p.Z) - v.Min(p => p.Z) <= 0.02;

    /// <summary>Las losas: las áreas horizontales cuya propiedad no es de muro.</summary>
    private List<(string Nombre, string Etiqueta, string Piso, string Propiedad, List<(double X, double Y, double Z)> V)> Losas() =>
        _areas.Where(a => EsHorizontal(a.V) && !(_propiedades.TryGetValue(a.Propiedad, out var p) && p.Tipo == "muro")).ToList();

    private IReadOnlyList<string> PorLeer(string que) => que.Trim().ToLowerInvariant() switch
    {
        "materiales" => _propiedades.Values.Where(p => p.Material.Length > 0 && p.Tipo != "muro").Select(p => p.Material).Distinct(StringComparer.Ordinal).ToList(),
        "losas" or "areas" => Losas().Select(a => a.Nombre).ToList(),
        _ => _areas.Select(a => a.Propiedad).Where(p => p.Length > 0 && !_propiedades.ContainsKey(p)).Distinct(StringComparer.Ordinal).ToList(),
    };

    private bool Losa(string prop, int tipo, double espesor, string material)
    {
        if (prop.Length == 0)
        {
            return false;
        }

        var t = tipo switch
        {
            0 => "losa",
            3 => "nervada",
            4 => "reticular",
            1 => "abaco",
            2 => "rigidizador",
            5 => "cimentacion",
            6 => "zapata",
            -1 => "losa",
            _ => "otra",
        };
        var previa = _propiedades.TryGetValue(prop, out var p) ? p : null;
        _propiedades[prop] = (previa ?? new PropiedadLeida(prop, t, 0)) with { Tipo = t, Espesor = espesor > 0 && double.IsFinite(espesor) ? espesor * _metro : previa?.Espesor ?? 0, Material = material.Trim() };
        return true;
    }

    private bool Nervadura(string prop, double peralte, double firme, double arriba, double abajo, double sep1, double sep2)
    {
        if (!_propiedades.TryGetValue(prop, out var p) || !(peralte > 0))
        {
            return false;
        }

        _propiedades[prop] = p with
        {
            Peralte = peralte * _metro, Firme = firme * _metro, NervaduraArriba = arriba * _metro, NervaduraAbajo = abajo * _metro,
            Separacion1 = sep1 * _metro, Separacion2 = (sep2 > 0 ? sep2 : sep1) * _metro,
            Espesor = p.Espesor > 0 ? p.Espesor : peralte * _metro,
        };
        return true;
    }

    private bool Barra(string a, string b)
    {
        if (!_nudos.TryGetValue(a, out var pa) || !_nudos.TryGetValue(b, out var pb) || Math.Abs(pa.Z - pb.Z) > 0.02 || _apoyos.Count > 20000)
        {
            return false;
        }

        _apoyos.Add(new ApoyoLeido(string.Empty, pa.X, pa.Y, pb.X, pb.Y, (pa.Z + pb.Z) / 2));
        return true;
    }

    private bool Cargas(int n, IReadOnlyList<string> areas, IReadOnlyList<string> patrones, IReadOnlyList<double> dirs, IReadOnlyList<double> valores)
    {
        var k = Math.Min(n, Math.Min(areas.Count, Math.Min(patrones.Count, Math.Min(dirs.Count, valores.Count))));

        for (var i = 0; i < k; i++)
        {
            // Hacia abajo: la gravedad (10) y la gravedad proyectada (11) con su valor; el eje Z global (6) y el local 3 de una losa
            // horizontal (3) hacia arriba, así que con el signo cambiado. Otras direcciones no son de una losa: se avisan.
            var d = (int)Math.Round(dirs[i]);
            double? abajo = d switch
            {
                10 or 11 => valores[i],
                6 or 3 or 9 => -valores[i],
                _ => null,
            };

            if (abajo is not double v)
            {
                if (_avisos.Count < 20)
                {
                    _avisos.Add($"La carga de «{patrones[i]}» en el área {areas[i]} va en la dirección {d}: no se tomó.");
                }

                continue;
            }

            _cargas.Add(new CargaLeida(areas[i], patrones[i], v * Presion));
        }

        return true;
    }

    private bool Tabla(string que, IReadOnlyList<string> campos, int renglones, IReadOnlyList<string> datos)
    {
        var nc = campos.Count;

        if (nc == 0 || renglones <= 0 || datos.Count < nc * renglones)
        {
            return false;
        }

        int Col(params string[] nombres) =>
            nombres.Select(n => campos.ToList().FindIndex(c => string.Equals(c.Trim(), n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(i => i >= 0, -1);

        string D(int r, int c) => c < 0 ? string.Empty : datos[(r * nc) + c].Trim();

        if (que.Trim().StartsWith("conj", StringComparison.OrdinalIgnoreCase))
        {
            var (cn, cp, cv) = (Col("Name", "LoadSet"), Col("LoadPattern", "LoadPat"), Col("LoadValue", "Value"));

            for (var r = 0; r < renglones; r++)
            {
                if (D(r, cn).Length > 0 && double.TryParse(D(r, cv), NumberStyles.Float, Inv, out var v))
                {
                    _conjuntos.Add(new ConjuntoLeido(D(r, cn), D(r, cp), v * Presion));
                }
            }

            return true;
        }

        // Las asignaciones: el nombre único del área (o su etiqueta y piso) y su conjunto.
        var (cu, cl, cs, cset) = (Col("UniqueName", "Unique Name"), Col("Label"), Col("Story"), Col("LoadSet", "Load Set", "ShellLoadSet"));

        for (var r = 0; r < renglones; r++)
        {
            var set = D(r, cset);

            if (set.Length == 0)
            {
                continue;
            }

            var nombre = D(r, cu);

            if (nombre.Length == 0 && _areas.FirstOrDefault(a => a.Etiqueta == D(r, cl) && a.Piso == D(r, cs)) is { Nombre.Length: > 0 } a)
            {
                nombre = a.Nombre;
            }

            if (nombre.Length > 0 && !_asignados.ContainsKey(nombre))
            {
                _asignados[nombre] = set;
            }
        }

        return true;
    }

    /// <summary>Guarda en la parte de CadLink de la copia y devuelve el resumen para el cuadro (vacío si no había losas).</summary>
    private string Guardar()
    {
        var calc = _excel?.Calculo ?? throw new ErrorVba(1004, "CadLink.Losas: no hay libro.");
        var losas = Losas();

        if (losas.Count == 0)
        {
            return string.Empty;
        }

        // Las propiedades con el f'c de su material.
        foreach (var (k, p) in _propiedades.ToList())
        {
            if (p.Material.Length > 0 && _concretos.TryGetValue(p.Material, out var fc))
            {
                _propiedades[k] = p with { Fc = fc };
            }
        }

        // Los muros: la cara de arriba de cada uno es una línea de apoyo a su altura.
        foreach (var a in _areas.Where(a => !EsHorizontal(a.V)))
        {
            var zMax = a.V.Max(p => p.Z);
            var arriba = a.V.Where(p => Math.Abs(p.Z - zMax) <= 0.02).ToList();

            if (arriba.Count >= 2)
            {
                var (p1, p2) = (arriba[0], arriba.MaxBy(p => Math.Pow(p.X - arriba[0].X, 2) + Math.Pow(p.Y - arriba[0].Y, 2)));
                _apoyos.Add(new ApoyoLeido(a.Piso, p1.X, p1.Y, p2.X, p2.Y, zMax));
            }
        }

        // Los pisos: los de ETABS o, en SAP2000, la elevación de cada losa.
        var pisos = _pisos.ToList();
        string Piso(List<(double X, double Y, double Z)> v, string delModelo)
        {
            if (delModelo.Length > 0)
            {
                return delModelo;
            }

            var z = v.Average(p => p.Z);
            var p = pisos.FirstOrDefault(x => Math.Abs(x.Elevacion - z) <= 0.02);
            return p?.Nombre ?? "Z = " + z.ToString("0.00", Inv) + " m";
        }

        var areas = losas.Select(a => new AreaLeida(a.Nombre, a.Etiqueta, Piso(a.V, a.Piso), a.Propiedad,
            a.V.Select(p => Math.Round(p.X, 4)).ToArray(), a.V.Select(p => Math.Round(p.Y, 4)).ToArray(), a.V.Select(p => Math.Round(p.Z, 4)).ToArray())).ToList();
        var nombres = areas.Select(a => a.Nombre).ToHashSet(StringComparer.Ordinal);
        var usadas = areas.Select(a => a.Propiedad).ToHashSet(StringComparer.Ordinal);

        if (pisos.Count == 0)
        {
            pisos = areas.GroupBy(a => a.Piso).Select(g => new PisoLeido(g.Key, g.SelectMany(a => a.Zs).Average())).OrderBy(p => p.Elevacion).ToList();
        }

        var leidas = new LosasDelModelo
        {
            Programa = _programa,
            Version = _version,
            Archivo = _archivo,
            Leido = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv),
            Hoja = HojaDeLaVista(calc) ?? string.Empty,
            Avisos = _avisos.ToList(),
            Pisos = pisos,
            Areas = areas,
            Propiedades = _propiedades.Values.Where(p => usadas.Contains(p.Nombre)).ToList(),
            Patrones = _patrones.ToList(),
            Cargas = _cargas.Where(c => nombres.Contains(c.Area)).ToList(),
            Conjuntos = _conjuntos.ToList(),
            Asignados = _asignados.Where(kv => nombres.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
            Apoyos = _apoyos.ToList(),
        };
        calc.PonerLosas(leidas);

        var nPisos = areas.Select(a => a.Piso).Distinct().Count();
        return $"{areas.Count.ToString(Inv)} losas en {nPisos.ToString(Inv)} {(nPisos == 1 ? "piso" : "pisos")}; {_patrones.Count.ToString(Inv)} patrones de carga, "
               + $"{leidas.Cargas.Count.ToString(Inv)} cargas uniformes" + (_conjuntos.Count > 0 ? $", {_conjuntos.Select(c => c.Conjunto).Distinct().Count().ToString(Inv)} conjuntos de cargas (Shell Uniform Load Sets) y {leidas.Asignados.Count.ToString(Inv)} losas con su conjunto" : string.Empty)
               + $"; {_apoyos.Count.ToString(Inv)} líneas de apoyo (trabes y muros).";
    }

    private static IReadOnlyList<string> Textos(object? v) => v switch
    {
        ArregloVba a => a.Datos.Select(x => Vba.ACadena(Vba.Simple(x) ?? string.Empty).Trim()).ToList(),
        Array a => a.Cast<object?>().Select(x => Vba.ACadena(Vba.Simple(x) ?? string.Empty).Trim()).ToList(),
        _ => Array.Empty<string>(),
    };

    private static IReadOnlyList<double> Numeros(object? v)
    {
        IEnumerable<object?> xs = v switch
        {
            ArregloVba a => a.Datos,
            Array a => a.Cast<object?>(),
            _ => Array.Empty<object?>(),
        };

        return xs.Select(x =>
        {
            try
            {
                return Vba.ADouble(Vba.Simple(x));
            }
            catch (ErrorVba)
            {
                return double.NaN;
            }
        }).ToList();
    }
}
