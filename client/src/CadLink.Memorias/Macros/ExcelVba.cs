using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  EXCEL, SIN EXCEL
//
//  Lo que una macro ve de Excel (Application, ThisWorkbook, Worksheets, Range, Cells...) hecho
//  sobre el libro que CadLink ya calcula (LibroCalculo) y su formato (LibroConFormato):
//    - leer una celda da el valor que calcula CadLink al momento (las formulas al dia, como Excel
//      con el calculo automatico; con xlCalculationManual se quedan hasta Calculate);
//    - escribir pone el valor o la formula en el calculo, y lo que la macro cambia de formato se
//      anota (CambiosDeFormato) para guardarlo en el libro;
//    - Worksheet_Change de la hoja corre si EnableEvents esta encendido, como en Excel.
//  Tambien lo que cambia la forma del libro: agregar, copiar, borrar y renombrar hojas (aqui y en
//  LibroCalculoHojas.cs), insertar y borrar renglones y celdas (RangoVba), el formato condicional y
//  las graficas (GraficasVba.cs). Lo que todavia no se hace igual sin Excel detiene la macro con
//  NoSoportadoEnCadLink, y CadLink dice que boton y que instruccion (ya no se manda a Excel).
// ============================================================================

public sealed class ExcelVba : ObjetoVba
{
    internal const int MaxFilas = 1048576;
    internal const int MaxColumnas = 16384;

    private readonly List<HojaVba> _hojas = new();
    private readonly Dictionary<string, string> _xmlDeHojas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _partes = new(StringComparer.OrdinalIgnoreCase);
    private int _eventos;

    public ExcelVba(LibroCalculo calculo, LibroConFormato formato, FuentesDelLibro fuentes, string ruta, IAnfitrionVba anfitrion, string? hojaActiva)
    {
        Calculo = calculo;
        Formato = formato;
        Fuentes = fuentes;
        Ruta = ruta;
        Anfitrion = anfitrion;

        var codigos = fuentes.HojaPorCodigo.ToDictionary(kv => kv.Value, kv => kv.Key, StringComparer.OrdinalIgnoreCase);

        // Las hojas en el orden del calculo: el del libro, con las que una macro anterior agrego, copio o
        // borro y todavia no se guardan (LibroCalculoHojas.cs). Las demas son las del archivo.
        foreach (var h in calculo.Hojas.Where(h => !h.Externa))
        {
            var antes = h.Parte is not null && calculo.NombresDeAntes.TryGetValue(h.Parte, out var a) ? a : h.Nombre;
            var info = h.Plantilla is null ? formato.Info(antes) : null;
            codigos.TryGetValue(antes, out var codigo);
            _hojas.Add(new HojaVba(this, h.Nombre, codigo ?? h.Nombre, info?.Oculta ?? false) { NombreDelFormato = info?.Nombre });
        }

        // Las partes de cada hoja (para leer sus validaciones si una macro las cambia).
        using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
        {
            foreach (var h in calculo.Hojas)
            {
                if (h.Parte is not null)
                {
                    _partes[h.Nombre] = h.Parte;
                }
            }
        }

        Libro = new LibroVba(this);
        HojaActiva = Hoja(hojaActiva ?? string.Empty) ?? _hojas.FirstOrDefault(h => !h.Oculta) ?? _hojas.FirstOrDefault();
        Seleccion = HojaActiva is null ? null : new RangoVba(HojaActiva, new RangoCeldas(1, 1, 1, 1));
    }

    internal LibroCalculo Calculo { get; }

    internal LibroConFormato Formato { get; }

    internal FuentesDelLibro Fuentes { get; }

    internal string Ruta { get; }

    internal IAnfitrionVba Anfitrion { get; }

    /// <summary>El interprete (para Application.Run y los eventos de las hojas).</summary>
    public Interprete? Interprete { get; set; }

    internal LibroVba Libro { get; }

    internal IReadOnlyList<HojaVba> Hojas => _hojas;

    internal HojaVba? HojaActiva { get; set; }

    internal RangoVba? Seleccion { get; set; }

    internal RangoVba? Portapapeles { get; set; }

    /// <summary>Lo ultimo que se copio como imagen (Range.CopyPicture), para pegarlo en el Word de CadLink.</summary>
    internal CapturaDeRango? Captura { get; set; }

    public bool ScreenUpdating { get; private set; } = true;

    public bool EnableEvents { get; private set; } = true;

    /// <summary>La celda activa que dio CadLink (la ultima que el usuario toco en la app), para ActiveCell.</summary>
    public void Activar(string hoja, int fila, int columna)
    {
        if (Hoja(hoja) is { } h)
        {
            HojaActiva = h;
            Seleccion = new RangoVba(h, new RangoCeldas(fila, columna, fila, columna));
        }
    }

    internal int Posicion(HojaVba h) => _hojas.IndexOf(h);

    // ------------------------------------------------------------------ hojas nuevas, copiadas, borradas

    private static readonly char[] NoVanEnNombre = { ':', '\\', '/', '?', '*', '[', ']' };

    /// <summary>
    /// Una hoja nueva (en blanco, o copia de «copiaDe») antes de «antes» o despues de «despues» (si no dicen,
    /// al final). Queda activa, como en Excel. El calculo pone sus celdas (LibroCalculo.AgregarHoja); aqui se
    /// copia el formato que la macro le haya puesto a la de origen.
    /// </summary>
    internal HojaVba AgregarHoja(HojaVba? copiaDe, HojaVba? antes, HojaVba? despues)
    {
        string nombre;

        if (copiaDe is null)
        {
            var n = 1;

            while (Hoja("Hoja" + n) is not null)
            {
                n++;
            }

            nombre = "Hoja" + n;
        }
        else
        {
            // «IRREGULARIDADES (2)», como Excel (con el nombre cortado para que quepa en 31 letras).
            var n = 2;

            do
            {
                var sufijo = " (" + n + ")";
                nombre = (copiaDe.Nombre.Length + sufijo.Length > 31 ? copiaDe.Nombre[..(31 - sufijo.Length)] : copiaDe.Nombre) + sufijo;
                n++;
            }
            while (Hoja(nombre) is not null);
        }

        var lugar = antes is not null ? Posicion(antes) : despues is not null ? Posicion(despues) + 1 : _hojas.Count;

        if (lugar < 0)
        {
            throw new ErrorVba(1004, "La hoja de Before / After no está en el libro.");
        }

        // El lugar en el calculo: el de la hoja de al lado (las listas son las mismas, en el mismo orden).
        var calcDeAlLado = lugar < _hojas.Count ? Calculo.Hoja(_hojas[lugar].Nombre) : null;
        var lugarCalc = calcDeAlLado is null ? Calculo.Hojas.Count : Calculo.Hojas.ToList().IndexOf(calcDeAlLado);
        Calculo.AgregarHoja(nombre, lugarCalc, copiaDe?.Calculo);

        var codigo = 1;

        while (_hojas.Any(h => string.Equals(h.CodeName, "Hoja" + codigo, StringComparison.OrdinalIgnoreCase)) || Fuentes.HojaPorCodigo.ContainsKey("Hoja" + codigo))
        {
            codigo++;
        }

        var nueva = new HojaVba(this, nombre, "Hoja" + codigo, false) { NombreDelFormato = copiaDe?.NombreDelFormato };
        _hojas.Insert(lugar, nueva);

        if (copiaDe is not null)
        {
            if (_partes.TryGetValue(copiaDe.Nombre, out var parte))
            {
                _partes[nombre] = parte;
            }

            if (CambiosSiHay?.Hojas.TryGetValue(copiaDe.Nombre, out var ch) == true)
            {
                Cambios.Hojas[nombre] = ch.Copia();
            }

            // Una copia de una hoja oculta tambien sale oculta (Excel copia su estado).
            if (CambiosSiHay?.EstadoDeHojas.TryGetValue(copiaDe.Nombre, out var estado) == true)
            {
                Cambios.EstadoDeHojas[nombre] = estado;
            }
            else if (copiaDe.Oculta)
            {
                Cambios.EstadoDeHojas[nombre] = "hidden";
            }
        }

        HojaActiva = nueva;
        Seleccion = new RangoVba(nueva, new RangoCeldas(1, 1, 1, 1));
        return nueva;
    }

    /// <summary>ws.Delete: con DisplayAlerts pregunta, como Excel; devuelve True si la borro.</summary>
    internal bool BorrarHoja(HojaVba h)
    {
        if (h.Borrada)
        {
            throw new ErrorVba(424);
        }

        if (_hojas.Count(x => !x.Oculta && !(CambiosSiHay?.EstadoDeHojas.TryGetValue(x.Nombre, out var e) == true && e != "visible")) <= 1 && !EstaOculta(h))
        {
            throw new ErrorVba(1004, "Un libro debe contener al menos una hoja visible.");
        }

        if (_alertas && Anfitrion.Mensaje($"CadLink eliminará permanentemente la hoja «{h.Nombre}». ¿Desea continuar?", 1 + 48, "Microsoft Excel") != 1)
        {
            return false;
        }

        Calculo.BorrarHoja(h.Calculo);
        var lugar = Posicion(h);
        _hojas.Remove(h);
        h.Borrada = true;
        _partes.Remove(h.Nombre);
        _xmlDeHojas.Remove(h.Nombre);
        CambiosSiHay?.Hojas.Remove(h.Nombre);
        CambiosSiHay?.EstadoDeHojas.Remove(h.Nombre);

        if (ReferenceEquals(HojaActiva, h))
        {
            HojaActiva = _hojas.Skip(Math.Max(0, lugar - 1)).FirstOrDefault(x => !EstaOculta(x)) ?? _hojas.FirstOrDefault(x => !EstaOculta(x));
            Seleccion = HojaActiva is null ? null : new RangoVba(HojaActiva, new RangoCeldas(1, 1, 1, 1));
        }

        return true;
    }

    private bool EstaOculta(HojaVba h) =>
        CambiosSiHay?.EstadoDeHojas.TryGetValue(h.Nombre, out var e) == true ? e != "visible" : h.Oculta;

    /// <summary>ws.Name = …: con las reglas de Excel (sin «: \ / ? * [ ]», hasta 31 letras, sin repetir).</summary>
    internal void RenombrarHoja(HojaVba h, string nuevo)
    {
        if (string.Equals(h.Nombre, nuevo, StringComparison.Ordinal))
        {
            return;
        }

        if (nuevo.Length == 0 || nuevo.Length > 31 || nuevo.IndexOfAny(NoVanEnNombre) >= 0 || nuevo.StartsWith('\'') || nuevo.EndsWith('\'')
            || nuevo.Equals("Historial", StringComparison.OrdinalIgnoreCase) || nuevo.Equals("History", StringComparison.OrdinalIgnoreCase))
        {
            throw new ErrorVba(1004, "El nombre de la hoja no es válido.");
        }

        if (Hoja(nuevo) is { } otra && !ReferenceEquals(otra, h))
        {
            throw new ErrorVba(1004, "Ese nombre ya lo tiene otra hoja.");
        }

        var viejo = h.Nombre;
        Calculo.RenombrarHoja(h.Calculo, nuevo);
        h.Nombre = nuevo;
        MoverClave(_partes, viejo, nuevo);
        MoverClave(_xmlDeHojas, viejo, nuevo);

        if (CambiosSiHay is { } c)
        {
            MoverClave(c.Hojas, viejo, nuevo);
            MoverClave(c.EstadoDeHojas, viejo, nuevo);
        }
    }

    private static void MoverClave<T>(Dictionary<string, T> d, string viejo, string nuevo)
    {
        if (d.Remove(viejo, out var v))
        {
            d[nuevo] = v;
        }
    }

    /// <summary>ws.Move Before / After, dentro del libro.</summary>
    internal void MoverHoja(HojaVba h, HojaVba? antes, HojaVba? despues)
    {
        _hojas.Remove(h);
        var lugar = antes is not null ? Posicion(antes) : despues is not null ? Posicion(despues) + 1 : _hojas.Count;
        _hojas.Insert(Math.Clamp(lugar, 0, _hojas.Count), h);
        var calc = h.Calculo;
        var deAlLado = lugar < _hojas.Count - 1 ? Calculo.Hoja(_hojas[lugar + 1].Nombre) : null;
        var lista = Calculo.Hojas.Where(x => !ReferenceEquals(x, calc)).ToList();
        Calculo.MoverHoja(calc, deAlLado is null ? lista.Count : lista.IndexOf(deAlLado));
    }

    internal HojaVba? Hoja(string nombre)
    {
        ContadoresDeMacro.Contar("hojas buscadas por nombre");
        return _hojas.FirstOrDefault(h => string.Equals(h.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
               ?? _hojas.FirstOrDefault(h => string.Equals(h.Nombre.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>El objeto del modulo de un documento: la hoja con ese nombre de codigo, o el libro.</summary>
    public IObjetoVba? ObjetoDelModulo(string modulo)
    {
        if (string.Equals(modulo, Fuentes.CodigoDelLibro, StringComparison.OrdinalIgnoreCase) || string.Equals(modulo, "ThisWorkbook", StringComparison.OrdinalIgnoreCase))
        {
            return Libro;
        }

        return _hojas.FirstOrDefault(h => string.Equals(h.CodeName, modulo, StringComparison.OrdinalIgnoreCase));
    }

    // ------------------------------------------------------------------ formato

    private CambiosDeFormato? _cambios;

    /// <summary>Lo que va cambiando la macro del formato (se crea al primer cambio y se queda en el calculo hasta guardar).</summary>
    internal CambiosDeFormato Cambios
    {
        get
        {
            if (_cambios is not null)
            {
                return _cambios;
            }

            if (Calculo.FormatoPendiente is { } ya)
            {
                return _cambios = ya;
            }

            XDocument? estilos = null;
            XDocument? tema = null;

            using (var fs = new FileStream(Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                if (zip.GetEntry("xl/styles.xml") is { } e)
                {
                    using var s = e.Open();
                    estilos = XDocument.Load(s);
                }

                if (zip.GetEntry("xl/theme/theme1.xml") is { } t)
                {
                    using var s = t.Open();
                    tema = XDocument.Load(s);
                }
            }

            _cambios = new CambiosDeFormato(new EstilosDelLibro(estilos, tema));
            Calculo.FormatoPendiente = _cambios;
            return _cambios;
        }
    }

    /// <summary>Hubo cambios de formato (sin crearlos si no los hay).</summary>
    internal CambiosDeFormato? CambiosSiHay => _cambios ?? Calculo.FormatoPendiente;

    internal string XmlDeHoja(string hoja)
    {
        if (_xmlDeHojas.TryGetValue(hoja, out var x))
        {
            return x;
        }

        x = string.Empty;

        if (_partes.TryGetValue(hoja, out var parte))
        {
            using var fs = new FileStream(Ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

            if (zip.GetEntry(parte) is { } e)
            {
                using var s = new StreamReader(e.Open());
                x = s.ReadToEnd();
            }
        }

        _xmlDeHojas[hoja] = x;
        return x;
    }

    // ------------------------------------------------------------------ eventos

    /// <summary>Despues de escribir en una hoja: su Worksheet_Change, si lo tiene y EnableEvents esta encendido.</summary>
    internal void Cambio(RangoVba destino)
    {
        if (!EnableEvents || Interprete is null || _eventos > 8)
        {
            return;
        }

        _eventos++;

        try
        {
            Interprete.Evento(destino.Hoja.CodeName, "Worksheet_Change", destino);
        }
        finally
        {
            _eventos--;
        }
    }

    // ------------------------------------------------------------------ miembros

    public override string Tipo => "Application";

    private static readonly HashSet<string> Globales = new(StringComparer.OrdinalIgnoreCase)
    {
        "Application", "ThisWorkbook", "ActiveWorkbook", "Workbooks", "Worksheets", "Sheets", "ActiveSheet", "ActiveCell", "Selection",
        "Range", "Cells", "Rows", "Columns", "Names", "WorksheetFunction", "Intersect", "Union", "Calculate", "Evaluate", "Run",
        "ActiveWindow", "Windows", "Charts", "ActiveChart",
    };

    public override bool Tiene(string miembro) => Globales.Contains(miembro);

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "application":
            case "parent":
                return this;
            case "thisworkbook":
            case "activeworkbook":
                return Libro;
            case "workbooks":
                return args.Count == 0 ? new LibrosVba(this) : Libro;
            case "worksheets":
            case "sheets":
                return args.Count == 0 ? new HojasVba(this) : new HojasVba(this).Leer(string.Empty, args);
            case "activesheet":
                return (object?)HojaActiva ?? Nada.Valor;
            case "activecell":
                return Seleccion is null ? Nada.Valor : Seleccion.Celda(1, 1);
            case "selection":
                return (object?)Seleccion ?? Nada.Valor;
            case "range":
            case "cells":
            case "rows":
            case "columns":
                return (HojaActiva ?? throw new ErrorVba(91)).Leer(miembro, args);
            case "names":
                return args.Count == 0 ? new NombresVba(this, null) : new NombresVba(this, null).Leer(string.Empty, args);
            case "worksheetfunction":
                return new FuncionesDeHoja(this, conErrores: true);
            case "intersect":
                return RangoComun(args);
            case "union":
                return Union(args);
            case "calculate":
            case "calculatefull":
            case "calculatefullrebuild":
                Calculo.Calcular();
                return null;
            case "evaluate":
                return Evaluar(Texto(args, 0, "Name"), HojaActiva);
            case "run":
            {
                var macro = Texto(args, 0, "Macro");
                var resto = Enumerable.Range(1, Math.Max(0, args.Count - 1)).Select(i => args[i]).ToArray();
                return (Interprete ?? throw new ErrorVba(1004)).Correr(macro, resto);
            }

            case "screenupdating":
                return ScreenUpdating;
            case "enableevents":
                return EnableEvents;
            case "displayalerts":
                return _alertas;
            case "calculation":
                return Calculo.Manual ? -4135 : -4105;
            case "statusbar":
                return _estado ?? (object)false;
            case "cutcopymode":
                return Portapapeles is null ? (object)false : 1;
            case "version":
                return "16.0";
            case "name":
                return "Microsoft Excel";
            case "username":
                return Environment.UserName;
            case "decimalseparator":
                return ".";
            case "thousandsseparator":
                return ",";
            case "pathseparator":
                return "\\";
            case "usesystemseparators":
            case "interactive":
            case "displaystatusbar":
                return true;
            case "international":
                return args.Count > 0 && Vba.ALong(args[0]) == 3 ? "." : null;
            case "inputbox":
            {
                var tipo = Entero(args, 7, "Type", 2);

                if ((tipo & 8) != 0)
                {
                    throw new NoSoportadoEnCadLink("Application.InputBox para elegir celdas (Type:=8)");
                }

                var r = Anfitrion.Pedir(Texto(args, 0, "Prompt"), Texto(args, 1, "Title", "Entrada"), Texto(args, 2, "Default"));

                if (r is null)
                {
                    return false;
                }

                if ((tipo & 1) != 0 && (tipo & 2) == 0)
                {
                    return Vba.NumeroDeTexto(r) is { } n ? n : throw new ErrorVba(13);
                }

                return r;
            }

            case "wait":
            {
                var hasta = Vba.AFecha(args[0]);
                var espera = hasta - DateTime.Now;

                if (espera > TimeSpan.Zero)
                {
                    Thread.Sleep(espera > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : espera);
                }

                return true;
            }

            case "ontime":
            case "quit":
            case "dialogs":
            case "getopenfilename":
            case "getsaveasfilename":
            case "filedialog":
            case "charts":
            case "activechart":
            case "sendkeys":
                throw new NoSoportadoEnCadLink("Application." + miembro);
            case "goto":
                if (args[0] is RangoVba g)
                {
                    HojaActiva = g.Hoja;
                    Seleccion = g;
                }

                return null;
            case "volatile":
            case "doevents":
                return null;
            case "centimeterstopoints":
                return Vba.ADouble(args[0]) * 72 / 2.54;
            case "inchestopoints":
                return Vba.ADouble(args[0]) * 72;
            case "activewindow":
            case "windows":
                return _ventana;
            case "max":
            case "min":
            case "sum":
            case "average":
            case "count":
            case "counta":
            case "match":
            case "index":
            case "vlookup":
            case "hlookup":
            case "round":
            case "roundup":
            case "rounddown":
            case "transpose":
            case "countif":
            case "sumif":
            case "large":
            case "small":
            case "median":
            case "stdev":
            case "pi":
            case "power":
            case "ceiling":
            case "floor":
            case "trim":
            case "isnumber":
            case "text":
                // Application.Max(...) es la funcion de hoja; un error vuelve como valor, no se lanza.
                return new FuncionesDeHoja(this, conErrores: false).Leer(miembro, args);
        }

        throw new NoSoportadoEnCadLink("Application." + miembro);
    }

    private bool _alertas = true;
    private object? _estado;
    private readonly BolsaVba _ventana = new("Window");

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "screenupdating":
                ScreenUpdating = Vba.ABooleano(valor);
                return;
            case "enableevents":
                EnableEvents = Vba.ABooleano(valor);
                return;
            case "displayalerts":
                _alertas = Vba.ABooleano(valor);
                return;
            case "calculation":
            {
                var manual = Vba.ALong(valor) == -4135;

                if (Calculo.Manual && !manual)
                {
                    Calculo.Calcular();
                }

                Calculo.Manual = manual;
                return;
            }

            case "statusbar":
            {
                var v = Vba.Simple(valor);
                _estado = v is bool b && !b ? null : Vba.ACadena(v);
                Anfitrion.Estado(_estado as string);
                return;
            }

            case "cutcopymode":
                if (Vba.Simple(valor) is bool b2 && !b2 || Vba.Simple(valor) is int i && i == 0)
                {
                    Portapapeles = null;
                }

                return;
            case "interactive":
            case "displaystatusbar":
            case "cursor":
            case "enablecancelkey":
            case "usesystemseparators":
            case "displayformulabar":
            case "calculatebeforesave":
            case "iteration":
            case "maxiterations":
            case "maxchange":
            case "askToUpdateLinks":
                return;
        }

        if (Tiene(miembro))
        {
            base.Escribir(miembro, args, valor);
            return;
        }

        throw new NoSoportadoEnCadLink("Application." + miembro + " =");
    }

    // ------------------------------------------------------------------ rangos de la aplicacion

    private static object RangoComun(ArgsVba args)
    {
        RangoVba? r = null;

        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] is Ausente)
            {
                continue;
            }

            if (Vba.Simple(args[i]) is not RangoVba && args[i] is not RangoVba)
            {
                throw new ErrorVba(13);
            }

            var x = (RangoVba)args[i]!;

            if (r is null)
            {
                r = x;
                continue;
            }

            if (!ReferenceEquals(r.Hoja, x.Hoja))
            {
                throw new ErrorVba(1004);
            }

            var areas = new List<RangoCeldas>();

            foreach (var a in r.Areas)
            {
                foreach (var b in x.Areas)
                {
                    var f1 = Math.Max(a.Fila1, b.Fila1);
                    var c1 = Math.Max(a.Columna1, b.Columna1);
                    var f2 = Math.Min(a.Fila2, b.Fila2);
                    var c2 = Math.Min(a.Columna2, b.Columna2);

                    if (f1 <= f2 && c1 <= c2)
                    {
                        areas.Add(new RangoCeldas(f1, c1, f2, c2));
                    }
                }
            }

            if (areas.Count == 0)
            {
                return Nada.Valor;
            }

            r = new RangoVba(r.Hoja, areas.ToArray());
        }

        return (object?)r ?? Nada.Valor;
    }

    private static object Union(ArgsVba args)
    {
        RangoVba? r = null;
        var areas = new List<RangoCeldas>();

        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] is RangoVba x)
            {
                r ??= x;
                areas.AddRange(x.Areas);
            }
        }

        return r is null ? throw new ErrorVba(13) : new RangoVba(r.Hoja, areas.ToArray());
    }

    /// <summary>Application.Evaluate / [A1]: una formula o una referencia.</summary>
    internal object? Evaluar(string texto, HojaVba? hoja)
    {
        var h = hoja ?? HojaActiva ?? throw new ErrorVba(1004);
        var hc = Calculo.Hoja(h.Nombre) ?? throw new ErrorVba(1004);
        var v = Calculo.EvaluarFormula(texto, hc);
        return ValorDeCalculo(v);
    }

    /// <summary>Un resultado del calculo como lo ve VBA (una matriz es un arreglo con limites 1).</summary>
    internal static object? ValorDeCalculo(object? v)
    {
        if (v is Matriz m)
        {
            var a = ArregloVba.Tabla(m.Filas, m.Columnas);

            for (var i = 0; i < m.Filas; i++)
            {
                for (var j = 0; j < m.Columnas; j++)
                {
                    a.Datos[i + (j * m.Filas)] = m.V[i, j] is Rango ? null : m.V[i, j];
                }
            }

            return a;
        }

        return v;
    }
}

// ---------------------------------------------------------------- libros

/// <summary>Workbooks: solo el libro de la macro.</summary>
internal sealed class LibrosVba : ObjetoVba, IRecorribleVba
{
    private readonly ExcelVba _x;

    public LibrosVba(ExcelVba x) => _x = x;

    public override string Tipo => "Workbooks";

    public IEnumerable<object?> Elementos() => new object?[] { _x.Libro };

    public override object? Leer(string miembro, ArgsVba args) => miembro.ToLowerInvariant() switch
    {
        "count" => 1,
        "" or "item" => _x.Libro,
        _ => throw new NoSoportadoEnCadLink("Workbooks." + miembro),
    };
}

/// <summary>ThisWorkbook / ActiveWorkbook.</summary>
internal sealed class LibroVba : ObjetoVba
{
    private readonly ExcelVba _x;

    public LibroVba(ExcelVba x) => _x = x;

    public override string Tipo => "Workbook";

    public override bool Tiene(string miembro) => miembro.ToLowerInvariant() is "worksheets" or "sheets" or "names" or "name" or "path" or "fullname" or "save" or "activesheet";

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "worksheets":
            case "sheets":
                return args.Count == 0 ? new HojasVba(_x) : new HojasVba(_x).Leer(string.Empty, args);
            case "names":
                return args.Count == 0 ? new NombresVba(_x, null) : new NombresVba(_x, null).Leer(string.Empty, args);
            case "name":
                return Path.GetFileName(_x.Ruta);
            case "fullname":
                return _x.Ruta;
            case "path":
                return Path.GetDirectoryName(_x.Ruta) ?? string.Empty;
            case "codename":
                return _x.Fuentes.CodigoDelLibro;
            case "activesheet":
                return (object?)_x.HojaActiva ?? Nada.Valor;
            case "application":
                return _x;
            case "save":
            case "activate":
                // CadLink guarda el libro al terminar la macro.
                return null;
            case "saved":
                return false;
            case "readonly":
                return false;
            case "fileformat":
                return 52;
            case "windows":
                return new BolsaVba("Window");
            case "parent":
                return _x;
        }

        throw new NoSoportadoEnCadLink("Workbook." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        if (miembro.Equals("Saved", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new NoSoportadoEnCadLink("Workbook." + miembro + " =");
    }
}

/// <summary>Worksheets / Sheets.</summary>
internal sealed class HojasVba : ObjetoVba, IRecorribleVba
{
    private readonly ExcelVba _x;

    public HojasVba(ExcelVba x) => _x = x;

    public override string Tipo => "Sheets";

    public IEnumerable<object?> Elementos() => _x.Hojas;

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return _x.Hojas.Count;
            case "":
            case "item":
            {
                var i = Vba.Simple(args[0]);

                if (i is string s)
                {
                    return _x.Hoja(s) ?? throw new ErrorVba(9);
                }

                var n = Vba.ALong(i);
                return n >= 1 && n <= _x.Hojas.Count ? _x.Hojas[n - 1] : throw new ErrorVba(9);
            }

            case "add":
            {
                // Worksheets.Add [Before], [After], [Count], [Type]: hojas en blanco antes de la activa (o donde
                // digan), la ultima queda activa; devuelve esa.
                var antes = args.Arg(0, "Before") as HojaVba;
                var despues = args.Arg(1, "After") as HojaVba;
                var cuantas = args.Hay(2, "Count") ? Math.Max(1, Vba.ALong(args.Arg(2, "Count"))) : 1;

                if (args.Hay(3, "Type") && Vba.ALong(args.Arg(3, "Type")) is not (-4167 or 1))
                {
                    throw new NoSoportadoEnCadLink("agregar una hoja de gráfica o de macros (Sheets.Add con Type)");
                }

                HojaVba? ultima = null;

                for (var i = 0; i < cuantas; i++)
                {
                    ultima = _x.AgregarHoja(null, antes ?? (despues is null ? _x.HojaActiva : null), despues);
                }

                return ultima;
            }

            case "copy":
            case "delete":
            case "move":
                // Sheets(Array(...)).Copy y las demas sobre varias hojas a la vez.
                throw new NoSoportadoEnCadLink("copiar, mover o borrar varias hojas a la vez (Sheets." + miembro + ")");
            case "visible":
                return -1;
            case "application":
            case "parent":
                return _x.Libro;
        }

        throw new NoSoportadoEnCadLink("Sheets." + miembro);
    }
}

/// <summary>Una hoja.</summary>
public sealed class HojaVba : ObjetoVba
{
    internal HojaVba(ExcelVba x, string nombre, string codeName, bool oculta)
    {
        Excel = x;
        Nombre = nombre;
        CodeName = codeName;
        Oculta = oculta;
    }

    internal ExcelVba Excel { get; }

    /// <summary>Su nombre de ahora (ws.Name = … lo cambia).</summary>
    internal string Nombre { get; set; }

    /// <summary>Su lugar entre las hojas del libro (desde 1): cambia si una macro agrega, borra o mueve hojas.</summary>
    internal int Indice => Excel.Posicion(this) + 1;

    internal string CodeName { get; }

    internal bool Oculta { get; private set; }

    /// <summary>La hoja del archivo de la que se lee su formato (la de origen en una copia; null en una hoja nueva en blanco).</summary>
    internal string? NombreDelFormato { get; set; }

    /// <summary>Ya no esta en el libro (ws.Delete): usarla da error, como en Excel.</summary>
    internal bool Borrada { get; set; }

    public override string Tipo => "Worksheet";

    internal HojaCalculo Calculo => (Borrada ? null : Excel.Calculo.Hoja(Nombre)) ?? throw new ErrorVba(Borrada ? 424 : 1004, $"La hoja «{Nombre}» no se puede calcular.");

    internal HojaConFormato? Formato => NombreDelFormato is null ? null : Excel.Formato.Hoja(NombreDelFormato);

    private static readonly HashSet<string> Miembros = new(StringComparer.OrdinalIgnoreCase)
    {
        "Range", "Cells", "Rows", "Columns", "Name", "UsedRange", "Activate", "Select", "Calculate", "Protect", "Unprotect", "ProtectContents",
        "Parent", "Names", "Shapes", "ChartObjects", "PageSetup", "Visible", "Index", "CodeName", "Evaluate", "AutoFilterMode",
        "Application", "Hyperlinks", "Outline", "EnableCalculation", "StandardWidth", "StandardHeight",
    };

    public override bool Tiene(string miembro) => Miembros.Contains(miembro);

    public override bool EsElMismo(IObjetoVba otro) => otro is HojaVba h && ReferenceEquals(h.Excel, Excel) && h.Nombre == Nombre;

    private readonly BolsaVba _pagina = new("PageSetup");
    private readonly BolsaVba _esquema = new("Outline");

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "name":
                return Nombre;
            case "codename":
                return CodeName;
            case "index":
                return Indice;
            case "visible":
                return Excel.CambiosSiHay?.EstadoDeHojas.TryGetValue(Nombre, out var e) == true
                    ? e switch { "hidden" => 0, "veryHidden" => 2, _ => -1 }
                    : Oculta ? 0 : -1;
            case "range":
                return RangoVba.DeTexto(this, args, null);
            case "cells":
                return args.Count == 0 ? new RangoVba(this, new RangoCeldas(1, 1, ExcelVba.MaxFilas, ExcelVba.MaxColumnas)) : new RangoVba(this, new RangoCeldas(1, 1, ExcelVba.MaxFilas, ExcelVba.MaxColumnas)).Leer("Item", args);
            case "rows":
                return args.Count == 0 ? new RangoVba(this, new[] { new RangoCeldas(1, 1, ExcelVba.MaxFilas, ExcelVba.MaxColumnas) }, ModoRango.Filas) : RangoVba.Renglones(this, args[0]);
            case "columns":
                return args.Count == 0 ? new RangoVba(this, new[] { new RangoCeldas(1, 1, ExcelVba.MaxFilas, ExcelVba.MaxColumnas) }, ModoRango.Columnas) : RangoVba.ColumnasDe(this, args[0]);
            case "usedrange":
                return RangoVba.Usado(this);
            case "activate":
            case "select":
                Excel.HojaActiva = this;
                Excel.Seleccion = new RangoVba(this, new RangoCeldas(1, 1, 1, 1));
                return null;
            case "calculate":
                Excel.Calculo.Calcular();
                return null;
            case "protect":
            case "unprotect":
            case "showalldata":
            case "resetallpagebreaks":
                return null;
            case "protectcontents":
            case "protectdrawingobjects":
            case "protectscenarios":
            case "protectionmode":
            case "autofiltermode":
            case "filtermode":
                return false;
            case "enablecalculation":
                return true;
            case "parent":
                return Excel.Libro;
            case "application":
                return Excel;
            case "names":
                return args.Count == 0 ? new NombresVba(Excel, this) : new NombresVba(Excel, this).Leer(string.Empty, args);
            case "pagesetup":
                return _pagina;
            case "outline":
                return _esquema;
            case "evaluate":
                return Excel.Evaluar(Texto(args, 0, "Name"), this);
            case "standardwidth":
                return Formato?.AnchoPorOmision ?? 8.43;
            case "standardheight":
                return Formato?.AltoPorOmision ?? 15.0;
            case "type":
                return -4167;
            case "next":
                return Indice < Excel.Hojas.Count ? Excel.Hojas[Indice] : Nada.Valor;
            case "previous":
                return Indice > 1 ? Excel.Hojas[Indice - 2] : Nada.Valor;
            case "paste":
                if (Excel.Portapapeles is { } p && Excel.Seleccion is { } s && ReferenceEquals(s.Hoja, this))
                {
                    p.CopiarA(s, true, true);
                    return null;
                }

                throw new NoSoportadoEnCadLink("Worksheet.Paste");
            case "chartobjects":
            {
                var co = new GraficasDeHojaVba(this);
                return args.Count == 0 ? co : co.Leer(string.Empty, args);
            }

            case "shapes":
            case "pictures":
            case "oleobjects":
            case "hyperlinks":
            case "listobjects":
            case "pivottables":
                throw new NoSoportadoEnCadLink($"Worksheet.{miembro} (formas, gráficas, vínculos)");
            case "copy":
            case "move":
            {
                var antes = args.Arg(0, "Before") as HojaVba;
                var despues = args.Arg(1, "After") as HojaVba;

                if (antes is null && despues is null)
                {
                    throw new NoSoportadoEnCadLink($"copiar o mover la hoja a un libro nuevo (Worksheet.{miembro} sin Before ni After)");
                }

                if (miembro.Equals("copy", StringComparison.OrdinalIgnoreCase))
                {
                    Excel.AgregarHoja(this, antes, despues);
                }
                else
                {
                    Excel.MoverHoja(this, antes, despues);
                }

                return null;
            }

            case "delete":
                return Excel.BorrarHoja(this);
        }

        throw new NoSoportadoEnCadLink("Worksheet." + miembro);
    }

    public override void Escribir(string miembro, ArgsVba args, object? valor)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "visible":
            {
                var v = Vba.Simple(valor);
                var estado = v is bool b ? (b ? "visible" : "hidden") : Vba.ALong(v) switch { 0 => "hidden", 2 => "veryHidden", _ => "visible" };
                Excel.Cambios.EstadoDeHojas[Nombre] = estado;
                Excel.Calculo.HayCambiosDeMacro();
                return;
            }

            case "autofiltermode":
            case "enablecalculation":
            case "scrollarea":
            case "enableselection":
            case "displaypagebreaks":
                return;
            case "name":
                Excel.RenombrarHoja(this, Vba.ACadena(valor));
                return;
        }

        base.Escribir(miembro, args, valor);
    }
}

// ---------------------------------------------------------------- nombres

/// <summary>Names (del libro, o de una hoja).</summary>
internal sealed class NombresVba : ObjetoVba, IRecorribleVba
{
    private readonly ExcelVba _x;
    private readonly HojaVba? _hoja;

    public NombresVba(ExcelVba x, HojaVba? hoja)
    {
        _x = x;
        _hoja = hoja;
    }

    public override string Tipo => "Names";

    private List<(string Nombre, int? Hoja, string Formula)> Lista() =>
        _x.Calculo.NombresDefinidos()
            .Where(n => _hoja is null || n.Hoja == _hoja.Calculo.Indice)
            .Where(n => !n.Nombre.StartsWith("_xlnm.", StringComparison.Ordinal))
            .ToList();

    public IEnumerable<object?> Elementos() => Lista().Select(n => (object?)new NombreVba(_x, n.Nombre, n.Hoja, n.Formula));

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "count":
                return Lista().Count;
            case "":
            case "item":
            {
                var i = Vba.Simple(args[0]);

                if (i is string s)
                {
                    var local = _hoja is null ? null : _x.Calculo.Hoja(_hoja.Nombre);
                    var f = _x.Calculo.FormulaDeNombre(s, local ?? (_x.HojaActiva is { } ha ? _x.Calculo.Hoja(ha.Nombre) : null));
                    return f is null ? throw new ErrorVba(1004, $"No existe el nombre «{s}».") : new NombreVba(_x, s, _hoja?.Calculo.Indice, f);
                }

                var lista = Lista();
                var n = Vba.ALong(i);
                return n >= 1 && n <= lista.Count ? new NombreVba(_x, lista[n - 1].Nombre, lista[n - 1].Hoja, lista[n - 1].Formula) : throw new ErrorVba(9);
            }

            case "add":
            {
                var nombre = Texto(args, 0, "Name");
                var refiere = args.Arg(1, "RefersTo");
                string formula;

                if (refiere is RangoVba r)
                {
                    formula = r.Direccion(true, true, true);
                }
                else if (refiere is Ausente)
                {
                    throw new NoSoportadoEnCadLink("Names.Add sin RefersTo");
                }
                else
                {
                    formula = Vba.ACadena(refiere);
                }

                _x.Calculo.DefinirNombre(nombre, formula, _hoja?.Calculo.Indice);
                return new NombreVba(_x, nombre, _hoja?.Calculo.Indice, formula.TrimStart('='));
            }
        }

        throw new NoSoportadoEnCadLink("Names." + miembro);
    }
}

internal sealed class NombreVba : ObjetoVba
{
    private readonly ExcelVba _x;
    private readonly string _nombre;
    private readonly int? _hoja;
    private readonly string _formula;

    public NombreVba(ExcelVba x, string nombre, int? hoja, string formula)
    {
        _x = x;
        _nombre = nombre;
        _hoja = hoja;
        _formula = formula;
    }

    public override string Tipo => "Name";

    public override bool TienePorOmision => true;

    public override object? Leer(string miembro, ArgsVba args)
    {
        switch (miembro.ToLowerInvariant())
        {
            case "":
            case "refersto":
            case "value":
                return "=" + _formula;
            case "name":
                return _nombre;
            case "referstorange":
                return Rango() ?? throw new ErrorVba(1004, $"El nombre «{_nombre}» no es un rango.");
            case "visible":
                return true;
            case "delete":
                throw new NoSoportadoEnCadLink("Name.Delete");
        }

        throw new NoSoportadoEnCadLink("Name." + miembro);
    }

    /// <summary>El rango al que se refiere el nombre, o null si no es un rango.</summary>
    public RangoVba? Rango() => RangoVba.DeReferencia(_x, _formula, _hoja is { } i ? _x.Hojas.FirstOrDefault(h => !h.Borrada && _x.Calculo.Hoja(h.Nombre)?.Indice == i) ?? _x.HojaActiva : _x.HojaActiva);
}

// ---------------------------------------------------------------- funciones de hoja

/// <summary>
/// WorksheetFunction (y Application.Max...): la funcion se calcula con las formulas de CadLink,
/// escrita como formula con sus argumentos (un rango va como su referencia). Con
/// WorksheetFunction un error (#N/A de MATCH) es error 1004, como en Excel; con Application.Match
/// vuelve como valor de error.
/// </summary>
internal sealed class FuncionesDeHoja : ObjetoVba
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly ExcelVba _x;
    private readonly bool _conErrores;

    public FuncionesDeHoja(ExcelVba x, bool conErrores)
    {
        _x = x;
        _conErrores = conErrores;
    }

    public override string Tipo => "WorksheetFunction";

    public override object? Leer(string miembro, ArgsVba args)
    {
        var partes = new List<string>();

        for (var i = 0; i < args.Count; i++)
        {
            partes.Add(ArgDeLlamada(args[i]));
        }

        // Los argumentos vacios del final no cuentan.
        while (partes.Count > 0 && partes[^1].Length == 0)
        {
            partes.RemoveAt(partes.Count - 1);
        }

        var formula = miembro.ToUpperInvariant() + "(" + string.Join(",", partes) + ")";
        var hoja = _x.HojaActiva ?? _x.Hojas.First();
        var v = _x.Calculo.EvaluarFormula(formula, _x.Calculo.Hoja(hoja.Nombre)!);

        if (v is ErrorExcel e)
        {
            if (_conErrores)
            {
                throw new ErrorVba(1004, $"No se puede obtener la propiedad {miembro} de la clase WorksheetFunction ({e.Texto})");
            }

            return e;
        }

        return ExcelVba.ValorDeCalculo(v);
    }

    private static string ArgDeLlamada(object? v)
    {
        if (v is Ausente)
        {
            return string.Empty;
        }

        if (v is RangoVba r)
        {
            return r.Direccion(true, true, true);
        }

        v = Vba.Simple(v);

        return v switch
        {
            null => "0",
            bool b => b ? "TRUE" : "FALSE",
            string s => "\"" + s.Replace("\"", "\"\"") + "\"",
            DateTime t => t.ToOADate().ToString("R", Inv),
            ErrorExcel e => e.Texto,
            ArregloVba a => Matriz(a),
            _ when Vba.EsNumero(v) => Vba.ADouble(v).ToString("R", Inv),
            _ => throw new ErrorVba(13),
        };
    }

    private static string Matriz(ArregloVba a)
    {
        var sb = new StringBuilder("{");

        if (a.Dimensiones == 1)
        {
            sb.Append(string.Join(",", a.Datos.Select(Elemento)));
        }
        else if (a.Dimensiones == 2)
        {
            for (var i = 0; i < a.Largo[0]; i++)
            {
                if (i > 0)
                {
                    sb.Append(';');
                }

                for (var j = 0; j < a.Largo[1]; j++)
                {
                    if (j > 0)
                    {
                        sb.Append(',');
                    }

                    sb.Append(Elemento(a.Datos[i + (j * a.Largo[0])]));
                }
            }
        }
        else
        {
            throw new ErrorVba(13);
        }

        return sb.Append('}').ToString();
    }

    private static string Elemento(object? v)
    {
        v = Vba.Simple(v);

        return v switch
        {
            null => "0",
            bool b => b ? "TRUE" : "FALSE",
            string s => "\"" + s.Replace("\"", "\"\"") + "\"",
            _ when Vba.EsNumero(v) => Vba.ADouble(v).ToString("R", Inv),
            _ => "0",
        };
    }
}
