using System.Globalization;
using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  LAS SECCIONES DEL MODELO DESDE UNA MACRO DE CADLINK: CreateObject("CadLink.Secciones") (RONDA 23)
//
//  Lo usan los modulos de CadLink que leen la geometria de ETABS o de SAP2000 (CadLinkDesplazamientos.bas al leer los desplazamientos y
//  CadLinkModos.bas con «Leer secciones de …»), para la vista «Extruido» (Calculo/SeccionesDelModelo.cs). El modulo le pasa lo que le
//  contesta la API, tal cual, y aqui se junta y se guarda en la parte de CadLink de la copia:
//
//      Set s = CreateObject("CadLink.Secciones")
//      s.Empezar "ETABS", version, unidadesDeLectura
//      s.Nudo nombre, x, y, z                              ' los nudos (GetCoordCartesian)
//      s.Barra p1, p2, seccion, angulo                     ' FrameObj.GetPoints, GetSection y GetLocalAxes
//      s.Area n, puntos, propiedad                         ' AreaObj.GetPoints y GetProperty
//      For Each sec In s.PorLeer("barras") ... s.Seccion sec, t3, t2, forma   ' PropFrame.GetRectangle / GetCircle / GetISection / GetSectProps
//      For Each p In s.PorLeer("areas") ... s.Espesor p, espesor              ' PropArea.GetWall / GetSlab (ETABS) o GetShell_1 (SAP2000)
//      r = s.Guardar()                                     ' «547 barras con su sección y 148 áreas con su espesor»
//
//  Las longitudes llegan en las unidades de lectura (Empezar) y se guardan en m. Lo da el interprete (Interprete.CrearObjeto), como
//  CadLink.Desplazamientos; en Excel no existe.
// ============================================================================

/// <summary>CreateObject("CadLink.Secciones"): las secciones y los espesores del modelo para la vista «Extruido».</summary>
public sealed class SeccionesVba : ObjetoVba
{
    /// <summary>El nombre con que se crea.</summary>
    public const string Clase = "CadLink.Secciones";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly string[] Miembros = { "Empezar", "Nudo", "Barra", "Area", "PorLeer", "Seccion", "Espesor", "Guardar", "Barras", "Areas" };

    private readonly ExcelVba? _excel;
    private string _programa = "ETABS", _version = string.Empty;
    private double _metro = 1;
    private readonly Dictionary<string, (double X, double Y, double Z)> _nudos = new(StringComparer.Ordinal);
    private readonly List<(int I, int J, string Seccion, double Angulo, (double X, double Y, double Z) A, (double X, double Y, double Z) B)> _barras = new();
    private readonly List<(double X, double Y, double Z, int N, string Propiedad)> _areas = new();
    private readonly Dictionary<string, (double Peralte, double Ancho, int Forma)> _secciones = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _espesores = new(StringComparer.Ordinal);

    internal SeccionesVba(ExcelVba? excel) => _excel = excel;

    public override string Tipo => "CadLinkSecciones";

    public override bool Tiene(string miembro) => Miembros.Contains(miembro, StringComparer.OrdinalIgnoreCase);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "empezar":
                Empezar(Texto(args, 0, "Programa", "ETABS"), Texto(args, 1, "Version"), (int)Doble(args, 2, "UnidadesDeLectura", 6));
                return null;
            case "nudo":
                return Nudo(Texto(args, 0, "Nombre"), Doble(args, 1, "X"), Doble(args, 2, "Y"), Doble(args, 3, "Z"));
            case "barra":
                return Barra(Texto(args, 0, "Punto1"), Texto(args, 1, "Punto2"), Texto(args, 2, "Seccion"), Doble(args, 3, "Angulo"));
            case "area":
                return Area((int)Doble(args, 0, "NumeroDePuntos"), Textos(args.Arg(1, "Puntos")), Texto(args, 2, "Propiedad"));
            case "porleer":
                return ArregloVba.DeLista(PorLeer(Texto(args, 0, "Que", "barras")).Select(x => (object?)x).ToList());
            case "seccion":
                return Seccion(Texto(args, 0, "Nombre"), Doble(args, 1, "Peralte"), Doble(args, 2, "Ancho"), (int)Doble(args, 3, "Forma", SeccionesDelModelo.Rectangular));
            case "espesor":
                return Espesor(Texto(args, 0, "Propiedad"), Doble(args, 1, "Espesor"));
            case "barras":
                return _barras.Count;
            case "areas":
                return _areas.Count;
            case "guardar":
                return Guardar();
        }

        throw NoAdmite(miembro);
    }

    private void Empezar(string programa, string version, int lectura)
    {
        _programa = string.IsNullOrWhiteSpace(programa) ? "ETABS" : programa.Trim();
        _version = version.Trim();
        _metro = DesplazamientosVba.MetrosPorUnidad(lectura);
        _nudos.Clear();
        _barras.Clear();
        _areas.Clear();
        _secciones.Clear();
        _espesores.Clear();
    }

    private bool Nudo(string nombre, double x, double y, double z)
    {
        if (nombre.Length == 0 || _nudos.Count >= DesplazamientosDeEtabs.NudosMaximos)
        {
            return false;
        }

        _nudos[nombre] = (x * _metro, y * _metro, z * _metro);
        return true;
    }

    private bool Barra(string a, string b, string seccion, double angulo)
    {
        if (!_nudos.TryGetValue(a, out var pa) || !_nudos.TryGetValue(b, out var pb) || a == b)
        {
            return false;
        }

        _barras.Add((0, 0, seccion.Trim(), double.IsFinite(angulo) ? angulo : 0, pa, pb));
        return true;
    }

    private bool Area(int n, IReadOnlyList<string> puntos, string propiedad)
    {
        var vs = puntos.Take(n > 0 ? n : puntos.Count).Where(p => _nudos.ContainsKey(p)).Select(p => _nudos[p]).ToList();

        if (vs.Count < 3)
        {
            return false;
        }

        _areas.Add((vs.Average(v => v.X), vs.Average(v => v.Y), vs.Average(v => v.Z), vs.Count, propiedad.Trim()));
        return true;
    }

    /// <summary>Las secciones (o las propiedades de area) que usa el modelo y todavia no tienen medidas.</summary>
    private IReadOnlyList<string> PorLeer(string que) =>
        que.Trim().StartsWith("area", StringComparison.OrdinalIgnoreCase)
            ? _areas.Select(a => a.Propiedad).Where(p => p.Length > 0 && !_espesores.ContainsKey(p)).Distinct(StringComparer.Ordinal).ToList()
            : _barras.Select(b => b.Seccion).Where(s => s.Length > 0 && !_secciones.ContainsKey(s)).Distinct(StringComparer.Ordinal).ToList();

    private bool Seccion(string nombre, double peralte, double ancho, int forma)
    {
        if (nombre.Trim().Length == 0 || !(peralte > 0) || !double.IsFinite(peralte))
        {
            return false;
        }

        var d = peralte * _metro;
        var b = ancho > 0 && double.IsFinite(ancho) ? ancho * _metro : d;

        // Algo que no es una seccion de edificio (mas de 10 m): no cuenta.
        if (d > 10 || b > 10)
        {
            return false;
        }

        _secciones[nombre.Trim()] = (d, b, Math.Clamp(forma, SeccionesDelModelo.Rectangular, SeccionesDelModelo.Equivalente));
        return true;
    }

    private bool Espesor(string propiedad, double espesor)
    {
        if (propiedad.Trim().Length == 0 || !(espesor > 0) || !double.IsFinite(espesor) || espesor * _metro > 5)
        {
            return false;
        }

        _espesores[propiedad.Trim()] = espesor * _metro;
        return true;
    }

    /// <summary>Guarda en la parte de CadLink de la copia y devuelve el resumen para el cuadro (vacio si no habia nada que guardar).</summary>
    private string Guardar()
    {
        var calc = _excel?.Calculo ?? throw new ErrorVba(1004, "CadLink.Secciones: no hay libro.");
        var barras = new List<float>(_barras.Count * SeccionesDelModelo.PorBarra);
        var conSeccion = 0;

        foreach (var b in _barras)
        {
            var (d, w, f) = _secciones.TryGetValue(b.Seccion, out var s) ? s : (0.0, 0.0, SeccionesDelModelo.SinForma);
            conSeccion += f > SeccionesDelModelo.SinForma ? 1 : 0;
            barras.AddRange(new[] { (float)b.A.X, (float)b.A.Y, (float)b.A.Z, (float)b.B.X, (float)b.B.Y, (float)b.B.Z, (float)d, (float)w, (float)b.Angulo, f });
        }

        var areas = new List<float>(_areas.Count * SeccionesDelModelo.PorArea);
        var conEspesor = 0;

        foreach (var a in _areas)
        {
            var t = _espesores.TryGetValue(a.Propiedad, out var e) ? e : 0;
            conEspesor += t > 0 ? 1 : 0;
            areas.AddRange(new[] { (float)a.X, (float)a.Y, (float)a.Z, a.N, (float)t });
        }

        if (conSeccion + conEspesor == 0)
        {
            return string.Empty;
        }

        calc.PonerSecciones(new SeccionesDelModelo
        {
            Programa = _programa,
            Version = _version,
            Leido = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", Inv),
            Barras = barras.ToArray(),
            Areas = areas.ToArray(),
        });

        return $"{conSeccion.ToString(Inv)} de {_barras.Count.ToString(Inv)} barras con su sección y {conEspesor.ToString(Inv)} de {_areas.Count.ToString(Inv)} áreas con su espesor"
               + (conSeccion < _barras.Count || conEspesor < _areas.Count ? " (las demás, por tipo de elemento)" : string.Empty);
    }

    private static IReadOnlyList<string> Textos(object? v) => v switch
    {
        ArregloVba a => a.Datos.Select(x => Vba.ACadena(Vba.Simple(x) ?? string.Empty).Trim()).ToList(),
        Array a => a.Cast<object?>().Select(x => Vba.ACadena(Vba.Simple(x) ?? string.Empty).Trim()).ToList(),
        _ => Array.Empty<string>(),
    };
}
